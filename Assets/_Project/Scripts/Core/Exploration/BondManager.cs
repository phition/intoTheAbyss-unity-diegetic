#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Exploration
{
    public sealed class CampDialogueLineDef
    {
        public string Speaker { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public string Icon { get; set; } = "💬";
    }

    public sealed class CampBanterTemplate
    {
        public string Id { get; set; } = string.Empty;
        public string Category { get; set; } = "duet"; // welcome | friction | trio | duet
        public int IsolatedIndex { get; set; } = -1;
        public List<CampDialogueLineDef> Lines { get; } = new List<CampDialogueLineDef>();
    }

    public sealed class CampBanterResult
    {
        public string TemplateId { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public int BondDeltaApplied { get; set; }
        public List<CampDialogueLineDef> Lines { get; } = new List<CampDialogueLineDef>();
    }

    public sealed class BondTierBonusDef
    {
        public int Tier { get; set; }
        public string Name { get; set; } = string.Empty;
        public double MaxHpMult { get; set; } = 1.0;
        public double AllStatMult { get; set; } = 1.0;
        public double AtkDefMult { get; set; } = 1.0;
        public int LuckBonus { get; set; }
        public bool HasCoopAssist25 { get; set; }
        public bool HasEmergencyShield50 { get; set; }
        public bool HasDeathDoorHold1Hp { get; set; }
        public int StartMpBonusPct { get; set; }
    }

    /// <summary>
    /// Pairwise mercenary bond manager, alienation & near-death trauma tracker, and campfire banter resolver.
    /// </summary>
    public sealed class BondManager
    {
        public const int CanonicalMinBond = 0;
        public const int CanonicalMaxBond = 150;
        public const int CanonicalInitialBond = 10;

        private readonly Dictionary<string, int> _bonds = new Dictionary<string, int>(StringComparer.Ordinal);

        public static int GetBondTier(int bond0To150)
        {
            if (bond0To150 >= 150) return 5;
            if (bond0To150 >= 120) return 4;
            if (bond0To150 >= 90) return 3;
            if (bond0To150 >= 60) return 2;
            if (bond0To150 >= 30) return 1;
            return 0;
        }

        /// <summary>
        /// Canonical legacy else-if bond bonus evaluation (per approved A2: higher tier replaces lower tier stat).
        /// </summary>
        public static BondTierBonusDef GetBondTierBonusesElseIf(int bond0To150)
        {
            int tier = GetBondTier(bond0To150);
            if (tier == 5)
            {
                return new BondTierBonusDef
                {
                    Tier = 5,
                    Name = "영혼의 결속",
                    AtkDefMult = 1.15,
                    StartMpBonusPct = 30
                };
            }
            if (tier == 4)
            {
                return new BondTierBonusDef
                {
                    Tier = 4,
                    Name = "사선의 맹세",
                    AllStatMult = 1.10,
                    HasDeathDoorHold1Hp = true
                };
            }
            if (tier == 3)
            {
                return new BondTierBonusDef
                {
                    Tier = 3,
                    Name = "굳건한 신뢰",
                    LuckBonus = 8,
                    HasEmergencyShield50 = true
                };
            }
            if (tier == 2)
            {
                return new BondTierBonusDef
                {
                    Tier = 2,
                    Name = "전술적 호흡",
                    MaxHpMult = 1.05,
                    HasCoopAssist25 = true
                };
            }
            if (tier == 1)
            {
                return new BondTierBonusDef
                {
                    Tier = 1,
                    Name = "동료애",
                    MaxHpMult = 1.05
                };
            }
            return new BondTierBonusDef { Tier = 0, Name = "초면" };
        }

        public int AddBondCanonical(string heroA, string heroB, int delta)
        {
            if (string.IsNullOrEmpty(heroA) || string.IsNullOrEmpty(heroB) || heroA == heroB) return 0;
            string key = MakePairKey(heroA, heroB);
            int cur = _bonds.TryGetValue(key, out int existing) ? existing : CanonicalInitialBond;
            int next = Math.Clamp(cur + delta, CanonicalMinBond, CanonicalMaxBond);
            _bonds[key] = next;
            return next;
        }

        public static string MakePairKey(string heroA, string heroB)
        {
            return string.CompareOrdinal(heroA, heroB) <= 0 ? $"{heroA}|{heroB}" : $"{heroB}|{heroA}";
        }

        public int GetBond(string heroA, string heroB)
        {
            if (string.IsNullOrEmpty(heroA) || string.IsNullOrEmpty(heroB) || heroA == heroB) return 0;
            return _bonds.TryGetValue(MakePairKey(heroA, heroB), out int val) ? val : 0;
        }

        public int AddBond(string heroA, string heroB, int delta)
        {
            if (string.IsNullOrEmpty(heroA) || string.IsNullOrEmpty(heroB) || heroA == heroB) return 0;
            string key = MakePairKey(heroA, heroB);
            int next = Math.Clamp(GetBond(heroA, heroB) + delta, -100, 100);
            _bonds[key] = next;
            return next;
        }

        public double GetAssistRateBonus(string heroA, string heroB)
        {
            int bond = GetBond(heroA, heroB);
            if (bond >= 90) return 20.0;
            if (bond >= 70) return 12.0;
            if (bond >= 35) return 5.0;
            return 0.0;
        }

        public bool IsHeroAlienated(string heroId, IReadOnlyList<string> partyHeroIds)
        {
            if (partyHeroIds == null || partyHeroIds.Count != 3 || string.IsNullOrEmpty(heroId)) return false;
            var others = new List<string>(2);
            bool found = false;
            for (int i = 0; i < partyHeroIds.Count; i++)
            {
                if (string.Equals(partyHeroIds[i], heroId, StringComparison.Ordinal)) found = true;
                else others.Add(partyHeroIds[i]);
            }
            if (!found || others.Count != 2) return false;

            return GetBond(others[0], others[1]) >= 35
                && GetBond(heroId, others[0]) <= 15
                && GetBond(heroId, others[1]) <= 15;
        }

        public void ApplyNearDeathTraumaBondDrop(string survivorHeroId, IReadOnlyList<string> partyHeroIds)
        {
            if (partyHeroIds == null || string.IsNullOrEmpty(survivorHeroId)) return;
            for (int i = 0; i < partyHeroIds.Count; i++)
            {
                string mate = partyHeroIds[i];
                if (string.Equals(mate, survivorHeroId, StringComparison.Ordinal)) continue;
                int cur = GetBond(survivorHeroId, mate);
                int next = cur > 0 ? (int)Math.Floor(cur * 0.70) : Math.Max(-100, cur - 10);
                _bonds[MakePairKey(survivorHeroId, mate)] = next;
            }
        }

        public CampBanterResult TriggerCampBanter(
            IReadOnlyList<RosterHeroState> party,
            IReadOnlyList<CampBanterTemplate> templates,
            IRandomProvider rng,
            string? forceCategory = null)
        {
            var result = new CampBanterResult();
            if (party == null || party.Count < 2 || templates == null || templates.Count == 0) return result;

            var ids = new List<string>(party.Count);
            for (int i = 0; i < party.Count; i++) ids.Add(party[i].HeroId);

            int alienatedIdx = -1;
            for (int i = 0; i < ids.Count; i++)
            {
                if (IsHeroAlienated(ids[i], ids))
                {
                    alienatedIdx = i;
                    break;
                }
            }

            string targetCat = !string.IsNullOrEmpty(forceCategory)
                ? forceCategory!
                : (alienatedIdx >= 0 ? "welcome" : (party.Count >= 3 ? "trio" : "duet"));

            var pool = new List<CampBanterTemplate>();
            for (int i = 0; i < templates.Count; i++)
            {
                if (string.Equals(templates[i].Category, targetCat, StringComparison.OrdinalIgnoreCase))
                {
                    pool.Add(templates[i]);
                }
            }
            if (pool.Count == 0) pool.AddRange(templates);

            var picked = pool[rng != null ? rng.NextInt(0, pool.Count) : 0];
            string h1 = party[0].Name;
            string h2 = party[1].Name;
            string h3 = party.Count >= 3 ? party[2].Name : party[0].Name;
            if (alienatedIdx >= 0 && party.Count == 3)
            {
                int idxA = alienatedIdx == 0 ? 1 : 0;
                int idxB = alienatedIdx == 2 ? 1 : 2;
                h1 = party[idxA].Name;
                h2 = party[idxB].Name;
                h3 = party[alienatedIdx].Name;
            }

            result.TemplateId = picked.Id;
            result.Category = picked.Category;
            for (int i = 0; i < picked.Lines.Count; i++)
            {
                var line = picked.Lines[i];
                result.Lines.Add(new CampDialogueLineDef
                {
                    Speaker = SubstituteNames(line.Speaker, h1, h2, h3),
                    Text = SubstituteNames(line.Text, h1, h2, h3),
                    Icon = line.Icon
                });
            }

            int delta = picked.Category switch
            {
                "welcome" => 8,
                "friction" => -4,
                _ => 5
            };
            result.BondDeltaApplied = delta;
            for (int i = 0; i < party.Count; i++)
            {
                for (int j = i + 1; j < party.Count; j++)
                {
                    AddBond(party[i].HeroId, party[j].HeroId, delta);
                }
            }

            return result;
        }

        private static string SubstituteNames(string raw, string h1, string h2, string h3)
        {
            return (raw ?? string.Empty)
                .Replace("{H1}", h1)
                .Replace("{H2}", h2)
                .Replace("{H3}", h3);
        }
    }
}
