using System.Collections;
using System.Collections.Generic;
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
        [UnityTest, Category("PrivateArt"), Timeout(180000)]
        public IEnumerator BoneforgedCryptDropsMountAndReload()
        {
            RequirePrivateArt(WeaponCatalog.CryptWeapons.Select(x => x.VisualKey).ToArray());
            Assert.AreEqual(5, Game.LootRevision);
            _runtime.enabled = false;
            var avatar = ArtisanOne("Wanderer").GetComponentsInChildren<Animator>()
                .Single(a => a.isHuman && a.avatar && a.avatar.isValid && a.runtimeAnimatorController);
            var hand = avatar.GetBoneTransform(HumanBodyBones.RightHand);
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
                Assert.IsTrue(equipped.IsChildOf(hand), def.Id);
                var r = equipped.GetComponentsInChildren<MeshRenderer>().Single();
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(r.enabled && r.gameObject.activeInHierarchy && mesh && meshes.Add(mesh), def.Id);
                Assert.IsTrue(r.sharedMaterial.shader.isSupported, def.Id);
                foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(slot), def.Id + slot);
                Assert.Less(r.bounds.SqrDistance(hand.position), .04f, def.Id);
                Assert.IsTrue(CharacterProgression.TryLoad(character.SaveString(), out var loaded), def.Id);
                Assert.AreEqual(def.Id, loaded.Equipment.Weapon.Definition.Id);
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
