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
    public sealed class Wave2InternalSystemsTests
    {
        private PrototypeDataBundle _bundle = null!;

        [OneTimeSetUp]
        public void SetupBundle()
        {
            string jsonDir = Path.GetFullPath("Assets/_Project/Data/Json");
            _bundle = PrototypeDataLoader.LoadFromDirectory(jsonDir);
        }

        [Test]
        public void Wave2JsonExport_LoadsAllSkillRecipes()
        {
            Assert.That(_bundle.SkillRecipes.Count, Is.EqualTo(44));
            var first = _bundle.SkillRecipes[0];
            Assert.That(first.Id, Is.Not.Empty);
            Assert.That(first.Cost.Count, Is.GreaterThan(0));
            Assert.That(first.Skill.Name, Is.Not.Empty);
        }

        [Test]
        public void Economy28Resources_StorageCapUpkeepPauseAndConstructionTimerWork()
        {
            var econ = new EconomySimulator();
            Assert.That(ResourceKeys.AllKeys.Length, Is.EqualTo(28));
            foreach (string key in ResourceKeys.AllKeys)
            {
                Assert.That(econ.Resources.All.ContainsKey(key), Is.True, $"Missing resource key {key}");
            }

            // Cap respects Lv.0 storage basic=250, farming=150, rare=50
            Assert.That(econ.GetMaxResourceCapacity("wood"), Is.EqualTo(250));
            Assert.That(econ.GetMaxResourceCapacity("herb"), Is.EqualTo(150));
            Assert.That(econ.GetMaxResourceCapacity("crystal"), Is.EqualTo(50));
            econ.ModifyResource("wood", 999);
            Assert.That(econ.Resources.Wood, Is.EqualTo(250));
            econ.ModifyResource("crystal", 99);
            Assert.That(econ.Resources.Get("crystal"), Is.EqualTo(50));

            // Construction timer (<30s completes immediately, >=30s completes once elapsed)
            econ.Resources.Set("gold", 5000);
            econ.Resources.Set("wood", 200);
            econ.Resources.Set("stone", 200);
            Assert.That(econ.StartConstruction("sanctuary", 1000, 120), Is.True);
            Assert.That(econ.FindBuilding("sanctuary")!.Level, Is.EqualTo(0));
            Assert.That(econ.CompleteConstructionIfReady("sanctuary", 1050), Is.False);
            Assert.That(econ.CompleteConstructionIfReady("sanctuary", 1120), Is.True);
            Assert.That(econ.FindBuilding("sanctuary")!.Level, Is.EqualTo(1));

            // Pause toggle skips upkeep & arrears preserves MaxLevel and recovers when funds return
            var cab = econ.FindBuilding("cabin")!;
            cab.Level = 4;
            cab.MaxLevel = 4;
            Assert.That(econ.GetBuildingUpkeep("cabin", 4).IsFree, Is.False);
            Assert.That(econ.ToggleBuildingPause("cabin"), Is.True);
            Assert.That(econ.ProcessUpkeepTick().PaidBuildings, Is.EqualTo(0));
            Assert.That(econ.ToggleBuildingPause("cabin"), Is.False);

            econ.Resources.Set("food", 0);
            var arrears = econ.ProcessUpkeepTick();
            Assert.That(arrears.ArrearsDowngraded, Is.EqualTo(1));
            Assert.That(cab.Level, Is.EqualTo(3));
            Assert.That(cab.MaxLevel, Is.EqualTo(4));

            cab.IsPaused = false;
            econ.Resources.Set("food", 200);
            var recover = econ.ProcessUpkeepTick();
            Assert.That(recover.RestoredBuildings, Is.EqualTo(1));
            Assert.That(cab.Level, Is.EqualTo(4));
        }

        [Test]
        public void MarketAndInfirmary_BuySellRestockAndHpMpRecoveryWork()
        {
            var econ = new EconomySimulator();
            var squad = new SquadManager(_bundle);
            var market = new MarketService();
            var infirmary = new InfirmaryService();

            var mktBld = econ.FindBuilding("market")!;
            mktBld.Unlocked = true;
            mktBld.Level = 8; // Unlocks buy -10% & sell +15% perks
            econ.Resources.Gold = 10000;

            var stockBefore = market.GetStockInfo("crystal", 8, 1000);
            Assert.That(stockBefore.Current, Is.EqualTo(stockBefore.Max));
            Assert.That(market.TryBuyResource(econ, "crystal", stockBefore.Max, 1000), Is.True);
            Assert.That(market.GetStockInfo("crystal", 8, 1000).IsSoldOut, Is.True);
            Assert.That(market.GetStockInfo("crystal", 8, 1605).Current, Is.EqualTo(stockBefore.Max));
            Assert.That(market.TrySellResource(econ, "crystal", 5, 1605), Is.True);

            var infBld = econ.FindBuilding("infirmary")!;
            infBld.Unlocked = true;
            infBld.Level = 4; // Bed capacity 3, MP tick every 5s
            Assert.That(InfirmaryService.GetBedCapacity(4), Is.EqualTo(3));
            Assert.That(InfirmaryService.GetMpTickPeriodSeconds(4), Is.EqualTo(5));

            var pal = squad.FindHero("hero_paladin")!;
            pal.CurrentHp = 10;
            pal.CurrentMp = 5;
            pal.HasTrauma = true;
            econ.Resources.Ether = 50;

            Assert.That(infirmary.Admit(pal.HeroId, squad, econ), Is.True);
            var tick = infirmary.TickRecovery(100.0, squad, econ);
            Assert.That(tick.HpHealedTotal, Is.GreaterThan(0));
            Assert.That(tick.MpHealedTotal, Is.GreaterThan(0));
            Assert.That(pal.HasTrauma, Is.False);
            Assert.That(infirmary.AdmittedHeroIds.Count, Is.EqualTo(0));
        }

        [Test]
        public void TavernService_6GradeRecruitmentAndHeroExpPromoAwakeningWork()
        {
            var econ = new EconomySimulator();
            var squad = new SquadManager(_bundle);
            var tavern = new TavernService();
            econ.Resources.Gold = 50000;
            econ.Resources.Ether = 100;
            econ.FindBuilding("tavern")!.Level = 10;

            Assert.That(tavern.RefreshPool(econ, squad, _bundle, new SeededRandomProvider(5), 1000, freeRefresh: true, forcedMinGrade: "legend"), Is.True);
            Assert.That(tavern.Candidates.Count, Is.EqualTo(6));
            var cand = tavern.Candidates[0];
            Assert.That(cand.Grade, Is.EqualTo("legend"));
            Assert.That(cand.HireCostGold, Is.EqualTo(20000));

            var hired = tavern.TryHireCandidate(cand.CandidateId, econ, squad, _bundle);
            Assert.That(hired, Is.Not.Null);
            Assert.That(hired!.Grade, Is.EqualTo("legend"));

            int gained = squad.GrantHeroExp(hired.HeroId, 10000); // Level up past 10
            Assert.That(gained, Is.GreaterThanOrEqualTo(10));

            // Promote with stat specialization (+30% ATK)
            var nextPromos = _bundle.Classes[hired.ClassId].Promotions;
            if (nextPromos.Count > 0)
            {
                string t1Id = nextPromos[0];
                Assert.That(squad.TryPromoteHeroWithSpecialization(hired.HeroId, t1Id, "atk", econ), Is.True);
                var t2Promos = _bundle.Classes[t1Id].Promotions;
                if (t2Promos.Count > 0)
                {
                    Assert.That(squad.TryPromoteHeroWithSpecialization(hired.HeroId, t2Promos[0], "atk", econ), Is.True);
                    int beforeAtk = squad.GetComputedStats(hired.HeroId).Atk;
                    Assert.That(squad.TryAwakenHero(hired.HeroId, econ), Is.True);
                    int afterAtk = squad.GetComputedStats(hired.HeroId).Atk;
                    Assert.That(afterAtk, Is.GreaterThan(beforeAtk));
                }
            }
        }

        [Test]
        public void DeathDoor_3TurnSurvivalWithHealVsPermanentDeathBurialAndMementoRecovery()
        {
            // Part A: Rescue hero from Death's Door via Heal
            var squadA = new SquadManager(_bundle);
            var graveyardA = new GraveyardManager(_bundle);
            var healer = CombatUnitState.FromClassDef(_bundle.Classes["war_priest"], "hero_acolyte", positionOverride: PositionSlot.Back);
            healer.BaseSpd = 40;
            var fallen = CombatUnitState.FromClassDef(_bundle.Classes["paladin"], "hero_paladin", positionOverride: PositionSlot.Front);
            fallen.BaseSpd = 10;
            fallen.MaxHp = 500;
            fallen.CurrentHp = 0;
            fallen.DeathCountdown = 2;
            fallen.WasInDeathsDoor = true;
            fallen.IsDead = true;

            var weakMob = CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_stalker"], "mob_1", PositionSlot.Front);
            weakMob.BaseSpd = 5;

            var simA = new CombatSimulator(new ComboResolver(_bundle.Combos), new FeverSystem(_bundle.FeverConfig), new SmartBattleAI(), new CombatConfig(), new SeededRandomProvider(11));
            simA.StartBattle(new List<CombatUnitState> { healer, fallen }, new List<CombatUnitState> { weakMob });
            var healSkill = healer.Skills.First(s => s.EffectType == SkillEffectType.Heal);
            Assert.That(simA.ExecuteHeroAction(healer, healSkill, 0), Is.True);
            Assert.That(fallen.IsAlive, Is.True);
            Assert.That(fallen.DeathCountdown, Is.Null);

            var repA = DeathDoorResolutionService.ResolvePostBattle(new List<CombatUnitState> { fallen }, 3, squadA, graveyardA, new SeededRandomProvider(1));
            Assert.That(repA.TraumatizedHeroIds, Contains.Item("hero_paladin"));

            // Part B: Permanent Death -> Burial + 1 Memento recovered + rest lost
            var squadB = new SquadManager(_bundle);
            var graveyardB = new GraveyardManager(_bundle);
            var pal = squadB.FindHero("hero_paladin")!;
            squadB.AutoEquipHero(pal.HeroId);
            string eqW = pal.EquippedWeaponId;
            string eqA = pal.EquippedArmorId;
            string eqC = pal.EquippedAccessoryId;
            Assert.That(string.IsNullOrEmpty(eqW) || string.IsNullOrEmpty(eqA) || string.IsNullOrEmpty(eqC), Is.False);

            var deadUnit = CombatUnitState.FromClassDef(_bundle.Classes["paladin"], pal.HeroId, positionOverride: PositionSlot.Front);
            deadUnit.IsPermanentlyDead = true;
            deadUnit.CurrentHp = 0;

            var repB = DeathDoorResolutionService.ResolvePostBattle(new List<CombatUnitState> { deadUnit }, 4, squadB, graveyardB, new SeededRandomProvider(7));
            Assert.That(repB.Burials.Count, Is.EqualTo(1));
            Assert.That(squadB.FindHero(pal.HeroId), Is.Null);
            Assert.That(repB.Burials[0].RecoveredMemento, Is.Not.Null);
            Assert.That(repB.Burials[0].RecoveredMemento!.IsMemento, Is.True);
            Assert.That(repB.Burials[0].LostItemIds.Count, Is.EqualTo(2));
        }

        [Test]
        public void Graveyard_Lock3ProtectionPreventsEvictionAndEnforces1HourOfferingCooldown()
        {
            var graveyard = new GraveyardManager(_bundle);
            var squad = new SquadManager(_bundle);
            var econ = new EconomySimulator();
            econ.Resources.Ether = 500;
            var rng = new SeededRandomProvider(3);

            // Starter graveyard has 3 memorials; lock all 3 (max=3)
            Assert.That(graveyard.Memorials.Count, Is.EqualTo(3));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(graveyard.ToggleMemorialLock(graveyard.Memorials[i].MemorialId), Is.True);
            }
            string lockedFirstId = graveyard.Memorials[2].MemorialId;

            // 1-hour offering cooldown enforced when nowUnix > 0
            Assert.That(graveyard.TryOfferEtherForBlessing(graveyard.Memorials[0].MemorialId, econ, nowUnix: 10000), Is.True);
            Assert.That(graveyard.TryOfferEtherForBlessing(graveyard.Memorials[1].MemorialId, econ, nowUnix: 11000), Is.False);
            Assert.That(graveyard.TryOfferEtherForBlessing(graveyard.Memorials[1].MemorialId, econ, nowUnix: 13605), Is.True);

            // Add 4 unlocked burials (3+4=7 > MaxMemorials=5) -> oldest unlocked evicted, locked stays intact!
            for (int k = 0; k < 4; k++)
            {
                var dummy = new RosterHeroState { HeroId = $"dead_{k}", Name = $"전사자_{k}", ClassId = "squire", Level = 3 };
                squad.Roster.Add(dummy);
                graveyard.BuryFallenHero(dummy, 2, squad, rng);
            }
            Assert.That(graveyard.Memorials.Count, Is.EqualTo(5));
            Assert.That(graveyard.FindMemorial(lockedFirstId), Is.Not.Null);
        }

        [Test]
        public void GrimoireEngine_MasteryRates99CapSkillEnhanceAndMonsterExtractionWork()
        {
            var squad = new SquadManager(_bundle);
            var econ = new EconomySimulator();
            econ.Resources.Gold = 5000;
            econ.Resources.Ether = 500;
            var alchemy = econ.FindBuilding("alchemy")!;
            alchemy.Unlocked = true;
            alchemy.Level = 5;

            var hero = squad.FindHero("hero_paladin")!;
            // Fill 6 mastered skills to verify 99% cap guard
            for (int i = 0; i < 6; i++) hero.LearnedSkillBookIds.Add($"filler_book_{i}");

            var rareBook = new SkillBookDef { Id = "test_rare_book", Name = "희귀 마도서", Rarity = "rare", Skill = SkillDef.CreateBasicAttack() };
            Assert.That(GrimoireEngine.StudySkillBook(hero, rareBook).CurrentMastery, Is.EqualTo(34));
            Assert.That(GrimoireEngine.StudySkillBook(hero, rareBook).CurrentMastery, Is.EqualTo(68));
            var capped = GrimoireEngine.StudySkillBook(hero, rareBook);
            Assert.That(capped.Status, Is.EqualTo(GrimoireStudyStatus.MasteryCappedAt99));
            Assert.That(capped.CurrentMastery, Is.EqualTo(99));

            Assert.That(GrimoireEngine.ForgetLearnedSkill(hero, "filler_book_0"), Is.True);
            var completed = GrimoireEngine.StudySkillBook(hero, rareBook);
            Assert.That(completed.Status, Is.EqualTo(GrimoireStudyStatus.Completed));
            Assert.That(completed.CurrentMastery, Is.EqualTo(100));

            var enh = GrimoireEngine.TryEnhanceLearnedSkill(hero, rareBook.Id, econ, new SeededRandomProvider(1), forcedOutcome: "success");
            Assert.That(enh.Success, Is.True);
            Assert.That(enh.NewLevel, Is.EqualTo(2));

            // Monster signature extraction at 50% power
            var mon = _bundle.Monsters["monster_dread_knight"];
            double origPow = mon.Skills[mon.Skills.Count - 1].Power;
            var extracted = GrimoireEngine.ExtractMonsterSignatureBook(mon, 3);
            Assert.That(extracted.Id, Does.StartWith("book_monster_"));
            Assert.That(extracted.Skill.Power, Is.EqualTo(System.Math.Max(0.25, System.Math.Round(origPow * 0.50, 2))));
        }

        [Test]
        public void GrimoireEngine_CraftFromRecipesSpends28ResourcesAndGrantsBook()
        {
            var squad = new SquadManager(_bundle);
            var econ = new EconomySimulator();
            var alchemy = econ.FindBuilding("alchemy")!;
            alchemy.Unlocked = true;
            alchemy.Level = 10;

            var recipe = _bundle.SkillRecipes[0];
            foreach (var kv in recipe.Cost)
            {
                econ.Resources.Set(kv.Key, kv.Value + 50);
            }

            int beforeBooks = squad.OwnedSkillBookIds.Count;
            var crafted = GrimoireEngine.TryCraftFromRecipe(recipe.Id, _bundle, econ, squad, new SeededRandomProvider(9), forcedSuccess: true);
            Assert.That(crafted, Is.Not.Null);
            Assert.That(squad.OwnedSkillBookIds.Count, Is.EqualTo(beforeBooks + 1));
            foreach (var kv in recipe.Cost)
            {
                Assert.That(econ.Resources.Get(kv.Key), Is.EqualTo(50));
            }
        }
    }
}
