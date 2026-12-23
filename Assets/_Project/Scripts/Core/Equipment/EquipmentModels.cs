#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Equipment
{
    public sealed class WeaponTraitDef
    {
        public string Id { get; set; } = string.Empty;
        public WeaponType WeaponType { get; set; } = WeaponType.None;
        public string Name { get; set; } = string.Empty;
        public string ShortDesc { get; set; } = string.Empty;
    }

    public sealed class EquipmentRecipeDef
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public EquipmentSlotType Slot { get; set; }
        public WeaponType WeaponType { get; set; } = WeaponType.None;
        public int Tier { get; set; } = 1;
        public EquipmentRarity Rarity { get; set; } = EquipmentRarity.Common;
        public int CostGold { get; set; } = 200;
        public int Hp { get; set; }
        public int Mp { get; set; }
        public int Atk { get; set; }
        public int Def { get; set; }
        public int Spd { get; set; }
        public double Luck { get; set; }
        public double DefPenetration { get; set; }
        public string SetId { get; set; } = string.Empty;
    }

    public sealed class EnchantOptionDef
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsPrefix { get; set; } = true;
        public string TargetSlot { get; set; } = "all";
        public EquipmentRarity Rarity { get; set; } = EquipmentRarity.Rare;
        public int Hp { get; set; }
        public int Mp { get; set; }
        public int Atk { get; set; }
        public int Def { get; set; }
        public int Spd { get; set; }
        public double Luck { get; set; }
        public double DefPenetration { get; set; }
        public string Description { get; set; } = string.Empty;
    }

    public sealed class BossSetBonusDef
    {
        public int Floor { get; set; } = 1;
        public string SetId { get; set; } = string.Empty;
        public string SetName { get; set; } = string.Empty;
        public string BonusName { get; set; } = string.Empty;
        public string EffectType { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public sealed class EquipmentCatalogData
    {
        public Dictionary<WeaponType, WeaponTraitDef> WeaponTraits { get; } = new Dictionary<WeaponType, WeaponTraitDef>();
        public Dictionary<string, EquipmentRecipeDef> Recipes { get; } = new Dictionary<string, EquipmentRecipeDef>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, EnchantOptionDef> Enchants { get; } = new Dictionary<string, EnchantOptionDef>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, BossSetBonusDef> BossSets { get; } = new Dictionary<string, BossSetBonusDef>(StringComparer.OrdinalIgnoreCase);

        public List<EnchantOptionDef> GetEnchantsForSlot(bool isPrefix, EquipmentSlotType slot)
        {
            string slotKey = slot switch
            {
                EquipmentSlotType.Weapon => "weapon",
                EquipmentSlotType.Armor => "armor",
                _ => "accessory"
            };
            var list = new List<EnchantOptionDef>();
            foreach (var kv in Enchants)
            {
                var e = kv.Value;
                if (e.IsPrefix != isPrefix) continue;
                if (string.Equals(e.TargetSlot, "all", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.TargetSlot, slotKey, StringComparison.OrdinalIgnoreCase))
                {
                    list.Add(e);
                }
            }
            return list;
        }
    }
}
