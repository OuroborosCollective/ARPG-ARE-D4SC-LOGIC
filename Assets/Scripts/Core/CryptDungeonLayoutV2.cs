using System;
using System.Collections.Generic;
using System.Linq;

namespace AreArpg.Core
{
    /// <summary>
    /// Revision 2 of the crypt below the mill (issue #223, owner decision of 4 December 2026): every floor of a new run
    /// is a room network of <see cref="DungeonBuilderV2.BuildCompact"/> laid onto the same 13 x 13 cells as revision 1.
    /// The entrance stays in the south and the north hall with its descent stays in the north, so the story beats of the
    /// hall (bolt and bandage on floor II, the Rattler on floor III) and the falling slab on the middle lane of floor I keep
    /// their places. The north hall is the network's end room: a gate, opened by the key from the key room, is its only
    /// way in. Shrine, trap and treasure rooms come from the network; room kinds decide the creature groups.
    /// </summary>
    public sealed partial class CryptDungeonLayout
    {
        /// <summary>1: fixed rooms of the first crypt. 2: the room network of issue #223. 3: the room network with a
        /// burial vault. 4: same geometry and groups plus an independent named monster per main floor.</summary>
        public int Revision { get; private set; } = 1;
        public const int FixedRevision = 1, RoomNetworkRevision = 2, BurialVaultRevision = 3, ReaverRevision = 4;
        /// <summary>The revision a newly laid crypt run carries.</summary>
        public const int CurrentRevision = ReaverRevision;
        public static bool IsKnownRevision(int revision) { return revision >= FixedRevision && revision <= CurrentRevision; }
        /// <summary>Revision 3 onwards: a vault of new floor cells off the room network, away from the north hall. No creature,
        /// key, shrine or trap is placed in it; only the small vault chest of forge fragments.</summary>
        public bool HasBurialVault { get; private set; }
        /// <summary>South-west cell of the vault and its extent in cells along x and z.</summary>
        public int BurialVaultMinCellX { get; private set; }
        public int BurialVaultMinCellZ { get; private set; }
        public int BurialVaultWidth { get; private set; }
        public int BurialVaultLength { get; private set; }
        /// <summary>A cell of the vault to stand in: its centre cell (south-west of the centre for an even extent).</summary>
        public int BurialVaultCellX { get { return BurialVaultMinCellX + (BurialVaultWidth - 1) / 2; } }
        public int BurialVaultCellZ { get { return BurialVaultMinCellZ + (BurialVaultLength - 1) / 2; } }
        /// <summary>
        /// Forge fragments in the vault chest (owner decision of 7 December 2026: a small amount). Every other chest of the
        /// crypt, the forest and the journey route holds 12, a journey cave chest 12 per floor; the vault chest holds a third
        /// to a half of the smallest of them: 4, 5 or 6, drawn from the run seed and the floor on a stream of its own.
        /// </summary>
        public int VaultChestBonus { get; private set; }
        public const int VaultChestMinimumBonus = 4, VaultChestBonusSpan = 3;
        /// <summary>Ground-loot id of the vault chest's fragments; the room chests use 900 + 2 x floor + index.</summary>
        public int VaultChestLootId { get { return 950 + Depth; } }
        public bool InBurialVault(int x, int z)
        {
            return HasBurialVault && x >= BurialVaultMinCellX && x < BurialVaultMinCellX + BurialVaultWidth &&
                   z >= BurialVaultMinCellZ && z < BurialVaultMinCellZ + BurialVaultLength;
        }
        /// <summary>The network this floor was laid from; null for revision 1.</summary>
        public DungeonBlueprint Plan { get; private set; }
        /// <summary>Revision 2 only: the gate cell in front of the north hall, and whether it can be passed.</summary>
        public bool HasGate { get { return Revision >= RoomNetworkRevision; } }
        public bool GateOpen { get; internal set; } = true;
        public const int GateCellX = 0, GateCellZ = 2;
        public bool HasKey { get { return Revision >= RoomNetworkRevision; } }
        public long KeyXmm { get; private set; }
        public long KeyZmm { get; private set; }
        public bool HasShrine { get; private set; }
        public long ShrineXmm { get; private set; }
        public long ShrineZmm { get; private set; }
        public bool HasTrap { get; private set; }
        /// <summary>Centre cell of the trap room; its 3 x 3 cells are the plates.</summary>
        public int TrapCellX { get; private set; }
        public int TrapCellZ { get; private set; }
        private int _trapPhase;
        private DungeonRoomKind[] _roomKinds = new DungeonRoomKind[0];
        private int _keyRoomIndex = -1;
        private ulong _vaultSeed;

