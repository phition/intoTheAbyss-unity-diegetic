#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Exploration;

namespace LimboTales.Core.Progression
{
    /// <summary>
    /// 81-entry Abyss Codex collection manager and permanent account-wide bonus aggregator.
    /// </summary>
    public sealed class CodexManager
    {
        private readonly PrototypeDataBundle _bundle;
        public HashSet<string> CompletedIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public CodexManager(PrototypeDataBundle bundle)
        {
            _bundle = bundle ?? throw new ArgumentNullException(nameof(bundle));
        }

        public CodexCollectionDef? FindEntry(string codexId)
        {
            for (int i = 0; i < _bundle.CodexEntries.Count; i++)
            {
                if (string.Equals(_bundle.CodexEntries[i].Id, codexId, StringComparison.OrdinalIgnoreCase))
                    return _bundle.CodexEntries[i];
            }
            return null;
        }

        public bool CanSubmit(string codexId, EconomySimulator econ, BagInventory? bag = null)
        {
            if (CompletedIds.Contains(codexId) || econ == null) return false;
            var entry = FindEntry(codexId);
            if (entry == null) return false;

            for (int i = 0; i < entry.Requirements.Count; i++)
            {
                var req = entry.Requirements[i];
                if (string.Equals(req.Type, "resource", StringComparison.OrdinalIgnoreCase))
                {
                    if (econ.Resources.Get(req.Key) < req.Amount) return false;
                }
                else if (string.Equals(req.Type, "supply", StringComparison.OrdinalIgnoreCase))
                {
                    if (bag == null || bag.GetCount(req.Key) < req.Amount) return false;
                }
            }
            return true;
        }

        public bool TrySubmit(string codexId, EconomySimulator econ, BagInventory? bag = null, bool bypassMaterialCheck = false)
        {
            if (CompletedIds.Contains(codexId)) return false;
            var entry = FindEntry(codexId);
            if (entry == null) return false;

            if (!bypassMaterialCheck)
            {
                if (!CanSubmit(codexId, econ, bag)) return false;
                for (int i = 0; i < entry.Requirements.Count; i++)
                {
                    var req = entry.Requirements[i];
                    if (string.Equals(req.Type, "resource", StringComparison.OrdinalIgnoreCase))
                    {
                        econ.ModifyResource(req.Key, -req.Amount);
                    }
                    else if (string.Equals(req.Type, "supply", StringComparison.OrdinalIgnoreCase) && bag != null)
                    {
                        bag.TryConsume(req.Key, req.Amount);
                    }
                }
            }

            CompletedIds.Add(entry.Id);
            return true;
        }

        public CodexBonusSummary GetTotalBonusSummary()
        {
            var sum = new CodexBonusSummary();
            for (int i = 0; i < _bundle.CodexEntries.Count; i++)
            {
                var entry = _bundle.CodexEntries[i];
                if (!CompletedIds.Contains(entry.Id)) continue;
                var b = entry.Bonus;
                sum.CompletedCount++;
                sum.Atk += b.Atk;
                sum.Def += b.Def;
                sum.Hp += b.Hp;
                sum.Mp += b.Mp;
                sum.Spd += b.Spd;
                sum.Luck += b.Luck;
                sum.CritRate += b.CritRate;
                sum.DmgReduction += b.DmgReduction;
                sum.AllDmgPct += b.AllDmgPct;
                sum.UpkeepDiscountPct += b.UpkeepDiscountPct;
                sum.ProductionBonusPct += b.ProductionBonusPct;
                sum.GoldBonusPct += b.GoldBonusPct;
            }
            return sum;
        }
    }
}
