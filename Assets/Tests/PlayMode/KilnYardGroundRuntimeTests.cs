using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Rendering;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Issue #308 (owner's stream of Play 1.0.3): "Brennerhof: der Held läuft in grauer Leere, die Umgebung fehlt." The rules
    /// let the hero walk where <see cref="ArenaSimulation.CanStand"/> allows him to stand; the picture has to show ground there. This
    /// measures the drawn triangles themselves, not bounds: a yard that is one big box of bounds can still be full of holes.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>The triangles of a scene that can face the ground probe from above, sorted into squares so a place finds its own few.</summary>
        private sealed class DrawnGround
        {
            private const float Square = 2f;
            private readonly Dictionary<long, List<int>> _squares = new Dictionary<long, List<int>>();
            private readonly List<int> _wideTriangles = new List<int>();
            private readonly List<Vector3> _corners = new List<Vector3>();
            public int Triangles => _corners.Count / 3;
            public int Pieces { get; private set; }
            public readonly List<string> BrokenMaterials = new List<string>();

            private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<List<int>> _indices = new List<List<int>>();
            /// <summary>Meshes whose triangles could not be read at all; a hole behind one of them is no proof.</summary>
            public readonly List<string> Unread = new List<string>();

            public void Add(MeshRenderer renderer)
            {
                var materials = renderer.sharedMaterials;
                if (materials.Length == 0 || materials.Any(m => m == null || m.shader == null || m.shader.name == "Hidden/InternalErrorShader"))
                {
                    BrokenMaterials.Add(Path(renderer.transform));
                    return;
                }
                Bounds bounds = renderer.bounds;
                if (bounds.size.x < .6f && bounds.size.z < .6f) return;
                Pieces++;
                var filter = renderer.GetComponent<MeshFilter>();
                Mesh mesh = filter ? filter.sharedMesh : null;
                if (mesh == null) return;
                // Imported meshes are not CPU-readable in Play Mode; the texture audit's reader takes them from the GPU buffers.
                if (!TextureAudit.ReadMesh(mesh, _vertices, _uvs, _indices)) { Unread.Add(mesh.name); return; }
                Matrix4x4 world = renderer.localToWorldMatrix;
                for (int submesh = 0; submesh < _indices.Count && submesh < materials.Length; submesh++)
                {
                    var material = materials[submesh];
                    // URP exposes the render face as _Cull. Keep the geometric audit for custom shaders
                    // that do not expose their pass state; Standard has a fixed back-face cull.
                    var cull = material.HasProperty("_Cull") ? (CullMode)material.GetFloat("_Cull") :
                        material.shader.name == "Standard" ? CullMode.Back : CullMode.Off;
                    List<int> indices = _indices[submesh];
                    for (int i = 0; i + 2 < indices.Count; i += 3)
                    {
                        Vector3 a = world.MultiplyPoint3x4(_vertices[indices[i]]), b = world.MultiplyPoint3x4(_vertices[indices[i + 1]]),
                            c = world.MultiplyPoint3x4(_vertices[indices[i + 2]]);
                        Vector3 normal = Vector3.Cross(b - a, c - a);
                        if (normal.sqrMagnitude < 1e-10f) continue;
                        float slope = normal.normalized.y;
                        if (Mathf.Abs(slope) < .5f || (slope < 0f && cull == CullMode.Back) ||
                            (slope > 0f && cull == CullMode.Front)) continue;
                        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x) / Square), x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x, c.x) / Square);
                        int z0 = Mathf.FloorToInt(Mathf.Min(a.z, b.z, c.z) / Square), z1 = Mathf.FloorToInt(Mathf.Max(a.z, b.z, c.z) / Square);
                        // Exclude kilometre-scale backdrop geometry. A floor spanning the 137 m yard can
                        // still cover thousands of bins, so check wide floor faces without duplicating them.
                        if ((x1 - x0) * Square >= 1000f || (z1 - z0) * Square >= 1000f) continue;
                        int index = _corners.Count;
                        _corners.Add(a); _corners.Add(b); _corners.Add(c);
                        if ((x1 - x0 + 1L) * (z1 - z0 + 1L) > 4096)
                        {
                            _wideTriangles.Add(index);
                            continue;
                        }
                        for (int x = x0; x <= x1; x++)
                            for (int z = z0; z <= z1; z++)
                            {
                                if (!_squares.TryGetValue(Key(x, z), out var list)) _squares[Key(x, z)] = list = new List<int>();
                                list.Add(index);
                            }
                    }
                }
            }

            /// <summary>The drawn surface straight above or below a place that lies nearest to the given height.</summary>
            public bool TryNearest(float x, float z, float height, out float surface)
            {
                surface = float.NaN;
                float best = float.MaxValue;
                if (_squares.TryGetValue(Key(Mathf.FloorToInt(x / Square), Mathf.FloorToInt(z / Square)), out var list))
                    FindNearest(list, x, z, height, ref best, ref surface);
                FindNearest(_wideTriangles, x, z, height, ref best, ref surface);
                return best < float.MaxValue;
            }

            private void FindNearest(List<int> candidates, float x, float z, float height, ref float best, ref float surface)
            {
                foreach (int index in candidates)
                {
                    Vector3 a = _corners[index], b = _corners[index + 1], c = _corners[index + 2];
                    float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d, w = 1f - u - v;
                    if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue;
                    float y = u * a.y + v * b.y + w * c.y;
                    if (Mathf.Abs(y - height) < best) { best = Mathf.Abs(y - height); surface = y; }
                }
            }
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
            }
            finally { Object.DestroyImmediate(plate); Object.DestroyImmediate(wall); }
        }

        [Test]
        public void DrawnGroundRejectsMeshesWithoutMaterialSlots()
        {
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var renderer = plate.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = System.Array.Empty<Material>();
                var ground = new DrawnGround();
                ground.Add(renderer);
                Assert.AreEqual(1, ground.BrokenMaterials.Count, "the renderer must be reported as broken");
                Assert.IsFalse(ground.TryNearest(0f, 0f, .5f, out _), "a mesh without a material cannot prove visible ground");
            }
            finally { Object.DestroyImmediate(plate); }
        }

        [Test]
        public void DrawnGroundFindsWideFloorTriangles()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                floor.transform.localScale = new Vector3(137f, .1f, 136f);
                var ground = new DrawnGround();
                ground.Add(floor.GetComponent<MeshRenderer>());
                Assert.IsTrue(ground.TryNearest(40f, -20f, .1f, out float surface), "a floor can span the entire yard");
                Assert.AreEqual(.05f, surface, .001f);
            }
            finally { Object.DestroyImmediate(floor); }
        }

        [Test]
        public void DrawnGroundOnlyCountsBackFacesWhenTheMaterialRendersThem()
        {
            var floor = new GameObject("Downward-facing floor");
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f), new Vector3(0f, 0f, 1f) },
                triangles = new[] { 0, 1, 2 }
            };
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            try
            {
                floor.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = floor.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                material.SetFloat("_Cull", (float)CullMode.Back);
                var oneSided = new DrawnGround();
                oneSided.Add(renderer);
                Assert.IsFalse(oneSided.TryNearest(0f, 0f, .1f, out _), "a downward-facing quad is culled from above");
                material.SetFloat("_Cull", (float)CullMode.Off);
                var twoSided = new DrawnGround();
                twoSided.Add(renderer);
                Assert.IsTrue(twoSided.TryNearest(0f, 0f, .1f, out _), "the two-sided quad can be seen from above");
            }
            finally { Object.DestroyImmediate(floor); Object.DestroyImmediate(mesh); Object.DestroyImmediate(material); }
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
            foreach (var root in _scene.GetRootGameObjects())
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!renderer.enabled || renderer.transform.IsChildOf(hero)) continue;
                    ground.Add(renderer);
                }
            Assert.IsEmpty(ground.BrokenMaterials, ground.BrokenMaterials.Count + " drawn pieces of the Brennerhof have no working material: " +
                string.Join("; ", ground.BrokenMaterials.Take(8)));

            // Where the hero can get to: every free cell of the yard that a walk from the south gate reaches.
            Assert.IsFalse(Game.Progression.KilnGateOpen, "this audit measures the yard as entered, before opening the gate");
            int columns = KilnLayout.Columns, rows = KilnLayout.RowCount;
            var reached = new bool[columns * rows];
            var queue = new Queue<int>();
            int startColumn = (int)((KilnLayout.SpawnXmm - KilnLayout.MinXmm) / KilnLayout.CellMm), startRow = (int)((KilnLayout.SpawnZmm - KilnLayout.MinZmm) / KilnLayout.CellMm);
            long CentreX(int column) => KilnLayout.MinXmm + column * KilnLayout.CellMm + KilnLayout.CellMm / 2;
            long CentreZ(int row) => KilnLayout.MinZmm + row * KilnLayout.CellMm + KilnLayout.CellMm / 2;
            Assert.IsTrue(Game.CanStand(CentreX(startColumn), CentreZ(startRow)), "the hero can stand where he steps in");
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

            int gateCells = 0;
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    long x = CentreX(column), z = CentreZ(row);
                    if (!KilnYard.InGate(x, z) || !KilnLayout.CanStand(x, z)) continue;
                    gateCells++;
                    Assert.IsFalse(reached[row * columns + column], "the closed gate must not count as reachable ground");
                }
            Assert.Greater(gateCells, 0, "the baked layout includes cells inside the gate");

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
                    if (gap > .45f || gap < -.9f) off.Add("(" + x.ToString("F1") + ", " + z.ToString("F1") + ") " + gap.ToString("F2") + " m");
                }
            Debug.Log("KILN GROUND places " + places + " pieces " + ground.Pieces + " triangles " + ground.Triangles + " holes " + holes.Count + " off " + off.Count + " unread " + ground.Unread.Count +
                " nearest surface from " + worstBelow.ToString("F2") + " m below to " + worstAbove.ToString("F2") + " m above the feet");
            Assert.Greater(places, 500, "the yard is a place of some size");
            string unread = ground.Unread.Count == 0 ? "" : " (" + ground.Unread.Count + " meshes could not be read: " + string.Join(", ", ground.Unread.Distinct().Take(6)) + ")";
            Assert.IsEmpty(holes, holes.Count + " of " + places + " places the hero can reach have nothing drawn under them: " + string.Join(" ", holes.Take(20)) + unread);
            Assert.IsEmpty(off, off.Count + " of " + places + " places have their ground far from the hero's feet: " + string.Join("; ", off.Take(20)));
        }
    }
}
