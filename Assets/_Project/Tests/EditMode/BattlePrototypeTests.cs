#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using LimboTales.Core.Combat;
using LimboTales.Core.Data;
using LimboTales.Core.Models;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class BattlePrototypeTests
    {
        private PrototypeDataBundle _bundle = null!;

        [SetUp]
        public void SetUp()
        {
            string jsonDir = ResolveJsonDirectory();
            _bundle = PrototypeDataLoader.LoadFromDirectory(jsonDir);
        }

        [Test]
        public void JsonLoader_LoadsPrototypeClassesMonstersCombosAndFever()
        {
            Assert.That(_bundle.Classes.ContainsKey("paladin"), Is.True, "paladin missing");
            Assert.That(_bundle.Classes.ContainsKey("assassin"), Is.True, "assassin missing");
            Assert.That(_bundle.Classes.ContainsKey("elementalist"), Is.True, "elementalist missing");

            Assert.That(_bundle.Classes["paladin"].Skills.Count, Is.EqualTo(2));
            Assert.That(_bundle.Classes["paladin"].SpecialSkill, Is.Not.Null);
            Assert.That(_bundle.Classes["assassin"].DefaultPosition, Is.EqualTo(PositionSlot.Mid));
            Assert.That(_bundle.Classes["elementalist"].DefaultPosition, Is.EqualTo(PositionSlot.Back));

            Assert.That(_bundle.Monsters.ContainsKey("monster_dread_knight"), Is.True);
            Assert.That(_bundle.Monsters.ContainsKey("monster_stalker"), Is.True);
            Assert.That(_bundle.Monsters.ContainsKey("monster_void_overlord"), Is.True);
            Assert.That(_bundle.PrototypeEncounter.Slots.Count, Is.EqualTo(3));

            Assert.That(_bundle.Combos.Count, Is.GreaterThanOrEqualTo(4));
            var comboIds = _bundle.Combos.Select(c => c.Id).ToHashSet();
            Assert.That(comboIds.Contains("shatter"), Is.True);
            Assert.That(comboIds.Contains("hemorrhage"), Is.True);
            Assert.That(comboIds.Contains("catalytic_venom"), Is.True);
            Assert.That(comboIds.Contains("stance_collapse"), Is.True);

            Assert.That(_bundle.FeverConfig.MaxSlots, Is.EqualTo(5));
            Assert.That(_bundle.FeverConfig.Badges.Count, Is.EqualTo(8));
            Assert.That(_bundle.FeverConfig.Synergies.Count, Is.EqualTo(12));
        }

        [Test]
        public void ComboResolver_UiPreviewRespectsPositionSpecializationAndTargetStatus()
        {
            var resolver = new ComboResolver(_bundle.Combos);
            var paladin = CreateHero("paladin", "hero_paladin", PositionSlot.Front);
            var assassin = CreateHero("assassin", "hero_assassin", PositionSlot.Mid);
            var enemies = CreateBossSquad();

            // Put DebuffDef on BACK boss only (index 2); Front escorts (0, 1) have no status.
            enemies[2].StatusEffects.Add(new StatusEffectState
            {
                Type = StatusEffectType.DebuffDef,
                TurnsLeft = 2,
                TotalTurns = 2,
                Magnitude = 0.35,
                Source = "test"
            });

            // Paladin's 'paladin_judgment' is Front-specialized ('shield_break'):
            // Because Front escorts are alive and have NO DebuffDef, preview MUST be null even if user targets index 2!
            var paladinJudgment = paladin.Skills[0];
            var frontPreview = resolver.IsComboReadyForTarget(paladinJudgment, enemies, targetedEnemyIndex: 2);
            Assert.That(frontPreview, Is.Null, "Front-specialized skill must not show combo preview when front escorts are alive without matching debuff");

            // Now apply DebuffDef to Front escort (index 0) -> Paladin preview becomes active on index 0
            enemies[0].StatusEffects.Add(new StatusEffectState
            {
                Type = StatusEffectType.DebuffDef,
                TurnsLeft = 2,
                TotalTurns = 2,
                Magnitude = 0.35,
                Source = "test"
            });
            var readyFrontPreview = resolver.IsComboReadyForTarget(paladinJudgment, enemies, targetedEnemyIndex: 0);
            Assert.That(readyFrontPreview, Is.Not.Null);
            Assert.That(readyFrontPreview!.Combo.Id, Is.EqualTo("stance_collapse"));
            Assert.That(readyFrontPreview.IsFrontTarget, Is.True);

            // Put Bleed on BACK boss (index 2); Assassin's 'assassin_strike' is Back-snipe ('slash', 'snipe')
            enemies[2].StatusEffects.Add(new StatusEffectState
            {
                Type = StatusEffectType.Bleed,
                TurnsLeft = 2,
                TotalTurns = 2,
                Magnitude = 0.07,
                Source = "test"
            });
            var backPreview = resolver.IsComboReadyForTarget(assassin.Skills[0], enemies, targetedEnemyIndex: 0);
            Assert.That(backPreview, Is.Not.Null, "Back-snipe skill should target alive Back boss and detect bleed combo");
            Assert.That(backPreview!.Combo.Id, Is.EqualTo("hemorrhage"));
            Assert.That(backPreview.IsFrontTarget, Is.False);
        }

        [Test]
        public void ComboResolver_ExecutesAllFourCoreCombosCorrectly()
        {
            var resolver = new ComboResolver(_bundle.Combos);
            var paladin = CreateHero("paladin", "hero_paladin", PositionSlot.Front);
            var assassin = CreateHero("assassin", "hero_assassin", PositionSlot.Mid);
            var elementalist = CreateHero("elementalist", "hero_elementalist", PositionSlot.Back);
            var enemies = CreateBossSquad();

            // 1. 빙결 분쇄 (Shatter): Freeze + slash/crush -> +45% primary + 45% splash, consumes freeze
            enemies[0].StatusEffects.Add(new StatusEffectState { Type = StatusEffectType.Freeze, TurnsLeft = 1, TotalTurns = 1, Magnitude = 0.04, Source = "test" });
            int enemy1HpBefore = enemies[1].CurrentHp;
            var shatterRes = resolver.TryExecuteCombo(paladin, enemies[0], enemies, SkillDef.CreateBasicAttack(), 100);
            Assert.That(shatterRes.Triggered, Is.True);
            Assert.That(shatterRes.ComboId, Is.EqualTo("shatter"));
            Assert.That(shatterRes.ExtraDamage, Is.EqualTo(45));
            Assert.That(shatterRes.StatusConsumed, Is.True);
            Assert.That(StatusEffectHelper.HasActive(enemies[0].StatusEffects, StatusEffectType.Freeze), Is.False);
            Assert.That(enemies[1].CurrentHp, Is.EqualTo(enemy1HpBefore - 45));

            // 2. 과출혈 기폭 (Hemorrhage): Bleed + pierce/slash/snipe -> burst + 2T debuff_atk
            enemies[2].StatusEffects.Add(new StatusEffectState { Type = StatusEffectType.Bleed, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.07, Source = "test" });
            var bleedRes = resolver.TryExecuteCombo(assassin, enemies[2], enemies, assassin.Skills[0], 100);
            Assert.That(bleedRes.Triggered, Is.True);
            Assert.That(bleedRes.ComboId, Is.EqualTo("hemorrhage"));
            Assert.That(bleedRes.ExtraDamage, Is.GreaterThan(0));
            Assert.That(StatusEffectHelper.HasActive(enemies[2].StatusEffects, StatusEffectType.DebuffAtk), Is.True);

            // 3. 독성 기화 폭발 (Catalytic Venom): Poison + magic -> maxHp*12% + spreads poison to other alive enemies
            enemies[0].StatusEffects.Add(new StatusEffectState { Type = StatusEffectType.Poison, TurnsLeft = 3, TotalTurns = 3, Magnitude = 0.14, Source = "test" });
            var venomRes = resolver.TryExecuteCombo(elementalist, enemies[0], enemies, elementalist.Skills[0], 100);
            Assert.That(venomRes.Triggered, Is.True);
            Assert.That(venomRes.ComboId, Is.EqualTo("catalytic_venom"));
            Assert.That(StatusEffectHelper.HasActive(enemies[2].StatusEffects, StatusEffectType.Poison), Is.True);

            // 4. 자세 붕괴 (Stance Collapse): DebuffDef + shield_break/crush -> 1T stun + -150 break gauge
            enemies[2].StatusEffects.Clear();
            enemies[2].StatusEffects.Add(new StatusEffectState { Type = StatusEffectType.DebuffDef, TurnsLeft = 2, TotalTurns = 2, Magnitude = 0.35, Source = "test" });
            enemies[2].Charging = new ChargingState
            {
                SkillName = "파멸의 공허 폭풍 [차징]",
                MaxBreakDmg = 233,
                RemainingBreakDmg = 233,
                OriginalLuck = enemies[2].BaseLuck
            };
            var stanceRes = resolver.TryExecuteCombo(paladin, enemies[2], enemies, paladin.Skills[0], 100);
            Assert.That(stanceRes.Triggered, Is.True);
            Assert.That(stanceRes.ComboId, Is.EqualTo("stance_collapse"));
            Assert.That(stanceRes.BreakGaugeReduced, Is.EqualTo(150));
            Assert.That(enemies[2].Charging!.RemainingBreakDmg, Is.EqualTo(83));
            Assert.That(StatusEffectHelper.HasActive(enemies[2].StatusEffects, StatusEffectType.Stun), Is.True);
        }

        [Test]
        public void FeverSystem_AccumulatesFiveSlotsAndEvaluatesSynergies()
        {
            var fever = new FeverSystem(_bundle.FeverConfig);

            Assert.That(fever.MaxSlots, Is.EqualTo(5));
            Assert.That(fever.IsReady, Is.False);

            // 4 Guard + 1 Crit -> Iron Bulwark (철벽 수호)
            for (int i = 0; i < 4; i++) Assert.That(fever.AddBadge(FeverBadgeType.Guard), Is.True);
            Assert.That(fever.AddBadge(FeverBadgeType.Crit), Is.True);
            Assert.That(fever.AddBadge(FeverBadgeType.Extra), Is.False, "Cannot exceed 5 slots");
            Assert.That(fever.IsReady, Is.True);

            var iron = fever.ConsumeAndEvaluate();
            Assert.That(iron, Is.Not.Null);
            Assert.That(iron!.Id, Is.EqualTo("iron_bulwark"));
            Assert.That(iron.PartyShieldPct, Is.EqualTo(0.25).Within(0.001));
            Assert.That(fever.Badges.Count, Is.EqualTo(0));

            // 5 distinct badges -> Grand Maestro (전술의 극의)
            fever.AddBadge(FeverBadgeType.Assist);
            fever.AddBadge(FeverBadgeType.Extra);
            fever.AddBadge(FeverBadgeType.Crit);
            fever.AddBadge(FeverBadgeType.Guard);
            fever.AddBadge(FeverBadgeType.Counter);
            var maestro = fever.ConsumeAndEvaluate();
            Assert.That(maestro!.Id, Is.EqualTo("grand_maestro"));
            Assert.That(maestro.PowerMult, Is.EqualTo(1.8).Within(0.001));
            Assert.That(maestro.StunTurns, Is.EqualTo(1));
        }

        [Test]
        public void CombatSimulator_BossChargingBreakAndPhase2EnrageWorkEndToEnd()
        {
            var sim = CreateSimulator(seed: 42);
            var heroes = CreatePrototypeParty();
            var enemies = CreateBossSquad();
            var boss = enemies[2];

            // Give heroes plenty of stats/MP to control the test sequence cleanly
            heroes[0].BaseSpd = 100;
            heroes[1].BaseSpd = 90;
            heroes[2].BaseSpd = 80;
            boss.BaseSpd = 200; // Boss acts first

            sim.StartBattle(heroes, enemies);
            Assert.That(sim.GetCurrentActor()!.Id, Is.EqualTo(boss.Id));

            // Boss starts charging its prototype charge skill
            var chargeSkill = _bundle.PrototypeEncounter.BossMechanics.PrototypeChargeSkill!;
            bool bossCharged = sim.ExecuteMonsterAction(boss, chargeSkill);
            Assert.That(bossCharged, Is.True);
            Assert.That(boss.Charging, Is.Not.Null);
            Assert.That(boss.BaseLuck, Is.GreaterThan(48)); // Luck boosted +30%

            // Next actor is Paladin: apply DebuffDef then strike or use paladin_judgment
            var actor = sim.GetCurrentActor()!;
            Assert.That(actor.Id, Is.EqualTo(heroes[0].Id));
            // Pre-apply DebuffDef to verify Stance Collapse + Charging Break together
            StatusEffectHelper.ApplyStatusEffect(boss.StatusEffects, new StatusEffectState
            {
                Type = StatusEffectType.DebuffDef,
                TurnsLeft = 2,
                TotalTurns = 2,
                Magnitude = 0.35,
                Source = "setup"
            });
            // Remove front escorts for this focused boss break check so Front skill targets boss directly
            enemies[0].CurrentHp = 0;
            enemies[0].IsDead = true;
            enemies[1].CurrentHp = 0;
            enemies[1].IsDead = true;

            sim.ExecuteHeroAction(heroes[0], heroes[0].Skills[0], 2);

            // Stance Collapse applies Stun and -150 break gauge -> triggers BossChargingBroken immediately
            Assert.That(boss.Charging, Is.Null, "Boss charge should break");
            Assert.That(boss.IsGroggy, Is.True, "Boss should enter Groggy state after break");
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.BossChargingBroken), Is.True);
            Assert.That(sim.Fever.Badges.Contains(FeverBadgeType.Break), Is.True);

            // Drop boss below 40% HP and hit it -> triggers Phase 2 Enrage
            int atkBefore = boss.BaseAtk;
            boss.CurrentHp = (int)(boss.MaxHp * 0.35);
            var nextHero = sim.GetCurrentActor()!;
            sim.ExecuteHeroAction(nextHero, SkillDef.CreateBasicAttack(), 2);

            Assert.That(boss.IsEnraged, Is.True);
            Assert.That(boss.BaseAtk, Is.GreaterThan(atkBefore));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.BossPhase2Enraged), Is.True);
        }

        [Test]
        public void CombatSimulator_Full3v3AutoBattleCompletesWithCombosAndTimeline()
        {
            var sim = CreateSimulator(seed: 1337);
            var heroes = CreatePrototypeParty();
            // Slightly boost hero levels/stats equivalent to Lv.6 adventurers facing 5F Boss Squad
            foreach (var h in heroes)
            {
                h.MaxHp = (int)(h.MaxHp * 1.6);
                h.CurrentHp = h.MaxHp;
                h.MaxMp = (int)(h.MaxMp * 1.4);
                h.CurrentMp = h.MaxMp;
                h.BaseAtk = (int)(h.BaseAtk * 1.6);
                h.BaseDef = (int)(h.BaseDef * 1.3);
            }

            var enemies = CreateBossSquad();
            sim.StartBattle(heroes, enemies);

            var timeline = sim.GetUpcomingTimeline(6);
            Assert.That(timeline.Count, Is.EqualTo(6));
            Assert.That(timeline[0].IsCurrentTurn, Is.True);

            var summary = sim.RunToCompletionWithAI();

            Assert.That(summary.Outcome, Is.Not.EqualTo(BattleOutcome.Ongoing), "Battle must finish within MaxTurnsGuard");
            Assert.That(summary.TotalTurnsExecuted, Is.GreaterThan(3));
            Assert.That(summary.TotalDamageByHeroes, Is.GreaterThan(0));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.BattleStarted), Is.True);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.BattleEnded), Is.True);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.FeverBadgeAdded), Is.True);
        }

        [Test]
        public void CombatSimulator_FeverBurstTriggersOnUltimateAndAppliesPartyEffects()
        {
            var sim = CreateSimulator(seed: 7);
            var heroes = CreatePrototypeParty();
            heroes[0].BaseSpd = 200; // Paladin acts first
            var enemies = CreateBossSquad();

            sim.StartBattle(heroes, enemies);

            // Fill 5 Fever slots (4x Guard + 1x Crit -> Iron Bulwark: 25% party shield)
            sim.Fever.AddBadge(FeverBadgeType.Guard);
            sim.Fever.AddBadge(FeverBadgeType.Guard);
            sim.Fever.AddBadge(FeverBadgeType.Guard);
            sim.Fever.AddBadge(FeverBadgeType.Guard);
            sim.Fever.AddBadge(FeverBadgeType.Crit);
            Assert.That(sim.Fever.IsReady, Is.True);

            heroes[0].CurrentMp = heroes[0].MaxMp + 50; // ensure enough MP for SpecialSkill on 5F
            heroes[0].MaxMp = heroes[0].CurrentMp;
            bool ok = sim.ExecuteHeroAction(heroes[0], heroes[0].SpecialSkill!, 0);

            Assert.That(ok, Is.True);
            Assert.That(sim.Fever.Badges.Count, Is.EqualTo(0), "Fever slots must reset after Ultimate burst");
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.FeverTriggered), Is.True);
            Assert.That(heroes[1].CurrentShieldTotal, Is.GreaterThan(0), "Iron Bulwark must grant party shield");
        }

        [Test]
        public void CombatSimulator_DamageFormulaAppliesBurnFreezePierceAndShieldBlock()
        {
            var sim = CreateSimulator(seed: 1);

            // Base DEF 100 on 1F (K=300): normal vs burn (-50% DEF) vs freeze (+40% DEF)
            var neutral = sim.CalculateDamage(100, 100, new List<StatusEffectState>(), isCrit: false);
            var burned = sim.CalculateDamage(100, 100, new List<StatusEffectState> { new StatusEffectState { Type = StatusEffectType.Burn, TurnsLeft = 2 } }, isCrit: false);
            var frozen = sim.CalculateDamage(100, 100, new List<StatusEffectState> { new StatusEffectState { Type = StatusEffectType.Freeze, TurnsLeft = 1 } }, isCrit: false);

            Assert.That(burned.ActualDamage, Is.GreaterThan(neutral.ActualDamage), "Burn must reduce DEF by 50%");
            Assert.That(frozen.ActualDamage, Is.LessThan(neutral.ActualDamage), "Freeze must boost DEF by 40%");

            var shieldedEffects = new List<StatusEffectState>
            {
                new StatusEffectState { Type = StatusEffectType.Shield, TurnsLeft = 2, TotalTurns = 2, Magnitude = 500 }
            };
            var blocked = sim.CalculateDamage(100, 0, shieldedEffects, isCrit: false);
            Assert.That(blocked.IsBlock, Is.True);
            Assert.That(blocked.ActualDamage, Is.EqualTo(0));
            Assert.That(blocked.AbsorbedByShield, Is.GreaterThan(0));
        }

        private CombatSimulator CreateSimulator(int seed)
        {
            return new CombatSimulator(
                new ComboResolver(_bundle.Combos),
                new FeverSystem(_bundle.FeverConfig),
                new SmartBattleAI(),
                new CombatConfig { DungeonFloor = 5, BasicAttackMpGain = 8, BossCanChargeSolo = true },
                new SeededRandomProvider(seed));
        }

        private CombatUnitState CreateHero(string classId, string instanceId, PositionSlot pos)
        {
            return CombatUnitState.FromClassDef(_bundle.Classes[classId], instanceId, positionOverride: pos);
        }

        private List<CombatUnitState> CreatePrototypeParty()
        {
            return new List<CombatUnitState>
            {
                CreateHero("paladin", "hero_paladin", PositionSlot.Front),
                CreateHero("assassin", "hero_assassin", PositionSlot.Mid),
                CreateHero("elementalist", "hero_elementalist", PositionSlot.Back)
            };
        }

        private List<CombatUnitState> CreateBossSquad()
        {
            var bossMech = _bundle.PrototypeEncounter.BossMechanics;
            return new List<CombatUnitState>
            {
                CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_dread_knight"], "mon_0", PositionSlot.Front, bossMech),
                CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_stalker"], "mon_1", PositionSlot.Front, bossMech),
                CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_void_overlord"], "mon_2", PositionSlot.Back, bossMech)
            };
        }

        private static string ResolveJsonDirectory([CallerFilePath] string testFilePath = "")
        {
            if (!string.IsNullOrEmpty(testFilePath))
            {
                var editModeDir = Directory.GetParent(testFilePath); // Tests/EditMode
                var projectDir = editModeDir?.Parent?.Parent;        // _Project
                if (projectDir != null)
                {
                    string bySourcePath = Path.Combine(projectDir.FullName, "Data", "Json");
                    if (Directory.Exists(bySourcePath)) return bySourcePath;
                }
            }

            string[] roots = { Directory.GetCurrentDirectory(), AppDomain.CurrentDomain.BaseDirectory };
            foreach (var start in roots)
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    string candidate0 = Path.Combine(dir.FullName, "intoTheAbyss", "Assets", "_Project", "Data", "Json");
                    if (Directory.Exists(candidate0)) return candidate0;

                    string candidate1 = Path.Combine(dir.FullName, "unity-prototype", "Assets", "_Project", "Data", "Json");
                    if (Directory.Exists(candidate1)) return candidate1;

                    string candidate2 = Path.Combine(dir.FullName, "Assets", "_Project", "Data", "Json");
                    if (Directory.Exists(candidate2)) return candidate2;

                    dir = dir.Parent;
                }
            }

            throw new DirectoryNotFoundException("Could not locate Assets/_Project/Data/Json directory.");
        }
    }
}
