#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Exploration
{
    public enum BagOptionType
    {
        Small = 0,   // 12 slots, free, evade ambush +10%
        Medium = 1,  // 16 slots, default, 100G + 2 leather
        Large = 2,   // 20 slots, 300G + 30 ether + 1 void_shard
        Wagon = 3    // 30 slots, all stack caps = 99, 1 ad charge, auto-reverts to Medium on return
    }

    public enum CatalystType
    {
        Compass = 0,            // 10% portal/step + transport -1T (0T with Chrono Compass)
        BloodContract = 1,      // +10% monster encounter + 2x gold loot
        DimensionalWhistle = 2, // Wipeout recovers 10..50% per slot instead of 100% loss
        GoldenToad = 3          // Auto-converts normal resource drops to market buy-price gold
    }

    public enum CanonicalPresetType
    {
        Empty = 0, // all 0
        Basic = 1, // torch 1, food 1, pickaxe 1, rift_anchor 1
        Full = 2   // torch 3, food 3, all other 5 = 1
    }

    public static class SupplyItemId
    {
        // 7 base supplies
        public const string Torch = "torch";
        public const string DungeonFood = "dungeon_food";
        public const string Pickaxe = "pickaxe";
        public const string Bandage = "bandage";
        public const string HolyWater = "holy_water";
        public const string Key = "key";
        public const string RiftAnchor = "rift_anchor";

        // 7 enhanced supplies (Forge Lv.6+)
        public const string EnhancedTorch = "enhanced_torch";
        public const string EnhancedFood = "enhanced_food";
        public const string EnhancedPickaxe = "enhanced_pickaxe";
        public const string EnhancedBandage = "enhanced_bandage";
        public const string EnhancedHolyWater = "enhanced_holy_water";
        public const string EnhancedKey = "enhanced_key";
        public const string EnhancedRiftAnchor = "enhanced_rift_anchor";

        public static readonly string[] AllBase =
        {
            Torch, DungeonFood, Pickaxe, Bandage, HolyWater, Key, RiftAnchor
        };

        public static readonly string[] AllEnhanced =
        {
            EnhancedTorch, EnhancedFood, EnhancedPickaxe, EnhancedBandage, EnhancedHolyWater, EnhancedKey, EnhancedRiftAnchor
        };

        public static string GetEnhancedVariant(string baseId) => baseId switch
        {
            Torch => EnhancedTorch,
            DungeonFood => EnhancedFood,
            Pickaxe => EnhancedPickaxe,
            Bandage => EnhancedBandage,
            HolyWater => EnhancedHolyWater,
            Key => EnhancedKey,
            RiftAnchor => EnhancedRiftAnchor,
            _ => baseId
        };

        public static string GetDisplayName(string id) => id switch
        {
            Torch => "횃불",
            EnhancedTorch => "에테르 횃불",
            DungeonFood => "던전 식량",
            EnhancedFood => "던전 도시락",
            Pickaxe => "곡괭이",
            EnhancedPickaxe => "심연 곡괭이",
            Bandage => "붕대",
            EnhancedBandage => "성유 붕대",
            HolyWater => "성수",
            EnhancedHolyWater => "여신 성수",
            Key => "열쇠",
            EnhancedKey => "황금 열쇠",
            RiftAnchor => "균열의 닻",
            EnhancedRiftAnchor => "심연의 닻",
            _ => id
        };

        public static int GetGoldCost(string id) => id switch
        {
            Torch or EnhancedTorch => 40,
            DungeonFood or EnhancedFood => 40,
            Pickaxe or EnhancedPickaxe => 50,
            Bandage or EnhancedBandage => 45,
            HolyWater or EnhancedHolyWater => 60,
            Key or EnhancedKey => 50,
            RiftAnchor or EnhancedRiftAnchor => 120,
            _ => 0
        };

        public static bool IsBurnedOnReturn(string id)
        {
            return id == Torch || id == EnhancedTorch || id == DungeonFood || id == EnhancedFood;
        }
    }

    public sealed class BagOptionSpec
    {
        public BagOptionType Type { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Slots { get; set; }
        public bool AllStack99 { get; set; }
        public int GoldCost { get; set; }
        public string ShortBadge { get; set; } = string.Empty;
    }

    public sealed class ExpeditionPrepConfig
    {
        public const int MaxSupplyPerType = 10;
        public const int MaxCatalysts = 2;

        public int Floor { get; set; } = 1;
        public int AviciEntryTier { get; set; } = 1; // 1..10
        public BagOptionType BagOption { get; set; } = BagOptionType.Medium;
        public Dictionary<string, int> Supplies { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public List<CatalystType> SelectedCatalysts { get; } = new List<CatalystType>(MaxCatalysts);
        public bool UseEnhancedSupplies { get; set; }

        public ExpeditionPrepConfig()
        {
            ApplyCanonicalPreset(CanonicalPresetType.Basic);
        }

        public static BagOptionSpec GetBagSpec(BagOptionType bag) => bag switch
        {
            BagOptionType.Small => new BagOptionSpec { Type = bag, Name = "경량 백팩", Slots = 12, AllStack99 = false, GoldCost = 0, ShortBadge = "12칸 · 회피+10%" },
            BagOptionType.Large => new BagOptionSpec { Type = bag, Name = "완전 군장", Slots = 20, AllStack99 = false, GoldCost = 300, ShortBadge = "20칸" },
            BagOptionType.Wagon => new BagOptionSpec { Type = bag, Name = "짐수레", Slots = 30, AllStack99 = true, GoldCost = 0, ShortBadge = "30칸 · x99" },
            _ => new BagOptionSpec { Type = BagOptionType.Medium, Name = "표준 군장", Slots = 16, AllStack99 = false, GoldCost = 100, ShortBadge = "16칸" }
        };

        public static string GetCatalystName(CatalystType type) => type switch
        {
            CatalystType.Compass => "차원의 나침반",
            CatalystType.BloodContract => "피의 서약서",
            CatalystType.DimensionalWhistle => "차원의 호각",
            CatalystType.GoldenToad => "황금 두꺼비",
            _ => type.ToString()
        };

        public void SetSupplyCount(string baseId, int count)
        {
            Supplies[baseId] = Math.Clamp(count, 0, MaxSupplyPerType);
        }

        public int GetSupplyCount(string baseId)
        {
            return Supplies.TryGetValue(baseId, out int v) ? v : 0;
        }

        public void ApplyCanonicalPreset(CanonicalPresetType preset)
        {
            Supplies.Clear();
            foreach (string id in SupplyItemId.AllBase) Supplies[id] = 0;

            switch (preset)
            {
                case CanonicalPresetType.Basic:
                    Supplies[SupplyItemId.Torch] = 1;
                    Supplies[SupplyItemId.DungeonFood] = 1;
                    Supplies[SupplyItemId.Pickaxe] = 1;
                    Supplies[SupplyItemId.RiftAnchor] = 1;
                    break;
                case CanonicalPresetType.Full:
                    Supplies[SupplyItemId.Torch] = 3;
                    Supplies[SupplyItemId.DungeonFood] = 3;
                    Supplies[SupplyItemId.Pickaxe] = 1;
                    Supplies[SupplyItemId.Bandage] = 1;
                    Supplies[SupplyItemId.HolyWater] = 1;
                    Supplies[SupplyItemId.Key] = 1;
                    Supplies[SupplyItemId.RiftAnchor] = 1;
                    break;
            }
        }

        public bool ToggleCatalyst(CatalystType cat)
        {
            if (SelectedCatalysts.Contains(cat))
            {
                SelectedCatalysts.Remove(cat);
                return true;
            }
            if (SelectedCatalysts.Count >= MaxCatalysts) return false;
            SelectedCatalysts.Add(cat);
            return true;
        }
    }

    public static class ExpeditionPrepValidator
    {
        public static bool CanLaunch(SquadManager? squad, InfirmaryService? infirmary, out string blockReason)
        {
            blockReason = string.Empty;
            if (squad == null)
            {
                blockReason = "원정대 데이터 없음";
                return false;
            }

            var party = squad.GetActiveParty();
            if (party.Count < 3)
            {
                blockReason = $"3인 필수 ({party.Count}/3)";
                return false;
            }

            if (infirmary != null)
            {
                for (int i = 0; i < party.Count; i++)
                {
                    if (infirmary.AdmittedHeroIds.Contains(party[i].HeroId))
                    {
                        blockReason = $"병동 입원 중: {party[i].Name}";
                        return false;
                    }
                }
            }

            return true;
        }

        public static int GetPositionAggroWeight(LimboTales.Core.Models.PositionSlot slot) => slot switch
        {
            LimboTales.Core.Models.PositionSlot.Front => 5,
            LimboTales.Core.Models.PositionSlot.Mid => 3,
            _ => 1
        };
    }
}
