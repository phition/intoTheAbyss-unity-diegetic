#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Models;

namespace LimboTales.Core.Combat
{
    public sealed class EnemyComboWarning
    {
        public string HeroId { get; set; } = string.Empty;
        public string HeroName { get; set; } = string.Empty;
        public StatusEffectType TriggerStatus { get; set; }
        public string ComboName { get; set; } = string.Empty;
        public string EffectTag { get; set; } = string.Empty;
    }

    public sealed class EnemyComboResult
    {
        public bool Triggered { get; set; }
        public StatusEffectType TriggerStatus { get; set; }
        public string ComboName { get; set; } = string.Empty;
        public int ExtraDamage { get; set; }
        public int MonsterHealAmount { get; set; }
        public int MpDrained { get; set; }
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>
    /// Evaluates status-detonation combos and provides UI target/button highlight queries.
    /// Faithfully mirrors src/utils/skillComboUtils.ts and BattleScreen.checkStatusDetonationCombo.
    /// </summary>
    public sealed class ComboResolver
    {
        private readonly List<ComboRuleDef> _rules;

        public ComboResolver(IEnumerable<ComboRuleDef> rules)
        {
            _rules = new List<ComboRuleDef>(rules ?? Array.Empty<ComboRuleDef>());
        }

        public IReadOnlyList<ComboRuleDef> Rules => _rules;

        public List<ComboRuleDef> GetTriggerableCombos(SkillDef skill)
        {
            var result = new List<ComboRuleDef>();
            if (skill == null || skill.Tags.Count == 0) return result;

            for (int i = 0; i < _rules.Count; i++)
            {
                var rule = _rules[i];
                if (HasAnyMatchingTag(skill.Tags, rule.RequiredTagIds))
                {
                    result.Add(rule);
                }
            }

            return result;
        }

        public ComboRuleDef? IsComboReadyForUnit(SkillDef skill, CombatUnitState target)
        {
            if (skill == null || target == null || !target.IsAlive || target.StatusEffects.Count == 0)
            {
                return null;
            }

            var triggerable = GetTriggerableCombos(skill);
            for (int i = 0; i < triggerable.Count; i++)
            {
                var rule = triggerable[i];
                for (int s = 0; s < rule.TriggerStatusTypes.Count; s++)
                {
                    if (StatusEffectHelper.HasActive(target.StatusEffects, rule.TriggerStatusTypes[s]))
                    {
                        return rule;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Resolves actual enemy targets accounting for AoE, position specialization (Front/Back),
        /// and selected target index (matching skillComboUtils.getActualSkillTargetMonsters).
        /// </summary>
        public List<(CombatUnitState Unit, int Index)> ResolveActualTargets(
            SkillDef skill,
            IReadOnlyList<CombatUnitState> enemies,
            int targetedEnemyIndex,
            bool forceAoe = false)
        {
            var result = new List<(CombatUnitState, int)>();
            if (enemies == null || enemies.Count == 0 || skill == null) return result;
            if (!skill.IsEnemyTargeting && skill.IsFriendlyTargeting) return result;

            bool isAoe = forceAoe || (!skill.IsBasicAttack && skill.TargetType == TargetType.AllEnemies);
            if (isAoe)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    if (enemies[i].IsAlive) result.Add((enemies[i], i));
                }
                return result;
            }

            if (skill.PositionBonus == PositionSpecialization.Front)
            {
                if (IsValidAliveEnemyAt(enemies, targetedEnemyIndex) && IsFrontEnemy(enemies[targetedEnemyIndex], targetedEnemyIndex))
                {
                    result.Add((enemies[targetedEnemyIndex], targetedEnemyIndex));
                    return result;
                }

                for (int i = 0; i < enemies.Count; i++)
                {
                    if (enemies[i].IsAlive && IsFrontEnemy(enemies[i], i))
                    {
                        result.Add((enemies[i], i));
                        return result;
                    }
                }
            }
            else if (skill.PositionBonus == PositionSpecialization.Back)
            {
                if (IsValidAliveEnemyAt(enemies, targetedEnemyIndex) && !IsFrontEnemy(enemies[targetedEnemyIndex], targetedEnemyIndex))
                {
                    result.Add((enemies[targetedEnemyIndex], targetedEnemyIndex));
                    return result;
                }

                for (int i = 0; i < enemies.Count; i++)
                {
                    if (enemies[i].IsAlive && !IsFrontEnemy(enemies[i], i))
                    {
                        result.Add((enemies[i], i));
                        return result;
                    }
                }
            }

            if (IsValidAliveEnemyAt(enemies, targetedEnemyIndex))
            {
                result.Add((enemies[targetedEnemyIndex], targetedEnemyIndex));
                return result;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i].IsAlive)
                {
                    result.Add((enemies[i], i));
                    return result;
                }
            }

            return result;
        }

