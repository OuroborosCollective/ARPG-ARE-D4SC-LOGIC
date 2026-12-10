using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// Enemies on the journey route (owner decision of 10 December 2026): thirteen instead of four, and for every five hero levels
/// one more normal and one more elite (Kind 1); the extra ones walk in small groups. Route revision 3 lays them; the hero's
/// level at the moment a run is laid fixes its tier, which the save keeps. Runs of revisions 1 and 2 keep their four.
/// </summary>
internal static class RouteEncounterTests
{
    private static readonly ulong[] Seeds = { 0UL, 1UL, 9UL, 23UL, 71UL, 512UL, 4711UL, 0xDEADBEEFCAFEF00DUL };

    public static void Run(Action<bool, string> require)
    {
        var maps = JourneyPilotTests.Maps();
        var map = maps.Primary;
        require(JourneyRouteLayout.EncounterTierForLevel(1) == 0 && JourneyRouteLayout.EncounterTierForLevel(4) == 0 &&
                JourneyRouteLayout.EncounterTierForLevel(5) == 1 && JourneyRouteLayout.EncounterTierForLevel(9) == 1 &&
                JourneyRouteLayout.EncounterTierForLevel(10) == 2 && JourneyRouteLayout.EncounterTierForLevel(BigInteger.Pow(10, 40)) == JourneyRouteLayout.MaxEncounterTier,
            "route-encounter-tier-every-five-hero-levels");

        bool thirteen = true, scaled = true, sameFour = true, sameCells = true, standable = true, apart = true, grouped = true, oldFour = true, clear = true;
        int groups = 0, singles = 0;
        foreach (var seed in Seeds)
        {
            var one = new JourneyRouteLayout(map, seed);
            var two = new JourneyRouteLayout(map, seed, JourneyRouteLayout.ShoulderRevision);
            oldFour &= one.MonsterCount == 4 && two.MonsterCount == 4;
            var rest = map.FindPoi("rest");
            for (int tier = 0; tier <= JourneyRouteLayout.MaxEncounterTier; tier++)
            {
                var three = new JourneyRouteLayout(map, seed, JourneyRouteLayout.EncounterRevision, tier);
                var ms = Enumerable.Range(0, three.MonsterCount).Select(three.Monster).ToArray();
                bool counts = ms.Length == 13 + 2 * tier && ms.Count(m => m.Kind == 1) == 5 + tier && ms.Count(m => m.Kind == 0) == 8 + tier;
                if (tier == 0) thirteen &= counts; else scaled &= counts;
                if (!counts) Console.WriteLine("ROUTE-ENCOUNTER seed " + seed + " tier " + tier + " laid " + ms.Length + " (" + ms.Count(m => m.Kind == 1) + " elite)");
                for (int i = 0; i < 4; i++)
                {
                    var a = ms[i]; var b = two.Monster(i);
                    sameFour &= a.Id == b.Id && a.Kind == b.Kind && a.Xmm == b.Xmm && a.Zmm == b.Zmm && a.MaxHealth == b.MaxHealth;
                }
                for (int x = 0; x < three.Size; x++) for (int z = 0; z < three.Size; z++) sameCells &= three.IsFloor(x, z) == two.IsFloor(x, z);
                var reach = Reachable(three, three.ReturnX, three.ReturnZ);
                foreach (var m in ms)
                {
                    var c = Cell(three, m.Xmm, m.Zmm);
                    bool reached = reach.Contains(c) || reach.Contains((c.Item1 + 1, c.Item2)) || reach.Contains((c.Item1 - 1, c.Item2)) || reach.Contains((c.Item1, c.Item2 + 1)) || reach.Contains((c.Item1, c.Item2 - 1));
                    bool ok = three.CanStand(m.Xmm, m.Zmm) && reached && m.Id >= 1101 && m.Id < 1200, away = Far(m, three.ReturnX, three.ReturnZ, 8000) && Far(m, rest.Xmm, rest.Zmm, 12000);
                    if (!ok || !away) Console.WriteLine("ROUTE-ENCOUNTER seed " + seed + " tier " + tier + " enemy " + m.Id + " stand " + three.CanStand(m.Xmm, m.Zmm) + " reached " + reached + " away " + away);
                    standable &= ok; clear &= away;
                }
                apart &= ms.Select(m => m.Id).Distinct().Count() == ms.Length;
                for (int i = 0; i < ms.Length; i++) for (int k = i + 1; k < ms.Length; k++) apart &= !Near(ms[i], ms[k], 1500);
                // The extra enemies (beyond the four of revision 1) walk in small groups: each one has a companion close by.
                var extra = ms.Skip(4).ToArray();
                foreach (var m in extra)
                {
                    bool companion = extra.Any(o => o != m && Near(o, m, 3200));
                    grouped &= companion; if (!companion) singles++;
                }
                groups += Clusters(extra);
            }
        }
        Console.WriteLine("INFO route-encounter-groups-over-seeds-and-tiers " + groups + " singles " + singles);
        require(oldFour, "route-encounter-old-runs-keep-their-four");
        require(thirteen, "route-encounter-lays-thirteen-at-the-first-levels");
        require(scaled, "route-encounter-adds-a-normal-and-an-elite-every-five-levels");
        require(sameFour && sameCells, "route-encounter-keeps-revision-two-enemies-and-walkway");
        require(standable && clear, "route-encounter-enemies-stand-reachable-away-from-arrival-and-rest");
        require(apart, "route-encounter-enemies-never-overlap");
        require(grouped, "route-encounter-extra-enemies-walk-in-small-groups");

        // A run laid in play takes the hero's tier; the save keeps it; a new run takes the tier of the hero's level then.
        var w = JourneyPilotTests.Enter(maps);
        int tierNow = JourneyRouteLayout.EncounterTierForLevel(w.Progression.Level);
        var j = w.Progression.Journey;
        require(j.RouteRevision == JourneyRouteLayout.EncounterRevision && j.RouteEncounterTier == tierNow && w.Monsters.Count == 13 + 2 * tierNow,
            "route-encounter-new-journey-takes-the-hero-tier");
        string saved = w.Progression.SaveString();
        require(CharacterProgression.TryLoad(saved, maps, out var loaded) && loaded.Journey.RouteEncounterTier == tierNow &&
                loaded.Journey.Route.Monsters.Length == 13 + 2 * tierNow && loaded.SaveString() == saved,
            "route-encounter-tier-survives-the-save");
        // A forged tier beyond the cap, a negative one, or a revision-3 run spelled with the revision-2 header is refused.
        string journey = j.Token();
        require(JourneyState.TryRead(journey, maps, w.Progression, out var same) && same.Token() == journey &&
                !JourneyState.TryRead(Header(journey, n => n[n.Length - 1] = (JourneyRouteLayout.MaxEncounterTier + 1).ToString()), maps, w.Progression, out _) &&
                !JourneyState.TryRead(Header(journey, n => n[n.Length - 1] = "-1"), maps, w.Progression, out _) &&
                !JourneyState.TryRead(Header(journey, n => n[0] = "2"), maps, w.Progression, out _),
            "route-encounter-forged-tier-is-refused");

        // Back to Aschenzoll and out again ten levels later: the new run is laid at the later tier.
        var back = Back(w);
        BigInteger target = w.Progression.Level + 10;
        back.Progression.EarnExperience(CharacterProgression.RequiredExperienceForLevel(target) - back.Progression.TotalExperience);
        int tierLater = JourneyRouteLayout.EncounterTierForLevel(back.Progression.Level);
        var again = Out(back);
        require(tierLater == Math.Min(JourneyRouteLayout.MaxEncounterTier, tierNow + 2) && again.Progression.Journey.RouteEncounterTier == tierLater &&
                again.Monsters.Count == 13 + 2 * tierLater, "route-encounter-new-run-takes-the-later-tier");
    }

