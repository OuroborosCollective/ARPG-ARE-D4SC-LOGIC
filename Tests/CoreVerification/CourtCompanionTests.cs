using System;
using System.Linq;
using System.Numerics;
using AreArpg.Core;

internal static class CourtCompanionTests
{
    public static void Run(Action<bool, string> check)
    {
        FollowingAndWaitingVisits(check);
        WaitingCourtPersistsInVillage(check);
        CourtSightDoesNotUseVillageHouses(check);
        CourtGeometryAndLegacyTokens(check);
    }

    private static ArenaSimulation CourtWithHunter()
    {
        // Existing explicit one-hit rescue fixture, then real recruitment and both authored passages.
        var road = CompanionForgeTests.RescueFixture();
        if (!road.RecruitHunter().Accepted) throw new Exception("Court companion rescue failed");
        foreach (var loot in road.GroundLoot.ToArray())
        {
            HunterEncounterTests.Move(road, loot.Xmm, loot.Zmm);
            if (!road.TryTakeWorldLoot(loot)) throw new Exception("Court companion rescue loot unreachable");
        }
        HunterEncounterTests.Move(road, 0, ArenaSimulation.ReturnPassageZmm);
        var village = road.TryTraversePassage();
        if (village == null || !village.IsVillage || !village.CompanionPresent ||
            !CharacterProgression.TryLoad(village.Progression.SaveString(), out _))
            throw new Exception("Court companion village fixture invalid");
        village.CompleteArrivalScene();
        HunterEncounterTests.Move(village, 0, ArenaSimulation.ReturnPassageZmm);
        var court = village.TryTraversePassage();
        if (court == null || !court.InCourt || !court.CompanionPresent)
            throw new Exception("Court companion gate did not open");
        return court;
    }

    private static ArenaSimulation Reload(ArenaSimulation world, Action<bool, string> check, string name)
    {
        string saved = world.SaveHealthCheckpoint();
        bool valid = CharacterProgression.TryLoad(saved, out var p);
        check(valid && p.SaveString() == saved && p.Companion.Token() == world.Progression.Companion.Token(), name + "-save-roundtrip");
        if (!valid) return null;
        var restored = new ArenaSimulation(73, p, BigInteger.One, LootCatalog.Version1);
        check(restored.ResumeHealthCheckpoint() && restored.InCourt == world.InCourt && restored.InKilnYard == world.InKilnYard &&
            restored.CompanionPresent == world.CompanionPresent, name + "-cold-restart-keeps-place");
        return restored;
    }

