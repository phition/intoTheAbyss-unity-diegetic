#nullable enable
using System;
using System.Collections.Generic;

namespace LimboTales.Core.Citadel
{
    public enum ResourceCategory
    {
        Basic = 0,
        Farming = 1,
        Rare = 2
    }

    public static class ResourceKeys
    {
        public static readonly string[] AllKeys =
        {
            "wood", "stone", "iron", "food", "gold", "ether",
            "herb", "leather", "silk", "coal", "bone",
            "crystal", "void_shard",
            "prefix_stone", "suffix_stone", "pure_prefix_stone", "pure_suffix_stone", "pure_mana_stone",
            "relic_floor_1", "relic_floor_2", "relic_floor_3", "relic_floor_4", "relic_floor_5",
            "relic_floor_6", "relic_floor_7", "relic_floor_8", "relic_floor_9", "relic_floor_10"
        };

        public const string DarkEssenceKey = "dark_essence";

        public static ResourceCategory GetCategory(string key) => (key ?? string.Empty).ToLowerInvariant() switch
        {
            "wood" or "stone" or "iron" or "food" or "gold" or "ether" => ResourceCategory.Basic,
            "herb" or "leather" or "silk" or "coal" or "bone" => ResourceCategory.Farming,
            _ => ResourceCategory.Rare
        };

        /// <summary>
        /// Legacy Bible canonical category table (coal = Basic, iron = Farming, dark_essence = Rare).
        /// Kept separate from GetCategory so existing Wave 2 prototype tests remain untouched.
        /// </summary>
        public static ResourceCategory GetCanonicalCategory(string key) => (key ?? string.Empty).ToLowerInvariant() switch
        {
            "wood" or "food" or "stone" or "coal" or "ether" or "gold" => ResourceCategory.Basic,
            "iron" or "leather" or "herb" or "silk" or "bone" => ResourceCategory.Farming,
            _ => ResourceCategory.Rare
        };
    }

    public sealed class BuildingState
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Level { get; set; }
        public int MaxLevel { get; set; }
        public bool IsPaused { get; set; }
        public bool Unlocked { get; set; }
        public long ConstructionEndUnix { get; set; }
        public int ConstructionTargetLevel { get; set; }
        public int BaseWoodCost { get; set; }
        public int BaseStoneCost { get; set; }
        public int BaseGoldCost { get; set; }
        public double GoldPerMinute { get; set; }
        public double WoodPerMinute { get; set; }
        public double StonePerMinute { get; set; }
        public double EtherPerMinute { get; set; }

