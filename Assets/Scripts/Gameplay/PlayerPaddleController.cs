using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RallyMonarch
{
    /// <summary>
    /// Mouse-aimed, click-to-smash 3D paddle controller (no WASD).
    /// Supports dynamic paddle swapping as you claim Boss paddles, ability charge,
    /// Chrono-Snap (Pendulum), and Mirage Split (Prism).
    /// </summary>
    public class PlayerPaddleController : MonoBehaviour
    {
        [Header("References")]
        public Camera mainCamera;
        public BallController ball;
        public Transform modelAnchor;

        [Header("Plane & Feel")]
        public float paddlePlaneZ = -2.72f;
        public float minX = -1.85f;
        public float maxX = 1.85f;
        public float minY = 1.08f;
        public float maxY = 2.18f;
        public float followSmooth = 22f;
        public float swingDuration = 0.24f;
        public float perfectWindow = 0.14f;
        public float strikeRadiusXY = 0.72f;
        public float passiveBlockRadiusXY = 0.50f;
        public float hitCooldownSeconds = 0.28f;

        [Header("Runtime State")]
        public PaddleData EquippedPaddle { get; private set; }
        public float AbilityCharge01 { get; private set; }
        public bool IsChronoSnapActive { get; private set; }
        public bool IsMirageSplitPrimed { get; private set; }
        public bool IsMoltenPrimed { get; private set; }
        public bool IsVoidSmashPrimed { get; private set; }

        private Vector3 targetPos;
        private Vector3 prevPos;
        private Vector3 paddleVelocity;
        private float swingTimer;
        private float hitCooldown;
        private float frostTimer;
        private float frostFactor = 1f;
        private float chronoTimer;
        private GameObject currentModelInstance;
        private Coroutine popRoutine;
        private Vector3 baseAnchorScale = Vector3.one;

        private void Awake()
        {
            targetPos = new Vector3(0f, 1.42f, paddlePlaneZ);
            transform.position = targetPos;
            prevPos = targetPos;
            if (modelAnchor != null) baseAnchorScale = modelAnchor.localScale;
        }

        public void EquipPaddle(PaddleData paddle)
        {
            EquippedPaddle = paddle;
            AbilityCharge01 = 0f;
            IsChronoSnapActive = false;
            IsMirageSplitPrimed = false;
            IsMoltenPrimed = false;
            IsVoidSmashPrimed = false;
            chronoTimer = 0f;

            if (FeelManager.Instance != null)
                FeelManager.Instance.SetAbilityTimeScale(false);

            if (modelAnchor != null)
            {
                if (currentModelInstance != null) Destroy(currentModelInstance);
                if (paddle != null && paddle.modelPrefab != null)
                {
                    currentModelInstance = Instantiate(paddle.modelPrefab, modelAnchor);
                    currentModelInstance.transform.localPosition = Vector3.zero;
                    currentModelInstance.transform.localRotation = Quaternion.identity;
                    currentModelInstance.transform.localScale = Vector3.one;
                }
            }

            if (UIManager.Instance != null)
                UIManager.Instance.RefreshPaddleHud(EquippedPaddle, AbilityCharge01);
        }

        public void ResetForRound()
        {
            swingTimer = 0f;
            hitCooldown = 0f;
            frostTimer = 0f;
            frostFactor = 1f;
            IsChronoSnapActive = false;
            chronoTimer = 0f;
            if (FeelManager.Instance != null)
                FeelManager.Instance.SetAbilityTimeScale(false);
        }

        public void ApplyFrostSlow(float factor, float duration)
        {
            frostFactor = Mathf.Clamp(factor, 0.35f, 1f);
            frostTimer = Mathf.Max(frostTimer, duration);
            if (UIManager.Instance != null)
                UIManager.Instance.ShowCallout("CHILLED!", Palette.FrostIce);
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            float dt = Time.unscaledDeltaTime;
            if (hitCooldown > 0f) hitCooldown -= dt;
            if (swingTimer > 0f) swingTimer -= dt;

            if (frostTimer > 0f)
            {
                frostTimer -= Time.deltaTime;
                if (frostTimer <= 0f) frostFactor = 1f;
            }

            if (IsChronoSnapActive)
            {
                chronoTimer -= dt;
                if (chronoTimer <= 0f)
                {
                    IsChronoSnapActive = false;
                    if (FeelManager.Instance != null)
                        FeelManager.Instance.SetAbilityTimeScale(false);
                }
            }

            ReadMouseAndMove(dt);
            ReadClickAndAbilityInput();
            CheckBallCollision();
            AnimatePaddlePose();
        }

        private void ReadMouseAndMove(float dt)
        {
            if (mainCamera == null) mainCamera = Camera.main;
            Mouse mouse = Mouse.current;
            if (mainCamera != null && mouse != null)
            {
                Vector2 screenPos = mouse.position.ReadValue();
                Ray ray = mainCamera.ScreenPointToRay(screenPos);
                Plane hitPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, paddlePlaneZ));
                if (hitPlane.Raycast(ray, out float enter) && enter > 0.1f && enter < 30f)
                {
                    Vector3 worldHit = ray.GetPoint(enter);
                    targetPos.x = Mathf.Clamp(worldHit.x, minX, maxX);
                    targetPos.y = Mathf.Clamp(worldHit.y, minY, maxY);
                    targetPos.z = paddlePlaneZ;
                }
            }

            float speed = followSmooth * frostFactor;
            prevPos = transform.position;
            transform.position = Vector3.Lerp(transform.position, targetPos, 1f - Mathf.Exp(-speed * dt));
            if (dt > 0.0001f)
                paddleVelocity = (transform.position - prevPos) / dt;
        }

        private void ReadClickAndAbilityInput()
        {
            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            bool fireSwing = (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (fireSwing && swingTimer <= 0.05f)
            {
                swingTimer = swingDuration;
                TriggerPop();
            }

            bool fireAbility = (mouse != null && mouse.rightButton.wasPressedThisFrame) ||
                               (kb != null && (kb.qKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame));
            if (fireAbility)
            {
                TryActivateAbility();
            }
        }

        public bool TryActivateAbility()
        {
            if (EquippedPaddle == null || !EquippedPaddle.hasAbility) return false;
            if (AbilityCharge01 < 0.999f) return false;

            AbilityCharge01 = 0f;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayAbility();
            if (VfxManager.Instance != null)
                VfxManager.Instance.EmitBurst(transform.position, EquippedPaddle.GetAccentColor(), 20, 1.35f, 1.15f);

            if (EquippedPaddle.kind == PaddleKind.Pendulum)
            {
                IsChronoSnapActive = true;
                chronoTimer = 1.45f;
                if (FeelManager.Instance != null)
                    FeelManager.Instance.SetAbilityTimeScale(true, 0.30f);
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowCallout("CHRONO-SNAP!", Palette.GiltAccent);
                    UIManager.Instance.FlashScreen(Palette.GiltAccent, 0.25f, 0.2f);
                }
            }
            else if (EquippedPaddle.kind == PaddleKind.Prism)
            {
                IsMirageSplitPrimed = true;
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowCallout("MIRAGE SPLIT PRIMED!", Palette.PrismCyan);
                    UIManager.Instance.FlashScreen(Palette.PrismCyan, 0.22f, 0.18f);
                }
            }
            else if (EquippedPaddle.kind == PaddleKind.Anvil)
            {
                IsMoltenPrimed = true;
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowCallout("MOLTEN SHATTER PRIMED!", Palette.MagmaGlow);
                    UIManager.Instance.FlashScreen(Palette.MagmaGlow, 0.24f, 0.18f);
                }
            }
            else if (EquippedPaddle.kind == PaddleKind.Eclipse)
            {
                IsVoidSmashPrimed = true;
                if (ball != null && ball.IsInPlay && ball.HeadingToPlayer)
                {
                    // Instant Blink-Return right onto the incoming ball!
                    Vector3 bp = ball.transform.position;
                    targetPos = new Vector3(Mathf.Clamp(bp.x, minX, maxX), Mathf.Clamp(bp.y, minY, maxY), paddlePlaneZ);
                    transform.position = targetPos;
                    ExecutePlayerReturn(isPerfect: true);
                }
                else if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowCallout("VOID SMASH PRIMED!", Palette.VoidGlow);
                    UIManager.Instance.FlashScreen(Palette.VoidGlow, 0.26f, 0.20f);
                }
            }

            if (UIManager.Instance != null)
                UIManager.Instance.RefreshPaddleHud(EquippedPaddle, AbilityCharge01);
            return true;
        }

        private void CheckBallCollision()
        {
            if (ball == null || !ball.IsInPlay || !ball.HeadingToPlayer || hitCooldown > 0f)
                return;

            Vector3 bPos = ball.transform.position;
            float dz = bPos.z - paddlePlaneZ;
            if (dz < -0.58f || dz > 0.72f)
                return;

            float bonusR = EquippedPaddle != null ? EquippedPaddle.hitRadiusBonus : 0f;
            float distXY = Vector2.Distance(new Vector2(bPos.x, bPos.y), new Vector2(transform.position.x, transform.position.y));
            bool isSwinging = swingTimer > 0f;

            if (isSwinging && distXY <= strikeRadiusXY + bonusR)
            {
                bool isPerfect = swingTimer >= (swingDuration - perfectWindow) || IsChronoSnapActive;
                ExecutePlayerReturn(isPerfect);
            }
            else if (!isSwinging && distXY <= passiveBlockRadiusXY + bonusR && Mathf.Abs(dz) <= 0.30f)
            {
                ExecutePlayerReturn(false);
            }
        }

        /// <summary>
        /// Programmatic hit hook used for normal collisions and clean Play Mode verification.
        /// </summary>
        public void ExecutePlayerReturn(bool isPerfect)
        {
            if (ball == null || !ball.IsInPlay) return;
            hitCooldown = hitCooldownSeconds;

            bool consumedChrono = IsChronoSnapActive;
            if (consumedChrono)
            {
                IsChronoSnapActive = false;
                chronoTimer = 0f;
                if (FeelManager.Instance != null)
                    FeelManager.Instance.SetAbilityTimeScale(false);
                isPerfect = true;
            }

            bool spawnDecoys = IsMirageSplitPrimed;
            bool moltenIgnite = IsMoltenPrimed || (EquippedPaddle != null && EquippedPaddle.kind == PaddleKind.Anvil && isPerfect);
            bool voidSmash = IsVoidSmashPrimed;
            IsMirageSplitPrimed = false;
            IsMoltenPrimed = false;
            IsVoidSmashPrimed = false;
            if (voidSmash) isPerfect = true;

            // Aim placement based on paddle X + mouse flick so sharp cross-court smashes beat the boss!
            float aimX = Mathf.Clamp(transform.position.x * 0.92f + paddleVelocity.x * 0.22f, -1.48f, 1.48f);
            float baseSpeed = (isPerfect ? 10.2f : 8.6f) + (EquippedPaddle != null ? EquippedPaddle.returnSpeedBonus : 0f);
            if (consumedChrono) baseSpeed += 2.2f;
            if (voidSmash) baseSpeed += 2.6f;

            ball.ReturnShot(transform.position + Vector3.forward * 0.18f, towardBoss: true, aimX, baseSpeed, isPerfect, spawnDecoys, moltenIgnite, voidSmash);

            // Apply frost chill to player if returning a Frost ball without Perfect timing
            if (!isPerfect && ball.CurrentBallType != null && ball.CurrentBallType.frostDuration > 0f)
            {
                ApplyFrostSlow(ball.CurrentBallType.frostSlowFactor, ball.CurrentBallType.frostDuration * 0.65f);
            }

            // Charge equipped Boss paddle ability
            if (EquippedPaddle != null && EquippedPaddle.hasAbility)
            {
                float chargeGain = (isPerfect ? 1.5f : 1.0f) / Mathf.Max(1, EquippedPaddle.chargeHitsRequired);
                AbilityCharge01 = Mathf.Clamp01(AbilityCharge01 + chargeGain);
                if (UIManager.Instance != null)
                    UIManager.Instance.RefreshPaddleHud(EquippedPaddle, AbilityCharge01);
            }

            TriggerPop();

            if (isPerfect)
            {
                if (GameManager.Instance != null) GameManager.Instance.RegisterPerfectHit();
                if (AudioManager.Instance != null) AudioManager.Instance.PlayPerfectSmash();
                if (FeelManager.Instance != null) FeelManager.Instance.OnPerfectSmash(ball.transform.position);
                if (UIManager.Instance != null)
                {
                    string callout = voidSmash ? "ECLIPSE VOID SMASH!"
                        : moltenIgnite ? "MOLTEN ANVIL SMASH!"
                        : consumedChrono ? "CHRONO SMASH!"
                        : "PERFECT SMASH!";
                    Color col = voidSmash ? Palette.VoidGlow : moltenIgnite ? Palette.MagmaGlow : Palette.GiltAccent;
                    UIManager.Instance.ShowCallout(callout, col);
                }
            }
            else
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayPaddleHit(ball.RallyCount, isBoss: false);
                if (VfxManager.Instance != null)
                    VfxManager.Instance.EmitBurst(ball.transform.position, Palette.PlayerTerracotta, 10, 0.95f, 0.85f);
                if (FeelManager.Instance != null) FeelManager.Instance.TriggerShake(0.06f);
            }

            if (UIManager.Instance != null && GameManager.Instance != null)
                UIManager.Instance.RefreshRallyHud(ball.RallyCount, ball.ComputeCurrentDamage(GameManager.Instance.basePlayerDamage, EquippedPaddle != null ? EquippedPaddle.damageBonus : 0f));
        }

        private void AnimatePaddlePose()
        {
            if (modelAnchor == null) return;
            float swingT = swingTimer > 0f ? 1f - (swingTimer / swingDuration) : 0f;
            float lungeZ = swingTimer > 0f ? Mathf.Sin(swingT * Mathf.PI) * 0.34f : 0f;
            float swingPitch = swingTimer > 0f ? Mathf.Sin(swingT * Mathf.PI) * 26f : 0f;
            float rollTilt = Mathf.Clamp(-transform.position.x * 16f - paddleVelocity.x * 1.6f, -38f, 38f);

            modelAnchor.localPosition = new Vector3(0f, 0f, lungeZ);
            modelAnchor.localRotation = Quaternion.Euler(swingPitch, 0f, rollTilt);
        }

        private void TriggerPop()
        {
            if (modelAnchor == null) return;
            if (popRoutine != null) StopCoroutine(popRoutine);
            popRoutine = StartCoroutine(PopCoroutine());
        }

        private IEnumerator PopCoroutine()
        {
            yield return Ease.Tween(0.08f, t =>
            {
                if (modelAnchor != null) modelAnchor.localScale = baseAnchorScale * Mathf.Lerp(1f, 1.22f, t);
            }, Ease.OutBack, unscaled: true);
            yield return Ease.Tween(0.10f, t =>
            {
                if (modelAnchor != null) modelAnchor.localScale = baseAnchorScale * Mathf.Lerp(1.22f, 1f, t);
            }, Ease.OutCubic, unscaled: true);
            if (modelAnchor != null) modelAnchor.localScale = baseAnchorScale;
            popRoutine = null;
        }
    }
}
