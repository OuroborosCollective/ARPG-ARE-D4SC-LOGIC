using System;
using System.Collections.Generic;
using System.Globalization;
using AshenCrypt.WorldForge.Core;

namespace AreArpg.Core
{
    /// <summary>Teilräume des Rotwellen-Fjords. Sie stammen aus den Zonenankern der gebackenen Karte.</summary>
    public enum FjordPlace { None, HarbourRoad, Village, CastleRoad, Bailey, Hall }

    /// <summary>
    /// Rotwellen-Fjord mit der Klippenburg (Akt 10): eine unveränderliche WorldForge-Karte westlich der
    /// Aschenzoll-Station. Die Station bleibt der bisherige Core-Boden (|x| ≤ 14 m, z -20..20 m); jede Stelle westlich
    /// davon gilt nur, wo die Karte sie trägt. Ohne die Karte bleibt Akt 10 genau die alte Station.
    /// </summary>
    public sealed partial class BorderlandMaps
    {
        public const ulong FjordHash = 0xAB9A36FB6A9605D6UL;
        /// <summary>Resources-Name unter ARE/RegionalMaps.</summary>
        public const string FjordAsset = "fjord.rotwellen.v1";
        /// <summary>Westkante der Station: ab hier (x &lt; -14 m) entscheidet die Fjordkarte.</summary>
        public const long FjordEdgeXmm = -14000;
        /// <summary>Größte gespeicherte Koordinate im Fjord (die Karte reicht bis z 138 m).</summary>
        public const long FjordSaveBoundMm = 140000;

        public readonly ForgedWorldMap Fjord;
        /// <summary>False for a scope built only to read a fjord checkpoint without the AC23 envelope.</summary>
        internal readonly bool RegionalScope;
        /// <summary>True only while a checkpoint with a valid fjord section is read; then act-10 positions may lie in the bake.</summary>
        internal readonly bool FjordSaveScope;
        private readonly Zone[] _zones = Array.Empty<Zone>();
        private static readonly Func<long, long, bool> StationFloor = InStation;

        private readonly struct Zone
        {
            public readonly FjordPlace Place;
            public readonly long West, East, South, North;
            public Zone(FjordPlace place, long west, long east, long south, long north)
            { Place = place; West = west; East = east; South = south; North = north; }
            public bool Covers(long x, long z) => x >= West && x <= East && z >= South && z <= North;
        }

        public BorderlandMaps(ForgedWorldMap road, ForgedWorldMap mill, ForgedWorldMap fjord) : this(road, mill)
        {
            if (fjord == null) return;
            if (fjord.ContentHash != FjordHash) throw new ArgumentException("Act 10 requires the published Rotwellen fjord map.");
            Fjord = fjord;
            _zones = ReadZones(fjord);
        }

        private BorderlandMaps(BorderlandMaps source, bool regional)
        {
            Road = source.Road; Mill = source.Mill; Fjord = source.Fjord; _zones = source._zones;
            RegionalScope = regional; FjordSaveScope = true;
        }

        /// <summary>Validation scope for a checkpoint whose fjord section names this bake.</summary>
        internal BorderlandMaps ForFjordCheckpoint(bool regional) => new BorderlandMaps(this, regional);

        public static bool IsFjord(ulong hash) => hash == FjordHash;

        /// <summary>The unchanged Aschenzoll station floor.</summary>
        public static bool InStation(long x, long z) => x >= -14000 && x <= 14000 && z >= -20000 && z <= 20000;

        /// <summary>Act 10: the station as before, west of its edge the fjord bake with the real player radius.</summary>
        public bool CanStandAct10(long x, long z)
        {
            if (x >= FjordEdgeXmm) return InStation(x, z);
            return Fjord != null && Fjord.CanStand(x, z, ArenaSimulation.PlayerRadiusMm);
        }

        /// <summary>Sight inside the station stays open; every stretch beyond it must pass the bake's walls.</summary>
        public bool FjordSight(long ax, long az, long bx, long bz)
        {
            if (InStation(ax, az) && InStation(bx, bz)) return true;
            return Fjord != null && SegmentedSight(Fjord, StationFloor, ax, az, bx, bz);
        }

        public FjordPlace FjordPlaceAt(long x, long z)
        {
            if (Fjord == null || x >= FjordEdgeXmm) return FjordPlace.None;
            // A threshold belongs to the space beyond it, above all the enclosed great hall.
            for (int i = _zones.Length - 1; i >= 0; i--)
                if (_zones[i].Covers(x, z)) return _zones[i].Place;
            return FjordPlace.None;
        }

        public static long FjordHeightMm(ForgedWorldMap fjord, long x, long z) =>
            fjord == null || x >= FjordEdgeXmm ? 0 : fjord.HeightMm(x, z);

