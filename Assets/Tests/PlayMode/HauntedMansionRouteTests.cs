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
    public sealed partial class HauntedMansionRouteTests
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

        [Test]
        public void MansionVestibuleUsesPurchasedModulesAndOriginalTextures()
        {
            const string prefabPath = "Assets/PrivateArt/Ressourcenland/Mansion/Mansion_Vorhalle.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, "The accepted entrance must continue into a real acquired vestibule.");
            var filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            Assert.AreEqual(4, filters.Length);
            Assert.AreEqual(4, renderers.Length);
            CollectionAssert.AreEquivalent(new[] {
                "SM_Wood_Internal_Floor01", "SM_Internal_Wall_wall01_L",
                "SM_Internal_Wall_wall01_R", "SM_Internal_Wall_DoorFrame01"
            }, filters.Select(x => x.gameObject.name).ToArray());
            Assert.AreEqual(4, prefab.GetComponentsInChildren<Collider>(true).Length,
                "Every structural module needs an independently read collision boundary.");
            foreach (var module in filters)
                Assert.IsTrue(module.GetComponentsInChildren<Collider>(true).Any(c => c.enabled && !c.isTrigger),
                    module.name + " needs its own solid collision boundary.");
            foreach (var renderer in renderers)
            {
                Assert.IsTrue(renderer.sharedMaterials.All(m => m && m.shader && !ShaderUtil.ShaderHasError(m.shader)));
                Assert.IsTrue(renderer.sharedMaterials.All(m => m.GetTexture("_BaseMap")), renderer.name);
            }
            var floor = filters.Single(x => x.gameObject.name == "SM_Wood_Internal_Floor01");
            AssertUsableTangents(floor.sharedMesh);
            CollectionAssert.AreEqual(new[] { "MI_Wood_InternalFloor", "MI_Inner_WoodFloor", "MI_Ceiling" },
                floor.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m.name).ToArray());
            Assert.AreEqual("T_InternWoodFloor_N.png", Path.GetFileName(AssetDatabase.GetAssetPath(
                floor.GetComponent<MeshRenderer>().sharedMaterials[1].GetTexture("_BumpMap"))));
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

        // A paired native readback shows that these purchased floor boards contribute pixels under the
        // current room lighting before testing the separate, historical terrain/wood intersection.
        private static void ProveRenderedMansionBoards(Camera camera, MeshRenderer boards, string label)
        {
            Assert.That(boards.enabled && boards.gameObject.activeInHierarchy && !boards.forceRenderingOff, Is.True);
            Assert.That(boards.sharedMaterial.GetTexture("_BaseMap"), Is.Not.Null);
            var normal = Photograph(camera, label + "-nachher");
            try
            {
                boards.forceRenderingOff = true;
                var hidden = Photograph(camera, label + "-ohne-originaldielen");
                int pixels = normal.Zip(hidden,(a,b)=>Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)>4).Count(v=>v);
                TestContext.WriteLine(label + " pixels from the actual lit wood: " + pixels);
                Assert.Greater(pixels,1024, "Visible pixels come from the purchased boards in " + label);
            }
            finally { boards.forceRenderingOff = false; }
        }

        private void CheckFirstRoomFloor(bool capture)
        {
            var zone = SceneManager.GetSceneByPath(Zone);
            var roots = zone.GetRootGameObjects();
            var tile = roots.SelectMany(r => r.GetComponentsInChildren<MeshCollider>())
                .Single(c => c.name == "Wildwood_9_11");
            var filter = tile.GetComponent<MeshFilter>();
            Assert.AreSame(filter.sharedMesh, tile.sharedMesh);
            var mansion = roots.Single(r => r.name == "Bauwerke").transform.Find("HauntedMansion_Seitenpfad");
            var floor = mansion.Find("Mansion_KorridorErstesZimmer/SM_Wood_Internal_Floor01_Zimmer01");
            var offset = roots.Single(r => r.name == "Bauwerke").transform.position;
            Physics.SyncTransforms();
            var point = new Vector3(offset.x + 459.873f, 85f, offset.z + 574.552f);
            var ray = new Ray(point, Vector3.down);
            Assert.IsFalse(tile.Raycast(ray, out _, 45f), "Wildwood terrain must not cover the room's acquired boards.");
            Assert.IsTrue(floor.GetComponent<BoxCollider>().Raycast(ray, out var contact, 45f));
            Assert.That(contact.point.y, Is.EqualTo(65.500f).Within(.005f));
            var material = floor.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.IsTrue(material && material.shader && material.shader.isSupported && material.GetTexture("_BaseMap"));
            if (!capture) return;

            var camera = Field<Camera>("_camera");
            Photograph(camera, "mansion-erstes-zimmer-spielkamera");
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            var installed = filter.sharedMesh;
            var tileRenderer = filter.GetComponent<MeshRenderer>();
            bool tileHidden = tileRenderer.forceRenderingOff;
            var original = AssetDatabase.LoadAssetAtPath<Mesh>(
                "Assets/PrivateArt/Ressourcenland/Gelaende/Wildwood_9_11.asset");
            Assert.IsNotNull(original);
            try
            {
                camera.transform.position = offset + new Vector3(458.9f, 68.1f, 573.4f);
                camera.transform.LookAt(contact.point);
                ProveRenderedMansionBoards(camera,floor.GetComponent<MeshRenderer>(),"mansion-erstes-zimmer");
                // Compare both terrain revisions under identical renderer settings, then restore the normal room mask.
                tileRenderer.forceRenderingOff = false;
                var cleared = Photograph(camera, "mansion-erstes-zimmer-gelaendeschnitt");
                filter.sharedMesh = original;
                var occluded = Photograph(camera, "mansion-erstes-zimmer-vorher");
                int changed = cleared.Zip(occluded, (a, b) =>
                    Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 24).Count(x => x);
                TestContext.WriteLine("First-room camera pixels changed by the terrain mesh: " + changed);
                Assert.Greater(changed, 1024, "A loaded first-room view must show the terrain correction.");
            }
            finally
            {
                filter.sharedMesh = installed;
                tileRenderer.forceRenderingOff = tileHidden;
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }

        private void CheckReadingPlace(bool capture)
        {
            var zone = SceneManager.GetSceneByPath(Zone);
            var buildings = zone.GetRootGameObjects().Single(r => r.name == "Bauwerke").transform;
            var room = buildings.Find("HauntedMansion_Seitenpfad/Mansion_WestbibliothekLesezimmer");
            var furniture = room.Find("Mansion_Leseplatz");
            Assert.IsTrue(furniture && furniture.gameObject.activeInHierarchy);
            const string prefab = "Assets/PrivateArt/Ressourcenland/Mansion/Mansion_Leseplatz.prefab";
            // SceneManager strips editor prefab provenance on runtime-loaded scenes.
            // Compare the actual mesh and material objects against the source asset.
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            Assert.IsNotNull(source);
            var expectedMeshes = source.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh).ToArray();
            Assert.AreEqual(7, expectedMeshes.Length);
            CollectionAssert.AreEquivalent(expectedMeshes,
                furniture.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh).ToArray());
            CollectionAssert.AreEquivalent(
                source.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).ToArray(),
                furniture.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).ToArray());
            Assert.IsNotNull(furniture.Find("Lesetisch"));
            Assert.IsNotNull(furniture.Find("Buecherregal/Regal_Band_04"));
            Assert.IsNotNull(furniture.Find("Offenes_Buch"));
            Assert.IsNotNull(furniture.Find("Buchstapel"));
            var meshes = furniture.GetComponentsInChildren<MeshRenderer>();
            Assert.AreEqual(7, meshes.Length);
            Assert.IsTrue(meshes.All(m => m.enabled && !m.forceRenderingOff && m.sharedMaterials.All(
                material => material && material.shader && material.shader.isSupported && material.GetTexture("_BaseMap"))));
            Assert.IsEmpty(furniture.GetComponentsInChildren<MonoBehaviour>(true));
            Assert.That(Vector2.Distance(new Vector2(furniture.position.x, furniture.position.z),
                new Vector2(Field<Transform>("_hero").position.x, Field<Transform>("_hero").position.z)), Is.GreaterThan(3.5f));
            var floor = room.Find("SM_Wood_Internal_Floor01_Westbibliothek");
            var ray = new Ray(furniture.position + Vector3.up, Vector3.down);
            Physics.SyncTransforms();
            Assert.IsTrue(floor.GetComponent<BoxCollider>().Raycast(ray, out var board, 2f));
            Assert.That(board.point.y, Is.EqualTo(furniture.position.y).Within(.01f));
            var candle = room.Find("Mansion_LeseplatzKerze");
            Assert.IsNotNull(candle);
            var light = candle.GetComponentsInChildren<Light>().Single();
            Assert.IsTrue(light.isActiveAndEnabled && light.type == LightType.Point);
            Assert.AreEqual(LightShadows.None, light.shadows);
            Assert.That(light.range, Is.InRange(1.7f, 1.8f));
            Assert.IsEmpty(candle.GetComponentsInChildren<Collider>());
            if (!capture) return;

            var camera = Field<Camera>("_camera");
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            try
            {
                camera.transform.position = floor.TransformPoint(new Vector3(3.35f, 2.1f, -1.65f));
                camera.transform.LookAt(furniture.position + Vector3.up * .83f);
                var present = Photograph(camera, "mansion-leseplatz-kerzenschein");
                light.enabled = false;
                var unlit = Photograph(camera, "mansion-leseplatz-kerzenschein-aus");
                light.enabled = true;
                int brightened = 0;
                for (int y = 145; y < 255; ++y)
                    for (int x = 220; x < 420; ++x)
                    {
                        int i = y * 640 + x;
                        var lit = present[i];
                        var dark = unlit[i];
                        if (lit.r + lit.g + lit.b - dark.r - dark.g - dark.b > 24) ++brightened;
                    }
                TestContext.WriteLine("Reading place pixels brightened by the candle: " + brightened);
                Assert.Greater(brightened, 1024, "The candle must light the book and desk in the game camera.");
                furniture.gameObject.SetActive(false);
                var empty = Photograph(camera, "mansion-leseplatz-live-ohne");
                int changed = present.Zip(empty, (a, b) =>
                    Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 24).Count(v => v);
                TestContext.WriteLine("Reading place visible pixels: " + changed);
                Assert.Greater(changed, 1024, "The reading place needs to be visible in the loaded game scene");
            }
            finally
            {
                light.enabled = true;
                furniture.gameObject.SetActive(true);
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }

        private void CheckClearedMansionFloor(string module, string floorName, float x, float z, string label)
        {
            var roots = SceneManager.GetSceneByPath(Zone).GetRootGameObjects();
            var buildings = roots.Single(r => r.name == "Bauwerke").transform;
            var floor = buildings.Find("HauntedMansion_Seitenpfad/" + module + "/" + floorName);
            Assert.IsNotNull(floor);
            var offset = buildings.position;
            Physics.SyncTransforms();
            var ray = new Ray(offset + new Vector3(x, 85f, z), Vector3.down);
            Assert.IsTrue(floor.GetComponent<BoxCollider>().Raycast(ray, out var contact, 45f));
            var wood = floor.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.IsTrue(wood && wood.shader && wood.shader.isSupported && wood.GetTexture("_BaseMap"));
            var chunks = roots.SelectMany(r => r.GetComponentsInChildren<MeshCollider>())
                .Where(c => c.name == "Wildwood_8_11" || c.name == "Wildwood_9_11")
                .OrderBy(c => c.name, System.StringComparer.Ordinal).ToArray();
            Assert.AreEqual(2, chunks.Length);
            var filters = chunks.Select(c => c.GetComponent<MeshFilter>()).ToArray();
            var meshes = filters.Select(f => f.sharedMesh).ToArray();
            var tileRenderers = filters.Select(f => f.GetComponent<MeshRenderer>()).ToArray();
            var hiddenTiles = tileRenderers.Select(r => r.forceRenderingOff).ToArray();
            for (int i = 0; i < chunks.Length; i++)
            {
                Assert.AreSame(meshes[i], chunks[i].sharedMesh);
                Assert.IsTrue(meshes[i].name.EndsWith("_MansionInterior", System.StringComparison.Ordinal));
                Assert.IsFalse(chunks[i].Raycast(ray, out var terrain, 45f) &&
                    terrain.point.y > contact.point.y + .02f, label + " original boards are exposed");
            }

            const string ground = "Assets/PrivateArt/Ressourcenland/Gelaende/";
            var originals = new[] { AssetDatabase.LoadAssetAtPath<Mesh>(ground + "Wildwood_8_11.asset"),
                AssetDatabase.LoadAssetAtPath<Mesh>(ground + "Wildwood_9_11_Mansion01.asset") };
            Assert.IsTrue(originals.All(m => m));
            var camera = Field<Camera>("_camera");
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            try
            {
                var box = floor.GetComponent<BoxCollider>();
                var center = floor.TransformPoint(box.center);
                camera.transform.position = Vector3.Lerp(contact.point,
                    new Vector3(center.x, contact.point.y, center.z), .65f) + Vector3.up * 2.8f;
                camera.transform.LookAt(contact.point);
                ProveRenderedMansionBoards(camera,floor.GetComponent<MeshRenderer>(),"mansion-innenboden-"+label);
                foreach (var renderer in tileRenderers) renderer.forceRenderingOff = false;
                var cleared = Photograph(camera, "mansion-innenboden-" + label + "-gelaendeschnitt");
                for (int i = 0; i < filters.Length; i++) filters[i].sharedMesh = originals[i];
                var before = Photograph(camera, "mansion-innenboden-" + label + "-vorher");
                int changed = cleared.Zip(before, (a, b) =>
                    Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 24).Count(v => v);
                TestContext.WriteLine(label + " terrain camera pixels changed: " + changed);
                Assert.Greater(changed, 1024, label + " original floor must be visible from inside the room");
            }
            finally
            {
                for (int i = 0; i < filters.Length; i++)
                {
                    filters[i].sharedMesh = meshes[i];
                    tileRenderers[i].forceRenderingOff = hiddenTiles[i];
                }
                camera.transform.SetPositionAndRotation(position, rotation);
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
                    // Since the Wildwood's Dauernacht (#239) the entrance is lit only by the moon, and the moon follows the
                    // simulation ticks: under the game's light the normal map moves a handful of pixels, more or fewer
                    // depending on where the moon stands when the photo is taken. The original normals (strength 1) are
                    // therefore proven under the fixed diagnostic sun; the game-light count above stays in the log.
                    renderer.sharedMaterials = original;
                    var diagnosticOriginal = Photograph(camera, "vorplatz-diagnosesonne-normalen1");
                    int originalUnderSun = 0;
                    for (int i = 0; i < diagnosticFlat.Length; i++)
                        if (Mathf.Abs(diagnosticOriginal[i].r - diagnosticFlat[i].r) +
                            Mathf.Abs(diagnosticOriginal[i].g - diagnosticFlat[i].g) +
                            Mathf.Abs(diagnosticOriginal[i].b - diagnosticFlat[i].b) > 4) originalUnderSun++;
                    TestContext.WriteLine("Diagnostic sun brick-normal strength 1 versus 0 pixels: " +
                        originalUnderSun + " / " + after.Length);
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
                    Assert.Greater(originalUnderSun, 40, "The original brick normals must shape the entrance under a fixed light.");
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

        [UnityTest, Timeout(1200000)]
        public IEnumerator PlaceMansionCandleOnceAndRestoreItAfterRestart()
        {
            var queue = typeof(ArenaRuntime).GetMethod("QueueMansionCandle", Hidden);
            Assert.IsNotNull(queue, "The Mansion candle needs the same input queue for keyboard and HUD.");
            bool Place() => (bool)queue.Invoke(_runtime, null);
            var fixture = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(fixture, null));
            fixture.Social.EnableForge();
            Assert.IsTrue(new ArenaSimulation(9863, fixture).CompleteArrivalScene());
            PlayerPrefs.SetString(Slot, fixture.SaveString());
            PlayerPrefs.DeleteKey(Keys[1]);
            PlayerPrefs.Save();
            Boot();
            var game = _runtime.Simulation;
            game.SetMoveInput(10000, 0);
            for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
            game.SetMoveInput(0, 10000);
            for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
            game.SetMoveInput(0, 0);
            Assert.IsFalse(Place());
            Assert.IsTrue(Gate());
            yield return WaitForZone();
            Assert.IsFalse(Place());

            ulong skyBefore = Land.SkyTicks;
            ulong phaseBefore = WorldSkyClock.CurrentPhaseTicks(game);
            ulong moonBefore = WorldSkyClock.CurrentLunarTicks(game);
            ulong villageBefore = game.CurrentTick;
            ulong forgeBefore = game.Progression.Social.Forge.ProcessedTicks;
            string savedBefore = PlayerPrefs.GetString(Slot);
            StepLand(0, 0);
            Assert.AreEqual(WorldSkyClock.LunarTicks(skyBefore + 1), Land.SkyTicks,
                "One live 100-ms Wildwood step advances the sky exactly once.");
            Assert.AreEqual(WorldSkyClock.PhaseTicks(phaseBefore + 1), WorldSkyClock.CurrentPhaseTicks(game));
            Assert.AreEqual(WorldSkyClock.LunarTicks(moonBefore + 1), WorldSkyClock.CurrentLunarTicks(game));
            Assert.AreEqual(villageBefore, game.CurrentTick, "The village clock stays parked.");
            Assert.AreEqual(forgeBefore, game.Progression.Social.Forge.ProcessedTicks);
            Assert.AreEqual(savedBefore, PlayerPrefs.GetString(Slot), "An idle sky step does not rotate saves.");

            // While another loaded scene owns the view, the Wildwood's sky cannot advance.
            var zone = SceneManager.GetActiveScene();
            ulong pausedSky = Land.SkyTicks;
            try
            {
                Assert.IsTrue(SceneManager.SetActiveScene(_village));
                StepLand(0, 0);
                Assert.AreEqual(pausedSky, Land.SkyTicks);
                Assert.AreEqual(savedBefore, PlayerPrefs.GetString(Slot));
            }
            finally
            {
                SceneManager.SetActiveScene(zone);
            }

            yield return WalkWildwood(false);
            StepLand(-8553, -10000); StepLand(1701, 10000);
            Assert.AreEqual(447723, Land.Xmm); Assert.AreEqual(549880, Land.Zmm);
            var keeper = Field<Transform>("_mansionLanternkeeper");
            Assert.IsTrue(keeper && keeper.gameObject.activeInHierarchy);
            var body = keeper.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.IsTrue(body && body.enabled && body.sharedMesh && body.sharedMaterial && body.sharedMaterial.shader.isSupported);
            Assert.IsEmpty(keeper.GetComponentsInChildren<Collider>(true));
            Assert.IsTrue(Place(), "The context action lets the player receive a candle at the approach.");
            Assert.IsFalse(Place(), "The handover can only be queued once.");
            Assert.IsFalse(game.Progression.MansionCandleReceived, "Handover waits for the fixed tick.");
            Assert.IsFalse(Gate(), "Entry cannot overtake the queued handover.");
            StepLand(0, 0);
            Assert.IsTrue(game.Progression.MansionCandleReceived);
            Assert.IsFalse(game.Progression.MansionCandlePlaced);
            Assert.IsFalse(Place(), "The candle can only be received once.");
            string received = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(received, out var inHand));
            Assert.IsTrue(inHand.TryGetSection("mansion-candle.v1", out var held));
            Assert.AreEqual("received", held);
            Assert.IsTrue(Gate());
            StepLand(0, 0);
            Assert.IsTrue(Land.InMansion);
            Assert.IsFalse(Place());
            for (int i = 0; i < 18; i++) StepLand(10000, 10000);
            for (int i = 0; i < 2; i++) StepLand(0, 10000);
            for (int i = 0; i < 6; i++) StepLand(2126, 9771);
            yield return Rest();
            Assert.AreEqual(456393, Land.Xmm); Assert.AreEqual(562634, Land.Zmm);
            var candle = Field<Transform>("_mansionCandle");
            Assert.IsTrue(candle);
            Assert.IsFalse(candle.gameObject.activeSelf);
            Assert.IsTrue(Place());
            Assert.IsFalse(Place(), "Input may be queued only once.");
            Assert.IsFalse(candle.gameObject.activeSelf, "Presentation follows the fixed tick.");
            StepLand(0, 0);
            Assert.IsTrue(candle.gameObject.activeInHierarchy);
            Assert.IsTrue(candle.GetComponentInChildren<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap"));
            Assert.IsTrue(candle.GetComponentInChildren<ParticleSystemRenderer>());
            Assert.IsFalse(Place());
            string placed = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(placed, out var saved));
            Assert.IsTrue(saved.TryGetSection("mansion-candle.v1", out var state));
            Assert.AreEqual("placed", state);
            yield return ShutDown();
            Boot();
            yield return WaitForZone();
            Assert.AreEqual(456393, Land.Xmm); Assert.AreEqual(562634, Land.Zmm);
            Assert.IsTrue(Field<Transform>("_mansionCandle").gameObject.activeInHierarchy);
            Assert.AreEqual(placed, PlayerPrefs.GetString(Slot));
            Assert.IsTrue(_runtime.Simulation.Progression.MansionCandleReceived);
            Assert.IsFalse(Place());

            var travelerAction = typeof(ArenaRuntime).GetMethod("QueueMansionTraveler", Hidden);
            Assert.IsNotNull(travelerAction);
            bool SpeakOrTake() => (bool)travelerAction.Invoke(_runtime, null);
            Assert.IsFalse(SpeakOrTake(), "The traveler cannot be reached from the vestibule.");
            for (int i = 0; i < 20; i++) StepLand(2126, 9771);
            yield return Rest();
            Assert.AreEqual(459013, Land.Xmm); Assert.AreEqual(574734, Land.Zmm);
            var traveler = Field<Transform>("_mansionTraveler");
            var bowl = Field<Transform>("_mansionBowl");
            Assert.IsTrue(traveler && traveler.gameObject.activeInHierarchy && traveler.GetComponentInChildren<Animator>().avatar);
            Assert.IsTrue(bowl && bowl.gameObject.activeInHierarchy && bowl.GetComponentInChildren<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap"));
            Assert.AreEqual("ELIN", bowl.GetComponentInChildren<TextMesh>().text);
            Assert.IsTrue(SpeakOrTake());
            Assert.IsFalse(SpeakOrTake(), "A repeated click must not skip the conversation.");
            Assert.IsFalse(_runtime.Simulation.Progression.MansionTravelerHeard);
            StepLand(0, 0);
            Assert.IsTrue(_runtime.Simulation.Progression.MansionTravelerHeard);
            Assert.IsFalse(_runtime.Simulation.Progression.MansionBowlTaken);
            Assert.IsTrue(bowl.gameObject.activeInHierarchy);
            var cam = Field<Camera>("_camera");
            var cameraPosition = cam.transform.position;
            var cameraRotation = cam.transform.rotation;
            try
            {
                cam.transform.position = traveler.position + new Vector3(-2.15f, 1.65f, -.80f);
                cam.transform.LookAt(Vector3.Lerp(traveler.position + Vector3.up, bowl.position, .48f));
                Photograph(cam, "mansion-reisender-schale-vorher");
                Assert.IsTrue(SpeakOrTake());
                Assert.IsTrue(bowl.gameObject.activeInHierarchy, "The bowl is projected after a fixed tick.");
                StepLand(0, 0);
                Assert.IsFalse(bowl.gameObject.activeSelf);
                Photograph(cam, "mansion-reisender-schale-nachher");
            }
            finally { cam.transform.SetPositionAndRotation(cameraPosition, cameraRotation); }
            Assert.IsFalse(SpeakOrTake());
            string taken = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(taken, out var quest));
            Assert.IsTrue(quest.MansionTravelerHeard && quest.MansionBowlTaken && quest.MansionCandlePlaced);
            yield return ShutDown();
            Boot();
            yield return WaitForZone();
            Assert.AreEqual(459013, Land.Xmm); Assert.AreEqual(574734, Land.Zmm);
            Assert.AreEqual(taken, PlayerPrefs.GetString(Slot));
            Assert.IsTrue(Field<Transform>("_mansionTraveler").gameObject.activeInHierarchy);
            Assert.IsFalse(Field<Transform>("_mansionBowl").gameObject.activeSelf);
            Assert.IsFalse(SpeakOrTake());

            var inspect = typeof(ArenaRuntime).GetMethod("QueueMansionGuestBook", Hidden);
            var showClue = typeof(ArenaRuntime).GetProperty("ShowMansionGuestBookClue", Hidden);
            Assert.IsNotNull(inspect);
            Assert.IsNotNull(showClue);
            bool InspectBook() => (bool)inspect.Invoke(_runtime, null);
            bool ShowsClue() => (bool)showClue.GetValue(_runtime);
            Assert.IsFalse(InspectBook());

            for (int i = 0; i < 24; i++) StepLand(2126, 9771);
            for (int i = 0; i < 8; i++) StepLand(9781, -2079);
            for (int i = 0; i < 8; i++) StepLand(2126, 9771);
            for (int i = 0; i < 26; i++) StepLand(-9781, 2079);
            for (int i = 0; i < 3; i++) StepLand(0, 10000);
            yield return Rest();
            Assert.AreEqual(452297, Land.Xmm);
            Assert.AreEqual(598258, Land.Zmm);
            Assert.AreEqual(-1, Land.ActiveEncounterIndex, "No guard follows the reader into the west library.");
            var book = Field<Transform>("_mansionGuestBook");
            Assert.IsTrue(book && book.gameObject.activeInHierarchy);
            var offsetField = typeof(ArenaRuntime).GetField("ResourceLandOffset", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(offsetField);
            var authoredBookPosition = book.position - (Vector3)offsetField.GetValue(null);
            Assert.That(authoredBookPosition.x * 1000f,
                Is.EqualTo(ResourceLandExpedition.MansionGuestBookXmm).Within(1f));
            Assert.That(authoredBookPosition.z * 1000f,
                Is.EqualTo(ResourceLandExpedition.MansionGuestBookZmm).Within(1f));
            Assert.IsTrue(book.GetComponentInChildren<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap"));
            Assert.IsFalse(ShowsClue());
            Assert.IsTrue(InspectBook());
            Assert.IsFalse(InspectBook());
            Assert.IsFalse(_runtime.Simulation.Progression.MansionGuestBookMatched);
            StepLand(0, 0);
            Assert.IsTrue(_runtime.Simulation.Progression.MansionGuestBookMatched && ShowsClue());
            Assert.IsFalse(InspectBook());
            string matched = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(matched, out var bookProgress) &&
                bookProgress.MansionGuestBookMatched && bookProgress.MansionBowlTaken);
            yield return ShutDown();
            Boot();
            yield return WaitForZone();
            Assert.AreEqual(452297, Land.Xmm);
            Assert.AreEqual(598258, Land.Zmm);
            Assert.AreEqual(matched, PlayerPrefs.GetString(Slot));
            Assert.IsTrue(ShowsClue());
            Assert.IsFalse(InspectBook());
        }

        [UnityTest, Timeout(1200000)]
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
            for (int i = 0; i < 5; i++) StepLand(0, -10000);
            Assert.AreEqual(447723, Land.Xmm); Assert.AreEqual(549880, Land.Zmm);
            yield return Rest();
            Assert.That(Land.UnderMansionRoof, Is.False);
            Assert.AreSame(Field<Material>("_worldSkyMaterial"), RenderSettings.skybox, "The forecourt lies under the open sky");
            int exteriorHiddenOutside = SceneManager.GetActiveScene().GetRootGameObjects().Single(r => r.name == "Wildwood")
                .GetComponentsInChildren<MeshRenderer>(true).Count(renderer => renderer.forceRenderingOff);
            Assert.IsTrue(Land.CanStand(456393, 562634),
                "The acquired vestibule needs one deterministic passage through the Mansion blocker.");
            for (int i = 0; i < 18; i++) StepLand(10000, 10000);
            for (int i = 0; i < 2; i++) StepLand(0, 10000);
            for (int i = 0; i < 6; i++) StepLand(2126, 9771);
            yield return Rest();
            Assert.AreEqual(456393, Land.Xmm); Assert.AreEqual(562634, Land.Zmm);
            Assert.That(Token(), Does.EndWith("|mansion|456393|562634"));
            Assert.That(Land.UnderMansionRoof, Is.True);
            Assert.IsNull(RenderSettings.skybox,"The actual Mansion entrance occludes the outdoor sky");
            Assert.AreSame(Field<Light>("_sun"), RenderSettings.sun, "Rooms keep their authored light, not the moon (owner 2026-12-05)");
            Assert.IsFalse(RenderSettings.fog, "The mansion hall has no outdoor fog");
            Assert.AreEqual(CameraClearFlags.SolidColor, Camera.main.clearFlags);
            var exterior = SceneManager.GetActiveScene().GetRootGameObjects().Single(r=>r.name=="Wildwood");
            Assert.That(exteriorHiddenOutside, Is.LessThan(exterior.GetComponentsInChildren<MeshRenderer>(true).Length));
            Assert.IsTrue(exterior.GetComponentsInChildren<MeshRenderer>(true).All(renderer=>renderer.forceRenderingOff),
                "Wildwood terrain and its distance geometry are suppressed behind the vestibule");
            CheckClearedMansionFloor("Mansion_Vorhalle", "SM_Wood_Internal_Floor01", 458.637f, 563.597f, "vorhalle");
            Assert.IsFalse(Gate(), "The vestibule is not a teleport boundary.");
            Assert.IsTrue(Land.CanStand(459013, 574734),
                "The acquired corridor must continue into the first walkable Mansion room.");
            for (int i = 0; i < 20; i++) StepLand(2126, 9771);
            yield return Rest();
            Assert.AreEqual(459013, Land.Xmm); Assert.AreEqual(574734, Land.Zmm);
            Assert.That(Token(), Does.EndWith("|mansion|459013|574734"));
            CheckFirstRoomFloor(true);
            Assert.IsFalse(Gate(), "The first room remains inside the Mansion route.");
            Assert.IsTrue(Land.CanStand(460323, 580784),
                "The acquired second room must continue the deterministic Mansion route.");
            for (int i = 0; i < 10; i++) StepLand(2126, 9771);
            Assert.AreEqual(460323, Land.Xmm); Assert.AreEqual(580784, Land.Zmm);
            Assert.IsTrue(Land.CanStand(463959, 580016),
                "The acquired side chamber must branch from the second room.");
            for (int i = 0; i < 6; i++) StepLand(9781, -2079);
            yield return Rest();
            Assert.AreEqual(463959, Land.Xmm); Assert.AreEqual(580016, Land.Zmm);
            Assert.That(Token(), Does.EndWith("|mansion|463959|580016"));
            Assert.IsFalse(Land.CanStand(470257, 578040),
                "The second-room side wall must remain solid outside the acquired chamber.");
            Assert.IsFalse(Gate(), "The side chamber remains inside the Mansion route.");
            for (int i = 0; i < 6; i++) StepLand(-9781, 2079);
            Assert.AreEqual(460323, Land.Xmm); Assert.AreEqual(580784, Land.Zmm);
            Assert.IsTrue(Land.CanStand(462157, 589254),
                "The acquired dining hall must continue north from the second room.");
            for (int i = 0; i < 14; i++) StepLand(2126, 9771);
            Assert.AreEqual(462157, Land.Xmm); Assert.AreEqual(589254, Land.Zmm);
            Assert.IsTrue(Land.CanStand(467005, 588230),
                "The acquired north gallery must remain walkable inside the dining hall.");
            for (int i = 0; i < 8; i++) StepLand(9781, -2079);
            yield return Rest();
            Assert.AreEqual(467005, Land.Xmm); Assert.AreEqual(588230, Land.Zmm);
            Assert.That(Token(), Does.EndWith("|mansion|467005|588230"));
            Assert.IsFalse(Land.CanStand(472459, 587078),
                "The north-gallery outer wall must remain solid.");
            Assert.IsFalse(Gate(), "The dining hall remains inside the Mansion route.");
            Assert.IsTrue(Land.CanStand(468053, 593070),
                "The purchased west-library doorway must continue north from the gallery.");
            for (int i = 0; i < 8; i++) StepLand(2126, 9771);
            Assert.AreEqual(468053, Land.Xmm); Assert.AreEqual(593070, Land.Zmm);
            Assert.IsTrue(Land.CanStand(459569, 594862),
                "The purchased reading room must branch west from the library doorway.");
            for (int i = 0; i < 14; i++) StepLand(-9781, 2079);
            yield return Rest();
            Assert.AreEqual(459569, Land.Xmm); Assert.AreEqual(594862, Land.Zmm);
            Assert.That(Token(), Does.EndWith("|mansion|459569|594862"));
            Assert.IsFalse(Land.CanStand(450671, 596516),
                "The reading-room outer wall must remain solid.");
            CheckClearedMansionFloor("Mansion_WestbibliothekLesezimmer",
                "SM_Wood_Internal_Floor01_Westbibliothek", 453.835f, 599.633f, "westbibliothek");
            CheckReadingPlace(true);
            Assert.IsFalse(Gate(), "The west library remains inside the Mansion route.");
            Assert.IsTrue(Land.CanStand(442208, 596631),
                "The acquired ancestor gallery and map room must continue west through the reading-room doorway.");
            for (int i = 0; i < 3; i++) StepLand(-2126, -9771);
            for (int i = 0; i < 28; i++) StepLand(-9781, 2079);
            yield return Rest();
            Assert.AreEqual(442208, Land.Xmm); Assert.AreEqual(596631, Land.Zmm);
            Assert.That(Token(), Does.EndWith("|mansion|442208|596631"));
            Assert.IsFalse(Land.CanStand(437040, 604525),
                "The map-room north outer wall must remain solid.");
            CheckClearedMansionFloor("Mansion_AhnengalerieKartenkammer",
                "SM_Wood_Internal_Floor01_Ahnengalerie", 437.07f, 599.044f, "ahnengalerie");
            Assert.IsFalse(Gate(), "The ancestor gallery remains inside the Mansion route.");
            Assert.IsTrue(Land.CanStand(430088, 599191),
                "The purchased west chapel and reliquary must continue through the map-room doorway.");
            for (int i = 0; i < 20; i++) StepLand(-9781, 2079);
            yield return Rest();
            Assert.AreEqual(430088, Land.Xmm); Assert.AreEqual(599191, Land.Zmm);
            Assert.That(Token(), Does.EndWith("|mansion|430088|599191"));
            Assert.IsFalse(Land.CanStand(423527, 600532),
                "The west-chapel outer wall must remain solid.");
            Assert.IsFalse(Gate(), "The west chapel remains inside the Mansion route.");
            Assert.IsTrue(Land.CanStand(420168, 599191),
                "The purchased sacristy and confessional must continue through the west-chapel doorway.");
            for (int i = 0; i < 16; i++) StepLand(-10000, 0);
            yield return Rest();
            Assert.AreEqual(420168, Land.Xmm); Assert.AreEqual(599191, Land.Zmm);
            Assert.That(Token(), Does.EndWith("|mansion|420168|599191"));
            Assert.IsFalse(Land.CanStand(415208, 599191),
                "The sacristy outer wall must remain solid.");
            Assert.IsFalse(Gate(), "The sacristy remains inside the Mansion route.");
            long x = Land.Xmm, y = Land.Ymm, z = Land.Zmm;
            var hero = Field<Transform>("_hero").position;
            string inside = PlayerPrefs.GetString(Slot);
            AssertOnlyRouteDiffers(parked, inside, "sacristy");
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
            for (int i = 0; i < 16; i++) StepLand(10000, 0);
            Assert.AreEqual(430088, Land.Xmm); Assert.AreEqual(599191, Land.Zmm);
            for (int i = 0; i < 20; i++) StepLand(9781, -2079);
            Assert.AreEqual(442208, Land.Xmm); Assert.AreEqual(596631, Land.Zmm);
            for (int i = 0; i < 28; i++) StepLand(9781, -2079);
            for (int i = 0; i < 3; i++) StepLand(2126, 9771);
            Assert.AreEqual(459569, Land.Xmm); Assert.AreEqual(594862, Land.Zmm);
            CheckReadingPlace(false);
            for (int i = 0; i < 14; i++) StepLand(9781, -2079);
            Assert.AreEqual(468053, Land.Xmm); Assert.AreEqual(593070, Land.Zmm);
            for (int i = 0; i < 8; i++) StepLand(-2126, -9771);
            Assert.AreEqual(467005, Land.Xmm); Assert.AreEqual(588230, Land.Zmm);
            for (int i = 0; i < 8; i++) StepLand(-9781, 2079);
            Assert.AreEqual(462157, Land.Xmm); Assert.AreEqual(589254, Land.Zmm);
            for (int i = 0; i < 14; i++) StepLand(-2126, -9771);
            Assert.AreEqual(460323, Land.Xmm); Assert.AreEqual(580784, Land.Zmm);
            for (int i = 0; i < 10; i++) StepLand(-2126, -9771);
            Assert.AreEqual(459013, Land.Xmm); Assert.AreEqual(574734, Land.Zmm);
            CheckFirstRoomFloor(false);
            for (int i = 0; i < 20; i++) StepLand(-2126, -9771);
            Assert.AreEqual(456393, Land.Xmm); Assert.AreEqual(562634, Land.Zmm);
            for (int i = 0; i < 6; i++) StepLand(-2126, -9771);
            for (int i = 0; i < 2; i++) StepLand(0, -10000);
            for (int i = 0; i < 18; i++) StepLand(-10000, -10000);
            Assert.AreEqual(447723, Land.Xmm); Assert.AreEqual(549880, Land.Zmm);
            yield return Rest();
            Assert.That(Land.UnderMansionRoof, Is.False);
            Assert.AreSame(Field<Material>("_worldSkyMaterial"), RenderSettings.skybox, "Leaving the vestibule brings the sky back");
            Assert.AreEqual(exteriorHiddenOutside, SceneManager.GetActiveScene().GetRootGameObjects().Single(r => r.name == "Wildwood")
                .GetComponentsInChildren<MeshRenderer>(true).Count(renderer => renderer.forceRenderingOff),
                "The Wildwood exterior is visible again at the approach");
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
            TestContext.WriteLine("Mansion entrance and exit: 1196 fixed ticks to the surveyed approach, the forecourt blocker, 179 fixed ticks through every mansion room to the sacristy, fresh ArenaRuntime, all ticks reversed.");
        }
    }
}
#endif
