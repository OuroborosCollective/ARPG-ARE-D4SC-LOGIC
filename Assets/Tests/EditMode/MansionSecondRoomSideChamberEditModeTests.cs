using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AreArpg.EditMode.Tests
{
    public sealed class MansionSecondRoomSideChamberEditModeTests
    {
        private const string PrefabPath = "Assets/PrivateArt/Ressourcenland/Mansion/Mansion_ZweitesZimmerSeitenkammer.prefab";
        private const string ScenePath = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";

        [Test]
        public void PurchasedSecondRoomAndSideChamberUseTheAdditionalOriginalModules()
        {
            MansionArtGuard.Require(PrefabPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "The Mansion must continue beyond the first room with an acquired second room and side chamber.");

            var filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            Assert.AreEqual(14, filters.Length);
            Assert.AreEqual(14, renderers.Length);
            Assert.AreEqual(14, prefab.GetComponentsInChildren<Collider>(true).Length,
                "Every structural module needs an independently read collision boundary.");
            CollectionAssert.AreEquivalent(new[] {
                "SM_Wood_Internal_Floor01_Zimmer02", "SM_Wood_Internal_Floor01_Seitenkammer",
                "SM_Internal_Wall_wall02_Zimmer02_L", "SM_Internal_Wall_wall03_Zimmer02_L",
                "SM_Internal_Wall_corner01_Zimmer02_L",
                "SM_Internal_Wall_DoorFrame01_Seitenkammer",
                "SM_Internal_Wall_wall02_Seitenkammer_Aussen", "SM_Internal_Wall_wall03_Seitenkammer_Aussen",
                "SM_Internal_Wall_corner01_Seitenkammer_Aussen",
                "SM_Internal_Wall_wall02_Zimmer02_Stirn", "SM_Internal_Wall_wall03_Zimmer02_Stirn",
                "SM_Internal_Wall_wall02_Seitenkammer_Stirn_A", "SM_Internal_Wall_wall02_Seitenkammer_Stirn_B",
                "SM_Internal_Wall_wall03_Seitenkammer_Stirn"
            }, filters.Select(x => x.gameObject.name).ToArray());

            Assert.IsTrue(filters.All(x => x.sharedMesh && x.sharedMesh.vertexCount > 0 &&
                x.sharedMesh.tangents.Length == x.sharedMesh.vertexCount));
            Assert.IsTrue(renderers.All(x => x.sharedMaterials.Length > 0 &&
                x.sharedMaterials.All(m => m && m.shader && !ShaderUtil.ShaderHasError(m.shader) && m.GetTexture("_BaseMap"))));
            CollectionAssert.AreEquivalent(new[] {
                "SM_Wood_Internal_Floor01", "SM_Internal_Wall_wall02",
                "SM_Internal_Wall_wall03", "SM_Internal_Wall_corner01",
                "SM_Internal_Wall_DoorFrame01"
            }, filters.Select(x => x.sharedMesh.name).Distinct().ToArray());

            var floors = filters.Where(x => x.gameObject.name.StartsWith("SM_Wood_Internal_Floor01_")).ToArray();
            Assert.AreEqual(2, floors.Length);
            Assert.That(floors.Max(x => x.transform.localPosition.x), Is.GreaterThan(11f),
                "The side chamber must widen the Mansion rather than lengthen one corridor.");
            Assert.That(floors.Min(x => x.transform.localPosition.z), Is.EqualTo(19.30f).Within(0.01f));
            foreach (var floor in floors)
                CollectionAssert.AreEqual(new[] { "MI_Wood_InternalFloor", "MI_Inner_WoodFloor", "MI_Ceiling" },
                    floor.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m.name).ToArray());

            Scene scene = default;
            try
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var instance = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Select(transform => transform.gameObject)
                    .Single(gameObject => gameObject.name == "Mansion_ZweitesZimmerSeitenkammer");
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
