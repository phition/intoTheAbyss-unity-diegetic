#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Models;

namespace LimboTales.Core.Combat
{
    public enum WeeklyFeverRule
    {
        Standard = 0,   // Burst > Trick > Guard > Burst
        Inverted = 1,   // Guard > Trick > Burst > Guard
        Disruption = 2  // Trick > Burst > Guard > Trick
    }

    /// <summary>
    /// Manages the 5-slot Fever Momentum badge bar and evaluates the 12 Fever Synergies.
    /// Faithfully mirrors src/utils/feverUtils.ts.
    /// </summary>
    public sealed class FeverSystem
    {
        private readonly FeverConfigDef _config;
        private readonly List<FeverBadgeType> _badges = new List<FeverBadgeType>(5);
        private readonly Dictionary<FeverBadgeType, int> _weights = new Dictionary<FeverBadgeType, int>();
        private readonly Dictionary<string, FeverSynergyDef> _synergyById = new Dictionary<string, FeverSynergyDef>(StringComparer.Ordinal);

        public FeverSystem(FeverConfigDef? config = null)
        {
            _config = config ?? CreateDefaultConfig();
            for (int i = 0; i < _config.Badges.Count; i++)
            {
                _weights[_config.Badges[i].Type] = _config.Badges[i].Weight;
            }
            for (int i = 0; i < _config.Synergies.Count; i++)
            {
                _synergyById[_config.Synergies[i].Id] = _config.Synergies[i];
            }
        }

        public int MaxSlots => _config.MaxSlots > 0 ? _config.MaxSlots : 5;
        public IReadOnlyList<FeverBadgeType> Badges => _badges;
        public bool IsReady => _badges.Count >= MaxSlots;

        public static WeeklyFeverRule GetWeeklyRule(int weekNumber)
        {
            int mod = ((weekNumber % 3) + 3) % 3;
            return (WeeklyFeverRule)mod;
        }

        public static int CompareAffinities(FeverAffinity a, FeverAffinity b, WeeklyFeverRule rule)
        {
            if (a == b) return 0;
            if (a == FeverAffinity.Joker) return 1;
            if (b == FeverAffinity.Joker) return -1;
            if (a == FeverAffinity.Neutral) return -1;
            if (b == FeverAffinity.Neutral) return 1;

            bool aWins = rule switch
            {
                WeeklyFeverRule.Standard =>
                    (a == FeverAffinity.Burst && b == FeverAffinity.Trick) ||
                    (a == FeverAffinity.Trick && b == FeverAffinity.Guard) ||
                    (a == FeverAffinity.Guard && b == FeverAffinity.Burst),
                WeeklyFeverRule.Inverted =>
                    (a == FeverAffinity.Guard && b == FeverAffinity.Trick) ||
                    (a == FeverAffinity.Trick && b == FeverAffinity.Burst) ||
                    (a == FeverAffinity.Burst && b == FeverAffinity.Guard),
                _ =>
                    (a == FeverAffinity.Trick && b == FeverAffinity.Burst) ||
                    (a == FeverAffinity.Burst && b == FeverAffinity.Guard) ||
                    (a == FeverAffinity.Guard && b == FeverAffinity.Trick)
            };
            return aWins ? 1 : -1;
        }

        /// <summary>
        /// Canonical PvP/clash Fever resolution priority:
        /// Joker (global win, Joker vs Joker = 0 clash) > non-Neutral vs Neutral > Weekly RPS > HandRank > PowerMult > TotalScore > 0 (clash).
        /// </summary>
        public static int ResolveFeverClash(FeverSynergyResult a, FeverSynergyResult b, int weekNumber)
        {
            if (a.Affinity == FeverAffinity.Joker && b.Affinity == FeverAffinity.Joker) return 0;
            if (a.Affinity == FeverAffinity.Joker) return 1;
            if (b.Affinity == FeverAffinity.Joker) return -1;

            bool aNeutral = a.Affinity == FeverAffinity.Neutral;
            bool bNeutral = b.Affinity == FeverAffinity.Neutral;
            if (aNeutral != bNeutral) return aNeutral ? -1 : 1;

            int rps = CompareAffinities(a.Affinity, b.Affinity, GetWeeklyRule(weekNumber));
            if (rps != 0) return rps;

            if (a.HandRank != b.HandRank) return a.HandRank > b.HandRank ? 1 : -1;
            if (Math.Abs(a.PowerMult - b.PowerMult) > 0.0001) return a.PowerMult > b.PowerMult ? 1 : -1;
            if (a.TotalScore != b.TotalScore) return a.TotalScore > b.TotalScore ? 1 : -1;
            return 0;
        }

