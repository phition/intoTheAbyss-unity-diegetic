#nullable enable
using System;
using LimboTales.Presentation.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Common
{
    internal sealed class DiegeticButtonFeedbackMarker : MonoBehaviour
    {
    }

    /// <summary>
    /// Attaches consistent elastic modal pop-ins, button spring juice, light haptic ticks,
    /// subtle UI tap SFX, and optional SafeAreaFitter onto runtime-built diegetic panels.
    /// </summary>
    public static class DiegeticUiPolish
    {
        public static void AttachPanelAndButtonPolish(GameObject? panelRoot, Action? onButtonTap = null, bool attachPopTween = true)
        {
            if (panelRoot == null) return;

            if (attachPopTween && panelRoot.GetComponent<UiPanelPopTween>() == null)
            {
                panelRoot.AddComponent<UiPanelPopTween>();
            }

            var buttons = panelRoot.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                var btn = buttons[i];
                if (btn == null) continue;

                if (btn.GetComponent<UiButtonJuice>() == null)
                {
                    btn.gameObject.AddComponent<UiButtonJuice>();
                }

                if (btn.GetComponent<DiegeticButtonFeedbackMarker>() == null)
                {
                    btn.gameObject.AddComponent<DiegeticButtonFeedbackMarker>();
                    btn.onClick.AddListener(() =>
                    {
                        HapticFeedbackService.Trigger(HapticStyle.Light);
                        onButtonTap?.Invoke();
                    });
                }
            }
        }

        public static void EnsureSafeAreaOnRuntimePanel(GameObject? root)
        {
            if (root == null) return;
            if (root.GetComponent<RectTransform>() == null) return;
            if (root.GetComponent<SafeAreaFitter>() == null)
            {
                root.AddComponent<SafeAreaFitter>();
            }
        }
    }
}
