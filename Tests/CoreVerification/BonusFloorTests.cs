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
        // Chance over many runs: 12 % per new run and nothing else (owner decision of 5 December 2026: no guarantee).
        var state = new CryptDungeonState(0xC0FFEEUL, 2);
        state.Begin(0xC0FFEEUL);
        int runs = 20000, bonusRuns = 0, longestDry = 0, dry = 0;
        var sequence = new System.Text.StringBuilder();
        for (int i = 0; i < runs; i++)
        {
            if (state.BonusFloor) { bonusRuns++; dry = 0; } else longestDry = Math.Max(longestDry, ++dry);
            if (i < 200) sequence.Append(state.BonusFloor ? '1' : '0');
            if (state.FloorCount != (state.BonusFloor ? 4 : 3)) { require(false, "bonus-floor-count-follows-the-decision"); return; }
            state.NextRun();
        }
        double rate = (double)bonusRuns / runs;
        require(rate > 0.105 && rate < 0.135, "bonus-chance-is-twelve-percent-per-run");
        require(longestDry > 8, "bonus-has-no-guarantee");
        var again = new CryptDungeonState(0xC0FFEEUL, 2); again.Begin(0xC0FFEEUL);
        var replay = new System.Text.StringBuilder();
        for (int i = 0; i < 200; i++) { replay.Append(again.BonusFloor ? '1' : '0'); again.NextRun(); }
        require(replay.ToString() == sequence.ToString(), "bonus-decision-is-reproducible");
        Console.WriteLine("BONUS_FLOOR runs=" + runs + " bonus=" + bonusRuns + " rate=" + rate.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + " longestDry=" + longestDry);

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
        require(deep.DungeonForwardOpen && deep.Progression.Dungeon.Token().StartsWith("6;", StringComparison.Ordinal), "bonus-run-opens-the-descent-after-the-rattler");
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

        // Codex on PR #225: a hunter left behind on floor IV keeps that place when the next run has only three floors.
        // (He cannot be told to wait in the crypt; he stays where he fell.)
        var left = partyBelow.Progression;
        typeof(ArenaSimulation).GetMethod("DamageCompanion", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Invoke(partyBelow, new object[] { partyBelow.Monsters.First(m => !m.IsDead), 1000000, false });
        require(left.Companion.Status == CompanionStatus.Dead && left.Companion.AreaDepth == 4 && CharacterProgression.TryLoad(left.SaveString(), out _),
            "bonus-fixture-hunter-fell-on-floor-four");
        for (int guard = 0; left.Dungeon.BonusFloor && guard < 64; guard++) left.Dungeon.NextRun();
        left.Rattler.RestartDungeonRun(); left.TravelHunger(6, false);
        require(!left.Dungeon.BonusFloor && left.Dungeon.FloorCount == 3 && left.Companion.AreaDepth == 4 && CharacterProgression.TryLoad(left.SaveString(), out _),
            "bonus-hunter-left-on-floor-four-keeps-the-next-run-loadable");

        // Codex on PR #225: the warden's pulse survives a save. Announced pulse and running pulse cooldown come back
        // as they were, under combat v2 and v1; a live world and its reloaded twin stay in step.
        foreach (bool v2 in new[] { true, false })
        {
            var duel = Third(true);
            CryptDungeonTests.WalkFight(duel, 0, 24000);
            duel = duel.TryTraversePassage();
            if (v2) duel.Progression.UseCombatV2();
            duel = CryptDungeonTests.Reload(duel);
            duel.Progression.Dungeon.Current.KeyTaken = true; duel.Progression.Dungeon.Current.RefreshGate();
            var pulsing = duel.Monsters.First(m => m.Kind == 3);
            foreach (var other in duel.Monsters) if (other != pulsing) { other.Health = 0; other.LootGranted = true; }
            Teleport(duel, pulsing.Xmm, pulsing.Zmm - 6000);
            bool announced = false;
            for (int i = 0; i < 60 && !announced && !duel.GameOver; i++) { duel.SetMoveInput(0, 0); duel.Step(); announced = duel.PulseAnnounced(pulsing); }
            duel.SetMoveInput(0, 0); duel.Step(); duel.Step();
            string tag = v2 ? "v2" : "v1";
            require(announced && duel.PulseAnnounced(pulsing) && pulsing.BossPulseCooldownTicks == pulsing.BossWindupTicks + 47, "bonus-fixture-pulse-is-running-" + tag);
            var twin = CryptDungeonTests.Reload(duel);
            var twinWarden = twin.Monsters.First(m => m.Kind == 3);
            require(twin.PulseAnnounced(twinWarden) && twinWarden.BossWindupTicks == pulsing.BossWindupTicks &&
                    twinWarden.BossPulseCooldownTicks == pulsing.BossPulseCooldownTicks, "bonus-announced-pulse-survives-the-save-" + tag);
            bool inStep = true;
            for (int i = 0; i < 70 && !duel.GameOver && !twin.GameOver; i++)
            {
                duel.SetMoveInput(0, 0); twin.SetMoveInput(0, 0); duel.Step(); twin.Step();
                inStep &= duel.PlayerHealth == twin.PlayerHealth && pulsing.BossWindupTicks == twinWarden.BossWindupTicks &&
                          pulsing.BossPulseCooldownTicks == twinWarden.BossPulseCooldownTicks;
            }
            require(inStep, "bonus-live-and-reloaded-warden-stay-in-step-" + tag);
        }
        // A dead warden announces nothing; a pulse warning that does not match its cooldown is forged.
        var pulseParts = Third(true).Progression.Dungeon.Token().Split(';'); var pulseFloors = pulseParts[7].Split('^');
        var f4 = pulseFloors[3].Split('~'); var f4Monsters = f4[1].Split('/');
        int wardenIndex = Array.FindIndex(f4Monsters, m => m.Split(',').Length == 7);
        require(wardenIndex >= 0, "bonus-warden-saves-its-pulse-fields");
        if (wardenIndex >= 0)
        {
            var w7 = f4Monsters[wardenIndex].Split(','); w7[5] = "30"; w7[6] = "5";
            f4Monsters[wardenIndex] = string.Join(",", w7); f4[1] = string.Join("/", f4Monsters); pulseFloors[3] = string.Join("~", f4); pulseParts[7] = string.Join("^", pulseFloors);
            require(!CryptDungeonState.TryRead(string.Join(";", pulseParts), 7, out _), "bonus-forged-pulse-warning-refused");
        }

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
        // V3 did not have the additional named enemies. Use the actual earlier room-network roster.
        var legacy = new CryptDungeonState(deep.Progression.Dungeon.Seed, CryptDungeonLayout.RoomNetworkRevision);
        for (int i = 1; i <= 3; i++)
            foreach (var m in legacy.Floor(i).Monsters) { m.Health = 0; m.LootGranted = true; }
        var v3Floors = legacy.Token().Split(';')[7].Split('^').Select(f => f.Substring(0, f.Length - 1)).ToArray();
        string v3 = "3;" + string.Join(";", p4.Skip(1).Take(6)) + ";" + string.Join("^", v3Floors);
        require(CryptDungeonState.TryRead(v3, 7, out var older) && !older.BonusFloor && older.FloorCount == 3 && older.Token().StartsWith("4;", StringComparison.Ordinal),
            "bonus-token-three-loads-without-bonus-floor");
        require(older != null && CryptDungeonState.TryRead(older.Token(), 7, out var resaved) && resaved.Token() == older.Token() && !resaved.BonusFloor,
            "bonus-token-three-stays-loadable-after-the-next-save");
        // The tenth field held a guarantee count for a few hours on main; it is written as 0, read tolerantly and ignored.
        require(p4[9] == "0", "bonus-token-writes-no-count");
        var counted = (string[])p4.Clone(); counted[9] = "5";
        require(CryptDungeonState.TryRead(string.Join(";", counted), 7, out var fromCount) && fromCount.BonusFloor && fromCount.Token() == v4,
            "bonus-token-with-an-old-count-loads-and-drops-it");
        var tooMany = (string[])p4.Clone(); tooMany[9] = "9";
        require(!CryptDungeonState.TryRead(string.Join(";", tooMany), 7, out _), "bonus-token-count-out-of-range-refused");
    }

    /// <summary>Floor III of a run with or without the bonus floor, all three floors and the Rattler beaten.</summary>
    private static ArenaSimulation Third(bool bonus, CharacterProgression start = null)
    {
        var p = start ?? CryptDungeonTests.Enter().Progression;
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
