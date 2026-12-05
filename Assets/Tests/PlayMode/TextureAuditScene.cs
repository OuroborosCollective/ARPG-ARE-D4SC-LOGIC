using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>One material slot of one visible renderer, with its tier and every reason it fails that tier.</summary>
    [Serializable]
    public sealed class SurfaceFinding
    {
        public string Label, Group, Root, Material, Shader, Texture, TexturePath, TextureSource, Mesh, Skipped;
        /// <summary>Ordinal of the renderer within the audit: slots of one object share it.</summary>
        public int Object;
        public SurfaceTier Tier;
        public float Reach, Route, Largest, Contrast, TexelsPerMetre, Area, Planar, Up, Facet, Curved, NormalRelief;
        public int TextureWidth, TextureHeight, Effective, Triangles;
        public bool Actor, NormalMap;
        public List<string> Faults = new List<string>();
        public bool Failed => Skipped == null && Faults.Count > 0;
    }

    [Serializable]
    public sealed class AuditReport
    {
        public string Area, Title, Unity, Utc, BuildTarget, Note;
        public bool PrivateArt;
        public int Surfaces, Failed, Skipped, MainFailed, SideFailed, FarFailed, Inactive, RouteCells, ResolvedExits;
        /// <summary>Exits the route could not reach from the arrival (closed gates); their surroundings may be ranked too low.</summary>
        public List<string> UnresolvedExits = new List<string>();
        /// <summary>One id per audit run, so that the overview shows the current run apart from older reports.</summary>
        public string Run;
        public List<SurfaceFinding> Findings = new List<SurfaceFinding>();
    }

    /// <summary>
    /// Walkable cells of the current area (1 m grid from the Core's own <c>CanStand</c>), the main route from the
    /// player's arrival to the passage, people, enemies and loot, and for every cell the distance to both.
    /// </summary>
    public sealed class WalkGrid
    {
        public int MinX, MinZ, Width, Depth;
        public bool[] Walk;
        public float[] Reach, Route;
        public int RouteCells, WalkCells;
        /// <summary>Exits the route reached, and those it could not reach from the arrival (closed gates, other floors).</summary>
        public readonly List<(long x, long z)> ResolvedExits = new List<(long x, long z)>(), UnresolvedExits = new List<(long x, long z)>();

        private int Index(int x, int z) => (z - MinZ) * Width + (x - MinX);
        private static long Centre(int metre) => metre * 1000L + 500L;

        public static WalkGrid Build(Func<long, long, bool> canStand, Rect area, long spawnX, long spawnZ,
            IEnumerable<(long x, long z)> exits, IEnumerable<(long x, long z)> places = null)
        {
            var grid = new WalkGrid
            {
                MinX = Mathf.FloorToInt(area.xMin), MinZ = Mathf.FloorToInt(area.yMin),
            };
            grid.Width = Mathf.Max(1, Mathf.CeilToInt(area.xMax) - grid.MinX);
            grid.Depth = Mathf.Max(1, Mathf.CeilToInt(area.yMax) - grid.MinZ);
            int n = grid.Width * grid.Depth;
            grid.Walk = new bool[n];
            for (int z = 0; z < grid.Depth; z++)
                for (int x = 0; x < grid.Width; x++)
                    if (canStand(Centre(grid.MinX + x), Centre(grid.MinZ + z))) { grid.Walk[z * grid.Width + x] = true; grid.WalkCells++; }
            grid.Reach = grid.Distances(grid.Walk);
            var route = new bool[n];
            int start = grid.Nearest((int)Math.Floor(spawnX / 1000.0), (int)Math.Floor(spawnZ / 1000.0), null);
            if (start >= 0)
            {
                var parent = new int[n];
                for (int i = 0; i < n; i++) parent[i] = -2;
                var queue = new Queue<int>();
                parent[start] = -1; queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue(), cx = c % grid.Width, cz = c / grid.Width;
                    foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int x = cx + dx, z = cz + dz;
                        if (x < 0 || z < 0 || x >= grid.Width || z >= grid.Depth) continue;
                        int next = z * grid.Width + x;
                        if (!grid.Walk[next] || parent[next] != -2) continue;
                        parent[next] = c; queue.Enqueue(next);
                    }
                }
                route[start] = true;
                foreach (var (px, pz, exit) in exits.Select(e => (e.x, e.z, true)).Concat((places ?? Enumerable.Empty<(long, long)>()).Select(p => (p.Item1, p.Item2, false))))
                {
                    int goal = grid.Nearest((int)Math.Floor(px / 1000.0), (int)Math.Floor(pz / 1000.0), parent);
                    if (goal < 0) { if (exit) grid.UnresolvedExits.Add((px, pz)); continue; }
                    if (exit) grid.ResolvedExits.Add((px, pz));
                    var path = new List<int>();
                    for (int c = goal; c >= 0; c = parent[c]) path.Add(c);
                    grid.MarkPulled(path, route);
                }
            }
            else grid.UnresolvedExits.AddRange(exits);
            foreach (bool r in route) if (r) grid.RouteCells++;
            grid.Route = grid.Distances(route);
            return grid;
        }

        /// <summary>
        /// Mark a breadth-first path as a player would walk it: from each corner straight on to the farthest cell still in
        /// open view, instead of the grid's L-shaped staircase through open ground.
        /// </summary>
        private void MarkPulled(List<int> path, bool[] route)
        {
            route[path[0]] = true;
            int anchor = 0, i = 1;
            while (i < path.Count)
            {
                while (i + 1 < path.Count && Open(path[anchor], path[i + 1])) i++;
                Line(path[anchor], path[i], route, null);
                anchor = i;
                i++;
            }
        }

        private bool Open(int from, int to) => Line(from, to, null, Walk);

        /// <summary>Every grid cell the straight line between the centres of two cells crosses, corner neighbours included.</summary>
        public static List<(int x, int z)> Crossed(int x0, int z0, int x1, int z1)
        {
            var grid = new WalkGrid { MinX = Math.Min(x0, x1) - 1, MinZ = Math.Min(z0, z1) - 1 };
            grid.Width = Math.Abs(x1 - x0) + 3; grid.Depth = Math.Abs(z1 - z0) + 3;
            var mark = new bool[grid.Width * grid.Depth];
            grid.Line((z0 - grid.MinZ) * grid.Width + x0 - grid.MinX, (z1 - grid.MinZ) * grid.Width + x1 - grid.MinX, mark, null);
            var cells = new List<(int x, int z)>();
            for (int i = 0; i < mark.Length; i++) if (mark[i]) cells.Add((i % grid.Width + grid.MinX, i / grid.Width + grid.MinZ));
            return cells;
        }

        /// <summary>
        /// Visit every cell the straight line between two cell centres crosses (grid traversal, corners included): mark the
        /// cells, or test that all of them are walkable.
        /// </summary>
        private bool Line(int from, int to, bool[] mark, bool[] require)
        {
            int x = from % Width, z = from / Width, tx = to % Width, tz = to / Width;
            int sx = Math.Sign(tx - x), sz = Math.Sign(tz - z);
            float dx = Mathf.Abs(tx - x), dz = Mathf.Abs(tz - z);
            // Parametric distance to the next vertical and horizontal cell border, starting from the cell centre.
            float nextX = dx > 0 ? .5f / dx : float.MaxValue, nextZ = dz > 0 ? .5f / dz : float.MaxValue;
            float stepX = dx > 0 ? 1f / dx : float.MaxValue, stepZ = dz > 0 ? 1f / dz : float.MaxValue;
            while (true)
            {
                int i = z * Width + x;
                if (require != null && !require[i]) return false;
                if (mark != null) mark[i] = true;
                if (x == tx && z == tz) return true;
                if (Mathf.Abs(nextX - nextZ) < 1e-6f)
                {
                    // Through a corner: both side cells are crossed too.
                    int a = z * Width + x + sx, b = (z + sz) * Width + x;
                    if (require != null && (!require[a] || !require[b])) return false;
                    if (mark != null) { mark[a] = true; mark[b] = true; }
                    x += sx; z += sz; nextX += stepX; nextZ += stepZ;
                }
                else if (nextX < nextZ) { x += sx; nextX += stepX; }
                else { z += sz; nextZ += stepZ; }
            }
        }

        /// <summary>Nearest walkable cell within 3 m (and reached from the arrival when <paramref name="reached"/> is given).</summary>
        private int Nearest(int mx, int mz, int[] reached)
        {
            int best = -1; float bestDistance = float.MaxValue;
            for (int dz = -3; dz <= 3; dz++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    int x = mx + dx - MinX, z = mz + dz - MinZ;
                    if (x < 0 || z < 0 || x >= Width || z >= Depth) continue;
                    int i = z * Width + x;
                    if (!Walk[i] || (reached != null && reached[i] == -2)) continue;
                    float d = dx * dx + dz * dz;
                    if (d < bestDistance) { bestDistance = d; best = i; }
                }
            return best;
        }

        /// <summary>Two-pass chamfer distance (1, √2) in metres to the nearest marked cell.</summary>
        private float[] Distances(bool[] seeds)
        {
            const float diagonal = 1.41421356f;
            var d = new float[seeds.Length];
            for (int i = 0; i < d.Length; i++) d[i] = seeds[i] ? 0f : float.MaxValue / 4f;
            for (int z = 0; z < Depth; z++)
                for (int x = 0; x < Width; x++)
                {
                    int i = z * Width + x;
                    if (x > 0) d[i] = Mathf.Min(d[i], d[i - 1] + 1f);
                    if (z > 0)
                    {
                        d[i] = Mathf.Min(d[i], d[i - Width] + 1f);
                        if (x > 0) d[i] = Mathf.Min(d[i], d[i - Width - 1] + diagonal);
                        if (x < Width - 1) d[i] = Mathf.Min(d[i], d[i - Width + 1] + diagonal);
                    }
                }
            for (int z = Depth - 1; z >= 0; z--)
                for (int x = Width - 1; x >= 0; x--)
                {
                    int i = z * Width + x;
                    if (x < Width - 1) d[i] = Mathf.Min(d[i], d[i + 1] + 1f);
                    if (z < Depth - 1)
                    {
                        d[i] = Mathf.Min(d[i], d[i + Width] + 1f);
                        if (x < Width - 1) d[i] = Mathf.Min(d[i], d[i + Width + 1] + diagonal);
                        if (x > 0) d[i] = Mathf.Min(d[i], d[i + Width - 1] + diagonal);
                    }
                }
            return d;
        }

        /// <summary>
        /// Smallest distance under the mesh's triangles (their edges and the cells whose centre they cover, seen from above);
        /// meshes that could not be read fall back to the bounding box.
        /// </summary>
        public float Smallest(float[] field, MeshShape shape, Bounds bounds)
        {
            if (shape.World == null || shape.Faces == null) return Smallest(field, bounds);
            Vector3[] world = shape.World;
            float best = float.MaxValue;
            foreach (List<int> list in shape.Faces)
                for (int t = 0; t + 2 < list.Count; t += 3)
                {
                    int ia = list[t], ib = list[t + 1], ic = list[t + 2];
                    if ((uint)ia >= (uint)world.Length || (uint)ib >= (uint)world.Length || (uint)ic >= (uint)world.Length) continue;
                    Vector2 a = new Vector2(world[ia].x, world[ia].z), b = new Vector2(world[ib].x, world[ib].z), c = new Vector2(world[ic].x, world[ic].z);
                    best = Mathf.Min(best, Mathf.Min(Edge(field, a, b), Mathf.Min(Edge(field, b, c), Edge(field, c, a))));
                    best = Mathf.Min(best, Inside(field, a, b, c));
                    if (best <= 0f) return 0f;
                }
            return best;
        }

        private float Sample(float[] field, float x, float z)
        {
            int cx = Mathf.FloorToInt(x) - MinX, cz = Mathf.FloorToInt(z) - MinZ;
            return cx < 0 || cz < 0 || cx >= Width || cz >= Depth ? float.MaxValue : field[cz * Width + cx];
        }

        private float Edge(float[] field, Vector2 a, Vector2 b)
        {
            float best = float.MaxValue;
            int steps = Mathf.Min(4000, Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) * 2f)));
            for (int k = 0; k <= steps; k++)
            {
                Vector2 p = Vector2.Lerp(a, b, (float)k / steps);
                best = Mathf.Min(best, Sample(field, p.x, p.y));
            }
            return best;
        }

        private float Inside(float[] field, Vector2 a, Vector2 b, Vector2 c)
        {
            float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
            if (Mathf.Abs(area) < 1e-6f) return float.MaxValue;
            int x0 = Mathf.Max(MinX, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(MinX + Width - 1, Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int z0 = Mathf.Max(MinZ, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), z1 = Mathf.Min(MinZ + Depth - 1, Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            float best = float.MaxValue;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + .5f, pz = z + .5f;
                    float w0 = ((b.x - px) * (c.y - pz) - (c.x - px) * (b.y - pz)) / area;
                    float w1 = ((c.x - px) * (a.y - pz) - (a.x - px) * (c.y - pz)) / area;
                    if (w0 < 0f || w1 < 0f || w0 + w1 > 1f) continue;
                    best = Mathf.Min(best, field[Index(x, z)]);
                }
            return best;
        }

        /// <summary>Smallest distance inside the renderer's bounding box on the ground; outside the grid counts as far.</summary>
        public float Smallest(float[] field, Bounds bounds)
        {
            int x0 = Mathf.Max(MinX, Mathf.FloorToInt(bounds.min.x)), x1 = Mathf.Min(MinX + Width - 1, Mathf.FloorToInt(bounds.max.x));
            int z0 = Mathf.Max(MinZ, Mathf.FloorToInt(bounds.min.z)), z1 = Mathf.Min(MinZ + Depth - 1, Mathf.FloorToInt(bounds.max.z));
            if (x0 > x1 || z0 > z1) return float.MaxValue;
            float best = float.MaxValue;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    best = Mathf.Min(best, field[Index(x, z)]);
            return best;
        }
    }

    /// <summary>Collects every visible renderer of the running game, judges it against its tier and writes the report.</summary>
    public static class TextureAuditScene
    {
        private static readonly HashSet<string> Auxiliary = new HashSet<string>
        {
            "_EmissionMap", "_MetallicGlossMap", "_OcclusionMap", "_ParallaxMap", "_SpecGlossMap", "_DetailMask",
            "_DetailAlbedoMap", "_ClearCoatMap", "_MaskMap", "_SmoothnessMap", "_HeightMap", "_GlowMap", "_SpecularMap"
        };

        private static readonly string[] EffectShaders = { "Sky", "Flame", "Atmosphere", "Particle", "UI/", "Sprite", "Text", "Hidden/" };
        /// <summary>
        /// Small vegetation needs no texture work (owner, 5.12.2026): "alles was nicht der Boden selbst ist und keine
        /// größere Fläche wie Wände Statuen Mauern, also alle Pilze Sträucher Blumen Gewächse in kleinerer Form". Plant word
        /// stems in the object's, its parents' or its mesh's name, up to <see cref="SmallVegetationMetres"/>; flat ground
        /// (a mossy slab, a grass verge: flat upward faces or a ground word in its own name) stays audited, and so do walls,
        /// statues and masonry with a structure word in their own name. Checked against all 798 object groups of the 15 audited
        /// areas: the stems select the 37 small-plant groups and no other group; at run time parents add small backdrop bushes
        /// (LOD0 children of a "bush").
        /// </summary>
        public static bool IsSmallVegetation(Renderer renderer, Mesh mesh, MeshShape shape)
        {
            Vector3 size = renderer.bounds.size;
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > SmallVegetationMetres) return false;
            if (shape.Readable && shape.UpShare >= .8f && shape.PlanarShare >= .85f) return false;
            // The ground itself stays audited: its own name says so ("Bemooste Randplatte", "Grass verge"). Parents are not
            // asked, because the roadside plants hang under "AshRoad_Verges".
            if (HasStem(renderer.gameObject.name, GroundStems) || (mesh != null && HasStem(mesh.name, GroundStems))) return false;
            // So do walls, statues and masonry, whatever plant grows in their name ("Efeumauer", "Strauchmauer").
            if (HasStem(renderer.gameObject.name, StructureStems) || (mesh != null && HasStem(mesh.name, StructureStems))) return false;
            if (HasPlantStem(renderer.gameObject.name) || (mesh != null && HasPlantStem(mesh.name))) return true;
            // A parent's plant word counts only for measured shapes: an unreadable flat patch under a flora clump might be
            // ground, so it stays in the audit and gets the "not checkable" verdict instead of a silent skip.
            if (!shape.Readable) return false;
            for (Transform t = renderer.transform.parent; t != null; t = t.parent)
                if (HasPlantStem(t.name)) return true;
            return false;
        }

        /// <summary>Largest extent of small vegetation; the largest audited plant (a crypt fern) is 3.3 m.</summary>
        public const float SmallVegetationMetres = 3.5f;

        // "fern_" not "fern" (Schiefernest, Fernkamm), "roses"/"rosen" not "rose" (Grabmal_Rosette), no "dorn" (an NPC mesh),
        // no "thorn"/"berry" (Stock_ThornBerry is a bowl of harvested berries on the workbench, a prop); "woodlandfern" is the
        // forest's fern key, whose public fallback is a plain sphere.
        private static readonly string[] PlantStems =
        {
            "gras", "pilz", "mushroom", "fungus", "shrub", "strauch", "busch", "bush", "farn", "fern_", "moos", "moss", "flora",
            "blume", "flower", "roses", "rosen", "sedge", "schilf", "reed", "efeu", "ivy", "nieswurz", "helmling", "bloodcap", "woodlandfern"
        };

        // No "stein" (Steinpilz is a mushroom) and no "relief" (Relief_Gluthelmlinge is a mushroom relief).
        private static readonly string[] StructureStems =
            { "mauer", "wall", "wand", "statue", "pillar", "säule", "saeule", "pfeiler", "grabmal", "monument" };

        private static readonly string[] GroundStems =
            { "boden", "platte", "pflaster", "floor", "ground", "path", "verge", "slab", "tile", "terrain", "gelaende", "gelände" };

        private static bool HasPlantStem(string name) => HasStem(name, PlantStems);

        private static bool HasStem(string name, string[] stems) =>
            name != null && stems.Any(stem => name.IndexOf(stem, StringComparison.OrdinalIgnoreCase) >= 0);

        // Glowing passage markers and other play signals; the arch and stones around a passage are architecture and stay judged.
        private static readonly string[] SignalNames = { "ARE_World_Passage", "ARE_Return_Passage", "ARE_Kiln_Passage", "Journey_Descent_Passage",
            "Journey_Return_Passage", "Woodland_Passage_", "Warning", "Marker", "Indicator", "Highlight", "Telegraph", "Selection", "Door_Seal", "Shadow_Blob" };

        private struct Candidate { public Texture Texture; public string Property; public Vector2 Tiling; public float Metres; }

        public static AuditReport Audit(string area, string title, Func<long, long, bool> canStand, long playerX, long playerZ,
            IEnumerable<(long x, long z)> exits, IEnumerable<(long x, long z)> places)
        {
            var report = new AuditReport
            {
                Area = area, Title = title, Unity = Application.unityVersion, Run = RunId,
                Utc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC",
                PrivateArt = Resources.Load<GameObject>("ARE/Visuals/AshCrate") != null,
#if UNITY_EDITOR
                BuildTarget = UnityEditor.EditorUserBuildSettings.activeBuildTarget.ToString(),
#endif
                Note = "Geprüft werden die beim Eintreffen aktiven Renderer; entfernungsabhängig ausgeblendete Teile fehlen."
            };
            TextureAudit.ResetCache();
            var all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var lowerLods = new HashSet<Renderer>();
            foreach (var group in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                LOD[] lods = group.GetLODs();
                var first = new HashSet<Renderer>(lods.Length > 0 ? lods[0].renderers.Where(r => r != null) : Enumerable.Empty<Renderer>());
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers) if (r != null && !first.Contains(r)) lowerLods.Add(r);
            }
            var visible = new List<Renderer>();
            foreach (var r in all)
            {
                if (!r.gameObject.activeInHierarchy || !r.enabled) { report.Inactive++; continue; }
                if (r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || lowerLods.Contains(r)) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is BillboardRenderer || r is SpriteRenderer) continue;
                if (r.gameObject.layer == 5 || r.GetComponent<TextMesh>() != null || r.GetComponent("TextMeshPro") != null) continue;
                if (r is MeshRenderer && MeshOf(r) == null) continue;
                visible.Add(r);
            }
            Rect box = new Rect(playerX / 1000f, playerZ / 1000f, 0f, 0f);
            foreach (var r in visible)
            {
                Bounds b = r.bounds;
                box = Rect.MinMaxRect(Mathf.Min(box.xMin, b.min.x), Mathf.Min(box.yMin, b.min.z), Mathf.Max(box.xMax, b.max.x), Mathf.Max(box.yMax, b.max.z));
            }
            float px = playerX / 1000f, pz = playerZ / 1000f;
            box = Rect.MinMaxRect(Mathf.Max(box.xMin, px - 300f), Mathf.Max(box.yMin, pz - 300f), Mathf.Min(box.xMax, px + 300f), Mathf.Min(box.yMax, pz + 300f));
            var grid = WalkGrid.Build(canStand, box, playerX, playerZ, exits, places);
            report.RouteCells = grid.RouteCells;
            report.ResolvedExits = grid.ResolvedExits.Count;
            report.UnresolvedExits = grid.UnresolvedExits.Select(e => "(" + e.x / 1000f + " m, " + e.z / 1000f + " m)").ToList();
            report.Note += " Nicht geprüft, weil gerade ausgeblendet: " + report.Inactive + " Renderer. Begehbare Zellen: " + grid.WalkCells +
                ", Hauptweg-Zellen: " + grid.RouteCells + ".";
            for (int i = 0; i < visible.Count; i++)
                foreach (var finding in Judge(visible[i], grid)) { finding.Object = i; report.Findings.Add(finding); }
            report.Surfaces = report.Findings.Count(f => f.Skipped == null);
            report.Skipped = report.Findings.Count(f => f.Skipped != null);
            report.Failed = report.Findings.Count(f => f.Failed);
            report.MainFailed = report.Findings.Count(f => f.Failed && f.Tier == SurfaceTier.Main);
            report.SideFailed = report.Findings.Count(f => f.Failed && f.Tier == SurfaceTier.Side);
            report.FarFailed = report.Findings.Count(f => f.Failed && f.Tier == SurfaceTier.Far);
            return report;
        }

        /// <summary>Judge every material slot of one renderer against the tier its place in the area gives it.</summary>
        public static List<SurfaceFinding> Judge(Renderer renderer, WalkGrid grid)
        {
            var findings = new List<SurfaceFinding>();
            var block = new MaterialPropertyBlock();
            Mesh mesh = MeshOf(renderer);
            Bounds bounds = renderer.bounds;
            MeshShape shape = TextureAudit.Shape(mesh, renderer.transform, bounds);
            bool actor = renderer is SkinnedMeshRenderer || renderer.GetComponentInParent<Animator>() != null;
            // The ground footprint of the triangles, not the bounding box: a ring of slopes around the field is far, not underfoot.
            float reach = grid.Smallest(grid.Reach, shape, bounds), route = grid.Smallest(grid.Route, shape, bounds);
            float largest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            SurfaceTier tier = TextureAudit.Classify(reach, route, largest, actor);
            string label = renderer.gameObject.name;
            string signal = SignalNames.FirstOrDefault(s => label.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0);
            bool smallPlant = IsSmallVegetation(renderer, mesh, shape);
            Material[] materials = renderer.sharedMaterials;
            // Alpha-tested cards (leaves, ferns, banners) take their shape from the texture's silhouette, not from triangles.
            bool cards = materials.Length > 0 && materials.All(m => m != null && IsCutout(m));
            string geometry = cards ? null : TextureAudit.GeometryFault(shape, tier);
            for (int slot = 0; slot < Mathf.Max(1, materials.Length); slot++)
            {
                Material material = slot < materials.Length ? materials[slot] : null;
                var finding = new SurfaceFinding
                {
                    Label = label, Group = GroupOf(label), Root = GroupOf(renderer.transform.root.name),
                    Material = material != null ? material.name : "(kein Material)",
                    Shader = material != null ? material.shader.name : "", Mesh = mesh != null ? mesh.name : "",
                    Tier = tier, Reach = Round(reach), Route = Round(route), Largest = Round(largest),
                    Triangles = shape.Triangles, Actor = actor, Area = Round(shape.WorldArea),
                    Planar = Mathf.Round(shape.PlanarShare * 100f) / 100f, Up = Mathf.Round(shape.UpShare * 100f) / 100f,
                    Facet = Round(shape.FacetDegrees), Curved = Mathf.Round(shape.CurvedShare * 100f) / 100f
                };
                findings.Add(finding);
                if (signal != null) { finding.Skipped = "Spielsignal (" + signal + ")"; continue; }
                if (smallPlant) { finding.Skipped = "kleine Vegetation (Pilze, Sträucher, Blumen, Gräser; Owner 5.12.2026)"; continue; }
                if (reach == float.MaxValue) { finding.Skipped = "außerhalb des Prüfbereichs (über 300 m)"; continue; }
                if (material == null) { finding.Faults.Add("kein Material"); continue; }
                if (EffectShaders.Any(s => material.shader.name.IndexOf(s, StringComparison.Ordinal) >= 0))
                { finding.Skipped = "Effekt (" + material.shader.name + ")"; continue; }
                block.Clear();
                if (renderer.HasPropertyBlock())
                {
                    renderer.GetPropertyBlock(block, slot);
                    if (block.isEmpty) renderer.GetPropertyBlock(block);
                }
                if (!JudgeTexture(material, block, shape, slot, tier, finding))
                { finding.Skipped = "transparent ohne Textur (" + material.shader.name + ")"; continue; }
                if (geometry != null) finding.Faults.Insert(0, geometry);
            }
            return findings;
        }

        // GetComponent returns a fake null in the Editor, so no ?. on its result.
        private static Mesh MeshOf(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            return filter != null ? filter.sharedMesh : null;
        }

        /// <summary>
        /// Judge every colour layer the material's shader actually samples; the surface fails when any layer fails.
        /// Returns false when a transparent material has no colour texture (a glow or indicator, not a surface).
        /// </summary>
        private static bool JudgeTexture(Material material, MaterialPropertyBlock block, MeshShape shape, int slot, SurfaceTier tier, SurfaceFinding finding)
        {
            // A slot's own measurement counts even when it is zero (collapsed UVs); only a slot without UVs falls back.
            float uvPerMetre = shape.SubmeshUvPerMetre != null && slot < shape.SubmeshUvPerMetre.Length && shape.SubmeshUvPerMetre[slot] >= 0f
                ? shape.SubmeshUvPerMetre[slot] : shape.Readable ? shape.UvPerMetre : -1f;
            var candidates = new List<Candidate>();
            Texture normalMap = null;
            Shader shader = material.shader;
            bool ground = shader.name == "ARE/World/Schneeasche";
            float metres = 0f;
            if (material.HasProperty("_Metres")) metres = !block.isEmpty && block.HasFloat("_Metres") ? block.GetFloat("_Metres") : material.GetFloat("_Metres");
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                if (shader.GetPropertyType(i) != ShaderPropertyType.Texture || shader.GetPropertyTextureDimension(i) != TextureDimension.Tex2D) continue;
                // Hidden slots such as URP's _MainTex alias are not sampled by the shader and may hold stale textures.
                if ((shader.GetPropertyFlags(i) & ShaderPropertyFlags.HideInInspector) != 0) continue;
                string name = shader.GetPropertyName(i);
                Texture texture = !block.isEmpty && block.HasTexture(name) ? block.GetTexture(name) : material.GetTexture(name);
                if (texture == null) continue;
                if ((shader.GetPropertyFlags(i) & ShaderPropertyFlags.Normal) != 0 || name.IndexOf("Normal", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("Bump", StringComparison.OrdinalIgnoreCase) >= 0 || IsNormalImport(texture))
                {
                    if (name == "_DetailNormalMap" || !Uses(material, "_NORMALMAP")) continue;
                    finding.NormalMap = true;
                    if (normalMap == null || texture.width * texture.height > normalMap.width * normalMap.height) normalMap = texture;
                    continue;
                }
                if (Auxiliary.Contains(name)) continue;
                // The ash ground samples its village earth only with ARE_VILLAGE_EARTH; its mask is mapped in world metres.
                if (ground && name == "_VillageEarth" && !material.IsKeywordEnabled("ARE_VILLAGE_EARTH")) continue;
                Vector2 tiling = material.GetTextureScale(name);
                if (!block.isEmpty && block.HasVector(name + "_ST")) { Vector4 st = block.GetVector(name + "_ST"); tiling = new Vector2(st.x, st.y); }
                // Every sampled binding counts: one image bound twice with different tiling is judged twice.
                candidates.Add(new Candidate { Texture = texture, Property = name, Tiling = tiling, Metres = ground && name == "_Mask" ? metres : metres > 0f && !ground ? metres : 0f });
            }
            // The painted ash is a global texture, sampled only in the BORDERLAND_PAINT branch (neither local keyword on), 16 m per repeat.
            if (ground && Shader.IsKeywordEnabled("ARE_BORDERLAND_PAINT") && !material.IsKeywordEnabled("ARE_VILLAGE_EARTH") && !material.IsKeywordEnabled("ARE_CLEFT_STONE"))
            {
                Texture painting = Shader.GetGlobalTexture("_AREAshPainting");
                if (painting != null)
                    candidates.Add(new Candidate { Texture = painting, Property = "_AREAshPainting", Tiling = Vector2.one, Metres = 16f });
            }
            if (candidates.Count == 0)
            {
                if (IsTransparent(material)) return false;
                finding.Faults.Add("keine Textur: nur Flachfarbe (" + shader.name + ")");
                return true;
            }
            bool cutout = IsCutout(material);
            float tint = TintLuminance(material, block);
            TextureContent relief = normalMap != null ? TextureAudit.Measure(normalMap, false, true) : default;
            if (relief.Read)
            {
                // The normal map's strength scales its relief: 0.25 shows a quarter of the slopes.
                if (material.HasProperty("_BumpScale")) relief.Contrast *= Mathf.Abs(material.GetFloat("_BumpScale"));
                finding.NormalRelief = Mathf.Round(relief.Contrast * 1000f) / 1000f;
            }
            // A tiled detail albedo map gives close-up structure on top of a wide base map, but only when the shader uses it.
            float detailDensity = 0f;
            Texture detail = material.HasProperty("_DetailAlbedoMap") ? material.GetTexture("_DetailAlbedoMap") : null;
            if (detail != null && uvPerMetre > 0f && (Uses(material, "_DETAIL_MULX2") || Uses(material, "_DETAIL_SCALED"))
                && TextureAudit.RelativeContrast(TextureAudit.Measure(detail)) >= TextureAudit.MinimumContrast)
            {
                // Only a detail layer that itself carries structure earns density credit; a flat one adds nothing.
                Vector2 tile = material.GetTextureScale("_DetailAlbedoMap");
                detailDensity = uvPerMetre * Mathf.Sqrt((float)detail.width * detail.height) * Mathf.Sqrt(Mathf.Abs(tile.x * tile.y));
            }
            List<string> worst = null; Candidate chosen = default; TextureContent chosenContent = default; float chosenDensity = 0;
            foreach (var candidate in candidates)
            {
                TextureContent content = TextureAudit.Measure(candidate.Texture, cutout);
                float texels = Mathf.Sqrt((float)candidate.Texture.width * candidate.Texture.height);
                float density = candidate.Metres > 0f ? texels / candidate.Metres
                    : uvPerMetre >= 0f ? uvPerMetre * texels * Mathf.Sqrt(Mathf.Abs(candidate.Tiling.x * candidate.Tiling.y)) : -1f;
                if (density >= 0f) density = Mathf.Max(density, detailDensity);
                List<string> faults = TextureAudit.TextureFaults(content, tint, density, tier, relief);
                string prefix = candidates.Count > 1 ? candidate.Texture.name + ": " : "";
                foreach (string fault in faults) finding.Faults.Add(prefix + fault);
                if (worst == null || faults.Count > worst.Count)
                { worst = faults; chosen = candidate; chosenContent = content; chosenDensity = density; }
            }
            finding.Texture = chosen.Texture.name + " (" + chosen.Property + ")" + (candidates.Count > 1 ? " +" + (candidates.Count - 1) + " Schichten" : "");
            finding.TextureWidth = chosenContent.Width; finding.TextureHeight = chosenContent.Height;
            finding.Effective = chosenContent.EffectiveSize; finding.Contrast = Mathf.Round(TextureAudit.RelativeContrast(chosenContent) * 1000f) / 1000f;
            finding.TexelsPerMetre = chosenDensity < 0f ? -1f : Round(chosenDensity);
#if UNITY_EDITOR
            finding.TexturePath = UnityEditor.AssetDatabase.GetAssetPath(chosen.Texture);
            if (UnityEditor.AssetImporter.GetAtPath(finding.TexturePath) is UnityEditor.TextureImporter importer)
            {
                importer.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                var android = importer.GetPlatformTextureSettings("Android");
                finding.TextureSource = "Quelle " + sw + "x" + sh + (android.overridden ? ", Android max " + android.maxTextureSize : ", max " + importer.maxTextureSize);
            }
#endif
            return true;
        }

        /// <summary>A shader feature the shader declares counts only when the material enables it; undeclared ones are always on.</summary>
        private static bool Uses(Material material, string keyword)
        {
            LocalKeyword local = material.shader.keywordSpace.FindKeyword(keyword);
            return !local.isValid || material.IsKeywordEnabled(local);
        }

        private static bool IsCutout(Material material) =>
            material.renderQueue >= 2450 && material.renderQueue < 3000 || (material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > .5f);

        private static bool IsNormalImport(Texture texture)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetImporter.GetAtPath(UnityEditor.AssetDatabase.GetAssetPath(texture)) is UnityEditor.TextureImporter importer
                && importer.textureType == UnityEditor.TextureImporterType.NormalMap;
