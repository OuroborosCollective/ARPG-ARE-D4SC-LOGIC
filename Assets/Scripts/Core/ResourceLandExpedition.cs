using System;
using System.IO;
using System.Security.Cryptography;

namespace AreArpg.Core
{
    /// <summary>A bounded excursion using the authored Wildwood heights in integer millimetres.</summary>
    public sealed class ResourceLandExpedition
    {
        public const long EntranceXmm = 20000, EntranceZmm = 0;
        public const long MansionApproachXmm = 447723, MansionApproachZmm = 549880;
        private const long PassageRadiusMm = 2600, ForecourtRadiusMm = 14000;
        private const int EastEdgeMm = 649740, NorthEdgeMm = 599760;
        private const int Columns = 417, Rows = 385;
        private readonly int[] _x = new int[Columns], _z = new int[Rows];
        private readonly short[] _heights = new short[Columns * Rows];
        // Shared by the on-disk validator and movement. The layout reader checks these authored blockers.
        private static readonly (int X, int Z, int Radius)[] Buildings = {
            (275087, 321918, 12000), (376621, 337660, 9000), (452968, 559225, 6500)
        };
        private ArenaSimulation _village;
        public long ReturnXmm => _spawnX;
        public long ReturnZmm => _spawnZ;
        public bool InMansion { get; private set; }
        public bool AtMansionApproach => Within(Xmm, Zmm, MansionApproachXmm, MansionApproachZmm);
        private readonly int _spawnX, _spawnZ;

        public long Xmm { get; private set; }
        public long Zmm { get; private set; }
        public long Ymm => HeightAt((int)Xmm, (int)Zmm);
        public bool AtReturn => Within(Xmm, Zmm, _spawnX, _spawnZ);

        public static bool CanDepart(ArenaSimulation game) =>
            game != null && game.Progression.EntryAct == 2 && !game.Progression.ResourceLandRoute.HasValue && game.InsidePlace == VillagePlace.None &&
            !game.GameOver && !game.LootOnGround && ValidVillageAnchor(game.PlayerXmm, game.PlayerZmm);

        internal static bool ValidVillageAnchor(long x, long z) =>
            x >= EntranceXmm - PassageRadiusMm && x <= EntranceXmm + PassageRadiusMm &&
            z >= EntranceZmm - PassageRadiusMm && z <= EntranceZmm + PassageRadiusMm &&
            Within(x, z, EntranceXmm, EntranceZmm) && EntryWorldLayout.CanStand(x, z);

