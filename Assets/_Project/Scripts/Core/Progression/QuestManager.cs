#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;

namespace LimboTales.Core.Progression
{
    /// <summary>
    /// Tracks main/building/field/epic quests, 2-branch epic rewards, and floor purification.
    /// </summary>
    public sealed class QuestManager
    {
        public List<QuestRuntimeState> Quests { get; } = new List<QuestRuntimeState>();
        public HashSet<int> PurifiedFloors { get; } = new HashSet<int>();

        public QuestManager(PrototypeDataBundle bundle)
        {
            if (bundle == null) throw new ArgumentNullException(nameof(bundle));
            for (int i = 0; i < bundle.Quests.Count; i++)
            {
                var def = bundle.Quests[i];
                var status = (def.InitialStatus ?? "locked").ToLowerInvariant() switch
                {
                    "active" => QuestStatus.Active,
                    "completed" => QuestStatus.Completed,
                    "claimed" => QuestStatus.Claimed,
                    _ => QuestStatus.Locked
                };
                Quests.Add(new QuestRuntimeState
                {
                    Definition = def,
                    Status = status,
                    Progress = new int[Math.Max(1, def.Objectives.Count)]
                });
            }
        }

        public QuestRuntimeState? FindState(string questId)
        {
            for (int i = 0; i < Quests.Count; i++)
            {
                if (string.Equals(Quests[i].Definition.Id, questId, StringComparison.OrdinalIgnoreCase))
                    return Quests[i];
            }
            return null;
        }

        public bool IsFloorPurified(int floor) => PurifiedFloors.Contains(floor);

        public double GetPurifiedBossStatMult(int floor) => IsFloorPurified(floor) ? 0.85 : 1.0;

        public void ActivateQuest(string questId)
        {
            var st = FindState(questId);
            if (st != null && st.Status == QuestStatus.Locked)
            {
                st.Status = QuestStatus.Active;
            }
        }

        public void NotifyBuildingBuilt(string buildingId, int level)
        {
            if (level <= 0 || string.IsNullOrEmpty(buildingId)) return;
            for (int i = 0; i < Quests.Count; i++)
            {
                var st = Quests[i];
                if (st.Status != QuestStatus.Active) continue;
                for (int o = 0; o < st.Definition.Objectives.Count; o++)
                {
                    string desc = st.Definition.Objectives[o].Description;
                    bool matches = (buildingId == "butchery" && desc.Contains("정제소")) ||
                                   (buildingId == "cabin" && desc.Contains("안식처")) ||
                                   (buildingId == "lumberCamp" && desc.Contains("벌채소")) ||
                                   (buildingId == "quarry" && desc.Contains("시추소")) ||
                                   (buildingId == "tavern" && desc.Contains("라운지"));
                    if (matches) SetObjectiveProgress(st, o, 1);
                }
            }
        }

        public void NotifyCoreBuildingsCount(int builtCount)
        {
            var epic = FindState("Q_EPIC_CITADEL_REBUILD_01");
            if (epic != null && epic.Status == QuestStatus.Active && epic.Definition.Objectives.Count > 0)
            {
                SetObjectiveProgress(epic, 0, builtCount);
            }
        }

        public void NotifyHeroHired(int hiredCount = 1)
        {
            if (hiredCount <= 0) return;
            for (int i = 0; i < Quests.Count; i++)
            {
                var st = Quests[i];
                if (st.Status != QuestStatus.Active) continue;
                for (int o = 0; o < st.Definition.Objectives.Count; o++)
                {
                    if (st.Definition.Objectives[o].Description.Contains("용병") &&
                        st.Definition.Objectives[o].Description.Contains("고용"))
                    {
                        SetObjectiveProgress(st, o, st.Progress[o] + hiredCount);
                    }
                }
            }
        }

