#nullable enable
using System;
using System.Collections.Generic;

namespace LimboTales.Core.Models
{
    public sealed class StatusEffectState
    {
        public StatusEffectType Type { get; set; }
        public int TurnsLeft { get; set; }
        public int TotalTurns { get; set; }
        public double Magnitude { get; set; }
        public string Source { get; set; } = string.Empty;

        public StatusEffectState Clone()
        {
            return new StatusEffectState
            {
                Type = Type,
                TurnsLeft = TurnsLeft,
                TotalTurns = TotalTurns,
                Magnitude = Magnitude,
                Source = Source
            };
        }
    }

    public static class StatusEffectHelper
    {
        public static readonly StatusEffectType[] HarmfulDebuffs =
        {
            StatusEffectType.Bleed,
            StatusEffectType.Poison,
            StatusEffectType.Burn,
            StatusEffectType.Freeze,
            StatusEffectType.Frostbite,
            StatusEffectType.Stun,
            StatusEffectType.Blind,
            StatusEffectType.DebuffAtk,
            StatusEffectType.DebuffDef,
            StatusEffectType.Debuff
        };

        /// <summary>
        /// Applies or merges a status effect onto the list (matching BattleScreen.applyStatusEffect).
        /// Shields stack magnitude; other effects take the max magnitude and extend duration up to maxCapTurns.
        /// </summary>
        public static (bool IsNew, int CurrentTurns) ApplyStatusEffect(
            IList<StatusEffectState> effects,
            StatusEffectState incoming,
            int maxCapTurns = 9)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                var existing = effects[i];
                if (existing.Type != incoming.Type)
                {
                    continue;
                }

                existing.TurnsLeft = Math.Min(maxCapTurns, existing.TurnsLeft + incoming.TurnsLeft);
                existing.TotalTurns = Math.Max(existing.TotalTurns, existing.TurnsLeft);
                if (incoming.Type == StatusEffectType.Shield)
                {
                    existing.Magnitude += incoming.Magnitude;
                }
                else
                {
                    existing.Magnitude = Math.Max(existing.Magnitude, incoming.Magnitude);
                }

                if (!string.IsNullOrEmpty(incoming.Source))
                {
                    existing.Source = incoming.Source;
                }

                return (false, existing.TurnsLeft);
            }

            effects.Add(incoming.Clone());
            return (true, incoming.TurnsLeft);
        }

        public static bool HasActive(IReadOnlyList<StatusEffectState> effects, StatusEffectType type)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].Type == type && effects[i].TurnsLeft > 0)
                {
                    return true;
                }
            }
            return false;
        }

        public static StatusEffectState? FindActive(IReadOnlyList<StatusEffectState> effects, StatusEffectType type)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].Type == type && effects[i].TurnsLeft > 0)
                {
                    return effects[i];
                }
            }
            return null;
        }

        public static bool IsHarmful(StatusEffectType type)
        {
            for (int i = 0; i < HarmfulDebuffs.Length; i++)
            {
                if (HarmfulDebuffs[i] == type) return true;
            }
            return false;
        }

        public static int RemoveAllHarmful(IList<StatusEffectState> effects)
        {
            int removed = 0;
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                if (IsHarmful(effects[i].Type))
                {
                    effects.RemoveAt(i);
                    removed++;
                }
            }
            return removed;
        }
    }
}
