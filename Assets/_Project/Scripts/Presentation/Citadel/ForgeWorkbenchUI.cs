#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Equipment;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using LimboTales.Core.UI;
using LimboTales.Data;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Module 10 Diegetic Forge Workbench (540x960 portrait safe layout):
    /// Tab 0: 단조 (120종) — T1..T10 furnace dial + Blacksmith Lv.1..10 rarity chips + 12-item rack
    /// Tab 1: 강화·각성 — +3/+7/+10 keyholes, single 3-color probability arc, Fast toggle, ★1~★3 + 0/3 Protection Shard shield totem
    /// Tab 2: 인챈트·정화 — 37 Prefix (6 weapon-skill highlight) + 32 Suffix rune sockets, Cleanse preserving [★N각성], Corruption Purification 30+5Lv%
    /// Tab 3: 세트·정리 — 10F Boss 3-piece sets [● ● ○], 1-tap AutoEquip & Batch Salvage
    /// </summary>
    public sealed class ForgeWorkbenchUI : MonoBehaviour
    {
        private static Sprite? _whiteSprite;
        private static Sprite WhiteSprite => _whiteSprite != null ? _whiteSprite : (_whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));

        private PrototypeDataBundle? _bundle;
        private EconomySimulator? _econ;
        private SquadManager? _squad;
        private DiegeticTooltipPopoverUI? _tooltip;
        private TMP_FontAsset? _font;
        private Action<string>? _onBanner;
        private Action? _onOpenUpgradeDrawer;
        private Action? _onClosed;

        private int _activeTab;
        private int _selectedTier = 1;
        private int _selectedItemIndex;
        private int _recipePage;
        private bool _fastEnhanceMode;

        private readonly Image[] _tabBgs = new Image[4];
        private TextMeshProUGUI? _headerLvLabel;
        private TextMeshProUGUI? _goldShardLabel;
        private readonly GameObject[] _tabPanels = new GameObject[4];

        // Tab 0: Forge 120
        private TextMeshProUGUI? _tierLabel;
        private TextMeshProUGUI? _rarityRateLabel;
        private readonly TextMeshProUGUI[] _recipeLabels = new TextMeshProUGUI[6];
        private readonly string[] _recipeIds = new string[6];

        // Tab 1: Enhance & Awaken
        private TextMeshProUGUI? _enhItemTitle;
        private TextMeshProUGUI? _enhItemStats;
        private readonly Image[] _keyholeImgs = new Image[3];
        private Image? _barSuccess;
        private Image? _barKeep;
        private Image? _barDrop;
        private TextMeshProUGUI? _probText;
        private TextMeshProUGUI? _fastToggleLabel;
        private readonly Image[] _awakenStars = new Image[3];
        private Image? _shardTotemBg;
        private TextMeshProUGUI? _shardTotemLabel;
        private TextMeshProUGUI? _awakenRateLabel;

        // Tab 2: Enchant & Purify
        private TextMeshProUGUI? _encItemTitle;
        private TextMeshProUGUI? _encPrefixLabel;
        private TextMeshProUGUI? _encSuffixLabel;
        private TextMeshProUGUI? _encStatusLabel;
        private Image? _corruptBorder;
        private TextMeshProUGUI? _purifyLabel;

        // Tab 3: Boss Sets & Utility
        private readonly TextMeshProUGUI[] _setLabels = new TextMeshProUGUI[5];
        private TextMeshProUGUI? _utilitySummary;

        public bool IsOpen => gameObject.activeSelf;
        public int ActiveTab => _activeTab;
        public bool FastEnhanceMode => _fastEnhanceMode;

        public void Initialize(
            PrototypeDataBundle bundle,
            EconomySimulator econ,
            SquadManager squad,
            DiegeticTooltipPopoverUI? tooltip,
            Action<string>? onBanner,
            Action? onOpenUpgradeDrawer,
            Action? onClosed)
        {
            _bundle = bundle;
            _econ = econ;
            _squad = squad;
            _tooltip = tooltip;
            _onBanner = onBanner;
            _onOpenUpgradeDrawer = onOpenUpgradeDrawer;
            _onClosed = onClosed;
            Refresh();
        }

        public static ForgeWorkbenchUI BuildRuntimeUI(Transform canvasRoot, TMP_FontAsset? font)
        {
            var go = new GameObject("ForgeWorkbenchUI", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasRoot, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color32(8, 10, 16, 255);
            var ui = go.AddComponent<ForgeWorkbenchUI>();
            ui._font = font;
            ui.BuildLayout(go.transform);
            go.SetActive(false);
            return ui;
        }

        private void BuildLayout(Transform root)
        {
            // Header
            var hdr = MakeBox(root, "Header", 0.02f, 0.905f, 0.98f, 0.985f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            MakeText(hdr.transform, "Title", "심연의 대장간", 19f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left, 0.03f, 0.45f, 0.48f, 0.94f);
            _headerLvLabel = MakeText(hdr.transform, "Lv", "Lv.1 · 상한 +5", 13f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Left, 0.03f, 0.08f, 0.48f, 0.45f);
            _goldShardLabel = MakeText(hdr.transform, "Gold", "0G · 파편 0/3", 13f, _font, DiegeticDesignTokens.RelicGold, TextAlignmentOptions.Right, 0.40f, 0.50f, 0.72f, 0.92f);

            MakeBtn(hdr.transform, "UpgBtn", "증축", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AetherCyan, 0.73f, 0.16f, 0.85f, 0.84f, () => { Close(); _onOpenUpgradeDrawer?.Invoke(); });
            MakeBtn(hdr.transform, "CloseBtn", "닫기", 13f, _font, new Color32(52, 18, 26, 240), DiegeticDesignTokens.CrimsonDanger, 0.86f, 0.16f, 0.97f, 0.84f, Close);

            // 4 Sub-tabs
            string[] tabTitles = { "단조(120)", "강화·각성", "인챈트·정화", "세트·정리" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                float x0 = 0.02f + i * 0.242f;
                var b = MakeBtn(root, $"Tab_{i}", tabTitles[i], 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, x0, 0.842f, x0 + 0.234f, 0.896f, () => SelectTab(idx));
                _tabBgs[i] = b.GetComponent<Image>();
            }

            // Tab Panels
            BuildTabForge(root);
            BuildTabEnhanceAwaken(root);
            BuildTabEnchantPurify(root);
            BuildTabSetsUtility(root);
        }

        private void BuildTabForge(Transform root)
        {
            var p = MakeBox(root, "TabForge", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            _tabPanels[0] = p;

            // T1..T10 Furnace Dial
            MakeBtn(p.transform, "TierPrev", "<", 16f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.04f, 0.90f, 0.16f, 0.97f, () => { _selectedTier = Math.Max(1, _selectedTier - 1); Refresh(); });
            _tierLabel = MakeText(p.transform, "TierLbl", "용광로 T1 (12종)", 16f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.18f, 0.90f, 0.82f, 0.97f);
            MakeBtn(p.transform, "TierNext", ">", 16f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.84f, 0.90f, 0.96f, 0.97f, () => { _selectedTier = Math.Min(10, _selectedTier + 1); Refresh(); });

            _rarityRateLabel = MakeText(p.transform, "Rates", "등급: 일반 100%", 13f, _font, new Color(0.84f, 0.90f, 0.96f, 1f), TextAlignmentOptions.Center, 0.04f, 0.835f, 0.96f, 0.892f);

            // 2x3 Recipe Rack (2 pages = 12 items per tier)
            for (int i = 0; i < 6; i++)
            {
                int slot = i;
                int col = i % 2;
                int row = i / 2;
                float x0 = 0.03f + col * 0.485f;
                float yTop = 0.81f - row * 0.225f;
                var card = MakeBox(p.transform, $"Recipe_{i}", x0, yTop - 0.205f, x0 + 0.455f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
                _recipeLabels[i] = MakeText(card.transform, "Lbl", "-", 13f, _font, Color.white, TextAlignmentOptions.TopLeft, 0.06f, 0.34f, 0.94f, 0.92f);
                MakeBtn(card.transform, "CraftBtn", "단조", 13f, _font, new Color32(48, 36, 16, 240), DiegeticDesignTokens.BrassHighlight, 0.12f, 0.08f, 0.88f, 0.32f, () => CraftRecipeSlot(slot));
            }

            MakeBtn(p.transform, "PageToggle", "다음 6종 보기 (1/2)", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AetherCyan, 0.22f, 0.03f, 0.78f, 0.10f, () => { _recipePage = (_recipePage + 1) % 2; Refresh(); });
        }

        private void BuildTabEnhanceAwaken(Transform root)
        {
            var p = MakeBox(root, "TabEnhance", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            _tabPanels[1] = p;

            // Item switcher
            MakeBtn(p.transform, "PrevIt", "< 장비", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.04f, 0.90f, 0.22f, 0.97f, () => CycleItem(-1));
            _enhItemTitle = MakeText(p.transform, "ItemTitle", "장비 없음", 16f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.23f, 0.90f, 0.77f, 0.97f);
            MakeBtn(p.transform, "NextIt", "장비 >", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.78f, 0.90f, 0.96f, 0.97f, () => CycleItem(1));

            _enhItemStats = MakeText(p.transform, "ItemStats", "", 13f, _font, Color.white, TextAlignmentOptions.Center, 0.04f, 0.82f, 0.96f, 0.89f);

            // Keyholes: +3 Prefix / +7 Suffix / +10 Awaken
            string[] khNames = { "+3 접두 해금", "+7 접미 해금", "+10 각성 개방" };
            for (int k = 0; k < 3; k++)
            {
                float x0 = 0.04f + k * 0.312f;
                var kh = MakeBox(p.transform, $"Keyhole_{k}", x0, 0.72f, x0 + 0.294f, 0.80f, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
                _keyholeImgs[k] = kh.GetComponent<Image>();
                MakeText(kh.transform, "Lbl", khNames[k], 13f, _font, Color.white, TextAlignmentOptions.Center, 0.04f, 0.1f, 0.96f, 0.9f);
            }

            // Single 3-Color Probability Bar (Success / Keep / Drop)
            var barBg = MakeBox(p.transform, "ProbBarBg", 0.05f, 0.61f, 0.95f, 0.675f, new Color32(18, 22, 32, 255), DiegeticDesignTokens.BrassGold);
            _barSuccess = MakeBarSegment(barBg.transform, "SegOk", DiegeticDesignTokens.EmeraldSuccess, 0f, 0.7f);
            _barKeep = MakeBarSegment(barBg.transform, "SegKeep", DiegeticDesignTokens.AmberWarn, 0.7f, 0.95f);
            _barDrop = MakeBarSegment(barBg.transform, "SegDrop", DiegeticDesignTokens.CrimsonDanger, 0.95f, 1.0f);
            _probText = MakeText(p.transform, "ProbTxt", "성공 100%", 14f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.05f, 0.54f, 0.95f, 0.605f);

            // Fast toggle + Enhance CTA
            var fastBtn = MakeBtn(p.transform, "FastToggle", "고속 연출: OFF", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AetherCyan, 0.05f, 0.44f, 0.42f, 0.52f, () => { _fastEnhanceMode = !_fastEnhanceMode; Refresh(); });
            _fastToggleLabel = fastBtn.GetComponentInChildren<TextMeshProUGUI>();
            MakeBtn(p.transform, "EnhBtn", "강화 실행", 15f, _font, new Color32(28, 72, 46, 244), DiegeticDesignTokens.EmeraldSuccess, 0.45f, 0.44f, 0.95f, 0.52f, ExecuteEnhance);

            // Awakening Stars + Protection Shard 0/3 Shield Totem
            var awkBox = MakeBox(p.transform, "AwakenBox", 0.04f, 0.05f, 0.96f, 0.40f, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.RelicGold);
            MakeText(awkBox.transform, "AwkT", "장비 각성 (★1~★3)", 16f, _font, DiegeticDesignTokens.RelicGold, TextAlignmentOptions.Left, 0.04f, 0.78f, 0.58f, 0.95f);
            for (int s = 0; s < 3; s++)
            {
                var st = MakeBox(awkBox.transform, $"Star_{s}", 0.60f + s * 0.115f, 0.79f, 0.70f + s * 0.115f, 0.93f, new Color32(34, 30, 22, 255), DiegeticDesignTokens.RelicGold);
                _awakenStars[s] = st.GetComponent<Image>();
                MakeText(st.transform, "Lbl", "★", 14f, _font, Color.white, TextAlignmentOptions.Center, 0f, 0f, 1f, 1f);
            }

            _awakenRateLabel = MakeText(awkBox.transform, "AwkRate", "성공 20% · +10 소각 후 ★1 재강화", 13f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.56f, 0.96f, 0.75f);

            var totem = MakeBox(awkBox.transform, "ShardTotem", 0.04f, 0.28f, 0.96f, 0.52f, new Color32(58, 16, 22, 240), DiegeticDesignTokens.CrimsonDanger);
            _shardTotemBg = totem.GetComponent<Image>();
            _shardTotemLabel = MakeText(totem.transform, "Lbl", "파괴 보호 파편 0/3 · 실패 시 장비 파괴 위험", 13f, _font, Color.white, TextAlignmentOptions.Center, 0.03f, 0.08f, 0.97f, 0.92f);

            MakeBtn(awkBox.transform, "AwkBtn", "각성 시도", 15f, _font, new Color32(68, 44, 14, 244), DiegeticDesignTokens.RelicGold, 0.22f, 0.06f, 0.78f, 0.23f, ExecuteAwaken);
        }

        private void BuildTabEnchantPurify(Transform root)
        {
            var p = MakeBox(root, "TabEnchant", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.AbyssCorrupt);
            _tabPanels[2] = p;

            MakeBtn(p.transform, "PrevIt2", "< 장비", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.04f, 0.90f, 0.22f, 0.97f, () => CycleItem(-1));
            _encItemTitle = MakeText(p.transform, "EncTitle", "장비 없음", 16f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.23f, 0.90f, 0.77f, 0.97f);
            MakeBtn(p.transform, "NextIt2", "장비 >", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.78f, 0.90f, 0.96f, 0.97f, () => CycleItem(1));

            // Prefix / Suffix Rune Sockets
            var preBox = MakeBox(p.transform, "PrefixBox", 0.04f, 0.65f, 0.485f, 0.86f, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AetherCyan);
            MakeText(preBox.transform, "H", "접두사 룬 (37종 · 전용 6)", 13f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center, 0.04f, 0.70f, 0.96f, 0.94f);
            _encPrefixLabel = MakeText(preBox.transform, "V", "비어 있음", 13f, _font, Color.white, TextAlignmentOptions.Center, 0.04f, 0.34f, 0.96f, 0.68f);
            MakeBtn(preBox.transform, "ApplyPre", "각인", 13f, _font, new Color32(18, 42, 58, 240), DiegeticDesignTokens.AetherCyan, 0.14f, 0.08f, 0.86f, 0.30f, () => ApplyEnchant(true));

            var sufBox = MakeBox(p.transform, "SuffixBox", 0.515f, 0.65f, 0.96f, 0.86f, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.EmeraldSuccess);
            MakeText(sufBox.transform, "H", "접미사 룬 (32종)", 13f, _font, DiegeticDesignTokens.EmeraldSuccess, TextAlignmentOptions.Center, 0.04f, 0.70f, 0.96f, 0.94f);
            _encSuffixLabel = MakeText(sufBox.transform, "V", "비어 있음", 13f, _font, Color.white, TextAlignmentOptions.Center, 0.04f, 0.34f, 0.96f, 0.68f);
            MakeBtn(sufBox.transform, "ApplySuf", "각인", 13f, _font, new Color32(18, 52, 34, 240), DiegeticDesignTokens.EmeraldSuccess, 0.14f, 0.08f, 0.86f, 0.30f, () => ApplyEnchant(false));

            MakeBtn(p.transform, "CleanseBtn", "인챈트 세척 (50 에테르 · ★각성명 보존)", 13f, _font, new Color32(36, 26, 48, 240), DiegeticDesignTokens.BrassGold, 0.10f, 0.55f, 0.90f, 0.62f, ExecuteCleanseEnchant);

            // Corruption Purification Box
            var corBox = MakeBox(p.transform, "CorruptBox", 0.04f, 0.14f, 0.96f, 0.50f, new Color32(28, 12, 42, 244), DiegeticDesignTokens.AbyssCorrupt);
            _corruptBorder = corBox.GetComponent<Image>();
            MakeText(corBox.transform, "H", "침식 정화 (실패 시 장비 파괴)", 16f, _font, new Color(0.90f, 0.68f, 1f, 1f), TextAlignmentOptions.Center, 0.04f, 0.76f, 0.96f, 0.94f);
            _purifyLabel = MakeText(corBox.transform, "Desc", "정화율 35% · 성공 시 ±30% 영구 재추첨", 14f, _font, Color.white, TextAlignmentOptions.Center, 0.05f, 0.42f, 0.95f, 0.72f);
            MakeBtn(corBox.transform, "PurifyBtn", "침식 정화 실행", 15f, _font, new Color32(68, 20, 96, 244), DiegeticDesignTokens.AbyssCorrupt, 0.20f, 0.12f, 0.80f, 0.32f, ExecutePurify);

            _encStatusLabel = MakeText(p.transform, "Status", "", 13f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.04f, 0.04f, 0.96f, 0.12f);
        }

        private void BuildTabSetsUtility(Transform root)
        {
            var p = MakeBox(root, "TabSets", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.RelicGold);
            _tabPanels[3] = p;

            MakeText(p.transform, "H", "10층 보스 유니크 3피스 세트 (10세트 / 30종)", 15f, _font, DiegeticDesignTokens.RelicGold, TextAlignmentOptions.Center, 0.04f, 0.90f, 0.96f, 0.97f);
            for (int i = 0; i < 5; i++)
            {
                float yTop = 0.88f - i * 0.115f;
                var row = MakeBox(p.transform, $"SetRow_{i}", 0.04f, yTop - 0.10f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
                _setLabels[i] = MakeText(row.transform, "Lbl", "-", 13f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.08f, 0.96f, 0.92f);
            }

            _utilitySummary = MakeText(p.transform, "UtilSum", "", 13f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center, 0.04f, 0.18f, 0.96f, 0.26f);
            MakeBtn(p.transform, "AutoEquip", "선두 영웅 자동 장착", 14f, _font, new Color32(22, 58, 46, 240), DiegeticDesignTokens.EmeraldSuccess, 0.05f, 0.06f, 0.48f, 0.15f, () =>
            {
                if (_squad == null || _squad.Roster.Count == 0) return;
                int c = _squad.AutoEquipHero(_squad.Roster[0].HeroId);
                _onBanner?.Invoke($"자동 장착 완료 ({c}칸)");
                Refresh();
            });
            MakeBtn(p.transform, "BatchSell", "하급 미장착 일괄 판매", 14f, _font, new Color32(62, 34, 16, 240), DiegeticDesignTokens.AmberWarn, 0.52f, 0.06f, 0.95f, 0.15f, () =>
            {
                if (_squad == null || _econ == null) return;
                var rep = _squad.SalvageUnequippedLowTier(_econ, EquipmentRarity.Uncommon);
                _onBanner?.Invoke($"판매 {rep.SalvagedCount}건 (+{rep.GoldEarned}G)");
                Refresh();
            });
        }

        public void Open(int tabIndex = 0)
        {
            _activeTab = Math.Clamp(tabIndex, 0, 3);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            _onClosed?.Invoke();
        }

        private void SelectTab(int idx)
        {
            _activeTab = Math.Clamp(idx, 0, 3);
            Refresh();
        }

        private void CycleItem(int delta)
        {
            if (_squad == null || _squad.Inventory.Count == 0) return;
            _selectedItemIndex = (_selectedItemIndex + delta + _squad.Inventory.Count) % _squad.Inventory.Count;
            Refresh();
        }

        private EquipmentItemDef? GetSelectedItem()
        {
            if (_squad == null || _squad.Inventory.Count == 0) return null;
            _selectedItemIndex = Math.Clamp(_selectedItemIndex, 0, _squad.Inventory.Count - 1);
            return _squad.Inventory[_selectedItemIndex];
        }

        private void CraftRecipeSlot(int slot)
        {
            if (_bundle?.EquipmentCatalog == null || _econ == null || _squad == null) return;
            string rid = _recipeIds[slot];
            if (string.IsNullOrEmpty(rid)) return;
            var all = EquipmentEngine.GetDynamicForgeRecipes(Math.Max(1, _econ.FindBuilding("blacksmith")?.Level ?? 1), _bundle.EquipmentCatalog);
            EquipmentRecipeDef? r = all.Find(x => x.Id == rid);
            if (r == null) return;
            if (_econ.Resources.Gold < r.CostGold)
            {
                _onBanner?.Invoke($"골드 부족 ({r.CostGold}G 필요)");
                return;
            }
            _econ.Resources.Gold -= r.CostGold;
            var item = new EquipmentItemDef
            {
                Id = $"craft_{r.Id}_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                TemplateId = r.Id,
                Name = r.Name,
                BaseName = r.Name,
                Slot = r.Slot,
                WeaponType = r.WeaponType,
                Tier = r.Tier,
                Rarity = r.Rarity,
                BonusHp = r.Hp,
                BonusMp = r.Mp,
                BonusAtk = r.Atk,
                BonusDef = r.Def,
                BonusSpd = r.Spd,
                BonusLuck = r.Luck,
                BonusDefPenetration = r.DefPenetration
            };
            EquipmentEngine.RecalculateStatsCanonical(item, _bundle.EquipmentCatalog);
            _squad.Inventory.Add(item);
            _selectedItemIndex = _squad.Inventory.Count - 1;
            _onBanner?.Invoke($"단조 완료: {item.Name}");
            Refresh();
        }

        private void ExecuteEnhance()
        {
            var item = GetSelectedItem();
            if (item == null || _econ == null) return;
            int forgeLv = Math.Max(1, _econ.FindBuilding("blacksmith")?.Level ?? 1);
            var res = EquipmentEngine.TryEnhanceCanonical(item, _econ, forgeLv, new SystemRandomProvider(), _bundle?.EquipmentCatalog);
            _onBanner?.Invoke(res.Message);
            Refresh();
        }

        private void ExecuteAwaken()
        {
            var item = GetSelectedItem();
            if (item == null || _econ == null || _squad == null) return;
            int forgeLv = Math.Max(1, _econ.FindBuilding("blacksmith")?.Level ?? 1);
            var res = EquipmentEngine.TryAwakenCanonical(item, _econ, _squad, forgeLv, false, new SystemRandomProvider(), _bundle?.EquipmentCatalog);
            _onBanner?.Invoke(res.Message);
            Refresh();
        }

        private void ApplyEnchant(bool isPrefix)
        {
            var item = GetSelectedItem();
            if (item == null || _econ == null || _bundle?.EquipmentCatalog == null) return;
            bool ok = EquipmentEngine.TryEnchant(item, isPrefix, _bundle.EquipmentCatalog, _econ, new SystemRandomProvider());
            if (ok) EquipmentEngine.RecalculateStatsCanonical(item, _bundle.EquipmentCatalog);
            _encStatusLabel!.text = ok ? $"{(isPrefix ? "접두사" : "접미사")} 각인 완료" : "재료 또는 슬롯 부족";
            Refresh();
        }

        private void ExecuteCleanseEnchant()
        {
            var item = GetSelectedItem();
            if (item == null || _econ == null) return;
            bool ok = EquipmentEngine.TryCleanseEnchant(item, _econ, _bundle?.EquipmentCatalog);
            _encStatusLabel!.text = ok ? $"세척 완료: {EquipmentEngine.BuildEquipmentDisplayName(item)}" : "에테르 50 부족";
            Refresh();
        }

        private void ExecutePurify()
        {
            var item = GetSelectedItem();
            if (item == null || _econ == null || _squad == null) return;
            int forgeLv = Math.Max(1, _econ.FindBuilding("blacksmith")?.Level ?? 1);
            var res = EquipmentEngine.TryPurifyCanonical(item, _econ, _squad, forgeLv, new SystemRandomProvider(), _bundle?.EquipmentCatalog);
            _encStatusLabel!.text = res.Message;
            Refresh();
        }

        public void Refresh()
        {
            int forgeLv = Math.Max(1, _econ?.FindBuilding("blacksmith")?.Level ?? 1);
            int maxEnh = EquipmentEngine.GetForgeMaxEnhanceLevel(forgeLv);
            if (_headerLvLabel != null) _headerLvLabel.text = $"Lv.{forgeLv} · 강화 상한 +{maxEnh}";
            if (_goldShardLabel != null) _goldShardLabel.text = $"{_econ?.Resources.Gold ?? 0:N0}G · 파편 {_squad?.AwakeningProtectionShards ?? 0}/3";

            for (int i = 0; i < 4; i++)
            {
                _tabPanels[i].SetActive(i == _activeTab);
                _tabBgs[i].color = i == _activeTab ? new Color32(58, 44, 20, 248) : DiegeticDesignTokens.SlateCard;
            }

            // Tab 0
            if (_tierLabel != null) _tierLabel.text = $"용광로 T{_selectedTier} (12종)";
            var rr = EquipmentEngine.GetForgeRarityRates(forgeLv);
            if (_rarityRateLabel != null)
            {
                _rarityRateLabel.text = $"일반 {rr.CommonPct}% · 희귀 {rr.RarePct}% · 영웅 {rr.EpicPct}% · 전설 {rr.LegendaryPct}%";
            }
            if (_bundle?.EquipmentCatalog != null)
            {
                var recipes = EquipmentEngine.GetDynamicForgeRecipes(forgeLv, _bundle.EquipmentCatalog).FindAll(r => r.Tier == _selectedTier);
                int offset = _recipePage * 6;
                for (int i = 0; i < 6; i++)
                {
                    int idx = offset + i;
                    if (idx < recipes.Count)
                    {
                        var r = recipes[idx];
                        _recipeIds[i] = r.Id;
                        _recipeLabels[i].text = $"{r.Name}\nATK+{r.Atk} DEF+{r.Def} HP+{r.Hp}\n{r.CostGold:N0}G";
                    }
                    else
                    {
                        _recipeIds[i] = string.Empty;
                        _recipeLabels[i].text = "-";
                    }
                }
            }

            // Tab 1
            var item = GetSelectedItem();
            if (item != null)
            {
                if (_enhItemTitle != null) _enhItemTitle.text = $"{EquipmentEngine.BuildEquipmentDisplayName(item)} +{item.EnhanceLevel}";
                if (_enhItemStats != null) _enhItemStats.text = $"ATK+{item.BonusAtk}  DEF+{item.BonusDef}  HP+{item.BonusHp}  MP+{item.BonusMp}";
                _keyholeImgs[0].color = item.EnhanceLevel >= 3 ? new Color32(24, 68, 84, 244) : DiegeticDesignTokens.SlateCard;
                _keyholeImgs[1].color = item.EnhanceLevel >= 7 ? new Color32(24, 72, 46, 244) : DiegeticDesignTokens.SlateCard;
                _keyholeImgs[2].color = item.EnhanceLevel >= 10 ? new Color32(78, 56, 16, 244) : DiegeticDesignTokens.SlateCard;

                var rate = EquipmentEngine.GetEnhanceRateInfo(item.EnhanceLevel);
                float ok = Mathf.Clamp01(rate.SuccessPct / 100f);
                float kp = Mathf.Clamp01(rate.KeepPct / 100f);
                SetAnchor(_barSuccess!.rectTransform, 0f, 0f, ok, 1f);
                SetAnchor(_barKeep!.rectTransform, ok, 0f, ok + kp, 1f);
                SetAnchor(_barDrop!.rectTransform, ok + kp, 0f, 1f, 1f);
                if (_probText != null) _probText.text = SsotTooltipFormatter.FormatEnhanceRates(item.EnhanceLevel);
                if (_fastToggleLabel != null) _fastToggleLabel.text = _fastEnhanceMode ? "고속 연출: ON" : "고속 연출: OFF";

                for (int s = 0; s < 3; s++)
                {
                    _awakenStars[s].color = s < item.AwakeningLevel ? DiegeticDesignTokens.RelicGold : new Color32(34, 30, 22, 255);
                }
                int shards = _squad?.AwakeningProtectionShards ?? 0;
                if (_awakenRateLabel != null) _awakenRateLabel.text = SsotTooltipFormatter.FormatAwakenTooltip(item.AwakeningLevel, shards, false);
                bool prot = shards >= EquipmentEngine.AwakeningShardCost;
                if (_shardTotemBg != null) _shardTotemBg.color = prot ? new Color32(18, 62, 38, 244) : new Color32(62, 16, 22, 244);
                if (_shardTotemLabel != null) _shardTotemLabel.text = prot ? $"파괴 보호 파편 {shards}/3 · 장비 보호 활성" : $"파괴 보호 파편 {shards}/3 · 실패 시 파괴 위험";

                // Tab 2
                if (_encItemTitle != null) _encItemTitle.text = EquipmentEngine.BuildEquipmentDisplayName(item);
                bool isSkillPre = EquipmentEngine.IsWeaponSkillPrefix(item.PrefixEnchantId, _bundle?.EquipmentCatalog);
                if (_encPrefixLabel != null)
                {
                    _encPrefixLabel.text = string.IsNullOrEmpty(item.PrefixEnchantId)
                        ? "비어 있음"
                        : $"{EquipmentEngine.GetPrefixWeaponSkillName(item.PrefixEnchantId, _bundle?.EquipmentCatalog)}{(isSkillPre ? "\n[전용스킬]" : string.Empty)}";
                }
                if (_encSuffixLabel != null)
                {
                    string suf = string.IsNullOrEmpty(item.SuffixEnchantId) ? "비어 있음" : item.SuffixEnchantId;
                    _encSuffixLabel.text = suf;
                }
                int pRate = EquipmentEngine.GetPurifySuccessRatePct(forgeLv);
                if (_purifyLabel != null)
                {
                    _purifyLabel.text = item.IsCorrupted || item.IsCursed
                        ? $"침식 활성 · 정화율 {pRate}% · ±30% 영구 재추첨"
                        : $"정화 상태 ({item.PurifyStatMultiplier:P0}) · 대장간 정화율 {pRate}%";
                }
                if (_corruptBorder != null)
                {
                    _corruptBorder.color = item.IsCorrupted ? new Color32(48, 14, 72, 246) : new Color32(22, 18, 30, 240);
                }
            }

            // Tab 3: Boss Sets
            if (_bundle?.EquipmentCatalog != null)
            {
                int rowIdx = 0;
                foreach (var kv in _bundle.EquipmentCatalog.BossSets)
                {
                    if (rowIdx >= _setLabels.Length) break;
                    var s = kv.Value;
                    _setLabels[rowIdx].text = $"{s.Floor}F {s.SetName} · [● ○ ○] · {s.BonusName}";
                    rowIdx++;
                }
            }
            if (_utilitySummary != null)
            {
                _utilitySummary.text = $"보유 장비 {_squad?.Inventory.Count ?? 0}점 · 미장착 하급 일괄 판매 가능";
            }
        }

        private static Image MakeBarSegment(Transform parent, string name, Color color, float x0, float x1)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SetAnchor(go.GetComponent<RectTransform>(), x0, 0f, x1, 1f);
            var img = go.GetComponent<Image>();
            img.sprite = WhiteSprite;
            img.color = color;
            return img;
        }

        private static GameObject MakeBox(Transform parent, string name, float x0, float y0, float x1, float y1, Color bg, Color border)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SetAnchor(go.GetComponent<RectTransform>(), x0, y0, x1, y1);
            go.GetComponent<Image>().color = bg;
            var o = go.AddComponent<Outline>();
            o.effectColor = border;
            o.effectDistance = new Vector2(1.2f, -1.2f);
            return go;
        }

        private static Button MakeBtn(Transform parent, string name, string text, float size, TMP_FontAsset? font, Color bg, Color border, float x0, float y0, float x1, float y1, Action onClick)
        {
            var go = MakeBox(parent, name, x0, y0, x1, y1, bg, border);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick());
            MakeText(go.transform, "Lbl", text, size, font, Color.white, TextAlignmentOptions.Center, 0.04f, 0.04f, 0.96f, 0.96f);
            return btn;
        }

        private static TextMeshProUGUI MakeText(Transform parent, string name, string text, float size, TMP_FontAsset? font, Color color, TextAlignmentOptions align, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            SetAnchor(go.GetComponent<RectTransform>(), x0, y0, x1, y1);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = Mathf.Max(size, 18f) * 1.15f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 14f;
            tmp.fontSizeMax = Mathf.Max(size, 18f) * 1.25f;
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
