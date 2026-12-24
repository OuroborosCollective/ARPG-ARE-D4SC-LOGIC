using System;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// #183 integration/regression: the lantern quest (#179), Serach's person (#180), the flame decision (#182), his dialogue
/// state and the world hash must agree after the real walk, save/load and state changes. This test deliberately uses the
/// existing owners instead of inventing new triggers or world consequences.
/// </summary>
internal static class SerachIntegrationTests
{
    private static readonly SerachEmberChoice Speak = SerachEmberChoice.SpeakAndTake;
    private static readonly SerachPersonState HumanAlive = new SerachPersonState(SerachRole.Human, SerachLife.Alive);
    private static readonly SerachPersonState HumanDead = new SerachPersonState(SerachRole.Human, SerachLife.Dead);
    private static readonly SerachFlameState Preserve = new SerachFlameState(SerachFlameChoice.Preserve);
    private static readonly SerachFlameState Extinguish = new SerachFlameState(SerachFlameChoice.Extinguish);
    private static readonly SerachFlameState Carry = new SerachFlameState(SerachFlameChoice.Carry);

    public static void Run(Action<bool, string> check)
    {
        string meeting = MeetingOnly();
        string accepted = Accepted();
        string completed = SerachEmberTests.Playthrough(check, accepted, "integration-good",
            new[] { Speak, Speak, Speak }, false, false);

        HistoryAfterQuest(completed, check);
        OldSavesStayByteIdentical(check, meeting, accepted);
        var baseline = Load(completed);
        check(baseline.SerachQuestStatus == "completed" && baseline.SerachEnding == SerachQuestEnding.Good &&
            baseline.SerachDialogueState == AuthoredSerachBinding.PostRevelation &&
            baseline.SerachPerson.IsDefault && baseline.SerachFlame.IsDefault &&
            baseline.SerachPersonHash == null && baseline.SerachFlameHash == null,
            "serach-integration-completed-quest-is-the-shared-baseline");

        string personAlive = PersonOnly(check, completed);
        string flamePreserve = FlameOnly(check, completed);
        string personDead = DeadPerson(check, personAlive);
        string flameCarry = CarryFlame(check, completed);

        DialogueAfterTheQuest(check, personAlive);
        DeathSilencesWithoutResetting(check, personDead);
        TerminalFlameDoesNotBlockThePerson(check, completed);
        SettersRefuseBeforeTheFirstMeeting(check);
        ForgedSectionsAreRejected(check);
        TokenHashesMatchTheWolframTable(check, completed);
        WorldHashCoversBothStates(check, completed, personAlive, personDead, flamePreserve, flameCarry);
    }

    private static void OldSavesStayByteIdentical(Action<bool, string> check, string meeting, string accepted)
    {
        check(CharacterProgression.TryLoad(meeting, out var met) && met.SaveString() == meeting &&
            met.SerachQuestStatus == "available" && met.SerachPerson.IsDefault && met.SerachFlame.IsDefault &&
            met.SerachPersonHash == null && met.SerachFlameHash == null,
            "serach-integration-meeting-save-stays-byte-identical");
        check(CharacterProgression.TryLoad(accepted, out var active) && active.SaveString() == accepted &&
            active.SerachQuestStatus == "active" && active.SerachPerson.IsDefault && active.SerachFlame.IsDefault &&
            active.SerachPersonHash == null && active.SerachFlameHash == null,
            "serach-integration-accepted-save-stays-byte-identical");
    }

    /// <summary>A human Serach with no flame decision: both sections are independent.</summary>
    private static string PersonOnly(Action<bool, string> check, string completed)
    {
        var p = Load(completed);
        int trust = p.SerachTrust;
        HeroMemoryState memory = p.HeroMemory;
        string quest = p.SerachQuestToken;
        check(p.SetSerachPerson(HumanAlive) && p.SerachFlame.IsDefault, "serach-integration-human-can-live-without-a-flame-decision");
        string save = p.SaveString();
        check(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save &&
            loaded.SerachPerson == HumanAlive && loaded.SerachFlame.IsDefault &&
            loaded.SerachQuestStatus == "completed" && loaded.SerachQuestToken == quest &&
            loaded.SerachTrust == trust && loaded.HeroMemory == memory &&
            loaded.SerachDialogueState == AuthoredSerachBinding.PostRevelation,
            "serach-integration-human-does-not-rewrite-quest-trust-or-memory");
        return save;
    }

