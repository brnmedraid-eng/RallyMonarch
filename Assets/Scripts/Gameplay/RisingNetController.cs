using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Controls the central mechanical Rising Net table twist.
    /// Rises & falls rhythmically during rallies; colliding balls rebound back faster!
    /// </summary>
    public class RisingNetController : MonoBehaviour
    {
        public const float TableSurfaceY = 1.0f;
        public const float BaseNetHeight = 0.25f;

        [Header("State")]
        public bool isRisingEnabled = true;
        public float minOffsetY = 0.0f;
        public float maxOffsetY = 0.42f;
        public float cycleSpeed = 1.05f;
        public float reboundSpeedMultiplier = 1.38f;

        private float phase;
        private float currentOffsetY;
        private float recoilTimer;
        private bool rallyActive;
        private Renderer[] renderers;
        private MaterialPropertyBlock propBlock;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public float CurrentTopY => TableSurfaceY + BaseNetHeight + currentOffsetY;

        private void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            propBlock = new MaterialPropertyBlock();
        }

        public void ConfigureForBoss(BossData boss)
        {
            if (boss == null) return;
            isRisingEnabled = boss.risingNetEnabled;
            minOffsetY = boss.netMinHeight;
            maxOffsetY = boss.netMaxHeight;
            cycleSpeed = boss.netCycleSpeed;
            reboundSpeedMultiplier = boss.netReboundSpeedMultiplier;
            phase = 0f;
            currentOffsetY = minOffsetY;
            ApplyTransform();
        }

        public void SetRallyActive(bool active)
        {
            rallyActive = active;
        }

        public void TriggerReboundFlash(Vector3 hitPos)
        {
            recoilTimer = 0.28f;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayNetClang();
            if (VfxManager.Instance != null) VfxManager.Instance.EmitBurst(hitPos, Palette.GiltAccent, 18, 1.35f, 1.05f);
            if (FeelManager.Instance != null) FeelManager.Instance.TriggerShake(0.18f);
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
                return;

            if (isRisingEnabled && rallyActive)
            {
                phase += Time.deltaTime * cycleSpeed;
                float wave = 0.5f - 0.5f * Mathf.Cos(phase);
                float targetOffset = Mathf.Lerp(minOffsetY, maxOffsetY, wave);
                currentOffsetY = Mathf.Lerp(currentOffsetY, targetOffset, Time.deltaTime * 6f);
            }
            else
            {
                currentOffsetY = Mathf.Lerp(currentOffsetY, minOffsetY, Time.deltaTime * 5f);
            }

            if (recoilTimer > 0f)
            {
                recoilTimer = Mathf.Max(0f, recoilTimer - Time.deltaTime);
            }

            ApplyTransform();
            ApplyGlow();
        }

        private void ApplyTransform()
        {
            float recoilJitter = recoilTimer > 0f ? Mathf.Sin(recoilTimer * 55f) * 0.035f * (recoilTimer / 0.28f) : 0f;
            transform.position = new Vector3(0f, TableSurfaceY + currentOffsetY, recoilJitter);
        }

        private void ApplyGlow()
        {
            if (renderers == null || propBlock == null) return;
            float heightT = maxOffsetY > 0.01f ? Mathf.InverseLerp(minOffsetY, maxOffsetY, currentOffsetY) : 0f;
            Color glow = recoilTimer > 0f
                ? Palette.Emissive(Palette.VermilionDanger, 1.8f * (recoilTimer / 0.28f))
                : Palette.Emissive(Palette.GiltAccent, heightT * 0.45f);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].GetPropertyBlock(propBlock);
                propBlock.SetColor(EmissionColorId, glow);
                renderers[i].SetPropertyBlock(propBlock);
            }
        }
    }
}
