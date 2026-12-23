#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace LimboTales.Presentation.Battle
{
    public enum CutinFrequencyMode
    {
        Always = 0,
        OncePerBattle = 1,
        Off = 2
    }

    public sealed class UltimateCutinUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup? canvasGroup;
        [SerializeField] private UnityEngine.UI.Image? backdropVignette;
        [SerializeField] private UnityEngine.UI.Image? bandBackground;
        [SerializeField] private UnityEngine.UI.Image? speedlinesImage;
        [SerializeField] private UnityEngine.UI.Image? portraitImage;
        [SerializeField] private TextMeshProUGUI? subtitleText;
        [SerializeField] private TextMeshProUGUI? titleText;
        [SerializeField] private CutinFrequencyMode frequencyMode = CutinFrequencyMode.Always;

        private readonly HashSet<string> _shownKeysThisBattle = new HashSet<string>(StringComparer.Ordinal);
        private Vector2 _portraitRestPos = new Vector2(-120f, 0f);
        private Vector2 _textRestPos = new Vector2(120f, 0f);
        private bool _positionsCaptured;

        public CutinFrequencyMode FrequencyMode
        {
            get => frequencyMode;
            set => frequencyMode = value;
        }

        public bool IsVisible => gameObject.activeSelf && canvasGroup != null && canvasGroup.alpha > 0.05f;

        private void Awake()
        {
            CaptureRestPositions();
            HideImmediate();
        }

        public void AssignReferences(
            CanvasGroup group,
            UnityEngine.UI.Image vignette,
            UnityEngine.UI.Image bandBg,
            UnityEngine.UI.Image speedlines,
            UnityEngine.UI.Image portrait,
            TextMeshProUGUI subtitle,
            TextMeshProUGUI title,
            Material? livePortraitMat = null)
        {
            canvasGroup = group;
            backdropVignette = vignette;
            bandBackground = bandBg;
            speedlinesImage = speedlines;
            portraitImage = portrait;
            if (portraitImage != null && livePortraitMat != null)
            {
                portraitImage.material = livePortraitMat;
            }
            subtitleText = subtitle;
            titleText = title;
            _positionsCaptured = false;
            CaptureRestPositions();
            HideImmediate();
        }

        public void ResetBattleHistory()
        {
            _shownKeysThisBattle.Clear();
        }

        public void HideImmediate()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
            }
            gameObject.SetActive(false);
        }

        public void ShowPreview(Sprite? portrait, Sprite? speedlines, string subtitle, string title, Color accentColor)
        {
            CaptureRestPositions();
            ApplyVisualData(portrait, speedlines, subtitle, title, accentColor);
            gameObject.SetActive(true);
            if (canvasGroup != null) canvasGroup.alpha = 1f;
            if (portraitImage != null) portraitImage.rectTransform.anchoredPosition = _portraitRestPos;
            if (titleText != null) titleText.rectTransform.anchoredPosition = _textRestPos + new Vector2(0f, -14f);
            if (subtitleText != null) subtitleText.rectTransform.anchoredPosition = _textRestPos + new Vector2(0f, 24f);
        }

        public IEnumerator PlayCutinCoroutine(
            string uniqueKey,
            Sprite? portrait,
            Sprite? speedlines,
            string subtitle,
            string title,
            Color accentColor,
            float speedMultiplier = 1f)
        {
            if (frequencyMode == CutinFrequencyMode.Off) yield break;
            if (frequencyMode == CutinFrequencyMode.OncePerBattle && !string.IsNullOrEmpty(uniqueKey))
            {
                if (!_shownKeysThisBattle.Add(uniqueKey)) yield break;
            }
            else if (!string.IsNullOrEmpty(uniqueKey))
            {
                _shownKeysThisBattle.Add(uniqueKey);
            }

            CaptureRestPositions();
            ApplyVisualData(portrait, speedlines, subtitle, title, accentColor);

            gameObject.SetActive(true);
            float scaleSpeed = Mathf.Max(1f, speedMultiplier * 0.85f);
            float inDur = 0.16f / scaleSpeed;
            float holdDur = 0.40f / scaleSpeed;
            float outDur = 0.14f / scaleSpeed;

            Vector2 portStart = _portraitRestPos + new Vector2(-420f, 0f);
            Vector2 portEnd = _portraitRestPos + new Vector2(40f, 0f);
            Vector2 txtStart = _textRestPos + new Vector2(360f, 0f);

            // Slide in
            float t = 0f;
            while (t < inDur)
            {
                t += Time.unscaledDeltaTime;
                float u = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / inDur), 3f);
                if (canvasGroup != null) canvasGroup.alpha = u;
                if (bandBackground != null)
                {
                    float bandY = u < 0.7f ? Mathf.Lerp(0.10f, 1.08f, u / 0.7f) : Mathf.Lerp(1.08f, 1f, (u - 0.7f) / 0.3f);
                    bandBackground.rectTransform.localScale = new Vector3(1f, bandY, 1f);
                }
                if (portraitImage != null)
                {
                    portraitImage.rectTransform.anchoredPosition = Vector2.Lerp(portStart, _portraitRestPos, u);
                    float pScale = Mathf.Lerp(1.22f, 1.03f, u);
                    portraitImage.rectTransform.localScale = new Vector3(pScale, pScale, 1f);
                }
                if (titleText != null)
                {
                    titleText.rectTransform.anchoredPosition = Vector2.Lerp(txtStart + new Vector2(0f, -14f), _textRestPos + new Vector2(0f, -14f), u);
                }
                if (subtitleText != null)
                {
                    subtitleText.rectTransform.anchoredPosition = Vector2.Lerp(txtStart + new Vector2(0f, 24f), _textRestPos + new Vector2(0f, 24f), u);
                }
                ScrollSpeedlines(Time.unscaledDeltaTime * 900f);
                yield return null;
            }

            // Hold with subtle drift
            t = 0f;
            while (t < holdDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / holdDur);
                if (bandBackground != null)
                {
                    bandBackground.rectTransform.localScale = Vector3.one;
                }
                if (portraitImage != null)
                {
                    portraitImage.rectTransform.anchoredPosition = Vector2.Lerp(_portraitRestPos, portEnd, u * 0.45f);
                    float pScale = Mathf.Lerp(1.03f, 1.07f, u);
                    portraitImage.rectTransform.localScale = new Vector3(pScale, pScale, 1f);
                }
                ScrollSpeedlines(Time.unscaledDeltaTime * 680f);
                yield return null;
            }

            // Fade/slide out
            t = 0f;
            while (t < outDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / outDur);
                if (canvasGroup != null) canvasGroup.alpha = 1f - u;
                if (portraitImage != null)
                {
                    portraitImage.rectTransform.anchoredPosition = Vector2.Lerp(_portraitRestPos, portEnd + new Vector2(180f, 0f), u);
                }
                ScrollSpeedlines(Time.unscaledDeltaTime * 1100f);
                yield return null;
            }

            HideImmediate();
        }

        private void ApplyVisualData(Sprite? portrait, Sprite? speedlines, string subtitle, string title, Color accentColor)
        {
            if (backdropVignette != null)
            {
                backdropVignette.color = new Color(0.02f, 0.02f, 0.05f, 0.68f);
            }
            if (bandBackground != null)
            {
                bandBackground.color = new Color(accentColor.r * 0.28f, accentColor.g * 0.22f, accentColor.b * 0.34f, 0.92f);
            }
            if (speedlinesImage != null)
            {
                speedlinesImage.sprite = speedlines;
                speedlinesImage.enabled = speedlines != null;
                speedlinesImage.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.55f);
            }
            if (portraitImage != null)
            {
                portraitImage.sprite = portrait;
                portraitImage.enabled = portrait != null;
            }
            if (subtitleText != null)
            {
                subtitleText.text = subtitle;
                subtitleText.color = Color.Lerp(accentColor, Color.white, 0.45f);
            }
            if (titleText != null)
            {
                titleText.text = title;
                titleText.color = Color.white;
            }
        }

        private void ScrollSpeedlines(float dx)
        {
            if (speedlinesImage == null) return;
            var rt = speedlinesImage.rectTransform;
            var p = rt.anchoredPosition;
            p.x -= dx;
            if (p.x < -220f) p.x += 220f;
            rt.anchoredPosition = p;
        }

        private void CaptureRestPositions()
        {
            if (_positionsCaptured) return;
            if (portraitImage != null)
            {
                _portraitRestPos = portraitImage.rectTransform.anchoredPosition;
            }
            if (titleText != null)
            {
                _textRestPos = new Vector2(titleText.rectTransform.anchoredPosition.x, 0f);
            }
            _positionsCaptured = true;
        }
    }
}
