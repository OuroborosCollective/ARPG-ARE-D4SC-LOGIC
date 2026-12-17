using System;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;

/// <summary>
/// The crypt below the mill as a room network (issue #223, owner decision of 4 December 2026): new runs lay every floor
/// from DungeonBuilderV2, the gate to the north hall opens with the key, shrine, trap and treasure rooms work, room kinds
/// decide the creature groups, and saves of the fixed first crypt keep loading.
/// </summary>
internal static class CryptRoomNetworkTests
{
    private static bool Reach(CryptDungeonLayout map, long fromX, long fromZ, long toX, long toZ)
    {
        int Cell(long v) => (int)((v + 26000) / CryptDungeonLayout.CellMm) - 6;
        var start = (Cell(fromX), Cell(fromZ)); var goal = (Cell(toX), Cell(toZ));
        var seen = new HashSet<(int, int)> { start }; var queue = new Queue<(int, int)>(); queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            if (c == goal) return true;
            foreach (var n in new[] { (c.Item1 + 1, c.Item2), (c.Item1 - 1, c.Item2), (c.Item1, c.Item2 + 1), (c.Item1, c.Item2 - 1) })
                if (!seen.Contains(n) && map.CanStand(n.Item1 * (long)CryptDungeonLayout.CellMm, n.Item2 * (long)CryptDungeonLayout.CellMm)) { seen.Add(n); queue.Enqueue(n); }
        }
        return false;
    }

    private static string Signature(CryptDungeonLayout map)
    {
        var cells = string.Concat(Enumerable.Range(-6, 13).SelectMany(x => Enumerable.Range(-6, 13).Select(z => map.IsFloor(x, z) ? '#' : '.')));
        var monsters = string.Join(";", Enumerable.Range(0, map.MonsterCount).Select(map.Monster).Select(m => m.Id + ":" + m.Kind + ":" + (int)m.Role + ":" + m.Xmm + ":" + m.Zmm + ":" + m.MaxHealth));
        return cells + "|" + monsters + "|" + map.ChestMask + "|" + map.KeyXmm + "," + map.KeyZmm;
    }

    public static void Run(Action<bool, string> require)
    {
        var compact = DungeonBuilderV2.BuildCompact(77UL, 2);
        require(compact.Signature() == DungeonBuilderV2.BuildCompact(77UL, 2).Signature() && compact.RoomCount >= 7 && compact.RoomCount <= 9 &&
                compact.SpecialRoomCount == 3, "roomnet-compact-network-is-deterministic-with-three-special-rooms");

        bool anchors = true, gateOnly = true, keyFree = true, standable = true, groups = true, determinism = true, lanes = true, reachable = true, corners = true;
        for (ulong seed = 1; seed <= 120; seed++)
            for (int depth = 1; depth <= 3; depth++)
            {
                var map = CryptDungeonLayout.Create(seed * 7919UL, depth, 2);
                determinism &= Signature(map) == Signature(CryptDungeonLayout.Create(seed * 7919UL, depth, 2)) && map.Revision == 2;
                anchors &= map.IsFloor(0, -5) && map.IsFloor(0, 4) && map.IsFloor(0, 6) && map.IsFloor(CryptDungeonLayout.GateCellX, CryptDungeonLayout.GateCellZ);
                map.GateOpen = false;
                gateOnly &= !Reach(map, 0, -20000, 0, 16000);
                keyFree &= map.CanStand(map.KeyXmm, map.KeyZmm) && Reach(map, 0, -20000, map.KeyXmm, map.KeyZmm);
                map.GateOpen = true;
                gateOnly &= Reach(map, 0, -20000, 0, 16000);
                // Story places: falling slab lane (floor I), bolt and bandage (floor II), Rattler (floor III).
                lanes &= map.CanStand(0, -3000) && map.CanStand(0, 15000) && map.CanStand(0, 17000);
                standable &= (!map.HasShrine || map.CanStand(map.ShrineXmm, map.ShrineZmm)) && map.HasChest(0) &&
                             Enumerable.Range(0, 2).Where(map.HasChest).All(i => { map.Chest(i, out long cx, out long cz); return map.CanStand(cx, cz); });
                var creatures = Enumerable.Range(0, map.MonsterCount).Select(map.Monster).ToList();
                standable &= creatures.All(m => map.CanStand(m.Xmm, m.Zmm));
                // Review of PR #224: every creature, chest, the shrine and the trap room can be reached, so a floor can
                // always be cleared; outside the hall without the gate, inside it once the gate is open.
                map.GateOpen = false;
                bool hallSide(long x, long z) { map.GateOpen = true; bool open = Reach(map, 0, -20000, x, z); map.GateOpen = false; return open && !Reach(map, 0, -20000, x, z); }
                reachable &= creatures.All(m => Reach(map, 0, -20000, m.Xmm, m.Zmm) || hallSide(m.Xmm, m.Zmm)) &&
                             Enumerable.Range(0, 2).Where(map.HasChest).All(i => { map.Chest(i, out long cx, out long cz); return Reach(map, 0, -20000, cx, cz); }) &&
                             (!map.HasShrine || Reach(map, 0, -20000, map.ShrineXmm, map.ShrineZmm)) &&
                             (!map.HasTrap || Reach(map, 0, -20000, map.TrapCellX * (long)CryptDungeonLayout.CellMm, map.TrapCellZ * (long)CryptDungeonLayout.CellMm));
                // The gate blocks by the whole body: standing just short of the gate cell with the radius reaching into it.
                long nearGate = CryptDungeonLayout.GateCellZ * (long)CryptDungeonLayout.CellMm - CryptDungeonLayout.CellMm / 2 - 200;
                corners &= !map.CanStand(0, nearGate) && map.CanStand(0, nearGate - ArenaSimulation.PlayerRadiusMm);
                map.GateOpen = true;
                corners &= map.CanStand(0, nearGate);
                groups &= creatures.Count >= 4 && creatures.Count <= CryptDungeonLayout.MaximumCreatures &&
                          creatures.All(m => m.Role != MonsterRole.None && m.Family == MonsterFamily.Undead && (m.Kind == 0 || m.Kind == 1)) &&
                          creatures.Select(m => m.Id).Distinct().Count() == creatures.Count && creatures.All(m => m.Id >= 100 + depth * 10 && m.Id < 110 + depth * 10) &&
                          creatures.Count(m => m.Role == MonsterRole.Ranged) == 2 && (depth == 3) == creatures.All(m => m.Role != MonsterRole.Elite);
            }
        require(determinism, "roomnet-floors-are-deterministic-per-seed-and-depth");
        require(anchors, "roomnet-entrance-hall-descent-and-gate-are-floor");
        require(gateOnly, "roomnet-gate-is-the-only-way-into-the-north-hall");
        require(keyFree, "roomnet-key-room-is-reachable-without-the-gate");
        require(lanes, "roomnet-story-places-stay-standable");
        require(standable, "roomnet-creatures-chests-and-shrine-stand-on-the-floor");
        require(groups, "roomnet-room-kinds-give-role-groups-at-most-eight");
        require(reachable, "roomnet-every-creature-chest-shrine-and-trap-can-be-reached");
        require(corners, "roomnet-closed-gate-blocks-the-whole-body");

        // Every creature's whole swing is saved (revision 8: an archer 30 ticks, a ghoul 24, a knight 26, a boss 30), below the companion mark.
        require(MonsterState.LongestSavedCooldownFor(MonsterRole.Ranged, 0) == 30 && MonsterState.LongestSavedCooldownFor(MonsterRole.None, 0) == 24 &&
                MonsterState.LongestSavedCooldownOfAnyRole < MonsterState.SavedCompanionTarget, "roomnet-role-cooldowns-fit-the-save");
        require(MonsterState.LongestSavedCooldownFor(MonsterRole.None, 1) == 26 && MonsterState.LongestSavedCooldownFor(MonsterRole.None, 2) == 30 &&
                MonsterState.LongestSavedCooldownFor(MonsterRole.Elite, 0) == 30 && MonsterState.LongestSavedCooldownFor(MonsterRole.Shield, 1) == 26 &&
                MonsterState.LongestSavedCooldownOfAnyRole == 30, "roomnet-tempo-every-whole-swing-is-the-longest-saved-cooldown");
        var archer = CryptDungeonLayout.Create(5UL, 1, 2).Monster(1);
        require(archer.Role == MonsterRole.Ranged && archer.TryReadSavedCooldown(30) && !archer.TryReadSavedCooldown(31), "roomnet-saved-archer-cooldown-is-bounded-by-its-role");

        // Saves: a new run writes token 3 and reads it back unchanged; the fixed first crypt (token 2) keeps loading.
        var w = CryptDungeonTests.Enter();
        var d = w.Progression.Dungeon;
        require(d.LayoutRevision == CryptDungeonLayout.BurialVaultRevision && d.Current.Layout.HasGate && d.Token().StartsWith("5;", StringComparison.Ordinal), "roomnet-new-run-uses-the-room-network");
        require(CharacterProgression.TryLoad(w.Progression.SaveString(), out var loaded) && loaded.SaveString() == w.Progression.SaveString() &&
                loaded.Dungeon.LayoutRevision == CryptDungeonLayout.BurialVaultRevision, "roomnet-save-roundtrip");
        var old = new CryptDungeonState(4242UL, 1);
        string oldToken = "2;1;1;0;4242;1;0;" + string.Join("^", Enumerable.Range(1, 3).Select(depth =>
            "0~" + string.Join("/", old.Floor(depth).Monsters.Select(m => m.Xmm + "," + m.Zmm + "," + m.MaxHealth + ",0,0")) + "~"));
        require(CryptDungeonState.TryRead(oldToken, 6, out var oldRead) && oldRead.LayoutRevision == 1 && oldRead.Token() == oldToken &&
                !oldRead.Current.Layout.HasGate, "roomnet-old-token-loads-the-fixed-crypt-unchanged");
        string token = d.Token();
        var parts = token.Split(';'); var floors = parts[7].Split('^');
        floors[1] = floors[1].Substring(0, floors[1].Length - 3) + "100";
        parts[7] = string.Join("^", floors);
        require(!CryptDungeonState.TryRead(string.Join(";", parts), 6, out _), "roomnet-key-of-a-locked-floor-rejected");
        var badParts = token.Split(';'); var badFloors = badParts[7].Split('^');
        badFloors[2] = badFloors[2].Substring(0, badFloors[2].Length - 3) + "200"; badParts[7] = string.Join("^", badFloors);
        require(!CryptDungeonState.TryRead(string.Join(";", badParts), 6, out _), "roomnet-bad-flag-rejected");

        // Review of PR #224: no save puts a creature into the shut gate or the player into the shut hall.
        var gateParts = d.Token().Split(';'); var gateFloors = gateParts[7].Split('^'); var f1 = gateFloors[0].Split('~');
        var f1Monsters = f1[1].Split('/'); var firstLiving = f1Monsters[1].Split(',');
        firstLiving[0] = "0"; firstLiving[1] = (CryptDungeonLayout.GateCellZ * CryptDungeonLayout.CellMm).ToString();
        f1Monsters[1] = string.Join(",", firstLiving); f1[1] = string.Join("/", f1Monsters); gateFloors[0] = string.Join("~", f1); gateParts[7] = string.Join("^", gateFloors);
        require(!d.Current.KeyTaken && !CryptDungeonState.TryRead(string.Join(";", gateParts), 6, out _), "roomnet-creature-in-the-shut-gate-rejected");
        var shut = CryptDungeonTests.Enter().Progression;
        shut.Investigation.SavedX = 0; shut.Investigation.SavedZ = 15000;
        require(!CharacterProgression.TryLoad(shut.SaveString(), out _), "roomnet-player-in-the-shut-hall-rejected");
        shut.Dungeon.Current.KeyTaken = true; shut.Dungeon.Current.RefreshGate();
        require(CharacterProgression.TryLoad(shut.SaveString(), out _), "roomnet-player-in-the-open-hall-loads");

        // Key, gate, shrine and trap in the running crypt.
        var floor = d.Current; var lay = floor.Layout;
        w.Monsters.Clear();
        require(!lay.GateOpen && !w.CanStand(0, CryptDungeonLayout.GateCellZ * (long)CryptDungeonLayout.CellMm), "roomnet-gate-starts-closed");
        Teleport(w, lay.KeyXmm, lay.KeyZmm);
        w.Step();
        require(floor.KeyTaken && lay.GateOpen && w.CanStand(0, CryptDungeonLayout.GateCellZ * (long)CryptDungeonLayout.CellMm), "roomnet-key-opens-the-gate");
        require(CharacterProgression.TryLoad(w.Progression.SaveString(), out var keyed) && keyed.Dungeon.Current.KeyTaken, "roomnet-key-survives-the-save");
        if (lay.HasShrine)
        {
            typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(w, w.MaxPlayerHealth);
            Teleport(w, lay.ShrineXmm, lay.ShrineZmm);
            w.Step();
            require(!floor.ShrineUsed, "roomnet-shrine-waits-while-the-player-is-unhurt");
            Hurt(w, 300);
            int before = w.PlayerHealth;
            w.Step();
            require(floor.ShrineUsed && w.PlayerHealth == Math.Min(w.MaxPlayerHealth, before + CryptDungeonLayout.ShrineHeal), "roomnet-shrine-heals-like-a-small-draught");
            Hurt(w, 300); before = w.PlayerHealth; w.Step();
            require(w.PlayerHealth == before, "roomnet-shrine-heals-once");
        }
        if (lay.HasTrap)
        {
            ulong strike = 1;
            while (!lay.TrapStrikes(strike)) strike++;
            strike += CryptDungeonLayout.TrapPeriodTicks;
            bool warned = Enumerable.Range(1, CryptDungeonLayout.TrapWarningTicks).All(k => lay.TrapWarning(strike - (ulong)k)) &&
                          !lay.TrapWarning(strike - (ulong)CryptDungeonLayout.TrapWarningTicks - 1) && !lay.TrapWarning(strike);
            require(warned, "roomnet-trap-warns-five-ticks-before-it-strikes");
            Teleport(w, lay.TrapCellX * (long)CryptDungeonLayout.CellMm, lay.TrapCellZ * (long)CryptDungeonLayout.CellMm);
            int hits = 0, quiet = 0;
            for (int i = 0; i < CryptDungeonLayout.TrapPeriodTicks; i++)
            {
                int hp = w.PlayerHealth; w.Step();
                if (lay.TrapStrikes(w.CurrentTick)) hits += w.PlayerHealth < hp ? 1 : 0;
                else quiet += hp == w.PlayerHealth ? 1 : 0;
            }
            require(hits == 1 && quiet == CryptDungeonLayout.TrapPeriodTicks - 1, "roomnet-trap-strikes-on-the-plates-only-on-its-tick");
        }
        require(CryptDungeonTests.Enter().DungeonObjective.Contains("Schluessel"), "roomnet-objective-names-the-key");
        var third = CryptDungeonTests.Enter().Progression;
        third.Dungeon.Depth = third.Dungeon.UnlockedDepth = 3;
        foreach (var depth in new[] { 1, 2 }) foreach (var m in third.Dungeon.Floor(depth).Monsters) { m.Health = 0; m.LootGranted = true; }
        third.Investigation.TraceFound = true; third.Rattler.Active = true; third.Rattler.RestartDungeonRun(); third.TravelHunger(7, false);
        var thirdWorld = new ArenaSimulation(123, third, 1, LootCatalog.Version1);
        require(thirdWorld.DungeonObjective.Contains("Schluessel") && thirdWorld.DungeonObjective.Contains("Rattler"), "roomnet-floor-three-objective-names-key-and-rattler");
    }

    private static void Teleport(ArenaSimulation w, long x, long z)
    {
        foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, x);
        foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, z);
    }

    private static void Hurt(ArenaSimulation w, int amount)
    { typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(w, Math.Max(1, w.PlayerHealth - amount)); }
}
