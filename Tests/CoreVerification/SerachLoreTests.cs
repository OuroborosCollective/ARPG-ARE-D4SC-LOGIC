using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

/// <summary>
/// #180 (Nocode #9): Serach's lore from the owner template ASCHENWACHT (chapters 8, 9 and 11), his memory of it, the projected
/// trust/memory/bell states, the deterministic barks and the shared dialogue priority. Context, memory, wrong knowledge sources
/// and priority are checked on real Core worlds; the rules themselves also as pure functions.
/// </summary>
internal static class SerachLoreTests
{
    private static readonly SerachLoreAnswer[] AllAnswers = (SerachLoreAnswer[])Enum.GetValues(typeof(SerachLoreAnswer));
    private static readonly SerachLoreLine[] AllLines = (SerachLoreLine[])Enum.GetValues(typeof(SerachLoreLine));

    public static void Run(Action<bool, string> check)
    {
        PriorityRule(check);
        BarkRhythm(check);
        BarkEligibility(check);
        BarkAfterAskingPast(check);
        OfferTable(check);
        string portal = CourtAtPortal(91).Progression.SaveString();
        string warned = PlainCourtChain(portal, check);
        RecognisedCourtChain(portal, check);
        WrongKnowledgeSources(warned, check);
        ChronicleSource(warned, check);
        BellAndGuard(portal, check);
        TrustProjection(warned, check);
        RejectedSaves(warned, check);
        LegacySavesUnchanged(check);
    }

    private static void PriorityRule(Action<bool, string> check)
    {
        var kinds = (DialogueKind[])Enum.GetValues(typeof(DialogueKind));
        check(DialoguePriority.Rank(DialogueKind.FinalDecision) > DialoguePriority.Rank(DialogueKind.Confrontation) &&
            DialoguePriority.Rank(DialogueKind.Confrontation) > DialoguePriority.Rank(DialogueKind.Quest) &&
            DialoguePriority.Rank(DialogueKind.Quest) > DialoguePriority.Rank(DialogueKind.Trade) &&
            DialoguePriority.Rank(DialogueKind.Trade) == DialoguePriority.Rank(DialogueKind.Conversation) &&
            DialoguePriority.Rank(DialogueKind.Conversation) > DialoguePriority.Rank(DialogueKind.Ambient) &&
            DialoguePriority.Rank(DialogueKind.Ambient) > DialoguePriority.Rank(DialogueKind.None),
            "serach-priority-decision-confrontation-quest-before-trade-and-ambient");
        check(DialoguePriority.MayStart(DialogueKind.Ambient, DialogueKind.None) &&
            kinds.Where(k => k != DialogueKind.None).All(k => !DialoguePriority.MayStart(DialogueKind.Ambient, k)),
            "serach-priority-ambient-never-during-a-dialogue");
        check(kinds.All(c => new[] { DialogueKind.Quest, DialogueKind.Confrontation, DialogueKind.FinalDecision }
            .All(a => !DialoguePriority.MayStart(c, a))), "serach-priority-important-dialogue-never-interrupted");
        check(DialoguePriority.MayStart(DialogueKind.Quest, DialogueKind.Conversation) &&
            DialoguePriority.MayStart(DialogueKind.Confrontation, DialogueKind.Trade) &&
            DialoguePriority.MayStart(DialogueKind.Conversation, DialogueKind.Ambient) &&
            !DialoguePriority.MayStart(DialogueKind.Trade, DialogueKind.Conversation) &&
            !DialoguePriority.MayStart(DialogueKind.Conversation, DialogueKind.Trade) &&
            !DialoguePriority.MayStart(DialogueKind.None, DialogueKind.None), "serach-priority-start-table");
        check(DialoguePriority.First(DialogueKind.Ambient, DialogueKind.Trade, DialogueKind.Quest) == DialogueKind.Quest &&
            DialoguePriority.First(DialogueKind.Trade, DialogueKind.Ambient) == DialogueKind.Trade &&
            DialoguePriority.First(DialogueKind.Quest, DialogueKind.FinalDecision, DialogueKind.Confrontation) == DialogueKind.FinalDecision &&
            DialoguePriority.First(DialogueKind.Conversation, DialogueKind.Trade) == DialogueKind.Conversation &&
            DialoguePriority.First() == DialogueKind.None && DialoguePriority.First(null) == DialogueKind.None,
            "serach-priority-first-pending");
    }

    private static SerachLoreContext Context(bool met = true, bool warned = true, bool pastTold = true,
        HeroMemoryState memory = HeroMemoryState.Fragmented, bool queen = false, bool guard = true, BellState bell = BellState.Silent,
        bool reach = true, bool earshot = true) =>
        new SerachLoreContext(reach, earshot, met, warned, pastTold, memory, queen, guard, bell);

    private static List<KeyValuePair<ulong, int>> Barks(ulong seed, ulong ticks, SerachLoreContext c, DialogueKind active = DialogueKind.None)
    {
        var barks = new List<KeyValuePair<ulong, int>>();
        for (ulong tick = 0; tick <= ticks; tick++)
        {
            int bark = SerachLore.BarkAt(seed, tick, c, active);
            if (bark >= 0) barks.Add(new KeyValuePair<ulong, int>(tick, bark));
        }
        return barks;
    }

    private static void BarkRhythm(Action<bool, string> check)
    {
        var all = Context();
        bool gaps = true, first = true, repeats = false, varied = false, distinct = true, orders = true;
        foreach (ulong seed in new ulong[] { 0, 1, 91, 0xDEADBEEFUL, ulong.MaxValue })
        {
            var barks = Barks(seed, 30000, all);
            first &= barks.Count > 0 && barks[0].Key >= SerachLore.BarkMinGapTicks;
            for (int i = 1; i < barks.Count; i++)
            {
                ulong gap = barks[i].Key - barks[i - 1].Key;
                gaps &= gap >= SerachLore.BarkMinGapTicks && gap <= SerachLore.BarkMaxGapTicks;
                varied |= gap != SerachLore.BarkSpacingTicks;
                repeats |= barks[i].Value == barks[i - 1].Value;
            }
            for (int i = 0; i + 10 <= barks.Count; i += 10)
                distinct &= barks.Skip(i).Take(10).Select(b => b.Value).Distinct().Count() == 10;
            gaps &= barks.Count >= 45;
            var order = SerachLore.BarkOrder(seed);
            orders &= order.OrderBy(b => b).SequenceEqual(Enumerable.Range(0, 10));
        }
        check(SerachLore.BarkMinGapTicks == 300 && SerachLore.BarkMaxGapTicks == 900 && gaps && varied,
            "serach-bark-gaps-stay-within-30-to-90-seconds");
        check(first, "serach-bark-first-line-not-before-30-seconds");
        check(!repeats && distinct && orders, "serach-bark-ten-lines-without-repeats");
        var twin = Barks(91, 30000, all);
        check(twin.SequenceEqual(Barks(91, 30000, all)) && !twin.Select(b => b.Key).SequenceEqual(Barks(92, 30000, all).Select(b => b.Key)),
            "serach-bark-schedule-follows-seed-and-tick-only");
        bool silentInDialogue = true;
        foreach (var bark in twin)
            foreach (var active in new[] { DialogueKind.Conversation, DialogueKind.Trade, DialogueKind.Quest, DialogueKind.Confrontation, DialogueKind.FinalDecision })
                silentInDialogue &= SerachLore.BarkAt(91, bark.Key, all, active) == -1;
        check(silentInDialogue, "serach-bark-never-during-a-dialogue");
        check(Barks(91, 30000, Context(earshot: false)).Count == 0 && Barks(91, 30000, Context(met: false)).Count == 0,
            "serach-bark-only-within-earshot-after-the-meeting");
        bool slots = true;
        for (ulong slot = 1; slot < 200; slot++)
        {
            ulong at = SerachLore.BarkTick(91, slot);
            slots &= at + SerachLore.BarkJitterTicks >= slot * SerachLore.BarkSpacingTicks &&
                at <= slot * SerachLore.BarkSpacingTicks + SerachLore.BarkJitterTicks && SerachLore.BarkSlot(91, at) == slot;
        }
        check(slots && SerachLore.BarkSlot(91, 0) == 0, "serach-bark-slot-lookup-is-exact");
    }

