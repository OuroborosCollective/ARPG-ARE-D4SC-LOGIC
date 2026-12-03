#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed class HauntedMansionRouteTests
    {
        private const string Slot = "ARE_QA_HauntedMansion_v1";
        private const string Zone = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        // A reversible sequence over the pinned 620-mm lattice, including the detours around steep terrain.
        private const string WalkToMansion = "N161 E31 N16 E103 N38 E2 N2 E1 N63 E2 N2 E3 N1 E1 N9 E1 N1 E2 N2 E3 N5 E1 N1 E1 N7 E8 N2 E2 N68 E528 S1 E1 S7 E1 S3 E1 S1 E1 S4 E1 S1 E2 N2 E2 N5 E11 N5 E7 N5 E5 N1 E1 N2 E3 N2 E3 N1 E2 N7 E6 N1 W1 N1 W1 N1 W14 N1 W1 N1 W4 N7";
        private static readonly string[] Keys = { Slot, Slot + "_backup" };
        private Scene _previous, _village;
        private GameObject[] _roots;
        private bool[] _active, _had;
        private string[] _saved;
        private ArenaRuntime _runtime;
        private T Field<T>(string name) => (T)typeof(ArenaRuntime).GetField(name, Hidden).GetValue(_runtime);
        private bool Gate() => (bool)typeof(ArenaRuntime).GetMethod("QueueResourceLand", Hidden).Invoke(_runtime, null);
        private ResourceLandExpedition Land => Field<ResourceLandExpedition>("_resourceLand");

        /// <summary>
        /// The route is written when the hero rests, not on every step. Give the runtime its quiet frames: the
        /// route gets written, and the picture settles on the tick's position.
        /// </summary>
        private IEnumerator Rest()
        {
            for (int i = 0; i < 120 && Field<bool>("_resourceUnsaved"); i++) yield return null;
            Assert.IsFalse(Field<bool>("_resourceUnsaved"), "A resting hero's route is written to storage.");
            yield return new WaitForSeconds(.25f);
        }

        [OneTimeSetUp]
        public void RequireProvisionedMansion() => ResourceLandPlayTests.RequireWildwood();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _previous = SceneManager.GetActiveScene();
            _roots = _previous.GetRootGameObjects().Where(r => r.GetComponent<ArenaRuntime>() ||
                r.GetComponentInChildren<Camera>(true) || r.GetComponentInChildren<Renderer>(true) ||
                r.GetComponentInChildren<Light>(true)).ToArray();
            _active = _roots.Select(r => r.activeSelf).ToArray();
            _had = Keys.Select(PlayerPrefs.HasKey).ToArray();
            _saved = Keys.Select(k => PlayerPrefs.GetString(k, "")).ToArray();
            foreach (var r in _roots) r.SetActive(false);
            yield return null;
        }

        private void Boot()
        {
            _village = SceneManager.CreateScene("AshenEntry");
            SceneManager.SetActiveScene(_village);
            var host = new GameObject("QA Mansion route");
            host.SetActive(false);
            _runtime = host.AddComponent<ArenaRuntime>();
            typeof(ArenaRuntime).GetField("EditorTestSaveKey", Hidden).SetValue(_runtime, Slot);
            host.SetActive(true);
            Assert.AreEqual(Slot, typeof(ArenaRuntime).GetProperty("CharacterSaveKey", Hidden).GetValue(_runtime));
        }

        private IEnumerator ShutDown()
        {
            while (_runtime && Field<bool>("_resourceBusy")) yield return null;
            if (_runtime)
            {
                Scene zone = Field<Scene>("_resourceScene");
                Object.Destroy(_runtime.gameObject);
                yield return null;
                while (zone.IsValid() && zone.isLoaded) yield return null;
            }
            if (!_village.IsValid() || !_village.isLoaded) yield break;
            if (_previous.IsValid() && _previous.isLoaded) SceneManager.SetActiveScene(_previous);
            yield return SceneManager.UnloadSceneAsync(_village);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            try { yield return ShutDown(); }
            finally
            {
                for (int i = 0; i < _roots.Length; i++) if (_roots[i]) _roots[i].SetActive(_active[i]);
                for (int i = 0; i < Keys.Length; i++)
                    if (_had[i]) PlayerPrefs.SetString(Keys[i], _saved[i]); else PlayerPrefs.DeleteKey(Keys[i]);
                PlayerPrefs.Save();
            }
        }

        private static void AssertOnlyRouteDiffers(string parked, string primary, string stage)
        {
            string before = ResourceLandPlayTests.WithoutRoute(parked), after = ResourceLandPlayTests.WithoutRoute(primary);
            if (before != after)
            {
                string folder = Path.Combine(Application.temporaryCachePath, "AshenCryptMansion");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, stage + "-qa-before.save"), parked);
                File.WriteAllText(Path.Combine(folder, stage + "-qa-actual.save"), primary);
            }
            Assert.AreEqual(before, after, stage + " must preserve the whole parked checkpoint apart from the route.");
        }

        private IEnumerator WaitForZone()
        {
            for (int i = 0; i < 900 && (Land == null || Field<bool>("_resourceBusy")); i++) yield return null;
            Assert.IsNotNull(Land, "The active checkpoint must rehydrate during ordinary ArenaRuntime startup.");
            Assert.AreEqual(Zone, SceneManager.GetActiveScene().path);
        }

        private string Token()
        {
            string primary = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(primary, out var saved));
            Assert.AreEqual(_runtime.Simulation.Progression.SaveString(), primary);
            Assert.IsTrue(saved.TryGetSection("resource-land.v1", out var token));
            return token;
        }

        private void StepLand(long x, long z)
        {
            typeof(ArenaRuntime).GetMethod("StepResourceLand", Hidden).Invoke(_runtime, new object[] { x, z });
        }

        private IEnumerator WalkWildwood(bool reverse)
        {
            var steps = WalkToMansion.Split(' ');
            if (reverse) System.Array.Reverse(steps);
            var step = typeof(ArenaRuntime).GetMethod("StepResourceLand", Hidden);
            Assert.IsNotNull(step);
            foreach (string run in steps)
            {
                long dx = run[0] == 'E' ? 10000 : run[0] == 'W' ? -10000 : 0;
                long dz = run[0] == 'N' ? 10000 : run[0] == 'S' ? -10000 : 0;
                if (reverse) { dx = -dx; dz = -dz; }
                int ticks = int.Parse(run.Substring(1), System.Globalization.CultureInfo.InvariantCulture);
                for (int i = 0; i < ticks; i++)
                {
                    long x = Land.Xmm, z = Land.Zmm;
                    step.Invoke(_runtime, new object[] { dx, dz });
                    Assert.AreEqual(x + dx * 620 / 10000, Land.Xmm, run + " X");
                    Assert.AreEqual(z + dz * 620 / 10000, Land.Zmm, run + " Z");
                    if (i % 40 == 39) yield return null;
                }
            }
            yield return null;
        }

        private static Color32[] Photograph(Camera camera, string label)
        {
            var prior = camera.targetTexture;
            var oldActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(640, 400, 24);
            var pixels = new Texture2D(640, 400, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 640, 400), 0, 0); pixels.Apply();
                string folder = Path.Combine(Application.temporaryCachePath, "AshenCryptMansion");
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, label + ".jpg"), pixels.EncodeToJPG(90));
                TestContext.WriteLine("Camera image: " + Path.Combine(folder, label + ".jpg"));
                return pixels.GetPixels32();
            }
            finally
            {
                camera.targetTexture = prior; RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(target); Object.Destroy(pixels);
            }
        }

        private static void AssertBrickNormals(MeshRenderer renderer)
        {
            const string normalPath = "Assets/PrivateArt/Ressourcenland/Mansion/Texturen/T_Bricks01_N.png";
            string[] brickGuids = { "db67137c4d968550e943091fff08a166", "eb13223d274bfbfc5b91ba82025b5b69" };
            string MaterialGuid(Material material) => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(material));
            var bricks = renderer.sharedMaterials.Where(m => brickGuids.Contains(MaterialGuid(m))).ToArray();
            CollectionAssert.AreEquivalent(brickGuids, bricks.Select(MaterialGuid).ToArray());
            foreach (var brick in bricks)
            {
                var normal = brick.GetTexture("_BumpMap");
                Assert.IsNotNull(normal, brick.name + " must bind the acquired T_Bricks01_N source.");
                Assert.AreEqual(normalPath, AssetDatabase.GetAssetPath(normal));
                Assert.IsTrue(brick.IsKeywordEnabled("_NORMALMAP"));
                Assert.AreEqual(2048, normal.width); Assert.AreEqual(2048, normal.height);
            }
            Assert.AreSame(bricks[0].GetTexture("_BumpMap"), bricks[1].GetTexture("_BumpMap"));
            var importer = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            Assert.IsNotNull(importer);
            Assert.AreEqual(TextureImporterType.NormalMap, importer.textureType);
            Assert.IsFalse(importer.sRGBTexture);
            Assert.IsFalse(importer.convertToNormalmap);
            Assert.IsTrue(importer.flipGreenChannel, "The original Unreal tangent-space Y is converted exactly once on import.");
        }

        private static void AssertUsableTangents(Mesh mesh)
        {
            Assert.IsNotNull(mesh);
            Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent));
            var tangents = mesh.tangents;
            Assert.AreEqual(mesh.vertexCount, tangents.Length, "Every mesh vertex needs one tangent.");
            var referenced = Enumerable.Range(0, mesh.subMeshCount)
                .SelectMany(i => mesh.GetIndices(i)).Distinct().ToArray();
            int unusable = referenced.Count(i =>
                i < 0 || i >= tangents.Length ||
                new Vector3(tangents[i].x, tangents[i].y, tangents[i].z).sqrMagnitude <= 0.000001f);
            Assert.AreEqual(0, unusable,
                "The imported tangent channel exists but contains zero vectors; tangent-space normal maps cannot shade this mesh.");
        }

        [Test]
        public void BothBrickSlotsBindTheAcquiredNormalMap()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PrivateArt/Ressourcenland/Mansion/Mansion_Eingang.prefab");
            Assert.IsNotNull(prefab);
            AssertBrickNormals(prefab.GetComponent<MeshRenderer>());
            AssertUsableTangents(prefab.GetComponent<MeshFilter>().sharedMesh);
        }

        private static int CountChanged(Color32[] before, Color32[] after, int threshold)
        {
            Assert.AreEqual(before.Length, after.Length);
            int changed = 0;
            for (int i = 0; i < before.Length; i++)
                if (Mathf.Abs(before[i].r - after[i].r) + Mathf.Abs(before[i].g - after[i].g) +
                    Mathf.Abs(before[i].b - after[i].b) > threshold) changed++;
            return changed;
        }

        [UnityTest]
        public IEnumerator BrickNormalShaderAffectsLitQuad()
        {
            const string materialPath = "Assets/PrivateArt/Ressourcenland/Mansion/Materialien/MI_Bricks_External_Wall.mat";
            var source = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            Assert.IsNotNull(source);
            var originalNormal = source.GetTexture("_BumpMap");
            Assert.IsNotNull(originalNormal);
            TestContext.WriteLine("Pipeline: " +
                (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline
                    ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.GetType().FullName
                    : "built-in"));
            TestContext.WriteLine("Source shader=" + source.shader.name + " supported=" + source.shader.isSupported +
                " passes=" + source.passCount + " normalKeyword=" + source.IsKeywordEnabled("_NORMALMAP") +
                " keywords=" + string.Join(",", source.shaderKeywords));

            var oldSun = RenderSettings.sun;
            var oldAmbientMode = RenderSettings.ambientMode;
            var oldAmbientLight = RenderSettings.ambientLight;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var cameraObject = new GameObject("QA brick normal camera");
            var lightObject = new GameObject("QA brick normal sun");
            var material = new Material(source);
            var flat = new Texture2D(8, 8, TextureFormat.RGBA32, false, true);
            var strong = new Texture2D(8, 8, TextureFormat.RGBA32, false, true);
            try
            {
                quad.name = "QA brick normal quad";
                quad.transform.position = Vector3.zero;
                var quadRenderer = quad.GetComponent<MeshRenderer>();
                quadRenderer.sharedMaterial = material;

                var camera = cameraObject.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.08f, 0.08f, 0.08f, 1f);
                camera.orthographic = true;
                camera.orthographicSize = 0.65f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 20f;
                camera.transform.position = new Vector3(0f, 0f, -3f);
                camera.transform.rotation = Quaternion.identity;

                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 2f;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(25f, 35f, 0f);
                RenderSettings.sun = light;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.03f, 0.03f, 0.03f, 1f);

                var flatPixels = Enumerable.Repeat(new Color32(128, 128, 255, 255), 64).ToArray();
                var strongPixels = new Color32[64];
                for (int i = 0; i < strongPixels.Length; i++)
                    strongPixels[i] = ((i + i / 8) & 1) == 0
                        ? new Color32(255, 128, 255, 255)
                        : new Color32(0, 128, 255, 255);
                flat.SetPixels32(flatPixels); flat.Apply(false, false);
                strong.SetPixels32(strongPixels); strong.Apply(false, false);

                material.EnableKeyword("_NORMALMAP");
                material.SetFloat("_BumpScale", 1f);
                material.SetTexture("_BumpMap", flat);
                yield return null;
                var flatView = Photograph(camera, "shaderdiagnose-normal-flach");

                material.SetTexture("_BumpMap", strong);
                yield return null;
                var strongView = Photograph(camera, "shaderdiagnose-normal-extrem");

                material.SetTexture("_BumpMap", originalNormal);
                material.SetFloat("_BumpScale", 8f);
                yield return null;
                var importedView = Photograph(camera, "shaderdiagnose-normal-original");

                int syntheticChanged = CountChanged(flatView, strongView, 8);
                int importedChanged = CountChanged(flatView, importedView, 8);
                TestContext.WriteLine("Runtime normal keyword=" + material.IsKeywordEnabled("_NORMALMAP") +
                    " keywords=" + string.Join(",", material.shaderKeywords) +
                    " syntheticChanged=" + syntheticChanged + "/" + flatView.Length +
                    " importedChanged=" + importedChanged + "/" + flatView.Length);
                Assert.Greater(syntheticChanged, 40,
                    "URP/Lit must visibly evaluate an extreme tangent-space normal on the neutral quad.");
                Assert.Greater(importedChanged, 40,
                    "The acquired brick normal must visibly affect the neutral URP/Lit quad.");
            }
            finally
            {
                RenderSettings.sun = oldSun;
                RenderSettings.ambientMode = oldAmbientMode;
                RenderSettings.ambientLight = oldAmbientLight;
                Object.Destroy(quad);
                Object.Destroy(cameraObject);
                Object.Destroy(lightObject);
                Object.Destroy(material);
                Object.Destroy(flat);
                Object.Destroy(strong);
            }
        }

        private void CheckMansionView()
        {
            var zone = SceneManager.GetSceneByPath(Zone);
            var entrance = zone.GetRootGameObjects().Single(r => r.name == "Bauwerke").transform.Find("HauntedMansion_Seitenpfad/Mansion_Eingang");
            Assert.IsNotNull(entrance);
            var renderer = entrance.GetComponent<MeshRenderer>();
            var mesh = entrance.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual("355fbb6fdae278a49ae6383f71a08b08", AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(mesh)));
            Assert.AreEqual(1772, mesh.vertexCount);
            Assert.AreEqual(5, mesh.subMeshCount);
            Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal));
            Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent));
            AssertUsableTangents(mesh);
            Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0));
            Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1));
            Assert.IsTrue(renderer.enabled && renderer.bounds.size.sqrMagnitude > 1);
            Assert.AreEqual(5, renderer.sharedMaterials.Length);
            Assert.IsTrue(renderer.sharedMaterials.All(m => m && m.shader && m.shader.isSupported &&
                m.shader.name == "Universal Render Pipeline/Lit" && m.GetTexture("_BaseMap")));
            AssertBrickNormals(renderer);
            var colliders = entrance.GetComponents<MeshCollider>();
            Assert.AreEqual(9, colliders.Length);
            Assert.IsTrue(colliders.All(c => c.enabled && c.sharedMesh && c.convex && !c.isTrigger));
            var camera = Field<Camera>("_camera");
            var hero = Field<Transform>("_hero");
            Photograph(camera, "spielkamera");
            var oldPosition = camera.transform.position; var oldRotation = camera.transform.rotation;
            try
            {
                camera.transform.position = hero.position + Vector3.up;
                camera.transform.LookAt(renderer.bounds.center);
                var after = Photograph(camera, "vorplatz-augensicht");
                var original = renderer.sharedMaterials;
                var slotPixels = new int[original.Length];
                for (int slot = 0; slot < original.Length; slot++)
                {
                    var highlighted = (Material[])original.Clone();
                    try
                    {
                        highlighted[slot] = new Material(original[slot]);
                        highlighted[slot].SetTexture("_BaseMap", null);
                        highlighted[slot].SetColor("_BaseColor", Color.magenta);
                        highlighted[slot].SetColor("_Color", Color.magenta);
                        highlighted[slot].EnableKeyword("_EMISSION");
                        highlighted[slot].SetColor("_EmissionColor", Color.magenta * 8f);
                        renderer.sharedMaterials = highlighted;
                        var slotView = Photograph(camera, "vorplatz-materialslot-" + slot);
                        for (int i = 0; i < after.Length; i++)
                            if (Mathf.Abs(after[i].r - slotView[i].r) + Mathf.Abs(after[i].g - slotView[i].g) +
                                Mathf.Abs(after[i].b - slotView[i].b) > 24) slotPixels[slot]++;
                        TestContext.WriteLine("Material slot " + slot + " (" + original[slot].name + ") visible pixels: " +
                            slotPixels[slot] + " / " + after.Length);
                    }
                    finally
                    {
                        renderer.sharedMaterials = original;
                        if (highlighted[slot] != original[slot]) Object.Destroy(highlighted[slot]);
                    }
                }
                Assert.IsTrue(slotPixels.Any(p => p > 40), "At least one material slot must affect the visible entrance.");
                int visibleBrickPixels = 0;
                for (int i = 0; i < original.Length; i++)
                    if (original[i].name.StartsWith("MI_Bricks_External_", System.StringComparison.Ordinal))
                        visibleBrickPixels += slotPixels[i];
                TestContext.WriteLine("Visible brick-slot pixels: " + visibleBrickPixels);
                Assert.Greater(visibleBrickPixels, 40, "A brick material slot must be visible from the verified entrance view.");

                var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var light in lights)
                    TestContext.WriteLine("Runtime light " + light.name + ": type=" + light.type +
                        ", enabled=" + light.enabled + ", active=" + light.gameObject.activeInHierarchy +
                        ", intensity=" + light.intensity + ", forward=" + light.transform.forward +
                        ", cullingMask=" + light.cullingMask + ", renderingLayerMask=" + light.renderingLayerMask);
                TestContext.WriteLine("RenderSettings.sun=" + (RenderSettings.sun ? RenderSettings.sun.name : "<null>"));

                var comparison = (Material[])original.Clone();
                GameObject diagnosticSun = null;
                try
                {
                    for (int i = 0; i < original.Length; i++)
                    {
                        if (!original[i].name.StartsWith("MI_Bricks_External_", System.StringComparison.Ordinal)) continue;
                        comparison[i] = new Material(original[i]);
                        comparison[i].SetFloat("_BumpScale", 0f);
                    }
                    renderer.sharedMaterials = comparison;
                    var flatBrickNormals = Photograph(camera, "vorplatz-ziegelnormalen-staerke0");
                    int shaded = 0;
                    for (int i = 0; i < after.Length; i++)
                        if (Mathf.Abs(after[i].r - flatBrickNormals[i].r) + Mathf.Abs(after[i].g - flatBrickNormals[i].g) +
                            Mathf.Abs(after[i].b - flatBrickNormals[i].b) > 4) shaded++;
                    TestContext.WriteLine("Brick normal-map strength 1 versus 0 pixels: " + shaded + " / " + after.Length);

                    diagnosticSun = new GameObject("MOB-001 Diagnostic Sun");
                    var testLight = diagnosticSun.AddComponent<Light>();
                    testLight.type = LightType.Directional;
                    testLight.intensity = 2f;
                    testLight.color = Color.white;
                    testLight.shadows = LightShadows.None;
                    diagnosticSun.transform.rotation = Quaternion.Euler(38f, 142f, 0f);

                    var diagnosticFlat = Photograph(camera, "vorplatz-diagnosesonne-normalen0");
                    for (int i = 0; i < comparison.Length; i++)
                        if (comparison[i] != original[i]) comparison[i].SetFloat("_BumpScale", 8f);
                    renderer.sharedMaterials = comparison;
                    var diagnosticStrong = Photograph(camera, "vorplatz-diagnosesonne-normalen8");
                    int diagnosticShaded = 0;
                    for (int i = 0; i < diagnosticFlat.Length; i++)
                        if (Mathf.Abs(diagnosticStrong[i].r - diagnosticFlat[i].r) +
                            Mathf.Abs(diagnosticStrong[i].g - diagnosticFlat[i].g) +
                            Mathf.Abs(diagnosticStrong[i].b - diagnosticFlat[i].b) > 4) diagnosticShaded++;
                    TestContext.WriteLine("Diagnostic sun brick-normal strength 8 versus 0 pixels: " +
                        diagnosticShaded + " / " + after.Length);
                    Assert.Greater(shaded, 40, "The original brick normals must affect the visible entrance.");
                }
                finally
                {
                    renderer.sharedMaterials = original;
                    if (diagnosticSun)
                    {
                        diagnosticSun.SetActive(false);
                        Object.Destroy(diagnosticSun);
                    }
                    for (int i = 0; i < comparison.Length; i++) if (comparison[i] != original[i]) Object.Destroy(comparison[i]);
                }
                renderer.enabled = false;
                var before = Photograph(camera, "vorplatz-ohne-eingang");
                int changed = 0;
                for (int i = 0; i < after.Length; i++)
                    if (Mathf.Abs(after[i].r - before[i].r) + Mathf.Abs(after[i].g - before[i].g) +
                        Mathf.Abs(after[i].b - before[i].b) > 24) changed++;
                TestContext.WriteLine("Entrance-visible pixels: " + changed + " / " + after.Length);
                Assert.Greater(changed, 150);
            }
            finally
            {
                renderer.enabled = true;
                camera.transform.SetPositionAndRotation(oldPosition, oldRotation);
            }
        }

        [UnityTest, Timeout(840000)]
        public IEnumerator WalkToTheMansionRestartAtTheEntranceAndReturnToTheVillage()
        {
            var fixture = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(fixture, null));
            fixture.Social.EnableForge();
            Assert.IsTrue(new ArenaSimulation(9863, fixture).CompleteArrivalScene());
            PlayerPrefs.SetString(Slot, fixture.SaveString());
            PlayerPrefs.DeleteKey(Keys[1]);
            PlayerPrefs.Save();
            Boot();
            var game = _runtime.Simulation;
            // Keep south of the houses, then approach the waypost from the east road.
            game.SetMoveInput(10000, 0);
            for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
            game.SetMoveInput(0, 10000);
            for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
            game.SetMoveInput(0, 0);
            Assert.IsTrue(ResourceLandExpedition.CanDepart(game));
            string parked = game.Progression.SaveString();
            ulong parkedTick = game.CurrentTick;
            long villageX = game.PlayerXmm, villageZ = game.PlayerZmm;
            Assert.IsTrue(Gate());
            Assert.IsFalse(Gate(), "Repeated requests must be idempotent while entry is pending.");
            yield return WaitForZone();
            AssertOnlyRouteDiffers(parked, PlayerPrefs.GetString(Slot), "departure");
            Assert.AreSame(Land, game.ActiveResourceLand);
            var duplicate = new ResourceLandExpedition(Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood").bytes);
            Assert.IsFalse(duplicate.TryBind(game), "Only one expedition may own a running village.");
            yield return WalkWildwood(false);
            Assert.AreEqual(448023, Land.Xmm); Assert.AreEqual(549740, Land.Zmm);
            StepLand(-8553, -10000); StepLand(1701, 10000);
            Assert.AreEqual(447723, Land.Xmm); Assert.AreEqual(549880, Land.Zmm); Assert.AreEqual(64211, Land.Ymm);
            Assert.IsFalse(Land.CanStand(452968, 559225), "The Mansion building stays solid.");
            string walking = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(walking, out _));
            Assert.AreNotEqual(_runtime.Simulation.Progression.SaveString(), walking, "Steps alone do not write storage.");
            yield return Rest();
            Assert.IsTrue(Gate());
            Assert.IsFalse(Gate());
            for (int i = 0; i < 180 && !Token().Contains("|mansion|"); i++) yield return null;
            Assert.That(Token(), Does.EndWith("|mansion|447723|549880"));
            yield return null;
            CheckMansionView();
            for (int i = 0; i < 5; i++) StepLand(0, 10000);
            yield return Rest();
            Assert.That(Token(), Does.EndWith("|mansion|447723|552980"));
            Assert.IsFalse(Gate(), "Inside the forecourt the gate can only be used at its physical opening.");
            for (int i = 0; i < 3; i++) StepLand(0, 10000);
            Assert.AreEqual(554840, Land.Zmm);
            yield return Rest();
            string wallPrimary = PlayerPrefs.GetString(Slot), wallBackup = PlayerPrefs.GetString(Keys[1]);
            StepLand(0, 10000);
            Assert.AreEqual(554840, Land.Zmm, "The next full tick would cross the 6500-mm building blocker.");
            Assert.IsFalse(Field<bool>("_resourceUnsaved"), "A rejected movement cannot schedule a save.");
            yield return Rest();
            Assert.AreEqual(wallPrimary, PlayerPrefs.GetString(Slot));
            Assert.AreEqual(wallBackup, PlayerPrefs.GetString(Keys[1]), "A rejected movement cannot rotate the backup.");
            for (int i = 0; i < 3; i++) StepLand(0, -10000);
            yield return Rest();
            long x = Land.Xmm, y = Land.Ymm, z = Land.Zmm;
            var hero = Field<Transform>("_hero").position;
            string inside = PlayerPrefs.GetString(Slot);
            AssertOnlyRouteDiffers(parked, inside, "forecourt");
            Assert.IsTrue(CharacterProgression.TryLoad(inside, out var fromOtherWorld));
            Assert.IsFalse(duplicate.TryBind(new ArenaSimulation(777, fromOtherWorld)), "A different village seed cannot resume this route.");
            yield return ShutDown();
            Boot();
            Assert.AreNotSame(game, _runtime.Simulation);
            yield return WaitForZone();
            AssertOnlyRouteDiffers(parked, PlayerPrefs.GetString(Slot), "restart");
            Assert.AreEqual(inside, PlayerPrefs.GetString(Slot));
            Assert.AreEqual(parkedTick, _runtime.Simulation.CurrentTick, "Rebuilding the parked village must restore its 100-ms clock.");
            Assert.AreEqual(x, Land.Xmm); Assert.AreEqual(y, Land.Ymm); Assert.AreEqual(z, Land.Zmm);
            Assert.That(Vector3.Distance(hero, Field<Transform>("_hero").position), Is.LessThan(.004f));
            Assert.AreEqual(1, Enumerable.Range(0, SceneManager.sceneCount).Count(i => SceneManager.GetSceneAt(i).path == Zone));
            Assert.IsFalse(Gate());
            for (int i = 0; i < 5; i++) StepLand(0, -10000);
            Assert.AreEqual(447723, Land.Xmm); Assert.AreEqual(549880, Land.Zmm);
            yield return Rest();
            Assert.IsTrue(Gate());
            for (int i = 0; i < 180 && !Token().Contains("|wildwood|"); i++) yield return null;
            Assert.That(Token(), Does.EndWith("|wildwood|447723|549880"));
            StepLand(-1701, -10000); StepLand(8553, 10000);
            Assert.AreEqual(448023, Land.Xmm); Assert.AreEqual(549740, Land.Zmm);
            yield return WalkWildwood(true);
            Assert.IsTrue(Land.AtReturn); Assert.IsTrue(Gate()); Assert.IsFalse(Gate());
            for (int i = 0; i < 900 && Land != null; i++) yield return null;
            Assert.IsNull(Land); Assert.AreEqual(_village, SceneManager.GetActiveScene());
            Assert.AreEqual(villageX, _runtime.Simulation.PlayerXmm, "Return to the exact original walkable gate position.");
            Assert.AreEqual(villageZ, _runtime.Simulation.PlayerZmm);
            Assert.IsTrue(ResourceLandExpedition.CanDepart(_runtime.Simulation));
            AssertOnlyRouteDiffers(parked, PlayerPrefs.GetString(Slot), "return");
            Assert.AreEqual(parked, PlayerPrefs.GetString(Slot));
            yield return ShutDown();
            Boot(); yield return null;
            Assert.IsNull(Land); Assert.AreEqual(2, _runtime.Simulation.Progression.EntryAct);
            Assert.IsFalse(_runtime.Simulation.Progression.TryGetSection("resource-land.v1", out _));
            Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded);
            TestContext.WriteLine("Mansion entrance and exit: 1196 fixed ticks to the surveyed approach, five inside, fresh ArenaRuntime, all ticks reversed.");
        }
    }
}
#endif
