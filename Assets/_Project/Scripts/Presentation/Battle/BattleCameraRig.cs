#nullable enable
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LimboTales.Presentation.Battle
{
    [RequireComponent(typeof(Camera))]
    public sealed class BattleCameraRig : MonoBehaviour
    {
        [Header("9:16 Portrait Pixel-Perfect Settings (1080x1920 @ 4x)")]
        [SerializeField] private int targetPpu = 32;
        [SerializeField] private int refResolutionX = 270;
        [SerializeField] private int refResolutionY = 480;
        [SerializeField] private Color clearColor = new Color(0.047f, 0.039f, 0.075f, 1f);

        private Camera? _camera;
        private PixelPerfectCamera? _ppCamera;
        private Vector3 _basePosition = new Vector3(0f, 0f, -10f);
        private float _baseOrthoSize = 7.5f;
        private Coroutine? _feedbackCoroutine;
        private Coroutine? _hitStopCoroutine;
        private Coroutine? _breakSlowMoCoroutine;
        private ChromaticAberration? _cachedChromatic;
        private float _previousTimeScale = 1f;
        private bool _hitStopActive;

        public Camera? MainCamera => _camera;

        private void Awake()
        {
            ConfigureCamera();
        }

        public void ConfigureCamera()
        {
            _camera = GetComponent<Camera>();
            _ppCamera = GetComponent<PixelPerfectCamera>();
            if (_ppCamera == null)
            {
                _ppCamera = gameObject.AddComponent<PixelPerfectCamera>();
            }

            _baseOrthoSize = (refResolutionY / 2f) / Mathf.Max(1, targetPpu);
            _camera.orthographic = true;
            _camera.orthographicSize = _baseOrthoSize;
            _camera.allowHDR = true;
            _camera.allowMSAA = false;
            _camera.allowDynamicResolution = false;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = clearColor;

            QualitySettings.antiAliasing = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;

            _ppCamera.assetsPPU = targetPpu;
            _ppCamera.refResolutionX = refResolutionX;
            _ppCamera.refResolutionY = refResolutionY;
            _ppCamera.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;
            _ppCamera.cropFrame = PixelPerfectCamera.CropFrame.Windowbox;

            _basePosition = new Vector3(transform.position.x, transform.position.y, -10f);
            transform.position = _basePosition;
        }

        public void PlayImpactFeedback(Vector3 focusWorldPos, float shakeIntensity, float hitStopSeconds, bool zoomPunch, float speedMultiplier = 1f)
        {
            if (_camera == null) return;

            if (_feedbackCoroutine != null) StopCoroutine(_feedbackCoroutine);
            _feedbackCoroutine = StartCoroutine(ImpactFeedbackCoroutine(focusWorldPos, shakeIntensity, zoomPunch, speedMultiplier));

            if (hitStopSeconds > 0.005f)
            {
                if (_hitStopCoroutine != null) StopCoroutine(_hitStopCoroutine);
                _hitStopCoroutine = StartCoroutine(HitStopCoroutine(hitStopSeconds / Mathf.Max(1f, speedMultiplier)));
            }
        }

        public void PlayBreakSlowMotion(Vector3 focusWorldPos, float speedMultiplier = 1f)
        {
            if (_camera == null) return;
            PlayImpactFeedback(focusWorldPos, 0.24f, 0f, true, speedMultiplier);
            if (_breakSlowMoCoroutine != null) StopCoroutine(_breakSlowMoCoroutine);
            _breakSlowMoCoroutine = StartCoroutine(BreakSlowMoCoroutine(0.34f / Mathf.Max(1f, speedMultiplier)));
        }

        private IEnumerator BreakSlowMoCoroutine(float duration)
        {
            var ca = ResolveChromaticAberration();
            if (!_hitStopActive)
            {
                _previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                _hitStopActive = true;
            }

            Time.timeScale = 0.25f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                if (ca != null)
                {
                    ca.intensity.overrideState = true;
                    ca.intensity.value = Mathf.Sin(u * Mathf.PI) * 0.55f;
                }
                yield return null;
            }

            if (ca != null)
            {
                ca.intensity.overrideState = true;
                ca.intensity.value = 0f;
            }
            Time.timeScale = _previousTimeScale > 0f ? _previousTimeScale : 1f;
            _hitStopActive = false;
            _breakSlowMoCoroutine = null;
        }

        private ChromaticAberration? ResolveChromaticAberration()
        {
            if (_cachedChromatic != null) return _cachedChromatic;
            var vol = FindAnyObjectByType<Volume>();
            if (vol != null && vol.sharedProfile != null && vol.sharedProfile.TryGet<ChromaticAberration>(out var ca))
            {
                _cachedChromatic = ca;
            }
            return _cachedChromatic;
        }

        private IEnumerator ImpactFeedbackCoroutine(Vector3 focusWorldPos, float shakeIntensity, bool zoomPunch, float speedMultiplier)
        {
            float duration = (zoomPunch ? 0.24f : 0.16f) / Mathf.Max(1f, speedMultiplier);
            float elapsed = 0f;
            Vector3 nudge = new Vector3(
                Mathf.Clamp(focusWorldPos.x * 0.10f, -0.35f, 0.35f),
                Mathf.Clamp((focusWorldPos.y + 1.0f) * 0.08f, -0.20f, 0.20f),
                0f);

            if (zoomPunch && _ppCamera != null)
            {
                _ppCamera.enabled = false;
            }

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float decay = 1f - t;

                Vector2 rnd = Random.insideUnitCircle * (shakeIntensity * decay);
                Vector3 pan = zoomPunch ? nudge * Mathf.Sin(t * Mathf.PI) : Vector3.zero;
                transform.position = _basePosition + pan + new Vector3(rnd.x, rnd.y, 0f);

                if (zoomPunch && _camera != null)
                {
                    float zoomCurve = Mathf.Sin(t * Mathf.PI);
                    _camera.orthographicSize = Mathf.Lerp(_baseOrthoSize, _baseOrthoSize / 1.15f, zoomCurve);
                    float tiltDir = focusWorldPos.x >= 0f ? -1f : 1f;
                    transform.localRotation = Quaternion.Euler(0f, 0f, tiltDir * 1.1f * zoomCurve * decay);
                }

                yield return null;
            }

            ResetCameraImmediate();
            _feedbackCoroutine = null;
        }

        private IEnumerator HitStopCoroutine(float duration)
        {
            if (!_hitStopActive)
            {
                _previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                _hitStopActive = true;
            }

            Time.timeScale = 0.02f;
            yield return new WaitForSecondsRealtime(duration);
            Time.timeScale = _previousTimeScale;
            _hitStopActive = false;
            _hitStopCoroutine = null;
        }

        private void ResetCameraImmediate()
        {
            transform.position = _basePosition;
            transform.localRotation = Quaternion.identity;
            if (_camera != null) _camera.orthographicSize = _baseOrthoSize;
            if (_ppCamera != null) _ppCamera.enabled = true;
        }

        private void OnDisable()
        {
            if (_cachedChromatic != null)
            {
                _cachedChromatic.intensity.overrideState = true;
                _cachedChromatic.intensity.value = 0f;
            }
            if (_hitStopActive)
            {
                Time.timeScale = _previousTimeScale > 0f ? _previousTimeScale : 1f;
                _hitStopActive = false;
            }
            ResetCameraImmediate();
        }
    }
}
