#nullable enable
using UnityEngine;

namespace LimboTales.Presentation.Common
{
    public sealed class UiPanelPopTween : MonoBehaviour
    {
        [SerializeField] private float duration = 0.18f;
        [SerializeField] private float startScale = 0.92f;

        private float _elapsed;
        private bool _animating;

        private void OnEnable()
        {
            if (Application.isBatchMode)
            {
                _animating = false;
                transform.localScale = Vector3.one;
                return;
            }
            _elapsed = 0f;
            _animating = true;
            transform.localScale = Vector3.one * startScale;
        }

        private void OnDisable()
        {
            _animating = false;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            if (!_animating) return;
            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, duration));
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
            float scale = Mathf.LerpUnclamped(startScale, 1f, u);
            transform.localScale = new Vector3(scale, scale, 1f);

            if (t >= 1f)
            {
                _animating = false;
                transform.localScale = Vector3.one;
            }
        }
    }
}
