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
    /// Ridge trail scenery (owner decision 2026-12-07): planned only for a revision 2 forest, deterministic, never on cells the Core lets anyone stand on, and placed without collider, script or light.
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
                Assert.LessOrEqual(plan.Count, 40, "Mobile budget: few pieces.");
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
                    float half = piece.Role == "Mauerrest" ? .5f : .3f;
                    Assert.IsTrue(PathDressing.OffTrail(map, piece.Foot.x, piece.Foot.z, half, half),
                        piece.Role + " at " + piece.Foot + " must not stand on the walkable trail, seed " + seed);
                    Assert.IsFalse(map.CanStand((long)(piece.Foot.x * 1000), (long)(piece.Foot.z * 1000)));
                }
                foreach (var cell in cells) Assert.IsFalse(map.IsFloor(cell.x, cell.z), "Rest places only clear thicket cells");
                CollectionAssert.AreEqual(floor, Floor(map), "Planning never changes the Core layout.");
            }
        }

        [Test]
        public void PlacedPiecesCarryNoColliderScriptOrLight()
        {
            var root = new GameObject("PathDressing fixture");
            try
            {
                var map = new WoodlandLayout(71UL, WoodlandLayout.CurrentRevision);
                foreach (var piece in PathDressing.PlanRidgeTrail(map)) PathDressing.Place(root.transform, piece, null, false);
                Assert.Greater(root.GetComponentsInChildren<Renderer>(true).Length, 15);
                Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), "Scenery never decides where anyone walks.");
                Assert.IsEmpty(root.GetComponentsInChildren<MonoBehaviour>(true));
                Assert.IsEmpty(root.GetComponentsInChildren<Light>(true), "The lanterns are dark.");
                Assert.IsEmpty(root.GetComponentsInChildren<ParticleSystem>(true));
                foreach (var piece in root.GetComponentsInChildren<Transform>().Where(t => t.name == "Weg_Laterne" || t.name == "Weg_Reisespur-Buch"))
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
    }
}
