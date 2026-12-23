#nullable enable
using System;
using System.Collections.Generic;

namespace LimboTales.Core.Squad
{
    public sealed class HeroTraitDef
    {
        public string Name { get; set; } = string.Empty;
        public double AtkMod { get; set; } = 1.0;
        public double DefMod { get; set; } = 1.0;
        public double HpMod { get; set; } = 1.0;
        public double MpMod { get; set; } = 1.0;
        public int SpdMod { get; set; }
        public int LuckMod { get; set; }
        public bool IsTavernAvailable { get; set; } = true;
    }

    /// <summary>
    /// SSOT catalog for all 8 hero traits including previously hidden negative stat modifiers.
    /// Mirrors Legacy System Bible Section 7.1.
    /// </summary>
    public static class HeroTraitCatalog
    {
        private static readonly HeroTraitDef[] Traits =
        {
            new HeroTraitDef { Name = "맹렬한 투사", AtkMod = 1.12, DefMod = 0.95, HpMod = 1.05, MpMod = 0.95, SpdMod = 0, LuckMod = 5 },
            new HeroTraitDef { Name = "강철의 수호자", AtkMod = 0.95, DefMod = 1.18, HpMod = 1.15, MpMod = 0.95, SpdMod = -1, LuckMod = -3 },
            new HeroTraitDef { Name = "신속한 그림자", AtkMod = 1.05, DefMod = 0.92, HpMod = 0.95, MpMod = 1.05, SpdMod = 2, LuckMod = 8 },
            new HeroTraitDef { Name = "비전 탐구자", AtkMod = 1.08, DefMod = 0.95, HpMod = 0.95, MpMod = 1.20, SpdMod = 0, LuckMod = 4 },
            new HeroTraitDef { Name = "생존의 달인", AtkMod = 1.00, DefMod = 1.08, HpMod = 1.12, MpMod = 1.00, SpdMod = 1, LuckMod = 3 },
            new HeroTraitDef { Name = "균형잡힌 정예", AtkMod = 1.05, DefMod = 1.05, HpMod = 1.05, MpMod = 1.05, SpdMod = 1, LuckMod = 4 },
            new HeroTraitDef { Name = "광전사의 혈통", AtkMod = 1.16, DefMod = 0.90, HpMod = 1.08, MpMod = 0.90, SpdMod = 1, LuckMod = 6 },
            new HeroTraitDef { Name = "신성한 서약", AtkMod = 0.98, DefMod = 1.10, HpMod = 1.10, MpMod = 1.15, SpdMod = 0, LuckMod = 2, IsTavernAvailable = false }
        };

        public static IReadOnlyList<HeroTraitDef> All => Traits;

        public static HeroTraitDef GetByName(string? name)
        {
            if (!string.IsNullOrEmpty(name))
            {
                for (int i = 0; i < Traits.Length; i++)
                {
                    if (string.Equals(Traits[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        return Traits[i];
                    }
                }
            }
            return Traits[5]; // 균형잡힌 정예 fallback
        }
    }
}
