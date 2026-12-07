using System;
using System.Collections.Generic;
using System.Globalization;
using AshenCrypt.WorldForge.Core;

namespace AshenCrypt.WorldForge.EditorTools
{
    /// <summary>
    /// Bauplan des Rotwellen-Fjords mit der Klippenburg (Akt 10, westlich der Aschenzoll-Station), aus der
    /// Haupteditor-Arbeit übernommen und in ganzen Metern geschrieben. Er wird mit <see cref="WFPlanBake"/> zu einer
    /// WFMAP-Karte gebacken; der Core kennt nur die gebackenen Bytes und ihren Hash, nie diesen Plan.
    /// Kein UnityEngine: Editor-Menü und .NET-Prüfung backen denselben Plan zu denselben Bytes.
    /// </summary>
    public static class WFRotwellenFjordPlan
    {
        /// <summary>Veröffentlichter Name unter Resources/ARE/RegionalMaps. Veröffentlichte Bytes sind unveränderlich.</summary>
        public const string AssetName = "fjord.rotwellen.v2";
        public const string ResourceFolder = "Assets/Resources/ARE/RegionalMaps";

        // Raster: 1 m, x -70..-12 m, z -22..138 m. Der Streifen x -14..-12 m ist der Stationsrand: dort
        // entscheidet im Spiel die Station selbst, die Zellen tragen nur die Fußfläche an der Fährsteg-Fuge.
        public const long OriginXmm = -70000, OriginZmm = -22000;
        public const int SpacingMm = 1000, NodesX = 59, NodesZ = 161;

        /// <summary>Begehbare Parzellen in Spielreihenfolge: eine spätere Parzelle gewinnt an einer gemeinsamen Schwelle.</summary>
        public static readonly (string Id, string Name, string Place, int W, int E, int S, int N)[] Parcels =
        {
            ("faehrsteg", "Fährsteg", "harbour-road", -24, -13, -7, -1),
            ("hafen", "Rotwellenhafen", "village", -63, -24, -20, 15),
            ("torgefaelle", "Torgefälle", "castle-road", -46, -38, 15, 28),
            ("klippenweg", "Klippenweg", "castle-road", -52, -37, 28, 43),
            ("schlangenkehre", "Schlangenkehre", "castle-road", -48, -32, 43, 59),
            ("torbruecke", "Torbrücke", "castle-road", -46, -38, 59, 68),
            ("vorburg", "Vorburg", "bailey", -66, -18, 68, 99),
            ("pforte", "Pforte", "bailey", -46, -38, 99, 102),
            ("rittersaal", "Rittersaal", "hall", -56, -28, 102, 125),
            ("westportal", "Westportal", "hall", -59, -56, 112, 117),
            ("archiv", "Archiv", "hall", -68, -59, 108, 122),
            ("ostportal", "Ostportal", "hall", -28, -25, 112, 117),
            ("ruestkammer", "Rüstkammer", "hall", -25, -16, 108, 122),
            ("throntreppe", "Throntreppe", "hall", -47, -37, 125, 131),
            ("hochsitz", "Hochsitz", "hall", -52, -32, 131, 136),
        };

        /// <summary>Gebäude, Bastionen und tragende Pfeiler. Sie bleiben gesperrte Zellen und blockieren Sicht.</summary>
        public static readonly (string Id, string Name, string Place, int W, int E, int S, int N)[] Solids =
        {
            ("halle-der-roten", "Halle der Roten", "village", -61, -50, 3, 13),
            ("fischerhaus", "Fischerhaus", "village", -61, -53, -17, -9),
            ("seilerei", "Seilerei", "village", -37, -28, -18, -10),
            ("langhaus", "Langhaus", "village", -36, -26, 5, 13),
            ("torhaus-west", "Westliches Torhaus", "bailey", -59, -50, 68, 77),
            ("torhaus-ost", "Östliches Torhaus", "bailey", -34, -25, 68, 77),
            ("archivturm", "Archivturm", "bailey", -65, -57, 90, 98),
            ("zeugturm", "Zeugturm", "bailey", -27, -19, 90, 98),
            ("pfeiler-west-1", "Pfeiler West I", "hall", -51, -49, 106, 108),
            ("pfeiler-ost-1", "Pfeiler Ost I", "hall", -35, -33, 106, 108),
            ("pfeiler-west-2", "Pfeiler West II", "hall", -51, -49, 119, 121),
            ("pfeiler-ost-2", "Pfeiler Ost II", "hall", -35, -33, 119, 121),
        };

