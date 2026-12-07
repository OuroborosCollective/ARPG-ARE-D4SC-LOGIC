using System;
using System.IO;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;

/// <summary>Owner 7.12. (Option A): after death and restart a following hunter appears beside the player in every area.</summary>
internal static class CompanionRestartTests
{
    static ForgedWorldMap Read(string asset) => ForgedWorldMap.FromBytes(File.ReadAllBytes("Assets/Resources/ARE/" + asset + ".bytes"));

    static bool Load(string saved, JourneyMapCatalog maps, out CharacterProgression p) =>
        maps == null ? CharacterProgression.TryLoad(saved, out p) : CharacterProgression.TryLoad(saved, maps, out p);

    // Walk away through real ticks (sliding along obstacles) and let the hunter catch up.
    static void Away(ArenaSimulation game, int sx, int sz)
    {
        for (int i = 0; i < 160; i++) { game.SetMoveInput(sx * 10000, sz * 10000); game.Step(); }
        for (int i = 0; i < 40; i++) { game.SetMoveInput(0, 0); game.Step(); }
    }

    static void Die(ArenaSimulation game)
    {
        for (int i = 0; i < 2000 && !game.GameOver; i++) { game.ApplyEnvironmentalDamage(1000); game.Step(); }
        if (!game.GameOver) throw new InvalidDataException("restart fixture: player did not fall");
    }

    // Same calls and order as ArenaRuntime.Restart: restart flags, verified checkpoint, new run, then the companion.
    static ArenaSimulation Restart(Action<bool, string> check, ArenaSimulation game, JourneyMapCatalog maps, string tag, out bool rejoined)
    {
        if (game.InJourney) game.RestartJourneyPlayer();
        else
        {
            game.RestartBorderlandPlayer(); game.Progression.Road.RestartPlayer(); game.Progression.Investigation.RestartPlayer();
            game.Progression.Woodland.RestartPlayer(); game.PrepareVillagePlayerRestart();
        }
        string restart = game.Progression.SaveString();
        check(Load(restart, maps, out var verified) && verified.SaveString() == restart, "companion-restart-checkpoint-roundtrips-" + tag);
        var next = new ArenaSimulation(71, game.Progression, game.CryptDepth, LootCatalog.Version1, maps);
        rejoined = next.RejoinCompanionAfterRestart();
        return next;
    }

    static void Beside(Action<bool, string> check, ArenaSimulation next, JourneyMapCatalog maps, string tag)
    {
        var c = next.Progression.Companion;
        long dx = c.Xmm - next.PlayerXmm, dz = c.Zmm - next.PlayerZmm;
        check(next.CompanionPresent && c.Status == CompanionStatus.Following && !next.GameOver &&
            dx * dx + dz * dz <= 1200L * 1200L && c.PreviousXmm == c.Xmm && c.PreviousZmm == c.Zmm && next.CanStand(c.Xmm, c.Zmm),
            "companion-restart-beside-player-" + tag);
        string saved = next.Progression.SaveString();
        bool ok = Load(saved, maps, out var loaded);
        check(ok && loaded.SaveString() == saved && loaded.Companion.Xmm == c.Xmm && loaded.Companion.Zmm == c.Zmm, "companion-restart-save-roundtrip-" + tag);
        if (!ok) return;
        var cold = new ArenaSimulation(71, loaded, next.CryptDepth, LootCatalog.Version1, maps);
        check(cold.CompanionPresent && cold.PlayerXmm == next.PlayerXmm && cold.PlayerZmm == next.PlayerZmm &&
            cold.Progression.Companion.Xmm == c.Xmm && cold.Progression.Companion.Zmm == c.Zmm, "companion-restart-cold-load-keeps-place-" + tag);
        for (int t = 0; t < 20; t++) { next.SetMoveInput(0, 0); cold.SetMoveInput(0, 0); next.Step(); cold.Step(); }
        check(next.Progression.Companion.Xmm == cold.Progression.Companion.Xmm && next.Progression.Companion.Zmm == cold.Progression.Companion.Zmm,
            "companion-restart-replay-after-cold-load-" + tag);
    }

    static ArenaSimulation RoadParty(JourneyMapCatalog maps)
    {
        var rescue = CompanionForgeTests.RescueFixture();
        if (!rescue.RecruitHunter().Accepted) throw new InvalidDataException("road fixture recruit failed");
        if (!Load(rescue.Progression.SaveString(), maps, out var p)) throw new InvalidDataException("road fixture reload failed");
        return new ArenaSimulation(73, p, BigInteger.One, LootCatalog.Version1, maps);
    }

