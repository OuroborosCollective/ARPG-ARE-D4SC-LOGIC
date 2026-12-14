using System;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;

/// <summary>
/// Owner order 2026-12-14: check every transition. From every chapter's start the crawl looks for every spot the game
/// treats as a way out (a passage, the kiln gate, the mill shortcut), sets the hero there and lets the game's own
/// transition decide. A way that stays closed is tried once more with the area's creatures fallen (ways out open once an
/// area is cleared). Every arrival is checked like the runtime checks it: the new checkpoint reads back, the hero stands
/// on walkable ground, and all rules of the chapter sweep hold. The crawl goes on from each arrival, so it draws the map
/// of the reachable world; a short play in every area it finds follows.
/// </summary>
internal static class PassageCrawlTests
{
    private const long Extent = 125000, Step = 1250;   // a passage is felt within 1.8 m
    private const int Depth = 6, AreasPerStart = 20, PlayTicks = 400;

    internal static string Key(ArenaSimulation w) => w.ChapterName + " #" + w.CurrentAreaId;

    private static bool AtWayOut(ArenaSimulation w) => w.AtAnyPassage || w.AtKilnSideGate || w.NearKilnGate || w.CanTakeMillShortcut;

    /// <summary>One spot per way out: the walkable grid points where the game says the hero stands at one.</summary>
    internal static List<(long x, long z)> WaysOut(ArenaSimulation w)
    {
        long hx = w.PlayerXmm, hz = w.PlayerZmm;
        var found = new List<(long x, long z)>();
        for (long x = -Extent; x <= Extent; x += Step)
            for (long z = -Extent; z <= Extent; z += Step)
            {
                if (!w.CanStand(x, z)) continue;
                ChapterSweepTests.Place(w, x, z);
                if (AtWayOut(w) && !found.Exists(g => Math.Abs(g.x - x) + Math.Abs(g.z - z) < 9000)) found.Add((x, z));
            }
        ChapterSweepTests.Place(w, hx, hz);
        return found;
    }

    /// <summary>The two doors the runtime uses: the passage the hero stands at, and the mill's shortcut.</summary>
    internal static ArenaSimulation Take(ArenaSimulation w) => w.TryTraversePassage() ?? w.TryTraverseMillShortcut();

