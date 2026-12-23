#nullable enable
using System;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Exploration
{
    public sealed class EmergencyTransportState
    {
        public string LeaveHeroId { get; set; } = string.Empty;
        public string JoinHeroId { get; set; } = string.Empty;
        public int TurnsRemaining { get; set; }
        public bool IsActive => TurnsRemaining > 0 && !string.IsNullOrEmpty(LeaveHeroId) && !string.IsNullOrEmpty(JoinHeroId);
    }

    /// <summary>
    /// Turn-based emergency extraction & bench reinforcement via Rift Anchor / Enhanced Rift Anchor.
    /// </summary>
    public sealed class EmergencyTransportService
    {
        public EmergencyTransportState Current { get; } = new EmergencyTransportState();

        public bool StartTransport(string leaveHeroId, string joinHeroId, BagInventory bag, SquadManager squad)
        {
            if (Current.IsActive || bag == null || squad == null) return false;
            var leaveHero = squad.FindHero(leaveHeroId);
            var joinHero = squad.FindHero(joinHeroId);
            if (leaveHero == null || joinHero == null) return false;
            if (leaveHero.PartySlotIndex < 0 || joinHero.PartySlotIndex >= 0 || joinHero.IsPermanentlyDead) return false;

            int delayTurns;
            if (bag.TryConsume("enhanced_rift_anchor", 1))
            {
                delayTurns = 1;
            }
            else if (bag.TryConsume("rift_anchor", 1))
            {
                delayTurns = 3;
            }
            else
            {
                return false;
            }

            Current.LeaveHeroId = leaveHeroId;
            Current.JoinHeroId = joinHeroId;
            Current.TurnsRemaining = delayTurns;
            return true;
        }

        /// <summary>
        /// Canonical transport timing:
        /// - Chrono Compass relic: 0T immediate swap
        /// - Enhanced Rift Anchor: 2T (-1T with Compass catalyst = 1T)
        /// - Rift Anchor: 3T (-1T with Compass catalyst = 2T)
        /// </summary>
        public bool StartTransportCanonical(
            string leaveHeroId,
            string joinHeroId,
            BagInventory bag,
            SquadManager squad,
            bool hasCompassCatalyst,
            bool hasChronoCompass,
            out int delayTurns)
        {
            delayTurns = 0;
            if (Current.IsActive || bag == null || squad == null) return false;
            var leaveHero = squad.FindHero(leaveHeroId);
            var joinHero = squad.FindHero(joinHeroId);
            if (leaveHero == null || joinHero == null) return false;
            if (leaveHero.PartySlotIndex < 0 || joinHero.PartySlotIndex >= 0 || joinHero.IsPermanentlyDead) return false;

            if (hasChronoCompass)
            {
                delayTurns = 0;
                int slot = leaveHero.PartySlotIndex;
                leaveHero.PartySlotIndex = -1;
                joinHero.PartySlotIndex = slot;
                joinHero.Position = leaveHero.Position;
                return true;
            }

            if (bag.TryConsume(SupplyItemId.EnhancedRiftAnchor, 1))
            {
                delayTurns = hasCompassCatalyst ? 1 : 2;
            }
            else if (bag.TryConsume(SupplyItemId.RiftAnchor, 1))
            {
                delayTurns = hasCompassCatalyst ? 2 : 3;
            }
            else
            {
                return false;
            }

            Current.LeaveHeroId = leaveHeroId;
            Current.JoinHeroId = joinHeroId;
            Current.TurnsRemaining = delayTurns;
            return true;
        }

        public bool TickStep(SquadManager squad)
        {
            if (!Current.IsActive || squad == null) return false;
            Current.TurnsRemaining--;
            if (Current.TurnsRemaining > 0) return false;

            var leaveHero = squad.FindHero(Current.LeaveHeroId);
            var joinHero = squad.FindHero(Current.JoinHeroId);
            Current.LeaveHeroId = string.Empty;
            Current.JoinHeroId = string.Empty;
            Current.TurnsRemaining = 0;

            if (leaveHero == null || joinHero == null || leaveHero.PartySlotIndex < 0) return false;
            int slot = leaveHero.PartySlotIndex;
            leaveHero.PartySlotIndex = -1;
            joinHero.PartySlotIndex = slot;
            joinHero.Position = leaveHero.Position;
            return true;
        }
    }
}
