using UnityEngine;

namespace RallyMonarch
{
    public enum BallKind
    {
        Standard,
        Curvy,
        Heavy,
        Boomerang,
        Frost
    }

    [CreateAssetMenu(fileName = "BallType", menuName = "RallyMonarch/Ball Type Data")]
    public class BallTypeData : ScriptableObject
    {
        public BallKind kind = BallKind.Standard;
        public string displayName = "Ivory Standard";
        public string traitSummary = "Balanced pace & clean arc";

        [Header("Physics & Balance")]
        public float speedMultiplier = 1.0f;
        public float maxSpeedMultiplier = 1.0f;
        public float damageMultiplier = 1.0f;
        public float gravityScale = 1.0f;
        public float visualScale = 1.0f;

        [Header("Special Behavior")]
        public float curveStrength = 0f;
        public float curveFrequency = 3.2f;
        public bool triggersBoomerang = false;
        public float frostSlowFactor = 1.0f;
        public float frostDuration = 0f;

        [Header("Palette")]
        public string colorHex = "#F5EFE0";
        public float emissiveIntensity = 0.25f;

        public Color GetColor() => Palette.FromHex(colorHex);
    }
}
