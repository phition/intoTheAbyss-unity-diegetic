using System;
using System.Collections.Generic;

namespace LimboTales.Core.Models
{
    public interface IRandomProvider
    {
        double NextDouble();
        int NextInt(int minInclusive, int maxExclusive);
    }

    public sealed class SystemRandomProvider : IRandomProvider
    {
        private readonly Random _rng = new Random();
        public double NextDouble() => _rng.NextDouble();
        public int NextInt(int minInclusive, int maxExclusive) => _rng.Next(minInclusive, maxExclusive);
    }

    public sealed class SeededRandomProvider : IRandomProvider
    {
        private readonly Random _rng;
        public SeededRandomProvider(int seed)
        {
            _rng = new Random(seed);
        }
        public double NextDouble() => _rng.NextDouble();
        public int NextInt(int minInclusive, int maxExclusive) => _rng.Next(minInclusive, maxExclusive);
    }

    public sealed class CombatConfig
    {
        public int DungeonFloor { get; set; } = 1;
        public int DrConstant { get; set; } = 300;
        public int BasicAttackMpGain { get; set; } = 8; // GDD Section 3.5: basic attack restores MP+8
        public double FrontlineGuardChance { get; set; } = 0.25; // Prototype frontline guard intervention chance
        public bool BossCanChargeSolo { get; set; } = true;
        public double BossChargeProbability { get; set; } = 0.55;
        public bool AllowMidBattlePhase2Enrage { get; set; } = true; // Set false in CreateLegacyCanonical() per approved A1
        public bool IsOvercharged { get; set; }
        public bool UseFifoFeverQueue { get; set; }
        public bool EnableCanonicalBossIntercept { get; set; }
        public bool EnableEnemyStatusCombos { get; set; }
        public bool EnableCanonicalBattleProcs { get; set; }
        public int CurrentWeekNumber { get; set; } = 1;
        public int MaxTurnsGuard { get; set; } = 200;

        public static CombatConfig CreateLegacyCanonical(int floor, bool isOvercharged = false, int weekNumber = 1)
        {
            return new CombatConfig
            {
                DungeonFloor = floor,
                DrConstant = floor <= 5 ? 300 : (floor <= 10 ? 500 : 800),
                BasicAttackMpGain = 8,
                BossCanChargeSolo = false,
                BossChargeProbability = 0.55,
                AllowMidBattlePhase2Enrage = false,
                IsOvercharged = isOvercharged,
                UseFifoFeverQueue = true,
                EnableCanonicalBossIntercept = true,
                EnableEnemyStatusCombos = true,
                EnableCanonicalBattleProcs = true,
                CurrentWeekNumber = weekNumber
            };
        }
    }

    public sealed class CombatEvent
    {
        public CombatEventType Type { get; set; }
        public int Round { get; set; }
        public int TurnIndex { get; set; }
        public string ActorId { get; set; } = string.Empty;
        public string TargetId { get; set; } = string.Empty;
        public string SkillId { get; set; } = string.Empty;
        public int Value { get; set; }
        public int SecondaryValue { get; set; }
        public bool IsCrit { get; set; }
        public bool IsBlock { get; set; }
        public StatusEffectType? StatusType { get; set; }
        public FeverBadgeType? FeverBadge { get; set; }
        public string ComboId { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    public sealed class TurnTimelineEntry
    {
        public string UnitId { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public UnitSide Side { get; set; }
        public PositionSlot Position { get; set; }
        public int Spd { get; set; }
        public bool IsAlive { get; set; }
        public bool IsCurrentTurn { get; set; }
    }

    public sealed class BattleResultSummary
    {
        public BattleOutcome Outcome { get; set; }
        public int TotalRounds { get; set; }
        public int TotalTurnsExecuted { get; set; }
        public int TotalDamageByHeroes { get; set; }
        public int TotalDamageByEnemies { get; set; }
        public int CombosTriggered { get; set; }
        public int FeverBurstsTriggered { get; set; }
        public int BossBreaksTriggered { get; set; }
        public int SurvivingHeroes { get; set; }
        public int SurvivingEnemies { get; set; }
    }
}
