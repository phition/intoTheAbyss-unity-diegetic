#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using LimboTales.Core.Models;
using LimboTales.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LimboTales.Presentation.Battle
{
    public sealed class PixelUnitView : MonoBehaviour, IPointerClickHandler
    {
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineAlphaId = Shader.PropertyToID("_OutlineAlpha");
        private static readonly int DissolveAmountId = Shader.PropertyToID("_DissolveAmount");
        private static readonly int DissolveEdgeColorId = Shader.PropertyToID("_DissolveEdgeColor");
        private static readonly int StatusTintColorId = Shader.PropertyToID("_StatusTintColor");
        private static readonly int StatusTintAmountId = Shader.PropertyToID("_StatusTintAmount");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int RimIntensityId = Shader.PropertyToID("_RimIntensity");

        [Header("Visual Components")]
        [SerializeField] private float characterScale = 1.3f;
        [SerializeField] private SpriteRenderer? bodyRenderer;
        [SerializeField] private SpriteRenderer? shadowRenderer;
        [SerializeField] private SpriteRenderer? turnRingRenderer;
        [SerializeField] private BoxCollider2D? hitCollider;

        [Header("World-Space Overhead Bars")]
        [SerializeField] private Transform? overheadRoot;
        [SerializeField] private SpriteRenderer? hpBackRenderer;
        [SerializeField] private SpriteRenderer? hpTrailRenderer;
        [SerializeField] private SpriteRenderer? hpFillRenderer;
        [SerializeField] private SpriteRenderer? shieldFillRenderer;
        [SerializeField] private SpriteRenderer? mpBackRenderer;
        [SerializeField] private SpriteRenderer? mpFillRenderer;
        [SerializeField] private TextMeshPro? hpText;
        [SerializeField] private SpriteRenderer[] statusIconRenderers = new SpriteRenderer[5];
        [SerializeField] private GameObject? chargeBarRoot;
        [SerializeField] private SpriteRenderer? chargeFillRenderer;
        [SerializeField] private TextMeshPro? chargeText;

        private UnitVisualEntry? _visual;
        private PrototypeDataAsset? _data;
        private MaterialPropertyBlock? _propBlock;
        private Vector3 _homePosition;
        private Vector3 _bodyBaseLocalPos;
        private float _idleTimer;
        private int _idleFrame;
        private float _flashTimer;
        private float _flashDuration;
        private bool _isDead;
        private bool _isDeathsDoor;
        private bool _isPlayingAction;
        private bool _isCurrentTurn;
        private bool _isSelectedTarget;
        private bool _isComboTarget;
        private bool _isEnraged;
        private int _baseSortingOrder = 10;
        private float _barWidth = 1.0f;
        private Coroutine? _recoilCoroutine;
        private float _targetHpRatio = 1f;
        private float _trailHpRatio = 1f;
        private float _trailHoldTimer;
        private float _dissolveProgress;

        public CombatUnitState? UnitState { get; private set; }
        public int SlotIndex { get; private set; }
        public event Action<PixelUnitView>? Clicked;

        public Vector3 ImpactPoint => transform.position + new Vector3(0f, (_visual != null && _visual.isBossSize ? 0.80f : 0.55f) * characterScale, 0f);

        public void Initialize(CombatUnitState state, int slotIndex, Vector3 slotWorldPos, PrototypeDataAsset data)
        {
            UnitState = state;
            SlotIndex = slotIndex;
            _data = data;
            _visual = data.FindUnitVisual(state.SourceDefId);
            _homePosition = slotWorldPos;
            transform.position = slotWorldPos;

            EnsureHierarchy(data, _visual != null && _visual.isBossSize);

            _propBlock ??= new MaterialPropertyBlock();
            _baseSortingOrder = 20 - Mathf.RoundToInt(slotWorldPos.y * 4f);
            _idleTimer = UnityEngine.Random.Range(0f, 0.45f);
            _isDead = false;
            _isDeathsDoor = false;
            _isPlayingAction = false;
            _isEnraged = false;
            _targetHpRatio = state.MaxHp > 0 ? Mathf.Clamp01((float)state.CurrentHp / state.MaxHp) : 1f;
            _trailHpRatio = _targetHpRatio;
            _trailHoldTimer = 0f;
            _dissolveProgress = 0f;

            if (bodyRenderer != null)
            {
                if (data.hitFlashMaterial != null) bodyRenderer.sharedMaterial = data.hitFlashMaterial;
                bodyRenderer.sortingLayerName = "Characters";
                bodyRenderer.sortingOrder = _baseSortingOrder;
                bodyRenderer.color = Color.white;
                if (_visual != null && _visual.idleFrames.Length > 0)
                {
                    bodyRenderer.sprite = _visual.idleFrames[0];
                }
                _propBlock.SetColor(FlashColorId, Color.white);
                _propBlock.SetFloat(FlashAmountId, 0f);
                _propBlock.SetFloat(OutlineAlphaId, 0f);
                _propBlock.SetFloat(DissolveAmountId, 0f);
                _propBlock.SetFloat(StatusTintAmountId, 0f);
                _propBlock.SetFloat(RimIntensityId, 0f);
                bodyRenderer.SetPropertyBlock(_propBlock);
            }

            if (mpBackRenderer != null) mpBackRenderer.gameObject.SetActive(state.Side == UnitSide.Hero);
            if (mpFillRenderer != null) mpFillRenderer.gameObject.SetActive(state.Side == UnitSide.Hero);

            SyncFromState(state, false, false, false);
        }

        public void SyncFromState(CombatUnitState state, bool isCurrentTurn, bool isSelectedTarget, bool isComboTarget)
        {
            UnitState = state;
            _isCurrentTurn = isCurrentTurn;
            _isSelectedTarget = isSelectedTarget;
            _isComboTarget = isComboTarget;
            _isDeathsDoor = state.IsInDeathsDoor;
            _isDead = !state.IsAlive && !state.IsInDeathsDoor;
            _isEnraged = state.IsEnraged;

            if (bodyRenderer != null && !_isPlayingAction)
            {
                if (_isDead && _visual != null && _visual.deathFrame != null)
                {
                    bodyRenderer.sprite = _visual.deathFrame;
                    bodyRenderer.color = new Color(0.55f, 0.55f, 0.62f, 0.48f);
                    bodyRenderer.sortingOrder = _baseSortingOrder - 10;
                }
                else if (_isDeathsDoor && _visual != null && _visual.hitFrame != null)
                {
                    bodyRenderer.sprite = _visual.hitFrame;
                    bodyRenderer.color = new Color(0.85f, 0.35f, 0.35f, 0.88f);
                    bodyRenderer.sortingOrder = _baseSortingOrder;
                }
                else
                {
                    bodyRenderer.color = _isEnraged
                        ? new Color(1.0f, 0.78f, 0.85f, 1f)
                        : Color.white;
                    bodyRenderer.sortingOrder = _baseSortingOrder;
                }
            }

            // HP Bar + Delayed Trail Bar
            float hpRatio = state.MaxHp > 0 ? Mathf.Clamp01((float)state.CurrentHp / state.MaxHp) : 0f;
            if (hpRatio < _targetHpRatio)
            {
                _trailHoldTimer = 0.22f;
            }
            else if (hpRatio > _trailHpRatio)
            {
                _trailHpRatio = hpRatio;
            }
            _targetHpRatio = hpRatio;
            SetLeftAnchoredBar(hpFillRenderer, hpRatio, _barWidth);
            SetLeftAnchoredBar(hpTrailRenderer, _trailHpRatio, _barWidth);
            UpdateShaderFeedbackProperties(state);
            if (hpFillRenderer != null)
            {
                if (state.Side == UnitSide.Hero)
                {
                    hpFillRenderer.color = hpRatio > 0.35f ? new Color(0.26f, 0.84f, 0.46f, 1f) : new Color(0.95f, 0.55f, 0.18f, 1f);
                }
                else
                {
                    hpFillRenderer.color = state.IsEnraged ? new Color(0.98f, 0.25f, 0.48f, 1f) : new Color(0.92f, 0.27f, 0.33f, 1f);
                }
            }

            // Shield Overlay Bar
            float shieldRatio = state.MaxHp > 0 ? Mathf.Clamp01((float)state.CurrentShieldTotal / state.MaxHp) : 0f;
            SetLeftAnchoredBar(shieldFillRenderer, shieldRatio, _barWidth);
            if (shieldFillRenderer != null) shieldFillRenderer.enabled = shieldRatio > 0.001f;

            // MP Bar (Heroes)
            if (state.Side == UnitSide.Hero)
            {
                float mpRatio = state.MaxMp > 0 ? Mathf.Clamp01((float)state.CurrentMp / state.MaxMp) : 0f;
                SetLeftAnchoredBar(mpFillRenderer, mpRatio, _barWidth);
            }

            if (hpText != null)
            {
                if (_isDead)
                {
                    hpText.text = string.Empty;
                }
                else if (_isDeathsDoor)
                {
                    hpText.text = $"사경 {state.DeathCountdown ?? 0}";
                    hpText.color = new Color(1f, 0.35f, 0.35f, 1f);
                }
                else
                {
                    hpText.text = state.CurrentShieldTotal > 0
                        ? $"{state.CurrentHp} +{state.CurrentShieldTotal}"
                        : state.CurrentHp.ToString();
                    hpText.color = Color.white;
                }
            }

            if (overheadRoot != null)
            {
                overheadRoot.gameObject.SetActive(!_isDead);
            }

            UpdateStatusIcons(state);
            UpdateChargeBar(state);
            UpdateTurnRing();
        }

        public IEnumerator PlayAttackLungeCoroutine(Vector3 targetWorldPos, bool isRanged, float speedMultiplier, Action? onStrikeImpact)
        {
            _isPlayingAction = true;

            float lungeDist = isRanged ? 0.35f : 0.72f;
            Vector3 dir = (targetWorldPos - _homePosition);
            dir.z = 0f;
            Vector3 stopPos = dir.sqrMagnitude > 0.01f
                ? (isRanged ? _homePosition + dir.normalized * lungeDist : targetWorldPos - dir.normalized * (0.85f * characterScale))
                : _homePosition;
            stopPos.y = Mathf.Lerp(_homePosition.y, stopPos.y, 0.55f);

            if (bodyRenderer != null)
            {
                bodyRenderer.sortingOrder = _baseSortingOrder + 12;
                if (_visual != null && _visual.attackFrames.Length > 0)
                {
                    bodyRenderer.sprite = _visual.attackFrames[0];
                }
            }

            // Wind-up crouch + dash forward
            if (bodyRenderer != null)
            {
                bodyRenderer.transform.localScale = new Vector3(characterScale * 1.08f, characterScale * 0.90f, 1f);
            }
            float dashTime = 0.16f / Mathf.Max(1f, speedMultiplier);
            float t = 0f;
            while (t < dashTime)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / dashTime);
                float ease = 1f - (1f - p) * (1f - p);
                transform.position = Vector3.Lerp(_homePosition, stopPos, ease);
                yield return null;
            }

            // Strike pose + trigger hit impact
            if (bodyRenderer != null)
            {
                bodyRenderer.transform.localScale = new Vector3(characterScale * 0.94f, characterScale * 1.10f, 1f);
                if (_visual != null && _visual.attackFrames.Length > 1)
                {
                    bodyRenderer.sprite = _visual.attackFrames[1];
                }
            }

            onStrikeImpact?.Invoke();

            yield return new WaitForSeconds(0.14f / Mathf.Max(1f, speedMultiplier));

            // Return to formation anchor
            float returnTime = 0.14f / Mathf.Max(1f, speedMultiplier);
            Vector3 returnStart = transform.position;
            t = 0f;
            while (t < returnTime)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / returnTime);
                transform.position = Vector3.Lerp(returnStart, _homePosition, p);
                yield return null;
            }

            transform.position = _homePosition;
            if (bodyRenderer != null)
            {
                bodyRenderer.transform.localScale = new Vector3(characterScale, characterScale, 1f);
            }
            _isPlayingAction = false;

            if (UnitState != null)
            {
                SyncFromState(UnitState, _isCurrentTurn, _isSelectedTarget, _isComboTarget);
            }
        }

        public void TriggerHitFlash(Color flashColor, float duration = 0.12f, bool recoil = true, float speedMultiplier = 1f)
        {
            if (_propBlock == null || bodyRenderer == null) return;

            _flashDuration = Mathf.Max(0.05f, duration / Mathf.Max(1f, speedMultiplier));
            _flashTimer = _flashDuration;
            _propBlock.SetColor(FlashColorId, flashColor);
            _propBlock.SetFloat(FlashAmountId, 1f);
            bodyRenderer.SetPropertyBlock(_propBlock);

            if (recoil && gameObject.activeInHierarchy)
            {
                if (_recoilCoroutine != null) StopCoroutine(_recoilCoroutine);
                _recoilCoroutine = StartCoroutine(RecoilCoroutine(speedMultiplier));
            }
        }

        private IEnumerator RecoilCoroutine(float speedMultiplier)
        {
            if (bodyRenderer != null && _visual != null && _visual.hitFrame != null && !_isDead)
            {
                bodyRenderer.sprite = _visual.hitFrame;
            }

            float sign = UnitState != null && UnitState.Side == UnitSide.Hero ? -1f : 1f;
            float dur = 0.18f / Mathf.Max(1f, speedMultiplier);
            float elapsed = 0f;

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float offset = Mathf.Sin(t * Mathf.PI) * 0.14f * sign;
                if (bodyRenderer != null)
                {
                    bodyRenderer.transform.localPosition = _bodyBaseLocalPos + new Vector3(offset, 0f, 0f);
                    float squash = Mathf.Sin(t * Mathf.PI);
                    bodyRenderer.transform.localScale = new Vector3(
                        characterScale * (1f + squash * 0.12f),
                        characterScale * (1f - squash * 0.10f),
                        1f);
                }
                yield return null;
            }

            if (bodyRenderer != null)
            {
                bodyRenderer.transform.localPosition = _bodyBaseLocalPos;
                bodyRenderer.transform.localScale = new Vector3(characterScale, characterScale, 1f);
                if (!_isDead && !_isDeathsDoor && !_isPlayingAction && _visual != null && _visual.idleFrames.Length > 0)
                {
                    bodyRenderer.sprite = _visual.idleFrames[_idleFrame % _visual.idleFrames.Length];
                }
            }
            _recoilCoroutine = null;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (UnitState != null && UnitState.IsAlive)
            {
                Clicked?.Invoke(this);
            }
        }

        private void Update()
        {
            // Delayed HP Trail drain
            if (_trailHpRatio > _targetHpRatio && hpTrailRenderer != null)
            {
                if (_trailHoldTimer > 0f)
                {
                    _trailHoldTimer -= Time.deltaTime;
                }
                else
                {
                    _trailHpRatio = Mathf.MoveTowards(_trailHpRatio, _targetHpRatio, Time.deltaTime * 0.95f);
                    SetLeftAnchoredBar(hpTrailRenderer, _trailHpRatio, _barWidth);
                }
            }

            // Flash decay, outline pulse, & death dissolve
            if (bodyRenderer != null && _propBlock != null)
            {
                bool dirty = false;
                if (_flashTimer > 0f)
                {
                    _flashTimer = Mathf.Max(0f, _flashTimer - Time.deltaTime);
                    float amt = _flashDuration > 0f ? (_flashTimer / _flashDuration) : 0f;
                    _propBlock.SetFloat(FlashAmountId, amt);
                    dirty = true;
                }

                if (_isDead && _dissolveProgress < 0.78f)
                {
                    _dissolveProgress = Mathf.MoveTowards(_dissolveProgress, 0.78f, Time.deltaTime * 1.45f);
                    _propBlock.SetFloat(DissolveAmountId, _dissolveProgress);
                    _propBlock.SetColor(DissolveEdgeColorId, new Color(0.95f, 0.25f, 0.48f, 1f));
                    _propBlock.SetFloat(OutlineAlphaId, 0f);
                    dirty = true;
                }
                else if (!_isDead && (_isComboTarget || _isSelectedTarget))
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * (_isComboTarget ? 8f : 4.5f));
                    _propBlock.SetFloat(OutlineAlphaId, pulse);
                    dirty = true;
                }

                if (dirty) bodyRenderer.SetPropertyBlock(_propBlock);
            }

            // Turn/Combo/Target ring pulse
            if (turnRingRenderer != null && turnRingRenderer.enabled)
            {
                if (_isComboTarget)
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 8f);
                    turnRingRenderer.color = new Color(1f, 0.85f, 0.15f, pulse);
                }
                else if (_isCurrentTurn)
                {
                    float pulse = 0.70f + 0.30f * Mathf.Sin(Time.time * 5f);
                    turnRingRenderer.color = new Color(1f, 0.84f, 0.32f, pulse);
                }
                else if (_isSelectedTarget)
                {
                    float pulse = 0.60f + 0.30f * Mathf.Sin(Time.time * 4f);
                    turnRingRenderer.color = new Color(1f, 0.30f, 0.35f, pulse);
                }
            }

            // Idle breathing squash & stretch
            if (!_isDead && !_isDeathsDoor && !_isPlayingAction && _recoilCoroutine == null && bodyRenderer != null)
            {
                float breath = Mathf.Sin(Time.time * 3.2f + SlotIndex * 1.3f);
                bodyRenderer.transform.localScale = new Vector3(
                    characterScale * (1f - breath * 0.015f),
                    characterScale * (1f + breath * 0.025f),
                    1f);
            }

            // Idle animation
            if (_isDead || _isDeathsDoor || _isPlayingAction || bodyRenderer == null || _visual == null || _visual.idleFrames.Length == 0)
            {
                return;
            }

            _idleTimer += Time.deltaTime;
            if (_idleTimer >= 0.42f)
            {
                _idleTimer = 0f;
                _idleFrame = (_idleFrame + 1) % _visual.idleFrames.Length;
                if (_recoilCoroutine == null)
                {
                    bodyRenderer.sprite = _visual.idleFrames[_idleFrame];
                }
            }
        }

        private void UpdateStatusIcons(CombatUnitState state)
        {
            if (_data == null || statusIconRenderers == null) return;

            var shownTypes = new List<StatusEffectType>(5);
            for (int i = 0; i < state.StatusEffects.Count; i++)
            {
                var se = state.StatusEffects[i];
                if (se.TurnsLeft <= 0) continue;
                if (se.Type == StatusEffectType.Shield && se.Magnitude <= 0) continue;
                if (!shownTypes.Contains(se.Type))
                {
                    shownTypes.Add(se.Type);
                    if (shownTypes.Count >= statusIconRenderers.Length) break;
                }
            }

            int count = shownTypes.Count;
            float spacing = 0.25f;
            float startX = -((count - 1) * spacing) * 0.5f;

            for (int i = 0; i < statusIconRenderers.Length; i++)
            {
                var sr = statusIconRenderers[i];
                if (sr == null) continue;
                if (i < count)
                {
                    var sprite = _data.GetStatusIcon(shownTypes[i]);
                    sr.gameObject.SetActive(sprite != null);
                    sr.sprite = sprite;
                    sr.transform.localPosition = new Vector3(startX + i * spacing, 0.35f, 0f);
                }
                else
                {
                    sr.gameObject.SetActive(false);
                }
            }
        }

        private void UpdateChargeBar(CombatUnitState state)
        {
            if (chargeBarRoot == null) return;
            bool active = state.Charging != null && state.IsAlive;
            chargeBarRoot.SetActive(active);
            if (!active || state.Charging == null) return;

            float ratio = state.Charging.MaxBreakDmg > 0
                ? Mathf.Clamp01((float)state.Charging.RemainingBreakDmg / state.Charging.MaxBreakDmg)
                : 0f;
            SetLeftAnchoredBar(chargeFillRenderer, ratio, _barWidth);
            if (chargeText != null)
            {
                chargeText.text = $"BREAK {Mathf.Max(0, state.Charging.RemainingBreakDmg)}";
            }
        }

        private void UpdateTurnRing()
        {
            if (turnRingRenderer == null) return;
            bool show = !_isDead && (_isCurrentTurn || _isSelectedTarget || _isComboTarget);
            turnRingRenderer.enabled = show;
        }

        private static void SetLeftAnchoredBar(SpriteRenderer? fill, float ratio, float fullWidth)
        {
            if (fill == null) return;
            float clamped = Mathf.Clamp01(ratio);
            // pixel_white is 4x4 at PPU=32 -> 0.125 units wide at scale 1
            float unitPerScale = 0.125f;
            float targetWorldWidth = fullWidth * clamped;
            float scaleX = targetWorldWidth / unitPerScale;
            var s = fill.transform.localScale;
            fill.transform.localScale = new Vector3(scaleX, s.y, 1f);
            fill.transform.localPosition = new Vector3(-fullWidth * 0.5f + targetWorldWidth * 0.5f, fill.transform.localPosition.y, 0f);
        }

        private void EnsureHierarchy(PrototypeDataAsset data, bool isBoss)
        {
            _barWidth = isBoss ? 1.38f : 0.96f;
            float pixelUnitScale = 1f / 0.125f; // pixel_white is 0.125 world units

            if (shadowRenderer == null)
            {
                var shadowGo = new GameObject("Shadow");
                shadowGo.transform.SetParent(transform, false);
                shadowGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
            }
            shadowRenderer.sprite = data.shadowSprite;
            shadowRenderer.sortingLayerName = "Shadows";
            shadowRenderer.sortingOrder = 1;
            shadowRenderer.transform.localScale = isBoss
                ? new Vector3(1.55f * characterScale, 1.3f * characterScale, 1f)
                : new Vector3(characterScale, characterScale, 1f);

            if (turnRingRenderer == null)
            {
                var ringGo = new GameObject("TurnRing");
                ringGo.transform.SetParent(transform, false);
                ringGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                turnRingRenderer = ringGo.AddComponent<SpriteRenderer>();
            }
            turnRingRenderer.sprite = data.turnRingSprite;
            turnRingRenderer.sortingLayerName = "StageFloor";
            turnRingRenderer.sortingOrder = 8;
            turnRingRenderer.transform.localScale = isBoss
                ? new Vector3(1.50f * characterScale, 1.30f * characterScale, 1f)
                : new Vector3(characterScale, characterScale, 1f);

            if (bodyRenderer == null)
            {
                var bodyGo = new GameObject("Body");
                bodyGo.transform.SetParent(transform, false);
                bodyRenderer = bodyGo.AddComponent<SpriteRenderer>();
            }
            _bodyBaseLocalPos = Vector3.zero;
            bodyRenderer.transform.localPosition = _bodyBaseLocalPos;
            bodyRenderer.transform.localScale = new Vector3(characterScale, characterScale, 1f);

            if (hitCollider == null)
            {
                hitCollider = gameObject.GetComponent<BoxCollider2D>();
                if (hitCollider == null)
                {
                    hitCollider = gameObject.AddComponent<BoxCollider2D>();
                }
            }
            hitCollider.offset = new Vector2(0f, (isBoss ? 0.78f : 0.52f) * characterScale);
            hitCollider.size = (isBoss ? new Vector2(1.45f, 1.65f) : new Vector2(1.00f, 1.25f)) * characterScale;

            if (overheadRoot == null)
            {
                var hudGo = new GameObject("OverheadHud");
                hudGo.transform.SetParent(transform, false);
                overheadRoot = hudGo.transform;
            }
            overheadRoot.localPosition = new Vector3(0f, (isBoss ? 1.68f : 1.15f) * characterScale, 0f);

            // HP Bar
            if (hpBackRenderer == null)
            {
                hpBackRenderer = CreateBarSprite("HpBack", overheadRoot, data.whitePixelSprite,
                    new Vector3(0f, 0f, 0f), _barWidth * pixelUnitScale + 0.4f, 1.25f,
                    new Color(0.08f, 0.07f, 0.12f, 0.92f), "WorldUI", 18);
            }
            if (hpTrailRenderer == null)
            {
                hpTrailRenderer = CreateBarSprite("HpTrail", overheadRoot, data.whitePixelSprite,
                    new Vector3(0f, 0f, 0f), _barWidth * pixelUnitScale, 0.90f,
                    new Color(1f, 0.84f, 0.48f, 0.92f), "WorldUI", 19);
            }
            if (hpFillRenderer == null)
            {
                hpFillRenderer = CreateBarSprite("HpFill", overheadRoot, data.whitePixelSprite,
                    new Vector3(0f, 0f, 0f), _barWidth * pixelUnitScale, 0.90f,
                    new Color(0.26f, 0.84f, 0.46f, 1f), "WorldUI", 20);
            }
            if (shieldFillRenderer == null)
            {
                shieldFillRenderer = CreateBarSprite("ShieldFill", overheadRoot, data.whitePixelSprite,
                    new Vector3(0f, 0.045f, 0f), _barWidth * pixelUnitScale, 0.35f,
                    new Color(0.35f, 0.85f, 1f, 0.95f), "WorldUI", 21);
            }

            // MP Bar
            if (mpBackRenderer == null)
            {
                mpBackRenderer = CreateBarSprite("MpBack", overheadRoot, data.whitePixelSprite,
                    new Vector3(0f, -0.10f, 0f), _barWidth * pixelUnitScale + 0.4f, 0.55f,
                    new Color(0.06f, 0.08f, 0.14f, 0.90f), "WorldUI", 18);
            }
            if (mpFillRenderer == null)
            {
                mpFillRenderer = CreateBarSprite("MpFill", overheadRoot, data.whitePixelSprite,
                    new Vector3(0f, -0.10f, 0f), _barWidth * pixelUnitScale, 0.38f,
                    new Color(0.24f, 0.56f, 0.96f, 1f), "WorldUI", 19);
            }

            // HP Text
            if (hpText == null)
            {
                var txtGo = new GameObject("HpText");
                txtGo.transform.SetParent(overheadRoot, false);
                txtGo.transform.localPosition = new Vector3(0f, 0.09f, 0f);
                hpText = txtGo.AddComponent<TextMeshPro>();
                hpText.fontSize = 1.65f;
                hpText.alignment = TextAlignmentOptions.Center;
                hpText.enableAutoSizing = false;
                hpText.fontStyle = FontStyles.Bold;
                hpText.color = Color.white;
                var mr = hpText.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sortingLayerName = "WorldUI";
                    mr.sortingOrder = 25;
                }
            }

            // Status icons
            if (statusIconRenderers == null || statusIconRenderers.Length < 5)
            {
                statusIconRenderers = new SpriteRenderer[5];
            }
            for (int i = 0; i < statusIconRenderers.Length; i++)
            {
                if (statusIconRenderers[i] != null) continue;
                var iconGo = new GameObject($"StatusIcon_{i}");
                iconGo.transform.SetParent(overheadRoot, false);
                iconGo.transform.localScale = Vector3.one * 0.62f;
                var sr = iconGo.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = "WorldUI";
                sr.sortingOrder = 22;
                iconGo.SetActive(false);
                statusIconRenderers[i] = sr;
            }

            // Charge Break Bar
            if (chargeBarRoot == null)
            {
                chargeBarRoot = new GameObject("ChargeBar");
                chargeBarRoot.transform.SetParent(overheadRoot, false);
                chargeBarRoot.transform.localPosition = new Vector3(0f, 0.58f, 0f);
                CreateBarSprite("ChargeBack", chargeBarRoot.transform, data.whitePixelSprite,
                    Vector3.zero, _barWidth * pixelUnitScale + 0.4f, 0.95f,
                    new Color(0.18f, 0.04f, 0.08f, 0.95f), "WorldUI", 23);
                chargeFillRenderer = CreateBarSprite("ChargeFill", chargeBarRoot.transform, data.whitePixelSprite,
                    Vector3.zero, _barWidth * pixelUnitScale, 0.65f,
                    new Color(1f, 0.68f, 0.12f, 1f), "WorldUI", 24);

                var cTxtGo = new GameObject("ChargeText");
                cTxtGo.transform.SetParent(chargeBarRoot.transform, false);
                cTxtGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                chargeText = cTxtGo.AddComponent<TextMeshPro>();
                chargeText.fontSize = 1.65f;
                chargeText.alignment = TextAlignmentOptions.Center;
                chargeText.enableAutoSizing = false;
                chargeText.fontStyle = FontStyles.Bold;
                chargeText.color = new Color(1f, 0.85f, 0.25f, 1f);
                var mr = chargeText.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sortingLayerName = "WorldUI";
                    mr.sortingOrder = 26;
                }
                chargeBarRoot.SetActive(false);
            }
        }

        private void UpdateShaderFeedbackProperties(CombatUnitState state)
        {
            if (bodyRenderer == null || _propBlock == null) return;

            if (_isDead)
            {
                _propBlock.SetFloat(OutlineAlphaId, 0f);
            }
            else if (_isComboTarget)
            {
                _propBlock.SetColor(OutlineColorId, new Color(0.45f, 1f, 0.65f, 1f));
                _propBlock.SetFloat(OutlineAlphaId, 0.95f);
            }
            else if (_isSelectedTarget)
            {
                _propBlock.SetColor(OutlineColorId, new Color(1f, 0.62f, 0.18f, 1f));
                _propBlock.SetFloat(OutlineAlphaId, 0.90f);
            }
            else if (_isCurrentTurn)
            {
                _propBlock.SetColor(OutlineColorId, new Color(1f, 0.88f, 0.35f, 1f));
                _propBlock.SetFloat(OutlineAlphaId, 0.85f);
            }
            else
            {
                _propBlock.SetFloat(OutlineAlphaId, 0f);
            }

            // Status tint overlay (Ice/Burn/Poison)
            Color tintCol = Color.white;
            float tintAmt = 0f;
            if (!_isDead)
            {
                if (StatusEffectHelper.HasActive(state.StatusEffects, StatusEffectType.Freeze) ||
                    StatusEffectHelper.HasActive(state.StatusEffects, StatusEffectType.Frostbite))
                {
                    tintCol = new Color(0.55f, 0.85f, 1f, 1f);
                    tintAmt = 0.42f;
                }
                else if (StatusEffectHelper.HasActive(state.StatusEffects, StatusEffectType.Burn))
                {
                    tintCol = new Color(1f, 0.56f, 0.28f, 1f);
                    tintAmt = 0.32f;
                }
                else if (StatusEffectHelper.HasActive(state.StatusEffects, StatusEffectType.Poison))
                {
                    tintCol = new Color(0.62f, 1f, 0.52f, 1f);
                    tintAmt = 0.30f;
                }
            }
            _propBlock.SetColor(StatusTintColorId, tintCol);
            _propBlock.SetFloat(StatusTintAmountId, tintAmt);

            if (_isDead)
            {
                _propBlock.SetFloat(RimIntensityId, 0f);
            }
            else if (state.Side == UnitSide.Hero)
            {
                _propBlock.SetColor(RimColorId, new Color(1f, 0.82f, 0.45f, 1f));
                _propBlock.SetFloat(RimIntensityId, 0.55f);
            }
            else
            {
                _propBlock.SetColor(RimColorId, state.IsEnraged ? new Color(1f, 0.25f, 0.48f, 1f) : new Color(0.75f, 0.40f, 1f, 1f));
                _propBlock.SetFloat(RimIntensityId, state.IsEnraged ? 0.95f : 0.60f);
            }

            bodyRenderer.SetPropertyBlock(_propBlock);
        }

        private static SpriteRenderer CreateBarSprite(
            string name,
            Transform parent,
            Sprite? sprite,
            Vector3 localPos,
            float scaleX,
            float scaleY,
            Color color,
            string sortingLayer,
            int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(scaleX, scaleY, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
            return sr;
        }
    }
}
