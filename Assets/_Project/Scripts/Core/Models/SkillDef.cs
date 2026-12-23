#nullable enable
using System;
using System.Collections.Generic;

namespace LimboTales.Core.Models
{
    public sealed class StatBlock
    {
        public int Hp { get; set; }
        public int Mp { get; set; }
        public int Atk { get; set; }
        public int Def { get; set; }
        public int Spd { get; set; }
        public double Luck { get; set; }
    }

    public sealed class SkillDef
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Icon { get; set; } = "⚔️";
        public int ManaCost { get; set; }
        public int Cooldown { get; set; }
        public TargetType TargetType { get; set; } = TargetType.SingleEnemy;
        public double Power { get; set; } = 1.0;
        public SkillEffectType EffectType { get; set; } = SkillEffectType.Damage;
        public bool IsSpecial { get; set; }
        public bool IsBasicAttack { get; set; }
        public int StatusDuration { get; set; }
        public PositionSpecialization PositionBonus { get; set; } = PositionSpecialization.None;
        public DisruptPositionType DisruptPosition { get; set; } = DisruptPositionType.None;
        public string ComboCategory { get; set; } = string.Empty;
        public MagicSchool MagicSchool { get; set; } = MagicSchool.None;
        public ElementalSubtype ElementalSubtype { get; set; } = ElementalSubtype.None;
        public double PiercePct { get; set; }
        public double DrainPct { get; set; }
        public bool IsCharge { get; set; }
        public int BreakGauge { get; set; }
        public List<string> Tags { get; set; } = new List<string>();
        public string Vfx { get; set; } = "slash";
        public string Sfx { get; set; } = "slash";

        public SkillDef Clone()
        {
            return new SkillDef
            {
                Id = Id,
                Name = Name,
                Description = Description,
                Icon = Icon,
                ManaCost = ManaCost,
                Cooldown = Cooldown,
                TargetType = TargetType,
                Power = Power,
                EffectType = EffectType,
                IsSpecial = IsSpecial,
                IsBasicAttack = IsBasicAttack,
                StatusDuration = StatusDuration,
                PositionBonus = PositionBonus,
                DisruptPosition = DisruptPosition,
                ComboCategory = ComboCategory,
                MagicSchool = MagicSchool,
                ElementalSubtype = ElementalSubtype,
                PiercePct = PiercePct,
                DrainPct = DrainPct,
                IsCharge = IsCharge,
                BreakGauge = BreakGauge,
                Tags = new List<string>(Tags),
                Vfx = Vfx,
                Sfx = Sfx
            };
        }

        public static SkillDef CreateBasicAttack()
        {
            return new SkillDef
            {
                Id = "basic",
                Name = "기본 공격",
                Description = "적 1체에게 기본 물리 공격을 가합니다.",
                Icon = "⚔️",
                ManaCost = 0,
                Cooldown = 0,
                TargetType = TargetType.SingleEnemy,
                Power = 1.0,
                EffectType = SkillEffectType.Damage,
                IsBasicAttack = true,
                PositionBonus = PositionSpecialization.None,
                Tags = new List<string> { "slash" },
                Vfx = "slash",
                Sfx = "slash"
            };
        }

        public bool IsEnemyTargeting =>
            IsBasicAttack ||
            TargetType == TargetType.SingleEnemy ||
            TargetType == TargetType.AllEnemies;

        public bool IsFriendlyTargeting =>
            !IsBasicAttack &&
            (TargetType == TargetType.AllAllies ||
             TargetType == TargetType.SingleAlly ||
             TargetType == TargetType.Self ||
             EffectType == SkillEffectType.Heal ||
             EffectType == SkillEffectType.Shield ||
             EffectType == SkillEffectType.Buff ||
             EffectType == SkillEffectType.BuffAtk ||
             EffectType == SkillEffectType.BuffDef ||
             EffectType == SkillEffectType.Regen);
    }

    public sealed class ClassDef
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Emoji { get; set; } = "⚔️";
        public int Tier { get; set; }
        public string ParentClassId { get; set; } = string.Empty;
        public List<string> Promotions { get; set; } = new List<string>();
        public CharacterClassRole Role { get; set; } = CharacterClassRole.Tank;
        public PositionSlot DefaultPosition { get; set; } = PositionSlot.Front;
        public int PrototypeOrder { get; set; } = -1;
        public bool IsPrototype { get; set; }
        public StatBlock BaseStats { get; set; } = new StatBlock();
        public List<SkillDef> Skills { get; set; } = new List<SkillDef>();
        public SkillDef? SpecialSkill { get; set; }
        public string PassiveDesc { get; set; } = string.Empty;
        public string PromptKey { get; set; } = string.Empty;
        public string ThemeColorHex { get; set; } = "#ffffff";
    }

    public sealed class MonsterDef
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public MonsterType Type { get; set; } = MonsterType.Normal;
        public MonsterFaction Faction { get; set; } = MonsterFaction.Beast;
        public int Level { get; set; } = 1;
        public int MaxHp { get; set; } = 100;
        public int Atk { get; set; } = 10;
        public int Def { get; set; }
        public int Spd { get; set; } = 10;
        public double Luck { get; set; } = 10;
        public double PiercePct { get; set; }
        public double DrainPct { get; set; }
        public double ShieldBreakMult { get; set; } = 1.0;
        public bool IsPrototypeBoss { get; set; }
        public bool IsPrototypeEscort { get; set; }
        public List<SkillDef> Skills { get; set; } = new List<SkillDef>();
        public string PromptKey { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public string ThemeColorHex { get; set; } = "#ffffff";
        public string Description { get; set; } = string.Empty;
    }

    public sealed class EncounterSlotDef
    {
        public int SlotIndex { get; set; }
        public PositionSlot Position { get; set; }
        public string MonsterId { get; set; } = string.Empty;
        public string RoleLabel { get; set; } = string.Empty;
    }

    public sealed class BossMechanicsDef
    {
        public string BossId { get; set; } = string.Empty;
        public double Phase2HpThreshold { get; set; } = 0.40;
        public double Phase2StatMultiplier { get; set; } = 1.30;
        public double Phase2LuckMultiplier { get; set; } = 1.20;
        public double ChargingBreakGaugeDefaultRatio { get; set; } = 0.25;
        public double ChargingDamageToGaugeRatio { get; set; } = 0.50;
        public double ChargingLuckBoostMultiplier { get; set; } = 1.30;
        public double GroggyDamageTakenMultiplier { get; set; } = 1.50;
        public SkillDef? PrototypeChargeSkill { get; set; }
    }

    public sealed class PrototypeEncounterDef
    {
        public string EncounterName { get; set; } = string.Empty;
        public List<EncounterSlotDef> Slots { get; set; } = new List<EncounterSlotDef>();
        public BossMechanicsDef BossMechanics { get; set; } = new BossMechanicsDef();
    }
}
