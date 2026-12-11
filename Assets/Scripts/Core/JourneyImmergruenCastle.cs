using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AshenCrypt.WorldForge.Core;

namespace AreArpg.Core
{
    /// <summary>
    /// The castle of Immergrün as a place of its own (owner decision of 10 December 2026): the city shows the castle's
    /// outer walls only. Walking in at the castle gate (the city map's anchor "gate") leads into the castle, a journey floor
    /// over its own baked half-metre map (same layout class as the city); its arrival leads back to the gate. The castle
    /// lies inside the city: the hero is in the castle only while he is in the city.
    /// </summary>
    public static class ImmergruenCastle
    {
        /// <summary>Content hash of the published private bake (the throne hall built from the Duskbane kit, 11 December 2026); 0 would mean no bake is published.</summary>
        public const ulong PublishedMapHash = 0x5A32A8535B569366UL;
        /// <summary>Resources name under ARE/JourneyMaps.</summary>
        public const string MapAsset = "ImmergruenBurg";
        public static bool IsPublished(ForgedWorldMap map) => map != null && PublishedMapHash != 0 && map.ContentHash == PublishedMapHash;
    }

    public sealed partial class JourneyState
    {
        /// <summary>The castle floor once the hero has entered it; it stays after he leaves.</summary>
        public JourneyFloor Castle { get; private set; }
        /// <summary>True while the hero is inside the castle (always within the city).</summary>
        public bool InCastle { get; private set; }
        public ulong CastleMapHash { get; private set; }
        public ulong CastleSeed { get; private set; }
        // A section written over another bake (or read without the map), kept as written until the load has passed its
        // byte-identity check; ResumeCastle then settles it.
        private string _staleCastle;
        private bool _staleInCastle;
        private ulong _staleCastleSeed;

        internal void EnterCastle(ForgedWorldMap map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (!InCity) throw new InvalidOperationException("The castle is entered from the city");
            if (Castle == null || CastleMapHash != map.ContentHash)
            {
                if (Castle == null) CastleSeed = new DeterministicRng(RouteSeed ^ 0x494D4D42555247UL).Next64();
                CastleMapHash = map.ContentHash; Castle = new JourneyFloor(ImmergruenLayout.For(map));
            }
            _staleCastle = null; InCastle = true;
        }

        internal void LeaveCastle() { InCastle = false; }

        /// <summary>"1,in,mapHash,seed;floor": the section value, or null before the first visit.</summary>
        internal string CastleToken() => _staleCastle ?? (Castle == null ? null :
            JourneyNumbers.Join(1, InCastle ? 1 : 0, CastleMapHash, CastleSeed) + ";" + Castle.Token());

        internal bool ReadCastle(string token, CharacterProgression p)
        {
            if (!Active || string.IsNullOrEmpty(token) || token.Length > 1 << 20) return false;
            int cut = token.IndexOf(';');
            if (cut <= 0) return false;
            var n = JourneyNumbers.Read(token.Substring(0, cut), 4);
            if (n == null || n[0] != 1 || n[1] < 0 || n[1] > 1 || n[2] < 0 || n[2] > ulong.MaxValue || n[3] < 0 || n[3] > ulong.MaxValue) return false;
            bool inCastle = n[1] == 1;
            // The castle stands in the city: inside it the hero is in the city (also in one that waits to be laid anew).
            if (inCastle && !InCity && !(_staleCity != null && _staleInCity)) return false;
            var map = Maps?.Castle;
            if (map == null || map.ContentHash != (ulong)n[2])
            {
                _staleCastle = token; _staleInCastle = inCastle; _staleCastleSeed = (ulong)n[3];
                return true;
            }
            var floor = new JourneyFloor(ImmergruenLayout.For(map));
            var ordinals = new HashSet<BigInteger>(p.Items.Select(i => i.KillOrdinal));
            foreach (var loot in p.Woodland.Loot.Concat(Enumerable.Range(1, p.Dungeon.FloorCount).SelectMany(d => p.Dungeon.Floor(d).Loot))
                .Concat(Route.Loot).Concat(_caves.SelectMany(f => f.Loot)).Concat(City != null ? City.Loot : Route.Loot.Take(0)))
                if (loot.Item != null) ordinals.Add(loot.Item.KillOrdinal);
            if (!floor.Read(token.Substring(cut + 1), CombatRules.HealthCeiling(p), (ulong)n[3], 0, p, ordinals)) return false;
            // A castle the hero has left was visited; one he stands in is visited or waits for his arrival.
            if (!inCastle && !floor.Visited) return false;
            Castle = floor; InCastle = inCastle; CastleMapHash = (ulong)n[2]; CastleSeed = (ulong)n[3];
            return true;
        }

        /// <summary>
        /// After a load that passed as written (and after the city has been settled): a castle saved over another bake is
        /// laid anew on the current one and the hero wakes at its arrival; without the castle map, or without the city
        /// around it, he wakes in the streets where the city floor holds him.
        /// </summary>
        internal void ResumeCastle()
        {
            if (_staleCastle == null) { if (!InCity) InCastle = false; return; }
            var map = Maps?.Castle;
            bool inCastle = _staleInCastle; ulong seed = _staleCastleSeed;
            _staleCastle = null; Castle = null; InCastle = false;
            if (map == null || !inCastle || !InCity) return;
            CastleSeed = seed; CastleMapHash = map.ContentHash; Castle = new JourneyFloor(ImmergruenLayout.For(map)); InCastle = true;
        }
    }

    public sealed partial class CharacterProgression
    {
        internal const string ImmergruenCastleSectionName = "immergruen-castle.v1";

        private void SyncImmergruenCastleSection()
        {
            // The base save captures the running journey floor while it is written; this section is written before it.
            JourneyCapture?.Invoke();
            string token = Journey.CastleToken();
            if (token != null) SetSection(ImmergruenCastleSectionName, token);
            else _sections.Remove(ImmergruenCastleSectionName);
        }

        private bool RestoreImmergruenCastleSection() =>
            !_sections.TryGetValue(ImmergruenCastleSectionName, out string token) || Journey.ReadCastle(token, this);
    }

    public sealed partial class ArenaSimulation
    {
        /// <summary>Inside the castle of Immergrün (which lies in the city: <see cref="InImmergruen"/> stays true).</summary>
        public bool InImmergruenCastle => InJourney && Progression.Journey.InCastle;
    }
}
