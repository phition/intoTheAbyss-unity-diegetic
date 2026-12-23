#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;
using LimboTales.Core.Progression;
using LimboTales.Core.Squad;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Wave3InternalSystemsTests
    {
        private PrototypeDataBundle _bundle = null!;

        [OneTimeSetUp]
        public void SetupBundle()
        {
            string jsonDir = Path.GetFullPath("Assets/_Project/Data/Json");
            _bundle = PrototypeDataLoader.LoadFromDirectory(jsonDir);
        }

        [Test]
        public void Wave3JsonExport_LoadsFloorEventsCampBanterQuestsAndCodex()
        {
            Assert.That(_bundle.FloorEvents.Count, Is.EqualTo(25));
            Assert.That(_bundle.CampBanters.Count, Is.EqualTo(43));
            Assert.That(_bundle.Quests.Count, Is.EqualTo(52));
            Assert.That(_bundle.CodexEntries.Count, Is.EqualTo(81));
        }

        [Test]
        public void BagInventory_AutoMergesStacksConvertsOverflowAndDepositsToCitadel()
        {
            var bag = new BagInventory();
            var econ = new EconomySimulator();
            int startWood = econ.Resources.Wood;
            int startGold = econ.Resources.Gold;

            Assert.That(bag.AddItem("gold_bag", 120, "resource"), Is.True);
            Assert.That(bag.AddItem("wood", 20, "resource"), Is.True);
            Assert.That(bag.AddItem("wood", 30, "resource"), Is.True);
            Assert.That(bag.GetCount("gold"), Is.EqualTo(120));
            Assert.That(bag.GetCount("wood"), Is.EqualTo(50));
            Assert.That(bag.Slots.Count, Is.EqualTo(2));

            // Fill remaining 14 slots to test low-value overflow auto-gold conversion
            for (int i = 0; i < 14; i++)
            {
                Assert.That(bag.AddItem($"filler_{i}", 1, "loot", maxStack: 1, unitGoldValue: 10), Is.True);
            }
            Assert.That(bag.Slots.Count, Is.EqualTo(BagInventory.MaxSlots));
            Assert.That(bag.AddItem("overflow_item", 3, "loot", maxStack: 1, unitGoldValue: 25), Is.True);
            Assert.That(bag.AutoConvertedGold, Is.EqualTo(75));

            int deposited = bag.DepositAllToCitadel(econ);
            Assert.That(deposited, Is.EqualTo(170)); // 120 gold + 50 wood
            Assert.That(econ.Resources.Wood, Is.EqualTo(startWood + 50));
            Assert.That(econ.Resources.Gold, Is.EqualTo(startGold + 120 + 75));
        }

        [Test]
        public void EmergencyTransport_ConsumesRiftAnchorAndSwapsBenchHeroAfterTurns()
        {
            var squad = new SquadManager(_bundle);
            var bag = new BagInventory();
            var transport = new EmergencyTransportService();

            bag.AddItem("rift_anchor", 1, "supply");
            var leaveHero = squad.FindHero("hero_assassin")!;
            var benchHero = squad.FindHero("hero_acolyte")!;
            Assert.That(leaveHero.PartySlotIndex, Is.EqualTo(1));
            Assert.That(benchHero.PartySlotIndex, Is.EqualTo(-1));

            Assert.That(transport.StartTransport(leaveHero.HeroId, benchHero.HeroId, bag, squad), Is.True);
            Assert.That(bag.GetCount("rift_anchor"), Is.EqualTo(0));
            Assert.That(transport.Current.TurnsRemaining, Is.EqualTo(3));

            Assert.That(transport.TickStep(squad), Is.False);
            Assert.That(transport.TickStep(squad), Is.False);
            Assert.That(transport.TickStep(squad), Is.True);
            Assert.That(leaveHero.PartySlotIndex, Is.EqualTo(-1));
            Assert.That(benchHero.PartySlotIndex, Is.EqualTo(1));
        }

        [Test]
        public void AviciFloor11_ScalesMonsterLevelDynamicallyFromDanger1To10000()
        {
            Assert.That(FloorEncounterCatalog.GetAviciMonsterLevel(1), Is.EqualTo(40));
            Assert.That(FloorEncounterCatalog.GetAviciMonsterLevel(10000), Is.EqualTo(499));

            var baseDef = _bundle.Monsters["monster_abyssal_behemoth"];
            var lowScaled = FloorEncounterCatalog.CreateAviciScaledUnit(baseDef, "av_low", PositionSlot.Front, 1);
            var highScaled = FloorEncounterCatalog.CreateAviciScaledUnit(baseDef, "av_high", PositionSlot.Front, 10000);
            Assert.That(highScaled.Level, Is.EqualTo(499));
            Assert.That(highScaled.MaxHp, Is.GreaterThan(lowScaled.MaxHp * 3));
            Assert.That(highScaled.BaseAtk, Is.GreaterThan(lowScaled.BaseAtk * 3));
        }

        [Test]
        public void BondManager_TracksPairwiseBondsAlienationTraumaDropAndCampBanter()
        {
            var squad = new SquadManager(_bundle);
            var party = squad.GetActiveParty();
            var bonds = new BondManager();

            bonds.AddBond(party[0].HeroId, party[1].HeroId, 45);
            Assert.That(bonds.GetAssistRateBonus(party[0].HeroId, party[1].HeroId), Is.EqualTo(5.0));

            var partyIds = party.Select(p => p.HeroId).ToList();
            Assert.That(bonds.IsHeroAlienated(party[2].HeroId, partyIds), Is.True);

            var welcome = bonds.TriggerCampBanter(party, _bundle.CampBanters, new SeededRandomProvider(4));
            Assert.That(welcome.Category, Is.EqualTo("welcome"));
            Assert.That(welcome.Lines.Count, Is.GreaterThan(0));
            Assert.That(welcome.Lines.All(l => !l.Text.Contains("{H1}") && !l.Text.Contains("{H3}")), Is.True);
            Assert.That(bonds.GetBond(party[2].HeroId, party[0].HeroId), Is.EqualTo(8));

            int before = bonds.AddBond(party[0].HeroId, party[1].HeroId, 55); // 45 + 8 (welcome) -> clamped 100
            bonds.ApplyNearDeathTraumaBondDrop(party[0].HeroId, partyIds);
            Assert.That(bonds.GetBond(party[0].HeroId, party[1].HeroId), Is.LessThan(before));
        }

        [Test]
        public void QuestManager_TracksObjectivesClaimsEpicBranchRewardsAndPurifiesFloors()
        {
            var econ = new EconomySimulator();
            var quests = new QuestManager(_bundle);

            var first = quests.FindState("Q_MAIN_01")!;
            Assert.That(first.Status, Is.EqualTo(QuestStatus.Active));
            quests.NotifyBuildingBuilt("butchery", 1);
            Assert.That(first.Status, Is.EqualTo(QuestStatus.Completed));
            int beforeGold = econ.Resources.Gold;
            Assert.That(quests.TryClaimQuest("Q_MAIN_01", econ), Is.True);
            Assert.That(first.Status, Is.EqualTo(QuestStatus.Claimed));
            Assert.That(econ.Resources.Gold, Is.EqualTo(beforeGold + 200));

            // Epic quest 2-branch choice ("expedition") + floor purification (Q_EPIC_LORE_01 purifies Floors 1,2)
            quests.ForceCompleteForTest("Q_EPIC_CITADEL_REBUILD_01");
            int preEpicGold = econ.Resources.Gold;
            Assert.That(quests.TryClaimQuest("Q_EPIC_CITADEL_REBUILD_01", econ, "expedition"), Is.True);
            Assert.That(quests.FindState("Q_EPIC_CITADEL_REBUILD_01")!.ChosenEpicBranchId, Is.EqualTo("expedition"));
            Assert.That(econ.Resources.Gold, Is.EqualTo(preEpicGold + 1200 + 3500));

            quests.ForceCompleteForTest("Q_EPIC_LORE_01");
            Assert.That(quests.TryClaimQuest("Q_EPIC_LORE_01", econ, "domain"), Is.True);
            Assert.That(quests.IsFloorPurified(1), Is.True);
            Assert.That(quests.IsFloorPurified(2), Is.True);
            Assert.That(quests.GetPurifiedBossStatMult(1), Is.EqualTo(0.85));
        }

        [Test]
        public void CodexManager_SubmitsCollectionsAggregatesPermanentBuffsAndAppliesToCombatParty()
        {
            var econ = new EconomySimulator();
            var squad = new SquadManager(_bundle);
            var codex = new CodexManager(_bundle);

            // Prepare storage & materials for codex_foundation (500 wood, 500 stone) + codex_iron_line (400 iron, 200 coal)
            econ.FindBuilding("storage")!.Level = 4;
            econ.FindBuilding("storage")!.Unlocked = true;
            econ.Resources.Set("wood", 600);
            econ.Resources.Set("stone", 600);
            econ.Resources.Set("iron", 500);
            econ.Resources.Set("coal", 300);

            var baseline = squad.BuildCombatParty();
            Assert.That(codex.TrySubmit("codex_foundation", econ), Is.True);
            Assert.That(codex.TrySubmit("codex_iron_line", econ), Is.True);

            var sum = codex.GetTotalBonusSummary();
            Assert.That(sum.CompletedCount, Is.EqualTo(2));
            Assert.That(sum.UpkeepDiscountPct, Is.EqualTo(5));
            Assert.That(sum.Def, Is.EqualTo(10));

            var buffed = squad.BuildCombatParty(null, codex);
            Assert.That(buffed[0].BaseDef, Is.EqualTo(baseline[0].BaseDef + 10));
        }

        [Test]
        public void ExplorationSimulator_PicksExportedFloorEventsAcrossFloors1To11()
        {
            for (int f = 1; f <= 11; f++)
            {
                var ev = FloorEncounterCatalog.PickFloorEvent(f, new SeededRandomProvider(f), _bundle);
                Assert.That(ev, Is.Not.Null);
                Assert.That(ev.Floor, Is.EqualTo(f));
                Assert.That(ev.Options.Count, Is.GreaterThanOrEqualTo(1));
            }
        }
    }
}
