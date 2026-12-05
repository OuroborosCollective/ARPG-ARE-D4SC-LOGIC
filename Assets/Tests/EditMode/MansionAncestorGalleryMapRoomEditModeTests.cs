using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AreArpg.EditMode.Tests
{
    public sealed class MansionAncestorGalleryMapRoomEditModeTests
    {
        private const string PrefabPath = "Assets/PrivateArt/Ressourcenland/Mansion/Mansion_AhnengalerieKartenkammer.prefab";
        private const string ScenePath = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";

        [Test]
        public void PurchasedAncestorGalleryAndMapRoomContinueTheWalkableMansionInterior()
        {
            MansionArtGuard.Require(PrefabPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "The Mansion must continue into the ancestor gallery and map room.");

            var filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            Assert.AreEqual(14, filters.Length);
            Assert.AreEqual(14, renderers.Length);
            Assert.AreEqual(14, prefab.GetComponentsInChildren<Collider>(true).Length,
                "Every structural module needs an independently read collision boundary.");
            CollectionAssert.AreEquivalent(new[] {
                "SM_Wood_Internal_Floor01_Ahnengalerie",
                "SM_Internal_Wall_DoorFrame01_Kartenkammer",
                "SM_Internal_Wall_wall02_Ahnengalerie_W",
                "SM_Internal_Wall_wall03_Ahnengalerie_W",
                "SM_Internal_Wall_corner01_Ahnengalerie_W",
                "SM_Internal_Wall_wall02_Ahnengalerie_Nord_A",
                "SM_Internal_Wall_wall03_Ahnengalerie_Nord_B",
                "SM_Internal_Wall_wall02_Ahnengalerie_Nord_C",
                "SM_Internal_Wall_wall02_Ahnengalerie_Sued_A",
                "SM_Internal_Wall_wall03_Ahnengalerie_Sued_B",
                "SM_Internal_Wall_wall02_Ahnengalerie_Sued_C",
                "SM_Internal_Wall_wall02_Ahnengalerie_Ost_A",
                "SM_Internal_Wall_wall03_Ahnengalerie_Ost_B",
                "SM_Internal_Wall_corner01_Ahnengalerie_Ost_C"
            }, filters.Select(x => x.gameObject.name).ToArray());

            Assert.IsTrue(filters.All(x => x.sharedMesh && x.sharedMesh.vertexCount > 0 &&
                x.sharedMesh.tangents.Length == x.sharedMesh.vertexCount));
            Assert.IsTrue(renderers.All(x => x.sharedMaterials.Length > 0 &&
                x.sharedMaterials.All(m => m && m.shader && !ShaderUtil.ShaderHasError(m.shader) && m.GetTexture("_BaseMap"))));
            CollectionAssert.AreEquivalent(new[] {
                "SM_Wood_Internal_Floor01", "SM_Internal_Wall_DoorFrame01",
                "SM_Internal_Wall_wall02", "SM_Internal_Wall_wall03",
                "SM_Internal_Wall_corner01"
            }, filters.Select(x => x.sharedMesh.name).Distinct().ToArray());

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                GameObject parent = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Transform>(true))
                    .Select(x => x.gameObject).Single(x => x.name == "HauntedMansion_Seitenpfad");
                Transform instance = parent.transform.Find("Mansion_AhnengalerieKartenkammer");
                Assert.IsNotNull(instance, "The purchased ancestor-gallery prefab must be an authored child of the active Mansion route.");
                Assert.AreEqual(PrefabPath, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance));
                Assert.That(Vector3.Distance(instance.localPosition, new Vector3(452.96835f, 65.5f, 559.22504f)), Is.LessThan(.0001f));
                Assert.That(Quaternion.Angle(instance.localRotation, Quaternion.Euler(0f, 12f, 0f)), Is.LessThan(.001f));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
