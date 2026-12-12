using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AshenCrypt.WorldForge.Core;

namespace AreArpg.Core
{
    /// <summary>
    /// Immergrün (owner order of 9 December 2026): the city at the end of the long road. Its ground is a baked World Forge
    /// map of half-metre cells, cut from the purchased city scene and therefore private (never in the repository); the
    /// game accepts only the published bake (<see cref="PublishedMapHash"/>). Every walkable map cell is a floor cell here,
    /// so collision, sight and the restart point follow the same rules as on every journey floor.
    /// </summary>
    public sealed class ImmergruenLayout : JourneyGeometry
    {
        /// <summary>Content hash of the published private bake; 0 while no bake is published.</summary>
        public const ulong PublishedMapHash = 0x9B91BE3A456C1BC5UL;   // v2 (2026-12-10): lower town rebuilt from Glimvale, houses on their own ground
        /// <summary>Resources name under ARE/JourneyMaps.</summary>
        public const string MapAsset = "Immergruen";
        /// <summary>Anchors the published bake carries: the arrival from the long road, the castle gate, the market, the great hall and the throne.</summary>
        public static readonly string[] Anchors = { "arrival", "gate", "market", "hall", "throne" };
        private static readonly object CacheLock = new object();
        private static readonly List<ImmergruenLayout> Cache = new List<ImmergruenLayout>();

        public ForgedWorldMap Map { get; }
        /// <summary>The castle gate (anchor "gate"), where the map has one: in the city it leads into the castle.</summary>
        public bool HasGate { get; }
        public long GateX { get; }
        public long GateZ { get; }

        public static bool IsPublished(ForgedWorldMap map) => map != null && PublishedMapHash != 0 && map.ContentHash == PublishedMapHash;

        /// <summary>The layout of a map, built once: travel and loading read the same city many times.</summary>
        public static ImmergruenLayout For(ForgedWorldMap map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            lock (CacheLock)
            {
                foreach (var known in Cache) if (ReferenceEquals(known.Map, map)) return known;
                var layout = new ImmergruenLayout(map);
                if (Cache.Count >= 4) Cache.RemoveAt(0);
                Cache.Add(layout);
                return layout;
            }
        }

        private ImmergruenLayout(ForgedWorldMap map) : base(Checked(map).CellsX, map.SpacingMm, map.OriginXmm + map.SpacingMm / 2)
        {
            Map = map;
            for (int z = 0; z < Size; z++) for (int x = 0; x < Size; x++) Cells[x, z] = map.IsWalkableCell(x, z);
            var arrival = map.FindPoi("arrival");
            ReturnX = ForwardX = arrival.Xmm; ReturnZ = ForwardZ = arrival.Zmm;
            if (!CanStand(ReturnX, ReturnZ)) throw new ArgumentException("Immergrün arrival is blocked");
            foreach (string id in Anchors)
            {
                var poi = map.FindPoi(id);
                if (poi != null && !CanStand(poi.Xmm, poi.Zmm)) throw new ArgumentException("Blocked Immergrün anchor: " + id);
                if (poi != null && id == "gate") { HasGate = true; GateX = poi.Xmm; GateZ = poi.Zmm; }
            }
        }

        private static ForgedWorldMap Checked(ForgedWorldMap map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (map.CellsX != map.CellsZ || map.CellsX < 8 || map.CellsX > 2048 || map.OriginXmm != map.OriginZmm ||
                map.SpacingMm < 250 || map.SpacingMm % 2 != 0 || map.FindPoi("arrival") == null)
                throw new ArgumentException("Unsupported Immergrün map");
            return map;
        }

        public override long HeightMm(long x, long z) => Map.HeightMm(x, z);

        /// <summary>
        /// The bake blocks every half-metre cell that a wall, railing or prop touches, so obstacles are already widened by
        /// up to a cell. Checking the full body radius on top would shut the keep's narrow diagonal stairs and doorways.
        /// </summary>
        public const long BodyRadiusMm = 300;
        protected override long StandRadiusMm => BodyRadiusMm;
    }

    public sealed partial class JourneyState
    {
        /// <summary>The city floor once the hero has entered Immergrün; it stays after he leaves.</summary>
        public JourneyFloor City { get; private set; }
        /// <summary>True while the hero is in Immergrün. The route (location 1) stays the base he returns to.</summary>
        public bool InCity { get; private set; }
        public ulong CityMapHash { get; private set; }
        public ulong CitySeed { get; private set; }
        // A section written over another bake (or read without the map), kept as written until the load has passed its
        // byte-identity check; ResumeCity then settles it.
        private string _staleCity;
        private bool _staleInCity;
        private ulong _staleSeed;