        /// <summary>Pick up the key, use the shrine: the player has to come this close.</summary>
        public const long TouchRadiusMm = 1200L;
        /// <summary>The shrine restores what a small healing draught restores.</summary>
        public static int ShrineHeal { get { return CraftingRules.HealAmount(PotionTier.Small); } }
        /// <summary>Trap plates: one strike every TrapPeriodTicks, announced TrapWarningTicks before (issue #127 reaction budget).</summary>
        public const int TrapPeriodTicks = 30, TrapWarningTicks = 5;
        /// <summary>A trap strike hurts like a ghoul's blow (environmental damage, no block).</summary>
        public const int TrapDamage = 40;
        // The old groups keep their limit, order and loot ids even on a new run.
        private const int OriginalGroupLimit = 8;
        public const int MaximumCreatures = OriginalGroupLimit + 1;

        /// <summary>Room places for the network's middle rooms (cell centres of 3 x 3 rooms).</summary>
        private static readonly (int x, int z)[] Slots = { (0, -1), (-4, -5), (4, -5), (-4, -1), (4, -1), (-5, 4), (5, 4) };
        private const int EntranceX = 0, EntranceZ = -5, HallX = 0, HallZ = 4, HallHalfWidth = 2;

        /// <summary>A crypt floor of the given revision: 1 for the fixed rooms of the first crypt, 2 for the room network,
        /// 3 adds the burial vault, 4 adds the named crypt creatures.</summary>
        public static CryptDungeonLayout Create(ulong seed, int depth, int revision)
        {
            if (revision == FixedRevision) return new CryptDungeonLayout(seed, depth);
            if (!IsKnownRevision(revision)) throw new ArgumentOutOfRangeException(nameof(revision));
            if (depth < 1 || depth > 4) throw new ArgumentOutOfRangeException(nameof(depth));
            var layout = new CryptDungeonLayout(seed, depth, DungeonBuilderV2.BuildCompact(seed, depth), revision);
            if (revision >= BurialVaultRevision) { layout._vaultSeed = seed; layout.AddBurialVault(); }
            return layout;
        }

