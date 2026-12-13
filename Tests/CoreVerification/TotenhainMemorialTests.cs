using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using AreArpg.Core;

/// <summary>
/// The memorial grave in the Totenhain (#266): the owner's wording word for word, a place on ground that was never
/// walkable, reading it in every state of Serach's quest, and nothing saved, counted or remembered by reading it or by
/// asking Serach about it.
/// </summary>
internal static class TotenhainMemorialTests
{
    private static readonly long[] SerachSpot = { CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm };

    public static void Run(Action<bool, string> check)
    {
        Wording(check);
        long[] spot = Placement(check);
        if (spot.Length != 2) return;
        string[] saves = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "serach-quest-v1-f60219a-saves.txt"))
            .Select(line => line.Substring(17)).ToArray();
        check(saves.Length == 7, "memorial-quest-state-fixtures-complete");
        for (int i = 0; i < saves.Length; i++) ReadInQuestState(check, saves[i], spot, i);
        OutsideTheCourt(check);
    }

    private static void Wording(Action<bool, string> check)
    {
        var text = new StringBuilder();
        foreach (var line in TotenhainMemorial.Inscription) text.Append(line.Emphasis ? "*" : "").Append(line.Text).Append('\n');
        text.Append(TotenhainMemorial.StoryTitle).Append('\n');
        foreach (string paragraph in TotenhainMemorial.Story) text.Append(paragraph).Append('\n');
        foreach (string paragraph in TotenhainMemorial.SerachRemembrance) text.Append(paragraph).Append('\n');
        ulong hash = 14695981039346656037UL;
        foreach (byte b in Encoding.UTF8.GetBytes(text.ToString())) hash = unchecked((hash ^ b) * 1099511628211UL);
        check(hash == 0xD3E4ED85A6528CF0UL, "memorial-approved-wording-unchanged");
        check(TotenhainMemorial.Inscription.Length == 8 && TotenhainMemorial.Inscription[0].Text == TotenhainMemorial.Name &&
            TotenhainMemorial.Name == "Petra Markgraf" && TotenhainMemorial.Inscription[1].Emphasis && TotenhainMemorial.Inscription[7].Emphasis &&
            TotenhainMemorial.Inscription.Count(l => l.Emphasis) == 2 && TotenhainMemorial.Story.Length == 4 &&
            TotenhainMemorial.SerachRemembrance.Length == 5, "memorial-inscription-story-and-remembrance-complete");
    }

    /// <summary>The stone stands where nobody could ever stand; a free cell in reach is reached from the court's spawn.</summary>
    private static long[] Placement(Action<bool, string> check)
    {
        long sx = TotenhainMemorial.StoneXmm, sz = TotenhainMemorial.StoneZmm, reach = TotenhainMemorial.ReachMm;
        bool solid = true;
        for (long dx = -250; dx <= 250; dx += 250)
            for (long dz = -250; dz <= 250; dz += 250) solid &= !CourtLayout.CanStand(sx + dx, sz + dz);
        check(solid, "memorial-stone-stands-on-ground-that-was-never-walkable");
        check(!CourtLayout.CanStand(TotenhainMemorial.FlowerXmm, TotenhainMemorial.FlowerZmm) &&
            Square(TotenhainMemorial.FlowerXmm - sx) + Square(TotenhainMemorial.FlowerZmm - sz) <= Square(1200),
            "memorial-flower-stands-beside-the-stone-off-the-walkable-ground");
        long best = long.MaxValue; long[] spot = new long[0]; int free = 0;
        for (long x = sx - reach; x <= sx + reach; x += CourtLayout.CellMm)
            for (long z = sz - reach; z <= sz + reach; z += CourtLayout.CellMm)
            {
                long cx = x - ((x - CourtLayout.MinXmm) % CourtLayout.CellMm + CourtLayout.CellMm) % CourtLayout.CellMm + CourtLayout.CellMm / 2;
                long cz = z - ((z - CourtLayout.MinZmm) % CourtLayout.CellMm + CourtLayout.CellMm) % CourtLayout.CellMm + CourtLayout.CellMm / 2;
                long d = Square(cx - sx) + Square(cz - sz);
                if (d > Square(reach - 400) || !CourtLayout.CanStand(cx, cz)) continue;
                free++;
                if (d >= best || CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, cx, cz).Length == 0) continue;
                best = d; spot = new[] { cx, cz };
            }
        check(spot.Length == 2 && free >= 24, "memorial-has-room-to-stand-in-reach-and-is-reached-from-the-spawn-" + free);
        // No place of the lantern quest, no trace and neither Serach nor the chapel door shares a spot with the memorial.
        bool apart = true;
        for (var site = SerachSite.NorthGrave; site <= SerachSite.OpenGrave; site++)
            apart &= Square(SerachQuestSites.Xmm(site) - sx) + Square(SerachQuestSites.Zmm(site) - sz) >
                Square(reach + SerachQuestSites.InteractionRadiusMm + 4000);
        foreach (var trace in CourtLore.Traces)
            apart &= Square(trace.Xmm - sx) + Square(trace.Zmm - sz) > Square(reach + trace.RadiusMm + 4000);
        apart &= Square(CourtLore.SerachXmm - sx) + Square(CourtLore.SerachZmm - sz) > Square(20000) &&
            Square(ChildChapel.DoorXmm - sx) + Square(ChildChapel.DoorZmm - sz) > Square(20000);
        check(apart, "memorial-shares-no-spot-with-a-quest-place-trace-serach-or-chapel");
        return spot;
    }

    private static void ReadInQuestState(Action<bool, string> check, string save, long[] spot, int index)
    {
        string label = "-quest-state-" + index;
        var w = World(save);
        var p = w.Progression;
        check(w.InCourt && !w.CanReadMemorial && !w.TryReadMemorial() && !w.MemorialReadThisStay && !w.CanAskSerachAboutMemorial,
            "memorial-out-of-reach-reads-nothing" + label);
        check(CourtTests.WalkTo(w, spot[0], spot[1], 4000, 400) && !w.GameOver && w.CanReadMemorial, "memorial-readable-on-foot" + label);
        string before = p.SaveString(), quest = QuestState(p);
        ulong hash = w.ComputeWorldHash();
        int events = p.Social.Forge?.Archive.Events.Count ?? 0;
        bool met = p.SerachFirstMeeting;
        check(w.TryReadMemorial() && w.TryReadMemorial() && w.MemorialReadThisStay, "memorial-read-and-read-again" + label);
        check(p.SaveString() == before && w.ComputeWorldHash() == hash && QuestState(p) == quest &&
            (p.Social.Forge?.Archive.Events.Count ?? 0) == events && p.SerachFirstMeeting == met,
            "memorial-reading-writes-no-save-hash-quest-or-memory" + label);
        // The same save loaded again knows nothing of the reading.
        var again = World(before);
        check(!again.MemorialReadThisStay && again.Progression.SaveString() == before, "memorial-reading-is-not-in-the-save" + label);
        check(!w.CanAskSerachAboutMemorial && CourtTests.WalkTo(w, SerachSpot[0], SerachSpot[1], 4000, 400) && !w.GameOver &&
            w.CanSpeakToSerach && w.CanAskSerachAboutMemorial == met, "memorial-serach-answers-only-whom-he-has-met" + label);
        // The walk itself passes time; what Serach is asked changes neither the save of that moment nor quest or memory.
        string atSerach = p.SaveString();
        bool asked = w.CanAskSerachAboutMemorial;
        check(asked == met && p.SaveString() == atSerach && QuestState(p) == quest && (p.Social.Forge?.Archive.Events.Count ?? 0) == events,
            "memorial-asking-serach-writes-nothing" + label);
        // Without the reading Serach is not asked, whatever the quest state.
        var unread = World(before);
        check(CourtTests.WalkTo(unread, SerachSpot[0], SerachSpot[1], 4000, 400) && unread.CanSpeakToSerach && !unread.CanAskSerachAboutMemorial,
            "memorial-serach-is-not-asked-before-the-name-is-read" + label);
    }

    private static void OutsideTheCourt(Action<bool, string> check)
    {
        var crypt = new ArenaSimulation(91, new CharacterProgression(), BigInteger.One, LootCatalog.Version1);
        check(!crypt.InCourt && !crypt.CanReadMemorial && !crypt.TryReadMemorial() && !crypt.MemorialReadThisStay,
            "memorial-exists-only-in-the-court");
    }

    private static string QuestState(CharacterProgression p) =>
        p.SerachQuestToken + "|" + p.SerachQuestStatus + "|" + p.SerachQuestObjective + "|" + p.SerachNamesPreserved + "|" +
        p.SerachEmbersReturned + "|" + p.SerachEnding + "|" + p.SerachDialogueState + "|" + p.ChildChapelOpen + "|" + p.CourtTraces;

    private static ArenaSimulation World(string save)
    {
        if (!CharacterProgression.TryLoad(save, out var p)) throw new Exception("memorial save refused");
        return new ArenaSimulation(91, p, BigInteger.One, LootCatalog.Version1);
    }

    private static long Square(long v) => v * v;
}
