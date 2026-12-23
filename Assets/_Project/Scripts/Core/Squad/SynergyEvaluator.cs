#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Data;
using LimboTales.Core.Models;

namespace LimboTales.Core.Squad
{
    public sealed class PartySynergyDef
    {
        public string Id { get; set; } = string.Empty;
        public string Category { get; set; } = "role"; // role | formation | tier | special
        public string Name { get; set; } = string.Empty;
        public string ConditionText { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int Priority { get; set; } = 40;
        public double AllStatsBonus { get; set; } = 1.0;
        public double AtkBonus { get; set; } = 1.0;
        public double DefBonus { get; set; } = 1.0;
        public double MaxHpBonus { get; set; } = 1.0;
        public double SpdBonus { get; set; } = 1.0;
        public double LuckBonus { get; set; }
        public double CritDmgBonus { get; set; }
        public double DefPenetrationBonus { get; set; }
        public double DrainBonus { get; set; }
        public double DamageReductionPct { get; set; }
        public double HpRegenPct { get; set; }
        public int MpRegenPerTurn { get; set; }
        public double StartBattleShieldPct { get; set; }
        public int StartBattleShieldTurns { get; set; }
        public double FrontlineGuardPct { get; set; }
        public double MidRowEvasionBonus { get; set; }
        public double LowHpExecuteBonus { get; set; }
    }

    /// <summary>
    /// Full 29-synergy evaluator (role max 2 + formation max 1 + tier max 1 = max 4).
    /// </summary>
    public static class SynergyEvaluator
    {
        public static List<PartySynergyPreview> Evaluate(IReadOnlyList<RosterHeroState> activeParty, PrototypeDataBundle bundle)
        {
            var result = new List<PartySynergyPreview>(4);
            if (activeParty == null || activeParty.Count == 0) return result;

            int count = activeParty.Count;
            int tanks = 0, healers = 0, phy = 0, mag = 0, gunners = 0, zerkers = 0;
            int frontCount = 0, midCount = 0, backCount = 0;
            int tier1Plus = 0, tier2Plus = 0;

            for (int i = 0; i < count; i++)
            {
                var h = activeParty[i];
                if (bundle.Classes.TryGetValue(h.ClassId, out var cls))
                {
                    switch (cls.Role)
                    {
                        case CharacterClassRole.Tank: tanks++; break;
                        case CharacterClassRole.Healer: healers++; break;
                        case CharacterClassRole.DealerPhy: phy++; break;
                        case CharacterClassRole.DealerMag: mag++; break;
                        case CharacterClassRole.Gunner: gunners++; break;
                        case CharacterClassRole.Berserker: zerkers++; break;
                    }
                    if (cls.Tier >= 1) tier1Plus++;
                    if (cls.Tier >= 2) tier2Plus++;
                }

                switch (h.Position)
                {
                    case PositionSlot.Front: frontCount++; break;
                    case PositionSlot.Mid: midCount++; break;
                    case PositionSlot.Back: backCount++; break;
                }
            }

            IReadOnlyList<PartySynergyDef> defs = bundle.PartySynergies.Count > 0
                ? bundle.PartySynergies
                : BuiltInFallbackDefs;

            var roleMatches = new List<PartySynergyDef>();
            var formationMatches = new List<PartySynergyDef>();
            var tierMatches = new List<PartySynergyDef>();

            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                if (!MatchesCondition(def.Id, count, tanks, healers, phy, mag, gunners, zerkers, frontCount, midCount, backCount, tier1Plus, tier2Plus))
                {
                    continue;
                }

                if (string.Equals(def.Category, "formation", StringComparison.OrdinalIgnoreCase))
                    formationMatches.Add(def);
                else if (string.Equals(def.Category, "tier", StringComparison.OrdinalIgnoreCase))
                    tierMatches.Add(def);
                else
                    roleMatches.Add(def);
            }

            roleMatches.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            formationMatches.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            tierMatches.Sort((a, b) => b.Priority.CompareTo(a.Priority));

            for (int i = 0; i < roleMatches.Count && i < 2; i++) result.Add(ToPreview(roleMatches[i]));
            if (formationMatches.Count > 0) result.Add(ToPreview(formationMatches[0]));
            if (tierMatches.Count > 0) result.Add(ToPreview(tierMatches[0]));

            return result;
        }

