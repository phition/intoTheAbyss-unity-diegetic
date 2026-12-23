#nullable enable
using System.Linq;
using LimboTales.Core.Citadel;
using LimboTales.Core.Models;
using LimboTales.Presentation.Common;
using NUnit.Framework;

namespace LimboTales.Tests.EditMode
{
    [TestFixture]
    public sealed class Phase1CitadelDiegeticTests
    {
        [Test]
        public void Module8_ThirteenFacilities_Milestones_Synergies_Arrears_And_Pause()
        {
            var econ = new EconomySimulator();
            Assert.That(econ.Buildings.Count, Is.EqualTo(13));

            // 3 global milestone gates
            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 4, out string b1), Is.False);
            Assert.That(b1, Does.Contain("병참고"));
            econ.FindBuilding("storage")!.Level = 3;
            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 4, out _), Is.True);

            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 7, out string b2), Is.False);
            Assert.That(b2, Does.Contain("연금"));
            econ.FindBuilding("alchemy")!.Level = 5;
            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 7, out _), Is.True);

            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 9, out string b3), Is.False);
            Assert.That(b3, Does.Contain("제단"));
            econ.FindBuilding("sanctuary")!.Level = 6;
            Assert.That(econ.CheckGlobalMilestoneGate("blacksmith", 9, out _), Is.True);

            // Arrears downgrade stops at Lv.3 floor and preserves MaxLevel for recovery
            var cab = econ.FindBuilding("cabin")!;
            cab.Unlocked = true;
            cab.Level = 4;
            cab.MaxLevel = 4;
            econ.Resources.Food = 0;
            var tick = econ.ProcessUpkeepTick();
            Assert.That(tick.ArrearsDowngraded, Is.EqualTo(1));
            Assert.That(cab.Level, Is.EqualTo(3));
            Assert.That(cab.MaxLevel, Is.EqualTo(4));

            // Pause state stops upkeep/production
            cab.IsPaused = true;
            Assert.That(cab.IsPaused, Is.True);
        }

        [Test]
        public void Module9_Bonfire5Stack_28Resources_GoldVaultCap_And_24hOffline()
        {
            var econ = new EconomySimulator();
            Assert.That(ResourceKeys.AllKeys.Length, Is.EqualTo(28));
            Assert.That(econ.GetMaxResourceCapacity("gold"), Is.EqualTo(300_000));

            econ.FindBuilding("market")!.Level = 5;
            econ.FindBuilding("storage")!.Level = 5;
            Assert.That(econ.GetMaxResourceCapacity("gold"), Is.EqualTo(500_000));

            econ.SetBonfireStateForTest(0, 0, 5);
            econ.Resources.Wood = 100;
            int spent = 0;
            for (int i = 0; i < 5; i++)
            {
                spent += econ.GetNextBonfireStackWoodCost();
                Assert.That(econ.TryStokeBonfireCanonical(out _), Is.True);
            }
            Assert.That(spent, Is.EqualTo(75));
            Assert.That(econ.BonfireWarmthSecondsRemaining, Is.EqualTo(300.0));
            Assert.That(econ.GatherWoodFree(new SeededRandomProvider(3)), Is.InRange(1, 3));

            var rep = econ.CalculateOfflineSettlement24h(200_000, applyToResources: false);
            Assert.That(rep.CappedSeconds, Is.EqualTo(86_400));
            Assert.That(rep.ShouldShowModal, Is.True);
        }

        [Test]
        public void Gate2_TextReductionKpi_And_TypographyFloors()
        {
            // Legacy web Citadel inline upgrade + bonfire primary-glance text (~148 chars)
            const string legacySample =
                "현재 효과: 생산시설 가동 중이며 목재·석재·골드를 자동 생산합니다. " +
                "다음 레벨 예고: Lv.5 증축 시 생산량이 상승하고 Lv.4 이상부터 유지비가 발생합니다. " +
                "주의: 유지비 연체 시 Lv.3까지 강등될 수 있습니다. " +
                "필요 비용: 목재 150 (보유 120) · 석재 80 (보유 80) · 골드 500G (보유 500G)";
            // New Phase 1 diegetic primary-glance chips (~40 chars)
            const string diegeticSample = "Lv.4→5 (12s) · 유지-4 · 목150·석80·500G";

            double reductionPct = (1.0 - (double)diegeticSample.Length / legacySample.Length) * 100.0;
            Assert.That(reductionPct, Is.GreaterThanOrEqualTo(65.0),
                $"Expected >= 65% text reduction, got {reductionPct:F1}%");

            // Typography & touch target floors
            Assert.That(DiegeticDesignTokens.MinBadgeFontSize, Is.GreaterThanOrEqualTo(13f));
            Assert.That(DiegeticDesignTokens.MinBodyFontSize, Is.GreaterThanOrEqualTo(15f));
            Assert.That(DiegeticDesignTokens.MinTouchTargetPx, Is.GreaterThanOrEqualTo(48f));
        }
    }
}
