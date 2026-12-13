using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

/// <summary>
/// Serach's lantern quest after the acceptance (owner template ASCHENWACHT chapters 5 to 7, owner decision 2026-12-07): the
/// name at the broken north grave, the three embers in the template's order with one choice each (speak the name and take
/// the ember, take it in silence, extinguish the name and lose the ember), the reports, the return and its three variants.
/// Every place is reached on foot with real ticks; every step is saved, read back and continued.
/// </summary>
internal static class SerachEmberTests
{
    private const SerachEmberChoice Speak = SerachEmberChoice.SpeakAndTake, Silent = SerachEmberChoice.Take, Erase = SerachEmberChoice.Extinguish;
    internal static readonly long[] SerachSpot = { CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm }, ChapelDoorSpot = { 0, 62800 }, ChapelInsideSpot = { 125, 64875 };

    public static void Run(Action<bool, string> check)
    {
        string[] legacy = LegacySaves(check);
        PlacesLieOnWalkableGround(check);
        string accepted = legacy[5];
        Playthrough(check, accepted, "good", new[] { Speak, Speak, Speak }, true, true);
        string neutral = Playthrough(check, accepted, "neutral", new[] { Speak, Silent, Speak }, false, false);
        check(Playthrough(check, accepted, "neutral-twin", new[] { Speak, Silent, Speak }, false, false) == neutral,
            "serach-ember-same-walk-same-save");
        Playthrough(check, accepted, "dark", new[] { Speak, Erase, Speak }, false, false);
        Playthrough(check, accepted, "silent", new[] { Silent, Silent, Silent }, true, false);
        Playthrough(check, legacy[6], "lost", new[] { Erase, Erase, Erase }, false, false);
        OrderRepeatsAndForgedSaves(check, accepted);
    }

