using System.Collections;
using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Expressive Boss AI & procedural surreal character animator.
    /// - Full sideline reach (zero side blind spots!)
    /// - Genuine AI vulnerability to player Timekeeper moves (Time Stop freeze, Rewind surprise lag, Skip late read)
    /// - Full Boss #1: The Timekeeper Phase 1 (3 single moves) & Phase 2 (<50% HP, all 6 combos!) engine.
    /// </summary>
    public class BossController : MonoBehaviour
    {
        private enum TimekeeperPlan
        {
            None,
            // Phase 1 — Single Moves Only (Time Stop & Time Rewind; Time Skip is now on Chronos Orb!)
            SingleStop,
            SingleRewind,
            // Phase 2 — Combos (plus 30% chance to trigger Chronos Orb Snap after Stop/Rewind!)
            Combo_DoubleRewind,
            Combo_DoubleTimeStop,
            Combo_RewindThenStop,
            Combo_StopThenRewind
        }

        [Header("References")]
        public BallController ball;
        public Transform characterAnchor;
        public Transform paddleAnchor;

        [Header("Positioning")]
        public float bossStandZ = 4.05f;
        public float bossPaddleZ = 3.32f;
        public float paddleHitRadiusXY = 0.54f;

        public BossData CurrentBoss { get; private set; }
        public bool IsPhaseTwo { get; private set; }
        public bool IsFrozenByPlayerTimeStop { get; private set; }
        public bool IsBossTimeStopActive { get; private set; }

        private GameObject characterInstance;
        private GameObject paddleInstance;
        private Transform headPart;
        private Transform haloPart;
        private Transform coreGearPart;
        private Transform leftPauldron;
        private Transform rightPauldron;
        private Transform paddleMinHand;
        private Transform paddleHourHand;
        private Quaternion headBaseLocalRot = Quaternion.identity;
        private Quaternion haloBaseLocalRot = Quaternion.identity;
        private Quaternion coreBaseLocalRot = Quaternion.identity;
        private float haloSpinDeg;
        private float coreSpinDeg;

        private Vector3 paddlePos;
        private float targetTrackX;
        private float reactionTimer;
        private float shotTrackingOffset;
        private int lastTrackedRallyCount = -1;
        private float rallyGuardPressure;
        private float hitCooldown;
        private float recoilTimer;
        private float swingAnimTimer;
        private float surpriseDelayTimer; // Real AI vulnerability lag from player Rewind/Skip!
        private bool isServing;
        private Coroutine serveRoutine;
        private Vector3 baseCharScale = Vector3.one;

        // Timekeeper Boss Move & Combo State Machine
        private TimekeeperPlan activePlan = TimekeeperPlan.None;
        private int planStage;
        private float moveCooldownTimer;
        private float lastAimedX;

        // Cycle-based weighted bags (1.0 -> 0.5 -> 0.0; reset only when every move in the bag hits 0.0)
        private readonly float[] singleMoveWeights = { 1f, 1f };
        private readonly float[] comboMoveWeights = { 1f, 1f, 1f, 1f };
        private static readonly TimekeeperPlan[] SingleMoves =
        {
            TimekeeperPlan.SingleStop,
            TimekeeperPlan.SingleRewind
        };
        private static readonly TimekeeperPlan[] ComboMoves =
        {
            TimekeeperPlan.Combo_DoubleRewind,
            TimekeeperPlan.Combo_DoubleTimeStop,
            TimekeeperPlan.Combo_RewindThenStop,
            TimekeeperPlan.Combo_StopThenRewind
        };

        private void Awake()
        {
            paddlePos = new Vector3(0f, 1.48f, bossPaddleZ);
            if (characterAnchor != null) baseCharScale = characterAnchor.localScale;
        }

        public void LoadBoss(BossData boss)
        {
            CurrentBoss = boss;
            IsPhaseTwo = false;
            IsFrozenByPlayerTimeStop = false;
            StopServe();
            ClearBossTimeEffects();

            hitCooldown = 0f;
            recoilTimer = 0f;
            surpriseDelayTimer = 0f;
            moveCooldownTimer = 1.6f;
            ResetMoveBag(singleMoveWeights);
            ResetMoveBag(comboMoveWeights);
            paddlePos = new Vector3(0f, 1.48f, bossPaddleZ);
            targetTrackX = 0f;
            shotTrackingOffset = 0f;
            lastTrackedRallyCount = -1;
            rallyGuardPressure = 0f;

            if (characterAnchor != null)
            {
                if (characterInstance != null) Destroy(characterInstance);
                headPart = haloPart = coreGearPart = leftPauldron = rightPauldron = null;

                if (boss != null && boss.bossModelPrefab != null)
                {
                    characterInstance = Instantiate(boss.bossModelPrefab, characterAnchor);
                    characterInstance.transform.localPosition = Vector3.zero;
                    characterInstance.transform.localRotation = Quaternion.identity;
                    characterInstance.transform.localScale = Vector3.one;

                    foreach (Transform t in characterInstance.GetComponentsInChildren<Transform>())
                    {
                        string n = t.name.ToLowerInvariant();
                        if (n.Contains("head")) { headPart = t; headBaseLocalRot = t.localRotation; }
                        else if (n.Contains("halo")) { haloPart = t; haloBaseLocalRot = t.localRotation; }
                        else if (n.Contains("coregear")) { coreGearPart = t; coreBaseLocalRot = t.localRotation; }
                        else if (n.Contains("leftpauldron")) leftPauldron = t;
                        else if (n.Contains("rightpauldron")) rightPauldron = t;
                    }
                    haloSpinDeg = 0f;
                    coreSpinDeg = 0f;
                }
            }

            if (paddleAnchor != null)
            {
                if (paddleInstance != null) Destroy(paddleInstance);
                paddleMinHand = paddleHourHand = null;

                if (boss != null && boss.bossPaddle != null && boss.bossPaddle.modelPrefab != null)
                {
                    paddleInstance = Instantiate(boss.bossPaddle.modelPrefab, paddleAnchor);
                    paddleInstance.transform.localPosition = Vector3.zero;
                    paddleInstance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    paddleInstance.transform.localScale = Vector3.one;

                    foreach (Transform t in paddleInstance.GetComponentsInChildren<Transform>())
                    {
                        string n = t.name.ToLowerInvariant();
                        if (n.Contains("clockhand_min")) paddleMinHand = t;
                        else if (n.Contains("clockhand_hour")) paddleHourHand = t;
                    }
                }
            }
        }

        public void OnBossHpChanged(float currentHp, float maxHp)
        {
            if (CurrentBoss == null || !CurrentBoss.isTimekeeperBoss) return;
            if (!IsPhaseTwo && currentHp > 0f && currentHp <= maxHp * 0.5f)
            {
                EnterPhaseTwo();
            }
        }

        private void EnterPhaseTwo()
        {
            IsPhaseTwo = true;
            moveCooldownTimer = 0.8f;

            if (TimekeeperArenaController.Instance != null)
                TimekeeperArenaController.Instance.SetPhaseTwo(true);

            if (AudioManager.Instance != null) AudioManager.Instance.PlayPhaseTwoShift();
            if (FeelManager.Instance != null) FeelManager.Instance.TriggerShake(0.32f);
            if (VfxManager.Instance != null && characterAnchor != null)
                VfxManager.Instance.EmitBurst(characterAnchor.position + Vector3.up * 1.6f, Palette.GiltAccent, 36, 1.8f, 1.3f);
            if (UIManager.Instance != null)
            {
                UIManager.Instance.FlashScreen(Palette.GiltAccent, 0.35f, 0.28f);
                UIManager.Instance.ShowCallout("PHASE II — CHRONO OVERDRIVE!", Palette.GiltAccent);
            }
        }

        /// <summary>
        /// Genuine AI vulnerability: Player's Time Stop completely freezes the boss!
        /// </summary>
        public void SetFrozenByPlayerTimeStop(bool frozen)
        {
            IsFrozenByPlayerTimeStop = frozen;
        }

        /// <summary>
        /// Genuine AI vulnerability: Player's Time Rewind genuinely fools the boss into tracking the old spot briefly!
        /// </summary>
        public void OnPlayerTimeRewindSurprise(float decoyX)
        {
            targetTrackX = Mathf.Clamp(decoyX, -1.85f, 1.85f);
            surpriseDelayTimer = 0.36f;
            reactionTimer = 0.36f;
        }

        /// <summary>
        /// Genuine AI vulnerability: Player's Time Skip forces a genuine late-reaction scramble!
        /// </summary>
        public void OnPlayerTimeSkipSurprise()
        {
            surpriseDelayTimer = 0.28f;
            reactionTimer = 0.28f;
        }

        /// <summary>
        /// Cleanly releases any active boss Time Stop, Rewind, or combo plan on point end / fight reset.
        /// </summary>
        public void ClearBossTimeEffects()
        {
            activePlan = TimekeeperPlan.None;
            planStage = 0;
            SetBossTimeStop(false, playReleaseSound: false);
            if (ball != null) ball.CancelRewind();
            if (TimekeeperScreenEffects.Instance != null)
                TimekeeperScreenEffects.Instance.ClearAllFilters();
            if (TimekeeperArenaController.Instance != null)
                TimekeeperArenaController.Instance.SetVisualTimeFlow(1f);
        }

        private void SetBossTimeStop(bool active, bool playReleaseSound = true)
        {
            if (IsBossTimeStopActive == active) return;
            IsBossTimeStopActive = active;

            float slowScale = CurrentBoss != null ? CurrentBoss.bossTimeStopScale : 0.36f;
            if (FeelManager.Instance != null)
                FeelManager.Instance.SetBossTimeScale(active, slowScale);

            if (GameManager.Instance != null && GameManager.Instance.playerPaddle != null)
                GameManager.Instance.playerPaddle.SetFrozenByBossTimeStop(active);

            if (TimekeeperScreenEffects.Instance != null)
                TimekeeperScreenEffects.Instance.SetTimeStopActive(active, playerFrozen: active);

            if (TimekeeperArenaController.Instance != null)
                TimekeeperArenaController.Instance.SetVisualTimeFlow(active ? 0f : 1f);

            if (AudioManager.Instance != null)
            {
                if (active) AudioManager.Instance.PlayTimeStopEngage();
                else if (playReleaseSound) AudioManager.Instance.PlayTimeStopRelease();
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

        public void BeginTelegraphedServe(BallTypeData serveBall, bool announceBall = false)
        {
            StopServe();
            ClearBossTimeEffects();
            serveRoutine = StartCoroutine(TelegraphedServeCoroutine(serveBall, announceBall));
        }

        private IEnumerator TelegraphedServeCoroutine(BallTypeData serveBall, bool announceBall)
        {
            isServing = true;
            if (ball != null)
            {
                ball.SetBallType(serveBall);
            }

            if (AudioManager.Instance != null && announceBall)
                AudioManager.Instance.PlayBallShift();

            if (UIManager.Instance != null && serveBall != null)
            {
                BallTypeData playerBall = GameManager.Instance != null ? GameManager.Instance.SelectedPlayerBall : null;
                UIManager.Instance.RefreshBallHud(serveBall, playerBall);
                if (announceBall)
                    UIManager.Instance.ShowCallout($"BOSS BALL: {serveBall.displayName.ToUpperInvariant()}", serveBall.GetColor());
            }

            float serveDelay = announceBall ? 0.88f : 0.52f;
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
                if (VfxManager.Instance != null && serveBall != null)
                    VfxManager.Instance.EmitBurst(launchPos, serveBall.GetColor(), 10, 0.9f, 0.9f);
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

            // Player's Time Stop completely freezes the opponent boss!
            if (IsFrozenByPlayerTimeStop)
                return;

            float dt = Time.deltaTime;
            if (hitCooldown > 0f) hitCooldown -= dt;
            if (recoilTimer > 0f) recoilTimer -= dt;
            if (swingAnimTimer > 0f) swingAnimTimer -= dt;
            if (surpriseDelayTimer > 0f) surpriseDelayTimer -= Time.unscaledDeltaTime;
            if (moveCooldownTimer > 0f) moveCooldownTimer -= dt;

            bool isPlaying = GameManager.Instance != null && GameManager.Instance.State == GameState.Playing;

            if (isPlaying && !isServing && CurrentBoss != null)
            {
                if (ball == null || !ball.IsRewinding)
                {
                    TrackBall(dt);
                    CheckBossHit();
                }

                if (CurrentBoss.isTimekeeperBoss)
                    UpdateTimekeeperMoves();
            }
            else if (!isPlaying)
            {
                paddlePos.x = Mathf.Lerp(paddlePos.x, Mathf.Sin(Time.unscaledTime * 0.8f) * 0.45f, dt * 3f);
            }

            AnimateCharacter(dt);
        }

        private void TrackBall(float dt)
        {
            float reachX = CurrentBoss.maxTrackX > 0.5f ? CurrentBoss.maxTrackX : 1.92f;

            if (ball == null || !ball.IsInPlay)
            {
                targetTrackX = Mathf.Lerp(targetTrackX, 0f, dt * 3.5f);
                lastTrackedRallyCount = -1;
                rallyGuardPressure = 0f;
            }
            else if (!ball.HeadingToPlayer)
            {
                // Roll ONE consistent tracking offset per incoming player shot so the boss tracks smoothly without mid-flight jitter!
                if (lastTrackedRallyCount != ball.RallyCount)
                {
                    lastTrackedRallyCount = ball.RallyCount;

                    if (CurrentBoss.isTimekeeperBoss)
                    {
                        // Guard-Stamina Curve engineered for 6-20 shot rallies even against sharp cross-court flicks:
                        // - Rallies 1-5: Iron early guard (zero cheap 1-shots!), Perfect Smashes bank light posture damage (+0.50)
                        // - Rallies 6-20: Guard progressively breaks down (+1.0 normal / +1.65 Perfect per hit) so rallies peak at 6-20!
                        if (ball.RallyCount < 6)
                        {
                            if (ball.LastHitWasPlayerPerfect) rallyGuardPressure += 0.50f;
                            reactionTimer = CurrentBoss.reactionLag; // Crisp 0.05s early reaction
                            shotTrackingOffset = Random.Range(-0.03f, 0.03f);
                        }
                        else
                        {
                            rallyGuardPressure += ball.LastHitWasPlayerPerfect ? 1.65f : 1.0f;
                            float wear01 = Mathf.Clamp01(rallyGuardPressure / 18f);
                            reactionTimer = Mathf.Lerp(CurrentBoss.reactionLag, CurrentBoss.reactionLag + 0.095f, wear01);
                            float err = Mathf.Lerp(0.04f, 0.30f, wear01)
                                + (ball.LastHitWasPlayerPerfect ? CurrentBoss.bossPerfectTrackingPenalty : 0f);
                            shotTrackingOffset = Random.Range(-err, err);
                        }
                    }
                    else
                    {
                        reactionTimer = CurrentBoss.reactionLag;
                        float rallyFatigue = Mathf.Min(ball.RallyCount * 0.025f, 0.22f);
                        float fatigueErr = CurrentBoss.trackingError
                            + (ball.LastHitWasPlayerPerfect ? CurrentBoss.bossPerfectTrackingPenalty : 0f)
                            + rallyFatigue;
                        shotTrackingOffset = Random.Range(-fatigueErr, fatigueErr);
                    }
                }

                reactionTimer -= dt;
                if (reactionTimer <= 0f && surpriseDelayTimer <= 0f)
                {
                    Vector3 predicted = ball.PredictLandingAtZ(bossPaddleZ);
                    targetTrackX = Mathf.Clamp(predicted.x + shotTrackingOffset, -reachX, reachX);
                }
            }
            else
            {
                // Recover sharply toward center discipline while ball heads to player so cross-court whips don't get free early points!
                lastTrackedRallyCount = -1;
                float recoverRate = CurrentBoss.isTimekeeperBoss ? 6.5f : 2.4f;
                float shadowFactor = CurrentBoss.isTimekeeperBoss ? 0.14f : 0.40f;
                targetTrackX = Mathf.Lerp(targetTrackX, ball.transform.position.x * shadowFactor, dt * recoverRate);
            }

            float maxSpeed = CurrentBoss.moveSpeed + (IsPhaseTwo ? CurrentBoss.phaseTwoMoveSpeedBonus : 0f);

            if (ball != null && ball.IsInPlay && !ball.HeadingToPlayer)
            {
                if (CurrentBoss.isTimekeeperBoss)
                {
                    if (ball.RallyCount < 6)
                    {
                        // Strong early guard covers even sharp cross-court Perfect whips on Rallies 1-5
                        if (ball.LastHitWasPlayerPerfect)
                            maxSpeed *= 0.92f;
                    }
                    else
                    {
                        // Progressive fatigue across rallies 6-20 (0.96x -> 0.56x) calibrated for cross-court aiming
                        float wear01 = Mathf.Clamp01(rallyGuardPressure / 18f);
                        maxSpeed *= Mathf.Lerp(0.96f, 0.56f, wear01);
                        if (ball.LastHitWasPlayerPerfect)
                            maxSpeed *= CurrentBoss.bossPerfectGuardSlowMultiplier;
                    }
                }
                else
                {
                    if (ball.LastHitWasPlayerPerfect)
                        maxSpeed *= CurrentBoss.bossPerfectGuardSlowMultiplier;
                    if (ball.RallyCount >= 5)
                        maxSpeed *= Mathf.Max(0.70f, 1f - (ball.RallyCount - 4) * 0.045f);
                }
            }

            paddlePos.x = Mathf.MoveTowards(paddlePos.x, targetTrackX, maxSpeed * dt);
            float desiredY = (ball != null && ball.IsInPlay && !ball.HeadingToPlayer)
                ? Mathf.Clamp(ball.transform.position.y, 1.12f, 2.15f)
                : 1.48f;
            paddlePos.y = Mathf.Lerp(paddlePos.y, desiredY, dt * 14f);
            paddlePos.z = bossPaddleZ;
        }

        private void CheckBossHit()
        {
            if (ball == null || !ball.IsInPlay || ball.HeadingToPlayer || hitCooldown > 0f || CurrentBoss == null)
                return;

            Vector3 bPos = ball.transform.position;
            Vector3 prevPos = ball.PrevPosition;
            float dz = bossPaddleZ - bPos.z;
            bool crossedPlane = (prevPos.z <= bossPaddleZ && bPos.z >= bossPaddleZ);
            if (!crossedPlane && (dz < -0.48f || dz > 0.56f))
                return;

            Vector3 samplePos = bPos;
            if (crossedPlane && Mathf.Abs(bPos.z - prevPos.z) > 0.0001f)
            {
                float tPlane = Mathf.Clamp01((bossPaddleZ - prevPos.z) / (bPos.z - prevPos.z));
                samplePos = Vector3.Lerp(prevPos, bPos, tPlane);
            }

            float hitRadius = CurrentBoss.bossPaddleHitRadius > 0.01f ? CurrentBoss.bossPaddleHitRadius : paddleHitRadiusXY;
            float distXY = Vector2.Distance(new Vector2(samplePos.x, samplePos.y), new Vector2(paddlePos.x, paddlePos.y));
            if (distXY <= hitRadius)
            {
                hitCooldown = 0.32f;
                swingAnimTimer = 0.26f;

                // Decide Timekeeper move plan on boss contact
                if (CurrentBoss.isTimekeeperBoss)
                {
                    SelectNextTimekeeperPlanOnHit();
                }

                // Smart targeting for Timekeeper (keep Double Time Stop inside a readable cone!)
                bool isTightPlan = activePlan == TimekeeperPlan.Combo_DoubleTimeStop;
                float aimX = CurrentBoss.isTimekeeperBoss
                    ? PickSmartCornerTargetX(tightCone: isTightPlan)
                    : Random.Range(-1.25f, 1.25f);
                lastAimedX = aimX;

                ball.ReturnShot(
                    paddlePos - Vector3.forward * 0.16f,
                    towardBoss: false,
                    targetX: aimX,
                    baseSpeed: CurrentBoss.returnSpeedBase,
                    isPowerShot: false
                );

                if (AudioManager.Instance != null) AudioManager.Instance.PlayPaddleHit(ball.RallyCount, isBoss: true);
                if (VfxManager.Instance != null)
                    VfxManager.Instance.EmitBurst(paddlePos, CurrentBoss.GetAccentColor(), 9, 1.1f, 0.95f);

                if (CurrentBoss.isTimekeeperBoss)
                    OnTimekeeperHitLaunched();
            }
        }

        private float PickSmartCornerTargetX(bool tightCone = false)
        {
            float playerX = (GameManager.Instance != null && GameManager.Instance.playerPaddle != null)
                ? GameManager.Instance.playerPaddle.transform.position.x
                : 0f;
            // Mix aggressive angles without spamming extreme sideline lasers every single volley
            float sign = playerX >= 0f ? -1f : 1f;
            if (Random.value < 0.38f) sign = -sign;
            float minOff = tightCone ? 0.45f : 0.62f;
            float maxOff = tightCone ? 1.28f : 1.48f;
            return Mathf.Clamp(sign * Random.Range(minOff, maxOff), -1.52f, 1.52f);
        }

        private static void ResetMoveBag(float[] weights)
        {
            for (int i = 0; i < weights.Length; i++) weights[i] = 1f;
        }

        private static int DrawWeightedMoveIndex(float[] weights)
        {
            float total = 0f;
            for (int i = 0; i < weights.Length; i++) total += weights[i];

            if (total <= 0.0001f)
            {
                ResetMoveBag(weights);
                total = weights.Length;
            }

            float roll = Random.Range(0f, total);
            float accum = 0f;
            int picked = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0f) continue;
                accum += weights[i];
                if (roll <= accum)
                {
                    picked = i;
                    break;
                }
                picked = i;
            }

            // 1.0 -> 0.5 -> 0.0 (zero chance of happening a 3rd time until the whole bag resets)
            weights[picked] = weights[picked] > 0.75f ? 0.5f : 0f;

            // Reset immediately once every move in the bag has used both its 1.0 and 0.5 picks
            float remaining = 0f;
            for (int i = 0; i < weights.Length; i++) remaining += weights[i];
            if (remaining <= 0.0001f) ResetMoveBag(weights);

            return picked;
        }

        private float RollTimekeeperCooldown()
        {
            if (CurrentBoss == null) return 2.8f;
            float p1Min = CurrentBoss.timekeeperMoveCooldownP1Min > 0.1f ? CurrentBoss.timekeeperMoveCooldownP1Min : CurrentBoss.timekeeperMoveCooldownP1;
            float p1Max = Mathf.Max(p1Min, CurrentBoss.timekeeperMoveCooldownP1Max > 0.1f ? CurrentBoss.timekeeperMoveCooldownP1Max : p1Min);
            float rolledP1 = Random.Range(p1Min, p1Max);
            // Phase 2 is always exactly 1.5x more frequent across the full randomized range
            return IsPhaseTwo ? (rolledP1 / 1.5f) : rolledP1;
        }

        // =========================================================================
        // THE TIMEKEEPER — PHASE 1 (SINGLE MOVES) & PHASE 2 (30% SINGLE / 70% COMBO + 30% SNAP SYNERGY)
        // =========================================================================
        private void SelectNextTimekeeperPlanOnHit()
        {
            if (activePlan != TimekeeperPlan.None || moveCooldownTimer > 0f || ball.RallyCount < 1)
                return;

            if (!IsPhaseTwo)
            {
                // Phase 1: Single moves ONLY — weighted cycle bag (1.0 -> 0.5 -> 0.0)
                int pick = DrawWeightedMoveIndex(singleMoveWeights);
                activePlan = SingleMoves[pick];
                planStage = 0;
                moveCooldownTimer = RollTimekeeperCooldown();
            }
            else
            {
                // Phase 2 (<50% HP): 30% single move / 70% combo, 1.5x more frequent than Phase 1
                bool pickCombo = Random.value >= 0.30f;
                if (pickCombo)
                {
                    int pick = DrawWeightedMoveIndex(comboMoveWeights);
                    activePlan = ComboMoves[pick];
                }
                else
                {
                    int pick = DrawWeightedMoveIndex(singleMoveWeights);
                    activePlan = SingleMoves[pick];
                }
                planStage = 0;
                moveCooldownTimer = RollTimekeeperCooldown();
            }
        }

        private void OnTimekeeperHitLaunched()
        {
            if (activePlan == TimekeeperPlan.None) return;

            switch (activePlan)
            {
                case TimekeeperPlan.SingleStop:
                case TimekeeperPlan.Combo_StopThenRewind:
                    SetBossTimeStop(true);
                    if (UIManager.Instance != null) UIManager.Instance.ShowCallout("TIME STOP!", Palette.GiltAccent);
                    planStage = 1;
                    break;

                case TimekeeperPlan.Combo_DoubleTimeStop:
                    SetBossTimeStop(true);
                    if (UIManager.Instance != null) UIManager.Instance.ShowCallout("DOUBLE TIME STOP!", Palette.GiltAccent);
                    planStage = 1;
                    break;

                case TimekeeperPlan.SingleRewind:
                case TimekeeperPlan.Combo_DoubleRewind:
                case TimekeeperPlan.Combo_RewindThenStop:
                    planStage = 1; // Watches player about to deflect on near half
                    break;
            }
        }

        private void TryPhaseTwoPostStopSnap()
        {
            if (!IsPhaseTwo || ball == null || !ball.IsInPlay || !ball.HeadingToPlayer) return;
            if (Random.value < 0.30f)
            {
                ball.TriggerPhaseTwoImmediateSnapAfterStop();
            }
        }

        private void UpdateTimekeeperMoves()
        {
            if (activePlan == TimekeeperPlan.None || ball == null || !ball.IsInPlay || ball.IsRewinding)
                return;

            // Cancel plan cleanly if ball reversed direction back toward boss unexpectedly
            if (!ball.HeadingToPlayer)
            {
                if (IsBossTimeStopActive) SetBossTimeStop(false, false);
                activePlan = TimekeeperPlan.None;
                planStage = 0;
                return;
            }

            float bz = ball.transform.position.z;

            switch (activePlan)
            {
                case TimekeeperPlan.SingleStop:
                    // Release Time Stop the moment the ball crosses the net (z <= 0)!
                    if (planStage == 1 && bz <= 0f)
                    {
                        SetBossTimeStop(false);
                        activePlan = TimekeeperPlan.None;
                        planStage = 0;
                        TryPhaseTwoPostStopSnap();
                    }
                    break;

                case TimekeeperPlan.SingleRewind:
                    if (planStage == 1 && IsPlayerAboutToDeflect(bz))
                    {
                        planStage = 2;
                        ExecuteBossRewind(followUpPlan: TimekeeperPlan.None);
                    }
                    break;

                case TimekeeperPlan.Combo_DoubleRewind:
                    if (planStage == 1 && IsPlayerAboutToDeflect(bz))
                    {
                        planStage = 2;
                        ExecuteBossRewind(followUpPlan: TimekeeperPlan.SingleRewind);
                    }
                    break;

                case TimekeeperPlan.Combo_RewindThenStop:
                    if (planStage == 1 && IsPlayerAboutToDeflect(bz))
                    {
                        planStage = 2;
                        ExecuteBossRewind(followUpPlan: TimekeeperPlan.SingleStop);
                    }
                    break;

                case TimekeeperPlan.Combo_StopThenRewind:
                    if (planStage == 1 && bz <= 0f)
                    {
                        SetBossTimeStop(false);
                        planStage = 2; // Now watch player try to deflect -> Rewind!
                    }
                    else if (planStage == 2 && IsPlayerAboutToDeflect(bz))
                    {
                        planStage = 3;
                        ExecuteBossRewind(followUpPlan: TimekeeperPlan.None);
                    }
                    break;

                case TimekeeperPlan.Combo_DoubleTimeStop:
                    // Stage 1: Brief Stop #1 across upper boss half (z > 2.40) -> unfreezes early enough to read & pre-move!
                    if (planStage == 1 && bz <= 2.40f)
                    {
                        SetBossTimeStop(false);
                        planStage = 2;
                    }
                    // Stage 2: Crosses net (z <= 0) -> STOP TIME #2!
                    else if (planStage == 2 && bz <= 0f)
                    {
                        SetBossTimeStop(true);
                        planStage = 3;
                    }
                    // Stage 3: Releases at z <= -0.50 -> Phase 2 rolls 30% immediate Chronos Orb Snap!
                    else if (planStage == 3 && bz <= -0.50f)
                    {
                        SetBossTimeStop(false);
                        activePlan = TimekeeperPlan.None;
                        planStage = 0;
                        TryPhaseTwoPostStopSnap();
                    }
                    break;
            }
        }

        private bool IsPlayerAboutToDeflect(float ballZ)
        {
            if (ballZ > -1.70f || ballZ < -3.08f) return false;
            if (GameManager.Instance == null || GameManager.Instance.playerPaddle == null) return true;
            float distX = Mathf.Abs(ball.transform.position.x - GameManager.Instance.playerPaddle.transform.position.x);
            return distX <= 1.45f;
        }

        private void ExecuteBossRewind(TimekeeperPlan followUpPlan)
        {
            if (UIManager.Instance != null)
                UIManager.Instance.ShowCallout("«« TIME REWIND!", Palette.FromHex("#FF8A2B"));

            Vector3 rewindOrigin = new Vector3(paddlePos.x, 1.56f, bossPaddleZ - 0.18f);
            ball.BeginRewind(rewindOrigin, 0.36f, () =>
            {
                if (ball == null || GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                {
                    activePlan = TimekeeperPlan.None;
                    planStage = 0;
                    return;
                }

                // Redirect to a DIFFERENT angle within a checkable range
                float newSign = lastAimedX >= 0f ? -1f : 1f;
                float redirectX = Mathf.Clamp(newSign * Random.Range(0.75f, 1.45f), -1.50f, 1.50f);
                lastAimedX = redirectX;
                swingAnimTimer = 0.25f;

                float returnSpeed = CurrentBoss != null ? CurrentBoss.returnSpeedBase : 8.2f;
                ball.ReturnShot(
                    rewindOrigin,
                    towardBoss: false,
                    targetX: redirectX,
                    baseSpeed: returnSpeed,
                    isPowerShot: false
                );

                if (AudioManager.Instance != null) AudioManager.Instance.PlayPaddleHit(ball.RallyCount, isBoss: true);

                // Execute combo second stage cleanly!
                if (followUpPlan == TimekeeperPlan.SingleStop)
                {
                    // Rewind -> Stop: stop time as he hits it back until net (then rolls 30% Snap at net release!)
                    activePlan = TimekeeperPlan.SingleStop;
                    planStage = 1;
                    SetBossTimeStop(true);
                    if (UIManager.Instance != null) UIManager.Instance.ShowCallout("REWIND → STOP!", Palette.GiltAccent);
                }
                else if (followUpPlan == TimekeeperPlan.SingleRewind)
                {
                    // Double Rewind: arm second rewind when player moves to deflect again!
                    activePlan = TimekeeperPlan.SingleRewind;
                    planStage = 1;
                }
                else
                {
                    activePlan = TimekeeperPlan.None;
                    planStage = 0;
                    // Phase 2 Synergy: 30% chance to guarantee a Chronos Orb Snap on this post-Rewind shot (ignores & resets cooldown!)
                    if (IsPhaseTwo && Random.value < 0.30f)
                    {
                        ball.ArmPhaseTwoSynergySnapForCurrentShot();
                    }
                }
            });
        }

        private void AnimateCharacter(float dt)
        {
            float t = Time.unscaledTime;
            float animDir = (ball != null && ball.IsRewinding) ? -4.5f : 1f;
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
                haloSpinDeg += (IsPhaseTwo ? 42f : 24f) * dt * animDir;
                // Rotate cleanly around world Z (flat behind boss's head like a cathedral clock, preserving FBX -90 X base!)
                haloPart.localRotation = Quaternion.Euler(0f, 0f, haloSpinDeg) * haloBaseLocalRot;
            }

            if (coreGearPart != null)
            {
                coreSpinDeg += (IsPhaseTwo ? -140f : -75f) * dt * animDir;
                coreGearPart.localRotation = Quaternion.Euler(0f, 0f, coreSpinDeg) * coreBaseLocalRot;
            }

            if (paddleMinHand != null)
                paddleMinHand.Rotate(0f, -65f * dt * animDir, 0f, Space.Self);
            if (paddleHourHand != null)
                paddleHourHand.Rotate(0f, -14f * dt * animDir, 0f, Space.Self);

            if (headPart != null && ball != null)
            {
                // Yaw smoothly around world Y while preserving the FBX -90 X base rotation so the white porcelain mask stares straight at you!
                float yaw = Mathf.Clamp((ball.transform.position.x - paddlePos.x) * -10f, -24f, 24f);
                Quaternion desiredHead = Quaternion.Euler(0f, yaw, 0f) * headBaseLocalRot;
                headPart.localRotation = Quaternion.Lerp(headPart.localRotation, desiredHead, dt * 6f);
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
