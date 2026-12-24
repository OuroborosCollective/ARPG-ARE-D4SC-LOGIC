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
    /// the Hartfell bushes ("ganz oben in der Nähe der Schieferstadt"), the three in between the mining adits. Each
    /// expedition keeps its seed, action sequence and spot uses in the character save; a rest refills the spots.
    /// </summary>
    public sealed partial class ResourceLandExpedition
    {
        public const int GatherSpotsPerKind = 3, GatherActionsPerSpot = 3;
        public const long GatherReachMm = 2000;
        private const int GatherStateSlots = GatherSpotsPerKind * 3;
        private const ulong GatherUsesMask = (1UL << (GatherStateSlots * 2)) - 1UL;
        /// <summary>Spots closer than this to each other are never planned (they would overlap on screen).</summary>
        public const long GatherMinDistanceMm = 12000;

        private struct GatherSpot { public int X, Z; public WildwoodGatherKind Kind; public int Uses; }
        private GatherSpot[] _gatherSpots = Array.Empty<GatherSpot>();
        private ulong _gatherSeed, _gatherActionSequence;
        private bool _hasGatherSeed;

        public bool HasGatherSeed { get { return _hasGatherSeed; } }

        /// <summary>A session seed from the runtime, fixed for the expedition and persisted with every gather action.</summary>
        public void SetGatherSeed(ulong seed, bool preserveUses = false)
        {
            _gatherSeed = seed;
            _gatherActionSequence = 0;
            _hasGatherSeed = true;
            if (!preserveUses)
                for (int i = 0; i < _gatherSpots.Length; i++) _gatherSpots[i].Uses = 0;
            PersistGatherState();
        }

        /// <summary>The reproducible roll of one action; the saved action sequence distinguishes actions across spots and resumes.</summary>
        internal static ulong GatherSeed(ulong worldSeed, ulong actionSequence, int index, int use) =>
            worldSeed ^ (ulong)(index + 1) * 0xBF58476D1CE4E5B9UL ^ (ulong)(use + 1) * 0x9E3779B97F4A7C15UL ^
            actionSequence * 0xD6E8FEB86659FD93UL;

        // Retained for the original step-3 deterministic-roll tests and old call sites.
        internal static ulong GatherSeed(ulong worldSeed, int index, int use) => GatherSeed(worldSeed, 0, index, use);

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
        /// centred on the entrance), sorted by ground height; the three highest spaced candidates are reserved for Hartfell
        /// bushes first (review #863), the rest fills from the bottom; the lowest third becomes trees, the middle adits.
        /// Spots keep <see cref="GatherMinDistanceMm"/> from each other; a candidate that crowds a chosen one is
        /// skipped. Deterministic for the same ground. Fewer spots when the ground allows fewer.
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
            // Review #863: reserve the highest spaced candidates for Hartfell first; filling from the bottom afterwards can
            // never drop the top bushes, and the lowest candidates still become the trees.
            var chosen = new List<(int X, int Z, long Height)>();
            for (int n = candidates.Count - 1; n >= 0 && chosen.Count < GatherSpotsPerKind; n--)
                if (!GatherSpotCrowded(candidates[n], chosen)) chosen.Add(candidates[n]);
            foreach (var c in candidates)
            {
                if (chosen.Count == wanted) break;
                if (!chosen.Contains(c) && !GatherSpotCrowded(c, chosen)) chosen.Add(c);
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

        private static bool GatherSpotCrowded((int X, int Z, long Height) c, List<(int X, int Z, long Height)> chosen)
        {
            foreach (var o in chosen)
            {
                long ddx = c.X - o.X, ddz = c.Z - o.Z;
                if (ddx * ddx + ddz * ddz < GatherMinDistanceMm * GatherMinDistanceMm) return true;
            }
            return false;
        }

        /// <summary>Plans the deterministic spots and reapplies saved uses when resuming the same expedition.</summary>
        private void PlanGathering(bool resuming)
        {
            var plan = PlanGatherSpots((x, z) => ValidPosition(x, z, false), GroundAt, _spawnX, _spawnZ);
            _gatherSpots = new GatherSpot[plan.Length];
            for (int i = 0; i < plan.Length; i++) _gatherSpots[i] = new GatherSpot { X = plan[i].X, Z = plan[i].Z, Kind = plan[i].Kind };
            _gatherSeed = 0;
            _gatherActionSequence = 0;
            _hasGatherSeed = false;
            if (!resuming || _village == null || !_village.Progression.TryGetGatherState(out ulong seed, out ulong actions,
                out int[] uses, out bool legacy)) return;
            for (int i = 0; i < _gatherSpots.Length && i < uses.Length; i++)
            {
                var spot = _gatherSpots[i];
                spot.Uses = uses[i];
                _gatherSpots[i] = spot;
            }
            _gatherSeed = seed;
            _gatherActionSequence = actions;
            _hasGatherSeed = !legacy;
        }

        private void PersistGatherState()
        {
            if (_village == null || !_hasGatherSeed) return;
            var uses = new int[GatherStateSlots];
            for (int i = 0; i < _gatherSpots.Length && i < uses.Length; i++) uses[i] = _gatherSpots[i].Uses;
            _village.Progression.WriteGatherState(_gatherSeed, _gatherActionSequence, uses);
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

        /// <summary>One gathering action at the spot: reproducible yields through the crafting rules; false out of reach,
        /// when the spot is used up, or before the expedition's seed has been initialized.</summary>
        public bool TryGatherSpot(int index, out int[] yields)
        {
            yields = Array.Empty<int>();
            if (_village == null || !_hasGatherSeed || !GatherSpotAvailable(index) || NearGatherSpot != index) return false;
            var spot = _gatherSpots[index];
            ulong seed = GatherSeed(_gatherSeed, _gatherActionSequence, index, spot.Uses);
            spot.Uses++;
            _gatherSpots[index] = spot;
            unchecked { _gatherActionSequence++; }
            // A legal action consumes one use even when every material is saturated or the roll finds nothing.
            // Returning true makes the existing runtime save that changed use/sequence state.
            _village.Progression.Crafting.GatherAt(GatherSkill(spot.Kind), seed, out yields);
            PersistGatherState();
            return true;
        }

        /// <summary>A rest point: every spot comes back and the updated use mask is saved with its seed/sequence.</summary>
        public void RefillGatherSpots()
        {
            if (_village == null) return;
            for (int i = 0; i < _gatherSpots.Length; i++) _gatherSpots[i].Uses = 0;
            PersistGatherState();
        }

        internal static string GatherStateToken(ulong seed, ulong actions, int[] uses)
        {
            if (uses == null || uses.Length != GatherStateSlots) throw new ArgumentException("Gather state needs nine spot uses.", nameof(uses));
            ulong mask = 0;
            for (int i = 0; i < uses.Length; i++)
            {
                if (uses[i] < 0 || uses[i] > GatherActionsPerSpot) throw new ArgumentOutOfRangeException(nameof(uses));
                mask |= (ulong)uses[i] << (i * 2);
            }
            var c = CultureInfo.InvariantCulture;
            return "2," + seed.ToString("X16", c) + "," + actions.ToString(c) + "," + mask.ToString(c);
        }

        internal static bool TryReadGatherStateToken(string token, out ulong seed, out ulong actions, out int[] uses, out bool legacy)
        {
            seed = actions = 0;
            uses = Array.Empty<int>();
            legacy = false;
            if (string.IsNullOrEmpty(token) || token.Length > 64) return false;
            string[] fields = token.Split(',');
            ulong mask;
            var c = CultureInfo.InvariantCulture;
            if (fields.Length == 2 && fields[0] == "1" && CanonicalGatherNumber(fields[1], GatherUsesMask, out mask))
            {
                uses = DecodeGatherUses(mask);
                legacy = true;
                return true;
            }
            if (fields.Length != 4 || fields[0] != "2" || fields[1].Length != 16 ||
                !ulong.TryParse(fields[1], NumberStyles.AllowHexSpecifier, c, out seed) || seed.ToString("X16", c) != fields[1] ||
                !CanonicalGatherNumber(fields[2], ulong.MaxValue, out actions) ||
                !CanonicalGatherNumber(fields[3], GatherUsesMask, out mask)) return false;
            uses = DecodeGatherUses(mask);
            return GatherStateToken(seed, actions, uses) == token;
        }

        private static bool CanonicalGatherNumber(string text, ulong max, out ulong value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text) || text.Length > 20 || (text.Length > 1 && text[0] == '0')) return false;
            foreach (char c in text) if (c < '0' || c > '9') return false;
            return ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= max;
        }

        private static int[] DecodeGatherUses(ulong mask)
        {
            var uses = new int[GatherStateSlots];
            for (int i = 0; i < uses.Length; i++) uses[i] = (int)((mask >> (i * 2)) & 3UL);
            return uses;
        }
    }

    public sealed partial class CharacterProgression
    {
        internal const string WildwoodGatheringSection = "wildwood-gathering.v1";

        internal void WriteGatherState(ulong seed, ulong actions, int[] uses) =>
            SetSection(WildwoodGatheringSection, ResourceLandExpedition.GatherStateToken(seed, actions, uses));

        internal bool TryGetGatherState(out ulong seed, out ulong actions, out int[] uses, out bool legacy)
        {
            if (_sections.TryGetValue(WildwoodGatheringSection, out string token))
                return ResourceLandExpedition.TryReadGatherStateToken(token, out seed, out actions, out uses, out legacy);
            seed = actions = 0;
            uses = Array.Empty<int>();
            legacy = false;
            return false;
        }

        internal void ResetWildwoodGatherUsesAtRest()
        {
            if (!TryGetGatherState(out ulong seed, out ulong actions, out _, out bool legacy)) return;
            if (legacy) _sections.Remove(WildwoodGatheringSection);
            else WriteGatherState(seed, actions, new int[ResourceLandExpedition.GatherSpotsPerKind * 3]);
        }
    }

    public sealed partial class ArenaSimulation
    {
        /// <summary>The rest point of #277 also brings the Wildwood's gathering spots back.</summary>
        internal int RefillFlaskAndGatherSpots()
        {
            int filled = Progression.Crafting.RefillFlaskAtRest();
            if (ActiveResourceLand != null) ActiveResourceLand.RefillGatherSpots();
            else Progression.ResetWildwoodGatherUsesAtRest();
            return filled;
        }
    }
}
