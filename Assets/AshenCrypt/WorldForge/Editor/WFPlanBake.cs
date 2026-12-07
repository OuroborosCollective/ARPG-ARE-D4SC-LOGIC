using System;
using System.Collections.Generic;
using AshenCrypt.WorldForge.Core;

namespace AshenCrypt.WorldForge.EditorTools
{
    /// <summary>
    /// Backt einen gebauten Ort (Hafen, Burg) aus einem ganzzahligen Rechteckplan in eine WFMAP-Core-Karte:
    /// Böden werden begehbare Zellen, Mauern und Gebäude bleiben gesperrte Zellen, Höhen kommen aus einer
    /// Funktion je Knoten. Kein UnityEngine, keine Uhr, kein Zufall: derselbe Plan ergibt dieselben Bytes.
    /// </summary>
    public static class WFPlanBake
    {
        public readonly struct Rect
        {
            public readonly long WestMm, EastMm, SouthMm, NorthMm;
            public readonly string Name;
            public Rect(string name, long westMm, long eastMm, long southMm, long northMm)
            {
                if (eastMm <= westMm || northMm <= southMm) throw new ArgumentException("Leeres Rechteck: " + name);
                Name = name ?? ""; WestMm = westMm; EastMm = eastMm; SouthMm = southMm; NorthMm = northMm;
            }
            /// <summary>Die ganze Zelle liegt im Rechteck (Ränder eingeschlossen).</summary>
            public bool ContainsCell(long x0, long z0, long size) =>
                x0 >= WestMm && x0 + size <= EastMm && z0 >= SouthMm && z0 + size <= NorthMm;
            public bool Covers(long x, long z) => x >= WestMm && x <= EastMm && z >= SouthMm && z <= NorthMm;
        }

        /// <summary>
        /// Eine Zelle ist begehbar, wenn sie ganz in einem Boden liegt und kein Hindernis sie berührt. Rechtecke müssen
        /// auf dem Raster liegen, sonst wäre die gebackene Wand nicht die geplante Wand.
        /// </summary>
        public static ForgedWorldMap Bake(long originXmm, long originZmm, int spacingMm, int nodesX, int nodesZ,
            IList<Rect> floors, IList<Rect> solids, Func<long, long, int> nodeHeightMm, IList<ForgedPoiRecord> pois)
        {
            if (floors == null || solids == null || nodeHeightMm == null) throw new ArgumentNullException(nameof(floors));
            foreach (var r in Concat(floors, solids))
                if (!OnGrid(r.WestMm - originXmm, spacingMm) || !OnGrid(r.EastMm - originXmm, spacingMm) ||
                    !OnGrid(r.SouthMm - originZmm, spacingMm) || !OnGrid(r.NorthMm - originZmm, spacingMm))
                    throw new ArgumentException("Rechteck liegt nicht auf dem Raster: " + r.Name);
            int cellsX = nodesX - 1, cellsZ = nodesZ - 1;
            var walk = new bool[cellsX * cellsZ];
            for (int cz = 0; cz < cellsZ; cz++)
                for (int cx = 0; cx < cellsX; cx++)
                {
                    long x0 = originXmm + (long)cx * spacingMm, z0 = originZmm + (long)cz * spacingMm;
                    bool floor = false;
                    foreach (var f in floors) if (f.ContainsCell(x0, z0, spacingMm)) { floor = true; break; }
                    if (floor)
                        foreach (var s in solids)
                            if (x0 < s.EastMm && x0 + spacingMm > s.WestMm && z0 < s.NorthMm && z0 + spacingMm > s.SouthMm) { floor = false; break; }
                    walk[cz * cellsX + cx] = floor;
                }
            var heights = new int[nodesX * nodesZ];
            for (int iz = 0; iz < nodesZ; iz++)
                for (int ix = 0; ix < nodesX; ix++)
                    heights[iz * nodesX + ix] = nodeHeightMm(originXmm + (long)ix * spacingMm, originZmm + (long)iz * spacingMm);
            return new ForgedWorldMap(originXmm, originZmm, spacingMm, nodesX, nodesZ, heights, walk,
                Array.Empty<ForgedObstacle>(), pois ?? Array.Empty<ForgedPoiRecord>());
        }

        private static bool OnGrid(long offset, int spacing) => offset % spacing == 0;

        private static IEnumerable<Rect> Concat(IList<Rect> a, IList<Rect> b)
        {
            foreach (var r in a) yield return r;
            foreach (var r in b) yield return r;
        }
    }
}
