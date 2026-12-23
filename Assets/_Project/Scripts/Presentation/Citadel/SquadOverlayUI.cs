#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Equipment;
using LimboTales.Core.Localization;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using LimboTales.Data;
using TMPro;
using UnityEngine;

namespace LimboTales.Presentation.Citadel
{
    public sealed class SquadOverlayUI : MonoBehaviour
    {
        [Header("Top Dual Visual Showcase")]
        [SerializeField] private UnityEngine.UI.Image? headerBannerImage;
        [SerializeField] private UnityEngine.UI.Image? pixelPreviewImage;
        [SerializeField] private UnityEngine.UI.Image? portraitPreviewImage;
        [SerializeField] private TextMeshProUGUI? heroHeaderLabel;
        [SerializeField] private TextMeshProUGUI? heroStatsLabel;
        [SerializeField] private TextMeshProUGUI? synergySummaryLabel;

        [Header("Roster 6-Slot Selector")]
        [SerializeField] private UnityEngine.UI.Button[] rosterButtons = new UnityEngine.UI.Button[6];
        [SerializeField] private UnityEngine.UI.Image[] rosterBorders = new UnityEngine.UI.Image[6];
        [SerializeField] private TextMeshProUGUI[] rosterLabels = new TextMeshProUGUI[6];

        [Header("Sub-Tab Controls & Close")]
        [SerializeField] private UnityEngine.UI.Button[] subTabButtons = new UnityEngine.UI.Button[4];
        [SerializeField] private UnityEngine.UI.Image[] subTabBorders = new UnityEngine.UI.Image[4];
        [SerializeField] private UnityEngine.UI.Button? closeButton;

        [Header("Tab 0: Formation")]
        [SerializeField] private GameObject? formationPanel;
        [SerializeField] private TextMeshProUGUI? activeLineupLabel;
        [SerializeField] private UnityEngine.UI.Button[] assignSlotButtons = new UnityEngine.UI.Button[3];

        [Header("Tab 1: Equipment")]
        [SerializeField] private GameObject? equipmentPanel;
        [SerializeField] private TextMeshProUGUI? equippedGearLabel;
        [SerializeField] private UnityEngine.UI.Button? autoEquipButton;
        [SerializeField] private TextMeshProUGUI? autoEquipButtonLabel;
        [SerializeField] private UnityEngine.UI.Button? salvageButton;
        [SerializeField] private TextMeshProUGUI? salvageButtonLabel;
        [SerializeField] private UnityEngine.UI.Button[] inventoryButtons = new UnityEngine.UI.Button[4];
        [SerializeField] private TextMeshProUGUI[] inventoryLabels = new TextMeshProUGUI[4];
        [SerializeField] private UnityEngine.UI.Image[] equippedSlotCards = new UnityEngine.UI.Image[3];
        [SerializeField] private TextMeshProUGUI[] equippedSlotLabels = new TextMeshProUGUI[3];
        [SerializeField] private UnityEngine.UI.Button? enhanceWeaponButton;
        [SerializeField] private TextMeshProUGUI? enhanceWeaponLabel;

        [Header("Sprint 2-3 Localization Labels")]
        [SerializeField] private TextMeshProUGUI[] subTabLabels = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI? closeButtonLabel;

        [Header("Tab 2: Promotion")]
        [SerializeField] private GameObject? promotionPanel;
        [SerializeField] private TextMeshProUGUI? promotionTreeLabel;
        [SerializeField] private UnityEngine.UI.Button[] promoteButtons = new UnityEngine.UI.Button[2];
        [SerializeField] private TextMeshProUGUI[] promoteLabels = new TextMeshProUGUI[2];

        [Header("Tab 3: Skill Books & Soul Graveyard")]
        [SerializeField] private GameObject? grimoirePanel;
        [SerializeField] private TextMeshProUGUI? learnedBooksLabel;
        [SerializeField] private UnityEngine.UI.Button[] skillBookButtons = new UnityEngine.UI.Button[3];
        [SerializeField] private TextMeshProUGUI[] skillBookLabels = new TextMeshProUGUI[3];
        [SerializeField] private GameObject? swapModalPanel;
        [SerializeField] private TextMeshProUGUI? swapPromptLabel;
        [SerializeField] private UnityEngine.UI.Button? swapSlot0Button;
        [SerializeField] private TextMeshProUGUI? swapSlot0Label;
        [SerializeField] private UnityEngine.UI.Button? swapSlot1Button;
        [SerializeField] private TextMeshProUGUI? swapSlot1Label;
        [SerializeField] private UnityEngine.UI.Button? cancelSwapButton;
        [SerializeField] private TextMeshProUGUI? graveyardSummaryLabel;
        [SerializeField] private UnityEngine.UI.Button[] memorialButtons = new UnityEngine.UI.Button[3];
        [SerializeField] private TextMeshProUGUI[] memorialLabels = new TextMeshProUGUI[3];
        [SerializeField] private UnityEngine.UI.Button[] memorialLockButtons = new UnityEngine.UI.Button[3];
        [SerializeField] private TextMeshProUGUI[] memorialLockLabels = new TextMeshProUGUI[3];

