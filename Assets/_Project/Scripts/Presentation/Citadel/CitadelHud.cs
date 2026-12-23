#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Exploration;
using LimboTales.Core.Localization;
using LimboTales.Core.Progression;
using TMPro;
using UnityEngine;

namespace LimboTales.Presentation.Citadel
{
    public sealed class CitadelHud : MonoBehaviour
    {
        [Header("Top Resource Header (0.92 .. 1.00)")]
        [SerializeField] private TextMeshProUGUI? woodLabel;
        [SerializeField] private TextMeshProUGUI? stoneLabel;
        [SerializeField] private TextMeshProUGUI? ironLabel;
        [SerializeField] private TextMeshProUGUI? goldLabel;
        [SerializeField] private TextMeshProUGUI? etherLabel;
        [SerializeField] private TextMeshProUGUI? bonfireBadgeLabel;
        [SerializeField] private UnityEngine.UI.Button? muteButton;
        [SerializeField] private TextMeshProUGUI? muteButtonLabel;

        [Header("Banner")]
        [SerializeField] private GameObject? bannerRoot;
        [SerializeField] private TextMeshProUGUI? bannerText;

        [Header("Expedition CTA & Collect Strip (0.40 .. 0.48)")]
        [SerializeField] private UnityEngine.UI.Button? floorPrevButton;
        [SerializeField] private TextMeshProUGUI? floorSelectLabel;
        [SerializeField] private UnityEngine.UI.Button? floorNextButton;
        [SerializeField] private UnityEngine.UI.Button? launchExpeditionButton;
        [SerializeField] private UnityEngine.UI.Button? collectButton;

        [Header("Facility Context Drawer (0.08 .. 0.40)")]
        [SerializeField] private UnityEngine.UI.Button[] districtButtons = new UnityEngine.UI.Button[3];
        [SerializeField] private UnityEngine.UI.Image[] districtBorders = new UnityEngine.UI.Image[3];
        [SerializeField] private UnityEngine.UI.Button[] facilitySlotButtons = new UnityEngine.UI.Button[5];
        [SerializeField] private UnityEngine.UI.Image[] facilitySlotBorders = new UnityEngine.UI.Image[5];
        [SerializeField] private TextMeshProUGUI[] facilitySlotLabels = new TextMeshProUGUI[5];
        [SerializeField] private TextMeshProUGUI? selectedTitleText;
        [SerializeField] private TextMeshProUGUI? selectedDescText;
        [SerializeField] private TextMeshProUGUI? upgradeCostText;
        [SerializeField] private UnityEngine.UI.Button? upgradeButton;
        [SerializeField] private TextMeshProUGUI? upgradeButtonLabel;
        [SerializeField] private UnityEngine.UI.Button? kindleBonfireButton;

        [Header("Bottom 5-Tab Navigation Bar (0.00 .. 0.08)")]
        [SerializeField] private UnityEngine.UI.Button[] navButtons = new UnityEngine.UI.Button[5];

        [Header("Sprint 2-3 Polish: Preset, Localization & Offline Receipt")]
        [SerializeField] private UnityEngine.UI.Button? languageButton;
        [SerializeField] private TextMeshProUGUI? languageButtonLabel;
        [SerializeField] private UnityEngine.UI.Button? supplyPresetButton;
        [SerializeField] private TextMeshProUGUI? supplyPresetLabel;
        [SerializeField] private TextMeshProUGUI? launchExpeditionLabel;
        [SerializeField] private TextMeshProUGUI? collectButtonLabel;
        [SerializeField] private TextMeshProUGUI? kindleBonfireLabel;
        [SerializeField] private TextMeshProUGUI[] districtLabels = new TextMeshProUGUI[3];
        [SerializeField] private TextMeshProUGUI[] navLabels = new TextMeshProUGUI[5];
        [SerializeField] private GameObject? offlineReceiptModal;
        [SerializeField] private TextMeshProUGUI? receiptTitleLabel;
        [SerializeField] private TextMeshProUGUI? receiptElapsedLabel;
        [SerializeField] private TextMeshProUGUI? receiptWarmthLabel;
        [SerializeField] private TextMeshProUGUI? receiptLootLabel;
        [SerializeField] private UnityEngine.UI.Button? receiptClaimButton;
        [SerializeField] private TextMeshProUGUI? receiptClaimLabel;

