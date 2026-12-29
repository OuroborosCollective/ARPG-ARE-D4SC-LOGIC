using System;
using System.Globalization;
using System.Numerics;
using AshenCrypt.WorldForge.Core;

namespace AreArpg.Core
{
    /// <summary>Regional revision 1 keeps the original story floor and joins it to two immutable WorldForge bakes.</summary>
    public sealed partial class BorderlandMaps
    {
        public const ulong RoadHash = 0xE7AC39E87A219974UL, MillHash = 0xB6E438669DB864E7UL;
        public readonly ForgedWorldMap Road, Mill;
        public BorderlandMaps(ForgedWorldMap road, ForgedWorldMap mill)
        {
            if (road?.ContentHash != RoadHash || mill?.ContentHash != MillHash)
                throw new ArgumentException("Regional visit v1 requires the published road and mill maps.");
            Road = road;
            Mill = mill;
            RegionalScope = true;
        }

        public ForgedWorldMap ForAct(int act) => act == 3 ? Road : act == 4 ? Mill : null;
        public static bool IsRegional(ulong hash) => hash == RoadHash || hash == MillHash;
        public static bool InCore(long x, long z) => x >= -27000 && x <= 27000 && z >= -27000 && z <= 27000;
        public bool CanStand(int act, long x, long z)
        {
            if (act == 10) return CanStandAct10(x, z);
            // A checkpoint without the AC23 envelope never carries road or mill positions beyond the old floor.
            if (!RegionalScope) return false;
            var map = ForAct(act);
            return map != null && (InCore(x, z) ? ArenaSimulation.CanStandInHungerRegion(act, x, z) :
                map.CanStand(x, z, ArenaSimulation.PlayerRadiusMm));
        }

        public bool HasSight(int act, long ax, long az, long bx, long bz)
        {
            if (InCore(ax, az) && InCore(bx, bz)) return true;
            var map = ForAct(act);
            return map != null && SegmentedSight(map, CoreFloor, ax, az, bx, bz);
        }

        private static readonly Func<long, long, bool> CoreFloor = InCore;

        /// <summary>The authored floor (core, station) is open; every stretch of the ray beyond it asks the bake.</summary>
        private static bool SegmentedSight(ForgedWorldMap map, Func<long, long, bool> inside, long ax, long az, long bx, long bz)
        {
            long steps = Math.Max(Math.Abs(bx - ax), Math.Abs(bz - az)) / 250 + 1;
            long startX = ax, startZ = az;
            bool outside = !inside(ax, az);
            for (long i = 1; i <= steps; i++)
            {
                long x = ax + (bx - ax) * i / steps, z = az + (bz - az) * i / steps;
                bool nextOutside = !inside(x, z);
                if (outside && !nextOutside && !map.HasSight(startX, startZ, x, z)) return false;
                if (!outside && nextOutside) { startX = x; startZ = z; }
                outside = nextOutside;
            }
            return !outside || map.HasSight(startX, startZ, bx, bz);
        }

        // The landscape mesh samples a 4 m grid. Use its actual triangle diagonal to ground actors between vertices.
        private static long Vertex(ForgedWorldMap map, long x, long z)
        {
            long rim = Math.Min(24000L, Math.Max(0L, Math.Max(Math.Abs(x), Math.Abs(z)) - 28000L));
            return map.HeightMm(x, z) * rim / 24000L;
        }
        public static long HeightMm(ForgedWorldMap map, long x, long z)
        {
            if (InCore(x, z)) return 0;
            const long cell = 4000;
            x = Math.Max(-128000L, Math.Min(128000L, x));
            z = Math.Max(-128000L, Math.Min(128000L, z));
            long x0 = Math.Min(124000L, (x + 128000L) / cell * cell - 128000L);
            long z0 = Math.Min(124000L, (z + 128000L) / cell * cell - 128000L);
            long dx = x - x0, dz = z - z0;
            long h10 = Vertex(map, x0 + cell, z0), h01 = Vertex(map, x0, z0 + cell);
            if (dx + dz <= cell)
                return ((cell - dx - dz) * Vertex(map, x0, z0) + dx * h10 + dz * h01) / cell;
            return ((dx + dz - cell) * Vertex(map, x0 + cell, z0 + cell) + (cell - dx) * h01 + (cell - dz) * h10) / cell;
        }
    }

    public sealed partial class CharacterProgression
    {
        internal bool BorderlandUsed;
        internal Action CaptureBorderland;
        internal string RegionalPose = "-";
        internal const string RegionalPrefix = "AC23|1|E7AC39E87A219974|B6E438669DB864E7|";

