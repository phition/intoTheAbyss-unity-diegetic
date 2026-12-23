#nullable enable
using System.Collections;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Data;
using LimboTales.Presentation.Battle;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LimboTales.Presentation.Citadel
{
    public sealed class CitadelDioramaView : MonoBehaviour
    {
        [Header("Diorama Scene Visuals")]
        [SerializeField] private SpriteRenderer? backgroundRenderer;
        [SerializeField] private SpriteRenderer? plazaFloorRenderer;
        [SerializeField] private SpriteRenderer? bonfireRenderer;
        [SerializeField] private Sprite[] bonfireFrames = new Sprite[0];
        [SerializeField] private SpriteRenderer[] buildingRenderers = new SpriteRenderer[5];
        [SerializeField] private SpriteRenderer? selectionHighlightRenderer;
        [SerializeField] private SpriteRenderer[] heroRenderers = new SpriteRenderer[3];

        [Header("URP 2D Lighting")]
        [SerializeField] private Light2D? globalLight;
        [SerializeField] private Light2D? bonfireLight;

        private readonly UnitVisualEntry?[] _heroVisuals = new UnitVisualEntry?[3];
        private readonly Vector3[] _heroAnchors = new Vector3[3];
        private readonly Dictionary<string, Transform> _buildingTransforms = new Dictionary<string, Transform>(System.StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Transform, Vector3> _buildingBaseScales = new Dictionary<Transform, Vector3>();
        private float _bonfireTimer;
        private int _bonfireFrameIndex;
        private float _heroIdleTimer;
        private int _heroIdleFrame;
        private bool _bonfireWarmth = true;
        private Transform? _campBubbleRoot;
        private SpriteRenderer? _campBubbleBg;
        private TextMeshPro? _campBubbleText;
        private int _campBubbleHeroIndex = -1;
        private float _campBubbleTimer;
        private float _campNextSpeakCooldown = 3.2f;
        private PrototypeDataAsset? _cachedData;

        private static readonly string[] CampLines =
        {
            "성화가 따뜻하군...",
            "검날을 갈아두지.",
            "심연의 안개가 짙어졌어.",
            "다음 원정 준비 완료!",
            "에테르 기운이 느껴져."
        };

        public void ConfigureReferences(
            SpriteRenderer? bg,
            SpriteRenderer? floor,
            SpriteRenderer? bonfire,
            Sprite[] bfFrames,
            SpriteRenderer[] buildings,
            SpriteRenderer? selHighlight,
            SpriteRenderer[] heroes,
            Light2D? global,
            Light2D? bfLight)
        {
            backgroundRenderer = bg;
            plazaFloorRenderer = floor;
            bonfireRenderer = bonfire;
            bonfireFrames = bfFrames;
            buildingRenderers = buildings;
            selectionHighlightRenderer = selHighlight;
            heroRenderers = heroes;
            globalLight = global;
            bonfireLight = bfLight;
            CacheHeroAnchors();
        }

        public void SetupHeroes(PrototypeDataAsset data, IReadOnlyList<string>? activeClassIds = null)
        {
            CacheHeroAnchors();
            string[] fallbackIds = { "paladin", "assassin", "elementalist" };
            for (int i = 0; i < heroRenderers.Length && i < 3; i++)
            {
                string cid = (activeClassIds != null && i < activeClassIds.Count) ? activeClassIds[i] : fallbackIds[i];
                _heroVisuals[i] = data.FindUnitVisual(cid);
                var sr = heroRenderers[i];
                if (sr != null && _heroVisuals[i] != null && _heroVisuals[i]!.idleFrames.Length > 0)
                {
                    sr.sprite = _heroVisuals[i]!.idleFrames[0];
                }
            }
        }

        public void RefreshDiorama(
            IReadOnlyList<BuildingState> visibleBuildings,
            string selectedBuildingId,
            PrototypeDataAsset data,
            bool bonfireWarmth)
        {
            _cachedData = data;
            _bonfireWarmth = bonfireWarmth;
            _buildingTransforms.Clear();
            if (bonfireRenderer != null)
            {
                _buildingTransforms["bonfire"] = bonfireRenderer.transform;
                if (!_buildingBaseScales.ContainsKey(bonfireRenderer.transform))
                {
                    _buildingBaseScales[bonfireRenderer.transform] = bonfireRenderer.transform.localScale;
                }
            }
            if (backgroundRenderer != null && data.citadelBackgroundSprite != null)
            {
                backgroundRenderer.sprite = data.citadelBackgroundSprite;
            }

            if (selectionHighlightRenderer != null) selectionHighlightRenderer.enabled = false;

            for (int i = 0; i < buildingRenderers.Length; i++)
            {
                var sr = buildingRenderers[i];
                if (sr == null) continue;
                if (i >= visibleBuildings.Count)
                {
                    sr.gameObject.SetActive(false);
                    continue;
                }

                sr.gameObject.SetActive(true);
                var b = visibleBuildings[i];
                bool isBonfire = string.Equals(b.Id, "bonfire", System.StringComparison.OrdinalIgnoreCase);

                if (!isBonfire)
                {
                    _buildingTransforms[b.Id] = sr.transform;
                    if (!_buildingBaseScales.ContainsKey(sr.transform))
                    {
                        _buildingBaseScales[sr.transform] = sr.transform.localScale;
                    }
                }

                if (isBonfire)
                {
                    // Bonfire lives in the center of the plaza; hide redundant side slot sprite
                    sr.sprite = null;
                }
                else if (!b.Unlocked && b.Level <= 0)
                {
                    sr.sprite = data.citadelRuinLockedSprite;
                    sr.color = new Color(0.75f, 0.75f, 0.82f, 0.90f);
                }
                else
                {
                    string dist = EconomySimulator.GetBuildingDistrict(b.Id);
                    int tier = b.Level >= 7 ? 2 : (b.Level >= 4 ? 1 : 0);
                    Sprite[] tierSprites = dist == "생산"
                        ? data.citadelProdTierSprites
                        : (dist == "군사" ? data.citadelMilitaryTierSprites : data.citadelOuterTierSprites);
                    Sprite? tiered = (tierSprites != null && tier < tierSprites.Length) ? tierSprites[tier] : null;
                    sr.sprite = tiered != null
                        ? tiered
                        : (dist == "생산"
                            ? data.citadelBuildingProdSprite
                            : (dist == "군사" ? data.citadelBuildingMilitarySprite : data.citadelBuildingOuterSprite));
                    sr.color = Color.white;
                }

                if (string.Equals(b.Id, selectedBuildingId, System.StringComparison.OrdinalIgnoreCase) && selectionHighlightRenderer != null)
                {
                    selectionHighlightRenderer.enabled = true;
                    Vector3 targetPos = isBonfire && bonfireRenderer != null
                        ? bonfireRenderer.transform.position
                        : sr.transform.position;
                    selectionHighlightRenderer.transform.position = new Vector3(targetPos.x, targetPos.y + 0.05f, 0f);
                }
            }

            if (globalLight != null)
            {
                globalLight.intensity = bonfireWarmth ? 0.72f : 0.48f;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            _bonfireTimer += dt;
            if (_bonfireTimer >= 0.22f && bonfireFrames != null && bonfireFrames.Length > 0 && bonfireRenderer != null)
            {
                _bonfireTimer = 0f;
                _bonfireFrameIndex = (_bonfireFrameIndex + 1) % bonfireFrames.Length;
                bonfireRenderer.sprite = bonfireFrames[_bonfireFrameIndex];
            }

            if (bonfireLight != null)
            {
                float baseInt = _bonfireWarmth ? 1.65f : 0.90f;
                bonfireLight.intensity = baseInt + Mathf.Sin(t * 8.2f) * 0.16f + Mathf.Sin(t * 17.5f) * 0.06f;
            }

            // Gentle plaza patrol stroll for 3 heroes
            for (int i = 0; i < heroRenderers.Length; i++)
            {
                var sr = heroRenderers[i];
                if (sr == null) continue;
                float phase = t * (0.45f + i * 0.08f) + i * 2.1f;
                float wanderX = Mathf.Sin(phase) * 0.28f;
                sr.flipX = Mathf.Cos(phase) < 0f;
                sr.transform.localPosition = _heroAnchors[i] + new Vector3(wanderX, 0f, 0f);
            }

            _heroIdleTimer += dt;
            if (_heroIdleTimer >= 0.36f)
            {
                _heroIdleTimer = 0f;
                _heroIdleFrame++;
                for (int i = 0; i < heroRenderers.Length; i++)
                {
                    var sr = heroRenderers[i];
                    var vis = _heroVisuals[i];
                    if (sr != null && vis != null && vis.idleFrames.Length > 0)
                    {
                        sr.sprite = vis.idleFrames[_heroIdleFrame % vis.idleFrames.Length];
                    }
                }
            }

            UpdateCampSpeechBubble(dt);
        }

        public void PlayBuildingUpgradeCelebration(string buildingId, PrototypeDataAsset? data)
        {
            Transform? target = null;
            if (_buildingTransforms.TryGetValue(buildingId, out var t))
            {
                target = t;
            }
            else if (bonfireRenderer != null)
            {
                target = bonfireRenderer.transform;
            }

            if (target != null && gameObject.activeInHierarchy)
            {
                StartCoroutine(BuildingBounceCoroutine(target));
            }
            if (target != null && data != null)
            {
                MultiLayerImpactVfx.Spawn(data, target.position + new Vector3(0f, 0.45f, 0f), new Color(1f, 0.86f, 0.30f, 1f), 0.90f, false, 1f);
            }
        }

        public void ShowCampBubbleImmediate(int heroIndex = 0, string? overrideText = null)
        {
            if (heroRenderers.Length == 0) return;
            int idx = Mathf.Clamp(heroIndex, 0, heroRenderers.Length - 1);
            if (heroRenderers[idx] == null) return;
            EnsureCampBubble();
            if (_campBubbleRoot == null || _campBubbleText == null) return;

            _campBubbleHeroIndex = idx;
            _campBubbleTimer = 2.8f;
            _campBubbleText.text = !string.IsNullOrEmpty(overrideText)
                ? overrideText
                : CampLines[UnityEngine.Random.Range(0, CampLines.Length)];
            _campBubbleRoot.gameObject.SetActive(true);
            PositionCampBubble();
        }

        private IEnumerator BuildingBounceCoroutine(Transform target)
        {
            Vector3 baseScale = _buildingBaseScales.TryGetValue(target, out var s) ? s : Vector3.one;
            float dur = 0.38f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float sx, sy;
                if (u < 0.35f)
                {
                    float p = u / 0.35f;
                    sy = Mathf.Lerp(1f, 1.28f, p);
                    sx = Mathf.Lerp(1f, 0.84f, p);
                }
                else if (u < 0.72f)
                {
                    float p = (u - 0.35f) / 0.37f;
                    sy = Mathf.Lerp(1.28f, 0.92f, p);
                    sx = Mathf.Lerp(0.84f, 1.08f, p);
                }
                else
                {
                    float p = (u - 0.72f) / 0.28f;
                    sy = Mathf.Lerp(0.92f, 1f, p);
                    sx = Mathf.Lerp(1.08f, 1f, p);
                }
                target.localScale = new Vector3(baseScale.x * sx, baseScale.y * sy, baseScale.z);
                yield return null;
            }
            target.localScale = baseScale;
        }

        private void UpdateCampSpeechBubble(float dt)
        {
            if (_campBubbleTimer > 0f)
            {
                _campBubbleTimer -= dt;
                PositionCampBubble();
                if (_campBubbleTimer <= 0f && _campBubbleRoot != null)
                {
                    _campBubbleRoot.gameObject.SetActive(false);
                }
            }
            else
            {
                _campNextSpeakCooldown -= dt;
                if (_campNextSpeakCooldown <= 0f)
                {
                    _campNextSpeakCooldown = UnityEngine.Random.Range(4.5f, 6.5f);
                    if (heroRenderers.Length > 0)
                    {
                        ShowCampBubbleImmediate(UnityEngine.Random.Range(0, heroRenderers.Length));
                    }
                }
            }
        }

        private void PositionCampBubble()
        {
            if (_campBubbleRoot == null || _campBubbleHeroIndex < 0 || _campBubbleHeroIndex >= heroRenderers.Length) return;
            var hero = heroRenderers[_campBubbleHeroIndex];
            if (hero == null) return;
            _campBubbleRoot.position = hero.transform.position + new Vector3(0f, 1.28f, 0f);
        }

        private void EnsureCampBubble()
        {
            if (_campBubbleRoot != null) return;
            var rootGo = new GameObject("CampSpeechBubble");
            rootGo.transform.SetParent(transform, false);
            _campBubbleRoot = rootGo.transform;

            if (_cachedData != null && _cachedData.whitePixelSprite != null)
            {
                var bgGo = new GameObject("BubbleBg");
                bgGo.transform.SetParent(_campBubbleRoot, false);
                bgGo.transform.localScale = new Vector3(17.5f, 3.6f, 1f);
                _campBubbleBg = bgGo.AddComponent<SpriteRenderer>();
                _campBubbleBg.sprite = _cachedData.whitePixelSprite;
                _campBubbleBg.color = new Color(0.06f, 0.05f, 0.11f, 0.88f);
                _campBubbleBg.sortingLayerName = "WorldUI";
                _campBubbleBg.sortingOrder = 29;
            }

            var txtGo = new GameObject("BubbleText");
            txtGo.transform.SetParent(_campBubbleRoot, false);
            _campBubbleText = txtGo.AddComponent<TextMeshPro>();
            _campBubbleText.fontSize = 1.65f;
            _campBubbleText.alignment = TextAlignmentOptions.Center;
            _campBubbleText.color = new Color(1f, 0.94f, 0.78f, 1f);
            _campBubbleText.enableAutoSizing = false;
            var rt = _campBubbleText.GetComponent<RectTransform>();
            if (rt != null) rt.sizeDelta = new Vector2(2.6f, 0.6f);
            var mr = _campBubbleText.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = "WorldUI";
                mr.sortingOrder = 30;
            }
            rootGo.SetActive(false);
        }

        private void CacheHeroAnchors()
        {
            for (int i = 0; i < heroRenderers.Length; i++)
            {
                if (heroRenderers[i] != null)
                {
                    _heroAnchors[i] = heroRenderers[i].transform.localPosition;
                }
            }
        }
    }
}
