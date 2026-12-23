#nullable enable
using System.Collections.Generic;
using LimboTales.Core.Models;

namespace LimboTales.Core.Squad
{
    public enum EquipmentSlotType
    {
        Weapon = 0,
        Armor = 1,
        Accessory = 2
    }

    public enum EquipmentRarity
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2,
        Epic = 3,
        Legendary = 4
    }

    public enum WeaponType
    {
        None = 0,
        Sword = 1,
        Spear = 2,
        Bow = 3,
        Gun = 4,
        Dagger = 5,
        Staff = 6
    }

    public sealed class EquipmentItemDef
    {
        public string Id { get; set; } = string.Empty;
        public string TemplateId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string BaseName { get; set; } = string.Empty;
        public double PurifyStatMultiplier { get; set; } = 1.0;
        public EquipmentSlotType Slot { get; set; }
        public WeaponType WeaponType { get; set; } = WeaponType.None;
        public int Tier { get; set; } = 1;
        public EquipmentRarity Rarity { get; set; }
        public int EnhanceLevel { get; set; }
        public int AwakeningLevel { get; set; }
        public string PrefixEnchantId { get; set; } = string.Empty;
        public string SuffixEnchantId { get; set; } = string.Empty;
        public bool IsCorrupted { get; set; }
        public bool IsCursed { get; set; }
        public string SetId { get; set; } = string.Empty;
        public bool IsMemento { get; set; }
        public string MementoHeroId { get; set; } = string.Empty;
        public bool HasBaseStatsSnapshot { get; set; }
        public int BaseHp { get; set; }
        public int BaseMp { get; set; }
        public int BaseAtk { get; set; }
        public int BaseDef { get; set; }
        public int BaseSpd { get; set; }
        public double BaseLuck { get; set; }
        public double BaseDefPenetration { get; set; }
        public int BonusHp { get; set; }
        public int BonusMp { get; set; }
        public int BonusAtk { get; set; }
        public int BonusDef { get; set; }
        public int BonusSpd { get; set; }
        public double BonusLuck { get; set; }
        public double BonusDefPenetration { get; set; }
        public CharacterClassRole? PreferredRole { get; set; }
    }

    public sealed class RosterHeroState
    {
        public string HeroId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ClassId { get; set; } = string.Empty;
        public string Grade { get; set; } = "rookie";
        public string Gender { get; set; } = "male";
        public string TraitName { get; set; } = string.Empty;
        public string PortraitKey { get; set; } = string.Empty;
        public int Level { get; set; } = 1;
        public int Exp { get; set; }
        public int CurrentHp { get; set; } = -1; // -1 means full MaxHp
        public int CurrentMp { get; set; } = -1; // -1 means full MaxMp
        public bool HasTrauma { get; set; }
        public bool IsPermanentlyDead { get; set; }
        public string PromotionBonusStat { get; set; } = string.Empty; // atk|def|hp|spd|luck
        public int AwakeningCount { get; set; }
        public PositionSlot Position { get; set; } = PositionSlot.Front;
        public int PartySlotIndex { get; set; } = -1; // 0=Front, 1=Mid, 2=Back, -1=Bench
        public string EquippedWeaponId { get; set; } = string.Empty;
        public string EquippedArmorId { get; set; } = string.Empty;
        public string EquippedAccessoryId { get; set; } = string.Empty;
        public List<string> LearnedSkillBookIds { get; } = new List<string>();
        public List<string> StudyingSkillIds { get; } = new List<string>();
        public Dictionary<string, int> SkillMastery { get; } = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> SkillLevels { get; } = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);

        public static double GetGradeStatMult(string? grade) => (grade ?? "rookie").ToLowerInvariant() switch
        {
            "veteran" => 1.25,
            "hero" => 1.50,
            "epic" => 1.75,
            "elite" => 1.95,
            "legend" => 2.20,
            _ => 1.00
        };
    }

    public sealed class ComputedHeroStats
    {
        public int Hp { get; set; }
        public int Mp { get; set; }
        public int Atk { get; set; }
        public int Def { get; set; }
        public int Spd { get; set; }
        public double Luck { get; set; }
        public int EquipBonusHp { get; set; }
        public int EquipBonusMp { get; set; }
        public int EquipBonusAtk { get; set; }
        public int EquipBonusDef { get; set; }
    }

    public sealed class PartySynergyPreview
    {
        public string Id { get; set; } = string.Empty;
        public string Category { get; set; } = "role";
        public string Name { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public int Priority { get; set; }
        public double AtkBonusPct { get; set; }
        public double DefBonusPct { get; set; }
        public double HpBonusPct { get; set; }
        public double SpdBonusPct { get; set; }
        public double LuckBonus { get; set; }
        public double CritDmgBonus { get; set; }
        public double DefPenetrationBonus { get; set; }
        public double DrainBonus { get; set; }
        public double DamageReductionPct { get; set; }
        public double StartShieldPct { get; set; }
        public int StartShieldTurns { get; set; }
        public double FrontlineGuardPct { get; set; }
        public double MidRowEvasionBonus { get; set; }
    }

    public sealed class SalvageReport
    {
        public int SalvagedCount { get; set; }
        public int GoldEarned { get; set; }
    }
}
