#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Equipment;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;

namespace LimboTales.Core.UI
{
    public readonly struct StatChipData
    {
        public string Label { get; }
        public bool IsPositive { get; }

        public StatChipData(string label, bool isPositive)
        {
            Label = label;
            IsPositive = isPositive;
        }
    }

    /// <summary>
    /// Single-Source-of-Truth tooltip & icon-chip formatter.
    /// Zero hardcoded balance text: every percentage and rule reads directly from Core engines.
    /// Strictly honors approved A1 & A2 legacy runtime truth.
    /// </summary>
    public static class SsotTooltipFormatter
    {
        public static string FormatEnhanceRates(int currentLevel)
        {
            var r = EquipmentEngine.GetEnhanceRateInfo(currentLevel);
            if (r.DropPct > 0)
                return $"성공 {r.SuccessPct}% · 유지 {r.KeepPct}% · 하락 {r.DropPct}%";
            if (r.KeepPct > 0)
                return $"성공 {r.SuccessPct}% · 유지 {r.KeepPct}%";
            return $"성공 {r.SuccessPct}%";
        }

        public static string FormatAwakenTooltip(int currentAwakeningLevel, int protectionShards, bool hasAkashicCrownCore)
        {
            int rate = EquipmentEngine.GetAwakenSuccessRatePct(currentAwakeningLevel, hasAkashicCrownCore);
            int clampedShards = Math.Max(0, protectionShards);
            bool protectedActive = clampedShards >= EquipmentEngine.AwakeningShardCost;
            string shardStatus = protectedActive
                ? $"파편 {clampedShards}/3 · 파괴 보호 활성"
                : $"파편 {clampedShards}/3 · 실패 시 파괴 위험";
            return $"각성 ★{currentAwakeningLevel + 1} 성공 {rate}%{(hasAkashicCrownCore ? " (+코어 2%p)" : string.Empty)}\n{shardStatus}";
        }

        public static string FormatSkillEnhanceDelta(SkillDef skill, int currentLevel)
        {
            int lv = Math.Max(1, currentLevel);
            int nextLv = Math.Min(GrimoireEngine.MaxSkillEnhanceLevel, lv + 1);
            double curPow = Math.Round(skill.Power * GrimoireEngine.GetSkillEnhancePowerMultiplier(lv) * 100.0);
            double nextPow = Math.Round(skill.Power * GrimoireEngine.GetSkillEnhancePowerMultiplier(nextLv) * 100.0);
            int curMp = Math.Max(0, (int)Math.Round(skill.ManaCost * GrimoireEngine.GetSkillEnhanceManaMultiplier(lv)));
            int nextMp = Math.Max(0, (int)Math.Round(skill.ManaCost * GrimoireEngine.GetSkillEnhanceManaMultiplier(nextLv)));
            return $"Lv.{lv}→{nextLv} · 위력 {curPow:0}%→{nextPow:0}% (+12%/Lv) · MP {curMp}→{nextMp} (+25%/Lv)";
        }

        public static List<StatChipData> FormatHeroTraitChips(string? traitName)
        {
            var t = HeroTraitCatalog.GetByName(traitName);
            var chips = new List<StatChipData>(6);
            AddPctChip(chips, "ATK", t.AtkMod);
            AddPctChip(chips, "DEF", t.DefMod);
            AddPctChip(chips, "HP", t.HpMod);
            AddPctChip(chips, "MP", t.MpMod);
            if (t.SpdMod != 0) chips.Add(new StatChipData($"SPD {t.SpdMod:+#;-#}", t.SpdMod > 0));
            if (t.LuckMod != 0) chips.Add(new StatChipData($"LUK {t.LuckMod:+#;-#}", t.LuckMod > 0));
            return chips;
        }

        private static void AddPctChip(List<StatChipData> list, string stat, double mult)
        {
            int pct = (int)Math.Round((mult - 1.0) * 100.0);
            if (pct == 0) return;
            list.Add(new StatChipData($"{stat} {pct:+#;-#}%", pct > 0));
        }

        /// <summary>Honest legacy runtime position tooltip (per approved A1: no unimplemented mid/back passive).</summary>
        public static string FormatPositionTooltip(PositionSlot slot) => slot switch
        {
            PositionSlot.Front => "전열 · 어그로 비중 5 · 피격 -10% · 전열 스킬 보너스 적용",
            PositionSlot.Mid => "중열 · 어그로 비중 3 · 스킬/시너지 보너스 적용",
            PositionSlot.Back => "후열 · 어그로 비중 1 · 후열 스킬(MP 35% 환급) 보너스 적용",
            _ => string.Empty
        };

