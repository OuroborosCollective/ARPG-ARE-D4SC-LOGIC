using System.Collections;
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
        [UnityTest, Category("PrivateArt"), Timeout(600000)]
        public IEnumerator AdventurerFitsAllLootSetsDuringMotionAndSaveRoundTrip()
        {
            RequirePrivateArt("EntryHero", "Hero");
            _runtime.enabled = false;
            var avatar = Find("Wanderer").GetComponentsInChildren<Animator>(true)
                .Single(a => a.isHuman && a.avatar && a.avatar.isValid && a.runtimeAnimatorController);
            var fit = Resources.Load<RegionalBodyFit>("ARE/Visuals/RegionalFit_EntryHero");
            Assert.IsTrue(fit && fit.Adventurer && fit.Original && fit.Original.name == "AshenAdventurer_GameMesh");
            var body = avatar.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s => s.sharedMesh == fit.Original);
            var bones = body.bones;
            var bind = fit.Original.bindposes;

            SkinnedMeshRenderer CheckSkin(string label)
            {
                var mounted = ArtisanOne("Equipped_" + label).GetComponentsInChildren<SkinnedMeshRenderer>().Single();
                Assert.IsTrue(mounted.enabled && mounted.sharedMesh && mounted.sharedMesh.vertexCount > 0, label);
                Assert.AreSame(avatar.GetBoneTransform(HumanBodyBones.Hips), mounted.rootBone, label);
                var targets = mounted.bones;
                var poses = mounted.sharedMesh.bindposes;
                Assert.Greater(targets.Length, 0, label);
                Assert.AreEqual(targets.Length, poses.Length, label);
                for (int i = 0; i < targets.Length; i++)
                {
                    Assert.IsTrue(targets[i] && targets[i].IsChildOf(avatar.transform), label);
                    int index = System.Array.IndexOf(bones, targets[i]);
                    Assert.GreaterOrEqual(index, 0, label + " " + targets[i].name);
                    Assert.IsTrue(poses[i].Equals(bind[index]), label + " stale bind pose at " + targets[i].name);
                }
                return mounted;
            }

            // Arrange only the loot receipt. Each equip, projection, animation and save uses the game itself.
            var claim = typeof(WeaponEquipment).GetMethod("ClaimRegionalRelic", BindingFlags.Instance | BindingFlags.NonPublic);
            var update = typeof(ArenaRuntime).GetMethod("UpdateEquipmentPresentation", Flags);
            var gear = Game.Progression.Equipment;
            var sets = new[] { AschenwachtGear.Pieces.ToArray(), NachtvesperSet.Pieces.ToArray(),
                RotfaehrteSet.Pieces.ToArray(), RusskantorSet.Pieces.ToArray() }
                .Concat(ThreeOrderSet.All.Select(s => s.Pieces.ToArray())).ToArray();
            Assert.AreEqual(7, sets.Length);
            Assert.AreEqual(48, sets.SelectMany(s => s).Distinct().Count());
            int checkedSkins = 0, checkedWeapons = 0, checkedShoulders = 0;
            foreach (var set in sets)
            {
                foreach (var id in set)
                    Assert.AreEqual(true, claim.Invoke(gear, new object[] { Game.Progression, id }), id.ToString());
                var armour = set.Where(id => RegionalRelics.HandDefinition(id) == null).ToArray();
                var head = armour.Single(id => RegionalRelics.Slot(id) == RegionalRelicSlot.Head);
                foreach (var id in armour) Assert.IsTrue(Game.TrySetRegionalRelicEquipped(id, true), id.ToString());
                update.Invoke(_runtime, null);
                yield return null;
                Assert.AreSame(fit.HoodedUniform, body.sharedMesh, head.ToString());
                SkinnedMeshRenderer shoulders = null;
                foreach (var id in armour)
                {
                    var skin = CheckSkin(id.ToString());
                    if (RegionalRelics.Slot(id) == RegionalRelicSlot.Shoulders) shoulders = skin;
                    checkedSkins++;
                }
                if (shoulders) checkedShoulders++;
                var hash = Game.ComputeWorldHash();
                var save = Game.Progression.SaveString();
                Assert.IsTrue(CharacterProgression.TryLoad(save, NativeJourneyMaps, out var restored));
                Assert.AreEqual(gear.RegionalWearBits, restored.Equipment.RegionalWearBits);
                foreach (var pose in new[] { "Idle", "Move", "Melee" })
                {
                    avatar.SetFloat("MoveMagnitude", pose == "Move" ? 1f : 0f);
                    avatar.Play("Base Layer." + pose, 0, pose == "Idle" ? .30f : pose == "Move" ? .31f : .44f);
                    avatar.Update(1f / 60f);
                    Assert.IsTrue(avatar.GetCurrentAnimatorStateInfo(0).IsName("Base Layer." + pose), pose);
                    if (shoulders) CheckAdventurerShoulders(avatar, shoulders, head + " " + pose);
                }
                Assert.AreEqual(hash, Game.ComputeWorldHash());
                Assert.AreEqual(save, Game.Progression.SaveString());

                foreach (var id in set.Where(id => RegionalRelics.HandDefinition(id) != null))
                {
                    Assert.IsTrue(Game.TrySetRegionalRelicEquipped(id, true), id.ToString());
                    update.Invoke(_runtime, null);
                    yield return null;
                    bool bow = id == RegionalRelic.F_Langbogen;
                    CheckLiveHand(id, bow ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                    if (bow) CheckSkin("F_Koecher");
                    checkedWeapons++;
                    Assert.IsTrue(Game.TrySetRegionalRelicEquipped(id, false), id.ToString());
                    update.Invoke(_runtime, null);
                    yield return null;
                    Assert.IsFalse(Find("Equipped_" + id));
                    if (bow) Assert.IsFalse(Find("Equipped_F_Koecher"));
                }
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(head, false));
                update.Invoke(_runtime, null);
                Assert.AreSame(fit.Uniform, body.sharedMesh);
                foreach (var id in armour.Where(id => id != head))
                    Assert.IsTrue(Game.TrySetRegionalRelicEquipped(id, false), id.ToString());
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(head, true));
                update.Invoke(_runtime, null);
                Assert.AreSame(fit.HoodOnly, body.sharedMesh);
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(head, false));
                update.Invoke(_runtime, null);
                yield return null;
                Assert.AreSame(fit.Original, body.sharedMesh);
                Assert.IsTrue(armour.All(id => !Find("Equipped_" + id)));
            }
            Assert.AreEqual(43, checkedSkins);
            Assert.AreEqual(5, checkedWeapons);
            Assert.AreEqual(4, checkedShoulders);
        }

        private static void CheckAdventurerShoulders(Animator avatar, SkinnedMeshRenderer skin, string label)
        {
            // Compare the actual deformed surface with the moving shoulder line, allowing long cape tails.
            var left = avatar.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
            var right = avatar.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
            var middle = (left + right) * .5f;
            var torso = middle - avatar.GetBoneTransform(HumanBodyBones.Hips).position;
            var up = torso.normalized;
            float top = float.NegativeInfinity, nearLeft = float.PositiveInfinity, nearRight = float.PositiveInfinity;
            var mesh = new Mesh();
            try
            {
                skin.BakeMesh(mesh);
                var world = skin.transform.localToWorldMatrix;
                foreach (var point in mesh.vertices)
                {
                    var vertex = world.MultiplyPoint3x4(point);
                    top = Mathf.Max(top, Vector3.Dot(vertex - middle, up));
                    nearLeft = Mathf.Min(nearLeft, Vector3.Distance(vertex, left));
                    nearRight = Mathf.Min(nearRight, Vector3.Distance(vertex, right));
                }
                Assert.That(top / torso.magnitude, Is.InRange(-.22f, .8f), label + " shoulder height");
                Assert.Less(Mathf.Max(nearLeft, nearRight), torso.magnitude * .4f, label + " shoulder coverage");
            }
            finally { Object.Destroy(mesh); }
        }
    }
}
