#nullable enable
using UnityEngine;

namespace LimboTales.Presentation.Common
{
    public enum EmberPreset
    {
        Citadel = 0,
        Exploration = 1,
        Battle = 2
    }

    /// <summary>
    /// Lightweight GPU-pooled floating pixel embers / abyssal motes with zero runtime allocations.
    /// </summary>
    public sealed class AmbientPixelEmbers : MonoBehaviour
    {
        [SerializeField] private EmberPreset preset = EmberPreset.Battle;
        [SerializeField] private Sprite? pixelSprite;

        private ParticleSystem? _ps;

        public void Configure(EmberPreset emberPreset, Sprite? whitePixelSprite)
        {
            preset = emberPreset;
            pixelSprite = whitePixelSprite;
            BuildOrUpdateSystem();
        }

        private void Awake()
        {
            if (_ps == null) BuildOrUpdateSystem();
        }

        private void BuildOrUpdateSystem()
        {
            _ps = GetComponent<ParticleSystem>();
            if (_ps == null) _ps = gameObject.AddComponent<ParticleSystem>();

            var main = _ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 36;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.09f);
            main.gravityModifier = -0.05f;

            var emission = _ps.emission;
            emission.enabled = true;
            emission.rateOverTime = preset == EmberPreset.Citadel ? 9f : 7f;

            var shape = _ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = preset == EmberPreset.Citadel
                ? new Vector3(6.5f, 2.8f, 0.1f)
                : new Vector3(7.4f, 4.0f, 0.1f);

            var col = _ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            if (preset == EmberPreset.Citadel)
            {
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.72f, 0.24f), 0f), new GradientColorKey(new Color(1f, 0.42f, 0.12f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0f, 1f) });
            }
            else if (preset == EmberPreset.Exploration)
            {
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.65f, 0.25f), 0f), new GradientColorKey(new Color(0.55f, 0.38f, 0.85f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.70f, 0.30f), new GradientAlphaKey(0f, 1f) });
            }
            else
            {
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.56f, 0.18f), 0f), new GradientColorKey(new Color(0.82f, 0.35f, 0.98f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.80f, 0.25f), new GradientAlphaKey(0f, 1f) });
            }
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var noise = _ps.noise;
            noise.enabled = true;
            noise.strength = 0.22f;
            noise.frequency = 0.65f;
            noise.scrollSpeed = 0.4f;

            var tsa = _ps.textureSheetAnimation;
            if (pixelSprite != null)
            {
                tsa.enabled = true;
                tsa.mode = ParticleSystemAnimationMode.Sprites;
                if (tsa.spriteCount == 0) tsa.AddSprite(pixelSprite);
            }

            var renderer = _ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.sortingLayerName = "VFX";
                renderer.sortingOrder = 5;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                Shader? unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
                if (unlit != null && renderer.sharedMaterial == null)
                {
                    renderer.sharedMaterial = new Material(unlit);
                }
            }

            if (!_ps.isPlaying) _ps.Play();
        }
    }
}
