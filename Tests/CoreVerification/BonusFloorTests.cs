using System;
using System.Linq;
using AreArpg.Core;

/// <summary>
/// The bonus floor of the crypt below the mill (issue #188, owner decision of 5 December 2026): a room-network run has a
/// fourth floor with 12 % chance, surely after eight runs without one; the ember warden and his pedestal hold it.
/// </summary>
internal static class BonusFloorTests
{
    public static void Run(Action<bool, string> require)
    {
        // Chance and guarantee over many runs; the decision depends on seed and count only.
        var state = new CryptDungeonState(0xC0FFEEUL, 2);
        state.Begin(0xC0FFEEUL);
        int runs = 20000, bonusRuns = 0, longestDry = 0, dry = 0, rolled = 0, rolledBonus = 0;
        var sequence = new System.Text.StringBuilder();
        for (int i = 0; i < runs; i++)
        {
            int before = i == 0 ? 0 : state.RunsWithoutBonus;
            if (i > 0) { before = state.RunsWithoutBonus; state.NextRun(); }
            bool guaranteed = before >= CryptDungeonState.BonusGuaranteeRuns;
            if (!guaranteed) { rolled++; if (state.BonusFloor) rolledBonus++; }
            if (state.BonusFloor) { bonusRuns++; dry = 0; } else longestDry = Math.Max(longestDry, ++dry);
            if (i < 200) sequence.Append(state.BonusFloor ? '1' : '0');
            if (state.FloorCount != (state.BonusFloor ? 4 : 3) || state.RunsWithoutBonus != (state.BonusFloor ? 0 : dry)) { require(false, "bonus-count-follows-the-runs"); return; }
        }
        double rate = (double)rolledBonus / rolled;
        require(longestDry <= CryptDungeonState.BonusGuaranteeRuns, "bonus-never-more-than-eight-runs-without");
        require(rate > 0.105 && rate < 0.135, "bonus-chance-is-twelve-percent-per-rolled-run");
        var again = new CryptDungeonState(0xC0FFEEUL, 2); again.Begin(0xC0FFEEUL);
        var replay = new System.Text.StringBuilder(again.BonusFloor ? "1" : "0");
        for (int i = 1; i < 200; i++) { again.NextRun(); replay.Append(again.BonusFloor ? '1' : '0'); }
        require(replay.ToString() == sequence.ToString(), "bonus-decision-is-reproducible");
        Console.WriteLine("BONUS_FLOOR runs=" + runs + " bonus=" + bonusRuns + " rolledRate=" + rate.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + " longestDry=" + longestDry);

        // Floor IV: room network with the ember warden in the hall and the pedestal beside him.
        bool layoutOk = true;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var map = CryptDungeonLayout.Create(seed * 104729UL, 4, 2);
            var creatures = Enumerable.Range(0, map.MonsterCount).Select(map.Monster).ToList();
            var warden = creatures.Where(m => m.Kind == 3).ToList();
            map.GateOpen = true;
            layoutOk &= map.HasPedestal && map.CanStand(CryptDungeonLayout.PedestalXmm, CryptDungeonLayout.PedestalZmm) && warden.Count == 1 &&
                        warden[0].MaxHealth == CryptDungeonLayout.EmberWardenHealth && warden[0].Role == MonsterRole.None &&
                        warden[0].Zmm >= 12000 && creatures.Count <= CryptDungeonLayout.MaximumCreatures && creatures.All(m => map.CanStand(m.Xmm, m.Zmm)) &&
                        !CryptDungeonLayout.Create(seed * 104729UL, 3, 2).HasPedestal;
        }
        require(layoutOk, "bonus-floor-four-has-the-warden-and-the-pedestal");

        // A run without the bonus floor keeps the hall of floor III as the end; a bonus run opens a further descent.
        var plain = Third(false);
        require(!plain.DungeonForwardOpen, "bonus-plain-run-ends-at-floor-three");
        var deep = Third(true);
        require(deep.DungeonForwardOpen && deep.Progression.Dungeon.Token().StartsWith("4;", StringComparison.Ordinal), "bonus-run-opens-the-descent-after-the-rattler");
        require(CharacterProgression.TryLoad(deep.Progression.SaveString(), out var kept) && kept.Dungeon.BonusFloor && kept.Dungeon.FloorCount == 4 &&
                kept.SaveString() == deep.Progression.SaveString(), "bonus-decision-survives-the-save");
        CryptDungeonTests.WalkFight(deep, 0, 24000);
        var fourth = deep.TryTraversePassage();
        require(fourth != null && fourth.InBonusFloor && fourth.Progression.Dungeon.Depth == 4 && fourth.Progression.EntryAct == 6 &&
                fourth.Monsters.Count(m => m.Kind == 3) == 1 && !fourth.Monsters.Contains(fourth.Progression.Rattler.Creature),
            "bonus-descent-reaches-floor-four-with-the-warden");
        require(fourth.DungeonObjective.Contains("Glutwaechter"), "bonus-objective-names-the-warden");
        require(CharacterProgression.TryLoad(fourth.Progression.SaveString(), out var below) && below.Dungeon.Depth == 4, "bonus-floor-four-saves-and-loads");