    /// <summary>A flame decision with the wickwarden still alive: the flame does not change the person.</summary>
    private static string FlameOnly(Action<bool, string> check, string completed)
    {
        var p = Load(completed);
        check(p.SetSerachFlame(Preserve) && p.SerachPerson.IsDefault,
            "serach-integration-flame-can-be-chosen-while-the-person-stays-default");
        string save = p.SaveString();
        check(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save &&
            loaded.SerachFlame == Preserve && loaded.SerachPerson.IsDefault &&
            loaded.SerachQuestStatus == "completed" && loaded.SerachDialogueState == AuthoredSerachBinding.PostRevelation,
            "serach-integration-flame-does-not-rewrite-person-or-quest");
        return save;
    }

    private static string DeadPerson(Action<bool, string> check, string personAlive)
    {
        var p = Load(personAlive);
        check(p.SetSerachPerson(HumanDead) && p.SerachFlame.IsDefault,
            "serach-integration-human-can-die-after-the-quest");
        string save = p.SaveString();
        check(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save &&
            loaded.SerachPerson == HumanDead && loaded.SerachFlame.IsDefault &&
            loaded.SerachQuestStatus == "completed" && loaded.SerachDialogueState == AuthoredSerachBinding.PostRevelation,
            "serach-integration-death-keeps-the-completed-quest-and-dialogue-state");
        return save;
    }

    private static string CarryFlame(Action<bool, string> check, string completed)
    {
        var p = Load(completed);
        check(p.SetSerachFlame(Carry) && !p.SetSerachFlame(Preserve) && !p.SetSerachFlame(Extinguish) &&
            p.SerachFlame == Carry, "serach-integration-carry-is-terminal");
        check(p.SetSerachPerson(HumanAlive) && p.SetSerachPerson(HumanDead) && p.SerachFlame == Carry,
            "serach-integration-a-terminal-flame-survives-person-transitions");
        string save = p.SaveString();
        check(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save &&
            loaded.SerachFlame == Carry && loaded.SerachPerson == HumanDead &&
            loaded.SerachQuestStatus == "completed",
            "serach-integration-terminal-flame-and-dead-person-survive-reload");
        check(!p.SetSerachPerson(HumanAlive) && p.SerachPerson == HumanDead && p.SerachFlame == Carry,
            "serach-integration-a-dead-person-is-not-reset-by-the-flame");
        return save;
    }

