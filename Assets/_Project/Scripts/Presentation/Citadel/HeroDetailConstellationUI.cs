#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Equipment;
using LimboTales.Core.Exploration;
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
    /// Modules 12, 13, 14 Diegetic Hero Detail & 36-Class Constellation Tree (540x960 portrait safe layout):
    /// Tab 0 (개요): Portrait, Grade (N/V/H/E/L), EXP bar, 6 stats, Honest 2-color 8-Trait chips, 4 Party Synergy medals
    /// Tab 1 (장비·세트): 3 equipped slots, +N/★N, Memento +10% resonance, Boss 3-piece dots [● ● ○], AutoEquip & Forge shortcut
    /// Tab 2 (전직·스킬): Interactive T0->T1(A/B)->T2(A/B)->T3 Constellation Tree, A vs B Stat Delta bars, 6-stat +30% diamond, Awakening ★1~★3
    /// Tab 3 (유대): 3-Hero Bond Triangle (0..150, 30/60/90/120/150 pips, honest else-if per A2), Alienation -10%, Trauma -30% scars
    /// </summary>
    public sealed class HeroDetailConstellationUI : MonoBehaviour
    {
        private PrototypeDataBundle? _bundle;
        private CitadelArtCatalog? _catalog;
        private EconomySimulator? _econ;
        private SquadManager? _squad;
        private BondManager? _bonds;
        private TMP_FontAsset? _font;
        private Action<string>? _onBanner;
        private Action? _onOpenForge;
        private Action? _onClosed;

        private int _activeTab;
        private int _selectedHeroIndex;
        private string _selectedSpecStat = "atk";
        private string _compareClassIdA = string.Empty;
        private string _compareClassIdB = string.Empty;

        private readonly Image[] _tabBgs = new Image[4];
        private readonly GameObject[] _tabPanels = new GameObject[4];
        private TextMeshProUGUI? _headerTitle;

        // Tab 0: Overview & 8 Traits
        private Image? _heroPortrait;
        private TextMeshProUGUI? _overviewSummary;
        private TextMeshProUGUI? _overviewStats;
        private readonly Image[] _traitChipBgs = new Image[4];
        private readonly TextMeshProUGUI[] _traitChipLabels = new TextMeshProUGUI[4];
        private TextMeshProUGUI? _synergyLabel;

        // Tab 1: Equip & Sets
        private readonly TextMeshProUGUI[] _equipSlotLabels = new TextMeshProUGUI[3];
        private TextMeshProUGUI? _setBonusLabel;

        // Tab 2: 36-Class Constellation Tree
        private readonly Button[] _treeNodes = new Button[6];
        private readonly Image[] _treeNodeBgs = new Image[6];
        private readonly TextMeshProUGUI[] _treeNodeLabels = new TextMeshProUGUI[6];
        private readonly string[] _treeNodeIds = new string[6];
        private TextMeshProUGUI? _diffHeaderLabel;
        private TextMeshProUGUI? _diffStatsLabel;
        private TextMeshProUGUI? _diffSkillsLabel;
        private readonly Image[] _specBgs = new Image[6];
        private TextMeshProUGUI? _awakeLabel;

        // Tab 3: Bond Triangle
        private readonly TextMeshProUGUI[] _bondPairLabels = new TextMeshProUGUI[3];
        private readonly Image[] _bondPairFills = new Image[3];
        private TextMeshProUGUI? _bondAlertLabel;

        private static readonly string[] SpecKeys = { "atk", "def", "hp", "mp", "spd", "luck" };
        private static readonly string[] SpecNames = { "ATK", "DEF", "HP", "MP", "SPD", "LUK" };

        private static Sprite? _whiteSprite;
        private static Sprite WhiteSprite => _whiteSprite != null ? _whiteSprite : (_whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));

        public bool IsOpen => gameObject.activeSelf;
        public int ActiveTab => _activeTab;

        public void Initialize(
            PrototypeDataBundle bundle,
            CitadelArtCatalog? catalog,
            EconomySimulator econ,
            SquadManager squad,
            BondManager? bonds,
            Action<string>? onBanner,
            Action? onOpenForge,
            Action? onClosed)
        {
            _bundle = bundle;
            _catalog = catalog;
            _econ = econ;
            _squad = squad;
            _bonds = bonds;
            _onBanner = onBanner;
            _onOpenForge = onOpenForge;
            _onClosed = onClosed;
            Refresh();
        }

        public static HeroDetailConstellationUI BuildRuntimeUI(Transform canvasRoot, TMP_FontAsset? font)
        {
            var go = new GameObject("HeroDetailConstellationUI", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasRoot, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color32(8, 10, 16, 255);
            var ui = go.AddComponent<HeroDetailConstellationUI>();
            ui._font = font;
            ui.BuildLayout(go.transform);
            go.SetActive(false);
            return ui;
        }

        private void BuildLayout(Transform root)
        {
            var hdr = MakeBox(root, "Header", 0.02f, 0.905f, 0.98f, 0.985f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            MakeBtn(hdr.transform, "PrevH", "<", 16f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.02f, 0.16f, 0.12f, 0.84f, () => CycleHero(-1));
            _headerTitle = MakeText(hdr.transform, "Title", "영웅 상세", 18f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.14f, 0.10f, 0.72f, 0.90f);
            MakeBtn(hdr.transform, "NextH", ">", 16f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, 0.73f, 0.16f, 0.83f, 0.84f, () => CycleHero(1));
            MakeBtn(hdr.transform, "CloseBtn", "닫기", 13f, _font, new Color32(52, 18, 26, 240), DiegeticDesignTokens.CrimsonDanger, 0.85f, 0.16f, 0.98f, 0.84f, Close);

            string[] tabs = { "개요", "장비·세트", "전직·스킬", "유대" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                float x0 = 0.02f + i * 0.242f;
                var b = MakeBtn(root, $"Tab_{i}", tabs[i], 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, x0, 0.842f, x0 + 0.234f, 0.896f, () => { _activeTab = idx; Refresh(); });
                _tabBgs[i] = b.GetComponent<Image>();
            }

            BuildTabOverview(root);
            BuildTabEquipSets(root);
            BuildTabConstellation(root);
            BuildTabBondTriangle(root);
        }

        private void BuildTabOverview(Transform root)
        {
            var p = MakeBox(root, "TabOverview", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            _tabPanels[0] = p;

            var pFrame = MakeBox(p.transform, "PortraitFrame", 0.04f, 0.68f, 0.34f, 0.95f, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
            var imgGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(pFrame.transform, false);
            StretchFull(imgGo.GetComponent<RectTransform>());
            _heroPortrait = imgGo.GetComponent<Image>();
            _heroPortrait.preserveAspect = true;
            _heroPortrait.color = new Color(1f, 1f, 1f, 0f);

            _overviewSummary = MakeText(p.transform, "Summary", "", 15f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.TopLeft, 0.38f, 0.68f, 0.96f, 0.95f);
            _overviewStats = MakeText(p.transform, "Stats", "", 15f, _font, Color.white, TextAlignmentOptions.Left, 0.05f, 0.48f, 0.95f, 0.64f);

            MakeText(p.transform, "TraitH", "성향 특성 (긍정 녹색 / 페널티 적색 — SSOT 투명 표기)", 13f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Left, 0.05f, 0.40f, 0.95f, 0.46f);
            for (int i = 0; i < 4; i++)
            {
                float x0 = 0.05f + i * 0.23f;
                var chip = MakeBox(p.transform, $"TraitChip_{i}", x0, 0.31f, x0 + 0.215f, 0.385f, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
                _traitChipBgs[i] = chip.GetComponent<Image>();
                _traitChipLabels[i] = MakeText(chip.transform, "Lbl", "-", 13f, _font, Color.white, TextAlignmentOptions.Center, 0.02f, 0.05f, 0.98f, 0.95f);
            }

            var synBox = MakeBox(p.transform, "SynBox", 0.05f, 0.06f, 0.95f, 0.26f, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.RelicGold);
            MakeText(synBox.transform, "H", "활성 파티 시너지 메달 (29종 중 최대 4슬롯)", 13f, _font, DiegeticDesignTokens.RelicGold, TextAlignmentOptions.Left, 0.04f, 0.72f, 0.96f, 0.94f);
            _synergyLabel = MakeText(synBox.transform, "V", "-", 14f, _font, Color.white, TextAlignmentOptions.TopLeft, 0.04f, 0.10f, 0.96f, 0.68f);
        }

        private void BuildTabEquipSets(Transform root)
        {
            var p = MakeBox(root, "TabEquip", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            _tabPanels[1] = p;

            string[] slots = { "무기", "방어구", "장신구" };
            for (int i = 0; i < 3; i++)
            {
                float yTop = 0.94f - i * 0.22f;
                var card = MakeBox(p.transform, $"Slot_{i}", 0.04f, yTop - 0.19f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
                MakeText(card.transform, "H", slots[i], 13f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Left, 0.04f, 0.70f, 0.40f, 0.94f);
                _equipSlotLabels[i] = MakeText(card.transform, "V", "미장착", 14f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.10f, 0.96f, 0.66f);
            }

            var setBox = MakeBox(p.transform, "SetBox", 0.04f, 0.16f, 0.96f, 0.28f, new Color32(42, 30, 14, 240), DiegeticDesignTokens.RelicGold);
            _setBonusLabel = MakeText(setBox.transform, "Lbl", "보스 3세트: [○ ○ ○]", 14f, _font, DiegeticDesignTokens.RelicGold, TextAlignmentOptions.Center, 0.04f, 0.08f, 0.96f, 0.92f);

            MakeBtn(p.transform, "AutoEq", "자동 장착", 14f, _font, new Color32(20, 58, 44, 240), DiegeticDesignTokens.EmeraldSuccess, 0.05f, 0.04f, 0.48f, 0.13f, () =>
            {
                var h = GetSelectedHero();
                if (h == null || _squad == null) return;
                _squad.AutoEquipHero(h.HeroId);
                _onBanner?.Invoke("자동 장착 완료");
                Refresh();
            });
            MakeBtn(p.transform, "GoForge", "대장간 이동", 14f, _font, new Color32(58, 38, 16, 240), DiegeticDesignTokens.BrassHighlight, 0.52f, 0.04f, 0.95f, 0.13f, () => { Close(); _onOpenForge?.Invoke(); });
        }

        private void BuildTabConstellation(Transform root)
        {
            var p = MakeBox(root, "TabConstellation", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.AetherCyan);
            _tabPanels[2] = p;

            MakeText(p.transform, "H", "36클래스 별자리 전직 트리 (T0 → T1 A/B → T2 A/B → T3)", 13f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center, 0.04f, 0.93f, 0.96f, 0.98f);

            // 6 Constellation node anchors (T0 top center, T1 L/R, T2 L/R, T3 bottom center)
            var nodePos = new (float x0, float y0, float x1, float y1)[]
            {
                (0.32f, 0.82f, 0.68f, 0.91f), // T0
                (0.06f, 0.69f, 0.46f, 0.78f), // T1 A
                (0.54f, 0.69f, 0.94f, 0.78f), // T1 B
                (0.06f, 0.56f, 0.46f, 0.65f), // T2 A
                (0.54f, 0.56f, 0.94f, 0.65f), // T2 B
                (0.30f, 0.43f, 0.70f, 0.52f)  // T3
            };
            for (int i = 0; i < 6; i++)
            {
                int slot = i;
                var b = MakeBtn(p.transform, $"Node_{i}", "-", 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, nodePos[i].x0, nodePos[i].y0, nodePos[i].x1, nodePos[i].y1, () => OnTreeNodeClicked(slot));
                _treeNodes[i] = b;
                _treeNodeBgs[i] = b.GetComponent<Image>();
                _treeNodeLabels[i] = b.GetComponentInChildren<TextMeshProUGUI>();
            }

            // A vs B Diff Comparator
            var diffBox = MakeBox(p.transform, "DiffBox", 0.04f, 0.24f, 0.96f, 0.41f, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassHighlight);
            _diffHeaderLabel = MakeText(diffBox.transform, "H", "A vs B 비교", 14f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.04f, 0.72f, 0.96f, 0.95f);
            _diffStatsLabel = MakeText(diffBox.transform, "S", "", 13f, _font, DiegeticDesignTokens.EmeraldSuccess, TextAlignmentOptions.Center, 0.04f, 0.42f, 0.96f, 0.70f);
            _diffSkillsLabel = MakeText(diffBox.transform, "K", "", 13f, _font, Color.white, TextAlignmentOptions.Center, 0.04f, 0.08f, 0.96f, 0.40f);

            // 6-Stat Specialization Diamond Selector (+30%)
            MakeText(p.transform, "SpecH", "특화 스탯 (+30% 선택)", 13f, _font, DiegeticDesignTokens.RelicGold, TextAlignmentOptions.Left, 0.04f, 0.175f, 0.50f, 0.225f);
            _awakeLabel = MakeText(p.transform, "AwkLbl", "각성 ★0/3 (+15%x0)", 13f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Right, 0.50f, 0.175f, 0.96f, 0.225f);
            for (int i = 0; i < 6; i++)
            {
                string key = SpecKeys[i];
                float x0 = 0.04f + i * 0.155f;
                var sb = MakeBtn(p.transform, $"Spec_{key}", SpecNames[i], 13f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, x0, 0.105f, x0 + 0.145f, 0.168f, () => { _selectedSpecStat = key; Refresh(); });
                _specBgs[i] = sb.GetComponent<Image>();
            }

            MakeBtn(p.transform, "PromoteBtn", "전직 실행", 14f, _font, new Color32(20, 62, 48, 240), DiegeticDesignTokens.EmeraldSuccess, 0.04f, 0.025f, 0.48f, 0.09f, ExecutePromote);
            MakeBtn(p.transform, "AwakenHeroBtn", "영웅 각성 (+15%)", 14f, _font, new Color32(62, 44, 16, 240), DiegeticDesignTokens.RelicGold, 0.52f, 0.025f, 0.96f, 0.09f, ExecuteAwakenHero);
        }

        private void BuildTabBondTriangle(Transform root)
        {
            var p = MakeBox(root, "TabBond", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.RelicGold);
            _tabPanels[3] = p;

            MakeText(p.transform, "H", "3인 유대 삼각형 (0~150 · 30/60/90/120/150 단계)", 15f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.04f, 0.90f, 0.96f, 0.97f);
            MakeText(p.transform, "Sub", "상위 단계가 하위 스탯을 대체하는 정직한 else-if 규칙 (A2)", 13f, _font, new Color(0.82f, 0.86f, 0.94f, 1f), TextAlignmentOptions.Center, 0.04f, 0.84f, 0.96f, 0.895f);

            for (int i = 0; i < 3; i++)
            {
                float yTop = 0.80f - i * 0.22f;
                var box = MakeBox(p.transform, $"Pair_{i}", 0.05f, yTop - 0.19f, 0.95f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
                _bondPairLabels[i] = MakeText(box.transform, "Lbl", "-", 13f, _font, Color.white, TextAlignmentOptions.TopLeft, 0.04f, 0.36f, 0.96f, 0.92f);
                var barBg = MakeBox(box.transform, "BarBg", 0.04f, 0.12f, 0.96f, 0.30f, new Color32(18, 22, 32, 255), DiegeticDesignTokens.BrassGold);
                var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillGo.transform.SetParent(barBg.transform, false);
                StretchFull(fillGo.GetComponent<RectTransform>());
                var fill = fillGo.GetComponent<Image>();
                fill.sprite = WhiteSprite;
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.color = DiegeticDesignTokens.RelicGold;
                _bondPairFills[i] = fill;
            }

            var alertBox = MakeBox(p.transform, "AlertBox", 0.05f, 0.05f, 0.95f, 0.15f, new Color32(58, 16, 24, 240), DiegeticDesignTokens.CrimsonDanger);
            _bondAlertLabel = MakeText(alertBox.transform, "Lbl", "소외감/트라우마 없음", 14f, _font, new Color(1f, 0.86f, 0.88f, 1f), TextAlignmentOptions.Center, 0.04f, 0.10f, 0.96f, 0.90f);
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

        private void CycleHero(int delta)
        {
            if (_squad == null || _squad.Roster.Count == 0) return;
            _selectedHeroIndex = (_selectedHeroIndex + delta + _squad.Roster.Count) % _squad.Roster.Count;
            _compareClassIdA = string.Empty;
            _compareClassIdB = string.Empty;
            Refresh();
        }

        private RosterHeroState? GetSelectedHero()
        {
            if (_squad == null || _squad.Roster.Count == 0) return null;
            _selectedHeroIndex = Math.Clamp(_selectedHeroIndex, 0, _squad.Roster.Count - 1);
            return _squad.Roster[_selectedHeroIndex];
        }

        private void OnTreeNodeClicked(int slot)
        {
            string cid = _treeNodeIds[slot];
            if (string.IsNullOrEmpty(cid)) return;
            _compareClassIdB = cid;
            Refresh();
        }

        private void ExecutePromote()
        {
            var hero = GetSelectedHero();
            if (hero == null || _squad == null || _econ == null || string.IsNullOrEmpty(_compareClassIdB)) return;
            bool ok = _squad.TryPromoteHeroWithSpecialization(hero.HeroId, _compareClassIdB, _selectedSpecStat, _econ);
            _onBanner?.Invoke(ok ? $"전직 완료! (+30% {_selectedSpecStat.ToUpperInvariant()})" : "전직 조건(골드/선행 클래스) 미충족");
            Refresh();
        }

        private void ExecuteAwakenHero()
        {
            var hero = GetSelectedHero();
            if (hero == null || _squad == null || _econ == null) return;
            bool ok = _squad.TryAwakenHero(hero.HeroId, _econ);
            _onBanner?.Invoke(ok ? $"영웅 각성 ★{hero.AwakeningCount} (+15%)" : "각성 조건 미충족");
            Refresh();
        }

        public void Refresh()
        {
            for (int i = 0; i < 4; i++)
            {
                _tabPanels[i].SetActive(i == _activeTab);
                _tabBgs[i].color = i == _activeTab ? new Color32(58, 44, 20, 248) : DiegeticDesignTokens.SlateCard;
            }

            var hero = GetSelectedHero();
            if (hero == null || _squad == null || _bundle == null) return;

            var stats = _squad.ComputeHeroStats(hero);
            _bundle.Classes.TryGetValue(hero.ClassId, out var cls);
            if (_headerTitle != null) _headerTitle.text = $"{hero.Name} · {cls?.Name ?? hero.ClassId}";

            // Tab 0
            if (_heroPortrait != null)
            {
                var pSp = _catalog?.GetPortrait(hero.ClassId);
                _heroPortrait.sprite = pSp;
                _heroPortrait.color = pSp != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
            if (_overviewSummary != null)
            {
                _overviewSummary.text =
                    $"등급: {hero.Grade.ToUpperInvariant()} · T{cls?.Tier ?? 0}\n" +
                    $"Lv.{hero.Level}  EXP {hero.Exp}/{hero.Level * 100}\n" +
                    $"특성: {(string.IsNullOrEmpty(hero.TraitName) ? "평범" : hero.TraitName)}\n" +
                    $"특화: {(string.IsNullOrEmpty(hero.PromotionBonusStat) ? "없음" : hero.PromotionBonusStat.ToUpperInvariant() + " +30%")}";
            }
            if (_overviewStats != null)
            {
                _overviewStats.text = $"HP {stats.Hp}   MP {stats.Mp}   ATK {stats.Atk}\nDEF {stats.Def}   SPD {stats.Spd}   LUK {stats.Luck:0.#}";
            }

            var traitChips = SsotTooltipFormatter.FormatHeroTraitChips(hero.TraitName);
            for (int i = 0; i < 4; i++)
            {
                if (i < traitChips.Count)
                {
                    var c = traitChips[i];
                    _traitChipLabels[i].text = c.Label;
                    _traitChipBgs[i].color = c.IsPositive ? new Color32(18, 62, 38, 240) : new Color32(68, 18, 26, 240);
                }
                else
                {
                    _traitChipLabels[i].text = i == 0 ? "보정 없음" : "-";
                    _traitChipBgs[i].color = DiegeticDesignTokens.SlateCard;
                }
            }
            if (_synergyLabel != null)
            {
                var syns = _squad.EvaluateActiveSynergies();
                if (syns.Count == 0) _synergyLabel.text = "활성 시너지 없음";
                else
                {
                    var names = new List<string>(4);
                    for (int i = 0; i < Math.Min(4, syns.Count); i++) names.Add(syns[i].Name);
                    _synergyLabel.text = string.Join(" · ", names);
                }
            }

            // Tab 1
            string[] ids = { hero.EquippedWeaponId, hero.EquippedArmorId, hero.EquippedAccessoryId };
            for (int i = 0; i < 3; i++)
            {
                var it = _squad.FindItem(ids[i]);
                if (it == null) _equipSlotLabels[i].text = "미장착";
                else
                {
                    string mem = it.IsMemento ? " [유품 +10%]" : string.Empty;
                    _equipSlotLabels[i].text = $"{EquipmentEngine.BuildEquipmentDisplayName(it)} +{it.EnhanceLevel}{mem}\nATK+{it.BonusAtk} DEF+{it.BonusDef} HP+{it.BonusHp}";
                }
            }
            if (_setBonusLabel != null)
            {
                var setInfo = EquipmentEngine.GetBossSetPieceCount(hero, _squad, _bundle.EquipmentCatalog);
                if (string.IsNullOrEmpty(setInfo.SetId)) _setBonusLabel.text = "보스 3세트: [○ ○ ○] 미장착";
                else
                {
                    string dots = $"{(setInfo.EquippedPieces >= 1 ? "●" : "○")} {(setInfo.EquippedPieces >= 2 ? "●" : "○")} {(setInfo.EquippedPieces >= 3 ? "●" : "○")}";
                    _setBonusLabel.text = $"{setInfo.SetName}: [{dots}] ({setInfo.EquippedPieces}/3)";
                }
            }

            // Tab 2: 36-Class Constellation Tree
            var chain = _squad.GetClassTreeChain(hero.ClassId);
            _compareClassIdA = hero.ClassId;
            if (string.IsNullOrEmpty(_compareClassIdB))
            {
                var promos = _squad.GetAvailablePromotions(hero.HeroId);
                _compareClassIdB = promos.Count > 0 ? promos[0].Id : hero.ClassId;
            }
            for (int i = 0; i < 6; i++)
            {
                if (i < chain.Count)
                {
                    var node = chain[i];
                    _treeNodeIds[i] = node.Id;
                    _treeNodeLabels[i].text = $"T{node.Tier} {node.Name}";
                    bool isCur = string.Equals(node.Id, hero.ClassId, StringComparison.OrdinalIgnoreCase);
                    bool isSel = string.Equals(node.Id, _compareClassIdB, StringComparison.OrdinalIgnoreCase);
                    _treeNodeBgs[i].color = isCur ? new Color32(20, 68, 52, 248) : (isSel ? new Color32(62, 46, 18, 248) : DiegeticDesignTokens.SlateCard);
                }
                else
                {
                    _treeNodeIds[i] = string.Empty;
                    _treeNodeLabels[i].text = "-";
                    _treeNodeBgs[i].color = DiegeticDesignTokens.ObsidianFrame;
                }
            }

            var diff = _squad.CompareClassStats(_compareClassIdA, _compareClassIdB);
            if (_diffHeaderLabel != null) _diffHeaderLabel.text = $"{diff.NameA}  →  {diff.NameB}";
            if (_diffStatsLabel != null)
            {
                _diffStatsLabel.text = $"HP {diff.DeltaHp:+#;-#;0} · MP {diff.DeltaMp:+#;-#;0} · ATK {diff.DeltaAtk:+#;-#;0} · DEF {diff.DeltaDef:+#;-#;0} · SPD {diff.DeltaSpd:+#;-#;0}";
            }
            if (_diffSkillsLabel != null) _diffSkillsLabel.text = diff.SkillDiffSummaryB;
            for (int i = 0; i < 6; i++)
            {
                _specBgs[i].color = string.Equals(_selectedSpecStat, SpecKeys[i], StringComparison.OrdinalIgnoreCase)
                    ? new Color32(72, 52, 16, 248)
                    : DiegeticDesignTokens.SlateCard;
            }
            if (_awakeLabel != null) _awakeLabel.text = $"각성 ★{hero.AwakeningCount}/3 (+{hero.AwakeningCount * 15}%)";

            // Tab 3: Bond Triangle
            var party = _squad.GetActiveParty();
            var pairs = new (int a, int b)[] { (0, 1), (1, 2), (0, 2) };
            var idsList = new List<string>();
            for (int i = 0; i < party.Count; i++) idsList.Add(party[i].HeroId);

            for (int i = 0; i < 3; i++)
            {
                if (pairs[i].a < party.Count && pairs[i].b < party.Count)
                {
                    var ha = party[pairs[i].a];
                    var hb = party[pairs[i].b];
                    int val = _bonds != null ? _bonds.GetBond(ha.HeroId, hb.HeroId) : BondManager.CanonicalInitialBond;
                    _bondPairLabels[i].text = $"{ha.Name} ↔ {hb.Name}\n{SsotTooltipFormatter.FormatBondTierTooltip(val)}";
                    _bondPairFills[i].fillAmount = Mathf.Clamp01(val / 150f);
                }
                else
                {
                    _bondPairLabels[i].text = "파티원 부족";
                    _bondPairFills[i].fillAmount = 0f;
                }
            }

            if (_bondAlertLabel != null)
            {
                var alerts = new List<string>();
                for (int i = 0; i < party.Count; i++)
                {
                    if (_bonds != null && _bonds.IsHeroAlienated(party[i].HeroId, idsList))
                        alerts.Add($"{party[i].Name} 소외감(-10%)");
                    if (party[i].HasTrauma)
                        alerts.Add($"{party[i].Name} 트라우마(-30%)");
                }
                _bondAlertLabel.text = alerts.Count > 0 ? string.Join(" · ", alerts) : "소외감 / 사경 트라우마 없음";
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
