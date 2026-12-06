using System;
using System.IO;
using System.Security.Cryptography;

namespace AreArpg.Core
{
    /// <summary>A bounded excursion using the authored Wildwood heights in integer millimetres.</summary>
    public sealed partial class ResourceLandExpedition
    {
        public const long EntranceXmm = 20000, EntranceZmm = 0;
        public const long MansionApproachXmm = 447723, MansionApproachZmm = 549880;
        private const long PassageRadiusMm = 2600, ForecourtRadiusMm = 14000;
        private const long MansionRootXmm = 452968, MansionRootZmm = 559225;
        private const long MansionDoorXmm = 455414, MansionDoorZmm = 558705;
        private const long MansionCos10000 = 9781, MansionSin10000 = 2079;
        private const long MansionCorridorRadiusMm = 1200;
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
        /// <summary>Sky time of this outing, wrapped to one lunar cycle. The moon keeps moving while the village is parked.</summary>
        public ulong SkyTicks { get; private set; }

        public void AdvanceSkyTick()
        {
            if (_village == null) return;
            SkyTicks = WorldSkyClock.LunarTicks(SkyTicks + 1);
        }

        // A quiet sky tick is visible immediately. The next existing save point captures it once, along with
        // the actual route, so the primary slot and its backup are never rotated by idle frames.
        public void RecordSkyAtCheckpoint() => Remember();
        public bool AtMansionApproach => Within(Xmm, Zmm, MansionApproachXmm, MansionApproachZmm);
        public bool CanReceiveMansionCandle => _village != null && !InMansion && AtMansionApproach &&
            !_village.Progression.MansionCandleReceived && Within(Xmm, Zmm, 446923, 550680, 1700);
        public bool CanPlaceMansionCandle => _village != null && InMansion &&
            _village.Progression.MansionCandleReceived && !_village.Progression.MansionCandlePlaced &&
            Within(Xmm, Zmm, 456393, 562634, 1200);

        public bool AtMansionTraveler => _village != null && InMansion && Within(Xmm, Zmm, 459873, 574552, 1600);
        public bool CanHearMansionTraveler => AtMansionTraveler && _village.Progression.MansionCandlePlaced &&
            !_village.Progression.MansionTravelerHeard;
        public bool CanTakeMansionBowl => _village != null && InMansion && _village.Progression.MansionTravelerHeard &&
            !_village.Progression.MansionBowlTaken && Within(Xmm, Zmm, 460300, 575580, 1700);

        // The acquired open book on the reading table at the back of the west library.
        public const int MansionGuestBookXmm = 451373, MansionGuestBookZmm = 599047;
        public bool AtMansionGuestBook => _village != null && InMansion && MansionGuestBookReachAt(Xmm, Zmm);

        // Within reach of the book and inside the west library/reading room itself, never through its west wall.
        internal static bool MansionGuestBookReachAt(long x, long z)
        {
            if (!UnderMansionRoofAt(x, z) || !Within(x, z, MansionGuestBookXmm, MansionGuestBookZmm, 1500)) return false;
            MansionLocal(x, z, out long localX, out long localZ);
            return localX >= -9000 && localX <= 400 && localZ >= 33000 && localZ <= 39000;
        }
        public bool CanInspectMansionGuestBook => AtMansionGuestBook && ActiveEncounterIndex < 0 &&
            _village.Progression.MansionBowlTaken && !_village.Progression.MansionGuestBookMatched;

        public bool TryInspectMansionGuestBook()
        {
            if (!CanInspectMansionGuestBook) return false;
            _village.Progression.MarkMansionGuestBookMatched();
            return true;
        }

        public bool TryHearMansionTraveler()
        {
            if (!CanHearMansionTraveler) return false;
            _village.Progression.MarkMansionTravelerHeard();
            return true;
        }

        public bool TryTakeMansionBowl()
        {
            if (!CanTakeMansionBowl) return false;
            _village.Progression.MarkMansionBowlTaken();
            return true;
        }

        public bool TryReceiveMansionCandle()
        {
            if (!CanReceiveMansionCandle) return false;
            _village.Progression.MarkMansionCandleReceived();
            return true;
        }

        public bool TryPlaceMansionCandle()
        {
            if (!CanPlaceMansionCandle) return false;
            _village.Progression.MarkMansionCandlePlaced();
            return true;
        }

        private readonly int _spawnX, _spawnZ;

