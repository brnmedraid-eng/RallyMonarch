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

        [Header("Portal Rails (Boss #2)")]
        public GameObject leftPortalRail;
        public GameObject rightPortalRail;

        [Header("Mood Light")]
        public Light keyLight;

        private float orbitAngle;

        private void Update()
        {
            if (titleOrbitPivot != null && titleOrbitCamera != null && titleOrbitCamera.Priority > (gameplayCamera != null ? gameplayCamera.Priority : 0))
            {
                orbitAngle += Time.unscaledDeltaTime * 5.2f; // Smooth ~5 deg/s idle orbit per game-shell floor
                titleOrbitPivot.rotation = Quaternion.Euler(0f, orbitAngle, 0f);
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
            if (leftPortalRail != null) leftPortalRail.SetActive(portals);
            if (rightPortalRail != null) rightPortalRail.SetActive(portals);

            if (keyLight != null)
            {
                keyLight.color = portals
                    ? Color.Lerp(Palette.WarmSun, Palette.PrismCyan, 0.16f)
                    : Palette.WarmSun;
            }
        }
    }
}
