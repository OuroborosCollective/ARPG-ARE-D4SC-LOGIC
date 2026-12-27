using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditorTools
{
    /// <summary>Import the three private, already weighted FBX files. All timings refer to the authored 30 fps takes.</summary>
    public static class ReaverEnemyBuilder
    {
        private const string Source = "Assets/PrivateArt/Reavers/";
        private const string Output = "Assets/Resources/ARE/Visuals/";
        private static readonly string[] Takes = { "Idle", "Move", "Attack", "Hit", "Death" };

        [MenuItem("ARE/Art/Build crypt reavers")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                throw new InvalidOperationException("Run the reaver import in Edit Mode.");
            if (!AssetDatabase.IsValidFolder(Output.TrimEnd('/')))
            {
                Directory.CreateDirectory(Output);
                AssetDatabase.Refresh();
            }
            BuildOne("GravebornRavager", 14, 1.24f);
            BuildOne("SkullhornReaver", 19, 1.12f);
            BuildOne("DreadclawWarlord", 22, 1.06f);
            AssetDatabase.SaveAssets();
        }

        private static void BuildOne(string key, int impactFrame, float gait)
        {
            string stem = Source + key + "/" + key;
            string fbx = stem + ".fbx";
            var importer = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (importer == null) throw new FileNotFoundException("Missing private model", fbx);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.optimizeGameObjects = false;
            importer.isReadable = false;
            importer.addCollider = importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            importer.animationRotationError = .15f;
            importer.animationPositionError = .08f;
            var takes = importer.defaultClipAnimations;
            foreach (var t in takes)
            {
                t.name = t.takeName.Split('|').Last();
                t.loopTime = t.name == "Idle" || t.name == "Move";
                t.loopPose = false;
                t.lockRootHeightY = t.lockRootPositionXZ = t.lockRootRotation = true;
                t.keepOriginalPositionY = t.keepOriginalPositionXZ = t.keepOriginalOrientation = true;
            }
            if (!Takes.OrderBy(s => s).SequenceEqual(takes.Select(t => t.name).OrderBy(s => s)))
                throw new InvalidDataException("Unexpected takes in " + fbx);
            importer.clipAnimations = takes;
            importer.SaveAndReimport();

            var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .Where(c => Takes.Contains(c.name)).ToDictionary(c => c.name);
            if (clips.Count != 5 || clips.Values.Any(c => c.empty || c.length <= 0f || Mathf.Abs(c.frameRate - 30f) > .01f))
                throw new InvalidDataException("Missing, empty or retimed animation in " + fbx);
            var controller = CryptEnemyArtBuilder.Controller(gait, impactFrame / 30f, key,
                clips["Idle"], clips["Move"], clips["Attack"], clips["Hit"], clips["Death"]);
            var material = Surface(stem);
            var root = new GameObject(key);
            try
            {
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                GameObject figure = UnityEngine.Object.Instantiate(model, root.transform, false);
                figure.name = key + "_Figure";
                var skin = figure.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                if (skin.bones.Length != (key == "GravebornRavager" ? 27 : 25) ||
                    skin.bones.Any(t => t == null) || skin.sharedMesh.GetIndexCount(0) != 90000 ||
                    skin.bones.Single(t => t.name == "Toe.L").position.z <= skin.bones.Single(t => t.name == "Foot.L").position.z)
                    throw new InvalidDataException("Unexpected skeleton, mesh or facing in " + fbx);
                skin.sharedMaterial = material;
                skin.quality = SkinQuality.Bone4;
                var animator = figure.GetComponent<Animator>();
                if (!animator || !animator.avatar || !animator.avatar.isValid)
                    throw new InvalidDataException("Missing generic avatar in " + fbx);
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                if (!PrefabUtility.SaveAsPrefabAsset(root, Output + key + ".prefab"))
                    throw new IOException("Could not save " + key);
                Debug.Log($"CRYPT_BUILT {key} {skin.bones.Length} bones, {clips.Count} takes, impact at frame {impactFrame}");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static Texture2D Texture(string path, bool normal, bool srgb)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) throw new FileNotFoundException("Missing texture", path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = 1024;
            ti.isReadable = ti.alphaIsTransparency = false;
            ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Pack linear metalness in red and inverted roughness in alpha before mobile compression.
        private static void Pack(string stem, string dest)
        {
            var metal = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            var rough = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D rgba = null;
            try
            {
                if (!ImageConversion.LoadImage(metal, File.ReadAllBytes(stem + "_Metal.png")) ||
                    !ImageConversion.LoadImage(rough, File.ReadAllBytes(stem + "_Rough.png")) ||
                    rough.width != metal.width || rough.height != metal.height)
                    throw new InvalidDataException("Invalid surface maps for " + stem);
                Color32[] pixels = metal.GetPixels32(), r = rough.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(pixels[i].r, 0, 0, (byte)(255 - r[i].r));
                rgba = new Texture2D(metal.width, metal.height, TextureFormat.RGBA32, false, true);
                rgba.SetPixels32(pixels);
                rgba.Apply();
                File.WriteAllBytes(dest, ImageConversion.EncodeToPNG(rgba));
            }
            finally
            {
                if (rgba) UnityEngine.Object.DestroyImmediate(rgba);
                UnityEngine.Object.DestroyImmediate(rough);
                UnityEngine.Object.DestroyImmediate(metal);
            }
            AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceSynchronousImport);
        }

        private static Material Surface(string stem)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("Missing URP Lit");
            string gloss = stem + "_MetallicGloss.png";
            Pack(stem, gloss);
            var albedo = Texture(stem + "_Base.png", false, true);
            var normal = Texture(stem + "_Normals.png", true, false);
            var packed = Texture(gloss, false, false);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(stem + ".mat");
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, stem + ".mat");
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", .85f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", packed);
            mat.SetFloat("_Smoothness", .74f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
