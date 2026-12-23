#nullable enable
using UnityEngine;

namespace LimboTales.Presentation.Common
{
    /// <summary>
    /// Semantic color-blind-safe design tokens, typography floor, and layout metrics
    /// for the 540x960 portrait diegetic UI system.
    /// </summary>
    public static class DiegeticDesignTokens
    {
        // Primary dark gothic stone & brass accents
        public static readonly Color ObsidianFrame = new Color32(10, 13, 20, 240);      // #0A0D14
        public static readonly Color SlateCard = new Color32(20, 24, 36, 236);          // #141824
        public static readonly Color BrassGold = new Color32(200, 170, 110, 255);       // #C8AA6E
        public static readonly Color BrassHighlight = new Color32(255, 213, 79, 255);   // #FFD54F

        // Semantic high-contrast accents (color-blind safe)
        public static readonly Color EmeraldSuccess = new Color32(56, 239, 125, 255);   // #38EF7D
        public static readonly Color AmberWarn = new Color32(245, 166, 35, 255);        // #F5A623
        public static readonly Color CrimsonDanger = new Color32(224, 82, 99, 255);     // #E05263
        public static readonly Color AetherCyan = new Color32(56, 217, 245, 255);       // #38D9F5
        public static readonly Color RelicGold = new Color32(255, 198, 66, 255);        // #FFC642
        public static readonly Color AbyssCorrupt = new Color32(142, 68, 224, 255);     // #8E44E0

        // Bonfire & Dungeon Light2D color temperatures
        public static readonly Color BonfireColdAmbient = new Color32(75, 91, 115, 255);  // #4B5B73
        public static readonly Color BonfireWarmAmbient = new Color32(255, 170, 85, 255); // #FFAA55
        public static readonly Color TorchOrange = new Color32(255, 152, 56, 255);
        public static readonly Color TorchEtherCyan = new Color32(56, 228, 245, 255);

        // Typography & touch floors (reference 540x960)
        public const float MinBodyFontSize = 15f;
        public const float MinBadgeFontSize = 13f;
        public const float MinTouchTargetPx = 48f;
        public const float LongPressThresholdSec = 0.455f;

        public static string FormatCompactNumber(long value)
        {
            if (value >= 1_000_000) return $"{value / 1_000_000.0:0.#}M";
            if (value >= 10_000) return $"{value / 1_000.0:0.#}K";
            return value.ToString("N0");
        }
    }
}
