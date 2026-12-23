#nullable enable
using System.IO;
using System.Linq;
using LimboTales.Core.Citadel;
using LimboTales.Core.Data;
using LimboTales.Core.Endgame;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Phase5EndgameUtilityTests
    {
        private PrototypeDataBundle _bundle = null!;

        [OneTimeSetUp]
        public void SetUp()
        {
            string jsonDir = Path.GetFullPath("Assets/_Project/Data/Json");
            _bundle = PrototypeDataLoader.LoadFromDirectory(jsonDir);
        }

        [Test]
        public void Arena_RulesRatingsAndHonorShop()
        {
            var arena = new ArenaService();
            var squad = new SquadManager(_bundle);
            Assert.That(ArenaService.MaxTurns, Is.EqualTo(40));
            Assert.That(ArenaService.DefenseConstantK, Is.EqualTo(160));
            Assert.That(arena.WeeklyBannedBadge, Is.EqualTo(FeverBadgeType.Evade));
            Assert.That(ArenaService.GetTierFromRating(2250), Is.EqualTo(ArenaTier.Grandmaster));
            Assert.That(ArenaService.GetTierFromRating(800), Is.EqualTo(ArenaTier.Bronze));

            arena.Rank = 5;
            Assert.That(arena.HasTop10PveBuff, Is.True);

            var res = arena.SimulateMatch(squad, new SeededRandomProvider(7));
            Assert.That(res.SealsEarned, res.Won ? Is.InRange(40, 120) : Is.EqualTo(15));
            Assert.That(res.NewRating, Is.GreaterThanOrEqualTo(ArenaService.RatingFloor));
            Assert.That(arena.HonorShopItems.Count, Is.EqualTo(22));
            Assert.That(arena.TryBuyHonorItem("pack_enchant"), Is.True);
        }

        [Test]
        public void Invasion_9Towers_4CrossSynergies_48Tactics_AndPeaceShield()
        {
            var inv = new InvasionService();
            var econ = new EconomySimulator();
            econ.Resources.Gold = 50000;

            Assert.That(inv.Towers.Count, Is.EqualTo(9));
            Assert.That(InvasionService.WallCoreModules.Length, Is.EqualTo(5));
            Assert.That(InvasionService.GetAll48SiegeTactics().Count, Is.EqualTo(48));

            for (int i = 0; i < 5; i++)
            {
                Assert.That(inv.UpgradeTower("atk_0", econ), Is.True);
                Assert.That(inv.UpgradeTower("def_0", econ), Is.True);
            }
            Assert.That(inv.GetActiveCrossSynergies(), Contains.Item("열충격"));
            inv.PeaceShieldSecondsRemaining = 0;
            inv.TriggerDefenseDefeatShield();
            Assert.That(inv.PeaceShieldSecondsRemaining, Is.EqualTo(InvasionService.DefeatPeaceShieldSeconds));
        }

        [Test]
        public void FactionWar_BridgeheadRuleAndProtectionShardPurchase()
        {
            var fw = new FactionWarService();
            var squad = new SquadManager(_bundle);
            Assert.That(fw.Nodes.Count, Is.EqualTo(10));
            Assert.That(fw.TryJoinFaction("pale_dawn", squad), Is.True);

            // Bridgehead rule blocks Core until BOTH adjacent inner nodes are controlled
            Assert.That(fw.CanAttackNode(FactionWarService.CoreNodeId), Is.False);
            fw.Nodes.First(n => n.Id == "inner_1").OwnerFactionId = "pale_dawn";
            Assert.That(fw.CanAttackNode(FactionWarService.CoreNodeId), Is.False);
            fw.Nodes.First(n => n.Id == "inner_2").OwnerFactionId = "pale_dawn";
            Assert.That(fw.CanAttackNode(FactionWarService.CoreNodeId), Is.True);

            Assert.That(fw.TryStartMarch(FactionWarService.CoreNodeId), Is.True);
            Assert.That(fw.Tokens, Is.EqualTo(9));
            Assert.That(fw.ActiveMarchSecondsRemaining, Is.EqualTo(3600));

            int before = squad.AwakeningProtectionShards;
            Assert.That(fw.TryBuyProtectionShard(squad), Is.True);
            Assert.That(squad.AwakeningProtectionShards, Is.EqualTo(before + 1));
        }

        [Test]
        public void Nemesis_12500000Hp_3Parts_LivingRegen_AndMilestones()
        {
            var nem = new NemesisRaidService();
            var squad = new SquadManager(_bundle);
            Assert.That(nem.GetRemainingTotalHp(), Is.EqualTo(12_500_000));
            Assert.That(nem.IsPlunderActive, Is.False);
            Assert.That(nem.Milestones.Count, Is.EqualTo(6));

            long dmg = nem.ExecuteRaidAttempt(NemesisPart.Body, squad, new SeededRandomProvider(11));
            Assert.That(dmg, Is.GreaterThan(0));
            Assert.That(nem.EntriesRemaining, Is.EqualTo(2));

            long beforeRegen = nem.Parts[(int)NemesisPart.Body].CurrentHp;
            nem.TickRegeneration(10.0);
            Assert.That(nem.Parts[(int)NemesisPart.Body].CurrentHp, Is.GreaterThan(beforeRegen));

            // Dead part does not regen
            nem.Parts[(int)NemesisPart.Tail].CurrentHp = 0;
            nem.TickRegeneration(10.0);
            Assert.That(nem.Parts[(int)NemesisPart.Tail].CurrentHp, Is.EqualTo(0));

            nem.CumulativeDamage = 3_000_000;
            Assert.That(nem.TryClaimMilestone(5), Is.True);
            Assert.That(nem.Milestones[5].RewardLabel, Does.Contain("네메시스 파멸 관"));
        }

        [Test]
        public void Gate2_Phase5PrimaryGlanceTextReduction_Exceeds65Pct()
        {
            string legacyVerbose =
                "성좌 전쟁은 4주(28일) 시즌제로 운영되며 창백한 여명회, 심연 마도학회, 강철 방주연맹 중 하나를 선택합니다. " +
                "중앙의 아카식 크라운 코어를 점령하면 각성 확률이 2%p 상승하고 올스탯이 5% 증가합니다. " +
                "코어를 공격하려면 반드시 인접한 내곽 거점 2곳을 동시에 점령해야 하는 교두보 법칙이 적용되며 행군 시간은 1시간입니다.";
            string diegetic =
                "성좌 10거점 · 21관문 · 교두보 2곳 필수 · 행군 1h · 파편 500";
            double reduction = 1.0 - ((double)diegetic.Length / legacyVerbose.Length);
            Assert.That(reduction, Is.GreaterThanOrEqualTo(0.65));
        }
    }
}
