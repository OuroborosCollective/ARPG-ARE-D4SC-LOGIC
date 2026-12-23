using System;
using System.Collections.Generic;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>#277 step 3: what a Wildwood gathering spot yields.</summary>
    public enum WildwoodGatherKind { Wood = 0, Ore = 1, Hartfell = 2 }

    /// <summary>
    /// #277 step 3, the hero gathers himself (owner decision 2026-12-09: the Resource Land holds trees, adits and
    /// Hartfell bushes on the slate-town side). Nine spots are planned once from the Core height grid of the loaded
    /// Wildwood: the three lowest walkable candidates near the entrance are the woodcutting trees, the three highest
    /// the Hartfell bushes ("ganz oben in der Nähe der Schieferstadt"), the three in between the mining adits. Every
    /// spot allows three actions and comes back at a rest point, like the normal foes. Uses are saved as a bit mask
    /// in their own section, written only while some spot is used up.
    /// </summary>
    public sealed partial class ResourceLandExpedition
    {
        public const int GatherSpotsPerKind = 3, GatherActionsPerSpot = 3;
        public const long GatherReachMm = 2000;
        /// <summary>Spots closer than this to each other are never planned (they would overlap on screen).</summary>
        public const long GatherMinDistanceMm = 12000;

        private struct GatherSpot { public int X, Z; public WildwoodGatherKind Kind; public int Uses; }
        private GatherSpot[] _gatherSpots = Array.Empty<GatherSpot>();

        public int GatherSpotCount { get { return _gatherSpots.Length; } }
        public int GatherSpotX(int index) { return _gatherSpots[index].X; }
        public int GatherSpotZ(int index) { return _gatherSpots[index].Z; }
        public WildwoodGatherKind GatherSpotKind(int index) { return _gatherSpots[index].Kind; }
        public int GatherSpotUses(int index) { return _gatherSpots[index].Uses; }
        public bool GatherSpotAvailable(int index) { return index >= 0 && index < _gatherSpots.Length && _gatherSpots[index].Uses < GatherActionsPerSpot; }
        public long GatherSpotHeight(int index) { return GroundAt(_gatherSpots[index].X, _gatherSpots[index].Z); }

        public static CraftSkill GatherSkill(WildwoodGatherKind kind)
        {
            switch (kind) { case WildwoodGatherKind.Ore: return CraftSkill.Mining; case WildwoodGatherKind.Hartfell: return CraftSkill.Herbalism; default: return CraftSkill.Woodcutting; }
        }

        /// <summary>Neutral label of the action; the runtime translates it.</summary>
        public static string GatherLabel(WildwoodGatherKind kind)
        {
            switch (kind) { case WildwoodGatherKind.Ore: return "Bergbau"; case WildwoodGatherKind.Hartfell: return "Hartfell pflücken"; default: return "Holzfällen"; }
        }

        /// <summary>Exhausted label of a spot; it comes back at a rest point.</summary>
        public const string GatherSpentLabel = "hier ist alles abgeerntet – an der Glockenlaterne rasten";

        /// <summary>The eight compass directions and five distances (metres) every plan starts from.</summary>
        private static readonly (int X, int Z)[] Directions = {
            (0, 10000), (7071, 7071), (10000, 0), (7071, -7071), (0, -10000), (-7071, -7071), (-10000, 0), (-7071, 7071)
        };
        private static readonly int[] Distances = { 24, 36, 52, 68, 84 };

        /// <summary>
        /// The plan without a layout, so a test can feed a fake ground: every walkable candidate (direction × distance,
        /// centred on the entrance), sorted by ground height; the three lowest become trees, the three highest Hartfell
        /// bushes, the middle three adits. Spots keep <see cref="GatherMinDistanceMm"/> from each other; a candidate that
        /// crowds a chosen one is skipped. Deterministic for the same ground. Fewer spots when the ground allows fewer.
        /// </summary>
        internal static (int X, int Z, WildwoodGatherKind Kind)[] PlanGatherSpots(Func<long, long, bool> canStand,
            Func<long, long, long> height, int spawnX, int spawnZ)
        {
            var candidates = new List<(int X, int Z, long Height)>();
            foreach (var (dx, dz) in Directions)
                foreach (int metres in Distances)
                {
                    long x = spawnX + dx * metres / 10, z = spawnZ + dz * metres / 10; // dx/dz are 1/10000 units of a metre
                    if (canStand(x, z)) candidates.Add(((int)x, (int)z, height(x, z)));
                }
            candidates.Sort((a, b) => a.Height != b.Height ? a.Height.CompareTo(b.Height) : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z));
            int wanted = GatherSpotsPerKind * 3;
            var chosen = new List<(int X, int Z, long Height)>();
            foreach (var c in candidates)
            {
                bool crowded = false;
                foreach (var o in chosen)
                {
                    long ddx = c.X - o.X, ddz = c.Z - o.Z;
                    if (ddx * ddx + ddz * ddz < GatherMinDistanceMm * GatherMinDistanceMm) { crowded = true; break; }
                }
                if (!crowded) chosen.Add(c);
                if (chosen.Count == wanted) break;
            }
            chosen.Sort((a, b) => a.Height != b.Height ? a.Height.CompareTo(b.Height) : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z));
            var plan = new (int X, int Z, WildwoodGatherKind Kind)[chosen.Count];
            for (int i = 0; i < chosen.Count; i++)
            {
                // Lowest third: trees, highest third: Hartfell, the rest: adits. The split keeps the owner's "Hartfell ganz oben".
                WildwoodGatherKind kind = chosen.Count == 3 ? (WildwoodGatherKind)Math.Min(i, 2) : i < 3 ? WildwoodGatherKind.Wood :
                    i >= chosen.Count - 3 ? WildwoodGatherKind.Hartfell : WildwoodGatherKind.Ore;
                plan[i] = (chosen[i].X, chosen[i].Z, kind);
            }
            return plan;
        }

        /// <summary>Plans the spots for the loaded Wildwood (called once in TryBind) and reads the saved uses.</summary>
        private void PlanGathering()
        {
            var plan = PlanGatherSpots((x, z) => ValidPosition(x, z, false), GroundAt, _spawnX, _spawnZ);
            _gatherSpots = new GatherSpot[plan.Length];
            for (int i = 0; i < plan.Length; i++) _gatherSpots[i] = new GatherSpot { X = plan[i].X, Z = plan[i].Z, Kind = plan[i].Kind };
            string token;
            if (_village != null && _village.Progression.TryGetSection(CharacterProgression.WildwoodGatheringSection, out token)) TryReadGatherUses(token);
        }

        /// <summary>The nearest spot in reach of the standing hero, or -1 (none under the mansion roof).</summary>
        public int NearGatherSpot
        {
            get
            {
                if (InMansion) return -1;
                for (int i = 0; i < _gatherSpots.Length; i++)
                    if (Within(Xmm, Zmm, _gatherSpots[i].X, _gatherSpots[i].Z, GatherReachMm)) return i;
                return -1;
            }
        }

        /// <summary>One gathering action at the spot: reproducible yields through the crafting rules; false out of reach
        /// or when the spot is used up. The uses are written to the save's own section at once.</summary>
        public bool TryGatherSpot(int index, out int[] yields)
        {
            yields = Array.Empty<int>();
            if (_village == null || !GatherSpotAvailable(index) || NearGatherSpot != index) return false;
            var spot = _gatherSpots[index];
            ulong seed = (ulong)(index + 1) * 0xBF58476D1CE4E5B9UL ^ (ulong)(spot.Uses + 1) * 0x9E3779B97F4A7C15UL;
            spot.Uses++;
            _gatherSpots[index] = spot;
            _village.Progression.WriteGatherUses(GatherUsesToken);
            return _village.Progression.Crafting.GatherAt(GatherSkill(spot.Kind), seed, out yields);
        }

        /// <summary>A rest point: every spot comes back, like the normal foes of the land.</summary>
        public void RefillGatherSpots()
        {
            if (_gatherSpots.Length == 0) return;
            for (int i = 0; i < _gatherSpots.Length; i++) _gatherSpots[i].Uses = 0;
            if (_village != null) _village.Progression.WriteGatherUses(GatherUsesToken);
        }

        /// <summary>"1,&lt;mask&gt;": two bits per spot, nothing once every spot is fresh.</summary>
        internal string GatherUsesToken
        {
            get
            {
                long mask = 0; bool any = false;
                for (int i = 0; i < _gatherSpots.Length; i++)
                {
                    mask |= (long)Math.Min(GatherActionsPerSpot, _gatherSpots[i].Uses) << (2 * i);
                    any |= _gatherSpots[i].Uses > 0;
                }
                return any ? "1," + mask.ToString(CultureInfo.InvariantCulture) : null;
            }
        }

        private bool TryReadGatherUses(string token)
        {
            string[] f = token.Split(',');
            if (f.Length != 2 || f[0] != "1" || f[1].Length == 0 || f[1].Length > 1 && f[1][0] == '0') return false;
            long mask;
            if (!long.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out mask)) return false;
            for (int i = 0; i < _gatherSpots.Length; i++) _gatherSpots[i].Uses = (int)(mask >> (2 * i) & 3);
            return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        internal const string WildwoodGatheringSection = "wildwood-gathering.v1";

        /// <summary>Written by the expedition after every action and rest; null removes the section (all spots fresh).</summary>
        internal void WriteGatherUses(string token)
        {
            if (token == null) _sections.Remove(WildwoodGatheringSection);
            else SetSection(WildwoodGatheringSection, token);
        }
    }

    public sealed partial class ArenaSimulation
    {
        /// <summary>The rest point of #277 also brings the Wildwood's gathering spots back.</summary>
        internal int RefillFlaskAndGatherSpots()
        {
            int filled = Progression.Crafting.RefillFlaskAtRest();
            ActiveResourceLand?.RefillGatherSpots();
            return filled;
        }
    }
}
