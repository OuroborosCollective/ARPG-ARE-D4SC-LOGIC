using System;
using System.IO;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;

internal static class OpenWorldHubTests
{
    const string Wildwood = "Assets/Resources/ARE/ResourceLand/Wildwood.bytes";
    const string Section = "transport-slate-trail.v1";

    // A real, previously unlocked cliff approach, with time set by its persisted outing.
    static ArenaSimulation Cliff(ulong moon, bool atPad)
    {
        var p = AschenzollTests.Station().Progression;
        p.TravelHunger(2, false);
        var game = new ArenaSimulation(71, p, 1, LootCatalog.Version1);
        game.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
        game.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
        ulong sky = (WorldSkyClock.TicksPerLunarCycle + moon - WorldSkyClock.CurrentLunarTicks(game)) % WorldSkyClock.TicksPerLunarCycle;
        p.ResourceLandRoute = new ResourceLandRouteState(false, OpenWorldPilotCliffPath.GateXmm,
            OpenWorldPilotCliffPath.GateZmm, 71, game.CurrentTick, (int)game.PlayerXmm, (int)game.PlayerZmm, sky);
        if (!new ResourceLandExpedition(File.ReadAllBytes(Wildwood), true).TryBind(game) ||
            !game.TryBeginPilotCliffVisit()) throw new Exception("hub fixture cliff");
        var visit = p.PilotCliffVisit.Value;
        if (atPad) p.SetPilotCliffVisit(visit.With(visit.LengthMm, 0));
        return game;
    }

    static void CheckStation(Action<bool,string> check)
    {
        ForgedWorldMap Read(string map) => ForgedWorldMap.FromBytes(File.ReadAllBytes("Assets/Resources/ARE/" + map + ".bytes"));
        var border = new BorderlandMaps(Read("RegionalMaps/" + RegionNetwork.Aschenstrasse),
            Read("RegionalMaps/" + RegionNetwork.AlteMuehle), Read("RegionalMaps/" + BorderlandMaps.FjordAsset));
        var maps = new JourneyMapCatalog(border, new[] { Read("JourneyMaps/Wald_v1_731904") });
        foreach (var (forward, lateral, moved, enters) in new[] {
            (190, 95, 1, true), (160, -120, 1, true), (200, 0, 1, true), (159, 120, 1, false),
            (200, 200, 1, false), (100, 300, 1, false), (10000, 0, 0, false),
            (10000, 0, -1, false), (-10000, 0, 1, false), (0, 0, 0, false) })
            check(OpenWorldPilotSpokeGeometry.ApproachingGate(forward, lateral, moved) == enters,
                "hub-878-intent-" + forward + "-" + lateral + "-" + moved);
        foreach (bool south in new[] { false, true })
        foreach (bool returning in new[] { false, true })
        {
            int sign = (returning ? 1 : -1) * (south ? -1 : 1);
            bool Reverse(int along, int across)
            {
                var axes = south && returning
                    ? OpenWorldPilotSpokeGeometry.TravelAxes(sign * along, across, south, returning)
                    : OpenWorldPilotSpokeGeometry.TravelAxes(across, sign * along, south, returning);
                return OpenWorldPilotSpokeGeometry.IsReversing(axes, south, returning);
            }
            string key = "hub-878-turn-" + south + "-" + returning;
            check(Reverse(190, 95) && Reverse(200, 0) && Reverse(10000, 0), key + "-live");
            check(!Reverse(159, 120) && !Reverse(-10000, 0) && !Reverse(0, 10000) && !Reverse(0, 0), key + "-quiet");
        }
        // Match LoadJourneyMaps' current primary while keeping the historical cases below.
        var live = new JourneyMapCatalog(border, new[] { Read("JourneyMaps/Wald_256_731906"),
            Read("JourneyMaps/Wald_v1_731904"), Read("JourneyMaps/Wald_v1_731905") }).WithCentralHub();
        CheckEquippedBranch(live, false, check);
        CheckEquippedBranch(live, true, check);
        CheckEquippedReturn(maps.WithCentralHub(), false, check);
        CheckEquippedReturn(maps.WithCentralHub(), true, check);
        if (File.Exists(Wildwood))
        {
            CheckParkedReturn(maps.WithCentralHub(), false, check);
            CheckParkedReturn(maps.WithCentralHub(), true, check);
            CheckParkedReturn(maps.WithCentralHub(), false, check, shield: true);
            CheckParkedReturn(maps.WithCentralHub(), true, check, shield: true);
        }
        foreach (bool central in new[] { false, true })
        {
            var p = AschenzollTests.Station().Progression;
            p.Freight.Clues = 7;
            p.Freight.Choice = FreightChoice.Secured;
            p.Freight.OriginalCollected = p.Freight.Reported = true;
            var game = new ArenaSimulation(71, p, System.Numerics.BigInteger.One, LootCatalog.Version1,
                central ? maps.WithCentralHub() : maps);
            check(game.CanStand(-14500, -4000) == !central, "hub-station-ferry-" + central);
            check(game.FjordBarrierActive == central && game.StationRoadOpen == !central,
                "hub-forest-signs-and-rock-match-exits-" + central);
            game.SetMoveInput(0, 10000);
            for (int i = 0; i < 80 && game.PlayerZmm < 17100; i++) game.Step();
            check(game.PlayerZmm >= 17100 && (game.JourneyPassage == 1) == !central &&
                (game.TryTraversePassage() != null) == !central, "hub-station-exit-" + central);
        }
    }

