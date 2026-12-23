#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using LimboTales.Core.Models;

namespace LimboTales.Core.Combat
{
    public sealed class DamageCalculationResult
    {
        public int ActualDamage { get; set; }
        public int AbsorbedByShield { get; set; }
        public bool IsBlock { get; set; }
        public bool IsBlockedByDef { get; set; }
        public int TrueDamage { get; set; }
    }

    internal sealed class TurnQueueEntry
    {
        public UnitSide Side { get; set; }
        public string UnitId { get; set; } = string.Empty;
        public int Spd { get; set; }
    }

    /// <summary>
    /// Single unified MonoBehaviour-free tactical turn-based combat core.
    /// Encapsulates turn timeline, position modifiers, damage/defense/shield/crit formulas,
    /// status effect ticks, 4-core combos, 5-slot Fever bursts, boss charging break, and phase 2 enrage.
    /// </summary>
    public sealed class CombatSimulator
    {
        private readonly List<CombatUnitState> _heroes = new List<CombatUnitState>();
        private readonly List<CombatUnitState> _enemies = new List<CombatUnitState>();
        private readonly List<TurnQueueEntry> _turnQueue = new List<TurnQueueEntry>();
        private readonly List<CombatEvent> _events = new List<CombatEvent>();

        private readonly ComboResolver _comboResolver;
        private readonly FeverSystem _feverSystem;
        private readonly SmartBattleAI _ai;
        private readonly CombatConfig _config;
        private readonly IRandomProvider _rng;

        private int _turnIndex = -1;
        private int _lastLoggedRound;
        private int _turnsExecuted;
        private int _totalHeroDamage;
        private int _totalEnemyDamage;
        private int _combosTriggered;
        private int _feverBurstsTriggered;
        private int _bossBreaksTriggered;
        private bool _currentTurnSkipped;
        private bool _suppressFeverBadgeGain;

        public CombatSimulator(
            ComboResolver comboResolver,
            FeverSystem feverSystem,
            SmartBattleAI? ai = null,
            CombatConfig? config = null,
            IRandomProvider? rng = null)
        {
            _comboResolver = comboResolver ?? throw new ArgumentNullException(nameof(comboResolver));
            _feverSystem = feverSystem ?? throw new ArgumentNullException(nameof(feverSystem));
            _ai = ai ?? new SmartBattleAI();
            _config = config ?? new CombatConfig();
            _rng = rng ?? new SystemRandomProvider();
        }

        public IReadOnlyList<CombatUnitState> Heroes => _heroes;
        public IReadOnlyList<CombatUnitState> Enemies => _enemies;
        public IReadOnlyList<CombatEvent> Events => _events;
        public FeverSystem Fever => _feverSystem;
        public ComboResolver Combos => _comboResolver;
        public CombatConfig Config => _config;
        public BattleOutcome Outcome { get; private set; } = BattleOutcome.Ongoing;
        public int CurrentRound => _turnQueue.Count == 0 || _turnIndex < 0 ? 1 : (_turnIndex / _turnQueue.Count) + 1;
        public int CurrentTurnIndex => Math.Max(0, _turnIndex);
        public bool IsCurrentTurnSkipped => _currentTurnSkipped;

        public bool AdvanceIfTurnSkipped()
        {
            if (Outcome != BattleOutcome.Ongoing || !_currentTurnSkipped) return false;
            AdvanceTurn();
            return true;
        }

        public void StartBattle(IEnumerable<CombatUnitState> heroes, IEnumerable<CombatUnitState> enemies)
        {
            _heroes.Clear();
            _enemies.Clear();
            _turnQueue.Clear();
            _events.Clear();
            _feverSystem.Clear();

            _heroes.AddRange(heroes.OrderBy(h => (int)h.Position));
            // Bosses always sit at the back slots after escorts (matching BattleScreen.tsx:1915)
            _enemies.AddRange(enemies.OrderBy(m => m.MonsterType == MonsterType.Boss ? 1 : 0));

            for (int i = 0; i < _enemies.Count; i++)
            {
                if (_enemies[i].MonsterType == MonsterType.Boss)
                {
                    _enemies[i].Position = PositionSlot.Back;
                }
                else
                {
                    _enemies[i].Position = i < 2 ? PositionSlot.Front : PositionSlot.Back;
                }
            }

            _turnIndex = -1;
            _lastLoggedRound = 0;
            _turnsExecuted = 0;
            _totalHeroDamage = 0;
            _totalEnemyDamage = 0;
            _combosTriggered = 0;
            _feverBurstsTriggered = 0;
            _bossBreaksTriggered = 0;
            _currentTurnSkipped = false;
            Outcome = BattleOutcome.Ongoing;

            RebuildTurnQueue();

            Emit(CombatEventType.BattleStarted, message: $"전투 개시! 아군 {_heroes.Count}인 vs 적 {_enemies.Count}기");
            AdvanceTurn();
        }

        public CombatUnitState? GetCurrentActor()
        {
            if (Outcome != BattleOutcome.Ongoing || _turnQueue.Count == 0 || _turnIndex < 0)
            {
                return null;
            }

            var entry = _turnQueue[_turnIndex % _turnQueue.Count];
            return FindUnit(entry.Side, entry.UnitId);
        }

        public List<TurnTimelineEntry> GetUpcomingTimeline(int count = 6)
        {
            var timeline = new List<TurnTimelineEntry>();
            if (_turnQueue.Count == 0 || _turnIndex < 0 || count <= 0) return timeline;

            int offset = 0;
            int safety = _turnQueue.Count * Math.Max(2, count);
            while (timeline.Count < count && offset < safety)
            {
                var entry = _turnQueue[(_turnIndex + offset) % _turnQueue.Count];
                var unit = FindUnit(entry.Side, entry.UnitId);
                if (unit != null && (unit.IsAlive || unit.IsInDeathsDoor))
                {
                    timeline.Add(new TurnTimelineEntry
                    {
                        UnitId = unit.Id,
                        UnitName = unit.Name,
                        Side = unit.Side,
                        Position = unit.Position,
                        Spd = unit.BaseSpd,
                        IsAlive = unit.IsAlive,
                        IsCurrentTurn = offset == 0
                    });
                }
                offset++;
            }

            return timeline;
        }

        public List<(SkillDef Skill, ComboPreviewMatch Match)> GetReadyComboPreviewsForCurrentHero(int targetedEnemyIndex)
        {
            var actor = GetCurrentActor();
            if (actor == null || actor.Side != UnitSide.Hero) return new List<(SkillDef, ComboPreviewMatch)>();
            return _comboResolver.GetAllReadyComboPreviews(actor, _enemies, targetedEnemyIndex, s => GetEffectiveManaCost(actor, s));
        }

        public static int GetFloorDefenseConstantK(int floor) => floor <= 5 ? 300 : (floor <= 10 ? 500 : 800);

        public static double GetFloorManaMultiplier(int floor) => 1.0 + Math.Max(0, floor - 1) * 0.10;

        /// <summary>
        /// Canonical flee chance: locked (0) during Overcharge boss battles; otherwise clamped 0.15..0.85.
        /// </summary>
        public static double CalculateFleeChance(bool isOvercharged, MonsterType highestEnemyType, double avgHeroSpd, double avgEnemySpd, double avgHeroLuck, double avgEnemyLuck)
        {
            if (isOvercharged) return 0.0;
            double baseRate = highestEnemyType switch
            {
                MonsterType.Boss => 0.15,
                MonsterType.Elite => 0.30,
                _ => 0.45
            };
            double raw = baseRate + (avgHeroSpd - avgEnemySpd) * 0.02 + (avgHeroLuck - avgEnemyLuck) * 0.005;
            return Math.Clamp(raw, 0.15, 0.85);
        }

        public double GetCurrentFleeChance()
        {
            if (_config.IsOvercharged) return 0.0;
            var aliveHeroes = _heroes.Where(h => h.IsAlive).ToList();
            var aliveEnemies = _enemies.Where(e => e.IsAlive).ToList();
            if (aliveHeroes.Count == 0 || aliveEnemies.Count == 0) return 0.0;

            MonsterType highestType = MonsterType.Normal;
            for (int i = 0; i < aliveEnemies.Count; i++)
            {
                if (aliveEnemies[i].MonsterType == MonsterType.Boss) { highestType = MonsterType.Boss; break; }
                if (aliveEnemies[i].MonsterType == MonsterType.Elite) highestType = MonsterType.Elite;
            }

            double avgHeroSpd = aliveHeroes.Average(h => h.BaseSpd);
            double avgEnemySpd = aliveEnemies.Average(e => e.BaseSpd);
            double avgHeroLuck = aliveHeroes.Average(h => h.BaseLuck);
            double avgEnemyLuck = aliveEnemies.Average(e => e.BaseLuck);
            return CalculateFleeChance(_config.IsOvercharged, highestType, avgHeroSpd, avgEnemySpd, avgHeroLuck, avgEnemyLuck);
        }

        public bool TryFleeBattle()
        {
            if (Outcome != BattleOutcome.Ongoing || _config.IsOvercharged) return false;
            double chance = GetCurrentFleeChance();
            if (_rng.NextDouble() < chance)
            {
                Outcome = BattleOutcome.Fled;
                Emit(CombatEventType.FleeSucceeded, value: (int)Math.Round(chance * 100), message: $"도주 성공 ({Math.Round(chance * 100)}%)");
                Emit(CombatEventType.BattleEnded, value: 2, message: "전투 이탈");
                return true;
            }

            Emit(CombatEventType.FleeFailed, value: (int)Math.Round(chance * 100), message: "도주 실패! 적 즉시 반격");
            var counterEnemy = _enemies.Where(e => e.IsAlive).OrderByDescending(e => e.BaseSpd).FirstOrDefault();
            if (counterEnemy != null)
            {
                ExecuteMonsterOffensiveAction(counterEnemy, null, false);
                CheckBattleOutcome();
            }
            return false;
        }

        public int GetEffectiveManaCost(CombatUnitState hero, SkillDef skill)
        {
            if (skill == null || skill.IsBasicAttack || skill.ManaCost <= 0) return 0;
            double multiplier = GetFloorManaMultiplier(_config.DungeonFloor);
            int cost = Math.Max(1, (int)Math.Round(skill.ManaCost * multiplier));
            if (hero.SourceDefId == "calamity_mage")
            {
                cost = Math.Max(1, (int)Math.Round(cost * 0.70));
            }
            if (hero.EquippedWeaponType == LimboTales.Core.Squad.WeaponType.Staff)
            {
                cost = Math.Max(1, (int)Math.Round(cost * 0.95));
            }
            return cost;
        }

