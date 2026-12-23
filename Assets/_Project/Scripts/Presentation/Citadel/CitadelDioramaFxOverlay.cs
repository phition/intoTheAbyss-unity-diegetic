#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Lightweight zero-allocation pooled uGUI ambient FX layer for the Living Citadel Diorama.
    /// Renders chimney smoke, bonfire embers, cyan ether wisps, violet soul motes, watchtower beacon sparks,
    /// lantern breathing glows, cemetery spirit wisps, arrears warning sparks, and upgrade bursts.
    /// </summary>
    public sealed class CitadelDioramaFxOverlay : MonoBehaviour
    {
        public struct BuildingFxState
        {
            public string Key;
            public Vector2 AnchorMin;
            public Vector2 AnchorMax;
            public int Tier; // 0=Ruins, 1=Built, 2=Grand
            public bool IsPaused;
            public bool IsArrears;
            public int BonfireStacks;
            public bool BonfireWarmth;
        }

        private enum ParticleKind
        {
            Smoke,
            Ember,
            EtherSteam,
            SoulMote,
            SpiritWisp,
            ArrearsSpark,
            UpgradeBurst
        }

        private struct PooledParticle
        {
            public bool Active;
            public ParticleKind Kind;
            public Image Image;
            public RectTransform Rect;
            public Vector2 NormPos;
            public Vector2 NormVel;
            public float Age;
            public float Lifetime;
            public float StartSize;
            public float EndSize;
            public Color BaseColor;
            public float MaxAlpha;
            public float SwayPhase;
            public float SwayAmp;
        }

        private struct GlowOrb
        {
            public string Key;
            public Image Image;
            public RectTransform Rect;
            public Color Color;
            public float BaseAlpha;
            public float Phase;
            public bool Active;
        }

        private const int MaxParticles = 96;

        private RectTransform? _root;
        private readonly PooledParticle[] _particles = new PooledParticle[MaxParticles];
        private readonly Dictionary<string, BuildingFxState> _states =
            new Dictionary<string, BuildingFxState>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, float> _spawnAccum =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly List<GlowOrb> _glowOrbs = new List<GlowOrb>(10);
        private readonly System.Random _rng = new System.Random(20261223);

        private static Sprite? _softOrbSprite;
        private static Sprite? _softSmokeSprite;
        private bool _initialized;

        public int ActiveParticleCount { get; private set; }
        public int ActiveEmitterCount { get; private set; }

        public static CitadelDioramaFxOverlay MountUnder(RectTransform panoramaContainer, int siblingIndex)
        {
            var existing = panoramaContainer.Find("DioramaAmbientFxOverlay");
            if (existing != null && existing.TryGetComponent<CitadelDioramaFxOverlay>(out var found))
            {
                found.EnsureInitialized();
                existing.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, panoramaContainer.childCount - 1));
                return found;
            }

            var go = new GameObject("DioramaAmbientFxOverlay", typeof(RectTransform));
            go.transform.SetParent(panoramaContainer, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            go.transform.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, panoramaContainer.childCount - 1));

            var overlay = go.AddComponent<CitadelDioramaFxOverlay>();
            overlay.EnsureInitialized();
            return overlay;
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _root = GetComponent<RectTransform>();

            var orbSp = GetSoftOrbSprite();
            for (int i = 0; i < MaxParticles; i++)
            {
                var pGo = new GameObject($"FxP_{i}", typeof(RectTransform), typeof(Image));
                pGo.transform.SetParent(_root, false);
                var prt = pGo.GetComponent<RectTransform>();
                prt.pivot = new Vector2(0.5f, 0.5f);
                var img = pGo.GetComponent<Image>();
                img.sprite = orbSp;
                img.raycastTarget = false;
                img.enabled = false;
                _particles[i] = new PooledParticle
                {
                    Active = false,
                    Image = img,
                    Rect = prt
                };
            }
        }

        public void SyncBuildingStates(IReadOnlyDictionary<string, BuildingFxState> states)
        {
            EnsureInitialized();
            _states.Clear();
            int emitters = 0;

            foreach (var kv in states)
            {
                var s = kv.Value;
                _states[kv.Key] = s;
                if (IsEmitterActive(s)) emitters++;
            }
            ActiveEmitterCount = emitters;
            RebuildGlowOrbs();
        }

        private static bool IsEmitterActive(BuildingFxState s)
        {
            string k = (s.Key ?? string.Empty).ToLowerInvariant();
            if (k == "bonfire") return s.BonfireWarmth || s.BonfireStacks > 0;
            if (s.IsPaused) return false;
            if (s.IsArrears) return true;
            return k switch
            {
                "blacksmith" => s.Tier >= 1,
                "alchemy" => s.Tier >= 1,
                "sanctuary" => s.Tier >= 1,
                "quests" => s.Tier >= 2,
                "tavern" => s.Tier >= 1,
                "infirmary" => s.Tier >= 1,
                "market" => s.Tier >= 1,
                "cemetery" => s.Tier >= 1,
                _ => false
            };
        }

        private void RebuildGlowOrbs()
        {
            if (_root == null) return;
            for (int i = 0; i < _glowOrbs.Count; i++)
            {
                var g = _glowOrbs[i];
                g.Active = false;
                if (g.Image != null) g.Image.enabled = false;
                _glowOrbs[i] = g;
            }

            ConfigureOrb("bonfire", new Vector2(0.55f, 0.44f), 118f, new Color(1.00f, 0.56f, 0.16f, 1f), 0.24f, 0.0f);
            ConfigureOrb("sanctuary", new Vector2(0.50f, 0.46f), 74f, new Color(0.76f, 0.44f, 1.00f, 1f), 0.18f, 1.1f);
            ConfigureOrb("alchemy", new Vector2(0.50f, 0.45f), 76f, new Color(0.24f, 0.90f, 0.98f, 1f), 0.18f, 2.0f);
            ConfigureOrb("tavern", new Vector2(0.56f, 0.42f), 58f, new Color(1.00f, 0.72f, 0.28f, 1f), 0.13f, 2.9f);
            ConfigureOrb("infirmary", new Vector2(0.50f, 0.36f), 56f, new Color(0.62f, 0.96f, 0.78f, 1f), 0.12f, 3.7f);
            ConfigureOrb("market", new Vector2(0.50f, 0.52f), 62f, new Color(0.84f, 0.50f, 0.96f, 1f), 0.13f, 4.4f);
            ConfigureOrb("quests", new Vector2(0.54f, 0.80f), 46f, new Color(1.00f, 0.62f, 0.22f, 1f), 0.22f, 5.1f);
        }

        private void ConfigureOrb(string key, Vector2 localUv, float sizePx, Color color, float baseAlpha, float phase)
        {
            if (_root == null || !_states.TryGetValue(key, out var s)) return;

            bool show = key == "bonfire"
                ? (s.BonfireWarmth || s.BonfireStacks > 0)
                : key == "quests"
                    ? (s.Tier >= 2 && !s.IsPaused)
                    : (s.Tier >= 1 && !s.IsPaused);
            if (!show) return;

            float intensity = key == "bonfire"
                ? (s.BonfireWarmth ? 1.0f : Mathf.Clamp01(s.BonfireStacks / 5f))
                : (s.Tier >= 2 ? 1.25f : 0.90f);

            int idx = -1;
            for (int i = 0; i < _glowOrbs.Count; i++)
            {
                if (string.Equals(_glowOrbs[i].Key, key, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
            }

            if (idx < 0)
            {
                var gGo = new GameObject($"GlowOrb_{key}", typeof(RectTransform), typeof(Image));
                gGo.transform.SetParent(_root, false);
                gGo.transform.SetAsFirstSibling();
                var rt = gGo.GetComponent<RectTransform>();
                var img = gGo.GetComponent<Image>();
                img.sprite = GetSoftOrbSprite();
                img.raycastTarget = false;
                _glowOrbs.Add(new GlowOrb { Key = key, Image = img, Rect = rt });
                idx = _glowOrbs.Count - 1;
            }

            var orb = _glowOrbs[idx];
            Vector2 norm = LocalToPanorama(s, localUv);
            orb.Rect.anchorMin = norm;
            orb.Rect.anchorMax = norm;
            orb.Rect.anchoredPosition = Vector2.zero;
            orb.Rect.sizeDelta = new Vector2(sizePx * intensity, sizePx * intensity);
            orb.Color = color;
            orb.BaseAlpha = baseAlpha * intensity;
            orb.Phase = phase;
            orb.Active = true;
            orb.Image.color = new Color(color.r, color.g, color.b, orb.BaseAlpha);
            orb.Image.enabled = true;
            _glowOrbs[idx] = orb;
        }

        public void SpawnUpgradeBurst(string key)
        {
            EnsureInitialized();
            if (!_states.TryGetValue(key, out var s)) return;
            Vector2 center = (s.AnchorMin + s.AnchorMax) * 0.5f;

            for (int i = 0; i < 12; i++)
            {
                float angle = (Mathf.PI * 2f * i) / 12f + RandRange(-0.18f, 0.18f);
                float speed = RandRange(0.035f, 0.075f);
                Vector2 vel = new Vector2(Mathf.Cos(angle) * speed * 0.85f, Mathf.Sin(angle) * speed + 0.03f);
                SpawnParticle(
                    ParticleKind.UpgradeBurst,
                    center + new Vector2(RandRange(-0.02f, 0.02f), RandRange(-0.02f, 0.02f)),
                    vel,
                    RandRange(0.55f, 0.90f),
                    RandRange(10f, 16f),
                    2f,
                    new Color(1.00f, 0.86f, 0.34f, 1f),
                    0.92f,
                    0.004f);
            }
            RecountActiveParticles();
        }

        public void ClearParticles()
        {
            EnsureInitialized();
            for (int i = 0; i < MaxParticles; i++)
            {
                _particles[i].Active = false;
                if (_particles[i].Image != null) _particles[i].Image.enabled = false;
            }
            _spawnAccum.Clear();
            ActiveParticleCount = 0;
        }

        /// <summary>
        /// Steps emitters and particles deterministically so initial frames and automated screenshots
        /// display natural mid-flight smoke, embers, ether steam, and soul motes immediately.
        /// </summary>
        public void PrewarmForCapture(float seconds = 1.6f)
        {
            EnsureInitialized();
            ClearParticles();
            const float step = 0.08f;
            int steps = Mathf.Max(1, Mathf.RoundToInt(seconds / step));
            float simTime = 0f;
            for (int i = 0; i < steps; i++)
            {
                simTime += step;
                SimulateStep(step, simTime);
            }
        }

        private void Update()
        {
            if (!_initialized) return;
            SimulateStep(Mathf.Min(Time.unscaledDeltaTime, 0.05f), Time.unscaledTime);
        }

        private void SimulateStep(float dt, float now)
        {
            // Breathing glow orbs
            for (int i = 0; i < _glowOrbs.Count; i++)
            {
                var orb = _glowOrbs[i];
                if (!orb.Active || orb.Image == null) continue;
                float breathe = 0.78f + 0.22f * Mathf.Sin(now * 2.6f + orb.Phase);
                orb.Image.color = new Color(orb.Color.r, orb.Color.g, orb.Color.b, orb.BaseAlpha * breathe);
            }

            // Emit ambient particles per active building
            foreach (var kv in _states)
            {
                var s = kv.Value;
                string k = (s.Key ?? string.Empty).ToLowerInvariant();

                if (k == "bonfire" && (s.BonfireWarmth || s.BonfireStacks > 0))
                {
                    float rate = s.BonfireWarmth ? (s.Tier >= 2 ? 9.0f : 6.0f) : 2.5f;
                    EmitWithRate(k, rate, dt, () =>
                    {
                        Vector2 origin = LocalToPanorama(s, new Vector2(0.55f + RandRange(-0.07f, 0.07f), 0.44f));
                        float rise = s.Tier >= 2 ? RandRange(0.055f, 0.095f) : RandRange(0.038f, 0.068f);
                        SpawnParticle(ParticleKind.Ember, origin, new Vector2(RandRange(-0.012f, 0.012f), rise),
                            RandRange(0.85f, 1.45f), RandRange(5f, 9f), 1.5f,
                            new Color(1.00f, RandRange(0.52f, 0.85f), 0.20f, 1f), 0.90f, 0.008f);
                    });
                }
                else if (k == "blacksmith" && s.Tier >= 1 && !s.IsPaused)
                {
                    EmitWithRate("bs_smoke", 3.6f, dt, () =>
                    {
                        Vector2 origin = LocalToPanorama(s, new Vector2(0.32f + RandRange(-0.03f, 0.03f), 0.72f));
                        SpawnParticle(ParticleKind.Smoke, origin, new Vector2(RandRange(0.008f, 0.020f), RandRange(0.030f, 0.048f)),
                            RandRange(1.4f, 2.2f), 12f, 34f,
                            new Color(0.32f, 0.34f, 0.38f, 1f), 0.28f, 0.006f);
                    });
                    if (s.Tier >= 2)
                    {
                        EmitWithRate("bs_spark", 4.0f, dt, () =>
                        {
                            Vector2 origin = LocalToPanorama(s, new Vector2(0.32f + RandRange(-0.03f, 0.03f), 0.72f));
                            SpawnParticle(ParticleKind.Ember, origin, new Vector2(RandRange(0.002f, 0.018f), RandRange(0.045f, 0.075f)),
                                RandRange(0.75f, 1.25f), RandRange(4f, 7f), 1.2f,
                                new Color(1.00f, 0.68f, 0.22f, 1f), 0.88f, 0.005f);
                        });
                    }
                }
                else if (k == "alchemy" && s.Tier >= 1 && !s.IsPaused)
                {
                    EmitWithRate("alc_steam", 4.2f, dt, () =>
                    {
                        float pipeU = _rng.NextDouble() < 0.5 ? 0.28f : 0.72f;
                        Vector2 origin = LocalToPanorama(s, new Vector2(pipeU + RandRange(-0.03f, 0.03f), 0.76f));
                        SpawnParticle(ParticleKind.EtherSteam, origin, new Vector2(RandRange(-0.008f, 0.014f), RandRange(0.032f, 0.052f)),
                            RandRange(1.2f, 1.9f), 10f, 28f,
                            new Color(0.32f, 0.92f, 0.98f, 1f), 0.30f, 0.007f);
                    });
                }
                else if (k == "sanctuary" && s.Tier >= 1 && !s.IsPaused)
                {
                    EmitWithRate("sanc_mote", s.Tier >= 2 ? 4.8f : 3.0f, dt, () =>
                    {
                        Vector2 origin = LocalToPanorama(s, new Vector2(0.50f + RandRange(-0.14f, 0.14f), 0.38f + RandRange(-0.05f, 0.12f)));
                        bool gold = s.Tier >= 2 && _rng.NextDouble() < 0.45;
                        SpawnParticle(ParticleKind.SoulMote, origin, new Vector2(RandRange(-0.006f, 0.006f), RandRange(0.018f, 0.034f)),
                            RandRange(1.2f, 2.0f), RandRange(5f, 9f), 2f,
                            gold ? new Color(1.00f, 0.86f, 0.38f, 1f) : new Color(0.80f, 0.52f, 1.00f, 1f), 0.82f, 0.010f);
                    });
                }
                else if (k == "quests" && s.Tier >= 2 && !s.IsPaused)
                {
                    EmitWithRate("q_beacon", 4.0f, dt, () =>
                    {
                        Vector2 origin = LocalToPanorama(s, new Vector2(0.54f + RandRange(-0.04f, 0.04f), 0.80f));
                        SpawnParticle(ParticleKind.Ember, origin, new Vector2(RandRange(0.004f, 0.018f), RandRange(0.032f, 0.058f)),
                            RandRange(0.75f, 1.25f), RandRange(4f, 8f), 1.5f,
                            new Color(1.00f, 0.60f, 0.20f, 1f), 0.85f, 0.005f);
                    });
                }
                else if (k == "cemetery" && s.Tier >= 1 && !s.IsPaused)
                {
                    EmitWithRate("cem_wisp", 1.8f, dt, () =>
                    {
                        Vector2 origin = LocalToPanorama(s, new Vector2(RandRange(0.28f, 0.80f), RandRange(0.32f, 0.50f)));
                        SpawnParticle(ParticleKind.SpiritWisp, origin, new Vector2(RandRange(-0.008f, 0.008f), RandRange(0.012f, 0.022f)),
                            RandRange(1.8f, 2.8f), RandRange(7f, 11f), 4f,
                            new Color(0.54f, 0.92f, 0.96f, 1f), 0.44f, 0.012f);
                    });
                }

                if (s.IsArrears && !s.IsPaused)
                {
                    EmitWithRate($"arr_{k}", 3.0f, dt, () =>
                    {
                        Vector2 origin = LocalToPanorama(s, new Vector2(RandRange(0.25f, 0.75f), RandRange(0.30f, 0.72f)));
                        SpawnParticle(ParticleKind.ArrearsSpark, origin, new Vector2(RandRange(-0.010f, 0.010f), RandRange(0.024f, 0.045f)),
                            RandRange(0.65f, 1.15f), RandRange(5f, 8f), 1.5f,
                            new Color(1.00f, 0.26f, 0.34f, 1f), 0.84f, 0.006f);
                    });
                }
            }

            // Advance active particles
            int activeCount = 0;
            for (int i = 0; i < MaxParticles; i++)
            {
                if (!_particles[i].Active) continue;
                ref var p = ref _particles[i];
                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    p.Active = false;
                    p.Image.enabled = false;
                    continue;
                }

                float t = p.Age / p.Lifetime;
                p.NormPos += p.NormVel * dt;
                float sway = Mathf.Sin(now * 3.1f + p.SwayPhase) * p.SwayAmp * dt;
                p.NormPos.x += sway;

                float size = Mathf.Lerp(p.StartSize, p.EndSize, t);
                float alphaCurve = t < 0.22f ? (t / 0.22f) : (1f - (t - 0.22f) / 0.78f);
                alphaCurve = Mathf.Clamp01(alphaCurve);

                p.Rect.anchorMin = p.NormPos;
                p.Rect.anchorMax = p.NormPos;
                p.Rect.anchoredPosition = Vector2.zero;
                p.Rect.sizeDelta = new Vector2(size, size);
                p.Image.color = new Color(p.BaseColor.r, p.BaseColor.g, p.BaseColor.b, p.MaxAlpha * alphaCurve);
                activeCount++;
            }
            ActiveParticleCount = activeCount;
        }

        private void EmitWithRate(string emitterId, float ratePerSec, float dt, Action emitOne)
        {
            _spawnAccum.TryGetValue(emitterId, out float acc);
            acc += ratePerSec * dt;
            int count = 0;
            while (acc >= 1f && count < 3)
            {
                acc -= 1f;
                emitOne();
                count++;
            }
            _spawnAccum[emitterId] = acc;
        }

        private void SpawnParticle(
            ParticleKind kind,
            Vector2 normPos,
            Vector2 normVel,
            float lifetime,
            float startSize,
            float endSize,
            Color baseColor,
            float maxAlpha,
            float swayAmp)
        {
            for (int i = 0; i < MaxParticles; i++)
            {
                if (_particles[i].Active) continue;
                ref var p = ref _particles[i];
                p.Active = true;
                p.Kind = kind;
                p.NormPos = normPos;
                p.NormVel = normVel;
                p.Age = 0f;
                p.Lifetime = lifetime;
                p.StartSize = startSize;
                p.EndSize = endSize;
                p.BaseColor = baseColor;
                p.MaxAlpha = maxAlpha;
                p.SwayPhase = RandRange(0f, Mathf.PI * 2f);
                p.SwayAmp = swayAmp;
                p.Image.sprite = (kind == ParticleKind.Smoke || kind == ParticleKind.EtherSteam)
                    ? GetSoftSmokeSprite()
                    : GetSoftOrbSprite();
                p.Image.color = new Color(baseColor.r, baseColor.g, baseColor.b, 0f);
                p.Image.enabled = true;
                return;
            }
        }

        private void RecountActiveParticles()
        {
            int count = 0;
            for (int i = 0; i < MaxParticles; i++)
            {
                if (_particles[i].Active) count++;
            }
            ActiveParticleCount = count;
        }

        private static Vector2 LocalToPanorama(BuildingFxState s, Vector2 localUv)
        {
            return new Vector2(
                Mathf.Lerp(s.AnchorMin.x, s.AnchorMax.x, localUv.x),
                Mathf.Lerp(s.AnchorMin.y, s.AnchorMax.y, localUv.y));
        }

        private float RandRange(float min, float max) => min + (float)_rng.NextDouble() * (max - min);

        private static Sprite GetSoftOrbSprite()
        {
            if (_softOrbSprite != null) return _softOrbSprite;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "DioramaFxOrb",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            _softOrbSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _softOrbSprite;
        }

        private static Sprite GetSoftSmokeSprite()
        {
            if (_softSmokeSprite != null) return _softSmokeSprite;
            const int size = 48;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "DioramaFxSmoke",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float puff = 0.85f + 0.15f * Mathf.Sin(dx * 5f) * Mathf.Cos(dy * 5f);
                    float a = Mathf.Clamp01(1f - d / puff);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            _softSmokeSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _softSmokeSprite;
        }
    }
}
