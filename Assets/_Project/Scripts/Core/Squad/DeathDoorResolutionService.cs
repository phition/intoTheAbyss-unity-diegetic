#nullable enable
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Exploration;
using LimboTales.Core.Models;

namespace LimboTales.Core.Squad
{
    public sealed class PostBattleCasualtyReport
    {
        public List<BurialResult> Burials { get; } = new List<BurialResult>();
        public List<string> TraumatizedHeroIds { get; } = new List<string>();
        public List<string> SurvivedHeroIds { get; } = new List<string>();
        public List<string> RecoveredMementoNames { get; } = new List<string>();
        public int TraumaBondDropCount { get; set; }
    }

    /// <summary>
    /// Synchronizes post-battle Death's Door outcomes back to Squad roster, BondManager (-30% trauma), and Cemetery (1 memento).
    /// </summary>
    public static class DeathDoorResolutionService
    {
        public static PostBattleCasualtyReport ResolvePostBattle(
            IReadOnlyList<CombatUnitState> battleHeroes,
            int floor,
            SquadManager squad,
            GraveyardManager graveyard,
            IRandomProvider rng)
        {
            return ResolvePostBattle(battleHeroes, floor, squad, graveyard, rng, null);
        }

        public static PostBattleCasualtyReport ResolvePostBattle(
            IReadOnlyList<CombatUnitState> battleHeroes,
            int floor,
            SquadManager squad,
            GraveyardManager graveyard,
            IRandomProvider rng,
            BondManager? bonds)
        {
            var report = new PostBattleCasualtyReport();
            if (battleHeroes == null || squad == null || graveyard == null) return report;

            for (int i = 0; i < battleHeroes.Count; i++)
            {
                var unit = battleHeroes[i];
                var rosterHero = squad.FindHero(unit.Id);
                if (rosterHero == null) continue;

                if (unit.IsPermanentlyDead || (!unit.IsInDeathsDoor && unit.CurrentHp <= 0))
                {
                    var burial = graveyard.BuryFallenHero(rosterHero, floor, squad, rng);
                    report.Burials.Add(burial);
                    if (burial.RecoveredMemento != null)
                    {
                        report.RecoveredMementoNames.Add(burial.RecoveredMemento.Name);
                    }
                }
                else
                {
                    // Surviving Death's Door with remaining countdown revives at 1 HP with trauma
                    bool survivedNearDeath = unit.IsInDeathsDoor || unit.WasInDeathsDoor;
                    rosterHero.CurrentHp = unit.IsInDeathsDoor ? 1 : unit.CurrentHp;
                    rosterHero.CurrentMp = unit.CurrentMp;
                    if (survivedNearDeath)
                    {
                        rosterHero.HasTrauma = true;
                        report.TraumatizedHeroIds.Add(rosterHero.HeroId);
                    }
                    report.SurvivedHeroIds.Add(rosterHero.HeroId);
                }
            }

            if (bonds != null && report.TraumatizedHeroIds.Count > 0 && report.SurvivedHeroIds.Count > 1)
            {
                for (int i = 0; i < report.TraumatizedHeroIds.Count; i++)
                {
                    bonds.ApplyNearDeathTraumaBondDrop(report.TraumatizedHeroIds[i], report.SurvivedHeroIds);
                    report.TraumaBondDropCount++;
                }
            }

            return report;
        }
    }
}
