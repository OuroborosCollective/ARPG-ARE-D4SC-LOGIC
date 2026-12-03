#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed class ResourceLandPlayTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Zone = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
        private const string TestSlot = "ARE_QA_Ressourcenland_v1";
        private static readonly string[] SlotKeys = { TestSlot, TestSlot + "_backup" };
        [OneTimeSetUp]
        public void RequireProvisionedWildwood() => RequireWildwood();

        internal static void RequireWildwood()
        {
            bool scene = System.IO.File.Exists(Zone);
            bool layout = Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood") != null;
            if (!scene && !layout && !UnityEditor.AssetDatabase.IsValidFolder("Assets/PrivateArt/Ressourcenland/Mansion"))
                Assert.Ignore("The licensed Wildwood route is unavailable in this source-only checkout.");
            Assert.IsTrue(scene && layout, "Both private Wildwood inputs are required.");
            Assert.GreaterOrEqual(SceneUtility.GetBuildIndexByScenePath(Zone), 0, "Prepare the Ashen Crypt entry build scenes.");
        }

        private static object Read(ArenaRuntime drive, string field) => typeof(ArenaRuntime).GetField(field, Hidden).GetValue(drive);
        private static bool Queue(ArenaRuntime drive) => (bool)typeof(ArenaRuntime).GetMethod("QueueResourceLand", Hidden).Invoke(drive, null);

        internal static string WithoutRoute(string save)
        {
            string[] fields = save.Split('|');
            if (fields[0] != "AC22") return System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(save));
            return string.Join("|", new[] { fields[2] }.Concat(fields.Skip(4).Take(fields.Length - 5)
                .Where(field => !field.StartsWith("resource-land.v1=", System.StringComparison.Ordinal))));
        }

        private static string SavedRoute(ArenaRuntime runtime, string parked)
        {
            string onDisk = PlayerPrefs.GetString(TestSlot, "");
            Assert.AreEqual(runtime.Simulation.Progression.SaveString(), onDisk, "The selected primary must contain this accepted tick.");
            Assert.IsTrue(CharacterProgression.TryLoad(onDisk, out var restored));
            Assert.IsTrue(restored.TryGetSection("resource-land.v1", out var token), "An entered expedition must have its own section.");
            Assert.AreEqual(WithoutRoute(parked), WithoutRoute(onDisk), "Every unrelated section and the complete base must survive.");
            return token;
        }

        [Test]
        public void WildwoodFixedTicksReplayAndRejectTheBoundary()
        {
            var input = Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood");
            Assert.IsNotNull(input);
            var original = new ResourceLandExpedition(input.bytes);
            var replay = new ResourceLandExpedition(input.bytes);
            Assert.IsTrue(original.AtReturn);
            Assert.AreEqual(46500, original.Ymm);
            for (int tick = 0; tick < 40; tick++)
            {
                original.Step(10000, 0, 10000);
                replay.Step(10000, 0, 10000);
            }
            Assert.AreEqual(original.Xmm, replay.Xmm);
            Assert.AreEqual(original.Zmm, replay.Zmm);
            Assert.AreEqual(original.Ymm, replay.Ymm);
            Assert.Greater(original.Xmm, 6000);
            Assert.IsFalse(original.CanStand(0, original.Zmm));
            Assert.IsFalse(original.CanStand(650000, original.Zmm));
            byte[] changed = (byte[])input.bytes.Clone();
            changed[changed.Length - 1] ^= 1;
            Assert.Throws<System.IO.InvalidDataException>(() => new ResourceLandExpedition(changed));
        }

        // This verifies the gameplay round trip. Cold load time is measured independently below.
        [UnityTest, Timeout(420000)]
        public IEnumerator ExistingVillageLoadsWildwoodMovesHeroAndReturns()
        {
            var previous = SceneManager.GetActiveScene();
            var roots = previous.GetRootGameObjects().Where(root =>
                root.GetComponent<ArenaRuntime>() != null || root.GetComponentsInChildren<Camera>(true).Length != 0 ||
                root.GetComponentsInChildren<Light>(true).Length != 0 || root.GetComponentsInChildren<Renderer>(true).Length != 0).ToArray();
            var active = roots.Select(root => root.activeSelf).ToArray();
            var had = SlotKeys.Select(PlayerPrefs.HasKey).ToArray();
            var saved = SlotKeys.Select(key => PlayerPrefs.GetString(key, "")).ToArray();
            Scene village = default;
            try
            {
                foreach (var root in roots) root.SetActive(false);
                var fixture = CharacterProgression.CreateEntryProfile();
                Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(fixture, null));
                fixture.Social.EnableForge();
                Assert.IsTrue(new ArenaSimulation(9863, fixture).CompleteArrivalScene());
                PlayerPrefs.SetString(SlotKeys[0], fixture.SaveString());
                PlayerPrefs.DeleteKey(SlotKeys[1]);
                village = SceneManager.CreateScene("AshenEntry");
                SceneManager.SetActiveScene(village);
                var host = new GameObject("ARE Ressourcenland PlayMode");
                host.SetActive(false);
                var runtime = host.AddComponent<ArenaRuntime>();
#if UNITY_EDITOR
                typeof(ArenaRuntime).GetField("EditorTestSaveKey", Hidden).SetValue(runtime, TestSlot);
#endif
                host.SetActive(true);
                Assert.AreEqual(TestSlot, typeof(ArenaRuntime).GetProperty("CharacterSaveKey", Hidden).GetValue(runtime));
                yield return null;
                var game = (ArenaSimulation)Read(runtime, "_game");
                Assert.AreEqual(2, game.Progression.EntryAct);
                Assert.IsFalse(Queue(runtime), "The village route must be location gated.");
                Assert.IsTrue(game.CanStand(ResourceLandExpedition.EntranceXmm, ResourceLandExpedition.EntranceZmm));
                typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(game, ResourceLandExpedition.EntranceXmm);
                typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(game, ResourceLandExpedition.EntranceZmm);
                yield return null;
                var camera = (Camera)Read(runtime, "_camera");
                int originalMask = camera.cullingMask;
                CameraClearFlags originalClear = camera.clearFlags;
                Color originalBackground = camera.backgroundColor;
                bool originalFog = RenderSettings.fog;
                var post = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                bool originalPost = post != null && post.renderPostProcessing;
                Assert.AreNotEqual(0, originalMask);
                string parked = game.Progression.SaveString();
                Assert.IsFalse(game.Progression.TryGetSection("resource-land.v1", out _));
                var clock = System.Diagnostics.Stopwatch.StartNew();
                int loadingFrames = 0, expensiveFrames = 0;
                long lastFrameMs = 0, longestFrameMs = 0;
                Assert.IsTrue(Queue(runtime), "The same location-gated action the player uses opens Wildwood.");
                for (int i = 0; i < 600 && (Read(runtime, "_resourceLand") == null || (bool)Read(runtime, "_resourceBusy")); i++)
                {
                    if ((bool)Read(runtime, "_resourceBusy"))
                    {
                        loadingFrames++;
                        if (camera.cullingMask != 0 || camera.clearFlags != CameraClearFlags.SolidColor ||
                            RenderSettings.fog || (post != null && post.renderPostProcessing))
                            expensiveFrames++;
                    }
                    yield return null;
                    long elapsed = clock.ElapsedMilliseconds;
                    longestFrameMs = System.Math.Max(longestFrameMs, elapsed - lastFrameMs);
                    lastFrameMs = elapsed;
                }
                Assert.IsInstanceOf<ResourceLandExpedition>(Read(runtime, "_resourceLand"));
                clock.Stop();
                TestContext.WriteLine("ResourceLandLoadTimeMs=" + clock.ElapsedMilliseconds);
                TestContext.WriteLine($"LoadingFrames={loadingFrames} FullWorldFrames={expensiveFrames} LongestFrameMs={longestFrameMs}");
                Assert.AreEqual(originalMask, camera.cullingMask);
                Assert.AreEqual(originalClear, camera.clearFlags);
                Assert.AreEqual(originalBackground, camera.backgroundColor);
                var zone = SceneManager.GetSceneByPath(Zone);
                Assert.AreEqual(zone, SceneManager.GetActiveScene());
                var zoneRoots = zone.GetRootGameObjects();
                Assert.AreEqual(156, zoneRoots.Single(r => r.name == "Wildwood").GetComponentsInChildren<MeshCollider>().Length);
                var landmarks = zoneRoots.Single(r => r.name == "Bauwerke").transform;
                Assert.IsNotNull(landmarks.Find("DungeonForge_Stollenmund"));
                Assert.IsNotNull(landmarks.Find("Ravenhold_Raeuberposten"));
                Assert.IsNotNull(landmarks.Find("HauntedMansion_Seitenpfad"));
                Assert.AreEqual(4, landmarks.GetComponentsInChildren<MeshRenderer>().Length);
                var excursion = (ResourceLandExpedition)Read(runtime, "_resourceLand");
                var hero = (Transform)Read(runtime, "_hero");
                Vector3 before = hero.position;
                string atSpawn = SavedRoute(runtime, parked);
                Assert.That(atSpawn, Does.EndWith("|wildwood|4723|299880"));
                ulong tick = game.CurrentTick;
                float deadline = Time.realtimeSinceStartup + 8;
                var scripted = typeof(ArenaRuntime).GetField("_scriptedMove", Hidden);
                scripted.SetValue(runtime, (10000L, 0L));
                while (Time.realtimeSinceStartup < deadline && excursion.Xmm < 5600) yield return null;
                scripted.SetValue(runtime, null);
                // The route is written when the hero rests, not on every step; the picture settles with it.
                for (int i = 0; i < 120 && (bool)Read(runtime, "_resourceUnsaved"); i++) yield return null;
                Assert.IsFalse((bool)Read(runtime, "_resourceUnsaved"), "A resting hero's route is written to storage.");
                yield return new WaitForSeconds(.25f);
                Assert.Greater(excursion.Xmm, 5400);
                Assert.Greater(hero.position.x, before.x + .6f);
                Assert.AreEqual(1.05f + excursion.Ymm * .001f, hero.position.y, .003f);
                Assert.AreEqual(tick, game.CurrentTick, "Exploration leaves the ordinary story checkpoint parked.");
                string moved = SavedRoute(runtime, parked);
                Assert.AreNotEqual(atSpawn, moved);
                Assert.That(moved, Does.EndWith("|wildwood|" + excursion.Xmm + "|" + excursion.Zmm));
                string backupAfterMove = PlayerPrefs.GetString(SlotKeys[1], "");
                yield return new WaitForSeconds(.25f);
                Assert.AreEqual(moved, SavedRoute(runtime, parked));
                Assert.AreEqual(backupAfterMove, PlayerPrefs.GetString(SlotKeys[1], ""), "Idle ticks must not rotate the backup.");
                Assert.IsTrue(excursion.AtReturn);
                Assert.IsTrue(Queue(runtime));
                for (int i = 0; i < 600 && ((bool)Read(runtime, "_resourceBusy") || SceneManager.GetSceneByPath(Zone).isLoaded); i++)
                    yield return null;
                Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded);
                Assert.AreEqual(village, SceneManager.GetActiveScene());
                Assert.AreEqual(originalFog, RenderSettings.fog);
                Assert.AreEqual(originalPost, post != null && post.renderPostProcessing);
                Assert.AreSame(game, Read(runtime, "_game"));
                Assert.AreEqual(parked, PlayerPrefs.GetString(TestSlot, ""), "A canonical return restores the entire parked save.");
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(TestSlot), out var returned));
                Assert.IsFalse(returned.TryGetSection("resource-land.v1", out _));
                Assert.AreEqual(ResourceLandExpedition.EntranceXmm, game.PlayerXmm);
                Assert.Greater(loadingFrames, 0, "The player can see the transition.");
                Assert.Zero(expensiveFrames, "The village must stop rendering while the entrance streams.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                for (int i = 0; i < roots.Length; i++) if (roots[i] != null) roots[i].SetActive(active[i]);
                for (int i = 0; i < SlotKeys.Length; i++)
                    if (had[i]) PlayerPrefs.SetString(SlotKeys[i], saved[i]); else PlayerPrefs.DeleteKey(SlotKeys[i]);
                PlayerPrefs.Save();
                if (village.IsValid() && village.isLoaded) SceneManager.UnloadSceneAsync(village);
            }
        }
    }
}
#endif