    private static void BarkEligibility(Action<bool, string> check)
    {
        foreach (var bell in new[] { BellState.Ringing, BellState.Broken })
        {
            var barks = Barks(91, 30000, Context(bell: bell));
            check(barks.Count > 0 && barks.All(b => b.Value != SerachLore.SilentBellBark) &&
                !SerachLore.BarkEligible(SerachLore.SilentBellBark, Context(bell: bell)),
                "serach-bark-silent-bell-line-only-while-silent-" + bell);
        }
        check(SerachLore.BarkEligible(SerachLore.SilentBellBark, Context()), "serach-bark-silent-bell-line-while-silent");
        var withoutPast = Barks(91, 30000, Context(pastTold: false));
        check(withoutPast.All(b => b.Value != SerachLore.LookAgainBark) &&
            Barks(91, 30000, Context()).Any(b => b.Value == SerachLore.LookAgainBark),
            "serach-bark-look-again-needs-the-past-conversation");
        check(Enumerable.Range(-1, 12).All(b => !SerachLore.BarkEligible(b, Context(met: false))) &&
            !SerachLore.BarkEligible(10, Context()) && !SerachLore.BarkEligible(-1, Context()),
            "serach-bark-eligibility-bounds");
    }

    private static void BarkAfterAskingPast(Action<bool, string> check)
    {
        var before = Context(pastTold: false);
        var after = Context(pastTold: true);
        bool noRepeat = true;
        foreach (ulong seed in new ulong[] { 1, 91, 92 })
            for (ulong slot = 1; slot <= 90; slot++)
            {
                int previous = SerachLore.BarkAt(seed, SerachLore.BarkTick(seed, slot), before, DialogueKind.None);
                int next = SerachLore.BarkAt(seed, SerachLore.BarkTick(seed, slot + 1), after, DialogueKind.None);
                noRepeat &= previous >= 0 && next >= 0 && previous != next;
            }
        check(noRepeat, "serach-bark-does-not-repeat-when-asking-about-the-past");
    }

    private static void OfferTable(Action<bool, string> check)
    {
        // Every answer on every page: nothing before the meeting or out of reach, topics only from their page.
        bool closed = true;
        foreach (var line in AllLines)
            foreach (var answer in AllAnswers)
                closed &= !SerachLore.Offers(Context(met: false), line, answer) && !SerachLore.Offers(Context(reach: false), line, answer);
        check(closed, "serach-lore-closed-before-meeting-or-out-of-reach");
        var full = Context(queen: true, memory: HeroMemoryState.Awakening);
        int offered = 0;
        foreach (var line in AllLines)
            foreach (var answer in AllAnswers)
                if (SerachLore.Offers(full, line, answer))
                {
                    offered++;
                    var expected = answer == SerachLoreAnswer.OpenTopics ? SerachLoreLine.None :
                        answer == SerachLoreAnswer.SayNoMemory ? SerachLoreLine.WarningKnow :
                        answer == SerachLoreAnswer.AskQueenCrypt ? SerachLoreLine.QueenWho :
                        answer == SerachLoreAnswer.AskRelease ? SerachLoreLine.GuardWhy :
                        answer == SerachLoreAnswer.AskProclaimed ? SerachLoreLine.GuardRelease : SerachLoreLine.Topics;
                    closed &= line == expected;
                }
        check(closed && offered == AllAnswers.Length, "serach-lore-each-answer-only-on-its-page");
        check(!SerachLore.Offers(Context(warned: false), SerachLoreLine.Topics, SerachLoreAnswer.ClaimHero) &&
            !SerachLore.Offers(Context(warned: false), SerachLoreLine.Topics, SerachLoreAnswer.AskPast) &&
            !SerachLore.Offers(Context(warned: false, queen: true), SerachLoreLine.Topics, SerachLoreAnswer.AskQueen) &&
            SerachLore.Offers(Context(warned: false), SerachLoreLine.Topics, SerachLoreAnswer.AskKnow) &&
            SerachLore.Offers(Context(warned: false), SerachLoreLine.Topics, SerachLoreAnswer.AskGuard),
            "serach-lore-first-warning-before-the-other-hero-topics");
        check(!SerachLore.Offers(Context(memory: HeroMemoryState.Empty), SerachLoreLine.Topics, SerachLoreAnswer.AskPast) &&
            SerachLore.Offers(Context(memory: HeroMemoryState.Fragmented), SerachLoreLine.Topics, SerachLoreAnswer.AskPast) &&
            SerachLore.Offers(Context(memory: HeroMemoryState.Awakening), SerachLoreLine.Topics, SerachLoreAnswer.AskPast),
            "serach-lore-past-needs-the-figures-own-recognition");
        check(!SerachLore.Offers(Context(queen: false), SerachLoreLine.Topics, SerachLoreAnswer.AskQueen) &&
            !SerachLore.Offers(Context(queen: false), SerachLoreLine.QueenWho, SerachLoreAnswer.AskQueenCrypt) &&
            !SerachLore.Offers(Context(guard: false), SerachLoreLine.Topics, SerachLoreAnswer.AskGuard) &&
            !SerachLore.Offers(Context(guard: false), SerachLoreLine.GuardWhy, SerachLoreAnswer.AskRelease),
            "serach-lore-no-question-without-a-source");
        check(AllAnswers.All(a => SerachLore.Reply(a) != SerachLoreLine.None && AuthoredSerachLoreBinding.AnswerKey(a) != null) &&
            AllLines.Where(l => l != SerachLoreLine.None).All(l => AuthoredSerachLoreBinding.LineKey(l) != null) &&
            AuthoredSerachLoreBinding.LineKey(SerachLoreLine.None) == null &&
            AuthoredSerachLoreBinding.PublishedKeys().Distinct().Count() == AuthoredSerachLoreBinding.Keys.Length + SerachLore.BarkCount &&
            AllAnswers.Select(AuthoredSerachLoreBinding.AnswerKey).Concat(AllLines.Where(l => l != SerachLoreLine.None)
                .Select(AuthoredSerachLoreBinding.LineKey)).OrderBy(k => k, StringComparer.Ordinal)
                .SequenceEqual(AuthoredSerachLoreBinding.Keys.OrderBy(k => k, StringComparer.Ordinal)),
            "serach-lore-binding-covers-every-page-and-answer");
        check(AuthoredSerachLoreBinding.Contract != AuthoredSerachBinding.Contract &&
            AuthoredSerachLoreBinding.DialogueId != AuthoredSerachBinding.DialogueId &&
            AuthoredSerachLoreBinding.BarksDialogueId != AuthoredSerachBinding.DialogueId &&
            !AuthoredSerachLoreBinding.PublishedKeys().Intersect(AuthoredSerachBinding.Keys).Any(),
            "serach-lore-binding-separate-from-the-lantern-quest");
    }

