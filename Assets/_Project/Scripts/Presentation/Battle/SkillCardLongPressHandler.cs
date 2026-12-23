#nullable enable
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LimboTales.Presentation.Battle
{
    public sealed class SkillCardLongPressHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private float holdThresholdSeconds = 0.35f;

        private int _slotIndex;
        private Action<int>? _onLongPressStart;
        private Action? _onLongPressEnd;

        private bool _pointerDown;
        private bool _holdTriggered;
        private float _downUnscaledTime;

        public void Configure(int slotIndex, Action<int> onLongPressStart, Action onLongPressEnd)
        {
            _slotIndex = slotIndex;
            _onLongPressStart = onLongPressStart;
            _onLongPressEnd = onLongPressEnd;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _pointerDown = true;
            _holdTriggered = false;
            _downUnscaledTime = Time.unscaledTime;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            CancelOrEndHold();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            CancelOrEndHold();
        }

        private void OnDisable()
        {
            CancelOrEndHold();
        }

        private void Update()
        {
            if (!_pointerDown || _holdTriggered) return;
            if (Time.unscaledTime - _downUnscaledTime >= holdThresholdSeconds)
            {
                _holdTriggered = true;
                _onLongPressStart?.Invoke(_slotIndex);
            }
        }

        private void CancelOrEndHold()
        {
            bool wasTriggered = _holdTriggered;
            _pointerDown = false;
            _holdTriggered = false;
            if (wasTriggered)
            {
                _onLongPressEnd?.Invoke();
            }
        }
    }
}
