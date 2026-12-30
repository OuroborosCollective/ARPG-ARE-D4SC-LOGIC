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
        private static int GateHits878(MeshRenderer[] panels, Vector3 min, Vector3 max, out int inspected,
            bool requireReadable = true)
        {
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

            inspected = 0;
            int hits = 0;
            foreach (var panel in panels)
            {
                int before = hits;
                var mesh = panel.GetComponent<MeshFilter>().sharedMesh;
                if (requireReadable) Assert.IsTrue(mesh.isReadable, mesh.name);
                using var all = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
                var data = all[0];
                using var vertices = new Unity.Collections.NativeArray<Vector3>(data.vertexCount, Unity.Collections.Allocator.Temp);
                data.GetVertices(vertices);
                var matrix = panel.localToWorldMatrix;
                for (int sub = 0; sub < data.subMeshCount; sub++)
                {
                    var desc = data.GetSubMesh(sub);
                    Assert.AreEqual(MeshTopology.Triangles, desc.topology);
                    using var geometry = new Unity.Collections.NativeArray<int>(desc.indexCount, Unity.Collections.Allocator.Temp);
                    data.GetIndices(geometry, sub, true);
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
                if (hits > before)
                    TestContext.WriteLine($"PALISADE878 {panel.name} center={panel.bounds.center:F3} size={panel.bounds.size:F3} hits={hits - before}");
            }
            return hits;
        }

        [UnityTest, Timeout(360000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878EastPalisadeClearsTheBridgeAndKeepsItsPostsOnReversal()
        {
            VillageOnly();
            var hero = Read<Transform>("_hero");
            var gate = Read<Transform>("_gateVillage").Find("Art_EntryVillageWorld/VillagePalisadeRimPass1/EastWall");
            Assert.IsNotNull(gate);
            var authored = Resources.Load<GameObject>("ARE/Visuals/EntryVillageWorld")
                .transform.Find("VillagePalisadeRimPass1/EastWall");
            var panels = gate.GetComponentsInChildren<MeshRenderer>();
            Assert.IsNotEmpty(panels);
            CollectionAssert.AreEquivalent(
                authored.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh),
                panels.Select(r => r.GetComponent<MeshFilter>().sharedMesh), "Keep the authored east palisade");
            var poses = panels.Select(r => r.localToWorldMatrix).ToArray();
            void CheckPosts()
            {
                Assert.AreSame(hero, Read<Transform>("_hero"));
                Assert.AreEqual(village, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                for (int i = 0; i < panels.Length; i++)
                {
                    var r = panels[i];
                    Assert.IsTrue(r != null && r.gameObject.activeInHierarchy && r.enabled &&
                        !r.forceRenderingOff && r.sharedMaterial != null, "A gate panel disappeared");
                    Assert.AreEqual(poses[i], r.localToWorldMatrix, "A gate panel moved during the walk");
                }
            }

            yield return StickUntil(Vector2.right, () => Game.PlayerXmm >= 19500, "Walk to the east sign");
            yield return StickUntil(Vector2.up, () => Game.PlayerZmm >= -350 || Bridge.HasValue, "Approach the sign");
            Assert.IsTrue(ResourceLandExpedition.CanDepart(Game));
            CheckPosts();
            yield return StickUntil(Vector2.right, () => Bridge.HasValue, "Walk through the sign", 15);
            yield return StickUntil(Vector2.right, () => hero.position.x >= 24f, "Reach the near gate post", 16);
            CheckPosts();

            // The bridge accepts off-centre starts. The authored rim has no
            // physics colliders, so test its actual triangles at body height.
            const int edge = 2600;
            foreach (int z in new[] { -edge, edge })
                Assert.IsTrue(ResourceLandExpedition.IsVillageGate(ResourceLandExpedition.EntranceXmm, z));
            float shoulder = (edge + ArenaSimulation.PlayerRadiusMm) * .001f;
            float y = hero.position.y;
            var min = new Vector3(23f, y - .73f, -shoulder);
            var max = new Vector3(40f, y + 1.05f, shoulder);
            int hits = GateHits878(panels, min, max, out int triangles);
            int centre = GateHits878(panels, new Vector3(min.x, min.y, -.45f),
                new Vector3(max.x, max.y, .45f), out int centralTriangles);
            Assert.Positive(triangles);
            Assert.AreEqual(triangles, centralTriangles);
            TestContext.WriteLine($"EAST878 panels={panels.Length} triangles={triangles} centre={centre} full={hits}");
            var road = new Bounds((min + max) * .5f, max - min);
            // Include the surrounding props. A large terrain renderer can
            // straddle the whole street without having a face in the lane.
            var scenery = Read<Transform>("_gateVillage").GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.enabled && !r.forceRenderingOff && road.Intersects(r.bounds) && !panels.Contains(r)).ToArray();
            foreach (var r in scenery)
                TestContext.WriteLine($"EAST878 prop {r.transform.parent.name}/{r.name} at {r.bounds.center:F3} size={r.bounds.size:F3}");
            int blocked = GateHits878(scenery, min, max, out int checkedFaces, requireReadable: false);
            TestContext.WriteLine($"EAST878 near={scenery.Length} triangles={checkedFaces} propHits={blocked}");
            yield return StickUntil(Vector2.right, () => hero.position.x >= 32.5f, "Walk outside the east palisade", 19);
            CheckPosts();
            yield return StickUntil(Vector2.right, () => hero.position.x > max.x, "Clear the trees beyond the gate", 15);
            CheckPosts();
            yield return StickUntil(Vector2.left, () => hero.position.x <= 32.5f, "Reverse into the gate", 15);
            yield return StickUntil(Vector2.left, () => !Bridge.HasValue, "Return through the same opening", 36);
            phone.LiftAll();
            phone.Commit();
            yield return null;
            VillageOnly();
            CheckPosts();
            Assert.Zero(phone.TapCount);
            Assert.Less(hero.position.x, min.x);
            Assert.Zero(blocked, "Nearby scenery intersects the east road");
            Assert.Zero(centre, "The rendered east wall blocks the middle of the bridge");
            Assert.Zero(hits, "An allowed bridge approach intersects the rendered east palisade");
        }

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
            int hits = GateHits878(panels, min, max, out int inspected);
            Assert.Positive(inspected);
            TestContext.WriteLine($"South gate panels={panels.Length} triangles={inspected} blockers={hits} " +
                $"lane={min.ToString("F3")}..{max.ToString("F3")}");
            int stride = (int)(ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000);
            var observer = runtime.gameObject.AddComponent<ChapelCameraWitness878>();
            var last = new Vector2(front.x, front.z);
            var previous = initial;
            int priorFrame = -1;
            float worst = 0f, side = 0f, fade = 0f;
            int samples = 0;
            try
            {
                observer.Observe = () =>
                {
                    var current = new Vector2(hero.position.x, hero.position.z);
                    var projected = OpenWorldPilotProjection.Capture(Game);
                    Assert.IsTrue(projected.HasWorldPose);
                    // This fixture submits one input tick per frame. Like the
                    // two-way pilgrim test, measure the displayed tick start
                    // independently of the simulation endpoint.
                    if (priorFrame >= 0) Assert.AreEqual(priorFrame + 1, Time.frameCount);
                    priorFrame = Time.frameCount;
                    Assert.AreEqual(.1f, Time.captureDeltaTime, .00001f);
                    Assert.AreEqual(100, ArenaSimulation.TickMs);
                    Assert.AreEqual(0f, Read<float>("_accumulator"), .0001f);
                    long dx = projected.WorldXmm - previous.WorldXmm;
                    long dz = projected.WorldZmm - previous.WorldZmm;
                    Assert.LessOrEqual(dx * dx + dz * dz, (long)stride * stride);
                    var start = new Vector2(previous.WorldXmm, previous.WorldZmm) * .001f;
                    var end = new Vector2(projected.WorldXmm, projected.WorldZmm) * .001f;
                    Assert.LessOrEqual(Vector2.Distance(start, current), .003f, "Displayed tick start");
                    Assert.LessOrEqual(Vector2.Distance(end, current), stride * .001f + .001f);
                    previous = projected;
                    worst = Mathf.Max(worst, (current - last).magnitude);
                    side = Mathf.Max(side, Mathf.Abs(current.x));
                    fade = Mathf.Max(fade, Read<UnityEngine.UI.Image>("_hudFade").color.a);
                    last = current;
                    samples++;
                };
                yield return StickUntil(Vector2.down, () => observer.Failure != null || last.y <= far || Game.InCourt,
                    "Walk down the actual return road", 30);
                if (observer.Failure != null) throw observer.Failure;
                // The test coroutine resumes before LateUpdate. Keep observing
                // through release and two complete idle camera submissions.
                var released = OpenWorldPilotProjection.Capture(Game);
                int atRelease = samples;
                phone.LiftAll();
                for (int i = 0; i < 3; i++)
                {
                    phone.Commit();
                    yield return null;
                    if (observer.Failure != null) throw observer.Failure;
                    Assert.IsFalse(phone.StickDown);
                    var idle = OpenWorldPilotProjection.Capture(Game);
                    Assert.IsTrue(idle.HasWorldPose);
                    Assert.AreEqual(released.WorldXmm, idle.WorldXmm);
                    Assert.AreEqual(released.WorldZmm, idle.WorldZmm, "Moved after release");
                }
                Assert.AreEqual(atRelease + 3, samples, "Observed every release frame");
                var stopped = OpenWorldPilotProjection.Capture(Game);
                Assert.IsTrue(stopped.HasWorldPose);
                Assert.Greater(samples, 1);
                Assert.AreEqual(stopped.WorldZmm * .001f, last.y, .12f, "Released stick");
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
