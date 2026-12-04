using System;
using System.IO;
using AreArpg.Core;

internal static class WildwoodFightTests
{
    public static void Run(Action<bool, string> require)
    {
        byte[] heights = File.ReadAllBytes("Assets/Resources/ARE/ResourceLand/Wildwood.bytes");
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "wildwood-night-real-village");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "wildwood-night-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        var tick = village.CurrentTick;
        var land = new ResourceLandExpedition(heights);
        require(land.TryBind(village), "wildwood-night-actual-gate");
        string quiet = progress.SaveString();
        require(land.StepEncounters(true, true) == WildwoodCombatEvent.None && progress.SaveString() == quiet &&
            !progress.TryGetSection("wildwood-watch.v1", out _), "wildwood-night-shelter-legacy-save");
        for (int i = 0; i < 27; i++) land.Step(0, 10000, 10000);
        for (int i = 0; i < 35; i++) land.Step(10000, 0, 10000);
        require(land.Xmm == land.EncounterAt(0).HomeX && land.Zmm == land.EncounterAt(0).HomeZ &&
            land.ActiveEncounterIndex == 0 && !land.TryReturn(), "wildwood-night-authored-branch-aggro-no-home-warp");
        for (int i = 0; i < 40 && land.EncounterWindup != 2; i++) land.StepEncounters(false, false);
        int healthy = land.ExpeditionHealth;
        long rollStartX = land.Xmm, rollStartZ = land.Zmm;
        require(land.EncounterWindup == 2 && (land.StepEncounters(false, true) & WildwoodCombatEvent.Dodge) != 0,
            "wildwood-night-dodge-before-impact");
        var rollSave = progress.SaveString();
        require(CharacterProgression.TryLoad(rollSave, out var rollCopy) && rollCopy.SaveString() == rollSave, "wildwood-night-committed-roll-checkpoint");
        var rollingVillage = new ArenaSimulation(9863, rollCopy);
        var rollingCopy = new ResourceLandExpedition(heights);
        require(rollingCopy.TryBind(rollingVillage), "wildwood-night-committed-roll-rebind");
        for (int i = 0; i < CombatV2Rules.Dodge.Total; i++)
        {
            var actual = land.StepEncounters(false, false);
            require(rollingCopy.StepEncounters(false, false) == actual && rollingCopy.Xmm == land.Xmm && rollingCopy.Zmm == land.Zmm,
                "wildwood-night-committed-roll-replay-matches-position");
        }
        long rolledX = land.Xmm - rollStartX, rolledZ = land.Zmm - rollStartZ;
        require(rolledX * rolledX + rolledZ * rolledZ >= 700L * 700, "wildwood-night-roll-traverses-authored-ground");
        require(land.ExpeditionHealth == healthy, "wildwood-night-real-dodge-evades-windup");
        for (int i = 0; i < 40 && land.ExpeditionHealth == healthy; i++) land.StepEncounters(false, false);
        require(land.ExpeditionHealth < healthy && village.PlayerHealth == village.MaxPlayerHealth && village.CurrentTick == tick,
            "wildwood-night-actual-counterattack-village-parked");
        var startXP = progress.TotalExperience; var coins = progress.Social.Coins; var food = progress.Social.Provisions;
        var kills = progress.LifetimeKills;
        int hp = land.EncounterHealth(0);
        for (int i = 0; i < 16 && land.EncounterHealth(0) == hp; i++) land.StepEncounters(true, false);
        require(land.EncounterHealth(0) > 0 && land.EncounterHealth(0) < hp, "wildwood-night-real-weapon-hits");
        string during = progress.SaveString();
        require(CharacterProgression.TryLoad(during, out var copy) && copy.SaveString() == during,
            "wildwood-night-wound-telegraph-rng-restore");
        var twinVillage = new ArenaSimulation(9863, copy);
        var twin = new ResourceLandExpedition(heights);
        require(twin.TryBind(twinVillage) && twin.EncounterHealth(0) == land.EncounterHealth(0), "wildwood-night-rebind-partial-hp");
        for (int i = 0; i < 60 && land.ActiveEncounterIndex >= 0; i++)
        {
            var real = land.StepEncounters(true, false);
            require(twin.StepEncounters(true, false) == real && land.ExpeditionHealth == twin.ExpeditionHealth &&
                land.EncounterHealth(0) == twin.EncounterHealth(0), "wildwood-night-reload-same-next-hit");
        }
        var first = land.EncounterAt(0);
        require(land.EncounterHealth(0) == 0 && land.ActiveEncounterIndex == -1 && progress.LifetimeKills == kills + 1 &&
            progress.TotalExperience == startXP + first.Experience && progress.Social.Coins == coins + first.Coins &&
            progress.Social.Provisions == food + first.Rations && progress.SaveString() == copy.SaveString(),
            "wildwood-night-one-death-one-ledger-credit-replay");
        string after = progress.SaveString();
        for (int i = 0; i < 20; i++) land.StepEncounters(true, true);
        require(progress.SaveString() == after && CharacterProgression.TryLoad(after, out var looted) &&
            looted.SaveString() == after, "wildwood-night-cleared-save-no-repeat-drops");
        for (int i = 0; i < 35; i++) land.Step(-10000, 0, 10000);
        for (int i = 0; i < 27; i++) land.Step(0, -10000, 10000);
        int remaining = land.ExpeditionHealth;
        require(land.TryReturn() && !land.TryReturn() && village.PlayerHealth == remaining && village.CurrentTick == tick &&
            village.ActiveResourceLand == null && !string.IsNullOrEmpty(progress.SaveString()) &&
            !progress.TryGetSection("wildwood-watch.v1", out _), "wildwood-night-physical-return-clears-only-outing");
        var repeat = new ResourceLandExpedition(heights);
        require(repeat.TryBind(village) && repeat.EncounterHealth(0) == first.MaxHealth && repeat.ExpeditionHealth == remaining &&
            progress.Social.Coins == coins + first.Coins, "wildwood-night-farm-renews-only-after-real-return");
        for (int i = 0; i < 27; i++) repeat.Step(0, 10000, 10000);
        for (int i = 0; i < 35; i++) repeat.Step(10000, 0, 10000);
        for (int i = 0; i < 25 && repeat.EncounterHealth(0) == first.MaxHealth; i++) repeat.StepEncounters(true, false);
        int wounded = repeat.EncounterHealth(0);
        for (int i = 0; i < 18; i++) repeat.Step(-10000, 0, 10000);
        require(repeat.ActiveEncounterIndex == -1 && repeat.EncounterHealth(0) == wounded && !repeat.TryReturn(),
            "wildwood-night-break-leash-retains-wound-and-no-free-return");
        for (int i = 0; i < 18; i++) repeat.Step(10000, 0, 10000);
        for (int i = 0; i < 500 && !repeat.AtReturn; i++) repeat.StepEncounters(false, false);
        require(repeat.AtReturn && repeat.ActiveEncounterIndex == -1 && repeat.ExpeditionHealth == village.MaxPlayerHealth / 2 &&
            repeat.EncounterHealth(0) == wounded && progress.Social.Coins == coins + first.Coins,
            "wildwood-night-defeat-returns-to-safe-trail-no-refarm");
        string beforeDetach = progress.SaveString();
        require(repeat.SuspendForSceneReload(village) && !repeat.SuspendForSceneReload(village) && village.ActiveResourceLand == null &&
            progress.SaveString() == beforeDetach, "wildwood-night-streaming-detach-keeps-progress-and-rewards");
        repeat = new ResourceLandExpedition(heights);
        require(repeat.TryBind(village) && repeat.ExpeditionHealth == village.MaxPlayerHealth / 2 && repeat.EncounterHealth(0) == wounded,
            "wildwood-night-rebind-keeps-wounded-guard");
        require(repeat.TryReturn(), "wildwood-night-recovered-hero-may-go-home");
        // The real quest route to the mansion tests the full forest in Unity. Here enter its sourced side-room checkpoint and prove the combat branch.
        progress.ResourceLandRoute = new ResourceLandRouteState(true, 463959, 580016, village.ResourceLandWorldSeed,
            village.CurrentTick, (int)village.PlayerXmm, (int)village.PlayerZmm);
        var mansion = new ResourceLandExpedition(heights);
        require(mansion.TryBind(village) && mansion.StepEncounters(false, false) == WildwoodCombatEvent.None,
            "wildwood-night-mansion-room-junction-safe");
        for (int i = 0; i < 7; i++) mansion.Step(9781, -2079, 10000);
        for (int i = 0; i < 3; i++) mansion.Step(-2126, -9771, 10000);
        require(mansion.ActiveEncounterIndex == 5 && mansion.InMansion && !mansion.TrySetMansion(false) && !mansion.TryReturn(),
            "wildwood-night-side-room-inhabitant-is-in-its-physical-room");
        for (int i = 0; i < 120 && mansion.EncounterHealth(5) > 0; i++) mansion.StepEncounters(true, false);
        require(mansion.EncounterHealth(5) == 0 && progress.Social.Coins == coins + first.Coins + mansion.EncounterAt(5).Coins,
            "wildwood-night-mansion-guard-actual-reward");
    }
}
