using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Single source of truth for RallyMonarch's surreal architectural art bible
    /// (Blue Prince blueprint grandeur + colored Obra Dinn graphic ink clarity).
    /// Every material, light, particle, and UI element reads from this palette.
    /// </summary>
    public static class Palette
    {
        // Architecture & Court
        public static readonly Color FloorSlate       = FromHex("#1B2D48"); // Deep blueprint Prussian blue
        public static readonly Color FloorTileAlt     = FromHex("#213757"); // Secondary stone parquet slate
        public static readonly Color TableCobalt      = FromHex("#234B7A"); // Blueprint drafting cobalt
        public static readonly Color TableUnder       = FromHex("#16253C"); // Recessed apron navy
        public static readonly Color ParchmentIvory   = FromHex("#EAE2CE"); // Aged parchment lines & trim
        public static readonly Color LimestonePlaster = FromHex("#D8CBB3"); // Manor plaster walls
        public static readonly Color StoneTaupe       = FromHex("#8F8A7E"); // Fluted columns & plinths
        public static readonly Color WindowGlow       = FromHex("#FFF0D2"); // Sunlit mullioned glass

        // Player & Starter Paddle
        public static readonly Color PlayerTerracotta = FromHex("#C96846"); // Lacquered terracotta rubber
        public static readonly Color PlayerAsh        = FromHex("#E6D3B3"); // Pale ash handle wood

        // Bosses & Reward Paddles
        public static readonly Color BossVelvet       = FromHex("#2B1F3A"); // Plum-velvet obsidian cloak
        public static readonly Color BossBrass        = FromHex("#E5A93B"); // Burnished architectural brass
        public static readonly Color PrismCyan        = FromHex("#36B5B0"); // Verdigris mirror cyan
        public static readonly Color MagmaGlow        = FromHex("#FF5E2B"); // Foundry molten ember
        public static readonly Color VoidGlow         = FromHex("#8A5CF6"); // Celestial eclipse violet

        // Shadow, Ink & Lighting
        public static readonly Color InkMidnight      = FromHex("#0F1624"); // Outline & shadow ink (never pure black)
        public static readonly Color ShadowTint       = FromHex("#273A5C"); // Cool Prussian toon shadow band
        public static readonly Color WarmSun          = FromHex("#FFE7C2"); // Afternoon manor skylight key
        public static readonly Color AmbientSky       = FromHex("#5376A3"); // Cool sky ambient
        public static readonly Color AmbientEquator   = FromHex("#998E7D"); // Warm stone bounce
        public static readonly Color AmbientGround    = FromHex("#182438"); // Deep blueprint floor bounce
        public static readonly Color SkyZenith        = FromHex("#121E33"); // Deep estate night-blue zenith
        public static readonly Color SkyHorizon       = FromHex("#3A5B82"); // Blueprint horizon
        public static readonly Color SkyWarmGlow      = FromHex("#DFC08E"); // Sunlit horizon glow
        public static readonly Color FogTint          = FromHex("#1D2E49"); // Atmospheric hall depth fog

        // Gameplay Signals & Ball Types
        public static readonly Color GiltAccent       = FromHex("#F2B830"); // Rally heat / perfect hit / gold
        public static readonly Color VermilionDanger  = FromHex("#D94436"); // Damage / heavy iron ball / danger
        public static readonly Color VerdigrisCurvy   = FromHex("#36B5B0"); // Curvy chaos ball
        public static readonly Color FrostIce         = FromHex("#7AD1E6"); // Frost ball
        public static readonly Color BoomerangAmber   = FromHex("#E88538"); // Boomerang return ball
        public static readonly Color StandardBall     = FromHex("#F5EFE0"); // Crisp ivory tournament ball

        // UI & HUD Panels
        public static readonly Color UiPanelDark      = FromHex("#141E30"); // HUD backing card
        public static readonly Color UiPanelMid       = FromHex("#1E2E47"); // Secondary button/bar backing
        public static readonly Color UiBorderBrass    = FromHex("#D49F3F"); // Architectural frame hairline
        public static readonly Color UiTextLight      = FromHex("#F2EBDC"); // Crisp parchment copy
        public static readonly Color UiTextMuted      = FromHex("#A9B5C7"); // Subtle labels
        public static readonly Color UiScrim          = FromHex("#0F1624"); // Modal/title scrim (apply alpha)
        public static readonly Color PlayerHpFill     = FromHex("#3FB89A"); // Calm emerald-verdigris player HP
        public static readonly Color BossHpFill       = FromHex("#D94436"); // Vermilion boss HP
        public static readonly Color ChargeFill       = FromHex("#F2B830"); // Paddle ability charge gold

        public static Color FromHex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return new Color(0.92f, 0.89f, 0.81f, 1f);
        }

        public static Color WithAlpha(Color c, float alpha)
        {
            return new Color(c.r, c.g, c.b, alpha);
        }

        public static Color Emissive(Color c, float intensity)
        {
            return new Color(c.r * intensity, c.g * intensity, c.b * intensity, 1f);
        }
    }
}
