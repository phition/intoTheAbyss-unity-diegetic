#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Progression;
using LimboTales.Core.Squad;
using LimboTales.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Darkest Hamlet panoramic Citadel exterior with live bonfire VideoPlayer loop,
    /// horizontal parallax drag, 12 diegetic brass architectural hotspot pins,
    /// camera zoom-in transitions, and post-action exterior world mutations.
    /// </summary>
    public sealed class CitadelHamletViewport : MonoBehaviour, IPointerDownHandler, IDragHandler, IEndDragHandler
    {
        [Serializable]
        public sealed class HotspotPinSlot
        {
            public string key = string.Empty;
            public RectTransform? root;
            public Button? button;
            public Image? frameImage;
            public Image? iconImage;
            public TextMeshProUGUI? titleLabel;
            public TextMeshProUGUI? subLabel;
            public Image? alertDot;
            public TextMeshProUGUI? alertText;
            [HideInInspector] public Vector2 baseAnchoredPos;
            [HideInInspector] public float bobPhase;
        }

        private const float MaxParallaxOffsetX = 28f;
        private const float ZoomTargetScale = 1.36f;

        [Header("Panorama Stage")]
        [SerializeField] private RectTransform? panoramaContainer;
        [SerializeField] private Image? exteriorStillImage;
        [SerializeField] private RawImage? exteriorVideoRawImage;
        [SerializeField] private VideoPlayer? exteriorVideoPlayer;
        [SerializeField] private Image? ambientTintOverlay;
        [SerializeField] private Image? zoomDimOverlay;

        [Header("Diegetic Architectural Hotspot Pins")]
        [SerializeField] private HotspotPinSlot[] hotspotPins = Array.Empty<HotspotPinSlot>();

        [Header("Living Terrace Pixel Party")]
        [SerializeField] private Image[] terraceHeroImages = new Image[3];
        [SerializeField] private GameObject? terraceBubbleRoot;
        [SerializeField] private TextMeshProUGUI? terraceBubbleText;

        private CitadelArtCatalog? _catalog;
        private Action<string>? _onPinClicked;
        private RenderTexture? _videoRt;
        private Coroutine? _zoomCoroutine;
        private Coroutine? _pulseCoroutine;

        private bool _isDragging;
        private float _dragOffsetX;
        private bool _isZoomed;
        private bool _bonfireWarmth = true;
        private float _bonfireWarmthRatio = 1f;
        private string _activePulseKey = string.Empty;
        private Vector2 _lastPointerPos;

        private bool _livingDioramaMode;
        private bool _firstLivingRefresh = true;
        private CitadelDioramaFxOverlay? _fxOverlay;
        private string? _hoveredBuildingKey;
        private readonly Dictionary<string, CitadelDioramaFxOverlay.BuildingFxState> _fxStates =
            new Dictionary<string, CitadelDioramaFxOverlay.BuildingFxState>(StringComparer.OrdinalIgnoreCase);

        public CitadelDioramaFxOverlay? FxOverlay => _fxOverlay;

        private sealed class LivingBuildingVisual
        {
            public string Key = string.Empty;
            public Vector2 AnchorMin;
            public Vector2 AnchorMax;
            public Image? BuiltLayer;
            public Image? GrandLayer;
            public Image? GlowLayer;
            public Image? NameplateBg;
            public Image? NameplateAccent;
            public float TargetBuiltAlpha;
            public float TargetGrandAlpha;
            public float CurrentBuiltAlpha;
            public float CurrentGrandAlpha;
            public Color TargetTint = Color.white;
            public int LastTier = -1; // 0=ruins, 1=built, 2=grand
        }

        private readonly Dictionary<string, LivingBuildingVisual> _livingVisuals =
            new Dictionary<string, LivingBuildingVisual>(StringComparer.OrdinalIgnoreCase);

        private string? _wheelFocusKey;
        private float _wheelTargetPanX;
        private Color _wheelThemeTint = Color.clear;
        private bool _hasWheelThemeTint;

        private readonly UnitVisualEntry?[] _terraceVisuals = new UnitVisualEntry?[3];
        private float _terraceAnimTimer;
        private int _terraceAnimFrame;
        private float _bubbleShowTimer;
        private float _bubbleCooldown = 2.5f;
        private bool _partyHasWounded;

        private static readonly string[] AmbientTerraceLines =
        {
            "성화가 따뜻하군...",
            "검날을 갈아두지.",
            "다음 심연 강하 준비 완료!",
            "에테르 기운이 맑아졌어.",
            "방주의 수호는 우리 몫이다."
        };

        public bool IsZoomed => _isZoomed;

        public void AssignUiReferences(
            RectTransform container,
            Image stillImg,
            RawImage videoRaw,
            VideoPlayer? videoPlayer,
            Image ambientTint,
            Image zoomDim,
            HotspotPinSlot[] pins)
        {
            panoramaContainer = container;
            exteriorStillImage = stillImg;
            exteriorVideoRawImage = videoRaw;
            exteriorVideoPlayer = videoPlayer;
            ambientTintOverlay = ambientTint;
            zoomDimOverlay = zoomDim;
            hotspotPins = pins ?? Array.Empty<HotspotPinSlot>();

            for (int i = 0; i < hotspotPins.Length; i++)
            {
                if (hotspotPins[i].root != null)
                {
                    hotspotPins[i].baseAnchoredPos = hotspotPins[i].root!.anchoredPosition;
                    hotspotPins[i].bobPhase = i * 0.55f;
                }
            }
        }

        public void AssignTerracePartyReferences(
            Image[] heroImgs,
            GameObject? bubbleRoot,
            TextMeshProUGUI? bubbleTxt)
        {
            terraceHeroImages = heroImgs ?? Array.Empty<Image>();
            terraceBubbleRoot = bubbleRoot;
            terraceBubbleText = bubbleTxt;
            if (terraceBubbleRoot != null) terraceBubbleRoot.SetActive(false);
        }

        public void RefreshTerraceParty(
            PrototypeDataAsset? data,
            IReadOnlyList<string>? activeClassIds,
            bool hasWounded,
            string? customSpeech = null)
        {
            _partyHasWounded = hasWounded;
            if (data == null) return;

            string[] fallback = { "paladin", "assassin", "elementalist" };
            for (int i = 0; i < terraceHeroImages.Length && i < 3; i++)
            {
                string cid = (activeClassIds != null && i < activeClassIds.Count && !string.IsNullOrEmpty(activeClassIds[i]))
                    ? activeClassIds[i]
                    : fallback[i];
                _terraceVisuals[i] = data.FindUnitVisual(cid);
                var img = terraceHeroImages[i];
                if (img != null && _terraceVisuals[i] != null && _terraceVisuals[i]!.idleFrames.Length > 0)
                {
                    img.sprite = _terraceVisuals[i]!.idleFrames[0];
                    img.enabled = true;
                    img.color = Color.white;
                }
            }

            if (!string.IsNullOrEmpty(customSpeech))
            {
                ShowTerraceSpeech(customSpeech!);
            }
            else if (hasWounded)
            {
                ShowTerraceSpeech("부상 대원을 병동으로!");
            }
            else
            {
                ShowTerraceSpeech(AmbientTerraceLines[0]);
            }
        }

        public void ShowTerraceSpeech(string speech, float duration = 3.6f)
        {
            if (terraceBubbleRoot == null || terraceBubbleText == null) return;
            terraceBubbleText.text = speech;
            terraceBubbleRoot.SetActive(true);
            _bubbleShowTimer = duration;
        }

        public void SetWheelFocusPreview(string? facilityKey, Color themeTint)
        {
            _wheelFocusKey = facilityKey;
            _hasWheelThemeTint = !string.IsNullOrEmpty(facilityKey);
            _wheelThemeTint = themeTint;

            if (_hasWheelThemeTint)
            {
                float normX = 0.5f;
                for (int i = 0; i < hotspotPins.Length; i++)
                {
                    if (string.Equals(hotspotPins[i].key, facilityKey, StringComparison.OrdinalIgnoreCase) && hotspotPins[i].root != null)
                    {
                        normX = (hotspotPins[i].root!.anchorMin.x + hotspotPins[i].root!.anchorMax.x) * 0.5f;
                        break;
                    }
                }
                _wheelTargetPanX = Mathf.Clamp((0.5f - normX) * 58f, -MaxParallaxOffsetX, MaxParallaxOffsetX);
            }
            else
            {
                _wheelTargetPanX = 0f;
            }
        }

        public void Bind(CitadelArtCatalog? catalog, Action<string> onPinClicked)
        {
            _catalog = catalog;
            _onPinClicked = onPinClicked;
            _livingDioramaMode = _catalog != null && _catalog.HasLivingDiorama;
            _firstLivingRefresh = true;
            _livingVisuals.Clear();

            if (_livingDioramaMode)
            {
                if (exteriorStillImage != null)
                {
                    exteriorStillImage.sprite = _catalog!.exteriorDioramaRuinsSprite;
                    exteriorStillImage.color = Color.white;
                    exteriorStillImage.preserveAspect = false;
                    // Align exterior base strictly to 0..1 panorama bounds so all cutouts lock pixel-perfectly.
                    var rt = exteriorStillImage.rectTransform;
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.anchoredPosition = Vector2.zero;
                    rt.sizeDelta = Vector2.zero;
                }
                if (exteriorVideoRawImage != null)
                {
                    exteriorVideoRawImage.gameObject.SetActive(false);
                }
                if (panoramaContainer != null)
                {
                    _fxOverlay = CitadelDioramaFxOverlay.MountUnder(panoramaContainer, panoramaContainer.childCount - 1);
                }
                PositionTerracePartyOnCourtyard();
            }
            else
            {
                if (exteriorStillImage != null && _catalog != null && _catalog.exteriorStillSprite != null)
                {
                    exteriorStillImage.sprite = _catalog.exteriorStillSprite;
                    exteriorStillImage.color = Color.white;
                }
                SetupVideoLoop();
            }

            for (int i = 0; i < hotspotPins.Length; i++)
            {
                var slot = hotspotPins[i];
                if (_livingDioramaMode && _catalog != null && _catalog.TryGetDioramaRegion(slot.key, out var region))
                {
                    SetupLivingBuildingSlot(slot, region);
                }
                else
                {
                    if (slot.root != null && slot.baseAnchoredPos == Vector2.zero)
                    {
                        slot.baseAnchoredPos = slot.root.anchoredPosition;
                        slot.bobPhase = i * 0.55f;
                    }

                    if (_catalog != null && slot.iconImage != null)
                    {
                        var icon = ResolvePinIcon(_catalog, slot.key);
                        if (icon != null)
                        {
                            slot.iconImage.sprite = icon;
                            slot.iconImage.color = Color.white;
                        }
                    }
                }

                if (slot.button != null)
                {
                    string capturedKey = slot.key;
                    slot.button.onClick.RemoveAllListeners();
                    slot.button.onClick.AddListener(() => OnHotspotTapped(capturedKey));
                }
            }
        }

        public void RefreshWorldState(
            EconomySimulator econ,
            SquadManager squad,
            QuestManager? quests,
            CodexManager? codex,
            InfirmaryService? infirmary,
            bool bonfireWarmth)
        {
            _bonfireWarmth = bonfireWarmth;
            _bonfireWarmthRatio = bonfireWarmth
                ? 1f
                : Mathf.Clamp01(econ.BonfireWarmthStacks / (float)EconomySimulator.BonfireMaxStacks * 0.65f);
            UpdateBonfireVisuals(bonfireWarmth);

            int readyQuests = 0;
            if (quests != null)
            {
                for (int i = 0; i < quests.Quests.Count; i++)
                {
                    if (quests.Quests[i].Status == QuestStatus.Completed) readyQuests++;
                }
            }

            int woundedCount = 0;
            for (int i = 0; i < squad.Roster.Count; i++)
            {
                var h = squad.Roster[i];
                var stats = squad.ComputeHeroStats(h, null);
                int curHp = h.CurrentHp < 0 ? stats.Hp : h.CurrentHp;
                if (h.HasTrauma || curHp < stats.Hp) woundedCount++;
            }

            int codexDone = codex != null ? codex.CompletedIds.Count : 0;
            int codexTotal = 81;

            int prodSumLv = 0;
            string[] prodIds = { "lumberCamp", "quarry", "butchery", "cabin", "storage" };
            for (int i = 0; i < prodIds.Length; i++)
            {
                prodSumLv += econ.FindBuilding(prodIds[i])?.Level ?? 0;
            }

            for (int i = 0; i < hotspotPins.Length; i++)
            {
                var slot = hotspotPins[i];
                if (slot.root == null) continue;

                Color frameCol = new Color(0.78f, 0.67f, 0.43f, 0.96f); // Aged Brass Gold
                string subText = string.Empty;
                bool showAlert = false;
                string alertLabel = string.Empty;
                Color alertCol = new Color(0.95f, 0.78f, 0.25f, 1f);

                switch (slot.key.ToLowerInvariant())
                {
                    case "bonfire":
                        int bfLv = econ.FindBuilding("bonfire")?.Level ?? 1;
                        subText = bonfireWarmth ? $"점화중 Lv.{bfLv}" : $"소등 Lv.{bfLv}";
                        frameCol = bonfireWarmth
                            ? new Color(1.00f, 0.66f, 0.24f, 1f)
                            : new Color(0.45f, 0.56f, 0.74f, 0.92f);
                        if (!bonfireWarmth && econ.Resources.Wood >= 10)
                        {
                            showAlert = true;
                            alertLabel = "점화";
                            alertCol = new Color(1f, 0.58f, 0.18f, 1f);
                        }
                        break;

                    case "quests":
                        subText = $"대기 {readyQuests}";
                        if (readyQuests > 0)
                        {
                            frameCol = new Color(1f, 0.85f, 0.34f, 1f);
                            showAlert = true;
                            alertLabel = readyQuests.ToString();
                            alertCol = new Color(1f, 0.84f, 0.25f, 1f);
                        }
                        break;

                    case "codex":
                        subText = $"{codexDone}/{codexTotal}";
                        break;

                    case "sanctuary":
                        var sanc = econ.FindBuilding("sanctuary");
                        subText = (sanc != null && sanc.Unlocked) ? $"Lv.{sanc.Level}" : "미개방";
                        if (sanc == null || !sanc.Unlocked) frameCol = new Color(0.55f, 0.58f, 0.66f, 0.85f);
                        break;

                    case "barracks":
                        subText = $"{squad.Roster.Count}명 · {squad.GetActiveParty().Count}출전";
                        break;

                    case "infirmary":
                        var inf = econ.FindBuilding("infirmary");
                        int infLv = inf?.Level ?? 0;
                        subText = woundedCount > 0 ? $"부상 {woundedCount}" : $"Lv.{infLv}";
                        if (woundedCount > 0)
                        {
                            frameCol = new Color(0.92f, 0.36f, 0.42f, 1f);
                            showAlert = true;
                            alertLabel = woundedCount.ToString();
                            alertCol = new Color(0.92f, 0.24f, 0.30f, 1f);
                        }
                        else if (inf != null && inf.Unlocked)
                        {
                            frameCol = new Color(0.35f, 0.88f, 0.62f, 0.96f);
                        }
                        break;

                    case "blacksmith":
                        var bld = econ.FindBuilding("blacksmith");
                        subText = (bld != null && (bld.Unlocked || bld.Level > 0)) ? $"Lv.{bld.Level}" : "폐허";
                        if (bld == null || (!bld.Unlocked && bld.Level <= 0)) frameCol = new Color(0.54f, 0.56f, 0.62f, 0.86f);
                        break;

                    case "alchemy":
                        var alc = econ.FindBuilding("alchemy");
                        subText = (alc != null && (alc.Unlocked || alc.Level > 0)) ? $"Lv.{alc.Level}" : "폐허";
                        if (alc == null || (!alc.Unlocked && alc.Level <= 0)) frameCol = new Color(0.54f, 0.56f, 0.62f, 0.86f);
                        else frameCol = new Color(0.28f, 0.86f, 0.95f, 0.96f);
                        break;

                    case "tavern":
                        var tav = econ.FindBuilding("tavern");
                        subText = $"Lv.{Math.Max(1, tav?.Level ?? 1)} · 영입";
                        break;

                    case "market":
                        var mkt = econ.FindBuilding("market");
                        subText = $"Lv.{Math.Max(1, mkt?.Level ?? 1)} · 거래";
                        frameCol = new Color(0.76f, 0.58f, 0.96f, 0.96f);
                        break;

                    case "cemetery":
                        subText = "추모 · 공양";
                        frameCol = new Color(0.46f, 0.78f, 0.92f, 0.94f);
                        break;

                    case "production":
                        subText = $"합산 Lv.{prodSumLv}";
                        frameCol = new Color(0.45f, 0.86f, 0.58f, 0.96f);
                        break;

                    default:
                        var gen = econ.FindBuilding(slot.key);
                        subText = gen != null ? $"Lv.{gen.Level}" : "";
                        break;
                }

                if (slot.frameImage != null && !_livingDioramaMode) slot.frameImage.color = frameCol;

                // Module 8 diegetic overlays: Lv.4+ upkeep tag, 3 infra synergies, arrears downgrade, paused state
                bool isPaused = false;
                bool isArrears = false;
                var bState = slot.key.ToLowerInvariant() == "production"
                    ? econ.FindBuilding("lumberCamp")
                    : econ.FindBuilding(slot.key);
                if (bState != null && slot.key.ToLowerInvariant() != "bonfire")
                {
                    if (bState.IsPaused)
                    {
                        isPaused = true;
                        subText = "휴업";
                        frameCol = new Color(0.45f, 0.48f, 0.56f, 0.88f);
                    }
                    else if (bState.MaxLevel > bState.Level)
                    {
                        isArrears = true;
                        subText = $"Lv.{bState.Level}↓";
                        frameCol = new Color(0.92f, 0.34f, 0.40f, 1f);
                        showAlert = true;
                        alertLabel = "연체";
                        alertCol = new Color(0.88f, 0.20f, 0.28f, 1f);
                    }
                    else if (bState.Level >= 4)
                    {
                        var up = econ.GetBuildingUpkeep(bState.Id, bState.Level);
                        if (!up.IsFree)
                        {
                            subText = $"{subText} -{up.PrimaryAmount}";
                        }
                    }

                    bool isSynergyHub =
                        (bState.Id == "butchery" && bState.Level >= 5) ||
                        (bState.Id == "market" && bState.Level >= 5) ||
                        (bState.Id == "alchemy" && bState.Level >= 6);
                    if (isSynergyHub && !bState.IsPaused && bState.MaxLevel <= bState.Level)
                    {
                        frameCol = new Color(0.22f, 0.88f, 0.98f, 1f);
                    }
                    if (slot.frameImage != null && !_livingDioramaMode) slot.frameImage.color = frameCol;
                }

                if (_livingDioramaMode && _livingVisuals.TryGetValue(slot.key, out var lv))
                {
                    ApplyLivingBuildingState(lv, slot.key, econ, squad, quests, codex, bonfireWarmth, prodSumLv, isPaused, isArrears, frameCol);
                }

                if (slot.subLabel != null)
                {
                    slot.subLabel.text = subText;
                    if (_livingDioramaMode) slot.subLabel.color = Color.Lerp(frameCol, Color.white, 0.35f);
                }
                if (slot.alertDot != null)
                {
                    slot.alertDot.gameObject.SetActive(showAlert);
                    slot.alertDot.color = alertCol;
                }
                if (slot.alertText != null)
                {
                    slot.alertText.text = alertLabel;
                }
            }

            if (_livingDioramaMode)
            {
                _fxStates.Clear();
                foreach (var kv in _livingVisuals)
                {
                    var lv = kv.Value;
                    bool paused = false;
                    bool arrears = false;
                    var bs = kv.Key.ToLowerInvariant() == "production"
                        ? econ.FindBuilding("lumberCamp")
                        : econ.FindBuilding(kv.Key);
                    if (bs != null && kv.Key.ToLowerInvariant() != "bonfire")
                    {
                        paused = bs.IsPaused;
                        arrears = bs.MaxLevel > bs.Level;
                    }
                    _fxStates[kv.Key] = new CitadelDioramaFxOverlay.BuildingFxState
                    {
                        Key = kv.Key,
                        AnchorMin = lv.AnchorMin,
                        AnchorMax = lv.AnchorMax,
                        Tier = Math.Max(0, lv.LastTier),
                        IsPaused = paused,
                        IsArrears = arrears,
                        BonfireStacks = econ.BonfireWarmthStacks,
                        BonfireWarmth = bonfireWarmth
                    };
                }
                if (_fxOverlay != null)
                {
                    _fxOverlay.SyncBuildingStates(_fxStates);
                    if (_firstLivingRefresh) _fxOverlay.PrewarmForCapture(1.6f);
                }
                _firstLivingRefresh = false;
            }
        }

        public void OpenImmediate(string key)
        {
            if (panoramaContainer != null)
            {
                panoramaContainer.localScale = new Vector3(ZoomTargetScale, ZoomTargetScale, 1f);
                panoramaContainer.anchoredPosition = ComputeTargetPanForKey(key);
            }
            if (zoomDimOverlay != null)
            {
                var c = zoomDimOverlay.color;
                zoomDimOverlay.color = new Color(c.r, c.g, c.b, 0.58f);
            }
            _isZoomed = true;
        }

        public void ZoomIntoHotspot(string key, Action onReached)
        {
            if (_zoomCoroutine != null) StopCoroutine(_zoomCoroutine);
            _zoomCoroutine = StartCoroutine(ZoomRoutine(key, zoomIn: true, onComplete: onReached));
        }

        public void ZoomOutFromFacility(string? mutatedKey = null)
        {
            if (_zoomCoroutine != null) StopCoroutine(_zoomCoroutine);
            _zoomCoroutine = StartCoroutine(ZoomRoutine(mutatedKey ?? string.Empty, zoomIn: false, onComplete: () =>
            {
                if (!string.IsNullOrEmpty(mutatedKey))
                {
                    PulseHotspot(mutatedKey!);
                }
            }));
        }

        public void PulseHotspot(string key)
        {
            if (_pulseCoroutine != null) StopCoroutine(_pulseCoroutine);
            _activePulseKey = key;
            _pulseCoroutine = StartCoroutine(PulsePinRoutine(key));
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_isZoomed) return;
            _isDragging = true;
            _lastPointerPos = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_isZoomed || !_isDragging) return;
            float dx = eventData.position.x - _lastPointerPos.x;
            _lastPointerPos = eventData.position;
            _dragOffsetX = Mathf.Clamp(_dragOffsetX + dx * 0.45f, -MaxParallaxOffsetX, MaxParallaxOffsetX);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _isDragging = false;
        }

        private void Update()
        {
            if (panoramaContainer != null && !_isZoomed && _zoomCoroutine == null)
            {
                float maxPan = _livingDioramaMode ? 0f : MaxParallaxOffsetX;
                float restTarget = _hasWheelThemeTint ? Mathf.Clamp(_wheelTargetPanX, -maxPan, maxPan) : 0f;
                if (!_isDragging)
                {
                    _dragOffsetX = Mathf.Lerp(_dragOffsetX, restTarget, Time.unscaledDeltaTime * 5.2f);
                }
                else if (_livingDioramaMode)
                {
                    _dragOffsetX = 0f;
                }
                var curPos = panoramaContainer.anchoredPosition;
                panoramaContainer.anchoredPosition = new Vector2(_dragOffsetX, curPos.y);
            }

            if (ambientTintOverlay != null)
            {
                Color cold = _livingDioramaMode
                    ? new Color(0.10f, 0.16f, 0.30f, 0.24f)
                    : new Color(0.18f, 0.24f, 0.38f, 0.38f);
                Color warm = _livingDioramaMode
                    ? new Color(1.00f, 0.68f, 0.30f, 0.04f)
                    : new Color(1.00f, 0.64f, 0.26f, 0.08f);
                Color baseTint = Color.Lerp(cold, warm, _bonfireWarmthRatio);
                Color targetTint = _hasWheelThemeTint
                    ? new Color(_wheelThemeTint.r, _wheelThemeTint.g, _wheelThemeTint.b, 0.18f)
                    : baseTint;
                ambientTintOverlay.color = Color.Lerp(ambientTintOverlay.color, targetTint, Time.unscaledDeltaTime * 6f);
            }

            if (_livingDioramaMode)
            {
                float dt = Time.unscaledDeltaTime * 5.5f;
                foreach (var kv in _livingVisuals)
                {
                    var lv = kv.Value;
                    lv.CurrentBuiltAlpha = Mathf.MoveTowards(lv.CurrentBuiltAlpha, lv.TargetBuiltAlpha, dt);
                    lv.CurrentGrandAlpha = Mathf.MoveTowards(lv.CurrentGrandAlpha, lv.TargetGrandAlpha, dt);

                    if (lv.BuiltLayer != null)
                    {
                        var c = lv.TargetTint;
                        c.a = lv.CurrentBuiltAlpha;
                        lv.BuiltLayer.color = c;
                        lv.BuiltLayer.enabled = lv.CurrentBuiltAlpha > 0.01f;
                    }
                    if (lv.GrandLayer != null)
                    {
                        var c = lv.TargetTint;
                        c.a = lv.CurrentGrandAlpha;
                        lv.GrandLayer.color = c;
                        lv.GrandLayer.enabled = lv.CurrentGrandAlpha > 0.01f;
                    }
                    if (lv.GlowLayer != null && !string.Equals(lv.Key, _activePulseKey, StringComparison.OrdinalIgnoreCase))
                    {
                        bool wheelFocused = _hasWheelThemeTint && string.Equals(lv.Key, _wheelFocusKey, StringComparison.OrdinalIgnoreCase);
                        bool hovered = string.Equals(lv.Key, _hoveredBuildingKey, StringComparison.OrdinalIgnoreCase);
                        if (lv.GlowLayer.sprite != null)
                        {
                            float targetGlow = wheelFocused
                                ? 0.24f + 0.08f * Mathf.Sin(Time.unscaledTime * 5f)
                                : (hovered ? 0.16f : 0f);
                            var gc = wheelFocused ? _wheelThemeTint : new Color(1f, 0.88f, 0.44f, 1f);
                            gc.a = Mathf.MoveTowards(lv.GlowLayer.color.a, targetGlow, dt * 0.6f);
                            lv.GlowLayer.color = gc;
                            lv.GlowLayer.enabled = lv.GlowLayer.color.a > 0.01f;
                        }
                        else
                        {
                            lv.GlowLayer.enabled = false;
                        }
                    }
                }
            }

            float now = Time.unscaledTime;
            _terraceAnimTimer += Time.unscaledDeltaTime;
            if (_terraceAnimTimer >= 0.42f)
            {
                _terraceAnimTimer = 0f;
                _terraceAnimFrame++;
                for (int i = 0; i < terraceHeroImages.Length && i < 3; i++)
                {
                    var img = terraceHeroImages[i];
                    var vis = _terraceVisuals[i];
                    if (img == null || vis == null || vis.idleFrames.Length == 0) continue;
                    img.sprite = vis.idleFrames[_terraceAnimFrame % vis.idleFrames.Length];
                }
            }

            for (int i = 0; i < terraceHeroImages.Length && i < 3; i++)
            {
                var img = terraceHeroImages[i];
                if (img == null) continue;
                float bob = 1f + 0.025f * Mathf.Sin(now * 2.4f + i * 1.1f);
                img.rectTransform.localScale = new Vector3(bob, bob, 1f);
            }

            if (terraceBubbleRoot != null)
            {
                if (_bubbleShowTimer > 0f)
                {
                    _bubbleShowTimer -= Time.unscaledDeltaTime;
                    if (_bubbleShowTimer <= 0f) terraceBubbleRoot.SetActive(false);
                }
                else
                {
                    _bubbleCooldown -= Time.unscaledDeltaTime;
                    if (_bubbleCooldown <= 0f)
                    {
                        _bubbleCooldown = 5.5f;
                        string line = _partyHasWounded
                            ? "부상 대원 치료가 시급하오."
                            : AmbientTerraceLines[Mathf.Abs(Mathf.FloorToInt(now)) % AmbientTerraceLines.Length];
                        ShowTerraceSpeech(line, 3.0f);
                    }
                }
            }

            for (int i = 0; i < hotspotPins.Length; i++)
            {
                var slot = hotspotPins[i];
                if (slot.root == null) continue;
                if (!_livingDioramaMode && !_isZoomed && !string.Equals(slot.key, _activePulseKey, StringComparison.OrdinalIgnoreCase))
                {
                    float dy = Mathf.Sin(now * 1.85f + slot.bobPhase) * 2.4f;
                    slot.root.anchoredPosition = new Vector2(slot.baseAnchoredPos.x, slot.baseAnchoredPos.y + dy);
                }

                if (slot.alertDot != null && slot.alertDot.gameObject.activeSelf)
                {
                    float pulse = 1.0f + 0.14f * Mathf.Sin(now * 5.2f + slot.bobPhase);
                    slot.alertDot.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
                }
            }

            if (!_livingDioramaMode && exteriorVideoPlayer != null && exteriorVideoRawImage != null)
            {
                bool showVideo = _bonfireWarmth && exteriorVideoPlayer.isPrepared && exteriorVideoPlayer.frame > 0;
                float targetAlpha = showVideo ? 0.96f : 0f;
                var vc = exteriorVideoRawImage.color;
                if (Mathf.Abs(vc.a - targetAlpha) > 0.01f)
                {
                    exteriorVideoRawImage.color = new Color(1f, 1f, 1f, Mathf.MoveTowards(vc.a, targetAlpha, Time.unscaledDeltaTime * 2.2f));
                }
            }
        }

        private void OnDestroy()
        {
            if (exteriorVideoPlayer != null) exteriorVideoPlayer.targetTexture = null;
            if (_videoRt != null)
            {
                _videoRt.Release();
                Destroy(_videoRt);
                _videoRt = null;
            }
        }

        private void OnHotspotTapped(string key)
        {
            if (_zoomCoroutine != null) return;
            _onPinClicked?.Invoke(key);
        }

        private void SetupVideoLoop()
        {
            if (exteriorVideoPlayer == null || exteriorVideoRawImage == null || _catalog == null || _catalog.exteriorBonfireClip == null)
            {
                if (exteriorVideoRawImage != null) exteriorVideoRawImage.gameObject.SetActive(false);
                return;
            }

            if (_videoRt == null)
            {
                _videoRt = new RenderTexture(540, 960, 0, RenderTextureFormat.ARGB32);
                _videoRt.name = "CitadelBonfireLoopRT";
                _videoRt.Create();
            }

            exteriorVideoRawImage.gameObject.SetActive(true);
            exteriorVideoRawImage.texture = _videoRt;
            exteriorVideoRawImage.color = new Color(1f, 1f, 1f, 0f);

            exteriorVideoPlayer.playOnAwake = false;
            exteriorVideoPlayer.isLooping = true;
            exteriorVideoPlayer.renderMode = VideoRenderMode.RenderTexture;
            exteriorVideoPlayer.targetTexture = _videoRt;
            exteriorVideoPlayer.clip = _catalog.exteriorBonfireClip;
            exteriorVideoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            exteriorVideoPlayer.Prepare();
            if (_bonfireWarmth) exteriorVideoPlayer.Play();
        }

        private void UpdateBonfireVisuals(bool warmth)
        {
            if (!_livingDioramaMode && exteriorVideoPlayer != null && _catalog != null && _catalog.exteriorBonfireClip != null)
            {
                if (warmth && !exteriorVideoPlayer.isPlaying) exteriorVideoPlayer.Play();
                else if (!warmth && exteriorVideoPlayer.isPlaying) exteriorVideoPlayer.Pause();
            }

            if (ambientTintOverlay != null)
            {
                ambientTintOverlay.color = warmth
                    ? new Color(1.00f, 0.62f, 0.24f, _livingDioramaMode ? 0.03f : 0.05f)
                    : new Color(0.06f, 0.10f, 0.24f, _livingDioramaMode ? 0.24f : 0.36f);
            }
        }

        private Vector2 ComputeTargetPanForKey(string key)
        {
            if (_livingDioramaMode && panoramaContainer != null && _livingVisuals.TryGetValue(key, out var lv))
            {
                Vector2 center = (lv.AnchorMin + lv.AnchorMax) * 0.5f - new Vector2(0.5f, 0.5f);
                Vector2 size = panoramaContainer.rect.size;
                return new Vector2(-center.x * size.x * 0.32f, -center.y * size.y * 0.28f);
            }

            for (int i = 0; i < hotspotPins.Length; i++)
            {
                if (string.Equals(hotspotPins[i].key, key, StringComparison.OrdinalIgnoreCase) && hotspotPins[i].root != null)
                {
                    Vector2 pinPos = hotspotPins[i].baseAnchoredPos;
                    return new Vector2(-pinPos.x * 0.28f, -pinPos.y * 0.22f);
                }
            }
            return Vector2.zero;
        }

        private IEnumerator ZoomRoutine(string key, bool zoomIn, Action onComplete)
        {
            _isZoomed = zoomIn;
            float duration = zoomIn ? 0.24f : 0.20f;
            float elapsed = 0f;

            Vector3 startScale = panoramaContainer != null ? panoramaContainer.localScale : Vector3.one;
            Vector3 endScale = zoomIn ? new Vector3(ZoomTargetScale, ZoomTargetScale, 1f) : Vector3.one;

            Vector2 startPos = panoramaContainer != null ? panoramaContainer.anchoredPosition : Vector2.zero;
            Vector2 endPos = zoomIn ? ComputeTargetPanForKey(key) : Vector2.zero;

            float startDim = zoomDimOverlay != null ? zoomDimOverlay.color.a : 0f;
            float endDim = zoomIn ? 0.62f : 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - u, 3f);

                if (panoramaContainer != null)
                {
                    panoramaContainer.localScale = Vector3.Lerp(startScale, endScale, ease);
                    panoramaContainer.anchoredPosition = Vector2.Lerp(startPos, endPos, ease);
                }
                if (zoomDimOverlay != null)
                {
                    var c = zoomDimOverlay.color;
                    zoomDimOverlay.color = new Color(c.r, c.g, c.b, Mathf.Lerp(startDim, endDim, ease));
                }
                yield return null;
            }

            if (panoramaContainer != null)
            {
                panoramaContainer.localScale = endScale;
                panoramaContainer.anchoredPosition = endPos;
            }
            if (zoomDimOverlay != null)
            {
                var c = zoomDimOverlay.color;
                zoomDimOverlay.color = new Color(c.r, c.g, c.b, endDim);
            }

            _zoomCoroutine = null;
            onComplete?.Invoke();
        }

        private IEnumerator PulsePinRoutine(string key)
        {
            HotspotPinSlot? target = null;
            for (int i = 0; i < hotspotPins.Length; i++)
            {
                if (string.Equals(hotspotPins[i].key, key, StringComparison.OrdinalIgnoreCase))
                {
                    target = hotspotPins[i];
                    break;
                }
            }

            if (target?.root == null)
            {
                _activePulseKey = string.Empty;
                _pulseCoroutine = null;
                yield break;
            }

            float elapsed = 0f;
            const float dur = 0.70f;

            if (_livingDioramaMode && _livingVisuals.TryGetValue(key, out var lv))
            {
                Color origAccent = lv.NameplateAccent != null ? lv.NameplateAccent.color : Color.white;
                if (lv.GlowLayer != null && lv.GlowLayer.sprite != null) lv.GlowLayer.enabled = true;
                while (elapsed < dur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(elapsed / dur);
                    float wave = Mathf.Sin(u * Mathf.PI);
                    float sc = 1f + wave * 0.04f;
                    target.root.localScale = new Vector3(sc, sc, 1f);
                    if (lv.GlowLayer != null && lv.GlowLayer.sprite != null)
                    {
                        lv.GlowLayer.color = new Color(1f, 0.88f, 0.42f, wave * 0.30f);
                    }
                    if (lv.NameplateAccent != null)
                    {
                        lv.NameplateAccent.color = Color.Lerp(origAccent, new Color(1f, 0.94f, 0.48f, 1f), wave);
                    }
                    yield return null;
                }
                target.root.localScale = Vector3.one;
                if (lv.GlowLayer != null)
                {
                    lv.GlowLayer.color = new Color(1f, 0.88f, 0.42f, 0f);
                    lv.GlowLayer.enabled = false;
                }
                if (lv.NameplateAccent != null) lv.NameplateAccent.color = origAccent;
                _activePulseKey = string.Empty;
                _pulseCoroutine = null;
                yield break;
            }

            Color origColor = target.frameImage != null ? target.frameImage.color : Color.white;

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float wave = Mathf.Sin(u * Mathf.PI);
                float sc = 1f + wave * 0.24f;
                target.root.localScale = new Vector3(sc, sc, 1f);
                if (target.frameImage != null)
                {
                    target.frameImage.color = Color.Lerp(origColor, new Color(1f, 0.90f, 0.38f, 1f), wave);
                }
                yield return null;
            }

            target.root.localScale = Vector3.one;
            if (target.frameImage != null) target.frameImage.color = origColor;
            _activePulseKey = string.Empty;
            _pulseCoroutine = null;
        }

        private void SetupLivingBuildingSlot(HotspotPinSlot slot, CitadelArtCatalog.DioramaBuildingRegion region)
        {
            if (slot.root == null) return;

            slot.root.anchorMin = region.anchorMin;
            slot.root.anchorMax = region.anchorMax;
            slot.root.anchoredPosition = Vector2.zero;
            slot.root.sizeDelta = Vector2.zero;
            slot.root.pivot = new Vector2(0.5f, 0.5f);
            slot.baseAnchoredPos = Vector2.zero;

            // Hide legacy floating card frame & icon well so the full illustration breathes.
            if (slot.frameImage != null) slot.frameImage.gameObject.SetActive(false);
            if (slot.iconImage != null)
            {
                var iconGo = slot.iconImage.transform.parent != null && slot.iconImage.transform.parent != slot.root
                    ? slot.iconImage.transform.parent.gameObject
                    : slot.iconImage.gameObject;
                iconGo.SetActive(false);
            }

            // Determine ribbon vertical band first so the polygon hitbox always covers the nameplate too.
            bool isBottomRow = string.Equals(slot.key, "production", StringComparison.OrdinalIgnoreCase)
                || string.Equals(slot.key, "bonfire", StringComparison.OrdinalIgnoreCase);
            bool isMidRaised = string.Equals(slot.key, "barracks", StringComparison.OrdinalIgnoreCase)
                || string.Equals(slot.key, "cemetery", StringComparison.OrdinalIgnoreCase);
            float ribMinY = isBottomRow ? 0.14f : (isMidRaised ? 0.05f : 0.00f);
            float ribMaxY = isBottomRow ? 0.28f : (isMidRaised ? 0.19f : 0.14f);

            // Configure silhouette polygon hitbox so empty corner sky/stairs fall through cleanly.
            if (slot.button != null)
            {
                var btnRt = slot.button.GetComponent<RectTransform>();
                if (btnRt != null && btnRt != slot.root)
                {
                    btnRt.anchorMin = Vector2.zero;
                    btnRt.anchorMax = Vector2.one;
                    btnRt.anchoredPosition = Vector2.zero;
                    btnRt.sizeDelta = Vector2.zero;
                }
                var oldImg = slot.button.GetComponent<Image>();
                if (oldImg != null)
                {
                    oldImg.color = new Color(0f, 0f, 0f, 0f);
                    oldImg.raycastTarget = false;
                }
                if (slot.button.targetGraphic is Image tg && tg != oldImg)
                {
                    tg.color = new Color(0f, 0f, 0f, 0f);
                    tg.raycastTarget = false;
                }

                var polyTr = slot.button.transform.Find("HitboxPolygon") as RectTransform;
                DioramaPolygonHitTestImage polyHit;
                DioramaBuildingHoverRelay hoverRelay;
                if (polyTr == null)
                {
                    var polyGo = new GameObject("HitboxPolygon", typeof(RectTransform), typeof(DioramaPolygonHitTestImage), typeof(DioramaBuildingHoverRelay));
                    polyGo.transform.SetParent(slot.button.transform, false);
                    polyTr = polyGo.GetComponent<RectTransform>();
                    polyHit = polyGo.GetComponent<DioramaPolygonHitTestImage>();
                    hoverRelay = polyGo.GetComponent<DioramaBuildingHoverRelay>();
                }
                else
                {
                    polyHit = polyTr.GetComponent<DioramaPolygonHitTestImage>();
                    hoverRelay = polyTr.GetComponent<DioramaBuildingHoverRelay>();
                }

                polyTr.anchorMin = Vector2.zero;
                polyTr.anchorMax = Vector2.one;
                polyTr.anchoredPosition = Vector2.zero;
                polyTr.sizeDelta = Vector2.zero;
                polyHit.color = new Color(0f, 0f, 0f, 0f);
                polyHit.raycastTarget = true;
                polyHit.normalizedPolygon = DioramaPolygonHitTestImage.GetSilhouetteForKey(slot.key);
                polyHit.nameplateHitRect = new Rect(0.08f, ribMinY, 0.84f, ribMaxY - ribMinY);
                slot.button.targetGraphic = polyHit;
                hoverRelay.Bind(slot.key, OnBuildingHoverChanged);

                // Make sure button receives clicks on top of cutout images.
                slot.button.transform.SetAsLastSibling();
            }

            var builtImg = EnsureChildImage(slot.root, "BuildingBuiltLayer", region.builtCutoutSprite, 0, Color.white);
            var grandImg = EnsureChildImage(slot.root, "BuildingGrandLayer", region.grandCutoutSprite, 1, Color.white);
            // Soft feathered radial glow sprite so pulsing never renders a flat sharp rectangle.
            var glowImg = EnsureChildImage(slot.root, "BuildingGlowLayer", GetSoftRadialGlowSprite(), 2, new Color(1f, 0.88f, 0.42f, 0f));
            glowImg.enabled = false;

            // Slim gothic nameplate ribbon anchored neatly at the bottom of each building.
            var ribbonTr = slot.root.Find("LivingNameplateRibbon") as RectTransform;
            Image ribbonBg;
            Image ribbonAccent;
            if (ribbonTr == null)
            {
                var ribbonGo = new GameObject("LivingNameplateRibbon", typeof(RectTransform), typeof(Image));
                ribbonGo.transform.SetParent(slot.root, false);
                ribbonTr = ribbonGo.GetComponent<RectTransform>();
                ribbonBg = ribbonGo.GetComponent<Image>();
                ribbonBg.raycastTarget = false;

                var accentGo = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
                accentGo.transform.SetParent(ribbonTr, false);
                var accRt = accentGo.GetComponent<RectTransform>();
                accRt.anchorMin = new Vector2(0f, 1f);
                accRt.anchorMax = new Vector2(1f, 1f);
                accRt.pivot = new Vector2(0.5f, 1f);
                accRt.anchoredPosition = Vector2.zero;
                accRt.sizeDelta = new Vector2(0f, 2f);
                ribbonAccent = accentGo.GetComponent<Image>();
                ribbonAccent.raycastTarget = false;
            }
            else
            {
                ribbonBg = ribbonTr.GetComponent<Image>();
                var accTr = ribbonTr.Find("AccentBar");
                ribbonAccent = accTr != null ? accTr.GetComponent<Image>() : ribbonBg;
            }

            ribbonTr.anchorMin = new Vector2(0.08f, ribMinY);
            ribbonTr.anchorMax = new Vector2(0.92f, ribMaxY);
            ribbonTr.anchoredPosition = Vector2.zero;
            ribbonTr.sizeDelta = Vector2.zero;
            ribbonBg.color = new Color(0.03f, 0.04f, 0.07f, 0.88f);
            ribbonAccent.color = new Color(0.78f, 0.67f, 0.43f, 0.95f);

            // Re-anchor title & sub labels cleanly inside the slim ribbon.
            if (slot.titleLabel != null)
            {
                slot.titleLabel.transform.SetParent(ribbonTr, false);
                var trt = slot.titleLabel.rectTransform;
                trt.anchorMin = new Vector2(0.05f, 0.06f);
                trt.anchorMax = new Vector2(0.54f, 0.94f);
                trt.anchoredPosition = Vector2.zero;
                trt.sizeDelta = Vector2.zero;
                slot.titleLabel.alignment = TextAlignmentOptions.MidlineLeft;
                slot.titleLabel.enableAutoSizing = true;
                slot.titleLabel.fontSizeMin = 8f;
                slot.titleLabel.fontSizeMax = 13f;
                slot.titleLabel.fontStyle = FontStyles.Bold;
                slot.titleLabel.color = new Color(0.96f, 0.93f, 0.86f, 1f);
                slot.titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
                slot.titleLabel.raycastTarget = false;
            }
            if (slot.subLabel != null)
            {
                slot.subLabel.transform.SetParent(ribbonTr, false);
                var srt = slot.subLabel.rectTransform;
                srt.anchorMin = new Vector2(0.50f, 0.06f);
                srt.anchorMax = new Vector2(0.95f, 0.94f);
                srt.anchoredPosition = Vector2.zero;
                srt.sizeDelta = Vector2.zero;
                slot.subLabel.alignment = TextAlignmentOptions.MidlineRight;
                slot.subLabel.enableAutoSizing = true;
                slot.subLabel.fontSizeMin = 7.5f;
                slot.subLabel.fontSizeMax = 11.5f;
                slot.subLabel.fontStyle = FontStyles.Normal;
                slot.subLabel.textWrappingMode = TextWrappingModes.NoWrap;
                slot.subLabel.raycastTarget = false;
            }

            if (slot.alertDot != null)
            {
                var art = slot.alertDot.rectTransform;
                // Keep alert pill tucked cleanly inside top-right eaves (lower on bonfire for clear gap below cemetery).
                bool isBonfire = string.Equals(slot.key, "bonfire", StringComparison.OrdinalIgnoreCase);
                art.anchorMin = isBonfire ? new Vector2(0.76f, 0.56f) : new Vector2(0.76f, 0.66f);
                art.anchorMax = isBonfire ? new Vector2(0.96f, 0.74f) : new Vector2(0.96f, 0.84f);
                art.anchoredPosition = Vector2.zero;
                art.sizeDelta = Vector2.zero;
                slot.alertDot.transform.SetAsLastSibling();
            }

            ribbonTr.SetSiblingIndex(3);
            if (slot.button != null) slot.button.transform.SetSiblingIndex(slot.root.childCount - 1);
            if (slot.alertDot != null) slot.alertDot.transform.SetAsLastSibling();

            _livingVisuals[slot.key] = new LivingBuildingVisual
            {
                Key = slot.key,
                AnchorMin = region.anchorMin,
                AnchorMax = region.anchorMax,
                BuiltLayer = builtImg,
                GrandLayer = grandImg,
                GlowLayer = glowImg,
                NameplateBg = ribbonBg,
                NameplateAccent = ribbonAccent
            };
        }

        public bool IsLivingDioramaMode => _livingDioramaMode;

        private static Sprite? _softRadialGlowSprite;

        private static Sprite GetSoftRadialGlowSprite()
        {
            if (_softRadialGlowSprite != null) return _softRadialGlowSprite;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "DioramaSoftRadialGlow",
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
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - dist);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            _softRadialGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _softRadialGlowSprite;
        }

        public void SnapLivingVisuals()
        {
            if (!_livingDioramaMode) return;
            if (_pulseCoroutine != null)
            {
                StopCoroutine(_pulseCoroutine);
                _pulseCoroutine = null;
            }
            _activePulseKey = string.Empty;
            foreach (var slot in hotspotPins)
            {
                if (slot.root != null) slot.root.localScale = Vector3.one;
            }
            foreach (var kv in _livingVisuals)
            {
                var lv = kv.Value;
                lv.CurrentBuiltAlpha = lv.TargetBuiltAlpha;
                lv.CurrentGrandAlpha = lv.TargetGrandAlpha;
                if (lv.BuiltLayer != null)
                {
                    var c = lv.TargetTint; c.a = lv.CurrentBuiltAlpha;
                    lv.BuiltLayer.color = c;
                    lv.BuiltLayer.enabled = lv.CurrentBuiltAlpha > 0.01f;
                }
                if (lv.GrandLayer != null)
                {
                    var c = lv.TargetTint; c.a = lv.CurrentGrandAlpha;
                    lv.GrandLayer.color = c;
                    lv.GrandLayer.enabled = lv.CurrentGrandAlpha > 0.01f;
                }
                if (lv.GlowLayer != null)
                {
                    lv.GlowLayer.color = new Color(1f, 0.88f, 0.42f, 0f);
                    lv.GlowLayer.enabled = false;
                }
            }
            if (_fxOverlay != null)
            {
                _fxOverlay.PrewarmForCapture(1.6f);
            }
        }

        private void OnBuildingHoverChanged(string key, bool hovered)
        {
            if (hovered) _hoveredBuildingKey = key;
            else if (string.Equals(_hoveredBuildingKey, key, StringComparison.OrdinalIgnoreCase)) _hoveredBuildingKey = null;
        }

        private static Image EnsureChildImage(RectTransform parent, string name, Sprite? sprite, int siblingIndex, Color color)
        {
            var tr = parent.Find(name) as RectTransform;
            Image img;
            if (tr == null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(parent, false);
                tr = go.GetComponent<RectTransform>();
                img = go.GetComponent<Image>();
            }
            else
            {
                img = tr.GetComponent<Image>();
            }

            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.anchoredPosition = Vector2.zero;
            tr.sizeDelta = Vector2.zero;
            tr.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, parent.childCount - 1));

            img.sprite = sprite;
            img.preserveAspect = false;
            img.raycastTarget = false;
            img.color = color;
            return img;
        }

        private void PositionTerracePartyOnCourtyard()
        {
            // Keep the 3 pixel terrace heroes standing naturally in the center-bottom cobblestone courtyard.
            float[] minX = { 0.415f, 0.468f, 0.521f };
            float[] maxX = { 0.475f, 0.528f, 0.581f };
            for (int i = 0; i < terraceHeroImages.Length && i < 3; i++)
            {
                var img = terraceHeroImages[i];
                if (img == null) continue;
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(minX[i], 0.195f);
                rt.anchorMax = new Vector2(maxX[i], 0.258f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = Vector2.zero;
                rt.SetAsLastSibling();
            }

            if (terraceBubbleRoot != null)
            {
                var brt = terraceBubbleRoot.GetComponent<RectTransform>();
                if (brt != null)
                {
                    brt.anchorMin = new Vector2(0.39f, 0.264f);
                    brt.anchorMax = new Vector2(0.61f, 0.302f);
                    brt.anchoredPosition = Vector2.zero;
                    brt.sizeDelta = Vector2.zero;
                }
                terraceBubbleRoot.transform.SetAsLastSibling();
            }
        }

        private void ApplyLivingBuildingState(
            LivingBuildingVisual lv,
            string key,
            EconomySimulator econ,
            SquadManager squad,
            QuestManager? quests,
            CodexManager? codex,
            bool bonfireWarmth,
            int prodSumLv,
            bool isPaused,
            bool isArrears,
            Color accentCol)
        {
            float builtA = 0f;
            float grandA = 0f;
            int tier = 0;

            switch (key.ToLowerInvariant())
            {
                case "sanctuary":
                case "blacksmith":
                case "alchemy":
                case "infirmary":
                case "tavern":
                case "market":
                    var b = econ.FindBuilding(key);
                    int bLv = b?.Level ?? 0;
                    bool bUnlocked = b != null && (b.Unlocked || bLv > 0);
                    if (!bUnlocked) { builtA = 0f; grandA = 0f; tier = 0; }
                    else if (bLv >= 4) { builtA = 0f; grandA = 1f; tier = 2; }
                    else { builtA = 1f; grandA = 0f; tier = 1; }
                    break;

                case "bonfire":
                    if (bonfireWarmth) { builtA = 0f; grandA = 1f; tier = 2; }
                    else if (econ.BonfireWarmthStacks > 0)
                    {
                        builtA = Mathf.Clamp01(econ.BonfireWarmthStacks / 4f);
                        grandA = 0f;
                        tier = 1;
                    }
                    else { builtA = 0f; grandA = 0f; tier = 0; }
                    break;

                case "production":
                    bool anyProdLv4 =
                        (econ.FindBuilding("lumberCamp")?.Level ?? 0) >= 4 ||
                        (econ.FindBuilding("quarry")?.Level ?? 0) >= 4 ||
                        (econ.FindBuilding("butchery")?.Level ?? 0) >= 4 ||
                        (econ.FindBuilding("cabin")?.Level ?? 0) >= 4 ||
                        (econ.FindBuilding("storage")?.Level ?? 0) >= 4;
                    if (prodSumLv <= 0) { builtA = 0f; grandA = 0f; tier = 0; }
                    else if (anyProdLv4 || prodSumLv >= 10) { builtA = 0f; grandA = 1f; tier = 2; }
                    else { builtA = 1f; grandA = 0f; tier = 1; }
                    break;

                case "barracks":
                    if (squad.Roster.Count >= 5) { builtA = 0f; grandA = 1f; tier = 2; }
                    else { builtA = 1f; grandA = 0f; tier = 1; }
                    break;

                case "quests":
                    int doneQuests = 0;
                    if (quests != null)
                    {
                        for (int i = 0; i < quests.Quests.Count; i++)
                        {
                            if (quests.Quests[i].Status == QuestStatus.Completed) doneQuests++;
                        }
                    }
                    if (doneQuests >= 5) { builtA = 0f; grandA = 1f; tier = 2; }
                    else { builtA = 1f; grandA = 0f; tier = 1; }
                    break;

                case "codex":
                    int codexDone = codex != null ? codex.CompletedIds.Count : 0;
                    if (codexDone >= 10) { builtA = 0f; grandA = 1f; tier = 2; }
                    else { builtA = 1f; grandA = 0f; tier = 1; }
                    break;

                case "cemetery":
                    int bfLv = econ.FindBuilding("bonfire")?.Level ?? 1;
                    if (bfLv >= 4) { builtA = 0f; grandA = 1f; tier = 2; }
                    else { builtA = 1f; grandA = 0f; tier = 1; }
                    break;

                default:
                    builtA = 1f; grandA = 0f; tier = 1;
                    break;
            }

            Color tint = Color.white;
            if (isPaused) tint = new Color(0.52f, 0.56f, 0.65f, 1f);
            else if (isArrears) tint = new Color(1.00f, 0.56f, 0.58f, 1f);

            lv.TargetBuiltAlpha = builtA;
            lv.TargetGrandAlpha = grandA;
            lv.TargetTint = tint;

            if (lv.NameplateAccent != null) lv.NameplateAccent.color = accentCol;

            if (_firstLivingRefresh)
            {
                lv.CurrentBuiltAlpha = builtA;
                lv.CurrentGrandAlpha = grandA;
                if (lv.BuiltLayer != null)
                {
                    var c = tint; c.a = builtA;
                    lv.BuiltLayer.color = c;
                    lv.BuiltLayer.enabled = builtA > 0.01f;
                }
                if (lv.GrandLayer != null)
                {
                    var c = tint; c.a = grandA;
                    lv.GrandLayer.color = c;
                    lv.GrandLayer.enabled = grandA > 0.01f;
                }
            }
            else if (lv.LastTier >= 0 && tier > lv.LastTier)
            {
                PulseHotspot(key);
                _fxOverlay?.SpawnUpgradeBurst(key);
            }

            lv.LastTier = tier;
        }

        private static Sprite? ResolvePinIcon(CitadelArtCatalog catalog, string key)
        {
            return key.ToLowerInvariant() switch
            {
                "blacksmith" => catalog.GetIcon("blacksmith") ?? catalog.GetIcon("forge"),
                "cemetery" => catalog.GetIcon("bone") ?? catalog.GetIcon("codex"),
                "production" => catalog.GetIcon("storage") ?? catalog.GetIcon("lumberCamp"),
                "barracks" => catalog.GetIcon("arena") ?? catalog.GetIcon("sanctuary"),
                _ => catalog.GetIcon(key)
            };
        }
    }
}
