using UnityEngine;
using Unity.Cinemachine;

namespace RallyMonarch
{
    /// <summary>
    /// Manages Cinemachine camera transitions (slow live Title orbit <-> over-the-shoulder Duel camera)
    /// and boss arena lighting atmosphere.
    /// </summary>
    public class ArenaController : MonoBehaviour
    {
        [Header("Cinemachine Cameras")]
        public CinemachineCamera gameplayCamera;
        public CinemachineCamera titleOrbitCamera;
        public Transform titleOrbitPivot;

        [Header("Mood Light")]
        public Light keyLight;

        private float orbitAngle;

        private void Update()
        {
            if (titleOrbitPivot != null && titleOrbitCamera != null &&
                titleOrbitCamera.Priority > (gameplayCamera != null ? gameplayCamera.Priority : 0))
            {
                orbitAngle += Time.unscaledDeltaTime * 5.2f;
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
            bool isTimekeeper = boss != null && boss.isTimekeeperBoss;
            if (TimekeeperArenaController.Instance != null)
                TimekeeperArenaController.Instance.SetArenaActive(isTimekeeper);

            if (keyLight != null)
            {
                keyLight.color = isTimekeeper
                    ? Color.Lerp(Palette.WarmSun, Palette.GiltAccent, 0.14f)
                    : Palette.WarmSun;
            }
        }
    }
}
