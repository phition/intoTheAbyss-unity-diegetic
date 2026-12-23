#nullable enable
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LimboTales.Presentation.Common
{
    public sealed class UiButtonJuice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private float pressedScale = 0.94f;
        [SerializeField] private float springSpeed = 18f;

        private Vector3 _baseScale = Vector3.one;
        private bool _baseCaptured;
        private bool _isPressed;
        private Selectable? _selectable;

        private void Awake()
        {
            CaptureBase();
        }

        private void OnEnable()
        {
            CaptureBase();
            _isPressed = false;
            transform.localScale = _baseScale;
        }

        private void CaptureBase()
        {
            if (_baseCaptured) return;
            _baseScale = transform.localScale;
            if (_baseScale.sqrMagnitude < 0.001f) _baseScale = Vector3.one;
            _selectable = GetComponent<Selectable>();
            _baseCaptured = true;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            CaptureBase();
            if (_selectable != null && !_selectable.IsInteractable()) return;
            _isPressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isPressed = false;
        }

        private void Update()
        {
            if (!_baseCaptured) return;
            Vector3 target = _isPressed ? _baseScale * pressedScale : _baseScale;
            if ((transform.localScale - target).sqrMagnitude > 0.00001f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, target, Mathf.Clamp01(Time.unscaledDeltaTime * springSpeed));
            }
        }
    }
}
