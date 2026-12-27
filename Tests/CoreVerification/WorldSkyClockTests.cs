using System;
using AreArpg.Core;

internal static class WorldSkyClockTests
{
    internal static void Run(Action<bool, string> require)
    {
        require(WorldSkyClock.TicksPerDay == 14400UL, "world-sky-24-minutes-100ms");
        require(WorldSkyClock.PhaseTicks(0UL) == 0UL &&
                WorldSkyClock.PhaseTicks(14399UL) == 14399UL &&
                WorldSkyClock.PhaseTicks(14400UL) == 0UL &&
                WorldSkyClock.PhaseTicks(ulong.MaxValue) < WorldSkyClock.TicksPerDay,
                "world-sky-cycle-wrap-overflow-safe");
        var progress = CharacterProgression.CreateEntryProfile();
        progress.Social.EnableForge();
        var game = new ArenaSimulation(0xA11CE2026UL, progress);
        require(WorldSkyClock.CurrentPhaseTicks(game) == 0UL, "world-sky-fresh-no-wallclock");
        for (int i = 0; i < 23; i++) game.Step();
        require(WorldSkyClock.CurrentPhaseTicks(game) == 23UL, "world-sky-advances-only-with-core-tick");
        string saved = progress.SaveString();
        require(CharacterProgression.TryLoad(saved, out var loaded) && loaded.SaveString() == saved,
                "world-sky-persisted-checkpoint-canonical");
        var resumed = new ArenaSimulation(0xA11CE2026UL, loaded);
        require(WorldSkyClock.CurrentPhaseTicks(resumed) == 23UL,
                "world-sky-saved-ticks-restored");
        resumed.Step();
        require(WorldSkyClock.CurrentPhaseTicks(resumed) == 24UL, "world-sky-resumes-no-reset");
        require(WorldSkyClock.TicksPerLunarCycle == 4UL * WorldSkyClock.TicksPerDay &&
                WorldSkyClock.LunarTicks(14400UL) == 14400UL &&
                WorldSkyClock.LunarTicks(57600UL) == 0UL &&
                WorldSkyClock.LunarTicks(ulong.MaxValue) < WorldSkyClock.TicksPerLunarCycle,
                "world-sky-lunar-cycle-spans-four-orbits-overflow-safe");
        require(WorldSkyClock.CurrentLunarTicks(resumed) == 24UL && WorldSkyClock.CurrentLunarTicks(game) == 23UL,
                "world-sky-lunar-phase-follows-the-saved-core-tick");
        var legacy = new ArenaSimulation(0xABCDEFUL);
        legacy.Step();
        require(WorldSkyClock.CurrentPhaseTicks(legacy) == 1UL && WorldSkyClock.CurrentLunarTicks(legacy) == 1UL,
                "world-sky-legacy-projection-without-mutating-save");
        // The optional bridge residue has a single canonical non-zero representation.
        foreach (string value in new[] { "", "0", "01", "-1", "+1", " 1", "1 ", "57600", "18446744073709551616" })
        {
            var invalid = CharacterProgression.CreateEntryProfile();
            invalid.SetSection("openworld-pilot-moon.v1", value);
            require(!CharacterProgression.TryLoad(invalid.SaveString(), out _), "world-sky-pilot-invalid-[" + value + "]");
        }
        // The expedition clock is parked in the source while the player is at a settlement.
        // Its elapsed time must still count toward the lunar window on both sides.
        foreach (var spoke in new[] { OpenWorldPilotSpoke.North, OpenWorldPilotSpoke.South })
        {
            var station = AschenzollTests.Station();
            station.Progression.Social.EnableForge();
            ulong start = WorldSkyClock.CurrentLunarTicks(station);
            ulong delta = (19200UL + WorldSkyClock.TicksPerLunarCycle - start) % WorldSkyClock.TicksPerLunarCycle;
            var route = new ResourceLandRouteState(false,
                spoke == OpenWorldPilotSpoke.North ? 264000 : 362453,
                spoke == OpenWorldPilotSpoke.North ? 599000 : 1574, 71, 0, 20000, 0, delta);
            var visit = new OpenWorldPilotNorthVisit(route, -1,
                (int)OpenWorldPilotSpokeGeometry.LocalArrivalX(spoke),
                (int)OpenWorldPilotSpokeGeometry.LocalArrivalZ(spoke), spoke);
            station.Progression.SetPilotNorthVisit(visit);
            require(WorldSkyClock.CurrentLunarTicks(station) == 19200UL &&
                    OpenWorldPilotGates.BlackCityTimeAllowsTravel(WorldSkyClock.CurrentLunarTicks(station), false),
                    "hub-moon-stays-at-threshold-" + spoke);
            station.Progression.SetPilotNorthVisit(visit.WithDistance(visit.LengthMm));
            require(WorldSkyClock.CurrentLunarTicks(station) == 19200UL, "hub-moon-start-return-" + spoke);
        }
    }
}
