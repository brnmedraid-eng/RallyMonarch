using System.Collections.Generic;
using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Owns Boss #1: The Timekeeper's dedicated Clockwork Observatory Arena, sculpted Clockwork Table,
    /// and the 4 Ever-Changing Time Zones (+0.75x Speed / -0.25x Slow, opposite diagonal layout).
    ///
    /// Rules:
    /// - All 4 table quadrants are active at all times on both halves (+0.75x Fast / -0.25x Slow).
    /// - Phase 1: Periodically ticks and flips all 4 quadrants to their opposite (Speed <-> Slow).
    /// - Phase 2 (< 50% HP): Rotates all 4 quadrants clockwise every 3.0s with a clock-sweep hand & SFX.
    /// </summary>
    public class TimekeeperArenaController : MonoBehaviour
    {
        public static TimekeeperArenaController Instance { get; private set; }

        [Header("Arena & Table Roots")]
        public GameObject timekeeperArenaRoot;
        public GameObject timekeeperTableRoot;

        [Header("Zone Balance Tunables")]
        public float fastZoneDelta = 0.75f;
        public float slowZoneDelta = -0.25f;
        public float phase1FlipInterval = 4.6f;
        public float phase2RotateInterval = 3.0f;

        public bool IsActive { get; private set; }
        public bool IsPhaseTwo { get; private set; }

        // Quadrant indices in clockwise order viewed from above:
        // 0 = Boss Left  (x < 0, z > 0)
        // 1 = Boss Right (x > 0, z > 0)
        // 2 = Player Right (x > 0, z < 0)
        // 3 = Player Left  (x < 0, z < 0)
        // Opposite layout: (0 & 2) always share polarity; (1 & 3) always share opposite polarity.
        private int rotationStep;
        private float zoneTimer;
        private float flipFlashTimer;
        private bool telegraphPlayed;
        private float visualClockTime;
        private float arenaTimeFlow = 1f; // 0 during Time Stop, -3.5 during Time Rewind, 1 normally

        private MeshRenderer[] zoneRenderers = new MeshRenderer[4];
        private Material fastZoneMat;
        private Material slowZoneMat;
        private Transform sweepHandPivot;
        private MeshRenderer sweepHandRenderer;
        private Material sweepHandMat;
        private GameObject zonesRoot;

        // Cached animated observatory parts from Arena_Timekeeper.fbx
        private readonly List<Transform> pendulums = new List<Transform>();
        private readonly List<Transform> astrolabes = new List<Transform>();
        private Transform roseClockHands;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            CacheObservatoryParts();
            BuildTimeZoneVisuals();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void CacheObservatoryParts()
        {
            pendulums.Clear();
            astrolabes.Clear();
            roseClockHands = null;
            if (timekeeperArenaRoot == null) return;

            foreach (Transform t in timekeeperArenaRoot.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("Pendulum_")) pendulums.Add(t);
                else if (n.StartsWith("Astrolabe_")) astrolabes.Add(t);
                else if (n.Contains("RoseHands")) roseClockHands = t;
            }
        }

        public void SetArenaActive(bool active)
        {
            IsActive = active;
            IsPhaseTwo = false;
            rotationStep = 0;
            zoneTimer = phase1FlipInterval;
            flipFlashTimer = 0f;
            telegraphPlayed = false;
            arenaTimeFlow = 1f;

            if (timekeeperArenaRoot != null) timekeeperArenaRoot.SetActive(active);
            if (timekeeperTableRoot != null) timekeeperTableRoot.SetActive(active);
            if (zonesRoot != null) zonesRoot.SetActive(active);

            if (active)
            {
                CacheObservatoryParts();
                RefreshZoneMaterials();
                if (sweepHandPivot != null) sweepHandPivot.gameObject.SetActive(false);
            }
        }

        public void SetPhaseTwo(bool phaseTwo)
        {
            if (IsPhaseTwo == phaseTwo) return;
            IsPhaseTwo = phaseTwo;
            zoneTimer = phaseTwo ? phase2RotateInterval : phase1FlipInterval;
            telegraphPlayed = false;
            if (sweepHandPivot != null)
                sweepHandPivot.gameObject.SetActive(phaseTwo && IsActive);
        }

        public void SetVisualTimeFlow(float flow)
        {
            arenaTimeFlow = flow;
        }

        /// <summary>
        /// All 4 quadrants are active at all times on both halves of the table:
        /// Fast quadrants apply +0.75x (1.75x), Slow quadrants apply -0.25x (0.75x).
        /// (Chronos Orb Snaps still bypass zone modifiers inside BallController.)
        /// </summary>
        public float GetZoneSpeedDelta(Vector3 ballPos, bool lastHitterIsPlayer)
        {
            if (!IsActive) return 0f;

            int quad = GetQuadrantIndex(ballPos.x, ballPos.z);
            return IsQuadrantFast(quad) ? fastZoneDelta : slowZoneDelta;
        }

        public bool IsQuadrantFast(int quadIndex)
        {
            // Clockwise 0=BossL, 1=BossR, 2=PlayerR, 3=PlayerL
            // Opposite across net: BossL(0) != PlayerL(3), BossR(1) != PlayerR(2)
            // Diagonals match: (0,2) share polarity, (1,3) share opposite polarity
            return ((quadIndex + rotationStep) % 2) == 0;
        }

        private static int GetQuadrantIndex(float x, float z)
        {
            if (z >= 0f)
                return x < 0f ? 0 : 1; // 0 = BossLeft, 1 = BossRight
            return x >= 0f ? 2 : 3;    // 2 = PlayerRight, 3 = PlayerLeft
        }

        private void Update()
        {
            if (!IsActive) return;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
                return;

            float dt = Time.deltaTime;
            visualClockTime += Time.unscaledDeltaTime * arenaTimeFlow;
            AnimateObservatoryArchitecture();

            if (flipFlashTimer > 0f)
            {
                flipFlashTimer = Mathf.Max(0f, flipFlashTimer - Time.unscaledDeltaTime);
                UpdateZonePulseColors();
            }

            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            // Pause zone countdown during Time Stop / Rewind
            if (Mathf.Abs(arenaTimeFlow) < 0.05f || arenaTimeFlow < 0f)
                return;

            float interval = IsPhaseTwo ? phase2RotateInterval : phase1FlipInterval;
            zoneTimer -= dt;

            // Phase 2 continuous clockwise radar hand sweeping over the court!
            if (IsPhaseTwo && sweepHandPivot != null)
            {
                float progress01 = 1f - Mathf.Clamp01(zoneTimer / interval);
                float baseAngle = rotationStep * 90f;
                sweepHandPivot.localRotation = Quaternion.Euler(0f, baseAngle + progress01 * 90f, 0f);
            }

            // Brief 0.55s pre-tick visual glow warning in Phase 1
            if (!IsPhaseTwo && !telegraphPlayed && zoneTimer <= 0.55f)
            {
                telegraphPlayed = true;
                flipFlashTimer = 0.22f;
            }

            if (zoneTimer <= 0f)
            {
                zoneTimer = interval;
                telegraphPlayed = false;
                rotationStep = (rotationStep + 1) % 4;
                flipFlashTimer = 0.45f;
                RefreshZoneMaterials();

                if (AudioManager.Instance != null)
                {
                    if (IsPhaseTwo) AudioManager.Instance.PlayClockZoneSweep();
                    else AudioManager.Instance.PlayClockZoneTick();
                }

                if (VfxManager.Instance != null)
                    VfxManager.Instance.EmitBurst(new Vector3(0f, 1.15f, 0f), Palette.GiltAccent, 16, 1.2f, 0.9f);
            }
        }

        private void AnimateObservatoryArchitecture()
        {
            for (int i = 0; i < pendulums.Count; i++)
            {
                if (pendulums[i] == null) continue;
                float phase = i * 1.15f;
                float swingDeg = Mathf.Sin(visualClockTime * 1.35f + phase) * 11f;
                // Pendulums swing cleanly front-to-back along the cathedral side aisles
                pendulums[i].localRotation = Quaternion.Euler(-90f + swingDeg, 0f, 0f);
            }

            for (int i = 0; i < astrolabes.Count; i++)
            {
                if (astrolabes[i] == null) continue;
                float dir = (i % 2 == 0) ? 1f : -1f;
                astrolabes[i].localRotation = Quaternion.Euler(-90f + Mathf.Sin(visualClockTime * 0.5f) * 8f, visualClockTime * 18f * dir, 0f);
            }

            if (roseClockHands != null)
            {
                roseClockHands.localRotation = Quaternion.Euler(0f, 0f, -visualClockTime * 10f) * Quaternion.Euler(-90f, 0f, 0f);
            }
        }

        private void BuildTimeZoneVisuals()
        {
            zonesRoot = new GameObject("Timekeeper_TimeZones");
            zonesRoot.transform.SetParent(transform, false);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");

            fastZoneMat = new Material(unlit);
            fastZoneMat.name = "Mat_ZoneFast";
            fastZoneMat.mainTexture = GenerateFastChevronTexture(512);
            fastZoneMat.color = Color.white;

            slowZoneMat = new Material(unlit);
            slowZoneMat.name = "Mat_ZoneSlow";
            slowZoneMat.mainTexture = GenerateSlowSnowflakeTexture(512);
            slowZoneMat.color = Color.white;

            // Exact quadrant placements inside TableHalfWidth=2.05, TableHalfLength=3.25 at Y=1.004
            Vector3[] centers =
            {
                new Vector3(-1.02f, 1.004f,  1.62f), // 0: Boss Left
                new Vector3( 1.02f, 1.004f,  1.62f), // 1: Boss Right
                new Vector3( 1.02f, 1.004f, -1.62f), // 2: Player Right
                new Vector3(-1.02f, 1.004f, -1.62f), // 3: Player Left
            };

            for (int i = 0; i < 4; i++)
            {
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = $"TimeZone_Q{i}";
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(zonesRoot.transform, false);
                q.transform.position = centers[i];
                // Flip boss-side chevron orientation so chevrons point toward the receiver cleanly
                float yaw = i < 2 ? 180f : 0f;
                q.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
                q.transform.localScale = new Vector3(1.98f, 3.16f, 1f);
                zoneRenderers[i] = q.GetComponent<MeshRenderer>();
                zoneRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                zoneRenderers[i].receiveShadows = false;
            }

            // Phase 2 Golden Clock-Sweep Hand hovering just above the table surface
            var pivotGo = new GameObject("Phase2_ClockSweepHand");
            pivotGo.transform.SetParent(zonesRoot.transform, false);
            pivotGo.transform.position = new Vector3(0f, 1.018f, 0f);
            sweepHandPivot = pivotGo.transform;

            var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade.name = "SweepBlade";
            Destroy(blade.GetComponent<Collider>());
            blade.transform.SetParent(sweepHandPivot, false);
            blade.transform.localPosition = new Vector3(0f, 0f, 1.55f);
            blade.transform.localScale = new Vector3(0.07f, 0.012f, 3.10f);
            sweepHandMat = new Material(unlit);
            sweepHandMat.color = Palette.GiltAccent;
            sweepHandRenderer = blade.GetComponent<MeshRenderer>();
            sweepHandRenderer.sharedMaterial = sweepHandMat;
            sweepHandRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sweepHandPivot.gameObject.SetActive(false);

            RefreshZoneMaterials();
            zonesRoot.SetActive(false);
        }

        private void RefreshZoneMaterials()
        {
            for (int i = 0; i < 4; i++)
            {
                if (zoneRenderers[i] == null) continue;
                zoneRenderers[i].sharedMaterial = IsQuadrantFast(i) ? fastZoneMat : slowZoneMat;
            }
            UpdateZonePulseColors();
        }

        private void UpdateZonePulseColors()
        {
            float boost = flipFlashTimer > 0f ? 1f + 0.45f * (flipFlashTimer / 0.45f) : 1f;
            if (fastZoneMat != null) fastZoneMat.color = new Color(boost, boost, boost, 1f);
            if (slowZoneMat != null) slowZoneMat.color = new Color(boost, boost, boost, 1f);
        }

        // -------------------------------------------------------------------
        // Procedural 512x512 Tabletop Zone Textures matching Concept Image 2:
        // Glowing Amber-Gold Triple Chevrons (FAST) & Cyan Clockwork Snowflake (SLOW)
        // -------------------------------------------------------------------
        private Texture2D GenerateFastChevronTexture(int sz)
        {
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color bgDark = Palette.FromHex("#4B2316");
            Color bgWarm = Palette.FromHex("#8A3D1D");
            Color borderCol = Palette.GiltAccent;
            Color chevCore = Palette.FromHex("#FFF1B8");
            Color chevGlow = Palette.GiltAccent;

            Color[] pixels = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float v = y / (float)(sz - 1);
                for (int x = 0; x < sz; x++)
                {
                    float u = x / (float)(sz - 1);
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float radial = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 0.85f);
                    Color c = Color.Lerp(bgDark, bgWarm, radial);

                    // Ornate double brass border frame
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    if (edge < 0.026f || (edge > 0.044f && edge < 0.056f))
                        c = Color.Lerp(c, borderCol, 0.92f);

                    // Subtle clockwork circle inlay behind chevrons
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (Mathf.Abs(dist - 0.62f) < 0.014f || Mathf.Abs(dist - 0.44f) < 0.008f)
                        c = Color.Lerp(c, borderCol, 0.45f);

                    // 4 crisp bright golden acceleration chevrons pointing forward (+v)
                    float chevMask = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        float cy = 0.24f + k * 0.17f;
                        float localY = v - cy + Mathf.Abs(u - 0.5f) * 0.58f;
                        if (Mathf.Abs(u - 0.5f) < 0.30f && localY > 0f && localY < 0.078f)
                            chevMask = Mathf.Max(chevMask, 1f);
                        else if (Mathf.Abs(u - 0.5f) < 0.33f && localY > -0.025f && localY < 0.105f)
                            chevMask = Mathf.Max(chevMask, 0.42f);
                    }
                    if (chevMask > 0.8f) c = Color.Lerp(chevGlow, chevCore, 0.55f);
                    else if (chevMask > 0.1f) c = Color.Lerp(c, chevGlow, chevMask);

                    pixels[y * sz + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private Texture2D GenerateSlowSnowflakeTexture(int sz)
        {
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color bgDark = Palette.FromHex("#14344B");
            Color bgGlow = Palette.FromHex("#246685");
            Color cyanBright = Palette.FrostIce;
            Color cyanCore = Palette.FromHex("#E6FAFF");

            Color[] pixels = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float v = y / (float)(sz - 1);
                for (int x = 0; x < sz; x++)
                {
                    float u = x / (float)(sz - 1);
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    float radial = Mathf.Clamp01(1f - r * 0.85f);
                    Color c = Color.Lerp(bgDark, bgGlow, radial);

                    // Crisp glowing cyan border frame
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    if (edge < 0.026f || (edge > 0.044f && edge < 0.056f))
                        c = Color.Lerp(c, cyanBright, 0.92f);

                    // Clockwork Frost Mandala: concentric clock rings + 8 radial crystalline spokes
                    float glyph = 0f;
                    if (Mathf.Abs(r - 0.56f) < 0.020f || Mathf.Abs(r - 0.34f) < 0.018f || Mathf.Abs(r - 0.14f) < 0.016f)
                        glyph = 1f;

                    float sector = Mathf.Abs(Mathf.Sin(ang * 4f)); // 8 crisp spokes
                    if (r < 0.64f && r > 0.10f && sector < 0.09f)
                        glyph = Mathf.Max(glyph, 0.95f);

                    // Small frost branch ticks near spoke tips
                    float branch = Mathf.Abs(Mathf.Sin(ang * 8f));
                    if (r > 0.38f && r < 0.54f && branch < 0.07f)
                        glyph = Mathf.Max(glyph, 0.65f);

                    if (glyph > 0.8f) c = Color.Lerp(cyanBright, cyanCore, 0.55f);
                    else if (glyph > 0.1f) c = Color.Lerp(c, cyanBright, glyph);

                    pixels[y * sz + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
