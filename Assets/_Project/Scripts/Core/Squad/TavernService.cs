#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Models;

namespace LimboTales.Core.Squad
{
    public sealed class TavernCandidate
    {
        public string CandidateId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ClassId { get; set; } = string.Empty;
        public string Gender { get; set; } = "male";
        public string PortraitKey { get; set; } = string.Empty;
        public string Grade { get; set; } = "rookie";
        public string TraitName { get; set; } = string.Empty;
        public double StatMult { get; set; } = 1.0;
        public int HireCostGold { get; set; } = 400;
        public int EstimatedHp { get; set; }
        public int EstimatedAtk { get; set; }
        public int EstimatedDef { get; set; }
        public int EstimatedSpd { get; set; }
    }

    /// <summary>
    /// Wanderer's Lounge (Tavern) 6-grade mercenary recruitment & pool refresh service.
    /// </summary>
    public sealed class TavernService
    {
        public const long RefreshCooldownSeconds = 600;
        public const int PaidRefreshGoldCost = 150;

        private static readonly string[] MaleNames =
        {
            "카엘", "발렌타인", "알렉스", "로건", "레이", "다리우스", "트리스탄", "가웨인", "오리온", "펠릭스",
            "란슬롯", "베르나르", "아서", "모건", "기드온", "로이드", "시그루드", "롤랑", "헥터", "에드워드"
        };

        private static readonly string[] FemaleNames =
        {
            "루나", "미아", "클로에", "세린", "베아트리스", "일레인", "실비아", "세실리아", "발레리아", "카밀라",
            "클레어", "아우렐리아", "비비안", "헬레나", "에블린", "이사벨라", "레오나", "디아나", "아이리스", "아이린"
        };

        private static readonly string[] BaseClassIds = { "squire", "rogue", "apprentice", "acolyte", "vanguard", "gunner" };
        private static readonly string[] Traits = { "맹렬한 투사", "강철의 수호자", "신속한 그림자", "비전 탐구자", "생존의 달인", "균형잡힌 정예", "광전사의 혈통" };
        private static readonly int[] PoolSizes = { 0, 3, 3, 3, 4, 4, 5, 5, 6, 6, 6 };

        public List<TavernCandidate> Candidates { get; } = new List<TavernCandidate>();
        public long NextFreeRefreshUnix { get; private set; }
        private int _nextCandidateSeq = 1;
        private int _nextHeroSeq = 1;

        public static int GetHireCostForGrade(string grade) => (grade ?? "rookie").ToLowerInvariant() switch
        {
            "veteran" => 1500,
            "hero" => 3800,
            "epic" => 8000,
            "elite" => 12000,
            "legend" => 20000,
            _ => 400
        };

