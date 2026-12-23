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
    }
}