        private readonly string[] _rosterHeroIds = new string[6];
        private readonly string[] _inventoryItemIds = new string[4];
        private readonly string[] _promotionClassIds = new string[2];
        private readonly string[] _bookIds = new string[3];
        private readonly bool[] _bookNeedsPurchase = new bool[3];
        private readonly string[] _memorialIds = new string[3];

        private PrototypeDataAsset? _data;
        private PrototypeDataBundle? _bundle;
        private SquadManager? _squad;
        private EconomySimulator? _econ;
        private GraveyardManager? _graveyard;
        private CitadelArtCatalog? _artCatalog;
        private Action<string>? _onChanged;
        private Action? _onClosed;
        private string? _bannerOverrideKey;

        private string _selectedHeroId = "hero_paladin";
        private string _pendingSwapBookId = string.Empty;
        private int _activeSubTab;
        private Sprite[] _previewFrames = Array.Empty<Sprite>();
        private float _animTimer;
        private int _animIndex;

        public bool IsOpen => gameObject.activeSelf;
        public string SelectedHeroId => _selectedHeroId;
        public bool IsSwapModalOpen => swapModalPanel != null && swapModalPanel.activeSelf;

        public void Initialize(
            PrototypeDataAsset data,
            PrototypeDataBundle bundle,
            SquadManager squad,
            EconomySimulator econ,
            Action<string> onChanged,
            GraveyardManager? graveyard = null,
            CitadelArtCatalog? artCatalog = null,
            Action? onClosed = null)
        {
            _data = data;
            _bundle = bundle;
            _squad = squad;
            _econ = econ;
            _graveyard = graveyard;
            _artCatalog = artCatalog;
            _onChanged = onChanged;
            _onClosed = onClosed;

            if (_squad.Roster.Count > 0 && _squad.FindHero(_selectedHeroId) == null)
            {
                _selectedHeroId = _squad.Roster[0].HeroId;
            }

            if (swapModalPanel != null) swapModalPanel.SetActive(false);
            WireButtons();
            gameObject.SetActive(false);
        }

        public void AssignHeaderBanner(UnityEngine.UI.Image? bannerImg)
        {
            headerBannerImage = bannerImg;
        }

        public void Open(int subTabIndex, string? customBannerKey = null)
        {
            _activeSubTab = Mathf.Clamp(subTabIndex, 0, 3);
            _bannerOverrideKey = customBannerKey;
            if (swapModalPanel != null) swapModalPanel.SetActive(false);
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            if (swapModalPanel != null) swapModalPanel.SetActive(false);
            bool wasOpen = gameObject.activeSelf;
            gameObject.SetActive(false);
            _bannerOverrideKey = null;
            if (wasOpen) _onClosed?.Invoke();
        }

        public void SelectHero(string heroId)
        {
            _selectedHeroId = heroId;
            if (swapModalPanel != null) swapModalPanel.SetActive(false);
            Refresh();
        }

        public void SelectSubTab(int tabIndex)
        {
            _activeSubTab = Mathf.Clamp(tabIndex, 0, 3);
            if (swapModalPanel != null) swapModalPanel.SetActive(false);
            Refresh();
        }

