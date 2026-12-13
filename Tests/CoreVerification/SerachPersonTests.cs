using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// #180 / #182 boundary: Serach stays one canonical person (resident.serach) with one monotone life state. The wickwarden
/// and the human share memory, trust, lore offers and barks; a dead Serach keeps the archive but no longer speaks. The
/// post-quest dialogue state is post_revelation and opens with the already published return reply. Conditions for the
/// transition itself remain #182's; these tests only refuse invented ones.
/// </summary>
internal static class SerachPersonTests
{
    private static readonly SerachLoreAnswer[] AllAnswers = (SerachLoreAnswer[])Enum.GetValues(typeof(SerachLoreAnswer));
    private static readonly SerachLoreLine[] AllLines = (SerachLoreLine[])Enum.GetValues(typeof(SerachLoreLine));

    public static void Run(Action<bool, string> check)
    {
        StateRules(check);
        TransitionRules(check);
        DialogueAndBarks(check);
        Persistence(check);
        LegacySavesUnchanged(check);
        PostQuestState(check);
    }

    private static void StateRules(Action<bool, string> check)
    {
        var deadWickwarden = new SerachPersonState(SerachRole.Wickwarden, SerachLife.Dead);
        var humanAlive = new SerachPersonState(SerachRole.Human, SerachLife.Alive);
        var humanDead = new SerachPersonState(SerachRole.Human, SerachLife.Dead);
        check(SerachPersonState.Section == "serach.person" && SerachPersonState.Identity == "resident.serach" &&
            SerachPersonState.Default.Role == SerachRole.Wickwarden && SerachPersonState.Default.Life == SerachLife.Alive &&
            SerachPersonState.Default.IsDefault && SerachPersonState.Default.IsValid && SerachPersonState.Default.CanSpeak &&
            SerachPersonState.Default.Token == null, "serach-person-default-is-the-wickwarden-alive-without-a-section");
        check(humanAlive.IsValid && humanAlive.CanSpeak && humanAlive.Token == "1,ha" &&
            humanDead.IsValid && !humanDead.CanSpeak && humanDead.Token == "1,hx" &&
            !deadWickwarden.IsValid && !new SerachPersonState((SerachRole)7, SerachLife.Alive).IsValid &&
            !new SerachPersonState(SerachRole.Human, (SerachLife)7).IsValid,
            "serach-person-only-the-three-canonical-states-exist");
        check(SerachPersonState.TryRead("1,ha", out var readHuman) && readHuman == humanAlive &&
            SerachPersonState.TryRead("1,hx", out var readDead) && readDead == humanDead &&
            !SerachPersonState.TryRead(null, out _) && !SerachPersonState.TryRead("", out _) &&
            !SerachPersonState.TryRead("1,da", out _) && !SerachPersonState.TryRead("1,dx", out _) &&
            !SerachPersonState.TryRead("1,HA", out _) && !SerachPersonState.TryRead("1,ha ", out _) &&
            !SerachPersonState.TryRead("2,ha", out _) && !SerachPersonState.TryRead("1,ha\n", out _),
            "serach-person-token-is-exact-canonical-and-refuses-every-forgery");
        check(SerachPersonState.Default.CanChangeTo(SerachPersonState.Default) &&
            SerachPersonState.Default.CanChangeTo(humanAlive) && !SerachPersonState.Default.CanChangeTo(humanDead) &&
            humanAlive.CanChangeTo(humanAlive) && humanAlive.CanChangeTo(humanDead) && !humanAlive.CanChangeTo(SerachPersonState.Default) &&
            humanDead.CanChangeTo(humanDead) && !humanDead.CanChangeTo(humanAlive) && !humanDead.CanChangeTo(SerachPersonState.Default) &&
            !deadWickwarden.CanChangeTo(humanDead),
            "serach-person-transitions-are-monotone-and-never-resurrect");
        var graph = new[] { SerachPersonState.Default, humanAlive, humanDead };
        bool[,] allowed = { { true, true, false }, { false, true, true }, { false, false, true } };
        bool graphOk = true;
        for (int from = 0; from < graph.Length; from++)
            for (int to = 0; to < graph.Length; to++)
                graphOk &= graph[from].CanChangeTo(graph[to]) == allowed[from, to];
        check(graphOk && !deadWickwarden.CanChangeTo(SerachPersonState.Default),
            "serach-person-three-state-graph-matches-the-wolfram-adjacency-matrix");
    }

