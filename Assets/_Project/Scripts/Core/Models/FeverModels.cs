#nullable enable
using System.Collections.Generic;

namespace LimboTales.Core.Models
{
    public sealed class FeverBadgeMeta
    {
        public FeverBadgeType Type { get; set; }
        public string Label { get; set; } = string.Empty;
        public string ShortLabel { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string Color { get; set; } = "#ffd54f";
        public string Description { get; set; } = string.Empty;
        public int Weight { get; set; } = 10;
    }

    public sealed class FeverSynergyDef
    {
        public string Id { get; set; } = string.Empty;
        public int Priority { get; set; }
        public string RuleKey { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string SubTitle { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string Color { get; set; } = "#ffd54f";
        public string Summary { get; set; } = string.Empty;
        public FeverAffinity Affinity { get; set; } = FeverAffinity.Neutral;
        public int HandRank { get; set; }

        public double PowerMult { get; set; } = 1.0;
        public double CritRateBonus { get; set; }
        public double CritDamageBonus { get; set; }
        public double ArmorPenetration { get; set; }
        public bool IsForceAoe { get; set; }
        public double LifestealPct { get; set; }
        public double PartyShieldPct { get; set; }
        public bool ReviveFallen { get; set; }
        public double ReviveHpPct { get; set; }
        public bool ReviveSingle { get; set; }
        public bool PartyFullHeal { get; set; }
        public double PartyHealPct { get; set; }
        public bool CleanseDebuffs { get; set; }
        public int ImmunityTurns { get; set; }
        public int RiposteTurns { get; set; }
        public int StunTurns { get; set; }
        public bool RechargePartyMp { get; set; }
        public double RechargePartyMpPct { get; set; }
        public double HitRateBonus { get; set; }
    }

    public sealed class TacticalBurstScalingDef
    {
        public double AssistPowerPerBadge { get; set; } = 0.15;
        public double ExtraPowerPerBadge { get; set; } = 0.12;
        public double CritRatePerBadge { get; set; } = 0.12;
        public double BreakPenPerBadge { get; set; } = 0.15;
        public double CounterPenPerBadge { get; set; } = 0.10;
        public double GuardShieldPerBadge { get; set; } = 0.12;
        public double BaseLifestealPct { get; set; } = 0.20;
        public double HealLifestealPerBadge { get; set; } = 0.10;
        public int EvadeRiposteMinCount { get; set; } = 2;
        public double BaseCritDamageBonus { get; set; } = 0.40;
    }

    public sealed class FeverConfigDef
    {
        public int MaxSlots { get; set; } = 5;
        public List<FeverBadgeMeta> Badges { get; set; } = new List<FeverBadgeMeta>();
        public List<FeverSynergyDef> Synergies { get; set; } = new List<FeverSynergyDef>();
        public TacticalBurstScalingDef TacticalBurstScaling { get; set; } = new TacticalBurstScalingDef();
    }

    public sealed class FeverSynergyResult
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string SubTitle { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string Color { get; set; } = "#ffd54f";
        public string Summary { get; set; } = string.Empty;
        public FeverAffinity Affinity { get; set; }
        public int HandRank { get; set; }
        public int TotalScore { get; set; }

        public double PowerMult { get; set; } = 1.0;
        public double CritRateBonus { get; set; }
        public double CritDamageBonus { get; set; }
        public double ArmorPenetration { get; set; }
        public bool IsForceAoe { get; set; }
        public double LifestealPct { get; set; }
        public double PartyShieldPct { get; set; }
        public bool ReviveFallen { get; set; }
        public double ReviveHpPct { get; set; }
        public bool ReviveSingle { get; set; }
        public bool PartyFullHeal { get; set; }
        public double PartyHealPct { get; set; }
        public bool CleanseDebuffs { get; set; }
        public int ImmunityTurns { get; set; }
        public int RiposteTurns { get; set; }
        public int StunTurns { get; set; }
        public bool RechargePartyMp { get; set; }
        public double RechargePartyMpPct { get; set; }
        public double HitRateBonus { get; set; }
    }

    public sealed class FeverStateSnapshot
    {
        public int MaxSlots { get; set; }
        public List<FeverBadgeType> Badges { get; set; } = new List<FeverBadgeType>();
        public bool IsReady => Badges.Count >= MaxSlots;
        public FeverSynergyResult? PreviewSynergy { get; set; }
    }
}
