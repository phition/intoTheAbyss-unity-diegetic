#nullable enable
using UnityEngine;

namespace LimboTales.Presentation.Battle
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PixelVfxBurst : MonoBehaviour
    {
        [SerializeField] private float frameDuration = 0.055f;

        private SpriteRenderer? _renderer;
        private Sprite[] _frames = new Sprite[0];
        private float _timer;
        private int _frameIndex;
        private bool _playing;

        public void Play(Sprite[] frames, Color tint, float scale = 1f, float speedMultiplier = 1f)
        {
            _renderer = GetComponent<SpriteRenderer>();
            _frames = frames;
            if (_renderer == null || _frames == null || _frames.Length == 0)
            {
                Destroy(gameObject);
                return;
            }

            _renderer.sortingLayerName = "VFX";
            _renderer.sortingOrder = 40;
            _renderer.color = tint;
            _renderer.sprite = _frames[0];
            transform.localScale = Vector3.one * scale;

            frameDuration = 0.055f / Mathf.Max(1f, speedMultiplier);
            _frameIndex = 0;
            _timer = 0f;
            _playing = true;
        }

        private void Update()
        {
            if (!_playing || _renderer == null) return;

            _timer += Time.deltaTime;
            if (_timer < frameDuration) return;

            _timer = 0f;
            _frameIndex++;
            if (_frameIndex >= _frames.Length)
            {
                Destroy(gameObject);
                return;
            }

            _renderer.sprite = _frames[_frameIndex];
        }
    }
}
