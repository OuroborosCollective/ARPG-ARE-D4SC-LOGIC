using System;
using System.Collections.Generic;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

/// <summary>
/// Owner decision 2026-12-08 (#179, "2 A"): the court of Aschenwacht stays reachable while Serach's lantern quest runs,
/// also after the journey beyond Aschenzoll has begun. Until now that journey shut the village's court gate for good, and
/// an open quest could never be finished. Without a running quest the gate stays shut exactly as before.
/// </summary>
internal static class SerachCourtReturnTests
{
    private const SerachEmberChoice Speak = SerachEmberChoice.SpeakAndTake;
    private static readonly long[] SerachSpot = { 1000, 55500 }, ChapelDoorSpot = { 0, 62800 }, ChapelInsideSpot = { 125, 64875 };

    public static void Run(Action<bool, string> check)
    {
        var maps = JourneyPilotTests.Maps();

        // Without a running quest nothing changes: no quest, an offer not yet answered, a declined offer.
        foreach (string token in new[] { null, "1,w", "1,d" })
        {
            var idle = VillageAfterJourney(maps, token);
            string label = "court-return-gate-stays-shut-" + (token == null ? "without-quest" : token == "1,w" ? "with-open-offer" : "after-declining");
            VillagePlaceTests.Walk(idle, 0, ArenaSimulation.ReturnPassageZmm);
            check(idle.Progression.Journey.Active && idle.IsVillage && Roundtrip(idle, maps) && !idle.AtVillageCourtGate &&
                idle.TryTraversePassage() == null, label);
        }

        // With the quest accepted the gate opens although the journey has begun.
        var village = VillageAfterJourney(maps, "1,a");
        check(village.Progression.Journey.Active && village.Progression.SerachQuestStatus == "active" && Roundtrip(village, maps),
            "court-return-fixture-is-a-loadable-save");
        VillagePlaceTests.Walk(village, 0, ArenaSimulation.ReturnPassageZmm);
        check(village.AtVillageCourtGate, "court-return-gate-opens-while-the-quest-runs");
        var court = village.TryTraversePassage();
        check(court != null && court.InCourt && court.Progression.Journey.Active && Roundtrip(court, maps),
            "court-return-court-entered-and-saved-with-the-journey-begun");
        if (court == null) return;
        for (int i = 0; i < 30; i++) court.Step();
        check(Roundtrip(court, maps) && !court.GameOver, "court-return-court-ticks-and-saves");

        // A stay in the court without a running quest is no save of this game, whatever the journey says.
        foreach (string forged in new[] { "1,d", "1,w", "1,i" })
            check(!LoadsWithQuest(court, maps, forged), "court-return-forged-stay-rejected-" + forged);

        // The quest moves on, the wanderer leaves and comes back.
        long[] north = SerachEmberTests.Spot(SerachSite.NorthGrave);
        check(Walk(court, north) && court.TryReadSerachNorthGrave() && court.Progression.SerachQuestToken == "2,a,---,0" && Roundtrip(court, maps),
            "court-return-north-grave-read-and-saved");
        check(Walk(court, new[] { CourtLayout.ExitXmm, CourtLayout.ExitZmm }, 1500), "court-return-walks-to-the-tower-door");
        var back = court.TryTraversePassage();
        check(back != null && back.IsVillage && !back.AtVillageCourtGate && back.Progression.SerachQuestToken == "2,a,---,0" && Roundtrip(back, maps),
            "court-return-back-in-the-village");
        if (back == null) return;
        VillagePlaceTests.Walk(back, 0, -18000);
        VillagePlaceTests.Walk(back, 0, ArenaSimulation.ReturnPassageZmm);
        check(back.AtVillageCourtGate, "court-return-gate-opens-again");
        var again = back.TryTraversePassage();
        check(again != null && again.InCourt && Roundtrip(again, maps), "court-return-court-entered-a-second-time");
        if (again == null) return;

        // The quest is finished in the ordinary way: three embers, their names spoken, the reports, the return.
        var states = new List<SerachEmberState>();
        check(Walk(again, SerachEmberTests.Spot(SerachSite.BellGuard)) && again.TryTakeSerachEmber(SerachSite.BellGuard, Speak), "court-return-first-ember");
        states.Add(SerachEmberState.Spoken);
        check(Walk(again, ChapelDoorSpot) && again.TryOpenChildChapel() && Walk(again, ChapelInsideSpot) &&
            again.TryTakeSerachEmber(SerachSite.ChildChapel, Speak), "court-return-second-ember");
        states.Add(SerachEmberState.Spoken);
        check(Walk(again, SerachEmberTests.Spot(SerachSite.OpenGrave)) && again.TryTakeSerachEmber(SerachSite.OpenGrave, Speak), "court-return-third-ember");
        states.Add(SerachEmberState.Spoken);
        check(Walk(again, SerachSpot) && again.CanSpeakToSerach, "court-return-back-at-serach");
        SerachEmberTests.Report(check, again, "court-return-report", states, 0, true);
        check(again.TryAnswerSerachQuest(SerachQuestLine.ReturnGood, SerachQuestAnswer.Complete, out _) &&
            again.Progression.SerachQuestStatus == "completed" && again.Progression.SerachEnding == SerachQuestEnding.Good,
            "court-return-quest-completed-after-the-journey-began");
        // The wanderer still stands in the court: this very save must load.
        check(Roundtrip(again, maps), "court-return-completed-stay-still-loads");

        // After the completion the gate is shut again as before.
        check(Walk(again, new[] { CourtLayout.ExitXmm, CourtLayout.ExitZmm }, 1500), "court-return-leaves-after-the-completion");
        var done = again.TryTraversePassage();
        check(done != null && done.IsVillage && done.Progression.SerachQuestStatus == "completed" && Roundtrip(done, maps),
            "court-return-completed-quest-travels-to-the-village");
        if (done == null) return;
        VillagePlaceTests.Walk(done, 0, -18000);
        VillagePlaceTests.Walk(done, 0, ArenaSimulation.ReturnPassageZmm);
        check(!done.AtVillageCourtGate && done.TryTraversePassage() == null, "court-return-gate-shut-again-after-the-completion");
    }