    internal static void Run(Action<bool, string> check)
    {
        var maps = ChapterSweepTests.GameMaps();
        var report = new ChapterSweepTests.Report();
        var edges = new SortedDictionary<string, string>(StringComparer.Ordinal);   // "from -> to" -> how it opened
        var closed = new SortedSet<string>(StringComparer.Ordinal);
        var areas = new SortedDictionary<string, string>(StringComparer.Ordinal);   // area -> one checkpoint standing in it
        foreach (var start in ChapterSweepTests.Starts(maps))
        {
            var fixture = start.Make(); fixture.UseCombatV2(); fixture.Crafting.RefillFlaskAtRest();
            var seen = new HashSet<string>();
            var queue = new Queue<(string save, int depth)>();
            queue.Enqueue((fixture.SaveString(), 0));
            while (queue.Count != 0 && seen.Count < AreasPerStart)
            {
                var (save, depth) = queue.Dequeue();
                var here = ChapterSweepTests.Open(save, 123, maps);
                if (here == null) { report.Fail("checkpoint-reads-back", start.Name, 123, 0, new ArenaSimulation(123, fixture, fixture.UnlockedCryptDepth, LootCatalog.Version2, maps), "a crawl checkpoint does not open"); continue; }
                string from = Key(here);
                if (!seen.Add(from)) continue;
                if (!areas.ContainsKey(from)) areas[from] = save;
                // Ways out are looked for in the area as it is and once more with its creatures fallen: a cleared floor opens
                // its gate, and the way behind it is felt only then.
                var ways = WaysOut(here);
                var clearedHere = ChapterSweepTests.Open(save, 123, maps);
                foreach (var m in clearedHere.Monsters) { m.Health = 0; m.LootGranted = true; }
                clearedHere.CompleteArrivalScene();
                try { clearedHere.Step(); } catch (Exception e) { report.Fail("no-exception", start.Name, 123, 0, clearedHere, "cleared area: " + e.GetType().Name + ": " + e.Message); }
                foreach (var way in WaysOut(clearedHere))
                    if (!ways.Exists(g => Math.Abs(g.x - way.x) + Math.Abs(g.z - way.z) < 9000)) ways.Add(way);
                foreach (var (x, z) in ways)
                {
                    ArenaSimulation next = null; string how = "open";
                    foreach (bool cleared in new[] { false, true })
                    {
                        var w = ChapterSweepTests.Open(save, 123, maps);
                        if (cleared)
                        {
                            how = "once the area is cleared";
                            foreach (var m in w.Monsters) { m.Health = 0; m.LootGranted = true; }
                            w.CompleteArrivalScene(); // the village's arrival scene closes its court gate until it is over
                        }
                        ChapterSweepTests.Place(w, x, z);
                        try { if (cleared) w.Step(); next = Take(w); }
                        catch (Exception e) { report.Fail("no-exception", start.Name, 123, 0, w, "way out at " + x + "/" + z + ": " + e.GetType().Name + ": " + e.Message); }
                        if (next != null) break;
                    }
                    if (next == null) { closed.Add(from + " @ " + x + "/" + z + " [" + start.Name + "]"); continue; }
                    string to = Key(next), edge = from + " -> " + to;
                    if (!edges.ContainsKey(edge) || how == "open") edges[edge] = how;
                    // The runtime commits the new world's checkpoint and reads it back before it shows the new area.
                    string arrival = next.Progression.SaveString();
                    if (!CharacterProgression.TryLoad(arrival, maps, out var back) || back.StableHash != next.Progression.StableHash)
                    { report.Fail("passage-checkpoint-reads-back", start.Name, 123, 0, next, "arrived from '" + from + "'"); continue; }
                    if (next.GameOver || !next.CanStand(next.PlayerXmm, next.PlayerZmm))
                        report.Fail("passage-arrival-is-playable", start.Name, 123, 0, next, "arrived from '" + from + "'");
                    ChapterSweepTests.Verify(start.Name, 123, 0, next, maps, report);
                    if (depth < Depth) queue.Enqueue((arrival, depth + 1));
                }
            }
        }
        foreach (var e in edges) Console.WriteLine("CRAWL-EDGE " + e.Key + " (" + e.Value + ")");
        foreach (string c in closed) Console.WriteLine("CRAWL-CLOSED " + c);
        var oneWay = edges.Keys.Where(e => { var p = e.Split(new[] { " -> " }, StringSplitOptions.None); return p[0] != p[1] && !edges.ContainsKey(p[1] + " -> " + p[0]); }).ToList();
        foreach (string e in oneWay) Console.WriteLine("CRAWL-ONEWAY " + e);

        // A short play in every area the crawl reached, from the checkpoint it arrived with.
        foreach (var area in areas)
        {
            var play = new ChapterSweepTests.Report();
            ChapterSweepTests.Sweep("crawl", area.Value, 11, maps, play, PlayTicks);
            foreach (string f in play.Findings) Console.WriteLine("CRAWL-FINDING in '" + area.Key + "': " + f);
            check(play.Findings.Count == 0, "crawl-play-holds-every-rule-in-" + Label(area.Key));
        }
        foreach (string f in report.Findings) Console.WriteLine("CRAWL-FINDING " + f);
        Console.WriteLine("CRAWL-TOTAL areas " + areas.Count + " edges " + edges.Count + " closed " + closed.Count + " one-way " + oneWay.Count);
        check(report.Findings.Count == 0, "crawl-every-arrival-reads-back-and-is-playable");
        check(areas.Count >= 12 && edges.Count >= 12, "crawl-reached-the-world");
    }

    private static string Label(string area) =>
        new string(area.ToLowerInvariant().Select(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9' ? c : '-').ToArray()).Trim('-').Replace("--", "-").Replace("--", "-");
}
