using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;

internal static class BorderlandVisitTests
{
    internal static void Run(Action<bool,string> check)
    {
        ForgedWorldMap Read(string asset) => ForgedWorldMap.FromBytes(File.ReadAllBytes("Assets/Resources/ARE/" + asset + ".bytes"));
        var road = Read("RegionalMaps/" + RegionNetwork.Aschenstrasse);
        var mill = Read("RegionalMaps/" + RegionNetwork.AlteMuehle);
        var maps = new JourneyMapCatalog(new BorderlandMaps(road, mill), new[] { Read("JourneyMaps/Wald_v1_731904") });
        MansionSectionInsideRegionalSave(check, maps);
        WildwoodLayoutRejectsForeignBytes(check);
        FollowingAndWaiting(check, maps);
        MillStreetReplay(check, maps);
        var start = HunterEncounterTests.Road();
        var old = start.Progression.SaveString();
        check(CharacterProgression.TryLoad(old, maps, out var profile) && profile.SaveString() == old, "regional-old-inner-byte-identical");
        if (!CharacterProgression.TryLoad(old, maps, out var woundedProfile)) throw new InvalidDataException();
        woundedProfile.UseCombatV2();
        var wounded = new ArenaSimulation(123, woundedProfile, BigInteger.One, LootCatalog.Version1, maps);
        HunterEncounterTests.Move(wounded, 0, -29000);
        wounded.ApplyEnvironmentalDamage(130);
        string exterior = wounded.SaveHealthCheckpoint();
        check(exterior.StartsWith("AC23|", StringComparison.Ordinal) && CharacterProgression.TryLoad(exterior, maps, out var exteriorProfile) &&
            !exteriorProfile.TryGetSection("combat.health", out _) &&
            new ArenaSimulation(123, exteriorProfile, BigInteger.One, LootCatalog.Version1, maps).PlayerHealth == wounded.PlayerHealth,
            "regional-first-wounded-exterior-save-has-one-health-owner");
        var game = new ArenaSimulation(123, profile, BigInteger.One, LootCatalog.Version1, maps);
        for (int act = 3; act <= 4; act++)
        {
            for (long z = -27000; z <= 27000; z += 1000)
                for (long x = -27000; x <= 27000; x += 1000)
                    if (game.CanStand(x,z) != ArenaSimulation.CanStandInHungerRegion(act,x,z))
                        throw new InvalidDataException("Historic walkability changed");
            check(!game.CanStand(-128000,0), "regional-map-edge-holds-player-radius-" + act);
            long lane = Enumerable.Range(-10, 21).Select(i => 2000L*i).First(x =>
                Enumerable.Range(0, 414).All(i => game.CanStand(x,-21000L-i*250L)));
            HunterEncounterTests.Move(game,lane,-21000);
            for (int z = -41000; z >= -121000; z -= 20000) HunterEncounterTests.Move(game,lane,z);
            check(game.PlayerZmm < -120000 && BorderlandMaps.HeightMm(game.RegionalMap,game.PlayerXmm,game.PlayerZmm) > 0,
                "regional-real-tick-travel-into-bake-" + act);
            var saved = game.Progression.SaveString();
            check(saved.StartsWith("AC23|1|") && CharacterProgression.TryLoad(saved, maps, out _) &&
                !CharacterProgression.TryLoad(saved, out _), "regional-resume-requires-its-bakes-" + act);
            check(CharacterProgression.TryLoad(saved, maps, out var restored) && restored.SaveString() == saved,
                "regional-byte-identical-after-cold-read-" + act);
            var resumed = new ArenaSimulation(123, restored, BigInteger.One, LootCatalog.Version1, maps);
            check(game.ComputeWorldHash() == resumed.ComputeWorldHash(), "regional-actual-world-hash-at-restore-" + act);
            for (int tick = 0; tick < 40; tick++)
            {
                game.SetMoveInput(0,10000); resumed.SetMoveInput(0,10000); game.Step(); resumed.Step();
                check(game.ComputeWorldHash() == resumed.ComputeWorldHash(), "regional-real-replay-" + act + "-" + tick);
            }
            var f = saved.Split('|'); f[2] = f[3];
            check(!CharacterProgression.TryLoad(Sign(f), maps, out _), "regional-valid-checksum-wrong-map-" + act);
            f = saved.Split('|'); var n = f[5].Split(','); n[2] = "128000"; f[5] = string.Join(",",n);
            check(!CharacterProgression.TryLoad(Sign(f), maps, out _), "regional-valid-checksum-invalid-outer-pose-" + act);
            for (long z = resumed.PlayerZmm + 15000; z < -21000; z += 15000) HunterEncounterTests.Move(resumed,lane,z);
            HunterEncounterTests.Move(resumed,lane,-21000); HunterEncounterTests.Move(resumed,0,-21000);
            if (act == 3)
            {
                HunterEncounterTests.Move(resumed,0,-2000);
                check(resumed.ActOnHunger(HungerAction.InspectTrail).Accepted, "regional-road-preserves-story-anchor");
                HunterEncounterTests.Move(resumed,0,24000);
                game = resumed.TryTraversePassage();
                check(game != null && game.Progression.EntryAct == 4, "regional-real-mill-entry-after-excursion");
            }
            else
            {
                HunterEncounterTests.Move(resumed,0,-24000);
                var roadReturn = resumed.TryTraversePassage();
                check(roadReturn != null && roadReturn.Progression.EntryAct == 3 &&
                    CharacterProgression.TryLoad(roadReturn.Progression.SaveString(), maps, out _), "regional-return-passage-reloads");
            }
        }
    }

