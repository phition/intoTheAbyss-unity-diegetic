#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Data;
using LimboTales.Core.Models;
using UnityEngine;
using UnityEngine.Rendering;

namespace LimboTales.Data
{
    [Serializable]
    public sealed class UnitVisualEntry
    {
        public string unitId = string.Empty;
        public Sprite[] idleFrames = Array.Empty<Sprite>();
        public Sprite[] attackFrames = Array.Empty<Sprite>();
        public Sprite? hitFrame;
        public Sprite? deathFrame;
        public Sprite? portrait;
        public Color themeColor = Color.white;
        public bool isBossSize;
    }

    [Serializable]
    public sealed class SkillIconEntry
    {
        public string skillId = string.Empty;
        public Sprite? icon;
    }

    [Serializable]
    public sealed class ComboVfxEntry
    {
        public string comboId = string.Empty;
        public Sprite[] frames = Array.Empty<Sprite>();
    }

    [Serializable]
    public sealed class SkillVfxEntry
    {
        public string vfxKey = string.Empty;
        public Sprite[] frames = Array.Empty<Sprite>();
    }

    [Serializable]
    public sealed class SfxClipEntry
    {
        public string sfxKey = string.Empty;
        public AudioClip? clip;
    }

    [Serializable]
    public sealed class UiIconEntry
    {
        public string key = string.Empty;
        public Sprite? icon;
    }

    [CreateAssetMenu(fileName = "PrototypeDataAsset", menuName = "LimboTales/Prototype Data Asset")]
    public sealed class PrototypeDataAsset : ScriptableObject
    {
        [Header("Extracted JSON Data")]
        public TextAsset? classesJson;
        public TextAsset? monstersJson;
        public TextAsset? combosJson;
        public TextAsset? feverJson;
        public TextAsset? skillBooksJson;
        public TextAsset? ancestralBlessingsJson;
        public TextAsset? equipmentJson;
        public TextAsset? synergiesJson;
        public TextAsset? skillRecipesJson;
        public TextAsset? floorEventsJson;
        public TextAsset? campBanterJson;
        public TextAsset? questsJson;
        public TextAsset? codexJson;

        [Header("Unit Visual Definitions")]
        public List<UnitVisualEntry> unitVisuals = new List<UnitVisualEntry>();
        public List<SkillIconEntry> skillIcons = new List<SkillIconEntry>();

        [Header("Shared Pixel Art & Shader Resources")]
        public Material? hitFlashMaterial;
        public Sprite? whitePixelSprite;
        public Sprite? shadowSprite;
        public Sprite? turnRingSprite;
        public Sprite? chargePipSprite;
        public Sprite[] slashVfxFrames = Array.Empty<Sprite>();
        public Sprite? cutinSpeedlinesSprite;
        public List<ComboVfxEntry> comboVfxList = new List<ComboVfxEntry>();
        public List<SkillVfxEntry> skillVfxList = new List<SkillVfxEntry>();

        [Header("Audio Resources (Day 6)")]
        public AudioClip? battleBgm;
        public AudioClip? bossEnrageBgm;
        public AudioClip? explorationBgm;
        public List<SfxClipEntry> sfxClips = new List<SfxClipEntry>();

        [Header("Exploration & Multi-Floor Assets (Phase 1-2)")]
        public Sprite[] floorBackgrounds = new Sprite[10];
        public Sprite? corridorFloorSprite;
        public Sprite? corridorAltarSprite;
        public Sprite? corridorChestSprite;
        public Sprite? corridorBossPortalSprite;
        public Sprite? corridorDarkEyesSprite;

        [Header("Citadel Hub Assets (Sprint 1-3)")]
        public Sprite? citadelBackgroundSprite;
        public AudioClip? citadelBgm;
        public Sprite? citadelPlazaFloorSprite;
        public Sprite[] citadelBonfireFrames = Array.Empty<Sprite>();
        public Sprite? citadelBuildingProdSprite;
        public Sprite? citadelBuildingMilitarySprite;
        public Sprite? citadelBuildingOuterSprite;
        public Sprite? citadelRuinLockedSprite;

        [Tooltip("Order: 0=Freeze, 1=Bleed, 2=Poison, 3=Burn, 4=DebuffDef, 5=DebuffAtk, 6=Stun, 7=Shield")]
        public Sprite[] statusIcons = Array.Empty<Sprite>();