    // Reach the real narrow exit from off its centreline, with no guest interior
    // privileges. Reopen the parked station so each approach has independent state.
    static void CheckFjordSeam(JourneyMapCatalog maps, string checkpoint, int side, string gear,
        Action<bool,string> check)
    {
        if (!CharacterProgression.TryLoad(checkpoint, maps, out var p) || p.SaveString() != checkpoint)
            throw new Exception("fjord seam station save");
        var game = new ArenaSimulation(71, p, 1, LootCatalog.Version1, maps);
        if (!game.TryBeginPilotHiddenFjordTechnicalVisit())
            throw new Exception("fjord seam entry");
        var start = p.PilotHiddenFjordVisit.Value;
        long pace = ArenaSimulation.PlayerSpeedMmPerTick * p.MoveSpeedBp / 10000;
        ulong tick = game.CurrentTick;
        string key = "fjord-seam-878-" + gear + "-" + side;
        long worst = 0;
        void Step(int x, int z)
        {
            var a = p.PilotHiddenFjordVisit.Value;
            game.SetMoveInput(x, z);
            game.Step();
            var b = p.PilotHiddenFjordVisit.Value;
            long dx = b.WorldXmm - a.WorldXmm, dz = b.WorldZmm - a.WorldZmm;
            worst = Math.Max(worst, dx * dx + dz * dz);
            if (!b.Valid || tick != game.CurrentTick) throw new Exception(key + "-anchor");
        }
        Step(-10000, 0);
        Step(-10000, 0);
        Step(0, side * 10000);
        Step(0, side * 10000);
        var turn = p.PilotHiddenFjordVisit.Value;
        check(turn.WorldXmm < OpenWorldPilotHiddenFjordLayout.EntryX &&
            side * (turn.WorldZmm - start.AnchorZmm) == 2 * pace, key + "-off-axis");
        Step(0, 0);
        check(turn.Token() == p.PilotHiddenFjordVisit.Value.Token(), key + "-stopped");
        for (int i = 0; i < 8 && !p.PilotHiddenFjordVisit.Value.AtAnchor; i++) Step(10000, 0);
        check(worst <= pace * pace, key + "-budget-" + pace + "-worst2-" + worst);
        var end = p.PilotHiddenFjordVisit.Value;
        check(end.WorldXmm == start.AnchorXmm && end.WorldZmm == start.AnchorZmm &&
            game.TryCancelPilotHiddenFjordTechnicalVisit() && game.CurrentTick == tick, key + "-returned");
    }

