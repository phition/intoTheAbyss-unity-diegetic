#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LimboTales.Core.Equipment;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;
using LimboTales.Core.Progression;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Data
{
    public sealed class PrototypeDataBundle
    {
        public Dictionary<string, ClassDef> Classes { get; } = new Dictionary<string, ClassDef>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, MonsterDef> Monsters { get; } = new Dictionary<string, MonsterDef>(StringComparer.OrdinalIgnoreCase);
        public PrototypeEncounterDef PrototypeEncounter { get; set; } = new PrototypeEncounterDef();
        public List<ComboRuleDef> Combos { get; } = new List<ComboRuleDef>();
        public List<SkillTagMeta> SkillTags { get; } = new List<SkillTagMeta>();
        public FeverConfigDef FeverConfig { get; set; } = new FeverConfigDef();
        public Dictionary<string, SkillBookDef> SkillBooks { get; } = new Dictionary<string, SkillBookDef>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, AncestralBlessingDef> AncestralBlessings { get; } = new Dictionary<string, AncestralBlessingDef>(StringComparer.OrdinalIgnoreCase);
        public EquipmentCatalogData EquipmentCatalog { get; } = new EquipmentCatalogData();
        public List<PartySynergyDef> PartySynergies { get; } = new List<PartySynergyDef>();
        public List<GrimoireRecipeDef> SkillRecipes { get; } = new List<GrimoireRecipeDef>();
        public List<ExplorationEventDef> FloorEvents { get; } = new List<ExplorationEventDef>();
        public List<CampBanterTemplate> CampBanters { get; } = new List<CampBanterTemplate>();
        public List<QuestDef> Quests { get; } = new List<QuestDef>();
        public List<CodexCollectionDef> CodexEntries { get; } = new List<CodexCollectionDef>();
    }

    /// <summary>
    /// Dependency-free JSON parser and prototype data loader.
    /// Works identically in Unity 6 runtime/EditMode and headless .NET test runners.
    /// </summary>
    public static class PrototypeDataLoader
    {
        public static PrototypeDataBundle LoadFromDirectory(string jsonDirectoryPath)
        {
            if (string.IsNullOrWhiteSpace(jsonDirectoryPath) || !Directory.Exists(jsonDirectoryPath))
            {
                throw new DirectoryNotFoundException($"JSON data directory not found: {jsonDirectoryPath}");
            }

            string classesJson = File.ReadAllText(Path.Combine(jsonDirectoryPath, "classes.json"), Encoding.UTF8);
            string monstersJson = File.ReadAllText(Path.Combine(jsonDirectoryPath, "monsters.json"), Encoding.UTF8);
            string combosJson = File.ReadAllText(Path.Combine(jsonDirectoryPath, "combos.json"), Encoding.UTF8);
            string feverJson = File.ReadAllText(Path.Combine(jsonDirectoryPath, "fever.json"), Encoding.UTF8);
            string sbPath = Path.Combine(jsonDirectoryPath, "skill_books.json");
            string abPath = Path.Combine(jsonDirectoryPath, "ancestral_blessings.json");
            string eqPath = Path.Combine(jsonDirectoryPath, "equipment.json");
            string synPath = Path.Combine(jsonDirectoryPath, "synergies.json");
            string srPath = Path.Combine(jsonDirectoryPath, "skill_recipes.json");
            string fePath = Path.Combine(jsonDirectoryPath, "floor_events.json");
            string cbPath = Path.Combine(jsonDirectoryPath, "camp_banter.json");
            string qPath = Path.Combine(jsonDirectoryPath, "quests.json");
            string cxPath = Path.Combine(jsonDirectoryPath, "codex.json");
            string? skillBooksJson = File.Exists(sbPath) ? File.ReadAllText(sbPath, Encoding.UTF8) : null;
            string? blessingsJson = File.Exists(abPath) ? File.ReadAllText(abPath, Encoding.UTF8) : null;
            string? equipmentJson = File.Exists(eqPath) ? File.ReadAllText(eqPath, Encoding.UTF8) : null;
            string? synergiesJson = File.Exists(synPath) ? File.ReadAllText(synPath, Encoding.UTF8) : null;
            string? skillRecipesJson = File.Exists(srPath) ? File.ReadAllText(srPath, Encoding.UTF8) : null;
            string? floorEventsJson = File.Exists(fePath) ? File.ReadAllText(fePath, Encoding.UTF8) : null;
            string? campBanterJson = File.Exists(cbPath) ? File.ReadAllText(cbPath, Encoding.UTF8) : null;
            string? questsJson = File.Exists(qPath) ? File.ReadAllText(qPath, Encoding.UTF8) : null;
            string? codexJson = File.Exists(cxPath) ? File.ReadAllText(cxPath, Encoding.UTF8) : null;

            return LoadFromJsonStrings(
                classesJson, monstersJson, combosJson, feverJson,
                skillBooksJson, blessingsJson, equipmentJson, synergiesJson, skillRecipesJson,
                floorEventsJson, campBanterJson, questsJson, codexJson);
        }

        public static PrototypeDataBundle LoadFromJsonStrings(
            string classesJson,
            string monstersJson,
            string combosJson,
            string feverJson,
            string? skillBooksJson = null,
            string? ancestralBlessingsJson = null,
            string? equipmentJson = null,
            string? synergiesJson = null,
            string? skillRecipesJson = null,
            string? floorEventsJson = null,
            string? campBanterJson = null,
            string? questsJson = null,
            string? codexJson = null)
        {
            var bundle = new PrototypeDataBundle();

            ParseClasses(SimpleJson.ParseObject(classesJson), bundle);
            ParseMonsters(SimpleJson.ParseObject(monstersJson), bundle);
            ParseCombos(SimpleJson.ParseObject(combosJson), bundle);
            ParseFever(SimpleJson.ParseObject(feverJson), bundle);
            if (!string.IsNullOrWhiteSpace(skillBooksJson))
            {
                ParseSkillBooks(SimpleJson.ParseObject(skillBooksJson!), bundle);
            }
            if (!string.IsNullOrWhiteSpace(ancestralBlessingsJson))
            {
                ParseAncestralBlessings(SimpleJson.ParseObject(ancestralBlessingsJson!), bundle);
            }
            if (!string.IsNullOrWhiteSpace(equipmentJson))
            {
                ParseEquipmentCatalog(SimpleJson.ParseObject(equipmentJson!), bundle);
            }
            if (!string.IsNullOrWhiteSpace(synergiesJson))
            {
                ParsePartySynergies(SimpleJson.ParseObject(synergiesJson!), bundle);
            }
            if (!string.IsNullOrWhiteSpace(skillRecipesJson))
            {
                ParseSkillRecipes(SimpleJson.ParseObject(skillRecipesJson!), bundle);
            }
            if (!string.IsNullOrWhiteSpace(floorEventsJson))
            {
                ParseFloorEvents(SimpleJson.ParseObject(floorEventsJson!), bundle);
            }
            if (!string.IsNullOrWhiteSpace(campBanterJson))
            {
                ParseCampBanters(SimpleJson.ParseObject(campBanterJson!), bundle);
            }
            if (!string.IsNullOrWhiteSpace(questsJson))
            {
                ParseQuests(SimpleJson.ParseObject(questsJson!), bundle);
            }
            if (!string.IsNullOrWhiteSpace(codexJson))
            {
                ParseCodexEntries(SimpleJson.ParseObject(codexJson!), bundle);
            }

            return bundle;
        }

        private static WeaponType ParseWeaponType(string raw) => (raw ?? string.Empty).ToLowerInvariant() switch
        {
            "sword" => WeaponType.Sword,
            "spear" => WeaponType.Spear,
            "bow" => WeaponType.Bow,
            "gun" => WeaponType.Gun,
            "dagger" => WeaponType.Dagger,
            "staff" => WeaponType.Staff,
            _ => WeaponType.None
        };

        private static EquipmentRarity ParseEquipRarity(string raw) => (raw ?? string.Empty).ToLowerInvariant() switch
        {
            "uncommon" => EquipmentRarity.Uncommon,
            "rare" => EquipmentRarity.Rare,
            "epic" => EquipmentRarity.Epic,
            "legendary" => EquipmentRarity.Legendary,
            _ => EquipmentRarity.Common
        };

        private static EquipmentSlotType ParseEquipSlot(string raw) => (raw ?? string.Empty).ToLowerInvariant() switch
        {
            "armor" => EquipmentSlotType.Armor,
            "accessory" => EquipmentSlotType.Accessory,
            _ => EquipmentSlotType.Weapon
        };

        private static void ParseEquipmentCatalog(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            var cat = bundle.EquipmentCatalog;
            foreach (var t in GetObjectList(root, "weaponTraits"))
            {
                var wType = ParseWeaponType(GetString(t, "weaponType"));
                if (wType != WeaponType.None)
                {
                    cat.WeaponTraits[wType] = new WeaponTraitDef
                    {
                        Id = GetString(t, "id"),
                        WeaponType = wType,
                        Name = GetString(t, "name"),
                        ShortDesc = GetString(t, "shortDesc")
                    };
                }
            }

            foreach (var r in GetObjectList(root, "recipes"))
            {
                string id = GetString(r, "id");
                if (string.IsNullOrEmpty(id)) continue;
                cat.Recipes[id] = new EquipmentRecipeDef
                {
                    Id = id,
                    Name = GetString(r, "name"),
                    Slot = ParseEquipSlot(GetString(r, "slot")),
                    WeaponType = ParseWeaponType(GetString(r, "weaponType")),
                    Tier = GetInt(r, "tier", 1),
                    Rarity = ParseEquipRarity(GetString(r, "rarity")),
                    CostGold = GetInt(r, "costGold", 200),
                    Hp = GetInt(r, "hp"),
                    Mp = GetInt(r, "mp"),
                    Atk = GetInt(r, "atk"),
                    Def = GetInt(r, "def"),
                    Spd = GetInt(r, "spd"),
                    Luck = GetDouble(r, "luck"),
                    DefPenetration = GetDouble(r, "defPenetration"),
                    SetId = GetString(r, "setId")
                };
            }

            foreach (var e in GetObjectList(root, "enchants"))
            {
                string id = GetString(e, "id");
                if (string.IsNullOrEmpty(id)) continue;
                cat.Enchants[id] = new EnchantOptionDef
                {
                    Id = id,
                    Name = GetString(e, "name"),
                    IsPrefix = !string.Equals(GetString(e, "type"), "suffix", StringComparison.OrdinalIgnoreCase),
                    TargetSlot = GetString(e, "targetSlot", "all"),
                    Rarity = ParseEquipRarity(GetString(e, "rarity")),
                    Hp = GetInt(e, "hp"),
                    Mp = GetInt(e, "mp"),
                    Atk = GetInt(e, "atk"),
                    Def = GetInt(e, "def"),
                    Spd = GetInt(e, "spd"),
                    Luck = GetDouble(e, "luck"),
                    DefPenetration = GetDouble(e, "defPenetration"),
                    Description = GetString(e, "description")
                };
            }

            foreach (var s in GetObjectList(root, "bossSets"))
            {
                string id = GetString(s, "setId");
                if (string.IsNullOrEmpty(id)) continue;
                cat.BossSets[id] = new BossSetBonusDef
                {
                    Floor = GetInt(s, "floor", 1),
                    SetId = id,
                    SetName = GetString(s, "setName"),
                    BonusName = GetString(s, "bonusName"),
                    EffectType = GetString(s, "effectType"),
                    Description = GetString(s, "description")
                };
            }
        }

        private static void ParsePartySynergies(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            bundle.PartySynergies.Clear();
            foreach (var obj in GetObjectList(root, "synergies"))
            {
                var buffs = GetObject(obj, "buffs");
                bundle.PartySynergies.Add(new PartySynergyDef
                {
                    Id = GetString(obj, "id"),
                    Category = GetString(obj, "category", "role"),
                    Name = GetString(obj, "name"),
                    ConditionText = GetString(obj, "conditionText"),
                    Description = GetString(obj, "description"),
                    Priority = GetInt(obj, "priority", 40),
                    AllStatsBonus = GetDouble(buffs, "allStatsBonus", 1.0),
                    AtkBonus = GetDouble(buffs, "atkBonus", 1.0),
                    DefBonus = GetDouble(buffs, "defBonus", 1.0),
                    MaxHpBonus = GetDouble(buffs, "maxHpBonus", 1.0),
                    SpdBonus = GetDouble(buffs, "spdBonus", 1.0),
                    LuckBonus = GetDouble(buffs, "luckBonus"),
                    CritDmgBonus = GetDouble(buffs, "critDmgBonus"),
                    DefPenetrationBonus = GetDouble(buffs, "defPenetrationBonus"),
                    DrainBonus = GetDouble(buffs, "drainBonus"),
                    DamageReductionPct = GetDouble(buffs, "damageReductionPct"),
                    HpRegenPct = GetDouble(buffs, "hpRegenPct"),
                    MpRegenPerTurn = GetInt(buffs, "mpRegenPerTurn"),
                    StartBattleShieldPct = GetDouble(buffs, "startBattleShieldPct"),
                    StartBattleShieldTurns = GetInt(buffs, "startBattleShieldTurns"),
                    FrontlineGuardPct = GetDouble(buffs, "frontlineGuardPct"),
                    MidRowEvasionBonus = GetDouble(buffs, "midRowEvasionBonus"),
                    LowHpExecuteBonus = GetDouble(buffs, "lowHpExecuteBonus")
                });
            }
        }

        private static void ParseSkillBooks(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            foreach (var obj in GetObjectList(root, "skillBooks"))
            {
                var skillObj = GetObjectOrNull(obj, "skill");
                var skill = skillObj != null ? ParseSkill(skillObj) : SkillDef.CreateBasicAttack();
                var book = new SkillBookDef
                {
                    Id = GetString(obj, "id"),
                    Name = GetString(obj, "name"),
                    Rank = GetString(obj, "rank", "basic"),
                    Rarity = GetString(obj, "rarity", "common"),
                    CostGold = GetInt(obj, "costGold", 150),
                    Description = GetString(obj, "description"),
                    Affinity = GetStringList(obj, "affinity"),
                    Skill = skill
                };
                if (!string.IsNullOrEmpty(book.Id))
                {
                    bundle.SkillBooks[book.Id] = book;
                }
            }
        }

        private static void ParseSkillRecipes(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            bundle.SkillRecipes.Clear();
            foreach (var obj in GetObjectList(root, "recipes"))
            {
                string id = GetString(obj, "id");
                if (string.IsNullOrEmpty(id)) continue;
                var skillObj = GetObjectOrNull(obj, "skill");
                var skill = skillObj != null ? ParseSkill(skillObj) : SkillDef.CreateBasicAttack();
                var recipe = new GrimoireRecipeDef
                {
                    Id = id,
                    Name = GetString(obj, "name"),
                    Rarity = GetString(obj, "rarity", "common"),
                    ReqAlchemyLv = GetInt(obj, "reqAlchemyLv", 1),
                    SourceClass = GetString(obj, "sourceClass"),
                    Category = GetString(obj, "category"),
                    Description = GetString(obj, "description"),
                    Skill = skill
                };
                var costObj = GetObjectOrNull(obj, "cost");
                if (costObj != null)
                {
                    foreach (var kv in costObj)
                    {
                        int amt = costObj[kv.Key] is double d ? (int)Math.Round(d) : GetInt(costObj, kv.Key);
                        if (amt > 0) recipe.Cost[kv.Key] = amt;
                    }
                }
                bundle.SkillRecipes.Add(recipe);
            }
        }

        private static ExplorationOptionEffect ParseExplorationEffect(string raw) => raw switch
        {
            "HealPartyPct" => ExplorationOptionEffect.HealPartyPct,
            "RestoreMpPct" => ExplorationOptionEffect.RestoreMpPct,
            "GainGold" => ExplorationOptionEffect.GainGold,
            "GainSupplies" => ExplorationOptionEffect.GainSupplies,
            "RestoreTorch" => ExplorationOptionEffect.RestoreTorch,
            "BuffAtkPct" => ExplorationOptionEffect.BuffAtkPct,
            "TriggerAmbush" => ExplorationOptionEffect.TriggerAmbush,
            "Leave" => ExplorationOptionEffect.Leave,
            _ => ExplorationOptionEffect.GainGold
        };

        private static void ParseFloorEvents(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            bundle.FloorEvents.Clear();
            foreach (var obj in GetObjectList(root, "events"))
            {
                var ev = new ExplorationEventDef
                {
                    Id = GetString(obj, "id"),
                    Floor = GetInt(obj, "floor", 1),
                    Title = GetString(obj, "title"),
                    Description = GetString(obj, "description")
                };
                foreach (var optObj in GetObjectList(obj, "options"))
                {
                    ev.Options.Add(new ExplorationEventOptionDef
                    {
                        Id = GetString(optObj, "id"),
                        Label = GetString(optObj, "label"),
                        Effect = ParseExplorationEffect(GetString(optObj, "effect")),
                        Value = GetDouble(optObj, "value"),
                        ResultText = GetString(optObj, "resultText")
                    });
                }
                if (!string.IsNullOrEmpty(ev.Id)) bundle.FloorEvents.Add(ev);
            }
        }

        private static void ParseCampBanters(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            bundle.CampBanters.Clear();
            foreach (var obj in GetObjectList(root, "templates"))
            {
                var tpl = new CampBanterTemplate
                {
                    Id = GetString(obj, "id"),
                    Category = GetString(obj, "category", "duet"),
                    IsolatedIndex = GetInt(obj, "isolatedIndex", -1)
                };
                foreach (var l in GetObjectList(obj, "lines"))
                {
                    tpl.Lines.Add(new CampDialogueLineDef
                    {
                        Speaker = GetString(l, "speaker"),
                        Text = GetString(l, "text"),
                        Icon = GetString(l, "icon", "💬")
                    });
                }
                if (!string.IsNullOrEmpty(tpl.Id)) bundle.CampBanters.Add(tpl);
            }
        }

        private static void ParseQuests(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            bundle.Quests.Clear();
            foreach (var obj in GetObjectList(root, "quests"))
            {
                var rew = GetObjectOrNull(obj, "rewards");
                var q = new QuestDef
                {
                    Id = GetString(obj, "id"),
                    Title = GetString(obj, "title"),
                    Type = GetString(obj, "type", "main"),
                    Chapter = GetInt(obj, "chapter", 1),
                    Summary = GetString(obj, "summary"),
                    InitialStatus = GetString(obj, "status", "locked"),
                    RewardGold = rew != null ? GetInt(rew, "gold") : 0,
                    RewardEther = rew != null ? GetInt(rew, "ether") : 0
                };
                if (rew != null)
                {
                    var resMap = GetObjectOrNull(rew, "resources");
                    if (resMap != null)
                    {
                        foreach (var kv in resMap)
                        {
                            int amt = GetInt(resMap, kv.Key);
                            if (amt > 0) q.RewardResources[kv.Key] = amt;
                        }
                    }
                    q.UnlockBuildings.AddRange(GetStringList(rew, "unlockBuildings"));
                }
                foreach (var oObj in GetObjectList(obj, "objectives"))
                {
                    q.Objectives.Add(new QuestObjectiveDef
                    {
                        Index = GetInt(oObj, "index"),
                        Description = GetString(oObj, "description"),
                        Required = GetInt(oObj, "required", 1)
                    });
                }
                foreach (var cObj in GetObjectList(obj, "epicChoices"))
                {
                    var ch = new EpicChoiceDef
                    {
                        Id = GetString(cObj, "id"),
                        Title = GetString(cObj, "title"),
                        Description = GetString(cObj, "desc"),
                        Gold = GetInt(cObj, "gold"),
                        Ether = GetInt(cObj, "ether")
                    };
                    var cRes = GetObjectOrNull(cObj, "resources");
                    if (cRes != null)
                    {
                        foreach (var kv in cRes)
                        {
                            int amt = GetInt(cRes, kv.Key);
                            if (amt > 0) ch.Resources[kv.Key] = amt;
                        }
                    }
                    q.EpicChoices.Add(ch);
                }
                if (obj.TryGetValue("purifiedFloors", out var pfObj) && pfObj is List<object?> pfList)
                {
                    for (int f = 0; f < pfList.Count; f++)
                    {
                        if (pfList[f] is long lf) q.PurifiedFloors.Add((int)lf);
                        else if (pfList[f] is double df) q.PurifiedFloors.Add((int)Math.Round(df));
                    }
                }
                if (!string.IsNullOrEmpty(q.Id)) bundle.Quests.Add(q);
            }
        }

        private static void ParseCodexEntries(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            bundle.CodexEntries.Clear();
            foreach (var obj in GetObjectList(root, "entries"))
            {
                var bObj = GetObjectOrNull(obj, "bonus");
                var entry = new CodexCollectionDef
                {
                    Id = GetString(obj, "id"),
                    Name = GetString(obj, "name"),
                    Icon = GetString(obj, "icon", "📖"),
                    Category = GetString(obj, "category", "resource"),
                    Description = GetString(obj, "desc"),
                    Bonus = new CodexBonusDef
                    {
                        Label = bObj != null ? GetString(bObj, "label") : string.Empty,
                        Atk = bObj != null ? GetInt(bObj, "atk") : 0,
                        Def = bObj != null ? GetInt(bObj, "def") : 0,
                        Hp = bObj != null ? GetInt(bObj, "hp") : 0,
                        Mp = bObj != null ? GetInt(bObj, "mp") : 0,
                        Spd = bObj != null ? GetInt(bObj, "spd") : 0,
                        Luck = bObj != null ? GetDouble(bObj, "luck") : 0,
                        CritRate = bObj != null ? GetDouble(bObj, "critRate") : 0,
                        DmgReduction = bObj != null ? GetDouble(bObj, "dmgReduction") : 0,
                        AllDmgPct = bObj != null ? GetDouble(bObj, "allDmgPct") : 0,
                        UpkeepDiscountPct = bObj != null ? GetDouble(bObj, "upkeepDiscountPct") : 0,
                        ProductionBonusPct = bObj != null ? GetDouble(bObj, "productionBonusPct") : 0,
                        GoldBonusPct = bObj != null ? GetDouble(bObj, "goldBonusPct") : 0
                    }
                };
                foreach (var rObj in GetObjectList(obj, "requirements"))
                {
                    entry.Requirements.Add(new CodexRequirementDef
                    {
                        Type = GetString(rObj, "type", "resource"),
                        Key = GetString(rObj, "key"),
                        Name = GetString(rObj, "name"),
                        Amount = GetInt(rObj, "amount", 1)
                    });
                }
                if (!string.IsNullOrEmpty(entry.Id)) bundle.CodexEntries.Add(entry);
            }
        }

        private static void ParseAncestralBlessings(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            foreach (var obj in GetObjectList(root, "blessings"))
            {
                var b = new AncestralBlessingDef
                {
                    Id = GetString(obj, "id"),
                    ClassId = GetString(obj, "classId"),
                    Name = GetString(obj, "name"),
                    Description = GetString(obj, "description"),
                    AtkBonus = GetDouble(obj, "atkBonus", 1.0),
                    DefBonus = GetDouble(obj, "defBonus", 1.0),
                    SpdBonus = GetDouble(obj, "spdBonus", 1.0),
                    AllStatsBonus = GetDouble(obj, "allStatsBonus", 1.0),
                    DamageReductionPct = GetDouble(obj, "damageReductionPct"),
                    CritRateBonus = GetDouble(obj, "critRateBonus"),
                    CritDmgBonus = GetDouble(obj, "critDmgBonus"),
                    HpRegenPct = GetDouble(obj, "hpRegenPct"),
                    MpRegenPerTurn = GetInt(obj, "mpRegenPerTurn"),
                    StartBattleShieldPct = GetDouble(obj, "startBattleShieldPct"),
                    StartBattleShieldTurns = GetInt(obj, "startBattleShieldTurns"),
                    LuckBonus = GetDouble(obj, "luckBonus")
                };
                if (!string.IsNullOrEmpty(b.Id))
                {
                    bundle.AncestralBlessings[b.Id] = b;
                }
            }
        }

        private static void ParseClasses(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            foreach (var item in GetObjectList(root, "classes"))
            {
                var statsObj = GetObject(item, "baseStats");
                var cls = new ClassDef
                {
                    Id = GetString(item, "id"),
                    Name = GetString(item, "name"),
                    Emoji = GetString(item, "emoji", "⚔️"),
                    Tier = GetInt(item, "tier"),
                    ParentClassId = GetString(item, "parentClassId"),
                    Promotions = GetStringList(item, "promotions"),
                    Role = ParseRole(GetString(item, "role")),
                    DefaultPosition = ParsePosition(GetString(item, "defaultPosition")),
                    PrototypeOrder = GetInt(item, "prototypeOrder", -1),
                    IsPrototype = GetBool(item, "isPrototype"),
                    BaseStats = new StatBlock
                    {
                        Hp = GetInt(statsObj, "hp"),
                        Mp = GetInt(statsObj, "mp"),
                        Atk = GetInt(statsObj, "atk"),
                        Def = GetInt(statsObj, "def"),
                        Spd = GetInt(statsObj, "spd"),
                        Luck = GetDouble(statsObj, "luck")
                    },
                    PassiveDesc = GetString(item, "passiveDesc"),
                    PromptKey = GetString(item, "promptKey"),
                    ThemeColorHex = GetString(item, "themeColorHex", "#ffffff")
                };

                foreach (var skillObj in GetObjectList(item, "skills"))
                {
                    cls.Skills.Add(ParseSkill(skillObj));
                }

                var specialObj = GetObjectOrNull(item, "specialSkill");
                if (specialObj != null)
                {
                    cls.SpecialSkill = ParseSkill(specialObj);
                }

                bundle.Classes[cls.Id] = cls;
            }
        }

        private static void ParseMonsters(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            var encObj = GetObjectOrNull(root, "prototypeEncounter");
            if (encObj != null)
            {
                var encounter = new PrototypeEncounterDef
                {
                    EncounterName = GetString(encObj, "encounterName")
                };

                foreach (var slotObj in GetObjectList(encObj, "slots"))
                {
                    encounter.Slots.Add(new EncounterSlotDef
                    {
                        SlotIndex = GetInt(slotObj, "slotIndex"),
                        Position = ParsePosition(GetString(slotObj, "position")),
                        MonsterId = GetString(slotObj, "monsterId"),
                        RoleLabel = GetString(slotObj, "roleLabel")
                    });
                }

                var bossMechObj = GetObjectOrNull(encObj, "bossMechanics");
                if (bossMechObj != null)
                {
                    var chargeSkillObj = GetObjectOrNull(bossMechObj, "prototypeChargeSkill");
                    encounter.BossMechanics = new BossMechanicsDef
                    {
                        BossId = GetString(bossMechObj, "bossId"),
                        Phase2HpThreshold = GetDouble(bossMechObj, "phase2HpThreshold", 0.40),
                        Phase2StatMultiplier = GetDouble(bossMechObj, "phase2StatMultiplier", 1.30),
                        Phase2LuckMultiplier = GetDouble(bossMechObj, "phase2LuckMultiplier", 1.20),
                        ChargingBreakGaugeDefaultRatio = GetDouble(bossMechObj, "chargingBreakGaugeDefaultRatio", 0.25),
                        ChargingDamageToGaugeRatio = GetDouble(bossMechObj, "chargingDamageToGaugeRatio", 0.50),
                        ChargingLuckBoostMultiplier = GetDouble(bossMechObj, "chargingLuckBoostMultiplier", 1.30),
                        GroggyDamageTakenMultiplier = GetDouble(bossMechObj, "groggyDamageTakenMultiplier", 1.50),
                        PrototypeChargeSkill = chargeSkillObj != null ? ParseSkill(chargeSkillObj) : null
                    };
                }

                bundle.PrototypeEncounter = encounter;
            }

            foreach (var item in GetObjectList(root, "monsters"))
            {
                var mon = new MonsterDef
                {
                    Id = GetString(item, "id"),
                    Name = GetString(item, "name"),
                    Type = ParseMonsterType(GetString(item, "type")),
                    Faction = ParseMonsterFaction(GetString(item, "faction")),
                    Level = GetInt(item, "level", 1),
                    MaxHp = GetInt(item, "maxHp", 100),
                    Atk = GetInt(item, "atk", 10),
                    Def = GetInt(item, "def"),
                    Spd = GetInt(item, "spd", 10),
                    Luck = GetDouble(item, "luck", 10),
                    PiercePct = GetDouble(item, "piercePct"),
                    DrainPct = GetDouble(item, "drainPct"),
                    ShieldBreakMult = GetDouble(item, "shieldBreakMult", 1.0),
                    IsPrototypeBoss = GetBool(item, "isPrototypeBoss"),
                    IsPrototypeEscort = GetBool(item, "isPrototypeEscort"),
                    PromptKey = GetString(item, "promptKey"),
                    ImagePath = GetString(item, "imagePath"),
                    ThemeColorHex = GetString(item, "themeColorHex", "#ffffff"),
                    Description = GetString(item, "description")
                };

                foreach (var skillObj in GetObjectList(item, "skills"))
                {
                    mon.Skills.Add(ParseSkill(skillObj));
                }

                bundle.Monsters[mon.Id] = mon;
            }
        }

        private static void ParseCombos(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            foreach (var item in GetObjectList(root, "combos"))
            {
                var specObj = GetObject(item, "effectSpec");
                var combo = new ComboRuleDef
                {
                    Id = GetString(item, "id"),
                    Index = GetInt(item, "index"),
                    ComboName = GetString(item, "comboName"),
                    Icon = GetString(item, "icon"),
                    TriggerStatus = GetString(item, "triggerStatus"),
                    RequiredTagIds = GetStringList(item, "requiredTagIds"),
                    Summary = GetString(item, "summary"),
                    FullDesc = GetString(item, "fullDesc"),
                    BannerColor = GetString(item, "bannerColor", "#ffd54f"),
                    IsPrototypeCore = GetBool(item, "isPrototypeCore"),
                    EffectSpec = new ComboEffectSpec
                    {
                        EffectType = GetString(specObj, "effectType"),
                        PrimaryBonusDamageRatio = GetDouble(specObj, "primaryBonusDamageRatio"),
                        SplashDamageRatio = GetDouble(specObj, "splashDamageRatio"),
                        ConsumesTriggerStatus = GetBool(specObj, "consumesTriggerStatus"),
                        TargetMaxHpRatio = GetDouble(specObj, "targetMaxHpRatio"),
                        BossDamageCap = GetInt(specObj, "bossDamageCap"),
                        BleedDetonationMult = GetDouble(specObj, "bleedDetonationMult"),
                        BonusStatusType = ParseNullableStatus(GetString(specObj, "bonusStatusType")),
                        BonusStatusTurns = GetInt(specObj, "bonusStatusTurns"),
                        BonusStatusMagnitude = GetDouble(specObj, "bonusStatusMagnitude"),
                        SpreadStatusType = ParseNullableStatus(GetString(specObj, "spreadStatusType")),
                        SpreadStatusTurns = GetInt(specObj, "spreadStatusTurns"),
                        SpreadDefaultMagnitude = GetDouble(specObj, "spreadDefaultMagnitude"),
                        BreakGaugeReduction = GetInt(specObj, "breakGaugeReduction")
                    }
                };

                foreach (var st in GetStringList(item, "triggerStatusTypes"))
                {
                    var parsed = ParseNullableStatus(st);
                    if (parsed.HasValue) combo.TriggerStatusTypes.Add(parsed.Value);
                }

                bundle.Combos.Add(combo);
            }

            foreach (var tagObj in GetObjectList(root, "skillTags"))
            {
                bundle.SkillTags.Add(new SkillTagMeta
                {
                    Id = GetString(tagObj, "id"),
                    Label = GetString(tagObj, "label"),
                    Icon = GetString(tagObj, "icon"),
                    TextColor = GetString(tagObj, "textColor"),
                    BgColor = GetString(tagObj, "bgColor"),
                    BorderColor = GetString(tagObj, "borderColor")
                });
            }
        }

        private static void ParseFever(Dictionary<string, object?> root, PrototypeDataBundle bundle)
        {
            var cfg = new FeverConfigDef
            {
                MaxSlots = GetInt(root, "maxSlots", 5)
            };

            foreach (var bObj in GetObjectList(root, "badges"))
            {
                cfg.Badges.Add(new FeverBadgeMeta
                {
                    Type = ParseFeverBadge(GetString(bObj, "type")),
                    Label = GetString(bObj, "label"),
                    ShortLabel = GetString(bObj, "shortLabel"),
                    Icon = GetString(bObj, "icon"),
                    Color = GetString(bObj, "color"),
                    Description = GetString(bObj, "description"),
                    Weight = GetInt(bObj, "weight", 10)
                });
            }

            foreach (var sObj in GetObjectList(root, "synergies"))
            {
                cfg.Synergies.Add(new FeverSynergyDef
                {
                    Id = GetString(sObj, "id"),
                    Priority = GetInt(sObj, "priority"),
                    RuleKey = GetString(sObj, "ruleKey"),
                    Name = GetString(sObj, "name"),
                    SubTitle = GetString(sObj, "subTitle"),
                    Icon = GetString(sObj, "icon"),
                    Color = GetString(sObj, "color"),
                    Summary = GetString(sObj, "summary"),
                    Affinity = ParseFeverAffinity(GetString(sObj, "affinity")),
                    HandRank = GetInt(sObj, "handRank"),
                    PowerMult = GetDouble(sObj, "powerMult", 1.0),
                    CritRateBonus = GetDouble(sObj, "critRateBonus"),
                    CritDamageBonus = GetDouble(sObj, "critDamageBonus"),
                    ArmorPenetration = GetDouble(sObj, "armorPenetration"),
                    IsForceAoe = GetBool(sObj, "isForceAoe"),
                    LifestealPct = GetDouble(sObj, "lifestealPct"),
                    PartyShieldPct = GetDouble(sObj, "partyShieldPct"),
                    ReviveFallen = GetBool(sObj, "reviveFallen"),
                    ReviveHpPct = GetDouble(sObj, "reviveHpPct"),
                    ReviveSingle = GetBool(sObj, "reviveSingle"),
                    PartyFullHeal = GetBool(sObj, "partyFullHeal"),
                    PartyHealPct = GetDouble(sObj, "partyHealPct"),
                    CleanseDebuffs = GetBool(sObj, "cleanseDebuffs"),
                    ImmunityTurns = GetInt(sObj, "immunityTurns"),
                    RiposteTurns = GetInt(sObj, "riposteTurns"),
                    StunTurns = GetInt(sObj, "stunTurns"),
                    RechargePartyMp = GetBool(sObj, "rechargePartyMp"),
                    RechargePartyMpPct = GetDouble(sObj, "rechargePartyMpPct"),
                    HitRateBonus = GetDouble(sObj, "hitRateBonus")
                });
            }

            var scaleObj = GetObjectOrNull(root, "tacticalBurstScaling");
            if (scaleObj != null)
            {
                cfg.TacticalBurstScaling = new TacticalBurstScalingDef
                {
                    AssistPowerPerBadge = GetDouble(scaleObj, "assistPowerPerBadge", 0.15),
                    ExtraPowerPerBadge = GetDouble(scaleObj, "extraPowerPerBadge", 0.12),
                    CritRatePerBadge = GetDouble(scaleObj, "critRatePerBadge", 0.12),
                    BreakPenPerBadge = GetDouble(scaleObj, "breakPenPerBadge", 0.15),
                    CounterPenPerBadge = GetDouble(scaleObj, "counterPenPerBadge", 0.10),
                    GuardShieldPerBadge = GetDouble(scaleObj, "guardShieldPerBadge", 0.12),
                    BaseLifestealPct = GetDouble(scaleObj, "baseLifestealPct", 0.20),
                    HealLifestealPerBadge = GetDouble(scaleObj, "healLifestealPerBadge", 0.10),
                    EvadeRiposteMinCount = GetInt(scaleObj, "evadeRiposteMinCount", 2),
                    BaseCritDamageBonus = GetDouble(scaleObj, "baseCritDamageBonus", 0.40)
                };
            }

            bundle.FeverConfig = cfg;
        }

        private static SkillDef ParseSkill(Dictionary<string, object?> obj)
        {
            return new SkillDef
            {
                Id = GetString(obj, "id"),
                Name = GetString(obj, "name"),
                Description = GetString(obj, "description"),
                Icon = GetString(obj, "icon", "⚔️"),
                ManaCost = GetInt(obj, "manaCost"),
                Cooldown = GetInt(obj, "cooldown"),
                TargetType = ParseTargetType(GetString(obj, "targetType", "single_enemy")),
                Power = GetDouble(obj, "power", 1.0),
                EffectType = ParseEffectType(GetString(obj, "effectType", "damage")),
                IsSpecial = GetBool(obj, "isSpecial"),
                StatusDuration = GetInt(obj, "statusDuration"),
                PositionBonus = ParsePositionSpec(GetString(obj, "positionBonus")),
                DisruptPosition = ParseDisruptPos(GetString(obj, "disruptPosition")),
                ComboCategory = GetString(obj, "comboCategory"),
                MagicSchool = ParseMagicSchool(GetString(obj, "magicSchool")),
                ElementalSubtype = ParseElementalSubtype(GetString(obj, "elementalSubtype")),
                PiercePct = GetDouble(obj, "piercePct"),
                DrainPct = GetDouble(obj, "drainPct"),
                IsCharge = GetBool(obj, "isCharge"),
                BreakGauge = GetInt(obj, "breakGauge"),
                Tags = GetStringList(obj, "tags"),
                Vfx = GetString(obj, "vfx", "slash"),
                Sfx = GetString(obj, "sfx", "slash")
            };
        }

        #region Enum Parsers

        public static PositionSlot ParsePosition(string value) => value switch
        {
            "front" => PositionSlot.Front,
            "mid" => PositionSlot.Mid,
            "back" => PositionSlot.Back,
            _ => PositionSlot.Front
        };

        public static CharacterClassRole ParseRole(string value) => value switch
        {
            "tank" => CharacterClassRole.Tank,
            "dealer_phy" => CharacterClassRole.DealerPhy,
            "dealer_mag" => CharacterClassRole.DealerMag,
            "healer" => CharacterClassRole.Healer,
            "gunner" => CharacterClassRole.Gunner,
            "berserker" => CharacterClassRole.Berserker,
            _ => CharacterClassRole.Tank
        };

        public static MonsterType ParseMonsterType(string value) => value switch
        {
            "elite" => MonsterType.Elite,
            "boss" => MonsterType.Boss,
            _ => MonsterType.Normal
        };

        public static MonsterFaction ParseMonsterFaction(string value) => value switch
        {
            "construct" => MonsterFaction.Construct,
            "undead" => MonsterFaction.Undead,
            "corrupted" or "corrupt" => MonsterFaction.Corrupted,
            "cultist" => MonsterFaction.Cultist,
            "demon" => MonsterFaction.Demon,
            _ => MonsterFaction.Beast
        };

        public static TargetType ParseTargetType(string value) => value switch
        {
            "all_enemies" => TargetType.AllEnemies,
            "single_ally" => TargetType.SingleAlly,
            "all_allies" => TargetType.AllAllies,
            "self" => TargetType.Self,
            _ => TargetType.SingleEnemy
        };

        public static SkillEffectType ParseEffectType(string value) => value switch
        {
            "heal" => SkillEffectType.Heal,
            "shield" => SkillEffectType.Shield,
            "buff" => SkillEffectType.Buff,
            "buff_atk" => SkillEffectType.BuffAtk,
            "buff_def" => SkillEffectType.BuffDef,
            "debuff" => SkillEffectType.Debuff,
            "debuff_atk" => SkillEffectType.DebuffAtk,
            "debuff_def" => SkillEffectType.DebuffDef,
            "stun" => SkillEffectType.Stun,
            "bleed" => SkillEffectType.Bleed,
            "poison" => SkillEffectType.Poison,
            "burn" => SkillEffectType.Burn,
            "freeze" => SkillEffectType.Freeze,
            "regen" => SkillEffectType.Regen,
            "blind" => SkillEffectType.Blind,
            "drain" => SkillEffectType.Drain,
            "cleanse" => SkillEffectType.Cleanse,
            _ => SkillEffectType.Damage
        };

        public static PositionSpecialization ParsePositionSpec(string value) => value switch
        {
            "front" => PositionSpecialization.Front,
            "back" => PositionSpecialization.Back,
            "any" => PositionSpecialization.Any,
            _ => PositionSpecialization.None
        };

        public static DisruptPositionType ParseDisruptPos(string value) => value switch
        {
            "knockback" => DisruptPositionType.Knockback,
            "pull" => DisruptPositionType.Pull,
            "shuffle" => DisruptPositionType.Shuffle,
            _ => DisruptPositionType.None
        };

        public static MagicSchool ParseMagicSchool(string value) => value switch
        {
            "elemental" => MagicSchool.Elemental,
            "dark" => MagicSchool.Dark,
            "holy" => MagicSchool.Holy,
            _ => MagicSchool.None
        };

        public static ElementalSubtype ParseElementalSubtype(string value) => value switch
        {
            "fire" => ElementalSubtype.Fire,
            "ice" => ElementalSubtype.Ice,
            "lightning" => ElementalSubtype.Lightning,
            "earth" => ElementalSubtype.Earth,
            _ => ElementalSubtype.None
        };

        public static StatusEffectType? ParseNullableStatus(string value) => value switch
        {
            "" => null,
            "bleed" => StatusEffectType.Bleed,
            "poison" => StatusEffectType.Poison,
            "burn" => StatusEffectType.Burn,
            "freeze" => StatusEffectType.Freeze,
            "frostbite" => StatusEffectType.Frostbite,
            "stun" => StatusEffectType.Stun,
            "debuff_atk" => StatusEffectType.DebuffAtk,
            "debuff_def" => StatusEffectType.DebuffDef,
            "shield" => StatusEffectType.Shield,
            "buff_atk" => StatusEffectType.BuffAtk,
            "buff_def" => StatusEffectType.BuffDef,
            "buff_hit" => StatusEffectType.BuffHit,
            "buff" => StatusEffectType.Buff,
            "debuff" => StatusEffectType.Debuff,
            "regen" => StatusEffectType.Regen,
            "blind" => StatusEffectType.Blind,
            "riposte" => StatusEffectType.Riposte,
            "immunity" => StatusEffectType.Immunity,
            "buff_drain" => StatusEffectType.BuffDrain,
            "stealth" => StatusEffectType.Stealth,
            _ => null
        };

        public static FeverBadgeType ParseFeverBadge(string value) => value switch
        {
            "assist" => FeverBadgeType.Assist,
            "extra" => FeverBadgeType.Extra,
            "crit" => FeverBadgeType.Crit,
            "guard" => FeverBadgeType.Guard,
            "heal" => FeverBadgeType.Heal,
            "counter" => FeverBadgeType.Counter,
            "break" => FeverBadgeType.Break,
            "evade" => FeverBadgeType.Evade,
            _ => FeverBadgeType.Crit
        };

        public static FeverAffinity ParseFeverAffinity(string value) => value switch
        {
            "burst" => FeverAffinity.Burst,
            "guard" => FeverAffinity.Guard,
            "trick" => FeverAffinity.Trick,
            "joker" => FeverAffinity.Joker,
            _ => FeverAffinity.Neutral
        };

        #endregion

        #region Dictionary Access Helpers

        private static Dictionary<string, object?> GetObject(Dictionary<string, object?> dict, string key)
        {
            return GetObjectOrNull(dict, key) ?? new Dictionary<string, object?>();
        }

        private static Dictionary<string, object?>? GetObjectOrNull(Dictionary<string, object?> dict, string key)
        {
            if (dict.TryGetValue(key, out object? val) && val is Dictionary<string, object?> map)
            {
                return map;
            }
            return null;
        }

        private static List<Dictionary<string, object?>> GetObjectList(Dictionary<string, object?> dict, string key)
        {
            var result = new List<Dictionary<string, object?>>();
            if (dict.TryGetValue(key, out object? val) && val is List<object?> list)
            {
                foreach (var item in list)
                {
                    if (item is Dictionary<string, object?> map) result.Add(map);
                }
            }
            return result;
        }

        private static List<string> GetStringList(Dictionary<string, object?> dict, string key)
        {
            var result = new List<string>();
            if (dict.TryGetValue(key, out object? val) && val is List<object?> list)
            {
                foreach (var item in list)
                {
                    if (item != null) result.Add(item.ToString() ?? string.Empty);
                }
            }
            return result;
        }

        private static string GetString(Dictionary<string, object?> dict, string key, string fallback = "")
        {
            if (dict.TryGetValue(key, out object? val) && val != null)
            {
                return val.ToString() ?? fallback;
            }
            return fallback;
        }

        private static int GetInt(Dictionary<string, object?> dict, string key, int fallback = 0)
        {
            if (dict.TryGetValue(key, out object? val) && val != null)
            {
                if (val is long l) return (int)l;
                if (val is double d) return (int)Math.Round(d);
                if (int.TryParse(val.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out int parsed)) return parsed;
            }
            return fallback;
        }

        private static double GetDouble(Dictionary<string, object?> dict, string key, double fallback = 0.0)
        {
            if (dict.TryGetValue(key, out object? val) && val != null)
            {
                if (val is double d) return d;
                if (val is long l) return l;
                if (double.TryParse(val.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out double parsed)) return parsed;
            }
            return fallback;
        }

        private static bool GetBool(Dictionary<string, object?> dict, string key, bool fallback = false)
        {
            if (dict.TryGetValue(key, out object? val) && val != null)
            {
                if (val is bool b) return b;
                if (bool.TryParse(val.ToString(), out bool parsed)) return parsed;
            }
            return fallback;
        }

        #endregion
    }

    /// <summary>
    /// Minimal RFC 8259 recursive-descent JSON parser with zero external dependencies.
    /// </summary>
    internal sealed class SimpleJson
    {
        private readonly string _json;
        private int _pos;

        private SimpleJson(string json)
        {
            _json = json ?? throw new ArgumentNullException(nameof(json));
        }

        public static Dictionary<string, object?> ParseObject(string json)
        {
            var parser = new SimpleJson(json);
            object? value = parser.ParseValue();
            if (value is Dictionary<string, object?> dict)
            {
                return dict;
            }
            throw new FormatException("Root JSON element must be an object.");
        }

        private object? ParseValue()
        {
            SkipWhitespace();
            if (_pos >= _json.Length) throw new FormatException("Unexpected end of JSON.");

            char ch = _json[_pos];
            return ch switch
            {
                '{' => ParseObjectInternal(),
                '[' => ParseArrayInternal(),
                '"' => ParseString(),
                't' or 'f' => ParseBoolean(),
                'n' => ParseNull(),
                _ => ParseNumber()
            };
        }

        private Dictionary<string, object?> ParseObjectInternal()
        {
            var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
            _pos++; // '{'
            SkipWhitespace();
            if (Peek('}'))
            {
                _pos++;
                return dict;
            }

            while (true)
            {
                SkipWhitespace();
                string key = ParseString();
                SkipWhitespace();
                Expect(':');
                object? val = ParseValue();
                dict[key] = val;
                SkipWhitespace();

                if (Peek(','))
                {
                    _pos++;
                    continue;
                }
                if (Peek('}'))
                {
                    _pos++;
                    break;
                }
                throw new FormatException($"Expected ',' or '}}' at position {_pos}.");
            }

            return dict;
        }

        private List<object?> ParseArrayInternal()
        {
            var list = new List<object?>();
            _pos++; // '['
            SkipWhitespace();
            if (Peek(']'))
            {
                _pos++;
                return list;
            }

            while (true)
            {
                list.Add(ParseValue());
                SkipWhitespace();
                if (Peek(','))
                {
                    _pos++;
                    continue;
                }
                if (Peek(']'))
                {
                    _pos++;
                    break;
                }
                throw new FormatException($"Expected ',' or ']' at position {_pos}.");
            }

            return list;
        }

        private string ParseString()
        {
            Expect('"');
            var sb = new StringBuilder();
            while (_pos < _json.Length)
            {
                char ch = _json[_pos++];
                if (ch == '"') return sb.ToString();
                if (ch == '\\')
                {
                    if (_pos >= _json.Length) throw new FormatException("Unterminated escape sequence.");
                    char esc = _json[_pos++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_pos + 4 > _json.Length) throw new FormatException("Invalid unicode escape.");
                            string hex = _json.Substring(_pos, 4);
                            sb.Append((char)Convert.ToInt32(hex, 16));
                            _pos += 4;
                            break;
                        default:
                            throw new FormatException($"Unsupported escape '\\{esc}'.");
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            throw new FormatException("Unterminated JSON string.");
        }

        private object ParseBoolean()
        {
            if (_json.AsSpan(_pos).StartsWith("true".AsSpan(), StringComparison.Ordinal))
            {
                _pos += 4;
                return true;
            }
            if (_json.AsSpan(_pos).StartsWith("false".AsSpan(), StringComparison.Ordinal))
            {
                _pos += 5;
                return false;
            }
            throw new FormatException($"Invalid boolean at position {_pos}.");
        }

        private object? ParseNull()
        {
            if (_json.AsSpan(_pos).StartsWith("null".AsSpan(), StringComparison.Ordinal))
            {
                _pos += 4;
                return null;
            }
            throw new FormatException($"Invalid null at position {_pos}.");
        }

        private object ParseNumber()
        {
            int start = _pos;
            bool isFloat = false;
            if (Peek('-')) _pos++;

            while (_pos < _json.Length)
            {
                char ch = _json[_pos];
                if (char.IsDigit(ch))
                {
                    _pos++;
                }
                else if (ch == '.' || ch == 'e' || ch == 'E' || ch == '+' || ch == '-')
                {
                    isFloat = true;
                    _pos++;
                }
                else
                {
                    break;
                }
            }

            string token = _json.Substring(start, _pos - start);
            if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long lVal))
            {
                return lVal;
            }
            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double dVal))
            {
                return dVal;
            }
            throw new FormatException($"Invalid number '{token}' at position {start}.");
        }

        private void SkipWhitespace()
        {
            while (_pos < _json.Length && char.IsWhiteSpace(_json[_pos]))
            {
                _pos++;
            }
        }

        private bool Peek(char ch) => _pos < _json.Length && _json[_pos] == ch;

        private void Expect(char ch)
        {
            if (_pos >= _json.Length || _json[_pos] != ch)
            {
                throw new FormatException($"Expected '{ch}' at position {_pos}.");
            }
            _pos++;
        }
    }
}
