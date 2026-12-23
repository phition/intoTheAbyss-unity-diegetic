#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Citadel
{
    public sealed class InfirmaryRecoveryReport
    {
        public int HpHealedTotal { get; set; }
        public int MpHealedTotal { get; set; }
        public int EtherSpent { get; set; }
        public int DischargedFullyRecovered { get; set; }
    }

    /// <summary>
    /// Citadel Field Infirmary bed management, HP/MP ticks, and post-Death's Door trauma clearance.
    /// </summary>
    public sealed class InfirmaryService
    {
        private static readonly int[] BedCapacities = { 0, 2, 2, 3, 3, 4, 5, 6, 6, 7, 7 };
        private static readonly int[] MpPeriodSeconds = { 0, 0, 0, 0, 5, 4, 4, 3, 2, 2, 1 };

        public List<string> AdmittedHeroIds { get; } = new List<string>();
        private double _hpAccumSeconds;
        private double _mpAccumSeconds;

        public static int GetBedCapacity(int infirmaryLevel)
        {
            return BedCapacities[Math.Clamp(infirmaryLevel, 0, 10)];
        }

        public static int GetMpTickPeriodSeconds(int infirmaryLevel)
        {
            return MpPeriodSeconds[Math.Clamp(infirmaryLevel, 0, 10)];
        }

        public static int GetMpHealPerTick(int infirmaryLevel) => infirmaryLevel >= 4 ? 4 : 0;

        public bool Admit(string heroId, SquadManager squad, EconomySimulator econ)
        {
            if (string.IsNullOrEmpty(heroId) || squad == null || econ == null) return false;
            var inf = econ.FindBuilding("infirmary");
            int infLv = (inf != null && !inf.IsPaused) ? inf.Level : 0;
            if (infLv <= 0 || AdmittedHeroIds.Count >= GetBedCapacity(infLv)) return false;
            if (AdmittedHeroIds.Contains(heroId)) return false;

            var hero = squad.FindHero(heroId);
            if (hero == null || hero.IsPermanentlyDead) return false;

            var stats = squad.ComputeHeroStats(hero);
            int curHp = hero.CurrentHp < 0 ? stats.Hp : hero.CurrentHp;
            int curMp = hero.CurrentMp < 0 ? stats.Mp : hero.CurrentMp;
            bool needsCare = curHp < stats.Hp || (infLv >= 4 && curMp < stats.Mp) || hero.HasTrauma;
            if (!needsCare) return false;

            if (hero.CurrentHp < 0) hero.CurrentHp = stats.Hp;
            if (hero.CurrentMp < 0) hero.CurrentMp = stats.Mp;
            AdmittedHeroIds.Add(heroId);
            return true;
        }

        public bool Discharge(string heroId)
        {
            return AdmittedHeroIds.Remove(heroId);
        }

        public InfirmaryRecoveryReport TickRecovery(double elapsedSeconds, SquadManager squad, EconomySimulator econ)
        {
            var report = new InfirmaryRecoveryReport();
            if (elapsedSeconds <= 0 || squad == null || econ == null || AdmittedHeroIds.Count == 0) return report;

            var inf = econ.FindBuilding("infirmary");
            int infLv = (inf != null && !inf.IsPaused) ? inf.Level : 0;
            if (infLv <= 0) return report;

            _hpAccumSeconds += elapsedSeconds;
            int hpTicks = (int)Math.Floor(_hpAccumSeconds / 2.0);
            _hpAccumSeconds -= hpTicks * 2.0;

            int mpPeriod = GetMpTickPeriodSeconds(infLv);
            int mpTicks = 0;
            if (mpPeriod > 0)
            {
                _mpAccumSeconds += elapsedSeconds;
                mpTicks = (int)Math.Floor(_mpAccumSeconds / mpPeriod);
                _mpAccumSeconds -= mpTicks * mpPeriod;
            }

            int mpPerTick = GetMpHealPerTick(infLv);

            for (int i = AdmittedHeroIds.Count - 1; i >= 0; i--)
            {
                var hero = squad.FindHero(AdmittedHeroIds[i]);
                if (hero == null || hero.IsPermanentlyDead)
                {
                    AdmittedHeroIds.RemoveAt(i);
                    continue;
                }

                var stats = squad.ComputeHeroStats(hero);
                if (hero.CurrentHp < 0) hero.CurrentHp = stats.Hp;
                if (hero.CurrentMp < 0) hero.CurrentMp = stats.Mp;

                if (hpTicks > 0 && hero.CurrentHp < stats.Hp)
                {
                    int gain = Math.Max(1, (int)Math.Ceiling(stats.Hp * 0.05)) * hpTicks;
                    int nextHp = Math.Min(stats.Hp, hero.CurrentHp + gain);
                    report.HpHealedTotal += nextHp - hero.CurrentHp;
                    hero.CurrentHp = nextHp;
                }

                if (mpTicks > 0 && mpPerTick > 0 && hero.CurrentMp < stats.Mp)
                {
                    for (int t = 0; t < mpTicks && hero.CurrentMp < stats.Mp && econ.Resources.Ether >= 1; t++)
                    {
                        econ.Resources.Ether -= 1;
                        report.EtherSpent++;
                        int nextMp = Math.Min(stats.Mp, hero.CurrentMp + mpPerTick);
                        report.MpHealedTotal += nextMp - hero.CurrentMp;
                        hero.CurrentMp = nextMp;
                    }
                }

                if (hero.CurrentHp >= stats.Hp)
                {
                    hero.HasTrauma = false;
                    if (infLv < 4 || hero.CurrentMp >= stats.Mp)
                    {
                        AdmittedHeroIds.RemoveAt(i);
                        report.DischargedFullyRecovered++;
                    }
                }
            }

            return report;
        }
    }
}
