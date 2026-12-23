using System.Collections;
using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Expressive, readable Boss AI & procedural surreal character animator.
    /// Tuned so Boss #1 is 100% beatable with the Plain starter paddle via placement & timing,
    /// while Boss #2 ramps up with Mirage Decoys and Portal Rails!
    /// </summary>
    public class BossController : MonoBehaviour
    {
        [Header("References")]
        public BallController ball;
        public Transform characterAnchor;
        public Transform paddleAnchor;

        [Header("Positioning")]
        public float bossStandZ = 3.35f;
        public float bossPaddleZ = 2.72f;
        public float paddleHitRadiusXY = 0.54f;

        public BossData CurrentBoss { get; private set; }

        private GameObject characterInstance;
        private GameObject paddleInstance;
        private Transform headPart;
        private Transform haloPart;
        private Transform leftPauldron;
        private Transform rightPauldron;

        private Vector3 paddlePos;
        private float targetTrackX;
        private float reactionTimer;
        private float hitCooldown;
        private float recoilTimer;
        private float frostTimer;
        private float frostFactor = 1f;
        private float swingAnimTimer;
        private bool isServing;
        private Coroutine serveRoutine;
        private Vector3 baseCharScale = Vector3.one;

        private void Awake()
        {
            paddlePos = new Vector3(0f, 1.48f, bossPaddleZ);
            if (characterAnchor != null) baseCharScale = characterAnchor.localScale;
        }

        public void LoadBoss(BossData boss)
        {
            CurrentBoss = boss;
            StopServe();
            frostTimer = 0f;
            frostFactor = 1f;
            hitCooldown = 0f;
            recoilTimer = 0f;
            paddlePos = new Vector3(0f, 1.48f, bossPaddleZ);
            targetTrackX = 0f;

            if (characterAnchor != null)
            {
                if (characterInstance != null) Destroy(characterInstance);
                headPart = haloPart = leftPauldron = rightPauldron = null;

                if (boss != null && boss.bossModelPrefab != null)
                {
                    characterInstance = Instantiate(boss.bossModelPrefab, characterAnchor);
                    characterInstance.transform.localPosition = Vector3.zero;
                    characterInstance.transform.localRotation = Quaternion.identity;
                    characterInstance.transform.localScale = Vector3.one;

                    // Cache articulated Blender child parts for living idle & tracking animation
                    foreach (Transform t in characterInstance.GetComponentsInChildren<Transform>())
                    {
                        string n = t.name.ToLowerInvariant();
                        if (n.Contains("head")) headPart = t;
                        else if (n.Contains("halo")) haloPart = t;
                        else if (n.Contains("leftpauldron")) leftPauldron = t;
                        else if (n.Contains("rightpauldron")) rightPauldron = t;
                    }
                }
            }

            if (paddleAnchor != null)
            {
                if (paddleInstance != null) Destroy(paddleInstance);
                if (boss != null && boss.bossPaddle != null && boss.bossPaddle.modelPrefab != null)
                {
                    paddleInstance = Instantiate(boss.bossPaddle.modelPrefab, paddleAnchor);
                    paddleInstance.transform.localPosition = Vector3.zero;
                    paddleInstance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    paddleInstance.transform.localScale = Vector3.one;
                }
            }
        }

        public void StopServe()
        {
            if (serveRoutine != null)
            {
                StopCoroutine(serveRoutine);
                serveRoutine = null;
            }
            isServing = false;
        }

        public void BeginTelegraphedServe(BallTypeData nextBall, bool announceShift)
        {
            StopServe();
            serveRoutine = StartCoroutine(TelegraphedServeCoroutine(nextBall, announceShift));
        }

        private IEnumerator TelegraphedServeCoroutine(BallTypeData nextBall, bool announceShift)
        {
            isServing = true;
            if (ball != null)
            {
                ball.ClearAllDecoys();
                ball.SetBallType(nextBall);
            }

            if (AudioManager.Instance != null && announceShift)
                AudioManager.Instance.PlayBallShift();

            if (UIManager.Instance != null && nextBall != null)
            {
                UIManager.Instance.RefreshBallHud(nextBall);
                if (announceShift)
                    UIManager.Instance.ShowCallout($"BALL SHIFT: {nextBall.displayName.ToUpperInvariant()}", nextBall.GetColor());
            }

            float serveDelay = announceShift ? 1.15f : 0.75f;
            float elapsed = 0f;
            float startX = Random.Range(-0.55f, 0.55f);

            while (elapsed < serveDelay)
            {
                if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
                {
                    yield return null;
                    continue;
                }

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / serveDelay);
                paddlePos.x = Mathf.Lerp(paddlePos.x, startX, Time.deltaTime * 5f);
                paddlePos.y = 1.48f + Mathf.Sin(t * Mathf.PI * 2f) * 0.08f;

                if (ball != null)
                {
                    float pulse = 1.0f + Mathf.Sin(t * Mathf.PI * 5f) * 0.16f * (1f - t);
                    Vector3 holdPos = new Vector3(paddlePos.x, paddlePos.y + 0.34f, bossPaddleZ - 0.28f);
                    ball.HoldAt(holdPos, pulse);
                }
                yield return null;
            }

            if (ball != null && GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
            {
                swingAnimTimer = 0.25f;
                float serveSpeed = CurrentBoss != null ? CurrentBoss.returnSpeedBase * 0.90f : 7.0f;
                Vector3 launchPos = new Vector3(paddlePos.x, 1.56f, bossPaddleZ - 0.25f);
                ball.LaunchServe(launchPos, towardPlayer: true, speed: serveSpeed);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayPaddleHit(0, isBoss: true);
                if (VfxManager.Instance != null && nextBall != null)
                    VfxManager.Instance.EmitBurst(launchPos, nextBall.GetColor(), 10, 0.9f, 0.9f);
            }

            isServing = false;
            serveRoutine = null;
        }

        public void TriggerDamageRecoil()
        {
            recoilTimer = 0.42f;
            StartCoroutine(RecoilScalePop());
        }

        private IEnumerator RecoilScalePop()
        {
            yield return Ease.Tween(0.09f, t =>
            {
                if (characterAnchor != null) characterAnchor.localScale = new Vector3(baseCharScale.x * (1f + 0.14f * t), baseCharScale.y * (1f - 0.12f * t), baseCharScale.z * (1f + 0.14f * t));
            }, Ease.OutCubic, unscaled: true);
            yield return Ease.Tween(0.24f, t =>
            {
                if (characterAnchor != null) characterAnchor.localScale = Vector3.Lerp(characterAnchor.localScale, baseCharScale, t);
            }, Ease.OutBack, unscaled: true);
            if (characterAnchor != null) characterAnchor.localScale = baseCharScale;
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
                return;

            float dt = Time.deltaTime;
            if (hitCooldown > 0f) hitCooldown -= dt;
            if (recoilTimer > 0f) recoilTimer -= dt;
            if (swingAnimTimer > 0f) swingAnimTimer -= dt;

            if (frostTimer > 0f)
            {
                frostTimer -= dt;
                if (frostTimer <= 0f) frostFactor = 1f;
            }

            bool isPlaying = GameManager.Instance != null && GameManager.Instance.State == GameState.Playing;

            if (isPlaying && !isServing && CurrentBoss != null)
            {
                TrackBall(dt);
                CheckBossHit();
            }
            else if (!isPlaying)
            {
                paddlePos.x = Mathf.Lerp(paddlePos.x, Mathf.Sin(Time.unscaledTime * 0.8f) * 0.45f, dt * 3f);
            }

            AnimateCharacter(dt);
        }

        private void TrackBall(float dt)
        {
            if (ball == null || !ball.IsInPlay)
            {
                targetTrackX = Mathf.Lerp(targetTrackX, 0f, dt * 2.2f);
            }
            else if (!ball.HeadingToPlayer)
            {
                reactionTimer -= dt;
                if (reactionTimer <= 0f)
                {
                    reactionTimer = CurrentBoss.reactionLag;
                    Vector3 predicted = ball.PredictLandingAtZ(bossPaddleZ);
                    // Slight deliberate error increases on fast rallies & Perfect Smashes so player skill breaks the boss's guard!
                    float fatigueErr = CurrentBoss.trackingError + (ball.LastHitWasPerfect ? 0.24f : 0f) + Mathf.Min(ball.RallyCount * 0.025f, 0.20f);
                    targetTrackX = Mathf.Clamp(predicted.x + Random.Range(-fatigueErr, fatigueErr), -1.62f, 1.62f);
                }
            }
            else
            {
                // Drift calmly back toward center while waiting for player return
                targetTrackX = Mathf.Lerp(targetTrackX, ball.transform.position.x * 0.35f, dt * 2.0f);
            }

            float maxSpeed = CurrentBoss.moveSpeed * frostFactor;
            // Perfect Smashes and sustained rallies break through boss guard so angled placement scores cleanly!
            if (ball != null && ball.IsInPlay && !ball.HeadingToPlayer)
            {
                if (ball.LastHitWasPerfect)
                    maxSpeed *= 0.60f;
                if (ball.RallyCount >= 4)
                    maxSpeed *= Mathf.Max(0.68f, 1f - (ball.RallyCount - 3) * 0.05f);
            }

            paddlePos.x = Mathf.MoveTowards(paddlePos.x, targetTrackX, maxSpeed * dt);
            float desiredY = (ball != null && ball.IsInPlay && !ball.HeadingToPlayer)
                ? Mathf.Clamp(ball.transform.position.y, 1.20f, 1.98f)
                : 1.48f;
            paddlePos.y = Mathf.Lerp(paddlePos.y, desiredY, dt * 7f);
            paddlePos.z = bossPaddleZ;
        }

        private void CheckBossHit()
        {
            if (ball == null || !ball.IsInPlay || ball.HeadingToPlayer || hitCooldown > 0f || CurrentBoss == null)
                return;

            Vector3 bPos = ball.transform.position;
            float dz = bossPaddleZ - bPos.z;
            if (dz < -0.35f || dz > 0.45f)
                return;

            float distXY = Vector2.Distance(new Vector2(bPos.x, bPos.y), new Vector2(paddlePos.x, paddlePos.y));
            if (distXY <= paddleHitRadiusXY)
            {
                hitCooldown = 0.35f;
                swingAnimTimer = 0.26f;

                // Frost ball chills the boss when they block it!
                if (ball.CurrentBallType != null && ball.CurrentBallType.frostDuration > 0f)
                {
                    frostFactor = ball.CurrentBallType.frostSlowFactor;
                    frostTimer = ball.CurrentBallType.frostDuration;
                }

                bool chargedShot = Random.value < CurrentBoss.chargeShotChance;
                bool spawnDecoys = CurrentBoss.decoySplitChance > 0f && Random.value < CurrentBoss.decoySplitChance;
                float aimX = Random.Range(-1.25f, 1.25f);
                float returnSpeed = CurrentBoss.returnSpeedBase + (chargedShot ? 1.15f : 0f);

                ball.ReturnShot(paddlePos - Vector3.forward * 0.16f, towardBoss: false, aimX, returnSpeed, chargedShot, spawnDecoys);

                if (AudioManager.Instance != null) AudioManager.Instance.PlayPaddleHit(ball.RallyCount, isBoss: true);
                if (VfxManager.Instance != null)
                    VfxManager.Instance.EmitBurst(paddlePos, CurrentBoss.GetAccentColor(), chargedShot ? 16 : 9, 1.1f, 0.95f);

                if (spawnDecoys && UIManager.Instance != null)
                    UIManager.Instance.ShowCallout("MIRAGE VOLLEY!", Palette.PrismCyan);
            }
        }

        private void AnimateCharacter(float dt)
        {
            float t = Time.unscaledTime;
            float bobY = Mathf.Sin(t * 2.1f) * 0.06f;
            float recoilZ = recoilTimer > 0f ? Mathf.Sin((recoilTimer / 0.42f) * Mathf.PI) * 0.45f : 0f;

            if (characterAnchor != null)
            {
                Vector3 charPos = new Vector3(paddlePos.x * 0.52f, bobY, bossStandZ + recoilZ);
                characterAnchor.position = Vector3.Lerp(characterAnchor.position, charPos, 1f - Mathf.Exp(-8f * dt));
                float leanZ = Mathf.Clamp((characterAnchor.position.x - paddlePos.x) * 8f, -12f, 12f);
                characterAnchor.rotation = Quaternion.Euler(recoilTimer > 0f ? -12f : 0f, 0f, leanZ);
            }

            if (haloPart != null)
            {
                haloPart.Rotate(0f, 0f, 24f * dt, Space.Self);
            }

            if (headPart != null && ball != null)
            {
                float yaw = Mathf.Clamp((ball.transform.position.x - paddlePos.x) * 14f, -26f, 26f);
                headPart.localRotation = Quaternion.Lerp(headPart.localRotation, Quaternion.Euler(0f, yaw, 0f), dt * 6f);
            }

            if (leftPauldron != null)
                leftPauldron.localPosition = new Vector3(leftPauldron.localPosition.x, leftPauldron.localPosition.y, Mathf.Sin(t * 2.5f) * 0.03f);
            if (rightPauldron != null)
                rightPauldron.localPosition = new Vector3(rightPauldron.localPosition.x, rightPauldron.localPosition.y, Mathf.Cos(t * 2.5f) * 0.03f);

            if (paddleAnchor != null)
            {
                float lunge = swingAnimTimer > 0f ? Mathf.Sin((1f - swingAnimTimer / 0.26f) * Mathf.PI) * -0.35f : 0f;
                paddleAnchor.position = new Vector3(paddlePos.x, paddlePos.y, paddlePos.z + lunge);
                paddleAnchor.rotation = Quaternion.Euler(swingAnimTimer > 0f ? -22f : 0f, 0f, -paddlePos.x * 14f);
            }
        }
    }
}
