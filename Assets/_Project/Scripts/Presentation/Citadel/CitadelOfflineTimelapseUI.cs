#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Data;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// 24-hour (86,400s) offline settlement pocket-watch timelapse modal driven by CanonicalOfflineReport.
    /// Shows spinning watch hand, icon-chip resource gains, bonfire warmth usage, and arrears warnings.
    /// </summary>
    public sealed class CitadelOfflineTimelapseUI : MonoBehaviour
    {
        private RectTransform? _watchHand;
        private TextMeshProUGUI? _elapsedLabel;
        private TextMeshProUGUI? _warmthLabel;
        private TextMeshProUGUI? _arrearsLabel;
        private TextMeshProUGUI? _chipsLabel;
        private Button? _claimButton;

        private CanonicalOfflineReport? _report;
        private Action<CanonicalOfflineReport>? _onClaim;
        private float _animElapsed;
        private bool _animating;

        public bool IsOpen => gameObject.activeSelf;

        public static CitadelOfflineTimelapseUI BuildRuntimeUI(Transform parent, TMP_FontAsset? font)
        {
            var rootGo = new GameObject("OfflineTimelapseModal", typeof(RectTransform), typeof(Image));
            rootGo.transform.SetParent(parent, false);
            StretchFull(rootGo.GetComponent<RectTransform>());
            rootGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.78f);

            var ui = rootGo.AddComponent<CitadelOfflineTimelapseUI>();

            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(rootGo.transform, false);
            SetAnchor(cardGo.GetComponent<RectTransform>(), 0.08f, 0.24f, 0.92f, 0.78f);
            cardGo.GetComponent<Image>().color = DiegeticDesignTokens.ObsidianFrame;
            var outline = cardGo.AddComponent<Outline>();
            outline.effectColor = DiegeticDesignTokens.BrassHighlight;
            outline.effectDistance = new Vector2(2f, -2f);

            var title = MakeText(cardGo.transform, "Title", "방주 오프라인 정산 (최대 24h)", 19f, font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center);
            SetAnchor(title.rectTransform, 0.05f, 0.86f, 0.95f, 0.96f);

            // Pocket watch dial with 12 clock ticks + animated hands
            var dialGo = new GameObject("WatchDial", typeof(RectTransform), typeof(Image));
            dialGo.transform.SetParent(cardGo.transform, false);
            SetAnchor(dialGo.GetComponent<RectTransform>(), 0.35f, 0.55f, 0.65f, 0.85f);
            dialGo.GetComponent<Image>().color = new Color32(16, 20, 30, 255);
            var dialOutline = dialGo.AddComponent<Outline>();
            dialOutline.effectColor = DiegeticDesignTokens.BrassGold;
            dialOutline.effectDistance = new Vector2(2f, -2f);

            for (int tick = 0; tick < 12; tick++)
            {
                var tickGo = new GameObject($"Tick_{tick}", typeof(RectTransform), typeof(Image));
                tickGo.transform.SetParent(dialGo.transform, false);
                var trt = tickGo.GetComponent<RectTransform>();
                float rad = (tick * 30f) * Mathf.Deg2Rad;
                float r = 0.40f;
                float cx = 0.5f + Mathf.Sin(rad) * r;
                float cy = 0.5f + Mathf.Cos(rad) * r;
                bool major = tick % 3 == 0;
                float hw = major ? 0.025f : 0.015f;
                float hh = major ? 0.055f : 0.032f;
                trt.anchorMin = new Vector2(cx - hw, cy - hh);
                trt.anchorMax = new Vector2(cx + hw, cy + hh);
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
                trt.localRotation = Quaternion.Euler(0f, 0f, -tick * 30f);
                tickGo.GetComponent<Image>().color = major ? DiegeticDesignTokens.BrassHighlight : DiegeticDesignTokens.BrassGold;
            }

            var handGo = new GameObject("WatchHand", typeof(RectTransform), typeof(Image));
            handGo.transform.SetParent(dialGo.transform, false);
            var hRt = handGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.475f, 0.50f);
            hRt.anchorMax = new Vector2(0.525f, 0.84f);
            hRt.pivot = new Vector2(0.5f, 0.0f);
            hRt.offsetMin = Vector2.zero;
            hRt.offsetMax = Vector2.zero;
            handGo.GetComponent<Image>().color = DiegeticDesignTokens.BrassHighlight;
            ui._watchHand = hRt;

            var pivotCap = new GameObject("WatchPivot", typeof(RectTransform), typeof(Image));
            pivotCap.transform.SetParent(dialGo.transform, false);
            SetAnchor(pivotCap.GetComponent<RectTransform>(), 0.45f, 0.45f, 0.55f, 0.55f);
            pivotCap.GetComponent<Image>().color = DiegeticDesignTokens.BrassHighlight;

            ui._elapsedLabel = MakeText(cardGo.transform, "Elapsed", "00:00", 22f, font, Color.white, TextAlignmentOptions.Center);
            SetAnchor(ui._elapsedLabel.rectTransform, 0.1f, 0.44f, 0.9f, 0.54f);

            ui._warmthLabel = MakeText(cardGo.transform, "Warmth", "", 14f, font, DiegeticDesignTokens.BonfireWarmAmbient, TextAlignmentOptions.Center);
            SetAnchor(ui._warmthLabel.rectTransform, 0.06f, 0.36f, 0.94f, 0.44f);

            ui._chipsLabel = MakeText(cardGo.transform, "Chips", "", 16f, font, DiegeticDesignTokens.EmeraldSuccess, TextAlignmentOptions.Center);
            ui._chipsLabel.textWrappingMode = TextWrappingModes.Normal;
            SetAnchor(ui._chipsLabel.rectTransform, 0.06f, 0.19f, 0.94f, 0.36f);

            ui._arrearsLabel = MakeText(cardGo.transform, "Arrears", "", 14f, font, DiegeticDesignTokens.CrimsonDanger, TextAlignmentOptions.Center);
            SetAnchor(ui._arrearsLabel.rectTransform, 0.06f, 0.13f, 0.94f, 0.19f);

            var btnGo = new GameObject("ClaimBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(cardGo.transform, false);
            SetAnchor(btnGo.GetComponent<RectTransform>(), 0.20f, 0.03f, 0.80f, 0.125f);
            btnGo.GetComponent<Image>().color = new Color(0.76f, 0.58f, 0.20f, 1f);
            ui._claimButton = btnGo.GetComponent<Button>();
            var btnLbl = MakeText(btnGo.transform, "Label", "일괄 수령", 17f, font, Color.white, TextAlignmentOptions.Center);
            StretchFull(btnLbl.rectTransform);
            ui._claimButton.onClick.AddListener(ui.OnClaimClicked);

            rootGo.SetActive(false);
            return ui;
        }

        public void Show(CanonicalOfflineReport report, Action<CanonicalOfflineReport> onClaim)
        {
            _report = report;
            _onClaim = onClaim;
            _animElapsed = 0f;
            _animating = true;

            if (_warmthLabel != null)
            {
                _warmthLabel.text = report.WarmthSecondsConsumed > 0
                    ? $"성화 온기 적용 {report.WarmthSecondsConsumed / 60}분 (+15%)"
                    : "성화 소등 상태 정산";
            }
            if (_chipsLabel != null)
            {
                var parts = new List<string>();
                foreach (var kv in report.NetGained)
                {
                    if (kv.Value <= 0) continue;
                    parts.Add($"{kv.Key.ToUpperInvariant()} +{DiegeticDesignTokens.FormatCompactNumber(kv.Value)}");
                }
                _chipsLabel.text = parts.Count > 0 ? string.Join("  ·  ", parts) : "신규 생산 없음";
            }
            if (_arrearsLabel != null)
            {
                _arrearsLabel.text = report.ArrearsDowngradedCount > 0
                    ? $"유지비 연체 강등 {report.ArrearsDowngradedCount}동"
                    : string.Empty;
            }

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Hide()
        {
            _animating = false;
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_animating || _report == null) return;
            _animElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_animElapsed / 0.8f);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            int shownSec = Mathf.RoundToInt(_report.CappedSeconds * eased);
            int hh = shownSec / 3600;
            int mm = (shownSec % 3600) / 60;
            if (_elapsedLabel != null) _elapsedLabel.text = $"{hh:00}h {mm:00}m";
            if (_watchHand != null)
            {
                float angle = -eased * 720f;
                _watchHand.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            if (t >= 1f) _animating = false;
        }

        private void OnClaimClicked()
        {
            var rep = _report;
            _report = null;
            Hide();
            if (rep != null) _onClaim?.Invoke(rep);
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