    // #878. Use the existing road fixture, then real input, passage gates and cold reads.
    private static void MillStreetReplay(Action<bool, string> check, JourneyMapCatalog maps)
    {
        const ulong seed = 0xA11CE2026UL;
        var p = CharacterProgression.CreateEntryProfile();
        p.Social.EnableForge();
        p.UseCombatV2();
        p.DiscoverHungerClue();
        p.TravelHunger(3, false);
        var road = new ArenaSimulation(seed, p, BigInteger.One, LootCatalog.Version4, maps);
        check(ArenaSimulation.TickMs == 100, "mill-street-fixed-tick");

        void Walk(ArenaSimulation game, long x, long z)
        {
            for (int i = 0; i < 170; i++)
            {
                long dx = x - game.PlayerXmm, dz = z - game.PlayerZmm;
                long length = Math.Max(Math.Abs(dx), Math.Abs(dz));
                if (length <= 350) { game.SetMoveInput(0, 0); return; }
                game.SetMoveInput(dx * 10000 / length, dz * 10000 / length);
                game.Step();
            }
            throw new InvalidOperationException("Road walk blocked");
        }
        CharacterProgression Read(string raw)
        {
            if (!CharacterProgression.TryLoad(raw, maps, out var saved) || saved.SaveString() != raw)
                throw new InvalidDataException("Street save changed on read");
            return saved;
        }
        ArenaSimulation Resume(string raw)
        {
            var profile = Read(raw);
            var cold = new ArenaSimulation(profile.HealthCheckpointSeedOr(seed), profile, BigInteger.One, LootCatalog.Version4, maps);
            check(cold.ResumeHealthCheckpoint(), "mill-street-resume-health");
            return cold;
        }
        ArenaSimulation Cross(ArenaSimulation source, int direction, int destination)
        {
            const long lane = 1200;
            Walk(source, direction * lane, direction * 20000);
            for (int i = 0; i < 12 && !source.AtAnyPassage; i++)
            {
                source.SetMoveInput(0, 10000 * direction);
                source.Step();
            }
            source.SetMoveInput(0, 0);
            string original = source.Progression.SaveString();
            var next = source.TryTraversePassage();
            check(next != null && !next.AtAnyPassage && next.Progression.EntryAct == destination &&
                original == source.Progression.SaveString(), "mill-street-preserve-source-" + destination);
            long offset = direction * OpenWorldPilotProjection.StreetSpacingMm;
            check(Math.Abs(source.PlayerXmm) >= 800 && source.PlayerXmm == next.PlayerXmm &&
                source.PlayerZmm == next.PlayerZmm + offset && source.PrevPlayerXmm == next.PrevPlayerXmm &&
                source.PrevPlayerZmm == next.PrevPlayerZmm + offset, "mill-street-both-samples-" + destination);
            var before = OpenWorldPilotProjection.Capture(source);
            var after = OpenWorldPilotProjection.Capture(next);
            check(before.HasWorldPose && after.HasWorldPose && before.WorldXmm == after.WorldXmm &&
                before.WorldZmm == after.WorldZmm, "mill-street-world-pose-" + destination);
            string raw = next.SaveHealthCheckpoint();
            var cold = Resume(raw);
            check(cold.ComputeWorldHash() == next.ComputeWorldHash(), "mill-street-cold-arrival-" + destination);
            return cold;
        }

        Walk(road, ArenaSimulation.AshRoadBandageXmm, ArenaSimulation.AshRoadBandageZmm);
        check(road.ActOnHunger(HungerAction.InspectTrail).Accepted, "mill-street-real-trail");
        var mill = Cross(road, 1, 4);
        var old = Read(mill.SaveHealthCheckpoint());
        check(old.TryGetSection("street.step", out var previous), "mill-street-sample-present");
        mill.SetMoveInput(10000, 0);
        mill.Step();
        string moved = mill.SaveHealthCheckpoint();
        var active = Resume(moved);
        check(active.ComputeWorldHash() == mill.ComputeWorldHash(), "mill-street-cold-motion");
        // Explicit downgrade fixture: a reader unaware of the extension retained
        // the earlier value while the rest of the archive advanced one real tick.
        var priorReader = Read(moved);
        priorReader.SetSection("street.step", previous);
        var resumed = Resume(priorReader.SaveString());
        check(!resumed.Progression.TryGetSection("street.step", out _) &&
            resumed.Progression.Social.Forge.ProcessedTicks == mill.Progression.Social.Forge.ProcessedTicks &&
            resumed.PlayerHealth == mill.PlayerHealth && resumed.Progression.HungerStage == 2,
            "mill-street-expire-only-older-extension");
        var bad = Read(moved);
        bad.SetSection("street.step", "18446744073709551616:" + previous);
        check(!CharacterProgression.TryLoad(bad.SaveString(), maps, out _), "mill-street-reject-malformed-counter");
        var returned = Cross(active, -1, 3);
        check(returned.Progression.Road.Started && returned.Progression.HungerStage == 2, "mill-street-hunter-preserved");
    }

