#nullable enable
using UnityEngine;

namespace LimboTales.Presentation.Common
{
    public enum HapticStyle
    {
        Light,
        Medium,
        Heavy,
        Warning,
        Success
    }

    /// <summary>
    /// Cross-platform haptic feedback service with persisted user preference and rate limiting.
    /// Emits native vibration only on Android/iOS device builds so Editor/Windows/batchmode stays clean.
    /// </summary>
    public static class HapticFeedbackService
    {
        private const string EnabledPrefKey = "LimboTales_HapticsEnabled";
        private const float CooldownSeconds = 0.045f;

        private static bool _prefLoaded;
        private static bool _isEnabled = true;

        public static HapticStyle LastTriggeredStyle { get; private set; }
        public static int TriggerCount { get; private set; }
        public static float LastTriggerUnscaledTime { get; private set; } = -10f;

        public static bool IsEnabled
        {
            get
            {
                EnsurePrefLoaded();
                return _isEnabled;
            }
        }

        public static void SetEnabled(bool enabled)
        {
            EnsurePrefLoaded();
            _isEnabled = enabled;
            PlayerPrefs.SetInt(EnabledPrefKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static bool ToggleEnabled()
        {
            SetEnabled(!IsEnabled);
            return _isEnabled;
        }

        public static bool Trigger(HapticStyle style, bool bypassCooldown = false)
        {
            EnsurePrefLoaded();
            if (!_isEnabled) return false;

            float now = Time.unscaledTime;
            if (!bypassCooldown && (now - LastTriggerUnscaledTime) < CooldownSeconds)
                return false;

            LastTriggeredStyle = style;
            TriggerCount++;
            LastTriggerUnscaledTime = now;

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (style == HapticStyle.Heavy || style == HapticStyle.Warning || style == HapticStyle.Medium)
            {
                Handheld.Vibrate();
            }
#endif
            return true;
        }

        public static void ResetStatsForTest()
        {
            TriggerCount = 0;
            LastTriggerUnscaledTime = -10f;
            LastTriggeredStyle = HapticStyle.Light;
        }

        private static void EnsurePrefLoaded()
        {
            if (_prefLoaded) return;
            _prefLoaded = true;
            _isEnabled = PlayerPrefs.GetInt(EnabledPrefKey, 1) == 1;
        }
    }
}
