#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Equipment;
using LimboTales.Core.Models;
using LimboTales.Core.Progression;
using LimboTales.Core.Squad;
using TMPro;
using UnityEngine;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Unified Dark-Gothic Hub Overlay exposing Wave 1-3 Citadel systems:
    /// Tavern (0), Market (1), Infirmary (2), Forge/Grimoire (3), Quests (4), Codex (5).
    /// </summary>
    public sealed class CitadelContentHubUI : MonoBehaviour
    {
        private const int CardsPerPage = 4;

        private static readonly string[] TradeableResourceKeys =
        {
            "wood", "stone", "iron", "food", "ether", "herb",
            "leather", "silk", "coal", "bone", "crystal", "void_shard"
        };

        private static readonly Dictionary<string, string> ResourceKoreanNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["wood"] = "영목 목재",
            ["stone"] = "고대 석재",
            ["iron"] = "강철 철광",
            ["food"] = "원정 식량",
            ["ether"] = "정제 에테르",
            ["herb"] = "심연 약초",
            ["leather"] = "마물 가죽",
            ["silk"] = "정령 비단",
            ["coal"] = "제련 석탄",
            ["bone"] = "마수 뼈",
            ["crystal"] = "마력 수정",
            ["void_shard"] = "공허 파편"
        };

        [Header("Top Navigation & Controls")]
        [SerializeField] private UnityEngine.UI.Button[] tabButtons = new UnityEngine.UI.Button[6];
        [SerializeField] private UnityEngine.UI.Image[] tabBorders = new UnityEngine.UI.Image[6];
        [SerializeField] private TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[6];
        [SerializeField] private UnityEngine.UI.Button? closeButton;
        [SerializeField] private TextMeshProUGUI? headerTitleLabel;
        [SerializeField] private TextMeshProUGUI? summaryLabel;
        [SerializeField] private UnityEngine.UI.Button? primaryActionButton;
        [SerializeField] private TextMeshProUGUI? primaryActionLabel;
        [SerializeField] private UnityEngine.UI.Button? pagePrevButton;
        [SerializeField] private UnityEngine.UI.Button? pageNextButton;
        [SerializeField] private TextMeshProUGUI? pageLabel;

        [Header("4 Reusable Gothic Card Slots")]
        [SerializeField] private GameObject[] cardRoots = new GameObject[4];
        [SerializeField] private UnityEngine.UI.Image[] cardBorders = new UnityEngine.UI.Image[4];
        [SerializeField] private TextMeshProUGUI[] cardTitles = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] cardDescs = new TextMeshProUGUI[4];
        [SerializeField] private UnityEngine.UI.Button[] cardActionAButtons = new UnityEngine.UI.Button[4];
        [SerializeField] private TextMeshProUGUI[] cardActionALabels = new TextMeshProUGUI[4];
        [SerializeField] private UnityEngine.UI.Button[] cardActionBButtons = new UnityEngine.UI.Button[4];
        [SerializeField] private TextMeshProUGUI[] cardActionBLabels = new TextMeshProUGUI[4];

        private PrototypeDataBundle? _bundle;
        private EconomySimulator? _econ;
        private SquadManager? _squad;
        private GraveyardManager? _graveyard;
        private MarketService? _market;
        private InfirmaryService? _infirmary;
        private TavernService? _tavern;
        private QuestManager? _quests;
        private CodexManager? _codex;
        private Action<string>? _onChanged;
        private readonly IRandomProvider _rng = new SystemRandomProvider();

        private int _activeTab;
        private int _pageIndex;
        private int _totalPages = 1;
        private bool _grimoireSubMode;
        private readonly string[] _rowIds = new string[4];
        private readonly string[] _rowExtra = new string[4];
        private readonly EquipmentRecipeDef[] _cachedEquipRecipes = Array.Empty<EquipmentRecipeDef>();
        private List<EquipmentRecipeDef> _equipRecipeList = new List<EquipmentRecipeDef>();

        public bool IsOpen => gameObject.activeSelf;
        public int ActiveTab => _activeTab;
        public bool IsGrimoireSubMode => _grimoireSubMode;

        public void Initialize(
            PrototypeDataBundle bundle,
            EconomySimulator econ,
            SquadManager squad,
            GraveyardManager graveyard,
            MarketService market,
            InfirmaryService infirmary,
            TavernService tavern,
            QuestManager quests,
            CodexManager codex,
            Action<string> onChanged)
        {
            _bundle = bundle;
            _econ = econ;
            _squad = squad;
            _graveyard = graveyard;
            _market = market;
            _infirmary = infirmary;
            _tavern = tavern;
            _quests = quests;
            _codex = codex;
            _onChanged = onChanged;

            _equipRecipeList = new List<EquipmentRecipeDef>(_bundle.EquipmentCatalog.Recipes.Values);
            _equipRecipeList.Sort((a, b) => a.Tier != b.Tier ? a.Tier.CompareTo(b.Tier) : a.CostGold.CompareTo(b.CostGold));

            WireListeners();
            gameObject.SetActive(false);
        }

        public void AssignUiReferences(
            UnityEngine.UI.Button[] tBtns, UnityEngine.UI.Image[] tBorders, TextMeshProUGUI[] tLbls,
            UnityEngine.UI.Button clsBtn, TextMeshProUGUI hdrTitle, TextMeshProUGUI sumLbl,
            UnityEngine.UI.Button primBtn, TextMeshProUGUI primLbl,
            UnityEngine.UI.Button pPrevBtn, UnityEngine.UI.Button pNextBtn, TextMeshProUGUI pLbl,
            GameObject[] cRoots, UnityEngine.UI.Image[] cBorders, TextMeshProUGUI[] cTitles, TextMeshProUGUI[] cDescs,
            UnityEngine.UI.Button[] cBtnA, TextMeshProUGUI[] cLblA,
            UnityEngine.UI.Button[] cBtnB, TextMeshProUGUI[] cLblB)
        {
            tabButtons = tBtns;
            tabBorders = tBorders;
            tabLabels = tLbls;
            closeButton = clsBtn;
            headerTitleLabel = hdrTitle;
            summaryLabel = sumLbl;
            primaryActionButton = primBtn;
            primaryActionLabel = primLbl;
            pagePrevButton = pPrevBtn;
            pageNextButton = pNextBtn;
            pageLabel = pLbl;
            cardRoots = cRoots;
            cardBorders = cBorders;
            cardTitles = cTitles;
            cardDescs = cDescs;
            cardActionAButtons = cBtnA;
            cardActionALabels = cLblA;
            cardActionBButtons = cBtnB;
            cardActionBLabels = cLblB;
        }

        public void Open(int tabIndex = 0, bool grimoireSubMode = false)
        {
            _activeTab = Mathf.Clamp(tabIndex, 0, 5);
            _grimoireSubMode = grimoireSubMode;
            _pageIndex = 0;
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public void SelectTab(int tabIndex)
        {
            _activeTab = Mathf.Clamp(tabIndex, 0, 5);
            _pageIndex = 0;
            Refresh();
        }

        public void ToggleForgeGrimoireSubMode()
        {
            _grimoireSubMode = !_grimoireSubMode;
            _pageIndex = 0;
            Refresh();
        }

        public void NextPage()
        {
            if (_pageIndex + 1 < _totalPages)
            {
                _pageIndex++;
                Refresh();
            }
        }

        public void PrevPage()
        {
            if (_pageIndex > 0)
            {
                _pageIndex--;
                Refresh();
            }
        }

        public void Refresh()
        {
            if (_bundle == null || _econ == null || _squad == null) return;

            for (int i = 0; i < tabBorders.Length; i++)
            {
                if (tabBorders[i] != null)
                {
                    tabBorders[i].color = i == _activeTab
                        ? new Color(1f, 0.88f, 0.44f, 1f)
                        : new Color(0.72f, 0.72f, 0.82f, 0.92f);
                }
                if (i < tabLabels.Length && tabLabels[i] != null)
                {
                    tabLabels[i].color = i == _activeTab ? new Color(1f, 0.90f, 0.40f, 1f) : Color.white;
                }
            }

            for (int i = 0; i < cardRoots.Length; i++)
            {
                _rowIds[i] = string.Empty;
                _rowExtra[i] = string.Empty;
                if (cardRoots[i] != null) cardRoots[i].SetActive(false);
            }

            switch (_activeTab)
            {
                case 0: RenderTavernTab(); break;
                case 1: RenderMarketTab(); break;
                case 2: RenderInfirmaryTab(); break;
                case 3: RenderForgeOrGrimoireTab(); break;
                case 4: RenderQuestsTab(); break;
                case 5: RenderCodexTab(); break;
            }

            if (pageLabel != null) pageLabel.text = $"{_pageIndex + 1} / {Math.Max(1, _totalPages)}";
            if (pagePrevButton != null) pagePrevButton.interactable = _pageIndex > 0;
            if (pageNextButton != null) pageNextButton.interactable = _pageIndex + 1 < _totalPages;
        }

        private void RenderTavernTab()
        {
            var tavLv = Math.Max(1, _econ!.FindBuilding("tavern")?.Level ?? 1);
            if (_tavern != null && _tavern.Candidates.Count == 0)
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                _tavern.RefreshPool(_econ, _squad!, _bundle!, _rng, now, freeRefresh: true);
            }

            int count = _tavern != null ? _tavern.Candidates.Count : 0;
            _totalPages = Math.Max(1, Mathf.CeilToInt(count / (float)CardsPerPage));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            if (headerTitleLabel != null) headerTitleLabel.text = $"방랑자의 라운지 (주점 Lv.{tavLv} · 보유 용병 {_squad!.Roster.Count}명)";
            if (summaryLabel != null) summaryLabel.text = $"6등급 가중 영입 (N~L) · 보유 골드 {_econ.Resources.Gold}G · 갱신 {TavernService.PaidRefreshGoldCost}G";
            SetPrimaryAction(true, $"후보 갱신 ({TavernService.PaidRefreshGoldCost}G)", _econ.Resources.Gold >= TavernService.PaidRefreshGoldCost);

            int start = _pageIndex * CardsPerPage;
            for (int i = 0; i < CardsPerPage; i++)
            {
                int idx = start + i;
                if (_tavern == null || idx >= count) break;
                var c = _tavern.Candidates[idx];
                string clsName = _bundle!.Classes.TryGetValue(c.ClassId, out var cd) ? cd.Name : c.ClassId;
                bool canAfford = _econ.Resources.Gold >= c.HireCostGold;

                _rowIds[i] = c.CandidateId;
                SetCard(i,
                    GetGradeColor(c.Grade),
                    $"[{c.Grade.ToUpperInvariant()}] {c.Name} · {clsName} ({(c.Gender == "female" ? "여" : "남")})",
                    $"특성: {c.TraitName}  ·  HP {c.EstimatedHp} / ATK {c.EstimatedAtk} / DEF {c.EstimatedDef}",
                    true, $"영입 ({c.HireCostGold}G)", canAfford,
                    false, string.Empty, false);
            }
        }

        private void RenderMarketTab()
        {
            var mktBld = _econ!.FindBuilding("market");
            int mktLv = Math.Max(1, mktBld?.Level ?? 1);
            var perks = MarketService.GetMarketPerks(mktLv);
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            _totalPages = Mathf.CeilToInt(TradeableResourceKeys.Length / (float)CardsPerPage);
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            int herb = _econ.Resources.Get("herb");
            int crystal = _econ.Resources.Get("crystal");
            int vshard = _econ.Resources.Get("void_shard");
            if (headerTitleLabel != null)
                headerTitleLabel.text = $"황혼의 암시장 (Lv.{mktLv} · 할인 -{perks.BuyDiscountPct}% / 매각 +{perks.SellBonusPct}%)";
            if (summaryLabel != null)
                summaryLabel.text = $"창고 상한 Basic {_econ.GetMaxResourceCapacity("wood")} · 약초 {herb} · 수정 {crystal} · 공허파편 {vshard}";
            SetPrimaryAction(true, mktBld != null && mktBld.IsPaused ? "시설 재개" : "일시 정지", mktBld != null && mktBld.Unlocked);

            int start = _pageIndex * CardsPerPage;
            for (int i = 0; i < CardsPerPage; i++)
            {
                int idx = start + i;
                if (idx >= TradeableResourceKeys.Length) break;
                string key = TradeableResourceKeys[idx];
                string kName = ResourceKoreanNames.TryGetValue(key, out var kn) ? kn : key;
                int owned = _econ.Resources.Get(key);
                int cap = _econ.GetMaxResourceCapacity(key);
                var st = _market!.GetStockInfo(key, mktLv, now);
                int buy5Cost = _market.GetBuyUnitPrice(key, mktLv) * 5;
                int sell5Gain = _market.GetSellUnitPrice(key, mktLv) * 5;

                _rowIds[i] = key;
                SetCard(i,
                    new Color(0.76f, 0.86f, 1f, 1f),
                    $"{kName} (보유 {owned}/{cap})",
                    $"재고 {st.Current}/{st.Max}  ·  5개 매입 {buy5Cost}G / 매각 +{sell5Gain}G",
                    true, $"구매5 ({buy5Cost}G)", !st.IsSoldOut && st.Current >= 5 && _econ.Resources.Gold >= buy5Cost,
                    true, $"판매5 (+{sell5Gain}G)", owned >= 5);
            }
        }

        private void RenderInfirmaryTab()
        {
            int infLv = _econ!.FindBuilding("infirmary")?.Level ?? 0;
            int effLv = Math.Max(1, infLv);
            int beds = InfirmaryService.GetBedCapacity(effLv);
            int admitted = _infirmary != null ? _infirmary.AdmittedHeroIds.Count : 0;

            _totalPages = Math.Max(1, Mathf.CeilToInt(_squad!.Roster.Count / (float)CardsPerPage));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            if (headerTitleLabel != null) headerTitleLabel.text = $"생체 복원 병동 (Lv.{infLv} · 병상 {admitted}/{beds})";
            if (summaryLabel != null) summaryLabel.text = $"에테르 {_econ.Resources.Ether} · 사경 생환 트라우마 치료 및 Lv.4+ MP 에테르 복구";
            SetPrimaryAction(true, "집중 치료 (+30초 경과)", admitted > 0);

            int start = _pageIndex * CardsPerPage;
            for (int i = 0; i < CardsPerPage; i++)
            {
                int idx = start + i;
                if (idx >= _squad.Roster.Count) break;
                var h = _squad.Roster[idx];
                var stats = _squad.ComputeHeroStats(h, _graveyard);
                int curHp = h.CurrentHp < 0 ? stats.Hp : h.CurrentHp;
                int curMp = h.CurrentMp < 0 ? stats.Mp : h.CurrentMp;
                bool isAdmitted = _infirmary != null && _infirmary.AdmittedHeroIds.Contains(h.HeroId);
                bool needsCare = curHp < stats.Hp || h.HasTrauma || (effLv >= 4 && curMp < stats.Mp);

                _rowIds[i] = h.HeroId;
                string traumaTag = h.HasTrauma ? " [트라우마]" : string.Empty;
                SetCard(i,
                    h.HasTrauma ? new Color(1f, 0.52f, 0.52f, 1f) : (isAdmitted ? new Color(0.55f, 0.96f, 0.72f, 1f) : Color.white),
                    $"{h.Name} (Lv.{h.Level}){traumaTag}",
                    $"HP {curHp}/{stats.Hp} · MP {curMp}/{stats.Mp} · {(isAdmitted ? "입원 치료 중" : (needsCare ? "치료 필요" : "정상 컨디션"))}",
                    true, isAdmitted ? "퇴원" : "입원 치료", isAdmitted || (needsCare && admitted < beds),
                    false, string.Empty, false);
            }
        }

        private void RenderForgeOrGrimoireTab()
        {
            var party = _squad!.GetActiveParty();
            var lead = party.Count > 0 ? party[0] : _squad.Roster[0];

            if (!_grimoireSubMode)
            {
                int forgeLv = Math.Max(1, _econ!.FindBuilding("blacksmith")?.Level ?? 1);
                _totalPages = Math.Max(1, Mathf.CeilToInt(_equipRecipeList.Count / 3f));
                _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

                if (headerTitleLabel != null) headerTitleLabel.text = $"심연의 병기창 — 단조·각성·인챈트 (Lv.{forgeLv})";
                if (summaryLabel != null) summaryLabel.text = $"대상 영웅: {lead.Name} · 골드 {_econ.Resources.Gold}G · 에테르 {_econ.Resources.Ether}";
                SetPrimaryAction(true, "전환 → 마도서 연금 공방", true);

                // Card 0: Leader weapon Awaken / Enchant / Purify
                var wpn = _squad.FindItem(lead.EquippedWeaponId);
                _rowIds[0] = wpn != null ? wpn.Id : string.Empty;
                _rowExtra[0] = "leader_gear";
                if (wpn != null)
                {
                    string statusTag = wpn.IsCorrupted ? " [침식됨]" : string.Empty;
                    SetCard(0,
                        new Color(1f, 0.88f, 0.42f, 1f),
                        $"[장착 무기] {wpn.Name} +{wpn.EnhanceLevel} ★{wpn.AwakeningLevel}{statusTag}",
                        $"ATK +{wpn.BonusAtk} · 인챈트: {(string.IsNullOrEmpty(wpn.PrefixEnchantId) ? "없음" : wpn.PrefixEnchantId)}",
                        true, wpn.IsCorrupted ? "오염 정화" : $"각성 (★{wpn.AwakeningLevel + 1})", wpn.IsCorrupted || wpn.AwakeningLevel < 3,
                        true, "접두 인챈트 (350G)", !wpn.IsCorrupted && _econ.Resources.Gold >= 350);
                }
                else
                {
                    SetCard(0, Color.white, "[장착 무기 없음]", "아래 레시피로 무기를 단조하거나 용병 탭에서 장착하세요.", false, "", false, false, "", false);
                }

                // Cards 1..3: Forge Recipes
                int start = _pageIndex * 3;
                for (int slot = 1; slot < CardsPerPage; slot++)
                {
                    int rIdx = start + (slot - 1);
                    if (rIdx >= _equipRecipeList.Count) break;
                    var r = _equipRecipeList[rIdx];
                    _rowIds[slot] = r.Id;
                    _rowExtra[slot] = "equip_recipe";
                    SetCard(slot,
                        GetRarityColor(r.Rarity),
                        $"[T{r.Tier}] {r.Name}",
                        $"ATK +{r.Atk} · DEF +{r.Def} · HP +{r.Hp} · 제작비 {r.CostGold}G",
                        true, $"단조 ({r.CostGold}G)", _econ.Resources.Gold >= r.CostGold,
                        false, string.Empty, false);
                }
                return;
            }

            // Grimoire sub-mode
            int alcLv = Math.Max(1, _econ!.FindBuilding("alchemy")?.Level ?? 1);
            _totalPages = Math.Max(1, Mathf.CeilToInt(_bundle!.SkillRecipes.Count / 3f));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            if (headerTitleLabel != null) headerTitleLabel.text = $"에테르 연금 공방 — 숙련도·강화·레시피 (Lv.{alcLv})";
            if (summaryLabel != null) summaryLabel.text = $"{lead.Name}: 습득 {lead.LearnedSkillBookIds.Count}/6 · 연구중 {lead.StudyingSkillIds.Count}/4 · 에테르 {_econ.Resources.Ether}";
            SetPrimaryAction(true, "전환 → 장비 단조·각성", true);

            // Card 0: Owned book study OR learned skill enhance
            _rowExtra[0] = "grimoire_hero";
            if (_squad.OwnedSkillBookIds.Count > 0 && _bundle.SkillBooks.TryGetValue(_squad.OwnedSkillBookIds[0], out var book))
            {
                int curPct = lead.SkillMastery.TryGetValue(book.Id, out int pct) ? pct : 0;
                int gain = GrimoireEngine.GetMasteryGainPerBook(book.Rarity);
                _rowIds[0] = book.Id;
                SetCard(0,
                    new Color(0.68f, 0.90f, 1f, 1f),
                    $"[보유 비전서 연구] {book.Name} ({curPct}%)",
                    $"1권당 숙련 +{gain}% · 습득 슬롯 {lead.LearnedSkillBookIds.Count}/{GrimoireEngine.MaxMasteredSkills}",
                    true, "숙련 연구 (+1권)", true,
                    lead.LearnedSkillBookIds.Count > 0, "습득 스킬 강화", lead.LearnedSkillBookIds.Count > 0);
            }
            else if (lead.LearnedSkillBookIds.Count > 0)
            {
                string firstLearnedId = lead.LearnedSkillBookIds[0];
                int curLv = lead.SkillLevels.TryGetValue(firstLearnedId, out int slv) ? slv : 1;
                string bName = _bundle.SkillBooks.TryGetValue(firstLearnedId, out var lb) ? lb.Name : firstLearnedId;
                _rowIds[0] = firstLearnedId;
                SetCard(0,
                    new Color(0.75f, 0.95f, 0.78f, 1f),
                    $"[비전서 강화] {bName} (Lv.{curLv}/10)",
                    $"공방 Lv.{alcLv} 상한 Lv.{GrimoireEngine.GetAlchemyMaxEnhanceLevel(alcLv)} · 골드·에테르 소모",
                    false, string.Empty, false,
                    true, $"스킬 강화 Lv.{curLv + 1}", curLv < GrimoireEngine.GetAlchemyMaxEnhanceLevel(alcLv));
            }
            else
            {
                SetCard(0, Color.white, "[연구 가능한 비전서 없음]", "아래 레시피로 연금술 비전서를 제작하거나 서점에서 구매하세요.", false, "", false, false, "", false);
            }

            // Cards 1..3: Grimoire Craft Recipes (44)
            int rStart = _pageIndex * 3;
            for (int slot = 1; slot < CardsPerPage; slot++)
            {
                int rIdx = rStart + (slot - 1);
                if (rIdx >= _bundle.SkillRecipes.Count) break;
                var rec = _bundle.SkillRecipes[rIdx];
                bool hasRes = _econ.Resources.HasCosts(rec.Cost);
                _rowIds[slot] = rec.Id;
                _rowExtra[slot] = "skill_recipe";
                string costStr = FormatCostSummary(rec.Cost);
                SetCard(slot,
                    new Color(0.84f, 0.78f, 1f, 1f),
                    $"{rec.Name} (공방 Lv.{rec.ReqAlchemyLv}+)",
                    $"{rec.Skill.Name} · 비용: {costStr}",
                    true, "마도서 연성", hasRes,
                    false, string.Empty, false);
            }
        }

        private void RenderQuestsTab()
        {
            if (_quests == null) return;

            var ordered = new List<QuestRuntimeState>(_quests.Quests);
            ordered.Sort((a, b) => GetQuestSortOrder(a.Status).CompareTo(GetQuestSortOrder(b.Status)));

            _totalPages = Math.Max(1, Mathf.CeilToInt(ordered.Count / (float)CardsPerPage));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            int doneCount = 0;
            for (int i = 0; i < ordered.Count; i++) if (ordered[i].Status == QuestStatus.Claimed) doneCount++;
            string purStr = _quests.PurifiedFloors.Count > 0 ? string.Join(",", _quests.PurifiedFloors) : "없음";
            if (headerTitleLabel != null) headerTitleLabel.text = $"성채 퀘스트 · 에픽 분기 (완료 {doneCount}/{ordered.Count})";
            if (summaryLabel != null) summaryLabel.text = $"정화된 심연 층(보스 약화 0.85x): [{purStr}] · 골드 {_econ!.Resources.Gold}G";
            SetPrimaryAction(false, string.Empty, false);

            int start = _pageIndex * CardsPerPage;
            for (int i = 0; i < CardsPerPage; i++)
            {
                int idx = start + i;
                if (idx >= ordered.Count) break;
                var st = ordered[idx];
                var q = st.Definition;
                _rowIds[i] = q.Id;

                string statusBadge = st.Status switch
                {
                    QuestStatus.Completed => "[수령 가능]",
                    QuestStatus.Active => "[진행 중]",
                    QuestStatus.Claimed => "[완료]",
                    _ => "[잠김]"
                };
                Color borderCol = st.Status == QuestStatus.Completed
                    ? new Color(1f, 0.88f, 0.34f, 1f)
                    : (st.Status == QuestStatus.Active ? new Color(0.68f, 0.90f, 1f, 1f) : new Color(0.65f, 0.65f, 0.72f, 0.85f));

                bool hasEpicChoices = q.EpicChoices.Count >= 2;
                bool canClaim = st.Status == QuestStatus.Completed;
                if (hasEpicChoices)
                {
                    SetCard(i, borderCol,
                        $"{statusBadge} {q.Title}",
                        $"{q.Summary}",
                        true, "[내정 분기]", canClaim,
                        true, "[원정 분기]", canClaim);
                }
                else
                {
                    SetCard(i, borderCol,
                        $"{statusBadge} {q.Title}",
                        $"{q.Summary} (보상 {q.RewardGold}G / {q.RewardEther}E)",
                        true, canClaim ? "보상 수령" : (st.Status == QuestStatus.Claimed ? "수령 완료" : "진행 필요"), canClaim,
                        false, string.Empty, false);
                }
            }
        }

        private void RenderCodexTab()
        {
            if (_codex == null || _bundle == null) return;
            var total = _codex.GetTotalBonusSummary();
            _totalPages = Math.Max(1, Mathf.CeilToInt(_bundle.CodexEntries.Count / (float)CardsPerPage));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            if (headerTitleLabel != null)
                headerTitleLabel.text = $"심연 도감 · 회고록 컬렉션 ({total.CompletedCount}/{_bundle.CodexEntries.Count})";
            if (summaryLabel != null)
                summaryLabel.text = $"영구 누적: 공+{total.Atk} · 방+{total.Def} · HP+{total.Hp} · 유지비-{total.UpkeepDiscountPct:0}%";
            SetPrimaryAction(false, string.Empty, false);

            int start = _pageIndex * CardsPerPage;
            for (int i = 0; i < CardsPerPage; i++)
            {
                int idx = start + i;
                if (idx >= _bundle.CodexEntries.Count) break;
                var entry = _bundle.CodexEntries[idx];
                bool completed = _codex.CompletedIds.Contains(entry.Id);
                bool canSubmit = !completed && _codex.CanSubmit(entry.Id, _econ!);

                _rowIds[i] = entry.Id;
                string reqTxt = FormatCodexReq(entry);
                SetCard(i,
                    completed ? new Color(0.55f, 0.95f, 0.72f, 1f) : (canSubmit ? new Color(1f, 0.88f, 0.34f, 1f) : Color.white),
                    $"{entry.Name} {(completed ? "[수집 완료]" : "")}",
                    $"필요: {reqTxt}  ·  효과: {entry.Bonus.Label}",
                    true, completed ? "달성 완료" : "도감 납품", canSubmit,
                    false, string.Empty, false);
            }
        }

        private void WireListeners()
        {
            for (int i = 0; i < tabButtons.Length; i++)
            {
                int idx = i;
                Wire(tabButtons[idx], () => SelectTab(idx));
            }
            Wire(closeButton, Close);
            Wire(pagePrevButton, PrevPage);
            Wire(pageNextButton, NextPage);
            Wire(primaryActionButton, OnPrimaryActionClicked);

            for (int i = 0; i < cardActionAButtons.Length; i++)
            {
                int idx = i;
                Wire(cardActionAButtons[idx], () => OnCardAction(idx, isSecondary: false));
                Wire(cardActionBButtons[idx], () => OnCardAction(idx, isSecondary: true));
            }
        }

        private void OnPrimaryActionClicked()
        {
            if (_econ == null || _squad == null || _bundle == null) return;
            switch (_activeTab)
            {
                case 0:
                    if (_tavern != null && _tavern.RefreshPool(_econ, _squad, _bundle, _rng, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), freeRefresh: false))
                    {
                        _pageIndex = 0;
                        Refresh();
                        _onChanged?.Invoke("라운지 용병 후보를 갱신했습니다!");
                    }
                    else
                    {
                        _onChanged?.Invoke("갱신 골드가 부족합니다.");
                    }
                    break;
                case 1:
                    bool paused = _econ.ToggleBuildingPause("market");
                    Refresh();
                    _onChanged?.Invoke(paused ? "암시장 가동 일시 중지" : "암시장 가동 재개");
                    break;
                case 2:
                    if (_infirmary != null)
                    {
                        var rep = _infirmary.TickRecovery(30.0, _squad, _econ);
                        Refresh();
                        _onChanged?.Invoke($"병동 집중 치료: HP+{rep.HpHealedTotal}, MP+{rep.MpHealedTotal}");
                    }
                    break;
                case 3:
                    ToggleForgeGrimoireSubMode();
                    break;
            }
        }

        private void OnCardAction(int rowIndex, bool isSecondary)
        {
            if (_econ == null || _squad == null || _bundle == null || rowIndex < 0 || rowIndex >= 4) return;
            string rowId = _rowIds[rowIndex];
            if (string.IsNullOrEmpty(rowId)) return;

            switch (_activeTab)
            {
                case 0: // Hire candidate
                    if (_tavern != null)
                    {
                        var hired = _tavern.TryHireCandidate(rowId, _econ, _squad, _bundle);
                        if (hired != null)
                        {
                            _quests?.NotifyHeroHired(1);
                            Refresh();
                            _onChanged?.Invoke($"[{hired.Grade.ToUpperInvariant()}] {hired.Name} 영입 완료!");
                        }
                    }
                    break;
                case 1: // Buy or Sell 5
                    if (_market != null)
                    {
                        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                        bool ok = isSecondary
                            ? _market.TrySellResource(_econ, rowId, 5, now)
                            : _market.TryBuyResource(_econ, rowId, 5, now);
                        if (ok)
                        {
                            Refresh();
                            _onChanged?.Invoke(isSecondary ? $"{rowId} 5개 판매 완료!" : $"{rowId} 5개 구매 완료!");
                        }
                    }
                    break;
                case 2: // Admit or Discharge
                    if (_infirmary != null)
                    {
                        bool already = _infirmary.AdmittedHeroIds.Contains(rowId);
                        bool ok = already ? _infirmary.Discharge(rowId) : _infirmary.Admit(rowId, _squad, _econ);
                        if (ok)
                        {
                            Refresh();
                            _onChanged?.Invoke(already ? "용병 퇴원 완료" : "병동 입원 완료!");
                        }
                    }
                    break;
                case 3:
                    HandleForgeOrGrimoireCardAction(rowId, _rowExtra[rowIndex], isSecondary);
                    break;
                case 4: // Claim Quest (Epic branch or single)
                    if (_quests != null)
                    {
                        string? branch = isSecondary ? "expedition" : "domain";
                        if (_quests.TryClaimQuest(rowId, _econ, branch))
                        {
                            Refresh();
                            _onChanged?.Invoke("퀘스트 보상 수령 완료!");
                        }
                    }
                    break;
                case 5: // Submit Codex
                    if (_codex != null && _codex.TrySubmit(rowId, _econ))
                    {
                        Refresh();
                        _onChanged?.Invoke("도감 납품 완료! 영구 보너스가 적용되었습니다.");
                    }
                    break;
            }
        }

        private void HandleForgeOrGrimoireCardAction(string rowId, string modeTag, bool isSecondary)
        {
            if (_bundle == null || _econ == null || _squad == null) return;
            var party = _squad.GetActiveParty();
            var lead = party.Count > 0 ? party[0] : _squad.Roster[0];

            if (modeTag == "leader_gear")
            {
                var item = _squad.FindItem(rowId);
                if (item == null) return;
                bool ok;
                string msg;
                if (!isSecondary && item.IsCorrupted)
                {
                    ok = EquipmentEngine.TryPurify(item, _econ, _bundle.EquipmentCatalog);
                    msg = ok ? $"{item.Name} 오염 정화 완료!" : "정화 비용이 부족합니다.";
                }
                else if (!isSecondary)
                {
                    ok = EquipmentEngine.TryAwaken(item, _econ, _bundle.EquipmentCatalog);
                    msg = ok ? $"{item.Name} ★{item.AwakeningLevel} 각성 성공!" : "각성 비용이 부족하거나 최대치입니다.";
                }
                else
                {
                    ok = EquipmentEngine.TryEnchant(item, true, _bundle.EquipmentCatalog, _econ, _rng);
                    msg = ok ? $"{item.Name} 인챈트 성공!" : "인챈트 골드가 부족합니다.";
                }
                Refresh();
                _onChanged?.Invoke(msg);
                return;
            }

            if (modeTag == "equip_recipe")
            {
                int forgeLv = Math.Max(1, _econ.FindBuilding("blacksmith")?.Level ?? 1);
                var crafted = EquipmentEngine.TryCraftFromRecipe(rowId, _bundle.EquipmentCatalog, _econ, _squad, _rng, forgeLv);
                Refresh();
                _onChanged?.Invoke(crafted != null ? $"단조 완료: {crafted.Name}!" : "단조 골드가 부족합니다.");
                return;
            }

            if (modeTag == "skill_recipe")
            {
                var crafted = GrimoireEngine.TryCraftFromRecipe(rowId, _bundle, _econ, _squad, _rng);
                Refresh();
                _onChanged?.Invoke(crafted != null ? $"연성 성공: {crafted.Name}!" : "재료 부족 또는 연성 실패");
                return;
            }

            if (modeTag == "grimoire_hero")
            {
                if (!isSecondary && _bundle.SkillBooks.TryGetValue(rowId, out var book))
                {
                    var res = GrimoireEngine.StudySkillBook(lead, book, _squad);
                    Refresh();
                    _onChanged?.Invoke(res.Message);
                }
                else if (isSecondary && lead.LearnedSkillBookIds.Count > 0)
                {
                    var res = GrimoireEngine.TryEnhanceLearnedSkill(lead, lead.LearnedSkillBookIds[0], _econ, _rng);
                    Refresh();
                    _onChanged?.Invoke(res.Message);
                }
            }
        }

        private void SetPrimaryAction(bool active, string label, bool interactable)
        {
            if (primaryActionButton != null)
            {
                primaryActionButton.gameObject.SetActive(active);
                primaryActionButton.interactable = interactable;
            }
            if (primaryActionLabel != null) primaryActionLabel.text = label;
        }

        private void SetCard(
            int idx, Color borderColor, string title, string desc,
            bool showA, string labelA, bool interactA,
            bool showB, string labelB, bool interactB)
        {
            if (idx < 0 || idx >= cardRoots.Length) return;
            if (cardRoots[idx] != null) cardRoots[idx].SetActive(true);
            if (idx < cardBorders.Length && cardBorders[idx] != null)
            {
                cardBorders[idx].color = Color.Lerp(Color.white, borderColor, 0.25f);
            }
            if (idx < cardTitles.Length && cardTitles[idx] != null)
            {
                cardTitles[idx].text = title;
                cardTitles[idx].color = borderColor == Color.white ? new Color(1f, 0.90f, 0.42f, 1f) : borderColor;
            }
            if (idx < cardDescs.Length && cardDescs[idx] != null) cardDescs[idx].text = desc;

            if (idx < cardActionAButtons.Length && cardActionAButtons[idx] != null)
            {
                cardActionAButtons[idx].gameObject.SetActive(showA);
                cardActionAButtons[idx].interactable = interactA;
            }
            if (idx < cardActionALabels.Length && cardActionALabels[idx] != null) cardActionALabels[idx].text = labelA;

            if (idx < cardActionBButtons.Length && cardActionBButtons[idx] != null)
            {
                cardActionBButtons[idx].gameObject.SetActive(showB);
                cardActionBButtons[idx].interactable = interactB;
            }
            if (idx < cardActionBLabels.Length && cardActionBLabels[idx] != null) cardActionBLabels[idx].text = labelB;
        }

        private static string FormatCostSummary(Dictionary<string, int> cost)
        {
            var parts = new List<string>(cost.Count);
            foreach (var kv in cost)
            {
                string label = ResourceKoreanNames.TryGetValue(kv.Key, out var n) ? n : kv.Key;
                parts.Add($"{label} {kv.Value}");
            }
            return string.Join(" · ", parts);
        }

        private static string FormatCodexReq(CodexCollectionDef entry)
        {
            var parts = new List<string>(entry.Requirements.Count);
            for (int i = 0; i < entry.Requirements.Count; i++)
            {
                var r = entry.Requirements[i];
                parts.Add($"{r.Name} {r.Amount}");
            }
            return string.Join(", ", parts);
        }

        private static int GetQuestSortOrder(QuestStatus s) => s switch
        {
            QuestStatus.Completed => 0,
            QuestStatus.Active => 1,
            QuestStatus.Claimed => 2,
            _ => 3
        };

        private static Color GetGradeColor(string grade) => (grade ?? "rookie").ToLowerInvariant() switch
        {
            "veteran" => new Color(0.68f, 0.96f, 0.78f, 1f),
            "hero" => new Color(0.58f, 0.84f, 1f, 1f),
            "epic" => new Color(0.88f, 0.65f, 1f, 1f),
            "elite" => new Color(1f, 0.68f, 0.36f, 1f),
            "legend" => new Color(1f, 0.90f, 0.35f, 1f),
            _ => Color.white
        };

        private static Color GetRarityColor(EquipmentRarity r) => r switch
        {
            EquipmentRarity.Uncommon => new Color(0.70f, 0.96f, 0.80f, 1f),
            EquipmentRarity.Rare => new Color(0.65f, 0.86f, 1f, 1f),
            EquipmentRarity.Epic => new Color(0.90f, 0.72f, 1f, 1f),
            EquipmentRarity.Legendary => new Color(1f, 0.88f, 0.38f, 1f),
            _ => Color.white
        };

        private static void Wire(UnityEngine.UI.Button? btn, Action action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => action());
        }
    }
}
