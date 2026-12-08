using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AreArpg.Core;

/// <summary>
/// The eastern ridge trail of the act-8 forest (owner decision of 7 December 2026): only newly laid runs carry forest
/// revision 2 with the trail; a saved run keeps its revision-1 forest byte for byte, with walkability, sight, spawns,
/// chests, hills, save string and world hash exactly as main wrote them before the trail (main b20b41c).
/// </summary>
internal static class WoodlandRidgeTrailTests
{
    /// <summary>Everything the forest geometry decides, in one digest: floor cells, standing on a 1 m lattice, sight
    /// between fixed points, hills, spawns and chests. Uses only API that main had before revision 2.</summary>
    internal static ulong Signature(WoodlandLayout map)
    {
        var s = new StringBuilder();
        for (int x = -10; x <= 10; x++) for (int z = -13; z <= 13; z++) s.Append(map.IsFloor(x, z) ? '#' : '.');
        s.Append('|');
        for (long x = -42000; x <= 42000; x += 1000) for (long z = -54000; z <= 54000; z += 1000) s.Append(map.CanStand(x, z) ? '1' : '0');
        s.Append('|');
        var points = new (long x, long z)[] { (0, -48000), (0, 48000), (-36000, 0), (0, -45000), (32000, -44000), (32000, 44000), (32000, 0), (0, 0), (-20000, 20000), (20000, -20000) };
        foreach (var a in points) foreach (var b in points) s.Append(map.HasSight(a.x, a.z, b.x, b.z) ? '1' : '0');
        s.Append('|');
        for (long x = -40000; x <= 40000; x += 8000) for (long z = -52000; z <= 52000; z += 8000) s.Append(map.HeightMm(x, z).ToString(CultureInfo.InvariantCulture)).Append(',');
        s.Append('|').Append(map.ChestMask).Append('|');
        for (int i = 0; i < 4; i++) { map.Chest(i, out long cx, out long cz); s.Append(cx).Append(',').Append(cz).Append(';'); }
        for (int i = 0; i < map.MonsterCount; i++) { var m = map.Monster(i); s.Append(m.Id).Append(':').Append(m.Kind).Append(':').Append(m.Xmm).Append(':').Append(m.Zmm).Append(':').Append(m.MaxHealth).Append(';'); }
        return LootCatalog.HashText(s.ToString());
    }

    private static readonly ulong[] Seeds = { 0UL, 1UL, 47UL, 71UL, 4711UL, 0xDEADBEEFCAFEF00DUL };
    /// <summary>Signature(new WoodlandLayout(seed)) on main b20b41c, before revision 2 existed.</summary>
    private static readonly ulong[] MainSignatures = { 0x6012FA20E1819207UL, 0xBB46A3D5C8F195DAUL, 0x145DB7B00F8EB6CEUL, 0x1A70DF0A2810D0B9UL, 0x7FEDD51CDAE8C412UL, 0x362D0DB89EB0E64AUL };
    /// <summary>WoodlandTests.Enter(71) on main b20b41c: save string, world hash, and the world hash after 40 ticks north.</summary>
    private const string MainEnterSave =
        "AC15|0|0|0|0|0|0|0|1|0|0|0|0|3,0,8;0,0,0,0,0,600,500,450,6,0,x;0,0,0,0,0,800,150,100,15,0,x;0,0,0,0,0,800,100,100,10,0,x||1,8,0,4,2|0,0,700,0,0,0,0,0,0,0,0,12,0,3,-4500,6500,1500,7000,6500,0,0,0,0,0,0,0,0,0,0,0,0,0,0|0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0|1,7,1,1,1,0,0,0,0,0,0,0,0,0,0,0,0|1,0,1,1,0,8000,0,0,0,1,0,0,8000,0,0|-|1;11953708019486116584;1;0;0;1;0;0;0;0;0;0;8,0,-45000,1200,100,0,0,0,0,15935238758028925216,10418259896825007417;-21200,-28000,380,0,0/-18800,-28000,640,0,0/-5200,-20000,380,0,0/-2800,-20000,380,0,0/2800,-12000,640,0,0/5200,-12000,640,0,0/22800,-4000,380,0,0/25200,-4000,640,0,0/-9200,4000,380,0,0/-6800,4000,640,0,0/-1200,12000,380,0,0/1200,12000,380,0,0/22800,20000,380,0,0/25200,20000,640,0,0/-5200,28000,380,0,0/-2800,28000,640,0,0;;0|7C01C3DE3C993BF1";
    private const ulong MainEnterWorldHash = 0x395A49934FD8AC2FUL, MainEnterWorldHashAfterWalk = 0xBAF8B4BC812005D1UL;