    static void CheckEquippedBranch(JourneyMapCatalog maps, bool fjord, Action<bool,string> check)
    {
        var start = AschenzollTests.Station();
        var p = start.Progression;
        p.Freight.Clues = 7;
        p.Freight.Choice = FreightChoice.Secured;
        p.Freight.OriginalCollected = p.Freight.Reported = true;
        p.RememberAlchemistCurfewHint();
        p.Equipment.Enable(p);
        var route = new ResourceLandRouteState(false, 263999, 598999, 71, 0, 20000, 0, 301);
        p.SetPilotNorthVisit(new OpenWorldPilotNorthVisit(route, -1));
        var world = new ArenaSimulation(71, p, 1, LootCatalog.Version1, maps);
        world.SetMoveInput(0, 10000);
        for (int i = 0; i < 80 && world.PlayerZmm < 17651; i++) world.Step();
        if (fjord)
        {
            world.SetMoveInput(-10000, 0);
            for (int i = 0; i < 30 && world.PlayerXmm > -13000; i++) world.Step();
        }
        world.SetMoveInput(0, 0);
        if (fjord) CheckFjordSeam(maps, world.SaveHealthCheckpoint(), 1, "unarmed", check);
        if (!world.TryEquipWeapon(WeaponMasteryTests.Give(p, WeaponFamily.Shield).KillOrdinal))
            throw new Exception("branch shield");
        if (fjord)
        {
            string equipped = world.SaveHealthCheckpoint();
            CheckFjordSeam(maps, equipped, -1, "shield", check);
            CheckFjordSeam(maps, equipped, 1, "shield", check);
        }
        string key = fjord ? "hidden-fjord" : "station-road";
        if (!(fjord ? world.TryBeginPilotHiddenFjordTechnicalVisit() : world.TryBeginPilotRoadTransit()))
            throw new Exception($"branch {key} {world.PlayerXmm},{world.PlayerZmm} passage {world.JourneyPassage} map {maps.Primary.ContentHash:X}");
        long pace = ArenaSimulation.PlayerSpeedMmPerTick * p.MoveSpeedBp / 10000;
        ulong tick = world.CurrentTick;
        (long X, long Z) Pose() => fjord
            ? (world.Progression.PilotHiddenFjordVisit.Value.WorldXmm, world.Progression.PilotHiddenFjordVisit.Value.WorldZmm)
            : (world.Progression.PilotRoadTransit.Value.WorldXmm, world.Progression.PilotRoadTransit.Value.WorldZmm);
        void Walk(int direction)
        {
            var a = Pose();
            world.SetMoveInput(fjord ? -10000 * direction : 0, fjord ? 0 : 10000 * direction);
            world.Step();
            var b = Pose();
            long dx = b.X - a.X, dz = b.Z - a.Z;
            check(pace < ArenaSimulation.PlayerSpeedMmPerTick && (fjord ? -dx : dz) * direction > 0 &&
                dx * dx + dz * dz <= pace * pace && world.CurrentTick == tick,
                "equipped-path-878-" + key + "-" + direction);
        }
        if (fjord)
        {
            var before = Pose();
            world.SetMoveInput(-196, 60);
            world.Step();
            var after = Pose();
            long dx = after.X - before.X, dz = after.Z - before.Z;
            check(dx < 0 && dz > 0 && dx * dx + dz * dz <= pace * pace && world.CurrentTick == tick,
                "equipped-path-878-fjord-diagonal");
            world.SetMoveInput(196, -60);
            world.Step();
            check(Pose() == before, "equipped-path-878-fjord-retrace");
        }
        if (!fjord)
        {
            foreach (var (x, z, expected) in new[] { (60, 196, 9607), (10000, 300, 299), (120, 159, 0) })
            {
                var road = world.Progression.PilotRoadTransit.Value;
                var input = road.ReadInput(x, z);
                world.SetMoveInput(input.X, input.Z);
                world.Step();
                long distance = world.Progression.PilotRoadTransit.Value.DistanceMm - road.DistanceMm;
                long projected = pace * expected / 10000;
                check(distance >= Math.Max(0, projected - 1) && distance <= projected &&
                    world.CurrentTick == tick, "station-road-878-projection-" + x);
                input = road.ReadInput(x, -z);
                world.SetMoveInput(input.X, input.Z);
                world.Step();
                check(world.Progression.PilotRoadTransit.Value.DistanceMm == road.DistanceMm,
                    "station-road-878-return-" + x);
            }
        }
        Walk(1);
        world.SetMoveInput(0, 0);
        string state = world.SaveHealthCheckpoint();
        if (!CharacterProgression.TryLoad(state, maps, out var loaded) || loaded.SaveString() != state)
            throw new Exception("branch save " + key);
        var stopped = Pose();
        world = new ArenaSimulation(71, loaded, 1, LootCatalog.Version1, maps);
        world.Step();
        check(Pose() == stopped && world.CurrentTick == tick, "equipped-stop-878-" + key);
        Walk(-1);
        check(fjord ? world.TryCancelPilotHiddenFjordTechnicalVisit() : world.TryCancelPilotRoadTransit(),
            "equipped-cancel-878-" + key);
    }

