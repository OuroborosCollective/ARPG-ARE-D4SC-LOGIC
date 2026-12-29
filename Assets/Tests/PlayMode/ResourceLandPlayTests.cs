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
        private Scene _villageUnderTest;
        private Scene _preopenedUnderTest, _interruptedUnderTest;
        private ArenaRuntime _runtimeUnderTest;
        private System.Action _restoreVillageFixture;

        /// <summary>
        /// A run that fails in the middle can leave the Wildwood load or a scene behind. Wait for a pending load,
        /// then unload Wildwood and the test village and wait for both, so that later tests start clean.
        /// </summary>
        [UnityTearDown]
        public IEnumerator UnloadWhatTheRunLeftBehind()
        {
            while (_runtimeUnderTest != null && (bool)Read(_runtimeUnderTest, "_resourceBusy"))
                yield return null;
            Scene zone = _runtimeUnderTest != null ? (Scene)Read(_runtimeUnderTest, "_resourceScene") : default;
            foreach (Scene left in new[] { zone, _interruptedUnderTest, _preopenedUnderTest, _villageUnderTest })
            {
                if (!left.IsValid() || !left.isLoaded || SceneManager.sceneCount < 2) continue;
                AsyncOperation unload = SceneManager.UnloadSceneAsync(left);
                if (unload != null) yield return unload;
            }
            _runtimeUnderTest = null;
            _villageUnderTest = default;
            _preopenedUnderTest = _interruptedUnderTest = default;
            _restoreVillageFixture?.Invoke();
            _restoreVillageFixture = null;
        }
        [OneTimeSetUp]
        public void RequireProvisionedWildwood() => RequireWildwood();

        internal static void RequireWildwood()
        {
            bool scene = System.IO.File.Exists(Zone);
            bool layout = Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood") != null;
            if (!scene && !layout && !UnityEditor.AssetDatabase.IsValidFolder("Assets/PrivateArt/Ressourcenland/Mansion"))
                Assert.Ignore("The licensed Wildwood route is unavailable in this source-only checkout.");
            Assert.IsTrue(scene && layout, "Both private Wildwood inputs are required.");
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
            Assert.IsNotNull(Resources.Load<TextAsset>(WildwoodOutdoorIndex.Key), "Prepare the private outdoor cells.");
#else
            Assert.GreaterOrEqual(SceneUtility.GetBuildIndexByScenePath(Zone), 0, "Prepare the Ashen Crypt entry build scenes.");
#endif
        }

        private static object Read(ArenaRuntime drive, string field) => typeof(ArenaRuntime).GetField(field, Hidden).GetValue(drive);
        internal static GameObject[] ForestRoots(ArenaRuntime drive)
        {
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
            Assert.AreEqual(drive.gameObject.scene, SceneManager.GetActiveScene());
            var root = drive.transform.Find("Wildwood exterior");
            Assert.IsNotNull(root, "Missing baked content in the exterior scene.");
            return root.Cast<Transform>().Select(child => child.gameObject).ToArray();
#else
            var scene = SceneManager.GetSceneByPath(Zone);
            Assert.AreEqual(scene, SceneManager.GetActiveScene());
            return scene.GetRootGameObjects();
#endif
        }

        private static bool Queue(ArenaRuntime drive) => (bool)typeof(ArenaRuntime).GetMethod("QueueResourceLand", Hidden).Invoke(drive, null);

#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
        // The explicit sign action still starts the crossing, but the live
        // open-world connector advances only with movement. Don't advance
        // the Core directly or start the scene coroutine from a test.
        internal static IEnumerator CrossToWildwood(ArenaRuntime drive)
        {
            var game = drive.Simulation;
            var bridge = game.Progression.OpenWorldPilotTransit;
            Assert.IsTrue(bridge.HasValue && !bridge.Value.Returning, "Missing outbound bridge");
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            var anchor = bridge.Value;
            Assert.IsTrue(OpenWorldPilotBridge.AnchorMatches(game, anchor));
            Assert.AreEqual(0L, anchor.DistanceMm);
            Assert.IsFalse(Queue(drive), "A second request must not restart this bridge");
            Assert.IsFalse((bool)Read(drive, "_resourceBusy"), "Streaming starts at the other end");
            var camera = (Camera)Read(drive, "_camera");
            long last = 0;
            int moving = 0;
            drive.ScriptMove((10000, 0));
            try
            {
                for (int i = 0; i < 2400 && !(bool)Read(drive, "_resourceBusy"); i++)
                {
                    Assert.IsFalse((bool)Read(drive, "_storageFault"));
                    Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask != 0, "Bridge camera");
                    bridge = game.Progression.OpenWorldPilotTransit;
                    Assert.IsTrue(bridge.HasValue && !bridge.Value.Returning);
                    Assert.IsTrue(OpenWorldPilotBridge.AnchorMatches(game, bridge.Value));
                    Assert.AreEqual(anchor.ParkedTick, game.CurrentTick);
                    Assert.GreaterOrEqual(bridge.Value.DistanceMm, last);
                    if (bridge.Value.DistanceMm > last) moving++;
                    last = bridge.Value.DistanceMm;
                    yield return null;
                }
            }
            finally { if (drive != null) drive.ScriptMove(null); }
            bridge = game.Progression.OpenWorldPilotTransit;
            Assert.IsTrue(bridge.HasValue && !bridge.Value.Returning);
            Assert.AreEqual(anchor.LengthMm, bridge.Value.DistanceMm);
            Assert.Greater(moving, 1, "The walk must cross the actual bridge");
            Assert.IsTrue((bool)Read(drive, "_resourceBusy"));
            TestContext.WriteLine("Reached Wildwood streaming boundary after " + moving + " moving frames");
        }

        internal static IEnumerator CrossToVillage(ArenaRuntime drive)
        {
            var game = drive.Simulation;
            for (int i = 0; i < 900 && ((bool)Read(drive, "_resourceBusy") || game.ActiveResourceLand != null); i++)
                yield return null;
            var bridge = game.Progression.OpenWorldPilotTransit;
            Assert.IsTrue(bridge.HasValue && bridge.Value.Returning);
            var anchor = bridge.Value;
            Assert.AreEqual(anchor.LengthMm, anchor.DistanceMm);
            int moving = 0;
            long last = anchor.DistanceMm;
            drive.ScriptMove((-10000, 0));
            try
            {
                for (int i = 0; i < 2400 && game.Progression.OpenWorldPilotTransit.HasValue; i++)
                {
                    Assert.IsFalse((bool)Read(drive, "_storageFault"));
                    var here = game.Progression.OpenWorldPilotTransit.Value;
                    Assert.IsTrue(here.Returning && OpenWorldPilotBridge.AnchorMatches(game, here));
                    Assert.AreEqual(anchor.ParkedTick, game.CurrentTick);
                    Assert.LessOrEqual(here.DistanceMm, last);
                    if (here.DistanceMm < last) moving++;
                    last = here.DistanceMm;
                    yield return null;
                }
            }
            finally { if (drive != null) drive.ScriptMove(null); }
            Assert.Greater(moving, 1);
            Assert.IsFalse(game.Progression.OpenWorldPilotTransit.HasValue);
            Assert.AreEqual(anchor.AnchorXmm, game.PlayerXmm);
            Assert.AreEqual(anchor.AnchorZmm, game.PlayerZmm);
            Assert.AreEqual(anchor.ParkedTick, game.CurrentTick);
            Assert.IsFalse((bool)Read(drive, "_storageFault"));
        }

