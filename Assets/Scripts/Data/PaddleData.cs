using UnityEngine;

namespace RallyMonarch
{
    public enum PaddleKind
    {
        Plain,
        Pendulum,
        Prism,
        Anvil,
        Eclipse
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

        [Header("Visuals")]
        public GameObject modelPrefab;
        public string accentHex = "#C96846";

        public Color GetAccentColor() => Palette.FromHex(accentHex);
    }
}
