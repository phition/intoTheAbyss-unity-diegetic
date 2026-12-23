#nullable enable
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Common
{
    /// <summary>
    /// 2-tier floating detail tooltip popover clamped safely inside the parent Canvas rect (540x960 safe area).
    /// Displays SSOT-formatted text produced by SsotTooltipFormatter.
    /// </summary>
    public sealed class DiegeticTooltipPopoverUI : MonoBehaviour
    {
        [SerializeField] private RectTransform? cardRect;
        [SerializeField] private Image? borderImage;
        [SerializeField] private TextMeshProUGUI? titleLabel;
        [SerializeField] private TextMeshProUGUI? bodyLabel;
        [SerializeField] private Button? dismissBackdrop;

        private RectTransform? _canvasRect;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            if (dismissBackdrop != null)
            {
                dismissBackdrop.onClick.RemoveAllListeners();
                dismissBackdrop.onClick.AddListener(Hide);
            }
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                _canvasRect = canvas.GetComponent<RectTransform>();
            }
            gameObject.SetActive(false);
        }

        public void Show(string title, string body, Vector2 screenPosition, Color? accentBorder = null)
        {
            if (titleLabel != null) titleLabel.text = title;
            if (bodyLabel != null) bodyLabel.text = body;
            if (borderImage != null) borderImage.color = accentBorder ?? DiegeticDesignTokens.BrassGold;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();

            if (cardRect != null && _canvasRect != null)
            {
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPosition, null, out var localPt))
                {
                    Vector2 size = cardRect.rect.size;
                    if (size.x < 10f) size = new Vector2(360f, 120f);
                    Rect bounds = _canvasRect.rect;
                    float pad = 16f;
                    float targetX = Mathf.Clamp(localPt.x, bounds.xMin + size.x * 0.5f + pad, bounds.xMax - size.x * 0.5f - pad);
                    float targetY = Mathf.Clamp(localPt.y + size.y * 0.55f + 24f, bounds.yMin + size.y * 0.5f + pad, bounds.yMax - size.y * 0.5f - pad);
                    cardRect.anchoredPosition = new Vector2(targetX, targetY);
                }
            }
        }

        public void Hide()
        {
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