        public bool IsUnderConstruction(long nowUnix) => ConstructionEndUnix > 0 && nowUnix < ConstructionEndUnix;
    }

    public sealed class BuildingUpkeepSpec
    {
        public string PrimaryResource { get; set; } = string.Empty;
        public int PrimaryAmount { get; set; }
        public string SecondaryResource { get; set; } = string.Empty;
        public int SecondaryAmount { get; set; }
        public bool IsFree => PrimaryAmount <= 0 && SecondaryAmount <= 0;
    }

    public sealed class UpkeepTickResult
    {
        public int PaidBuildings { get; set; }
        public int ArrearsDowngraded { get; set; }
        public int RestoredBuildings { get; set; }
        public Dictionary<string, int> TotalSpent { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class CitadelResources
    {
        public Dictionary<string, int> All { get; } = CreateStarterMap();

        public int Gold { get => Get("gold"); set => Set("gold", value); }
        public int Wood { get => Get("wood"); set => Set("wood", value); }
        public int Stone { get => Get("stone"); set => Set("stone", value); }
        public int Iron { get => Get("iron"); set => Set("iron", value); }
        public int Ether { get => Get("ether"); set => Set("ether", value); }
        public int Food { get => Get("food"); set => Set("food", value); }

        public int Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            return All.TryGetValue(key, out int val) ? val : 0;
        }

        public void Set(string key, int val)
        {
            if (string.IsNullOrEmpty(key)) return;
            All[key] = Math.Max(0, val);
        }

        public void Add(string key, int delta)
        {
            if (string.IsNullOrEmpty(key)) return;
            Set(key, Get(key) + delta);
        }

        public bool HasCosts(IDictionary<string, int> costs)
        {
            if (costs == null) return true;
            foreach (var kv in costs)
            {
                if (kv.Value > 0 && Get(kv.Key) < kv.Value) return false;
            }
            return true;
        }

        public bool TrySpendCosts(IDictionary<string, int> costs)
        {
            if (!HasCosts(costs)) return false;
            if (costs != null)
            {
                foreach (var kv in costs)
                {
                    if (kv.Value > 0) Set(kv.Key, Get(kv.Key) - kv.Value);
                }
            }
            return true;
        }

        private static Dictionary<string, int> CreateStarterMap()
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ResourceKeys.AllKeys.Length; i++)
            {
                map[ResourceKeys.AllKeys[i]] = 0;
            }
            map["gold"] = 500;
            map["wood"] = 120;
            map["stone"] = 80;
            map["iron"] = 25;
            map["ether"] = 15;
            map["food"] = 30;
            return map;
        }
    }

    public sealed class OfflineSettlementReport
    {
        public double CappedSeconds { get; set; }
        public int GoldGained { get; set; }
        public int WoodGained { get; set; }
        public int StoneGained { get; set; }
        public int EtherGained { get; set; }
        public bool BonfireWarmthApplied { get; set; }
    }

    public sealed class CanonicalOfflineReport
    {
        public int CappedSeconds { get; set; }
        public bool ShouldShowModal => CappedSeconds >= EconomySimulator.OfflineModalThresholdSeconds;
        public int WarmthSecondsConsumed { get; set; }
        public int UpkeepTicksExecuted { get; set; }
        public int ArrearsDowngradedCount { get; set; }
        public Dictionary<string, int> NetGained { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> UpkeepSpent { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Pure C# Citadel economy & 13-facility management simulator.
    /// Mirrors GDD Section 3.2 & 4.3 without UnityEngine dependency.
    /// </summary>
    public sealed class EconomySimulator
    {
        public const double MaxOfflineSeconds = 12.0 * 3600.0;
        public const double CanonicalMaxOfflineSeconds = 24.0 * 3600.0;
        public const int OfflineMinSimSeconds = 10;
        public const int OfflineModalThresholdSeconds = 1800; // 30 minutes
        public const double BonfireWarmthMultiplier = 1.15;
        public const double BonfireWarmthMaxSeconds = 300.0;
        public const int BonfireMaxStacks = 5;
        public const int BonfireMaxDailyCharges = 5;

        private static readonly int[] CanonicalConstructionSeconds = { 3, 5, 8, 12, 16, 22, 28, 36, 45, 60 };
        private static readonly int[] CabinGoldPerCycle = { 4, 10, 15, 21, 26, 51, 74, 93, 104, 134 };
        private static readonly int[] QuarryStonePerCycle = { 2, 4, 5, 7, 9, 11, 13, 14, 16, 18 };
        private static readonly int[] ButcheryFoodPerCycle = { 2, 3, 5, 6, 14, 18, 23, 28, 32, 37 };
        private static readonly int[] AlchemyEtherPerCycle = { 2, 5, 7, 11, 15, 18, 23, 29, 35, 41 };
        private static readonly int[] MarketGoldPerCycle = { 2, 4, 5, 7, 9, 10, 12, 13, 15, 17 };

        public CitadelResources Resources { get; } = new CitadelResources();
        public List<BuildingState> Buildings { get; } = CreateDefaultBuildings();
        public bool BonfireWarmthActive { get; set; } = true;
        public int BonfireWarmthStacks { get; private set; } = 1;
        public double BonfireWarmthSecondsRemaining { get; set; } = 300.0;
        public int BonfireDailyCharges { get; set; } = BonfireMaxDailyCharges;

        public void DepositExpeditionLoot(int gold, int wood, int stone, int ether)
        {
            Resources.Gold += Math.Max(0, gold);
            Resources.Wood += Math.Max(0, wood);
            Resources.Stone += Math.Max(0, stone);
            Resources.Ether += Math.Max(0, ether);
        }

        public void ApplySavedState(
            int gold, int wood, int stone, int iron, int ether,
            bool bonfireActive, int bonfireStacks,
            IReadOnlyList<LimboTales.Core.Persistence.SavedBuildingEntry> savedBuildings)
        {
            Resources.Gold = Math.Max(0, gold);
            Resources.Wood = Math.Max(0, wood);
            Resources.Stone = Math.Max(0, stone);
            Resources.Iron = Math.Max(0, iron);
            Resources.Ether = Math.Max(0, ether);
            BonfireWarmthActive = bonfireActive;
            BonfireWarmthStacks = Math.Max(0, bonfireStacks);

            if (savedBuildings == null) return;
            for (int i = 0; i < savedBuildings.Count; i++)
            {
                var sb = savedBuildings[i];
                var b = FindBuilding(sb.Id);
                if (b == null) continue;
                b.Level = Math.Max(0, sb.Level);
                b.Unlocked = sb.Unlocked || b.Level > 0;
            }
        }

        public bool TryKindleBonfire()
        {
            if (Resources.Wood < 10) return false;
            Resources.Wood -= 10;
            BonfireWarmthActive = true;
            BonfireWarmthStacks++;
            return true;
        }

        /// <summary>
        /// Wood cost for the next bonfire action:
        /// - Stacks 0..4: (stacks + 1) * 5 -> 5, 10, 15, 20, 25 (total 75 wood to ignite 300s).
        /// - Lit at 5 stacks: 5 wood per +30s extension (capped at 300s, no charge spent).
        /// </summary>
        public int GetNextBonfireStackWoodCost()
        {
            if (BonfireWarmthSecondsRemaining > 0 && BonfireWarmthStacks >= BonfireMaxStacks)
            {
                return 5;
            }
            int s = Math.Clamp(BonfireWarmthStacks, 0, BonfireMaxStacks - 1);
            return (s + 1) * 5;
        }

        public bool TryStokeBonfireCanonical(out string message)
        {
            int cost = GetNextBonfireStackWoodCost();
            if (BonfireWarmthSecondsRemaining > 0 && BonfireWarmthStacks >= BonfireMaxStacks)
            {
                if (Resources.Wood < cost)
                {
                    message = $"목재 부족 ({Resources.Wood}/{cost})";
                    return false;
                }
                Resources.Wood -= cost;
                BonfireWarmthSecondsRemaining = Math.Min(BonfireWarmthMaxSeconds, BonfireWarmthSecondsRemaining + 30.0);
                BonfireWarmthActive = true;
                message = $"성화 연장 +30초 ({(int)BonfireWarmthSecondsRemaining}s)";
                return true;
            }

            bool willIgnite = (BonfireWarmthStacks + 1) >= BonfireMaxStacks;
            if (willIgnite && BonfireDailyCharges <= 0)
            {
                message = "일일 성화 점화 횟수 소진";
                return false;
            }
            if (Resources.Wood < cost)
            {
                message = $"목재 부족 ({Resources.Wood}/{cost})";
                return false;
            }

            Resources.Wood -= cost;
            BonfireWarmthStacks = Math.Min(BonfireMaxStacks, BonfireWarmthStacks + 1);
            if (BonfireWarmthStacks >= BonfireMaxStacks)
            {
                BonfireDailyCharges = Math.Max(0, BonfireDailyCharges - 1);
                BonfireWarmthSecondsRemaining = BonfireWarmthMaxSeconds;
                BonfireWarmthActive = true;
                message = "성화 5/5 점화! (300초 온기)";
            }
            else
            {
                message = $"장작 투입 ({BonfireWarmthStacks}/{BonfireMaxStacks})";
            }
            return true;
        }

        public void SetBonfireStateForTest(int stacks, double secondsRemaining, int dailyCharges = BonfireMaxDailyCharges)
        {
            BonfireWarmthStacks = Math.Clamp(stacks, 0, BonfireMaxStacks);
            BonfireWarmthSecondsRemaining = Math.Clamp(secondsRemaining, 0.0, BonfireWarmthMaxSeconds);
            BonfireWarmthActive = BonfireWarmthSecondsRemaining > 0 && BonfireWarmthStacks >= BonfireMaxStacks;
            BonfireDailyCharges = Math.Clamp(dailyCharges, 0, BonfireMaxDailyCharges);
        }

        /// <summary>
        /// Free softlock-prevention wood gather (+1..3 wood, clamped to storage cap).
        /// </summary>
        public int GatherWoodFree(LimboTales.Core.Models.IRandomProvider? rng = null)
        {
            int amount = rng != null ? rng.NextInt(1, 4) : 2;
            int before = Resources.Wood;
            ModifyResource("wood", amount);
            return Resources.Wood - before;
        }

        public static int GetCanonicalConstructionDurationSec(int targetLevel)
        {
            int idx = Math.Clamp(targetLevel, 1, 10) - 1;
            return CanonicalConstructionSeconds[idx];
        }

        /// <summary>
        /// Enforces the 3 global milestone gates:
        /// Lv.4+ -> storage Lv.3, Lv.7+ -> alchemy Lv.5, Lv.9+ -> sanctuary Lv.6.
        /// </summary>
        public bool CheckGlobalMilestoneGate(string buildingId, int targetLevel, out string blockingRequirement)
        {
            blockingRequirement = string.Empty;
            string id = (buildingId ?? string.Empty).ToLowerInvariant();
            if (targetLevel >= 9 && id != "sanctuary")
            {
                int sancLv = FindBuilding("sanctuary")?.Level ?? 0;
                if (sancLv < 6)
                {
                    blockingRequirement = "영혼의 제단 Lv.6";
                    return false;
                }
            }
            if (targetLevel >= 7 && id != "alchemy")
            {
                int alchLv = FindBuilding("alchemy")?.Level ?? 0;
                if (alchLv < 5)
                {
                    blockingRequirement = "연금 공방 Lv.5";
                    return false;
                }
            }
            if (targetLevel >= 4 && id != "storage")
            {
                int storeLv = FindBuilding("storage")?.Level ?? 0;
                if (storeLv < 3)
                {
                    blockingRequirement = "중앙 병참고 Lv.3";
                    return false;
                }
            }
            return true;
        }

        public CanonicalOfflineReport CalculateOfflineSettlement24h(
            int elapsedSeconds,
            bool applyToResources = true,
            double codexProductionBonusPct = 0.0)
        {
            var report = new CanonicalOfflineReport();
            if (elapsedSeconds < OfflineMinSimSeconds)
            {
                report.CappedSeconds = 0;
                return report;
            }

            int capped = (int)Math.Min(CanonicalMaxOfflineSeconds, elapsedSeconds);
            report.CappedSeconds = capped;

            int marketLv = FindBuilding("market")?.Level ?? 0;
            int upkeepInterval = 20 + Math.Clamp(marketLv, 0, 10);
            double warmthRemaining = BonfireWarmthActive ? BonfireWarmthSecondsRemaining : 0.0;
            var gained = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            // Snapshot resource balances for deterministic simulation when applyToResources is false
            var simRes = applyToResources ? Resources : CloneResources(Resources);

            void AddProd(string key, int baseAmt, bool isWarm)
            {
                if (baseAmt <= 0) return;
                double amt = baseAmt;
                if (isWarm) amt = Math.Ceiling(amt * BonfireWarmthMultiplier);
                if (codexProductionBonusPct > 0) amt = Math.Ceiling(amt * (1.0 + codexProductionBonusPct / 100.0));
                int finalAmt = (int)amt;
                int cap = GetMaxResourceCapacity(key);
                int cur = simRes.Get(key);
                int actual = Math.Max(0, Math.Min(cap, cur + finalAmt) - cur);
                if (actual > 0)
                {
                    simRes.Set(key, cur + actual);
                    gained[key] = (gained.TryGetValue(key, out int prev) ? prev : 0) + actual;
                }
            }

            int cabinLv = GetActiveLevel("cabin");
            int lumberLv = GetActiveLevel("lumberCamp");
            int quarryLv = GetActiveLevel("quarry");
            int butcheryLv = GetActiveLevel("butchery");
            int alchemyLv = GetActiveLevel("alchemy");
            int activeMarketLv = GetActiveLevel("market");
            int tavernLv = GetActiveLevel("tavern");

            for (int t = 1; t <= capped; t++)
            {
                bool isWarm = warmthRemaining > 0.0;
                if (isWarm)
                {
                    warmthRemaining = Math.Max(0.0, warmthRemaining - 1.0);
                    report.WarmthSecondsConsumed++;
                }

                if (lumberLv > 0 && t % 9 == 0)
                {
                    int w = Math.Max(1, (int)Math.Round(lumberLv * 2.0 * 0.9));
                    AddProd("wood", w, isWarm);
                }
                if (quarryLv > 0 && t % 11 == 0)
                {
                    AddProd("stone", QuarryStonePerCycle[Math.Clamp(quarryLv, 1, 10) - 1], isWarm);
                    if (quarryLv >= 3) AddProd("iron", quarryLv / 3, isWarm);
                }
                if (cabinLv > 0 && t % 13 == 0)
                {
                    AddProd("gold", CabinGoldPerCycle[Math.Clamp(cabinLv, 1, 10) - 1], isWarm);
                }
                if (butcheryLv > 0 && t % 13 == 0)
                {
                    AddProd("food", ButcheryFoodPerCycle[Math.Clamp(butcheryLv, 1, 10) - 1], isWarm);
                    if (butcheryLv >= 3) AddProd("leather", butcheryLv / 3, isWarm);
                }
                if (alchemyLv > 0 && t % 15 == 0)
                {
                    AddProd("ether", AlchemyEtherPerCycle[Math.Clamp(alchemyLv, 1, 10) - 1], isWarm);
                }
                if (activeMarketLv > 0 && t % 15 == 0)
                {
                    AddProd("gold", MarketGoldPerCycle[Math.Clamp(activeMarketLv, 1, 10) - 1], isWarm);
                }
                if (tavernLv >= 5 && t % 15 == 0)
                {
                    int tFood = tavernLv >= 9 ? 10 : (tavernLv >= 7 ? 7 : 3);
                    AddProd("food", tFood, isWarm);
                }

                if (upkeepInterval > 0 && t % upkeepInterval == 0)
                {
                    report.UpkeepTicksExecuted++;
                    // In offline loop, collect upkeep when affordable (arrears downgrade executes once at end).
                    for (int i = 0; i < Buildings.Count; i++)
                    {
                        var b = Buildings[i];
                        if (!b.Unlocked || b.IsPaused || b.Level < 4) continue;
                        var spec = GetBuildingUpkeep(b.Id, b.Level);
                        if (spec.IsFree) continue;
                        if (simRes.Get(spec.PrimaryResource) >= spec.PrimaryAmount &&
                            (string.IsNullOrEmpty(spec.SecondaryResource) || simRes.Get(spec.SecondaryResource) >= spec.SecondaryAmount))
                        {
                            simRes.Add(spec.PrimaryResource, -spec.PrimaryAmount);
                            report.UpkeepSpent[spec.PrimaryResource] = (report.UpkeepSpent.TryGetValue(spec.PrimaryResource, out int p) ? p : 0) + spec.PrimaryAmount;
                            if (!string.IsNullOrEmpty(spec.SecondaryResource) && spec.SecondaryAmount > 0)
                            {
                                simRes.Add(spec.SecondaryResource, -spec.SecondaryAmount);
                                report.UpkeepSpent[spec.SecondaryResource] = (report.UpkeepSpent.TryGetValue(spec.SecondaryResource, out int s) ? s : 0) + spec.SecondaryAmount;
                            }
                        }
                    }
                }
            }

            foreach (var kv in gained) report.NetGained[kv.Key] = kv.Value;

            if (applyToResources)
            {
                BonfireWarmthSecondsRemaining = warmthRemaining;
                if (warmthRemaining <= 0.0)
                {
                    BonfireWarmthActive = false;
                    BonfireWarmthStacks = 0;
                }
                var endUpkeep = ProcessUpkeepTick();
                report.ArrearsDowngradedCount = endUpkeep.ArrearsDowngraded;
            }

            return report;
        }

        private int GetActiveLevel(string id)
        {
            var b = FindBuilding(id);
            if (b == null || !b.Unlocked || b.IsPaused || b.Level <= 0) return 0;
            return b.Level;
        }

        private static CitadelResources CloneResources(CitadelResources src)
        {
            var copy = new CitadelResources();
            copy.All.Clear();
            foreach (var kv in src.All) copy.All[kv.Key] = kv.Value;
            return copy;
        }

        public static string GetBuildingDistrict(string id) => id switch
        {
            "bonfire" or "cabin" or "lumberCamp" or "quarry" or "storage" => "생산",
            "butchery" or "tavern" or "blacksmith" or "infirmary" => "군사",
            _ => "외곽"
        };

        public static string GetBuildingSummary(BuildingState b)
        {
            if (!b.Unlocked && b.Level <= 0)
            {
                return $"[미해금 · {GetBuildingDistrict(b.Id)}] 건설 시 성채 전력 및 자원 생산 활성화";
            }
            var parts = new List<string>();
            if (b.GoldPerMinute > 0) parts.Add($"골드+{b.GoldPerMinute:0}/분");
            if (b.WoodPerMinute > 0) parts.Add($"목재+{b.WoodPerMinute:0}/분");
            if (b.StonePerMinute > 0) parts.Add($"석재+{b.StonePerMinute:0}/분");
            if (b.EtherPerMinute > 0) parts.Add($"에테르+{b.EtherPerMinute:0.#}/분");
            if (b.Id == "bonfire") parts.Add("생산+15% 온기 버프");
            if (parts.Count == 0) parts.Add("전술·전직·지원 시설");
            return $"[{GetBuildingDistrict(b.Id)}] {string.Join(" · ", parts)}";
        }

        public BuildingState? FindBuilding(string id)
        {
            for (int i = 0; i < Buildings.Count; i++)
            {
                if (string.Equals(Buildings[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    return Buildings[i];
            }
            return null;
        }

        public void GetUpgradeCost(BuildingState b, out int woodCost, out int stoneCost, out int goldCost)
        {
            double mult = Math.Pow(1.45, Math.Max(0, b.Level));
            woodCost = (int)Math.Round(b.BaseWoodCost * mult);
            stoneCost = (int)Math.Round(b.BaseStoneCost * mult);
            goldCost = (int)Math.Round(b.BaseGoldCost * mult);
        }

        public bool TryUpgradeBuilding(string buildingId)
        {
            var b = FindBuilding(buildingId);
            if (b == null) return false;

            GetUpgradeCost(b, out int wood, out int stone, out int gold);
            if (Resources.Wood < wood || Resources.Stone < stone || Resources.Gold < gold)
            {
                return false;
            }

            Resources.Wood -= wood;
            Resources.Stone -= stone;
            Resources.Gold -= gold;
            b.Unlocked = true;
            b.Level++;
            b.MaxLevel = Math.Max(b.MaxLevel, b.Level);
            return true;
        }

        private static readonly int[] BasicStorageCaps = { 250, 500, 900, 1500, 2400, 3800, 5500, 8000, 11000, 15000, 20000 };
        private static readonly int[] FarmingStorageCaps = { 150, 300, 550, 900, 1400, 2100, 3000, 4200, 5800, 7800, 10000 };
        private static readonly int[] RareStorageCaps = { 50, 100, 180, 300, 450, 650, 900, 1200, 1600, 2200, 3000 };

        public int GetMaxResourceCapacity(string key)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            if (string.Equals(key, "gold", StringComparison.OrdinalIgnoreCase))
            {
                int marketLv = FindBuilding("market")?.Level ?? 0;
                int storageLv = FindBuilding("storage")?.Level ?? 0;
                return (marketLv >= 5 && storageLv >= 5) ? 500_000 : 300_000;
            }
            if (key.StartsWith("ooparts_", StringComparison.OrdinalIgnoreCase) || key.StartsWith("memoir_note_", StringComparison.OrdinalIgnoreCase))
            {
                return 9999;
            }
            int stLv = Math.Clamp(FindBuilding("storage")?.Level ?? 0, 0, 10);
            return ResourceKeys.GetCategory(key) switch
            {
                ResourceCategory.Basic => BasicStorageCaps[stLv],
                ResourceCategory.Farming => FarmingStorageCaps[stLv],
                _ => RareStorageCaps[stLv]
            };
        }

        public bool ModifyResource(string key, int delta)
        {
            if (string.IsNullOrEmpty(key)) return false;
            int current = Resources.Get(key);
            if (delta < 0)
            {
                if (current + delta < 0) return false;
                Resources.Set(key, current + delta);
                return true;
            }
            if (delta > 0)
            {
                int cap = GetMaxResourceCapacity(key);
                if (current < cap)
                {
                    Resources.Set(key, Math.Min(cap, current + delta));
                }
            }
            return true;
        }

        public BuildingUpkeepSpec GetBuildingUpkeep(string id, int level)
        {
            var spec = new BuildingUpkeepSpec();
            if (string.Equals(id, "storage", StringComparison.OrdinalIgnoreCase) || level < 4)
            {
                return spec;
            }

            int lvFactor = level - 3;
            bool goldSynergy = (FindBuilding("market")?.Level ?? 0) >= 5 && (FindBuilding("storage")?.Level ?? 0) >= 5;
            switch ((id ?? string.Empty).ToLowerInvariant())
            {
                case "cabin":
                    spec.PrimaryResource = "food";
                    spec.PrimaryAmount = lvFactor * 2 + 2;
                    break;
                case "infirmary":
                    spec.PrimaryResource = "food";
                    spec.PrimaryAmount = lvFactor * 3;
                    int infGold = (int)Math.Floor(spec.PrimaryAmount * 0.5);
                    if (goldSynergy && infGold > 0) infGold = Math.Max(1, (int)Math.Ceiling(infGold * 0.75));
                    if (infGold > 0)
                    {
                        spec.SecondaryResource = "gold";
                        spec.SecondaryAmount = infGold;
                    }
                    break;
                case "market":
                    spec.PrimaryResource = "food";
                    spec.PrimaryAmount = lvFactor * 4;
                    break;
                case "sanctuary":
                    int[] sancMap = { 0, 0, 0, 0, 5, 8, 11, 14, 18, 21, 25 };
                    spec.PrimaryResource = "ether";
                    spec.PrimaryAmount = sancMap[Math.Clamp(level, 0, 10)];
                    break;
                case "alchemy":
                case "arenagate":
                    spec.PrimaryResource = "ether";
                    spec.PrimaryAmount = lvFactor * 3;
                    break;
                case "blacksmith":
                case "tavern":
                    spec.PrimaryResource = "gold";
                    spec.PrimaryAmount = lvFactor * 25;
                    break;
            }
            return spec;
        }

        public bool ToggleBuildingPause(string buildingId)
        {
            var b = FindBuilding(buildingId);
            if (b == null || !b.Unlocked) return false;
            b.IsPaused = !b.IsPaused;
            return b.IsPaused;
        }

        public UpkeepTickResult ProcessUpkeepTick()
        {
            var res = new UpkeepTickResult();
            for (int i = 0; i < Buildings.Count; i++)
            {
                var b = Buildings[i];
                if (!b.Unlocked || b.IsPaused) continue;

                // Restore toward MaxLevel if arrears previously lowered Level and funds now suffice
                if (b.MaxLevel > b.Level)
                {
                    var restoreUpkeep = GetBuildingUpkeep(b.Id, b.Level + 1);
                    bool canRestore = restoreUpkeep.IsFree ||
                        (Resources.Get(restoreUpkeep.PrimaryResource) >= restoreUpkeep.PrimaryAmount &&
                         (string.IsNullOrEmpty(restoreUpkeep.SecondaryResource) || Resources.Get(restoreUpkeep.SecondaryResource) >= restoreUpkeep.SecondaryAmount));
                    if (canRestore)
                    {
                        b.Level++;
                        res.RestoredBuildings++;
                    }
                }

                var upkeep = GetBuildingUpkeep(b.Id, b.Level);
                if (upkeep.IsFree) continue;

                bool hasPrimary = Resources.Get(upkeep.PrimaryResource) >= upkeep.PrimaryAmount;
                bool hasSecondary = string.IsNullOrEmpty(upkeep.SecondaryResource) || Resources.Get(upkeep.SecondaryResource) >= upkeep.SecondaryAmount;
                if (hasPrimary && hasSecondary)
                {
                    Resources.Add(upkeep.PrimaryResource, -upkeep.PrimaryAmount);
                    res.TotalSpent[upkeep.PrimaryResource] = (res.TotalSpent.TryGetValue(upkeep.PrimaryResource, out int p) ? p : 0) + upkeep.PrimaryAmount;
                    if (!string.IsNullOrEmpty(upkeep.SecondaryResource) && upkeep.SecondaryAmount > 0)
                    {
                        Resources.Add(upkeep.SecondaryResource, -upkeep.SecondaryAmount);
                        res.TotalSpent[upkeep.SecondaryResource] = (res.TotalSpent.TryGetValue(upkeep.SecondaryResource, out int s) ? s : 0) + upkeep.SecondaryAmount;
                    }
                    res.PaidBuildings++;
                }
                else
                {
                    b.MaxLevel = Math.Max(b.MaxLevel, b.Level);
                    if (b.Level > 3) b.Level--;
                    b.IsPaused = true;
                    res.ArrearsDowngraded++;
                }
            }
            return res;
        }

        public bool StartConstruction(string buildingId, long nowUnix, int durationSeconds)
        {
            var b = FindBuilding(buildingId);
            if (b == null || b.IsUnderConstruction(nowUnix)) return false;

            GetUpgradeCost(b, out int wood, out int stone, out int gold);
            if (Resources.Wood < wood || Resources.Stone < stone || Resources.Gold < gold) return false;

            Resources.Wood -= wood;
            Resources.Stone -= stone;
            Resources.Gold -= gold;

            if (durationSeconds < 30)
            {
                b.Unlocked = true;
                b.Level++;
                b.MaxLevel = Math.Max(b.MaxLevel, b.Level);
                b.ConstructionEndUnix = 0;
                b.ConstructionTargetLevel = 0;
                return true;
            }

            b.ConstructionTargetLevel = b.Level + 1;
            b.ConstructionEndUnix = nowUnix + durationSeconds;
            return true;
        }

        public bool CompleteConstructionIfReady(string buildingId, long nowUnix, bool forceInstantFreeWindow = false)
        {
            var b = FindBuilding(buildingId);
            if (b == null || b.ConstructionEndUnix <= 0) return false;
            long remaining = b.ConstructionEndUnix - nowUnix;
            if (remaining <= 0 || (forceInstantFreeWindow && remaining < 30))
            {
                b.Unlocked = true;
                b.Level = Math.Max(b.Level + 1, b.ConstructionTargetLevel);
                b.MaxLevel = Math.Max(b.MaxLevel, b.Level);
                b.ConstructionEndUnix = 0;
                b.ConstructionTargetLevel = 0;
                return true;
            }
            return false;
        }

        public string GetBonfireDeadlockWarning()
        {
            int cabinLv = FindBuilding("cabin")?.Level ?? 0;
            int lumberLv = FindBuilding("lumberCamp")?.Level ?? 0;
            if ((cabinLv < 1 || lumberLv < 1) && Resources.Wood <= 25)
            {
                return "⚠️ 생존자 안식처/영목 벌채소 건설 전 목재가 부족해 성화 유지 데드락 위험이 있습니다.";
            }
            return string.Empty;
        }

        public OfflineSettlementReport CalculateOfflineSettlement(double elapsedSeconds, bool applyToResources = true)
        {
            double capped = Math.Max(0.0, Math.Min(MaxOfflineSeconds, elapsedSeconds));
            double minutes = capped / 60.0;
            double mult = BonfireWarmthActive ? BonfireWarmthMultiplier : 1.0;

            double gRate = 0, wRate = 0, sRate = 0, eRate = 0;
            for (int i = 0; i < Buildings.Count; i++)
            {
                var b = Buildings[i];
                if (!b.Unlocked || b.Level <= 0 || b.IsPaused) continue;
                double lvScale = 1.0 + (b.Level - 1) * 0.35;
                gRate += b.GoldPerMinute * lvScale;
                wRate += b.WoodPerMinute * lvScale;
                sRate += b.StonePerMinute * lvScale;
                eRate += b.EtherPerMinute * lvScale;
            }

            var report = new OfflineSettlementReport
            {
                CappedSeconds = capped,
                BonfireWarmthApplied = BonfireWarmthActive,
                GoldGained = (int)Math.Floor(gRate * minutes * mult),
                WoodGained = (int)Math.Floor(wRate * minutes * mult),
                StoneGained = (int)Math.Floor(sRate * minutes * mult),
                EtherGained = (int)Math.Floor(eRate * minutes * mult)
            };

            if (applyToResources)
            {
                Resources.Gold += report.GoldGained;
                Resources.Wood += report.WoodGained;
                Resources.Stone += report.StoneGained;
                Resources.Ether += report.EtherGained;
            }

            return report;
        }

        private static List<BuildingState> CreateDefaultBuildings()
        {
            return new List<BuildingState>
            {
                new BuildingState { Id = "bonfire", Name = "방주의 성화", Level = 1, Unlocked = true, BaseWoodCost = 10 },
                new BuildingState { Id = "butchery", Name = "야전 도축장", Level = 1, Unlocked = true, BaseWoodCost = 10, BaseStoneCost = 5 },
                new BuildingState { Id = "cabin", Name = "생존자 안식처", Level = 1, Unlocked = true, BaseWoodCost = 30, BaseStoneCost = 10, GoldPerMinute = 18 },
                new BuildingState { Id = "lumberCamp", Name = "영목 벌채소", Level = 1, Unlocked = true, BaseWoodCost = 50, BaseGoldCost = 100, WoodPerMinute = 12 },
                new BuildingState { Id = "quarry", Name = "에테르 광맥 시추소", Level = 0, Unlocked = false, BaseWoodCost = 40, BaseStoneCost = 30, BaseGoldCost = 150, StonePerMinute = 9 },
                new BuildingState { Id = "tavern", Name = "방주 선술집", Level = 0, Unlocked = false, BaseWoodCost = 80, BaseStoneCost = 50, BaseGoldCost = 300, GoldPerMinute = 25 },
                new BuildingState { Id = "blacksmith", Name = "대장간 병기창", Level = 0, Unlocked = false, BaseWoodCost = 100, BaseStoneCost = 80, BaseGoldCost = 500 },
                new BuildingState { Id = "sanctuary", Name = "전직 성소", Level = 0, Unlocked = false, BaseStoneCost = 120, BaseGoldCost = 1000, EtherPerMinute = 2.5 },
                new BuildingState { Id = "alchemy", Name = "연금술 공방", Level = 0, Unlocked = false, BaseStoneCost = 80, BaseGoldCost = 600, EtherPerMinute = 1.5 },
                new BuildingState { Id = "arenaGate", Name = "차원 관문", Level = 0, Unlocked = false, BaseStoneCost = 150, BaseGoldCost = 1500 },
                new BuildingState { Id = "storage", Name = "중앙 창고", Level = 0, Unlocked = false, BaseWoodCost = 100, BaseStoneCost = 50, BaseGoldCost = 200 },
                new BuildingState { Id = "infirmary", Name = "야전 병동", Level = 0, Unlocked = false, BaseWoodCost = 120 },
                new BuildingState { Id = "market", Name = "암시장", Level = 0, Unlocked = false, BaseWoodCost = 150, BaseStoneCost = 150, BaseGoldCost = 500, GoldPerMinute = 40 }
            };
        }
    }
}
