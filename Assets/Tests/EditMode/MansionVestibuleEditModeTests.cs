using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AreArpg.EditMode.Tests
{
    public sealed class MansionVestibuleEditModeTests
    {
        private const string PrefabPath = "Assets/PrivateArt/Ressourcenland/Mansion/Mansion_Vorhalle.prefab";
        private const string ScenePath = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";

        [Test]
        public void PurchasedVestibulePrefabIsBoundIntoTheResourceLandScene()
        {
            MansionArtGuard.Require(PrefabPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "The accepted Mansion vestibule must remain importable by the AssetDatabase.");

            var meshFilters = prefab.GetComponentsInChildren<MeshFilter>(true);
            Assert.AreEqual(4, meshFilters.Length, "The vestibule is the purchased floor, two walls and door frame.");
            Assert.AreEqual(4, prefab.GetComponentsInChildren<Collider>(true).Length,
                "Every purchased vestibule module needs its accepted walk/occlusion collider.");
            Assert.IsTrue(meshFilters.All(filter => filter.sharedMesh != null && filter.sharedMesh.vertexCount > 0));
            Assert.IsTrue(prefab.GetComponentsInChildren<Renderer>(true).All(renderer =>
                renderer.sharedMaterials.Length > 0 && renderer.sharedMaterials.All(material => material != null)));

            Scene scene = default;
            try
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var instance = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Select(transform => transform.gameObject)
                    .Single(gameObject => gameObject.name == "Mansion_Vorhalle");

                Assert.AreSame(prefab, PrefabUtility.GetCorrespondingObjectFromSource(instance));
                Assert.That(instance.transform.position.x, Is.EqualTo(452.96835f).Within(0.001f));
                Assert.That(instance.transform.position.y, Is.EqualTo(65.5f).Within(0.001f));
                Assert.That(instance.transform.position.z, Is.EqualTo(559.22504f).Within(0.001f));
                Assert.That(instance.transform.eulerAngles.y, Is.EqualTo(12f).Within(0.01f));
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