        // A first walk onto the road precedes the hunter's checkpoint and any
        // trip onto the regional map. Keep that short-lived pose in the current
        // AC22 slot. Health, loot and the hunter keep their existing owners.
        private const string RoadApproachSection = "road.approach";
        internal Func<string> CaptureRoadApproach;
        internal BigInteger[] RoadApproach;

        // A previous reader can play on and round-trip an unknown optional
        // movement section unchanged. Only a strictly newer Forge tick retires it.
        internal bool ExpiredStreetStep { get; private set; }
        internal bool OnRoadApproach => EntryAct == 3 && !EntryFromNorth && !Road.Started && !BorderlandUsed;
        // A step inside the original story floor must not opt the save into AC23.
        // On the active encounter the hunter still owns position, health, cooldowns
        // and RNG. Only the missing movement samples accompany that exact record.
        private const string StreetStep = "street.step";
        internal bool HasHunterPose => EntryAct == 3 && Road.Started && Road.ResumePlayer;
        private bool OnStreetStep => !BorderlandUsed && CombatVersion >= 2 &&
            (EntryAct == 4 || HasHunterPose || EntryAct == 3 && EntryFromNorth && !Road.Started);

        internal void ClearStreetStep()
        {
            ExpiredStreetStep = false;
            _sections.Remove(RoadApproachSection);
            _sections.Remove(StreetStep);
            CaptureRoadApproach = null;
            RoadApproach = null;
        }

        private void SyncRoadApproach()
        {
            // Preserve the original bytes during canonical readback. The live
            // simulation consumes expired extensions before applying any pose.
            if (ExpiredStreetStep && CaptureRoadApproach == null) return;
            if (!OnRoadApproach && !OnStreetStep)
            {
                ClearStreetStep();
                return;
            }
            _sections.Remove(OnRoadApproach ? StreetStep : RoadApproachSection);
            if (CaptureRoadApproach != null)
            {
                string body = CaptureRoadApproach();
                if (Social.Forge != null)
                    body = Social.Forge.ProcessedTicks.ToString(CultureInfo.InvariantCulture) + ":" + body;
                SetSection(OnRoadApproach ? RoadApproachSection : StreetStep, body);
            }
        }

        internal ulong HunterCheckpointId() => HashText(Road.Token());

        private bool ReadRoadApproach()
        {
            bool first = TryGetSection(RoadApproachSection, out var raw);
            bool street = TryGetSection(StreetStep, out var step);
            if (!first && !street) return true;
            if (first && street || CombatVersion < 2) return false;
            if (street) raw = step;
            if (raw.Length > 277) return false;
            int separator = raw.IndexOf(':');
            if (separator >= 0)
            {
                if (separator == 0 || separator > 20 || Social.Forge == null) return false;
                string prefix = raw.Substring(0, separator);
                if (!ulong.TryParse(prefix, NumberStyles.None, CultureInfo.InvariantCulture, out var savedAt) ||
                    prefix != savedAt.ToString(CultureInfo.InvariantCulture) || savedAt > Social.Forge.ProcessedTicks)
                    return false;
                ExpiredStreetStep = savedAt < Social.Forge.ProcessedTicks;
                raw = raw.Substring(separator + 1);
            }
            if (raw.Length > 256 || !ExpiredStreetStep && (first ? !OnRoadApproach : !OnStreetStep))
                return false;

            // Check both layouts even for expired input. No stale coordinates,
            // RNG, counters or directions are ever installed in the new world.
            var t = street ? JourneyNumbers.Read(raw, 12) : null;
            if (t != null)
            {
                if (t[0] != 3 || t[1] < 0 || t[1] > ulong.MaxValue ||
                    t[10] < 0 || t[10] > int.MaxValue || t[11] < 0 || t[11] > ulong.MaxValue ||
                    !ExpiredStreetStep && (!HasHunterPose || t[11] != HunterCheckpointId())) return false;
                for (int i = 2; i <= 9; i++)
                    if (BigInteger.Abs(t[i]) > (i >= 4 && i <= 7 ? 10000 : 27000)) return false;
                if (!ExpiredStreetStep) RoadApproach = t;
                return true;
            }
            var n = JourneyNumbers.Read(raw, 17);
            if (n == null || (first ? n[0] != 1 : n[0] != 3 && n[0] != 4)) return false;
            int area = first ? 3 : (int)n[0];
            if (!ExpiredStreetStep && (HasHunterPose || EntryAct != area)) return false;
            bool In(int i, BigInteger min, BigInteger max) => n[i] >= min && n[i] <= max;
            bool Stand(int i) => In(i, -27000, 27000) && In(i + 1, -27000, 27000) &&
                ArenaSimulation.CanStandInHungerRegion(area, (long)n[i], (long)n[i + 1]);
            if (!In(1, 0, ulong.MaxValue) || !Stand(2) || !Stand(4) || !In(6, 0, 100) ||
                !In(9, 0, ulong.MaxValue) || !In(10, 0, ulong.MaxValue) || (n[9] | n[10]) == 0) return false;
            foreach (int i in new[] { 7, 8, 15, 16 }) if (!In(i, -10000, 10000)) return false;
            for (int i = 11; i <= 14; i++) if (!In(i, 0, 300)) return false;
            if (!ExpiredStreetStep) RoadApproach = n;
            return true;
        }