        public static string GetWeeklyRuleLabel(int weekNumber) => GetWeeklyRule(weekNumber) switch
        {
            WeeklyFeverRule.Standard => "폭발>책략>수호",
            WeeklyFeverRule.Inverted => "수호>책략>폭발",
            _ => "책략>폭발>수호"
        };

        public static string GetWeeklyAffinityArrow(FeverAffinity affinity, int weekNumber)
        {
            var rule = GetWeeklyRule(weekNumber);
            if (affinity == FeverAffinity.Joker) return "만능 우세 ▲";
            if (affinity == FeverAffinity.Neutral) return "중립";

            string affName = affinity switch
            {
                FeverAffinity.Burst => "폭발",
                FeverAffinity.Guard => "수호",
                FeverAffinity.Trick => "책략",
                _ => "중립"
            };
            FeverAffinity beats = rule switch
            {
                WeeklyFeverRule.Standard => affinity == FeverAffinity.Burst ? FeverAffinity.Trick : (affinity == FeverAffinity.Trick ? FeverAffinity.Guard : FeverAffinity.Burst),
                WeeklyFeverRule.Inverted => affinity == FeverAffinity.Guard ? FeverAffinity.Trick : (affinity == FeverAffinity.Trick ? FeverAffinity.Burst : FeverAffinity.Guard),
                _ => affinity == FeverAffinity.Trick ? FeverAffinity.Burst : (affinity == FeverAffinity.Burst ? FeverAffinity.Guard : FeverAffinity.Trick)
            };
            string beatsName = beats switch
            {
                FeverAffinity.Burst => "폭발",
                FeverAffinity.Guard => "수호",
                _ => "책략"
            };
            return $"{affName} ▲ {beatsName}";
        }

        public bool AddBadge(FeverBadgeType badge)
        {
            if (_badges.Count >= MaxSlots)
            {
                return false;
            }
            _badges.Add(badge);
            return true;
        }

        /// <summary>
        /// Canonical 5-slot FIFO rolling queue: when full, evicts slot 0 and appends the new badge.
        /// Returns the evicted badge so HUD animations can pop the leftmost gem off the rail.
        /// </summary>
        public FeverBadgeType? AddBadgeFifo(FeverBadgeType badge)
        {
            FeverBadgeType? evicted = null;
            if (_badges.Count >= MaxSlots)
            {
                evicted = _badges[0];
                _badges.RemoveAt(0);
            }
            _badges.Add(badge);
            return evicted;
        }

        public void Clear()
        {
            _badges.Clear();
        }

        public int CalculateBadgeScore(IEnumerable<FeverBadgeType> badges)
        {
            int sum = 0;
            foreach (var b in badges)
            {
                sum += _weights.TryGetValue(b, out int w) ? w : 10;
            }
            return sum;
        }

        public FeverSynergyResult EvaluateSynergy(IReadOnlyList<CombatUnitState>? party = null)
        {
            return EvaluateSynergyForBadges(_badges, party);
        }

        public FeverSynergyResult? ConsumeAndEvaluate(IReadOnlyList<CombatUnitState>? party = null)
        {
            if (!IsReady) return null;
            var result = EvaluateSynergyForBadges(_badges, party);
            _badges.Clear();
            return result;
        }

        public FeverStateSnapshot GetSnapshot(IReadOnlyList<CombatUnitState>? party = null)
        {
            return new FeverStateSnapshot
            {
                MaxSlots = MaxSlots,
                Badges = new List<FeverBadgeType>(_badges),
                PreviewSynergy = _badges.Count > 0 ? EvaluateSynergy(party) : null
            };
        }

