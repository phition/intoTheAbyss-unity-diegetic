#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Models;

namespace LimboTales.Core.Exploration
{
    public enum ExplorationNodeType
    {
        Empty = 0,
        Skirmish = 1,
        Event = 2,
        Treasure = 3,
        BossPortal = 4
    }

    public enum ExplorationOptionEffect
    {
        None = 0,
        HealPartyPct = 1,
        RestoreMpPct = 2,
        GainGold = 3,
        GainSupplies = 4,
        RestoreTorch = 5,
        BuffAtkPct = 6,
        TriggerAmbush = 7,
        Leave = 8
    }

    public sealed class ExplorationEventOptionDef
    {
        public string Id { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public ExplorationOptionEffect Effect { get; set; }
        public double Value { get; set; }
        public string ResultText { get; set; } = string.Empty;
    }

    public sealed class ExplorationEventDef
    {
        public string Id { get; set; } = string.Empty;
        public int Floor { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<ExplorationEventOptionDef> Options { get; set; } = new List<ExplorationEventOptionDef>();
    }

    public sealed class RunResources
    {
        public int Gold { get; set; } = 300;
        public int Wood { get; set; } = 40;
        public int Stone { get; set; } = 30;
        public int Iron { get; set; } = 10;
        public int Ether { get; set; } = 5;
        public int Food { get; set; } = 12;
        public int Torches { get; set; } = 5;
        public int Potions { get; set; } = 4;
        public int CampKits { get; set; } = 2;
    }

    public sealed class PendingBattleEncounter
    {
        public int Floor { get; set; } = 1;
        public string EncounterTitle { get; set; } = string.Empty;
        public bool IsBoss { get; set; }
        public bool IsOverchargedBoss { get; set; }
        public List<string> MonsterIds { get; set; } = new List<string>();
        public int RewardGold { get; set; }
        public int RewardEther { get; set; }
        public int RewardWood { get; set; }
        public int RewardStone { get; set; }
    }

    public sealed class ExplorationStepResult
    {
        public ExplorationNodeType NodeType { get; set; }
        public int Distance { get; set; }
        public int MaxDistance { get; set; }
        public string BannerMessage { get; set; } = string.Empty;
        public ExplorationEventDef? TriggeredEvent { get; set; }
        public PendingBattleEncounter? PendingBattle { get; set; }
        public int DeltaGold { get; set; }
    }

    public enum DangerBand
    {
        Low = 0,      // < 35%
        Mid = 1,      // 35% .. 69.9%
        High = 2,     // >= 70%
        Critical = 3  // >= 100%
    }

    public enum DungeonTrapType
    {
        Spike = 0,     // bleed 3T 7%
        PoisonGas = 1, // poison 3T 14%
        Flame = 2,     // burn 3T 8%
        Frost = 3,     // freeze 2T 4%
        Rockfall = 4   // stun 1T
    }

    public sealed class TrapResolutionResult
    {
        public DungeonTrapType TrapType { get; set; }
        public string Label { get; set; } = string.Empty;
        public bool Evaded { get; set; }
        public StatusEffectType AppliedStatus { get; set; }
        public int DurationTurns { get; set; }
    }

    public sealed class CampCanonicalResult
    {
        public bool Success { get; set; }
        public bool WasAmbushed { get; set; }
        public bool UsedEnhancedFood { get; set; }
        public bool UsedBandage { get; set; }
        public bool UsedEnhancedBandage { get; set; }
        public double AmbushRate { get; set; }
        public string Summary { get; set; } = string.Empty;
        public CampBanterResult? Banter { get; set; }
    }

    public sealed class ReturnEscapeResult
    {
        public bool Escaped { get; set; }
        public bool TriggeredChase { get; set; }
        public int LostSlotsCount { get; set; }
        public int BurnedSuppliesCount { get; set; }
        public int ReturnedSuppliesCount { get; set; }
        public string Summary { get; set; } = string.Empty;
    }

    public sealed class ExplorationRunState
    {
        public int Floor { get; set; } = 1;
        public string FloorName { get; set; } = string.Empty;
        public int Distance { get; set; }
        public int MaxDistance { get; set; } = 100;
        public int TorchPercent { get; set; } = 100;
        public int TorchTurns { get; set; }
        public bool IsEtherTorchActive { get; set; }
        public int DangerPercent { get; set; }
        public int DangerValue { get; set; }
        public int MaxDanger { get; set; } = 100;
        public int CampCooldown { get; set; }
        public int EscapeCooldown { get; set; }
        public int AviciEntryTier { get; set; } = 1;
        public int AviciNextMilestoneIndex { get; set; }
        public BagOptionType BagOption { get; set; } = BagOptionType.Medium;
        public List<CatalystType> ActiveCatalysts { get; } = new List<CatalystType>();
        public TrapResolutionResult? LastTrap { get; set; }
        public int StepsTaken { get; set; }
        public int BattlesWon { get; set; }
        public bool BossDefeated { get; set; }
        public double ActiveAtkBuffPct { get; set; }
        public List<CombatUnitState> Party { get; set; } = new List<CombatUnitState>();
        public RunResources Resources { get; set; } = new RunResources();
        public BagInventory Bag { get; } = new BagInventory();
        public ExplorationEventDef? ActiveEvent { get; set; }
        public PendingBattleEncounter? PendingBattle { get; set; }
        public bool AtBossPortal => Distance >= MaxDistance && !BossDefeated;
        public double DangerRatio => MaxDanger > 0 ? Math.Clamp((double)DangerValue / MaxDanger, 0.0, 1.0) : (DangerPercent / 100.0);
        public DangerBand CurrentDangerBand => DangerRatio >= 1.0 ? DangerBand.Critical : (DangerRatio >= 0.70 ? DangerBand.High : (DangerRatio >= 0.35 ? DangerBand.Mid : DangerBand.Low));
    }
}
