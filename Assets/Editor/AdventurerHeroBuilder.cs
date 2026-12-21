using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AreArpg.EditorTools
{
    /// <summary>Bakes only the licensed player's visuals. Keep the vendor input and all derivatives private.</summary>
    public static class AdventurerHeroBuilder
    {
        const string Root = "Assets/PrivateArt/AshenAdventurer/";
        const string Src = Root + "Source/";
        const string MeshName = "AshenAdventurer_GameMesh";
        static readonly string[] Parts = { "Body_1", "Hairs", "Outfit_Shirt", "Outfit_Pant", "Outfit_Legs",
                                           "Outfit_Shoes", "Outfit_Hands", "Outfit_Belt" };

        [MenuItem("ARE ARPG/Art/Build Adventurer and refit the arsenal")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Bake the hero outside play mode.");
            var model = Require<GameObject>(Src + "Prefabs/Adventurer.prefab");
            var root = Object.Instantiate(model);
            try
            {
                root.name = "AdventurerHero";
                var animator = root.GetComponentsInChildren<Animator>(true).Single();
                if (!animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman || animator.gameObject != root)
                    throw new InvalidOperationException("A valid root Humanoid is required.");
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = null;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var all = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var parts = Parts.Select(n => all.Single(r => r.name == n && r.enabled && r.gameObject.activeInHierarchy)).ToArray();
                var skin = Combine(animator, parts);
                foreach (var old in all)
                {
                    if (old.transform.childCount != 0 || skin.bones.Contains(old.transform))
                        throw new InvalidOperationException("Unexpected bone or attachment under " + old.name);
                    Object.DestroyImmediate(old.gameObject);
                }
                // Strip the vendor's ragdoll from the private visual copy. The player already owns collision.
                foreach (var joint in root.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(joint);
                foreach (var collider in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
                foreach (var body in root.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(body);
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                    if (!(component is Transform) && component != skin && component != animator)
                        throw new InvalidOperationException("Unexpected source component " + component);
                if (!PrefabUtility.SaveAsPrefabAsset(root, Root + "AdventurerHero.prefab"))
                    throw new IOException("Unable to save private hero.");
                Debug.Log($"ADVENTURER_BODY vertices={skin.sharedMesh.vertexCount} triangles={skin.sharedMesh.triangles.Length / 3} bones={skin.bones.Length} slots={skin.sharedMaterials.Length} bounds={skin.sharedMesh.bounds}");
            }
            finally { Object.DestroyImmediate(root); }
            PreserveWatchman();
            EntryCombatArtBuilder.PrepareAdventurerClips();
            EntryCombatArtBuilder.SelectAdventurer();
            AssetDatabase.SaveAssets();
            EntryWorldArtBuilder.RebuildHero();
            AdventurerGearBaker.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("ADVENTURER_BUILD_COMPLETE");
        }

        // In act III the watchman used the old player's skin. Preserve the actual prefab and its
        // clothing masks before replacing either of the player's resources.
        static void PreserveWatchman()
        {
            const string dir = "Assets/Resources/ARE/Visuals/";
            const string actor = dir + "EntryWatchman.prefab";
            const string wardrobe = dir + "RegionalFit_EntryWatchman.asset";
            if (!File.Exists(actor) && !File.Exists(wardrobe))
            {
                var old = Require<AreArpg.UnityClient.RegionalBodyFit>(dir + "RegionalFit_EntryHero.asset");
                if (old.Adventurer || !old.Original || !old.HoodedUniform)
                    throw new InvalidOperationException("Keep the original watchman and hooded clothing before migrating.");
                if (!AssetDatabase.CopyAsset(dir + "EntryHero.prefab", actor) ||
                    !AssetDatabase.CopyAsset(dir + "RegionalFit_EntryHero.asset", wardrobe))
                    throw new IOException("Unable to preserve the regional watchman.");
            }
            var guard = Require<GameObject>(actor).GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            var fit = Require<AreArpg.UnityClient.RegionalBodyFit>(wardrobe);
            if (!guard.sharedMesh || fit.Adventurer || guard.sharedMesh != fit.Original || !fit.HoodedUniform)
                throw new InvalidOperationException("Mismatched regional watchman and clothing.");
        }

        static T Require<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new InvalidOperationException("Missing " + typeof(T).Name + " at " + path);
            return asset;
        }

        static T Preserve<T>(T value, string path) where T : Object
        {
            var current = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!current)
            {
                AssetDatabase.CreateAsset(value, path);
                return value;
            }
            EditorUtility.CopySerialized(value, current);
            EditorUtility.SetDirty(current);
            Object.DestroyImmediate(value);
            return current;
        }

        // Every source mesh may have a different local frame. Recover its authored bind frame
        // from the original bone palette instead of copying a pose sampled from an animation.
        static SkinnedMeshRenderer Combine(Animator avatar, SkinnedMeshRenderer[] parts)
        {
            var root = avatar.transform;
            var joints = new List<Transform>();
            int Joint(Transform bone)
            {
                if (!bone || !bone.IsChildOf(root)) throw new InvalidOperationException("Unbound Adventurer joint");
                int i = joints.IndexOf(bone);
                if (i >= 0) return i;
                joints.Add(bone);
                return joints.Count - 1;
            }
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var joint = avatar.GetBoneTransform((HumanBodyBones)i);
                if (joint) Joint(joint);
            }
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uv = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var faces = new List<int[]>();
            var materials = new List<Material>();
            foreach (var part in parts)
            {
                var mesh = part.sharedMesh;
                if (!mesh || !mesh.isReadable || mesh.subMeshCount != part.sharedMaterials.Length)
                    throw new InvalidOperationException("Check source readability and material slots for " + part.name);
                var bones = part.bones;
                var indices = bones.Select(Joint).ToArray();
                var original = mesh.bindposes;
                if (bones.Length != original.Length || bones.Length == 0) throw new InvalidOperationException("Invalid bind for " + part.name);
                var matrix = root.worldToLocalMatrix * bones[0].localToWorldMatrix * original[0];
                var normalMatrix = matrix.inverse.transpose;
                var offset = vertices.Count;
                var v = mesh.vertices;
                var n = mesh.normals;
                var t = mesh.tangents;
                var w = mesh.boneWeights;
                var tex = mesh.uv;
                if (n.Length != v.Length || t.Length != v.Length || w.Length != v.Length || tex.Length != v.Length)
                    throw new InvalidOperationException("Missing vertex streams for " + part.name);
                float flip = matrix.determinant < 0 ? -1 : 1;
                for (int i = 0; i < v.Length; i++)
                {
                    var bw = w[i];
                    bw.boneIndex0 = indices[bw.boneIndex0];
                    bw.boneIndex1 = bw.weight1 > 0 ? indices[bw.boneIndex1] : 0;
                    bw.boneIndex2 = bw.weight2 > 0 ? indices[bw.boneIndex2] : 0;
                    bw.boneIndex3 = bw.weight3 > 0 ? indices[bw.boneIndex3] : 0;
                    if (Mathf.Abs(bw.weight0 + bw.weight1 + bw.weight2 + bw.weight3 - 1) > .002f)
                        throw new InvalidOperationException("Unweighted vertex on " + part.name);
                    weights.Add(bw);
                    var point = matrix.MultiplyPoint3x4(v[i]);
                    if (part.name == "Body_1") point = FitUnderCollar(point);
                    vertices.Add(point);
                    normals.Add(normalMatrix.MultiplyVector(n[i]).normalized);
                    var dir = matrix.MultiplyVector(t[i]).normalized;
                    tangents.Add(new Vector4(dir.x, dir.y, dir.z, t[i].w * flip));
                    uv.Add(tex[i]);
                }
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var sourceMaterial = part.sharedMaterials[sub];
                    if (!sourceMaterial) throw new InvalidOperationException("Missing material on " + part.name);
                    // Skip the separate refraction surface. The eyes retain their own iris and normal textures.
                    if (sourceMaterial.name == "MS_EyeGlass") continue;
                    materials.Add(Surface(part.name, sourceMaterial.name));
                    int[] tri = mesh.GetTriangles(sub);
                    for (int k = 0; k < tri.Length; k++) tri[k] += offset;
                    if (flip < 0)
                        for (int k = 0; k < tri.Length; k += 3) (tri[k], tri[k+1]) = (tri[k+1], tri[k]);
                    faces.Add(tri);
                }
            }
            var body = new Mesh { name = MeshName, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            body.SetVertices(vertices);
            body.SetNormals(normals);
            body.SetTangents(tangents);
            body.SetUVs(0, uv);
            body.bindposes = joints.Select(b => b.worldToLocalMatrix * root.localToWorldMatrix).ToArray();
            body.boneWeights = weights.ToArray();
            body.subMeshCount = faces.Count;
            for (int i = 0; i < faces.Count; i++) body.SetTriangles(faces[i], i, false);
            body.RecalculateBounds();
            if (!(body.bounds.size.y > 1.3f && body.bounds.size.y < 2.5f))
                throw new InvalidOperationException("Unexpected bind dimensions " + body.bounds);
            body = Preserve(body, Root + MeshName + ".asset");
            var render = new GameObject("AdventurerSkin").AddComponent<SkinnedMeshRenderer>();
            render.transform.SetParent(root, false);
            render.sharedMesh = body;
            render.sharedMaterials = materials.ToArray();
            render.bones = joints.ToArray();
            render.rootBone = root;
            render.localBounds = new Bounds(body.bounds.center, body.bounds.size + Vector3.one * .55f);
            render.updateWhenOffscreen = true;
            return render;
        }

        // The torso ends just below this shirt's V-neck. The coarser cloth and finer skin
        // bend differently on a forward strike. Tuck the covered lip behind the fabric
        // in the Adventurer's metre-scale bind frame, tapering to zero at the open neck.
        static Vector3 FitUnderCollar(Vector3 point)
        {
            float x = Mathf.Abs(point.x);
            if (point.y < 1.37f || point.y >= 1.48f || point.z <= .075f || x >= .15f) return point;
            float covered = Mathf.InverseLerp(.008f, .030f, x) * Mathf.InverseLerp(.15f, .095f, x);
            float depth = Mathf.InverseLerp(1.48f, 1.43f, point.y) * Mathf.InverseLerp(.075f, .11f, point.z);
            point.z -= .014f * Mathf.SmoothStep(0f, 1f, covered * depth);
            return point;
        }

        static Texture2D Texture(string name)
        {
            var path = Directory.GetFiles(Src + "Textures", name + ".png", SearchOption.AllDirectories).Single();
            return Require<Texture2D>(path.Replace('\\', '/'));
        }

        static Material Surface(string part, string source)
        {
            string key = source.Replace("MS_", "");
            bool hair = key == "Hair", brows = key == "EyebrowsBeard" || key == "Eyelashes";
            bool cloth = key == "Outfit";
            string suffix = cloth ? "M_" + part : source.Replace("MS_", hair || brows ? "MS_" : "M_");
            string prefix = "T_Adventurer_" + key;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP Lit is required.");
            var material = new Material(shader) { name = "Ashen_" + suffix };
            var albedo = Texture(hair ? "T_Hairs_DarkGray_BaseColor" : brows ? "T_" + key : prefix + "_BaseMap");
            // Eyelashes use the grayscale map for opacity. The supplied alpha is solid,
            // whereas the separate eyebrow mask already carries its own cutout.
            if (key == "Eyelashes")
            {
                var opacity = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(albedo));
                if (opacity.alphaSource != TextureImporterAlphaSource.FromGrayScale)
                {
                    opacity.alphaSource = TextureImporterAlphaSource.FromGrayScale;
                    opacity.SaveAndReimport();
                    albedo = Texture("T_Eyelashes");
                }
            }
            material.SetTexture("_BaseMap", albedo);
            material.SetColor("_BaseColor", brows ? new Color(.13f, .105f, .085f) :
                key == "Eyes" ? new Color(.78f, .77f, .75f) : cloth ? new Color(.68f, .66f, .63f) :
                key == "Face" || key == "Body" ? new Color(.95f, .91f, .88f) : Color.white);
            material.SetFloat("_Smoothness", key == "Eyes" ? .62f : cloth ? .25f : .31f);
            if (!brows)
            {
                var bump = Texture(hair ? "T_Hairs_Normal" : prefix + "_Normal");
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(bump));
                if (importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                    bump = Texture(hair ? "T_Hairs_Normal" : prefix + "_Normal");
                }
                material.SetTexture("_BumpMap", bump);
                material.SetFloat("_BumpScale", hair ? .45f : .85f);
                material.EnableKeyword("_NORMALMAP");
            }
            if (hair || brows)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", hair ? .32f : .4f);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (cloth)
            {
                material.SetTexture("_MetallicGlossMap", Texture(prefix + "_MetallicSmoothness"));
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            return Preserve(material, Root + material.name + ".mat");
        }
    }
}