    /// <summary>Saves of every first-part state, written by the unchanged Core of f60219af (see the capture file).</summary>
    private static string[] LegacySaves(Action<bool, string> check)
    {
        string[] lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "serach-quest-v1-f60219a-saves.txt"));
        string[] tokens = { null, "1,i", "1,o", "1,w", "1,d", "1,a", "1,a" };
        string[] status = { "available", "available", "available", "available", "declined", "active", "active" };
        check(lines.Length == tokens.Length, "serach-ember-legacy-fixtures-complete");
        var saves = new string[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            ulong hash = ulong.Parse(lines[i].Substring(0, 16), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            saves[i] = lines[i].Substring(17);
            bool loaded = CharacterProgression.TryLoad(saves[i], out var p);
            bool section = loaded && p.TryGetSection(CharacterProgression.SerachQuestSection, out string token);
            check(loaded && p.SaveString() == saves[i] && (tokens[i] == null ? !section : section && p.SerachQuestToken == tokens[i]) &&
                p.SerachQuestStatus == status[i] && p.ChildChapelOpen == (i == 6) &&
                new ArenaSimulation(91, p, BigInteger.One, LootCatalog.Version1).ComputeWorldHash() == hash,
                "serach-ember-legacy-save-byte-identical-" + i);
            check(p.SerachQuestObjective == (i >= 5 ? 0 : -1) && p.SerachNamesPreserved == 0 && p.SerachEmbersReturned == 0 &&
                p.SerachEnding == SerachQuestEnding.None && p.SerachDialogueState == (i >= 5 ? "lantern_quest" : "first_meeting") &&
                SerachQuestEvents(p).Length == 0, "serach-ember-legacy-save-has-no-progress-" + i);
        }
        return saves;
    }

    /// <summary>The four places: on the existing art, beside walkable ground the court's spawn and Serach reach.</summary>
    private static void PlacesLieOnWalkableGround(Action<bool, string> check)
    {
        check(AuthoredSerachBinding.ObjectiveIds.Length == 5 && AuthoredSerachBinding.ObjectiveIds[4] == "return" &&
            Enumerable.Range(0, 4).All(i => SerachQuestSites.Id((SerachSite)i) == AuthoredSerachBinding.ObjectiveIds[i]) &&
            AuthoredSerachBinding.States.SequenceEqual(new[] { "first_meeting", "lantern_quest", "post_revelation" }),
            "serach-ember-stable-ids");
        check(AuthoredSerachBinding.Keys.Distinct().Count() == 30 && AuthoredSerachBinding.StateOf("offer.intro") == "first_meeting" &&
            AuthoredSerachBinding.StateOf("answer.accept") == "first_meeting" && AuthoredSerachBinding.StateOf("ember.bell_guard") == "lantern_quest" &&
            AuthoredSerachBinding.StateOf("answer.return.dark") == "lantern_quest" && AuthoredSerachBinding.StateOf("post.revelation") == null,
            "serach-ember-text-keys-belong-to-dialogue-states");
        // The bed of the north grave and of the open grave and the Glockenwacht figure are blocked art; the wanderer stands beside them.
        check(!CourtLayout.CanStand(SerachQuestSites.NorthGraveXmm, SerachQuestSites.NorthGraveZmm) &&
            !CourtLayout.CanStand(SerachQuestSites.OpenGraveXmm, SerachQuestSites.OpenGraveZmm) &&
            !CourtLayout.CanStand(SerachQuestSites.BellGuardXmm, SerachQuestSites.BellGuardZmm),
            "serach-ember-places-are-the-blocked-art-itself");
        check(SerachQuestSites.NorthGraveZmm > 30000 && SerachQuestSites.NorthGraveXmm < -44000 && SerachQuestSites.OpenGraveXmm < -44000 &&
            SerachQuestSites.BellGuardZmm > CourtLayout.BellCourtZmm && ChildChapel.Contains(SerachQuestSites.ChildChapelXmm, SerachQuestSites.ChildChapelZmm),
            "serach-ember-north-grave-in-the-north-of-the-totenhain-chapel-ember-inside");
        foreach (SerachSite site in new[] { SerachSite.NorthGrave, SerachSite.BellGuard, SerachSite.OpenGrave })
        {
            long[] spot = Spot(site);
            check(spot.Length == 2 && DistanceSquared(spot[0], spot[1], SerachQuestSites.Xmm(site), SerachQuestSites.Zmm(site)) <
                Square(SerachQuestSites.InteractionRadiusMm - 400) &&
                CourtLayout.Route(SerachSpot[0], SerachSpot[1], spot[0], spot[1]).Length > 0 &&
                CourtLayout.Route(spot[0], spot[1], SerachSpot[0], SerachSpot[1]).Length > 0,
                "serach-ember-place-reachable-from-the-court-and-back-" + SerachQuestSites.Id(site));
        }
        check(CourtLayout.CanStand(ChapelInsideSpot[0], ChapelInsideSpot[1]) && ChildChapel.Contains(ChapelInsideSpot[0], ChapelInsideSpot[1]) &&
            !ChildChapel.IsBlocked(ChapelInsideSpot[0], ChapelInsideSpot[1], true) && ChildChapel.IsBlocked(0, 64000, false),
            "serach-ember-chapel-ember-behind-the-seal");
    }

    /// <summary>
    /// One whole quest from the acceptance: north grave, the three embers with the given choices, the reports and the return,
    /// each step saved and read back. With <paramref name="reportOnTheWay"/> the wanderer tells Serach after each ember;
    /// otherwise every report waits for the return. With <paramref name="reloadEveryStep"/> the world is rebuilt from the
    /// save after every step and the walk goes on from the crypt portal. Returns the final save.
    /// </summary>
    internal static string Playthrough(Action<bool, string> check, string accepted, string name, SerachEmberChoice[] choices,
        bool reportOnTheWay, bool reloadEveryStep)
    {
        string label = "serach-ember-" + name + "-";
        var w = World(accepted);
        var states = new List<SerachEmberState>();
        var expectedMemory = new List<string>();
        var hashes = new HashSet<ulong> { w.ComputeWorldHash() };

        void Step(string what, string token)
        {
            string save = w.Progression.SaveString();
            check(w.Progression.SerachQuestToken == token && hashes.Add(w.ComputeWorldHash()) &&
                CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save && loaded.SerachQuestToken == token &&
                SerachQuestEvents(loaded).SequenceEqual(expectedMemory) && SerachQuestEvents(w.Progression).SequenceEqual(expectedMemory) &&
                KnownFirstHand(loaded), label + what + "-saved-and-read-back");
            if (reloadEveryStep) w = World(save);
        }

        // Nothing can be done out of order or from afar.
        check(w.Progression.SerachQuestObjective == 0 && !w.CanReadSerachNorthGrave && !w.TryReadSerachNorthGrave() &&
            Enumerable.Range(0, 4).All(i => !w.CanTakeSerachEmber((SerachSite)i)), label + "nothing-from-afar");
        check(Walk(w, Spot(SerachSite.BellGuard)) && !w.CanTakeSerachEmber(SerachSite.BellGuard) &&
            !w.TryTakeSerachEmber(SerachSite.BellGuard, Speak) && w.Progression.SerachQuestToken == "1,a", label + "first-ember-needs-the-north-grave");

        check(Walk(w, Spot(SerachSite.NorthGrave)) && w.CanReadSerachNorthGrave && w.TryReadSerachNorthGrave() && !w.TryReadSerachNorthGrave() &&
            w.Progression.SerachQuestObjective == 1, label + "north-grave-read-once-on-foot");
        Step("north-grave", "2,a,---,0");

        var order = new[] { SerachSite.BellGuard, SerachSite.ChildChapel, SerachSite.OpenGrave };
        int heard = 0;
        for (int k = 0; k < 3; k++)
        {
            SerachSite site = order[k];
            if (site == SerachSite.ChildChapel)
            {
                check(Walk(w, ChapelDoorSpot) && !w.CanTakeSerachEmber(site) && (w.Progression.ChildChapelOpen || w.TryOpenChildChapel()),
                    label + "chapel-ember-not-through-the-seal");
                check(w.Progression.ChildChapelOpen && !w.CanTakeSerachEmber(site), label + "chapel-ember-not-from-the-doorstep");
                if (reloadEveryStep) Step("chapel-open", Token(states, heard));
            }
            // Later embers stay out of reach while this one waits.
            check(order.Skip(k + 1).All(later => !w.CanTakeSerachEmber(later)), label + "later-embers-wait-" + k);
            check(Walk(w, site == SerachSite.ChildChapel ? ChapelInsideSpot : Spot(site)) && w.CanTakeSerachEmber(site) &&
                !w.TryTakeSerachEmber(site, (SerachEmberChoice)7) && w.TryTakeSerachEmber(site, choices[k]) &&
                !w.TryTakeSerachEmber(site, choices[k]) && !w.TryTakeSerachEmber(site, Speak) && !w.CanTakeSerachEmber(site),
                label + "ember-handled-once-" + SerachQuestSites.Id(site));
            states.Add(choices[k] == Speak ? SerachEmberState.Spoken : choices[k] == Silent ? SerachEmberState.Silent : SerachEmberState.Extinguished);
            if (choices[k] != Silent) expectedMemory.Add(SerachQuestSites.NameContext(site, choices[k] == Speak));
            check(w.Progression.SerachNamesPreserved == states.Count(s => s == SerachEmberState.Spoken) && w.Progression.SerachEmbersReturned == 0 &&
                w.Progression.SerachQuestObjective == k + 2, label + "counters-after-" + SerachQuestSites.Id(site));
            Step("ember-" + SerachQuestSites.Id(site), Token(states, heard));
            if (reportOnTheWay && k < 2 && choices[k] != Erase)
            {
                check(Walk(w, SerachSpot) && w.CanSpeakToSerach, label + "back-at-serach-" + k);
                heard = Report(check, w, label + "report-" + k, states, heard, false);
                Step("report-" + SerachQuestSites.Id(site), Token(states, heard));
            }
        }

        // The return: the open reports first, in the order of the embers, then Serach takes the embers back.
        check(Walk(w, SerachSpot) && w.CanSpeakToSerach && w.Progression.SerachQuestObjective == 4, label + "return-on-foot");
        heard = Report(check, w, label + "return-report", states, heard, true);
        var ending = states.Contains(SerachEmberState.Extinguished) ? SerachQuestEnding.Dark :
            states.All(s => s == SerachEmberState.Spoken) ? SerachQuestEnding.Good : SerachQuestEnding.Neutral;
        var returnLine = ending == SerachQuestEnding.Good ? SerachQuestLine.ReturnGood : ending == SerachQuestEnding.Neutral ?
            SerachQuestLine.ReturnNeutral : SerachQuestLine.ReturnDark;
        foreach (var wrong in new[] { SerachQuestLine.ReturnGood, SerachQuestLine.ReturnNeutral, SerachQuestLine.ReturnDark }.Where(l => l != returnLine))
            check(!w.TryAnswerSerachQuest(wrong, SerachQuestAnswer.Complete, out _), label + "no-other-variant-" + wrong);
        check(w.TryAnswerSerachQuest(returnLine, SerachQuestAnswer.Complete, out var reply) && reply == returnLine + 1,
            label + "return-completes-the-quest");
        for (int k = 0; k < 3; k++)
            if (states[k] != SerachEmberState.Extinguished) expectedMemory.Add(SerachQuestSites.ReturnedContext(order[k]));
        expectedMemory.Add(SerachQuestSites.CompletedContext(ending));
        int spoken = states.Count(s => s == SerachEmberState.Spoken), carried = states.Count(s => s != SerachEmberState.Extinguished);
        check(w.Progression.SerachQuestStatus == "completed" && w.Progression.SerachEnding == ending &&
            w.Progression.SerachNamesPreserved == spoken && w.Progression.SerachEmbersReturned == carried &&
            w.Progression.SerachQuestObjective == -1 && w.Progression.SerachDialogueState == AuthoredSerachBinding.PostRevelation &&
            w.Progression.ChildChapelOpen, label + "counters-kept-apart-and-variant-stored");
        Step("return", Token(states, heard, ending));
        string done = w.Progression.SaveString(), doneQuest = QuestState(w.Progression);
        // Nothing doubles: no second return, no second acceptance, no second ember; Serach greets as before.
        check(Walk(w, SerachSpot) && w.SerachQuestOpening == SerachQuestLine.None, label + "greeting-after-the-return");
        check(!w.TryAnswerSerachQuest(returnLine, SerachQuestAnswer.Complete, out _), label + "completion-once");
        check(!w.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.Accept, out _) &&
            !w.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.AskLantern, out _), label + "no-second-acceptance");
        check(!w.TryAnswerSerachQuest(SerachQuestLine.EmberGraveReply, SerachQuestAnswer.Continue, out _), label + "no-return-page-after-the-return");
        check(w.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Ask, out var greeting) && greeting == SerachLine.Flame, label + "first-meeting-talk-still-open");
        check(QuestState(w.Progression) == doneQuest, label + "nothing-changed-after-the-return");
        check(Walk(w, Spot(SerachSite.OpenGrave)) && !w.CanTakeSerachEmber(SerachSite.OpenGrave) && !w.CanReadSerachNorthGrave &&
            QuestState(w.Progression) == doneQuest, label + "places-quiet-after-the-return");
        check(Walk(w, new[] { CourtLayout.ExitXmm, CourtLayout.ExitZmm }, 1500) && w.AtWorldPassage, label + "path-to-the-village");
        var village = w.TryTraversePassage();
        check(village != null && village.IsVillage && village.Progression.SerachQuestStatus == "completed" &&
            village.Progression.SerachEnding == ending && village.Progression.SerachNamesPreserved == spoken &&
            village.Progression.SerachEmbersReturned == carried && SerachQuestEvents(village.Progression).SequenceEqual(expectedMemory),
            label + "completed-quest-travels-to-the-village");
        return done;
    }

    /// <summary>Tell Serach every open report in the order of the embers; at the return, go on to his return page.</summary>
    internal static int Report(Action<bool, string> check, ArenaSimulation w, string label, List<SerachEmberState> states, int heard, bool toReturn)
    {
        bool Taken(int k) => k < states.Count && states[k] != SerachEmberState.Extinguished;
        bool bell = Taken(0) && (heard & 1) == 0, chapel = Taken(1) && (heard & 2) == 0, grave = Taken(2) && (heard & 4) == 0;
        var ending = states.Count < 3 ? SerachQuestEnding.None : states.Contains(SerachEmberState.Extinguished) ? SerachQuestEnding.Dark :
            states.All(s => s == SerachEmberState.Spoken) ? SerachQuestEnding.Good : SerachQuestEnding.Neutral;
        var returnLine = ending == SerachQuestEnding.Good ? SerachQuestLine.ReturnGood : ending == SerachQuestEnding.Neutral ?
            SerachQuestLine.ReturnNeutral : SerachQuestLine.ReturnDark;
        var page = w.SerachQuestOpening;
        string before = w.Progression.SaveString();
        // Serach opens with his report about the first ember, with the return once nothing is left to report, else greets.
        var opening = bell ? SerachQuestLine.EmberBell : ending != SerachQuestEnding.None && !chapel && !grave ? returnLine : SerachQuestLine.None;
        check(page == opening && !w.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.Continue, out _) &&
            !w.TryAnswerSerachQuest(SerachQuestLine.ReturnGood, SerachQuestAnswer.Continue, out _) &&
            !w.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.DeadStillThere, out _) &&
            !w.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.GraveWasEmpty, out _) &&
            w.Progression.SaveString() == before, label + "-opening");
        if (bell)
        {
            check(!w.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.ChildVoices, out _) &&
                !w.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.NameBarelyLegible, out _) &&
                w.CanAnswerSerachEmbers(page, SerachQuestAnswer.NameBarelyLegible) && w.Progression.SaveString() == before &&
                w.TryAnswerSerachQuest(page, SerachQuestAnswer.NameBarelyLegible, out page) && page == SerachQuestLine.EmberBellReply &&
                !w.TryAnswerSerachQuest(SerachQuestLine.EmberBell, SerachQuestAnswer.NameBarelyLegible, out _),
                label + "-6-1-once");
            heard |= 1;
        }
        if (chapel)
        {
            // The reports keep the order of the embers: the open grave waits for the chapel.
            check(!w.TryAnswerSerachQuest(page, SerachQuestAnswer.OpenGraveNoBody, out _) &&
                !w.TryAnswerSerachQuest(page, SerachQuestAnswer.Continue, out _), label + "-6-2-before-6-3");
            string atStart = w.Progression.SaveString();
            check(w.TryAnswerSerachQuest(page, SerachQuestAnswer.ChildVoices, out page) && page == SerachQuestLine.EmberChapel &&
                w.Progression.SaveString() == atStart && w.TryAnswerSerachQuest(page, SerachQuestAnswer.DeadStillThere, out page) &&
                page == SerachQuestLine.EmberChapelReply && !w.TryAnswerSerachQuest(SerachQuestLine.EmberChapel, SerachQuestAnswer.DeadStillThere, out _),
                label + "-6-2-once");
            heard |= 2;
        }
        if (grave)
        {
            string atStart = w.Progression.SaveString();
            check(w.TryAnswerSerachQuest(page, SerachQuestAnswer.OpenGraveNoBody, out page) && page == SerachQuestLine.EmberGrave &&
                w.Progression.SaveString() == atStart && w.TryAnswerSerachQuest(page, SerachQuestAnswer.GraveWasEmpty, out page) &&
                page == SerachQuestLine.EmberGraveReply && !w.TryAnswerSerachQuest(SerachQuestLine.EmberGrave, SerachQuestAnswer.GraveWasEmpty, out _),
                label + "-6-3-once");
            heard |= 4;
        }
        if (!toReturn) return heard;
        string ready = w.Progression.SaveString();
        bool anyReport = bell || chapel || grave;
        // After a report the wanderer goes on to the return; without one Serach opens with it.
        check(anyReport ? w.TryAnswerSerachQuest(page, SerachQuestAnswer.Continue, out page) && page == returnLine :
            w.SerachQuestOpening == returnLine, label + "-to-the-return-page");
        check(w.SerachQuestOpening == returnLine && w.Progression.SaveString() == ready, label + "-return-page-changes-nothing");
        return heard;
    }

    private static void OrderRepeatsAndForgedSaves(Action<bool, string> check, string accepted)
    {
        var w = World(accepted);
        check(Walk(w, SerachSpot), "serach-ember-forged-setup");
        // Chapter 6 and 7 answers are refused before anything happened.
        foreach (SerachQuestAnswer answer in new[] { SerachQuestAnswer.NameBarelyLegible, SerachQuestAnswer.ChildVoices, SerachQuestAnswer.DeadStillThere,
            SerachQuestAnswer.OpenGraveNoBody, SerachQuestAnswer.GraveWasEmpty, SerachQuestAnswer.Continue, SerachQuestAnswer.Complete })
            foreach (SerachQuestLine line in Enum.GetValues(typeof(SerachQuestLine)))
                if (w.TryAnswerSerachQuest(line, answer, out _)) check(false, "serach-ember-early-answer-" + line + "-" + answer);
        check(w.Progression.SerachQuestToken == "1,a" && w.SerachQuestOpening == SerachQuestLine.None, "serach-ember-no-early-answers");

        // Real states to forge from: north grave read, first name spoken, report heard.
        check(Walk(w, Spot(SerachSite.NorthGrave)) && w.TryReadSerachNorthGrave(), "serach-ember-forged-north");
        string north = w.Progression.SaveString();
        check(Walk(w, Spot(SerachSite.BellGuard)) && w.TryTakeSerachEmber(SerachSite.BellGuard, Speak), "serach-ember-forged-bell");
        string bell = w.Progression.SaveString();
        check(!w.TryTakeSerachEmber(SerachSite.ChildChapel, Speak) && Walk(w, Spot(SerachSite.OpenGrave)) &&
            !w.CanTakeSerachEmber(SerachSite.OpenGrave) && !w.TryTakeSerachEmber(SerachSite.OpenGrave, Silent) &&
            QuestState(w.Progression) == QuestState(LoadOrThrow(bell)), "serach-ember-open-grave-waits-for-the-chapel");
        check(Walk(w, SerachSpot) && w.SerachQuestOpening == SerachQuestLine.EmberBell &&
            !w.TryAnswerSerachQuest(SerachQuestLine.EmberBell, SerachQuestAnswer.Continue, out _) &&
            !w.TryAnswerSerachQuest(SerachQuestLine.ReturnGood, SerachQuestAnswer.Complete, out _) &&
            w.TryAnswerSerachQuest(SerachQuestLine.EmberBell, SerachQuestAnswer.NameBarelyLegible, out var reply) &&
            !w.CanAnswerSerachEmbers(reply, SerachQuestAnswer.Continue) && !w.CanAnswerSerachEmbers(reply, SerachQuestAnswer.ChildVoices),
            "serach-ember-no-return-before-the-places");
        string reported = w.Progression.SaveString();
        w.ReceiveBlowFrom(9999, w.PlayerXmm, w.PlayerZmm - 1000);
        check(w.GameOver && !w.CanSpeakToSerach && !w.CanTakeSerachEmber(SerachSite.ChildChapel) && w.SerachQuestOpening == SerachQuestLine.None &&
            QuestState(w.Progression) == QuestState(LoadOrThrow(reported)), "serach-ember-nothing-while-defeated");

        // Every combination the quest cannot reach is refused on load, also the ones with a wrong memory.
        foreach (string token in new[] { "2,a,---,1", "2,a,-s-,0", "2,a,--s,0", "2,a,x--,1", "2,a,s--,8", "2,a,s--,a", "2,a,S--,0",
            "2,a,s--,0,g", "2,b,s--,0", "3,a,s--,0", "2,a,ss,1", "2,a,ssss,1", "2,a,s--,1 ", " 2,a,s--,1", "2,a,s-s,1", "2,a,y--,0",
            "2,c,s--,1,g", "2,c,sss,3,g", "2,c,sss,7,n", "2,c,sst,7,g", "2,c,sxs,5,n", "2,c,sss,7", "2,c,sss,7,x", "2,c,---,0,d",
            "1,a,", "1,A", "1,c", "2,a,---,0," })
            check(!Loads(reported, token), "serach-ember-refuses-token-" + token.Replace(' ', '_'));
        check(Loads(reported, "2,a,s--,1") && Loads(bell, "2,a,s--,0") && Loads(north, "2,a,---,0"), "serach-ember-forged-baselines-load");
        // The token and Serach's memory must agree: a name spoken without memory, a memory without the spoken name, or an
        // extinguished name in place of a spoken one.
        check(!Loads(north, "2,a,s--,0") && !Loads(north, "2,a,x--,0") && !Loads(bell, "2,a,t--,0") && !Loads(bell, "2,a,x--,0") &&
            !Loads(bell, "2,a,---,0") && !Loads(bell, "1,a"), "serach-ember-token-and-memory-agree");
        // The chapel's ember needs the opened chapel (a silent take leaves no memory, so only the seal decides).
        check(!Loads(reported, "2,a,st-,1") && !Loads(north, "2,a,tt-,0"), "serach-ember-chapel-ember-needs-the-open-seal");
    }

    // -- helpers --

    private static bool Loads(string save, string token)
    {
        if (!CharacterProgression.TryLoad(save, out var p)) return false;
        p.SetSection(CharacterProgression.SerachQuestSection, token);
        string forged = p.SaveString();
        return CharacterProgression.TryLoad(forged, out var back) && back.SaveString() == forged;
    }

    private static string Token(List<SerachEmberState> states, int heard, SerachQuestEnding ending = SerachQuestEnding.None)
    {
        const string codes = "-stx";
        var embers = new char[3];
        for (int k = 0; k < 3; k++) embers[k] = k < states.Count ? codes[(int)states[k]] : '-';
        return "2," + (ending == SerachQuestEnding.None ? "a" : "c") + "," + new string(embers) + "," + heard.ToString(CultureInfo.InvariantCulture) +
            (ending == SerachQuestEnding.None ? "" : "," + "-gnd"[(int)ending]);
    }

    /// <summary>The quest's own state: walking moves the clock and may cost health, the quest must not change.</summary>
    private static string QuestState(CharacterProgression p) =>
        p.SerachQuestToken + "|" + string.Join(",", SerachQuestEvents(p)) + "|" + p.ChildChapelOpen;

    private static CharacterProgression LoadOrThrow(string save) =>
        CharacterProgression.TryLoad(save, out var p) ? p : throw new Exception("serach ember save refused");

    internal static string[] SerachQuestEvents(CharacterProgression p) => p.Social.Forge == null ? new string[0] :
        p.Social.Forge.Archive.Events.Where(e => e.Kind == MemoryKind.Quest && e.Actor == "player" && e.Target == "resident.serach")
            .Select(e => e.Context).ToArray();

    private static bool KnownFirstHand(CharacterProgression p)
    {
        var archive = p.Social.Forge?.Archive;
        var serach = archive?.Get("resident.serach");
        return archive == null || archive.Events.Where(e => e.Kind == MemoryKind.Quest && e.Target == "resident.serach")
            .All(e => serach?.Knowledge(e.Id)?.Origin == KnowledgeOrigin.Self);
    }

    internal static ArenaSimulation World(string save)
    {
        if (!CharacterProgression.TryLoad(save, out var p)) throw new Exception("serach ember save refused");
        return new ArenaSimulation(91, p, BigInteger.One, LootCatalog.Version1);
    }

    internal static bool Walk(ArenaSimulation w, long[] spot, long stopMm = 400) =>
        spot.Length == 2 && CourtTests.WalkTo(w, spot[0], spot[1], 2600, stopMm) && !w.GameOver;

    /// <summary>The free cell nearest to a place that the court's spawn reaches, as {x, z}.</summary>
    internal static long[] Spot(SerachSite site)
    {
        long sx = SerachQuestSites.Xmm(site), sz = SerachQuestSites.Zmm(site), best = long.MaxValue, reach = SerachQuestSites.InteractionRadiusMm;
        long[] found = new long[0];
        for (long x = sx - reach; x <= sx + reach; x += CourtLayout.CellMm)
            for (long z = sz - reach; z <= sz + reach; z += CourtLayout.CellMm)
            {
                long cx = x - ((x - CourtLayout.MinXmm) % CourtLayout.CellMm + CourtLayout.CellMm) % CourtLayout.CellMm + CourtLayout.CellMm / 2;
                long cz = z - ((z - CourtLayout.MinZmm) % CourtLayout.CellMm + CourtLayout.CellMm) % CourtLayout.CellMm + CourtLayout.CellMm / 2;
                long d = DistanceSquared(cx, cz, sx, sz);
                if (d >= best || !CourtLayout.CanStand(cx, cz) ||
                    CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, cx, cz).Length == 0) continue;
                best = d; found = new[] { cx, cz };
            }
        return found;
    }

    private static long Square(long v) => v * v;
    private static long DistanceSquared(long ax, long az, long bx, long bz) { long dx = ax - bx, dz = az - bz; return dx * dx + dz * dz; }
}
