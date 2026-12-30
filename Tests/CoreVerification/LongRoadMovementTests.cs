using System;
using System.Collections.Generic;
using AreArpg.Core;

internal static class LongRoadMovementTests
{
    internal static void Run(Action<bool, string> require)
    {
        var violations = new List<string>();
        foreach (bool returning in new[] { false, true })
        {
            var road = new OpenWorldPilotRoadTransit(returning, 0, returning ? -112000 : 18000, 0, 0);
            var city = new OpenWorldPilotCityTransit(returning, returning ? 37250 : 0, returning ? 182250 : 112000, 0, 0);
            foreach (var (along, across, reverse) in new[] {
                (196, 60, true), (160, 120, true), (200, 0, true), (300, 10000, true),
                (199, 10000, false), (159, 120, false), (0, 0, false), (-10000, 0, false) })
            {
                var route = road.ReadInput(across, returning ? along : -along);
                var town = city.ReadInput(across, -along, false);
                var hutInput = city.ReadInput(returning ? -along : along, across, true);
                int sign = returning ? -1 : 1;
                string key = "path-axes-878-" + returning + "-" + along + "-" + across;
                require(route.X == across && route.Z == -sign * along && route.Reversing == reverse, key + "-road");
                require(town.X == sign * across && town.Z == -sign * along && town.Reversing == reverse, key + "-city");
                require(hutInput.X == along && hutInput.Z == sign * across && hutInput.Reversing == reverse, key + "-hut");
                if (!returning)
                    require(OpenWorldPilotHiddenFjordTechnicalVisit.WantsReturn(along, across) == reverse, key + "-fjord");
            }
            Track(require, violations, "station-road-" + returning, road.LengthMm, (distance, step) =>
            {
                var current = new OpenWorldPilotRoadTransit(returning, road.SourceXmm, road.SourceZmm, 0, distance);
                var next = current.WithDistance(distance + step);
                return (next.DistanceMm, next.WorldXmm - current.WorldXmm, next.WorldZmm - current.WorldZmm);
            });
            Track(require, violations, "road-city-" + returning, city.LengthMm, (distance, step) =>
            {
                var current = new OpenWorldPilotCityTransit(returning, city.SourceXmm, city.SourceZmm, 0, distance);
                var next = current.WithDistance(distance + step);
                return (next.DistanceMm, next.WorldXmm - current.WorldXmm, next.WorldZmm - current.WorldZmm);
            });
        }
        foreach (int offset in new[] { -450, -1, 0, 1, 450 })
        {
            var hut = new OpenWorldPilotAlchemistHutVisit(0, OpenWorldPilotAlchemistHutPath.EntryX,
                OpenWorldPilotAlchemistHutPath.EntryZ + offset, 0, 0);
            Track(require, violations, "hut-approach-" + offset, OpenWorldPilotAlchemistHutPath.LengthMm, (distance, step) =>
            {
                var current = new OpenWorldPilotAlchemistHutVisit(0, hut.AnchorXmm, hut.AnchorZmm, 0, distance);
                var next = current.WithDistance(Math.Max(0, Math.Min(OpenWorldPilotAlchemistHutPath.LengthMm, distance + step)));
                return (next.DistanceMm, next.WorldXmm - current.WorldXmm, next.WorldZmm - current.WorldZmm);
            });
        }
        if (violations.Count > 0) throw new Exception(string.Join(Environment.NewLine, violations));
    }

    private static void Track(Action<bool, string> require, List<string> violations, string label, long length,
        Func<long, long, (long Distance, long X, long Z)> advance)
    {
        long speed = ArenaSimulation.PlayerSpeedMmPerTick;
        foreach (long step in new[] { speed, -speed, 533, -533, speed / 2, -speed / 2, 12, -12 })
        {
            long distance = step > 0 ? 0 : length;
            long target = step > 0 ? length : 0;
            int ticks = 0;
            while (distance != target)
            {
                var next = advance(distance, step);
                long squared = next.X * next.X + next.Z * next.Z;
                if (squared > step * step)
                {
                    violations.Add($"{label} distance {distance} step {step}: ({next.X},{next.Z}) exceeds tick budget");
                    break;
                }
                if (Math.Sign(next.Distance - distance) != Math.Sign(step) ||
                    next.Distance < 0 || next.Distance > length)
                {
                    violations.Add($"{label} stalled or passed the endpoint at {distance}, next {next.Distance}");
                    break;
                }
                distance = next.Distance;
                ticks++;
            }
            if (distance == target) require(ticks > 1, $"long-road-bounded-walk-{label}-step-{step}");
        }
    }
}