        public static string FjordTitle(FjordPlace place)
        {
            switch (place)
            {
                case FjordPlace.HarbourRoad: return "Der Fährsteg nach Rotwellen";
                case FjordPlace.Village: return "Rotwellen – Hafen des roten Klans";
                case FjordPlace.CastleRoad: return "Rotwellen – Weg zur Klippenburg";
                case FjordPlace.Bailey: return "Klippenburg – der Burghof";
                case FjordPlace.Hall: return "Klippenburg – der Rittersaal";
                default: return "Aschenzoll – Frachtplatz";
            }
        }

        // Zone anchors carry "fjord-zone,place=<name>,rect=W:E:S:N" in millimetres; the bake is hash-pinned.
        private static Zone[] ReadZones(ForgedWorldMap map)
        {
            var zones = new List<Zone>();
            foreach (var poi in map.Pois)
            {
                if (!poi.HasTag("fjord-zone")) continue;
                FjordPlace place = FjordPlace.None;
                long[] rect = null;
                foreach (string raw in poi.Tags.Split(','))
                {
                    string tag = raw.Trim();
                    if (tag.StartsWith("place=", StringComparison.Ordinal)) place = ParsePlace(tag.Substring(6));
                    else if (tag.StartsWith("rect=", StringComparison.Ordinal))
                    {
                        string[] f = tag.Substring(5).Split(':');
                        if (f.Length != 4) break;
                        rect = new long[4];
                        for (int i = 0; i < 4; i++)
                            if (!long.TryParse(f[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out rect[i])) { rect = null; break; }
                    }
                }
                if (place == FjordPlace.None || rect == null || rect[1] <= rect[0] || rect[3] <= rect[2])
                    throw new ArgumentException("Malformed fjord zone anchor " + poi.Id);
                zones.Add(new Zone(place, rect[0], rect[1], rect[2], rect[3]));
            }
            if (zones.Count == 0) throw new ArgumentException("The fjord map carries no zone anchors.");
            return zones.ToArray();
        }

        private static FjordPlace ParsePlace(string name)
        {
            switch (name)
            {
                case "harbour-road": return FjordPlace.HarbourRoad;
                case "village": return FjordPlace.Village;
                case "castle-road": return FjordPlace.CastleRoad;
                case "bailey": return FjordPlace.Bailey;
                case "hall": return FjordPlace.Hall;
                default: return FjordPlace.None;
            }
        }
    }

    public sealed partial class CharacterProgression
    {
        /// <summary>Written only while a saved act-10 position lies in the fjord bake; binds the checkpoint to that bake.</summary>
        internal const string FjordSectionName = "fjord.v1";
        private static readonly string FjordSectionValue = BorderlandMaps.FjordHash.ToString("X16", CultureInfo.InvariantCulture);

        internal bool FjordNeeded
        {
            get
            {
                if (EntryAct != 10 || !Woodland.Active) return false;
                if (Woodland.SavedAct == 10 && Woodland.SavedX < BorderlandMaps.FjordEdgeXmm) return true;
                return Companion.HasJoined && Companion.Area == 10 &&
                    (Companion.Xmm < BorderlandMaps.FjordEdgeXmm || Companion.PreviousXmm < BorderlandMaps.FjordEdgeXmm);
            }
        }

        private void SyncFjordSection()
        {
            if (FjordNeeded) SetSection(FjordSectionName, FjordSectionValue);
            else _sections.Remove(FjordSectionName);
        }

        /// <summary>
        /// Read before the base checkpoint: a fjord section needs exactly the published bake. It widens act-10 positions to
        /// that bake while the base is read; whether the section belongs there is settled by the canonical re-save.
        /// </summary>
        private static bool FjordCheckpointScope(SortedDictionary<string, string> sections, JourneyMapCatalog maps, ref BorderlandMaps borderland)
        {
            if (!sections.TryGetValue(FjordSectionName, out string value)) return true;
            var fjord = maps?.Borderland;
            if (fjord?.Fjord == null || value != FjordSectionValue) return false;
            borderland = fjord.ForFjordCheckpoint(borderland != null);
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        private BorderlandMaps FjordMaps => _journeyMaps?.Borderland?.Fjord != null ? _journeyMaps.Borderland : null;
        /// <summary>The station with its fjord: act 10 outside the journey while the bake is attached.</summary>
        private bool FjordActive => InWoodlandRegion && Progression.EntryAct == 10 && FjordMaps != null;
        public ForgedWorldMap FjordMap => FjordActive ? FjordMaps.Fjord : null;
        public FjordPlace FjordPlace => FjordActive ? FjordMaps.FjordPlaceAt(PlayerXmm, PlayerZmm) : AreArpg.Core.FjordPlace.None;
        public bool InFjord => FjordActive && PlayerXmm < BorderlandMaps.FjordEdgeXmm;
    }
}
