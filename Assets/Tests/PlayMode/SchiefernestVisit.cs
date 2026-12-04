using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Category("PrivateArt")]
        public IEnumerator SchiefernestTideChapelWalk()
        {
            _runtime.enabled = false;
            var profile = CharacterProgression.CreateEntryProfile();
            DungeonFixtureSet(profile, "EntryAct", 7);
            var sim = new ArenaSimulation(71, profile, 1, LootCatalog.Version1);
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[]{sim, "Schiefernest"});
            yield return null;
            yield return null;
            MoveStory(0, -6000);
            MoveStory(18500, -6000);
            var eye = new Vector3(18.5f, 2.45f, -5.3f);
            var focus = new Vector3(20.3f, 4f, 13);
            WorldDesignPhoto("Schwelle", eye, focus, 65);
            Assert.IsTrue(Game.CanStand(18500, 4500), "Bei x=18,5 m muss der Norddurchgang offen sein.");
            MoveStory(18500, 9500);
            MoveStory(23000, 19500);
            Assert.IsFalse(Game.CanStand(23000, 24500));
            Assert.IsFalse(Game.CanStand(24500, 4500));
            var wing = Find("Art_RegionWing7");
            var chapel = wing.GetComponentsInChildren<Transform>().Single(t => t.name == "Gezeitenkapelle");
            var renderers = chapel.GetComponentsInChildren<MeshRenderer>();
            Assert.IsTrue(renderers.Length >= 12);
            Assert.IsTrue(renderers.All(r => r.sharedMaterials.All(m => m && m.shader && m.shader.isSupported)));
            Assert.IsTrue(renderers.Any(r => r.sharedMaterials.Any(m => m.mainTexture)));
            Assert.AreEqual(2, chapel.GetComponentsInChildren<ParticleSystem>().Length);
            Assert.IsEmpty(chapel.GetComponentsInChildren<Collider>());
            // Use the rendered mesh itself to check clearance at waist and head height.
            var throat = chapel.Find("SM_FCK_Med_Wall_Archway_B_Tunnel_4m").GetComponentInChildren<MeshFilter>();
            var clearance = throat.gameObject.AddComponent<MeshCollider>();
            try {
                clearance.sharedMesh = throat.sharedMesh;
                Physics.SyncTransforms();
                foreach (float x in new[] {18.05f,18.5f,18.95f})
                    foreach (float height in new[] {.7f,1.8f}) {
                        var ray = new Ray(new Vector3(x,height,.8f), Vector3.forward);
                        Assert.IsFalse(clearance.Raycast(ray, out _, 7.3f), "Stein im Torprofil");
                    }
            } finally { Object.Destroy(clearance); }
            var idol = chapel.Find("Kultbild von Cthulhu").GetComponentInChildren<MeshRenderer>();
            var sculpt = idol.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(8338, (sculpt.GetIndexCount(0) + sculpt.GetIndexCount(1))/3);
            Assert.AreEqual(2, idol.sharedMaterials.Length);
            foreach (var m in idol.sharedMaterials) {
                Assert.IsTrue(m.GetTexture("_BaseMap") && m.GetTexture("_BumpMap") && m.GetTexture("_OcclusionMap"));
                Assert.AreEqual(1024, m.GetTexture("_BaseMap").width);
                Assert.AreSame(m.GetTexture("_MetallicGlossMap"), m.GetTexture("_OcclusionMap"));
            }
            var filters = chapel.GetComponentsInChildren<MeshFilter>();
            long triangles = filters.Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount)
                .Sum(i => (long)f.sharedMesh.GetIndexCount(i) / 3));
            Debug.Log("SCHIEFERNEST_COST renderers=" + renderers.Length + " triangles=" + triangles +
                " materials=" + renderers.SelectMany(r => r.sharedMaterials).Distinct().Count());
            var ledge = chapel.Find("Fels über dem Chor").GetComponentInChildren<MeshFilter>();
            Assert.AreEqual(1886, ledge.sharedMesh.GetIndexCount(0)/3);
            Assert.Greater(ledge.GetComponent<MeshRenderer>().bounds.min.y,10);
            MoveStory(23000,9500);
            MoveStory(23000,12000);
            typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[]{1f});
            yield return new WaitForSecondsRealtime(1.2f);
            var camera = Camera.main;
            var rig = camera.GetComponent<ArenaCameraRig>();
            Assert.IsTrue(rig && rig.enabled);
            var visible = GeometryUtility.CalculateFrustumPlanes(camera);
            Assert.IsTrue(renderers.Any(r => GeometryUtility.TestPlanesAABB(visible, r.bounds)), "Kapelle außerhalb der Spielkamera");
            WorldDesignPhoto("Spielkamera", camera.transform.position,
                camera.transform.position + camera.transform.forward * 10, camera.fieldOfView);
            WorldDesignPhoto("Apsis", new Vector3(20.5f, 2.3f, 8), new Vector3(24f, 4.1f, 23), 67);
            WorldDesignPhoto("Kultbild", new Vector3(22.8f, 2.45f, 19.3f), idol.bounds.center + Vector3.up*.65f, 59);
            MoveStory(18500, 9500);
            MoveStory(18500, -6000);
            MoveStory(0, -6000);
        }
    }
}
