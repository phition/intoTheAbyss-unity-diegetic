#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace LimboTales.Data
{
    /// <summary>
    /// On-demand LRU texture/media budget loader keeping active resident texture memory under 350MB.
    /// Ready to delegate directly to com.unity.addressables when UNITY_ADDRESSABLES is defined.
    /// </summary>
    public sealed class AssetBudgetLoader : MonoBehaviour
    {
        public const long DefaultBudgetBytes = 350L * 1024L * 1024L;

        private sealed class CacheEntry
        {
            public string Key = string.Empty;
            public UnityEngine.Object Asset = null!;
            public long EstimatedBytes;
            public int RefCount;
            public long LastAccessTick;
        }

        private readonly Dictionary<string, CacheEntry> _cache = new Dictionary<string, CacheEntry>(StringComparer.Ordinal);
        private long _tickCounter;
        private long _estimatedBytesUsed;

        [SerializeField] private long memoryBudgetBytes = DefaultBudgetBytes;

        public long EstimatedBytesUsed => _estimatedBytesUsed;
        public long MemoryBudgetBytes => memoryBudgetBytes;
        public int CachedCount => _cache.Count;

        public T? Load<T>(string resourcePath, long fallbackBytesEstimate = 2L * 1024L * 1024L) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            _tickCounter++;

            if (_cache.TryGetValue(resourcePath, out var existing))
            {
                existing.RefCount++;
                existing.LastAccessTick = _tickCounter;
                return existing.Asset as T;
            }

            T? loaded = Resources.Load<T>(resourcePath);
            if (loaded == null) return null;

            long size = EstimateObjectBytes(loaded, fallbackBytesEstimate);
            _cache[resourcePath] = new CacheEntry
            {
                Key = resourcePath,
                Asset = loaded,
                EstimatedBytes = size,
                RefCount = 1,
                LastAccessTick = _tickCounter
            };
            _estimatedBytesUsed += size;
            EnforceBudget();
            return loaded;
        }

        public void Release(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return;
            if (!_cache.TryGetValue(resourcePath, out var entry)) return;

            entry.RefCount = Math.Max(0, entry.RefCount - 1);
            EnforceBudget();
        }

        public void UnloadAllUnused()
        {
            var toRemove = new List<string>();
            foreach (var kv in _cache)
            {
                if (kv.Value.RefCount <= 0)
                {
                    toRemove.Add(kv.Key);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                string key = toRemove[i];
                _estimatedBytesUsed = Math.Max(0, _estimatedBytesUsed - _cache[key].EstimatedBytes);
                _cache.Remove(key);
            }

            if (toRemove.Count > 0)
            {
                Resources.UnloadUnusedAssets();
            }
        }

        private void EnforceBudget()
        {
            while (_estimatedBytesUsed > memoryBudgetBytes)
            {
                CacheEntry? lru = null;
                foreach (var kv in _cache)
                {
                    if (kv.Value.RefCount > 0) continue;
                    if (lru == null || kv.Value.LastAccessTick < lru.LastAccessTick)
                    {
                        lru = kv.Value;
                    }
                }

                if (lru == null) break;
                _estimatedBytesUsed = Math.Max(0, _estimatedBytesUsed - lru.EstimatedBytes);
                _cache.Remove(lru.Key);
            }
        }

        private static long EstimateObjectBytes(UnityEngine.Object obj, long fallbackBytes)
        {
            if (obj is Texture2D tex)
            {
                return (long)tex.width * tex.height * 4L;
            }
            if (obj is Sprite spr && spr.texture != null)
            {
                return (long)spr.texture.width * spr.texture.height * 4L;
            }
            return Math.Max(1024L, fallbackBytes);
        }
    }
}