        [Header("Commercial UI Extensions")]
        [SerializeField] private bool useCompactResourceNumbers;
        [SerializeField] private UnityEngine.UI.Image[] facilityUpgradeDots = new UnityEngine.UI.Image[5];
        [SerializeField] private TextMeshProUGUI[] facilityTierBadges = new TextMeshProUGUI[5];
        [SerializeField] private UnityEngine.UI.Image[] navActiveIndicators = new UnityEngine.UI.Image[5];
        [SerializeField] private UnityEngine.UI.Button? qualityButton;
        [SerializeField] private TextMeshProUGUI? qualityButtonLabel;

        [Header("Wave 1-3 Content Hub Quick Rail & Facility Action")]
        [SerializeField] private UnityEngine.UI.Button[] quickHubButtons = new UnityEngine.UI.Button[4];
        [SerializeField] private TextMeshProUGUI[] quickHubLabels = new TextMeshProUGUI[4];
        [SerializeField] private UnityEngine.UI.Button? facilityActionButton;
        [SerializeField] private TextMeshProUGUI? facilityActionLabel;

        [Header("Darkest Hamlet Exterior Integration")]
        [SerializeField] private GameObject[] legacyClutterObjects = Array.Empty<GameObject>();
        [SerializeField] private UnityEngine.UI.Image[] resourceIconImages = new UnityEngine.UI.Image[6];

        [Header("Recommendation D: 3-Anchor Master Dock")]
        [SerializeField] private GameObject? masterDockRoot;
        [SerializeField] private GameObject? legacyNavBarRoot;
        [SerializeField] private UnityEngine.UI.Button? dockExploreButton;
        [SerializeField] private TextMeshProUGUI? dockExploreSubLabel;
        [SerializeField] private UnityEngine.UI.Button? dockCenterHubButton;
        [SerializeField] private TextMeshProUGUI? dockCenterHubLabel;
        [SerializeField] private UnityEngine.UI.Button? dockGateButton;
        [SerializeField] private UnityEngine.UI.Button? compactSquadButton;

        public bool IsOfflineReceiptOpen => offlineReceiptModal != null && offlineReceiptModal.activeSelf;

        public TMP_FontAsset? PrimaryFont => woodLabel != null ? woodLabel.font : null;
        public Transform? RootCanvasTransform => GetComponentInParent<Canvas>()?.transform;

        public void AttachResourceHeaderTap(UnityEngine.Events.UnityAction onTap)
        {
            if (woodLabel == null) return;
            var headerTransform = woodLabel.transform.parent != null ? woodLabel.transform.parent : woodLabel.transform;
            if (headerTransform.parent != null && headerTransform.parent.name.Contains("Header"))
            {
                headerTransform = headerTransform.parent;
            }
            var btn = headerTransform.GetComponent<UnityEngine.UI.Button>();
            if (btn == null)
            {
                var img = headerTransform.GetComponent<UnityEngine.UI.Image>();
                if (img == null)
                {
                    img = headerTransform.gameObject.AddComponent<UnityEngine.UI.Image>();
                    img.color = new Color(0f, 0f, 0f, 0f);
                }
                btn = headerTransform.gameObject.AddComponent<UnityEngine.UI.Button>();
                btn.transition = UnityEngine.UI.Selectable.Transition.None;
            }
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(onTap);
        }

        private readonly string[] _slotBuildingIds = new string[5];
        private CitadelDirector? _director;
        private float _bannerTimer;

