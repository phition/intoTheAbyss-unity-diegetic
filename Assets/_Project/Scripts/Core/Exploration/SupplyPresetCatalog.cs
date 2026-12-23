#nullable enable
using LimboTales.Core.Citadel;

namespace LimboTales.Core.Exploration
{
    public enum SupplyPresetType
    {
        Light = 0,
        Balanced = 1,
        Heavy = 2
    }

    public sealed class SupplyPresetDef
    {
        public SupplyPresetType Type { get; set; }
        public int CostGold { get; set; }
        public int BonusFood { get; set; }
        public int BonusTorches { get; set; }
        public int BonusPotions { get; set; }
        public int BonusCampKits { get; set; }
    }

    public static class SupplyPresetCatalog
    {
        private static readonly SupplyPresetDef[] Presets =
        {
            new SupplyPresetDef { Type = SupplyPresetType.Light, CostGold = 0, BonusFood = 0, BonusTorches = 0, BonusPotions = 0, BonusCampKits = 0 },
            new SupplyPresetDef { Type = SupplyPresetType.Balanced, CostGold = 120, BonusFood = 4, BonusTorches = 3, BonusPotions = 2, BonusCampKits = 1 },
            new SupplyPresetDef { Type = SupplyPresetType.Heavy, CostGold = 280, BonusFood = 8, BonusTorches = 6, BonusPotions = 4, BonusCampKits = 2 }
        };

        public static SupplyPresetDef Get(SupplyPresetType type)
        {
            int idx = (int)type;
            if (idx < 0 || idx >= Presets.Length) return Presets[0];
            return Presets[idx];
        }

        public static SupplyPresetType Next(SupplyPresetType type) => type switch
        {
            SupplyPresetType.Light => SupplyPresetType.Balanced,
            SupplyPresetType.Balanced => SupplyPresetType.Heavy,
            _ => SupplyPresetType.Light
        };

        public static RunResources CreateResourcesForPreset(
            SupplyPresetType preset,
            EconomySimulator? econ,
            out bool paidPresetCost)
        {
            var res = new RunResources();
            var def = Get(preset);
            paidPresetCost = def.CostGold == 0;

            if (def.CostGold > 0)
            {
                if (econ != null && econ.Resources.Gold >= def.CostGold)
                {
                    econ.Resources.Gold -= def.CostGold;
                    paidPresetCost = true;
                }
                else
                {
                    // Fallback gracefully to Light when insufficient Gold
                    return res;
                }
            }

            res.Food += def.BonusFood;
            res.Torches += def.BonusTorches;
            res.Potions += def.BonusPotions;
            res.CampKits += def.BonusCampKits;
            return res;
        }
    }
}