    static ArenaSimulation StationParty(JourneyMapCatalog maps)
    {
        var p = CompanionForgeTests.RescueFixture().Progression;
        var rescue = new ArenaSimulation(73, p, 1, LootCatalog.Version1);
        HunterEncounterTests.Move(rescue, HunterEncounter.HunterX, HunterEncounter.HunterZ);
        if (!rescue.RecruitHunter().Accepted) throw new InvalidDataException("station fixture recruit failed");
        for (int i = p.HungerStage; i < 4; i++) p.DiscoverHungerClue();
        p.ChooseHungerSupply(HungerChoice.Protect);
        p.Investigation.Active = true; p.Investigation.Clues = 7; p.Investigation.Approach = SealApproach.Investigated; p.Investigation.TraceFound = true; p.Investigation.Reported = true;
        p.Rattler.Active = true; p.Rattler.Creature.Health = 0; p.Rattler.Creature.LootGranted = true; p.Rattler.BrandExamined = true; p.Rattler.Reported = true;
        p.Woodland.Accept(991); p.Woodland.Enter(); p.Woodland.ReachedAschenzoll = true; p.TravelHunger(10, false); p.Social.EnableForge();
        p.AddWeaponUpgrade(2000); // Prepared station fixture as in JourneyPilotTests; movement, death, restart and saves are real.
        if (!Load(p.SaveString(), maps, out var loaded)) throw new InvalidDataException("station fixture reload failed");
        return new ArenaSimulation(71, loaded, BigInteger.One, LootCatalog.Version1, maps);
    }

    public static void Run(Action<bool, string> check)
    {
        var road = Read("RegionalMaps/" + RegionNetwork.Aschenstrasse);
        var mill = Read("RegionalMaps/" + RegionNetwork.AlteMuehle);
        var maps = new JourneyMapCatalog(new BorderlandMaps(road, mill), new[] { Read("JourneyMaps/Wald_v1_731904") });

        foreach (var variant in new[] { ("road", (JourneyMapCatalog)null), ("road-regional", maps), ("station", null), ("station-maps", maps) })
        {
            string tag = variant.Item1; var m = variant.Item2;
            bool station = tag.StartsWith("station", StringComparison.Ordinal);
            var game = station ? StationParty(m) : RoadParty(m);
            check(game.CompanionPresent && game.Progression.Companion.Status == CompanionStatus.Following && (game.InAschenzoll == station),
                "companion-restart-fixture-" + tag);
            Away(game, 0, 1);
            string before = game.Progression.SaveString();
            check(Load(before, m, out var old) && old.SaveString() == before, "companion-restart-pre-death-save-byte-identical-" + tag);
            Die(game);
            var hunter = game.Progression.Companion;
            long hx = hunter.Xmm, hz = hunter.Zmm;
            var next = Restart(check, game, m, tag, out bool rejoined);
            long far = (hx - next.PlayerXmm) * (hx - next.PlayerXmm) + (hz - next.PlayerZmm) * (hz - next.PlayerZmm);
            check(far > 10000L * 10000L && rejoined, "companion-restart-hunter-was-far-and-rejoins-" + tag);
            Beside(check, next, m, tag);
            check(!next.RejoinCompanionAfterRestart(), "companion-restart-rejoin-is-idempotent-" + tag);
        }

        // Controls: a waiting (dismissed) hunter keeps its place; without a companion nothing changes.
        {
            var game = StationParty(null);
            Away(game, 0, 1);
            var c = game.Progression.Companion;
            HunterEncounterTests.Move(game, c.Xmm, c.Zmm - 1500, 100);
            check(game.DismissCompanion().Accepted && c.Status == CompanionStatus.Waiting, "companion-restart-control-dismissed");
            long wx = c.Xmm, wz = c.Zmm;
            Die(game);
            var next = Restart(check, game, null, "waiting", out bool rejoined);
            check(!rejoined && next.Progression.Companion.Xmm == wx && next.Progression.Companion.Zmm == wz &&
                next.Progression.Companion.Status == CompanionStatus.Waiting, "companion-restart-waiting-hunter-keeps-place");
            var solo = AschenzollTests.Station();
            Away(solo, 0, 1);
            Die(solo);
            var alone = Restart(check, solo, null, "solo", out bool soloRejoined);
            check(!soloRejoined && !alone.CompanionPresent && alone.PlayerXmm == 0 && alone.PlayerZmm == -15000, "companion-restart-solo-unchanged");
        }
    }
}
