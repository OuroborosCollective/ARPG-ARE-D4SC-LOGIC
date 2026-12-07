using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;
using AshenCrypt.WorldForge.EditorTools;

/// <summary>Der Rotwellen-Fjord als gebackene Karte: die Spezifikation der Haupteditor-FjordRouteTests in Kartenform.</summary>
internal static class FjordWorldTests
{
    static ForgedWorldMap Read(string asset) => ForgedWorldMap.FromBytes(File.ReadAllBytes("Assets/Resources/ARE/" + asset + ".bytes"));

    static void Walk(ArenaSimulation game, int x, int z)
    {
        for (int i = 0; i < 320; i++)
        {
            long dx = x * 1000L - game.PlayerXmm, dz = z * 1000L - game.PlayerZmm;
            if (Math.Abs(dx) < 550 && Math.Abs(dz) < 550) { game.SetMoveInput(0, 0); return; }
            game.SetMoveInput(Math.Abs(dx) < 500 ? 0 : Math.Sign(dx) * 10000, Math.Abs(dz) < 500 ? 0 : Math.Sign(dz) * 10000);
            game.Step();
            if (game.GameOver) break;
        }
        throw new Exception($"Fjord walk to {x}/{z} stopped at {game.PlayerXmm}/{game.PlayerZmm}, HP {game.PlayerHealth}");
    }

    static string Resign(string[] f)
    {
        string body = string.Join("|", f, 0, f.Length - 1);
        f[f.Length - 1] = ForgedWorldMap.Fnv1a64(Encoding.UTF8.GetBytes(body)).ToString("X16");
        return string.Join("|", f);
    }

