#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using TMPro;
using UnityEngine;

namespace LimboTales.Presentation.Exploration
{
    public sealed class ExplorationHud : MonoBehaviour
    {
        [Header("Top Header Bar")]
        [SerializeField] private TextMeshProUGUI? floorLabel;
        [SerializeField] private UnityEngine.UI.Button? floorPrevButton;
        [SerializeField] private UnityEngine.UI.Button? floorNextButton;
        [SerializeField] private TextMeshProUGUI? foodLabel;
        [SerializeField] private TextMeshProUGUI? torchLabel;
        [SerializeField] private TextMeshProUGUI? dangerLabel;
        [SerializeField] private TextMeshProUGUI? goldLabel;
        [SerializeField] private UnityEngine.UI.Image? progressFill;
        [SerializeField] private TextMeshProUGUI? progressText;
        [SerializeField] private UnityEngine.UI.Button? muteButton;
        [SerializeField] private TextMeshProUGUI? muteButtonLabel;

        [Header("Banner")]
        [SerializeField] private GameObject? bannerRoot;
        [SerializeField] private TextMeshProUGUI? bannerText;

        [Header("Context Panel (Supply vs Event vs Boss Portal)")]
        [SerializeField] private GameObject? supplyGroup;
        [SerializeField] private UnityEngine.UI.Button? torchButton;
        [SerializeField] private TextMeshProUGUI? torchButtonLabel;
        [SerializeField] private UnityEngine.UI.Button? campButton;
        [SerializeField] private TextMeshProUGUI? campButtonLabel;
        [SerializeField] private UnityEngine.UI.Button? potionButton;
        [SerializeField] private TextMeshProUGUI? potionButtonLabel;
        [SerializeField] private UnityEngine.UI.Button? quickBoss5Button;
        [SerializeField] private TextMeshProUGUI? resourceSummaryLabel;

        [SerializeField] private GameObject? eventGroup;
        [SerializeField] private TextMeshProUGUI? eventTitleText;
        [SerializeField] private TextMeshProUGUI? eventDescText;
        [SerializeField] private UnityEngine.UI.Button[] eventOptionButtons = new UnityEngine.UI.Button[3];
        [SerializeField] private TextMeshProUGUI[] eventOptionLabels = new TextMeshProUGUI[3];

        [SerializeField] private GameObject? bossPortalGroup;
        [SerializeField] private TextMeshProUGUI? bossPortalTitleText;
        [SerializeField] private UnityEngine.UI.Button? normalBossButton;
        [SerializeField] private UnityEngine.UI.Button? overchargeBossButton;

        [Header("Action Row")]
        [SerializeField] private UnityEngine.UI.Button? resetRunButton;
        [SerializeField] private UnityEngine.UI.Button? advanceButton;
        [SerializeField] private TextMeshProUGUI? advanceButtonLabel;

        [Header("Bottom Party Strip")]
        [SerializeField] private TextMeshProUGUI[] partyNameLabels = new TextMeshProUGUI[3];
        [SerializeField] private UnityEngine.UI.Image[] partyHpFills = new UnityEngine.UI.Image[3];
        [SerializeField] private UnityEngine.UI.Image[] partyMpFills = new UnityEngine.UI.Image[3];

        [Header("Commercial UI Extensions")]
        [SerializeField] private UnityEngine.UI.Image? torchFill;
        [SerializeField] private bool useCompactTopPills;

        [Header("Wave 3 Bag, Transport & Camp Banter")]
        [SerializeField] private UnityEngine.UI.Button? bagButton;
        [SerializeField] private TextMeshProUGUI? bagButtonLabel;
        [SerializeField] private ExplorationExtraOverlaysUI? extraOverlays;

        private readonly string[] _optionIds = new string[3];
        private ExplorationDirector? _director;
        private float _bannerTimer;