        public FeverSynergyResult EvaluateSynergyForBadges(
            IReadOnlyList<FeverBadgeType> badges,
            IReadOnlyList<CombatUnitState>? party = null)
        {
            var counts = new Dictionary<FeverBadgeType, int>();
            foreach (FeverBadgeType t in Enum.GetValues(typeof(FeverBadgeType)))
            {
                counts[t] = 0;
            }

            int totalBadges = badges?.Count ?? 0;
            if (badges != null)
            {
                for (int i = 0; i < badges.Count; i++)
                {
                    counts[badges[i]]++;
                }
            }

            int distinctCount = 0;
            foreach (var kv in counts)
            {
                if (kv.Value > 0) distinctCount++;
            }

            bool hasFallenHero = false;
            bool hasDyingHero = false;
            if (party != null)
            {
                for (int i = 0; i < party.Count; i++)
                {
                    var h = party[i];
                    if (h.CurrentHp <= 0) hasFallenHero = true;
                    else if ((double)h.CurrentHp / Math.Max(1, h.MaxHp) <= 0.35) hasDyingHero = true;
                }
            }

            int totalScore = badges != null ? CalculateBadgeScore(badges) : 0;

            // Exact evaluation priority order from src/utils/feverUtils.ts
            if (counts[FeverBadgeType.Guard] >= 2 && counts[FeverBadgeType.Heal] >= 3)
            {
                var res = FromDef("miracle_resurrection", totalScore, "사망 아군 1인 30% 부활 및 적 전체 신성 공격");
                res.ReviveFallen = hasFallenHero;
                res.PartyHealPct = hasFallenHero ? 0 : 0.30;
                return res;
            }

            if (counts[FeverBadgeType.Guard] >= 4)
            {
                return FromDef("iron_bulwark", totalScore, "파티 전원 최대 HP 25% 에테르 보호막 전개");
            }

            if (counts[FeverBadgeType.Heal] >= 3)
            {
                var res = FromDef("divine_sanctuary", totalScore, "파티 전원 HP 50% 회복 및 1턴 면역");
                res.ReviveFallen = hasFallenHero || hasDyingHero;
                return res;
            }

            if (counts[FeverBadgeType.Guard] >= 3 || (counts[FeverBadgeType.Guard] + counts[FeverBadgeType.Heal] >= 3))
            {
                var res = FromDef("miracle_revive", totalScore, "사망 아군 1인 HP 10% 부활 & 생존 아군 HP 50% 회복");
                res.ReviveFallen = hasFallenHero || hasDyingHero;
                return res;
            }

            if (counts[FeverBadgeType.Extra] >= 4)
            {
                return FromDef("extra_onslaught", totalScore, "적 전체 확장 + 위력 +50% + 치명타 +50%");
            }

            if (counts[FeverBadgeType.Evade] >= 3)
            {
                return FromDef("mirage_evasion", totalScore, "명중력 +50% & 2턴 환영 반격 결계");
            }

            if (counts[FeverBadgeType.Crit] >= 3 || (counts[FeverBadgeType.Crit] >= 2 && counts[FeverBadgeType.Extra] >= 2))
            {
                return FromDef("flurry_overdrive", totalScore, "방어력 50% 관통 + 확정 치명타 + 치명타 피해 +30%");
            }

            if (counts[FeverBadgeType.Assist] >= 3 || (counts[FeverBadgeType.Assist] >= 2 && counts[FeverBadgeType.Extra] >= 2))
            {
                return FromDef("total_assault", totalScore, "적 전체 확장 + 위력 +60% + 방어 관통 40%");
            }

            if (counts[FeverBadgeType.Guard] >= 2 && counts[FeverBadgeType.Counter] >= 2)
            {
                return FromDef("immortal_bastion", totalScore, "최대 HP 30% 보호막 + 2턴 환영 반격 결계");
            }

            if (distinctCount >= 5 && totalBadges >= 5)
            {
                return FromDef("grand_maestro", totalScore, "위력 +80%, 치명타 +50%, 관통 50%, MP +30%, 적 전체 1턴 기절");
            }

            if (counts[FeverBadgeType.Counter] >= 2 || counts[FeverBadgeType.Break] >= 2)
            {
                return FromDef("vampiric_requiem", totalScore, "가한 피해 100% 흡혈 회복 + HP 25% 보호막");
            }

            // Fallback: Tactical Burst scaled dynamically by badge counts
            var scale = _config.TacticalBurstScaling;
            double basePower = Math.Round(1.0 + counts[FeverBadgeType.Assist] * scale.AssistPowerPerBadge + counts[FeverBadgeType.Extra] * scale.ExtraPowerPerBadge, 2);
            double baseCrit = Math.Round(counts[FeverBadgeType.Crit] * scale.CritRatePerBadge, 2);
            double basePen = Math.Round(counts[FeverBadgeType.Break] * scale.BreakPenPerBadge + counts[FeverBadgeType.Counter] * scale.CounterPenPerBadge, 2);
            double baseShield = Math.Round(counts[FeverBadgeType.Guard] * scale.GuardShieldPerBadge, 2);
            double baseLifesteal = Math.Round(scale.BaseLifestealPct + counts[FeverBadgeType.Heal] * scale.HealLifestealPerBadge, 2);
            int baseRiposte = counts[FeverBadgeType.Evade] >= scale.EvadeRiposteMinCount ? 1 : 0;

            var fallback = FromDef("tactical_burst", totalScore, "전술 파동 발동");
            fallback.PowerMult = basePower;
            fallback.CritRateBonus = baseCrit;
            fallback.CritDamageBonus = scale.BaseCritDamageBonus;
            fallback.ArmorPenetration = basePen;
            fallback.PartyShieldPct = baseShield;
            fallback.LifestealPct = baseLifesteal;
            fallback.RiposteTurns = baseRiposte;
            return fallback;
        }

