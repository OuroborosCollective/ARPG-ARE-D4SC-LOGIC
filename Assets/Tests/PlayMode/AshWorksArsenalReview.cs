using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [Serializable] private sealed class ArsenalAsset
        {
            public string id,name,slot,prefab;
            public int meshCount,vertices;
        }
        [Serializable] private sealed class ArsenalAssetList
        {
            public List<ArsenalAsset> entries=new List<ArsenalAsset>();
        }
        private static GameObject AuthoredRelicSource(RegionalRelic id)
        {
            var method=typeof(ArenaRuntime).GetMethod("RegionalSourcePrefab",BindingFlags.Static|BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            return (GameObject)method.Invoke(null,new object[]{id});
        }

        private void CheckLiveHand(RegionalRelic id,HumanBodyBones side)
        {
            var live=ArtisanOne("Equipped_"+id);
            var avatar=ArtisanOne("Wanderer").GetComponentsInChildren<Animator>().Single(a=>a.isHuman&&a.avatar&&a.runtimeAnimatorController);
            var hand=avatar.GetBoneTransform(side);
            Assert.IsTrue(live.IsChildOf(hand),id+" does not project to the actor's actual hand");
            var meshes=new HashSet<Mesh>(AuthoredRelicSource(id).GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh));
            Assert.IsTrue(live.GetComponentsInChildren<MeshFilter>(false).Any(f=>f.sharedMesh&&meshes.Contains(f.sharedMesh)),id+" displays different geometry than its acquired item");
        }

        [Test]
        public void WorkshopModelsAndAschepassMaterialsLoadFromTheShippedProject()
        {
            CheckWorkshopCatalog();
            foreach (string key in new[] { "StoneOutcrop", "ShaleLedge", "BloodcapBank", "CryptArch", "RibPillar", "CaveMouth", "Brazier", "GrainBay" })
            {
                var prefab = Resources.Load<GameObject>("ARE/Borderland/" + key);
                Assert.IsNotNull(prefab, key);
                var detail = prefab.GetComponentsInChildren<Transform>(true).Single(t => t.name == "AschepassDetail");
                var meshes = detail.GetComponentsInChildren<MeshFilter>(true);
                Assert.IsNotEmpty(meshes, key);
                foreach (var mesh in meshes)
                {
                    Assert.IsTrue(mesh.sharedMesh && mesh.sharedMesh.vertexCount > 0, key + " missing mesh reference");
                    var materials = mesh.GetComponent<Renderer>().sharedMaterials;
                    Assert.IsNotEmpty(materials, key);
                    foreach (var material in materials)
                        Assert.IsTrue(material && material.shader && material.shader.isSupported &&
                            material.shader.name != "Hidden/InternalErrorShader", key + " lost a shader or material reference");
                }
            }
        }

        private static RegionalRelic[] LootSetPieces()
        {
            return AschenwachtGear.Pieces.Concat(NachtvesperSet.Pieces).Concat(RotfaehrteSet.Pieces)
                .Concat(RusskantorSet.Pieces).Concat(ThreeOrderSet.All.SelectMany(set => set.Pieces)).ToArray();
        }

        [Test, Category("PrivateArt")]
        public void EveryRegionalLootSetPieceLoadsItsEquippedGeometry()
        {
            var pieces = LootSetPieces();
            Assert.AreEqual(48, pieces.Length);
            // Without any fitted loot prefab (GitHub's run) the geometry check has nothing to load; once one is provisioned,
            // every piece must be.
            if (pieces.All(id => AuthoredRelicSource(id) == null) &&
                string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_REQUIRE_PRIVATE_ART")))
                Assert.Ignore("Requires the private fitted loot prefabs");
            foreach (var id in pieces)
            {
                var prefab = AuthoredRelicSource(id);
                Assert.IsNotNull(prefab, "Missing fitted loot prefab " + id);
                var skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var meshes = prefab.GetComponentsInChildren<MeshFilter>(true).Select(filter => filter.sharedMesh)
                    .Concat(skins.Select(skin => skin.sharedMesh)).ToArray();
                Assert.IsNotEmpty(meshes, id + " missing mesh");
                foreach (var mesh in meshes)
                {
                    Assert.IsNotNull(mesh, id + " unbound mesh");
                    Assert.Greater(mesh.vertexCount, 12, id.ToString());
                    Assert.Greater(mesh.GetIndexCount(0), 24u, id.ToString());
                }
                foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    Assert.IsNotEmpty(renderer.sharedMaterials, id + " missing material");
                    foreach (var material in renderer.sharedMaterials)
                        Assert.IsTrue(material && material.shader && material.shader.isSupported &&
                            material.shader.name != "Hidden/InternalErrorShader", id + " invalid material");
                }
                var hand = RegionalRelics.HandDefinition(id);
                if (hand != null)
                    Assert.AreSame(prefab, Resources.Load<GameObject>("ARE/Visuals/" + hand.VisualKey), id.ToString());
            }
        }

        private static void CheckWorkshopCatalog()
        {
            // The workshop's 23 pieces lie in the world. Orsel's staff (M_Heilerstab) is handed over by her and borrows a
            // skinned staff model from the weapon catalog, so it is no workshop piece. The Brennerhof's spear and halberd
            // (owner 2026-11-25) come from the private Brennerhof pack, not from the shipped workshop: they are checked apart.
            var catalog=new ArsenalAssetList();
            var kiln=RegionalRelics.All.Where(id=>RegionalRelics.Location(id).StartsWith("Brennerhof",System.StringComparison.Ordinal)).ToList();
            var all=RegionalRelics.All.Where(id => id <= RegionalRelic.G_Schuerhaken).ToList();
            var granted=RegionalRelics.All.Where(RegionalRelics.GrantedOnly).ToArray();
            var drops=LootSetPieces();
            Assert.AreEqual(23,all.Count);
            Assert.AreEqual(2,kiln.Count);
            // Serach's brass pendant (#181) is handed over for Wärme and has no model of its own.
            CollectionAssert.AreEquivalent(new[] { RegionalRelic.M_Heilerstab, RegionalRelic.S_Messinganhaenger }, granted);
            Assert.AreEqual(48, drops.Distinct().Count());
            CollectionAssert.AreEquivalent(RegionalRelics.All, all.Concat(granted).Concat(kiln).Concat(drops).ToArray());
            foreach(var id in kiln)
            {
                var hand=RegionalRelics.HandDefinition(id);
                Assert.IsNotNull(hand,id+" missing hand combat definition");
                var pickup=AuthoredRelicSource(id);
                if(pickup!=null)Assert.AreSame(pickup,Resources.Load<GameObject>("ARE/Visuals/"+hand.VisualKey),id+" configured hand visual differs from the pickup");
            }
            foreach(var id in all)
            {
                var prefab=AuthoredRelicSource(id);Assert.IsNotNull(prefab,"Missing native fund prefab "+id);
                var clone=UnityEngine.Object.Instantiate(prefab);clone.name="AshWorks_ProfileView_"+id;
                try
                {
                    var meshes=clone.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh).Select(f=>f.sharedMesh).Distinct().ToArray();
                    Assert.IsNotEmpty(meshes,"No imported mesh on "+id);
                    foreach(var mesh in meshes)
                    {
                        Assert.Greater(mesh.vertexCount,12,id+" empty or surrogate");
                        Assert.Greater(mesh.GetIndexCount(0),24u,id+" empty triangles");
                    }
                    foreach(var renderer in clone.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        Assert.IsNotEmpty(renderer.sharedMaterials,id+" lacks materials");
                        foreach(var mat in renderer.sharedMaterials)
                            Assert.IsTrue(mat&&mat.shader&&mat.shader.isSupported&&mat.shader.name!="Hidden/InternalErrorShader",id+" invalid project material");
                    }
                    var slot=RegionalRelics.Slot(id);var hand=RegionalRelics.HandDefinition(id);
                    if(slot==RegionalRelicSlot.Weapon||slot==RegionalRelicSlot.Shield)
                    {
                        Assert.IsNotNull(hand,id+" missing hand combat definition");
                        var actual=Resources.Load<GameObject>("ARE/Visuals/"+hand.VisualKey);
                        Assert.AreSame(prefab,actual,id+" configured hand visual differs from the pickup");
                    }
                    catalog.entries.Add(new ArsenalAsset{id=id.ToString(),name=RegionalRelics.Name(id),slot=slot.ToString(),
                        prefab=prefab.name,meshCount=meshes.Length,vertices=meshes.Sum(m=>m.vertexCount)});
                }
                finally{UnityEngine.Object.DestroyImmediate(clone);}
            }
            foreach(string name in new[]{"R_Wangenmaske","R_Gratharnisch","R_Scharrstulpe_L","R_Scharrstulpe_R","R_Gratschiene_L","R_Gratschiene_R"})
                Assert.IsNotNull(Resources.Load<GameObject>("ARE/Visuals/Werkarsenal/"+name),name+" missing from wearable Rattler set");
            ArtisanWrite("Werkarsenal-Katalog.json",System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(catalog,true)));

        }

        [UnityTest, Category("PrivateArt")]
        public IEnumerator RegionalArsenalModelsAndLiveHandsMatchTheCatalog()
        {
            CheckWorkshopCatalog();
            yield return ReachArtisanRoad();AshWorksJourney.Walk(Game,0,-2000);
            yield return StoryAction(HungerAction.InspectTrail);
            yield return ClaimAndEquipArtisan(RegionalRelic.G_Zollmesser,5700,-9700,true);
            CheckLiveHand(RegionalRelic.G_Zollmesser,HumanBodyBones.RightHand);
            yield return ClaimAndEquipArtisan(RegionalRelic.G_Ziegelschild,9800,-1000,true);
            CheckLiveHand(RegionalRelic.G_Ziegelschild,HumanBodyBones.LeftHand);
            var hero=ArtisanOne("Wanderer");var hands=CheckWearables(hero,new[]{"Equipped_G_Zollmesser","Equipped_G_Ziegelschild"},true);
            ArtisanPortrait("Zollmesser-und-Ziegelschild",hero,hands,false);
            AshWorksJourney.Walk(Game,-5100,-12600,820);yield return StoryAction(HungerAction.ClaimRegionalRelic);
            var equipment=Game.Progression.Equipment;
            Assert.IsTrue(equipment.OwnsRegionalRelic(RegionalRelic.G_Ofengabel));
            string before=Game.Progression.SaveString();
            Assert.IsFalse(Game.TrySetRegionalRelicEquipped(RegionalRelic.G_Ofengabel,true));
            Assert.AreEqual(before,Game.Progression.SaveString());
            Assert.IsTrue(Game.TryUnequipWeapon(true));Assert.IsTrue(Game.TrySetRegionalRelicEquipped(RegionalRelic.G_Ofengabel,true));
            ProjectCameraFrame();yield return null;
            CheckLiveHand(RegionalRelic.G_Ofengabel,HumanBodyBones.RightHand);
            Assert.IsFalse(ArtisanSceneObjects().Any(t=>t.name=="Equipped_G_Ziegelschild"));
            Assert.IsFalse(ArtisanSceneObjects().Any(t=>t.name=="Equipped_G_Zollmesser"));
            Assert.IsTrue(CharacterProgression.TryLoad(Game.Progression.SaveString(),NativeJourneyMaps,out var restored));
            Assert.AreEqual("G_Ofengabel",restored.Equipment.Weapon.Definition.Id);
        }
    }
}