        public ResourceLandExpedition(byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            using (var sha = SHA256.Create())
            {
                string key = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
                if (!string.Equals(key, ResourceLandRouteState.LayoutHash, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Wildwood layout revision");
            }
            using (var reader = new BinaryReader(new MemoryStream(data, false)))
            {
                if (reader.ReadInt32() != 0x31524C57) throw new InvalidDataException("Wildwood layout header");
                _spawnX = reader.ReadInt32();
                _spawnZ = reader.ReadInt32();
                foreach (var b in Buildings)
                    if (reader.ReadInt32() != b.X || reader.ReadInt32() != b.Z || reader.ReadInt32() != b.Radius)
                        throw new InvalidDataException("Wildwood obstacle revision");
                for (int i = 0; i < _x.Length; i++) _x[i] = reader.ReadInt32();
                for (int i = 0; i < _z.Length; i++) _z[i] = reader.ReadInt32();
                for (int i = 0; i < _heights.Length; i++) _heights[i] = reader.ReadInt16();
                if (reader.BaseStream.Position != data.Length) throw new InvalidDataException("Wildwood layout length");
            }
            if (_x[0] != 0 || _z[0] != 0 || _x[Columns - 1] != EastEdgeMm || _z[Rows - 1] != NorthEdgeMm)
                throw new InvalidDataException("Wildwood bounds revision");
            Xmm = _spawnX;
            Zmm = _spawnZ;
            if (!CanStand(Xmm, Zmm)) throw new InvalidDataException("Wildwood entry point");
        }

        public bool CanStand(long x, long z) => ValidPosition(x, z, InMansion);

        internal static bool ValidPosition(long x, long z, bool mansion)
        {
            if (x < ArenaSimulation.PlayerRadiusMm || x > EastEdgeMm - ArenaSimulation.PlayerRadiusMm ||
                z < ArenaSimulation.PlayerRadiusMm || z > NorthEdgeMm - ArenaSimulation.PlayerRadiusMm ||
                (mansion && !Within(x, z, MansionApproachXmm, MansionApproachZmm, ForecourtRadiusMm))) return false;
            foreach (var b in Buildings)
            {
                long dx = x - b.X, dz = z - b.Z;
                if (dx * dx + dz * dz < (long)b.Radius * b.Radius) return false;
            }
            return true;
        }

        public bool TryBind(ArenaSimulation game)
        {
            if (_village != null || game == null || game.ActiveResourceLand != null || game.Progression.EntryAct != 2 || game.Progression.Journey.Active ||
                game.InsidePlace != VillagePlace.None || game.GameOver || game.LootOnGround) return false;
            var saved = game.Progression.ResourceLandRoute;
            if (saved.HasValue)
            {
                var state = saved.Value;
                if (!ValidPosition(state.Xmm, state.Zmm, state.InMansion) || !game.RestoreResourceLandAnchor(state)) return false;
                Xmm = state.Xmm;
                Zmm = state.Zmm;
                InMansion = state.InMansion;
            }
            else if (!CanDepart(game)) return false;
            _village = game;
            game.ActiveResourceLand = this;
            Remember();
            return true;
        }

        private void Remember()
        {
            if (_village != null)
                _village.Progression.ResourceLandRoute = new ResourceLandRouteState(InMansion, (int)Xmm, (int)Zmm,
                    _village.ResourceLandWorldSeed, _village.CurrentTick, (int)_village.PlayerXmm, (int)_village.PlayerZmm);
        }

        public bool TrySetMansion(bool enter)
        {
            if (_village == null || !AtMansionApproach || InMansion == enter) return false;
            InMansion = enter;
            Remember();
            return true;
        }

        public bool TryReturn()
        {
            if (_village == null || InMansion || !AtReturn) return false;
            _village.Progression.ResourceLandRoute = null;
            _village.ActiveResourceLand = null;
            _village = null;
            return true;
        }

        private static bool Within(long x, long z, long cx, long cz, long radius = PassageRadiusMm)
        {
            long dx = x - cx, dz = z - cz;
            return dx * dx + dz * dz <= radius * radius;
        }

        private static int Lower(int[] axis, int mm)
        {
            int index = Array.BinarySearch(axis, mm);
            return index < 0 ? ~index - 1 : Math.Min(index, axis.Length - 2);
        }

        private long HeightAt(int x, int z)
        {
            int column = Lower(_x, x), row = Lower(_z, z);
            long dx = x - _x[column], dz = z - _z[row];
            long spanX = _x[column + 1] - _x[column], spanZ = _z[row + 1] - _z[row];
            long area = spanX * spanZ;
            long east = dx * spanZ, north = dz * spanX;
            int at = row * Columns + column;
            long height;
            // Match the exact diagonal used by the source-derived Unity terrain.
            if (east + north <= area)
                height = _heights[at] * (area - east - north) + _heights[at + 1] * east + _heights[at + Columns] * north;
            else
                height = _heights[at + Columns + 1] * (east + north - area) +
                    _heights[at + 1] * (area - north) + _heights[at + Columns] * (area - east);
            return height * 1000 / (128 * area);
        }

        private bool TryStep(long dx, long dz)
        {
            long x = Xmm + dx, z = Zmm + dz;
            if ((dx == 0 && dz == 0) || !CanStand(x, z)) return false;
            long rise = Math.Abs(HeightAt((int)x, (int)z) - Ymm);
            long run = FixedMath.IntegerSqrt(dx * dx + dz * dz);
            if (rise * 100 > run * 40 + 200) return false;
            Xmm = x;
            Zmm = z;
            Remember();
            return true;
        }

        /// <summary>Advance exactly one game tick with the usual normalized directional input.</summary>
        public void Step(long xbp, long zbp, long moveSpeedBp) => TryMove(xbp, zbp, moveSpeedBp);

        public bool TryMove(long xbp, long zbp, long moveSpeedBp)
        {
            xbp = FixedMath.Clamp(xbp, -10000, 10000);
            zbp = FixedMath.Clamp(zbp, -10000, 10000);
            long squared = xbp * xbp + zbp * zbp;
            if (squared < 40000) return false;
            long magnitude = FixedMath.IntegerSqrt(squared);
            long speed = ArenaSimulation.PlayerSpeedMmPerTick * FixedMath.Clamp(moveSpeedBp, 0, 20000) / 10000L;
            long dx = xbp * speed / magnitude, dz = zbp * speed / magnitude;
            return TryStep(dx, dz) || (dz != 0 && TryStep(dx, 0)) || (dx != 0 && TryStep(0, dz));
        }
    }
}