    // A station checkpoint fixture uses the two authored landings. Start
    // with a normal save/read cycle, not a bound Wildwood scene. Only
    // CheckParkedReturn below exercises the actual expedition handoff.
    static void CheckEquippedReturn(JourneyMapCatalog maps, bool south, Action<bool,string> check)
    {
        var start = AschenzollTests.Station();
        var p = start.Progression;
        p.Equipment.Enable(p);
        if (!start.TryEquipWeapon(WeaponMasteryTests.Give(p, WeaponFamily.Shield).KillOrdinal))
            throw new Exception("station shield");
        var spoke = south ? OpenWorldPilotSpoke.South : OpenWorldPilotSpoke.North;
        var route = new ResourceLandRouteState(false, south ? 362454 : 263999, south ? 1575 : 598999,
            71, 0, 20000, 0, 301);
        int x = (int)OpenWorldPilotSpokeGeometry.LocalArrivalX(spoke);
        int z = (int)OpenWorldPilotSpokeGeometry.LocalArrivalZ(spoke);
        p.SetPilotNorthVisit(new OpenWorldPilotNorthVisit(route, -1, x, z, spoke));
        p.Woodland.SavedAct = 10;
        p.Woodland.SavedX = x;
        p.Woodland.SavedZ = z;
        p.Woodland.SavedHealth = start.PlayerHealth;
        p.Woodland.SavedResource = start.Resource;

        ArenaSimulation Reload(string raw)
        {
            if (!CharacterProgression.TryLoad(raw, maps, out var save) || save.SaveString() != raw)
                throw new Exception("station save " + spoke);
            return new ArenaSimulation(71, save, 1, LootCatalog.Version1, maps);
        }

        var station = Reload(p.SaveString());
        if (!station.TryBeginPilotNorthReturn()) throw new Exception("station exit " + spoke);
        long pace = ArenaSimulation.PlayerSpeedMmPerTick * station.Progression.MoveSpeedBp / 10000;
        string label = "station-gear-878-" + spoke;
        check(pace > 0 && pace < ArenaSimulation.PlayerSpeedMmPerTick, label + "-pace");
        ulong tick = station.CurrentTick;
        int toward = south ? 10000 : -10000;
        // Project the same light stick as PollPilotNorth before committing to the return.
        int light = south ? 190 : -190;
        var axes = OpenWorldPilotSpokeGeometry.TravelAxes(south ? light : 95, south ? 95 : light, south, true);
        station.SetMoveInput(axes.Across, axes.Along);
        long origin = station.Progression.PilotNorthVisit.Value.DistanceMm;
        Step(station, -1, label + "-light");
        long moved = origin - station.Progression.PilotNorthVisit.Value.DistanceMm;
        // (190,95) has integer length 212. Only the longitudinal component
        // drives this straight section, even after a change of axes at the Fjord.
        long projected = pace * (190 * 10000 / 212) / 10000;
        check(moved >= projected - 1 && moved <= projected, label + "-light-projection");
        station.SetMoveInput(0, toward);
        for (int i = 0; i < 4; i++) Step(station, -1, label + "-return-" + i);
        station.SetMoveInput(0, 0);
        var resumed = Reload(station.SaveHealthCheckpoint());
        resumed.Step();
        check(resumed.CurrentTick == tick && resumed.Progression.PilotNorthVisit.Value.DistanceMm ==
            station.Progression.PilotNorthVisit.Value.DistanceMm, label + "-resume");
        resumed.SetMoveInput(0, -toward);
        for (int i = 0; i < 6; i++)
        {
            var at = resumed.Progression.PilotNorthVisit.Value;
            if (at.DistanceMm == at.LengthMm) break;
            Step(resumed, 1, label + "-reverse-" + i);
        }
        check(resumed.TryCancelPilotNorthReturn() && resumed.CurrentTick == tick &&
            resumed.PlayerXmm == x && resumed.PlayerZmm == z, label + "-landing");

        void Step(ArenaSimulation game, int sign, string name)
        {
            var a = game.Progression.PilotNorthVisit.Value;
            game.Step();
            var b = game.Progression.PilotNorthVisit.Value;
            long dx = b.WorldXmm - a.WorldXmm, dz = b.WorldZmm - a.WorldZmm;
            check(sign * (b.DistanceMm - a.DistanceMm) > 0 &&
                dx * dx + dz * dz <= pace * pace && game.CurrentTick == tick, name);
        }
    }

