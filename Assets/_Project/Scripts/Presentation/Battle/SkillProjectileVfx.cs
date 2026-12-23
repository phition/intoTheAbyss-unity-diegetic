#nullable enable
using System;
using UnityEngine;

namespace LimboTales.Presentation.Battle
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SkillProjectileVfx : MonoBehaviour
    {
        private SpriteRenderer? _renderer;
        private Sprite[] _frames = Array.Empty<Sprite>();
        private Vector3 _startPos;
        private Vector3 _endPos;
        private Color _baseTint = Color.white;
        private float _arcHeight;
        private float _duration = 0.25f;
        private float _elapsed;
        private bool _rotateAlongVelocity;
        private bool _isBeam;
        private Action? _onArrive;
        private bool _arrived;

        public void Launch(
            Sprite[]? frames,
            Vector3 startPos,
            Vector3 endPos,
            Color tint,
            float scale,
            float duration,
            float arcHeight,
            bool rotateAlongVelocity,
            Action? onArrive = null)
        {
            _renderer = GetComponent<SpriteRenderer>();
            if (_renderer == null || frames == null || frames.Length == 0)
            {
                onArrive?.Invoke();
                Destroy(gameObject);
                return;
            }

            _frames = frames;
            _startPos = startPos;
            _endPos = endPos;
            _baseTint = tint;
            _arcHeight = arcHeight;
            _duration = Mathf.Max(0.05f, duration);
            _elapsed = 0f;
            _rotateAlongVelocity = rotateAlongVelocity;
            _isBeam = false;
            _onArrive = onArrive;
            _arrived = false;

            _renderer.sortingLayerName = "VFX";
            _renderer.sortingOrder = 45;
            _renderer.color = tint;
            _renderer.sprite = _frames[0];
            transform.position = startPos;
            transform.localScale = Vector3.one * scale;
        }

        public void PlayBeam(Sprite? sprite, Vector3 startPos, Vector3 endPos, Color tint, float thickness, float duration)
        {
            _renderer = GetComponent<SpriteRenderer>();
            if (_renderer == null || sprite == null)
            {
                Destroy(gameObject);
                return;
            }

            _frames = new[] { sprite };
            _baseTint = tint;
            _duration = Mathf.Max(0.06f, duration);
            _elapsed = 0f;
            _isBeam = true;
            _arrived = true;

            Vector3 diff = endPos - startPos;
            diff.z = 0f;
            float dist = Mathf.Max(0.05f, diff.magnitude);
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

            transform.position = (startPos + endPos) * 0.5f;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            float spriteWidth = sprite.bounds.size.x > 0.01f ? sprite.bounds.size.x : 1f;
            float spriteHeight = sprite.bounds.size.y > 0.01f ? sprite.bounds.size.y : 1f;
            transform.localScale = new Vector3(dist / spriteWidth, thickness / spriteHeight, 1f);

            _renderer.sortingLayerName = "VFX";
            _renderer.sortingOrder = 42;
            _renderer.sprite = sprite;
            _renderer.color = tint;
        }

        private void Update()
        {
            if (_renderer == null) return;

            _elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(_elapsed / _duration);

            if (_isBeam)
            {
                Color c = _baseTint;
                c.a = _baseTint.a * (1f - u);
                _renderer.color = c;
                if (u >= 1f) Destroy(gameObject);
                return;
            }

            Vector3 pos = Vector3.Lerp(_startPos, _endPos, u);
            pos.y += Mathf.Sin(u * Mathf.PI) * _arcHeight;

            if (_rotateAlongVelocity)
            {
                Vector3 delta = pos - transform.position;
                if (delta.sqrMagnitude > 0.00001f)
                {
                    float ang = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0f, 0f, ang);
                }
            }

            transform.position = pos;

            if (_frames.Length > 0)
            {
                int idx = Mathf.Min(_frames.Length - 1, Mathf.FloorToInt(u * _frames.Length));
                _renderer.sprite = _frames[idx];
            }

            if (u >= 1f)
            {
                if (!_arrived)
                {
                    _arrived = true;
                    _onArrive?.Invoke();
                }
                Destroy(gameObject);
            }
        }
    }
}
