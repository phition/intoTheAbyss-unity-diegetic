#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Data;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Citadel
{
    public sealed class BurialResult
    {
        public FallenHeroMemorial Memorial { get; set; } = new FallenHeroMemorial();
        public EquipmentItemDef? RecoveredMemento { get; set; }
        public List<string> LostItemIds { get; } = new List<string>();
        public List<string> EvictedMemorialNames { get; } = new List<string>();
    }

    public sealed class GraveyardManager
    {
        public const int MaxActiveBlessings = 2;
        public const int MaxMemorials = 5;
        public const int MaxLockedMemorials = 3;
        public const long OfferingCooldownSeconds = 3600;

        private readonly PrototypeDataBundle _bundle;
        public List<FallenHeroMemorial> Memorials { get; } = new List<FallenHeroMemorial>();
        public long LastOfferingUnix { get; private set; }

        public GraveyardManager(PrototypeDataBundle bundle)
        {
            _bundle = bundle ?? throw new ArgumentNullException(nameof(bundle));
            SeedStarterMemorials();
        }

        public static int GetOfferingEtherCost(string grade) => grade switch
        {
            "veteran" => 45,
            "hero" or "elite" => 60,
            "epic" => 80,
            "legend" => 100,
            _ => 30
        };

        public static double GetGradeMultiplier(string grade) => grade switch
        {
            "veteran" => 1.25,
            "hero" or "elite" => 1.50,
            "epic" => 1.80,
            "legend" => 2.20,
            _ => 1.00
        };

        public FallenHeroMemorial? FindMemorial(string memorialId)
        {
            for (int i = 0; i < Memorials.Count; i++)
            {
                if (string.Equals(Memorials[i].MemorialId, memorialId, StringComparison.OrdinalIgnoreCase))
                    return Memorials[i];
            }
            return null;
        }

        public AncestralBlessingDef? FindBlessingForMemorial(FallenHeroMemorial memorial)
        {
            if (memorial == null) return null;
            if (!string.IsNullOrEmpty(memorial.BlessingId) &&
                _bundle.AncestralBlessings.TryGetValue(memorial.BlessingId, out var direct))
            {
                return direct;
            }
            string fallbackId = "blessing_" + memorial.ClassId;
            if (_bundle.AncestralBlessings.TryGetValue(fallbackId, out var byClass))
            {
                return byClass;
            }
            foreach (var b in _bundle.AncestralBlessings.Values)
            {
                return b;
            }
            return null;
        }

        public FallenHeroMemorial RecordFallenHero(string heroName, string classId, string grade, int level, int floorFallen)
        {
            string blessingId = "blessing_" + classId;
            if (!_bundle.AncestralBlessings.ContainsKey(blessingId))
            {
                blessingId = "blessing_paladin";
            }
            var mem = new FallenHeroMemorial
            {
                MemorialId = $"mem_{classId}_{Memorials.Count + 1}",
                HeroName = heroName,
                ClassId = classId,
                Grade = grade,
                Level = Math.Max(1, level),
                FloorFallen = Math.Max(1, floorFallen),
                BlessingId = blessingId,
                OfferingEtherCost = GetOfferingEtherCost(grade),
                GradeMult = GetGradeMultiplier(grade),
                IsBlessed = false
            };
            Memorials.Add(mem);
            return mem;
        }

        public bool ToggleMemorialLock(string memorialId)
        {
            var mem = FindMemorial(memorialId);
            if (mem == null) return false;
            if (mem.IsLocked)
            {
                mem.IsLocked = false;
                return true;
            }

            int lockedCount = 0;
            for (int i = 0; i < Memorials.Count; i++)
            {
                if (Memorials[i].IsLocked) lockedCount++;
            }
            if (lockedCount >= MaxLockedMemorials) return false;

            mem.IsLocked = true;
            return true;
        }

        public BurialResult BuryFallenHero(
            LimboTales.Core.Squad.RosterHeroState hero,
            int floorFallen,
            LimboTales.Core.Squad.SquadManager squad,
            IRandomProvider rng,
            string killerName = "심연의 마물")
        {
            var result = new BurialResult();
            if (hero == null || squad == null) return result;

            var mem = new FallenHeroMemorial
            {
                MemorialId = $"mem_{hero.HeroId}_{Memorials.Count + 1}",
                HeroName = hero.Name,
                ClassId = hero.ClassId,
                Grade = hero.Grade,
                Level = Math.Max(1, hero.Level),
                FloorFallen = Math.Max(1, floorFallen),
                BlessingId = _bundle.AncestralBlessings.ContainsKey("blessing_" + hero.ClassId)
                    ? "blessing_" + hero.ClassId
                    : "blessing_paladin",
                OfferingEtherCost = GetOfferingEtherCost(hero.Grade),
                GradeMult = GetGradeMultiplier(hero.Grade),
                IsBlessed = false
            };

            // Insert newest fallen hero at front & evict oldest unlocked when exceeding MaxMemorials
            Memorials.Insert(0, mem);
            while (Memorials.Count > MaxMemorials)
            {
                int evictIdx = -1;
                for (int i = Memorials.Count - 1; i >= 0; i--)
                {
                    if (!Memorials[i].IsLocked)
                    {
                        evictIdx = i;
                        break;
                    }
                }
                if (evictIdx < 0) evictIdx = Memorials.Count - 1;
                var evicted = Memorials[evictIdx];
                Memorials.RemoveAt(evictIdx);
                result.EvictedMemorialNames.Add(evicted.HeroName);
            }

            // Recover exactly 1 random equipped piece as a permanent Memento; destroy remaining equipped gear
            var equippedIds = new List<string>(3);
            if (!string.IsNullOrEmpty(hero.EquippedWeaponId)) equippedIds.Add(hero.EquippedWeaponId);
            if (!string.IsNullOrEmpty(hero.EquippedArmorId)) equippedIds.Add(hero.EquippedArmorId);
            if (!string.IsNullOrEmpty(hero.EquippedAccessoryId)) equippedIds.Add(hero.EquippedAccessoryId);

            if (equippedIds.Count > 0)
            {
                int chosenIdx = rng != null ? rng.NextInt(0, equippedIds.Count) : 0;
                string keptId = equippedIds[chosenIdx];
                for (int i = 0; i < equippedIds.Count; i++)
                {
                    string itemId = equippedIds[i];
                    var item = squad.FindItem(itemId);
                    if (string.Equals(itemId, keptId, StringComparison.OrdinalIgnoreCase))
                    {
                        if (item != null)
                        {
                            item.IsMemento = true;
                            item.MementoHeroId = hero.HeroId;
                            mem.MementoItemName = item.Name;
                            result.RecoveredMemento = item;
                        }
                    }
                    else
                    {
                        result.LostItemIds.Add(itemId);
                        if (item != null) squad.Inventory.Remove(item);
                    }
                }
            }

            hero.EquippedWeaponId = string.Empty;
            hero.EquippedArmorId = string.Empty;
            hero.EquippedAccessoryId = string.Empty;
            hero.IsPermanentlyDead = true;
            hero.PartySlotIndex = -1;
            squad.Roster.Remove(hero);

            result.Memorial = mem;
            return result;
        }

        public bool TryOfferEtherForBlessing(string memorialId, EconomySimulator? econ, long nowUnix = 0)
        {
            var mem = FindMemorial(memorialId);
            if (mem == null || mem.IsBlessed) return false;
            if (nowUnix > 0 && LastOfferingUnix > 0 && (nowUnix - LastOfferingUnix) < OfferingCooldownSeconds)
            {
                return false;
            }

            if (econ != null)
            {
                if (econ.Resources.Ether < mem.OfferingEtherCost) return false;
                econ.Resources.Ether -= mem.OfferingEtherCost;
            }

            // Cap active ancestral blessings to MaxActiveBlessings
            int activeCount = 0;
            FallenHeroMemorial? oldestActive = null;
            for (int i = 0; i < Memorials.Count; i++)
            {
                if (Memorials[i].IsBlessed)
                {
                    if (oldestActive == null) oldestActive = Memorials[i];
                    activeCount++;
                }
            }
            if (activeCount >= MaxActiveBlessings && oldestActive != null)
            {
                oldestActive.IsBlessed = false;
            }

            mem.IsBlessed = true;
            if (nowUnix > 0)
            {
                LastOfferingUnix = nowUnix;
                mem.LastOfferingUnix = nowUnix;
            }
            return true;
        }

        public AncestralBlessingSummary GetActiveBlessingSummary()
        {
            var summary = new AncestralBlessingSummary();
            for (int i = 0; i < Memorials.Count; i++)
            {
                var mem = Memorials[i];
                if (!mem.IsBlessed) continue;
                var b = FindBlessingForMemorial(mem);
                if (b == null) continue;

                double mult = Math.Max(1.0, mem.GradeMult);
                summary.ActiveCount++;
                summary.ActiveNames.Add($"{b.Name}({mem.HeroName})");

                if (b.AtkBonus > 1.0) summary.AtkMult += (b.AtkBonus - 1.0) * mult;
                if (b.DefBonus > 1.0) summary.DefMult += (b.DefBonus - 1.0) * mult;
                if (b.SpdBonus > 1.0) summary.SpdMult += (b.SpdBonus - 1.0) * mult;
                if (b.AllStatsBonus > 1.0)
                {
                    double delta = (b.AllStatsBonus - 1.0) * mult;
                    summary.AtkMult += delta;
                    summary.DefMult += delta;
                    summary.SpdMult += delta;
                    summary.HpMult += delta;
                }
                summary.DamageReductionPct += b.DamageReductionPct * mult;
                summary.CritRateBonus += b.CritRateBonus * mult;
                summary.LuckBonus += b.LuckBonus * mult;
                summary.MpRegenPerTurn += (int)Math.Round(b.MpRegenPerTurn * mult);
                if (b.StartBattleShieldPct > 0)
                {
                    summary.StartShieldPct += b.StartBattleShieldPct * mult;
                    summary.StartShieldTurns = Math.Max(summary.StartShieldTurns, b.StartBattleShieldTurns);
                }
            }
            return summary;
        }

        public void ApplySavedMemorials(IReadOnlyList<LimboTales.Core.Persistence.SavedMemorialEntry> saved)
        {
            if (saved == null || saved.Count == 0) return;
            Memorials.Clear();
            for (int i = 0; i < saved.Count; i++)
            {
                var s = saved[i];
                Memorials.Add(new FallenHeroMemorial
                {
                    MemorialId = s.MemorialId,
                    HeroName = s.HeroName,
                    ClassId = s.ClassId,
                    Grade = s.Grade,
                    Level = s.Level,
                    FloorFallen = s.FloorFallen,
                    BlessingId = s.BlessingId,
                    OfferingEtherCost = s.OfferingEtherCost > 0 ? s.OfferingEtherCost : GetOfferingEtherCost(s.Grade),
                    GradeMult = s.GradeMult > 0 ? s.GradeMult : GetGradeMultiplier(s.Grade),
                    IsBlessed = s.IsBlessed
                });
            }
        }

        private void SeedStarterMemorials()
        {
            RecordFallenHero("선대 성기사 아론", "paladin", "veteran", 12, 5);
            RecordFallenHero("선대 대마도사 이리스", "elementalist", "hero", 18, 8);
            RecordFallenHero("선대 암살자 카인", "assassin", "rookie", 9, 3);
        }
    }
}
