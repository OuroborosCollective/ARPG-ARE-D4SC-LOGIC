using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// Owner decision 2026-11-25: between the old crypt and the village lies Aschenwacht (the desecrated forecourt and the bell
/// court). The cleared crypt opens into it, the wanderer walks it on foot, may read its traces, and the bell tower's door
/// leads on to the village. Nothing fights there and nothing is skipped.
/// </summary>
internal static class CourtTests
{
    public static void Run(Action<bool, string> check)
    {
        LayoutIsSoundAndConnected(check);
        ActTwoCourtResumeUsesTheLitLanternAnchor(check);
        ReturningCourtKeepsVillageBoundaries(check);
        ReturningKilnKeepsUnclaimedFinds(check);
        ReturningAschbeterUsesOrdinaryLoot(check);
        var crypt = ClearedCrypt(91);
        check(crypt.TryTraversePassage() == null, "court-crypt-passage-only-at-the-exit-arch");
        HunterEncounterTests.Move(crypt, 0, 24000);
        var court = crypt.TryTraversePassage();
        check(court != null && court.InCourt && court.Progression.EntryAct == 1 && !court.IsVillage, "court-crypt-exit-leads-into-aschenwacht");
        check(crypt.Progression.EntryAct == 1 && !crypt.Progression.InCourt, "court-transition-does-not-mutate-old-checkpoint");
        check(court.Monsters.Count == 0 && court.Npcs.Count == 0 && court.CryptCleared && court.GroundLoot.Count == 0, "court-nothing-fights-here");
        check(court.PlayerXmm == CourtLayout.SpawnXmm && court.PlayerZmm == CourtLayout.SpawnZmm && court.ChapterName.EndsWith("Der entweihte Vorhof"),
            "court-wanderer-steps-out-of-the-crypt-portal");
        check(court.Progression.Items.Count == 3 && court.Progression.LifetimeKills == 3, "court-keeps-loot-xp-and-kills");
        check(court.TryTraversePassage() == null && court.TryEnterCourt() == null, "court-no-shortcut-from-the-portal");
        check(!court.CanSpeakToSerach && !court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Ask, out _),
            "serach-outside-reach-at-crypt-portal");
        check(!court.RecordSerachMeeting(), "serach-meeting-cannot-be-recorded-from-afar");

        // A near-axial stick input on the crypt stairs used to spend 620 mm
        // longitudinally as well as 8 mm sideways in a single ordinary step.
        foreach (int side in new[] { -1, 1 })
        {
            string snapshot = court.Progression.SaveString();
            var walk = new ArenaSimulation(91, LoadOrThrow(snapshot), BigInteger.One, LootCatalog.Version1);
            long startX = walk.PlayerXmm, startZ = walk.PlayerZmm;
            var prior = OpenWorldPilotProjection.Capture(walk);
            ulong tick = walk.CurrentTick;
            walk.SetMoveInput(side * 134, 10000);
            walk.Step();
            var after = OpenWorldPilotProjection.Capture(walk);
            long along = walk.PlayerZmm - startZ, across = walk.PlayerXmm - startX;
            check(walk.CurrentTick == tick + 1 && ArenaSimulation.TickMs == 100 &&
                across == side * 8 && along == 619, "court-stair-preserves-side-step-" + side);
            check(after.Location == OpenWorldPilotProjection.Space.BellCourt &&
                after.WorldXmm - prior.WorldXmm == along && after.WorldZmm - prior.WorldZmm == -across &&
                DistanceSquared(prior.WorldXmm, prior.WorldZmm, after.WorldXmm, after.WorldZmm) <=
                    ArenaSimulation.PlayerSpeedMmPerTick * ArenaSimulation.PlayerSpeedMmPerTick,
                "court-stair-ordinary-step-budget-" + side);
            walk.SetMoveInput(0, 10000);
            long previous = walk.PlayerZmm;
            walk.Step();
            check(walk.PlayerZmm - previous == ArenaSimulation.PlayerSpeedMmPerTick &&
                walk.PlayerXmm == startX + across, "court-stair-full-straight-step-" + side);
            check(court.Progression.SaveString() == snapshot && LoadOrThrow(snapshot).SaveString() == snapshot,
                "court-stair-save-input-unchanged-" + side);
        }

        // Save and load in the court: a token of its own, read back exactly; older entry tokens stay as they were.
        string save = court.Progression.SaveString();
        check(save.Contains("|1,1,c"), "court-save-names-the-court");
        check(CharacterProgression.TryLoad(save, out var loaded) && loaded.InCourt && loaded.EntryAct == 1 && loaded.StableHash == court.Progression.StableHash,
            "court-save-reload");
        var resumed = new ArenaSimulation(91, loaded, BigInteger.One, LootCatalog.Version1);
        check(resumed.InCourt && resumed.Monsters.Count == 0 && resumed.PlayerZmm == CourtLayout.SpawnZmm, "court-load-does-not-respawn-the-crypt");
        string payload = save.Substring(0, save.LastIndexOf('|'));
        check(CharacterProgression.TryLoad(Resign(payload), out _), "court-resigned-fixture-loads");
        foreach (string bad in new[] { "1,1,c0", "1,1,c256", "1,1,c01", "1,1,cx", "1,2,c", "1,1,c1000" })
            check(!CharacterProgression.TryLoad(Resign(payload.Replace("1,1,c", bad)), out _), "court-rejects-token-" + bad);

