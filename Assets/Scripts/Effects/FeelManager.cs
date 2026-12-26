using System.Collections;
using UnityEngine;
using Unity.Cinemachine;

namespace RallyMonarch
{
    /// <summary>
    /// Centralized impact feel & Time.timeScale owner:
    /// coordinates Pause, Hit-Stop, Player ability slow-mo, and Boss time-slow cleanly
    /// so unpausing or ending hit-stop always restores the active gameplay time scale.
    /// </summary>
    public class FeelManager : MonoBehaviour
    {
        public static FeelManager Instance { get; private set; }

        [Header("Tunables")]
        public float perfectHitStopSeconds = 0.055f;
        public float damageHitStopSeconds = 0.070f;
        public float hitStopTimeScale = 0.05f;
        public float lightShakeForce = 0.12f;
        public float heavyShakeForce = 0.38f;

        private CinemachineImpulseSource impulseSource;
        private Coroutine hitStopRoutine;

        private bool isPaused;
        private bool isHitStopActive;
        private bool isAbilitySlowActive;
        private float abilityTimeScale = 1f;
        private bool isBossTimeSlowActive;
        private float bossTimeScale = 1f;

        public bool IsPaused => isPaused;
        public bool IsAbilitySlowActive => isAbilitySlowActive;
        public bool IsBossTimeSlowActive => isBossTimeSlowActive;

        public float ActiveGameplayTimeScale
        {
            get
            {
                if (isAbilitySlowActive && isBossTimeSlowActive)
                    return Mathf.Min(abilityTimeScale, bossTimeScale);
                if (isAbilitySlowActive)
                    return abilityTimeScale;
                if (isBossTimeSlowActive)
                    return bossTimeScale;
                return 1f;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            impulseSource = GetComponent<CinemachineImpulseSource>();
            if (impulseSource == null)
                impulseSource = gameObject.AddComponent<CinemachineImpulseSource>();

            impulseSource.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            impulseSource.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            impulseSource.ImpulseDefinition.ImpulseDuration = 0.16f;
            impulseSource.DefaultVelocity = new Vector3(0.35f, -0.55f, -0.25f);
        }

        public void SetPaused(bool paused)
        {
            isPaused = paused;
            ApplyEffectiveTimeScale();
        }

        public void SetAbilityTimeScale(bool active, float scale = 0.32f)
        {
            isAbilitySlowActive = active;
            abilityTimeScale = active ? Mathf.Clamp(scale, 0.05f, 1f) : 1f;
            ApplyEffectiveTimeScale();
        }

        public void SetBossTimeScale(bool active, float scale = 0.35f)
        {
            isBossTimeSlowActive = active;
            bossTimeScale = active ? Mathf.Clamp(scale, 0.05f, 1f) : 1f;
            ApplyEffectiveTimeScale();
        }

        public void ApplyEffectiveTimeScale()
        {
            if (isPaused)
            {
                Time.timeScale = 0f;
                return;
            }

            if (isHitStopActive)
            {
                Time.timeScale = Mathf.Clamp(hitStopTimeScale, 0.01f, 1f);
                return;
            }

            Time.timeScale = ActiveGameplayTimeScale;
        }

        public void TriggerShake(float force)
        {
            if (impulseSource == null) return;
            Vector3 vel = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.6f, -0.2f), -0.35f).normalized * force;
            impulseSource.GenerateImpulseWithVelocity(vel);
        }

        public void TriggerHitStop(float unscaledDuration)
        {
            if (isPaused || (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused))
                return;
            if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
            hitStopRoutine = StartCoroutine(HitStopCoroutine(unscaledDuration));
        }

        public void OnPerfectSmash(Vector3 impactPos)
        {
            TriggerShake(lightShakeForce * 1.6f);
            TriggerHitStop(perfectHitStopSeconds);
            if (VfxManager.Instance != null)
                VfxManager.Instance.EmitBurst(impactPos, Palette.GiltAccent, 18, 1.35f, 1.15f);
            if (UIManager.Instance != null)
                UIManager.Instance.FlashScreen(Palette.GiltAccent, 0.22f, 0.12f);
        }

        public void OnDamageImpact(Vector3 impactPos, bool bossDamaged)
        {
            TriggerShake(heavyShakeForce);
            TriggerHitStop(damageHitStopSeconds);
            Color fxColor = bossDamaged ? Palette.GiltAccent : Palette.VermilionDanger;
            if (VfxManager.Instance != null)
                VfxManager.Instance.EmitBurst(impactPos, fxColor, 26, 1.6f, 1.3f);
            if (UIManager.Instance != null)
                UIManager.Instance.FlashScreen(bossDamaged ? Palette.GiltAccent : Palette.VermilionDanger, bossDamaged ? 0.25f : 0.42f, 0.18f);
        }

        public void RestoreTimeScale()
        {
            if (hitStopRoutine != null)
            {
                StopCoroutine(hitStopRoutine);
                hitStopRoutine = null;
            }
            isHitStopActive = false;
            isAbilitySlowActive = false;
            abilityTimeScale = 1f;
            isBossTimeSlowActive = false;
            bossTimeScale = 1f;
            isPaused = false;
            Time.timeScale = 1f;
        }

        private IEnumerator HitStopCoroutine(float duration)
        {
            isHitStopActive = true;
            ApplyEffectiveTimeScale();

            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (!isPaused)
                    elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            isHitStopActive = false;
            hitStopRoutine = null;
            ApplyEffectiveTimeScale();
        }
    }
}