    private static void MansionSectionInsideRegionalSave(Action<bool, string> check, JourneyMapCatalog maps)
    {
        var village = CharacterProgression.CreateEntryProfile();
        check(village.EnterVillage(), "regional-mansion-village");
        village.BorderlandUsed = true;
        string parked = village.SaveString();
        var route = new ResourceLandRouteState(true, 481814, 560251, 73, 69, 20000, 0);
        village.ResourceLandRoute = route;
        string active = village.SaveString();
        check(active.StartsWith("AC23|", StringComparison.Ordinal) &&
            CharacterProgression.TryLoad(active, maps, out var resumed) &&
            resumed.ResourceLandRoute.HasValue && resumed.ResourceLandRoute.Value.Token() == route.Token() &&
            resumed.SaveString() == active, "regional-mansion-route-survives-the-ac23-envelope");
        // An old Wildwood point inside the now solid house resumes at the approach only after the envelope's own check.
        village.ResourceLandRoute = new ResourceLandRouteState(false, 481814, 560251, 73, 69, 20000, 0);
        string approach = village.SaveString();
        village.ResourceLandRoute = new ResourceLandRouteState(false, 459013, 574734, 73, 69, 20000, 0);
        string oldInHouse = village.SaveString();
        check(oldInHouse.StartsWith("AC23|", StringComparison.Ordinal) &&
            CharacterProgression.TryLoad(oldInHouse, maps, out var moved) && moved.ResourceLandRoute.HasValue &&
            moved.ResourceLandRoute.Value.Xmm == 481814 && moved.ResourceLandRoute.Value.Zmm == 560251 &&
            moved.SaveString() == approach, "regional-mansion-old-wildwood-route-in-house-resumes-at-approach");
        village.ResourceLandRoute = null;
        check(village.SaveString() == parked, "regional-mansion-return-preserves-the-ac23-checkpoint");
    }

