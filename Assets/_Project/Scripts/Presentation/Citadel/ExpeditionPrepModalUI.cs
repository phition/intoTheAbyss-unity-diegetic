#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using LimboTales.Core.UI;
using LimboTales.Data;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Modules 1 & 2 Diegetic Expedition Prep Table:
    /// - 3-hero stone formation diorama (Back[1] / Mid[3] / Front[5]), tap-to-swap, 4 synergy medals, infirmary lock
    /// - Floor selector (1..10F + 11F Avici with T1..T10 entry tier & 30-boss badge)
    /// - 4 bags (12/16/20/30 x99), 3 preset stamps, 7+7 supply steppers, 2 catalyst sockets (4 catalysts)
    /// </summary>
    public sealed class ExpeditionPrepModalUI : MonoBehaviour
    {
        private readonly Image[] _heroPortraits = new Image[3];
        private readonly TextMeshProUGUI[] _heroLabels = new TextMeshProUGUI[3];
        private readonly Image[] _heroBorders = new Image[3];
        private readonly TextMeshProUGUI[] _synergyMedals = new TextMeshProUGUI[4];
        private readonly Image[] _bagBgs = new Image[4];
        private readonly TextMeshProUGUI[] _supplyQtyLabels = new TextMeshProUGUI[7];
        private readonly Image[] _supplyFrames = new Image[7];
        private readonly TextMeshProUGUI[] _catalystLabels = new TextMeshProUGUI[2];
        private readonly Image[] _catalystBgs = new Image[2];

        private TextMeshProUGUI? _floorLabel;
        private TextMeshProUGUI? _aviciTierLabel;
        private GameObject? _aviciRow;
        private TextMeshProUGUI? _bondLineLabel;
        private TextMeshProUGUI? _launchBlockLabel;
        private Button? _launchButton;

        private PrototypeDataBundle? _bundle;
        private CitadelArtCatalog? _catalog;
        private SquadManager? _squad;
        private EconomySimulator? _econ;
        private InfirmaryService? _infirmary;
        private DiegeticTooltipPopoverUI? _tooltip;
        private Action<ExpeditionPrepConfig>? _onLaunch;

        private readonly ExpeditionPrepConfig _config = new ExpeditionPrepConfig();
        private int _selectedSwapSlot = -1;
        private readonly int[] _catalystCycle = { -1, -1 };

        public bool IsOpen => gameObject.activeSelf;
        public ExpeditionPrepConfig CurrentConfig => _config;

        public void Initialize(
            PrototypeDataBundle bundle,
            CitadelArtCatalog? catalog,
            SquadManager squad,
            EconomySimulator econ,
            InfirmaryService? infirmary,
            DiegeticTooltipPopoverUI? tooltip,
            Action<ExpeditionPrepConfig> onLaunch)
        {
            _bundle = bundle;
            _catalog = catalog;
            _squad = squad;
            _econ = econ;
            _infirmary = infirmary;
            _tooltip = tooltip;
            _onLaunch = onLaunch;
            gameObject.SetActive(false);
        }

        public static ExpeditionPrepModalUI BuildRuntimeUI(Transform parent, TMP_FontAsset? font, CitadelArtCatalog? catalog)
        {
            var rootGo = new GameObject("ExpeditionPrepModal", typeof(RectTransform), typeof(Image));
            rootGo.transform.SetParent(parent, false);
            StretchFull(rootGo.GetComponent<RectTransform>());
            rootGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.80f);
            var ui = rootGo.AddComponent<ExpeditionPrepModalUI>();

            var cardGo = new GameObject("PrepCard", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(rootGo.transform, false);
            SetAnchor(cardGo.GetComponent<RectTransform>(), 0.025f, 0.035f, 0.975f, 0.965f);
            cardGo.GetComponent<Image>().color = DiegeticDesignTokens.ObsidianFrame;
            var outline = cardGo.AddComponent<Outline>();
            outline.effectColor = DiegeticDesignTokens.BrassGold;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            // Header
            var title = MakeText(cardGo.transform, "Title", "원정 출격 준비대", 19f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left);
            SetAnchor(title.rectTransform, 0.04f, 0.935f, 0.78f, 0.985f);
            var closeBtn = MakeButton(cardGo.transform, "CloseBtn", "닫기", 14f, font, new Vector2(0.81f, 0.938f), new Vector2(0.965f, 0.985f), new Color(0.56f, 0.18f, 0.22f, 0.96f), out _);
            closeBtn.onClick.AddListener(ui.Close);

            // Section A: 3-Hero Stone Formation Diorama (Back=2, Mid=1, Front=0 visual L->R)
            string[] posTitles = { "후열 [1]", "중열 [3]", "전열 [5]" };
            int[] slotOrder = { 2, 1, 0 };
            for (int v = 0; v < 3; v++)
            {
                int logicalSlot = slotOrder[v];
                float x0 = 0.04f + v * 0.312f;
                var slotGo = new GameObject($"FormSlot_{logicalSlot}", typeof(RectTransform), typeof(Image), typeof(Button));
                slotGo.transform.SetParent(cardGo.transform, false);
                SetAnchor(slotGo.GetComponent<RectTransform>(), x0, 0.735f, x0 + 0.295f, 0.922f);
                var border = slotGo.GetComponent<Image>();
                border.color = DiegeticDesignTokens.SlateCard;
                var slotOut = slotGo.AddComponent<Outline>();
                slotOut.effectColor = DiegeticDesignTokens.BrassGold;
                slotOut.effectDistance = new Vector2(1.2f, -1.2f);
                ui._heroBorders[logicalSlot] = border;

                var pGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
                pGo.transform.SetParent(slotGo.transform, false);
                SetAnchor(pGo.GetComponent<RectTransform>(), 0.12f, 0.26f, 0.88f, 0.92f);
                var pImg = pGo.GetComponent<Image>();
                pImg.preserveAspect = true;
                ui._heroPortraits[logicalSlot] = pImg;

                var posLbl = MakeText(slotGo.transform, "PosLbl", posTitles[v], 13f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center);
                SetAnchor(posLbl.rectTransform, 0.03f, 0.86f, 0.97f, 0.99f);

                var hLbl = MakeText(slotGo.transform, "HeroLbl", "-", 13f, font, Color.white, TextAlignmentOptions.Center);
                SetAnchor(hLbl.rectTransform, 0.03f, 0.03f, 0.97f, 0.25f);
                ui._heroLabels[logicalSlot] = hLbl;

                int captured = logicalSlot;
                slotGo.GetComponent<Button>().onClick.AddListener(() => ui.OnFormationSlotClicked(captured));
                var lp = slotGo.AddComponent<LongPressTrigger>();
                lp.Configure(null, pos =>
                {
                    var pSlot = captured == 0 ? PositionSlot.Front : (captured == 1 ? PositionSlot.Mid : PositionSlot.Back);
                    ui._tooltip?.Show(posTitles[v], SsotTooltipFormatter.FormatPositionTooltip(pSlot), pos);
                }, () => ui._tooltip?.Hide());
            }

            // Bond & 4 Synergy Medals strip
            ui._bondLineLabel = MakeText(cardGo.transform, "BondStrip", "유대 3쌍 연결 · 활성 시너지 최대 4슬롯", 13f, font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center);
            SetAnchor(ui._bondLineLabel.rectTransform, 0.04f, 0.692f, 0.96f, 0.726f);

            for (int m = 0; m < 4; m++)
            {
                float x0 = 0.04f + m * 0.232f;
                var mGo = new GameObject($"SynMedal_{m}", typeof(RectTransform), typeof(Image));
                mGo.transform.SetParent(cardGo.transform, false);
                SetAnchor(mGo.GetComponent<RectTransform>(), x0, 0.638f, x0 + 0.222f, 0.688f);
                mGo.GetComponent<Image>().color = new Color(0.12f, 0.16f, 0.24f, 0.96f);
                var mOut = mGo.AddComponent<Outline>();
                mOut.effectColor = new Color(DiegeticDesignTokens.BrassGold.r, DiegeticDesignTokens.BrassGold.g, DiegeticDesignTokens.BrassGold.b, 0.65f);
                mOut.effectDistance = new Vector2(1f, -1f);
                ui._synergyMedals[m] = MakeText(mGo.transform, "Lbl", "-", 13f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center);
                StretchFull(ui._synergyMedals[m].rectTransform);
            }

            // Section B: Floor 1..11F & Avici Tier
            var fPrev = MakeButton(cardGo.transform, "FloorPrev", "◀", 15f, font, new Vector2(0.04f, 0.568f), new Vector2(0.16f, 0.624f), DiegeticDesignTokens.SlateCard, out _);
            fPrev.onClick.AddListener(() => { ui._config.Floor = Mathf.Clamp(ui._config.Floor - 1, 1, 11); ui.Refresh(); });
            ui._floorLabel = MakeText(cardGo.transform, "FloorLbl", "1F 침묵의 회랑", 16f, font, Color.white, TextAlignmentOptions.Center);
            SetAnchor(ui._floorLabel.rectTransform, 0.17f, 0.568f, 0.83f, 0.624f);
            var fNext = MakeButton(cardGo.transform, "FloorNext", "▶", 15f, font, new Vector2(0.84f, 0.568f), new Vector2(0.96f, 0.624f), DiegeticDesignTokens.SlateCard, out _);
            fNext.onClick.AddListener(() => { ui._config.Floor = Mathf.Clamp(ui._config.Floor + 1, 1, 11); ui.Refresh(); });

            var aviciGo = new GameObject("AviciTierRow", typeof(RectTransform), typeof(Image));
            aviciGo.transform.SetParent(cardGo.transform, false);
            SetAnchor(aviciGo.GetComponent<RectTransform>(), 0.04f, 0.515f, 0.96f, 0.560f);
            aviciGo.GetComponent<Image>().color = new Color(0.18f, 0.09f, 0.28f, 0.95f);
            ui._aviciRow = aviciGo;
            var tPrev = MakeButton(aviciGo.transform, "TierPrev", "-", 14f, font, new Vector2(0.02f, 0.08f), new Vector2(0.14f, 0.92f), DiegeticDesignTokens.SlateCard, out _);
            tPrev.onClick.AddListener(() => { ui._config.AviciEntryTier = Mathf.Clamp(ui._config.AviciEntryTier - 1, 1, 10); ui.Refresh(); });
            ui._aviciTierLabel = MakeText(aviciGo.transform, "TierLbl", "무간도 진입 T1 (위험 1 · 30보스)", 13f, font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center);
            SetAnchor(ui._aviciTierLabel.rectTransform, 0.15f, 0.05f, 0.85f, 0.95f);
            var tNext = MakeButton(aviciGo.transform, "TierNext", "+", 14f, font, new Vector2(0.86f, 0.08f), new Vector2(0.98f, 0.92f), DiegeticDesignTokens.SlateCard, out _);
            tNext.onClick.AddListener(() => { ui._config.AviciEntryTier = Mathf.Clamp(ui._config.AviciEntryTier + 1, 1, 10); ui.Refresh(); });

            // Section C1: 4 Bag Options (12/16/20/30 x99)
            string[] bagNames = { "경량 12", "표준 16", "군장 20", "마차 30" };
            for (int b = 0; b < 4; b++)
            {
                int idx = b;
                float x0 = 0.04f + b * 0.232f;
                var btn = MakeButton(cardGo.transform, $"Bag_{b}", bagNames[b], 13f, font, new Vector2(x0, 0.452f), new Vector2(x0 + 0.222f, 0.504f), DiegeticDesignTokens.SlateCard, out _);
                btn.onClick.AddListener(() => { ui._config.BagOption = (BagOptionType)idx; ui.Refresh(); });
                ui._bagBgs[b] = btn.GetComponent<Image>();
            }

            // Section C2: 3 Preset Stamps
            string[] presetNames = { "비우기 0", "기본 1·1·1·1", "완전탐사 3·3·올1" };
            for (int p = 0; p < 3; p++)
            {
                int idx = p;
                float x0 = 0.04f + p * 0.312f;
                var btn = MakeButton(cardGo.transform, $"Preset_{p}", presetNames[p], 13f, font, new Vector2(x0, 0.396f), new Vector2(x0 + 0.295f, 0.442f), new Color(0.22f, 0.20f, 0.14f, 0.96f), out _);
                btn.onClick.AddListener(() => { ui._config.ApplyCanonicalPreset((CanonicalPresetType)idx); ui.Refresh(); });
            }

            // Section C3: 7 Supply Steppers (2 rows: 4 + 3)
            for (int s = 0; s < 7; s++)
            {
                int row = s / 4;
                int col = s % 4;
                float w = 0.222f;
                float x0 = 0.04f + col * 0.232f;
                float yMax = row == 0 ? 0.382f : 0.284f;
                float yMin = yMax - 0.088f;
                string supId = SupplyItemId.AllBase[s];

                var sGo = new GameObject($"Sup_{supId}", typeof(RectTransform), typeof(Image));
                sGo.transform.SetParent(cardGo.transform, false);
                SetAnchor(sGo.GetComponent<RectTransform>(), x0, yMin, x0 + w, yMax);
                ui._supplyFrames[s] = sGo.GetComponent<Image>();
                ui._supplyFrames[s].color = DiegeticDesignTokens.SlateCard;

                var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(sGo.transform, false);
                SetAnchor(icoGo.GetComponent<RectTransform>(), 0.06f, 0.44f, 0.38f, 0.92f);
                var ico = icoGo.GetComponent<Image>();
                ico.preserveAspect = true;
                if (catalog != null)
                {
                    var sp = catalog.GetIcon(supId);
                    if (sp == null && supId == SupplyItemId.DungeonFood) sp = catalog.GetIcon("food");
                    ico.sprite = sp;
                    ico.color = sp != null ? Color.white : new Color(0f, 0f, 0f, 0f);
                }
                else
                {
                    ico.color = new Color(0f, 0f, 0f, 0f);
                }

                var sName = MakeText(sGo.transform, "Name", SupplyItemId.GetDisplayName(supId), 13f, font, Color.white, TextAlignmentOptions.Left);
                SetAnchor(sName.rectTransform, 0.40f, 0.50f, 0.96f, 0.92f);

                var mBtn = MakeButton(sGo.transform, "Minus", "-", 14f, font, new Vector2(0.05f, 0.06f), new Vector2(0.32f, 0.42f), new Color(0.28f, 0.16f, 0.18f, 1f), out _);
                mBtn.onClick.AddListener(() => { ui._config.SetSupplyCount(supId, ui._config.GetSupplyCount(supId) - 1); ui.Refresh(); });

                ui._supplyQtyLabels[s] = MakeText(sGo.transform, "Qty", "0", 14f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center);
                SetAnchor(ui._supplyQtyLabels[s].rectTransform, 0.33f, 0.06f, 0.67f, 0.42f);

                var pBtn = MakeButton(sGo.transform, "Plus", "+", 14f, font, new Vector2(0.68f, 0.06f), new Vector2(0.95f, 0.42f), new Color(0.16f, 0.32f, 0.22f, 1f), out _);
                pBtn.onClick.AddListener(() => { ui._config.SetSupplyCount(supId, ui._config.GetSupplyCount(supId) + 1); ui.Refresh(); });
            }

            // Section C4: 2 Abyssal Catalyst Sockets (4 options)
            for (int c = 0; c < 2; c++)
            {
                int slotIdx = c;
                float x0 = 0.04f + c * 0.468f;
                var cBtn = MakeButton(cardGo.transform, $"Catalyst_{c}", $"촉매 소켓 {c + 1}: 비어있음", 13f, font,
                    new Vector2(x0, 0.125f), new Vector2(x0 + 0.452f, 0.180f), new Color(0.16f, 0.12f, 0.24f, 0.96f), out ui._catalystLabels[c]);
                ui._catalystBgs[c] = cBtn.GetComponent<Image>();
                cBtn.onClick.AddListener(() => ui.CycleCatalystSocket(slotIdx));
            }

            // Footer: Block Reason + Launch CTA
            ui._launchBlockLabel = MakeText(cardGo.transform, "BlockLbl", "", 14f, font, DiegeticDesignTokens.CrimsonDanger, TextAlignmentOptions.Center);
            SetAnchor(ui._launchBlockLabel.rectTransform, 0.05f, 0.088f, 0.95f, 0.120f);

            ui._launchButton = MakeButton(cardGo.transform, "LaunchBtn", "심연 출격", 18f, font,
                new Vector2(0.12f, 0.022f), new Vector2(0.88f, 0.086f), new Color(0.76f, 0.56f, 0.16f, 1f), out _);
            ui._launchButton.onClick.AddListener(ui.OnLaunchClicked);

            rootGo.SetActive(false);
            return ui;
        }

        public void Open(int floor, int aviciTier = 1)
        {
            _config.Floor = Mathf.Clamp(floor, 1, 11);
            _config.AviciEntryTier = Mathf.Clamp(aviciTier, 1, 10);
            _config.UseEnhancedSupplies = (_econ?.FindBuilding("blacksmith")?.Level ?? 0) >= 6;
            _selectedSwapSlot = -1;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            _tooltip?.Hide();
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (_squad == null) return;

            var party = _squad.GetActiveParty();
            for (int slot = 0; slot < 3; slot++)
            {
                RosterHeroState? hero = null;
                for (int i = 0; i < party.Count; i++)
                {
                    if (party[i].PartySlotIndex == slot) { hero = party[i]; break; }
                }

                bool admitted = hero != null && _infirmary != null && _infirmary.AdmittedHeroIds.Contains(hero.HeroId);
                if (_heroBorders[slot] != null)
                {
                    _heroBorders[slot].color = admitted
                        ? new Color(0.45f, 0.12f, 0.16f, 0.96f)
                        : (_selectedSwapSlot == slot ? new Color(0.32f, 0.28f, 0.14f, 0.98f) : DiegeticDesignTokens.SlateCard);
                }
                if (_heroPortraits[slot] != null && _catalog != null)
                {
                    var sp = hero != null ? _catalog.GetPortrait(hero.ClassId) : null;
                    _heroPortraits[slot].sprite = sp;
                    _heroPortraits[slot].color = sp != null ? (admitted ? new Color(1f, 0.55f, 0.55f, 1f) : Color.white) : new Color(0f, 0f, 0f, 0f);
                }
                if (_heroLabels[slot] != null)
                {
                    _heroLabels[slot].text = hero == null ? "빈 슬롯" : (admitted ? $"{hero.Name} [입원]" : hero.Name);
                    _heroLabels[slot].color = admitted ? DiegeticDesignTokens.CrimsonDanger : Color.white;
                }
            }

            // Active synergies (max 4 medals)
            var synergies = _bundle != null ? SynergyEvaluator.Evaluate(party, _bundle) : new List<PartySynergyPreview>();
            for (int m = 0; m < 4; m++)
            {
                _synergyMedals[m].text = m < synergies.Count ? synergies[m].Name : "빈 슬롯";
                _synergyMedals[m].color = m < synergies.Count ? DiegeticDesignTokens.BrassHighlight : new Color(0.45f, 0.48f, 0.56f, 0.8f);
            }

            if (_floorLabel != null)
            {
                _floorLabel.text = _config.Floor >= 11
                    ? "11F ★ 무간도 (Lv.40~499)"
                    : FloorEncounterCatalog.GetFloor(_config.Floor).Name;
            }
            if (_aviciRow != null) _aviciRow.SetActive(_config.Floor >= 11);
            if (_aviciTierLabel != null)
            {
                int startD = ExplorationSimulator.GetAviciStartDangerForTier(_config.AviciEntryTier);
                _aviciTierLabel.text = $"진입 T{_config.AviciEntryTier} (위험 {startD:N0}) · 30보스";
            }

            for (int b = 0; b < 4; b++)
            {
                _bagBgs[b].color = (int)_config.BagOption == b
                    ? new Color(0.68f, 0.52f, 0.20f, 1f)
                    : DiegeticDesignTokens.SlateCard;
            }

            for (int s = 0; s < 7; s++)
            {
                string supId = SupplyItemId.AllBase[s];
                int qty = _config.GetSupplyCount(supId);
                _supplyQtyLabels[s].text = qty.ToString();
                _supplyFrames[s].color = _config.UseEnhancedSupplies && qty > 0
                    ? new Color(0.10f, 0.24f, 0.30f, 0.96f)
                    : DiegeticDesignTokens.SlateCard;
            }

            for (int c = 0; c < 2; c++)
            {
                int val = _catalystCycle[c];
                _catalystLabels[c].text = val < 0
                    ? $"촉매 {c + 1}: 비어있음"
                    : $"촉매 {c + 1}: {ExpeditionPrepConfig.GetCatalystName((CatalystType)val)}";
                _catalystBgs[c].color = val >= 0
                    ? new Color(0.32f, 0.20f, 0.48f, 0.98f)
                    : new Color(0.14f, 0.12f, 0.20f, 0.95f);
            }

            bool canLaunch = ExpeditionPrepValidator.CanLaunch(_squad, _infirmary, out string reason);
            if (_launchButton != null) _launchButton.interactable = canLaunch;
            if (_launchBlockLabel != null)
            {
                _launchBlockLabel.text = canLaunch ? string.Empty : reason;
            }
        }

        private void OnFormationSlotClicked(int slot)
        {
            if (_squad == null) return;
            if (_selectedSwapSlot < 0)
            {
                _selectedSwapSlot = slot;
                Refresh();
                return;
            }
            if (_selectedSwapSlot != slot)
            {
                var party = _squad.GetActiveParty();
                RosterHeroState? a = null, b = null;
                foreach (var h in party)
                {
                    if (h.PartySlotIndex == _selectedSwapSlot) a = h;
                    else if (h.PartySlotIndex == slot) b = h;
                }
                if (a != null) _squad.AssignToPartySlot(a.HeroId, slot);
                if (b != null) _squad.AssignToPartySlot(b.HeroId, _selectedSwapSlot);
            }
            _selectedSwapSlot = -1;
            Refresh();
        }

        private void CycleCatalystSocket(int socketIdx)
        {
            int next = _catalystCycle[socketIdx] + 1;
            if (next >= 4) next = -1;
            _catalystCycle[socketIdx] = next;

            _config.SelectedCatalysts.Clear();
            for (int c = 0; c < 2; c++)
            {
                if (_catalystCycle[c] >= 0 && !_config.SelectedCatalysts.Contains((CatalystType)_catalystCycle[c]))
                {
                    _config.SelectedCatalysts.Add((CatalystType)_catalystCycle[c]);
                }
            }
            Refresh();
        }

        private void OnLaunchClicked()
        {
            if (!ExpeditionPrepValidator.CanLaunch(_squad, _infirmary, out _)) return;
            Close();
            _onLaunch?.Invoke(_config);
        }

        private static TextMeshProUGUI MakeText(Transform parent, string name, string text, float size, TMP_FontAsset? font, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private static Button MakeButton(Transform parent, string name, string text, float size, TMP_FontAsset? font, Vector2 aMin, Vector2 aMax, Color bgCol, out TextMeshProUGUI label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            SetAnchor(go.GetComponent<RectTransform>(), aMin.x, aMin.y, aMax.x, aMax.y);
            go.GetComponent<Image>().color = bgCol;
            var btn = go.GetComponent<Button>();
            label = MakeText(go.transform, "Label", text, size, font, Color.white, TextAlignmentOptions.Center);
            StretchFull(label.rectTransform);
            return btn;
        }

        private static void SetAnchor(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
