#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Exploration;
using LimboTales.Core.Squad;
using TMPro;
using UnityEngine;

namespace LimboTales.Presentation.Exploration
{
    /// <summary>
    /// Dark-Gothic modals inside ExplorationScene for 16-slot Bag + Emergency Transport and Camp Banter + Hero Bonds.
    /// </summary>
    public sealed class ExplorationExtraOverlaysUI : MonoBehaviour
    {
        [Header("16-Slot Bag & Emergency Transport Modal")]
        [SerializeField] private GameObject? bagModalRoot;
        [SerializeField] private TextMeshProUGUI? bagHeaderLabel;
        [SerializeField] private UnityEngine.UI.Button? bagCloseButton;
        [SerializeField] private UnityEngine.UI.Button? bagConsolidateButton;
        [SerializeField] private UnityEngine.UI.Button? bagPagePrevButton;
        [SerializeField] private UnityEngine.UI.Button? bagPageNextButton;
        [SerializeField] private TextMeshProUGUI? bagPageLabel;
        [SerializeField] private GameObject[] bagSlotRoots = new GameObject[8];
        [SerializeField] private TextMeshProUGUI[] bagSlotLabels = new TextMeshProUGUI[8];
        [SerializeField] private TextMeshProUGUI? transportStatusLabel;
        [SerializeField] private UnityEngine.UI.Button? transportLeaveCycleButton;
        [SerializeField] private TextMeshProUGUI? transportLeaveLabel;
        [SerializeField] private UnityEngine.UI.Button? transportJoinCycleButton;
        [SerializeField] private TextMeshProUGUI? transportJoinLabel;
        [SerializeField] private UnityEngine.UI.Button? transportStartButton;

        [Header("Campfire Banter & Bonds Modal")]
        [SerializeField] private GameObject? banterModalRoot;
        [SerializeField] private TextMeshProUGUI? banterHeaderLabel;
        [SerializeField] private TextMeshProUGUI[] banterLineLabels = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI? banterBondSummaryLabel;
        [SerializeField] private UnityEngine.UI.Button? banterCloseButton;

        private BagInventory? _bag;
        private SquadManager? _squad;
        private EmergencyTransportService? _transport;
        private Action? _onChanged;
        private Action<string, string>? _onStartTransport;

        private int _bagPage;
        private int _leaveIdx;
        private int _joinIdx;
        private readonly List<RosterHeroState> _activeList = new List<RosterHeroState>();
        private readonly List<RosterHeroState> _benchList = new List<RosterHeroState>();

        public bool IsBagOpen => bagModalRoot != null && bagModalRoot.activeSelf;
        public bool IsBanterOpen => banterModalRoot != null && banterModalRoot.activeSelf;

