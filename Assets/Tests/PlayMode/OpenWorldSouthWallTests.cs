#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        // The rim has no physics collider. Test the triangles Unity actually
        // imported, rather than treating an empty Physics.Raycast as a doorway.
        [UnityTest, Timeout(360000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878HeldStickClearsTheVisibleSouthPalisadeBeforeReturningToCourt()
        {
            VillageOnly();
            yield return null;
            var initial = OpenWorldPilotProjection.Capture(Game);
            var hero = Read<Transform>("_hero");
            Assert.IsTrue(initial.HasWorldPose && !runtime.SceneOpen && !Game.AtAnyPassage);
            CheckPose(OpenWorldPilotProjection.Space.Village);
            Assert.AreEqual(0, initial.WorldXmm);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            var site = Resources.Load<GameObject>("ARE/Visuals/EntryVillageWorld");
            var wall = site.transform.Find("VillagePalisadeRimPass1/SouthWall");
            Assert.IsNotNull(wall);
            var models = new HashSet<Mesh>(wall.GetComponentsInChildren<MeshFilter>(true)
                .Select(f => f.sharedMesh).Where(m => m != null));
            Assert.IsNotEmpty(models);
            var panels = village.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>())
                .Where(r => r.enabled && !r.forceRenderingOff && r.sharedMaterial != null &&
                    r.TryGetComponent(out MeshFilter f) && models.Contains(f.sharedMesh) &&
                    r.bounds.center.z < hero.position.z && Mathf.Abs(r.bounds.center.x) < 8f).ToArray();
            Assert.IsTrue(panels.Any(r => r.bounds.center.x < -2f) && panels.Any(r => r.bounds.center.x > 2f),
                "Missing the two sides of the actual village palisade");
            var front = hero.position;
            float far = panels.Min(r => r.bounds.min.z) - .45f;
            Assert.Less(far, front.z - 1f);
            // A 90 cm lane at the middle of the existing return road. Clip
            // against all six planes so a hollow arch does not count as a wall.
            var min = new Vector3(-.45f, front.y - .73f, far);
            var max = new Vector3(.45f, front.y + 1.05f, front.z);
            var poly = new List<Vector3>(12);
            var clipped = new List<Vector3>(12);
            void Clip(int axis, float plane, float normal)
            {
                if (poly.Count == 0) return;
                clipped.Clear();
                var a = poly[poly.Count - 1];
                float da = (a[axis] - plane) * normal;
                foreach (var b in poly)
                {
                    float db = (b[axis] - plane) * normal;
                    if ((db < 0f) != (da < 0f)) clipped.Add(a + (b - a) * (da / (da - db)));
                    if (db >= 0f) clipped.Add(b);
                    a = b;
                    da = db;
                }
                var swap = poly;
                poly = clipped;
                clipped = swap;
            }

            int hits = 0, inspected = 0;
            foreach (var panel in panels)
            {
                var mesh = panel.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(mesh.isReadable, mesh.name);
                var vertices = mesh.vertices;
                var geometry = mesh.triangles;
                var matrix = panel.localToWorldMatrix;
                for (int i = 0; i < geometry.Length; i += 3)
                {
                    inspected++;
                    poly.Clear();
                    for (int n = 0; n < 3; n++)
                        poly.Add(matrix.MultiplyPoint3x4(vertices[geometry[i + n]]));
                    for (int k = 0; k < 3 && poly.Count != 0; k++)
                    {
                        Clip(k, min[k], 1f);
                        Clip(k, max[k], -1f);
                    }
                    if (poly.Count != 0) hits++;
                }
            }
            Assert.Positive(inspected);
            TestContext.WriteLine($"South gate panels={panels.Length} triangles={inspected} blockers={hits} " +
                $"lane={min.ToString("F3")}..{max.ToString("F3")}");
            int stride = (int)(ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000);
            var observer = runtime.gameObject.AddComponent<ChapelCameraWitness878>();
            var last = new Vector2(front.x, front.z);
            float worst = 0f, side = 0f, fade = 0f;
            int samples = 0;
            try
            {
                observer.Observe = () =>
                {
                    var current = new Vector2(hero.position.x, hero.position.z);
                    var projected = OpenWorldPilotProjection.Capture(Game);
                    Assert.IsTrue(projected.HasWorldPose);
                    Assert.AreEqual(projected.WorldZmm * .001f, current.y, .12f);
                    worst = Mathf.Max(worst, (current - last).magnitude);
                    side = Mathf.Max(side, Mathf.Abs(current.x));
                    fade = Mathf.Max(fade, Read<UnityEngine.UI.Image>("_hudFade").color.a);
                    last = current;
                    samples++;
                };
                yield return StickUntil(Vector2.down, () => last.y <= far || Game.InCourt,
                    "Walk down the actual return road", 30);
                phone.LiftAll();
                phone.Commit();
                yield return null;
                if (observer.Failure != null) throw observer.Failure;
            }
            finally
            {
                observer.Observe = null;
                Object.Destroy(observer);
            }
            TestContext.WriteLine($"South gate samples={samples} reached={last.ToString("F3")} " +
                $"target={far:F3} maxFrame={worst:F3} lateral={side:F3} fade={fade:F3}");
            Assert.Zero(hits, "The rendered palisade closes the south road");
            Assert.LessOrEqual(last.y, far, "The passage exchanged the scene before crossing the rim");
            Assert.LessOrEqual(worst * 1000f, stride + 2f, "Jump across the wall");
            Assert.LessOrEqual(side, .45f);
            Assert.LessOrEqual(fade, .001f);
            Assert.Zero(phone.TapCount);
            Assert.IsFalse(Game.GameOver || Busy || runtime.SceneOpen || Read<bool>("_storageFault"));
        }
    }
}
#endif