        public void Refresh()
        {
            if (_squad == null || _data == null || _bundle == null) return;

            var selectedHero = _squad.FindHero(_selectedHeroId) ?? (_squad.Roster.Count > 0 ? _squad.Roster[0] : null);
            if (selectedHero == null) return;
            _selectedHeroId = selectedHero.HeroId;

            _bundle.Classes.TryGetValue(selectedHero.ClassId, out var cls);
            var visual = _data.FindUnitVisual(selectedHero.ClassId);

            if (headerBannerImage != null && _artCatalog != null)
            {
                string bKey = !string.IsNullOrEmpty(_bannerOverrideKey)
                    ? _bannerOverrideKey!
                    : (_activeSubTab == 2 ? "menu_sanctuary" : (_activeSubTab == 3 ? "menu_cemetery" : "menu_barracks"));
                var bannerSp = _artCatalog.GetInterior(bKey) ?? _artCatalog.GetInterior("menu_barracks");
                if (bannerSp != null)
                {
                    headerBannerImage.sprite = bannerSp;
                    headerBannerImage.color = Color.white;
                }
            }

            // Top Showcase: Pixel sprite & Portrait
            _previewFrames = (visual != null && visual.idleFrames.Length > 0) ? visual.idleFrames : Array.Empty<Sprite>();
            if (pixelPreviewImage != null)
            {
                pixelPreviewImage.sprite = _previewFrames.Length > 0 ? _previewFrames[0] : null;
                pixelPreviewImage.enabled = pixelPreviewImage.sprite != null;
            }
            if (portraitPreviewImage != null)
            {
                portraitPreviewImage.sprite = visual != null ? visual.portrait : null;
                portraitPreviewImage.enabled = portraitPreviewImage.sprite != null;
                if (_data.livePortraitMaterial != null)
                {
                    portraitPreviewImage.material = _data.livePortraitMaterial;
                }
            }

            if (heroHeaderLabel != null)
            {
                string tierStr = cls != null ? $"T{cls.Tier}" : "T0";
                string posStr = selectedHero.PartySlotIndex switch
                {
                    0 => "[전열]",
                    1 => "[중열]",
                    2 => "[후열]",
                    _ => "[대기]"
                };
                heroHeaderLabel.text = $"{posStr} {selectedHero.Name} ({tierStr} · Lv.{selectedHero.Level})";
            }

            if (heroStatsLabel != null)
            {
                var st = _squad.GetComputedStats(selectedHero.HeroId);
                string eqAtk = st.EquipBonusAtk > 0 ? $"(+{st.EquipBonusAtk})" : "";
                string eqHp = st.EquipBonusHp > 0 ? $"(+{st.EquipBonusHp})" : "";
                heroStatsLabel.text =
                    $"HP {st.Hp}{eqHp}   MP {st.Mp}\n" +
                    $"공격 {st.Atk}{eqAtk}   방어 {st.Def}   속도 {st.Spd}   행운 {st.Luck:0}";
            }

            if (synergySummaryLabel != null)
            {
                var syns = _squad.EvaluateActiveSynergies();
                if (syns.Count > 0)
                {
                    var names = new List<string>(syns.Count);
                    for (int i = 0; i < syns.Count; i++) names.Add(syns[i].Name);
                    synergySummaryLabel.text = "시너지: " + string.Join(" · ", names);
                    synergySummaryLabel.color = new Color(1f, 0.86f, 0.34f, 1f);
                }
                else
                {
                    synergySummaryLabel.text = "시너지: 전열/중열/후열 편성 시 발동";
                    synergySummaryLabel.color = new Color(0.75f, 0.78f, 0.88f, 1f);
                }
            }

            // Roster 6-slot buttons
            for (int i = 0; i < rosterButtons.Length; i++)
            {
                var btn = rosterButtons[i];
                if (btn == null) continue;
                bool has = i < _squad.Roster.Count;
                btn.gameObject.SetActive(has);
                if (!has)
                {
                    _rosterHeroIds[i] = string.Empty;
                    continue;
                }

                var h = _squad.Roster[i];
                _rosterHeroIds[i] = h.HeroId;
                bool isSel = string.Equals(h.HeroId, selectedHero.HeroId, StringComparison.OrdinalIgnoreCase);

                if (i < rosterBorders.Length && rosterBorders[i] != null)
                {
                    rosterBorders[i].color = isSel
                        ? new Color(1f, 0.92f, 0.56f, 1f)
                        : (h.PartySlotIndex >= 0 ? new Color(0.84f, 1f, 0.90f, 1f) : new Color(0.72f, 0.72f, 0.82f, 0.96f));
                }
                if (i < rosterLabels.Length && rosterLabels[i] != null)
                {
                    string slotTag = h.PartySlotIndex >= 0 ? "[출전]" : "[대기]";
                    rosterLabels[i].text = $"{h.Name}\n{slotTag}";
                }
            }

            // Sub-Tabs + localized action buttons
            var lang = BattleSessionBridge.CurrentLanguage;
            string[] tabKeys = { "tab_form", "tab_equip", "tab_promo", "tab_grimoire" };
            for (int i = 0; i < subTabLabels.Length && i < tabKeys.Length; i++)
            {
                if (subTabLabels[i] != null) subTabLabels[i].text = LocalizationTable.Get(tabKeys[i], lang);
            }
            if (closeButtonLabel != null) closeButtonLabel.text = LocalizationTable.Get("btn_close", lang);
            if (autoEquipButtonLabel != null) autoEquipButtonLabel.text = LocalizationTable.Get("btn_auto_equip", lang);
            if (salvageButtonLabel != null) salvageButtonLabel.text = LocalizationTable.Get("btn_salvage", lang);

            for (int i = 0; i < subTabBorders.Length; i++)
            {
                if (subTabBorders[i] != null)
                {
                    subTabBorders[i].color = i == _activeSubTab
                        ? new Color(1f, 0.88f, 0.48f, 1f)
                        : new Color(0.74f, 0.74f, 0.84f, 0.96f);
                }
            }

            if (formationPanel != null) formationPanel.SetActive(_activeSubTab == 0);
            if (equipmentPanel != null) equipmentPanel.SetActive(_activeSubTab == 1);
            if (promotionPanel != null) promotionPanel.SetActive(_activeSubTab == 2);
            if (grimoirePanel != null) grimoirePanel.SetActive(_activeSubTab == 3);

            if (_activeSubTab == 0) RefreshFormationTab();
            else if (_activeSubTab == 1) RefreshEquipmentTab(selectedHero);
            else if (_activeSubTab == 2) RefreshPromotionTab(selectedHero, cls);
            else RefreshGrimoireAndGraveyardTab(selectedHero);
        }

        private void RefreshFormationTab()
        {
            if (_squad == null || activeLineupLabel == null) return;
            var active = _squad.GetActiveParty();
            string f = active.Count > 0 ? active[0].Name : "-";
            string m = active.Count > 1 ? active[1].Name : "-";
            string b = active.Count > 2 ? active[2].Name : "-";
            activeLineupLabel.text = $"현재 편대: [전열] {f}  |  [중열] {m}  |  [후열] {b}";
        }

