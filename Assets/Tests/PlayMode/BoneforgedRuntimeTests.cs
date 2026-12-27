using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Category("PrivateArt"), Timeout(180000)]
        public IEnumerator BoneforgedCryptDropsMountAndReload()
        {
            RequirePrivateArt(WeaponCatalog.CryptWeapons.Select(x => x.VisualKey).ToArray());
            Assert.AreEqual(5, Game.LootRevision);
            _runtime.enabled = false;
            Animator Hero() => ArtisanOne("Wanderer").GetComponentsInChildren<Animator>()
                .Single(a => a.isHuman && a.avatar && a.avatar.isValid && a.runtimeAnimatorController);
            Transform RightHand() => Hero().GetBoneTransform(HumanBodyBones.RightHand);
            var character = Game.Progression;
            var gear = character.Equipment;
            gear.Enable(character);
            var generate = typeof(LootCatalog).GetMethod("GenerateCrypt", Flags);
            var collect = typeof(CharacterProgression).GetMethod("CollectItem", Flags);
            var update = typeof(ArenaRuntime).GetMethod("UpdateEquipmentPresentation", Flags);
            var pending = new HashSet<string>(WeaponCatalog.CryptWeapons.Select(x => x.Id));
            var meshes = new HashSet<Mesh>();
            Assert.AreEqual(6, pending.Count);
            for (ulong seed = 1; seed <= 2000 && pending.Count != 0; seed++)
            {
                var layout = CryptDungeonLayout.Create(seed, 1, CryptDungeonLayout.CurrentRevision);
                var m = layout.Monster(0);
                var receipt = (LootItem)generate.Invoke(LootCatalog.Version5, new object[] {
                    seed, System.Numerics.BigInteger.One, 50UL, m.Id, m.Kind, character.LifetimeKills + 1 });
                if (receipt == null || receipt.CatalogRevision != 5) continue;
                var def = gear.ForItem(receipt).Definition;
                if (!pending.Remove(def.Id)) continue;
                character.RecordKill();
                Assert.AreEqual(true, collect.Invoke(character, new object[] { receipt }), def.Id);
                Assert.IsTrue(Game.TryEquipWeapon(receipt.KillOrdinal), def.Id);
                update.Invoke(_runtime, null);
                yield return null;
                var equipped = ArtisanOne("Equipped_" + def.Id);
                Assert.IsTrue(equipped.IsChildOf(RightHand()), def.Id);
                var r = equipped.GetComponentsInChildren<MeshRenderer>().Single();
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(r.enabled && r.gameObject.activeInHierarchy && mesh && meshes.Add(mesh), def.Id);
                Assert.IsTrue(r.sharedMaterial.shader.isSupported, def.Id);
                foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(slot), def.Id + slot);
                Assert.Less(r.bounds.SqrDistance(RightHand().position), .04f, def.Id);
                // Save through the normal pause path, then discard the entire scene and runtime.
                typeof(ArenaRuntime).GetMethod("OnApplicationPause", Flags).Invoke(_runtime, new object[] { true });
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var checkpoint));
                Assert.AreEqual(def.Id, checkpoint.Equipment.Weapon?.Definition.Id);
                Assert.IsTrue(SceneManager.SetActiveScene(_previous));
                yield return SceneManager.UnloadSceneAsync(_scene);
                Assert.IsTrue(equipped == null);
                _scene = SceneManager.CreateScene("AshenEntry");
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                _runtime = StartEntryInFixtureSlot("BoneforgedReload");
                _runtime.enabled = false;
                yield return null;
                Assert.AreNotSame(character, Game.Progression);
                character = Game.Progression;
                gear = character.Equipment;
                Assert.AreEqual(def.Id, gear.Weapon?.Definition.Id);
                Assert.AreEqual(receipt.KillOrdinal, gear.Weapon.Ordinal);
                var restored = ArtisanOne("Equipped_" + def.Id);
                Assert.IsTrue(restored.IsChildOf(RightHand()), def.Id);
                var mounted = restored.GetComponentsInChildren<MeshRenderer>().Single();
                Assert.IsTrue(mounted.enabled && mounted.gameObject.activeInHierarchy, def.Id);
                Assert.AreSame(mesh, mounted.GetComponent<MeshFilter>().sharedMesh, def.Id);
                Debug.Log("BONEFORGED_HAND " + def.Id + " " + mesh.name + " " + mesh.GetIndexCount(0) / 3);
                Assert.IsTrue(Game.TryUnequipWeapon());
                update.Invoke(_runtime, null);
                yield return null;
                Assert.IsFalse(Find("Equipped_" + def.Id));
            }
            Assert.IsEmpty(pending);
        }
    }
}
