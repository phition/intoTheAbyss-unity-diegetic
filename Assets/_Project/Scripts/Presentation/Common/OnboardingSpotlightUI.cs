#nullable enable
using System;
using LimboTales.Core.Onboarding;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Common
{
    /// <summary>
    /// Phase 6 lightweight diegetic onboarding spotlight & 1-line punchline banner (<= 60 chars).
    /// </summary>
    public sealed class OnboardingSpotlightUI : MonoBehaviour
    {
        private TMP_FontAsset? _font;
        private TextMeshProUGUI? _titleLabel;
        private TextMeshProUGUI? _punchlineLabel;
        private TextMeshProUGUI? _stepBadge;
        private Image? _arrowRing;
        private RectTransform? _ringRect;
        private RectTransform? _punchlineBarRect;
        private Action? _onNext;
        private Action? _onSkip;

        public bool IsOpen => gameObject.activeSelf;
        public string PunchlineText => _punchlineLabel != null ? _punchlineLabel.text : string.Empty;
        public Rect CurrentSpotlightAnchorRect => _ringRect != null
            ? new Rect(_ringRect.anchorMin.x, _ringRect.anchorMin.y, _ringRect.anchorMax.x - _ringRect.anchorMin.x, _ringRect.anchorMax.y - _ringRect.anchorMin.y)
            : Rect.zero;

        public static OnboardingSpotlightUI BuildRuntimeUI(Transform canvasRoot, TMP_FontAsset? font, Action? onNext, Action? onSkip)
        {
            var go = new GameObject("OnboardingSpotlightUI", typeof(RectTransform));
            go.transform.SetParent(canvasRoot, false);
            StretchFull(go.GetComponent<RectTransform>());
            var ui = go.AddComponent<OnboardingSpotlightUI>();
            ui._font = font;
            ui._onNext = onNext;
            ui._onSkip = onSkip;
            ui.BuildLayout(go.transform);
            go.SetActive(false);
            return ui;
        }

        private void BuildLayout(Transform root)
        {
            // Pulsing diegetic hollow reticle frame (4 crisp edge bars + ultra-faint inner tint, raycast off)
            var ringGo = new GameObject("SpotlightRing", typeof(RectTransform), typeof(Image));
            ringGo.transform.SetParent(root, false);
            var ringRt = ringGo.GetComponent<RectTransform>();
            _ringRect = ringRt;
            SetAnchor(ringRt, 0.34f, 0.44f, 0.66f, 0.56f);
            _arrowRing = ringGo.GetComponent<Image>();
            _arrowRing.color = new Color(1f, 0.84f, 0.28f, 0.04f);
            _arrowRing.raycastTarget = false;
            MakeBorderBar(ringRt, "EdgeTop",    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 2.5f));
            MakeBorderBar(ringRt, "EdgeBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2.5f));
            MakeBorderBar(ringRt, "EdgeLeft",   new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(2.5f, 0f));
            MakeBorderBar(ringRt, "EdgeRight",  new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(2.5f, 0f));

            // Compact bottom 1-line punchline banner (above master dock)
            var bar = new GameObject("PunchlineBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(root, false);
            _punchlineBarRect = bar.GetComponent<RectTransform>();
            SetAnchor(_punchlineBarRect, 0.04f, 0.145f, 0.96f, 0.285f);
            bar.GetComponent<Image>().color = new Color32(10, 14, 22, 248);
            var bOut = bar.AddComponent<Outline>();
            bOut.effectColor = DiegeticDesignTokens.BrassHighlight;
            bOut.effectDistance = new Vector2(2f, -2f);

            _stepBadge = MakeText(bar.transform, "Step", "1 / 24", 15f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Left, 0.04f, 0.68f, 0.26f, 0.94f);
            _titleLabel = MakeText(bar.transform, "Title", "성화 점화", 18f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Left, 0.26f, 0.68f, 0.96f, 0.94f);
            _punchlineLabel = MakeText(bar.transform, "Line", "", 16f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.32f, 0.96f, 0.66f);

            MakeBtn(bar.transform, "SkipBtn", "건너뛰기", 15f, _font, new Color32(48, 20, 26, 255), DiegeticDesignTokens.CrimsonDanger, 0.04f, 0.06f, 0.38f, 0.28f, () => _onSkip?.Invoke());
            MakeBtn(bar.transform, "NextBtn", "다음", 15f, _font, new Color32(20, 60, 44, 255), DiegeticDesignTokens.EmeraldSuccess, 0.62f, 0.06f, 0.96f, 0.28f, () => _onNext?.Invoke());
        }

        public void SetSpotlightBounds(Vector2? anchorMin, Vector2? anchorMax)
        {
            if (_ringRect == null) return;
            if (anchorMin.HasValue && anchorMax.HasValue)
            {
                float x0 = Mathf.Clamp01(anchorMin.Value.x);
                float y0 = Mathf.Clamp01(anchorMin.Value.y);
                float x1 = Mathf.Clamp(anchorMax.Value.x, x0 + 0.04f, 1f);
                float y1 = Mathf.Clamp(anchorMax.Value.y, y0 + 0.03f, 1f);
                SetAnchor(_ringRect, x0, y0, x1, y1);
                if (_punchlineBarRect != null)
                {
                    if (y0 < 0.30f) SetAnchor(_punchlineBarRect, 0.04f, 0.74f, 0.96f, 0.88f);
                    else SetAnchor(_punchlineBarRect, 0.04f, 0.145f, 0.96f, 0.285f);
                }
            }
            else
            {
                SetAnchor(_ringRect, 0.34f, 0.44f, 0.66f, 0.56f);
                if (_punchlineBarRect != null)
                {
                    SetAnchor(_punchlineBarRect, 0.04f, 0.145f, 0.96f, 0.285f);
                }
            }
        }

        public void ShowStep(OnboardingStepDef step, int totalSteps = 24, Vector2? targetAnchorMin = null, Vector2? targetAnchorMax = null)
        {
            if (_stepBadge != null) _stepBadge.text = $"{step.Index + 1} / {totalSteps}";
            if (_titleLabel != null) _titleLabel.text = step.Title;
            if (_punchlineLabel != null) _punchlineLabel.text = step.Punchline;
            SetSpotlightBounds(targetAnchorMin, targetAnchorMax);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void ShowAdvisor(FacilityAdvisorGuideDef advisor, Vector2? targetAnchorMin = null, Vector2? targetAnchorMax = null)
        {
            if (_stepBadge != null) _stepBadge.text = "조언가";
            if (_titleLabel != null) _titleLabel.text = advisor.AdvisorName;
            if (_punchlineLabel != null) _punchlineLabel.text = advisor.Punchline;
            SetSpotlightBounds(targetAnchorMin, targetAnchorMax);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            if (_arrowRing != null && gameObject.activeSelf)
            {
                float p = 0.06f + 0.03f * Mathf.Sin(Time.unscaledTime * 4.5f);
                _arrowRing.color = new Color(1f, 0.84f, 0.28f, p);
            }
        }

        private static void MakeBorderBar(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = sizeDelta;
            var img = go.GetComponent<Image>();
            img.color = DiegeticDesignTokens.BrassHighlight;
            img.raycastTarget = false;
        }

        private static Button MakeBtn(Transform parent, string name, string text, float size, TMP_FontAsset? font, Color bg, Color border, float x0, float y0, float x1, float y1, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            SetAnchor(go.GetComponent<RectTransform>(), x0, y0, x1, y1);
            go.GetComponent<Image>().color = bg;
            var o = go.AddComponent<Outline>();
            o.effectColor = border;
            o.effectDistance = new Vector2(1.4f, -1.4f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick());
            MakeText(go.transform, "Lbl", text, size, font, Color.white, TextAlignmentOptions.Center, 0.04f, 0.04f, 0.96f, 0.96f);
            return go.GetComponent<Button>();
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