    /// <summary>
    /// The journey beyond Aschenzoll begun, the wanderer back in the village. Labelled fixture: the long walk back (Aschenzoll,
    /// forest, mill, road) is replaced by the travel call, and the first meeting and the quest choice are written as
    /// RecordSerachMeeting and the offer write them. Everything after that uses the production paths.
    /// </summary>
    private static ArenaSimulation VillageAfterJourney(JourneyMapCatalog maps, string questToken)
    {
        var route = JourneyPilotTests.Enter(maps);
        JourneyPilotTests.Walk(route, route.JourneyGeometry.ReturnX, route.JourneyGeometry.ReturnZ, false);
        var station = route.TryTraversePassage() ?? throw new Exception("court return fixture: station refused");
        if (!CharacterProgression.TryLoad(station.Progression.SaveString(), maps, out var p)) throw new Exception("court return fixture: station save refused");
        p.TravelHunger(2, true);
        if (questToken != null)
        {
            p.Social.EnableForge();
            var forge = p.Social.Forge;
            forge.Ensure("resident.serach", "traveler");
            var meeting = forge.Archive.Append(MemoryKind.Greeting, "player", "resident.serach", forge.ProcessedTicks, 5000, true,
                "serach.first_meeting", new RelationshipChange());
            forge.Archive.Perceive("resident.serach", meeting.Id, KnowledgeOrigin.Self, forge.ProcessedTicks, null);
            p.SetSection(CharacterProgression.SerachQuestSection, questToken);
        }
        var village = new ArenaSimulation(71, p, BigInteger.One, LootCatalog.Version1, maps);
        if (village.ArrivalScenePending) village.CompleteArrivalScene();
        return village;
    }

    private static bool Roundtrip(ArenaSimulation w, JourneyMapCatalog maps)
    {
        string save = w.Progression.SaveString();
        return CharacterProgression.TryLoad(save, maps, out var back) && back.SaveString() == save;
    }

    /// <summary>The same stay in the court with another quest token: does it still load?</summary>
    private static bool LoadsWithQuest(ArenaSimulation court, JourneyMapCatalog maps, string token)
    {
        if (!CharacterProgression.TryLoad(court.Progression.SaveString(), maps, out var p)) return false;
        p.SetSection(CharacterProgression.SerachQuestSection, token);
        return CharacterProgression.TryLoad(p.SaveString(), maps, out _);
    }

    private static bool Walk(ArenaSimulation w, long[] spot, long stopMm = 400) =>
        spot.Length == 2 && CourtTests.WalkTo(w, spot[0], spot[1], 2600, stopMm) && !w.GameOver;
}