        /// <summary>
        /// Advances through one complete active turn using SmartBattleAI (hero or enemy).
        /// </summary>
        public bool ExecuteCurrentTurnWithAI()
        {
            if (Outcome != BattleOutcome.Ongoing) return false;

            var actor = GetCurrentActor();
            if (actor == null)
            {
                CheckBattleOutcome();
                return false;
            }

            if (_currentTurnSkipped)
            {
                AdvanceTurn();
                return true;
            }

            if (actor.Side == UnitSide.Hero)
            {
                var decision = _ai.ChooseHeroAction(actor, _heroes, _enemies, _comboResolver, _feverSystem, _config, GetEffectiveManaCost);
                return ExecuteHeroAction(actor, decision.Skill, decision.TargetIndex);
            }
            else
            {
                var decision = _ai.ChooseMonsterAction(actor, _enemies, _heroes, _config, _rng);
                return ExecuteMonsterAction(actor, decision.Skill);
            }
        }

        public BattleResultSummary RunToCompletionWithAI()
        {
            int guard = 0;
            while (Outcome == BattleOutcome.Ongoing && guard < _config.MaxTurnsGuard)
            {
                ExecuteCurrentTurnWithAI();
                guard++;
            }

            return BuildSummary();
        }

        public BattleResultSummary BuildSummary()
        {
            return new BattleResultSummary
            {
                Outcome = Outcome,
                TotalRounds = CurrentRound,
                TotalTurnsExecuted = _turnsExecuted,
                TotalDamageByHeroes = _totalHeroDamage,
                TotalDamageByEnemies = _totalEnemyDamage,
                CombosTriggered = _combosTriggered,
                FeverBurstsTriggered = _feverBurstsTriggered,
                BossBreaksTriggered = _bossBreaksTriggered,
                SurvivingHeroes = _heroes.Count(h => h.IsAlive),
                SurvivingEnemies = _enemies.Count(e => e.IsAlive)
            };
        }

        public bool ExecuteHeroAction(CombatUnitState hero, SkillDef skillInput, int targetedEnemyIndex)
        {
            if (Outcome != BattleOutcome.Ongoing) return false;
            var current = GetCurrentActor();
            if (current == null || current.Id != hero.Id) return false;
            if (!hero.IsAlive || hero.IsCrowdControlled || _currentTurnSkipped) return false;

            var skill = skillInput ?? SkillDef.CreateBasicAttack();
            int requiredMp = GetEffectiveManaCost(hero, skill);
            if (!skill.IsBasicAttack && hero.CurrentMp < requiredMp) return false;
            if (!skill.IsBasicAttack && skill.Cooldown > 0 && hero.GetCooldown(skill.Id) > 0) return false;

            if (skill.IsBasicAttack)
            {
                if (_config.BasicAttackMpGain > 0 && hero.CurrentMp < hero.MaxMp)
                {
                    hero.CurrentMp = Math.Min(hero.MaxMp, hero.CurrentMp + _config.BasicAttackMpGain);
                }
            }
            else
            {
                hero.CurrentMp -= requiredMp;
            }

            FeverSynergyResult? feverSynergy = null;
            bool isUltimate = !skill.IsBasicAttack && skill.IsSpecial;
            if (isUltimate && _feverSystem.IsReady)
            {
                feverSynergy = _feverSystem.ConsumeAndEvaluate(_heroes);
                if (feverSynergy != null)
                {
                    _feverBurstsTriggered++;
                    Emit(CombatEventType.FeverTriggered, hero.Id, skillId: skill.Id, value: (int)Math.Round(feverSynergy.PowerMult * 100),
                        message: $"🔥 [FEVER] {hero.Name} 【{feverSynergy.Name}】 발동! ({feverSynergy.Summary})");
                }
            }

            _suppressFeverBadgeGain = feverSynergy != null;
            try
            {
                Emit(CombatEventType.SkillExecuted, hero.Id, skillId: skill.Id, message: $"{hero.Name} [{skill.Name}] 시전");

                int totalDamageDealt = 0;
                if (skill.IsEnemyTargeting && !skill.IsFriendlyTargeting)
                {
                    totalDamageDealt = ExecuteHeroOffensiveSkill(hero, skill, targetedEnemyIndex, feverSynergy);
                }
                else
                {
                    ExecuteHeroFriendlySkill(hero, skill, feverSynergy);
                }

                if (isUltimate && feverSynergy != null)
                {
                    ApplyFeverPostEffects(feverSynergy, totalDamageDealt);
                }
            }
            finally
            {
                _suppressFeverBadgeGain = false;
            }

            UpdateHeroCooldownsAfterAction(hero, skill);
            _turnsExecuted++;

            if (!CheckBattleOutcome())
            {
                AdvanceTurn();
            }

            return true;
        }

        public bool ExecuteMonsterAction(CombatUnitState monster, SkillDef? selectedSkill = null)
        {
            if (Outcome != BattleOutcome.Ongoing) return false;
            var current = GetCurrentActor();
            if (current == null || current.Id != monster.Id) return false;
            if (!monster.IsAlive) return false;

            if (monster.IsGroggy)
            {
                monster.IsGroggy = false;
            }

            if (monster.IsCrowdControlled || _currentTurnSkipped)
            {
                if (monster.Charging != null)
                {
                    RestoreChargingLuck(monster);
                    monster.Charging = null;
                    monster.IsGroggy = true;
                }
                _turnsExecuted++;
                if (!CheckBattleOutcome()) AdvanceTurn();
                return true;
            }

            bool isReleasingCharge = false;
            if (monster.Charging != null)
            {
                selectedSkill = monster.Charging.Skill;
                RestoreChargingLuck(monster);
                monster.Charging = null;
                isReleasingCharge = true;
                Emit(CombatEventType.BossChargingReleased, monster.Id, skillId: selectedSkill.Id,
                    message: $"💥 {monster.Name} 차징 방출 [{selectedSkill.Name}]!");
            }

            if (selectedSkill != null && selectedSkill.IsCharge && !isReleasingCharge)
            {
                int breakGauge = selectedSkill.BreakGauge > 0
                    ? selectedSkill.BreakGauge
                    : Math.Max(100, (int)Math.Floor(monster.MaxHp * 0.25));
                double origLuck = monster.BaseLuck;
                monster.Charging = new ChargingState
                {
                    SkillName = selectedSkill.Name,
                    RemainingBreakDmg = breakGauge,
                    MaxBreakDmg = breakGauge,
                    Skill = selectedSkill,
                    OriginalLuck = origLuck
                };
                monster.BaseLuck = Math.Round(origLuck * 1.30);

                Emit(CombatEventType.BossChargingStarted, monster.Id, skillId: selectedSkill.Id, value: breakGauge,
                    message: $"⚠️ {monster.Name} [{selectedSkill.Name}] 차징 시작! (브레이크 요구치: {breakGauge})");

                if (_config.EnableCanonicalBossIntercept && monster.IsAlive && monster.Charging != null)
                {
                    var interceptor = _heroes
                        .Where(h => h.IsAlive)
                        .OrderByDescending(h => (h.ClassRole == CharacterClassRole.Gunner || h.ClassRole == CharacterClassRole.DealerPhy) ? 1 : 0)
                        .ThenByDescending(h => h.BaseSpd)
                        .FirstOrDefault();
                    if (interceptor != null)
                    {
                        int interceptDmg = Math.Max(15, (int)Math.Floor(interceptor.BaseAtk * 0.75));
                        int breakCut = Math.Max(40, (int)Math.Floor(breakGauge * 0.20));
                        monster.CurrentHp = Math.Max(0, monster.CurrentHp - interceptDmg);
                        _totalHeroDamage += interceptDmg;
                        monster.Charging.RemainingBreakDmg = Math.Max(0, monster.Charging.RemainingBreakDmg - breakCut);
                        AwardFeverBadge(FeverBadgeType.Assist);
                        Emit(CombatEventType.AssistTriggered, interceptor.Id, monster.Id, "boss_intercept", interceptDmg, breakCut,
                            isCrit: true, message: $"[차단 사격] {interceptor.Name} -{interceptDmg} (BREAK -{breakCut})");
                        if (!monster.IsAlive) OnUnitDied(monster);
                        else if (monster.Charging.RemainingBreakDmg <= 0) TriggerBossBreak(interceptor, monster);
                    }
                }

                _turnsExecuted++;
                if (!CheckBattleOutcome()) AdvanceTurn();
                return true;
            }

            if (selectedSkill != null && selectedSkill.EffectType == SkillEffectType.Heal)
            {
                ExecuteMonsterHeal(monster, selectedSkill);
            }
            else if (selectedSkill != null && selectedSkill.EffectType == SkillEffectType.Shield)
            {
                ExecuteMonsterShield(monster, selectedSkill);
            }
            else
            {
                ExecuteMonsterOffensiveAction(monster, selectedSkill, isReleasingCharge);
            }

            _turnsExecuted++;
            if (!CheckBattleOutcome())
            {
                AdvanceTurn();
            }

            return true;
        }

