using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RallyMonarch
{
    /// <summary>
    /// Mouse-aimed, click-to-smash 3D paddle controller (no WASD).
    /// Supports:
    /// - Legacy single-ability paddles + new 3-Move Boss Moveset Paddles (Timekeeper: Stop, Rewind, Skip)
    /// - Layout-independent physical scan-code keys (Q/W/E on QWERTY -> automatically A/Z/E on AZERTY!)
    /// - Complete freeze lock during Boss Time Stop
    /// - Live ticking clock hands on the White Antique Pocket-Watch Timekeeper Paddle
    /// </summary>
    public class PlayerPaddleController : MonoBehaviour
    {
        [Header("References")]
        public Camera mainCamera;
        public BallController ball;
        public Transform modelAnchor;

        [Header("Plane & Feel")]
        public float paddlePlaneZ = -3.32f;
        public float minX = -2.45f;
        public float maxX = 2.45f;
        public float minY = 0.92f;
        public float maxY = 2.55f;
        public float followSmooth = 22f;
        public float swingDuration = 0.24f;
        public float swingCooldown = 0.24f;
        public float swingCooldownOnHit = 0.14f;
        public float perfectWindow = 0.095f;
        public float strikeRadiusXY = 0.60f;
        public float passiveBlockRadiusXY = 0.46f;
        public float hitCooldownSeconds = 0.28f;
        public float baseReturnSpeed = 11.8f;
        public float perfectReturnSpeed = 13.4f;
        public float flickAimAuthority = 0.56f;
        public float perfectFlickBonus = 1.18f;
        public float contactEdgeSteer = 0.95f;
        public float instantReturnBackTolerance = 0.25f;

        [Header("Runtime State")]
        public PaddleData EquippedPaddle { get; private set; }
        public float AbilityCharge01 { get; private set; }
        public bool IsFrozenByBossTimeStop { get; private set; }
        public bool IsPlayerTimeStopActive { get; private set; }

        public float Slot1CooldownRemaining => slot1Cd;
        public float Slot2CooldownRemaining => slot2Cd;
        public float Slot3CooldownRemaining => slot3Cd;

        private Vector3 targetPos;
        private Vector3 prevPos;
        private Vector3 paddleVelocity;
        private float smoothedFlickVelX;
        private float recentFlickVelX;
        private float recentFlickTimer;
        private float swingTimer;
        private float swingCooldownTimer;
        private float hitCooldown;
        private float playerTimeStopTimer;
        private float slot1Cd;
        private float slot2Cd;
        private float slot3Cd;

        private GameObject currentModelInstance;
        private Transform paddleMinHand;
        private Transform paddleHourHand;
        private Coroutine popRoutine;
        private Vector3 baseAnchorScale = Vector3.one;

        private void Awake()
        {
            targetPos = new Vector3(0f, 1.42f, paddlePlaneZ);
            transform.position = targetPos;
            prevPos = targetPos;
            if (modelAnchor != null) baseAnchorScale = modelAnchor.localScale;
        }

        /// <summary>
        /// Reads localized display labels for the 3 physical top-row left-hand keys:
        /// Automatically returns "Q"/"W"/"E" on QWERTY and "A"/"Z"/"E" on AZERTY!
        /// </summary>
        public static void GetPhysicalSlotKeyLabels(out string k1, out string k2, out string k3)
        {
            k1 = "Q";
            k2 = "W";
            k3 = "E";
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (!string.IsNullOrEmpty(kb.qKey.displayName)) k1 = kb.qKey.displayName.ToUpperInvariant();
            if (!string.IsNullOrEmpty(kb.wKey.displayName)) k2 = kb.wKey.displayName.ToUpperInvariant();
            if (!string.IsNullOrEmpty(kb.eKey.displayName)) k3 = kb.eKey.displayName.ToUpperInvariant();
        }

        public void EquipPaddle(PaddleData paddle)
        {
            EquippedPaddle = paddle;
            AbilityCharge01 = 0f;
            slot1Cd = slot2Cd = slot3Cd = 0f;
            ClearAllMoveStates();

            if (modelAnchor != null)
            {
                if (currentModelInstance != null) Destroy(currentModelInstance);
                paddleMinHand = paddleHourHand = null;

                if (paddle != null && paddle.modelPrefab != null)
                {
                    currentModelInstance = Instantiate(paddle.modelPrefab, modelAnchor);
                    currentModelInstance.transform.localPosition = Vector3.zero;
                    currentModelInstance.transform.localRotation = Quaternion.identity;
                    currentModelInstance.transform.localScale = Vector3.one;

                    foreach (Transform t in currentModelInstance.GetComponentsInChildren<Transform>())
                    {
                        string n = t.name.ToLowerInvariant();
                        if (n.Contains("clockhand_min")) paddleMinHand = t;
                        else if (n.Contains("clockhand_hour")) paddleHourHand = t;
                    }
                }
            }

            RefreshPaddleHudNow();
        }

        public void SetFrozenByBossTimeStop(bool frozen)
        {
            IsFrozenByBossTimeStop = frozen;
            if (frozen)
            {
                paddleVelocity = Vector3.zero;
                smoothedFlickVelX = 0f;
                recentFlickVelX = 0f;
                recentFlickTimer = 0f;
            }
        }

        public void ClearAllMoveStates()
        {
            IsFrozenByBossTimeStop = false;
            EndPlayerTimeStop(playSound: false);

            if (FeelManager.Instance != null)
                FeelManager.Instance.SetAbilityTimeScale(false);
        }

        public void ResetForRound(bool resetCharge = false)
        {
            swingTimer = 0f;
            swingCooldownTimer = 0f;
            hitCooldown = 0f;
            smoothedFlickVelX = 0f;
            recentFlickVelX = 0f;
            recentFlickTimer = 0f;
            ClearAllMoveStates();

            if (resetCharge)
            {
                AbilityCharge01 = 0f;
                slot1Cd = slot2Cd = slot3Cd = 0f;
            }

            RefreshPaddleHudNow();
        }

        private void RefreshPaddleHudNow()
        {
            if (UIManager.Instance == null || EquippedPaddle == null) return;
            if (EquippedPaddle.usesThreeMoveKit)
                UIManager.Instance.RefreshThreeMovePaddleHud(EquippedPaddle, slot1Cd, slot2Cd, slot3Cd);
            else
                UIManager.Instance.RefreshPaddleHud(EquippedPaddle, AbilityCharge01);
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            float unscaledDt = Time.unscaledDeltaTime;
            float scaledDt = Time.deltaTime;

            if (hitCooldown > 0f) hitCooldown -= unscaledDt;
            if (swingTimer > 0f) swingTimer -= unscaledDt;
            if (swingCooldownTimer > 0f) swingCooldownTimer -= unscaledDt;

            // Tick 3-move cooldowns cleanly
            if (EquippedPaddle != null && EquippedPaddle.usesThreeMoveKit)
            {
                bool changed = false;
                if (slot1Cd > 0f) { slot1Cd = Mathf.Max(0f, slot1Cd - scaledDt); changed = true; }
                if (slot2Cd > 0f) { slot2Cd = Mathf.Max(0f, slot2Cd - scaledDt); changed = true; }
                if (slot3Cd > 0f) { slot3Cd = Mathf.Max(0f, slot3Cd - scaledDt); changed = true; }
                if (changed) RefreshPaddleHudNow();
            }

            if (IsPlayerTimeStopActive)
            {
                playerTimeStopTimer -= unscaledDt;
                if (playerTimeStopTimer <= 0f)
                    EndPlayerTimeStop(playSound: true);
            }

            // Live ticking clock hands on white Timekeeper pocket-watch paddle
            if (!IsFrozenByBossTimeStop)
            {
                float handDir = (ball != null && ball.IsRewinding) ? -4.5f : 1f;
                if (paddleMinHand != null) paddleMinHand.Rotate(0f, -65f * scaledDt * handDir, 0f, Space.Self);
                if (paddleHourHand != null) paddleHourHand.Rotate(0f, -14f * scaledDt * handDir, 0f, Space.Self);
            }

            // During Boss Time Stop, player is COMPLETELY FROZEN (no movement, no swing, no abilities)!
            if (IsFrozenByBossTimeStop)
            {
                AnimatePaddlePose();
                return;
            }

            ReadMouseAndMove(unscaledDt);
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

            prevPos = transform.position;
            transform.position = Vector3.Lerp(transform.position, targetPos, 1f - Mathf.Exp(-followSmooth * dt));

            if (dt > 0.0001f)
            {
                paddleVelocity = (transform.position - prevPos) / dt;
                float rawX = Mathf.Clamp(paddleVelocity.x, -10f, 10f);

                // Instant sign-flip reset so fakeouts (run left -> snap flick right) respond with zero lag!
                if (Mathf.Abs(rawX) > 0.55f && Mathf.Abs(recentFlickVelX) > 0.2f && Mathf.Sign(rawX) != Mathf.Sign(recentFlickVelX))
                {
                    recentFlickVelX = rawX;
                    recentFlickTimer = 0.065f;
                    smoothedFlickVelX = Mathf.Lerp(smoothedFlickVelX, rawX, 1f - Mathf.Exp(-34f * dt));
                }
                else
                {
                    float blend = Mathf.Abs(rawX) > Mathf.Abs(smoothedFlickVelX) ? 26f : 15f;
                    smoothedFlickVelX = Mathf.Lerp(smoothedFlickVelX, rawX, 1f - Mathf.Exp(-blend * dt));

                    if (Mathf.Abs(rawX) >= Mathf.Abs(recentFlickVelX) && Mathf.Abs(rawX) > 0.65f)
                    {
                        recentFlickVelX = rawX;
                        recentFlickTimer = 0.065f;
                    }
                    else if (recentFlickTimer > 0f)
                    {
                        recentFlickTimer -= dt;
                    }
                    else
                    {
                        recentFlickVelX = Mathf.Lerp(recentFlickVelX, smoothedFlickVelX, 1f - Mathf.Exp(-22f * dt));
                    }
                }
            }
        }

        private void ReadClickAndAbilityInput()
        {
            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            bool fireSwing = (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (fireSwing && swingCooldownTimer <= 0f)
            {
                swingTimer = swingDuration;
                swingCooldownTimer = swingCooldown;
                TriggerPop();
            }

            if (EquippedPaddle != null && EquippedPaddle.usesThreeMoveKit)
            {
                if (kb != null)
                {
                    // Layout-independent physical scan-code positions: Q/W/E on QWERTY == A/Z/E on AZERTY!
                    if (kb.qKey.wasPressedThisFrame) TryActivateThreeMoveSlot(1);
                    else if (kb.wKey.wasPressedThisFrame) TryActivateThreeMoveSlot(2);
                    else if (kb.eKey.wasPressedThisFrame) TryActivateThreeMoveSlot(3);
                }
                return;
            }

            bool fireAbility = (mouse != null && mouse.rightButton.wasPressedThisFrame) ||
                               (kb != null && (kb.qKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame));
            if (fireAbility)
            {
                TryActivateAbility();
            }
        }

        // =========================================================================
        // 3-MOVE BOSS MOVESET KIT — PLAYER'S UNLOCKED TIMEKEEPER PADDLE
        // Slot 1 (Q/A): Time Stop   | Slot 2 (W/Z): Time Rewind | Slot 3 (E/E): Time Skip
        // =========================================================================
        public bool TryActivateThreeMoveSlot(int slot)
        {
            if (EquippedPaddle == null || !EquippedPaddle.usesThreeMoveKit || IsFrozenByBossTimeStop)
                return false;

            if (EquippedPaddle.kind == PaddleKind.Timekeeper)
            {
                if (slot == 1) return TriggerPlayerTimeStop();
                if (slot == 2) return TriggerPlayerTimeRewind();
                if (slot == 3) return TriggerPlayerTimeSkip();
            }
            return false;
        }

        private bool TriggerPlayerTimeStop()
        {
            if (slot1Cd > 0f || IsPlayerTimeStopActive) return false;

            slot1Cd = EquippedPaddle.slot1Cooldown;
            IsPlayerTimeStopActive = true;
            playerTimeStopTimer = EquippedPaddle.abilityDuration > 0.2f ? EquippedPaddle.abilityDuration : 1.65f;

            if (FeelManager.Instance != null)
                FeelManager.Instance.SetAbilityTimeScale(true, EquippedPaddle.abilityTimeScale > 0.05f ? EquippedPaddle.abilityTimeScale : 0.34f);

            // Genuinely freezes the opponent boss completely!
            if (GameManager.Instance != null && GameManager.Instance.bossController != null)
                GameManager.Instance.bossController.SetFrozenByPlayerTimeStop(true);

            if (TimekeeperScreenEffects.Instance != null)
                TimekeeperScreenEffects.Instance.SetTimeStopActive(true, playerFrozen: false);
            if (TimekeeperArenaController.Instance != null)
                TimekeeperArenaController.Instance.SetVisualTimeFlow(0f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayTimeStopEngage();
            if (UIManager.Instance != null)
                UIManager.Instance.ShowCallout("YOUR TIME STOP!", Palette.GiltAccent);

            RefreshPaddleHudNow();
            return true;
        }

        private void EndPlayerTimeStop(bool playSound)
        {
            if (!IsPlayerTimeStopActive) return;
            IsPlayerTimeStopActive = false;
            playerTimeStopTimer = 0f;

            if (FeelManager.Instance != null)
                FeelManager.Instance.SetAbilityTimeScale(false);

            if (GameManager.Instance != null && GameManager.Instance.bossController != null)
                GameManager.Instance.bossController.SetFrozenByPlayerTimeStop(false);

            bool bossStillStopped = GameManager.Instance != null && GameManager.Instance.bossController != null && GameManager.Instance.bossController.IsBossTimeStopActive;
            if (!bossStillStopped)
            {
                if (TimekeeperScreenEffects.Instance != null)
                    TimekeeperScreenEffects.Instance.SetTimeStopActive(false);
                if (TimekeeperArenaController.Instance != null)
                    TimekeeperArenaController.Instance.SetVisualTimeFlow(1f);
            }

            if (playSound && AudioManager.Instance != null)
                AudioManager.Instance.PlayTimeStopRelease();
        }

        private bool TriggerPlayerTimeRewind()
        {
            if (slot2Cd > 0f || ball == null || !ball.IsInPlay || ball.IsRewinding || ball.HeadingToPlayer)
                return false;

            slot2Cd = EquippedPaddle.slot2Cooldown;

            float bossZ = (GameManager.Instance != null && GameManager.Instance.bossController != null)
                ? GameManager.Instance.bossController.bossPaddleZ : 2.72f;
            float oldPredictedX = ball.PredictLandingAtZ(bossZ).x;

            if (UIManager.Instance != null)
                UIManager.Instance.ShowCallout("«« YOUR TIME REWIND!", Palette.FromHex("#FF8A2B"));

            Vector3 rewindTarget = transform.position + Vector3.forward * 0.20f;
            ball.BeginRewind(rewindTarget, 0.34f, () =>
            {
                if (ball == null || GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                    return;

                // Redirect sharply to the OPPOSITE side away from where the boss was tracking!
                float oppSign = oldPredictedX >= 0f ? -1f : 1f;
                float newAimX = Mathf.Clamp(oppSign * Random.Range(1.30f, 1.90f), -1.90f, 1.90f);
                float speed = perfectReturnSpeed + (EquippedPaddle != null ? EquippedPaddle.returnSpeedBonus : 0f);

                ball.ReturnShot(transform.position + Vector3.forward * 0.18f, towardBoss: true, newAimX, speed, isPowerShot: true);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayPerfectSmash();

                // Genuinely fool the boss AI so it scrambles off-guard!
                if (GameManager.Instance.bossController != null)
                    GameManager.Instance.bossController.OnPlayerTimeRewindSurprise(oldPredictedX);
            });

            RefreshPaddleHudNow();
            return true;
        }

        private bool TriggerPlayerTimeSkip()
        {
            // Slot 3 is currently parked while Time Skip lives on the Chronos Orb!
            if (EquippedPaddle == null || string.IsNullOrEmpty(EquippedPaddle.slot3Name))
                return false;
            return false;
        }

        public bool TryActivateAbility()
        {
            if (EquippedPaddle == null || !EquippedPaddle.hasAbility || EquippedPaddle.usesThreeMoveKit) return false;
            if (AbilityCharge01 < 0.999f) return false;

            AbilityCharge01 = 0f;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayAbility();
            if (VfxManager.Instance != null)
                VfxManager.Instance.EmitBurst(transform.position, EquippedPaddle.GetAccentColor(), 20, 1.35f, 1.15f);

            RefreshPaddleHudNow();
            return true;
        }

        private void CheckBallCollision()
        {
            if (ball == null || !ball.IsInPlay || !ball.HeadingToPlayer || hitCooldown > 0f || ball.IsRewinding)
                return;

            Vector3 bPos = ball.transform.position;
            Vector3 prevPos = ball.PrevPosition;
            float dz = bPos.z - paddlePlaneZ;

            // Swept Z-plane crossing check prevents fast balls from tunneling past the paddle in 1 frame!
            bool crossedPlane = (prevPos.z >= paddlePlaneZ && bPos.z <= paddlePlaneZ);
            // Crisp, no-slip depth envelope (-0.50m behind to +0.62m in front)
            if (!crossedPlane && (dz < -0.50f || dz > 0.62f))
                return;

            Vector3 samplePos = bPos;
            if (crossedPlane && Mathf.Abs(prevPos.z - bPos.z) > 0.0001f)
            {
                float tPlane = Mathf.Clamp01((prevPos.z - paddlePlaneZ) / (prevPos.z - bPos.z));
                samplePos = Vector3.Lerp(prevPos, bPos, tPlane);
            }

            float bonusR = EquippedPaddle != null ? EquippedPaddle.hitRadiusBonus : 0f;
            // Slight vertical forgiveness (0.78x Y) compensates for overhead 3D camera bounce-height parallax
            float dx = samplePos.x - transform.position.x;
            float dy = (samplePos.y - transform.position.y) * 0.78f;
            float distXY = Mathf.Sqrt(dx * dx + dy * dy);
            bool isSwinging = swingTimer > 0f;

            if (isSwinging && distXY <= strikeRadiusXY + bonusR)
            {
                bool isPerfect = swingTimer >= (swingDuration - perfectWindow) || IsPlayerTimeStopActive;
                ExecutePlayerReturn(isPerfect);
            }
            else if (!isSwinging && distXY <= passiveBlockRadiusXY + bonusR && (crossedPlane || Mathf.Abs(dz) <= 0.52f))
            {
                ExecutePlayerReturn(false);
            }
        }

        public void ExecutePlayerReturn(bool isPerfect)
        {
            if (ball == null || !ball.IsInPlay || hitCooldown > 0f || ball.IsRewinding) return;
            hitCooldown = hitCooldownSeconds;
            swingTimer = swingDuration;
            swingCooldownTimer = Mathf.Min(swingCooldownTimer, swingCooldownOnHit);

            float aimX = ComputeShotAimX(isPerfect);
            float baseSpeed = (isPerfect ? perfectReturnSpeed : baseReturnSpeed) + (EquippedPaddle != null ? EquippedPaddle.returnSpeedBonus : 0f);

            ball.ReturnShot(transform.position + Vector3.forward * 0.18f, towardBoss: true, aimX, baseSpeed, isPerfect);

            // Reward Perfect Smashes with cooldown refund on boss-kit paddles or charge on single-ability paddles
            if (EquippedPaddle != null && EquippedPaddle.usesThreeMoveKit)
            {
                if (isPerfect && EquippedPaddle.perfectHitCooldownRefund > 0f)
                {
                    slot1Cd = Mathf.Max(0f, slot1Cd - EquippedPaddle.perfectHitCooldownRefund);
                    slot2Cd = Mathf.Max(0f, slot2Cd - EquippedPaddle.perfectHitCooldownRefund);
                    slot3Cd = Mathf.Max(0f, slot3Cd - EquippedPaddle.perfectHitCooldownRefund);
                    RefreshPaddleHudNow();
                }
            }
            else if (EquippedPaddle != null && EquippedPaddle.hasAbility)
            {
                float gain = isPerfect ? EquippedPaddle.perfectChargeGain : EquippedPaddle.normalChargeGain;
                float chargeGain = gain / Mathf.Max(1, EquippedPaddle.chargeHitsRequired);
                AbilityCharge01 = Mathf.Clamp01(AbilityCharge01 + chargeGain);
                RefreshPaddleHudNow();
            }

            TriggerPop();

            if (isPerfect)
            {
                if (GameManager.Instance != null) GameManager.Instance.RegisterPerfectHit();
                if (AudioManager.Instance != null) AudioManager.Instance.PlayPerfectSmash();
                if (FeelManager.Instance != null) FeelManager.Instance.OnPerfectSmash(ball.transform.position);
                if (UIManager.Instance != null)
                    UIManager.Instance.ShowCallout("PERFECT SMASH!", Palette.GiltAccent);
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

        private float ComputeShotAimX(bool isPerfect)
        {
            // Retain peak flick over the last ~65ms so crisp wrist whips aren't lost on a 5ms idle frame at high FPS
            float flickVelX = (recentFlickTimer > 0f && Mathf.Abs(recentFlickVelX) > Mathf.Abs(smoothedFlickVelX))
                ? recentFlickVelX
                : smoothedFlickVelX;

            // As flick strength ramps up, soften position anchor so wide defense can cleanly whip cross-court!
            float flickStrength01 = Mathf.Clamp01((Mathf.Abs(flickVelX) - 0.55f) / 3.8f);
            float posAnchor = Mathf.Lerp(0.78f, 0.28f, flickStrength01);

            float authority = flickAimAuthority * (isPerfect ? perfectFlickBonus : 1f);
            float maxFlickOffset = isPerfect ? 2.45f : 2.25f;
            float flickOffset = Mathf.Clamp(flickVelX * authority, -maxFlickOffset, maxFlickOffset);

            // Natural paddle-face edge angle (especially felt on calm/steady down-the-line blocks)
            float edgeOffset = 0f;
            if (ball != null)
            {
                float relX = Mathf.Clamp(ball.transform.position.x - transform.position.x, -0.45f, 0.45f);
                edgeOffset = relX * contactEdgeSteer * Mathf.Lerp(1f, 0.35f, flickStrength01);
            }

            return Mathf.Clamp(transform.position.x * posAnchor + flickOffset + edgeOffset, -1.90f, 1.90f);
        }

        private void AnimatePaddlePose()
        {
            if (modelAnchor == null) return;
            float swingT = swingTimer > 0f ? 1f - (swingTimer / swingDuration) : 0f;
            float lungeZ = swingTimer > 0f ? Mathf.Sin(swingT * Mathf.PI) * 0.34f : 0f;
            float swingPitch = swingTimer > 0f ? Mathf.Sin(swingT * Mathf.PI) * 26f : 0f;
            float yawAim = Mathf.Clamp(smoothedFlickVelX * 4.2f, -24f, 24f);
            float rollTilt = Mathf.Clamp(-transform.position.x * 16f - smoothedFlickVelX * 1.8f, -38f, 38f);

            modelAnchor.localPosition = new Vector3(0f, 0f, lungeZ);
            modelAnchor.localRotation = Quaternion.Euler(swingPitch, yawAim, rollTilt);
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
