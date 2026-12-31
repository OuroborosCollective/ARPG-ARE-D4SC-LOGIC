#if ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Collections.Generic;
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
        // The court floor is projected into the fixed exterior chart.
        // Follow every real selected render filter, including repeated stairs
        // and paving, and test its own same-mesh collider at that world pose.
        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator CourtFloorCooksEverySelectedForecourtMeshInPlayer()
        {
            var prefab = Resources.Load<GameObject>("ARE/Visuals/EntryCourtWorld");
            Assert.IsNotNull(prefab);
            var artRoot = new GameObject("QA court floor art");
            var gate = new GameObject("QA fixed gate");
            var host = new GameObject("QA inactive runtime for court floor");
            host.SetActive(false);
            try
            {
                var instanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;
                var staticFlags = BindingFlags.Static | BindingFlags.NonPublic;
                var type = typeof(ArenaRuntime);
                var runtime = host.AddComponent<ArenaRuntime>();
                Assert.IsNull(type.GetField("_game", instanceFlags).GetValue(runtime));
                Assert.IsTrue(PassiveArtVisuals.TryBindPrefab(artRoot.transform, prefab));
                var art = artRoot.transform.Find("Art_EntryCourtWorld");
                Assert.IsNotNull(art);
                var seat = type.GetMethod("SeatCryptLanding", staticFlags);
                var fit = type.GetMethod("FitProcessionVerge", staticFlags);
                Assert.IsNotNull(seat);
                Assert.IsNotNull(fit);
                seat.Invoke(null, new object[] { art });
                fit.Invoke(null, new object[] { art });
                var gateField = type.GetField("_gateBuildings", instanceFlags);
                Assert.IsNotNull(gateField);
                gateField.SetValue(runtime, gate.transform);
                var bind = type.GetMethod("BindCourtFloor", instanceFlags);
                Assert.IsNotNull(bind);
                bind.Invoke(runtime, new object[] { art });
                var floor = gate.transform.Find("Glockenhof ground");
                Assert.IsNotNull(floor);
                var remaining = new HashSet<MeshCollider>(floor.GetComponentsInChildren<MeshCollider>());
                var buffers = new Dictionary<Mesh, (Vector3[] vertices, int[] indices)>();
                var groups = new[] { "Boden", "Treppenabstieg", "Prozessionsweg", "Anschluss" };
                var prefixes = new[] { "Hofboden_", "Flachstufe", "Gehwegplatte_", "Anschluss_Glockenhof" };
                Physics.SyncTransforms(); // only this fixture, not runtime correction
                for (int groupIndex = 0; groupIndex < groups.Length; groupIndex++)
                {
                    var group = art.Find(groups[groupIndex]);
                    Assert.IsNotNull(group, groups[groupIndex]);
                    var selected = group.GetComponentsInChildren<MeshFilter>().Where(f =>
                    {
                        var mesh = f.sharedMesh;
                        if (!f.name.StartsWith(prefixes[groupIndex], System.StringComparison.Ordinal) ||
                            mesh == null || !f.gameObject.activeInHierarchy ||
                            !f.TryGetComponent(out MeshRenderer face) || !face.enabled || face.forceRenderingOff ||
                            face.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) return false;
                        var materials = face.sharedMaterials;
                        return mesh.subMeshCount > 0 && materials.Length >= mesh.subMeshCount &&
                            materials.Take(mesh.subMeshCount).All(m => m != null);
                    }).ToArray();
                    Assert.IsNotEmpty(selected, groups[groupIndex]);
                    int supportedInstances = 0;
                    foreach (var visual in selected)
                    {
                        var mesh = visual.sharedMesh;
                        Assert.IsTrue(mesh.isReadable, visual.name + " must keep CPU geometry in the player");
                        Vector3 projectedPosition = floor.TransformPoint(visual.transform.position);
                        Quaternion projectedRotation = floor.rotation * visual.transform.rotation;
                        var collider = remaining.FirstOrDefault(c =>
                            c.sharedMesh == mesh && c.name == "Ground " + visual.name &&
                            Vector3.Distance(c.transform.position, projectedPosition) <= .001f &&
                            Quaternion.Angle(c.transform.rotation, projectedRotation) <= .05f &&
                            Vector3.Distance(c.transform.localScale, visual.transform.lossyScale) <= .001f);
                        Assert.IsNotNull(collider, groups[groupIndex] + "/" + visual.name + " missing its projected collider");
                        Assert.IsTrue(remaining.Remove(collider));
                        Assert.IsTrue(collider.enabled && collider.gameObject.activeInHierarchy);
                        Assert.AreEqual(29, collider.gameObject.layer);
                        Assert.IsFalse(collider.convex || collider.isTrigger);
                        if (!buffers.TryGetValue(mesh, out var buffer))
                        {
                            buffer = (mesh.vertices, mesh.triangles);
                            buffers.Add(mesh, buffer);
                        }
                        int supported = 0;
                        Vector3 World(int index) => floor.TransformPoint(visual.transform.TransformPoint(buffer.vertices[index]));
                        for (int i = 0; i + 2 < buffer.indices.Length; i += 3)
                        {
                            Vector3 a = World(buffer.indices[i]), b = World(buffer.indices[i + 1]), c = World(buffer.indices[i + 2]);
                            if (Vector3.Cross(b - a, c - a).normalized.y <= .2f) continue;
                            Vector3 centre = (a + b + c) / 3f;
                            if (collider.Raycast(new Ray(centre + Vector3.up * .25f, Vector3.down), out var hit, .5f) &&
                                hit.normal.y > 0f && Mathf.Abs(hit.point.y - centre.y) <= .075f)
                            {
                                supported++;
                                if (supported >= 3) break;
                            }
                        }
                        Assert.Greater(supported, 0, groups[groupIndex] + "/" + visual.name + " has no cooked support on its own rendered triangles");
                        supportedInstances++;
                    }
                    Assert.AreEqual(selected.Length, supportedInstances, groups[groupIndex]);
                    TestContext.WriteLine($"COURT_FLOOR_COOKED group={groups[groupIndex]} selected={selected.Length} supported={supportedInstances} distinctMeshes={selected.Select(f => f.sharedMesh).Distinct().Count()}");
                }
                Assert.IsEmpty(remaining, "unexpected unpaired floor colliders");
                Assert.IsNull(type.GetField("_game", instanceFlags).GetValue(runtime));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.Destroy(artRoot);
                Object.Destroy(gate);
                Object.Destroy(host);
            }
            yield return null;
        }
    }
}
#endif