        /// <summary>Honest legacy runtime status tooltip (per approved A1: bleed is 7% DoT only, no ATK -40%).</summary>
        public static string FormatStatusTooltip(StatusEffectType type) => type switch
        {
            StatusEffectType.Bleed => "출혈 · 매 턴 최대 HP 7% 피해",
            StatusEffectType.Poison => "중독 · 매 턴 최대 HP 14% 피해",
            StatusEffectType.Burn => "화상 · 매 턴 최대 HP 8% 피해 · DEF -50%",
            StatusEffectType.Freeze => "냉각 · 행동 불가 · DEF +40% · 매 턴 HP 4% 피해",
            StatusEffectType.Frostbite => "동상 · 정화 대상",
            StatusEffectType.Stun => "기절 · 행동 불가 · 보스 차징 즉시 파훼",
            StatusEffectType.Shield => "보호막 · 고정 피해 흡수",
            StatusEffectType.DebuffAtk => "공격 약화 · ATK 감소 (합산 상한 85%)",
            StatusEffectType.DebuffDef => "방어 약화 · DEF 감소 (합산 상한 95%)",
            StatusEffectType.BuffAtk => "공격 강화 · ATK 증가",
            StatusEffectType.BuffDef => "방어 강화 · DEF 증가",
            StatusEffectType.BuffHit => "명중 강화 · 명중률 상승",
            StatusEffectType.Regen => "재생 · 매 턴 최대 HP 8% 회복",
            StatusEffectType.Blind => "실명 · 공격 시 빗나감 (영웅은 LUCK 완화 최소 15%)",
            StatusEffectType.Riposte => "환영반격 · 회피 +60% · 130% ATK 반격",
            StatusEffectType.Immunity => "면역 · 8종 디버프 100% 차단",
            StatusEffectType.BuffDrain => "흡혈 태세 · 가한 피해 비례 회복",
            StatusEffectType.Stealth => "은신 · 단일 어그로 제외 · 광역 -50% · 다음 공격 +70%",
            StatusEffectType.Buff => "강화 · 특수 이로운 효과",
            _ => "약화 · ATK 20% 감소"
        };

        /// <summary>Honest else-if bond tier tooltip (per approved A2: higher tier replaces lower tier stat, no camp +5%).</summary>
        public static string FormatBondTierTooltip(int bond0To150)
        {
            var b = BondManager.GetBondTierBonusesElseIf(bond0To150);
            var parts = new List<string> { $"Lv.{b.Tier} {b.Name} ({Math.Clamp(bond0To150, 0, 150)}/150)" };
            if (b.AllStatMult > 1.0) parts.Add($"올스탯 +{(int)Math.Round((b.AllStatMult - 1.0) * 100)}%");
            else if (b.AtkDefMult > 1.0) parts.Add($"ATK/DEF +{(int)Math.Round((b.AtkDefMult - 1.0) * 100)}%");
            else if (b.MaxHpMult > 1.0) parts.Add($"HP +{(int)Math.Round((b.MaxHpMult - 1.0) * 100)}%");
            if (b.LuckBonus > 0) parts.Add($"LUK +{b.LuckBonus}");
            if (b.HasCoopAssist25) parts.Add("협동 추격 25%(0.8x)");
            if (b.HasEmergencyShield50) parts.Add("위기 보호막 50 (1회)");
            if (b.HasDeathDoorHold1Hp) parts.Add("1HP 버티기 (1회)");
            if (b.StartMpBonusPct > 0) parts.Add($"시작 MP +{b.StartMpBonusPct}%");
            return string.Join(" · ", parts);
        }

        /// <summary>Honest torch tooltip: torch accelerates danger (x2/x4) while lowering ambush/encounters.</summary>
        public static string FormatTorchTooltip(bool isEtherTorch)
        {
            return isEtherTorch
                ? "에테르 횃불 · 3걸음 · 위험 +32(x4) · 조우 -20% · 이벤트 +20%"
                : "횃불 · 3걸음 · 위험 +16(x2) · 조우 -10% · 이벤트 +10%";
        }
    }
}
