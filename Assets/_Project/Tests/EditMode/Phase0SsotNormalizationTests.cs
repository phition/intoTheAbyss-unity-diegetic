#nullable enable
using System.IO;
using System.Linq;
using LimboTales.Core.Citadel;
using LimboTales.Core.Combat;
using LimboTales.Core.Data;
using LimboTales.Core.Equipment;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using LimboTales.Core.UI;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Phase0SsotNormalizationTests
    {
        private PrototypeDataBundle _bundle = null!;

        [OneTimeSetUp]
        public void SetupBundle()
        {
            string jsonDir = Path.GetFullPath("Assets/_Project/Data/Json");
            _bundle = PrototypeDataLoader.LoadFromDirectory(jsonDir);
        }

        [Test]
        public void Economy_Bonfire5Stack_GatherWood_Milestones_And24hOfflineTick()
        {
            var econ = new EconomySimulator();
            Assert.That(ResourceKeys.GetCanonicalCategory("coal"), Is.EqualTo(ResourceCategory.Basic));
            Assert.That(ResourceKeys.GetCanonicalCategory("iron"), Is.EqualTo(ResourceCategory.Farming));
            Assert.That(ResourceKeys.GetCanonicalCategory(ResourceKeys.DarkEssenceKey), Is.EqualTo(ResourceCategory.Rare));

            // Bonfire 5-stack costs: 5 + 10 + 15 + 20 + 25 = 75 wood
            econ.SetBonfireStateForTest(0, 0, dailyCharges: 5);
            econ.Resources.Wood = 200;
            int spentTotal = 0;
            for (int i = 0; i < 5; i++)
            {
                int nextCost = econ.GetNextBonfireStackWoodCost();
                spentTotal += nextCost;
                Assert.That(econ.TryStokeBonfireCanonical(out _), Is.True);
            }
            Assert.That(spentTotal, Is.EqualTo(75));
            Assert.That(econ.BonfireWarmthActive, Is.True);
            Assert.That(econ.BonfireWarmthSecondsRemaining, Is.EqualTo(300.0));
            Assert.That(econ.BonfireDailyCharges, Is.EqualTo(4));

            // Extend while lit: 5 wood -> +30s (capped at 300s), no charge spent
            econ.BonfireWarmthSecondsRemaining = 250.0;
            Assert.That(econ.GetNextBonfireStackWoodCost(), Is.EqualTo(5));
            Assert.That(econ.TryStokeBonfireCanonical(out _), Is.True);
            Assert.That(econ.BonfireWarmthSecondsRemaining, Is.EqualTo(280.0));
            Assert.That(econ.BonfireDailyCharges, Is.EqualTo(4));

            // Free gather wood softlock safety
            int woodBefore = econ.Resources.Wood;
            int gained = econ.GatherWoodFree(new SeededRandomProvider(1));
            Assert.That(gained, Is.InRange(1, 3));
            Assert.That(econ.Resources.Wood, Is.EqualTo(woodBefore + gained));

            // Global milestone gates
            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 4, out _), Is.False);
            econ.FindBuilding("storage")!.Level = 3;
            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 4, out _), Is.True);
            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 7, out _), Is.False);
            econ.FindBuilding("alchemy")!.Level = 5;
            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 7, out _), Is.True);
            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 9, out _), Is.False);
            econ.FindBuilding("sanctuary")!.Level = 6;
            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 9, out _), Is.True);

            // Construction durations Lv.1..10
            Assert.That(EconomySimulator.GetCanonicalConstructionDurationSec(1), Is.EqualTo(3));
            Assert.That(EconomySimulator.GetCanonicalConstructionDurationSec(10), Is.EqualTo(60));

            // 24h cap & 30m modal threshold
            Assert.That(econ.CalculateOfflineSettlement24h(5, applyToResources: false).CappedSeconds, Is.EqualTo(0));
            var shortRep = econ.CalculateOfflineSettlement24h(1200, applyToResources: false);
            Assert.That(shortRep.ShouldShowModal, Is.False);
            var fullRep = econ.CalculateOfflineSettlement24h(100_000, applyToResources: false);
            Assert.That(fullRep.CappedSeconds, Is.EqualTo(86400));
            Assert.That(fullRep.ShouldShowModal, Is.True);
            Assert.That(fullRep.NetGained.ContainsKey("wood"), Is.True);
        }

        [Test]
        public void Equipment_CanonicalCompound_Rates_120Recipes_Awaken_Purify_Cleanse_RingMp()
        {
            // Enhance drop rates honest table (+3/+4/+5 have 5/15/25% drop)
            Assert.That(EquipmentEngine.GetEnhanceRateInfo(3).DropPct, Is.EqualTo(5));
            Assert.That(EquipmentEngine.GetEnhanceRateInfo(4).DropPct, Is.EqualTo(15));
            Assert.That(EquipmentEngine.GetEnhanceRateInfo(5).DropPct, Is.EqualTo(25));
            Assert.That(EquipmentEngine.GetForgeMaxEnhanceLevel(2), Is.EqualTo(0));
            Assert.That(EquipmentEngine.GetForgeMaxEnhanceLevel(4), Is.EqualTo(5));
            Assert.That(EquipmentEngine.GetForgeMaxEnhanceLevel(6), Is.EqualTo(8));
            Assert.That(EquipmentEngine.GetForgeMaxEnhanceLevel(7), Is.EqualTo(10));

            // 120 dynamic recipes (T1..T10 x 12)
            var recipes = EquipmentEngine.GetDynamicForgeRecipes(10, _bundle.EquipmentCatalog);
            Assert.That(recipes.Count, Is.EqualTo(120));
            var lv10Rates = EquipmentEngine.GetForgeRarityRates(10);
            Assert.That(lv10Rates.LegendaryPct, Is.EqualTo(10));

            // Single-sum enchant check & compound enhance loop
            var econ = new EconomySimulator();
            econ.Resources.Gold = 500_000;
            econ.Resources.Ether = 500;
            var squad = new SquadManager(_bundle);
            var blade = new EquipmentItemDef
            {
                Id = "canon_blade",
                Name = "심연검",
                Slot = EquipmentSlotType.Weapon,
                WeaponType = WeaponType.Sword,
                Rarity = EquipmentRarity.Rare,
                BonusAtk = 20,
                IsCorrupted = true
            };
            squad.Inventory.Add(blade);
            EquipmentEngine.RecalculateStatsCanonical(blade, _bundle.EquipmentCatalog);

            // Purify ±30% roll persists across future enhance!
            var purify = EquipmentEngine.TryPurifyCanonical(blade, econ, squad, forgeLevel: 10, new SeededRandomProvider(1), _bundle.EquipmentCatalog, forcedSuccess: true, forcedRollMultiplier: 1.25);
            Assert.That(purify.Success, Is.True);
            Assert.That(blade.BonusAtk, Is.EqualTo(25)); // 20 * 1.25 = 25
            for (int i = 0; i < 10; i++)
            {
                var enh = EquipmentEngine.TryEnhanceCanonical(blade, econ, forgeLevel: 10, new SeededRandomProvider(i), _bundle.EquipmentCatalog, forcedOutcome: "success");
                Assert.That(enh.Success, Is.True);
            }
            Assert.That(blade.EnhanceLevel, Is.EqualTo(10));
            int atkAtPlus10 = blade.BonusAtk;
            Assert.That(atkAtPlus10, Is.GreaterThan(25));

            // Enchant added EXACTLY ONCE (recalc twice must yield identical stat)
            blade.PrefixEnchantId = "pre_sharp"; // +18 ATK
            EquipmentEngine.RecalculateStatsCanonical(blade, _bundle.EquipmentCatalog);
            int afterFirst = blade.BonusAtk;
            EquipmentEngine.RecalculateStatsCanonical(blade, _bundle.EquipmentCatalog);
            Assert.That(blade.BonusAtk, Is.EqualTo(afterFirst));
            Assert.That(afterFirst, Is.EqualTo(atkAtPlus10 + 18));

            // Awakening protection shard prevents destruction
            Assert.That(EquipmentEngine.GetAwakenSuccessRatePct(0, hasAkashicCrownCore: true), Is.EqualTo(22));
            squad.AwakeningProtectionShards = 3;
            var protectedRes = EquipmentEngine.TryAwakenCanonical(blade, econ, squad, 10, false, new SeededRandomProvider(1), _bundle.EquipmentCatalog, forcedSuccess: false);
            Assert.That(protectedRes.Outcome, Is.EqualTo("protected"));
            Assert.That(squad.AwakeningProtectionShards, Is.EqualTo(0));
            Assert.That(squad.Inventory.Contains(blade), Is.True);

            // Awakening success burns +10 pure stats into BaseStats and resets EnhanceLevel to 0
            var awkRes = EquipmentEngine.TryAwakenCanonical(blade, econ, squad, 10, false, new SeededRandomProvider(1), _bundle.EquipmentCatalog, forcedSuccess: true);
            Assert.That(awkRes.Success, Is.True);
            Assert.That(blade.AwakeningLevel, Is.EqualTo(1));
            Assert.That(blade.EnhanceLevel, Is.EqualTo(0));
            Assert.That(blade.Name, Does.StartWith("[★1각성]"));

            // CleanseEnchant preserves [★1각성] prefix
            Assert.That(EquipmentEngine.TryCleanseEnchant(blade, econ, _bundle.EquipmentCatalog), Is.True);
            Assert.That(blade.Name, Does.StartWith("[★1각성]"));
            Assert.That(blade.PrefixEnchantId, Is.Empty);

            // Ring MP multiplier uses EnhanceLevel
            var ring = new EquipmentItemDef { Id = "r1", TemplateId = "forge_t5_ring", Name = "마력 반지", Slot = EquipmentSlotType.Accessory, EnhanceLevel = 10 };
            Assert.That(EquipmentEngine.GetRingManaCostMultiplier(ring), Is.EqualTo(0.90).Within(0.001));
        }

        [Test]
        public void Grimoire_Fever_Combat_Bond_Traits_And_SsotTooltips()
        {
            Assert.That(GrimoireEngine.CanonicalMaxStudyingSlots, Is.EqualTo(6));
            Assert.That(GrimoireEngine.MaxEquippedGrimoireSlots, Is.EqualTo(2));
            Assert.That(GrimoireEngine.GetCanonicalAlchemyMaxEnhanceLevel(0), Is.EqualTo(0));
            Assert.That(GrimoireEngine.GetCanonicalAlchemyMaxEnhanceLevel(1), Is.EqualTo(3));
            Assert.That(GrimoireEngine.GetCanonicalAlchemyMaxEnhanceLevel(2), Is.EqualTo(5));
            Assert.That(GrimoireEngine.GetCanonicalAlchemyMaxEnhanceLevel(5), Is.EqualTo(7));
            Assert.That(GrimoireEngine.GetCanonicalAlchemyMaxEnhanceLevel(7), Is.EqualTo(10));
            Assert.That(GrimoireEngine.GetSkillEnhancePowerMultiplier(10), Is.EqualTo(2.08).Within(0.001));
            Assert.That(GrimoireEngine.GetSkillEnhanceManaMultiplier(10), Is.EqualTo(3.25).Within(0.001));

            // Monster extraction canonical 0.70x power
            var mon = _bundle.Monsters.Values.First();
            var extracted = GrimoireEngine.ExtractMonsterSignatureBookCanonical(mon, 8);
            Assert.That(extracted.Description, Does.StartWith("[추출 70%]"));

            // Fever FIFO eviction
            var fever = new FeverSystem(_bundle.FeverConfig);
            Assert.That(fever.AddBadgeFifo(FeverBadgeType.Guard), Is.Null);
            Assert.That(fever.AddBadgeFifo(FeverBadgeType.Crit), Is.Null);
            Assert.That(fever.AddBadgeFifo(FeverBadgeType.Extra), Is.Null);
            Assert.That(fever.AddBadgeFifo(FeverBadgeType.Heal), Is.Null);
            Assert.That(fever.AddBadgeFifo(FeverBadgeType.Break), Is.Null);
            var evicted = fever.AddBadgeFifo(FeverBadgeType.Evade);
            Assert.That(evicted, Is.EqualTo(FeverBadgeType.Guard));
            Assert.That(fever.Badges.Count, Is.EqualTo(5));

            // Combat K constant & flee lock on Overcharge
            Assert.That(CombatSimulator.GetFloorDefenseConstantK(3), Is.EqualTo(300));
            Assert.That(CombatSimulator.GetFloorDefenseConstantK(8), Is.EqualTo(500));
            Assert.That(CombatSimulator.GetFloorDefenseConstantK(11), Is.EqualTo(800));
            Assert.That(CombatSimulator.GetFloorManaMultiplier(10), Is.EqualTo(1.90).Within(0.001));
            Assert.That(CombatSimulator.CalculateFleeChance(true, MonsterType.Boss, 20, 10, 20, 10), Is.EqualTo(0.0));

            // Bond else-if 6 tiers (per approved A2)
            Assert.That(BondManager.GetBondTierBonusesElseIf(120).AllStatMult, Is.EqualTo(1.10));
            Assert.That(BondManager.GetBondTierBonusesElseIf(150).AllStatMult, Is.EqualTo(1.0));
            Assert.That(BondManager.GetBondTierBonusesElseIf(150).AtkDefMult, Is.EqualTo(1.15));

            // HeroTraitCatalog all 8 traits including hidden negative penalties
            Assert.That(HeroTraitCatalog.All.Count, Is.EqualTo(8));
            var chips = SsotTooltipFormatter.FormatHeroTraitChips("광전사의 혈통");
            Assert.That(chips.Any(c => c.IsPositive && c.Label.Contains("ATK")), Is.True);
            Assert.That(chips.Any(c => !c.IsPositive && c.Label.Contains("DEF")), Is.True);
            Assert.That(chips.Any(c => !c.IsPositive && c.Label.Contains("MP")), Is.True);

            // SSOT tooltips honesty check (A1 & A2)
            Assert.That(SsotTooltipFormatter.FormatEnhanceRates(4), Does.Contain("하락 15%"));
            Assert.That(SsotTooltipFormatter.FormatStatusTooltip(StatusEffectType.Bleed), Does.Not.Contain("공격력"));
            Assert.That(SsotTooltipFormatter.FormatPositionTooltip(PositionSlot.Mid), Does.Not.Contain("회피+10"));
            Assert.That(SsotTooltipFormatter.FormatTorchTooltip(true), Does.Contain("+32"));
            Assert.That(SsotTooltipFormatter.FormatBondTierTooltip(35), Does.Not.Contain("야영"));
        }
    }
}
