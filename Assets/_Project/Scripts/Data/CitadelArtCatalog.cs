#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

namespace LimboTales.Data
{
    [CreateAssetMenu(fileName = "CitadelArtCatalog", menuName = "LimboTales/Citadel Art Catalog")]
    public sealed class CitadelArtCatalog : ScriptableObject
    {
        [Serializable]
        public struct NamedSprite
        {
            public string key;
            public Sprite? sprite;
        }

        [Serializable]
        public struct DioramaBuildingRegion
        {
            public string key;
            public Vector2 anchorMin;
            public Vector2 anchorMax;
            public Sprite? builtCutoutSprite;
            public Sprite? grandCutoutSprite;
        }

        [Header("Exterior")]
        public Sprite? exteriorStillSprite;
        public VideoClip? exteriorBonfireClip;
        public Material? livePortraitMaterial;

        [Header("Living Diorama Panorama")]
        public Sprite? exteriorDioramaRuinsSprite;
        public Sprite? exteriorDioramaBuiltSprite;
        public Sprite? exteriorDioramaGrandSprite;
        public DioramaBuildingRegion[] dioramaRegions = Array.Empty<DioramaBuildingRegion>();

        [Header("Interior, NPC, Icon & Portrait Libraries")]
        public NamedSprite[] interiorSprites = Array.Empty<NamedSprite>();
        public NamedSprite[] npcSprites = Array.Empty<NamedSprite>();
        public NamedSprite[] iconSprites = Array.Empty<NamedSprite>();
        public NamedSprite[] portraitSprites = Array.Empty<NamedSprite>();
        public Sprite? factionWarStarMapSprite;

        private Dictionary<string, Sprite>? _interiorMap;
        private Dictionary<string, Sprite>? _npcMap;
        private Dictionary<string, Sprite>? _iconMap;
        private Dictionary<string, Sprite>? _portraitMap;

        public bool HasLivingDiorama =>
            exteriorDioramaRuinsSprite != null &&
            dioramaRegions != null &&
            dioramaRegions.Length > 0;

        public bool TryGetDioramaRegion(string? key, out DioramaBuildingRegion region)
        {
            if (!string.IsNullOrEmpty(key) && dioramaRegions != null)
            {
                for (int i = 0; i < dioramaRegions.Length; i++)
                {
                    if (string.Equals(dioramaRegions[i].key, key, StringComparison.OrdinalIgnoreCase))
                    {
                        region = dioramaRegions[i];
                        return true;
                    }
                }
            }
            region = default;
            return false;
        }

        public Sprite? GetInterior(string? key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            EnsureMaps();
            if (_interiorMap!.TryGetValue(key, out var s)) return s;
            if (!key.StartsWith("menu_", StringComparison.OrdinalIgnoreCase) &&
                _interiorMap.TryGetValue("menu_" + key, out var prefixed))
            {
                return prefixed;
            }
            return null;
        }

        public Sprite? GetNpc(string? key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            EnsureMaps();
            if (_npcMap!.TryGetValue(key, out var s)) return s;
            if (!key.StartsWith("npc_", StringComparison.OrdinalIgnoreCase) &&
                _npcMap.TryGetValue("npc_" + key, out var prefixed))
            {
                return prefixed;
            }
            return null;
        }

        public Sprite? GetIcon(string? key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            EnsureMaps();
            if (_iconMap!.TryGetValue(key, out var s)) return s;
            return null;
        }

        public Sprite? GetPortrait(string? classId)
        {
            if (string.IsNullOrEmpty(classId)) return null;
            EnsureMaps();

            if (_portraitMap!.TryGetValue(classId, out var exact)) return exact;
            if (_portraitMap.TryGetValue("portrait_" + classId, out var pref)) return pref;

            string norm = classId.Trim().ToLowerInvariant();
            if (norm.StartsWith("t1_", StringComparison.Ordinal) ||
                norm.StartsWith("t2_", StringComparison.Ordinal) ||
                norm.StartsWith("t3_", StringComparison.Ordinal))
            {
                if (_portraitMap.TryGetValue("portrait_" + norm, out var tierPref)) return tierPref;
            }

            foreach (var kv in _portraitMap)
            {
                if (kv.Key.IndexOf(norm, StringComparison.OrdinalIgnoreCase) >= 0)
                    return kv.Value;
            }

            // Semantic fallback to core archetypes
            if (norm.Contains("knight") || norm.Contains("guard") || norm.Contains("paladin") || norm.Contains("squire") || norm.Contains("warden"))
                return GetFirstMatching("paladin", "squire", "guardian", "bastion");
            if (norm.Contains("rogue") || norm.Contains("shadow") || norm.Contains("assassin") || norm.Contains("blade"))
                return GetFirstMatching("assassin", "rogue", "shadow_phantom");
            if (norm.Contains("mage") || norm.Contains("elem") || norm.Contains("wizard") || norm.Contains("scholar") || norm.Contains("chrono"))
                return GetFirstMatching("elementalist", "apprentice", "scholar", "calamity_mage");
            if (norm.Contains("priest") || norm.Contains("cleric") || norm.Contains("saint") || norm.Contains("acolyte"))
                return GetFirstMatching("cleric", "acolyte", "war_priest");
            if (norm.Contains("gun") || norm.Contains("sniper") || norm.Contains("deadeye") || norm.Contains("archer") || norm.Contains("ranger"))
                return GetFirstMatching("gunner", "sharpshooter", "gun_meister");
            if (norm.Contains("war") || norm.Contains("berserk") || norm.Contains("slayer") || norm.Contains("vanguard"))
                return GetFirstMatching("berserker", "vanguard", "warlord");

            return portraitSprites.Length > 0 ? portraitSprites[0].sprite : null;
        }

        private Sprite? GetFirstMatching(params string[] candidates)
        {
            if (_portraitMap == null) return null;
            foreach (string c in candidates)
            {
                foreach (var kv in _portraitMap)
                {
                    if (kv.Key.IndexOf(c, StringComparison.OrdinalIgnoreCase) >= 0)
                        return kv.Value;
                }
            }
            return portraitSprites.Length > 0 ? portraitSprites[0].sprite : null;
        }

        private void OnEnable()
        {
            InvalidateCaches();
        }

        public void InvalidateCaches()
        {
            _interiorMap = null;
            _npcMap = null;
            _iconMap = null;
            _portraitMap = null;
        }

        private void EnsureMaps()
        {
            _interiorMap ??= BuildMap(interiorSprites);
            _npcMap ??= BuildMap(npcSprites);
            _iconMap ??= BuildMap(iconSprites);
            _portraitMap ??= BuildMap(portraitSprites);
        }

        private static Dictionary<string, Sprite> BuildMap(NamedSprite[] entries)
        {
            var dict = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            if (entries == null) return dict;
            for (int i = 0; i < entries.Length; i++)
            {
                if (!string.IsNullOrEmpty(entries[i].key) && entries[i].sprite != null)
                {
                    dict[entries[i].key] = entries[i].sprite!;
                }
            }
            return dict;
        }
    }
}
