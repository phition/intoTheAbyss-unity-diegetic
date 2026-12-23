#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Equipment;
using LimboTales.Core.Models;
using LimboTales.Core.Progression;
using LimboTales.Core.Squad;
using LimboTales.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Darkest Dungeon x Reverse:1999 interactive facility room:
    /// Upper 36% full-bleed stage (interior artwork, Live UV NPC, reactive dialogue,
    /// inline [증축] upgrade drawer, adjacent facility shuttle) + Lower 64% custom
    /// visual workbench where every card renders real portraits, weapons, books, or resource icons.
    /// </summary>
    public sealed class FacilityStageModalUI : MonoBehaviour
    {
        private const int CardsPerPage = 4;

        private static readonly string[] FacilityShuttleOrder =
        {
            "tavern", "blacksmith", "alchemy", "infirmary", "market", "production", "quests", "codex"
        };

        private static readonly string[] ProductionFacilityIds =
        {
            "lumberCamp", "quarry", "butchery", "cabin", "storage"
        };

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

        [Serializable]
        public sealed class VisualCardSlot
        {
            public GameObject? root;
            public Image? cardBorder;
            public Image? iconFrame;
            public Image? itemIcon;
            public TextMeshProUGUI? title;
            public TextMeshProUGUI? desc;
            public Button? actionA;
            public TextMeshProUGUI? actionALabel;
            public Button? actionB;
            public TextMeshProUGUI? actionBLabel;
        }

        [Header("Upper 36% Cinematic Stage")]
        [SerializeField] private Image? stageBgImage;
        [SerializeField] private Image? npcPortraitImage;
        [SerializeField] private Image? stageBorderFlash;
        [SerializeField] private TextMeshProUGUI? stageTitleLabel;
        [SerializeField] private TextMeshProUGUI? stageLevelBadge;
        [SerializeField] private TextMeshProUGUI? stageSubtitleLabel;
        [SerializeField] private TextMeshProUGUI? npcNameLabel;
        [SerializeField] private TextMeshProUGUI? npcDialogueLabel;
        [SerializeField] private Button? upgradeToggleButton;
        [SerializeField] private TextMeshProUGUI? upgradeToggleLabel;
        [SerializeField] private Button? prevFacilityButton;
        [SerializeField] private Button? nextFacilityButton;
        [SerializeField] private Button? closeButton;

        [Header("Darkest Dungeon Inline Upgrade Drawer")]
        [SerializeField] private GameObject? inlineUpgradePanel;
        [SerializeField] private TextMeshProUGUI? upgradeInfoTitle;
        [SerializeField] private TextMeshProUGUI? upgradeInfoEffect;
        [SerializeField] private TextMeshProUGUI? upgradeCostText;
        [SerializeField] private Button? upgradeConfirmButton;
        [SerializeField] private TextMeshProUGUI? upgradeConfirmLabel;
        [SerializeField] private Button? pauseToggleButton;
        [SerializeField] private TextMeshProUGUI? pauseToggleLabel;

        [Header("Lower 64% Custom Workbench")]
        [SerializeField] private Button[] subModeButtons = new Button[3];
        [SerializeField] private Image[] subModeBorders = new Image[3];
        [SerializeField] private TextMeshProUGUI[] subModeLabels = new TextMeshProUGUI[3];
        [SerializeField] private TextMeshProUGUI? summaryLabel;
        [SerializeField] private Button? primaryActionButton;
        [SerializeField] private TextMeshProUGUI? primaryActionLabel;
        [SerializeField] private Button? pagePrevButton;
        [SerializeField] private Button? pageNextButton;
        [SerializeField] private TextMeshProUGUI? pageLabel;
        [SerializeField] private VisualCardSlot[] cardSlots = new VisualCardSlot[4];

        private PrototypeDataBundle? _bundle;
        private CitadelArtCatalog? _catalog;
        private EconomySimulator? _econ;
        private SquadManager? _squad;
        private GraveyardManager? _graveyard;
        private MarketService? _market;
        private InfirmaryService? _infirmary;
        private TavernService? _tavern;
        private QuestManager? _quests;
        private CodexManager? _codex;
        private Action<string>? _onChanged;
        private Action<string?>? _onClosed;
        private readonly IRandomProvider _rng = new SystemRandomProvider();

        private string _activeFacilityKey = "tavern";
        private string _upgradeTargetBuildingId = "tavern";
        private int _subModeIndex;
        private int _pageIndex;
        private int _totalPages = 1;
        private bool _upgradeDrawerOpen;
        private string? _lastMutatedKey;
        private float _flashTimer;
        private readonly string[] _rowIds = new string[4];
        private readonly string[] _rowExtra = new string[4];
        private List<EquipmentRecipeDef> _equipRecipeList = new List<EquipmentRecipeDef>();

        public bool IsOpen => gameObject.activeSelf;
        public string ActiveFacilityKey => _activeFacilityKey;

        public void Initialize(
            PrototypeDataBundle bundle,
            CitadelArtCatalog? catalog,
            EconomySimulator econ,
            SquadManager squad,
            GraveyardManager graveyard,
            MarketService market,
            InfirmaryService infirmary,
            TavernService tavern,
            QuestManager quests,
            CodexManager codex,
            Action<string> onChanged,
            Action<string?>? onClosed = null)
        {
            _bundle = bundle;
            _catalog = catalog;
            _econ = econ;
            _squad = squad;
            _graveyard = graveyard;
            _market = market;
            _infirmary = infirmary;
            _tavern = tavern;
            _quests = quests;
            _codex = codex;
            _onChanged = onChanged;
            _onClosed = onClosed;

            _equipRecipeList = new List<EquipmentRecipeDef>(_bundle.EquipmentCatalog.Recipes.Values);
            _equipRecipeList.Sort((a, b) => a.Tier != b.Tier ? a.Tier.CompareTo(b.Tier) : a.CostGold.CompareTo(b.CostGold));

            WireListeners();
            if (inlineUpgradePanel != null) inlineUpgradePanel.SetActive(false);
            gameObject.SetActive(false);
        }

        public void AssignUiReferences(
            Image stBg, Image npcImg, Image borderFlash,
            TextMeshProUGUI stTitle, TextMeshProUGUI stLv, TextMeshProUGUI stSub,
            TextMeshProUGUI npcName, TextMeshProUGUI npcDlg,
            Button upgToggle, TextMeshProUGUI upgToggleLbl,
            Button prevFac, Button nextFac, Button clsBtn,
            GameObject upgPanel, TextMeshProUGUI upgTitle, TextMeshProUGUI upgEff, TextMeshProUGUI upgCost,
            Button upgConfirm, TextMeshProUGUI upgConfirmLbl,
            Button pauseBtn, TextMeshProUGUI pauseLbl,
            Button[] subBtns, Image[] subBdrs, TextMeshProUGUI[] subLbls,
            TextMeshProUGUI sumLbl, Button primBtn, TextMeshProUGUI primLbl,
            Button pPrev, Button pNext, TextMeshProUGUI pLbl,
            VisualCardSlot[] slots)
        {
            stageBgImage = stBg;
            npcPortraitImage = npcImg;
            stageBorderFlash = borderFlash;
            stageTitleLabel = stTitle;
            stageLevelBadge = stLv;
            stageSubtitleLabel = stSub;
            npcNameLabel = npcName;
            npcDialogueLabel = npcDlg;
            upgradeToggleButton = upgToggle;
            upgradeToggleLabel = upgToggleLbl;
            prevFacilityButton = prevFac;
            nextFacilityButton = nextFac;
            closeButton = clsBtn;
            inlineUpgradePanel = upgPanel;
            upgradeInfoTitle = upgTitle;
            upgradeInfoEffect = upgEff;
            upgradeCostText = upgCost;
            upgradeConfirmButton = upgConfirm;
            upgradeConfirmLabel = upgConfirmLbl;
            pauseToggleButton = pauseBtn;
            pauseToggleLabel = pauseLbl;
            subModeButtons = subBtns;
            subModeBorders = subBdrs;
            subModeLabels = subLbls;
            summaryLabel = sumLbl;
            primaryActionButton = primBtn;
            primaryActionLabel = primLbl;
            pagePrevButton = pPrev;
            pageNextButton = pNext;
            pageLabel = pLbl;
            cardSlots = slots;
        }

        public void Open(string facilityKey, int initialSubMode = 0)
        {
            _activeFacilityKey = NormalizeFacilityKey(facilityKey);
            _upgradeTargetBuildingId = ResolveBuildingIdForFacility(_activeFacilityKey);
            _subModeIndex = Mathf.Max(0, initialSubMode);
            _pageIndex = 0;
            _upgradeDrawerOpen = false;
            _lastMutatedKey = null;
            if (inlineUpgradePanel != null) inlineUpgradePanel.SetActive(false);

            gameObject.SetActive(true);
            Refresh();
        }

        public void SetUpgradeDrawerOpen(bool open)
        {
            _upgradeDrawerOpen = open;
            if (inlineUpgradePanel != null) inlineUpgradePanel.SetActive(open);
            RefreshInlineUpgradeDrawer();
        }

        public void Close()
        {
            _upgradeDrawerOpen = false;
            if (inlineUpgradePanel != null) inlineUpgradePanel.SetActive(false);
            gameObject.SetActive(false);
            string? mutated = _lastMutatedKey;
            _lastMutatedKey = null;
            _onClosed?.Invoke(mutated);
        }

        private void Update()
        {
            if (_flashTimer > 0f && stageBorderFlash != null)
            {
                _flashTimer = Mathf.Max(0f, _flashTimer - Time.unscaledDeltaTime);
                float a = Mathf.Sin((_flashTimer / 0.55f) * Mathf.PI) * 0.85f;
                stageBorderFlash.color = new Color(1f, 0.86f, 0.36f, a);
            }
        }

        public void Refresh()
        {
            if (_bundle == null || _econ == null || _squad == null) return;

            RenderStageHeader();
            RenderInlineUpgradeDrawerIfOpen();

            for (int i = 0; i < cardSlots.Length; i++)
            {
                _rowIds[i] = string.Empty;
                _rowExtra[i] = string.Empty;
                if (cardSlots[i].root != null) cardSlots[i].root!.SetActive(false);
            }

            switch (_activeFacilityKey)
            {
                case "tavern": RenderTavernWorkbench(); break;
                case "blacksmith": RenderForgeWorkbench(); break;
                case "alchemy": RenderAlchemyWorkbench(); break;
                case "infirmary": RenderInfirmaryWorkbench(); break;
                case "market": RenderMarketWorkbench(); break;
                case "production": RenderProductionWorkbench(); break;
                case "quests": RenderQuestsWorkbench(); break;
                case "codex": RenderCodexWorkbench(); break;
            }

            if (pageLabel != null) pageLabel.text = $"{_pageIndex + 1} / {Math.Max(1, _totalPages)}";
            if (pagePrevButton != null) pagePrevButton.interactable = _pageIndex > 0;
            if (pageNextButton != null) pageNextButton.interactable = _pageIndex + 1 < _totalPages;
        }

        private void RenderStageHeader()
        {
            bool warmth = _econ!.BonfireWarmthActive;
            int wounded = CountWoundedHeroes();
            int readyQ = CountReadyQuests();

            string title;
            string subtitle;
            string bgKey;
            string npcKey;
            string npcTitle;
            string dialogue;
            bool supportsUpgrade = true;

            switch (_activeFacilityKey)
            {
                case "tavern":
                    title = "방랑자의 라운지";
                    subtitle = "6등급 가중 용병 계약 · 방랑 모험가 영입";
                    bgKey = "menu_tavern";
                    npcKey = "npc_lloyd";
                    npcTitle = "수호대장 로이드";
                    dialogue = warmth
                        ? "성화 온기 덕분에 믿음직한 용병들이 라운지에 모여들고 있습니다."
                        : "성화가 식어 지원자가 적군. 목재를 공헌해 성화부터 지피는 편이 좋겠소.";
                    break;
                case "blacksmith":
                    title = "심연의 병기창";
                    subtitle = "장비 단조 42종 · 각성 · 접두 인챈트 · 침식 정화";
                    bgKey = "menu_forge";
                    npcKey = "npc_vulcanus";
                    npcTitle = "대장장이 불카누스";
                    dialogue = "뜨거운 모루 위에서 제련한 강철만이 심연의 비늘을 뚫을 수 있다네!";
                    break;
                case "alchemy":
                    title = "에테르 연금 공방";
                    subtitle = "비전서 연구 · 스킬 Lv.1~10 강화 · 44종 레시피";
                    bgKey = "menu_alchemy";
                    npcKey = "npc_alyssa";
                    npcTitle = "연금술사 알리샤";
                    dialogue = $"공방 마력 안정화 완료! 에테르 {_econ.Resources.Ether}개로 비전서를 연성해 볼까요?";
                    break;
                case "infirmary":
                    title = "생체 복원 병동";
                    subtitle = "부상 대원 입원 · 사경 트라우마 치유 · MP 복구";
                    bgKey = "menu_infirmary";
                    npcKey = "npc_valkyria";
                    npcTitle = "성녀 발키리아";
                    dialogue = wounded > 0
                        ? $"부상 입은 대원이 {wounded}명 있습니다. 어서 병상에 눕혀 성광으로 치료합시다."
                        : "병동의 모든 대원이 건강한 상태입니다. 성화의 축복이 함께하길.";
                    break;
                case "market":
                    int mktLv = Math.Max(1, _econ.FindBuilding("market")?.Level ?? 1);
                    var perks = MarketService.GetMarketPerks(mktLv);
                    title = "황혼의 암시장";
                    subtitle = $"Lv.{mktLv} 특전: 매입 -{perks.BuyDiscountPct}% · 매각 +{perks.SellBonusPct}%";
                    bgKey = "menu_market";
                    npcKey = "npc_chief_advisor";
                    npcTitle = "방주 전략 참모";
                    dialogue = "28종 희귀 물자의 암시장 시세가 갱신되었습니다. 부족한 재료를 확보하십시오.";
                    break;
                case "production":
                    title = "방주 생산지구 · 중앙 병참고";
                    subtitle = "벌채소 · 광맥 · 정제소 · 안식처 · 중앙 창고 관리";
                    bgKey = GetProductionPreviewBgKey(_upgradeTargetBuildingId);
                    npcKey = "npc_ark_ai";
                    npcTitle = "고대 방주 제어 코어";
                    dialogue = warmth
                        ? "성화 온기 +15% 생산 가속 가동 중. 모든 채집 시설이 정상 출력 중입니다."
                        : "성화 비활성 상태. 생산 효율 복구를 위해 성화 점화를 권장합니다.";
                    break;
                case "quests":
                    title = "지휘관 퀘스트 · 작전 지령실";
                    subtitle = $"에픽 2분기 선택 · 심연 층 정화 ({readyQ}건 수령 가능)";
                    bgKey = "menu_quests";
                    npcKey = "portrait_t1_scholar";
                    npcTitle = "수석 오퍼레이터 일레인";
                    dialogue = readyQ > 0
                        ? $"지휘관님, {readyQ}건의 임무 보고가 도착했습니다. 보상을 결산해 주세요."
                        : "다음 작전 목표를 브리핑해 드릴까요? 방주 재건이 순조롭습니다.";
                    supportsUpgrade = false;
                    break;
                default:
                    title = "심연의 백과 · 회고록";
                    subtitle = "81종 유물/재료 도감 납품 · 영구 파티 능력치 누적";
                    bgKey = "menu_codex";
                    npcKey = "npc_chief_advisor";
                    npcTitle = "방주 기록관";
                    dialogue = "심연에서 회수한 유물과 마물 기록을 봉안하면 전 원정대에 영구 가호가 깃듭니다.";
                    supportsUpgrade = false;
                    break;
            }

            var bld = _econ.FindBuilding(_upgradeTargetBuildingId);
            int curLv = bld?.Level ?? 1;

            if (stageBgImage != null && _catalog != null)
            {
                var bg = _catalog.GetInterior(bgKey) ?? _catalog.exteriorStillSprite;
                if (bg != null)
                {
                    stageBgImage.sprite = bg;
                    stageBgImage.color = warmth ? Color.white : new Color(0.76f, 0.82f, 0.96f, 1f);
                }
            }

            if (npcPortraitImage != null && _catalog != null)
            {
                var npcSp = _catalog.GetNpc(npcKey) ?? _catalog.GetPortrait(npcKey);
                npcPortraitImage.gameObject.SetActive(npcSp != null);
                if (npcSp != null)
                {
                    npcPortraitImage.sprite = npcSp;
                    if (_catalog.livePortraitMaterial != null)
                    {
                        npcPortraitImage.material = _catalog.livePortraitMaterial;
                    }
                }
            }

            if (stageTitleLabel != null) stageTitleLabel.text = title;
            if (stageSubtitleLabel != null) stageSubtitleLabel.text = subtitle;
            if (stageLevelBadge != null)
            {
                stageLevelBadge.gameObject.SetActive(supportsUpgrade);
                stageLevelBadge.text = bld != null && !bld.Unlocked && bld.Level <= 0 ? "미건설" : $"Lv.{curLv}";
            }
            if (npcNameLabel != null) npcNameLabel.text = npcTitle;
            if (npcDialogueLabel != null) npcDialogueLabel.text = $"\"{dialogue}\"";

            if (upgradeToggleButton != null) upgradeToggleButton.gameObject.SetActive(supportsUpgrade);
            if (upgradeToggleLabel != null) upgradeToggleLabel.text = _upgradeDrawerOpen ? "증축 닫기" : "[+] 시설 증축";
        }

        private void RenderInlineUpgradeDrawerIfOpen()
        {
            if (inlineUpgradePanel != null) inlineUpgradePanel.SetActive(_upgradeDrawerOpen);
            if (_upgradeDrawerOpen) RefreshInlineUpgradeDrawer();
        }

        private void RefreshInlineUpgradeDrawer()
        {
            if (_econ == null) return;
            var b = _econ.FindBuilding(_upgradeTargetBuildingId);
            if (b == null) return;

            int targetLv = b.Level + 1;
            _econ.GetUpgradeCost(b, out int wc, out int sc, out int gc);
            bool milestoneOk = _econ.CheckGlobalMilestoneGate(b.Id, targetLv, out string blocker);
            bool canAfford = milestoneOk && _econ.Resources.Wood >= wc && _econ.Resources.Stone >= sc && _econ.Resources.Gold >= gc;
            int buildSec = EconomySimulator.GetCanonicalConstructionDurationSec(targetLv);
            string verb = !b.Unlocked && b.Level <= 0 ? "건설" : $"Lv.{b.Level} → Lv.{targetLv}";
            var upkeep = _econ.GetBuildingUpkeep(b.Id, targetLv);
            string synergyTag = GetActiveSynergyTag(b.Id);
            string statusTag = b.IsPaused ? " · [휴업]" : (b.MaxLevel > b.Level ? $" · [강등 Lv.{b.Level}↓]" : string.Empty);

            if (upgradeInfoTitle != null) upgradeInfoTitle.text = $"{b.Name} · {verb} ({buildSec}s){statusTag}";
            if (upgradeInfoEffect != null)
            {
                string upTxt = upkeep.IsFree ? "유지비 없음" : $"유지 -{upkeep.PrimaryAmount} {upkeep.PrimaryResource}";
                string gateTxt = milestoneOk ? string.Empty : $" · 잠금: {blocker}";
                upgradeInfoEffect.text = $"{upTxt}{synergyTag}{gateTxt}";
            }
            if (upgradeCostText != null)
            {
                upgradeCostText.text = $"목 {wc} · 석 {sc} · {gc}G";
                upgradeCostText.color = canAfford ? new Color(0.55f, 0.96f, 0.72f, 1f) : new Color(0.96f, 0.56f, 0.52f, 1f);
            }
            if (upgradeConfirmButton != null) upgradeConfirmButton.interactable = canAfford;
            if (upgradeConfirmLabel != null) upgradeConfirmLabel.text = !milestoneOk ? "잠김" : (!b.Unlocked && b.Level <= 0 ? "착공" : "증축");

            if (pauseToggleButton != null) pauseToggleButton.gameObject.SetActive(b.Unlocked);
            if (pauseToggleLabel != null) pauseToggleLabel.text = b.IsPaused ? "재개" : "휴업";
        }

        private string GetActiveSynergyTag(string buildingId)
        {
            if (_econ == null) return string.Empty;
            string id = buildingId.ToLowerInvariant();
            if ((_econ.FindBuilding("butchery")?.Level ?? 0) >= 5 && (id == "cabin" || id == "infirmary" || id == "market" || id == "alchemy"))
                return " · 식량 -30%";
            if ((_econ.FindBuilding("market")?.Level ?? 0) >= 5 && (id == "blacksmith" || id == "tavern" || id == "alchemy" || id == "infirmary"))
                return " · 골드 -25%";
            if ((_econ.FindBuilding("alchemy")?.Level ?? 0) >= 6 && (id == "sanctuary" || id == "blacksmith" || id == "arenagate"))
                return " · 에테르 -25%";
            return string.Empty;
        }

        private void RenderTavernWorkbench()
        {
            SetSubModes(new[] { "용병 영입 후보", "영입 안내" }, _subModeIndex);

            var tavLv = Math.Max(1, _econ!.FindBuilding("tavern")?.Level ?? 1);
            if (_tavern != null && _tavern.Candidates.Count == 0)
            {
                _tavern.RefreshPool(_econ, _squad!, _bundle!, _rng, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), freeRefresh: true);
            }

            int count = _tavern != null ? _tavern.Candidates.Count : 0;
            _totalPages = Math.Max(1, Mathf.CeilToInt(count / (float)CardsPerPage));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            if (summaryLabel != null)
                summaryLabel.text = $"보유 용병 {_squad!.Roster.Count}명 · 보유 골드 {_econ.Resources.Gold}G · 주점 Lv.{tavLv} 6등급 가중";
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
                Sprite? portrait = _catalog?.GetPortrait(c.ClassId);
                SetCard(i,
                    GetGradeColor(c.Grade),
                    portrait,
                    $"[{c.Grade.ToUpperInvariant()}] {c.Name} · {clsName} ({(c.Gender == "female" ? "여" : "남")})",
                    $"특성: {c.TraitName}  |  HP {c.EstimatedHp} / ATK {c.EstimatedAtk} / DEF {c.EstimatedDef}",
                    true, $"계약 서명 ({c.HireCostGold}G)", canAfford,
                    false, string.Empty, false);
            }
        }

        private void RenderForgeWorkbench()
        {
            SetSubModes(new[] { "장비 단조 (42)", "모루 각성·정화" }, _subModeIndex);

            var party = _squad!.GetActiveParty();
            var lead = party.Count > 0 ? party[0] : _squad.Roster[0];

            if (_subModeIndex == 0)
            {
                _totalPages = Math.Max(1, Mathf.CeilToInt(_equipRecipeList.Count / (float)CardsPerPage));
                _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

                if (summaryLabel != null)
                    summaryLabel.text = $"대표 대장공 대상: {lead.Name} · 골드 {_econ!.Resources.Gold}G · 철광 {_econ.Resources.Iron}";
                SetPrimaryAction(true, "모루 각성·정화로 전환", true);

                int start = _pageIndex * CardsPerPage;
                for (int slot = 0; slot < CardsPerPage; slot++)
                {
                    int rIdx = start + slot;
                    if (rIdx >= _equipRecipeList.Count) break;
                    var r = _equipRecipeList[rIdx];
                    _rowIds[slot] = r.Id;
                    _rowExtra[slot] = "equip_recipe";

                    Sprite? icon = ResolveEquipmentSprite(r.Slot.ToString(), r.Name);
                    SetCard(slot,
                        GetRarityColor(r.Rarity),
                        icon,
                        $"[T{r.Tier}] {r.Name}",
                        $"ATK+{r.Atk} · DEF+{r.Def} · HP+{r.Hp}",
                        true, $"단조 {r.CostGold}G", _econ!.Resources.Gold >= r.CostGold,
                        false, string.Empty, false);
                }
            }
            else
            {
                _totalPages = 1;
                _pageIndex = 0;
                if (summaryLabel != null)
                    summaryLabel.text = $"{lead.Name} 장비 · {_econ!.Resources.Gold}G · 에테르 {_econ.Resources.Ether}";
                SetPrimaryAction(true, "장비 단조", true);

                string?[] itemIds = { lead.EquippedWeaponId, lead.EquippedArmorId, lead.EquippedAccessoryId };
                string[] slotTitles = { "무기", "방어구", "장신구" };
                for (int s = 0; s < itemIds.Length; s++)
                {
                    string itemId = itemIds[s] ?? string.Empty;
                    var gear = string.IsNullOrEmpty(itemId) ? null : _squad.FindItem(itemId);
                    if (gear == null)
                    {
                        SetCard(s, new Color(0.45f, 0.48f, 0.55f, 0.9f), _catalog?.GetIcon("anvil"),
                            $"[{slotTitles[s]}] 미장착", "병영/단조에서 장착",
                            false, "", false, false, "", false);
                        continue;
                    }

                    _rowIds[s] = gear.Id;
                    _rowExtra[s] = "leader_gear";
                    string tag = gear.IsCorrupted ? " [침식]" : string.Empty;
                    Sprite? icon = ResolveEquipmentSprite(slotTitles[s], gear.Name);
                    SetCard(s,
                        new Color(1f, 0.86f, 0.38f, 1f),
                        icon,
                        $"[{slotTitles[s]}] {gear.Name} +{gear.EnhanceLevel} ★{gear.AwakeningLevel}{tag}",
                        $"ATK+{gear.BonusAtk} · DEF+{gear.BonusDef} · 접두:{(string.IsNullOrEmpty(gear.PrefixEnchantId) ? "-" : gear.PrefixEnchantId)}",
                        true, gear.IsCorrupted ? "정화" : $"각성 ★{gear.AwakeningLevel + 1}", gear.IsCorrupted || gear.AwakeningLevel < 3,
                        true, "인챈트 350G", !gear.IsCorrupted && _econ!.Resources.Gold >= 350);
                }
            }
        }

        private void RenderAlchemyWorkbench()
        {
            SetSubModes(new[] { "비전서 연성 (44)", "연구·스킬 강화" }, _subModeIndex);

            var party = _squad!.GetActiveParty();
            var lead = party.Count > 0 ? party[0] : _squad.Roster[0];
            int alcLv = Math.Max(1, _econ!.FindBuilding("alchemy")?.Level ?? 1);

            if (_subModeIndex == 0)
            {
                _totalPages = Math.Max(1, Mathf.CeilToInt(_bundle!.SkillRecipes.Count / (float)CardsPerPage));
                _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

                if (summaryLabel != null)
                    summaryLabel.text = $"{lead.Name}: 습득 {lead.LearnedSkillBookIds.Count}/6 · 에테르 {_econ.Resources.Ether} · 공방 Lv.{alcLv}";
                SetPrimaryAction(true, "연구·강화 슬롯 보기", true);

                int rStart = _pageIndex * CardsPerPage;
                for (int slot = 0; slot < CardsPerPage; slot++)
                {
                    int rIdx = rStart + slot;
                    if (rIdx >= _bundle.SkillRecipes.Count) break;
                    var rec = _bundle.SkillRecipes[rIdx];
                    bool hasRes = _econ.Resources.HasCosts(rec.Cost);
                    _rowIds[slot] = rec.Id;
                    _rowExtra[slot] = "skill_recipe";

                    Sprite? icon = _catalog?.GetIcon("book_flame_cleave") ?? _catalog?.GetIcon("alchemy");
                    SetCard(slot,
                        new Color(0.45f, 0.88f, 0.96f, 1f),
                        icon,
                        $"{rec.Name} (공방 Lv.{rec.ReqAlchemyLv}+)",
                        $"{rec.Skill.Name}  |  재료: {FormatCostSummary(rec.Cost)}",
                        true, "마법진 연성", hasRes,
                        false, string.Empty, false);
                }
            }
            else
            {
                _totalPages = 1;
                _pageIndex = 0;
                if (summaryLabel != null)
                    summaryLabel.text = $"보유 비전서 {_squad.OwnedSkillBookIds.Count}권 · 강화 상한 Lv.{GrimoireEngine.GetAlchemyMaxEnhanceLevel(alcLv)}";
                SetPrimaryAction(true, "레시피 연성으로 전환", true);

                int slot = 0;
                for (int bIdx = 0; bIdx < _squad.OwnedSkillBookIds.Count && slot < 2; bIdx++)
                {
                    if (!_bundle!.SkillBooks.TryGetValue(_squad.OwnedSkillBookIds[bIdx], out var book)) continue;
                    int curPct = lead.SkillMastery.TryGetValue(book.Id, out int pct) ? pct : 0;
                    int gain = GrimoireEngine.GetMasteryGainPerBook(book.Rarity);
                    _rowIds[slot] = book.Id;
                    _rowExtra[slot] = "study_book";
                    SetCard(slot,
                        new Color(0.68f, 0.90f, 1f, 1f),
                        _catalog?.GetIcon("book_abyssal_hex") ?? _catalog?.GetIcon("alchemy"),
                        $"[보유 비전서] {book.Name} ({curPct}%)",
                        $"1권 연구 시 숙련 +{gain}% · {lead.Name} 전수 대기",
                        true, "숙련 연구 (+1)", true,
                        false, "", false);
                    slot++;
                }

                for (int lIdx = 0; lIdx < lead.LearnedSkillBookIds.Count && slot < CardsPerPage; lIdx++)
                {
                    string sid = lead.LearnedSkillBookIds[lIdx];
                    int curLv = lead.SkillLevels.TryGetValue(sid, out int slv) ? slv : 1;
                    string bName = _bundle!.SkillBooks.TryGetValue(sid, out var lb) ? lb.Name : sid;
                    _rowIds[slot] = sid;
                    _rowExtra[slot] = "enhance_skill";
                    SetCard(slot,
                        new Color(0.55f, 0.95f, 0.72f, 1f),
                        _catalog?.GetIcon("book_thunderbolt") ?? _catalog?.GetIcon("alchemy"),
                        $"[습득 스킬] {bName} (Lv.{curLv}/10)",
                        $"공방 Lv.{alcLv} 상한 Lv.{GrimoireEngine.GetAlchemyMaxEnhanceLevel(alcLv)}",
                        true, $"비전 강화 Lv.{curLv + 1}", curLv < GrimoireEngine.GetAlchemyMaxEnhanceLevel(alcLv),
                        false, "", false);
                    slot++;
                }

                if (slot == 0)
                {
                    SetCard(0, Color.white, _catalog?.GetIcon("alchemy"),
                        "[연구·강화 대상 없음]", "마도서 레시피에서 비전서를 연성해 연구를 시작하세요.",
                        false, "", false, false, "", false);
                }
            }
        }

        private void RenderInfirmaryWorkbench()
        {
            SetSubModes(Array.Empty<string>(), 0);

            int infLv = _econ!.FindBuilding("infirmary")?.Level ?? 0;
            int effLv = Math.Max(1, infLv);
            int beds = InfirmaryService.GetBedCapacity(effLv);
            int admitted = _infirmary != null ? _infirmary.AdmittedHeroIds.Count : 0;

            _totalPages = Math.Max(1, Mathf.CeilToInt(_squad!.Roster.Count / (float)CardsPerPage));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            if (summaryLabel != null)
                summaryLabel.text = $"병상 가동 {admitted}/{beds} · 보유 에테르 {_econ.Resources.Ether} · Lv.{effLv} (Lv.4+ MP 회복)";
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
                Color cardCol = h.HasTrauma
                    ? new Color(1f, 0.50f, 0.52f, 1f)
                    : (isAdmitted ? new Color(0.45f, 0.96f, 0.72f, 1f) : new Color(0.76f, 0.86f, 1f, 1f));

                SetCard(i,
                    cardCol,
                    _catalog?.GetPortrait(h.ClassId),
                    $"[침상 {i + 1}] {h.Name} (Lv.{h.Level}){traumaTag}",
                    $"HP {curHp}/{stats.Hp} · MP {curMp}/{stats.Mp}  |  {(isAdmitted ? "성광 치료 중" : (needsCare ? "치료 권장" : "정상 컨디션"))}",
                    true, isAdmitted ? "퇴원" : "병상 배정", isAdmitted || (needsCare && admitted < beds),
                    false, string.Empty, false);
            }
        }

        private void RenderMarketWorkbench()
        {
            SetSubModes(Array.Empty<string>(), 0);

            var mktBld = _econ!.FindBuilding("market");
            int mktLv = Math.Max(1, mktBld?.Level ?? 1);
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            _totalPages = Mathf.CeilToInt(TradeableResourceKeys.Length / (float)CardsPerPage);
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            if (summaryLabel != null)
                summaryLabel.text = $"창고 상한 Basic {_econ.GetMaxResourceCapacity("wood")} · 골드 {_econ.Resources.Gold}G · 5개 단위 시세 거래";
            SetPrimaryAction(true, mktBld != null && mktBld.IsPaused ? "시설 가동 재개" : "일시 정지", mktBld != null && mktBld.Unlocked);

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
                int buy5 = _market.GetBuyUnitPrice(key, mktLv) * 5;
                int sell5 = _market.GetSellUnitPrice(key, mktLv) * 5;

                _rowIds[i] = key;
                SetCard(i,
                    new Color(0.78f, 0.66f, 0.96f, 1f),
                    _catalog?.GetIcon(key) ?? _catalog?.GetIcon("market"),
                    $"{kName}  (보유 {owned}/{cap})",
                    $"재고 {st.Current}/{st.Max}  |  5개 매입 {buy5}G · 매각 +{sell5}G",
                    true, $"구매5 ({buy5}G)", !st.IsSoldOut && st.Current >= 5 && _econ.Resources.Gold >= buy5,
                    true, $"판매5 (+{sell5}G)", owned >= 5);
            }
        }

        private void RenderProductionWorkbench()
        {
            SetSubModes(new[] { "인프라 5시설", "성화 · 공헌" }, _subModeIndex);

            if (_subModeIndex == 0)
            {
                _totalPages = Mathf.CeilToInt(ProductionFacilityIds.Length / (float)CardsPerPage);
                _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

                if (summaryLabel != null)
                    summaryLabel.text = $"목 {_econ!.Resources.Wood} · 석 {_econ!.Resources.Stone} · 철 {_econ!.Resources.Iron} · 식 {_econ!.Resources.Food}";
                int nextBfCost = _econ!.GetNextBonfireStackWoodCost();
                SetPrimaryAction(true, _econ.BonfireWarmthActive ? $"연장 +30s (목{nextBfCost})" : $"장작 {_econ.BonfireWarmthStacks}/5 (목{nextBfCost})", _econ.Resources.Wood >= nextBfCost);

                int start = _pageIndex * CardsPerPage;
                for (int i = 0; i < CardsPerPage; i++)
                {
                    int idx = start + i;
                    if (idx >= ProductionFacilityIds.Length) break;
                    string bid = ProductionFacilityIds[idx];
                    var b = _econ.FindBuilding(bid);
                    if (b == null) continue;

                    _rowIds[i] = bid;
                    _rowExtra[i] = "prod_facility";
                    _econ.GetUpgradeCost(b, out int wc, out int sc, out int gc);
                    bool milestoneOk = _econ.CheckGlobalMilestoneGate(bid, b.Level + 1, out string blocker);
                    bool canAfford = milestoneOk && _econ.Resources.Wood >= wc && _econ.Resources.Stone >= sc && _econ.Resources.Gold >= gc;
                    bool isSelected = string.Equals(_upgradeTargetBuildingId, bid, StringComparison.OrdinalIgnoreCase);
                    string stateTag = b.IsPaused ? " · 휴업" : (b.MaxLevel > b.Level ? " · 강등↓" : string.Empty);

                    SetCard(i,
                        isSelected ? new Color(1f, 0.88f, 0.34f, 1f) : new Color(0.55f, 0.92f, 0.72f, 1f),
                        _catalog?.GetIcon(bid) ?? _catalog?.GetIcon("storage"),
                        $"{b.Name} Lv.{b.Level}{stateTag}",
                        milestoneOk ? $"목{wc} · 석{sc} · {gc}G" : $"잠김: {blocker}",
                        true, !milestoneOk ? "잠김" : (b.Level <= 0 ? "건설" : "증축"), canAfford,
                        true, "선택", true);
                }
            }
            else
            {
                _totalPages = 1;
                _pageIndex = 0;
                int nextBfCost = _econ!.GetNextBonfireStackWoodCost();
                if (summaryLabel != null)
                    summaryLabel.text = _econ.BonfireWarmthActive
                        ? $"점화 {(int)_econ.BonfireWarmthSecondsRemaining}s · 충전 {_econ.BonfireDailyCharges}/5 · 목 {_econ.Resources.Wood}"
                        : $"장작 {_econ.BonfireWarmthStacks}/5 · 충전 {_econ.BonfireDailyCharges}/5 · 목 {_econ.Resources.Wood}";
                SetPrimaryAction(true, _econ.BonfireWarmthActive ? $"연장 +30s (목{nextBfCost})" : $"장작 투입 (목{nextBfCost})", _econ.Resources.Wood >= nextBfCost);

                var bf = _econ.FindBuilding("bonfire");
                if (bf != null)
                {
                    _rowIds[0] = "bonfire";
                    _rowExtra[0] = "bonfire_kindle";
                    SetCard(0,
                        new Color(1f, 0.65f, 0.25f, 1f),
                        _catalog?.GetIcon("bonfire"),
                        $"성화 Lv.{bf.Level} · {_econ.BonfireWarmthStacks}/5스택",
                        "5스택(75목재) = 300s 온기 (+15% 생산)",
                        true, _econ.BonfireWarmthActive ? $"연장 (목{nextBfCost})" : $"투입 (목{nextBfCost})", _econ.Resources.Wood >= nextBfCost,
                        false, "", false);
                }

                var rep = _econ.CalculateOfflineSettlement(3600, applyToResources: false);
                _rowIds[1] = "offline_collect";
                _rowExtra[1] = "collect_tick";
                SetCard(1,
                    new Color(0.75f, 0.92f, 1f, 1f),
                    _catalog?.GetIcon("storage"),
                    "긴급 생산 징수 (1시간분 정산 시뮬레이션)",
                    $"예상 획득: 골드 +{rep.GoldGained} · 목재 +{rep.WoodGained} · 석재 +{rep.StoneGained}",
                    true, "보급품 징수", true,
                    false, "", false);
            }
        }

        private void RenderQuestsWorkbench()
        {
            SetSubModes(Array.Empty<string>(), 0);
            if (_quests == null) return;

            var ordered = new List<QuestRuntimeState>(_quests.Quests);
            ordered.Sort((a, b) => GetQuestSortOrder(a.Status).CompareTo(GetQuestSortOrder(b.Status)));

            _totalPages = Math.Max(1, Mathf.CeilToInt(ordered.Count / (float)CardsPerPage));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            int doneCount = 0;
            for (int i = 0; i < ordered.Count; i++) if (ordered[i].Status == QuestStatus.Claimed) doneCount++;
            string purStr = _quests.PurifiedFloors.Count > 0 ? string.Join(",", _quests.PurifiedFloors) : "없음";
            if (summaryLabel != null)
                summaryLabel.text = $"완료 {doneCount}/{ordered.Count} · 정화된 심연 층(보스 약화 0.85x): [{purStr}]";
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
                Sprite? qIcon = _catalog?.GetIcon("quests");
                if (hasEpicChoices)
                {
                    SetCard(i, borderCol, qIcon,
                        $"{statusBadge} {q.Title}",
                        q.Summary,
                        true, "[내정 분기]", canClaim,
                        true, "[원정 분기]", canClaim);
                }
                else
                {
                    SetCard(i, borderCol, qIcon,
                        $"{statusBadge} {q.Title}",
                        $"{q.Summary} (보상 {q.RewardGold}G / {q.RewardEther}E)",
                        true, canClaim ? "보상 수령" : (st.Status == QuestStatus.Claimed ? "수령 완료" : "진행 필요"), canClaim,
                        false, string.Empty, false);
                }
            }
        }

        private void RenderCodexWorkbench()
        {
            SetSubModes(Array.Empty<string>(), 0);
            if (_codex == null || _bundle == null) return;

            var total = _codex.GetTotalBonusSummary();
            _totalPages = Math.Max(1, Mathf.CeilToInt(_bundle.CodexEntries.Count / (float)CardsPerPage));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _totalPages - 1);

            if (summaryLabel != null)
                summaryLabel.text = $"수집 {total.CompletedCount}/{_bundle.CodexEntries.Count} · 영구 누적 공+{total.Atk} 방+{total.Def} HP+{total.Hp} 유지비-{total.UpkeepDiscountPct:0}%";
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
                SetCard(i,
                    completed ? new Color(0.55f, 0.95f, 0.72f, 1f) : (canSubmit ? new Color(1f, 0.88f, 0.34f, 1f) : new Color(0.76f, 0.82f, 0.92f, 1f)),
                    _catalog?.GetIcon("codex"),
                    $"{entry.Name} {(completed ? "[봉안 완료]" : "")}",
                    $"필요: {FormatCodexReq(entry)}  |  영구 효과: {entry.Bonus.Label}",
                    true, completed ? "달성 완료" : "도감 납품", canSubmit,
                    false, string.Empty, false);
            }
        }

        private void WireListeners()
        {
            Wire(closeButton, Close);
            Wire(prevFacilityButton, () => StepShuttle(-1));
            Wire(nextFacilityButton, () => StepShuttle(+1));
            Wire(upgradeToggleButton, () => SetUpgradeDrawerOpen(!_upgradeDrawerOpen));
            Wire(upgradeConfirmButton, OnConfirmInlineUpgrade);
            Wire(pauseToggleButton, OnToggleBuildingPause);
            Wire(pagePrevButton, () => { if (_pageIndex > 0) { _pageIndex--; Refresh(); } });
            Wire(pageNextButton, () => { if (_pageIndex + 1 < _totalPages) { _pageIndex++; Refresh(); } });
            Wire(primaryActionButton, OnPrimaryActionClicked);

            for (int i = 0; i < subModeButtons.Length; i++)
            {
                int idx = i;
                Wire(subModeButtons[idx], () => { _subModeIndex = idx; _pageIndex = 0; Refresh(); });
            }

            for (int i = 0; i < cardSlots.Length; i++)
            {
                int idx = i;
                Wire(cardSlots[idx].actionA, () => OnCardAction(idx, isSecondary: false));
                Wire(cardSlots[idx].actionB, () => OnCardAction(idx, isSecondary: true));
            }
        }

        private void StepShuttle(int delta)
        {
            int idx = Array.IndexOf(FacilityShuttleOrder, _activeFacilityKey);
            if (idx < 0) idx = 0;
            int next = (idx + delta + FacilityShuttleOrder.Length) % FacilityShuttleOrder.Length;
            _activeFacilityKey = FacilityShuttleOrder[next];
            _upgradeTargetBuildingId = ResolveBuildingIdForFacility(_activeFacilityKey);
            _subModeIndex = 0;
            _pageIndex = 0;
            _upgradeDrawerOpen = false;
            if (inlineUpgradePanel != null) inlineUpgradePanel.SetActive(false);
            Refresh();
        }

        private void OnConfirmInlineUpgrade()
        {
            if (_econ == null) return;
            if (_econ.TryUpgradeBuilding(_upgradeTargetBuildingId))
            {
                var b = _econ.FindBuilding(_upgradeTargetBuildingId);
                _quests?.NotifyBuildingBuilt(_upgradeTargetBuildingId, b?.Level ?? 1);
                int builtCount = 0;
                for (int i = 0; i < _econ.Buildings.Count; i++)
                {
                    if (_econ.Buildings[i].Unlocked || _econ.Buildings[i].Level > 0) builtCount++;
                }
                _quests?.NotifyCoreBuildingsCount(builtCount);
                _lastMutatedKey = _activeFacilityKey;
                _flashTimer = 0.55f;
                Refresh();
                _onChanged?.Invoke($"{b?.Name ?? _upgradeTargetBuildingId} Lv.{b?.Level ?? 1} 증축 완료!");
            }
            else
            {
                _onChanged?.Invoke("증축에 필요한 목재·석재·골드가 부족합니다.");
            }
        }

        private void OnToggleBuildingPause()
        {
            if (_econ == null) return;
            bool paused = _econ.ToggleBuildingPause(_upgradeTargetBuildingId);
            _lastMutatedKey = _activeFacilityKey;
            Refresh();
            _onChanged?.Invoke(paused ? "시설 가동 일시 정지" : "시설 가동 재개");
        }

        private void OnPrimaryActionClicked()
        {
            if (_econ == null || _squad == null || _bundle == null) return;
            switch (_activeFacilityKey)
            {
                case "tavern":
                    if (_tavern != null && _tavern.RefreshPool(_econ, _squad, _bundle, _rng, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), freeRefresh: false))
                    {
                        _pageIndex = 0;
                        Refresh();
                        _onChanged?.Invoke("라운지 용병 계약 후보를 갱신했습니다.");
                    }
                    else _onChanged?.Invoke("갱신 골드가 부족합니다.");
                    break;
                case "blacksmith":
                case "alchemy":
                    _subModeIndex = _subModeIndex == 0 ? 1 : 0;
                    _pageIndex = 0;
                    Refresh();
                    break;
                case "infirmary":
                    if (_infirmary != null)
                    {
                        var rep = _infirmary.TickRecovery(30.0, _squad, _econ);
                        _lastMutatedKey = "infirmary";
                        Refresh();
                        _onChanged?.Invoke($"병동 집중 치료 완료: HP+{rep.HpHealedTotal}, MP+{rep.MpHealedTotal}");
                    }
                    break;
                case "market":
                    OnToggleBuildingPause();
                    break;
                case "production":
                    if (_econ.TryStokeBonfireCanonical(out string bfMsg))
                    {
                        _lastMutatedKey = "bonfire";
                        _flashTimer = 0.55f;
                        Refresh();
                        _onChanged?.Invoke(bfMsg);
                    }
                    else _onChanged?.Invoke(bfMsg);
                    break;
            }
        }

        private void OnCardAction(int rowIndex, bool isSecondary)
        {
            if (_econ == null || _squad == null || _bundle == null || rowIndex < 0 || rowIndex >= 4) return;
            string rowId = _rowIds[rowIndex];
            if (string.IsNullOrEmpty(rowId)) return;

            switch (_activeFacilityKey)
            {
                case "tavern":
                    if (_tavern != null)
                    {
                        var hired = _tavern.TryHireCandidate(rowId, _econ, _squad, _bundle);
                        if (hired != null)
                        {
                            _quests?.NotifyHeroHired(1);
                            _lastMutatedKey = "tavern";
                            _flashTimer = 0.55f;
                            Refresh();
                            _onChanged?.Invoke($"[{hired.Grade.ToUpperInvariant()}] {hired.Name} 계약 영입 완료!");
                        }
                    }
                    break;

                case "blacksmith":
                    if (_rowExtra[rowIndex] == "equip_recipe")
                    {
                        int forgeLv = Math.Max(1, _econ.FindBuilding("blacksmith")?.Level ?? 1);
                        var crafted = EquipmentEngine.TryCraftFromRecipe(rowId, _bundle.EquipmentCatalog, _econ, _squad, _rng, forgeLv);
                        if (crafted != null) _lastMutatedKey = "blacksmith";
                        _flashTimer = crafted != null ? 0.55f : 0f;
                        Refresh();
                        _onChanged?.Invoke(crafted != null ? $"단조 완료: {crafted.Name}!" : "단조 골드가 부족합니다.");
                    }
                    else if (_rowExtra[rowIndex] == "leader_gear")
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
                            msg = ok ? $"{item.Name} 접두 인챈트 완료!" : "인챈트 골드가 부족합니다.";
                        }
                        if (ok) { _lastMutatedKey = "blacksmith"; _flashTimer = 0.55f; }
                        Refresh();
                        _onChanged?.Invoke(msg);
                    }
                    break;

                case "alchemy":
                    var party = _squad.GetActiveParty();
                    var lead = party.Count > 0 ? party[0] : _squad.Roster[0];
                    if (_rowExtra[rowIndex] == "skill_recipe")
                    {
                        var crafted = GrimoireEngine.TryCraftFromRecipe(rowId, _bundle, _econ, _squad, _rng);
                        if (crafted != null) { _lastMutatedKey = "alchemy"; _flashTimer = 0.55f; }
                        Refresh();
                        _onChanged?.Invoke(crafted != null ? $"연성 성공: {crafted.Name}!" : "재료 부족 또는 연성 실패");
                    }
                    else if (_rowExtra[rowIndex] == "study_book" && _bundle.SkillBooks.TryGetValue(rowId, out var book))
                    {
                        var res = GrimoireEngine.StudySkillBook(lead, book, _squad);
                        _lastMutatedKey = "alchemy";
                        Refresh();
                        _onChanged?.Invoke(res.Message);
                    }
                    else if (_rowExtra[rowIndex] == "enhance_skill")
                    {
                        var res = GrimoireEngine.TryEnhanceLearnedSkill(lead, rowId, _econ, _rng);
                        _lastMutatedKey = "alchemy";
                        _flashTimer = 0.45f;
                        Refresh();
                        _onChanged?.Invoke(res.Message);
                    }
                    break;

                case "infirmary":
                    if (_infirmary != null)
                    {
                        bool already = _infirmary.AdmittedHeroIds.Contains(rowId);
                        bool ok = already ? _infirmary.Discharge(rowId) : _infirmary.Admit(rowId, _squad, _econ);
                        if (ok)
                        {
                            _lastMutatedKey = "infirmary";
                            Refresh();
                            _onChanged?.Invoke(already ? "병상 퇴원 완료" : "병상 입원 배정 완료!");
                        }
                    }
                    break;

                case "market":
                    if (_market != null)
                    {
                        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                        bool ok = isSecondary
                            ? _market.TrySellResource(_econ, rowId, 5, now)
                            : _market.TryBuyResource(_econ, rowId, 5, now);
                        if (ok)
                        {
                            _lastMutatedKey = "market";
                            Refresh();
                            _onChanged?.Invoke(isSecondary ? $"{rowId} 5개 매각 완료!" : $"{rowId} 5개 매입 완료!");
                        }
                    }
                    break;

                case "production":
                    if (_rowExtra[rowIndex] == "prod_facility")
                    {
                        _upgradeTargetBuildingId = rowId;
                        if (isSecondary)
                        {
                            Refresh();
                            _onChanged?.Invoke($"{_econ.FindBuilding(rowId)?.Name ?? rowId} 선택됨");
                        }
                        else if (_econ.TryUpgradeBuilding(rowId))
                        {
                            var b = _econ.FindBuilding(rowId);
                            _quests?.NotifyBuildingBuilt(rowId, b?.Level ?? 1);
                            int builtCount = 0;
                            for (int i = 0; i < _econ.Buildings.Count; i++)
                            {
                                if (_econ.Buildings[i].Unlocked || _econ.Buildings[i].Level > 0) builtCount++;
                            }
                            _quests?.NotifyCoreBuildingsCount(builtCount);
                            _lastMutatedKey = "production";
                            _flashTimer = 0.55f;
                            Refresh();
                            _onChanged?.Invoke($"{b?.Name ?? rowId} Lv.{b?.Level ?? 1} 완공!");
                        }
                        else
                        {
                            _onChanged?.Invoke("증축 자원이 부족합니다.");
                        }
                    }
                    else if (_rowExtra[rowIndex] == "bonfire_kindle")
                    {
                        if (_econ.TryStokeBonfireCanonical(out string stokeMsg))
                        {
                            _lastMutatedKey = "bonfire";
                            _flashTimer = 0.55f;
                            Refresh();
                        }
                        _onChanged?.Invoke(stokeMsg);
                    }
                    else if (_rowExtra[rowIndex] == "collect_tick")
                    {
                        var rep = _econ.CalculateOfflineSettlement(3600, applyToResources: true);
                        _lastMutatedKey = "production";
                        _flashTimer = 0.45f;
                        Refresh();
                        _onChanged?.Invoke($"긴급 징수: +{rep.GoldGained}G / 목{rep.WoodGained} / 석{rep.StoneGained}");
                    }
                    break;

                case "quests":
                    if (_quests != null)
                    {
                        string? branch = isSecondary ? "expedition" : "domain";
                        if (_quests.TryClaimQuest(rowId, _econ, branch))
                        {
                            _lastMutatedKey = "quests";
                            _flashTimer = 0.55f;
                            Refresh();
                            _onChanged?.Invoke("작전 보고 보상 수령 완료!");
                        }
                    }
                    break;

                case "codex":
                    if (_codex != null && _codex.TrySubmit(rowId, _econ))
                    {
                        _lastMutatedKey = "codex";
                        _flashTimer = 0.55f;
                        Refresh();
                        _onChanged?.Invoke("도감 봉안 완료! 영구 파티 보너스가 상승했습니다.");
                    }
                    break;
            }
        }

        private void SetSubModes(string[] labels, int activeIdx)
        {
            for (int i = 0; i < subModeButtons.Length; i++)
            {
                bool show = i < labels.Length;
                if (subModeButtons[i] != null) subModeButtons[i].gameObject.SetActive(show);
                if (!show) continue;
                if (i < subModeLabels.Length && subModeLabels[i] != null)
                {
                    subModeLabels[i].text = labels[i];
                    subModeLabels[i].color = i == activeIdx ? new Color(1f, 0.90f, 0.40f, 1f) : new Color(0.84f, 0.87f, 0.94f, 1f);
                }
                if (i < subModeBorders.Length && subModeBorders[i] != null)
                {
                    subModeBorders[i].color = i == activeIdx
                        ? new Color(1f, 0.84f, 0.34f, 1f)
                        : new Color(0.32f, 0.34f, 0.42f, 0.9f);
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
            int idx, Color borderColor, Sprite? itemSprite, string title, string desc,
            bool showA, string labelA, bool interactA,
            bool showB, string labelB, bool interactB)
        {
            if (idx < 0 || idx >= cardSlots.Length) return;
            var slot = cardSlots[idx];
            if (slot.root != null) slot.root.SetActive(true);
            if (slot.cardBorder != null) slot.cardBorder.color = Color.Lerp(Color.white, borderColor, 0.30f);
            if (slot.iconFrame != null) slot.iconFrame.color = borderColor;
            if (slot.itemIcon != null)
            {
                slot.itemIcon.enabled = itemSprite != null;
                if (itemSprite != null)
                {
                    slot.itemIcon.sprite = itemSprite;
                    slot.itemIcon.color = Color.white;
                }
            }
            if (slot.title != null)
            {
                slot.title.text = title;
                slot.title.color = borderColor == Color.white ? new Color(1f, 0.90f, 0.42f, 1f) : borderColor;
            }
            if (slot.desc != null) slot.desc.text = desc;

            if (slot.actionA != null)
            {
                slot.actionA.gameObject.SetActive(showA);
                slot.actionA.interactable = interactA;
            }
            if (slot.actionALabel != null) slot.actionALabel.text = labelA;

            if (slot.actionB != null)
            {
                slot.actionB.gameObject.SetActive(showB);
                slot.actionB.interactable = interactB;
            }
            if (slot.actionBLabel != null) slot.actionBLabel.text = labelB;
        }

        private int CountWoundedHeroes()
        {
            if (_squad == null) return 0;
            int cnt = 0;
            for (int i = 0; i < _squad.Roster.Count; i++)
            {
                var h = _squad.Roster[i];
                var s = _squad.ComputeHeroStats(h, _graveyard);
                int hp = h.CurrentHp < 0 ? s.Hp : h.CurrentHp;
                if (h.HasTrauma || hp < s.Hp) cnt++;
            }
            return cnt;
        }

        private int CountReadyQuests()
        {
            if (_quests == null) return 0;
            int cnt = 0;
            for (int i = 0; i < _quests.Quests.Count; i++)
            {
                if (_quests.Quests[i].Status == QuestStatus.Completed) cnt++;
            }
            return cnt;
        }

        private Sprite? ResolveEquipmentSprite(string? slotName, string? itemName)
        {
            if (_catalog == null) return null;
            string combined = $"{slotName} {itemName}".ToLowerInvariant();
            if (combined.Contains("창") || combined.Contains("spear") || combined.Contains("lance")) return _catalog.GetIcon("forge_t3_spear");
            if (combined.Contains("활") || combined.Contains("bow")) return _catalog.GetIcon("forge_t3_bow");
            if (combined.Contains("단검") || combined.Contains("dagger")) return _catalog.GetIcon("forge_t3_dagger");
            if (combined.Contains("총") || combined.Contains("gun") || combined.Contains("rifle")) return _catalog.GetIcon("forge_t3_gun");
            if (combined.Contains("지팡이") || combined.Contains("staff") || combined.Contains("완드")) return _catalog.GetIcon("forge_t3_staff");
            if (combined.Contains("로브") || combined.Contains("robe")) return _catalog.GetIcon("forge_t3_robe");
            if (combined.Contains("가죽") || combined.Contains("leather")) return _catalog.GetIcon("forge_t3_leather_armor");
            if (combined.Contains("갑옷") || combined.Contains("판금") || combined.Contains("방어")) return _catalog.GetIcon("forge_t3_plate_armor");
            if (combined.Contains("반지") || combined.Contains("ring")) return _catalog.GetIcon("forge_t3_ring");
            if (combined.Contains("부적") || combined.Contains("아뮬렛")) return _catalog.GetIcon("forge_t3_amulet");
            if (combined.Contains("목걸이") || combined.Contains("장신")) return _catalog.GetIcon("forge_t3_necklace");
            return _catalog.GetIcon("forge_t3_sword") ?? _catalog.GetIcon("anvil");
        }

        private static string GetProductionPreviewBgKey(string bid) => bid.ToLowerInvariant() switch
        {
            "lumbercamp" => "menu_lumber_camp",
            "quarry" => "menu_quarry",
            "butchery" => "menu_butchery",
            "cabin" => "menu_cabin",
            _ => "menu_storage"
        };

        private static string NormalizeFacilityKey(string key) => (key ?? string.Empty).ToLowerInvariant() switch
        {
            "forge" or "blacksmith" => "blacksmith",
            "grimoire" or "alchemy" => "alchemy",
            "lounge" or "tavern" => "tavern",
            "ward" or "infirmary" => "infirmary",
            "lumbercamp" or "quarry" or "butchery" or "cabin" or "storage" or "production" => "production",
            "quest" or "quests" => "quests",
            "codex" => "codex",
            "market" => "market",
            _ => "tavern"
        };

        private static string ResolveBuildingIdForFacility(string facilityKey) => facilityKey switch
        {
            "blacksmith" => "blacksmith",
            "alchemy" => "alchemy",
            "infirmary" => "infirmary",
            "market" => "market",
            "production" => "lumberCamp",
            _ => "tavern"
        };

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
            QuestStatus.Locked => 2,
            _ => 3
        };

        private static Color GetGradeColor(string grade) => (grade ?? "rookie").ToLowerInvariant() switch
        {
            "veteran" or "u2" or "uc" => new Color(0.68f, 0.96f, 0.78f, 1f),
            "hero" or "r" => new Color(0.58f, 0.84f, 1f, 1f),
            "epic" or "e" => new Color(0.88f, 0.65f, 1f, 1f),
            "elite" or "u" => new Color(1f, 0.68f, 0.36f, 1f),
            "legend" or "l" => new Color(1f, 0.90f, 0.35f, 1f),
            _ => new Color(0.84f, 0.86f, 0.92f, 1f)
        };

        private static Color GetRarityColor(EquipmentRarity r) => r switch
        {
            EquipmentRarity.Uncommon => new Color(0.70f, 0.96f, 0.80f, 1f),
            EquipmentRarity.Rare => new Color(0.65f, 0.86f, 1f, 1f),
            EquipmentRarity.Epic => new Color(0.90f, 0.72f, 1f, 1f),
            EquipmentRarity.Legendary => new Color(1f, 0.88f, 0.38f, 1f),
            _ => new Color(0.84f, 0.86f, 0.92f, 1f)
        };

        private static void Wire(Button? btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(action);
        }
    }
}
