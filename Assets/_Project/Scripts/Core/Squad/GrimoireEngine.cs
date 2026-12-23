#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Models;

namespace LimboTales.Core.Squad
{
    public enum GrimoireStudyStatus
    {
        Invalid = 0,
        AlreadyLearned = 1,
        SlotsFull = 2,
        Progressed = 3,
        MasteryCappedAt99 = 4,
        Completed = 5
    }

    public sealed class GrimoireStudyResult
    {
        public GrimoireStudyStatus Status { get; set; }
        public int CurrentMastery { get; set; }
        public int GainApplied { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public sealed class GrimoireEnhanceResult
    {
        public bool Success { get; set; }
        public string Outcome { get; set; } = "error"; // success | keep | error
        public int NewLevel { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Arcane Grimoire engine: mastery research (50/34/20/10%), 99% cap guard, Lv.1..10 enhance,
    /// 50%-power monster signature skill extraction, and 44-recipe alchemical crafting.
    /// </summary>
    public static class GrimoireEngine
    {
        public const int MaxStudyingSlots = 4;
        public const int MaxMasteredSkills = 6;
        public const int MaxSkillEnhanceLevel = 10;

        public static int GetMasteryGainPerBook(string? rarity) => (rarity ?? "common").ToLowerInvariant() switch
        {
            "legendary" => 10,
            "epic" => 20,
            "rare" => 34,
            _ => 50
        };

        public static int GetCraftSuccessRate(string? rarity) => (rarity ?? "common").ToLowerInvariant() switch
        {
            "legendary" => 10,
            "epic" => 30,
            "rare" => 50,
            _ => 80
        };

        public static int GetAlchemyMaxEnhanceLevel(int alchemyLevel)
        {
            return Math.Clamp(alchemyLevel + 2, 1, MaxSkillEnhanceLevel);
        }

        public static GrimoireStudyResult StudySkillBook(RosterHeroState hero, SkillBookDef book, SquadManager? squad = null)
        {
            if (hero == null || book == null || string.IsNullOrEmpty(book.Id))
            {
                return new GrimoireStudyResult { Status = GrimoireStudyStatus.Invalid, Message = "잘못된 영웅 또는 마도서입니다." };
            }

            for (int i = 0; i < hero.LearnedSkillBookIds.Count; i++)
            {
                if (string.Equals(hero.LearnedSkillBookIds[i], book.Id, StringComparison.OrdinalIgnoreCase))
                {
                    return new GrimoireStudyResult
                    {
                        Status = GrimoireStudyStatus.AlreadyLearned,
                        CurrentMastery = 100,
                        Message = $"이미 [{book.Name}]을(를) 100% 습득했습니다."
                    };
                }
            }

            bool alreadyStudying = false;
            for (int i = 0; i < hero.StudyingSkillIds.Count; i++)
            {
                if (string.Equals(hero.StudyingSkillIds[i], book.Id, StringComparison.OrdinalIgnoreCase))
                {
                    alreadyStudying = true;
                    break;
                }
            }

            if (!alreadyStudying && hero.StudyingSkillIds.Count >= MaxStudyingSlots)
            {
                return new GrimoireStudyResult
                {
                    Status = GrimoireStudyStatus.SlotsFull,
                    CurrentMastery = hero.SkillMastery.TryGetValue(book.Id, out int cur) ? cur : 0,
                    Message = $"동시 연구 슬롯({MaxStudyingSlots}개)이 가득 찼습니다."
                };
            }

            if (squad != null)
            {
                int idx = squad.OwnedSkillBookIds.FindIndex(id => string.Equals(id, book.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) squad.OwnedSkillBookIds.RemoveAt(idx);
            }

            if (!alreadyStudying)
            {
                hero.StudyingSkillIds.Add(book.Id);
            }

            int prev = hero.SkillMastery.TryGetValue(book.Id, out int curVal) ? curVal : 0;
            int gain = GetMasteryGainPerBook(book.Rarity);
            int next = Math.Min(100, prev + gain);

            if (next >= 100 && hero.LearnedSkillBookIds.Count >= MaxMasteredSkills)
            {
                hero.SkillMastery[book.Id] = 99;
                return new GrimoireStudyResult
                {
                    Status = GrimoireStudyStatus.MasteryCappedAt99,
                    CurrentMastery = 99,
                    GainApplied = Math.Max(0, 99 - prev),
                    Message = $"습득 슬롯({MaxMasteredSkills}칸) 포화로 숙련도 99%에서 대기 중입니다. 기존 스킬을 망각하세요."
                };
            }

            hero.SkillMastery[book.Id] = next;
            if (next >= 100)
            {
                hero.LearnedSkillBookIds.Add(book.Id);
                hero.StudyingSkillIds.RemoveAll(id => string.Equals(id, book.Id, StringComparison.OrdinalIgnoreCase));
                hero.SkillLevels[book.Id] = 1;
                return new GrimoireStudyResult
                {
                    Status = GrimoireStudyStatus.Completed,
                    CurrentMastery = 100,
                    GainApplied = Math.Max(0, 100 - prev),
                    Message = $"📖 [{book.Name}] 연구 완료(100%)! 스킬이 해금되었습니다."
                };
            }

            return new GrimoireStudyResult
            {
                Status = GrimoireStudyStatus.Progressed,
                CurrentMastery = next,
                GainApplied = gain,
                Message = $"📖 [{book.Name}] 연구 진척 {next}%"
            };
        }

        public static bool ForgetLearnedSkill(RosterHeroState hero, string bookId)
        {
            if (hero == null || string.IsNullOrEmpty(bookId)) return false;
            int removed = hero.LearnedSkillBookIds.RemoveAll(id => string.Equals(id, bookId, StringComparison.OrdinalIgnoreCase));
            if (removed > 0)
            {
                hero.SkillLevels.Remove(bookId);
                hero.SkillMastery.Remove(bookId);
                return true;
            }
            return false;
        }

        public static GrimoireEnhanceResult TryEnhanceLearnedSkill(
            RosterHeroState hero,
            string bookId,
            EconomySimulator econ,
            IRandomProvider rng,
            string? forcedOutcome = null)
        {
            if (hero == null || econ == null || string.IsNullOrEmpty(bookId))
                return new GrimoireEnhanceResult { Message = "잘못된 요청입니다." };

            var alchemy = econ.FindBuilding("alchemy");
            if (alchemy == null || alchemy.Level < 1 || alchemy.IsPaused)
                return new GrimoireEnhanceResult { Message = "에테르 연금 공방(Lv.1+)이 필요합니다." };

            bool learned = hero.LearnedSkillBookIds.Exists(id => string.Equals(id, bookId, StringComparison.OrdinalIgnoreCase));
            if (!learned)
                return new GrimoireEnhanceResult { Message = "먼저 마도서 연구를 100% 완료해야 합니다." };

            int curLv = hero.SkillLevels.TryGetValue(bookId, out int lv) ? Math.Max(1, lv) : 1;
            if (curLv >= MaxSkillEnhanceLevel)
                return new GrimoireEnhanceResult { NewLevel = curLv, Message = "이미 최대 레벨(Lv.10)입니다." };

            int maxAllowed = GetAlchemyMaxEnhanceLevel(alchemy.Level);
            if (curLv >= maxAllowed)
                return new GrimoireEnhanceResult { NewLevel = curLv, Message = $"연금 공방 Lv.{alchemy.Level} 상한(Lv.{maxAllowed}) 도달" };

            int goldCost = 100 + curLv * 120;
            int etherCost = 10 + curLv * 8;
            if (econ.Resources.Gold < goldCost || econ.Resources.Ether < etherCost)
                return new GrimoireEnhanceResult { NewLevel = curLv, Message = "골드 또는 에테르가 부족합니다." };

            econ.Resources.Gold -= goldCost;
            econ.Resources.Ether -= etherCost;

            double successRate = Math.Max(25.0, 95.0 - (curLv - 1) * 7.5);
            bool succeeded = string.Equals(forcedOutcome, "success", StringComparison.OrdinalIgnoreCase)
                || (!string.Equals(forcedOutcome, "keep", StringComparison.OrdinalIgnoreCase)
                    && (rng == null || rng.NextDouble() * 100.0 < successRate));

            if (succeeded)
            {
                hero.SkillLevels[bookId] = curLv + 1;
                return new GrimoireEnhanceResult
                {
                    Success = true,
                    Outcome = "success",
                    NewLevel = curLv + 1,
                    Message = $"스킬 강화 성공! Lv.{curLv + 1}"
                };
            }

            return new GrimoireEnhanceResult
            {
                Success = false,
                Outcome = "keep",
                NewLevel = curLv,
                Message = $"스킬 강화 유지 (Lv.{curLv})"
            };
        }

        public static SkillBookDef ExtractMonsterSignatureBook(MonsterDef monster, int floor)
        {
            SkillDef sourceSkill = monster.Skills != null && monster.Skills.Count > 0
                ? monster.Skills[monster.Skills.Count - 1]
                : SkillDef.CreateBasicAttack();

            var cloned = sourceSkill.Clone();
            cloned.Id = $"skill_mon_{monster.Id}";
            cloned.Name = $"{monster.Name}: {sourceSkill.Name}";
            cloned.Power = Math.Max(0.25, Math.Round(sourceSkill.Power * 0.50, 2));
            cloned.ManaCost = Math.Max(8, sourceSkill.ManaCost > 0 ? sourceSkill.ManaCost : 18);
            cloned.Cooldown = Math.Max(1, sourceSkill.Cooldown);

            var affinity = InferSkillAffinity(cloned);
            string rarity = monster.Type == MonsterType.Boss
                ? (floor >= 6 ? "legendary" : "epic")
                : (monster.Type == MonsterType.Elite ? "rare" : "common");

            return new SkillBookDef
            {
                Id = $"book_monster_{monster.Id}",
                Name = $"마물 비전서: {cloned.Name}",
                Rank = rarity,
                Rarity = rarity,
                CostGold = Math.Max(150, floor * 180),
                Description = $"[추출 50%] {cloned.Description}",
                Affinity = affinity,
                Skill = cloned
            };
        }

        public static List<string> InferSkillAffinity(SkillDef skill)
        {
            var list = new List<string>();
            if (skill.EffectType == SkillEffectType.Heal || skill.EffectType == SkillEffectType.Shield)
            {
                list.Add("healer");
                list.Add("tank");
            }
            else if (skill.MagicSchool != MagicSchool.None || skill.EffectType == SkillEffectType.Burn || skill.EffectType == SkillEffectType.Freeze)
            {
                list.Add("dealer_mag");
                list.Add("healer");
            }
            else if (skill.EffectType == SkillEffectType.Bleed || skill.EffectType == SkillEffectType.Poison)
            {
                list.Add("dealer_phy");
                list.Add("gunner");
            }
            else
            {
                list.Add("tank");
                list.Add("dealer_phy");
                list.Add("berserker");
            }
            return list;
        }

        public static SkillBookDef? TryCraftFromRecipe(
            string recipeId,
            PrototypeDataBundle bundle,
            EconomySimulator econ,
            SquadManager squad,
            IRandomProvider rng,
            bool? forcedSuccess = null)
        {
            if (bundle == null || econ == null || squad == null || string.IsNullOrEmpty(recipeId)) return null;

            var alchemy = econ.FindBuilding("alchemy");
            if (alchemy == null || alchemy.Level < 1 || alchemy.IsPaused) return null;

            GrimoireRecipeDef? recipe = null;
            for (int i = 0; i < bundle.SkillRecipes.Count; i++)
            {
                if (string.Equals(bundle.SkillRecipes[i].Id, recipeId, StringComparison.OrdinalIgnoreCase))
                {
                    recipe = bundle.SkillRecipes[i];
                    break;
                }
            }
            if (recipe == null || alchemy.Level < recipe.ReqAlchemyLv) return null;
            if (!econ.Resources.TrySpendCosts(recipe.Cost)) return null;

            int rate = GetCraftSuccessRate(recipe.Rarity);
            bool success = forcedSuccess ?? (rng == null || rng.NextDouble() * 100.0 < rate);
            if (!success) return null;

            string bookId = $"book_craft_{recipe.Id}";
            if (!bundle.SkillBooks.TryGetValue(bookId, out var book))
            {
                book = new SkillBookDef
                {
                    Id = bookId,
                    Name = recipe.Name,
                    Rank = recipe.Rarity,
                    Rarity = recipe.Rarity,
                    CostGold = 250,
                    Description = recipe.Description,
                    Affinity = InferSkillAffinity(recipe.Skill),
                    Skill = recipe.Skill.Clone()
                };
                bundle.SkillBooks[bookId] = book;
            }

            squad.OwnedSkillBookIds.Add(bookId);
            return book;
        }

        // =====================================================================
        // Canonical Legacy-Bible SSOT Methods (Phase 0 Normalization)
        // =====================================================================

        public const int CanonicalMaxStudyingSlots = 6;
        public const int MaxEquippedGrimoireSlots = 2;

        public static int GetCanonicalAlchemyMaxEnhanceLevel(int alchemyLevel) => alchemyLevel switch
        {
            <= 0 => 0,
            1 => 3,
            2 => 5,
            >= 3 and <= 6 => 7,
            _ => 10
        };

        public static double GetSkillEnhancePowerMultiplier(int skillLevel)
        {
            return 1.0 + Math.Max(0, skillLevel - 1) * 0.12;
        }

        /// <summary>
        /// Honest SSOT mana multiplier (+25%/Lv -> Lv.10 = 3.25x, fixing legacy banner "+12%" lie).
        /// </summary>
        public static double GetSkillEnhanceManaMultiplier(int skillLevel)
        {
            return 1.0 + Math.Max(0, skillLevel - 1) * 0.25;
        }

        public static double GetAffinityEfficiency(string heroClassId, SkillBookDef book, PrototypeDataBundle bundle)
        {
            if (book == null || string.IsNullOrEmpty(heroClassId) || bundle == null) return 0.5;
            if (!bundle.Classes.TryGetValue(heroClassId, out var cls)) return 0.5;
            // T3 Universal Grimoire (만마도서): 100% efficiency for every class
            if (cls.Tier >= 3) return 1.0;

            if (book.Affinity == null || book.Affinity.Count == 0) return 1.0;
            string roleKey = cls.Role switch
            {
                CharacterClassRole.Tank => "tank",
                CharacterClassRole.Berserker => "berserker",
                CharacterClassRole.Gunner => "gunner",
                CharacterClassRole.DealerPhy => "dealer_phy",
                CharacterClassRole.Healer => "healer",
                CharacterClassRole.DealerMag => "dealer_mag",
                _ => string.Empty
            };

            for (int i = 0; i < book.Affinity.Count; i++)
            {
                string aff = (book.Affinity[i] ?? string.Empty).ToLowerInvariant();
                if (aff == "all" || aff == "universal" || aff == roleKey) return 1.0;
            }
            return 0.5;
        }

        public static GrimoireStudyResult StudySkillBookCanonical(RosterHeroState hero, SkillBookDef book, SquadManager? squad = null)
        {
            if (hero == null || book == null || string.IsNullOrEmpty(book.Id))
                return new GrimoireStudyResult { Status = GrimoireStudyStatus.Invalid, Message = "잘못된 영웅 또는 마도서입니다." };

            if (hero.LearnedSkillBookIds.Exists(id => string.Equals(id, book.Id, StringComparison.OrdinalIgnoreCase)))
            {
                return new GrimoireStudyResult
                {
                    Status = GrimoireStudyStatus.AlreadyLearned,
                    CurrentMastery = 100,
                    Message = $"이미 [{book.Name}]을(를) 습득했습니다."
                };
            }

            bool alreadyStudying = hero.StudyingSkillIds.Exists(id => string.Equals(id, book.Id, StringComparison.OrdinalIgnoreCase));
            if (!alreadyStudying && hero.StudyingSkillIds.Count >= CanonicalMaxStudyingSlots)
            {
                return new GrimoireStudyResult
                {
                    Status = GrimoireStudyStatus.SlotsFull,
                    CurrentMastery = hero.SkillMastery.TryGetValue(book.Id, out int cur) ? cur : 0,
                    Message = $"연구 슬롯({CanonicalMaxStudyingSlots}개)이 가득 찼습니다."
                };
            }

            if (squad != null)
            {
                int idx = squad.OwnedSkillBookIds.FindIndex(id => string.Equals(id, book.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) squad.OwnedSkillBookIds.RemoveAt(idx);
            }

            if (!alreadyStudying) hero.StudyingSkillIds.Add(book.Id);

            int prev = hero.SkillMastery.TryGetValue(book.Id, out int curVal) ? curVal : 0;
            int gain = GetMasteryGainPerBook(book.Rarity);
            int next = Math.Min(100, prev + gain);

            if (next >= 100 && hero.LearnedSkillBookIds.Count >= MaxMasteredSkills)
            {
                hero.SkillMastery[book.Id] = 99;
                return new GrimoireStudyResult
                {
                    Status = GrimoireStudyStatus.MasteryCappedAt99,
                    CurrentMastery = 99,
                    GainApplied = Math.Max(0, 99 - prev),
                    Message = $"습득 서고({MaxMasteredSkills}칸) 만석 — 99% 대기 중"
                };
            }

            hero.SkillMastery[book.Id] = next;
            if (next >= 100)
            {
                hero.LearnedSkillBookIds.Add(book.Id);
                hero.StudyingSkillIds.RemoveAll(id => string.Equals(id, book.Id, StringComparison.OrdinalIgnoreCase));
                hero.SkillLevels[book.Id] = 1;
                return new GrimoireStudyResult
                {
                    Status = GrimoireStudyStatus.Completed,
                    CurrentMastery = 100,
                    GainApplied = Math.Max(0, 100 - prev),
                    Message = $"[{book.Name}] 습득 완료 (100%)"
                };
            }

            return new GrimoireStudyResult
            {
                Status = GrimoireStudyStatus.Progressed,
                CurrentMastery = next,
                GainApplied = gain,
                Message = $"[{book.Name}] 연구 {next}%"
            };
        }

        /// <summary>
        /// Canonical monster signature skill extraction (0.70x power, matching actual legacy code).
        /// </summary>
        public static SkillBookDef ExtractMonsterSignatureBookCanonical(MonsterDef monster, int floor)
        {
            SkillDef sourceSkill = monster.Skills != null && monster.Skills.Count > 0
                ? monster.Skills[monster.Skills.Count - 1]
                : SkillDef.CreateBasicAttack();

            var cloned = sourceSkill.Clone();
            bool isSupport = cloned.TargetType == TargetType.AllAllies || cloned.TargetType == TargetType.SingleAlly || cloned.TargetType == TargetType.Self;
            double floorPower = isSupport ? 0.20 : 0.50;
            cloned.Id = $"skill_mon_{monster.Id}";
            cloned.Name = $"{monster.Name}: {sourceSkill.Name}";
            cloned.Power = Math.Max(floorPower, Math.Round(sourceSkill.Power * 0.70, 2));
            cloned.ManaCost = Math.Max(10, (int)Math.Round(12 + Math.Max(1, floor) * 1.5));
            cloned.Cooldown = 1;

            string rarity = monster.Type switch
            {
                MonsterType.Boss => floor >= 6 ? "legendary" : "epic",
                MonsterType.Elite => floor >= 5 ? "epic" : "rare",
                _ => floor >= 7 ? "rare" : "common"
            };

            return new SkillBookDef
            {
                Id = $"book_monster_{monster.Id}",
                Name = $"마물 비전서: {cloned.Name}",
                Rank = rarity,
                Rarity = rarity,
                CostGold = Math.Max(150, floor * 180),
                Description = $"[추출 70%] {cloned.Description}",
                Affinity = InferSkillAffinity(cloned),
                Skill = cloned
            };
        }
    }
}