        public long Xmm { get; private set; }
        public long Zmm { get; private set; }
        public long Ymm => HeightAt((int)Xmm, (int)Zmm);
        public bool AtReturn => Within(Xmm, Zmm, _spawnX, _spawnZ);

        public static bool CanDepart(ArenaSimulation game) =>
            game != null && game.IsVillage && game.Progression.EntryAct == 2 && !game.Progression.ResourceLandRoute.HasValue && game.InsidePlace == VillagePlace.None &&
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

        // The Mansion route also contains the approach outside the front door. The imported hall faces local +Z.
        public bool UnderMansionRoof => InMansion && UnderMansionRoofAt(Xmm, Zmm);

        /// <summary>Integer test shared by the sky and the HUD: a passage point behind the front door's plane.</summary>
        internal static bool UnderMansionRoofAt(long x, long z) => MansionPassage(x, z) &&
            (x - MansionRootXmm) * MansionSin10000 + (z - MansionRootZmm) * MansionCos10000 >= 0;

        internal static bool MansionPassage(long x, long z)
        {
            MansionLocal(x, z, out long localX, out long localZ);
            return MansionRoom(localX, localZ) || MansionDoorCorridor(x, z);
        }

        // The imported house's outer faces in the hall's frame (min X, max X, min Z, max Z), from the room prefabs' wall
        // colliders and the entrance facade: the corridor wing from the facade to the second room, the side chamber (its
        // south edge is its floor's, the art has no wall there) with its end-wall piece, the dining hall with the north
        // gallery, the hall's north-west corner post, the west wing and the sacristy's corner post. The west wing's
        // corner posts reach local Z 41500, past the Wildwood's north bound.
        private static readonly (int MinX, int MaxX, int MinZ, int MaxZ)[] MansionOuterFaces = {
            (-205, 5163, -487, 26113), (5163, 12395, 19300, 26113), (11000, 12501, 25487, 26113),
            (-205, 12395, 25187, 37963), (-205, 1000, 37319, 38500), (-48353, 205, 28037, 41500),
            (-48395, -47190, 40319, 41500)
        };

        // Outside the Mansion route the house is solid up to its outer faces plus the hero's radius, so no body overlaps
        // a wall: a centre exactly one radius from a face may stand. The Mansion route's rooms stay solid too (the second
        // room's rectangle reaches 350 mm past the side chamber's margin), so no Wildwood point lies under the roof.
        private static bool MansionHouse(long x, long z)
        {
            MansionLocal(x, z, out long localX, out long localZ);
            if (MansionRoom(localX, localZ)) return true;
            const long r = ArenaSimulation.PlayerRadiusMm;
            foreach (var f in MansionOuterFaces)
                if (localX > f.MinX - r && localX < f.MaxX + r && localZ > f.MinZ - r && localZ < f.MaxZ + r) return true;
            return false;
        }

        // The imported hall's frame: local +Z runs from the front door into the house.
        internal static void MansionLocal(long x, long z, out long localX, out long localZ)
        {
            long dx = x - MansionRootXmm, dz = z - MansionRootZmm;
            localX = (dx * MansionCos10000 - dz * MansionSin10000) / 10000;
            localZ = (dx * MansionSin10000 + dz * MansionCos10000) / 10000;
        }

        // The walkable room rectangles in that frame.
        private static bool MansionRoom(long localX, long localZ)
        {
            if (localX >= 400 && localX <= 4600 && localZ >= -300 && localZ <= 25500) return true;
            if (localX >= 400 && localX <= 11800 && localZ >= 18500 && localZ <= 25500) return true;
            if (localX >= 400 && localX <= 11800 && localZ >= 25500 && localZ <= 37500) return true;
            if (localX >= -9000 && localX <= 400 && localZ >= 33000 && localZ <= 39000) return true;
            if (localX >= -11000 && localX <= -9000 && localZ >= 34000 && localZ <= 35000) return true;
            if (localX >= -22000 && localX <= -11000 && localZ >= 33000 && localZ <= 39000) return true;
            if (localX >= -24000 && localX <= -22000 && localZ >= 34000 && localZ <= 35000) return true;
            if (localX >= -35000 && localX <= -24000 && localZ >= 33000 && localZ <= 39000) return true;
            if (localX >= -37000 && localX <= -35000 && localZ >= 33000 && localZ <= 35000) return true;
            return localX >= -46000 && localX <= -37000 && localZ >= 32000 && localZ <= 39000;
        }

