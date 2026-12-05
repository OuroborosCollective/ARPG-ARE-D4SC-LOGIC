using System;
using System.IO;
using System.Linq;
using System.Reflection;

// Runs against the real CoreVerification assembly and the pinned private Wildwood layout.
internal static class ClockProbe
{
    static int Main()
    {
        var core = Assembly.LoadFrom(Path.GetFullPath("Tests/CoreVerification/bin/Release/net8.0/CoreVerification.dll"));
        var actor = core.GetType("AreArpg.Core.CharacterProgression", true);
        var simulation = core.GetType("AreArpg.Core.ArenaSimulation", true);
        var expedition = core.GetType("AreArpg.Core.ResourceLandExpedition", true);
        var profile = actor.GetMethod("CreateEntryProfile").Invoke(null, null);
        bool inVillage = (bool)actor.GetMethod("EnterVillage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(profile, null);
        if (!inVillage) throw new Exception("Fixture could not enter village");
        dynamic game = Activator.CreateInstance(simulation, new object[] { 9863UL, profile });
        game.CompleteArrivalScene();
        game.SetMoveInput(10000L, 0L);
        for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
        game.SetMoveInput(0L, 10000L);
        for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
        game.SetMoveInput(0L, 0L);
        byte[] bytes = File.ReadAllBytes("Assets/Resources/ARE/ResourceLand/Wildwood.bytes");
        dynamic land = Activator.CreateInstance(expedition, new object[] { bytes });
        if (!land.TryBind(game) || !land.TryMove(10000L, 0L, 10000L)) throw new Exception("The actual movement was rejected");
        ulong parked = game.CurrentTick;
        string save = game.Progression.SaveString();
        object[] args = { save, null };
        if (!(bool)actor.GetMethods().Single(m => m.Name == "TryLoad" && m.GetParameters().Length == 2).Invoke(null, args))
            throw new Exception("The actual save was rejected");
        dynamic reboot = Activator.CreateInstance(simulation, new object[] { 9863UL, args[1] });
        dynamic resumed = Activator.CreateInstance(expedition, new object[] { bytes });
        if (!resumed.TryBind(reboot)) throw new Exception("The actual resume was rejected");
        Console.WriteLine("parked_tick=" + parked + " resumed_tick=" + reboot.CurrentTick + " restored_x=" + resumed.Xmm +
            " restored_z=" + resumed.Zmm + " save_identical=" + (save == reboot.Progression.SaveString()));
        return parked > 0 && parked == reboot.CurrentTick && save == reboot.Progression.SaveString() ? 0 : 13;
    }
}
