#nullable enable
using System;
using System.IO;
using LimboTales.Data;
using UnityEditor;
using UnityEngine;

namespace LimboTales.EditorTools
{
    /// <summary>
    /// Slices the aligned 9:16 Citadel master panoramas (Built & Grand) into 24 smooth
    /// superellipse-feathered architectural cutout sprites over the Ruins base canvas,
    /// configures Sprite importers, and syncs CitadelArtCatalog.asset.
    /// </summary>
    public static class CitadelDioramaSliceTool
    {
        private const string CatalogPath = "Assets/_Project/Data/CitadelArtCatalog.asset";
        private const string DioramaDir = "Assets/_Project/Art/Citadel/Exterior/Diorama";
        private const string CutoutDir = "Assets/_Project/Art/Citadel/Exterior/Diorama/Cutouts";
        private const string RuinsPath = DioramaDir + "/citadel_diorama_ruins.png";
        private const string BuiltPath = DioramaDir + "/citadel_diorama_built.png";
        private const string GrandPath = DioramaDir + "/citadel_diorama_grand.png";

        private readonly struct RegionDef
        {
            public readonly string Key;
            public readonly Vector2 AnchorMin;
            public readonly Vector2 AnchorMax;

            public RegionDef(string key, float xMin, float yMin, float xMax, float yMax)
            {
                Key = key;
                AnchorMin = new Vector2(xMin, yMin);
                AnchorMax = new Vector2(xMax, yMax);
            }
        }

        // Exact bottom-left origin normalized bounds measured against citadel_diorama_built (756x1344).
        private static readonly RegionDef[] Regions =
        {
            new RegionDef("codex",      0.05f, 0.75f, 0.45f, 0.91f),
            new RegionDef("quests",     0.51f, 0.74f, 0.85f, 0.96f),
            new RegionDef("barracks",   0.02f, 0.60f, 0.46f, 0.75f),
            new RegionDef("sanctuary",  0.62f, 0.61f, 0.97f, 0.80f),
            new RegionDef("blacksmith", 0.01f, 0.45f, 0.37f, 0.64f),
            new RegionDef("alchemy",    0.37f, 0.47f, 0.66f, 0.65f),
            new RegionDef("infirmary",  0.67f, 0.45f, 0.99f, 0.62f),
            new RegionDef("tavern",     0.01f, 0.31f, 0.33f, 0.48f),
            new RegionDef("market",     0.37f, 0.30f, 0.66f, 0.46f),
            new RegionDef("cemetery",   0.62f, 0.31f, 0.99f, 0.46f),
            new RegionDef("production", 0.01f, 0.14f, 0.40f, 0.30f),
            new RegionDef("bonfire",    0.60f, 0.16f, 0.98f, 0.35f),
        };

        [MenuItem("Tools/LimboTales/Build Living Citadel Diorama (Slice & Sync)")]
        public static void BuildAndSyncBatch()
        {
            string fullRuins = Path.GetFullPath(RuinsPath);
            string fullBuilt = Path.GetFullPath(BuiltPath);
            string fullGrand = Path.GetFullPath(GrandPath);

            if (!File.Exists(fullRuins) || !File.Exists(fullBuilt) || !File.Exists(fullGrand))
            {
                Debug.LogError($"[CitadelDioramaSliceTool] Missing master panorama(s). Ruins={File.Exists(fullRuins)}, Built={File.Exists(fullBuilt)}, Grand={File.Exists(fullGrand)}");
                return;
            }

            Directory.CreateDirectory(Path.GetFullPath(CutoutDir));

            var builtTex = LoadRawTexture(fullBuilt, "Built");
            var grandTex = LoadRawTexture(fullGrand, "Grand");
            if (builtTex == null || grandTex == null)
            {
                Debug.LogError("[CitadelDioramaSliceTool] Failed to decode Built or Grand PNG.");
                return;
            }

            // Ensure both match built dimensions cleanly
            if (grandTex.width != builtTex.width || grandTex.height != builtTex.height)
            {
                Debug.LogWarning($"[CitadelDioramaSliceTool] Grand size ({grandTex.width}x{grandTex.height}) != Built ({builtTex.width}x{builtTex.height}); resampling Grand.");
                var resized = ResampleTexture(grandTex, builtTex.width, builtTex.height);
                UnityEngine.Object.DestroyImmediate(grandTex);
                grandTex = resized;
            }

            for (int i = 0; i < Regions.Length; i++)
            {
                var def = Regions[i];
                WriteFeatheredCutout(builtTex, def, $"{CutoutDir}/bldg_built_{def.Key}.png");
                WriteFeatheredCutout(grandTex, def, $"{CutoutDir}/bldg_grand_{def.Key}.png");
            }

            UnityEngine.Object.DestroyImmediate(builtTex);
            UnityEngine.Object.DestroyImmediate(grandTex);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureSpriteImporter(RuinsPath, maxSize: 1024, alphaIsTransparency: false);
            ConfigureSpriteImporter(BuiltPath, maxSize: 1024, alphaIsTransparency: false);
            ConfigureSpriteImporter(GrandPath, maxSize: 1024, alphaIsTransparency: false);

            var catalog = AssetDatabase.LoadAssetAtPath<CitadelArtCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[CitadelDioramaSliceTool] Missing {CatalogPath}");
                return;
            }

            catalog.exteriorDioramaRuinsSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RuinsPath);
            catalog.exteriorDioramaBuiltSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BuiltPath);
            catalog.exteriorDioramaGrandSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GrandPath);

            var catalogRegions = new CitadelArtCatalog.DioramaBuildingRegion[Regions.Length];
            for (int i = 0; i < Regions.Length; i++)
            {
                var def = Regions[i];
                string builtCutoutPath = $"{CutoutDir}/bldg_built_{def.Key}.png";
                string grandCutoutPath = $"{CutoutDir}/bldg_grand_{def.Key}.png";
                ConfigureSpriteImporter(builtCutoutPath, maxSize: 512, alphaIsTransparency: true);
                ConfigureSpriteImporter(grandCutoutPath, maxSize: 512, alphaIsTransparency: true);

                catalogRegions[i] = new CitadelArtCatalog.DioramaBuildingRegion
                {
                    key = def.Key,
                    anchorMin = def.AnchorMin,
                    anchorMax = def.AnchorMax,
                    builtCutoutSprite = AssetDatabase.LoadAssetAtPath<Sprite>(builtCutoutPath),
                    grandCutoutSprite = AssetDatabase.LoadAssetAtPath<Sprite>(grandCutoutPath),
                };
            }

            catalog.dioramaRegions = catalogRegions;
            catalog.InvalidateCaches();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();

            Debug.Log($"[CitadelDioramaSliceTool] SUCCESS: Sliced {Regions.Length * 2} feathered cutouts and synced {CatalogPath}.");
        }

        private static Texture2D? LoadRawTexture(string fullPath, string label)
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = label };
            if (!tex.LoadImage(bytes, markNonReadable: false))
            {
                UnityEngine.Object.DestroyImmediate(tex);
                return null;
            }
            return tex;
        }

        private static Texture2D ResampleTexture(Texture2D src, int targetW, int targetH)
        {
            var dst = new Texture2D(targetW, targetH, TextureFormat.RGBA32, false);
            var outPixels = new Color32[targetW * targetH];
            for (int y = 0; y < targetH; y++)
            {
                float v = (y + 0.5f) / targetH;
                for (int x = 0; x < targetW; x++)
                {
                    float u = (x + 0.5f) / targetW;
                    outPixels[y * targetW + x] = src.GetPixelBilinear(u, v);
                }
            }
            dst.SetPixels32(outPixels);
            dst.Apply();
            return dst;
        }

        private static void WriteFeatheredCutout(Texture2D src, RegionDef def, string assetPath)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(def.AnchorMin.x * src.width), 0, src.width - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(def.AnchorMin.y * src.height), 0, src.height - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(def.AnchorMax.x * src.width), x0 + 1, src.width);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(def.AnchorMax.y * src.height), y0 + 1, src.height);

            int w = x1 - x0;
            int h = y1 - y0;
            var pixels = src.GetPixels(x0, y0, w, h);

            // Smooth superellipse edge-feather alpha mask (p = 3.2, solid <= 0.72, cubic smoothstep 0.72..1.0).
            const float p = 3.2f;
            const float invP = 1f / p;
            const float innerR = 0.72f;
            for (int y = 0; y < h; y++)
            {
                float dy = ((y + 0.5f) / h) * 2f - 1f;
                float adyP = Mathf.Pow(Mathf.Abs(dy), p);
                for (int x = 0; x < w; x++)
                {
                    float dx = ((x + 0.5f) / w) * 2f - 1f;
                    float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(dx), p) + adyP, invP);
                    float alpha;
                    if (r <= innerR)
                    {
                        alpha = 1f;
                    }
                    else if (r >= 1f)
                    {
                        alpha = 0f;
                    }
                    else
                    {
                        float t = (r - innerR) / (1f - innerR);
                        float smooth = t * t * (3f - 2f * t);
                        alpha = 1f - smooth;
                    }

                    int idx = y * w + x;
                    var c = pixels[idx];
                    c.a = alpha;
                    pixels[idx] = c;
                }
            }

            var cutout = new Texture2D(w, h, TextureFormat.RGBA32, false);
            cutout.SetPixels(pixels);
            cutout.Apply();
            byte[] png = cutout.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(cutout);

            File.WriteAllBytes(Path.GetFullPath(assetPath), png);
        }

        private static void ConfigureSpriteImporter(string assetPath, int maxSize, bool alphaIsTransparency)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; dirty = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; dirty = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; dirty = true; }
            if (importer.alphaIsTransparency != alphaIsTransparency) { importer.alphaIsTransparency = alphaIsTransparency; dirty = true; }
            if (dirty) importer.SaveAndReimport();
        }
    }
}
