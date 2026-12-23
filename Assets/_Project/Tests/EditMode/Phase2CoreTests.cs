#nullable enable
using System;
using System.IO;
using System.Runtime.CompilerServices;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;
using LimboTales.Core.Persistence;
using LimboTales.Core.Squad;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Phase2CoreTests
    {
        private PrototypeDataBundle _bundle = null!;

        [SetUp]
        public void SetUp()
        {
            _bundle = PrototypeDataLoader.LoadFromDirectory(ResolveJsonDirectory());
        }

        [Test]
        public void All36Classes_LoadAndBuildValidCombatUnits()
        {
            Assert.That(_bundle.Classes.Count, Is.EqualTo(36));

            int tier0 = 0, tier1 = 0, tier2 = 0, tier3 = 0;
            foreach (var cls in _bundle.Classes.Values)
            {
                if (cls.Tier == 0) tier0++;
                else if (cls.Tier == 1) tier1++;
                else if (cls.Tier == 2) tier2++;
                else if (cls.Tier == 3) tier3++;

                var unit = CombatUnitState.FromClassDef(cls, "test_" + cls.Id);
                Assert.That(unit.MaxHp, Is.GreaterThan(0), $"Class {cls.Id} MaxHp <= 0");
                Assert.That(unit.Skills.Count, Is.GreaterThan(0), $"Class {cls.Id} has no skills");
            }

            Assert.That(tier0, Is.EqualTo(6));
            Assert.That(tier1, Is.EqualTo(12));
            Assert.That(tier2, Is.EqualTo(12));
            Assert.That(tier3, Is.EqualTo(6));
        }

        [Test]
        public void Floors1To11_CatalogEventsAndBossEncountersValid()
        {
            Assert.That(FloorEncounterCatalog.MaxFloor, Is.EqualTo(11));
            var rng = new SeededRandomProvider(12345);

            for (int floor = 1; floor <= FloorEncounterCatalog.MaxFloor; floor++)
            {
                var entry = FloorEncounterCatalog.GetFloor(floor);
                Assert.That(entry.Floor, Is.EqualTo(floor));
                Assert.That(entry.Name, Is.Not.Empty);
                Assert.That(_bundle.Monsters.ContainsKey(entry.BossId), Is.True, $"Missing boss '{entry.BossId}' for floor {floor}");

                for (int m = 0; m < entry.NormalMonsterPool.Length; m++)
                {
                    string monsterId = entry.NormalMonsterPool[m];
                    Assert.That(_bundle.Monsters.ContainsKey(monsterId), Is.True, $"Missing monster '{monsterId}' on floor {floor}");
                }

                var ev = FloorEncounterCatalog.PickFloorEvent(floor, rng);
                Assert.That(ev.Floor, Is.EqualTo(floor), $"Event '{ev.Id}' mismatched floor {floor}");
                Assert.That(ev.Options.Count, Is.GreaterThanOrEqualTo(2));

                var bossEnc = FloorEncounterCatalog.BuildBossEncounter(floor, false, _bundle);
                Assert.That(bossEnc.IsBoss, Is.True);
                Assert.That(bossEnc.MonsterIds.Contains(entry.BossId), Is.True);
            }
        }

        [Test]
        public void SaveStateSerializer_RoundTripsEconomySquadAndFloorProgressLosslessly()
        {
            var econ1 = new EconomySimulator();
            econ1.DepositExpeditionLoot(4200, 350, 260, 95);
            econ1.TryKindleBonfire();
            econ1.TryUpgradeBuilding("cabin");
            econ1.TryUpgradeBuilding("quarry");

            var squad1 = new SquadManager(_bundle);
            Assert.That(squad1.AssignToPartySlot("hero_vanguard", 0), Is.True);
            Assert.That(squad1.EquipItem("hero_vanguard", "wpn_war_cleaver"), Is.True);
            Assert.That(squad1.TryPromoteHero("hero_vanguard", "berserker", econ1), Is.True);
            Assert.That(squad1.TryPromoteHero("hero_vanguard", "valhalla_blade", econ1), Is.True);
            Assert.That(squad1.TryPromoteHero("hero_vanguard", "valhalla_warlord", econ1), Is.True);

            var captured = SaveStateSerializer.Capture(econ1, squad1, selectedExpeditionFloor: 10, highestClearedFloor: 9, savedUnixSeconds: 1735689600);
            string json = SaveStateSerializer.ToJson(captured);
            var parsed = SaveStateSerializer.FromJson(json);

            var econ2 = new EconomySimulator();
            var squad2 = new SquadManager(_bundle);
            SaveStateSerializer.Apply(parsed, econ2, squad2);

            Assert.That(parsed.SelectedExpeditionFloor, Is.EqualTo(10));
            Assert.That(parsed.HighestClearedFloor, Is.EqualTo(9));
            Assert.That(parsed.SavedUnixSeconds, Is.EqualTo(1735689600));

            Assert.That(econ2.Resources.Gold, Is.EqualTo(econ1.Resources.Gold));
            Assert.That(econ2.Resources.Wood, Is.EqualTo(econ1.Resources.Wood));
            Assert.That(econ2.Resources.Stone, Is.EqualTo(econ1.Resources.Stone));
            Assert.That(econ2.Resources.Ether, Is.EqualTo(econ1.Resources.Ether));
            Assert.That(econ2.BonfireWarmthActive, Is.EqualTo(econ1.BonfireWarmthActive));
            Assert.That(econ2.BonfireWarmthStacks, Is.EqualTo(econ1.BonfireWarmthStacks));
            Assert.That(econ2.FindBuilding("cabin")!.Level, Is.EqualTo(econ1.FindBuilding("cabin")!.Level));
            Assert.That(econ2.FindBuilding("quarry")!.Unlocked, Is.True);
            Assert.That(econ2.FindBuilding("quarry")!.Level, Is.EqualTo(1));

            var hero2 = squad2.FindHero("hero_vanguard")!;
            Assert.That(hero2.ClassId, Is.EqualTo("valhalla_warlord"));
            Assert.That(hero2.PartySlotIndex, Is.EqualTo(0));
            Assert.That(hero2.EquippedWeaponId, Is.EqualTo("wpn_war_cleaver"));
        }

        [Test]
        public void SquadManager_FullPromotionChain_T0ToT1ToT2ToT3Works()
        {
            var econ = new EconomySimulator();
            econ.DepositExpeditionLoot(1500, 0, 0, 0); // Starts with 500 + 1500 = 2000G
            var squad = new SquadManager(_bundle);

            Assert.That(squad.GetPromotionGoldCost("hero_vanguard"), Is.EqualTo(200));
            Assert.That(squad.TryPromoteHero("hero_vanguard", "berserker", econ), Is.True);
            Assert.That(econ.Resources.Gold, Is.EqualTo(1800));

            Assert.That(squad.GetPromotionGoldCost("hero_vanguard"), Is.EqualTo(450));
            Assert.That(squad.TryPromoteHero("hero_vanguard", "valhalla_blade", econ), Is.True);
            Assert.That(econ.Resources.Gold, Is.EqualTo(1350));

            Assert.That(squad.GetPromotionGoldCost("hero_vanguard"), Is.EqualTo(800));
            Assert.That(squad.TryPromoteHero("hero_vanguard", "valhalla_warlord", econ), Is.True);
            Assert.That(econ.Resources.Gold, Is.EqualTo(550));

            var hero = squad.FindHero("hero_vanguard")!;
            Assert.That(hero.ClassId, Is.EqualTo("valhalla_warlord"));
            Assert.That(squad.GetAvailablePromotions("hero_vanguard").Count, Is.EqualTo(0));
            Assert.That(squad.GetComputedStats("hero_vanguard").Hp, Is.GreaterThan(1000));
        }

        private static string ResolveJsonDirectory([CallerFilePath] string callerPath = "")
        {
            string testDir = Path.GetDirectoryName(callerPath)!;
            return Path.GetFullPath(Path.Combine(testDir, "..", "..", "Data", "Json"));
        }
    }
}