    static void CheckParkedReturn(JourneyMapCatalog maps, bool south, Action<bool,string> check, bool shield = false)
    {
        var p = AschenzollTests.Station().Progression;
        p.TravelHunger(2, false);
        var village = new ArenaSimulation(71, p, 1, LootCatalog.Version1, maps);
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        if (shield)
        {
            p.Equipment.Enable(p);
            if (!village.TryEquipWeapon(WeaponMasteryTests.Give(p, WeaponFamily.Shield).KillOrdinal))
                throw new Exception("hub outbound shield");
        }
        long pace = ArenaSimulation.PlayerSpeedMmPerTick * p.MoveSpeedBp / 10000;
        var route = new ResourceLandRouteState(false, south ? 362454 : 263999, south ? 1575 : 598999,
            71, village.CurrentTick, (int)village.PlayerXmm, (int)village.PlayerZmm, 301);
        p.ResourceLandRoute = route;
        var data = File.ReadAllBytes(Wildwood);
        if (!new ResourceLandExpedition(data, true).TryBind(village) ||
            !(south ? village.TryBeginPilotSouthTransit() : village.TryBeginPilotNorthTransit()))
            throw new Exception("hub parked departure " + south);
        village.SetMoveInput(0, south ? -10000 : 10000);
        for (int i = 0; i < 900; i++)
        {
            var v = p.PilotNorthTransit.Value;
            if (v.DistanceMm == v.LengthMm) break;
            village.Step();
            var next = p.PilotNorthTransit.Value;
            long dx = next.WorldXmm - v.WorldXmm, dz = next.WorldZmm - v.WorldZmm;
            if (next.DistanceMm <= v.DistanceMm || dx * dx + dz * dz > pace * pace)
                throw new Exception("hub outbound stride " + v.Spoke);
        }
        var arrival = village.TryPreparePilotNorthStation();
        if (arrival == null) throw new Exception("hub parked arrival " + south);
        // Old station saves may have no health seed. Normal startup uses its
        // fallback here, while the actual village remains parked with seed 71.
        string raw = arrival.Progression.SaveString();
        if (!CharacterProgression.TryLoad(raw, maps, out var saved) || saved.SaveString() != raw)
            throw new Exception("hub parked station reload " + south);
        var station = new ArenaSimulation(0xA11CE2026UL, saved, 1, LootCatalog.Version1, maps);
        if (!station.TryBeginPilotNorthReturn()) throw new Exception("hub parked station exit " + south);
        station.SetMoveInput(0, south ? 10000 : -10000);
        for (int i = 0; i < 900 && saved.PilotNorthVisit.Value.DistanceMm > 0; i++) station.Step();
        var land = new ResourceLandExpedition(data, true);
        var back = station.TryPreparePilotNorthWildwood(land);
        check(back != null && back.CurrentTick == route.ParkedTick && back.PlayerHealth == station.PlayerHealth &&
            back.Progression.ResourceLandRoute?.VillageSeed == 71 && land.Xmm == route.Xmm && land.Zmm == route.Zmm &&
            WorldSkyClock.CurrentLunarTicks(station) == WorldSkyClock.CurrentLunarTicks(back) &&
            saved.PilotNorthVisit.Value.DistanceMm == 0, "hub-return-uses-parked-village-seed-" + south + (shield ? "-shield" : ""));
    }

    static void ProtectedWitness(CharacterProgression p)
    {
        p.Freight.Clues = 7;
        p.Freight.Choice = FreightChoice.Secured;
        p.Freight.OriginalCollected = p.Freight.Reported = true;
        p.RememberAlchemistCurfewHint();
        p.RememberMetMasterAlchemist();
        p.RememberAcceptedAlchemistEscape();
        p.RememberAlchemistFjordAdmission();
        p.RememberAlchemistFjordCrossing();
        for (var stage = PilotFjordGuestStage.Requested; stage <= PilotFjordGuestStage.CrescentKnown; stage++)
            if (!p.AdvancePilotFjordGuestStage(stage)) throw new Exception("hub guest fixture " + stage);
    }

