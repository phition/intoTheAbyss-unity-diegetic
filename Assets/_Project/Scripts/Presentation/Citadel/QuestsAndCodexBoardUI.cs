#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Progression;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Module 15 Diegetic 52-Quest Balance Board, 1-11F Miasma Tower & 81-Entry Codex Glass Museum.
    /// </summary>
    public sealed class QuestsAndCodexBoardUI : MonoBehaviour
    {
        private PrototypeDataBundle? _bundle;
        private EconomySimulator? _econ;
        private QuestManager? _quests;
        private CodexManager? _codex;
        private TMP_FontAsset? _font;
        private Action<string>? _onBanner;
        private Action? _onClosed;

        private int _activeTab;
        private int _questPage;
        private int _codexPage;

        private readonly Image[] _tabBgs = new Image[3];
        private readonly GameObject[] _tabPanels = new GameObject[3];

        // Tab 0: 52 Quests + 12 Epic 2-Branch Balance
        private TextMeshProUGUI? _questPageLabel;
        private readonly TextMeshProUGUI[] _questTitles = new TextMeshProUGUI[4];
        private readonly TextMeshProUGUI[] _questBranchInfo = new TextMeshProUGUI[4];
        private readonly string[] _questIds = new string[4];

        // Tab 1: 1-11F Miasma Tower
        private readonly Image[] _towerFloorBgs = new Image[11];
        private readonly TextMeshProUGUI[] _towerFloorLabels = new TextMeshProUGUI[11];

        // Tab 2: 81 Codex Museum
        private TextMeshProUGUI? _codexBonusLabel;
        private TextMeshProUGUI? _codexPageLabel;
        private readonly TextMeshProUGUI[] _codexLabels = new TextMeshProUGUI[4];
        private readonly string[] _codexIds = new string[4];

        public bool IsOpen => gameObject.activeSelf;
        public int ActiveTab => _activeTab;

        public void Initialize(
            PrototypeDataBundle bundle,
            EconomySimulator econ,
            QuestManager? quests,
            CodexManager? codex,
            Action<string>? onBanner,
            Action? onClosed)
        {
            _bundle = bundle;
            _econ = econ;
            _quests = quests;
            _codex = codex;
            _onBanner = onBanner;
            _onClosed = onClosed;
            Refresh();
        }

        public static QuestsAndCodexBoardUI BuildRuntimeUI(Transform canvasRoot, TMP_FontAsset? font)
        {
            var go = new GameObject("QuestsAndCodexBoardUI", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasRoot, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color32(8, 10, 16, 255);
            var ui = go.AddComponent<QuestsAndCodexBoardUI>();
            ui._font = font;
            ui.BuildLayout(go.transform);
            go.SetActive(false);
            return ui;
        }

        private void BuildLayout(Transform root)
        {
            var hdr = MakeBox(root, "Header", 0.02f, 0.905f, 0.98f, 0.985f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            MakeText(hdr.transform, "Title", "원정 퀘스트(52) · 도감 박물관(81)", 19f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left, 0.03f, 0.14f, 0.80f, 0.88f);
            MakeBtn(hdr.transform, "CloseBtn", "닫기", 15f, _font, new Color32(52, 18, 26, 255), DiegeticDesignTokens.CrimsonDanger, 0.84f, 0.16f, 0.97f, 0.84f, Close);

            string[] tabs = { "52 퀘스트·12 에픽", "1~11층 연무 탑", "81 도감 진열장" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float x0 = 0.02f + i * 0.324f;
                var b = MakeBtn(root, $"Tab_{i}", tabs[i], 15f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, x0, 0.842f, x0 + 0.312f, 0.896f, () => { _activeTab = idx; Refresh(); });
                _tabBgs[i] = b.GetComponent<Image>();
            }

            BuildTabQuests(root);
            BuildTabTower(root);
            BuildTabCodex(root);
        }

        private void BuildTabQuests(Transform root)
        {
            var p = MakeBox(root, "TabQuests", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            _tabPanels[0] = p;
            MakeText(p.transform, "H", "12 에픽 2분기: 영지(청색) vs 원정(적색) · Q_SCENARIO_04 크로노 나침반", 14f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center, 0.03f, 0.91f, 0.97f, 0.97f);

            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                float yTop = 0.88f - i * 0.19f;
                var card = MakeBox(p.transform, $"Q_{i}", 0.04f, yTop - 0.17f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
                _questTitles[i] = MakeText(card.transform, "T", "-", 15f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left, 0.04f, 0.56f, 0.96f, 0.92f);
                _questBranchInfo[i] = MakeText(card.transform, "B", "-", 14f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.10f, 0.62f, 0.52f);
                MakeBtn(card.transform, "Dom", "영지", 14f, _font, new Color32(18, 44, 68, 255), DiegeticDesignTokens.AetherCyan, 0.65f, 0.14f, 0.80f, 0.52f, () => ClaimQuest(slot, "domain"));
                MakeBtn(card.transform, "Exp", "원정", 14f, _font, new Color32(68, 22, 28, 255), DiegeticDesignTokens.CrimsonDanger, 0.815f, 0.14f, 0.965f, 0.52f, () => ClaimQuest(slot, "expedition"));
            }

            MakeBtn(p.transform, "PrevQ", "< 이전", 15f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.04f, 0.03f, 0.26f, 0.095f, () => { _questPage = Math.Max(0, _questPage - 1); Refresh(); });
            _questPageLabel = MakeText(p.transform, "QLbl", "1 / 13", 15f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.28f, 0.03f, 0.72f, 0.095f);
            MakeBtn(p.transform, "NextQ", "다음 >", 15f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.74f, 0.03f, 0.96f, 0.095f, () => { _questPage++; Refresh(); });
        }

        private void BuildTabTower(Transform root)
        {
            var p = MakeBox(root, "TabTower", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.AetherCyan);
            _tabPanels[1] = p;
            MakeText(p.transform, "H", "1~11층 연무 정화 탑 (정화 시 보스 스탯 약화 봉인)", 16f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center, 0.04f, 0.91f, 0.96f, 0.97f);

            for (int f = 1; f <= 11; f++)
            {
                int idx = f - 1;
                float yBot = 0.05f + idx * 0.077f;
                var bar = MakeBox(p.transform, $"Floor_{f}", 0.08f, yBot, 0.92f, yBot + 0.066f, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AbyssCorrupt);
                _towerFloorBgs[idx] = bar.GetComponent<Image>();
                _towerFloorLabels[idx] = MakeText(bar.transform, "Lbl", f == 11 ? "11F 무간도 (30보스 · 1,000티어)" : $"{f}층 · 연무 활성", 15f, _font, Color.white, TextAlignmentOptions.Center, 0.04f, 0.08f, 0.96f, 0.92f);
            }
        }

        private void BuildTabCodex(Transform root)
        {
            var p = MakeBox(root, "TabCodex", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.RelicGold);
            _tabPanels[2] = p;
            _codexBonusLabel = MakeText(p.transform, "Bonus", "도감 완수 보너스: 0/81", 15f, _font, DiegeticDesignTokens.RelicGold, TextAlignmentOptions.Center, 0.04f, 0.89f, 0.96f, 0.97f);

            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                float yTop = 0.85f - i * 0.185f;
                var card = MakeBox(p.transform, $"C_{i}", 0.04f, yTop - 0.165f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.RelicGold);
                _codexLabels[i] = MakeText(card.transform, "Lbl", "-", 15f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.10f, 0.72f, 0.90f);
                MakeBtn(card.transform, "Sub", "헌납", 15f, _font, new Color32(58, 44, 16, 255), DiegeticDesignTokens.RelicGold, 0.75f, 0.22f, 0.96f, 0.78f, () => SubmitCodexSlot(slot));
            }

            MakeBtn(p.transform, "PrevC", "< 이전", 15f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.04f, 0.03f, 0.26f, 0.095f, () => { _codexPage = Math.Max(0, _codexPage - 1); Refresh(); });
            _codexPageLabel = MakeText(p.transform, "CLbl", "1 / 21", 15f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.28f, 0.03f, 0.72f, 0.095f);
            MakeBtn(p.transform, "NextC", "다음 >", 15f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.74f, 0.03f, 0.96f, 0.095f, () => { _codexPage++; Refresh(); });
        }

        public void Open(int tabIndex = 0)
        {
            _activeTab = Math.Clamp(tabIndex, 0, 2);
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

        private void ClaimQuest(int slot, string branch)
        {
            if (_quests == null || _econ == null) return;
            string qid = _questIds[slot];
            if (string.IsNullOrEmpty(qid)) return;
            var st = _quests.FindState(qid);
            if (st == null || st.Status != QuestStatus.Completed)
            {
                _onBanner?.Invoke($"퀘스트 [{qid}] 완료 후 분기 보상 수령 가능");
                return;
            }
            _quests.TryClaimQuest(qid, _econ, branch);
            _onBanner?.Invoke($"보상 수령 ({(branch == "domain" ? "영지 발전" : "원정단 육성")})");
            Refresh();
        }

        private void SubmitCodexSlot(int slot)
        {
            if (_codex == null || _econ == null) return;
            string cid = _codexIds[slot];
            if (string.IsNullOrEmpty(cid)) return;
            bool ok = _codex.TrySubmit(cid, _econ);
            _onBanner?.Invoke(ok ? "도감 헌납 완료! 영구 보너스 적용" : "재료 부족 또는 이미 등록됨");
            Refresh();
        }

        public void Refresh()
        {
            for (int i = 0; i < 3; i++)
            {
                _tabPanels[i].SetActive(i == _activeTab);
                _tabBgs[i].color = i == _activeTab ? new Color32(58, 44, 20, 255) : DiegeticDesignTokens.SlateCard;
            }

            if (_quests != null)
            {
                int total = _quests.Quests.Count;
                int maxP = Math.Max(1, (total + 3) / 4);
                _questPage = Math.Clamp(_questPage, 0, maxP - 1);
                if (_questPageLabel != null) _questPageLabel.text = $"{_questPage + 1} / {maxP} ({total}종)";
                int off = _questPage * 4;
                for (int i = 0; i < 4; i++)
                {
                    int idx = off + i;
                    if (idx < total)
                    {
                        var q = _quests.Quests[idx];
                        _questIds[i] = q.Definition.Id;
                        string epic = q.Definition.EpicChoices.Count > 0 ? " [에픽 2분기]" : "";
                        _questTitles[i].text = $"{q.Definition.Title}{epic} ({q.Status})";
                        _questBranchInfo[i].text = q.Definition.Summary;
                    }
                    else { _questIds[i] = string.Empty; _questTitles[i].text = "-"; _questBranchInfo[i].text = ""; }
                }

                for (int f = 1; f <= 11; f++)
                {
                    bool pur = _quests.IsFloorPurified(f);
                    _towerFloorBgs[f - 1].color = pur ? new Color32(20, 56, 48, 255) : (f == 11 ? new Color32(58, 16, 42, 255) : new Color32(28, 20, 38, 255));
                    _towerFloorLabels[f - 1].text = f == 11
                        ? "11F 무간도 · 30보스 · 1,000티어"
                        : $"{f}층 · {(pur ? "연무 정화 완료 (보스 약화)" : "연무 활성 중")}";
                }
            }

            if (_bundle != null && _codex != null)
            {
                var sum = _codex.GetTotalBonusSummary();
                if (_codexBonusLabel != null)
                {
                    _codexBonusLabel.text = $"진열 {sum.CompletedCount}/{_bundle.CodexEntries.Count} · ATK+{sum.Atk} DEF+{sum.Def} HP+{sum.Hp} MP+{sum.Mp}";
                }
                int maxP = Math.Max(1, (_bundle.CodexEntries.Count + 3) / 4);
                _codexPage = Math.Clamp(_codexPage, 0, maxP - 1);
                if (_codexPageLabel != null) _codexPageLabel.text = $"{_codexPage + 1} / {maxP} (81종)";
                int off = _codexPage * 4;
                for (int i = 0; i < 4; i++)
                {
                    int idx = off + i;
                    if (idx < _bundle.CodexEntries.Count)
                    {
                        var e = _bundle.CodexEntries[idx];
                        _codexIds[i] = e.Id;
                        bool done = _codex.CompletedIds.Contains(e.Id);
                        _codexLabels[i].text = $"{(done ? "[완수] " : "")}{e.Name} [{e.Category}]\n보상: ATK+{e.Bonus.Atk} DEF+{e.Bonus.Def} HP+{e.Bonus.Hp}";
                    }
                    else { _codexIds[i] = string.Empty; _codexLabels[i].text = "-"; }
                }
            }
        }

        private static GameObject MakeBox(Transform parent, string name, float x0, float y0, float x1, float y1, Color bg, Color border)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SetAnchor(go.GetComponent<RectTransform>(), x0, y0, x1, y1);
            go.GetComponent<Image>().color = bg;
            var o = go.AddComponent<Outline>();
            o.effectColor = border;
            o.effectDistance = new Vector2(1.4f, -1.4f);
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