        private CryptDungeonLayout(ulong seed, int depth, DungeonBlueprint plan, int revision)
        {
            Depth = depth; Revision = revision; Plan = plan; GateOpen = false;
            var rng = new DeterministicRng(seed ^ ((ulong)depth * 0xD1B54A32D192ED03UL) ^ 0x7A3C5E91UL);

            // Places: entrance south, end room = north hall, the middle rooms on shuffled slots. The middle slot (0,-1)
            // is always used, so the lane over the falling slab of floor I stays floor.
            var place = new (int x, int z)[plan.RoomCount];
            place[plan.Entrance] = (EntranceX, EntranceZ);
            place[plan.EndRoom] = (HallX, HallZ);
            var others = Slots.Skip(1).ToList();
            for (int i = others.Count - 1; i > 0; i--)
            {
                int j = (int)(rng.Next64() % (ulong)(i + 1));
                var swap = others[i]; others[i] = others[j]; others[j] = swap;
            }
            var slots = new List<(int x, int z)> { Slots[0] };
            slots.AddRange(others);
            int next = 0;
            for (int r = 0; r < plan.RoomCount; r++)
                if (r != plan.Entrance && r != plan.EndRoom) place[r] = slots[next++];

            _roomKinds = new DungeonRoomKind[plan.RoomCount];
            for (int r = 0; r < plan.RoomCount; r++)
            {
                AddRoom(place[r].x, place[r].z, r == plan.EndRoom ? HallHalfWidth : 1, 1);
                _roomKinds[r] = plan.KindOf(r);
            }

            // Corridors along the network's edges. None may touch the ring around the hall; the gate edge alone ends in the
            // gate cell below the hall, and the descent leaves the hall to the north as in revision 1.
            foreach (var edge in plan.Edges)
            {
                if (plan.IsGate(edge.A, edge.B)) continue;
                Carve(place[edge.A], place[edge.B]);
            }
            Carve(place[plan.GateB], (GateCellX, GateCellZ - 1));
            Carve(place[plan.Entrance], Slots[0]);
            _cells[GateCellX + 6, GateCellZ + 6] = true;
            _cells[6, 12] = true;

            // Key, shrine, trap and chests.
            _keyRoomIndex = plan.KeyRoom;
            KeyXmm = place[plan.KeyRoom].x * (long)CellMm + 1000; KeyZmm = place[plan.KeyRoom].z * (long)CellMm - 1000;
            int shrine = Array.IndexOf(_roomKinds, DungeonRoomKind.Shrine), trap = Array.IndexOf(_roomKinds, DungeonRoomKind.Trap);
            int treasure = Array.IndexOf(_roomKinds, DungeonRoomKind.Treasure);
            if (shrine >= 0) { HasShrine = true; ShrineXmm = place[shrine].x * (long)CellMm - 1000; ShrineZmm = place[shrine].z * (long)CellMm + 1000; }
            if (trap >= 0) { HasTrap = true; TrapCellX = place[trap].x; TrapCellZ = place[trap].z; }
            _trapPhase = (int)(rng.Next64() % TrapPeriodTicks);
            int mask = 0;
            if (treasure >= 0) { _chests[0] = (place[treasure].x * (long)CellMm + 1000, place[treasure].z * (long)CellMm + 1000); mask |= 1; }
            int plain = Enumerable.Range(0, plan.RoomCount).FirstOrDefault(r => r != plan.Entrance && r != plan.EndRoom &&
                r != plan.KeyRoom && _roomKinds[r] == DungeonRoomKind.Ordinary);
            if (plain > 0)
            {
                _chests[1] = (place[plain].x * (long)CellMm + 1000, place[plain].z * (long)CellMm + 1000);
                if (rng.Next64() % 4UL != 0) mask |= 2;
            }
            ChestMask = mask;

            // Creature groups by room kind, most important first, capped independently of the extra spawn.
            var groups = new List<(int room, MonsterRole role, int kind)>();
            if (depth < 3) groups.Add((plan.EndRoom, MonsterRole.Elite, 1));
            // The bonus floor (#188): the existing ember warden (shape 3) holds the north hall with his pedestal.
            if (depth == 4) groups.Add((plan.EndRoom, MonsterRole.None, 3));
            groups.Add((plan.KeyRoom, MonsterRole.Ranged, 0)); groups.Add((plan.KeyRoom, MonsterRole.Ranged, 0)); groups.Add((plan.KeyRoom, MonsterRole.Shield, 1));
            if (treasure >= 0) { groups.Add((treasure, MonsterRole.Shield, 1)); groups.Add((treasure, MonsterRole.Swarm, 0)); groups.Add((treasure, MonsterRole.Swarm, 0)); }
            if (trap >= 0) groups.Add((trap, MonsterRole.Swarm, 0));
            for (int r = 0; r < plan.RoomCount; r++)
                if (r != plan.Entrance && r != plan.EndRoom && r != plan.KeyRoom && _roomKinds[r] == DungeonRoomKind.Ordinary)
                { groups.Add((r, MonsterRole.Swarm, 0)); groups.Add((r, MonsterRole.Swarm, 0)); }
            var spawns = new List<MonsterState>();
            var perRoom = new Dictionary<int, int>();
            foreach (var g in groups)
            {
                if (spawns.Count == OriginalGroupLimit) break;
                perRoom.TryGetValue(g.room, out int n); perRoom[g.room] = n + 1;
                long x = place[g.room].x * (long)CellMm + SpawnOffsetX[n], z = place[g.room].z * (long)CellMm + SpawnOffsetZ[n];
                int hp = g.kind == 0 ? 320 + depth * 40 : g.kind == 1 ? 480 + depth * 50 : EmberWardenHealth;
                spawns.Add(new MonsterState
                {
                    Id = 100 + depth * 10 + spawns.Count, Kind = g.kind, Family = MonsterFamily.Undead, Role = g.role,
                    Xmm = x, Zmm = z, PreviousXmm = x, PreviousZmm = z, Health = hp, MaxHealth = hp
                });
            }
            if (revision == ReaverRevision && depth <= 3)
            {
                // Compact plans have 7-9 rooms. Even with entrance, end, key and all three
                // special rooms set aside, at least one ordinary side chamber remains.
                // Prefer an unoccupied chamber, then the one farthest from the entrance.
                int side = Enumerable.Range(0, plan.RoomCount)
                    .Where(r => r != plan.Entrance && r != plan.EndRoom && r != plan.KeyRoom &&
                                _roomKinds[r] == DungeonRoomKind.Ordinary)
                    .OrderBy(r => perRoom.ContainsKey(r) ? 1 : 0)
                    .ThenByDescending(r => place[r].x * place[r].x + (place[r].z - EntranceZ) * (place[r].z - EntranceZ))
                    .ThenBy(r => r).First();
                // West cell of the 3 x 3 room, clear of the centred group and the chest.
                long x = (place[side].x - 1) * (long)CellMm, z = place[side].z * (long)CellMm;
                string definition = depth == 1 ? MonsterCatalog.GravebornRavager :
                    depth == 2 ? MonsterCatalog.SkullhornReaver : MonsterCatalog.DreadclawWarlord;
                spawns.Add(MonsterCatalog.Spawn(definition, 100 + depth * 10 + OriginalGroupLimit, x, z, depth));
            }
            _spawns = spawns.ToArray();
        }

