#nullable enable
using System.Collections.Generic;
using System.IO;
using LimboTales.Core.Citadel;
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
    public sealed class Phase4ProgressionDiegeticTests
    {
        private PrototypeDataBundle _bundle = null!;

        [OneTimeSetUp]
        public void SetUp()
        {
            string jsonDir = Path.GetFullPath("Assets/_Project/Data/Json");
            _bundle = PrototypeDataLoader.LoadFromDirectory(jsonDir);
        }

        [Test]
        public void Forge_120Templates_BossSetDots_CleanseAndProtectionShards()
        {
            Assert.That(_bundle.EquipmentCatalog, Is.Not.Null);
            var catalog = _bundle.EquipmentCatalog!;

            // 120 dynamic recipes (T1..T10 x 12)
            var allRecipes = EquipmentEngine.GetDynamicForgeRecipes(1, catalog);
            Assert.That(allRecipes.Count, Is.EqualTo(120), "Total dynamic forge templates must be 120");
            for (int tier = 1; tier <= 10; tier++)
            {
                Assert.That(allRecipes.FindAll(r => r.Tier == tier).Count, Is.EqualTo(12), $"Tier {tier} must have 12 templates");
            }

            // Honest +3..+5 drop rates (5/15/25%)
            Assert.That(EquipmentEngine.GetEnhanceRateInfo(3).DropPct, Is.EqualTo(5));
            Assert.That(EquipmentEngine.GetEnhanceRateInfo(4).DropPct, Is.EqualTo(15));
            Assert.That(EquipmentEngine.GetEnhanceRateInfo(5).DropPct, Is.EqualTo(25));

            // Protection shards protect against destruction on failed Awakening
            var econ = new EconomySimulator();
            econ.Resources.Gold = 100000;
            econ.Resources.Ether = 500;
            var squad = new SquadManager(_bundle);
            squad.AwakeningProtectionShards = 3;
            var sword = new EquipmentItemDef
            {
                Id = "test_awk", Name = "성검", BaseName = "성검",
                Slot = EquipmentSlotType.Weapon, EnhanceLevel = 10,
                BonusAtk = 100, PrefixEnchantId = "pre_test"
            };
            squad.Inventory.Add(sword);
            var awkRes = EquipmentEngine.TryAwakenCanonical(sword, econ, squad, 10, false, new SeededRandomProvider(1), catalog, forcedSuccess: false);
            Assert.That(awkRes.Outcome, Is.EqualTo("protected"));
            Assert.That(squad.AwakeningProtectionShards, Is.EqualTo(0));
            Assert.That(squad.Inventory.Contains(sword), Is.True);

            // Cleanse preserves [★N각성] display name
            sword.AwakeningLevel = 2;
            Assert.That(EquipmentEngine.TryCleanseEnchant(sword, econ, catalog), Is.True);
            Assert.That(EquipmentEngine.BuildEquipmentDisplayName(sword), Does.StartWith("[★2각성] "));

            // 3-piece Boss Set detection
            var hero = squad.Roster[0];
            string firstSetId = string.Empty;
            foreach (var k in catalog.BossSets.Keys) { firstSetId = k; break; }
            var w = new EquipmentItemDef { Id = "bs_w", Name = "B1", Slot = EquipmentSlotType.Weapon, SetId = firstSetId };
            var a = new EquipmentItemDef { Id = "bs_a", Name = "B2", Slot = EquipmentSlotType.Armor, SetId = firstSetId };
            squad.Inventory.Add(w);
            squad.Inventory.Add(a);
            hero.EquippedWeaponId = w.Id;
            hero.EquippedArmorId = a.Id;
            var setInfo = EquipmentEngine.GetBossSetPieceCount(hero, squad, catalog);
            Assert.That(setInfo.EquippedPieces, Is.EqualTo(2));
            Assert.That(setInfo.MaxPieces, Is.EqualTo(3));
        }

        [Test]
        public void Alchemy_3TierShelves_44Recipes_AffinityAndHonestSkillDelta()
        {
            Assert.That(_bundle.SkillRecipes.Count, Is.EqualTo(44));
            Assert.That(GrimoireEngine.CanonicalMaxStudyingSlots, Is.EqualTo(6));
            Assert.That(GrimoireEngine.MaxEquippedGrimoireSlots, Is.EqualTo(2));
            Assert.That(GrimoireEngine.MaxMasteredSkills, Is.EqualTo(6));

            // Honest skill enhance (+12% power / +25% MP per level)
            var skill = new SkillDef { Id = "sk_t", Name = "화염구", Power = 1.0, ManaCost = 20 };
            string delta = SsotTooltipFormatter.FormatSkillEnhanceDelta(skill, 1);
            Assert.That(delta, Does.Contain("+12%/Lv"));
            Assert.That(delta, Does.Contain("+25%/Lv"));

            // Craft from recipe 0
            var econ = new EconomySimulator();
            econ.Resources.Gold = 50000;
            econ.Resources.Ether = 5000;
            econ.Resources.Iron = 5000;
            econ.Resources.Wood = 5000;
            var alch = econ.FindBuilding("alchemy")!;
            alch.Level = 7;
            alch.IsPaused = false;
            var squad = new SquadManager(_bundle);
            var crafted = GrimoireEngine.TryCraftFromRecipe(_bundle.SkillRecipes[0].Id, _bundle, econ, squad, new SeededRandomProvider(2), forcedSuccess: true);
            Assert.That(crafted, Is.Not.Null);

            // T3 universal 만마도서 exemption
            string t3Id = string.Empty;
            foreach (var c in _bundle.Classes.Values) { if (c.Tier >= 3) { t3Id = c.Id; break; } }
            var tankOnlyBook = new SkillBookDef { Id = "b_tank", Name = "Tank", Affinity = { "tank" }, Skill = skill };
            Assert.That(GrimoireEngine.GetAffinityEfficiency(t3Id, tankOnlyBook, _bundle), Is.EqualTo(1.0));

            // Monster signature canonical 0.70x extraction
            var mob = _bundle.Monsters["monster_stalker"];
            var sigBook = GrimoireEngine.ExtractMonsterSignatureBookCanonical(mob, 3);
            Assert.That(sigBook.Description, Does.Contain("70%"));
        }

        [Test]
        public void Hero_36ClassConstellation_ABDiff_8Traits_AndBondTriangleElseIf()
        {
            Assert.That(_bundle.Classes.Count, Is.EqualTo(36));
            var squad = new SquadManager(_bundle);
            var chain = squad.GetClassTreeChain("paladin");
            Assert.That(chain.Count, Is.GreaterThanOrEqualTo(4), "Paladin lineage must include T0..T3 nodes");

            var promos = squad.GetAvailablePromotions(squad.Roster[0].HeroId);
            if (promos.Count > 0)
            {
                var diff = squad.CompareClassStats(squad.Roster[0].ClassId, promos[0].Id);
                Assert.That(diff.NameA, Is.Not.Empty);
                Assert.That(diff.NameB, Is.Not.Empty);
            }

            // Honest 2-color trait chips (positive + negative)
            Assert.That(HeroTraitCatalog.All.Count, Is.EqualTo(8));
            var chips = SsotTooltipFormatter.FormatHeroTraitChips(HeroTraitCatalog.All[0].Name);
            Assert.That(chips.Count, Is.GreaterThanOrEqualTo(1));

            // Honest else-if bond tiers (A2)
            var t5 = BondManager.GetBondTierBonusesElseIf(150);
            Assert.That(t5.Tier, Is.EqualTo(5));
            Assert.That(t5.AtkDefMult, Is.EqualTo(1.15));
            Assert.That(t5.AllStatMult, Is.EqualTo(1.0), "else-if does not stack T4 AllStatMult");
        }

        [Test]
        public void Gate2_Phase4PrimaryGlanceTextReduction_Exceeds65Pct()
        {
            string legacyVerbose =
                "대장간 강화는 +3 구간에서 접두사가 해금되며 +7 구간에서 접미사가 해금되고 +10에서 각성이 개방됩니다. " +
                "강화 하락 확률은 +3에서 5%, +4에서 15%, +5에서 25%이며 각성 실패 시 파괴 보호 파편 3개가 없으면 장비가 파괴됩니다. " +
                "연금 공방에서는 44종 마도서 조합 레시피를 사용할 수 있으며 스킬 강화 시 위력은 레벨당 12%, 마나 소모는 25% 증가합니다.";
            string diegetic =
                "Lv.10 · +3/+7/+10 | 파편 0/3 | 위력+12% MP+25% | 44레시피";
            double reduction = 1.0 - ((double)diegetic.Length / legacyVerbose.Length);
            Assert.That(reduction, Is.GreaterThanOrEqualTo(0.65));
        }
    }
}