        /// <summary>
        /// UI query API: determines if a skill button should flash its combo indicator
        /// for the given enemy formation and selected target index.
        /// </summary>
        public ComboPreviewMatch? IsComboReadyForTarget(
            SkillDef skill,
            IReadOnlyList<CombatUnitState> enemies,
            int targetedEnemyIndex)
        {
            if (skill == null || enemies == null || enemies.Count == 0) return null;

            bool isAoe = !skill.IsBasicAttack && skill.TargetType == TargetType.AllEnemies;
            var actualTargets = ResolveActualTargets(skill, enemies, targetedEnemyIndex);
            for (int i = 0; i < actualTargets.Count; i++)
            {
                var (unit, idx) = actualTargets[i];
                var combo = IsComboReadyForUnit(skill, unit);
                if (combo != null)
                {
                    return new ComboPreviewMatch
                    {
                        Combo = combo,
                        TargetUnit = unit,
                        TargetIndex = idx,
                        IsFrontTarget = IsFrontEnemy(unit, idx),
                        IsAoe = isAoe
                    };
                }
            }

            return null;
        }

        /// <summary>
        /// Single-call UI HUD helper: returns all usable hero skills (including basic attack)
        /// that will trigger a combo against the current target selection.
        /// </summary>
        public List<(SkillDef Skill, ComboPreviewMatch Match)> GetAllReadyComboPreviews(
            CombatUnitState hero,
            IReadOnlyList<CombatUnitState> enemies,
            int targetedEnemyIndex,
            Func<SkillDef, int>? effectiveManaCostResolver = null)
        {
            var matches = new List<(SkillDef, ComboPreviewMatch)>();
            if (hero == null || !hero.IsAlive) return matches;

            var basic = SkillDef.CreateBasicAttack();
            var basicMatch = IsComboReadyForTarget(basic, enemies, targetedEnemyIndex);
            if (basicMatch != null)
            {
                matches.Add((basic, basicMatch));
            }

            foreach (var skill in hero.GetAllCombatSkills())
            {
                int cd = hero.GetCooldown(skill.Id);
                int mpCost = effectiveManaCostResolver != null ? effectiveManaCostResolver(skill) : skill.ManaCost;
                if (cd > 0 || hero.CurrentMp < mpCost) continue;

                var preview = IsComboReadyForTarget(skill, enemies, targetedEnemyIndex);
                if (preview != null)
                {
                    matches.Add((skill, preview));
                }
            }

            return matches;
        }

        /// <summary>
        /// Executes the highest-priority matching combo detonation against the target enemy.
        /// </summary>
        public ComboExecutionResult TryExecuteCombo(
            CombatUnitState attacker,
            CombatUnitState target,
            IReadOnlyList<CombatUnitState> allEnemies,
            SkillDef skill,
            int baseDamageDealt,
            IList<CombatEvent>? events = null,
            int round = 1,
            int turnIndex = 0,
            IReadOnlyList<CombatUnitState>? allAllies = null)
        {
            var result = new ComboExecutionResult();
            if (target == null || !target.IsAlive) return result;

            var rule = IsComboReadyForUnit(skill, target);
            if (rule == null) return result;

            StatusEffectState? matchedEffect = FindFirstMatchingStatus(target.StatusEffects, rule.TriggerStatusTypes);
            if (matchedEffect == null) return result;

            var spec = rule.EffectSpec;
            int safeBaseDmg = Math.Max(1, baseDamageDealt);

            result.Triggered = true;
            result.ComboId = rule.Id;
            result.ComboName = rule.ComboName;
            result.Icon = rule.Icon;
            result.BannerColor = rule.BannerColor;

            switch (spec.EffectType)
            {
                case "splash_shatter":
                {
                    // 빙결 분쇄: consumes freeze/stun, deals 45% bonus damage to target and 45% splash to all other living enemies
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * (spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.45)));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);

