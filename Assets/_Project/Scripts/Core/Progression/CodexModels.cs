#nullable enable
using System.Collections.Generic;

namespace LimboTales.Core.Progression
{
    public sealed class CodexRequirementDef
    {
        public string Type { get; set; } = "resource"; // resource | supply | equipment | milestone
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Amount { get; set; } = 1;
    }

    public sealed class CodexBonusDef
    {
        public string Label { get; set; } = string.Empty;
        public int Atk { get; set; }
        public int Def { get; set; }
        public int Hp { get; set; }
        public int Mp { get; set; }
        public int Spd { get; set; }
        public double Luck { get; set; }
        public double CritRate { get; set; }
        public double DmgReduction { get; set; }
        public double AllDmgPct { get; set; }
        public double UpkeepDiscountPct { get; set; }
        public double ProductionBonusPct { get; set; }
        public double GoldBonusPct { get; set; }
    }

    public sealed class CodexCollectionDef
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Icon { get; set; } = "📖";
        public string Category { get; set; } = "resource";
        public string Description { get; set; } = string.Empty;
        public List<CodexRequirementDef> Requirements { get; } = new List<CodexRequirementDef>();
        public CodexBonusDef Bonus { get; set; } = new CodexBonusDef();
    }

    public sealed class CodexBonusSummary
    {
        public int CompletedCount { get; set; }
        public int Atk { get; set; }
        public int Def { get; set; }
        public int Hp { get; set; }
        public int Mp { get; set; }
        public int Spd { get; set; }
        public double Luck { get; set; }
        public double CritRate { get; set; }
        public double DmgReduction { get; set; }
        public double AllDmgPct { get; set; }
        public double UpkeepDiscountPct { get; set; }
        public double ProductionBonusPct { get; set; }
        public double GoldBonusPct { get; set; }
    }
}
