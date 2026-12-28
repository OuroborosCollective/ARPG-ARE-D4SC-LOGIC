#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AreArpg.UnityClient;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AreArpg.EditorTools
{
    public static class WildwoodOutdoorBake
    {
        public const string Source = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
        const string Output = "Assets/Resources/" + WildwoodOutdoorIndex.Directory;

        [MenuItem("ARE ARPG/Art/Bake Wildwood Outdoor Cells")]
        public static void Bake()
        {
            if (!File.Exists(Source)) throw new FileNotFoundException("Wildwood authoring scene is missing", Source);
            string hash = AssetDatabase.GetAssetDependencyHash(Source).ToString();
            var index = new WildwoodOutdoorIndex { sourceHash = hash };
            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            Scene scene = EditorSceneManager.OpenPreviewScene(Source);
            try
            {
                var roots = scene.GetRootGameObjects().ToDictionary(o => o.name);
                var terrain = roots["Wildwood"];
                var forest = roots["Waldsaeume"];
                var groups = new SortedDictionary<string, GameObject>(StringComparer.Ordinal);
                var bounds = new Dictionary<string, Bounds>(StringComparer.Ordinal);
                foreach (var source in new[] {terrain, forest})
                foreach (Transform child in source.transform.Cast<Transform>().ToArray())
                {
                    Bounds? extent = null;
                    foreach (var renderer in child.GetComponentsInChildren<Renderer>(true))
                        extent = Include(extent, renderer.bounds);
                    foreach (var collider in child.GetComponentsInChildren<Collider>(true))
                        if (collider.enabled && collider.gameObject.activeInHierarchy)
                            extent = Include(extent, collider.bounds);
                    var box = extent ?? new Bounds(child.position, Vector3.zero);
                    string name = source.name + "_Cell_" + Mathf.FloorToInt(box.center.x / 96f) + "_" +
                        Mathf.FloorToInt(box.center.z / 96f);
                    if (!groups.TryGetValue(name, out var group))
                    {
                        group = NewRoot(name, scene);
                        groups.Add(name, group);
                        bounds.Add(name, box);
                    }
                    bounds[name] = Include(bounds[name], box);
                    // The cell is instantiated beneath this original authored root. Preserve the child-local frame.
                    child.SetParent(group.transform, false);
                }

                if (groups.Count == 0) throw new InvalidDataException("Wildwood has no terrain cells.");
                index.cells = groups.Select(pair =>
                {
                    Save(pair.Value, pair.Key);
                    return new WildwoodOutdoorCell { key = pair.Key, parent = pair.Key.Split('_')[0], bounds = bounds[pair.Key] };
                }).ToArray();

                var landmarks = NewRoot("Landmarks", scene);
                foreach (var obj in roots.Values)
                {
                    if (obj.name == "Sonne" || obj.name == "Uebersicht") continue;
                    obj.transform.SetParent(landmarks.transform, true);
                }
                Save(landmarks, "Landmarks");
                File.WriteAllText(Output + "Index.json", JsonUtility.ToJson(index));
                AssetDatabase.ImportAsset(Output + "Index.json", ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"Wildwood baked {groups.Count} outdoor cells from {hash}.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static Bounds Include(Bounds? current, Bounds next)
        {
            if (!current.HasValue) return next;
            var result = current.Value;
            result.Encapsulate(next);
            return result;
        }

        static GameObject NewRoot(string name, Scene scene)
        {
            var obj = new GameObject(name);
            SceneManager.MoveGameObjectToScene(obj, scene);
            return obj;
        }

        static void Save(GameObject obj, string key)
        {
            PrefabUtility.SaveAsPrefabAsset(obj, Output + key + ".prefab", out bool saved);
            if (!saved) throw new IOException("Unable to bake " + key);
        }
    }
}
#endif
