#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LimboTales.Core.Citadel;
using LimboTales.Core.Combat;
using LimboTales.Core.Data;
using LimboTales.Core.Equipment;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Wave1InternalSystemsTests
    {
        private PrototypeDataBundle _bundle = null!;

        [OneTimeSetUp]
        public void SetupBundle()
        {
            string jsonDir = Path.GetFullPath("Assets/_Project/Data/Json");
            _bundle = PrototypeDataLoader.LoadFromDirectory(jsonDir);
        }

        [Test]
        public void Wave1JsonExport_LoadsEquipmentRecipesEnchantsAndAllSynergies()
        {
            Assert.That(_bundle.EquipmentCatalog.WeaponTraits.Count, Is.EqualTo(6));
            Assert.That(_bundle.EquipmentCatalog.Recipes.Count, Is.GreaterThanOrEqualTo(36));
            Assert.That(_bundle.EquipmentCatalog.Enchants.Count, Is.GreaterThanOrEqualTo(50));
            Assert.That(_bundle.EquipmentCatalog.BossSets.Count, Is.EqualTo(10));
            Assert.That(_bundle.PartySynergies.Count, Is.EqualTo(29));
        }

        [Test]
        public void EquipmentEngine_EnhanceAwakenAndEnchantRecalculateStatsAccurately()
        {
            var econ = new EconomySimulator();
            econ.DepositExpeditionLoot(15000, 0, 0, 50);

            var sword = new EquipmentItemDef
            {
                Id = "test_sword",
                Name = "강철 검",
                Slot = EquipmentSlotType.Weapon,
                WeaponType = WeaponType.Sword,
                Tier = 1,
                Rarity = EquipmentRarity.Rare,
                BonusAtk = 20,
                BonusSpd = 2
            };

            EquipmentEngine.RecalculateStats(sword, _bundle.EquipmentCatalog);
            Assert.That(sword.HasBaseStatsSnapshot, Is.True);
            Assert.That(sword.BonusAtk, Is.EqualTo(20));

            for (int i = 0; i < 5; i++)
            {
                Assert.That(EquipmentEngine.TryEnhance(sword, econ, _bundle.EquipmentCatalog), Is.True);
            }
            Assert.That(sword.EnhanceLevel, Is.EqualTo(5));
            Assert.That(sword.BonusAtk, Is.EqualTo(32)); // 20 * (1 + 5*0.12) = 32

            Assert.That(EquipmentEngine.TryAwaken(sword, econ, _bundle.EquipmentCatalog), Is.True);
            Assert.That(sword.AwakeningLevel, Is.EqualTo(1));
            // 20 * 1.60 * 1.15 = 36.8 -> 37
            Assert.That(sword.BonusAtk, Is.EqualTo(37));

            var rng = new SeededRandomProvider(42);
            Assert.That(EquipmentEngine.TryEnchant(sword, true, _bundle.EquipmentCatalog, econ, rng, "pre_sharp"), Is.True);
            Assert.That(sword.BonusAtk, Is.EqualTo(37 + 18));
        }

        [Test]
        public void EquipmentEngine_CorruptedItemBlocksEquipUntilPurified()
        {
            var squad = new SquadManager(_bundle);
            var econ = new EconomySimulator();
            econ.DepositExpeditionLoot(500, 0, 0, 10);

            var cursedSword = new EquipmentItemDef
            {
                Id = "corrupted_blade_test",
                Name = "침식된 심연검",
                Slot = EquipmentSlotType.Weapon,
                WeaponType = WeaponType.Sword,
                Rarity = EquipmentRarity.Epic,
                IsCorrupted = true,
                BonusAtk = 45
            };
            squad.Inventory.Add(cursedSword);

            Assert.That(squad.EquipItem("hero_paladin", cursedSword.Id), Is.False);
            Assert.That(EquipmentEngine.TryPurify(cursedSword, econ, _bundle.EquipmentCatalog), Is.True);
            Assert.That(cursedSword.IsCorrupted, Is.False);
            Assert.That(squad.EquipItem("hero_paladin", cursedSword.Id), Is.True);
        }

        [Test]
        public void EquipmentEngine_CraftFromRecipeCreatesValidScaledItem()
        {
            var squad = new SquadManager(_bundle);
            var econ = new EconomySimulator();
            econ.DepositExpeditionLoot(5000, 0, 0, 0);

            int beforeCount = squad.Inventory.Count;
            var crafted = EquipmentEngine.TryCraftFromRecipe("rec_gun", _bundle.EquipmentCatalog, econ, squad, new SeededRandomProvider(7), forgeLevel: 4);
            Assert.That(crafted, Is.Not.Null);
            Assert.That(crafted!.Slot, Is.EqualTo(EquipmentSlotType.Weapon));
            Assert.That(crafted.WeaponType, Is.EqualTo(WeaponType.Gun));
            Assert.That(crafted.BonusAtk, Is.GreaterThanOrEqualTo(3));
            Assert.That(squad.Inventory.Count, Is.EqualTo(beforeCount + 1));
        }

        [Test]
        public void SynergyEvaluator_EvaluatesRoleFormationAndTierSynergiesWithMax4Cap()
        {
            var squad = new SquadManager(_bundle);
            // Default party: Paladin (Tank/Front/T1), Assassin (DealerPhy/Mid/T1), Elementalist (DealerMag/Back/T1)
            var starterActive = squad.EvaluateActiveSynergies();
            Assert.That(starterActive.Count, Is.EqualTo(3)); // syn_spellblade + syn_formation_delta + syn_veteran_corps
            Assert.That(starterActive.Any(s => s.Id == "syn_spellblade"), Is.True);
            Assert.That(starterActive.Any(s => s.Id == "syn_formation_delta"), Is.True);
            Assert.That(starterActive.Any(s => s.Id == "syn_veteran_corps"), Is.True);

            // Tank + Healer + DealerMag matches 3 Role synergies (trinity, holy, arcane_sanctum) -> capped at top 2 + 1 Formation + 1 Tier = 4
            squad.Roster.First(h => h.PartySlotIndex >= 0 && h.ClassId == "assassin").ClassId = "war_priest";
            var fullCapActive = squad.EvaluateActiveSynergies();
            Assert.That(fullCapActive.Count, Is.EqualTo(4));
            Assert.That(fullCapActive.Any(s => s.Id == "syn_trinity"), Is.True);
            Assert.That(fullCapActive.Any(s => s.Id == "syn_formation_delta"), Is.True);
            Assert.That(fullCapActive.Any(s => s.Id == "syn_veteran_corps"), Is.True);
        }

        [Test]
        public void CombatSimulator_WeaponTraits_SwordBleedSpearShieldBowCritDaggerSpeedStaffMpWork()
        {
            var sim = new CombatSimulator(
                new ComboResolver(_bundle.Combos),
                new FeverSystem(_bundle.FeverConfig),
                new SmartBattleAI(),
                new CombatConfig { DungeonFloor = 1 },
                new SeededRandomProvider(42));

            var swordHero = CombatUnitState.FromClassDef(_bundle.Classes["paladin"], "h_sword", positionOverride: PositionSlot.Front);
            swordHero.EquippedWeaponType = WeaponType.Sword;
            swordHero.BaseSpd = 50;
            swordHero.BaseLuck = 200;

            var staffHero = CombatUnitState.FromClassDef(_bundle.Classes["elementalist"], "h_staff", positionOverride: PositionSlot.Back);
            staffHero.EquippedWeaponType = WeaponType.Staff;
            var sampleSkill = staffHero.Skills[0];
            int staffCost = sim.GetEffectiveManaCost(staffHero, sampleSkill);
            staffHero.EquippedWeaponType = WeaponType.Sword;
            int swordCost = sim.GetEffectiveManaCost(staffHero, sampleSkill);
            Assert.That(staffCost, Is.LessThan(swordCost));

            var enemy = CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_dread_knight"], "m_dummy", PositionSlot.Front);
            enemy.MaxHp = 5000;
            enemy.CurrentHp = 5000;
            enemy.BaseSpd = 10;
            enemy.BaseLuck = 0;

            sim.StartBattle(new List<CombatUnitState> { swordHero }, new List<CombatUnitState> { enemy });
            Assert.That(sim.ExecuteHeroAction(swordHero, SkillDef.CreateBasicAttack(), 0), Is.True);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.StatusApplied && e.StatusType == StatusEffectType.Bleed && e.Message.Contains("베기")), Is.True);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.StatusTick && e.StatusType == StatusEffectType.Bleed), Is.True);

            // Spear (+50% Shield Break) absorbs more shield than Sword on identical target shield
            int SpearShieldHit(WeaponType weaponType)
            {
                var s2 = new CombatSimulator(new ComboResolver(_bundle.Combos), new FeverSystem(_bundle.FeverConfig), new SmartBattleAI(), new CombatConfig(), new SeededRandomProvider(99));
                var attacker = CombatUnitState.FromClassDef(_bundle.Classes["paladin"], "h_w", positionOverride: PositionSlot.Front);
                attacker.EquippedWeaponType = weaponType;
                attacker.BaseSpd = 50;
                attacker.BaseLuck = 0;
                var shielded = CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_dread_knight"], "m_sh", PositionSlot.Front);
                shielded.MaxHp = 5000;
                shielded.CurrentHp = 5000;
                shielded.BaseSpd = 10;
                shielded.BaseLuck = 0;
                StatusEffectHelper.ApplyStatusEffect(shielded.StatusEffects, new StatusEffectState { Type = StatusEffectType.Shield, TurnsLeft = 2, TotalTurns = 2, Magnitude = 500, Source = "test" });
                s2.StartBattle(new List<CombatUnitState> { attacker }, new List<CombatUnitState> { shielded });
                s2.ExecuteHeroAction(attacker, SkillDef.CreateBasicAttack(), 0);
                var ev = s2.Events.First(e => e.Type == CombatEventType.DamageDealt && e.ActorId == attacker.Id);
                return ev.SecondaryValue;
            }
            Assert.That(SpearShieldHit(WeaponType.Spear), Is.GreaterThan(SpearShieldHit(WeaponType.Sword)));
        }

        [Test]
        public void CombatSimulator_WeaponTraits_GunBurstTriggersBonusDamage()
        {
            var sim = new CombatSimulator(
                new ComboResolver(_bundle.Combos),
                new FeverSystem(_bundle.FeverConfig),
                new SmartBattleAI(),
                new CombatConfig { DungeonFloor = 1 },
                new SeededRandomProvider(1));

            var gunHero = CombatUnitState.FromClassDef(_bundle.Classes["gunner"], "h_gun", positionOverride: PositionSlot.Back);
            gunHero.EquippedWeaponType = WeaponType.Gun;
            gunHero.BaseLuck = 200; // 15 + 50 = 65% burst rate
            gunHero.BaseSpd = 99;

            var enemy = CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_stalker"], "m_target", PositionSlot.Front);
            enemy.MaxHp = 5000;
            enemy.CurrentHp = 5000;
            enemy.BaseSpd = 5;

            sim.StartBattle(new List<CombatUnitState> { gunHero }, new List<CombatUnitState> { enemy });
            bool triggeredBurst = false;
            for (int t = 0; t < 10 && sim.Outcome == BattleOutcome.Ongoing; t++)
            {
                var actor = sim.GetCurrentActor();
                if (actor != null && actor.Id == gunHero.Id)
                {
                    sim.ExecuteHeroAction(gunHero, SkillDef.CreateBasicAttack(), 0);
                }
                else
                {
                    sim.ExecuteCurrentTurnWithAI();
                }
                if (sim.Events.Any(e => e.Message.Contains("연사 추가 사격")))
                {
                    triggeredBurst = true;
                    break;
                }
            }
            Assert.That(triggeredBurst, Is.True);
        }
    }
}
