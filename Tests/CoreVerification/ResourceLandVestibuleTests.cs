using System;
using System.IO;
using AreArpg.Core;
using AreArpg.TestFixtures;

internal static class ResourceLandVestibuleTests
{
    // Owner-provisioned and gitignored: public CI has no Wildwood layout, the owner's checkout has it.
    private const string WildwoodLayoutPath = "Assets/Resources/ARE/ResourceLand/Wildwood.bytes";

    // The room targets of the walks below (and of the PlayMode route): the new house (#280) and the west wing.
    private static readonly (string Name, long X, long Z)[] RoomTargets = {
        ("vestibule", 482953, 565630), ("north-salon", 480015, 585473), ("bowl-table", 481640, 586866),
        ("dining-room", 497943, 580845), ("side-chamber", 504117, 564198), ("kitchen", 465874, 588683),
        ("west-door", 465629, 593582), ("reading-room", 459569, 594862), ("ancestor-gallery-door", 459176, 593047),
        ("map-room", 442208, 596631), ("west-chapel", 430088, 599191), ("sacristy", 420168, 599191),
        ("guest-book", 452297, 598258)
    };

    // Waypoints of the walk through the new house, from the approach on the porch to the west wing's reading room, and back.
    private static readonly (string Name, long[] Points)[] HouseWay = {
        ("vestibule", new long[] { 482953, 565630 }),
        ("north-salon", new long[] { 483291, 577442, 484383, 582577, 480015, 585473 }),
        ("bowl-table", new long[] { 481640, 586866 }),
        ("dining-room", new long[] { 494439, 582995, 494283, 582261, 494424, 581720, 497943, 580845 }),
        ("side-chamber", new long[] { 489518, 581485, 489154, 579774, 502979, 571468, 502563, 569512, 504117, 564198 }),
        ("kitchen", new long[] { 502334, 570839, 502438, 571328, 501808, 571973, 466325, 585393, 466481, 586126, 465466, 587364, 465874, 588683 }),
        ("west-door", new long[] { 465629, 593582 }),
        ("reading-room", new long[] { 460444, 593799, 459466, 594007, 459569, 594862 })
    };
    private static readonly long[] HouseWayBack = { 459711, 593955, 465631, 592952, 466142, 590543, 471059, 583620, 483313, 575137, 483105, 574159, 481814, 560251 };
    private static readonly long[] HallToBowl = { 483291, 577442, 484383, 582577, 481375, 585261, 481640, 586866 };
    private static readonly long[] BowlToHall = { 485548, 585652, 483105, 574159, 482953, 565630 };
    private static readonly long[] BowlToBook = { 485111, 586000, 484019, 580865, 473942, 582752, 466273, 585148, 466481, 586126, 464503, 588847, 465387, 593004, 461260, 596437, 452297, 598258 };

    // #878. Exercise the original #277 mask, the published seeded checkpoint
    // and canonical rejection in the full save container, without a test parser.
    private static void GatherSectionContract878(Action<bool, string> require)
    {
        const string section = "wildwood-gathering.v1";
        foreach (var token in new[] { "1,9", "2,0000000000000000,0,0", "2,FEDEC001FF001122,17,131081" })
        {
            var p = new CharacterProgression();
            p.SetSection(section, token);
            string save = p.SaveString();
            require(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save &&
                loaded.TryGetSection(section, out var kept) && kept == token, "gather-878-accept-" + token);
        }
        foreach (var token in new[] { "1,09", "1,262144", "2,0000000000000457,3,262144",
            "2,0000000000000457,03,0", "2,abc0000000000000,0,0", "2,0000000000000457,18446744073709551616,0" })
        {
            var p = new CharacterProgression();
            p.SetSection(section, token);
            require(!CharacterProgression.TryLoad(p.SaveString(), out _), "gather-878-refuse-" + token);
        }
    }

    // Real Wildwood layout and real skill rewards. The spot is selected from
    // this revision's terrain, because the two released spot plans differ.
    private static void AuthoredGatherCheckpoint878(Action<bool, string> require)
    {
        const string section = "wildwood-gathering.v1";
        const ulong seed = 1111;
        var data = File.ReadAllBytes(WildwoodLayoutPath);
        var p = CharacterProgression.CreateEntryProfile();
        require(p.EnterVillage(), "gather-878-village");
        p.Social.EnableForge();
        var game = new ArenaSimulation(9863, p);
        require(game.CompleteArrivalScene(), "gather-878-arrival");
        VillagePlaceTests.Walk(game, 20000, 0);
        var land = new ResourceLandExpedition(data);
        require(land.TryBind(game) && land.GatherSpotCount == 9, "gather-878-real-layout");

        ResourceLandExpedition Reopen(string checkpoint, out ArenaSimulation cold)
        {
            if (!CharacterProgression.TryLoad(checkpoint, out var loaded) || loaded.SaveString() != checkpoint)
                throw new InvalidOperationException("Wildwood checkpoint did not round-trip");
            cold = new ArenaSimulation(9863, loaded);
            var next = new ResourceLandExpedition(data);
            if (!next.TryBind(cold)) throw new InvalidOperationException("Wildwood rebind failed");
            return next;
        }

        // Old pilot/Pallisade saves carry no section. First #277 saves contain a
        // mask only. A published seeded save must not be re-rolled during binding.
        string unseeded = p.SaveString();
        require(!p.TryGetSection(section, out _) && Reopen(unseeded, out _).GatherSpotUses(0) == 0,
            "gather-878-old-route-without-section");
        foreach (var token in new[] { "1,9", "2,FEDEC001FF001122,17,131081" })
        {
            if (!CharacterProgression.TryLoad(unseeded, out var old)) throw new InvalidOperationException("Bad fixture");
            old.SetSection(section, token);
            var resumed = Reopen(old.SaveString(), out var rebound);
            require(resumed.GatherSpotUses(0) == 1 && resumed.GatherSpotUses(1) == 2 &&
                resumed.GatherSpotUses(8) == (token[0] == '1' ? 0 : 2) &&
                rebound.Progression.TryGetSection(section, out var state) && state == token,
                "gather-878-existing-mask-and-seed-survive-bind-" + token[0]);
        }

        land.SetGatherSeed(seed);
        int target = -1;
        long nearest = long.MaxValue;
        for (int i = 0; i < land.GatherSpotCount; i++)
        {
            long x = land.GatherSpotX(i) - land.Xmm, z = land.GatherSpotZ(i) - land.Zmm;
            long d = x * x + z * z;
            if (d < nearest) { target = i; nearest = d; }
        }
        for (int step = 0; step < 180 && land.NearGatherSpot < 0; step++)
        {
            long x = land.GatherSpotX(target) - land.Xmm, z = land.GatherSpotZ(target) - land.Zmm;
            long scale = Math.Max(Math.Abs(x), Math.Abs(z));
            land.Step(x * 10000 / scale, z * 10000 / scale, p.MoveSpeedBp);
        }
        require(land.NearGatherSpot == target && target >= 0, "gather-878-reached-on-foot");
        for (int use = 1; use <= 3; use++)
        {
            require(land.TryGatherSpot(target, out _) && land.GatherSpotUses(target) == use,
                "gather-878-earned-use-" + use);
            string saved = p.SaveString();
            var restored = Reopen(saved, out var rebuilt);
            string expected = "2,0000000000000457," + use + "," + (use << (2 * target));
            require(restored.Xmm == land.Xmm && restored.Zmm == land.Zmm && restored.NearGatherSpot == target &&
                restored.GatherSpotX(target) == land.GatherSpotX(target) && restored.GatherSpotZ(target) == land.GatherSpotZ(target) &&
                rebuilt.Progression.Crafting.Token() == p.Crafting.Token(), "gather-878-position-and-stock-" + use);
            require(restored.GatherSpotUses(target) == use && restored.GatherSpotAvailable(target) == (use < 3),
                "gather-878-use-count-after-cold-load-" + use);
            require(rebuilt.Progression.TryGetSection(section, out var exact) && exact == expected,
                "gather-878-seed-sequence-and-mask-" + use);
        }
        var exhausted = Reopen(p.SaveString(), out var after);
        string before = after.Progression.SaveString();
        require(!exhausted.TryGatherSpot(target, out _) && after.Progression.SaveString() == before,
            "gather-878-no-fourth-action-without-rest");
        // Apply the actual lantern rest effect. Rest resets the uses, never
        // the action counter, and the next yield must continue the sequence.
        game.RefillFlaskAndGatherSpots();
        var rested = Reopen(p.SaveString(), out var restedGame);
        require(rested.GatherSpotUses(target) == 0 && rested.GatherSpotAvailable(target) &&
            restedGame.Progression.TryGetSection(section, out var reset) && reset == "2,0000000000000457,3,0",
            "gather-878-rest-preserves-seed-and-sequence");
        require(rested.TryGatherSpot(target, out _) && restedGame.Progression.TryGetSection(section, out var nextToken) &&
            nextToken == "2,0000000000000457,4," + (1 << (2 * target)), "gather-878-next-action-after-rest");
    }

    // #878. Exercise the exact integer position seen by the camera on each
    // real bridge tick. No authored Wildwood meshes or route override required.
    // Endpoints sampled on the two real hub walks. This part also runs without the private landscape.
    private static void SpokeStepContract878(Action<bool, string> require)
    {
        Check(OpenWorldPilotSpoke.North, 262328, 597240, 0, -12520, 217646, 220126);
        Check(OpenWorldPilotSpoke.South, 362387, 1930, -17480, -4000, 150759, 153237);

        void Check(OpenWorldPilotSpoke spoke, int x, int z, int stationX, int stationZ, long outbound, long inbound)
        {
            var route = new OpenWorldPilotNorthTransit(x, z, 0, spoke);
            long ax = route.StartXmm, az = route.StartZmm;
            string label = "spoke-step-878-" + spoke;
            require(route.AtNorthGate && route.LengthMm == outbound && ArenaSimulation.TickMs == 100, label + "-source");
            CheckLeg(route.TargetXmm, route.TargetZmm, outbound, "-landing");
            CheckLeg(OpenWorldPilotSpokeGeometry.WorldX(spoke, stationX, stationZ),
                OpenWorldPilotSpokeGeometry.WorldZ(spoke, stationX, stationZ), inbound, "-return");

            void CheckLeg(long bx, long bz, long length, string leg)
            {
                (long X, long Z) Point(long d) => OpenWorldPilotSpokeGeometry.Position(spoke, ax, az, bx, bz, d);
                long Advance(long d, long step) => OpenWorldPilotSpokeGeometry.Advance(spoke, ax, az, bx, bz, d, step);
                long Squared(long from, long to)
                {
                    var p = Point(from);
                    var q = Point(to);
                    long dx = q.X - p.X, dz = q.Z - p.Z;
                    return dx * dx + dz * dz;
                }

                require(OpenWorldPilotSpokeGeometry.Length(spoke, ax, az, bx, bz) == length &&
                    Point(0) == (ax, az) && Point(length) == (bx, bz), label + leg + "-exact");
                foreach (int sign in new[] { 1, -1 })
                foreach (bool mixed in new[] { false, true })
                {
                    int[] inputs = mixed ? new[] { 12, 309, 620, 123, 619, 201 } : new[] { 620 };
                    long d = sign > 0 ? 0 : length, end = length - d;
                    bool idle = true, bounded = true, maximal = true;
                    for (int tick = 0; d != end && tick < 2000; tick++)
                    {
                        idle &= Advance(d, 0) == d;
                        long budget = inputs[tick % inputs.Length];
                        long requested = Math.Max(0, Math.Min(length, d + sign * budget));
                        long next = Advance(d, sign * budget);
                        if (sign * (next - d) <= 0 || sign * (requested - next) < 0 ||
                            Squared(d, next) == 0 || Squared(d, next) > budget * budget)
                        {
                            bounded = false;
                            break;
                        }
                        if (next != requested)
                            maximal &= Squared(d, requested) > budget * budget && Squared(d, next + sign) > budget * budget;
                        d = next;
                    }
                    string name = label + leg + (sign > 0 ? "-forward" : "-back") + (mixed ? "-mixed" : "-full");
                    require(idle && bounded && maximal && d == end && Advance(end, sign * 620) == end, name);
                }
            }
        }
    }

    private static void FailedBridgeLanding878(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "bridge-abort-878-enter");
        progress.Social.EnableForge();
        var game = new ArenaSimulation(9863, progress);
        require(game.CompleteArrivalScene(), "bridge-abort-878-arrival");
        game.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
        game.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
        game.SetMoveInput(0, 0);
        long x = game.PlayerXmm, z = game.PlayerZmm;
        ulong tick = game.CurrentTick;
        string gate = progress.SaveString();
        require(!OpenWorldPilotBridge.TryAbortFailedDeparture(game) &&
            progress.SaveString() == gate, "bridge-abort-878-refuse-idle");
        require(OpenWorldPilotBridge.TryBeginDeparture(game), "bridge-abort-878-start");
        game.SetMoveInput(10000, 0);
        game.Step();
        string midway = progress.SaveString();
        require(progress.OpenWorldPilotTransit.Value.DistanceMm > 0 &&
            !OpenWorldPilotBridge.TryAbortFailedDeparture(game) &&
            progress.SaveString() == midway, "bridge-abort-878-refuse-midway");
        for (int i = 0; i < 320; i++)
        {
            var position = progress.OpenWorldPilotTransit.Value;
            if (position.DistanceMm == position.LengthMm) break;
            game.SetMoveInput(10000, 0);
            game.Step();
        }
        var end = progress.OpenWorldPilotTransit.Value;
        require(end.DistanceMm == end.LengthMm && OpenWorldPilotBridge.AnchorMatches(game, end),
            "bridge-abort-878-reached-end");
        require(OpenWorldPilotBridge.TryAbortFailedDeparture(game) && !progress.OpenWorldPilotTransit.HasValue &&
            !progress.ResourceLandRoute.HasValue && game.ActiveResourceLand == null, "bridge-abort-878-release");
        require(ArenaSimulation.TickMs == 100 && tick == game.CurrentTick && x == game.PlayerXmm &&
            z == game.PlayerZmm && progress.SaveString() == gate, "bridge-abort-878-original-anchor-and-save");
        require(!OpenWorldPilotBridge.TryAbortFailedDeparture(game) &&
            CharacterProgression.TryLoad(progress.SaveString(), out var saved) && saved.SaveString() == gate &&
            !saved.OpenWorldPilotTransit.HasValue, "bridge-abort-878-no-retry-on-reopen");

