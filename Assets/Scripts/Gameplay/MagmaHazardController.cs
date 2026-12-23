using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Boss #3 (Cinderforge) table twist: Cracking Magma Pillars erupt on table lanes,
    /// ricocheting standard shots unpredictably, while Molten/Anvil strikes shatter them!
    /// </summary>
    public class MagmaHazardController : MonoBehaviour
    {
        [Header("Pooled Pillars")]
        public Transform[] pillars;

        private bool hazardsEnabled;
        private float spawnInterval = 4.2f;
        private float cycleTimer;
        private float[] pillarHeights;
        private bool[] pillarActive;
        private bool[] pillarTelegraphing;
        private float[] pillarTimers;
        private readonly Vector2[] laneSpots =
        {
            new Vector2(-0.78f, 0.72f),
            new Vector2(0.78f, -0.72f),
            new Vector2(0.72f, 0.82f),
            new Vector2(-0.72f, -0.82f)
        };
        private int spotCursor;

        private void Awake()
        {
            int count = pillars != null ? pillars.Length : 0;
            pillarHeights = new float[count];
            pillarActive = new bool[count];
            pillarTelegraphing = new bool[count];
            pillarTimers = new float[count];
            HideAll();
        }

        public void ConfigureForBoss(BossData boss)
        {
            hazardsEnabled = boss != null && boss.magmaHazardsEnabled;
            spawnInterval = boss != null ? boss.magmaSpawnInterval : 4.2f;
            cycleTimer = 1.6f;
            HideAll();
        }

        public void HideAll()
        {
            if (pillars == null) return;
            for (int i = 0; i < pillars.Length; i++)
            {
                if (pillars[i] == null) continue;
                pillarActive[i] = false;
                pillarTelegraphing[i] = false;
                pillarHeights[i] = 0f;
                pillarTimers[i] = 0f;
                pillars[i].gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (!hazardsEnabled || pillars == null || pillars.Length == 0) return;
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            float dt = Time.deltaTime;
            cycleTimer -= dt;
            if (cycleTimer <= 0f)
            {
                cycleTimer = spawnInterval;
                TryStartEruption();
            }

            for (int i = 0; i < pillars.Length; i++)
            {
                if (pillars[i] == null) continue;
                if (!pillarTelegraphing[i] && !pillarActive[i]) continue;

                pillarTimers[i] -= dt;
                if (pillarTelegraphing[i])
                {
                    // Warning rumble emerging just above table surface
                    float y = Mathf.Lerp(0.45f, 0.58f, Mathf.PingPong(Time.time * 8f, 1f));
                    pillars[i].position = new Vector3(pillars[i].position.x, y, pillars[i].position.z);
                    if (pillarTimers[i] <= 0f)
                    {
                        pillarTelegraphing[i] = false;
                        pillarActive[i] = true;
                        pillarTimers[i] = 5.5f;
                        if (VfxManager.Instance != null)
                            VfxManager.Instance.EmitBurst(new Vector3(pillars[i].position.x, 1.1f, pillars[i].position.z), Palette.MagmaGlow, 14, 1.1f, 1.0f);
                        if (AudioManager.Instance != null)
                            AudioManager.Instance.PlayTableBounce(heavy: true);
                    }
                }
                else if (pillarActive[i])
                {
                    pillarHeights[i] = Mathf.Lerp(pillarHeights[i], 1.0f, dt * 10f);
                    pillars[i].position = new Vector3(pillars[i].position.x, pillarHeights[i], pillars[i].position.z);
                    if (pillarTimers[i] <= 0f)
                    {
                        pillarActive[i] = false;
                        pillars[i].gameObject.SetActive(false);
                    }
                }
            }
        }

        private void TryStartEruption()
        {
            for (int i = 0; i < pillars.Length; i++)
            {
                if (pillars[i] == null || pillarActive[i] || pillarTelegraphing[i]) continue;
                Vector2 spot = laneSpots[spotCursor % laneSpots.Length];
                spotCursor++;
                pillars[i].position = new Vector3(spot.x, 0.45f, spot.y);
                pillars[i].gameObject.SetActive(true);
                pillarTelegraphing[i] = true;
                pillarActive[i] = false;
                pillarHeights[i] = 0.55f;
                pillarTimers[i] = 0.95f;
                return;
            }
        }

        /// <summary>
        /// Checks if the ball hits any erupted Magma Pillar.
        /// Returns 1 if ricocheted, 2 if shattered by Molten/Anvil strike, 0 if no hit.
        /// </summary>
        public int CheckBallCollision(Vector3 ballPos, bool canShatter, out Vector3 pillarPos)
        {
            pillarPos = Vector3.zero;
            if (!hazardsEnabled || pillars == null) return 0;

            for (int i = 0; i < pillars.Length; i++)
            {
                if (!pillarActive[i] || pillars[i] == null) continue;
                Vector3 p = pillars[i].position;
                if (Mathf.Abs(ballPos.x - p.x) <= 0.42f &&
                    Mathf.Abs(ballPos.z - p.z) <= 0.28f &&
                    ballPos.y <= 1.82f)
                {
                    pillarPos = new Vector3(p.x, ballPos.y, p.z);
                    if (canShatter)
                    {
                        pillarActive[i] = false;
                        pillars[i].gameObject.SetActive(false);
                        if (VfxManager.Instance != null)
                            VfxManager.Instance.EmitBurst(pillarPos, Palette.MagmaGlow, 24, 1.55f, 1.25f);
                        if (AudioManager.Instance != null) AudioManager.Instance.PlayDamage(false);
                        if (FeelManager.Instance != null) FeelManager.Instance.TriggerShake(0.26f);
                        return 2;
                    }

                    if (VfxManager.Instance != null)
                        VfxManager.Instance.EmitBurst(pillarPos, Palette.MagmaGlow, 14, 1.2f, 1.0f);
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayNetClang();
                    return 1;
                }
            }
            return 0;
        }
    }
}
