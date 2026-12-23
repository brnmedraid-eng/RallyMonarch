using UnityEngine;

namespace RallyMonarch
{
    [CreateAssetMenu(fileName = "BossData", menuName = "RallyMonarch/Boss Data")]
    public class BossData : ScriptableObject
    {
        public int bossIndex = 0;
        public string bossName = "THE ARBITER";
        public string bossTitle = "Steward of the Rising Net";
        public string tableTwistLabel = "RISING NET — Hits rebound faster!";
        public float maxHp = 100f;

        [Header("AI Tuning")]
        public float moveSpeed = 3.9f;
        public float reactionLag = 0.14f;
        public float trackingError = 0.16f;
        public float returnSpeedBase = 7.8f;
        public float returnDamage = 18f;
        [Range(0f, 1f)] public float chargeShotChance = 0.25f;

        [Header("Table Twists")]
        public bool risingNetEnabled = true;
        public float netMinHeight = 0.0f;
        public float netMaxHeight = 0.42f;
        public float netCycleSpeed = 1.05f;
        public float netReboundSpeedMultiplier = 1.38f;
        public bool portalSideRailsEnabled = false;
        [Range(0f, 1f)] public float decoySplitChance = 0f;
        public bool magmaHazardsEnabled = false;
        public float magmaSpawnInterval = 4.2f;
        public bool gravityVortexEnabled = false;
        public float gravityVortexStrength = 6.2f;
        public bool arenaTiltEnabled = false;
        public float arenaTiltAmplitude = 3.2f;

        [Header("Ball Pool & Loot")]
        public BallTypeData[] ballPool;
        public PaddleData bossPaddle;
        public PaddleData rewardPaddle;

        [Header("Visuals")]
        public GameObject bossModelPrefab;
        public string accentHex = "#E5A93B";

        public Color GetAccentColor() => Palette.FromHex(accentHex);
    }
}