        // The pedestal: read only nearby, keeps the confirmed last line, remembered across the save.
        require(!fourth.ActOnHunger(HungerAction.InspectEmberPedestal).Accepted, "bonus-pedestal-needs-the-player-nearby");
        fourth.Progression.Dungeon.Current.KeyTaken = true; fourth.Progression.Dungeon.Current.RefreshGate();
        Teleport(fourth, CryptDungeonLayout.PedestalXmm, CryptDungeonLayout.PedestalZmm - 1000);
        var read = fourth.ActOnHunger(HungerAction.InspectEmberPedestal);
        require(read.Accepted && read.Text.Contains("Denn einst waren es vier.") && read.Text.Contains("achtkantig") && fourth.Progression.Dungeon.Current.PedestalSeen,
            "bonus-pedestal-shows-socket-and-last-line");
        require(CharacterProgression.TryLoad(fourth.Progression.SaveString(), out var seen) && seen.Dungeon.Current.PedestalSeen, "bonus-pedestal-is-remembered");

        // The warden fights as the ember warden: his pulse is announced on the bonus floor.
        var warden4 = fourth.Monsters.First(m => m.Kind == 3);
        fourth.Monsters.RemoveAll(m => m.Kind != 3);
        fourth.Progression.UseCombatV2();
        Teleport(fourth, warden4.Xmm, warden4.Zmm - 6000);
        bool pulse = false;
        for (int i = 0; i < 40 && !pulse && !fourth.GameOver; i++) { fourth.Step(); pulse = fourth.PulseAnnounced(warden4); }
        require(pulse, "bonus-warden-announces-his-pulse");

        // Saves of earlier versions: token 3 loads without a bonus floor; a forged bonus count is refused.
        string v4 = deep.Progression.Dungeon.Token();
        var p4 = v4.Split(';');
        var v3Floors = p4[7].Split('^').Take(3).Select(f => f.Substring(0, f.Length - 1)).ToArray();
        string v3 = "3;" + string.Join(";", p4.Skip(1).Take(6)) + ";" + string.Join("^", v3Floors);
        require(CryptDungeonState.TryRead(v3, 7, out var older) && !older.BonusFloor && older.FloorCount == 3 && older.Token().StartsWith("4;", StringComparison.Ordinal),
            "bonus-token-three-loads-without-bonus-floor");
        var forged = (string[])p4.Clone(); forged[9] = "3";
        require(!CryptDungeonState.TryRead(string.Join(";", forged), 7, out _), "bonus-forged-count-on-a-bonus-run-refused");
        var dryRun = (string[])p4.Clone(); dryRun[8] = "0"; dryRun[9] = "9";
        require(!CryptDungeonState.TryRead(string.Join(";", dryRun), 7, out _), "bonus-count-above-the-guarantee-refused");
    }

    /// <summary>Floor III of a run with or without the bonus floor, all three floors and the Rattler beaten.</summary>
    private static ArenaSimulation Third(bool bonus)
    {
        var p = CryptDungeonTests.Enter().Progression;
        for (int guard = 0; p.Dungeon.BonusFloor != bonus && guard < 64; guard++) p.Dungeon.NextRun();
        if (p.Dungeon.BonusFloor != bonus) throw new Exception("No run with bonus=" + bonus);
        p.Dungeon.Depth = p.Dungeon.UnlockedDepth = 3;
        foreach (var depth in new[] { 1, 2, 3 }) foreach (var m in p.Dungeon.Floor(depth).Monsters) { m.Health = 0; m.LootGranted = true; }
        p.Dungeon.Floor(3).RefreshGate();
        p.Investigation.TraceFound = true; p.Rattler.Active = true; p.Rattler.RestartDungeonRun();
        p.Rattler.Creature.Health = 0; p.Rattler.Creature.LootGranted = true; p.Rattler.BrandExamined = true;
        p.TravelHunger(7, false);
        return new ArenaSimulation(123, p, 1, LootCatalog.Version1);
    }

    private static void Teleport(ArenaSimulation w, long x, long z)
    {
        foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, x);
        foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, z);
    }
}
