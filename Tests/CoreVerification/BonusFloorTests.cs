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
        // Chance and guarantee over many played runs: a run counts once the Rattler fell in it, reaching floor IV resets.
        var state = new CryptDungeonState(0xC0FFEEUL, 2);
        state.Begin(0xC0FFEEUL);
        int runs = 20000, bonusRuns = 0, longestDry = 0, dry = 0, rolled = 0, rolledBonus = 0;
        var sequence = new System.Text.StringBuilder();
        for (int i = 0; i < runs; i++)
        {
            bool guaranteed = state.RunsWithoutBonus >= CryptDungeonState.BonusGuaranteeRuns;
            if (!guaranteed) { rolled++; if (state.BonusFloor) rolledBonus++; }
            if (guaranteed && !state.BonusFloor) { require(false, "bonus-guarantee-holds"); return; }
            if (state.BonusFloor) { bonusRuns++; dry = 0; state.UnlockedDepth = 4; } else longestDry = Math.Max(longestDry, ++dry);
            if (i < 200) sequence.Append(state.BonusFloor ? '1' : '0');
            state.NextRun(completed: true);
            if (state.FloorCount != (state.BonusFloor ? 4 : 3) || state.RunsWithoutBonus != dry) { require(false, "bonus-count-follows-the-played-runs"); return; }
        }
        double rate = (double)rolledBonus / rolled;
        require(longestDry <= CryptDungeonState.BonusGuaranteeRuns, "bonus-never-more-than-eight-played-runs-without");
        require(rate > 0.105 && rate < 0.135, "bonus-chance-is-twelve-percent-per-rolled-run");
        var again = new CryptDungeonState(0xC0FFEEUL, 2); again.Begin(0xC0FFEEUL);
        var replay = new System.Text.StringBuilder();
        for (int i = 0; i < 200; i++) { replay.Append(again.BonusFloor ? '1' : '0'); if (again.BonusFloor) again.UnlockedDepth = 4; again.NextRun(completed: true); }
        require(replay.ToString() == sequence.ToString(), "bonus-decision-is-reproducible");
        Console.WriteLine("BONUS_FLOOR runs=" + runs + " bonus=" + bonusRuns + " rolledRate=" + rate.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + " longestDry=" + longestDry);
        // Entering and leaving does not earn the guarantee: abandoned runs never count.
        var idle = new CryptDungeonState(7UL, 2); idle.Begin(7UL);
        for (int i = 0; i < 60; i++) idle.NextRun(completed: false);
        require(idle.RunsWithoutBonus == 0, "bonus-abandoned-runs-do-not-count");
        // A guaranteed bonus floor that was not reached stays guaranteed.
        var owed = new CryptDungeonState(9UL, 2); owed.Begin(9UL);
        for (int guard = 0; owed.RunsWithoutBonus < CryptDungeonState.BonusGuaranteeRuns && guard < 400; guard++) owed.NextRun(completed: !owed.BonusFloor);
        require(owed.RunsWithoutBonus == CryptDungeonState.BonusGuaranteeRuns && owed.BonusFloor, "bonus-ninth-played-run-is-guaranteed");
        owed.NextRun(completed: true);
        require(owed.BonusFloor && owed.RunsWithoutBonus == CryptDungeonState.BonusGuaranteeRuns, "bonus-unreached-guarantee-stays");
        owed.UnlockedDepth = 4; owed.NextRun(completed: true);
        require(owed.RunsWithoutBonus == 0, "bonus-reaching-floor-four-resets-the-count");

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

        // Review of PR #225: the way back up. Floor IV -> III arrives from the north in the Rattler's hall; that save
        // must load, and the passages keep working in both directions.
        Teleport(fourth, 0, -24000);
        var backUp = fourth.TryTraversePassage();
        require(backUp != null && backUp.Progression.Dungeon.Depth == 3 && backUp.Progression.EntryAct == 7 && backUp.Progression.Rattler.Creature.IsDead &&
                !backUp.Monsters.Any(m => !m.IsDead), "bonus-ascent-reaches-floor-three-without-a-new-rattler");
        require(CharacterProgression.TryLoad(backUp.Progression.SaveString(), out var upSave) && upSave.SaveString() == backUp.Progression.SaveString(),
            "bonus-ascent-save-loads");
        Teleport(backUp, 0, 24000);
        var downAgain = backUp.TryTraversePassage();
        require(downAgain != null && downAgain.InBonusFloor, "bonus-floor-four-can-be-entered-again");
        Teleport(backUp, 0, -24000);
        var second = backUp.TryTraversePassage();
        require(second != null && second.Progression.Dungeon.Depth == 2 && CharacterProgression.TryLoad(second.Progression.SaveString(), out _),
            "bonus-ascent-continues-to-floor-two");

        // Review of PR #225: a following hunter comes along to floor IV and the save still loads.
        var party = Third(true, HunterInCrypt());
        require(party.CompanionPresent && CharacterProgression.TryLoad(party.Progression.SaveString(), out _), "bonus-fixture-hunter-follows-on-floor-three");
        CryptDungeonTests.WalkFight(party, 0, 24000);
        var partyBelow = party.TryTraversePassage();
        require(partyBelow != null && partyBelow.InBonusFloor && partyBelow.CompanionPresent && partyBelow.Progression.Companion.AreaDepth == 4 &&
                CharacterProgression.TryLoad(partyBelow.Progression.SaveString(), out _), "bonus-hunter-follows-to-floor-four-and-the-save-loads");

        // Review of PR #225: forged saves. Floor IV without a beaten Rattler; a floor IV drop outside the kill count.
        var unbeaten = Third(true).Progression;
        unbeaten.Dungeon.Depth = unbeaten.Dungeon.UnlockedDepth = 4; unbeaten.Rattler.RestartDungeonRun(); unbeaten.TravelHunger(6, false);
        require(!CharacterProgression.TryLoad(unbeaten.SaveString(), out _), "bonus-floor-four-without-a-beaten-rattler-refused");
        var hunt = Third(true);
        CryptDungeonTests.WalkFight(hunt, 0, 24000);
        hunt = hunt.TryTraversePassage();
        hunt.Progression.Dungeon.Current.KeyTaken = true; hunt.Progression.Dungeon.Current.RefreshGate();
        var prey = hunt.Monsters.First(m => m.Kind == 3);
        foreach (var other in hunt.Monsters) if (other != prey) { other.Health = 0; other.LootGranted = true; }
        prey.Health = 1;
        Teleport(hunt, prey.Xmm, prey.Zmm - 1200);
        for (int i = 0; i < 60 && !prey.IsDead && !hunt.GameOver; i++) { hunt.ActivateSkill(0); hunt.Step(); }
        var drop = hunt.Progression.Dungeon.Current.Loot.FirstOrDefault(l => l.Item != null);
        string dropSave = hunt.Progression.SaveString();
        require(prey.IsDead && drop != null && CharacterProgression.TryLoad(dropSave, out _), "bonus-warden-drop-saves-and-loads");
        if (drop != null)
        {
            string fewerKills = CryptDungeonTests.ReplaceSaveField(dropSave, 4, (drop.Item.KillOrdinal - 1).ToString());
            require(!CharacterProgression.TryLoad(fewerKills, out _), "bonus-floor-four-drop-beyond-the-kill-count-refused");
        }
        // Combat v1 -> v2 trims the saved cooldowns of floor IV creatures as on the other floors.
        var trim = Third(true).Progression;
        var waiting4 = trim.Dungeon.Floor(4).Monsters.First(m => m.Kind == 0 && m.Role == MonsterRole.Swarm);
        waiting4.AttackCooldownTicks = 17;
        trim.UseCombatV2();
        require(waiting4.AttackCooldownTicks == 1 + CombatV2Rules.EnemyRecoveryTicks(MonsterRole.Swarm, 0), "bonus-floor-four-cooldowns-are-trimmed-for-combat-v2");

        // The pedestal: read only nearby, keeps the confirmed last line, remembered across the save.
        require(!fourth.ActOnHunger(HungerAction.InspectEmberPedestal).Accepted, "bonus-pedestal-needs-the-player-nearby");
        fourth.Progression.Dungeon.Current.KeyTaken = true; fourth.Progression.Dungeon.Current.RefreshGate();
        Teleport(fourth, CryptDungeonLayout.PedestalXmm, CryptDungeonLayout.PedestalZmm - 1000);
        var read = fourth.ActOnHunger(HungerAction.InspectEmberPedestal);
        require(read.Accepted && read.Text.Contains("Denn einst waren es vier.") && read.Text.Contains("achtkantig") && fourth.Progression.Dungeon.Current.PedestalSeen,
            "bonus-pedestal-shows-socket-and-last-line");
        // Reading again shows the line but is no new deed: it is not accepted, so no memory event is appended.
        var reread = fourth.ActOnHunger(HungerAction.InspectEmberPedestal);
        require(!reread.Accepted && reread.Text.Contains("Denn einst waren es vier."), "bonus-pedestal-reread-is-not-a-new-deed");
        require(CharacterProgression.TryLoad(fourth.Progression.SaveString(), out var seen) && seen.Dungeon.Current.PedestalSeen, "bonus-pedestal-is-remembered");

        // The warden fights as the ember warden: his pulse is announced on the bonus floor.
        var warden4 = fourth.Monsters.First(m => m.Kind == 3);
        fourth.Monsters.RemoveAll(m => m.Kind != 3);
        fourth.Progression.UseCombatV2();
        Teleport(fourth, warden4.Xmm, warden4.Zmm - 6000);
        bool pulse = false;
        for (int i = 0; i < 40 && !pulse && !fourth.GameOver; i++) { fourth.Step(); pulse = fourth.PulseAnnounced(warden4); }
        require(pulse, "bonus-warden-announces-his-pulse");

        // Saves of earlier versions: token 3 loads without a bonus floor and stays loadable after the next save.
        string v4 = deep.Progression.Dungeon.Token();
        var p4 = v4.Split(';');
        var v3Floors = p4[7].Split('^').Take(3).Select(f => f.Substring(0, f.Length - 1)).ToArray();
        string v3 = "3;" + string.Join(";", p4.Skip(1).Take(6)) + ";" + string.Join("^", v3Floors);
        require(CryptDungeonState.TryRead(v3, 7, out var older) && !older.BonusFloor && older.FloorCount == 3 && older.Token().StartsWith("4;", StringComparison.Ordinal),
            "bonus-token-three-loads-without-bonus-floor");
        require(older != null && CryptDungeonState.TryRead(older.Token(), 7, out var resaved) && resaved.Token() == older.Token() && !resaved.BonusFloor,
            "bonus-token-three-stays-loadable-after-the-next-save");
        // Forged counts: above the range, a full count on a run without bonus floor, more than the runs played.
        var tooMany = (string[])p4.Clone(); tooMany[9] = "9";
        require(!CryptDungeonState.TryRead(string.Join(";", tooMany), 7, out _), "bonus-count-above-the-guarantee-refused");
        var plainParts = plain.Progression.Dungeon.Token().Split(';'); plainParts[9] = "8";
        require(!CryptDungeonState.TryRead(string.Join(";", plainParts), 7, out _), "bonus-full-count-without-bonus-floor-refused");
        var firstRun = CryptDungeonTests.Enter().Progression.Dungeon.Token().Split(';');
        require(firstRun[5] == "1" && firstRun[9] == "0", "bonus-first-run-starts-the-count-at-zero");
        firstRun[9] = "1";
        require(!CryptDungeonState.TryRead(string.Join(";", firstRun), 6, out _), "bonus-count-beyond-the-runs-played-refused");
    }

    /// <summary>Floor III of a run with or without the bonus floor, all three floors and the Rattler beaten.</summary>
    private static ArenaSimulation Third(bool bonus, CharacterProgression start = null)
    {
        var p = start ?? CryptDungeonTests.Enter().Progression;
        for (int guard = 0; p.Dungeon.BonusFloor != bonus && guard < 64; guard++) p.Dungeon.NextRun(completed: false);
        if (p.Dungeon.BonusFloor != bonus) throw new Exception("No run with bonus=" + bonus);
        p.Dungeon.Depth = p.Dungeon.UnlockedDepth = 3;
        foreach (var depth in new[] { 1, 2, 3 }) foreach (var m in p.Dungeon.Floor(depth).Monsters) { m.Health = 0; m.LootGranted = true; }
        p.Dungeon.Floor(3).RefreshGate();
        p.Investigation.TraceFound = true; p.Rattler.Active = true; p.Rattler.RestartDungeonRun();
        p.Rattler.Creature.Health = 0; p.Rattler.Creature.LootGranted = true; p.Rattler.BrandExamined = true;
        p.TravelHunger(7, false);
        return new ArenaSimulation(123, p, 1, LootCatalog.Version1);
    }

    /// <summary>A rescued hunter who follows the player into the crypt below the mill.</summary>
    private static CharacterProgression HunterInCrypt()
    {
        var road = CompanionForgeTests.RescueFixture();
        if (!road.RecruitHunter().Accepted) throw new Exception("Hunter recruitment fixture failed");
        var p = road.Progression;
        for (int i = p.HungerStage; i < 4; i++) p.DiscoverHungerClue();
        p.ChooseHungerSupply(HungerChoice.Protect); p.TravelHunger(5, false); p.Investigation.Clues = 7;
        var w = new ArenaSimulation(123, p, 1, LootCatalog.Version1);
        HunterEncounterTests.Move(w, 0, 18000);
        if (!w.ActOnHunger(HungerAction.OpenDungeonSeal).Accepted) throw new Exception("Dungeon seal refused");
        HunterEncounterTests.Move(w, 0, 24000);
        var crypt = w.TryTraversePassage();
        if (crypt == null || !crypt.InDungeon || !crypt.CompanionPresent) throw new Exception("Hunter did not follow into the crypt");
        return crypt.Progression;
    }

    private static void Teleport(ArenaSimulation w, long x, long z)
    {
        foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, x);
        foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, z);
    }
}
