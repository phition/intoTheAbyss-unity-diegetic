#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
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
    public sealed class Phase1CoreTests
    {
        private PrototypeDataBundle _bundle = null!;

        [SetUp]
        public void SetUp()
        {
            _bundle = PrototypeDataLoader.LoadFromDirectory(ResolveJsonDirectory());
        }

        [Test]
        public void FullJsonExport_LoadsAllClassesMonstersAndFloor1To5Bosses()
        {
            Assert.That(_bundle.Classes.Count, Is.GreaterThanOrEqualTo(18));
            Assert.That(_bundle.Monsters.Count, Is.GreaterThanOrEqualTo(20));
            Assert.That(_bundle.Combos.Count, Is.GreaterThanOrEqualTo(4));

            for (int floor = 1; floor <= 5; floor++)
            {
                var cat = FloorEncounterCatalog.GetFloor(floor);
                if (floor < 5)
                    Assert.That(_bundle.Monsters.ContainsKey(cat.BossId), Is.True, $"Missing boss {cat.BossId}");
                else
                    Assert.That(_bundle.Monsters.ContainsKey("monster_void_overlord"), Is.True);
            }
        }

        [Test]
        public void ExplorationSimulator_RunsStepsEventsSuppliesAndBattlePersistence()
        {
            var sim = new ExplorationSimulator(_bundle, new SeededRandomProvider(42));
            var party = CreateTestParty(1.6);
            sim.StartFloorRun(1, party);

            Assert.That(sim.State.Floor, Is.EqualTo(1));
            Assert.That(sim.State.TorchPercent, Is.EqualTo(100));

            // Advance until boss portal or 12 steps
            int guard = 0;
            bool sawNonEmpty = false;
            while (!sim.State.AtBossPortal && guard++ < 15)
            {
                var res = sim.AdvanceStep();
                if (res.NodeType == ExplorationNodeType.Event)
                {
                    sawNonEmpty = true;
                    var evOpt = res.TriggeredEvent!.Options[0].Id;
                    var evRes = sim.ResolveEventOption(evOpt);
                    if (evRes.PendingBattle != null)
                    {
                        var postHeroes = CreateTestParty(1.6);
                        postHeroes[0].CurrentHp = Math.Max(1, postHeroes[0].MaxHp / 2);
                        sim.ApplyBattleResult(BattleOutcome.Victory, postHeroes);
                    }
                }
                else if (res.PendingBattle != null)
                {
                    sawNonEmpty = true;
                    var postHeroes = CreateTestParty(1.6);
                    postHeroes[0].CurrentHp = Math.Max(1, postHeroes[0].MaxHp - 80);
                    int goldBefore = sim.State.Resources.Gold;
                    sim.ApplyBattleResult(BattleOutcome.Victory, postHeroes);
                    Assert.That(sim.State.Resources.Gold, Is.GreaterThan(goldBefore));
                    Assert.That(sim.State.Party[0].CurrentHp, Is.EqualTo(postHeroes[0].CurrentHp));
                }
                else if (res.NodeType == ExplorationNodeType.Treasure)
                {
                    sawNonEmpty = true;
                }
            }

            Assert.That(sawNonEmpty, Is.True);
            Assert.That(sim.State.AtBossPortal, Is.True);

            // Supply usage
            sim.State.Party[0].CurrentHp = Math.Max(1, sim.State.Party[0].MaxHp / 2);
            int hpBeforePotion = sim.State.Party[0].CurrentHp;
            Assert.That(sim.UsePotion(), Is.True);
            Assert.That(sim.State.Party[0].CurrentHp, Is.GreaterThan(hpBeforePotion));

            int torchBefore = sim.State.TorchPercent;
            if (torchBefore < 100)
            {
                Assert.That(sim.UseTorch(), Is.True);
                Assert.That(sim.State.TorchPercent, Is.GreaterThan(torchBefore));
            }
            Assert.That(sim.UseCamp(), Is.True);

            // Enter Boss Portal & Defeat Boss
            var bossEnc = sim.EnterBossPortal(false);
            Assert.That(bossEnc.IsBoss, Is.True);
            sim.ApplyBattleResult(BattleOutcome.Victory, sim.State.Party);
            Assert.That(sim.State.BossDefeated, Is.True);
        }

        [Test]
        public void EconomySimulator_Models13FacilitiesUpgradesAndOfflineSettlement()
        {
            var econ = new EconomySimulator();
            Assert.That(econ.Buildings.Count, Is.EqualTo(13));

            int goldBefore = econ.Resources.Gold;
            Assert.That(econ.TryUpgradeBuilding("quarry"), Is.True);
            var quarry = econ.FindBuilding("quarry");
            Assert.That(quarry, Is.Not.Null);
            Assert.That(quarry!.Unlocked, Is.True);
            Assert.That(quarry.Level, Is.EqualTo(1));
            Assert.That(econ.Resources.Gold, Is.LessThan(goldBefore));

            var report = econ.CalculateOfflineSettlement(3600.0, applyToResources: true);
            Assert.That(report.BonfireWarmthApplied, Is.True);
            Assert.That(report.GoldGained, Is.GreaterThan(0));
            Assert.That(report.WoodGained, Is.GreaterThan(0));
            Assert.That(report.StoneGained, Is.GreaterThan(0));
        }

        [Test]
        public void EconomySimulator_KindleBonfireAndDepositExpeditionLootWork()
        {
            var econ = new EconomySimulator();
            int stacksBefore = econ.BonfireWarmthStacks;
            int woodBefore = econ.Resources.Wood;
            Assert.That(econ.TryKindleBonfire(), Is.True);
            Assert.That(econ.BonfireWarmthStacks, Is.EqualTo(stacksBefore + 1));
            Assert.That(econ.Resources.Wood, Is.EqualTo(woodBefore - 10));

            int goldBefore = econ.Resources.Gold;
            econ.DepositExpeditionLoot(250, 15, 10, 8);
            Assert.That(econ.Resources.Gold, Is.EqualTo(goldBefore + 250));
            Assert.That(econ.Resources.Ether, Is.EqualTo(15 + 8));
            Assert.That(EconomySimulator.GetBuildingDistrict("bonfire"), Is.EqualTo("생산"));
            Assert.That(EconomySimulator.GetBuildingDistrict("blacksmith"), Is.EqualTo("군사"));
            Assert.That(EconomySimulator.GetBuildingDistrict("arenaGate"), Is.EqualTo("외곽"));
        }

        [Test]
        public void SquadManager_AutoEquipFormationSynergyAndPromotionWork()
        {
            var squad = new SquadManager(_bundle);
            var econ = new EconomySimulator();
            Assert.That(squad.Roster.Count, Is.EqualTo(6));
            Assert.That(squad.Inventory.Count, Is.EqualTo(14));
            Assert.That(squad.GetActiveParty().Count, Is.EqualTo(3));

            var vanguardBefore = squad.GetComputedStats("hero_vanguard");
            int equipped = squad.AutoEquipHero("hero_vanguard");
            Assert.That(equipped, Is.EqualTo(3));
            var vanguardAfter = squad.GetComputedStats("hero_vanguard");
            Assert.That(vanguardAfter.Atk, Is.GreaterThan(vanguardBefore.Atk));

            int goldBefore = econ.Resources.Gold;
            var promos = squad.GetAvailablePromotions("hero_vanguard");
            Assert.That(promos.Count, Is.EqualTo(2));
            Assert.That(squad.TryPromoteHero("hero_vanguard", "berserker", econ, 200), Is.True);
            Assert.That(econ.Resources.Gold, Is.EqualTo(goldBefore - 200));
            Assert.That(squad.FindHero("hero_vanguard")!.ClassId, Is.EqualTo("berserker"));

            Assert.That(squad.AssignToPartySlot("hero_vanguard", 0), Is.True);
            Assert.That(squad.GetActiveParty()[0].HeroId, Is.EqualTo("hero_vanguard"));
            Assert.That(squad.EvaluateActiveSynergies().Count, Is.GreaterThanOrEqualTo(1));
            var combatParty = squad.BuildCombatParty();
            Assert.That(combatParty.Count, Is.EqualTo(3));
            Assert.That(combatParty[0].SourceDefId, Is.EqualTo("berserker"));
        }

        [Test]
        public void SquadManager_All18Tier0AndTier1ClassesBuildValidCombatUnits()
        {
            string[] tier01Ids =
            {
                "squire", "paladin", "guardian",
                "rogue", "assassin", "duelist",
                "apprentice", "elementalist", "arcane_scholar",
                "acolyte", "bishop", "war_priest",
                "vanguard", "berserker", "warlord",
                "gunner", "tactical_gunner", "sharpshooter"
            };

            foreach (string id in tier01Ids)
            {
                Assert.That(_bundle.Classes.ContainsKey(id), Is.True, $"Missing Tier 0/1 class: {id}");
                var unit = CombatUnitState.FromClassDef(_bundle.Classes[id], $"unit_{id}", positionOverride: _bundle.Classes[id].DefaultPosition);
                Assert.That(unit.MaxHp, Is.GreaterThan(0));
                Assert.That(unit.Skills.Count, Is.GreaterThanOrEqualTo(1));
            }
        }

        [Test]
        public void BalanceSimulationBot_Simulates100BattlesAcrossFloors1To5InUnder2Seconds()
        {
            var sw = Stopwatch.StartNew();
            var resolver = new ComboResolver(_bundle.Combos);
            var fever = new FeverSystem(_bundle.FeverConfig);
            var ai = new SmartBattleAI();
            int totalWins = 0;

            for (int i = 0; i < 100; i++)
            {
                int floor = (i % 5) + 1;
                var rng = new SeededRandomProvider(1000 + i);
                bool bossBattle = (i % 5 == 4);
                var enc = bossBattle
                    ? FloorEncounterCatalog.BuildBossEncounter(floor, false, _bundle)
                    : FloorEncounterCatalog.BuildSkirmishEncounter(floor, rng, _bundle);

                var sim = new CombatSimulator(resolver, fever, ai, new CombatConfig
                {
                    DungeonFloor = floor,
                    BasicAttackMpGain = 8,
                    BossCanChargeSolo = true
                }, rng);

                var heroes = CreateTestParty(1.6);
                var enemies = new List<CombatUnitState>();
                for (int m = 0; m < enc.MonsterIds.Count; m++)
                {
                    var def = _bundle.Monsters[enc.MonsterIds[m]];
                    bool isBoss = def.Type == MonsterType.Boss;
                    enemies.Add(CombatUnitState.FromMonsterDef(
                        def,
                        $"sim_m_{m}",
                        isBoss || (enc.MonsterIds.Count >= 3 && m == enc.MonsterIds.Count - 1) ? PositionSlot.Back : PositionSlot.Front,
                        isBoss ? _bundle.PrototypeEncounter.BossMechanics : null));
                }

                sim.StartBattle(heroes, enemies);
                while (sim.Outcome == BattleOutcome.Ongoing)
                {
                    if (sim.IsCurrentTurnSkipped) sim.AdvanceIfTurnSkipped();
                    else sim.ExecuteCurrentTurnWithAI();
                }

                if (sim.Outcome == BattleOutcome.Victory) totalWins++;
            }

            sw.Stop();
            Assert.That(sw.ElapsedMilliseconds, Is.LessThan(2000), $"100 battles took {sw.ElapsedMilliseconds}ms");
            Assert.That(totalWins, Is.GreaterThan(50), $"Expected >50 wins out of 100, got {totalWins}");
        }

        private List<CombatUnitState> CreateTestParty(double scale)
        {
            var list = new List<CombatUnitState>
            {
                CombatUnitState.FromClassDef(_bundle.Classes["paladin"], "hero_paladin", positionOverride: PositionSlot.Front),
                CombatUnitState.FromClassDef(_bundle.Classes["assassin"], "hero_assassin", positionOverride: PositionSlot.Mid),
                CombatUnitState.FromClassDef(_bundle.Classes["elementalist"], "hero_elementalist", positionOverride: PositionSlot.Back)
            };
            foreach (var h in list)
            {
                h.MaxHp = Math.Max(1, (int)Math.Round(h.MaxHp * scale));
                h.CurrentHp = h.MaxHp;
                h.MaxMp = Math.Max(1, (int)Math.Round(h.MaxMp * 1.4));
                h.CurrentMp = h.MaxMp;
                h.BaseAtk = Math.Max(1, (int)Math.Round(h.BaseAtk * scale));
                h.BaseDef = Math.Max(0, (int)Math.Round(h.BaseDef * 1.3));
            }
            return list;
        }

        private static string ResolveJsonDirectory([CallerFilePath] string callerPath = "")
        {
            string testDir = Path.GetDirectoryName(callerPath)!;
            return Path.GetFullPath(Path.Combine(testDir, "..", "..", "Data", "Json"));
        }
    }
}
