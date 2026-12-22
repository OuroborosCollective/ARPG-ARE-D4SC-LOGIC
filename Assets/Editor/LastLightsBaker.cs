using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AreArpg.Editor
{
    // Private authoring inputs and generated visuals stay in the local art overlay.
    public static class LastLightsBaker
    {
        const string Root = "Assets/PrivateArt/LastLights/";
        const string Adventurer = "Assets/PrivateArt/AshenAdventurer/Source/";
        const string Output = Root + "Baked/";
        const string Models = Root + "Resources/ARE/Visuals/";

        [MenuItem("ARE/Art/Rebuild mill journey characters")]
        public static void Bake()
        {
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(Models);
            AssetDatabase.Refresh();
            Actor("Elder", "LightsIlyan", "Body_Human", "Body Face Eyelashes Eyes EyeGlass Mouth",
                "Beard Eyebrows Outfit_Belt Outfit_Lower Outfit_Upper Outfit_Strap Outfit_Underwear Outfit_Prop1",
                new Color(.53f,.68f,.63f));
            Actor("Adventuress", "LightsMara", "Body_1", "Face Body Eyes EyeGlass Eyebrows Mouth Eyelashes",
                "Hairs Outfit_Belt Outfit_Pants Outfit_Skirt Outfit_Hands Outfit_Shoes Outfit_Top",
                new Color(.87f,.62f,.44f));
            Actor("Adventurer", "LightsDorn", "Body_1", "Body Face Eyes EyeGlass Eyebrows Eyelashes Mouth",
                "Hairs Outfit_Belt Outfit_Hands Outfit_Legs Outfit_Pant Outfit_Pouch Outfit_Shirt Outfit_Shoes Outfit_Shoulder_L Outfit_Shoulder_R",
                new Color(.45f,.55f,.71f));
            Actor("Hunter", "LightsHunter", "Body_2", "Body Face Eyes EyeGlass Eyebrows Eyelashes Mouth",
                "Armor_Shoulder_L Armor_Shoulder_R Outfit_Belt Outfit_Gloves1 Outfit_Gloves2 Outfit_Pants Outfit_Shoes",
                new Color(.43f,.55f,.36f));
        }

        [MenuItem("ARE/Art/Rebuild Fjord Huntress")]
        public static void BakeFjordHuntress()
        {
            // Operate on the exact separately staged Huntress sources, never on the deployed Hunter.
            string source = Root + "Source/Huntress.fbx";
            var model = AssetImporter.GetAtPath(source) as ModelImporter;
            if (model == null) throw new FileNotFoundException(source);
            model.animationType = ModelImporterAnimationType.Human;
            model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            model.importAnimation = false; // The vendor FBX carries a skeleton but no animation takes.
            model.importCameras = false;
            model.importLights = false;
            model.addCollider = false;
            model.optimizeGameObjects = false;
            model.SaveAndReimport();

            foreach (string key in new[] { "Body", "Face", "Outfit", "Eyes", "Mouth" })
            {
                string path = Root + "Source/T_Huntress_" + key + "_BaseMap.png";
                var texture = AssetImporter.GetAtPath(path) as TextureImporter;
                if (texture == null) throw new FileNotFoundException(path);
                int maxSize = key == "Eyes" || key == "Mouth" ? 512 : 1024;
                texture.maxTextureSize = maxSize;
                texture.sRGBTexture = true;
                var android = texture.GetPlatformTextureSettings("Android");
                if (android.overridden && android.maxTextureSize > maxSize)
                {
                    android.maxTextureSize = maxSize;
                    texture.SetPlatformTextureSettings(android);
                }
                texture.SaveAndReimport();
            }

            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(Models);
            AssetDatabase.Refresh();
            Actor("Huntress", "FjordHuntress", "Body_1", "Face Body Eyes EyeGlass Eyebrows Eyelashes Mouth",
                "Outfit_Belt Outfit_Gown Outfit_Shoes", new Color(.53f,.59f,.61f));
        }

        static T Need<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new FileNotFoundException(path);
            return asset;
        }

        static T Save<T>(T value, string name, string extension = ".asset") where T : Object
        {
            string path = Output + name + extension;
            value.name = name;
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!existing) { AssetDatabase.CreateAsset(value, path); return value; }
            EditorUtility.CopySerialized(value, existing);
            Object.DestroyImmediate(value);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }

        static void Actor(string model, string name, string body, string surfaces, string parts, Color cloth)
        {
            var path = model == "Adventurer" ? Adventurer + "Meshes/Adventurer.fbx" : Root + "Source/" + model + ".fbx";
            var go = Object.Instantiate(Need<GameObject>(path));
            try
            {
                go.name = name;
                var rig = go.GetComponent<Animator>();
                if (!rig || !rig.isHuman || !rig.avatar.isValid) throw new InvalidDataException(path);
                rig.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("ARE/Visuals/EntryMelee");
                if (!rig.runtimeAnimatorController) throw new InvalidDataException("EntryMelee");
                rig.applyRootMotion = false;
                var remaining = new HashSet<string>(parts.Split(' ')) { body };
                var materials = new Dictionary<string, Material>();
                Material Surface(string key)
                {
                    if (!materials.TryGetValue(key, out var mat))
                        materials[key] = mat = MakeSurface(model, key, cloth);
                    return mat;
                }
                foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!remaining.Remove(skin.name))
                    {
                        Object.DestroyImmediate(skin.gameObject);
                        continue;
                    }
                    if (skin.name == body)
                    {
                        skin.transform.SetAsFirstSibling();
                        skin.sharedMaterials = surfaces.Split(' ').Select(Surface).ToArray();
                    }
                    else
                    {
                        bool hair = skin.name == "Beard" || skin.name == "Hairs" || skin.name == "Eyebrows";
                        skin.sharedMaterial = Surface(hair ? "Hair" : "Outfit");
                    }
                    if (skin.sharedMesh.subMeshCount != skin.sharedMaterials.Length)
                        throw new InvalidDataException(name + "/" + skin.name);
                    if (skin.sharedMesh.blendShapeCount > 1)
                        skin.sharedMesh = Expressions(skin.sharedMesh, name + "_" + skin.name, model == "Adventurer");
                }
                if (model == "Adventuress") DressProvisioner(rig);
                if (remaining.Count > 0) throw new InvalidDataException(string.Join(", ", remaining));
                if (!PrefabUtility.SaveAsPrefabAsset(go, Models + name + ".prefab")) throw new IOException(name);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // A fitted linen bib, hip apron and flapped leather ration pocket. One skinned draw.
        static void DressProvisioner(Animator rig)
        {
            var bones = new[] { rig.GetBoneTransform(HumanBodyBones.Hips), rig.GetBoneTransform(HumanBodyBones.Spine),
                rig.GetBoneTransform(HumanBodyBones.Chest) };
            var points = new List<Vector3>();
            var weights = new List<BoneWeight>();
            var uvs = new List<Vector2>();
            var faces = new List<int>();
            const int segments = 14;
            void Panel(float x, float lateral, int swatch, params (float y, float width, float depth, float bow)[] rows)
            {
                for (int i = 0; i < rows.Length; i++)
                {
                    var r = rows[i];
                    for (int j = 0; j <= segments; j++)
                    {
                        float u = j / (float)segments, s = 2 * u - 1;
                        float z = r.depth - r.bow * s * s + lateral * s;
                        int k = points.Count;
                        points.Add(new Vector3(x + r.width * s, r.y, z));
                        uvs.Add(new Vector2((swatch + .02f + .96f * u) / 3f, .98f - .96f * i / (rows.Length - 1)));
                        int bone = r.y > 1.18f ? 1 : 0;
                        float f = bone == 1 ? Mathf.InverseLerp(1.18f,1.36f,r.y) : Mathf.InverseLerp(1.04f,1.18f,r.y);
                        weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 - f, boneIndex1 = bone + 1, weight1 = f });
                        if (i > 0 && j > 0)
                        {
                            int a = k - segments - 2;
                            faces.AddRange(new[] { a, k - 1, k, a, k, a + 1 });
                        }
                    }
                }
            }
            Panel(0,0,0, (1.42f,.107f,.158f,.012f),(1.36f,.147f,.22f,.054f),
                (1.295f,.156f,.226f,.065f),(1.21f,.151f,.18f,.055f),(1.10f,.171f,.158f,.067f),
                (1.02f,.173f,.17f,.064f),(.92f,.175f,.185f,.048f),(.78f,.193f,.211f,.06f),(.69f,.182f,.223f,.065f));
            foreach (float side in new[] { -1f, 1f })
                Panel(side*.088f,0,1,(1.505f,.02f,-.062f,0f),(1.51f,.02f,.08f,0f),(1.42f,.02f,.161f,0f),
                    (1.37f,.02f,.209f,0f));
            Panel(0,0,1,(1.083f,.174f,.17f,.083f),(1.026f,.178f,.177f,.085f));
            Panel(.138f,-.04f,1,(1.055f,.066f,.171f,.01f),(1.02f,.079f,.207f,.02f),
                (.905f,.077f,.229f,.029f),(.882f,.066f,.181f,.017f));
            Panel(.138f,-.04f,2,(1.068f,.067f,.182f,.009f),(1.02f,.077f,.216f,.017f),(.986f,.066f,.228f,.019f));
            var mesh = new Mesh { vertices = points.ToArray(), triangles = faces.ToArray(), uv = uvs.ToArray(),
                boneWeights = weights.ToArray(), bindposes = bones.Select(b => b.worldToLocalMatrix * rig.transform.localToWorldMatrix).ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var weave = new Texture2D(384,128,TextureFormat.RGBA32,true);
            var colors = new[] { new Color(.57f,.44f,.30f), new Color(.26f,.13f,.069f), new Color(.47f,.259f,.097f) };
            for (int y = 0; y < weave.height; y++)
            for (int x = 0; x < weave.width; x++)
            {
                float nap = .72f + .21f * Mathf.PerlinNoise(x*.065f, y*.065f) + .07f * ((x + y) % 2);
                bool stitch = (x%128 == 6 || x%128 == 121) && y%5 < 3 || y == 7 && x%5 < 3;
                weave.SetPixel(x,y,stitch ? new Color(.75f,.63f,.41f) : colors[x/128] * nap);
            }
            weave.Apply();
            var fabric = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            fabric.SetTexture("_BaseMap", Save(weave,"ProvisionerWeave"));
            fabric.SetFloat("_Cull",0);
            fabric.SetFloat("_Smoothness",.13f);
            var apron = new GameObject("Provisioner_Apron").AddComponent<SkinnedMeshRenderer>();
            apron.transform.SetParent(rig.transform,false);
            apron.sharedMesh = Save(mesh, "ProvisionerApron");
            apron.bones = bones;
            apron.rootBone = rig.transform;
            apron.sharedMaterial = Save(fabric,"ProvisionerCloth",".mat");
        }

        // Retain only the curves actually consumed by FaceLifePresentation, including the moving beard.
        static Mesh Expressions(Mesh source, string name, bool splitBeard)
        {
            var mesh = Object.Instantiate(source);
            mesh.ClearBlendShapes();
            var delta = new Vector3[source.vertexCount];
            void Map(string original, string target, float weight = 1f)
            {
                int i = source.GetBlendShapeIndex(original);
                if (i < 0) throw new InvalidDataException(name + " lacks " + original);
                int frame = source.GetBlendShapeFrameCount(i) - 1;
                source.GetBlendShapeFrameVertices(i, frame, delta, null, null);
                if (weight != 1f) for (int j = 0; j < delta.Length; j++) delta[j] *= weight;
                string key = "Expression_" + target;
                if (splitBeard && original == "jawOpen")
                {
                    var beard = new Vector3[delta.Length];
                    // This model's stubble is painted directly on the chin. Its separate
                    // brow cards sit above the eyes and must never follow the jaw.
                    var vertices = source.vertices;
                    foreach (int j in source.GetIndices(1))
                    {
                        if (vertices[j].y >= 1.59f || vertices[j].z < .055f) continue;
                        beard[j] += delta[j];
                        delta[j] = Vector3.zero;
                    }
                    if (!beard.Any(v => v.sqrMagnitude > 0)) throw new InvalidDataException("Rigid beard");
                    mesh.AddBlendShapeFrame(key + "_1", 100, beard, null, null);
                }
                mesh.AddBlendShapeFrame(key, 100, delta, null, null);
            }
            foreach (string side in new[] { "Left", "Right" })
            {
                string end = side == "Left" ? "_L" : "_R";
                Map("eyeBlink" + side, "Eyes_UpperClosed" + end);
                Map("mouthSmile" + side, "Mouth_Happy" + end);
                Map("mouthFrown" + side, "Mouth_Sad" + end);
                Map("browDown" + side, "Brow_Angry" + end);
                Map("browDown" + side, "Brows_Lowered" + end);
                Map("browInnerUp", "Brows_Sad" + end, .5f);
            }
            Map("jawOpen", "Mouth_Oh_L");
            Map("mouthFunnel", "Mouth_Oh_R", .45f);
            return Save(mesh, name);
        }

        // Mask sampling must also work on fresh imports with Read/Write disabled.
        // Decode the original PNGs in the editor without touching mobile importer settings.
        static Texture2D HairMask(string color)
        {
            void Decode(Texture2D target, string name)
            {
                var path = Root + "Source/T_" + name + ".png";
                if (!target.LoadImage(File.ReadAllBytes(path))) throw new InvalidDataException(path);
            }

            var opacity = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var strands = color == null ? null : new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Decode(opacity, strands ? "Hairs_Opacity" : "Eyelashes");
                if (strands) Decode(strands, "Hairs_" + color + "_BaseColor");
                var rgba = new Color32[512 * 512];
                for (int j = 0; j < rgba.Length; j++)
                {
                    float x = ((j % 512) + .5f) / 512f, y = ((j / 512) + .5f) / 512f;
                    Color c = strands ? strands.GetPixelBilinear(x, y) : Color.white;
                    c.a = opacity.GetPixelBilinear(x, y).r;
                    rgba[j] = c;
                }
                var texture = new Texture2D(512, 512, TextureFormat.RGBA32, true);
                texture.SetPixels32(rgba);
                texture.Apply();
                return texture;
            }
            finally
            {
                Object.DestroyImmediate(opacity);
                if (strands) Object.DestroyImmediate(strands);
            }
        }

        static Material MakeSurface(string model, string key, Color cloth)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            bool strands = key == "Hair", lashes = key == "Eyelashes", brow = key == "Eyebrows";
            bool glass = key == "EyeGlass";
            var tint = key == "Outfit" ? cloth : glass ? new Color(.83f,.89f,1f,.12f) : brow || lashes
                ? new Color(.15f,.12f,.09f) : new Color(.94f,.90f,.86f);
            string baseName = model == "Elder"
                ? "T_Elder_" + ((key == "Body" || key == "Face") ? "Human_" + key : key + "_Human")
                : "T_" + model + "_" + key;
            if (strands || lashes)
            {
                string color = model == "Elder" ? "Gray" : model == "Adventurer" ? "Black" : "Brown";
                mat.SetTexture("_BaseMap", Save(HairMask(strands ? color : null), model + "_" + key + "_Mask"));
            }
            else if (glass)
                mat.SetTexture("_BaseMap", Need<Texture2D>(Adventurer + "Textures/Eyes/T_EyeGlass_BaseMap.png"));
            else
            {
                string path = model == "Adventurer" && !brow
                    ? Adventurer + "Textures/" + (key == "Face" ? "Body" : key) + "/"
                    : Root + "Source/";
                mat.SetTexture("_BaseMap", Need<Texture2D>(path + (brow ? "T_EyebrowsBeard" : baseName + "_BaseMap") + ".png"));
            }
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", key == "Eyes" ? .54f : .16f);
            if (glass)
            {
                mat.SetFloat("_Surface", 1);
                mat.SetFloat("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType","Transparent");
                mat.renderQueue = 3000;
            }
            if (strands || lashes || brow)
            {
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_AlphaClip",1);
                mat.SetFloat("_Cutoff",.32f);
                mat.SetFloat("_Cull",0);
                mat.SetOverrideTag("RenderType","TransparentCutout");
                mat.renderQueue = 2450;
            }
            return Save(mat, model + "_" + key, ".mat");
        }
    }
}