                    if (spec.ConsumesTriggerStatus)
                    {
                        target.StatusEffects.Remove(matchedEffect);
                        result.StatusConsumed = true;
                    }

                    int splash = Math.Max(1, (int)Math.Floor(safeBaseDmg * (spec.SplashDamageRatio > 0 ? spec.SplashDamageRatio : 0.45)));
                    result.SplashDamagePerOther = splash;
                    for (int i = 0; i < allEnemies.Count; i++)
                    {
                        var other = allEnemies[i];
                        if (other.Id != target.Id && other.IsAlive)
                        {
                            other.CurrentHp = Math.Max(0, other.CurrentHp - splash);
                            events?.Add(new CombatEvent
                            {
                                Type = CombatEventType.DamageDealt,
                                Round = round,
                                TurnIndex = turnIndex,
                                ActorId = attacker.Id,
                                TargetId = other.Id,
                                ComboId = rule.Id,
                                Value = splash,
                                Message = $"{rule.Icon} [{rule.ComboName}] {other.Name} 파편 피해 -{splash}"
                            });
                        }
                    }

                    result.Summary = $"{rule.ComboName}: +{bonus} 추가 피해 및 주변 적 {splash} 파편 피해";
                    break;
                }

                case "bleed_detonation":
                {
                    // 과출혈 기폭: floor(maxHp * mag * turnsLeft * 1.5), applies 2T debuff_atk (0.25)
                    int turns = Math.Max(1, matchedEffect.TurnsLeft);
                    double mag = matchedEffect.Magnitude > 0 ? matchedEffect.Magnitude : 0.07;
                    double mult = spec.BleedDetonationMult > 0 ? spec.BleedDetonationMult : 1.5;
                    int burst = Math.Max(1, (int)Math.Floor(target.MaxHp * mag * turns * mult));
                    result.ExtraDamage = burst;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - burst);

                    if (target.IsAlive)
                    {
                        var statusType = spec.BonusStatusType ?? StatusEffectType.DebuffAtk;
                        int statusTurns = spec.BonusStatusTurns > 0 ? spec.BonusStatusTurns : 2;
                        double statusMag = spec.BonusStatusMagnitude > 0 ? spec.BonusStatusMagnitude : 0.25;
                        StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState
                        {
                            Type = statusType,
                            TurnsLeft = statusTurns,
                            TotalTurns = statusTurns,
                            Magnitude = statusMag,
                            Source = rule.ComboName
                        });
                    }

