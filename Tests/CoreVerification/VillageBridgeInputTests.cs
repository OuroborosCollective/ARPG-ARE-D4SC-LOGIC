using System;
using AreArpg.Core;

internal static class VillageBridgeInputTests
{
    public static void Run(Action<bool, string> require)
    {
        foreach (var (x, z, west) in new[] {
            (-190, 95, true), (-196, -60, true), (-160, 120, true), (-200, 0, true),
            (-159, 120, false), (-199, 0, false), (-200, 200, false), (-100, 300, false),
            (0, 0, false), (0, -10000, false), (200, 0, false) })
        {
            require(OpenWorldPilotBridge.WantsWildwoodReturn(x, z) == west &&
                west == OpenWorldPilotBridge.WantsDeparture(-x, z), "wildwood-west-878-" + x + "-" + z);
        }
        foreach (int bp in new[] { 10000, 9800, 8600, 9000 })
        {
            long pace = ArenaSimulation.PlayerSpeedMmPerTick * bp / 10000;
            foreach (var (x, z) in new[] { (-196, 60), (-200, 20), (60, 196), (20, -200), (160, 120) })
            {
                var step = ResourceLandExpedition.MoveDelta(x, z, bp, true);
                long length2 = step.X * step.X + step.Z * step.Z;
                require(length2 <= pace * pace && length2 >= (pace - 2) * (pace - 2) &&
                    step.X * x > 0 && step.Z * z > 0, "wildwood-walk-878-" + bp + "-" + x + "-" + z);
            }
            require(ResourceLandExpedition.MoveDelta(-10000, 0, bp, true) == (-pace, 0L) &&
                ResourceLandExpedition.MoveDelta(-159, 120, bp, true) == (0L, 0L), "wildwood-axis-878-" + bp);
        }
        require(ResourceLandExpedition.MoveDelta(-196, 60, 10000, false) == (-595L, 182L),
            "wildwood-878-combat-steering-unchanged");

        ArenaSimulation Approach(string label, bool combatV2 = false)
        {
            var profile = CharacterProgression.CreateEntryProfile();
            require(profile.EnterVillage(), label + "-village");
            if (combatV2) profile.UseCombatV2();
            profile.Social.EnableForge();
            var game = new ArenaSimulation(9863, profile);
            require(game.CompleteArrivalScene(), label + "-arrival");
            game.SetMoveInput(10000, 0);
            for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
            game.SetMoveInput(0, 10000);
            for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
            game.SetMoveInput(0, 0);
            game.Step();
            require(ResourceLandExpedition.CanDepart(game), label + "-ready");
            return game;
        }

        foreach (var (x, z, enters) in new[] {
            (190, 95, true), (196, -60, true), (160, 120, true), (199, 21, true),
            (200, 0, true), (10000, 0, true), (159, 120, false), (200, 200, false),
            (100, 300, false), (0, 0, false), (-10000, 0, false) })
        {
            string label = "bridge-input-878-east-" + x + "-" + z;
            var game = Approach(label);
            long ax = game.PlayerXmm, az = game.PlayerZmm;
            game.SetMoveInput(x, z);
            game.Step();
            long dx = game.PlayerXmm - ax, dz = game.PlayerZmm - az;
            long limit = ArenaSimulation.PlayerSpeedMmPerTick;
            require(dx * dx + dz * dz <= limit * limit, label + "-stride");
            require(OpenWorldPilotBridge.WantsDeparture(x, z) == enters, label + "-intent");
            if (!enters) continue;
            require(dx > 0 && ResourceLandExpedition.CanDepart(game) && OpenWorldPilotBridge.TryBeginDeparture(game),
                label + "-eligible-walk");
        }

        // Only the authored bytes can exercise the real floor, collision and slide checks.
        const string wildwood = "Assets/Resources/ARE/ResourceLand/Wildwood.bytes";
        if (System.IO.File.Exists(wildwood))
        {
            byte[] bytes = System.IO.File.ReadAllBytes(wildwood);
            foreach (int bp in new[] { 10000, 9800, 8600, 9000 })
            foreach (var (x, z) in new[] { (196, 60), (200, 20) })
            {
                var land = new ResourceLandExpedition(bytes, true);
                long pace = ArenaSimulation.PlayerSpeedMmPerTick * bp / 10000;
                bool moved = land.TryMove(x, z, bp);
                long dx = land.Xmm - land.ReturnXmm, dz = land.Zmm - land.ReturnZmm;
                require(moved && dx > 0 && dz > 0 && dx * dx + dz * dz <= pace * pace,
                    "wildwood-floor-878-" + bp + "-" + x);
            }
        }

        // The bridge joins two walking surfaces that both use the carried
        // equipment. A full stick must not discard that pace at either end.
        foreach (bool combatV2 in new[] { false, true })
        foreach (bool shield in new[] { false, true })
        {
            string label = "bridge-gear-878-" + (combatV2 ? "v2" : "legacy") + (shield ? "-shield" : "-sword");
            var game = Approach(label, combatV2);
            var p = game.Progression;
            p.Equipment.Enable(p);
            var weapon = WeaponMasteryTests.Give(p, WeaponFamily.Sword, false);
            require(game.TryEquipWeapon(weapon.KillOrdinal), label + "-weapon");
            if (shield)
                require(game.TryEquipWeapon(WeaponMasteryTests.Give(p, WeaponFamily.Shield).KillOrdinal),
                    label + "-equip-shield");
            long pace = ArenaSimulation.PlayerSpeedMmPerTick * p.MoveSpeedBp / 10000;
            require(pace > 0 && pace < ArenaSimulation.PlayerSpeedMmPerTick, label + "-pace");

            long x = game.PlayerXmm, z = game.PlayerZmm;
            game.SetMoveInput(196, 60);
            game.Step();
            long dx = game.PlayerXmm - x, dz = game.PlayerZmm - z;
            require(dx > 0 && dz > 0 && dx * dx + dz * dz <= pace * pace, label + "-approach");
            require(OpenWorldPilotBridge.TryBeginDeparture(game), label + "-begin");
            ulong tick = game.CurrentTick;
            game.SetMoveInput(10000, 0);
            for (int i = 0; i < 4; i++) CheckStep(game, 1, label + "-out-" + i);

            game.SetMoveInput(0, 0);
            string deckSave = game.SaveHealthCheckpoint();
            require(CharacterProgression.TryLoad(deckSave, out var loaded) && loaded.SaveString() == deckSave,
                label + "-checkpoint");
            var cold = new ArenaSimulation(9863, loaded);
            require(OpenWorldPilotBridge.TryRestore(cold) && loaded.MoveSpeedBp == p.MoveSpeedBp, label + "-resume");
            cold.SetMoveInput(-10000, 0);
            game.SetMoveInput(-10000, 0);
            for (int i = 0; i < 5 && loaded.OpenWorldPilotTransit.Value.DistanceMm > 0; i++)
            {
                CheckStep(cold, -1, label + "-back-" + i);
                game.Step();
                require(loaded.OpenWorldPilotTransit.Value.DistanceMm == p.OpenWorldPilotTransit.Value.DistanceMm &&
                    cold.CurrentTick == tick && game.CurrentTick == tick, label + "-replay-" + i);
            }
            require(OpenWorldPilotBridge.TryFinishAtVillage(cold) && OpenWorldPilotBridge.TryFinishAtVillage(game) &&
                cold.PlayerXmm == game.PlayerXmm && cold.PlayerZmm == game.PlayerZmm, label + "-return");

            void CheckStep(ArenaSimulation world, int sign, string step)
            {
                var a = world.Progression.OpenWorldPilotTransit.Value;
                world.Step();
                var b = world.Progression.OpenWorldPilotTransit.Value;
                long budget = sign > 0 ? pace : Math.Min(pace, a.DistanceMm);
                long travelled = sign * (b.DistanceMm - a.DistanceMm);
                long east = b.Xmm - a.Xmm, north = b.Zmm - a.Zmm;
                // The integer projection may trim one millimetre to fit the deck slope.
                require(travelled > 0 && travelled >= budget - 1 && travelled <= budget &&
                    east * east + north * north <= pace * pace, step);
            }
        }

        var source = Approach("bridge-input-878-source");
        require(OpenWorldPilotBridge.TryBeginDeparture(source), "bridge-input-878-begin");
        source.SetMoveInput(10000, 0);
        for (int i = 0; i < 5; i++) source.Step();
        source.SetMoveInput(0, 0);
        string checkpoint = source.Progression.SaveString();
        foreach (var (x, z, leaves) in new[] {
            (-190, 95, true), (-200, 0, true), (-100, 300, true), (-160, 120, true),
            (-200, 9997, true), (-199, 10000, false), (-159, 120, false), (0, 0, false), (10000, 0, false) })
        {
            string label = "bridge-input-878-west-" + x + "-" + z;
            require(CharacterProgression.TryLoad(checkpoint, out var loaded) && loaded.SaveString() == checkpoint,
                label + "-checkpoint");
            var game = new ArenaSimulation(9863, loaded);
            require(OpenWorldPilotBridge.TryRestore(game) && loaded.OpenWorldPilotTransit.Value.DistanceMm > 0,
                label + "-resume");
            require(OpenWorldPilotBridge.WantsRetreat(x, z) == leaves, label + "-intent");
            bool finished = false;
            game.SetMoveInput(x, z);
            for (int i = 0; i < 320 && !finished; i++)
            {
                game.Step();
                if (loaded.OpenWorldPilotTransit.Value.DistanceMm == 0 && OpenWorldPilotBridge.WantsRetreat(x, z))
                    finished = OpenWorldPilotBridge.TryFinishAtVillage(game);
            }
            require(finished == leaves && loaded.OpenWorldPilotTransit.HasValue != leaves &&
                game.CurrentTick == source.CurrentTick && game.PlayerXmm == source.PlayerXmm &&
                game.PlayerZmm == source.PlayerZmm, label + "-landing");
        }
    }
}
