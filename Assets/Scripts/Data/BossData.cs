using UnityEngine;

namespace RallyMonarch
{
    [CreateAssetMenu(fileName = "BossData", menuName = "RallyMonarch/Boss Data")]
    public class BossData : ScriptableObject
    {
        public int bossIndex = 0;
        public string bossName = "THE TIMEKEEPER";
        public string bossTitle = "Sovereign of the Fractured Hour";
        public string tableTwistLabel = "4 TIME ZONES (+0.75x / -0.25x) · STOP & REWIND";
        public float maxHp = 450f;

        [Header("AI Tuning")]
        public float moveSpeed = 8.35f;
        public float reactionLag = 0.05f;
        public float trackingError = 0.08f;
        public float maxTrackX = 2.45f;
        public float returnSpeedBase = 11.6f;
        public float returnDamage = 18f;
        public float bossPaddleHitRadius = 0.56f;
        public float bossPerfectGuardSlowMultiplier = 0.78f;
        public float bossPerfectTrackingPenalty = 0.14f;

        [Header("Timekeeper Boss Tuning")]
        public bool isTimekeeperBoss = false;
        public float phaseTwoMoveSpeedBonus = 0.65f;
        public float bossTimeStopScale = 0.36f;
        public float timekeeperMoveCooldownP1 = 2.6f;
        public float timekeeperMoveCooldownP1Min = 2.2f;
        public float timekeeperMoveCooldownP1Max = 4.6f;
        public float timekeeperMoveCooldownP2 = 1.73f;

        [Header("Speed & Rally Rules")]
        public bool enableRallySpeedRamp = false;
        public float rallySpeedStep = 0f;
        public float rallySpeedMaxBonus = 0f;

        [Header("Signature Ball & Loot")]
        public BallTypeData signatureBall;
        public PaddleData bossPaddle;
        public PaddleData rewardPaddle;

        [Header("Visuals")]
        public GameObject bossModelPrefab;
        public string accentHex = "#E5A93B";

        public Color GetAccentColor() => Palette.FromHex(accentHex);

        public BallTypeData GetSignatureBall(BallTypeData fallback = null)
        {
            return signatureBall != null ? signatureBall : fallback;
        }
    }
}
