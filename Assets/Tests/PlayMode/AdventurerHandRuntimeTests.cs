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
        [UnityTest, Category("PrivateArt"), Timeout(600000)]
        public IEnumerator AdventurerMountsTheFullWeaponCatalog()
        {
            RequirePrivateArt("EntryHero", "Hero");
            _runtime.enabled = false;
            var avatar = ArtisanOne("Wanderer").GetComponentsInChildren<Animator>()
                .Single(a => a.isHuman && a.avatar && a.avatar.isValid && a.runtimeAnimatorController);
            Assert.IsTrue(avatar.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Any(s => s.sharedMesh && s.sharedMesh.name == "AshenAdventurer_GameMesh"));
            var character = Game.Progression;
            var gear = character.Equipment;
            gear.Enable(character);
            var generate = typeof(LootCatalog).GetMethod("GenerateFlagged", Flags);
            var collect = typeof(CharacterProgression).GetMethod("CollectItem", Flags);
            var update = typeof(ArenaRuntime).GetMethod("UpdateEquipmentPresentation", Flags);
            const BindingFlags statics = BindingFlags.Static | BindingFlags.NonPublic;
            int Constant(string key) => (int)typeof(LootCatalog).GetField(key, statics).GetRawConstantValue();
            var depth = new System.Numerics.BigInteger(Constant("FinalCryptDepth"));
            var flags = Constant("FinalCryptFlag") | Constant("BossFlag");
            WeaponDefinition[] Bank(string name) =>
                (WeaponDefinition[])typeof(WeaponCatalog).GetField(name, statics).GetValue(null);
            var pending = new HashSet<string>(Enumerable.Range(0, WeaponCatalog.Count).Select(WeaponCatalog.Get)
                .Concat(Bank("GlutDefinitions")).Concat(Bank("RoyalDefinitions")).Select(d => d.Id));
            Assert.AreEqual(78, pending.Count);

            // Generate real receipts across all three pools. This is a wardrobe test, not a boss fight.
            for (ulong seed = 1; seed <= 10000 && pending.Count != 0; seed++)
            {
                var receipt = (LootItem)generate.Invoke(LootCatalog.Version4, new object[] {
                    seed, depth, 1UL, LootCatalog.RattlerEnemyId, 2, character.LifetimeKills + 1, flags });
                Assert.IsNotNull(receipt);
                var def = gear.ForItem(receipt).Definition;
                if (!pending.Remove(def.Id)) continue;
                character.RecordKill();
                Assert.AreEqual(true, collect.Invoke(character, new object[] { receipt }), def.Id);
                Assert.IsTrue(Game.TryEquipWeapon(receipt.KillOrdinal), def.Id);
                update.Invoke(_runtime, null);
                yield return null;
                bool shield = def.Family == WeaponFamily.Shield;
                bool left = shield || def.Family == WeaponFamily.Bow;
                var hand = avatar.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var elbow = avatar.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var equipped = ArtisanOne("Equipped_" + def.Id);
                Assert.IsTrue(equipped.IsChildOf(hand), def.Id);
                var source = Resources.Load<GameObject>("ARE/Visuals/" + def.VisualKey);
                Assert.IsNotNull(source, def.Id);
                var meshes = source.GetComponentsInChildren<Renderer>(true).Select(ArtisanMesh).Where(m => m).ToArray();
                var visible = equipped.GetComponentsInChildren<Renderer>()
                    .Where(r => r.enabled && meshes.Contains(ArtisanMesh(r))).ToArray();
                Assert.IsNotEmpty(visible, def.Id + " lacks its authored model");
                var bounds = ArtisanBounds(visible);
                Assert.Less(bounds.SqrDistance(hand.position), (elbow.position - hand.position).sqrMagnitude,
                    def.Id + " geometry detached from the hand");
                Assert.IsTrue(Game.TryUnequipWeapon(shield), def.Id);
                update.Invoke(_runtime, null);
                yield return null;
                Assert.IsFalse(Find("Equipped_" + def.Id));
            }
            Assert.IsEmpty(pending, "Unverified models: " + string.Join(", ", pending.OrderBy(id => id)));
        }

        [UnityTest, Category("PrivateArt"), Timeout(600000)]
        public IEnumerator AdventurerMountsRemainingRegionalItems()
        {
            RequirePrivateArt("EntryHero", "Hero");
            _runtime.enabled = false;
            var hero = ArtisanOne("Wanderer");
            var fit = Resources.Load<RegionalBodyFit>("ARE/Visuals/RegionalFit_EntryHero");
            Assert.IsTrue(fit && fit.Adventurer && fit.Original);
            var body = hero.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s => s.sharedMesh == fit.Original);
            var claim = typeof(WeaponEquipment).GetMethod("ClaimRegionalRelic", Flags);
            var update = typeof(ArenaRuntime).GetMethod("UpdateEquipmentPresentation", Flags);
            var remaining = RegionalRelics.All.Except(LootSetPieces()).ToArray();
            Assert.AreEqual(27, remaining.Length);
            // Arrange only ownership for this projection test. Story prerequisites remain covered by journey tests.
            foreach (var id in remaining)
            {
                Assert.AreEqual(true, claim.Invoke(Game.Progression.Equipment, new object[] { Game.Progression, id }), id.ToString());
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(id, true), id.ToString());
                update.Invoke(_runtime, null);
                yield return null;
                switch (id)
                {
                    case RegionalRelic.Schlackengarde:
                        CheckWearables(hero, GuardClothing, true);
                        Assert.AreSame(fit.HoodedUniform, body.sharedMesh);
                        break;
                    case RegionalRelic.Glockentraegerin:
                        CheckWearables(hero, BellClothing, true);
                        Assert.AreSame(fit.Uniform, body.sharedMesh);
                        break;
                    case RegionalRelic.Rattlerkluft:
                        CheckWearables(hero, new[] { "R_Wangenmaske", "R_Gratharnisch", "R_Scharrstulpe_L",
                            "R_Scharrstulpe_R", "R_Gratschiene_L", "R_Gratschiene_R" }, true);
                        Assert.AreSame(fit.Uniform, body.sharedMesh);
                        break;
                    case RegionalRelic.Brandreif:
                        CheckWearables(hero, new[] { "Brandreif" }, true);
                        Assert.AreSame(fit.HoodOnly, body.sharedMesh);
                        break;
                    case RegionalRelic.Grubenlicht:
                        CheckWearables(hero, new[] { "Equipped_Grubenlicht" }, true);
                        break;
                    case RegionalRelic.S_Messinganhaenger:
                        // Serach's belt reward intentionally has no separate visual (RegionalRelics, #181).
                        Assert.IsTrue(Game.Progression.Equipment.IsRegionalRelicEquipped(id));
                        Assert.IsFalse(Find("Equipped_Grubenlicht"));
                        Assert.IsFalse(Find("Equipped_" + id));
                        break;
                    case RegionalRelic.M_Heilerstab:
                        // Orsel gives the player a skinned one-handed staff, unlike the workshop's static meshes.
                        var staff = ArtisanOne("Equipped_" + id);
                        var caster = hero.GetComponentsInChildren<Animator>().Single(a => a.isHuman && a.runtimeAnimatorController);
                        var hand = caster.GetBoneTransform(HumanBodyBones.RightHand);
                        Assert.IsTrue(staff.IsChildOf(hand));
                        var original = AuthoredRelicSource(id);
                        Assert.AreSame(Resources.Load<GameObject>("ARE/Visuals/Weapons/staff_newbie.1"), original);
                        var meshes = original.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                            .Select(r => r.sharedMesh).Where(m => m).ToArray();
                        Assert.IsNotEmpty(meshes);
                        var drawn = staff.GetComponentsInChildren<SkinnedMeshRenderer>()
                            .Where(r => r.enabled && meshes.Contains(r.sharedMesh)).Cast<Renderer>().ToArray();
                        Assert.IsNotEmpty(drawn, "Orsel's actual staff must be visible");
                        Assert.Less(ArtisanBounds(drawn).SqrDistance(hand.position),
                            (caster.GetBoneTransform(HumanBodyBones.RightLowerArm).position - hand.position).sqrMagnitude);
                        break;
                    default:
                        CheckLiveHand(id, RegionalRelics.Slot(id) == RegionalRelicSlot.Weapon
                            ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                        break;
                }
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(id, false), id.ToString());
                update.Invoke(_runtime, null);
                yield return null;
                Assert.AreSame(fit.Original, body.sharedMesh, id.ToString());
                Assert.IsFalse(Find("Equipped_" + id));
            }
        }
    }
}