        public void BindDirector(CitadelDirector director)
        {
            _director = director;

            Wire(muteButton, () => _director?.ToggleMute());
            Wire(floorPrevButton, () => _director?.ChangeExpeditionFloor(-1));
            Wire(floorNextButton, () => _director?.ChangeExpeditionFloor(1));
            Wire(launchExpeditionButton, () => _director?.OnLaunchExpedition());
            Wire(collectButton, () => _director?.OnCollectProduction());
            Wire(upgradeButton, () => _director?.OnUpgradeSelectedBuilding());
            Wire(kindleBonfireButton, () => _director?.OnKindleBonfire());
            Wire(languageButton, () => _director?.CycleLanguage());
            Wire(supplyPresetButton, () => _director?.CycleSupplyPreset());
            Wire(receiptClaimButton, () => _director?.OnClaimOfflineReceipt());
            Wire(qualityButton, () => _director?.ToggleGraphicsQuality());
            Wire(facilityActionButton, () => _director?.OnOpenSelectedFacilityAction());
            Wire(dockExploreButton, () => _director?.OnLaunchExpedition());
            Wire(dockCenterHubButton, () => _director?.OnMasterHubDockClicked());
            Wire(dockGateButton, () => _director?.OnNavTabClicked(3));
            Wire(compactSquadButton, () => _director?.OnNavTabClicked(1));

            int[] quickTabs = { 4, 5, 0, 3 };
            for (int i = 0; i < quickHubButtons.Length && i < quickTabs.Length; i++)
            {
                int t = quickTabs[i];
                Wire(quickHubButtons[i], () => _director?.OpenContentHub(t));
            }

            string[] districts = { "생산", "군사", "외곽" };
            for (int i = 0; i < districtButtons.Length && i < districts.Length; i++)
            {
                string d = districts[i];
                Wire(districtButtons[i], () => _director?.SelectDistrict(d));
            }

            for (int i = 0; i < facilitySlotButtons.Length; i++)
            {
                int idx = i;
                Wire(facilitySlotButtons[idx], () =>
                {
                    if (!string.IsNullOrEmpty(_slotBuildingIds[idx]))
                    {
                        _director?.SelectBuilding(_slotBuildingIds[idx]);
                    }
                });
            }

            for (int i = 0; i < navButtons.Length; i++)
            {
                int tabIdx = i;
                Wire(navButtons[tabIdx], () => _director?.OnNavTabClicked(tabIdx));
            }

            if (bannerRoot != null) bannerRoot.SetActive(false);
            if (offlineReceiptModal != null) offlineReceiptModal.SetActive(false);
        }

        public void ShowOfflineReceipt(OfflineSettlementReport report, AppLanguage lang)
        {
            if (offlineReceiptModal == null) return;
            int totalMinutes = Mathf.Max(1, Mathf.FloorToInt((float)(report.CappedSeconds / 60.0)));
            int hrs = totalMinutes / 60;
            int mins = totalMinutes % 60;
            string elapsedStr = hrs > 0 ? $"{hrs}h {mins}m" : $"{mins}m";

            if (receiptTitleLabel != null) receiptTitleLabel.text = LocalizationTable.Get("receipt_title", lang);
            if (receiptElapsedLabel != null) receiptElapsedLabel.text = $"{LocalizationTable.Get("receipt_elapsed", lang)}: {elapsedStr}";
            if (receiptWarmthLabel != null)
            {
                receiptWarmthLabel.text = report.BonfireWarmthApplied
                    ? LocalizationTable.Get("receipt_warmth_on", lang)
                    : LocalizationTable.Get("receipt_warmth_off", lang);
                receiptWarmthLabel.color = report.BonfireWarmthApplied ? new Color(1f, 0.78f, 0.28f, 1f) : new Color(0.75f, 0.78f, 0.85f, 1f);
            }
            if (receiptLootLabel != null)
            {
                receiptLootLabel.text =
                    $"{LocalizationTable.Get("res_gold", lang)} +{report.GoldGained}   ·   " +
                    $"{LocalizationTable.Get("res_wood", lang)} +{report.WoodGained}\n" +
                    $"{LocalizationTable.Get("res_stone", lang)} +{report.StoneGained}   ·   " +
                    $"{LocalizationTable.Get("res_ether", lang)} +{report.EtherGained}";
            }
            if (receiptClaimLabel != null) receiptClaimLabel.text = LocalizationTable.Get("receipt_claim", lang);
            offlineReceiptModal.SetActive(true);
        }

        public void HideOfflineReceipt()
        {
            if (offlineReceiptModal != null) offlineReceiptModal.SetActive(false);
        }

        public void ShowBanner(string message, Color color, float duration = 2.0f)
        {
            if (bannerRoot == null || bannerText == null) return;
            bannerText.text = message;
            bannerText.color = color;
            bannerRoot.SetActive(true);
            _bannerTimer = duration;
        }