        private FeverSynergyResult FromDef(string id, int totalScore, string fallbackSummary)
        {
            if (_synergyById.TryGetValue(id, out var def))
            {
                return new FeverSynergyResult
                {
                    Id = def.Id,
                    Name = def.Name,
                    SubTitle = def.SubTitle,
                    Icon = def.Icon,
                    Color = def.Color,
                    Summary = string.IsNullOrEmpty(def.Summary) ? fallbackSummary : def.Summary,
                    Affinity = def.Affinity,
                    HandRank = def.HandRank,
                    TotalScore = totalScore,
                    PowerMult = def.PowerMult,
                    CritRateBonus = def.CritRateBonus,
                    CritDamageBonus = def.CritDamageBonus,
                    ArmorPenetration = def.ArmorPenetration,
                    IsForceAoe = def.IsForceAoe,
                    LifestealPct = def.LifestealPct,
                    PartyShieldPct = def.PartyShieldPct,
                    ReviveFallen = def.ReviveFallen,
                    ReviveHpPct = def.ReviveHpPct,
                    ReviveSingle = def.ReviveSingle,
                    PartyFullHeal = def.PartyFullHeal,
                    PartyHealPct = def.PartyHealPct,
                    CleanseDebuffs = def.CleanseDebuffs,
                    ImmunityTurns = def.ImmunityTurns,
                    RiposteTurns = def.RiposteTurns,
                    StunTurns = def.StunTurns,
                    RechargePartyMp = def.RechargePartyMp,
                    RechargePartyMpPct = def.RechargePartyMpPct,
                    HitRateBonus = def.HitRateBonus
                };
            }

            return new FeverSynergyResult
            {
                Id = id,
                Name = id,
                Summary = fallbackSummary,
                TotalScore = totalScore,
                PowerMult = 1.3
            };
        }

