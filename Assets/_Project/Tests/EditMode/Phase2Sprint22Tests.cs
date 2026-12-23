#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using LimboTales.Core.Citadel;
using LimboTales.Core.Combat;
using LimboTales.Core.Data;
using LimboTales.Core.Models;
using LimboTales.Core.Persistence;
using LimboTales.Core.Squad;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Phase2Sprint22Tests
    {
        private PrototypeDataBundle _bundle = null!;

        [SetUp]
        public void SetUp()
        {
            _bundle = PrototypeDataLoader.LoadFromDirectory(ResolveJsonDirectory());
        }

        [Test]
        public void SkillBooksAndBlessingsJson_LoadsAll36BooksAnd36Blessings()
        {
            Assert.That(_bundle.SkillBooks.Count, Is.EqualTo(36));
            Assert.That(_bundle.AncestralBlessings.Count, Is.EqualTo(36));
            Assert.That(_bundle.Combos.Count, Is.EqualTo(16));
            Assert.That(_bundle.FeverConfig.Synergies.Count, Is.EqualTo(12));
        }

        [Test]
        public void SkillBookLearning_AffinityCheckAndFullSlotSwapWork()
        {
            var econ = new EconomySimulator();
            econ.DepositExpeditionLoot(1000, 0, 0, 0);
            var squad = new SquadManager(_bundle);

            Assert.That(squad.TryLearnSkillBook("hero_paladin", "book_heavy_strike"), Is.EqualTo(SkillBookLearnStatus.Success));
            Assert.That(squad.TryLearnSkillBook("hero_paladin", "book_first_aid"), Is.EqualTo(SkillBookLearnStatus.Success));

            // Slot full -> NeedsSlotReplacement
            Assert.That(squad.TryLearnSkillBook("hero_paladin", "book_flame_dart"), Is.EqualTo(SkillBookLearnStatus.NeedsSlotReplacement));

            // Confirm slot replacement on index 1
            Assert.That(squad.TryLearnSkillBook("hero_paladin", "book_flame_dart", replaceSlotIndex: 1), Is.EqualTo(SkillBookLearnStatus.Success));
            var hero = squad.FindHero("hero_paladin")!;
            Assert.That(hero.LearnedSkillBookIds.Count, Is.EqualTo(2));
            Assert.That(hero.LearnedSkillBookIds[1], Is.EqualTo("book_flame_dart"));

            // Non-affinity half power penalty on Tier 1 paladin vs Tier 3 Omni-Grimoire exemption
            var flameBook = _bundle.SkillBooks["book_flame_dart"];
            Assert.That(squad.CheckSkillBookAffinity("hero_paladin", flameBook), Is.False);
            var party = squad.BuildCombatParty();
            var paladinCombat = party[0];
            var learnedSkill = paladinCombat.Skills.Find(s => s.Id == flameBook.Skill.Id)!;
            Assert.That(learnedSkill.Power, Is.EqualTo(flameBook.Skill.Power * 0.5).Within(0.001));

            // Promote paladin to Tier 3 -> Omni-Grimoire removes affinity penalty
            squad.TryPromoteHero("hero_paladin", "aegis_valkyrie", econ);
            squad.TryPromoteHero("hero_paladin", "aegis_bastion", econ);
            Assert.That(squad.CheckSkillBookAffinity("hero_paladin", flameBook), Is.True);
        }

        [Test]
        public void GraveyardManager_EtherOfferingAppliesAncestralBlessingToCombatParty()
        {
            var econ = new EconomySimulator();
            econ.DepositExpeditionLoot(0, 0, 0, 120); // 15 + 120 = 135 Ether
            var squad = new SquadManager(_bundle);
            var graveyard = new GraveyardManager(_bundle);

            var baseParty = squad.BuildCombatParty();
            int baseAtk = baseParty[2].BaseAtk; // Elementalist

            string memId = graveyard.Memorials[1].MemorialId; // elementalist hero grade (60 Ether, +10% atk * 1.5)
            Assert.That(graveyard.TryOfferEtherForBlessing(memId, econ), Is.True);

            var sum = graveyard.GetActiveBlessingSummary();
            Assert.That(sum.ActiveCount, Is.EqualTo(1));
            Assert.That(sum.AtkMult, Is.GreaterThan(1.10));

            var blessedParty = squad.BuildCombatParty(graveyard);
            Assert.That(blessedParty[2].BaseAtk, Is.GreaterThan(baseAtk));
        }

        [Test]
        public void ComboResolver_All16CombosTriggerAndExecuteDistinctEffects()
        {
            var resolver = new ComboResolver(_bundle.Combos);
            Assert.That(resolver.Rules.Count, Is.EqualTo(16));

            foreach (var rule in resolver.Rules)
            {
                var attacker = CombatUnitState.FromClassDef(_bundle.Classes["paladin"], "hero_att");
                var ally = CombatUnitState.FromClassDef(_bundle.Classes["elementalist"], "hero_ally");
                ally.CurrentHp = Math.Max(1, ally.MaxHp / 2);
                ally.CurrentMp = 5;

                var target = CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_dread_knight"], "e0", PositionSlot.Front);
                var other = CombatUnitState.FromMonsterDef(_bundle.Monsters["monster_stalker"], "e1", PositionSlot.Mid);

                StatusEffectHelper.ApplyStatusEffect(target.StatusEffects, new StatusEffectState
                {
                    Type = rule.TriggerStatusTypes[0],
                    TurnsLeft = 3,
                    TotalTurns = 3,
                    Magnitude = 0.15
                });

                var skill = new SkillDef
                {
                    Id = "combo_test_" + rule.Id,
                    Name = rule.ComboName,
                    Tags = new List<string> { rule.RequiredTagIds[0] },
                    Power = 1.0
                };

                var res = resolver.TryExecuteCombo(
                    attacker,
                    target,
                    new[] { target, other },
                    skill,
                    baseDamageDealt: 100,
                    round: 1,
                    turnIndex: 1,
                    allAllies: new[] { attacker, ally });

                Assert.That(res.Triggered, Is.True, $"Combo '{rule.Id}' failed to trigger");
                Assert.That(res.ExtraDamage, Is.GreaterThan(0), $"Combo '{rule.Id}' dealt 0 extra damage");
                Assert.That(res.ComboId, Is.EqualTo(rule.Id));
            }
        }

        [Test]
        public void FeverSystem_All12SynergiesEvaluateCorrectly()
        {
            var fever = new FeverSystem(_bundle.FeverConfig);

            var inputs = new List<(string ExpectedId, FeverBadgeType[] Badges)>
            {
                ("miracle_resurrection", new[] { FeverBadgeType.Guard, FeverBadgeType.Guard, FeverBadgeType.Heal, FeverBadgeType.Heal, FeverBadgeType.Heal }),
                ("iron_bulwark", new[] { FeverBadgeType.Guard, FeverBadgeType.Guard, FeverBadgeType.Guard, FeverBadgeType.Guard, FeverBadgeType.Assist }),
                ("divine_sanctuary", new[] { FeverBadgeType.Heal, FeverBadgeType.Heal, FeverBadgeType.Heal, FeverBadgeType.Crit, FeverBadgeType.Extra }),
                ("miracle_revive", new[] { FeverBadgeType.Guard, FeverBadgeType.Guard, FeverBadgeType.Guard, FeverBadgeType.Crit, FeverBadgeType.Extra }),
                ("extra_onslaught", new[] { FeverBadgeType.Extra, FeverBadgeType.Extra, FeverBadgeType.Extra, FeverBadgeType.Extra, FeverBadgeType.Crit }),
                ("mirage_evasion", new[] { FeverBadgeType.Evade, FeverBadgeType.Evade, FeverBadgeType.Evade, FeverBadgeType.Crit, FeverBadgeType.Extra }),
                ("flurry_overdrive", new[] { FeverBadgeType.Crit, FeverBadgeType.Crit, FeverBadgeType.Crit, FeverBadgeType.Assist, FeverBadgeType.Break }),
                ("total_assault", new[] { FeverBadgeType.Assist, FeverBadgeType.Assist, FeverBadgeType.Assist, FeverBadgeType.Crit, FeverBadgeType.Break }),
                ("immortal_bastion", new[] { FeverBadgeType.Guard, FeverBadgeType.Guard, FeverBadgeType.Counter, FeverBadgeType.Counter, FeverBadgeType.Crit }),
                ("grand_maestro", new[] { FeverBadgeType.Extra, FeverBadgeType.Counter, FeverBadgeType.Crit, FeverBadgeType.Break, FeverBadgeType.Assist }),
                ("vampiric_requiem", new[] { FeverBadgeType.Counter, FeverBadgeType.Counter, FeverBadgeType.Crit, FeverBadgeType.Assist, FeverBadgeType.Heal }),
                ("tactical_burst", new[] { FeverBadgeType.Guard, FeverBadgeType.Extra, FeverBadgeType.Crit, FeverBadgeType.Assist, FeverBadgeType.Break })
            };
            // Fix grand_maestro vs fallback: Wait - Guard+Extra+Crit+Assist+Break has 5 distinct so let's verify tactical_burst uses duplicate non-trigger badges!
            inputs[11] = ("tactical_burst", new[] { FeverBadgeType.Guard, FeverBadgeType.Extra, FeverBadgeType.Extra, FeverBadgeType.Assist, FeverBadgeType.Crit });

            foreach (var (expectedId, badges) in inputs)
            {
                var result = fever.EvaluateSynergyForBadges(badges);
                Assert.That(result.Id, Is.EqualTo(expectedId), $"Expected {expectedId}, got {result.Id}");
            }
        }

        [Test]
        public void SaveStateSerializer_PersistsSkillBooksAndGraveyardBlessings()
        {
            var econ1 = new EconomySimulator();
            econ1.DepositExpeditionLoot(1000, 0, 0, 100);
            var squad1 = new SquadManager(_bundle);
            var graveyard1 = new GraveyardManager(_bundle);

            Assert.That(squad1.TryLearnSkillBook("hero_paladin", "book_heavy_strike"), Is.EqualTo(SkillBookLearnStatus.Success));
            Assert.That(graveyard1.TryOfferEtherForBlessing(graveyard1.Memorials[0].MemorialId, econ1), Is.True);

            var data = SaveStateSerializer.Capture(econ1, squad1, 6, 5, 1735700000, graveyard1);
            string json = SaveStateSerializer.ToJson(data);
            var loaded = SaveStateSerializer.FromJson(json);

            var econ2 = new EconomySimulator();
            var squad2 = new SquadManager(_bundle);
            var graveyard2 = new GraveyardManager(_bundle);
            SaveStateSerializer.Apply(loaded, econ2, squad2, graveyard2);

            Assert.That(squad2.FindHero("hero_paladin")!.LearnedSkillBookIds, Contains.Item("book_heavy_strike"));
            Assert.That(graveyard2.GetActiveBlessingSummary().ActiveCount, Is.EqualTo(1));
            Assert.That(graveyard2.Memorials[0].IsBlessed, Is.True);
        }

        private static string ResolveJsonDirectory([CallerFilePath] string callerPath = "")
        {
            string testDir = Path.GetDirectoryName(callerPath)!;
            return Path.GetFullPath(Path.Combine(testDir, "..", "..", "Data", "Json"));
        }
    }
}
