using System;
using System.Linq;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

internal static class RoadReportTests
{
    private const ulong Seed = 123;

    public static void Run(Action<bool, string> check)
    {
        var village = VillageBeforeMeeting(check);
        string checkpoint = village.Progression.SaveString();
        CheckEncounterBounds(check, checkpoint);
        CheckNoRelay(check, checkpoint);
        CheckUnwitnessedDeath(check);
        CheckLegacyWitness(check);
        CheckRefutedClaimAtMeeting(check);
        CheckRescueAndCampAtGreeting(check);
        CheckRefusalAndTheftAtGreeting(check);
        CheckRefutedAfterReport(check, checkpoint);
        CheckReplay(check, Restore(checkpoint), "NMF4");

        // Exercise an actual NMF2 save with an admitted non-default guard controller.
        var registry = NpcForgeState.Registry;
        var guard = registry.BindNew("guard");
        var next = new ControllerArtifact(guard.Archetype, "tests.road-report.guard", 1, guard.Rules);
        if (!registry.TryRestore("guard", next.ControllerId, next.Version, next.Hash, out _))
        {
            var wait = new ObservationFrame(ActionSet.Of(ForgeAction.Wait), Array.Empty<Observation>());
            var receipt = ControllerAdmission.Run(next, "tests.road-report", new[] { new RegressionCase(wait, ForgeAction.Wait) });
            registry.Register(next, next.Hash, receipt, false);
        }
        check(village.TryMigrateNpcController("dorn", next.ControllerId, next.Version, next.Hash),
            "report-nmf2-admitted-migration-before-meeting");
        CheckReplay(check, village, "NMF4");
        // Complete real pre-feature checkpoints from c600181d, one with the registered guard migration.
        foreach (string format in new[] { "NMF1", "NMF2" })
        {
            var historical = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "road-before-meeting-" + format + ".txt"));
            var restored = Restore(historical);
            check(restored.Progression.SaveString() == historical, "historical-road-checkpoint-" + format);
            CheckReplay(check, restored, format);
        }
    }

    private static ArenaSimulation VillageBeforeMeeting(Action<bool, string> check, ArenaSimulation road = null)
    {
        road = road ?? HunterEncounterTests.Road(Seed, enableForge: true);
        HunterEncounterTests.Move(road, 0, 3000);
        for (int tick = 0; tick < 700 && !road.Progression.Road.Rescued && !road.GameOver; tick++)
            HunterEncounterTests.FightTick(road, true);
        check(road.Progression.Road.Rescued, "report-real-hunter-rescue");
        var ledger = road.Progression.Social;
        var archive = ledger.Forge.Archive;
        var rescue = archive.Events.Single(e => e.Kind == MemoryKind.Rescue);
        var witness = archive.Get("road.traveler").Knowledge(rescue.Id);
        check(witness != null && witness.Origin == KnowledgeOrigin.Witnessed &&
            archive.Get("hunter").Knowledge(rescue.Id)?.Origin == KnowledgeOrigin.Self,
            "report-an-eyewitness-and-a-rescued-hunter-know-the-original-event");
        check(rescue.Id != (ulong)ledger.RoadEventId(RoadFact.Rescue),
            "report-fixture-distinguishes-forge-id-from-road-ordinal");

        HunterEncounterTests.Move(road, 0, ArenaSimulation.ReturnPassageZmm);
        var traveler = road.Progression.Road;
        for (int tick = 0; tick < 1500; tick++)
        {
            if (traveler.TravelerRegion == 2 && Math.Abs(traveler.TravelerX + 5500) < 200 &&
                Math.Abs(traveler.TravelerZ + 6000) < 200 && traveler.Age % 100 == 99)
            {
                // Earlier village conversations may already have delivered camp news; this gate owns road delivery.
                check(road.CurrentAreaId == 3 && !archive.Acquisitions.Any(k => k.Event.Id == rescue.Id && k.Origin == KnowledgeOrigin.Reported) &&
                    Enumerable.Range(0, 3).All(id => ledger.RoadKnowledge(id, RoadFact.Rescue) == 0),
                    "report-no-offscreen-village-delivery-while-player-on-road");
                return road.TryTraversePassage() ?? throw new Exception("Road return passage rejected");
            }
            road.Step();
        }
        throw new Exception("The eyewitness never reached the village");
    }

    private static ArenaSimulation Restore(string checkpoint)
    {
        if (!CharacterProgression.TryLoad(checkpoint, out var progress))
            throw new Exception("Road-report save rejected");
        return new ArenaSimulation(Seed, progress, BigInteger.One, LootCatalog.Version1);
    }

    private static void CheckEncounterBounds(Action<bool, string> check, string checkpoint)
    {
        foreach (string condition in new[] { "visible", "distance", "wall", "other-region", "downed", "before-meeting" })
        {
            var world = Restore(checkpoint);
            var traveler = world.Progression.Road;
            var mara = world.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
            traveler.TravelerX = -5500;
            traveler.TravelerZ = -6000;
            mara.Xmm = traveler.TravelerX + (condition == "distance" ? 2401 : 2400);
            mara.Zmm = traveler.TravelerZ;
            switch (condition)
            {
                case "wall":
                    // Walkable points straddling the north-east corner of the supply hall.
                    traveler.TravelerX = -10800; traveler.TravelerZ = -5650;
                    mara.Xmm = -9250; mara.Zmm = -7200;
                    break;
                case "other-region": traveler.TravelerRegion = 3; break;
                case "downed": mara.Memory.Health = 0; mara.Memory.RecoveryTicks = 25; break;
                case "before-meeting": traveler.Age--; break;
            }
            world.Step();
            if (condition == "wall")
            {
                long dx = mara.Xmm - traveler.TravelerX, dz = mara.Zmm - traveler.TravelerZ;
                check(EntryWorldLayout.CanStand(traveler.TravelerX, traveler.TravelerZ) &&
                    EntryWorldLayout.CanStand(mara.Xmm, mara.Zmm) && dx * dx + dz * dz <= 2400L * 2400 &&
                    !EntryWorldLayout.HasSight(traveler.TravelerX, traveler.TravelerZ, mara.Xmm, mara.Zmm),
                    "report-wall-alone-blocks-sight-in-speaking-range");
            }
            var ledger = world.Progression.Social;
            ulong id = ledger.Forge.Archive.Events.Single(e => e.Kind == MemoryKind.Rescue).Id;
            var known = mara.Mind.Knowledge(id);
            check((condition == "visible" ? known?.Origin == KnowledgeOrigin.Reported : known == null) &&
                ledger.RoadKnowledge(mara.Id, RoadFact.Rescue) == (condition == "visible" ? 6 : 0),
                "report-real-meeting-only-" + condition);
        }
    }

    private static void CheckNoRelay(Action<bool, string> check, string checkpoint)
    {
        var world = Restore(checkpoint);
        var ledger = world.Progression.Social;
        var traveler = world.Progression.Road;
        var mara = world.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
        var dorn = world.Npcs.Single(n => n.Id == 2);
        mara.Xmm = traveler.TravelerX; mara.Zmm = traveler.TravelerZ;
        dorn.Xmm = 0; dorn.Zmm = 14000;
        world.Step();
        var archive = ledger.Forge.Archive;
        ulong id = archive.Events.Single(e => e.Kind == MemoryKind.Rescue).Id;
        var report = mara.Mind.Knowledge(id);
        check(report != null && !report.IsFact && report.Origin == KnowledgeOrigin.Reported &&
            dorn.Mind.Knowledge(id) == null && ledger.RoadRumor(dorn.Id) == "",
            "report-no-omniscience-for-absent-guard");
        check(!archive.Report("mara", "dorn", id, ledger.Forge.ProcessedTicks) &&
            dorn.Mind.Knowledge(id) == null && mara.Mind.Knowledge(id) == report,
            "report-no-relay-laundering");
    }

    private static ArenaSimulation ReturnAfterHunterDeath(bool enableForge, bool distantWitness = false, bool robCorpse = false)
    {
        var road = HunterEncounterTests.Road(Seed, enableForge);
        if (distantWitness) road.Progression.Road.TravelerX = 25000;
        HunterEncounterTests.Move(road, 0, 0);
        for (int tick = 0; tick < 400 && road.Progression.Road.HunterHealth > 0; tick++) road.Step();
        if (road.Progression.Road.HunterHealth != 0) throw new Exception("Road encounter did not resolve");
        if (robCorpse)
        {
            HunterEncounterTests.Move(road, HunterEncounter.HunterX, HunterEncounter.HunterZ);
            if (!road.InteractHunter(true).Accepted) throw new Exception("Real corpse interaction rejected");
        }
        HunterEncounterTests.Move(road, 0, ArenaSimulation.ReturnPassageZmm);
        return road.TryTraversePassage() ?? throw new Exception("Road return passage rejected");
    }

    private static NpcAgent MeetMara(ArenaSimulation village)
    {
        var traveler = village.Progression.Road;
        var mara = village.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
        for (int tick = 0; tick < 1000; tick++)
        {
            village.Step();
            long dx = mara.Xmm - traveler.TravelerX, dz = mara.Zmm - traveler.TravelerZ;
            if (traveler.TravelerRegion == 2 && traveler.Age % 100 == 0 && mara.Memory.Health > 0 &&
                dx * dx + dz * dz <= 2400L * 2400 &&
                EntryWorldLayout.HasSight(traveler.TravelerX, traveler.TravelerZ, mara.Xmm, mara.Zmm))
                return mara;
        }
        throw new Exception("The returning traveler did not meet Mara");
    }

    private static void CheckUnwitnessedDeath(Action<bool, string> check)
    {
        var village = ReturnAfterHunterDeath(enableForge: true, distantWitness: true);
        var ledger = village.Progression.Social;
        var death = ledger.Forge.Archive.Events.Single(e => e.Kind == MemoryKind.Death);
        var mara = MeetMara(village);
        check(ledger.Forge.Archive.Get("road.traveler").Knowledge(death.Id) == null &&
            mara.Mind.Knowledge(death.Id) == null && ledger.RoadKnowledge(mara.Id, RoadFact.Death) == 0,
            "report-a-real-meeting-cannot-convey-an-unwitnessed-death");
        NearPlayer(village, mara);
        check(village.InteractNpc(mara.Id, NpcAction.Greet).Accepted &&
            !LivingChronicle.VisibleToPlayer(village.Progression).Any(e => e.EventId == death.Id) &&
            !village.Progression.TryGetSection("chronicle.v1", out _),
            "living-encounters-unwitnessed-death-stays-hidden-after-real-greeting");
    }

    private static void CheckLegacyWitness(Action<bool, string> check)
    {
        var oldVillage = ReturnAfterHunterDeath(enableForge: false);
        var oldLedger = oldVillage.Progression.Social;
        var oldDorn = oldVillage.Npcs.Single(n => n.Id == 2);
        oldDorn.Xmm = 0; oldDorn.Zmm = 14000;
        for (int tick = 0; tick < 1000 && oldLedger.RoadKnowledge(1, RoadFact.Death) == 0; tick++)
            oldVillage.Step();
        string heard = oldLedger.RoadRumor(1);
        string oldSave = oldVillage.Progression.SaveString();
        check(heard.Length > 0 && oldLedger.RoadKnowledge(4, RoadFact.Death) == 1 &&
            oldLedger.RoadRumor(2) == "" && oldLedger.Forge == null,
            "report-legacy-witness-and-already-informed-merchant-before-migration");
        if (!CharacterProgression.TryLoad(oldSave, out var progress)) throw new Exception("Legacy road save rejected");
        check(progress.SaveString() == oldSave, "report-legacy-save-roundtrips-before-opt-in");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(Seed, progress, BigInteger.One, LootCatalog.Version1);
        var traveler = progress.Road;
        var dorn = village.Npcs.Single(n => n.Id == 2);
        dorn.Xmm = traveler.TravelerX; dorn.Zmm = traveler.TravelerZ;
        do { village.Step(); } while (traveler.Age % 100 != 0);
        check(progress.Social.RoadRumor(1) == heard &&
            !progress.Social.Forge.Archive.Events.Any(e => e.Context.StartsWith("road.fact.", StringComparison.Ordinal)),
            "report-migration-preserves-existing-rumor-without-inventing-history");
        dorn.Xmm = village.PlayerXmm + 1000; dorn.Zmm = village.PlayerZmm;
        var greeting = village.InteractNpc(dorn.Id, NpcAction.Greet);
        check(greeting.Accepted && greeting.FollowupSpeech == SpeechLine.None && progress.Social.RoadRumor(dorn.Id) == "" &&
            !dorn.Mind.Known.Any(k => k.Origin == KnowledgeOrigin.Reported),
            "report-migrated-witness-cannot-start-an-untraceable-rumor");
        var mara = village.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
        NearPlayer(village, mara);
        var legacyGreeting = village.InteractNpc(mara.Id, NpcAction.Greet);
        check(legacyGreeting.Accepted && legacyGreeting.Text.Contains(heard) &&
            LivingChronicle.VisibleToPlayer(progress).Count == 0 &&
            !progress.TryGetSection("chronicle.v1", out _),
            "living-encounters-legacy-rumor-does-not-invent-an-archive-receipt");
    }

    private static void CheckRefutedClaimAtMeeting(Action<bool, string> check)
    {
        var village = ReturnAfterHunterDeath(enableForge: true);
        var ledger = village.Progression.Social;
        var archive = ledger.Forge.Archive;
        var refusal = archive.Events.Single(e => e.Kind == MemoryKind.Quest && e.Target == "hunter");
        var death = archive.Events.Single(e => e.Kind == MemoryKind.Death);
        ulong tick = ledger.Forge.ProcessedTicks;
        // Arrange a valid archived refutation before the first meeting. The real report must respect it.
        check(archive.Learn("mara", refusal.Id, KnowledgeOrigin.Suspected, "mara", tick) &&
            archive.Learn("mara", refusal.Id, KnowledgeOrigin.Refuted, "mara", tick),
            "report-merchant-has-refuted-the-higher-priority-claim");
        var mara = MeetMara(village);
        check(ledger.RoadKnowledge(mara.Id, RoadFact.RefusedHelp) == 0 &&
            mara.Mind.Knowledge(refusal.Id).Origin == KnowledgeOrigin.Refuted &&
            ledger.RoadKnowledge(mara.Id, RoadFact.Death) == 6 && mara.Mind.Knowledge(death.Id)?.Origin == KnowledgeOrigin.Reported &&
            NpcSpeech.Rumor(ledger, mara.Id) == SpeechLine.RumorDeath,
            "report-first-meeting-falls-through-to-the-highest-admissible-fact");
        // Existing real combat, witness, return passage and meeting above are the fixture.
        check(!LivingChronicle.VisibleToPlayer(village.Progression).Any(e => e.EventId == death.Id),
            "living-encounters-death-hidden-before-conversation");
        mara.Xmm = village.PlayerXmm + 10000;
        mara.Zmm = village.PlayerZmm;
        mara.InteractionCooldownTicks = 0;
        check(!village.InteractNpc(mara.Id, NpcAction.Greet).Accepted &&
            !LivingChronicle.VisibleToPlayer(village.Progression).Any(e => e.EventId == death.Id),
            "living-encounters-out-of-range-does-not-learn");
        mara.Xmm = village.PlayerXmm + 1000;
        var spoken = village.InteractNpc(mara.Id, NpcAction.Greet);
        check(spoken.Accepted && spoken.Text.Contains("Ein Jaeger wurde auf der Aschestrasse"),
            "living-encounters-actual-death-rumor-spoken");
        var visible = LivingChronicle.VisibleToPlayer(village.Progression);
        check(visible.Count(e => e.EventId == death.Id && e.Origin == ChronicleOrigin.Heard &&
            !e.ConfirmedByPlayer && e.RegionId == RegionNetwork.Aschenstrasse &&
            e.TextKey == "chronicle.road.death" && e.SourceNpcId == "mara" &&
            e.KnowledgeOrigin == KnowledgeOrigin.Reported &&
            e.KnowledgeSequence == mara.Mind.Knowledge(death.Id).Sequence) == 1,
            "living-encounters-spoken-death-records-source-once");
        check(visible.All(e => e.EventId != refusal.Id),
            "living-encounters-refuted-accusation-not-exposed");
        mara.InteractionCooldownTicks = 0;
        check(village.InteractNpc(mara.Id, NpcAction.Greet).Accepted &&
            LivingChronicle.VisibleToPlayer(village.Progression).Count(e => e.EventId == death.Id) == 1,
            "living-encounters-repeated-conversation-idempotent");
        string saved = village.Progression.SaveString();
        var restored = Restore(saved);
        check(restored.Progression.SaveString() == saved &&
            LivingChronicle.VisibleToPlayer(restored.Progression).Count(e => e.EventId == death.Id &&
                e.SourceNpcId == "mara" && e.Origin == ChronicleOrigin.Heard) == 1,
            "living-encounters-canonical-reload-preserves-hearsay");
    }

    // Arrange only conversational proximity; every fact, report, action and receipt uses its real Core owner.
    private static void NearPlayer(ArenaSimulation world, NpcAgent npc)
    {
        npc.Xmm = world.PlayerXmm + 1000;
        npc.Zmm = world.PlayerZmm;
        npc.InteractionCooldownTicks = 0;
    }

    private static void CheckRescueAndCampAtGreeting(Action<bool, string> check)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        progress.EnterVillage();
        progress.Social.EnableForge();
        var start = new ArenaSimulation(Seed, progress, BigInteger.One, LootCatalog.Version1);
        check(start.CompleteArrivalScene(), "living-encounters-camp-fixture-witnesses-arrival");
        NearPlayer(start, start.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId));
        check(start.DonateCampRation().Accepted, "living-encounters-camp-fixture-gives-real-ration");
        ulong donationId = progress.Social.Forge.Archive.Events.Single(e => e.Context == "camp.donation").Id;
        NearPlayer(start, start.Npcs.Single(n => n.Id == 0));
        check(start.ActOnHunger(HungerAction.HearIlyan).Accepted,
            "living-encounters-camp-fixture-hears-real-road-clue");
        HunterEncounterTests.Move(start, 0, ArenaSimulation.PassageZmm);
        var road = start.TryTraversePassage() ?? throw new Exception("Camp-to-road passage rejected");
        var village = VillageBeforeMeeting(check, road);
        var mara = MeetMara(village);
        var ledger = village.Progression.Social;
        var rescue = ledger.Forge.Archive.Events.Single(e => e.Kind == MemoryKind.Rescue);
        var known = mara.Mind.Knowledge(rescue.Id);
        check(rescue.Id != (ulong)ledger.RoadEventId(RoadFact.Rescue) &&
            known?.Origin == KnowledgeOrigin.Reported &&
            !LivingChronicle.VisibleToPlayer(village.Progression).Any(e => e.EventId == rescue.Id),
            "living-encounters-real-rescue-is-not-automatic-player-knowledge");
        NearPlayer(village, mara);
        var spoken = village.InteractNpc(mara.Id, NpcAction.Greet);
        var entries = LivingChronicle.VisibleToPlayer(village.Progression);
        check(spoken.Accepted && spoken.FollowupSpeech == SpeechLine.RumorRescue &&
            spoken.Text.Contains(ledger.RoadRumor(mara.Id)) &&
            spoken.ChronicleTextKey == "chronicle.camp.donation" && spoken.ChronicleEventId == donationId &&
            entries.Any(e => e.EventId == donationId && e.Origin == ChronicleOrigin.Performed) &&
            entries.Any(e => e.EventId == donationId && e.Origin == ChronicleOrigin.Heard && e.SourceNpcId == "mara") &&
            entries.Count(e => e.EventId == rescue.Id && e.Origin == ChronicleOrigin.Heard &&
                !e.ConfirmedByPlayer && e.RegionId == RegionNetwork.Aschenstrasse &&
                e.TextKey == "chronicle.road.rescue" && e.SourceNpcId == "mara" &&
                e.KnowledgeOrigin == KnowledgeOrigin.Reported && e.KnowledgeSequence == known.Sequence) == 1 &&
            entries.All(e => e.EventId != rescue.Id || e.Origin != ChronicleOrigin.Performed),
            "living-encounters-one-greeting-preserves-camp-and-exact-road-hearsay");
        string saved = village.Progression.SaveString();
        var restored = Restore(saved);
        check(restored.Progression.SaveString() == saved &&
            LivingChronicle.VisibleToPlayer(restored.Progression).Count(e => e.Origin == ChronicleOrigin.Heard &&
                (e.EventId == rescue.Id || e.EventId == donationId)) == 2,
            "living-encounters-camp-and-road-hearings-cold-reload-together");
    }

    private static void CheckRefusalAndTheftAtGreeting(Action<bool, string> check)
    {
        foreach (bool theft in new[] { false, true })
        {
            var village = ReturnAfterHunterDeath(enableForge: true, robCorpse: theft);
            var mara = MeetMara(village);
            var ledger = village.Progression.Social;
            var archive = ledger.Forge.Archive;
            var fact = theft ? RoadFact.CorpseTheft : RoadFact.RefusedHelp;
            var ev = archive.Events.Single(e => e.Target == "hunter" &&
                e.Kind == (theft ? MemoryKind.Theft : MemoryKind.Quest));
            var roadIds = archive.Events.Where(e => e.Context.StartsWith("road.fact.", StringComparison.Ordinal))
                .Select(e => e.Id).ToArray();
            var known = mara.Mind.Knowledge(ev.Id);
            string key = theft ? "chronicle.road.theft" : "chronicle.road.refused";
            check(ledger.RoadKnowledge(4, fact) == 1 && known?.Origin == KnowledgeOrigin.Reported &&
                !LivingChronicle.VisibleToPlayer(village.Progression).Any(e => roadIds.Contains(e.EventId)),
                "living-encounters-unspoken-road-acts-stay-hidden-" + fact);
            int factCount = ledger.RoadEventCount;
            int sourceCount = archive.Acquisitions.Count(k => roadIds.Contains(k.Event.Id));
            var coins = ledger.Coins;
            NearPlayer(village, mara);
            var spoken = village.InteractNpc(mara.Id, NpcAction.Greet);
            var heard = LivingChronicle.VisibleToPlayer(village.Progression).Where(e => roadIds.Contains(e.EventId)).ToArray();
            check(spoken.Accepted && spoken.FollowupSpeech == (theft ? SpeechLine.RumorTheft : SpeechLine.RumorRefused) &&
                spoken.Text.Contains(ledger.RoadRumor(mara.Id)) && heard.Length == 1 &&
                heard[0].EventId == ev.Id && heard[0].TextKey == key &&
                heard[0].Origin == ChronicleOrigin.Heard && !heard[0].ConfirmedByPlayer &&
                heard[0].SourceNpcId == "mara" && heard[0].KnowledgeOrigin == KnowledgeOrigin.Reported &&
                heard[0].KnowledgeSequence == known.Sequence && heard[0].RegionId == RegionNetwork.Aschenstrasse &&
                ledger.RoadEventCount == factCount && ledger.Coins == coins &&
                archive.Acquisitions.Count(k => roadIds.Contains(k.Event.Id)) == sourceCount,
                "living-encounters-only-the-spoken-road-fact-is-heard-without-new-effects-" + fact);
            string saved = village.Progression.SaveString();
            var restored = Restore(saved);
            check(restored.Progression.SaveString() == saved &&
                LivingChronicle.VisibleToPlayer(restored.Progression).Count(e => e.EventId == ev.Id &&
                    e.Origin == ChronicleOrigin.Heard && e.KnowledgeSequence == known.Sequence) == 1,
                "living-encounters-road-hearing-roundtrips-" + fact);
        }
    }

    private static void CheckRefutedAfterReport(Action<bool, string> check, string checkpoint)
    {
        var village = Restore(checkpoint);
        var mara = MeetMara(village);
        var archive = village.Progression.Social.Forge.Archive;
        var rescue = archive.Events.Single(e => e.Kind == MemoryKind.Rescue);
        var report = mara.Mind.Knowledge(rescue.Id);
        string beforeGreeting = village.Progression.SaveString();
        // A real acquisition supersedes the already delivered report; the legacy road ordinal remains stale.
        check(report?.Origin == KnowledgeOrigin.Reported &&
            archive.Learn("mara", rescue.Id, KnowledgeOrigin.Refuted, "mara", village.Progression.Social.Forge.ProcessedTicks),
            "living-encounters-reported-rescue-can-be-refuted-before-player-hears-it");
        NearPlayer(village, mara);
        check(village.InteractNpc(mara.Id, NpcAction.Greet).Accepted &&
            !LivingChronicle.VisibleToPlayer(village.Progression).Any(e => e.EventId == rescue.Id),
            "living-encounters-stale-road-ledger-cannot-admit-refuted-current-knowledge");

        var heardWorld = Restore(beforeGreeting);
        var speaker = heardWorld.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
        NearPlayer(heardWorld, speaker);
        check(heardWorld.InteractNpc(speaker.Id, NpcAction.Greet).Accepted &&
            LivingChronicle.VisibleToPlayer(heardWorld.Progression).Any(e => e.EventId == rescue.Id &&
                e.Origin == ChronicleOrigin.Heard && e.KnowledgeSequence == report.Sequence),
            "living-encounters-hearing-precedes-later-refutation");
        var heardArchive = heardWorld.Progression.Social.Forge.Archive;
        check(heardArchive.Learn("mara", rescue.Id, KnowledgeOrigin.Refuted, "mara",
            heardWorld.Progression.Social.Forge.ProcessedTicks), "living-encounters-later-refutation-recorded");
        string saved = heardWorld.Progression.SaveString();
        var restored = Restore(saved);
        var history = LivingChronicle.VisibleToPlayer(restored.Progression).Where(e => e.EventId == rescue.Id).ToArray();
        check(restored.Progression.SaveString() == saved &&
            restored.Progression.Social.Forge.Archive.Get("mara").Knowledge(rescue.Id).Origin == KnowledgeOrigin.Refuted &&
            history.Length == 1 && history[0].Origin == ChronicleOrigin.Heard && !history[0].ConfirmedByPlayer &&
            history[0].KnowledgeOrigin == KnowledgeOrigin.Reported && history[0].KnowledgeSequence == report.Sequence &&
            history[0].SourceNpcId == "mara",
            "living-encounters-later-refutation-preserves-historical-hearing-on-cold-load");
    }

    private static void CheckReplay(Action<bool, string> check, ArenaSimulation world, string format)
    {
        var ledger = world.Progression.Social;
        var archive = ledger.Forge.Archive;
        var traveler = world.Progression.Road;
        foreach (var npc in world.Npcs)
        {
            npc.Xmm = traveler.TravelerX + 700;
            npc.Zmm = traveler.TravelerZ;
        }
        string before = world.Progression.SaveString();
        var replay = Restore(before);
        check(archive.Save().StartsWith(format + ".", StringComparison.Ordinal) &&
            replay.Progression.SaveString() == before && replay.ComputeWorldHash() == world.ComputeWorldHash(),
            "report-before-meeting-full-save-replay-" + format);
        var rescue = archive.Events.Single(e => e.Kind == MemoryKind.Rescue);
        var source = archive.Get("road.traveler").Knowledge(rescue.Id);
        int eventCount = archive.Events.Count, roadCount = ledger.RoadEventCount;
        // Both hosts tick the same encounter, one with the actors enumerated in reverse.
        replay.Npcs.Reverse();
        world.Step();
        replay.Step();
        replay.Npcs.Reverse();
        var reports = replay.Progression.Social.Forge.Archive.Acquisitions.Where(k => k.Origin == KnowledgeOrigin.Reported).ToArray();
        check(reports.Length == 3 && reports.Select(k => k.Knower).SequenceEqual(new[] { "ilyan", "mara", "dorn" }),
            "report-simultaneous-encounters-have-stable-npc-id-order-" + format);
        check(reports.All(k => k.Event.Id == rescue.Id && k.Source == source.Knower && k.SourceSequence == source.Sequence &&
            k.LearnedTick == ledger.Forge.ProcessedTicks && !k.IsFact) &&
            archive.Events.Count == eventCount && ledger.RoadEventCount == roadCount,
            "report-same-id-same-source-without-new-event-" + format);
        string after = world.Progression.SaveString();
        check(replay.Progression.SaveString() == after && replay.ComputeWorldHash() == world.ComputeWorldHash(),
            "report-permuted-encounters-have-the-same-world-hash-and-bytes-" + format);
        replay = Restore(after);
        check(replay.Progression.SaveString() == after && replay.ComputeWorldHash() == world.ComputeWorldHash(),
            "report-after-meeting-full-save-replay-" + format);
        var account = (world.Progression.TotalExperience, ledger.Coins, ledger.Provisions, ledger.CampProvisions,
            world.PlayerHealth, traveler.HunterHealth);
        var axes = Enum.GetValues(typeof(RelationshipAxis)).Cast<RelationshipAxis>().ToArray();
        var relations = world.Npcs.SelectMany(n => axes.Select(a => n.Mind.RelationshipTo("player")[a])).ToArray();
        int acquisitions = archive.Acquisitions.Count;
        for (int tick = 0; tick < 99; tick++)
        {
            world.Step();
            replay.Step();
            check(replay.ComputeWorldHash() == world.ComputeWorldHash(), "report-tick-replay-" + format + "-" + tick);
        }
        // Ilyan naturally heals while resting. Compare his health against the same tick without a meeting.
        var withoutMeeting = Restore(world.Progression.SaveString());
        withoutMeeting.Progression.Road.TravelerX = 20000;
        withoutMeeting.Progression.Road.TravelerZ = 15000;
        withoutMeeting.Step();
        world.Step();
        replay.Step();
        var mara = world.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
        long dx = mara.Xmm - traveler.TravelerX, dz = mara.Zmm - traveler.TravelerZ;
        check(traveler.Age % 100 == 0 && dx * dx + dz * dz <= 2400L * 2400 &&
            EntryWorldLayout.HasSight(traveler.TravelerX, traveler.TravelerZ, mara.Xmm, mara.Zmm) &&
            replay.ComputeWorldHash() == world.ComputeWorldHash(), "report-replayed-second-meeting-" + format);
        check(archive.Acquisitions.Count == acquisitions && archive.Events.Count == eventCount && ledger.RoadEventCount == roadCount &&
            relations.SequenceEqual(world.Npcs.SelectMany(n => axes.Select(a => n.Mind.RelationshipTo("player")[a]))) &&
            withoutMeeting.Npcs.Select(n => n.Memory.Health).SequenceEqual(world.Npcs.Select(n => n.Memory.Health)) &&
            account == (world.Progression.TotalExperience, ledger.Coins, ledger.Provisions, ledger.CampProvisions,
                world.PlayerHealth, traveler.HunterHealth),
            "report-no-double-impact-at-next-meeting-" + format);
    }
}