        private static bool MatchesCondition(
            string id, int n,
            int tanks, int healers, int phy, int mag, int gunners, int zerkers,
            int front, int mid, int back, int tier1Plus, int tier2Plus)
        {
            return id switch
            {
                "syn_trinity" => n >= 3 && tanks >= 1 && (phy + zerkers + mag >= 1) && (healers + gunners >= 1),
                "syn_citadel_monoclass" => n >= 3 && tanks == n,
                "syn_iron_wall" => n >= 2 && tanks == 2,
                "syn_arcane_calamity" => n >= 3 && mag == n,
                "syn_arcane" => n >= 2 && mag == 2,
                "syn_orbital_annihilation" => n >= 3 && gunners == n,
                "syn_bullet_hell" => n >= 2 && gunners == 2,
                "syn_slaughter_legion" => n >= 3 && zerkers == n,
                "syn_bloodlust" => n >= 2 && zerkers == 2,
                "syn_phantom_decapitation" => n >= 3 && phy == n,
                "syn_rearguard" => n >= 2 && phy == 2,
                "syn_eternal_resurrection" => n >= 3 && healers == n,
                "syn_nature_ward" => n >= 2 && healers == 2,
                "syn_holy" => tanks >= 1 && healers >= 1,
                "syn_magitek" => mag >= 1 && gunners >= 1,
                "syn_shadow_blood" => phy >= 1 && zerkers >= 1,
                "syn_vanguard" => tanks >= 1 && zerkers >= 1,
                "syn_aegis_sniper" => tanks >= 1 && gunners >= 1,
                "syn_arcane_sanctum" => mag >= 1 && healers >= 1,
                "syn_holy_inquisitor" => phy >= 1 && healers >= 1,
                "syn_heavy_artillery" => zerkers >= 1 && gunners >= 1,
                "syn_spellblade" => mag >= 1 && phy >= 1,
                "syn_formation_delta" => n >= 3 && front >= 1 && mid >= 1 && back >= 1,
                "syn_formation_vanguard" => n >= 2 && front >= 2,
                "syn_formation_siege" => n >= 2 && back >= 2,
                "syn_formation_skirmish" => n >= 2 && mid >= 2,
                "syn_veteran_corps" => n >= 3 && tier1Plus == n,
                "syn_legendary_lead" => n >= 1 && tier2Plus >= 1,
                "syn_mythic_ascendance" => n >= 3 && tier2Plus == n,
                _ => false
            };
        }

        private static PartySynergyPreview ToPreview(PartySynergyDef d)
        {
            double allBonus = d.AllStatsBonus > 0 ? d.AllStatsBonus - 1.0 : 0.0;
            return new PartySynergyPreview
            {
                Id = d.Id,
                Category = d.Category,
                Name = d.Name,
                Summary = d.ConditionText,
                Priority = d.Priority,
                AtkBonusPct = (d.AtkBonus > 0 ? d.AtkBonus - 1.0 : 0.0) + allBonus,
                DefBonusPct = (d.DefBonus > 0 ? d.DefBonus - 1.0 : 0.0) + allBonus,
                HpBonusPct = (d.MaxHpBonus > 0 ? d.MaxHpBonus - 1.0 : 0.0) + allBonus,
                SpdBonusPct = (d.SpdBonus > 0 ? d.SpdBonus - 1.0 : 0.0) + allBonus,
                LuckBonus = d.LuckBonus,
                CritDmgBonus = d.CritDmgBonus,
                DefPenetrationBonus = d.DefPenetrationBonus,
                DrainBonus = d.DrainBonus,
                DamageReductionPct = d.DamageReductionPct,
                StartShieldPct = d.StartBattleShieldPct,
                StartShieldTurns = d.StartBattleShieldTurns,
                FrontlineGuardPct = d.FrontlineGuardPct,
                MidRowEvasionBonus = d.MidRowEvasionBonus
            };
        }

        private static readonly List<PartySynergyDef> BuiltInFallbackDefs = new List<PartySynergyDef>
        {
            new PartySynergyDef { Id = "syn_trinity", Category = "role", Name = "삼위일체 밸런스", ConditionText = "탱커+딜러+서포터", Priority = 90, AllStatsBonus = 1.06, MpRegenPerTurn = 4 },
            new PartySynergyDef { Id = "syn_holy", Category = "role", Name = "신성 성기사단", ConditionText = "탱커+힐러", Priority = 55, DefBonus = 1.08, DamageReductionPct = 0.06, FrontlineGuardPct = 0.15 },
            new PartySynergyDef { Id = "syn_shadow_blood", Category = "role", Name = "암영 광풍 연격단", ConditionText = "물리딜러+광전사", Priority = 50, AtkBonus = 1.08, CritDmgBonus = 0.18, DrainBonus = 5 },
            new PartySynergyDef { Id = "syn_spellblade", Category = "role", Name = "비전 암살 결사", ConditionText = "마법딜러+물리딜러", Priority = 50, AtkBonus = 1.10, LuckBonus = 9, DefPenetrationBonus = 8 },
            new PartySynergyDef { Id = "syn_vanguard", Category = "role", Name = "철혈의 돌격 선봉", ConditionText = "탱커+광전사", Priority = 55, AtkBonus = 1.09, DefBonus = 1.11, FrontlineGuardPct = 0.15 },
            new PartySynergyDef { Id = "syn_formation_delta", Category = "formation", Name = "표준 삼각 편대", ConditionText = "전열+중열+후열", Priority = 90, AllStatsBonus = 1.04, SpdBonus = 1.05, FrontlineGuardPct = 0.15, MidRowEvasionBonus = 0.15 },
            new PartySynergyDef { Id = "syn_veteran_corps", Category = "tier", Name = "베테랑 정예 원정단", ConditionText = "전원 1차 전직 이상", Priority = 1, AllStatsBonus = 1.05 }
        };
    }
}