        private static readonly long[] SpawnOffsetX = { 0, 1600, -1600, 0, 1600, -1600 };
        private static readonly long[] SpawnOffsetZ = { 0, 1200, 1200, -1600, -1200, -1200 };

        /// <summary>The ember warden of the bonus floor keeps the health of the existing warden of chapter 2.</summary>
        public const int EmberWardenHealth = 2800;
        /// <summary>Bonus floor only: the warden's pedestal with its eight-edged socket, at the north end of the hall.</summary>
        public bool HasPedestal { get { return Revision >= RoomNetworkRevision && Depth == 4; } }
        public const long PedestalXmm = 0, PedestalZmm = 19500;

        /// <summary>Kind of the network room at this index (revision 2); Ordinary for revision 1.</summary>
        public DungeonRoomKind RoomKind(int index) { return index >= 0 && index < _roomKinds.Length ? _roomKinds[index] : DungeonRoomKind.Ordinary; }
        public int KeyRoomIndex { get { return _keyRoomIndex; } }

        /// <summary>True on the ticks the trap plates show their warning before a strike.</summary>
        public bool TrapWarning(ulong tick)
        {
            if (!HasTrap) return false;
            int phase = (int)((tick + (ulong)_trapPhase) % TrapPeriodTicks);
            return phase >= TrapPeriodTicks - TrapWarningTicks;
        }
        /// <summary>True on the tick the trap plates strike.</summary>
        public bool TrapStrikes(ulong tick) { return HasTrap && (tick + (ulong)_trapPhase) % TrapPeriodTicks == 0; }
        /// <summary>True if the position stands on one of the trap room's plates.</summary>
        public bool OnTrapPlates(long x, long z)
        {
            if (!HasTrap || !Inside(x, z)) return false;
            return Math.Abs(CellOf(x) - TrapCellX) <= 1 && Math.Abs(CellOf(z) - TrapCellZ) <= 1;
        }

        /// <summary>
        /// True for a position on the hall side of a closed gate: the north hall and the descent, which only the gate
        /// opens. A saved player there would be shut in for good (review of PR #224).
        /// </summary>
        public bool BehindClosedGate(long x, long z)
        {
            if (!HasGate || GateOpen || !Inside(x, z)) return false;
            int cx = CellOf(x), cz = CellOf(z);
            return InHallRing(cx, cz) && !(cx == GateCellX && cz == GateCellZ);
        }

        private static bool InHallRing(int x, int z) { return x >= HallX - HallHalfWidth - 1 && x <= HallX + HallHalfWidth + 1 && z >= HallZ - 2 && z <= HallZ + 2; }

        /// <summary>
        /// Revision 3: lay the burial vault onto a finished room network. Every creature, chest, the key, shrine and trap
        /// are already placed, so the vault only adds floor and the rest of the floor is that of revision 2. The vault is a
        /// block of empty cells off the ring around the north hall. Largest block first (3 x 3, then 3 x 2 and 2 x 3, 2 x 2,
        /// 3 x 1 and 1 x 3, 2 x 1 and 1 x 2, a single cell); for each size the westernmost block with empty cells around it,
        /// joined to the nearest network floor by a corridor that keeps off the ring, comes before the westernmost block that
        /// opens straight onto the network (as the vault of the editor opened off the western chamber).
        /// </summary>
        private void AddBurialVault()
        {
            var sizes = new[] { (3, 3), (3, 2), (2, 3), (2, 2), (3, 1), (1, 3), (2, 1), (1, 2), (1, 1) };
            foreach (var size in sizes)
                foreach (bool apart in new[] { true, false })
                    for (int x = MinCell; x + size.Item1 - 1 <= MaxCell && !HasBurialVault; x++)
                        for (int z = MinCell; z + size.Item2 - 1 <= MaxCell && !HasBurialVault; z++)
                        {
                            int w = size.Item1, l = size.Item2;
                            if (!VaultBlockEmpty(x, z, w, l, apart, out bool touches) || (!apart && !touches)) continue;
                            if (apart && !JoinVault(x, z, w, l)) continue;
                            for (int a = x; a < x + w; a++) for (int b = z; b < z + l; b++) _cells[a + 6, b + 6] = true;
                            HasBurialVault = true; BurialVaultMinCellX = x; BurialVaultMinCellZ = z; BurialVaultWidth = w; BurialVaultLength = l;
                        }
            // Should no empty cell off the ring border the network, the floor stays that of revision 2: a new run never fails.
            if (!HasBurialVault) return;
            _chests[VaultChestIndex] = (BurialVaultCellX * (long)CellMm, BurialVaultCellZ * (long)CellMm);
            ChestMask |= 1 << VaultChestIndex;
            VaultChestBonus = VaultChestMinimumBonus + (int)(new DeterministicRng(_vaultSeed ^ ((ulong)Depth * 0x9E3779B97F4A7C15UL) ^ 0x56415554UL).Next64() % VaultChestBonusSpan);
        }

