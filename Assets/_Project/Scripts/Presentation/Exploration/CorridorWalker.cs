#nullable enable
using System.Collections;
using LimboTales.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LimboTales.Presentation.Exploration
{
    public sealed class CorridorWalker : MonoBehaviour
    {
        [Header("Corridor Visuals")]
        [SerializeField] private SpriteRenderer? backgroundRenderer;
        [SerializeField] private SpriteRenderer? floorTileA;
        [SerializeField] private SpriteRenderer? floorTileB;
        [SerializeField] private SpriteRenderer[] heroRenderers = new SpriteRenderer[3];
        [SerializeField] private SpriteRenderer? landmarkRenderer;
        [SerializeField] private SpriteRenderer? landmarkGlowRenderer;
        [SerializeField] private SpriteRenderer? darkEyesRenderer;
        [SerializeField] private SpriteRenderer[] extraDarkEyes = new SpriteRenderer[0];

        [Header("2.5D Fog & Parallax")]
        [SerializeField] private SpriteRenderer? fogLayerA;
        [SerializeField] private SpriteRenderer? fogLayerB;

        [Header("URP 2D Torch Lighting")]
        [SerializeField] private Light2D? globalLight;
        [SerializeField] private Light2D? partyTorchLight;

        private readonly UnitVisualEntry?[] _heroVisuals = new UnitVisualEntry?[3];
        private readonly Vector3[] _heroBasePos = new Vector3[3];
        private float _tileWidthWorld = 4.0f;
        private float _fogWidthWorld = 8.0f;
        private Vector3 _bgBasePos;
        private ChromaticAberration? _cachedChromatic;
        private float _idleTimer;
        private int _idleFrame;
        private bool _isMarching;
        private int _torchPercent = 100;

        public void ConfigureReferences(
            SpriteRenderer? bg,
            SpriteRenderer? tileA,
            SpriteRenderer? tileB,
            SpriteRenderer[] heroes,
            SpriteRenderer? landmark,
            SpriteRenderer? darkEyes,
            Light2D? global,
            Light2D? torch,
            SpriteRenderer? fogA = null,
            SpriteRenderer? fogB = null,
            SpriteRenderer[]? extraEyes = null,
            SpriteRenderer? lmGlow = null)
        {
            backgroundRenderer = bg;
            floorTileA = tileA;
            floorTileB = tileB;
            heroRenderers = heroes;
            landmarkRenderer = landmark;
            darkEyesRenderer = darkEyes;
            globalLight = global;
            partyTorchLight = torch;
            if (fogA != null) fogLayerA = fogA;
            if (fogB != null) fogLayerB = fogB;
            if (extraEyes != null) extraDarkEyes = extraEyes;
            if (lmGlow != null) landmarkGlowRenderer = lmGlow;
            if (backgroundRenderer != null) _bgBasePos = backgroundRenderer.transform.localPosition;
            CacheHeroAnchors();
        }

        public void SetupPartyVisuals(PrototypeDataAsset data, int floor, string[] heroDefIds)
        {
            CacheHeroAnchors();
            SetFloorBackground(data.GetFloorBackground(floor));

            if (floorTileA != null && floorTileA.sprite != null)
            {
                _tileWidthWorld = floorTileA.sprite.bounds.size.x;
            }
            if (fogLayerA != null && fogLayerA.sprite != null)
            {
                _fogWidthWorld = fogLayerA.sprite.bounds.size.x * Mathf.Max(0.1f, fogLayerA.transform.localScale.x);
            }
            if (backgroundRenderer != null)
            {
                _bgBasePos = backgroundRenderer.transform.localPosition;
            }

            for (int i = 0; i < heroRenderers.Length && i < heroDefIds.Length; i++)
            {
                _heroVisuals[i] = data.FindUnitVisual(heroDefIds[i]);
                var sr = heroRenderers[i];
                if (sr != null && _heroVisuals[i] != null && _heroVisuals[i]!.idleFrames.Length > 0)
                {
                    sr.sprite = _heroVisuals[i]!.idleFrames[0];
                }
            }

            if (landmarkRenderer != null) landmarkRenderer.enabled = false;
            SetTorchLevel(100);
        }

        public void SetFloorBackground(Sprite? bgSprite)
        {
            if (backgroundRenderer != null && bgSprite != null)
            {
                backgroundRenderer.sprite = bgSprite;
            }
        }

        public void SetTorchLevel(int torchPercent)
        {
            _torchPercent = Mathf.Clamp(torchPercent, 0, 100);
            float t = _torchPercent / 100f;

            if (globalLight != null)
            {
                globalLight.intensity = Mathf.Lerp(0.28f, 0.72f, t);
            }

            if (partyTorchLight != null)
            {
                partyTorchLight.pointLightOuterRadius = Mathf.Lerp(2.1f, 5.4f, t);
                partyTorchLight.intensity = Mathf.Lerp(0.75f, 1.55f, t);
            }

            bool showEyes = _torchPercent < 45;
            if (darkEyesRenderer != null)
            {
                darkEyesRenderer.enabled = showEyes;
            }
            for (int i = 0; i < extraDarkEyes.Length; i++)
            {
                if (extraDarkEyes[i] != null) extraDarkEyes[i].enabled = showEyes;
            }
            if (_torchPercent >= 25 && _cachedChromatic != null)
            {
                _cachedChromatic.intensity.overrideState = true;
                _cachedChromatic.intensity.value = 0f;
            }
        }

        public void ShowLandmark(Sprite? sprite, bool visible)
        {
            if (landmarkRenderer == null) return;
            landmarkRenderer.sprite = sprite;
            bool active = visible && sprite != null;
            landmarkRenderer.enabled = active;
            if (landmarkGlowRenderer != null) landmarkGlowRenderer.enabled = active;
            if (active)
            {
                landmarkRenderer.transform.localPosition = new Vector3(2.25f, -0.50f, 0f);
                if (landmarkGlowRenderer != null)
                {
                    landmarkGlowRenderer.transform.localPosition = new Vector3(2.25f, -0.45f, 0f);
                }
            }
        }

        public IEnumerator PlayMarchForwardCoroutine(float duration, Sprite? approachingLandmark)
        {
            _isMarching = true;
            if (landmarkRenderer != null)
            {
                landmarkRenderer.sprite = approachingLandmark;
                landmarkRenderer.enabled = approachingLandmark != null;
                landmarkRenderer.transform.localPosition = new Vector3(4.2f, -0.50f, 0f);
                if (landmarkGlowRenderer != null)
                {
                    landmarkGlowRenderer.enabled = approachingLandmark != null;
                    landmarkGlowRenderer.transform.localPosition = new Vector3(4.2f, -0.45f, 0f);
                }
            }

            float elapsed = 0f;
            float speed = 3.2f;
            while (elapsed < duration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / duration);

                ScrollFloor(dt * speed);
                if (backgroundRenderer != null)
                {
                    float swayX = Mathf.Sin(u * Mathf.PI) * -0.22f;
                    backgroundRenderer.transform.localPosition = _bgBasePos + new Vector3(swayX, 0f, 0f);
                }

                if (landmarkRenderer != null && landmarkRenderer.enabled)
                {
                    Vector3 lp = landmarkRenderer.transform.localPosition;
                    lp.x = Mathf.Lerp(4.2f, 2.25f, u);
                    landmarkRenderer.transform.localPosition = lp;
                    if (landmarkGlowRenderer != null)
                    {
                        landmarkGlowRenderer.transform.localPosition = new Vector3(lp.x, -0.45f, 0f);
                    }
                }

                // Step bobbing on marching heroes
                float walkBob = Mathf.Abs(Mathf.Sin(elapsed * 14f)) * 0.09f;
                for (int i = 0; i < heroRenderers.Length; i++)
                {
                    if (heroRenderers[i] != null)
                    {
                        heroRenderers[i].transform.localPosition = _heroBasePos[i] + new Vector3(0f, walkBob, 0f);
                    }
                }

                yield return null;
            }

            for (int i = 0; i < heroRenderers.Length; i++)
            {
                if (heroRenderers[i] != null)
                {
                    heroRenderers[i].transform.localPosition = _heroBasePos[i];
                }
            }
            _isMarching = false;
            if (backgroundRenderer != null)
            {
                backgroundRenderer.transform.localPosition = _bgBasePos;
            }
        }

        private void ScrollFog(float dx)
        {
            if (fogLayerA == null || fogLayerB == null) return;
            Vector3 pa = fogLayerA.transform.localPosition;
            Vector3 pb = fogLayerB.transform.localPosition;
            pa.x -= dx;
            pb.x -= dx;
            if (pa.x <= -_fogWidthWorld) pa.x += _fogWidthWorld * 2f;
            if (pb.x <= -_fogWidthWorld) pb.x += _fogWidthWorld * 2f;
            fogLayerA.transform.localPosition = pa;
            fogLayerB.transform.localPosition = pb;
        }

        private void ScrollFloor(float dx)
        {
            if (floorTileA == null || floorTileB == null) return;
            Vector3 pa = floorTileA.transform.localPosition;
            Vector3 pb = floorTileB.transform.localPosition;
            pa.x -= dx;
            pb.x -= dx;
            if (pa.x <= -_tileWidthWorld) pa.x += _tileWidthWorld * 2f;
            if (pb.x <= -_tileWidthWorld) pb.x += _tileWidthWorld * 2f;
            floorTileA.transform.localPosition = pa;
            floorTileB.transform.localPosition = pb;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            ScrollFog(dt * (_isMarching ? 1.8f : 0.35f));

            if (partyTorchLight != null)
            {
                float baseInt = Mathf.Lerp(0.75f, 1.55f, _torchPercent / 100f);
                partyTorchLight.intensity = baseInt + Mathf.Sin(t * 9.5f) * 0.10f;
            }

            if (landmarkRenderer != null && landmarkRenderer.enabled)
            {
                float lmPulse = 1f + 0.045f * Mathf.Sin(t * 3.8f);
                landmarkRenderer.transform.localScale = Vector3.one * lmPulse;
                if (landmarkGlowRenderer != null)
                {
                    landmarkGlowRenderer.transform.localScale = Vector3.one * (1.25f + 0.15f * Mathf.Sin(t * 3.8f));
                    float gA = 0.22f + 0.14f * Mathf.Sin(t * 4.2f);
                    landmarkGlowRenderer.color = new Color(1f, 0.80f, 0.35f, gA);
                }
            }

            UpdateAbyssalEyesAndPanic(t);

            _idleTimer += dt;
            float frameInterval = _isMarching ? 0.14f : 0.42f;
            if (_idleTimer >= frameInterval)
            {
                _idleTimer = 0f;
                _idleFrame++;
                for (int i = 0; i < heroRenderers.Length; i++)
                {
                    var sr = heroRenderers[i];
                    var vis = _heroVisuals[i];
                    if (sr != null && vis != null && vis.idleFrames.Length > 0)
                    {
                        sr.sprite = vis.idleFrames[_idleFrame % vis.idleFrames.Length];
                    }
                }
            }
        }

        private void UpdateAbyssalEyesAndPanic(float t)
        {
            if (_torchPercent < 45)
            {
                float lowBoost = _torchPercent < 25 ? 1f : 0.65f;
                Color eyeColor = _torchPercent < 25
                    ? new Color(1f, 0.18f, 0.35f, 1f)
                    : new Color(0.85f, 0.35f, 0.95f, 1f);

                ApplyBlinkWave(darkEyesRenderer, t, 0f, eyeColor, lowBoost);
                for (int i = 0; i < extraDarkEyes.Length; i++)
                {
                    ApplyBlinkWave(extraDarkEyes[i], t, (i + 1) * 1.37f, eyeColor, lowBoost);
                }
            }

            if (_torchPercent < 25)
            {
                if (_cachedChromatic == null)
                {
                    var vol = FindAnyObjectByType<Volume>();
                    if (vol != null && vol.sharedProfile != null && vol.sharedProfile.TryGet<ChromaticAberration>(out var ca))
                    {
                        _cachedChromatic = ca;
                    }
                }
                if (_cachedChromatic != null)
                {
                    _cachedChromatic.intensity.overrideState = true;
                    _cachedChromatic.intensity.value = 0.08f + 0.14f * (0.5f + 0.5f * Mathf.Sin(t * 4.5f));
                }
            }
        }

        private static void ApplyBlinkWave(SpriteRenderer? sr, float t, float offset, Color baseColor, float intensity)
        {
            if (sr == null || !sr.enabled) return;
            float cycle = Mathf.Repeat(t * 0.34f + offset, 1f);
            float blink = (cycle > 0.88f && cycle < 0.96f) ? 0.05f : 1f;
            float pulse = 0.72f + 0.28f * Mathf.Sin(t * 3.1f + offset);
            sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, blink * pulse * intensity);
        }

        private void OnDisable()
        {
            if (_cachedChromatic != null)
            {
                _cachedChromatic.intensity.overrideState = true;
                _cachedChromatic.intensity.value = 0f;
            }
        }

        private void CacheHeroAnchors()
        {
            for (int i = 0; i < heroRenderers.Length; i++)
            {
                if (heroRenderers[i] != null)
                {
                    _heroBasePos[i] = heroRenderers[i].transform.localPosition;
                }
            }
        }
    }
}