    /// <summary>Rewrites numbers of the journey token's header (before the first ';').</summary>
    private static string Header(string token, Action<string[]> change)
    {
        int cut = token.IndexOf(';'); var n = token.Substring(0, cut).Split(',');
        change(n); return string.Join(",", n) + token.Substring(cut);
    }

    private static ArenaSimulation Back(ArenaSimulation w)
    {
        var g = w.JourneyGeometry; JourneyPilotTests.Walk(w, g.ReturnX, g.ReturnZ, false);
        return w.TryTraversePassage() ?? throw new Exception("Route encounter fixture: no way back at " + w.PlayerXmm + "," + w.PlayerZmm);
    }

    private static ArenaSimulation Out(ArenaSimulation w)
    {
        HunterEncounterTests.Move(w, 0, 18000);
        return w.TryTraversePassage() ?? throw new Exception("Route encounter fixture: no way out at " + w.PlayerXmm + "," + w.PlayerZmm);
    }

    private static bool Near(MonsterState a, MonsterState b, long mm) => FixedMath.Square(a.Xmm - b.Xmm) + FixedMath.Square(a.Zmm - b.Zmm) < FixedMath.Square(mm);
    private static bool Far(MonsterState a, long x, long z, long mm) => FixedMath.Square(a.Xmm - x) + FixedMath.Square(a.Zmm - z) >= FixedMath.Square(mm);

    private static int Clusters(MonsterState[] ms)
    {
        var seen = new HashSet<int>(); int count = 0;
        for (int i = 0; i < ms.Length; i++)
        {
            if (!seen.Add(i)) continue; count++;
            var stack = new Stack<int>(); stack.Push(i);
            while (stack.Count > 0) { int a = stack.Pop(); for (int k = 0; k < ms.Length; k++) if (!seen.Contains(k) && Near(ms[a], ms[k], 3200)) { seen.Add(k); stack.Push(k); } }
        }
        return count;
    }

    private static (int, int) Cell(JourneyGeometry g, long a, long b) => ((int)((a - g.OriginMm + g.CellMm / 2) / g.CellMm), (int)((b - g.OriginMm + g.CellMm / 2) / g.CellMm));

    private static HashSet<(int, int)> Reachable(JourneyGeometry g, long x, long z)
    {
        var start = Cell(g, x, z); var seen = new HashSet<(int, int)> { start }; var queue = new Queue<(int, int)>(); queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var n in new[] { (c.Item1 + 1, c.Item2), (c.Item1 - 1, c.Item2), (c.Item1, c.Item2 + 1), (c.Item1, c.Item2 - 1) })
                if (!seen.Contains(n) && g.CanStand(g.Centre(n.Item1), g.Centre(n.Item2))) { seen.Add(n); queue.Enqueue(n); }
        }
        return seen;
    }
}
