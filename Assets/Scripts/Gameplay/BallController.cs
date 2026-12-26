using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Deterministic, super-readable 3D arcade ping pong ball supporting:
    /// - Shooter-owned ball identity (Chronos Orb custom porcelain-and-brass 3D model, auto-normalized scale)
    /// - Full-path deterministic trajectory prediction (10 nodes, 6 hidden snap targets: 3 Back + 3 Forward)
    /// - Automatic owner-only mid-court Timeline Snap (4.0-5.0s randomized cooldown, 50/50 Forward vs. Back + Cross-Court Redirect,
    ///   strictly enforcing t < node.t for Forward, t > node.t for Back, and pure 1.00x Normal Speed on BOTH snaps)
    /// - Phase 2 boss synergy hooks (30% chance to Snap after Time Stop or Time Rewind, ignoring & resetting cooldown)
    /// - Time Rewind trajectory history & reverse playback with pooled warm amber-orange afterimages
    /// - Full-table 4-Zone Time Table speed scaling (-0.25x Slow = 0.75x / +0.75x Fast = 1.75x uncapped)
    /// </summary>
    public class BallController : MonoBehaviour
    {
        public const float TableSurfaceY = 1.0f;
        public const float TableHalfWidth = 2.05f;
        public const float TableHalfLength = 3.25f;
        public const float BallRadius = 0.095f;
        public const float PlayerMissZ = -4.18f;
        public const float BossMissZ = 4.28f;

        private struct TrajectorySample
        {
            public Vector3 pos;
            public Vector3 vel;
        }

        private struct TimelineArcNode
        {
            public Vector3 pos;
            public Vector3 vel;
            public float t;
            public bool bounced;
        }

        [Header("References")]
        public Transform shadowReticle;
        public TrailRenderer trail;

        [Header("Physics Tunables")]
        public float baseGravity = 16.3f;
        public float perfectSpeedMultiplier = 1.08f;
        public bool showRestingTimelineTrace = false;

        [Header("Runtime State")]
        public BallTypeData PlayerBallType { get; private set; }
        public BallTypeData BossBallType { get; private set; }
        public BallTypeData CurrentBallType { get; private set; }
        public Vector3 Velocity { get; private set; }
        public Vector3 PrevPosition { get; private set; }
        public bool IsInPlay { get; private set; }
        public bool IsHeldForServe { get; private set; }
        public bool IsRewinding { get; private set; }
        public bool HeadingToPlayer => Velocity.z < 0f;
        public int RallyCount { get; private set; }
        public bool LastHitterIsPlayer { get; private set; }
        public bool LastHitWasPlayerPerfect { get; private set; }
        public bool LastHitWasPerfect => LastHitWasPlayerPerfect;

        // Table zone & snap runtime state
        public float EffectiveSpeedMult { get; private set; } = 1.0f;
        public bool HasSnappedThisShot { get; private set; }
        public bool IsSnappedNormalSpeed { get; private set; }
        public bool IsTimelineArcActive { get; private set; }
        public float BossSnapCooldownRemaining => bossSnapCooldown;
        public float PlayerSnapCooldownRemaining => playerSnapCooldown;

        private float flightTime;
        private bool enableRallySpeedRamp;
        private float rallySpeedStep;
        private float rallySpeedMaxBonus;
        private bool bouncedOnTargetSide;
        private float rallySpeedBonus;
        private float historySampleTimer;
        private float skipHangTimer;
        private float shotMaxSpeedMult = 2.50f;
        private float currentShotBaseSpeed = 11.6f;
        private float currentShotArrivalX;

        // Chronos Orb Timeline Prediction & Auto-Snap State
        private const int MaxGhostNodes = 10;
        // Hidden 6 snap indices within the 10 evenly spaced full-arc nodes (0..9, u=0.08..0.89):
        // 3 Back Snap nodes    = indices 1, 2, 3 (z ≈ +2.06m, +1.48m, +0.89m -> 463-564ms readable redirect!)
        // 3 Forward Snap nodes = indices 4, 5, 6 (z ≈ +0.31m, -0.27m, -0.86m -> 302-403ms comfortable human reaction floor!)
        private static readonly int[] BackNodeIndices = { 1, 2, 3 };
        private static readonly int[] ForwardNodeIndices = { 4, 5, 6 };

        // Reusable pre-allocated buffers (zero per-shot / per-rewind GC allocations!)
        private readonly List<TimelineArcNode> activeArcNodes = new List<TimelineArcNode>(MaxGhostNodes);
        private readonly List<TimelineArcNode> arcSimBuffer = new List<TimelineArcNode>(256);
        private readonly List<TrajectorySample> trajectoryHistory = new List<TrajectorySample>(128);
        private readonly List<Vector3> rewindPathBuffer = new List<Vector3>(132);
        private readonly List<GameObject> ghostOrbPool = new List<GameObject>(MaxGhostNodes);

        private Transform timelineVisualsRoot;
        private LineRenderer timelineArcLine;
        private Material ghostOrbMat;
        private Material timelineLineMat;

        private float activeArcTotalDuration;
        private float bossSnapCooldown = 4.2f;
        private float playerSnapCooldown = 4.2f;
        private bool shotCanAutoSnap;
        private bool shotForceSnap;
        private bool plannedSnapForward;
        private int plannedTargetNodeIdx = -1;
        private float plannedTriggerFlightTime;
        private Coroutine snapStreakRoutine;
        private Coroutine rewindRoutine;

        // Custom 3D Ball Model (Chronos Orb sculpted porcelain & brass FBX)
        private Transform customModelRoot;
        private GameObject customModelInstance;
        private GameObject loadedCustomPrefab;

        // Cached visual state to prevent redundant per-frame renderer / trail writes
        private BallTypeData lastVisualBallType;
        private int lastTrailZoneBucket = -1;
        private bool lastVisualPerfect;
        private int lastVisualRally = -1;

        private Renderer ballRenderer;
        private MaterialPropertyBlock propBlock;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            ballRenderer = GetComponent<Renderer>();
            propBlock = new MaterialPropertyBlock();
            EnsureTimelineLinePool();
        }

        private void OnDestroy()
        {
            if (timelineVisualsRoot != null)
                Destroy(timelineVisualsRoot.gameObject);
            if (ghostOrbMat != null) Destroy(ghostOrbMat);
            if (timelineLineMat != null) Destroy(timelineLineMat);
        }

        private void EnsureTimelineLinePool()
        {
            if (timelineVisualsRoot != null) return;

            var rootGo = new GameObject("ChronosOrb_TimelineVfxRoot");
            timelineVisualsRoot = rootGo.transform;

            timelineLineMat = CreateTransparentWhiteMaterial("Mat_ChronosArcLine", Color.white);

            var lineGo = new GameObject("TimelineSnapStreak");
            lineGo.transform.SetParent(timelineVisualsRoot, false);
            timelineArcLine = lineGo.AddComponent<LineRenderer>();
            timelineArcLine.useWorldSpace = true;
            timelineArcLine.sharedMaterial = timelineLineMat;
            timelineArcLine.startWidth = 0.024f;
            timelineArcLine.endWidth = 0.010f;
            timelineArcLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            timelineArcLine.receiveShadows = false;
            timelineArcLine.positionCount = 0;
            timelineArcLine.enabled = false;
        }

        private void EnsureGhostOrbPoolIfShown()
        {
            if (!showRestingTimelineTrace || ghostOrbPool.Count > 0) return;
            EnsureTimelineLinePool();

            ghostOrbMat = CreateTransparentWhiteMaterial("Mat_ChronosGhostOrb", new Color(1f, 1f, 1f, 0.26f));
            float ghostDia = BallRadius * 1.72f;
            for (int i = 0; i < MaxGhostNodes; i++)
            {
                GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = $"TimelineGhostOrb_{i}";
                Destroy(orb.GetComponent<Collider>());
                orb.transform.SetParent(timelineVisualsRoot, false);
                orb.transform.localScale = Vector3.one * ghostDia;

                var rend = orb.GetComponent<Renderer>();
                rend.sharedMaterial = ghostOrbMat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;

                orb.SetActive(false);
                ghostOrbPool.Add(orb);
            }
        }

        private static Material CreateTransparentWhiteMaterial(string matName, Color color)
        {
            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");

            Material m = new Material(s);
            m.name = matName;
            m.color = color;
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return m;
        }

        private void SyncCustomModelForBall(BallTypeData data)
        {
            GameObject desiredPrefab = data != null ? data.customModelPrefab : null;

            if (desiredPrefab == null)
            {
                if (customModelRoot != null && customModelRoot.gameObject.activeSelf)
                    customModelRoot.gameObject.SetActive(false);
                if (ballRenderer != null && !ballRenderer.enabled)
                    ballRenderer.enabled = true;
                return;
            }

            if (customModelRoot == null)
            {
                var rootGo = new GameObject("CustomBallModelRoot");
                rootGo.transform.SetParent(transform, false);
                rootGo.transform.localPosition = Vector3.zero;
                rootGo.transform.localRotation = Quaternion.identity;
                rootGo.transform.localScale = Vector3.one;
                customModelRoot = rootGo.transform;
            }

            if (loadedCustomPrefab != desiredPrefab || customModelInstance == null)
            {
                if (customModelInstance != null) Destroy(customModelInstance);
                customModelInstance = Instantiate(desiredPrefab, customModelRoot);
                customModelInstance.transform.localPosition = Vector3.zero;
                customModelInstance.transform.localRotation = Quaternion.identity;
                customModelInstance.transform.localScale = Vector3.one;
                foreach (var col in customModelInstance.GetComponentsInChildren<Collider>(true))
                    Destroy(col);

                // Auto-normalize any imported FBX (e.g. Blender cm scale = 0.01) to exact unit diameter (1.0m) in local space!
                Bounds meshBounds = default;
                bool hasBounds = false;
                foreach (var mf in customModelInstance.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    Bounds mb = mf.sharedMesh.bounds;
                    Vector3 scaledSize = Vector3.Scale(mb.size, mf.transform.localScale);
                    Bounds approx = new Bounds(mb.center, scaledSize);
                    if (!hasBounds) { meshBounds = approx; hasBounds = true; }
                    else meshBounds.Encapsulate(approx);
                }
                if (hasBounds)
                {
                    float maxDim = Mathf.Max(meshBounds.size.x, Mathf.Max(meshBounds.size.y, meshBounds.size.z));
                    if (maxDim > 0.0001f)
                        customModelInstance.transform.localScale = Vector3.one * (1.0f / maxDim);
                }

                loadedCustomPrefab = desiredPrefab;
            }

            if (!customModelRoot.gameObject.activeSelf)
                customModelRoot.gameObject.SetActive(true);
            if (ballRenderer != null && ballRenderer.enabled)
                ballRenderer.enabled = false;
        }

        public void ConfigureArenaRules(BossData boss)
        {
            enableRallySpeedRamp = boss != null && boss.enableRallySpeedRamp;
            rallySpeedStep = boss != null ? boss.rallySpeedStep : 0f;
            rallySpeedMaxBonus = boss != null ? boss.rallySpeedMaxBonus : 0f;
        }

        public void ResetSnapCooldownsForMatch()
        {
            bossSnapCooldown = RollOwnerSnapCooldown(BossBallType);
            playerSnapCooldown = RollOwnerSnapCooldown(PlayerBallType);
        }

        private static float RollOwnerSnapCooldown(BallTypeData bt)
        {
            float minCd = (bt != null && bt.snapCooldownMin > 0.2f) ? bt.snapCooldownMin : 4.0f;
            float maxCd = (bt != null && bt.snapCooldownMax >= minCd) ? bt.snapCooldownMax : Mathf.Max(minCd, 5.0f);
            return UnityEngine.Random.Range(minCd, maxCd);
        }

        public void SetMatchBalls(BallTypeData playerBall, BallTypeData bossBall)
        {
            PlayerBallType = playerBall;
            BossBallType = bossBall != null ? bossBall : playerBall;
            SetBallType(BossBallType != null ? BossBallType : PlayerBallType);
        }

        public BallTypeData GetShooterBall(bool shooterIsPlayer)
        {
            return shooterIsPlayer
                ? (PlayerBallType != null ? PlayerBallType : CurrentBallType)
                : (BossBallType != null ? BossBallType : CurrentBallType);
        }

        public void SetBallType(BallTypeData data)
        {
            CurrentBallType = data;
            if (BossBallType == null && data != null) BossBallType = data;
            if (data == null) return;

            InvalidateVisualCache();
            transform.localScale = Vector3.one * (BallRadius * 2.0f * data.visualScale);
            SyncCustomModelForBall(data);
            ApplyBallVisuals(data.GetColor(), data.emissiveIntensity);
        }

        private void InvalidateVisualCache()
        {
            lastVisualBallType = null;
            lastTrailZoneBucket = -1;
            lastVisualRally = -1;
        }

        private void ApplyBallVisuals(Color mainColor, float emissiveIntensity, Color? trailEndOverride = null, float trailWidth = 0.14f, float trailTime = 0.24f)
        {
            if (ballRenderer != null && ballRenderer.enabled && propBlock != null)
            {
                ballRenderer.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, mainColor);
                propBlock.SetColor(EmissionColorId, Palette.Emissive(mainColor, emissiveIntensity));
                ballRenderer.SetPropertyBlock(propBlock);
            }

            if (trail != null)
            {
                trail.startColor = Palette.WithAlpha(mainColor, 0.90f);
                trail.endColor = trailEndOverride ?? Palette.WithAlpha(mainColor, 0.0f);
                trail.startWidth = trailWidth;
                trail.time = trailTime;
            }
        }

        private void ApplyCurrentStateVisuals()
        {
            if (CurrentBallType == null) return;

            bool inZones = TimekeeperArenaController.Instance != null && TimekeeperArenaController.Instance.IsActive && IsInPlay;
            int zoneBucket = 0;
            if (inZones)
            {
                if (EffectiveSpeedMult < 0.88f) zoneBucket = 1;      // Slow Zone (0.75x)
                else if (EffectiveSpeedMult > 1.15f) zoneBucket = 2; // Fast Zone (1.75x)
            }

            // Skip redundant renderer/trail updates when nothing visually changed this frame!
            if (lastVisualBallType == CurrentBallType &&
                lastTrailZoneBucket == zoneBucket &&
                lastVisualPerfect == LastHitWasPlayerPerfect &&
                lastVisualRally == RallyCount)
            {
                return;
            }

            lastVisualBallType = CurrentBallType;
            lastTrailZoneBucket = zoneBucket;
            lastVisualPerfect = LastHitWasPlayerPerfect;
            lastVisualRally = RallyCount;

            transform.localScale = Vector3.one * (BallRadius * 2.0f * CurrentBallType.visualScale);
            SyncCustomModelForBall(CurrentBallType);

            if (zoneBucket == 1)
            {
                ApplyBallVisuals(CurrentBallType.GetColor(), CurrentBallType.emissiveIntensity,
                    Palette.WithAlpha(Palette.FrostIce, 0f), 0.14f, 0.30f);
                if (trail != null) trail.startColor = Palette.WithAlpha(Palette.FrostIce, 0.78f);
                return;
            }
            if (zoneBucket == 2)
            {
                ApplyBallVisuals(CurrentBallType.GetColor(), CurrentBallType.emissiveIntensity + 0.35f,
                    Palette.WithAlpha(Palette.MagmaGlow, 0f), 0.18f, 0.26f);
                if (trail != null) trail.startColor = Palette.WithAlpha(Palette.GiltAccent, 0.92f);
                return;
            }

            Color c = LastHitWasPlayerPerfect
                ? Color.Lerp(CurrentBallType.GetColor(), Palette.GiltAccent, 0.45f)
                : CurrentBallType.GetColor();
            float heat = CurrentBallType.emissiveIntensity
                + Mathf.Min(RallyCount * 0.14f, 0.9f)
                + (LastHitWasPlayerPerfect ? 0.65f : 0f);
            ApplyBallVisuals(c, heat);
        }

        public void CapCurrentShotSpeedMult(float maxMult)
        {
            shotMaxSpeedMult = Mathf.Clamp(maxMult, 0.5f, 2.5f);
            RefreshEffectiveSpeedMultiplier();
        }

        private void RefreshEffectiveSpeedMultiplier()
        {
            // Strict no-speed-modifier rule: BOTH Forward Snap and Back Snap lock to pure 1.00x Normal Speed!
            if (IsSnappedNormalSpeed)
            {
                EffectiveSpeedMult = 1.0f;
                ApplyCurrentStateVisuals();
                return;
            }

            // Full-table 4-Zone Time Table modifiers (-0.25x Slow = 0.75x / +0.75x Fast = 1.75x uncapped!)
            float zoneDelta = TimekeeperArenaController.Instance != null
                ? TimekeeperArenaController.Instance.GetZoneSpeedDelta(transform.position, LastHitterIsPlayer)
                : 0f;

            EffectiveSpeedMult = Mathf.Clamp(1.0f + zoneDelta, 0.5f, shotMaxSpeedMult);
            ApplyCurrentStateVisuals();
        }

        private void SyncActiveBallForShooter()
        {
            BallTypeData shooterBall = GetShooterBall(shooterIsPlayer: LastHitterIsPlayer);
            if (shooterBall != null && shooterBall != CurrentBallType)
            {
                CurrentBallType = shooterBall;
                InvalidateVisualCache();
            }
            RefreshEffectiveSpeedMultiplier();
        }

        public void ClearTimelineArc()
        {
            IsTimelineArcActive = false;
            shotCanAutoSnap = false;
            shotForceSnap = false;
            plannedTargetNodeIdx = -1;
            activeArcNodes.Clear();

            if (snapStreakRoutine == null && timelineArcLine != null)
            {
                timelineArcLine.positionCount = 0;
                timelineArcLine.enabled = false;
            }
            for (int i = 0; i < ghostOrbPool.Count; i++)
            {
                if (ghostOrbPool[i] != null && ghostOrbPool[i].activeSelf)
                    ghostOrbPool[i].SetActive(false);
            }
        }

        private void FlashSnapStreak(Vector3 fromPos, Vector3 toPos, Color streakColor)
        {
            EnsureTimelineLinePool();
            if (timelineArcLine == null || !gameObject.activeInHierarchy) return;
            if (snapStreakRoutine != null) StopCoroutine(snapStreakRoutine);
            snapStreakRoutine = StartCoroutine(SnapStreakCoroutine(fromPos, toPos, streakColor));
        }

        private IEnumerator SnapStreakCoroutine(Vector3 fromPos, Vector3 toPos, Color streakColor)
        {
            timelineArcLine.positionCount = 2;
            timelineArcLine.SetPosition(0, fromPos);
            timelineArcLine.SetPosition(1, toPos);
            timelineArcLine.startWidth = 0.024f;
            timelineArcLine.endWidth = 0.010f;
            timelineArcLine.enabled = true;

            float t = 0f;
            const float dur = 0.16f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(1f - t / dur);
                timelineArcLine.startColor = new Color(streakColor.r, streakColor.g, streakColor.b, 0.55f * a);
                timelineArcLine.endColor = new Color(streakColor.r, streakColor.g, streakColor.b, 0.15f * a);
                yield return null;
            }

            timelineArcLine.positionCount = 0;
            timelineArcLine.enabled = false;
            snapStreakRoutine = null;
        }

        public void CancelRewind()
        {
            if (rewindRoutine != null)
            {
                StopCoroutine(rewindRoutine);
                rewindRoutine = null;
            }
            IsRewinding = false;
        }

        public void HoldAt(Vector3 worldPos, float pulseScale = 1f)
        {
            CancelRewind();
            ClearTimelineArc();
            IsInPlay = false;
            IsHeldForServe = true;
            HasSnappedThisShot = false;
            IsSnappedNormalSpeed = false;
            skipHangTimer = 0f;
            shotMaxSpeedMult = 2.50f;
            EffectiveSpeedMult = 1.0f;
            Velocity = Vector3.zero;
            trajectoryHistory.Clear();
            transform.position = worldPos;
            PrevPosition = worldPos;

            if (CurrentBallType != null)
            {
                transform.localScale = Vector3.one * (BallRadius * 2.0f * CurrentBallType.visualScale * pulseScale);
                SyncCustomModelForBall(CurrentBallType);
                ApplyBallVisuals(CurrentBallType.GetColor(), CurrentBallType.emissiveIntensity);
            }
            if (trail != null) trail.Clear();
            UpdateShadowReticle();
        }

        public void LaunchServe(Vector3 startPos, bool towardPlayer, float speed)
        {
            CancelRewind();
            ClearTimelineArc();
            IsHeldForServe = false;
            IsInPlay = true;
            RallyCount = 0;
            rallySpeedBonus = 0f;
            LastHitterIsPlayer = !towardPlayer;
            LastHitWasPlayerPerfect = false;
            HasSnappedThisShot = false;
            IsSnappedNormalSpeed = false;
            skipHangTimer = 0f;
            shotMaxSpeedMult = 2.50f;
            trajectoryHistory.Clear();

            BallTypeData serveBall = GetShooterBall(shooterIsPlayer: !towardPlayer);
            if (serveBall != null) SetBallType(serveBall);

            EffectiveSpeedMult = 1.0f;
            bouncedOnTargetSide = false;
            flightTime = 0f;

            float landX = UnityEngine.Random.Range(-1.15f, 1.15f);
            float landZ = towardPlayer ? UnityEngine.Random.Range(-2.25f, -1.55f) : UnityEngine.Random.Range(1.55f, 2.25f);
            float effSpeed = speed * (CurrentBallType != null ? CurrentBallType.speedMultiplier : 1f);
            currentShotBaseSpeed = effSpeed;
            currentShotArrivalX = landX;

            LaunchBallistic(startPos, new Vector3(landX, TableSurfaceY + BallRadius, landZ), effSpeed, 0.14f);

            if (trail != null) trail.Clear();
            RefreshEffectiveSpeedMultiplier();

            if (serveBall != null && serveBall.isTimelineSnapBall)
            {
                BuildTimelineArcForCurrentShot(serveBall, armAutoSnap: true);
            }
        }

        public void ReturnShot(Vector3 startPos, bool towardBoss, float targetX, float baseSpeed, bool isPowerShot)
        {
            CancelRewind();
            ClearTimelineArc();
            IsInPlay = true;
            IsHeldForServe = false;
            RallyCount++;

            LastHitterIsPlayer = towardBoss;
            LastHitWasPlayerPerfect = towardBoss && isPowerShot;
            HasSnappedThisShot = false;
            IsSnappedNormalSpeed = false;
            skipHangTimer = 0f;
            shotMaxSpeedMult = 2.50f;
            bouncedOnTargetSide = false;
            flightTime = 0f;
            trajectoryHistory.Clear();
            InvalidateVisualCache();

            BallTypeData shotBall = GetShooterBall(shooterIsPlayer: towardBoss);
            if (shotBall != null) CurrentBallType = shotBall;

            rallySpeedBonus = enableRallySpeedRamp ? Mathf.Min(RallyCount * rallySpeedStep, rallySpeedMaxBonus) : 0f;
            float typeMult = CurrentBallType != null ? CurrentBallType.speedMultiplier : 1f;
            float powerMult = isPowerShot ? perfectSpeedMultiplier : 1.0f;
            float minSpeed = CurrentBallType != null ? CurrentBallType.baseMinSpeed : 8.5f;
            float maxCap = (CurrentBallType != null ? CurrentBallType.baseMaxSpeed : 26.0f) *
                           (CurrentBallType != null ? CurrentBallType.maxSpeedMultiplier : 1f);
            float finalSpeed = Mathf.Clamp((baseSpeed + rallySpeedBonus) * typeMult * powerMult, minSpeed, maxCap);
            currentShotBaseSpeed = finalSpeed;

            float receiverPaddleZ = towardBoss ? 3.32f : -3.32f;
            float arrivalX = Mathf.Clamp(targetX, -(TableHalfWidth - 0.14f), TableHalfWidth - 0.14f);
            currentShotArrivalX = arrivalX;
            float landZ = towardBoss ? UnityEngine.Random.Range(1.65f, 2.45f) : UnityEngine.Random.Range(-2.45f, -1.65f);
            float totalZ = Mathf.Max(0.5f, Mathf.Abs(receiverPaddleZ - startPos.z));
            float bounceFrac = Mathf.Clamp(Mathf.Abs(landZ - startPos.z) / totalZ, 0.45f, 0.92f);
            float landX = Mathf.Lerp(startPos.x, arrivalX, bounceFrac);

            float arcLift = isPowerShot ? 0.02f : 0.14f;
            LaunchBallistic(startPos, new Vector3(landX, TableSurfaceY + BallRadius, landZ), finalSpeed, arcLift);

            RefreshEffectiveSpeedMultiplier();

            if (shotBall != null && shotBall.isTimelineSnapBall)
            {
                BuildTimelineArcForCurrentShot(shotBall, armAutoSnap: true);
            }
        }

        // =========================================================================
        // CHRONOS ORB — DETERMINISTIC TIMELINE PREDICTION & 6-NODE MID-COURT SNAP
        // =========================================================================

        private void BuildTimelineArcForCurrentShot(BallTypeData ballData, bool armAutoSnap)
        {
            ClearTimelineArc();
            if (ballData == null || !ballData.isTimelineSnapBall) return;

            EnsureTimelineLinePool();
            if (showRestingTimelineTrace) EnsureGhostOrbPoolIfShown();

            bool towardBoss = LastHitterIsPlayer;
            float receiverZ = towardBoss ? 3.32f : -3.32f;
            float g = baseGravity * ballData.gravityScale;
            float minBounceVy = ballData.minBounceVerticalVelocity;
            float maxBounceVy = ballData.maxBounceVerticalVelocity;

            Vector3 simPos = transform.position;
            Vector3 simVel = Velocity;
            bool simBounced = bouncedOnTargetSide;
            float simT = 0f;
            const float stepDt = 0.004f;

            arcSimBuffer.Clear();
            arcSimBuffer.Add(new TimelineArcNode { pos = simPos, vel = simVel, t = 0f, bounced = simBounced });

            for (int iter = 0; iter < 420; iter++)
            {
                simVel.y -= g * stepDt;
                simPos += simVel * stepDt;
                simT += stepDt;

                if (Mathf.Abs(simPos.x) > TableHalfWidth + 0.55f)
                {
                    simPos.x = Mathf.Sign(simPos.x) * (TableHalfWidth + 0.55f);
                    simVel.x = -simVel.x * 0.65f;
                }

                if (simPos.y <= TableSurfaceY + BallRadius &&
                    simVel.y < 0f &&
                    Mathf.Abs(simPos.x) <= TableHalfWidth + 0.12f &&
                    Mathf.Abs(simPos.z) <= TableHalfLength + 0.12f)
                {
                    simPos.y = TableSurfaceY + BallRadius;
                    simVel.y = Mathf.Clamp(Mathf.Abs(simVel.y) * 0.76f, minBounceVy, maxBounceVy);
                    simBounced = true;
                }

                arcSimBuffer.Add(new TimelineArcNode { pos = simPos, vel = simVel, t = simT, bounced = simBounced });

                bool reached = towardBoss ? (simPos.z >= receiverZ) : (simPos.z <= receiverZ);
                if (reached) break;
            }

            if (arcSimBuffer.Count < 12 || simT < 0.14f) return;

            activeArcTotalDuration = simT;
            int nodeCount = Mathf.Clamp(ballData.timelineGhostCount, 8, MaxGhostNodes);

            for (int i = 0; i < nodeCount; i++)
            {
                float u = Mathf.Lerp(0.08f, 0.89f, nodeCount > 1 ? i / (float)(nodeCount - 1) : 0.5f);
                TimelineArcNode sampled = SampleDenseArc(arcSimBuffer, u * activeArcTotalDuration);
                activeArcNodes.Add(sampled);

                if (showRestingTimelineTrace && i < ghostOrbPool.Count && ghostOrbPool[i] != null)
                {
                    GameObject orb = ghostOrbPool[i];
                    orb.transform.position = sampled.pos;
                    orb.transform.localScale = Vector3.one * (BallRadius * 1.72f * ballData.visualScale);
                    orb.SetActive(true);
                }
            }

            if (showRestingTimelineTrace && timelineArcLine != null)
            {
                const int lineVerts = 36;
                timelineArcLine.startWidth = 0.012f;
                timelineArcLine.endWidth = 0.012f;
                timelineArcLine.startColor = new Color(1f, 1f, 1f, 0.24f);
                timelineArcLine.endColor = new Color(1f, 1f, 1f, 0.08f);
                timelineArcLine.positionCount = lineVerts;
                for (int i = 0; i < lineVerts; i++)
                {
                    float u = Mathf.Lerp(0.03f, 0.94f, i / (float)(lineVerts - 1));
                    timelineArcLine.SetPosition(i, SampleDenseArc(arcSimBuffer, u * activeArcTotalDuration).pos);
                }
                timelineArcLine.enabled = true;
            }

            IsTimelineArcActive = true;
            if (armAutoSnap && activeArcNodes.Count >= 7)
            {
                ArmSnapPlanForCurrentArc(forceSnap: false);
            }
        }

        private static TimelineArcNode SampleDenseArc(List<TimelineArcNode> samples, float targetT)
        {
            if (samples.Count == 0) return default;
            if (targetT <= samples[0].t) return samples[0];
            int last = samples.Count - 1;
            if (targetT >= samples[last].t) return samples[last];

            int lo = 0;
            int hi = last;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) >> 1;
                if (samples[mid].t <= targetT) lo = mid;
                else hi = mid;
            }

            TimelineArcNode a = samples[lo];
            TimelineArcNode b = samples[hi];
            float span = Mathf.Max(0.00001f, b.t - a.t);
            float f = Mathf.Clamp01((targetT - a.t) / span);
            return new TimelineArcNode
            {
                pos = Vector3.Lerp(a.pos, b.pos, f),
                vel = Vector3.Lerp(a.vel, b.vel, f),
                t = targetT,
                bounced = f < 0.5f ? a.bounced : b.bounced
            };
        }

        private void ArmSnapPlanForCurrentArc(bool forceSnap)
        {
            if (activeArcNodes.Count < 7) return;

            shotCanAutoSnap = true;
            shotForceSnap = forceSnap;
            plannedSnapForward = UnityEngine.Random.value < 0.5f;

            if (plannedSnapForward)
            {
                plannedTargetNodeIdx = ForwardNodeIndices[UnityEngine.Random.Range(0, ForwardNodeIndices.Length)];
                float nodeT = activeArcNodes[plannedTargetNodeIdx].t;
                float minTrig = activeArcTotalDuration * 0.10f;
                float maxTrig = Mathf.Max(minTrig + 0.01f, nodeT - activeArcTotalDuration * 0.16f);
                plannedTriggerFlightTime = UnityEngine.Random.Range(minTrig, maxTrig);
            }
            else
            {
                plannedTargetNodeIdx = BackNodeIndices[UnityEngine.Random.Range(0, BackNodeIndices.Length)];
                float nodeT = activeArcNodes[plannedTargetNodeIdx].t;
                float minTrig = nodeT + activeArcTotalDuration * 0.13f;
                float maxTrig = Mathf.Min(activeArcTotalDuration * 0.56f, nodeT + activeArcTotalDuration * 0.28f);
                if (maxTrig < minTrig) maxTrig = minTrig;
                plannedTriggerFlightTime = UnityEngine.Random.Range(minTrig, maxTrig);
            }
        }

        public void ArmPhaseTwoSynergySnapForCurrentShot()
        {
            if (!IsInPlay || !IsTimelineArcActive || HasSnappedThisShot || activeArcNodes.Count < 7)
                return;

            bossSnapCooldown = RollOwnerSnapCooldown(BossBallType);
            ArmSnapPlanForCurrentArc(forceSnap: true);
        }

        private int PickRandomValidNode(int[] candidates, bool wantForward)
        {
            int validCount = 0;
            int picked = -1;
            for (int i = 0; i < candidates.Length; i++)
            {
                int idx = candidates[i];
                if (idx < 0 || idx >= activeArcNodes.Count) continue;
                bool ok = wantForward
                    ? (flightTime < activeArcNodes[idx].t - 0.03f)
                    : (flightTime > activeArcNodes[idx].t + 0.03f);
                if (!ok) continue;
                validCount++;
                if (UnityEngine.Random.Range(0, validCount) == 0)
                    picked = idx;
            }
            return picked;
        }

        public bool TriggerPhaseTwoImmediateSnapAfterStop()
        {
            if (!IsInPlay || IsRewinding || !IsTimelineArcActive || HasSnappedThisShot || activeArcNodes.Count < 7)
                return false;

            int fwdPick = PickRandomValidNode(ForwardNodeIndices, wantForward: true);
            int backPick = PickRandomValidNode(BackNodeIndices, wantForward: false);
            bool wantForward = UnityEngine.Random.value < 0.5f;

            if (wantForward && fwdPick >= 0)
            {
                bossSnapCooldown = RollOwnerSnapCooldown(BossBallType);
                return ExecuteTimelineForwardSnap(fwdPick);
            }

            if (backPick >= 0)
            {
                bossSnapCooldown = RollOwnerSnapCooldown(BossBallType);
                return ExecuteTimelineBackSnapRedirect(backPick);
            }

            if (fwdPick >= 0)
            {
                bossSnapCooldown = RollOwnerSnapCooldown(BossBallType);
                return ExecuteTimelineForwardSnap(fwdPick);
            }

            return false;
        }

        private void UpdateTimelineSnapSystem(float rawDt)
        {
            bool bossTimeStopped = GameManager.Instance != null && GameManager.Instance.bossController != null &&
                                   GameManager.Instance.bossController.IsBossTimeStopActive;
            if (!bossTimeStopped)
            {
                if (BossBallType != null && BossBallType.isTimelineSnapBall && bossSnapCooldown > 0f)
                    bossSnapCooldown = Mathf.Max(0f, bossSnapCooldown - rawDt);
                if (PlayerBallType != null && PlayerBallType.isTimelineSnapBall && playerSnapCooldown > 0f)
                    playerSnapCooldown = Mathf.Max(0f, playerSnapCooldown - rawDt);
            }

            if (!IsTimelineArcActive || !shotCanAutoSnap || HasSnappedThisShot || bossTimeStopped)
                return;
            if (plannedTargetNodeIdx < 0 || plannedTargetNodeIdx >= activeArcNodes.Count)
                return;

            float ownerCd = LastHitterIsPlayer ? playerSnapCooldown : bossSnapCooldown;
            if (!shotForceSnap && ownerCd > 0f)
                return;

            if (flightTime < plannedTriggerFlightTime)
                return;

            if (plannedSnapForward)
            {
                int targetIdx = plannedTargetNodeIdx;
                if (flightTime >= activeArcNodes[targetIdx].t - 0.035f)
                {
                    targetIdx = PickRandomValidNode(ForwardNodeIndices, wantForward: true);
                    if (targetIdx < 0)
                    {
                        shotCanAutoSnap = false;
                        return;
                    }
                }

                if (ExecuteTimelineForwardSnap(targetIdx))
                {
                    ResetShooterSnapCooldown();
                }
            }
            else
            {
                int targetIdx = plannedTargetNodeIdx;
                if (flightTime <= activeArcNodes[targetIdx].t + 0.035f)
                    return;
                if (flightTime > activeArcTotalDuration * 0.74f)
                {
                    shotCanAutoSnap = false;
                    return;
                }

                if (ExecuteTimelineBackSnapRedirect(targetIdx))
                {
                    ResetShooterSnapCooldown();
                }
            }
        }

        private void ResetShooterSnapCooldown()
        {
            if (LastHitterIsPlayer)
                playerSnapCooldown = RollOwnerSnapCooldown(PlayerBallType);
            else
                bossSnapCooldown = RollOwnerSnapCooldown(BossBallType);
        }

        private bool ExecuteTimelineForwardSnap(int nodeIndex)
        {
            if (nodeIndex < 0 || nodeIndex >= activeArcNodes.Count) return false;
            TimelineArcNode target = activeArcNodes[nodeIndex];

            if (flightTime >= target.t - 0.015f) return false;

            Vector3 vanishPos = transform.position;
            HasSnappedThisShot = true;
            IsSnappedNormalSpeed = true;
            shotCanAutoSnap = false;
            shotForceSnap = false;

            EffectiveSpeedMult = 1.0f;
            skipHangTimer = HeadingToPlayer ? 0.09f : 0f;

            if (VfxManager.Instance != null) VfxManager.Instance.EmitTimeSkipVanish(vanishPos);

            transform.position = target.pos;
            PrevPosition = target.pos;
            Velocity = target.vel;
            flightTime = target.t;
            bouncedOnTargetSide = target.bounced;

            if (trail != null) trail.Clear();
            SyncActiveBallForShooter();
            UpdateShadowReticle();

            for (int i = 0; i <= nodeIndex && i < ghostOrbPool.Count; i++)
            {
                if (ghostOrbPool[i] != null) ghostOrbPool[i].SetActive(false);
            }

            if (VfxManager.Instance != null) VfxManager.Instance.EmitTimeSkipReappear(target.pos);
            FlashSnapStreak(vanishPos, target.pos, Color.white);
            if (TimekeeperScreenEffects.Instance != null) TimekeeperScreenEffects.Instance.TriggerTimeSkipPulse();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayTimeSkip();
            if (UIManager.Instance != null) UIManager.Instance.ShowCallout("FORWARD SNAP »", Palette.WindowGlow);

            if (LastHitterIsPlayer && GameManager.Instance != null && GameManager.Instance.bossController != null)
                GameManager.Instance.bossController.OnPlayerTimeSkipSurprise();

            return true;
        }

        private bool ExecuteTimelineBackSnapRedirect(int nodeIndex)
        {
            if (nodeIndex < 0 || nodeIndex >= activeArcNodes.Count) return false;
            TimelineArcNode target = activeArcNodes[nodeIndex];

            if (flightTime <= target.t + 0.015f) return false;

            Vector3 vanishPos = transform.position;
            HasSnappedThisShot = true;
            IsSnappedNormalSpeed = true;
            shotCanAutoSnap = false;
            shotForceSnap = false;

            if (VfxManager.Instance != null) VfxManager.Instance.EmitBackSnapVanish(vanishPos);

            bool towardBoss = LastHitterIsPlayer;
            float defenderX = 0f;
            if (!towardBoss && GameManager.Instance != null && GameManager.Instance.playerPaddle != null)
                defenderX = GameManager.Instance.playerPaddle.transform.position.x;
            else if (towardBoss && GameManager.Instance != null && GameManager.Instance.bossController != null && GameManager.Instance.bossController.paddleAnchor != null)
                defenderX = GameManager.Instance.bossController.paddleAnchor.position.x;

            float refX = Mathf.Abs(currentShotArrivalX) >= 0.35f ? currentShotArrivalX : defenderX;
            float oppositeSign = refX >= 0f ? -1f : 1f;
            float maxLane = towardBoss ? 1.85f : 1.32f;
            float minLane = towardBoss ? 0.95f : 0.65f;
            float newArrivalX = Mathf.Clamp(oppositeSign * UnityEngine.Random.Range(minLane, maxLane), -maxLane, maxLane);
            currentShotArrivalX = newArrivalX;

            float receiverPaddleZ = towardBoss ? 3.32f : -3.32f;
            float landZ = towardBoss ? UnityEngine.Random.Range(1.75f, 2.48f) : UnityEngine.Random.Range(-2.48f, -1.75f);
            float totalZ = Mathf.Max(0.6f, Mathf.Abs(receiverPaddleZ - target.pos.z));
            float bounceFrac = Mathf.Clamp(Mathf.Abs(landZ - target.pos.z) / totalZ, 0.50f, 0.92f);
            float landX = Mathf.Lerp(target.pos.x, newArrivalX, bounceFrac);

            bouncedOnTargetSide = false;
            flightTime = 0f;
            skipHangTimer = !towardBoss ? 0.10f : 0f;

            EffectiveSpeedMult = 1.0f;
            LaunchBallistic(target.pos, new Vector3(landX, TableSurfaceY + BallRadius, landZ), currentShotBaseSpeed, 0.10f);

            if (trail != null) trail.Clear();
            SyncActiveBallForShooter();
            UpdateShadowReticle();

            BallTypeData shooterBall = GetShooterBall(shooterIsPlayer: LastHitterIsPlayer);
            BuildTimelineArcForCurrentShot(shooterBall, armAutoSnap: false);

            if (VfxManager.Instance != null) VfxManager.Instance.EmitBackSnapFlash(target.pos);
            FlashSnapStreak(vanishPos, target.pos, Palette.FromHex("#FF8A2B"));
            if (TimekeeperScreenEffects.Instance != null) TimekeeperScreenEffects.Instance.TriggerBackSnapPulse();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayTimeSkip();
            if (UIManager.Instance != null) UIManager.Instance.ShowCallout("« BACK SNAP!", Palette.FromHex("#FF8A2B"));

            if (LastHitterIsPlayer && GameManager.Instance != null && GameManager.Instance.bossController != null)
                GameManager.Instance.bossController.OnPlayerTimeRewindSurprise(vanishPos.x);

            return true;
        }

        public void BeginRewind(Vector3 targetPos, float duration, Action onComplete)
        {
            if (!IsInPlay) return;
            CancelRewind();
            ClearTimelineArc();
            rewindRoutine = StartCoroutine(RewindCoroutine(targetPos, Mathf.Max(0.18f, duration), onComplete));
        }

        private IEnumerator RewindCoroutine(Vector3 targetPos, float duration, Action onComplete)
        {
            IsRewinding = true;
            if (TimekeeperScreenEffects.Instance != null) TimekeeperScreenEffects.Instance.SetTimeRewindActive(true);
            if (TimekeeperArenaController.Instance != null) TimekeeperArenaController.Instance.SetVisualTimeFlow(-3.8f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayTimeRewind();

            rewindPathBuffer.Clear();
            rewindPathBuffer.Add(transform.position);
            for (int i = trajectoryHistory.Count - 1; i >= 0; i--)
                rewindPathBuffer.Add(trajectoryHistory[i].pos);
            rewindPathBuffer.Add(targetPos);

            float elapsed = 0f;
            float echoTimer = 0f;

            while (elapsed < duration)
            {
                if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
                {
                    yield return null;
                    continue;
                }
                if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
                {
                    IsRewinding = false;
                    rewindRoutine = null;
                    if (TimekeeperScreenEffects.Instance != null) TimekeeperScreenEffects.Instance.SetTimeRewindActive(false);
                    if (TimekeeperArenaController.Instance != null) TimekeeperArenaController.Instance.SetVisualTimeFlow(1f);
                    yield break;
                }

                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float eased = u < 0.5f ? 4f * u * u * u : 1f - Mathf.Pow(-2f * u + 2f, 3f) * 0.5f;

                float fIdx = eased * (rewindPathBuffer.Count - 1);
                int idxA = Mathf.Clamp(Mathf.FloorToInt(fIdx), 0, rewindPathBuffer.Count - 1);
                int idxB = Mathf.Clamp(idxA + 1, 0, rewindPathBuffer.Count - 1);
                Vector3 pos = Vector3.Lerp(rewindPathBuffer[idxA], rewindPathBuffer[idxB], fIdx - idxA);
                transform.position = pos;
                UpdateShadowReticle();

                echoTimer -= Time.unscaledDeltaTime;
                if (echoTimer <= 0f)
                {
                    echoTimer = 0.045f;
                    if (VfxManager.Instance != null)
                        VfxManager.Instance.EmitRewindAfterimage(pos);
                }

                yield return null;
            }

            transform.position = targetPos;
            if (trail != null) trail.Clear();
            if (TimekeeperScreenEffects.Instance != null) TimekeeperScreenEffects.Instance.SetTimeRewindActive(false);
            if (TimekeeperArenaController.Instance != null) TimekeeperArenaController.Instance.SetVisualTimeFlow(1f);

            IsRewinding = false;
            rewindRoutine = null;
            onComplete?.Invoke();
        }

        private void LaunchBallistic(Vector3 startPos, Vector3 landPos, float speedZ, float extraApex)
        {
            transform.position = startPos;
            PrevPosition = startPos;
            float distZ = Mathf.Abs(landPos.z - startPos.z);
            float flightDur = Mathf.Clamp(distZ / Mathf.Max(speedZ, 3.5f), 0.26f, 1.25f);
            float g = baseGravity * (CurrentBallType != null ? CurrentBallType.gravityScale : 1f);

            float vx = (landPos.x - startPos.x) / flightDur;
            float vz = (landPos.z - startPos.z) / flightDur;
            float vy = (landPos.y - startPos.y + 0.5f * g * flightDur * flightDur) / flightDur + extraApex * 4.5f;

            Velocity = new Vector3(vx, vy, vz);
        }

        public float ComputeCurrentDamage(float baseDamage, float paddleDamageBonus, BallTypeData overrideBall = null)
        {
            BallTypeData bt = overrideBall ?? PlayerBallType ?? CurrentBallType;
            float typeMult = bt != null ? bt.damageMultiplier : 1.0f;
            float rallyPerHit = bt != null ? bt.rallyDamagePerHit : 2.0f;
            float maxRallyBonus = bt != null ? bt.maxRallyDamageBonus : 12f;
            float rallyBonus = Mathf.Min(RallyCount * rallyPerHit, maxRallyBonus);
            float perfectMult = LastHitWasPlayerPerfect ? (bt != null ? bt.perfectDamageMultiplier : 1.40f) : 1.0f;
            return Mathf.Round((baseDamage + paddleDamageBonus + rallyBonus) * typeMult * perfectMult);
        }

        public Vector3 PredictLandingAtZ(float targetZ)
        {
            if (!IsInPlay || Mathf.Abs(Velocity.z) < 0.05f) return transform.position;
            float dt = (targetZ - transform.position.z) / Velocity.z;
            if (dt < 0f) return transform.position;
            float x = Mathf.Clamp(transform.position.x + Velocity.x * dt, -TableHalfWidth - 0.28f, TableHalfWidth + 0.28f);
            return new Vector3(x, TableSurfaceY + 0.45f, targetZ);
        }

        private void Update()
        {
            if (!IsInPlay || IsRewinding)
            {
                UpdateShadowReticle();
                return;
            }
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
                return;

            float rawDt = Time.deltaTime;

            if (skipHangTimer > 0f)
            {
                skipHangTimer -= Time.unscaledDeltaTime;
                UpdateShadowReticle();
                return;
            }

            RefreshEffectiveSpeedMultiplier();

            historySampleTimer -= rawDt;
            if (historySampleTimer <= 0f)
            {
                historySampleTimer = 0.02f;
                trajectoryHistory.Add(new TrajectorySample { pos = transform.position, vel = Velocity });
                if (trajectoryHistory.Count > 120) trajectoryHistory.RemoveAt(0);
            }

            float dt = rawDt * EffectiveSpeedMult;
            flightTime += dt;

            UpdateTimelineSnapSystem(rawDt);
            if (skipHangTimer > 0f)
                return;

            float gravityScale = CurrentBallType != null ? CurrentBallType.gravityScale : 1f;
            Vector3 vel = Velocity;
            vel.y -= (baseGravity * gravityScale) * dt;

            Vector3 prevPos = transform.position;
            PrevPosition = prevPos;
            Vector3 nextPos = prevPos + vel * dt;

            if (Mathf.Abs(nextPos.x) > TableHalfWidth + 0.55f)
            {
                nextPos.x = Mathf.Sign(nextPos.x) * (TableHalfWidth + 0.55f);
                vel.x = -vel.x * 0.65f;
            }

            if (prevPos.z * nextPos.z <= 0f)
            {
                SyncActiveBallForShooter();
            }

            // Table surface bounce
            if (nextPos.y <= TableSurfaceY + BallRadius &&
                vel.y < 0f &&
                Mathf.Abs(nextPos.x) <= TableHalfWidth + 0.12f &&
                Mathf.Abs(nextPos.z) <= TableHalfLength + 0.12f)
            {
                nextPos.y = TableSurfaceY + BallRadius;
                float minBounceVy = CurrentBallType != null ? CurrentBallType.minBounceVerticalVelocity : 4.25f;
                float maxBounceVy = CurrentBallType != null ? CurrentBallType.maxBounceVerticalVelocity : 5.75f;
                vel.y = Mathf.Clamp(Mathf.Abs(vel.y) * 0.76f, minBounceVy, maxBounceVy);
                bouncedOnTargetSide = true;

                if (AudioManager.Instance != null) AudioManager.Instance.PlayTableBounce(false);
                if (VfxManager.Instance != null)
                {
                    Color ringCol = CurrentBallType != null ? CurrentBallType.GetColor() : Palette.ParchmentIvory;
                    VfxManager.Instance.EmitBurst(new Vector3(nextPos.x, TableSurfaceY + 0.02f, nextPos.z), ringCol, 6, 0.7f, 0.75f);
                }
            }

            Velocity = vel;
            transform.position = nextPos;
            transform.Rotate(new Vector3(vel.z, 0f, -vel.x) * (dt * 65f), Space.World);
            UpdateShadowReticle();

            if (nextPos.z < PlayerMissZ || (bouncedOnTargetSide && nextPos.y < 0.35f && nextPos.z < 0f))
            {
                IsInPlay = false;
                ClearTimelineArc();
                if (GameManager.Instance != null) GameManager.Instance.OnPointScored(playerScored: false, impactPos: nextPos);
            }
            else if (nextPos.z > BossMissZ || (bouncedOnTargetSide && nextPos.y < 0.35f && nextPos.z > 0f))
            {
                IsInPlay = false;
                ClearTimelineArc();
                if (GameManager.Instance != null) GameManager.Instance.OnPointScored(playerScored: true, impactPos: nextPos);
            }
        }

        private void UpdateShadowReticle()
        {
            if (shadowReticle == null) return;
            Vector3 p = transform.position;
            bool overTable = Mathf.Abs(p.x) <= TableHalfWidth + 0.25f && Mathf.Abs(p.z) <= TableHalfLength + 0.25f;
            bool shouldShow = overTable && (IsInPlay || IsHeldForServe);
            if (shadowReticle.gameObject.activeSelf != shouldShow)
                shadowReticle.gameObject.SetActive(shouldShow);
            if (!shouldShow) return;

            shadowReticle.position = new Vector3(
                Mathf.Clamp(p.x, -TableHalfWidth, TableHalfWidth),
                TableSurfaceY + 0.012f,
                Mathf.Clamp(p.z, -TableHalfLength, TableHalfLength)
            );
            float height = Mathf.Max(0f, p.y - TableSurfaceY);
            float s = Mathf.Lerp(0.28f, 0.09f, Mathf.Clamp01(height / 1.8f));
            shadowReticle.localScale = new Vector3(s, 0.008f, s);
        }
    }
}
