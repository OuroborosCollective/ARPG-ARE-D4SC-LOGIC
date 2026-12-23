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
        TotenhainWatch(check, saves[0]);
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

    /// <summary>
    /// Owner decision 2026-12-17 (package 2, "Neu im Totenhain"): three Rusted Revenants among the graves and the Skeleton
    /// Warrior in front of the mausoleum. They spot, follow within a leash and strike; they fall to the wanderer's strikes for
    /// experience and coins; the elite leaves a guaranteed weapon once and stays dead, and that drop reads back through the
    /// health checkpoint. Building the court writes nothing; they never join the crypt's creatures.
    /// </summary>
    private static void TotenhainWatch(Action<bool, string> check, string save)
    {
        var crypt = new ArenaSimulation(91, new CharacterProgression(), BigInteger.One, LootCatalog.Version1);
        check(crypt.TotenhainWatch == null, "totenhain-watch-only-in-the-court");
        var w = World(save);
        var p = w.Progression;
        var watch = w.TotenhainWatch;
        check(watch != null && watch.Count == 4 && watch.Count(m => !m.Elite && m.Kind == 0 && m.Art == "MeshyRustedRevenant") == 3 &&
            watch[3].Elite && watch[3].Kind == 1 && watch[3].Art == "MeshySkeletonWarrior" && watch.All(m => !m.IsDead && !m.Engaged),
            "totenhain-watch-three-revenants-and-the-skeleton-warrior");
        if (watch == null || watch.Count != 4) return;
        check(watch.All(m => CourtLayout.CanStand(m.HomeXmm, m.HomeZmm) && w.CanStand(m.HomeXmm, m.HomeZmm)), "totenhain-watch-homes-on-walkable-ground");
        check(Square(watch[3].HomeXmm + 115750) + Square(watch[3].HomeZmm - 3000) <= Square(3000), "totenhain-skeleton-warrior-guards-the-mausoleum-door");
        long[][] graves = { new[] { TotenhainMemorial.StoneXmm, TotenhainMemorial.StoneZmm }, new[] { -104000L, 37000L }, new[] { -54000L, -11000L } };
        check(watch.Where(m => !m.Elite).All(m => graves.All(g => Square(m.HomeXmm - g[0]) + Square(m.HomeZmm - g[1]) >= Square(19000))),
            "totenhain-revenants-keep-clear-of-the-quest-graves");
        check(w.Monsters.Count == 0 && p.SaveString() == save && !p.TotenhainEliteFallen, "totenhain-watch-writes-nothing-and-stays-out-of-the-crypt-roster");

        // A Revenant spots the wanderer, closes in and strikes.
        var r = watch[0];
        bool reached = CourtTests.WalkTo(w, r.HomeXmm, r.HomeZmm, 3000, 6000);
        w.SetMoveInput(0, 0);
        int health = w.PlayerHealth, ticks = 0;
        while (ticks < 150 && w.PlayerHealth == health && !w.GameOver) { w.Step(); ticks++; }
        check(reached && r.Engaged && w.PlayerHealth < health && !w.GameOver, "totenhain-revenant-spots-follows-and-strikes");

        // The wanderer's strikes fell it: experience, coins and a kill, no drop and nothing written to the save.
        BigInteger xp = p.TotalExperience, kills = p.LifetimeKills, coins = p.Social.Coins;
        int loot = w.GroundLoot.Count;
        for (int i = 0; i < 400 && !r.IsDead && !w.GameOver; i++)
        {
            long dx = r.Xmm - w.PlayerXmm, dz = r.Zmm - w.PlayerZmm;
            if (dx * dx + dz * dz > 1600L * 1600L) { long sc = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dz))); w.SetMoveInput(dx * 10000 / sc, dz * 10000 / sc); }
            else { w.SetMoveInput(0, 0); w.ActivateSkill(0); }
            w.Step();
        }
        check(r.IsDead && !w.GameOver && p.TotalExperience - xp >= 180 && p.LifetimeKills == kills + 1 && p.Social.Coins == coins + 3 &&
            w.GroundLoot.Count == loot && !p.TotenhainEliteFallen, "totenhain-revenant-falls-for-experience-and-coins");

        // The Ruin's area strike reaches every member in its radius, not only the nearest (review of #492).
        var area = World(save);
        var a0 = area.TotenhainWatch[0]; var a1 = area.TotenhainWatch[1];
        a0.Xmm = area.PlayerXmm + 1200; a0.Zmm = area.PlayerZmm; a1.Xmm = area.PlayerXmm - 1200; a1.Zmm = area.PlayerZmm;
        var ruin = area.ActivateSkill(3);
        for (int i = 0; i < 12 && (a0.Health == a0.MaxHealth || a1.Health == a1.MaxHealth); i++) area.Step();
        check(ruin.Activated && a0.Health < a0.MaxHealth && a1.Health < a1.MaxHealth, "totenhain-ruin-strikes-every-member-in-its-radius");

        // Two wind-ups that differ only in their aim are different worlds: the aim decides whether the blow lands (review of #492).
        var aimA = World(save); var aimB = World(save);
        foreach (var x in new[] { aimA, aimB }) { x.TotenhainWatch[0].Windup = 5; x.TotenhainWatch[0].Engaged = true; }
        aimA.TotenhainWatch[0].AimXmm = aimA.PlayerXmm; aimA.TotenhainWatch[0].AimZmm = aimA.PlayerZmm;
        aimB.TotenhainWatch[0].AimXmm = aimB.PlayerXmm + 3000; aimB.TotenhainWatch[0].AimZmm = aimB.PlayerZmm;
        check(aimA.ComputeWorldHash() != aimB.ComputeWorldHash(), "totenhain-watch-hash-tells-apart-two-aims");

        // Out of its leash a member gives up and walks home.
        var r2 = watch[1];
        CourtTests.WalkTo(w, r2.HomeXmm, r2.HomeZmm, 3000, 6500);
        for (int i = 0; i < 20 && !r2.Engaged; i++) { w.SetMoveInput(0, 0); w.Step(); }
        bool engaged = r2.Engaged;
        CourtTests.WalkTo(w, -46000, 3000, 4000, 1500);
        for (int i = 0; i < 300 && (r2.Xmm != r2.HomeXmm || r2.Zmm != r2.HomeZmm); i++) { w.SetMoveInput(0, 0); w.Step(); }
        check(engaged && !r2.Engaged && r2.Xmm == r2.HomeXmm && r2.Zmm == r2.HomeZmm && !w.GameOver, "totenhain-member-out-of-its-leash-walks-home");

        // The Skeleton Warrior falls once: a guaranteed weapon at his feet, a section in the save, dead after loading.
        var elite = watch[3];
        CourtTests.WalkTo(w, elite.HomeXmm + 4000, elite.HomeZmm, 4000, 2500);
        elite.Health = 1;
        for (int i = 0; i < 200 && !elite.IsDead && !w.GameOver; i++)
        {
            long dx = elite.Xmm - w.PlayerXmm, dz = elite.Zmm - w.PlayerZmm;
            if (dx * dx + dz * dz > 1600L * 1600L) { long sc = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dz))); w.SetMoveInput(dx * 10000 / sc, dz * 10000 / sc); }
            else { w.SetMoveInput(0, 0); w.ActivateSkill(0); }
            w.Step();
        }
        var drop = w.GroundLoot.LastOrDefault();
        check(elite.IsDead && p.TotenhainEliteFallen && w.GroundLoot.Count == loot + 1 && drop != null && drop.WeaponBonus == 17 &&
            (drop.Item == null || drop.Item.SourceEnemyId == 91 && drop.Item.EnemyKind == 1), "totenhain-skeleton-warrior-falls-and-leaves-a-weapon");
        string fallen = p.SaveString();
        var again = World(fallen);
        check(fallen.Contains("totenhain-watch.v1") && again.TotenhainWatch[3].IsDead && again.TotenhainWatch.Count(m => !m.IsDead) == 3 &&
            again.Progression.SaveString() == fallen, "totenhain-skeleton-warrior-stays-dead-and-revenants-return-after-loading");

        // Every revision that flags the guaranteed drop (2, 3 and 4) writes a receipt the reader accepts (review of #492).
        bool receipts = true;
        foreach (var catalog in new[] { LootCatalog.Version2, LootCatalog.Version3, LootCatalog.Version4 })
        {
            var rolled = catalog.GenerateFlagged(0x5445UL, BigInteger.One, 7UL, ArenaSimulation.TotenhainEliteLootId, 1, BigInteger.One, LootCatalog.GuaranteedFlag);
            receipts &= rolled != null && LootItem.TryRead(rolled.Token(), out var readBack) && readBack.Token() == rolled.Token();
        }
        check(receipts, "totenhain-skeleton-warrior-guaranteed-weapon-reads-back-in-revisions-2-to-4");

        // Combat v2: the elite's drop is a known source of the health checkpoint, so the save with his weapon still loads.
        if (!CharacterProgression.TryLoad(save, out var v2) || !v2.UseCombatV2()) { check(false, "totenhain-v2-court-ready"); return; }
        // The current loot revision rolls the guaranteed drop with its flag; its receipt must read back (review of #492).
        var fight = new ArenaSimulation(92, v2, BigInteger.One, LootCatalog.Version4);
        var guard = fight.TotenhainWatch[3];
        CourtTests.WalkTo(fight, guard.HomeXmm + 4000, guard.HomeZmm, 4000, 2500);
        guard.Health = 1;
        for (int i = 0; i < 300 && !guard.IsDead && !fight.GameOver; i++)
        {
            long dx = guard.Xmm - fight.PlayerXmm, dz = guard.Zmm - fight.PlayerZmm;
            if (dx * dx + dz * dz > 1600L * 1600L) { long sc = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dz))); fight.SetMoveInput(dx * 10000 / sc, dz * 10000 / sc); }
            else { fight.SetMoveInput(0, 0); fight.ActivateSkill(0); }
            fight.Step();
        }
        var weapon = fight.GroundLoot.Count == 1 ? fight.GroundLoot[0].Item : null;
        check(weapon != null && LootItem.TryRead(weapon.Token(), out var read) && read.Token() == weapon.Token(),
            "totenhain-skeleton-warrior-guaranteed-weapon-receipt-reads-back");
        string withHealth = fight.SaveHealthCheckpoint();
        bool loads = CharacterProgression.TryLoad(withHealth, out var back);
        var resumed = loads ? new ArenaSimulation(92, back, BigInteger.One, LootCatalog.Version4) : null;
        check(guard.IsDead && fight.GroundLoot.Count == 1 && loads && resumed.ResumeHealthCheckpoint() && resumed.GroundLoot.Count == 1 &&
            resumed.TotenhainWatch[3].IsDead, "totenhain-skeleton-warrior-drop-reads-back-through-the-health-checkpoint");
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