#else
            return false;
#endif
        }

        /// <summary>
        /// Transparent by the material's surface type (URP's _Surface), not by its queue alone: an opaque floor drawn late
        /// stays a surface.
        /// </summary>
        private static bool IsTransparent(Material material) =>
            material.HasProperty("_Surface") ? material.GetFloat("_Surface") > .5f : material.renderQueue >= 3000;

        /// <summary>Colour tint multiplied onto the texture (a renderer's property block wins): a dark tint hides structure.</summary>
        private static float TintLuminance(Material material, MaterialPropertyBlock block)
        {
            string property = material.HasProperty("_BaseColor") ? "_BaseColor" : material.HasProperty("_Color") ? "_Color" : null;
            if (property == null) return 1f;
            Color c = !block.isEmpty && block.HasColor(property) ? block.GetColor(property) : material.GetColor(property);
            return Mathf.Clamp01(.2126f * Mathf.Clamp01(c.r) + .7152f * Mathf.Clamp01(c.g) + .0722f * Mathf.Clamp01(c.b));
        }

        private static readonly Regex Numbering = new Regex(@"(\s*\(Clone\)|[\s_\-]*\(?-?\d+\)?)$", RegexOptions.Compiled);

        /// <summary>Label without clone marks and trailing numbering, so that repeated pieces form one row.</summary>
        public static string GroupOf(string label)
        {
            string group = label ?? "";
            for (int i = 0; i < 6; i++)
            {
                string shorter = Numbering.Replace(group, "");
                if (shorter == group || shorter.Length == 0) break;
                group = shorter;
            }
            return group;
        }

        private static float Round(float value) => value >= float.MaxValue / 8f ? -1f : Mathf.Round(value * 10f) / 10f;

        private static string TierName(SurfaceTier tier) => tier == SurfaceTier.Main ? "Hauptweg/nah (1024)" : tier == SurfaceTier.Side ? "Nebenweg/klein (512)" : "Ferne (256)";

        private static string _runId;
        /// <summary>Id of the current audit run; every area of one test run shares it.</summary>
        public static string RunId => _runId ??= NewRunId();

        /// <summary>Begin a new run: called once per test run, so a later run never inherits an earlier id (also without domain reload).</summary>
        public static void StartRun() => _runId = NewRunId();

        private static string NewRunId() => DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " UTC";

        /// <summary>Where the reports go: ASHEN_TEXTURE_AUDIT_OUTPUT, else Logs/TextureAudit beside Assets (ignored by Git).</summary>
        public static string OutputFolder()
        {
            string folder = Environment.GetEnvironmentVariable("ASHEN_TEXTURE_AUDIT_OUTPUT");
            if (string.IsNullOrEmpty(folder)) folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "TextureAudit");
            Directory.CreateDirectory(folder);
            return folder;
        }

        /// <summary>Write the area report (Markdown and JSON) and refresh the index over all areas; returns the Markdown path.</summary>
        public static string Write(AuditReport report)
        {
            string folder = OutputFolder();
            File.WriteAllText(Path.Combine(folder, report.Area + ".json"), JsonUtility.ToJson(report, true));
            string path = Path.Combine(folder, report.Area + ".md");
            File.WriteAllText(path, Markdown(report));
            WriteIndex(folder, report.Run);
            return path;
        }

        public static string Markdown(AuditReport report)
        {
            var md = new StringBuilder();
            md.AppendLine("# Textur-Audit: " + report.Title + " (" + report.Area + ")").AppendLine();
            md.AppendLine("Stand " + report.Utc + " · Unity " + report.Unity + (report.BuildTarget != null ? " · Ziel " + report.BuildTarget : "") +
                " · private Kunst " + (report.PrivateArt ? "geladen" : "fehlt (öffentlicher Ersatz)"));
            md.AppendLine().AppendLine("Regel (Owner, 5.12.2026): Hauptwege, Wände, nahe zentrale Objekte und Figuren ≥ 1024², Nebenwege und kleine Dinge ≥ 512², ferne Flächen ≥ 256². " +
                "Zusätzlich: echtes Detail mindestens halbe Stufengröße, relativer Kontrast ≥ " + TextureAudit.Format(TextureAudit.MinimumContrast) + " (Farbkontrast und Normal-Map-Relief zusammen)" +
                ", Texeldichte ≥ 128/64/32 px/m (6,5-m-Spielkamera auf dem Tab A9), keine Platzhalter-Grundkörper, Blockformen oder kantig gestuften Rundungen " +
                "(≤ 15°/22,5°/30° je Facette; Fasen und Achtecke ab 44° gelten als gewollte Kanten). Kleine Vegetation (Pilze, Sträucher, Blumen, Gräser, Farne, Moos bis 3,5 m) ist ausgenommen, der Boden selbst nicht (Owner, 5.12.2026).");
            md.AppendLine().AppendLine(report.Note + " Lauf: " + report.Run + "." +
                (report.UnresolvedExits.Count > 0 ? " Vom Ankunftsort nicht erreichbare Ausgänge (z. B. hinter geschlossenen Toren): " + string.Join(", ", report.UnresolvedExits) + "." : "")).AppendLine();
            md.AppendLine("**Ergebnis: " + report.Failed + " von " + report.Surfaces + " sichtbaren Flächen bestehen nicht** " +
                "(Hauptweg/nah " + report.MainFailed + " · Nebenweg/klein " + report.SideFailed + " · Ferne " + report.FarFailed + "); " +
                report.Skipped + " nicht bewertet (Effekte, Signale, kleine Vegetation, transparente Flächen ohne Textur).").AppendLine();
            foreach (SurfaceTier tier in new[] { SurfaceTier.Main, SurfaceTier.Side, SurfaceTier.Far })
            {
                var rows = Rows(report.Findings.Where(f => f.Failed && f.Tier == tier));
                if (rows.Count == 0) continue;
                md.AppendLine("## Nacharbeit – " + TierName(tier)).AppendLine();
                md.AppendLine("| Objekt (in) | Anzahl | Gründe | Texturen | Mesh | Abstand Weg / Route |");
                md.AppendLine("|---|---:|---|---|---|---|");
                foreach (var row in rows)
                {
                    var f = row.First();
                    var textures = row.Where(x => x.Faults.Count > 0).GroupBy(x => x.Material).Select(m =>
                    {
                        var t = m.First();
                        return t.Texture == null ? t.Material + ": keine Textur" : t.Material + ": " + t.Texture + " " + t.TextureWidth + "x" + t.TextureHeight + ", Detail " + t.Effective +
                            ", Kontrast " + TextureAudit.Format(t.Contrast) + (t.NormalMap ? ", Normal Map Relief " + TextureAudit.Format(t.NormalRelief) : ", ohne Normal Map") +
                            (t.TexelsPerMetre > 0 ? ", " + t.TexelsPerMetre + " px/m" : "") +
                            (string.IsNullOrEmpty(t.TextureSource) ? "" : ", " + t.TextureSource) + (string.IsNullOrEmpty(t.TexturePath) ? "" : " `" + t.TexturePath + "`");
                    });
                    md.AppendLine("| " + Cell(f.Group + (f.Root != f.Group ? " (" + f.Root + ")" : "")) + " | " + Objects(row) + " | " +
                        Cell(string.Join("; ", row.SelectMany(x => x.Faults).Distinct())) + " | " + Cell(string.Join("<br>", textures)) + " | " +
                        Cell(f.Mesh + " (" + f.Triangles + " Dreiecke" + (f.Facet > 0 ? ", Facetten " + TextureAudit.Format(f.Facet) + "°" : "") + ")") + " | " +
                        Metres(row.Min(x => x.Reach)) + " / " + Metres(row.Min(x => x.Route)) + " |");
                }
                md.AppendLine();
            }
            var passed = Rows(report.Findings.Where(f => f.Skipped == null && !f.Failed));
            if (passed.Count > 0)
            {
                md.AppendLine("## Bestanden").AppendLine();
                foreach (var row in passed)
                {
                    var f = row.First();
                    md.AppendLine("- " + f.Group + " ×" + Objects(row) + " – " + TierName(f.Tier) + ", " + (f.Texture ?? "") + " " + f.TextureWidth + "x" + f.TextureHeight);
                }
                md.AppendLine();
            }
            var skipped = Rows(report.Findings.Where(f => f.Skipped != null));
            if (skipped.Count > 0)
            {
                md.AppendLine("## Nicht bewertet").AppendLine();
                foreach (var row in skipped) md.AppendLine("- " + row.First().Group + " ×" + Objects(row) + " – " + row.First().Skipped);
            }
            return md.ToString();
        }

        /// <summary>One row per object kind (label and mesh); its material slots are listed inside the row.</summary>
        private static List<IGrouping<string, SurfaceFinding>> Rows(IEnumerable<SurfaceFinding> findings) =>
            findings.GroupBy(f => f.Group + "|" + f.Mesh).OrderByDescending(Objects).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();

        private static int Objects(IEnumerable<SurfaceFinding> row) => row.Select(f => f.Object).Distinct().Count();

        private static string Cell(string text) => (text ?? "").Replace("|", "/").Replace("\n", " ");
        private static string Metres(float value) => value < 0 ? "–" : TextureAudit.Format(value) + " m";

        /// <summary>
        /// Overview of the current run (the run of the report just written), rebuilt from the JSON reports in the folder;
        /// reports of earlier runs are listed apart, so a partial run never looks complete.
        /// </summary>
        private static void WriteIndex(string folder, string run)
        {
            var reports = new List<AuditReport>();
            foreach (string file in Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.Ordinal))
            {
                try
                {
                    var r = JsonUtility.FromJson<AuditReport>(File.ReadAllText(file));
                    if (r != null && !string.IsNullOrEmpty(r.Area)) reports.Add(r);
                }
                catch (Exception) { }
            }
            var md = new StringBuilder("# Textur-Audit – Übersicht\n\nLauf " + run + "\n\n| Gebiet | nicht bestanden | Flächen | Hauptweg/nah | Nebenweg/klein | Ferne | private Kunst | Stand |\n|---|---:|---:|---:|---:|---:|---|---|\n");
            foreach (var r in reports.Where(r => r.Run == run))
                md.Append("| [" + r.Title + "](" + r.Area + ".md) | " + r.Failed + " | " + r.Surfaces + " | " + r.MainFailed + " | " + r.SideFailed + " | " + r.FarFailed +
                    " | " + (r.PrivateArt ? "ja" : "nein") + " | " + r.Utc + " |\n");
            var older = reports.Where(r => r.Run != run).ToList();
            if (older.Count > 0)
            {
                md.Append("\n## Ältere Berichte (nicht Teil dieses Laufs)\n\n");
                foreach (var r in older) md.Append("- [" + r.Title + "](" + r.Area + ".md) – Lauf " + (r.Run ?? "unbekannt") + "\n");
            }
            File.WriteAllText(Path.Combine(folder, "README.md"), md.ToString());
        }

        /// <summary>Short failure message for the test runner: totals and the largest rework groups.</summary>
        public static string Summary(AuditReport report, string path)
        {
            var text = new StringBuilder();
            text.Append(report.Title + ": " + report.Failed + " von " + report.Surfaces + " Flächen bestehen nicht (Hauptweg/nah " + report.MainFailed +
                ", Nebenweg/klein " + report.SideFailed + ", Ferne " + report.FarFailed + "). Bericht: " + path);
            var groups = report.Findings.Where(f => f.Failed).GroupBy(f => f.Group)
                .OrderBy(g => g.Max(f => (int)f.Tier) == 1024 ? 0 : 1).ThenByDescending(Objects).Take(15);
            foreach (var row in groups)
                text.Append("\n- " + row.Key + " ×" + Objects(row) + " [" + row.Max(f => (int)f.Tier) + "]: " + string.Join("; ", row.SelectMany(f => f.Faults).Distinct().Take(2)));
            return text.ToString();
        }
    }
}