        public void AssignUiReferences(
            GameObject bagRoot, TextMeshProUGUI bagHdr, UnityEngine.UI.Button bagCls,
            UnityEngine.UI.Button consolBtn, UnityEngine.UI.Button pPrev, UnityEngine.UI.Button pNext, TextMeshProUGUI pLbl,
            GameObject[] sRoots, TextMeshProUGUI[] sLbls,
            TextMeshProUGUI trStatLbl,
            UnityEngine.UI.Button lvBtn, TextMeshProUGUI lvLbl,
            UnityEngine.UI.Button jnBtn, TextMeshProUGUI jnLbl,
            UnityEngine.UI.Button trStartBtn,
            GameObject banRoot, TextMeshProUGUI banHdr, TextMeshProUGUI[] banLines,
            TextMeshProUGUI banBondSum, UnityEngine.UI.Button banCls)
        {
            bagModalRoot = bagRoot;
            bagHeaderLabel = bagHdr;
            bagCloseButton = bagCls;
            bagConsolidateButton = consolBtn;
            bagPagePrevButton = pPrev;
            bagPageNextButton = pNext;
            bagPageLabel = pLbl;
            bagSlotRoots = sRoots;
            bagSlotLabels = sLbls;
            transportStatusLabel = trStatLbl;
            transportLeaveCycleButton = lvBtn;
            transportLeaveLabel = lvLbl;
            transportJoinCycleButton = jnBtn;
            transportJoinLabel = jnLbl;
            transportStartButton = trStartBtn;
            banterModalRoot = banRoot;
            banterHeaderLabel = banHdr;
            banterLineLabels = banLines;
            banterBondSummaryLabel = banBondSum;
            banterCloseButton = banCls;

            Wire(bagCloseButton, CloseBag);
            Wire(banterCloseButton, CloseBanter);
            Wire(bagConsolidateButton, () =>
            {
                _bag?.Consolidate();
                RefreshBag();
                _onChanged?.Invoke();
            });
            Wire(bagPagePrevButton, () =>
            {
                _bagPage = 0;
                RefreshBag();
            });
            Wire(bagPageNextButton, () =>
            {
                _bagPage = 1;
                RefreshBag();
            });
            Wire(transportLeaveCycleButton, () =>
            {
                if (_activeList.Count > 0) _leaveIdx = (_leaveIdx + 1) % _activeList.Count;
                RefreshBag();
            });
            Wire(transportJoinCycleButton, () =>
            {
                if (_benchList.Count > 0) _joinIdx = (_joinIdx + 1) % _benchList.Count;
                RefreshBag();
            });
            Wire(transportStartButton, () =>
            {
                if (_activeList.Count > 0 && _benchList.Count > 0)
                {
                    _onStartTransport?.Invoke(_activeList[_leaveIdx].HeroId, _benchList[_joinIdx].HeroId);
                    RefreshBag();
                }
            });

            if (bagModalRoot != null) bagModalRoot.SetActive(false);
            if (banterModalRoot != null) banterModalRoot.SetActive(false);
        }

        public void OpenBag(
            BagInventory bag,
            SquadManager? squad,
            EmergencyTransportService? transport,
            Action onChanged,
            Action<string, string> onStartTransport)
        {
            _bag = bag;
            _squad = squad;
            _transport = transport;
            _onChanged = onChanged;
            _onStartTransport = onStartTransport;
            _bagPage = 0;
            if (banterModalRoot != null) banterModalRoot.SetActive(false);
            if (bagModalRoot != null) bagModalRoot.SetActive(true);
            RefreshBag();
        }

        public void CloseBag()
        {
            if (bagModalRoot != null) bagModalRoot.SetActive(false);
        }