        [Header("Stage 1 Visual Polish Assets")]
        public Sprite? gothicPanelSprite;
        public Sprite? gothicCardSprite;
        public Sprite? gothicButtonSprite;
        public Sprite? gothicModalSprite;
        public Material? livePortraitMaterial;
        public VolumeProfile? postProcessProfile;

        [Header("Stage 2 Visual Polish Assets")]
        public Material? reactivePentagramMaterial;
        public Sprite? vfxShockwaveRingSprite;
        public Sprite? vfxScorchDecalSprite;
        public Sprite? vfxPixelShardSprite;
        public Sprite? corridorFogSprite;
        public Sprite[] citadelProdTierSprites = new Sprite[3];
        public Sprite[] citadelMilitaryTierSprites = new Sprite[3];
        public Sprite[] citadelOuterTierSprites = new Sprite[3];

        [Header("Commercial UI Kit Assets")]
        public Sprite? uiCtaGoldSprite;
        public Sprite? uiCtaCrimsonSprite;
        public Sprite? uiStoneBtnSprite;
        public Sprite? uiPillCapsuleSprite;
        public Sprite? uiArchCardSprite;
        public Sprite? uiGemSocketSprite;
        public Sprite? uiPortraitRingSprite;
        public Sprite? uiGlassBarSprite;
        public Sprite? uiTorchGaugeFrameSprite;
        public List<UiIconEntry> uiIcons = new List<UiIconEntry>();

        [Header("Phase 3 Boss Intro Media (Floors 1-9 Video, 1-10 Poster)")]
        public UnityEngine.Video.VideoClip?[] bossIntroVideos = new UnityEngine.Video.VideoClip?[9];
        public Sprite?[] bossPosterSprites = new Sprite?[10];

        public UnityEngine.Video.VideoClip? GetBossIntroVideo(int floor)
        {
            int idx = Mathf.Clamp(floor - 1, 0, bossIntroVideos.Length - 1);
            return floor >= 1 && floor <= bossIntroVideos.Length ? bossIntroVideos[idx] : null;
        }

        public Sprite? GetBossPosterSprite(int floor)
        {
            int idx = Mathf.Clamp(floor - 1, 0, bossPosterSprites.Length - 1);
            return floor >= 1 && floor <= bossPosterSprites.Length ? bossPosterSprites[idx] : null;
        }

        public PrototypeDataBundle LoadCoreBundle()
        {
            if (classesJson == null || monstersJson == null || combosJson == null || feverJson == null)
            {
                throw new InvalidOperationException("PrototypeDataAsset is missing one or more required JSON TextAssets.");
            }

            return PrototypeDataLoader.LoadFromJsonStrings(
                classesJson.text,
                monstersJson.text,
                combosJson.text,
                feverJson.text,
                skillBooksJson != null ? skillBooksJson.text : null,
                ancestralBlessingsJson != null ? ancestralBlessingsJson.text : null,
                equipmentJson != null ? equipmentJson.text : null,
                synergiesJson != null ? synergiesJson.text : null,
                skillRecipesJson != null ? skillRecipesJson.text : null,
                floorEventsJson != null ? floorEventsJson.text : null,
                campBanterJson != null ? campBanterJson.text : null,
                questsJson != null ? questsJson.text : null,
                codexJson != null ? codexJson.text : null);
        }

        public Sprite? GetFloorBackground(int floor)
        {
            if (floorBackgrounds == null || floorBackgrounds.Length == 0) return null;
            int idx = Mathf.Clamp(floor - 1, 0, floorBackgrounds.Length - 1);
            return floorBackgrounds[idx];
        }

        public UnitVisualEntry? FindUnitVisual(string unitId)
        {
            for (int i = 0; i < unitVisuals.Count; i++)
            {
                if (string.Equals(unitVisuals[i].unitId, unitId, StringComparison.OrdinalIgnoreCase))
                {
                    return unitVisuals[i];
                }
            }

            // Phase 1 fallback mapping for Floor 1-5 monsters / additional classes
            if (!string.IsNullOrEmpty(unitId))
            {
                string lower = unitId.ToLowerInvariant();
                string fallbackId =
                    lower.StartsWith("boss_") || lower.Contains("overlord") || lower.Contains("nemesis") ? "monster_void_overlord" :
                    (lower.Contains("knight") || lower.Contains("golem") || lower.Contains("revenant") || lower.Contains("necromancer") || lower.Contains("ghoul") || lower.Contains("guardian") || lower.Contains("gargoyle")) ? "monster_dread_knight" :
                    lower.StartsWith("monster_") ? "monster_stalker" :
                    (lower.Contains("assassin") || lower.Contains("rogue") || lower.Contains("shadow") || lower.Contains("duelist")) ? "assassin" :
                    (lower.Contains("mage") || lower.Contains("element") || lower.Contains("scholar") || lower.Contains("chrono")) ? "elementalist" :
                    "paladin";

                for (int i = 0; i < unitVisuals.Count; i++)
                {
                    if (string.Equals(unitVisuals[i].unitId, fallbackId, StringComparison.OrdinalIgnoreCase))
                    {
                        return unitVisuals[i];
                    }
                }
            }
            return null;
        }