#endif

        internal static string WithoutRoute(string save)
        {
            string[] fields = save.Split('|');
            if (fields[0] != "AC22") return System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(save));
            return string.Join("|", new[] { fields[2] }.Concat(fields.Skip(4).Take(fields.Length - 5)
                .Where(field => !field.StartsWith("resource-land.v1=", System.StringComparison.Ordinal))));
        }

#if ASHEN_OPEN_WORLD_PALLISADE
        // At rest the selected slot is frozen. Only the live sky and the independently
        // predicted quiet patrol keep running. Check both complete records at their own ticks.
        private static string PilotPavingRoute(ArenaRuntime runtime, PilotMansionCheckpoint oracle,
            ResourceLandExpedition land, string stage, ulong recorded)
        {
            var progress = runtime.Simulation.Progression;
            Assert.IsFalse((bool)Read(runtime, "_storageFault"));
            Assert.IsTrue(progress.ResourceLandRoute.HasValue && !land.InMansion);
            Assert.AreEqual(recorded, progress.ResourceLandRoute.Value.SkyTicks, stage);
            Assert.GreaterOrEqual(land.SkyTicks, recorded, stage);
            string onDisk = PlayerPrefs.GetString(TestSlot, "");
            string current = progress.SaveString();
            oracle.At(stage + " primary", onDisk, recorded, recorded, false, land.Xmm, land.Zmm);
            oracle.At(stage + " live", current, land.SkyTicks, recorded, false, land.Xmm, land.Zmm);
            if (land.SkyTicks == recorded)
                Assert.AreEqual(current, onDisk, stage + " accepted tick");
            Assert.IsTrue(CharacterProgression.TryLoad(onDisk, out var saved));
            Assert.IsTrue(saved.TryGetSection("resource-land.v1", out var token));
            return token;
        }