        private static FeverConfigDef CreateDefaultConfig()
        {
            return new FeverConfigDef
            {
                MaxSlots = 5,
                Badges = new List<FeverBadgeMeta>
                {
                    new FeverBadgeMeta { Type = FeverBadgeType.Extra, Weight = 35, ShortLabel = "EXTRA" },
                    new FeverBadgeMeta { Type = FeverBadgeType.Counter, Weight = 30, ShortLabel = "COUNTER" },
                    new FeverBadgeMeta { Type = FeverBadgeType.Crit, Weight = 25, ShortLabel = "CRIT" },
                    new FeverBadgeMeta { Type = FeverBadgeType.Break, Weight = 20, ShortLabel = "BREAK" },
                    new FeverBadgeMeta { Type = FeverBadgeType.Guard, Weight = 15, ShortLabel = "GUARD" },
                    new FeverBadgeMeta { Type = FeverBadgeType.Assist, Weight = 15, ShortLabel = "ASSIST" },
                    new FeverBadgeMeta { Type = FeverBadgeType.Heal, Weight = 10, ShortLabel = "HEAL" },
                    new FeverBadgeMeta { Type = FeverBadgeType.Evade, Weight = 10, ShortLabel = "EVADE" }
                },
                Synergies = new List<FeverSynergyDef>
                {
                    new FeverSynergyDef { Id = "miracle_resurrection", Name = "기적의 소생", Affinity = FeverAffinity.Guard, HandRank = 3, PowerMult = 1.4, CritRateBonus = 0.15, CritDamageBonus = 0.2, ArmorPenetration = 0.2, LifestealPct = 0.3, ReviveFallen = true, ReviveHpPct = 0.3, ReviveSingle = true, CleanseDebuffs = true, ImmunityTurns = 1 },
                    new FeverSynergyDef { Id = "iron_bulwark", Name = "철벽 수호", Affinity = FeverAffinity.Guard, HandRank = 4, PowerMult = 1.35, CritRateBonus = 0.15, CritDamageBonus = 0.25, PartyShieldPct = 0.25 },
                    new FeverSynergyDef { Id = "divine_sanctuary", Name = "신성 성역", Affinity = FeverAffinity.Guard, HandRank = 3, PowerMult = 1.35, CritRateBonus = 0.15, CritDamageBonus = 0.25, ArmorPenetration = 0.15, LifestealPct = 0.2, PartyShieldPct = 0.15, ReviveFallen = true, ReviveHpPct = 0.10, ReviveSingle = true, PartyHealPct = 0.50, CleanseDebuffs = true, ImmunityTurns = 1 },
                    new FeverSynergyDef { Id = "miracle_revive", Name = "기사회생", Affinity = FeverAffinity.Guard, HandRank = 2, PowerMult = 1.3, CritRateBonus = 0.15, CritDamageBonus = 0.2, ArmorPenetration = 0.15, LifestealPct = 0.2, ReviveFallen = true, ReviveHpPct = 0.10, ReviveSingle = true, PartyHealPct = 0.50, CleanseDebuffs = true, ImmunityTurns = 1 },
                    new FeverSynergyDef { Id = "extra_onslaught", Name = "연격 폭풍", Affinity = FeverAffinity.Burst, HandRank = 4, PowerMult = 1.5, CritRateBonus = 0.50, CritDamageBonus = 0.50, ArmorPenetration = 0.35, IsForceAoe = true, LifestealPct = 0.15 },
                    new FeverSynergyDef { Id = "mirage_evasion", Name = "환영 신기루", Affinity = FeverAffinity.Trick, HandRank = 2, PowerMult = 1.35, CritRateBonus = 0.20, CritDamageBonus = 0.30, ArmorPenetration = 0.25, LifestealPct = 0.15, CleanseDebuffs = true, ImmunityTurns = 1, RiposteTurns = 2, HitRateBonus = 0.50 },
                    new FeverSynergyDef { Id = "flurry_overdrive", Name = "질풍노도", Affinity = FeverAffinity.Burst, HandRank = 2, PowerMult = 1.5, CritRateBonus = 1.0, CritDamageBonus = 0.3, ArmorPenetration = 0.5, LifestealPct = 0.2 },
                    new FeverSynergyDef { Id = "total_assault", Name = "총력 섬멸", Affinity = FeverAffinity.Burst, HandRank = 2, PowerMult = 1.6, CritRateBonus = 0.3, CritDamageBonus = 0.5, ArmorPenetration = 0.4, IsForceAoe = true, LifestealPct = 0.15 },
                    new FeverSynergyDef { Id = "immortal_bastion", Name = "불멸의 요새", Affinity = FeverAffinity.Guard, HandRank = 2, PowerMult = 1.4, CritRateBonus = 0.2, CritDamageBonus = 0.3, ArmorPenetration = 0.3, LifestealPct = 0.2, PartyShieldPct = 0.30, CleanseDebuffs = true, ImmunityTurns = 1, RiposteTurns = 2 },
                    new FeverSynergyDef { Id = "grand_maestro", Name = "전술의 극의", Affinity = FeverAffinity.Joker, HandRank = 5, PowerMult = 1.8, CritRateBonus = 0.5, CritDamageBonus = 0.8, ArmorPenetration = 0.5, IsForceAoe = true, LifestealPct = 0.3, PartyShieldPct = 0.3, CleanseDebuffs = true, ImmunityTurns = 1, RiposteTurns = 1, StunTurns = 1, RechargePartyMpPct = 0.30 },
                    new FeverSynergyDef { Id = "vampiric_requiem", Name = "흡혈 진혼곡", Affinity = FeverAffinity.Trick, HandRank = 1, PowerMult = 1.5, CritRateBonus = 0.25, CritDamageBonus = 0.5, ArmorPenetration = 0.35, LifestealPct = 1.0, PartyShieldPct = 0.25, RiposteTurns = 1 },
                    new FeverSynergyDef { Id = "tactical_burst", Name = "전술 파동", Affinity = FeverAffinity.Neutral, HandRank = 0, PowerMult = 1.0, CritDamageBonus = 0.4, LifestealPct = 0.2 }
                }
            };
        }
    }
}