        private static WFPlanBake.Rect Metres(string name, int w, int e, int s, int n) =>
            new WFPlanBake.Rect(name, w * 1000L, e * 1000L, s * 1000L, n * 1000L);

        /// <summary>Die Throntreppe steigt von z 125 m auf 2,4 m bei z 131 m; der Hochsitz liegt oben.</summary>
        public static int HeightMm(long x, long z)
        {
            for (int i = Parcels.Length - 1; i >= 0; i--)
            {
                var p = Parcels[i];
                if (x < p.W * 1000L || x > p.E * 1000L || z < p.S * 1000L || z > p.N * 1000L) continue;
                if (p.Place != "hall" || z <= 125000) return 0;
                return (int)Math.Min(2400L, (z - 125000L) * 2 / 5);
            }
            return 0;
        }

        private static bool Reachable(List<WFPlanBake.Rect> floors, List<WFPlanBake.Rect> solids, ForgedPoiRecord arrival, long x, long z)
        {
            var trial = WFPlanBake.Bake(OriginXmm, OriginZmm, SpacingMm, NodesX, NodesZ, floors, solids, HeightMm,
                new[] { arrival, new ForgedPoiRecord("probe", ForgedPoiKind.Landmark, x, z, 0, "") });
            return WFRegionalWalkability.Measure(trial, 450).UnreachableAnchors.Length == 0;
        }

        public static ForgedWorldMap Bake()
        {
            var floors = new List<WFPlanBake.Rect>();
            var pois = new List<ForgedPoiRecord>
            {
                // Pflichtanker der WFMAP-Abnahme: hier betritt man den Fjord von der Station aus.
                new ForgedPoiRecord("arrival", ForgedPoiKind.Waypoint, -15500, -4000, 1500, "fjord-gate,aschenzoll")
            };
            foreach (var p in Parcels)
            {
                floors.Add(Metres(p.Name, p.W, p.E, p.S, p.N));
                long cx = (p.W + p.E) * 500L, cz = (p.S + p.N) * 500L;
                long half = Math.Max(p.E - p.W, p.N - p.S) * 500L;
                var kind = p.Place == "village" ? ForgedPoiKind.Settlement : p.Place == "hall" || p.Place == "bailey" ?
                    ForgedPoiKind.Landmark : ForgedPoiKind.Waypoint;
                string tags = string.Format(CultureInfo.InvariantCulture, "fjord-zone,place={0},name={1},rect={2}:{3}:{4}:{5}",
                    p.Place, p.Name, p.W * 1000L, p.E * 1000L, p.S * 1000L, p.N * 1000L);
                pois.Add(new ForgedPoiRecord("fjord." + p.Id, kind, cx, cz, (int)half, tags));
            }
            floors.Add(Metres("Stationsrand", -14, -12, -20, 20));
            var solids = new List<WFPlanBake.Rect>();
            foreach (var s in Solids) solids.Add(Metres(s.Name, s.W, s.E, s.S, s.N));
            // Version 2: jedes Gebäude als Anker mit Name und Grundriss. Der Anker steht 1,5 m vor der ersten Seite
            // (Süd, Nord, Ost, West), die die Wegeabnahme mit dem Spielerradius von der Ankunft aus erreicht.
            foreach (var s in Solids)
            {
                long cx = (s.W + s.E) * 500L, cz = (s.S + s.N) * 500L;
                var candidates = new[] { (cx, s.S * 1000L - 1500), (cx, s.N * 1000L + 1500), (s.E * 1000L + 1500, cz), (s.W * 1000L - 1500, cz) };
                int pick = Array.FindIndex(candidates, c => Reachable(floors, solids, pois[0], c.Item1, c.Item2));
                if (pick < 0) throw new InvalidOperationException("Kein erreichbarer Anker vor " + s.Name);
                long half = Math.Max(s.E - s.W, s.N - s.S) * 500L;
                string tags = string.Format(CultureInfo.InvariantCulture, "fjord-building,place={0},name={1},rect={2}:{3}:{4}:{5}",
                    s.Place, s.Name, s.W * 1000L, s.E * 1000L, s.S * 1000L, s.N * 1000L);
                pois.Add(new ForgedPoiRecord("fjord.bau." + s.Id, ForgedPoiKind.Landmark, candidates[pick].Item1, candidates[pick].Item2, (int)half, tags));
            }
            return WFPlanBake.Bake(OriginXmm, OriginZmm, SpacingMm, NodesX, NodesZ, floors, solids, HeightMm, pois);
        }
    }
}
