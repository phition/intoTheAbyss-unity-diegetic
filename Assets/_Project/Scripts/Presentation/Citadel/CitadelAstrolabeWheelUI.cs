#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Progression;
using LimboTales.Core.Squad;
using LimboTales.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Recommendation D Astrolabe Quick Shuttle Wheel:
    /// Physics-driven brass wheel with flick inertia, 5 orbital cards, live
    /// facility preview portal, exterior ambient sync, and 3 saved favorite pins.
    /// </summary>
    public sealed class CitadelAstrolabeWheelUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const string ShortcutPrefsKey = "limbo_astrolabe_shortcuts_v1";

        [Serializable]
        public sealed class WheelEntryDef
        {
            public string key = string.Empty;
            public string title = string.Empty;
            public string subtitle = string.Empty;
            public string bgKey = string.Empty;
            public string iconKey = string.Empty;
            public Color themeColor = Color.white;
        }

        [Serializable]
        public sealed class OrbitalSlotView
        {
            public RectTransform? root;
            public Button? button;
            public Image? frameImage;
            public Image? fillImage;
            public Image? iconImage;
            public TextMeshProUGUI? titleLabel;
            public TextMeshProUGUI? statusLabel;
        }

        private static readonly WheelEntryDef[] Entries =
        {
            new WheelEntryDef { key = "tavern", title = "방랑자의 라운지", subtitle = "6등급 가중 용병 계약 영입", bgKey = "menu_tavern", iconKey = "tavern", themeColor = new Color(1.00f, 0.72f, 0.28f, 1f) },
            new WheelEntryDef { key = "blacksmith", title = "심연의 병기창", subtitle = "장비 단조 42종 · 각성 · 정화", bgKey = "menu_forge", iconKey = "blacksmith", themeColor = new Color(1.00f, 0.54f, 0.22f, 1f) },
            new WheelEntryDef { key = "alchemy", title = "에테르 연금 공방", subtitle = "비전 강화 Lv.10 · 44종 연성", bgKey = "menu_alchemy", iconKey = "alchemy", themeColor = new Color(0.24f, 0.88f, 0.96f, 1f) },
            new WheelEntryDef { key = "infirmary", title = "생체 복원 병동", subtitle = "부상 치료 · 트라우마 정화", bgKey = "menu_infirmary", iconKey = "infirmary", themeColor = new Color(0.36f, 0.94f, 0.64f, 1f) },
            new WheelEntryDef { key = "market", title = "황혼의 암시장", subtitle = "28종 희귀 물자 시세 거래", bgKey = "menu_market", iconKey = "market", themeColor = new Color(0.76f, 0.56f, 0.98f, 1f) },
            new WheelEntryDef { key = "production", title = "생산 · 중앙 병참고", subtitle = "벌채 · 광맥 · 정제 · 창고", bgKey = "menu_storage", iconKey = "storage", themeColor = new Color(0.52f, 0.90f, 0.58f, 1f) },
            new WheelEntryDef { key = "barracks", title = "원정단 병영", subtitle = "3인 진형 편성 · 장비 장착", bgKey = "menu_barracks", iconKey = "arena", themeColor = new Color(0.88f, 0.72f, 0.36f, 1f) },
            new WheelEntryDef { key = "sanctuary", title = "영혼의 제단", subtitle = "클래스 승격 · 초월 각성", bgKey = "menu_sanctuary", iconKey = "sanctuary", themeColor = new Color(0.86f, 0.48f, 0.96f, 1f) },
            new WheelEntryDef { key = "cemetery", title = "성채 묘지", subtitle = "영령 추모 3잠금 · 에테르 공양", bgKey = "menu_cemetery", iconKey = "bone", themeColor = new Color(0.46f, 0.84f, 0.98f, 1f) },
            new WheelEntryDef { key = "quests", title = "지휘관 작전실", subtitle = "에픽 2분기 · 심연 층 정화", bgKey = "menu_quests", iconKey = "quests", themeColor = new Color(1.00f, 0.84f, 0.32f, 1f) },
            new WheelEntryDef { key = "codex", title = "심연의 백과 · 도감", subtitle = "81종 유물 봉안 · 영구 버프", bgKey = "menu_codex", iconKey = "codex", themeColor = new Color(0.66f, 0.86f, 1.00f, 1f) },
        };

        [Header("Featured Preview Portal")]
        [SerializeField] private Image? previewBgImage;
        [SerializeField] private Image? previewIconImage;
        [SerializeField] private Image? previewFrameBorder;
        [SerializeField] private TextMeshProUGUI? previewTitleLabel;
        [SerializeField] private TextMeshProUGUI? previewSubLabel;
        [SerializeField] private TextMeshProUGUI? previewStatusLabel;
        [SerializeField] private Button? enterFacilityButton;
        [SerializeField] private Button? pinFavoriteButton;
        [SerializeField] private Button? closeButton;

        [Header("Orbital Wheel Controls (5 Visible Slots: -2..+2)")]
        [SerializeField] private OrbitalSlotView[] orbitalSlots = new OrbitalSlotView[5];
        [SerializeField] private Button? stepPrevButton;
        [SerializeField] private Button? stepNextButton;

        [Header("3 Customizable Favorite Shortcut Slots")]
        [SerializeField] private Button[] favoriteButtons = new Button[3];
        [SerializeField] private Image[] favoriteIcons = new Image[3];
        [SerializeField] private TextMeshProUGUI[] favoriteLabels = new TextMeshProUGUI[3];

        private readonly string[] _favoriteKeys = { "barracks", "blacksmith", "infirmary" };
        private readonly Vector2[] _orbitalBaseAnchors = new Vector2[5];

        private CitadelArtCatalog? _catalog;
        private EconomySimulator? _econ;
        private SquadManager? _squad;
        private QuestManager? _quests;
        private CodexManager? _codex;
        private Action<string, Color>? _onFocusChanged;
        private Action<string>? _onSelectFacility;
        private Action? _onClosed;

        private float _wheelPos;
        private float _targetWheelPos;
        private float _velocity;
        private bool _dragging;
        private bool _inertia;
        private float _lastDragY;
        private int _activeIndex;
        private int _nextFavoriteReplaceIdx;

        public bool IsOpen => gameObject.activeSelf;
        public string FocusedKey => Entries[_activeIndex].key;

        public void Initialize(
            CitadelArtCatalog? catalog,
            EconomySimulator econ,
            SquadManager squad,
            QuestManager? quests,
            CodexManager? codex,
            Action<string, Color> onFocusChanged,
            Action<string> onSelectFacility,
            Action onClosed)
        {
            _catalog = catalog;
            _econ = econ;
            _squad = squad;
            _quests = quests;
            _codex = codex;
            _onFocusChanged = onFocusChanged;
            _onSelectFacility = onSelectFacility;
            _onClosed = onClosed;

            LoadFavoriteShortcuts();
            WireListeners();
            gameObject.SetActive(false);
        }

        public void AssignUiReferences(
            Image prevBg, Image prevIcon, Image prevBorder,
            TextMeshProUGUI prevTitle, TextMeshProUGUI prevSub, TextMeshProUGUI prevStatus,
            Button enterBtn, Button pinFavBtn, Button clsBtn,
            OrbitalSlotView[] slots, Button stepPrev, Button stepNext,
            Button[] favBtns, Image[] favIcons, TextMeshProUGUI[] favLbls)
        {
            previewBgImage = prevBg;
            previewIconImage = prevIcon;
            previewFrameBorder = prevBorder;
            previewTitleLabel = prevTitle;
            previewSubLabel = prevSub;
            previewStatusLabel = prevStatus;
            enterFacilityButton = enterBtn;
            pinFavoriteButton = pinFavBtn;
            closeButton = clsBtn;
            orbitalSlots = slots;
            stepPrevButton = stepPrev;
            stepNextButton = stepNext;
            favoriteButtons = favBtns;
            favoriteIcons = favIcons;
            favoriteLabels = favLbls;

            for (int i = 0; i < orbitalSlots.Length && i < 5; i++)
            {
                if (orbitalSlots[i].root != null)
                {
                    _orbitalBaseAnchors[i] = orbitalSlots[i].root!.anchoredPosition;
                }
            }
        }

        public void Open(string? initialKey = null)
        {
            if (!string.IsNullOrEmpty(initialKey))
            {
                int found = FindEntryIndex(initialKey!);
                if (found >= 0) _activeIndex = found;
            }
            _wheelPos = _activeIndex;
            _targetWheelPos = _activeIndex;
            _velocity = 0f;
            _inertia = false;
            _dragging = false;

            gameObject.SetActive(true);
            RefreshAllViews();
            NotifyFocus();
        }

        public void SnapImmediate(string key)
        {
            int idx = FindEntryIndex(key);
            if (idx < 0) return;
            _activeIndex = idx;
            _wheelPos = idx;
            _targetWheelPos = idx;
            _velocity = 0f;
            _inertia = false;
            RefreshAllViews();
            NotifyFocus();
        }

        public void Close()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            _onClosed?.Invoke();
        }

        public void Step(int delta)
        {
            _inertia = false;
            _velocity = 0f;
            _targetWheelPos = Mathf.Round(_wheelPos) + delta;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _dragging = true;
            _inertia = false;
            _velocity = 0f;
            _lastDragY = eventData.position.y;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            float dy = eventData.position.y - _lastDragY;
            _lastDragY = eventData.position.y;
            float step = dy * 0.011f;
            _wheelPos += step;
            _targetWheelPos = _wheelPos;
            _velocity = step;
            SyncActiveIndexAndVisuals();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _dragging = false;
            if (Mathf.Abs(_velocity) > 0.03f)
            {
                _inertia = true;
            }
            else
            {
                _targetWheelPos = Mathf.Round(_wheelPos);
            }
        }

        private void Update()
        {
            if (_dragging) return;

            if (_inertia)
            {
                _wheelPos += _velocity * (Time.unscaledDeltaTime * 60f);
                _velocity *= Mathf.Pow(0.90f, Time.unscaledDeltaTime * 60f);
                if (Mathf.Abs(_velocity) < 0.008f)
                {
                    _inertia = false;
                    _velocity = 0f;
                    _targetWheelPos = Mathf.Round(_wheelPos);
                }
                SyncActiveIndexAndVisuals();
            }
            else
            {
                float diff = _targetWheelPos - _wheelPos;
                if (Mathf.Abs(diff) > 0.001f)
                {
                    _wheelPos = Mathf.Lerp(_wheelPos, _targetWheelPos, Mathf.Clamp01(Time.unscaledDeltaTime * 11f));
                    SyncActiveIndexAndVisuals();
                }
            }
        }

        private void SyncActiveIndexAndVisuals()
        {
            int nextIdx = WrapIndex(Mathf.RoundToInt(_wheelPos));
            bool changed = nextIdx != _activeIndex;
            _activeIndex = nextIdx;
            RefreshOrbitalSlots();
            if (changed)
            {
                RefreshPreviewCard();
                NotifyFocus();
            }
        }

        private void RefreshAllViews()
        {
            RefreshPreviewCard();
            RefreshOrbitalSlots();
            RefreshFavorites();
        }

        private void RefreshPreviewCard()
        {
            var e = Entries[_activeIndex];
            if (_catalog != null)
            {
                if (previewBgImage != null)
                {
                    var bg = _catalog.GetInterior(e.bgKey) ?? _catalog.exteriorStillSprite;
                    if (bg != null) { previewBgImage.sprite = bg; previewBgImage.color = Color.white; }
                }
                if (previewIconImage != null)
                {
                    var ico = _catalog.GetIcon(e.iconKey) ?? _catalog.GetIcon("quests");
                    if (ico != null) { previewIconImage.sprite = ico; previewIconImage.color = Color.white; }
                }
            }

            if (previewFrameBorder != null) previewFrameBorder.color = e.themeColor;
            if (previewTitleLabel != null)
            {
                previewTitleLabel.text = e.title;
                previewTitleLabel.color = Color.Lerp(Color.white, e.themeColor, 0.35f);
            }
            if (previewSubLabel != null) previewSubLabel.text = e.subtitle;
            if (previewStatusLabel != null) previewStatusLabel.text = BuildStatusBadge(e.key);
        }

        private void RefreshOrbitalSlots()
        {
            int centerInt = Mathf.RoundToInt(_wheelPos);
            float frac = _wheelPos - centerInt;

            for (int slot = 0; slot < orbitalSlots.Length && slot < 5; slot++)
            {
                int rel = slot - 2; // -2, -1, 0, +1, +2
                int entryIdx = WrapIndex(centerInt + rel);
                var e = Entries[entryIdx];
                var view = orbitalSlots[slot];

                float dist = Mathf.Abs(rel - frac);
                float scale = Mathf.Clamp(1.08f - dist * 0.14f, 0.74f, 1.08f);
                float arcOffsetX = Mathf.Pow(dist, 1.4f) * 14f;

                if (view.root != null)
                {
                    view.root.localScale = new Vector3(scale, scale, 1f);
                    view.root.anchoredPosition = _orbitalBaseAnchors[slot] + new Vector2(arcOffsetX, -frac * 26f);
                }

                bool isCenter = rel == 0;
                if (view.frameImage != null)
                {
                    view.frameImage.color = isCenter
                        ? e.themeColor
                        : new Color(0.45f, 0.42f, 0.38f, Mathf.Clamp(0.95f - dist * 0.25f, 0.4f, 0.95f));
                }
                if (view.fillImage != null)
                {
                    view.fillImage.color = isCenter
                        ? Color.white
                        : new Color(0.80f, 0.82f, 0.92f, 0.96f);
                }
                if (view.iconImage != null && _catalog != null)
                {
                    var ico = _catalog.GetIcon(e.iconKey);
                    if (ico != null) { view.iconImage.sprite = ico; view.iconImage.color = Color.white; }
                }
                if (view.titleLabel != null)
                {
                    view.titleLabel.text = e.title;
                    view.titleLabel.color = isCenter ? new Color(1f, 0.90f, 0.46f, 1f) : new Color(0.84f, 0.87f, 0.94f, 1f);
                }
                if (view.statusLabel != null) view.statusLabel.text = BuildStatusBadge(e.key);
            }
        }

        private void RefreshFavorites()
        {
            for (int i = 0; i < 3; i++)
            {
                string fKey = _favoriteKeys[i];
                int idx = FindEntryIndex(fKey);
                var e = idx >= 0 ? Entries[idx] : Entries[0];
                if (i < favoriteLabels.Length && favoriteLabels[i] != null)
                {
                    favoriteLabels[i].text = e.title.Replace("의 ", " ");
                }
                if (i < favoriteIcons.Length && favoriteIcons[i] != null && _catalog != null)
                {
                    var ico = _catalog.GetIcon(e.iconKey);
                    if (ico != null) { favoriteIcons[i].sprite = ico; favoriteIcons[i].color = Color.white; }
                }
            }
        }

        private void WireListeners()
        {
            Wire(enterFacilityButton, () => SelectAndClose(Entries[_activeIndex].key));
            Wire(closeButton, Close);
            Wire(stepPrevButton, () => Step(-1));
            Wire(stepNextButton, () => Step(1));
            Wire(pinFavoriteButton, OnPinFocusedToFavorite);

            for (int i = 0; i < orbitalSlots.Length && i < 5; i++)
            {
                int capturedSlot = i;
                Wire(orbitalSlots[capturedSlot].button, () =>
                {
                    int rel = capturedSlot - 2;
                    if (rel == 0)
                    {
                        SelectAndClose(Entries[_activeIndex].key);
                    }
                    else
                    {
                        Step(rel);
                    }
                });
            }

            for (int i = 0; i < favoriteButtons.Length && i < 3; i++)
            {
                int idx = i;
                Wire(favoriteButtons[idx], () => SelectAndClose(_favoriteKeys[idx]));
            }
        }

        private void OnPinFocusedToFavorite()
        {
            string fKey = Entries[_activeIndex].key;
            for (int i = 0; i < 3; i++)
            {
                if (string.Equals(_favoriteKeys[i], fKey, StringComparison.OrdinalIgnoreCase))
                {
                    RefreshFavorites();
                    return;
                }
            }
            _favoriteKeys[_nextFavoriteReplaceIdx] = fKey;
            _nextFavoriteReplaceIdx = (_nextFavoriteReplaceIdx + 1) % 3;
            SaveFavoriteShortcuts();
            RefreshFavorites();
        }

        private void SelectAndClose(string key)
        {
            gameObject.SetActive(false);
            _onClosed?.Invoke();
            _onSelectFacility?.Invoke(key);
        }

        private void NotifyFocus()
        {
            var e = Entries[_activeIndex];
            _onFocusChanged?.Invoke(e.key, e.themeColor);
        }

        private string BuildStatusBadge(string key)
        {
            if (_econ == null) return "";
            switch (key)
            {
                case "quests":
                    int rq = 0;
                    if (_quests != null)
                        for (int i = 0; i < _quests.Quests.Count; i++)
                            if (_quests.Quests[i].Status == QuestStatus.Completed) rq++;
                    return rq > 0 ? $"완료 {rq}" : "임무 대기";
                case "codex":
                    return $"{(_codex != null ? _codex.CompletedIds.Count : 0)}/81";
                case "infirmary":
                    int w = 0;
                    if (_squad != null)
                        for (int i = 0; i < _squad.Roster.Count; i++)
                        {
                            var h = _squad.Roster[i];
                            var st = _squad.ComputeHeroStats(h, null);
                            if (h.HasTrauma || (h.CurrentHp >= 0 && h.CurrentHp < st.Hp)) w++;
                        }
                    return w > 0 ? $"부상 {w}명" : $"Lv.{_econ.FindBuilding("infirmary")?.Level ?? 0}";
                case "barracks":
                    return _squad != null ? $"{_squad.Roster.Count}명 보유" : "";
                case "cemetery":
                    return "추모 잠금3";
                case "production":
                    int lvSum = 0;
                    string[] ids = { "lumberCamp", "quarry", "butchery", "cabin", "storage" };
                    for (int i = 0; i < ids.Length; i++) lvSum += _econ.FindBuilding(ids[i])?.Level ?? 0;
                    return $"합산 Lv.{lvSum}";
                default:
                    var b = _econ.FindBuilding(key);
                    return (b != null && (b.Unlocked || b.Level > 0)) ? $"Lv.{b.Level}" : "미건설";
            }
        }

        private void LoadFavoriteShortcuts()
        {
            string raw = PlayerPrefs.GetString(ShortcutPrefsKey, string.Empty);
            if (string.IsNullOrEmpty(raw)) return;
            var parts = raw.Split('|');
            for (int i = 0; i < 3 && i < parts.Length; i++)
            {
                if (FindEntryIndex(parts[i]) >= 0) _favoriteKeys[i] = parts[i];
            }
        }

        private void SaveFavoriteShortcuts()
        {
            PlayerPrefs.SetString(ShortcutPrefsKey, string.Join("|", _favoriteKeys));
            PlayerPrefs.Save();
        }

        private static int FindEntryIndex(string key)
        {
            for (int i = 0; i < Entries.Length; i++)
            {
                if (string.Equals(Entries[i].key, key, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        private static int WrapIndex(int idx)
        {
            int n = Entries.Length;
            int r = idx % n;
            return r < 0 ? r + n : r;
        }

        private static void Wire(Button? btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(action);
        }
    }
}
