using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AreArpg.Core;

/// <summary>
/// Generated walkways for new runs only (owner decision of 7 December 2026): the walking shoulder of the journey route
/// (route revision 2), the side chamber of the journey caves (cave revision 2) and the burial vault of the crypt room
/// network (crypt layout revision 3). Saved runs keep their geometry byte for byte: signatures, save strings and world
/// hashes match main b20b41c, written before these revisions existed.
/// </summary>
internal static class GeneratedWalkwayRevisionTests
{
    private static readonly ulong[] JourneySeeds = { 0UL, 1UL, 71UL, 4711UL, 0xDEADBEEFCAFEF00DUL };
    /// <summary>WalkwaySignatures on main b20b41c: routes over the primary authored map, caves of four floors (depth 1..4
    /// per seed, then seed 71 depth 6 of six), crypt room-network floors (depth 1..4 per seed).</summary>
    private static readonly ulong[] MainRoutes = { 0x533FCC018128F93EUL, 0x80F86D313335AED9UL, 0xB08C5939F2989033UL, 0x76CFD960A3992CC6UL, 0x5638252E45473F4AUL };
    private static readonly ulong[] MainCaves = { 0xE1FE68CCC975942BUL, 0x93C5101ADCFAAE59UL, 0x2E3B6B58F0D226B9UL, 0xF99F4BD5CB132689UL, 0x28BA2F057DA9FF30UL, 0xC50640FE12CBE020UL, 0x5CD648EE70D16D34UL, 0xA1525B5674BEB6C4UL, 0x77A6E56807EDC758UL, 0x0CD92F77A24B3F74UL, 0xA4005FD396A3B5FFUL, 0xCD51A1CE83CAE196UL, 0x8631DA4AF96EF054UL, 0xCA664067D617A9C9UL, 0x940AC683FE487F6AUL, 0xAC92A6D350EC95A7UL, 0xCD804CF5B796F699UL, 0x3F7FC029A07B6E28UL, 0x032314A14EABDE18UL, 0x2A64A7C92D44BADBUL, 0xF15515075AA5F8D6UL };
    private static readonly ulong[] MainCrypts = { 0xF9FEC3AAB913DA84UL, 0x192CAA45E292CAB0UL, 0x0771C9259C527BB5UL, 0xA6E85ECAC0EF4002UL, 0xA87AB3203365A042UL, 0xC14C77939DBC2A4DUL, 0xDD651A4E3535C36BUL, 0xEF6699EF92B325CBUL, 0x16688DC1063FFAEAUL, 0x9AC843123AF88043UL, 0xBF430621F55CC65FUL, 0xB3FB8483835689DCUL, 0xF3C3765D7D88FA9DUL, 0x5D0BD93E5A0348C4UL, 0x157343D1EE1896F2UL, 0x23815992BE8CFE70UL, 0x378BB167C1E79395UL, 0x686250E5FFCC8E0EUL, 0xBD7BA561AFA06268UL, 0xCA23E30E3711BA99UL };
    /// <summary>World hashes on main b20b41c of the fixture saves: right after loading and after 40 ticks north.</summary>
    private const ulong MainJourneyHash = 0x8A1780604D7E9F9BUL, MainJourneyHashAfterWalk = 0x2488A1367C96A61CUL;
    private const ulong MainCryptHash = 0xF826A3B37FE6A4B2UL, MainCryptHashAfterWalk = 0x0896721669EDBD62UL;

    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name)).TrimEnd('\r', '\n');
    private static ulong WalkNorth(ArenaSimulation w) { for (int i = 0; i < 40; i++) { w.SetMoveInput(0, 10000); w.Step(); } return w.ComputeWorldHash(); }

    /// <summary>Cells reachable on foot from a start point, by cell centres the geometry lets the player stand on.</summary>
    private static HashSet<(int, int)> Reachable(JourneyGeometry g, long x, long z)
    {
        (int, int) Cell(long a, long b) => ((int)((a - g.OriginMm + g.CellMm / 2) / g.CellMm), (int)((b - g.OriginMm + g.CellMm / 2) / g.CellMm));
        var start = Cell(x, z); var seen = new HashSet<(int, int)> { start }; var queue = new Queue<(int, int)>(); queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var n in new[] { (c.Item1 + 1, c.Item2), (c.Item1 - 1, c.Item2), (c.Item1, c.Item2 + 1), (c.Item1, c.Item2 - 1) })
                if (!seen.Contains(n) && g.CanStand(g.Centre(n.Item1), g.Centre(n.Item2)) && g.HasSight(g.Centre(c.Item1), g.Centre(c.Item2), g.Centre(n.Item1), g.Centre(n.Item2))) { seen.Add(n); queue.Enqueue(n); }
        }
        return seen;
    }

    private static bool SameEncounters(JourneyGeometry a, JourneyGeometry b, int addedChests = 0)
    {
        if (a.MonsterCount != b.MonsterCount || a.ChestCount + addedChests != b.ChestCount || a.ReturnX != b.ReturnX || a.ReturnZ != b.ReturnZ || a.ForwardX != b.ForwardX || a.ForwardZ != b.ForwardZ) return false;
        for (int i = 0; i < a.MonsterCount; i++) { var m = a.Monster(i); var n = b.Monster(i); if (m.Id != n.Id || m.Kind != n.Kind || m.Xmm != n.Xmm || m.Zmm != n.Zmm || m.MaxHealth != n.MaxHealth) return false; }
        for (int i = 0; i < a.ChestCount; i++) { a.Chest(i, out var ax, out var az); b.Chest(i, out var bx, out var bz); if (ax != bx || az != bz) return false; }
        return true;
    }

    private static bool Throws(Action make) { try { make(); return false; } catch (ArgumentOutOfRangeException) { return true; } }

    public static void Run(Action<bool, string> require)
    {
        var maps = JourneyPilotTests.Maps();
        RouteAndCave(require, maps);
        Crypt(require);
        JourneySaves(require, maps);
        CryptSaves(require);
        VaultChests(require, maps);
    }

    /// <summary>
    /// Owner decision of 7 December 2026: the burial vault (crypt revision 3) and the cave side chamber (cave revision 2)
    /// each hold a chest with a small amount of forge fragments: 4, 5 or 6 from the run seed, where every other chest
    /// holds 12 (cave chests 12 per floor). Opened once through the existing chest bitmask, kept by the save.
    /// </summary>
    private static void VaultChests(Action<bool, string> require, JourneyMapCatalog maps)
    {
        bool cryptLayout = true, caveLayout = true; var cryptValues = new HashSet<int>(); var caveValues = new HashSet<int>();
        for (ulong seed = 1; seed <= 200; seed++)
            for (int depth = 1; depth <= 4; depth++)
            {
                var two = CryptDungeonLayout.Create(seed * 7919UL, depth, 2); var three = CryptDungeonLayout.Create(seed * 7919UL, depth, 3);
                three.Chest(CryptDungeonLayout.VaultChestIndex, out var vx, out var vz);
                three.GateOpen = false;
                cryptLayout &= !two.HasChest(CryptDungeonLayout.VaultChestIndex) && (two.ChestMask | (1 << CryptDungeonLayout.VaultChestIndex)) == three.ChestMask &&
                    three.HasChest(CryptDungeonLayout.VaultChestIndex) && three.InBurialVault(Cell(vx), Cell(vz)) && three.CanStand(vx, vz) && Reach(three, 0, -20000, Cell(vx), Cell(vz)) &&
                    three.VaultChestBonus >= 4 && three.VaultChestBonus <= 6 && three.VaultChestBonus == CryptDungeonLayout.Create(seed * 7919UL, depth, 3).VaultChestBonus &&
                    three.VaultChestLootId == 950 + depth;
                cryptValues.Add(three.VaultChestBonus);
                for (int count = 3; count <= 6 && depth <= count; count += 3)
                {
                    var one = new JourneyCaveLayout(seed, depth, count); var cave = new JourneyCaveLayout(seed, depth, count, 2);
                    cave.Chest(JourneyCaveLayout.SideChamberChestIndex, out var cx, out var cz);
                    caveLayout &= one.ChestCount == 2 && cave.ChestCount == 3 && cave.CanStand(cx, cz) && Reachable(cave, cave.ReturnX, cave.ReturnZ).Contains((cave.SideChamberCellX, JourneyCaveLayout.SideChamberCellZ)) &&
                        cx == cave.Centre(cave.SideChamberCellX) && cz == cave.Centre(JourneyCaveLayout.SideChamberCellZ) &&
                        cave.ChestBonus(2, depth) >= 4 && cave.ChestBonus(2, depth) <= 6 && cave.ChestBonus(0, depth) == 12 * depth && cave.ChestBonus(1, depth) == 12 * depth && one.ChestBonus(0, depth) == 12 * depth;
                    caveValues.Add(cave.ChestBonus(2, depth));
                }
            }
        require(cryptLayout, "vault-chest-only-in-revision-three-standable-reachable-small");
        require(caveLayout, "side-chamber-chest-only-in-cave-revision-two-standable-reachable-small");
        require(cryptValues.SetEquals(new[] { 4, 5, 6 }) && caveValues.SetEquals(new[] { 4, 5, 6 }), "vault-and-side-chamber-chests-hold-four-five-or-six");

        // Crypt: open once, the fragments lie on the ground with their own id and amount, the save keeps both.
        var w = CryptDungeonTests.Enter();
        var map = w.Progression.Dungeon.Current.Layout; map.Chest(CryptDungeonLayout.VaultChestIndex, out var x, out var z);
        require(!w.ActOnHunger(HungerAction.OpenVaultChest).Accepted, "vault-chest-needs-the-player-nearby");
        CryptDungeonTests.WalkFight(w, x, z);
        require(w.TryGetWorldStorySite(HungerAction.OpenVaultChest, out _, out _, out _), "vault-chest-is-a-world-site-when-near");
        var opened = w.ActOnHunger(HungerAction.OpenVaultChest);
        var drop = w.GroundLoot.Find(l => l.Id == map.VaultChestLootId);
        require(opened.Accepted && drop != null && drop.WeaponBonus == map.VaultChestBonus && (w.Progression.Dungeon.Current.OpenChests & 4) == 4, "vault-chest-opens-with-its-small-amount");
        require(!w.ActOnHunger(HungerAction.OpenVaultChest).Accepted && w.GroundLoot.Count(l => l.Id == map.VaultChestLootId) == 1, "vault-chest-opens-once");
        string save = w.Progression.SaveString();
        var back = CryptDungeonTests.Reload(w);
        require(back.Progression.SaveString() == save && back.GroundLoot.Any(l => l.Id == map.VaultChestLootId && l.WeaponBonus == map.VaultChestBonus) &&
                !back.ActOnHunger(HungerAction.OpenVaultChest).Accepted, "vault-chest-open-state-and-drop-survive-reload");
        int bonusBefore = w.Progression.WeaponBonus;
        require(w.TryCollectLoot() && w.Progression.WeaponBonus == bonusBefore + map.VaultChestBonus && !w.GroundLoot.Any(l => l.Id == map.VaultChestLootId), "vault-chest-fragments-raise-the-weapon-by-their-amount");
        require(CryptDungeonTests.Reload(w).Progression.SaveString() == w.Progression.SaveString(), "vault-chest-collected-save-roundtrip");
        string token = back.Progression.Dungeon.Token();
        string Forge(string from, string to) => token.Replace(from, to);
        string dropText = map.VaultChestLootId + "," + x + "," + z + "," + map.VaultChestBonus + ",-";
        require(token.Contains(dropText) && !CryptDungeonState.TryRead(Forge(dropText, map.VaultChestLootId + "," + x + "," + z + ",12,-"), 6, out _) &&
                !CryptDungeonState.TryRead(Forge(dropText, map.VaultChestLootId + "," + (x + 1000) + "," + z + "," + map.VaultChestBonus + ",-"), 6, out _),
            "vault-chest-drop-with-wrong-amount-or-place-rejected");
        require(!CryptDungeonState.TryRead("4" + token.Substring(1), 6, out _), "vault-chest-open-bit-rejected-on-a-revision-two-floor");
        var fresh = CryptDungeonTests.Enter().Progression.Dungeon.Token();
        var parts = fresh.Split(';'); var floors = parts[7].Split('^'); floors[0] = "8" + floors[0].Substring(floors[0].IndexOf('~')); parts[7] = string.Join("^", floors);
        require(!CryptDungeonState.TryRead(string.Join(";", parts), 6, out _), "crypt-unknown-chest-bit-rejected");

        // An old crypt save (revision 2) has no vault chest.
        CharacterProgression.TryLoad(Fixture("walkways-main-b20b41c-crypt.txt"), out var oldCrypt);
        var oldWorld = new ArenaSimulation(123, oldCrypt, 1, LootCatalog.Version1);
        require(!oldWorld.Progression.Dungeon.Current.Layout.HasChest(CryptDungeonLayout.VaultChestIndex) && !oldWorld.ActOnHunger(HungerAction.OpenVaultChest).Accepted &&
                oldWorld.Progression.SaveString() == Fixture("walkways-main-b20b41c-crypt.txt"), "vault-chest-absent-in-an-old-crypt-save");

        // Journey cave: the side chamber chest of a new journey.
        var j = JourneyPilotTests.Enter(maps);
        var route = (JourneyRouteLayout)j.JourneyGeometry; JourneyPilotTests.WalkClean(j, route.CaveX, route.CaveZ); j = j.TryTraversePassage();
        var sideCave = (JourneyCaveLayout)j.JourneyGeometry; sideCave.Chest(2, out var sx, out var sz);
        require(j.InJourneyCave && sideCave.HasSideChamber && sideCave.ChestCount == 3, "side-chamber-chest-in-a-new-journey-cave");
        JourneyPilotTests.Walk(j, sx, sz);
        var caveOpen = j.ActOnHunger(HungerAction.OpenVaultChest);
        var caveDrop = j.GroundLoot.Find(l => l.Id == 9002);
        require(caveOpen.Accepted && caveDrop != null && caveDrop.WeaponBonus == sideCave.ChestBonus(2, 1) && caveDrop.WeaponBonus <= 6 && !j.ActOnHunger(HungerAction.OpenVaultChest).Accepted,
            "side-chamber-chest-opens-once-with-its-small-amount");
        string journeySave = j.Progression.SaveString();
        require(CharacterProgression.TryLoad(journeySave, maps, out var jp) && jp.SaveString() == journeySave && (jp.Journey.Current.OpenChests & 4) == 4 &&
                jp.Journey.Current.Loot.Any(l => l.Id == 9002 && l.WeaponBonus == caveDrop.WeaponBonus), "side-chamber-chest-survives-reload");
        int journeyBonus = j.Progression.WeaponBonus;
        require(j.TryCollectLoot() && j.Progression.WeaponBonus == journeyBonus + caveDrop.WeaponBonus, "side-chamber-fragments-raise-the-weapon-by-their-amount");

        // An old journey (cave revision 1) has two cave chests and no third.
        CharacterProgression.TryLoad(Fixture("walkways-main-b20b41c-journey.txt"), maps, out var oldJourney);
        require(oldJourney.Journey.CaveFloor(1).Geometry.ChestCount == 2 && oldJourney.Journey.CaveFloor(1).Geometry.ChestBonus(1, 1) == 12, "side-chamber-chest-absent-in-an-old-journey");
    }

    private static void RouteAndCave(Action<bool, string> require, JourneyMapCatalog maps)
    {
        require(JourneySeeds.Select((s, i) => WalkwaySignatures.Route(new JourneyRouteLayout(maps.Primary, s)) == MainRoutes[i] &&
                WalkwaySignatures.Route(new JourneyRouteLayout(maps.Primary, s, JourneyRouteLayout.FirstRevision)) == MainRoutes[i]).All(x => x),
            "walkway-route-revision-one-equals-main");
        var caves = JourneySeeds.SelectMany(s => Enumerable.Range(1, 4).Select(d => WalkwaySignatures.Cave(new JourneyCaveLayout(s, d, 4, JourneyCaveLayout.FirstRevision))))
            .Concat(new[] { WalkwaySignatures.Cave(new JourneyCaveLayout(71, 6, 6)) }).ToArray();
        require(caves.SequenceEqual(MainCaves), "walkway-cave-revision-one-equals-main");

        bool sameRoute = true, superset = true, shoulderWalkable = true, widened = false, revisionKnown = true;
        int added = 0;
        foreach (var map in new[] { maps.Primary })
            for (ulong seed = 0; seed < 24; seed++)
            {
                var one = new JourneyRouteLayout(map, seed); var two = new JourneyRouteLayout(map, seed, JourneyRouteLayout.ShoulderRevision);
                revisionKnown &= one.Revision == 1 && !one.HasShoulder && two.Revision == 2 && two.HasShoulder;
                sameRoute &= SameEncounters(one, two) && one.CaveX == two.CaveX && one.CaveZ == two.CaveZ;
                var reach = Reachable(two, two.ReturnX, two.ReturnZ);
                for (int x = 0; x < one.Size; x++) for (int z = 0; z < one.Size; z++)
                    {
                        superset &= !one.IsFloor(x, z) || two.IsFloor(x, z);
                        if (one.IsFloor(x, z) || !two.IsFloor(x, z)) continue;
                        widened = true; added++;
                        // A shoulder cell lies right of a path cell, and the player can step onto it from the route.
                        superset &= x > 0 && one.IsFloor(x - 1, z);
                        shoulderWalkable &= two.CanStand(two.Centre(x), two.Centre(z)) && reach.Contains((x, z));
                    }
                shoulderWalkable &= reach.Contains(((int)((two.ForwardX - two.OriginMm + two.CellMm / 2) / two.CellMm), (int)((two.ForwardZ - two.OriginMm + two.CellMm / 2) / two.CellMm)));
            }
        require(revisionKnown, "walkway-route-reports-its-revision");
        require(sameRoute, "walkway-shoulder-keeps-anchors-chest-and-encounters");
        require(superset && widened, "walkway-shoulder-only-adds-cells-east-of-the-path");
        require(shoulderWalkable, "walkway-shoulder-cells-are-standable-and-reached-from-the-arrival");
        Console.WriteLine("INFO walkway-shoulder-cells-added-over-24-routes " + added);

        bool sameCave = true, chamber = true, caveSuperset = true;
        for (ulong seed = 0; seed < 32; seed++)
            for (int count = 3; count <= 6; count++)
                for (int depth = 1; depth <= count; depth++)
                {
                    var one = new JourneyCaveLayout(seed, depth, count); var two = new JourneyCaveLayout(seed, depth, count, JourneyCaveLayout.SideChamberRevision);
                    sameCave &= SameEncounters(one, two, 1) && !one.HasSideChamber && two.HasSideChamber;
                    int cx = two.SideChamberCellX, cz = JourneyCaveLayout.SideChamberCellZ;
                    var reach = Reachable(two, two.ReturnX, two.ReturnZ);
                    for (int x = cx - 1; x <= cx + 1; x++) for (int z = cz - 1; z <= cz + 1; z++) chamber &= two.IsFloor(x, z);
                    chamber &= reach.Contains((cx, cz)) && two.CanStand(two.Centre(cx), two.Centre(cz)) && reach.Contains((6, 12));
                    for (int x = 0; x < 13; x++) for (int z = 0; z < 13; z++)
                        {
                            bool inChamber = (Math.Abs(x - cx) <= 1 && z >= cz - 1 && z <= cz + 1) || (x == cx && z >= cz && z <= 7);
                            caveSuperset &= two.IsFloor(x, z) == (one.IsFloor(x, z) || inChamber);
                        }
                }
        require(sameCave, "walkway-side-chamber-keeps-cave-encounters-and-chests-and-adds-one-chest");
        require(caveSuperset, "walkway-side-chamber-adds-exactly-its-corridor-and-three-by-three-cells");
        require(chamber, "walkway-side-chamber-is-standable-and-reached-from-the-cave-entrance");
        require(Throws(() => new JourneyRouteLayout(maps.Primary, 1, 0)) && Throws(() => new JourneyRouteLayout(maps.Primary, 1, 4)) &&
                Throws(() => new JourneyRouteLayout(maps.Primary, 1, 2, 1)) &&   // route revision 3 (10 December 2026) is known; a tier needs it
                Throws(() => new JourneyCaveLayout(1, 1, 4, 0)) && Throws(() => new JourneyCaveLayout(1, 1, 4, 3)), "walkway-unknown-route-and-cave-revisions-throw");
    }

    private static int Cell(long v) => (int)((v + 26000) / CryptDungeonLayout.CellMm) - 6;
    private static bool Reach(CryptDungeonLayout map, long fromX, long fromZ, int goalX, int goalZ)
    {
        var start = (Cell(fromX), Cell(fromZ)); var goal = (goalX, goalZ);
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

    private static bool SameChest(CryptDungeonLayout a, CryptDungeonLayout b, int i)
    { a.Chest(i, out var ax, out var az); b.Chest(i, out var bx, out var bz); return ax == bx && az == bz; }

    private static void Crypt(Action<bool, string> require)
    {
        require(JourneySeeds.SelectMany(s => Enumerable.Range(1, 4).Select(d => WalkwaySignatures.Crypt(CryptDungeonLayout.Create(s, d, CryptDungeonLayout.RoomNetworkRevision))))
                .SequenceEqual(MainCrypts), "walkway-crypt-revision-two-equals-main");

        bool vault = true, sameDraws = true, superset = true, reach = true, gate = true, offHall = true, empty = true, deterministic = true;
        var sizes = new int[4]; int cells = 0;
        for (ulong seed = 1; seed <= 300; seed++)
            for (int depth = 1; depth <= 4; depth++)
            {
                var two = CryptDungeonLayout.Create(seed * 7919UL, depth, 2); var three = CryptDungeonLayout.Create(seed * 7919UL, depth, 3);
                vault &= three.Revision == 3 && three.HasBurialVault && three.HasGate && three.HasKey && !two.HasBurialVault && three.HasPedestal == (depth == 4);
                deterministic &= WalkwaySignatures.Crypt(three) == WalkwaySignatures.Crypt(CryptDungeonLayout.Create(seed * 7919UL, depth, 3));
                sizes[Math.Min(3, three.BurialVaultWidth * three.BurialVaultLength / 2)]++; cells += three.BurialVaultWidth * three.BurialVaultLength;
                // Revision 3 keeps every creature, chest, key, shrine and trap of revision 2.
                sameDraws &= two.MonsterCount == three.MonsterCount && two.ChestMask == (three.ChestMask & 3) && two.KeyXmm == three.KeyXmm && two.KeyZmm == three.KeyZmm &&
                    two.HasShrine == three.HasShrine && two.ShrineXmm == three.ShrineXmm && two.ShrineZmm == three.ShrineZmm && two.HasTrap == three.HasTrap &&
                    two.TrapCellX == three.TrapCellX && two.TrapCellZ == three.TrapCellZ &&
                    Enumerable.Range(0, two.MonsterCount).All(i => { var a = two.Monster(i); var b = three.Monster(i); return a.Id == b.Id && a.Kind == b.Kind && a.Role == b.Role && a.Xmm == b.Xmm && a.Zmm == b.Zmm && a.MaxHealth == b.MaxHealth; }) &&
                    Enumerable.Range(0, 2).All(i => !two.HasChest(i) || SameChest(two, three, i));
                for (int x = -6; x <= 6; x++) for (int z = -6; z <= 6; z++)
                    {
                        superset &= !two.IsFloor(x, z) || three.IsFloor(x, z);
                        bool inVault = three.InBurialVault(x, z);
                        if (inVault) { superset &= three.IsFloor(x, z) && !two.IsFloor(x, z); offHall &= !(x >= -3 && x <= 3 && z >= 2 && z <= 6); }
                        // New floor never touches the ring around the north hall.
                        if (three.IsFloor(x, z) && !two.IsFloor(x, z)) offHall &= !(x >= -3 && x <= 3 && z >= 2 && z <= 6);
                    }
                empty &= Enumerable.Range(0, three.MonsterCount).Select(three.Monster).All(m => !three.InBurialVault(Cell(m.Xmm), Cell(m.Zmm))) &&
                    three.InBurialVault(three.BurialVaultCellX, three.BurialVaultCellZ);
                three.GateOpen = false;
                reach &= Reach(three, 0, -20000, three.BurialVaultCellX, three.BurialVaultCellZ) && three.CanStand(three.BurialVaultCellX * (long)CryptDungeonLayout.CellMm, three.BurialVaultCellZ * (long)CryptDungeonLayout.CellMm);
                gate &= !Reach(three, 0, -20000, 0, 4) && !three.BehindClosedGate(three.BurialVaultCellX * (long)CryptDungeonLayout.CellMm, three.BurialVaultCellZ * (long)CryptDungeonLayout.CellMm);
                three.GateOpen = true;
                gate &= Reach(three, 0, -20000, 0, 4);
            }
        Console.WriteLine("INFO walkway-vault-cells-per-floor six-or-more=" + sizes[3] + " four-or-five=" + sizes[2] + " two-or-three=" + sizes[1] + " one=" + sizes[0] + " mean=" + cells / 1200.0);
        require(vault, "walkway-revision-three-floors-have-a-burial-vault");
        require(deterministic, "walkway-burial-vault-is-deterministic");
        require(sameDraws, "walkway-burial-vault-keeps-creatures-room-chests-key-shrine-and-trap");
        require(superset, "walkway-burial-vault-only-adds-floor");
        require(offHall && empty, "walkway-burial-vault-is-empty-and-off-the-hall-ring");
        require(reach, "walkway-burial-vault-is-reached-from-the-entrance-without-the-gate");
        require(gate, "walkway-gate-stays-the-only-way-into-the-north-hall");
        require(sizes[0] == 0 && sizes[3] > 600, "walkway-burial-vault-is-a-chamber-of-at-least-two-cells-mostly-six-or-more");
        int missing = 0;
        for (ulong seed = 0; seed < 6000; seed++) for (int depth = 1; depth <= 4; depth++) if (!CryptDungeonLayout.Create(new DeterministicRng(seed).Next64(), depth, 3).HasBurialVault) missing++;
        require(missing == 0, "walkway-burial-vault-on-every-floor-of-24000-sampled-layouts");
        require(Throws(() => CryptDungeonLayout.Create(1, 1, 0)) && Throws(() => CryptDungeonLayout.Create(1, 1, 5)) && !CryptDungeonLayout.IsKnownRevision(5),
            "walkway-unknown-crypt-revision-throws");
    }

    private static void JourneySaves(Action<bool, string> require, JourneyMapCatalog maps)
    {
        string old = Fixture("walkways-main-b20b41c-journey.txt");
        require(CharacterProgression.TryLoad(old, maps, out var p) && p.SaveString() == old && p.Journey.RouteRevision == 1 && p.Journey.CaveRevision == 1 &&
                !((JourneyRouteLayout)p.Journey.Route.Geometry).HasShoulder && !((JourneyCaveLayout)p.Journey.CaveFloor(1).Geometry).HasSideChamber &&
                p.Journey.Token().StartsWith("1,", StringComparison.Ordinal), "walkway-saved-main-journey-loads-unchanged-as-revision-one");
        var w = new ArenaSimulation(71, p, 1, LootCatalog.Version1, maps);
        require(w.InJourney && w.ComputeWorldHash() == MainJourneyHash && WalkNorth(w) == MainJourneyHashAfterWalk, "walkway-saved-main-journey-replays-to-mains-world-hash");

        // The cave of an old journey keeps revision 1 until its run ends; its next run gets the side chamber, the route stays.
        CharacterProgression.TryLoad(old, maps, out var q); w = new ArenaSimulation(71, q, 1, LootCatalog.Version1, maps);
        var route = (JourneyRouteLayout)w.JourneyGeometry;
        JourneyPilotTests.Walk(w, route.CaveX, route.CaveZ); w = w.TryTraversePassage();
        require(w != null && w.InJourneyCave && w.Progression.Journey.CaveRevision == 1 && w.Progression.Journey.RouteRevision == 1, "walkway-old-cave-run-keeps-revision-one");
        JourneyPilotTests.Walk(w, w.JourneyGeometry.ReturnX, w.JourneyGeometry.ReturnZ); w = w.TryTraversePassage();
        route = (JourneyRouteLayout)w.JourneyGeometry; JourneyPilotTests.Walk(w, route.CaveX, route.CaveZ); w = w.TryTraversePassage();
        var j = w.Progression.Journey;
        require(w.InJourneyCave && j.CaveRevision == 2 && j.RouteRevision == 1 && ((JourneyCaveLayout)w.JourneyGeometry).HasSideChamber &&
                !((JourneyRouteLayout)j.Route.Geometry).HasShoulder && j.Token().StartsWith("2,", StringComparison.Ordinal) && j.Token().Split(';')[0].EndsWith(",1,2", StringComparison.Ordinal),
            "walkway-next-cave-run-of-an-old-journey-gets-the-side-chamber");
        string mixed = w.Progression.SaveString();
        require(CharacterProgression.TryLoad(mixed, maps, out var mixedLoaded) && mixedLoaded.SaveString() == mixed && mixedLoaded.Journey.CaveRevision == 2 && mixedLoaded.Journey.RouteRevision == 1,
            "walkway-mixed-revision-journey-save-roundtrip");

        // A new journey lays the current route (revision 3 since 10 December 2026, with the shoulder of revision 2 and the
        // hero's encounter tier) and caves of revision 2, and saves them in header 3.
        var fresh = JourneyPilotTests.Enter(maps);
        var fj = fresh.Progression.Journey; string token = fj.Token(), save = fresh.Progression.SaveString();
        require(fj.RouteRevision == JourneyRouteLayout.EncounterRevision && fj.CaveRevision == 2 && ((JourneyRouteLayout)fresh.JourneyGeometry).HasShoulder &&
                token.Split(';')[0].StartsWith("3,", StringComparison.Ordinal) && token.Split(';')[0].EndsWith(",3,2," + fj.RouteEncounterTier, StringComparison.Ordinal),
            "walkway-new-journey-carries-the-current-revisions");
        require(CharacterProgression.TryLoad(save, maps, out var freshLoaded) && freshLoaded.SaveString() == save && freshLoaded.Journey.RouteRevision == JourneyRouteLayout.EncounterRevision &&
                ((JourneyRouteLayout)freshLoaded.Journey.Route.Geometry).LayoutHash == ((JourneyRouteLayout)fj.Route.Geometry).LayoutHash, "walkway-new-journey-save-roundtrip");

        // Header and revisions are part of the save contract.
        var head = token.Split(';')[0].Split(','); string rest = token.Substring(token.IndexOf(';'));
        bool Rejected(string[] h) => !JourneyState.TryRead(string.Join(",", h) + rest, maps, fresh.Progression, out _);
        string[] With(int i, string v) { var c = (string[])head.Clone(); c[i] = v; return c; }
        require(JourneyState.TryRead(token, maps, fresh.Progression, out var own) && own.Token() == token, "walkway-own-journey-token-accepted");
        require(Rejected(With(0, "4")) && Rejected(With(0, "0")) && Rejected(With(0, "1")) && Rejected(With(0, "2")), "walkway-unknown-or-mismatched-journey-header-rejected");
        require(Rejected(With(12, "4")) && Rejected(With(13, "0")) && Rejected(With(12, "-1")) && Rejected(With(13, "02")), "walkway-unknown-route-or-cave-revision-rejected");
        require(Rejected(With(12, "2")) && Rejected(With(12, "1")), "walkway-header-three-only-for-revision-three-routes");
        require(Rejected(head.Take(14).ToArray()) && Rejected(head.Concat(new[] { "2" }).ToArray()), "walkway-header-three-needs-exactly-fifteen-numbers");
    }

    private static void CryptSaves(Action<bool, string> require)
    {
        string old = Fixture("walkways-main-b20b41c-crypt.txt");
        require(CharacterProgression.TryLoad(old, out var p) && p.SaveString() == old && p.Dungeon.LayoutRevision == 2 && !p.Dungeon.Current.Layout.HasBurialVault &&
                p.Dungeon.Token().StartsWith("4;", StringComparison.Ordinal), "walkway-saved-main-crypt-loads-unchanged-as-revision-two");
        var w = new ArenaSimulation(123, p, 1, LootCatalog.Version1);
        require(w.InDungeon && w.ComputeWorldHash() == MainCryptHash && WalkNorth(w) == MainCryptHashAfterWalk, "walkway-saved-main-crypt-replays-to-mains-world-hash");

        var fresh = CryptDungeonTests.Enter();
        var d = fresh.Progression.Dungeon; string token = d.Token();
        require(d.LayoutRevision == 4 && Enumerable.Range(1, d.FloorCount).All(i => d.Floor(i).Layout.HasBurialVault) && token.StartsWith("6;", StringComparison.Ordinal),
            "walkway-new-crypt-run-carries-the-burial-vault");
        require(CryptDungeonState.TryRead(token, fresh.Progression.EntryAct, out var back) && back.Token() == token && back.LayoutRevision == 4, "walkway-new-crypt-token-roundtrip");
        string Swap(string head) => head + token.Substring(token.IndexOf(';'));
        string prior = CryptReaverTests.BeforeReavers;
        require(CryptDungeonState.TryRead(prior, 6, out var asThree) && asThree.LayoutRevision == 3 &&
            asThree.Current.Layout.HasBurialVault && asThree.Token() == prior, "walkway-prior-vault-token-keeps-the-original-roster");
        require(CryptDungeonState.TryRead("4" + prior.Substring(1), fresh.Progression.EntryAct, out var asTwo) && asTwo.LayoutRevision == 2 && !asTwo.Current.Layout.HasBurialVault,
            "walkway-crypt-token-four-means-the-network-without-vault");
        require(new[] { "7", "0", "05", "06", "", "4", "5" }.All(h => !CryptDungeonState.TryRead(Swap(h), fresh.Progression.EntryAct, out _)), "walkway-unknown-crypt-token-versions-rejected");

        // An old network run that ends lays its next run with the vault.
        p.Dungeon.NextRun();
        require(p.Dungeon.LayoutRevision == 4 && p.Dungeon.Current.Layout.HasBurialVault && p.Dungeon.Token().StartsWith("6;", StringComparison.Ordinal),
            "walkway-next-crypt-run-of-an-old-save-gets-the-burial-vault");
    }
}
