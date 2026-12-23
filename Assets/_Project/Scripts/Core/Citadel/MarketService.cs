#nullable enable
using System;
using System.Collections.Generic;

namespace LimboTales.Core.Citadel
{
    public sealed class MarketStockEntry
    {
        public string ResourceKey { get; set; } = string.Empty;
        public int Current { get; set; }
        public int Max { get; set; }
        public long RestockAtUnix { get; set; }
        public bool IsSoldOut => Current <= 0;
    }

    public sealed class MarketPerks
    {
        public int BuyDiscountPct { get; set; }
        public int SellBonusPct { get; set; }
    }

    /// <summary>
    /// Black Market exchange service with Lv.8 perks, per-item stock limits, and 10m restock cooldowns.
    /// </summary>
    public sealed class MarketService
    {
        public const long RestockCooldownSeconds = 600;
        private readonly Dictionary<string, MarketStockEntry> _stock = new Dictionary<string, MarketStockEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, int> BaseUnitPrices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["wood"] = 6,
            ["stone"] = 8,
            ["iron"] = 16,
            ["food"] = 7,
            ["ether"] = 28,
            ["herb"] = 14,
            ["leather"] = 16,
            ["silk"] = 20,
            ["coal"] = 18,
            ["bone"] = 22,
            ["crystal"] = 80,
            ["void_shard"] = 140
        };

        public static MarketPerks GetMarketPerks(int marketLevel)
        {
            return marketLevel >= 8
                ? new MarketPerks { BuyDiscountPct = 10, SellBonusPct = 15 }
                : new MarketPerks();
        }

        public static int GetBaseUnitPrice(string resKey)
        {
            return BaseUnitPrices.TryGetValue(resKey ?? string.Empty, out int price) ? price : 25;
        }

        public static int GetMaxStockForResource(string resKey, int marketLevel)
        {
            int mult = Math.Max(1, marketLevel);
            return ResourceKeys.GetCategory(resKey) switch
            {
                ResourceCategory.Basic => 30 + mult * 15,
                ResourceCategory.Farming => 15 + mult * 8,
                _ => 5 + mult * 2
            };
        }

        public MarketStockEntry GetStockInfo(string resKey, int marketLevel, long nowUnix)
        {
            int max = GetMaxStockForResource(resKey, Math.Max(1, marketLevel));
            if (!_stock.TryGetValue(resKey, out var entry))
            {
                entry = new MarketStockEntry { ResourceKey = resKey, Current = max, Max = max };
                _stock[resKey] = entry;
            }
            entry.Max = max;

            if (entry.Current <= 0)
            {
                if (entry.RestockAtUnix <= 0) entry.RestockAtUnix = nowUnix + RestockCooldownSeconds;
                if (nowUnix >= entry.RestockAtUnix)
                {
                    entry.Current = max;
                    entry.RestockAtUnix = 0;
                }
            }
            return entry;
        }

        public int GetBuyUnitPrice(string resKey, int marketLevel)
        {
            int basePrice = GetBaseUnitPrice(resKey);
            var perks = GetMarketPerks(marketLevel);
            return Math.Max(1, (int)Math.Round(basePrice * (1.0 - perks.BuyDiscountPct / 100.0)));
        }

        public int GetSellUnitPrice(string resKey, int marketLevel)
        {
            int basePrice = Math.Max(1, (int)Math.Round(GetBaseUnitPrice(resKey) * 0.65));
            var perks = GetMarketPerks(marketLevel);
            return Math.Max(1, (int)Math.Round(basePrice * (1.0 + perks.SellBonusPct / 100.0)));
        }

        public bool TryBuyResource(EconomySimulator econ, string resKey, int amount, long nowUnix)
        {
            if (econ == null || amount <= 0 || string.Equals(resKey, "gold", StringComparison.OrdinalIgnoreCase)) return false;
            var market = econ.FindBuilding("market");
            if (market == null || market.Level <= 0 || market.IsPaused) return false;

            var stock = GetStockInfo(resKey, market.Level, nowUnix);
            if (stock.Current < amount) return false;

            int unitPrice = GetBuyUnitPrice(resKey, market.Level);
            int totalGold = unitPrice * amount;
            if (econ.Resources.Gold < totalGold) return false;

            econ.Resources.Gold -= totalGold;
            econ.ModifyResource(resKey, amount);
            stock.Current -= amount;
            if (stock.Current <= 0)
            {
                stock.Current = 0;
                stock.RestockAtUnix = nowUnix + RestockCooldownSeconds;
            }
            return true;
        }

        public bool TrySellResource(EconomySimulator econ, string resKey, int amount, long nowUnix)
        {
            if (econ == null || amount <= 0 || string.Equals(resKey, "gold", StringComparison.OrdinalIgnoreCase)) return false;
            var market = econ.FindBuilding("market");
            if (market == null || market.Level <= 0 || market.IsPaused) return false;
            if (econ.Resources.Get(resKey) < amount) return false;

            int totalGold = GetSellUnitPrice(resKey, market.Level) * amount;
            econ.ModifyResource(resKey, -amount);
            econ.ModifyResource("gold", totalGold);
            return true;
        }
    }
}
