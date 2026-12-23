#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Exploration;
using LimboTales.Core.Squad;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Exploration
{
    /// <summary>
    /// Modules 3 & 4 Diegetic Exploration overlays mounted cleanly on ExplorationScene Canvas:
    /// - 3-Flame real torchTurns strip (orange x2 / cyan x4) + danger band vignette + 3T/2T/0T transport hourglass
    /// - Tarot-card floor event overlay (icon-chip cards, >= 65% text reduction)
    /// - Grid Bag (12/16/20/30) + 5G/Golden Toad tally + 2-column overflow picker + escape/return controls
    /// - Campfire diorama + 43-banter bubble modal (alienated hero offset)
    /// </summary>
    public sealed class ExplorationDiegeticOverlayUI : MonoBehaviour
    {
        private readonly Image[] _flameIcons = new Image[3];
        private TextMeshProUGUI? _torchTurnsLabel;
        private TextMeshProUGUI? _dangerBandLabel;
        private Image? _dangerVignette;
        private GameObject? _transportChipRoot;
        private TextMeshProUGUI? _transportChipLabel;

        // Tarot Event Modal
        private GameObject? _tarotRoot;
        private TextMeshProUGUI? _tarotTitle;
        private TextMeshProUGUI? _tarotSub;
        private readonly Button[] _tarotCards = new Button[3];
        private readonly TextMeshProUGUI[] _tarotCardTitles = new TextMeshProUGUI[3];
        private readonly TextMeshProUGUI[] _tarotCardChips = new TextMeshProUGUI[3];
        private readonly string[] _tarotOptIds = new string[3];

        // Grid Bag Modal
        private GameObject? _bagRoot;
        private TextMeshProUGUI? _bagTitle;
        private TextMeshProUGUI? _bagConvertLabel;
        private TextMeshProUGUI? _bagGridSummary;
        private readonly TextMeshProUGUI[] _bagCellLabels = new TextMeshProUGUI[16];
        private Action<string>? _onTarotOption;
        private Action<bool>? _onEscapeAction;

        // Camp Banter Modal
        private GameObject? _campRoot;
        private TextMeshProUGUI? _campHeader;
        private TextMeshProUGUI? _campBody;
        private TextMeshProUGUI? _campBondChip;

        public bool IsTarotOpen => _tarotRoot != null && _tarotRoot.activeSelf;
        public bool IsBagOpen => _bagRoot != null && _bagRoot.activeSelf;
        public bool IsCampOpen => _campRoot != null && _campRoot.activeSelf;

        public static ExplorationDiegeticOverlayUI BuildRuntimeUI(Transform canvasRoot, TMP_FontAsset? font, Action<string>? onTarotOption, Action<bool>? onEscapeAction)
        {
            var rootGo = new GameObject("ExplorationDiegeticOverlay", typeof(RectTransform));
            rootGo.transform.SetParent(canvasRoot, false);
            StretchFull(rootGo.GetComponent<RectTransform>());
            var ui = rootGo.AddComponent<ExplorationDiegeticOverlayUI>();
            ui._onTarotOption = onTarotOption;
            ui._onEscapeAction = onEscapeAction;

            // Danger pulse vignette border overlay (raycast off)
            var vigGo = new GameObject("DangerVignette", typeof(RectTransform), typeof(Image));
            vigGo.transform.SetParent(rootGo.transform, false);
            StretchFull(vigGo.GetComponent<RectTransform>());
            ui._dangerVignette = vigGo.GetComponent<Image>();
            ui._dangerVignette.raycastTarget = false;
            ui._dangerVignette.color = new Color(0.85f, 0.08f, 0.14f, 0f);

            // Top-center compact 3-Flame real torchTurns & danger strip (0.835 .. 0.895)
            var stripGo = new GameObject("TorchDangerStrip", typeof(RectTransform), typeof(Image));
            stripGo.transform.SetParent(rootGo.transform, false);
            SetAnchor(stripGo.GetComponent<RectTransform>(), 0.03f, 0.835f, 0.97f, 0.895f);
            stripGo.GetComponent<Image>().color = new Color32(10, 13, 20, 232);
            var stOut = stripGo.AddComponent<Outline>();
            stOut.effectColor = new Color(DiegeticDesignTokens.BrassGold.r, DiegeticDesignTokens.BrassGold.g, DiegeticDesignTokens.BrassGold.b, 0.7f);
            stOut.effectDistance = new Vector2(1f, -1f);

            for (int f = 0; f < 3; f++)
            {
                var fg = new GameObject($"Flame_{f}", typeof(RectTransform), typeof(Image));
                fg.transform.SetParent(stripGo.transform, false);
                SetAnchor(fg.GetComponent<RectTransform>(), 0.03f + f * 0.068f, 0.18f, 0.085f + f * 0.068f, 0.82f);
                ui._flameIcons[f] = fg.GetComponent<Image>();
                ui._flameIcons[f].color = DiegeticDesignTokens.TorchOrange;
            }
            ui._torchTurnsLabel = MakeText(stripGo.transform, "TorchTurns", "횃불 0T (+8)", 13f, font, Color.white, TextAlignmentOptions.Left);
            SetAnchor(ui._torchTurnsLabel.rectTransform, 0.245f, 0.1f, 0.56f, 0.9f);

            ui._dangerBandLabel = MakeText(stripGo.transform, "DangerBand", "안전 · 0%", 13f, font, DiegeticDesignTokens.EmeraldSuccess, TextAlignmentOptions.Right);
            SetAnchor(ui._dangerBandLabel.rectTransform, 0.56f, 0.1f, 0.97f, 0.9f);

            // Top-right emergency transport hourglass chip (hidden when idle)
            var trGo = new GameObject("TransportChip", typeof(RectTransform), typeof(Image));
            trGo.transform.SetParent(rootGo.transform, false);
            SetAnchor(trGo.GetComponent<RectTransform>(), 0.68f, 0.775f, 0.97f, 0.825f);
            trGo.GetComponent<Image>().color = new Color(0.12f, 0.26f, 0.36f, 0.96f);
            var trOut = trGo.AddComponent<Outline>();
            trOut.effectColor = DiegeticDesignTokens.AetherCyan;
            trOut.effectDistance = new Vector2(1f, -1f);
            ui._transportChipRoot = trGo;
            ui._transportChipLabel = MakeText(trGo.transform, "Lbl", "이송 3T", 13f, font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center);
            StretchFull(ui._transportChipLabel.rectTransform);
            trGo.SetActive(false);

            // Build Tarot Event Modal
            ui.BuildTarotModal(rootGo.transform, font);
            // Build Grid Bag + Overflow + Escape Modal
            ui.BuildBagModal(rootGo.transform, font);
            // Build Camp Banter Modal
            ui.BuildCampModal(rootGo.transform, font);

            return ui;
        }

        private void BuildTarotModal(Transform parent, TMP_FontAsset? font)
        {
            var go = new GameObject("TarotEventModal", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.78f);
            _tarotRoot = go;

            var card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(go.transform, false);
            SetAnchor(card.GetComponent<RectTransform>(), 0.04f, 0.22f, 0.96f, 0.76f);
            card.GetComponent<Image>().color = DiegeticDesignTokens.ObsidianFrame;
            card.AddComponent<Outline>().effectColor = DiegeticDesignTokens.BrassHighlight;

            _tarotTitle = MakeText(card.transform, "Title", "층 이벤트", 20f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center);
            SetAnchor(_tarotTitle.rectTransform, 0.06f, 0.84f, 0.94f, 0.96f);

            _tarotSub = MakeText(card.transform, "Sub", "선택지 카드", 14f, font, new Color(0.82f, 0.86f, 0.94f, 1f), TextAlignmentOptions.Center);
            SetAnchor(_tarotSub.rectTransform, 0.06f, 0.74f, 0.94f, 0.83f);

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float x0 = 0.04f + i * 0.312f;
                var tc = new GameObject($"TarotCard_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                tc.transform.SetParent(card.transform, false);
                SetAnchor(tc.GetComponent<RectTransform>(), x0, 0.14f, x0 + 0.295f, 0.70f);
                tc.GetComponent<Image>().color = DiegeticDesignTokens.SlateCard;
                var tOut = tc.AddComponent<Outline>();
                tOut.effectColor = DiegeticDesignTokens.BrassGold;
                tOut.effectDistance = new Vector2(1.2f, -1.2f);
                _tarotCards[i] = tc.GetComponent<Button>();
                _tarotCards[i].onClick.AddListener(() =>
                {
                    string oid = _tarotOptIds[idx];
                    if (!string.IsNullOrEmpty(oid))
                    {
                        _tarotRoot?.SetActive(false);
                        _onTarotOption?.Invoke(oid);
                    }
                });

                _tarotCardTitles[i] = MakeText(tc.transform, "Title", "선택", 15f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center);
                _tarotCardTitles[i].textWrappingMode = TextWrappingModes.Normal;
                SetAnchor(_tarotCardTitles[i].rectTransform, 0.08f, 0.56f, 0.92f, 0.92f);

                _tarotCardChips[i] = MakeText(tc.transform, "Chips", "[보상]", 13f, font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center);
                _tarotCardChips[i].textWrappingMode = TextWrappingModes.Normal;
                SetAnchor(_tarotCardChips[i].rectTransform, 0.08f, 0.10f, 0.92f, 0.54f);
            }

            go.SetActive(false);
        }

        private void BuildBagModal(Transform parent, TMP_FontAsset? font)
        {
            var go = new GameObject("DiegeticBagModal", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.80f);
            _bagRoot = go;

            var card = new GameObject("BagCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(go.transform, false);
            SetAnchor(card.GetComponent<RectTransform>(), 0.04f, 0.14f, 0.96f, 0.86f);
            card.GetComponent<Image>().color = DiegeticDesignTokens.ObsidianFrame;
            card.AddComponent<Outline>().effectColor = DiegeticDesignTokens.BrassGold;

            _bagTitle = MakeText(card.transform, "Title", "원정 배낭 (0/16)", 18f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left);
            SetAnchor(_bagTitle.rectTransform, 0.04f, 0.90f, 0.78f, 0.97f);
            var cls = MakeButton(card.transform, "CloseBtn", "닫기", 14f, font, new Vector2(0.80f, 0.905f), new Vector2(0.96f, 0.965f), new Color(0.56f, 0.18f, 0.22f, 1f), out _);
            cls.onClick.AddListener(() => _bagRoot?.SetActive(false));

            _bagConvertLabel = MakeText(card.transform, "ConvertLbl", "5종+ 환전 0G · 황금두꺼비 0G", 13f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left);
            SetAnchor(_bagConvertLabel.rectTransform, 0.04f, 0.84f, 0.96f, 0.895f);

            // 4x4 visual grid preview (first 16 slots visible; summary shows 20/30 wagon count)
            for (int i = 0; i < 16; i++)
            {
                int col = i % 4;
                int row = i / 4;
                float x0 = 0.04f + col * 0.232f;
                float yMax = 0.82f - row * 0.145f;
                float yMin = yMax - 0.130f;

                var cell = new GameObject($"Cell_{i}", typeof(RectTransform), typeof(Image));
                cell.transform.SetParent(card.transform, false);
                SetAnchor(cell.GetComponent<RectTransform>(), x0, yMin, x0 + 0.220f, yMax);
                cell.GetComponent<Image>().color = DiegeticDesignTokens.SlateCard;
                _bagCellLabels[i] = MakeText(cell.transform, "Lbl", "-", 13f, font, Color.white, TextAlignmentOptions.Center);
                _bagCellLabels[i].textWrappingMode = TextWrappingModes.Normal;
                StretchFull(_bagCellLabels[i].rectTransform);
            }

            _bagGridSummary = MakeText(card.transform, "OverflowLbl", "오버플로우 없음", 13f, font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center);
            SetAnchor(_bagGridSummary.rectTransform, 0.04f, 0.155f, 0.96f, 0.22f);

            var anchorBtn = MakeButton(card.transform, "AnchorReturnBtn", "닻 귀환", 14f, font, new Vector2(0.04f, 0.04f), new Vector2(0.48f, 0.135f), new Color(0.16f, 0.36f, 0.44f, 1f), out _);
            anchorBtn.onClick.AddListener(() => { _bagRoot?.SetActive(false); _onEscapeAction?.Invoke(false); });

            var escBtn = MakeButton(card.transform, "EmergencyEscBtn", "긴급 탈출 (80% 손실)", 13f, font, new Vector2(0.52f, 0.04f), new Vector2(0.96f, 0.135f), new Color(0.56f, 0.16f, 0.20f, 1f), out _);
            escBtn.onClick.AddListener(() => { _bagRoot?.SetActive(false); _onEscapeAction?.Invoke(true); });

            go.SetActive(false);
        }

        private void BuildCampModal(Transform parent, TMP_FontAsset? font)
        {
            var go = new GameObject("CampBanterModal", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.78f);
            _campRoot = go;

            var card = new GameObject("CampCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(go.transform, false);
            SetAnchor(card.GetComponent<RectTransform>(), 0.06f, 0.24f, 0.94f, 0.74f);
            card.GetComponent<Image>().color = DiegeticDesignTokens.ObsidianFrame;
            card.AddComponent<Outline>().effectColor = DiegeticDesignTokens.BonfireWarmAmbient;

            _campHeader = MakeText(card.transform, "Header", "모닥불 야영", 19f, font, DiegeticDesignTokens.BonfireWarmAmbient, TextAlignmentOptions.Center);
            SetAnchor(_campHeader.rectTransform, 0.06f, 0.84f, 0.94f, 0.95f);

            _campBody = MakeText(card.transform, "Body", "", 15f, font, Color.white, TextAlignmentOptions.Center);
            _campBody.textWrappingMode = TextWrappingModes.Normal;
            SetAnchor(_campBody.rectTransform, 0.08f, 0.30f, 0.92f, 0.82f);

            _campBondChip = MakeText(card.transform, "BondChip", "", 15f, font, DiegeticDesignTokens.EmeraldSuccess, TextAlignmentOptions.Center);
            SetAnchor(_campBondChip.rectTransform, 0.08f, 0.17f, 0.92f, 0.28f);

            var ok = MakeButton(card.transform, "OkBtn", "확인", 16f, font, new Vector2(0.28f, 0.04f), new Vector2(0.72f, 0.145f), new Color(0.68f, 0.44f, 0.14f, 1f), out _);
            ok.onClick.AddListener(() => _campRoot?.SetActive(false));

            go.SetActive(false);
        }

        public void RefreshStatusStrip(ExplorationRunState state, int transportTurnsRemaining)
        {
            for (int f = 0; f < 3; f++)
            {
                bool lit = f < Mathf.Clamp(state.TorchTurns, 0, 3);
                _flameIcons[f].color = lit
                    ? (state.IsEtherTorchActive ? DiegeticDesignTokens.TorchEtherCyan : DiegeticDesignTokens.TorchOrange)
                    : new Color(0.20f, 0.22f, 0.28f, 0.85f);
            }

            if (_torchTurnsLabel != null)
            {
                string mult = state.TorchTurns <= 0 ? "+8" : (state.IsEtherTorchActive ? "+32(x4)" : "+16(x2)");
                _torchTurnsLabel.text = $"횃불 {state.TorchTurns}T ({mult})";
                _torchTurnsLabel.color = state.IsEtherTorchActive ? DiegeticDesignTokens.TorchEtherCyan : Color.white;
            }

            var band = state.CurrentDangerBand;
            if (_dangerBandLabel != null)
            {
                string bName = band switch
                {
                    DangerBand.Critical => "임계",
                    DangerBand.High => "고위험",
                    DangerBand.Mid => "경계",
                    _ => "안전"
                };
                _dangerBandLabel.text = $"{bName} · {state.DangerPercent}%";
                _dangerBandLabel.color = band switch
                {
                    DangerBand.Critical or DangerBand.High => DiegeticDesignTokens.CrimsonDanger,
                    DangerBand.Mid => DiegeticDesignTokens.AmberWarn,
                    _ => DiegeticDesignTokens.EmeraldSuccess
                };
            }

            if (_dangerVignette != null)
            {
                float alpha = band == DangerBand.Critical ? 0.26f : (band == DangerBand.High ? 0.16f : 0f);
                _dangerVignette.color = new Color(0.82f, 0.08f, 0.14f, alpha);
            }

            if (_transportChipRoot != null)
            {
                _transportChipRoot.SetActive(transportTurnsRemaining > 0);
                if (_transportChipLabel != null)
                {
                    _transportChipLabel.text = $"긴급 이송 {transportTurnsRemaining}T";
                }
            }
        }

        public void ShowTarotEvent(ExplorationEventDef ev)
        {
            if (_tarotRoot == null) return;
            if (_tarotTitle != null) _tarotTitle.text = ev.Title;
            if (_tarotSub != null) _tarotSub.text = $"{ev.Floor}F 조우";

            for (int i = 0; i < 3; i++)
            {
                bool has = i < ev.Options.Count;
                _tarotCards[i].gameObject.SetActive(has);
                if (!has) continue;
                var opt = ev.Options[i];
                _tarotOptIds[i] = opt.Id;
                _tarotCardTitles[i].text = ShortenTitle(opt.Label);
                _tarotCardChips[i].text = FormatOptionChip(opt);
            }
            _tarotRoot.SetActive(true);
            _tarotRoot.transform.SetAsLastSibling();
        }

        public void ShowBag(BagInventory bag)
        {
            if (_bagRoot == null) return;
            if (_bagTitle != null) _bagTitle.text = $"배낭 {bag.Slots.Count}/{bag.CapacitySlots}{(bag.IsWagonStack99 ? " (짐수레 x99)" : "")}";
            if (_bagConvertLabel != null) _bagConvertLabel.text = $"5종+ 환전 {bag.LastFiveGoldConvertedCount * 5}G · 두꺼비 {bag.LastGoldenToadGold}G";

            for (int i = 0; i < 16; i++)
            {
                if (i < bag.Slots.Count)
                {
                    var s = bag.Slots[i];
                    _bagCellLabels[i].text = $"{s.Label}\nx{s.Quantity}";
                    _bagCellLabels[i].color = Color.white;
                }
                else
                {
                    _bagCellLabels[i].text = i < bag.CapacitySlots ? "빈칸" : "-";
                    _bagCellLabels[i].color = new Color(0.42f, 0.46f, 0.56f, 0.8f);
                }
            }

            if (_bagGridSummary != null)
            {
                _bagGridSummary.text = bag.PendingOverflowLoot.Count > 0
                    ? $"오버플로우 대기 {bag.PendingOverflowLoot.Count}칸 (교체 필요)"
                    : "오버플로우 없음";
            }
            _bagRoot.SetActive(true);
            _bagRoot.transform.SetAsLastSibling();
        }

        public void ShowCampResult(CampCanonicalResult result)
        {
            if (_campRoot == null) return;
            if (_campHeader != null) _campHeader.text = result.WasAmbushed ? "야영 기습!" : "모닥불 야영";
            if (_campBody != null)
            {
                string banterTxt = result.Banter != null && result.Banter.Lines.Count > 0
                    ? $"{result.Banter.Lines[0].Speaker}: \"{result.Banter.Lines[0].Text}\""
                    : result.Summary;
                _campBody.text = banterTxt;
            }
            if (_campBondChip != null)
            {
                int delta = result.Banter?.BondDeltaApplied ?? 0;
                _campBondChip.text = delta >= 0 ? $"유대감 +{delta}" : $"유대 마찰 {delta}";
                _campBondChip.color = delta >= 0 ? DiegeticDesignTokens.EmeraldSuccess : DiegeticDesignTokens.CrimsonDanger;
            }
            _campRoot.SetActive(true);
            _campRoot.transform.SetAsLastSibling();
        }

        private static string ShortenTitle(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "선택";
            return raw.Length <= 10 ? raw : raw.Substring(0, 10);
        }

        private static string FormatOptionChip(ExplorationEventOptionDef opt) => opt.Effect switch
        {
            ExplorationOptionEffect.HealPartyPct => $"[HP +{opt.Value * 100:0}%]",
            ExplorationOptionEffect.RestoreMpPct => $"[MP +{opt.Value * 100:0}%]",
            ExplorationOptionEffect.GainGold => $"[+{opt.Value:0}G]",
            ExplorationOptionEffect.GainSupplies => $"[보급 +{opt.Value:0}]",
            ExplorationOptionEffect.RestoreTorch => $"[횃불 +{opt.Value:0}]",
            ExplorationOptionEffect.BuffAtkPct => $"[ATK +{opt.Value * 100:0}%]",
            ExplorationOptionEffect.TriggerAmbush => "[기습 전투]",
            _ => "[진행]"
        };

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