        private void RefreshEquipmentTab(RosterHeroState hero)
        {
            if (_squad == null) return;
            if (equippedGearLabel != null)
            {
                string w = FormatGearName(_squad.FindItem(hero.EquippedWeaponId));
                string a = FormatGearName(_squad.FindItem(hero.EquippedArmorId));
                string acc = FormatGearName(_squad.FindItem(hero.EquippedAccessoryId));
                equippedGearLabel.text = $"무기: {w}  ·  방어구: {a}  ·  장신구: {acc}";
            }

            EquipmentItemDef?[] eqItems =
            {
                _squad.FindItem(hero.EquippedWeaponId),
                _squad.FindItem(hero.EquippedArmorId),
                _squad.FindItem(hero.EquippedAccessoryId)
            };
            string[] slotPrefix = { "무기", "방어구", "장신구" };
            for (int i = 0; i < 3; i++)
            {
                var eq = eqItems[i];
                if (i < equippedSlotCards.Length && equippedSlotCards[i] != null)
                {
                    equippedSlotCards[i].color = eq == null
                        ? new Color(0.55f, 0.55f, 0.65f, 0.85f)
                        : GetRarityCardTint(eq.Rarity);
                }
                if (i < equippedSlotLabels.Length && equippedSlotLabels[i] != null)
                {
                    equippedSlotLabels[i].text = eq != null
                        ? $"[{slotPrefix[i]}]\n{FormatGearName(eq)}"
                        : $"[{slotPrefix[i]}]\n비어있음";
                }
            }

            if (enhanceWeaponButton != null)
            {
                var wpn = eqItems[0];
                int gold = _econ != null ? _econ.Resources.Gold : 0;
                int enhCost = wpn != null ? EquipmentEngine.GetEnhanceGoldCost(wpn) : 9999;
                enhanceWeaponButton.interactable = wpn != null && wpn.EnhanceLevel < EquipmentEngine.MaxEnhanceLevel && gold >= enhCost;
                if (enhanceWeaponLabel != null)
                {
                    enhanceWeaponLabel.text = wpn != null
                        ? $"무기 강화 +1 ({enhCost}G)"
                        : "무기 없음";
                }
            }

            var avail = _squad.GetAvailableItemsForHero(hero.HeroId);
            for (int i = 0; i < inventoryButtons.Length; i++)
            {
                var btn = inventoryButtons[i];
                if (btn == null) continue;
                bool has = i < avail.Count;
                btn.gameObject.SetActive(has);
                if (!has)
                {
                    _inventoryItemIds[i] = string.Empty;
                    continue;
                }
                _inventoryItemIds[i] = avail[i].Id;
                if (i < inventoryLabels.Length && inventoryLabels[i] != null)
                {
                    var it = avail[i];
                    string slotKr = it.Slot == EquipmentSlotType.Weapon ? "무기" : (it.Slot == EquipmentSlotType.Armor ? "방어구" : "장신구");
                    inventoryLabels[i].text = $"[{slotKr}] {it.Name}";
                }
            }
        }

        private void RefreshPromotionTab(RosterHeroState hero, ClassDef? cls)
        {
            if (_squad == null || _bundle == null) return;
            var promos = _squad.GetAvailablePromotions(hero.HeroId);
            if (promotionTreeLabel != null)
            {
                string parentName = !string.IsNullOrEmpty(cls?.ParentClassId) && _bundle.Classes.TryGetValue(cls!.ParentClassId, out var p)
                    ? p.Name + " -> "
                    : string.Empty;
                var nextNames = new List<string>(promos.Count);
                for (int i = 0; i < promos.Count; i++) nextNames.Add(promos[i].Name);
                string nextStr = nextNames.Count > 0 ? string.Join(" / ", nextNames) : "최종 초월 완료";
                promotionTreeLabel.text = $"전직 경로: {parentName}[{hero.Name}] -> {nextStr}";
            }

            int gold = _econ != null ? _econ.Resources.Gold : 999;
            int promoCost = _squad.GetPromotionGoldCost(hero.HeroId);
            for (int i = 0; i < promoteButtons.Length; i++)
            {
                var btn = promoteButtons[i];
                if (btn == null) continue;
                bool has = i < promos.Count;
                btn.gameObject.SetActive(has);
                if (!has)
                {
                    _promotionClassIds[i] = string.Empty;
                    continue;
                }
                var targetCls = promos[i];
                _promotionClassIds[i] = targetCls.Id;
                btn.interactable = gold >= promoCost;
                if (i < promoteLabels.Length && promoteLabels[i] != null)
                {
                    promoteLabels[i].text = $"{targetCls.Name} 전직 ({promoCost}G)";
                }
            }
        }

