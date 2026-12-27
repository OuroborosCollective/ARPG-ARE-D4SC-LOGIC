using System;
using System.IO;
using System.Linq;
using AreArpg.Core;
using AshenCrypt.WorldForge.EditorTools;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AreArpg.EditorTools
{
    // Private authoring inputs and generated visuals stay outside the public source tree.
    public static class BoneforgedBaker
    {
        const string Input = "Assets/PrivateArt/Boneforged/";
        const string Output = "Assets/Resources/ARE/Visuals/Boneforged/";

        static Texture2D Map(string name, bool normal = false)
        {
            string path = Input + name;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!imp) throw new InvalidDataException(path);
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = name == "Base.jpg";
            imp.mipmapEnabled = true;
            imp.isReadable = false;
            imp.maxTextureSize = name == "Base.jpg" ? 2048 : 1024;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        [MenuItem("ARE ARPG/Art/Bake Boneforged weapons")]
        public static void Build()
        {
            var ids = File.ReadAllLines(Input + "WorldForge.txt");
            if (ids.Length != WeaponCatalog.CryptWeapons.Count || ids.Distinct().Count() != ids.Length)
                throw new InvalidDataException("Expected one World Forge job per weapon, in frozen catalog order");
            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Input + "Boneforged.mat");
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, Input + "Boneforged.mat");
            }
            mat.SetTexture("_BaseMap", Map("Base.jpg"));
            mat.SetTexture("_BumpMap", Map("Normal.jpg", true));
            mat.SetTexture("_MetallicGlossMap", Map("MetalSmooth.png"));
            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetFloat("_Smoothness", 1f);
            mat.EnableKeyword("_NORMALMAP");
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(mat);
            for (int i = 0; i < ids.Length; i++)
            {
                var def = WeaponCatalog.CryptWeapons[i];
                GameObject model = WFBlenderIntake.ImportFbx(ids[i]);
                var source = model.GetComponentsInChildren<MeshFilter>(true).Single();
                var mesh = source.sharedMesh;
                if (!mesh || !mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))
                    throw new InvalidDataException(def.Id + " missing geometry or UV");
                var root = new GameObject(def.Id);
                try
                {
                    var child = new GameObject(def.ModelStem);
                    child.transform.SetParent(root.transform, false);
                    child.transform.localPosition = source.transform.position;
                    child.transform.localRotation = source.transform.rotation;
                    child.transform.localScale = source.transform.lossyScale;
                    child.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = child.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = mat;
                    var b = renderer.bounds;
                    Debug.Log($"BONEFORGED {def.Id} {mesh.name} {mesh.GetIndexCount(0)/3} {b} {child.transform.localRotation}");
                    float height = def.Family == WeaponFamily.Sword ? 1.12f : def.Family == WeaponFamily.Dagger ? .62f : .89f;
                    if (Mathf.Abs(b.size.y - height) > .005f || !b.Contains(Vector3.zero) || b.max.y < height * .60f)
                        throw new InvalidDataException(def.Id + " grip, axis or scale");
                    string path = Output + def.Id + ".prefab";
                    if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException(path);
                    var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (!saved || saved.GetComponentInChildren<MeshFilter>().sharedMesh != mesh ||
                        saved.GetComponentInChildren<MeshRenderer>().sharedMaterial != mat)
                        throw new InvalidDataException(path);
                }
                finally { Object.DestroyImmediate(root); }
            }
            AssetDatabase.SaveAssets();
            string package = Environment.GetEnvironmentVariable("BONEFORGED_PACKAGE");
            if (!string.IsNullOrEmpty(package))
            {
                var paths = WeaponCatalog.CryptWeapons.Select(x => Output + x.Id + ".prefab").ToArray();
                var files = AssetDatabase.GetDependencies(paths).Concat(paths).Distinct()
                    .Where(x => x.StartsWith(Input, StringComparison.Ordinal) || x.StartsWith(Output, StringComparison.Ordinal)
                        || x.StartsWith(WFBlenderIntake.AssetRoot + "/", StringComparison.Ordinal)).ToArray();
                if (files.Length != 16) throw new InvalidDataException(string.Join(", ", files));
                AssetDatabase.ExportPackage(files, package, ExportPackageOptions.Default);
            }
            Debug.Log("BONEFORGED_VERIFIED count=" + ids.Length);
        }
    }
}