        public void Refresh(
            EconomySimulator econ,
            string selectedDistrict,
            IReadOnlyList<BuildingState> districtBuildings,
            BuildingState? selectedBuilding,
            int selectedFloor,
            bool isMuted,
            SupplyPresetType supplyPreset = SupplyPresetType.Light,
            AppLanguage lang = AppLanguage.Ko,
            CodexManager? codex = null,
            QuestManager? quests = null)
        {
            var r = econ.Resources;
            if (woodLabel != null) woodLabel.text = useCompactResourceNumbers ? $"{r.Wood}" : $"{LocalizationTable.Get("res_wood", lang)} {r.Wood}";
            if (stoneLabel != null) stoneLabel.text = useCompactResourceNumbers ? $"{r.Stone}" : $"{LocalizationTable.Get("res_stone", lang)} {r.Stone}";
            if (ironLabel != null) ironLabel.text = useCompactResourceNumbers ? $"{r.Iron}" : $"{LocalizationTable.Get("res_iron", lang)} {r.Iron}";
            if (goldLabel != null) goldLabel.text = useCompactResourceNumbers ? $"{r.Gold}" : $"{LocalizationTable.Get("res_gold", lang)} {r.Gold}";
            if (etherLabel != null) etherLabel.text = useCompactResourceNumbers ? $"{r.Ether}" : $"{LocalizationTable.Get("res_ether", lang)} {r.Ether}";
            if (bonfireBadgeLabel != null)
            {
                bonfireBadgeLabel.text = useCompactResourceNumbers
                    ? (econ.BonfireWarmthActive ? $"Lv.{econ.BonfireWarmthStacks}" : "OFF")
                    : (econ.BonfireWarmthActive ? $"{LocalizationTable.Get("bonfire_lv", lang)} Lv.{econ.BonfireWarmthStacks}" : LocalizationTable.Get("bonfire_off", lang));
                bonfireBadgeLabel.color = econ.BonfireWarmthActive ? new Color(1f, 0.78f, 0.30f, 1f) : new Color(0.62f, 0.62f, 0.72f, 1f);
            }
            if (languageButtonLabel != null)
            {
                languageButtonLabel.text = LocalizationTable.GetCode(lang);
            }
            if (muteButtonLabel != null)
            {
                muteButtonLabel.text = isMuted ? "MUTE" : "SFX";
                muteButtonLabel.color = isMuted ? new Color(1f, 0.45f, 0.45f, 1f) : new Color(0.55f, 0.90f, 1f, 1f);
            }
            if (qualityButtonLabel != null)
            {
                bool lq = LimboTales.Data.BattleSessionBridge.LowPowerGraphicsMode;
                qualityButtonLabel.text = lq ? "LQ" : "HQ";
                qualityButtonLabel.color = lq ? new Color(0.76f, 0.78f, 0.86f, 1f) : new Color(1f, 0.88f, 0.36f, 1f);
            }

            if (floorSelectLabel != null) floorSelectLabel.text = $"{LocalizationTable.Get("floor_label", lang)} {selectedFloor}F";
            if (dockExploreSubLabel != null) dockExploreSubLabel.text = $"심연 {selectedFloor}F";
            if (floorPrevButton != null) floorPrevButton.interactable = selectedFloor > 1;
            if (floorNextButton != null) floorNextButton.interactable = selectedFloor < FloorEncounterCatalog.MaxFloor;
            if (supplyPresetLabel != null) supplyPresetLabel.text = LocalizationTable.Get($"preset_{(int)supplyPreset}", lang);
            if (launchExpeditionLabel != null) launchExpeditionLabel.text = LocalizationTable.Get("cta_launch", lang);
            if (collectButtonLabel != null) collectButtonLabel.text = LocalizationTable.Get("cta_collect", lang);

            string[] distKeys = { "dist_prod", "dist_mil", "dist_outer" };
            for (int i = 0; i < districtLabels.Length && i < distKeys.Length; i++)
            {
                if (districtLabels[i] != null) districtLabels[i].text = LocalizationTable.Get(distKeys[i], lang);
            }
            string[] navKeys = { "nav_citadel", "nav_squad", "nav_equip", "nav_gate", "nav_grimoire" };
            for (int i = 0; i < navLabels.Length && i < navKeys.Length; i++)
            {
                if (navLabels[i] != null) navLabels[i].text = LocalizationTable.Get(navKeys[i], lang);
            }

            string[] districts = { "생산", "군사", "외곽" };
            for (int i = 0; i < districtBorders.Length && i < districts.Length; i++)
            {
                if (districtBorders[i] != null)
                {
                    bool active = districts[i] == selectedDistrict;
                    districtBorders[i].color = active
                        ? new Color(1f, 0.88f, 0.48f, 1f)
                        : new Color(0.74f, 0.74f, 0.84f, 0.96f);
                }
            }

            for (int i = 0; i < facilitySlotButtons.Length; i++)
            {
                var btn = facilitySlotButtons[i];
                if (btn == null) continue;
                bool has = i < districtBuildings.Count;
                btn.gameObject.SetActive(has);
                if (!has)
                {
                    _slotBuildingIds[i] = string.Empty;
                    continue;
                }

                var b = districtBuildings[i];
                _slotBuildingIds[i] = b.Id;
                bool isSel = selectedBuilding != null && string.Equals(b.Id, selectedBuilding.Id, StringComparison.OrdinalIgnoreCase);

                if (i < facilitySlotBorders.Length && facilitySlotBorders[i] != null)
                {
                    facilitySlotBorders[i].color = isSel
                        ? new Color(1f, 0.92f, 0.56f, 1f)
                        : (b.Unlocked ? Color.white : new Color(0.62f, 0.60f, 0.72f, 0.90f));
                }

                if (i < facilitySlotLabels.Length && facilitySlotLabels[i] != null)
                {
                    string status = b.Unlocked || b.Level > 0 ? $"Lv.{b.Level}" : "미해금";
                    facilitySlotLabels[i].text = $"{b.Name}\n{status}";
                    facilitySlotLabels[i].color = b.Unlocked ? Color.white : new Color(0.65f, 0.65f, 0.72f, 1f);
                }

                econ.GetUpgradeCost(b, out int fwCost, out int fsCost, out int fgCost);
                bool facAfford = r.Wood >= fwCost && r.Stone >= fsCost && r.Gold >= fgCost;
                if (i < facilityUpgradeDots.Length && facilityUpgradeDots[i] != null)
                {
                    facilityUpgradeDots[i].enabled = facAfford;
                }
                if (i < facilityTierBadges.Length && facilityTierBadges[i] != null)
                {
                    facilityTierBadges[i].text = b.Level >= 7 ? "T3" : (b.Level >= 4 ? "T2" : (b.Level > 0 ? "T1" : "-"));
                    facilityTierBadges[i].color = b.Level >= 7
                        ? new Color(1f, 0.86f, 0.32f, 1f)
                        : (b.Level >= 4 ? new Color(0.58f, 0.88f, 1f, 1f) : new Color(0.75f, 0.75f, 0.82f, 0.85f));
                }
            }

            if (selectedBuilding != null)
            {
                if (selectedTitleText != null)
                {
                    string lvStr = selectedBuilding.Unlocked ? $"Lv.{selectedBuilding.Level}" : "미건설";
                    selectedTitleText.text = $"{selectedBuilding.Name} ({lvStr})";
                }
                if (selectedDescText != null)
                {
                    string pauseTag = selectedBuilding.IsPaused ? " [정지됨]" : string.Empty;
                    selectedDescText.text = $"{EconomySimulator.GetBuildingSummary(selectedBuilding)}{pauseTag}";
                }

                econ.GetUpgradeCost(selectedBuilding, out int wCost, out int sCost, out int gCost);
                bool canAfford = r.Wood >= wCost && r.Stone >= sCost && r.Gold >= gCost;

                if (upgradeCostText != null)
                {
                    upgradeCostText.text = $"비용: 목재 {wCost} · 석재 {sCost} · 골드 {gCost}";
                    upgradeCostText.color = canAfford ? new Color(0.75f, 0.96f, 0.80f, 1f) : new Color(1f, 0.45f, 0.45f, 1f);
                }
                if (upgradeButton != null) upgradeButton.interactable = canAfford;
                if (upgradeButtonLabel != null)
                {
                    upgradeButtonLabel.text = selectedBuilding.Unlocked
                        ? LocalizationTable.Get("btn_upgrade", lang)
                        : LocalizationTable.Get("btn_build", lang);
                }
                if (kindleBonfireLabel != null) kindleBonfireLabel.text = LocalizationTable.Get("btn_kindle", lang);

                bool isBonfire = string.Equals(selectedBuilding.Id, "bonfire", StringComparison.OrdinalIgnoreCase);
                if (kindleBonfireButton != null)
                {
                    kindleBonfireButton.gameObject.SetActive(isBonfire);
                    kindleBonfireButton.interactable = isBonfire && r.Wood >= 10;
                }
                if (facilityActionButton != null)
                {
                    facilityActionButton.gameObject.SetActive(!isBonfire);
                    facilityActionButton.interactable = selectedBuilding.Unlocked || selectedBuilding.Id is "tavern" or "market" or "infirmary" or "blacksmith" or "alchemy";
                }
                if (facilityActionLabel != null && !isBonfire)
                {
                    facilityActionLabel.text = selectedBuilding.Id switch
                    {
                        "tavern" => "라운지 영입",
                        "market" => "암시장 거래",
                        "infirmary" => "병동 치료",
                        "blacksmith" => "단조 · 각성",
                        "alchemy" => "마도서 연금",
                        _ => (selectedBuilding.IsPaused ? "가동 재개" : "가동 일시정지")
                    };
                }
            }

            if (quickHubLabels.Length >= 4)
            {
                if (quickHubLabels[0] != null)
                {
                    int readyQ = 0;
                    if (quests != null)
                    {
                        for (int q = 0; q < quests.Quests.Count; q++)
                        {
                            if (quests.Quests[q].Status == QuestStatus.Completed) readyQ++;
                        }
                    }
                    quickHubLabels[0].text = readyQ > 0 ? $"퀘스트 ({readyQ}!)" : "퀘스트";
                }
                if (quickHubLabels[1] != null)
                {
                    int cCount = codex != null ? codex.CompletedIds.Count : 0;
                    quickHubLabels[1].text = $"도감 {cCount}/81";
                }
                if (quickHubLabels[2] != null) quickHubLabels[2].text = "주점 · 시장";
                if (quickHubLabels[3] != null) quickHubLabels[3].text = "단조 · 병동";
            }
        }

