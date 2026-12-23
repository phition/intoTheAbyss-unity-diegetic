#nullable enable
using LimboTales.Core.Models;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LimboTales.Presentation.Battle
{
    public sealed class BattleStage : MonoBehaviour
    {
        [Header("Stage Visuals")]
        [SerializeField] private SpriteRenderer? backgroundRenderer;
        [SerializeField] private SpriteRenderer? platformRenderer;
        [SerializeField] private SpriteRenderer? pentagramRenderer;
        [SerializeField] private SpriteRenderer[] brazierRenderers = new SpriteRenderer[0];
        [SerializeField] private Sprite[] brazierFrames = new Sprite[0];

        [Header("2D Lighting")]
        [SerializeField] private Light2D? globalLight;
        [SerializeField] private Light2D[] brazierLights = new Light2D[0];
        [SerializeField] private Light2D? bossAuraLight;

        [Header("Formation Anchors (0=Front, 1=Mid/Front2, 2=Back/Boss)")]
        [SerializeField] private Transform[] heroSlotAnchors = new Transform[3];
        [SerializeField] private Transform[] enemySlotAnchors = new Transform[3];

        private float _brazierTimer;
        private int _brazierFrameIndex;
        private bool _bossCharging;
        private bool _bossEnraged;
        private float _pentagramSurgeTimer;
        private float _pentagramSurgeDuration = 0.55f;
        private Color _pentagramSurgeColor = new Color(1f, 0.86f, 0.25f, 1f);
        private MaterialPropertyBlock? _pentagramPropBlock;
        private static readonly int SurgeColorId = Shader.PropertyToID("_SurgeColor");
        private static readonly int SurgeAmountId = Shader.PropertyToID("_SurgeAmount");
        private static readonly int ChargeWaveId = Shader.PropertyToID("_ChargeWave");

        public void TriggerPentagramSurge(Color surgeColor, float duration = 0.55f)
        {
            _pentagramSurgeColor = surgeColor * 1.45f;
            _pentagramSurgeColor.a = 1f;
            _pentagramSurgeDuration = Mathf.Max(0.2f, duration);
            _pentagramSurgeTimer = _pentagramSurgeDuration;
        }

        public void ApplyFloorAtmosphere(int floor)
        {
            Color bgTint;
            Color lightColor;
            float lightIntensity;
            if (floor <= 2)
            {
                bgTint = new Color(0.84f, 0.90f, 1f, 1f);
                lightColor = new Color(0.58f, 0.68f, 0.86f, 1f);
                lightIntensity = 0.78f;
            }
            else if (floor <= 5)
            {
                bgTint = new Color(1f, 0.94f, 0.88f, 1f);
                lightColor = new Color(0.72f, 0.66f, 0.76f, 1f);
                lightIntensity = 0.76f;
            }
            else if (floor <= 8)
            {
                bgTint = new Color(1f, 0.82f, 0.86f, 1f);
                lightColor = new Color(0.76f, 0.50f, 0.58f, 1f);
                lightIntensity = 0.72f;
            }
            else
            {
                bgTint = new Color(0.86f, 0.76f, 1f, 1f);
                lightColor = new Color(0.58f, 0.42f, 0.82f, 1f);
                lightIntensity = 0.68f;
            }

            if (backgroundRenderer != null) backgroundRenderer.color = bgTint;
            if (globalLight != null)
            {
                globalLight.color = lightColor;
                globalLight.intensity = lightIntensity;
            }
        }

        public Vector3 GetSlotPosition(UnitSide side, int slotIndex)
        {
            var anchors = side == UnitSide.Hero ? heroSlotAnchors : enemySlotAnchors;
            if (anchors != null && slotIndex >= 0 && slotIndex < anchors.Length && anchors[slotIndex] != null)
            {
                return anchors[slotIndex].position;
            }

            if (side == UnitSide.Hero)
            {
                return slotIndex switch
                {
                    0 => new Vector3(-1.10f, 1.50f, 0f),
                    1 => new Vector3(-2.15f, 1.15f, 0f),
                    _ => new Vector3(-3.15f, 1.65f, 0f)
                };
            }

            return slotIndex switch
            {
                0 => new Vector3(1.05f, 1.55f, 0f),
                1 => new Vector3(1.85f, 1.05f, 0f),
                _ => new Vector3(3.00f, 1.45f, 0f)
            };
        }

        public void SetBackgroundSprite(Sprite? bg)
        {
            if (backgroundRenderer != null && bg != null)
            {
                backgroundRenderer.sprite = bg;
            }
        }

        public void SetBossState(bool isCharging, bool isEnraged)
        {
            _bossCharging = isCharging;
            _bossEnraged = isEnraged;

            if (globalLight != null)
            {
                globalLight.color = isEnraged
                    ? new Color(0.65f, 0.42f, 0.55f, 1f)
                    : new Color(0.62f, 0.65f, 0.80f, 1f);
                globalLight.intensity = isEnraged ? 0.68f : 0.78f;
            }
        }

        public void ConfigureStageReferences(
            SpriteRenderer? bg,
            SpriteRenderer? platform,
            SpriteRenderer[] braziers,
            Sprite[] brazierAnimFrames,
            Light2D? global,
            Light2D[] torchLights,
            Light2D? bossLight,
            Transform[] heroes,
            Transform[] enemies,
            SpriteRenderer? pentagram = null)
        {
            backgroundRenderer = bg;
            platformRenderer = platform;
            brazierRenderers = braziers;
            brazierFrames = brazierAnimFrames;
            globalLight = global;
            brazierLights = torchLights;
            bossAuraLight = bossLight;
            heroSlotAnchors = heroes;
            enemySlotAnchors = enemies;
            pentagramRenderer = pentagram;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _brazierTimer += dt;
            if (_brazierTimer >= 0.18f && brazierFrames != null && brazierFrames.Length > 0)
            {
                _brazierTimer = 0f;
                _brazierFrameIndex = (_brazierFrameIndex + 1) % brazierFrames.Length;
                for (int i = 0; i < brazierRenderers.Length; i++)
                {
                    if (brazierRenderers[i] != null)
                    {
                        brazierRenderers[i].sprite = brazierFrames[_brazierFrameIndex];
                    }
                }
            }

            float t = Time.time;
            for (int i = 0; i < brazierLights.Length; i++)
            {
                if (brazierLights[i] == null) continue;
                float flicker = 1.25f + Mathf.Sin(t * 7.5f + i * 2.1f) * 0.14f + Mathf.Sin(t * 17.3f + i) * 0.06f;
                brazierLights[i].intensity = flicker;
            }

            if (pentagramRenderer != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.4f);
                Color basePentagram = Color.Lerp(
                    new Color(1f, 0.98f, 0.94f, 0.62f),
                    new Color(1f, 0.48f, 0.06f, 0.92f),
                    pulse);

                bool hasShaderSurge = pentagramRenderer.sharedMaterial != null && pentagramRenderer.sharedMaterial.HasProperty(SurgeAmountId);
                if (_pentagramSurgeTimer > 0f)
                {
                    _pentagramSurgeTimer = Mathf.Max(0f, _pentagramSurgeTimer - dt);
                    float remainingRatio = Mathf.Clamp01(_pentagramSurgeTimer / _pentagramSurgeDuration);
                    pentagramRenderer.color = Color.Lerp(basePentagram, _pentagramSurgeColor, remainingRatio);
                    if (hasShaderSurge)
                    {
                        _pentagramPropBlock ??= new MaterialPropertyBlock();
                        pentagramRenderer.GetPropertyBlock(_pentagramPropBlock);
                        _pentagramPropBlock.SetColor(SurgeColorId, _pentagramSurgeColor * 1.25f);
                        _pentagramPropBlock.SetFloat(SurgeAmountId, remainingRatio);
                        _pentagramPropBlock.SetFloat(ChargeWaveId, (1f - remainingRatio) * 1.15f);
                        pentagramRenderer.SetPropertyBlock(_pentagramPropBlock);
                    }
                }
                else
                {
                    pentagramRenderer.color = basePentagram;
                    if (hasShaderSurge)
                    {
                        _pentagramPropBlock ??= new MaterialPropertyBlock();
                        pentagramRenderer.GetPropertyBlock(_pentagramPropBlock);
                        _pentagramPropBlock.SetFloat(SurgeAmountId, 0f);
                        _pentagramPropBlock.SetFloat(ChargeWaveId, 0f);
                        pentagramRenderer.SetPropertyBlock(_pentagramPropBlock);
                    }
                }
            }

            if (bossAuraLight != null)
            {
                if (_bossCharging)
                {
                    bossAuraLight.color = new Color(1f, 0.18f, 0.35f, 1f);
                    bossAuraLight.intensity = 1.8f + Mathf.Sin(t * 9f) * 0.55f;
                }
                else if (_bossEnraged)
                {
                    bossAuraLight.color = new Color(0.95f, 0.20f, 0.55f, 1f);
                    bossAuraLight.intensity = 1.55f + Mathf.Sin(t * 5f) * 0.30f;
                }
                else
                {
                    bossAuraLight.color = new Color(0.65f, 0.25f, 0.95f, 1f);
                    bossAuraLight.intensity = 0.95f + Mathf.Sin(t * 2.5f) * 0.15f;
                }
            }
        }
    }
}
