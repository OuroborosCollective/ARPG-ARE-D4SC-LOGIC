using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AreArpg.Editor
{
    /// <summary>
    /// Build passive Glutklamm prefabs from licensed local art. The six bodies share the game's
    /// existing enemy animation contract. No vendor script, scene, collider or controller is required.
    /// </summary>
    public static class RiftBaker
    {
        const string Root = "Assets/PrivateArt/Rift/";
        const string Input = Root + "Source/";
        const string Output = Root + "Baked/";
        const string Prefabs = Root + "Resources/ARE/Visuals/";

        [MenuItem("ARE/Art/Rebuild Glutklamm figures")]
        public static void Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                throw new InvalidOperationException("Rebuild the Rift figures in Edit Mode.");
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(Prefabs);
            AssetDatabase.Refresh();
            var combat = Resources.Load<RuntimeAnimatorController>("ARE/Visuals/EntryEnemy2");
            if (!combat || !combat.animationClips.Any() || combat.animationClips.Any(c => !c || !c.humanMotion || c.empty))
                throw new InvalidDataException("A humanoid EntryEnemy2 controller is required.");
            var hair = HairMask();
            Build("LittleDemon", 1.18f, "Body Mouth Eyes", combat, hair);
            Build("HellBrute", 2.48f, "Body Mouth Eyes", combat, hair);
            Build("DeathKnight", 2.12f, "Face Body Eyes", combat);
            Build("Archmage", 1.99f, "Body Face", combat);
            Build("Destroyer", 2.55f, "Armor Body Face", combat);
            Build("Warlord", 2.67f, "Face Body Eyes Mouth", combat);
        }

        static T Need<T>(string file) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(Input + file);
            if (!a) throw new FileNotFoundException(Input + file);
            return a;
        }

        static T Store<T>(T resource, string name, string extension = ".asset") where T : Object
        {
            string path = Output + name + extension;
            resource.name = name;
            var old = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!old)
            {
                AssetDatabase.CreateAsset(resource, path);
                return resource;
            }
            EditorUtility.CopySerialized(resource, old);
            Object.DestroyImmediate(resource);
            AssetDatabase.SaveAssetIfDirty(old);
            return old;
        }

        // FBX submesh order follows each original character prefab. Warlord ships with
        // interchangeable front/back flaps. Keep the rigged base version without the duplicates.
        static void Build(string role, float height, string slots, RuntimeAnimatorController combat, Texture2D hair = null)
        {
            bool brute = role == "HellBrute";
            string source = brute ? "LittleDemon" : role;
            var model = Need<GameObject>(source + ".fbx");
            var root = new GameObject("Rift" + role);
            try
            {
                var art = Object.Instantiate(model, root.transform, false);
                art.name = role;
                var rig = art.GetComponent<Animator>();
                if (!rig || !rig.avatar || !rig.avatar.isValid || !rig.isHuman)
                    throw new InvalidDataException(source + " needs its original humanoid mapping.");
                rig.applyRootMotion = false;
                rig.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                var surfaces = new Dictionary<string, Material>();
                Material Surface(string slot)
                {
                    if (!surfaces.TryGetValue(slot, out var mat))
                        surfaces[slot] = mat = MaterialFor(role, slot, hair);
                    return mat;
                }

                int morphed = 0, triangles = 0;
                foreach (var skin in art.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    string part = skin.name;
                    if (part.StartsWith("Eyelashes_", StringComparison.Ordinal) || part == "Eyebrows" ||
                        part == "Armor_Flap_Front_Bones" || part == "Armor_Flap_Back_Bones")
                    {
                        // Eyebrows are already painted into the selected colour maps.
                        Object.DestroyImmediate(skin.gameObject);
                        continue;
                    }
                    if (!skin.sharedMesh || skin.bones.Length == 0 || skin.bones.Any(t => !t))
                        throw new InvalidDataException(role + " incomplete skin " + part);
                    if (source == "LittleDemon")
                    {
                        skin.sharedMesh = DemonShape(skin.sharedMesh, role + "_" + part, brute);
                        if (brute) morphed++;
                    }
                    string single = part == "Hairs" ? "Hair" : source == "LittleDemon" ? "Outfit" :
                        role == "Destroyer" || (role == "Warlord" && part.StartsWith("Armor_", StringComparison.Ordinal))
                        ? "Armor" : "Horns";
                    var names = part == "Body" ? slots.Split(' ') : new[] { single };
                    if (skin.sharedMesh.subMeshCount != names.Length)
                        throw new InvalidDataException(role + " unexpected submesh count on " + part);
                    skin.sharedMaterials = names.Select(Surface).ToArray();
                    skin.quality = SkinQuality.Bone4;
                    skin.updateWhenOffscreen = false;
                    for (int i = 0; i < skin.sharedMesh.subMeshCount; ++i)
                        triangles += (int)skin.sharedMesh.GetIndexCount(i) / 3;
                    var bounds = skin.localBounds;
                    bounds.Expand(bounds.size * .8f);
                    skin.localBounds = bounds;
                }
                if (brute && morphed != 6) throw new InvalidDataException("Expected six transformed skins.");
                // Use actual deformed vertices rather than culling bounds, horns or held weapons.
                var body = art.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(s => s.name == "Body");
                Bounds rest = Measure(body);
                if (rest.size.y < .01f || float.IsNaN(rest.size.y) || float.IsInfinity(rest.size.y)) throw new InvalidDataException(role + " invalid height.");
                art.transform.localScale *= height / rest.size.y;
                rest = Measure(body);
                art.transform.localPosition -= Vector3.up * rest.min.y;
                rest = Measure(body);
                if (Mathf.Abs(rest.min.y) > .005f || Mathf.Abs(rest.size.y - height) > .005f)
                    throw new InvalidDataException($"{role} bind pose height={rest.size.y:F3} ground={rest.min.y:F3}");
                rig.runtimeAnimatorController = combat;
                if (!hair) AttachWeapon(role, rig, Surface("Weapon"));
                if (root.GetComponentsInChildren<Component>(true).Any(c => !(c is Transform || c is Renderer ||
                    c is Animator || c is MeshFilter))) throw new InvalidDataException(role + " active component.");
                if (!PrefabUtility.SaveAsPrefabAsset(root, Prefabs + root.name + ".prefab"))
                    throw new IOException("Unable to save " + role);
                Debug.Log($"RIFT_BAKED {role} height={rest.size.y:F3} ground={rest.min.y:F3} bodyTris={triangles} transformed={morphed}");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static Bounds Measure(SkinnedMeshRenderer skin)
        {
            var pose = new Mesh();
            try
            {
                skin.BakeMesh(pose, false);
                var vertices = pose.vertices;
                // The baked vertices already contain the inherited body scale on this rig.
                var matrix = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                var b = new Bounds(matrix.MultiplyPoint3x4(vertices[0]), Vector3.zero);
                for (int i = 1; i < vertices.Length; ++i) b.Encapsulate(matrix.MultiplyPoint3x4(vertices[i]));
                return b;
            }
            finally { Object.DestroyImmediate(pose); }
        }

        // Both forms originate in the same authored mesh. Fold the last Transform frame
        // into the rest pose once in the editor. Bone weights, UVs and bind poses stay intact.
        static Mesh DemonShape(Mesh source, string key, bool brute)
        {
            var result = Object.Instantiate(source);
            if (brute)
            {
                int index = Enumerable.Range(0, source.blendShapeCount).Single(i =>
                    source.GetBlendShapeName(i).Split('.').Last() == "Transform");
                var points = result.vertices;
                var normals = result.normals;
                var change = new Vector3[points.Length];
                var directions = new Vector3[points.Length];
                source.GetBlendShapeFrameVertices(index, source.GetBlendShapeFrameCount(index) - 1, change, directions, null);
                if (!change.Any(v => v.sqrMagnitude > 1e-12f)) throw new InvalidDataException("Empty morph " + key);
                for (int i = 0; i < points.Length; ++i)
                {
                    points[i] += change[i];
                    normals[i] = (normals[i] + directions[i]).normalized;
                }
                result.vertices = points;
                if (directions.Any(v => v.sqrMagnitude > 1e-12f)) result.normals = normals;
                else result.RecalculateNormals();
                result.RecalculateTangents();
                result.RecalculateBounds();
            }
            result.ClearBlendShapes();
            return Store(result, key);
        }

        static Material MaterialFor(string role, string slot, Texture2D hair)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidDataException("URP Lit unavailable.");
            var material = new Material(shader);
            string key = role + "_" + slot;
            var map = slot == "Hair" ? hair : Need<Texture2D>(key + ".png");
            material.SetTexture("_BaseMap", map);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", slot == "Eyes" ? .48f : slot == "Weapon" ? .34f : .18f);
            material.SetFloat("_Metallic", slot == "Armor" || slot == "Weapon" ? .35f : .02f);
            if (slot == "Eyes" || key == "Warlord_Armor")
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                material.SetTexture("_EmissionMap", map);
                material.SetColor("_EmissionColor", slot == "Eyes" ? new Color(1.3f,.6f,.25f) : Color.black);
            }
            if (slot == "Hair")
            {
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetFloat("_AlphaClip", 1);
                material.SetFloat("_Cutoff", .32f);
                material.SetFloat("_Cull", 0);
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = 2450;
            }
            return Store(material, key, ".mat");
        }

        static Texture2D HairMask()
        {
            var strand = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var alpha = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!strand.LoadImage(File.ReadAllBytes(Input + "T_Hairs_Brown_BaseColor.png")) ||
                    !alpha.LoadImage(File.ReadAllBytes(Input + "T_Hairs_Opacity.png")))
                    throw new InvalidDataException("Missing demon hair colour or opacity.");
                var pixels = new Color32[512 * 512];
                for (int i = 0; i < pixels.Length; i++)
                {
                    float x = ((i % 512) + .5f) / 512f, y = ((i / 512) + .5f) / 512f;
                    var color = strand.GetPixelBilinear(x, y);
                    color.a = alpha.GetPixelBilinear(x, y).r;
                    pixels[i] = color;
                }
                var mask = new Texture2D(512, 512, TextureFormat.RGBA32, true);
                mask.SetPixels32(pixels);
                mask.Apply();
                return Store(mask, "Demon_Hair");
            }
            finally
            {
                Object.DestroyImmediate(strand);
                Object.DestroyImmediate(alpha);
            }
        }

        // The socket offsets are measured in each package's local right-hand coordinates.
        static void AttachWeapon(string role, Animator rig, Material surface)
        {
            var hand = rig.GetBoneTransform(HumanBodyBones.RightHand);
            if (!hand || hand.name != "hand_r") throw new InvalidDataException(role + " hand socket");
            var grip = new GameObject(role == "Destroyer" ? "Axe" : "Sword").transform;
            grip.SetParent(hand, false);
            grip.localRotation = Quaternion.Euler(90f, 0f, 0f);
            switch (role)
            {
                case "DeathKnight": grip.localPosition = new Vector3(.1035f, -.0225f, 0f); break;
                case "Archmage":
                    grip.localPosition = new Vector3(.1325f, -.02f, 0f);
                    grip.localScale = Vector3.one * .8f;
                    break;
                case "Destroyer":
                    grip.localPosition = new Vector3(.105f, -.0195f, 0f);
                    grip.localRotation = new Quaternion(.7061378f, .03700707f, -.03700707f, .7061378f);
                    break;
                case "Warlord":
                    grip.localPosition = new Vector3(.1135f, -.07f, -.05f);
                    grip.localRotation = new Quaternion(.5875834f, -.041997164f, -.2391109f, .77188593f);
                    break;
                default: throw new InvalidDataException("Unknown weapon owner " + role);
            }
            var mesh = AssetDatabase.LoadAllAssetsAtPath(Input + role + "Weapon.fbx").OfType<Mesh>().Single();
            grip.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            grip.gameObject.AddComponent<MeshRenderer>().sharedMaterials = Enumerable.Repeat(surface, mesh.subMeshCount).ToArray();
        }
    }
}