    static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s));

    public static void Run(Action<bool, string> check)
    {
        var road = Read("RegionalMaps/" + RegionNetwork.Aschenstrasse);
        var mill = Read("RegionalMaps/" + RegionNetwork.AlteMuehle);
        var fjord = Read("RegionalMaps/" + BorderlandMaps.FjordAsset);
        var forest = Read("JourneyMaps/Wald_v1_731904");
        var borderland = new BorderlandMaps(road, mill, fjord);
        var maps = new JourneyMapCatalog(borderland, new[] { forest });
        var withoutFjord = new JourneyMapCatalog(new BorderlandMaps(road, mill), new[] { forest });

        // Identity: published bytes are exactly the bake of the plan, pinned by hash.
        check(fjord.ContentHash == BorderlandMaps.FjordHash && WFRotwellenFjordPlan.Bake().ToBytes().SequenceEqual(
            File.ReadAllBytes("Assets/Resources/ARE/RegionalMaps/" + BorderlandMaps.FjordAsset + ".bytes")), "fjord-published-bytes-are-the-reproducible-bake");
        bool foreign = false;
        try { new BorderlandMaps(road, mill, road); } catch (ArgumentException) { foreign = true; }
        check(foreign && new BorderlandMaps(road, mill, null).Fjord == null, "fjord-foreign-map-rejected-absent-map-allowed");
        check(fjord.SpacingMm == 1000 && fjord.OriginXmm == -70000 && fjord.OriginZmm == -22000, "fjord-whole-metre-grid-in-millimetres");

        // Walkability (same points as the editor plan): doors and rooms are legal, houses, piers and walls are not.
        foreach (var p in new[]{(-14,-4),(-42,-4),(-42,15),(-42,28),(-42,43),(-42,59),(-42,68),(-42,99),
            (-42,102),(-56,114),(-59,114),(-64,114),(-25,114),(-20,114),(-42,125),(-42,131),(-42,134)})
            check(borderland.CanStandAct10(p.Item1 * 1000L, p.Item2 * 1000L), "fjord-usable-door-or-room-" + p);
        foreach (var p in new[]{(-14,21),(-20,-8),(-55,9),(-53,73),(-61,94),(-57,109),(-26,119),(-50,107),(-40,137)})
            check(!borderland.CanStandAct10(p.Item1 * 1000L, p.Item2 * 1000L), "fjord-solid-house-pier-or-wall-" + p);
        // The ferry joint keeps the full player radius: the footbridge is 6 m wide, nothing beside it.
        check(borderland.CanStandAct10(-14500, -4000) && !borderland.CanStandAct10(-14500, -6800) &&
            !borderland.CanStandAct10(-14500, -1200) && !borderland.CanStandAct10(-14500, 4000), "fjord-ferry-joint-holds-player-radius");
        for (long sz = -20000; sz <= 20000; sz += 1000)
            for (long sx = -14000; sx <= 14000; sx += 1000)
                if (borderland.CanStandAct10(sx, sz) != ArenaSimulation.CanStandInWoodland(10, null, sx, sz))
                    throw new InvalidDataException("Station walkability changed at " + sx + "/" + sz);
        check(true, "fjord-station-floor-unchanged");

        // Walls block sight; the gallery through both portals and the gate road stay open.
        check(borderland.FjordSight(-64000, 114000, -20000, 114000), "fjord-open-gallery-sight-through-two-portals");
        check(!borderland.FjordSight(-64000, 109000, -42000, 109000), "fjord-no-fire-through-west-archive-wall");
        check(!borderland.FjordSight(-52000, 107000, -42000, 107000), "fjord-native-pillar-blocks-shot");
        check(borderland.FjordSight(-42000, 16000, -42000, 98000), "fjord-road-and-real-gate-sight");
        check(!borderland.FjordSight(-55000, 0, -55000, 14000), "fjord-occupied-longhouse-blocks-ray");
        check(borderland.FjordSight(-10000, -4000, -30000, -4000) && borderland.FjordSight(-10000, 15000, 10000, -15000) &&
            !borderland.FjordSight(-10000, 15000, -30000, 15000), "fjord-station-open-ferry-sight-cliff-blocks");

        // Heights: the throne stair rises 2.4 m between z 125 and 131 m.
        check(fjord.HeightMm(-42000, 125000) == 0 && fjord.HeightMm(-42000, 128000) == 1200 &&
            fjord.HeightMm(-42000, 133000) == 2400 && BorderlandMaps.FjordHeightMm(fjord, -10000, 133000) == 0, "fjord-ascending-throne-landing");

        // Route anchors are part of the bake and lie in their own zones.
        foreach (var anchor in new[] { ("arrival", FjordPlace.HarbourRoad), ("fjord.faehrsteg", FjordPlace.HarbourRoad), ("fjord.hafen", FjordPlace.Village),
            ("fjord.klippenweg", FjordPlace.CastleRoad), ("fjord.vorburg", FjordPlace.Bailey), ("fjord.rittersaal", FjordPlace.Hall), ("fjord.hochsitz", FjordPlace.Hall) })
        {
            var poi = fjord.FindPoi(anchor.Item1);
            check(poi != null && borderland.CanStandAct10(poi.Xmm, poi.Zmm) && borderland.FjordPlaceAt(poi.Xmm, poi.Zmm) == anchor.Item2,
                "fjord-route-anchor-" + anchor.Item1);
        }
        check(borderland.FjordPlaceAt(-42000, 15000) == FjordPlace.CastleRoad && borderland.FjordPlaceAt(-42000, 68000) == FjordPlace.Bailey &&
            borderland.FjordPlaceAt(-42000, 102000) == FjordPlace.Hall && borderland.FjordPlaceAt(-24000, -4000) == FjordPlace.Village &&
            borderland.FjordPlaceAt(-14000, -4000) == FjordPlace.None, "fjord-threshold-belongs-to-the-space-beyond");

        // An existing station checkpoint loads byte-identically with and without the fjord bake.
        var legacy = AschenzollTests.Station();
        legacy.Progression.AddWeaponUpgrade(2000);
        string old = legacy.Progression.SaveString();
        check(CharacterProgression.TryLoad(old, maps, out var oldProfile) && oldProfile.SaveString() == old &&
            !old.Contains(CharacterProgression.FjordSectionName), "fjord-old-station-save-byte-identical");
        check(!legacy.CanStand(-20000, -4000) && legacy.FjordPlace == FjordPlace.None && legacy.FjordMap == null, "fjord-without-bake-act10-is-the-old-station");

        // Real ticks: station -> ferry -> harbour -> cliff road -> bailey -> knights' hall -> both wings -> high seat.
        var game = new ArenaSimulation(71, oldProfile, BigInteger.One, LootCatalog.Version1, maps);
        check(game.FjordMap == fjord && game.FjordPlace == FjordPlace.None && game.InAschenzoll, "fjord-map-found-at-station");
        Walk(game, -10, -4); Walk(game, -18, -4); check(game.FjordPlace == FjordPlace.HarbourRoad, "fjord-player-on-ferry-pier");
        Walk(game, -42, -4); check(game.FjordPlace == FjordPlace.Village, "fjord-player-enters-settlement");
        Walk(game, -42, 35); check(game.FjordPlace == FjordPlace.CastleRoad, "fjord-player-on-cliff-road");
        Walk(game, -42, 85); check(game.FjordPlace == FjordPlace.Bailey, "fjord-player-in-bailey");
        Walk(game, -42, 114); check(game.FjordPlace == FjordPlace.Hall, "fjord-player-in-knights-hall");
        Walk(game, -64, 114); Walk(game, -20, 114); Walk(game, -42, 114); Walk(game, -42, 133);
        check(game.FjordPlace == FjordPlace.Hall && BorderlandMaps.FjordHeightMm(game.FjordMap, game.PlayerXmm, game.PlayerZmm) == 2400, "fjord-player-on-high-seat");

        // Save in the distant hall: one versioned section binds the bake; the cold read is byte-identical and replays.
        // The woodland checkpoint stores a resting player (no previous-step motion), as at every station save.
        game.SetMoveInput(0, 0); game.Step();
        var x = game.PlayerXmm; var z = game.PlayerZmm;
        string saved = game.Progression.SaveString();
        check(saved.StartsWith("AC22|", StringComparison.Ordinal) && saved.Contains("|" + CharacterProgression.FjordSectionName + "=" + B64(BorderlandMaps.FjordHash.ToString("X16")) + "|"),
            "fjord-hall-save-carries-bound-section");
        check(CharacterProgression.TryLoad(saved, maps, out var restored) && restored.SaveString() == saved, "fjord-hall-save-byte-identical-cold-read");
        check(!CharacterProgression.TryLoad(saved, out _) && !CharacterProgression.TryLoad(saved, withoutFjord, out _), "fjord-hall-save-requires-its-bake");
        var clone = new ArenaSimulation(71, restored, BigInteger.One, LootCatalog.Version1, maps);
        check(clone.PlayerXmm == x && clone.PlayerZmm == z && clone.FjordPlace == FjordPlace.Hall, "fjord-real-save-restores-distant-hall");
        check(clone.ComputeWorldHash() == game.ComputeWorldHash(), "fjord-world-hash-at-restore");
        for (int tick = 0; tick < 30; tick++)
        {
            game.SetMoveInput(0, -10000); clone.SetMoveInput(0, -10000); game.Step(); clone.Step();
            if (game.ComputeWorldHash() != clone.ComputeWorldHash()) throw new InvalidDataException("Fjord replay diverged at tick " + tick);
        }
        check(true, "fjord-real-replay-after-restore");

        // Invalid fjord sections are rejected, even with a valid outer checksum.
        var f = saved.Split('|');
        int at = Array.FindIndex(f, e => e.StartsWith(CharacterProgression.FjordSectionName + "=", StringComparison.Ordinal));
        var wrong = (string[])f.Clone(); wrong[at] = CharacterProgression.FjordSectionName + "=" + B64(BorderlandMaps.RoadHash.ToString("X16"));
        check(!CharacterProgression.TryLoad(Resign(wrong), maps, out _), "fjord-section-wrong-bake-rejected");
        var version = (string[])f.Clone(); version[at] = "fjord.v2=" + B64(BorderlandMaps.FjordHash.ToString("X16"));
        check(!CharacterProgression.TryLoad(Resign(version), maps, out _), "fjord-section-unknown-version-rejected");
        var dropped = f.Where((e, i) => i != at).ToArray(); dropped[3] = (int.Parse(f[3]) - 1).ToString();
        check(!CharacterProgression.TryLoad(Resign(dropped), maps, out _), "fjord-position-without-section-rejected");

        // Back to the station: the section disappears, the old exit to the forest is reachable.
        Walk(clone, -42, 85); Walk(clone, -42, 14); Walk(clone, -42, -4); Walk(clone, -10, -4);
        check(clone.FjordPlace == FjordPlace.None && clone.InAschenzoll && !clone.InFjord, "fjord-player-returns-from-castle-to-original-station");
        string home = clone.Progression.SaveString();
        check(!home.Contains(CharacterProgression.FjordSectionName + "=") && CharacterProgression.TryLoad(home, maps, out var homeProfile) &&
            homeProfile.SaveString() == home, "fjord-station-save-drops-section");
        if (home.StartsWith("AC22|", StringComparison.Ordinal))
        {
            var g = home.Split('|').ToList();
            int count = int.Parse(g[3]);
            g.Insert(4, CharacterProgression.FjordSectionName + "=" + B64(BorderlandMaps.FjordHash.ToString("X16")));
            g[3] = (count + 1).ToString();
            var ordered = g.Take(4).Concat(g.Skip(4).Take(count + 1).OrderBy(e => e.Substring(0, e.IndexOf('=')), StringComparer.Ordinal)).Concat(g.Skip(5 + count)).ToArray();
            check(!CharacterProgression.TryLoad(Resign(ordered), maps, out _), "fjord-section-without-fjord-position-rejected");
        }
        Walk(clone, 0, -18);
        check(clone.AtWoodlandPassage, "fjord-original-woodland-exit-reachable-after-return");
    }
}
