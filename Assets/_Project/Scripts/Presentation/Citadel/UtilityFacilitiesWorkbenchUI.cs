#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Module 15 Diegetic Utility Facilities Workbench (540x960 safe, opaque backgrounds):
    /// Tab 0 (주점): 4-grade aura cards (N/V/H/E, honest no Lv.10 -20% per A2), escalating refresh (100->400->1000->2000G), 7 traits, 3 wanted subquests
    /// Tab 1 (병동): 2-7 bed slots, HP +5 & Lv.4+ MP +4, Admit/Discharge bell, trauma clearance
    /// Tab 2 (암시장): 17 items across 3 shelves, Lv.8 -10%/+15% perk tag, 10m sold-out hourglass
    /// Tab 3 (묘지): 5 graves + 3 lock pins, 1h offering candle, 36 ancestral blessings, memento +10% resonance
    /// </summary>
    public sealed class UtilityFacilitiesWorkbenchUI : MonoBehaviour
    {
        private PrototypeDataBundle? _bundle;
        private EconomySimulator? _econ;
        private SquadManager? _squad;
        private TavernService? _tavern;
        private InfirmaryService? _infirmary;
        private MarketService? _market;
        private GraveyardManager? _graveyard;
        private TMP_FontAsset? _font;
        private Action<string>? _onBanner;
        private Action<string>? _onOpenUpgrade;
        private Action? _onClosed;

        private int _activeTab;
        private int _refreshCount;
        private int _marketShelf;

        private readonly Image[] _tabBgs = new Image[4];
        private readonly GameObject[] _tabPanels = new GameObject[4];
        private TextMeshProUGUI? _headerTitle;
        private TextMeshProUGUI? _headerSub;

        // Tab 0: Tavern
        private readonly TextMeshProUGUI[] _candLabels = new TextMeshProUGUI[4];
        private readonly string[] _candIds = new string[4];
        private TextMeshProUGUI? _refreshBtnLabel;

        // Tab 1: Infirmary
        private TextMeshProUGUI? _bedCapLabel;
        private readonly Image[] _bedBgs = new Image[7];
        private readonly TextMeshProUGUI[] _bedLabels = new TextMeshProUGUI[7];
        private readonly string[] _bedHeroIds = new string[7];

        // Tab 2: Market
        private TextMeshProUGUI? _marketPerkLabel;
        private readonly TextMeshProUGUI[] _marketItemLabels = new TextMeshProUGUI[6];
        private readonly string[] _marketItemKeys = new string[6];

        // Tab 3: Cemetery
        private TextMeshProUGUI? _graveSummaryLabel;
        private readonly TextMeshProUGUI[] _graveLabels = new TextMeshProUGUI[5];
        private readonly string[] _graveIds = new string[5];

        private static readonly string[][] MarketShelves =
        {
            new[] { "wood", "stone", "food", "coal", "iron" },
            new[] { "leather", "bone", "ether", "herb", "silk" },
            new[] { "crystal", "void_shard", "prefix_stone", "suffix_stone", "pure_prefix_stone", "pure_mana_stone" }
        };

        public bool IsOpen => gameObject.activeSelf;
        public int ActiveTab => _activeTab;

        public void Initialize(
            PrototypeDataBundle bundle,
            EconomySimulator econ,
            SquadManager squad,
            TavernService? tavern,
            InfirmaryService? infirmary,
            MarketService? market,
            GraveyardManager? graveyard,
            Action<string>? onBanner,
            Action<string>? onOpenUpgrade,
            Action? onClosed)
        {
            _bundle = bundle;
            _econ = econ;
            _squad = squad;
            _tavern = tavern;
            _infirmary = infirmary;
            _market = market;
            _graveyard = graveyard;
            _onBanner = onBanner;
            _onOpenUpgrade = onOpenUpgrade;
            _onClosed = onClosed;
            Refresh();
        }

        public static UtilityFacilitiesWorkbenchUI BuildRuntimeUI(Transform canvasRoot, TMP_FontAsset? font)
        {
            var go = new GameObject("UtilityFacilitiesWorkbenchUI", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasRoot, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color32(8, 10, 16, 255);
            var ui = go.AddComponent<UtilityFacilitiesWorkbenchUI>();
            ui._font = font;
            ui.BuildLayout(go.transform);
            go.SetActive(false);
            return ui;
        }

        private void BuildLayout(Transform root)
        {
            var hdr = MakeBox(root, "Header", 0.02f, 0.905f, 0.98f, 0.985f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            _headerTitle = MakeText(hdr.transform, "Title", "성채 지원 시설", 20f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left, 0.03f, 0.45f, 0.68f, 0.94f);
            _headerSub = MakeText(hdr.transform, "Sub", "", 15f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Left, 0.03f, 0.08f, 0.68f, 0.44f);
            MakeBtn(hdr.transform, "UpgBtn", "증축", 15f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AetherCyan, 0.72f, 0.16f, 0.845f, 0.84f, () => { string k = TabFacilityKey(_activeTab); Close(); _onOpenUpgrade?.Invoke(k); });
            MakeBtn(hdr.transform, "CloseBtn", "닫기", 15f, _font, new Color32(52, 18, 26, 255), DiegeticDesignTokens.CrimsonDanger, 0.86f, 0.16f, 0.97f, 0.84f, Close);

            string[] tabs = { "주점", "병동", "암시장", "묘지" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                float x0 = 0.02f + i * 0.242f;
                var b = MakeBtn(root, $"Tab_{i}", tabs[i], 15f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold, x0, 0.842f, x0 + 0.234f, 0.896f, () => { _activeTab = idx; Refresh(); });
                _tabBgs[i] = b.GetComponent<Image>();
            }

            BuildTabTavern(root);
            BuildTabInfirmary(root);
            BuildTabMarket(root);
            BuildTabCemetery(root);
        }

        private void BuildTabTavern(Transform root)
        {
            var p = MakeBox(root, "TabTavern", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            _tabPanels[0] = p;
            MakeText(p.transform, "H", "방랑자의 라운지 (N/V/H/E · 7특성 · 수배지 3)", 16f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.04f, 0.90f, 0.96f, 0.97f);

            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                float yTop = 0.87f - i * 0.18f;
                var card = MakeBox(p.transform, $"Cand_{i}", 0.04f, yTop - 0.16f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
                _candLabels[i] = MakeText(card.transform, "Lbl", "-", 15f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.10f, 0.72f, 0.90f);
                MakeBtn(card.transform, "Hire", "영입", 15f, _font, new Color32(20, 62, 46, 255), DiegeticDesignTokens.EmeraldSuccess, 0.75f, 0.22f, 0.96f, 0.78f, () => HireSlot(slot));
            }

            var rBtn = MakeBtn(p.transform, "RefBtn", "목록 갱신 (100G)", 16f, _font, new Color32(58, 42, 16, 255), DiegeticDesignTokens.BrassHighlight, 0.16f, 0.05f, 0.84f, 0.125f, RefreshTavernPool);
            _refreshBtnLabel = rBtn.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void BuildTabInfirmary(Transform root)
        {
            var p = MakeBox(root, "TabInfirmary", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.EmeraldSuccess);
            _tabPanels[1] = p;
            _bedCapLabel = MakeText(p.transform, "H", "병상 0/2 · HP +5 / Lv.4+ MP +4", 16f, _font, DiegeticDesignTokens.EmeraldSuccess, TextAlignmentOptions.Center, 0.04f, 0.90f, 0.96f, 0.97f);

            for (int i = 0; i < 7; i++)
            {
                int slot = i;
                float yTop = 0.87f - i * 0.11f;
                var bed = MakeBox(p.transform, $"Bed_{i}", 0.04f, yTop - 0.095f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.EmeraldSuccess);
                _bedBgs[i] = bed.GetComponent<Image>();
                _bedLabels[i] = MakeText(bed.transform, "Lbl", $"병상 #{i + 1} · 비어 있음", 15f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.08f, 0.70f, 0.92f);
                MakeBtn(bed.transform, "Dis", "퇴원", 14f, _font, new Color32(52, 34, 18, 255), DiegeticDesignTokens.AmberWarn, 0.74f, 0.16f, 0.96f, 0.84f, () => DischargeSlot(slot));
            }
            MakeBtn(p.transform, "AdmitBtn", "부상/트라우마 영웅 입원", 15f, _font, new Color32(20, 62, 48, 255), DiegeticDesignTokens.EmeraldSuccess, 0.18f, 0.02f, 0.82f, 0.085f, AdmitFirstInjured);
        }

        private void BuildTabMarket(Transform root)
        {
            var p = MakeBox(root, "TabMarket", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.RelicGold);
            _tabPanels[2] = p;
            _marketPerkLabel = MakeText(p.transform, "H", "암시장 17품목 · 품절 시 10분(600s) 리스탁", 15f, _font, DiegeticDesignTokens.RelicGold, TextAlignmentOptions.Center, 0.04f, 0.90f, 0.96f, 0.97f);

            string[] shelves = { "기본", "파밍", "희귀" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float x0 = 0.04f + i * 0.312f;
                MakeBtn(p.transform, $"Shelf_{i}", shelves[i], 15f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.RelicGold, x0, 0.825f, x0 + 0.296f, 0.888f, () => { _marketShelf = idx; Refresh(); });
            }

            for (int i = 0; i < 6; i++)
            {
                int slot = i;
                float yTop = 0.79f - i * 0.122f;
                var row = MakeBox(p.transform, $"Item_{i}", 0.04f, yTop - 0.105f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
                _marketItemLabels[i] = MakeText(row.transform, "Lbl", "-", 15f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.08f, 0.70f, 0.92f);
                MakeBtn(row.transform, "Buy", "구매", 14f, _font, new Color32(20, 58, 44, 255), DiegeticDesignTokens.EmeraldSuccess, 0.74f, 0.16f, 0.96f, 0.84f, () => BuyMarketSlot(slot));
            }
        }

        private void BuildTabCemetery(Transform root)
        {
            var p = MakeBox(root, "TabCemetery", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.AbyssCorrupt);
            _tabPanels[3] = p;
            _graveSummaryLabel = MakeText(p.transform, "H", "성채 묘지 0/5 · 잠금 0/3 · 36종 선조의 가호", 15f, _font, new Color(0.90f, 0.76f, 1f, 1f), TextAlignmentOptions.Center, 0.04f, 0.90f, 0.96f, 0.97f);

            for (int i = 0; i < 5; i++)
            {
                int slot = i;
                float yTop = 0.86f - i * 0.145f;
                var row = MakeBox(p.transform, $"Grave_{i}", 0.04f, yTop - 0.128f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.BrassGold);
                _graveLabels[i] = MakeText(row.transform, "Lbl", "빈 묘역", 15f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.08f, 0.62f, 0.92f);
                MakeBtn(row.transform, "Offer", "공양", 14f, _font, new Color32(48, 22, 68, 255), DiegeticDesignTokens.AbyssCorrupt, 0.64f, 0.18f, 0.79f, 0.82f, () => OfferGraveSlot(slot));
                MakeBtn(row.transform, "Lock", "잠금", 14f, _font, new Color32(36, 32, 22, 255), DiegeticDesignTokens.BrassGold, 0.81f, 0.18f, 0.96f, 0.82f, () => LockGraveSlot(slot));
            }
            MakeBtn(p.transform, "Respect", "참배 (5분 EXP +10~30% · 촉매제 슬롯)", 15f, _font, new Color32(58, 42, 16, 255), DiegeticDesignTokens.RelicGold, 0.08f, 0.04f, 0.92f, 0.115f, () => _onBanner?.Invoke("묘지 참배 활성화! 5분간 EXP 보너스"));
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

        private static string TabFacilityKey(int tab) => tab switch { 0 => "tavern", 1 => "infirmary", 2 => "market", _ => "sanctuary" };

        private void HireSlot(int slot)
        {
            if (_tavern == null || _econ == null || _squad == null || _bundle == null) return;
            string cid = _candIds[slot];
            if (string.IsNullOrEmpty(cid)) return;
            var h = _tavern.TryHireCandidate(cid, _econ, _squad, _bundle);
            _onBanner?.Invoke(h != null ? $"{h.Name} 영입 완료!" : "골드 부족 또는 영입 불가");
            Refresh();
        }

        private void RefreshTavernPool()
        {
            if (_tavern == null || _econ == null || _squad == null || _bundle == null) return;
            int cost = _refreshCount == 0 ? 100 : (_refreshCount == 1 ? 400 : 1000 + (_refreshCount - 2) * 1000);
            if (_econ.Resources.Gold < cost) { _onBanner?.Invoke($"골드 부족 ({cost:N0}G 필요)"); return; }
            _econ.Resources.Gold -= cost;
            _refreshCount++;
            _tavern.RefreshPool(_econ, _squad, _bundle, new SystemRandomProvider(), DateTimeOffset.UtcNow.ToUnixTimeSeconds(), freeRefresh: true);
            _onBanner?.Invoke("주점 용병 목록 갱신 완료");
            Refresh();
        }

        private void AdmitFirstInjured()
        {
            if (_infirmary == null || _squad == null || _econ == null) return;
            for (int i = 0; i < _squad.Roster.Count; i++)
            {
                if (_infirmary.Admit(_squad.Roster[i].HeroId, _squad, _econ))
                {
                    _onBanner?.Invoke($"{_squad.Roster[i].Name} 입원 완료");
                    Refresh();
                    return;
                }
            }
            _onBanner?.Invoke("입원이 필요한 영웅이 없거나 병상 부족");
        }

        private void DischargeSlot(int slot)
        {
            if (_infirmary == null) return;
            string hid = _bedHeroIds[slot];
            if (string.IsNullOrEmpty(hid)) return;
            _infirmary.Discharge(hid);
            _onBanner?.Invoke("수동 퇴원 완료");
            Refresh();
        }

        private void BuyMarketSlot(int slot)
        {
            if (_market == null || _econ == null) return;
            string key = _marketItemKeys[slot];
            if (string.IsNullOrEmpty(key)) return;
            bool ok = _market.TryBuyResource(_econ, key, 1, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            _onBanner?.Invoke(ok ? $"{key} 1개 구매 완료" : "골드 부족 또는 품절");
            Refresh();
        }

        private void OfferGraveSlot(int slot)
        {
            if (_graveyard == null || _econ == null) return;
            string mid = _graveIds[slot];
            if (string.IsNullOrEmpty(mid)) return;
            bool ok = _graveyard.TryOfferEtherForBlessing(mid, _econ, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            _onBanner?.Invoke(ok ? "선조의 가호 공양 완료 (유품 +10% 활성)" : "에테르 부족 또는 1시간 쿨다운 중");
            Refresh();
        }

        private void LockGraveSlot(int slot)
        {
            if (_graveyard == null) return;
            string mid = _graveIds[slot];
            if (string.IsNullOrEmpty(mid)) return;
            bool ok = _graveyard.ToggleMemorialLock(mid);
            _onBanner?.Invoke(ok ? "묘비 잠금 상태 전환" : "잠금 한도(3기) 초과");
            Refresh();
        }

        public void Refresh()
        {
            string[] names = { "방랑자의 라운지 (주점)", "생체 복원 병동", "황혼의 블랙 마켓", "성채 묘지" };
            if (_headerTitle != null) _headerTitle.text = names[_activeTab];
            int lv = Math.Max(1, _econ?.FindBuilding(TabFacilityKey(_activeTab))?.Level ?? 1);
            if (_headerSub != null) _headerSub.text = $"Lv.{lv} · 골드 {_econ?.Resources.Gold ?? 0:N0}G · 에테르 {_econ?.Resources.Ether ?? 0:N0}";

            for (int i = 0; i < 4; i++)
            {
                _tabPanels[i].SetActive(i == _activeTab);
                _tabBgs[i].color = i == _activeTab ? new Color32(58, 44, 20, 255) : DiegeticDesignTokens.SlateCard;
            }

            // Tab 0: Tavern
            if (_tavern != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (i < _tavern.Candidates.Count)
                    {
                        var c = _tavern.Candidates[i];
                        _candIds[i] = c.CandidateId;
                        _candLabels[i].text = $"{c.Name} [{c.Grade.ToUpperInvariant()}] · {c.ClassId}\n특성: {c.TraitName} · 고용 {c.HireCostGold:N0}G";
                    }
                    else { _candIds[i] = string.Empty; _candLabels[i].text = "후보 없음 (갱신 필요)"; }
                }
                int nextRef = _refreshCount == 0 ? 100 : (_refreshCount == 1 ? 400 : 1000 + (_refreshCount - 2) * 1000);
                if (_refreshBtnLabel != null) _refreshBtnLabel.text = $"목록 갱신 ({nextRef:N0}G)";
            }

            // Tab 1: Infirmary
            int infLv = Math.Max(1, _econ?.FindBuilding("infirmary")?.Level ?? 1);
            int cap = InfirmaryService.GetBedCapacity(infLv);
            int used = _infirmary?.AdmittedHeroIds.Count ?? 0;
            if (_bedCapLabel != null) _bedCapLabel.text = $"병상 {used}/{cap} · HP +5 {(infLv >= 4 ? "· MP +4 활성" : "· MP 해금 Lv.4")}";
            for (int i = 0; i < 7; i++)
            {
                bool unlocked = i < cap;
                _bedBgs[i].color = unlocked ? DiegeticDesignTokens.SlateCard : new Color32(14, 16, 22, 255);
                if (_infirmary != null && i < _infirmary.AdmittedHeroIds.Count)
                {
                    string hid = _infirmary.AdmittedHeroIds[i];
                    _bedHeroIds[i] = hid;
                    var h = _squad?.FindHero(hid);
                    _bedLabels[i].text = $"병상 #{i + 1} · {h?.Name ?? hid} 회복 중";
                }
                else
                {
                    _bedHeroIds[i] = string.Empty;
                    _bedLabels[i].text = unlocked ? $"병상 #{i + 1} · 비어 있음" : $"병상 #{i + 1} · 증축 잠금";
                }
            }

            // Tab 2: Market
            int mLv = Math.Max(1, _econ?.FindBuilding("market")?.Level ?? 1);
            var perk = MarketService.GetMarketPerks(mLv);
            if (_marketPerkLabel != null)
            {
                _marketPerkLabel.text = perk.BuyDiscountPct > 0
                    ? $"Lv.{mLv} 특전: 구매 -{perk.BuyDiscountPct}% · 판매 +{perk.SellBonusPct}% · 품절 10분 리스탁"
                    : $"Lv.{mLv} · Lv.8 달성 시 구매-10%/판매+15% 해금 · 품절 10분 리스탁";
            }
            var shelf = MarketShelves[_marketShelf];
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            for (int i = 0; i < 6; i++)
            {
                if (i < shelf.Length)
                {
                    string key = shelf[i];
                    _marketItemKeys[i] = key;
                    int price = MarketService.GetBaseUnitPrice(key);
                    int discPrice = perk.BuyDiscountPct > 0 ? Math.Max(1, price * (100 - perk.BuyDiscountPct) / 100) : price;
                    var st = _market?.GetStockInfo(key, mLv, now);
                    string stockTxt = st != null ? (st.IsSoldOut ? "품절 (10분 대기)" : $"재고 {st.Current}/{st.Max}") : "-";
                    _marketItemLabels[i].text = $"{key} · {discPrice}G · {stockTxt}";
                }
                else { _marketItemKeys[i] = string.Empty; _marketItemLabels[i].text = "-"; }
            }

            // Tab 3: Cemetery
            if (_graveyard != null)
            {
                int lockedCount = 0;
                for (int i = 0; i < _graveyard.Memorials.Count; i++) if (_graveyard.Memorials[i].IsLocked) lockedCount++;
                if (_graveSummaryLabel != null) _graveSummaryLabel.text = $"안치 {_graveyard.Memorials.Count}/5 · 잠금 {lockedCount}/3 · 1시간 공양 쿨다운";
                for (int i = 0; i < 5; i++)
                {
                    if (i < _graveyard.Memorials.Count)
                    {
                        var m = _graveyard.Memorials[i];
                        _graveIds[i] = m.MemorialId;
                        string lk = m.IsLocked ? "[잠금] " : "";
                        string bl = m.IsBlessed ? "[가호 활성]" : $"[공양 {m.OfferingEtherCost}E]";
                        _graveLabels[i].text = $"{lk}{m.HeroName} ({m.FloorFallen}F) {bl}\n유품: {(string.IsNullOrEmpty(m.MementoItemName) ? "없음" : m.MementoItemName + " (+10%)")}";
                    }
                    else { _graveIds[i] = string.Empty; _graveLabels[i].text = "빈 묘역"; }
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
            o.effectDistance = new Vector2(1.4f, -1.4f);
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
