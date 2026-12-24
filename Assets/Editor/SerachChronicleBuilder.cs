using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditorTools
{
    // Private overlay only. Copy the mesh references, never instantiate scripts or change the package.
    public static class SerachChronicleBuilder
    {
        private const string Root = "Assets/Resources/ARE/Visuals";
        private const string Key = "Serach_Chronicle";
        private const string Output = Root + "/" + Key + ".prefab";

        private static string[] Candidates() =>
            AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).Where(IsChronicleCandidate)
                .OrderBy(p => p, StringComparer.Ordinal).ToArray();

        // Never guess among variants, and preserve a previously hand-selected private bake.
        public static void BuildIfAvailable()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Output)) return;
            var found = Candidates();
            if (found.Length == 1) Bake(found[0]);
            else Debug.Log("Magic Props: " + found.Length + " Lesepulte. Keine automatische Auswahl.");
        }

        [MenuItem("ARE ARPG/Art/Build Serach Chronicle from Magic Props")]
        public static void Build()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject) ?? "";
            if (!IsChronicleCandidate(path))
            {
                var candidates = Candidates();
                if (candidates.Length != 1)
                    throw new InvalidOperationException("Bitte das offene Buch auf dem Holzpult in Magic Props auswählen. Treffer: " + candidates.Length);
                path = candidates[0];
            }
            Bake(path);
        }

        private static void Bake(string path)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var shader = Shader.Find("AshenCrypt/ChronicleWear");
            if (!source || !shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Chronicle source or shader unavailable.");
            var lower = source.GetComponentsInChildren<LODGroup>(true)
                .SelectMany(group => group.GetLODs().Skip(1)).SelectMany(lod => lod.renderers).ToArray();
            var meshes = source.GetComponentsInChildren<MeshRenderer>(false)
                .Where(r => r.enabled && !lower.Contains(r)).ToArray();
            if (meshes.Length == 0 || meshes.Any(r => !r.GetComponent<MeshFilter>() || !r.GetComponent<MeshFilter>().sharedMesh ||
                r.sharedMaterials.Length == 0 || r.sharedMaterials.Any(m => !m)))
                throw new InvalidOperationException("A static, fully materialised lectern is required.");
            var bounds = meshes[0].bounds;
            foreach (var m in meshes) bounds.Encapsulate(m.bounds);
            if (bounds.size.y < .001f) throw new InvalidOperationException("Empty lectern.");
            Directory.CreateDirectory(Root);
            AssetDatabase.Refresh();
            var root = new GameObject(Key);
            try
            {
                float scale = 1.12f / bounds.size.y;
                Vector3 foot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                for (int i = 0; i < meshes.Length; ++i)
                {
                    var r = meshes[i];
                    var child = new GameObject(r.name);
                    child.transform.SetParent(root.transform, false);
                    child.transform.localPosition = (r.transform.position - foot) * scale;
                    child.transform.localRotation = r.transform.rotation;
                    child.transform.localScale = r.transform.lossyScale * scale;
                    child.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                    var materials = r.sharedMaterials;
                    for (int j = 0; j < materials.Length; ++j)
                    {
                        var original = materials[j];
                        string dest = Root + "/" + Key + "_" + i + "_" + j + ".mat";
                        var copy = AssetDatabase.LoadAssetAtPath<Material>(dest);
                        if (!copy)
                        {
                            copy = new Material(shader);
                            AssetDatabase.CreateAsset(copy, dest);
                        }
                        copy.shader = shader;
                        string map = original.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                        copy.SetTexture("_BaseMap", null);
                        if (original.HasProperty(map))
                        {
                            copy.SetTexture("_BaseMap", original.GetTexture(map));
                            copy.SetTextureScale("_BaseMap", original.GetTextureScale(map));
                            copy.SetTextureOffset("_BaseMap", original.GetTextureOffset(map));
                        }
                        copy.SetColor("_BaseColor", original.HasProperty("_BaseColor") ? original.GetColor("_BaseColor") :
                            original.HasProperty("_Color") ? original.GetColor("_Color") : Color.white);
                        copy.SetVector("_Foot", r.transform.InverseTransformPoint(foot));
                        Vector3 size = bounds.size;
                        copy.SetVector("_Extent", new Vector4(size.x*scale, size.y*scale, size.z*scale, 1));
                        EditorUtility.SetDirty(copy);
                        materials[j] = copy;
                    }
                    child.AddComponent<MeshRenderer>().sharedMaterials = materials;
                }
                if (!PrefabUtility.SaveAsPrefabAsset(root, Output)) throw new InvalidOperationException(Output);
                AssetDatabase.SaveAssets();
                Debug.Log("Chronik: " + path + " → " + Output);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static bool IsBlueOlivePack(string path) =>
            path.Split('/').Any(segment => new string(segment.Where(char.IsLetterOrDigit)
                .Select(char.ToLowerInvariant).ToArray()) == "magicspellbookbookstandwizardprops");

        private static bool IsPack(string path)
        {
            string key = path.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
            return (IsBlueOlivePack(path) || key.Contains("magicprops")) &&
                (key.EndsWith(".prefab", StringComparison.Ordinal) || key.EndsWith(".fbx", StringComparison.Ordinal));
        }

        private static bool IsChronicleCandidate(string path)
        {
            if (!IsPack(path)) return false;
            // In the reviewed Blue Olive pack, Stand 4 is the authored URP assembly of
            // the open book and the wooden stand. The bare stand and closed-book variants
            // cannot represent the readable Chronicle. Keep the original material overrides.
            if (IsBlueOlivePack(path))
                return string.Equals(Path.GetFileName(path), "Magic Book-Stand 4.prefab", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), "URP", StringComparison.OrdinalIgnoreCase);
            string n = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            return n.Contains("lectern") || n.Contains("book") &&
                (n.Contains("stand") || n.Contains("holder") || n.Contains("pedestal"));
        }
    }
}