        public bool RefreshPool(
            EconomySimulator econ,
            SquadManager squad,
            PrototypeDataBundle bundle,
            IRandomProvider rng,
            long nowUnix,
            bool freeRefresh = false,
            string? forcedMinGrade = null)
        {
            if (econ == null || squad == null || bundle == null || rng == null) return false;
            var tavern = econ.FindBuilding("tavern");
            int tavernLv = (tavern != null && !tavern.IsPaused) ? Math.Max(0, tavern.Level) : 0;
            if (tavernLv <= 0) tavernLv = 1; // Allow starter lounge browsing even before Lv.1 unlock if manually triggered
            int sanctuaryLv = econ.FindBuilding("sanctuary")?.Level ?? 0;

            if (!freeRefresh && nowUnix < NextFreeRefreshUnix)
            {
                if (econ.Resources.Gold < PaidRefreshGoldCost) return false;
                econ.Resources.Gold -= PaidRefreshGoldCost;
            }
            if (freeRefresh || nowUnix >= NextFreeRefreshUnix)
            {
                NextFreeRefreshUnix = nowUnix + RefreshCooldownSeconds;
            }

            double vetChance = tavernLv >= 4 ? Math.Min(35.0, 12.0 + (tavernLv - 4) * 4.0 + sanctuaryLv * 2.0) : 0.0;
            double heroChance = tavernLv >= 6 ? Math.Min(18.0, 6.0 + (tavernLv - 6) * 3.0 + sanctuaryLv * 1.5) : 0.0;
            double epicChance = tavernLv >= 8 ? Math.Min(10.0, 2.0 + (tavernLv - 8) * 2.0 + sanctuaryLv * 1.0) : 0.0;
            double eliteChance = tavernLv >= 9 ? Math.Min(6.0, 1.5 + (tavernLv - 9) * 1.5 + sanctuaryLv * 0.5) : 0.0;
            double legendChance = tavernLv >= 10 ? Math.Min(3.0, 1.0 + sanctuaryLv * 0.3) : 0.0;

            int poolSize = PoolSizes[Math.Clamp(tavernLv, 1, 10)];
            Candidates.Clear();

            for (int i = 0; i < poolSize; i++)
            {
                string classId = BaseClassIds[rng.NextInt(0, BaseClassIds.Length)];
                var cls = bundle.Classes.TryGetValue(classId, out var c) ? c : bundle.Classes["paladin"];

                string grade = "rookie";
                if (!string.IsNullOrEmpty(forcedMinGrade))
                {
                    grade = forcedMinGrade!;
                }
                else
                {
                    double roll = rng.NextDouble() * 100.0;
                    if (roll < legendChance) grade = "legend";
                    else if (roll < legendChance + eliteChance) grade = "elite";
                    else if (roll < legendChance + eliteChance + epicChance) grade = "epic";
                    else if (roll < legendChance + eliteChance + epicChance + heroChance) grade = "hero";
                    else if (roll < legendChance + eliteChance + epicChance + heroChance + vetChance) grade = "veteran";
                }

                bool female = rng.NextInt(0, 2) == 1;
                string gender = female ? "female" : "male";
                string[] pool = female ? FemaleNames : MaleNames;
                string name = pool[rng.NextInt(0, pool.Length)];
                double mult = RosterHeroState.GetGradeStatMult(grade);
                string trait = Traits[rng.NextInt(0, Traits.Length)];

                Candidates.Add(new TavernCandidate
                {
                    CandidateId = $"tav_{_nextCandidateSeq++}",
                    Name = name,
                    ClassId = cls.Id,
                    Gender = gender,
                    PortraitKey = $"hero_{cls.Id}_{gender}",
                    Grade = grade,
                    TraitName = trait,
                    StatMult = mult,
                    HireCostGold = GetHireCostForGrade(grade),
                    EstimatedHp = Math.Max(1, (int)Math.Round(cls.BaseStats.Hp * 1.6 * mult)),
                    EstimatedAtk = Math.Max(1, (int)Math.Round(cls.BaseStats.Atk * 1.6 * mult)),
                    EstimatedDef = Math.Max(0, (int)Math.Round(cls.BaseStats.Def * 1.3 * mult)),
                    EstimatedSpd = Math.Max(1, cls.BaseStats.Spd)
                });
            }

            return true;
        }

        public RosterHeroState? TryHireCandidate(string candidateId, EconomySimulator econ, SquadManager squad, PrototypeDataBundle bundle)
        {
            if (econ == null || squad == null || bundle == null) return null;
            int idx = -1;
            for (int i = 0; i < Candidates.Count; i++)
            {
                if (string.Equals(Candidates[i].CandidateId, candidateId, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0) return null;

            var cand = Candidates[idx];
            if (econ.Resources.Gold < cand.HireCostGold) return null;

            econ.Resources.Gold -= cand.HireCostGold;
            Candidates.RemoveAt(idx);

            PositionSlot defaultPos = bundle.Classes.TryGetValue(cand.ClassId, out var cls) ? cls.DefaultPosition : PositionSlot.Front;
            var hero = new RosterHeroState
            {
                HeroId = $"hero_hired_{_nextHeroSeq++}",
                Name = cand.Name,
                ClassId = cand.ClassId,
                Grade = cand.Grade,
                Gender = cand.Gender,
                TraitName = cand.TraitName,
                PortraitKey = cand.PortraitKey,
                Level = 1,
                PartySlotIndex = -1,
                Position = defaultPos
            };
            squad.Roster.Add(hero);
            return hero;
        }
    }
}
