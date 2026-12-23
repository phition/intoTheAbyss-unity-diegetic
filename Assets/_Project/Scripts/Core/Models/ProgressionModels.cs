#nullable enable
using System.Collections.Generic;

namespace LimboTales.Core.Models
{
    public enum SkillBookLearnStatus
    {
        Success = 0,
        NeedsSlotReplacement = 1,
        AlreadyLearned = 2,
        NotOwned = 3,
        InvalidHeroOrBook = 4
    }

    public sealed class SkillBookDef
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Rank { get; set; } = "basic";
        public string Rarity { get; set; } = "common";
        public int CostGold { get; set; } = 150;
        public string Description { get; set; } = string.Empty;
        public List<string> Affinity { get; set; } = new List<string>();
        public SkillDef Skill { get; set; } = new SkillDef();
    }

    public sealed class AncestralBlessingDef
    {
        public string Id { get; set; } = string.Empty;
        public string ClassId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public double AtkBonus { get; set; } = 1.0;
        public double DefBonus { get; set; } = 1.0;
        public double SpdBonus { get; set; } = 1.0;
        public double AllStatsBonus { get; set; } = 1.0;
        public double DamageReductionPct { get; set; }
        public double CritRateBonus { get; set; }
        public double CritDmgBonus { get; set; }
        public double HpRegenPct { get; set; }
        public int MpRegenPerTurn { get; set; }
        public double StartBattleShieldPct { get; set; }
        public int StartBattleShieldTurns { get; set; }
        public double LuckBonus { get; set; }
    }

    public sealed class FallenHeroMemorial
    {
        public string MemorialId { get; set; } = string.Empty;
        public string HeroName { get; set; } = string.Empty;
        public string ClassId { get; set; } = string.Empty;
        public string Grade { get; set; } = "rookie";
        public int Level { get; set; } = 1;
        public int FloorFallen { get; set; } = 1;
        public string BlessingId { get; set; } = string.Empty;
        public int OfferingEtherCost { get; set; } = 30;
        public double GradeMult { get; set; } = 1.0;
        public bool IsBlessed { get; set; }
        public bool IsLocked { get; set; }
        public string MementoItemName { get; set; } = string.Empty;
        public long LastOfferingUnix { get; set; }
    }

    public sealed class GrimoireRecipeDef
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Rarity { get; set; } = "common";
        public int ReqAlchemyLv { get; set; } = 1;
        public string SourceClass { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public Dictionary<string, int> Cost { get; } = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        public SkillDef Skill { get; set; } = new SkillDef();
    }

    public sealed class AncestralBlessingSummary
    {
        public int ActiveCount { get; set; }
        public List<string> ActiveNames { get; } = new List<string>();
        public double AtkMult { get; set; } = 1.0;
        public double DefMult { get; set; } = 1.0;
        public double SpdMult { get; set; } = 1.0;
        public double HpMult { get; set; } = 1.0;
        public double DamageReductionPct { get; set; }
        public double CritRateBonus { get; set; }
        public double LuckBonus { get; set; }
        public int MpRegenPerTurn { get; set; }
        public double StartShieldPct { get; set; }
        public int StartShieldTurns { get; set; }
    }
}
