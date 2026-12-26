using UnityEngine;

namespace RallyMonarch
{
    public enum PaddleKind
    {
        Plain = 0,
        Timekeeper = 5
    }

    [CreateAssetMenu(fileName = "PaddleData", menuName = "RallyMonarch/Paddle Data")]
    public class PaddleData : ScriptableObject
    {
        public PaddleKind kind = PaddleKind.Plain;
        public string displayName = "Ashwood Plain";
        public bool hasAbility = false;
        public string abilityName = "No Ability";
        public string abilityDescription = "Pure timing & placement. Beat the first Monarch on skill alone.";
        public int chargeHitsRequired = 3;

        [Header("Combat Tuning")]
        public float damageBonus = 0f;
        public float hitRadiusBonus = 0f;
        public float returnSpeedBonus = 0f;

        [Header("Ability Tuning")]
        public float abilityDuration = 1.65f;
        public float abilityTimeScale = 0.34f;
        public float abilityBonusSpeed = 2.2f;
        public float perfectChargeGain = 1.5f;
        public float normalChargeGain = 1.0f;

        [Header("Boss Moveset Kit")]
        public bool usesThreeMoveKit = false;
        public string slot1Name = "Time Stop";
        public float slot1Cooldown = 8.0f;
        public string slot2Name = "Time Rewind";
        public float slot2Cooldown = 7.0f;
        public string slot3Name = "";
        public float slot3Cooldown = 6.5f;
        public float perfectHitCooldownRefund = 1.25f;

        [Header("Visuals")]
        public GameObject modelPrefab;
        public string accentHex = "#C96846";

        public Color GetAccentColor() => Palette.FromHex(accentHex);
    }
}
