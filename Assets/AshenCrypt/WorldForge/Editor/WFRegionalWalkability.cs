using System;
using System.Collections.Generic;
using AshenCrypt.WorldForge.Core;

namespace AshenCrypt.WorldForge.EditorTools
{
    /// <summary>Offline acceptance of routes between the authored WFMAP anchors.</summary>
    public sealed class WFRegionalWalkability
    {
        public int CellCount { get; private set; }
        public int UnwalkableCellCount { get; private set; }
        public string[] UnreachableAnchors { get; private set; }

        public static WFRegionalWalkability Measure(ForgedWorldMap map, long playerRadiusMm)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (playerRadiusMm <= 0) throw new ArgumentOutOfRangeException(nameof(playerRadiusMm));
            var arrival = map.FindPoi("arrival") ?? throw new InvalidOperationException("Missing arrival anchor");
            int count = checked(map.CellsX * map.CellsZ);
            var visited = new bool[count];
            var queue = new Queue<int>();
            long X(int cell) => map.OriginXmm + (cell % map.CellsX) * (long)map.SpacingMm + map.SpacingMm / 2;
            long Z(int cell) => map.OriginZmm + (cell / map.CellsX) * (long)map.SpacingMm + map.SpacingMm / 2;
            int Cell(ForgedPoiRecord p)
            {
                if (!map.InBounds(p.Xmm, p.Zmm)) return -1;
                int x = (int)Math.Min(map.CellsX - 1, (p.Xmm - map.OriginXmm) / map.SpacingMm);
                int z = (int)Math.Min(map.CellsZ - 1, (p.Zmm - map.OriginZmm) / map.SpacingMm);
                return z * map.CellsX + x;
            }

            // Each inflated disc covers the complete next segment. This is a conservative
            // path witness: a narrow unsampled gap can never turn a blocked edge green.
            bool ClearSegment(long x0, long z0, long x1, long z1)
            {
                long distance = Math.Abs(x1 - x0) + Math.Abs(z1 - z0);
                int steps = (int)Math.Max(1, (distance + 249) / 250);
                long x = x0, z = z0;
                for (int i = 1; i <= steps; i++)
                {
                    long nx = x0 + (x1 - x0) * i / steps, nz = z0 + (z1 - z0) * i / steps;
                    long mx = x + (nx - x) / 2, mz = z + (nz - z) / 2;
                    long margin = Math.Max(Math.Abs(mx - x) + Math.Abs(mz - z),
                                           Math.Abs(mx - nx) + Math.Abs(mz - nz));
                    if (playerRadiusMm > long.MaxValue - margin || !map.CanStand(mx, mz, playerRadiusMm + margin)) return false;
                    x = nx;
                    z = nz;
                }
                return true;
            }

            int root = Cell(arrival);
            if (root >= 0 && ClearSegment(arrival.Xmm, arrival.Zmm, X(root), Z(root)))
            {
                queue.Enqueue(root);
                visited[root] = true;
            }
            void Visit(int from, int to)
            {
                if (visited[to] || !ClearSegment(X(from), Z(from), X(to), Z(to))) return;
                visited[to] = true;
                queue.Enqueue(to);
            }
            while (queue.Count != 0)
            {
                int from = queue.Dequeue();
                if (from % map.CellsX > 0) Visit(from, from - 1);
                if (from % map.CellsX < map.CellsX - 1) Visit(from, from + 1);
                if (from >= map.CellsX) Visit(from, from - map.CellsX);
                if (from < count - map.CellsX) Visit(from, from + map.CellsX);
            }

            int blocked = 0;
            for (int i = 0; i < count; i++)
                if (!map.IsWalkableCell(i % map.CellsX, i / map.CellsX)) blocked++;
            var unreachable = new List<string>();
            foreach (var poi in map.Pois)
            {
                int cell = Cell(poi);
                if (cell < 0 || !visited[cell] || !ClearSegment(poi.Xmm, poi.Zmm, X(cell), Z(cell)))
                    unreachable.Add(poi.Id);
            }
            unreachable.Sort(StringComparer.Ordinal);
            return new WFRegionalWalkability { CellCount = count, UnwalkableCellCount = blocked,
                UnreachableAnchors = unreachable.ToArray() };
        }
    }
}
