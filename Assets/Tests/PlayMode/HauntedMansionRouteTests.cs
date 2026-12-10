#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.TestFixtures;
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
        // A reversible sequence over the pinned 620-mm lattice to the old approach (open forecourt since #280).
        private const string WalkToMansion = MansionRouteFixture.WalkToOldApproach;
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

        /// <summary>The fixed legs of MansionRouteFixture through StepResourceLand: every tick moves by the rules' first step of its
        /// direction (the Core test AuthoredPlayModeRoute replays the same legs), and the walk ends on the pinned point.</summary>
        private IEnumerator WalkLegs(int[][] legs, long endX, long endZ, string label)
        {
            int ticks = 0;
            foreach (var leg in legs)
            {
                long magnitude = FixedMath.IntegerSqrt((long)leg[0] * leg[0] + (long)leg[1] * leg[1]);
                long dx = leg[0] * ArenaSimulation.PlayerSpeedMmPerTick / magnitude, dz = leg[1] * ArenaSimulation.PlayerSpeedMmPerTick / magnitude;
                for (int i = 0; i < leg[2]; i++)
                {
                    long x = Land.Xmm, z = Land.Zmm;
                    StepLand(leg[0], leg[1]);
                    Assert.AreEqual(x + dx, Land.Xmm, label + " X");
                    Assert.AreEqual(z + dz, Land.Zmm, label + " Z");
                    if (++ticks % 40 == 0) yield return null;
                }
            }
            Assert.AreEqual(endX, Land.Xmm, label + " end X");
            Assert.AreEqual(endZ, Land.Zmm, label + " end Z");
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

        /// <summary>The hall of the new house (#280): the house's own boards lie under the candle's place at the floor's height
        /// (65.5 m, the rules' height there), and the reshaped Wildwood ground stays below them.</summary>
        // The tablet side rule (#280): from more than 6 m outside the walls the rooms are not drawn at all (their coarsest level alone
        // would add about 190 000 triangles on the forecourt path); nearer or inside they are drawn as usual.
        // expected: 1 far outside (> 6 m), 2 inside the walls, -1 near or inside (where the chase camera may stand just outside the
        // south wall behind the hero, as at the hall's candle place).
        private void CheckMansionSideRule(int expected, string label)
        {
            int detail = Field<int>("_mansionDetail");
            if (expected >= 0) Assert.AreEqual(expected, detail, label + ": the camera's side of the walls (1 far outside, 2 inside)");
            else Assert.AreNotEqual(1, detail, label + ": the camera is near or inside, not far outside");
            bool farOutside = detail == 1;
            var interior = Field<LODGroup[]>("_mansionInterior");
            Assert.Greater(interior.Length, 300, label + ": the rooms' level-of-detail groups are bound");
            // Every renderer of the rooms counts, also those outside any LOD group (the upper floor's flat ceiling, OG_Decke).
            var house = Field<Transform>("_mansionHouse");
            var rooms = interior.SelectMany(group => group.GetLODs().SelectMany(level => level.renderers)).Where(r => r)
                .Concat(new[] { "EG_Innen", "EG_Moebel", "OG" }.SelectMany(group => house.Find(group).GetComponentsInChildren<Renderer>(true))).Distinct().ToArray();
            Assert.IsTrue(rooms.Any(r => r.name == "OG_Decke"), label + ": the upper floor's ceiling belongs to the rooms");
            Assert.IsTrue(rooms.All(r => r.forceRenderingOff == farOutside),
                label + (farOutside ? ": the rooms are not drawn from far outside" : ": the rooms are drawn"));
        }

        private void CheckHallFloor(bool capture)
        {
            var roots = SceneManager.GetSceneByPath(Zone).GetRootGameObjects();
            var buildings = roots.Single(r => r.name == "Bauwerke").transform;
            var house = buildings.Find("HauntedMansion_Seitenpfad/Mansion_Hivemind");
            Assert.IsNotNull(house, "The new house stands on the Mansion route.");
            var offset = buildings.position;
            var point = offset + new Vector3(MansionRouteFixture.HallXmm * .001f, 0f, MansionRouteFixture.HallZmm * .001f);
            var boards = house.Find("Boeden").GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.gameObject.activeInHierarchy &&
                r.bounds.min.x <= point.x && r.bounds.max.x >= point.x && r.bounds.min.z <= point.z && r.bounds.max.z >= point.z).ToArray();
            // The upper storey's boards lie above the hall too (#280): only the ground floor's own boards carry the hero.
            var storey = boards.Where(b => Mathf.Abs(b.bounds.max.y - offset.y - 65.5f) < .3f).ToArray();
            Assert.IsNotEmpty(storey, "The hall's own boards lie under the candle's place, not only the upper floor above it.");
            // Floor tiles (top about 65.46) and loose planks lying on them (about 65.56) both count: the hero walks at 65.5 between them.
            float low = storey.Min(b => b.bounds.max.y) - offset.y, high = storey.Max(b => b.bounds.max.y) - offset.y;
            Assert.That(65.5f, Is.InRange(low - .035f, high + .035f), "The hall's boards carry the hero at the rules' 65.5 m.");
            Assert.IsTrue(boards.All(b => b.sharedMaterials.All(m => m && m.shader && m.shader.isSupported && m.GetTexture("_BaseMap"))));
            var tile = roots.SelectMany(r => r.GetComponentsInChildren<MeshCollider>()).Single(c => c.name == "Wildwood_9_11");
            Assert.AreSame(tile.GetComponent<MeshFilter>().sharedMesh, tile.sharedMesh);
            Assert.IsTrue(tile.sharedMesh.name.EndsWith("_Hivemind", System.StringComparison.Ordinal), "The ground under the house is reshaped.");
            Physics.SyncTransforms();
            var ray = new Ray(new Vector3(point.x, offset.y + 85f, point.z), Vector3.down);
            Assert.IsTrue(tile.Raycast(ray, out var ground, 45f));
            Assert.Less(ground.point.y - offset.y, 65.4f, "The Wildwood ground must not cover the hall's boards.");
            if (capture) Photograph(Field<Camera>("_camera"), "mansion-halle-spielkamera");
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
            // The new route (#280) stops at the guest book on the reading table, within its 1.5 m reach: beside the table, not in it.
            Assert.That(Vector2.Distance(new Vector2(furniture.position.x, furniture.position.z),
                new Vector2(Field<Transform>("_hero").position.x, Field<Transform>("_hero").position.z)), Is.GreaterThan(.8f));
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
                // The west wing's chunk keeps its interior cut; the chunk under the new house (#280) is reshaped from it.
                Assert.IsTrue(meshes[i].name.EndsWith(i == 0 ? "_MansionInterior" : "_Hivemind", System.StringComparison.Ordinal));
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

        /// <summary>The new entrance (#280): the house's south door frame from the Hivemind pack is the Mansion_Eingang anchor.</summary>
        private static void AssertHouseBrickNormals(MeshRenderer renderer)
        {
            var bricks = renderer.sharedMaterials.Where(m => m.name.StartsWith("M_Bricks_External_", System.StringComparison.Ordinal)).ToArray();
            CollectionAssert.AreEquivalent(new[] { "M_Bricks_External_Wall", "M_Bricks_External_BaseWall" }, bricks.Select(m => m.name).ToArray());
            var normal = bricks[0].GetTexture("_NormalMap");
            Assert.IsNotNull(normal, "The pack's brick normal map must be bound.");
            Assert.AreEqual("T_Bricks01_N", normal.name);
            Assert.AreSame(normal, bricks[1].GetTexture("_NormalMap"));
            Assert.IsTrue(bricks.All(m => m.GetFloat("_NormalStrength") > 0f));
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) as TextureImporter;
            Assert.IsNotNull(importer);
            Assert.AreEqual(TextureImporterType.NormalMap, importer.textureType);
            Assert.IsFalse(importer.sRGBTexture);
        }

        private void CheckMansionView()
        {
            var zone = SceneManager.GetSceneByPath(Zone);
            var entrance = zone.GetRootGameObjects().Single(r => r.name == "Bauwerke").transform.Find("HauntedMansion_Seitenpfad/Mansion_Eingang");
            Assert.IsNotNull(entrance);
            var renderer = entrance.GetComponent<MeshRenderer>();
            var mesh = entrance.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual("SM_ExternalWall_Baseflor_DoorFrame01_LOD0", mesh.name);
            Assert.AreEqual(1682, mesh.vertexCount);
            Assert.AreEqual(5, mesh.subMeshCount);
            Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal));
            Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent));
            AssertUsableTangents(mesh);
            Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0));
            Assert.IsTrue(renderer.enabled && renderer.bounds.size.sqrMagnitude > 1);
            Assert.AreEqual(5, renderer.sharedMaterials.Length);
            Assert.IsTrue(renderer.sharedMaterials.All(m => m && m.shader && m.shader.isSupported &&
                m.shader.name.StartsWith("Shader Graphs/S_", System.StringComparison.Ordinal) && m.GetTexture("_BaseMap") && m.GetTexture("_NormalMap")));
            AssertHouseBrickNormals(renderer);
            Assert.IsEmpty(entrance.GetComponentsInChildren<Collider>(true), "The rules decide the walk; the entrance is a picture.");
            var house = entrance.parent.Find("Mansion_Hivemind");
            Assert.IsNotNull(house);
            var frame = house.GetComponentsInChildren<Transform>(true).Single(t => t.name == "SM_ExternalWall_Baseflor_DoorFrame012");
            Assert.IsFalse(frame.gameObject.activeSelf, "The house's own south door frame gives way to the anchor.");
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
                    if (original[i].name.StartsWith("M_Bricks_External_", System.StringComparison.Ordinal))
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
                        if (!original[i].name.StartsWith("M_Bricks_External_", System.StringComparison.Ordinal)) continue;
                        comparison[i] = new Material(original[i]);
                        comparison[i].SetFloat("_NormalStrength", 0f);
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
                        if (comparison[i] != original[i]) comparison[i].SetFloat("_NormalStrength", 8f);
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
            yield return WalkLegs(MansionRouteFixture.OntoOldApproach, MansionRouteFixture.OldApproachXmm, MansionRouteFixture.OldApproachZmm, "old approach");
            CheckMansionSideRule(1, "old approach");
            // The new house (#280): over the forecourt onto the porch, two steps west to the lantern keeper beside the south door.
            yield return WalkLegs(MansionRouteFixture.Forecourt, MansionRouteFixture.PorchXmm, MansionRouteFixture.PorchZmm, "forecourt");
            yield return WalkLegs(MansionRouteFixture.Keeper, MansionRouteFixture.KeeperXmm, MansionRouteFixture.KeeperZmm, "keeper");
            var keeper = Field<Transform>("_mansionLanternkeeper");
            Assert.IsTrue(keeper && keeper.gameObject.activeInHierarchy);
            var body = keeper.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.IsTrue(body && body.enabled && body.sharedMesh && body.sharedMaterial && body.sharedMaterial.shader.isSupported);
            Assert.IsEmpty(keeper.GetComponentsInChildren<Collider>(true));
            Assert.IsTrue(Place(), "The context action lets the player receive a candle from the keeper on the porch.");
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
            Assert.IsFalse(Place(), "The porch is no place for the candle.");
            yield return WalkLegs(MansionRouteFixture.Hall, MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm, "hall");
            yield return Rest();
            CheckMansionSideRule(-1, "hall");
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
            Assert.That(Vector2.Distance(new Vector2(candle.position.x, candle.position.z), new Vector2(Field<Transform>("_hero").position.x,
                Field<Transform>("_hero").position.z)), Is.LessThan(1.2f), "The candle stands where the hero placed it in the hall.");
            Assert.IsFalse(Place());
            string placed = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(placed, out var saved));
            Assert.IsTrue(saved.TryGetSection("mansion-candle.v1", out var state));
            Assert.AreEqual("placed", state);
            yield return ShutDown();
            Boot();
            yield return WaitForZone();
            Assert.AreEqual(MansionRouteFixture.HallXmm, Land.Xmm); Assert.AreEqual(MansionRouteFixture.HallZmm, Land.Zmm);
            Assert.IsTrue(Field<Transform>("_mansionCandle").gameObject.activeInHierarchy);
            Assert.AreEqual(placed, PlayerPrefs.GetString(Slot));
            Assert.IsTrue(_runtime.Simulation.Progression.MansionCandleReceived);
            Assert.IsFalse(Place());

            var travelerAction = typeof(ArenaRuntime).GetMethod("QueueMansionTraveler", Hidden);
            Assert.IsNotNull(travelerAction);
            bool SpeakOrTake() => (bool)travelerAction.Invoke(_runtime, null);
            Assert.IsFalse(SpeakOrTake(), "The traveler cannot be reached from the hall.");
            yield return WalkLegs(MansionRouteFixture.Salon, MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm, "salon");
            yield return Rest();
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
            Assert.AreEqual(MansionRouteFixture.SalonXmm, Land.Xmm); Assert.AreEqual(MansionRouteFixture.SalonZmm, Land.Zmm);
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

            // Through the corridor, the kitchen, its west door and the annex into the west wing to the reading table.
            yield return WalkLegs(MansionRouteFixture.Book, MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm, "reading table");
            yield return Rest();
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
            Assert.AreEqual(MansionRouteFixture.BookXmm, Land.Xmm);
            Assert.AreEqual(MansionRouteFixture.BookZmm, Land.Zmm);
            Assert.AreEqual(matched, PlayerPrefs.GetString(Slot));
            Assert.IsTrue(ShowsClue());
            Assert.IsFalse(InspectBook());
        }

        /// <summary>Google Play pictures of 1.0.3 (owner 2026-12-10, two new pictures): the walkable manor at the end of the
        /// Wildwood path from the game camera, and the Moorhenker (the owner's Meshy Abyssal Warden) at his post.</summary>
        [UnityTest, Timeout(1200000), Category("PrivateArt")]
        public IEnumerator StoreScreenshotsOfTheManorAndTheMoorhenker()
        {
            string output = System.Environment.GetEnvironmentVariable("ASHEN_STORE_OUTPUT");
            if (string.IsNullOrEmpty(output)) Assert.Ignore("Set ASHEN_STORE_OUTPUT to capture the Google Play screenshots.");
            System.IO.Directory.CreateDirectory(output);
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
            Assert.IsTrue(Gate());
            yield return WaitForZone();
            yield return WalkWildwood(false);
            yield return Rest();
            var camera = Camera.main; Assert.IsNotNull(camera);
            camera.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            StoreShot(camera, System.IO.Path.Combine(output, "wildwood-herrenhaus-spiel.png"));
            var warden = GameObject.Find("Wildwood · Moorhenker");
            Assert.IsNotNull(warden, "The Moorhenker stands at his post");
            var rig = camera.GetComponent<ArenaCameraRig>(); bool rigOn = rig.enabled;
            var keptPosition = camera.transform.position; var keptRotation = camera.transform.rotation; float keptFov = camera.fieldOfView;
            try
            {
                rig.enabled = false;
                Vector3 focus = warden.transform.position + Vector3.up * 1.0f;
                camera.transform.position = focus + warden.transform.forward * 4.2f + warden.transform.right * 1.6f + Vector3.up * .8f;
                camera.transform.LookAt(focus); camera.fieldOfView = 48f;
                StoreShot(camera, System.IO.Path.Combine(output, "wildwood-moorhenker-spiel.png"));
            }
            finally { rig.enabled = rigOn; camera.fieldOfView = keptFov; camera.transform.SetPositionAndRotation(keptPosition, keptRotation); }
        }

        private static void StoreShot(Camera camera, string path)
        {
            const int width = 1920, height = 1080;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var old = RenderTexture.active; var previous = camera.targetTexture; Texture2D tex = null;
            try
            {
                camera.targetTexture = target; camera.aspect = (float)width / height; camera.Render(); RenderTexture.active = target;
                tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0); tex.Apply();
                System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally { camera.targetTexture = previous; camera.ResetAspect(); RenderTexture.active = old; RenderTexture.ReleaseTemporary(target); if (tex) Object.Destroy(tex); }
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
            Assert.AreEqual(MansionRouteFixture.WalkEndXmm, Land.Xmm); Assert.AreEqual(MansionRouteFixture.WalkEndZmm, Land.Zmm);
            yield return WalkLegs(MansionRouteFixture.OntoOldApproach, MansionRouteFixture.OldApproachXmm, MansionRouteFixture.OldApproachZmm, "old approach");
            Assert.AreEqual(64211, Land.Ymm, "The old approach is open forecourt on the Wildwood's own heights.");
            Assert.IsFalse(Land.CanStand(482957, 565631), "The new house stays solid outside the Mansion route.");
            Assert.IsTrue(Land.CanStand(452968, 559225), "The old house's ring is open ground since the new house (#280).");
            // Over the blended forecourt onto the porch, then two steps west to the lantern keeper beside the south door.
            yield return WalkLegs(MansionRouteFixture.Forecourt, MansionRouteFixture.PorchXmm, MansionRouteFixture.PorchZmm, "forecourt");
            Assert.AreEqual(MansionLayout.FloorMm, Land.Ymm, "The porch carries the hero at the floor's height.");
            Assert.IsTrue(Land.AtMansionApproach);
            yield return WalkLegs(MansionRouteFixture.Keeper, MansionRouteFixture.KeeperXmm, MansionRouteFixture.KeeperZmm, "keeper");
            // On the porch the facade stops the hero: two steps north toward it (steps alone write nothing until the hero rests),
            // the third is refused (no slide) and writes nothing either.
            StepLand(0, 10000); StepLand(0, 10000);
            string walking = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(walking, out _));
            Assert.AreNotEqual(_runtime.Simulation.Progression.SaveString(), walking, "Steps alone do not write storage.");
            yield return Rest();
            long wallX = Land.Xmm, wallZ = Land.Zmm;
            string wallPrimary = PlayerPrefs.GetString(Slot), wallBackup = PlayerPrefs.GetString(Keys[1]);
            StepLand(0, 10000);
            Assert.AreEqual(wallX, Land.Xmm); Assert.AreEqual(wallZ, Land.Zmm, "The next full tick would enter the facade.");
            Assert.IsFalse(Field<bool>("_resourceUnsaved"), "A rejected movement cannot schedule a save.");
            yield return Rest();
            Assert.AreEqual(wallPrimary, PlayerPrefs.GetString(Slot));
            Assert.AreEqual(wallBackup, PlayerPrefs.GetString(Keys[1]), "A rejected movement cannot rotate the backup.");
            StepLand(0, -10000); StepLand(0, -10000);
            Assert.AreEqual(MansionRouteFixture.KeeperXmm, Land.Xmm); Assert.AreEqual(MansionRouteFixture.KeeperZmm, Land.Zmm);
            yield return Rest();
            Assert.That(Land.UnderMansionRoof, Is.False);
            Assert.AreSame(Field<Material>("_worldSkyMaterial"), RenderSettings.skybox, "The porch lies under the open sky");
            int exteriorHiddenOutside = SceneManager.GetActiveScene().GetRootGameObjects().Single(r => r.name == "Wildwood")
                .GetComponentsInChildren<MeshRenderer>(true).Count(renderer => renderer.forceRenderingOff);
            Assert.IsTrue(Gate());
            Assert.IsFalse(Gate());
            for (int i = 0; i < 180 && !Token().Contains("|mansion|"); i++) yield return null;
            Assert.That(Token(), Does.EndWith("|mansion|" + MansionRouteFixture.KeeperXmm + "|" + MansionRouteFixture.KeeperZmm));
            yield return null;
            CheckMansionView();
            yield return WalkLegs(MansionRouteFixture.Hall, MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm, "hall");
            yield return Rest();
            Assert.That(Token(), Does.EndWith("|mansion|" + MansionRouteFixture.HallXmm + "|" + MansionRouteFixture.HallZmm));
            Assert.That(Land.UnderMansionRoof, Is.True);
            Assert.IsNull(RenderSettings.skybox, "The house occludes the outdoor sky");
            Assert.AreSame(Field<Light>("_sun"), RenderSettings.sun, "Rooms keep their authored light, not the moon (owner 2026-12-05)");
            Assert.IsFalse(RenderSettings.fog, "The mansion hall has no outdoor fog");
            Assert.AreEqual(CameraClearFlags.SolidColor, Camera.main.clearFlags);
            var exterior = SceneManager.GetActiveScene().GetRootGameObjects().Single(r => r.name == "Wildwood");
            Assert.That(exteriorHiddenOutside, Is.LessThan(exterior.GetComponentsInChildren<MeshRenderer>(true).Length));
            Assert.IsTrue(exterior.GetComponentsInChildren<MeshRenderer>(true).All(renderer => renderer.forceRenderingOff),
                "Wildwood terrain and its distance geometry are suppressed behind the hall");
            CheckHallFloor(true);
            Assert.IsFalse(Gate(), "The hall is not a teleport boundary.");
            yield return WalkLegs(MansionRouteFixture.SideDoor, MansionRouteFixture.SideDoorXmm, MansionRouteFixture.SideDoorZmm, "side chamber door");
            yield return Rest();
            Assert.That(Token(), Does.EndWith("|mansion|" + MansionRouteFixture.SideDoorXmm + "|" + MansionRouteFixture.SideDoorZmm));
            Assert.AreEqual(-1, Land.ActiveEncounterIndex, "The Hüter does not see the door of his chamber.");
            Assert.IsFalse(Land.CanStand(504123 + 5200, 564199), "The side chamber's east wall stays solid.");
            Assert.IsFalse(Gate(), "The corridor remains inside the Mansion route.");
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.SideDoor), MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm, "back to the hall");
            yield return WalkLegs(MansionRouteFixture.Salon, MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm, "salon");
            yield return Rest();
            Assert.That(Token(), Does.EndWith("|mansion|" + MansionRouteFixture.SalonXmm + "|" + MansionRouteFixture.SalonZmm));
            CheckMansionSideRule(2, "salon");
            Assert.IsFalse(Gate(), "The salon remains inside the Mansion route.");
            yield return WalkLegs(MansionRouteFixture.Book, MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm, "reading table");
            yield return Rest();
            Assert.That(Token(), Does.EndWith("|mansion|" + MansionRouteFixture.BookXmm + "|" + MansionRouteFixture.BookZmm));
            Assert.IsFalse(Land.CanStand(450671, 596516), "The reading-room outer wall must remain solid.");
            CheckClearedMansionFloor("Mansion_WestbibliothekLesezimmer",
                "SM_Wood_Internal_Floor01_Westbibliothek", 453.835f, 599.633f, "westbibliothek");
            CheckReadingPlace(true);
            Assert.IsFalse(Gate(), "The west library remains inside the Mansion route.");
            yield return WalkLegs(MansionRouteFixture.Gallery, MansionRouteFixture.GalleryXmm, MansionRouteFixture.GalleryZmm, "ancestor gallery");
            yield return Rest();
            Assert.That(Token(), Does.EndWith("|mansion|" + MansionRouteFixture.GalleryXmm + "|" + MansionRouteFixture.GalleryZmm));
            Assert.IsFalse(Land.CanStand(437040, 604525), "The map-room north outer wall must remain solid.");
            CheckClearedMansionFloor("Mansion_AhnengalerieKartenkammer",
                "SM_Wood_Internal_Floor01_Ahnengalerie", 437.07f, 599.044f, "ahnengalerie");
            Assert.IsFalse(Gate(), "The ancestor gallery remains inside the Mansion route.");
            yield return WalkLegs(MansionRouteFixture.Sacristy, MansionRouteFixture.SacristyXmm, MansionRouteFixture.SacristyZmm, "sacristy");
            yield return Rest();
            Assert.That(Token(), Does.EndWith("|mansion|" + MansionRouteFixture.SacristyXmm + "|" + MansionRouteFixture.SacristyZmm));
            Assert.IsFalse(Land.CanStand(415208, 599191), "The sacristy outer wall must remain solid.");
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
            // Every leg reversed, back to the keeper on the porch.
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Sacristy), MansionRouteFixture.GalleryXmm, MansionRouteFixture.GalleryZmm, "back to the gallery");
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Gallery), MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm, "back to the reading table");
            CheckReadingPlace(false);
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Book), MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm, "back to the salon");
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Salon), MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm, "back to the hall");
            CheckHallFloor(false);
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Hall), MansionRouteFixture.KeeperXmm, MansionRouteFixture.KeeperZmm, "back to the keeper");
            yield return Rest();
            Assert.That(Land.UnderMansionRoof, Is.False);
            Assert.AreSame(Field<Material>("_worldSkyMaterial"), RenderSettings.skybox, "Leaving the hall brings the sky back");
            Assert.AreEqual(exteriorHiddenOutside, SceneManager.GetActiveScene().GetRootGameObjects().Single(r => r.name == "Wildwood")
                .GetComponentsInChildren<MeshRenderer>(true).Count(renderer => renderer.forceRenderingOff),
                "The Wildwood exterior is visible again on the porch");
            Assert.IsTrue(Gate());
            for (int i = 0; i < 180 && !Token().Contains("|wildwood|"); i++) yield return null;
            Assert.That(Token(), Does.EndWith("|wildwood|" + MansionRouteFixture.KeeperXmm + "|" + MansionRouteFixture.KeeperZmm));
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Keeper), MansionRouteFixture.PorchXmm, MansionRouteFixture.PorchZmm, "back to the porch");
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Forecourt), MansionRouteFixture.OldApproachXmm, MansionRouteFixture.OldApproachZmm, "back over the forecourt");
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.OntoOldApproach), MansionRouteFixture.WalkEndXmm, MansionRouteFixture.WalkEndZmm, "off the old approach");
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
            TestContext.WriteLine("Mansion entrance and exit (#280): the fixed walk to the old approach, the forecourt onto the porch, every room of the new house and the west wing to the sacristy, a fresh ArenaRuntime, all legs reversed.");
        }
    }
}
#endif
