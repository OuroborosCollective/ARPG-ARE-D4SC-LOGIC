using System;
using System.IO;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// #182 boundary: the three owner-named flame decisions become one canonical, irreversible record. Their timing, world
/// consequences and dialogue remain open; this test only refuses invented transitions and proves that the record cannot
/// replace or rewrite Serach's person, quest, trust or memory.
/// </summary>
internal static class SerachFlameTests
{
    public static void Run(Action<bool, string> check)
    {
        StateRules(check);
        TransitionRules(check);
        Persistence(check);
        Isolation(check);
    }

    private static void StateRules(Action<bool, string> check)
    {
        var preserve = new SerachFlameState(SerachFlameChoice.Preserve);
        var extinguish = new SerachFlameState(SerachFlameChoice.Extinguish);
        var carry = new SerachFlameState(SerachFlameChoice.Carry);
        check(SerachFlameState.Section == "serach.flame" && SerachFlameState.Identity == "resident.serach" &&
            SerachFlameState.Default.Choice == SerachFlameChoice.None && SerachFlameState.Default.IsDefault &&
            SerachFlameState.Default.IsValid && SerachFlameState.Default.Token == null,
            "serach-flame-default-is-no-decision-without-a-section");
        check(preserve.IsValid && preserve.Token == "1,p" && extinguish.IsValid && extinguish.Token == "1,e" &&
            carry.IsValid && carry.Token == "1,c" &&
            !new SerachFlameState((SerachFlameChoice)7).IsValid,
            "serach-flame-only-the-three-owner-named-decisions-exist");
        check(SerachFlameState.TryRead("1,p", out var readPreserve) && readPreserve == preserve &&
            SerachFlameState.TryRead("1,e", out var readExtinguish) && readExtinguish == extinguish &&
            SerachFlameState.TryRead("1,c", out var readCarry) && readCarry == carry &&
            !SerachFlameState.TryRead(null, out _) && !SerachFlameState.TryRead("", out _) &&
            !SerachFlameState.TryRead("1,P", out _) && !SerachFlameState.TryRead("1,p ", out _) &&
            !SerachFlameState.TryRead("2,p", out _) && !SerachFlameState.TryRead("1,p\n", out _),
            "serach-flame-token-is-exact-canonical-and-refuses-every-forgery");
        var graph = new[] { SerachFlameState.Default, preserve, extinguish, carry };
        bool[,] allowed =
        {
            { true, true, true, true },
            { false, true, false, false },
            { false, false, true, false },
            { false, false, false, true },
        };
        bool graphOk = true;
        for (int from = 0; from < graph.Length; from++)
            for (int to = 0; to < graph.Length; to++)
                graphOk &= graph[from].CanChangeTo(graph[to]) == allowed[from, to];
        check(graphOk, "serach-flame-four-state-graph-matches-the-wolfram-adjacency-matrix");
    }

    private static void TransitionRules(Action<bool, string> check)
    {
        string met = MeetingOnly();
        var p = Load(met);
        var preserve = new SerachFlameState(SerachFlameChoice.Preserve);
        var extinguish = new SerachFlameState(SerachFlameChoice.Extinguish);
        var carry = new SerachFlameState(SerachFlameChoice.Carry);
        check(!CharacterProgression.CreateEntryProfile().SetSerachFlame(preserve),
            "serach-flame-setter-refuses-a-decision-before-the-first-meeting");
        check(p.SerachFlame.IsDefault && !p.TryGetSection(SerachFlameState.Section, out _) && p.SaveString() == met,
            "serach-flame-meeting-save-stays-byte-identical-without-a-section");
        check(p.SetSerachFlame(preserve) && p.SerachFlame == preserve &&
            p.TryGetSection(SerachFlameState.Section, out string token) && token == "1,p",
            "serach-flame-default-can-become-preserve");
        string saved = p.SaveString();
        check(p.SetSerachFlame(preserve) && p.SaveString() == saved, "serach-flame-preserve-is-idempotent");
        check(!p.SetSerachFlame(extinguish) && !p.SetSerachFlame(carry) && !p.SetSerachFlame(SerachFlameState.Default) &&
            p.SerachFlame == preserve && p.SaveString() == saved,
            "serach-flame-a-decision-is-final-and-never-reset");
        check(!new SerachFlameState((SerachFlameChoice)7).IsValid, "serach-flame-invalid-choice-stays-invalid");
    }

    private static void Persistence(Action<bool, string> check)
    {
        string met = MeetingOnly();
        var p = Load(met);
        p.SetSerachFlame(new SerachFlameState(SerachFlameChoice.Extinguish));
        string extinguished = p.SaveString();
        check(CharacterProgression.TryLoad(extinguished, out var loaded) &&
            loaded.SerachFlame.Choice == SerachFlameChoice.Extinguish && loaded.SaveString() == extinguished,
            "serach-flame-extinguish-survives-reload-byte-identically");
        var fresh = CharacterProgression.CreateEntryProfile();
        fresh.SetSection(SerachFlameState.Section, "1,c");
        check(!CharacterProgression.TryLoad(fresh.SaveString(), out _), "serach-flame-decision-before-the-first-meeting-is-refused");
        string[] forged = { "1,P", "1,p ", "2,p", "1,p\n", "1,", "" };
        for (int i = 0; i < forged.Length; i++)
        {
            var bad = Load(met);
            bad.SetSection(SerachFlameState.Section, forged[i]);
            check(!CharacterProgression.TryLoad(bad.SaveString(), out _), "serach-flame-rejects-forged-token-" + i);
        }
        check(!Load(met).SetSerachFlame(new SerachFlameState((SerachFlameChoice)7)),
            "serach-flame-setter-refuses-an-unknown-choice");
    }

    private static void Isolation(Action<bool, string> check)
    {
        string met = MeetingOnly();
        var p = Load(met);
        string person = p.SerachPerson.Token ?? "default";
        string quest = p.SerachQuestStatus;
        int trust = p.SerachTrust;
        HeroMemoryState memory = p.HeroMemory;
        check(p.SetSerachFlame(new SerachFlameState(SerachFlameChoice.Carry)) &&
            (p.SerachPerson.Token ?? "default") == person && p.SerachQuestStatus == quest &&
            p.SerachTrust == trust && p.HeroMemory == memory,
            "serach-flame-does-not-rewrite-person-quest-trust-or-memory");
        var world = new ArenaSimulation(91, Load(p.SaveString()), BigInteger.One, LootCatalog.Version1);
        check(world.Progression.SerachFlame.Choice == SerachFlameChoice.Carry &&
            world.Progression.SerachPerson.IsDefault && world.Progression.SerachQuestStatus == quest,
            "serach-flame-survives-the-world-without-changing-the-person");
    }

    private static string MeetingOnly()
    {
        var court = SerachLoreTests.CourtAtPortal(91);
        if (!CourtTests.WalkTo(court, CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 1500) || !court.TryAnswerSerach(SerachLine.Greeting, SerachAnswer.Silence, out _) ||
            !court.RecordSerachMeeting()) throw new Exception("serach flame meeting fixture failed");
        return court.Progression.SaveString();
    }

    private static CharacterProgression Load(string save)
    {
        if (!CharacterProgression.TryLoad(save, out var p)) throw new Exception("serach flame save refused");
        return p;
    }
}
