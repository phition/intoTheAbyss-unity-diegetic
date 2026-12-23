#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using LimboTales.Core.Citadel;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Endgame
{
    // =========================================================================
    // 1. Arena (차원 결투장, Gate Lv.1+, 3+1 vs 3+1, 40T, DR=160, 7 tiers)
    // =========================================================================
    public enum ArenaTier
    {
        Bronze = 0,
        Silver = 1,
        Gold = 2,
        Platinum = 3,
        Diamond = 4,
        Master = 5,
        Grandmaster = 6
    }

    public sealed class ArenaHonorShopItem
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty; // chest | class_gear | glory_acc | pack
        public int CostSeals { get; set; }
    }

    public sealed class ArenaMatchResult
    {
        public bool Won { get; set; }
        public int SealsEarned { get; set; }
        public int RatingDelta { get; set; }
        public int NewRating { get; set; }
        public ArenaTier NewTier { get; set; }
    }

    public sealed class ArenaService
    {
        public const int MaxTurns = 40;
        public const int DefenseConstantK = 160;
        public const int RatingFloor = 800;

        public int Rating { get; set; } = 1000;
        public int Rank { get; set; } = 50;
        public int GladiatorSeals { get; set; } = 200;
        public FeverBadgeType WeeklyBannedBadge { get; set; } = FeverBadgeType.Evade;
        public List<ArenaHonorShopItem> HonorShopItems { get; } = new List<ArenaHonorShopItem>();

        public bool HasTop10PveBuff => Rank <= 10;

        public ArenaService()
        {
            SeedHonorShop();
        }

        public static ArenaTier GetTierFromRating(int rating)
        {
            if (rating >= 2200) return ArenaTier.Grandmaster;
            if (rating >= 1900) return ArenaTier.Master;
            if (rating >= 1650) return ArenaTier.Diamond;
            if (rating >= 1400) return ArenaTier.Platinum;
            if (rating >= 1200) return ArenaTier.Gold;
            if (rating >= 1000) return ArenaTier.Silver;
            return ArenaTier.Bronze;
        }

        public ArenaMatchResult SimulateMatch(SquadManager squad, IRandomProvider rng)
        {
            double partyPower = 0;
            var party = squad.GetActiveParty();
            for (int i = 0; i < party.Count; i++)
            {
                var st = squad.ComputeHeroStats(party[i]);
                partyPower += st.Atk * 2.5 + st.Def * 1.5 + st.Hp * 0.2;
            }
            double oppPower = Rating * 0.9;
            double winChance = Math.Clamp(0.45 + (partyPower - oppPower) * 0.0005, 0.20, 0.90);
            bool won = rng.NextDouble() < winChance;

            int seals = won ? rng.NextInt(40, 121) : 15;
            int delta = won ? 28 : -16;
            GladiatorSeals += seals;
            Rating = Math.Max(RatingFloor, Rating + delta);
            Rank = Math.Max(1, won ? Math.Max(1, Rank - rng.NextInt(1, 5)) : Rank + rng.NextInt(0, 3));

            return new ArenaMatchResult
            {
                Won = won,
                SealsEarned = seals,
                RatingDelta = delta,
                NewRating = Rating,
                NewTier = GetTierFromRating(Rating)
            };
        }

        public bool TryBuyHonorItem(string itemId)
        {
            var item = HonorShopItems.FirstOrDefault(x => string.Equals(x.Id, itemId, StringComparison.OrdinalIgnoreCase));
            if (item == null || GladiatorSeals < item.CostSeals) return false;
            GladiatorSeals -= item.CostSeals;
            return true;
        }

        private void SeedHonorShop()
        {
            for (int i = 1; i <= 5; i++) HonorShopItems.Add(new ArenaHonorShopItem { Id = $"chest_{i}", Name = $"명예 상자 T{i}", Category = "chest", CostSeals = 80 * i });
            for (int i = 1; i <= 12; i++) HonorShopItems.Add(new ArenaHonorShopItem { Id = $"gear_{i}", Name = $"투사 직업장비 #{i}", Category = "class_gear", CostSeals = 250 });
            for (int i = 1; i <= 3; i++) HonorShopItems.Add(new ArenaHonorShopItem { Id = $"glory_{i}", Name = $"영광의 장신구 #{i}", Category = "glory_acc", CostSeals = 450 });
            HonorShopItems.Add(new ArenaHonorShopItem { Id = "pack_enchant", Name = "인챈트 보급팩", Category = "pack", CostSeals = 120 });
            HonorShopItems.Add(new ArenaHonorShopItem { Id = "pack_supply", Name = "원정 보급팩", Category = "pack", CostSeals = 90 });
        }
    }

    // =========================================================================
    // 2. Dimensional Invasion (차원 영지 침공, Gate Lv.6+, 5 vs 3+1, 9 Towers)
    // =========================================================================
    public enum TurretMode { Focus = 0, Spread = 1, Support = 2 }

    public sealed class TacticalTowerState
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = "atk"; // atk | def | util
        public int Level { get; set; } // 0..5
    }

    public sealed class InvasionService
    {
        public const int AttackUnitCount = 5;
        public const int DefaultPeaceShieldSeconds = 21600; // 6h
        public const int DefeatPeaceShieldSeconds = 10800;  // 3h
        public const double PlunderRatio = 0.30;

        public static readonly string[] WallCoreModules =
        {
            "가시반사", "에테르과충전", "위상은폐", "나노매트릭스", "과부하폭발"
        };

        public List<TacticalTowerState> Towers { get; } = new List<TacticalTowerState>(9);
        public string ActiveWallCoreModule { get; set; } = WallCoreModules[0];
        public TurretMode LeftTurretMode { get; set; } = TurretMode.Focus;
        public TurretMode RightTurretMode { get; set; } = TurretMode.Support;
        public double PeaceShieldSecondsRemaining { get; set; } = DefaultPeaceShieldSeconds;

        public InvasionService()
        {
            string[] atk = { "화염 포탑", "레일 발리스타", "공허 박격포" };
            string[] def = { "철벽 보루", "냉기 결계탑", "성역 방어막" };
            string[] util = { "에테르 축전기", "신속 신호소", "나노 수리소" };
            for (int i = 0; i < 3; i++) Towers.Add(new TacticalTowerState { Id = $"atk_{i}", Name = atk[i], Category = "atk" });
            for (int i = 0; i < 3; i++) Towers.Add(new TacticalTowerState { Id = $"def_{i}", Name = def[i], Category = "def" });
            for (int i = 0; i < 3; i++) Towers.Add(new TacticalTowerState { Id = $"util_{i}", Name = util[i], Category = "util" });
        }

        public int GetCategoryLevelSum(string category) => Towers.Where(t => t.Category == category).Sum(t => t.Level);
        public int GetTotalTowerLevels() => Towers.Sum(t => t.Level);

        public bool UpgradeTower(string towerId, EconomySimulator econ)
        {
            var t = Towers.FirstOrDefault(x => x.Id == towerId);
            if (t == null || t.Level >= 5 || econ == null) return false;
            int cost = 200 * (t.Level + 1);
            if (econ.Resources.Gold < cost) return false;
            econ.Resources.Gold -= cost;
            t.Level++;
            return true;
        }

        public List<string> GetUnlockedMasteries()
        {
            var list = new List<string>(6);
            string[] cats = { "atk", "def", "util" };
            foreach (var c in cats)
            {
                int sum = GetCategoryLevelSum(c);
                if (sum >= 10) list.Add($"{c.ToUpperInvariant()} 마스터리 I (Lv.10)");
                if (sum >= 15) list.Add($"{c.ToUpperInvariant()} 마스터리 II (Lv.15)");
            }
            return list;
        }

        public List<string> GetActiveCrossSynergies()
        {
            var list = new List<string>(4);
            int a = GetCategoryLevelSum("atk");
            int d = GetCategoryLevelSum("def");
            int u = GetCategoryLevelSum("util");
            if (a >= 5 && d >= 5) list.Add("열충격");
            if (a >= 5 && u >= 5) list.Add("면역붕괴");
            if (d >= 5 && u >= 5) list.Add("에테르환류");
            if (a >= 8 && d >= 8 && u >= 8) list.Add("방주삼위일체");
            return list;
        }

        public static List<string> GetAll48SiegeTactics()
        {
            string[] traits = { "돌격", "저격", "빙결", "화염", "독무", "파쇄", "흡혈", "교란" };
            string[] roles = { "탱커", "근접", "마법", "힐러", "거너", "광전사" };
            var list = new List<string>(48);
            foreach (var tr in traits)
            {
                foreach (var ro in roles)
                {
                    list.Add($"{tr} · {ro}");
                }
            }
            return list;
        }

        public void TriggerDefenseDefeatShield()
        {
            PeaceShieldSecondsRemaining = Math.Max(PeaceShieldSecondsRemaining, DefeatPeaceShieldSeconds);
        }
    }

    // =========================================================================
    // 3. Faction War (성좌 전쟁, 28일 시즌, 3진영, 10거점, 21관문, 교두보 법칙)
    // =========================================================================
    public sealed class FactionNodeState
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Zone { get; set; } = "outer"; // hq | outer | inner | core
        public string OwnerFactionId { get; set; } = string.Empty;
        public List<string> AdjacentInnerIds { get; } = new List<string>();
    }

    public sealed class FactionWarService
    {
        public const int SeasonDurationDays = 28;
        public const int MaxTokens = 10;
        public const int MaxPvEGates = 21;
        public const int MarchDurationSeconds = 3600;
        public const int ProtectionShardCostSeals = 500;
        public const string CoreNodeId = "akashic_crown_core";

        public string JoinedFactionId { get; private set; } = string.Empty;
        public int Tokens { get; set; } = MaxTokens;
        public int PvEGatesCleared { get; set; }
        public int FactionSeals { get; set; } = 600;
        public double ActiveMarchSecondsRemaining { get; set; }
        public List<FactionNodeState> Nodes { get; } = new List<FactionNodeState>(10);

        public bool HasAkashicCrownCore => Nodes.Any(n => n.Id == CoreNodeId && !string.IsNullOrEmpty(JoinedFactionId) && n.OwnerFactionId == JoinedFactionId);

        public FactionWarService()
        {
            Nodes.Add(new FactionNodeState { Id = "hq_dawn", Name = "여명 본진", Zone = "hq", OwnerFactionId = "pale_dawn" });
            Nodes.Add(new FactionNodeState { Id = "hq_scholars", Name = "학회 본진", Zone = "hq", OwnerFactionId = "abyss_scholars" });
            Nodes.Add(new FactionNodeState { Id = "hq_iron", Name = "연맹 본진", Zone = "hq", OwnerFactionId = "iron_ark" });
            Nodes.Add(new FactionNodeState { Id = "outer_1", Name = "외곽 성채 α", Zone = "outer", OwnerFactionId = "pale_dawn" });
            Nodes.Add(new FactionNodeState { Id = "outer_2", Name = "외곽 성채 β", Zone = "outer", OwnerFactionId = "abyss_scholars" });
            Nodes.Add(new FactionNodeState { Id = "outer_3", Name = "외곽 성채 γ", Zone = "outer", OwnerFactionId = "iron_ark" });
            Nodes.Add(new FactionNodeState { Id = "inner_1", Name = "내곽 성문 I", Zone = "inner", OwnerFactionId = "neutral" });
            Nodes.Add(new FactionNodeState { Id = "inner_2", Name = "내곽 성문 II", Zone = "inner", OwnerFactionId = "neutral" });
            Nodes.Add(new FactionNodeState { Id = "inner_3", Name = "내곽 성문 III", Zone = "inner", OwnerFactionId = "neutral" });

            var core = new FactionNodeState { Id = CoreNodeId, Name = "아카식 크라운 코어", Zone = "core", OwnerFactionId = "neutral" };
            core.AdjacentInnerIds.Add("inner_1");
            core.AdjacentInnerIds.Add("inner_2");
            Nodes.Add(core);
        }

        public bool TryJoinFaction(string factionId, SquadManager squad)
        {
            if (factionId != "pale_dawn" && factionId != "abyss_scholars" && factionId != "iron_ark") return false;
            if (squad == null || squad.Roster.Count == 0) return false;
            JoinedFactionId = factionId;
            return true;
        }

        /// <summary>
        /// Bridgehead rule: attacking akashic_crown_core requires owning BOTH adjacent inner nodes simultaneously.
        /// </summary>
        public bool CanAttackNode(string nodeId)
        {
            if (string.IsNullOrEmpty(JoinedFactionId)) return false;
            var node = Nodes.FirstOrDefault(n => n.Id == nodeId);
            if (node == null || node.OwnerFactionId == JoinedFactionId) return false;
            if (node.Id == CoreNodeId)
            {
                int ownedAdjacent = node.AdjacentInnerIds.Count(id => Nodes.Any(x => x.Id == id && x.OwnerFactionId == JoinedFactionId));
                return ownedAdjacent >= 2;
            }
            return true;
        }

        public bool TryStartMarch(string nodeId)
        {
            if (!CanAttackNode(nodeId) || Tokens <= 0) return false;
            Tokens--;
            ActiveMarchSecondsRemaining = MarchDurationSeconds;
            return true;
        }

        public bool TryBuyProtectionShard(SquadManager squad)
        {
            if (squad == null || FactionSeals < ProtectionShardCostSeals) return false;
            FactionSeals -= ProtectionShardCostSeals;
            squad.AwakeningProtectionShards++;
            return true;
        }
    }

    // =========================================================================
    // 4. Nemesis Raid (네메시스 월드 레이드, Gate Lv.3+, 12,500,000 HP 3부위)
    // =========================================================================
    public enum NemesisPart { Head = 0, Body = 1, Tail = 2 }

    public sealed class NemesisPartState
    {
        public NemesisPart Part { get; set; }
        public string Name { get; set; } = string.Empty;
        public long MaxHp { get; set; }
        public long CurrentHp { get; set; }
        public bool IsAlive => CurrentHp > 0;
    }

    public sealed class NemesisMilestoneDef
    {
        public int Index { get; set; }
        public long DamageRequired { get; set; }
        public string RewardLabel { get; set; } = string.Empty;
        public bool Claimed { get; set; }
    }

    public sealed class NemesisRaidService
    {
        public const long TotalMaxHp = 12_500_000;
        public const int MaxTurnsPerStrike = 15;
        public const int DailyFreeEntries = 3;
        public const int RechargeEtherCost = 50;
        public const double RegenPerMinuteRatio = 0.0005; // 0.05%/min for living parts only
        public bool IsPlunderActive => false; // Honest [CODE FACT]: 6h 20% plunder is dormant

        public int EntriesRemaining { get; set; } = DailyFreeEntries;
        public long CumulativeDamage { get; set; }
        public List<NemesisPartState> Parts { get; } = new List<NemesisPartState>(3);
        public List<NemesisMilestoneDef> Milestones { get; } = new List<NemesisMilestoneDef>(6);

        public NemesisRaidService()
        {
            Parts.Add(new NemesisPartState { Part = NemesisPart.Head, Name = "머리", MaxHp = 4_000_000, CurrentHp = 4_000_000 });
            Parts.Add(new NemesisPartState { Part = NemesisPart.Body, Name = "몸통", MaxHp = 5_000_000, CurrentHp = 5_000_000 });
            Parts.Add(new NemesisPartState { Part = NemesisPart.Tail, Name = "꼬리", MaxHp = 3_500_000, CurrentHp = 3_500_000 });

            Milestones.Add(new NemesisMilestoneDef { Index = 0, DamageRequired = 50_000, RewardLabel = "에테르 100" });
            Milestones.Add(new NemesisMilestoneDef { Index = 1, DamageRequired = 200_000, RewardLabel = "골드 5,000" });
            Milestones.Add(new NemesisMilestoneDef { Index = 2, DamageRequired = 500_000, RewardLabel = "공허 파편 5" });
            Milestones.Add(new NemesisMilestoneDef { Index = 3, DamageRequired = 1_000_000, RewardLabel = "순수 마도석 3" });
            Milestones.Add(new NemesisMilestoneDef { Index = 4, DamageRequired = 2_000_000, RewardLabel = "보호 파편 1" });
            Milestones.Add(new NemesisMilestoneDef { Index = 5, DamageRequired = 3_000_000, RewardLabel = "[절대의] 패왕 네메시스 파멸 관 (+7)" });
        }

        public long GetRemainingTotalHp() => Parts.Sum(p => p.CurrentHp);

        public void TickRegeneration(double minutes)
        {
            if (minutes <= 0) return;
            for (int i = 0; i < Parts.Count; i++)
            {
                var p = Parts[i];
                if (!p.IsAlive) continue;
                long heal = (long)Math.Floor(p.MaxHp * RegenPerMinuteRatio * minutes);
                p.CurrentHp = Math.Min(p.MaxHp, p.CurrentHp + heal);
            }
        }

        public long ExecuteRaidAttempt(NemesisPart targetPart, SquadManager squad, IRandomProvider rng)
        {
            if (EntriesRemaining <= 0) return 0;
            var part = Parts.FirstOrDefault(p => p.Part == targetPart);
            if (part == null || !part.IsAlive) return 0;

            EntriesRemaining--;
            long partyAtk = 0;
            var party = squad.GetActiveParty();
            for (int i = 0; i < party.Count; i++)
            {
                partyAtk += squad.ComputeHeroStats(party[i]).Atk;
            }
            long dmg = Math.Max(25_000, (long)(partyAtk * 450 * (0.85 + rng.NextDouble() * 0.30)));
            long actual = Math.Min(part.CurrentHp, dmg);
            part.CurrentHp -= actual;
            CumulativeDamage += actual;
            return actual;
        }

        public bool TryRechargeEntries(EconomySimulator econ)
        {
            if (econ == null || econ.Resources.Ether < RechargeEtherCost) return false;
            econ.Resources.Ether -= RechargeEtherCost;
            EntriesRemaining += 3;
            return true;
        }

        public bool TryClaimMilestone(int index)
        {
            var m = Milestones.FirstOrDefault(x => x.Index == index);
            if (m == null || m.Claimed || CumulativeDamage < m.DamageRequired) return false;
            m.Claimed = true;
            return true;
        }
    }
}