        public Sprite? FindSkillIcon(string skillId)
        {
            for (int i = 0; i < skillIcons.Count; i++)
            {
                if (string.Equals(skillIcons[i].skillId, skillId, StringComparison.OrdinalIgnoreCase))
                {
                    return skillIcons[i].icon;
                }
            }
            return null;
        }

        public Sprite? FindUiIcon(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < uiIcons.Count; i++)
            {
                if (string.Equals(uiIcons[i].key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return uiIcons[i].icon;
                }
            }
            return null;
        }

        public Sprite[]? FindComboVfx(string comboId)
        {
            if (string.IsNullOrEmpty(comboId)) return null;
            for (int i = 0; i < comboVfxList.Count; i++)
            {
                if (string.Equals(comboVfxList[i].comboId, comboId, StringComparison.OrdinalIgnoreCase))
                {
                    return comboVfxList[i].frames;
                }
            }

            // Element-matched fallback for all 16 ComboRuleDef entries
            string fallbackVfx = comboId.ToLowerInvariant() switch
            {
                "divine_retribution" or "holy_conflagration" => "divine_smite",
                "inferno_burst" or "thermal_compression" => "meteor_orb",
                "superconduct" or "thunder_tempest" => "lightning",
                "blood_feast" or "soul_harvest" => "blood_claw",
                "marked_execution" or "shadow_cull" => "dark_slash",
                "neuro_paralysis" or "acidic_meltdown" => "catalytic_venom",
                _ => "stance_collapse"
            };
            var mappedSkill = FindSkillVfx(fallbackVfx);
            if (mappedSkill != null && mappedSkill.Length > 0) return mappedSkill;
            for (int i = 0; i < comboVfxList.Count; i++)
            {
                if (string.Equals(comboVfxList[i].comboId, fallbackVfx, StringComparison.OrdinalIgnoreCase))
                {
                    return comboVfxList[i].frames;
                }
            }
            return slashVfxFrames.Length > 0 ? slashVfxFrames : null;
        }

        public Sprite[]? FindSkillVfx(string vfxKey)
        {
            if (string.IsNullOrEmpty(vfxKey)) return null;
            for (int i = 0; i < skillVfxList.Count; i++)
            {
                if (string.Equals(skillVfxList[i].vfxKey, vfxKey, StringComparison.OrdinalIgnoreCase))
                {
                    return skillVfxList[i].frames;
                }
            }
            return null;
        }

        public AudioClip? FindSfxClip(string sfxKey)
        {
            if (string.IsNullOrEmpty(sfxKey)) return null;
            for (int i = 0; i < sfxClips.Count; i++)
            {
                if (string.Equals(sfxClips[i].sfxKey, sfxKey, StringComparison.OrdinalIgnoreCase))
                {
                    return sfxClips[i].clip;
                }
            }
            return null;
        }

        public Sprite? GetStatusIcon(StatusEffectType type)
        {
            if (statusIcons == null || statusIcons.Length == 0) return null;
            int idx = type switch
            {
                StatusEffectType.Freeze or StatusEffectType.Frostbite => 0,
                StatusEffectType.Bleed => 1,
                StatusEffectType.Poison => 2,
                StatusEffectType.Burn => 3,
                StatusEffectType.DebuffDef => 4,
                StatusEffectType.DebuffAtk or StatusEffectType.Debuff or StatusEffectType.Blind => 5,
                StatusEffectType.Stun => 6,
                StatusEffectType.Shield or StatusEffectType.Immunity or StatusEffectType.BuffDef or StatusEffectType.BuffAtk or StatusEffectType.Buff or StatusEffectType.BuffHit or StatusEffectType.Riposte or StatusEffectType.Regen or StatusEffectType.BuffDrain => 7,
                _ => -1
            };

            return idx >= 0 && idx < statusIcons.Length ? statusIcons[idx] : null;
        }
    }
}
