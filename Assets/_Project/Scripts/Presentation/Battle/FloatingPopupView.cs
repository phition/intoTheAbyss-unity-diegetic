#nullable enable
using TMPro;
using UnityEngine;

namespace LimboTales.Presentation.Battle
{
    [RequireComponent(typeof(TextMeshPro))]
    public sealed class FloatingPopupView : MonoBehaviour
    {
        private TextMeshPro? _tmp;
        private float _elapsed;
        private float _duration = 0.85f;
        private Vector3 _startPos;
        private Vector3 _velocity = new Vector3(0f, 1.05f, 0f);
        private Color _baseColor = Color.white;
        private float _baseScale = 1f;
        private bool _initialized;

        public void Show(string text, Color color, float fontSize = 2.6f, float duration = 0.85f, float scaleBoost = 1f)
        {
            _tmp = GetComponent<TextMeshPro>();
            if (_tmp == null)
            {
                Destroy(gameObject);
                return;
            }

            _tmp.text = text;
            _tmp.fontSize = fontSize;
            _tmp.alignment = TextAlignmentOptions.Center;
            _tmp.enableAutoSizing = false;
            _tmp.color = color;
            _tmp.fontStyle = scaleBoost > 1.15f ? FontStyles.Bold : FontStyles.Normal;
            _tmp.outlineWidth = 0.22f;
            _tmp.outlineColor = new Color32(12, 10, 20, 255);

            var meshRenderer = _tmp.GetComponent<MeshRenderer>();
            if (meshRenderer != null)
            {
                meshRenderer.sortingLayerName = "WorldUI";
                meshRenderer.sortingOrder = 60;
            }

            _baseColor = color;
            _duration = Mathf.Max(0.25f, duration);
            _startPos = transform.position;
            _velocity = new Vector3(Random.Range(-0.22f, 0.22f), 1.1f, 0f);
            _baseScale = scaleBoost;
            _elapsed = 0f;
            _initialized = true;
            transform.localScale = Vector3.one * (_baseScale * 1.25f);
        }

        private void Update()
        {
            if (!_initialized || _tmp == null) return;

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);

            float yArc = _velocity.y * t * (1.25f - 0.35f * t);
            transform.position = _startPos + new Vector3(_velocity.x * t, yArc, 0f);

            float peakScale = _baseScale > 1.15f ? _baseScale * 1.55f : _baseScale * 1.32f;
            float scalePop = t < 0.18f
                ? Mathf.Lerp(peakScale, _baseScale, t / 0.18f)
                : _baseScale;
            transform.localScale = Vector3.one * scalePop;

            float alpha = t > 0.65f ? Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f) : 1f;
            _tmp.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha);

            if (t >= 1f)
            {
                Destroy(gameObject);
            }
        }
    }
}
