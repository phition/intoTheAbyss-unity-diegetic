#nullable enable
using System.IO;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Endgame;
using LimboTales.Core.Equipment;
using LimboTales.Core.Onboarding;
using LimboTales.Core.Squad;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Phase6FinalAuditTests
    {
        private PrototypeDataBundle _bundle = null!;

        [OneTimeSetUp]
        public void SetUp()
        {
            string jsonDir = Path.GetFullPath("Assets/_Project/Data/Json");
            _bundle = PrototypeDataLoader.LoadFromDirectory(jsonDir);
        }

        [Test]
        public void Onboarding_24CoreStepsAnd13Advisors_AllUnder60Chars()
        {
            var mgr = new OnboardingManager();
            Assert.That(mgr.CoreSteps.Count, Is.EqualTo(24));
            Assert.That(mgr.FacilityAdvisors.Count, Is.EqualTo(13));

            for (int i = 0; i < mgr.CoreSteps.Count; i++)
            {
                var s = mgr.CoreSteps[i];
                Assert.That(s.Punchline.Length, Is.LessThanOrEqualTo(OnboardingManager.MaxPunchlineChars), $"Step {i} exceeds 60 chars: {s.Punchline}");
                Assert.That(s.Punchline, Is.Not.Empty);
            }

            for (int i = 0; i < mgr.FacilityAdvisors.Count; i++)
            {
                var a = mgr.FacilityAdvisors[i];
                Assert.That(a.Punchline.Length, Is.LessThanOrEqualTo(OnboardingManager.MaxPunchlineChars), $"Advisor {a.FacilityId} exceeds 60 chars");
                Assert.That(a.Punchline, Is.Not.Empty);
            }

            Assert.That(mgr.GetCurrentStep()!.Index, Is.EqualTo(0));
            mgr.AdvanceStep();
            Assert.That(mgr.GetCurrentStep()!.Index, Is.EqualTo(1));
            mgr.SkipAll();
            Assert.That(mgr.IsCoreCompleted, Is.True);
            Assert.That(mgr.GetCurrentStep(), Is.Null);
        }

        [Test]
        public void MasterAudit_All16ModulesCoreDataCountsMatchLegacyBible()
        {
            Assert.That(_bundle.Classes.Count, Is.EqualTo(36), "36 classes");
            Assert.That(_bundle.PartySynergies.Count, Is.EqualTo(29), "29 party synergies");
            Assert.That(_bundle.Monsters.Count, Is.GreaterThanOrEqualTo(50), "50 monsters");
            Assert.That(_bundle.Combos.Count, Is.EqualTo(16), "16 ally combos");
            Assert.That(_bundle.FeverConfig.Badges.Count, Is.EqualTo(8), "8 fever badges");
            Assert.That(_bundle.FeverConfig.Synergies.Count, Is.EqualTo(12), "12 fever synergies");
            Assert.That(EquipmentEngine.GetDynamicForgeRecipes(1, _bundle.EquipmentCatalog!).Count, Is.EqualTo(120), "120 dynamic forge templates");
            Assert.That(_bundle.EquipmentCatalog!.BossSets.Count, Is.EqualTo(10), "10 boss 3-piece sets");
            Assert.That(_bundle.SkillBooks.Count, Is.EqualTo(36), "36 static skill books");
            Assert.That(_bundle.SkillRecipes.Count, Is.EqualTo(44), "44 grimoire recipes");
            Assert.That(_bundle.FloorEvents.Count, Is.EqualTo(25), "25 floor events");
            Assert.That(_bundle.CampBanters.Count, Is.EqualTo(43), "43 camp banter scripts");
            Assert.That(_bundle.AncestralBlessings.Count, Is.EqualTo(36), "36 ancestral blessings");
            Assert.That(_bundle.Quests.Count, Is.EqualTo(52), "52 quests");
            Assert.That(_bundle.CodexEntries.Count, Is.EqualTo(81), "81 codex entries");
            Assert.That(ResourceKeys.AllKeys.Length, Is.EqualTo(28), "28 resources");
            Assert.That(HeroTraitCatalog.All.Count, Is.EqualTo(8), "8 hero traits");

            // 4 Endgame Core engines
            Assert.That(new ArenaService().HonorShopItems.Count, Is.EqualTo(22));
            Assert.That(new InvasionService().Towers.Count, Is.EqualTo(9));
            Assert.That(InvasionService.GetAll48SiegeTactics().Count, Is.EqualTo(48));
            Assert.That(new FactionWarService().Nodes.Count, Is.EqualTo(10));
            Assert.That(new NemesisRaidService().GetRemainingTotalHp(), Is.EqualTo(12_500_000));
        }

        [Test]
        public void AssetBudget_MigratedMediaFolderUnder350MB()
        {
            string artDir = Path.GetFullPath("Assets/_Project/Art");
            if (!Directory.Exists(artDir)) Assert.Pass("Art directory not present in this checkout.");
            long totalBytes = 0;
            foreach (var file in Directory.GetFiles(artDir, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta")) continue;
                totalBytes += new FileInfo(file).Length;
            }
            double totalMb = totalBytes / (1024.0 * 1024.0);
            Assert.That(totalMb, Is.LessThan(350.0), $"Art memory budget must be < 350MB, got {totalMb:0.0}MB");
        }

        [Test]
        public void Gate2_OnboardingTextReduction_Exceeds70Pct()
        {
            string legacyBriefing =
                "어비스 원정대에 오신 것을 환영합니다! 성채 중앙의 방주의 성화에 장작 5스택(총 75목재)을 쌓아 점화하면 " +
                "300초 동안 성채 전체에 따뜻한 온기가 퍼지며 모든 시설의 생산 효율과 원정 경험치가 20% 증가합니다. " +
                "또한 성채 외곽의 통나무 더미를 터치하여 무료로 목재를 채집할 수 있습니다.";
            var mgr = new OnboardingManager();
            string diegetic = mgr.CoreSteps[0].Punchline;
            double reduction = 1.0 - ((double)diegetic.Length / legacyBriefing.Length);
            Assert.That(reduction, Is.GreaterThanOrEqualTo(0.70), $"Expected >=70% reduction, got {reduction:P1}");
        }
    }
}
