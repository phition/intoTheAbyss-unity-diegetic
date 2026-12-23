#nullable enable
using System;
using System.Collections.Generic;

namespace LimboTales.Core.Progression
{
    public enum QuestStatus
    {
        Locked = 0,
        Active = 1,
        Completed = 2,
        Claimed = 3
    }

    public sealed class QuestObjectiveDef
    {
        public int Index { get; set; }
        public string Description { get; set; } = string.Empty;
        public int Required { get; set; } = 1;
    }

    public sealed class EpicChoiceDef
    {
        public string Id { get; set; } = string.Empty; // domain | expedition
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int Gold { get; set; }
        public int Ether { get; set; }
        public Dictionary<string, int> Resources { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class QuestDef
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = "main";
        public int Chapter { get; set; } = 1;
        public string Summary { get; set; } = string.Empty;
        public string InitialStatus { get; set; } = "locked";
        public int RewardGold { get; set; }
        public int RewardEther { get; set; }
        public Dictionary<string, int> RewardResources { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public List<string> UnlockBuildings { get; } = new List<string>();
        public List<QuestObjectiveDef> Objectives { get; } = new List<QuestObjectiveDef>();
        public List<EpicChoiceDef> EpicChoices { get; } = new List<EpicChoiceDef>();
        public List<int> PurifiedFloors { get; } = new List<int>();
    }

    public sealed class QuestRuntimeState
    {
        public QuestDef Definition { get; set; } = new QuestDef();
        public QuestStatus Status { get; set; } = QuestStatus.Locked;
        public int[] Progress { get; set; } = Array.Empty<int>();
        public string ChosenEpicBranchId { get; set; } = string.Empty;
    }
}
