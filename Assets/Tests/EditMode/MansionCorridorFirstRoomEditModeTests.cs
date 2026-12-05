using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AreArpg.EditMode.Tests
{
    public sealed class MansionCorridorFirstRoomEditModeTests
    {
        private const string PrefabPath = "Assets/PrivateArt/Ressourcenland/Mansion/Mansion_KorridorErstesZimmer.prefab";
        private const string ScenePath = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";

        [Test]
        public void PurchasedCorridorAndFirstRoomContinueBehindTheAcceptedVestibule()
        {
            MansionArtGuard.Require(PrefabPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "The Mansion interior must continue beyond the accepted vestibule with acquired modules.");

            var filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            Assert.AreEqual(8, filters.Length, "Two floors, four side walls and two door frames form the corridor and first room.");
            Assert.AreEqual(8, renderers.Length);
            Assert.AreEqual(8, prefab.GetComponentsInChildren<Collider>(true).Length,
                "Every structural module needs an independently read collision boundary.");
            CollectionAssert.AreEquivalent(new[] {
                "SM_Wood_Internal_Floor01_Korridor", "SM_Wood_Internal_Floor01_Zimmer01",
                "SM_Internal_Wall_wall01_Korridor_L", "SM_Internal_Wall_wall01_Korridor_R",
                "SM_Internal_Wall_wall01_Zimmer01_L", "SM_Internal_Wall_wall01_Zimmer01_R",
                "SM_Internal_Wall_DoorFrame01_Uebergang", "SM_Internal_Wall_DoorFrame01_Zimmerende"
            }, filters.Select(x => x.gameObject.name).ToArray());
            Assert.IsTrue(filters.All(x => x.sharedMesh && x.sharedMesh.vertexCount > 0 &&
                x.sharedMesh.tangents.Length == x.sharedMesh.vertexCount));
            Assert.IsTrue(renderers.All(x => x.sharedMaterials.Length > 0 &&
                x.sharedMaterials.All(m => m && m.shader && !ShaderUtil.ShaderHasError(m.shader) && m.GetTexture("_BaseMap"))));

            var floors = filters.Where(x => x.gameObject.name.StartsWith("SM_Wood_Internal_Floor01_")).ToArray();
            Assert.AreEqual(2, floors.Length);
            CollectionAssert.AreEqual(new[] { "MI_Wood_InternalFloor", "MI_Inner_WoodFloor", "MI_Ceiling" },
                floors[0].GetComponent<MeshRenderer>().sharedMaterials.Select(m => m.name).ToArray());
            Assert.That(floors.Max(x => x.transform.localPosition.z), Is.GreaterThan(12f),
                "The first room must extend beyond the short gallery corridor.");

            Scene scene = default;
            try
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var instance = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Select(transform => transform.gameObject)
                    .Single(gameObject => gameObject.name == "Mansion_KorridorErstesZimmer");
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