        private void RefreshGrimoireAndGraveyardTab(RosterHeroState hero)
        {
            if (_squad == null || _bundle == null) return;

            if (learnedBooksLabel != null)
            {
                var names = new List<string>(hero.LearnedSkillBookIds.Count);
                for (int i = 0; i < hero.LearnedSkillBookIds.Count; i++)
                {
                    string bid = hero.LearnedSkillBookIds[i];
                    if (_bundle.SkillBooks.TryGetValue(bid, out var b))
                        names.Add(b.Skill != null ? b.Skill.Name : b.Name);
                }
                string listStr = names.Count > 0 ? string.Join(" · ", names) : "미장착";
                learnedBooksLabel.text = $"비전서 ({hero.LearnedSkillBookIds.Count}/{SquadManager.MaxSkillBookSlots}): {listStr}";
            }

            // Show up to 3 books (owned first, then unlearned catalog books for gold purchase)
            var candidates = new List<(string Id, bool NeedsBuy)>(3);
            for (int i = 0; i < _squad.OwnedSkillBookIds.Count && candidates.Count < 3; i++)
            {
                string bid = _squad.OwnedSkillBookIds[i];
                if (!hero.LearnedSkillBookIds.Contains(bid))
                {
                    bool dup = false;
                    for (int c = 0; c < candidates.Count; c++) if (candidates[c].Id == bid) dup = true;
                    if (!dup) candidates.Add((bid, false));
                }
            }
            if (candidates.Count < 3)
            {
                foreach (var kv in _bundle.SkillBooks)
                {
                    if (candidates.Count >= 3) break;
                    if (hero.LearnedSkillBookIds.Contains(kv.Key)) continue;
                    bool dup = false;
                    for (int c = 0; c < candidates.Count; c++) if (candidates[c].Id == kv.Key) dup = true;
                    if (!dup) candidates.Add((kv.Key, true));
                }
            }

            int gold = _econ != null ? _econ.Resources.Gold : 999;
            for (int i = 0; i < skillBookButtons.Length; i++)
            {
                var btn = skillBookButtons[i];
                if (btn == null) continue;
                bool has = i < candidates.Count && _bundle.SkillBooks.ContainsKey(candidates[i].Id);
                btn.gameObject.SetActive(has);
                if (!has)
                {
                    _bookIds[i] = string.Empty;
                    continue;
                }
                var (bid, needsBuy) = candidates[i];
                var book = _bundle.SkillBooks[bid];
                _bookIds[i] = bid;
                _bookNeedsPurchase[i] = needsBuy;
                bool affinityOk = _squad.CheckSkillBookAffinity(hero.HeroId, book);
                string affTag = affinityOk ? "" : "[50%] ";
                string actionTag = needsBuy ? $"{book.CostGold}G" : "전수";
                btn.interactable = !needsBuy || gold >= book.CostGold;
                if (i < skillBookLabels.Length && skillBookLabels[i] != null)
                {
                    string shortTitle = (book.Skill != null ? book.Skill.Name : book.Name);
                    skillBookLabels[i].text = $"{affTag}{shortTitle} ({actionTag})";
                }
            }

            if (_graveyard != null)
            {
                if (graveyardSummaryLabel != null)
                {
                    var sum = _graveyard.GetActiveBlessingSummary();
                    graveyardSummaryLabel.text = sum.ActiveCount > 0
                        ? $"가호 ({sum.ActiveCount}/{GraveyardManager.MaxActiveBlessings}): {string.Join(" · ", sum.ActiveNames)}"
                        : $"영혼 묘지 (0/{GraveyardManager.MaxActiveBlessings}): 에테르 봉헌 시 파티 영구 가호";
                }

                int ether = _econ != null ? _econ.Resources.Ether : 0;
                for (int i = 0; i < memorialButtons.Length; i++)
                {
                    var btn = memorialButtons[i];
                    if (btn == null) continue;
                    bool has = i < _graveyard.Memorials.Count;
                    btn.gameObject.SetActive(has);
                    if (!has)
                    {
                        _memorialIds[i] = string.Empty;
                        continue;
                    }
                    var mem = _graveyard.Memorials[i];
                    _memorialIds[i] = mem.MemorialId;
                    var b = _graveyard.FindBlessingForMemorial(mem);
                    string bName = b != null ? b.Name : mem.HeroName;
                    btn.interactable = !mem.IsBlessed && ether >= mem.OfferingEtherCost;
                    if (i < memorialLabels.Length && memorialLabels[i] != null)
                    {
                        memorialLabels[i].text = mem.IsBlessed
                            ? $"{bName} [활성]"
                            : $"{bName} ({mem.OfferingEtherCost}E)";
                    }
                    if (i < memorialLockButtons.Length && memorialLockButtons[i] != null)
                    {
                        memorialLockButtons[i].gameObject.SetActive(true);
                    }
                    if (i < memorialLockLabels.Length && memorialLockLabels[i] != null)
                    {
                        memorialLockLabels[i].text = mem.IsLocked ? "[고정됨]" : "[잠금]";
                        memorialLockLabels[i].color = mem.IsLocked ? new Color(1f, 0.86f, 0.34f, 1f) : new Color(0.82f, 0.86f, 0.94f, 1f);
                    }
                }
            }
        }

        public void TriggerLearnSkillBook(string bookId, bool buyIfNeeded = false)
        {
            if (_squad == null || _bundle == null || string.IsNullOrEmpty(bookId)) return;
            if (buyIfNeeded && _econ != null && !_squad.OwnedSkillBookIds.Contains(bookId))
            {
                if (!_squad.TryBuySkillBook(bookId, _econ))
                {
                    _onChanged?.Invoke("골드가 부족합니다.");
                    return;
                }
            }

            var status = _squad.TryLearnSkillBook(_selectedHeroId, bookId, -1);
            if (status == SkillBookLearnStatus.NeedsSlotReplacement)
            {
                OpenSwapModal(bookId);
                return;
            }
            if (status == SkillBookLearnStatus.Success)
            {
                string title = _bundle.SkillBooks.TryGetValue(bookId, out var bk) ? bk.Name : bookId;
                Refresh();
                _onChanged?.Invoke($"{title} 전수 완료!");
            }
        }