    static void Lesson(Action<bool,string> check)
    {
        var p = AschenzollTests.Station().Progression;
        ProtectedWitness(p);
        var game = new ArenaSimulation(71, p, 1, LootCatalog.Version1);
        p.SetPilotNorthVisit(new OpenWorldPilotNorthVisit(default, -1));
        game.SetMoveInput(0, 10000);
        for (int i = 0; i < 80 && game.PlayerZmm < 17651; i++) game.Step();
        game.SetMoveInput(-10000, 0);
        for (int i = 0; i < 30 && game.PlayerXmm > -13000; i++) game.Step();
        if (!game.TryBeginPilotHiddenFjordEscortVisit())
            throw new Exception($"hub fissure {game.PlayerXmm},{game.PlayerZmm}");
        check(!game.TrySlateAction(SlateStage.Lesson), "hub-no-lesson-outside-lodging");
        var anchor = p.PilotHiddenFjordVisit.Value;
        for (int dx = -1000; dx <= 1000; dx += 500)
        {
            long x = OpenWorldPilotFjordGuestLayout.LodgingX + dx, z = OpenWorldPilotFjordGuestLayout.LodgingZ;
            if (OpenWorldPilotFjordGuestLayout.CanStand(x, z, true))
            {
                p.SetPilotHiddenFjordVisit(anchor.WithPose(x,z));
                break;
            }
        }
        p.SetSection("transport-alchemist-guest-right.v1", "guarded");
        var clue = game.TryHearAlchemistTransportClue();
        check(clue.Accepted && clue.Text.Contains("Halbmond") && !clue.Text.Contains("Suche") &&
            !game.TryHearAlchemistTransportClue().Accepted, "hub-statement-no-premature-order-or-replay");
        check(game.AtPilotFjordLodging && game.SlateAction == SlateStage.Lesson &&
            !game.TrySlateAction(SlateStage.Accepted), "hub-lesson-before-offer");
        int stock = p.Crafting.PotionCount(PotionType.Ward);
        check(game.TrySlateAction(SlateStage.Lesson) && !game.TrySlateAction(SlateStage.Lesson) &&
            p.Crafting.PotionCount(PotionType.Ward) == stock + 1 &&
            p.SlateTrail == SlateStage.Lesson, "hub-one-batch-no-auto-accept");
        check(game.TrySlateAction(SlateStage.Accepted) && !game.TrySlateAction(SlateStage.Accepted) &&
            !game.TrySlateAction(SlateStage.Tracks), "hub-accept-once-no-remote-search");
    }

    static void CheckWaiting(Action<bool,string> check)
    {
        var g = Cliff(19735, true);
        var p = g.Progression;
        check(!g.TryWaitForSlateWindow(), "hub-no-wait-without-letter");
        ProtectedWitness(p);
        foreach (var step in new[] { SlateStage.Lesson, SlateStage.Accepted, SlateStage.Tracks, SlateStage.Vessel, SlateStage.Letter })
            if (!p.RecordSlateStep(step)) throw new Exception("wait fixture " + step);
        void Wait(ulong expected)
        {
            var a = OpenWorldPilotProjection.Capture(g);
            var stage = p.SlateTrail;
            var tick = g.CurrentTick;
            var forge = p.Social.Forge.ProcessedTicks;
            int health = g.ActiveResourceLand.ExpeditionHealth;
            check(g.CanWaitForSlateWindow && g.TryWaitForSlateWindow() && !g.TryWaitForSlateWindow() &&
                WorldSkyClock.CurrentLunarTicks(g) == expected, "hub-wait-first-open-tick-" + expected);
            var b = OpenWorldPilotProjection.Capture(g);
            check(a.WorldXmm == b.WorldXmm && a.WorldZmm == b.WorldZmm && a.Location == b.Location &&
                stage == p.SlateTrail && tick == g.CurrentTick && forge == p.Social.Forge.ProcessedTicks &&
                health == g.ActiveResourceLand.ExpeditionHealth && !p.PilotBlackCityTechnicalVisit.HasValue,
                "hub-wait-sky-only-" + expected);
            string save = g.SaveHealthCheckpoint();
            check(CharacterProgression.TryLoad(save, out var saved) && saved.SaveString() == save &&
                saved.ResourceLandRoute?.SkyTicks == g.ActiveResourceLand.SkyTicks,
                "hub-wait-reload-" + expected);
        }
        Wait(37866);
        check(g.TryBeginPilotUpperCliffVisit(), "hub-wait-and-reveal");
        g.SetMoveInput(0,0);
        for (int i = 0; i < 534; i++) g.Step();
        check(!g.CanWaitForSlateWindow, "hub-no-wait-on-climb");
        p.SetPilotUpperCliffVisit(new OpenWorldPilotUpperCliffVisit(OpenWorldPilotUpperCliffPath.LengthMm,0));
        Wait(19200);
        for (int i = 0; i < 535; i++) g.Step();
        g.SetMoveInput(10000,0);
        g.Step();
        check(!p.PilotBlackCityTechnicalVisit.HasValue && g.CanWaitForSlateWindow, "hub-no-entry-credit-after-wait");
    }