        internal void EnterCity(ForgedWorldMap map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (City == null || CityMapHash != map.ContentHash)
            {
                if (City == null) CitySeed = new DeterministicRng(RouteSeed ^ 0x494D4D45524755UL).Next64();
                CityMapHash = map.ContentHash; City = new JourneyFloor(ImmergruenLayout.For(map));
            }
            _staleCity = null; InCity = true;
        }

        internal void LeaveCity() { InCity = false; InCastle = false; }

        /// <summary>"1,in,mapHash,seed;floor": the section value, or null before the first visit.</summary>
        internal string CityToken() => _staleCity ?? (City == null ? null :
            JourneyNumbers.Join(1, InCity ? 1 : 0, CityMapHash, CitySeed) + ";" + City.Token());

        internal bool ReadCity(string token, CharacterProgression p)
        {
            if (!Active || string.IsNullOrEmpty(token) || token.Length > 1 << 20) return false;
            int cut = token.IndexOf(';');
            if (cut <= 0) return false;
            var n = JourneyNumbers.Read(token.Substring(0, cut), 4);
            if (n == null || n[0] != 1 || n[1] < 0 || n[1] > 1 || n[2] < 0 || n[2] > ulong.MaxValue || n[3] < 0 || n[3] > ulong.MaxValue) return false;
            bool inCity = n[1] == 1;
            // The hero enters from the road and returns to it: the base checkpoint is the route.
            if (inCity && (Location != 1 || p.EntryAct != 10)) return false;
            var map = Maps?.City;
            if (map == null || map.ContentHash != (ulong)n[2])
            {
                _staleCity = token; _staleInCity = inCity; _staleSeed = (ulong)n[3];
                return true;
            }
            var floor = new JourneyFloor(ImmergruenLayout.For(map));
            var ordinals = new HashSet<BigInteger>(p.Items.Select(i => i.KillOrdinal));
            foreach (var loot in p.Woodland.Loot.Concat(Enumerable.Range(1, p.Dungeon.FloorCount).SelectMany(d => p.Dungeon.Floor(d).Loot))
                .Concat(Route.Loot).Concat(_caves.SelectMany(f => f.Loot)))
                if (loot.Item != null) ordinals.Add(loot.Item.KillOrdinal);
            if (!floor.Read(token.Substring(cut + 1), CombatRules.HealthCeiling(p), (ulong)n[3], 0, p, ordinals)) return false;
            // A city the hero has left was visited; one he stands in is visited or waits for his arrival.
            if (!inCity && !floor.Visited) return false;
            City = floor; InCity = inCity; CityMapHash = (ulong)n[2]; CitySeed = (ulong)n[3];
            return true;
        }

        /// <summary>
        /// After a load that passed as written: a city saved over another bake is laid anew on the current one and the hero
        /// wakes at its arrival; without the map he wakes where the route checkpoint holds him, at the road's end.
        /// </summary>
        internal void ResumeCity()
        {
            if (_staleCity == null) return;
            var map = Maps?.City;
            bool inCity = _staleInCity; ulong seed = _staleSeed;
            _staleCity = null; City = null; InCity = false;
            if (map == null || !inCity) return;
            CitySeed = seed; CityMapHash = map.ContentHash; City = new JourneyFloor(ImmergruenLayout.For(map)); InCity = true;
        }
    }

    public sealed partial class CharacterProgression
    {
        internal const string ImmergruenSectionName = "immergruen.v1";

        private void SyncImmergruenSection()
        {
            // The base save captures the running journey floor while it is written; this section is written before it.
            JourneyCapture?.Invoke();
            string token = Journey.CityToken();
            if (token != null) SetSection(ImmergruenSectionName, token);
            else _sections.Remove(ImmergruenSectionName);
        }

        private bool RestoreImmergruenSection() =>
            !_sections.TryGetValue(ImmergruenSectionName, out string token) || Journey.ReadCity(token, this);
    }

    public sealed partial class ArenaSimulation
    {
        /// <summary>In the city at the end of the long road.</summary>
        public bool InImmergruen => InJourney && Progression.Journey.InCity;
        /// <summary>The long road needs the published city map (and, in the game, its art).</summary>
        private bool LongRoadOpen => _journeyMaps?.City != null;
        /// <summary>The route's onward anchor leads to Immergrün: its sign says so.</summary>
        public bool LongRoadToImmergruen => LongRoadOpen;
    }
}
