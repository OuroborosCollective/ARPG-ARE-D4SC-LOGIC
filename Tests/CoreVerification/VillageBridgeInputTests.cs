using System;
using AreArpg.Core;

internal static class VillageBridgeInputTests
{
    public static void Run(Action<bool, string> require)
    {
        ArenaSimulation Approach(string label)
        {
            var profile = CharacterProgression.CreateEntryProfile();
            require(profile.EnterVillage(), label + "-village");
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
