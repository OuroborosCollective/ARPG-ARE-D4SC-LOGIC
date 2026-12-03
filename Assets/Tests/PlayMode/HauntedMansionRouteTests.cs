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
            if (_runtime) Object.Destroy(_runtime.gameObject);
            yield return null;
            for (int i = 0; i < 600 && SceneManager.GetSceneByPath(Zone).isLoaded; i++) yield return null;
            Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded);
            SceneManager.SetActiveScene(_previous);
            if (_village.IsValid() && _village.isLoaded) yield return SceneManager.UnloadSceneAsync(_village);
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
            var bricks = renderer.sharedMaterials.Where(m => brickGuids.Contains(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(m)))).ToArray();
            Assert.AreEqual(2, bricks.Length);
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

        [Test]
        public void BothBrickSlotsBindTheAcquiredNormalMap()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PrivateArt/Ressourcenland/Mansion/Mansion_Eingang.prefab");
            Assert.IsNotNull(prefab);
            AssertBrickNormals(prefab.GetComponent<MeshRenderer>());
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
                var comparison = (Material[])original.Clone();
                try
                {
                    for (int i = 0; i < original.Length; i++)
                    {
                        if (!original[i].name.StartsWith("MI_Bricks_External_", System.StringComparison.Ordinal)) continue;
                        comparison[i] = new Material(original[i]);
                        comparison[i].SetTexture("_BumpMap", null);
                        comparison[i].DisableKeyword("_NORMALMAP");
                    }
                    renderer.sharedMaterials = comparison;
                    var withoutBrickNormals = Photograph(camera, "vorplatz-ohne-ziegelnormalen");
                    int shaded = 0;
                    for (int i = 0; i < after.Length; i++)
                        if (Mathf.Abs(after[i].r - withoutBrickNormals[i].r) + Mathf.Abs(after[i].g - withoutBrickNormals[i].g) +
                            Mathf.Abs(after[i].b - withoutBrickNormals[i].b) > 4) shaded++;
                    TestContext.WriteLine("Brick normal-map shading pixels: " + shaded + " / " + after.Length);
                    Assert.Greater(shaded, 40, "The original brick normals must affect the visible entrance.");
                }
                finally
                {
                    renderer.sharedMaterials = original;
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
            Assert.IsTrue(Gate());
            Assert.IsFalse(Gate());
            for (int i = 0; i < 180 && !Token().Contains("|mansion|"); i++) yield return null;
            Assert.That(Token(), Does.EndWith("|mansion|447723|549880"));
            yield return null;
            CheckMansionView();
            for (int i = 0; i < 5; i++) StepLand(0, 10000);
            yield return null;
            Assert.That(Token(), Does.EndWith("|mansion|447723|552980"));
            Assert.IsFalse(Gate(), "Inside the forecourt the gate can only be used at its physical opening.");
            for (int i = 0; i < 3; i++) StepLand(0, 10000);
            Assert.AreEqual(554840, Land.Zmm);
            string wallPrimary = PlayerPrefs.GetString(Slot), wallBackup = PlayerPrefs.GetString(Keys[1]);
            StepLand(0, 10000);
            Assert.AreEqual(554840, Land.Zmm, "The next full tick would cross the 6500-mm building blocker.");
            Assert.AreEqual(wallPrimary, PlayerPrefs.GetString(Slot));
            Assert.AreEqual(wallBackup, PlayerPrefs.GetString(Keys[1]), "A rejected movement cannot rotate the backup.");
            for (int i = 0; i < 3; i++) StepLand(0, -10000);
            yield return null;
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
