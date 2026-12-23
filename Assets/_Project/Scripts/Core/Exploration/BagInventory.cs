#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;

namespace LimboTales.Core.Exploration
{
    public sealed class BagItemSlot
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string ItemType { get; set; } = "resource"; // resource | supply | loot
        public int Quantity { get; set; }
        public int MaxStack { get; set; } = 99;
        public int UnitGoldValue { get; set; } = 15;
    }

    /// <summary>
    /// 16-slot expedition backpack with automatic stack consolidation and low-value overflow gold conversion.
    /// </summary>
    public sealed class BagInventory
    {
        public const int MaxSlots = 16;

        public bool AutoMergeEnabled { get; set; } = true;
        public bool AutoConvertLowValueWhenFull { get; set; } = true;
        public int CapacitySlots { get; set; } = MaxSlots;
        public bool IsWagonStack99 { get; set; }
        public int AutoConvertedGold { get; private set; }
        public int LastFiveGoldConvertedCount { get; private set; }
        public int LastGoldenToadGold { get; private set; }
        public List<BagItemSlot> Slots { get; } = new List<BagItemSlot>();
        public List<BagItemSlot> PendingOverflowLoot { get; } = new List<BagItemSlot>();

        public void ConfigureForBagOption(BagOptionType bag)
        {
            var spec = ExpeditionPrepConfig.GetBagSpec(bag);
            CapacitySlots = spec.Slots;
            IsWagonStack99 = spec.AllStack99;
        }

        public static int GetLootPriorityWeight(string key) => (key ?? string.Empty).ToLowerInvariant() switch
        {
            "prefix_stone" or "suffix_stone" or "pure_prefix_stone" or "pure_suffix_stone" or "pure_mana_stone" => 90,
            "crystal" or "void_shard" => 80,
            "dark_essence" => 75,
            "silk" => 60,
            "coal" => 55,
            "bone" => 52,
            "leather" => 50,
            "herb" => 45,
            "iron" => 40,
            "stone" => 35,
            "wood" => 30,
            "food" => 25,
            _ => 10
        };

        /// <summary>
        /// Canonical squad battle loot claim:
        /// - If Golden Toad is active: converts normal resource drops into market buy-price gold.
        /// - Otherwise: sorts by priorityWeight, keeps top 4 resource kinds in bag, auto-converts 5th+ kinds at 5G each.
        /// </summary>
        public void ClaimSquadBattleDrops(
            IReadOnlyList<(string Key, int Qty, string Label)> drops,
            bool hasGoldenToad,
            Func<string, int>? marketBuyPriceLookup = null)
        {
            LastFiveGoldConvertedCount = 0;
            LastGoldenToadGold = 0;
            if (drops == null || drops.Count == 0) return;

            var sorted = new List<(string Key, int Qty, string Label, int Weight)>(drops.Count);
            for (int i = 0; i < drops.Count; i++)
            {
                var d = drops[i];
                if (d.Qty <= 0) continue;
                sorted.Add((d.Key, d.Qty, d.Label, GetLootPriorityWeight(d.Key)));
            }
            sorted.Sort((a, b) => b.Weight.CompareTo(a.Weight));

            int keptKinds = 0;
            for (int i = 0; i < sorted.Count; i++)
            {
                var d = sorted[i];
                if (hasGoldenToad && d.Key != "gold")
                {
                    int price = marketBuyPriceLookup != null ? Math.Max(1, marketBuyPriceLookup(d.Key)) : 10;
                    int gold = d.Qty * price;
                    LastGoldenToadGold += gold;
                    AutoConvertedGold += gold;
                    continue;
                }

                if (d.Key == "gold")
                {
                    AddItem("gold", d.Qty, "resource", 1000, 1, "골드");
                    continue;
                }

                if (keptKinds < 4)
                {
                    int stackCap = IsWagonStack99 ? 99 : 30;
                    bool added = AddItem(d.Key, d.Qty, "resource", stackCap, 5, d.Label);
                    if (!added)
                    {
                        PendingOverflowLoot.Add(new BagItemSlot
                        {
                            Key = d.Key,
                            Label = d.Label,
                            ItemType = "resource",
                            Quantity = d.Qty,
                            MaxStack = stackCap,
                            UnitGoldValue = 5
                        });
                    }
                    keptKinds++;
                }
                else
                {
                    // 5th+ material kind -> 5G per unit auto-conversion
                    LastFiveGoldConvertedCount += d.Qty;
                    AutoConvertedGold += d.Qty * 5;
                }
            }
        }

        public void SettleReturnToCitadel(EconomySimulator econ, out int burnedCount, out int returnedSuppliesCount)
        {
            burnedCount = 0;
            returnedSuppliesCount = 0;
            if (econ == null) return;

            Consolidate();
            if (AutoConvertedGold > 0)
            {
                econ.ModifyResource("gold", AutoConvertedGold);
                AutoConvertedGold = 0;
            }

            for (int i = Slots.Count - 1; i >= 0; i--)
            {
                var s = Slots[i];
                if (SupplyItemId.IsBurnedOnReturn(s.Key))
                {
                    burnedCount += s.Quantity;
                    Slots.RemoveAt(i);
                }
                else if (string.Equals(s.ItemType, "supply", StringComparison.OrdinalIgnoreCase))
                {
                    returnedSuppliesCount += s.Quantity;
                    Slots.RemoveAt(i);
                }
                else if (string.Equals(s.ItemType, "resource", StringComparison.OrdinalIgnoreCase))
                {
                    econ.ModifyResource(s.Key, s.Quantity);
                    Slots.RemoveAt(i);
                }
            }

            // Auto-revert Wagon to Medium on settle
            if (IsWagonStack99)
            {
                ConfigureForBagOption(BagOptionType.Medium);
            }
        }

        public static string NormalizeKey(string key) => string.Equals(key, "gold_bag", StringComparison.OrdinalIgnoreCase) ? "gold" : key;

        public int GetCount(string key)
        {
            string norm = NormalizeKey(key);
            int total = 0;
            for (int i = 0; i < Slots.Count; i++)
            {
                if (string.Equals(Slots[i].Key, norm, StringComparison.OrdinalIgnoreCase))
                {
                    total += Math.Max(0, Slots[i].Quantity);
                }
            }
            return total;
        }

        public bool TryConsume(string key, int quantity)
        {
            if (quantity <= 0) return true;
            if (GetCount(key) < quantity) return false;

            string norm = NormalizeKey(key);
            int remaining = quantity;
            for (int i = Slots.Count - 1; i >= 0 && remaining > 0; i--)
            {
                if (!string.Equals(Slots[i].Key, norm, StringComparison.OrdinalIgnoreCase)) continue;
                int take = Math.Min(remaining, Slots[i].Quantity);
                Slots[i].Quantity -= take;
                remaining -= take;
                if (Slots[i].Quantity <= 0) Slots.RemoveAt(i);
            }
            return true;
        }

        public bool AddItem(string key, int quantity, string itemType = "resource", int maxStack = 99, int unitGoldValue = 15, string? label = null)
        {
            if (string.IsNullOrWhiteSpace(key) || quantity <= 0) return false;
            string norm = NormalizeKey(key);
            if (string.Equals(norm, "gold", StringComparison.OrdinalIgnoreCase)) maxStack = 1000;

            int left = quantity;
            if (AutoMergeEnabled)
            {
                for (int i = 0; i < Slots.Count && left > 0; i++)
                {
                    var s = Slots[i];
                    if (!string.Equals(s.Key, norm, StringComparison.OrdinalIgnoreCase)) continue;
                    int room = Math.Max(0, s.MaxStack - s.Quantity);
                    if (room <= 0) continue;
                    int add = Math.Min(room, left);
                    s.Quantity += add;
                    left -= add;
                }
            }

            while (left > 0)
            {
                if (Slots.Count < CapacitySlots)
                {
                    int chunk = Math.Min(left, maxStack);
                    Slots.Add(new BagItemSlot
                    {
                        Key = norm,
                        Label = string.IsNullOrEmpty(label) ? norm : label!,
                        ItemType = itemType,
                        Quantity = chunk,
                        MaxStack = maxStack,
                        UnitGoldValue = Math.Max(1, unitGoldValue)
                    });
                    left -= chunk;
                }
                else if (AutoConvertLowValueWhenFull)
                {
                    AutoConvertedGold += left * Math.Max(1, unitGoldValue);
                    left = 0;
                }
                else
                {
                    return false;
                }
            }

            return true;
        }

        public void Consolidate()
        {
            var merged = new List<BagItemSlot>();
            for (int i = 0; i < Slots.Count; i++)
            {
                var src = Slots[i];
                if (src.Quantity <= 0) continue;
                src.Key = NormalizeKey(src.Key);
                if (string.Equals(src.Key, "gold", StringComparison.OrdinalIgnoreCase))
                {
                    src.MaxStack = 1000;
                    src.ItemType = "resource";
                }

                int left = src.Quantity;
                for (int m = 0; m < merged.Count && left > 0; m++)
                {
                    var dst = merged[m];
                    if (!string.Equals(dst.Key, src.Key, StringComparison.OrdinalIgnoreCase)) continue;
                    int room = Math.Max(0, dst.MaxStack - dst.Quantity);
                    if (room <= 0) continue;
                    int move = Math.Min(room, left);
                    dst.Quantity += move;
                    left -= move;
                }

                if (left > 0 && merged.Count < MaxSlots)
                {
                    merged.Add(new BagItemSlot
                    {
                        Key = src.Key,
                        Label = src.Label,
                        ItemType = src.ItemType,
                        Quantity = left,
                        MaxStack = src.MaxStack,
                        UnitGoldValue = src.UnitGoldValue
                    });
                }
            }

            Slots.Clear();
            Slots.AddRange(merged);
        }

        public int DepositAllToCitadel(EconomySimulator econ)
        {
            if (econ == null) return 0;
            Consolidate();
            int depositedCount = 0;
            if (AutoConvertedGold > 0)
            {
                econ.ModifyResource("gold", AutoConvertedGold);
                AutoConvertedGold = 0;
            }

            for (int i = Slots.Count - 1; i >= 0; i--)
            {
                var s = Slots[i];
                if (string.Equals(s.ItemType, "resource", StringComparison.OrdinalIgnoreCase))
                {
                    econ.ModifyResource(s.Key, s.Quantity);
                    depositedCount += s.Quantity;
                    Slots.RemoveAt(i);
                }
            }
            return depositedCount;
        }
    }
}
