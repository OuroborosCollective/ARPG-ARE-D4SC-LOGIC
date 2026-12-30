using System;
using AreArpg.Core;
using Projection = AreArpg.Core.OpenWorldPilotProjection;

internal static class PilgrimGateReplayTests
{
    private const ulong Seed = 456;
    // Fixed world-space probe inside the straight section of the pilgrim path.
    private const long StopZmm = -32000;

    public static void Run(Action<bool, string> check)
    {
        Require(ArenaSimulation.TickMs == 100, "unexpected simulation tick");
        foreach (bool fromCourt in new[] { false, true })
        foreach (bool retreat in new[] { true, false })
        {
            var live = Approach(fromCourt);
            var parked = Pose(live);
            var bytes = live.SaveHealthCheckpoint();
            var loaded = Restore(bytes);
            var tick = live.CurrentTick;
            var hash = live.ComputeWorldHash();
            foreach (var game in new[] { live, loaded })
            {
                Require(!game.TryCancelPilgrimWalk() && game.TryPreparePilgrimArrival() == null,
                    "mid-path handoff accepted");
                for (int i = 0; i < 12; i++)
                {
                    Require(Pose(game).Equals(parked) && game.CurrentTick == tick && game.ComputeWorldHash() == hash,
                        "parked pose, tick or world hash changed");
                    Move(game, 0, 0);
                }
                Require(game.SaveHealthCheckpoint() == bytes && game.ComputeWorldHash() == hash &&
                    Pose(game).Equals(parked) && game.CurrentTick == tick, "idle drift");
            }

            int direction = retreat ? 10000 : -10000;
            int x = fromCourt ? direction : 0, z = fromCourt ? 0 : direction;
            int steps = 0;
            while (true)
            {
                var walk = live.Progression.PilgrimWalk.Value;
                Require(walk.FromCourt == fromCourt && live.CurrentTick == tick && loaded.CurrentTick == tick,
                    "departure anchor changed");
                if (walk.DistanceMm == (retreat ? 0 : walk.LengthMm)) break;
                Require(++steps <= 120, "path endpoint unreachable");
                Move(live, x, z);
                Move(loaded, x, z);
                long next = live.Progression.PilgrimWalk.Value.DistanceMm;
                Require(retreat ? next < walk.DistanceMm : next > walk.DistanceMm, "wrong direction");
                Require(Pose(live).Equals(Pose(loaded)) && live.ComputeWorldHash() == loaded.ComputeWorldHash(),
                    $"replay diverged at step {steps}");
            }

            bool finishInCourt = retreat ? fromCourt : !fromCourt;
            var target = finishInCourt ? Projection.Space.BellCourt : Projection.Space.Village;
            live = Finish(live, retreat);
            loaded = Finish(loaded, retreat);
            Require(live.ComputeWorldHash() == loaded.ComputeWorldHash(), "different handoff hash");
            string end = live.SaveHealthCheckpoint();
            check(steps > 0 && Pose(live).Location == target && Pose(live).Equals(Pose(loaded)) &&
                loaded.SaveHealthCheckpoint() == end &&
                CharacterProgression.TryLoad(end, out var saved) && saved.SaveString() == end,
                $"pilgrim-gate-replay-{parked.Location}-{(retreat ? "return" : "cross")}");
        }
    }

    private static ArenaSimulation Approach(bool fromCourt)
    {
        var profile = CharacterProgression.CreateEntryProfile();
        Require(profile.EnterVillage(), "village entry");
        profile.Social.EnableForge();
        Require(new ArenaSimulation(Seed, profile).CompleteArrivalScene(), "village arrival");
        profile.UseCombatV2();
        var game = Restore(profile.SaveString());
        for (int i = 0; i < 25 && !game.AtVillageCourtGate; i++) Move(game, 0, -10000);
        Require(game.AtVillageCourtGate && game.TryBeginPilgrimWalk(), "village departure");
        if (fromCourt)
        {
            for (int i = 0; i < 155; i++)
            {
                var walk = game.Progression.PilgrimWalk.Value;
                if (walk.DistanceMm == walk.LengthMm) break;
                Move(game, 0, -10000);
            }
            game = Finish(game, false);
            Require(game.InCourt && CourtTests.WalkTo(game, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 400, 1500)
                && game.AtWorldPassage && game.TryBeginPilgrimWalk(), "court departure");
        }

        for (int i = 0; i < 100; i++)
        {
            long z = Pose(game).WorldZmm;
            if (fromCourt ? z >= StopZmm : z <= StopZmm) break;
            Move(game, fromCourt ? -10000 : 0, fromCourt ? 0 : -10000);
        }
        var stop = Pose(game);
        Require(stop.Location == (fromCourt ? Projection.Space.BellCourt : Projection.Space.Village) &&
            stop.WorldXmm == 0 && Math.Abs(stop.WorldZmm - StopZmm) <= Stride(game), "stop outside gate");
        Move(game, 0, 0);
        Require(Pose(game).Equals(stop), "release moved the player");
        return game;
    }

    private static ArenaSimulation Restore(string bytes)
    {
        Require(CharacterProgression.TryLoad(bytes, out var profile) && profile.SaveString() == bytes,
            "checkpoint decode");
        var game = new ArenaSimulation(Seed, profile, profile.UnlockedCryptDepth, LootCatalog.Version4);
        Require(game.ResumeHealthCheckpoint() && game.SaveHealthCheckpoint() == bytes, "checkpoint restore");
        return game;
    }

    private static ArenaSimulation Finish(ArenaSimulation game, bool retreat)
    {
        var before = Pose(game);
        if (retreat) Require(game.TryCancelPilgrimWalk(), "cannot return at departure");
        else game = game.TryPreparePilgrimArrival();
        Require(game != null && !game.GameOver && !game.Progression.PilgrimWalk.HasValue, "unfinished path");
        CheckStride(before, game);
        return game;
    }

    private static void Move(ArenaSimulation game, long x, long z)
    {
        var before = Pose(game);
        game.SetMoveInput(x, z);
        game.Step();
        CheckStride(before, game);
    }

    private static Projection.Pose Pose(ArenaSimulation game)
    {
        var pose = Projection.Capture(game);
        Require(pose.HasWorldPose, "missing exterior projection");
        return pose;
    }

    private static long Stride(ArenaSimulation game) =>
        ArenaSimulation.PlayerSpeedMmPerTick * game.Progression.MoveSpeedBp / 10000;

    private static void CheckStride(Projection.Pose before, ArenaSimulation game)
    {
        var after = Pose(game);
        long dx = after.WorldXmm - before.WorldXmm, dz = after.WorldZmm - before.WorldZmm;
        long limit = Stride(game);
        Require(checked(dx * dx + dz * dz) <= limit * limit, $"discontinuous horizontal step ({dx}, {dz})");
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Pilgrim replay: " + message);
    }
}