        public void ConfirmSwapSlot(int slotIndex)
        {
            if (_squad == null || _bundle == null || string.IsNullOrEmpty(_pendingSwapBookId)) return;
            var status = _squad.TryLearnSkillBook(_selectedHeroId, _pendingSwapBookId, slotIndex);
            string title = _bundle.SkillBooks.TryGetValue(_pendingSwapBookId, out var bk) ? bk.Name : _pendingSwapBookId;
            _pendingSwapBookId = string.Empty;
            if (swapModalPanel != null) swapModalPanel.SetActive(false);
            if (status == SkillBookLearnStatus.Success)
            {
                Refresh();
                _onChanged?.Invoke($"슬롯 {slotIndex + 1} 교체: {title} 전수!");
            }
        }

        private void OpenSwapModal(string bookId)
        {
            if (_squad == null || _bundle == null || swapModalPanel == null) return;
            var hero = _squad.FindHero(_selectedHeroId);
            if (hero == null) return;
            _pendingSwapBookId = bookId;
            string newTitle = _bundle.SkillBooks.TryGetValue(bookId, out var nb) ? (nb.Skill != null ? nb.Skill.Name : nb.Name) : bookId;
            if (swapPromptLabel != null)
            {
                swapPromptLabel.text = $"슬롯 가득 참! [{newTitle}]와 교체할 비전서 선택";
            }
            if (swapSlot0Label != null && hero.LearnedSkillBookIds.Count > 0)
            {
                string b0 = _bundle.SkillBooks.TryGetValue(hero.LearnedSkillBookIds[0], out var s0) ? (s0.Skill != null ? s0.Skill.Name : s0.Name) : hero.LearnedSkillBookIds[0];
                swapSlot0Label.text = $"1번 교체: {b0}";
            }
            if (swapSlot1Label != null && hero.LearnedSkillBookIds.Count > 1)
            {
                string b1 = _bundle.SkillBooks.TryGetValue(hero.LearnedSkillBookIds[1], out var s1) ? (s1.Skill != null ? s1.Skill.Name : s1.Name) : hero.LearnedSkillBookIds[1];
                swapSlot1Label.text = $"2번 교체: {b1}";
            }
            swapModalPanel.SetActive(true);
        }

        private void WireButtons()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }

            for (int i = 0; i < rosterButtons.Length; i++)
            {
                int idx = i;
                if (rosterButtons[idx] == null) continue;
                rosterButtons[idx].onClick.RemoveAllListeners();
                rosterButtons[idx].onClick.AddListener(() =>
                {
                    if (!string.IsNullOrEmpty(_rosterHeroIds[idx]))
                    {
                        SelectHero(_rosterHeroIds[idx]);
                    }
                });
            }

            for (int i = 0; i < subTabButtons.Length; i++)
            {
                int tab = i;
                if (subTabButtons[tab] == null) continue;
                subTabButtons[tab].onClick.RemoveAllListeners();
                subTabButtons[tab].onClick.AddListener(() => SelectSubTab(tab));
            }

            for (int i = 0; i < assignSlotButtons.Length; i++)
            {
                int slot = i;
                if (assignSlotButtons[slot] == null) continue;
                assignSlotButtons[slot].onClick.RemoveAllListeners();
                assignSlotButtons[slot].onClick.AddListener(() =>
                {
                    if (_squad != null && _squad.AssignToPartySlot(_selectedHeroId, slot))
                    {
                        Refresh();
                        _onChanged?.Invoke($"파티 {(slot == 0 ? "전열" : (slot == 1 ? "중열" : "후열"))} 배치 변경 완료!");
                    }
                });
            }

            if (autoEquipButton != null)
            {
                autoEquipButton.onClick.RemoveAllListeners();
                autoEquipButton.onClick.AddListener(() =>
                {
                    if (_squad != null)
                    {
                        int count = _squad.AutoEquipHero(_selectedHeroId);
                        Refresh();
                        _onChanged?.Invoke($"최적 장비 {count}부위 자동 장착 완료!");
                    }
                });
            }

            if (salvageButton != null)
            {
                salvageButton.onClick.RemoveAllListeners();
                salvageButton.onClick.AddListener(() => TriggerAutoSalvage());
            }

            if (enhanceWeaponButton != null)
            {
                enhanceWeaponButton.onClick.RemoveAllListeners();
                enhanceWeaponButton.onClick.AddListener(() => TriggerEnhanceEquippedWeapon());
            }

            for (int i = 0; i < inventoryButtons.Length; i++)
            {
                int idx = i;
                if (inventoryButtons[idx] == null) continue;
                inventoryButtons[idx].onClick.RemoveAllListeners();
                inventoryButtons[idx].onClick.AddListener(() =>
                {
                    string itemId = _inventoryItemIds[idx];
                    if (_squad != null && !string.IsNullOrEmpty(itemId) && _squad.EquipItem(_selectedHeroId, itemId))
                    {
                        Refresh();
                        _onChanged?.Invoke("장비 장착 완료!");
                    }
                });
            }