#endif

        private static string SavedRoute(ArenaRuntime runtime, string parked)
        {
            string onDisk = PlayerPrefs.GetString(TestSlot, "");
            Assert.AreEqual(runtime.Simulation.Progression.SaveString(), onDisk, "The selected primary must contain this accepted tick.");
            Assert.IsTrue(CharacterProgression.TryLoad(onDisk, out var restored));
            Assert.IsTrue(restored.TryGetSection("resource-land.v1", out var token), "An entered expedition must have its own section.");
            Assert.AreEqual(WithoutRoute(parked), WithoutRoute(onDisk), "Every unrelated section and the complete base must survive.");
            return token;
        }

        // Independent test ray against the same drawn triangles: this temporary measurement
        // collider is never attached to the live Wildwood and never decides the Core's movement.
        private static float MeasuredPavingTop(MeshFilter paving,Vector3 position,float terrain)
        {
            if(paving==null||paving.sharedMesh==null)return terrain;
            var probe=new GameObject("QA_PavingMeasurement");
            try
            {
                probe.transform.SetPositionAndRotation(paving.transform.position,paving.transform.rotation);
                probe.transform.localScale=paving.transform.lossyScale;
                var collider=probe.AddComponent<MeshCollider>();collider.sharedMesh=paving.sharedMesh;
                Physics.SyncTransforms();
                // At the exact endpoint of the road, float cancellation at the +2048 m
                // scene offset can miss the triangle edge. Measure the actual adjacent
                // 2-mm surface, not an arbitrary more distant decoration.
                foreach(var offset in new[]{Vector2.zero,new Vector2(.002f,0),new Vector2(0,.002f),new Vector2(-.002f,0),new Vector2(0,-.002f)})
                    if(collider.Raycast(new Ray(new Vector3(position.x+offset.x,terrain+2f,position.z+offset.y),Vector3.down),out var hit,3f))
                        return Mathf.Max(hit.point.y,terrain);
                return terrain;
            }
            finally{Object.DestroyImmediate(probe);}
        }

        [Test]
        public void WildwoodEntryRoadCrossesHillOnAuthoredCentreline()
        {
            var input=Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood");
            var authored=Resources.Load<GameObject>("ARE/Visuals/WildwoodPilgerpfad");
            Assert.IsNotNull(input);
            if(authored==null){Assert.IsFalse(PassiveArtVisuals.Has("WildwoodPilgerpfad"));return;}
            var mesh=authored.GetComponentInChildren<MeshFilter>();
            Assert.IsNotNull(mesh);Assert.IsTrue(mesh.sharedMesh.isReadable);
            var vertices=mesh.sharedMesh.vertices;
            var layout=new ResourceLandExpedition(input.bytes);
            for(int i=1;i<24;i++)
            {
                Vector3 centre=mesh.transform.TransformPoint(vertices[i*3+1]);
                long x=Mathf.RoundToInt(centre.x*1000),z=Mathf.RoundToInt(centre.z*1000);
                Assert.IsTrue(layout.CanStand(x,z),"Authored road point "+i+" must be valid in the Core");
                for(int tick=0;tick<15;tick++)
                {
                    long dx=x-layout.Xmm,dz=z-layout.Zmm;
                    if(dx*dx+dz*dz<=350L*350)break;
                    long scale=System.Math.Max(1L,System.Math.Max(System.Math.Abs(dx),System.Math.Abs(dz)));
                    layout.Step(dx*10000/scale,dz*10000/scale,10000);
                }
                long ex=x-layout.Xmm,ez=z-layout.Zmm;
                Assert.LessOrEqual(ex*ex+ez*ez,550L*550,"The actual fixed-step hero must reach road centre "+i);
                var pos=new Vector3(layout.Xmm*.001f,layout.Ymm*.001f,layout.Zmm*.001f);
                float top=MeasuredPavingTop(mesh,pos,pos.y);
                Assert.That(top-pos.y,Is.InRange(.005f,.1801f),"Actual visible road covers the centreline and stays close to the deterministic terrain");
            }
            Assert.Greater(layout.Xmm-layout.ReturnXmm,14000,"The initial hill is crossed along the actual road, not one short move");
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

        /// <summary>
        /// Owner's update to Play 1.0.4 (2026-12-12): the 1.0.3 save had stopped inside the resource land; after the update the
        /// game started behind "SPIELSTAND-PRÜFUNG FEHLGESCHLAGEN", which cannot be closed, at the Wildwood sign. A saved
        /// expedition must resume after the app is closed and opened again: the new runtime streams Wildwood in, binds the same
        /// checkpoint and does not raise the storage fault.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator ASavedExpeditionResumesAfterTheAppIsOpenedAgain() => ReopenWithSavedExpedition(false);

        /// <summary>
        /// The owner's case after the update (2026-12-12): the device fault of #303 repeats while the saved expedition resumes.
        /// Play 1.0.4 kept the route and raised the storage fault, so every start ended behind the banner that cannot be closed.
        /// The village must stay playable instead: no storage fault, the hero home, the route forgotten on disk too, and the
        /// message names the exception.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator AResumedExpeditionThatCannotEnterLeavesTheVillagePlayable() => ReopenWithSavedExpedition(true);

#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
        [UnityTest, Timeout(600000)]
        public IEnumerator AResumedExpeditionThatCannotLoadResidentLandmarksLeavesTheVillagePlayable() =>
            ReopenWithSavedExpedition(true, true);
#endif

        private IEnumerator ReopenWithSavedExpedition(bool faultOnResume, bool beforeResidentLoad = false)
        {
            var previous = SceneManager.GetActiveScene();
            var roots = previous.GetRootGameObjects().Where(root =>
                root.GetComponent<ArenaRuntime>() != null || root.GetComponentsInChildren<Camera>(true).Length != 0 ||
                root.GetComponentsInChildren<Light>(true).Length != 0 || root.GetComponentsInChildren<Renderer>(true).Length != 0).ToArray();
            var active = roots.Select(root => root.activeSelf).ToArray();
            var had = SlotKeys.Select(PlayerPrefs.HasKey).ToArray();
            var saved = SlotKeys.Select(key => PlayerPrefs.GetString(key, "")).ToArray();
            try
            {
                foreach (var root in roots) root.SetActive(false);
                var fixture = CharacterProgression.CreateEntryProfile();
                Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(fixture, null));
                fixture.Social.EnableForge();
                Assert.IsTrue(new ArenaSimulation(9863, fixture).CompleteArrivalScene());
                PlayerPrefs.SetString(SlotKeys[0], fixture.SaveString());
                PlayerPrefs.DeleteKey(SlotKeys[1]);
                var village = SceneManager.CreateScene("AshenEntry");
                _villageUnderTest = village;
                SceneManager.SetActiveScene(village);

                ArenaRuntime Open(string name)
                {
                    var host = new GameObject(name);
                    host.SetActive(false);
                    var runtime = host.AddComponent<ArenaRuntime>();
                    _runtimeUnderTest = runtime;
                    typeof(ArenaRuntime).GetField("EditorTestSaveKey", Hidden).SetValue(runtime, TestSlot);
                    host.SetActive(true);
                    return runtime;
                }

                var first = Open("ARE Ressourcenland Resume QA (first run)");
                yield return null;
                var game = (ArenaSimulation)Read(first, "_game");
                typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(game, ResourceLandExpedition.EntranceXmm);
                typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(game, ResourceLandExpedition.EntranceZmm);
                for (int i = 0; i < 10; i++) yield return null;
                Assert.IsTrue(Queue(first));
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                yield return CrossToWildwood(first);
#endif
                for (int i = 0; i < 1500 && (Read(first, "_resourceLand") == null || (bool)Read(first, "_resourceBusy")); i++) yield return null;
                Assert.IsInstanceOf<ResourceLandExpedition>(Read(first, "_resourceLand"), "The first run enters Wildwood.");
                for (int i = 0; i < 10; i++) yield return null;
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(TestSlot, ""), out var stored));
                Assert.IsTrue(stored.ResourceLandRoute.HasValue, "The save holds the expedition.");

                // The app closes: the runtime goes away with its Wildwood scene.
                Object.DestroyImmediate(first.gameObject);
                for (int i = 0; i < 600 && SceneManager.GetSceneByPath(Zone).isLoaded; i++) yield return null;
                Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded);
                SceneManager.SetActiveScene(village);

                // The app opens again on the same save.
                var probe = typeof(ArenaRuntime).GetField(beforeResidentLoad ? "_resourceBeforeOutdoorLoadFaultForTests" : "_resourceEntryFaultForTests", BindingFlags.Static | BindingFlags.NonPublic);
                if (faultOnResume)
                {
                    probe.SetValue(null, (System.Action)(() => throw new System.InvalidOperationException("QA fault while resuming Wildwood")));
                    LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("QA fault while resuming Wildwood"));
                }
                var second = Open("ARE Ressourcenland Resume QA (second run)");
                bool fault = false, started = false;
                for (int i = 0; i < 1500; i++)
                {
                    fault = (bool)Read(second, "_storageFault");
                    bool busy = (bool)Read(second, "_resourceBusy");
                    started |= busy;
                    if (fault || (!faultOnResume && Read(second, "_resourceLand") != null && !busy) ||
                        (faultOnResume && started && !busy && !SceneManager.GetSceneByPath(Zone).isLoaded)) break;
                    yield return null;
                }
                Assert.IsFalse(fault, "No storage fault on resume; the game said: " + Read(second, "_message"));
                if (!faultOnResume)
                {
                    Assert.IsInstanceOf<ResourceLandExpedition>(Read(second, "_resourceLand"), "The saved expedition resumes in Wildwood; the game said: " + Read(second, "_message"));
                    Assert.IsTrue(ForestRoots(second).Any(o => o.name == "Wildwood"));
                    yield break;
                }
                var home = (ArenaSimulation)Read(second, "_game");
                Assert.IsTrue(started, "The saved expedition tried to resume.");
                Assert.IsFalse((bool)Read(second, "_resourceBusy"));
                Assert.IsNull(Read(second, "_resourceLand"), "The hero is back in the village.");
                Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded);
                Assert.IsNull(home.ActiveResourceLand);
                Assert.IsFalse(home.Progression.ResourceLandRoute.HasValue, "The broken expedition is forgotten.");
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(TestSlot, ""), out var after));
                Assert.IsFalse(after.ResourceLandRoute.HasValue, "The next start does not try the broken expedition again.");
                StringAssert.Contains("InvalidOperationException", (string)Read(second, "_message"), "The message names the fault.");
            }
            finally
            {
                typeof(ArenaRuntime).GetField("_resourceEntryFaultForTests", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, null);
                typeof(ArenaRuntime).GetField("_resourceBeforeOutdoorLoadFaultForTests", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, null);
                _restoreVillageFixture = () =>
                {
                    if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                    for (int i = 0; i < roots.Length; i++) if (roots[i] != null) roots[i].SetActive(active[i]);
                    for (int i = 0; i < SlotKeys.Length; i++)
                        if (had[i]) PlayerPrefs.SetString(SlotKeys[i], saved[i]); else PlayerPrefs.DeleteKey(SlotKeys[i]);
                    PlayerPrefs.Save();
                };
            }
        }

        [UnityTest, Timeout(420000)]
        public IEnumerator DestroyingTheRuntimeDuringEntryUnloadsOnlyItsWildwoodScene()
        {
            Scene previous = SceneManager.GetActiveScene();
            bool hadSave = PlayerPrefs.HasKey(TestSlot), hadBackup = PlayerPrefs.HasKey(SlotKeys[1]);
            string save = PlayerPrefs.GetString(TestSlot), backup = PlayerPrefs.GetString(SlotKeys[1]);
            bool interruptedLoadObserved = false;
            void ObserveLoad(Scene scene, LoadSceneMode mode)
            {
                if (mode != LoadSceneMode.Additive || scene.path != Zone) return;
                if (!_preopenedUnderTest.IsValid()) _preopenedUnderTest = scene;
                else
                {
                    _interruptedUnderTest = scene;
                    interruptedLoadObserved = true;
                }
            }

            try
            {
                SceneManager.sceneLoaded += ObserveLoad;
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                _preopenedUnderTest = SceneManager.CreateScene("Independent exterior content owner");
#else
                yield return SceneManager.LoadSceneAsync(Zone, LoadSceneMode.Additive);
#endif
                Assert.IsTrue(_preopenedUnderTest.isLoaded);
                foreach (GameObject root in _preopenedUnderTest.GetRootGameObjects()) root.SetActive(false);

                var fixture = CharacterProgression.CreateEntryProfile();
                Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(fixture, null));
                fixture.Social.EnableForge();
                Assert.IsTrue(new ArenaSimulation(9863, fixture).CompleteArrivalScene());
                PlayerPrefs.SetString(TestSlot, fixture.SaveString());
                PlayerPrefs.DeleteKey(SlotKeys[1]);
                _villageUnderTest = SceneManager.CreateScene("AshenEntry");
                SceneManager.SetActiveScene(_villageUnderTest);
                var host = new GameObject("ARE Wildwood Interrupted Entry QA");
                host.SetActive(false);
                var runtime = host.AddComponent<ArenaRuntime>();
                _runtimeUnderTest = runtime;
                typeof(ArenaRuntime).GetField("EditorTestSaveKey", Hidden).SetValue(runtime, TestSlot);
                host.SetActive(true);
                var game = runtime.Simulation;
                typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(game, ResourceLandExpedition.EntranceXmm);
                typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(game, ResourceLandExpedition.EntranceZmm);
                Assert.IsTrue(Queue(runtime));
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                yield return CrossToWildwood(runtime);
#endif
                typeof(ArenaRuntime).GetMethod("PollResourceLand", Hidden).Invoke(runtime, null);
                Assert.IsTrue((bool)Read(runtime, "_resourceBusy"));
                Assert.IsFalse(interruptedLoadObserved, "Destroy the owner before Unity completes the real additive load.");
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                var content = runtime.transform.Find("Wildwood exterior");
                Assert.IsNotNull(content);
                Assert.AreEqual(_villageUnderTest, content.gameObject.scene);
                Object.DestroyImmediate(host);
                yield return null;
                Assert.IsTrue(content == null);
                Assert.IsTrue(_villageUnderTest.isLoaded && _preopenedUnderTest.isLoaded);
                Assert.IsFalse(interruptedLoadObserved);
#else
                Object.DestroyImmediate(host);
                float deadline = Time.realtimeSinceStartup + 90f;
                while (!interruptedLoadObserved && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(interruptedLoadObserved, "Unity completed the canceled owner's additive load.");
                deadline = Time.realtimeSinceStartup + 15f;
                while (_interruptedUnderTest.isLoaded && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsFalse(_interruptedUnderTest.isLoaded, "The destroyed runtime's scene must be unloaded after completion.");
                Assert.IsTrue(_preopenedUnderTest.isLoaded, "A preopened copy belongs to its original owner.");
#endif
            }
            finally
            {
                SceneManager.sceneLoaded -= ObserveLoad;
                _restoreVillageFixture = () =>
                {
                    if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                    if (hadSave) PlayerPrefs.SetString(TestSlot, save); else PlayerPrefs.DeleteKey(TestSlot);
                    if (hadBackup) PlayerPrefs.SetString(SlotKeys[1], backup); else PlayerPrefs.DeleteKey(SlotKeys[1]);
                    PlayerPrefs.Save();
                };
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator WildwoodStorageReadbackFaultShowsOnlyTheFaultHud()
        {
            var previous=SceneManager.GetActiveScene();
            var roots=previous.GetRootGameObjects().Where(root=>root.GetComponent<ArenaRuntime>()!=null ||
                root.GetComponentsInChildren<Camera>(true).Length!=0 || root.GetComponentsInChildren<Light>(true).Length!=0 ||
                root.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            var active=roots.Select(root=>root.activeSelf).ToArray();
            var had=SlotKeys.Select(PlayerPrefs.HasKey).ToArray();
            var saved=SlotKeys.Select(key=>PlayerPrefs.GetString(key,"")).ToArray();
            try
            {
                foreach(var root in roots)root.SetActive(false);
                var fixture=CharacterProgression.CreateEntryProfile();
                Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage",Hidden).Invoke(fixture,null));
                fixture.Social.EnableForge();
                Assert.IsTrue(new ArenaSimulation(9863,fixture).CompleteArrivalScene());
                PlayerPrefs.SetString(TestSlot,fixture.SaveString());
                PlayerPrefs.DeleteKey(SlotKeys[1]);
                _villageUnderTest=SceneManager.CreateScene("AshenEntry");
                SceneManager.SetActiveScene(_villageUnderTest);
                var host=new GameObject("ARE Wildwood storage fault QA");
                host.SetActive(false);
                var runtime=host.AddComponent<ArenaRuntime>();
                _runtimeUnderTest=runtime;
                typeof(ArenaRuntime).GetField("EditorTestSaveKey",Hidden).SetValue(runtime,TestSlot);
                host.SetActive(true);
                yield return null;
                var game=runtime.Simulation;
                typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(game,ResourceLandExpedition.EntranceXmm);
                typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(game,ResourceLandExpedition.EntranceZmm);
                Assert.IsTrue(Queue(runtime));
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                yield return CrossToWildwood(runtime);
#endif
                for(int i=0;i<1500&&(Read(runtime,"_resourceLand")==null||(bool)Read(runtime,"_resourceBusy"));i++)yield return null;
                Assert.IsInstanceOf<ResourceLandExpedition>(Read(runtime,"_resourceLand"));
                var canvas=(Canvas)Read(runtime,"_resourceHudCanvas");
                Assert.IsTrue(canvas.isActiveAndEnabled);
                string valid=PlayerPrefs.GetString(TestSlot),backup=PlayerPrefs.GetString(SlotKeys[1],"");
                LogAssert.Expect(LogType.Error,"ARPG character save readback failed; no further overwrites allowed.");
                typeof(ArenaRuntime).GetMethod("WriteCharacterCheckpoint",Hidden).Invoke(runtime,new object[]{game.Progression,"invalid QA checkpoint"});
                Assert.IsTrue((bool)Read(runtime,"_storageFault"));
                Assert.AreEqual(valid,PlayerPrefs.GetString(TestSlot),"Failed write restores the valid primary");
                Assert.AreEqual(backup,PlayerPrefs.GetString(SlotKeys[1],""),"Failed write restores the backup");
                yield return null;
                Assert.IsFalse(canvas.isActiveAndEnabled,"The expedition HUD must not suggest playable input after a storage fault");
                Assert.IsTrue(((Canvas)Read(runtime,"_hudCanvas")).isActiveAndEnabled);
                Assert.IsTrue(((GameObject)Read(runtime,"_hudFault")).activeInHierarchy,"The actual failure panel remains visible");
                Assert.IsFalse(((GameObject)Read(runtime,"_hudGameplay")).activeInHierarchy,"Do not project parked village gameplay");
            }
            finally
            {
                _restoreVillageFixture=()=>
                {
                    if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
                    for(int i=0;i<roots.Length;i++)if(roots[i]!=null)roots[i].SetActive(active[i]);
                    for(int i=0;i<SlotKeys.Length;i++)
                        if(had[i])PlayerPrefs.SetString(SlotKeys[i],saved[i]);else PlayerPrefs.DeleteKey(SlotKeys[i]);
                    PlayerPrefs.Save();
                };
            }
        }

        // This verifies the gameplay round trip. Cold load time is measured independently below.
        /// <summary>
        /// Owner's TikTok stream of Play 1.0.3 (#303, second video 4:27–5:09): after "Der Weg nach Wildwood öffnet sich …" the
        /// hero stayed in the village without HUD behind the banner "Rückkehr nach Aschengrenze …" until the app was closed. The
        /// expedition was already set, the hero never moved: an exception between the loaded Wildwood and the hero's first frame
        /// there ended the entry coroutine with _resourceBusy still set. Any such fault must give the village back: banner gone,
        /// HUD and camera as before, Wildwood unloaded, the fresh route forgotten, saving allowed, and the way still open.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator AFaultWhileEnteringWildwoodGivesTheVillageBack()
        {
            var previous = SceneManager.GetActiveScene();
            var roots = previous.GetRootGameObjects().Where(root =>
                root.GetComponent<ArenaRuntime>() != null || root.GetComponentsInChildren<Camera>(true).Length != 0 ||
                root.GetComponentsInChildren<Light>(true).Length != 0 || root.GetComponentsInChildren<Renderer>(true).Length != 0).ToArray();
            var active = roots.Select(root => root.activeSelf).ToArray();
            var had = SlotKeys.Select(PlayerPrefs.HasKey).ToArray();
            var saved = SlotKeys.Select(key => PlayerPrefs.GetString(key, "")).ToArray();
            var fault = typeof(ArenaRuntime).GetField("_resourceEntryFaultForTests", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(fault, "The runtime offers its entry fault probe.");
            try
            {
                foreach (var root in roots) root.SetActive(false);
                var fixture = CharacterProgression.CreateEntryProfile();
                Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(fixture, null));
                fixture.Social.EnableForge();
                Assert.IsTrue(new ArenaSimulation(9863, fixture).CompleteArrivalScene());
                PlayerPrefs.SetString(SlotKeys[0], fixture.SaveString());
                PlayerPrefs.DeleteKey(SlotKeys[1]);
                var village = SceneManager.CreateScene("AshenEntry");
                _villageUnderTest = village;
                SceneManager.SetActiveScene(village);
                var host = new GameObject("ARE Ressourcenland Fault QA");
                host.SetActive(false);
                var runtime = host.AddComponent<ArenaRuntime>();
                _runtimeUnderTest = runtime;
                typeof(ArenaRuntime).GetField("EditorTestSaveKey", Hidden).SetValue(runtime, TestSlot);
                host.SetActive(true);
                yield return null;
                var game = (ArenaSimulation)Read(runtime, "_game");
                typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(game, ResourceLandExpedition.EntranceXmm);
                typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(game, ResourceLandExpedition.EntranceZmm);
                for (int i = 0; i < 10; i++) yield return null;
                var camera = (Camera)Read(runtime, "_camera");
                var hud = (Canvas)Read(runtime, "_hudCanvas");
                var hero = (Transform)Read(runtime, "_hero");
                bool hudOn = hud != null && hud.enabled;
                float far = camera.farClipPlane;
                int mask = camera.cullingMask;

                fault.SetValue(null, (System.Action)(() => throw new System.InvalidOperationException("QA fault after the Wildwood load")));
                LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("QA fault after the Wildwood load"));
                Assert.IsTrue(Queue(runtime), "The player's own action at the sign starts the entry.");
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                yield return CrossToWildwood(runtime);
#endif
                // The request is picked up on a later frame: wait until the entry has begun, then until it has ended.
                bool started = false;
                for (int i = 0; i < 1500; i++)
                {
                    bool busy = (bool)Read(runtime, "_resourceBusy");
                    started |= busy;
                    if (started && !busy && !SceneManager.GetSceneByPath(Zone).isLoaded) break;
                    yield return null;
                }
                Assert.IsTrue(started, "The entry began.");
                yield return null;

                Assert.IsFalse((bool)Read(runtime, "_resourceBusy"), "The banner 'Rückkehr nach Aschengrenze …' must not stay (owner's freeze).");
                Assert.IsNull(Read(runtime, "_resourceLand"), "The failed expedition is dropped.");
                Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded, "Wildwood is unloaded again.");
                Assert.AreEqual(village, SceneManager.GetActiveScene(), "The village owns the frame again.");
                Assert.AreEqual(hudOn, hud != null && hud.enabled, "The HUD comes back.");
                Assert.AreEqual(far, camera.farClipPlane);
                Assert.AreEqual(mask, camera.cullingMask);
                Assert.IsNull(game.ActiveResourceLand);
                Assert.IsFalse(game.Progression.ResourceLandRoute.HasValue, "A fresh entry that failed is forgotten.");
                Assert.IsFalse((bool)Read(runtime, "_storageFault"), "Saving stays allowed in the village.");
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(TestSlot, ""), out var stored));
                Assert.IsFalse(stored.TryGetSection("resource-land.v1", out _), "No half-entered route on disk.");
                Assert.AreEqual(game.PlayerXmm * .001f, hero.position.x, .5f, "The hero stands at the sign again.");
                Assert.AreEqual(game.PlayerZmm * .001f, hero.position.z, .5f);
                StringAssert.Contains("Ressourcenland", (string)Read(runtime, "_message"), "The player is told what happened.");

                // The way stays open: without the fault the same action enters Wildwood.
                fault.SetValue(null, null);
                Assert.IsTrue(Queue(runtime));
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                yield return CrossToWildwood(runtime);
#endif
                for (int i = 0; i < 900 && (Read(runtime, "_resourceLand") == null || (bool)Read(runtime, "_resourceBusy")); i++)
                    yield return null;
                Assert.IsInstanceOf<ResourceLandExpedition>(Read(runtime, "_resourceLand"));
                Assert.IsFalse((bool)Read(runtime, "_resourceBusy"));
            }
            finally
            {
                fault.SetValue(null, null);
                // On the old code the runtime stays frozen; release it so the teardown does not wait forever.
                if (_runtimeUnderTest != null && (bool)Read(_runtimeUnderTest, "_resourceBusy") && Read(_runtimeUnderTest, "_resourceLand") != null)
                    typeof(ArenaRuntime).GetField("_resourceBusy", Hidden).SetValue(_runtimeUnderTest, false);
                _restoreVillageFixture = () =>
                {
                    if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                    for (int i = 0; i < roots.Length; i++) if (roots[i] != null) roots[i].SetActive(active[i]);
                    for (int i = 0; i < SlotKeys.Length; i++)
                        if (had[i]) PlayerPrefs.SetString(SlotKeys[i], saved[i]); else PlayerPrefs.DeleteKey(SlotKeys[i]);
                    PlayerPrefs.Save();
                };
            }
        }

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
                _villageUnderTest = village;
                SceneManager.SetActiveScene(village);
                var host = new GameObject("ARE Ressourcenland PlayMode");
                host.SetActive(false);
                var runtime = host.AddComponent<ArenaRuntime>();
                _runtimeUnderTest = runtime;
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
#if ASHEN_OPEN_WORLD_PALLISADE
                string parked = game.SaveHealthCheckpoint();
