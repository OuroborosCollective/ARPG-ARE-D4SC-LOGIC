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

        private void InitializeBorderlandVisit()
        {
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