        public void NotifyBossDefeated(int floor)
        {
            for (int i = 0; i < Quests.Count; i++)
            {
                var st = Quests[i];
                if (st.Status != QuestStatus.Active) continue;
                if (st.Definition.Id.Contains($"_{floor:00}") || st.Definition.Id.Contains($"_{floor}"))
                {
                    for (int o = 0; o < st.Definition.Objectives.Count; o++)
                    {
                        SetObjectiveProgress(st, o, st.Definition.Objectives[o].Required);
                    }
                }
            }
        }

        public void ForceCompleteForTest(string questId)
        {
            var st = FindState(questId);
            if (st == null) return;
            if (st.Status == QuestStatus.Locked) st.Status = QuestStatus.Active;
            for (int o = 0; o < st.Definition.Objectives.Count; o++)
            {
                st.Progress[o] = st.Definition.Objectives[o].Required;
            }
            st.Status = QuestStatus.Completed;
        }

        public bool TryClaimQuest(string questId, EconomySimulator econ, string? epicChoiceId = null)
        {
            var st = FindState(questId);
            if (st == null || econ == null || st.Status != QuestStatus.Completed) return false;

            if (st.Definition.EpicChoices.Count > 0 && !string.IsNullOrEmpty(epicChoiceId))
            {
                st.ChosenEpicBranchId = epicChoiceId!;
            }
            else if (st.Definition.EpicChoices.Count > 0 && string.IsNullOrEmpty(st.ChosenEpicBranchId))
            {
                st.ChosenEpicBranchId = st.Definition.EpicChoices[0].Id;
            }

            if (st.Definition.RewardGold > 0) econ.ModifyResource("gold", st.Definition.RewardGold);
            if (st.Definition.RewardEther > 0) econ.ModifyResource("ether", st.Definition.RewardEther);
            foreach (var kv in st.Definition.RewardResources)
            {
                econ.ModifyResource(kv.Key, kv.Value);
            }

            if (!string.IsNullOrEmpty(st.ChosenEpicBranchId))
            {
                for (int c = 0; c < st.Definition.EpicChoices.Count; c++)
                {
                    var ch = st.Definition.EpicChoices[c];
                    if (!string.Equals(ch.Id, st.ChosenEpicBranchId, StringComparison.OrdinalIgnoreCase)) continue;
                    if (ch.Gold > 0) econ.ModifyResource("gold", ch.Gold);
                    if (ch.Ether > 0) econ.ModifyResource("ether", ch.Ether);
                    foreach (var kv in ch.Resources)
                    {
                        econ.ModifyResource(kv.Key, kv.Value);
                    }
                    break;
                }
            }

            for (int b = 0; b < st.Definition.UnlockBuildings.Count; b++)
            {
                var bld = econ.FindBuilding(st.Definition.UnlockBuildings[b]);
                if (bld != null) bld.Unlocked = true;
            }

            for (int f = 0; f < st.Definition.PurifiedFloors.Count; f++)
            {
                PurifiedFloors.Add(st.Definition.PurifiedFloors[f]);
            }

            st.Status = QuestStatus.Claimed;

            // Unlock next sequential locked quest
            for (int i = 0; i < Quests.Count; i++)
            {
                if (Quests[i].Status == QuestStatus.Locked)
                {
                    Quests[i].Status = QuestStatus.Active;
                    break;
                }
            }

            return true;
        }

        private static void SetObjectiveProgress(QuestRuntimeState st, int objIdx, int val)
        {
            if (objIdx < 0 || objIdx >= st.Definition.Objectives.Count) return;
            st.Progress[objIdx] = Math.Clamp(val, 0, st.Definition.Objectives[objIdx].Required);

            bool allDone = true;
            for (int o = 0; o < st.Definition.Objectives.Count; o++)
            {
                if (st.Progress[o] < st.Definition.Objectives[o].Required)
                {
                    allDone = false;
                    break;
                }
            }
            if (allDone) st.Status = QuestStatus.Completed;
        }
    }
}
