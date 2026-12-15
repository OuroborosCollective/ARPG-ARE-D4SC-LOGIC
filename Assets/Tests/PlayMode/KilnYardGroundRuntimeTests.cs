using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Issue #308 (owner's stream of Play 1.0.3): "Brennerhof: der Held läuft in grauer Leere, die Umgebung fehlt." The rules
    /// let the hero walk wherever <see cref="KilnLayout"/> says he can stand; the picture has to show ground there. This
    /// measures the drawn triangles themselves, not bounds: a yard that is one big box of bounds can still be full of holes.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>The drawn, upward facing triangles of a scene, sorted into squares so a place finds its own few.</summary>
        private sealed class DrawnGround
        {
            private const float Square = 2f;
            private readonly Dictionary<long, List<int>> _squares = new Dictionary<long, List<int>>();
            private readonly List<Vector3> _corners = new List<Vector3>();
            /// <summary>Triangles too wide for the squares (a yard-wide ground plate): every place asks them as well.</summary>
            private readonly List<int> _broad = new List<int>();
            public int Triangles => _corners.Count / 3;

            private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<List<int>> _indices = new List<List<int>>();
            /// <summary>Meshes whose triangles could not be read at all; a hole behind one of them is no proof.</summary>
            public readonly List<string> Unread = new List<string>();

            public void Add(MeshRenderer renderer)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                Mesh mesh = filter ? filter.sharedMesh : null;
                if (mesh == null) return;
                // Imported meshes are not CPU-readable in Play Mode; the texture audit's reader takes them from the GPU buffers.
                if (!TextureAudit.ReadMesh(mesh, _vertices, _uvs, _indices)) { Unread.Add(mesh.name); return; }
                Matrix4x4 world = renderer.localToWorldMatrix;
                // A face looking down is drawn from above only by a material that draws both sides.
                bool bothSides = renderer.sharedMaterials.Any(m => m != null && m.HasProperty("_Cull") && Mathf.Approximately(m.GetFloat("_Cull"), 0f));
                foreach (List<int> indices in _indices)
                    for (int i = 0; i + 2 < indices.Count; i += 3)
                    {
                        Vector3 a = world.MultiplyPoint3x4(_vertices[indices[i]]), b = world.MultiplyPoint3x4(_vertices[indices[i + 1]]),
                            c = world.MultiplyPoint3x4(_vertices[indices[i + 2]]);
                        Vector3 normal = Vector3.Cross(b - a, c - a);
                        // Ground is what one can stand on and see from above: steeper than about 60 degrees is a wall, and a face
                        // looking down is culled unless its material draws both sides.
                        if (normal.sqrMagnitude < 1e-10f) continue;
                        float up = normal.normalized.y;
                        if (up < .5f && !(bothSides && up < -.5f)) continue;
                        int index = _corners.Count;
                        _corners.Add(a); _corners.Add(b); _corners.Add(c);
                        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x) / Square), x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x, c.x) / Square);
                        int z0 = Mathf.FloorToInt(Mathf.Min(a.z, b.z, c.z) / Square), z1 = Mathf.FloorToInt(Mathf.Max(a.z, b.z, c.z) / Square);
                        if ((x1 - x0 + 1L) * (z1 - z0 + 1L) > 4096) { _broad.Add(index); continue; }
                        for (int x = x0; x <= x1; x++)
                            for (int z = z0; z <= z1; z++)
                            {
                                if (!_squares.TryGetValue(Key(x, z), out var list)) _squares[Key(x, z)] = list = new List<int>();
                                list.Add(index);
                            }
                    }
            }

            private IEnumerable<float> SurfacesAt(float x, float z)
            {
                _squares.TryGetValue(Key(Mathf.FloorToInt(x / Square), Mathf.FloorToInt(z / Square)), out var list);
                foreach (int index in (list ?? (IEnumerable<int>)System.Array.Empty<int>()).Concat(_broad))
                {
                    Vector3 a = _corners[index], b = _corners[index + 1], c = _corners[index + 2];
                    float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d, w = 1f - u - v;
                    if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue;
                    yield return u * a.y + v * b.y + w * c.y;
                }
            }

            /// <summary>The drawn surface straight above or below a place that lies nearest to the given height.</summary>
            public bool TryNearest(float x, float z, float height, out float surface)
            {
                surface = float.NaN; float best = float.MaxValue;
                foreach (float y in SurfacesAt(x, z))
                    if (Mathf.Abs(y - height) < best) { best = Mathf.Abs(y - height); surface = y; }
                return best < float.MaxValue;
            }

            /// <summary>Whether any drawn surface at a place lies between two heights. Where plates overlap, the nearest one
            /// need not be the one inside the band.</summary>
            public bool AnyBetween(float x, float z, float low, float high) { return SurfacesAt(x, z).Any(y => y >= low && y <= high); }
        }

        [Test]
        public void DrawnGroundFindsTheSurfaceUnderAPlaceAndTheHoleBesideIt()
        {
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            try
            {
                plate.transform.position = new Vector3(10f, 1.95f, 20f); plate.transform.localScale = new Vector3(2f, .1f, 2f);
                wall.transform.position = new Vector3(14f, 2f, 20f); // a quad stands upright: a wall, no ground
                var ground = new DrawnGround();
                ground.Add(plate.GetComponent<MeshRenderer>()); ground.Add(wall.GetComponent<MeshRenderer>());
                Assert.IsTrue(ground.TryNearest(10.4f, 20.3f, 2.1f, out float top), "the plate lies under the place");
                Assert.AreEqual(2f, top, .001f, "the plate's upper face is the nearer one from above");
                Assert.IsFalse(ground.TryNearest(12.5f, 20f, 2f, out _), "beside the plate there is nothing to stand on");
                Assert.IsFalse(ground.TryNearest(14f, 20f, 2f, out _), "an upright wall is no ground");
                // The cube's underside looks down and its material draws one side: only the upper face is ground.
                Assert.IsFalse(ground.AnyBetween(10.4f, 20.3f, 1.85f, 1.95f), "a face seen only from below is no ground");
                Assert.IsTrue(ground.AnyBetween(10.4f, 20.3f, 1.1f, 2.45f), "the plate lies within reach of feet at 2.0 m");
                // A plate as wide as a region stays ground everywhere on it.
                plate.transform.position = new Vector3(0f, -.05f, 0f); plate.transform.localScale = new Vector3(400f, .1f, 400f);
                var wide = new DrawnGround(); wide.Add(plate.GetComponent<MeshRenderer>());
                Assert.IsTrue(wide.TryNearest(150.5f, -120.5f, 0f, out float far) && Mathf.Abs(far) < .001f, "a plate wider than the squares is still found");
            }
            finally { Object.DestroyImmediate(plate); Object.DestroyImmediate(wall); }
        }

        [UnityTest, Timeout(900000), Category("PrivateArt")]
        public IEnumerator TheBrennerhofShowsGroundUnderEveryPlaceTheHeroCanReach()
        {
            RequirePrivateArt("EntryKilnWorld");
            _runtime.enabled = false;
            ArrangeCryptKill(); CollectCryptLoot(); MoveStory(0, 24000);
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
            Assert.IsTrue(WalkCourt(39375, KilnYard.SideGateZmm, 650, 400), "the side gate is reachable on foot");
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
            Assert.IsTrue(Game.InKilnYard, "the side gate leads into the Brennerhof");
            _runtime.enabled = true;
            for (int frame = 0; frame < 8; frame++) yield return null;
            _runtime.enabled = false;

            // What is drawn: every enabled mesh of the scene but the hero's own and loose small things (vases, shards, finds).
            Transform hero = Find("Wanderer").transform;
            var ground = new DrawnGround();
            int pieces = 0; var broken = new List<string>();
            foreach (var root in _scene.GetRootGameObjects())
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!renderer.enabled || renderer.transform.IsChildOf(hero)) continue;
                    if (renderer.sharedMaterials.Length == 0 || renderer.sharedMaterials.Any(m => m == null || m.shader == null || m.shader.name == "Hidden/InternalErrorShader"))
                        broken.Add(Path(renderer.transform));
                    Bounds b = renderer.bounds;
                    if (b.size.x < .6f && b.size.z < .6f) continue;
                    ground.Add(renderer); pieces++;
                }
            Assert.IsEmpty(broken, broken.Count + " drawn pieces of the Brennerhof have no working material: " + string.Join("; ", broken.Take(8)));

            // Where the hero can get to: every free cell of the yard that a walk from the south gate reaches.
            int columns = KilnLayout.Columns, rows = KilnLayout.RowCount;
            var reached = new bool[columns * rows];
            var queue = new Queue<int>();
            int startColumn = (int)((KilnLayout.SpawnXmm - KilnLayout.MinXmm) / KilnLayout.CellMm), startRow = (int)((KilnLayout.SpawnZmm - KilnLayout.MinZmm) / KilnLayout.CellMm);
            long CentreX(int column) => KilnLayout.MinXmm + column * KilnLayout.CellMm + KilnLayout.CellMm / 2;
            long CentreZ(int row) => KilnLayout.MinZmm + row * KilnLayout.CellMm + KilnLayout.CellMm / 2;
            Assert.IsTrue(KilnLayout.CanStand(CentreX(startColumn), CentreZ(startRow)), "the hero can stand where he steps in");
            reached[startRow * columns + startColumn] = true; queue.Enqueue(startRow * columns + startColumn);
            while (queue.Count > 0)
            {
                int cell = queue.Dequeue(), column = cell % columns, row = cell / columns;
                for (int side = 0; side < 4; side++)
                {
                    int c = column + (side == 0 ? 1 : side == 1 ? -1 : 0), r = row + (side == 2 ? 1 : side == 3 ? -1 : 0);
                    if (c < 0 || r < 0 || c >= columns || r >= rows || reached[r * columns + c] || !KilnLayout.CanStand(CentreX(c), CentreZ(r))) continue;
                    reached[r * columns + c] = true; queue.Enqueue(r * columns + c);
                }
            }

            // One place per metre. Ground counts when a drawn surface lies within reach of the height the rules put the hero's
            // feet at: at most 0.45 m above it (he would wade) or 0.9 m below it (he would float).
            int places = 0; float worstBelow = 0f, worstAbove = 0f;
            var holes = new List<string>(); var off = new List<string>();
            for (int row = 0; row < rows; row += 4)
                for (int column = 0; column < columns; column += 4)
                {
                    if (!reached[row * columns + column]) continue;
                    places++;
                    long xMm = CentreX(column), zMm = CentreZ(row);
                    float x = xMm * .001f, z = zMm * .001f, feet = KilnLayout.HeightMm(xMm, zMm) * .001f;
                    if (!ground.TryNearest(x, z, feet, out float surface)) { holes.Add("(" + x.ToString("F1") + ", " + z.ToString("F1") + ")"); continue; }
                    float gap = surface - feet;
                    worstAbove = Mathf.Max(worstAbove, gap); worstBelow = Mathf.Min(worstBelow, gap);
                    if (!ground.AnyBetween(x, z, feet - .9f, feet + .45f)) off.Add("(" + x.ToString("F1") + ", " + z.ToString("F1") + ") " + gap.ToString("F2") + " m");
                }
            Debug.Log("KILN GROUND places " + places + " pieces " + pieces + " triangles " + ground.Triangles + " holes " + holes.Count + " off " + off.Count + " unread " + ground.Unread.Count +
                " nearest surface from " + worstBelow.ToString("F2") + " m below to " + worstAbove.ToString("F2") + " m above the feet");
            Assert.Greater(places, 500, "the yard is a place of some size");
            string unread = ground.Unread.Count == 0 ? "" : " (" + ground.Unread.Count + " meshes could not be read: " + string.Join(", ", ground.Unread.Distinct().Take(6)) + ")";
            Assert.IsEmpty(holes, holes.Count + " of " + places + " places the hero can reach have nothing drawn under them: " + string.Join(" ", holes.Take(20)) + unread);
            Assert.IsEmpty(off, off.Count + " of " + places + " places have their ground far from the hero's feet: " + string.Join("; ", off.Take(20)));
        }
    }
}
