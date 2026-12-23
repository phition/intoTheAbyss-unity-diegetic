#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Endgame;
using LimboTales.Core.Onboarding;
using LimboTales.Core.Data;
using LimboTales.Core.Exploration;
using LimboTales.Core.Localization;
using LimboTales.Core.Models;
using LimboTales.Core.Progression;
using LimboTales.Core.Squad;
using LimboTales.Data;
using LimboTales.Presentation.Battle;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LimboTales.Presentation.Citadel
{
    public sealed class CitadelDirector : MonoBehaviour
    {
        [Header("Scene & Data References")]
        [SerializeField] private PrototypeDataAsset? dataAsset;
        [SerializeField] private CitadelDioramaView? diorama;
        [SerializeField] private CitadelHud? hud;
        [SerializeField] private BattleAudioPlayer? audioPlayer;
        [SerializeField] private SquadOverlayUI? squadOverlay;
        [SerializeField] private CitadelContentHubUI? contentHub;

        [Header("Darkest Hamlet Exterior & Interactive Rooms")]
        [SerializeField] private CitadelArtCatalog? artCatalog;
        [SerializeField] private CitadelHamletViewport? hamletViewport;
        [SerializeField] private FacilityStageModalUI? facilityStageModal;
        [SerializeField] private CitadelAstrolabeWheelUI? astrolabeWheel;
        [SerializeField] private ProductionQuickPopoverUI? productionPopover;

        private PrototypeDataBundle? _bundle;
        private EconomySimulator? _econ;
        private SquadManager? _squad;
        private GraveyardManager? _graveyard;
        private MarketService? _market;
        private InfirmaryService? _infirmary;
        private TavernService? _tavern;
        private QuestManager? _quests;
        private CodexManager? _codex;
        private OfflineSettlementReport? _pendingOfflineReceipt;
        private CitadelBonfireWidgetUI? _bonfireWidget;
        private CitadelResourceDrawerUI? _resourceDrawer;
        private CitadelOfflineTimelapseUI? _offlineTimelapse;
        private DiegeticTooltipPopoverUI? _tooltipPopover;
        private ExpeditionPrepModalUI? _expeditionPrepModal;
        private ForgeWorkbenchUI? _forgeWorkbench;
        private AlchemyWorkbenchUI? _alchemyWorkbench;
        private HeroDetailConstellationUI? _heroConstellationUi;
        private UtilityFacilitiesWorkbenchUI? _utilityWorkbench;
        private QuestsAndCodexBoardUI? _questsCodexBoard;
        private EndgameGateBoardUI? _endgameGateBoard;
        private OnboardingManager _onboarding = new OnboardingManager();
        private OnboardingSpotlightUI? _onboardingOverlay;
        private float _warmthUiRefreshAccum;
        private string _selectedDistrict = "생산";
        private string _selectedBuildingId = "bonfire";

        public CitadelBonfireWidgetUI? BonfireWidget => _bonfireWidget;
        public CitadelResourceDrawerUI? ResourceDrawer => _resourceDrawer;
        public CitadelOfflineTimelapseUI? OfflineTimelapse => _offlineTimelapse;
        public ExpeditionPrepModalUI? ExpeditionPrepModal => _expeditionPrepModal;
        public ForgeWorkbenchUI? ForgeWorkbench => _forgeWorkbench;
        public AlchemyWorkbenchUI? AlchemyWorkbench => _alchemyWorkbench;
        public HeroDetailConstellationUI? HeroConstellationUI => _heroConstellationUi;
        public UtilityFacilitiesWorkbenchUI? UtilityWorkbench => _utilityWorkbench;
        public QuestsAndCodexBoardUI? QuestsCodexBoard => _questsCodexBoard;
        public EndgameGateBoardUI? EndgameGateBoard => _endgameGateBoard;
        public OnboardingSpotlightUI? OnboardingOverlay => _onboardingOverlay;

        private bool TryResolveSpotlightBounds(string? key, out Vector2 min, out Vector2 max)
        {
            min = Vector2.zero;
            max = Vector2.zero;
            if (string.IsNullOrEmpty(key)) return false;

            string norm = key.Trim().ToLowerInvariant();
            switch (norm)
            {
                case "resource_header":
                    min = new Vector2(0.01f, 0.925f);
                    max = new Vector2(0.80f, 0.992f);
                    return true;
                case "wood_hotspot":
                    min = new Vector2(0.79f, 0.082f);
                    max = new Vector2(0.98f, 0.142f);
                    return true;
                case "expedition_btn":
                    min = new Vector2(0.015f, 0.006f);
                    max = new Vector2(0.32f, 0.078f);
                    return true;
                case "arenagate":
                    min = new Vector2(0.68f, 0.006f);
                    max = new Vector2(0.985f, 0.078f);
                    return true;
            }

            string mappedKey = norm switch
            {
                "butchery" => "production",
                "storage" => "production",
                "cabin" => "production",
                "lumbercamp" => "production",
                "quarry" => "production",
                _ => norm
            };

            if (artCatalog != null && artCatalog.TryGetDioramaRegion(mappedKey, out var region))
            {
                min = region.anchorMin;
                max = region.anchorMax;
                return true;
            }

            return false;
        }

        public bool ShowFacilityAdvisor(string facilityKey)
        {
            if (_onboardingOverlay == null || string.IsNullOrEmpty(facilityKey)) return false;
            string norm = facilityKey.Trim().ToLowerInvariant();
            for (int i = 0; i < _onboarding.FacilityAdvisors.Count; i++)
            {
                var adv = _onboarding.FacilityAdvisors[i];
                if (string.Equals(adv.FacilityId, norm, StringComparison.OrdinalIgnoreCase))
                {
                    audioPlayer?.PlayUiSfx("click", 0.7f);
                    HapticFeedbackService.Trigger(HapticStyle.Light);
                    if (TryResolveSpotlightBounds(adv.FacilityId, out var bMin, out var bMax))
                        _onboardingOverlay.ShowAdvisor(adv, bMin, bMax);
                    else
                        _onboardingOverlay.ShowAdvisor(adv);
                    return true;
                }
            }
            return false;
        }

        public void ShowOnboardingStepForTest(int stepIndex)
        {
            if (_onboardingOverlay == null || stepIndex < 0 || stepIndex >= _onboarding.CoreSteps.Count) return;
            var step = _onboarding.CoreSteps[stepIndex];
            if (TryResolveSpotlightBounds(step.TargetKey, out var bMin, out var bMax))
                _onboardingOverlay.ShowStep(step, _onboarding.CoreSteps.Count, bMin, bMax);
            else
                _onboardingOverlay.ShowStep(step, _onboarding.CoreSteps.Count);
        }

        public EconomySimulator? Economy => _econ;
        public SquadManager? Squad => _squad;
        public GraveyardManager? Graveyard => _graveyard;
        public MarketService? Market => _market;
        public InfirmaryService? Infirmary => _infirmary;
        public TavernService? Tavern => _tavern;
        public QuestManager? Quests => _quests;
        public CodexManager? Codex => _codex;
        public CitadelContentHubUI? ContentHub => contentHub;
        public string SelectedBuildingId => _selectedBuildingId;

        public void ConfigureReferences(
            PrototypeDataAsset asset,
            CitadelDioramaView view,
            CitadelHud citadelHud,
            BattleAudioPlayer? audio,
            SquadOverlayUI? overlay = null,
            CitadelContentHubUI? hubOverlay = null)
        {
            dataAsset = asset;
            diorama = view;
            hud = citadelHud;
            audioPlayer = audio;
            if (overlay != null) squadOverlay = overlay;
            if (hubOverlay != null) contentHub = hubOverlay;
        }

        public void ConfigureHamletReferences(
            CitadelArtCatalog? catalog,
            CitadelHamletViewport? viewport,
            FacilityStageModalUI? stageModal,
            CitadelAstrolabeWheelUI? wheel = null,
            ProductionQuickPopoverUI? prodPopover = null)
        {
            artCatalog = catalog;
            hamletViewport = viewport;
            facilityStageModal = stageModal;
            astrolabeWheel = wheel;
            productionPopover = prodPopover;
        }

        private void Start()
        {
            if (dataAsset == null || diorama == null || hud == null)
            {
                Debug.LogError("[CitadelDirector] Missing required scene references.");
                return;
            }

            _bundle = dataAsset.LoadCoreBundle();
            bool freshSession = BattleSessionBridge.ActiveEconomy == null && !BattleSessionBridge.SaveLoadedThisSession;
            _econ = BattleSessionBridge.ActiveEconomy ?? new EconomySimulator();
            BattleSessionBridge.ActiveEconomy = _econ;

            _squad = BattleSessionBridge.ActiveSquad ?? new SquadManager(_bundle);
            BattleSessionBridge.ActiveSquad = _squad;

            _graveyard = BattleSessionBridge.ActiveGraveyard ?? new GraveyardManager(_bundle);
            BattleSessionBridge.ActiveGraveyard = _graveyard;

            _market = BattleSessionBridge.ActiveMarket ?? new MarketService();
            BattleSessionBridge.ActiveMarket = _market;

            _infirmary = BattleSessionBridge.ActiveInfirmary ?? new InfirmaryService();
            BattleSessionBridge.ActiveInfirmary = _infirmary;

            _tavern = BattleSessionBridge.ActiveTavern ?? new TavernService();
            BattleSessionBridge.ActiveTavern = _tavern;
            if (_tavern.Candidates.Count == 0)
            {
                _tavern.RefreshPool(_econ, _squad, _bundle, new SystemRandomProvider(), DateTimeOffset.UtcNow.ToUnixTimeSeconds(), freeRefresh: true);
            }

            _quests = BattleSessionBridge.ActiveQuests ?? new QuestManager(_bundle);
            BattleSessionBridge.ActiveQuests = _quests;

            _codex = BattleSessionBridge.ActiveCodex ?? new CodexManager(_bundle);
            BattleSessionBridge.ActiveCodex = _codex;

            if (freshSession)
            {
                BattleSessionBridge.SaveLoadedThisSession = true;
                if (LocalSaveService.TryLoadWithMeta(
                    _econ,
                    _squad,
                    out int loadedFloor,
                    out int loadedCleared,
                    out long savedUnix,
                    out int loadedPreset,
                    out string loadedLang,
                    graveyard: _graveyard))
                {
                    BattleSessionBridge.SelectedExpeditionFloor = Mathf.Clamp(loadedFloor, 1, FloorEncounterCatalog.MaxFloor);
                    BattleSessionBridge.HighestClearedFloor = Mathf.Max(BattleSessionBridge.HighestClearedFloor, loadedCleared);
                    BattleSessionBridge.SelectedSupplyPreset = (SupplyPresetType)Mathf.Clamp(loadedPreset, 0, 2);
                    BattleSessionBridge.CurrentLanguage = LocalizationTable.ParseCode(loadedLang);

                    if (savedUnix > 0)
                    {
                        int elapsedSec = Math.Max(0, (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - savedUnix));
                        if (elapsedSec >= EconomySimulator.OfflineModalThresholdSeconds)
                        {
                            OpenCanonicalOfflineTimelapse(elapsedSec);
                        }
                    }

                    if (string.IsNullOrEmpty(BattleSessionBridge.LastCitadelBanner))
                    {
                        BattleSessionBridge.LastCitadelBanner = "저장된 성채 진행도를 불러왔습니다.";
                    }
                }
            }

            diorama.SetupHeroes(dataAsset, _squad.GetActiveClassIds());
            hud.BindDirector(this);
            GraphicsQualityController.Apply(BattleSessionBridge.LowPowerGraphicsMode);

            if (squadOverlay != null)
            {
                squadOverlay.Initialize(dataAsset, _bundle, _squad, _econ, OnSquadUpdated, _graveyard, artCatalog, OnSubModalClosed);
            }
            if (contentHub != null)
            {
                contentHub.Initialize(_bundle, _econ, _squad, _graveyard, _market, _infirmary, _tavern, _quests, _codex, OnSquadUpdated);
            }
            if (facilityStageModal != null)
            {
                facilityStageModal.Initialize(
                    _bundle, artCatalog, _econ, _squad, _graveyard,
                    _market, _infirmary, _tavern, _quests, _codex,
                    OnSquadUpdated, OnFacilityStageClosed);
            }
            if (hamletViewport != null)
            {
                hamletViewport.Bind(artCatalog, OnHamletPinClicked);
                hamletViewport.RefreshTerraceParty(dataAsset, _squad.GetActiveClassIds(), HasAnyWoundedHero());
                hud.ApplyResourceIcons(artCatalog);
                hud.SetHamletMode(true);
            }
            if (astrolabeWheel != null)
            {
                astrolabeWheel.Initialize(
                    artCatalog, _econ, _squad, _quests, _codex,
                    OnAstrolabeFocusChanged, OnAstrolabeSelectFacility, OnAstrolabeClosed);
            }
            if (productionPopover != null)
            {
                productionPopover.Initialize(artCatalog, _econ, _quests, OnSquadUpdated, OnProductionPopoverClosed);
            }

            MountPhase1DiegeticOverlays();
            if (contentHub != null)
            {
                // Retire legacy generic 6-tab hub in Hamlet mode (kept in repo for zero-regression)
                contentHub.gameObject.SetActive(false);
            }

            if (audioPlayer != null)
            {
                audioPlayer.BindData(dataAsset);
                audioPlayer.PlayBgm(dataAsset.citadelBgm != null ? dataAsset.citadelBgm : dataAsset.explorationBgm);
            }

            if (!string.IsNullOrEmpty(BattleSessionBridge.LastCitadelBanner))
            {
                hud.ShowBanner(BattleSessionBridge.LastCitadelBanner!, new Color(1f, 0.85f, 0.30f, 1f), 2.8f);
                BattleSessionBridge.LastCitadelBanner = null;
            }

            RefreshAll();
        }

        public void SelectDistrict(string district)
        {
            if (_econ == null) return;
            audioPlayer?.PlaySfx("click", 0.7f);
            _selectedDistrict = district;
            var list = GetBuildingsForDistrict(district);
            if (list.Count > 0)
            {
                _selectedBuildingId = list[0].Id;
            }
            RefreshAll();
        }

        public void SelectBuilding(string buildingId)
        {
            audioPlayer?.PlaySfx("click", 0.7f);
            _selectedBuildingId = buildingId;
            RefreshAll();
        }

        public void OnUpgradeSelectedBuilding()
        {
            if (_econ == null) return;
            var b = _econ.FindBuilding(_selectedBuildingId);
            if (b == null) return;

            if (_econ.TryUpgradeBuilding(_selectedBuildingId))
            {
                _quests?.NotifyBuildingBuilt(b.Id, b.Level);
                int builtCount = 0;
                for (int i = 0; i < _econ.Buildings.Count; i++)
                {
                    if (_econ.Buildings[i].Unlocked || _econ.Buildings[i].Level > 0) builtCount++;
                }
                _quests?.NotifyCoreBuildingsCount(builtCount);

                audioPlayer?.PlaySfx("shield", 0.9f);
                hud?.ShowBanner($"{b.Name} Lv.{b.Level} 증축 완료!", new Color(0.42f, 0.96f, 0.62f, 1f), 2.0f);
                PersistProgress();
                RefreshAll();
                diorama?.PlayBuildingUpgradeCelebration(_selectedBuildingId, dataAsset);
            }
            else
            {
                hud?.ShowBanner("자원이 부족합니다.", new Color(1f, 0.42f, 0.42f, 1f), 1.5f);
            }
        }

        public void OnKindleBonfire()
        {
            if (_econ == null) return;
            if (_econ.TryKindleBonfire())
            {
                audioPlayer?.PlaySfx("fire", 0.9f);
                hud?.ShowBanner($"성화 점화! 온기 Lv.{_econ.BonfireWarmthStacks} (생산 +15%)", new Color(1f, 0.76f, 0.24f, 1f), 2.0f);
                PersistProgress();
                RefreshAll();
                diorama?.PlayBuildingUpgradeCelebration("bonfire", dataAsset);
            }
        }

        public void OnCollectProduction()
        {
            if (_econ == null) return;
            audioPlayer?.PlaySfx("click", 0.75f);
            if (productionPopover != null)
            {
                if (astrolabeWheel != null && astrolabeWheel.IsOpen) astrolabeWheel.Close();
                if (facilityStageModal != null && facilityStageModal.IsOpen) facilityStageModal.Close();
                if (squadOverlay != null && squadOverlay.IsOpen) squadOverlay.Close();
                productionPopover.Open("lumberCamp");
                hud?.SetCenterDockSubText("성채 복귀");
                return;
            }
            OpenOfflineReceiptModal(1800.0);
        }

        public void OpenOfflineReceiptModal(double elapsedSeconds)
        {
            if (_econ == null || hud == null) return;
            _pendingOfflineReceipt = _econ.CalculateOfflineSettlement(elapsedSeconds, applyToResources: false);
            hud.ShowOfflineReceipt(_pendingOfflineReceipt, BattleSessionBridge.CurrentLanguage);
        }

        public void OnClaimOfflineReceipt()
        {
            if (_econ == null || _pendingOfflineReceipt == null)
            {
                hud?.HideOfflineReceipt();
                return;
            }
            var rep = _pendingOfflineReceipt;
            _pendingOfflineReceipt = null;
            _econ.DepositExpeditionLoot(rep.GoldGained, rep.WoodGained, rep.StoneGained, rep.EtherGained);
            hud?.HideOfflineReceipt();
            audioPlayer?.PlaySfx("fever_badge", 0.9f);
            hud?.ShowBanner(
                $"정산 수령! +{rep.GoldGained}G · +{rep.WoodGained} 목재 · +{rep.StoneGained} 석재 · +{rep.EtherGained} 에테르",
                new Color(1f, 0.88f, 0.35f, 1f),
                2.4f);
            PersistProgress();
            RefreshAll();
        }

        public void CycleSupplyPreset()
        {
            audioPlayer?.PlaySfx("click", 0.7f);
            BattleSessionBridge.SelectedSupplyPreset = SupplyPresetCatalog.Next(BattleSessionBridge.SelectedSupplyPreset);
            var def = SupplyPresetCatalog.Get(BattleSessionBridge.SelectedSupplyPreset);
            hud?.ShowBanner(
                $"보급 프리셋: {LocalizationTable.Get($"preset_{(int)def.Type}", BattleSessionBridge.CurrentLanguage)} (식량+{def.BonusFood} · 횃불+{def.BonusTorches})",
                new Color(0.62f, 0.90f, 1f, 1f),
                1.8f);
            PersistProgress();
            RefreshAll();
        }

        public void CycleLanguage()
        {
            audioPlayer?.PlaySfx("click", 0.7f);
            BattleSessionBridge.CurrentLanguage = LocalizationTable.Next(BattleSessionBridge.CurrentLanguage);
            if (squadOverlay != null && squadOverlay.IsOpen) squadOverlay.Refresh();
            if (_pendingOfflineReceipt != null && hud != null && hud.IsOfflineReceiptOpen)
            {
                hud.ShowOfflineReceipt(_pendingOfflineReceipt, BattleSessionBridge.CurrentLanguage);
            }
            PersistProgress();
            RefreshAll();
        }

        public void ChangeExpeditionFloor(int delta)
        {
            audioPlayer?.PlaySfx("click", 0.7f);
            BattleSessionBridge.SelectedExpeditionFloor = Mathf.Clamp(
                BattleSessionBridge.SelectedExpeditionFloor + delta, 1, FloorEncounterCatalog.MaxFloor);
            PersistProgress();
            RefreshAll();
        }

        public void OnLaunchExpedition()
        {
            if (_expeditionPrepModal != null)
            {
                audioPlayer?.PlaySfx("click", 0.8f);
                _expeditionPrepModal.Open(BattleSessionBridge.SelectedExpeditionFloor, BattleSessionBridge.SelectedAviciTier);
                return;
            }
            LaunchExpeditionNow(new ExpeditionPrepConfig { Floor = BattleSessionBridge.SelectedExpeditionFloor });
        }

        public void LaunchExpeditionNow(ExpeditionPrepConfig prep)
        {
            audioPlayer?.PlaySfx("charge", 0.85f);
            BattleSessionBridge.SelectedExpeditionFloor = prep.Floor;
            BattleSessionBridge.SelectedAviciTier = prep.AviciEntryTier;
            BattleSessionBridge.PreparedExpeditionConfig = prep;
            BattleSessionBridge.PreparedExpeditionResources = SupplyPresetCatalog.CreateResourcesForPreset(
                BattleSessionBridge.SelectedSupplyPreset, _econ, out _);
            PersistProgress();
            BattleSessionBridge.ActiveRun = null;
            BattleSessionBridge.ActiveSimulator = null;
            BattleSessionBridge.PendingEncounter = null;
            SceneManager.LoadScene("ExplorationScene");
        }

        public void OnNavTabClicked(int tabIndex)
        {
            audioPlayer?.PlaySfx("click", 0.75f);
            switch (tabIndex)
            {
                case 0: // 성채
                    if (squadOverlay != null) squadOverlay.Close();
                    if (contentHub != null) contentHub.Close();
                    if (facilityStageModal != null) facilityStageModal.Close();
                    if (astrolabeWheel != null) astrolabeWheel.Close();
                    if (productionPopover != null) productionPopover.Close();
                    hamletViewport?.SetWheelFocusPreview(null, Color.clear);
                    hamletViewport?.ZoomOutFromFacility();
                    hud?.SetCenterDockSubText("퀵 셔틀");
                    if (dataAsset != null && diorama != null && _squad != null)
                    {
                        diorama.SetupHeroes(dataAsset, _squad.GetActiveClassIds());
                    }
                    RefreshAll();
                    break;
                case 1: // 용병 (편성)
                    if (contentHub != null) contentHub.Close();
                    if (astrolabeWheel != null) astrolabeWheel.Close();
                    if (productionPopover != null) productionPopover.Close();
                    if (facilityStageModal != null && facilityStageModal.IsOpen) facilityStageModal.Close();
                    ClosePhase4Workbenches();
                    if (_heroConstellationUi != null) _heroConstellationUi.Open(0);
                    else if (squadOverlay != null) squadOverlay.Open(0, "menu_barracks");
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case 2: // 장비
                    if (contentHub != null) contentHub.Close();
                    if (astrolabeWheel != null) astrolabeWheel.Close();
                    if (productionPopover != null) productionPopover.Close();
                    if (facilityStageModal != null && facilityStageModal.IsOpen) facilityStageModal.Close();
                    ClosePhase4Workbenches();
                    if (_forgeWorkbench != null) _forgeWorkbench.Open(0);
                    else if (squadOverlay != null) squadOverlay.Open(1, "menu_forge");
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case 4: // 비전/영혼 (스킬북·영혼묘지)
                    if (contentHub != null) contentHub.Close();
                    if (astrolabeWheel != null) astrolabeWheel.Close();
                    if (productionPopover != null) productionPopover.Close();
                    if (facilityStageModal != null && facilityStageModal.IsOpen) facilityStageModal.Close();
                    if (squadOverlay != null) squadOverlay.Open(3, "menu_cemetery");
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case 3: // 관문 (4대 엔드게임 보드)
                    if (contentHub != null) contentHub.Close();
                    if (astrolabeWheel != null) astrolabeWheel.Close();
                    if (productionPopover != null) productionPopover.Close();
                    if (facilityStageModal != null && facilityStageModal.IsOpen) facilityStageModal.Close();
                    ClosePhase4Workbenches();
                    if (_endgameGateBoard != null)
                    {
                        _endgameGateBoard.Open(0);
                        hud?.SetCenterDockSubText("성채 복귀");
                    }
                    else
                    {
                        BattleSessionBridge.PendingEncounter = null;
                        BattleSessionBridge.ReturnSceneName = "CitadelScene";
                        SceneManager.LoadScene("BattlePrototype");
                    }
                    break;
            }
        }

        public void OnMasterHubDockClicked()
        {
            audioPlayer?.PlaySfx("click", 0.8f);
            bool anyRoomOpen = (facilityStageModal != null && facilityStageModal.IsOpen)
                || (squadOverlay != null && squadOverlay.IsOpen)
                || (productionPopover != null && productionPopover.IsOpen);
            if (anyRoomOpen)
            {
                OnNavTabClicked(0);
                return;
            }

            if (astrolabeWheel != null)
            {
                if (astrolabeWheel.IsOpen)
                {
                    astrolabeWheel.Close();
                }
                else
                {
                    astrolabeWheel.Open();
                    hud?.SetCenterDockSubText("닫기");
                }
            }
        }

        public void OpenAstrolabeImmediate(string? focusKey = null)
        {
            if (facilityStageModal != null && facilityStageModal.IsOpen) facilityStageModal.Close();
            if (squadOverlay != null && squadOverlay.IsOpen) squadOverlay.Close();
            if (productionPopover != null && productionPopover.IsOpen) productionPopover.Close();
            if (astrolabeWheel != null)
            {
                astrolabeWheel.Open(focusKey);
                hud?.SetCenterDockSubText("닫기");
            }
        }

        public void OpenProductionPopoverImmediate(string? focusId = "lumberCamp")
        {
            if (facilityStageModal != null && facilityStageModal.IsOpen) facilityStageModal.Close();
            if (squadOverlay != null && squadOverlay.IsOpen) squadOverlay.Close();
            if (astrolabeWheel != null && astrolabeWheel.IsOpen) astrolabeWheel.Close();
            if (productionPopover != null)
            {
                productionPopover.Open(focusId);
                hud?.SetCenterDockSubText("성채 복귀");
            }
        }

        public void OnHamletPinClicked(string key)
        {
            if (_econ == null) return;
            audioPlayer?.PlaySfx("click", 0.8f);
            HapticFeedbackService.Trigger(HapticStyle.Light);
            _selectedBuildingId = key == "production" ? "lumberCamp" : key;

            if (string.Equals(key, "bonfire", StringComparison.OrdinalIgnoreCase))
            {
                if (_econ.TryStokeBonfireCanonical(out string bfMsg))
                {
                    audioPlayer?.PlaySfx("fire", 0.9f);
                    HapticFeedbackService.Trigger(HapticStyle.Heavy);
                    hud?.ShowBanner(bfMsg, new Color(1f, 0.76f, 0.24f, 1f), 2.0f);
                    PersistProgress();
                    RefreshAll();
                    hamletViewport?.PulseHotspot("bonfire");
                }
                else
                {
                    facilityStageModal?.Open("production", 1);
                }
                return;
            }

            if (hamletViewport != null)
            {
                hamletViewport.ZoomIntoHotspot(key, () => OpenFacilityFromHamletKey(key));
            }
            else
            {
                OpenFacilityFromHamletKey(key);
            }
        }

        public void OpenFacilityImmediate(string key)
        {
            if (hamletViewport != null) hamletViewport.OpenImmediate(key);
            OpenFacilityFromHamletKey(key);
        }

        private void OpenFacilityFromHamletKey(string key)
        {
            if (squadOverlay != null && squadOverlay.IsOpen) squadOverlay.Close();
            if (contentHub != null && contentHub.IsOpen) contentHub.Close();
            if (astrolabeWheel != null && astrolabeWheel.IsOpen) astrolabeWheel.Close();
            if (productionPopover != null && productionPopover.IsOpen) productionPopover.Close();
            hamletViewport?.SetWheelFocusPreview(null, Color.clear);

            switch (key.ToLowerInvariant())
            {
                case "barracks":
                    ClosePhase4Workbenches();
                    if (_heroConstellationUi != null) _heroConstellationUi.Open(0);
                    else squadOverlay?.Open(0, "menu_barracks");
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "sanctuary":
                    ClosePhase4Workbenches();
                    if (_heroConstellationUi != null) _heroConstellationUi.Open(2);
                    else squadOverlay?.Open(2, "menu_sanctuary");
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "blacksmith":
                    ClosePhase4Workbenches();
                    if (_forgeWorkbench != null) _forgeWorkbench.Open(0);
                    else facilityStageModal?.Open(key, 0);
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "alchemy":
                    ClosePhase4Workbenches();
                    if (_alchemyWorkbench != null) _alchemyWorkbench.Open(0);
                    else facilityStageModal?.Open(key, 0);
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "cemetery":
                    ClosePhase4Workbenches();
                    if (_utilityWorkbench != null) _utilityWorkbench.Open(3);
                    else squadOverlay?.Open(3, "menu_cemetery");
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "tavern":
                    ClosePhase4Workbenches();
                    if (_utilityWorkbench != null) _utilityWorkbench.Open(0);
                    else facilityStageModal?.Open(key, 0);
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "infirmary":
                    ClosePhase4Workbenches();
                    if (_utilityWorkbench != null) _utilityWorkbench.Open(1);
                    else facilityStageModal?.Open(key, 0);
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "market":
                    ClosePhase4Workbenches();
                    if (_utilityWorkbench != null) _utilityWorkbench.Open(2);
                    else facilityStageModal?.Open(key, 0);
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "quests":
                    ClosePhase4Workbenches();
                    if (_questsCodexBoard != null) _questsCodexBoard.Open(0);
                    else facilityStageModal?.Open(key, 0);
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "codex":
                    ClosePhase4Workbenches();
                    if (_questsCodexBoard != null) _questsCodexBoard.Open(2);
                    else facilityStageModal?.Open(key, 0);
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "arenagate":
                    ClosePhase4Workbenches();
                    if (_endgameGateBoard != null) _endgameGateBoard.Open(0);
                    else facilityStageModal?.Open(key, 0);
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                case "production":
                    if (hamletViewport != null && hamletViewport.IsZoomed) hamletViewport.ZoomOutFromFacility();
                    if (productionPopover != null)
                    {
                        productionPopover.Open("lumberCamp");
                    }
                    else
                    {
                        facilityStageModal?.Open(key, 0);
                    }
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
                default:
                    facilityStageModal?.Open(key, 0);
                    hud?.SetCenterDockSubText("성채 복귀");
                    break;
            }
        }

        private void OnAstrolabeFocusChanged(string key, Color themeTint)
        {
            hamletViewport?.SetWheelFocusPreview(key, themeTint);
        }

        private void OnAstrolabeSelectFacility(string key)
        {
            hud?.SetCenterDockSubText("성채 복귀");
            OnHamletPinClicked(key);
        }

        private void OnAstrolabeClosed()
        {
            hamletViewport?.SetWheelFocusPreview(null, Color.clear);
            hud?.SetCenterDockSubText("퀵 셔틀");
        }

        private void OnProductionPopoverClosed(string? mutatedKey)
        {
            if (!string.IsNullOrEmpty(mutatedKey))
            {
                hamletViewport?.PulseHotspot(mutatedKey!);
            }
            hud?.SetCenterDockSubText("퀵 셔틀");
            RefreshAll();
        }

        private void OnFacilityStageClosed(string? mutatedKey)
        {
            hamletViewport?.ZoomOutFromFacility(mutatedKey);
            hud?.SetCenterDockSubText("퀵 셔틀");
            RefreshAll();
        }

        private void OnSubModalClosed()
        {
            if (hamletViewport != null && hamletViewport.IsZoomed)
            {
                hamletViewport.ZoomOutFromFacility(_selectedBuildingId);
            }
            hud?.SetCenterDockSubText("퀵 셔틀");
            RefreshAll();
        }

        public void OpenContentHub(int tabIndex, bool grimoireSubMode = false)
        {
            audioPlayer?.PlaySfx("click", 0.75f);
            if (squadOverlay != null && squadOverlay.IsOpen) squadOverlay.Close();
            if (facilityStageModal != null)
            {
                string key = tabIndex switch
                {
                    0 => "tavern",
                    1 => "market",
                    2 => "infirmary",
                    3 => grimoireSubMode ? "alchemy" : "blacksmith",
                    4 => "quests",
                    5 => "codex",
                    _ => "tavern"
                };
                facilityStageModal.Open(key, 0);
                return;
            }
            if (contentHub != null) contentHub.Open(tabIndex, grimoireSubMode);
        }

        public void OnOpenSelectedFacilityAction()
        {
            if (_econ == null) return;
            switch (_selectedBuildingId)
            {
                case "tavern":
                    OpenContentHub(0);
                    break;
                case "market":
                    OpenContentHub(1);
                    break;
                case "infirmary":
                    OpenContentHub(2);
                    break;
                case "blacksmith":
                    OpenContentHub(3, grimoireSubMode: false);
                    break;
                case "alchemy":
                    OpenContentHub(3, grimoireSubMode: true);
                    break;
                default:
                    bool paused = _econ.ToggleBuildingPause(_selectedBuildingId);
                    audioPlayer?.PlaySfx("click", 0.7f);
                    hud?.ShowBanner(paused ? "시설 가동 일시 정지" : "시설 가동 재개", new Color(0.84f, 0.90f, 1f, 1f), 1.4f);
                    RefreshAll();
                    break;
            }
        }

        private void OnSquadUpdated(string message)
        {
            audioPlayer?.PlaySfx("fever_badge", 0.85f);
            if (dataAsset != null && diorama != null && _squad != null)
            {
                diorama.SetupHeroes(dataAsset, _squad.GetActiveClassIds());
                hamletViewport?.RefreshTerraceParty(
                    dataAsset,
                    _squad.GetActiveClassIds(),
                    HasAnyWoundedHero(),
                    string.IsNullOrEmpty(message) ? null : "원정대 정비 완료!");
            }
            if (!string.IsNullOrEmpty(message))
            {
                hud?.ShowBanner(message, new Color(1f, 0.86f, 0.34f, 1f), 2.0f);
            }
            PersistProgress();
            RefreshAll();
        }

        private void PersistProgress()
        {
            if (_econ == null || _squad == null) return;
            LocalSaveService.Save(
                _econ,
                _squad,
                BattleSessionBridge.SelectedExpeditionFloor,
                BattleSessionBridge.HighestClearedFloor,
                graveyard: _graveyard,
                supplyPreset: (int)BattleSessionBridge.SelectedSupplyPreset,
                languageCode: LocalizationTable.GetCode(BattleSessionBridge.CurrentLanguage));
        }

        public void ToggleMute()
        {
            if (audioPlayer != null)
            {
                bool muted = audioPlayer.ToggleMute();
                if (!muted) audioPlayer.PlaySfx("click", 0.7f);
            }
            RefreshAll();
        }

        public void ToggleGraphicsQuality()
        {
            audioPlayer?.PlaySfx("click", 0.7f);
            BattleSessionBridge.LowPowerGraphicsMode = !BattleSessionBridge.LowPowerGraphicsMode;
            GraphicsQualityController.Apply(BattleSessionBridge.LowPowerGraphicsMode);
            hud?.ShowBanner(
                BattleSessionBridge.LowPowerGraphicsMode ? "절전 모드(LQ · 30fps) 전환" : "고화질 모드(HQ · 60fps · Bloom) 전환",
                new Color(1f, 0.86f, 0.34f, 1f),
                1.6f);
            RefreshAll();
        }

        private void OnDestroy()
        {
#if UNITY_EDITOR
            GraphicsQualityController.RestoreEditorVolumeDefaults();
#endif
        }

        private List<BuildingState> GetBuildingsForDistrict(string district)
        {
            var list = new List<BuildingState>(5);
            if (_econ == null) return list;
            for (int i = 0; i < _econ.Buildings.Count; i++)
            {
                var b = _econ.Buildings[i];
                if (EconomySimulator.GetBuildingDistrict(b.Id) == district)
                {
                    list.Add(b);
                }
            }
            return list;
        }

        private bool HasAnyWoundedHero()
        {
            if (_squad == null) return false;
            for (int i = 0; i < _squad.Roster.Count; i++)
            {
                var h = _squad.Roster[i];
                var st = _squad.ComputeHeroStats(h, _graveyard);
                int curHp = h.CurrentHp < 0 ? st.Hp : h.CurrentHp;
                if (h.HasTrauma || curHp < st.Hp) return true;
            }
            return false;
        }

        private void MountPhase1DiegeticOverlays()
        {
            if (hud == null || _econ == null) return;
            Transform? canvasRoot = hud.RootCanvasTransform;
            if (canvasRoot == null) return;
            TMP_FontAsset? font = hud.PrimaryFont;

            // Tooltip popover on top of canvas
            var ttGo = new GameObject("DiegeticTooltipPopover", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            ttGo.transform.SetParent(canvasRoot, false);
            var ttRt = ttGo.GetComponent<RectTransform>();
            ttRt.anchorMin = Vector2.zero;
            ttRt.anchorMax = Vector2.one;
            ttRt.offsetMin = Vector2.zero;
            ttRt.offsetMax = Vector2.zero;
            ttGo.GetComponent<UnityEngine.UI.Image>().color = new Color(0f, 0f, 0f, 0f);
            _tooltipPopover = ttGo.AddComponent<DiegeticTooltipPopoverUI>();

            _bonfireWidget = CitadelBonfireWidgetUI.BuildRuntimeUI(canvasRoot, font, artCatalog);
            // Place bonfire widget strictly BELOW modals/stage overlays so it never covers FacilityStageModalUI or drawers
            if (facilityStageModal != null)
            {
                _bonfireWidget.transform.SetSiblingIndex(Mathf.Max(0, facilityStageModal.transform.GetSiblingIndex()));
            }
            _bonfireWidget.Initialize(
                _econ,
                msg =>
                {
                    audioPlayer?.PlaySfx("fire", 0.85f);
                    HapticFeedbackService.Trigger(HapticStyle.Heavy);
                    hud.ShowBanner(msg, DiegeticDesignTokens.BonfireWarmAmbient, 1.8f);
                    PersistProgress();
                    RefreshAll();
                },
                gained =>
                {
                    audioPlayer?.PlaySfx("click", 0.7f);
                    HapticFeedbackService.Trigger(HapticStyle.Light);
                    if (gained > 0) PersistProgress();
                    RefreshAll();
                });
            DiegeticUiPolish.AttachPanelAndButtonPolish(_bonfireWidget.gameObject, () => audioPlayer?.PlayUiSfx("click", 0.50f), attachPopTween: false);

            _resourceDrawer = CitadelResourceDrawerUI.BuildRuntimeUI(canvasRoot, font);
            _resourceDrawer.Initialize(_econ, artCatalog, _tooltipPopover);
            DiegeticUiPolish.AttachPanelAndButtonPolish(_resourceDrawer.gameObject, () => audioPlayer?.PlayUiSfx("click", 0.50f), attachPopTween: true);
            hud.AttachResourceHeaderTap(() => OpenResourceDrawer(0));

            _offlineTimelapse = CitadelOfflineTimelapseUI.BuildRuntimeUI(canvasRoot, font);
            DiegeticUiPolish.AttachPanelAndButtonPolish(_offlineTimelapse.gameObject, () => audioPlayer?.PlayUiSfx("click", 0.55f), attachPopTween: true);

            if (_bundle != null && _squad != null)
            {
                _expeditionPrepModal = ExpeditionPrepModalUI.BuildRuntimeUI(canvasRoot, font, artCatalog);
                _expeditionPrepModal.Initialize(_bundle, artCatalog, _squad, _econ, _infirmary, _tooltipPopover, LaunchExpeditionNow);
                DiegeticUiPolish.AttachPanelAndButtonPolish(_expeditionPrepModal.gameObject, () => audioPlayer?.PlayUiSfx("click", 0.55f), attachPopTween: true);

                _forgeWorkbench = ForgeWorkbenchUI.BuildRuntimeUI(canvasRoot, font);
                _forgeWorkbench.Initialize(
                    _bundle, _econ, _squad, _tooltipPopover,
                    msg => { audioPlayer?.PlayUiSfx("forge", 0.85f); HapticFeedbackService.Trigger(HapticStyle.Medium); hud?.ShowBanner(msg, DiegeticDesignTokens.BrassHighlight, 1.8f); },
                    () => facilityStageModal?.Open("blacksmith", 0),
                    () => { PersistProgress(); RefreshAll(); });
                DiegeticUiPolish.AttachPanelAndButtonPolish(_forgeWorkbench.gameObject, () => audioPlayer?.PlayUiSfx("click", 0.55f), attachPopTween: true);

                _alchemyWorkbench = AlchemyWorkbenchUI.BuildRuntimeUI(canvasRoot, font);
                _alchemyWorkbench.Initialize(
                    _bundle, _econ, _squad,
                    msg => { audioPlayer?.PlayUiSfx("magic", 0.85f); HapticFeedbackService.Trigger(HapticStyle.Medium); hud?.ShowBanner(msg, DiegeticDesignTokens.AetherCyan, 1.8f); },
                    () => facilityStageModal?.Open("alchemy", 0),
                    () => { PersistProgress(); RefreshAll(); });
                DiegeticUiPolish.AttachPanelAndButtonPolish(_alchemyWorkbench.gameObject, () => audioPlayer?.PlayUiSfx("click", 0.55f), attachPopTween: true);

                _heroConstellationUi = HeroDetailConstellationUI.BuildRuntimeUI(canvasRoot, font);
                _heroConstellationUi.Initialize(
                    _bundle, artCatalog, _econ, _squad, BattleSessionBridge.ActiveBonds,
                    msg => { audioPlayer?.PlayUiSfx("confirm", 0.85f); HapticFeedbackService.Trigger(HapticStyle.Success); hud?.ShowBanner(msg, DiegeticDesignTokens.BrassHighlight, 1.8f); },
                    () => _forgeWorkbench?.Open(1),
                    () => { PersistProgress(); RefreshAll(); });
                DiegeticUiPolish.AttachPanelAndButtonPolish(_heroConstellationUi.gameObject, () => audioPlayer?.PlayUiSfx("click", 0.55f), attachPopTween: true);

                BattleSessionBridge.ActiveArena ??= new ArenaService();
                BattleSessionBridge.ActiveInvasion ??= new InvasionService();
                BattleSessionBridge.ActiveFactionWar ??= new FactionWarService();
                BattleSessionBridge.ActiveNemesis ??= new NemesisRaidService();

                _utilityWorkbench = UtilityFacilitiesWorkbenchUI.BuildRuntimeUI(canvasRoot, font);
                _utilityWorkbench.Initialize(
                    _bundle, _econ, _squad, _tavern, _infirmary, _market, _graveyard,
                    msg => { audioPlayer?.PlayUiSfx("confirm", 0.78f); HapticFeedbackService.Trigger(HapticStyle.Light); hud?.ShowBanner(msg, DiegeticDesignTokens.BrassHighlight, 1.8f); },
                    facKey => facilityStageModal?.Open(facKey, 0),
                    () => { PersistProgress(); RefreshAll(); });
                DiegeticUiPolish.AttachPanelAndButtonPolish(_utilityWorkbench.gameObject, () => audioPlayer?.PlayUiSfx("click", 0.55f), attachPopTween: true);

                _questsCodexBoard = QuestsAndCodexBoardUI.BuildRuntimeUI(canvasRoot, font);
                _questsCodexBoard.Initialize(
                    _bundle, _econ, _quests, _codex,
                    msg => { audioPlayer?.PlayUiSfx("confirm", 0.85f); HapticFeedbackService.Trigger(HapticStyle.Success); hud?.ShowBanner(msg, DiegeticDesignTokens.AetherCyan, 1.8f); },
                    () => { PersistProgress(); RefreshAll(); });
                DiegeticUiPolish.AttachPanelAndButtonPolish(_questsCodexBoard.gameObject, () => audioPlayer?.PlayUiSfx("click", 0.55f), attachPopTween: true);

                _endgameGateBoard = EndgameGateBoardUI.BuildRuntimeUI(canvasRoot, font);
                _endgameGateBoard.Initialize(
                    _econ, _squad, artCatalog,
                    BattleSessionBridge.ActiveArena,
                    BattleSessionBridge.ActiveInvasion,
                    BattleSessionBridge.ActiveFactionWar,
                    BattleSessionBridge.ActiveNemesis,
                    msg => { audioPlayer?.PlayUiSfx("warning", 0.80f); HapticFeedbackService.Trigger(HapticStyle.Medium); hud?.ShowBanner(msg, DiegeticDesignTokens.AbyssCorrupt, 1.8f); },
                    () =>
                    {
                        BattleSessionBridge.PendingEncounter = null;
                        BattleSessionBridge.ReturnSceneName = "CitadelScene";
                        SceneManager.LoadScene("BattlePrototype");
                    },
                    () => { PersistProgress(); RefreshAll(); });
                DiegeticUiPolish.AttachPanelAndButtonPolish(_endgameGateBoard.gameObject, () => audioPlayer?.PlayUiSfx("click", 0.55f), attachPopTween: true);

                _onboardingOverlay = OnboardingSpotlightUI.BuildRuntimeUI(
                    canvasRoot, font,
                    onNext: () =>
                    {
                        audioPlayer?.PlayUiSfx("click", 0.65f);
                        HapticFeedbackService.Trigger(HapticStyle.Light);
                        _onboarding.AdvanceStep();
                        var next = _onboarding.GetCurrentStep();
                        if (next != null)
                        {
                            if (TryResolveSpotlightBounds(next.TargetKey, out var bMin, out var bMax))
                                _onboardingOverlay?.ShowStep(next, _onboarding.CoreSteps.Count, bMin, bMax);
                            else
                                _onboardingOverlay?.ShowStep(next, _onboarding.CoreSteps.Count);
                        }
                        else _onboardingOverlay?.Hide();
                    },
                    onSkip: () =>
                    {
                        audioPlayer?.PlayUiSfx("click", 0.65f);
                        HapticFeedbackService.Trigger(HapticStyle.Light);
                        _onboarding.SkipAll();
                        _onboardingOverlay?.Hide();
                    });
                DiegeticUiPolish.AttachPanelAndButtonPolish(_onboardingOverlay.gameObject, null, attachPopTween: true);
            }
        }

        private void ClosePhase4Workbenches()
        {
            if (_forgeWorkbench != null && _forgeWorkbench.IsOpen) _forgeWorkbench.Close();
            if (_alchemyWorkbench != null && _alchemyWorkbench.IsOpen) _alchemyWorkbench.Close();
            if (_heroConstellationUi != null && _heroConstellationUi.IsOpen) _heroConstellationUi.Close();
            if (_utilityWorkbench != null && _utilityWorkbench.IsOpen) _utilityWorkbench.Close();
            if (_questsCodexBoard != null && _questsCodexBoard.IsOpen) _questsCodexBoard.Close();
            if (_endgameGateBoard != null && _endgameGateBoard.IsOpen) _endgameGateBoard.Close();
        }

        public void OpenResourceDrawer(int tabIndex = 0)
        {
            if (_resourceDrawer == null) return;
            audioPlayer?.PlaySfx("click", 0.75f);
            _resourceDrawer.Open(tabIndex);
        }

        public void OpenCanonicalOfflineTimelapse(int elapsedSeconds)
        {
            if (_econ == null || _offlineTimelapse == null) return;
            var rep = _econ.CalculateOfflineSettlement24h(elapsedSeconds, applyToResources: false);
            if (!rep.ShouldShowModal) return;
            _offlineTimelapse.Show(rep, claimed =>
            {
                _econ.CalculateOfflineSettlement24h(claimed.CappedSeconds, applyToResources: true);
                audioPlayer?.PlaySfx("fever_badge", 0.9f);
                HapticFeedbackService.Trigger(HapticStyle.Success);
                hud?.ShowBanner($"오프라인 {claimed.CappedSeconds / 60}분 정산 수령 완료!", DiegeticDesignTokens.BrassHighlight, 2.2f);
                PersistProgress();
                RefreshAll();
            });
        }

        private void Update()
        {
            if (_econ == null) return;
            if (_bonfireWidget != null)
            {
                bool anyOverlayOpen =
                    (facilityStageModal != null && facilityStageModal.IsOpen) ||
                    (squadOverlay != null && squadOverlay.IsOpen) ||
                    (astrolabeWheel != null && astrolabeWheel.IsOpen) ||
                    (productionPopover != null && productionPopover.IsOpen) ||
                    (_resourceDrawer != null && _resourceDrawer.IsOpen) ||
                    (_offlineTimelapse != null && _offlineTimelapse.IsOpen) ||
                    (_expeditionPrepModal != null && _expeditionPrepModal.IsOpen) ||
                    (_forgeWorkbench != null && _forgeWorkbench.IsOpen) ||
                    (_alchemyWorkbench != null && _alchemyWorkbench.IsOpen) ||
                    (_heroConstellationUi != null && _heroConstellationUi.IsOpen) ||
                    (_utilityWorkbench != null && _utilityWorkbench.IsOpen) ||
                    (_questsCodexBoard != null && _questsCodexBoard.IsOpen) ||
                    (_endgameGateBoard != null && _endgameGateBoard.IsOpen);
                _bonfireWidget.gameObject.SetActive(!anyOverlayOpen);
                audioPlayer?.SetBgmDucking(anyOverlayOpen);
            }
            if (_econ.BonfireWarmthActive && _econ.BonfireWarmthSecondsRemaining > 0.0)
            {
                _econ.BonfireWarmthSecondsRemaining = Math.Max(0.0, _econ.BonfireWarmthSecondsRemaining - Time.deltaTime);
                if (_econ.BonfireWarmthSecondsRemaining <= 0.0)
                {
                    _econ.BonfireWarmthActive = false;
                    _econ.SetBonfireStateForTest(0, 0.0, _econ.BonfireDailyCharges);
                    RefreshAll();
                    return;
                }
                _warmthUiRefreshAccum += Time.unscaledDeltaTime;
                if (_warmthUiRefreshAccum >= 0.5f)
                {
                    _warmthUiRefreshAccum = 0f;
                    _bonfireWidget?.Refresh();
                }
            }
        }

        private void RefreshAll()
        {
            if (_econ == null || dataAsset == null || diorama == null || hud == null) return;
            var districtList = GetBuildingsForDistrict(_selectedDistrict);
            var selected = _econ.FindBuilding(_selectedBuildingId);
            if (selected == null && districtList.Count > 0)
            {
                selected = districtList[0];
                _selectedBuildingId = selected.Id;
            }

            bool muted = audioPlayer != null && audioPlayer.IsMuted;
            diorama.RefreshDiorama(districtList, _selectedBuildingId, dataAsset, _econ.BonfireWarmthActive);
            if (hamletViewport != null && _squad != null)
            {
                hamletViewport.RefreshWorldState(_econ, _squad, _quests, _codex, _infirmary, _econ.BonfireWarmthActive);
                hamletViewport.RefreshTerraceParty(dataAsset, _squad.GetActiveClassIds(), HasAnyWoundedHero());
            }
            _bonfireWidget?.Refresh();
            if (_resourceDrawer != null && _resourceDrawer.IsOpen) _resourceDrawer.Refresh();
            hud.Refresh(
                _econ,
                _selectedDistrict,
                districtList,
                selected,
                BattleSessionBridge.SelectedExpeditionFloor,
                muted,
                BattleSessionBridge.SelectedSupplyPreset,
                BattleSessionBridge.CurrentLanguage,
                _codex,
                _quests);
        }
    }
}