    /// <summary>The wanderer meets Serach without having recognised anything; returns the save after the first warning.</summary>
    private static string PlainCourtChain(string portal, Action<bool, string> check)
    {
        var court = World(portal);
        check(!court.CanAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics) && court.SerachBark(DialogueKind.None) == -1,
            "serach-lore-not-at-the-crypt-portal");
        check(CourtTests.WalkTo(court, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500) && court.CanSpeakToSerach, "serach-lore-speaker-reached");
        string unmet = court.Progression.SaveString();
        ulong unmetHash = court.ComputeWorldHash();
        check(!court.CanAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics) &&
            !court.TryAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics, out _) &&
            !court.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskKnow, out _) &&
            court.Progression.SaveString() == unmet && court.ComputeWorldHash() == unmetHash,
            "serach-lore-chapter-8-only-after-the-first-meeting");
        check(StandAndListen(court, 1200).Count == 0, "serach-bark-none-before-the-meeting");
        check(court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Silence, out _) && court.RecordSerachMeeting(),
            "serach-lore-first-meeting-recorded");
        var context = court.SerachLoreContext;
        check(context.Met && !context.Warned && !context.PastTold && context.Memory == HeroMemoryState.Empty &&
            !context.KnowsBellGuard && !context.KnowsQueenName && context.Bell == BellState.Silent &&
            court.Progression.SerachTrust == 0, "serach-lore-states-after-the-meeting");

        check(court.TryAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics, out var topics) && topics == SerachLoreLine.Topics,
            "serach-lore-topics-open");
        check(Offered(court, SerachLoreLine.Topics).SequenceEqual(new[] { SerachLoreAnswer.AskKnow }),
            "serach-lore-only-the-first-warning-at-first");
        int events = court.Progression.Social.Forge.Archive.Events.Count;
        ulong beforeWarning = court.ComputeWorldHash();
        check(court.TryAnswerSerachLore(topics, SerachLoreAnswer.AskKnow, out var warning) && warning == SerachLoreLine.WarningKnow &&
            court.Progression.SerachRemembers(SerachLore.WarningContext) && court.Progression.Social.Forge.Archive.Events.Count == events + 1 &&
            court.ComputeWorldHash() != beforeWarning, "serach-lore-first-warning-remembered-by-serach");
        var serach = court.Progression.Social.Forge.Archive.Get(SerachLore.Speaker);
        check(serach.Known.Count(k => k.Event.Context == SerachLore.WarningContext && k.Origin == KnowledgeOrigin.Self) == 1 &&
            court.Progression.Social.Forge.Archive.Minds.Where(m => m.Id != SerachLore.Speaker)
                .All(m => m.Known.All(k => !k.Event.Context.StartsWith(SerachLore.TopicPrefix, StringComparison.Ordinal))),
            "serach-lore-memory-is-serachs-own");
        string afterWarning = court.Progression.SaveString();
        check(court.TryAnswerSerachLore(warning, SerachLoreAnswer.SayNoMemory, out var memory) && memory == SerachLoreLine.WarningMemory &&
            court.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskKnow, out _) &&
            court.Progression.SaveString() == afterWarning && court.Progression.Social.Forge.Archive.Events.Count == events + 1,
            "serach-lore-later-pages-and-repeats-change-nothing");
        check(!court.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.SayNoMemory, out _) &&
            !court.TryAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.AskKnow, out _) &&
            !court.TryAnswerSerachLore(SerachLoreLine.WarningMemory, SerachLoreAnswer.SayNoMemory, out _) &&
            court.Progression.SaveString() == afterWarning, "serach-lore-skipped-pages-rejected");
        var offered = Offered(court, SerachLoreLine.Topics);
        check(offered.SequenceEqual(new[] { SerachLoreAnswer.AskKnow, SerachLoreAnswer.ClaimHero }),
            "serach-lore-hero-claim-after-warning-but-no-past-without-recognition");
        check(court.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.ClaimHero, out var hero) && hero == SerachLoreLine.Hero &&
            court.Progression.SerachRemembers(SerachLore.HeroContext) && court.Progression.SerachTrust == 0 &&
            court.Progression.HeroMemory == HeroMemoryState.Empty, "serach-lore-hero-claim-remembered-without-trust-or-memory-change");
        string claimed = court.Progression.SaveString();

        // Barks: within earshot after the meeting, 30..90 s apart, never in a dialogue, polling changes nothing.
        var heard = StandAndListen(court, 2600);
        bool gaps = heard.Count >= 3;
        for (int i = 1; i < heard.Count; i++)
        {
            ulong gap = heard[i].Key - heard[i - 1].Key;
            gaps &= gap >= 300 && gap <= 900;
        }
        check(gaps && heard.All(b => b.Value >= 0 && b.Value < 10 && b.Value != SerachLore.LookAgainBark),
            "serach-bark-in-the-court-every-30-to-90-seconds");
        var quiet = AtSerach(claimed);
        bool silent = true; int slots = 0;
        for (int i = 0; i < 2600; i++)
        {
            quiet.Step();
            if (quiet.SerachBark(DialogueKind.None) >= 0) slots++;
            foreach (var active in new[] { DialogueKind.Conversation, DialogueKind.Quest })
                silent &= quiet.SerachBark(active) == -1;
        }
        check(silent && slots >= 3, "serach-bark-silent-while-a-conversation-or-quest-page-is-open");
        var twinA = AtSerach(claimed); var twinB = AtSerach(claimed);
        var heardA = StandAndListen(twinA, 2000);
        check(heardA.Count >= 2 && heardA.SequenceEqual(StandAndListen(twinB, 2000)) && twinA.ComputeWorldHash() == twinB.ComputeWorldHash(),
            "serach-bark-and-lore-deterministic-twins");
        string polled = twinA.Progression.SaveString(); ulong polledHash = twinA.ComputeWorldHash();
        for (int i = 0; i < 50; i++) { twinA.SerachBark(DialogueKind.None); var unused = twinA.SerachLoreContext; }
        check(twinA.Progression.SaveString() == polled && twinA.ComputeWorldHash() == polledHash, "serach-bark-and-context-are-read-only");

        // The bell guard: asked only after the wanderer looked at him; three pages, remembered once.
        var guardWorld = AtSerach(claimed);
        check(guardWorld.CanSpeakToSerach && !guardWorld.CanAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskGuard),
            "serach-lore-guard-not-before-looking-at-him");
        long[] spot = CourtTests.NearestFreeCell(CourtLore.Traces[SerachLore.BellGuardTraceId]);
        check(spot.Length == 2 && CourtTests.WalkTo(guardWorld, spot[0], spot[1], 400) &&
            guardWorld.ActOnHunger(HungerAction.ReadCourtTrace).Text.StartsWith("Die letzte Wache") &&
            guardWorld.Progression.HeroHasSeenBellGuard && guardWorld.Progression.HeroMemory == HeroMemoryState.Empty,
            "serach-lore-reading-the-last-watch-shows-the-guard");
        check(CourtTests.WalkTo(guardWorld, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 400) &&
            guardWorld.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskGuard, out var why) && why == SerachLoreLine.GuardWhy &&
            !guardWorld.TryAnswerSerachLore(why, SerachLoreAnswer.AskProclaimed, out _) &&
            guardWorld.TryAnswerSerachLore(why, SerachLoreAnswer.AskRelease, out var release) && release == SerachLoreLine.GuardRelease &&
            guardWorld.TryAnswerSerachLore(release, SerachLoreAnswer.AskProclaimed, out var proclaimed) && proclaimed == SerachLoreLine.GuardProclaimed &&
            guardWorld.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskGuard, out _) &&
            guardWorld.Progression.Social.Forge.Archive.Events.Count(e => e.Context == SerachLore.GuardContext) == 1,
            "serach-lore-bell-guard-three-pages-remembered-once");
        check(!guardWorld.CanAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskQueen) &&
            !guardWorld.CanAnswerSerachLore(SerachLoreLine.QueenWho, SerachLoreAnswer.AskQueenCrypt) &&
            !guardWorld.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskQueen, out _),
            "serach-lore-ash-queen-closed-without-a-source");

        // Save, reload and travel keep Serach's memory; the bell guard stays known from the archived visit.
        string guarded = guardWorld.Progression.SaveString();
        check(CharacterProgression.TryLoad(guarded, out var reloaded) && reloaded.SaveString() == guarded &&
            reloaded.SerachRemembers(SerachLore.WarningContext) && reloaded.SerachRemembers(SerachLore.HeroContext) &&
            reloaded.SerachRemembers(SerachLore.GuardContext) && !reloaded.SerachRemembers(SerachLore.PastContext) &&
            reloaded.HeroHasSeenBellGuard, "serach-lore-memory-save-reload");
        var resumed = World(guarded);
        check(resumed.ComputeWorldHash() == World(guarded).ComputeWorldHash() && resumed.SerachLoreContext.Warned,
            "serach-lore-reload-deterministic");
        check(CourtTests.WalkTo(guardWorld, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 400, 1500), "serach-lore-path-to-the-village");
        var village = guardWorld.TryTraversePassage();
        check(village != null && village.IsVillage && village.Progression.SerachRemembers(SerachLore.GuardContext) &&
            village.Progression.HeroHasSeenBellGuard && !village.CanAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics) &&
            village.SerachBark(DialogueKind.None) == -1, "serach-lore-memory-survives-travel-and-stays-in-aschenwacht");
        check(CharacterProgression.TryLoad(village.Progression.SaveString(), out var settled) &&
            settled.SaveString() == village.Progression.SaveString() && settled.HeroHasSeenBellGuard,
            "serach-lore-village-save-roundtrip");
        return afterWarning;
    }

    /// <summary>The wanderer recognised the order's banner before meeting Serach; the past opens after the warning.</summary>
    private static void RecognisedCourtChain(string portal, Action<bool, string> check)
    {
        var court = World(portal);
        check(court.Progression.HeroMemory == HeroMemoryState.Empty, "serach-memory-empty-on-waking");
        long[] banner = CourtTests.NearestFreeCell(CourtLore.Traces[SerachLore.RecognitionTraceId]);
        int beforeEvents = court.Progression.Social.Forge?.Archive.Events.Count ?? 0;
        check(banner.Length == 2 && CourtTests.WalkTo(court, banner[0], banner[1], 400) &&
            court.ActOnHunger(HungerAction.ReadCourtTrace).Text.StartsWith("Das Banner des Ordens") &&
            court.Progression.HeroMemory == HeroMemoryState.Fragmented &&
            (court.Progression.Social.Forge?.Archive.Events.Count ?? 0) == beforeEvents && court.Progression.SerachTrust == 0,
            "serach-memory-banner-recognition-fragments-without-telling-serach");
        check(CourtTests.WalkTo(court, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500) && court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Ask, out _) &&
            court.RecordSerachMeeting(), "serach-memory-meeting-after-recognition");
        check(!court.CanAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskPast), "serach-lore-past-waits-for-the-warning");
        check(court.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskKnow, out _) &&
            Offered(court, SerachLoreLine.Topics).SequenceEqual(new[] { SerachLoreAnswer.AskKnow, SerachLoreAnswer.AskPast, SerachLoreAnswer.ClaimHero }),
            "serach-lore-past-offered-after-warning-and-recognition");
        string beforePast = court.Progression.SaveString();
        check(court.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskPast, out var past) && past == SerachLoreLine.Past &&
            court.SerachLoreContext.PastTold && court.Progression.HeroMemory == HeroMemoryState.Fragmented &&
            court.Progression.SaveString() != beforePast, "serach-lore-past-remembered-memory-state-unchanged");
        var heard = StandAndListen(court, 9000);
        check(heard.Any(b => b.Value == SerachLore.LookAgainBark), "serach-bark-look-again-after-the-past-conversation");
        string told = court.Progression.SaveString();
        check(CharacterProgression.TryLoad(told, out var loaded) && loaded.SaveString() == told &&
            loaded.HeroMemory == HeroMemoryState.Fragmented && loaded.SerachRemembers(SerachLore.PastContext),
            "serach-memory-and-past-survive-reload");
        check(CourtTests.WalkTo(court, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 400, 1500), "serach-memory-path-to-the-village");
        var village = court.TryTraversePassage();
        check(village != null && village.Progression.HeroMemory == HeroMemoryState.Fragmented &&
            village.Progression.SerachRemembers(SerachLore.PastContext), "serach-memory-fragment-survives-leaving-aschenwacht");
    }

    private static void WrongKnowledgeSources(string warned, Action<bool, string> check)
    {
        // A first meeting Serach only heard of from Ilyan is no meeting of his own.
        var hearsay = World(CourtAtPortal(91).Progression.SaveString());
        check(CourtTests.WalkTo(hearsay, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500), "serach-wrong-source-speaker-reached");
        hearsay.Progression.Social.EnableForge();
        var forge = hearsay.Progression.Social.Forge;
        forge.BindResident("serach", "traveler");
        var meeting = forge.Archive.Append(MemoryKind.Greeting, "player", SerachLore.Speaker, forge.ProcessedTicks, 5000, true,
            SerachLore.MeetingContext, new RelationshipChange());
        check(forge.Archive.Perceive("ilyan", meeting.Id, KnowledgeOrigin.Witnessed, forge.ProcessedTicks, null) &&
            forge.Archive.Report("ilyan", SerachLore.Speaker, meeting.Id, forge.ProcessedTicks) &&
            forge.Archive.Get(SerachLore.Speaker).Knowledge(meeting.Id).Origin == KnowledgeOrigin.Reported,
            "serach-wrong-source-meeting-reported-by-ilyan");
        check(!hearsay.Progression.SerachFirstMeeting && !hearsay.CanAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics) &&
            StandAndListen(hearsay, 1200).Count == 0, "serach-wrong-source-hearsay-meeting-opens-nothing");

        // A warning Serach only heard of, or another resident's memory of it, does not count as his own.
        var reported = AtSerach(warned);
        check(reported.CanSpeakToSerach && reported.SerachLoreContext.Warned, "serach-wrong-source-warned-world-reached");
        var reportedForge = reported.Progression.Social.Forge;
        var claim = reportedForge.Archive.Append(MemoryKind.SemanticClaim, "player", SerachLore.Speaker, reportedForge.ProcessedTicks,
            SerachLore.TopicImportance, true, SerachLore.PastContext, new RelationshipChange());
        check(reportedForge.Archive.Perceive("ilyan", claim.Id, KnowledgeOrigin.Witnessed, reportedForge.ProcessedTicks, null) &&
            !reported.Progression.SerachRemembers(SerachLore.PastContext) && !reported.SerachLoreContext.PastTold,
            "serach-wrong-source-another-residents-memory-is-not-serachs");
        check(reportedForge.Archive.Report("ilyan", SerachLore.Speaker, claim.Id, reportedForge.ProcessedTicks) &&
            !reported.Progression.SerachRemembers(SerachLore.PastContext) && !reported.SerachLoreContext.PastTold,
            "serach-wrong-source-reported-topic-is-not-remembered");
        check(!CharacterProgression.TryLoad(reported.Progression.SaveString(), out _), "serach-wrong-source-reported-topic-rejected-on-load");

        // Player knowledge is not figure memory and not Serach's memory: all traces read, every topic told, highest trust –
        // the Ash Queen stays closed and the figure's memory only follows its own recognition.
        var everything = AtSerach(warned);
        check(everything.CanSpeakToSerach, "serach-wrong-source-full-world-reached");
        // From Serach's place in the bell court the wanderer reads the traces on his way south; he meets the Aschbeter before
        // that guardian shuffles after him and stands in the way (#323 moved Serach, and with him the start of this walk).
        foreach (CourtTrace trace in CourtLore.Traces.Reverse())
        {
            long[] cell = CourtTests.NearestFreeCell(trace);
            if (cell.Length == 2 && CourtTests.WalkTo(everything, cell[0], cell[1], 1500)) everything.ActOnHunger(HungerAction.ReadCourtTrace);
        }
        var everythingForge = everything.Progression.Social.Forge;
        var gift = everythingForge.Archive.Append(MemoryKind.Help, "player", SerachLore.Speaker, everythingForge.ProcessedTicks, 9000, true,
            "serach.test.trust", new RelationshipChange(trust: 10000));
        everythingForge.Archive.Perceive(SerachLore.Speaker, gift.Id, KnowledgeOrigin.Self, everythingForge.ProcessedTicks, null);
        check(everything.Progression.CourtTraces == CourtLore.AllTraces && everything.Progression.SerachTrust == 100 &&
            CourtTests.WalkTo(everything, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500), "serach-wrong-source-all-traces-and-full-trust");
        foreach (var answer in new[] { SerachLoreAnswer.AskPast, SerachLoreAnswer.ClaimHero, SerachLoreAnswer.AskGuard })
            everything.TryAnswerSerachLore(SerachLoreLine.Topics, answer, out _);
        check(everything.Progression.HeroMemory == HeroMemoryState.Fragmented && !everything.Progression.HeroKnowsAshQueenName &&
            !everything.CanAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskQueen) &&
            SerachLore.TopicContexts.Count(everything.Progression.SerachRemembers) == 4,
            "serach-wrong-source-no-queen-no-awakening-from-trust-or-player-knowledge");
        check(LivingChronicle.VisibleToPlayer(everything.Progression).All(e => e.SourceNpcId != SerachLore.Speaker &&
            !everything.Progression.Social.Forge.Archive.Events[(int)e.EventId - 1].Context.StartsWith(SerachLore.TopicPrefix, StringComparison.Ordinal)),
            "serach-wrong-source-serachs-memory-is-not-the-players-chronicle");
    }

    private static void BellAndGuard(string portal, Action<bool, string> check)
    {
        var world = World(portal);
        check(CourtTests.WalkTo(world, 0, 40000, 1800) && world.TryFollowSerachLead(SerachLead.Nights),
            "vey-read-order-book");
        check(CourtTests.WalkTo(world, 0, 49000, 1500) && !world.TryFollowSerachLead(SerachLead.Clapper),
            "vey-clapper-needs-the-tower");
        var guard = CourtTests.NearestFreeCell(CourtLore.Traces[6]);
        var tower = CourtTests.NearestFreeCell(CourtLore.Traces[7]);
        check(CourtTests.WalkTo(world, guard[0], guard[1], 1500), "vey-reach-guard");
        check(!world.TryFollowSerachLead(SerachLead.Oath) &&
            world.ReadWorldTrace(6).Accepted && world.TryFollowSerachLead(SerachLead.Oath) &&
            world.TryFollowSerachLead(SerachLead.ReleaseGuard) && !world.TryFollowSerachLead(SerachLead.RenewGuard),
            "vey-oath-needs-last-watch-and-is-exclusive");
        check(CourtTests.WalkTo(world, tower[0], tower[1], 1500) && world.ReadWorldTrace(7).Accepted &&
            !world.TryFollowSerachLead(SerachLead.Ring), "vey-no-free-bell");
        check(CourtTests.WalkTo(world, 0, 49000, 1500) && world.TryFollowSerachLead(SerachLead.Clapper) &&
            !world.TryFollowSerachLead(SerachLead.Cast), "vey-cast-only-in-smithy");
        // The smithy building is a setup fixture; every subsequent movement and quest receipt
        // is produced by the actual passage, room-door and interaction APIs.
        check(CourtTests.WalkTo(world, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 1500),
            "vey-walk-clapper-to-village-passage");
        var village = world.TryTraversePassage();
        if (village == null || !village.IsVillage) throw new Exception("vey village passage unavailable");
        if (village.ArrivalScenePending) check(village.CompleteArrivalScene(), "vey-village-arrival");
        village.Progression.Houses.Complete(VillagePlace.Smithy);
        var smithy = VillagePlace.Smithy;
        VillagePlaceTests.Walk(village, VillagePlaceLayout.LeaveXmm(smithy), VillagePlaceLayout.LeaveZmm(smithy));
        check(!village.TryFollowSerachLead(SerachLead.Cast) && !village.TryEnterPlace(), "vey-no-cast-outside-door");
        village.SetMoveInput(-VillagePlaceLayout.DoorOutX(smithy) * 10000, -VillagePlaceLayout.DoorOutZ(smithy) * 10000);
        for (int tick = 0; tick < 12 && village.WalkingIntoHouse == VillagePlace.None; tick++) village.Step();
        check(village.WalkingIntoHouse == smithy && village.TryEnterPlace() &&
            village.InsidePlace == smithy, "vey-enter-smithy-with-clapper");
        // The smith can be addressed from the walkable room entrance, not from inside the forge furniture.
        check(village.TryLocateSerachLead(SerachLead.Cast, out long smithX, out long smithZ) &&
            smithX == VillageEconomyLayout.StandXmm(VillageSpot.Smithy) &&
            smithZ == VillageEconomyLayout.StandZmm(VillageSpot.Smithy) &&
            village.TryFollowSerachLead(SerachLead.Cast) && !village.TryFollowSerachLead(SerachLead.Cast),
            "vey-real-smithy-cast-once");
        VillagePlaceTests.Walk(village, VillagePlaceLayout.EnterXmm(smithy), VillagePlaceLayout.EnterZmm(smithy));
        village.SetMoveInput(VillagePlaceLayout.RoomOutX * 10000, VillagePlaceLayout.RoomOutZ * 10000);
        for (int tick = 0; tick < 12 && !village.WalkingOutOfRoom; tick++) village.Step();
        check(village.WalkingOutOfRoom && village.TryLeavePlace(), "vey-leave-smithy");
        VillagePlaceTests.Walk(village, 0, ArenaSimulation.ReturnPassageZmm);
        var returnCourt = village.TryTraversePassage();
        if (returnCourt == null || !returnCourt.InCourt) throw new Exception("vey return passage unavailable");
        string prepared = returnCourt.Progression.SaveString();
        check(Load(prepared).HasSerachLead(SerachLead.Cast), "vey-real-cast-persisted-after-return");
        check(!returnCourt.Progression.RavenProtectionEligible && !returnCourt.TryFollowRavenLead(RavenLead.Guide),
            "raven-refuge-undecided-bell-is-not-a-decision");
        var forged = World(prepared).Progression;
        forged.Social.Forge.Archive.Append(MemoryKind.Visit,"player","player",forged.Social.Forge.ProcessedTicks,
            SerachLore.TopicImportance,true,RavenHistory.Key(RavenLead.Guide),new RelationshipChange());
        check(!CharacterProgression.TryLoad(forged.SaveString(),out _),"raven-refuge-forged-guide-before-terminal-choice-rejected");
        foreach (var choice in new[] { SerachLead.Ring, SerachLead.Silence, SerachLead.Shatter })
        {
            var branch = World(prepared);
            var expected = choice == SerachLead.Ring ? BellState.Ringing :
                choice == SerachLead.Shatter ? BellState.Broken : BellState.Silent;
            check(CourtTests.WalkTo(branch, tower[0], tower[1], 1800) && branch.TryFollowSerachLead(choice) &&
                !branch.TryFollowSerachLead(SerachLead.Ring) && !branch.TryFollowSerachLead(SerachLead.Shatter) &&
                !branch.TryFollowSerachLead(SerachLead.Silence), "vey-tower-exclusive-" + choice);
            check(branch.BellSheltersHero == (expected == BellState.Ringing) &&
                Load(branch.Progression.SaveString()).Bell == expected &&
                branch.Progression.SerachFlame.IsDefault && !branch.Progression.SerachFirstMeeting,
                "vey-local-bell-independent-" + choice);
            RavenRefugeRoute(branch, choice, check);
        }
    }

    private static void RavenRefugeRoute(ArenaSimulation world, SerachLead bell, Action<bool, string> check)
    {
        bool eligible = bell != SerachLead.Ring;
        check(world.Progression.RavenProtectionEligible == eligible &&
              !world.Progression.RavenRefugeOpen && !world.Progression.RavenRefugeVisited,
            "raven-refuge-terminal-unprotected-only-" + bell);
        check(CourtTests.WalkTo(world, RavenRefuge.GuideX, RavenRefuge.GuideZ, 1800), "raven-refuge-guide-reachable-" + bell);
        check(world.TryFollowRavenLead(RavenLead.Guide) == eligible, "raven-refuge-guide-gate-" + bell);
        if (!eligible) return;
        check(!world.TryFollowRavenLead(RavenLead.Guide) && !world.TryFollowRavenLead(RavenLead.Dream),
            "raven-refuge-guide-once-and-no-skipped-ritual-" + bell);
        check(CourtTests.WalkTo(world, RavenRefuge.DeathX, RavenRefuge.DeathZ, 1800) &&
              !world.TryFollowRavenLead(RavenLead.Death), "raven-refuge-wrong-order-harmless-" + bell);
        check(CourtTests.WalkTo(world, RavenRefuge.LifeX, RavenRefuge.LifeZ, 1800) &&
              world.TryFollowRavenLead(RavenLead.Life) && !world.TryFollowRavenLead(RavenLead.Life),
            "raven-refuge-real-life-sign-once-" + bell);
        check(CourtTests.WalkTo(world, RavenRefuge.DeathX, RavenRefuge.DeathZ, 1800) &&
              world.TryFollowRavenLead(RavenLead.Death), "raven-refuge-real-death-sign-" + bell);
        check(CourtTests.WalkTo(world, RavenRefuge.DreamX, RavenRefuge.DreamZ, 1800) &&
              world.TryFollowRavenLead(RavenLead.Dream) && !world.Progression.RavenRefugeOpen,
            "raven-refuge-real-dream-sign-still-needs-opening-" + bell);
        check(CourtTests.WalkTo(world, RavenRefuge.DoorX, RavenRefuge.DoorZ, 1800) &&
              world.TryFollowRavenLead(RavenLead.Open) && world.Progression.RavenRefugeOpen,
            "raven-refuge-open-real-hidden-plate-" + bell);
        check(world.AtRavenRefugeDoor, "raven-refuge-entry-in-reach-" + bell);
        var inside = world.TryTraversePassage();
        if (inside == null) throw new Exception("raven refuge route unavailable");
        check(inside.InRavenRefuge && !inside.InCourt && inside.Progression.RavenRefugeVisited &&
              !inside.AtWorldPassage && inside.Monsters.Count == 0 &&
              inside.CanStand(inside.PlayerXmm,inside.PlayerZmm) && !inside.CanStand(0,0) &&
              !inside.BellSheltersHero && !AreArpg.UnityClient.WorldHorizonSite.IsOutdoors(inside) &&
              !inside.NearCheckpointLantern && inside.PlayerHealth==world.PlayerHealth && inside.Resource==world.Resource,
            "raven-refuge-actual-safe-room-" + bell);
        var loaded = World(inside.SaveHealthCheckpoint());
        check(loaded.InRavenRefuge && loaded.Progression.RavenRefugeVisited &&
              loaded.Progression.Bell == (bell == SerachLead.Shatter ? BellState.Broken : BellState.Silent) &&
              loaded.ResumeHealthCheckpoint() && loaded.PlayerHealth==inside.PlayerHealth,
            "raven-refuge-cold-load-room-bell-and-health-" + bell);
        VillagePlaceTests.Walk(loaded, RavenRefuge.ExitX, RavenRefuge.ExitZ);
        var outside = loaded.TryTraversePassage();
        if (outside == null) throw new Exception("raven refuge exit unavailable");
        check(outside.InCourt && !outside.InRavenRefuge && outside.Progression.RavenRefugeOpen &&
              outside.Progression.RavenRefugeVisited && !outside.AtRavenRefugeDoor,
            "raven-refuge-real-exit-no-passage-loop-" + bell);
        check(CourtTests.WalkTo(outside, RavenRefuge.DoorX, RavenRefuge.DoorZ, 1500) &&
              outside.TryTraversePassage()?.InRavenRefuge == true, "raven-refuge-repeated-return-" + bell);
    }

    private static void ChronicleSource(string warned, Action<bool, string> check)
    {
        var world = AtSerach(warned);
        check(!world.TryFollowSerachLead(SerachLead.Chronicle) && !world.Progression.HeroKnowsAshQueenName,
            "chronicle-cannot-read-at-serach");
        check(CourtTests.WalkTo(world, 0, 47000, 1500) && !world.Progression.HeroKnowsAshQueenName,
            "chronicle-proximity-grants-nothing");
        check(world.TryFollowSerachLead(SerachLead.Chronicle) && world.Progression.HeroKnowsAshQueenName &&
            !world.TryFollowSerachLead(SerachLead.Chronicle), "chronicle-read-exactly-once");
        var twin = AtSerach(warned);
        check(CourtTests.WalkTo(twin, 0, 47000, 1500) && twin.TryFollowSerachLead(SerachLead.Chronicle) &&
            twin.ComputeWorldHash() == world.ComputeWorldHash() && twin.Progression.SaveString() == world.Progression.SaveString(),
            "chronicle-replay-same-world-and-save");
        var stranger = CourtAtPortal(91);
        check(CourtTests.WalkTo(stranger, 0, 47000, 1800) && stranger.TryFollowSerachLead(SerachLead.Chronicle) &&
            !stranger.Progression.SerachFirstMeeting, "chronicle-does-not-create-a-meeting");
        var strangerBack = AtSerach(stranger.Progression.SaveString());
        check(strangerBack.RecordSerachMeeting() && !strangerBack.CanAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskQueen) &&
            strangerBack.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskKnow, out _) &&
            strangerBack.CanAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskQueen), "chronicle-still-needs-warning");
        var back = AtSerach(world.Progression.SaveString());
        check(back.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskQueen, out var line) &&
            line == SerachLoreLine.QueenWho && back.TryAnswerSerachLore(line, SerachLoreAnswer.AskQueenCrypt, out _),
            "chronicle-opens-original-dialogue-after-load");
        check(Load(back.Progression.SaveString()).SerachRemembers(SerachLore.QueenContext),
            "chronicle-talking-is-separate-from-reading");
        var forged = Load(warned);
        Tell(forged.Social.Forge, SerachLore.QueenContext);
        check(!CharacterProgression.TryLoad(forged.SaveString(), out _), "chronicle-rejects-queen-topic-without-book");
    }

    private static void TrustProjection(string warned, Action<bool, string> check)
    {
        var p = Load(warned);
        var forge = p.Social.Forge;
        check(p.SerachTrust == 0, "serach-trust-starts-at-zero");
        ulong tick = forge.ProcessedTicks;
        var help = forge.Archive.Append(MemoryKind.Help, "player", SerachLore.Speaker, tick, 5000, true, "serach.test.help",
            new RelationshipChange(trust: 1200));
        forge.Archive.Perceive(SerachLore.Speaker, help.Id, KnowledgeOrigin.Self, tick, null);
        check(p.SerachTrust == 12, "serach-trust-follows-a-real-known-event");
        var rumor = forge.Archive.Append(MemoryKind.Help, "player", "ilyan", tick, 5000, true, "serach.test.rumor",
            new RelationshipChange(trust: 2000));
        forge.Archive.Perceive("ilyan", rumor.Id, KnowledgeOrigin.Self, tick, null);
        check(p.SerachTrust == 12, "serach-trust-ignores-what-serach-does-not-know");
        check(forge.Archive.Report("ilyan", SerachLore.Speaker, rumor.Id, tick) && p.SerachTrust == 18,
            "serach-trust-weighs-a-report-lower");
        check(forge.Archive.Learn(SerachLore.Speaker, rumor.Id, KnowledgeOrigin.Refuted, SerachLore.Speaker, tick) && p.SerachTrust == 12,
            "serach-trust-refuted-report-withdraws-only-its-share");
        string trusted = p.SaveString();
        check(CharacterProgression.TryLoad(trusted, out var back) && back.SerachTrust == 12 && back.SaveString() == trusted,
            "serach-trust-survives-reload");
        var theft = forge.Archive.Append(MemoryKind.Theft, "player", SerachLore.Speaker, tick, 8000, true, "serach.test.theft",
            new RelationshipChange(trust: -9000));
        forge.Archive.Perceive(SerachLore.Speaker, theft.Id, KnowledgeOrigin.Self, tick, null);
        check(p.SerachTrust == 0, "serach-trust-never-below-zero");
        check(CharacterProgression.CreateEntryProfile().SerachTrust == 0 && CharacterProgression.CreateEntryProfile().Bell == BellState.Silent,
            "serach-trust-and-bell-without-an-archive");
    }

    private static void RejectedSaves(string warned, Action<bool, string> check)
    {
        check(CharacterProgression.TryLoad(warned, out var valid) && valid.SaveString() == warned, "serach-lore-valid-save-loads");
        var cases = new List<KeyValuePair<string, Action<NpcForgeState>>>
        {
            new KeyValuePair<string, Action<NpcForgeState>>("duplicate-warning", f => Tell(f, SerachLore.WarningContext)),
            new KeyValuePair<string, Action<NpcForgeState>>("unknown-topic", f => Tell(f, "serach.lore.secret")),
            new KeyValuePair<string, Action<NpcForgeState>>("wrong-importance", f => Tell(f, SerachLore.HeroContext, importance: 4001)),
            new KeyValuePair<string, Action<NpcForgeState>>("trust-impact", f => Tell(f, SerachLore.HeroContext, trust: 100)),
            new KeyValuePair<string, Action<NpcForgeState>>("not-essential", f => Tell(f, SerachLore.HeroContext, essential: false)),
            new KeyValuePair<string, Action<NpcForgeState>>("unperceived", f => Tell(f, SerachLore.HeroContext, perceive: false)),
        };
        foreach (var bad in cases)
        {
            var p = Load(warned);
            bad.Value(p.Social.Forge);
            check(!CharacterProgression.TryLoad(p.SaveString(), out _), "serach-lore-rejects-" + bad.Key);
        }
        // A topic before the warning, or before any meeting of Serach's own, cannot be restored either.
        var court = World(CourtAtPortal(91).Progression.SaveString());
        court.Progression.Social.EnableForge();
        court.Progression.Social.Forge.BindResident("serach", "traveler");
        Tell(court.Progression.Social.Forge, SerachLore.WarningContext);
        check(!CharacterProgression.TryLoad(court.Progression.SaveString(), out _), "serach-lore-rejects-topic-before-meeting");
        var early = Load(MeetingOnly());
        Tell(early.Social.Forge, SerachLore.HeroContext);
        check(!CharacterProgression.TryLoad(early.SaveString(), out _), "serach-lore-rejects-hero-claim-before-warning");
        var guardFirst = Load(MeetingOnly());
        Tell(guardFirst.Social.Forge, SerachLore.GuardContext);
        check(CharacterProgression.TryLoad(guardFirst.SaveString(), out var guardLoaded) && guardLoaded.SaveString() == guardFirst.SaveString(),
            "serach-lore-guard-needs-no-warning");
    }

    private static void LegacySavesUnchanged(Action<bool, string> check)
    {
        int loaded = 0;
        bool unchanged = true;
        foreach (string file in new[] { "causal-legacy-saves.txt", "causal-migration-current.txt", "region-checkpoints-2f296b2.txt",
            "woodland-legacy-9ef9b1d-saves.txt", "economy-ac22-v1.txt" })
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", file);
            if (!File.Exists(path)) { unchanged = false; continue; }
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                int tab = line.LastIndexOf('\t');
                if (tab >= 0) line = line.Substring(tab + 1);
                if (line.Length == 0 || !CharacterProgression.TryLoad(line, out var p)) continue;
                loaded++;
                string resaved = p.SaveString();
                var states = new object[] { p.SerachTrust, p.HeroMemory, p.Bell, p.HeroHasSeenBellGuard, p.HeroKnowsAshQueenName,
                    SerachLore.TopicContexts.Count(p.SerachRemembers) };
                unchanged &= p.SaveString() == resaved && (int)states[0] == 0 && (int)states[5] == 0 &&
                    CharacterProgression.TryLoad(resaved, out var again) && again.SaveString() == resaved;
            }
        }
        check(unchanged && loaded == 28, "serach-lore-legacy-saves-load-and-resave-unchanged");
        string meeting = MeetingOnly();
        check(CharacterProgression.TryLoad(meeting, out var met) && met.SaveString() == meeting && met.SerachFirstMeeting &&
            SerachLore.TopicContexts.Count(met.SerachRemembers) == 0, "serach-lore-meeting-save-from-before-stays-byte-identical");
    }

    private static List<SerachLoreAnswer> Offered(ArenaSimulation world, SerachLoreLine line) =>
        AllAnswers.Where(a => world.CanAnswerSerachLore(line, a)).ToList();

    /// <summary>Stand still and collect the barks Serach speaks, as the runtime polls them after each tick.</summary>
    private static List<KeyValuePair<ulong, int>> StandAndListen(ArenaSimulation world, int ticks)
    {
        var heard = new List<KeyValuePair<ulong, int>>();
        world.SetMoveInput(0, 0);
        for (int i = 0; i < ticks; i++)
        {
            world.Step();
            int bark = world.SerachBark(DialogueKind.None);
            if (bark >= 0) heard.Add(new KeyValuePair<ulong, int>(world.CurrentTick, bark));
        }
        return heard;
    }

    private static void Tell(NpcForgeState forge, string context, int importance = -1, int trust = 0, bool essential = true, bool perceive = true)
    {
        var ev = forge.Archive.Append(MemoryKind.SemanticClaim, "player", SerachLore.Speaker, forge.ProcessedTicks,
            importance < 0 ? SerachLore.TopicImportance : importance, essential, context, new RelationshipChange(trust: trust));
        if (perceive) forge.Archive.Perceive(SerachLore.Speaker, ev.Id, KnowledgeOrigin.Self, forge.ProcessedTicks, null);
    }

    private static string _meetingOnly;
    private static string MeetingOnly()
    {
        if (_meetingOnly != null) return _meetingOnly;
        var court = World(CourtAtPortal(91).Progression.SaveString());
        if (!CourtTests.WalkTo(court, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500) || !court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Ask, out _) ||
            !court.RecordSerachMeeting()) throw new Exception("serach meeting fixture failed");
        return _meetingOnly = court.Progression.SaveString();
    }

    internal static ArenaSimulation CourtAtPortal(ulong seed)
    {
        var crypt = new ArenaSimulation(seed, CharacterProgression.CreateEntryProfile(), BigInteger.One, LootCatalog.Version1);
        foreach (var enemy in crypt.Monsters) { enemy.Xmm = 1000; enemy.Zmm = 0; enemy.Health = 1; }
        crypt.ActivateSkill(3);
        while (crypt.LootOnGround) if (!crypt.TryCollectLoot()) throw new Exception("crypt loot out of reach");
        HunterEncounterTests.Move(crypt, 0, 24000);
        return crypt.TryTraversePassage() ?? throw new Exception("court not reached");
    }

    private static ArenaSimulation AtSerach(string save)
    {
        var world = World(save);
        if (!CourtTests.WalkTo(world, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500) || !world.CanSpeakToSerach) throw new Exception("serach not reached");
        return world;
    }

    private static ArenaSimulation World(string save) => new ArenaSimulation(91, Load(save), BigInteger.One, LootCatalog.Version1);

    private static CharacterProgression Load(string save)
    {
        if (!CharacterProgression.TryLoad(save, out var p)) throw new Exception("serach lore save refused");
        return p;
    }
}