    private static void FollowingAndWaitingVisits(Action<bool, string> check)
    {
        var court = CourtWithHunter();
        court = Reload(court, check, "court-companion-following");
        if (court == null) return;
        check(CourtTests.WalkTo(court, KilnYardTests.SideGateStand[0], KilnYardTests.SideGateStand[1], 1200),
            "court-companion-reaches-brennerhof-gate");
        var yard = court.TryTraversePassage();
        check(yard != null && yard.InKilnYard && yard.CompanionPresent, "court-companion-enters-brennerhof");
        if (yard == null) return;
        yard = Reload(yard, check, "court-companion-brennerhof");
        if (yard == null) return;
        var yardFields = yard.Progression.Companion.Token().Split(',');
        yardFields[7] = "-84000"; yardFields[8] = "3000";
        check(CourtLayout.CanStand(-84000, 3000) && !KilnLayout.CanStand(-84000, 3000) &&
            !CompanionState.TryRead(string.Join(",", yardFields), yard.Progression, out _),
            "court-companion-yard-token-rejects-forecourt-only-position");
        check(yard.DismissCompanion().Accepted, "court-companion-waits-in-brennerhof");
        string waiting = yard.Progression.Companion.Token();
        check(KilnYardTests.WalkTo(yard, KilnLayout.ExitXmm, KilnLayout.ExitZmm, 100, 400), "court-companion-leaves-waiting-hunter-through-yard-gate");
        court = yard.TryTraversePassage();
        check(court != null && court.InCourt && !court.CompanionPresent && court.Progression.Companion.Token() == waiting,
            "court-companion-waiting-in-yard-is-not-in-forecourt");
        if (court == null) return;
        court = Reload(court, check, "court-companion-waiting-in-other-place");
        if (court == null) return;
        check(CourtTests.WalkTo(court, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 400, 400), "court-companion-leaves-yard-waiter-for-village");
        var outside = court.TryTraversePassage();
        check(outside != null && outside.IsVillage && !outside.CompanionPresent && outside.Progression.Companion.Token() == waiting,
            "court-companion-brennerhof-waiter-stays-outside-village");
        if (outside == null) return;
        outside = Reload(outside, check, "court-companion-brennerhof-waiter-from-village");
        if (outside == null) return;
        HunterEncounterTests.Move(outside, 0, ArenaSimulation.ReturnPassageZmm);
        court = outside.TryTraversePassage();
        check(court != null && court.InCourt && !court.CompanionPresent, "court-companion-brennerhof-waiter-stays-outside-revisited-court");
        if (court == null) return;
        check(CourtTests.WalkTo(court, KilnYardTests.SideGateStand[0], KilnYardTests.SideGateStand[1], 1200),
            "court-companion-returns-to-waiting-hunter");
        yard = court.TryTraversePassage();
        check(yard != null && yard.InKilnYard && yard.CompanionPresent && yard.Progression.Companion.Token() == waiting && yard.RecruitHunter().Accepted,
            "court-companion-rejoins-only-in-same-brennerhof");
        if (yard == null) return;
        check(KilnYardTests.WalkTo(yard, KilnLayout.ExitXmm, KilnLayout.ExitZmm, 100, 400), "court-companion-following-yard-exit");
        court = yard.TryTraversePassage();
        check(court != null && court.InCourt && court.CompanionPresent, "court-companion-follows-back-into-forecourt");
        if (court == null) return;
        check(court.DismissCompanion().Accepted, "court-companion-waits-in-forecourt");
        waiting = court.Progression.Companion.Token();
        check(CourtTests.WalkTo(court, KilnYardTests.SideGateStand[0], KilnYardTests.SideGateStand[1], 100), "court-companion-leaves-forecourt-hunter");
        yard = court.TryTraversePassage();
        check(yard != null && !yard.CompanionPresent && yard.Progression.Companion.Token() == waiting,
            "court-companion-waiting-in-forecourt-is-not-in-yard");
        if (yard == null) return;
        yard = Reload(yard, check, "court-companion-forecourt-waiter-from-yard");
        if (yard == null) return;
        check(KilnYardTests.WalkTo(yard, KilnLayout.ExitXmm, KilnLayout.ExitZmm, 100, 400), "court-companion-return-to-forecourt-waiter");
        court = yard.TryTraversePassage();
        check(court != null && court.CompanionPresent && court.RecruitHunter().Accepted, "court-companion-rejoins-in-forecourt");
        if (court == null) return;
        check(CourtTests.WalkTo(court, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 1500, 400), "court-companion-reaches-village-gate");
        var village = court.TryTraversePassage();
        check(village != null && village.IsVillage && village.CompanionPresent, "court-companion-follows-home-to-village");
        if (village != null) Reload(village, check, "court-companion-returned-village");
    }

    private static void WaitingCourtPersistsInVillage(Action<bool, string> check)
    {
        var court = CourtWithHunter();
        check(court.DismissCompanion().Accepted, "court-companion-waits-near-serach");
        string waiting = court.Progression.Companion.Token();
        check(CourtTests.WalkTo(court, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 400, 400), "court-companion-leaves-forecourt-waiter-for-village");
        var village = court.TryTraversePassage();
        check(village != null && village.IsVillage && !village.CompanionPresent && village.Progression.Companion.Token() == waiting,
            "court-companion-forecourt-waiter-does-not-follow-into-village");
        if (village == null) return;
        village = Reload(village, check, "court-companion-forecourt-waiter-from-village");
        if (village == null) return;
        HunterEncounterTests.Move(village, 0, ArenaSimulation.ReturnPassageZmm);
        court = village.TryTraversePassage();
        check(court != null && court.CompanionPresent && court.Progression.Companion.Token() == waiting && court.RecruitHunter().Accepted,
            "court-companion-forecourt-waiter-rejoins-after-village-cold-load");
    }