        public void BindDirector(ExplorationDirector director)
        {
            _director = director;

            Wire(floorPrevButton, () => _director?.ChangeFloor(-1));
            Wire(floorNextButton, () => _director?.ChangeFloor(1));
            Wire(muteButton, () => _director?.ToggleMute());
            Wire(torchButton, () => _director?.OnUseTorch());
            Wire(campButton, () => _director?.OnUseCamp());
            Wire(potionButton, () => _director?.OnUsePotion());
            Wire(bagButton, () => _director?.OnOpenBagModal());
            Wire(quickBoss5Button, () => _director?.OnQuickBossPrototypeBattle());
            Wire(normalBossButton, () => _director?.OnEnterBossPortal(false));
            Wire(overchargeBossButton, () => _director?.OnEnterBossPortal(true));
            Wire(resetRunButton, () => _director?.OnReturnToCitadel());
            Wire(advanceButton, () => _director?.OnAdvanceClicked());

            for (int i = 0; i < eventOptionButtons.Length; i++)
            {
                int idx = i;
                Wire(eventOptionButtons[idx], () =>
                {
                    if (!string.IsNullOrEmpty(_optionIds[idx]))
                    {
                        _director?.OnEventOptionClicked(_optionIds[idx]);
                    }
                });
            }

            if (bannerRoot != null) bannerRoot.SetActive(false);
        }

        public void ShowBanner(string message, Color color, float duration = 2.0f)
        {
            if (bannerRoot == null || bannerText == null) return;
            bannerText.text = message;
            bannerText.color = color;
            bannerRoot.SetActive(true);
            _bannerTimer = duration;
        }