            for (int i = 0; i < promoteButtons.Length; i++)
            {
                int idx = i;
                if (promoteButtons[idx] == null) continue;
                promoteButtons[idx].onClick.RemoveAllListeners();
                promoteButtons[idx].onClick.AddListener(() =>
                {
                    string targetClassId = _promotionClassIds[idx];
                    int promoCost = _squad != null ? _squad.GetPromotionGoldCost(_selectedHeroId) : 200;
                    if (_squad != null && !string.IsNullOrEmpty(targetClassId) && _squad.TryPromoteHero(_selectedHeroId, targetClassId, _econ, promoCost))
                    {
                        var h = _squad.FindHero(_selectedHeroId);
                        Refresh();
                        _onChanged?.Invoke($"{h?.Name ?? targetClassId} 전직 완료!");
                    }
                    else
                    {
                        _onChanged?.Invoke($"골드가 부족합니다 ({promoCost}G 필요).");
                    }
                });
            }

            for (int i = 0; i < skillBookButtons.Length; i++)
            {
                int idx = i;
                if (skillBookButtons[idx] == null) continue;
                skillBookButtons[idx].onClick.RemoveAllListeners();
                skillBookButtons[idx].onClick.AddListener(() =>
                {
                    if (!string.IsNullOrEmpty(_bookIds[idx]))
                    {
                        TriggerLearnSkillBook(_bookIds[idx], _bookNeedsPurchase[idx]);
                    }
                });
            }

            if (swapSlot0Button != null)
            {
                swapSlot0Button.onClick.RemoveAllListeners();
                swapSlot0Button.onClick.AddListener(() => ConfirmSwapSlot(0));
            }
            if (swapSlot1Button != null)
            {
                swapSlot1Button.onClick.RemoveAllListeners();
                swapSlot1Button.onClick.AddListener(() => ConfirmSwapSlot(1));
            }
            if (cancelSwapButton != null)
            {
                cancelSwapButton.onClick.RemoveAllListeners();
                cancelSwapButton.onClick.AddListener(() =>
                {
                    _pendingSwapBookId = string.Empty;
                    if (swapModalPanel != null) swapModalPanel.SetActive(false);
                });
            }

            for (int i = 0; i < memorialButtons.Length; i++)
            {
                int idx = i;
                if (memorialButtons[idx] == null) continue;
                memorialButtons[idx].onClick.RemoveAllListeners();
                memorialButtons[idx].onClick.AddListener(() =>
                {
                    string mid = _memorialIds[idx];
                    if (_graveyard != null && !string.IsNullOrEmpty(mid) && _graveyard.TryOfferEtherForBlessing(mid, _econ))
                    {
                        Refresh();
                        _onChanged?.Invoke("선조의 영령 가호가 활성화되었습니다!");
                    }
                    else
                    {
                        _onChanged?.Invoke("에테르가 부족합니다.");
                    }
                });
            }

