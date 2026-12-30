using System;
using System.IO;
using System.Security.Cryptography;

namespace AreArpg.Core
{
    /// <summary>A bounded excursion using the authored Wildwood heights in integer millimetres.</summary>
    public sealed partial class ResourceLandExpedition
    {
        public const long EntranceXmm = 20000, EntranceZmm = 0;
        /// <summary>On the porch before the south door of the new house (#280): here the Mansion route begins and ends.</summary>
        public const long MansionApproachXmm = 481814, MansionApproachZmm = 560251;
        private const long PassageRadiusMm = 2600;
        private const long MansionRootXmm = 452968, MansionRootZmm = 559225;
        private const long MansionCos10000 = 9781, MansionSin10000 = 2079;
        // Where the lantern keeper stands on the porch, west of the door; the candle is placed in the hall behind the door.
        private const long LanternKeeperXmm = 479299, LanternKeeperZmm = 559967, CandleXmm = 482957, CandleZmm = 565631;
        // The traveler rests in the north salon; the bowl stands on the small table beside him.
        private const long TravelerXmm = 480268, TravelerZmm = 586650, BowlXmm = 481053, BowlZmm = 587455;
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
        /// <summary>The house button: at the approach, and only where the hero may stand on the route he switches to. The approach
        /// circle reaches through the south door into the hall (#280); leaving from there would strand him inside the house.</summary>
        public bool CanSetMansion => _village != null && AtMansionApproach && ValidPosition(Xmm, Zmm, !InMansion);
        public bool CanReceiveMansionCandle => _village != null && !InMansion && AtMansionApproach &&
            !_village.Progression.MansionCandleReceived && Within(Xmm, Zmm, LanternKeeperXmm, LanternKeeperZmm, 1700);
        public bool CanPlaceMansionCandle => _village != null && InMansion &&
            _village.Progression.MansionCandleReceived && !_village.Progression.MansionCandlePlaced &&
            Within(Xmm, Zmm, CandleXmm, CandleZmm, 1200);

        public bool AtMansionTraveler => _village != null && InMansion && Within(Xmm, Zmm, TravelerXmm, TravelerZmm, 1600);
        public bool CanHearMansionTraveler => AtMansionTraveler && _village.Progression.MansionCandlePlaced &&
            !_village.Progression.MansionTravelerHeard;
        public bool CanTakeMansionBowl => _village != null && InMansion && _village.Progression.MansionTravelerHeard &&
            !_village.Progression.MansionBowlTaken && Within(Xmm, Zmm, BowlXmm, BowlZmm, 1700);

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
            _village.Progression.MansionBowlTaken && MansionGuestCount == 0;