        // Reading: only within reach of a trace; it is remembered in the save while the wanderer is here.
        check(!court.ActOnHunger(HungerAction.ReadCourtTrace).Accepted || court.NearCourtTrace.HasValue, "court-reading-needs-a-trace-in-reach");
        int read = 0;
        long portalX = CourtLore.Traces[0].Xmm, portalZ = CourtLore.Traces[0].Zmm;
        check(court.NearCourtTrace.HasValue && court.NearCourtTrace.Value.Id == 0 && court.ActOnHunger(HungerAction.ReadCourtTrace).Accepted,
            "court-the-portal-can-be-read-at-once");
        read |= 1;
        var twin = new ArenaSimulation(91, LoadOrThrow(save), BigInteger.One, LootCatalog.Version1);
        twin.ActOnHunger(HungerAction.ReadCourtTrace);
        foreach (CourtTrace trace in CourtLore.Traces.Skip(1))
        {
            long[] spot = NearestFreeCell(trace);
            bool there = WalkTo(court, spot[0], spot[1], 400) && WalkTo(twin, spot[0], spot[1], 400);
            var result = court.ActOnHunger(HungerAction.ReadCourtTrace);
            twin.ActOnHunger(HungerAction.ReadCourtTrace);
            check(there && result.Accepted && result.Text.StartsWith(trace.Title), "court-trace-readable-on-foot-" + trace.Id);
            read |= 1 << trace.Id;
            check(court.Progression.CourtTraces == read && !court.AtWorldPassage, "court-trace-remembered-" + trace.Id);
        }
        check(court.ComputeWorldHash() == twin.ComputeWorldHash(), "court-walk-and-reading-deterministic");
        check(court.Progression.SaveString().Contains("1,1,c" + CourtLore.AllTraces) && CharacterProgression.TryLoad(court.Progression.SaveString(), out var all) &&
            all.CourtTraces == CourtLore.AllTraces, "court-all-traces-survive-the-save");
        check(court.ChapterName.EndsWith("Der Glockenhof"), "court-bell-court-named-in-the-north");

