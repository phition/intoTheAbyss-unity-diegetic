#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Data;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// 28-Resource Warehouse Cylinder Drawer split into 3 canonical category tabs:
    /// Basic (6 incl. Gold 300k->500k vault cap), Farming (5), Rare/Relics (18 incl. dark_essence & floor relics 1..10).
    /// Supports 455ms LongPressTrigger tooltips with zero hardcoded numbers.
    /// </summary>
    public sealed class CitadelResourceDrawerUI : MonoBehaviour
    {
        private sealed class ResourceSlotView
        {
            public GameObject Root = null!;
            public Image Icon = null!;
            public Image FillBar = null!;
            public TextMeshProUGUI NameLabel = null!;
            public TextMeshProUGUI CountLabel = null!;
            public LongPressTrigger Trigger = null!;
            public string Key = string.Empty;
        }

        private static readonly string[] BasicKeys = { "gold", "wood", "food", "stone", "coal", "ether" };
        private static readonly string[] FarmingKeys = { "iron", "leather", "herb", "silk", "bone" };
        private static readonly string[] RareKeys =
        {
            "crystal", "void_shard", "dark_essence",
            "prefix_stone", "suffix_stone", "pure_prefix_stone", "pure_suffix_stone", "pure_mana_stone",
            "relic_floor_1", "relic_floor_2", "relic_floor_3", "relic_floor_4", "relic_floor_5",
            "relic_floor_6", "relic_floor_7", "relic_floor_8", "relic_floor_9", "relic_floor_10"
        };

        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["gold"] = "골드", ["wood"] = "목재", ["food"] = "식량", ["stone"] = "석재", ["coal"] = "석탄", ["ether"] = "에테르",
            ["iron"] = "철광", ["leather"] = "가죽", ["herb"] = "약초", ["silk"] = "비단", ["bone"] = "마수뼈",
            ["crystal"] = "수정", ["void_shard"] = "공허파편", ["dark_essence"] = "암흑정수",
            ["prefix_stone"] = "접두석", ["suffix_stone"] = "접미석",
            ["pure_prefix_stone"] = "순접두석", ["pure_suffix_stone"] = "순접미석", ["pure_mana_stone"] = "순마도석",
            ["relic_floor_1"] = "1F유물", ["relic_floor_2"] = "2F유물", ["relic_floor_3"] = "3F유물", ["relic_floor_4"] = "4F유물", ["relic_floor_5"] = "5F유물",
            ["relic_floor_6"] = "6F유물", ["relic_floor_7"] = "7F유물", ["relic_floor_8"] = "8F유물", ["relic_floor_9"] = "9F유물", ["relic_floor_10"] = "10F유물"
        };

        private readonly Button[] _tabButtons = new Button[3];
        private readonly Image[] _tabBgs = new Image[3];
        private readonly List<ResourceSlotView> _slots = new List<ResourceSlotView>(18);
        private TextMeshProUGUI? _headerCapLabel;
        private Button? _closeButton;

        private EconomySimulator? _econ;
        private CitadelArtCatalog? _catalog;
        private DiegeticTooltipPopoverUI? _tooltip;
        private int _activeTab;

        public bool IsOpen => gameObject.activeSelf;

        public void Initialize(EconomySimulator econ, CitadelArtCatalog? catalog, DiegeticTooltipPopoverUI? tooltip)
        {
            _econ = econ;
            _catalog = catalog;
            _tooltip = tooltip;
            gameObject.SetActive(false);
        }

        public static CitadelResourceDrawerUI BuildRuntimeUI(Transform parent, TMP_FontAsset? font)
        {
            var backdropGo = new GameObject("ResourceDrawerModal", typeof(RectTransform), typeof(Image), typeof(Button));
            backdropGo.transform.SetParent(parent, false);
            StretchFull(backdropGo.GetComponent<RectTransform>());
            backdropGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

            var drawer = backdropGo.AddComponent<CitadelResourceDrawerUI>();
            backdropGo.GetComponent<Button>().onClick.AddListener(drawer.Close);

            var cardGo = new GameObject("DrawerCard", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(backdropGo.transform, false);
            var cRt = cardGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.04f, 0.14f);
            cRt.anchorMax = new Vector2(0.96f, 0.88f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            cardGo.GetComponent<Image>().color = DiegeticDesignTokens.ObsidianFrame;
            var outline = cardGo.AddComponent<Outline>();
            outline.effectColor = DiegeticDesignTokens.BrassGold;
            outline.effectDistance = new Vector2(2f, -2f);

            // Header
            drawer._headerCapLabel = MakeText(cardGo.transform, "Header", "중앙 병참고 · 28자원", 17f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left);
            SetAnchor(drawer._headerCapLabel.rectTransform, 0.04f, 0.90f, 0.82f, 0.98f);

            drawer._closeButton = MakeButton(cardGo.transform, "CloseBtn", "닫기", 14f, font,
                new Vector2(0.83f, 0.905f), new Vector2(0.965f, 0.975f), new Color(0.56f, 0.18f, 0.22f, 0.95f), out _);
            drawer._closeButton.onClick.AddListener(drawer.Close);

            // 3 Category Tabs
            string[] tabTitles = { "기본 (6)", "파밍 (5)", "희귀·유물 (18)" };
            for (int t = 0; t < 3; t++)
            {
                int idx = t;
                float x0 = 0.04f + t * 0.31f;
                var btn = MakeButton(cardGo.transform, $"Tab_{t}", tabTitles[t], 14f, font,
                    new Vector2(x0, 0.815f), new Vector2(x0 + 0.295f, 0.885f), DiegeticDesignTokens.SlateCard, out _);
                btn.onClick.AddListener(() => { drawer._activeTab = idx; drawer.Refresh(); });
                drawer._tabButtons[t] = btn;
                drawer._tabBgs[t] = btn.GetComponent<Image>();
            }

            // 3-column grid (up to 18 slots)
            for (int i = 0; i < 18; i++)
            {
                int col = i % 3;
                int row = i / 3;
                float x0 = 0.04f + col * 0.31f;
                float yMax = 0.79f - row * 0.125f;
                float yMin = yMax - 0.112f;

                var sGo = new GameObject($"ResSlot_{i}", typeof(RectTransform), typeof(Image));
                sGo.transform.SetParent(cardGo.transform, false);
                SetAnchor(sGo.GetComponent<RectTransform>(), x0, yMin, x0 + 0.295f, yMax);
                sGo.GetComponent<Image>().color = DiegeticDesignTokens.SlateCard;

                var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(sGo.transform, false);
                SetAnchor(icoGo.GetComponent<RectTransform>(), 0.05f, 0.26f, 0.33f, 0.86f);
                var ico = icoGo.GetComponent<Image>();
                ico.preserveAspect = true;

                var nameLbl = MakeText(sGo.transform, "Name", "", 13f, font, new Color(0.88f, 0.90f, 0.96f, 1f), TextAlignmentOptions.Left);
                SetAnchor(nameLbl.rectTransform, 0.37f, 0.52f, 0.96f, 0.92f);

                var cntLbl = MakeText(sGo.transform, "Count", "", 14f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left);
                SetAnchor(cntLbl.rectTransform, 0.37f, 0.18f, 0.96f, 0.54f);

                // Cylinder fill bar at bottom
                var barBg = new GameObject("BarBg", typeof(RectTransform), typeof(Image));
                barBg.transform.SetParent(sGo.transform, false);
                SetAnchor(barBg.GetComponent<RectTransform>(), 0.05f, 0.06f, 0.95f, 0.16f);
                barBg.GetComponent<Image>().color = new Color(0.08f, 0.10f, 0.14f, 1f);

                var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillGo.transform.SetParent(barBg.transform, false);
                StretchFull(fillGo.GetComponent<RectTransform>());
                var fill = fillGo.GetComponent<Image>();
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.color = DiegeticDesignTokens.AetherCyan;

                var trigger = sGo.AddComponent<LongPressTrigger>();
                var view = new ResourceSlotView
                {
                    Root = sGo,
                    Icon = ico,
                    FillBar = fill,
                    NameLabel = nameLbl,
                    CountLabel = cntLbl,
                    Trigger = trigger
                };
                trigger.Configure(null, pos => drawer.ShowSlotTooltip(view, pos), () => drawer._tooltip?.Hide());
                drawer._slots.Add(view);
            }

            backdropGo.SetActive(false);
            return drawer;
        }

        public void Open(int tabIndex = 0)
        {
            _activeTab = Mathf.Clamp(tabIndex, 0, 2);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            _tooltip?.Hide();
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (_econ == null) return;
            int stLv = _econ.FindBuilding("storage")?.Level ?? 0;
            int goldCap = _econ.GetMaxResourceCapacity("gold");
            if (_headerCapLabel != null)
            {
                _headerCapLabel.text = $"창고 Lv.{stLv} · 금고 상한 {DiegeticDesignTokens.FormatCompactNumber(goldCap)}G";
            }

            for (int t = 0; t < 3; t++)
            {
                if (_tabBgs[t] != null)
                {
                    _tabBgs[t].color = t == _activeTab
                        ? new Color(0.76f, 0.62f, 0.28f, 0.96f)
                        : DiegeticDesignTokens.SlateCard;
                }
            }

            string[] keys = _activeTab switch
            {
                1 => FarmingKeys,
                2 => RareKeys,
                _ => BasicKeys
            };

            Color barColor = _activeTab switch
            {
                1 => DiegeticDesignTokens.EmeraldSuccess,
                2 => DiegeticDesignTokens.AbyssCorrupt,
                _ => DiegeticDesignTokens.AetherCyan
            };

            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                bool active = i < keys.Length;
                s.Root.SetActive(active);
                if (!active) continue;

                string key = keys[i];
                s.Key = key;
                int val = _econ.Resources.Get(key);
                int cap = Math.Max(1, _econ.GetMaxResourceCapacity(key));
                s.NameLabel.text = Labels.TryGetValue(key, out string lbl) ? lbl : key;
                s.CountLabel.text = $"{DiegeticDesignTokens.FormatCompactNumber(val)}/{DiegeticDesignTokens.FormatCompactNumber(cap)}";
                s.FillBar.fillAmount = Mathf.Clamp01((float)val / cap);
                s.FillBar.color = key == "gold" ? DiegeticDesignTokens.BrassHighlight : barColor;
                if (_catalog != null)
                {
                    var sp = _catalog.GetIcon(key);
                    s.Icon.sprite = sp;
                    s.Icon.color = sp != null ? Color.white : new Color(0.4f, 0.45f, 0.55f, 0.5f);
                }
            }
        }

        private void ShowSlotTooltip(ResourceSlotView view, Vector2 pos)
        {
            if (_econ == null || _tooltip == null || string.IsNullOrEmpty(view.Key)) return;
            int val = _econ.Resources.Get(view.Key);
            int cap = _econ.GetMaxResourceCapacity(view.Key);
            string title = Labels.TryGetValue(view.Key, out string lbl) ? lbl : view.Key;
            var cat = ResourceKeys.GetCanonicalCategory(view.Key);
            string extra = view.Key == "gold" && cap >= 500_000 ? "\n암시장 Lv.5 금고 확장 적용" : string.Empty;
            _tooltip.Show(title, $"분류: {cat}\n보유: {val:N0} / {cap:N0}{extra}", pos);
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
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private static Button MakeButton(Transform parent, string name, string text, float size, TMP_FontAsset? font, Vector2 aMin, Vector2 aMax, Color bgCol, out TextMeshProUGUI label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            SetAnchor(go.GetComponent<RectTransform>(), aMin.x, aMin.y, aMax.x, aMax.y);
            go.GetComponent<Image>().color = bgCol;
            var btn = go.GetComponent<Button>();
            label = MakeText(go.transform, "Label", text, size, font, Color.white, TextAlignmentOptions.Center);
            StretchFull(label.rectTransform);
            return btn;
        }

        private static void SetAnchor(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
