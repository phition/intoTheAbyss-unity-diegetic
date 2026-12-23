#nullable enable
using LimboTales.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;

namespace LimboTales.Editor
{
    public static class Phase3BattleCatalogUpdater
    {
        private const string DataAssetPath = "Assets/_Project/Data/PrototypeDataAsset.asset";
        private const string BossDir = "Assets/_Project/Art/Bosses";

        [MenuItem("LimboTales/Phase 3/Update Boss Intro Media Catalog")]
        public static void UpdatePrototypeDataAsset()
        {
            var asset = AssetDatabase.LoadAssetAtPath<PrototypeDataAsset>(DataAssetPath);
            if (asset == null)
            {
                Debug.LogError($"[Phase3BattleCatalogUpdater] Missing {DataAssetPath}");
                return;
            }

            asset.bossIntroVideos = new VideoClip?[9];
            asset.bossPosterSprites = new Sprite?[10];

            int videoCount = 0;
            int posterCount = 0;

            for (int floor = 1; floor <= 9; floor++)
            {
                string videoPath = $"{BossDir}/boss_floor_{floor}.mp4";
                var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(videoPath);
                if (clip != null)
                {
                    asset.bossIntroVideos[floor - 1] = clip;
                    videoCount++;
                }
            }

            for (int floor = 1; floor <= 10; floor++)
            {
                string posterPath = $"{BossDir}/boss_floor_{floor}.jpg";
                var sprite = EnsureAndLoadSprite(posterPath);
                if (sprite != null)
                {
                    asset.bossPosterSprites[floor - 1] = sprite;
                    posterCount++;
                }
            }

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Phase3BattleCatalogUpdater] Bound {videoCount}/9 boss videos and {posterCount}/10 boss posters.");
        }

        private static Sprite? EnsureAndLoadSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