        private string WrapBorderland(string inner)
        {
            if (!BorderlandUsed) return inner;
            string body = RegionalPrefix + EncodeJourney(inner) + "|" + RegionalPose;
            string result = body + "|" + HashText(body).ToString("X16", CultureInfo.InvariantCulture);
            if (result.Length > MaxSaveLength) throw new InvalidOperationException("Regional checkpoint exceeds the size bound.");
            return result;
        }

        private static bool TryLoadBorderland(string saved, JourneyMapCatalog maps, out CharacterProgression p)
        {
            p = null;
            if (maps?.Borderland == null || saved.Length > MaxSaveLength || !saved.StartsWith(RegionalPrefix, StringComparison.Ordinal)) return false;
            var fields = saved.Split('|');
            if (fields.Length != 7 || fields[6] != HashText(string.Join("|", fields, 0, 6)).ToString("X16", CultureInfo.InvariantCulture)) return false;
            try
            {
                string inner = DecodeJourney(fields[4]);
                if (!TryLoadJourney(inner, maps, null, out var candidate, maps.Borderland) ||
                    (candidate.EntryAct == NordwechselAct && !candidate.HasNordwechselCheckpoint)) return false;
                bool local = candidate.EntryAct == 3 || candidate.EntryAct == 4;
                if (local && candidate.LoadedHealth != null) return false;
                if (local ? !ArenaSimulation.ValidRegionalPose(fields[5], candidate, maps.Borderland) : fields[5] != "-") return false;
                candidate.BorderlandUsed = true;
                candidate.RegionalPose = fields[5];
                if (candidate.SaveString() != saved) return false;
                p = candidate;
                return true;
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException || e is OverflowException || e is InvalidOperationException) { return false; }
        }
    }

    public sealed partial class ArenaSimulation
    {
        public ForgedWorldMap RegionalMap => _journeyMaps?.Borderland?.ForAct(Progression.EntryAct);

        private string CaptureStreetStep() =>
            Progression.HasHunterPose
                ? JourneyNumbers.Join(3, CurrentTick, PrevPlayerXmm, PrevPlayerZmm,
                    _directionXbp, _directionZbp, FacingXbp, FacingZbp, Progression.Road.Bear.PreviousXmm,
                    Progression.Road.Bear.PreviousZmm, Kills, Progression.HunterCheckpointId())
                : JourneyNumbers.Join(Progression.OnRoadApproach ? 1 : Progression.EntryAct, CurrentTick, PlayerXmm, PlayerZmm, PrevPlayerXmm, PrevPlayerZmm,
                Resource, _directionXbp, _directionZbp, _rng.S0, _rng.S1, Cooldowns[0], Cooldowns[1],
                Cooldowns[2], Cooldowns[3], FacingXbp, FacingZbp);

        private void InitializeBorderlandVisit()
        {
            if (Progression.ExpiredStreetStep) Progression.ClearStreetStep();
            var approach = Progression.RoadApproach;
            if (approach != null && Progression.HasHunterPose)
            {
                CurrentTick = (ulong)approach[1];
                PrevPlayerXmm = (long)approach[2]; PrevPlayerZmm = (long)approach[3];
                _directionXbp = (long)approach[4]; _directionZbp = (long)approach[5];
                FacingXbp = (long)approach[6]; FacingZbp = (long)approach[7];
                Progression.Road.Bear.PreviousXmm = (long)approach[8];
                Progression.Road.Bear.PreviousZmm = (long)approach[9];
                Kills = (int)approach[10];
            }
            else if (approach != null)
            {
                CurrentTick = (ulong)approach[1];
                PlayerXmm = (long)approach[2]; PlayerZmm = (long)approach[3];
                PrevPlayerXmm = (long)approach[4]; PrevPlayerZmm = (long)approach[5];
                Resource = (int)approach[6];
                _directionXbp = (long)approach[7]; _directionZbp = (long)approach[8];
                _rng.Restore((ulong)approach[9], (ulong)approach[10]);
                for (int i = 0; i < 4; i++) Cooldowns[i] = (int)approach[11 + i];
                FacingXbp = (long)approach[15]; FacingZbp = (long)approach[16];
            }
            if (approach != null)
            {
                Progression.CaptureRoadApproach = CaptureStreetStep;
                Progression.RoadApproach = null;
            }
            if (RegionalMap == null) { Progression.RegionalPose = "-"; return; }
            var pose = Progression.RegionalPose;
            if (pose != "-" && pose != "spawn")
            {
                var n = JourneyNumbers.Read(pose, 21);
                if (n != null && n[0] == Progression.EntryAct) RestoreRegionalPose(n);
            }
            Progression.RegionalPose = "-";
            Progression.CaptureBorderland = SaveRegionalPose;
        }

