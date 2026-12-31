#if ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Linq;
using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    // Runs in a real test player as well as native Editor PlayMode. The test
    // calls the canonical binder on the actual private resource, without
    // creating a gameplay simulation or selecting a player's checkpoint.
    public sealed class CourtBendPlayerCookingTests
    {
        private static readonly string[] Expected = {
            "Pilgerweg_Halbstueck", "Pilgerweg_Kurve", "Pilgerweg_Abzweig",
            "Pilgerweg_Gerade", "Gelaende_Glockenhof"
        };

        [UnityTest, Timeout(120000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator CourtBendCooksAllFiveRenderedMeshesInPlayer()
        {
            var prefab = Resources.Load<GameObject>("ARE/Visuals/EntryCourtWorld");
            Assert.IsNotNull(prefab, "The real private court art is required.");
            var lawn = prefab.transform.Find("Glockenhof");
            Assert.IsNotNull(lawn);
            var frame = new GameObject("QA court bend frame");
            var host = new GameObject("QA inactive runtime");
            host.SetActive(false); // Awake never runs; no gameplay/save access.
            try
            {
                var instanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(ArenaRuntime);
                var runtime = host.AddComponent<ArenaRuntime>();
                Assert.IsNull(type.GetField("_game", instanceFlags).GetValue(runtime));
                var origin = type.GetProperty("CourtOrigin", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.IsNotNull(origin);
                frame.transform.SetPositionAndRotation((Vector3)origin.GetValue(null), Quaternion.Euler(0, 90, 0));
                var method = type.GetMethod("LoadCourtBend", instanceFlags);
                Assert.IsNotNull(method);
                method.Invoke(runtime, new object[] { frame.transform, lawn });
                var bend = frame.transform.Find("Glockenhof path");
                Assert.IsNotNull(bend);
                Assert.AreEqual(Expected.Length, bend.GetComponentsInChildren<MeshCollider>().Length);
                Physics.SyncTransforms(); // only this fixture; never a runtime mask.
                foreach (string name in Expected)
                {
                    var part = bend.Find(name);
                    Assert.IsNotNull(part, name);
                    var visual = part.GetComponentsInChildren<MeshFilter>().Single(f =>
                        f.sharedMesh != null && f.TryGetComponent(out MeshRenderer r) &&
                        r.enabled && !r.forceRenderingOff);
                    var mesh = visual.sharedMesh;
                    Assert.IsTrue(mesh.isReadable, name + " is not runtime readable");
                    var ground = bend.Find("Ground " + name);
                    Assert.IsNotNull(ground, name);
                    var collider = ground.GetComponent<MeshCollider>();
                    Assert.IsNotNull(collider, name);
                    Assert.AreSame(mesh, collider.sharedMesh, name);
                    Assert.IsTrue(collider.enabled && collider.gameObject.activeInHierarchy, name);
                    Assert.AreEqual(29, collider.gameObject.layer, name);
                    Assert.IsFalse(collider.convex || collider.isTrigger, name);

                    // Probe actual triangle centres from above, on this exact
                    // collider. Do not equate bounds/mesh reference with a
                    // cooked collision representation. Preserve 75 mm gap.
                    var vertices = mesh.vertices;
                    var triangles = mesh.triangles;
                    int supported = 0;
                    for (int i = 0; i + 2 < triangles.Length; i += 3)
                    {
                        var a = visual.transform.TransformPoint(vertices[triangles[i]]);
                        var b = visual.transform.TransformPoint(vertices[triangles[i + 1]]);
                        var c = visual.transform.TransformPoint(vertices[triangles[i + 2]]);
                        var normal = Vector3.Cross(b - a, c - a).normalized;
                        if (normal.y <= .2f) continue;
                        var centre = (a + b + c) / 3f;
                        if (collider.Raycast(new Ray(centre + Vector3.up * .25f, Vector3.down), out var hit, .5f) &&
                            hit.normal.y > 0f && Mathf.Abs(hit.point.y - centre.y) <= .075f)
                        {
                            supported++;
                            if (supported >= 3) break;
                        }
                    }
                    Assert.Greater(supported, 0, name + " has no cooked support on its own rendered triangles");
                    TestContext.WriteLine($"COURT_BEND_COOKED {name} vertices={mesh.vertexCount} support={supported}");
                }
                Assert.IsNull(type.GetField("_game", instanceFlags).GetValue(runtime));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.Destroy(frame);
                Object.Destroy(host);
            }
            yield return null;
        }
    }
}
#endif
