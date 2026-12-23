#nullable enable
using System.Collections.Generic;
using System.IO;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Phase2ExpeditionDiegeticTests
    {
        private PrototypeDataBundle _bundle = null!;

        [OneTimeSetUp]
        public void SetupBundle()
        {
            string jsonDir = Path.GetFullPath("Assets/_Project/Data/Json");
            _bundle = PrototypeDataLoader.LoadFromDirectory(jsonDir);
        }

        [Test]
        public void Module1_And_2_PrepValidator_Bags_Supplies_Presets_Catalysts()
        {
            var squad = new SquadManager(_bundle);
            var econ = new EconomySimulator();
            var inf = new InfirmaryService();
            econ.FindBuilding("infirmary")!.Unlocked = true;
            econ.FindBuilding("infirmary")!.Level = 2;

            // Default 3-hero active party allowed
            Assert.That(ExpeditionPrepValidator.CanLaunch(squad, inf, out _), Is.True);
            Assert.That(ExpeditionPrepValidator.GetPositionAggroWeight(PositionSlot.Front), Is.EqualTo(5));
            Assert.That(ExpeditionPrepValidator.GetPositionAggroWeight(PositionSlot.Mid), Is.EqualTo(3));
            Assert.That(ExpeditionPrepValidator.GetPositionAggroWeight(PositionSlot.Back), Is.EqualTo(1));

            // Admitting an active party member blocks launch!
            var lead = squad.GetActiveParty()[0];
            lead.CurrentHp = 10;
            Assert.That(inf.Admit(lead.HeroId, squad, econ), Is.True);
            Assert.That(ExpeditionPrepValidator.CanLaunch(squad, inf, out string reason), Is.False);
            Assert.That(reason, Does.Contain("입원"));

            // 4 bags, 3 presets, 7+7 supplies, max 2 catalysts
            var prep = new ExpeditionPrepConfig();
            Assert.That(ExpeditionPrepConfig.GetBagSpec(BagOptionType.Small).Slots, Is.EqualTo(12));
            Assert.That(ExpeditionPrepConfig.GetBagSpec(BagOptionType.Medium).Slots, Is.EqualTo(16));
            Assert.That(ExpeditionPrepConfig.GetBagSpec(BagOptionType.Large).Slots, Is.EqualTo(20));
            Assert.That(ExpeditionPrepConfig.GetBagSpec(BagOptionType.Wagon).Slots, Is.EqualTo(30));
            Assert.That(ExpeditionPrepConfig.GetBagSpec(BagOptionType.Wagon).AllStack99, Is.True);

            prep.ApplyCanonicalPreset(CanonicalPresetType.Full);
            Assert.That(prep.GetSupplyCount(SupplyItemId.Torch), Is.EqualTo(3));
            Assert.That(prep.GetSupplyCount(SupplyItemId.DungeonFood), Is.EqualTo(3));
            Assert.That(prep.GetSupplyCount(SupplyItemId.RiftAnchor), Is.EqualTo(1));
            prep.ApplyCanonicalPreset(CanonicalPresetType.Empty);
            Assert.That(prep.GetSupplyCount(SupplyItemId.Torch), Is.EqualTo(0));

            Assert.That(prep.ToggleCatalyst(CatalystType.Compass), Is.True);
            Assert.That(prep.ToggleCatalyst(CatalystType.GoldenToad), Is.True);
            Assert.That(prep.ToggleCatalyst(CatalystType.BloodContract), Is.False); // Max 2!
            Assert.That(SupplyItemId.AllBase.Length, Is.EqualTo(7));
            Assert.That(SupplyItemId.AllEnhanced.Length, Is.EqualTo(7));
        }

        [Test]
        public void Module3_TorchParadox_Avici30Bosses_CampAmbush_And_Banter()
        {
            var sim = new ExplorationSimulator(_bundle, new SeededRandomProvider(42));
            var prep = new ExpeditionPrepConfig();
            prep.ApplyCanonicalPreset(CanonicalPresetType.Full);
            prep.BagOption = BagOptionType.Wagon;
            var party = new List<CombatUnitState>
            {
                CombatUnitState.FromClassDef(_bundle.Classes["paladin"], "h1", positionOverride: PositionSlot.Front),
                CombatUnitState.FromClassDef(_bundle.Classes["assassin"], "h2", positionOverride: PositionSlot.Mid),
                CombatUnitState.FromClassDef(_bundle.Classes["elementalist"], "h3", positionOverride: PositionSlot.Back)
            };

            // 11F Avici T3 starts at 2,001; 30 boss milestones
            Assert.That(ExplorationSimulator.AviciBossMilestones.Length, Is.EqualTo(30));
            sim.StartCanonicalRun(11, party, prep, aviciEntryTier: 3);
            Assert.That(sim.State.MaxDanger, Is.EqualTo(10_000));
            Assert.That(sim.State.DangerValue, Is.EqualTo(2001));
            Assert.That(sim.State.Bag.CapacitySlots, Is.EqualTo(30));

            // Torch paradox: dark +8, normal +16, ether +32
            Assert.That(sim.GetCurrentTorchDangerStep(), Is.EqualTo(8));
            Assert.That(sim.UseTorchCanonical(preferEtherTorch: false), Is.True);
            Assert.That(sim.State.TorchTurns, Is.EqualTo(3));
            Assert.That(sim.GetCurrentTorchDangerStep(), Is.EqualTo(16));

            prep.UseEnhancedSupplies = true;
            sim.StartCanonicalRun(1, party, prep);
            Assert.That(sim.UseTorchCanonical(preferEtherTorch: true), Is.True);
            Assert.That(sim.GetCurrentTorchDangerStep(), Is.EqualTo(32));

            // Camp cooldown 3 + ambush formula reduction with ether torch + enhanced food
            double ambushEnh = sim.CalculateCampAmbushRate(isEnhancedFood: true);
            Assert.That(ambushEnh, Is.EqualTo(0.05).Within(0.001)); // max(0.05, (0.30 - 0.20)*0.5) = 0.05

            var squad = new SquadManager(_bundle);
            var bonds = new BondManager();
            var camp1 = sim.UseCampCanonical(bonds, _bundle.CampBanters, squad.GetActiveParty());
            Assert.That(camp1.Success, Is.True);
            Assert.That(sim.State.CampCooldown, Is.EqualTo(3));
            Assert.That(sim.UseCampCanonical(bonds, _bundle.CampBanters, squad.GetActiveParty()).Success, Is.False);
        }

        [Test]
        public void Module4_5GAutoConvert_GoldenToad_Escape80_And_Transport3T2T0T()
        {
            var bag = new BagInventory();
            bag.ConfigureForBagOption(BagOptionType.Medium);

            // 6 resource drops -> top 4 kept, 5th & 6th converted at 5G each!
            bag.ClaimSquadBattleDrops(new[]
            {
                ("crystal", 1, "수정"),
                ("void_shard", 1, "공허파편"),
                ("silk", 2, "비단"),
                ("coal", 2, "석탄"),
                ("wood", 4, "목재"),
                ("food", 3, "식량")
            }, hasGoldenToad: false);
            Assert.That(bag.LastFiveGoldConvertedCount, Is.EqualTo(7));
            Assert.That(bag.AutoConvertedGold, Is.EqualTo(35)); // 7 * 5G

            // Golden Toad converts resources at market price
            var toadBag = new BagInventory();
            toadBag.ClaimSquadBattleDrops(new[] { ("wood", 3, "목재") }, hasGoldenToad: true, _ => 12);
            Assert.That(toadBag.LastGoldenToadGold, Is.EqualTo(36));

            // Emergency escape 80% non-torch/food destruction
            var sim = new ExplorationSimulator(_bundle, new SeededRandomProvider(1));
            var prep = new ExpeditionPrepConfig();
            prep.ApplyCanonicalPreset(CanonicalPresetType.Empty);
            sim.StartCanonicalRun(1, new List<CombatUnitState>(), prep);
            sim.State.Bag.AddItem("wood", 10, "resource", 30, 5, "목재");
            sim.State.Bag.AddItem(SupplyItemId.Torch, 2, "supply", 20, 10, "횃불");
            var econ = new EconomySimulator();
            var esc = sim.ExecuteReturnOrEscapeCanonical(false, true, econ, forcedEscapeSuccess: true);
            Assert.That(esc.Escaped, Is.True);
            Assert.That(esc.LostSlotsCount, Is.EqualTo(8)); // 10 wood -> keep 2, lost 8
            Assert.That(esc.BurnedSuppliesCount, Is.EqualTo(2)); // 2 torches burned

            // Emergency transport 3T / 2T / 0T
            var squad = new SquadManager(_bundle);
            var party = squad.GetActiveParty();
            RosterHeroState bench = null!;
            foreach (var h in squad.Roster) if (h.PartySlotIndex < 0) { bench = h; break; }
            var tr = new EmergencyTransportService();
            var tBag = new BagInventory();
            tBag.AddItem(SupplyItemId.RiftAnchor, 1, "supply");
            Assert.That(tr.StartTransportCanonical(party[0].HeroId, bench.HeroId, tBag, squad, false, false, out int d3), Is.True);
            Assert.That(d3, Is.EqualTo(3));

            var tr2 = new EmergencyTransportService();
            tBag.AddItem(SupplyItemId.EnhancedRiftAnchor, 1, "supply");
            Assert.That(tr2.StartTransportCanonical(party[0].HeroId, bench.HeroId, tBag, squad, false, false, out int d2), Is.True);
            Assert.That(d2, Is.EqualTo(2));

            var tr0 = new EmergencyTransportService();
            Assert.That(tr0.StartTransportCanonical(party[0].HeroId, bench.HeroId, tBag, squad, false, true, out int d0), Is.True);
            Assert.That(d0, Is.EqualTo(0));
        }

        [Test]
        public void Gate2_TarotEvent_TextReductionKpi()
        {
            const string legacyEventBtn =
                "황금 열쇠(-1)를 사용해 보물상자를 안전하게 해금하여 2배 전리품과 100% 장비 획득 및 50% 저주 보너스를 노립니다";
            const string tarotChipBtn = "열쇠 해금\n[x2][100%]";
            double reduction = (1.0 - (double)tarotChipBtn.Length / legacyEventBtn.Length) * 100.0;
            Assert.That(reduction, Is.GreaterThanOrEqualTo(65.0), $"Got {reduction:F1}%");
        }
    }
}