    static void Travel(Action<bool,string> check)
    {
        var game = Cliff(19100, false);
        var p = game.Progression;
        ProtectedWitness(p);
        var lower = p.PilotCliffVisit.Value;
        p.SetPilotCliffVisit(lower.With(lower.JoinLengthMm + ArenaSimulation.SlateTracksMm, 0));
        check(!game.TrySlateTarget(out _, out _) && !game.TrySlateAction(SlateStage.Tracks),
            "hub-never-inspect-before-acceptance");
        p.RecordSlateStep(SlateStage.Lesson);
        p.RecordSlateStep(SlateStage.Accepted);
        void Step(long x, long z) { game.SetMoveInput(x,z); game.Step(); }
        void Reload(string phase)
        {
            string s = game.SaveHealthCheckpoint();
            check(CharacterProgression.TryLoad(s, out var saved) && saved.SlateTrail == p.SlateTrail &&
                saved.SaveString() == s, "hub-canonical-reload-" + phase);
        }
        foreach (var stage in new[] { SlateStage.Tracks, SlateStage.Vessel, SlateStage.Letter })
        {
            for (int i = 0; i < 16 && game.SlateAction != stage; i++) Step(10000,0);
            check(!game.TrySlateAction(SlateStage.Guard) && game.TrySlateAction(stage) &&
                !game.TrySlateAction(stage), "hub-only-next-" + stage);
            Reload(stage.ToString());
        }
        p.SetPilotCliffVisit(lower.With(lower.LengthMm,0));
        check(!game.TryBeginPilotUpperCliffVisit(), "hub-letter-alone-insufficient");
        for (int i = 0; i < 110 && !game.CanBeginPilotUpperCliffVisit; i++) Step(0,0);
        check(game.TryBeginPilotUpperCliffVisit() && p.SlateTrail == SlateStage.Revealed,
            "hub-reveal-requires-letter-and-window");
        p.SetPilotUpperCliffVisit(new OpenWorldPilotUpperCliffVisit(OpenWorldPilotUpperCliffPath.LengthMm,0));
        Step(10000,0);
        for (int i = 0; i < 8; i++) Step(10000,0);
        check(p.PilotBlackCityTechnicalVisit?.Xmm == ArenaSimulation.SlateGuardX &&
            !game.TrySlateAction(SlateStage.Reception) && game.TrySlateAction(SlateStage.Guard),
            "hub-guard-before-reception");
        Reload("guard");
        for (int i = 0; i < 20; i++) Step(10000,0);
        for (int i = 0; i < 7; i++) Step(0,-10000);
        check(game.TrySlateAction(SlateStage.Reception) && !game.TrySlateAction(SlateStage.Reception) &&
            !game.TrySlateTarget(out _,out _), "hub-reception-final");
        Reload("reception");
        for (int i = 0; i < 7; i++) Step(0,10000);
        for (int i = 0; i < 535 && WorldSkyClock.CurrentLunarTicks(game) < 19734; i++) Step(0,0);
        for (int i = 0; i < 25; i++) Step(-10000,0);
        check(p.PilotBlackCityTechnicalVisit?.Xmm < OpenWorldPilotBlackCityTechnicalLayout.GateX,
            "hub-free-exit-after-window");
        for (int i = 0; i < 3; i++) Step(10000,10000);
        check(p.PilotBlackCityTechnicalVisit?.Xmm < OpenWorldPilotBlackCityTechnicalLayout.GateX,
            "hub-no-diagonal-reentry-after-window");
        // A held thumb rarely produces exactly zero lateral input at the 7 m wide exit.
        for (int i = 0; i < 10 && p.PilotBlackCityTechnicalVisit.HasValue; i++)
        {
            var a = OpenWorldPilotProjection.Capture(game);
            Step(-9900, 900);
            var b = OpenWorldPilotProjection.Capture(game);
            long dx = a.WorldXmm - b.WorldXmm, dz = a.WorldZmm - b.WorldZmm;
            check(dx*dx + dz*dz <= ArenaSimulation.PlayerSpeedMmPerTick * ArenaSimulation.PlayerSpeedMmPerTick,
                "hub-analog-exit-speed-" + i);
        }
        check(!p.PilotBlackCityTechnicalVisit.HasValue && p.PilotUpperCliffVisit?.AtCityThreshold == true,
            "hub-analog-rejoins-cliff-outside-window");
    }

