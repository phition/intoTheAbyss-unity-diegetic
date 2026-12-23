#nullable enable
using System.IO;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class CitadelLivingDioramaTests
    {
        private static readonly string[] Expected12Keys =
        {
            "codex", "quests", "barracks", "sanctuary",
            "blacksmith", "alchemy", "infirmary",
            "tavern", "market", "cemetery",
            "production", "bonfire"
        };

        [Test]
        public void DioramaAssets_All3MastersAnd24FeatheredCutoutsExist()
        {
            string dioramaDir = Path.GetFullPath("Assets/_Project/Art/Citadel/Exterior/Diorama");
            string cutoutDir = Path.Combine(dioramaDir, "Cutouts");

            Assert.That(File.Exists(Path.Combine(dioramaDir, "citadel_diorama_ruins.png")), Is.True, "Ruins master missing");
            Assert.That(File.Exists(Path.Combine(dioramaDir, "citadel_diorama_built.png")), Is.True, "Built master missing");
            Assert.That(File.Exists(Path.Combine(dioramaDir, "citadel_diorama_grand.png")), Is.True, "Grand master missing");

            foreach (var key in Expected12Keys)
            {
                string built = Path.Combine(cutoutDir, $"bldg_built_{key}.png");
                string grand = Path.Combine(cutoutDir, $"bldg_grand_{key}.png");
                Assert.That(File.Exists(built) && new FileInfo(built).Length > 1024, Is.True, $"Built cutout missing/empty: {key}");
                Assert.That(File.Exists(grand) && new FileInfo(grand).Length > 1024, Is.True, $"Grand cutout missing/empty: {key}");
            }
        }

        [Test]
        public void CatalogAsset_HasSyncedLivingDioramaFieldsAnd12Regions()
        {
            string catalogPath = Path.GetFullPath("Assets/_Project/Data/CitadelArtCatalog.asset");
            Assert.That(File.Exists(catalogPath), Is.True, "CitadelArtCatalog.asset must exist");
            string yaml = File.ReadAllText(catalogPath);

            Assert.That(yaml, Does.Contain("exteriorDioramaRuinsSprite: {fileID:"), "Ruins sprite not wired");
            Assert.That(yaml, Does.Contain("exteriorDioramaBuiltSprite: {fileID:"), "Built sprite not wired");
            Assert.That(yaml, Does.Contain("exteriorDioramaGrandSprite: {fileID:"), "Grand sprite not wired");
            Assert.That(yaml, Does.Contain("dioramaRegions:"), "dioramaRegions missing");

            foreach (var key in Expected12Keys)
            {
                Assert.That(yaml, Does.Contain($"- key: {key}"), $"Missing diorama region entry '{key}' in CitadelArtCatalog.asset");
            }
        }

        [Test]
        public void ArtFolderBudget_WithLivingDiorama_RemainsUnder350MB()
        {
            string artDir = Path.GetFullPath("Assets/_Project/Art");
            long totalBytes = 0;
            foreach (var file in Directory.GetFiles(artDir, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta")) continue;
                totalBytes += new FileInfo(file).Length;
            }
            double totalMb = totalBytes / (1024.0 * 1024.0);
            Assert.That(totalMb, Is.LessThan(350.0), $"Art folder must stay < 350MB, got {totalMb:0.0}MB");
        }
    }
}