    /// <summary>
    /// The Wildwood layout checks its bytes against the pinned hash first, so every foreign, damaged or empty file is
    /// refused with InvalidDataException. The Unity entry path has to treat exactly that type as a refused input.
    /// </summary>
    private static void WildwoodLayoutRejectsForeignBytes(Action<bool, string> check)
    {
        foreach (var sample in new[] { ("empty", new byte[0]), ("foreign", Encoding.ASCII.GetBytes("not a Wildwood layout")), ("zeroed", new byte[4096]) })
        {
            string thrown = "none";
            try { new ResourceLandExpedition(sample.Item2); }
            catch (InvalidDataException) { thrown = "InvalidDataException"; }
            catch (Exception other) { thrown = other.GetType().Name; }
            check(thrown == "InvalidDataException", "regional-mansion-layout-refuses-" + sample.Item1 + "-bytes-as-invalid-data");
        }
        bool nullRefused = false;
        try { new ResourceLandExpedition(null); } catch (ArgumentNullException) { nullRefused = true; }
        check(nullRefused, "regional-mansion-layout-refuses-missing-bytes");
    }

    private static void FollowingAndWaiting(Action<bool, string> check, JourneyMapCatalog maps)
    {
        var fixture = CompanionForgeTests.RescueFixture();
        check(fixture.RecruitHunter().Accepted, "regional-recruit-through-hunter-interaction");
        fixture.Progression.UseCombatV2();
        check(CharacterProgression.TryLoad(fixture.Progression.SaveString(), maps, out var p), "regional-old-hunter-loads");
        var game = new ArenaSimulation(73, p, BigInteger.One, LootCatalog.Version1, maps);
        HunterEncounterTests.Move(game,0,-21000);
        long lane = Enumerable.Range(-10, 21).Select(i => 2000L*i).First(x =>
            Enumerable.Range(0, 378).All(i => game.CanStand(x,-21000L-i*250L)));
        HunterEncounterTests.Move(game,lane,-21000);
        for (int z = -41000; z >= -101000; z -= 20000) HunterEncounterTests.Move(game,lane,z);
        var c = p.Companion;
        for (int i = 0; i < 500 && Math.Abs(c.Zmm-game.PlayerZmm) > 2600; i++) game.Step();
        check(c.Zmm < -90000, "regional-hunter-follows-outside-historical-reader-range");
        check(game.StartDodge(10000,0), "regional-save-during-actual-dodge");
        game.Step();
        var save = p.SaveString();
        check(CharacterProgression.TryLoad(save, maps, out var following), "regional-follower-loads");
        var loaded = new ArenaSimulation(73, following, BigInteger.One, LootCatalog.Version1, maps);
        check(loaded.ActionKind == CombatActionKind.None && loaded.PlayerHealth == game.PlayerHealth &&
            loaded.Progression.Road.Bear.Health == game.Progression.Road.Bear.Health &&
            loaded.Progression.Companion.Health == c.Health && loaded.Progression.Companion.Xmm == c.Xmm &&
            loaded.Progression.Companion.Zmm == c.Zmm && loaded.CompanionPresent, "regional-reload-restores-life-and-companion-without-action");
        for (int i = 0; i < 120 && !loaded.DismissCompanion().Accepted; i++) loaded.Step();
        check(loaded.Progression.Companion.Status == CompanionStatus.Waiting, "regional-hunter-can-wait-in-outer-map");
        for (long z = loaded.PlayerZmm + 15000; z < -21000; z += 15000) HunterEncounterTests.Move(loaded,lane,z);
        HunterEncounterTests.Move(loaded,lane,-21000); HunterEncounterTests.Move(loaded,0,-21000);
        HunterEncounterTests.Move(loaded,0,ArenaSimulation.ReturnPassageZmm);
        var village = loaded.TryTraversePassage();
        check(village != null && village.IsVillage && CharacterProgression.TryLoad(village.Progression.SaveString(), maps, out var offsite) &&
            offsite.Companion.Area == 3 && offsite.Companion.Zmm < -90000 && offsite.Companion.Status == CompanionStatus.Waiting,
            "regional-waiting-hunter-survives-offsite-village-load");
    }

    private static string Sign(string[] fields)
    {
        string body = string.Join("|", fields.Take(fields.Length-1));
        ulong hash = 14695981039346656037UL;
        unchecked { foreach (var value in Encoding.UTF8.GetBytes(body)) { hash ^= value; hash *= 1099511628211UL; } }
        return body + "|" + hash.ToString("X16");
    }
}
