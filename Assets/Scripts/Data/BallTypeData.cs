using UnityEngine;

namespace RallyMonarch
{
    public enum BallKind
    {
        Standard = 0,
        Timekeeper = 5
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
        public float baseMinSpeed = 8.5f;
        public float baseMaxSpeed = 26.0f;
        public float minBounceVerticalVelocity = 4.25f;
        public float maxBounceVerticalVelocity = 5.75f;

        [Header("Damage Modifiers")]
        public float rallyDamagePerHit = 2.0f;
        public float maxRallyDamageBonus = 12f;
        public float perfectDamageMultiplier = 1.40f;

        [Header("Chronos Orb Timeline Snap")]
        public bool isTimelineSnapBall = false;
        [Range(8, 10)] public int timelineGhostCount = 10;
        public float snapCooldownMin = 4.0f;
        public float snapCooldownMax = 5.0f;
        public GameObject customModelPrefab;

        [Header("Palette")]
        public string colorHex = "#F5EFE0";
        public float emissiveIntensity = 0.25f;

        public Color GetColor() => Palette.FromHex(colorHex);
    }
}
