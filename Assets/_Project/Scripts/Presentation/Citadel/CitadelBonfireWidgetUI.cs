#nullable enable
using System;
using LimboTales.Core.Citadel;
using LimboTales.Data;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Diegetic 5-stack Bonfire control strip anchored cleanly above the bottom 3-anchor dock:
    /// - 5 firewood rack slots ([5][10][15][20][25] = 75 wood to ignite)
    /// - 300s radial flame ring + countdown timer
    /// - 5 daily ignition charge gems
    /// - Free outskirts wood gather button (+1..3 wood, softlock safety)
    /// </summary>
    public sealed class CitadelBonfireWidgetUI : MonoBehaviour
    {
        private readonly Image[] _rackSlots = new Image[5];
        private readonly TextMeshProUGUI[] _rackLabels = new TextMeshProUGUI[5];
        private readonly Image[] _chargeGems = new Image[5];
        private Image? _flameRingFill;
        private TextMeshProUGUI? _timerLabel;
        private Button? _stokeButton;
        private TextMeshProUGUI? _stokeLabel;
        private Button? _gatherButton;
        private TextMeshProUGUI? _gatherFeedback;
        private float _feedbackTimer;

        private EconomySimulator? _econ;
        private Action<string>? _onStoked;
        private Action<int>? _onGathered;

        public void Initialize(EconomySimulator econ, Action<string>? onStoked, Action<int>? onGathered)
        {
            _econ = econ;
            _onStoked = onStoked;
            _onGathered = onGathered;
            Refresh();
        }

        public static CitadelBonfireWidgetUI BuildRuntimeUI(Transform parent, TMP_FontAsset? font, CitadelArtCatalog? catalog)
        {
            var rootGo = new GameObject("DiegeticBonfireWidget", typeof(RectTransform), typeof(Image));
            rootGo.transform.SetParent(parent, false);
            var rt = rootGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.02f, 0.088f);
            rt.anchorMax = new Vector2(0.98f, 0.168f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var bg = rootGo.GetComponent<Image>();
            bg.color = new Color32(10, 13, 20, 245);

            var outline = rootGo.AddComponent<Outline>();
            outline.effectColor = new Color(DiegeticDesignTokens.BrassGold.r, DiegeticDesignTokens.BrassGold.g, DiegeticDesignTokens.BrassGold.b, 0.90f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var widget = rootGo.AddComponent<CitadelBonfireWidgetUI>();

            // Left: 300s radial flame ring + timer
            var ringBgGo = new GameObject("FlameRingBg", typeof(RectTransform), typeof(Image));
            ringBgGo.transform.SetParent(rootGo.transform, false);
            var ringBgRt = ringBgGo.GetComponent<RectTransform>();
            ringBgRt.anchorMin = new Vector2(0.015f, 0.10f);
            ringBgRt.anchorMax = new Vector2(0.145f, 0.90f);
            ringBgRt.offsetMin = Vector2.zero;
            ringBgRt.offsetMax = Vector2.zero;
            var ringBg = ringBgGo.GetComponent<Image>();
            ringBg.color = new Color(0.10f, 0.12f, 0.18f, 0.95f);
            var ringOutline = ringBgGo.AddComponent<Outline>();
            ringOutline.effectColor = new Color(DiegeticDesignTokens.BrassGold.r, DiegeticDesignTokens.BrassGold.g, DiegeticDesignTokens.BrassGold.b, 0.7f);
            ringOutline.effectDistance = new Vector2(1f, -1f);

            var ringFillGo = new GameObject("FlameRingFill", typeof(RectTransform), typeof(Image));
            ringFillGo.transform.SetParent(ringBgGo.transform, false);
            var rfRt = ringFillGo.GetComponent<RectTransform>();
            rfRt.anchorMin = Vector2.zero;
            rfRt.anchorMax = Vector2.one;
            rfRt.offsetMin = new Vector2(2f, 2f);
            rfRt.offsetMax = new Vector2(-2f, -2f);
            widget._flameRingFill = ringFillGo.GetComponent<Image>();
            widget._flameRingFill.type = Image.Type.Filled;
            widget._flameRingFill.fillMethod = Image.FillMethod.Radial360;
            widget._flameRingFill.fillOrigin = (int)Image.Origin360.Top;
            widget._flameRingFill.preserveAspect = true;
            widget._flameRingFill.color = DiegeticDesignTokens.BonfireWarmAmbient;
            if (catalog != null)
            {
                var bfIcon = catalog.GetIcon("bonfire");
                if (bfIcon != null) widget._flameRingFill.sprite = bfIcon;
            }

            widget._timerLabel = MakeText(ringBgGo.transform, "TimerLabel", "300s", 13f, font, Color.white, TextAlignmentOptions.Bottom);
            var tRt = widget._timerLabel.rectTransform;
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(0f, 2f);
            tRt.offsetMax = Vector2.zero;

            // Center: 5 firewood rack slots + 5 daily charge pips
            int[] rackCosts = { 5, 10, 15, 20, 25 };
            for (int i = 0; i < 5; i++)
            {
                float x0 = 0.165f + i * 0.090f;
                var slotGo = new GameObject($"RackSlot_{i}", typeof(RectTransform), typeof(Image));
                slotGo.transform.SetParent(rootGo.transform, false);
                var sRt = slotGo.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(x0, 0.36f);
                sRt.anchorMax = new Vector2(x0 + 0.080f, 0.88f);
                sRt.offsetMin = Vector2.zero;
                sRt.offsetMax = Vector2.zero;
                widget._rackSlots[i] = slotGo.GetComponent<Image>();
                widget._rackSlots[i].color = DiegeticDesignTokens.SlateCard;
                var sOut = slotGo.AddComponent<Outline>();
                sOut.effectColor = new Color(DiegeticDesignTokens.BrassGold.r, DiegeticDesignTokens.BrassGold.g, DiegeticDesignTokens.BrassGold.b, 0.65f);
                sOut.effectDistance = new Vector2(1f, -1f);

                widget._rackLabels[i] = MakeText(slotGo.transform, "Cost", $"{rackCosts[i]}", 14f, font, new Color(0.92f, 0.94f, 0.98f, 1f), TextAlignmentOptions.Center);
                StretchFull(widget._rackLabels[i].rectTransform);

                // Compact daily charge pip beneath each slot
                var gemGo = new GameObject($"ChargeGem_{i}", typeof(RectTransform), typeof(Image));
                gemGo.transform.SetParent(rootGo.transform, false);
                var gRt = gemGo.GetComponent<RectTransform>();
                gRt.anchorMin = new Vector2(x0 + 0.015f, 0.12f);
                gRt.anchorMax = new Vector2(x0 + 0.065f, 0.25f);
                gRt.offsetMin = Vector2.zero;
                gRt.offsetMax = Vector2.zero;
                widget._chargeGems[i] = gemGo.GetComponent<Image>();
                widget._chargeGems[i].color = DiegeticDesignTokens.BrassHighlight;
            }

            // Right: Stoke / Extend button + Free Gather Wood button (dark gothic brass style)
            widget._stokeButton = MakeButton(rootGo.transform, "StokeBtn", "연장 +30s\n목5", 13f, font,
                new Vector2(0.625f, 0.12f), new Vector2(0.805f, 0.88f),
                new Color(0.46f, 0.24f, 0.09f, 0.98f), out widget._stokeLabel);
            var stOut = widget._stokeButton.gameObject.AddComponent<Outline>();
            stOut.effectColor = DiegeticDesignTokens.BonfireWarmAmbient;
            stOut.effectDistance = new Vector2(1f, -1f);
            widget._stokeButton.onClick.AddListener(widget.OnStokeClicked);

            widget._gatherButton = MakeButton(rootGo.transform, "GatherBtn", "벌목\n+1~3", 13f, font,
                new Vector2(0.818f, 0.12f), new Vector2(0.985f, 0.88f),
                new Color(0.11f, 0.28f, 0.19f, 0.98f), out var gatherLbl);
            var gOut = widget._gatherButton.gameObject.AddComponent<Outline>();
            gOut.effectColor = DiegeticDesignTokens.EmeraldSuccess;
            gOut.effectDistance = new Vector2(1f, -1f);
            widget._gatherButton.onClick.AddListener(widget.OnGatherClicked);
            if (gatherLbl != null) gatherLbl.color = new Color(0.84f, 1f, 0.90f, 1f);

            widget._gatherFeedback = MakeText(rootGo.transform, "GatherFeedback", "", 15f, font, DiegeticDesignTokens.EmeraldSuccess, TextAlignmentOptions.Center);
            var fRt = widget._gatherFeedback.rectTransform;
            fRt.anchorMin = new Vector2(0.80f, 0.92f);
            fRt.anchorMax = new Vector2(0.99f, 1.32f);
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            widget._gatherFeedback.gameObject.SetActive(false);

            return widget;
        }

        public void Refresh()
        {
            if (_econ == null) return;

            bool lit = _econ.BonfireWarmthActive && _econ.BonfireWarmthSecondsRemaining > 0;
            int stacks = _econ.BonfireWarmthStacks;
            int secs = Mathf.CeilToInt((float)_econ.BonfireWarmthSecondsRemaining);
            int nextCost = _econ.GetNextBonfireStackWoodCost();

            if (_flameRingFill != null)
            {
                _flameRingFill.fillAmount = lit ? Mathf.Clamp01((float)(_econ.BonfireWarmthSecondsRemaining / EconomySimulator.BonfireWarmthMaxSeconds)) : 0.12f;
                _flameRingFill.color = lit
                    ? (secs <= 60 ? DiegeticDesignTokens.CrimsonDanger : DiegeticDesignTokens.BonfireWarmAmbient)
                    : DiegeticDesignTokens.BonfireColdAmbient;
            }
            if (_timerLabel != null)
            {
                _timerLabel.text = lit ? $"{secs}s" : $"{stacks}/5";
                _timerLabel.color = lit && secs <= 60 ? DiegeticDesignTokens.CrimsonDanger : Color.white;
            }

            for (int i = 0; i < 5; i++)
            {
                bool filled = i < stacks;
                if (_rackSlots[i] != null)
                {
                    _rackSlots[i].color = filled
                        ? (lit ? new Color(0.56f, 0.28f, 0.08f, 0.98f) : new Color(0.40f, 0.24f, 0.10f, 0.95f))
                        : DiegeticDesignTokens.SlateCard;
                }
                if (_rackLabels[i] != null)
                {
                    _rackLabels[i].color = filled ? Color.white : new Color(0.60f, 0.65f, 0.74f, 1f);
                }
                if (_chargeGems[i] != null)
                {
                    _chargeGems[i].color = i < _econ.BonfireDailyCharges
                        ? DiegeticDesignTokens.BrassHighlight
                        : new Color(0.22f, 0.24f, 0.30f, 0.9f);
                }
            }

            if (_stokeButton != null)
            {
                bool needCharge = !lit && stacks >= 4;
                _stokeButton.interactable = _econ.Resources.Wood >= nextCost && (!needCharge || _econ.BonfireDailyCharges > 0);
            }
            if (_stokeLabel != null)
            {
                _stokeLabel.text = lit ? $"연장 +30s\n목{nextCost}" : $"장작 투입\n목{nextCost}";
            }
        }

        private void Update()
        {
            if (_feedbackTimer > 0f && _gatherFeedback != null)
            {
                _feedbackTimer -= Time.unscaledDeltaTime;
                var rt = _gatherFeedback.rectTransform;
                rt.anchoredPosition += new Vector2(0f, Time.unscaledDeltaTime * 22f);
                if (_feedbackTimer <= 0f)
                {
                    _gatherFeedback.gameObject.SetActive(false);
                }
            }
        }

        private void OnStokeClicked()
        {
            if (_econ == null) return;
            _econ.TryStokeBonfireCanonical(out string msg);
            Refresh();
            _onStoked?.Invoke(msg);
        }

        private void OnGatherClicked()
        {
            if (_econ == null) return;
            int gained = _econ.GatherWoodFree();
            if (_gatherFeedback != null)
            {
                _gatherFeedback.text = gained > 0 ? $"+{gained} 목재" : "창고 가득";
                _gatherFeedback.rectTransform.anchoredPosition = Vector2.zero;
                _gatherFeedback.gameObject.SetActive(true);
                _feedbackTimer = 0.9f;
            }
            Refresh();
            _onGathered?.Invoke(gained);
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
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = bgCol;
            var btn = go.GetComponent<Button>();
            label = MakeText(go.transform, "Label", text, size, font, Color.white, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.Normal;
            StretchFull(label.rectTransform);
            return btn;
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