    static void CheckCliffInput(Action<bool, string> check)
    {
        const int gateX = OpenWorldPilotCliffPath.GateXmm, gateZ = OpenWorldPilotCliffPath.GateZmm;
        var anchor = new OpenWorldPilotCliffVisit(gateX, gateZ, 0, 0);
        check(OpenWorldPilotCliffPath.ValidAnchor(gateX, gateZ), "cliff-input-878-anchor");
        foreach (var (x, z) in new[] { (190, 95), (160, -120), (200, 0), (1900, 950) })
        {
            string key = "cliff-input-878-" + x + "-" + z;
            var delta = ResourceLandExpedition.MoveDelta(x, z, 10000, true);
            long fromX = gateX - delta.X, fromZ = gateZ - delta.Z;
            check(ResourceLandExpedition.ValidPosition(fromX, fromZ, false) &&
                OpenWorldPilotCliffPath.ApproachingGate(x, z, fromX, fromZ, gateX, gateZ), key + "-enter");
            var input = ArenaSimulation.NormalizeMoveInput(x, z);
            var advanced = anchor.Advance(input.X, input.Z, ArenaSimulation.PlayerSpeedMmPerTick);
            check(advanced.DistanceMm > 0 && !OpenWorldPilotCliffPath.WantsReturn(x, z, anchor.Tangent),
                key + "-forward");
            check(OpenWorldPilotCliffPath.WantsReturn(-x, -z, anchor.Tangent) &&
                OpenWorldPilotCliffPath.WantsReturn(-z, x, (0, -10000)), key + "-return");
        }

        bool Enters(long x, long z, int dx, int dz, int oldX = -600, int oldZ = 0) =>
            OpenWorldPilotCliffPath.ApproachingGate(x, z, gateX + oldX, gateZ + oldZ, gateX + dx, gateZ + dz);
        check(!Enters(159, 120, 0, 0) && !Enters(0, 0, 0, 0) &&
            !OpenWorldPilotCliffPath.WantsReturn(-159, -120, anchor.Tangent), "cliff-input-878-quiet");
        check(!Enters(10000, 0, 1, 0) && !Enters(10000, 0, -600, 0) &&
            !Enters(10000, 0, -601, 0) && !Enters(-10000, 0, 0, 0), "cliff-input-878-overshoot-or-backtrack");
        check(!Enters(1000, 9000, -100, 300) && !Enters(10000, 0, -100, 600) &&
            !Enters(0, 10000, 0, 0), "cliff-input-878-miss");
    }

    internal static void Run(Action<bool, string> check)
    {
        CheckCliffInput(check);
        CheckStation(check);
        Lesson(check);
        var original = CharacterProgression.CreateEntryProfile();
        string before = original.SaveString();
        check(CharacterProgression.TryLoad(before, out var copy) && copy.SaveString() == before,
            "hub-legacy-byte-identical");
        foreach (string value in new[] { "lesson", "accepted", "tracks", "vessel", "letter", "revealed", "guard", "reception", "other" })
        {
            original.SetSection(Section, value);
            check(!CharacterProgression.TryLoad(original.SaveString(), out _), "hub-reject-unearned-" + value);
        }

        for (ulong tick = 0; tick < WorldSkyClock.TicksPerLunarCycle; tick++)
        {
            bool open = (tick >= 19200 && tick <= 19734) || (tick >= 37866 && tick <= 38399);
            if (OpenWorldPilotGates.BlackCityTimeAllowsTravel(tick, false) != open ||
                !OpenWorldPilotGates.BlackCityTimeAllowsTravel(tick, true))
                throw new Exception("hub lunar crossing at " + tick);
        }

        if (File.Exists(Wildwood))
        {
            CheckWaiting(check);
            Travel(check);
            var early = Cliff(19200, true);
            check(WorldSkyClock.CurrentLunarTicks(early) == 19200 &&
                early.Progression.PilotCliffVisit.Value.AtWaitingPad, "hub-open-window-real-pad");
            check(!early.CanBeginPilotUpperCliffVisit && !early.TryBeginPilotUpperCliffVisit() &&
                !early.Progression.PilotUpperCliffVisit.HasValue, "hub-moon-alone-does-not-reveal-city");
        }
    }
}
