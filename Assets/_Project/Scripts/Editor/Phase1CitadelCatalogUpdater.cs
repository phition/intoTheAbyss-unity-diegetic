#nullable enable
using System.Collections.Generic;
using System.IO;
using LimboTales.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;

namespace LimboTales.EditorTools
{
    /// <summary>
    /// Syncs newly migrated Phase 0 assets (13 NPCs, citadel_bonfire.mp4/.jpg, 61 chip icons)
    /// into Assets/_Project/Data/CitadelArtCatalog.asset cleanly.
    /// </summary>
    public static class Phase1CitadelCatalogUpdater
    {
        private const string CatalogPath = "Assets/_Project/Data/CitadelArtCatalog.asset";

        [MenuItem("Tools/LimboTales/Sync CitadelArtCatalog (Phase 1)")]
        public static void SyncCitadelArtCatalogBatch()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CitadelArtCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[Phase1CitadelCatalogUpdater] Missing {CatalogPath}");
                return;
            }

            // Ensure bonfire clip & still are wired
            var bfClip = AssetDatabase.LoadAssetAtPath<VideoClip>("Assets/_Project/Art/Citadel/Exterior/citadel_bonfire.mp4");
            if (bfClip != null) catalog.exteriorBonfireClip = bfClip;

            // Sync all 13 NPC transparent PNGs
            var npcList = new List<CitadelArtCatalog.NamedSprite>();
            string npcDir = "Assets/_Project/Art/Citadel/Npcs";
            if (Directory.Exists(npcDir))
            {
                foreach (string f in Directory.GetFiles(npcDir, "*.png"))
                {
                    string assetPath = f.Replace("\\", "/");
                    EnsureSpriteImport(assetPath);
                    var sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                    if (sp != null)
                    {
                        npcList.Add(new CitadelArtCatalog.NamedSprite
                        {
                            key = Path.GetFileNameWithoutExtension(assetPath),
                            sprite = sp
                        });
                    }
                }
            }
            catalog.npcSprites = npcList.ToArray();

            // Merge chip icons (61) + existing Citadel icons
            var iconMap = new Dictionary<string, Sprite>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var existing in catalog.iconSprites)
            {
                if (!string.IsNullOrEmpty(existing.key) && existing.sprite != null)
                    iconMap[existing.key] = existing.sprite!;
            }
            string[] iconDirs = { "Assets/_Project/Art/Citadel/Icons", "Assets/_Project/Art/Icons/Chips" };
            foreach (string dir in iconDirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string f in Directory.GetFiles(dir, "*.png"))
                {
                    string assetPath = f.Replace("\\", "/");
                    EnsureSpriteImport(assetPath);
                    var sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                    if (sp != null)
                    {
                        iconMap[Path.GetFileNameWithoutExtension(assetPath)] = sp;
                    }
                }
            }

            var mergedIcons = new List<CitadelArtCatalog.NamedSprite>(iconMap.Count);
            foreach (var kv in iconMap)
            {
                mergedIcons.Add(new CitadelArtCatalog.NamedSprite { key = kv.Key, sprite = kv.Value });
            }
            catalog.iconSprites = mergedIcons.ToArray();
            catalog.InvalidateCaches();

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Phase1CitadelCatalogUpdater] Synced {catalog.npcSprites.Length} NPCs, {catalog.iconSprites.Length} icons, bonfireClip={(catalog.exteriorBonfireClip != null ? catalog.exteriorBonfireClip.name : "null")}.");
        }

        private static void EnsureSpriteImport(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }
    }
}