    private static void CourtSightDoesNotUseVillageHouses(Action<bool, string> check)
    {
        var court = CourtWithHunter();
        check(CourtTests.WalkTo(court, -12500, -8700, 1800, 500), "court-companion-walks-through-nonexistent-village-hall");
        court.SetMoveInput(0, 0);
        for (int i = 0; i < 80; i++) court.Step();
        check(CourtTests.WalkTo(court, -14500, -1800, 1800, 500), "court-companion-reaches-nonexistent-village-watchtower");
        court.SetMoveInput(0, 0);
        for (int i = 0; i < 80; i++) court.Step();
        var c = court.Progression.Companion;
        long dx = c.Xmm - court.PlayerXmm, dz = c.Zmm - court.PlayerZmm;
        check(court.InCourt && !court.IsVillage && court.CompanionPresent && !court.GameOver &&
            dx * dx + dz * dz <= 3500L * 3500L && !EntryWorldLayout.HasSight(court.PlayerXmm, court.PlayerZmm, c.Xmm, c.Zmm),
            "court-companion-sight-fixture-is-near-under-phantom-village-building");
        check(court.CanManageCompanionEquipment, "court-companion-equipment-contact-ignores-village-buildings");
    }

    private static void CourtGeometryAndLegacyTokens(Action<bool, string> check)
    {
        var court = CourtWithHunter();
        var p = court.Progression;
        var c = p.Companion;
        // Explicit persisted-position fixtures complement the real trips: the public Totenhain aisle is beyond 60 m.
        check(CourtLayout.Route(court.PlayerXmm, court.PlayerZmm, -84000, 3000).Length > 0, "court-companion-totenhain-position-is-reachable");
        c.Xmm = c.PreviousXmm = -84000; c.Zmm = c.PreviousZmm = 3000;
        check(CharacterProgression.TryLoad(p.SaveString(), out var wide) && wide.Companion.Xmm == -84000,
            "court-companion-totenhain-position-roundtrips-beyond-legacy-bound");
        c.Status = CompanionStatus.Waiting;
        check(CharacterProgression.TryLoad(p.SaveString(), out wide) && wide.Companion.Status == CompanionStatus.Waiting && wide.Companion.Xmm == -84000,
            "court-companion-distant-totenhain-waiter-roundtrips");
        string token = c.Token();
        check(CompanionState.TryRead(token, p, out _), "court-companion-canonical-place-token-loads");
        foreach (var change in new[] { (0, "2"), (0, "3"), (0, "4"), (0, "5"), (5, "2"), (6, "2"), (22, "1"),
            (7, "-128000"), (9, "-128000"), (8, "-45500") })
        {
            var fields = token.Split(','); fields[change.Item1] = change.Item2;
            check(!CompanionState.TryRead(string.Join(",", fields), p, out _), "court-companion-rejects-invalid-place-field-" + change.Item1 + "-" + change.Item2);
        }
        foreach (int index in new[] { 7, 9 })
        {
            var fields = token.Split(','); fields[index] = "-114000"; fields[index + 1] = "-33000";
            check(!CompanionState.TryRead(string.Join(",", fields), p, out _), "court-companion-rejects-blocked-grave-position-" + index);
        }
        c.Xmm = c.PreviousXmm = CourtLayout.SpawnXmm;
        c.Zmm = c.PreviousZmm = CourtLayout.SpawnZmm;
        ulong hash = court.ComputeWorldHash();
        c.AreaSeed = 1;
        check(court.ComputeWorldHash() != hash && !court.CompanionPresent, "court-companion-yard-place-has-distinct-world-hash");
        c.AreaSeed = 0;
        check(court.ComputeWorldHash() == hash, "court-companion-place-hash-restores-exactly");

        var road = CompanionForgeTests.RescueFixture(); road.RecruitHunter();
        string legacy = road.Progression.Companion.Token();
        check(legacy.StartsWith("2,", StringComparison.Ordinal) && CompanionState.TryRead(legacy, road.Progression, out var old) && old.Token() == legacy,
            "court-companion-existing-road-v2-token-remains-byte-identical");
        var forged = legacy.Split(','); forged[5] = "1";
        check(!CompanionState.TryRead(string.Join(",", forged), road.Progression, out _), "court-companion-legacy-v2-does-not-gain-court-permission");
        var v1 = legacy.Split(',').Take(22).ToArray(); v1[0] = "1";
        check(CompanionState.TryRead(string.Join(",", v1), road.Progression, out _), "court-companion-historical-v1-control-loads");
        v1[5] = "1";
        check(!CompanionState.TryRead(string.Join(",", v1), road.Progression, out _), "court-companion-legacy-v1-does-not-gain-court-permission");
    }
}