        public void RefreshBag()
        {
            if (_bag == null) return;

            if (bagHeaderLabel != null)
            {
                bagHeaderLabel.text = $"원정 배낭 ({_bag.Slots.Count}/{BagInventory.MaxSlots}) · 자동환전 +{_bag.AutoConvertedGold}G";
            }

            int start = _bagPage * 8;
            for (int i = 0; i < bagSlotRoots.Length; i++)
            {
                int idx = start + i;
                bool has = idx < _bag.Slots.Count;
                if (bagSlotRoots[i] != null) bagSlotRoots[i].SetActive(true);
                if (i < bagSlotLabels.Length && bagSlotLabels[i] != null)
                {
                    if (has)
                    {
                        var sl = _bag.Slots[idx];
                        bagSlotLabels[i].text = $"{sl.Label}\nx{sl.Quantity}";
                        bagSlotLabels[i].color = sl.Key.Contains("anchor") ? new Color(0.55f, 0.92f, 1f, 1f) : Color.white;
                    }
                    else
                    {
                        bagSlotLabels[i].text = "[빈 슬롯]";
                        bagSlotLabels[i].color = new Color(0.55f, 0.56f, 0.65f, 0.7f);
                    }
                }
            }

            if (bagPageLabel != null) bagPageLabel.text = $"{_bagPage + 1} / 2";
            if (bagPagePrevButton != null) bagPagePrevButton.interactable = _bagPage > 0;
            if (bagPageNextButton != null) bagPageNextButton.interactable = _bagPage == 0;

            _activeList.Clear();
            _benchList.Clear();
            if (_squad != null)
            {
                for (int i = 0; i < _squad.Roster.Count; i++)
                {
                    var h = _squad.Roster[i];
                    if (h.IsPermanentlyDead) continue;
                    if (h.PartySlotIndex >= 0) _activeList.Add(h);
                    else _benchList.Add(h);
                }
            }
            if (_activeList.Count > 0) _leaveIdx = Mathf.Clamp(_leaveIdx, 0, _activeList.Count - 1);
            if (_benchList.Count > 0) _joinIdx = Mathf.Clamp(_joinIdx, 0, _benchList.Count - 1);

            int anchorCount = _bag.GetCount("enhanced_rift_anchor") + _bag.GetCount("rift_anchor");
            if (transportStatusLabel != null)
            {
                if (_transport != null && _transport.Current.IsActive)
                {
                    transportStatusLabel.text = $"[긴급 이송 진행] 도착까지 {_transport.Current.TurnsRemaining}턴!";
                    transportStatusLabel.color = new Color(0.55f, 0.96f, 0.80f, 1f);
                }
                else
                {
                    transportStatusLabel.text = $"긴급 이송 · 보유 균열의 닻 {anchorCount}개";
                    transportStatusLabel.color = new Color(0.84f, 0.88f, 0.96f, 1f);
                }
            }

            if (transportLeaveLabel != null)
                transportLeaveLabel.text = _activeList.Count > 0 ? $"복귀: {_activeList[_leaveIdx].Name}" : "파티 없음";
            if (transportJoinLabel != null)
                transportJoinLabel.text = _benchList.Count > 0 ? $"합류: {_benchList[_joinIdx].Name}" : "대기 없음";
            if (transportStartButton != null)
            {
                bool activeTr = _transport != null && _transport.Current.IsActive;
                transportStartButton.interactable = !activeTr && anchorCount > 0 && _activeList.Count > 0 && _benchList.Count > 0;
            }
        }

        public void ShowCampBanter(CampBanterResult? banter, BondManager? bonds, IReadOnlyList<RosterHeroState> party)
        {
            if (banterModalRoot == null) return;
            if (bagModalRoot != null) bagModalRoot.SetActive(false);

            string catLabel = banter?.Category switch
            {
                "welcome" => "신입 환영 담소",
                "friction" => "소외 긴장",
                "trio" => "트리오 모닥불",
                _ => "야영 담소"
            };
            if (banterHeaderLabel != null)
            {
                int delta = banter?.BondDeltaApplied ?? 0;
                string sign = delta >= 0 ? "+" : "";
                banterHeaderLabel.text = $"[야영] {catLabel} (유대 {sign}{delta})";
            }

            for (int i = 0; i < banterLineLabels.Length; i++)
            {
                if (banterLineLabels[i] == null) continue;
                if (banter != null && i < banter.Lines.Count)
                {
                    var line = banter.Lines[i];
                    banterLineLabels[i].gameObject.SetActive(true);
                    banterLineLabels[i].text = $"[{line.Speaker}] {line.Text}";
                }
                else
                {
                    banterLineLabels[i].gameObject.SetActive(false);
                }
            }

            if (banterBondSummaryLabel != null && bonds != null && party != null && party.Count >= 2)
            {
                var pairs = new List<string>();
                for (int i = 0; i < party.Count; i++)
                {
                    for (int j = i + 1; j < party.Count; j++)
                    {
                        int b = bonds.GetBond(party[i].HeroId, party[j].HeroId);
                        pairs.Add($"{party[i].Name}-{party[j].Name}: {b}");
                    }
                }
                banterBondSummaryLabel.text = $"파티 유대감 · {string.Join("  |  ", pairs)}";
            }

            banterModalRoot.SetActive(true);
        }

        public void CloseBanter()
        {
            if (banterModalRoot != null) banterModalRoot.SetActive(false);
        }

        private static void Wire(UnityEngine.UI.Button? btn, Action action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => action());
        }
    }
}