                    result.Summary = $"{rule.ComboName}: +{burst} 과출혈 폭발 & 공격력 {Math.Round((spec.BonusStatusMagnitude > 0 ? spec.BonusStatusMagnitude : 0.25) * 100)}% 감소";
                    break;
                }

                case "venom_detonation":
                {
                    // 독성 기화 폭발: min(bossCap, floor(maxHp * 0.12)), spreads 2T poison to all other living enemies
                    double ratio = spec.TargetMaxHpRatio > 0 ? spec.TargetMaxHpRatio : 0.12;
                    int bossCap = spec.BossDamageCap > 0 ? spec.BossDamageCap : 1000;
                    int cap = target.MonsterType == MonsterType.Boss ? bossCap : 99999;
                    int burst = Math.Min(cap, Math.Max(1, (int)Math.Floor(target.MaxHp * ratio)));
                    result.ExtraDamage = burst;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - burst);

                    var spreadType = spec.SpreadStatusType ?? StatusEffectType.Poison;
                    int spreadTurns = spec.SpreadStatusTurns > 0 ? spec.SpreadStatusTurns : 2;
                    double spreadMag = matchedEffect.Magnitude > 0 ? matchedEffect.Magnitude : (spec.SpreadDefaultMagnitude > 0 ? spec.SpreadDefaultMagnitude : 0.05);
                    for (int i = 0; i < allEnemies.Count; i++)
                    {
                        var other = allEnemies[i];
                        if (other.Id != target.Id && other.IsAlive)
                        {
                            StatusEffectHelper.ApplyStatusEffect(other.StatusEffects, new StatusEffectState
                            {
                                Type = spreadType,
                                TurnsLeft = spreadTurns,
                                TotalTurns = spreadTurns,
                                Magnitude = spreadMag,
                                Source = rule.ComboName
                            });
                        }
                    }

                    result.Summary = $"{rule.ComboName}: +{burst} 독성 폭발 & 적 전체 중독 전이";
                    break;
                }

                case "stance_break":
                {
                    // 자세 붕괴: +40% bonus damage, 1T stun, -150 charging break gauge
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.40;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);

                    if (target.IsAlive)
                    {
                        var statusType = spec.BonusStatusType ?? StatusEffectType.Stun;
                        int statusTurns = spec.BonusStatusTurns > 0 ? spec.BonusStatusTurns : 1;
                        StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState
                        {
                            Type = statusType,
                            TurnsLeft = statusTurns,
                            TotalTurns = statusTurns,
                            Magnitude = spec.BonusStatusMagnitude,
                            Source = rule.ComboName
                        });
                    }

                    int gaugeReduction = spec.BreakGaugeReduction > 0 ? spec.BreakGaugeReduction : 150;
                    if (target.Charging != null)
                    {
                        target.Charging.RemainingBreakDmg -= gaugeReduction;
                        result.BreakGaugeReduced = gaugeReduction;
                    }

                    result.Summary = $"{rule.ComboName}: +{bonus} 피해, 1턴 기절" + (result.BreakGaugeReduced > 0 ? $" & 차징 -{result.BreakGaugeReduced}" : string.Empty);
                    break;
                }

                case "holy_heal_mp":
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.35;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);

                    int healAmt = Math.Max(8, (int)Math.Floor(attacker.BaseAtk * 0.25));
                    if (allAllies != null)
                    {
                        for (int i = 0; i < allAllies.Count; i++)
                        {
                            var ally = allAllies[i];
                            if (!ally.IsAlive) continue;
                            ally.CurrentHp = Math.Min(ally.MaxHp, ally.CurrentHp + healAmt);
                            ally.CurrentMp = Math.Min(ally.MaxMp, ally.CurrentMp + 10);
                        }
                    }
                    else
                    {
                        attacker.CurrentHp = Math.Min(attacker.MaxHp, attacker.CurrentHp + healAmt);
                        attacker.CurrentMp = Math.Min(attacker.MaxMp, attacker.CurrentMp + 10);
                    }
                    result.Summary = $"{rule.ComboName}: +{bonus} 신성 피해 & 아군 체력 +{healAmt}/MP +10";
                    break;
                }

                case "burn_spread":
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.45;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);

                    var spreadType = spec.SpreadStatusType ?? StatusEffectType.Burn;
                    int spreadTurns = spec.SpreadStatusTurns > 0 ? spec.SpreadStatusTurns : 2;
                    double spreadMag = spec.SpreadDefaultMagnitude > 0 ? spec.SpreadDefaultMagnitude : 0.08;
                    for (int i = 0; i < allEnemies.Count; i++)
                    {
                        var other = allEnemies[i];
                        if (other.Id != target.Id && other.IsAlive)
                        {
                            StatusEffectHelper.ApplyStatusEffect(other.StatusEffects, new StatusEffectState
                            {
                                Type = spreadType,
                                TurnsLeft = spreadTurns,
                                TotalTurns = spreadTurns,
                                Magnitude = spreadMag,
                                Source = rule.ComboName
                            });
                        }
                    }
                    result.Summary = $"{rule.ComboName}: +{bonus} 화염 폭풍 & 적 전체 화상 확산";
                    break;
                }

                case "def_shred":
                case "acid_shred":
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.35;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);
                    if (target.IsAlive)
                    {
                        var statusType = spec.BonusStatusType ?? StatusEffectType.DebuffDef;
                        int turns = spec.BonusStatusTurns > 0 ? spec.BonusStatusTurns : 2;
                        double mag = spec.BonusStatusMagnitude > 0 ? spec.BonusStatusMagnitude : 0.30;
                        StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState
                        {
                            Type = statusType,
                            TurnsLeft = turns,
                            TotalTurns = turns,
                            Magnitude = mag,
                            Source = rule.ComboName
                        });
                    }
                    result.Summary = $"{rule.ComboName}: +{bonus} 추가 피해 & 방어력 파쇄";
                    break;
                }

                case "execute_bonus":
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.60;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);
                    result.Summary = $"{rule.ComboName}: +{bonus} 급소 처형 피해";
                    break;
                }

                case "dark_lifesteal":
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.35;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);
                    int heal = Math.Max(5, bonus / 2);
                    attacker.CurrentHp = Math.Min(attacker.MaxHp, attacker.CurrentHp + heal);
                    result.Summary = $"{rule.ComboName}: +{bonus} 암흑 피해 & 흡혈 +{heal}";
                    break;
                }

                case "holy_burn":
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.45;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);
                    if (target.IsAlive)
                    {
                        var statusType = spec.BonusStatusType ?? StatusEffectType.DebuffAtk;
                        int turns = spec.BonusStatusTurns > 0 ? spec.BonusStatusTurns : 2;
                        double mag = spec.BonusStatusMagnitude > 0 ? spec.BonusStatusMagnitude : 0.25;
                        StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState
                        {
                            Type = statusType,
                            TurnsLeft = turns,
                            TotalTurns = turns,
                            Magnitude = mag,
                            Source = rule.ComboName
                        });
                    }
                    result.Summary = $"{rule.ComboName}: +{bonus} 성염 정화 & 공격력 약화";
                    break;
                }

                case "poison_stun":
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.35;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);
                    if (target.IsAlive)
                    {
                        StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState
                        {
                            Type = spec.BonusStatusType ?? StatusEffectType.Stun,
                            TurnsLeft = Math.Max(1, spec.BonusStatusTurns),
                            TotalTurns = Math.Max(1, spec.BonusStatusTurns),
                            Magnitude = spec.BonusStatusMagnitude,
                            Source = rule.ComboName
                        });
                    }
                    result.Summary = $"{rule.ComboName}: +{bonus} 마비 충격 & 기절";
                    break;
                }

                case "storm_splash":
                case "burn_splash":
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.35;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);
                    int splash = Math.Max(1, (int)Math.Floor(safeBaseDmg * 0.35));
                    result.SplashDamagePerOther = splash;
                    for (int i = 0; i < allEnemies.Count; i++)
                    {
                        var other = allEnemies[i];
                        if (other.Id != target.Id && other.IsAlive)
                        {
                            other.CurrentHp = Math.Max(0, other.CurrentHp - splash);
                            events?.Add(new CombatEvent
                            {
                                Type = CombatEventType.DamageDealt,
                                Round = round,
                                TurnIndex = turnIndex,
                                ActorId = attacker.Id,
                                TargetId = other.Id,
                                ComboId = rule.Id,
                                Value = splash,
                                Message = $"{rule.Icon} [{rule.ComboName}] {other.Name} 광역 연계 -{splash}"
                            });
                        }
                    }
                    result.Summary = $"{rule.ComboName}: +{bonus} 추가 피해 & 주변 적 {splash} 광역 피해";
                    break;
                }

                case "shadow_stealth":
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.50;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);
                    StatusEffectHelper.ApplyStatusEffect(attacker.StatusEffects, new StatusEffectState
                    {
                        Type = StatusEffectType.BuffAtk,
                        TurnsLeft = 2,
                        TotalTurns = 2,
                        Magnitude = 0.20,
                        Source = rule.ComboName
                    });
                    result.Summary = $"{rule.ComboName}: +{bonus} 암습 처형 & 공세 강화";
                    break;
                }

                case "mp_drain":
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.30;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);
                    attacker.CurrentMp = Math.Min(attacker.MaxMp, attacker.CurrentMp + 25);
                    if (allAllies != null)
                    {
                        for (int i = 0; i < allAllies.Count; i++)
                        {
                            var ally = allAllies[i];
                            if (ally.IsAlive && ally.Id != attacker.Id)
                            {
                                ally.CurrentMp = Math.Min(ally.MaxMp, ally.CurrentMp + 10);
                            }
                        }
                    }
                    result.Summary = $"{rule.ComboName}: +{bonus} 영혼 흡수 & MP +25";
                    break;
                }

                default:
                {
                    double ratio = spec.PrimaryBonusDamageRatio > 0 ? spec.PrimaryBonusDamageRatio : 0.35;
                    int bonus = Math.Max(1, (int)Math.Floor(safeBaseDmg * ratio));
                    result.ExtraDamage = bonus;
                    target.CurrentHp = Math.Max(0, target.CurrentHp - bonus);
                    if (spec.BonusStatusType.HasValue && target.IsAlive)
                    {
                        StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState
                        {
                            Type = spec.BonusStatusType.Value,
                            TurnsLeft = Math.Max(1, spec.BonusStatusTurns),
                            TotalTurns = Math.Max(1, spec.BonusStatusTurns),
                            Magnitude = spec.BonusStatusMagnitude,
                            Source = rule.ComboName
                        });
                    }
                    result.Summary = $"{rule.ComboName}: +{bonus} 연계 폭발";
                    break;
                }
            }

            events?.Add(new CombatEvent
            {
                Type = CombatEventType.ComboDetonated,
                Round = round,
                TurnIndex = turnIndex,
                ActorId = attacker.Id,
                TargetId = target.Id,
                SkillId = skill.Id,
                ComboId = rule.Id,
                Value = result.ExtraDamage,
                SecondaryValue = result.BreakGaugeReduced,
                IsCrit = true,
                Message = $"{rule.Icon} [{rule.ComboName}] {result.Summary}"
            });

            return result;
        }

        private static bool HasAnyMatchingTag(IReadOnlyList<string> skillTags, IReadOnlyList<string> requiredTags)
        {
            for (int r = 0; r < requiredTags.Count; r++)
            {
                for (int s = 0; s < skillTags.Count; s++)
                {
                    if (string.Equals(skillTags[s], requiredTags[r], StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static StatusEffectState? FindFirstMatchingStatus(
            IReadOnlyList<StatusEffectState> effects,
            IReadOnlyList<StatusEffectType> triggerTypes)
        {
            for (int i = 0; i < triggerTypes.Count; i++)
            {
                var found = StatusEffectHelper.FindActive(effects, triggerTypes[i]);
                if (found != null) return found;
            }
            return null;
        }

        private static bool IsValidAliveEnemyAt(IReadOnlyList<CombatUnitState> enemies, int idx)
        {
            return idx >= 0 && idx < enemies.Count && enemies[idx].IsAlive;
        }

        public static bool IsFrontEnemy(CombatUnitState enemy, int index)
        {
            return enemy.Position == PositionSlot.Front || (enemy.Position != PositionSlot.Back && index < 2);
        }

        /// <summary>
        /// Inspects all living heroes for debuffs exploitable by the 6 enemy status combos.
        /// </summary>
        public List<EnemyComboWarning> GetEnemyComboWarnings(IReadOnlyList<CombatUnitState> heroes)
        {
            var list = new List<EnemyComboWarning>();
            if (heroes == null) return list;

            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                if (!h.IsAlive || h.StatusEffects.Count == 0) continue;

                if (StatusEffectHelper.HasActive(h.StatusEffects, StatusEffectType.Freeze) || StatusEffectHelper.HasActive(h.StatusEffects, StatusEffectType.Stun))
                {
                    list.Add(new EnemyComboWarning { HeroId = h.Id, HeroName = h.Name, TriggerStatus = StatusEffectHelper.HasActive(h.StatusEffects, StatusEffectType.Freeze) ? StatusEffectType.Freeze : StatusEffectType.Stun, ComboName = "냉기 파쇄", EffectTag = "+45% · 기절1T" });
                }
                else if (StatusEffectHelper.HasActive(h.StatusEffects, StatusEffectType.Bleed))
                {
                    list.Add(new EnemyComboWarning { HeroId = h.Id, HeroName = h.Name, TriggerStatus = StatusEffectType.Bleed, ComboName = "피의 추적", EffectTag = "+40% · 방-25%" });
                }
                else if (StatusEffectHelper.HasActive(h.StatusEffects, StatusEffectType.Poison))
                {
                    list.Add(new EnemyComboWarning { HeroId = h.Id, HeroName = h.Name, TriggerStatus = StatusEffectType.Poison, ComboName = "역병 확산", EffectTag = "+35% · 독전이" });
                }
                else if (StatusEffectHelper.HasActive(h.StatusEffects, StatusEffectType.Burn))
                {
                    list.Add(new EnemyComboWarning { HeroId = h.Id, HeroName = h.Name, TriggerStatus = StatusEffectType.Burn, ComboName = "마력 소각", EffectTag = "+40% · MP-15" });
                }
                else if (StatusEffectHelper.HasActive(h.StatusEffects, StatusEffectType.DebuffDef))
                {
                    list.Add(new EnemyComboWarning { HeroId = h.Id, HeroName = h.Name, TriggerStatus = StatusEffectType.DebuffDef, ComboName = "갑옷 균열", EffectTag = "+35% 피해" });
                }
                else if (StatusEffectHelper.HasActive(h.StatusEffects, StatusEffectType.DebuffAtk))
                {
                    list.Add(new EnemyComboWarning { HeroId = h.Id, HeroName = h.Name, TriggerStatus = StatusEffectType.DebuffAtk, ComboName = "생기 착취", EffectTag = "+30% · 흡혈" });
                }
            }

            return list;
        }

        /// <summary>
        /// Evaluates and executes the 6 legacy enemy status combos when a monster strikes a debuffed hero.
        /// 1. freeze/stun -> +45% + 1T Stun
        /// 2. bleed -> +40% + 2T DebuffDef (0.25)
        /// 3. poison -> +35% + spread 2T Poison (0.05) to 1 other random living hero
        /// 4. burn -> +40% + -15 MP
        /// 5. debuff_def -> +35%
        /// 6. debuff_atk -> +30% + monster self-heal equal to bonus damage
        /// </summary>
        public EnemyComboResult TryExecuteEnemyStatusCombo(
            CombatUnitState monster,
            CombatUnitState targetHero,
            IReadOnlyList<CombatUnitState> allHeroes,
            int baseDamageDealt,
            IRandomProvider rng,
            IList<CombatEvent>? events = null,
            int round = 1,
            int turnIndex = 0)
        {
            var result = new EnemyComboResult();
            if (monster == null || targetHero == null || !targetHero.IsAlive || targetHero.StatusEffects.Count == 0)
            {
                return result;
            }

            int safeBase = Math.Max(1, baseDamageDealt);

            if (StatusEffectHelper.HasActive(targetHero.StatusEffects, StatusEffectType.Freeze) || StatusEffectHelper.HasActive(targetHero.StatusEffects, StatusEffectType.Stun))
            {
                int bonus = Math.Max(1, (int)Math.Floor(safeBase * 0.45));
                targetHero.CurrentHp = Math.Max(0, targetHero.CurrentHp - bonus);
                if (targetHero.IsAlive && !StatusEffectHelper.HasActive(targetHero.StatusEffects, StatusEffectType.Immunity))
                {
                    StatusEffectHelper.ApplyStatusEffect(targetHero.StatusEffects, new StatusEffectState { Type = StatusEffectType.Stun, TurnsLeft = 1, TotalTurns = 1, Magnitude = 0, Source = "적 콤보: 냉기 파쇄" });
                }
                result.Triggered = true;
                result.TriggerStatus = StatusEffectHelper.HasActive(targetHero.StatusEffects, StatusEffectType.Freeze) ? StatusEffectType.Freeze : StatusEffectType.Stun;
                result.ComboName = "냉기 파쇄";
                result.ExtraDamage = bonus;
                result.Summary = $"적 콤보 [냉기 파쇄] -{bonus} & 1T 기절";
            }
            else if (StatusEffectHelper.HasActive(targetHero.StatusEffects, StatusEffectType.Bleed))
            {
                int bonus = Math.Max(1, (int)Math.Floor(safeBase * 0.40));
                targetHero.CurrentHp = Math.Max(0, targetHero.CurrentHp - bonus);
                if (targetHero.IsAlive && !StatusEffectHelper.HasActive(targetHero.StatusEffects, StatusEffectType.Immunity))
                {
                    StatusEffectHelper.ApplyStatusEffect(targetHero.StatusEffects, new StatusEffectState { Type = StatusEffectType.DebuffDef, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.25, Source = "적 콤보: 피의 추적" });
                }
                result.Triggered = true;
                result.TriggerStatus = StatusEffectType.Bleed;
                result.ComboName = "피의 추적";
                result.ExtraDamage = bonus;
                result.Summary = $"적 콤보 [피의 추적] -{bonus} & 2T 방-25%";
            }
            else if (StatusEffectHelper.HasActive(targetHero.StatusEffects, StatusEffectType.Poison))
            {
                int bonus = Math.Max(1, (int)Math.Floor(safeBase * 0.35));
                targetHero.CurrentHp = Math.Max(0, targetHero.CurrentHp - bonus);
                var others = new List<CombatUnitState>();
                for (int i = 0; i < allHeroes.Count; i++)
                {
                    var h = allHeroes[i];
                    if (h.Id != targetHero.Id && h.IsAlive && !StatusEffectHelper.HasActive(h.StatusEffects, StatusEffectType.Immunity))
                    {
                        others.Add(h);
                    }
                }
                if (others.Count > 0)
                {
                    var spreadTarget = others[rng != null ? rng.NextInt(0, others.Count) : 0];
                    StatusEffectHelper.ApplyStatusEffect(spreadTarget.StatusEffects, new StatusEffectState { Type = StatusEffectType.Poison, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.05, Source = "적 콤보: 역병 확산" });
                }
                result.Triggered = true;
                result.TriggerStatus = StatusEffectType.Poison;
                result.ComboName = "역병 확산";
                result.ExtraDamage = bonus;
                result.Summary = $"적 콤보 [역병 확산] -{bonus} & 중독 전염";
            }
            else if (StatusEffectHelper.HasActive(targetHero.StatusEffects, StatusEffectType.Burn))
            {
                int bonus = Math.Max(1, (int)Math.Floor(safeBase * 0.40));
                targetHero.CurrentHp = Math.Max(0, targetHero.CurrentHp - bonus);
                int mpLoss = Math.Min(targetHero.CurrentMp, 15);
                targetHero.CurrentMp = Math.Max(0, targetHero.CurrentMp - mpLoss);
                result.Triggered = true;
                result.TriggerStatus = StatusEffectType.Burn;
                result.ComboName = "마력 소각";
                result.ExtraDamage = bonus;
                result.MpDrained = mpLoss;
                result.Summary = $"적 콤보 [마력 소각] -{bonus} & MP -{mpLoss}";
            }
            else if (StatusEffectHelper.HasActive(targetHero.StatusEffects, StatusEffectType.DebuffDef))
            {
                int bonus = Math.Max(1, (int)Math.Floor(safeBase * 0.35));
                targetHero.CurrentHp = Math.Max(0, targetHero.CurrentHp - bonus);
                result.Triggered = true;
                result.TriggerStatus = StatusEffectType.DebuffDef;
                result.ComboName = "갑옷 균열";
                result.ExtraDamage = bonus;
                result.Summary = $"적 콤보 [갑옷 균열] -{bonus}";
            }
            else if (StatusEffectHelper.HasActive(targetHero.StatusEffects, StatusEffectType.DebuffAtk))
            {
                int bonus = Math.Max(1, (int)Math.Floor(safeBase * 0.30));
                targetHero.CurrentHp = Math.Max(0, targetHero.CurrentHp - bonus);
                monster.CurrentHp = Math.Min(monster.MaxHp, monster.CurrentHp + bonus);
                result.Triggered = true;
                result.TriggerStatus = StatusEffectType.DebuffAtk;
                result.ComboName = "생기 착취";
                result.ExtraDamage = bonus;
                result.MonsterHealAmount = bonus;
                result.Summary = $"적 콤보 [생기 착취] -{bonus} & 적 +{bonus}";
            }

            if (result.Triggered)
            {
                events?.Add(new CombatEvent
                {
                    Type = CombatEventType.EnemyComboDetonated,
                    Round = round,
                    TurnIndex = turnIndex,
                    ActorId = monster.Id,
                    TargetId = targetHero.Id,
                    StatusType = result.TriggerStatus,
                    Value = result.ExtraDamage,
                    SecondaryValue = result.MonsterHealAmount > 0 ? result.MonsterHealAmount : result.MpDrained,
                    IsCrit = true,
                    Message = result.Summary
                });
            }

            return result;
        }
    }
}
