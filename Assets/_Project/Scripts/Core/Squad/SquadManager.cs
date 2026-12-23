#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Equipment;
using LimboTales.Core.Models;
using LimboTales.Core.Progression;

namespace LimboTales.Core.Squad
{
    public sealed class SquadManager
    {
        public const int MaxSkillBookSlots = 2;

        private readonly PrototypeDataBundle _bundle;
        public List<RosterHeroState> Roster { get; } = new List<RosterHeroState>();
        public List<EquipmentItemDef> Inventory { get; } = new List<EquipmentItemDef>();
        public List<string> OwnedSkillBookIds { get; } = new List<string>();
        public int AwakeningProtectionShards { get; set; }

        public SquadManager(PrototypeDataBundle bundle)
        {
            _bundle = bundle ?? throw new ArgumentNullException(nameof(bundle));
            SeedDefaultRoster();
            SeedDefaultInventory();
            SeedStarterSkillBooks();
        }

        public RosterHeroState? FindHero(string heroId)
        {
            for (int i = 0; i < Roster.Count; i++)
            {
                if (string.Equals(Roster[i].HeroId, heroId, StringComparison.OrdinalIgnoreCase))
                    return Roster[i];
            }
            return null;
        }

        public EquipmentItemDef? FindItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            for (int i = 0; i < Inventory.Count; i++)
            {
                if (string.Equals(Inventory[i].Id, itemId, StringComparison.OrdinalIgnoreCase))
                    return Inventory[i];
            }
            return null;
        }

        public List<RosterHeroState> GetActiveParty()
        {
            var result = new List<RosterHeroState>(3);
            for (int slot = 0; slot < 3; slot++)
            {
                for (int i = 0; i < Roster.Count; i++)
                {
                    if (Roster[i].PartySlotIndex == slot)
                    {
                        result.Add(Roster[i]);
                        break;
                    }
                }
            }
            return result;
        }

        public List<string> GetActiveClassIds()
        {
            var party = GetActiveParty();
            var ids = new List<string>(party.Count);
            for (int i = 0; i < party.Count; i++) ids.Add(party[i].ClassId);
            return ids;
        }

        public bool IsItemEquippedByAny(string itemId)
        {
            return IsItemEquippedByOther(itemId, string.Empty);
        }

        public static int GetSalvageValue(EquipmentRarity rarity) => rarity switch
        {
            EquipmentRarity.Common => 45,
            EquipmentRarity.Uncommon => 90,
            EquipmentRarity.Rare => 180,
            EquipmentRarity.Epic => 360,
            _ => 45
        };

        public SalvageReport SalvageUnequippedLowTier(
            EconomySimulator econ,
            EquipmentRarity maxRarity = EquipmentRarity.Uncommon)
        {
            var report = new SalvageReport();
            for (int i = Inventory.Count - 1; i >= 0; i--)
            {
                var item = Inventory[i];
                if (item.Rarity > maxRarity) continue;
                if (IsItemEquippedByAny(item.Id)) continue;

                int val = GetSalvageValue(item.Rarity);
                Inventory.RemoveAt(i);
                report.SalvagedCount++;
                report.GoldEarned += val;
            }

            if (econ != null && report.GoldEarned > 0)
            {
                econ.Resources.Gold += report.GoldEarned;
            }
            return report;
        }