    private static void DialogueAfterTheQuest(Action<bool, string> check, string personAlive)
    {
        var world = World(personAlive);
        check(SerachEmberTests.Walk(world, SerachEmberTests.SerachSpot) && world.CanSpeakToSerach,
            "serach-integration-living-human-is-reached-and-speaks");
        check(world.Progression.SerachDialogueState == AuthoredSerachBinding.PostRevelation &&
            world.CanAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics),
            "serach-integration-living-human-opens-the-post-revelation-page");
        check(world.SerachLoreContext.Role == SerachRole.Human && world.SerachLoreContext.Life == SerachLife.Alive &&
            SerachLore.BarkEligible(0, world.SerachLoreContext),
            "serach-integration-living-human-keeps-the-normal-bark-gate");
        check(!world.TryAnswerSerachQuest(SerachQuestLine.ReturnGood, SerachQuestAnswer.Complete, out _),
            "serach-integration-completion-cannot-run-twice");
    }

    private static void DeathSilencesWithoutResetting(Action<bool, string> check, string personDead)
    {
        var world = World(personDead);
        check(SerachEmberTests.Walk(world, SerachEmberTests.SerachSpot) && !world.CanSpeakToSerach,
            "serach-integration-dead-human-is-not-reachable");
        check(!world.CanAnswerSerachLore(SerachLoreLine.None, SerachLoreAnswer.OpenTopics) &&
            world.SerachBark(DialogueKind.None) == -1 && !SerachLore.BarkEligible(0, world.SerachLoreContext),
            "serach-integration-death-closes-lore-and-barks");
        check(world.Progression.SerachDialogueState == AuthoredSerachBinding.PostRevelation,
            "serach-integration-death-does-not-erase-the-dialogue-state");
        check(!world.TryAnswerSerachQuest(SerachQuestLine.ReturnGood, SerachQuestAnswer.Complete, out _),
            "serach-integration-death-cannot-repeat-the-completion");
    }

    private static void TerminalFlameDoesNotBlockThePerson(Action<bool, string> check, string completed)
    {
        var p = Load(completed);
        check(p.SetSerachFlame(Carry) && p.SetSerachPerson(HumanAlive),
            "serach-integration-a-terminal-flame-does-not-block-the-person");
        var world = World(p.SaveString());
        check(SerachEmberTests.Walk(world, SerachEmberTests.SerachSpot) && world.CanSpeakToSerach &&
            world.Progression.SerachPerson == HumanAlive && world.Progression.SerachFlame == Carry,
            "serach-integration-a-living-human-with-a-terminal-flame-still-speaks");
    }

    private static void SettersRefuseBeforeTheFirstMeeting(Action<bool, string> check)
    {
        var fresh = CharacterProgression.CreateEntryProfile();
        string before = fresh.SaveString();
        check(!fresh.SetSerachPerson(HumanAlive) && !fresh.SetSerachFlame(Preserve) && fresh.SaveString() == before,
            "serach-integration-both-setters-refuse-before-the-first-meeting");
    }

    private static void ForgedSectionsAreRejected(Action<bool, string> check)
    {
        var forgedPerson = CharacterProgression.CreateEntryProfile();
        forgedPerson.SetSection(SerachPersonState.Section, "1,ha");
        check(!CharacterProgression.TryLoad(forgedPerson.SaveString(), out _),
            "serach-integration-a-person-section-before-the-first-meeting-is-refused");
        var forgedFlame = CharacterProgression.CreateEntryProfile();
        forgedFlame.SetSection(SerachFlameState.Section, "1,c");
        check(!CharacterProgression.TryLoad(forgedFlame.SaveString(), out _),
            "serach-integration-a-flame-section-before-the-first-meeting-is-refused");
    }

    /// <summary>
    /// The exact FNV-1a values from the Wolfram evidence: the C# HashText and the tested section tokens agree.
    /// </summary>
    private static void TokenHashesMatchTheWolframTable(Action<bool, string> check, string completed)
    {
        var human = Load(completed);
        check(human.SetSerachPerson(HumanAlive) && human.SerachPersonHash == 3401263289988972075UL,
            "serach-integration-human-alive-hash-matches-wolfram");
        check(human.SetSerachPerson(HumanDead) && human.SerachPersonHash == 3401270986570369552UL,
            "serach-integration-human-dead-hash-matches-wolfram");
        var preserve = Load(completed);
        check(preserve.SetSerachFlame(Preserve) && preserve.SerachFlameHash == 5005169447655668992UL,
            "serach-integration-preserve-hash-matches-wolfram");
        var extinguish = Load(completed);
        check(extinguish.SetSerachFlame(Extinguish) && extinguish.SerachFlameHash == 5005192537399861423UL,
            "serach-integration-extinguish-hash-matches-wolfram");
        var carry = Load(completed);
        check(carry.SetSerachFlame(Carry) && carry.SerachFlameHash == 5005190338376605001UL,
            "serach-integration-carry-hash-matches-wolfram");
    }

    private static void WorldHashCoversBothStates(Action<bool, string> check, string completed, string personAlive,
        string personDead, string flamePreserve, string flameCarry)
    {
        ulong baseline = World(completed).ComputeWorldHash();
        check(World(completed).ComputeWorldHash() == baseline,
            "serach-integration-the-same-save-has-the-same-world-hash");
        check(World(personAlive).ComputeWorldHash() != baseline,
            "serach-integration-the-person-state-joins-the-world-hash");
        check(World(personDead).ComputeWorldHash() != World(personAlive).ComputeWorldHash(),
            "serach-integration-life-and-death-are-distinct-world-hashes");
        check(World(flamePreserve).ComputeWorldHash() != baseline,
            "serach-integration-the-flame-decision-joins-the-world-hash");
        check(World(flameCarry).ComputeWorldHash() != World(flamePreserve).ComputeWorldHash(),
            "serach-integration-different-flame-decisions-are-distinct-world-hashes");
    }

    private static void HistoryAfterQuest(string completed, Action<bool, string> check)
    {
        var world = World(completed);
        bool At(long z, SerachLead lead) => CourtTests.WalkTo(world, 0, z, 1800) && world.TryFollowSerachLead(lead);
        bool Return() => CourtTests.WalkTo(world, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1800);
        check(At(30000, SerachLead.Ledger) && At(40000, SerachLead.Nights) && At(24000, SerachLead.Tablets),
            "vey-walk-three-sources");
        check(Return() && !world.TryFollowSerachLead(SerachLead.Forgive) &&
            world.TryAnswerSerachLore(SerachLoreLine.Topics, SerachLoreAnswer.AskKnow, out _) &&
            world.TryFollowSerachLead(SerachLead.Family), "vey-family-after-warning-and-deeds");
        int trust = world.Progression.SerachTrust;
        check(trust > 0 && !world.TryFollowSerachLead(SerachLead.Family) && world.Progression.SerachTrust == trust &&
            !world.Progression.IsSerachFriend, "vey-trust-once-not-friendship");
        check(world.TryFollowSerachLead(SerachLead.Confess) && world.TryFollowSerachLead(SerachLead.Forgive) &&
            !world.TryFollowSerachLead(SerachLead.Condemn) && world.Progression.IsSerachFriend, "vey-earned-friendship");
        string before = world.Progression.SaveString();
        foreach (var choice in new[] { SerachLead.Preserve, SerachLead.Extinguish, SerachLead.Carry })
        {
            world = World(before);
            check(Return() && world.TryFollowSerachLead(choice) && world.Progression.SerachPerson.IsDefault &&
                !world.TryFollowSerachLead(choice) && !world.TryFollowSerachLead(SerachLead.Office), "vey-choice-independent-" + choice);
            string chosen = world.Progression.SaveString();
            check(world.TryFollowSerachLead(SerachLead.Stay) && !world.TryFollowSerachLead(SerachLead.Free) &&
                Load(world.Progression.SaveString()).SerachPerson.IsDefault, "vey-stay-" + choice);
            world = World(chosen);
            check(Return() && world.TryFollowSerachLead(SerachLead.Free) && world.Progression.SerachPerson == HumanAlive &&
                !world.Progression.HoldsWickwardenOffice, "vey-alive-without-office-" + choice);
            string human = world.Progression.SaveString();
            check(world.TryFollowSerachLead(SerachLead.Spare) && world.TryFollowSerachLead(SerachLead.Office) &&
                !world.TryFollowSerachLead(SerachLead.Slay) && !world.TryFollowSerachLead(SerachLead.RedOffer) &&
                Load(world.Progression.SaveString()).HoldsWickwardenOffice, "vey-office-" + choice);
            world = World(human);
            check(Return() && world.TryFollowSerachLead(SerachLead.Slay) && !world.CanSpeakToSerach &&
                !world.TryFollowSerachLead(SerachLead.Office) && world.TryFollowSerachLead(SerachLead.RedOffer) &&
                world.TryFollowSerachLead(SerachLead.RedAccept), "vey-red-offer-" + choice);
            var dead = Load(world.Progression.SaveString());
            check(dead.AcceptedRedInvitation && dead.SerachPerson == HumanDead && dead.IsSerachFriend &&
                dead.SerachEnding == SerachQuestEnding.Good && dead.SerachTrust == trust, "vey-identity-retained-" + choice);
        }
    }

    private static string MeetingOnly()
    {
        var court = SerachLoreTests.CourtAtPortal(91);
        if (!CourtTests.WalkTo(court, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500) || !court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Silence, out _) ||
            !court.RecordSerachMeeting()) throw new Exception("serach integration meeting fixture failed");
        return court.Progression.SaveString();
    }

    private static string Accepted()
    {
        var court = SerachLoreTests.CourtAtPortal(91);
        if (!CourtTests.WalkTo(court, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500) || !court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Silence, out _) ||
            !court.RecordSerachMeeting() ||
            !court.TryAnswerSerachQuest(SerachQuestLine.None, SerachQuestAnswer.AskLantern, out _) ||
            !court.TryAnswerSerachQuest(SerachQuestLine.Intro, SerachQuestAnswer.AskMissing, out _) ||
            !court.TryAnswerSerachQuest(SerachQuestLine.Request, SerachQuestAnswer.Accept, out _))
            throw new Exception("serach integration acceptance fixture failed");
        return court.Progression.SaveString();
    }

    private static ArenaSimulation World(string save) => new ArenaSimulation(91, Load(save), BigInteger.One, LootCatalog.Version1);

    private static CharacterProgression Load(string save)
    {
        if (!CharacterProgression.TryLoad(save, out var p)) throw new Exception("serach integration save refused");
        return p;
    }
}
