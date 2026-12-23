#nullable enable
using System.Collections;
using System.Collections.Generic;
using LimboTales.Core.Data;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;
using LimboTales.Core.Progression;
using LimboTales.Core.Squad;
using LimboTales.Data;
using LimboTales.Presentation.Battle;
using LimboTales.Presentation.Common;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LimboTales.Presentation.Exploration
{
    public sealed class ExplorationDirector : MonoBehaviour
    {
        [Header("Scene & Data References")]
        [SerializeField] private PrototypeDataAsset? dataAsset;
        [SerializeField] private CorridorWalker? walker;
        [SerializeField] private ExplorationHud? hud;
        [SerializeField] private BattleAudioPlayer? audioPlayer;
        [SerializeField] private int defaultFloor = 1;
        [SerializeField] private int randomSeed = 2026;

        private PrototypeDataBundle? _bundle;
        private ExplorationSimulator? _sim;
        private BondManager? _bonds;
        private EmergencyTransportService? _transport;
        private CodexManager? _codex;
        private ExplorationDiegeticOverlayUI? _diegeticOverlay;
        private bool _isBusy;

        public ExplorationSimulator? Simulator => _sim;
        public PrototypeDataAsset? DataAsset => dataAsset;
        public BondManager? Bonds => _bonds;
        public EmergencyTransportService? Transport => _transport;
        public ExplorationDiegeticOverlayUI? DiegeticOverlay => _diegeticOverlay;

        public void ConfigureReferences(
            PrototypeDataAsset asset,
            CorridorWalker corridorWalker,
            ExplorationHud explorationHud,
            BattleAudioPlayer? audio)
        {
            dataAsset = asset;
            walker = corridorWalker;
            hud = explorationHud;
            audioPlayer = audio;
        }

        private void Start()
        {
            if (dataAsset == null || walker == null || hud == null)
            {
                Debug.LogError("[ExplorationDirector] Missing required scene references.");
                return;
            }

            _bundle = dataAsset.LoadCoreBundle();
            _bonds = BattleSessionBridge.ActiveBonds ?? new BondManager();
            BattleSessionBridge.ActiveBonds = _bonds;
            _transport = BattleSessionBridge.ActiveTransport ?? new EmergencyTransportService();
            BattleSessionBridge.ActiveTransport = _transport;
            _codex = BattleSessionBridge.ActiveCodex;
            hud.BindDirector(this);
            MountDiegeticOverlay();
            GraphicsQualityController.Apply(BattleSessionBridge.LowPowerGraphicsMode);

            if (audioPlayer != null)
            {
                audioPlayer.BindData(dataAsset);
                audioPlayer.PlayBgm(dataAsset.explorationBgm != null ? dataAsset.explorationBgm : dataAsset.battleBgm);
            }

            if (BattleSessionBridge.ActiveSimulator != null && BattleSessionBridge.ActiveRun != null)
            {
                _sim = BattleSessionBridge.ActiveSimulator;
                SetupWalkerVisuals(_sim.State.Floor);
                walker.SetTorchLevel(_sim.State.TorchPercent);
                if (!string.IsNullOrEmpty(BattleSessionBridge.LastBattleSummary))
                {
                    hud.ShowBanner(BattleSessionBridge.LastBattleSummary!, new Color(1f, 0.85f, 0.30f, 1f), 2.5f);
                    BattleSessionBridge.LastBattleSummary = null;
                }
            }
            else
            {
                int floor = Mathf.Clamp(BattleSessionBridge.SelectedExpeditionFloor, 1, FloorEncounterCatalog.MaxFloor);
                var prepared = BattleSessionBridge.PreparedExpeditionResources;
                BattleSessionBridge.PreparedExpeditionResources = null;
                StartFreshFloorRun(floor, prepared);
            }

            RefreshAll();
        }

        public void OnReturnToCitadel()
        {
            if (_isBusy) return;
            audioPlayer?.PlaySfx("click", 0.75f);
            if (_sim != null)
            {
                var econ = BattleSessionBridge.ActiveEconomy ?? new LimboTales.Core.Citadel.EconomySimulator();
                _sim.State.Bag.DepositAllToCitadel(econ);
                var res = _sim.State.Resources;
                econ.DepositExpeditionLoot(res.Gold, res.Wood, res.Stone, res.Ether);
                BattleSessionBridge.ActiveEconomy = econ;
                if (_sim.State.BossDefeated)
                {
                    BattleSessionBridge.HighestClearedFloor = Mathf.Max(BattleSessionBridge.HighestClearedFloor, _sim.State.Floor);
                }
                if (BattleSessionBridge.ActiveSquad != null)
                {
                    LocalSaveService.Save(
                        econ,
                        BattleSessionBridge.ActiveSquad,
                        BattleSessionBridge.SelectedExpeditionFloor,
                        BattleSessionBridge.HighestClearedFloor,
                        graveyard: BattleSessionBridge.ActiveGraveyard);
                }
                BattleSessionBridge.LastCitadelBanner =
                    $"성채 귀환! ({_sim.State.FloorName} · 승전 {_sim.State.BattlesWon}회 · +{res.Gold}G, +{res.Ether} 에테르 정산)";
            }

            BattleSessionBridge.ActiveRun = null;
            BattleSessionBridge.ActiveSimulator = null;
            BattleSessionBridge.PendingEncounter = null;
            BattleSessionBridge.ReturnSceneName = null;
            SceneManager.LoadScene("CitadelScene");
        }

        public void StartFreshFloorRun(int floor, RunResources? carryResources = null)
        {
            if (_bundle == null || dataAsset == null || walker == null) return;

            var party = BuildInitialParty(_bundle);
            _sim = new ExplorationSimulator(_bundle, new SeededRandomProvider(randomSeed));
            _sim.StartFloorRun(floor, party, carryResources);
            _sim.State.Bag.AddItem("rift_anchor", 1, "supply", label: "균열의 닻");
            _sim.State.Bag.AddItem("wood", 15, "resource", label: "영목 목재");
            _sim.State.Bag.AddItem("herb", 6, "resource", label: "심연 약초");
            _sim.State.Bag.AddItem("crystal", 2, "resource", label: "마력 수정");
            BattleSessionBridge.ActiveRun = _sim.State;
            BattleSessionBridge.ActiveSimulator = _sim;
            BattleSessionBridge.PendingEncounter = null;
            BattleSessionBridge.ReturnSceneName = SceneManager.GetActiveScene().name;

            SetupWalkerVisuals(_sim.State.Floor);
            walker.SetTorchLevel(_sim.State.TorchPercent);
            RefreshAll();
        }

        public void ChangeFloor(int delta)
        {
            if (_isBusy || _sim == null) return;
            audioPlayer?.PlaySfx("click", 0.75f);
            int targetFloor = Mathf.Clamp(_sim.State.Floor + delta, 1, FloorEncounterCatalog.MaxFloor);
            if (targetFloor == _sim.State.Floor) return;
            BattleSessionBridge.SelectedExpeditionFloor = targetFloor;
            StartFreshFloorRun(targetFloor, _sim.State.Resources);
            hud?.ShowBanner($"{_sim.State.FloorName} 진입!", new Color(0.60f, 0.90f, 1f, 1f), 1.6f);
        }

        public void OnResetRun()
        {
            if (_isBusy) return;
            audioPlayer?.PlaySfx("click", 0.75f);
            randomSeed = unchecked(randomSeed + 31);
            int floor = _sim != null ? _sim.State.Floor : defaultFloor;
            StartFreshFloorRun(floor);
            hud?.ShowBanner($"{floor}층 탐험을 새로 시작합니다.", new Color(0.85f, 0.90f, 1f, 1f), 1.5f);
        }

        public void OnAdvanceClicked()
        {
            if (_isBusy || _sim == null || _sim.State.ActiveEvent != null || _sim.State.AtBossPortal || _sim.State.BossDefeated)
            {
                return;
            }
            audioPlayer?.PlaySfx("click", 0.75f);
            LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Light);
            StartCoroutine(AdvanceStepCoroutine());
        }

        public void OnEventOptionClicked(string optionId)
        {
            if (_isBusy || _sim == null) return;
            audioPlayer?.PlaySfx("click", 0.75f);
            var res = _sim.ResolveEventOption(optionId);
            walker?.SetTorchLevel(_sim.State.TorchPercent);
            walker?.ShowLandmark(null, false);

            if (!string.IsNullOrEmpty(res.BannerMessage))
            {
                hud?.ShowBanner(res.BannerMessage, new Color(0.65f, 0.96f, 0.85f, 1f), 2.0f);
            }

            if (res.PendingBattle != null)
            {
                LaunchBattleEncounter(res.PendingBattle);
                return;
            }

            RefreshAll();
        }

        public void OnUseTorch()
        {
            if (_isBusy || _sim == null) return;
            if (_sim.UseTorch())
            {
                audioPlayer?.PlaySfx("fire", 0.75f);
                LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Medium);
                walker?.SetTorchLevel(_sim.State.TorchPercent);
                hud?.ShowBanner($"횃불 점화! 밝기 {_sim.State.TorchPercent}%", new Color(1f, 0.75f, 0.25f, 1f), 1.6f);
                RefreshAll();
            }
        }

        public void OnUsePotion()
        {
            if (_isBusy || _sim == null) return;
            if (_sim.UsePotion())
            {
                audioPlayer?.PlaySfx("heal", 0.85f);
                LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Success);
                hud?.ShowBanner("치유 물약 사용! 파티 HP 회복", new Color(0.35f, 0.96f, 0.56f, 1f), 1.6f);
                RefreshAll();
            }
        }

        public void OnUseCamp()
        {
            if (_isBusy || _sim == null) return;
            if (_sim.UseCamp())
            {
                audioPlayer?.PlaySfx("heal", 0.9f);
                LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Success);
                walker?.SetTorchLevel(_sim.State.TorchPercent);
                hud?.ShowBanner("야영 정비 완료! HP·MP·횃불 회복", new Color(0.45f, 0.95f, 0.72f, 1f), 1.8f);
                if (_bonds != null && _bundle != null && BattleSessionBridge.ActiveSquad != null)
                {
                    var activeParty = BattleSessionBridge.ActiveSquad.GetActiveParty();
                    var banter = _bonds.TriggerCampBanter(activeParty, _bundle.CampBanters, new SeededRandomProvider(randomSeed));
                    hud?.ShowCampBanter(banter, _bonds, activeParty);
                }
                RefreshAll();
            }
        }

        public void OnOpenBagModal()
        {
            if (_isBusy || _sim == null) return;
            audioPlayer?.PlaySfx("click", 0.75f);
            if (BattleSessionBridge.ActiveSquad == null && _bundle != null)
            {
                BattleSessionBridge.ActiveSquad = new SquadManager(_bundle);
            }
            hud?.ShowBagModal(_sim.State.Bag, BattleSessionBridge.ActiveSquad, _transport, RefreshAll, OnStartEmergencyTransport);
        }

        public void OnStartEmergencyTransport(string leaveHeroId, string joinHeroId)
        {
            if (_sim == null || _transport == null || BattleSessionBridge.ActiveSquad == null) return;
            if (_transport.StartTransport(leaveHeroId, joinHeroId, _sim.State.Bag, BattleSessionBridge.ActiveSquad))
            {
                audioPlayer?.PlaySfx("charge", 0.85f);
                LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Heavy);
                hud?.ShowBanner($"긴급 이송 시작! 도착까지 {_transport.Current.TurnsRemaining}턴", new Color(0.55f, 0.92f, 1f, 1f), 2.0f);
                RefreshAll();
            }
        }

        public void OnEnterBossPortal(bool overcharged)
        {
            if (_isBusy || _sim == null) return;
            audioPlayer?.PlaySfx("charge", 0.95f);
            LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Heavy);
            var bossEnc = _sim.EnterBossPortal(overcharged);
            LaunchBattleEncounter(bossEnc);
        }

        public void OnQuickBossPrototypeBattle()
        {
            if (_isBusy || _sim == null || _bundle == null) return;
            audioPlayer?.PlaySfx("charge", 0.95f);
            var enc = FloorEncounterCatalog.BuildBossEncounter(_sim.State.Floor, false, _bundle);
            _sim.State.PendingBattle = enc;
            LaunchBattleEncounter(enc);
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

        private IEnumerator AdvanceStepCoroutine()
        {
            if (_sim == null || walker == null || dataAsset == null) yield break;
            _isBusy = true;
            RefreshAll();

            var step = _sim.AdvanceStep();
            Sprite? landmark = step.NodeType switch
            {
                ExplorationNodeType.Event => dataAsset.corridorAltarSprite,
                ExplorationNodeType.Treasure => dataAsset.corridorChestSprite,
                ExplorationNodeType.BossPortal => dataAsset.corridorBossPortalSprite,
                _ => null
            };

            yield return walker.PlayMarchForwardCoroutine(0.55f, landmark);
            walker.SetTorchLevel(_sim.State.TorchPercent);

            if (_transport != null && BattleSessionBridge.ActiveSquad != null && _transport.TickStep(BattleSessionBridge.ActiveSquad) && _bundle != null)
            {
                var rebuilt = BuildInitialParty(_bundle);
                _sim.State.Party.Clear();
                _sim.State.Party.AddRange(rebuilt);
                SetupWalkerVisuals(_sim.State.Floor);
                hud?.ShowBanner("⚓ 차원 긴급 이송 완료! 교대 용병이 합류했습니다!", new Color(1f, 0.88f, 0.36f, 1f), 2.4f);
            }

            if (step.NodeType == ExplorationNodeType.Treasure)
            {
                audioPlayer?.PlaySfx("fever_badge", 0.85f);
            }
            else if (step.NodeType == ExplorationNodeType.BossPortal)
            {
                audioPlayer?.PlaySfx("charge", 0.85f);
                LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Warning);
            }
            else if (step.NodeType == ExplorationNodeType.Skirmish)
            {
                LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Warning);
            }

            if (!string.IsNullOrEmpty(step.BannerMessage))
            {
                Color banColor = step.NodeType == ExplorationNodeType.Skirmish
                    ? new Color(1f, 0.36f, 0.38f, 1f)
                    : (step.NodeType == ExplorationNodeType.BossPortal ? new Color(1f, 0.72f, 0.25f, 1f) : new Color(0.85f, 0.92f, 1f, 1f));
                hud?.ShowBanner(step.BannerMessage, banColor, 1.8f);
            }

            if (step.PendingBattle != null)
            {
                RefreshAll();
                yield return new WaitForSeconds(0.35f);
                LaunchBattleEncounter(step.PendingBattle);
                yield break;
            }

            _isBusy = false;
            RefreshAll();
        }

        private void LaunchBattleEncounter(PendingBattleEncounter encounter)
        {
            if (_sim == null) return;
            BattleSessionBridge.ActiveRun = _sim.State;
            BattleSessionBridge.ActiveSimulator = _sim;
            BattleSessionBridge.PendingEncounter = encounter;
            BattleSessionBridge.ReturnSceneName = SceneManager.GetActiveScene().name;
            SceneManager.LoadScene("BattlePrototype");
        }

        private void SetupWalkerVisuals(int floor)
        {
            if (walker == null || dataAsset == null || _sim == null) return;
            var ids = new string[3];
            for (int i = 0; i < 3 && i < _sim.State.Party.Count; i++)
            {
                ids[i] = _sim.State.Party[i].SourceDefId;
            }
            walker.SetupPartyVisuals(dataAsset, floor, ids);
        }

        private void MountDiegeticOverlay()
        {
            if (hud == null) return;
            Transform? canvasRoot = hud.RootCanvasTransform;
            if (canvasRoot == null) return;
            _diegeticOverlay = ExplorationDiegeticOverlayUI.BuildRuntimeUI(
                canvasRoot,
                hud.PrimaryFont,
                OnEventOptionClicked,
                useEmergency =>
                {
                    if (_sim == null) return;
                    var econ = BattleSessionBridge.ActiveEconomy ?? new LimboTales.Core.Citadel.EconomySimulator();
                    var res = _sim.ExecuteReturnOrEscapeCanonical(false, useEmergency, econ);
                    hud?.ShowBanner(res.Summary, res.Escaped ? DiegeticDesignTokens.EmeraldSuccess : DiegeticDesignTokens.CrimsonDanger, 2.2f);
                    if (res.Escaped) OnReturnToCitadel();
                    else RefreshAll();
                });
            if (_diegeticOverlay != null)
            {
                LimboTales.Presentation.Common.DiegeticUiPolish.AttachPanelAndButtonPolish(
                    _diegeticOverlay.gameObject,
                    () => audioPlayer?.PlayUiSfx("click", 0.55f),
                    attachPopTween: false);
            }
        }

        public void OpenTarotEventPreview(ExplorationEventDef ev)
        {
            _diegeticOverlay?.ShowTarotEvent(ev);
        }

        public void OpenBagOverlay()
        {
            if (_sim != null) _diegeticOverlay?.ShowBag(_sim.State.Bag);
        }

        public void OpenCampOverlay(CampCanonicalResult result)
        {
            _diegeticOverlay?.ShowCampResult(result);
        }

        private void RefreshAll()
        {
            if (_sim == null || hud == null) return;
            bool muted = audioPlayer != null && audioPlayer.IsMuted;
            int transportTurns = _transport != null && _transport.Current.IsActive ? _transport.Current.TurnsRemaining : 0;
            hud.Refresh(_sim.State, _isBusy, muted, transportTurns);
            _diegeticOverlay?.RefreshStatusStrip(_sim.State, transportTurns);
        }

        private static List<CombatUnitState> BuildInitialParty(PrototypeDataBundle bundle)
        {
            if (BattleSessionBridge.ActiveSquad != null)
            {
                return BattleSessionBridge.ActiveSquad.BuildCombatParty(BattleSessionBridge.ActiveGraveyard, BattleSessionBridge.ActiveCodex);
            }

            var list = new List<CombatUnitState>
            {
                CombatUnitState.FromClassDef(bundle.Classes["paladin"], "hero_paladin", positionOverride: PositionSlot.Front),
                CombatUnitState.FromClassDef(bundle.Classes["assassin"], "hero_assassin", positionOverride: PositionSlot.Mid),
                CombatUnitState.FromClassDef(bundle.Classes["elementalist"], "hero_elementalist", positionOverride: PositionSlot.Back)
            };

            const float scale = 1.6f;
            const float mpScale = 1.4f;
            foreach (var h in list)
            {
                h.MaxHp = Mathf.Max(1, Mathf.RoundToInt(h.MaxHp * scale));
                h.CurrentHp = h.MaxHp;
                h.MaxMp = Mathf.Max(1, Mathf.RoundToInt(h.MaxMp * mpScale));
                h.CurrentMp = h.MaxMp;
                h.BaseAtk = Mathf.Max(1, Mathf.RoundToInt(h.BaseAtk * scale));
                h.BaseDef = Mathf.Max(0, Mathf.RoundToInt(h.BaseDef * 1.3f));
            }
            return list;
        }
    }
}
