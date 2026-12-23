#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using LimboTales.Core.Combat;
using LimboTales.Core.Data;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using LimboTales.Data;
using LimboTales.Presentation.Common;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace LimboTales.Presentation.Battle
{
    public sealed class BattleDirector : MonoBehaviour
    {
        [Header("Scene & Data References")]
        [SerializeField] private PrototypeDataAsset? dataAsset;
        [SerializeField] private BattleStage? stage;
        [SerializeField] private BattleCameraRig? cameraRig;
        [SerializeField] private BattlePrototypeHud? hud;
        [SerializeField] private PixelUnitView? unitViewPrefab;
        [SerializeField] private BattleAudioPlayer? audioPlayer;
        [SerializeField] private UltimateCutinUI? cutinUi;

        [Header("Prototype Encounter Settings")]
        [SerializeField] private int dungeonFloor = 5;
        [SerializeField] private float heroPrototypeStatScale = 1.6f;
        [SerializeField] private float heroMpScale = 1.4f;
        [SerializeField] private bool startInAutoBattle = true;
        [SerializeField] private int randomSeed = 1337;

        private readonly List<PixelUnitView> _heroViews = new List<PixelUnitView>();
        private readonly List<PixelUnitView> _enemyViews = new List<PixelUnitView>();
        private readonly Dictionary<string, PixelUnitView> _viewByUnitId = new Dictionary<string, PixelUnitView>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _damageByHeroId = new Dictionary<string, int>(StringComparer.Ordinal);

        private PrototypeDataBundle? _bundle;
        private CombatSimulator? _sim;
        private Coroutine? _battleLoopCoroutine;
        private SkillDef? _queuedManualSkill;

        private bool _autoBattleEnabled = true;
        private float _speedMultiplier = 1f;
        private int _selectedEnemyIndex;
        private int _nextEventIndex;
        private bool _waitingForPlayerInput;
        private BattleDiegeticOverlayUI? _diegeticOverlay;
        private PostBattleCasualtyReport? _lastCasualtyReport;

        public CombatSimulator? Simulator => _sim;
        public BattleDiegeticOverlayUI? DiegeticOverlay => _diegeticOverlay;
        public bool AutoBattleEnabled => _autoBattleEnabled;
        public float SpeedMultiplier => _speedMultiplier;
        public int SelectedEnemyIndex => _selectedEnemyIndex;
        public bool IsWaitingForPlayerInput => _waitingForPlayerInput;
        public IReadOnlyList<PixelUnitView> HeroViews => _heroViews;
        public IReadOnlyList<PixelUnitView> EnemyViews => _enemyViews;
        public BattleAudioPlayer? AudioPlayer => audioPlayer;
        public UltimateCutinUI? CutinUi => cutinUi;
        public IReadOnlyDictionary<string, int> DamageByHeroId => _damageByHeroId;

        private void Start()
        {
            _autoBattleEnabled = startInAutoBattle;
            GraphicsQualityController.Apply(BattleSessionBridge.LowPowerGraphicsMode);
            StartNewBattle();
        }

        public void ConfigureSceneReferences(
            PrototypeDataAsset asset,
            BattleStage battleStage,
            BattleCameraRig camRig,
            BattlePrototypeHud battleHud,
            PixelUnitView? prefab = null,
            BattleAudioPlayer? audio = null,
            UltimateCutinUI? cutin = null)
        {
            dataAsset = asset;
            stage = battleStage;
            cameraRig = camRig;
            hud = battleHud;
            unitViewPrefab = prefab;
            if (audio != null) audioPlayer = audio;
            if (cutin != null) cutinUi = cutin;
        }

        public void StartNewBattle()
        {
            if (dataAsset == null || stage == null)
            {
                Debug.LogError("[BattleDirector] Missing PrototypeDataAsset or BattleStage reference.");
                return;
            }

            if (_battleLoopCoroutine != null)
            {
                StopCoroutine(_battleLoopCoroutine);
                _battleLoopCoroutine = null;
            }

            ClearSpawnedViews();
            _damageByHeroId.Clear();

            _bundle = dataAsset.LoadCoreBundle();
            bool hasBridge = BattleSessionBridge.HasPendingBattle;
            var pending = BattleSessionBridge.PendingEncounter;
            var run = BattleSessionBridge.ActiveRun;
            int activeFloor = hasBridge && pending != null ? pending.Floor : dungeonFloor;

            _sim = new CombatSimulator(
                new ComboResolver(_bundle.Combos),
                new FeverSystem(_bundle.FeverConfig),
                new SmartBattleAI(),
                new CombatConfig
                {
                    DungeonFloor = activeFloor,
                    DrConstant = CombatSimulator.GetFloorDefenseConstantK(activeFloor),
                    BasicAttackMpGain = 8,
                    BossCanChargeSolo = false,
                    AllowMidBattlePhase2Enrage = false,
                    IsOvercharged = hasBridge && pending != null && pending.IsOverchargedBoss,
                    UseFifoFeverQueue = true,
                    EnableCanonicalBossIntercept = true,
                    EnableEnemyStatusCombos = true,
                    EnableCanonicalBattleProcs = true,
                    CurrentWeekNumber = 1
                },
                new SeededRandomProvider(randomSeed));

            var heroes = hasBridge && run != null
                ? CloneRunPartyForBattle(run)
                : (BattleSessionBridge.ActiveSquad != null
                    ? BattleSessionBridge.ActiveSquad.BuildCombatParty(BattleSessionBridge.ActiveGraveyard)
                    : BuildPrototypeHeroes(_bundle));
            foreach (var h in heroes)
            {
                _damageByHeroId[h.Id] = 0;
            }
            var enemies = hasBridge && pending != null
                ? BuildEncounterFromBridge(_bundle, pending)
                : BuildBossEncounter(_bundle);

            _sim.StartBattle(heroes, enemies);
            _nextEventIndex = 0;
            _selectedEnemyIndex = 0;
            _queuedManualSkill = null;
            _waitingForPlayerInput = false;
            _lastCasualtyReport = null;

            SpawnUnitViews(_sim.Heroes, _sim.Enemies);

            if (hud != null)
            {
                hud.BindDirector(this);
                EnsureDiegeticOverlayMounted();
            }
            if (cutinUi != null)
            {
                cutinUi.ResetBattleHistory();
                cutinUi.HideImmediate();
            }
            if (audioPlayer != null)
            {
                audioPlayer.BindData(dataAsset);
                audioPlayer.PlayBgm(hasBridge && pending != null && pending.IsBoss && dataAsset.bossEnrageBgm != null
                    ? dataAsset.bossEnrageBgm
                    : dataAsset.battleBgm);
            }

            var floorBg = dataAsset.GetFloorBackground(activeFloor);
            if (floorBg != null) stage.SetBackgroundSprite(floorBg);
            stage.ApplyFloorAtmosphere(activeFloor);
            stage.SetBossState(false, false);

            // Consume initial BattleStarted/RoundStarted/TurnStarted events
            _nextEventIndex = _sim.Events.Count;
            SyncAllViewsAndHud();

            // Show 1.5s boss intro video/poster overlay for boss encounters in live interactive play
            if (hasBridge && pending != null && pending.IsBoss && _diegeticOverlay != null && !Application.isBatchMode)
            {
                string bossName = enemies.Count > 0 ? enemies[enemies.Count - 1].Name : "어비스 보스";
                _diegeticOverlay.ShowBossIntro(activeFloor, bossName, dataAsset, 1.5f);
            }

            _battleLoopCoroutine = StartCoroutine(RunBattleLoopCoroutine());
        }

        public void OnResultPrimaryButtonClicked()
        {
            audioPlayer?.PlaySfx("click", 0.7f);
            if (!string.IsNullOrEmpty(BattleSessionBridge.ReturnSceneName))
            {
                string targetScene = BattleSessionBridge.ReturnSceneName!;
                BattleSessionBridge.PendingEncounter = null;
                SceneManager.LoadScene(targetScene);
                return;
            }
            RestartBattle();
        }

        public void RestartBattle()
        {
            audioPlayer?.PlaySfx("click", 0.7f);
            randomSeed = unchecked(randomSeed + 17);
            StartNewBattle();
        }

        public void ToggleAutoBattle()
        {
            audioPlayer?.PlaySfx("click", 0.7f);
            _autoBattleEnabled = !_autoBattleEnabled;
            SyncAllViewsAndHud();
        }

        public void CycleSpeed()
        {
            audioPlayer?.PlaySfx("click", 0.7f);
            _speedMultiplier = _speedMultiplier < 1.5f ? 2f : (_speedMultiplier < 2.5f ? 3f : 1f);
            SyncAllViewsAndHud();
        }

        public void ToggleMute()
        {
            if (audioPlayer != null)
            {
                bool muted = audioPlayer.ToggleMute();
                if (!muted)
                {
                    audioPlayer.PlaySfx("click", 0.7f);
                }
            }
            SyncAllViewsAndHud();
        }

        public void TryFlee()
        {
            if (_sim == null || _sim.Outcome != BattleOutcome.Ongoing) return;
            if (_sim.Config.IsOvercharged)
            {
                audioPlayer?.PlaySfx("click", 0.5f);
                hud?.ShowBanner("과충전 보스전에서는 도주할 수 없습니다!", new Color(0.95f, 0.35f, 0.45f, 1f), 1.2f);
                return;
            }

            int startIdx = _sim.Events.Count;
            bool fled = _sim.TryFleeBattle();
            audioPlayer?.PlaySfx(fled ? "click" : "charge", 0.8f);
            hud?.ShowBanner(fled ? "전투 이탈 성공!" : "도주 실패! 적 즉시 반격!", fled ? new Color(1f, 0.80f, 0.25f, 1f) : new Color(1f, 0.35f, 0.38f, 1f), 1.3f);
            StartCoroutine(PlayEventSliceCoroutine(startIdx, _sim.Events.Count));
            if (fled && BattleSessionBridge.HasPendingBattle && BattleSessionBridge.ActiveSimulator != null)
            {
                BattleSessionBridge.LastBattleSummary = BattleSessionBridge.ActiveSimulator.ApplyBattleResult(_sim.Outcome, _sim.Heroes);
            }
            SyncAllViewsAndHud();
        }

        private void EnsureDiegeticOverlayMounted()
        {
            if (hud == null) return;
            if (_diegeticOverlay != null) return;
            var canvas = hud.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var existing = canvas.GetComponentInChildren<BattleDiegeticOverlayUI>(true);
            _diegeticOverlay = existing != null
                ? existing
                : BattleDiegeticOverlayUI.BuildRuntimeUI(canvas.transform, hud.KoreanFont, TryFlee);
        }

        public void ForceBossChargingPreviewForTest(bool overcharged = true)
        {
            if (_sim == null) return;
            _sim.Config.IsOvercharged = overcharged;
            var target = _sim.Enemies.Count > 0 ? _sim.Enemies[_sim.Enemies.Count - 1] : null;
            if (target != null)
            {
                target.IsEnraged = overcharged;
                target.Charging = new ChargingState
                {
                    SkillName = "파멸의 공허 폭풍",
                    MaxBreakDmg = 320,
                    RemainingBreakDmg = 210,
                    OriginalLuck = target.BaseLuck
                };
            }
            SyncAllViewsAndHud();
        }

        public void ForceDeathsDoorPreviewForTest(int countdown = 3)
        {
            if (_sim == null || _sim.Heroes.Count == 0) return;
            var h = _sim.Heroes[0];
            h.CurrentHp = 0;
            h.DeathCountdown = Mathf.Clamp(countdown, 1, 3);
            h.WasInDeathsDoor = true;
            h.IsDead = true;
            SyncAllViewsAndHud();
        }

        public void ForceFeverFullPreviewForTest()
        {
            if (_sim == null) return;
            _sim.Fever.Clear();
            _sim.Fever.AddBadgeFifo(FeverBadgeType.Guard);
            _sim.Fever.AddBadgeFifo(FeverBadgeType.Guard);
            _sim.Fever.AddBadgeFifo(FeverBadgeType.Guard);
            _sim.Fever.AddBadgeFifo(FeverBadgeType.Guard);
            _sim.Fever.AddBadgeFifo(FeverBadgeType.Crit);
            var evicted = _sim.Fever.AddBadgeFifo(FeverBadgeType.Heal);
            if (evicted.HasValue) _diegeticOverlay?.TriggerFifoEjectAnimation(evicted.Value);
            if (_sim.Heroes.Count > 1)
            {
                StatusEffectHelper.ApplyStatusEffect(_sim.Heroes[1].StatusEffects, new StatusEffectState
                {
                    Type = StatusEffectType.Bleed,
                    TurnsLeft = 2,
                    TotalTurns = 2,
                    Magnitude = 0.07,
                    Source = "미리보기"
                });
            }
            SyncAllViewsAndHud();
        }

        public void ForceComboPreviewForTest()
        {
            if (_sim == null) return;
            for (int i = 0; i < _sim.Enemies.Count; i++)
            {
                if (_sim.Enemies[i].IsAlive)
                {
                    StatusEffectHelper.ApplyStatusEffect(_sim.Enemies[i].StatusEffects, new StatusEffectState
                    {
                        Type = StatusEffectType.Freeze,
                        TurnsLeft = 2,
                        TotalTurns = 2,
                        Magnitude = 0.04,
                        Source = "미리보기"
                    });
                    StatusEffectHelper.ApplyStatusEffect(_sim.Enemies[i].StatusEffects, new StatusEffectState
                    {
                        Type = StatusEffectType.Bleed,
                        TurnsLeft = 2,
                        TotalTurns = 2,
                        Magnitude = 0.07,
                        Source = "미리보기"
                    });
                    _selectedEnemyIndex = i;
                    break;
                }
            }
            if (_sim.Heroes.Count > 0)
            {
                _sim.Heroes[0].EquippedWeaponType = WeaponType.Sword;
                _sim.Heroes[0].WeaponEnhanceLevel = 7;
            }
            SyncAllViewsAndHud();
        }

        public void SelectEnemyTarget(int enemyIndex)
        {
            if (_sim == null || enemyIndex < 0 || enemyIndex >= _sim.Enemies.Count) return;
            if (!_sim.Enemies[enemyIndex].IsAlive) return;
            audioPlayer?.PlaySfx("click", 0.6f);
            _selectedEnemyIndex = enemyIndex;
            SyncAllViewsAndHud();
        }

        public void TrySubmitManualHeroSkill(SkillDef skill)
        {
            if (!_waitingForPlayerInput || _sim == null) return;
            var actor = _sim.GetCurrentActor();
            if (actor == null || actor.Side != UnitSide.Hero) return;

            int mpCost = _sim.GetEffectiveManaCost(actor, skill);
            if (!skill.IsBasicAttack && (actor.CurrentMp < mpCost || actor.GetCooldown(skill.Id) > 0))
            {
                return;
            }

            audioPlayer?.PlaySfx("click", 0.7f);
            _queuedManualSkill = skill;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.aKey.wasPressedThisFrame) ToggleAutoBattle();
            else if (kb.sKey.wasPressedThisFrame) CycleSpeed();
            else if (kb.mKey.wasPressedThisFrame) ToggleMute();
            else if (kb.rKey.wasPressedThisFrame) RestartBattle();

            if (_waitingForPlayerInput && _sim != null)
            {
                var actor = _sim.GetCurrentActor();
                if (actor != null && actor.Side == UnitSide.Hero)
                {
                    if (kb.digit1Key.wasPressedThisFrame) TrySubmitManualHeroSkill(SkillDef.CreateBasicAttack());
                    else if (kb.digit2Key.wasPressedThisFrame && actor.Skills.Count > 0) TrySubmitManualHeroSkill(actor.Skills[0]);
                    else if (kb.digit3Key.wasPressedThisFrame && actor.Skills.Count > 1) TrySubmitManualHeroSkill(actor.Skills[1]);
                    else if (kb.digit4Key.wasPressedThisFrame && actor.SpecialSkill != null) TrySubmitManualHeroSkill(actor.SpecialSkill);
                }
            }
        }

        private IEnumerator RunBattleLoopCoroutine()
        {
            if (_sim == null) yield break;

            yield return new WaitForSeconds(0.35f / _speedMultiplier);

            while (_sim.Outcome == BattleOutcome.Ongoing)
            {
                EnsureValidSelectedEnemy();
                SyncAllViewsAndHud();

                var actor = _sim.GetCurrentActor();
                if (actor == null) break;

                if (_sim.IsCurrentTurnSkipped)
                {
                    if (_viewByUnitId.TryGetValue(actor.Id, out var skippedView))
                    {
                        SpawnPopup(skippedView.ImpactPoint + Vector3.up * 0.25f, "행동 불가!", new Color(0.75f, 0.85f, 1f, 1f), 2.3f);
                    }
                    yield return new WaitForSeconds(0.35f / _speedMultiplier);

                    int startIdx = _sim.Events.Count;
                    _sim.AdvanceIfTurnSkipped();
                    yield return PlayEventSliceCoroutine(startIdx, _sim.Events.Count);
                    continue;
                }

                if (actor.Side == UnitSide.Hero && !_autoBattleEnabled)
                {
                    _waitingForPlayerInput = true;
                    _queuedManualSkill = null;
                    SyncAllViewsAndHud();

                    while (_waitingForPlayerInput && _queuedManualSkill == null && !_autoBattleEnabled && _sim.Outcome == BattleOutcome.Ongoing)
                    {
                        yield return null;
                    }

                    _waitingForPlayerInput = false;
                    if (_sim.Outcome != BattleOutcome.Ongoing) break;

                    int startIdx = _sim.Events.Count;
                    if (_autoBattleEnabled && _queuedManualSkill == null)
                    {
                        _sim.ExecuteCurrentTurnWithAI();
                    }
                    else if (_queuedManualSkill != null)
                    {
                        _sim.ExecuteHeroAction(actor, _queuedManualSkill, _selectedEnemyIndex);
                    }
                    _queuedManualSkill = null;
                    yield return PlayEventSliceCoroutine(startIdx, _sim.Events.Count);
                }
                else
                {
                    yield return new WaitForSeconds(0.26f / _speedMultiplier);
                    int startIdx = _sim.Events.Count;
                    _sim.ExecuteCurrentTurnWithAI();
                    yield return PlayEventSliceCoroutine(startIdx, _sim.Events.Count);
                }
            }

            if (_sim.Outcome == BattleOutcome.Victory)
            {
                audioPlayer?.PlaySfx("victory");
                LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Success);
            }
            else if (_sim.Outcome == BattleOutcome.Defeat)
            {
                audioPlayer?.PlaySfx("defeat");
                LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Warning);
            }

            if (BattleSessionBridge.HasPendingBattle && BattleSessionBridge.ActiveSimulator != null)
            {
                BattleSessionBridge.LastBattleSummary = BattleSessionBridge.ActiveSimulator.ApplyBattleResult(_sim.Outcome, _sim.Heroes);
            }
            if (BattleSessionBridge.ActiveSquad != null && BattleSessionBridge.ActiveGraveyard != null)
            {
                _lastCasualtyReport = DeathDoorResolutionService.ResolvePostBattle(
                    _sim.Heroes,
                    _sim.Config.DungeonFloor,
                    BattleSessionBridge.ActiveSquad,
                    BattleSessionBridge.ActiveGraveyard,
                    new SeededRandomProvider(randomSeed),
                    BattleSessionBridge.ActiveBonds);
            }

            SyncAllViewsAndHud();
            _battleLoopCoroutine = null;
        }

        private IEnumerator PlayEventSliceCoroutine(int startIndex, int endIndex)
        {
            if (_sim == null || startIndex >= endIndex) yield break;

            // Extract main SkillExecuted actor & primary target so we animate the lunge + impact cleanly
            CombatEvent? skillEvt = null;
            CombatEvent? feverEvt = null;
            bool badgeAdded = false;
            var hitEvents = new List<CombatEvent>();
            var postEvents = new List<CombatEvent>();

            for (int i = startIndex; i < endIndex; i++)
            {
                var ev = _sim.Events[i];
                switch (ev.Type)
                {
                    case CombatEventType.FeverTriggered:
                        feverEvt = ev;
                        break;
                    case CombatEventType.FeverBadgeAdded:
                        badgeAdded = true;
                        if (ev.SecondaryValue > 0 && _diegeticOverlay != null)
                        {
                            var evictedBadge = (FeverBadgeType)(ev.SecondaryValue - 1);
                            _diegeticOverlay.TriggerFifoEjectAnimation(evictedBadge);
                        }
                        break;
                    case CombatEventType.SkillExecuted:
                        skillEvt = ev;
                        break;
                    case CombatEventType.DamageDealt:
                    case CombatEventType.HealApplied:
                    case CombatEventType.ShieldApplied:
                    case CombatEventType.ActionMissed:
                    case CombatEventType.ActionEvaded:
                    case CombatEventType.ComboDetonated:
                    case CombatEventType.EnemyComboDetonated:
                    case CombatEventType.AssistTriggered:
                    case CombatEventType.StatusApplied:
                        hitEvents.Add(ev);
                        break;
                    default:
                        postEvents.Add(ev);
                        break;
                }
            }

            if (badgeAdded)
            {
                audioPlayer?.PlaySfx("fever_badge", 0.85f);
            }

            if (feverEvt != null)
            {
                audioPlayer?.PlaySfx("fever_burst");
                LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Heavy);
                if (hud != null)
                {
                    hud.ShowBanner(SanitizeBannerText(feverEvt.Message), new Color(1f, 0.85f, 0.25f, 1f), 1.4f);
                }
                if (cutinUi != null && dataAsset != null)
                {
                    var leadHero = _sim.GetCurrentActor();
                    if (leadHero == null || leadHero.Side != UnitSide.Hero)
                    {
                        leadHero = _sim.Heroes.Count > 0 ? _sim.Heroes[0] : null;
                    }
                    var visual = leadHero != null ? dataAsset.FindUnitVisual(leadHero.SourceDefId) : null;
                    yield return cutinUi.PlayCutinCoroutine(
                        "fever_r" + _sim.CurrentRound,
                        visual?.portrait,
                        dataAsset.cutinSpeedlinesSprite,
                        "PARTY FEVER BURST",
                        SanitizeBannerText(feverEvt.Message),
                        new Color(1f, 0.85f, 0.25f, 1f),
                        _speedMultiplier);
                }
                cameraRig?.PlayImpactFeedback(new Vector3(0f, -0.8f, 0f), 0.14f, 0.07f, true, _speedMultiplier);
                stage?.TriggerPentagramSurge(new Color(1f, 0.85f, 0.25f, 1f), 0.70f);
                yield return new WaitForSeconds(0.24f / _speedMultiplier);
            }

            if (skillEvt != null && _viewByUnitId.TryGetValue(skillEvt.ActorId, out var actorView))
            {
                var usedSkill = FindSkillById(actorView.UnitState, skillEvt.SkillId);
                if (actorView.UnitState != null && actorView.UnitState.Side == UnitSide.Hero &&
                    usedSkill != null && usedSkill.IsSpecial && cutinUi != null && dataAsset != null)
                {
                    var visual = dataAsset.FindUnitVisual(actorView.UnitState.SourceDefId);
                    Color accent = visual != null ? visual.themeColor : new Color(0.45f, 0.86f, 1f, 1f);
                    stage?.TriggerPentagramSurge(accent, 0.65f);
                    yield return cutinUi.PlayCutinCoroutine(
                        "ult_" + actorView.UnitState.Id,
                        visual?.portrait,
                        dataAsset.cutinSpeedlinesSprite,
                        $"[{actorView.UnitState.Name}] 궁극기 발동",
                        usedSkill.Name,
                        accent,
                        _speedMultiplier);
                }

                if (usedSkill != null && !usedSkill.IsBasicAttack)
                {
                    Color skillColor = GetSkillThemeColor(usedSkill);
                    actorView.TriggerHitFlash(skillColor, 0.14f, false, _speedMultiplier);
                    SpawnPopup(actorView.ImpactPoint + Vector3.up * 0.55f, usedSkill.Name, skillColor, 1.65f, 1.05f);
                }

                Vector3 targetPos = ResolvePrimaryImpactPosition(actorView, hitEvents);
                bool isRanged = IsRangedSkill(actorView.UnitState, skillEvt.SkillId);
                bool impactPlayed = false;
                bool hasCustomVfx = usedSkill != null && !usedSkill.IsBasicAttack && dataAsset != null;

                yield return actorView.PlayAttackLungeCoroutine(targetPos, isRanged, _speedMultiplier, () =>
                {
                    impactPlayed = true;
                    PlaySkillSfx(actorView.UnitState, skillEvt.SkillId);
                    if (hasCustomVfx)
                    {
                        StartCoroutine(PlaySkillCastChoreographyCoroutine(actorView, usedSkill!, hitEvents));
                    }
                    ApplyHitEventsVisuals(hitEvents, skillEvt.ActorId, hasCustomVfx);
                });

                if (!impactPlayed)
                {
                    PlaySkillSfx(actorView.UnitState, skillEvt.SkillId);
                    if (hasCustomVfx)
                    {
                        yield return PlaySkillCastChoreographyCoroutine(actorView, usedSkill!, hitEvents);
                    }
                    ApplyHitEventsVisuals(hitEvents, skillEvt.ActorId, hasCustomVfx);
                }
                else if (hasCustomVfx)
                {
                    yield return new WaitForSeconds(0.18f / Mathf.Max(1f, _speedMultiplier));
                }
            }
            else
            {
                ApplyHitEventsVisuals(hitEvents, skillEvt != null ? skillEvt.ActorId : string.Empty, false);
            }

            // Play post events (boss charging, break, phase 2 enrage, status ticks, death)
            for (int i = 0; i < postEvents.Count; i++)
            {
                var ev = postEvents[i];
                switch (ev.Type)
                {
                    case CombatEventType.BossChargingStarted:
                        audioPlayer?.PlaySfx("charge");
                        LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Warning);
                        hud?.ShowBanner("경고! 공허의 침식자 차징 개시!", new Color(1f, 0.35f, 0.38f, 1f), 1.35f);
                        if (_viewByUnitId.TryGetValue(ev.ActorId, out var chView))
                        {
                            chView.TriggerHitFlash(new Color(0.88f, 0.25f, 0.95f, 1f), 0.22f, false, _speedMultiplier);
                            SpawnPopup(chView.ImpactPoint + Vector3.up * 0.45f, "차징!", new Color(1f, 0.45f, 0.55f, 1f), 2.05f, 1.08f);
                        }
                        break;

                    case CombatEventType.BossChargingBroken:
                        audioPlayer?.PlaySfx("shield_break");
                        LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Heavy);
                        hud?.ShowBanner("차징 붕괴! 보스 1턴 그로기!", new Color(1f, 0.85f, 0.20f, 1f), 1.45f);
                        if (_viewByUnitId.TryGetValue(ev.TargetId, out var brView))
                        {
                            brView.TriggerHitFlash(Color.white, 0.25f, true, _speedMultiplier);
                            SpawnVfx(brView.ImpactPoint, new Color(1f, 0.82f, 0.20f, 1f), 1.45f);
                            MultiLayerImpactVfx.Spawn(dataAsset, brView.ImpactPoint, new Color(1f, 0.86f, 0.22f, 1f), 1.45f, true, _speedMultiplier);
                            stage?.TriggerPentagramSurge(new Color(1f, 0.88f, 0.25f, 1f), 0.75f);
                            SpawnPopup(brView.ImpactPoint + Vector3.up * 0.75f, "BREAK!", new Color(1f, 0.88f, 0.22f, 1f), 2.35f, 1.15f);
                            cameraRig?.PlayBreakSlowMotion(brView.ImpactPoint, _speedMultiplier);
                        }
                        break;

                    case CombatEventType.BossPhase2Enraged:
                        audioPlayer?.PlaySfx("dark_magic");
                        LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Warning);
                        if (dataAsset != null && dataAsset.bossEnrageBgm != null)
                        {
                            audioPlayer?.PlayBgm(dataAsset.bossEnrageBgm);
                        }
                        hud?.ShowBanner("2페이즈 광폭화! 능력치 폭증!", new Color(1f, 0.22f, 0.48f, 1f), 1.50f);
                        if (cutinUi != null && dataAsset != null)
                        {
                            var bossVis = dataAsset.FindUnitVisual("monster_void_overlord");
                            yield return cutinUi.PlayCutinCoroutine(
                                "boss_phase2",
                                bossVis?.portrait,
                                dataAsset.cutinSpeedlinesSprite,
                                "BOSS PHASE 2 ENRAGE",
                                "공허의 침식자 · 각성!",
                                new Color(1f, 0.22f, 0.48f, 1f),
                                _speedMultiplier);
                        }
                        if (_viewByUnitId.TryGetValue(ev.ActorId, out var enrView))
                        {
                            enrView.TriggerHitFlash(new Color(1f, 0.16f, 0.42f, 1f), 0.28f, true, _speedMultiplier);
                            MultiLayerImpactVfx.Spawn(dataAsset, enrView.ImpactPoint, new Color(1f, 0.20f, 0.48f, 1f), 1.55f, true, _speedMultiplier);
                            stage?.TriggerPentagramSurge(new Color(1f, 0.18f, 0.45f, 1f), 0.80f);
                            SpawnPopup(enrView.ImpactPoint + Vector3.up * 0.65f, "광폭화!", new Color(1f, 0.25f, 0.52f, 1f), 2.30f, 1.15f);
                            cameraRig?.PlayImpactFeedback(enrView.ImpactPoint, 0.20f, 0.07f, true, _speedMultiplier);
                        }
                        break;

                    case CombatEventType.StatusTick:
                        if (_viewByUnitId.TryGetValue(ev.TargetId, out var dotView))
                        {
                            Color dotCol = GetStatusColor(ev.StatusType);
                            string prefix = ev.StatusType == StatusEffectType.Regen ? "+" : "-";
                            dotView.TriggerHitFlash(dotCol, 0.12f, false, _speedMultiplier);
                            SpawnPopup(dotView.ImpactPoint + Vector3.up * 0.25f, $"{prefix}{ev.Value}", dotCol, 1.75f);
                        }
                        break;

                    case CombatEventType.HeroEnteredDeathsDoor:
                        LimboTales.Presentation.Common.HapticFeedbackService.Trigger(LimboTales.Presentation.Common.HapticStyle.Warning);
                        if (_viewByUnitId.TryGetValue(ev.ActorId, out var ddView))
                        {
                            SpawnPopup(ddView.ImpactPoint + Vector3.up * 0.4f, "사경 진입!", new Color(1f, 0.28f, 0.28f, 1f), 1.95f, 1.08f);
                        }
                        break;

                    case CombatEventType.UnitDied:
                        if (_viewByUnitId.TryGetValue(ev.ActorId, out var deadView))
                        {
                            SpawnPopup(deadView.ImpactPoint + Vector3.up * 0.4f, "처치!", new Color(0.85f, 0.85f, 0.90f, 1f), 1.85f);
                        }
                        break;
                }
            }

            _nextEventIndex = endIndex;
            SyncAllViewsAndHud();
            yield return new WaitForSeconds(0.18f / _speedMultiplier);
        }

        private void ApplyHitEventsVisuals(List<CombatEvent> hitEvents, string triggeringActorId, bool customSkillVfxPlayed)
        {
            bool anyCrit = false;
            bool anyCombo = false;
            bool anyHitAudioPlayed = false;
            Vector3 mainFocus = new Vector3(0f, -0.8f, 0f);
            var stackByTarget = new Dictionary<string, int>(StringComparer.Ordinal);

            float NextStackY(string id)
            {
                if (string.IsNullOrEmpty(id)) return 0f;
                stackByTarget.TryGetValue(id, out int count);
                stackByTarget[id] = count + 1;
                return count * 0.34f;
            }

            void RecordHeroDamage(string actorId, int dmg)
            {
                if (dmg <= 0) return;
                if (!string.IsNullOrEmpty(actorId) && _damageByHeroId.ContainsKey(actorId))
                {
                    _damageByHeroId[actorId] += dmg;
                }
                else if (!string.IsNullOrEmpty(triggeringActorId) && _damageByHeroId.ContainsKey(triggeringActorId))
                {
                    _damageByHeroId[triggeringActorId] += dmg;
                }
            }

            for (int i = 0; i < hitEvents.Count; i++)
            {
                var ev = hitEvents[i];
                _viewByUnitId.TryGetValue(ev.TargetId, out var targetView);
                if (targetView != null) mainFocus = targetView.ImpactPoint;
                float yOff = NextStackY(ev.TargetId);

                switch (ev.Type)
                {
                    case CombatEventType.DamageDealt:
                        RecordHeroDamage(ev.ActorId, ev.Value);
                        if (targetView == null) break;
                        if (ev.IsCrit) anyCrit = true;

                        if (!anyHitAudioPlayed)
                        {
                            audioPlayer?.PlaySfx(ev.IsBlock ? "shield" : (ev.IsCrit ? "crit" : "slash"), 0.85f);
                            LimboTales.Presentation.Common.HapticFeedbackService.Trigger(ev.IsCrit ? LimboTales.Presentation.Common.HapticStyle.Medium : LimboTales.Presentation.Common.HapticStyle.Light);
                            anyHitAudioPlayed = true;
                        }

                        Color flashCol = ev.IsBlock
                            ? new Color(0.45f, 0.85f, 1f, 1f)
                            : Color.white;
                        targetView.TriggerHitFlash(flashCol, ev.IsCrit ? 0.15f : 0.10f, !ev.IsBlock, _speedMultiplier);
                        if (!customSkillVfxPlayed)
                        {
                            SpawnVfx(targetView.ImpactPoint, ev.IsCrit ? new Color(1f, 0.45f, 0.35f, 1f) : Color.white, ev.IsCrit ? 1.25f : 0.95f);
                        }

                        if (ev.IsBlock)
                        {
                            SpawnPopup(targetView.ImpactPoint + Vector3.up * (0.25f + yOff), $"막기 ({ev.SecondaryValue})", new Color(0.55f, 0.90f, 1f, 1f), 1.65f);
                        }
                        else if (ev.IsCrit)
                        {
                            MultiLayerImpactVfx.Spawn(dataAsset, targetView.ImpactPoint, new Color(1f, 0.42f, 0.28f, 1f), 0.85f, false, _speedMultiplier);
                            SpawnPopup(targetView.ImpactPoint + Vector3.up * (0.28f + yOff), $"-{ev.Value}!", new Color(1f, 0.28f, 0.28f, 1f), 2.20f, 1.16f);
                        }
                        else
                        {
                            SpawnPopup(targetView.ImpactPoint + Vector3.up * (0.22f + yOff), $"-{ev.Value}", Color.white, 1.85f);
                        }
                        break;

                    case CombatEventType.ComboDetonated:
                        anyCombo = true;
                        RecordHeroDamage(ev.ActorId, ev.Value);
                        audioPlayer?.PlaySfx("crit");
                        if (targetView != null)
                        {
                            Color cCol = GetComboColor(ev.ComboId);
                            var comboFrames = dataAsset != null ? dataAsset.FindComboVfx(ev.ComboId) : null;
                            stage?.TriggerPentagramSurge(cCol, 0.55f);
                            targetView.TriggerHitFlash(cCol, 0.22f, true, _speedMultiplier);
                            SpawnVfx(targetView.ImpactPoint, cCol, 1.75f, comboFrames);
                            MultiLayerImpactVfx.Spawn(dataAsset, targetView.ImpactPoint, cCol, 1.30f, true, _speedMultiplier);
                            SpawnPopup(targetView.ImpactPoint + Vector3.up * (0.45f + yOff), $"-{ev.Value} COMBO!", cCol, 2.25f, 1.18f);
                        }
                        hud?.ShowBanner(SanitizeBannerText(ev.Message), GetComboColor(ev.ComboId), 1.45f);
                        break;

                    case CombatEventType.AssistTriggered:
                        RecordHeroDamage(ev.ActorId, ev.Value);
                        if (targetView != null)
                        {
                            bool isIntercept = ev.SkillId == "boss_intercept";
                            if (isIntercept && _viewByUnitId.TryGetValue(ev.ActorId, out var intActor))
                            {
                                SpawnBeam(intActor.ImpactPoint, targetView.ImpactPoint, new Color(1f, 0.90f, 0.25f, 0.95f), 0.11f, 0.28f);
                            }
                            string label = isIntercept
                                ? $"차단 -{ev.Value}"
                                : (ev.SkillId == "enchant_proc" ? $"마력 -{ev.Value}" : $"추격 -{ev.Value}");
                            targetView.TriggerHitFlash(new Color(1f, 0.85f, 0.35f, 1f), 0.14f, true, _speedMultiplier);
                            SpawnVfx(targetView.ImpactPoint, new Color(1f, 0.82f, 0.25f, 1f), 1.15f);
                            SpawnPopup(targetView.ImpactPoint + Vector3.up * (0.35f + yOff), label, new Color(1f, 0.84f, 0.28f, 1f), 2.0f, 1.08f);
                        }
                        break;

                    case CombatEventType.EnemyComboDetonated:
                        audioPlayer?.PlaySfx("dark_magic", 0.9f);
                        if (targetView != null)
                        {
                            targetView.TriggerHitFlash(new Color(1f, 0.20f, 0.32f, 1f), 0.20f, true, _speedMultiplier);
                            SpawnPopup(targetView.ImpactPoint + Vector3.up * (0.45f + yOff), $"적 콤보 -{ev.Value}", new Color(1f, 0.28f, 0.36f, 1f), 2.1f, 1.12f);
                        }
                        hud?.ShowBanner(SanitizeBannerText(ev.Message), new Color(1f, 0.32f, 0.38f, 1f), 1.35f);
                        break;

                    case CombatEventType.HealApplied:
                        audioPlayer?.PlaySfx("heal", 0.85f);
                        if (targetView != null)
                        {
                            targetView.TriggerHitFlash(new Color(0.32f, 0.96f, 0.55f, 1f), 0.14f, false, _speedMultiplier);
                            SpawnPopup(targetView.ImpactPoint + Vector3.up * (0.25f + yOff), $"+{ev.Value}", new Color(0.34f, 0.96f, 0.54f, 1f), 1.85f);
                        }
                        break;

                    case CombatEventType.ShieldApplied:
                        audioPlayer?.PlaySfx("shield", 0.85f);
                        if (targetView != null)
                        {
                            targetView.TriggerHitFlash(new Color(0.45f, 0.88f, 1f, 1f), 0.12f, false, _speedMultiplier);
                            SpawnPopup(targetView.ImpactPoint + Vector3.up * (0.25f + yOff), $"보호막 +{ev.Value}", new Color(0.45f, 0.88f, 1f, 1f), 1.65f);
                        }
                        break;

                    case CombatEventType.ActionMissed:
                    case CombatEventType.ActionEvaded:
                        if (targetView != null)
                        {
                            SpawnPopup(targetView.ImpactPoint + Vector3.up * (0.25f + yOff), ev.Type == CombatEventType.ActionMissed ? "MISS" : "EVADE", new Color(0.75f, 0.80f, 0.90f, 1f), 1.65f);
                        }
                        break;

                    case CombatEventType.StatusApplied:
                        if (targetView != null && ev.StatusType.HasValue)
                        {
                            SpawnPopup(targetView.ImpactPoint + Vector3.up * (0.40f + yOff), GetStatusShortLabel(ev.StatusType.Value), GetStatusColor(ev.StatusType), 1.60f);
                        }
                        break;
                }
            }

            if (anyCombo)
            {
                cameraRig?.PlayImpactFeedback(mainFocus, 0.20f, 0.07f, true, _speedMultiplier);
            }
            else if (anyCrit)
            {
                cameraRig?.PlayImpactFeedback(mainFocus, 0.12f, 0.06f, true, _speedMultiplier);
            }
            else if (hitEvents.Count > 0)
            {
                cameraRig?.PlayImpactFeedback(mainFocus, 0.05f, 0f, false, _speedMultiplier);
            }
        }

        private Vector3 ResolvePrimaryImpactPosition(PixelUnitView actorView, List<CombatEvent> hitEvents)
        {
            for (int i = 0; i < hitEvents.Count; i++)
            {
                if (!string.IsNullOrEmpty(hitEvents[i].TargetId) && _viewByUnitId.TryGetValue(hitEvents[i].TargetId, out var target))
                {
                    return target.transform.position;
                }
            }
            return actorView.UnitState != null && actorView.UnitState.Side == UnitSide.Hero
                ? stage!.GetSlotPosition(UnitSide.Enemy, 0)
                : stage!.GetSlotPosition(UnitSide.Hero, 0);
        }

        private static bool IsRangedSkill(CombatUnitState? actor, string skillId)
        {
            if (actor == null) return false;
            if (actor.SourceDefId == "elementalist" || actor.SourceDefId == "monster_void_overlord") return true;
            foreach (var s in actor.GetAllCombatSkills())
            {
                if (!string.Equals(s.Id, skillId, StringComparison.OrdinalIgnoreCase)) continue;
                if (s.TargetType == TargetType.AllAllies ||
                    s.TargetType == TargetType.AllEnemies ||
                    s.TargetType == TargetType.Self ||
                    s.TargetType == TargetType.SingleAlly ||
                    s.EffectType == SkillEffectType.Heal ||
                    s.EffectType == SkillEffectType.Shield ||
                    s.EffectType == SkillEffectType.Buff ||
                    s.EffectType == SkillEffectType.BuffAtk ||
                    s.EffectType == SkillEffectType.BuffDef ||
                    s.EffectType == SkillEffectType.Debuff ||
                    s.EffectType == SkillEffectType.Drain ||
                    s.Vfx == "bullet" ||
                    s.Vfx == "lightning_aoe" ||
                    s.Vfx == "blizzard_storm" ||
                    s.Vfx == "toxic_eruption_aoe" ||
                    s.Vfx == "dark_curse_aoe" ||
                    s.Vfx == "blood_bleed_aoe" ||
                    s.Vfx == "slash_aoe" ||
                    s.Vfx == "meteor_strike")
                {
                    return true;
                }
            }
            return false;
        }

        private void SpawnPopup(Vector3 worldPos, string text, Color color, float fontSize = 1.85f, float scaleBoost = 1f)
        {
            var clampedPos = new Vector3(
                Mathf.Clamp(worldPos.x, -3.15f, 3.15f),
                Mathf.Clamp(worldPos.y, -2.6f, 5.2f),
                worldPos.z);
            var go = new GameObject("FloatingPopup");
            go.transform.position = clampedPos;
            var popup = go.AddComponent<FloatingPopupView>();
            popup.Show(text, color, fontSize, 0.85f / Mathf.Max(1f, _speedMultiplier), scaleBoost);
        }

        private void SpawnVfx(Vector3 worldPos, Color tint, float scale = 1f, Sprite[]? overrideFrames = null)
        {
            if (dataAsset == null) return;
            var frames = (overrideFrames != null && overrideFrames.Length > 0)
                ? overrideFrames
                : dataAsset.slashVfxFrames;
            if (frames == null || frames.Length == 0) return;

            var go = new GameObject(overrideFrames != null && overrideFrames.Length > 0 ? "SkillVfx" : "SlashVfx");
            go.transform.position = worldPos;
            var burst = go.AddComponent<PixelVfxBurst>();
            burst.Play(frames, tint, scale, _speedMultiplier);
        }

        private SkillProjectileVfx SpawnProjectile(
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
            var go = new GameObject("SkillProjectileVfx");
            var proj = go.AddComponent<SkillProjectileVfx>();
            proj.Launch(frames, startPos, endPos, tint, scale, duration / Mathf.Max(1f, _speedMultiplier), arcHeight, rotateAlongVelocity, onArrive);
            return proj;
        }

        private void SpawnBeam(Vector3 startPos, Vector3 endPos, Color tint, float thickness, float duration)
        {
            if (dataAsset == null || dataAsset.whitePixelSprite == null) return;
            var go = new GameObject("SkillBeamVfx");
            var beam = go.AddComponent<SkillProjectileVfx>();
            beam.PlayBeam(dataAsset.whitePixelSprite, startPos, endPos, tint, thickness, duration / Mathf.Max(1f, _speedMultiplier));
        }

        private List<PixelUnitView> CollectTargetViews(PixelUnitView actorView, SkillDef skill, List<CombatEvent> hitEvents)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<PixelUnitView>();
            for (int i = 0; i < hitEvents.Count; i++)
            {
                string tid = hitEvents[i].TargetId;
                if (!string.IsNullOrEmpty(tid) && seen.Add(tid) && _viewByUnitId.TryGetValue(tid, out var tv) && tv != null)
                {
                    result.Add(tv);
                }
            }

            if (result.Count == 0 && actorView.UnitState != null)
            {
                bool targetHeroes = actorView.UnitState.Side == UnitSide.Hero ? skill.IsFriendlyTargeting : !skill.IsFriendlyTargeting;
                var pool = targetHeroes ? _heroViews : _enemyViews;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (pool[i] != null && pool[i].UnitState != null && pool[i].UnitState!.IsAlive)
                    {
                        result.Add(pool[i]);
                        if (skill.TargetType != TargetType.AllEnemies && skill.TargetType != TargetType.AllAllies)
                            break;
                    }
                }
            }
            return result;
        }

        private IEnumerator PlaySkillCastChoreographyCoroutine(PixelUnitView actorView, SkillDef skill, List<CombatEvent> hitEvents)
        {
            if (dataAsset == null) yield break;

            var targets = CollectTargetViews(actorView, skill, hitEvents);
            if (targets.Count == 0) yield break;

            string id = skill.Id;
            string vfx = skill.Vfx ?? string.Empty;

            Sprite[]? smiteFrames = dataAsset.FindSkillVfx("divine_smite");
            Sprite[]? shieldFrames = dataAsset.FindSkillVfx("holy_shield");
            Sprite[]? healFrames = dataAsset.FindSkillVfx("holy_heal");
            Sprite[]? darkSlashFrames = dataAsset.FindSkillVfx("dark_slash");
            Sprite[]? lightningFrames = dataAsset.FindSkillVfx("lightning");
            Sprite[]? blizzardFrames = dataAsset.FindSkillVfx("blizzard");
            Sprite[]? bloodClawFrames = dataAsset.FindSkillVfx("blood_claw");
            Sprite[]? meteorFrames = dataAsset.FindSkillVfx("meteor_orb");
            Sprite[]? venomFrames = dataAsset.FindComboVfx("catalytic_venom");
            Sprite[]? shatterFrames = dataAsset.FindComboVfx("shatter");
            Sprite[]? stanceFrames = dataAsset.FindComboVfx("stance_collapse");

            if (id == "paladin_judgment" || vfx == "divine_smite")
            {
                foreach (var tv in targets)
                {
                    Vector3 impact = tv.ImpactPoint;
                    SpawnProjectile(smiteFrames, impact + Vector3.up * 2.1f, impact, new Color(1f, 0.92f, 0.45f, 1f), 1.45f, 0.16f, 0f, false,
                        () => SpawnVfx(impact, new Color(1f, 0.88f, 0.35f, 1f), 1.55f, smiteFrames));
                }
                yield return new WaitForSeconds(0.16f / Mathf.Max(1f, _speedMultiplier));
            }
            else if (id == "paladin_aegis" || id == "망령의_방벽" || vfx == "divine_smite_aoe" || vfx == "shield")
            {
                Color shieldTint = id == "망령의_방벽" ? new Color(0.76f, 0.45f, 1f, 1f) : new Color(0.45f, 0.92f, 1f, 1f);
                foreach (var tv in targets)
                {
                    SpawnVfx(tv.ImpactPoint, shieldTint, 1.45f, shieldFrames);
                }
            }
            else if (id == "paladin_sanctuary" || vfx == "holy_heal_aoe")
            {
                foreach (var tv in targets)
                {
                    SpawnVfx(tv.ImpactPoint, new Color(0.45f, 1f, 0.72f, 1f), 1.60f, healFrames);
                }
            }
            else if (id == "assassin_poison" || vfx == "toxic_eruption_aoe")
            {
                Vector3 origin = actorView.ImpactPoint;
                foreach (var tv in targets)
                {
                    Vector3 impact = tv.ImpactPoint;
                    SpawnProjectile(meteorFrames, origin, impact, new Color(0.55f, 1f, 0.32f, 1f), 0.75f, 0.18f, 0.65f, false,
                        () => SpawnVfx(impact, new Color(0.42f, 0.96f, 0.42f, 1f), 1.45f, venomFrames));
                }
                yield return new WaitForSeconds(0.18f / Mathf.Max(1f, _speedMultiplier));
            }
            else if (id == "assassin_execution")
            {
                foreach (var tv in targets)
                {
                    SpawnVfx(tv.ImpactPoint, new Color(1f, 0.22f, 0.34f, 1f), 1.75f, bloodClawFrames);
                }
                cameraRig?.PlayImpactFeedback(targets[0].ImpactPoint, 0.16f, 0.06f, true, _speedMultiplier);
            }
            else if (id == "assassin_strike" || id == "암흑의_일도양단" || id == "그림자_기습" || vfx == "dark_curse")
            {
                foreach (var tv in targets)
                {
                    SpawnVfx(tv.ImpactPoint, new Color(0.78f, 0.38f, 1f, 1f), 1.45f, darkSlashFrames);
                }
            }
            else if (id == "elem_chain_lightning" || vfx == "lightning_aoe")
            {
                Vector3 prevPos = actorView.ImpactPoint;
                for (int i = 0; i < targets.Count; i++)
                {
                    Vector3 cur = targets[i].ImpactPoint;
                    SpawnBeam(prevPos, cur, new Color(0.42f, 0.94f, 1f, 0.95f), 0.09f, 0.24f);
                    SpawnVfx(cur + Vector3.up * 0.25f, new Color(0.55f, 0.95f, 1f, 1f), 1.55f, lightningFrames);
                    prevPos = cur;
                    if (i + 1 < targets.Count)
                    {
                        yield return new WaitForSeconds(0.06f / Mathf.Max(1f, _speedMultiplier));
                    }
                }
            }
            else if (id == "elem_blizzard" || vfx == "blizzard_storm")
            {
                foreach (var tv in targets)
                {
                    Vector3 impact = tv.ImpactPoint;
                    Vector3 start = impact + new Vector3(-1.4f, 2.2f, 0f);
                    SpawnProjectile(blizzardFrames, start, impact, new Color(0.68f, 0.94f, 1f, 1f), 1.15f, 0.18f, 0f, false,
                        () => SpawnVfx(impact, new Color(0.52f, 0.88f, 1f, 1f), 1.50f, blizzardFrames));
                }
                yield return new WaitForSeconds(0.18f / Mathf.Max(1f, _speedMultiplier));
            }
            else if (id == "elem_supernova" || vfx == "meteor_strike")
            {
                Vector3 center = Vector3.zero;
                for (int i = 0; i < targets.Count; i++) center += targets[i].ImpactPoint;
                center /= targets.Count;

                bool burstDone = false;
                SpawnProjectile(meteorFrames, center + new Vector3(-1.8f, 2.8f, 0f), center, new Color(1f, 0.56f, 0.22f, 1f), 1.85f, 0.22f, 0f, false, () =>
                {
                    burstDone = true;
                    foreach (var tv in targets)
                    {
                        SpawnVfx(tv.ImpactPoint, new Color(1f, 0.45f, 0.20f, 1f), 1.75f, meteorFrames);
                        if (shatterFrames != null && shatterFrames.Length > 0)
                        {
                            SpawnVfx(tv.ImpactPoint, new Color(0.55f, 0.88f, 1f, 0.85f), 1.35f, shatterFrames);
                        }
                    }
                    cameraRig?.PlayImpactFeedback(center, 0.22f, 0.065f, true, _speedMultiplier);
                });
                yield return new WaitForSeconds(0.24f / Mathf.Max(1f, _speedMultiplier));
                if (!burstDone)
                {
                    foreach (var tv in targets) SpawnVfx(tv.ImpactPoint, new Color(1f, 0.45f, 0.20f, 1f), 1.75f, meteorFrames);
                }
            }
            else if (id == "공포의_사자후" || vfx == "slash_aoe")
            {
                Vector3 origin = actorView.ImpactPoint;
                SpawnVfx(origin, new Color(0.82f, 0.34f, 0.95f, 1f), 1.65f, stanceFrames);
                foreach (var tv in targets)
                {
                    SpawnBeam(origin, tv.ImpactPoint, new Color(0.75f, 0.28f, 0.88f, 0.72f), 0.07f, 0.22f);
                    SpawnVfx(tv.ImpactPoint, new Color(0.88f, 0.36f, 0.95f, 1f), 1.25f, darkSlashFrames);
                }
            }
            else if (id == "출혈_발톱" || vfx == "blood_bleed")
            {
                foreach (var tv in targets)
                {
                    SpawnVfx(tv.ImpactPoint, new Color(0.95f, 0.20f, 0.32f, 1f), 1.40f, bloodClawFrames);
                }
            }
            else if (id == "시공간_붕괴격" || vfx == "bullet")
            {
                Vector3 origin = actorView.ImpactPoint;
                foreach (var tv in targets)
                {
                    Vector3 impact = tv.ImpactPoint;
                    SpawnProjectile(meteorFrames, origin, impact, new Color(0.68f, 0.38f, 1f, 1f), 1.20f, 0.19f, 0.20f, false, () =>
                    {
                        SpawnVfx(impact, new Color(0.78f, 0.40f, 1f, 1f), 1.60f, darkSlashFrames);
                        SpawnVfx(impact, new Color(0.45f, 0.86f, 1f, 0.9f), 1.35f, meteorFrames);
                    });
                }
                yield return new WaitForSeconds(0.19f / Mathf.Max(1f, _speedMultiplier));
            }
            else if (id == "흑무의_잠식" || vfx == "blood_bleed_aoe")
            {
                Vector3 bossPos = actorView.ImpactPoint;
                foreach (var tv in targets)
                {
                    Vector3 hPos = tv.ImpactPoint;
                    SpawnVfx(hPos, new Color(0.92f, 0.18f, 0.38f, 1f), 1.35f, bloodClawFrames);
                    SpawnProjectile(meteorFrames, hPos, bossPos, new Color(0.95f, 0.22f, 0.48f, 1f), 0.70f, 0.24f, 0.45f, false,
                        () => SpawnVfx(bossPos, new Color(0.35f, 0.96f, 0.60f, 1f), 1.25f, healFrames));
                }
                yield return new WaitForSeconds(0.24f / Mathf.Max(1f, _speedMultiplier));
            }
            else if (id == "파멸의_공허_폭풍" || id == "void_overlord_cataclysm_charge" || id == "심연의_저주" || vfx == "dark_curse_aoe")
            {
                foreach (var tv in targets)
                {
                    Vector3 impact = tv.ImpactPoint;
                    SpawnProjectile(darkSlashFrames, impact + Vector3.up * 2.0f, impact, new Color(0.86f, 0.24f, 0.92f, 1f), 1.35f, 0.16f, 0f, false,
                        () => SpawnVfx(impact, new Color(0.78f, 0.22f, 0.88f, 1f), 1.55f, darkSlashFrames));
                }
                yield return new WaitForSeconds(0.16f / Mathf.Max(1f, _speedMultiplier));
            }
            else
            {
                foreach (var tv in targets)
                {
                    SpawnVfx(tv.ImpactPoint, GetSkillThemeColor(skill), 1.35f, null);
                }
            }
        }

        private static Color GetSkillThemeColor(SkillDef skill)
        {
            if (skill.EffectType == SkillEffectType.Heal) return new Color(0.35f, 0.96f, 0.58f, 1f);
            if (skill.EffectType == SkillEffectType.Shield) return new Color(0.45f, 0.88f, 1f, 1f);
            if (skill.EffectType == SkillEffectType.Poison) return new Color(0.42f, 0.96f, 0.42f, 1f);
            if (skill.ElementalSubtype == ElementalSubtype.Lightning) return new Color(0.45f, 0.92f, 1f, 1f);
            if (skill.ElementalSubtype == ElementalSubtype.Ice) return new Color(0.55f, 0.88f, 1f, 1f);
            if (skill.ElementalSubtype == ElementalSubtype.Fire) return new Color(1f, 0.52f, 0.20f, 1f);
            if (skill.MagicSchool == MagicSchool.Holy) return new Color(1f, 0.86f, 0.34f, 1f);
            if (skill.MagicSchool == MagicSchool.Dark) return new Color(0.82f, 0.34f, 0.96f, 1f);
            return new Color(1f, 0.42f, 0.42f, 1f);
        }

        private static SkillDef? FindSkillById(CombatUnitState? actor, string skillId)
        {
            if (actor == null || string.IsNullOrEmpty(skillId)) return null;
            foreach (var s in actor.GetAllCombatSkills())
            {
                if (string.Equals(s.Id, skillId, StringComparison.OrdinalIgnoreCase))
                {
                    return s;
                }
            }
            return null;
        }

        private void PlaySkillSfx(CombatUnitState? actor, string skillId)
        {
            if (audioPlayer == null || string.IsNullOrEmpty(skillId)) return;
            var skill = FindSkillById(actor, skillId);
            if (skill != null)
            {
                if (!string.IsNullOrEmpty(skill.Sfx))
                {
                    string mappedKey = skill.Sfx switch
                    {
                        "bleed" => "slash",
                        "arcane_magic" => "lightning",
                        "drain" => "dark_magic",
                        _ => skill.Sfx
                    };
                    audioPlayer.PlaySfx(mappedKey, 0.9f);
                    return;
                }
                if (skill.EffectType == SkillEffectType.Heal)
                {
                    audioPlayer.PlaySfx("heal", 0.9f);
                    return;
                }
                if (skill.EffectType == SkillEffectType.Shield)
                {
                    audioPlayer.PlaySfx("shield", 0.9f);
                    return;
                }
                string sub = skill.ElementalSubtype != ElementalSubtype.None
                    ? skill.ElementalSubtype.ToString().ToLowerInvariant()
                    : string.Empty;
                if (sub == "ice") { audioPlayer.PlaySfx("ice", 0.9f); return; }
                if (sub == "fire") { audioPlayer.PlaySfx("fire", 0.9f); return; }
                if (sub == "lightning") { audioPlayer.PlaySfx("lightning", 0.9f); return; }
                if (sub == "poison") { audioPlayer.PlaySfx("poison", 0.9f); return; }
                if (skill.MagicSchool == MagicSchool.Holy) { audioPlayer.PlaySfx("holy_spell", 0.9f); return; }
                if (skill.MagicSchool == MagicSchool.Dark) { audioPlayer.PlaySfx("dark_magic", 0.9f); return; }
            }
            audioPlayer.PlaySfx("slash", 0.85f);
        }

        private void SpawnUnitViews(IReadOnlyList<CombatUnitState> heroes, IReadOnlyList<CombatUnitState> enemies)
        {
            if (dataAsset == null || stage == null) return;

            for (int i = 0; i < heroes.Count; i++)
            {
                var view = CreateUnitView($"Hero_{i}_{heroes[i].SourceDefId}", stage.GetSlotPosition(UnitSide.Hero, i));
                view.Initialize(heroes[i], i, stage.GetSlotPosition(UnitSide.Hero, i), dataAsset);
                _heroViews.Add(view);
                _viewByUnitId[heroes[i].Id] = view;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                var view = CreateUnitView($"Enemy_{i}_{enemies[i].SourceDefId}", stage.GetSlotPosition(UnitSide.Enemy, i));
                view.Initialize(enemies[i], i, stage.GetSlotPosition(UnitSide.Enemy, i), dataAsset);
                view.Clicked += OnEnemyClicked;
                _enemyViews.Add(view);
                _viewByUnitId[enemies[i].Id] = view;
            }
        }

        private PixelUnitView CreateUnitView(string name, Vector3 pos)
        {
            if (unitViewPrefab != null)
            {
                return Instantiate(unitViewPrefab, pos, Quaternion.identity, stage!.transform);
            }

            var go = new GameObject(name);
            go.transform.SetParent(stage!.transform, false);
            go.transform.position = pos;
            return go.AddComponent<PixelUnitView>();
        }

        private void OnEnemyClicked(PixelUnitView view)
        {
            SelectEnemyTarget(view.SlotIndex);
        }

        private void SyncAllViewsAndHud()
        {
            if (_sim == null || dataAsset == null || stage == null) return;

            var currentActor = _sim.GetCurrentActor();
            bool isHeroTurn = currentActor != null && currentActor.Side == UnitSide.Hero;

            // Find enemies that would trigger a combo with ANY usable hero skill on this turn
            var comboTargetIds = new HashSet<string>(StringComparer.Ordinal);
            if (isHeroTurn && currentActor != null)
            {
                var previews = _sim.GetReadyComboPreviewsForCurrentHero(_selectedEnemyIndex);
                for (int i = 0; i < previews.Count; i++)
                {
                    comboTargetIds.Add(previews[i].Match.TargetUnit.Id);
                }
            }

            for (int i = 0; i < _heroViews.Count && i < _sim.Heroes.Count; i++)
            {
                var h = _sim.Heroes[i];
                bool isTurn = currentActor != null && currentActor.Id == h.Id;
                _heroViews[i].SyncFromState(h, isTurn, false, false);
            }

            bool bossCharging = false;
            bool bossEnraged = false;
            for (int i = 0; i < _enemyViews.Count && i < _sim.Enemies.Count; i++)
            {
                var e = _sim.Enemies[i];
                bool isTurn = currentActor != null && currentActor.Id == e.Id;
                bool isSelected = i == _selectedEnemyIndex && e.IsAlive;
                bool isCombo = comboTargetIds.Contains(e.Id) && e.IsAlive;
                _enemyViews[i].SyncFromState(e, isTurn, isSelected, isCombo);

                if (e.MonsterType == MonsterType.Boss)
                {
                    bossCharging = e.Charging != null && e.IsAlive;
                    bossEnraged = e.IsEnraged && e.IsAlive;
                }
            }

            stage.SetBossState(bossCharging, bossEnraged);
            hud?.Refresh(_sim, dataAsset, _selectedEnemyIndex, _autoBattleEnabled, _speedMultiplier, _waitingForPlayerInput, audioPlayer != null && audioPlayer.IsMuted, _damageByHeroId);
            if (_diegeticOverlay != null)
            {
                _diegeticOverlay.Refresh(_sim, _selectedEnemyIndex);
                if (_sim.Outcome != BattleOutcome.Ongoing && _lastCasualtyReport != null)
                {
                    _diegeticOverlay.ShowPostBattleCasualtyReport(_lastCasualtyReport);
                }
            }
        }

        private void EnsureValidSelectedEnemy()
        {
            if (_sim == null) return;
            if (_selectedEnemyIndex >= 0 && _selectedEnemyIndex < _sim.Enemies.Count && _sim.Enemies[_selectedEnemyIndex].IsAlive)
            {
                return;
            }
            for (int i = 0; i < _sim.Enemies.Count; i++)
            {
                if (_sim.Enemies[i].IsAlive)
                {
                    _selectedEnemyIndex = i;
                    return;
                }
            }
        }

        private void ClearSpawnedViews()
        {
            for (int i = 0; i < _heroViews.Count; i++)
            {
                if (_heroViews[i] != null) Destroy(_heroViews[i].gameObject);
            }
            for (int i = 0; i < _enemyViews.Count; i++)
            {
                if (_enemyViews[i] != null)
                {
                    _enemyViews[i].Clicked -= OnEnemyClicked;
                    Destroy(_enemyViews[i].gameObject);
                }
            }
            _heroViews.Clear();
            _enemyViews.Clear();
            _viewByUnitId.Clear();
        }

        private List<CombatUnitState> BuildPrototypeHeroes(PrototypeDataBundle bundle)
        {
            var list = new List<CombatUnitState>
            {
                CombatUnitState.FromClassDef(bundle.Classes["paladin"], "hero_paladin", positionOverride: PositionSlot.Front),
                CombatUnitState.FromClassDef(bundle.Classes["assassin"], "hero_assassin", positionOverride: PositionSlot.Mid),
                CombatUnitState.FromClassDef(bundle.Classes["elementalist"], "hero_elementalist", positionOverride: PositionSlot.Back)
            };

            foreach (var h in list)
            {
                h.MaxHp = Mathf.Max(1, Mathf.RoundToInt(h.MaxHp * heroPrototypeStatScale));
                h.CurrentHp = h.MaxHp;
                h.MaxMp = Mathf.Max(1, Mathf.RoundToInt(h.MaxMp * heroMpScale));
                h.CurrentMp = h.MaxMp;
                h.BaseAtk = Mathf.Max(1, Mathf.RoundToInt(h.BaseAtk * heroPrototypeStatScale));
                h.BaseDef = Mathf.Max(0, Mathf.RoundToInt(h.BaseDef * 1.3f));
            }
            return list;
        }

        private static List<CombatUnitState> BuildBossEncounter(PrototypeDataBundle bundle)
        {
            var bossMech = bundle.PrototypeEncounter.BossMechanics;
            var list = new List<CombatUnitState>();
            foreach (var slot in bundle.PrototypeEncounter.Slots)
            {
                var monDef = bundle.Monsters[slot.MonsterId];
                list.Add(CombatUnitState.FromMonsterDef(monDef, $"mon_{slot.SlotIndex}_{slot.MonsterId}", slot.Position, bossMech));
            }
            return list;
        }

        private List<CombatUnitState> CloneRunPartyForBattle(LimboTales.Core.Exploration.ExplorationRunState run)
        {
            var list = new List<CombatUnitState>(run.Party.Count);
            double atkMult = 1.0 + run.ActiveAtkBuffPct;
            for (int i = 0; i < run.Party.Count; i++)
            {
                var src = run.Party[i];
                var cls = _bundle != null && _bundle.Classes.TryGetValue(src.SourceDefId, out var c)
                    ? c
                    : _bundle!.Classes["paladin"];
                var unit = CombatUnitState.FromClassDef(cls, src.Id, positionOverride: src.Position);
                unit.MaxHp = src.MaxHp;
                unit.CurrentHp = Mathf.Clamp(src.CurrentHp, 1, src.MaxHp);
                unit.MaxMp = src.MaxMp;
                unit.CurrentMp = Mathf.Clamp(src.CurrentMp, 0, src.MaxMp);
                unit.BaseAtk = Mathf.Max(1, Mathf.RoundToInt((float)(src.BaseAtk * atkMult)));
                unit.BaseDef = src.BaseDef;
                list.Add(unit);
            }
            return list;
        }

        private static List<CombatUnitState> BuildEncounterFromBridge(PrototypeDataBundle bundle, LimboTales.Core.Exploration.PendingBattleEncounter enc)
        {
            var bossMech = bundle.PrototypeEncounter.BossMechanics;
            var list = new List<CombatUnitState>(enc.MonsterIds.Count);
            double overMult = enc.IsOverchargedBoss ? 1.35 : 1.0;

            for (int i = 0; i < enc.MonsterIds.Count; i++)
            {
                string monId = enc.MonsterIds[i];
                if (!bundle.Monsters.TryGetValue(monId, out var monDef))
                {
                    monDef = bundle.Monsters["monster_stalker"];
                }
                bool isBossUnit = monDef.Type == MonsterType.Boss;
                PositionSlot pos = isBossUnit || (enc.MonsterIds.Count >= 3 && i == enc.MonsterIds.Count - 1)
                    ? PositionSlot.Back
                    : PositionSlot.Front;
                var m = CombatUnitState.FromMonsterDef(monDef, $"mon_{i}_{monDef.Id}", pos, isBossUnit ? bossMech : null);
                if (overMult > 1.01)
                {
                    m.MaxHp = Mathf.Max(1, Mathf.RoundToInt((float)(m.MaxHp * overMult)));
                    m.CurrentHp = m.MaxHp;
                    m.BaseAtk = Mathf.Max(1, Mathf.RoundToInt((float)(m.BaseAtk * 1.25)));
                }
                list.Add(m);
            }
            return list;
        }

        private static Color GetComboColor(string comboId) => comboId switch
        {
            "shatter" => new Color(0.50f, 0.88f, 1f, 1f),
            "hemorrhage" => new Color(1f, 0.22f, 0.34f, 1f),
            "catalytic_venom" or "neuro_paralysis" or "acidic_meltdown" => new Color(0.20f, 0.94f, 0.50f, 1f),
            "stance_collapse" => new Color(1f, 0.65f, 0.14f, 1f),
            "divine_retribution" or "holy_conflagration" => new Color(1f, 0.90f, 0.38f, 1f),
            "inferno_burst" or "thermal_compression" => new Color(1f, 0.44f, 0.12f, 1f),
            "superconduct" or "thunder_tempest" => new Color(0.45f, 0.82f, 1f, 1f),
            "blood_feast" or "soul_harvest" => new Color(0.84f, 0.24f, 0.96f, 1f),
            "marked_execution" or "shadow_cull" => new Color(0.95f, 0.36f, 0.62f, 1f),
            _ => new Color(1f, 0.86f, 0.28f, 1f)
        };

        private static Color GetStatusColor(StatusEffectType? type) => type switch
        {
            StatusEffectType.Freeze or StatusEffectType.Frostbite => new Color(0.50f, 0.88f, 1f, 1f),
            StatusEffectType.Bleed => new Color(1f, 0.22f, 0.30f, 1f),
            StatusEffectType.Poison => new Color(0.18f, 0.92f, 0.48f, 1f),
            StatusEffectType.Burn => new Color(1f, 0.48f, 0.12f, 1f),
            StatusEffectType.Stun => new Color(1f, 0.92f, 0.18f, 1f),
            StatusEffectType.DebuffDef => new Color(0.74f, 0.40f, 0.88f, 1f),
            StatusEffectType.Regen => new Color(0.32f, 0.95f, 0.58f, 1f),
            _ => Color.white
        };

        private static string SanitizeBannerText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var sb = new System.Text.StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (char.IsSurrogate(ch)) continue;
                // Skip BMP symbol/dingbat ranges (e.g. U+2600..U+27BF, variation selectors) not in LiberationSans/Malgun
                if ((ch >= '\u2600' && ch <= '\u27BF') || ch == '\uFE0F' || ch == '\u200D') continue;
                sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        private static string GetStatusShortLabel(StatusEffectType type) => type switch
        {
            StatusEffectType.Freeze => "빙결!",
            StatusEffectType.Bleed => "출혈!",
            StatusEffectType.Poison => "중독!",
            StatusEffectType.Burn => "화상!",
            StatusEffectType.Stun => "기절!",
            StatusEffectType.DebuffDef => "방깎!",
            StatusEffectType.DebuffAtk => "공깎!",
            StatusEffectType.Shield => "보호막!",
            _ => type.ToString()
        };
    }
}
