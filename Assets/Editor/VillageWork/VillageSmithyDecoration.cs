using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditorTools
{
    /// <summary>
    /// Reproduces the owner's 2026-11-28 smithy decoration from the installed Armory source.
    /// Only its original mesh is copied; the bucket is passive scenery and owns no stock or Core state.
    /// </summary>
    internal static class VillageSmithyDecoration
    {
        internal const string PartName = "Armory_QuenchBucket";
        internal const string SourcePrefab = "Assets/Daniel Mistage/Stylized Fantasy Armory/Prefabs/Decorative Props/Bucket/Bucket Parts/Bucket.001.prefab";
        internal const string MaterialPath = "Assets/PrivateArt/StoreIntake/SmithyBucket.mat";
        private const string RoomPrefab = "Assets/Resources/ARE/Visuals/RoomSmithy.prefab";

        /// <summary>Existing private authoring stays byte-identical; add the optional part only when absent.</summary>
        internal static void BuildMissing()
        {
            if (!File.Exists(SourcePrefab)) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPrefab);
            if (prefab == null || HasBucket(prefab)) return;
            GameObject contents = PrefabUtility.LoadPrefabContents(RoomPrefab);
            try
            {
                if (AddIfInstalled(contents))
                {
                    PrefabUtility.SaveAsPrefabAsset(contents, RoomPrefab, out bool saved);
                    if (!saved) throw new InvalidOperationException("Schmiede-Dekoration konnte nicht gespeichert werden.");
                    AssetDatabase.SaveAssets();
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }

        internal static bool AddIfInstalled(GameObject room)
        {
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (room.name != "RoomSmithy" || HasBucket(room) || !File.Exists(SourcePrefab)) return false;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefab);
            if (source == null) throw new InvalidOperationException("Installierter Schmiedeeimer lässt sich nicht laden: " + SourcePrefab);
            MeshFilter[] filters = source.GetComponentsInChildren<MeshFilter>(true);
            if (filters.Length != 1 || filters[0].sharedMesh == null)
                throw new InvalidOperationException("Der originale Schmiedeeimer muss genau ein Mesh enthalten.");
            Mesh mesh = filters[0].sharedMesh;
            Bounds bounds = mesh.bounds;
            float[] dimensions = { bounds.center.x, bounds.center.y, bounds.center.z, bounds.size.x, bounds.size.y, bounds.size.z };
            float longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (longest <= 0f || dimensions.Any(v => float.IsNaN(v) || float.IsInfinity(v)))
                throw new InvalidOperationException("Der originale Schmiedeeimer hat ungültige Abmessungen.");
            Material material = BucketMaterial();
            float scale = .48f / longest;
            var bucket = new GameObject(PartName);
            bucket.transform.SetParent(room.transform, false);
            bucket.transform.localRotation = Quaternion.identity;
            bucket.transform.localScale = Vector3.one * scale;
            bucket.transform.localPosition = new Vector3(-2.9f - bounds.center.x * scale,
                -bounds.min.y * scale, 2.8f - bounds.center.z * scale);
            bucket.AddComponent<MeshFilter>().sharedMesh = mesh;
            bucket.AddComponent<MeshRenderer>().sharedMaterial = material;
            return true;
        }

        private static bool HasBucket(GameObject room)
        {
            return room.GetComponentsInChildren<Transform>(true).Any(t => t != room.transform && t.name == PartName);
        }

        private static Material BucketMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) return material;
            if (File.Exists(MaterialPath))
                throw new InvalidOperationException("Der Materialpfad des Schmiedeeimers ist belegt: " + MaterialPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP/Lit fehlt.");
            if (!AssetDatabase.IsValidFolder("Assets/PrivateArt")) AssetDatabase.CreateFolder("Assets", "PrivateArt");
            if (!AssetDatabase.IsValidFolder("Assets/PrivateArt/StoreIntake")) AssetDatabase.CreateFolder("Assets/PrivateArt", "StoreIntake");
            material = new Material(shader) { name = "SmithyBucket" };
            material.SetColor("_BaseColor", new Color(.20f, .16f, .13f));
            material.SetFloat("_Metallic", .24f);
            material.SetFloat("_Smoothness", .20f);
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }
    }
}
