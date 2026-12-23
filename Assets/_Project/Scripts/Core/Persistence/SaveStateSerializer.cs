#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Persistence
{
    /// <summary>
    /// Pure C# JSON serializer/deserializer for Citadel + Squad + Floor progression state.
    /// Zero UnityEngine references; uses internal SimpleJson parser from LimboTales.Core.Data.
    /// </summary>
    public static class SaveStateSerializer
    {
        public static GameSaveData Capture(
            EconomySimulator econ,
            SquadManager squad,
            int selectedExpeditionFloor,
            int highestClearedFloor,
            long savedUnixSeconds = 0,
            GraveyardManager? graveyard = null,
            int supplyPreset = 0,
            string languageCode = "KO")
        {
            if (econ == null) throw new ArgumentNullException(nameof(econ));
            if (squad == null) throw new ArgumentNullException(nameof(squad));

            var data = new GameSaveData
            {
                Version = 1,
                SelectedExpeditionFloor = Math.Max(1, selectedExpeditionFloor),
                HighestClearedFloor = Math.Max(0, highestClearedFloor),
                SavedUnixSeconds = savedUnixSeconds,
                SupplyPreset = Math.Max(0, supplyPreset),
                LanguageCode = string.IsNullOrEmpty(languageCode) ? "KO" : languageCode,
                Gold = econ.Resources.Gold,
                Wood = econ.Resources.Wood,
                Stone = econ.Resources.Stone,
                Iron = econ.Resources.Iron,
                Ether = econ.Resources.Ether,
                BonfireWarmthActive = econ.BonfireWarmthActive,
                BonfireWarmthStacks = econ.BonfireWarmthStacks
            };

            for (int i = 0; i < econ.Buildings.Count; i++)
            {
                var b = econ.Buildings[i];
                data.Buildings.Add(new SavedBuildingEntry
                {
                    Id = b.Id,
                    Level = b.Level,
                    Unlocked = b.Unlocked
                });
            }

            for (int i = 0; i < squad.Roster.Count; i++)
            {
                var h = squad.Roster[i];
                var entry = new SavedHeroEntry
                {
                    HeroId = h.HeroId,
                    ClassId = h.ClassId,
                    Level = h.Level,
                    PartySlotIndex = h.PartySlotIndex,
                    Position = h.Position,
                    EquippedWeaponId = h.EquippedWeaponId,
                    EquippedArmorId = h.EquippedArmorId,
                    EquippedAccessoryId = h.EquippedAccessoryId
                };
                for (int b = 0; b < h.LearnedSkillBookIds.Count; b++)
                {
                    entry.LearnedSkillBookIds.Add(h.LearnedSkillBookIds[b]);
                }
                data.Roster.Add(entry);
            }

            for (int i = 0; i < squad.OwnedSkillBookIds.Count; i++)
            {
                data.OwnedSkillBookIds.Add(squad.OwnedSkillBookIds[i]);
            }

            if (graveyard != null)
            {
                for (int i = 0; i < graveyard.Memorials.Count; i++)
                {
                    var m = graveyard.Memorials[i];
                    data.Memorials.Add(new SavedMemorialEntry
                    {
                        MemorialId = m.MemorialId,
                        HeroName = m.HeroName,
                        ClassId = m.ClassId,
                        Grade = m.Grade,
                        Level = m.Level,
                        FloorFallen = m.FloorFallen,
                        BlessingId = m.BlessingId,
                        OfferingEtherCost = m.OfferingEtherCost,
                        GradeMult = m.GradeMult,
                        IsBlessed = m.IsBlessed
                    });
                }
            }

            return data;
        }

        public static void Apply(GameSaveData data, EconomySimulator econ, SquadManager squad, GraveyardManager? graveyard = null)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (econ == null) throw new ArgumentNullException(nameof(econ));
            if (squad == null) throw new ArgumentNullException(nameof(squad));

            econ.ApplySavedState(
                data.Gold,
                data.Wood,
                data.Stone,
                data.Iron,
                data.Ether,
                data.BonfireWarmthActive,
                data.BonfireWarmthStacks,
                data.Buildings);

            squad.ApplySavedRoster(data.Roster);
            if (data.OwnedSkillBookIds.Count > 0)
            {
                squad.ApplySavedOwnedSkillBooks(data.OwnedSkillBookIds);
            }
            if (graveyard != null && data.Memorials.Count > 0)
            {
                graveyard.ApplySavedMemorials(data.Memorials);
            }
        }

        public static string ToJson(GameSaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var sb = new StringBuilder(1024);
            sb.Append("{\n");
            AppendInt(sb, "version", data.Version, 2, true);
            AppendInt(sb, "selectedExpeditionFloor", data.SelectedExpeditionFloor, 2, true);
            AppendInt(sb, "highestClearedFloor", data.HighestClearedFloor, 2, true);
            AppendLong(sb, "savedUnixSeconds", data.SavedUnixSeconds, 2, true);
            AppendInt(sb, "supplyPreset", data.SupplyPreset, 2, true);
            sb.Append("  \"languageCode\": "); AppendJsonString(sb, data.LanguageCode); sb.Append(",\n");
            AppendInt(sb, "gold", data.Gold, 2, true);
            AppendInt(sb, "wood", data.Wood, 2, true);
            AppendInt(sb, "stone", data.Stone, 2, true);
            AppendInt(sb, "iron", data.Iron, 2, true);
            AppendInt(sb, "ether", data.Ether, 2, true);
            AppendBool(sb, "bonfireWarmthActive", data.BonfireWarmthActive, 2, true);
            AppendInt(sb, "bonfireWarmthStacks", data.BonfireWarmthStacks, 2, true);

            sb.Append("  \"buildings\": [\n");
            for (int i = 0; i < data.Buildings.Count; i++)
            {
                var b = data.Buildings[i];
                sb.Append("    { ");
                sb.Append("\"id\": "); AppendJsonString(sb, b.Id);
                sb.Append(", \"level\": ").Append(b.Level.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"unlocked\": ").Append(b.Unlocked ? "true" : "false");
                sb.Append(i + 1 < data.Buildings.Count ? " },\n" : " }\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"roster\": [\n");
            for (int i = 0; i < data.Roster.Count; i++)
            {
                var h = data.Roster[i];
                sb.Append("    { ");
                sb.Append("\"heroId\": "); AppendJsonString(sb, h.HeroId);
                sb.Append(", \"classId\": "); AppendJsonString(sb, h.ClassId);
                sb.Append(", \"level\": ").Append(h.Level.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"partySlotIndex\": ").Append(h.PartySlotIndex.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"position\": "); AppendJsonString(sb, h.Position.ToString());
                sb.Append(", \"equippedWeaponId\": "); AppendJsonString(sb, h.EquippedWeaponId);
                sb.Append(", \"equippedArmorId\": "); AppendJsonString(sb, h.EquippedArmorId);
                sb.Append(", \"equippedAccessoryId\": "); AppendJsonString(sb, h.EquippedAccessoryId);
                sb.Append(", \"learnedSkillBookIds\": [");
                for (int b = 0; b < h.LearnedSkillBookIds.Count; b++)
                {
                    if (b > 0) sb.Append(", ");
                    AppendJsonString(sb, h.LearnedSkillBookIds[b]);
                }
                sb.Append(']');
                sb.Append(i + 1 < data.Roster.Count ? " },\n" : " }\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"ownedSkillBookIds\": [");
            for (int i = 0; i < data.OwnedSkillBookIds.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                AppendJsonString(sb, data.OwnedSkillBookIds[i]);
            }
            sb.Append("],\n");

            sb.Append("  \"memorials\": [\n");
            for (int i = 0; i < data.Memorials.Count; i++)
            {
                var m = data.Memorials[i];
                sb.Append("    { ");
                sb.Append("\"memorialId\": "); AppendJsonString(sb, m.MemorialId);
                sb.Append(", \"heroName\": "); AppendJsonString(sb, m.HeroName);
                sb.Append(", \"classId\": "); AppendJsonString(sb, m.ClassId);
                sb.Append(", \"grade\": "); AppendJsonString(sb, m.Grade);
                sb.Append(", \"level\": ").Append(m.Level.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"floorFallen\": ").Append(m.FloorFallen.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"blessingId\": "); AppendJsonString(sb, m.BlessingId);
                sb.Append(", \"offeringEtherCost\": ").Append(m.OfferingEtherCost.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"gradeMult\": ").Append(m.GradeMult.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"isBlessed\": ").Append(m.IsBlessed ? "true" : "false");
                sb.Append(i + 1 < data.Memorials.Count ? " },\n" : " }\n");
            }
            sb.Append("  ]\n");
            sb.Append("}");
            return sb.ToString();
        }

        public static GameSaveData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new FormatException("Save JSON is empty.");
            var root = SimpleJson.ParseObject(json);

            var data = new GameSaveData
            {
                Version = ReadInt(root, "version", 1),
                SelectedExpeditionFloor = Math.Max(1, ReadInt(root, "selectedExpeditionFloor", 1)),
                HighestClearedFloor = Math.Max(0, ReadInt(root, "highestClearedFloor", 0)),
                SavedUnixSeconds = ReadLong(root, "savedUnixSeconds", 0),
                SupplyPreset = ReadInt(root, "supplyPreset", 0),
                LanguageCode = ReadString(root, "languageCode", "KO"),
                Gold = ReadInt(root, "gold", 500),
                Wood = ReadInt(root, "wood", 120),
                Stone = ReadInt(root, "stone", 80),
                Iron = ReadInt(root, "iron", 25),
                Ether = ReadInt(root, "ether", 15),
                BonfireWarmthActive = ReadBool(root, "bonfireWarmthActive", true),
                BonfireWarmthStacks = ReadInt(root, "bonfireWarmthStacks", 1)
            };

            if (root.TryGetValue("buildings", out object? bObj) && bObj is List<object?> bList)
            {
                for (int i = 0; i < bList.Count; i++)
                {
                    if (bList[i] is not Dictionary<string, object?> map) continue;
                    data.Buildings.Add(new SavedBuildingEntry
                    {
                        Id = ReadString(map, "id"),
                        Level = ReadInt(map, "level"),
                        Unlocked = ReadBool(map, "unlocked")
                    });
                }
            }

            if (root.TryGetValue("roster", out object? rObj) && rObj is List<object?> rList)
            {
                for (int i = 0; i < rList.Count; i++)
                {
                    if (rList[i] is not Dictionary<string, object?> map) continue;
                    var entry = new SavedHeroEntry
                    {
                        HeroId = ReadString(map, "heroId"),
                        ClassId = ReadString(map, "classId"),
                        Level = ReadInt(map, "level", 1),
                        PartySlotIndex = ReadInt(map, "partySlotIndex", -1),
                        Position = ParsePosition(ReadString(map, "position")),
                        EquippedWeaponId = ReadString(map, "equippedWeaponId"),
                        EquippedArmorId = ReadString(map, "equippedArmorId"),
                        EquippedAccessoryId = ReadString(map, "equippedAccessoryId")
                    };
                    if (map.TryGetValue("learnedSkillBookIds", out object? lbObj) && lbObj is List<object?> lbList)
                    {
                        for (int b = 0; b < lbList.Count; b++)
                        {
                            string? bid = lbList[b]?.ToString();
                            if (!string.IsNullOrEmpty(bid)) entry.LearnedSkillBookIds.Add(bid!);
                        }
                    }
                    data.Roster.Add(entry);
                }
            }

            if (root.TryGetValue("ownedSkillBookIds", out object? obObj) && obObj is List<object?> obList)
            {
                for (int i = 0; i < obList.Count; i++)
                {
                    string? bid = obList[i]?.ToString();
                    if (!string.IsNullOrEmpty(bid)) data.OwnedSkillBookIds.Add(bid!);
                }
            }

            if (root.TryGetValue("memorials", out object? mObj) && mObj is List<object?> mList)
            {
                for (int i = 0; i < mList.Count; i++)
                {
                    if (mList[i] is not Dictionary<string, object?> map) continue;
                    data.Memorials.Add(new SavedMemorialEntry
                    {
                        MemorialId = ReadString(map, "memorialId"),
                        HeroName = ReadString(map, "heroName"),
                        ClassId = ReadString(map, "classId"),
                        Grade = ReadString(map, "grade", "rookie"),
                        Level = ReadInt(map, "level", 1),
                        FloorFallen = ReadInt(map, "floorFallen", 1),
                        BlessingId = ReadString(map, "blessingId"),
                        OfferingEtherCost = ReadInt(map, "offeringEtherCost", 30),
                        GradeMult = ReadDouble(map, "gradeMult", 1.0),
                        IsBlessed = ReadBool(map, "isBlessed")
                    });
                }
            }

            return data;
        }

        private static double ReadDouble(Dictionary<string, object?> d, string k, double fallback = 0.0)
        {
            if (d.TryGetValue(k, out object? v) && v != null)
            {
                if (v is double dbl) return dbl;
                if (v is long l) return l;
                if (double.TryParse(v.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out double p)) return p;
            }
            return fallback;
        }

        private static PositionSlot ParsePosition(string raw)
        {
            return raw switch
            {
                "Mid" or "mid" => PositionSlot.Mid,
                "Back" or "back" => PositionSlot.Back,
                _ => PositionSlot.Front
            };
        }

        private static string ReadString(Dictionary<string, object?> d, string k, string fallback = "")
        {
            return d.TryGetValue(k, out object? v) && v != null ? (v.ToString() ?? fallback) : fallback;
        }

        private static int ReadInt(Dictionary<string, object?> d, string k, int fallback = 0)
        {
            if (d.TryGetValue(k, out object? v) && v != null)
            {
                if (v is long l) return (int)l;
                if (v is double dbl) return (int)Math.Round(dbl);
                if (int.TryParse(v.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out int p)) return p;
            }
            return fallback;
        }

        private static long ReadLong(Dictionary<string, object?> d, string k, long fallback = 0)
        {
            if (d.TryGetValue(k, out object? v) && v != null)
            {
                if (v is long l) return l;
                if (v is double dbl) return (long)Math.Round(dbl);
                if (long.TryParse(v.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out long p)) return p;
            }
            return fallback;
        }

        private static bool ReadBool(Dictionary<string, object?> d, string k, bool fallback = false)
        {
            if (d.TryGetValue(k, out object? v) && v != null)
            {
                if (v is bool b) return b;
                if (bool.TryParse(v.ToString(), out bool p)) return p;
            }
            return fallback;
        }

        private static void AppendInt(StringBuilder sb, string key, int value, int indent, bool comma)
        {
            sb.Append(' ', indent).Append('"').Append(key).Append("\": ").Append(value.ToString(CultureInfo.InvariantCulture));
            sb.Append(comma ? ",\n" : "\n");
        }

        private static void AppendLong(StringBuilder sb, string key, long value, int indent, bool comma)
        {
            sb.Append(' ', indent).Append('"').Append(key).Append("\": ").Append(value.ToString(CultureInfo.InvariantCulture));
            sb.Append(comma ? ",\n" : "\n");
        }

        private static void AppendBool(StringBuilder sb, string key, bool value, int indent, bool comma)
        {
            sb.Append(' ', indent).Append('"').Append(key).Append("\": ").Append(value ? "true" : "false");
            sb.Append(comma ? ",\n" : "\n");
        }

        private static void AppendJsonString(StringBuilder sb, string? value)
        {
            sb.Append('"');
            if (!string.IsNullOrEmpty(value))
            {
                for (int i = 0; i < value.Length; i++)
                {
                    char c = value[i];
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\b': sb.Append("\\b"); break;
                        case '\f': sb.Append("\\f"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default: sb.Append(c); break;
                    }
                }
            }
            sb.Append('"');
        }
    }
}