    private static bool Connected(WoodlandLayout map, (int x, int z) from, (int x, int z) to)
    {
        var seen = new HashSet<(int, int)> { from }; var queue = new Queue<(int, int)>(); queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue(); if (c == to) return true;
            foreach (var n in new[] { (c.Item1 + 1, c.Item2), (c.Item1 - 1, c.Item2), (c.Item1, c.Item2 + 1), (c.Item1, c.Item2 - 1) })
                if (!seen.Contains(n) && map.CanStand(n.Item1 * (long)WoodlandLayout.CellMm, n.Item2 * (long)WoodlandLayout.CellMm)) { seen.Add(n); queue.Enqueue(n); }
        }
        return false;
    }

    private static string WoodlandToken(string save)
    {
        CharacterProgression.TryLoad(save, out var p);
        return p == null ? "" : (string)typeof(WoodlandState).GetMethod("Token", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(p.Woodland, null);
    }

    private static ulong WalkNorth(ArenaSimulation w)
    {
        for (int i = 0; i < 40; i++) { w.SetMoveInput(0, 10000); w.Step(); }
        return w.ComputeWorldHash();
    }

    public static void Run(Action<bool, string> require)
    {
        // Revision 1 is the forest of main before the trail, for fixed seeds.
        require(MainSignatures.Length == Seeds.Length && Seeds.Select((seed, i) => Signature(new WoodlandLayout(seed)) == MainSignatures[i] &&
                Signature(new WoodlandLayout(seed, WoodlandLayout.FirstRevision)) == MainSignatures[i]).All(x => x),
            "ridge-revision-one-forest-equals-main-before-the-trail");

        // Revision 2 keeps every random draw: spawns, chests and hills are those of revision 1; only the trail is new floor.
        bool sameDraws = true, superset = true, trail = true, sight = true, reach = true, differs = false, known = true;
        for (ulong seed = 0; seed < 96; seed++)
        {
            var one = new WoodlandLayout(seed); var two = new WoodlandLayout(seed, WoodlandLayout.RidgeTrailRevision);
            known &= one.Revision == 1 && !one.HasRidgeTrail && two.Revision == 2 && two.HasRidgeTrail;
            sameDraws &= one.ChestMask == two.ChestMask && one.MonsterCount == two.MonsterCount &&
                Enumerable.Range(0, one.MonsterCount).All(i => { var a = one.Monster(i); var b = two.Monster(i); return a.Id == b.Id && a.Kind == b.Kind && a.Xmm == b.Xmm && a.Zmm == b.Zmm && a.MaxHealth == b.MaxHealth; }) &&
                Enumerable.Range(0, 4).All(i => { one.Chest(i, out var ax, out var az); two.Chest(i, out var bx, out var bz); return ax == bx && az == bz; }) &&
                one.HeightMm(30000, 10000) == two.HeightMm(30000, 10000) && one.HeightMm(-12345, -23456) == two.HeightMm(-12345, -23456);
            for (int x = -10; x <= 10; x++) for (int z = -13; z <= 13; z++)
                {
                    superset &= !one.IsFloor(x, z) || two.IsFloor(x, z);
                    bool onTrail = (x >= -1 && x <= WoodlandLayout.RidgeTrailCellX + 1 && (Math.Abs(z - WoodlandLayout.RidgeTrailSouthCellZ) <= 1 || Math.Abs(z - WoodlandLayout.RidgeTrailNorthCellZ) <= 1)) ||
                        (Math.Abs(x - WoodlandLayout.RidgeTrailCellX) <= 1 && z >= WoodlandLayout.RidgeTrailSouthCellZ - 1 && z <= WoodlandLayout.RidgeTrailNorthCellZ + 1);
                    superset &= two.IsFloor(x, z) == (one.IsFloor(x, z) || onTrail);
                    differs |= one.IsFloor(x, z) != two.IsFloor(x, z);
                }
            long east = WoodlandLayout.RidgeTrailCellX * (long)WoodlandLayout.CellMm;
            for (int z = WoodlandLayout.RidgeTrailSouthCellZ; z <= WoodlandLayout.RidgeTrailNorthCellZ; z++) trail &= two.CanStand(east, z * (long)WoodlandLayout.CellMm);
            sight &= two.HasSight(east, -44000, east, 44000) && two.HasSight(0, -44000, east, -44000) && two.HasSight(0, 44000, east, 44000);
            reach &= Connected(two, (0, -12), (WoodlandLayout.RidgeTrailCellX, 0)) && Connected(two, (WoodlandLayout.RidgeTrailCellX, 0), (0, 12)) && two.CanStand(0, -48000) && two.CanStand(0, 48000) && two.CanStand(-36000, 0);
        }
        require(known, "ridge-layouts-report-their-revision");
        require(sameDraws, "ridge-revision-two-keeps-spawns-chests-and-hills-of-the-seed");
        require(superset, "ridge-revision-two-adds-exactly-the-trail-cells");
        require(differs, "ridge-revision-two-actually-changes-the-forest");
        require(trail && reach, "ridge-trail-is-standable-and-links-mill-and-customs-clearings");
        require(sight, "ridge-trail-gives-sight-along-its-straight-legs");
        require(new[] { 0, 3, -1, int.MaxValue }.All(r => { try { new WoodlandLayout(1UL, r); return false; } catch (ArgumentOutOfRangeException) { return true; } }),
            "ridge-unknown-forest-revision-throws");

        // A saved run from main loads byte for byte, keeps revision 1 and replays to main's world hash.
        require(CharacterProgression.TryLoad(MainEnterSave, out var oldRun) && oldRun.SaveString() == MainEnterSave &&
                oldRun.Woodland.LayoutRevision == 1 && !oldRun.Woodland.Layout.HasRidgeTrail && WoodlandToken(MainEnterSave).StartsWith("1;", StringComparison.Ordinal) &&
                Signature(oldRun.Woodland.Layout) == Signature(new WoodlandLayout(oldRun.Woodland.Seed)),
            "ridge-saved-main-run-loads-unchanged-as-revision-one");
        var oldWorld = new ArenaSimulation(71, oldRun, 1, LootCatalog.Version1);
        require(oldWorld.InForest && oldWorld.ComputeWorldHash() == MainEnterWorldHash && WalkNorth(oldWorld) == MainEnterWorldHashAfterWalk,
            "ridge-saved-main-run-replays-to-mains-world-hash");

        // A newly laid run carries revision 2 in the save and reads it back unchanged.
        var w = WoodlandTests.Enter();
        string save = w.Progression.SaveString(), token = WoodlandToken(save);
        require(w.Progression.Woodland.LayoutRevision == 2 && w.Progression.Woodland.Layout.HasRidgeTrail && token.StartsWith("5;", StringComparison.Ordinal),
            "ridge-new-run-carries-forest-revision-two");
        var reloaded = WoodlandTests.Reload(w);
        require(reloaded.Progression.SaveString() == save && reloaded.Progression.Woodland.LayoutRevision == 2 &&
                Signature(reloaded.Progression.Woodland.Layout) == Signature(new WoodlandLayout(w.Progression.Woodland.Seed, 2, true)), "ridge-new-run-save-roundtrip");
        require(WalkNorth(w) == WalkNorth(reloaded), "ridge-new-run-replays-identically-after-load");
        long ex = WoodlandLayout.RidgeTrailCellX * (long)WoodlandLayout.CellMm;
        var walker = WoodlandTests.Enter();
        WoodlandTests.Walk(walker, ex, 0);
        require(Math.Abs(walker.PlayerXmm - ex) < 450 && Math.Abs(walker.PlayerZmm) < 450 && walker.CanStand(ex, 0), "ridge-player-actually-walks-onto-the-trail");

        // The revision is part of the save contract: unknown versions and mismatched shapes are rejected.
        string Replace(string s, string head) => head + s.Substring(s.IndexOf(';'));
        WoodlandState Read(string t) => WoodlandState.TryRead(t, w.Progression.EntryAct, new System.Numerics.BigInteger(1000000), w.Progression.Items, Enumerable.Empty<LootState>(), out var r) ? r : null;
        require(Read(token)?.LayoutRevision == 2, "ridge-own-token-accepted-as-revision-two");
        require(new[] { "0", "7", "9", "-3", "03", "" }.All(h => Read(Replace(token, h)) == null), "ridge-unknown-token-versions-rejected");
        require(Read(Replace(token, "6")) == null && Read(Replace(token, "4")) == null && Read(Replace(token, "2")) == null, "ridge-token-version-must-match-the-pauldron-field");
        require(Read(Replace(token, "1")) == null, "ridge-expanded-token-cannot-use-the-original-sixteen-creature-version");
        var historicalExpanded = Read(Replace(token, "3"));
        require(historicalExpanded != null && historicalExpanded.LayoutRevision == WoodlandLayout.FirstRevision &&
                historicalExpanded.Expanded && historicalExpanded.Monsters.Length == 24 && !historicalExpanded.Layout.HasRidgeTrail &&
                historicalExpanded.Token() == Replace(token, "3"), "ridge-three-with-24-rows-is-the-historical-revision-one-family");
        long ridgeZ = Enumerable.Range(-44, 89).Select(z => z * 1000L).First(z =>
            w.Progression.Woodland.Layout.CanStand(ex, z) && !historicalExpanded.Layout.CanStand(ex, z));
        var ridgeFields = token.Split(';'); var ridgePose = ridgeFields[12].Split(',');
        ridgePose[1] = ex.ToString(CultureInfo.InvariantCulture); ridgePose[2] = ridgeZ.ToString(CultureInfo.InvariantCulture);
        ridgeFields[12] = string.Join(",", ridgePose); string ridgePlayerToken = string.Join(";", ridgeFields);
        require(Read(ridgePlayerToken)?.LayoutRevision == WoodlandLayout.RidgeTrailRevision && Read(Replace(ridgePlayerToken, "3")) == null,
            "ridge-player-position-rejected-by-historical-three-with-24-rows");
        ridgeFields = token.Split(';'); var ridgeRows = ridgeFields[13].Split('/'); var ridgeMonster = ridgeRows[0].Split(',');
        ridgeMonster[0] = ex.ToString(CultureInfo.InvariantCulture); ridgeMonster[1] = ridgeZ.ToString(CultureInfo.InvariantCulture);
        ridgeRows[0] = string.Join(",", ridgeMonster); ridgeFields[13] = string.Join("/", ridgeRows);
        string ridgeMonsterToken = string.Join(";", ridgeFields);
        require(Read(ridgeMonsterToken)?.LayoutRevision == WoodlandLayout.RidgeTrailRevision && Read(Replace(ridgeMonsterToken, "3")) == null,
            "ridge-monster-position-rejected-by-historical-three-with-24-rows");

        // An old run that ends lays its next run with the trail.
        var old = new ArenaSimulation(71, oldRun, 1, LootCatalog.Version1).Progression.Woodland;
        var runBefore = old.Run; ulong seedBefore = old.Seed;
        old.NeedsNewRun = true; old.Enter();
        require(old.LayoutRevision == 2 && old.Layout.HasRidgeTrail && old.Run == runBefore + 1 && old.Seed != seedBefore,
            "ridge-next-run-of-an-old-save-gets-the-trail");
    }
}