        require(!OpenWorldPilotBridge.TryAbortUnavailableExterior(game) && progress.SaveString()==gate,
            "bridge-preload-failure-refuse-no-transit");
        require(OpenWorldPilotBridge.TryBeginDeparture(game), "bridge-preload-failure-start");
        game.SetMoveInput(10000,0);
        game.Step();
        require(progress.OpenWorldPilotTransit.Value.DistanceMm>0 &&
            progress.OpenWorldPilotTransit.Value.DistanceMm<progress.OpenWorldPilotTransit.Value.LengthMm,
            "bridge-preload-failure-midway");
        require(OpenWorldPilotBridge.TryAbortUnavailableExterior(game) && !progress.OpenWorldPilotTransit.HasValue &&
            !progress.ResourceLandRoute.HasValue && game.ActiveResourceLand==null,
            "bridge-preload-failure-recover-original-anchor");
        require(game.CurrentTick==tick && game.PlayerXmm==x && game.PlayerZmm==z &&
            progress.SaveString()==gate && CharacterProgression.TryLoad(progress.SaveString(),out _),
            "bridge-preload-failure-canonical-home");

    }


    private static void BridgeStepContract878(Action<bool, string> require)
    {
        foreach (int lane in new[] { -3, 0, 3 })
        {
            string label = "bridge-step-878-" + lane;
            var progress = CharacterProgression.CreateEntryProfile();
            require(progress.EnterVillage(), label + "-village");
            progress.Social.EnableForge();
            var game = new ArenaSimulation(9863, progress);
            require(game.CompleteArrivalScene(), label + "-arrival");
            game.SetMoveInput(10000, 0);
            for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
            game.SetMoveInput(0, 10000);
            for (int i = 0; i < 52 && game.PlayerZmm < -350 + lane * 620; i++) game.Step();

            long homeX = game.PlayerXmm, homeZ = game.PlayerZmm;
            ulong tick = game.CurrentTick;
            require(ArenaSimulation.TickMs == 100 && homeZ != 0 && OpenWorldPilotBridge.TryBeginDeparture(game),
                label + "-off-axis");
            foreach (int sign in new[] { 1, -1 })
            {
                string route = label + (sign > 0 ? "-east" : "-west");
                var start = progress.OpenWorldPilotTransit.Value;
                long end = sign > 0 ? start.LengthMm : 0;
                bool bounded = true;
                for (int i = 0; i < 420 && progress.OpenWorldPilotTransit.Value.DistanceMm != end; i++)
                {
                    var before = progress.OpenWorldPilotTransit.Value;
                    bool diagonal = i % 4 == 2;
                    long x = sign * (diagonal ? 6000 : 10000);
                    game.SetMoveInput(x, diagonal ? 8000 : 0);
                    game.Step();
                    var after = progress.OpenWorldPilotTransit.Value;
                    long dx = after.Xmm - before.Xmm, dz = after.Zmm - before.Zmm;
                    long limit = ArenaSimulation.PlayerSpeedMmPerTick * Math.Abs(x) / 10000;
                    long advanced = sign * (after.DistanceMm - before.DistanceMm);
                    bounded &= advanced > 0 && advanced <= limit && dx * dx + dz * dz <= limit * limit &&
                        game.CurrentTick == tick && after.ParkedTick == tick;
                }
                require(bounded, route + "-no-projected-overspeed");
                require(game.AtWildwoodBridgeEntry == (sign > 0), route + "-landing-direction");
                var endpoint = progress.OpenWorldPilotTransit.Value;
                require(endpoint.DistanceMm == end && endpoint.Xmm == (sign > 0 ? OpenWorldPilotTransitState.EndXmm : homeX) &&
                    endpoint.Zmm == (sign > 0 ? OpenWorldPilotTransitState.EndZmm : homeZ), route + "-physical-endpoint");
                string checkpoint = progress.SaveString();
                game.SetMoveInput(0, 0);
                game.Step();
                require(progress.SaveString() == checkpoint && CharacterProgression.TryLoad(checkpoint, out var saved) &&
                    saved.SaveString() == checkpoint && saved.OpenWorldPilotTransit?.DistanceMm == end, route + "-neutral-save");
            }
            require(OpenWorldPilotBridge.TryFinishAtVillage(game) && game.PlayerXmm == homeX &&
                game.PlayerZmm == homeZ && game.CurrentTick == tick, label + "-anchor-restored");
        }
    }

    // The projected foot position includes the rotating lateral offset.
    private static void CliffStepContract878(Action<bool, string> require)
    {
        const int x = OpenWorldPilotCliffPath.GateXmm, z = OpenWorldPilotCliffPath.GateZmm;
        const long speed = ArenaSimulation.PlayerSpeedMmPerTick;
        var bend = new OpenWorldPilotCliffVisit(x, z, 224500, -750);
        var step = bend.AdvanceCliff(null, 9489, 3156, speed);
        bool Within((long X, long Y, long Z) a, (long X, long Y, long Z) b, long cap)
        {
            long dx = a.X - b.X, dz = a.Z - b.Z;
            return dx * dx + dz * dz <= cap * cap;
        }
        require(ArenaSimulation.TickMs == 100 && speed == 620 && bend.WorldPose.X == 1044057 &&
            bend.WorldPose.Z == -15481 && step.Distance > bend.DistanceMm &&
            Within(bend.WorldPose, bend.With(step.Distance, step.Offset).WorldPose, speed), "cliff-step-878-bend");
        require(bend.AdvanceCliff(null, 0, 0, speed) == (bend.DistanceMm, bend.OffsetMm) &&
            bend.AdvanceCliff(null, 9489, 3156, 0) == (bend.DistanceMm, bend.OffsetMm), "cliff-step-878-idle");

        foreach (bool upper in new[] { false, true })
        foreach (int side in new[] { -1, 0, 1 })
        foreach (int dir in new[] { 1, -1 })
        {
            var lower = new OpenWorldPilotCliffVisit(x, z - 350, 0, 0);
            if (upper) lower = lower.With(lower.LengthMm, 0);
            long length = upper ? OpenWorldPilotUpperCliffPath.LengthMm : lower.LengthMm;
            long d = dir == 1 ? 0 : length, l = 0, target = length - d;
            bool valid = true;
            int samples = 0;
            for (; d != target && samples < 5000; samples++)
            {
                OpenWorldPilotUpperCliffVisit? top = upper ? new OpenWorldPilotUpperCliffVisit(d, l) : null;
                if (!upper) lower = lower.With(d, l);
                var t = top?.Tangent ?? lower.Tangent;
                long lateral = Math.Abs(l) < 690 ? side * 3600 : 0;
                long along = dir * (lateral == 0 ? 10000 : 9329);
                long cap = samples % 5 == 0 ? 465 : speed;
                var next = lower.AdvanceCliff(top, (along * t.X - lateral * t.Z) / 10000,
                    (along * t.Z + lateral * t.X) / 10000, cap);
                var point = upper ? OpenWorldPilotUpperCliffPath.Pose(next.Distance, next.Offset)
                    : lower.With(next.Distance, next.Offset).WorldPose;
                long limit = upper ? OpenWorldPilotUpperCliffPath.MaxOffset(next.Distance) : lower.With(next.Distance, 0).MaxOffsetMm;
                valid &= dir * (next.Distance - d) > 0 && Math.Abs(next.Offset) <= limit &&
                    Within(top?.WorldPose ?? lower.WorldPose, point, cap);
                (d, l) = next;
            }
            require(valid && samples > 0 && d == target && l == 0,
                $"cliff-step-878-upper-{upper}-side-{side}-direction-{dir}");
        }
    }


    private static void CliffStepContract879(Action<bool, string> require)
    {
        const long speed = ArenaSimulation.PlayerSpeedMmPerTick;
        OpenWorldPilotCliffVisit At(long d, long side) => new OpenWorldPilotCliffVisit(
            OpenWorldPilotCliffPath.GateXmm, OpenWorldPilotCliffPath.GateZmm, d, side);
        bool Within(OpenWorldPilotCliffVisit a, OpenWorldPilotCliffVisit b, long limit)
        {
            var p = a.WorldPose;
            var q = b.WorldPose;
            long dx = q.X - p.X, dz = q.Z - p.Z;
            return dx * dx + dz * dz <= limit * limit && Math.Abs(b.OffsetMm) <= b.MaxOffsetMm;
        }
        var bend = At(224500, -750);
        var moved = bend.Advance(9489, 3156, speed);
        var p = bend.WorldPose;
        var q = moved.WorldPose;
        Console.WriteLine($"Cliff 879: ({p.X},{p.Z}) -> ({q.X},{q.Z}) budget {speed}");
        require(speed == 620 && moved.DistanceMm > bend.DistanceMm && Within(bend, moved, speed),
            "cliff-879-outside-bend");
        require(bend.Advance(0, 0, speed).Token() == bend.Token() &&
            bend.Advance(9489, 3156, 0).Token() == bend.Token(), "cliff-879-idle");
        require(At(0, 0).Advance(5000, 0, speed).DistanceMm == speed / 2, "cliff-879-analog");
        foreach (int side in new[] { -750, 0, 750 })
        foreach (int sign in new[] { 1, -1 })
        {
            long length = OpenWorldPilotCliffPath.LengthMm;
            var v = At(sign > 0 ? 0 : length, 0);
            long end = sign > 0 ? length : 0;
            bool valid = true;
            int steps = 0;
            while (v.DistanceMm != end && steps++ < 10000)
            {
                var t = v.Tangent;
                long budget = steps % 3 == 0 ? 370 : speed;
                var next = v.Advance(sign * t.X, sign * t.Z, budget);
                if (!Within(v, next, budget) || sign * (next.DistanceMm - v.DistanceMm) <= 0 ||
                    !OpenWorldPilotCliffVisit.TryRead(next.Token(), out var saved) ||
                    saved.WorldPose != next.WorldPose) { valid = false; break; }
                v = At(next.DistanceMm, Math.Sign(side) * next.MaxOffsetMm);
            }
            require(valid && v.DistanceMm == end && v.OffsetMm == 0, $"cliff-879-sweep-{side}-{sign}");

            var anchor = At(length, 0);
            long upperLength = OpenWorldPilotUpperCliffPath.LengthMm;
            var upper = new OpenWorldPilotUpperCliffVisit(sign > 0 ? 0 : upperLength, 0);
            long upperEnd = sign > 0 ? upperLength : 0;
            valid = true;
            steps = 0;
            while (upper.DistanceMm != upperEnd && steps++ < 10000)
            {
                var t = upper.Tangent;
                long budget = steps % 3 == 0 ? 370 : speed;
                var step = anchor.AdvanceCliff(upper, sign * t.X, sign * t.Z, budget);
                var next = new OpenWorldPilotUpperCliffVisit(step.Distance, step.Offset);
                long dx = next.WorldPose.X - upper.WorldPose.X, dz = next.WorldPose.Z - upper.WorldPose.Z;
                if (dx * dx + dz * dz > budget * budget || Math.Abs(next.OffsetMm) > next.MaxOffsetMm ||
                    sign * (next.DistanceMm - upper.DistanceMm) <= 0 ||
                    !OpenWorldPilotUpperCliffVisit.TryRead(next.Token(), out var saved) ||
                    saved.WorldPose != next.WorldPose) { valid = false; break; }
                upper = new OpenWorldPilotUpperCliffVisit(step.Distance, Math.Sign(side) * next.MaxOffsetMm);
            }
            require(valid && upper.DistanceMm == upperEnd && upper.OffsetMm == 0, $"cliff-879-upper-sweep-{side}-{sign}");
        }
    }

    private static void WildwoodRecovery879(Action<bool, string> require)
    {
        foreach (bool bind in new[] { false, true })
        {
            if (bind && !File.Exists(WildwoodLayoutPath)) continue;
            var p = CharacterProgression.CreateEntryProfile();
            require(p.EnterVillage(), "recovery-879-village-" + bind);
            p.Social.EnableForge();
            var game = new ArenaSimulation(9863, p);
            require(game.CompleteArrivalScene(), "recovery-879-arrival-" + bind);
            game.SetMoveInput(10000, 0);
            for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
            game.SetMoveInput(0, 10000);
            for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
            game.SetMoveInput(0, 0);
            var leg = new OpenWorldPilotNorthTransit(262328, 597240, 620, OpenWorldPilotSpoke.North);
            p.ResourceLandRoute = new ResourceLandRouteState(false, leg.LocalXmm, leg.LocalZmm,
                game.ResourceLandWorldSeed, game.CurrentTick, (int)game.PlayerXmm, (int)game.PlayerZmm);
            var land = bind ? new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath), true) : null;
            if (bind) require(land.TryBind(game), "recovery-879-layout-bound");
            p.SetPilotNorthTransit(leg);
            require(p.TryGetSection(OpenWorldPilotNorthTransit.Id, out _), "recovery-879-route-present-" + bind);
            require(bind ? land.AbandonToVillage() : ResourceLandExpedition.ForgetRoute(game),
                "recovery-879-release-" + bind);
            require(game.ActiveResourceLand == null && !p.ResourceLandRoute.HasValue && !p.PilotNorthTransit.HasValue &&
                !p.TryGetSection(OpenWorldPilotNorthTransit.Id, out _) &&
                CharacterProgression.TryLoad(p.SaveString(), out var saved) && saved.SaveString() == p.SaveString(),
                "recovery-879-no-orphan-" + bind);
        }
    }

    public static void Run(Action<bool, string> require)
    {
        SectionContract(require);
        GatherSectionContract878(require);
        BridgeStepContract878(require);
        FailedBridgeLanding878(require);
        SpokeStepContract878(require);
        CliffStepContract878(require);
        OpenWorldHubTests.Run(require);
        CliffStepContract879(require);
        WildwoodRecovery879(require);
        GuestBookContract(require);
        MansionCurseTests.Run(require);
        SkullBearerSlotContract(require);
        SkyOrbitToken(require);
        if (File.Exists(WildwoodLayoutPath))
        {
            Console.WriteLine("RESOURCE_LAND_LAYOUT authored Wildwood.bytes; mansion candle, traveler and guest-book route runs");
            AuthoredVestibule(require);
            AuthoredOldSaveInHouse(require);
            AuthoredSkyOrbit(require);
            AuthoredGatherCheckpoint878(require);
            AuthoredPlayModeRoute(require);
            AuthoredBridgeReturn(require);
            PilotSkyReturn878(require);
            AuthoredSkullBearerApproach(require);
            LeaveOnlyFromThePorch(require);
        }
        else Console.WriteLine("RESOURCE_LAND_LAYOUT absent (owner-provisioned, gitignored); authored mansion route (candle, traveler, guest book) skipped");
        DoorClearanceBoundary(require);
        PassageWalk(require);
        GuestBookApproach(require);
        WildwoodWingWalls(require);
        MansionLayoutContract(require);
        OldHouseFightSettles(require);
        AnnexDoorKeepsTheKitchenWall(require);
        NoStepThroughThinWalls(require);
    }

    /// <summary>Layout-free: a full 620 mm step must not jump a one-cell (250 mm) solid strip of the house's grid, even when
    /// both ends are walkable. Reported by review: (496892, 573445) to (497330, 573007) crosses the solid cell at (497111, 573226).</summary>
    private static void NoStepThroughThinWalls(Action<bool, string> require)
    {
        require(ResourceLandExpedition.ValidPosition(496892, 573445, true) && ResourceLandExpedition.ValidPosition(497330, 573007, true) &&
            !ResourceLandExpedition.ValidPosition(497111, 573226, true), "mansion-thin-wall-ends-open-middle-solid");
        require(!ResourceLandExpedition.ClearPath(496892, 573445, 438, -438, true), "mansion-thin-wall-step-refused");
        require(ResourceLandExpedition.ClearPath(496892, 573445, 0, 620, true) == ResourceLandExpedition.ValidPosition(496892, 573445 + 310, true),
            "mansion-thin-wall-open-step-follows-the-cells");
        // Every pair of walkable cell centres 500 mm apart (or diagonally 500/500) across a single solid cell: the step between
        // them is refused.
        int jumps = 0, pairs = 0;
        for (int row = 0; row < MansionLayout.RowCount; row++)
            for (int column = 0; column < MansionLayout.Columns; column++)
            {
                long lx = MansionLayout.MinXmm + column * MansionLayout.CellMm + MansionLayout.CellMm / 2;
                long lz = MansionLayout.MinZmm + row * MansionLayout.CellMm + MansionLayout.CellMm / 2;
                if (MansionLayout.At(lx, lz) != MansionLayout.Cell.Inside) continue;
                foreach (var (dx, dz) in new (long, long)[] { (500, 0), (0, 500), (500, 500), (500, -500) })
                {
                    if (MansionLayout.At(lx + dx, lz + dz) != MansionLayout.Cell.Inside || MansionLayout.At(lx + dx / 2, lz + dz / 2) != MansionLayout.Cell.Solid) continue;
                    var (x, z) = World(lx, lz); var (tx, tz) = World(lx + dx, lz + dz);
                    if (!ResourceLandExpedition.ValidPosition(x, z, true) || !ResourceLandExpedition.ValidPosition(tx, tz, true)) continue;
                    pairs++;
                    if (ResourceLandExpedition.ClearPath(x, z, tx - x, tz - z, true)) jumps++;
                }
            }
        require(pairs > 50 && jumps == 0, "mansion-thin-wall-no-jumps (" + jumps + " of " + pairs + ")");
    }

    /// <summary>Layout-free: the west wing's opening toward the annex stops where the house's own kitchen wall stands (local X 0..400,
    /// Z 33000..34000 are Solid cells); the annex floor beyond Z 34000 and the wing's own wall gap stay walkable.</summary>
    private static void AnnexDoorKeepsTheKitchenWall(Action<bool, string> require)
    {
        bool solidKept = true, openKept = true;
        for (long lx = 50; lx <= 400; lx += 125)
            for (long lz = 33050; lz < 34000; lz += 125)
                if (MansionLayout.At(lx, lz) == MansionLayout.Cell.Solid)
                {
                    var (x, z) = World(lx, lz);
                    solidKept &= !ResourceLandExpedition.ValidPosition(x, z, true);
                }
        foreach (var (lx, lz) in new (long, long)[] { (200, 34300), (200, 35300), (-200, 33200), (-200, 34500) })
        {
            var (x, z) = World(lx, lz);
            openKept &= ResourceLandExpedition.ValidPosition(x, z, true);
        }
        require(MansionLayout.At(200, 33200) == MansionLayout.Cell.Solid && solidKept, "mansion-annex-door-keeps-the-kitchen-wall-solid");
        require(openKept, "mansion-annex-door-and-wing-gap-stay-open");
    }

    /// <summary>Layout-free: the two optional mansion sections, their load validation and the untouched route token.</summary>
    private static void SectionContract(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-sections-village-entry");
        string untouched = progress.SaveString();
        require(CharacterProgression.TryLoad(untouched, out var legacy) && legacy.SaveString() == untouched &&
            !legacy.TryGetSection("mansion-candle.v1", out _) && !legacy.TryGetSection("mansion-traveler.v1", out _) &&
            !legacy.MansionCandleReceived && !legacy.MansionTravelerHeard, "mansion-sections-absent-until-the-player-acts");

        progress.ResourceLandRoute = new ResourceLandRouteState(true, 481814, 560251, 0x2687, 69, 20000, 0);
        string token = progress.ResourceLandRoute.Value.Token();
        require(token == ResourceLandRouteState.RouteId + "|" + ResourceLandRouteState.LayoutHash +
            "|0000000000002687|69|20000|0|mansion|481814|560251", "mansion-sections-keep-nine-field-route-token");
        string parked = progress.SaveString();
        require(CharacterProgression.TryLoad(parked, out var parkedLoad) && parkedLoad.SaveString() == parked &&
            parkedLoad.ResourceLandRoute.Value.Token() == token && !parkedLoad.TryGetSection("mansion-candle.v1", out _),
            "mansion-sections-old-route-save-byte-identical");

        progress.MarkMansionCandleReceived();
        string received = progress.SaveString();
        require(CharacterProgression.TryLoad(received, out var inHand) && inHand.SaveString() == received &&
            inHand.MansionCandleReceived && !inHand.MansionCandlePlaced &&
            inHand.TryGetSection("resource-land.v1", out var receivedRoute) && receivedRoute == token,
            "mansion-candle-received-layout-free-roundtrip");
        progress.MarkMansionCandlePlaced();
        progress.MarkMansionTravelerHeard();
        string heard = progress.SaveString();
        require(CharacterProgression.TryLoad(heard, out var heardLoad) && heardLoad.SaveString() == heard &&
            heardLoad.MansionCandlePlaced && heardLoad.MansionTravelerHeard && !heardLoad.MansionBowlTaken,
            "mansion-traveler-heard-layout-free-roundtrip");
        progress.MarkMansionBowlTaken();
        progress.ResourceLandRoute = null;
        string home = progress.SaveString();
        require(CharacterProgression.TryLoad(home, out var homeLoad) && homeLoad.SaveString() == home &&
            homeLoad.MansionBowlTaken && homeLoad.MansionCandlePlaced && !homeLoad.TryGetSection("resource-land.v1", out _),
            "mansion-sections-outlive-the-expedition");

        // The 'received' save has no traveler section, so the order rule cannot reject these: only the candle check can.
        require(CharacterProgression.TryLoad(received, out var candleFixture) &&
            !candleFixture.TryGetSection("mansion-traveler.v1", out _), "mansion-candle-invalid-fixture-without-traveler");
        string[] candles = { "unknown", "", "Placed", "placed ", "taken" };
        foreach (var value in candles)
        {
            require(CharacterProgression.TryLoad(received, out var good), "mansion-candle-valid-fixture");
            require(CharacterProgression.TryLoad(received, out var bad), "mansion-candle-invalid-fixture");
            good.SetSection("mansion-candle.v1", "placed");
            require(CharacterProgression.TryLoad(good.SaveString(), out _), "mansion-candle-same-save-valid-stage-loads-" + value);
            bad.SetSection("mansion-candle.v1", value);
            require(!CharacterProgression.TryLoad(bad.SaveString(), out _), "mansion-candle-invalid-stage-rejected-" + value);
        }
        string[,] travelers = { { "placed", "unknown" }, { "placed", "" }, { "received", "heard" }, { "received", "taken" } };
        for (int i = 0; i < travelers.GetLength(0); i++)
        {
            require(CharacterProgression.TryLoad(home, out var bad), "mansion-traveler-invalid-fixture");
            bad.SetSection("mansion-candle.v1", travelers[i, 0]);
            bad.SetSection("mansion-traveler.v1", travelers[i, 1]);
            require(!CharacterProgression.TryLoad(bad.SaveString(), out _), "mansion-traveler-invalid-order-rejected-" + i);
        }
        require(CharacterProgression.TryLoad(untouched, out var orphan), "mansion-traveler-orphan-fixture");
        orphan.SetSection("mansion-traveler.v1", "heard");
        require(!CharacterProgression.TryLoad(orphan.SaveString(), out _), "mansion-traveler-without-candle-rejected");

        // Saves from before the house became solid, or from before the new house (#280), may hold a Wildwood point inside it.
        // The token reads as written and resumes at the Mansion approach with every other field kept; the same points on
        // the Mansion route keep their place. The old approach is open forecourt now and keeps its place too.
        require(ResourceLandRouteState.TryRead(new ResourceLandRouteState(false, 447723, 549880, 0x2687, 69, 20000, 0).Token(),
            out var atApproach) && atApproach.Xmm == 447723 && atApproach.Zmm == 549880 && atApproach.Resumed().Xmm == 447723,
            "mansion-wildwood-route-at-old-approach-reads-in-place");
        foreach (var room in RoomTargets)
        {
            string wild = new ResourceLandRouteState(false, (int)room.X, (int)room.Z, 0x2687, 69, 20000, 0).Token();
            string inside = new ResourceLandRouteState(true, (int)room.X, (int)room.Z, 0x2687, 69, 20000, 0).Token();
            require(ResourceLandRouteState.TryRead(wild, out var moved) && moved.Xmm == room.X && moved.Zmm == room.Z &&
                AtApproachKeepingFields(moved.Resumed()), "mansion-wildwood-route-inside-house-resumes-at-approach-" + room.Name);
            require(ResourceLandRouteState.TryRead(inside, out var kept) && kept.InMansion && kept.Resumed().Token() == inside,
                "mansion-route-inside-house-keeps-position-" + room.Name);
        }
        // Between the rooms and the outer faces plus radius, and on the new house's embankment: open before, solid now.
        foreach (var (name, localX, localZ) in new[] { ("reading-room-south-wall", -5000L, 28000L), ("hall-south-wall", 24000L, 8800L),
            ("sacristy-south-margin", -42000L, 27800L), ("house-east-embankment", 54300L, 20000L) })
        {
            var (x, z) = World(localX, localZ);
            require(!ResourceLandExpedition.ValidPosition(x, z, false) && ResourceLandRouteState.TryRead(
                new ResourceLandRouteState(false, (int)x, (int)z, 0x2687, 69, 20000, 0).Token(), out var moved) &&
                AtApproachKeepingFields(moved.Resumed()), "mansion-wildwood-route-in-outer-wall-margin-resumes-at-approach-" + name);
        }
        // Still refused: off the layout, inside another blocker ring, and Mansion points neither on the route nor on the old one.
        var invalid = new (string Name, bool Mansion, int X, int Z)[] {
            ("west-edge", false, 300, 300000), ("north-edge", false, 300000, 599500), ("first-blocker", false, 275087, 321918),
            ("mansion-west-chapel-wall", true, 423527, 600532), ("mansion-far-forest", true, 300000, 300000),
            ("mansion-forecourt-off-the-porch", true, 481814, 556000) };
        foreach (var bad in invalid)
            require(!ResourceLandRouteState.TryRead(new ResourceLandRouteState(bad.Mansion, bad.X, bad.Z, 0x2687, 69, 20000, 0).Token(),
                out _), "mansion-route-invalid-position-still-rejected-" + bad.Name);

        // The old house's ring is open forecourt now: the new house is the generated layout.
        require(ResourceLandRouteState.TryRead(new ResourceLandRouteState(false, 452968, 559225, 0x2687, 69, 20000, 0).Token(),
            out var ring) && ring.Resumed().Xmm == 452968 && ResourceLandExpedition.ValidPosition(452968, 559225, false),
            "mansion-old-ring-is-open-ground");
        require(CharacterProgression.TryLoad(untouched, out var clipped), "mansion-wildwood-route-in-house-fixture");
        clipped.ResourceLandRoute = new ResourceLandRouteState(true, 481814, 560251, 0x2687, 69, 20000, 0);
        string onPorch = clipped.SaveString();
        clipped.ResourceLandRoute = new ResourceLandRouteState(true, 459013, 574734, 0x2687, 69, 20000, 0);
        string mansionSave = clipped.SaveString();
        require(!ResourceLandExpedition.ValidPosition(459013, 574734, true) && CharacterProgression.TryLoad(mansionSave, out var mansionLoad) &&
            mansionLoad.ResourceLandRoute.Value.InMansion && mansionLoad.ResourceLandRoute.Value.Xmm == ResourceLandExpedition.MansionApproachXmm &&
            mansionLoad.ResourceLandRoute.Value.Zmm == ResourceLandExpedition.MansionApproachZmm && mansionLoad.SaveString() == onPorch,
            "mansion-route-in-the-old-first-room-resumes-on-the-porch");
        clipped.ResourceLandRoute = new ResourceLandRouteState(false, 481814, 560251, 0x2687, 69, 20000, 0);
        string approachSave = clipped.SaveString();
        clipped.ResourceLandRoute = new ResourceLandRouteState(false, 459013, 574734, 0x2687, 69, 20000, 0);
        string oldWildwood = clipped.SaveString();
        bool loaded = CharacterProgression.TryLoad(oldWildwood, out var resumed);
        require(oldWildwood != approachSave && loaded && AtApproachKeepingFields(resumed.ResourceLandRoute.Value),
            "mansion-old-wildwood-save-in-house-loads-at-approach");
        require(resumed.SaveString() == approachSave && resumed.TryGetSection("resource-land.v1", out var resumedToken) &&
            resumedToken == resumed.ResourceLandRoute.Value.Token(), "mansion-old-wildwood-save-in-house-resaves-the-approach");
    }

    private static bool AtApproachKeepingFields(ResourceLandRouteState route) => !route.InMansion &&
        route.Xmm == ResourceLandExpedition.MansionApproachXmm && route.Zmm == ResourceLandExpedition.MansionApproachZmm &&
        route.VillageSeed == 0x2687 && route.ParkedTick == 69 && route.VillageXmm == 20000 && route.VillageZmm == 0;

    /// <summary>Layout-free: the optional guest-book section (owner 2026-12-05) appears only after the player's comparison,
    /// reads back byte-identically and is refused without the taken bowl, without the earlier steps or with another value.</summary>
    private static void GuestBookContract(Action<bool, string> require)
    {
        const string section = "mansion-guest-book.v1";
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-guest-book-village-entry");
        string untouched = progress.SaveString();
        progress.MarkMansionCandleReceived();
        progress.MarkMansionCandlePlaced();
        progress.MarkMansionTravelerHeard();
        string heard = progress.SaveString();
        progress.MarkMansionBowlTaken();
        string taken = progress.SaveString();
        require(CharacterProgression.TryLoad(taken, out var legacy) && legacy.SaveString() == taken &&
            !legacy.TryGetSection(section, out _) && !legacy.MansionGuestBookMatched, "mansion-guest-book-absent-until-the-player-acts");
        progress.MarkMansionGuestBookMatched();
        string matched = progress.SaveString();
        require(matched != taken && CharacterProgression.TryLoad(matched, out var matchedLoad) && matchedLoad.SaveString() == matched &&
            matchedLoad.MansionGuestBookMatched && matchedLoad.MansionBowlTaken &&
            matchedLoad.TryGetSection(section, out var stage) && stage == "matched", "mansion-guest-book-matched-layout-free-roundtrip");
        // A route parked at the reading table keeps its nine-field token next to the new section.
        progress.ResourceLandRoute = new ResourceLandRouteState(true, 452297, 598258, 0x2687, 69, 20000, 0);
        string routed = progress.SaveString();
        string token = progress.ResourceLandRoute.Value.Token();
        require(CharacterProgression.TryLoad(routed, out var routedLoad) && routedLoad.SaveString() == routed &&
            routedLoad.MansionGuestBookMatched && routedLoad.ResourceLandRoute.Value.Token() == token &&
            token.Split('|').Length == 9, "mansion-guest-book-route-at-table-roundtrip");
        foreach (var value in new[] { "unknown", "", "Matched", "matched ", "heard", "taken" })
        {
            require(CharacterProgression.TryLoad(matched, out var bad), "mansion-guest-book-invalid-fixture");
            bad.SetSection(section, value);
            require(!CharacterProgression.TryLoad(bad.SaveString(), out _), "mansion-guest-book-invalid-stage-rejected-" + value);
        }
        require(CharacterProgression.TryLoad(heard, out var noBowl) && !noBowl.MansionBowlTaken, "mansion-guest-book-no-bowl-fixture");
        noBowl.SetSection(section, "matched");
        require(!CharacterProgression.TryLoad(noBowl.SaveString(), out _), "mansion-guest-book-rejects-matched-without-bowl");
        require(CharacterProgression.TryLoad(untouched, out var orphan), "mansion-guest-book-orphan-fixture");
        orphan.SetSection(section, "matched");
        require(!CharacterProgression.TryLoad(orphan.SaveString(), out _), "mansion-guest-book-without-earlier-mansion-steps-rejected");
    }

    // World point of a point in the imported hall's frame (Mansion root, yaw 12 degrees), as ResourceLandExpedition reads it.
    private static (long X, long Z) World(long localX, long localZ) =>
        (452968 + (localX * 9781 + localZ * 2079) / 10000, 559225 + (localZ * 9781 - localX * 2079) / 10000);

    /// <summary>Layout-free: the optional sky-time field of the route token and its strict reading.</summary>
    private static void SkyOrbitToken(Action<bool, string> require)
    {
        string head = ResourceLandRouteState.RouteId + "|" + ResourceLandRouteState.LayoutHash + "|0000000000002687|69|20000|0";
        string legacy = head + "|wildwood|447723|549880";
        require(ResourceLandRouteState.TryRead(legacy, out var old) && old.SkyTicks == 0 && old.Token() == legacy,
            "wildwood-orbit-legacy-nine-field-token-byte-identical");
        var moved = new ResourceLandRouteState(false, 447723, 549880, 0x2687, 69, 20000, 0, 1234);
        string token = moved.Token();
        require(token == head + "|n1234|wildwood|447723|549880", "wildwood-orbit-token-writes-sky-time-before-the-mode");
        require(ResourceLandRouteState.TryRead(token, out var read) && read.SkyTicks == 1234 && read.Token() == token &&
            !read.InMansion && read.Xmm == 447723 && read.Zmm == 549880 && read.ParkedTick == 69, "wildwood-orbit-token-canonical-roundtrip");
        ulong last = WorldSkyClock.TicksPerLunarCycle - 1;
        require(ResourceLandRouteState.TryRead(head + "|n" + last + "|mansion|447723|549880", out var longest) && longest.SkyTicks == last &&
            longest.InMansion, "wildwood-orbit-token-accepts-the-last-tick-of-a-lunar-cycle");
        foreach (string bad in new[] { "n0", "n01", "n" + WorldSkyClock.TicksPerLunarCycle, "n-1", "n", "1234", "N1234", "n12 34", "n+5" })
            require(!ResourceLandRouteState.TryRead(head + "|" + bad + "|wildwood|447723|549880", out _),
                "wildwood-orbit-token-rejects-" + bad);
        require(!ResourceLandRouteState.TryRead(head + "|n5|n6|wildwood|447723|549880", out _) &&
            !ResourceLandRouteState.TryRead(head + "|wildwood|n5|447723|549880", out _), "wildwood-orbit-token-rejects-misplaced-fields");

        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "wildwood-orbit-village-entry");
        progress.ResourceLandRoute = new ResourceLandRouteState(true, 481814, 560251, 0x2687, 69, 20000, 0, 57599);
        string save = progress.SaveString();
        require(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save &&
            loaded.ResourceLandRoute.Value.SkyTicks == 57599, "wildwood-orbit-full-save-roundtrip");
        // An old in-house Wildwood point moves to the approach and keeps its sky time.
        var inHouse = new ResourceLandRouteState(false, 459569, 594862, 0x2687, 69, 20000, 0, 77);
        require(ResourceLandRouteState.TryRead(inHouse.Token(), out var covered) && covered.Resumed().SkyTicks == 77 &&
            covered.Resumed().Xmm == ResourceLandExpedition.MansionApproachXmm, "wildwood-orbit-survives-the-move-to-the-approach");
    }

    /// <summary>Needs the authored Wildwood heights: the outing's sky time moves the moon while the village stays parked.</summary>
    private static void AuthoredSkyOrbit(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "wildwood-orbit-authored-village-entry");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "wildwood-orbit-authored-village-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        ulong villageSky = WorldSkyClock.CurrentPhaseTicks(village), villageMoon = WorldSkyClock.CurrentLunarTicks(village);
        var land = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(land.TryBind(village), "wildwood-orbit-bind-authored-layout");
        ulong parkedTick = village.CurrentTick, parkedForge = progress.Social.Forge.ProcessedTicks;
        ulong hash = village.ComputeWorldHash();
        var first = progress.ResourceLandRoute.Value;
        require(first.SkyTicks == 0 && !first.Token().Contains("|n") && WorldSkyClock.CurrentPhaseTicks(village) == villageSky,
            "wildwood-orbit-fresh-outing-starts-at-the-village-sky");
        land.AdvanceSkyTick();
        require(WorldSkyClock.CurrentPhaseTicks(village) == WorldSkyClock.PhaseTicks(villageSky + 1) &&
            WorldSkyClock.CurrentLunarTicks(village) == WorldSkyClock.LunarTicks(villageMoon + 1) &&
            village.CurrentTick == parkedTick && progress.Social.Forge.ProcessedTicks == parkedForge &&
            village.ComputeWorldHash() == hash, "wildwood-orbit-moves-the-moon-with-the-village-parked");
        require(progress.ResourceLandRoute.Value.Token() == first.Token(), "wildwood-orbit-idle-sky-leaves-the-saved-route-alone");
        land.RecordSkyAtCheckpoint();
        var recorded = progress.ResourceLandRoute.Value;
        require(recorded.SkyTicks == 1 && ResourceLandRouteState.TryRead(recorded.Token(), out var decoded) &&
            decoded.Token() == recorded.Token(), "wildwood-orbit-save-point-records-the-sky-time");
        string save = progress.SaveString();
        require(CharacterProgression.TryLoad(save, out var reloaded) && reloaded.SaveString() == save, "wildwood-orbit-checkpoint-roundtrip");
        var rebound = new ArenaSimulation(9863, reloaded);
        var resumed = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(resumed.TryBind(rebound) && resumed.SkyTicks == 1 &&
            WorldSkyClock.CurrentPhaseTicks(rebound) == WorldSkyClock.CurrentPhaseTicks(village) &&
            WorldSkyClock.CurrentLunarTicks(rebound) == WorldSkyClock.CurrentLunarTicks(village), "wildwood-orbit-resumes-on-the-same-sky");
        // An outing can cross several sky boundaries while the city stays at the saved village tick.
        ulong moon = WorldSkyClock.CurrentLunarTicks(rebound);
        require(moon < 1000 && !rebound.Progression.Journey.CityLicence &&
            !rebound.ImmergruenNight && rebound.CityGateOpen && rebound.SkyDay == 0,
            "wildwood-curfew-fresh-village");
        foreach (ulong phase in new[] { 19199UL, 19200UL, 19734UL, 19735UL, 37865UL, 37866UL, 38399UL, 38400UL })
        {
            for (; moon < phase; moon++) resumed.AdvanceSkyTick();
            require(WorldSkyClock.CurrentLunarTicks(rebound) == phase &&
                WorldSkyClock.CurrentDay(rebound) == phase / WorldSkyClock.TicksPerDay &&
                WorldSkyClock.CurrentPhaseTicks(rebound) == WorldSkyClock.PhaseTicks(phase),
                "wildwood-curfew-outdoor-clock-" + phase);
            require(reloaded.Social.Forge.ProcessedTicks == parkedForge &&
                rebound.SkyDay == 0 && !rebound.ImmergruenNight && rebound.CityGateOpen,
                "wildwood-curfew-parked-city-" + phase);
        }
        for (ulong i = 1; i < WorldSkyClock.TicksPerLunarCycle; i++) land.AdvanceSkyTick();
        land.RecordSkyAtCheckpoint();
        require(land.SkyTicks == 0 && progress.ResourceLandRoute.Value.Token() == first.Token() &&
            WorldSkyClock.CurrentLunarTicks(village) == villageMoon, "wildwood-orbit-a-full-lunar-cycle-wraps-to-the-plain-token");
        land.AdvanceSkyTick();
        require(land.TryReturn() && land.SkyTicks == 0 && progress.ResourceLandRoute == null &&
            WorldSkyClock.CurrentPhaseTicks(village) == villageSky, "wildwood-orbit-return-shows-the-parked-village-sky");
    }

    /// <summary>Needs the authored Wildwood heights: the candle, traveler and bowl through real fixed-tick moves in the new house.</summary>
    private static void AuthoredVestibule(Action<bool, string> require)
    {
        var place = typeof(ResourceLandExpedition).GetMethod("TryPlaceMansionCandle");
        require(place != null, "mansion-candle-has-tick-action");
        var receive = typeof(ResourceLandExpedition).GetMethod("TryReceiveMansionCandle");
        require(receive != null, "mansion-candle-has-handover-action");
        var hear = typeof(ResourceLandExpedition).GetMethod("TryHearMansionTraveler");
        var take = typeof(ResourceLandExpedition).GetMethod("TryTakeMansionBowl");
        require(hear != null && take != null, "mansion-traveler-has-tick-actions");
        bool Invoke(System.Reflection.MethodInfo method, ResourceLandExpedition route) => (bool)method.Invoke(route, null);
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-candle-village-entry");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "mansion-candle-village-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        require(ResourceLandExpedition.CanDepart(village), "mansion-candle-real-village-gate");
        // From the old approach, now open forecourt, the hero walks over the blended forecourt onto the porch at the door.
        progress.ResourceLandRoute = new ResourceLandRouteState(false, 447723, 549880, village.ResourceLandWorldSeed, village.CurrentTick, (int)village.PlayerXmm, (int)village.PlayerZmm);
        var land = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(land.TryBind(village), "mansion-candle-bind-authored-layout");
        require(Steer(land, new long[] { 480555, 553745, 481814, 560251 }, 120) && land.AtMansionApproach && !land.InMansion &&
            land.Ymm == MansionLayout.FloorMm, "mansion-forecourt-walks-onto-the-porch-at-floor-height");
        string old = progress.SaveString();
        require(CharacterProgression.TryLoad(old, out var before) && before.SaveString() == old &&
            !before.TryGetSection("mansion-candle.v1", out _), "mansion-candle-legacy-unlit-save");
        require(!(bool)receive.Invoke(land, null), "mansion-candle-lantern-keeper-stands-beside-the-door");
        require(land.TrySetMansion(true), "mansion-candle-can-enter-without-handover");
        require(!(bool)receive.Invoke(land, null), "mansion-candle-no-handover-inside");
        require(land.TrySetMansion(false) && old == progress.SaveString(), "mansion-candle-can-leave-without-handover");
        require(Steer(land, new long[] { 480556, 560109 }, 8) && land.AtMansionApproach, "mansion-candle-steps-to-the-lantern-keeper");
        require((bool)receive.Invoke(land, null), "mansion-candle-accepted-at-giver");
        string received = progress.SaveString();
        require(!(bool)receive.Invoke(land, null) && received == progress.SaveString(), "mansion-candle-handover-is-inert-on-repeat");
        require(CharacterProgression.TryLoad(received, out var inHand) && inHand.SaveString() == received &&
            inHand.TryGetSection("mansion-candle.v1", out var held) && held == "received", "mansion-candle-handover-save-roundtrip");
        require(land.TrySetMansion(true), "mansion-candle-enters-after-handover");
        require(!land.UnderMansionRoof && AreArpg.UnityClient.WorldHorizonSite.IsOutdoors(village), "mansion-approach-stays-under-open-sky");
        string forecourt = progress.SaveString();
        require(!(bool)place.Invoke(land, null) && forecourt == progress.SaveString(), "mansion-candle-refuses-the-porch");
        require(Steer(land, new long[] { 481814, 560251, 482953, 565630 }, 30), "mansion-candle-walks-through-the-south-door");
        require(land.UnderMansionRoof && !AreArpg.UnityClient.WorldHorizonSite.IsOutdoors(village) && land.Ymm == MansionLayout.FloorMm,
            "walked-mansion-vestibule-has-no-exterior-sky");
        require(Steer(land, HallToBowl, 80), "mansion-traveler-walks-to-the-north-salon");
        require(land.AtMansionTraveler && !Invoke(hear, land) && !Invoke(take, land), "mansion-traveler-requires-lit-candle");
        require(Steer(land, BowlToHall, 80), "mansion-candle-walks-back-to-the-hall");
        require((bool)place.Invoke(land, null), "mansion-candle-place-at-vestibule");
        string placed = progress.SaveString();
        require(!(bool)place.Invoke(land, null) && placed == progress.SaveString(), "mansion-candle-repeat-is-inert");
        require(CharacterProgression.TryLoad(placed, out var saved) && saved.SaveString() == placed &&
            saved.TryGetSection("mansion-candle.v1", out var state) && state == "placed", "mansion-candle-save-roundtrip");

        require(!Invoke(hear, land) && !Invoke(take, land), "mansion-traveler-refuses-vestibule");
        require(Steer(land, HallToBowl, 80), "mansion-traveler-walks-again");
        require(!Invoke(take, land) && Invoke(hear, land), "mansion-traveler-first-dialogue");
        var heard = progress.SaveString();
        require(!Invoke(hear, land) && heard == progress.SaveString(), "mansion-traveler-repeated-speech-inert");
        require(CharacterProgression.TryLoad(heard, out var heardSave) && heardSave.SaveString() == heard &&
            heardSave.TryGetSection("mansion-traveler.v1", out var heardStage) && heardStage == "heard",
            "mansion-traveler-conversation-roundtrip");
        require(Invoke(take, land), "mansion-traveler-bowl-taken");
        var taken = progress.SaveString();
        require(!Invoke(take, land) && !Invoke(hear, land) && taken == progress.SaveString(), "mansion-traveler-pickup-idempotent");
        require(CharacterProgression.TryLoad(taken, out var takenSave) && takenSave.SaveString() == taken &&
            takenSave.TryGetSection("mansion-traveler.v1", out var takenStage) && takenStage == "taken",
            "mansion-traveler-bowl-roundtrip");
        require(progress.ResourceLandRoute.Value.Token().Split('|').Length == 9, "mansion-route-token-keeps-nine-fields");
        takenSave.SetSection("mansion-traveler.v1", "unknown");
        require(!CharacterProgression.TryLoad(takenSave.SaveString(), out _), "mansion-traveler-invalid-stage-rejected");
        takenSave.SetSection("mansion-traveler.v1", "taken");
        takenSave.SetSection("mansion-candle.v1", "received");
        require(!CharacterProgression.TryLoad(takenSave.SaveString(), out _), "mansion-traveler-rejects-impossible-order");

        var inspectBook = typeof(ResourceLandExpedition).GetMethod("TryInspectMansionGuestBook");
        require(inspectBook != null, "mansion-guest-book-has-tick-action");
        require(!Invoke(inspectBook, land) && taken == progress.SaveString(),
            "mansion-guest-book-refuses-action-from-traveler-room");
        require(Steer(land, BowlToBook, 160) &&
            land.UnderMansionRoof && land.AtMansionGuestBook, "mansion-guest-book-walkable-approach");
        var atBook = progress.SaveString();
        require(CharacterProgression.TryLoad(atBook, out var noBowl), "mansion-guest-book-loads-real-route");
        noBowl.SetSection("mansion-traveler.v1", "heard");
        var noBowlGame = new ArenaSimulation(9863, noBowl);
        var noBowlLand = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(noBowlLand.TryBind(noBowlGame) && noBowlLand.AtMansionGuestBook && !Invoke(inspectBook, noBowlLand),
            "mansion-guest-book-requires-the-wooden-bowl");
        // A guard fight blocks the comparison (the editor's ActiveEncounterIndex rule); the side chamber's Hüter is the Mansion guard.
        var guard = ResourceLandExpedition.Watch[5];
        var calm = progress.WildwoodFight;
        progress.WildwoodFight = new WildwoodFightState(village.PlayerHealth, 0x4755455354UL) { Active = 5, X = guard.HomeX, Z = guard.HomeZ };
        string fighting = progress.SaveString();
        require(guard.Mansion && land.ActiveEncounterIndex == 5 && land.AtMansionGuestBook && !land.CanInspectMansionGuestBook &&
            !Invoke(inspectBook, land) && fighting == progress.SaveString() && !progress.MansionGuestBookMatched,
            "mansion-guest-book-refused-during-guard-encounter");
        progress.WildwoodFight = calm;
        require(progress.SaveString() == atBook && land.CanInspectMansionGuestBook, "mansion-guest-book-open-after-the-fight");
        require(Invoke(inspectBook, land), "mansion-guest-book-matches-the-name-once");
        var inspected = progress.SaveString();
        require(!Invoke(inspectBook, land) && inspected == progress.SaveString(), "mansion-guest-book-repeat-is-inert");
        require(CharacterProgression.TryLoad(inspected, out var bookSave) && bookSave.SaveString() == inspected &&
            bookSave.TryGetSection("mansion-guest-book.v1", out var bookState) && bookState == "matched",
            "mansion-guest-book-preserves-matched-name-on-load");
        bookSave.SetSection("mansion-guest-book.v1", "unknown");
        require(!CharacterProgression.TryLoad(bookSave.SaveString(), out _), "mansion-guest-book-rejects-unknown-stage");
        bookSave.SetSection("mansion-guest-book.v1", "matched");
        bookSave.SetSection("mansion-traveler.v1", "heard");
        require(!CharacterProgression.TryLoad(bookSave.SaveString(), out _), "mansion-guest-book-rejects-missing-bowl-in-save");
        require(CharacterProgression.TryLoad(atBook, out var bookLegacy) && bookLegacy.SaveString() == atBook &&
            !bookLegacy.TryGetSection("mansion-guest-book.v1", out _), "mansion-guest-book-old-save-unchanged");
    }

    /// <summary>Real fixed-tick moves (TryMove at full speed, the last one shortened) toward each waypoint in turn until the
    /// hero stands on it (within 20 mm); false when a waypoint is not reached within the tick budget. Deterministic.</summary>
    private static bool Steer(ResourceLandExpedition land, long[] points, int maxTicks)
    {
        int ticks = 0;
        for (int k = 0; k < points.Length; k += 2)
        {
            while (true)
            {
                long dx = points[k] - land.Xmm, dz = points[k + 1] - land.Zmm, d = FixedMath.IntegerSqrt(dx * dx + dz * dz);
                if (d <= 20) break;
                if (++ticks > maxTicks || !land.TryMove(dx * 10000 / d, dz * 10000 / d, d < 620 ? d * 10000 / 620 : 10000)) return false;
            }
        }
        return true;
    }

    private static void SkullBearerSlotContract(Action<bool, string> require)
    {
        const int skull = ResourceLandExpedition.SkullBearerIndex;
        var p = CharacterProgression.CreateEntryProfile();
        require(p.EnterVillage(), "skull-ford-village");
        require(ResourceLandExpedition.Watch.Length == 6 && ResourceLandExpedition.NightScribeIndex == 6 && skull == 7 &&
            ReferenceEquals(ResourceLandExpedition.EncounterDefinition(6), ResourceLandExpedition.NightScribe) &&
            ReferenceEquals(ResourceLandExpedition.EncounterDefinition(skull), ResourceLandExpedition.SkullBearer),
            "skull-ford-appended-slot-keeps-the-mansion-boss");
        var ford = ResourceLandExpedition.SkullBearer;
        var route = new ResourceLandRouteState(false, ford.HomeX, ford.HomeZ, 0x2687, 0, 20000, 0);
        var fight = new WildwoodFightState(300, 9863);
        string legacy = fight.Token();
        require(legacy.Split('|')[1].Split(',').Length == 6 &&
            WildwoodFightState.TryRead(legacy, route, p, out var old) && old.Token() == legacy,
            "skull-ford-legacy-six-keeps-exact-bytes");
        fight.Active = skull; fight.X = ford.HomeX; fight.Z = ford.HomeZ;
        string active = fight.Token();
        require(active.Split('|')[1].Split(',').Length == 8 &&
            WildwoodFightState.TryRead(active, route, p, out var read) && read.Active == skull &&
            read.Health[skull] == ford.MaxHealth &&
            read.Health[ResourceLandExpedition.NightScribeIndex] == ResourceLandExpedition.NightScribe.MaxHealth &&
            read.Token() == active && !WildwoodFightState.TryRead(active, route, p, out _, true),
            "skull-ford-eight-slots-without-mansion-guests");
        p.MarkMansionCandlePlaced();
        p.MarkMansionBowlTaken();
        p.MarkMansionGuestBookMatched();
        p.SetSection("mansion-curse.v1", "3,7,7,3");
        require(WildwoodFightState.TryRead(active, route, p, out var afterHouse) && afterHouse.Token() == active,
            "skull-ford-new-outing-resumes-after-earlier-mansion-completion");
        fight.Health[ResourceLandExpedition.NightScribeIndex] = 1;
        require(!WildwoodFightState.TryRead(fight.Token(), route, p, out _),
            "skull-ford-cannot-use-a-live-scribe-slot-after-the-bone");
        fight.Health[ResourceLandExpedition.NightScribeIndex] = ResourceLandExpedition.NightScribe.MaxHealth;
        fight.Health[skull] = 0; fight.Release();
        require(!WildwoodFightState.TryRead(fight.Token(), route, p, out _),
            "skull-ford-rejects-eight-slot-death-without-receipt");
        p.MarkSkullBearerDefeated();
        require(WildwoodFightState.TryRead(fight.Token(), route, p, out _) &&
            !WildwoodFightState.TryRead(active, route, p, out _),
            "skull-ford-receipt-and-active-death-cannot-disagree");
        string checkpoint = p.SaveString();
        require(CharacterProgression.TryLoad(checkpoint, out var returned) && returned.SkullBearerDefeated &&
            returned.SaveString() == checkpoint, "skull-ford-receipt-outlives-an-outing");
        p.SetSection(CharacterProgression.SkullBearerReceipt, "0");
        require(!CharacterProgression.TryLoad(p.SaveString(), out _), "skull-ford-no-ambiguous-receipt");
    }

    private static void AuthoredSkullBearerApproach(Action<bool, string> require)
    {
        var p = CharacterProgression.CreateEntryProfile();
        require(p.EnterVillage(), "skull-ford-live-village-entry");
        p.Social.EnableForge();
        var village = new ArenaSimulation(9863, p);
        require(village.CompleteArrivalScene(), "skull-ford-live-village-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        var land = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(land.TryBind(village), "skull-ford-bind-canonical-wildwood");
        const int skull = ResourceLandExpedition.SkullBearerIndex;
        int walked = 0;
        bool routeClear = true;
        foreach (string run in MansionRouteFixture.WalkToOldApproach.Split(' '))
        {
            int dx = run[0] == 'E' ? 10000 : run[0] == 'W' ? -10000 : 0, dz = run[0] == 'N' ? 10000 : run[0] == 'S' ? -10000 : 0;
            int ticks = int.Parse(run.Substring(1), System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < ticks && walked < 702; i++, walked++)
            {
                land.Step(dx, dz, 10000);
                routeClear &= land.ActiveEncounterIndex != skull;
            }
            if (walked == 702) break;
        }
        require(routeClear && walked == 702 && land.Xmm == 205603 && land.Zmm == 534240,
            "skull-ford-never-aggros-the-main-path");
        for (int i = 0; i < 40; i++) land.Step(0, -10000, 10000);
        require(land.Xmm == ResourceLandExpedition.SkullBearer.HomeX && land.Zmm == ResourceLandExpedition.SkullBearer.HomeZ &&
            land.Ymm == 27043 && land.ActiveEncounterIndex == skull &&
            land.EncounterHealth(skull) == ResourceLandExpedition.SkullBearer.MaxHealth,
            "skull-ford-forty-authored-steps-activate-at-full-health");
        string checkpoint = p.SaveString();
        require(CharacterProgression.TryLoad(checkpoint, out var loaded) && loaded.SaveString() == checkpoint &&
            loaded.WildwoodFight.Active == skull && !loaded.SkullBearerDefeated && loaded.HouseCurse.Guests == 0,
            "skull-ford-active-fight-round-trips-with-no-house-state");
        // Test the real finish/receipt in Core; a separate native replay must fight from full health.
        p.WildwoodFight.Health[skull] = 1;
        var kills = p.LifetimeKills;
        var xp = p.TotalExperience;
        bool won = false;
        for (int i = 0; i < 20 && !won; i++)
            won = (land.StepEncounters(true, false) & WildwoodCombatEvent.Reward) != 0;
        require(won && p.SkullBearerDefeated && land.EncounterHealth(skull) == 0 &&
            p.LifetimeKills == kills + 1 && p.TotalExperience == xp + ResourceLandExpedition.SkullBearer.Experience,
            "skull-ford-real-last-hit-rewards-once");
        for (int i = 0; i < 20; i++) land.StepEncounters(true, false);
        require(p.LifetimeKills == kills + 1 && p.TotalExperience == xp + ResourceLandExpedition.SkullBearer.Experience &&
            land.AbandonToVillage(), "skull-ford-no-reward-on-idle-or-repeat-and-can-leave");
        var again = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(again.TryBind(village) && again.EncounterHealth(skull) == 0 && p.LifetimeKills == kills + 1,
            "skull-ford-new-expedition-cannot-reward-again");
    }

    private static void PilotSkyReturn878(Action<bool, string> require)
    {
        const string section = "openworld-pilot-moon.v1";
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "bridge-sky-878-enter");
        progress.Social.EnableForge();
        var game = new ArenaSimulation(9863, progress);
        require(game.CompleteArrivalScene(), "bridge-sky-878-arrival");
        game.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
        game.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
        game.SetMoveInput(0, 0);
        ulong parked = game.CurrentTick, forge = progress.Social.Forge.ProcessedTicks;
        ulong start = WorldSkyClock.CurrentLunarTicks(game);
        byte[] bytes = File.ReadAllBytes(WildwoodLayoutPath);
        require(!progress.TryGetSection(section, out _), "bridge-sky-878-no-extension-before-return");
        ulong cityDay = game.SkyDay;
        bool cityNight = game.ImmergruenNight, cityGate = game.CityGateOpen;
        ulong expected = start;
        foreach (ulong phase in new[] { 19199UL, 19200UL, 19734UL, 19735UL, 37865UL, 37866UL, 38399UL, 38400UL, start })
        {
            string tag = "bridge-sky-878-" + phase + "-";
            require(OpenWorldPilotBridge.TryBeginDeparture(game), tag + "out");
            game.SetMoveInput(10000, 0);
            for (int i = 0; i < 360 && progress.OpenWorldPilotTransit.Value.DistanceMm <
                progress.OpenWorldPilotTransit.Value.LengthMm; i++) game.Step();
            var land = new ResourceLandExpedition(bytes, true);
            require(OpenWorldPilotBridge.TryCompleteDeparture(game, land) && land.AtBridgeAnchor &&
                WorldSkyClock.CurrentLunarTicks(game) == expected, tag + "no-second-credit");
            ulong delta = WorldSkyClock.LunarTicks(phase + WorldSkyClock.TicksPerLunarCycle - expected);
            for (ulong i = 0; i < delta; i++) land.AdvanceSkyTick();
            ulong live = WorldSkyClock.CurrentLunarTicks(game);
            require(game.SkyDay == cityDay && game.ImmergruenNight == cityNight &&
                game.CityGateOpen == cityGate && progress.Social.Forge.ProcessedTicks == forge,
                tag + "paused-city");
            bool inward = phase == 19200UL || phase == 19734UL || phase == 37866UL || phase == 38399UL;
            require(live == phase && OpenWorldPilotGates.BlackCityTimeAllowsTravel(live, false) == inward &&
                OpenWorldPilotGates.BlackCityTimeAllowsTravel(live, true), tag + "gate-window");
            require(OpenWorldPilotBridge.TryBeginReturn(game) && WorldSkyClock.CurrentLunarTicks(game) == phase,
                tag + "return");
            string checkpoint = progress.SaveString();
            require(!OpenWorldPilotBridge.TryBeginReturn(game) && checkpoint == progress.SaveString(),
                tag + "one-handoff");
            require(CharacterProgression.TryLoad(checkpoint, out var loaded) && checkpoint == loaded.SaveString() &&
                loaded.StableHash == progress.StableHash, tag + "identical");
            if (loaded == null) return;
            progress = loaded;
            game = new ArenaSimulation(9863, progress);
            require(OpenWorldPilotBridge.TryRestore(game) && WorldSkyClock.CurrentLunarTicks(game) == phase &&
                progress.OpenWorldPilotTransit.Value.Returning, tag + "restore");
            game.SetMoveInput(-10000, 0);
            for (int i = 0; i < 360 && progress.OpenWorldPilotTransit.Value.DistanceMm > 0; i++) game.Step();
            require(OpenWorldPilotBridge.TryFinishAtVillage(game) && game.CurrentTick == parked &&
                progress.Social.Forge.ProcessedTicks == forge && WorldSkyClock.CurrentLunarTicks(game) == phase &&
                progress.TryGetSection(section, out _) == (phase != start), tag + "home");
            require(game.SkyDay == cityDay && game.ImmergruenNight == cityNight &&
                game.CityGateOpen == cityGate, tag + "resumed-city");
            expected = phase;
        }
    }

    // The return path still owns its parked village after turning around.
    // Exercise the real landing and checkpoint, including the prior lunar credit.
    private static void TurnBackOnReturn878(Action<bool, string> require, byte[] bytes, string checkpoint, int steps)
    {
        string label = "bridge-turn-878-" + steps;
        require(CharacterProgression.TryLoad(checkpoint, out var p), label + "-load");
        var game = new ArenaSimulation(9863, p);
        require(OpenWorldPilotBridge.TryRestore(game), label + "-restore");
        ulong parked = game.CurrentTick, forge = p.Social.Forge.ProcessedTicks;
        ulong moon = WorldSkyClock.CurrentLunarTicks(game);
        long hp = game.PlayerHealth;
        for (int pass = 0; pass < 2; pass++)
        {
            string turn = label + "-" + pass;
            var land = new ResourceLandExpedition(bytes, true);
            string before = p.SaveString();
            require(!OpenWorldPilotBridge.TryCompleteDeparture(game, land) && p.SaveString() == before, turn + "-idle");
            game.SetMoveInput(-10000, 0);
            for (int i = 0; i < steps; i++) game.Step();
            var mid = p.OpenWorldPilotTransit.Value;
            require(mid.Returning && mid.DistanceMm > 0 && mid.DistanceMm < mid.LengthMm, turn + "-on-bridge");
            if (pass == 1)
            {
                string token = game.SaveHealthCheckpoint();
                require(CharacterProgression.TryLoad(token, out p), turn + "-load-midway");
                game = new ArenaSimulation(9863, p);
                require(game.ResumeHealthCheckpoint() && OpenWorldPilotBridge.TryRestore(game) &&
                    p.OpenWorldPilotTransit.Value.DistanceMm == mid.DistanceMm, turn + "-same-anchor");
            }
            game.SetMoveInput(10000, 0);
            require(!OpenWorldPilotBridge.TryCompleteDeparture(game, land), turn + "-no-early-landing");
            for (int i = 0; i < 360 && p.OpenWorldPilotTransit.Value.DistanceMm < mid.LengthMm; i++) game.Step();
            var end = OpenWorldPilotProjection.Capture(game);
            require(p.OpenWorldPilotTransit.Value.Returning && OpenWorldPilotBridge.TryCompleteDeparture(game, land),
                turn + "-enter-forest");
            var arrival = OpenWorldPilotProjection.Capture(game);
            require(end.HasWorldPose && arrival.HasWorldPose && arrival.Location == OpenWorldPilotProjection.Space.WildwoodExterior &&
                end.WorldXmm == arrival.WorldXmm && end.WorldZmm == arrival.WorldZmm && land.AtBridgeAnchor &&
                game.ActiveResourceLand == land && p.ResourceLandRoute.HasValue && !p.OpenWorldPilotTransit.HasValue, turn + "-continuous");
            require(game.PlayerHealth == hp && game.CurrentTick == parked && p.Social.Forge.ProcessedTicks == forge &&
                land.SkyTicks == 0 && WorldSkyClock.CurrentLunarTicks(game) == moon &&
                !OpenWorldPilotBridge.TryCompleteDeparture(game, land), turn + "-only-once");
            for (int i = 0; i < 9; i++) land.AdvanceSkyTick();
            moon = WorldSkyClock.LunarTicks(moon + 9);
            require(OpenWorldPilotBridge.TryBeginReturn(game) && WorldSkyClock.CurrentLunarTicks(game) == moon, turn + "-leave-again");
        }
        game.SetMoveInput(-10000, 0);
        for (int i = 0; i < 360 && p.OpenWorldPilotTransit.Value.DistanceMm > 0; i++) game.Step();
        require(OpenWorldPilotBridge.TryFinishAtVillage(game) && game.CurrentTick == parked &&
            WorldSkyClock.CurrentLunarTicks(game) == moon && p.Social.Forge.ProcessedTicks == forge, label + "-home");
    }

    private static void AuthoredBridgeReturn(Action<bool, string> require)
    {
        byte[] bytes = File.ReadAllBytes(WildwoodLayoutPath);
        for (int lateral = -3; lateral <= 3; lateral++)
        {
            string label = "wildwood-pilot-return-" + lateral;
            var progress = CharacterProgression.CreateEntryProfile();
            require(progress.EnterVillage(), label + "-village");
            progress.Social.EnableForge();
            var game = new ArenaSimulation(9863, progress);
            require(game.CompleteArrivalScene(), label + "-arrival");
            game.SetMoveInput(10000, 0);
            for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
            game.SetMoveInput(0, 10000);
            for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
            long homeX = game.PlayerXmm, homeZ = game.PlayerZmm;
            require(OpenWorldPilotBridge.TryBeginDeparture(game), label + "-departure");
            var departure = progress.OpenWorldPilotTransit.Value;
            game.SetMoveInput(10000, 0);
            for (int i = 0; i < 360 && progress.OpenWorldPilotTransit.Value.DistanceMm < departure.LengthMm; i++) game.Step();
            var land = new ResourceLandExpedition(bytes, true);
            require(OpenWorldPilotBridge.TryCompleteDeparture(game, land), label + "-land");
            long speed = progress.MoveSpeedBp;
            long limit = ArenaSimulation.PlayerSpeedMmPerTick * speed / 10000;
            for (int i = 0; i < Math.Abs(lateral); i++) land.Step(0, Math.Sign(lateral) * 10000, speed);
            for (int i = 0; i < 8; i++) land.Step(10000, 0, speed);
            require(!land.AtReturn && !land.StepToBridgeAnchor(speed), label + "-outside");
            for (int i = 0; i < 16 && !land.AtReturn; i++) land.Step(-10000, 0, speed);
            string before = progress.SaveString();
            require(land.AtReturn && !land.AtBridgeAnchor && !OpenWorldPilotBridge.TryBeginReturn(game) &&
                game.ActiveResourceLand == land && before == progress.SaveString(), label + "-refuse-snap");
            for (int i = 0; i < 8 && !land.AtBridgeAnchor; i++)
            {
                long x = land.Xmm, z = land.Zmm;
                require(land.StepToBridgeAnchor(speed), label + "-approach-" + i);
                land.StepEncounters(false, false);
                long dx = land.Xmm - x, dz = land.Zmm - z;
                require(dx * dx + dz * dz <= limit * limit &&
                    CharacterProgression.TryLoad(progress.SaveString(), out var saved) &&
                    saved.StableHash == progress.StableHash, label + "-bounded-save-" + i);
            }
            for (int tick = 0; tick < 23; tick++) land.AdvanceSkyTick();
            ulong moon = WorldSkyClock.CurrentLunarTicks(game);
            ulong calendar = progress.Social.Forge.ProcessedTicks;
            var last = OpenWorldPilotProjection.Capture(game);
            require(land.AtBridgeAnchor && OpenWorldPilotBridge.TryBeginReturn(game), label + "-transfer");
            var first = OpenWorldPilotProjection.Capture(game);
            require(WorldSkyClock.CurrentLunarTicks(game) == moon && progress.Social.Forge.ProcessedTicks == calendar,
                label + "-moon-transfer");
            string checkpoint = progress.SaveString();
            require(CharacterProgression.TryLoad(checkpoint, out var reloaded) && reloaded.SaveString() == checkpoint &&
                WorldSkyClock.CurrentLunarTicks(new ArenaSimulation(9863, reloaded)) == moon, label + "-moon-reload");
            require(last.WorldXmm == first.WorldXmm && last.WorldZmm == first.WorldZmm &&
                !progress.ResourceLandRoute.HasValue && progress.OpenWorldPilotTransit.Value.Returning, label + "-seam");
            if (lateral == 0)
                foreach (int steps in new[] { 1, 7, 140, 270 }) TurnBackOnReturn878(require, bytes, checkpoint, steps);
            game.SetMoveInput(-10000, 0);
            for (int i = 0; i < 360 && progress.OpenWorldPilotTransit.Value.DistanceMm > 0; i++) game.Step();
            require(OpenWorldPilotBridge.TryFinishAtVillage(game) && game.PlayerXmm == homeX && game.PlayerZmm == homeZ,
                label + "-home");

            // The transit is gone and a healthy hero has no separate health token.
            // Reopen with the player's default seed, without feeding it the parked seed.
            string homeSave = game.SaveHealthCheckpoint();
            require(CharacterProgression.TryLoad(homeSave, out var homeProfile) &&
                homeProfile.SaveString() == homeSave && !homeProfile.OpenWorldPilotTransit.HasValue &&
                !homeProfile.ResourceLandRoute.HasValue, label + "-home-cold-record");
            if (homeProfile == null) return;
            homeProfile.Social.EnableForge();
            homeProfile.UseCombatV2();
            ulong homeSeed = homeProfile.HealthCheckpointSeedOr(0xA11CE2026UL);
            var cold = new ArenaSimulation(homeSeed, homeProfile);
            require(cold.ResumeHealthCheckpoint() && homeSeed == departure.Seed &&
                cold.CurrentTick == departure.ParkedTick && cold.PlayerXmm == homeX && cold.PlayerZmm == homeZ &&
                cold.PlayerHealth == game.PlayerHealth && ResourceLandExpedition.CanDepart(cold) &&
                WorldSkyClock.CurrentLunarTicks(cold) == moon && homeProfile.Social.Forge.ProcessedTicks == calendar,
                label + "-home-cold-anchor");
        }
    }

    /// <summary>Needs the authored Wildwood heights: the PlayMode route's fixed legs (MansionRouteFixture) on the real rules, from
    /// the Wildwood entry over the forecourt onto the porch, through the house into the west wing's sacristy and back to the old
    /// approach. Every tick is the rules' first step (no sliding), so the reversed legs end exactly where the way began.</summary>
    private static void AuthoredPlayModeRoute(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-route-village-entry");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "mansion-route-village-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        var land = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(land.TryBind(village), "mansion-route-bind-at-the-wildwood-entry");
        bool exact = true;
        foreach (string run in MansionRouteFixture.WalkToOldApproach.Split(' '))
        {
            int dx = run[0] == 'E' ? 10000 : run[0] == 'W' ? -10000 : 0, dz = run[0] == 'N' ? 10000 : run[0] == 'S' ? -10000 : 0;
            int ticks = int.Parse(run.Substring(1), System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < ticks; i++)
            {
                long x = land.Xmm, z = land.Zmm;
                land.Step(dx, dz, 10000);
                exact &= land.Xmm == x + dx * 620 / 10000 && land.Zmm == z + dz * 620 / 10000;
            }
        }
        require(exact && land.Xmm == MansionRouteFixture.WalkEndXmm && land.Zmm == MansionRouteFixture.WalkEndZmm,
            "mansion-route-wildwood-lattice-walk-still-open");
        require(Legs(land, MansionRouteFixture.OntoOldApproach, MansionRouteFixture.OldApproachXmm, MansionRouteFixture.OldApproachZmm),
            "mansion-route-onto-the-old-approach");
        require(Legs(land, MansionRouteFixture.Forecourt, MansionRouteFixture.PorchXmm, MansionRouteFixture.PorchZmm) &&
            land.AtMansionApproach && !land.InMansion && land.Ymm == MansionLayout.FloorMm && !land.UnderMansionRoof,
            "mansion-route-over-the-forecourt-onto-the-porch");
        require(Legs(land, MansionRouteFixture.Keeper, MansionRouteFixture.KeeperXmm, MansionRouteFixture.KeeperZmm) &&
            land.AtMansionApproach && land.CanReceiveMansionCandle && land.TryReceiveMansionCandle(), "mansion-route-candle-from-the-keeper");
        require(land.TrySetMansion(true), "mansion-route-enters-at-the-keeper");
        require(Legs(land, MansionRouteFixture.Hall, MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm) &&
            land.UnderMansionRoof && land.CanPlaceMansionCandle, "mansion-route-hall-at-the-candle-place");
        require(Legs(land, MansionRouteFixture.SideDoor, MansionRouteFixture.SideDoorXmm, MansionRouteFixture.SideDoorZmm) &&
            land.ActiveEncounterIndex == -1, "mansion-route-side-chamber-door-outside-the-guard-sight");
        require(Legs(land, MansionRouteFixture.Reversed(MansionRouteFixture.SideDoor), MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm),
            "mansion-route-back-from-the-side-chamber-door");
        require(Legs(land, MansionRouteFixture.Salon, MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm) && land.AtMansionTraveler &&
            Near(land, 481053, 587455, 1700), "mansion-route-salon-between-traveler-and-bowl");
        require(Legs(land, MansionRouteFixture.Book, MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm) && land.AtMansionGuestBook &&
            land.ActiveEncounterIndex == -1, "mansion-route-reading-table-at-the-guest-book");
        require(Legs(land, MansionRouteFixture.Gallery, MansionRouteFixture.GalleryXmm, MansionRouteFixture.GalleryZmm) && land.UnderMansionRoof,
            "mansion-route-ancestor-gallery");
        require(Legs(land, MansionRouteFixture.Sacristy, MansionRouteFixture.SacristyXmm, MansionRouteFixture.SacristyZmm) && land.UnderMansionRoof,
            "mansion-route-sacristy");
        foreach (var (legs, x, z, name) in new[] {
            (MansionRouteFixture.Sacristy, MansionRouteFixture.GalleryXmm, MansionRouteFixture.GalleryZmm, "gallery"),
            (MansionRouteFixture.Gallery, MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm, "book"),
            (MansionRouteFixture.Book, MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm, "salon"),
            (MansionRouteFixture.Salon, MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm, "hall"),
            (MansionRouteFixture.Hall, MansionRouteFixture.KeeperXmm, MansionRouteFixture.KeeperZmm, "keeper") })
            require(Legs(land, MansionRouteFixture.Reversed(legs), x, z), "mansion-route-reversed-to-the-" + name);
        require(land.TrySetMansion(false), "mansion-route-leaves-at-the-keeper");
        require(Legs(land, MansionRouteFixture.Reversed(MansionRouteFixture.Keeper), MansionRouteFixture.PorchXmm, MansionRouteFixture.PorchZmm) &&
            Legs(land, MansionRouteFixture.Reversed(MansionRouteFixture.Forecourt), MansionRouteFixture.OldApproachXmm, MansionRouteFixture.OldApproachZmm),
            "mansion-route-reversed-to-the-old-approach");
        // The Hüter in the side chamber sees a hero who walks up to his post.
        var guardProgress = CharacterProgression.CreateEntryProfile();
        require(guardProgress.EnterVillage(), "mansion-route-guard-village-entry");
        guardProgress.Social.EnableForge();
        var guardVillage = new ArenaSimulation(9863, guardProgress);
        require(guardVillage.CompleteArrivalScene(), "mansion-route-guard-village-arrival");
        guardProgress.ResourceLandRoute = new ResourceLandRouteState(true, (int)MansionRouteFixture.HallXmm, (int)MansionRouteFixture.HallZmm,
            guardVillage.ResourceLandWorldSeed, guardVillage.CurrentTick, 20000, 0);
        var guarded = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(guarded.TryBind(guardVillage), "mansion-route-guard-bind-in-the-hall");
        bool spotted = false;
        foreach (var leg in MansionRouteFixture.SideChamber)
            for (int i = 0; i < leg[2] && !spotted; i++) { guarded.Step(leg[0], leg[1], 10000); spotted = guarded.ActiveEncounterIndex == 5; }
        require(spotted, "mansion-route-side-chamber-hueter-spots-the-hero");
    }

    private static bool Near(ResourceLandExpedition land, long x, long z, long radius)
    {
        long dx = land.Xmm - x, dz = land.Zmm - z;
        return dx * dx + dz * dz <= radius * radius;
    }

    /// <summary>Full-speed ticks of the legs; every tick must be the rules' first step (the exact delta of TryMove's direction),
    /// and the walk must end on the pinned point.</summary>
    /// <summary>Authored (needs the private Wildwood.bytes): the approach circle reaches through the south door into the hall. Switching routes is only allowed
    /// where the hero may stand on the route he switches to, so "Zurück nach Wildwood" never strands him inside the house.</summary>
    private static void LeaveOnlyFromThePorch(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-leave-village-entry");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "mansion-leave-village-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        var land = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(land.TryBind(village), "mansion-leave-bind");
        foreach (string run in MansionRouteFixture.WalkToOldApproach.Split(' '))
        {
            int dx = run[0] == 'E' ? 10000 : run[0] == 'W' ? -10000 : 0, dz = run[0] == 'N' ? 10000 : run[0] == 'S' ? -10000 : 0;
            for (int i = 0, n = int.Parse(run.Substring(1), System.Globalization.CultureInfo.InvariantCulture); i < n; i++) land.Step(dx, dz, 10000);
        }
        require(Legs(land, MansionRouteFixture.OntoOldApproach, MansionRouteFixture.OldApproachXmm, MansionRouteFixture.OldApproachZmm) &&
            Legs(land, MansionRouteFixture.Forecourt, MansionRouteFixture.PorchXmm, MansionRouteFixture.PorchZmm) &&
            Legs(land, MansionRouteFixture.Keeper, MansionRouteFixture.KeeperXmm, MansionRouteFixture.KeeperZmm) && land.TrySetMansion(true),
            "mansion-leave-entered-at-the-porch");
        // Into the hall along the fixture's hall leg, as far as the approach circle still reaches.
        var hall = MansionRouteFixture.Hall;
        for (int i = 0; i < hall[0][2]; i++) land.Step(hall[0][0], hall[0][1], 10000);
        long insideX = 0, insideZ = 0;
        for (int i = 0; i < hall[1][2]; i++)
        {
            land.Step(hall[1][0], hall[1][1], 10000);
            if (land.AtMansionApproach && !ResourceLandExpedition.ValidPosition(land.Xmm, land.Zmm, false)) { insideX = land.Xmm; insideZ = land.Zmm; break; }
        }
        require(insideX != 0 && land.UnderMansionRoof, "mansion-leave-the-approach-circle-reaches-into-the-hall");
        require(!land.CanSetMansion && !land.TrySetMansion(false) && land.InMansion && land.Xmm == insideX && land.Zmm == insideZ,
            "mansion-leave-refused-inside-the-house");
        require(progress.ResourceLandRoute.Value.InMansion, "mansion-leave-refusal-keeps-the-mansion-route");
        // Back out on the porch the same button works.
        for (int i = 0; i < 20 && land.UnderMansionRoof; i++) land.Step(-hall[1][0], -hall[1][1], 10000);
        require(!land.UnderMansionRoof && land.AtMansionApproach && land.CanSetMansion && land.TrySetMansion(false) && !land.InMansion &&
            ResourceLandExpedition.ValidPosition(land.Xmm, land.Zmm, false), "mansion-leave-allowed-on-the-porch");
        RestoredDoorClearance(require, progress, land, hall[1]);
    }

    // Real early exit after the first step back through the door. The centre
    // is outside, yet the 450 mm player radius still overlaps the V6 leaf.
    private static void RestoredDoorClearance(Action<bool, string> require,
        CharacterProgression progress, ResourceLandExpedition original, int[] hallLeg)
    {
        string save = progress.SaveString();
        require(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save,
            "mansion-door-early-exit-preserves-save");
        var land = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(land.TryBind(new ArenaSimulation(9863, loaded)) && !land.InMansion && !land.UnderMansionRoof &&
            land.Xmm == original.Xmm && land.Zmm == original.Zmm && land.Ymm == original.Ymm &&
            land.CanSetMansion, "mansion-door-early-exit-restores-position-and-action");
        const long ox = OpenWorldPilotProjection.WildwoodOffsetXmm, oz = OpenWorldPilotProjection.WildwoodOffsetZmm;
        long x = land.Xmm + ox, z = land.Zmm + oz;
        require(x == 674087 && z == 261586, "mansion-door-pin-legal-early-exit");
        require(!MansionDoorProjection874.ShowClosed(land.InMansion, x, z, x, z),
            "mansion-door-must-not-close-through-restored-player");
        land.Step(-hallLeg[0], -hallLeg[1], 10000);
        long px = land.Xmm + ox, pz = land.Zmm + oz;
        require(px == 673962 && pz == 260979 && !land.InMansion,
            "mansion-door-step-back-without-switching-routes");
        require(!MansionDoorProjection874.ShowClosed(land.InMansion, px, pz, x, z),
            "mansion-door-waits-for-interpolated-player");
        require(MansionDoorProjection874.ShowClosed(land.InMansion, px, pz, px, pz),
            "mansion-door-closes-once-player-clears-it");
        require(land.TrySetMansion(true) && !land.UnderMansionRoof &&
            !MansionDoorProjection874.ShowClosed(land.InMansion, px, pz, px, pz),
            "mansion-door-reopens-before-roof-change");
        require(progress.SaveString() == save, "mansion-door-probe-does-not-touch-original-save");
    }

    // Available in CI even when the owner-provisioned Wildwood layout is absent.
    private static void DoorClearanceBoundary(Action<bool, string> require)
    {
        const long x = 674087, z = 261586;
        const long edge = MansionDoorProjection874.MinZ - ArenaSimulation.PlayerRadiusMm;
        require(ResourceLandExpedition.ValidPosition(x - OpenWorldPilotProjection.WildwoodOffsetXmm,
            z - OpenWorldPilotProjection.WildwoodOffsetZmm, false), "mansion-door-outside-position-is-legal");
        require(!MansionDoorProjection874.ShowClosed(false, x, z, x, z), "mansion-door-radius-overlaps-leaf-after-exit");
        require(!MansionDoorProjection874.ShowClosed(false, x, edge, x, edge), "mansion-door-touching-is-not-clear");
        require(MansionDoorProjection874.ShowClosed(false, x, edge - 1, x, edge - 1), "mansion-door-closes-past-touching");
        require(!MansionDoorProjection874.ShowClosed(true, x, edge - 1, x, edge - 1), "mansion-door-open-on-entry");
        require(!MansionDoorProjection874.ShowClosed(false, x, z, x, edge - 1), "mansion-door-waits-for-current-pose");
        require(!MansionDoorProjection874.ShowClosed(false, x, edge - 1, x, z), "mansion-door-waits-for-visible-pose");
    }


    private static bool Legs(ResourceLandExpedition land, int[][] legs, long endX, long endZ)
    {
        foreach (var leg in legs)
        {
            long magnitude = FixedMath.IntegerSqrt((long)leg[0] * leg[0] + (long)leg[1] * leg[1]);
            long dx = leg[0] * ArenaSimulation.PlayerSpeedMmPerTick / magnitude, dz = leg[1] * ArenaSimulation.PlayerSpeedMmPerTick / magnitude;
            for (int i = 0; i < leg[2]; i++)
            {
                long x = land.Xmm, z = land.Zmm;
                land.Step(leg[0], leg[1], 10000);
                if (land.Xmm != x + dx || land.Zmm != z + dz) return false;
            }
        }
        return land.Xmm == endX && land.Zmm == endZ;
    }

    /// <summary>Needs the authored Wildwood heights: an old save with a Wildwood point in the reading room loads, binds with the
    /// hero at the Mansion approach and saves the approach.</summary>
    private static void AuthoredOldSaveInHouse(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-old-save-village-entry");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "mansion-old-save-village-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        require(ResourceLandExpedition.CanDepart(village), "mansion-old-save-real-village-gate");
        progress.ResourceLandRoute = new ResourceLandRouteState(false, 459569, 594862, village.ResourceLandWorldSeed,
            village.CurrentTick, (int)village.PlayerXmm, (int)village.PlayerZmm);
        string old = progress.SaveString();
        require(CharacterProgression.TryLoad(old, out var resumed), "mansion-old-save-in-house-loads");
        var again = new ArenaSimulation(9863, resumed);
        again.CompleteArrivalScene();
        var land = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(land.TryBind(again) && !land.InMansion && land.Xmm == ResourceLandExpedition.MansionApproachXmm &&
            land.Zmm == ResourceLandExpedition.MansionApproachZmm && land.AtMansionApproach && !land.UnderMansionRoof,
            "mansion-old-save-in-house-hero-stands-at-approach");
        string next = resumed.SaveString();
        require(next != old && CharacterProgression.TryLoad(next, out var reread) && reread.SaveString() == next &&
            reread.TryGetSection("resource-land.v1", out var nextToken) &&
            nextToken.EndsWith("|wildwood|481814|560251", StringComparison.Ordinal), "mansion-old-save-in-house-next-save-writes-approach");
    }

    /// <summary>Layout-free: every room of the new house (#280) and of the west wing is reachable in steps of at most 620 mm on
    /// the Mansion route, the walls around them stay closed and the way back ends on the porch again.</summary>
    private static void PassageWalk(Action<bool, string> require)
    {
        var (candleX, candleZ) = World(28000, 12500);
        require(!ResourceLandExpedition.ValidPosition(candleX, candleZ, false), "mansion-vestibule-requires-active-route");
        require(ResourceLandExpedition.ValidPosition(candleX, candleZ, true), "mansion-vestibule-target-walkable");
        var (wallX, wallZ) = World(24000, 8800);
        require(!ResourceLandExpedition.ValidPosition(wallX, wallZ, true) && !ResourceLandExpedition.ValidPosition(wallX, wallZ, false),
            "mansion-south-wall-remains-blocked");
        var (eastX, eastZ) = World(54100, 15000);
        require(!ResourceLandExpedition.ValidPosition(eastX, eastZ, true), "mansion-east-wall-remains-blocked");
        var (closedX, closedZ) = World(49000, 36000);
        require(!ResourceLandExpedition.ValidPosition(closedX, closedZ, true), "mansion-closed-north-east-room-stays-shut");
        require(!ResourceLandExpedition.MansionPassage(643900, 379900) && !ResourceLandExpedition.ValidPosition(643900, 379900, true),
            "mansion-far-point-is-no-passage");
        require(!ResourceLandExpedition.UnderMansionRoofAt(ResourceLandExpedition.MansionApproachXmm,
            ResourceLandExpedition.MansionApproachZmm) && ResourceLandExpedition.ValidPosition(ResourceLandExpedition.MansionApproachXmm,
            ResourceLandExpedition.MansionApproachZmm, false), "mansion-approach-on-the-open-porch-of-both-routes");
        var (porchX, porchZ) = World(28000, 7900);
        var (sillX, sillZ) = World(28000, 9500);
        require(ResourceLandExpedition.MansionPassage(porchX, porchZ) && !ResourceLandExpedition.UnderMansionRoofAt(porchX, porchZ) &&
            ResourceLandExpedition.UnderMansionRoofAt(sillX, sillZ), "mansion-roof-begins-behind-the-south-door");
        require(ResourceLandExpedition.UnderMansionRoofAt(candleX, candleZ), "mansion-vestibule-target-under-roof");

        long x = ResourceLandExpedition.MansionApproachXmm, z = ResourceLandExpedition.MansionApproachZmm;
        foreach (var leg in HouseWay)
            for (int k = 0; k < leg.Points.Length; k += 2) Walk(require, ref x, ref z, leg.Points[k], leg.Points[k + 1], true, "mansion-" + leg.Name);
        require(x == 459569 && z == 594862, "mansion-reading-room-target");
        require(!ResourceLandExpedition.ValidPosition(450671, 596516, true), "mansion-reading-room-outer-wall-remains-blocked");

        // The west wing, unchanged: fixed 620 mm ticks along its rooms and back.
        for (int tick = 0; tick < 3; tick++)
        {
            x -= 131;
            z -= 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true), "mansion-ancestor-gallery-door-south-tick-" + tick);
        }
        require(x == 459176 && z == 593047, "mansion-ancestor-gallery-door-fixed-tick-target");
        for (int tick = 0; tick < 28; tick++)
        {
            x -= 606;
            z += 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true), "mansion-map-room-west-tick-" + tick);
        }
        require(x == 442208 && z == 596631, "mansion-map-room-fixed-tick-target");
        require(!ResourceLandExpedition.ValidPosition(437040, 604525, true), "mansion-map-room-north-outer-wall-remains-blocked");
        for (int tick = 0; tick < 20; tick++)
        {
            x -= 606;
            z += 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true), "mansion-west-chapel-reliquary-tick-" + tick);
        }
        require(x == 430088 && z == 599191, "mansion-west-chapel-reliquary-fixed-tick-target");
        require(!ResourceLandExpedition.ValidPosition(423527, 600532, true), "mansion-west-chapel-outer-wall-remains-blocked");
        for (int tick = 0; tick < 16; tick++)
        {
            x -= 620;
            require(ResourceLandExpedition.ValidPosition(x, z, true), "mansion-sacristy-confessional-tick-" + tick);
        }
        require(x == 420168 && z == 599191, "mansion-sacristy-confessional-fixed-tick-target");
        require(!ResourceLandExpedition.ValidPosition(415208, 599191, true), "mansion-sacristy-confessional-outer-wall-remains-blocked");
        for (int tick = 0; tick < 16; tick++)
        {
            x += 620;
            require(ResourceLandExpedition.ValidPosition(x, z, true), "mansion-sacristy-confessional-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 48; tick++)
        {
            x += 606;
            z -= 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true), "mansion-west-wing-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 3; tick++)
        {
            x += 131;
            z += 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true), "mansion-ancestor-gallery-door-reverse-tick-" + tick);
        }
        require(x == 459569 && z == 594862, "mansion-west-wing-roundtrip-to-the-reading-room");
        for (int k = 0; k < HouseWayBack.Length; k += 2) Walk(require, ref x, ref z, HouseWayBack[k], HouseWayBack[k + 1], true, "mansion-way-back");
        require(x == ResourceLandExpedition.MansionApproachXmm && z == ResourceLandExpedition.MansionApproachZmm,
            "mansion-house-roundtrip-ends-on-the-porch");
        foreach (var room in RoomTargets)
        {
            require(ResourceLandExpedition.UnderMansionRoofAt(room.X, room.Z), "mansion-room-under-roof-" + room.Name);
            require(!ResourceLandExpedition.ValidPosition(room.X, room.Z, false), "mansion-room-closed-from-wildwood-" + room.Name);
        }
    }

    /// <summary>Straight steps of at most 620 mm from (x, z) to the target (integer interpolation); every step must be valid on
    /// the given route.</summary>
    private static void Walk(Action<bool, string> require, ref long x, ref long z, long toX, long toZ, bool mansion, string name)
    {
        long dx = toX - x, dz = toZ - z, length = FixedMath.IntegerSqrt(dx * dx + dz * dz);
        long n = Math.Max(1, (length + 619) / 620), fromX = x, fromZ = z;
        for (long k = 1; k <= n; k++)
        {
            long px = fromX + (dx >= 0 ? dx * k / n : -((-dx) * k / n)), pz = fromZ + (dz >= 0 ? dz * k / n : -((-dz) * k / n));
            require(ResourceLandExpedition.ValidPosition(px, pz, mansion), name + "-step-" + k);
        }
        x = toX; z = toZ;
    }

    /// <summary>Layout-free: from the bowl in the north salon the reader reaches the reading table under the roof (the walk of the
    /// authored test and the PlayMode route). No step of that way and not the table itself lies within the leash of a Mansion
    /// guard, so the side chamber's Hüter (Watch[5]) can neither spot nor follow the reader there.</summary>
    private static void GuestBookApproach(Action<bool, string> require)
    {
        // Review 2026-12-05: the book is read inside the reading room, not through its west wall from the next room.
        require(ResourceLandExpedition.MansionGuestBookReachAt(452297, 598258), "guest-book-reachable-at-the-reading-table");
        require(!ResourceLandExpedition.MansionGuestBookReachAt(449922, 599095) && ResourceLandExpedition.UnderMansionRoofAt(449922, 599095),
            "guest-book-not-through-the-west-wall-from-the-next-room");
        long[] way = BowlToBook;
        long x = 481640, z = 586866, nearest = long.MaxValue;
        long Nearest(long px, long pz)
        {
            long best = long.MaxValue;
            foreach (var guard in ResourceLandExpedition.Watch)
            {
                if (!guard.Mansion) continue;
                long dx = px - guard.HomeX, dz = pz - guard.HomeZ;
                best = Math.Min(best, FixedMath.IntegerSqrt(dx * dx + dz * dz) - (guard.AlertMm + 600));
            }
            return best;
        }
        int steps = 0;
        for (int k = 0; k < way.Length; k += 2)
        {
            long dx = way[k] - x, dz = way[k + 1] - z, length = FixedMath.IntegerSqrt(dx * dx + dz * dz);
            long n = Math.Max(1, (length + 619) / 620), fromX = x, fromZ = z;
            for (long t = 1; t <= n; t++, steps++)
            {
                long px = fromX + (dx >= 0 ? dx * t / n : -((-dx) * t / n)), pz = fromZ + (dz >= 0 ? dz * t / n : -((-dz) * t / n));
                require(ResourceLandExpedition.ValidPosition(px, pz, true) && ResourceLandExpedition.UnderMansionRoofAt(px, pz),
                    "mansion-guest-book-approach-leg-" + k / 2 + "-step-" + t);
                nearest = Math.Min(nearest, Nearest(px, pz));
            }
            x = way[k]; z = way[k + 1];
        }
        long bx = x - ResourceLandExpedition.MansionGuestBookXmm, bz = z - ResourceLandExpedition.MansionGuestBookZmm;
        require(bx * bx + bz * bz <= 1500L * 1500L, "mansion-guest-book-table-within-reach");
        long table = Nearest(ResourceLandExpedition.MansionGuestBookXmm, ResourceLandExpedition.MansionGuestBookZmm);
        Console.WriteLine("GUEST_BOOK_APPROACH " + steps + " steps; closest Mansion guard leash margin " + nearest +
            " mm on the way, " + table + " mm at the table");
        require(nearest > 0 && table > 0, "mansion-guest-book-way-outside-mansion-guard-leash");
    }

    /// <summary>Layout-free: on the Wildwood route the new house (#280), its embankment and the west wing are solid. Walking at
    /// them from the open forest in fixed 620-mm ticks along the house's frame stops at the pinned point (the layout's solid
    /// cells hold the hero's radius; the west wing's outer faces plus the radius) and never under the roof.</summary>
    private static void WildwoodWingWalls(Action<bool, string> require)
    {
        const long r = ArenaSimulation.PlayerRadiusMm;
        // Start and stop in the house's frame; the walk runs along local X (+1 east, -1 west) or local Z (+1 north, -1 south).
        var approaches = new (string Name, long LocalX, long LocalZ, bool AlongX, int Sign, int Ticks, long StopX, long StopZ)[] {
            ("house-from-west", -6000, 12000, true, 1, 14, 2672, 12009),
            ("house-west-bay-from-west", -6000, 25000, true, 1, 9, -425, 25003),
            ("porch-west-end-from-west", -6000, 6000, true, 1, 18, 5148, 6013),
            ("house-embankment-from-east", 72000, 20000, true, -1, 15, 62702, 19985),
            ("house-embankment-from-south-east", 52000, -10000, false, 1, 11, 52020, -3189),
            ("west-door-annex-from-north", 2000, 41000, false, -1, 1, 1997, 40376)
        };
        foreach (var a in approaches)
        {
            var (x, z) = World(a.LocalX, a.LocalZ);
            long stepX = a.AlongX ? a.Sign * 606 : a.Sign * 131, stepZ = a.AlongX ? -a.Sign * 128 : a.Sign * 605;
            require(ResourceLandExpedition.ValidPosition(x, z, false), "wildwood-house-start-open-" + a.Name);
            int ticks = 0;
            while (ticks < 60 && ResourceLandExpedition.ValidPosition(x + stepX, z + stepZ, false))
            {
                x += stepX;
                z += stepZ;
                ticks++;
            }
            ResourceLandExpedition.MansionLocal(x, z, out long stopX, out long stopZ);
            require(ticks == a.Ticks && stopX == a.StopX && stopZ == a.StopZ && !ResourceLandExpedition.UnderMansionRoofAt(x, z),
                "wildwood-house-stops-at-the-pinned-point-" + a.Name);
        }
        // The west wing keeps its outer faces: from the south the walk stops one radius before local Z 28037.
        foreach (long localX in new[] { -5000L, -10000L, -18000L, -30000L, -42000L })
        {
            var (x, z) = World(localX, 26000);
            int ticks = 0;
            while (ticks < 40 && ResourceLandExpedition.ValidPosition(x + 131, z + 605, false)) { x += 131; z += 605; ticks++; }
            ResourceLandExpedition.MansionLocal(x, z, out _, out long stopZ);
            ResourceLandExpedition.MansionLocal(x + 131, z + 605, out _, out long nextZ);
            require(ticks < 40 && stopZ <= 28037 - r && 28037 - r - stopZ < 620 && nextZ > 28037 - r, "wildwood-west-wing-south-face-" + localX);
        }
        // The west wing's north wall (local Z 40963) lies so far north that a body clear of it would stand off the layout.
        foreach (long localX in new[] { 655L, -6000L, -18000L, -30000L, -42000L, -48803L })
        {
            var (x, z) = World(localX, 40963 + r);
            require(z > 599760 - r && !ResourceLandExpedition.ValidPosition(x, z, false), "wildwood-west-wing-north-face-beyond-bound-" + localX);
        }
    }

    /// <summary>Layout-free: the generated layout of the new house (#280) decodes to the baked cell counts, its forecourt meets the
    /// porch at the floor's height and its constants agree with the expedition (approach on the porch, west door, west wing).</summary>
    private static void MansionLayoutContract(Action<bool, string> require)
    {
        var counts = new int[6];
        int bandAtPorch = 0, bandOff = 0, bandMismatch = 0;
        long minBand = long.MaxValue, maxBand = long.MinValue;
        for (int row = 0; row < MansionLayout.RowCount; row++)
            for (int column = 0; column < MansionLayout.Columns; column++)
            {
                long lx = MansionLayout.MinXmm + column * MansionLayout.CellMm + MansionLayout.CellMm / 2;
                long lz = MansionLayout.MinZmm + row * MansionLayout.CellMm + MansionLayout.CellMm / 2;
                var cell = MansionLayout.At(lx, lz);
                counts[(int)cell]++;
                bool band = MansionLayout.TryBandHeight(lx, lz, out long h);
                if (band != (cell == MansionLayout.Cell.Band)) bandMismatch++;
                if (!band) continue;
                minBand = Math.Min(minBand, h); maxBand = Math.Max(maxBand, h);
                var north = MansionLayout.At(lx, lz + MansionLayout.CellMm);
                if (north == MansionLayout.Cell.Porch && lz < MansionLayout.PorchMinZmm)
                {
                    bandAtPorch++;
                    if (Math.Abs(h - MansionLayout.FloorMm) > 150) bandOff++;
                }
            }
        Console.WriteLine("MANSION_LAYOUT outside " + counts[0] + " inside " + counts[1] + " porch " + counts[2] + "+" + counts[3] +
            " band " + counts[4] + " solid " + counts[5] + "; band " + minBand + ".." + maxBand + " mm, " + bandAtPorch + " cells before the porch");
        require(bandMismatch == 0, "mansion-layout-band-heights-only-on-band-cells");
        require(counts[0] == 23730 && counts[1] == 16099 && counts[2] == 2528 && counts[3] == 6 && counts[4] == 8862 && counts[5] == 15975,
            "mansion-layout-decodes-to-the-baked-cell-counts");
        require(minBand >= 56000 && maxBand <= 67500, "mansion-layout-band-within-the-wildwood-heights");
        require(bandAtPorch > 20 && bandOff == 0, "mansion-layout-forecourt-meets-the-porch-at-floor-height");
        ResourceLandExpedition.MansionLocal(ResourceLandExpedition.MansionApproachXmm, ResourceLandExpedition.MansionApproachZmm, out long ax, out long az);
        require(MansionLayout.At(ax, az) == MansionLayout.Cell.Porch && az > MansionLayout.PorchMinZmm && az < MansionLayout.PorchMaxZmm,
            "mansion-layout-approach-on-the-porch");
        // The kitchen's west door opens into the annex; the annex meets the west wing through the openings of its east wall.
        long doorZ = (MansionLayout.WestDoorMinZmm + MansionLayout.WestDoorMaxZmm) / 2;
        require(MansionLayout.At(4100, doorZ) == MansionLayout.Cell.Inside && MansionLayout.At(4100, MansionLayout.WestDoorMinZmm - 300) == MansionLayout.Cell.Solid &&
            MansionLayout.At(2000, doorZ) == MansionLayout.Cell.Inside && MansionLayout.At(0, 34500) == MansionLayout.Cell.Inside &&
            MansionLayout.At(0, 38500) == MansionLayout.Cell.Inside && MansionLayout.At(0, doorZ) != MansionLayout.Cell.Inside,
            "mansion-layout-annex-joins-kitchen-and-west-wing");
    }

    /// <summary>Layout-free: a Hüter fight saved in the old house (before #280) at his old post loads as written and settles:
    /// no fight is active afterwards and the guards keep their health. A fight at his new post stays as it was; a post
    /// that neither house had is refused.</summary>
    private static void OldHouseFightSettles(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-old-fight-village-entry");
        var route = new ResourceLandRouteState(true, 481814, 560251, 0x2687, 69, 20000, 0);
        progress.ResourceLandRoute = route;
        int hero = CombatRules.MaximumHealth(progress);
        var oldPost = new WildwoodFightState(hero, 0x4755455354UL) { Active = 5, X = 467829, Z = 576717 };
        oldPost.Health[5] = 500; oldPost.Health[0] = 0;
        require(WildwoodFightState.TryRead(oldPost.Token(), route, progress, out var settled) && settled.FromOldHouse &&
            settled.Active == 5 && settled.Token() == oldPost.Token(), "mansion-old-fight-reads-as-written");
        settled.SettleAtPost();
        require(settled.Active == -1 && settled.X == 0 && settled.Z == 0 && settled.Health[5] == 500 && settled.Health[0] == 0 &&
            !settled.FromOldHouse, "mansion-old-fight-settles-at-the-new-post");
        progress.WildwoodFight = oldPost;
        string old = progress.SaveString();
        require(CharacterProgression.TryLoad(old, out var loaded) && loaded.WildwoodFight != null && loaded.WildwoodFight.Active == -1 &&
            loaded.WildwoodFight.Health[5] == 500 && CharacterProgression.TryLoad(loaded.SaveString(), out var again) &&
            again.SaveString() == loaded.SaveString(), "mansion-old-fight-save-loads-and-resaves-settled");
        var guard = ResourceLandExpedition.Watch[5];
        var newPost = new WildwoodFightState(hero, 0x4755455354UL) { Active = 5, X = guard.HomeX, Z = guard.HomeZ };
        require(WildwoodFightState.TryRead(newPost.Token(), route, progress, out var kept) && kept.Active == 5 && kept.X == guard.HomeX &&
            !kept.FromOldHouse,
            "mansion-new-fight-keeps-its-place");
        var nowhere = new WildwoodFightState(hero, 0x4755455354UL) { Active = 5, X = 300000, Z = 300000 };
        require(!WildwoodFightState.TryRead(nowhere.Token(), route, progress, out _), "mansion-fight-off-both-houses-refused");
    }
}
