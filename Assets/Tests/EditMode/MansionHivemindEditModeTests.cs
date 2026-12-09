using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// The new Wildwood mansion (#280, owner decision "Mischung" 2026-12-09): the original Hivemind house as one passive
    /// picture (Tools/Art/mansion/mansion_hivemind_prefab.cs.txt), on the mansion root of the Wildwood scene with its south
    /// door frame as the Mansion_Eingang anchor, the quest figures on the rules' places and the annex to the west wing.
    /// Its tablet budget: at ten chase-camera views (4.2 m, 12°, FOV 48, 16:9, Android lodBias 0.7) at most 350 000 triangles
    /// and 800 renderers with the presentation's side rule. The pack is licensed private art: without it the test is ignored.
    /// </summary>
    public sealed class MansionHivemindEditModeTests
    {
        private const string PrefabPath = "Assets/PrivateArt/HIVEMIND/HauntedMansion/Mansion_Hivemind.prefab";
        private static readonly string[] Groups = { "Huelle", "Dach", "Veranda", "Boeden", "EG_Innen", "EG_Moebel", "OG", "Umfeld" };

        [Test]
        public void TheHouseIsAPassivePictureWithinTheTabletBudget()
        {
            MansionArtGuard.Require(PrefabPath);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                CollectionAssert.AreEquivalent(Groups, root.transform.Cast<Transform>().Select(t => t.name).ToArray());
                var parts = root.GetComponentsInChildren<Component>(true);
                Assert.IsTrue(parts.All(c => c is Transform || c is MeshFilter || c is MeshRenderer || c is LODGroup),
                    "The rules decide the walk and the runtime adds light: the house holds only meshes.");
                var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
                Assert.IsTrue(renderers.All(r => r.sharedMaterials.Length > 0 && r.sharedMaterials.All(m => m && m.shader && m.shader.isSupported)));
                Assert.IsTrue(root.GetComponentsInChildren<Transform>(true).All(t => GameObjectUtility.GetStaticEditorFlags(t.gameObject) == 0),
                    "The Wildwood is moved by the runtime offset after it loads: static batching would leave the house's meshes at the authored spot.");
                Assert.Greater(root.GetComponentsInChildren<LODGroup>(true).Length, 1000, "Every kept module of the original house is there.");
                // The kitchen's west window became the door to the annex: neither its frame nor its glass may stand in the doorway
                // (local x 3.55..4.7, z 35.0..38.25, body height above the -8.4 floor).
                var doorway = new Bounds(new Vector3(4.12f, -7.3f, 36.62f), new Vector3(1.15f, 1.4f, 3.2f));
                var inDoor = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.bounds.Intersects(doorway) &&
                    (r.name.StartsWith("SM_Window") || r.name.StartsWith("SM_ExternalWall_Baseflor_WindowFrame"))).Select(r => r.name).ToArray();
                Assert.IsEmpty(inDoor, "Nothing of the old kitchen window stands in the annex door: " + string.Join(", ", inDoor));
                var views = new (string Name, float X, float Y, float Z, float Yaw)[] {
                    ("Weg Sued", -0.2f, -10.44f, -268f, 0), ("Treppe Sued", -0.2f, -10.44f, -258f, 0), ("Tuer Sued", -0.2f, -8.4f, -247.5f, 0),
                    ("Halle Sued", -0.2f, -8.4f, -238f, 0), ("Flur Mitte nach West", -1f, -8.4f, -228.5f, 270), ("Flur Mitte nach Ost", -1f, -8.4f, -228.5f, 90),
                    ("Flur West Treppe", -20f, -8.4f, -228.5f, 90), ("Kueche", -22f, -8.4f, -219f, 180), ("Westseite aussen", -34f, -10.44f, -228.5f, 90),
                    ("Fern Sued", -0.2f, -10.44f, -290f, 0) };
                var camGo = new GameObject("Budget camera"); camGo.transform.SetParent(root.transform, false);
                var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 48f; cam.aspect = 16f / 9f; cam.nearClipPlane = .12f; cam.farClipPlane = 300f; cam.enabled = false;
                var lods = root.GetComponentsInChildren<LODGroup>(true);
                var inLods = new HashSet<Renderer>(lods.SelectMany(l => l.GetLODs().SelectMany(level => level.renderers)).Where(r => r));
                var loose = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => !inLods.Contains(r)).ToArray();
                Assert.IsTrue(loose.Any(r => r.name == "OG_Decke"), "The flat ceiling is a renderer outside any LOD group and counts on its own.");
                float halfTan = Mathf.Tan(24f * Mathf.Deg2Rad);
                var demo = new Vector3(28.205f, 0f, 254f);
                foreach (var v in views)
                {
                    var rotation = Quaternion.Euler(12f, v.Yaw, 0f);
                    var focus = new Vector3(v.X, v.Y, v.Z) + demo + Vector3.up * .6f;
                    camGo.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * 4.2f, rotation);
                    var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                    var eye = camGo.transform.position;
                    float ox = Mathf.Max(.22f - eye.x, 0f, eye.x - 53.95f), oz = Mathf.Max(8.27f - eye.z, 0f, eye.z - 42.88f);
                    bool inside = ox == 0f && oz == 0f, far = ox * ox + oz * oz > 36f;
                    long tris = 0; int drawn = 0;
                    foreach (var lod in lods)
                    {
                        var levels = lod.GetLODs();
                        var scale = lod.transform.lossyScale;
                        float size = lod.size * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                        float height = size * .5f / (Mathf.Max(Vector3.Distance(eye, lod.transform.TransformPoint(lod.localReferencePoint)), .001f) * halfTan) * .7f;
                        int pick = -1;
                        for (int i = 0; i < levels.Length; i++) if (height >= levels[i].screenRelativeTransitionHeight) { pick = i; break; }
                        string group = lod.transform.parent.name;
                        bool walked = group == "Boeden" && lod.transform.TransformPoint(lod.localReferencePoint).y < -6f;
                        // The runtime side rule (ResourceLandPresentation.ApplyMansionDetail): far outside, the rooms are not drawn at all;
                        // inside, LODGroup.ForceLOD draws the porch, surroundings and roof at their coarsest level even where distance alone
                        // would cull them, so they count then too.
                        if (far && !walked && (group == "Boeden" || group == "EG_Innen" || group == "EG_Moebel" || group == "OG")) continue;
                        if (inside && (group == "Veranda" || group == "Umfeld" || group == "Dach")) pick = levels.Length - 1;
                        else if (pick < 0) continue;
                        foreach (var r in levels[pick].renderers)
                            if (r && GeometryUtility.TestPlanesAABB(planes, r.bounds)) { tris += r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3; drawn++; }
                    }
                    // Renderers outside any LOD group (the upper floor's flat ceiling) draw whenever they are in view, unless the side rule
                    // hides the rooms from far outside.
                    foreach (var r in loose)
                    {
                        string group = r.transform.parent.name;
                        if (far && (group == "EG_Innen" || group == "EG_Moebel" || group == "OG" || group == "Boeden")) continue;
                        if (r.enabled && r.gameObject.activeInHierarchy && GeometryUtility.TestPlanesAABB(planes, r.bounds))
                        { tris += r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3; drawn++; }
                    }
                    TestContext.WriteLine("MANSION_BUDGET " + v.Name + ": " + tris + " triangles, " + drawn + " renderers");
                    Assert.LessOrEqual(tris, 350000, v.Name + " stays within the tablet's triangle budget");
                    Assert.LessOrEqual(drawn, 800, v.Name + " stays within the tablet's renderer budget");
                }
                Object.DestroyImmediate(camGo);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void TheHouseStandsOnTheMansionRouteWithItsAnchorFiguresAndAnnex()
        {
            MansionArtGuard.Require(PrefabPath);
            Scene scene = EditorSceneManager.OpenScene(MansionArtGuard.ScenePath, OpenSceneMode.Additive);
            try
            {
                var route = scene.GetRootGameObjects().Single(r => r.name == "Bauwerke").transform.Find("HauntedMansion_Seitenpfad");
                Assert.IsNotNull(route);
                var house = route.Find("Mansion_Hivemind");
                Assert.IsNotNull(house, "The new house is an authored child of the Mansion route.");
                Assert.AreEqual(PrefabPath, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(house));
                Assert.That(Vector3.Distance(house.localPosition, new Vector3(452.96835f, 73.9f, 559.22504f)), Is.LessThan(.0001f),
                    "Prefab space is the rules' mansion frame; the ground floor (-8.4) lies at the west wing's 65.5 m.");
                Assert.That(Quaternion.Angle(house.localRotation, Quaternion.Euler(0f, 12f, 0f)), Is.LessThan(.001f));
                foreach (var old in new[] { "Mansion_Vorhalle", "Mansion_KorridorErstesZimmer", "Mansion_ZweitesZimmerSeitenkammer", "Mansion_FestsaalNordgalerie" })
                    Assert.IsNull(route.Find(old), old + " gave way to the original house's rooms.");
                var anchor = route.Find("Mansion_Eingang");
                Assert.IsNotNull(anchor);
                Assert.AreEqual("SM_ExternalWall_Baseflor_DoorFrame01_LOD0", anchor.GetComponent<MeshFilter>().sharedMesh.name);
                Assert.IsTrue(anchor.GetComponent<MeshRenderer>().enabled);
                var frame = house.GetComponentsInChildren<Transform>(true).Single(t => t.name == "SM_ExternalWall_Baseflor_DoorFrame012");
                Assert.IsFalse(frame.gameObject.activeSelf, "The house's own south door frame gives way to the anchor.");
                Assert.That(Vector3.Distance(anchor.position, frame.GetComponent<LODGroup>().GetLODs()[0].renderers[0].transform.position), Is.LessThan(.001f));
                // The quest figures on the rules' places (ResourceLandExpedition, millimetres): keeper, candle, traveler, bowl table, bowl.
                foreach (var (name, x, z) in new[] { ("Mansion_Laternenmeister", 479.299f, 559.967f), ("Mansion_LoreKerze", 482.957f, 565.631f),
                    ("Mansion_Reisender", 480.268f, 586.650f), ("Mansion_Schalentisch", 481.053f, 587.455f), ("Mansion_Holzschale", 481.053f, 587.455f) })
                {
                    var t = route.Find(name);
                    Assert.IsNotNull(t, name);
                    Assert.That(Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(x, z)), Is.LessThan(.01f), name + " on the rules' place");
                    Assert.That(t.position.y, Is.GreaterThanOrEqualTo(65.49f), name + " on the floor or above it");
                }
                var annex = route.Find("Mansion_Anbau");
                Assert.IsNotNull(annex, "The annex joins the kitchen's west door to the west wing.");
                CollectionAssert.AreEquivalent(new[] { "Anbau_Boden_Westfluegel", "Anbau_Boden", "Anbau_Nordwand_A", "Anbau_Nordwand_B", "Anbau_Decke" },
                    annex.Cast<Transform>().Select(t => t.name).ToArray());
                Assert.IsEmpty(annex.GetComponentsInChildren<Collider>(true));
                foreach (var moved in new[] { house, anchor, annex })
                    Assert.IsTrue(moved.GetComponentsInChildren<Transform>(true).All(t => GameObjectUtility.GetStaticEditorFlags(t.gameObject) == 0),
                        moved.name + " moves with the Wildwood's runtime offset, so nothing in it may be static (the rest of the scene is not either).");
                var ground = scene.GetRootGameObjects().Single(r => r.name == "Wildwood").transform;
                foreach (var chunk in new[] { "Wildwood_9_10", "Wildwood_9_11", "Wildwood_10_10", "Wildwood_10_11" })
                {
                    var mesh = ground.Find(chunk).GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(chunk + "_Hivemind", mesh.name, "The ground around the new house is reshaped (forecourt, plinth, embankment).");
                    Assert.AreSame(mesh, ground.Find(chunk).GetComponent<MeshCollider>().sharedMesh);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