#else
                string parked = game.Progression.SaveString();
#endif
                Assert.IsFalse(game.Progression.TryGetSection("resource-land.v1", out _));
                var clock = System.Diagnostics.Stopwatch.StartNew();
                int loadingFrames = 0, expensiveFrames = 0;
                long lastFrameMs = 0, longestFrameMs = 0;
                Assert.IsTrue(Queue(runtime), "The same location-gated action the player uses opens Wildwood.");
#if ASHEN_OPEN_WORLD_PALLISADE
                var oracle = new PilotMansionCheckpoint(parked, game.Progression.OpenWorldPilotTransit.Value, null);
                var bridgeHud = (Canvas)Read(runtime, "_hudCanvas");
                var fade = (UnityEngine.UI.Image)Read(runtime, "_hudFade");
#endif
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                yield return CrossToWildwood(runtime);
#endif
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                clock.Restart(); // Only the scene load contributes to the stream timer.
#endif
                for (int i = 0; i < 600 && (Read(runtime, "_resourceLand") == null || (bool)Read(runtime, "_resourceBusy")); i++)
                {
                    if ((bool)Read(runtime, "_resourceBusy"))
                    {
                        loadingFrames++;
#if ASHEN_OPEN_WORLD_PALLISADE
                        Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask == originalMask && originalMask != 0,
                            "The bridge camera must still draw the world while streaming");
                        Assert.IsTrue(bridgeHud.isActiveAndEnabled && (!fade.isActiveAndEnabled || fade.color.a <= .001f),
                            "The bridge HUD must remain visible with no blackout");
                        Assert.IsTrue(game.Progression.OpenWorldPilotTransit.HasValue);
                        Assert.AreEqual(originalClear, camera.clearFlags);
#endif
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
                var zoneRoots = ForestRoots(runtime);
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                var index = JsonUtility.FromJson<WildwoodOutdoorIndex>(
                    Resources.Load<TextAsset>(WildwoodOutdoorIndex.Key).text);
                var terrainCells = index.cells.Where(cell => cell.parent == "Wildwood").ToArray();
                var provisioned = terrainCells.Select(cell => UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Resources/" + WildwoodOutdoorIndex.Directory + cell.key + ".prefab")).ToArray();
                Assert.IsTrue(provisioned.All(prefab => prefab != null));
                Assert.AreEqual(156, provisioned.Sum(prefab => prefab.GetComponentsInChildren<MeshCollider>(true).Length));
                int readyColliders = zoneRoots.Single(o => o.name == "Wildwood").GetComponentsInChildren<MeshCollider>().Length;
                Assert.Greater(readyColliders, 0);
                Assert.Less(readyColliders, 156, "Distant forest terrain must stay out of the landing scene.");
#else
                Assert.AreEqual(156, zoneRoots.Single(r => r.name == "Wildwood").GetComponentsInChildren<MeshCollider>().Length);
#endif
                var landmarks = zoneRoots.Single(r => r.name == "Bauwerke").transform;
                foreach (string name in new[] { "DungeonForge_Stollenmund", "Ravenhold_Raeuberposten", "HauntedMansion_Seitenpfad" })
                {
                    var landmark = landmarks.Find(name);
                    Assert.IsNotNull(landmark, name + " must be present in Wildwood.");
                    Assert.IsTrue(landmark.GetComponentsInChildren<MeshRenderer>()
                        .Any(mesh => mesh.enabled && mesh.GetComponent<MeshFilter>()?.sharedMesh != null),
                        name + " must have visible mesh geometry.");
                }
                var pilgrimPaving = zoneRoots.Single(r => r.name == "Wildwood").transform.Find("Wildwood - Pilgerpflaster/Art_WildwoodPilgerpfad");
                Assert.AreEqual(PassiveArtVisuals.Has("WildwoodPilgerpfad"), pilgrimPaving != null,
                    "The pilgrim paving lies on the loaded Wildwood exactly when its private art is provisioned.");
                var excursion = (ResourceLandExpedition)Read(runtime, "_resourceLand");
                var hero = (Transform)Read(runtime, "_hero");
                // The ray and the terrain baseline must use the same frame as the loaded mesh.
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                var origin = new Vector3(OpenWorldPilotProjection.WildwoodOffsetXmm * .001f,
                    OpenWorldPilotProjection.WildwoodOffsetYmm * .001f, OpenWorldPilotProjection.WildwoodOffsetZmm * .001f);
#else
                var origin = new Vector3(2048f, 0f, 2048f);
#endif
                Assert.AreEqual(origin.x + excursion.Xmm * .001f, hero.position.x, .001f, "Projected wildwood entry X");
                Assert.AreEqual(origin.z + excursion.Zmm * .001f, hero.position.z, .001f, "Projected wildwood entry Z");
                if(pilgrimPaving!=null)
                {
                    var visiblePaving=pilgrimPaving.GetComponent<MeshFilter>();
                    float top=MeasuredPavingTop(visiblePaving,hero.position,origin.y + excursion.Ymm*.001f);
                    TestContext.WriteLine($"Paving at {hero.position} top={top:F4} terrain={origin.y + excursion.Ymm*.001f:F4}");
                    Assert.Greater(top,origin.y + excursion.Ymm*.001f+.02f,"At the actual spawn, the visible road is higher than the Core ground");
                    Assert.AreEqual(top+1.05f,hero.position.y,.003f,"The visible hero stands on the paving, not sunk into it");
                }
                // Actual expedition UI, not the parked village's health/skills.
                var expeditionHud=(Canvas)Read(runtime,"_resourceHudCanvas");
                Assert.IsNotNull(expeditionHud,"The resource land must publish the retained HUD on entry");
                Assert.IsTrue(expeditionHud.enabled);
                Assert.IsFalse(((Canvas)Read(runtime,"_hudCanvas")).enabled,"Never show parked village state in the expedition");
                var hp=expeditionHud.GetComponentsInChildren<UnityEngine.UI.Image>().Single(t=>t.name=="ExpeditionHealthFill");
                var stamina=expeditionHud.GetComponentsInChildren<UnityEngine.UI.Image>().Single(t=>t.name=="ExpeditionStaminaFill");
                Assert.AreEqual(Mathf.Clamp01((float)excursion.ExpeditionHealth/Mathf.Max(1,game.MaxPlayerHealth)),hp.fillAmount,.001f);
                Assert.AreEqual(Mathf.Clamp01((float)excursion.ExpeditionStamina/CombatV2Rules.StaminaMax),stamina.fillAmount,.001f);
                Assert.IsTrue(expeditionHud.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t=>t.name=="ExpeditionRoute"&&t.text.Length>0));
                Assert.IsTrue(expeditionHud.GetComponentsInChildren<UnityEngine.UI.Image>().Any(t=>t.name=="ExpeditionStickKnob"));
                Assert.IsTrue(expeditionHud.GetComponentsInChildren<UnityEngine.UI.Image>().Any(t=>t.name=="ExpeditionStrike"));
                Assert.IsTrue(expeditionHud.GetComponentsInChildren<UnityEngine.UI.Image>().Any(t=>t.name=="ExpeditionDodge"));
                // The camera keeps its village controls on the route: a right drag on free ground turns it, and the
                // expedition's own panels are not free ground.
                var rig = (ArenaCameraRig)Read(runtime, "_cameraRig");
                Assert.IsNotNull(rig);
                var shown = new ArenaHudLayout(1920, 1080, new Rect(0, 0, 1920, 1080));
                var orbit = typeof(ArenaRuntime).GetMethod("HandleResourceLandOrbit", Hidden);
                Vector2 free = new Vector2(960, 800), dragged = new Vector2(1060, 800);
                Vector2 onPanel = new Vector2(shown.StatusPanelRect.center.x * shown.Scale, 1080 - shown.StatusPanelRect.center.y * shown.Scale);
                float yaw = rig.Yaw;
                orbit.Invoke(runtime, new object[] { shown, onPanel, true, true });
                orbit.Invoke(runtime, new object[] { shown, free, false, true });
                Assert.AreEqual(yaw, rig.Yaw, "A drag that starts on the status panel turns nothing.");
                orbit.Invoke(runtime, new object[] { shown, free, true, true });
                orbit.Invoke(runtime, new object[] { shown, dragged, false, true });
                orbit.Invoke(runtime, new object[] { shown, dragged, false, false });
                Assert.AreNotEqual(yaw, rig.Yaw, "A right drag on free ground turns the camera in Wildwood.");
                var panelAt = typeof(ArenaRuntime).GetMethod("ResourceLandPanelAt", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.IsTrue((bool)panelAt.Invoke(null, new object[] { shown, shown.ContextActionRect.center, false }));
                Assert.IsTrue((bool)panelAt.Invoke(null, new object[] { shown, shown.MoveRect.center, true }));
                Assert.IsFalse((bool)panelAt.Invoke(null, new object[] { shown, shown.MoveRect.center, false }), "The move pad exists for fingers only.");
                Vector3 before = hero.position;
#if ASHEN_OPEN_WORLD_PALLISADE
                Assert.IsTrue(excursion.AtBridgeAnchor);
                string atSpawn = PilotPavingRoute(runtime, oracle, excursion, "spawn", 0);
#else
                string atSpawn = SavedRoute(runtime, parked);
#endif
                Assert.That(atSpawn, Does.EndWith("|wildwood|4723|299880"));
                string checkpointBeforeWalking = PlayerPrefs.GetString(TestSlot);
                Assert.That(RenderSettings.skybox, Is.Not.Null, "The Wildwood lies under the night sky");
                Vector3 firstMoon = RenderSettings.skybox.GetVector("_MoonDirection");
                ulong tick = game.CurrentTick;
                float deadline = Time.realtimeSinceStartup + 8;
                var scripted = typeof(ArenaRuntime).GetField("_scriptedMove", Hidden);
                scripted.SetValue(runtime, (10000L, 0L));
                while (Time.realtimeSinceStartup < deadline && excursion.Xmm < 5600) yield return null;
                Assert.IsTrue((bool)Read(runtime, "_resourceUnsaved"), "Movement marks the route dirty.");
                Assert.AreEqual(checkpointBeforeWalking, PlayerPrefs.GetString(TestSlot), "Walking leaves the stored checkpoint alone.");
                var accumulator = typeof(ArenaRuntime).GetField("_resourceAccumulator", Hidden);
                object remainder = accumulator.GetValue(runtime);
                long previousX = (long)Read(runtime, "_resourcePreviousXmm");
                Assert.Less(previousX, excursion.Xmm);
                try
                {
                    accumulator.SetValue(runtime, .05f);
                    typeof(ArenaRuntime).GetMethod("ShowResourceLandHero", Hidden).Invoke(runtime, null);
                    Assert.AreEqual(origin.x + (previousX + excursion.Xmm) * .0005f, hero.position.x, .001f);
                }
                finally { accumulator.SetValue(runtime, remainder); }
                scripted.SetValue(runtime, null);
                // The route is written when the hero rests, not on every step; the picture settles with it.
                for (int i = 0; i < 120 && (bool)Read(runtime, "_resourceUnsaved"); i++) yield return null;
                Assert.IsFalse((bool)Read(runtime, "_resourceUnsaved"), "A resting hero's route is written to storage.");
#if ASHEN_OPEN_WORLD_PALLISADE
                ulong writtenTick = excursion.SkyTicks;
                string atRest = PilotPavingRoute(runtime, oracle, excursion, "first quiet frame", writtenTick);
                string acceptedPrimary = PlayerPrefs.GetString(TestSlot);
                string acceptedBackup = PlayerPrefs.GetString(SlotKeys[1], "");
                Assert.AreEqual(checkpointBeforeWalking, acceptedBackup, "One rotation on coming to rest");
#endif
                yield return new WaitForSeconds(.25f);
                Assert.Greater(excursion.SkyTicks, 0UL, "The same 100-ms steps move the moon while the village stays parked");
                Assert.Greater(Vector3.Distance(firstMoon, RenderSettings.skybox.GetVector("_MoonDirection")), .0001f,
                    "The moon visibly keeps its course in the Wildwood");
                Assert.Greater(excursion.Xmm, 5400);
                Assert.Greater(hero.position.x, before.x + .6f);
                Assert.AreEqual(1.05f+MeasuredPavingTop(pilgrimPaving!=null?pilgrimPaving.GetComponent<MeshFilter>():null,hero.position,origin.y + excursion.Ymm*.001f),hero.position.y,.003f);
                Assert.AreEqual(tick, game.CurrentTick, "Exploration leaves the ordinary story checkpoint parked.");
#if ASHEN_OPEN_WORLD_PALLISADE
                Assert.Greater(excursion.SkyTicks, writtenTick);
                string moved = PilotPavingRoute(runtime, oracle, excursion, "after rest", writtenTick);
                Assert.AreEqual(atRest, moved);
                Assert.AreEqual(acceptedPrimary, PlayerPrefs.GetString(TestSlot));
                Assert.AreEqual(acceptedBackup, PlayerPrefs.GetString(SlotKeys[1], ""));
#else
                string moved = SavedRoute(runtime, parked);
#endif
                Assert.AreNotEqual(atSpawn, moved);
                Assert.That(moved, Does.EndWith("|wildwood|" + excursion.Xmm + "|" + excursion.Zmm));
                string backupAfterMove = PlayerPrefs.GetString(SlotKeys[1], "");
                yield return new WaitForSeconds(.25f);
#if ASHEN_OPEN_WORLD_PALLISADE
                Assert.AreEqual(moved, PilotPavingRoute(runtime, oracle, excursion, "idle", writtenTick));
                Assert.AreEqual(acceptedPrimary, PlayerPrefs.GetString(TestSlot));
#else
                Assert.AreEqual(moved, SavedRoute(runtime, parked));
#endif
                Assert.AreEqual(backupAfterMove, PlayerPrefs.GetString(SlotKeys[1], ""), "Idle ticks must not rotate the backup.");
                Assert.IsTrue(excursion.AtReturn);
#if ASHEN_OPEN_WORLD_PALLISADE
                // The walk is due east. Returning consumes one patrol tick per real
                // step back to the bridge, including the final (possibly short) step.
                Assert.AreEqual(excursion.ReturnZmm, excursion.Zmm);
                long dx = excursion.Xmm - excursion.ReturnXmm;
                long stride = ArenaSimulation.PlayerSpeedMmPerTick * game.Progression.MoveSpeedBp / 10000L;
                Assert.Greater(dx, 0L);
                Assert.Greater(stride, 0L);
                ulong expectedPatrol = excursion.SkyTicks + (ulong)((dx + stride - 1) / stride);
#endif
                Assert.IsTrue(Queue(runtime));
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                yield return CrossToVillage(runtime);
#endif
                for (int i = 0; i < 600 && ((bool)Read(runtime, "_resourceBusy") || SceneManager.GetSceneByPath(Zone).isLoaded); i++)
                    yield return null;
                Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded);
                Assert.AreEqual(village, SceneManager.GetActiveScene());
                Assert.IsTrue(expeditionHud==null||!expeditionHud.isActiveAndEnabled,"No expedition HUD after return");
                Assert.IsTrue(((Canvas)Read(runtime,"_hudCanvas")).enabled,"The original village HUD returns");
                Assert.AreEqual(originalFog, RenderSettings.fog);
                Assert.AreEqual(originalPost, post != null && post.renderPostProcessing);
                Assert.AreSame(game, Read(runtime, "_game"));
#if ASHEN_OPEN_WORLD_PALLISADE
                string home = PlayerPrefs.GetString(TestSlot, "");
                // This first outing stays outside. Every patrol step is also a sky tick.
                oracle.Home(home, expectedPatrol, expectedPatrol);
                Assert.AreEqual(home, game.SaveHealthCheckpoint(), "Returned checkpoint must match the reserialized village");
#else
                Assert.AreEqual(parked, PlayerPrefs.GetString(TestSlot, ""), "A canonical return restores the entire parked save.");
#endif
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(TestSlot), out var returned));
                Assert.IsFalse(returned.TryGetSection("resource-land.v1", out _));
                Assert.AreEqual(ResourceLandExpedition.EntranceXmm, game.PlayerXmm);
                Assert.Greater(loadingFrames, 0, "The player can see the transition.");
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                Assert.AreEqual(loadingFrames, expensiveFrames, "Every bridge streaming frame must retain the outgoing view");
#else
                Assert.Zero(expensiveFrames, "The village must stop rendering while the entrance streams.");
