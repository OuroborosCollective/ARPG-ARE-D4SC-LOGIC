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
        public IEnumerator CraftedPeltRestsOnTheAdventurersShoulders()
        {
            RequirePrivateArt("EntryHero", "Hero");
            _runtime.enabled = false;
            var hero = ArtisanOne("Wanderer");
            var avatar = hero.GetComponentsInChildren<Animator>().Single(a => a.isHuman && a.runtimeAnimatorController);
            var woodland = Game.Progression.Woodland;
            // Equip the crafted reward for this projection test. WoodlandTests covers the recipe and cost.
            woodland.GetType().GetProperty("ArmorCrafted").SetValue(woodland, true);
            var render = typeof(ArenaRuntime).GetMethod("UpdateEquipmentPresentation", Flags);
            render.Invoke(_runtime, null);
            yield return null;
            var mantle = ArtisanOne("Equipped_BearPeltMantle");
            var mesh = mantle.GetComponent<MeshFilter>().sharedMesh;
            var points = mesh.vertices;
            Assert.IsTrue(mantle.IsChildOf(avatar.transform));
            foreach (var motion in new[] { "Idle", "Move", "Melee" })
            {
                avatar.Play("Base Layer." + motion, 0, .35f);
                avatar.Update(1f / 60f);
                var left = avatar.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                var right = avatar.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
                var a = mantle.TransformPoint(points[0]);
                var b = mantle.TransformPoint(points[points.Length - 2]);
                float miss = Vector3.Distance((a + b) * .5f, (left + right) * .5f);
                Assert.Less(miss, .12f, "Pelt shoulder line " + motion);
                Assert.That(Vector3.Distance(a, b) / Vector3.Distance(left, right),
                    Is.InRange(.75f, 1.4f), "Pelt span " + motion);
            }
        }

        [UnityTest, Category("PrivateArt")]
        public IEnumerator AdventurerUsesOneHeadpieceWithMixedOutfits()
        {
            RequirePrivateArt("EntryHero", "Hero");
            _runtime.enabled = false;
            var hero = ArtisanOne("Wanderer");
            var fit = Resources.Load<RegionalBodyFit>("ARE/Visuals/RegionalFit_EntryHero");
            Assert.IsTrue(fit && fit.Adventurer && fit.Original);
            var body = hero.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s => s.sharedMesh == fit.Original);
            var claim = typeof(WeaponEquipment).GetMethod("ClaimRegionalRelic", Flags);
            var update = typeof(ArenaRuntime).GetMethod("UpdateEquipmentPresentation", Flags);
            var outfits = new[] { RegionalRelic.Schlackengarde, RegionalRelic.Glockentraegerin, RegionalRelic.Rattlerkluft };
            var hats = new[] { "Garde_Ofenhaube", "Glocke_Stirnreif", "R_Wangenmaske" };
            const RegionalRelic helm = RegionalRelic.A_Visierhelm;
            foreach (var id in outfits.Concat(new[] { helm }))
                Assert.AreEqual(true, claim.Invoke(Game.Progression.Equipment, new object[] { Game.Progression, id }));
            for (int i = 0; i < outfits.Length; i++)
            {
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(outfits[i], true));
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(helm, true));
                update.Invoke(_runtime, null);
                yield return null;
                Assert.IsTrue(ArtisanOne("Equipped_" + helm).IsChildOf(hero));
                Assert.IsFalse(hero.GetComponentsInChildren<Transform>().Any(t => t.name == hats[i]), hats[i]);
                Assert.AreSame(fit.HoodedUniform, body.sharedMesh);
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(helm, false));
                update.Invoke(_runtime, null);
                yield return null;
                Assert.IsFalse(Find("Equipped_" + helm));
                CheckWearables(hero, new[] { hats[i] }, true);
                Assert.AreSame(i == 0 ? fit.HoodedUniform : fit.Uniform, body.sharedMesh);
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(outfits[i], false));
                update.Invoke(_runtime, null);
                yield return null;
                Assert.AreSame(fit.Original, body.sharedMesh);
            }
        }

        [UnityTest, Category("PrivateArt")]
        public IEnumerator AdventurerReplacesOnlyCoveredLayersOfWorkOutfits()
        {
            RequirePrivateArt("EntryHero", "Hero");
            _runtime.enabled = false;
            var hero = ArtisanOne("Wanderer");
            var claim = typeof(WeaponEquipment).GetMethod("ClaimRegionalRelic", Flags);
            var update = typeof(ArenaRuntime).GetMethod("UpdateEquipmentPresentation", Flags);
            var outfits = new[] { RegionalRelic.Glockentraegerin, RegionalRelic.Schlackengarde, RegionalRelic.Rattlerkluft };
            var layers = new[] { BellClothing, GuardClothing, new[] { "R_Wangenmaske", "R_Gratharnisch",
                "R_Scharrstulpe_L", "R_Scharrstulpe_R", "R_Gratschiene_L", "R_Gratschiene_R" } };
            var armour = new[] { RegionalRelic.A_Schulterplatten, RegionalRelic.N_Armschienen,
                RegionalRelic.N_Beinzeug, RegionalRelic.N_Guertung, RegionalRelic.A_Gliedpanzer };
            foreach (var id in outfits.Concat(armour))
                Assert.AreEqual(true, claim.Invoke(Game.Progression.Equipment, new object[] { Game.Progression, id }));

            for (int i = 0; i < outfits.Length; i++)
            {
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(outfits[i], true));
                update.Invoke(_runtime, null);
                yield return null;
                CheckWearables(hero, layers[i], true);
                var arms = layers[i].Where(n => n.Contains("Armaermel") || n.Contains("Manschette") || n.Contains("Scharrstulpe"));
                var legs = layers[i].Where(n => n.Contains("Gamasche") || n.Contains("Wickel") || n.Contains("Gratschiene"));
                var hidden = new[] { layers[i].Where(n => n == "Glocke_Schultertuch"), arms, legs,
                    layers[i].Where(n => n.EndsWith("gurt", System.StringComparison.Ordinal)), arms.Concat(legs) };
                for (int j = 0; j < armour.Length; j++)
                {
                    var id = armour[j];
                    Assert.IsTrue(Game.TrySetRegionalRelicEquipped(id, true), id.ToString());
                    update.Invoke(_runtime, null);
                    yield return null;
                    var mounted = ArtisanOne("Equipped_" + id);
                    Assert.IsTrue(mounted.IsChildOf(hero) && mounted.GetComponentInChildren<SkinnedMeshRenderer>(), id.ToString());
                    foreach (var name in hidden[j])
                        Assert.IsFalse(hero.GetComponentsInChildren<Transform>().Any(t => t.name == name), id + " overlaps " + name);
                    CheckWearables(hero, layers[i].Except(hidden[j]).ToArray(), true);

                    Assert.IsTrue(Game.TrySetRegionalRelicEquipped(id, false), id.ToString());
                    update.Invoke(_runtime, null);
                    yield return null;
                    Assert.IsFalse(Find("Equipped_" + id));
                    CheckWearables(hero, layers[i], true);
                }
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(outfits[i], false));
                update.Invoke(_runtime, null);
                yield return null;
            }
        }
    }
}
