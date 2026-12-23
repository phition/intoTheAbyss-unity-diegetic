#nullable enable
using System;
using LimboTales.Core.Citadel;
using LimboTales.Core.Progression;
using LimboTales.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// 1-Second Production & Logistics Popover keeping the living Citadel exterior visible around it.
    /// Shows facility interior art preview, storage capacity summary, 5 infrastructure rows with PNG
    /// icons, instant upgrade/pause controls, harvest all, and bonfire kindling.
    /// </summary>
    public sealed class ProductionQuickPopoverUI : MonoBehaviour
    {
        private static readonly string[] InfraIds = { "lumberCamp", "quarry", "butchery", "cabin", "storage" };

        [Serializable]
        public sealed class InfraRowView
        {
            public Button? selectRowButton;
            public Image? rowBorder;
            public Image? iconImage;
            public TextMeshProUGUI? titleLabel;
            public TextMeshProUGUI? summaryLabel;
            public Button? upgradeButton;
            public TextMeshProUGUI? upgradeLabel;
            public Button? pauseButton;
            public TextMeshProUGUI? pauseLabel;
        }

        [Header("Header Preview")]
        [SerializeField] private Image? bannerImage;
        [SerializeField] private TextMeshProUGUI? titleLabel;
        [SerializeField] private TextMeshProUGUI? storageCapLabel;
        [SerializeField] private Button? closeButton;

        [Header("5 Infrastructure Rows")]
        [SerializeField] private InfraRowView[] rows = new InfraRowView[5];

        [Header("Footer Instant Actions")]
        [SerializeField] private Button? harvestAllButton;
        [SerializeField] private TextMeshProUGUI? harvestAllLabel;
        [SerializeField] private Button? kindleBonfireButton;
        [SerializeField] private TextMeshProUGUI? kindleBonfireLabel;

        private CitadelArtCatalog? _catalog;
        private EconomySimulator? _econ;
        private QuestManager? _quests;
        private Action<string>? _onChanged;
        private Action<string?>? _onClosed;

        private string _selectedId = "lumberCamp";
        private string? _mutatedKey;

        public bool IsOpen => gameObject.activeSelf;

        public void Initialize(
            CitadelArtCatalog? catalog,
            EconomySimulator econ,
            QuestManager? quests,
            Action<string> onChanged,
            Action<string?> onClosed)
        {
            _catalog = catalog;
            _econ = econ;
            _quests = quests;
            _onChanged = onChanged;
            _onClosed = onClosed;

            WireListeners();
            gameObject.SetActive(false);
        }

        public void AssignUiReferences(
            Image bnrImg, TextMeshProUGUI titleTxt, TextMeshProUGUI capTxt, Button clsBtn,
            InfraRowView[] infraRows,
            Button harvBtn, TextMeshProUGUI harvLbl,
            Button bfBtn, TextMeshProUGUI bfLbl)
        {
            bannerImage = bnrImg;
            titleLabel = titleTxt;
            storageCapLabel = capTxt;
            closeButton = clsBtn;
            rows = infraRows;
            harvestAllButton = harvBtn;
            harvestAllLabel = harvLbl;
            kindleBonfireButton = bfBtn;
            kindleBonfireLabel = bfLbl;
        }

        public void Open(string? focusId = null)
        {
            if (!string.IsNullOrEmpty(focusId)) _selectedId = focusId!;
            _mutatedKey = null;
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            string? m = _mutatedKey;
            _mutatedKey = null;
            _onClosed?.Invoke(m);
        }

        public void Refresh()
        {
            if (_econ == null) return;

            var sel = _econ.FindBuilding(_selectedId);
            if (titleLabel != null)
            {
                titleLabel.text = sel != null ? $"{sel.Name} · 생산·병참고" : "방주 생산·병참고 (1초 관리)";
            }
            if (storageCapLabel != null)
            {
                int basic = _econ.GetMaxResourceCapacity("wood");
                int farm = _econ.GetMaxResourceCapacity("herb");
                int rare = _econ.GetMaxResourceCapacity("crystal");
                int goldCap = _econ.GetMaxResourceCapacity("gold");
                storageCapLabel.text = $"기본 {basic} · 파밍 {farm} · 희귀 {rare} · 금고 {goldCap / 10000}만G";
            }
            if (bannerImage != null && _catalog != null)
            {
                string bgKey = _selectedId switch
                {
                    "quarry" => "menu_quarry",
                    "butchery" => "menu_butchery",
                    "cabin" => "menu_cabin",
                    "storage" => "menu_storage",
                    _ => "menu_lumber_camp"
                };
                var sp = _catalog.GetInterior(bgKey) ?? _catalog.GetInterior("menu_storage");
                if (sp != null) { bannerImage.sprite = sp; bannerImage.color = Color.white; }
            }

            for (int i = 0; i < InfraIds.Length && i < rows.Length; i++)
            {
                string bid = InfraIds[i];
                var b = _econ.FindBuilding(bid);
                var row = rows[i];
                if (b == null) continue;

                bool isSelected = string.Equals(_selectedId, bid, StringComparison.OrdinalIgnoreCase);
                _econ.GetUpgradeCost(b, out int wc, out int sc, out int gc);
                bool milestoneOk = _econ.CheckGlobalMilestoneGate(bid, b.Level + 1, out string blocker);
                bool canAfford = milestoneOk && _econ.Resources.Wood >= wc && _econ.Resources.Stone >= sc && _econ.Resources.Gold >= gc;
                string stateTag = b.IsPaused ? " · 휴업" : (b.MaxLevel > b.Level ? " · 강등↓" : string.Empty);

                if (row.rowBorder != null)
                {
                    row.rowBorder.color = b.MaxLevel > b.Level
                        ? new Color(0.88f, 0.32f, 0.39f, 1f)
                        : (isSelected ? new Color(1f, 0.86f, 0.34f, 1f) : new Color(0.55f, 0.62f, 0.58f, 0.88f));
                }
                if (row.iconImage != null && _catalog != null)
                {
                    var ico = _catalog.GetIcon(bid);
                    if (ico != null) { row.iconImage.sprite = ico; row.iconImage.color = Color.white; }
                }
                if (row.titleLabel != null)
                {
                    row.titleLabel.text = $"{b.Name} Lv.{b.Level}{stateTag}";
                }
                if (row.summaryLabel != null)
                {
                    var up = _econ.GetBuildingUpkeep(bid, b.Level);
                    string upTag = up.IsFree ? string.Empty : $" · 유지-{up.PrimaryAmount}";
                    row.summaryLabel.text = milestoneOk
                        ? $"목{wc} · 석{sc} · {gc}G{upTag}"
                        : $"잠김: {blocker}";
                }
                if (row.upgradeButton != null) row.upgradeButton.interactable = canAfford;
                if (row.upgradeLabel != null) row.upgradeLabel.text = !milestoneOk ? "잠김" : (b.Level <= 0 ? "건설" : "증축");
                if (row.pauseButton != null) row.pauseButton.gameObject.SetActive(b.Unlocked);
                if (row.pauseLabel != null) row.pauseLabel.text = b.IsPaused ? "재개" : "휴업";
            }

            if (harvestAllButton != null) harvestAllButton.interactable = true;
            if (harvestAllLabel != null) harvestAllLabel.text = "보급품 일괄 수거";
            int nextBfCost = _econ.GetNextBonfireStackWoodCost();
            if (kindleBonfireButton != null)
            {
                bool needCharge = !_econ.BonfireWarmthActive && _econ.BonfireWarmthStacks >= 4;
                kindleBonfireButton.interactable = _econ.Resources.Wood >= nextBfCost && (!needCharge || _econ.BonfireDailyCharges > 0);
            }
            if (kindleBonfireLabel != null)
            {
                kindleBonfireLabel.text = _econ.BonfireWarmthActive
                    ? $"성화 +30s (목{nextBfCost})"
                    : $"장작 {_econ.BonfireWarmthStacks}/5 (목{nextBfCost})";
            }
        }

        private void WireListeners()
        {
            Wire(closeButton, Close);
            Wire(harvestAllButton, OnHarvestAll);
            Wire(kindleBonfireButton, OnKindleBonfire);

            for (int i = 0; i < InfraIds.Length && i < rows.Length; i++)
            {
                string bid = InfraIds[i];
                var row = rows[i];
                Wire(row.selectRowButton, () => { _selectedId = bid; Refresh(); });
                Wire(row.upgradeButton, () => OnUpgradeInfra(bid));
                Wire(row.pauseButton, () => OnTogglePause(bid));
            }
        }

        private void OnUpgradeInfra(string bid)
        {
            if (_econ == null) return;
            _selectedId = bid;
            if (_econ.TryUpgradeBuilding(bid))
            {
                var b = _econ.FindBuilding(bid);
                _quests?.NotifyBuildingBuilt(bid, b?.Level ?? 1);
                int builtCount = 0;
                for (int i = 0; i < _econ.Buildings.Count; i++)
                    if (_econ.Buildings[i].Unlocked || _econ.Buildings[i].Level > 0) builtCount++;
                _quests?.NotifyCoreBuildingsCount(builtCount);

                _mutatedKey = "production";
                Refresh();
                _onChanged?.Invoke($"{b?.Name ?? bid} Lv.{b?.Level ?? 1} 완공!");
            }
            else
            {
                _onChanged?.Invoke("증축 자원이 부족합니다.");
            }
        }

        private void OnTogglePause(string bid)
        {
            if (_econ == null) return;
            _selectedId = bid;
            bool paused = _econ.ToggleBuildingPause(bid);
            _mutatedKey = "production";
            Refresh();
            _onChanged?.Invoke(paused ? "생산 시설 일시 정지" : "생산 시설 가동 재개");
        }

        private void OnHarvestAll()
        {
            if (_econ == null) return;
            var rep = _econ.CalculateOfflineSettlement(1800, applyToResources: true);
            _mutatedKey = "production";
            Refresh();
            _onChanged?.Invoke($"생산 일괄 수거! +{rep.GoldGained}G · 목재+{rep.WoodGained} · 석재+{rep.StoneGained}");
        }

        private void OnKindleBonfire()
        {
            if (_econ == null) return;
            if (_econ.TryStokeBonfireCanonical(out string msg))
            {
                _mutatedKey = "bonfire";
                Refresh();
            }
            _onChanged?.Invoke(msg);
        }

        private static void Wire(Button? btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(action);
        }
    }
}
