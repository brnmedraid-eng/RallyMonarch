using System.Collections;
using UnityEngine;
using Unity.Cinemachine;

namespace RallyMonarch
{
    /// <summary>
    /// Centralized impact feel manager: hit-stop (unscaled time), Cinemachine Impulse screenshake,
    /// and brief screen accent flashes so effects never fight each other.
    /// </summary>
    public class FeelManager : MonoBehaviour
    {
        public static FeelManager Instance { get; private set; }

        [Header("Tunables")]
        public float perfectHitStopSeconds = 0.055f;
        public float damageHitStopSeconds = 0.070f;
        public float lightShakeForce = 0.12f;
        public float heavyShakeForce = 0.38f;

        private CinemachineImpulseSource impulseSource;
        private Coroutine hitStopRoutine;
        private float baseTimeScale = 1f;
        private bool isTimeSlowedByAbility;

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

        public void SetAbilityTimeScale(bool active, float scale = 0.32f)
        {
            isTimeSlowedByAbility = active;
            baseTimeScale = active ? scale : 1f;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing && hitStopRoutine == null)
            {
                Time.timeScale = baseTimeScale;
            }
        }

        public void TriggerShake(float force)
        {
            if (impulseSource == null) return;
            Vector3 vel = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.6f, -0.2f), -0.35f).normalized * force;
            impulseSource.GenerateImpulseWithVelocity(vel);
        }

        public void TriggerHitStop(float unscaledDuration)
        {
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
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
            isTimeSlowedByAbility = false;
            baseTimeScale = 1f;
            Time.timeScale = 1f;
        }

        private IEnumerator HitStopCoroutine(float duration)
        {
            Time.timeScale = 0.05f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            hitStopRoutine = null;
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Paused)
            {
                Time.timeScale = isTimeSlowedByAbility ? baseTimeScale : 1f;
            }
        }
    }
}
