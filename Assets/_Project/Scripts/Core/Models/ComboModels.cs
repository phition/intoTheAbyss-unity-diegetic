using System.Collections.Generic;

namespace LimboTales.Core.Models
{
    public sealed class ComboEffectSpec
    {
        public string EffectType { get; set; } = string.Empty;
        public double PrimaryBonusDamageRatio { get; set; }
        public double SplashDamageRatio { get; set; }
        public bool ConsumesTriggerStatus { get; set; }
        public double TargetMaxHpRatio { get; set; }
        public int BossDamageCap { get; set; }
        public double BleedDetonationMult { get; set; }
        public StatusEffectType? BonusStatusType { get; set; }
        public int BonusStatusTurns { get; set; }
        public double BonusStatusMagnitude { get; set; }
        public StatusEffectType? SpreadStatusType { get; set; }
        public int SpreadStatusTurns { get; set; }
        public double SpreadDefaultMagnitude { get; set; }
        public int BreakGaugeReduction { get; set; }
    }

    public sealed class ComboRuleDef
    {
        public string Id { get; set; } = string.Empty;
        public int Index { get; set; }
        public string ComboName { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string TriggerStatus { get; set; } = string.Empty;
        public List<StatusEffectType> TriggerStatusTypes { get; set; } = new List<StatusEffectType>();
        public List<string> RequiredTagIds { get; set; } = new List<string>();
        public string Summary { get; set; } = string.Empty;
        public string FullDesc { get; set; } = string.Empty;
        public string BannerColor { get; set; } = "#ffd54f";
        public bool IsPrototypeCore { get; set; }
        public ComboEffectSpec EffectSpec { get; set; } = new ComboEffectSpec();
    }

    public sealed class SkillTagMeta
    {
        public string Id { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string TextColor { get; set; } = "#8b9bb4";
        public string BgColor { get; set; } = "#8b9bb41a";
        public string BorderColor { get; set; } = "#8b9bb444";
    }

    public sealed class ComboPreviewMatch
    {
        public ComboRuleDef Combo { get; set; } = new ComboRuleDef();
        public CombatUnitState TargetUnit { get; set; } = new CombatUnitState();
        public int TargetIndex { get; set; }
        public bool IsFrontTarget { get; set; }
        public bool IsAoe { get; set; }
    }

    public sealed class ComboExecutionResult
    {
        public bool Triggered { get; set; }
        public string ComboId { get; set; } = string.Empty;
        public string ComboName { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string BannerColor { get; set; } = "#ffd54f";
        public int ExtraDamage { get; set; }
        public int SplashDamagePerOther { get; set; }
        public int BreakGaugeReduced { get; set; }
        public bool StatusConsumed { get; set; }
        public string Summary { get; set; } = string.Empty;
    }
}
