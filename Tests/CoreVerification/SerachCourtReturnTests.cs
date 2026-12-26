using System;
using System.Collections.Generic;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

/// <summary>
/// Owner decisions 2026-12-08: the court of Aschenwacht is reachable at any time, also after the journey beyond Aschenzoll
/// has begun (first only while Serach's lantern quest ran, #271; later the same day: "Spieler kommen jederzeit wieder in den
/// Hof"). Until #271 that journey shut the village's court gate for good, and an open quest could never be finished.
/// </summary>
internal static class SerachCourtReturnTests
{
    private const SerachEmberChoice Speak = SerachEmberChoice.SpeakAndTake;
    private static readonly long[] SerachSpot = { CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm }, ChapelDoorSpot = { 0, 62800 }, ChapelInsideSpot = { 125, 64875 };

    public static void Run(Action<bool, string> check)
    {
        var maps = JourneyPilotTests.Maps();
        LegacyVillageBridge(check, maps);

        // In every state of Serach's quest the gate opens and the court can be saved: no quest, an offer not yet answered,
        // a declined offer.
        foreach (string token in new[] { null, "1,w", "1,d" })
        {
            var idle = VillageAfterJourney(maps, token);
            string label = "court-return-gate-opens-" + (token == null ? "without-quest" : token == "1,w" ? "with-open-offer" : "after-declining");
            VillagePlaceTests.Walk(idle, 0, ArenaSimulation.ReturnPassageZmm);
            check(idle.Progression.Journey.Active && idle.IsVillage && Roundtrip(idle, maps) && idle.AtVillageCourtGate, label);
            var stay = idle.TryTraversePassage();
            check(stay != null && stay.InCourt && Roundtrip(stay, maps) && stay.Progression.SerachQuestToken == (token ?? ""),
                label + "-court-entered-and-saved");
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

        // Owner 2026-12-12 (#323, "Mitte des Glockenhofs"): Serach waits left of the pilgrim path in front of the chapel, away
        // from the exit, and the hero can reach him on foot; the Glockenlaterne's rest anchor lies right of the path in the
        // bell court's middle, away from the exit.
        long Dist(long ax, long az, long bx, long bz) => (long)Math.Sqrt((double)(ax - bx) * (ax - bx) + (double)(az - bz) * (az - bz));
        check(court.TryGetCheckpointLanternAnchor(out long restX, out long restZ) && court.CanStand(restX, restZ) && restX > 0 &&
            restZ < 54000 && Dist(restX, restZ, CourtLayout.ExitXmm, CourtLayout.ExitZmm) >= 8000,
            "bell-court-rest-anchor-right-of-the-path-in-the-middle");
        check(CourtLore.SerachXmm < 0 && CourtLore.SerachZmm < ChildChapel.DoorZmm - 5000 &&
            Dist(CourtLore.SerachXmm, CourtLore.SerachZmm, CourtLayout.ExitXmm, CourtLayout.ExitZmm) >= 5000,
            "bell-court-serach-left-of-the-path-before-the-chapel");
        check(court.CanStand(SerachSpot[0], SerachSpot[1]) &&
            Dist(SerachSpot[0], SerachSpot[1], CourtLore.SerachXmm, CourtLore.SerachZmm) <= ArenaSimulation.NpcInteractionRadiusMm,
            "bell-court-serach-speak-spot-walkable-and-in-reach");

        // A stay in the court loads in every quest state now; a broken quest token is still refused.
        foreach (string other in new[] { "1,d", "1,w", "1,i" })
            check(LoadsWithQuest(court, maps, other), "court-return-stay-loads-with-quest-" + other);
        check(!LoadsWithQuest(court, maps, "9,x"), "court-return-broken-quest-token-still-refused");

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

        // After the completion the court stays open.
        check(Walk(again, new[] { CourtLayout.ExitXmm, CourtLayout.ExitZmm }, 1500), "court-return-leaves-after-the-completion");
        var done = again.TryTraversePassage();
        check(done != null && done.IsVillage && done.Progression.SerachQuestStatus == "completed" && Roundtrip(done, maps),
            "court-return-completed-quest-travels-to-the-village");
        if (done == null) return;
        VillagePlaceTests.Walk(done, 0, -18000);
        VillagePlaceTests.Walk(done, 0, ArenaSimulation.ReturnPassageZmm);
        check(done.AtVillageCourtGate, "court-return-gate-still-open-after-the-completion");
        var later = done.TryTraversePassage();
        check(later != null && later.InCourt && later.Progression.SerachQuestStatus == "completed" && Roundtrip(later, maps),
            "court-return-court-entered-after-the-completion");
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

    // #878. The pre-pilot Act II checkpoint is valid *without* a parked-journey
    // section. Entering the bridge must not drop the earlier Journey, its seed,
    // map or Serach's quest. Invalid station history cannot be made valid by travel.
    private static void LegacyVillageBridge(Action<bool, string> check, JourneyMapCatalog maps)
    {
        const string marker = "openworld-parked-journey.v1";
        foreach (string token in new[] { null, "1,w", "1,a", "1,d" })
        {
            var village = VillageAfterJourney(maps, token);
            var p = village.Progression;
            string label = "legacy-village-bridge-" + (token ?? "none");
            string journey = p.Journey.Token();
            VillagePlaceTests.Walk(village, 20000, 0);
            check(p.EntryAct == 2 && p.Journey.Active && p.Journey.Location == 0 &&
                p.Freight.Reported && p.Woodland.ReachedAschenzoll && !p.TryGetSection(marker, out _) &&
                Roundtrip(village, maps), label + "-original-checkpoint");
            check(ResourceLandExpedition.CanDepart(village) && OpenWorldPilotBridge.TryBeginDeparture(village),
                label + "-can-start");
            string saved = p.SaveString();
            check(!CharacterProgression.TryLoad(saved, out _), label + "-requires-map");
            bool loaded = CharacterProgression.TryLoad(saved, maps, out var restored);
            check(loaded && restored.SaveString() == saved && restored.StableHash == p.StableHash,
                label + "-load-exact-transit");
            if (!loaded) continue;
            check(restored.RequiresOpenWorldRuntime, label + "-active-transit-requires-pilot");
            var bridge = new ArenaSimulation(71, restored, BigInteger.One, LootCatalog.Version1, maps);
            check(restored.AllowsPilotParkedJourney && restored.Journey.Token() == journey &&
                restored.SerachQuestToken == (token ?? "") && restored.SerachFirstMeeting == (token != null) &&
                OpenWorldPilotBridge.TryRestore(bridge), label + "-restores-quest-and-anchor");
            bridge.SetMoveInput(10000, 0);
            bridge.Step();
            check(restored.OpenWorldPilotTransit?.DistanceMm > 0 && Roundtrip(bridge, maps),
                label + "-step-roundtrip");
            bridge.SetMoveInput(-10000, 0);
            bridge.Step();
            check(OpenWorldPilotBridge.TryFinishAtVillage(bridge) && Roundtrip(bridge, maps) &&
                restored.Journey.Token() == journey && restored.SerachQuestToken == (token ?? ""),
                label + "-back-home");
            check(!restored.RequiresOpenWorldRuntime, label + "-parked-journey-alone-is-portable");
        }

        var gate = VillageAfterJourney(maps, "1,a");
        VillagePlaceTests.Walk(gate, 20000, 0);
        string valid = gate.Progression.SaveString();
        check(CharacterProgression.TryLoad(valid, maps, out var malformed), "legacy-village-marker-control");
        malformed.SetSection(marker, "parked?");
        check(!CharacterProgression.TryLoad(malformed.SaveString(), maps, out _),
            "legacy-village-malformed-marker-refused");

        void Reject(string name, Action<CharacterProgression> corrupt)
        {
            if (!CharacterProgression.TryLoad(valid, maps, out var value)) throw new InvalidOperationException(name);
            var invalid = new ArenaSimulation(71, value, BigInteger.One, LootCatalog.Version1, maps);
            corrupt(value);
            string before = value.SaveString();
            bool can = ResourceLandExpedition.CanDepart(invalid);
            bool began = OpenWorldPilotBridge.TryBeginDeparture(invalid);
            check(!can && !began && !value.OpenWorldPilotTransit.HasValue && before == value.SaveString(),
                "legacy-village-refuses-without-mutation-" + name);
            value.SetPilotParkedJourney(true);
            check(!CharacterProgression.TryLoad(value.SaveString(), maps, out _),
                "legacy-village-forged-parked-marker-refused-" + name);
        }
        Reject("journey-still-travelling", p => p.Journey.Location = 1);
        Reject("freight-unreported", p => p.Freight.Reported = false);
        Reject("station-unreached", p => p.Woodland.ReachedAschenzoll = false);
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