        public void Refresh(ExplorationRunState state, bool isBusy, bool isMuted, int transportTurnsRemaining = 0)
        {
            if (floorLabel != null) floorLabel.text = state.FloorName;
            if (foodLabel != null) foodLabel.text = useCompactTopPills ? $"{state.Resources.Food}" : $"식량 {state.Resources.Food}";
            if (torchLabel != null)
            {
                torchLabel.text = useCompactTopPills ? $"{state.TorchPercent}%" : $"횃불 {state.TorchPercent}%";
                torchLabel.color = state.TorchPercent < 30 ? new Color(1f, 0.65f, 0.65f, 1f) : Color.white;
            }
            if (torchFill != null)
            {
                torchFill.fillAmount = Mathf.Clamp01(state.TorchPercent / 100f);
                torchFill.color = state.TorchPercent > 60
                    ? new Color(0.84f, 0.46f, 0.12f, 1f)
                    : (state.TorchPercent >= 30 ? new Color(0.76f, 0.30f, 0.12f, 1f) : new Color(0.74f, 0.16f, 0.22f, 1f));
            }
            if (dangerLabel != null)
            {
                dangerLabel.text = useCompactTopPills ? $"{state.DangerPercent}%" : $"위험 {state.DangerPercent}%";
                dangerLabel.color = state.DangerPercent >= 60 ? new Color(1f, 0.42f, 0.42f, 1f) : new Color(0.84f, 0.86f, 0.94f, 1f);
            }
            if (goldLabel != null) goldLabel.text = $"{state.Resources.Gold}G";

            if (progressFill != null)
            {
                progressFill.fillAmount = state.MaxDistance > 0 ? Mathf.Clamp01((float)state.Distance / state.MaxDistance) : 0f;
            }
            if (progressText != null)
            {
                progressText.text = state.BossDefeated
                    ? $"{state.FloorName} 정복 완료!"
                    : $"보스까지 {state.Distance}/{state.MaxDistance}";
            }

            if (muteButtonLabel != null)
            {
                muteButtonLabel.text = isMuted ? "MUTE" : "SFX ON";
                muteButtonLabel.color = isMuted ? new Color(1f, 0.45f, 0.45f, 1f) : new Color(0.55f, 0.90f, 1f, 1f);
            }

            // Context Panel mode: BossPortal vs Event vs Supply
            bool showEvent = state.ActiveEvent != null;
            bool showPortal = !showEvent && state.AtBossPortal;
            bool showSupply = !showEvent && !showPortal;

            if (supplyGroup != null) supplyGroup.SetActive(showSupply);
            if (eventGroup != null) eventGroup.SetActive(showEvent);
            if (bossPortalGroup != null) bossPortalGroup.SetActive(showPortal);

            if (showSupply)
            {
                if (torchButtonLabel != null) torchButtonLabel.text = $"횃불 ({state.Resources.Torches})";
                if (campButtonLabel != null) campButtonLabel.text = $"야영 ({state.Resources.CampKits})";
                if (potionButtonLabel != null) potionButtonLabel.text = $"물약 ({state.Resources.Potions})";
                if (bagButtonLabel != null) bagButtonLabel.text = $"배낭 {state.Bag.Slots.Count}/16";
                if (torchButton != null) torchButton.interactable = !isBusy && state.Resources.Torches > 0 && state.TorchPercent < 100;
                if (campButton != null) campButton.interactable = !isBusy && state.Resources.CampKits > 0;
                if (potionButton != null) potionButton.interactable = !isBusy && state.Resources.Potions > 0;
                if (bagButton != null) bagButton.interactable = !isBusy;
                if (quickBoss5Button != null) quickBoss5Button.interactable = !isBusy;
                if (resourceSummaryLabel != null)
                {
                    string atkTxt = state.ActiveAtkBuffPct > 0.001 ? $" · 공격+{Mathf.RoundToInt((float)(state.ActiveAtkBuffPct * 100))}%" : string.Empty;
                    string trTxt = transportTurnsRemaining > 0 ? $" · [이송 {transportTurnsRemaining}T]" : string.Empty;
                    resourceSummaryLabel.text = $"목재 {state.Resources.Wood} · 석재 {state.Resources.Stone} · 에테르 {state.Resources.Ether} · 승전 {state.BattlesWon}{atkTxt}{trTxt}";
                }
            }
            else if (showEvent && state.ActiveEvent != null)
            {
                var ev = state.ActiveEvent;
                if (eventTitleText != null) eventTitleText.text = ev.Title;
                if (eventDescText != null) eventDescText.text = ev.Description;
                for (int i = 0; i < eventOptionButtons.Length; i++)
                {
                    var btn = eventOptionButtons[i];
                    var lbl = i < eventOptionLabels.Length ? eventOptionLabels[i] : null;
                    if (btn == null) continue;
                    bool hasOpt = i < ev.Options.Count;
                    btn.gameObject.SetActive(hasOpt);
                    btn.interactable = !isBusy && hasOpt;
                    if (hasOpt)
                    {
                        _optionIds[i] = ev.Options[i].Id;
                        if (lbl != null) lbl.text = ev.Options[i].Label;
                    }
                }
            }
            else if (showPortal)
            {
                if (bossPortalTitleText != null) bossPortalTitleText.text = $"{state.FloorName} 보스 차원문 출현!";
                if (normalBossButton != null) normalBossButton.interactable = !isBusy;
                if (overchargeBossButton != null) overchargeBossButton.interactable = !isBusy;
            }

            if (advanceButton != null)
            {
                advanceButton.interactable = !isBusy && !showEvent && !state.AtBossPortal && !state.BossDefeated;
            }
            if (advanceButtonLabel != null)
            {
                if (state.BossDefeated) advanceButtonLabel.text = "정복 완료 (층 변경)";
                else if (state.AtBossPortal) advanceButtonLabel.text = "보스 차원문 대기";
                else if (showEvent) advanceButtonLabel.text = "이벤트 선택 필요";
                else advanceButtonLabel.text = "전진하기 >";
            }

            if (floorPrevButton != null) floorPrevButton.interactable = !isBusy && state.Floor > 1;
            if (floorNextButton != null) floorNextButton.interactable = !isBusy && state.Floor < FloorEncounterCatalog.MaxFloor;

            for (int i = 0; i < 3; i++)
            {
                if (i >= state.Party.Count) continue;
                var h = state.Party[i];
                if (i < partyNameLabels.Length && partyNameLabels[i] != null)
                {
                    int pct = h.MaxHp > 0 ? Mathf.RoundToInt((float)h.CurrentHp / h.MaxHp * 100f) : 0;
                    partyNameLabels[i].text = $"{h.Name} {pct}%";
                }
                if (i < partyHpFills.Length && partyHpFills[i] != null)
                {
                    partyHpFills[i].fillAmount = h.MaxHp > 0 ? Mathf.Clamp01((float)h.CurrentHp / h.MaxHp) : 0f;
                }
                if (i < partyMpFills.Length && partyMpFills[i] != null)
                {
                    partyMpFills[i].fillAmount = h.MaxMp > 0 ? Mathf.Clamp01((float)h.CurrentMp / h.MaxMp) : 0f;
                }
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
            TextMeshProUGUI floorLbl, UnityEngine.UI.Button fPrev, UnityEngine.UI.Button fNext,
            TextMeshProUGUI foodLbl, TextMeshProUGUI torchLbl, TextMeshProUGUI dangerLbl, TextMeshProUGUI goldLbl,
            UnityEngine.UI.Image progFill, TextMeshProUGUI progTxt,
            UnityEngine.UI.Button mBtn, TextMeshProUGUI mLbl,
            GameObject banRoot, TextMeshProUGUI banTxt,
            GameObject supGrp, UnityEngine.UI.Button tBtn, TextMeshProUGUI tLbl,
            UnityEngine.UI.Button cBtn, TextMeshProUGUI cLbl,
            UnityEngine.UI.Button pBtn, TextMeshProUGUI pLbl,
            UnityEngine.UI.Button qBossBtn, TextMeshProUGUI resSumLbl,
            GameObject evGrp, TextMeshProUGUI evTitle, TextMeshProUGUI evDesc,
            UnityEngine.UI.Button[] evOptBtns, TextMeshProUGUI[] evOptLbls,
            GameObject portalGrp, TextMeshProUGUI portalTitle,
            UnityEngine.UI.Button normBossBtn, UnityEngine.UI.Button overBossBtn,
            UnityEngine.UI.Button rstBtn, UnityEngine.UI.Button advBtn, TextMeshProUGUI advLbl,
            TextMeshProUGUI[] pNames, UnityEngine.UI.Image[] pHps, UnityEngine.UI.Image[] pMps)
        {
            floorLabel = floorLbl;
            floorPrevButton = fPrev;
            floorNextButton = fNext;
            foodLabel = foodLbl;
            torchLabel = torchLbl;
            dangerLabel = dangerLbl;
            goldLabel = goldLbl;
            progressFill = progFill;
            progressText = progTxt;
            muteButton = mBtn;
            muteButtonLabel = mLbl;
            bannerRoot = banRoot;
            bannerText = banTxt;
            supplyGroup = supGrp;
            torchButton = tBtn;
            torchButtonLabel = tLbl;
            campButton = cBtn;
            campButtonLabel = cLbl;
            potionButton = pBtn;
            potionButtonLabel = pLbl;
            quickBoss5Button = qBossBtn;
            resourceSummaryLabel = resSumLbl;
            eventGroup = evGrp;
            eventTitleText = evTitle;
            eventDescText = evDesc;
            eventOptionButtons = evOptBtns;
            eventOptionLabels = evOptLbls;
            bossPortalGroup = portalGrp;
            bossPortalTitleText = portalTitle;
            normalBossButton = normBossBtn;
            overchargeBossButton = overBossBtn;
            resetRunButton = rstBtn;
            advanceButton = advBtn;
            advanceButtonLabel = advLbl;
            partyNameLabels = pNames;
            partyHpFills = pHps;
            partyMpFills = pMps;
        }

        public void AssignCommercialUiReferences(UnityEngine.UI.Image? tFill, bool compactPills)
        {
            torchFill = tFill;
            useCompactTopPills = compactPills;
        }

        public void AssignExtraUiReferences(UnityEngine.UI.Button? bBtn, TextMeshProUGUI? bLbl, ExplorationExtraOverlaysUI? overlays)
        {
            bagButton = bBtn;
            bagButtonLabel = bLbl;
            extraOverlays = overlays;
        }

        public void ShowBagModal(
            BagInventory bag,
            SquadManager? squad,
            EmergencyTransportService? transport,
            Action onChanged,
            Action<string, string> onStartTransport)
        {
            extraOverlays?.OpenBag(bag, squad, transport, onChanged, onStartTransport);
        }

        public TMP_FontAsset? PrimaryFont => floorLabel != null ? floorLabel.font : null;
        public Transform? RootCanvasTransform => GetComponentInParent<Canvas>()?.transform;

        public void ShowCampBanter(CampBanterResult? banter, BondManager? bonds, IReadOnlyList<RosterHeroState> party)
        {
            extraOverlays?.ShowCampBanter(banter, bonds, party);
        }
    }
}