#endif

                Assert.IsTrue(Queue(runtime), "Begin another real additive load to simulate an interrupted test.");
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                yield return CrossToWildwood(runtime);
#endif
                typeof(ArenaRuntime).GetMethod("PollResourceLand", Hidden).Invoke(runtime, null);
                Assert.IsTrue((bool)Read(runtime, "_resourceBusy"));
                IEnumerator cleanup = UnloadWhatTheRunLeftBehind();
                // Advance the teardown without letting Unity advance its scene-load coroutine.
                for (int i = 0; i <= 900; i++)
                {
                    Assert.IsTrue(cleanup.MoveNext());
                    Assert.IsNull(cleanup.Current, "Teardown must wait while the scene load is pending.");
                }
                yield return cleanup;
                Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded);
                Assert.IsFalse(village.isLoaded);
            }
            finally
            {
                // A pending load can still change the active scene and save a checkpoint.
                _restoreVillageFixture = () =>
                {
                    if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                    for (int i = 0; i < roots.Length; i++) if (roots[i] != null) roots[i].SetActive(active[i]);
                    for (int i = 0; i < SlotKeys.Length; i++)
                        if (had[i]) PlayerPrefs.SetString(SlotKeys[i], saved[i]); else PlayerPrefs.DeleteKey(SlotKeys[i]);
                    PlayerPrefs.Save();
                };
            }
        }
    }
}
#endif