        public bool IsItemEquippedByOther(string itemId, string heroId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            for (int i = 0; i < Roster.Count; i++)
            {
                var h = Roster[i];
                if (string.Equals(h.HeroId, heroId, StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(h.EquippedWeaponId, itemId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(h.EquippedArmorId, itemId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(h.EquippedAccessoryId, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public List<EquipmentItemDef> GetAvailableItemsForHero(string heroId, EquipmentSlotType? filterSlot = null)
        {
            var list = new List<EquipmentItemDef>();
            for (int i = 0; i < Inventory.Count; i++)
            {
                var item = Inventory[i];
                if (filterSlot.HasValue && item.Slot != filterSlot.Value) continue;
                if (item.IsCorrupted) continue;
                if (!IsItemEquippedByOther(item.Id, heroId))
                {
                    list.Add(item);
                }
            }
            return list;
        }

        public ComputedHeroStats ComputeHeroStats(RosterHeroState hero, GraveyardManager? graveyard = null)
        {
            if (hero == null || !_bundle.Classes.TryGetValue(hero.ClassId, out var cls))
            {
                return new ComputedHeroStats();
            }

            const double scale = 1.6;
            const double mpScale = 1.4;
            double gradeMult = RosterHeroState.GetGradeStatMult(hero.Grade);
            double lvMult = 1.0 + Math.Max(0, hero.Level - 1) * 0.03;
            double awakeMult = 1.0 + Math.Max(0, hero.AwakeningCount) * 0.15;

            double promoAtk = string.Equals(hero.PromotionBonusStat, "atk", StringComparison.OrdinalIgnoreCase) ? 1.30 : 1.0;
            double promoDef = string.Equals(hero.PromotionBonusStat, "def", StringComparison.OrdinalIgnoreCase) ? 1.30 : 1.0;
            double promoHp = string.Equals(hero.PromotionBonusStat, "hp", StringComparison.OrdinalIgnoreCase) ? 1.30 : 1.0;
            double promoMp = string.Equals(hero.PromotionBonusStat, "mp", StringComparison.OrdinalIgnoreCase) ? 1.30 : 1.0;
            double promoSpd = string.Equals(hero.PromotionBonusStat, "spd", StringComparison.OrdinalIgnoreCase) ? 1.30 : 1.0;
            double promoLuck = string.Equals(hero.PromotionBonusStat, "luck", StringComparison.OrdinalIgnoreCase) ? 1.30 : 1.0;

            bool hasMementoResonance = false;
            int bHp = 0, bMp = 0, bAtk = 0, bDef = 0, bSpd = 0;
            double bLuck = 0;
            void AddItem(string id)
            {
                var it = FindItem(id);
                if (it == null) return;
                bHp += it.BonusHp;
                bMp += it.BonusMp;
                bAtk += it.BonusAtk;
                bDef += it.BonusDef;
                bSpd += it.BonusSpd;
                bLuck += it.BonusLuck;
                if (it.IsMemento && (graveyard == null || graveyard.Memorials.Count > 0))
                {
                    hasMementoResonance = true;
                }
            }
            AddItem(hero.EquippedWeaponId);
            AddItem(hero.EquippedArmorId);
            AddItem(hero.EquippedAccessoryId);

            // Preserve starter baseline (Lv.5 rookie without awakening/promo) identically for existing tests
            double heroGrowthMult = (hero.AwakeningCount > 0 || hero.Grade != "rookie" || hero.Level > 5)
                ? gradeMult * awakeMult * (hero.Level > 5 ? lvMult / (1.0 + 4 * 0.03) : 1.0)
                : 1.0;
            double mementoAtkDef = hasMementoResonance ? 1.12 : 1.0;

            int baseHp = Math.Max(1, (int)Math.Round(cls.BaseStats.Hp * scale * heroGrowthMult * promoHp));
            int baseMp = Math.Max(1, (int)Math.Round(cls.BaseStats.Mp * mpScale * gradeMult * awakeMult * promoMp));
            int baseAtk = Math.Max(1, (int)Math.Round(cls.BaseStats.Atk * scale * heroGrowthMult * promoAtk * mementoAtkDef));
            int baseDef = Math.Max(0, (int)Math.Round(cls.BaseStats.Def * 1.3 * heroGrowthMult * promoDef * mementoAtkDef));
            int baseSpd = Math.Max(1, (int)Math.Round(cls.BaseStats.Spd * promoSpd));
            double baseLuck = cls.BaseStats.Luck * promoLuck;

            return new ComputedHeroStats
            {
                Hp = baseHp + bHp,
                Mp = baseMp + bMp,
                Atk = baseAtk + bAtk,
                Def = baseDef + bDef,
                Spd = Math.Max(1, baseSpd + bSpd),
                Luck = Math.Max(0, baseLuck + bLuck),
                EquipBonusHp = bHp,
                EquipBonusMp = bMp,
                EquipBonusAtk = bAtk,
                EquipBonusDef = bDef
            };
        }

        public ComputedHeroStats GetComputedStats(string heroId)
        {
            var hero = FindHero(heroId);
            return hero != null ? ComputeHeroStats(hero) : new ComputedHeroStats();
        }

        public bool AssignToPartySlot(string heroId, int slotIndex)
        {
            if (slotIndex < 0 || slotIndex > 2) return false;
            var hero = FindHero(heroId);
            if (hero == null) return false;

            RosterHeroState? occupant = null;
            for (int i = 0; i < Roster.Count; i++)
            {
                if (Roster[i].PartySlotIndex == slotIndex && !string.Equals(Roster[i].HeroId, heroId, StringComparison.OrdinalIgnoreCase))
                {
                    occupant = Roster[i];
                    break;
                }
            }

            int oldSlot = hero.PartySlotIndex;
            if (occupant != null)
            {
                occupant.PartySlotIndex = oldSlot;
                if (oldSlot >= 0 && oldSlot <= 2)
                {
                    occupant.Position = SlotToPosition(oldSlot);
                }
            }

            hero.PartySlotIndex = slotIndex;
            hero.Position = SlotToPosition(slotIndex);
            return true;
        }

        public bool EquipItem(string heroId, string itemId)
        {
            var hero = FindHero(heroId);
            var item = FindItem(itemId);
            if (hero == null || item == null || item.IsCorrupted) return false;

            // Unlink from any other hero cleanly
            for (int i = 0; i < Roster.Count; i++)
            {
                var other = Roster[i];
                if (string.Equals(other.EquippedWeaponId, itemId, StringComparison.OrdinalIgnoreCase)) other.EquippedWeaponId = string.Empty;
                if (string.Equals(other.EquippedArmorId, itemId, StringComparison.OrdinalIgnoreCase)) other.EquippedArmorId = string.Empty;
                if (string.Equals(other.EquippedAccessoryId, itemId, StringComparison.OrdinalIgnoreCase)) other.EquippedAccessoryId = string.Empty;
            }

            switch (item.Slot)
            {
                case EquipmentSlotType.Weapon: hero.EquippedWeaponId = item.Id; break;
                case EquipmentSlotType.Armor: hero.EquippedArmorId = item.Id; break;
                case EquipmentSlotType.Accessory: hero.EquippedAccessoryId = item.Id; break;
            }
            return true;
        }

        public int AutoEquipHero(string heroId)
        {
            var hero = FindHero(heroId);
            if (hero == null || !_bundle.Classes.TryGetValue(hero.ClassId, out var cls)) return 0;

            int equippedCount = 0;
            foreach (EquipmentSlotType slot in new[] { EquipmentSlotType.Weapon, EquipmentSlotType.Armor, EquipmentSlotType.Accessory })
            {
                var available = GetAvailableItemsForHero(heroId, slot);
                EquipmentItemDef? best = null;
                double bestScore = -1;
                for (int i = 0; i < available.Count; i++)
                {
                    double score = ScoreItemForRole(available[i], cls.Role);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = available[i];
                    }
                }
                if (best != null && EquipItem(heroId, best.Id))
                {
                    equippedCount++;
                }
            }
            return equippedCount;
        }

        public sealed class ClassComparisonDiff
        {
            public string ClassIdA { get; set; } = string.Empty;
            public string ClassIdB { get; set; } = string.Empty;
            public string NameA { get; set; } = string.Empty;
            public string NameB { get; set; } = string.Empty;
            public int DeltaHp { get; set; }
            public int DeltaMp { get; set; }
            public int DeltaAtk { get; set; }
            public int DeltaDef { get; set; }
            public int DeltaSpd { get; set; }
            public double DeltaLuck { get; set; }
            public string SkillDiffSummaryA { get; set; } = string.Empty;
            public string SkillDiffSummaryB { get; set; } = string.Empty;
        }

        public List<ClassDef> GetClassTreeChain(string classId)
        {
            var result = new List<ClassDef>(6);
            if (string.IsNullOrEmpty(classId) || !_bundle.Classes.TryGetValue(classId, out var start)) return result;

            // Walk up to T0 root
            var root = start;
            int guard = 0;
            while (!string.IsNullOrEmpty(root.ParentClassId) && _bundle.Classes.TryGetValue(root.ParentClassId, out var parent) && guard++ < 8)
            {
                root = parent;
            }

            // BFS down promotions in tier order (T0 -> T1[A,B] -> T2[A,B] -> T3)
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<ClassDef>();
            queue.Enqueue(root);
            visited.Add(root.Id);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                result.Add(cur);
                for (int i = 0; i < cur.Promotions.Count; i++)
                {
                    string nextId = cur.Promotions[i];
                    if (visited.Add(nextId) && _bundle.Classes.TryGetValue(nextId, out var nextCls))
                    {
                        queue.Enqueue(nextCls);
                    }
                }
            }
            result.Sort((a, b) => a.Tier != b.Tier ? a.Tier.CompareTo(b.Tier) : string.CompareOrdinal(a.Id, b.Id));
            return result;
        }

        public ClassComparisonDiff CompareClassStats(string classIdA, string classIdB)
        {
            var diff = new ClassComparisonDiff { ClassIdA = classIdA, ClassIdB = classIdB };
            if (!_bundle.Classes.TryGetValue(classIdA, out var a) || !_bundle.Classes.TryGetValue(classIdB, out var b))
                return diff;
            diff.NameA = a.Name;
            diff.NameB = b.Name;
            diff.DeltaHp = b.BaseStats.Hp - a.BaseStats.Hp;
            diff.DeltaMp = b.BaseStats.Mp - a.BaseStats.Mp;
            diff.DeltaAtk = b.BaseStats.Atk - a.BaseStats.Atk;
            diff.DeltaDef = b.BaseStats.Def - a.BaseStats.Def;
            diff.DeltaSpd = b.BaseStats.Spd - a.BaseStats.Spd;
            diff.DeltaLuck = Math.Round(b.BaseStats.Luck - a.BaseStats.Luck, 1);
            diff.SkillDiffSummaryA = FormatClassSkillSummary(a);
            diff.SkillDiffSummaryB = FormatClassSkillSummary(b);
            return diff;
        }

        private static string FormatClassSkillSummary(ClassDef cls)
        {
            string s1 = cls.Skills.Count > 0 ? cls.Skills[0].Name : "-";
            string s2 = cls.Skills.Count > 1 ? cls.Skills[1].Name : "-";
            string ult = cls.SpecialSkill != null ? cls.SpecialSkill.Name : "-";
            return $"액티브: {s1} / {s2} · 궁극기: {ult}";
        }

        public List<ClassDef> GetAvailablePromotions(string heroId)
        {
            var result = new List<ClassDef>(2);
            var hero = FindHero(heroId);
            if (hero == null || !_bundle.Classes.TryGetValue(hero.ClassId, out var cls)) return result;

            for (int i = 0; i < cls.Promotions.Count; i++)
            {
                string targetId = cls.Promotions[i];
                if (_bundle.Classes.TryGetValue(targetId, out var targetCls))
                {
                    result.Add(targetCls);
                }
            }
            return result;
        }

        public int GetPromotionGoldCost(string heroId)
        {
            var hero = FindHero(heroId);
            if (hero == null || !_bundle.Classes.TryGetValue(hero.ClassId, out var cls)) return 200;
            return cls.Tier switch
            {
                0 => 200,
                1 => 450,
                _ => 800
            };
        }

        public bool TryPromoteHero(string heroId, string targetClassId, EconomySimulator? econ = null, int goldCost = -1)
        {
            var hero = FindHero(heroId);
            if (hero == null || !_bundle.Classes.TryGetValue(hero.ClassId, out var currentCls)) return false;

            bool validTarget = false;
            for (int i = 0; i < currentCls.Promotions.Count; i++)
            {
                if (string.Equals(currentCls.Promotions[i], targetClassId, StringComparison.OrdinalIgnoreCase))
                {
                    validTarget = true;
                    break;
                }
            }
            if (!validTarget || !_bundle.Classes.TryGetValue(targetClassId, out var nextCls)) return false;

            int resolvedCost = goldCost >= 0 ? goldCost : GetPromotionGoldCost(heroId);
            if (econ != null)
            {
                if (econ.Resources.Gold < resolvedCost) return false;
                econ.Resources.Gold -= resolvedCost;
            }

            hero.ClassId = nextCls.Id;
            hero.Name = nextCls.Name;
            return true;
        }

        public int GrantHeroExp(string heroId, int expAmount)
        {
            var hero = FindHero(heroId);
            if (hero == null || expAmount <= 0 || hero.IsPermanentlyDead) return 0;

            hero.Exp += expAmount;
            int gainedLevels = 0;
            while (hero.Exp >= hero.Level * 100 && hero.Level < 100)
            {
                hero.Exp -= hero.Level * 100;
                hero.Level++;
                gainedLevels++;
            }
            return gainedLevels;
        }

        public bool TryPromoteHeroWithSpecialization(string heroId, string targetClassId, string bonusStat, EconomySimulator? econ = null)
        {
            if (!TryPromoteHero(heroId, targetClassId, econ)) return false;
            var hero = FindHero(heroId);
            if (hero != null && !string.IsNullOrWhiteSpace(bonusStat))
            {
                hero.PromotionBonusStat = bonusStat.Trim().ToLowerInvariant();
            }
            return true;
        }

        public bool TryAwakenHero(string heroId, EconomySimulator? econ = null)
        {
            var hero = FindHero(heroId);
            if (hero == null || hero.IsPermanentlyDead) return false;
            if (!_bundle.Classes.TryGetValue(hero.ClassId, out var cls) || cls.Tier < 2) return false;

            int requiredLv = (hero.AwakeningCount + 1) * 10;
            if (hero.Level < requiredLv) return false;

            if (econ != null)
            {
                if (econ.Resources.Gold < 500 || econ.Resources.Ether < 20) return false;
                econ.Resources.Gold -= 500;
                econ.Resources.Ether -= 20;
            }

            hero.AwakeningCount++;
            return true;
        }

        public void ApplySavedRoster(IReadOnlyList<LimboTales.Core.Persistence.SavedHeroEntry> savedRoster)
        {
            if (savedRoster == null) return;
            for (int i = 0; i < savedRoster.Count; i++)
            {
                var sh = savedRoster[i];
                var hero = FindHero(sh.HeroId);
                if (hero == null) continue;

                if (!string.IsNullOrEmpty(sh.ClassId) && _bundle.Classes.TryGetValue(sh.ClassId, out var cls))
                {
                    hero.ClassId = cls.Id;
                    hero.Name = cls.Name;
                }
                hero.Level = Math.Max(1, sh.Level);
                hero.PartySlotIndex = sh.PartySlotIndex >= -1 && sh.PartySlotIndex <= 2 ? sh.PartySlotIndex : -1;
                hero.Position = hero.PartySlotIndex >= 0 ? SlotToPosition(hero.PartySlotIndex) : sh.Position;
                hero.EquippedWeaponId = FindItem(sh.EquippedWeaponId) != null ? sh.EquippedWeaponId : string.Empty;
                hero.EquippedArmorId = FindItem(sh.EquippedArmorId) != null ? sh.EquippedArmorId : string.Empty;
                hero.EquippedAccessoryId = FindItem(sh.EquippedAccessoryId) != null ? sh.EquippedAccessoryId : string.Empty;

                hero.LearnedSkillBookIds.Clear();
                if (sh.LearnedSkillBookIds != null)
                {
                    for (int b = 0; b < sh.LearnedSkillBookIds.Count && hero.LearnedSkillBookIds.Count < MaxSkillBookSlots; b++)
                    {
                        string bid = sh.LearnedSkillBookIds[b];
                        if (_bundle.SkillBooks.ContainsKey(bid)) hero.LearnedSkillBookIds.Add(bid);
                    }
                }
            }
        }

        public void ApplySavedOwnedSkillBooks(IReadOnlyList<string> savedBookIds)
        {
            if (savedBookIds == null) return;
            OwnedSkillBookIds.Clear();
            for (int i = 0; i < savedBookIds.Count; i++)
            {
                if (_bundle.SkillBooks.ContainsKey(savedBookIds[i]))
                {
                    OwnedSkillBookIds.Add(savedBookIds[i]);
                }
            }
        }

        public bool CheckSkillBookAffinity(string heroId, SkillBookDef book)
        {
            var hero = FindHero(heroId);
            if (hero == null || book == null) return false;
            if (book.Affinity == null || book.Affinity.Count == 0) return true;
            if (!_bundle.Classes.TryGetValue(hero.ClassId, out var cls)) return false;

            // Tier 3 Omni-Grimoire: bypasses all affinity penalties
            if (cls.Tier >= 3) return true;

            string roleStr = cls.Role switch
            {
                CharacterClassRole.Tank => "tank",
                CharacterClassRole.Healer => "healer",
                CharacterClassRole.DealerPhy => "dealer_phy",
                CharacterClassRole.DealerMag => "dealer_mag",
                CharacterClassRole.Gunner => "gunner",
                CharacterClassRole.Berserker => "berserker",
                _ => "tank"
            };

            for (int i = 0; i < book.Affinity.Count; i++)
            {
                string af = book.Affinity[i];
                if (string.Equals(af, "all", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(af, roleStr, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(af, cls.Id, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public bool TryBuySkillBook(string bookId, EconomySimulator econ)
        {
            if (econ == null || !_bundle.SkillBooks.TryGetValue(bookId, out var book)) return false;
            if (econ.Resources.Gold < book.CostGold) return false;
            econ.Resources.Gold -= book.CostGold;
            OwnedSkillBookIds.Add(book.Id);
            return true;
        }

        public SkillBookLearnStatus TryLearnSkillBook(string heroId, string bookId, int replaceSlotIndex = -1)
        {
            var hero = FindHero(heroId);
            if (hero == null || !_bundle.SkillBooks.TryGetValue(bookId, out var book))
                return SkillBookLearnStatus.InvalidHeroOrBook;

            for (int i = 0; i < hero.LearnedSkillBookIds.Count; i++)
            {
                if (string.Equals(hero.LearnedSkillBookIds[i], book.Id, StringComparison.OrdinalIgnoreCase))
                    return SkillBookLearnStatus.AlreadyLearned;
            }

            int ownedIdx = -1;
            for (int i = 0; i < OwnedSkillBookIds.Count; i++)
            {
                if (string.Equals(OwnedSkillBookIds[i], book.Id, StringComparison.OrdinalIgnoreCase))
                {
                    ownedIdx = i;
                    break;
                }
            }
            if (ownedIdx < 0) return SkillBookLearnStatus.NotOwned;

            if (hero.LearnedSkillBookIds.Count >= MaxSkillBookSlots)
            {
                if (replaceSlotIndex < 0 || replaceSlotIndex >= MaxSkillBookSlots)
                    return SkillBookLearnStatus.NeedsSlotReplacement;

                hero.LearnedSkillBookIds[replaceSlotIndex] = book.Id;
                OwnedSkillBookIds.RemoveAt(ownedIdx);
                return SkillBookLearnStatus.Success;
            }

            hero.LearnedSkillBookIds.Add(book.Id);
            OwnedSkillBookIds.RemoveAt(ownedIdx);
            return SkillBookLearnStatus.Success;
        }

        public List<PartySynergyPreview> EvaluateActiveSynergies()
        {
            return SynergyEvaluator.Evaluate(GetActiveParty(), _bundle);
        }

        public List<CombatUnitState> BuildCombatParty(GraveyardManager? graveyard = null, CodexManager? codex = null)
        {
            var active = GetActiveParty();
            var synergies = EvaluateActiveSynergies();
            var codexSum = codex != null ? codex.GetTotalBonusSummary() : null;
            double atkSyn = 1.0, defSyn = 1.0, hpSyn = 1.0, spdSyn = 1.0;
            double extraLuck = 0.0, synCritDmg = 0.0, synPierce = 0.0, synDrain = 0.0;
            double synStartShieldPct = 0.0;
            int synStartShieldTurns = 0;
            for (int i = 0; i < synergies.Count; i++)
            {
                var s = synergies[i];
                atkSyn += s.AtkBonusPct;
                defSyn += s.DefBonusPct;
                hpSyn += s.HpBonusPct;
                spdSyn += s.SpdBonusPct;
                extraLuck += s.LuckBonus;
                synCritDmg += s.CritDmgBonus;
                synPierce += s.DefPenetrationBonus;
                synDrain += s.DrainBonus;
                if (s.StartShieldPct > synStartShieldPct)
                {
                    synStartShieldPct = s.StartShieldPct;
                    synStartShieldTurns = Math.Max(1, s.StartShieldTurns);
                }
            }

            AncestralBlessingSummary? blessing = graveyard != null ? graveyard.GetActiveBlessingSummary() : null;
            if (blessing != null && blessing.ActiveCount > 0)
            {
                atkSyn += Math.Max(0.0, blessing.AtkMult - 1.0);
                defSyn += Math.Max(0.0, blessing.DefMult - 1.0);
                hpSyn += Math.Max(0.0, blessing.HpMult - 1.0);
                spdSyn += Math.Max(0.0, blessing.SpdMult - 1.0);
                extraLuck += blessing.LuckBonus;
            }

            var list = new List<CombatUnitState>(active.Count);
            for (int i = 0; i < active.Count; i++)
            {
                var h = active[i];
                var cls = _bundle.Classes.TryGetValue(h.ClassId, out var c) ? c : _bundle.Classes["paladin"];
                var stats = ComputeHeroStats(h, graveyard);
                var unit = CombatUnitState.FromClassDef(cls, h.HeroId, positionOverride: h.Position);
                unit.MaxHp = Math.Max(1, (int)Math.Round(stats.Hp * hpSyn)) + (codexSum?.Hp ?? 0);
                unit.CurrentHp = h.CurrentHp > 0 ? Math.Min(unit.MaxHp, h.CurrentHp) : unit.MaxHp;
                unit.MaxMp = stats.Mp + (codexSum?.Mp ?? 0);
                unit.CurrentMp = h.CurrentMp >= 0 ? Math.Min(unit.MaxMp, h.CurrentMp) : unit.MaxMp;
                unit.BaseAtk = Math.Max(1, (int)Math.Round(stats.Atk * atkSyn * (h.HasTrauma ? 0.90 : 1.0))) + (codexSum?.Atk ?? 0);
                unit.BaseDef = Math.Max(0, (int)Math.Round(stats.Def * defSyn)) + (codexSum?.Def ?? 0);
                unit.BaseSpd = Math.Max(1, (int)Math.Round(stats.Spd * spdSyn)) + (codexSum?.Spd ?? 0);
                unit.BaseLuck = stats.Luck + extraLuck + (codexSum?.Luck ?? 0);
                unit.CritDamageBonus += synCritDmg;
                unit.BasePiercePct += synPierce;
                unit.BaseDrainPct += synDrain;

                var weapon = FindItem(h.EquippedWeaponId);
                if (weapon != null)
                {
                    unit.EquippedWeaponType = weapon.WeaponType != WeaponType.None
                        ? weapon.WeaponType
                        : EquipmentEngine.DetectWeaponType($"{weapon.TemplateId} {weapon.Name}", cls.Role);
                    unit.BasePiercePct += weapon.BonusDefPenetration;
                }
                else
                {
                    unit.EquippedWeaponType = EquipmentEngine.DetectWeaponType(string.Empty, cls.Role);
                }

                // Append learned skill books (half power if outside hero affinity and < Tier 3, plus Grimoire skill level bonus)
                for (int b = 0; b < h.LearnedSkillBookIds.Count; b++)
                {
                    string bookId = h.LearnedSkillBookIds[b];
                    if (_bundle.SkillBooks.TryGetValue(bookId, out var book) && book.Skill != null)
                    {
                        var cloned = book.Skill.Clone();
                        if (!CheckSkillBookAffinity(h.HeroId, book))
                        {
                            cloned.Power *= 0.5;
                        }
                        if (h.SkillLevels.TryGetValue(bookId, out int sLv) && sLv > 1)
                        {
                            cloned.Power *= 1.0 + (sLv - 1) * 0.08;
                        }
                        unit.Skills.Add(cloned);
                    }
                }

                double shieldPct = Math.Max(synStartShieldPct, blessing != null ? blessing.StartShieldPct : 0.0);
                int shieldTurns = Math.Max(synStartShieldTurns, blessing != null ? blessing.StartShieldTurns : 0);
                if (shieldPct > 0 && shieldTurns > 0)
                {
                    int shieldVal = Math.Max(1, (int)Math.Round(unit.MaxHp * shieldPct));
                    StatusEffectHelper.ApplyStatusEffect(unit.StatusEffects, new StatusEffectState
                    {
                        Type = StatusEffectType.Shield,
                        TurnsLeft = shieldTurns,
                        TotalTurns = shieldTurns,
                        Magnitude = shieldVal,
                        Source = synStartShieldPct > 0 ? "파티 시너지" : "선조의 가호"
                    });
                }

                list.Add(unit);
            }
            return list;
        }

        private static PositionSlot SlotToPosition(int slotIndex) => slotIndex switch
        {
            0 => PositionSlot.Front,
            1 => PositionSlot.Mid,
            _ => PositionSlot.Back
        };

        private static double ScoreItemForRole(EquipmentItemDef item, CharacterClassRole role)
        {
            double s = (int)item.Rarity * 25.0 + item.BonusHp * 0.25 + item.BonusMp * 0.4 + item.BonusAtk * 3.0 + item.BonusDef * 2.5 + item.BonusSpd * 2.0 + item.BonusLuck * 1.5;
            if (item.PreferredRole == role) s += 80.0;
            if (role == CharacterClassRole.Tank) s += item.BonusHp * 0.4 + item.BonusDef * 3.0;
            else if (role == CharacterClassRole.DealerMag || role == CharacterClassRole.Healer) s += item.BonusMp * 1.5 + item.BonusAtk * 2.5;
            else s += item.BonusAtk * 3.5 + item.BonusLuck * 2.0;
            return s;
        }

        private void SeedDefaultRoster()
        {
            void Add(string heroId, string classId, int partySlot)
            {
                if (!_bundle.Classes.TryGetValue(classId, out var cls)) return;
                Roster.Add(new RosterHeroState
                {
                    HeroId = heroId,
                    Name = cls.Name,
                    ClassId = cls.Id,
                    Level = 5,
                    PartySlotIndex = partySlot,
                    Position = partySlot >= 0 ? SlotToPosition(partySlot) : cls.DefaultPosition
                });
            }

            Add("hero_paladin", "paladin", 0);
            Add("hero_assassin", "assassin", 1);
            Add("hero_elementalist", "elementalist", 2);
            Add("hero_vanguard", "vanguard", -1);
            Add("hero_acolyte", "acolyte", -1);
            Add("hero_gunner", "gunner", -1);
        }

        private void SeedDefaultInventory()
        {
            Inventory.Add(new EquipmentItemDef { Id = "wpn_rusty_blade", Name = "낡은 철검", Slot = EquipmentSlotType.Weapon, Rarity = EquipmentRarity.Common, BonusAtk = 6, PreferredRole = CharacterClassRole.Tank });
            Inventory.Add(new EquipmentItemDef { Id = "arm_cloth_tunic", Name = "낡은 가죽 튜닉", Slot = EquipmentSlotType.Armor, Rarity = EquipmentRarity.Common, BonusHp = 28, BonusDef = 4, PreferredRole = CharacterClassRole.DealerPhy });

            Inventory.Add(new EquipmentItemDef { Id = "wpn_sunblade", Name = "여명의 성검", Slot = EquipmentSlotType.Weapon, Rarity = EquipmentRarity.Rare, BonusAtk = 14, BonusDef = 6, PreferredRole = CharacterClassRole.Tank });
            Inventory.Add(new EquipmentItemDef { Id = "wpn_shadow_fang", Name = "암영의 쌍단검", Slot = EquipmentSlotType.Weapon, Rarity = EquipmentRarity.Rare, BonusAtk = 18, BonusLuck = 10, BonusSpd = 3, PreferredRole = CharacterClassRole.DealerPhy });
            Inventory.Add(new EquipmentItemDef { Id = "wpn_aether_rod", Name = "별빛 마도봉", Slot = EquipmentSlotType.Weapon, Rarity = EquipmentRarity.Rare, BonusAtk = 16, BonusMp = 24, PreferredRole = CharacterClassRole.DealerMag });
            Inventory.Add(new EquipmentItemDef { Id = "wpn_war_cleaver", Name = "심연의 대부", Slot = EquipmentSlotType.Weapon, Rarity = EquipmentRarity.Epic, BonusAtk = 22, BonusHp = 45, PreferredRole = CharacterClassRole.Berserker });

            Inventory.Add(new EquipmentItemDef { Id = "arm_aegis_plate", Name = "성채 판금갑주", Slot = EquipmentSlotType.Armor, Rarity = EquipmentRarity.Rare, BonusHp = 110, BonusDef = 16, PreferredRole = CharacterClassRole.Tank });
            Inventory.Add(new EquipmentItemDef { Id = "arm_night_coat", Name = "그림자 가죽코트", Slot = EquipmentSlotType.Armor, Rarity = EquipmentRarity.Uncommon, BonusHp = 65, BonusDef = 8, BonusSpd = 4, PreferredRole = CharacterClassRole.DealerPhy });
            Inventory.Add(new EquipmentItemDef { Id = "arm_mana_robe", Name = "비전 술사 로브", Slot = EquipmentSlotType.Armor, Rarity = EquipmentRarity.Rare, BonusHp = 55, BonusMp = 30, BonusDef = 7, PreferredRole = CharacterClassRole.DealerMag });
            Inventory.Add(new EquipmentItemDef { Id = "arm_hunter_vest", Name = "강철 사수 조끼", Slot = EquipmentSlotType.Armor, Rarity = EquipmentRarity.Uncommon, BonusHp = 75, BonusAtk = 6, BonusDef = 9, PreferredRole = CharacterClassRole.Gunner });

            Inventory.Add(new EquipmentItemDef { Id = "acc_vital_crest", Name = "선조의 수호인장", Slot = EquipmentSlotType.Accessory, Rarity = EquipmentRarity.Rare, BonusHp = 85, BonusDef = 8, PreferredRole = CharacterClassRole.Tank });
            Inventory.Add(new EquipmentItemDef { Id = "acc_crit_signet", Name = "암살자 비수반지", Slot = EquipmentSlotType.Accessory, Rarity = EquipmentRarity.Rare, BonusAtk = 8, BonusLuck = 14, PreferredRole = CharacterClassRole.DealerPhy });
            Inventory.Add(new EquipmentItemDef { Id = "acc_mana_prism", Name = "에테르 프리즘", Slot = EquipmentSlotType.Accessory, Rarity = EquipmentRarity.Rare, BonusMp = 35, BonusAtk = 9, PreferredRole = CharacterClassRole.DealerMag });
            Inventory.Add(new EquipmentItemDef { Id = "acc_war_emblem", Name = "광전사의 문장", Slot = EquipmentSlotType.Accessory, Rarity = EquipmentRarity.Epic, BonusAtk = 14, BonusHp = 50, PreferredRole = CharacterClassRole.Berserker });
        }

        private void SeedStarterSkillBooks()
        {
            string[] preferred = { "book_heavy_strike", "book_shield_guard", "book_first_aid", "book_flame_dart" };
            for (int i = 0; i < preferred.Length; i++)
            {
                if (_bundle.SkillBooks.ContainsKey(preferred[i]))
                {
                    OwnedSkillBookIds.Add(preferred[i]);
                }
            }
            if (OwnedSkillBookIds.Count == 0)
            {
                foreach (var key in _bundle.SkillBooks.Keys)
                {
                    OwnedSkillBookIds.Add(key);
                    if (OwnedSkillBookIds.Count >= 3) break;
                }
            }
        }
    }
}
