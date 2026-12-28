#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    // Private QA only. Observe the existing traveller without changing its
    // transform, collision settings, physics scheduling or movement.
    public sealed class OpenWorldSpineContacts874 : MonoBehaviour
    {
        struct Contact
        {
            public string Name;
            public Vector3 Origin, Point, Normal, Direction;
            public float Distance;
        }

        readonly Contact[] recent = new Contact[12];
        int total;
        bool reported;

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (reported) return;
            recent[total % recent.Length] = new Contact
            {
                Name = hit.collider.name,
                Origin = hit.controller.transform.position,
                Point = hit.point,
                Normal = hit.normal,
                Direction = hit.moveDirection,
                Distance = hit.moveLength
            };
            total++;
        }

        internal void Report(CharacterController actor)
        {
            if (reported) return;
            reported = true;
            TestContext.WriteLine($"Original spine first batch: callbacks={total}, final={actor.transform.position:F7}");
            for (int i = Mathf.Max(0, total - recent.Length); i < total; i++)
            {
                var h = recent[i % recent.Length];
                TestContext.WriteLine($"ControllerColliderHit #{i + 1} source={h.Name} " +
                    $"transform={h.Origin:F7} point={h.Point:F7} normal={h.Normal:F7} " +
                    $"moveDirection={h.Direction:F7} moveLength={h.Distance:F7}");
            }
        }
    }

    public sealed class OpenWorldSpineWitness874Tests
    {
        const int GroundMask = 1 << 8;
        OpenWorldExportPhysics874Tests source;

        [UnityTearDown]
        public IEnumerator DiscardExport()
        {
            if (source != null) yield return source.Discard();
            source = null;
        }

        static string Hit(RaycastHit hit) =>
            $"{hit.collider.name} triangle={hit.triangleIndex} y={hit.point.y:F7} normal={hit.normal:F7}";

        static Vector3 Sample(PhysicsScene world, CharacterController actor, Vector2 at, int step)
        {
            Assert.IsTrue(world.Raycast(new Vector3(at.x, 1000, at.y), Vector3.down, out var floor,
                2200, GroundMask, QueryTriggerInteraction.Ignore), "Missing original one-sided support");
            var feet = new Vector3(at.x, floor.point.y + .045f, at.y);
            // The opposed ray deliberately keeps backface queries disabled. It
            // identifies a second surface above the support without changing it.
            string underside = world.Raycast(floor.point + Vector3.up * .002f, Vector3.up, out var above,
                actor.height, GroundMask, QueryTriggerInteraction.Ignore) ? Hit(above) : "none";
            Vector3 axis = Vector3.up * (actor.height * .5f - actor.radius);
            Vector3 center = feet + actor.center;
            var overlaps = new Collider[24];
            int count = world.OverlapCapsule(center - axis, center + axis, actor.radius, overlaps,
                GroundMask, QueryTriggerInteraction.Ignore);
            Assert.Less(count, overlaps.Length, "Capsule query saturated");
            string names = string.Join(", ", overlaps.Take(count).Select(c => c.name).OrderBy(n => n, StringComparer.Ordinal));
            TestContext.WriteLine($"Nominal step {step} feet={feet:F7} down={Hit(floor)} up={underside} " +
                $"body overlaps without skin={count} [{names}]");
            Assert.AreEqual("Aschengrenze proposed route between recorded anchors", floor.collider.name);
            Assert.AreEqual(.055f, floor.point.y, .001f);
            Assert.Greater(floor.normal.y, .999f);
            Assert.AreEqual("none", underside, "A second ground surface intersects the traveller");
            Assert.Zero(count, "The capsule already overlaps terrain before Move");
            return feet;
        }

        static void InspectStep(PhysicsScene world, CharacterController actor)
        {
            // Fixed second waypoint and skipped duplicate start in the original
            // SHA-checked OpenWorldRoutes.json. Measure the requested step only.
            Vector2 goal = new Vector2(-19.25f, 116);
            Vector3 start = actor.transform.position;
            Vector2 at = new Vector2(start.x, start.z);
            for (int i = 0; i < 18; i++) at += Vector2.ClampMagnitude(goal - at, .62f);
            var from = Sample(world, actor, at, 18);
            var to = Sample(world, actor, at + Vector2.ClampMagnitude(goal - at, .62f), 19);
            Vector3 step = to - from;
            Vector3 axis = Vector3.up * (actor.height * .5f - actor.radius);
            Vector3 center = from + actor.center;
            var hits = new RaycastHit[24];
            int n = world.CapsuleCast(center - axis, center + axis, actor.radius, step.normalized,
                hits, step.magnitude, GroundMask, QueryTriggerInteraction.Ignore);
            Assert.Less(n, hits.Length, "Sweep query saturated");
            TestContext.WriteLine($"Nominal sweep contacts={n}, radius={actor.radius:F4}, height={actor.height:F4}, " +
                $"skin={actor.skinWidth:F4}, stepOffset={actor.stepOffset:F4}, slope={actor.slopeLimit:F2}");
            foreach (var hit in hits.Take(n).OrderBy(h => h.distance))
                TestContext.WriteLine($"Sweep {Hit(hit)} distance={hit.distance:F7}");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Issue874OriginalSpineReportsFirstControllerContactsWithoutChangingTheWalk()
        {
            const string sceneName = "Private export physics 874";
            Assert.IsFalse(SceneManager.GetSceneByName(sceneName).IsValid(), "A previous fixture is still present");
            source = new OpenWorldExportPhysics874Tests();
            var run = source.OriginalExportPreservesEverySampleSeamAndFourWalks();
            IEnumerator spine = null;
            try
            {
                Assert.IsTrue(run.MoveNext()); // Original 247 physical meshes and source checks.
                yield return run.Current;
                Assert.IsTrue(run.MoveNext()); // Original rays, seam checks and route order.
                spine = (IEnumerator)run.Current;
                Assert.IsTrue(spine.MoveNext()); // The first yield occurs after Traveller creates the controller.
                var scene = SceneManager.GetSceneByName(sceneName);
                Assert.IsTrue(scene.IsValid() && scene.isLoaded);
                var roots = scene.GetRootGameObjects();
                Assert.AreEqual(247, roots.Count(t => t.GetComponent<MeshCollider>() != null));
                var actor = roots.Select(t => t.GetComponent<CharacterController>()).Single(t => t != null);
                Assert.AreEqual("Export route traveller", actor.name);
                var observer = actor.gameObject.AddComponent<OpenWorldSpineContacts874>();
                InspectStep(scene.GetPhysicsScene(), actor);
                yield return spine.Current;

                // The original iterator owns every Move and threshold. Report
                // immediately on return or assertion, before deferred destruction.
                try
                {
                    if (spine.MoveNext())
                    {
                        observer.Report(actor);
                        yield return spine.Current;
                        while (spine.MoveNext()) yield return spine.Current;
                    }
                }
                finally { observer.Report(actor); }
                // On an unobstructed spine still require all other paths and
                // the original physical negative control.
                while (run.MoveNext()) yield return run.Current;
            }
            finally
            {
                (spine as IDisposable)?.Dispose();
                (run as IDisposable)?.Dispose();
            }
        }
    }
}
#endif
