#nullable enable
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace LimboTales.EditorTools
{
    /// <summary>
    /// Packs Assets/_Project/Art/Icons/Chips/*.png into a single texture atlas
    /// and generates a TMP_SpriteAsset (AbyssInlineIcons.asset) for zero-emoji inline icon chips.
    /// </summary>
    public static class Phase0SpriteAssetBuilder
    {
        private const string ChipsFolder = "Assets/_Project/Art/Icons/Chips";
        private const string AtlasPath = "Assets/_Project/Art/Fonts/AbyssInlineIcons_Atlas.png";
        private const string AssetPath = "Assets/_Project/Art/Fonts/AbyssInlineIcons.asset";
        private const int CellSize = 64;

        [MenuItem("Tools/LimboTales/Build Inline TMP SpriteAsset")]
        public static void BuildInlineSpriteAsset()
        {
            if (!Directory.Exists(ChipsFolder))
            {
                Debug.LogError($"[Phase0SpriteAssetBuilder] Missing chips folder: {ChipsFolder}");
                return;
            }

            string[] files = Directory.GetFiles(ChipsFolder, "*.png");
            System.Array.Sort(files);
            if (files.Length == 0)
            {
                Debug.LogWarning("[Phase0SpriteAssetBuilder] No PNG chip icons found.");
                return;
            }

            var textures = new List<Texture2D>(files.Length);
            var names = new List<string>(files.Length);

            foreach (string file in files)
            {
                byte[] bytes = File.ReadAllBytes(file);
                var raw = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!raw.LoadImage(bytes))
                {
                    Object.DestroyImmediate(raw);
                    continue;
                }
                textures.Add(ResizeToCell(raw, CellSize));
                names.Add(Path.GetFileNameWithoutExtension(file));
                Object.DestroyImmediate(raw);
            }

            int count = textures.Count;
            int cols = Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt((float)count / cols);
            int atlasW = Mathf.NextPowerOfTwo(cols * CellSize);
            int atlasH = Mathf.NextPowerOfTwo(rows * CellSize);

            var atlas = new Texture2D(atlasW, atlasH, TextureFormat.RGBA32, false);
            var clear = new Color32[atlasW * atlasH];
            atlas.SetPixels32(clear);

            var rects = new Rect[count];
            for (int i = 0; i < count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                int px = col * CellSize;
                int py = atlasH - (row + 1) * CellSize;
                atlas.SetPixels(px, py, CellSize, CellSize, textures[i].GetPixels());
                rects[i] = new Rect(px, py, CellSize, CellSize);
                Object.DestroyImmediate(textures[i]);
            }

            atlas.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(AtlasPath)!);
            File.WriteAllBytes(AtlasPath, atlas.EncodeToPNG());
            Object.DestroyImmediate(atlas);

            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            var atlasTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
            var existing = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath);
            if (existing != null) AssetDatabase.DeleteAsset(AssetPath);

            var spriteAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            spriteAsset.spriteSheet = atlasTex;

            Shader shader = Shader.Find("TextMeshPro/Sprite");
            if (shader != null)
            {
                var mat = new Material(shader);
                mat.SetTexture(ShaderUtilities.ID_MainTex, atlasTex);
                spriteAsset.material = mat;
                AssetDatabase.CreateAsset(spriteAsset, AssetPath);
                AssetDatabase.AddObjectToAsset(mat, spriteAsset);
            }
            else
            {
                AssetDatabase.CreateAsset(spriteAsset, AssetPath);
            }

            var glyphTable = new List<TMP_SpriteGlyph>(count);
            var charTable = new List<TMP_SpriteCharacter>(count);
            for (int i = 0; i < count; i++)
            {
                var r = rects[i];
                var glyph = new TMP_SpriteGlyph
                {
                    index = (uint)i,
                    metrics = new GlyphMetrics(r.width, r.height, 0, r.height * 0.85f, r.width),
                    glyphRect = new GlyphRect((int)r.x, (int)r.y, (int)r.width, (int)r.height),
                    scale = 1.0f,
                    atlasIndex = 0
                };
                glyphTable.Add(glyph);

                var ch = new TMP_SpriteCharacter(0xE000u + (uint)i, glyph)
                {
                    name = names[i],
                    scale = 1.0f
                };
                charTable.Add(ch);
            }

            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var t = typeof(TMP_SpriteAsset);
            t.GetField("m_Version", flags)?.SetValue(spriteAsset, "1.1.0");
            t.GetField("m_SpriteGlyphTable", flags)?.SetValue(spriteAsset, glyphTable);
            t.GetField("m_SpriteCharacterTable", flags)?.SetValue(spriteAsset, charTable);
            var faceInfo = new FaceInfo
            {
                familyName = "AbyssInlineIcons",
                pointSize = CellSize,
                scale = 1f,
                ascentLine = CellSize * 0.85f,
                capLine = CellSize * 0.85f,
                meanLine = CellSize * 0.5f,
                baseline = 0f,
                descentLine = -CellSize * 0.15f,
                lineHeight = CellSize
            };
            t.GetField("m_FaceInfo", flags)?.SetValue(spriteAsset, faceInfo);

            // Only invoke lookup rebuild safely; Unity TMP re-indexes on load as well.
            if (spriteAsset.spriteCharacterTable != null && spriteAsset.spriteGlyphTable != null)
            {
                try
                {
                    spriteAsset.UpdateLookupTables();
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[Phase0SpriteAssetBuilder] UpdateLookupTables deferred to asset reload: {ex.Message}");
                }
            }

            EditorUtility.SetDirty(spriteAsset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Phase0SpriteAssetBuilder] Built {AssetPath} with {count} inline icon glyphs ({atlasW}x{atlasH}).");
        }

        [MenuItem("Tools/LimboTales/Build Phase 0 Shader Materials")]
        public static void BuildPhase0Materials()
        {
            string[] shaderNames =
            {
                "AbyssCorruptionTentacles",
                "AbyssPurifyDissolve",
                "AbyssRarityHologram",
                "AbyssHitFlash2D",
                "AbyssFloorMiasmaFog",
                "AbyssStealthShield2D"
            };
            int created = 0;
            foreach (string name in shaderNames)
            {
                Shader? shader = Shader.Find($"LimboTales/{name}");
                if (shader == null)
                {
                    Debug.LogError($"[Phase0SpriteAssetBuilder] Missing shader: LimboTales/{name}");
                    continue;
                }
                string matPath = $"Assets/_Project/Art/Shaders/{name}.mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (existing == null)
                {
                    var mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, matPath);
                    created++;
                }
                else if (existing.shader != shader)
                {
                    existing.shader = shader;
                    EditorUtility.SetDirty(existing);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Phase0SpriteAssetBuilder] Verified 6 Phase 0 materials (created={created}).");
        }

        public static void BuildAllPhase0ArtifactsBatch()
        {
            BuildInlineSpriteAsset();
            BuildPhase0Materials();
        }

        private static Texture2D ResizeToCell(Texture2D src, int size)
        {
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var dst = new Texture2D(size, size, TextureFormat.RGBA32, false);
            dst.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            dst.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return dst;
        }
    }
}
