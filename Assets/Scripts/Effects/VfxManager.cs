using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Pooled, palette-disciplined ParticleSystem manager.
    /// Reuses fixed ParticleSystems via EmitParams — zero Instantiate/Destroy per hit.
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        public static VfxManager Instance { get; private set; }

        private ParticleSystem burstSystem;
        private ParticleSystem confettiSystem;
        private ParticleSystem ambientMotes;
        private Material particleMat;

        // Pre-warmed pooled VFX rigs (ZERO runtime CreatePrimitive / new Material / Destroy during combat!)
        private GameObject starFlashRoot;
        private Transform starSpikeV;
        private Transform starSpikeH;
        private Transform starRing;
        private Material starCoreMat;
        private Material starRingMat;
        private Coroutine starFlashRoutine;

        private const int RewindEchoPoolSize = 10;
        private readonly GameObject[] rewindEchoPool = new GameObject[RewindEchoPoolSize];
        private Material rewindEchoMat;
        private int rewindEchoCursor;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeSystems();
        }

        private void OnDestroy()
        {
            if (particleMat != null) Destroy(particleMat);
            if (starCoreMat != null) Destroy(starCoreMat);
            if (starRingMat != null) Destroy(starRingMat);
            if (rewindEchoMat != null) Destroy(rewindEchoMat);
        }

        private void InitializeSystems()
        {
            Shader spriteShader = Shader.Find("Sprites/Default");
            particleMat = new Material(spriteShader != null ? spriteShader : Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            particleMat.name = "Mat_PaletteParticles";
            particleMat.color = Palette.ParchmentIvory;
            particleMat.mainTexture = CreateDiamondSparkTexture();

            burstSystem = CreatePooledBurstSystem("VFX_BurstPool");
            confettiSystem = CreateConfettiSystem("VFX_MilestoneConfetti");
            ambientMotes = CreateAmbientMotes("VFX_ManorDustMotes");
            InitializePooledSnapAndRewindVfx();
        }

        private void InitializePooledSnapAndRewindVfx()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");

            starCoreMat = new Material(unlit) { name = "Mat_PooledSnapCore", color = Palette.WindowGlow };
            starRingMat = new Material(unlit) { name = "Mat_PooledSnapRing", color = Palette.GiltAccent };

            starFlashRoot = new GameObject("VFX_PooledTimeSkipFlash");
            starFlashRoot.transform.SetParent(transform, false);

            GameObject sv = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(sv.GetComponent<Collider>());
            sv.transform.SetParent(starFlashRoot.transform, false);
            var svRend = sv.GetComponent<Renderer>();
            svRend.sharedMaterial = starCoreMat;
            svRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            starSpikeV = sv.transform;

            GameObject sh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(sh.GetComponent<Collider>());
            sh.transform.SetParent(starFlashRoot.transform, false);
            var shRend = sh.GetComponent<Renderer>();
            shRend.sharedMaterial = starCoreMat;
            shRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            starSpikeH = sh.transform;

            GameObject sr = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(sr.GetComponent<Collider>());
            sr.transform.SetParent(starFlashRoot.transform, false);
            sr.transform.localPosition = new Vector3(0f, 0f, 0.14f);
            sr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var srRend = sr.GetComponent<Renderer>();
            srRend.sharedMaterial = starRingMat;
            srRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            starRing = sr.transform;
            starFlashRoot.SetActive(false);

            rewindEchoMat = new Material(unlit) { name = "Mat_PooledRewindEcho", color = Palette.FromHex("#FF8A2B") };
            for (int i = 0; i < RewindEchoPoolSize; i++)
            {
                GameObject echo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                echo.name = $"VFX_PooledRewindEcho_{i}";
                Destroy(echo.GetComponent<Collider>());
                echo.transform.SetParent(transform, false);
                var rend = echo.GetComponent<Renderer>();
                rend.sharedMaterial = rewindEchoMat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                echo.SetActive(false);
                rewindEchoPool[i] = echo;
            }
        }

        private Texture2D CreateDiamondSparkTexture()
        {
            const int sz = 32;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = Mathf.Abs(x - half) / half;
                    float dy = Mathf.Abs(y - half) / half;
                    float diamond = dx + dy;
                    float alpha = Mathf.Clamp01((1.0f - diamond) * 5.0f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private ParticleSystem CreatePooledBurstSystem(string goName)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = Palette.GiltAccent;
            main.gravityModifier = 0.45f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 240;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve curve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.7f, 0.65f),
                new Keyframe(1f, 0f)
            );
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.material = particleMat;
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private ParticleSystem CreateConfettiSystem(string goName)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.21f);
            main.startColor = new ParticleSystem.MinMaxGradient(Palette.GiltAccent, Palette.VerdigrisCurvy);
            main.gravityModifier = 0.85f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.4f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.8f, 0.7f),
                new Keyframe(1f, 0f)
            ));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.material = particleMat;
            return ps;
        }

        private ParticleSystem CreateAmbientMotes(string goName)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 3.2f, 0.4f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            main.startColor = Palette.WithAlpha(Palette.WarmSun, 0.42f);
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 5f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(8.5f, 3.6f, 8.5f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Palette.WarmSun, 0f), new GradientColorKey(Palette.ParchmentIvory, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.25f), new GradientAlphaKey(0.45f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = g;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.material = particleMat;
            ps.Play();
            return ps;
        }

        public void EmitBurst(Vector3 worldPos, Color color, int count = 12, float speedScale = 1.0f, float sizeScale = 1.0f)
        {
            if (burstSystem == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.85f + 0.15f;
                var p = new ParticleSystem.EmitParams
                {
                    position = worldPos + Random.insideUnitSphere * 0.05f,
                    velocity = dir.normalized * Random.Range(2.0f, 5.2f) * speedScale,
                    startSize = Random.Range(0.06f, 0.13f) * sizeScale,
                    startLifetime = Random.Range(0.24f, 0.48f),
                    startColor = color
                };
                burstSystem.Emit(p, 1);
            }
        }

        public void EmitMilestoneConfetti(Vector3 worldPos, int count = 42)
        {
            if (confettiSystem == null) return;
            Color[] colors = { Palette.GiltAccent, Palette.VerdigrisCurvy, Palette.ParchmentIvory, Palette.PlayerTerracotta };
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = new Vector3(Random.Range(-0.75f, 0.75f), Random.Range(0.8f, 1.5f), Random.Range(-0.75f, 0.75f)).normalized;
                var p = new ParticleSystem.EmitParams
                {
                    position = worldPos + new Vector3(Random.Range(-0.5f, 0.5f), 0.2f, Random.Range(-0.3f, 0.3f)),
                    velocity = dir * Random.Range(4.0f, 7.6f),
                    startSize = Random.Range(0.08f, 0.16f),
                    startLifetime = Random.Range(0.85f, 1.35f),
                    startColor = colors[i % colors.Length]
                };
                confettiSystem.Emit(p, 1);
            }
        }

        public int GetActiveBurstParticleCount() => burstSystem != null ? burstSystem.particleCount : 0;
        public int GetActiveConfettiParticleCount() => confettiSystem != null ? confettiSystem.particleCount : 0;

        /// <summary>
        /// Shattering pale gold & cyan clock-glass shards where the ball vanishes during Time Skip.
        /// </summary>
        public void EmitTimeSkipVanish(Vector3 worldPos)
        {
            EmitBurst(worldPos, Palette.GiltAccent, 14, 0.85f, 0.95f);
            EmitBurst(worldPos, Palette.FrostIce, 10, 0.65f, 0.80f);
        }

        /// <summary>
        /// Razor-sharp 4-point ULTRAKILL-style golden-white diamond star-flash + expanding clock-tick ring
        /// right where the ball snaps forward along its timeline!
        /// </summary>
        public void EmitTimeSkipReappear(Vector3 worldPos)
        {
            EmitBurst(worldPos, Palette.WindowGlow, 18, 1.55f, 1.20f);
            EmitBurst(worldPos, Palette.GiltAccent, 14, 1.25f, 1.05f);
            PlayPooledStarFlash(worldPos, Palette.WindowGlow, Palette.GiltAccent);
        }

        /// <summary>
        /// Warm amber-orange shatter + fiery clock-ring flash when Chronos Orb snaps BACK to a past node and redirects cross-court!
        /// </summary>
        public void EmitBackSnapVanish(Vector3 worldPos)
        {
            Color rewindOrange = Palette.FromHex("#FF8A2B");
            EmitBurst(worldPos, rewindOrange, 14, 0.90f, 0.95f);
            EmitBurst(worldPos, Palette.GiltAccent, 8, 0.65f, 0.78f);
        }

        public void EmitBackSnapFlash(Vector3 worldPos)
        {
            Color rewindOrange = Palette.FromHex("#FF8A2B");
            Color brightCore = Palette.FromHex("#FFE0A3");
            EmitBurst(worldPos, rewindOrange, 22, 1.60f, 1.25f);
            EmitBurst(worldPos, brightCore, 12, 1.20f, 1.00f);
            PlayPooledStarFlash(worldPos, brightCore, rewindOrange);
        }

        /// <summary>
        /// Warm amber-orange glowing echo spawned from a zero-alloc object pool along the ball's reverse path during Time Rewind.
        /// </summary>
        public void EmitRewindAfterimage(Vector3 worldPos)
        {
            Color rewindOrange = Palette.FromHex("#FF8A2B");
            EmitBurst(worldPos, rewindOrange, 4, 0.35f, 0.72f);

            GameObject echo = rewindEchoPool[rewindEchoCursor];
            rewindEchoCursor = (rewindEchoCursor + 1) % RewindEchoPoolSize;
            if (echo != null)
                StartCoroutine(PooledRewindEchoCoroutine(echo, worldPos));
        }

        private void PlayPooledStarFlash(Vector3 worldPos, Color coreCol, Color ringCol)
        {
            if (starFlashRoot == null) return;
            if (starFlashRoutine != null) StopCoroutine(starFlashRoutine);
            starFlashRoutine = StartCoroutine(PooledStarFlashCoroutine(worldPos, coreCol, ringCol));
        }

        private System.Collections.IEnumerator PooledStarFlashCoroutine(Vector3 worldPos, Color coreCol, Color ringCol)
        {
            starFlashRoot.transform.position = worldPos;
            if (starCoreMat != null) starCoreMat.color = coreCol;
            if (starRingMat != null) starRingMat.color = ringCol;
            starFlashRoot.SetActive(true);

            float elapsed = 0f;
            const float dur = 0.20f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float pop = Mathf.Sin(u * Mathf.PI);
                float shrink = 1f - u;

                starSpikeV.localScale = new Vector3(0.045f * shrink, Mathf.Lerp(0.35f, 1.45f, pop), 0.035f * shrink);
                starSpikeH.localScale = new Vector3(Mathf.Lerp(0.30f, 1.20f, pop), 0.045f * shrink, 0.035f * shrink);
                float rScale = Mathf.Lerp(0.28f, 1.15f, u);
                starRing.localScale = new Vector3(rScale, 0.006f * shrink, rScale);

                yield return null;
            }

            starFlashRoot.SetActive(false);
            starFlashRoutine = null;
        }

        private System.Collections.IEnumerator PooledRewindEchoCoroutine(GameObject echo, Vector3 worldPos)
        {
            echo.transform.position = worldPos;
            echo.transform.localScale = Vector3.one * 0.19f;
            echo.SetActive(true);

            float elapsed = 0f;
            const float dur = 0.22f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float shrink = Mathf.Clamp01(1f - elapsed / dur);
                echo.transform.localScale = Vector3.one * (0.19f * shrink);
                yield return null;
            }

            echo.SetActive(false);
        }
    }
}
