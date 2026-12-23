#nullable enable
using LimboTales.Data;
using UnityEngine;

namespace LimboTales.Presentation.Battle
{
    public sealed class BattleAudioPlayer : MonoBehaviour
    {
        private const string MutePrefKey = "LimboTales_AudioMuted";

        [SerializeField] private AudioSource? bgmSource;
        [SerializeField] private AudioSource? sfxSource;
        [SerializeField] [Range(0f, 1f)] private float bgmVolume = 0.42f;
        [SerializeField] [Range(0f, 1f)] private float sfxVolume = 0.78f;

        private PrototypeDataAsset? _data;
        private bool _isMuted;
        private bool _bgmDucked;
        private float _bgmDuckFactor = 1f;

        public bool IsMuted => _isMuted;
        public bool IsBgmDucked => _bgmDucked;
        public float CurrentBgmDuckFactor => _bgmDuckFactor;
        public bool IsBgmPlaying => bgmSource != null && bgmSource.isPlaying;
        public AudioClip? CurrentBgmClip => bgmSource != null ? bgmSource.clip : null;

        private void Awake()
        {
            EnsureSources();
            _isMuted = PlayerPrefs.GetInt(MutePrefKey, 0) == 1;
            ApplyMuteState();
        }

        private void Update()
        {
            float target = _bgmDucked ? 0.62f : 1.0f;
            if (Mathf.Abs(_bgmDuckFactor - target) > 0.002f)
            {
                _bgmDuckFactor = Mathf.MoveTowards(_bgmDuckFactor, target, Time.unscaledDeltaTime * 3.5f);
                if (bgmSource != null)
                {
                    bgmSource.volume = _isMuted ? 0f : bgmVolume * _bgmDuckFactor;
                }
            }
        }

        public void SetBgmDucking(bool ducked)
        {
            _bgmDucked = ducked;
        }

        public void PlayUiSfx(string semanticKey, float volumeScale = 0.8f)
        {
            string key = (semanticKey ?? string.Empty).ToLowerInvariant() switch
            {
                "confirm" => "fever_badge",
                "forge" => "shield",
                "magic" => "holy_spell",
                "warning" => "charge",
                "fire" => "fire",
                "heal" => "heal",
                _ => "click"
            };
            PlaySfx(key, volumeScale);
        }

        public void ConfigureSources(AudioSource bgm, AudioSource sfx)
        {
            bgmSource = bgm;
            sfxSource = sfx;
            ApplyMuteState();
        }

        public void BindData(PrototypeDataAsset? data)
        {
            _data = data;
        }

        public void PlayBgm(AudioClip? clip)
        {
            EnsureSources();
            if (bgmSource == null || clip == null) return;
            if (bgmSource.clip == clip && bgmSource.isPlaying) return;

            bgmSource.clip = clip;
            bgmSource.loop = true;
            bgmSource.volume = _isMuted ? 0f : bgmVolume * _bgmDuckFactor;
            bgmSource.mute = _isMuted;
            bgmSource.Play();
        }

        public void StopBgm()
        {
            if (bgmSource != null)
            {
                bgmSource.Stop();
            }
        }

        public void PlaySfx(string sfxKey, float volumeScale = 1f)
        {
            if (_isMuted || _data == null || string.IsNullOrEmpty(sfxKey)) return;
            var clip = _data.FindSfxClip(sfxKey);
            if (clip == null) return;
            bool fixedPitch = string.Equals(sfxKey, "victory", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(sfxKey, "defeat", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(sfxKey, "fever_burst", System.StringComparison.OrdinalIgnoreCase);
            PlaySfxClip(clip, volumeScale, fixedPitch);
        }

        public void PlaySfxClip(AudioClip? clip, float volumeScale = 1f, bool fixedPitch = false)
        {
            EnsureSources();
            if (_isMuted || sfxSource == null || clip == null) return;
            sfxSource.pitch = fixedPitch ? 1.0f : Random.Range(0.96f, 1.04f);
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(sfxVolume * volumeScale));
        }

        public bool ToggleMute()
        {
            _isMuted = !_isMuted;
            PlayerPrefs.SetInt(MutePrefKey, _isMuted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMuteState();
            return _isMuted;
        }

        private void ApplyMuteState()
        {
            if (bgmSource != null)
            {
                bgmSource.mute = _isMuted;
                bgmSource.volume = _isMuted ? 0f : bgmVolume * _bgmDuckFactor;
            }
            if (sfxSource != null)
            {
                sfxSource.mute = _isMuted;
                sfxSource.volume = _isMuted ? 0f : sfxVolume;
            }
        }

        private void EnsureSources()
        {
            if (bgmSource == null)
            {
                var bgmGo = new GameObject("BgmAudioSource");
                bgmGo.transform.SetParent(transform, false);
                bgmSource = bgmGo.AddComponent<AudioSource>();
                bgmSource.playOnAwake = false;
                bgmSource.loop = true;
            }
            if (sfxSource == null)
            {
                var sfxGo = new GameObject("SfxAudioSource");
                sfxGo.transform.SetParent(transform, false);
                sfxSource = sfxGo.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
            }
        }
    }
}