        private static bool MansionDoorCorridor(long x, long z)
        {
            long segmentX = MansionDoorXmm - MansionApproachXmm;
            long segmentZ = MansionDoorZmm - MansionApproachZmm;
            long pointX = x - MansionApproachXmm;
            long pointZ = z - MansionApproachZmm;
            long lengthSquared = segmentX * segmentX + segmentZ * segmentZ;
            // Every corridor point lies within hypot(segment, radius) of the approach. Rejecting the rest first keeps
            // |cross| small enough that cross * cross cannot overflow for points far across the Wildwood.
            if (pointX * pointX + pointZ * pointZ > lengthSquared + MansionCorridorRadiusMm * MansionCorridorRadiusMm) return false;
            long projection = pointX * segmentX + pointZ * segmentZ;
            if (projection < 0 || projection > lengthSquared) return false;
            long cross = pointX * segmentZ - pointZ * segmentX;
            return cross * cross <= MansionCorridorRadiusMm * MansionCorridorRadiusMm * lengthSquared;
        }

        internal static bool ValidPosition(long x, long z, bool mansion) => ValidPosition(x, z, mansion, true);

        /// <summary>A saved route point: valid as it stands, or a Wildwood point that was valid before the house became
        /// solid and now lies in it. That one resumes at the Mansion approach; every other point is refused.</summary>
        internal static bool TryRestorePosition(int x, int z, bool mansion, out int restoredX, out int restoredZ)
        {
            restoredX = x;
            restoredZ = z;
            if (ValidPosition(x, z, mansion, true)) return true;
            if (mansion || !ValidPosition(x, z, false, false)) return false;
            restoredX = (int)MansionApproachXmm;
            restoredZ = (int)MansionApproachZmm;
            return true;
        }

        private static bool ValidPosition(long x, long z, bool mansion, bool solidHouse)
        {
            if (x < ArenaSimulation.PlayerRadiusMm || x > EastEdgeMm - ArenaSimulation.PlayerRadiusMm ||
                z < ArenaSimulation.PlayerRadiusMm || z > NorthEdgeMm - ArenaSimulation.PlayerRadiusMm ||
                (mansion && !Within(x, z, MansionApproachXmm, MansionApproachZmm, ForecourtRadiusMm) &&
                    !MansionPassage(x, z)) || (!mansion && solidHouse && MansionHouse(x, z))) return false;
            foreach (var b in Buildings)
            {
                long dx = x - b.X, dz = z - b.Z;
                if (dx * dx + dz * dz < (long)b.Radius * b.Radius &&
                    !(mansion && b.X == MansionRootXmm && b.Z == MansionRootZmm && MansionPassage(x, z)))
                    return false;
            }
            return true;
        }

        public bool TryBind(ArenaSimulation game)
        {
            if (_village != null || game == null || game.ActiveResourceLand != null || !game.IsVillage || game.Progression.EntryAct != 2 || game.Progression.Journey.Active ||
                game.InsidePlace != VillagePlace.None || game.GameOver || game.LootOnGround) return false;
            var saved = game.Progression.ResourceLandRoute;
            if (saved.HasValue)
            {
                var state = saved.Value;
                if (!ValidPosition(state.Xmm, state.Zmm, state.InMansion) || !game.RestoreResourceLandAnchor(state)) return false;
                Xmm = state.Xmm;
                Zmm = state.Zmm;
                InMansion = state.InMansion;
                SkyTicks = state.SkyTicks;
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
                    _village.ResourceLandWorldSeed, _village.CurrentTick, (int)_village.PlayerXmm, (int)_village.PlayerZmm, SkyTicks);
        }

        public bool TrySetMansion(bool enter)
        {
            if (_village == null || !AtMansionApproach || InMansion == enter || ActiveEncounterIndex >= 0) return false;
            InMansion = enter;
            Remember();
            return true;
        }

        public bool TryReturn()
        {
            if (_village == null || InMansion || !AtReturn || ActiveEncounterIndex >= 0) return false;
            if (Fight != null) _village.ReturnFromWildwood(Fight.HeroHealth);
            _village.Progression.WildwoodFight = null;
            _village.Progression.ResourceLandRoute = null;
            _village.ActiveResourceLand = null;
            SkyTicks = 0;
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
        public void Step(long xbp, long zbp, long moveSpeedBp)
        {
            MoveEncounterPlayer(xbp, zbp, moveSpeedBp, false);
            StepEncounters(false, false);
        }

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
