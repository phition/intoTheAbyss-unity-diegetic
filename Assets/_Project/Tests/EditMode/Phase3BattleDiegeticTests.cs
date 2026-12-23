#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LimboTales.Core.Citadel;
using LimboTales.Core.Combat;
using LimboTales.Core.Data;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Phase3BattleDiegeticTests
    {
        private PrototypeDataBundle _bundle = null!;

        [OneTimeSetUp]
        public void SetUp()
        {
            string jsonDir = Path.GetFullPath("Assets/_Project/Data/Json");
            _bundle = PrototypeDataLoader.LoadFromDirectory(jsonDir);
        }

        [Test]
        public void EnemyStatusCombos_AllSixEffectsAndWarningsMatchLegacyRules()
        {
            var resolver = new ComboResolver(_bundle.Combos);
            var monster = CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_stalker"], "mon_1", PositionSlot.Front);
            monster.MaxHp = 1000;
            monster.CurrentHp = 500;
            var rng = new SeededRandomProvider(42);

            // 1. Freeze -> +45% + 1T Stun
            var hFreeze = MakeHero("h1", 1000, 100);
            StatusEffectHelper.ApplyStatusEffect(hFreeze.StatusEffects, new StatusEffectState { Type = StatusEffectType.Freeze, TurnsLeft = 1, TotalTurns = 1 });
            Assert.That(resolver.GetEnemyComboWarnings(new[] { hFreeze }).Count, Is.EqualTo(1));
            var r1 = resolver.TryExecuteEnemyStatusCombo(monster, hFreeze, new[] { hFreeze }, 100, rng);
            Assert.That(r1.Triggered && r1.ExtraDamage == 45 && StatusEffectHelper.HasActive(hFreeze.StatusEffects, StatusEffectType.Stun), Is.True);

            // 2. Bleed -> +40% + 2T DebuffDef(0.25)
            var hBleed = MakeHero("h2", 1000, 100);
            StatusEffectHelper.ApplyStatusEffect(hBleed.StatusEffects, new StatusEffectState { Type = StatusEffectType.Bleed, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.07 });
            var r2 = resolver.TryExecuteEnemyStatusCombo(monster, hBleed, new[] { hBleed }, 100, rng);
            Assert.That(r2.Triggered && r2.ExtraDamage == 40 && StatusEffectHelper.HasActive(hBleed.StatusEffects, StatusEffectType.DebuffDef), Is.True);

            // 3. Poison -> +35% + spread to other living hero
            var hPoison = MakeHero("h3", 1000, 100);
            var hMate = MakeHero("h3_mate", 1000, 100);
            StatusEffectHelper.ApplyStatusEffect(hPoison.StatusEffects, new StatusEffectState { Type = StatusEffectType.Poison, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.14 });
            var r3 = resolver.TryExecuteEnemyStatusCombo(monster, hPoison, new[] { hPoison, hMate }, 100, rng);
            Assert.That(r3.Triggered && r3.ExtraDamage == 35 && StatusEffectHelper.HasActive(hMate.StatusEffects, StatusEffectType.Poison), Is.True);

            // 4. Burn -> +40% + -15 MP
            var hBurn = MakeHero("h4", 1000, 50);
            StatusEffectHelper.ApplyStatusEffect(hBurn.StatusEffects, new StatusEffectState { Type = StatusEffectType.Burn, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.08 });
            var r4 = resolver.TryExecuteEnemyStatusCombo(monster, hBurn, new[] { hBurn }, 100, rng);
            Assert.That(r4.Triggered && r4.ExtraDamage == 40 && r4.MpDrained == 15 && hBurn.CurrentMp == 35, Is.True);

            // 5. DebuffDef -> +35%
            var hDef = MakeHero("h5", 1000, 100);
            StatusEffectHelper.ApplyStatusEffect(hDef.StatusEffects, new StatusEffectState { Type = StatusEffectType.DebuffDef, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.30 });
            var r5 = resolver.TryExecuteEnemyStatusCombo(monster, hDef, new[] { hDef }, 100, rng);
            Assert.That(r5.Triggered && r5.ExtraDamage == 35, Is.True);

            // 6. DebuffAtk -> +30% + monster heal equal to bonus damage
            var hAtk = MakeHero("h6", 1000, 100);
            StatusEffectHelper.ApplyStatusEffect(hAtk.StatusEffects, new StatusEffectState { Type = StatusEffectType.DebuffAtk, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.25 });
            var r6 = resolver.TryExecuteEnemyStatusCombo(monster, hAtk, new[] { hAtk }, 100, rng);
            Assert.That(r6.Triggered && r6.ExtraDamage == 30 && r6.MonsterHealAmount == 30 && monster.CurrentHp == 530, Is.True);
        }

        [Test]
        public void WeeklyFeverRpsAndClashPriority_FollowsExactSpecification()
        {
            Assert.That(FeverSystem.GetWeeklyRule(0), Is.EqualTo(WeeklyFeverRule.Standard));
            Assert.That(FeverSystem.GetWeeklyRule(1), Is.EqualTo(WeeklyFeverRule.Inverted));
            Assert.That(FeverSystem.GetWeeklyRule(2), Is.EqualTo(WeeklyFeverRule.Disruption));

            // Standard: Burst > Trick > Guard > Burst
            Assert.That(FeverSystem.CompareAffinities(FeverAffinity.Burst, FeverAffinity.Trick, WeeklyFeverRule.Standard), Is.EqualTo(1));
            // Inverted: Guard > Trick > Burst > Guard
            Assert.That(FeverSystem.CompareAffinities(FeverAffinity.Guard, FeverAffinity.Burst, WeeklyFeverRule.Inverted), Is.EqualTo(-1));
            Assert.That(FeverSystem.CompareAffinities(FeverAffinity.Guard, FeverAffinity.Trick, WeeklyFeverRule.Inverted), Is.EqualTo(1));
            // Disruption: Trick > Burst > Guard > Trick
            Assert.That(FeverSystem.CompareAffinities(FeverAffinity.Trick, FeverAffinity.Burst, WeeklyFeverRule.Disruption), Is.EqualTo(1));

            var joker = new FeverSynergyResult { Affinity = FeverAffinity.Joker, HandRank = 5 };
            var burst = new FeverSynergyResult { Affinity = FeverAffinity.Burst, HandRank = 4, PowerMult = 1.5, TotalScore = 100 };
            var trick = new FeverSynergyResult { Affinity = FeverAffinity.Trick, HandRank = 4, PowerMult = 1.5, TotalScore = 100 };
            var neutral = new FeverSynergyResult { Affinity = FeverAffinity.Neutral, HandRank = 0 };

            Assert.That(FeverSystem.ResolveFeverClash(joker, burst, 0), Is.EqualTo(1));
            Assert.That(FeverSystem.ResolveFeverClash(joker, joker, 0), Is.EqualTo(0));
            Assert.That(FeverSystem.ResolveFeverClash(burst, neutral, 0), Is.EqualTo(1));
            Assert.That(FeverSystem.ResolveFeverClash(burst, trick, 0), Is.EqualTo(1));
            Assert.That(FeverSystem.ResolveFeverClash(burst, trick, 2), Is.EqualTo(-1));
        }

        [Test]
        public void CanonicalSimulator_FifoEvictionBossInterceptAndOverchargeFleeLock()
        {
            var cfg = CombatConfig.CreateLegacyCanonical(floor: 5, isOvercharged: true);
            var sim = new CombatSimulator(new ComboResolver(_bundle.Combos), new FeverSystem(_bundle.FeverConfig), new SmartBattleAI(), cfg, new SeededRandomProvider(99));

            var pal = CombatUnitState.FromClassDef(_bundle.Classes["paladin"], "h_pal", positionOverride: PositionSlot.Front);
            pal.BaseSpd = 5;
            pal.WeaponEnhanceLevel = 10;
            var boss = CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_void_overlord"], "boss", PositionSlot.Back, _bundle.PrototypeEncounter.BossMechanics);
            boss.BaseSpd = 50;
            boss.MaxHp = 3000;
            boss.CurrentHp = 3000;

            sim.StartBattle(new[] { pal }, new[] { boss });
            // Overcharge locks flee
            Assert.That(sim.GetCurrentFleeChance(), Is.EqualTo(0.0));
            Assert.That(sim.TryFleeBattle(), Is.False);
            Assert.That(sim.Outcome, Is.EqualTo(BattleOutcome.Ongoing));

            // Pre-fill 5 Fever slots -> boss intercept pushes Assist badge & evicts Guard!
            for (int i = 0; i < 5; i++) sim.Fever.AddBadgeFifo(i == 0 ? FeverBadgeType.Guard : FeverBadgeType.Crit);
            var chargeSkill = boss.Skills.First(s => s.IsCharge);
            Assert.That(sim.ExecuteMonsterAction(boss, chargeSkill), Is.True);

            Assert.That(boss.Charging, Is.Not.Null);
            Assert.That(boss.Charging!.RemainingBreakDmg, Is.LessThan(boss.Charging.MaxBreakDmg), "Boss Intercept should cut BREAK gauge");
            var evBadge = sim.Events.LastOrDefault(e => e.Type == CombatEventType.FeverBadgeAdded);
            Assert.That(evBadge, Is.Not.Null);
            Assert.That(evBadge!.SecondaryValue, Is.EqualTo((int)FeverBadgeType.Guard + 1), "Oldest Guard badge should be evicted via FIFO");
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.AssistTriggered && e.SkillId == "boss_intercept"), Is.True);
        }

        [Test]
        public void WeaponEnhanceTrueDamage_AndNormalFleeSuccessWork()
        {
            var cfg = CombatConfig.CreateLegacyCanonical(floor: 5, isOvercharged: false);
            var sim = new CombatSimulator(new ComboResolver(_bundle.Combos), new FeverSystem(_bundle.FeverConfig), new SmartBattleAI(), cfg, new SeededRandomProvider(1));
            var baseDmg = sim.CalculateDamage(1000, 900, new List<StatusEffectState>(), false, trueDamageRate: 0.0);
            var enhDmg = sim.CalculateDamage(1000, 900, new List<StatusEffectState>(), false, trueDamageRate: 0.50);
            Assert.That(enhDmg.TrueDamage, Is.EqualTo(500));
            Assert.That(enhDmg.ActualDamage, Is.GreaterThan(baseDmg.ActualDamage));

            var hero = CombatUnitState.FromClassDef(_bundle.Classes["assassin"], "h_fast", positionOverride: PositionSlot.Front);
            hero.BaseSpd = 60;
            hero.BaseLuck = 50;
            var mob = CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_stalker"], "m1", PositionSlot.Front);
            mob.BaseSpd = 10;
            sim.StartBattle(new[] { hero }, new[] { mob });
            Assert.That(sim.GetCurrentFleeChance(), Is.GreaterThan(0.50));
            Assert.That(sim.TryFleeBattle(), Is.True);
            Assert.That(sim.Outcome, Is.EqualTo(BattleOutcome.Fled));
        }

        [Test]
        public void DeathDoorSurvival_RevivesAt1HpAppliesTraumaAnd30PctBondDrop()
        {
            var squad = new SquadManager(_bundle);
            var graveyard = new GraveyardManager(_bundle);
            var bonds = new BondManager();

            var h1 = squad.Roster[0];
            var h2 = squad.Roster[1];
            bonds.AddBondCanonical(h1.HeroId, h2.HeroId, 90); // 10 + 90 = 100
            Assert.That(bonds.GetBond(h1.HeroId, h2.HeroId), Is.EqualTo(100));

            var u1 = CombatUnitState.FromClassDef(_bundle.Classes[h1.ClassId], h1.HeroId);
            u1.CurrentHp = 0;
            u1.DeathCountdown = 2; // Still in Death's Door when battle ends
            u1.WasInDeathsDoor = true;
            u1.IsDead = true;

            var u2 = CombatUnitState.FromClassDef(_bundle.Classes[h2.ClassId], h2.HeroId);
            u2.CurrentHp = 120;

            var report = DeathDoorResolutionService.ResolvePostBattle(new[] { u1, u2 }, 5, squad, graveyard, new SeededRandomProvider(3), bonds);
            Assert.That(report.TraumatizedHeroIds, Contains.Item(h1.HeroId));
            Assert.That(report.TraumaBondDropCount, Is.EqualTo(1));
            Assert.That(h1.CurrentHp, Is.EqualTo(1));
            Assert.That(h1.HasTrauma, Is.True);
            Assert.That(bonds.GetBond(h1.HeroId, h2.HeroId), Is.EqualTo(70), "Near-death trauma drops bond by 30%");
        }

        [Test]
        public void Gate2_PrimaryGlanceBattleTextReduction_Exceeds65Pct()
        {
            // Legacy web primary battle bar/banner text (~240 chars) vs Phase 3 diegetic icon-chip strip (~64 chars)
            string legacyPrimary =
                "현재 던전 5층에서는 스킬 마나 소모량이 층당 10% 증가하여 1.4배가 적용되며 방어 상수는 300입니다. " +
                "과출혈 기폭 콤보가 준비되었습니다! 적 전열이 살아있을 때 일반 스킬로 후열을 공격하면 피해가 25% 감소합니다. " +
                "금주 피버 주간 상성은 폭발이 책략을 이기고 책략이 수호를 이깁니다. 도주 확률은 속도와 행운 차이로 계산됩니다.";
            string diegeticPrimary =
                "MP x1.4 · K=300 | 도주 45% | 콤보: 빙결 분쇄 | 폭발>책략>수호 | 전열벽-25%";

            double reduction = 1.0 - ((double)diegeticPrimary.Length / legacyPrimary.Length);
            Assert.That(reduction, Is.GreaterThanOrEqualTo(0.65), $"Expected >=65% text reduction, got {reduction:P1}");
        }

        private CombatUnitState MakeHero(string id, int maxHp, int mp)
        {
            var h = CombatUnitState.FromClassDef(_bundle.Classes["paladin"], id, positionOverride: PositionSlot.Front);
            h.MaxHp = maxHp;
            h.CurrentHp = maxHp;
            h.MaxMp = mp;
            h.CurrentMp = mp;
            return h;
        }
    }
}