        private int ExecuteHeroOffensiveSkill(
            CombatUnitState hero,
            SkillDef skill,
            int targetedEnemyIndex,
            FeverSynergyResult? feverSynergy)
        {
            bool forceAoe = feverSynergy?.IsForceAoe == true;
            var targets = _comboResolver.ResolveActualTargets(skill, _enemies, targetedEnemyIndex, forceAoe);
            if (targets.Count == 0) return 0;

            var blind = StatusEffectHelper.FindActive(hero.StatusEffects, StatusEffectType.Blind);
            if (blind != null)
            {
                double missChance = Math.Max(0.15, (blind.Magnitude > 0 ? blind.Magnitude : 0.50) - (hero.BaseLuck * 0.003));
                if (_rng.NextDouble() < missChance)
                {
                    Emit(CombatEventType.ActionMissed, hero.Id, targets[0].Unit.Id, skill.Id, message: $"{hero.Name} 실명으로 공격 빗나감 (MISS)");
                    return 0;
                }
            }

            double powerMult = skill.IsBasicAttack ? 1.0 : (skill.Power > 0 ? skill.Power : 1.0);
            if (skill.IsSpecial && feverSynergy != null)
            {
                powerMult = Math.Round(powerMult * feverSynergy.PowerMult, 2);
            }

            // Elementalist passive: 원소 과부하 (3연속 마법 시전 시 다음 마법 +100%)
            if (hero.SourceDefId == "elementalist" && skill.MagicSchool == MagicSchool.Elemental)
            {
                if (hero.ConsecutiveMagicCasts >= 2)
                {
                    powerMult *= 2.0;
                    hero.ConsecutiveMagicCasts = 0;
                }
                else
                {
                    hero.ConsecutiveMagicCasts++;
                }
            }

            double finalAtk = ApplyAtkModifiers(hero.BaseAtk, hero.StatusEffects);
            double rawDmg = Math.Floor(finalAtk * powerMult);
            if (targets.Count > 1)
            {
                rawDmg = Math.Floor(rawDmg * 0.85);
            }

            var stealth = StatusEffectHelper.FindActive(hero.StatusEffects, StatusEffectType.Stealth);
            if (stealth != null)
            {
                double stealthBonus = stealth.Magnitude > 0 ? stealth.Magnitude : 0.70;
                rawDmg = Math.Floor(rawDmg * (1.0 + stealthBonus));
                hero.StatusEffects.Remove(stealth);
            }

            bool hasAliveFront = false;
            for (int i = 0; i < _enemies.Count; i++)
            {
                if (_enemies[i].IsAlive && ComboResolver.IsFrontEnemy(_enemies[i], i))
                {
                    hasAliveFront = true;
                    break;
                }
            }

            bool anyCrit = false;
            int totalDamage = 0;
            CombatUnitState? primaryHitTarget = null;

            for (int t = 0; t < targets.Count; t++)
            {
                var (target, targetIdx) = targets[t];
                if (!target.IsAlive) continue;

                // Hit & Evade check
                var hitBuff = StatusEffectHelper.FindActive(hero.StatusEffects, StatusEffectType.BuffHit);
                double hitBonus = hitBuff != null ? (hitBuff.Magnitude > 1 ? hitBuff.Magnitude : hitBuff.Magnitude * 100) : 0;
                double evadeBonus = Math.Min(70.0, target.BaseLuck * 0.3);
                double hitChance = Clamp(90.0 + (hero.BaseLuck * 0.2) + hitBonus - evadeBonus, 30.0, 99.0);
                if (_rng.NextDouble() * 100.0 > hitChance)
                {
                    Emit(CombatEventType.ActionEvaded, hero.Id, target.Id, skill.Id, message: $"{target.Name} 회피 (EVADE)");
                    continue;
                }

                bool isFront = ComboResolver.IsFrontEnemy(target, targetIdx);
                double targetRaw = rawDmg;

                // Magic school faction bonus
                if (skill.MagicSchool == MagicSchool.Holy && (target.Faction == MonsterFaction.Undead || target.Faction == MonsterFaction.Corrupted))
                {
                    targetRaw += Math.Max(1, Math.Floor(targetRaw * 0.20));
                }
                else if (skill.MagicSchool == MagicSchool.Dark && target.Faction == MonsterFaction.Beast)
                {
                    targetRaw += Math.Max(1, Math.Floor(targetRaw * 0.20));
                }

                // Position damage modifiers
                if (skill.PositionBonus == PositionSpecialization.Front && isFront)
                {
                    targetRaw = Math.Floor(targetRaw * 1.25);
                }
                else if (skill.PositionBonus == PositionSpecialization.Back && !isFront)
                {
                    targetRaw = Math.Floor(targetRaw * 1.20);
                }
                else if (!isFront && hasAliveFront && skill.PositionBonus != PositionSpecialization.Any)
                {
                    targetRaw = Math.Max(1, Math.Floor(targetRaw * 0.75));
                }

                // Assassin special execution bonus (target HP <= 50% -> 1.5x)
                if (skill.Id == "assassin_execution" && (double)target.CurrentHp / Math.Max(1, target.MaxHp) <= 0.50)
                {
                    targetRaw = Math.Floor(targetRaw * 1.50);
                }

                // Dagger weapon trait (암습): faster than target on basic attack -> up to +20% dmg
                if (skill.IsBasicAttack && hero.EquippedWeaponType == LimboTales.Core.Squad.WeaponType.Dagger && hero.BaseSpd > target.BaseSpd)
                {
                    double ambMult = 1.0 + Math.Min(0.20, (hero.BaseSpd - target.BaseSpd) * 0.02);
                    targetRaw = Math.Floor(targetRaw * ambMult);
                }

                double critChance = GetCritChance(hero, skill, !isFront, feverSynergy);
                if (skill.IsBasicAttack && hero.EquippedWeaponType == LimboTales.Core.Squad.WeaponType.Bow)
                {
                    critChance += 5.0;
                }
                bool isCrit = _rng.NextDouble() * 100.0 < critChance;
                if (isCrit) anyCrit = true;

                double critMult = 1.5 + hero.CritDamageBonus + (feverSynergy?.CritDamageBonus ?? 0)
                    + (skill.IsBasicAttack && hero.EquippedWeaponType == LimboTales.Core.Squad.WeaponType.Bow ? 0.05 : 0.0);
                double piercePct = hero.BasePiercePct + skill.PiercePct + (skill.MagicSchool == MagicSchool.Dark ? 20.0 : 0.0);
                if (skill.IsSpecial && feverSynergy != null)
                {
                    piercePct += feverSynergy.ArmorPenetration * 100.0;
                }
                piercePct = Clamp(piercePct, 0.0, 100.0);

                double effectiveShieldBreak = hero.ShieldBreakMult
                    + (skill.IsBasicAttack && hero.EquippedWeaponType == LimboTales.Core.Squad.WeaponType.Spear ? 0.50 : 0.0);
                double weaponTrueDmgRate = Math.Min(0.50, Math.Max(0, hero.WeaponEnhanceLevel) * 0.01);
                var dmgRes = CalculateDamage(targetRaw, target.BaseDef, target.StatusEffects, isCrit, critMult, piercePct, effectiveShieldBreak, target.IsGroggy, weaponTrueDmgRate);
                target.CurrentHp = Math.Max(0, target.CurrentHp - dmgRes.ActualDamage);
                totalDamage += dmgRes.ActualDamage;
                _totalHeroDamage += dmgRes.ActualDamage;
                primaryHitTarget ??= target;

                Emit(CombatEventType.DamageDealt, hero.Id, target.Id, skill.Id, dmgRes.ActualDamage, dmgRes.AbsorbedByShield,
                    isCrit, dmgRes.IsBlock, message: $"{hero.Name} -> {target.Name} -{dmgRes.ActualDamage}");

                // Sword (베기) & Gun (연사) basic-attack weapon traits
                if (skill.IsBasicAttack && target.IsAlive)
                {
                    if (hero.EquippedWeaponType == LimboTales.Core.Squad.WeaponType.Sword)
                    {
                        double bleedMag = _config.EnableCanonicalBattleProcs ? 0.08 : 0.05;
                        StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState
                        {
                            Type = StatusEffectType.Bleed,
                            TurnsLeft = 1,
                            TotalTurns = 1,
                            Magnitude = bleedMag,
                            Source = "베기"
                        });
                        Emit(CombatEventType.StatusApplied, hero.Id, target.Id, skill.Id, statusType: StatusEffectType.Bleed,
                            message: $"{hero.Name} [베기] -> {target.Name} 출혈 1턴");
                    }
                    else if (hero.EquippedWeaponType == LimboTales.Core.Squad.WeaponType.Gun)
                    {
                        double burstChance = _config.EnableCanonicalBattleProcs
                            ? Clamp(15.0 + Math.Min(30.0, hero.BaseLuck * 0.5), 15.0, 45.0)
                            : Clamp(15.0 + hero.BaseLuck * 0.25, 15.0, 65.0);
                        if (_rng.NextDouble() * 100.0 < burstChance)
                        {
                            double burstRaw = Math.Max(1, Math.Floor(hero.BaseAtk * 0.45));
                            var burstDmg = CalculateDamage(burstRaw, target.BaseDef, target.StatusEffects, false, 1.5, piercePct, hero.ShieldBreakMult, target.IsGroggy, weaponTrueDmgRate);
                            target.CurrentHp = Math.Max(0, target.CurrentHp - burstDmg.ActualDamage);
                            totalDamage += burstDmg.ActualDamage;
                            _totalHeroDamage += burstDmg.ActualDamage;
                            Emit(CombatEventType.DamageDealt, hero.Id, target.Id, skill.Id, burstDmg.ActualDamage, burstDmg.AbsorbedByShield,
                                false, burstDmg.IsBlock, message: $"{hero.Name} [연사 추가 사격] -> {target.Name} -{burstDmg.ActualDamage}");
                        }
                    }
                }

                // Canonical 25% equipment enchant magic proc
                if (_config.EnableCanonicalBattleProcs && hero.HasEnchantedWeapon && target.IsAlive && _rng.NextDouble() < 0.25)
                {
                    int procDmg = Math.Max(1, (int)Math.Floor(hero.BaseAtk * 0.55));
                    target.CurrentHp = Math.Max(0, target.CurrentHp - procDmg);
                    totalDamage += procDmg;
                    _totalHeroDamage += procDmg;
                    Emit(CombatEventType.AssistTriggered, hero.Id, target.Id, "enchant_proc", procDmg,
                        message: $"[인챈트 발동] {hero.Name} 마력 추가타 -{procDmg}");
                }

                // Detonate combo if active
                var comboRes = _comboResolver.TryExecuteCombo(hero, target, _enemies, skill, dmgRes.ActualDamage, _events, CurrentRound, CurrentTurnIndex, _heroes);
                if (comboRes.Triggered)
                {
                    _combosTriggered++;
                    totalDamage += comboRes.ExtraDamage + comboRes.SplashDamagePerOther * Math.Max(0, _enemies.Count(e => e.Id != target.Id && e.IsAlive));
                    _totalHeroDamage += comboRes.ExtraDamage;
                    AwardFeverBadge(FeverBadgeType.Extra);
                }

                // Apply skill status effects & elemental school bonuses
                if (target.IsAlive)
                {
                    ApplyHeroSkillStatuses(hero, skill, target);
                }

                // Boss Charging Break check
                if (target.Charging != null && target.IsAlive)
                {
                    int gaugeHit = Math.Max(1, (int)Math.Floor((dmgRes.ActualDamage + (comboRes.Triggered ? comboRes.ExtraDamage : 0)) * 0.50));
                    target.Charging.RemainingBreakDmg -= gaugeHit;
                    bool hasCc = target.IsCrowdControlled;
                    if (hasCc || target.Charging.RemainingBreakDmg <= 0)
                    {
                        TriggerBossBreak(hero, target);
                    }
                }

                // Clean up dead enemies & check boss phase 2 enrage
                for (int e = 0; e < _enemies.Count; e++)
                {
                    if (!_enemies[e].IsAlive)
                    {
                        OnUnitDied(_enemies[e]);
                    }
                    else
                    {
                        CheckPhase2Enrage(_enemies[e]);
                    }
                }
            }

