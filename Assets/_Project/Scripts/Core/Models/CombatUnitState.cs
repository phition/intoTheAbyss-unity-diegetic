#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace LimboTales.Core.Models
{
    public sealed class ChargingState
    {
        public string SkillName { get; set; } = string.Empty;
        public int RemainingBreakDmg { get; set; }
        public int MaxBreakDmg { get; set; }
        public SkillDef Skill { get; set; } = new SkillDef();
        public double OriginalLuck { get; set; }
    }

    public sealed class EffectiveCombatStats
    {
        public int Atk { get; set; }
        public int Def { get; set; }
        public int Spd { get; set; }
        public double Luck { get; set; }
        public double CritDmg { get; set; } = 1.5;
        public double CritRateBonus { get; set; }
        public double DefPenetration { get; set; }
        public double DrainPercent { get; set; }
    }

    public sealed class CombatUnitState
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string SourceDefId { get; set; } = string.Empty;
        public UnitSide Side { get; set; }
        public CharacterClassRole ClassRole { get; set; }
        public MonsterType MonsterType { get; set; } = MonsterType.Normal;
        public MonsterFaction Faction { get; set; } = MonsterFaction.Beast;
        public int Level { get; set; } = 1;
        public PositionSlot Position { get; set; } = PositionSlot.Front;

        public int MaxHp { get; set; }
        public int CurrentHp { get; set; }
        public int MaxMp { get; set; }
        public int CurrentMp { get; set; }

        public int BaseAtk { get; set; }
        public int BaseDef { get; set; }
        public int BaseSpd { get; set; }
        public double BaseLuck { get; set; }

        public double BasePiercePct { get; set; }
        public double BaseDrainPct { get; set; }
        public double CritDamageBonus { get; set; }
        public double ShieldBreakMult { get; set; } = 1.0;
        public LimboTales.Core.Squad.WeaponType EquippedWeaponType { get; set; } = LimboTales.Core.Squad.WeaponType.None;
        public int WeaponEnhanceLevel { get; set; }
        public bool HasEnchantedWeapon { get; set; }

        // Boss Phase 2 Enrage settings
        public double EnrageHpThreshold { get; set; }
        public double EnrageStatMultiplier { get; set; } = 1.30;
        public double EnrageLuckMultiplier { get; set; } = 1.20;
        public bool IsEnraged { get; set; }
        public bool IsGroggy { get; set; }
        public ChargingState? Charging { get; set; }

        // Death's Door (heroes only)
        public int? DeathCountdown { get; set; }
        public bool WasInDeathsDoor { get; set; }
        public bool IsDead { get; set; }
        public bool IsPermanentlyDead { get; set; }

        // Class passives & runtime counters
        public int ConsecutiveMagicCasts { get; set; }
        public bool ValkyrieReviveUsed { get; set; }

        public List<SkillDef> Skills { get; set; } = new List<SkillDef>();
        public SkillDef? SpecialSkill { get; set; }
        public List<StatusEffectState> StatusEffects { get; set; } = new List<StatusEffectState>();
        public Dictionary<string, int> SkillCooldowns { get; set; } = new Dictionary<string, int>();

        public bool IsAlive => CurrentHp > 0 && !IsPermanentlyDead;
        public bool IsInDeathsDoor => Side == UnitSide.Hero && CurrentHp <= 0 && !IsPermanentlyDead && DeathCountdown.HasValue && DeathCountdown.Value > 0;
        public bool IsCrowdControlled =>
            StatusEffectHelper.HasActive(StatusEffects, StatusEffectType.Freeze) ||
            StatusEffectHelper.HasActive(StatusEffects, StatusEffectType.Stun);

        public int CurrentShieldTotal
        {
            get
            {
                double total = 0;
                for (int i = 0; i < StatusEffects.Count; i++)
                {
                    if (StatusEffects[i].Type == StatusEffectType.Shield && StatusEffects[i].TurnsLeft > 0)
                    {
                        total += Math.Max(0, StatusEffects[i].Magnitude);
                    }
                }
                return (int)Math.Round(total);
            }
        }

        public EffectiveCombatStats GetEffectiveStats()
        {
            return new EffectiveCombatStats
            {
                Atk = BaseAtk,
                Def = BaseDef,
                Spd = BaseSpd,
                Luck = BaseLuck,
                CritDmg = 1.5,
                CritRateBonus = 0,
                DefPenetration = BasePiercePct,
                DrainPercent = BaseDrainPct
            };
        }

        public int GetCooldown(string skillId)
        {
            return SkillCooldowns.TryGetValue(skillId, out int turns) ? turns : 0;
        }

        public IEnumerable<SkillDef> GetAllCombatSkills()
        {
            if (SpecialSkill != null) yield return SpecialSkill;
            foreach (var s in Skills)
            {
                if (SpecialSkill == null || s.Id != SpecialSkill.Id) yield return s;
            }
        }

        public static CombatUnitState FromClassDef(ClassDef cls, string instanceId, string? customName = null, PositionSlot? positionOverride = null)
        {
            var unit = new CombatUnitState
            {
                Id = instanceId,
                Name = customName ?? cls.Name,
                SourceDefId = cls.Id,
                Side = UnitSide.Hero,
                ClassRole = cls.Role,
                Level = 1,
                Position = positionOverride ?? cls.DefaultPosition,
                MaxHp = cls.BaseStats.Hp,
                CurrentHp = cls.BaseStats.Hp,
                MaxMp = cls.BaseStats.Mp,
                CurrentMp = cls.BaseStats.Mp,
                BaseAtk = cls.BaseStats.Atk,
                BaseDef = cls.BaseStats.Def,
                BaseSpd = cls.BaseStats.Spd,
                BaseLuck = cls.BaseStats.Luck,
                Skills = cls.Skills.ToList(),
                SpecialSkill = cls.SpecialSkill
            };
            return unit;
        }

        public static CombatUnitState FromMonsterDef(MonsterDef mon, string instanceId, PositionSlot position, BossMechanicsDef? bossMechanics = null)
        {
            var skills = mon.Skills.ToList();
            if (mon.Type == MonsterType.Boss && bossMechanics?.PrototypeChargeSkill != null && !skills.Any(s => s.IsCharge))
            {
                skills.Add(bossMechanics.PrototypeChargeSkill);
            }

            return new CombatUnitState
            {
                Id = instanceId,
                Name = mon.Name,
                SourceDefId = mon.Id,
                Side = UnitSide.Enemy,
                MonsterType = mon.Type,
                Faction = mon.Faction,
                Level = mon.Level,
                Position = position,
                MaxHp = mon.MaxHp,
                CurrentHp = mon.MaxHp,
                MaxMp = 999,
                CurrentMp = 999,
                BaseAtk = mon.Atk,
                BaseDef = mon.Def,
                BaseSpd = mon.Spd,
                BaseLuck = mon.Luck,
                BasePiercePct = mon.PiercePct,
                BaseDrainPct = mon.DrainPct,
                ShieldBreakMult = mon.ShieldBreakMult > 0 ? mon.ShieldBreakMult : 1.0,
                EnrageHpThreshold = mon.Type == MonsterType.Boss ? (bossMechanics?.Phase2HpThreshold ?? 0.40) : 0,
                EnrageStatMultiplier = bossMechanics?.Phase2StatMultiplier ?? 1.30,
                EnrageLuckMultiplier = bossMechanics?.Phase2LuckMultiplier ?? 1.20,
                Skills = skills
            };
        }
    }
}