        /// <summary>True if the block lies in the grid with empty cells off the hall ring; with <paramref name="apart"/> its
        /// side neighbours must be empty too. <paramref name="touches"/>: a side neighbour is network floor outside the hall.</summary>
        private bool VaultBlockEmpty(int x0, int z0, int w, int l, bool apart, out bool touches)
        {
            touches = false;
            for (int x = x0 - 1; x <= x0 + w; x++)
                for (int z = z0 - 1; z <= z0 + l; z++)
                {
                    bool inside = x >= x0 && x < x0 + w && z >= z0 && z < z0 + l;
                    bool corner = (x == x0 - 1 || x == x0 + w) && (z == z0 - 1 || z == z0 + l);
                    if (corner || x < MinCell || x > MaxCell || z < MinCell || z > MaxCell) { if (inside) return false; continue; }
                    if (inside) { if (_cells[x + 6, z + 6] || InHallRing(x, z)) return false; continue; }
                    if (!_cells[x + 6, z + 6]) continue;
                    if (apart) return false;
                    if (!InHallRing(x, z)) touches = true;
                }
            return true;
        }

        /// <summary>Breadth-first from the vault through empty cells off the hall ring to the nearest network floor
        /// outside the hall; marks the corridor as floor. False if no such way exists.</summary>
        private bool JoinVault(int x0, int z0, int w, int l)
        {
            var previous = new (int x, int z)?[13, 13];
            var seen = new bool[13, 13];
            var queue = new Queue<(int x, int z)>();
            for (int x = x0; x < x0 + w; x++) for (int z = z0; z < z0 + l; z++) { seen[x + 6, z + 6] = true; queue.Enqueue((x, z)); }
            (int x, int z)? reached = null;
            while (queue.Count > 0 && reached == null)
            {
                var c = queue.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int nx = c.x + StepX[k], nz = c.z + StepZ[k];
                    if (nx < MinCell || nx > MaxCell || nz < MinCell || nz > MaxCell || seen[nx + 6, nz + 6] || InHallRing(nx, nz)) continue;
                    seen[nx + 6, nz + 6] = true; previous[nx + 6, nz + 6] = c;
                    if (_cells[nx + 6, nz + 6]) { reached = (nx, nz); break; }
                    queue.Enqueue((nx, nz));
                }
            }
            if (reached == null) return false;
            for (var c = previous[reached.Value.x + 6, reached.Value.z + 6]; c.HasValue; c = previous[c.Value.x + 6, c.Value.z + 6])
                _cells[c.Value.x + 6, c.Value.z + 6] = true;
            return true;
        }

        /// <summary>Carve a shortest corridor between two cells that keeps off the ring around the north hall.</summary>
        private void Carve((int x, int z) from, (int x, int z) to)
        {
            var previous = new (int x, int z)?[13, 13];
            var seen = new bool[13, 13];
            var queue = new Queue<(int x, int z)>();
            queue.Enqueue(from); seen[from.x + 6, from.z + 6] = true;
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c == to) break;
                for (int k = 0; k < 4; k++)
                {
                    int nx = c.x + StepX[k], nz = c.z + StepZ[k];
                    if (nx < MinCell || nx > MaxCell || nz < MinCell || nz > MaxCell || seen[nx + 6, nz + 6]) continue;
                    if (InHallRing(nx, nz)) continue;
                    seen[nx + 6, nz + 6] = true; previous[nx + 6, nz + 6] = c; queue.Enqueue((nx, nz));
                }
            }
            if (!seen[to.x + 6, to.z + 6]) throw new InvalidOperationException("Crypt room network could not be laid out.");
            for (var c = to; ; )
            {
                _cells[c.x + 6, c.z + 6] = true;
                if (c == from) break;
                c = previous[c.x + 6, c.z + 6].Value;
            }
        }
    }
}