            if (anyCrit)
            {
                AwardFeverBadge(FeverBadgeType.Crit);

                bool weaknessAssistFired = false;
                if (_config.EnableCanonicalBattleProcs && primaryHitTarget != null && primaryHitTarget.IsAlive && _rng.NextDouble() < 0.70)
                {
                    var assistant = _heroes
                        .Where(h => h.IsAlive && h.Id != hero.Id)
                        .OrderByDescending(h => h.BaseAtk)
                        .FirstOrDefault();
                    if (assistant != null)
                    {
                        weaknessAssistFired = true;
                        ExecuteWeaknessAssist(assistant, primaryHitTarget);
                    }
                }

                // Assassin passive: 치명적 본능 (30% + luck*0.25 follow-up strike)
                if (!weaknessAssistFired && hero.SourceDefId == "assassin" && primaryHitTarget != null && primaryHitTarget.IsAlive)
                {
                    double followRate = Clamp(30.0 + hero.BaseLuck * 0.25, 30.0, 80.0);
                    if (_rng.NextDouble() * 100.0 < followRate)
                    {
                        ExecuteAssassinFollowUp(hero, primaryHitTarget);
                    }
                }
            }

            // Position bonuses after hitting
            if (skill.PositionBonus == PositionSpecialization.Front && hero.Position == PositionSlot.Front && totalDamage > 0)
            {
                int shieldAmt = Math.Max(1, (int)Math.Floor(totalDamage * 0.25));
                StatusEffectHelper.ApplyStatusEffect(hero.StatusEffects, new StatusEffectState
                {
                    Type = StatusEffectType.Shield,
                    TurnsLeft = 2,
                    TotalTurns = 2,
                    Magnitude = shieldAmt,
                    Source = "전열 연계"
                });
                Emit(CombatEventType.ShieldApplied, hero.Id, hero.Id, skill.Id, shieldAmt, message: $"{hero.Name} 전열 방벽 +{shieldAmt}");
            }
            else if (skill.PositionBonus == PositionSpecialization.Back && hero.Position == PositionSlot.Back && !skill.IsBasicAttack)
            {
                int cost = GetEffectiveManaCost(hero, skill);
                int refund = Math.Max(1, (int)Math.Floor(cost * 0.35));
                hero.CurrentMp = Math.Min(hero.MaxMp, hero.CurrentMp + refund);
            }

            return totalDamage;
        }

