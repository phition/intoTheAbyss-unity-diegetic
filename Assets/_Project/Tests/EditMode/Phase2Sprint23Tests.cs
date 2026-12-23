#nullable enable
using System.IO;
using System.Runtime.CompilerServices;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Exploration;
using LimboTales.Core.Localization;
using LimboTales.Core.Persistence;
using LimboTales.Core.Squad;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Phase2Sprint23Tests
    {
        private PrototypeDataBundle _bundle = null!;

        [SetUp]
        public void SetUp()
        {
            _bundle = PrototypeDataLoader.LoadFromDirectory(ResolveJsonDirectory());
        }

        [Test]
        public void AutoSalvage_RemovesOnlyUnequippedLowTierAndGrantsGold()
        {
            var econ = new EconomySimulator();
            var squad = new SquadManager(_bundle);
            int initialGold = econ.Resources.Gold;

            // Equip one Common/Uncommon piece so it is protected from salvage
            Assert.That(squad.EquipItem("hero_paladin", "arm_night_coat"), Is.True);

            var rep = squad.SalvageUnequippedLowTier(econ, EquipmentRarity.Uncommon);
            // Un-equipped low tier starter pieces: wpn_rusty_blade (45) + arm_cloth_tunic (45) + arm_hunter_vest (90) = 3 pieces, 180G
            Assert.That(rep.SalvagedCount, Is.EqualTo(3));
            Assert.That(rep.GoldEarned, Is.EqualTo(180));
            Assert.That(econ.Resources.Gold, Is.EqualTo(initialGold + 180));
            // Equipped Uncommon remains
            Assert.That(squad.FindItem("arm_night_coat"), Is.Not.Null);
            // Rare/Epic items remain untouched
            Assert.That(squad.FindItem("wpn_war_cleaver"), Is.Not.Null);
        }

        [Test]
        public void SupplyPresets_ApplyExactBonusesAndFallbackWhenGoldInsufficient()
        {
            var econ = new EconomySimulator(); // Starts with 500G
            var heavyRes = SupplyPresetCatalog.CreateResourcesForPreset(SupplyPresetType.Heavy, econ, out bool paidHeavy);
            Assert.That(paidHeavy, Is.True);
            Assert.That(econ.Resources.Gold, Is.EqualTo(220));
            Assert.That(heavyRes.Food, Is.EqualTo(20));
            Assert.That(heavyRes.Torches, Is.EqualTo(11));
            Assert.That(heavyRes.Potions, Is.EqualTo(8));
            Assert.That(heavyRes.CampKits, Is.EqualTo(4));

            // Insufficient for another Heavy (220 < 280) -> falls back to Light without spending Gold
            var fallback = SupplyPresetCatalog.CreateResourcesForPreset(SupplyPresetType.Heavy, econ, out bool paidFallback);
            Assert.That(paidFallback, Is.False);
            Assert.That(econ.Resources.Gold, Is.EqualTo(220));
            Assert.That(fallback.Food, Is.EqualTo(12));
        }

        [Test]
        public void OfflineReceipt_CalculatesAndCapsAt12HoursWithBonfireWarmth()
        {
            var econ = new EconomySimulator();
            var rep12h = econ.CalculateOfflineSettlement(12.0 * 3600.0, applyToResources: false);
            var rep24h = econ.CalculateOfflineSettlement(24.0 * 3600.0, applyToResources: false);

            Assert.That(rep12h.CappedSeconds, Is.EqualTo(EconomySimulator.MaxOfflineSeconds));
            Assert.That(rep24h.GoldGained, Is.EqualTo(rep12h.GoldGained));
            Assert.That(rep12h.BonfireWarmthApplied, Is.True);
            Assert.That(rep12h.GoldGained, Is.GreaterThan(0));
            Assert.That(rep12h.WoodGained, Is.GreaterThan(0));
        }

        [Test]
        public void LocalizationTable_ProvidesNonEmptyKoEnJaStringsForAllKeys()
        {
            Assert.That(LocalizationTable.AllKeys.Count, Is.GreaterThanOrEqualTo(30));
            foreach (string key in LocalizationTable.AllKeys)
            {
                string ko = LocalizationTable.Get(key, AppLanguage.Ko);
                string en = LocalizationTable.Get(key, AppLanguage.En);
                string ja = LocalizationTable.Get(key, AppLanguage.Ja);
                Assert.That(ko, Is.Not.Empty, $"KO empty for {key}");
                Assert.That(en, Is.Not.Empty, $"EN empty for {key}");
                Assert.That(ja, Is.Not.Empty, $"JA empty for {key}");
            }
            Assert.That(LocalizationTable.Next(AppLanguage.Ko), Is.EqualTo(AppLanguage.En));
            Assert.That(LocalizationTable.Next(AppLanguage.En), Is.EqualTo(AppLanguage.Ja));
            Assert.That(LocalizationTable.Next(AppLanguage.Ja), Is.EqualTo(AppLanguage.Ko));
        }

        [Test]
        public void SaveStateSerializer_PersistsSupplyPresetAndLanguageCode()
        {
            var econ = new EconomySimulator();
            var squad = new SquadManager(_bundle);
            var captured = SaveStateSerializer.Capture(econ, squad, 7, 6, 1735710000, null, supplyPreset: 2, languageCode: "JA");
            string json = SaveStateSerializer.ToJson(captured);
            var loaded = SaveStateSerializer.FromJson(json);

            Assert.That(loaded.SupplyPreset, Is.EqualTo(2));
            Assert.That(loaded.LanguageCode, Is.EqualTo("JA"));
        }

        private static string ResolveJsonDirectory([CallerFilePath] string callerPath = "")
        {
            string testDir = Path.GetDirectoryName(callerPath)!;
            return Path.GetFullPath(Path.Combine(testDir, "..", "..", "Data", "Json"));
        }
    }
}
