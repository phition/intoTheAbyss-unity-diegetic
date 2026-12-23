#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Combat;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Equipment
{
    public static class EquipmentEngine
    {
        public const int MaxEnhanceLevel = 15;
        public const int MaxAwakeningLevel = 3;

        public static WeaponType DetectWeaponType(string? nameOrId, CharacterClassRole? role = null)
        {
            if (!string.IsNullOrWhiteSpace(nameOrId))
            {
                string raw = nameOrId!;
                string lower = raw.ToLowerInvariant();
                if (lower.Contains("staff") || lower.Contains("rod") || lower.Contains("wand") || lower.Contains("orb") ||
                    raw.Contains("지팡이") || raw.Contains("마도봉") || raw.Contains("로드") || raw.Contains("완드") || raw.Contains("오브"))
                {
                    return WeaponType.Staff;
                }
                if (lower.Contains("gun") || lower.Contains("rifle") || lower.Contains("cannon") || lower.Contains("buster") ||
                    raw.Contains("총") || raw.Contains("포") || raw.Contains("권총"))
                {
                    return WeaponType.Gun;
                }
                if (lower.Contains("bow") || lower.Contains("crossbow") || raw.Contains("활") || raw.Contains("궁") || raw.Contains("석궁"))
                {
                    return WeaponType.Bow;
                }
                if (lower.Contains("spear") || lower.Contains("lance") || lower.Contains("hammer") || lower.Contains("mace") ||
                    raw.Contains("창") || raw.Contains("랜스") || raw.Contains("망치") || raw.Contains("해머") || raw.Contains("둔기") || raw.Contains("메이스"))
                {
                    return WeaponType.Spear;
                }
                if (lower.Contains("dagger") || lower.Contains("knife") || lower.Contains("scythe") ||
                    raw.Contains("단검") || raw.Contains("비수") || raw.Contains("단도") || raw.Contains("낫"))
                {
                    return WeaponType.Dagger;
                }
                if (lower.Contains("sword") || lower.Contains("blade") || lower.Contains("axe") ||
                    raw.Contains("검") || raw.Contains("도끼") || raw.Contains("태도"))
                {
                    return WeaponType.Sword;
                }
            }

            if (role.HasValue)
            {
                return role.Value switch
                {
                    CharacterClassRole.DealerMag or CharacterClassRole.Healer => WeaponType.Staff,
                    CharacterClassRole.Gunner => WeaponType.Gun,
                    CharacterClassRole.DealerPhy => WeaponType.Dagger,
                    _ => WeaponType.Sword
                };
            }
            return WeaponType.Sword;
        }

        public static void RecalculateStats(EquipmentItemDef item, EquipmentCatalogData? catalog = null)
        {
            if (item == null) return;

            if (!item.HasBaseStatsSnapshot)
            {
                item.BaseHp = item.BonusHp;
                item.BaseMp = item.BonusMp;
                item.BaseAtk = item.BonusAtk;
                item.BaseDef = item.BonusDef;
                item.BaseSpd = item.BonusSpd;
                item.BaseLuck = item.BonusLuck;
                item.BaseDefPenetration = item.BonusDefPenetration;
                item.HasBaseStatsSnapshot = true;
            }

            if (item.Slot == EquipmentSlotType.Weapon && item.WeaponType == WeaponType.None)
            {
                item.WeaponType = DetectWeaponType($"{item.TemplateId} {item.Name}");
            }

            double enhMult = 1.0 + Math.Max(0, item.EnhanceLevel) * 0.12;
            double awkMult = 1.0 + Math.Max(0, item.AwakeningLevel) * 0.15;
            double mult = enhMult * awkMult;

            int hp = (int)Math.Round(item.BaseHp * mult);
            int mp = (int)Math.Round(item.BaseMp * mult);
            int atk = (int)Math.Round(item.BaseAtk * mult);
            int def = (int)Math.Round(item.BaseDef * mult);
            int spd = (int)Math.Round(item.BaseSpd * mult);
            double luck = Math.Round(item.BaseLuck * mult, 1);
            double pierce = item.BaseDefPenetration;

            if (catalog != null)
            {
                if (!string.IsNullOrEmpty(item.PrefixEnchantId) && catalog.Enchants.TryGetValue(item.PrefixEnchantId, out var pre))
                {
                    hp += pre.Hp;
                    mp += pre.Mp;
                    atk += pre.Atk;
                    def += pre.Def;
                    spd += pre.Spd;
                    luck += pre.Luck;
                    pierce += pre.DefPenetration;
                }
                if (!string.IsNullOrEmpty(item.SuffixEnchantId) && catalog.Enchants.TryGetValue(item.SuffixEnchantId, out var suf))
                {
                    hp += suf.Hp;
                    mp += suf.Mp;
                    atk += suf.Atk;
                    def += suf.Def;
                    spd += suf.Spd;
                    luck += suf.Luck;
                    pierce += suf.DefPenetration;
                }
            }

            item.BonusHp = hp;
            item.BonusMp = mp;
            item.BonusAtk = atk;
            item.BonusDef = def;
            item.BonusSpd = spd;
            item.BonusLuck = luck;
            item.BonusDefPenetration = Math.Min(80.0, Math.Max(0.0, pierce));
        }

        public static int GetEnhanceGoldCost(EquipmentItemDef item)
        {
            if (item == null) return 9999;
            return 120 * (item.EnhanceLevel + 1) * Math.Max(1, item.Tier);
        }

        public static bool TryEnhance(EquipmentItemDef item, EconomySimulator econ, EquipmentCatalogData? catalog = null)
        {
            if (item == null || econ == null) return false;
            if (item.EnhanceLevel >= MaxEnhanceLevel) return false;
            int cost = GetEnhanceGoldCost(item);
            if (econ.Resources.Gold < cost) return false;

            econ.Resources.Gold -= cost;
            item.EnhanceLevel++;
            RecalculateStats(item, catalog);
            return true;
        }

        public static bool TryAwaken(EquipmentItemDef item, EconomySimulator econ, EquipmentCatalogData? catalog = null)
        {
            if (item == null || econ == null) return false;
            if (item.AwakeningLevel >= MaxAwakeningLevel) return false;
            int requiredEnhance = (item.AwakeningLevel + 1) * 5;
            if (item.EnhanceLevel < requiredEnhance) return false;

            int goldCost = 400 * (item.AwakeningLevel + 1);
            int etherCost = 5 * (item.AwakeningLevel + 1);
            if (econ.Resources.Gold < goldCost || econ.Resources.Ether < etherCost) return false;

            econ.Resources.Gold -= goldCost;
            econ.Resources.Ether -= etherCost;
            item.AwakeningLevel++;
            RecalculateStats(item, catalog);
            return true;
        }

        public static bool TryEnchant(
            EquipmentItemDef item,
            bool isPrefix,
            EquipmentCatalogData catalog,
            EconomySimulator econ,
            IRandomProvider rng,
            string? specificEnchantId = null)
        {
            if (item == null || catalog == null || econ == null) return false;
            const int enchantGoldCost = 200;
            if (econ.Resources.Gold < enchantGoldCost) return false;

            EnchantOptionDef? chosen = null;
            if (!string.IsNullOrEmpty(specificEnchantId) &&
                catalog.Enchants.TryGetValue(specificEnchantId!, out var exact) &&
                exact.IsPrefix == isPrefix)
            {
                chosen = exact;
            }
            else
            {
                var pool = catalog.GetEnchantsForSlot(isPrefix, item.Slot);
                if (pool.Count == 0) return false;
                chosen = pool[rng.NextInt(0, pool.Count)];
            }

            econ.Resources.Gold -= enchantGoldCost;
            if (isPrefix) item.PrefixEnchantId = chosen.Id;
            else item.SuffixEnchantId = chosen.Id;
            RecalculateStats(item, catalog);
            return true;
        }

        public static bool TryPurify(EquipmentItemDef item, EconomySimulator econ, EquipmentCatalogData? catalog = null)
        {
            if (item == null || econ == null) return false;
            if (!item.IsCorrupted && !item.IsCursed) return false;
            const int purifyGold = 150;
            const int purifyEther = 2;
            if (econ.Resources.Gold < purifyGold || econ.Resources.Ether < purifyEther) return false;

            econ.Resources.Gold -= purifyGold;
            econ.Resources.Ether -= purifyEther;
            item.IsCorrupted = false;
            item.IsCursed = false;
            RecalculateStats(item, catalog);
            return true;
        }

        public static EquipmentItemDef? TryCraftFromRecipe(
            string recipeId,
            EquipmentCatalogData catalog,
            EconomySimulator econ,
            SquadManager squad,
            IRandomProvider rng,
            int forgeLevel = 1)
        {
            if (catalog == null || econ == null || squad == null) return null;
            if (!catalog.Recipes.TryGetValue(recipeId, out var rec)) return null;
            if (econ.Resources.Gold < rec.CostGold) return null;

            econ.Resources.Gold -= rec.CostGold;
            EquipmentRarity rolledRarity = rec.Rarity;
            if (rolledRarity < EquipmentRarity.Epic && forgeLevel >= 3)
            {
                double roll = rng.NextDouble();
                if (roll < 0.15) rolledRarity = EquipmentRarity.Rare;
                else if (roll < 0.45 && rolledRarity == EquipmentRarity.Common) rolledRarity = EquipmentRarity.Uncommon;
            }

            double rarityScale = rolledRarity switch
            {
                EquipmentRarity.Uncommon => 1.15,
                EquipmentRarity.Rare => 1.30,
                EquipmentRarity.Epic => 1.50,
                EquipmentRarity.Legendary => 1.75,
                _ => 1.0
            };

            string uid = $"craft_{rec.Id}_{squad.Inventory.Count + 1}_{rng.NextInt(100, 999)}";
            var item = new EquipmentItemDef
            {
                Id = uid,
                TemplateId = rec.Id,
                Name = rec.Name,
                Slot = rec.Slot,
                WeaponType = rec.Slot == EquipmentSlotType.Weapon
                    ? (rec.WeaponType != WeaponType.None ? rec.WeaponType : DetectWeaponType(rec.Name))
                    : WeaponType.None,
                Tier = Math.Max(1, rec.Tier),
                Rarity = rolledRarity,
                SetId = rec.SetId,
                BaseHp = (int)Math.Round(rec.Hp * rarityScale),
                BaseMp = (int)Math.Round(rec.Mp * rarityScale),
                BaseAtk = (int)Math.Round(rec.Atk * rarityScale),
                BaseDef = (int)Math.Round(rec.Def * rarityScale),
                BaseSpd = (int)Math.Round(rec.Spd * rarityScale),
                BaseLuck = Math.Round(rec.Luck * rarityScale, 1),
                BaseDefPenetration = rec.DefPenetration,
                HasBaseStatsSnapshot = true
            };
            item.BonusHp = item.BaseHp;
            item.BonusMp = item.BaseMp;
            item.BonusAtk = item.BaseAtk;
            item.BonusDef = item.BaseDef;
            item.BonusSpd = item.BaseSpd;
            item.BonusLuck = item.BaseLuck;
            item.BonusDefPenetration = item.BaseDefPenetration;
            RecalculateStats(item, catalog);

            squad.Inventory.Add(item);
            return item;
        }

        // =====================================================================
        // Canonical Legacy-Bible SSOT Methods (Phase 0 Normalization)
        // Preserves all legacy prototype methods above so 53 existing tests stay green.
        // =====================================================================

        public const int CanonicalMaxEnhanceLevel = 10;
        public const int AwakeningShardCost = 3;

        public readonly struct EnhanceRateInfo
        {
            public int SuccessPct { get; }
            public int KeepPct { get; }
            public int DropPct { get; }

            public EnhanceRateInfo(int successPct, int keepPct, int dropPct)
            {
                SuccessPct = successPct;
                KeepPct = keepPct;
                DropPct = dropPct;
            }
        }

        public readonly struct ForgeRarityRates
        {
            public int CommonPct { get; }
            public int RarePct { get; }
            public int EpicPct { get; }
            public int LegendaryPct { get; }

            public ForgeRarityRates(int commonPct, int rarePct, int epicPct, int legendaryPct)
            {
                CommonPct = commonPct;
                RarePct = rarePct;
                EpicPct = epicPct;
                LegendaryPct = legendaryPct;
            }
        }

        public sealed class CanonicalActionResult
        {
            public bool Success { get; set; }
            public string Outcome { get; set; } = string.Empty; // success | keep | drop | protected | destroyed | error
            public string Message { get; set; } = string.Empty;
            public int NewLevel { get; set; }
            public int NewAwakeningLevel { get; set; }
            public double PurifyRollMultiplier { get; set; } = 1.0;
        }

        private static readonly double[] TierScale = { 1.0, 1.35, 1.8, 2.3, 3.2, 4.2, 5.5, 7.0, 9.0, 11.5 };

        public static EnhanceRateInfo GetEnhanceRateInfo(int currentLevel) => currentLevel switch
        {
            <= 2 => new EnhanceRateInfo(100, 0, 0),
            3 => new EnhanceRateInfo(75, 20, 5),
            4 => new EnhanceRateInfo(60, 25, 15),
            5 => new EnhanceRateInfo(45, 30, 25),
            6 => new EnhanceRateInfo(35, 30, 35),
            7 => new EnhanceRateInfo(25, 35, 40),
            8 => new EnhanceRateInfo(15, 35, 50),
            _ => new EnhanceRateInfo(8, 32, 60)
        };

        public static int GetForgeMaxEnhanceLevel(int forgeLevel)
        {
            if (forgeLevel < 3) return 0;
            if (forgeLevel <= 4) return 5;
            if (forgeLevel <= 6) return 8;
            return 10;
        }

        public static ForgeRarityRates GetForgeRarityRates(int forgeLevel) => Math.Clamp(forgeLevel, 1, 10) switch
        {
            1 or 2 => new ForgeRarityRates(100, 0, 0, 0),
            3 => new ForgeRarityRates(70, 30, 0, 0),
            4 => new ForgeRarityRates(62, 38, 0, 0),
            5 => new ForgeRarityRates(54, 46, 0, 0),
            6 => new ForgeRarityRates(46, 40, 14, 0),
            7 => new ForgeRarityRates(39, 42, 19, 0),
            8 => new ForgeRarityRates(32, 44, 24, 0),
            9 => new ForgeRarityRates(25, 46, 29, 0),
            _ => new ForgeRarityRates(12, 46, 32, 10)
        };

        public static double GetForgeDiscountMultiplier(int forgeLevel)
        {
            int discountPct = Math.Min(50, Math.Max(0, forgeLevel) * 3);
            return Math.Max(0.5, (100 - discountPct) / 100.0);
        }

        /// <summary>
        /// Generates the 120 dynamic forge templates (T1..T10 x 12 base equipment slots/types)
        /// scaled by TIER_SCALE and Forge level discount (up to -50%).
        /// </summary>
        public static List<EquipmentRecipeDef> GetDynamicForgeRecipes(int forgeLevel, EquipmentCatalogData catalog)
        {
            var result = new List<EquipmentRecipeDef>(120);
            if (catalog == null) return result;

            double disc = GetForgeDiscountMultiplier(forgeLevel);
            var baseTemplates = new List<EquipmentRecipeDef>(12);
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var rec in catalog.Recipes.Values)
            {
                string key = rec.Slot == EquipmentSlotType.Weapon
                    ? $"w_{rec.WeaponType}"
                    : (rec.Slot == EquipmentSlotType.Armor ? $"a_{rec.Name}" : $"acc_{rec.Name}");
                if (rec.Tier == 1 && seenKeys.Add(key) && baseTemplates.Count < 12)
                {
                    baseTemplates.Add(rec);
                }
            }

            // Guarantee exact 12 canonical base templates if catalog has fewer T1 entries
            if (baseTemplates.Count < 12)
            {
                string[] fallbackIds =
                {
                    "sword", "spear", "gun", "bow", "staff", "dagger",
                    "leather_armor", "plate_armor", "robe",
                    "ring", "necklace", "amulet"
                };
                string[] fallbackNames =
                {
                    "검", "창", "마총", "활", "지팡이", "단검",
                    "가죽 갑옷", "판금 갑옷", "로브",
                    "반지", "목걸이", "부적"
                };
                for (int i = 0; i < fallbackIds.Length && baseTemplates.Count < 12; i++)
                {
                    if (seenKeys.Contains(fallbackIds[i])) continue;
                    var slot = i < 6 ? EquipmentSlotType.Weapon : (i < 9 ? EquipmentSlotType.Armor : EquipmentSlotType.Accessory);
                    var wType = i switch
                    {
                        0 => WeaponType.Sword,
                        1 => WeaponType.Spear,
                        2 => WeaponType.Gun,
                        3 => WeaponType.Bow,
                        4 => WeaponType.Staff,
                        5 => WeaponType.Dagger,
                        _ => WeaponType.None
                    };
                    baseTemplates.Add(new EquipmentRecipeDef
                    {
                        Id = fallbackIds[i],
                        Name = fallbackNames[i],
                        Slot = slot,
                        WeaponType = wType,
                        Tier = 1,
                        Rarity = EquipmentRarity.Common,
                        CostGold = i < 6 ? 120 : (i < 9 ? 140 : 160),
                        Atk = i < 6 ? 14 : 0,
                        Def = (i >= 6 && i < 9) ? 10 : 0,
                        Hp = (i >= 6 && i < 9) ? 60 : (i == 9 ? 30 : 0),
                        Mp = i == 4 || i == 8 || i >= 9 ? 40 : 0
                    });
                }
            }

            for (int tier = 1; tier <= 10; tier++)
            {
                double tScale = TierScale[tier - 1];
                for (int i = 0; i < baseTemplates.Count; i++)
                {
                    var b = baseTemplates[i];
                    string key = b.WeaponType != WeaponType.None ? b.WeaponType.ToString().ToLowerInvariant() : b.Id;
                    result.Add(new EquipmentRecipeDef
                    {
                        Id = $"forge_t{tier}_{key}",
                        Name = $"T{tier} {b.Name}",
                        Slot = b.Slot,
                        WeaponType = b.WeaponType,
                        Tier = tier,
                        Rarity = EquipmentRarity.Common,
                        CostGold = Math.Max(10, (int)Math.Round(b.CostGold * tScale * disc)),
                        Hp = (int)Math.Round(b.Hp * tScale),
                        Mp = (int)Math.Round(b.Mp * tScale),
                        Atk = (int)Math.Round(b.Atk * tScale),
                        Def = (int)Math.Round(b.Def * tScale),
                        Spd = b.Spd > 0 ? Math.Min(20, b.Spd + (tier - 1)) : 0,
                        Luck = b.Luck > 0 ? Math.Round(b.Luck + (tier - 1) * 1.2, 1) : 0,
                        DefPenetration = b.DefPenetration
                    });
                }
            }
            return result;
        }

        public static string BuildEquipmentDisplayName(EquipmentItemDef item)
        {
            string baseName = !string.IsNullOrEmpty(item.BaseName) ? item.BaseName : StripDisplayPrefixes(item.Name);
            string awkPrefix = item.AwakeningLevel > 0 ? $"[★{item.AwakeningLevel}각성] " : string.Empty;
            return $"{awkPrefix}{baseName}";
        }

        private static string StripDisplayPrefixes(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string s = name.Trim();
            while (s.StartsWith("[★") && s.Contains("각성]"))
            {
                int end = s.IndexOf("각성]", StringComparison.Ordinal);
                s = s.Substring(end + 3).TrimStart();
            }
            return s;
        }

        /// <summary>
        /// Canonical compound stat recalculation:
        /// 1. Snapshot base stats (with BaseName preserved).
        /// 2. Apply PurifyStatMultiplier (0.70..1.30) to base stats BEFORE compound enhance loop.
        /// 3. Apply +0..+10 compound loop: floor(stat*1.05 + flat) per level.
        /// 4. Add Prefix/Suffix enchant stats EXACTLY ONCE (fixes [CODE FACT] #14 double counting).
        /// </summary>
        public static void RecalculateStatsCanonical(EquipmentItemDef item, EquipmentCatalogData? catalog = null)
        {
            if (item == null) return;

            if (!item.HasBaseStatsSnapshot)
            {
                item.BaseHp = item.BonusHp;
                item.BaseMp = item.BonusMp;
                item.BaseAtk = item.BonusAtk;
                item.BaseDef = item.BonusDef;
                item.BaseSpd = item.BonusSpd;
                item.BaseLuck = item.BonusLuck;
                item.BaseDefPenetration = item.BonusDefPenetration;
                item.HasBaseStatsSnapshot = true;
            }
            if (string.IsNullOrEmpty(item.BaseName))
            {
                item.BaseName = StripDisplayPrefixes(item.Name);
            }

            if (item.Slot == EquipmentSlotType.Weapon && item.WeaponType == WeaponType.None)
            {
                item.WeaponType = DetectWeaponType($"{item.TemplateId} {item.BaseName}");
            }

            double purifyMult = item.PurifyStatMultiplier > 0 ? item.PurifyStatMultiplier : 1.0;
            int hp = item.BaseHp > 0 ? Math.Max(1, (int)Math.Round(item.BaseHp * purifyMult)) : 0;
            int mp = item.BaseMp > 0 ? Math.Max(1, (int)Math.Round(item.BaseMp * purifyMult)) : 0;
            int atk = item.BaseAtk > 0 ? Math.Max(1, (int)Math.Round(item.BaseAtk * purifyMult)) : 0;
            int def = item.BaseDef > 0 ? Math.Max(1, (int)Math.Round(item.BaseDef * purifyMult)) : 0;
            int spd = item.BaseSpd;
            double luck = item.BaseLuck;
            double pierce = item.BaseDefPenetration;

            int enhLevels = Math.Clamp(item.EnhanceLevel, 0, CanonicalMaxEnhanceLevel);
            for (int lv = 0; lv < enhLevels; lv++)
            {
                if (atk > 0) atk = (int)Math.Floor(atk * 1.05 + 4);
                if (def > 0) def = (int)Math.Floor(def * 1.05 + 3);
                if (hp > 0) hp = (int)Math.Floor(hp * 1.05 + 25);
                if (mp > 0) mp = (int)Math.Floor(mp * 1.05 + 15);
                if (spd > 0) spd = Math.Min(30, spd + 1);
                if (luck > 0) luck = Math.Min(60.0, luck + 1.0);
            }

            if (catalog != null)
            {
                if (!string.IsNullOrEmpty(item.PrefixEnchantId) && catalog.Enchants.TryGetValue(item.PrefixEnchantId, out var pre))
                {
                    hp += pre.Hp;
                    mp += pre.Mp;
                    atk += pre.Atk;
                    def += pre.Def;
                    spd += pre.Spd;
                    luck += pre.Luck;
                    pierce += pre.DefPenetration;
                }
                if (!string.IsNullOrEmpty(item.SuffixEnchantId) && catalog.Enchants.TryGetValue(item.SuffixEnchantId, out var suf))
                {
                    hp += suf.Hp;
                    mp += suf.Mp;
                    atk += suf.Atk;
                    def += suf.Def;
                    spd += suf.Spd;
                    luck += suf.Luck;
                    pierce += suf.DefPenetration;
                }
            }

            item.BonusHp = hp;
            item.BonusMp = mp;
            item.BonusAtk = atk;
            item.BonusDef = def;
            item.BonusSpd = spd;
            item.BonusLuck = luck;
            item.BonusDefPenetration = Math.Min(100.0, Math.Max(0.0, pierce));
            item.Name = BuildEquipmentDisplayName(item);
        }

        public static CanonicalActionResult TryEnhanceCanonical(
            EquipmentItemDef item,
            EconomySimulator econ,
            int forgeLevel,
            IRandomProvider rng,
            EquipmentCatalogData? catalog = null,
            string? forcedOutcome = null)
        {
            if (item == null || econ == null)
                return new CanonicalActionResult { Outcome = "error", Message = "잘못된 요청" };

            int maxAllowed = GetForgeMaxEnhanceLevel(forgeLevel);
            if (maxAllowed <= 0)
                return new CanonicalActionResult { Outcome = "error", NewLevel = item.EnhanceLevel, Message = "대장간 Lv.3 이상 필요" };
            if (item.EnhanceLevel >= maxAllowed)
                return new CanonicalActionResult { Outcome = "error", NewLevel = item.EnhanceLevel, Message = $"현재 대장간 상한(+{maxAllowed}) 도달" };

            double disc = GetForgeDiscountMultiplier(forgeLevel);
            int n = item.EnhanceLevel + 1;
            int baseGold = item.Rarity switch
            {
                EquipmentRarity.Rare => 500,
                EquipmentRarity.Epic => 1000,
                EquipmentRarity.Legendary => 2800,
                _ => 250
            };
            int goldCost = Math.Max(10, (int)Math.Round(n * baseGold * disc));
            if (econ.Resources.Gold < goldCost)
                return new CanonicalActionResult { Outcome = "error", NewLevel = item.EnhanceLevel, Message = $"골드 부족 ({econ.Resources.Gold}/{goldCost})" };

            econ.Resources.Gold -= goldCost;
            var rates = GetEnhanceRateInfo(item.EnhanceLevel);
            string outcome;
            if (!string.IsNullOrEmpty(forcedOutcome))
            {
                outcome = forcedOutcome!.ToLowerInvariant();
            }
            else
            {
                int roll = rng.NextInt(0, 100);
                outcome = roll < rates.SuccessPct ? "success" : (roll < rates.SuccessPct + rates.KeepPct ? "keep" : "drop");
            }

            if (outcome == "success")
            {
                item.EnhanceLevel = Math.Min(CanonicalMaxEnhanceLevel, item.EnhanceLevel + 1);
                RecalculateStatsCanonical(item, catalog);
                return new CanonicalActionResult { Success = true, Outcome = "success", NewLevel = item.EnhanceLevel, Message = $"강화 성공! +{item.EnhanceLevel}" };
            }
            if (outcome == "drop" && item.EnhanceLevel > 0)
            {
                item.EnhanceLevel = Math.Max(0, item.EnhanceLevel - 1);
                RecalculateStatsCanonical(item, catalog);
                return new CanonicalActionResult { Success = false, Outcome = "drop", NewLevel = item.EnhanceLevel, Message = $"강화 하락 +{item.EnhanceLevel}" };
            }
            RecalculateStatsCanonical(item, catalog);
            return new CanonicalActionResult { Success = false, Outcome = "keep", NewLevel = item.EnhanceLevel, Message = $"강화 유지 (+{item.EnhanceLevel})" };
        }

        public static int GetAwakenSuccessRatePct(int currentAwakeningLevel, bool hasAkashicCrownCore)
        {
            int baseRate = currentAwakeningLevel switch
            {
                0 => 20,
                1 => 10,
                2 => 5,
                _ => 0
            };
            return baseRate > 0 ? baseRate + (hasAkashicCrownCore ? 2 : 0) : 0;
        }

        public static CanonicalActionResult TryAwakenCanonical(
            EquipmentItemDef item,
            EconomySimulator econ,
            SquadManager squad,
            int forgeLevel,
            bool hasAkashicCrownCore,
            IRandomProvider rng,
            EquipmentCatalogData? catalog = null,
            bool? forcedSuccess = null)
        {
            if (item == null || econ == null || squad == null)
                return new CanonicalActionResult { Outcome = "error", Message = "잘못된 요청" };
            if (forgeLevel < 10)
                return new CanonicalActionResult { Outcome = "error", Message = "대장간 Lv.10 필수" };
            if (item.EnhanceLevel < CanonicalMaxEnhanceLevel)
                return new CanonicalActionResult { Outcome = "error", Message = "+10 강화 장비만 각성 가능" };
            if (item.AwakeningLevel >= MaxAwakeningLevel)
                return new CanonicalActionResult { Outcome = "error", Message = "최대 각성(★3) 완료" };

            int goldCost = Math.Max(100, (int)Math.Round(11 * 1000 * GetForgeDiscountMultiplier(forgeLevel)));
            if (econ.Resources.Gold < goldCost)
                return new CanonicalActionResult { Outcome = "error", Message = $"골드 부족 ({econ.Resources.Gold}/{goldCost})" };
            econ.Resources.Gold -= goldCost;

            int rate = GetAwakenSuccessRatePct(item.AwakeningLevel, hasAkashicCrownCore);
            bool succeeded = forcedSuccess ?? (rng.NextInt(0, 100) < rate);
            if (succeeded)
            {
                // Burn pure +10 stats (without enchantments) into Base* and reset EnhanceLevel to 0
                string savedPre = item.PrefixEnchantId;
                string savedSuf = item.SuffixEnchantId;
                item.PrefixEnchantId = string.Empty;
                item.SuffixEnchantId = string.Empty;
                RecalculateStatsCanonical(item, catalog);

                item.BaseHp = item.BonusHp;
                item.BaseMp = item.BonusMp;
                item.BaseAtk = item.BonusAtk;
                item.BaseDef = item.BonusDef;
                item.BaseSpd = item.BonusSpd;
                item.BaseLuck = item.BonusLuck;
                item.BaseDefPenetration = item.BonusDefPenetration;
                item.PurifyStatMultiplier = 1.0;
                item.EnhanceLevel = 0;
                item.AwakeningLevel++;
                item.PrefixEnchantId = savedPre;
                item.SuffixEnchantId = savedSuf;
                RecalculateStatsCanonical(item, catalog);

                return new CanonicalActionResult
                {
                    Success = true,
                    Outcome = "success",
                    NewLevel = 0,
                    NewAwakeningLevel = item.AwakeningLevel,
                    Message = $"각성 성공! ★{item.AwakeningLevel} (+0 재강화 개방)"
                };
            }

            if (squad.AwakeningProtectionShards >= AwakeningShardCost)
            {
                squad.AwakeningProtectionShards -= AwakeningShardCost;
                return new CanonicalActionResult
                {
                    Success = false,
                    Outcome = "protected",
                    NewLevel = item.EnhanceLevel,
                    NewAwakeningLevel = item.AwakeningLevel,
                    Message = "파괴 보호 파편 3개 소모! (+10 보존)"
                };
            }

            squad.Inventory.Remove(item);
            return new CanonicalActionResult
            {
                Success = false,
                Outcome = "destroyed",
                NewLevel = 0,
                NewAwakeningLevel = item.AwakeningLevel,
                Message = "각성 실패 — 장비가 파괴되었습니다."
            };
        }

        public static int GetPurifySuccessRatePct(int forgeLevel)
        {
            return Math.Min(95, 30 + Math.Max(0, forgeLevel) * 5);
        }

        public static CanonicalActionResult TryPurifyCanonical(
            EquipmentItemDef item,
            EconomySimulator econ,
            SquadManager squad,
            int forgeLevel,
            IRandomProvider rng,
            EquipmentCatalogData? catalog = null,
            bool? forcedSuccess = null,
            double? forcedRollMultiplier = null)
        {
            if (item == null || econ == null || squad == null)
                return new CanonicalActionResult { Outcome = "error", Message = "잘못된 요청" };
            if (!item.IsCorrupted && !item.IsCursed)
                return new CanonicalActionResult { Outcome = "error", Message = "침식되지 않은 장비입니다." };

            int rate = GetPurifySuccessRatePct(forgeLevel);
            bool succeeded = forcedSuccess ?? (rng.NextInt(0, 100) < rate);
            if (!succeeded)
            {
                squad.Inventory.Remove(item);
                return new CanonicalActionResult { Success = false, Outcome = "destroyed", Message = "정화 실패 — 장비 파괴" };
            }

            double rollMult = forcedRollMultiplier ?? (0.70 + rng.NextDouble() * 0.60);
            rollMult = Math.Clamp(Math.Round(rollMult, 3), 0.70, 1.30);

            // Persist roll multiplier directly so subsequent enhance NEVER reverts it!
            item.IsCorrupted = false;
            item.IsCursed = false;
            item.PurifyStatMultiplier = rollMult;
            RecalculateStatsCanonical(item, catalog);

            return new CanonicalActionResult
            {
                Success = true,
                Outcome = "success",
                PurifyRollMultiplier = rollMult,
                NewLevel = item.EnhanceLevel,
                Message = $"정화 성공! ({rollMult:P0})"
            };
        }

        /// <summary>
        /// Cleanses both prefix and suffix enchantments for 50 ether while preserving [★N각성] display name.
        /// </summary>
        public static bool TryCleanseEnchant(EquipmentItemDef item, EconomySimulator econ, EquipmentCatalogData? catalog = null)
        {
            if (item == null || econ == null) return false;
            const int etherCost = 50;
            if (econ.Resources.Ether < etherCost) return false;

            econ.Resources.Ether -= etherCost;
            item.PrefixEnchantId = string.Empty;
            item.SuffixEnchantId = string.Empty;
            RecalculateStatsCanonical(item, catalog);
            return true;
        }

        /// <summary>
        /// Ring MP cost reduction using EnhanceLevel (fixes [CODE FACT] ring.level bug).
        /// Returns multiplier 0.75..1.00.
        /// </summary>
        public static double GetRingManaCostMultiplier(EquipmentItemDef? accessory)
        {
            if (accessory == null || accessory.Slot != EquipmentSlotType.Accessory) return 1.0;
            string raw = $"{accessory.TemplateId} {accessory.BaseName} {accessory.Name}".ToLowerInvariant();
            bool isRing = raw.Contains("ring") || raw.Contains("반지");
            if (!isRing || accessory.EnhanceLevel <= 0) return 1.0;
            return Math.Max(0.75, 1.0 - Math.Min(0.25, accessory.EnhanceLevel * 0.01));
        }

        public static (string SetId, string SetName, int EquippedPieces, int MaxPieces) GetBossSetPieceCount(
            RosterHeroState hero,
            SquadManager squad,
            EquipmentCatalogData? catalog = null)
        {
            if (hero == null || squad == null) return (string.Empty, string.Empty, 0, 3);
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            void Tally(string itemId)
            {
                var it = squad.FindItem(itemId);
                if (it == null || string.IsNullOrEmpty(it.SetId)) return;
                counts.TryGetValue(it.SetId, out int c);
                counts[it.SetId] = c + 1;
            }
            Tally(hero.EquippedWeaponId);
            Tally(hero.EquippedArmorId);
            Tally(hero.EquippedAccessoryId);

            string bestId = string.Empty;
            int bestCount = 0;
            foreach (var kv in counts)
            {
                if (kv.Value > bestCount)
                {
                    bestId = kv.Key;
                    bestCount = kv.Value;
                }
            }
            if (string.IsNullOrEmpty(bestId)) return (string.Empty, string.Empty, 0, 3);
            string setName = bestId;
            if (catalog != null && catalog.BossSets.TryGetValue(bestId, out var setDef) && !string.IsNullOrEmpty(setDef.SetName))
            {
                setName = setDef.SetName;
            }
            return (bestId, setName, Math.Min(3, bestCount), 3);
        }

        public static string GetPrefixWeaponSkillName(string? prefixId, EquipmentCatalogData? catalog)
        {
            if (string.IsNullOrEmpty(prefixId) || catalog == null) return string.Empty;
            if (!catalog.Enchants.TryGetValue(prefixId!, out var pre)) return string.Empty;
            return pre.Name;
        }

        public static bool IsWeaponSkillPrefix(string? prefixId, EquipmentCatalogData? catalog)
        {
            if (string.IsNullOrEmpty(prefixId) || catalog == null) return false;
            if (!catalog.Enchants.TryGetValue(prefixId!, out var pre) || !pre.IsPrefix) return false;
            return string.Equals(pre.TargetSlot, "weapon", StringComparison.OrdinalIgnoreCase) &&
                   (pre.Description.Contains("스킬") || pre.Description.Contains("전용") || pre.Description.Contains("발동"));
        }
    }
}
