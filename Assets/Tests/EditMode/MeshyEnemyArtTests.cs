using System.Linq;
using AreArpg.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// The owner's Meshy figures (owner decision 2026-12-09): the Ashen Sentinel as Grabenplünderer, the Abyssal Warden as
    /// Moorhenker, the Rustbound Sentinel as Hüter der Seitenkammer, and the ghost for the mansion. Each private prefab keeps
    /// the Wildwood guard contract (one humanoid figure, Idle/Move/Attack/Death, MoveMagnitude/AttackSpeed/Dead, an attack
    /// paced by the game), renders with URP Lit at Android sizes, and carries its weapon on the hand bone. The figures are
    /// private art: without them the test is ignored.
    /// </summary>
    public sealed class MeshyEnemyArtTests
    {
        private const string Visuals = "Assets/Resources/ARE/Visuals/";

        [TestCase("MeshyAshenSentinel", "Ashen_Sentinel", "Waffe_sword.darkiron", null)]
        [TestCase("MeshyAbyssalWarden", "Abyssal_Warden", "Waffe_sword.dead", "Schild_shield_newbie.1")]
        [TestCase("MeshyRustboundSentinel", "Rustbound_Sentinel", "Waffe_axe_2hl_newbie.1", null)]
        [TestCase("MeshyGeist", "Geist_Geplagte_Seele", null, null)]
        public void MeshyFigureKeepsTheGuardContract(string key, string figure, string weapon, string shield)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Visuals + key + ".prefab");
            if (prefab == null) Assert.Ignore("The owner's private Meshy figures are not provisioned in this checkout.");
            var instance = Object.Instantiate(prefab);
            try
            {
                foreach (Component component in instance.GetComponentsInChildren<Component>(true))
                    Assert.IsTrue(component is Transform || component is MeshFilter || component is Renderer || component is Animator,
                        key + " is passive art: " + (component == null ? "missing component" : component.GetType().Name));
                var animators = instance.GetComponentsInChildren<Animator>(true).Where(a => a.avatar != null && a.avatar.isHuman).ToArray();
                Assert.AreEqual(1, animators.Length, key + " has one humanoid figure");
                var animator = animators[0];
                Assert.AreEqual(figure, animator.name);
                Assert.IsTrue(animator.avatar.isValid, key + " has a valid humanoid avatar");
                Assert.IsFalse(animator.applyRootMotion, key + ": the Core owns the position");

                var controller = (AnimatorController)animator.runtimeAnimatorController;
                var states = controller.layers[0].stateMachine.states.ToDictionary(child => child.state.name, child => child.state);
                foreach (string name in new[] { "Idle", "Move", "Attack", "Death" })
                {
                    Assert.IsTrue(states.ContainsKey(name), key + " has the state " + name);
                    var clip = states[name].motion as AnimationClip;
                    Assert.IsNotNull(clip, key + "/" + name + " plays a clip");
                    Assert.Greater(clip.length, .3f, key + "/" + name + " is a moving clip");
                    Assert.IsTrue(clip.humanMotion, key + "/" + name + " is a humanoid clip (retargetable)");
                }
                Assert.IsTrue(states["Idle"].motion is AnimationClip idle && idle.isLooping && ((AnimationClip)states["Move"].motion).isLooping,
                    key + ": standing and walking loop");
                Assert.IsFalse(((AnimationClip)states["Attack"].motion).isLooping || ((AnimationClip)states["Death"].motion).isLooping,
                    key + ": the blow and the fall play once");
                Assert.AreEqual("Idle", controller.layers[0].stateMachine.defaultState.name);
                var parameters = controller.parameters.ToDictionary(p => p.name, p => p.type);
                Assert.AreEqual(AnimatorControllerParameterType.Float, parameters["MoveMagnitude"]);
                Assert.AreEqual(AnimatorControllerParameterType.Float, parameters["AttackSpeed"]);
                Assert.AreEqual(AnimatorControllerParameterType.Bool, parameters["Dead"]);
                var attack = states["Attack"];
                Assert.IsTrue(attack.speedParameterActive && attack.speedParameter == "AttackSpeed", key + ": the game paces the attack");
                Assert.That(attack.speed, Is.InRange(.2f, 3f), key + ": the blow lands within the clip one second after the state starts");

                var body = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null &&
                    AssetDatabase.GetAssetPath(r.sharedMesh).Contains("/Characters/Meshy/")).ToArray();
                Assert.IsNotEmpty(body, key + " shows the owner's figure");
                Assert.LessOrEqual(body.Sum(r => r.sharedMesh.triangles.Length / 3), 20000, key + " stays within a tablet enemy's triangles");
                foreach (var material in body.SelectMany(r => r.sharedMaterials))
                {
                    Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name, key + " renders with URP Lit");
                    foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                    {
                        var texture = material.GetTexture(slot);
                        Assert.IsNotNull(texture, key + " binds " + slot);
                        var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
                        var android = importer.GetPlatformTextureSettings("Android");
                        Assert.IsTrue(android.overridden && android.maxTextureSize <= 1024, key + "/" + slot + " is at most 1024 on Android");
                    }
                }

                if (key == "MeshyGeist")
                    Assert.IsTrue(body.SelectMany(r => r.sharedMaterials).All(m => m.IsKeywordEnabled("_EMISSION") &&
                        (m.globalIlluminationFlags & MaterialGlobalIlluminationFlags.AnyEmissive) != 0),
                        "The ghost keeps its cold glow: URP drops _EMISSION when the material's emissive flag is off.");
                Transform right = animator.GetBoneTransform(HumanBodyBones.RightHand), left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                var carried = instance.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Waffe_") || t.name.StartsWith("Schild_")).ToArray();
                if (weapon == null) Assert.IsEmpty(carried, key + " carries nothing");
                else
                {
                    Assert.AreSame(right, carried.Single(t => t.name == weapon).parent, key + " holds its weapon in the right hand");
                    Assert.IsTrue(carried.Single(t => t.name == weapon).GetComponentsInChildren<Renderer>(true).Any(r => r.enabled), key + ": the weapon is visible");
                }
                if (shield != null) Assert.AreSame(left, carried.Single(t => t.name == shield).parent, key + " carries its shield on the left hand");
            }
            finally { Object.DestroyImmediate(instance); }
        }

        /// <summary>The red ancestor spirit (owner 2026-12-09; lore #182/#192): appears after the hero kills the human Serach, speaks
        /// for the Reds and vanishes. It talks from the first frame, gestures on Gesture 1/2, glows red with its own colours and
        /// carries nothing (its axe stance could not be fitted to the finger-less rig).</summary>
        [Test]
        public void RedAncestorSpiritTalksGlowsAndCarriesNothing()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Visuals + "RoterAhnengeist.prefab");
            if (prefab == null) Assert.Ignore("The owner's private Meshy figures are not provisioned in this checkout.");
            var instance = Object.Instantiate(prefab);
            try
            {
                foreach (Component component in instance.GetComponentsInChildren<Component>(true))
                    Assert.IsTrue(component is Transform || component is Renderer || component is Animator, "The spirit is passive art: " + component.GetType().Name);
                var animator = instance.GetComponentsInChildren<Animator>(true).Single();
                Assert.AreEqual("Roter_Ahnengeist", animator.name);
                Assert.IsTrue(animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman);
                Assert.IsFalse(animator.applyRootMotion);
                var controller = (AnimatorController)animator.runtimeAnimatorController;
                var machine = controller.layers[0].stateMachine;
                Assert.AreEqual("Talk", machine.defaultState.name, "The spirit speaks from the moment it appears.");
                var states = machine.states.ToDictionary(c => c.state.name, c => (AnimationClip)c.state.motion);
                Assert.AreEqual("Stand_Talking_Angry", states["Talk"].name); Assert.IsTrue(states["Talk"].isLooping);
                Assert.AreEqual("Talk_with_Left_Hand_Raised", states["TalkRaised"].name);
                Assert.AreEqual("Shrug", states["Shrug"].name);
                Assert.AreEqual(AnimatorControllerParameterType.Int, controller.parameters.Single(p => p.name == "Gesture").type);
                var talk = machine.states.Single(c => c.state.name == "Talk").state;
                foreach (var (gesture, threshold) in new[] { ("TalkRaised", 1f), ("Shrug", 2f) })
                {
                    var into = talk.transitions.Single(t => t.destinationState.name == gesture);
                    Assert.IsTrue(into.conditions.Length == 1 && into.conditions[0].parameter == "Gesture" &&
                        into.conditions[0].mode == AnimatorConditionMode.Equals && into.conditions[0].threshold == threshold, gesture + " on Gesture " + threshold);
                    var back = machine.states.Single(c => c.state.name == gesture).state.transitions.Single(t => t.destinationState == talk);
                    Assert.IsTrue(back.hasExitTime && Mathf.Approximately(back.exitTime, .92f), gesture + " returns to talking near its end");
                }
                var body = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.IsNotEmpty(body, "The spirit shows the owner's figure.");
                Assert.LessOrEqual(body.Sum(r => r.sharedMesh.triangles.Length / 3), 30000);
                foreach (var material in body.SelectMany(r => r.sharedMaterials))
                {
                    Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name);
                    Assert.IsTrue(material.IsKeywordEnabled("_EMISSION") && (material.globalIlluminationFlags & MaterialGlobalIlluminationFlags.AnyEmissive) != 0,
                        "The spirit glows red (URP keeps _EMISSION only with an emissive flag).");
                    Assert.AreSame(material.GetTexture("_BaseMap"), material.GetTexture("_EmissionMap"), "It glows in its own colours.");
                    foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                    {
                        var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(material.GetTexture(slot)));
                        var android = importer.GetPlatformTextureSettings("Android");
                        Assert.IsTrue(android.overridden && android.maxTextureSize <= 1024, slot + ": 4096 sources are capped at 1024 on Android.");
                    }
                }
                Assert.IsEmpty(instance.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Waffe_")), "The spirit carries nothing.");
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [Test]
        public void EveryMeshyGuardOfTheWildwoodHasItsFigure()
        {
            // The roster is internal to the Core; the test reads it the way the presentation sees it, guard by guard.
            var watch = (System.Array)typeof(ResourceLandExpedition).GetField("Watch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            var keys = watch.Cast<WildwoodEncounter>().Select(guard => guard.Art).Where(art => art.StartsWith("Meshy")).ToArray();
            CollectionAssert.AreEquivalent(new[] { "MeshyAshenSentinel", "MeshyAbyssalWarden", "MeshyRustboundSentinel" }, keys);
            if (keys.All(k => AssetDatabase.LoadAssetAtPath<GameObject>(Visuals + k + ".prefab") == null))
                Assert.Ignore("The owner's private Meshy figures are not provisioned in this checkout.");
            foreach (string k in keys) Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(Visuals + k + ".prefab"), k + " is provisioned with the others");
        }
    }
}