    private static void TransitionRules(Action<bool, string> check)
    {
        string met = MeetingOnly();
        var p = Load(met);
        var humanAlive = new SerachPersonState(SerachRole.Human, SerachLife.Alive);
        var humanDead = new SerachPersonState(SerachRole.Human, SerachLife.Dead);
        check(p.SerachPerson.IsDefault && !p.TryGetSection(SerachPersonState.Section, out _) && p.SaveString() == met,
            "serach-person-meeting-save-stays-byte-identical-without-a-section");
        check(!p.SetSerachPerson(new SerachPersonState(SerachRole.Wickwarden, SerachLife.Dead)) &&
            !p.SetSerachPerson(humanDead) && p.SerachPerson.IsDefault && p.SaveString() == met,
            "serach-person-cannot-die-as-the-wickwarden-or-before-becoming-human");
        check(p.SetSerachPerson(humanAlive) && p.SerachPerson == humanAlive && p.SerachPerson.CanSpeak &&
            p.TryGetSection(SerachPersonState.Section, out string humanToken) && humanToken == "1,ha" &&
            p.SerachFirstMeeting && p.SerachTrust == 0 && p.HeroMemory == HeroMemoryState.Empty && p.SaveString() != met,
            "serach-person-human-keeps-identity-meeting-trust-and-memory");
        string human = p.SaveString();
        check(p.SetSerachPerson(humanAlive) && p.SaveString() == human, "serach-person-human-is-idempotent");
        check(!p.SetSerachPerson(SerachPersonState.Default) && !p.SetSerachPerson(new SerachPersonState(SerachRole.Wickwarden, SerachLife.Alive)) &&
            p.SerachPerson == humanAlive && p.SaveString() == human, "serach-person-cannot-become-the-wickwarden-again");
        check(p.SetSerachPerson(humanDead) && p.SerachPerson == humanDead && !p.SerachPerson.CanSpeak &&
            p.TryGetSection(SerachPersonState.Section, out string deadToken) && deadToken == "1,hx" && p.SaveString() != human,
            "serach-person-human-can-die-and-keeps-the-archive");
        string dead = p.SaveString();
        check(p.SetSerachPerson(humanDead) && p.SaveString() == dead, "serach-person-death-is-idempotent");
        check(!p.SetSerachPerson(humanAlive) && !p.SetSerachPerson(SerachPersonState.Default) &&
            p.SerachPerson == humanDead && p.SaveString() == dead, "serach-person-death-is-final-until-182-says-otherwise");
        check(CharacterProgression.TryLoad(human, out var loadedHuman) && loadedHuman.SerachPerson == humanAlive &&
            loadedHuman.SaveString() == human && CharacterProgression.TryLoad(dead, out var loadedDead) &&
            loadedDead.SerachPerson == humanDead && loadedDead.SaveString() == dead,
            "serach-person-both-non-default-states-survive-reload-byte-identically");
    }