        private void Update()
        {
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                if (_bannerTimer <= 0f && bannerRoot != null)
                {
                    bannerRoot.SetActive(false);
                }
            }
        }

        private static void Wire(UnityEngine.UI.Button? btn, Action action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => action());
        }

        public void AssignUiReferences(
            TextMeshProUGUI wood, TextMeshProUGUI stone, TextMeshProUGUI iron, TextMeshProUGUI gold, TextMeshProUGUI ether,
            TextMeshProUGUI bonfireBadge, UnityEngine.UI.Button mBtn, TextMeshProUGUI mLbl,
            GameObject banRoot, TextMeshProUGUI banTxt,
            UnityEngine.UI.Button fPrev, TextMeshProUGUI fSel, UnityEngine.UI.Button fNext,
            UnityEngine.UI.Button launchBtn, UnityEngine.UI.Button colBtn,
            UnityEngine.UI.Button[] distBtns, UnityEngine.UI.Image[] distBorders,
            UnityEngine.UI.Button[] facBtns, UnityEngine.UI.Image[] facBorders, TextMeshProUGUI[] facLbls,
            TextMeshProUGUI selTitle, TextMeshProUGUI selDesc, TextMeshProUGUI upCost,
            UnityEngine.UI.Button upBtn, TextMeshProUGUI upLbl, UnityEngine.UI.Button bfBtn,
            UnityEngine.UI.Button[] nBtns)
        {
            woodLabel = wood;
            stoneLabel = stone;
            ironLabel = iron;
            goldLabel = gold;
            etherLabel = ether;
            bonfireBadgeLabel = bonfireBadge;
            muteButton = mBtn;
            muteButtonLabel = mLbl;
            bannerRoot = banRoot;
            bannerText = banTxt;
            floorPrevButton = fPrev;
            floorSelectLabel = fSel;
            floorNextButton = fNext;
            launchExpeditionButton = launchBtn;
            collectButton = colBtn;
            districtButtons = distBtns;
            districtBorders = distBorders;
            facilitySlotButtons = facBtns;
            facilitySlotBorders = facBorders;
            facilitySlotLabels = facLbls;
            selectedTitleText = selTitle;
            selectedDescText = selDesc;
            upgradeCostText = upCost;
            upgradeButton = upBtn;
            upgradeButtonLabel = upLbl;
            kindleBonfireButton = bfBtn;
            navButtons = nBtns;
        }

        public void AssignPolishReferences(
            UnityEngine.UI.Button langBtn, TextMeshProUGUI langLbl,
            UnityEngine.UI.Button presetBtn, TextMeshProUGUI presetLbl,
            TextMeshProUGUI launchLbl, TextMeshProUGUI collectLbl, TextMeshProUGUI kindleLbl,
            TextMeshProUGUI[] distLbls, TextMeshProUGUI[] nLbls,
            GameObject receiptRoot, TextMeshProUGUI recTitle, TextMeshProUGUI recElapsed,
            TextMeshProUGUI recWarmth, TextMeshProUGUI recLoot,
            UnityEngine.UI.Button recClaimBtn, TextMeshProUGUI recClaimLbl)
        {
            languageButton = langBtn;
            languageButtonLabel = langLbl;
            supplyPresetButton = presetBtn;
            supplyPresetLabel = presetLbl;
            launchExpeditionLabel = launchLbl;
            collectButtonLabel = collectLbl;
            kindleBonfireLabel = kindleLbl;
            districtLabels = distLbls;
            navLabels = nLbls;
            offlineReceiptModal = receiptRoot;
            receiptTitleLabel = recTitle;
            receiptElapsedLabel = recElapsed;
            receiptWarmthLabel = recWarmth;
            receiptLootLabel = recLoot;
            receiptClaimButton = recClaimBtn;
            receiptClaimLabel = recClaimLbl;
        }

        public void AssignCommercialUiReferences(
            bool compactResources,
            UnityEngine.UI.Image[] upgradeDots,
            TextMeshProUGUI[] tierBadges,
            UnityEngine.UI.Image[] navIndicators)
        {
            useCompactResourceNumbers = compactResources;
            facilityUpgradeDots = upgradeDots;
            facilityTierBadges = tierBadges;
            navActiveIndicators = navIndicators;
        }

        public void AssignQualityButton(UnityEngine.UI.Button? qBtn, TextMeshProUGUI? qLbl)
        {
            qualityButton = qBtn;
            qualityButtonLabel = qLbl;
        }

        public void AssignWave3HubReferences(
            UnityEngine.UI.Button[] qBtns, TextMeshProUGUI[] qLbls,
            UnityEngine.UI.Button? facActionBtn, TextMeshProUGUI? facActionLbl)
        {
            quickHubButtons = qBtns;
            quickHubLabels = qLbls;
            facilityActionButton = facActionBtn;
            facilityActionLabel = facActionLbl;
        }

        public void AssignHamletReferences(
            GameObject[] legacyObjects,
            UnityEngine.UI.Image[] resIcons,
            LimboTales.Data.CitadelArtCatalog? artCatalog)
        {
            legacyClutterObjects = legacyObjects ?? Array.Empty<GameObject>();
            resourceIconImages = resIcons ?? Array.Empty<UnityEngine.UI.Image>();
            ApplyResourceIcons(artCatalog);
        }

        public void AssignMasterDockReferences(
            GameObject? dockRoot,
            GameObject? legacyBarRoot,
            UnityEngine.UI.Button? expBtn, TextMeshProUGUI? expSubLbl,
            UnityEngine.UI.Button? centerBtn, TextMeshProUGUI? centerLbl,
            UnityEngine.UI.Button? gateBtn,
            UnityEngine.UI.Button? squadBtn)
        {
            masterDockRoot = dockRoot;
            legacyNavBarRoot = legacyBarRoot;
            dockExploreButton = expBtn;
            dockExploreSubLabel = expSubLbl;
            dockCenterHubButton = centerBtn;
            dockCenterHubLabel = centerLbl;
            dockGateButton = gateBtn;
            compactSquadButton = squadBtn;
        }

        public void SetCenterDockSubText(string text)
        {
            if (dockCenterHubLabel != null) dockCenterHubLabel.text = text;
        }

        public void SetHamletMode(bool enabled)
        {
            for (int i = 0; i < legacyClutterObjects.Length; i++)
            {
                if (legacyClutterObjects[i] != null)
                {
                    legacyClutterObjects[i].SetActive(!enabled);
                }
            }
            if (masterDockRoot != null) masterDockRoot.SetActive(enabled);
            if (legacyNavBarRoot != null) legacyNavBarRoot.SetActive(!enabled);
        }

        public void ApplyResourceIcons(LimboTales.Data.CitadelArtCatalog? artCatalog)
        {
            if (artCatalog == null) return;
            string[] iconKeys = { "wood", "stone", "iron", "gold", "ether", "bonfire" };
            for (int i = 0; i < resourceIconImages.Length && i < iconKeys.Length; i++)
            {
                var img = resourceIconImages[i];
                if (img == null) continue;
                var sp = artCatalog.GetIcon(iconKeys[i]);
                if (sp != null)
                {
                    img.sprite = sp;
                    img.color = Color.white;
                }
            }
        }
    }
}
