#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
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
    /// Module 11 Diegetic Alchemy Scriptorium (540x960 portrait safe layout):
    /// Tab 0: 3단 서고 (장착 2 / 습득 6 / 연구 6) + 4-Affinity Resonance (100% / 50% / T3 만마도서 100%) + Skill Enhance Delta (+12% / MP +25%)
    /// Tab 1: 마도서 조합 (44레시피) — Rarity filter + paginated 4-card crafting workbench
    /// Tab 2: 마물 추출 (70%) — Monster signature preview & drop rates (4% / 10% / 17.5%)
    /// </summary>
    public sealed class AlchemyWorkbenchUI : MonoBehaviour
    {
        private PrototypeDataBundle? _bundle;
        private EconomySimulator? _econ;
        private SquadManager? _squad;
        private TMP_FontAsset? _font;
        private Action<string>? _onBanner;
        private Action? _onOpenUpgradeDrawer;
        private Action? _onClosed;

        private int _activeTab;
        private int _selectedHeroIndex;
        private int _recipePage;
        private string _rarityFilter = "all";
        private int _monsterPage;

        private readonly Image[] _tabBgs = new Image[3];
        private readonly GameObject[] _tabPanels = new GameObject[3];
        private TextMeshProUGUI? _headerLvLabel;

        // Tab 0: 3-tier shelves
        private TextMeshProUGUI? _heroNameLabel;
        private TextMeshProUGUI? _equippedShelfLabel;
        private readonly TextMeshProUGUI[] _learnedLabels = new TextMeshProUGUI[3];
        private readonly string[] _learnedBookIds = new string[3];
        private TextMeshProUGUI? _studyingShelfLabel;

        // Tab 1: 44 recipes
        private TextMeshProUGUI? _recipePageLabel;
        private readonly TextMeshProUGUI[] _recipeCardTitles = new TextMeshProUGUI[4];
        private readonly TextMeshProUGUI[] _recipeCardCosts = new TextMeshProUGUI[4];
        private readonly string[] _recipeIds = new string[4];

        // Tab 2: Monster signature extraction
        private readonly TextMeshProUGUI[] _monsterLabels = new TextMeshProUGUI[4];

        public bool IsOpen => gameObject.activeSelf;
        public int ActiveTab => _activeTab;

        public void Initialize(
            PrototypeDataBundle bundle,
            EconomySimulator econ,
            SquadManager squad,
            Action<string>? onBanner,
            Action? onOpenUpgradeDrawer,
            Action? onClosed)
        {
            _bundle = bundle;
            _econ = econ;
            _squad = squad;
            _onBanner = onBanner;
            _onOpenUpgradeDrawer = onOpenUpgradeDrawer;
            _onClosed = onClosed;
            Refresh();
        }

        public static AlchemyWorkbenchUI BuildRuntimeUI(Transform canvasRoot, TMP_FontAsset? font)
        {
            var go = new GameObject("AlchemyWorkbenchUI", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasRoot, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color32(8, 10, 18, 255);
            var ui = go.AddComponent<AlchemyWorkbenchUI>();
            ui._font = font;
            ui.BuildLayout(go.transform);
            go.SetActive(false);
            return ui;
        }

        private void BuildLayout(Transform root)
        {
            var hdr = MakeBox(root, "Header", 0.02f, 0.905f, 0.98f, 0.985f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.AetherCyan);
            MakeText(hdr.transform, "Title", "에테르 연금 공방", 19f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Left, 0.03f, 0.45f, 0.56f, 0.94f);
            _headerLvLabel = MakeText(hdr.transform, "Lv", "Lv.1 · 스킬 상한 Lv.3", 13f, _font, Color.white, TextAlignmentOptions.Left, 0.03f, 0.08f, 0.62f, 0.45f);
            MakeBtn(hdr.transform, "UpgBtn", "증축", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AetherCyan, 0.72f, 0.16f, 0.845f, 0.84f, () => { Close(); _onOpenUpgradeDrawer?.Invoke(); });
            MakeBtn(hdr.transform, "CloseBtn", "닫기", 13f, _font, new Color32(52, 18, 26, 240), DiegeticDesignTokens.CrimsonDanger, 0.86f, 0.16f, 0.97f, 0.84f, Close);

            string[] tabs = { "3단 서고", "마도서 조합(44)", "마물 추출(70%)" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float x0 = 0.02f + i * 0.324f;
                var b = MakeBtn(root, $"Tab_{i}", tabs[i], 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AetherCyan, x0, 0.842f, x0 + 0.312f, 0.896f, () => { _activeTab = idx; Refresh(); });
                _tabBgs[i] = b.GetComponent<Image>();
            }

            BuildTabShelves(root);
            BuildTabRecipes44(root);
            BuildTabMonsters(root);
        }

        private void BuildTabShelves(Transform root)
        {
            var p = MakeBox(root, "TabShelves", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.AetherCyan);
            _tabPanels[0] = p;

            MakeBtn(p.transform, "PrevH", "< 영웅", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.04f, 0.90f, 0.22f, 0.97f, () => CycleHero(-1));
            _heroNameLabel = MakeText(p.transform, "HeroLbl", "영웅", 16f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.24f, 0.90f, 0.76f, 0.97f);
            MakeBtn(p.transform, "NextH", "영웅 >", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.78f, 0.90f, 0.96f, 0.97f, () => CycleHero(1));

            // Shelf 1: Equipped (2/2)
            var eqBox = MakeBox(p.transform, "ShelfEquipped", 0.04f, 0.71f, 0.96f, 0.87f, new Color32(18, 28, 42, 240), DiegeticDesignTokens.AetherCyan);
            MakeText(eqBox.transform, "H", "장착 슬롯 (최대 2) · 적성 공명 100% / 불일치 50% / T3 100%", 13f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Left, 0.04f, 0.66f, 0.96f, 0.94f);
            _equippedShelfLabel = MakeText(eqBox.transform, "V", "비어 있음", 13f, _font, Color.white, TextAlignmentOptions.TopLeft, 0.04f, 0.12f, 0.96f, 0.62f);

            // Shelf 2: Learned (6/6) with inline Enhance delta (+12% power / +25% MP)
            var lrBox = MakeBox(p.transform, "ShelfLearned", 0.04f, 0.25f, 0.96f, 0.68f, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
            MakeText(lrBox.transform, "H", "습득 서고 (최대 6) · 스킬 강화 (위력 +12%/Lv · MP +25%/Lv)", 13f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left, 0.04f, 0.87f, 0.96f, 0.97f);
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                float yTop = 0.84f - i * 0.265f;
                var row = MakeBox(lrBox.transform, $"Learned_{i}", 0.03f, yTop - 0.235f, 0.97f, yTop, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
                _learnedLabels[i] = MakeText(row.transform, "Lbl", "-", 13f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.08f, 0.66f, 0.92f);
                MakeBtn(row.transform, "Enh", "강화", 13f, _font, new Color32(20, 58, 42, 240), DiegeticDesignTokens.EmeraldSuccess, 0.68f, 0.18f, 0.82f, 0.82f, () => EnhanceLearnedSlot(slot));
                MakeBtn(row.transform, "Fgt", "망각", 13f, _font, new Color32(60, 20, 28, 240), DiegeticDesignTokens.CrimsonDanger, 0.835f, 0.18f, 0.97f, 0.82f, () => ForgetLearnedSlot(slot));
            }

            // Shelf 3: Studying (6/6)
            var stBox = MakeBox(p.transform, "ShelfStudying", 0.04f, 0.04f, 0.96f, 0.22f, new Color32(22, 18, 34, 240), DiegeticDesignTokens.AbyssCorrupt);
            MakeText(stBox.transform, "H", "연구 슬롯 (최대 6) · 숙련 50/34/20/10% · 만석 시 99% 대기", 13f, _font, new Color(0.88f, 0.72f, 1f, 1f), TextAlignmentOptions.Left, 0.04f, 0.68f, 0.96f, 0.94f);
            _studyingShelfLabel = MakeText(stBox.transform, "V", "연구 중인 마도서 없음", 13f, _font, Color.white, TextAlignmentOptions.TopLeft, 0.04f, 0.10f, 0.96f, 0.62f);
        }

        private void BuildTabRecipes44(Transform root)
        {
            var p = MakeBox(root, "TabRecipes", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            _tabPanels[1] = p;

            string[] rarKeys = { "all", "common", "rare", "epic", "legendary" };
            string[] rarNames = { "전체", "일반(80%)", "희귀(50%)", "영웅(30%)", "전설(10%)" };
            for (int i = 0; i < 5; i++)
            {
                string key = rarKeys[i];
                float x0 = 0.03f + i * 0.19f;
                MakeBtn(p.transform, $"Rar_{i}", rarNames[i], 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, x0, 0.90f, x0 + 0.18f, 0.97f, () => { _rarityFilter = key; _recipePage = 0; Refresh(); });
            }

            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                float yTop = 0.86f - i * 0.19f;
                var card = MakeBox(p.transform, $"CraftCard_{i}", 0.04f, yTop - 0.17f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AetherCyan);
                _recipeCardTitles[i] = MakeText(card.transform, "T", "-", 14f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left, 0.04f, 0.56f, 0.72f, 0.92f);
                _recipeCardCosts[i] = MakeText(card.transform, "C", "-", 13f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.10f, 0.72f, 0.52f);
                MakeBtn(card.transform, "Craft", "조합", 14f, _font, new Color32(20, 62, 48, 240), DiegeticDesignTokens.EmeraldSuccess, 0.75f, 0.22f, 0.96f, 0.78f, () => CraftRecipeSlot(slot));
            }

            MakeBtn(p.transform, "PrevP", "< 이전", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.04f, 0.03f, 0.26f, 0.095f, () => { _recipePage = Math.Max(0, _recipePage - 1); Refresh(); });
            _recipePageLabel = MakeText(p.transform, "PageLbl", "1 / 11", 14f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.28f, 0.03f, 0.72f, 0.095f);
            MakeBtn(p.transform, "NextP", "다음 >", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.74f, 0.03f, 0.96f, 0.095f, () => { _recipePage++; Refresh(); });
        }

        private void BuildTabMonsters(Transform root)
        {
            var p = MakeBox(root, "TabMonsters", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.AbyssCorrupt);
            _tabPanels[2] = p;

            MakeText(p.transform, "H", "마물 시그니처 스킬 추출 (일반 4% / 정예 10% / 보스 17.5% · 위력 70%)", 13f, _font, new Color(0.92f, 0.74f, 1f, 1f), TextAlignmentOptions.Center, 0.04f, 0.89f, 0.96f, 0.97f);
            for (int i = 0; i < 4; i++)
            {
                float yTop = 0.85f - i * 0.185f;
                var card = MakeBox(p.transform, $"Mon_{i}", 0.04f, yTop - 0.165f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AbyssCorrupt);
                _monsterLabels[i] = MakeText(card.transform, "Lbl", "-", 13f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.10f, 0.96f, 0.90f);
            }

            MakeBtn(p.transform, "PrevM", "< 이전", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AbyssCorrupt, 0.04f, 0.03f, 0.30f, 0.095f, () => { _monsterPage = Math.Max(0, _monsterPage - 1); Refresh(); });
            MakeBtn(p.transform, "NextM", "다음 >", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AbyssCorrupt, 0.70f, 0.03f, 0.96f, 0.095f, () => { _monsterPage++; Refresh(); });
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

        private void CycleHero(int delta)
        {
            if (_squad == null || _squad.Roster.Count == 0) return;
            _selectedHeroIndex = (_selectedHeroIndex + delta + _squad.Roster.Count) % _squad.Roster.Count;
            Refresh();
        }

        private RosterHeroState? GetSelectedHero()
        {
            if (_squad == null || _squad.Roster.Count == 0) return null;
            _selectedHeroIndex = Math.Clamp(_selectedHeroIndex, 0, _squad.Roster.Count - 1);
            return _squad.Roster[_selectedHeroIndex];
        }

        private void EnhanceLearnedSlot(int slot)
        {
            var hero = GetSelectedHero();
            if (hero == null || _econ == null) return;
            string bid = _learnedBookIds[slot];
            if (string.IsNullOrEmpty(bid)) return;
            var res = GrimoireEngine.TryEnhanceLearnedSkill(hero, bid, _econ, new SystemRandomProvider());
            _onBanner?.Invoke(res.Message);
            Refresh();
        }

        private void ForgetLearnedSlot(int slot)
        {
            var hero = GetSelectedHero();
            if (hero == null) return;
            string bid = _learnedBookIds[slot];
            if (string.IsNullOrEmpty(bid)) return;
            GrimoireEngine.ForgetLearnedSkill(hero, bid);
            _onBanner?.Invoke("마도서 망각 완료");
            Refresh();
        }

        private void CraftRecipeSlot(int slot)
        {
            if (_bundle == null || _econ == null || _squad == null) return;
            string rid = _recipeIds[slot];
            if (string.IsNullOrEmpty(rid)) return;
            var crafted = GrimoireEngine.TryCraftFromRecipe(rid, _bundle, _econ, _squad, new SystemRandomProvider());
            _onBanner?.Invoke(crafted != null ? $"조합 성공: {crafted.Name}" : "재료 부족, 공방 레벨 미달 또는 실패");
            Refresh();
        }

        public void Refresh()
        {
            int alchLv = Math.Max(1, _econ?.FindBuilding("alchemy")?.Level ?? 1);
            int cap = GrimoireEngine.GetCanonicalAlchemyMaxEnhanceLevel(alchLv);
            if (_headerLvLabel != null) _headerLvLabel.text = $"Lv.{alchLv} · 강화 상한 Lv.{cap} · 레시피 44종";

            for (int i = 0; i < 3; i++)
            {
                _tabPanels[i].SetActive(i == _activeTab);
                _tabBgs[i].color = i == _activeTab ? new Color32(20, 48, 64, 248) : DiegeticDesignTokens.SlateCard;
            }

            // Tab 0
            var hero = GetSelectedHero();
            if (hero != null && _bundle != null)
            {
                if (_heroNameLabel != null) _heroNameLabel.text = $"{hero.Name} (Lv.{hero.Level})";
                if (_equippedShelfLabel != null)
                {
                    int eqCount = Math.Min(GrimoireEngine.MaxEquippedGrimoireSlots, hero.LearnedSkillBookIds.Count);
                    if (eqCount == 0) _equippedShelfLabel.text = "장착된 마도서 없음 (0/2) · 습득 후 자동 장착";
                    else
                    {
                        var eqLines = new List<string>();
                        for (int i = 0; i < eqCount; i++)
                        {
                            string id = hero.LearnedSkillBookIds[i];
                            if (_bundle.SkillBooks.TryGetValue(id, out var b))
                            {
                                double eff = GrimoireEngine.GetAffinityEfficiency(hero.ClassId, b, _bundle);
                                string aff = eff >= 0.99 ? "공명 100%" : "불일치 50%";
                                eqLines.Add($"{b.Name} [{aff}]");
                            }
                        }
                        _equippedShelfLabel.text = string.Join("\n", eqLines);
                    }
                }

                for (int i = 0; i < 3; i++)
                {
                    if (i < hero.LearnedSkillBookIds.Count)
                    {
                        string bid = hero.LearnedSkillBookIds[i];
                        _learnedBookIds[i] = bid;
                        int lv = hero.SkillLevels.TryGetValue(bid, out int sl) ? sl : 1;
                        if (_bundle.SkillBooks.TryGetValue(bid, out var bk))
                        {
                            _learnedLabels[i].text = $"{bk.Name}\n{SsotTooltipFormatter.FormatSkillEnhanceDelta(bk.Skill, lv)}";
                        }
                        else _learnedLabels[i].text = $"{bid} Lv.{lv}";
                    }
                    else
                    {
                        _learnedBookIds[i] = string.Empty;
                        _learnedLabels[i].text = "빈 슬롯";
                    }
                }

                if (_studyingShelfLabel != null)
                {
                    if (hero.StudyingSkillIds.Count == 0)
                        _studyingShelfLabel.text = $"연구 중 0/{GrimoireEngine.CanonicalMaxStudyingSlots}";
                    else
                    {
                        var stLines = new List<string>();
                        for (int i = 0; i < hero.StudyingSkillIds.Count && i < 3; i++)
                        {
                            string sid = hero.StudyingSkillIds[i];
                            int pct = hero.SkillMastery.TryGetValue(sid, out int p) ? p : 0;
                            stLines.Add($"{sid} ({pct}%)");
                        }
                        _studyingShelfLabel.text = string.Join(" · ", stLines);
                    }
                }
            }

            // Tab 1: 44 recipes
            if (_bundle != null)
            {
                var filtered = new List<GrimoireRecipeDef>();
                for (int i = 0; i < _bundle.SkillRecipes.Count; i++)
                {
                    var r = _bundle.SkillRecipes[i];
                    if (_rarityFilter == "all" || string.Equals(r.Rarity, _rarityFilter, StringComparison.OrdinalIgnoreCase))
                        filtered.Add(r);
                }
                int maxPages = Math.Max(1, (filtered.Count + 3) / 4);
                _recipePage = Math.Clamp(_recipePage, 0, maxPages - 1);
                if (_recipePageLabel != null) _recipePageLabel.text = $"{_recipePage + 1} / {maxPages} ({filtered.Count}종)";

                int offset = _recipePage * 4;
                for (int i = 0; i < 4; i++)
                {
                    int idx = offset + i;
                    if (idx < filtered.Count)
                    {
                        var r = filtered[idx];
                        _recipeIds[i] = r.Id;
                        int rate = GrimoireEngine.GetCraftSuccessRate(r.Rarity);
                        _recipeCardTitles[i].text = $"{r.Name} [{r.Rarity.ToUpperInvariant()} · {rate}% · 공방Lv.{r.ReqAlchemyLv}]";
                        var costParts = new List<string>();
                        foreach (var kv in r.Cost) costParts.Add($"{kv.Key} {kv.Value}");
                        _recipeCardCosts[i].text = string.Join(" · ", costParts);
                    }
                    else
                    {
                        _recipeIds[i] = string.Empty;
                        _recipeCardTitles[i].text = "-";
                        _recipeCardCosts[i].text = string.Empty;
                    }
                }

                // Tab 2: Monster signatures (70% canonical extraction)
                var mons = new List<MonsterDef>(_bundle.Monsters.Values);
                int maxMonPages = Math.Max(1, (mons.Count + 3) / 4);
                _monsterPage = Math.Clamp(_monsterPage, 0, maxMonPages - 1);
                int mOff = _monsterPage * 4;
                for (int i = 0; i < 4; i++)
                {
                    int idx = mOff + i;
                    if (idx < mons.Count)
                    {
                        var m = mons[idx];
                        var book = GrimoireEngine.ExtractMonsterSignatureBookCanonical(m, Math.Max(1, m.Level / 5));
                        string dropRate = m.Type == MonsterType.Boss ? "17.5%" : (m.Type == MonsterType.Elite ? "10%" : "4%");
                        _monsterLabels[i].text = $"{m.Name} [{m.Type} · 추출 {dropRate}]\n{book.Name} · 위력 {(int)Math.Round(book.Skill.Power * 100)}% (0.7x)";
                    }
                    else
                    {
                        _monsterLabels[i].text = "-";
                    }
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
