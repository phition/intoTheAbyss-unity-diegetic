#nullable enable
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LimboTales.Presentation.Common
{
    /// <summary>
    /// Reusable 455ms dual-input trigger (short tap vs long-press tooltip popover).
    /// Supports optional radial Image charge ring during hold.
    /// </summary>
    public sealed class LongPressTrigger : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerExitHandler,
        IBeginDragHandler
    {
        [SerializeField] private float thresholdSeconds = DiegeticDesignTokens.LongPressThresholdSec;
        [SerializeField] private Image? progressRing;

        private bool _pressing;
        private bool _longFired;
        private float _elapsed;

        public Action? OnShortTap;
        public Action<Vector2>? OnLongPressStart;
        public Action? OnLongPressEnd;

        private Vector2 _pressScreenPos;

        public void Configure(Action? onShortTap, Action<Vector2>? onLongPressStart, Action? onLongPressEnd = null, float customThreshold = -1f)
        {
            OnShortTap = onShortTap;
            OnLongPressStart = onLongPressStart;
            OnLongPressEnd = onLongPressEnd;
            if (customThreshold > 0f) thresholdSeconds = customThreshold;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _pressing = true;
            _longFired = false;
            _elapsed = 0f;
            _pressScreenPos = eventData.position;
            SetRing(0f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_pressing) return;
            _pressing = false;
            SetRing(0f);

            if (_longFired)
            {
                OnLongPressEnd?.Invoke();
            }
            else
            {
                OnShortTap?.Invoke();
            }
            _longFired = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            CancelPress();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            CancelPress();
        }

        private void OnDisable()
        {
            CancelPress();
        }

        private void Update()
        {
            if (!_pressing || _longFired) return;
            _elapsed += Time.unscaledDeltaTime;
            SetRing(Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, thresholdSeconds)));
            if (_elapsed >= thresholdSeconds)
            {
                _longFired = true;
                SetRing(1f);
                OnLongPressStart?.Invoke(_pressScreenPos);
            }
        }

        private void CancelPress()
        {
            if (!_pressing) return;
            _pressing = false;
            SetRing(0f);
            if (_longFired)
            {
                OnLongPressEnd?.Invoke();
                _longFired = false;
            }
        }

        private void SetRing(float fill)
        {
            if (progressRing == null) return;
            progressRing.fillAmount = fill;
            progressRing.enabled = fill > 0.01f;
        }
    }
}