        public bool TryInspectMansionGuestBook()
        {
            if (!CanInspectMansionGuestBook) return false;
            _village.Progression.MarkMansionGuestBookMatched();
            RegisterMansionVisit();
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
        public long Ymm => GroundAt(Xmm, Zmm);
        public bool AtReturn => Within(Xmm, Zmm, _spawnX, _spawnZ);

        public static bool CanDepart(ArenaSimulation game) =>
            game != null && game.IsVillage && game.Progression.EntryAct == 2 &&
            (!game.Progression.Journey.Active || game.Progression.CanParkPilotJourney) &&
            !game.Progression.ResourceLandRoute.HasValue && !game.Progression.OpenWorldPilotTransit.HasValue && game.InsidePlace == VillagePlace.None &&
            !game.GameOver && !game.LootOnGround && ValidVillageAnchor(game.PlayerXmm, game.PlayerZmm);

        public static bool IsVillageGate(long x, long z) => ValidVillageAnchor(x, z);

        // Bound the approach and the step that enters the trigger. This does
        // not enlarge the departure area or relax its walkability checks.
        internal static bool NearVillageGate(long x, long z) =>
            Within(x, z, EntranceXmm, EntranceZmm, PassageRadiusMm + 2 * ArenaSimulation.PlayerSpeedMmPerTick);

        internal static bool ValidVillageAnchor(long x, long z) =>
            x >= EntranceXmm - PassageRadiusMm && x <= EntranceXmm + PassageRadiusMm &&
            z >= EntranceZmm - PassageRadiusMm && z <= EntranceZmm + PassageRadiusMm &&
            Within(x, z, EntranceXmm, EntranceZmm) && EntryWorldLayout.CanStand(x, z);

        public ResourceLandExpedition(byte[] data, bool pilotPacks=false)
        {
            _pilotPackEnabled=pilotPacks;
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

        // The new house (#280): the generated MansionLayout decides its ground floor, porch and forecourt; the west wing keeps its
        // rooms. The Mansion route covers the house and its porch, where the approach lies before the south door.
        public bool UnderMansionRoof => InMansion && UnderMansionRoofAt(Xmm, Zmm);

        /// <summary>Integer test shared by the sky and the HUD: inside the house (behind its doors) or in a west-wing room.</summary>
        internal static bool UnderMansionRoofAt(long x, long z)
        {
            MansionLocal(x, z, out long localX, out long localZ);
            return MansionLayout.At(localX, localZ) == MansionLayout.Cell.Inside || WestWingRoom(localX, localZ);
        }

        /// <summary>Where the Mansion route may stand: the house, its porch and the west wing.</summary>
        internal static bool MansionPassage(long x, long z)
        {
            MansionLocal(x, z, out long localX, out long localZ);
            var cell = MansionLayout.At(localX, localZ);
            return cell == MansionLayout.Cell.Inside || cell == MansionLayout.Cell.Porch || cell == MansionLayout.Cell.PorchMansion ||
                WestWingRoom(localX, localZ);
        }

        // The west wing's outer faces in the house's frame (min X, max X, min Z, max Z), from the room prefabs' wall colliders:
        // the wing itself and the sacristy's corner post. Its corner posts reach local Z 41500, past the Wildwood's north bound.
        private static readonly (int MinX, int MaxX, int MinZ, int MaxZ)[] MansionOuterFaces = {
            (-48353, 205, 28037, 41500), (-48395, -47190, 40319, 41500)
        };

        // Outside the Mansion route the house is solid: the layout's house cells (the hero's radius is part of them), the west
        // wing's rooms and its outer faces plus the radius. The porch and the forecourt stay open.
        private static bool MansionHouse(long x, long z)
        {
            MansionLocal(x, z, out long localX, out long localZ);
            var cell = MansionLayout.At(localX, localZ);
            if (cell == MansionLayout.Cell.Inside || cell == MansionLayout.Cell.PorchMansion || cell == MansionLayout.Cell.Solid ||
                WestWingRoom(localX, localZ)) return true;
            const long r = ArenaSimulation.PlayerRadiusMm;
            foreach (var f in MansionOuterFaces)
                if (localX > f.MinX - r && localX < f.MaxX + r && localZ > f.MinZ - r && localZ < f.MaxZ + r) return true;
            return false;
        }

        // The mansion's frame: local +Z runs from the south door into the house, local +X along its south facade.
        internal static void MansionLocal(long x, long z, out long localX, out long localZ)
        {
            long dx = x - MansionRootXmm, dz = z - MansionRootZmm;
            localX = (dx * MansionCos10000 - dz * MansionSin10000) / 10000;
            localZ = (dx * MansionSin10000 + dz * MansionCos10000) / 10000;
        }

        // The west wing's walkable rooms in that frame, from the west library to the sacristy. Its east wall (local X -400..0,
        // pieces Ost_A/B/C) is open at local Z 31530..35950 and 37550..39390; the annex beyond it leads to the kitchen.
        private static bool WestWingRoom(long localX, long localZ)
        {
            if (localX >= -9000 && localX <= -450 && localZ >= 33000 && localZ <= 39000) return true;
            // The opening toward the annex; east of local X 0 the kitchen's own wall stands up to Z 34000 (layout Solid cells).
            if (localX >= -450 && localX <= 400 && ((localZ >= 33000 && localZ <= 35500 && (localX <= 0 || localZ >= 34000)) ||
                (localZ >= 38000 && localZ <= 38940))) return true;
            return WestWingFarRooms(localX, localZ);
        }

        // The west wing as the rules before #280 read it: its first room ran to local X 400, where the old dining hall began.
        private static bool LegacyWestWingRoom(long localX, long localZ) =>
            (localX >= -9000 && localX <= 400 && localZ >= 33000 && localZ <= 39000) || WestWingFarRooms(localX, localZ);

        private static bool WestWingFarRooms(long localX, long localZ)
        {
            if (localX >= -11000 && localX <= -9000 && localZ >= 34000 && localZ <= 35000) return true;
            if (localX >= -22000 && localX <= -11000 && localZ >= 33000 && localZ <= 39000) return true;
            if (localX >= -24000 && localX <= -22000 && localZ >= 34000 && localZ <= 35000) return true;
            if (localX >= -35000 && localX <= -24000 && localZ >= 33000 && localZ <= 39000) return true;
            if (localX >= -37000 && localX <= -35000 && localZ >= 33000 && localZ <= 35000) return true;
            return localX >= -46000 && localX <= -37000 && localZ >= 32000 && localZ <= 39000;
        }

        /// <summary>The ground the hero stands on: the floor in the house, on the porch and in the west wing; the blended
        /// forecourt before the porch; elsewhere the Wildwood's own heights.</summary>
        private long GroundAt(long x, long z)
        {
            MansionLocal(x, z, out long localX, out long localZ);
            var cell = MansionLayout.At(localX, localZ);
            if (cell == MansionLayout.Cell.Inside || cell == MansionLayout.Cell.Porch || cell == MansionLayout.Cell.PorchMansion ||
                (InMansion && WestWingRoom(localX, localZ))) return MansionLayout.FloorMm;
            if (cell == MansionLayout.Cell.Band && MansionLayout.TryBandHeight(localX, localZ, out long band)) return band;
            return HeightAt((int)x, (int)z);
        }

        internal static bool ValidPosition(long x, long z, bool mansion) => ValidPosition(x, z, mansion, true);

        /// <summary>A saved route point: valid as it stands, or a point that the rules before the new house (#280) or before
        /// the house became solid accepted. Such a point resumes at the Mansion approach; every other point is refused.</summary>
        internal static bool TryRestorePosition(int x, int z, bool mansion, out int restoredX, out int restoredZ)
        {
            restoredX = x;
            restoredZ = z;
            if (ValidPosition(x, z, mansion, true)) return true;
            if (!LegacyPosition(x, z, mansion)) return false;
            restoredX = (int)MansionApproachXmm;
            restoredZ = (int)MansionApproachZmm;
            return true;
        }

        private static bool ValidPosition(long x, long z, bool mansion, bool solidHouse)
        {
            if (!InsideBounds(x, z) || (mansion && !MansionPassage(x, z)) || (!mansion && solidHouse && MansionHouse(x, z))) return false;
            foreach (var b in Buildings)
            {
                // The old house's ring stays in the layout file for its format check; the new house is the generated layout.
                if (b.X == MansionRootXmm && b.Z == MansionRootZmm) continue;
                long dx = x - b.X, dz = z - b.Z;
                if (dx * dx + dz * dz < (long)b.Radius * b.Radius) return false;
            }
            return true;
        }

        private static bool InsideBounds(long x, long z) =>
            x >= ArenaSimulation.PlayerRadiusMm && x <= EastEdgeMm - ArenaSimulation.PlayerRadiusMm &&
            z >= ArenaSimulation.PlayerRadiusMm && z <= NorthEdgeMm - ArenaSimulation.PlayerRadiusMm;

        // The rules before the new house (#280), kept only to read routes saved under them: the old approach and its 14 m
        // forecourt, the door corridor, the old front rooms and the west wing on the Mansion route; on the Wildwood route any
        // point outside the old house's ring (the house was not always solid).
        private const long LegacyApproachXmm = 447723, LegacyApproachZmm = 549880, LegacyDoorXmm = 455414, LegacyDoorZmm = 558705;

        internal static bool LegacyPosition(long x, long z, bool mansion)
        {
            if (!InsideBounds(x, z)) return false;
            foreach (var b in Buildings)
            {
                long dx = x - b.X, dz = z - b.Z;
                bool ring = dx * dx + dz * dz < (long)b.Radius * b.Radius;
                if (ring && !(mansion && b.X == MansionRootXmm && b.Z == MansionRootZmm && LegacyPassage(x, z))) return false;
            }
            return !mansion || Within(x, z, LegacyApproachXmm, LegacyApproachZmm, 14000) || LegacyPassage(x, z);
        }

        private static bool LegacyPassage(long x, long z)
        {
            MansionLocal(x, z, out long localX, out long localZ);
            if ((localX >= 400 && localX <= 4600 && localZ >= -300 && localZ <= 25500) ||
                (localX >= 400 && localX <= 11800 && localZ >= 18500 && localZ <= 37500) || LegacyWestWingRoom(localX, localZ)) return true;
            long segmentX = LegacyDoorXmm - LegacyApproachXmm, segmentZ = LegacyDoorZmm - LegacyApproachZmm;
            long pointX = x - LegacyApproachXmm, pointZ = z - LegacyApproachZmm;
            long lengthSquared = segmentX * segmentX + segmentZ * segmentZ;
            const long radius = 1200;
            if (pointX * pointX + pointZ * pointZ > lengthSquared + radius * radius) return false;
            long projection = pointX * segmentX + pointZ * segmentZ;
            if (projection < 0 || projection > lengthSquared) return false;
            long cross = pointX * segmentZ - pointZ * segmentX;
            return cross * cross <= radius * radius * lengthSquared;
        }

        public bool TryBind(ArenaSimulation game)
        {
            if (_village != null || game == null || game.ActiveResourceLand != null || game.Progression.OpenWorldPilotTransit.HasValue || !game.IsVillage || game.Progression.EntryAct != 2 || (game.Progression.Journey.Active&&!game.Progression.AllowsPilotParkedJourney) ||
                game.InsidePlace != VillagePlace.None || game.GameOver || game.LootOnGround) return false;
            if(!_pilotPackEnabled&&game.Progression.PilotPacks?.ActiveSite>=0)return false;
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
            BindPilotPacks();
            Remember();
            PlanGathering(saved.HasValue);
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
            if (!CanSetMansion || InMansion == enter || ActiveEncounterIndex >= 0) return false;
            InMansion = enter;
            if (enter) RegisterMansionVisit();
            Remember();
            return true;
        }

        public bool TryReturn()
        {
            if (_village == null || _village.Progression.PilotCliffVisit.HasValue || InMansion || !AtReturn || ActiveEncounterIndex >= 0) return false;
            if (Fight != null) _village.ReturnFromWildwood(Fight.HeroHealth);
            Packs?.Release();
            _village.Progression.WildwoodFight = null;
            _village.Progression.ResourceLandRoute = null;
            _village.ActiveResourceLand = null;
            SkyTicks = 0;
            _village = null;
            return true;
        }

        /// <summary>
        /// Brings a bound expedition home when its Wildwood cannot be shown (owner 2026-12-12, Play 1.0.4: a resumed expedition
        /// that failed to enter locked the whole game). Unlike TryReturn it needs neither the gate nor a quiet fight: the hero
        /// keeps his health (at least 1) and stands at the village anchor he left from; route, fight and sky ticks are dropped,
        /// everything already earned stays in the progression.
        /// </summary>
        public bool AbandonToVillage()
        {
            if (_village == null) return false;
            _village.Progression.SetPilotNorthTransit(null);
            _village.Progression.SetPilotCliffVisit(null);
            if (Fight != null) _village.ReturnFromWildwood(Fight.HeroHealth);
            Packs?.Release();
            _village.Progression.WildwoodFight = null;
            _village.Progression.ResourceLandRoute = null;
            _village.ActiveResourceLand = null;
            SkyTicks = 0;
            _village = null;
            return true;
        }

        /// <summary>A saved route that no expedition can bind any more is forgotten, so the village stays playable.</summary>
        public static bool ForgetRoute(ArenaSimulation game)
        {
            if (game == null || game.ActiveResourceLand != null || !game.Progression.ResourceLandRoute.HasValue) return false;
            // As TryReturn and AbandonToVillage: the hero keeps the health he had in the saved fight.
            var fight = game.Progression.WildwoodFight;
            if (fight != null) game.ReturnFromWildwood(fight.HeroHealth);
            game.Progression.PilotPacks?.Release();
            game.Progression.SetPilotNorthTransit(null);
            game.Progression.SetPilotCliffVisit(null);
            game.Progression.WildwoodFight = null;
            game.Progression.ResourceLandRoute = null;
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

        /// <summary>The points between the two ends of a step, wherever the step touches the house's grid (#280): a full step is
        /// 620 mm, the grid's thinnest wall one 250 mm cell, so four points 124 mm apart cannot all miss it. Elsewhere in the
        /// Wildwood only the end counts, as before.</summary>
        internal static bool ClearPath(long x, long z, long dx, long dz, bool mansion)
        {
            if (!OnMansionGrid(x, z) && !OnMansionGrid(x + dx, z + dz)) return true;
            for (int i = 1; i < 5; i++)
                if (!ValidPosition(x + dx * i / 5, z + dz * i / 5, mansion)) return false;
            return true;
        }

        private static bool OnMansionGrid(long x, long z)
        {
            MansionLocal(x, z, out long localX, out long localZ);
            return localX >= MansionLayout.MinXmm - 1000 && localX < MansionLayout.MinXmm + MansionLayout.Columns * MansionLayout.CellMm + 1000 &&
                localZ >= MansionLayout.MinZmm - 1000 && localZ < MansionLayout.MinZmm + MansionLayout.RowCount * MansionLayout.CellMm + 1000;
        }

        private bool TryStep(long dx, long dz)
        {
            long x = Xmm + dx, z = Zmm + dz;
            if ((dx == 0 && dz == 0) || !CanStand(x, z) || !ClearPath(Xmm, Zmm, dx, dz, InMansion)) return false;
            long rise = Math.Abs(GroundAt(x, z) - Ymm);
            long run = FixedMath.IntegerSqrt(dx * dx + dz * dz);
            if (rise * 100 > run * 40 + 200) return false;
            Xmm = x;
            Zmm = z;
            MarkMansionGroundsLeft();
            Remember();
            return true;
        }

        /// <summary>Advance exactly one game tick with the usual normalized directional input.</summary>
        public void Step(long xbp, long zbp, long moveSpeedBp)
        {
            if(_village?.Progression.PilotCliffVisit.HasValue==true)return;
            MoveEncounterPlayer(xbp, zbp, moveSpeedBp, false);
            StepEncounters(false, false);
        }

        public bool AtBridgeAnchor => Xmm == ReturnXmm && Zmm == ReturnZmm;

        // Finish the actual walk on Wildwood ground before handing authority to the bridge.
        // Round the divisor up so even a diagonal step cannot exceed the tick budget.
        public bool StepToBridgeAnchor(long moveSpeedBp)
        {
            if (_village == null || !AtReturn || InMansion || ActiveEncounterIndex >= 0 ||
                _village.GameOver || _village.LootOnGround || _village.Progression.PilotNorthTransit.HasValue ||
                _village.Progression.PilotCliffVisit.HasValue || AtBridgeAnchor) return false;
            long dx = ReturnXmm - Xmm, dz = ReturnZmm - Zmm;
            long squared = dx * dx + dz * dz;
            long speed = ArenaSimulation.PlayerSpeedMmPerTick * FixedMath.Clamp(moveSpeedBp, 0, 20000) / 10000L;
            if (squared <= speed * speed) return TryStep(dx, dz);
            long distance = FixedMath.IntegerSqrt(squared);
            if (distance * distance < squared) distance++;
            return TryStep(dx * speed / distance, dz * speed / distance);
        }

        public bool TryMove(long xbp, long zbp, long moveSpeedBp)
        {
            if(_village?.Progression.PilotNorthTransit.HasValue==true||_village?.Progression.PilotCliffVisit.HasValue==true)return false;
            var (dx, dz) = MoveDelta(xbp, zbp, moveSpeedBp, ActiveEncounterIndex < 0);
            if (dx == 0 && dz == 0) return false;
            return TryStep(dx, dz) || (dz != 0 && TryStep(dx, 0)) || (dx != 0 && TryStep(0, dz));
        }

        internal static (long X, long Z) MoveDelta(long xbp, long zbp, long moveSpeedBp, bool walking)
        {
            xbp = FixedMath.Clamp(xbp, -10000, 10000);
            zbp = FixedMath.Clamp(zbp, -10000, 10000);
            long squared = xbp * xbp + zbp * zbp;
            if (squared < 40000) return (0, 0);
            long magnitude = FixedMath.IntegerSqrt(squared);
            long speed = ArenaSimulation.PlayerSpeedMmPerTick * FixedMath.Clamp(moveSpeedBp, 0, 20000) / 10000L;
            long dx = xbp * speed / magnitude, dz = zbp * speed / magnitude;
            long limit = speed * speed;
            if (walking && dx * dx + dz * dz > limit)
                ArenaSimulation.TrimWalkingDiagonal(ref dx, ref dz, limit);
            return (dx, dz);
        }
    }
}
