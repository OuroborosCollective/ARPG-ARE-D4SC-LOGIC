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
        // Version 2: every building carries name and footprint; its anchor stands reachable in front of it.
        var layout = borderland.FjordLayout;
        check(layout.Zones.Count == WFRotwellenFjordPlan.Parcels.Length && layout.Buildings.Count == WFRotwellenFjordPlan.Solids.Length &&
            layout.Zones.Any(zone => zone.Name == "Rotwellenhafen" && zone.Place == FjordPlace.Village), "fjord-v2-zone-names");
        var hall = layout.Buildings.FirstOrDefault(b => b.Name == "Halle der Roten");
        check(hall != null && hall.Place == FjordPlace.Village && hall.West == -61000 && hall.East == -50000 && hall.South == 3000 && hall.North == 13000,
            "fjord-v2-hall-of-the-reds-footprint");
        foreach (var b in layout.Buildings)
            check(borderland.CanStandAct10(b.AnchorXmm, b.AnchorZmm) && !b.Covers(b.AnchorXmm, b.AnchorZmm) &&
                !borderland.CanStandAct10((b.West + b.East) / 2, (b.South + b.North) / 2), "fjord-v2-building-blocks-and-anchor-stands-" + b.Id);
        check(layout.Buildings.Count(b => b.Place == FjordPlace.Village) == 4 && layout.Buildings.Count(b => b.Place == FjordPlace.Bailey) == 4 &&
            layout.Buildings.Count(b => b.Place == FjordPlace.Hall) == 4, "fjord-v2-buildings-per-place");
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

        Respawn(check, maps, old);
        Party(check, maps, withoutFjord);
        var roadMaps = new[] { Read("JourneyMaps/Wald_256_731906"), forest, Read("JourneyMaps/Wald_v1_731905") };
        var all = new JourneyMapCatalog(borderland, roadMaps);
        RuntimeReadback(check, all);
        FjordAfterJourney(check, all, new JourneyMapCatalog(new BorderlandMaps(road, mill), roadMaps));
    }

    // #878/#877: returning to the station leaves a parked route inside AC20.
    // The fjord certificate belongs to the enclosing AC22 even if AC21 sits between them.
    static void FjordAfterJourney(Action<bool, string> check, JourneyMapCatalog maps, JourneyMapCatalog withoutFjord)
    {
        foreach (bool skill in new[] { false, true })
        {
            string tag = skill ? "fjord-after-journey-skill-" : "fjord-after-journey-";
            var route = JourneyPilotTests.Enter(maps);
            JourneyPilotTests.Walk(route, route.JourneyGeometry.ReturnX, route.JourneyGeometry.ReturnZ, false);
            var station = route.TryTraversePassage() ?? throw new Exception(tag + "no-return-passage");
            var p = station.Progression;
            check(!station.InJourney && p.Journey.Active && p.Journey.Location == 0, tag + "returned");
            if (skill) p.WeaponMastery.Record(WeaponFamily.Sword, 40);
            string parked = p.Journey.Token();
            string before = station.SaveHealthCheckpoint();
            check(CharacterProgression.TryLoad(before, maps, out var home) && home.SaveString() == before,
                tag + "outside-loads");

            Walk(station, -10, -4);
            Walk(station, -18, -4);
            Walk(station, -42, -4);
            check(station.InFjord && p.Journey.Token() == parked, tag + "harbour");
            string saved = station.SaveHealthCheckpoint();
            var container = saved.Split('|');
            int at = Array.FindIndex(container, x => x.StartsWith(CharacterProgression.FjordSectionName + "=", StringComparison.Ordinal));
            check(container[0] == "AC22" && at >= 4, tag + "section");
            string Decode(string text) => Encoding.UTF8.GetString(Convert.FromBase64String(text));
            string inner = Decode(container[2]);
            check(inner.StartsWith(skill ? "AC21|" : "AC20|", StringComparison.Ordinal), tag + "layer");
            var journey = (skill ? Decode(inner.Split('|')[1]) : inner).Split('|');
            check(journey[0] == "AC20" && Decode(journey[2]) == parked, tag + "journey");
            check(!CharacterProgression.TryLoad(inner, maps, out _), tag + "no-naked-base");
            check(!CharacterProgression.TryLoad(saved, withoutFjord, out _), tag + "needs-bake");
            var missing = container.Where((_, i) => i != at).ToArray();
            missing[3] = (int.Parse(container[3]) - 1).ToString();
            check(!CharacterProgression.TryLoad(Resign(missing), maps, out _), tag + "needs-section");
            var wrong = (string[])container.Clone();
            wrong[at] = CharacterProgression.FjordSectionName + "=" + B64(BorderlandMaps.RoadHash.ToString("X16"));
            check(!CharacterProgression.TryLoad(Resign(wrong), maps, out _), tag + "wrong-bake");

            // Recompute only the enclosing checksums. The AC20 checksum must be checked independently.
            var damaged = (string[])container.Clone();
            journey[4] = (journey[4][0] == '0' ? "1" : "0") + journey[4].Substring(1);
            string broken = string.Join("|", journey);
            if (skill)
            {
                var mastery = inner.Split('|');
                mastery[1] = B64(broken);
                broken = Resign(mastery);
            }
            damaged[2] = B64(broken);
            check(!CharacterProgression.TryLoad(Resign(damaged), maps, out _), tag + "inner-checksum");

            check(CharacterProgression.TryLoad(saved, maps, out var loaded) && loaded.SaveString() == saved &&
                loaded.Journey.Token() == parked && loaded.StableHash == p.StableHash, tag + "byte-identical");
            if (loaded == null) continue;
            var resume = new ArenaSimulation(loaded.HealthCheckpointSeedOr(71), loaded, BigInteger.One, LootCatalog.Version1, maps);
            check(resume.ResumeHealthCheckpoint() && resume.InFjord && resume.PlayerXmm == station.PlayerXmm &&
                resume.PlayerZmm == station.PlayerZmm && resume.PlayerHealth == station.PlayerHealth, tag + "cold");
        }
    }

    // PlayMode FjordhafenBisKlippenburg: the runtime fixture also carries the secured freight evidence (AC19) and, in a
    // second pass, weapon skill (AC21). Their nested readers compared the full re-save, which already holds the fjord
    // section, against their own layer, so ArenaRuntime's readback rejected every save beyond the ferry joint.
    static void RuntimeReadback(Action<bool, string> check, JourneyMapCatalog maps)
    {
        foreach (bool skill in new[] { false, true })
        {
            var p = CharacterProgression.CreateEntryProfile();
            for (int i = 0; i < 4; i++) p.DiscoverHungerClue();
            p.ChooseHungerSupply(HungerChoice.Protect);
            p.Investigation.Active = true; p.Investigation.Clues = 7; p.Investigation.Approach = SealApproach.Investigated; p.Investigation.TraceFound = true; p.Investigation.Reported = true;
            p.Rattler.Active = true; p.Rattler.BrandExamined = true; p.Rattler.Reported = true; p.Rattler.Creature.Health = 0; p.Rattler.Creature.LootGranted = true;
            p.Woodland.Accept(71UL); p.Woodland.Enter(); p.Woodland.ReachedAschenzoll = true;
            p.Freight.Clues = 7; p.Freight.Choice = FreightChoice.Secured; p.Freight.OriginalCollected = true; p.Freight.Reported = true;
            p.TravelHunger(10, false); p.Social.EnableForge(); p.Equipment.Enable(p); p.AddWeaponUpgrade(2000);
            if (skill) p.WeaponMastery.Record(WeaponFamily.Sword, 40); // Prepared fixture as InstallJourneyStationFixture; route and saves below are real.
            var game = new ArenaSimulation(71, p, BigInteger.One, LootCatalog.Version1, maps);
            string tag = skill ? "-skill" : "";
            foreach (var w in new[] { (-10, -4), (-18, -4), (-42, -4), (-42, 14), (-42, 55), (-42, 83), (-42, 108), (-42, 114), (-64, 114), (-20, 114), (-42, 114), (-42, 133) })
            {
                Walk(game, w.Item1, w.Item2);
                // ArenaRuntime.WriteCharacterCheckpoint: the health checkpoint string must load and keep the progression hash.
                string saved = game.SaveHealthCheckpoint();
                check(CharacterProgression.TryLoad(saved, maps, out var verified) && verified.StableHash == game.Progression.StableHash &&
                    verified.SaveString() == game.Progression.SaveString(), "fjord-runtime-readback" + tag + "-" + game.FjordPlace + w);
            }
            check(game.FjordPlace == FjordPlace.Hall && BorderlandMaps.FjordHeightMm(game.FjordMap, game.PlayerXmm, game.PlayerZmm) == 2400, "fjord-runtime-route-on-high-seat" + tag);
            string hall = game.Progression.SaveString();
            bool coldOk = CharacterProgression.TryLoad(hall, maps, out var cold);
            check(hall.StartsWith("AC22|", StringComparison.Ordinal) && coldOk && cold.SaveString() == hall &&
                cold.Freight.Choice == FreightChoice.Secured && !CharacterProgression.TryLoad(hall, out _), "fjord-runtime-hall-save-byte-identical" + tag);
            if (!coldOk) throw new InvalidDataException("runtime hall save rejected");
            var resumed = new ArenaSimulation(71, cold, BigInteger.One, LootCatalog.Version1, maps);
            check(resumed.PlayerXmm == game.PlayerXmm && resumed.PlayerZmm == game.PlayerZmm && resumed.FjordPlace == FjordPlace.Hall, "fjord-runtime-hall-save-restores" + tag);
            if (skill) continue;
            // Invalid freight evidence stays rejected inside the fjord container (reported without collected original).
            var f = hall.Split('|');
            string inner = Encoding.UTF8.GetString(Convert.FromBase64String(f[2]));
            var g = inner.Split('|');
            check(g[0] == "AC19" && g[2] == "1,7,1,0,1,0,1", "fjord-runtime-freight-layer-inside-container");
            g[2] = "1,7,1,0,0,0,1";
            f[2] = B64(Resign(g));
            check(!CharacterProgression.TryLoad(Resign(f), maps, out _), "fjord-runtime-invalid-freight-rejected");
            g[2] = "1,7,1,0,1,0,1"; f[2] = B64(Resign(g));
            check(CharacterProgression.TryLoad(Resign(f), maps, out _), "fjord-runtime-resigned-control-loads");
        }
    }

    // Owner 7.12.: death in the fjord or the cliff castle restarts at the Aschenzoll station (existing act-10 rule).
    static void Respawn(Action<bool, string> check, JourneyMapCatalog maps, string station)
    {
        if (!CharacterProgression.TryLoad(station, maps, out var profile)) throw new InvalidDataException("station fixture");
        var game = new ArenaSimulation(71, profile, BigInteger.One, LootCatalog.Version1, maps);
        Walk(game, -10, -4); Walk(game, -42, -4); Walk(game, -42, 85); Walk(game, -42, 114);
        var hurt = typeof(ArenaSimulation).GetMethod("ReceiveDamage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        for (int i = 0; i < 1000 && !game.GameOver; i++) { hurt.Invoke(game, new object[] { 1000 }); game.Step(); }
        check(game.GameOver && game.FjordPlace == FjordPlace.Hall, "fjord-player-falls-in-knights-hall");
        string fallen = game.Progression.SaveString();
        check(fallen.Contains(CharacterProgression.FjordSectionName + "=") && CharacterProgression.TryLoad(fallen, maps, out _), "fjord-fallen-checkpoint-loads");
        // Same calls as ArenaRuntime.Restart outside the journey.
        game.RestartBorderlandPlayer(); game.Progression.Road.RestartPlayer(); game.Progression.Investigation.RestartPlayer();
        game.Progression.Woodland.RestartPlayer(); game.PrepareVillagePlayerRestart();
        string restart = game.Progression.SaveString();
        bool reloaded = CharacterProgression.TryLoad(restart, maps, out var again);
        check(reloaded && again.SaveString() == restart && !CharacterProgression.TryLoad(restart, out _), "fjord-restart-checkpoint-roundtrips-with-bake");
        if (!reloaded) throw new InvalidDataException("restart checkpoint rejected");
        var back = new ArenaSimulation(71, again, BigInteger.One, LootCatalog.Version1, maps);
        check(back.InAschenzoll && !back.InFjord && back.FjordPlace == FjordPlace.None && back.PlayerXmm == 0 && back.PlayerZmm == -15000 &&
            back.PlayerHealth == back.MaxPlayerHealth && !back.GameOver, "fjord-death-respawns-at-aschenzoll-station");
        back.SetMoveInput(0, 0); back.Step();
        restart = back.Progression.SaveString();
        check(!restart.Contains(CharacterProgression.FjordSectionName + "=") && CharacterProgression.TryLoad(restart, maps, out _), "fjord-first-station-tick-drops-section");
        check(CharacterProgression.TryLoad(restart, out _), "fjord-restart-at-station-needs-no-bake");
    }

    // The rescued hunter follows through real ticks into the hall; its position is checked against the bake.
    static void Party(Action<bool, string> check, JourneyMapCatalog maps, JourneyMapCatalog withoutFjord)
    {
        var p = CompanionForgeTests.RescueFixture().Progression;
        var rescue = new ArenaSimulation(73, p, 1, LootCatalog.Version1);
        HunterEncounterTests.Move(rescue, HunterEncounter.HunterX, HunterEncounter.HunterZ);
        if (!rescue.RecruitHunter().Accepted) throw new InvalidDataException("companion fixture recruit failed");
        for (int i = p.HungerStage; i < 4; i++) p.DiscoverHungerClue();
        p.ChooseHungerSupply(HungerChoice.Protect);
        p.Investigation.Active = true; p.Investigation.Clues = 7; p.Investigation.Approach = SealApproach.Investigated; p.Investigation.TraceFound = true; p.Investigation.Reported = true;
        p.Rattler.Active = true; p.Rattler.Creature.Health = 0; p.Rattler.Creature.LootGranted = true; p.Rattler.BrandExamined = true; p.Rattler.Reported = true;
        p.Woodland.Accept(991); p.Woodland.Enter();
        p.Woodland.ReachedAschenzoll = true; p.TravelHunger(10, false); p.Social.EnableForge();
        p.AddWeaponUpgrade(2000); // Explicit station fixture as in JourneyPilotTests; everything below runs real ticks.
        if (!CharacterProgression.TryLoad(p.SaveString(), maps, out var loaded)) throw new InvalidDataException("party station fixture");
        var game = new ArenaSimulation(71, loaded, BigInteger.One, LootCatalog.Version1, maps);
        var hunter = game.Progression.Companion;
        check(game.CompanionPresent && hunter.Area == 10, "fjord-party-companion-at-station");
        Walk(game, -10, -4); Walk(game, -42, -4); Walk(game, -42, 35); Walk(game, -42, 85); Walk(game, -42, 114);
        for (int i = 0; i < 40; i++) { game.SetMoveInput(0, 0); game.Step(); }
        check(game.CompanionPresent && hunter.Xmm < BorderlandMaps.FjordEdgeXmm && hunter.Zmm > 60000 &&
            maps.Borderland.CanStandAct10(hunter.Xmm, hunter.Zmm), "fjord-party-companion-follows-into-hall");
        string saved = game.Progression.SaveString();
        check(CharacterProgression.TryLoad(saved, maps, out var restored) && restored.SaveString() == saved &&
            restored.Companion.Xmm == hunter.Xmm && restored.Companion.Zmm == hunter.Zmm, "fjord-party-save-roundtrip");
        check(!CharacterProgression.TryLoad(saved, withoutFjord, out _), "fjord-party-save-requires-bake");
        var scope = maps.Borderland.ForFjordCheckpoint(false);
        var token = restored.Companion.Token().Split(',');
        check(CompanionState.TryRead(string.Join(",", token), restored, out _, scope) && !CompanionState.TryRead(string.Join(",", token), restored, out _),
            "fjord-party-companion-position-needs-fjord-scope");
        token[7] = token[9] = "-55000"; token[8] = token[10] = "8000";
        check(!CompanionState.TryRead(string.Join(",", token), restored, out _, scope), "fjord-party-companion-inside-hall-of-the-reds-rejected");
        var resumed = new ArenaSimulation(71, restored, BigInteger.One, LootCatalog.Version1, maps);
        for (int tick = 0; tick < 20; tick++)
        {
            game.SetMoveInput(0, -10000); resumed.SetMoveInput(0, -10000); game.Step(); resumed.Step();
        }
        check(game.PlayerXmm == resumed.PlayerXmm && game.PlayerZmm == resumed.PlayerZmm &&
            game.Progression.Companion.Xmm == resumed.Progression.Companion.Xmm && game.Progression.Companion.Zmm == resumed.Progression.Companion.Zmm,
            "fjord-party-replay-after-restore");

        // Owner 7.12. (#264): death in the hall restarts at the station and the following hunter rejoins beside the player,
        // so after the first station tick no fjord coordinates remain. A waiting hunter keeps its place and its section.
        foreach (bool waiting in new[] { false, true })
        {
            string tag = waiting ? "waiting" : "following";
            if (!CharacterProgression.TryLoad(saved, maps, out var again)) throw new InvalidDataException("party hall fixture");
            var doomed = new ArenaSimulation(71, again, BigInteger.One, LootCatalog.Version1, maps);
            var h = doomed.Progression.Companion;
            if (waiting) check(doomed.DismissCompanion().Accepted && h.Status == CompanionStatus.Waiting, "fjord-party-hunter-waits-in-hall");
            long hx = h.Xmm, hz = h.Zmm;
            for (int i = 0; i < 2000 && !doomed.GameOver; i++) { doomed.ApplyEnvironmentalDamage(1000); doomed.Step(); }
            check(doomed.GameOver && doomed.FjordPlace == FjordPlace.Hall, "fjord-party-player-falls-in-hall-" + tag);
            // Same calls as ArenaRuntime.Restart.
            doomed.RestartBorderlandPlayer(); doomed.Progression.Road.RestartPlayer(); doomed.Progression.Investigation.RestartPlayer();
            doomed.Progression.Woodland.RestartPlayer(); doomed.PrepareVillagePlayerRestart();
            string checkpoint = doomed.Progression.SaveString();
            check(CharacterProgression.TryLoad(checkpoint, maps, out var gate) && gate.SaveString() == checkpoint, "fjord-party-restart-checkpoint-loads-" + tag);
            var back = new ArenaSimulation(71, doomed.Progression, doomed.CryptDepth, LootCatalog.Version1, maps);
            bool rejoined = back.RejoinCompanionAfterRestart();
            var c = back.Progression.Companion;
            long dx = c.Xmm - back.PlayerXmm, dz = c.Zmm - back.PlayerZmm;
            if (!waiting)
                check(rejoined && back.InAschenzoll && back.PlayerXmm == 0 && back.PlayerZmm == -15000 && back.CompanionPresent &&
                    dx * dx + dz * dz <= 1200L * 1200L && c.PreviousXmm == c.Xmm && c.PreviousZmm == c.Zmm && back.CanStand(c.Xmm, c.Zmm),
                    "fjord-party-hunter-rejoins-beside-player-at-station");
            else
                check(!rejoined && c.Status == CompanionStatus.Waiting && c.Xmm == hx && c.Zmm == hz, "fjord-party-waiting-hunter-stays-in-hall");
            back.SetMoveInput(0, 0); back.Step();
            string station = back.Progression.SaveString();
            bool section = station.Contains(CharacterProgression.FjordSectionName + "=");
            if (!waiting)
                check(!section && CharacterProgression.TryLoad(station, withoutFjord, out var plain) && plain.SaveString() == station &&
                    CharacterProgression.TryLoad(station, out var bare) && bare.SaveString() == station, "fjord-party-station-save-after-restart-needs-no-bake");
            else
                check(section && !CharacterProgression.TryLoad(station, withoutFjord, out _) && CharacterProgression.TryLoad(station, maps, out var kept) &&
                    kept.SaveString() == station, "fjord-party-waiting-hunter-keeps-fjord-section");
        }
    }
}
