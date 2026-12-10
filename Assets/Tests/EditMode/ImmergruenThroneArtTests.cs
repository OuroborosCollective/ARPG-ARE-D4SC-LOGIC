using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// The throne of the king of Immergrün (owner's own Meshy model of 9 December 2026: "Hab dem König ein Thron gebaut") and
    /// the king seated on it (the owner's Iron Crown Monarch). Both are private art built by Tools/Art/meshy/meshy_throne_setup.cs.txt:
    /// without the sources the tests are ignored; with the sources the built prefabs must be there.
    /// </summary>
    public sealed class ImmergruenThroneArtTests
    {
        private const string Visuals = "Assets/Resources/ARE/Visuals/";
        private const string ThroneSource = "Assets/PrivateArt/Props/Meshy/Koenigsthron/Koenigsthron.fbx";
        private const string KingSource = "Assets/PrivateArt/Characters/Meshy/Iron_Crown_Monarch/Iron_Crown_Monarch.fbx";

        [Test]
        public void TheThroneStandsOnTheFloorFacesForwardAndThinsOutWithDistance()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ThroneSource) == null) Assert.Ignore("The owner's private throne model is not provisioned in this checkout.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Visuals + "ImmergruenThrone.prefab");
            Assert.IsNotNull(prefab, "ImmergruenThrone.prefab is built from the owner's model");
            foreach (var component in prefab.GetComponentsInChildren<Component>(true))
                Assert.IsTrue(component is Transform || component is MeshFilter || component is MeshRenderer, "Passive art only: " + component.GetType().Name);
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            Assert.AreEqual(1, renderers.Length, "One mesh, one draw call");
            var material = renderers[0].sharedMaterial;
            Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name);
            Assert.IsNotNull(material.GetTexture("_BaseMap")); Assert.IsNotNull(material.GetTexture("_BumpMap")); Assert.IsNotNull(material.GetTexture("_MetallicGlossMap"));
            Assert.IsTrue(material.IsKeywordEnabled("_NORMALMAP") && material.IsKeywordEnabled("_METALLICSPECGLOSSMAP"), "Gold and jewels need their normal and metal maps");

            // A king's seat: about three metres tall, standing on the floor with its pivot under the middle.
            var bounds = renderers[0].bounds;
            Assert.That(bounds.size.y, Is.InRange(2.4f, 3.6f), "Height in metres");
            Assert.That(bounds.min.y, Is.InRange(-.02f, .02f), "It stands on the floor");
            Assert.That(bounds.center.x, Is.InRange(-.05f, .05f)); Assert.That(bounds.center.z, Is.InRange(-.4f, .4f));

            // The seat marker: on the seat, open towards the prefab's forward (+Z), the backrest behind it.
            var seat = prefab.transform.Find("Seat");
            Assert.IsNotNull(seat, "Seat marker for the king");
            Assert.That(seat.localPosition.y, Is.InRange(.35f, 1.2f), "Seat height in metres");
            Assert.IsTrue(bounds.Contains(seat.position), "The seat lies inside the throne");
            Assert.Less(Quaternion.Angle(seat.rotation, prefab.transform.rotation), .5f, "The seat faces forward");
            Assert.Greater(seat.localPosition.z, bounds.min.z + .25f, "The backrest is behind the seat");

            // 100,000 triangles up close are too many for the far end of the hall on Android: the mesh carries its own coarser levels.
            var mesh = renderers[0].GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(mesh.lodCount, 2, "Mesh LOD levels");
            int full = (int)mesh.GetLod(0, 0).indexCount / 3, coarse = (int)mesh.GetLod(0, mesh.lodCount - 1).indexCount / 3;
            Assert.Greater(full, 50000, "The full model is kept for the close view");
            Assert.Less(coarse, 16000, "The coarsest level is light");
            foreach (string map in new[] { "_Albedo", "_Normal", "_MetallicSmoothness" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/PrivateArt/Props/Meshy/Koenigsthron/Koenigsthron" + map + ".png");
                Assert.LessOrEqual(importer.GetPlatformTextureSettings("Android").maxTextureSize, 1024, map + " on Android");
            }
        }

        [Test]
        public void TheKingSitsOnHisThrone()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ThroneSource) == null || AssetDatabase.LoadAssetAtPath<GameObject>(KingSource) == null)
                Assert.Ignore("The owner's private throne and king are not provisioned in this checkout.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Visuals + "ImmergruenKingEnthroned.prefab");
            Assert.IsNotNull(prefab, "ImmergruenKingEnthroned.prefab is built from the owner's models");
            foreach (var component in prefab.GetComponentsInChildren<Component>(true))
                Assert.IsTrue(component is Transform || component is MeshFilter || component is Renderer || component is Animator, "Passive art only: " + component.GetType().Name);
            var throne = prefab.transform.Find("Throne"); var king = prefab.transform.Find("King");
            Assert.IsNotNull(throne); Assert.IsNotNull(king);
            var animators = prefab.GetComponentsInChildren<Animator>(true);
            Assert.AreEqual(1, animators.Length, "Only the king moves");
            var animator = animators[0];
            Assert.IsTrue(animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman, "Humanoid king");
            Assert.IsFalse(animator.applyRootMotion, "He keeps his seat");
            var controller = (AnimatorController)animator.runtimeAnimatorController;
            var state = controller.layers[0].stateMachine.defaultState;
            Assert.AreEqual("Seated", state.name);
            var clip = (AnimationClip)state.motion;
            Assert.AreEqual("Chair_Sit_Idle_M", clip.name); Assert.IsTrue(clip.isLooping, "He sits for as long as the hero looks"); Assert.IsTrue(clip.humanMotion);

            // Seated: his hips rest on the seat marker (sampled pose), not beside or under it.
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var seated = instance.GetComponentInChildren<Animator>();
                // Through the Animator, as the game plays him (sampling the clip directly would move his root).
                seated.cullingMode = AnimatorCullingMode.AlwaysAnimate; seated.Rebind(); seated.Play("Seated", 0, 0f); seated.Update(0f);
                var hips = seated.GetBoneTransform(HumanBodyBones.Hips).position;
                var seat = instance.transform.Find("Throne/Seat").position;
                Assert.Less(Mathf.Abs(hips.x - seat.x), .12f, "Hips over the seat (x)");
                Assert.Less(Mathf.Abs(hips.z - seat.z), .25f, "Hips over the seat (z)");
                Assert.That(hips.y - seat.y, Is.InRange(.0f, .35f), "Hips rest just above the seat");
                var head = seated.GetBoneTransform(HumanBodyBones.Head).position;
                var throneBounds = instance.transform.Find("Throne").GetComponentInChildren<MeshRenderer>().bounds;
                Assert.Less(head.y, throneBounds.max.y, "The backrest rises above his head");
                var thighs = (seated.GetBoneTransform(HumanBodyBones.LeftLowerLeg).position + seated.GetBoneTransform(HumanBodyBones.RightLowerLeg).position) * .5f - hips; thighs.y = 0;
                Assert.Less(Vector3.Angle(thighs, instance.transform.forward), 12f, "He faces the hall");
                float feet = Mathf.Min(seated.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, seated.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
                Assert.That(feet, Is.InRange(0f, .3f), "His feet are near the floor, not under it and not dangling");
            }
            finally { Object.DestroyImmediate(instance); }
            var skinned = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual("Universal Render Pipeline/Lit", skinned.sharedMaterial.shader.name);
            Assert.IsNotNull(skinned.sharedMaterial.GetTexture("_BaseMap"));
        }
    }
}
