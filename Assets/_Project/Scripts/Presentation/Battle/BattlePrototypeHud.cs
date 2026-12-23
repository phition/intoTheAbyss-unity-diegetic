#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Combat;
using LimboTales.Core.Models;
using LimboTales.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Battle
{
    [Serializable]
    public sealed class TopLeftHeroStatusRow
    {
        public GameObject? rowRoot;
        public TextMeshProUGUI? nameLabel;
        public TextMeshProUGUI? valueLabel;
        public UnityEngine.UI.Image? hpFill;
        public UnityEngine.UI.Image? shieldFill;
        public UnityEngine.UI.Image? mpFill;
        public GameObject[] statusChipRoots = new GameObject[8];
        public UnityEngine.UI.Image? portraitIcon;
        public UnityEngine.UI.Image? portraitRing;
        public UnityEngine.UI.Image[] statusChipBgs = new UnityEngine.UI.Image[8];
        public UnityEngine.UI.Image[] statusChipIcons = new UnityEngine.UI.Image[8];
        public TextMeshProUGUI[] statusChipLabels = new TextMeshProUGUI[8];
    }

    public sealed class BattlePrototypeHud : MonoBehaviour
    {
        [Header("Top Bar (Timeline & Controls)")]
        [SerializeField] private TextMeshProUGUI? roundLabel;
        [SerializeField] private UnityEngine.UI.Image[] timelineSlots = new UnityEngine.UI.Image[6];
        [SerializeField] private TextMeshProUGUI[] timelineLabels = new TextMeshProUGUI[6];
        [SerializeField] private UnityEngine.UI.Button? speedButton;
        [SerializeField] private TextMeshProUGUI? speedButtonLabel;
        [SerializeField] private UnityEngine.UI.Button? autoButton;
        [SerializeField] private TextMeshProUGUI? autoButtonLabel;
        [SerializeField] private UnityEngine.UI.Button? muteButton;
        [SerializeField] private TextMeshProUGUI? muteButtonLabel;
        [SerializeField] private UnityEngine.UI.Button? restartButton;

        [Header("Center Event Banner (Zero-Log)")]
        [SerializeField] private GameObject? eventBannerRoot;
        [SerializeField] private UnityEngine.UI.Image? eventBannerBg;
        [SerializeField] private TextMeshProUGUI? eventBannerText;

        [Header("Fever 5-Slot Bar")]
        [SerializeField] private UnityEngine.UI.Image? feverBarBorder;
        [SerializeField] private UnityEngine.UI.Image[] feverSlotImages = new UnityEngine.UI.Image[5];
        [SerializeField] private UnityEngine.UI.Image[] feverSlotIcons = new UnityEngine.UI.Image[5];
        [SerializeField] private UnityEngine.UI.Image? feverEnergyFill;
        [SerializeField] private TextMeshProUGUI[] feverSlotLabels = new TextMeshProUGUI[5];
        [SerializeField] private TextMeshProUGUI? feverStatusLabel;

        [Header("Active Hero Deck (Bottom 4 Skills)")]
        [SerializeField] private UnityEngine.UI.Image? activeHeroPortrait;
        [SerializeField] private TextMeshProUGUI? activeHeroHeaderText;
        [SerializeField] private UnityEngine.UI.Image? activeHeroHpFill;
        [SerializeField] private UnityEngine.UI.Image? activeHeroMpFill;
        [SerializeField] private UnityEngine.UI.Button[] skillButtons = new UnityEngine.UI.Button[4];
        [SerializeField] private UnityEngine.UI.Image[] skillBorders = new UnityEngine.UI.Image[4];
        [SerializeField] private UnityEngine.UI.Image[] skillIcons = new UnityEngine.UI.Image[4];
        [SerializeField] private TextMeshProUGUI[] skillNameLabels = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] skillCostLabels = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] skillTagLabels = new TextMeshProUGUI[4];
        [SerializeField] private GameObject[] skillComboBadges = new GameObject[4];
        [SerializeField] private SkillCardLongPressHandler[] skillLongPressHandlers = new SkillCardLongPressHandler[4];
        [SerializeField] private GameObject? skillTooltipRoot;
        [SerializeField] private TextMeshProUGUI? skillTooltipText;

        [Header("Top-Left Party Status & Buff/Debuff Strip")]
        [SerializeField] private TopLeftHeroStatusRow[] topLeftPartyRows = new TopLeftHeroStatusRow[3];

        [Header("Result Overlay")]
        [SerializeField] private GameObject? resultPanelRoot;
        [SerializeField] private TextMeshProUGUI? resultTitleText;
        [SerializeField] private TextMeshProUGUI? resultSummaryText;
        [SerializeField] private TextMeshProUGUI[] damageMeterNameLabels = new TextMeshProUGUI[3];
        [SerializeField] private UnityEngine.UI.Image[] damageMeterBarFills = new UnityEngine.UI.Image[3];
        [SerializeField] private TextMeshProUGUI[] damageMeterValueLabels = new TextMeshProUGUI[3];
        [SerializeField] private UnityEngine.UI.Button? resultRestartButton;

        private readonly SkillDef?[] _boundSkills = new SkillDef?[4];
        private readonly string[] _skillTooltips = new string[4];
        private readonly bool[] _comboReadyFlags = new bool[4];
        private readonly float[] _targetMeterFills = new float[3];
        private float _resultAnimElapsed;
        private bool _wasResultOpen;
        private bool _feverReady;
        private float _bannerTimer;
        private BattleDirector? _director;

        public TMP_FontAsset? KoreanFont => roundLabel != null ? roundLabel.font : (feverStatusLabel != null ? feverStatusLabel.font : null);

        public void BindDirector(BattleDirector director)
        {
            _director = director;

            if (speedButton != null)
            {
                speedButton.onClick.RemoveAllListeners();
                speedButton.onClick.AddListener(() => _director?.CycleSpeed());
            }
            if (autoButton != null)
            {
                autoButton.onClick.RemoveAllListeners();
                autoButton.onClick.AddListener(() => _director?.ToggleAutoBattle());
            }
            if (muteButton != null)
            {
                muteButton.onClick.RemoveAllListeners();
                muteButton.onClick.AddListener(() => _director?.ToggleMute());
            }
            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(() => _director?.RestartBattle());
            }
            if (resultRestartButton != null)
            {
                resultRestartButton.onClick.RemoveAllListeners();
                resultRestartButton.onClick.AddListener(() => _director?.OnResultPrimaryButtonClicked());
            }

            for (int i = 0; i < skillButtons.Length; i++)
            {
                int slotIdx = i;
                if (skillButtons[slotIdx] != null)
                {
                    skillButtons[slotIdx].onClick.RemoveAllListeners();
                    skillButtons[slotIdx].onClick.AddListener(() => OnSkillSlotClicked(slotIdx));
                }
                if (slotIdx < skillLongPressHandlers.Length && skillLongPressHandlers[slotIdx] != null)
                {
                    skillLongPressHandlers[slotIdx].Configure(slotIdx, ShowSkillTooltip, HideSkillTooltip);
                }
            }

            if (eventBannerRoot != null) eventBannerRoot.SetActive(false);
            if (resultPanelRoot != null) resultPanelRoot.SetActive(false);
            if (skillTooltipRoot != null) skillTooltipRoot.SetActive(false);
        }

        public void ShowBanner(string message, Color accentColor, float duration = 1.25f)
        {
            if (eventBannerRoot == null || eventBannerText == null) return;
            eventBannerRoot.SetActive(true);
            eventBannerText.text = message;
            eventBannerText.color = accentColor;
            if (eventBannerBg != null)
            {
                eventBannerBg.color = new Color(accentColor.r * 0.18f, accentColor.g * 0.14f, accentColor.b * 0.22f, 0.90f);
            }
            _bannerTimer = duration;
        }

        public void Refresh(
            CombatSimulator sim,
            PrototypeDataAsset data,
            int targetedEnemyIndex,
            bool autoEnabled,
            float speedMultiplier,
            bool canPlayerSelectSkill,
            bool isMuted = false,
            IReadOnlyDictionary<string, int>? damageByHeroId = null)
        {
            if (roundLabel != null)
            {
                roundLabel.text = $"R{sim.CurrentRound}";
            }
            if (speedButtonLabel != null)
            {
                speedButtonLabel.text = $"{Mathf.RoundToInt(speedMultiplier)}x";
            }
            if (autoButtonLabel != null)
            {
                autoButtonLabel.text = autoEnabled ? "AUTO ON" : "MANUAL";
                autoButtonLabel.color = autoEnabled ? new Color(0.28f, 0.95f, 0.56f, 1f) : new Color(1f, 0.84f, 0.32f, 1f);
            }
            if (muteButtonLabel != null)
            {
                muteButtonLabel.text = isMuted ? "MUTE" : "SFX ON";
                muteButtonLabel.color = isMuted ? new Color(1f, 0.45f, 0.45f, 1f) : new Color(0.55f, 0.90f, 1f, 1f);
            }

            RefreshTimeline(sim);
            RefreshFever(sim, data);
            RefreshTopLeftPartyStatus(sim, data);
            RefreshHeroDeck(sim, data, targetedEnemyIndex, canPlayerSelectSkill);
            RefreshResultOverlay(sim, damageByHeroId);
        }

        private void RefreshTimeline(CombatSimulator sim)
        {
            var entries = sim.GetUpcomingTimeline(timelineSlots.Length);
            for (int i = 0; i < timelineSlots.Length; i++)
            {
                var img = timelineSlots[i];
                var lbl = i < timelineLabels.Length ? timelineLabels[i] : null;
                if (img == null) continue;

                if (i < entries.Count)
                {
                    var entry = entries[i];
                    img.gameObject.SetActive(true);
                    if (entry.IsCurrentTurn)
                    {
                        img.color = new Color(0.95f, 0.76f, 0.22f, 1f);
                    }
                    else if (entry.Side == UnitSide.Hero)
                    {
                        img.color = new Color(0.18f, 0.36f, 0.58f, 0.92f);
                    }
                    else
                    {
                        img.color = new Color(0.48f, 0.16f, 0.28f, 0.92f);
                    }

                    if (lbl != null)
                    {
                        string shortName = entry.UnitName.Length > 2 ? entry.UnitName.Substring(0, 2) : entry.UnitName;
                        lbl.text = shortName;
                        lbl.color = entry.IsCurrentTurn ? new Color(1f, 0.92f, 0.42f, 1f) : Color.white;
                    }
                }
                else
                {
                    img.gameObject.SetActive(false);
                }
            }
        }

        private void RefreshFever(CombatSimulator sim, PrototypeDataAsset data)
        {
            var snapshot = sim.Fever.GetSnapshot(sim.Heroes);
            if (feverEnergyFill != null)
            {
                feverEnergyFill.fillAmount = snapshot.MaxSlots > 0 ? Mathf.Clamp01((float)snapshot.Badges.Count / snapshot.MaxSlots) : 0f;
                feverEnergyFill.color = snapshot.IsReady
                    ? new Color(1f, 0.88f, 0.28f, 1f)
                    : new Color(0.82f, 0.56f, 0.18f, 0.92f);
            }

            for (int i = 0; i < feverSlotImages.Length; i++)
            {
                var img = feverSlotImages[i];
                var ico = i < feverSlotIcons.Length ? feverSlotIcons[i] : null;
                var lbl = i < feverSlotLabels.Length ? feverSlotLabels[i] : null;
                if (img == null) continue;

                if (i < snapshot.Badges.Count)
                {
                    var b = snapshot.Badges[i];
                    Color col = GetBadgeColor(b);
                    img.color = new Color(col.r, col.g, col.b, 0.95f);
                    if (ico != null)
                    {
                        var iconSprite = data.FindUiIcon(GetBadgeIconKey(b));
                        ico.sprite = iconSprite;
                        ico.enabled = iconSprite != null;
                    }
                    if (lbl != null)
                    {
                        lbl.text = b.ToString().ToUpperInvariant();
                        lbl.color = Color.white;
                    }
                }
                else
                {
                    img.color = new Color(0.14f, 0.12f, 0.20f, 0.88f);
                    if (ico != null) ico.enabled = false;
                    if (lbl != null)
                    {
                        lbl.text = "-";
                        lbl.color = new Color(0.45f, 0.42f, 0.55f, 1f);
                    }
                }
            }

            _feverReady = snapshot.IsReady;
            if (!_feverReady && feverBarBorder != null)
            {
                feverBarBorder.color = new Color(0.26f, 0.24f, 0.38f, 0.90f);
            }

            if (feverStatusLabel != null)
            {
                if (snapshot.IsReady && snapshot.PreviewSynergy != null)
                {
                    feverStatusLabel.text = $"FEVER READY · {snapshot.PreviewSynergy.Name}";
                    feverStatusLabel.color = new Color(1f, 0.86f, 0.25f, 1f);
                }
                else
                {
                    feverStatusLabel.text = $"FEVER {snapshot.Badges.Count}/{snapshot.MaxSlots}";
                    feverStatusLabel.color = new Color(0.80f, 0.78f, 0.90f, 1f);
                }
            }
        }

        private void RefreshHeroDeck(CombatSimulator sim, PrototypeDataAsset data, int targetedEnemyIndex, bool canPlayerSelectSkill)
        {
            var actor = sim.GetCurrentActor();
            CombatUnitState? displayHero = (actor != null && actor.Side == UnitSide.Hero)
                ? actor
                : FindFirstAliveHero(sim.Heroes);

            if (displayHero == null) return;

            var visual = data.FindUnitVisual(displayHero.SourceDefId);
            if (activeHeroPortrait != null && visual != null)
            {
                activeHeroPortrait.sprite = visual.portrait;
                activeHeroPortrait.enabled = visual.portrait != null;
            }
            if (activeHeroHeaderText != null)
            {
                string roleTag = displayHero.Position switch
                {
                    PositionSlot.Front => "[전열]",
                    PositionSlot.Mid => "[중열]",
                    _ => "[후열]"
                };
                activeHeroHeaderText.text = $"{roleTag} {displayHero.Name}   HP {displayHero.CurrentHp}/{displayHero.MaxHp}   MP {displayHero.CurrentMp}/{displayHero.MaxMp}";
            }
            if (activeHeroHpFill != null)
            {
                activeHeroHpFill.fillAmount = displayHero.MaxHp > 0 ? Mathf.Clamp01((float)displayHero.CurrentHp / displayHero.MaxHp) : 0f;
            }
            if (activeHeroMpFill != null)
            {
                activeHeroMpFill.fillAmount = displayHero.MaxMp > 0 ? Mathf.Clamp01((float)displayHero.CurrentMp / displayHero.MaxMp) : 0f;
            }

            var readyCombos = sim.Combos.GetAllReadyComboPreviews(displayHero, sim.Enemies, targetedEnemyIndex, s => sim.GetEffectiveManaCost(displayHero, s));
            var readyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var readyComboNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < readyCombos.Count; i++)
            {
                readyIds.Add(readyCombos[i].Skill.Id);
                readyComboNames[readyCombos[i].Skill.Id] = readyCombos[i].Match.Combo.ComboName;
            }

            _boundSkills[0] = SkillDef.CreateBasicAttack();
            _boundSkills[1] = displayHero.Skills.Count > 0 ? displayHero.Skills[0] : null;
            _boundSkills[2] = displayHero.Skills.Count > 1 ? displayHero.Skills[1] : null;
            _boundSkills[3] = displayHero.SpecialSkill;

            bool isThisHeroTurn = canPlayerSelectSkill && actor != null && actor.Id == displayHero.Id;

            for (int i = 0; i < 4; i++)
            {
                var skill = _boundSkills[i];
                var btn = i < skillButtons.Length ? skillButtons[i] : null;
                var border = i < skillBorders.Length ? skillBorders[i] : null;
                var iconImg = i < skillIcons.Length ? skillIcons[i] : null;
                var nameLbl = i < skillNameLabels.Length ? skillNameLabels[i] : null;
                var costLbl = i < skillCostLabels.Length ? skillCostLabels[i] : null;
                var tagLbl = i < skillTagLabels.Length ? skillTagLabels[i] : null;
                var comboBadge = i < skillComboBadges.Length ? skillComboBadges[i] : null;

                if (btn == null) continue;
                if (skill == null)
                {
                    btn.gameObject.SetActive(false);
                    _skillTooltips[i] = string.Empty;
                    continue;
                }

                btn.gameObject.SetActive(true);
                int mpCost = sim.GetEffectiveManaCost(displayHero, skill);
                int cd = skill.IsBasicAttack ? 0 : displayHero.GetCooldown(skill.Id);
                bool affordable = skill.IsBasicAttack || (displayHero.CurrentMp >= mpCost && cd == 0);
                bool interactable = isThisHeroTurn && affordable;

                btn.interactable = interactable;

                bool comboReady = readyIds.Contains(skill.Id);
                _comboReadyFlags[i] = comboReady;
                string badgeTag = GetSkillTagLabel(skill);
                readyComboNames.TryGetValue(skill.Id, out string? readyComboName);
                _skillTooltips[i] = BuildSkillTooltipLine(skill, mpCost, badgeTag, sim.Config.BasicAttackMpGain, readyComboName);

                if (iconImg != null)
                {
                    var sprite = data.FindSkillIcon(skill.Id);
                    iconImg.sprite = sprite;
                    iconImg.color = sprite != null ? (affordable ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.8f)) : new Color(0.25f, 0.25f, 0.35f, 0.6f);
                }

                if (nameLbl != null)
                {
                    nameLbl.text = skill.Name;
                    nameLbl.color = affordable ? Color.white : new Color(0.6f, 0.6f, 0.65f, 1f);
                }

                if (tagLbl != null)
                {
                    tagLbl.text = badgeTag;
                    tagLbl.color = skill.IsSpecial
                        ? new Color(1f, 0.68f, 0.96f, 1f)
                        : new Color(0.72f, 0.86f, 1f, 0.92f);
                }

                if (costLbl != null)
                {
                    if (skill.IsBasicAttack)
                    {
                        costLbl.text = $"MP+{sim.Config.BasicAttackMpGain}";
                        costLbl.color = new Color(0.38f, 0.88f, 1f, 1f);
                    }
                    else if (cd > 0)
                    {
                        costLbl.text = $"CD {cd}T";
                        costLbl.color = new Color(1f, 0.45f, 0.45f, 1f);
                    }
                    else
                    {
                        costLbl.text = skill.IsSpecial && sim.Fever.IsReady ? $"FEVER · MP{mpCost}" : $"MP {mpCost}";
                        costLbl.color = affordable ? new Color(0.65f, 0.85f, 1f, 1f) : new Color(1f, 0.42f, 0.42f, 1f);
                    }
                }

                if (comboBadge != null) comboBadge.SetActive(comboReady);

                if (border != null && !comboReady)
                {
                    border.color = skill.IsSpecial && sim.Fever.IsReady
                        ? new Color(1f, 0.65f, 0.95f, 1f)
                        : (interactable ? Color.white : new Color(0.76f, 0.76f, 0.84f, 0.96f));
                }
            }
        }

        private void RefreshTopLeftPartyStatus(CombatSimulator sim, PrototypeDataAsset data)
        {
            var currentActor = sim.GetCurrentActor();
            var sorted = new List<StatusEffectState>(8);
            for (int i = 0; i < topLeftPartyRows.Length; i++)
            {
                var row = topLeftPartyRows[i];
                if (row == null) continue;
                bool hasHero = i < sim.Heroes.Count;
                if (row.rowRoot != null) row.rowRoot.SetActive(hasHero);
                if (!hasHero) continue;

                var hero = sim.Heroes[i];
                if (row.portraitIcon != null)
                {
                    var vis = data.FindUnitVisual(hero.SourceDefId);
                    row.portraitIcon.sprite = vis?.portrait;
                    row.portraitIcon.enabled = vis?.portrait != null;
                    row.portraitIcon.color = hero.IsAlive ? Color.white : new Color(0.45f, 0.45f, 0.5f, 0.7f);
                }
                if (row.portraitRing != null)
                {
                    bool isTurn = currentActor != null && string.Equals(currentActor.Id, hero.Id, StringComparison.Ordinal);
                    row.portraitRing.color = hero.IsInDeathsDoor
                        ? new Color(1f, 0.25f, 0.30f, 1f)
                        : (isTurn ? new Color(1f, 0.88f, 0.32f, 1f) : new Color(0.58f, 0.48f, 0.30f, 0.90f));
                }
                if (row.nameLabel != null)
                {
                    row.nameLabel.text = hero.Name;
                    row.nameLabel.color = hero.IsAlive ? Color.white : new Color(1f, 0.42f, 0.42f, 1f);
                }
                if (row.valueLabel != null)
                {
                    if (hero.IsInDeathsDoor)
                    {
                        row.valueLabel.text = $"사경 {hero.DeathCountdown ?? 0}";
                        row.valueLabel.color = new Color(1f, 0.40f, 0.40f, 1f);
                    }
                    else
                    {
                        row.valueLabel.text = $"{hero.CurrentHp}/{hero.CurrentMp}";
                        row.valueLabel.color = new Color(0.84f, 0.90f, 0.98f, 1f);
                    }
                }
                if (row.hpFill != null)
                {
                    row.hpFill.fillAmount = hero.MaxHp > 0 ? Mathf.Clamp01((float)hero.CurrentHp / hero.MaxHp) : 0f;
                    row.hpFill.color = hero.CurrentHp > hero.MaxHp * 0.35f
                        ? new Color(0.25f, 0.86f, 0.46f, 1f)
                        : new Color(0.95f, 0.55f, 0.18f, 1f);
                }
                if (row.shieldFill != null)
                {
                    float sh = hero.MaxHp > 0 ? Mathf.Clamp01((float)hero.CurrentShieldTotal / hero.MaxHp) : 0f;
                    row.shieldFill.fillAmount = sh;
                    row.shieldFill.enabled = sh > 0.001f;
                }
                if (row.mpFill != null)
                {
                    row.mpFill.fillAmount = hero.MaxMp > 0 ? Mathf.Clamp01((float)hero.CurrentMp / hero.MaxMp) : 0f;
                }

                sorted.Clear();
                for (int s = 0; s < hero.StatusEffects.Count; s++)
                {
                    if (hero.StatusEffects[s].TurnsLeft > 0)
                    {
                        sorted.Add(hero.StatusEffects[s]);
                    }
                }
                // Show Buffs first, then Debuffs
                sorted.Sort((a, b) =>
                {
                    int ba = IsBuffStatus(a.Type) ? 0 : 1;
                    int bb = IsBuffStatus(b.Type) ? 0 : 1;
                    return ba.CompareTo(bb);
                });

                int maxChips = row.statusChipRoots.Length;
                for (int j = 0; j < maxChips; j++)
                {
                    var chipRoot = row.statusChipRoots[j];
                    if (chipRoot == null) continue;
                    if (j >= sorted.Count)
                    {
                        chipRoot.SetActive(false);
                        continue;
                    }

                    var st = sorted[j];
                    chipRoot.SetActive(true);
                    bool isBuff = IsBuffStatus(st.Type);
                    if (j < row.statusChipBgs.Length && row.statusChipBgs[j] != null)
                    {
                        row.statusChipBgs[j].color = isBuff
                            ? new Color(0.11f, 0.36f, 0.25f, 0.92f)
                            : new Color(0.42f, 0.12f, 0.19f, 0.92f);
                    }
                    if (j < row.statusChipIcons.Length && row.statusChipIcons[j] != null)
                    {
                        var iconSprite = data.GetStatusIcon(st.Type);
                        row.statusChipIcons[j].sprite = iconSprite;
                        row.statusChipIcons[j].enabled = iconSprite != null;
                    }
                    if (j < row.statusChipLabels.Length && row.statusChipLabels[j] != null)
                    {
                        row.statusChipLabels[j].text = FormatStatusChipText(st);
                        row.statusChipLabels[j].color = isBuff
                            ? new Color(0.75f, 1f, 0.85f, 1f)
                            : new Color(1f, 0.82f, 0.84f, 1f);
                    }
                }
            }
        }

        private static bool IsBuffStatus(StatusEffectType type) => type switch
        {
            StatusEffectType.Shield or
            StatusEffectType.BuffAtk or
            StatusEffectType.BuffDef or
            StatusEffectType.BuffHit or
            StatusEffectType.Buff or
            StatusEffectType.Regen or
            StatusEffectType.Riposte or
            StatusEffectType.Immunity or
            StatusEffectType.BuffDrain or
            StatusEffectType.Stealth => true,
            _ => false
        };

        private static string FormatStatusChipText(StatusEffectState st)
        {
            string label = st.Type switch
            {
                StatusEffectType.Shield => "방벽",
                StatusEffectType.Immunity => "면역",
                StatusEffectType.BuffAtk => "공+",
                StatusEffectType.BuffDef => "방+",
                StatusEffectType.BuffHit => "명중",
                StatusEffectType.Buff => "강화",
                StatusEffectType.Regen => "재생",
                StatusEffectType.Riposte => "반격",
                StatusEffectType.BuffDrain => "흡혈",
                StatusEffectType.Stealth => "은신",
                StatusEffectType.Bleed => "출혈",
                StatusEffectType.Poison => "중독",
                StatusEffectType.Burn => "화상",
                StatusEffectType.Freeze => "빙결",
                StatusEffectType.Frostbite => "동상",
                StatusEffectType.Stun => "기절",
                StatusEffectType.DebuffAtk => "공-",
                StatusEffectType.DebuffDef => "방-",
                StatusEffectType.Debuff => "약화",
                StatusEffectType.Blind => "실명",
                _ => st.Type.ToString()
            };
            return $"{label} {st.TurnsLeft}";
        }

        private void RefreshResultOverlay(CombatSimulator sim, IReadOnlyDictionary<string, int>? damageByHeroId)
        {
            if (resultPanelRoot == null) return;
            bool finished = sim.Outcome != BattleOutcome.Ongoing;
            resultPanelRoot.SetActive(finished);
            if (!finished)
            {
                _wasResultOpen = false;
                return;
            }
            if (!_wasResultOpen)
            {
                _wasResultOpen = true;
                _resultAnimElapsed = 0f;
            }

            var summary = sim.BuildSummary();
            if (resultTitleText != null)
            {
                resultTitleText.text = summary.Outcome switch
                {
                    BattleOutcome.Victory => "전투 승리!",
                    BattleOutcome.Fled => "전투 이탈 성공",
                    _ => "전투 패배..."
                };
                resultTitleText.color = summary.Outcome switch
                {
                    BattleOutcome.Victory => new Color(1f, 0.85f, 0.28f, 1f),
                    BattleOutcome.Fled => new Color(0.96f, 0.72f, 0.22f, 1f),
                    _ => new Color(1f, 0.34f, 0.38f, 1f)
                };
            }
            if (resultSummaryText != null)
            {
                resultSummaryText.text =
                    $"라운드 {summary.TotalRounds} · 콤보 {summary.CombosTriggered}회 · 피버 {summary.FeverBurstsTriggered}회 · 브레이크 {summary.BossBreaksTriggered}회\n" +
                    $"아군 총 피해 {summary.TotalDamageByHeroes} · 생존 {summary.SurvivingHeroes}/3";
            }

            // 3-hero damage meter mini-chart
            int maxHeroDmg = 1;
            int[] heroDmgs = new int[3];
            for (int i = 0; i < 3 && i < sim.Heroes.Count; i++)
            {
                int dmg = 0;
                if (damageByHeroId != null)
                {
                    damageByHeroId.TryGetValue(sim.Heroes[i].Id, out dmg);
                }
                heroDmgs[i] = dmg;
                if (dmg > maxHeroDmg) maxHeroDmg = dmg;
            }

            for (int i = 0; i < 3; i++)
            {
                bool hasHero = i < sim.Heroes.Count;
                if (i < damageMeterNameLabels.Length && damageMeterNameLabels[i] != null)
                {
                    damageMeterNameLabels[i].text = hasHero ? sim.Heroes[i].Name : "-";
                }
                if (i < damageMeterBarFills.Length && damageMeterBarFills[i] != null)
                {
                    _targetMeterFills[i] = hasHero ? Mathf.Clamp01((float)heroDmgs[i] / maxHeroDmg) : 0f;
                    damageMeterBarFills[i].fillAmount = _targetMeterFills[i] * Mathf.Clamp01(_resultAnimElapsed / 0.45f);
                    if (hasHero)
                    {
                        damageMeterBarFills[i].color = GetHeroMeterColor(sim.Heroes[i].SourceDefId);
                    }
                }
                if (i < damageMeterValueLabels.Length && damageMeterValueLabels[i] != null)
                {
                    damageMeterValueLabels[i].text = hasHero ? $"{heroDmgs[i]:N0}" : "0";
                }
            }

            if (resultRestartButton != null)
            {
                var btnTxt = resultRestartButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTxt != null)
                {
                    btnTxt.text = !string.IsNullOrEmpty(BattleSessionBridge.ReturnSceneName) ? "복도로 복귀" : "다시 전투";
                }
            }
        }

        private void Update()
        {
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                if (_bannerTimer <= 0f && eventBannerRoot != null)
                {
                    eventBannerRoot.SetActive(false);
                }
            }

            // Golden pulsing outline & subtle bounce for combo-ready skill cards & ready Fever bar
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
            Color pulseGold = Color.Lerp(new Color(0.85f, 0.62f, 0.12f, 1f), new Color(1f, 0.94f, 0.32f, 1f), pulse);
            for (int i = 0; i < 4; i++)
            {
                if (_comboReadyFlags[i] && i < skillBorders.Length && skillBorders[i] != null)
                {
                    skillBorders[i].color = pulseGold;
                }
                if (i < skillButtons.Length && skillButtons[i] != null)
                {
                    skillButtons[i].transform.localScale = _comboReadyFlags[i]
                        ? Vector3.one * (1f + 0.035f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f)))
                        : Vector3.one;
                }
            }
            if (_feverReady && feverBarBorder != null)
            {
                feverBarBorder.color = pulseGold;
            }
            for (int i = 0; i < feverSlotImages.Length; i++)
            {
                if (feverSlotImages[i] == null) continue;
                feverSlotImages[i].transform.localScale = _feverReady
                    ? Vector3.one * (1f + 0.05f * Mathf.Sin(Time.unscaledTime * 8f + i * 0.6f))
                    : Vector3.one;
            }
            if (_wasResultOpen && _resultAnimElapsed < 0.45f)
            {
                _resultAnimElapsed += Time.unscaledDeltaTime;
                float u = 1f - Mathf.Pow(1f - Mathf.Clamp01(_resultAnimElapsed / 0.45f), 2f);
                for (int i = 0; i < 3 && i < damageMeterBarFills.Length; i++)
                {
                    if (damageMeterBarFills[i] != null)
                    {
                        damageMeterBarFills[i].fillAmount = _targetMeterFills[i] * u;
                    }
                }
            }
        }

        private void ShowSkillTooltip(int slotIndex)
        {
            if (skillTooltipRoot == null || skillTooltipText == null) return;
            if (slotIndex < 0 || slotIndex >= _skillTooltips.Length) return;
            string line = _skillTooltips[slotIndex];
            if (string.IsNullOrEmpty(line)) return;
            skillTooltipText.text = line;
            skillTooltipRoot.SetActive(true);
        }

        private void HideSkillTooltip()
        {
            if (skillTooltipRoot != null)
            {
                skillTooltipRoot.SetActive(false);
            }
        }

        private static string GetSkillTagLabel(SkillDef skill)
        {
            if (skill.IsSpecial) return "[궁극기]";
            if (skill.PositionBonus != PositionSpecialization.None)
            {
                return skill.PositionBonus switch
                {
                    PositionSpecialization.Front => "[전열]",
                    PositionSpecialization.Back => "[후열]",
                    PositionSpecialization.Any => "[만능]",
                    _ => "[포지션]"
                };
            }
            return skill.TargetType switch
            {
                TargetType.AllEnemies => "[광역]",
                TargetType.AllAllies => "[전체]",
                TargetType.SingleAlly => "[아군]",
                TargetType.Self => "[자가]",
                _ => skill.EffectType switch
                {
                    SkillEffectType.Heal => "[회복]",
                    SkillEffectType.Shield => "[방어]",
                    _ => "[단일]"
                }
            };
        }

        private static string BuildSkillTooltipLine(SkillDef skill, int mpCost, string tag, int basicMpGain, string? readyComboName)
        {
            string scaleStr = skill.Power > 0 ? $"위력 {Mathf.RoundToInt((float)(skill.Power * 100.0))}%" : skill.EffectType.ToString();
            string costStr = skill.IsBasicAttack ? $"MP+{basicMpGain}" : $"MP {mpCost}";
            if (skill.Cooldown > 0 && !skill.IsBasicAttack) costStr += $" · CD {skill.Cooldown}T";
            string statusStr = skill.EffectType switch
            {
                SkillEffectType.Bleed => $" · {LimboTales.Core.UI.SsotTooltipFormatter.FormatStatusTooltip(StatusEffectType.Bleed)}",
                SkillEffectType.Poison => $" · {LimboTales.Core.UI.SsotTooltipFormatter.FormatStatusTooltip(StatusEffectType.Poison)}",
                SkillEffectType.Burn => $" · {LimboTales.Core.UI.SsotTooltipFormatter.FormatStatusTooltip(StatusEffectType.Burn)}",
                SkillEffectType.Freeze => $" · {LimboTales.Core.UI.SsotTooltipFormatter.FormatStatusTooltip(StatusEffectType.Freeze)}",
                SkillEffectType.Stun => $" · {LimboTales.Core.UI.SsotTooltipFormatter.FormatStatusTooltip(StatusEffectType.Stun)}",
                _ => string.Empty
            };
            string comboStr = !string.IsNullOrEmpty(readyComboName) ? $" · 콤보 준비: {readyComboName}" : string.Empty;
            return $"{skill.Name} | {tag} {scaleStr} | {costStr}{statusStr}{comboStr}";
        }

        private static Color GetHeroMeterColor(string sourceDefId) => sourceDefId switch
        {
            "paladin" => new Color(0.95f, 0.78f, 0.25f, 1f),
            "assassin" => new Color(0.86f, 0.34f, 0.58f, 1f),
            "elementalist" => new Color(0.30f, 0.80f, 1f, 1f),
            _ => new Color(0.75f, 0.75f, 0.85f, 1f)
        };

        private void OnSkillSlotClicked(int slotIndex)
        {
            if (_director == null || slotIndex < 0 || slotIndex >= _boundSkills.Length) return;
            var skill = _boundSkills[slotIndex];
            if (skill != null)
            {
                _director.TrySubmitManualHeroSkill(skill);
            }
        }

        private static CombatUnitState? FindFirstAliveHero(IReadOnlyList<CombatUnitState> heroes)
        {
            for (int i = 0; i < heroes.Count; i++)
            {
                if (heroes[i].IsAlive) return heroes[i];
            }
            return heroes.Count > 0 ? heroes[0] : null;
        }

        private static string GetBadgeIconKey(FeverBadgeType badge) => badge switch
        {
            FeverBadgeType.Extra => "badge_extra",
            FeverBadgeType.Crit => "badge_crit",
            FeverBadgeType.Guard => "badge_guard",
            FeverBadgeType.Heal => "badge_heal",
            FeverBadgeType.Counter => "badge_guard",
            FeverBadgeType.Assist => "badge_extra",
            FeverBadgeType.Break => "badge_break",
            FeverBadgeType.Evade => "badge_evade",
            _ => "badge_extra"
        };

        private static Color GetBadgeColor(FeverBadgeType badge) => badge switch
        {
            FeverBadgeType.Extra => new Color(1f, 0.60f, 0f, 1f),
            FeverBadgeType.Crit => new Color(1f, 0.34f, 0.34f, 1f),
            FeverBadgeType.Guard => new Color(0.24f, 0.92f, 0.52f, 1f),
            FeverBadgeType.Heal => new Color(1f, 0.36f, 0.60f, 1f),
            FeverBadgeType.Counter => new Color(0.80f, 0.58f, 0.86f, 1f),
            FeverBadgeType.Assist => new Color(1f, 0.84f, 0.32f, 1f),
            FeverBadgeType.Break => new Color(0.82f, 0.68f, 0.42f, 1f),
            FeverBadgeType.Evade => new Color(0.45f, 0.86f, 0.96f, 1f),
            _ => Color.white
        };

        public void AssignUiReferences(
            TextMeshProUGUI roundLbl,
            UnityEngine.UI.Image[] tlSlots,
            TextMeshProUGUI[] tlLabels,
            UnityEngine.UI.Button spdBtn,
            TextMeshProUGUI spdLbl,
            UnityEngine.UI.Button autBtn,
            TextMeshProUGUI autLbl,
            UnityEngine.UI.Button rstBtn,
            GameObject bannerRoot,
            UnityEngine.UI.Image bannerBg,
            TextMeshProUGUI bannerTxt,
            UnityEngine.UI.Image[] fvrSlots,
            TextMeshProUGUI[] fvrLabels,
            TextMeshProUGUI fvrStatus,
            UnityEngine.UI.Image heroPort,
            TextMeshProUGUI heroHeader,
            UnityEngine.UI.Image heroHp,
            UnityEngine.UI.Image heroMp,
            UnityEngine.UI.Button[] skButtons,
            UnityEngine.UI.Image[] skBorders,
            UnityEngine.UI.Image[] skIcons,
            TextMeshProUGUI[] skNames,
            TextMeshProUGUI[] skCosts,
            GameObject[] skCombos,
            GameObject resRoot,
            TextMeshProUGUI resTitle,
            TextMeshProUGUI resSummary,
            UnityEngine.UI.Button resRestart)
        {
            roundLabel = roundLbl;
            timelineSlots = tlSlots;
            timelineLabels = tlLabels;
            speedButton = spdBtn;
            speedButtonLabel = spdLbl;
            autoButton = autBtn;
            autoButtonLabel = autLbl;
            restartButton = rstBtn;
            eventBannerRoot = bannerRoot;
            eventBannerBg = bannerBg;
            eventBannerText = bannerTxt;
            feverSlotImages = fvrSlots;
            feverSlotLabels = fvrLabels;
            feverStatusLabel = fvrStatus;
            activeHeroPortrait = heroPort;
            activeHeroHeaderText = heroHeader;
            activeHeroHpFill = heroHp;
            activeHeroMpFill = heroMp;
            skillButtons = skButtons;
            skillBorders = skBorders;
            skillIcons = skIcons;
            skillNameLabels = skNames;
            skillCostLabels = skCosts;
            skillComboBadges = skCombos;
            resultPanelRoot = resRoot;
            resultTitleText = resTitle;
            resultSummaryText = resSummary;
            resultRestartButton = resRestart;
        }

        public void AssignTopLeftPartyStatus(TopLeftHeroStatusRow[] rows)
        {
            topLeftPartyRows = rows;
        }

        public void AssignDay6To9References(
            UnityEngine.UI.Button mButton,
            TextMeshProUGUI mLabel,
            UnityEngine.UI.Image fvrBorder,
            TextMeshProUGUI[] skTags,
            SkillCardLongPressHandler[] skLongPress,
            GameObject tooltipRoot,
            TextMeshProUGUI tooltipText,
            TextMeshProUGUI[] meterNames,
            UnityEngine.UI.Image[] meterBars,
            TextMeshProUGUI[] meterVals)
        {
            muteButton = mButton;
            muteButtonLabel = mLabel;
            feverBarBorder = fvrBorder;
            skillTagLabels = skTags;
            skillLongPressHandlers = skLongPress;
            skillTooltipRoot = tooltipRoot;
            skillTooltipText = tooltipText;
            damageMeterNameLabels = meterNames;
            damageMeterBarFills = meterBars;
            damageMeterValueLabels = meterVals;
        }

        public void AssignCommercialUiReferences(UnityEngine.UI.Image[] fvrIcons, UnityEngine.UI.Image? fvrFill)
        {
            feverSlotIcons = fvrIcons;
            feverEnergyFill = fvrFill;
        }
    }
}
