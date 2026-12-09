using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AshenCrypt.WorldForge.Core;

namespace AshenCrypt.WorldForge.EditorTools
{
    /// <summary>
    /// Backt eine fertig abgetastete Fläche (Höhen je Knoten, begehbare Zellen, Anker) aus einer Textdatei in eine
    /// WFMAP-Core-Karte. Für Orte, deren Boden aus einer vorhandenen Szene gemessen wird statt aus einem Plan
    /// (<see cref="WFPlanBake"/>). Kein UnityEngine, keine Uhr, kein Zufall: dieselbe Datei ergibt dieselben Bytes.
    ///
    /// Format, eine Angabe je Zeile:
    ///   WFGRID 1
    ///   map &lt;originXmm&gt; &lt;originZmm&gt; &lt;spacingMm&gt; &lt;nodesX&gt; &lt;nodesZ&gt;
    ///   poi &lt;id&gt; &lt;kind&gt; &lt;xMm&gt; &lt;zMm&gt; &lt;radiusMm&gt; &lt;tags oder -&gt;      (beliebig oft)
    ///   heights &lt;Base64 von nodesX*nodesZ int32 little endian, zeilenweise von Süd nach Nord&gt;
    ///   walk &lt;Base64 von (nodesX-1)*(nodesZ-1) Bytes, 0 oder 1&gt;
    /// </summary>
    public static class WFGridBake
    {
        private const int MaxTextBytes = 4096, MaxPois = 65536;

        public static ForgedWorldMap Read(TextReader reader)
        {
            if (reader == null) throw new ArgumentNullException(nameof(reader));
            var c = CultureInfo.InvariantCulture;
            if (reader.ReadLine() != "WFGRID 1") throw new FormatException("Kein WFGRID-1-Raster.");
            string[] map = (reader.ReadLine() ?? "").Split(' ');
            if (map.Length != 6 || map[0] != "map") throw new FormatException("Zeile 'map' fehlt.");
            long originX = long.Parse(map[1], NumberStyles.AllowLeadingSign, c), originZ = long.Parse(map[2], NumberStyles.AllowLeadingSign, c);
            int spacing = int.Parse(map[3], NumberStyles.None, c), nodesX = int.Parse(map[4], NumberStyles.None, c), nodesZ = int.Parse(map[5], NumberStyles.None, c);
            if (nodesX < 2 || nodesZ < 2 || nodesX > 4097 || nodesZ > 4097) throw new FormatException("Rastergröße außerhalb 2..4097 Knoten.");
            var pois = new List<ForgedPoiRecord>();
            int[] heights = null; bool[] walk = null;
            for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
            {
                if (line.Length == 0) continue;
                string[] f = line.Split(' ');
                if (f[0] == "poi" && f.Length == 7)
                {
                    if (!Enum.TryParse(f[2], false, out ForgedPoiKind kind) || !Enum.IsDefined(typeof(ForgedPoiKind), kind)) throw new FormatException("Unbekannte Ankerart: " + f[2]);
                    // Nur was der Kartenleser (ForgedWorldMap.FromBytes) wieder liest: Texte bis 4096 UTF-8-Bytes, höchstens 65536 Anker.
                    if (Encoding.UTF8.GetByteCount(f[1]) > MaxTextBytes || Encoding.UTF8.GetByteCount(f[6]) > MaxTextBytes) throw new FormatException("Ankertext länger als 4096 Bytes.");
                    if (pois.Count == MaxPois) throw new FormatException("Mehr als 65536 Anker.");
                    pois.Add(new ForgedPoiRecord(f[1], kind, long.Parse(f[3], NumberStyles.AllowLeadingSign, c), long.Parse(f[4], NumberStyles.AllowLeadingSign, c),
                        int.Parse(f[5], NumberStyles.None, c), f[6] == "-" ? "" : f[6]));
                }
                else if (f[0] == "heights" && f.Length == 2 && heights == null)
                {
                    byte[] raw = Convert.FromBase64String(f[1]);
                    if (raw.Length != 4L * nodesX * nodesZ) throw new FormatException("Höhenanzahl passt nicht zum Raster.");
                    heights = new int[nodesX * nodesZ];
                    for (int i = 0; i < heights.Length; i++)
                        heights[i] = raw[4 * i] | raw[4 * i + 1] << 8 | raw[4 * i + 2] << 16 | raw[4 * i + 3] << 24;
                }
                else if (f[0] == "walk" && f.Length == 2 && walk == null)
                {
                    byte[] raw = Convert.FromBase64String(f[1]);
                    if (raw.Length != (long)(nodesX - 1) * (nodesZ - 1)) throw new FormatException("Zellenanzahl passt nicht zum Raster.");
                    walk = new bool[raw.Length];
                    for (int i = 0; i < raw.Length; i++)
                    {
                        if (raw[i] > 1) throw new FormatException("Zellenwert ist weder 0 noch 1.");
                        walk[i] = raw[i] == 1;
                    }
                }
                else throw new FormatException("Unbekannte oder doppelte Zeile: " + f[0]);
            }
            if (heights == null || walk == null) throw new FormatException("Höhen oder Zellen fehlen.");
            return new ForgedWorldMap(originX, originZ, spacing, nodesX, nodesZ, heights, walk, Array.Empty<ForgedObstacle>(), pois);
        }
    }
}