        check(WalkTo(court, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 400) && court.CanSpeakToSerach, "serach-reachable-on-foot-beside-pilgrim-path");
        string beforeSerach = court.Progression.SaveString();
        ulong beforeSerachHash = court.ComputeWorldHash();
        check(court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Ask, out var flame) && flame == SerachLine.Flame &&
            court.TryAnswerSerach(flame, SerachAnswer.Deny, out var final) && final == SerachLine.NotYet,
            "serach-primary-dialogue-branches-in-order");
        SerachLine distrust = SerachLine.Greeting;
        check(court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Silence, out var silence) && silence == SerachLine.Silence &&
            court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Distrust, out distrust) && distrust == SerachLine.Distrust,
            "serach-silence-and-distrust-are-distinct");
        check(court.TryAnswerSerach(silence, SerachAnswer.Continue, out var others) && others == SerachLine.SilenceOthers &&
            court.TryAnswerSerach(others, SerachAnswer.Continue, out var empty) && empty == SerachLine.SilenceEmpty,
            "serach-silence-continues-in-order");
        check(court.TryAnswerSerach(distrust, SerachAnswer.Continue, out var yesterday) && yesterday == SerachLine.DistrustYesterday &&
            court.TryAnswerSerach(yesterday, SerachAnswer.Continue, out var tomorrow) && tomorrow == SerachLine.DistrustTomorrow &&
            court.TryAnswerSerach(tomorrow, SerachAnswer.AskDeath, out var death) && death == SerachLine.Death,
            "serach-distrust-and-mortality-continue-in-order");
        check(court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.AskCrypt, out var cryptLine) &&
            cryptLine == SerachLine.Crypt && court.TryAnswerSerach(cryptLine, SerachAnswer.Continue, out var cryptName) &&
            cryptName == SerachLine.CryptName, "serach-crypt-question-continues-in-order");
        check(!court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Deny, out _) &&
            !court.TryAnswerSerach(silence, SerachAnswer.Ask, out _) &&
            court.Progression.SaveString() == beforeSerach && court.ComputeWorldHash() == beforeSerachHash,
            "serach-no-skipped-pages-or-checkpoint-changes");
        var meetingWorld = new ArenaSimulation(91, LoadOrThrow(beforeSerach), BigInteger.One, LootCatalog.Version1);
        check(WalkTo(meetingWorld, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500) && meetingWorld.CanSpeakToSerach,
            "serach-meeting-world-reached");
        check(!meetingWorld.Progression.SerachFirstMeeting, "serach-only-selection-records-the-meeting");
        check(meetingWorld.RecordSerachMeeting() && meetingWorld.Progression.SerachFirstMeeting,
            "serach-first-meeting-accepted");
        var forge = meetingWorld.Progression.Social.Forge;
        var mind = forge.Archive.Get("resident.serach");
        check(mind != null && mind.Known.Count(k => k.Event.Context == "serach.first_meeting" &&
            k.Origin == AshenCrypt.MemoryForge.KnowledgeOrigin.Self) == 1, "serach-knows-his-first-meeting");
        string meetingSave = meetingWorld.Progression.SaveString();
        check(!meetingWorld.RecordSerachMeeting() && meetingWorld.Progression.SaveString() == meetingSave,
            "serach-meeting-repeat-is-idempotent");
        check(CharacterProgression.TryLoad(meetingSave, out var remembered) && remembered.SerachFirstMeeting &&
            remembered.Social.Forge.Archive.Get("resident.serach").Known.Count(k =>
                k.Event.Context == "serach.first_meeting" && k.Origin == AshenCrypt.MemoryForge.KnowledgeOrigin.Self) == 1 &&
            remembered.SaveString() == meetingSave, "serach-memory-canonical-save-roundtrip");

        var questWorld = new ArenaSimulation(91, LoadOrThrow(meetingSave), BigInteger.One, LootCatalog.Version1);
        check(WalkTo(questWorld, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500), "serach-quest-speaker-reachable");
        string beforeQuest = questWorld.Progression.SaveString();
        ulong beforeQuestHash = questWorld.ComputeWorldHash();
        check(!questWorld.TryAnswerSerachQuest(SerachQuestLine.Request, SerachQuestAnswer.Accept, out _) &&
            !questWorld.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.Accept, out _) &&
            !questWorld.TryAnswerSerachQuest(SerachQuestLine.Intro, SerachQuestAnswer.Decline, out _) &&
            questWorld.Progression.SaveString() == beforeQuest, "serach-quest-rejects-skipped-choices");
        check(questWorld.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.AskLantern, out var intro) &&
            questWorld.TryAnswerSerachQuest(intro, SerachQuestAnswer.AskMissing, out var request) &&
            questWorld.TryAnswerSerachQuest(request, SerachQuestAnswer.Decline, out var declined) &&
            declined == SerachQuestLine.Declined && questWorld.Progression.SerachQuestStatus == "declined" &&
            questWorld.ComputeWorldHash() != beforeQuestHash, "serach-decline-is-persistent-world-state");
        string declinedSave = questWorld.Progression.SaveString();
        check(CharacterProgression.TryLoad(declinedSave, out var refused) && refused.SerachQuestStatus == "declined" &&
            refused.SaveString() == declinedSave, "serach-declined-roundtrip");
        check(questWorld.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.Accept, out var accepted) &&
            accepted == SerachQuestLine.Accepted && questWorld.Progression.SerachQuestStatus == "active", "serach-accept-after-refusal");
        string activeSave = questWorld.Progression.SaveString();
        check(!questWorld.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.Accept, out _) &&
            questWorld.Progression.SaveString() == activeSave && CharacterProgression.TryLoad(activeSave, out var active) &&
            active.SerachQuestStatus == "active" && active.SaveString() == activeSave, "serach-accept-once-and-roundtrip");
        var corrupt = LoadOrThrow(meetingSave); corrupt.SetSection("serach.quest", "1,z");
        check(!CharacterProgression.TryLoad(corrupt.SaveString(), out _), "serach-invalid-quest-token-rejected");

        var lockedChapel = new ArenaSimulation(91, LoadOrThrow(meetingSave), BigInteger.One, LootCatalog.Version1);
        check(WalkTo(lockedChapel, 0, 62800, 500) && !lockedChapel.CanOpenChildChapel && !lockedChapel.TryOpenChildChapel() &&
            !lockedChapel.CanStand(0, 64000), "child-chapel-stays-sealed-before-quest");
        check(!questWorld.TryOpenChildChapel(), "child-chapel-cannot-open-from-afar");
        check(WalkTo(questWorld, 0, 62800, 500) && questWorld.CanOpenChildChapel && questWorld.TryOpenChildChapel() &&
            questWorld.CanStand(0, 64000) && !questWorld.CanStand(-2000, 64000), "child-chapel-opens-only-the-door");
        string openSave = questWorld.Progression.SaveString();
        check(!questWorld.TryOpenChildChapel() && questWorld.Progression.SaveString() == openSave &&
            CharacterProgression.TryLoad(openSave, out var chapelSaved) && chapelSaved.ChildChapelOpen &&
            chapelSaved.SaveString() == openSave, "child-chapel-open-once-and-save-roundtrip");
        var invalidChapel = LoadOrThrow(meetingSave); invalidChapel.SetSection("serach.chapel", "1,o");
        check(!CharacterProgression.TryLoad(invalidChapel.SaveString(), out _), "child-chapel-open-without-quest-rejected");
        // An old checkpoint may leave a character behind the new sealed door: under either movement rule the character walks
        // out through its center and comes no closer than the sealed wall from the court.
        foreach (bool v2 in new[] { false, true })
        {
            string rule = v2 ? "v2" : "legacy";
            var room = LoadOrThrow(meetingSave);
            if (v2 && !room.UseCombatV2()) throw new InvalidOperationException("Combat v2 fixture unavailable");
            var inside = new ArenaSimulation(91, LoadOrThrow(room.SaveString()), BigInteger.One, LootCatalog.Version1);
            var outside = new ArenaSimulation(91, LoadOrThrow(room.SaveString()), BigInteger.One, LootCatalog.Version1);
            check(inside.CombatV2 == v2 && outside.CombatV2 == v2 && !inside.Progression.ChildChapelOpen, "child-chapel-escape-fixture-" + rule);
            Teleport(inside, 0, 65000); Teleport(outside, 0, 62800);
            long closest = outside.PlayerZmm;
            for (int tick = 0; tick < 60; tick++)
            {
                inside.SetMoveInput(0, -10000); inside.Step();
                outside.SetMoveInput(0, 10000); outside.Step();
                closest = Math.Max(closest, outside.PlayerZmm);
            }
            check(inside.PlayerZmm < 63000, "child-chapel-escape-" + rule + " z=" + inside.PlayerZmm);
            check(closest <= ChildChapel.DoorZmm - 125 - ArenaSimulation.PlayerRadiusMm, "child-chapel-entry-blocked-" + rule + " z=" + closest);
        }

        check(WalkTo(meetingWorld, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 400, 1500), "serach-memory-path-to-village");
        var meetingVillage = meetingWorld.TryTraversePassage();
        check(meetingVillage != null && meetingVillage.Progression.SerachFirstMeeting,
            "serach-memory-survives-travel");

        // The bell tower's door: the pilgrim path leads on to the village, and only there.
        check(WalkTo(court, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 400, 1500) && court.AtWorldPassage, "court-bell-tower-door-reachable");
        var village = court.TryTraversePassage();
        check(village != null && village.IsVillage && village.Progression.EntryAct == 2 && !village.Progression.InCourt && village.Progression.CourtTraces == 0,
            "court-tower-door-leads-to-the-village");
        check(!village.CanSpeakToSerach && !village.TryAnswerSerach(SerachLine.Flame, SerachAnswer.Deny, out _),
            "serach-stale-answer-rejected-after-village-transition");
        check(village.PlayerZmm == -23000 && village.Npcs.Count == 3 && village.TryTraversePassage() == null, "court-village-arrival-unchanged");
        check(CharacterProgression.TryLoad(village.Progression.SaveString(), out var settled) && settled.EntryAct == 2 && !settled.InCourt &&
            settled.SaveString() == village.Progression.SaveString(), "court-village-save-roundtrips");
        // The legacy advance used by older checks still goes straight on; the real passage never skips the court.
        check(ClearedCrypt(92).TryAdvanceCrypt()?.IsVillage == true, "court-legacy-advance-unchanged");
    }

    private static void ActTwoCourtResumeUsesTheLitLanternAnchor(Action<bool, string> check)
    {
        var legacy = RevisitedCourt();
        var legacyResume = new ArenaSimulation(33, LoadOrThrow(legacy.Progression.SaveString()), BigInteger.One, LootCatalog.Version2);
        check(legacyResume.InCourt && !legacyResume.CheckpointLanternLit && legacyResume.PlayerXmm == 1000 && legacyResume.PlayerZmm == 55500,
            "court-act-two-unlit-legacy-resume-keeps-the-gate-revisit-position");

        var court = RevisitedCourt();
        check(WalkTo(court, CourtLore.BellCourtRestXmm, CourtLore.BellCourtRestZmm, 400, 500),
            "court-act-two-walks-to-the-bell-lantern-rest-anchor");
        var lit = court.UseCheckpointLantern();
        check(lit.Accepted && lit.Lit && court.CheckpointLanternLit, "court-act-two-lantern-lights-at-its-rest-anchor");
        var rested = court.UseCheckpointLantern();
        check(rested.Accepted && rested.Lit && court.PlayerXmm == CourtLore.BellCourtRestXmm &&
            court.PlayerZmm == CourtLore.BellCourtRestZmm, "court-act-two-lantern-rest-sets-the-exact-anchor");

        var resumed = new ArenaSimulation(33, LoadOrThrow(court.Progression.SaveString()), BigInteger.One, LootCatalog.Version2);
        check(resumed.InCourt && resumed.CheckpointLanternLit, "court-act-two-lit-lantern-state-survives-load");
        check(resumed.PlayerXmm == CourtLore.BellCourtRestXmm && resumed.PlayerZmm == CourtLore.BellCourtRestZmm &&
            resumed.PrevPlayerXmm == CourtLore.BellCourtRestXmm &&
            resumed.PrevPlayerZmm == CourtLore.BellCourtRestZmm,
            "court-act-two-lit-lantern-load-resumes-at-the-exact-anchor expected=(" + CourtLore.BellCourtRestXmm + "," +
            CourtLore.BellCourtRestZmm + ") actual=(" + resumed.PlayerXmm + "," + resumed.PlayerZmm + ") previous=(" +
            resumed.PrevPlayerXmm + "," + resumed.PrevPlayerZmm + ")");
    }

    internal static void ReturningCourtKeepsVillageBoundaries(Action<bool, string> check)
    {
        var court = RevisitedCourt();
        check(court.InCourt && !court.IsVillage && court.Progression.EntryAct == 2,
            "court-revisit-keeps-the-court-location-in-act-two");
        check(WalkTo(court, 10900, 14900, 2400, 350), "court-village-door-coordinate-reachable-on-foot");
        RejectVillageDoor(court, "court", check);

        var sideGate = RevisitedCourt();
        check(WalkTo(sideGate, KilnYardTests.SideGateStand[0], KilnYardTests.SideGateStand[1], 2400, 800),
            "court-revisit-kiln-side-gate-reachable-on-foot");
        var kiln = sideGate.TryTraversePassage();
        check(kiln != null && kiln.InKilnYard && !kiln.IsVillage && kiln.Progression.EntryAct == 2,
            "court-revisit-enters-kiln-in-act-two");
        VillagePlaceTests.Walk(kiln, 10900, 14900);
        RejectVillageDoor(kiln, "kiln", check);

        // Owner 2026-12-13: the cherub monument stands beside the children's chapel; the wanderer cannot walk through it, and
        // the chapel door, the pilgrim path and Serach stay reachable.
        var monumentCourt = RevisitedCourt();
        check(!monumentCourt.CanStand(ChildMonument.Xmm, ChildMonument.Zmm) &&
            !monumentCourt.CanStand(ChildMonument.Xmm, ChildMonument.Zmm + ChildMonument.HalfZmm - 100),
            "court-child-monument-blocks-its-footprint");
        long toDoorX = ChildMonument.Xmm - ChildChapel.DoorXmm, toDoorZ = ChildMonument.Zmm - ChildChapel.DoorZmm;
        check(toDoorX * toDoorX + toDoorZ * toDoorZ <= 8000L * 8000L && monumentCourt.CanStand(0, 62800) && monumentCourt.CanStand(0, 55000) &&
            WalkTo(monumentCourt, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500),
            "court-child-monument-beside-the-chapel-leaves-door-path-and-serach-free");

        var wildwoodOverlap = RevisitedCourt();
        // A real free court cell also lies in the village's Wildwood doormat. Its coordinates alone cannot own a passage.
        long targetX = 0, targetZ = 0;
        bool found = false;
        for (long x = 17500; x <= 22500 && !found; x += 250)
            for (long z = -2500; z <= 2500 && !found; z += 250)
                if (CourtLayout.CanStand(x, z) && ResourceLandExpedition.ValidVillageAnchor(x, z) &&
                    RouteFor(wildwoodOverlap, x, z).Length > 0)
                { targetX = x; targetZ = z; found = true; }
        check(found && WalkTo(wildwoodOverlap, targetX, targetZ, 2400, 200) &&
            ResourceLandExpedition.ValidVillageAnchor(wildwoodOverlap.PlayerXmm, wildwoodOverlap.PlayerZmm),
            "court-wildwood-doormat-coordinate-reachable-on-foot");
        string before = wildwoodOverlap.Progression.SaveString();
        ulong hash = wildwoodOverlap.ComputeWorldHash();
        check(!ResourceLandExpedition.CanDepart(wildwoodOverlap), "court-cannot-depart-on-the-village-wildwood-route");
        check(wildwoodOverlap.Progression.SaveString() == before && wildwoodOverlap.ComputeWorldHash() == hash &&
            CharacterProgression.TryLoad(before, out var loaded) && loaded.InCourt,
            "court-rejected-village-route-keeps-a-readable-unchanged-save");

        // Positive control: the same route remains available from its actual village owner, without private map bytes.
        var village = LegacyVillageWithSmithy();
        village.SetMoveInput(10000, 0);
        for (int tick = 0; tick < 52 && village.PlayerXmm < 19500; tick++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int tick = 0; tick < 52 && village.PlayerZmm < -350; tick++) village.Step();
        village.SetMoveInput(0, 0);
        check(village.IsVillage && ResourceLandExpedition.CanDepart(village),
            "court-boundary-guard-keeps-the-real-village-wildwood-departure");
    }

    internal static void ReturningKilnKeepsUnclaimedFinds(Action<bool, string> check)
    {
        var court = RevisitedCourt();
        check(!court.TryGetRegionalRelicSource(RegionalRelic.B_Brennerspeer, out _, out _) &&
            !court.TryGetRegionalRelicSource(RegionalRelic.B_Scherbenhellebarde, out _, out _),
            "court-revisit-does-not-expose-kiln-finds-in-the-court");
        check(WalkTo(court, KilnYardTests.SideGateStand[0], KilnYardTests.SideGateStand[1], 2400, 800),
            "kiln-revisit-unclaimed-finds-gate-reached");
        var kiln = court.TryTraversePassage();
        check(kiln != null && kiln.InKilnYard && kiln.Progression.EntryAct == 2, "kiln-revisit-unclaimed-finds-yard-entered");
        var finds = new[] {
            (Id: RegionalRelic.B_Brennerspeer, X: KilnYard.SpearXmm, Z: KilnYard.SpearZmm),
            (Id: RegionalRelic.B_Scherbenhellebarde, X: KilnYard.HalberdXmm, Z: KilnYard.HalberdZmm)
        };
        foreach (var find in finds)
        {
            check(kiln.TryGetRegionalRelicSource(find.Id, out long x, out long z) && x == find.X && z == find.Z,
                "kiln-revisit-unclaimed-source-visible-" + find.Id);
            check(KilnYardTests.WalkTo(kiln, find.X, find.Z, 900, 400), "kiln-revisit-unclaimed-source-reachable-" + find.Id);
            check(kiln.ClaimWorldRelic(find.Id).Accepted && kiln.Progression.Equipment.OwnsRegionalRelic(find.Id),
                "kiln-revisit-unclaimed-find-collected-" + find.Id);
            check(!kiln.ClaimWorldRelic(find.Id).Accepted && !kiln.TryGetRegionalRelicSource(find.Id, out _, out _),
                "kiln-revisit-find-cannot-be-collected-twice-" + find.Id);
        }
        string save = kiln.Progression.SaveString();
        var reloaded = LoadOrThrow(save);
        check(reloaded.SaveString() == save && reloaded.InKilnYard &&
            finds.All(find => reloaded.Equipment.OwnsRegionalRelic(find.Id)), "kiln-revisit-find-ownership-roundtrips");
        var resumed = new ArenaSimulation(33, reloaded, BigInteger.One, LootCatalog.Version2);
        check(finds.All(find => !resumed.TryGetRegionalRelicSource(find.Id, out _, out _) &&
            !resumed.ClaimWorldRelic(find.Id).Accepted), "kiln-revisit-reload-does-not-respawn-collected-finds");
    }

    private static void RejectVillageDoor(ArenaSimulation world, string area, Action<bool, string> check)
    {
        world.SetMoveInput(0, -10000); world.Step();
        check(!world.GameOver && world.CanStand(world.PlayerXmm, world.PlayerZmm) &&
            VillagePlaceLayout.DoorAt(world.PlayerXmm, world.PlayerZmm) == VillagePlace.Smithy,
            area + "-revisit-walks-onto-overlapping-smithy-doormat");
        string save = world.Progression.SaveString();
        ulong hash = world.ComputeWorldHash();
        long x = world.PlayerXmm, z = world.PlayerZmm;
        check(world.DoorInReach == VillagePlace.None && world.WalkingIntoHouse == VillagePlace.None,
            area + "-revisit-does-not-expose-a-village-door");
        check(!world.TryEnterPlace() && world.PlayerXmm == x && world.PlayerZmm == z &&
            world.InsidePlace == VillagePlace.None && world.CanStand(world.PlayerXmm, world.PlayerZmm),
            area + "-revisit-cannot-teleport-into-a-village-room");
        check(!world.TryLeavePlace() && world.Progression.SaveString() == save && world.ComputeWorldHash() == hash,
            area + "-revisit-rejected-room-transition-is-atomic");
    }

    private static ArenaSimulation LegacyVillageWithSmithy()
    {
        // Explicit setup fixture: house construction is covered by VillageBuildingSiteTests; all movement below is Core Step.
        var progress = CharacterProgression.CreateEntryProfile();
        if (!progress.EnterVillage()) throw new InvalidOperationException("Legacy village fixture unavailable");
        progress.UseCombatV2();
        progress.Houses.Complete(VillagePlace.Smithy);
        return new ArenaSimulation(33, LoadOrThrow(progress.SaveString()), BigInteger.One, LootCatalog.Version2);
    }

    private static ArenaSimulation RevisitedCourt()
    {
        var village = LegacyVillageWithSmithy();
        HunterEncounterTests.Move(village, 0, -24000);
        var court = village.TryTraversePassage();
        if (court == null || !court.InCourt) throw new InvalidOperationException("Village court passage unavailable");
        return court;
    }

    private static void ReturningAschbeterUsesOrdinaryLoot(Action<bool, string> check)
    {
        int drops = 0;
        for (ulong seed = 1; seed <= 64; seed++)
        {
            var legacy = CharacterProgression.CreateEntryProfile();
            if (!legacy.EnterVillage()) throw new InvalidOperationException("Legacy village fixture unavailable");
            legacy.UseCombatV2();
            var village = new ArenaSimulation(seed, LoadOrThrow(legacy.SaveString()), BigInteger.One, LootCatalog.Version2);
            HunterEncounterTests.Move(village, 0, -24000);
            var court = village.TryTraversePassage();
            check(court != null && court.InCourt && court.Progression.EntryAct == 2 && court.Aschbeter != null,
                "court-legacy-village-spawns-aschbeter");
            court.Aschbeter.RestoreLife(0);
            court.Step();
            var expected = LootCatalog.Version2.Generate(seed, BigInteger.One, court.CurrentTick,
                ArenaSimulation.AschbeterLootId, 0, court.Progression.LootOrdinal);
            // Ordinary white gear now uses the same deterministic second roll as a roaming ghoul.
            if (expected?.Rarity == ItemRarity.Normal && (new DeterministicRng(expected.StableHash ^ 0x44524F5032UL).Next64() & 1UL) != 0)
                expected = null;
            if (expected != null) drops++;
            check(court.GroundLoot.SingleOrDefault()?.Item?.Token() == expected?.Token() &&
                court.Progression.TotalExperience == 160, "court-aschbeter-revisit-is-ordinary-loot");
            var loaded = LoadOrThrow(court.SaveHealthCheckpoint());
            var restored = new ArenaSimulation(seed, loaded, BigInteger.One, LootCatalog.Version2);
            check(restored.ResumeHealthCheckpoint() && restored.InCourt && restored.Aschbeter == null &&
                restored.GroundLoot.SingleOrDefault()?.Item?.Token() == expected?.Token(),
                "court-revisit-pending-drop-and-defeat-survive-reload");
        }
        check(drops > 0 && drops < 64, "court-revisit-normal-loot-is-neither-guaranteed-nor-disabled");
    }

    private static void LayoutIsSoundAndConnected(Action<bool, string> check)
    {
        check(CourtLayout.CanStand(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm) && CourtLayout.CanStand(CourtLayout.ExitXmm, CourtLayout.ExitZmm),
            "court-layout-spawn-and-exit-free");
        long[] route = CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, CourtLayout.ExitXmm, CourtLayout.ExitZmm);
        check(route.Length > 2 * 300 && route.Length < 2 * 2000, "court-layout-portal-to-tower-on-foot");
        check(Enumerable.Range(0, route.Length / 2).All(i => CourtLayout.CanStand(route[2 * i], route[2 * i + 1])), "court-layout-route-on-free-cells");
        check(!CourtLayout.CanStand(0, -45000) && !CourtLayout.CanStand(60000, 0) && !CourtLayout.CanStand(0, 80000), "court-layout-ends-at-walls-and-edges");
        check(CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, 0, -45000).Length == 0, "court-layout-no-route-into-walls");
        long portal = CourtLayout.HeightMm(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm), yard = CourtLayout.HeightMm(0, 0), bell = CourtLayout.HeightMm(1500, 55000);
        check(portal > 900 && portal < 1600 && Math.Abs(yard) < 400 && bell > 900 && bell < 1600, "court-layout-heights-terrace-yard-and-bell-court");
        foreach (CourtTrace trace in CourtLore.Traces)
            check(NearestFreeCell(trace).Length == 2, "court-layout-trace-in-reach-" + trace.Id);
        check(CourtLore.Traces.Select(t => t.Id).SequenceEqual(Enumerable.Range(0, 8)) && CourtLore.Traces.All(t => t.Text.Length > 60 && t.Text.Length < 420),
            "court-lore-eight-authored-traces");
        check(CourtLore.Traces.All(t => { long[] spot = NearestFreeCell(t); return spot.Length == 2 &&
            DistanceSquared(spot[0], spot[1], CourtLayout.ExitXmm, CourtLayout.ExitZmm) > ArenaSimulation.PassageRadiusMm * ArenaSimulation.PassageRadiusMm; }),
            "court-lore-every-trace-readable-outside-the-passage");
    }

    private static ArenaSimulation ClearedCrypt(ulong seed)
    {
        var crypt = new ArenaSimulation(seed, CharacterProgression.CreateEntryProfile(), BigInteger.One, LootCatalog.Version1);
        foreach (var enemy in crypt.Monsters) { enemy.Xmm = 1000; enemy.Zmm = 0; enemy.Health = 1; }
        crypt.ActivateSkill(3);
        while (crypt.LootOnGround) if (!crypt.TryCollectLoot()) throw new Exception("crypt loot out of reach");
        return crypt;
    }

    private static CharacterProgression LoadOrThrow(string save)
    {
        if (!CharacterProgression.TryLoad(save, out var p)) throw new Exception("court save refused");
        return p;
    }

    /// <summary>The free cell nearest to a trace that the spawn reaches, as {x, z}; empty when none lies within its reach.</summary>
    internal static long[] NearestFreeCell(CourtTrace trace)
    {
        long best = long.MaxValue; long[] found = new long[0];
        for (long x = trace.Xmm - trace.RadiusMm; x <= trace.Xmm + trace.RadiusMm; x += CourtLayout.CellMm)
            for (long z = trace.Zmm - trace.RadiusMm; z <= trace.Zmm + trace.RadiusMm; z += CourtLayout.CellMm)
            {
                long cx = x - ((x - CourtLayout.MinXmm) % CourtLayout.CellMm + CourtLayout.CellMm) % CourtLayout.CellMm + CourtLayout.CellMm / 2;
                long cz = z - ((z - CourtLayout.MinZmm) % CourtLayout.CellMm + CourtLayout.CellMm) % CourtLayout.CellMm + CourtLayout.CellMm / 2;
                long d = DistanceSquared(cx, cz, trace.Xmm, trace.Zmm);
                if (d >= best || d > (trace.RadiusMm - 300) * (trace.RadiusMm - 300) || !CourtLayout.CanStand(cx, cz)) continue;
                // Never within the Aschbeter's strike: his trace is read from a few steps away.
                if (DistanceSquared(cx, cz, AschbeterState.StartXmm, AschbeterState.StartZmm) < AschbeterSafeMm * AschbeterSafeMm) continue;
                if (CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, cx, cz).Length == 0) continue;
                best = d; found = new[] { cx, cz };
            }
        return found;
    }

    /// <summary>
    /// Walk the route the layout gives, as a player would with the stick: aim a little ahead on the way, step one tick at a
    /// time and let the rules decide every move. True once within <paramref name="stopMm"/> of the goal; the default is one
    /// step of 620 mm, because a goal next to an obstacle cannot be overshot and approached from the far side.
    /// </summary>
    /// <summary>How far the walkers keep from the living Aschbeter: beyond his strike (2.12 m) with a step to spare.</summary>
    internal const long AschbeterSafeMm = 2800;
    /// <summary>How far a way keeps from him while it passes: still beyond his strike, a little closer than a place to stand.</summary>
    internal const long AschbeterPassMm = 2400;

    /// <summary>The layout's way, round the living Aschbeter where he stands now.</summary>
    internal static long[] RouteFor(ArenaSimulation w, long x, long z)
    {
        var a = w.Aschbeter;
        return a == null || a.Down ? CourtLayout.Route(w.PlayerXmm, w.PlayerZmm, x, z)
            : CourtLayout.Route(w.PlayerXmm, w.PlayerZmm, x, z, a.Xmm, a.Zmm, AschbeterPassMm);
    }

    internal static bool WalkTo(ArenaSimulation w, long x, long z, int limit, long stopMm = 650)
    {
        long[] route = RouteFor(w, x, z);
        if (route.Length == 0) return false;
        int points = route.Length / 2, index = 0, stuck = 0;
        long lastX = w.PlayerXmm, lastZ = w.PlayerZmm;
        for (int tick = 0; tick < limit; tick++)
        {
            if (DistanceSquared(w.PlayerXmm, w.PlayerZmm, x, z) <= stopMm * stopMm) { w.SetMoveInput(0, 0); return true; }
            // He shuffles after the wanderer: the way is planned round him again every few steps.
            if (tick > 0 && tick % 8 == 0 && w.Aschbeter != null && !w.Aschbeter.Down)
            {
                long[] again = RouteFor(w, x, z);
                if (again.Length > 0) { route = again; points = route.Length / 2; index = 0; }
            }
            while (index < points - 1 && DistanceSquared(w.PlayerXmm, w.PlayerZmm, route[2 * index], route[2 * index + 1]) < 700L * 700L) index++;
            int aim = Math.Min(points - 1, index + (stuck > 2 ? 0 : 2));
            long dx = route[2 * aim] - w.PlayerXmm, dz = route[2 * aim + 1] - w.PlayerZmm;
            long scale = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dz)));
            w.SetMoveInput(dx * 10000 / scale, dz * 10000 / scale);
            w.Step();
            stuck = w.PlayerXmm == lastX && w.PlayerZmm == lastZ ? stuck + 1 : 0;
            lastX = w.PlayerXmm; lastZ = w.PlayerZmm;
        }
        w.SetMoveInput(0, 0);
        return false;
    }

    /// <summary>The save's FNV-1a seal over a deliberately altered payload, so only the altered field can make a load fail.</summary>
    private static string Resign(string payload)
    {
        ulong hash = 14695981039346656037UL;
        unchecked { foreach (byte value in Encoding.UTF8.GetBytes(payload)) { hash ^= value; hash *= 1099511628211UL; } }
        return payload + "|" + hash.ToString("X16", CultureInfo.InvariantCulture);
    }

    private static long DistanceSquared(long ax, long az, long bx, long bz) { long dx = ax - bx, dz = az - bz; return dx * dx + dz * dz; }

    private static void Teleport(ArenaSimulation w, long x, long z)
    {
        foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, x);
        foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, z);
    }
}
