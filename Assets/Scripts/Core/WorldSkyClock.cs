using System;

namespace AreArpg.Core
{
    /// <summary>
    /// A presentation-only 24-minute moon orbit (and its lunar phase cycle) projected from the existing 100-ms Core tick.
    /// Normal player profiles persist Forge.ProcessedTicks in their existing AC17+ checkpoint:
    /// no wall clock, Unity frame count, new save owner, or extra simulation clock is introduced.
    /// Legacy Core-only profiles without Forge use their current run tick, without save migration.
    /// </summary>
    public static class WorldSkyClock
    {
        public const ulong TicksPerDay = AshenCrypt.MemoryForge.PersonalCognition.TicksPerDay;

        /// <summary>
        /// The moon never sets; it wanes from full to a crescent and waxes back to full (owner 2026-12-05)
        /// once every four sky orbits, projected from the same persisted tick as the orbit.
        /// </summary>
        public const ulong TicksPerLunarCycle = 4 * TicksPerDay;

        public static ulong PhaseTicks(ulong sourceTicks)
        {
            return sourceTicks % TicksPerDay;
        }

        public static ulong LunarTicks(ulong sourceTicks)
        {
            return sourceTicks % TicksPerLunarCycle;
        }

        public static ulong CurrentPhaseTicks(ArenaSimulation simulation)
        {
            return PhaseTicks(SourceTicks(simulation) % TicksPerLunarCycle + WildwoodTicks(simulation));
        }

        /// <summary>The sky day: whole days on the same persisted tick (night lies within one day: phase 0 is noon).</summary>
        public static ulong CurrentDay(ArenaSimulation simulation)
        {
            return (SourceTicks(simulation) + WildwoodTicks(simulation)) / TicksPerDay;
        }

        public static ulong CurrentLunarTicks(ArenaSimulation simulation)
        {
            return LunarTicks(SourceTicks(simulation) % TicksPerLunarCycle + WildwoodTicks(simulation));
        }

        // The village clock is parked during a Wildwood outing; the outing's own sky time keeps the moon moving.
        private static ulong WildwoodTicks(ArenaSimulation simulation)
        {
            return simulation.ActiveResourceLand == null ? 0UL : simulation.ActiveResourceLand.SkyTicks;
        }

        // A remote curfew must use the same calendar as the saved city guard decision.
        // An active expedition advances the outdoor sky only.
        internal static ulong SettlementTicks(ArenaSimulation simulation) => SourceTicks(simulation);

        private static ulong SourceTicks(ArenaSimulation simulation)
        {
            if (simulation == null) throw new ArgumentNullException(nameof(simulation));
            var forge = simulation.Progression.Social.Forge;
            return forge != null ? forge.ProcessedTicks : simulation.CurrentTick;
        }
    }
}