            for (int i = 0; i < memorialLockButtons.Length; i++)
            {
                int idx = i;
                if (memorialLockButtons[idx] == null) continue;
                memorialLockButtons[idx].onClick.RemoveAllListeners();
                memorialLockButtons[idx].onClick.AddListener(() =>
                {
                    string memId = _memorialIds[idx];
                    if (!string.IsNullOrEmpty(memId) && _graveyard != null)
                    {
                        bool toggled = _graveyard.ToggleMemorialLock(memId);
                        Refresh();
                        _onChanged?.Invoke(toggled ? "영령 안치 잠금 변경!" : $"최대 {GraveyardManager.MaxLockedMemorials}명까지만 잠글 수 있습니다.");
                    }
                });
            }
        }

        private void Update()
        {
            if (_previewFrames.Length <= 1 || pixelPreviewImage == null) return;
            _animTimer += Time.unscaledDeltaTime;
            if (_animTimer >= 0.36f)
            {
                _animTimer = 0f;
                _animIndex = (_animIndex + 1) % _previewFrames.Length;
                pixelPreviewImage.sprite = _previewFrames[_animIndex];
            }
        }

        public void AssignUiReferences(
            UnityEngine.UI.Image pixPrev, UnityEngine.UI.Image portPrev,
            TextMeshProUGUI heroHdr, TextMeshProUGUI heroSt, TextMeshProUGUI synLbl,
            UnityEngine.UI.Button[] rBtns, UnityEngine.UI.Image[] rBorders, TextMeshProUGUI[] rLbls,
            UnityEngine.UI.Button[] tabBtns, UnityEngine.UI.Image[] tabBorders, UnityEngine.UI.Button clsBtn,
            GameObject formPanel, TextMeshProUGUI lineupLbl, UnityEngine.UI.Button[] slotBtns,
            GameObject equipPanel, TextMeshProUGUI gearLbl, UnityEngine.UI.Button autoEqBtn,
            UnityEngine.UI.Button[] invBtns, TextMeshProUGUI[] invLbls,
            GameObject promoPanel, TextMeshProUGUI treeLbl, UnityEngine.UI.Button[] prBtns, TextMeshProUGUI[] prLbls)
        {
            pixelPreviewImage = pixPrev;
            portraitPreviewImage = portPrev;
            heroHeaderLabel = heroHdr;
            heroStatsLabel = heroSt;
            synergySummaryLabel = synLbl;
            rosterButtons = rBtns;
            rosterBorders = rBorders;
            rosterLabels = rLbls;
            subTabButtons = tabBtns;
            subTabBorders = tabBorders;
            closeButton = clsBtn;
            formationPanel = formPanel;
            activeLineupLabel = lineupLbl;
            assignSlotButtons = slotBtns;
            equipmentPanel = equipPanel;
            equippedGearLabel = gearLbl;
            autoEquipButton = autoEqBtn;
            inventoryButtons = invBtns;
            inventoryLabels = invLbls;
            promotionPanel = promoPanel;
            promotionTreeLabel = treeLbl;
            promoteButtons = prBtns;
            promoteLabels = prLbls;
        }

        public void AssignGrimoireReferences(
            GameObject grimPanel, TextMeshProUGUI learnedLbl,
            UnityEngine.UI.Button[] bookBtns, TextMeshProUGUI[] bookLbls,
            GameObject swModal, TextMeshProUGUI swPrompt,
            UnityEngine.UI.Button sw0Btn, TextMeshProUGUI sw0Lbl,
            UnityEngine.UI.Button sw1Btn, TextMeshProUGUI sw1Lbl,
            UnityEngine.UI.Button swCancelBtn,
            TextMeshProUGUI gySummaryLbl, UnityEngine.UI.Button[] memBtns, TextMeshProUGUI[] memLbls)
        {
            grimoirePanel = grimPanel;
            learnedBooksLabel = learnedLbl;
            skillBookButtons = bookBtns;
            skillBookLabels = bookLbls;
            swapModalPanel = swModal;
            swapPromptLabel = swPrompt;
            swapSlot0Button = sw0Btn;
            swapSlot0Label = sw0Lbl;
            swapSlot1Button = sw1Btn;
            swapSlot1Label = sw1Lbl;
            cancelSwapButton = swCancelBtn;
            graveyardSummaryLabel = gySummaryLbl;
            memorialButtons = memBtns;
            memorialLabels = memLbls;
        }

        public SalvageReport TriggerAutoSalvage()
        {
            if (_squad == null || _econ == null) return new SalvageReport();
            var rep = _squad.SalvageUnequippedLowTier(_econ, EquipmentRarity.Uncommon);
            Refresh();
            string msg = rep.SalvagedCount > 0
                ? $"저등급 장비 {rep.SalvagedCount}점 분해 완료 (+{rep.GoldEarned}G)!"
                : "분해할 미장착 저등급 장비가 없습니다.";
            _onChanged?.Invoke(msg);
            return rep;
        }

        public void AssignPolishReferences(
            UnityEngine.UI.Button salvBtn, TextMeshProUGUI salvLbl,
            TextMeshProUGUI[] tabLbls, TextMeshProUGUI clsLbl, TextMeshProUGUI autoEqLbl)
        {
            salvageButton = salvBtn;
            salvageButtonLabel = salvLbl;
            subTabLabels = tabLbls;
            closeButtonLabel = clsLbl;
            autoEquipButtonLabel = autoEqLbl;
        }

        public void AssignWave1GearReferences(
            UnityEngine.UI.Image[] eqCards, TextMeshProUGUI[] eqLbls,
            UnityEngine.UI.Button? enhBtn, TextMeshProUGUI? enhLbl)
        {
            equippedSlotCards = eqCards;
            equippedSlotLabels = eqLbls;
            enhanceWeaponButton = enhBtn;
            enhanceWeaponLabel = enhLbl;
        }

        public void AssignGraveyardLockReferences(UnityEngine.UI.Button[] lockBtns, TextMeshProUGUI[] lockLbls)
        {
            memorialLockButtons = lockBtns;
            memorialLockLabels = lockLbls;
        }

        public bool TriggerEnhanceEquippedWeapon()
        {
            if (_squad == null || _econ == null || _bundle == null) return false;
            var hero = _squad.FindHero(_selectedHeroId);
            if (hero == null) return false;
            var wpn = _squad.FindItem(hero.EquippedWeaponId);
            if (wpn == null) return false;

            if (EquipmentEngine.TryEnhance(wpn, _econ, _bundle.EquipmentCatalog))
            {
                Refresh();
                _onChanged?.Invoke($"{wpn.Name} +{wpn.EnhanceLevel} 강화 성공!");
                return true;
            }
            _onChanged?.Invoke("강화 골드가 부족하거나 최대 강화입니다.");
            return false;
        }

        private static string FormatGearName(EquipmentItemDef? item)
        {
            if (item == null) return "없음";
            string enh = item.EnhanceLevel > 0 ? $" +{item.EnhanceLevel}" : string.Empty;
            return $"{item.Name}{enh}";
        }

        private static Color GetRarityCardTint(EquipmentRarity rarity) => rarity switch
        {
            EquipmentRarity.Uncommon => new Color(0.76f, 1f, 0.84f, 1f),
            EquipmentRarity.Rare => new Color(0.72f, 0.88f, 1f, 1f),
            EquipmentRarity.Epic => new Color(0.94f, 0.76f, 1f, 1f),
            EquipmentRarity.Legendary => new Color(1f, 0.90f, 0.45f, 1f),
            _ => Color.white
        };
    }
}