        private void ExecuteWeaknessAssist(CombatUnitState assistant, CombatUnitState target)
        {
            double mult = assistant.ClassRole switch
            {
                CharacterClassRole.Tank => 0.75,
                CharacterClassRole.DealerPhy => 1.20,
                CharacterClassRole.DealerMag => 0.90,
                CharacterClassRole.Healer => 0.65,
                CharacterClassRole.Berserker => 1.30,
                CharacterClassRole.Gunner => 1.10,
                _ => 0.90
            };
            double raw = Math.Max(1, Math.Floor(assistant.BaseAtk * mult));
            var dmg = CalculateDamage(raw, target.BaseDef, target.StatusEffects, true, 1.5, 0, assistant.ShieldBreakMult, target.IsGroggy);
            target.CurrentHp = Math.Max(0, target.CurrentHp - dmg.ActualDamage);
            _totalHeroDamage += dmg.ActualDamage;
            AwardFeverBadge(FeverBadgeType.Assist);

            Emit(CombatEventType.AssistTriggered, assistant.Id, target.Id, "weakness_assist", dmg.ActualDamage, isCrit: true,
                message: $"[약점 추격] {assistant.Name} -{dmg.ActualDamage}");

            if (assistant.ClassRole == CharacterClassRole.Tank)
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    var h = _heroes[i];
                    if (h.IsAlive) h.CurrentHp = Math.Min(h.MaxHp, h.CurrentHp + Math.Max(1, (int)Math.Floor(h.MaxHp * 0.06)));
                }
            }
            else if (assistant.ClassRole == CharacterClassRole.DealerMag)
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    var h = _heroes[i];
                    if (h.IsAlive) h.CurrentMp = Math.Min(h.MaxMp, h.CurrentMp + 8);
                }
            }
            else if (assistant.ClassRole == CharacterClassRole.Healer)
            {
                var lowest = _heroes.Where(h => h.IsAlive).OrderBy(h => (double)h.CurrentHp / Math.Max(1, h.MaxHp)).FirstOrDefault();
                if (lowest != null) lowest.CurrentHp = Math.Min(lowest.MaxHp, lowest.CurrentHp + Math.Max(1, (int)Math.Floor(lowest.MaxHp * 0.25)));
            }
            else if (target.IsAlive && !CheckMonsterResist(target))
            {
                if (assistant.ClassRole == CharacterClassRole.DealerPhy)
                    StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState { Type = StatusEffectType.Bleed, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.07, Source = "약점 추격" });
                else if (assistant.ClassRole == CharacterClassRole.Berserker)
                    StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState { Type = StatusEffectType.DebuffAtk, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.25, Source = "약점 추격" });
                else if (assistant.ClassRole == CharacterClassRole.Gunner)
                    StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState { Type = StatusEffectType.DebuffDef, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.30, Source = "약점 추격" });
            }

            if (target.IsAlive) CheckPhase2Enrage(target);
            else OnUnitDied(target);
        }

        private void ExecuteAssassinFollowUp(CombatUnitState assassin, CombatUnitState target)
        {
            double followRaw = Math.Max(1, Math.Floor(assassin.BaseAtk * 0.80));
            bool isCrit = _rng.NextDouble() * 100.0 < GetCritChance(assassin, null, false, null);
            var dmg = CalculateDamage(followRaw, target.BaseDef, target.StatusEffects, isCrit, 1.5, 0, 1.0, target.IsGroggy);
            target.CurrentHp = Math.Max(0, target.CurrentHp - dmg.ActualDamage);
            _totalHeroDamage += dmg.ActualDamage;
            AwardFeverBadge(FeverBadgeType.Assist);

            Emit(CombatEventType.AssistTriggered, assassin.Id, target.Id, "assassin_instinct", dmg.ActualDamage, isCrit: isCrit,
                message: $"🗡️ [치명적 본능] {assassin.Name} 추가 연격 -{dmg.ActualDamage}");

            if (target.IsAlive && _rng.NextDouble() < 0.35 && !CheckMonsterResist(target))
            {
                StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState
                {
                    Type = StatusEffectType.Bleed,
                    TurnsLeft = 2,
                    TotalTurns = 2,
                    Magnitude = 0.07,
                    Source = "치명적 본능"
                });
            }

            if (target.IsAlive) CheckPhase2Enrage(target);
            else OnUnitDied(target);
        }

        private void TriggerBossBreak(CombatUnitState breaker, CombatUnitState target)
        {
            RestoreChargingLuck(target);
            target.Charging = null;
            target.IsGroggy = true;
            _bossBreaksTriggered++;
            AwardFeverBadge(FeverBadgeType.Break);

            Emit(CombatEventType.BossChargingBroken, breaker.Id, target.Id, value: 0,
                message: $"💥 [차징 붕괴!] {breaker.Name}이(가) {target.Name}의 차징을 파쇄! (1턴 그로기)");

            // All-out pursuit (총공격 추격타)
            var livingHeroes = _heroes.Where(h => h.IsAlive).ToList();
            if (livingHeroes.Count > 0 && target.IsAlive)
            {
                double avgAtk = livingHeroes.Average(h => h.BaseAtk);
                int pursuitDmg = Math.Max(25, (int)Math.Floor(avgAtk * 1.5 * (1.0 + livingHeroes.Count * 0.15)));
                target.CurrentHp = Math.Max(0, target.CurrentHp - pursuitDmg);
                _totalHeroDamage += pursuitDmg;
                Emit(CombatEventType.DamageDealt, breaker.Id, target.Id, "all_out_pursuit", pursuitDmg, isCrit: true,
                    message: $"👑 [총공격 추격타] {target.Name} -{pursuitDmg}");

                if (!target.IsAlive) OnUnitDied(target);
                else CheckPhase2Enrage(target);
            }
        }

        private void ExecuteHeroFriendlySkill(CombatUnitState hero, SkillDef skill, FeverSynergyResult? feverSynergy)
        {
            double ultMult = (skill.IsSpecial && feverSynergy != null) ? feverSynergy.PowerMult : 1.0;
            bool isReviveSkill = skill.Description.Contains("부활") || skill.Description.Contains("소생") || skill.Id.Contains("revive");

            var targets = new List<CombatUnitState>();
            if (skill.TargetType == TargetType.AllAllies)
            {
                targets.AddRange(isReviveSkill
                    ? _heroes
                    : _heroes.Where(h => h.IsAlive || (skill.EffectType == SkillEffectType.Heal && h.IsInDeathsDoor && !h.IsPermanentlyDead)));
            }
            else if (skill.TargetType == TargetType.SingleAlly)
            {
                var candidate = (isReviveSkill || skill.EffectType == SkillEffectType.Heal)
                    ? (_heroes.FirstOrDefault(h => h.IsInDeathsDoor && !h.IsPermanentlyDead)
                       ?? _heroes.Where(h => h.IsAlive).OrderBy(h => (double)h.CurrentHp / Math.Max(1, h.MaxHp)).FirstOrDefault())
                    : _heroes.Where(h => h.IsAlive).OrderBy(h => (double)h.CurrentHp / Math.Max(1, h.MaxHp)).FirstOrDefault();
                targets.Add(candidate ?? hero);
            }
            else
            {
                targets.Add(hero);
            }

            if (skill.EffectType == SkillEffectType.Heal)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    var ally = targets[i];
                    bool canRescueDeathsDoor = ally.IsInDeathsDoor && !ally.IsPermanentlyDead;
                    if (!ally.IsAlive && !isReviveSkill && !canRescueDeathsDoor) continue;

                    if ((!ally.IsAlive && (isReviveSkill || canRescueDeathsDoor)) && !ally.IsPermanentlyDead)
                    {
                        int revHp = canRescueDeathsDoor
                            ? Math.Max(1, (int)Math.Floor(ally.MaxHp * Math.Min(0.65, skill.Power * 0.5) * ultMult))
                            : Math.Max(1, (int)Math.Floor(ally.MaxHp * 0.50 * ultMult));
                        ally.CurrentHp = revHp;
                        ally.DeathCountdown = null;
                        ally.IsDead = false;
                        ally.StatusEffects.Clear();
                        Emit(CombatEventType.HeroRevived, hero.Id, ally.Id, skill.Id, revHp, message: $"{ally.Name} {(canRescueDeathsDoor ? "사경 생환" : "부활")} +{revHp}");
                    }
                    else
                    {
                        int healAmt = skill.Power <= 1.0
                            ? Math.Max(1, (int)Math.Floor(ally.MaxHp * skill.Power * ultMult))
                            : Math.Max(1, (int)Math.Floor(hero.BaseAtk * (skill.Power * 0.5 * ultMult) + ally.MaxHp * 0.15));
                        ally.CurrentHp = Math.Min(ally.MaxHp, ally.CurrentHp + healAmt);

                        if (skill.Description.Contains("면역") || skill.Description.Contains("정화"))
                        {
                            StatusEffectHelper.RemoveAllHarmful(ally.StatusEffects);
                            int immTurns = skill.StatusDuration > 0 ? skill.StatusDuration : 2;
                            StatusEffectHelper.ApplyStatusEffect(ally.StatusEffects, new StatusEffectState
                            {
                                Type = StatusEffectType.Immunity,
                                TurnsLeft = immTurns,
                                TotalTurns = immTurns,
                                Magnitude = 1.0,
                                Source = skill.Name
                            });
                        }

                        Emit(CombatEventType.HealApplied, hero.Id, ally.Id, skill.Id, healAmt, message: $"{ally.Name} 치유 +{healAmt}");
                    }
                }
                AwardFeverBadge(FeverBadgeType.Heal);
            }
            else if (skill.EffectType == SkillEffectType.Shield)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    var ally = targets[i];
                    int shieldAmt = skill.Power <= 1.0
                        ? Math.Max(1, (int)Math.Floor(ally.MaxHp * skill.Power * ultMult))
                        : Math.Max(1, (int)Math.Floor(hero.BaseAtk * skill.Power * ultMult));
                    int dur = skill.StatusDuration > 0 ? skill.StatusDuration : 2;
                    StatusEffectHelper.ApplyStatusEffect(ally.StatusEffects, new StatusEffectState
                    {
                        Type = StatusEffectType.Shield,
                        TurnsLeft = dur,
                        TotalTurns = dur,
                        Magnitude = shieldAmt,
                        Source = skill.Name
                    });
                    Emit(CombatEventType.ShieldApplied, hero.Id, ally.Id, skill.Id, shieldAmt, message: $"{ally.Name} 보호막 +{shieldAmt}");
                }
                AwardFeverBadge(FeverBadgeType.Guard);
            }
        }

        private void ApplyFeverPostEffects(FeverSynergyResult fever, int totalDamageDealt)
        {
            if (fever.ReviveFallen)
            {
                int revived = 0;
                for (int i = 0; i < _heroes.Count; i++)
                {
                    var ally = _heroes[i];
                    if ((ally.CurrentHp <= 0 || ally.IsInDeathsDoor) && !ally.IsPermanentlyDead && (!fever.ReviveSingle || revived < 1))
                    {
                        revived++;
                        int revHp = Math.Max(1, (int)Math.Floor(ally.MaxHp * (fever.ReviveHpPct > 0 ? fever.ReviveHpPct : 0.30)));
                        ally.CurrentHp = revHp;
                        ally.DeathCountdown = null;
                        ally.IsDead = false;
                        ally.StatusEffects.Clear();
                        Emit(CombatEventType.HeroRevived, string.Empty, ally.Id, fever.Id, revHp, message: $"[FEVER] {ally.Name} 부활 +{revHp}");
                    }
                }
            }

            if (fever.PartyFullHeal || fever.PartyHealPct > 0)
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    var ally = _heroes[i];
                    if (!ally.IsAlive) continue;
                    int heal = fever.PartyFullHeal ? (ally.MaxHp - ally.CurrentHp) : Math.Max(1, (int)Math.Floor(ally.MaxHp * fever.PartyHealPct));
                    ally.CurrentHp = Math.Min(ally.MaxHp, ally.CurrentHp + heal);
                }
            }

            if (fever.PartyShieldPct > 0)
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    var ally = _heroes[i];
                    if (!ally.IsAlive) continue;
                    int sh = Math.Max(1, (int)Math.Floor(ally.MaxHp * fever.PartyShieldPct));
                    StatusEffectHelper.ApplyStatusEffect(ally.StatusEffects, new StatusEffectState
                    {
                        Type = StatusEffectType.Shield,
                        TurnsLeft = 3,
                        TotalTurns = 3,
                        Magnitude = sh,
                        Source = $"FEVER:{fever.Name}"
                    });
                }
            }

            if (fever.CleanseDebuffs)
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    if (_heroes[i].IsAlive) StatusEffectHelper.RemoveAllHarmful(_heroes[i].StatusEffects);
                }
            }

            if (fever.ImmunityTurns > 0)
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    if (!_heroes[i].IsAlive) continue;
                    StatusEffectHelper.ApplyStatusEffect(_heroes[i].StatusEffects, new StatusEffectState
                    {
                        Type = StatusEffectType.Immunity,
                        TurnsLeft = fever.ImmunityTurns,
                        TotalTurns = fever.ImmunityTurns,
                        Magnitude = 1,
                        Source = fever.Name
                    });
                }
            }

            if (fever.RiposteTurns > 0)
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    if (!_heroes[i].IsAlive) continue;
                    StatusEffectHelper.ApplyStatusEffect(_heroes[i].StatusEffects, new StatusEffectState
                    {
                        Type = StatusEffectType.Riposte,
                        TurnsLeft = fever.RiposteTurns,
                        TotalTurns = fever.RiposteTurns,
                        Magnitude = 0.60,
                        Source = fever.Name
                    });
                }
            }

            if (fever.StunTurns > 0)
            {
                for (int i = 0; i < _enemies.Count; i++)
                {
                    if (!_enemies[i].IsAlive) continue;
                    StatusEffectHelper.ApplyStatusEffect(_enemies[i].StatusEffects, new StatusEffectState
                    {
                        Type = StatusEffectType.Stun,
                        TurnsLeft = fever.StunTurns,
                        TotalTurns = fever.StunTurns,
                        Magnitude = 1,
                        Source = fever.Name
                    });
                }
            }

            if (fever.RechargePartyMp || fever.RechargePartyMpPct > 0)
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    var ally = _heroes[i];
                    if (!ally.IsAlive) continue;
                    int mpAmt = fever.RechargePartyMp ? ally.MaxMp : Math.Max(1, (int)Math.Floor(ally.MaxMp * fever.RechargePartyMpPct));
                    ally.CurrentMp = Math.Min(ally.MaxMp, ally.CurrentMp + mpAmt);
                }
            }

            if (fever.LifestealPct > 0 && totalDamageDealt > 0)
            {
                var living = _heroes.Where(h => h.IsAlive).ToList();
                if (living.Count > 0)
                {
                    int perHero = Math.Max(1, (int)Math.Floor((totalDamageDealt * fever.LifestealPct) / living.Count));
                    for (int i = 0; i < living.Count; i++)
                    {
                        living[i].CurrentHp = Math.Min(living[i].MaxHp, living[i].CurrentHp + perHero);
                    }
                }
            }
        }

        private void ExecuteMonsterHeal(CombatUnitState monster, SkillDef skill)
        {
            var lowest = _enemies.Where(e => e.IsAlive).OrderBy(e => (double)e.CurrentHp / Math.Max(1, e.MaxHp)).FirstOrDefault() ?? monster;
            double safePower = skill.Power > 0.5 ? 0.28 : (skill.Power > 0 ? skill.Power : 0.25);
            int healAmt = Math.Max(1, (int)Math.Floor(lowest.MaxHp * safePower));
            lowest.CurrentHp = Math.Min(lowest.MaxHp, lowest.CurrentHp + healAmt);
            Emit(CombatEventType.HealApplied, monster.Id, lowest.Id, skill.Id, healAmt, message: $"{monster.Name} -> {lowest.Name} +{healAmt}");
        }

        private void ExecuteMonsterShield(CombatUnitState monster, SkillDef skill)
        {
            int shieldAmt = Math.Max(1, (int)Math.Floor(monster.MaxHp * (skill.Power > 0 ? skill.Power : 0.30)));
            int dur = skill.StatusDuration > 0 ? skill.StatusDuration : 2;
            StatusEffectHelper.ApplyStatusEffect(monster.StatusEffects, new StatusEffectState
            {
                Type = StatusEffectType.Shield,
                TurnsLeft = dur,
                TotalTurns = dur,
                Magnitude = shieldAmt,
                Source = monster.Name
            });
            Emit(CombatEventType.ShieldApplied, monster.Id, monster.Id, skill.Id, shieldAmt, message: $"{monster.Name} 보호막 +{shieldAmt}");
        }

        private void ExecuteMonsterOffensiveAction(CombatUnitState monster, SkillDef? skill, bool isReleasingCharge)
        {
            var aliveHeroes = _heroes.Where(h => h.IsAlive).ToList();
            if (aliveHeroes.Count == 0) return;

            bool isAoE = skill != null && (skill.TargetType == TargetType.AllEnemies || skill.Description.Contains("전체") || skill.Description.Contains("광역"));
            var targets = isAoE ? aliveHeroes : new List<CombatUnitState> { SelectWeightedHeroTarget(aliveHeroes) };

            double atk = ApplyAtkModifiers(monster.BaseAtk, monster.StatusEffects);
            bool hasPaladinAlive = _heroes.Any(h => h.IsAlive && h.SourceDefId == "paladin");

            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (!target.IsAlive) continue;

                var blind = StatusEffectHelper.FindActive(monster.StatusEffects, StatusEffectType.Blind);
                if (blind != null && _rng.NextDouble() < (blind.Magnitude > 0 ? blind.Magnitude : 0.50))
                {
                    Emit(CombatEventType.ActionMissed, monster.Id, target.Id, skill?.Id ?? "basic", message: $"{monster.Name} 공격 빗나감");
                    continue;
                }

                var riposte = StatusEffectHelper.FindActive(target.StatusEffects, StatusEffectType.Riposte);
                double evadeBonus = (riposte != null ? riposte.Magnitude : 0.0) * 100.0;
                double heroEvade = Math.Min(70.0, (target.BaseLuck * 0.3) + evadeBonus);
                double hitChance = Clamp(90.0 + (monster.BaseLuck * 0.2) - heroEvade, 30.0, 99.0);
                if (_rng.NextDouble() * 100.0 > hitChance)
                {
                    AwardFeverBadge(FeverBadgeType.Evade);
                    Emit(CombatEventType.ActionEvaded, monster.Id, target.Id, skill?.Id ?? "basic", message: $"{target.Name} 회피");
                    if (riposte != null) TriggerRiposteCounter(target, monster);
                    continue;
                }

                double rawDmg = skill != null && skill.Power > 0 ? Math.Floor(atk * skill.Power) : atk;
                if (target.Position == PositionSlot.Front) rawDmg = Math.Max(1, Math.Floor(rawDmg * 0.90));

                // Frontline Guard intervention when Back ally is struck
                CombatUnitState? guardHero = null;
                double guardSharedRaw = 0;
                if (target.Position == PositionSlot.Back && _config.FrontlineGuardChance > 0)
                {
                    var frontTank = _heroes.FirstOrDefault(h => h.IsAlive && h.Position == PositionSlot.Front && h.Id != target.Id);
                    if (frontTank != null && _rng.NextDouble() < _config.FrontlineGuardChance)
                    {
                        guardSharedRaw = Math.Max(1, Math.Floor(rawDmg * 0.50));
                        rawDmg = Math.Max(1, rawDmg - guardSharedRaw);
                        guardHero = frontTank;
                        AwardFeverBadge(FeverBadgeType.Guard);
                    }
                }

                double dmgRed = hasPaladinAlive ? 0.15 : 0.0;
                if (dmgRed > 0) rawDmg = Math.Max(1, Math.Floor(rawDmg * (1.0 - Math.Min(0.75, dmgRed))));

                bool isCrit = isReleasingCharge || (_rng.NextDouble() * 100.0 < GetCritChance(monster, null, false, null));
                double critMult = isReleasingCharge ? 2.0 : 1.5;
                double rawSkillPierce = skill?.PiercePct ?? 0;
                double piercePct = (rawSkillPierce > 0 && rawSkillPierce <= 1.0 ? rawSkillPierce * 100.0 : rawSkillPierce) + (monster.BasePiercePct <= 1.0 ? monster.BasePiercePct * 100.0 : monster.BasePiercePct);
                if (isReleasingCharge) piercePct = Math.Min(100.0, piercePct + 50.0);

                var calc = CalculateDamage(rawDmg, target.BaseDef, target.StatusEffects, isCrit, critMult, piercePct, monster.ShieldBreakMult, false);
                target.CurrentHp = Math.Max(0, target.CurrentHp - calc.ActualDamage);
                _totalEnemyDamage += calc.ActualDamage;

                if (calc.IsBlock) AwardFeverBadge(FeverBadgeType.Guard);

                Emit(CombatEventType.DamageDealt, monster.Id, target.Id, skill?.Id ?? "basic", calc.ActualDamage, calc.AbsorbedByShield,
                    isCrit, calc.IsBlock, message: $"{monster.Name} -> {target.Name} -{calc.ActualDamage}");

                double rawDrain = skill?.DrainPct ?? monster.BaseDrainPct;
                if (rawDrain == 0 && skill?.EffectType == SkillEffectType.Drain) rawDrain = 0.50;
                double drainPct = rawDrain <= 1.0 ? rawDrain * 100.0 : rawDrain;
                if (monster.IsAlive && drainPct > 0 && calc.ActualDamage > 0)
                {
                    int heal = Math.Max(1, (int)Math.Floor(calc.ActualDamage * (drainPct / 100.0)));
                    monster.CurrentHp = Math.Min(monster.MaxHp, monster.CurrentHp + heal);
                }

                if (guardHero != null && guardSharedRaw > 0 && guardHero.IsAlive)
                {
                    double guardAdj = dmgRed > 0 ? Math.Max(1, Math.Floor(guardSharedRaw * (1.0 - Math.Min(0.75, dmgRed)))) : guardSharedRaw;
                    var guardCalc = CalculateDamage(guardAdj, guardHero.BaseDef, guardHero.StatusEffects, isCrit, critMult, piercePct, monster.ShieldBreakMult, false);
                    guardHero.CurrentHp = Math.Max(0, guardHero.CurrentHp - guardCalc.ActualDamage);
                    _totalEnemyDamage += guardCalc.ActualDamage;
                    Emit(CombatEventType.DamageDealt, monster.Id, guardHero.Id, "frontline_guard", guardCalc.ActualDamage,
                        message: $"🛡️ {guardHero.Name} 수호 엄호 피해 -{guardCalc.ActualDamage}");
                    if (guardHero.CurrentHp <= 0) EnterDeathsDoor(guardHero);
                }

                if (target.CurrentHp <= 0)
                {
                    EnterDeathsDoor(target);
                }
                else
                {
                    if (_config.EnableEnemyStatusCombos && calc.ActualDamage > 0)
                    {
                        var ec = _comboResolver.TryExecuteEnemyStatusCombo(monster, target, _heroes, calc.ActualDamage, _rng, _events, CurrentRound, CurrentTurnIndex);
                        if (ec.Triggered)
                        {
                            _totalEnemyDamage += ec.ExtraDamage;
                            if (target.CurrentHp <= 0)
                            {
                                EnterDeathsDoor(target);
                                continue;
                            }
                        }
                    }
                    if (skill != null) ApplyMonsterSkillStatuses(monster, skill, target);
                    if (riposte != null && monster.IsAlive) TriggerRiposteCounter(target, monster);
                }
            }
        }

        private void TriggerRiposteCounter(CombatUnitState hero, CombatUnitState monster)
        {
            AwardFeverBadge(FeverBadgeType.Counter);
            int counterDmg = Math.Max(1, (int)Math.Floor(hero.BaseAtk * 1.30));
            monster.CurrentHp = Math.Max(0, monster.CurrentHp - counterDmg);
            _totalHeroDamage += counterDmg;
            Emit(CombatEventType.DamageDealt, hero.Id, monster.Id, "riposte", counterDmg, isCrit: true, message: $"⚔️ {hero.Name} 환영 반격 -{counterDmg}");
            if (!monster.IsAlive) OnUnitDied(monster);
            else CheckPhase2Enrage(monster);
        }

        public DamageCalculationResult CalculateDamage(
            double rawDmg,
            int baseDef,
            IReadOnlyList<StatusEffectState> statusEffects,
            bool isCrit,
            double critMultiplier = 1.5,
            double piercePct = 0.0,
            double shieldBreakMult = 1.0,
            bool isGroggy = false,
            double trueDamageRate = 0.0)
        {
            double safeRaw = rawDmg <= 0 ? 1.0 : rawDmg;
            double def = Math.Max(0, baseDef);

            if (piercePct > 0)
            {
                def = Math.Round(def * (1.0 - Clamp(piercePct, 0.0, 100.0) / 100.0));
            }

            if (StatusEffectHelper.HasActive(statusEffects, StatusEffectType.Burn))
            {
                def = Math.Round(def * 0.50);
            }

            if (StatusEffectHelper.HasActive(statusEffects, StatusEffectType.Freeze))
            {
                def = Math.Round(def * 1.40);
            }

            double totalDefDebuff = 0.0;
            double totalDefBuff = 0.0;
            for (int i = 0; i < statusEffects.Count; i++)
            {
                if (statusEffects[i].TurnsLeft <= 0) continue;
                if (statusEffects[i].Type == StatusEffectType.DebuffDef) totalDefDebuff += statusEffects[i].Magnitude;
                else if (statusEffects[i].Type == StatusEffectType.BuffDef) totalDefBuff += statusEffects[i].Magnitude;
            }

            if (totalDefDebuff > 0) def = Math.Max(0, Math.Round(def * (1.0 - Math.Min(0.95, totalDefDebuff))));
            if (totalDefBuff > 0) def = Math.Round(def * (1.0 + totalDefBuff));

            double extraCrit = isCrit ? Math.Max(0, Math.Round(safeRaw * (critMultiplier - 1.0))) : 0;
            double totalAttack = safeRaw + extraCrit;
            if (isGroggy) totalAttack = Math.Floor(totalAttack * 1.50);

            double k = _config.DungeonFloor >= 11
                ? Math.Round(_config.DrConstant * (800.0 / 300.0))
                : (_config.DungeonFloor >= 6 ? Math.Round(_config.DrConstant * (500.0 / 300.0)) : _config.DrConstant);
            k = Math.Max(1.0, k);

            double mitigated = Math.Round(totalAttack * (k / Math.Max(1.0, def + k)));
            double trueDmg = trueDamageRate > 0 ? Math.Round(totalAttack * Math.Min(0.50, trueDamageRate)) : 0;
            int dmg = Math.Max(1, (int)(mitigated + trueDmg));
            bool isBlockedByDef = def >= totalAttack * 2.5;

            int absorbed = 0;
            var shield = StatusEffectHelper.FindActive(statusEffects, StatusEffectType.Shield);
            if (shield != null && shield.Magnitude > 0)
            {
                int effectiveShieldDmg = (int)Math.Round(dmg * Math.Max(0.1, shieldBreakMult));
                if (shield.Magnitude >= effectiveShieldDmg)
                {
                    absorbed = effectiveShieldDmg;
                    shield.Magnitude -= effectiveShieldDmg;
                    dmg = 0;
                }
                else
                {
                    absorbed = (int)Math.Round(shield.Magnitude);
                    dmg = Math.Max(1, (int)Math.Round(dmg - (shield.Magnitude / Math.Max(0.1, shieldBreakMult))));
                    shield.Magnitude = 0;
                }
            }

            bool isBlock = dmg <= 0 && absorbed > 0;
            return new DamageCalculationResult
            {
                ActualDamage = Math.Max(0, dmg),
                AbsorbedByShield = absorbed,
                IsBlock = isBlock,
                IsBlockedByDef = isBlockedByDef,
                TrueDamage = (int)trueDmg
            };
        }

        private void ApplyHeroSkillStatuses(CombatUnitState hero, SkillDef skill, CombatUnitState target)
        {
            if (skill.IsBasicAttack) return;

            bool wantsDefDebuff = skill.EffectType == SkillEffectType.DebuffDef ||
                (skill.Description.Contains("방어") && (skill.Description.Contains("분쇄") || skill.Description.Contains("감소") || skill.Description.Contains("파쇄")));
            if (wantsDefDebuff && !CheckMonsterResist(target))
            {
                int dur = skill.StatusDuration > 0 ? skill.StatusDuration : 3;
                ApplyAndEmitStatus(hero, target, StatusEffectType.DebuffDef, dur, 0.35);
            }

            bool wantsPoison = skill.EffectType == SkillEffectType.Poison || skill.Tags.Contains("poison");
            if (wantsPoison && !CheckMonsterResist(target))
            {
                int dur = skill.StatusDuration > 0 ? skill.StatusDuration : 3;
                ApplyAndEmitStatus(hero, target, StatusEffectType.Poison, dur, 0.14);
            }

            bool wantsBleed = skill.EffectType == SkillEffectType.Bleed || skill.Tags.Contains("bleed");
            if (wantsBleed && !CheckMonsterResist(target))
            {
                int dur = skill.StatusDuration > 0 ? skill.StatusDuration : 3;
                ApplyAndEmitStatus(hero, target, StatusEffectType.Bleed, dur, 0.07);
            }

            bool wantsFreeze = skill.EffectType == SkillEffectType.Freeze || skill.Tags.Contains("freeze");
            if (wantsFreeze && !CheckMonsterResist(target))
            {
                ApplyAndEmitStatus(hero, target, StatusEffectType.Freeze, 1, 0.04);
            }

            bool wantsStun = skill.EffectType == SkillEffectType.Stun || skill.Tags.Contains("stun");
            if (wantsStun && !CheckMonsterResist(target))
            {
                int dur = skill.StatusDuration > 0 ? skill.StatusDuration : 1;
                ApplyAndEmitStatus(hero, target, StatusEffectType.Stun, dur, 0);
            }

            bool wantsBurn = skill.EffectType == SkillEffectType.Burn || skill.Tags.Contains("burn");
            if (wantsBurn && !CheckMonsterResist(target))
            {
                int dur = skill.StatusDuration > 0 ? skill.StatusDuration : 3;
                ApplyAndEmitStatus(hero, target, StatusEffectType.Burn, dur, 0.08);
            }

            if (skill.MagicSchool == MagicSchool.Elemental && target.IsAlive)
            {
                if (skill.ElementalSubtype == ElementalSubtype.Fire && !StatusEffectHelper.HasActive(target.StatusEffects, StatusEffectType.Burn) && !CheckMonsterResist(target))
                {
                    ApplyAndEmitStatus(hero, target, StatusEffectType.Burn, 2, 0.08);
                }
                else if (skill.ElementalSubtype == ElementalSubtype.Ice && !StatusEffectHelper.HasActive(target.StatusEffects, StatusEffectType.Freeze) && !CheckMonsterResist(target))
                {
                    ApplyAndEmitStatus(hero, target, StatusEffectType.Freeze, 1, 0.04);
                }
                else if (skill.ElementalSubtype == ElementalSubtype.Lightning && !StatusEffectHelper.HasActive(target.StatusEffects, StatusEffectType.Stun) && !CheckMonsterResist(target))
                {
                    ApplyAndEmitStatus(hero, target, StatusEffectType.Stun, 1, 1);
                }
            }
        }

        private void ApplyMonsterSkillStatuses(CombatUnitState monster, SkillDef skill, CombatUnitState target)
        {
            if (StatusEffectHelper.HasActive(target.StatusEffects, StatusEffectType.Immunity)) return;
            double resistChance = Math.Min(80.0, target.BaseLuck * 0.35);
            if (_rng.NextDouble() * 100.0 < resistChance) return;

            int dur = skill.StatusDuration > 0 ? skill.StatusDuration : 2;
            switch (skill.EffectType)
            {
                case SkillEffectType.Bleed:
                    ApplyAndEmitStatus(monster, target, StatusEffectType.Bleed, dur, 0.07);
                    break;
                case SkillEffectType.Poison:
                    ApplyAndEmitStatus(monster, target, StatusEffectType.Poison, dur, 0.14);
                    break;
                case SkillEffectType.Burn:
                    ApplyAndEmitStatus(monster, target, StatusEffectType.Burn, dur, 0.08);
                    break;
                case SkillEffectType.Freeze:
                    ApplyAndEmitStatus(monster, target, StatusEffectType.Freeze, 1, 0.04);
                    break;
                case SkillEffectType.Stun:
                    ApplyAndEmitStatus(monster, target, StatusEffectType.Stun, 1, 0);
                    break;
                case SkillEffectType.DebuffDef:
                    ApplyAndEmitStatus(monster, target, StatusEffectType.DebuffDef, dur, skill.Power > 0 && skill.Power < 1 ? skill.Power : 0.30);
                    break;
                case SkillEffectType.DebuffAtk:
                case SkillEffectType.Debuff:
                    ApplyAndEmitStatus(monster, target, StatusEffectType.DebuffAtk, dur, skill.Power > 0 && skill.Power < 1 ? skill.Power : 0.25);
                    break;
            }
        }

        private void ApplyAndEmitStatus(CombatUnitState source, CombatUnitState target, StatusEffectType type, int turns, double magnitude)
        {
            StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState
            {
                Type = type,
                TurnsLeft = turns,
                TotalTurns = turns,
                Magnitude = magnitude,
                Source = source.Name
            });
            Emit(CombatEventType.StatusApplied, source.Id, target.Id, statusType: type, value: turns,
                message: $"{target.Name} [{type}] {turns}턴 적용");
        }

        private bool CheckMonsterResist(CombatUnitState monster)
        {
            double resistChance = Math.Min(50.0, monster.BaseLuck * 0.35);
            return _rng.NextDouble() * 100.0 < resistChance;
        }

        private void AdvanceTurn()
        {
            if (CheckBattleOutcome() || _turnQueue.Count == 0) return;

            int nextIdx = _turnIndex + 1;
            int attempts = 0;
            while (attempts < _turnQueue.Count)
            {
                var candidate = _turnQueue[nextIdx % _turnQueue.Count];
                var unit = FindUnit(candidate.Side, candidate.UnitId);
                if (unit != null && (unit.IsAlive || unit.IsInDeathsDoor))
                {
                    break;
                }
                nextIdx++;
                attempts++;
            }

            _turnIndex = nextIdx;
            int roundNum = (_turnIndex / _turnQueue.Count) + 1;
            if (_lastLoggedRound != roundNum)
            {
                _lastLoggedRound = roundNum;
                Emit(CombatEventType.RoundStarted, value: roundNum, message: $"🚩 {roundNum}라운드");
            }

            var actor = GetCurrentActor();
            if (actor == null) return;

            Emit(CombatEventType.TurnStarted, actor.Id, value: roundNum, message: $"⏳ {actor.Name} 턴");
            _currentTurnSkipped = ProcessTurnStart(actor);
        }

        private bool ProcessTurnStart(CombatUnitState actor)
        {
            if (actor.Side == UnitSide.Hero && actor.CurrentHp <= 0)
            {
                if (actor.IsPermanentlyDead) return true;
                if (!_heroes.Any(h => h.Id != actor.Id && h.IsAlive))
                {
                    CheckBattleOutcome();
                    return true;
                }

                actor.DeathCountdown = (actor.DeathCountdown ?? 3) - 1;
                if (actor.DeathCountdown <= 0)
                {
                    actor.IsPermanentlyDead = true;
                    actor.DeathCountdown = 0;
                    Emit(CombatEventType.UnitDied, actor.Id, message: $"⚰️ {actor.Name} 사경 끝 완전 사망");
                }
                return true;
            }

            bool skipTurn = false;
            for (int i = actor.StatusEffects.Count - 1; i >= 0; i--)
            {
                var se = actor.StatusEffects[i];
                switch (se.Type)
                {
                    case StatusEffectType.Freeze:
                        int freezeDot = Math.Max(1, (int)Math.Round(actor.MaxHp * 0.04));
                        actor.CurrentHp = Math.Max(0, actor.CurrentHp - freezeDot);
                        skipTurn = true;
                        Emit(CombatEventType.StatusTick, actor.Id, actor.Id, statusType: se.Type, value: freezeDot, message: $"{actor.Name} 빙결 동상 -{freezeDot}");
                        break;
                    case StatusEffectType.Bleed:
                        int bleedDot = Math.Max(1, (int)Math.Round(actor.MaxHp * (se.Magnitude > 0 ? se.Magnitude : 0.07)));
                        actor.CurrentHp = Math.Max(0, actor.CurrentHp - bleedDot);
                        Emit(CombatEventType.StatusTick, actor.Id, actor.Id, statusType: se.Type, value: bleedDot, message: $"{actor.Name} 출혈 -{bleedDot}");
                        break;
                    case StatusEffectType.Poison:
                        int poisonDot = Math.Max(1, (int)Math.Round(actor.MaxHp * (se.Magnitude > 0 ? se.Magnitude : 0.14)));
                        actor.CurrentHp = Math.Max(0, actor.CurrentHp - poisonDot);
                        Emit(CombatEventType.StatusTick, actor.Id, actor.Id, statusType: se.Type, value: poisonDot, message: $"{actor.Name} 중독 -{poisonDot}");
                        break;
                    case StatusEffectType.Burn:
                        int burnDot = Math.Max(1, (int)Math.Round(actor.MaxHp * (se.Magnitude > 0 ? se.Magnitude : 0.08)));
                        actor.CurrentHp = Math.Max(0, actor.CurrentHp - burnDot);
                        Emit(CombatEventType.StatusTick, actor.Id, actor.Id, statusType: se.Type, value: burnDot, message: $"{actor.Name} 화상 -{burnDot}");
                        break;
                    case StatusEffectType.Regen:
                        int heal = Math.Max(1, (int)Math.Round(actor.MaxHp * 0.08));
                        actor.CurrentHp = Math.Min(actor.MaxHp, actor.CurrentHp + heal);
                        Emit(CombatEventType.StatusTick, actor.Id, actor.Id, statusType: se.Type, value: heal, message: $"{actor.Name} 재생 +{heal}");
                        break;
                    case StatusEffectType.Stun:
                        skipTurn = true;
                        Emit(CombatEventType.StatusTick, actor.Id, actor.Id, statusType: se.Type, value: 0, message: $"{actor.Name} 기절 행동 불가");
                        break;
                }

                se.TurnsLeft--;
                if (se.TurnsLeft <= 0 || (se.Type == StatusEffectType.Shield && se.Magnitude <= 0))
                {
                    actor.StatusEffects.RemoveAt(i);
                }
            }

            if (actor.CurrentHp <= 0)
            {
                if (actor.Side == UnitSide.Hero) EnterDeathsDoor(actor);
                else OnUnitDied(actor);
                CheckBattleOutcome();
                return true;
            }

            if (actor.Side == UnitSide.Enemy) CheckPhase2Enrage(actor);

            if (skipTurn)
            {
                if (actor.Side == UnitSide.Hero) DecrementHeroCooldowns(actor);
                Emit(CombatEventType.TurnSkipped, actor.Id, message: $"{actor.Name} 상태이상으로 턴 스킵");
            }

            return skipTurn;
        }

        private void CheckPhase2Enrage(CombatUnitState enemy)
        {
            if (!_config.AllowMidBattlePhase2Enrage) return;
            if (enemy.Side != UnitSide.Enemy || enemy.MonsterType != MonsterType.Boss || enemy.IsEnraged || !enemy.IsAlive || enemy.EnrageHpThreshold <= 0)
            {
                return;
            }

            if ((double)enemy.CurrentHp / Math.Max(1, enemy.MaxHp) <= enemy.EnrageHpThreshold)
            {
                enemy.IsEnraged = true;
                enemy.BaseAtk = Math.Max(1, (int)Math.Floor(enemy.BaseAtk * enemy.EnrageStatMultiplier));
                enemy.BaseDef = Math.Max(0, (int)Math.Floor(enemy.BaseDef * enemy.EnrageStatMultiplier));
                enemy.BaseSpd = Math.Max(1, (int)Math.Floor(enemy.BaseSpd * enemy.EnrageStatMultiplier));
                enemy.BaseLuck = Math.Round(enemy.BaseLuck * enemy.EnrageLuckMultiplier);
                if (enemy.Charging != null)
                {
                    enemy.Charging.OriginalLuck = Math.Round(enemy.Charging.OriginalLuck * enemy.EnrageLuckMultiplier);
                }

                RebuildTurnQueue();
                Emit(CombatEventType.BossPhase2Enraged, enemy.Id, value: enemy.CurrentHp,
                    message: $"🔥💀 [2페이즈 광폭화] {enemy.Name} 능력치 {enemy.EnrageStatMultiplier:F2}배 폭증!");
            }
        }

        private void EnterDeathsDoor(CombatUnitState hero)
        {
            hero.CurrentHp = 0;
            hero.StatusEffects.Clear();
            if (!hero.DeathCountdown.HasValue && !hero.IsPermanentlyDead)
            {
                hero.DeathCountdown = 3;
                hero.WasInDeathsDoor = true;
                hero.IsDead = true;
                Emit(CombatEventType.HeroEnteredDeathsDoor, hero.Id, value: 3, message: $"💀 {hero.Name} 사경 진입 (3턴 유예)");
            }
            CheckBattleOutcome();
        }

        private void OnUnitDied(CombatUnitState unit)
        {
            if (unit.IsDead && unit.CurrentHp <= 0) return;
            unit.CurrentHp = 0;
            unit.IsDead = true;
            unit.StatusEffects.Clear();
            unit.Charging = null;
            unit.IsGroggy = false;
            Emit(CombatEventType.UnitDied, unit.Id, message: $"💀 {unit.Name} 처치됨");
        }

        private bool CheckBattleOutcome()
        {
            if (Outcome != BattleOutcome.Ongoing) return true;

            if (_enemies.Count > 0 && _enemies.All(e => !e.IsAlive))
            {
                Outcome = BattleOutcome.Victory;
                Emit(CombatEventType.BattleEnded, value: 1, message: "🏆 전투 승리!");
                return true;
            }

            if (_heroes.Count > 0 && _heroes.All(h => !h.IsAlive))
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    if (!_heroes[i].IsAlive)
                    {
                        _heroes[i].DeathCountdown = 0;
                        _heroes[i].IsPermanentlyDead = true;
                    }
                }
                Outcome = BattleOutcome.Defeat;
                Emit(CombatEventType.BattleEnded, value: 0, message: "💀 전투 패배...");
                return true;
            }

            return false;
        }

        private void UpdateHeroCooldownsAfterAction(CombatUnitState hero, SkillDef usedSkill)
        {
            DecrementHeroCooldowns(hero);
            if (!usedSkill.IsBasicAttack && usedSkill.Cooldown > 0)
            {
                hero.SkillCooldowns[usedSkill.Id] = usedSkill.Cooldown;
            }
        }

        private static void DecrementHeroCooldowns(CombatUnitState hero)
        {
            var keys = hero.SkillCooldowns.Keys.ToList();
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                if (hero.SkillCooldowns[key] > 0)
                {
                    hero.SkillCooldowns[key] = Math.Max(0, hero.SkillCooldowns[key] - 1);
                }
            }
        }

        private double GetCritChance(CombatUnitState unit, SkillDef? skill, bool isBackTarget, FeverSynergyResult? fever)
        {
            double baseCrit = Math.Min(90.0, unit.BaseLuck * 0.375) * (1.0 - _config.DungeonFloor * 0.07);
            double chance = Math.Max(0.0, baseCrit);
            if (skill != null && !skill.IsBasicAttack)
            {
                if (skill.MagicSchool == MagicSchool.Holy) chance += 30.0;
                if (skill.PositionBonus == PositionSpecialization.Back && isBackTarget) chance += 20.0;
                if (skill.IsSpecial && fever != null) chance += fever.CritRateBonus * 100.0;
            }
            return chance;
        }

        private static double ApplyAtkModifiers(int baseAtk, IReadOnlyList<StatusEffectState> effects)
        {
            double atk = baseAtk;
            double buffSum = 0;
            double debuffSum = 0;
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].TurnsLeft <= 0) continue;
                if (effects[i].Type == StatusEffectType.BuffAtk) buffSum += effects[i].Magnitude;
                else if (effects[i].Type == StatusEffectType.DebuffAtk) debuffSum += effects[i].Magnitude;
            }
            if (buffSum > 0) atk = Math.Floor(atk * (1.0 + buffSum));
            if (debuffSum > 0) atk = Math.Max(1.0, Math.Floor(atk * (1.0 - Math.Min(0.85, debuffSum))));
            return atk;
        }

        private CombatUnitState SelectWeightedHeroTarget(IReadOnlyList<CombatUnitState> aliveHeroes)
        {
            var unstealthed = aliveHeroes.Where(h => !StatusEffectHelper.HasActive(h.StatusEffects, StatusEffectType.Stealth)).ToList();
            var candidates = unstealthed.Count > 0 ? unstealthed : aliveHeroes;
            int totalWeight = 0;
            var weights = new int[candidates.Count];
            for (int i = 0; i < candidates.Count; i++)
            {
                weights[i] = candidates[i].Position == PositionSlot.Front ? 5 : (candidates[i].Position == PositionSlot.Mid ? 3 : 1);
                totalWeight += weights[i];
            }

            double roll = _rng.NextDouble() * totalWeight;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (roll < weights[i]) return candidates[i];
                roll -= weights[i];
            }
            return candidates[0];
        }

        private void RebuildTurnQueue()
        {
            var entries = new List<TurnQueueEntry>(_heroes.Count + _enemies.Count);
            for (int i = 0; i < _heroes.Count; i++)
            {
                entries.Add(new TurnQueueEntry { Side = UnitSide.Hero, UnitId = _heroes[i].Id, Spd = _heroes[i].BaseSpd });
            }
            for (int i = 0; i < _enemies.Count; i++)
            {
                entries.Add(new TurnQueueEntry { Side = UnitSide.Enemy, UnitId = _enemies[i].Id, Spd = _enemies[i].BaseSpd });
            }

            entries.Sort((a, b) => b.Spd.CompareTo(a.Spd));
            _turnQueue.Clear();
            _turnQueue.AddRange(entries);
        }

        private CombatUnitState? FindUnit(UnitSide side, string id)
        {
            var list = side == UnitSide.Hero ? _heroes : _enemies;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Id == id) return list[i];
            }
            return null;
        }

        private void AwardFeverBadge(FeverBadgeType badge)
        {
            if (_suppressFeverBadgeGain) return;
            if (_config.UseFifoFeverQueue)
            {
                var evicted = _feverSystem.AddBadgeFifo(badge);
                int evictedEncoded = evicted.HasValue ? ((int)evicted.Value + 1) : 0;
                Emit(CombatEventType.FeverBadgeAdded, feverBadge: badge, value: _feverSystem.Badges.Count,
                    secondaryValue: evictedEncoded,
                    message: $"FEVER 배지 획득: {badge} ({_feverSystem.Badges.Count}/{_feverSystem.MaxSlots})");
                return;
            }
            if (_feverSystem.AddBadge(badge))
            {
                Emit(CombatEventType.FeverBadgeAdded, feverBadge: badge, value: _feverSystem.Badges.Count,
                    message: $"⚡ FEVER 배지 획득: {badge} ({_feverSystem.Badges.Count}/{_feverSystem.MaxSlots})");
            }
        }

        private static void RestoreChargingLuck(CombatUnitState monster)
        {
            if (monster.Charging != null)
            {
                monster.BaseLuck = monster.Charging.OriginalLuck;
            }
        }

        private void Emit(
            CombatEventType type,
            string actorId = "",
            string targetId = "",
            string skillId = "",
            int value = 0,
            int secondaryValue = 0,
            bool isCrit = false,
            bool isBlock = false,
            StatusEffectType? statusType = null,
            FeverBadgeType? feverBadge = null,
            string message = "")
        {
            _events.Add(new CombatEvent
            {
                Type = type,
                Round = CurrentRound,
                TurnIndex = CurrentTurnIndex,
                ActorId = actorId,
                TargetId = targetId,
                SkillId = skillId,
                Value = value,
                SecondaryValue = secondaryValue,
                IsCrit = isCrit,
                IsBlock = isBlock,
                StatusType = statusType,
                FeverBadge = feverBadge,
                Message = message
            });
        }

        private static double Clamp(double val, double min, double max) => Math.Max(min, Math.Min(max, val));
    }
}
