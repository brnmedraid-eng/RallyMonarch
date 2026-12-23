using UnityEngine;
using Unity.Cinemachine;

namespace RallyMonarch
{
    /// <summary>
    /// Manages the surreal manor court mood, Cinemachine camera transitions
    /// (slow live Title orbit <-> over-the-shoulder Duel camera), and Boss #2 Portal Rail visuals.
    /// </summary>
    public class ArenaController : MonoBehaviour
    {
        [Header("Cinemachine Cameras")]
        public CinemachineCamera gameplayCamera;
        public CinemachineCamera titleOrbitCamera;
        public Transform titleOrbitPivot;

        [Header("Portal Rails (Boss #2 & #4)")]
        public GameObject leftPortalRail;
        public GameObject rightPortalRail;

        [Header("Gravity Vortex (Boss #4)")]
        public Transform gravityVortexVisual;

        [Header("Mood Light")]
        public Light keyLight;

        private float orbitAngle;
        private bool arenaTiltEnabled;
        private float arenaTiltAmplitude = 3.2f;
        private Quaternion baseGameplayCamRot;
        private bool cachedGameplayRot;

        private void Start()
        {
            if (gameplayCamera != null)
            {
                baseGameplayCamRot = gameplayCamera.transform.rotation;
                cachedGameplayRot = true;
            }
        }

        private void Update()
        {
            if (titleOrbitPivot != null && titleOrbitCamera != null && titleOrbitCamera.Priority > (gameplayCamera != null ? gameplayCamera.Priority : 0))
            {
                orbitAngle += Time.unscaledDeltaTime * 5.2f; // Smooth ~5 deg/s idle orbit per game-shell floor
                titleOrbitPivot.rotation = Quaternion.Euler(0f, orbitAngle, 0f);
            }

            if (gravityVortexVisual != null && gravityVortexVisual.gameObject.activeSelf)
            {
                gravityVortexVisual.Rotate(0f, 52f * Time.deltaTime, 0f, Space.Self);
            }

            if (gameplayCamera != null && cachedGameplayRot)
            {
                bool tiltNow = arenaTiltEnabled && GameManager.Instance != null && GameManager.Instance.State == GameState.Playing;
                float roll = tiltNow ? Mathf.Sin(Time.time * 0.95f) * arenaTiltAmplitude : 0f;
                Quaternion targetRot = baseGameplayCamRot * Quaternion.Euler(0f, 0f, roll);
                gameplayCamera.transform.rotation = Quaternion.Slerp(gameplayCamera.transform.rotation, targetRot, Time.deltaTime * 4f);
            }
        }

        public void SetCameraMode(bool titleMode)
        {
            if (titleOrbitCamera != null) titleOrbitCamera.Priority = titleMode ? 20 : 5;
            if (gameplayCamera != null) gameplayCamera.Priority = titleMode ? 5 : 20;
        }

        public void ApplyBossAtmosphere(BossData boss)
        {
            bool portals = boss != null && boss.portalSideRailsEnabled;
            bool vortex = boss != null && boss.gravityVortexEnabled;
            bool magma = boss != null && boss.magmaHazardsEnabled;
            arenaTiltEnabled = boss != null && boss.arenaTiltEnabled;
            arenaTiltAmplitude = boss != null ? boss.arenaTiltAmplitude : 3.2f;

            if (leftPortalRail != null) leftPortalRail.SetActive(portals);
            if (rightPortalRail != null) rightPortalRail.SetActive(portals);
            if (gravityVortexVisual != null) gravityVortexVisual.gameObject.SetActive(vortex);

            if (keyLight != null)
            {
                if (vortex)
                    keyLight.color = Color.Lerp(Palette.WarmSun, Palette.VoidGlow, 0.24f);
                else if (magma)
                    keyLight.color = Color.Lerp(Palette.WarmSun, Palette.MagmaGlow, 0.22f);
                else if (portals)
                    keyLight.color = Color.Lerp(Palette.WarmSun, Palette.PrismCyan, 0.16f);
                else
                    keyLight.color = Palette.WarmSun;
            }
        }
    }
}
