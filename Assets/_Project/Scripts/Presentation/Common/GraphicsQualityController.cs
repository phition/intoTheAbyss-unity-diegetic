#nullable enable
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LimboTales.Presentation.Common
{
    public static class GraphicsQualityController
    {
        public static void Apply(bool lowPowerMode)
        {
            Application.targetFrameRate = lowPowerMode ? 30 : 60;

            var vol = Object.FindAnyObjectByType<Volume>();
            if (vol != null && vol.sharedProfile != null && vol.sharedProfile.TryGet<Bloom>(out var bloom))
            {
                bloom.active = !lowPowerMode;
            }

            var embers = Object.FindObjectsByType<AmbientPixelEmbers>(FindObjectsInactive.Include);
            for (int i = 0; i < embers.Length; i++)
            {
                if (embers[i] != null)
                {
                    embers[i].gameObject.SetActive(!lowPowerMode);
                }
            }
        }

        public static void RestoreEditorVolumeDefaults()
        {
            var vol = Object.FindAnyObjectByType<Volume>();
            if (vol != null && vol.sharedProfile != null && vol.sharedProfile.TryGet<Bloom>(out var bloom))
            {
                bloom.active = true;
            }
        }
    }
}
