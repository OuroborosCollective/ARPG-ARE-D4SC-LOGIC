#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed class OldStoreGateTests : EntryArtRuntimeFixture
    {
        private void AssertStoreWalls(Transform gate)
        {
            var segments = gate.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name == "OldStore_Wall" || t.name == "OldStore_SealedGate_Flank").ToArray();
            Assert.AreEqual(18, segments.Count(t => t.name == "OldStore_Wall"));
            Assert.AreEqual(4, segments.Count(t => t.name == "OldStore_SealedGate_Flank"));
            bool dressed = segments.All(t => t.GetComponentsInChildren<MeshRenderer>()
                .Any(r => r.name.StartsWith("Art_OldStoreRavenhold", System.StringComparison.Ordinal)));
            string label = dressed ? "speichermauer" : "speichermauer-vorher";
            Photograph(label+"-tor",new Vector3(-1.3f,2.7f,9.5f),new Vector3(0,2.85f,21));
            Photograph(label+"-west",new Vector3(-6.3f,2.15f,-7f),new Vector3(-12f,1.3f,1f));
            Assert.IsTrue(dressed, "Die 22 Speicherwandsegmente brauchen ihr originales Ravenhold-Mauerwerk.");
            foreach (var t in segments)
            {
                bool side = t.name == "OldStore_Wall";
                var art = t.Find(side ? "Art_OldStoreRavenholdSide" : "Art_OldStoreRavenholdFlank");
                Assert.IsNotNull(art);
                var mesh = art.GetComponent<MeshFilter>().sharedMesh;
                var renderer = art.GetComponent<MeshRenderer>();
                Assert.AreEqual(2,mesh.subMeshCount);
                var mats=renderer.sharedMaterials;
                CollectionAssert.AreEqual(new[]{"b4d7b5aec36772d5683c291f69039253","54ae01b849e084f38849106ff6216f37"},
                    mats.Select(m => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(m))).ToArray());
                Assert.IsTrue(mats.All(m => m.shader.isSupported && m.mainTexture && m.GetTexture("_BumpMap")));
                Assert.That(Vector3.Distance(renderer.bounds.center,t.position),Is.LessThan(.02f));
                var size = side ? new Vector3(1f,3f,6f) : new Vector3(5f,3.4f,1f);
                Assert.That(Vector3.Distance(renderer.bounds.size,size),Is.LessThan(.02f));
                Assert.IsFalse(t.GetComponent<Renderer>().enabled);
                Assert.IsFalse(t.GetComponentsInChildren<Collider>(true).Any(c => c.enabled));
            }
            Assert.IsTrue(Game.CanStand(-6100,9200));
            var west = segments.Where(t => t.name == "OldStore_Wall" && t.position.x < 0 && t.position.z >= 6f)
                .Select(t => t.Find("Art_OldStoreRavenholdSide").GetComponent<Renderer>()).ToArray();
            Vector3 eye = new Vector3(-6.1f, 2.4f, 9.2f), focus = new Vector3(-12.1f, 1.35f, 15f);
            Compare("speichermauer-west-fussweg",focus,eye-focus,west,new Renderer[0]);
            Assert.IsTrue(Game.CanStand(11550,-18000) && Game.CanStand(-11550,-18000));
            Assert.IsFalse(Game.CanStand(11551,-18000) || Game.CanStand(-11551,-18000));
            TestContext.WriteLine("Ravenhold: 18 Seitenwände und 4 Torflanken. Alle 22 Texturbindungen und Außenkanten überprüft.");
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator FollowTheThreeCluesAndWalkThroughTheStoreGate()
        {
            if (new[] { "OldStoreRavenholdSide", "OldStoreRavenholdFlank", "OldStoreDarkwoodDoors", "OldStoreCastleArch" }.Any(k => !PassiveArtVisuals.Has(k)))
                Assert.Ignore("Braucht Ravenhold-Mauerwerk, Darkwood-Flügel und Castle-Forge-Bogen (Kaufpakete, nie im Repository).");
            // Resume at the mill after the fourth clue. Subsequent clues, the seal, and both passages are exercised in play.
            var profile = CharacterProgression.CreateEntryProfile();
            typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(profile, null);
            for (int i = 0; i < 4; i++)
                typeof(CharacterProgression).GetMethod("DiscoverHungerClue", Hidden).Invoke(profile, null);
            typeof(CharacterProgression).GetMethod("ChooseHungerSupply", Hidden).Invoke(profile, new object[] { HungerChoice.Protect });
            typeof(CharacterProgression).GetMethod("TravelHunger", Hidden).Invoke(profile, new object[] { 4, false });
            Boot(profile);
            Walk(0, 24000);
            TravelTo(5);
            yield return null;
            Walk(0, 0); Walk(-6500, 0);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.StoreBandage).Accepted);
            Walk(0, 0); Walk(0, -3000); Walk(6500, -3000);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.StoreTracks).Accepted);
            Walk(0, -3000); Walk(0, 18000);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectSeal).Accepted);
            Assert.AreEqual(7, Game.Progression.Investigation.Clues);
            Assert.IsFalse(Game.CanStand(0, 21000));
            Present();
            var gate = Find("OldStore_SealedGate");
            AssertStoreWalls(gate);
            Vector3 eye = new Vector3(1.1f, 2.45f, 13.6f), focus = new Vector3(0, 2.65f, 21);
            var arch = GameObject.Find("OldStore_StoneArch");
            var hash = Game.ComputeWorldHash();
            Photograph(arch ? "alter-speicher-geschlossen" : "alter-speicher-ausgangszustand", eye, focus);
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            Assert.IsNotNull(arch, "Der Torbogen aus Castle Forge fehlt über dem Speichersiegel.");
            Assert.AreEqual(gate.gameObject.scene, arch.scene);
            var stone = arch.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "Voussoirs");
            Assert.IsNotNull(stone);
            Assert.AreEqual("7e2d138251dd81e3b870c4c9bf21a49e", AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(stone.GetComponent<MeshFilter>().sharedMesh)));
            Assert.AreEqual("2028f00b4e0d1a9538006a3ae11a0be9", AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(stone.sharedMaterial)));
            Assert.IsTrue(stone.sharedMaterial && stone.sharedMaterial.mainTexture && stone.sharedMaterial.shader.isSupported);
            Assert.AreEqual(0, arch.GetComponentsInChildren<Collider>(true).Length);
            Assert.That(stone.bounds.min.y, Is.InRange(3.30f, 3.40f));
            Assert.That(stone.bounds.center.x, Is.EqualTo(0f).Within(.02f));
            Assert.That(stone.bounds.size.x, Is.EqualTo(5.10f).Within(.03f));
            var jambs = arch.GetComponentsInChildren<MeshRenderer>().Where(r =>
                AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(r.GetComponent<MeshFilter>().sharedMesh)) ==
                    "31913efe6c34a7e45819b32785c8577d").OrderBy(r => r.bounds.center.x).ToArray();
            Assert.AreEqual(2, jambs.Length, "Der Bogen braucht zwei sichtbare Castle-Forge-Auflager bis zum Boden.");
            for (int i = 0; i < jambs.Length; i++)
            {
                var bounds = jambs[i].bounds;
                Assert.AreSame(stone.sharedMaterial, jambs[i].sharedMaterial);
                Assert.That(bounds.min.y, Is.EqualTo(0f).Within(.01f));
                Assert.That(bounds.max.y, Is.EqualTo(stone.bounds.min.y).Within(.02f));
                float openingEdge = i == 0 ? -bounds.max.x : bounds.min.x;
                Assert.That(openingEdge, Is.InRange(2f, 2.04f));
            }
            Photograph("alter-speicher-toranlage", new Vector3(-1.3f, 2.7f, 9.5f), new Vector3(0, 2.85f, 21));
            var wood = gate.Find("Art_OldStoreDarkwoodDoors");
            Assert.IsNotNull(wood, "Beide bemalten Torflügel mit ihren Beschlägen fehlen im vier Meter breiten Durchgang.");
            var leaves = wood.GetComponentsInChildren<MeshRenderer>();
            Assert.AreEqual(2, leaves.Count(r => r.sharedMaterial.name == "Door_Plank_low_01"));
            Assert.AreEqual(2, leaves.Count(r => r.sharedMaterial.name == "Doors_Handle_low_01"));
            Assert.IsTrue(leaves.All(r => r.enabled && r.sharedMaterial.shader.isSupported && r.sharedMaterial.mainTexture && r.sharedMaterial.GetTexture("_BumpMap")));
            Assert.AreEqual(0, wood.GetComponentsInChildren<Collider>(true).Length);
            Assert.IsFalse(gate.GetComponent<Renderer>().enabled);
            Compare("alter-speicher-torbogen", focus, eye - focus, jambs.Concat(new[] { stone }).ToArray(), new Renderer[0]);
            Compare("alter-speicher-torfluegel", focus, eye - focus, leaves, new[] { gate.GetComponent<Renderer>() });

            var actions = (HungerAction[])typeof(ArenaRuntime).GetMethod("InvestigationActions", Hidden).Invoke(_runtime, null);
            CollectionAssert.Contains(actions, HungerAction.OpenDungeonSeal);
            var pending = typeof(ArenaRuntime).GetField("_pendingHungerAction", Hidden);
            pending.SetValue(_runtime, (int)HungerAction.OpenDungeonSeal);
            _runtime.enabled = true;
            for (int f = 0; f < 240 && (int)pending.GetValue(_runtime) >= 0; f++) yield return null;
            _runtime.enabled = false;
            Assert.AreEqual(SealApproach.Investigated, Game.Progression.Investigation.Approach);
            Present();
            Assert.IsFalse(gate.gameObject.activeSelf);
            Assert.IsTrue(stone.gameObject.activeInHierarchy && stone.enabled);
            Assert.IsTrue(Game.CanStand(1549,21000) && Game.CanStand(-1549,21000));
            Assert.IsFalse(Game.CanStand(1550,21000) || Game.CanStand(-1550,21000));
            Photograph("alter-speicher-offen", eye, focus);
            Walk(0, 24000); TravelTo(6);
            yield return null;
            Assert.IsTrue(Game.InDungeon && Game.Progression.Dungeon.Depth == 1);
            ulong seed = Game.Progression.Dungeon.Seed;
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot), out var inCrypt));
            Assert.AreEqual(seed, inCrypt.Dungeon.Seed);
            Assert.AreEqual(SealApproach.Investigated, inCrypt.Investigation.Approach);
            Walk(0, -24000); TravelTo(5);
            yield return null;
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot), out var returned));
            Assert.AreEqual(7, returned.Investigation.Clues);
            Assert.AreEqual(SealApproach.Investigated, returned.Investigation.Approach);
            Assert.AreEqual(seed, returned.Dungeon.Seed);
            Assert.IsFalse(Find("OldStore_SealedGate").gameObject.activeSelf);
            Assert.IsTrue(Find("OldStore_StoneArch").gameObject.activeInHierarchy);
            TestContext.WriteLine("Mühle → Speicher: drei Spuren → Siegelmechanismus → generierte Krypta, Ebene 1 → Speicher. Gespeicherter Seed " + seed + ". Durchgang bei ±1549 mm frei, bei ±1550 mm gesperrt.");
        }
    }
}
#endif
