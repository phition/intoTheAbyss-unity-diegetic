#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Combat;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using LimboTales.Data;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace LimboTales.Presentation.Battle
{
    /// <summary>
    /// Modules 5, 6, 7 Diegetic Battle Overlay mounted on BattleHUDCanvas:
    /// - Module 5: Floor MP/K chip, Flee button (Overcharge lock), Enemy front/back + wall/trait chips, Weapon trait chip
    /// - Module 6: Ally 16-combo preview chip, Enemy 6-combo danger pill, Weekly RPS chip, FIFO evicted gem pop animation
    /// - Module 7: Boss 1.5s video/poster intro overlay, Charging BREAK crystal bar, Overcharge purple rim,
    ///             Death's Door crimson heartbeat vignette + 3-flame pips, Post-battle trauma/memento banner
    /// </summary>
    public sealed class BattleDiegeticOverlayUI : MonoBehaviour
    {
        private TMP_FontAsset? _font;
        private DiegeticTooltipPopoverUI? _tooltip;
        private Action? _onFleeClicked;

        // Module 5
        private TextMeshProUGUI? _floorChipLabel;
        private Button? _fleeButton;
        private Image? _fleeBg;
        private Outline? _fleeOutline;
        private TextMeshProUGUI? _fleeLabel;
        private GameObject? _weaponTraitRoot;
        private TextMeshProUGUI? _weaponTraitLabel;
        private string _weaponTraitTooltip = string.Empty;
        private string _floorChipTooltip = string.Empty;
        private readonly GameObject[] _enemyChipRoots = new GameObject[4];
        private readonly TextMeshProUGUI[] _enemyChipLabels = new TextMeshProUGUI[4];

        // Module 6
        private GameObject? _comboPreviewRoot;
        private TextMeshProUGUI? _comboPreviewLabel;
        private GameObject? _enemyComboWarnRoot;
        private Image? _enemyComboWarnBg;
        private TextMeshProUGUI? _enemyComboWarnLabel;
        private string _enemyComboWarnTooltip = string.Empty;
        private GameObject? _weeklyRpsRoot;
        private TextMeshProUGUI? _weeklyRpsLabel;
        private string _weeklyRpsTooltip = string.Empty;
        private GameObject? _fifoEjectGem;
        private Image? _fifoEjectGemImg;
        private TextMeshProUGUI? _fifoEjectGemLabel;
        private float _fifoEjectTimer;

        // Module 7
        private GameObject? _overchargeFrameRoot;
        private Image[] _overchargeEdges = new Image[4];
        private GameObject? _overchargeChipRoot;
        private TextMeshProUGUI? _overchargeChipLabel;

        private GameObject? _bossBreakRoot;
        private Image? _bossBreakFill;
        private TextMeshProUGUI? _bossBreakLabel;
        private TextMeshProUGUI? _bossBreakSubLabel;

        private Image[] _deathsDoorEdges = new Image[4];
        private GameObject? _deathsDoorBannerRoot;
        private TextMeshProUGUI? _deathsDoorHeroLabel;
        private readonly Image[] _deathsDoorFlamePips = new Image[3];

        private GameObject? _casualtyBannerRoot;
        private TextMeshProUGUI? _casualtyBannerLabel;

        // Boss 1.5s Intro
        private GameObject? _bossIntroRoot;
        private RawImage? _bossIntroRaw;
        private Image? _bossIntroPoster;
        private TextMeshProUGUI? _bossIntroTitle;
        private VideoPlayer? _videoPlayer;
        private RenderTexture? _introRt;
        private float _bossIntroTimer;

        private bool _hasDeathsDoor;
        private bool _hasOvercharge;
        private bool _hasEnemyComboWarn;

        public bool IsBossIntroOpen => _bossIntroRoot != null && _bossIntroRoot.activeSelf;
        public bool IsBossBreakVisible => _bossBreakRoot != null && _bossBreakRoot.activeSelf;
        public bool IsOverchargeVisible => _overchargeFrameRoot != null && _overchargeFrameRoot.activeSelf;
        public bool IsDeathsDoorVisible => _deathsDoorBannerRoot != null && _deathsDoorBannerRoot.activeSelf;
        public bool IsEnemyComboWarnVisible => _enemyComboWarnRoot != null && _enemyComboWarnRoot.activeSelf;
        public bool IsFleeLocked => _fleeButton != null && !_fleeButton.interactable;
        public string FleeButtonText => _fleeLabel != null ? _fleeLabel.text : string.Empty;
        public string WeeklyRpsText => _weeklyRpsLabel != null ? _weeklyRpsLabel.text : string.Empty;
        public string FloorChipText => _floorChipLabel != null ? _floorChipLabel.text : string.Empty;

        public static BattleDiegeticOverlayUI BuildRuntimeUI(Transform canvasRoot, TMP_FontAsset? font, Action? onFleeClicked)
        {
            var rootGo = new GameObject("BattleDiegeticOverlay", typeof(RectTransform));
            rootGo.transform.SetParent(canvasRoot, false);
            StretchFull(rootGo.GetComponent<RectTransform>());
            var ui = rootGo.AddComponent<BattleDiegeticOverlayUI>();
            ui._font = font;
            ui._onFleeClicked = onFleeClicked;

            ui.BuildVignetteFrames(rootGo.transform);
            ui.BuildModule5TacticalControls(rootGo.transform);
            ui.BuildModule6ComboAndFeverOverlay(rootGo.transform);
            ui.BuildModule7BossAndDeathsDoor(rootGo.transform);
            ui.BuildBossIntroOverlay(rootGo.transform);
            ui.BuildTooltipPopover(rootGo.transform);
            return ui;
        }

        private void BuildVignetteFrames(Transform parent)
        {
            // Overcharge deep violet border (4 thin edge bars so center stage remains crystal clear)
            var ocGo = new GameObject("OverchargeFrame", typeof(RectTransform));
            ocGo.transform.SetParent(parent, false);
            StretchFull(ocGo.GetComponent<RectTransform>());
            _overchargeFrameRoot = ocGo;
            _overchargeEdges = CreateEdgeBorder(ocGo.transform, "OverchargeEdge", new Color(0.68f, 0.24f, 0.96f, 0.88f), 0.016f);
            ocGo.SetActive(false);

            // Death's Door crimson heartbeat border (4 thick edge bars)
            var ddGo = new GameObject("DeathsDoorFrame", typeof(RectTransform));
            ddGo.transform.SetParent(parent, false);
            StretchFull(ddGo.GetComponent<RectTransform>());
            _deathsDoorEdges = CreateEdgeBorder(ddGo.transform, "DeathsDoorEdge", new Color(0.92f, 0.14f, 0.22f, 0f), 0.030f);
        }

        private static Sprite? _whiteSprite;
        private static Sprite WhiteSprite => _whiteSprite != null ? _whiteSprite : (_whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));

        private void BuildModule5TacticalControls(Transform parent)
        {
            // Top-right Floor MP / Defense K chip (0.50 .. 0.77, 0.876 .. 0.914)
            var floorGo = new GameObject("FloorFormulaChip", typeof(RectTransform), typeof(Image));
            floorGo.transform.SetParent(parent, false);
            SetAnchor(floorGo.GetComponent<RectTransform>(), 0.500f, 0.876f, 0.770f, 0.914f);
            floorGo.GetComponent<Image>().color = new Color32(12, 16, 26, 238);
            AddOutline(floorGo, DiegeticDesignTokens.AetherCyan, 1.8f);
            _floorChipLabel = MakeText(floorGo.transform, "Lbl", "MP x1.0 · K=300", 22f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center);
            StretchFull(_floorChipLabel.rectTransform);
            _floorChipLabel.enableAutoSizing = true;
            _floorChipLabel.fontSizeMin = 16f;
            _floorChipLabel.fontSizeMax = 24f;
            var floorLp = floorGo.AddComponent<LongPressTrigger>();
            floorLp.Configure(null, pos => _tooltip?.Show("층 전술 계수 (SSOT)", _floorChipTooltip, pos, DiegeticDesignTokens.AetherCyan), () => _tooltip?.Hide());

            // Top-right Flee button (0.785 .. 0.980, 0.876 .. 0.914)
            var fleeGo = new GameObject("FleeButton", typeof(RectTransform), typeof(Image), typeof(Button));
            fleeGo.transform.SetParent(parent, false);
            SetAnchor(fleeGo.GetComponent<RectTransform>(), 0.785f, 0.876f, 0.980f, 0.914f);
            _fleeBg = fleeGo.GetComponent<Image>();
            _fleeBg.color = new Color32(36, 28, 18, 244);
            _fleeOutline = AddOutline(fleeGo, DiegeticDesignTokens.AmberWarn, 2.0f);
            _fleeButton = fleeGo.GetComponent<Button>();
            _fleeButton.onClick.AddListener(() => _onFleeClicked?.Invoke());
            _fleeLabel = MakeText(fleeGo.transform, "Lbl", "도주 45%", 22f, _font, DiegeticDesignTokens.AmberWarn, TextAlignmentOptions.Center);
            StretchFull(_fleeLabel.rectTransform);
            _fleeLabel.enableAutoSizing = true;
            _fleeLabel.fontSizeMin = 16f;
            _fleeLabel.fontSizeMax = 24f;

            // Active hero weapon trait chip (0.02 .. 0.36, 0.264 .. 0.300)
            var wtGo = new GameObject("WeaponTraitChip", typeof(RectTransform), typeof(Image));
            wtGo.transform.SetParent(parent, false);
            SetAnchor(wtGo.GetComponent<RectTransform>(), 0.020f, 0.264f, 0.360f, 0.300f);
            wtGo.GetComponent<Image>().color = new Color32(18, 22, 34, 238);
            AddOutline(wtGo, DiegeticDesignTokens.BrassGold, 1.6f);
            _weaponTraitRoot = wtGo;
            _weaponTraitLabel = MakeText(wtGo.transform, "Lbl", "무기: 기본", 22f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center);
            StretchFull(_weaponTraitLabel.rectTransform);
            _weaponTraitLabel.enableAutoSizing = true;
            _weaponTraitLabel.fontSizeMin = 16f;
            _weaponTraitLabel.fontSizeMax = 23f;
            var wtLp = wtGo.AddComponent<LongPressTrigger>();
            wtLp.Configure(null, pos => _tooltip?.Show("무기 고유 특성", _weaponTraitTooltip, pos, DiegeticDesignTokens.BrassGold), () => _tooltip?.Hide());
            wtGo.SetActive(false);

            // Enemy Formation & Trait strip (top-right under Floor/Flee, y = 0.774 .. 0.868)
            for (int i = 0; i < 4; i++)
            {
                float yTop = 0.868f - i * 0.032f;
                var ecGo = new GameObject($"EnemyTraitChip_{i}", typeof(RectTransform), typeof(Image));
                ecGo.transform.SetParent(parent, false);
                SetAnchor(ecGo.GetComponent<RectTransform>(), 0.500f, yTop - 0.028f, 0.980f, yTop);
                ecGo.GetComponent<Image>().color = new Color32(28, 14, 24, 228);
                AddOutline(ecGo, new Color(0.75f, 0.32f, 0.42f, 0.80f), 1.4f);
                _enemyChipRoots[i] = ecGo;
                var lbl = MakeText(ecGo.transform, "Lbl", "", 20f, _font, new Color(1f, 0.88f, 0.90f, 1f), TextAlignmentOptions.Right);
                SetAnchor(lbl.rectTransform, 0.03f, 0.05f, 0.97f, 0.95f);
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 15f;
                lbl.fontSizeMax = 21f;
                _enemyChipLabels[i] = lbl;
                ecGo.SetActive(false);
            }
        }

        private void BuildModule6ComboAndFeverOverlay(Transform parent)
        {
            // Ally 16-Combo Preview Ribbon (left, above FeverBar: 0.02 .. 0.50, 0.218 .. 0.256)
            var cpGo = new GameObject("ComboPreviewChip", typeof(RectTransform), typeof(Image));
            cpGo.transform.SetParent(parent, false);
            SetAnchor(cpGo.GetComponent<RectTransform>(), 0.020f, 0.218f, 0.500f, 0.256f);
            cpGo.GetComponent<Image>().color = new Color32(48, 34, 10, 242);
            AddOutline(cpGo, DiegeticDesignTokens.BrassHighlight, 2.0f);
            _comboPreviewRoot = cpGo;
            _comboPreviewLabel = MakeText(cpGo.transform, "Lbl", "콤보 준비", 22f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center);
            SetAnchor(_comboPreviewLabel.rectTransform, 0.03f, 0.05f, 0.97f, 0.95f);
            _comboPreviewLabel.enableAutoSizing = true;
            _comboPreviewLabel.fontSizeMin = 16f;
            _comboPreviewLabel.fontSizeMax = 23f;
            cpGo.SetActive(false);

            // Weekly RPS Chip (right, above FeverBar: 0.515 .. 0.980, 0.218 .. 0.256)
            var rpsGo = new GameObject("WeeklyRpsChip", typeof(RectTransform), typeof(Image));
            rpsGo.transform.SetParent(parent, false);
            SetAnchor(rpsGo.GetComponent<RectTransform>(), 0.515f, 0.218f, 0.980f, 0.256f);
            rpsGo.GetComponent<Image>().color = new Color32(16, 20, 34, 240);
            AddOutline(rpsGo, DiegeticDesignTokens.BrassGold, 1.6f);
            _weeklyRpsRoot = rpsGo;
            _weeklyRpsLabel = MakeText(rpsGo.transform, "Lbl", "주간: 폭발>책략>수호", 21f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center);
            SetAnchor(_weeklyRpsLabel.rectTransform, 0.03f, 0.05f, 0.97f, 0.95f);
            _weeklyRpsLabel.enableAutoSizing = true;
            _weeklyRpsLabel.fontSizeMin = 15f;
            _weeklyRpsLabel.fontSizeMax = 22f;
            var rpsLp = rpsGo.AddComponent<LongPressTrigger>();
            rpsLp.Configure(null, pos => _tooltip?.Show("주간 피버 상성 (RPS)", _weeklyRpsTooltip, pos, DiegeticDesignTokens.BrassHighlight), () => _tooltip?.Hide());

            // Enemy 6-Combo Threat Warning Pill (left side below BREAK bar: 0.02 .. 0.50, 0.614 .. 0.650)
            var ewGo = new GameObject("EnemyComboWarnPill", typeof(RectTransform), typeof(Image));
            ewGo.transform.SetParent(parent, false);
            SetAnchor(ewGo.GetComponent<RectTransform>(), 0.020f, 0.614f, 0.500f, 0.650f);
            _enemyComboWarnBg = ewGo.GetComponent<Image>();
            _enemyComboWarnBg.color = new Color32(68, 14, 24, 244);
            AddOutline(ewGo, DiegeticDesignTokens.CrimsonDanger, 2.0f);
            _enemyComboWarnRoot = ewGo;
            _enemyComboWarnLabel = MakeText(ewGo.transform, "Lbl", "적 콤보 위험", 21f, _font, new Color(1f, 0.84f, 0.86f, 1f), TextAlignmentOptions.Center);
            SetAnchor(_enemyComboWarnLabel.rectTransform, 0.03f, 0.05f, 0.97f, 0.95f);
            _enemyComboWarnLabel.enableAutoSizing = true;
            _enemyComboWarnLabel.fontSizeMin = 15f;
            _enemyComboWarnLabel.fontSizeMax = 22f;
            var ewLp = ewGo.AddComponent<LongPressTrigger>();
            ewLp.Configure(null, pos => _tooltip?.Show("적 6종 상태 콤보 경고", _enemyComboWarnTooltip, pos, DiegeticDesignTokens.CrimsonDanger), () => _tooltip?.Hide());
            ewGo.SetActive(false);

            // FIFO Evicted Gem Pop Chip (center open band right of WeaponTraitChip, zero overlap)
            var ejGo = new GameObject("FifoEvictedGem", typeof(RectTransform), typeof(Image));
            ejGo.transform.SetParent(parent, false);
            SetAnchor(ejGo.GetComponent<RectTransform>(), 0.375f, 0.264f, 0.505f, 0.300f);
            _fifoEjectGemImg = ejGo.GetComponent<Image>();
            _fifoEjectGemImg.raycastTarget = false;
            AddOutline(ejGo, Color.white, 1.8f);
            _fifoEjectGem = ejGo;
            _fifoEjectGemLabel = MakeText(ejGo.transform, "Lbl", "OUT", 20f, _font, new Color32(14, 18, 28, 255), TextAlignmentOptions.Center);
            _fifoEjectGemLabel.fontStyle = FontStyles.Bold;
            StretchFull(_fifoEjectGemLabel.rectTransform);
            ejGo.SetActive(false);
        }

        private void BuildModule7BossAndDeathsDoor(Transform parent)
        {
            // Overcharge banner chip BELOW hero portraits & enemy chips (0.14 .. 0.86, 0.728 .. 0.762)
            var occGo = new GameObject("OverchargeChip", typeof(RectTransform), typeof(Image));
            occGo.transform.SetParent(parent, false);
            SetAnchor(occGo.GetComponent<RectTransform>(), 0.14f, 0.728f, 0.86f, 0.762f);
            occGo.GetComponent<Image>().color = new Color32(42, 14, 68, 244);
            AddOutline(occGo, DiegeticDesignTokens.AbyssCorrupt, 2.2f);
            _overchargeChipRoot = occGo;
            _overchargeChipLabel = MakeText(occGo.transform, "Lbl", "과충전 보스 · 도주 잠금 · 보상 +50%", 23f, _font, new Color(0.95f, 0.80f, 1f, 1f), TextAlignmentOptions.Center);
            StretchFull(_overchargeChipLabel.rectTransform);
            _overchargeChipLabel.enableAutoSizing = true;
            _overchargeChipLabel.fontSizeMin = 17f;
            _overchargeChipLabel.fontSizeMax = 24f;
            occGo.SetActive(false);

            // Boss Charging Cracked Crystal BREAK Bar (0.08 .. 0.92, 0.656 .. 0.720)
            var brGo = new GameObject("BossBreakBar", typeof(RectTransform), typeof(Image));
            brGo.transform.SetParent(parent, false);
            SetAnchor(brGo.GetComponent<RectTransform>(), 0.08f, 0.656f, 0.92f, 0.720f);
            brGo.GetComponent<Image>().color = new Color32(18, 8, 20, 244);
            AddOutline(brGo, DiegeticDesignTokens.CrimsonDanger, 2.4f);
            _bossBreakRoot = brGo;

            var fillBg = new GameObject("BarBg", typeof(RectTransform), typeof(Image));
            fillBg.transform.SetParent(brGo.transform, false);
            SetAnchor(fillBg.GetComponent<RectTransform>(), 0.04f, 0.16f, 0.96f, 0.44f);
            fillBg.GetComponent<Image>().color = new Color32(44, 16, 26, 255);

            var fill = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fillBg.transform, false);
            StretchFull(fill.GetComponent<RectTransform>());
            _bossBreakFill = fill.GetComponent<Image>();
            _bossBreakFill.sprite = WhiteSprite;
            _bossBreakFill.type = Image.Type.Filled;
            _bossBreakFill.fillMethod = Image.FillMethod.Horizontal;
            _bossBreakFill.color = new Color(1f, 0.78f, 0.20f, 1f);

            _bossBreakLabel = MakeText(brGo.transform, "BreakTitle", "BREAK 250 / 250", 23f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left);
            SetAnchor(_bossBreakLabel.rectTransform, 0.04f, 0.48f, 0.64f, 0.94f);
            _bossBreakLabel.enableAutoSizing = true;
            _bossBreakLabel.fontSizeMin = 17f;
            _bossBreakLabel.fontSizeMax = 24f;

            _bossBreakSubLabel = MakeText(brGo.transform, "BreakSub", "파쇄 시 그로기 +50%", 20f, _font, new Color(1f, 0.66f, 0.70f, 1f), TextAlignmentOptions.Right);
            SetAnchor(_bossBreakSubLabel.rectTransform, 0.56f, 0.48f, 0.96f, 0.94f);
            _bossBreakSubLabel.enableAutoSizing = true;
            _bossBreakSubLabel.fontSizeMin = 15f;
            _bossBreakSubLabel.fontSizeMax = 21f;
            brGo.SetActive(false);

            // Death's Door 3-flame rescue banner (0.08 .. 0.92, 0.560 .. 0.608)
            var ddbGo = new GameObject("DeathsDoorBanner", typeof(RectTransform), typeof(Image));
            ddbGo.transform.SetParent(parent, false);
            SetAnchor(ddbGo.GetComponent<RectTransform>(), 0.08f, 0.560f, 0.92f, 0.608f);
            ddbGo.GetComponent<Image>().color = new Color32(64, 10, 18, 246);
            AddOutline(ddbGo, new Color(1f, 0.28f, 0.34f, 1f), 2.4f);
            _deathsDoorBannerRoot = ddbGo;

            _deathsDoorHeroLabel = MakeText(ddbGo.transform, "HeroLbl", "사경 진입! 치유/부활로 구출", 23f, _font, new Color(1f, 0.92f, 0.92f, 1f), TextAlignmentOptions.Left);
            SetAnchor(_deathsDoorHeroLabel.rectTransform, 0.04f, 0.10f, 0.72f, 0.90f);
            _deathsDoorHeroLabel.enableAutoSizing = true;
            _deathsDoorHeroLabel.fontSizeMin = 17f;
            _deathsDoorHeroLabel.fontSizeMax = 24f;

            for (int i = 0; i < 3; i++)
            {
                var pipGo = new GameObject($"FlamePip_{i}", typeof(RectTransform), typeof(Image));
                pipGo.transform.SetParent(ddbGo.transform, false);
                float x0 = 0.75f + i * 0.074f;
                SetAnchor(pipGo.GetComponent<RectTransform>(), x0, 0.24f, x0 + 0.050f, 0.76f);
                var pipImg = pipGo.GetComponent<Image>();
                pipImg.color = new Color(1f, 0.28f, 0.22f, 1f);
                AddOutline(pipGo, DiegeticDesignTokens.BrassHighlight, 1.8f);
                _deathsDoorFlamePips[i] = pipImg;
            }
            ddbGo.SetActive(false);

            // Post-Battle Casualty / Trauma / Memento Banner
            var casGo = new GameObject("CasualtyBanner", typeof(RectTransform), typeof(Image));
            casGo.transform.SetParent(parent, false);
            SetAnchor(casGo.GetComponent<RectTransform>(), 0.08f, 0.155f, 0.92f, 0.215f);
            casGo.GetComponent<Image>().color = new Color32(48, 14, 24, 244);
            AddOutline(casGo, DiegeticDesignTokens.CrimsonDanger, 2.0f);
            _casualtyBannerRoot = casGo;
            _casualtyBannerLabel = MakeText(casGo.transform, "Lbl", "", 22f, _font, new Color(1f, 0.88f, 0.90f, 1f), TextAlignmentOptions.Center);
            StretchFull(_casualtyBannerLabel.rectTransform);
            casGo.SetActive(false);
        }

        private void BuildBossIntroOverlay(Transform parent)
        {
            var go = new GameObject("BossIntroOverlay", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color(0.02f, 0.01f, 0.04f, 0.94f);
            go.GetComponent<Button>().onClick.AddListener(DismissBossIntro);
            _bossIntroRoot = go;

            var posterGo = new GameObject("Poster", typeof(RectTransform), typeof(Image));
            posterGo.transform.SetParent(go.transform, false);
            SetAnchor(posterGo.GetComponent<RectTransform>(), 0.04f, 0.18f, 0.96f, 0.82f);
            _bossIntroPoster = posterGo.GetComponent<Image>();
            _bossIntroPoster.preserveAspect = true;
            _bossIntroPoster.color = new Color(1f, 1f, 1f, 0f);

            var rawGo = new GameObject("VideoSurface", typeof(RectTransform), typeof(RawImage));
            rawGo.transform.SetParent(go.transform, false);
            SetAnchor(rawGo.GetComponent<RectTransform>(), 0.04f, 0.18f, 0.96f, 0.82f);
            _bossIntroRaw = rawGo.GetComponent<RawImage>();
            _bossIntroRaw.enabled = false;

            _videoPlayer = go.AddComponent<VideoPlayer>();
            _videoPlayer.playOnAwake = false;
            _videoPlayer.isLooping = false;
            _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;

            _bossIntroTitle = MakeText(go.transform, "BossTitle", "BOSS ENCOUNTER", 38f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center);
            SetAnchor(_bossIntroTitle.rectTransform, 0.08f, 0.08f, 0.92f, 0.17f);

            go.SetActive(false);
        }

        private void BuildTooltipPopover(Transform parent)
        {
            var popGo = new GameObject("DiegeticTooltipPopover", typeof(RectTransform), typeof(Image));
            popGo.transform.SetParent(parent, false);
            StretchFull(popGo.GetComponent<RectTransform>());
            popGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);
            var backdropBtn = popGo.AddComponent<Button>();

            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(popGo.transform, false);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(780f, 240f);
            cardGo.GetComponent<Image>().color = DiegeticDesignTokens.ObsidianFrame;
            var borderImg = cardGo.GetComponent<Image>();
            AddOutline(cardGo, DiegeticDesignTokens.BrassGold, 2.4f);

            var tTitle = MakeText(cardGo.transform, "Title", "", 28f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left);
            SetAnchor(tTitle.rectTransform, 0.05f, 0.68f, 0.95f, 0.94f);
            var tBody = MakeText(cardGo.transform, "Body", "", 23f, _font, Color.white, TextAlignmentOptions.TopLeft);
            SetAnchor(tBody.rectTransform, 0.05f, 0.08f, 0.95f, 0.65f);

            _tooltip = popGo.AddComponent<DiegeticTooltipPopoverUI>();
            // Wire serialized fields via reflection-free helper? Let's expose a public Configure or use Unity serialized names.
            // Use private serialized fields assigned cleanly via helper:
            SetTooltipRefs(_tooltip, cardRt, borderImg, tTitle, tBody, backdropBtn);
            popGo.SetActive(false);
        }

        private static void SetTooltipRefs(DiegeticTooltipPopoverUI pop, RectTransform card, Image border, TextMeshProUGUI title, TextMeshProUGUI body, Button backdrop)
        {
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(DiegeticTooltipPopoverUI).GetField("cardRect", flags)?.SetValue(pop, card);
            typeof(DiegeticTooltipPopoverUI).GetField("borderImage", flags)?.SetValue(pop, border);
            typeof(DiegeticTooltipPopoverUI).GetField("titleLabel", flags)?.SetValue(pop, title);
            typeof(DiegeticTooltipPopoverUI).GetField("bodyLabel", flags)?.SetValue(pop, body);
            typeof(DiegeticTooltipPopoverUI).GetField("dismissBackdrop", flags)?.SetValue(pop, backdrop);
        }

        public void ShowBossIntro(int floor, string bossName, PrototypeDataAsset data, float durationSec = 1.5f)
        {
            if (_bossIntroRoot == null || _bossIntroTitle == null) return;
            _bossIntroTitle.text = $"{floor}층 보스 · {bossName}";
            _bossIntroTimer = durationSec;

            var poster = data.GetBossPosterSprite(floor);
            if (_bossIntroPoster != null)
            {
                _bossIntroPoster.sprite = poster;
                _bossIntroPoster.color = poster != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            }

            var clip = data.GetBossIntroVideo(floor);
            if (clip != null && _videoPlayer != null && _bossIntroRaw != null && !Application.isBatchMode)
            {
                if (_introRt == null)
                {
                    _introRt = new RenderTexture(512, 512, 0);
                }
                _videoPlayer.targetTexture = _introRt;
                _bossIntroRaw.texture = _introRt;
                _bossIntroRaw.enabled = true;
                _videoPlayer.clip = clip;
                _videoPlayer.Play();
            }
            else if (_bossIntroRaw != null)
            {
                _bossIntroRaw.enabled = false;
            }

            _bossIntroRoot.SetActive(true);
            _bossIntroRoot.transform.SetAsLastSibling();
        }

        public void DismissBossIntro()
        {
            if (_videoPlayer != null && _videoPlayer.isPlaying) _videoPlayer.Stop();
            if (_bossIntroRoot != null) _bossIntroRoot.SetActive(false);
        }

        public void TriggerFifoEjectAnimation(FeverBadgeType evicted)
        {
            if (_fifoEjectGem == null || _fifoEjectGemImg == null || _fifoEjectGemLabel == null) return;
            _fifoEjectGem.SetActive(true);
            _fifoEjectGemImg.color = GetBadgeColor(evicted);
            _fifoEjectGemLabel.text = ShortBadgeLabel(evicted);
            _fifoEjectTimer = 0.65f;
        }

        public void ShowPostBattleCasualtyReport(PostBattleCasualtyReport? report)
        {
            if (_casualtyBannerRoot == null || _casualtyBannerLabel == null) return;
            if (report == null || (report.TraumatizedHeroIds.Count == 0 && report.Burials.Count == 0))
            {
                _casualtyBannerRoot.SetActive(false);
                return;
            }

            var parts = new List<string>(3);
            if (report.TraumatizedHeroIds.Count > 0)
            {
                parts.Add($"사경 생환 트라우마 {report.TraumatizedHeroIds.Count}명 (유대 -30%)");
            }
            if (report.Burials.Count > 0)
            {
                parts.Add($"영구 사망 매장 {report.Burials.Count}명 · 유품 {report.RecoveredMementoNames.Count}종 회수");
            }
            _casualtyBannerLabel.text = string.Join("  |  ", parts);
            _casualtyBannerRoot.SetActive(true);
            _casualtyBannerRoot.transform.SetAsLastSibling();
        }

        public void Refresh(CombatSimulator sim, int selectedEnemyIndex)
        {
            // Module 5: Floor MP / K formula chip
            double mpMult = CombatSimulator.GetFloorManaMultiplier(sim.Config.DungeonFloor);
            int kVal = CombatSimulator.GetFloorDefenseConstantK(sim.Config.DungeonFloor);
            if (_floorChipLabel != null)
            {
                _floorChipLabel.text = $"MP x{mpMult:0.0} · K={kVal}";
            }
            _floorChipTooltip =
                $"{sim.Config.DungeonFloor}층 MP 배율: x{mpMult:0.00} (층당 +10%)\n" +
                $"방어 감쇄 상수 K={kVal} (1~5F:300 / 6~10F:500 / 11F+:800)\n" +
                "출혈은 매 턴 최대 HP 7% 피해 (공격력 감소 없음)";

            // Module 5: Flee Button (locked on Overcharge)
            if (_fleeButton != null && _fleeLabel != null && _fleeBg != null && _fleeOutline != null)
            {
                bool locked = sim.Config.IsOvercharged;
                bool ongoing = sim.Outcome == BattleOutcome.Ongoing;
                _fleeButton.interactable = !locked && ongoing;
                if (locked)
                {
                    _fleeLabel.text = "잠금";
                    _fleeLabel.color = DiegeticDesignTokens.CrimsonDanger;
                    _fleeBg.color = new Color32(48, 12, 22, 240);
                    _fleeOutline.effectColor = DiegeticDesignTokens.CrimsonDanger;
                }
                else
                {
                    int pct = Mathf.RoundToInt((float)(sim.GetCurrentFleeChance() * 100.0));
                    _fleeLabel.text = $"도주 {pct}%";
                    _fleeLabel.color = DiegeticDesignTokens.AmberWarn;
                    _fleeBg.color = new Color32(36, 28, 18, 240);
                    _fleeOutline.effectColor = DiegeticDesignTokens.AmberWarn;
                }
            }

            // Module 5: Active Hero Weapon Trait
            var actor = sim.GetCurrentActor();
            var displayHero = (actor != null && actor.Side == UnitSide.Hero) ? actor : null;
            if (displayHero == null)
            {
                for (int i = 0; i < sim.Heroes.Count; i++)
                {
                    if (sim.Heroes[i].IsAlive) { displayHero = sim.Heroes[i]; break; }
                }
            }
            if (_weaponTraitRoot != null && _weaponTraitLabel != null)
            {
                if (displayHero != null && displayHero.EquippedWeaponType != WeaponType.None)
                {
                    _weaponTraitRoot.SetActive(true);
                    string shortTrait = GetWeaponTraitShortLabel(displayHero.EquippedWeaponType, displayHero.WeaponEnhanceLevel);
                    _weaponTraitLabel.text = shortTrait;
                    _weaponTraitTooltip = GetWeaponTraitDetail(displayHero.EquippedWeaponType, displayHero.WeaponEnhanceLevel);
                }
                else if (displayHero != null && displayHero.WeaponEnhanceLevel > 0)
                {
                    _weaponTraitRoot.SetActive(true);
                    _weaponTraitLabel.text = $"고정피해 +{Mathf.Min(50, displayHero.WeaponEnhanceLevel)}%";
                    _weaponTraitTooltip = $"무기 강화 +{displayHero.WeaponEnhanceLevel}: 방어 무시 고정 피해 +{Mathf.Min(50, displayHero.WeaponEnhanceLevel)}% (최대 50%)";
                }
                else
                {
                    _weaponTraitRoot.SetActive(false);
                }
            }

            // Module 5: Enemy Formation & Trait Strip
            bool hasAliveFront = false;
            for (int i = 0; i < sim.Enemies.Count; i++)
            {
                if (sim.Enemies[i].IsAlive && ComboResolver.IsFrontEnemy(sim.Enemies[i], i))
                {
                    hasAliveFront = true;
                    break;
                }
            }
            for (int i = 0; i < _enemyChipRoots.Length; i++)
            {
                bool show = i < sim.Enemies.Count && sim.Enemies[i].IsAlive;
                _enemyChipRoots[i].SetActive(show);
                if (!show) continue;
                var e = sim.Enemies[i];
                bool isFront = ComboResolver.IsFrontEnemy(e, i);
                var tags = new List<string>(4) { isFront ? "전열" : "후열" };
                if (!isFront && hasAliveFront) tags.Add("전열벽-25%");
                if (e.BasePiercePct > 0.01) tags.Add("관통");
                if (e.BaseDrainPct > 0.01) tags.Add("흡혈");
                if (e.ShieldBreakMult > 1.05) tags.Add("파쇄");
                if (e.IsGroggy) tags.Add("그로기+50%");
                string nm = e.Name.Length > 5 ? e.Name.Substring(0, 5) : e.Name;
                _enemyChipLabels[i].text = $"{nm} · {string.Join(" ", tags)}";
            }

            // Module 6: Ally 16-Combo Preview Ribbon (works on hero turn or previewing next living hero)
            if (_comboPreviewRoot != null && _comboPreviewLabel != null)
            {
                var ready = displayHero != null
                    ? sim.Combos.GetAllReadyComboPreviews(displayHero, sim.Enemies, selectedEnemyIndex, s => sim.GetEffectiveManaCost(displayHero, s))
                    : sim.GetReadyComboPreviewsForCurrentHero(selectedEnemyIndex);
                if (ready.Count > 0)
                {
                    var top = ready[0];
                    _comboPreviewRoot.SetActive(true);
                    _comboPreviewLabel.text = $"콤보 준비: {top.Match.Combo.ComboName}";
                }
                else
                {
                    _comboPreviewRoot.SetActive(false);
                }
            }

            // Module 6: Weekly RPS indicator
            var fSnap = sim.Fever.GetSnapshot(sim.Heroes);
            string ruleText = FeverSystem.GetWeeklyRuleLabel(sim.Config.CurrentWeekNumber);
            if (_weeklyRpsLabel != null)
            {
                if (fSnap.PreviewSynergy != null && fSnap.PreviewSynergy.Affinity != FeverAffinity.Neutral)
                {
                    string arrow = FeverSystem.GetWeeklyAffinityArrow(fSnap.PreviewSynergy.Affinity, sim.Config.CurrentWeekNumber);
                    _weeklyRpsLabel.text = $"{ruleText} · {arrow}";
                }
                else
                {
                    _weeklyRpsLabel.text = $"주간: {ruleText}";
                }
            }
            _weeklyRpsTooltip =
                $"금주 상성: {ruleText}\n" +
                "판정: 만능(조커) > 족보 성립 > 주간 상성 > 랭크 > 위력 > 가중치\n" +
                "5슬롯 초과 시 좌측 배지 FIFO 밀어내기";

            // Module 6: Enemy 6-Combo Warnings
            var warnings = sim.Combos.GetEnemyComboWarnings(sim.Heroes);
            _hasEnemyComboWarn = warnings.Count > 0;
            if (_enemyComboWarnRoot != null && _enemyComboWarnLabel != null)
            {
                _enemyComboWarnRoot.SetActive(_hasEnemyComboWarn);
                if (_hasEnemyComboWarn)
                {
                    var w = warnings[0];
                    _enemyComboWarnLabel.text = $"적 콤보 위험: {w.ComboName} ({warnings.Count})";
                    var lines = new List<string>(warnings.Count);
                    for (int i = 0; i < warnings.Count; i++)
                    {
                        lines.Add($"{warnings[i].HeroName}: {warnings[i].ComboName} ({warnings[i].EffectTag})");
                    }
                    _enemyComboWarnTooltip = string.Join("\n", lines);
                }
            }

            // Module 7: Overcharge Rim & Chip
            _hasOvercharge = sim.Config.IsOvercharged;
            if (_overchargeFrameRoot != null) _overchargeFrameRoot.SetActive(_hasOvercharge);
            if (_overchargeChipRoot != null) _overchargeChipRoot.SetActive(_hasOvercharge);

            // Module 7: Boss Charging BREAK Bar
            CombatUnitState? chargingBoss = null;
            for (int i = 0; i < sim.Enemies.Count; i++)
            {
                if (sim.Enemies[i].IsAlive && sim.Enemies[i].Charging != null)
                {
                    chargingBoss = sim.Enemies[i];
                    break;
                }
            }
            if (_bossBreakRoot != null && _bossBreakFill != null && _bossBreakLabel != null)
            {
                if (chargingBoss != null && chargingBoss.Charging != null)
                {
                    _bossBreakRoot.SetActive(true);
                    int rem = Mathf.Max(0, chargingBoss.Charging.RemainingBreakDmg);
                    int max = Mathf.Max(1, chargingBoss.Charging.MaxBreakDmg);
                    _bossBreakFill.fillAmount = Mathf.Clamp01((float)rem / max);
                    _bossBreakLabel.text = $"BREAK {rem}/{max} · {chargingBoss.Charging.SkillName}";
                }
                else
                {
                    _bossBreakRoot.SetActive(false);
                }
            }

            // Module 7: Death's Door Vignette + 3-Flame Countdown
            CombatUnitState? ddHero = null;
            for (int i = 0; i < sim.Heroes.Count; i++)
            {
                if (sim.Heroes[i].IsInDeathsDoor)
                {
                    ddHero = sim.Heroes[i];
                    break;
                }
            }
            _hasDeathsDoor = ddHero != null;
            if (_deathsDoorBannerRoot != null && _deathsDoorHeroLabel != null)
            {
                _deathsDoorBannerRoot.SetActive(_hasDeathsDoor);
                if (ddHero != null)
                {
                    int left = Mathf.Clamp(ddHero.DeathCountdown ?? 0, 0, 3);
                    _deathsDoorHeroLabel.text = $"{ddHero.Name} 사경 · 치유/부활로 구출 ({left}T)";
                    for (int p = 0; p < 3; p++)
                    {
                        _deathsDoorFlamePips[p].color = p < left
                            ? new Color(1f, 0.28f, 0.22f, 1f)
                            : new Color(0.22f, 0.14f, 0.16f, 0.65f);
                    }
                }
            }
            if (!_hasDeathsDoor)
            {
                for (int e = 0; e < _deathsDoorEdges.Length; e++)
                {
                    if (_deathsDoorEdges[e] != null) _deathsDoorEdges[e].color = new Color(0.92f, 0.14f, 0.22f, 0f);
                }
            }

            // Hide casualty banner while battle is ongoing
            if (sim.Outcome == BattleOutcome.Ongoing && _casualtyBannerRoot != null)
            {
                _casualtyBannerRoot.SetActive(false);
            }
        }

        private void Update()
        {
            if (_bossIntroRoot != null && _bossIntroRoot.activeSelf)
            {
                _bossIntroTimer -= Time.unscaledDeltaTime;
                if (_bossIntroTimer <= 0f) DismissBossIntro();
            }

            if (_fifoEjectTimer > 0f && _fifoEjectGem != null && _fifoEjectGemImg != null)
            {
                _fifoEjectTimer -= Time.unscaledDeltaTime;
                float u = 1f - Mathf.Clamp01(_fifoEjectTimer / 0.65f);
                var rt = _fifoEjectGem.GetComponent<RectTransform>();
                SetAnchor(rt, 0.375f + u * 0.02f, 0.264f + u * 0.032f, 0.505f + u * 0.02f, 0.300f + u * 0.032f);
                var col = _fifoEjectGemImg.color;
                col.a = 1f - u;
                _fifoEjectGemImg.color = col;
                if (_fifoEjectTimer <= 0f) _fifoEjectGem.SetActive(false);
            }

            if (_hasDeathsDoor)
            {
                float beat = 0.28f + 0.50f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.8f)), 2f);
                for (int i = 0; i < _deathsDoorEdges.Length; i++)
                {
                    if (_deathsDoorEdges[i] != null)
                        _deathsDoorEdges[i].color = new Color(0.92f, 0.14f, 0.22f, beat);
                }
            }

            if (_hasOvercharge)
            {
                float p = 0.55f + 0.35f * Mathf.Sin(Time.unscaledTime * 3.2f);
                for (int i = 0; i < _overchargeEdges.Length; i++)
                {
                    if (_overchargeEdges[i] != null)
                        _overchargeEdges[i].color = new Color(0.68f, 0.24f, 0.96f, p);
                }
            }

            if (_hasEnemyComboWarn && _enemyComboWarnBg != null)
            {
                float p = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 6.0f);
                _enemyComboWarnBg.color = new Color(0.32f * p, 0.06f, 0.12f, 0.95f);
            }
        }

        private void OnDestroy()
        {
            if (_introRt != null)
            {
                _introRt.Release();
                Destroy(_introRt);
                _introRt = null;
            }
        }

        private static string GetWeaponTraitShortLabel(WeaponType wt, int enh)
        {
            string baseTag = wt switch
            {
                WeaponType.Sword => "검: 베기",
                WeaponType.Spear => "창: 파쇄",
                WeaponType.Bow => "활: 급소",
                WeaponType.Gun => "총: 연사",
                WeaponType.Dagger => "단검: 암습",
                WeaponType.Staff => "지팡이: MP-5%",
                _ => "무기"
            };
            return enh > 0 ? $"{baseTag} +{enh}" : baseTag;
        }

        private static string GetWeaponTraitDetail(WeaponType wt, int enh)
        {
            string desc = wt switch
            {
                WeaponType.Sword => "기본타 적중 시 1턴 출혈(HP 8%/T) 부여",
                WeaponType.Spear => "기본타가 적 보호막에 1.5배 피해",
                WeaponType.Bow => "치명타율 +5% · 치명 피해 +5%",
                WeaponType.Gun => "15~45% 확률로 45% ATK 추가 사격",
                WeaponType.Dagger => "SPD 우위 시 최대 +20% 암습 피해",
                WeaponType.Staff => "모든 스킬 MP 소모 -5% 상시 적용",
                _ => "기본 무기"
            };
            return enh > 0 ? $"{desc}\n강화 +{enh}: 고정 피해 +{Mathf.Min(50, enh)}% (최대 50%)" : desc;
        }

        private static string ShortBadgeLabel(FeverBadgeType b) => b switch
        {
            FeverBadgeType.Extra => "EXT",
            FeverBadgeType.Crit => "CRT",
            FeverBadgeType.Guard => "GRD",
            FeverBadgeType.Heal => "HEL",
            FeverBadgeType.Counter => "CTR",
            FeverBadgeType.Assist => "AST",
            FeverBadgeType.Break => "BRK",
            FeverBadgeType.Evade => "EVD",
            _ => "OUT"
        };

        private static Color GetBadgeColor(FeverBadgeType b) => b switch
        {
            FeverBadgeType.Extra => new Color(1f, 0.60f, 0f, 1f),
            FeverBadgeType.Crit => new Color(1f, 0.34f, 0.34f, 1f),
            FeverBadgeType.Guard => new Color(0.24f, 0.92f, 0.52f, 1f),
            FeverBadgeType.Heal => new Color(1f, 0.36f, 0.60f, 1f),
            FeverBadgeType.Counter => new Color(0.80f, 0.58f, 0.86f, 1f),
            FeverBadgeType.Assist => new Color(1f, 0.84f, 0.32f, 1f),
            FeverBadgeType.Break => new Color(0.82f, 0.68f, 0.42f, 1f),
            FeverBadgeType.Evade => new Color(0.45f, 0.86f, 0.96f, 1f),
            _ => Color.white
        };

        private static Image[] CreateEdgeBorder(Transform parent, string prefix, Color color, float thickness)
        {
            var edges = new Image[4];
            var anchors = new (float x0, float y0, float x1, float y1)[]
            {
                (0f, 1f - thickness, 1f, 1f),     // Top
                (0f, 0f, 1f, thickness),          // Bottom
                (0f, 0f, thickness * 1.4f, 1f),   // Left
                (1f - thickness * 1.4f, 0f, 1f, 1f) // Right
            };
            for (int i = 0; i < 4; i++)
            {
                var eg = new GameObject($"{prefix}_{i}", typeof(RectTransform), typeof(Image));
                eg.transform.SetParent(parent, false);
                SetAnchor(eg.GetComponent<RectTransform>(), anchors[i].x0, anchors[i].y0, anchors[i].x1, anchors[i].y1);
                var img = eg.GetComponent<Image>();
                img.color = color;
                img.raycastTarget = false;
                edges[i] = img;
            }
            return edges;
        }

        private static Outline AddOutline(GameObject go, Color color, float dist)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(dist, -dist);
            return o;
        }

        private static TextMeshProUGUI MakeText(Transform parent, string name, string text, float size, TMP_FontAsset? font, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetAnchor(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchFull(RectTransform rt) => SetAnchor(rt, 0f, 0f, 1f, 1f);
    }
}
