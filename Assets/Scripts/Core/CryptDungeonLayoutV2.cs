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
        /// <summary>1: fixed rooms of the first crypt. 2: the room network of issue #223.</summary>
        public int Revision { get; private set; } = 1;
        /// <summary>The network this floor was laid from; null for revision 1.</summary>
        public DungeonBlueprint Plan { get; private set; }
        /// <summary>Revision 2 only: the gate cell in front of the north hall, and whether it can be passed.</summary>
        public bool HasGate { get { return Revision == 2; } }
        public bool GateOpen { get; internal set; } = true;
        public const int GateCellX = 0, GateCellZ = 2;
        public bool HasKey { get { return Revision == 2; } }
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

        /// <summary>Pick up the key, use the shrine: the player has to come this close.</summary>
        public const long TouchRadiusMm = 1200L;
        /// <summary>The shrine restores what a small healing draught restores.</summary>
        public static int ShrineHeal { get { return CraftingRules.HealAmount(PotionTier.Small); } }
        /// <summary>Trap plates: one strike every TrapPeriodTicks, announced TrapWarningTicks before (issue #127 reaction budget).</summary>
        public const int TrapPeriodTicks = 30, TrapWarningTicks = 5;
        /// <summary>A trap strike hurts like a ghoul's blow (environmental damage, no block).</summary>
        public const int TrapDamage = 40;
        /// <summary>Creatures per floor at most.</summary>
        public const int MaximumCreatures = 8;

        /// <summary>Room places for the network's middle rooms (cell centres of 3 x 3 rooms).</summary>
        private static readonly (int x, int z)[] Slots = { (0, -1), (-4, -5), (4, -5), (-4, -1), (4, -1), (-5, 4), (5, 4) };
        private const int EntranceX = 0, EntranceZ = -5, HallX = 0, HallZ = 4, HallHalfWidth = 2;

        /// <summary>A crypt floor of the given revision: 1 for the fixed rooms of the first crypt, 2 for the room network.</summary>
        public static CryptDungeonLayout Create(ulong seed, int depth, int revision)
        {
            if (revision == 1) return new CryptDungeonLayout(seed, depth);
            if (revision != 2) throw new ArgumentOutOfRangeException(nameof(revision));
            if (depth < 1 || depth > 4) throw new ArgumentOutOfRangeException(nameof(depth));
            return new CryptDungeonLayout(seed, depth, DungeonBuilderV2.BuildCompact(seed, depth));
        }

        private CryptDungeonLayout(ulong seed, int depth, DungeonBlueprint plan)
        {
            Depth = depth; Revision = 2; Plan = plan; GateOpen = false;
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

            // Creature groups by room kind, most important first, at most MaximumCreatures.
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
                if (spawns.Count == MaximumCreatures) break;
                perRoom.TryGetValue(g.room, out int n); perRoom[g.room] = n + 1;
                long x = place[g.room].x * (long)CellMm + SpawnOffsetX[n], z = place[g.room].z * (long)CellMm + SpawnOffsetZ[n];
                int hp = g.kind == 0 ? 320 + depth * 40 : g.kind == 1 ? 480 + depth * 50 : EmberWardenHealth;
                spawns.Add(new MonsterState
                {
                    Id = 100 + depth * 10 + spawns.Count, Kind = g.kind, Family = MonsterFamily.Undead, Role = g.role,
                    Xmm = x, Zmm = z, PreviousXmm = x, PreviousZmm = z, Health = hp, MaxHealth = hp
                });
            }
            _spawns = spawns.ToArray();
        }

        private static readonly long[] SpawnOffsetX = { 0, 1600, -1600, 0, 1600, -1600 };
        private static readonly long[] SpawnOffsetZ = { 0, 1200, 1200, -1600, -1200, -1200 };

        /// <summary>The ember warden of the bonus floor keeps the health of the existing warden of chapter 2.</summary>
        public const int EmberWardenHealth = 2800;
        /// <summary>Bonus floor only: the warden's pedestal with its eight-edged socket, at the north end of the hall.</summary>
        public bool HasPedestal { get { return Revision == 2 && Depth == 4; } }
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
