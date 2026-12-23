#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Models;

namespace LimboTales.Core.Combat
{
    public sealed class HeroActionDecision
    {
        public SkillDef Skill { get; set; } = SkillDef.CreateBasicAttack();
        public int TargetIndex { get; set; }
        public string Reason { get; set; } = "basic";
    }

    public sealed class MonsterActionDecision
    {
        public SkillDef? Skill { get; set; }
        public bool IsBasicAttack => Skill == null;
        public string Reason { get; set; } = "basic";
    }

    /// <summary>
    /// Stateless tactical AI for both Smart Auto-Battle heroes and monsters/bosses.
    /// Faithfully mirrors BattleScreen.tsx auto-battle and monster AI heuristics.
    /// </summary>
    public sealed class SmartBattleAI
    {
        public HeroActionDecision ChooseHeroAction(
            CombatUnitState hero,
            IReadOnlyList<CombatUnitState> party,
            IReadOnlyList<CombatUnitState> enemies,
            ComboResolver comboResolver,
            FeverSystem feverSystem,
            CombatConfig config,
            Func<CombatUnitState, SkillDef, int> manaCostResolver)
        {
            var aliveEnemies = new List<(CombatUnitState Unit, int Index)>();
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i].IsAlive) aliveEnemies.Add((enemies[i], i));
            }

            if (aliveEnemies.Count == 0)
            {
                return new HeroActionDecision { Skill = SkillDef.CreateBasicAttack(), TargetIndex = 0, Reason = "no_targets" };
            }

            // 1. Default target priority: Charging enemy > Boss/Elite > first alive
            int chosenTargetIdx = aliveEnemies[0].Index;
            for (int i = 0; i < aliveEnemies.Count; i++)
            {
                if (aliveEnemies[i].Unit.Charging != null)
                {
                    chosenTargetIdx = aliveEnemies[i].Index;
                    break;
                }
                if (aliveEnemies[i].Unit.MonsterType == MonsterType.Boss || aliveEnemies[i].Unit.MonsterType == MonsterType.Elite)
                {
                    chosenTargetIdx = aliveEnemies[i].Index;
                }
            }

            // 2. Gather usable skills (MP & cooldown ready)
            var usableSkills = new List<SkillDef>();
            foreach (var skill in hero.GetAllCombatSkills())
            {
                int cd = hero.GetCooldown(skill.Id);
                int mpCost = manaCostResolver(hero, skill);
                if (cd == 0 && hero.CurrentMp >= mpCost)
                {
                    usableSkills.Add(skill);
                }
            }

            // 3. Highest priority: revive dead/dying allies if a revive skill is available
            bool hasDeadOrDyingAlly = false;
            bool hasDangerAlly = false;
            for (int i = 0; i < party.Count; i++)
            {
                var p = party[i];
                if (p.IsInDeathsDoor || (!p.IsAlive && !p.IsPermanentlyDead))
                {
                    hasDeadOrDyingAlly = true;
                }
                else if (p.IsAlive && (double)p.CurrentHp / Math.Max(1, p.MaxHp) <= 0.45)
                {
                    hasDangerAlly = true;
                }
            }

            if (hasDeadOrDyingAlly)
            {
                var revive = FindSkill(usableSkills, s => s.EffectType == SkillEffectType.Heal && (s.Description.Contains("부활") || s.Description.Contains("소생") || s.Id.Contains("revive")));
                if (revive != null)
                {
                    return new HeroActionDecision { Skill = revive, TargetIndex = chosenTargetIdx, Reason = "revive_ally" };
                }
            }

            // 4. Fever burst priority: unleash SpecialSkill when 5 slots are full
            if (feverSystem.IsReady && hero.SpecialSkill != null && usableSkills.Contains(hero.SpecialSkill))
            {
                return new HeroActionDecision { Skill = hero.SpecialSkill, TargetIndex = chosenTargetIdx, Reason = "fever_ultimate" };
            }

            // 5. MP conservation: finish low-HP non-charging targets with basic attack
            var primaryTarget = enemies[chosenTargetIdx];
            double k = config.DungeonFloor >= 11 ? config.DrConstant * (800.0 / 300.0) : (config.DungeonFloor >= 6 ? config.DrConstant * (500.0 / 300.0) : config.DrConstant);
            int estBasicDmg = Math.Max(1, (int)Math.Floor(hero.BaseAtk * (k / Math.Max(1.0, primaryTarget.BaseDef + k))));
            bool canKillWithBasic = primaryTarget.Charging == null &&
                (primaryTarget.CurrentHp <= estBasicDmg * 1.15 ||
                 primaryTarget.CurrentHp <= Math.Max(10, (int)Math.Floor(primaryTarget.MaxHp * 0.12)));

            if (canKillWithBasic)
            {
                return new HeroActionDecision { Skill = SkillDef.CreateBasicAttack(), TargetIndex = chosenTargetIdx, Reason = "conserve_mp_finish" };
            }

            // 6. Combo detonation priority (check all usable skills & basic attack)
            var readyCombos = comboResolver.GetAllReadyComboPreviews(
                hero,
                enemies,
                chosenTargetIdx,
                s => manaCostResolver(hero, s));

            if (readyCombos.Count > 0)
            {
                // Prefer breaking a charging enemy or highest-power combo trigger
                var best = readyCombos[0];
                for (int i = 1; i < readyCombos.Count; i++)
                {
                    var candidate = readyCombos[i];
                    if (candidate.Match.TargetUnit.Charging != null && best.Match.TargetUnit.Charging == null)
                    {
                        best = candidate;
                    }
                    else if (candidate.Skill.Power > best.Skill.Power)
                    {
                        best = candidate;
                    }
                }

                return new HeroActionDecision
                {
                    Skill = best.Skill,
                    TargetIndex = best.Match.TargetIndex,
                    Reason = $"combo_detonation:{best.Match.Combo.Id}"
                };
            }

            // 7. Ally survival: heal or shield when any ally <= 45% HP
            if (hasDangerAlly)
            {
                var heal = FindSkill(usableSkills, s => s.EffectType == SkillEffectType.Heal);
                if (heal != null)
                {
                    return new HeroActionDecision { Skill = heal, TargetIndex = chosenTargetIdx, Reason = "emergency_heal" };
                }

                var shield = FindSkill(usableSkills, s => s.EffectType == SkillEffectType.Shield);
                if (shield != null)
                {
                    return new HeroActionDecision { Skill = shield, TargetIndex = chosenTargetIdx, Reason = "emergency_shield" };
                }
            }

            // 8. Multi-target AoE or status-setup offensive skills
            if (usableSkills.Count > 0)
            {
                if (aliveEnemies.Count >= 2)
                {
                    var aoe = FindSkill(usableSkills, s => s.TargetType == TargetType.AllEnemies && s.IsEnemyTargeting);
                    if (aoe != null)
                    {
                        return new HeroActionDecision { Skill = aoe, TargetIndex = chosenTargetIdx, Reason = "aoe_multi_target" };
                    }
                }

                SkillDef? bestSkill = null;
                double bestScore = -1;
                for (int i = 0; i < usableSkills.Count; i++)
                {
                    var s = usableSkills[i];
                    if (s.IsFriendlyTargeting && !hasDangerAlly) continue;

                    double statusBonus = IsStatusSetupSkill(s) ? 2.0 : 0.0;
                    double chargeBreakBonus = (primaryTarget.Charging != null && s.Tags.Contains("shield_break")) ? 1.5 : 0.0;
                    double score = s.Power + statusBonus + chargeBreakBonus;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestSkill = s;
                    }
                }

                if (bestSkill != null)
                {
                    int targetIdx = SelectBestSkillTarget(bestSkill, enemies, chosenTargetIdx);
                    return new HeroActionDecision { Skill = bestSkill, TargetIndex = targetIdx, Reason = "best_offensive_skill" };
                }
            }

            return new HeroActionDecision { Skill = SkillDef.CreateBasicAttack(), TargetIndex = chosenTargetIdx, Reason = "basic_fallback" };
        }

        public MonsterActionDecision ChooseMonsterAction(
            CombatUnitState monster,
            IReadOnlyList<CombatUnitState> enemySquad,
            IReadOnlyList<CombatUnitState> heroes,
            CombatConfig config,
            IRandomProvider rng)
        {
            if (monster.Charging != null)
            {
                return new MonsterActionDecision
                {
                    Skill = monster.Charging.Skill,
                    Reason = "release_charge"
                };
            }

            var skills = monster.Skills;
            if (skills == null || skills.Count == 0)
            {
                return new MonsterActionDecision { Skill = null, Reason = "no_skills_basic" };
            }

            int aliveCount = 0;
            bool hasHurtAlly = false;
            for (int i = 0; i < enemySquad.Count; i++)
            {
                if (enemySquad[i].IsAlive)
                {
                    aliveCount++;
                    if ((double)enemySquad[i].CurrentHp / Math.Max(1, enemySquad[i].MaxHp) <= 0.65)
                    {
                        hasHurtAlly = true;
                    }
                }
            }

            // Charge skill gating (3+ monsters alive OR Boss solo charge enabled)
            var chargeSkills = new List<SkillDef>();
            var nonChargeSkills = new List<SkillDef>();
            for (int i = 0; i < skills.Count; i++)
            {
                if (skills[i].IsCharge) chargeSkills.Add(skills[i]);
                else nonChargeSkills.Add(skills[i]);
            }

            bool canConsiderCharge = chargeSkills.Count > 0 && (aliveCount >= 3 || (config.BossCanChargeSolo && monster.MonsterType == MonsterType.Boss));
            if (canConsiderCharge && rng.NextDouble() < config.BossChargeProbability)
            {
                var chosenCharge = chargeSkills[rng.NextInt(0, chargeSkills.Count)];
                return new MonsterActionDecision { Skill = chosenCharge, Reason = "start_charge" };
            }

            var pool = nonChargeSkills.Count > 0 ? nonChargeSkills : skills;

            if (hasHurtAlly)
            {
                var heal = FindSkill(pool, s => s.EffectType == SkillEffectType.Heal);
                if (heal != null && rng.NextDouble() < 0.60)
                {
                    return new MonsterActionDecision { Skill = heal, Reason = "ally_heal" };
                }
            }

            if (monster.CurrentShieldTotal <= 0)
            {
                var shield = FindSkill(pool, s => s.EffectType == SkillEffectType.Shield);
                if (shield != null && rng.NextDouble() < 0.35)
                {
                    return new MonsterActionDecision { Skill = shield, Reason = "self_shield" };
                }
            }

            if (pool.Count > 0 && rng.NextDouble() > 0.25)
            {
                var offensivePool = new List<SkillDef>();
                for (int i = 0; i < pool.Count; i++)
                {
                    if (pool[i].EffectType != SkillEffectType.Heal && pool[i].EffectType != SkillEffectType.Shield)
                    {
                        offensivePool.Add(pool[i]);
                    }
                }

                if (offensivePool.Count > 0)
                {
                    return new MonsterActionDecision
                    {
                        Skill = offensivePool[rng.NextInt(0, offensivePool.Count)],
                        Reason = "monster_skill"
                    };
                }
            }

            return new MonsterActionDecision { Skill = null, Reason = "monster_basic" };
        }

        private static int SelectBestSkillTarget(SkillDef skill, IReadOnlyList<CombatUnitState> enemies, int defaultIdx)
        {
            if (skill.PositionBonus == PositionSpecialization.Front)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    if (enemies[i].IsAlive && ComboResolver.IsFrontEnemy(enemies[i], i)) return i;
                }
            }
            else if (skill.PositionBonus == PositionSpecialization.Back)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    if (enemies[i].IsAlive && !ComboResolver.IsFrontEnemy(enemies[i], i)) return i;
                }
            }
            return defaultIdx;
        }

        private static bool IsStatusSetupSkill(SkillDef s)
        {
            return s.EffectType == SkillEffectType.Freeze ||
                   s.EffectType == SkillEffectType.Stun ||
                   s.EffectType == SkillEffectType.Bleed ||
                   s.EffectType == SkillEffectType.Poison ||
                   s.EffectType == SkillEffectType.Burn ||
                   s.EffectType == SkillEffectType.Debuff ||
                   s.EffectType == SkillEffectType.DebuffDef ||
                   s.Tags.Contains("freeze") ||
                   s.Tags.Contains("poison") ||
                   s.Tags.Contains("bleed") ||
                   s.Tags.Contains("shield_break");
        }

        private static SkillDef? FindSkill(IReadOnlyList<SkillDef> skills, Func<SkillDef, bool> predicate)
        {
            for (int i = 0; i < skills.Count; i++)
            {
                if (predicate(skills[i])) return skills[i];
            }
            return null;
        }
    }
}