        public void RestartBorderlandPlayer()
        {
            Progression.ClearStreetStep();
            if (!Progression.BorderlandUsed || RegionalMap == null) return;
            Progression.RegionalPose = "spawn";
            Progression.CaptureBorderland = null;
        }

        private bool RequiresRegionalPose => Progression.BorderlandUsed ||
            !BorderlandMaps.InCore(PlayerXmm, PlayerZmm) || !BorderlandMaps.InCore(PrevPlayerXmm, PrevPlayerZmm) ||
            !BorderlandMaps.InCore(Progression.Road.Bear.Xmm, Progression.Road.Bear.Zmm) ||
            CompanionPresent && (!BorderlandMaps.InCore(Progression.Companion.Xmm, Progression.Companion.Zmm) ||
                !BorderlandMaps.InCore(Progression.Companion.PreviousXmm, Progression.Companion.PreviousZmm));

        private void SaveRegionalPose()
        {
            var p = Progression;
            if (!RequiresRegionalPose) return;
            p.BorderlandUsed = true;
            SaveRoadPlayer();
            p.RegionalPose = JourneyNumbers.Join(p.EntryAct, CurrentTick, PlayerXmm, PlayerZmm, PrevPlayerXmm, PrevPlayerZmm,
                PlayerHealth, Resource, _directionXbp, _directionZbp, _rng.S0, _rng.S1, Kills, Cooldowns[0], Cooldowns[1],
                Cooldowns[2], Cooldowns[3], p.Road.Bear.PreviousXmm, p.Road.Bear.PreviousZmm, FacingXbp, FacingZbp);
        }

        internal static bool ValidRegionalPose(string pose, CharacterProgression p, BorderlandMaps maps)
        {
            if (pose == "spawn") return !p.Road.ResumePlayer;
            var n = JourneyNumbers.Read(pose, 21);
            if (n == null || n[0] != p.EntryAct) return false;
            bool In(int i, BigInteger min, BigInteger max) => n[i] >= min && n[i] <= max;
            bool Stand(int act, int i) => In(i, -128000, 128000) && In(i + 1, -128000, 128000) &&
                maps.CanStand(act, (long)n[i], (long)n[i + 1]);
            if (!Stand(p.EntryAct, 2) || !Stand(p.EntryAct, 4) || !Stand(3, 17) || !In(1, 0, ulong.MaxValue) ||
                !In(6, 0, CombatRules.HealthCeiling(p)) || !In(7, 0, 100) || !In(10, 0, ulong.MaxValue) ||
                !In(11, 0, ulong.MaxValue) || (n[10] | n[11]) == 0 || !In(12, 0, int.MaxValue)) return false;
            foreach (int i in new[] { 8, 9, 19, 20 }) if (!In(i, -10000, 10000)) return false;
            for (int i = 13; i <= 16; i++) if (!In(i, 0, 300)) return false;
            if (p.EntryAct == 3 && p.Road.ResumePlayer)
                return p.Road.SavedX == n[2] && p.Road.SavedZ == n[3] && p.Road.SavedHealth == n[6] &&
                    p.Road.SavedResource == n[7] && p.Road.SavedRng0 == n[10] && p.Road.SavedRng1 == n[11];
            return true;
        }

        private void RestoreRegionalPose(BigInteger[] n)
        {
            CurrentTick = (ulong)n[1]; PlayerXmm = (long)n[2]; PlayerZmm = (long)n[3];
            PrevPlayerXmm = (long)n[4]; PrevPlayerZmm = (long)n[5]; PlayerHealth = (int)n[6]; Resource = (int)n[7];
            _directionXbp = (long)n[8]; _directionZbp = (long)n[9]; _rng.Restore((ulong)n[10], (ulong)n[11]);
            Kills = (int)n[12]; for (int i = 0; i < 4; i++) Cooldowns[i] = (int)n[13 + i];
            Progression.Road.Bear.PreviousXmm = (long)n[17]; Progression.Road.Bear.PreviousZmm = (long)n[18];
            FacingXbp = (long)n[19]; FacingZbp = (long)n[20];
        }
    }
}
