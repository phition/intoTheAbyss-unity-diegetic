#nullable enable
using LimboTales.Data;
using UnityEditor;
using UnityEngine;

namespace LimboTales.Editor
{
    public static class Phase5EndgameCatalogUpdater
    {
        private const string CatalogPath = "Assets/_Project/Data/CitadelArtCatalog.asset";
        private const string StarMapPath = "Assets/_Project/Art/Endgame/faction_war_star_map.jpg";

        [MenuItem("LimboTales/Phase 5/Update Endgame Star Map Catalog")]
        public static void UpdateEndgameCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CitadelArtCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[Phase5EndgameCatalogUpdater] Missing {CatalogPath}");
                return;
            }

            var importer = AssetImporter.GetAtPath(StarMapPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(StarMapPath);
            catalog.factionWarStarMapSprite = sp;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Phase5EndgameCatalogUpdater] Bound star map: {(sp != null ? "OK" : "NULL")}");
        }
    }
}