    private static void DialogueAndBarks(Action<bool, string> check)
    {
        string met = MeetingOnly();
        var wick = AtSerach(met);
        var human = AtSerach(met);
        check(human.Progression.SetSerachPerson(new SerachPersonState(SerachRole.Human, SerachLife.Alive)),
            "serach-person-human-world-prepared");
        var wickContext = wick.SerachLoreContext;
        var humanContext = human.SerachLoreContext;
        check(wickContext.Role == SerachRole.Wickwarden && wickContext.Life == SerachLife.Alive &&
            humanContext.Role == SerachRole.Human && humanContext.Life == SerachLife.Alive &&
            human.CanSpeakToSerach, "serach-person-context-carries-role-and-life");
        bool sameOffers = true;
        foreach (var line in AllLines)
            foreach (var answer in AllAnswers)
                sameOffers &= wick.CanAnswerSerachLore(line, answer) == human.CanAnswerSerachLore(line, answer);
        check(sameOffers, "serach-person-human-offers-the-same-pages-as-the-wickwarden");
        var wickBarks = new List<int>();
        var humanBarks = new List<int>();
        for (int tick = 0; tick < 3000; tick++)
        {
            wickBarks.Add(SerachLore.BarkAt(91, (ulong)tick, wick.SerachLoreContext, DialogueKind.None));
            humanBarks.Add(SerachLore.BarkAt(91, (ulong)tick, human.SerachLoreContext, DialogueKind.None));
        }
        check(wickBarks.SequenceEqual(humanBarks) && humanBarks.Count(b => b >= 0) >= 3,
            "serach-person-human-keeps-the-same-bark-schedule");
        var fullContext = new SerachLoreContext(true, true, true, true, true, HeroMemoryState.Fragmented, false, true,
            BellState.Silent, SerachRole.Wickwarden, SerachLife.Alive);
        var wolfram = new (ulong Tick, int Bark)[]
        {
            (745, 4), (1197, 0), (1903, 9), (2308, 2), (2916, 8),
            (3537, 5), (4133, 7), (4943, 1), (5518, 3), (5940, 6),
        };
        bool matchesWolfram = SerachLore.BarkTick(91, 1) == 745 &&
            SerachLore.BarkOrder(91).SequenceEqual(new[] { 6, 4, 0, 9, 2, 8, 5, 7, 1, 3 });
        foreach (var expected in wolfram)
            matchesWolfram &= SerachLore.BarkAt(91, expected.Tick, fullContext, DialogueKind.None) == expected.Bark;
        check(matchesWolfram, "serach-person-bark-schedule-matches-the-wolfram-seed-91-vector");
        check(human.TryAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics, out var humanTopics) &&
            wick.TryAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics, out var wickTopics) && humanTopics == wickTopics &&
            human.TryAnswerSerachLore(humanTopics, SerachLoreAnswer.AskKnow, out var humanWarning) &&
            wick.TryAnswerSerachLore(wickTopics, SerachLoreAnswer.AskKnow, out var wickWarning) && humanWarning == wickWarning &&
            human.Progression.SerachRemembers(SerachLore.WarningContext) && wick.Progression.SerachRemembers(SerachLore.WarningContext),
            "serach-person-human-remembers-lore-first-hand-like-the-wickwarden");
        check(human.Progression.SetSerachPerson(new SerachPersonState(SerachRole.Human, SerachLife.Dead)) &&
            !human.CanSpeakToSerach && human.SerachLoreContext.Life == SerachLife.Dead &&
            human.SerachLoreContext.Role == SerachRole.Human, "serach-person-dead-is-not-in-reach");
        bool noOffers = true;
        foreach (var line in AllLines)
            foreach (var answer in AllAnswers)
                noOffers &= !human.CanAnswerSerachLore(line, answer);
        bool silent = true;
        for (int tick = 0; tick < 2000; tick++) silent &= human.SerachBark(DialogueKind.None) == -1;
        check(noOffers && silent && !human.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Ask, out _) &&
            !human.TryAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics, out _),
            "serach-person-dead-offers-no-page-and-no-bark");

        var deadContext = new SerachLoreContext(true, true, true, true, true, HeroMemoryState.Fragmented, false, true,
            BellState.Silent, SerachRole.Human, SerachLife.Dead);
        bool pureSilent = SerachLore.BarkAt(91, SerachLore.BarkTick(91, 1), deadContext, DialogueKind.None) == -1;
        for (int bark = 0; bark < SerachLore.BarkCount; bark++) pureSilent &= !SerachLore.BarkEligible(bark, deadContext);
        foreach (var line in AllLines)
            foreach (var answer in AllAnswers)
                pureSilent &= !SerachLore.Offers(deadContext, line, answer);
        check(pureSilent, "serach-person-dead-context-is-silent-even-with-full-reach-and-memory");
    }

    private static void Persistence(Action<bool, string> check)
    {
        string met = MeetingOnly();
        var p = Load(met);
        p.SetSerachPerson(new SerachPersonState(SerachRole.Human, SerachLife.Alive));
        string human = p.SaveString();
        check(CharacterProgression.TryLoad(human, out var loaded) && loaded.SerachPerson.Role == SerachRole.Human &&
            loaded.SerachPerson.Life == SerachLife.Alive && loaded.SaveString() == human,
            "serach-person-human-save-roundtrip");
        var world = World(human);
        check(world.Progression.SerachPerson == p.SerachPerson && world.ComputeWorldHash() == World(human).ComputeWorldHash(),
            "serach-person-human-world-is-deterministic");
        check(CourtTests.WalkTo(world, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 400, 1500), "serach-person-path-to-the-village");
        var village = world.TryTraversePassage();
        check(village != null && village.IsVillage && village.Progression.SerachPerson == p.SerachPerson && !village.CanSpeakToSerach,
            "serach-person-human-state-survives-travel");

        var deadP = Load(human);
        deadP.SetSerachPerson(new SerachPersonState(SerachRole.Human, SerachLife.Dead));
        string dead = deadP.SaveString();
        check(CharacterProgression.TryLoad(dead, out var deadLoaded) && deadLoaded.SerachPerson.Life == SerachLife.Dead &&
            !deadLoaded.SerachPerson.CanSpeak && deadLoaded.SaveString() == dead,
            "serach-person-dead-save-roundtrip");
        check(World(dead).Progression.SerachPerson.Life == SerachLife.Dead && World(dead).SerachBark(DialogueKind.None) == -1,
            "serach-person-dead-world-stays-silent");

        string[] forged = { "1,da", "1,dx", "", "2,ha", "1,HA", "1,ha ", "1,ha\n" };
        for (int i = 0; i < forged.Length; i++)
        {
            var bad = Load(met);
            bad.SetSection(SerachPersonState.Section, forged[i]);
            check(!CharacterProgression.TryLoad(bad.SaveString(), out _), "serach-person-rejects-forged-token-" + i);
        }
        var freshHuman = CharacterProgression.CreateEntryProfile();
        freshHuman.SetSection(SerachPersonState.Section, "1,ha");
        check(!CharacterProgression.TryLoad(freshHuman.SaveString(), out _), "serach-person-rejects-human-before-the-first-meeting");
        var freshDead = CharacterProgression.CreateEntryProfile();
        freshDead.SetSection(SerachPersonState.Section, "1,hx");
        check(!CharacterProgression.TryLoad(freshDead.SaveString(), out _), "serach-person-rejects-death-before-the-first-meeting");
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
                unchanged &= p.SerachPerson.IsDefault && !p.TryGetSection(SerachPersonState.Section, out _) &&
                    p.SaveString() == line && CharacterProgression.TryLoad(p.SaveString(), out var again) &&
                    again.SaveString() == line && again.SerachPerson.IsDefault;
            }
        }
        check(unchanged && loaded == 28, "serach-person-legacy-saves-load-and-resave-without-a-section");
    }

    private static void PostQuestState(Action<bool, string> check)
    {
        string[] lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "serach-quest-v1-f60219a-saves.txt"));
        check(lines.Length == 7, "serach-person-quest-fixtures-complete");
        string accepted = lines[5].Substring(17);
        check(Load(accepted).SerachDialogueState == AuthoredSerachBinding.LanternQuest,
            "serach-person-active-quest-stays-in-lantern-quest");
        var cases = new (string Name, SerachEmberChoice[] Choices, SerachQuestEnding Ending, string Key)[]
        {
            ("good", new[] { SerachEmberChoice.SpeakAndTake, SerachEmberChoice.SpeakAndTake, SerachEmberChoice.SpeakAndTake },
                SerachQuestEnding.Good, "return.good.reply"),
            ("neutral", new[] { SerachEmberChoice.SpeakAndTake, SerachEmberChoice.Take, SerachEmberChoice.SpeakAndTake },
                SerachQuestEnding.Neutral, "return.neutral.reply"),
            ("dark", new[] { SerachEmberChoice.SpeakAndTake, SerachEmberChoice.Extinguish, SerachEmberChoice.SpeakAndTake },
                SerachQuestEnding.Dark, "return.dark.reply"),
        };
        foreach (var c in cases)
        {
            string done = SerachEmberTests.Playthrough(check, accepted, "person-" + c.Name, c.Choices, false, false);
            var p = Load(done);
            check(p.SerachQuestStatus == "completed" && p.SerachEnding == c.Ending &&
                p.SerachDialogueState == AuthoredSerachBinding.PostRevelation &&
                SerachLore.CompletedLineKey(c.Ending) == c.Key && AuthoredSerachBinding.Keys.Contains(c.Key),
                "serach-person-completed-quest-is-post-revelation-with-the-published-" + c.Name + "-reply");
        }
        check(SerachLore.CompletedLineKey(SerachQuestEnding.None) == null,
            "serach-person-no-completed-line-without-an-ending");
    }

    private static string MeetingOnly()
    {
        var court = SerachLoreTests.CourtAtPortal(91);
        if (!CourtTests.WalkTo(court, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500) || !court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Silence, out _) ||
            !court.RecordSerachMeeting()) throw new Exception("serach person meeting fixture failed");
        return court.Progression.SaveString();
    }

    private static ArenaSimulation AtSerach(string save)
    {
        var world = World(save);
        if (!CourtTests.WalkTo(world, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500) || !world.CanSpeakToSerach) throw new Exception("serach person not reached");
        return world;
    }

    private static ArenaSimulation World(string save) => new ArenaSimulation(91, Load(save), BigInteger.One, LootCatalog.Version1);

    private static CharacterProgression Load(string save)
    {
        if (!CharacterProgression.TryLoad(save, out var p)) throw new Exception("serach person save refused");
        return p;
    }
}
