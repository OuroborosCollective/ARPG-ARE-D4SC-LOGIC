using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// Ridge trail and pilgrim path scenery (owner decision 2026-12-07): planned only for a revision 2 forest or the authored
    /// paving, deterministic, never on cells the Core lets anyone stand on, and placed without collider, script or light.
    /// </summary>
    public sealed class PathDressingEditModeTests
    {
        private static readonly ulong[] Seeds = { 71UL, 1UL, 0xDEADBEEFUL, 987654321UL, 4242UL, ulong.MaxValue - 5 };

        [Test]
        public void RidgeTrailSceneryExistsOnlyInRevisionTwo()
        {
            foreach (ulong seed in Seeds)
            {
                Assert.IsEmpty(PathDressing.PlanRidgeTrail(new WoodlandLayout(seed, WoodlandLayout.FirstRevision)), "Revision 1 forests keep their old look.");
                var plan = PathDressing.PlanRidgeTrail(new WoodlandLayout(seed, WoodlandLayout.RidgeTrailRevision));
                Assert.GreaterOrEqual(plan.Count(p => p.Role == "Wegstein"), 4, "Weathered way stones line the trail, seed " + seed);
                Assert.GreaterOrEqual(plan.Count(p => p.Role == "Mauerrest"), 3);
                Assert.GreaterOrEqual(plan.Count(p => p.Role == "Laterne"), 2);
                Assert.LessOrEqual(plan.Count, 50, "Mobile budget: few pieces.");
            }
        }

        [Test]
        public void RidgeTrailSceneryIsDeterministicAndStaysOffTheWalkableTrail()
        {
            foreach (ulong seed in Seeds)
            {
                var map = new WoodlandLayout(seed, WoodlandLayout.CurrentRevision);
                var floor = Floor(map);
                var cells = new HashSet<(int x, int z)>();
                var first = PathDressing.PlanRidgeTrail(map, cells);
                var second = PathDressing.PlanRidgeTrail(new WoodlandLayout(seed, WoodlandLayout.CurrentRevision));
                Assert.AreEqual(first.Count, second.Count);
                for (int i = 0; i < first.Count; i++)
                {
                    Assert.AreEqual(first[i].Key, second[i].Key);
                    Assert.AreEqual(first[i].Foot, second[i].Foot, "Same run, same scenery");
                }
                foreach (var piece in first)
                {
                    // Margin pieces keep to the trail's outer metre; rest places stand in the thicket beside it.
                    float depth = PathDressing.FloorDepth(map, piece.Foot.x, piece.Foot.z);
                    Assert.LessOrEqual(depth, PathDressing.RidgeMargin + .001f,
                        piece.Role + " at " + piece.Foot + " stands " + depth + " m inside the walkable trail, seed " + seed);
                    if (piece.Role.StartsWith("Rastplatz") || piece.Role.StartsWith("Reisespur"))
                        Assert.AreEqual(0f, depth, piece.Role + " belongs in the thicket");
                }
                foreach (var cell in cells) Assert.IsFalse(map.IsFloor(cell.x, cell.z), "Rest places only clear thicket cells");
                CollectionAssert.AreEqual(floor, Floor(map), "Planning never changes the Core layout.");
            }
        }

        [Test]
        public void PilgrimSceneryNeedsTheAuthoredPavingAndStandsBesideIt()
        {
            Assert.IsEmpty(PathDressing.PlanPilgerpfad(null));
            var wrong = new Mesh { vertices = new Vector3[12] };
            var paving = Paving();
            try
            {
                Assert.IsEmpty(PathDressing.PlanPilgerpfad(wrong), "Any other mesh gets no scenery.");
                var plan = PathDressing.PlanPilgerpfad(paving);
                Assert.AreEqual(8, plan.Count(p => p.Role == "Pilgerstein"), "Pilgrim stones in stations along road and walk.");
                Assert.AreEqual(4, plan.Count(p => p.Role == "Andachtsnische"));
                Assert.GreaterOrEqual(plan.Count(p => p.Role == "Kerzenrest"), 4);
                Assert.GreaterOrEqual(plan.Count(p => p.Role == "Moosstein"), 8);
                Assert.GreaterOrEqual(plan.Count(p => p.Role == "Bruchpflaster"), 8);
                Assert.LessOrEqual(plan.Count, 60, "Mobile budget: few pieces.");
                var v = paving.vertices;
                foreach (var piece in plan)
                {
                    // Distance in the ground plane from every paving centre exceeds that centre's half width.
                    for (int c = 0; c < PathDressing.PavingVertices / 3; c++)
                    {
                        Vector3 middle = v[c * 3 + 1], edge = v[c * 3];
                        float half = new Vector2(edge.x - middle.x, edge.z - middle.z).magnitude;
                        float away = new Vector2(piece.Foot.x - middle.x, piece.Foot.z - middle.z).magnitude;
                        Assert.Greater(away, half, piece.Role + " lies on the paving at centre " + c);
                    }
                }
            }
            finally { Object.DestroyImmediate(wrong); Object.DestroyImmediate(paving); }
        }

        [Test]
        public void PlacedPiecesCarryNoColliderScriptOrLight()
        {
            var root = new GameObject("PathDressing fixture");
            try
            {
                var map = new WoodlandLayout(71UL, WoodlandLayout.CurrentRevision);
                foreach (var piece in PathDressing.PlanRidgeTrail(map)) PathDressing.Place(root.transform, piece, null, false);
                var paving = Paving();
                try { foreach (var piece in PathDressing.PlanPilgerpfad(paving)) PathDressing.Place(root.transform, piece, null, true); }
                finally { Object.DestroyImmediate(paving); }
                Assert.Greater(root.GetComponentsInChildren<Renderer>(true).Length, 20);
                Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), "Scenery never decides where anyone walks.");
                Assert.IsEmpty(root.GetComponentsInChildren<MonoBehaviour>(true));
                Assert.IsEmpty(root.GetComponentsInChildren<Light>(true), "The lanterns are dark.");
                Assert.IsEmpty(root.GetComponentsInChildren<ParticleSystem>(true));
                foreach (var piece in root.GetComponentsInChildren<Transform>().Where(t => t.name == "Weg_Laterne" || t.name == "Weg_Kerzenrest" || t.name == "Weg_Moosstein" || t.name == "Weg_Bruchpflaster"))
                    foreach (var r in piece.GetComponentsInChildren<Renderer>())
                        Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, "No real-time shadows on small pieces");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static bool[] Floor(WoodlandLayout map)
        {
            var cells = new List<bool>();
            for (int x = -10; x <= 10; x++) for (int z = -13; z <= 13; z++) cells.Add(map.IsFloor(x, z));
            return cells.ToArray();
        }

        // Same strip recipe as OssuaryAuthoring.WildwoodPath, flat: 91 road and 31 walk centres, three vertices each.
        private static Mesh Paving()
        {
            var vertices = new List<Vector3>();
            void Strip(Vector2[] centres, float width)
            {
                for (int i = 0; i < centres.Length; i++)
                {
                    var tangent = (centres[Mathf.Min(i + 1, centres.Length - 1)] - centres[Mathf.Max(0, i - 1)]).normalized;
                    var side = new Vector2(-tangent.y, tangent.x);
                    for (int edge = -1; edge <= 1; edge++) { var p = centres[i] + side * edge * width; vertices.Add(new Vector3(p.x, .048f, p.y)); }
                }
            }
            Strip(Enumerable.Range(0, 91).Select(i => new Vector2(4.723f + i * .78f, 299.88f + Mathf.Sin(i * .036f) * 5.5f)).ToArray(), 1.45f);
            Strip(Enumerable.Range(0, 31).Select(i => new Vector2(431.5f + i * .54f, 542.8f + i * .236f + Mathf.Sin(i * .1f) * .7f)).ToArray(), 1.12f);
            return new Mesh { vertices = vertices.ToArray() };
        }
    }
}
