#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using BigInteger = System.Numerics.BigInteger;
using Object = UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    // #878. Begin with an Act II fixture. Every metre from the village spawn onwards
    // goes through the shipped input loop. The phone fixture supplies touches only.
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        const string Zone = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
        const string Slot = "ARE_OPENWORLD_PILOT_QA_WALK_878";
        static readonly string[] Keys = { Slot, Slot + "_backup", Slot + "_regional_v1", Slot + "_regional_v1_backup" };
        Scene previous, village;
        GameObject[] parked;
        bool[] active;
        string[] oldSaves;
        IPlayerDevice oldDevice;
        Vector2? oldScreen;
        float oldCapture, oldScale;
        int oldRate;
        ArenaRuntime runtime;
        ScriptedPhone phone;

        T Read<T>(string field) => (T)typeof(ArenaRuntime).GetField(field, Hidden).GetValue(runtime);
        ArenaSimulation Game => runtime.Simulation;
        OpenWorldPilotTransitState? Bridge => Game.Progression.OpenWorldPilotTransit;
        ResourceLandExpedition Land => Game.ActiveResourceLand;
        bool Busy => Read<bool>("_resourceBusy");
        string Key => (string)typeof(ArenaRuntime).GetProperty("CharacterSaveKey", Hidden).GetValue(runtime);
        bool ResidentForest => !Forest.isLoaded && SceneManager.GetActiveScene() == village &&
            runtime.transform.Find("Wildwood exterior/Wildwood") != null;
        static Scene Forest => SceneManager.GetSceneByPath(Zone);
        ArenaHudLayout Layout => new ArenaHudLayout(1280, 800, new Rect(0, 0, 1280, 800),
            Game.CombatV2, Game.CombatV2 && Game.Progression.Healing.Learned);

        void Open()
        {
            Assert.IsTrue(village.IsValid() && village.isLoaded, "Missing village on cold start");
            Scene current = SceneManager.GetActiveScene();
            TestContext.WriteLine($"Before opening the runtime active={current.handle} village={village.handle}");
            if (current != village)
                Assert.IsTrue(SceneManager.SetActiveScene(village));
            Assert.AreEqual(village, SceneManager.GetActiveScene(), "The runtime must start in the village");
            var host = new GameObject("ARE walk-through entrance QA");
            host.SetActive(false);
            runtime = host.AddComponent<ArenaRuntime>();
            typeof(ArenaRuntime).GetField("EditorTestSaveKey", Hidden).SetValue(runtime, Slot);
            host.SetActive(true);
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.Contains(Key, Keys);
        }

        // Rebuild the return checkpoint through the same parked village and
        // Wildwood authorities. From reopening onward only the touch loop moves.
        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878ColdReturnKeepsTheDeckAndMovingHeroInView()
        {
            Assert.IsTrue(CharacterProgression.TryLoad(Game.Progression.SaveString(), out var profile));
            var source = new ArenaSimulation(9863, profile);
            void Step(long x, long z) { source.SetMoveInput(x, z); source.Step(); }
            // Walk around the house and reproduce the recorded east gate anchor.
            for (int i = 0; i < 32; i++) Step(10000, 0);
            for (int i = 0; i < 38; i++) Step(0, 10000);
            Step(-6323, 7618);
            Step(-9135, 3817);
            Step(-9279, 3450);
            Assert.AreEqual(18292L, source.PlayerXmm);
            Assert.AreEqual(1492L, source.PlayerZmm);
            Assert.IsTrue(OpenWorldPilotBridge.TryBeginDeparture(source));
            for (int i = 0; i < 410 && !source.AtWildwoodBridgeEntry; i++) Step(10000, 0);
            var outside = new ResourceLandExpedition(Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood").bytes, true);
            Assert.IsTrue(OpenWorldPilotBridge.TryCompleteDeparture(source, outside));
            Assert.IsTrue(OpenWorldPilotBridge.TryBeginReturn(source));
            for (int i = 0; i < 300 && source.Progression.OpenWorldPilotTransit.Value.Xmm > 72000; i++)
                Step(-10000, 0);
            var saved = source.Progression.OpenWorldPilotTransit.Value;
            Assert.That(saved.Xmm, Is.InRange(71380L, 72000L));
            var checkpoint = source.SaveHealthCheckpoint();
            PlayerPrefs.SetString(Key, checkpoint);
            PlayerPrefs.Save();

            Camera lens = null;
            Transform hero = null;
            ArenaCameraRig rig = null;
            RenderTexture prior = null;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            int first = -1, last = -1, samples = 0, moving = 0, faults = 0;
            long previous = saved.Xmm;
            void Observe(Camera camera)
            {
                if (lens != camera || camera.targetTexture != target) return;
                if (last != Time.frameCount) { samples++; last = Time.frameCount; }
                var foot = hero.position - Vector3.up * 1.05f;
                var view = lens.WorldToViewportPoint(foot);
                var head = lens.WorldToViewportPoint(hero.position + Vector3.up * ArenaCameraRig.HeadHeight);
                bool InView(Vector3 v) => v.z > lens.nearClipPlane && v.z < lens.farClipPlane &&
                    v.x >= 0 && v.x <= 1 && v.y >= 0 && v.y <= 1;
                if (!InView(view) || !InView(head) ||
                    !Physics.Raycast(hero.position + Vector3.up * .5f, Vector3.down, out var hit,
                        4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    !(Mathf.Abs(hit.point.y - foot.y) <= .075f)) faults++;
                if (!Bridge.HasValue) { faults++; return; }
                long now = Bridge.Value.Xmm;
                if (now != previous)
                {
                    moving++;
                    if (rig.Framing != HeroFraming.Travel || now > previous ||
                        previous - now > ArenaSimulation.PlayerSpeedMmPerTick) faults++;
                }
                previous = now;
            }
            void Submitted(UnityEngine.Rendering.ScriptableRenderContext _, Camera camera) => Observe(camera);
            try
            {
                yield return ReopenWithView(c =>
                {
                    lens = c;
                    prior = c.targetTexture;
                    c.targetTexture = target;
                    hero = Read<Transform>("_hero");
                    rig = Read<ArenaCameraRig>("_cameraRig");
                    Assert.AreEqual(saved, Bridge);
                    Assert.AreEqual(checkpoint, PlayerPrefs.GetString(Key));
                    // Awake may be rendered before the first Update.
                    CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
                    Assert.Less(Vector3.Distance(hero.position + Vector3.up * ArenaCameraRig.HeadHeight,
                        rig.FocusPoint), .001f, "Camera still at the parked village or prefab origin");
                    first = Time.frameCount;
                    UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Submitted;
                    Camera.onPostRender += Observe;
                });
                Assert.AreEqual(saved, Bridge);
                yield return StickUntil(Vector2.left, () => Bridge.Value.Xmm <= 60000, "West down the deck", 35);
                phone.LiftAll();
                var stopped = Bridge;
                for (int i = 0; i < 18; i++)
                {
                    phone.Commit();
                    yield return null;
                    Assert.AreEqual(stopped, Bridge);
                }
                Assert.AreEqual(HeroFraming.Idle, rig.Framing);
                Assert.AreSame(hero, Read<Transform>("_hero"));
                Assert.AreEqual(village, SceneManager.GetActiveScene());
                Assert.IsFalse(Read<bool>("_storageFault"));
                Assert.Greater(moving, 12, "Outlast the idle timer while actually moving");
                Assert.AreEqual(Time.frameCount - first, samples, "Missing gameplay camera frames");
                Assert.AreEqual(0, faults, "Hero, ground, speed or framing mismatch");
                TestContext.WriteLine($"DECK878 frames={samples} moving={moving} faults={faults}");
            }
            finally
            {
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Submitted;
                Camera.onPostRender -= Observe;
                phone.LiftAll();
                if (lens != null) lens.targetTexture = prior;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        [UnitySetUp]
        public IEnumerator StartVillage()
        {
            oldSaves = null;
            Assert.IsFalse(Forest.isLoaded, "Do not touch an existing Wildwood session.");
            Assert.IsNotNull(Resources.Load<TextAsset>(WildwoodOutdoorIndex.Key));
            Assert.IsNotNull(Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood"));
            Assert.IsNotNull(Resources.Load<TextAsset>(OpenWorldPilotBridgeSurface.Asset));
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            oldScreen = ArenaRuntime.HudScreenOverride;
            oldDevice = PlayerDevice.Scripted;
            oldCapture = Time.captureDeltaTime;
            oldScale = Time.timeScale;
            oldRate = Application.targetFrameRate;
            oldSaves = Keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            foreach (string key in Keys) PlayerPrefs.DeleteKey(key);
            Time.timeScale = 1f;
            Time.captureDeltaTime = ArenaSimulation.TickMs * .001f;
            ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
            phone = new ScriptedPhone();
            PlayerDevice.Scripted = phone;
            previous = SceneManager.GetActiveScene();
            parked = previous.GetRootGameObjects().Where(root => root.GetComponent<ArenaRuntime>() != null ||
                root.GetComponentInChildren<Camera>(true) != null || root.GetComponentInChildren<Light>(true) != null ||
                root.GetComponentInChildren<Renderer>(true) != null).ToArray();
            active = parked.Select(root => root.activeSelf).ToArray();
            foreach (var root in parked) root.SetActive(false);

            var profile = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(profile, null));
            profile.Social.EnableForge();
            Assert.IsTrue(new ArenaSimulation(9863, profile).CompleteArrivalScene());
            PlayerPrefs.SetString(Slot, profile.SaveString());
            PlayerPrefs.Save();
            village = SceneManager.CreateScene("AshenEntry");
            Open();
            yield return null;
            Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending);
            Assert.IsFalse(ResourceLandExpedition.CanDepart(Game), "Spawn must be outside the gate.");
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            if (oldSaves == null) yield break;
            try
            {
                if (runtime != null)
                {
                    runtime.ScriptMove(null);
                    float end = Time.realtimeSinceStartup + 150f;
                    while (Busy && Time.realtimeSinceStartup < end) yield return null;
                    Object.DestroyImmediate(runtime.gameObject);
                    runtime = null;
                    end = Time.realtimeSinceStartup + 120f;
                    do { yield return null; } while (Forest.isLoaded && Time.realtimeSinceStartup < end);
                }
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                foreach (var scene in new[] { Forest, village })
                {
                    if (!scene.IsValid() || !scene.isLoaded || SceneManager.sceneCount <= 1) continue;
                    var unload = SceneManager.UnloadSceneAsync(scene);
                    float end = Time.realtimeSinceStartup + 150f;
                    while (unload != null && !unload.isDone && Time.realtimeSinceStartup < end) yield return null;
                    Assert.IsFalse(scene.isLoaded, "Test scene left loaded: " + scene.path);
                }
            }
            finally
            {
                Time.captureDeltaTime = oldCapture;
                Time.timeScale = oldScale;
                Application.targetFrameRate = oldRate;
                ArenaRuntime.HudScreenOverride = oldScreen;
                PlayerDevice.Scripted = oldDevice;
                for (int i = 0; i < Keys.Length; i++)
                    if (oldSaves[i] == null) PlayerPrefs.DeleteKey(Keys[i]); else PlayerPrefs.SetString(Keys[i], oldSaves[i]);
                PlayerPrefs.Save();
                if (parked != null)
                    for (int i = 0; i < parked.Length; i++) if (parked[i] != null) parked[i].SetActive(active[i]);
            }
        }

        IEnumerator Until(Func<bool> done, string phase, float seconds = 60f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end)
            {
                Assert.IsFalse(Read<bool>("_storageFault"), phase);
                yield return null;
            }
            Assert.IsTrue(done(), phase + " at village " + Game.PlayerXmm + "/" + Game.PlayerZmm);
        }

        IEnumerator Reopen() => ReopenWithView(null);

        IEnumerator ReopenWithView(Action<Camera> onOpen)
        {
            Assert.IsFalse(Busy);
            Object.DestroyImmediate(runtime.gameObject);
            runtime = null;
            float end = Time.realtimeSinceStartup + 150f;
            do { yield return null; } while (Forest.isLoaded && Time.realtimeSinceStartup < end);
            Assert.IsFalse(Forest.isLoaded);
            Open();
            onOpen?.Invoke(Read<Camera>("_camera"));
            yield return null;
        }

        void VillageOnly()
        {
            Assert.IsTrue(Game.IsVillage);
            Assert.IsFalse(Bridge.HasValue || Game.Progression.ResourceLandRoute.HasValue || Busy || Forest.isLoaded);
            Assert.IsNull(Land);
        }

        void CheckPose(OpenWorldPilotProjection.Space location)
        {
            var p = OpenWorldPilotProjection.Capture(Game);
            Assert.AreEqual(location, p.Location);
            Assert.IsTrue(p.HasWorldPose);
            var hero = Read<Transform>("_hero").position;
            Assert.AreEqual(p.WorldXmm * .001f, hero.x, .12f, "Projected world X");
            Assert.AreEqual(p.WorldZmm * .001f, hero.z, .12f, "Projected world Z");
            if (location != OpenWorldPilotProjection.Space.BridgeTransit) return;
            var surface = Read<OpenWorldPilotBridgeSurface>("_pilotBridgeSurface");
            Assert.IsNotNull(surface);
            Assert.IsTrue(surface.TryGround(hero.x, hero.z, out float y), "Missing bridge mesh below hero");
            Assert.AreEqual(y + 1.05f, hero.y, .025f, "Hero must stand on the rendered bridge");
            Assert.IsTrue(OpenWorldPilotBridge.AnchorMatches(Game, Bridge.Value));
            Assert.IsTrue(Read<Canvas>("_hudCanvas").isActiveAndEnabled);
            Assert.LessOrEqual(Read<UnityEngine.UI.Image>("_hudFade").color.a, .001f, "Exterior bridge hidden by black overlay");
        }

        IEnumerator Approach()
        {
            runtime.ScriptMove((10000, 0));
            yield return Until(() => Game.PlayerXmm >= 19500, "Walk east past the southern houses");
            Assert.IsFalse(ResourceLandExpedition.CanDepart(Game));
            runtime.ScriptMove((0, 10000));
            yield return Until(() => Game.PlayerZmm >= -350 || Bridge.HasValue, "Walk north to the sign");
            runtime.ScriptMove((0, 0));
            yield return null;
            yield return null;
            VillageOnly();
            Assert.IsTrue(ResourceLandExpedition.CanDepart(Game), "Approaching from the side must leave the gate ready");
        }

        IEnumerator HeadEast()
        {
            runtime.ScriptMove((10000, 0));
            yield return Until(() => Bridge.HasValue || Game.PlayerXmm > ResourceLandExpedition.EntranceXmm + 2600,
                "Walk through the east gate");
            Assert.IsTrue(Bridge.HasValue, "An eligible eastbound walk passed the entire gate without entering the bridge.");
            Assert.IsFalse(Bridge.Value.Returning);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Issue878SavedBridgePreloadFaultRestoresTheParkedVillage()
        {
            yield return Approach();
            yield return HeadEast();
            var anchor = Bridge.Value;
            yield return Until(() => Bridge.HasValue && Bridge.Value.DistanceMm > 1000, "Enter the bridge");
            runtime.ScriptMove((0, 0));
            yield return null;
            yield return null;
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var bridgeSave));
            Assert.IsTrue(bridgeSave.OpenWorldPilotTransit.HasValue);
            Assert.Greater(bridgeSave.OpenWorldPilotTransit.Value.DistanceMm, 0);
            var probe = typeof(ArenaRuntime).GetField("_resourceBeforeOutdoorLoadFaultForTests",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(probe);
            Assert.IsNull(probe.GetValue(null));
            const string label = "QA fault while preloading bridge landmarks";
            int faults = 0;
            try
            {
                probe.SetValue(null, (Action)(() => { faults++; throw new InvalidOperationException(label); }));
                LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(label));
                string atRecovery = null;
                ulong recoveryTick = 0;
                // Awake writes the recovered checkpoint before the first village Update.
                yield return ReopenWithView(_ =>
                {
                    Assert.AreEqual(1, faults, "The saved bridge must recover before its first frame");
                    VillageOnly();
                    recoveryTick = Game.CurrentTick;
                    atRecovery = Game.Progression.SaveString();
                    Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var atOpen));
                    Assert.AreEqual(atRecovery, atOpen.SaveString(), "Checkpoint at cold-start recovery");
                });
                yield return Until(() => faults != 0, "Read saved bridge and preload resident landmarks");
                yield return null;
                VillageOnly();
                Assert.IsFalse(Read<bool>("_storageFault"));
                Assert.AreEqual(anchor.AnchorXmm, Game.PlayerXmm);
                Assert.AreEqual(anchor.AnchorZmm, Game.PlayerZmm);
                CheckPose(OpenWorldPilotProjection.Space.Village);
                StringAssert.Contains("InvalidOperationException", Read<string>("_message"));
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var recovered));
                Assert.IsFalse(recovered.OpenWorldPilotTransit.HasValue || recovered.ResourceLandRoute.HasValue);
                Assert.AreEqual(atRecovery, recovered.SaveString(), "The stored recovery checkpoint changed");
                TestContext.WriteLine($"Recovery saved at tick {recoveryTick}, verified again at {Game.CurrentTick}");
            }
            finally
            {
                probe.SetValue(null, null);
                if (runtime != null) runtime.ScriptMove(null);
            }
            Assert.AreEqual(1, faults);
            yield return Reopen();
            VillageOnly();
            Assert.IsFalse(Read<bool>("_storageFault"));
        }

        // Isolated fault injection in the editor only. The real additive
        // scene has finished loading. Its terrain and the live checkpoint
        // have not yet been bound. No device crash is inferred from this.
        [UnityTest, Timeout(900000)]
        public IEnumerator Issue878EarlyWildwoodEntryFailureReturnsToTheGateAndSurvivesReopening()
        {
            yield return Approach();
            yield return HeadEast();
            var anchor = Bridge.Value;
            var state = typeof(ArenaRuntime).GetField("_resourceBeforeBindFaultForTests",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(state);
            Assert.IsNull(state.GetValue(null));
            int count = 0;
            bool sceneLoaded = false;
            bool atEnd = false;
            bool stillVillage = false;
            const string label = "QA fault before binding the loaded Wildwood";
            System.Action interrupt = () =>
            {
                count++;
                sceneLoaded = ResidentForest;
                atEnd = Bridge.HasValue && !Bridge.Value.Returning &&
                    Bridge.Value.DistanceMm == anchor.LengthMm;
                stillVillage = Game.ActiveResourceLand == null && !Game.Progression.ResourceLandRoute.HasValue;
                throw new System.InvalidOperationException(label);
            };
            var errors = new System.Collections.Generic.List<string>();
            var lens = Read<Camera>("_camera");
            var hero = Read<Transform>("_hero");
            void ObserveGate(string phase)
            {
                var point = lens.WorldToViewportPoint(hero.position);
                float distance = Vector2.Distance(new Vector2(hero.position.x, hero.position.z),
                    new Vector2(anchor.AnchorXmm * .001f, anchor.AnchorZmm * .001f));
                TestContext.WriteLine(phase + " frame=" + Time.frameCount + " bridge=" + Bridge.HasValue +
                    " distance=" + distance.ToString("F3") + " hero=" + hero.position.ToString("F3") +
                    " eye=" + lens.transform.position.ToString("F3") + " viewport=" + point.ToString("F3"));
                if (distance > .5f) errors.Add(phase + " hero is " + distance.ToString("F3") + " m from the gate");
                if (!lens.isActiveAndEnabled || lens.cullingMask == 0 || point.z <= lens.nearClipPlane ||
                    point.x <= 0f || point.x >= 1f || point.y <= 0f || point.y >= 1f)
                    errors.Add(phase + " camera lost the hero");
            }
            try
            {
                state.SetValue(null, interrupt);
                LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(label));
                yield return Until(() => Busy, "Reach the real streaming boundary", 180);
                runtime.ScriptMove((0, 0));
                yield return Until(() => count != 0, "Enter the loaded scene", 180);
                ObserveGate("release");
                yield return Until(() => !Busy && !Forest.isLoaded, "Fault cleanup must end", 180);
                ObserveGate("settled");
                yield return null;
                ObserveGate("next update");
            }
            finally
            {
                state.SetValue(null, null);
                if (runtime != null) runtime.ScriptMove(null);
            }
            Assert.AreEqual(1, count);
            Assert.IsTrue(sceneLoaded && atEnd && stillVillage, "The exception belongs before the handover");
            Assert.AreEqual(village, SceneManager.GetActiveScene());
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.IsTrue(Read<Canvas>("_hudCanvas").isActiveAndEnabled);
            StringAssert.Contains("InvalidOperationException", Read<string>("_message"));
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var saved));
            if (saved.OpenWorldPilotTransit.HasValue || saved.ResourceLandRoute.HasValue)
                errors.Add("The checkpoint would retry the failed load on reopening");
            if (Land != null || Bridge.HasValue || Game.ActiveResourceLand != null ||
                Game.Progression.ResourceLandRoute.HasValue) errors.Add("The failed expedition still owns movement");
            Assert.IsEmpty(errors, string.Join("\n", errors));
            VillageOnly();
            yield return Reopen();
            for (int i = 0; i < 6; i++)
            {
                VillageOnly();
                Assert.IsFalse(Read<bool>("_storageFault"));
                yield return null;
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Issue878LightReturnRequiresTheStickAcrossTheLastForestStep()
        {
            yield return Approach();
            yield return HeadEast();
            yield return Until(() => Busy || Land != null, "East to Wildwood", 180);
            runtime.ScriptMove((0, 0));
            yield return Until(() => !Busy && Land != null, "Wildwood landing", 180);
            var forest = Land;
            var hero = Read<Transform>("_hero");
            Assert.IsTrue(forest.AtBridgeAnchor);
            runtime.ScriptMove((-159, 120));
            yield return null;
            Assert.IsTrue(forest.AtBridgeAnchor && !Busy && !Bridge.HasValue);
            runtime.ScriptMove((10000, 0));
            yield return null;
            Assert.IsTrue(forest.AtReturn && !forest.AtBridgeAnchor);
            runtime.ScriptMove((-190, 95));
            yield return null;
            Assert.AreSame(forest, Read<ResourceLandExpedition>("_forestBridgeStep"));
            runtime.ScriptMove((0, 0));
            yield return null;
            Assert.IsTrue(forest.AtBridgeAnchor && !Busy && !Bridge.HasValue);
            Assert.AreSame(forest, Land);
            runtime.ScriptMove((0, 10000));
            yield return null;
            Assert.IsTrue(forest.AtReturn && !forest.AtBridgeAnchor && !Busy);
            runtime.ScriptMove((-190, 95));
            yield return null;
            Assert.AreSame(forest, Read<ResourceLandExpedition>("_forestBridgeStep"));
            yield return Until(() => !Busy && Bridge.HasValue, "Held light west return", 10);
            Assert.IsTrue(Bridge.Value.Returning);
            Assert.AreSame(hero, Read<Transform>("_hero"));
            Assert.AreEqual(village, SceneManager.GetActiveScene());
            Assert.IsFalse(Forest.isLoaded || Read<bool>("_storageFault"));
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Issue878ReturnFromTheLiveLandingAcceptsOnlyOneRequestPerCrossing()
        {
            yield return Approach();
            yield return HeadEast();
            yield return Until(() => Busy || Land != null, "East to Wildwood", 180);
            runtime.ScriptMove((0, 0));
            yield return Until(() => !Busy && Land != null, "Wildwood actual landing", 180);
            Assert.IsTrue(Land.AtReturn);
            Assert.IsFalse(Game.GameOver || Read<bool>("_storageFault"));
            var gate = typeof(ArenaRuntime).GetMethod("QueueResourceLand", Hidden);
            bool QueueNow() => (bool)gate.Invoke(runtime, null);
            Assert.IsTrue(QueueNow());
            string before = Game.Progression.SaveString();
            Assert.IsFalse(QueueNow(), "A second return in the same frame must be refused");
            Assert.AreEqual(before, Game.Progression.SaveString());
            yield return ResourceLandPlayTests.CrossToVillage(runtime);
            VillageOnly();
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var restored));
            Assert.IsFalse(restored.OpenWorldPilotTransit.HasValue || restored.ResourceLandRoute.HasValue);
            Assert.AreEqual(Game.Progression.SaveString(), restored.SaveString());
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Issue878WestboundBridgeKeepsTheWildwoodSkyOnScreen()
        {
            yield return Approach();
            yield return HeadEast();
            yield return Until(() => Busy || Land != null, "East to Wildwood", 180);
            runtime.ScriptMove((0, 0));
            yield return Until(() => !Busy && Land != null, "Wildwood landing", 180);
            Assert.IsTrue(Land.AtReturn && Land.AtBridgeAnchor);
            var parked = Game.CurrentTick;
            var forge = Game.Progression.Social.Forge.ProcessedTicks;
            for (int i = 0; i < 36; i++) yield return null;
            Assert.GreaterOrEqual(Land.SkyTicks, 30UL);
            Assert.AreEqual(parked, Game.CurrentTick);
            Assert.AreEqual(forge, Game.Progression.Social.Forge.ProcessedTicks);

            float Phase()
            {
                var sky = RenderSettings.skybox;
                Assert.IsNotNull(sky, "The outdoor sky must still be bound");
                Assert.IsTrue(sky.HasProperty("_CloudPhase"));
                return sky.GetFloat("_CloudPhase");
            }

            ulong live = WorldSkyClock.CurrentLunarTicks(Game);
            float last = Phase();
            float rad = 2f * Mathf.PI / WorldSkyClock.TicksPerDay;
            Assert.AreEqual(WorldSkyClock.PhaseTicks(live) * rad, last, .001f);
            runtime.ScriptMove((-10000, 0));
            float worst = 0f;
            for (int frame = 0; frame < 360 && (Busy || !Bridge.HasValue); frame++)
            {
                yield return null;
                Assert.IsFalse(Read<bool>("_storageFault") || Game.GameOver);
                float next = Phase();
                worst = Mathf.Max(worst, Mathf.Abs(Mathf.DeltaAngle(last * Mathf.Rad2Deg, next * Mathf.Rad2Deg)) * Mathf.Deg2Rad / rad);
                last = next;
            }
            runtime.ScriptMove((0, 0));
            Assert.IsFalse(Busy);
            Assert.IsTrue(Bridge.HasValue && Bridge.Value.Returning);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var checkpoint));
            AssertReturnLanding(Bridge.Value, checkpoint);
            CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
            Assert.AreEqual(parked, Game.CurrentTick);
            Assert.AreEqual(forge, Game.Progression.Social.Forge.ProcessedTicks);
            TestContext.WriteLine($"DUSK878 before={live} after={WorldSkyClock.CurrentLunarTicks(Game)} apparentStep={worst}");
            Assert.LessOrEqual(worst, 1.05f, "The sky jumped back on the return to the village bridge");
            yield return Reopen();
            Assert.IsTrue(Bridge.HasValue && Bridge.Value.Returning);
            Assert.AreEqual(last, Phase(), .001f, "A cold restart changed the visible sky over the bridge");
        }

        // Compare the first visible westbound pose, before releasing the stick can
        // save a later walking position and conceal a skipped landing.
        internal static void AssertReturnLanding(OpenWorldPilotTransitState live, CharacterProgression checkpoint)
        {
            Assert.IsTrue(live.Returning);
            Assert.IsFalse(checkpoint.ResourceLandRoute.HasValue);
            Assert.IsTrue(checkpoint.OpenWorldPilotTransit.HasValue);
            var saved = checkpoint.OpenWorldPilotTransit.Value;
            TestContext.WriteLine($"RETURN878 length={live.LengthMm} live={live.DistanceMm} saved={saved.DistanceMm}");
            Assert.AreEqual(live.Seed, saved.Seed);
            Assert.AreEqual(live.ParkedTick, saved.ParkedTick);
            Assert.AreEqual(live.AnchorXmm, saved.AnchorXmm);
            Assert.AreEqual(live.AnchorZmm, saved.AnchorZmm);
            Assert.AreEqual(live.Returning, saved.Returning);
            Assert.AreEqual(live.LengthMm, saved.DistanceMm, "The return checkpoint must start at the Wildwood end");
            Assert.AreEqual(saved.DistanceMm, live.DistanceMm, "The return started moving before the checkpoint was shown");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Issue878WildwoodNightCannotSetTheParkedImmergruenCurfew()
        {
            yield return Approach();
            yield return HeadEast();
            yield return Until(() => Busy || Land != null, "East to Wildwood", 180);
            runtime.ScriptMove((0, 0));
            yield return Until(() => !Busy && Land != null, "Wildwood landing", 180);
            Assert.IsTrue(Land.AtReturn && Land.AtBridgeAnchor);
            ulong forge = Game.Progression.Social.Forge.ProcessedTicks;
            ulong parked = Game.CurrentTick;
            Assert.IsFalse(Game.Progression.Journey.CityLicence);
            Assert.Less(forge, 1000UL, "Expected the fresh courtyard calendar");
            Assert.IsTrue(Game.CityGateOpen && !Game.ImmergruenNight);
            Assert.AreEqual(0UL, Game.SkyDay);
            // Advance only the real Wildwood clock across midnight and a day boundary.
            // Every advance uses the same Core path as an idle expedition update.
            for (ulong i = 0; i < WorldSkyClock.TicksPerDay * 2 && WorldSkyClock.CurrentLunarTicks(Game) != 19200UL; i++)
                Land.AdvanceSkyTick();
            Assert.AreEqual(19200UL, WorldSkyClock.CurrentLunarTicks(Game));
            yield return null;
            ulong moon = WorldSkyClock.CurrentLunarTicks(Game);
            Assert.IsTrue(OpenWorldPilotGates.BlackCityTimeAllowsTravel(moon, false));
            bool night = Game.ImmergruenNight, gate = Game.CityGateOpen;
            ulong day = Game.SkyDay;
            runtime.ScriptMove((-10000, 0));
            yield return Until(() => !Busy && Bridge.HasValue, "Return onto the bridge", 180);
            runtime.ScriptMove((0, 0));
            Assert.IsTrue(Bridge.Value.Returning);
            Assert.AreEqual(parked, Game.CurrentTick);
            Assert.AreEqual(forge, Game.Progression.Social.Forge.ProcessedTicks);
            TestContext.WriteLine($"CURFEW878 forge={forge} moon={moon} day={day}->{Game.SkyDay} night={night}->{Game.ImmergruenNight} gate={gate}->{Game.CityGateOpen}");
            Assert.AreEqual(gate, Game.CityGateOpen, "The distant city gate flipped at the Wildwood exit");
            Assert.AreEqual(night, Game.ImmergruenNight);
            Assert.AreEqual(day, Game.SkyDay);
            Assert.IsTrue(gate && !night && day == 0UL);
            yield return Reopen();
            Assert.IsTrue(Bridge.HasValue && Bridge.Value.Returning && Game.CityGateOpen && !Game.ImmergruenNight);
            Assert.AreEqual(0UL, Game.SkyDay);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator WalkOutAndBackAcrossBothSeamsWithColdRestarts()
        {
            yield return Approach();
            int hunger = Game.Progression.HungerStage;
            var choice = Game.Progression.SupplyChoice;
            yield return HeadEast();
            yield return Until(() => Bridge?.DistanceMm >= 58500, "Bridge must advance on held movement", 120);
            runtime.ScriptMove((0, 0));
            yield return null;
            CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
            var saved = Bridge.Value;
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var stored));
            Assert.AreEqual(saved, stored.OpenWorldPilotTransit);
            Assert.AreEqual(saved.ParkedTick, Game.CurrentTick);

            yield return Reopen();
            yield return null;
            Assert.AreEqual(saved, Bridge);
            CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
            runtime.ScriptMove((10000, 0));
            yield return Until(() => Busy || Land != null, "Reach Wildwood on foot", 180);
            runtime.ScriptMove((0, 0));
            yield return Until(() => !Busy && Land != null, "Load authored Wildwood", 180);
            yield return null;
            Assert.AreEqual(village, SceneManager.GetActiveScene());
            Assert.IsTrue(ResidentForest && Land.AtReturn);
            Assert.IsFalse(Bridge.HasValue);
            CheckPose(OpenWorldPilotProjection.Space.WildwoodExterior);
            var route = Game.Progression.ResourceLandRoute.Value;
            Assert.AreEqual(saved.ParkedTick, route.ParkedTick);
            Assert.AreEqual(saved.Seed, route.VillageSeed);
            Assert.AreEqual(saved.AnchorXmm, route.VillageXmm);
            Assert.AreEqual(saved.AnchorZmm, route.VillageZmm);

            yield return Reopen();
            yield return Until(() => !Busy && Land != null, "Reopen at first Wildwood step", 180);
            for (int i = 0; i < 6; i++)
            {
                yield return null;
                Assert.IsTrue(Land != null && Land.AtReturn && !Busy && !Bridge.HasValue, "Idle must never send the player back");
            }
            CheckPose(OpenWorldPilotProjection.Space.WildwoodExterior);
            runtime.ScriptMove((10000, 0));
            yield return Until(() => Land == null || !Land.AtReturn, "Walk beyond the landing");
            Assert.IsNotNull(Land, "East leads into Wildwood");
            runtime.ScriptMove((-10000, 0));
            yield return Until(() => Busy || Bridge.HasValue || Land.Xmm < Land.ReturnXmm - 2600,
                "Walk west through the village gate");
            Assert.IsTrue(Busy || Bridge.HasValue, "A deliberate westbound crossing must start the return");
            yield return Until(() => !Busy && Bridge.HasValue, "Return to the bridge", 180);
            Assert.IsTrue(Bridge.Value.Returning);
            Assert.IsFalse(Forest.isLoaded || Game.Progression.ResourceLandRoute.HasValue);
            Assert.AreEqual(village, SceneManager.GetActiveScene());
            yield return null;
            CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
            yield return Until(() => !Bridge.HasValue, "Walk west to the original village", 200);
            runtime.ScriptMove((0, 0));
            Assert.AreEqual(saved.AnchorXmm, Game.PlayerXmm);
            Assert.AreEqual(saved.AnchorZmm, Game.PlayerZmm);
            for (int i = 0; i < 5; i++) yield return null;
            VillageOnly();
            CheckPose(OpenWorldPilotProjection.Space.Village);
            Assert.AreEqual(choice, Game.Progression.SupplyChoice);
            Assert.AreEqual(hunger, Game.Progression.HungerStage);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var home));
            Assert.IsFalse(home.OpenWorldPilotTransit.HasValue || home.ResourceLandRoute.HasValue);
            yield return Reopen();
            yield return null;
            VillageOnly();
            Assert.IsTrue(ResourceLandExpedition.CanDepart(Game), "Cold restart must keep the return anchor without bouncing");
            // StartVillage earned this checkpoint in world 9863. With the bridge
            // gone, the next real departure must still belong to the same world.
            Assert.AreEqual(saved.AnchorXmm, Game.PlayerXmm);
            Assert.AreEqual(saved.AnchorZmm, Game.PlayerZmm);
            yield return HeadEast();
            runtime.ScriptMove((0, 0));
            TestContext.WriteLine($"HOME878 original=9863 first={saved.Seed} next={Bridge.Value.Seed}");
            Assert.AreEqual(9863UL, saved.Seed, "Initial load ignored the saved village world");
            Assert.AreEqual(saved.Seed, Bridge.Value.Seed, "Cold return switched the village world");
        }

        // Send one unbroken physical finger sequence through the actual HUD capture.
        // No ScriptMove or interaction tap in this case. This is Editor input evidence.
        IEnumerator StickUntil(Vector2 world, Func<bool> done, string phase, int frames = 100)
        {
            for (int i = 0; i < frames && !done(); i++)
            {
                var yaw = Read<ArenaCameraRig>("_cameraRig").ViewYaw * Mathf.Deg2Rad;
                float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
                phone.Stick(Layout, new Vector2(world.x * c - world.y * s, world.x * s + world.y * c));
                phone.Commit();
                yield return null;
                Assert.IsFalse(Read<bool>("_storageFault"));
                Assert.IsTrue(phone.StickDown);
                // Inspect the frame that actually started the crossing, before
                // the next input sample can correct a missing or stale surface.
                if (Bridge.HasValue)
                {
                    var path = Read<OpenWorldPilotBridgeSurface>("_pilotBridgeSurface");
                    Assert.IsNotNull(path);
                    if (Bridge.Value.DistanceMm == 0)
                        TestContext.WriteLine($"ENTRY878 {phase} frame={Time.frameCount} active={path.Active} " +
                            $"anchor={Bridge.Value.AnchorXmm},{Bridge.Value.AnchorZmm} hero={Read<Transform>("_hero").position:F3}");
                    Assert.IsTrue(path.Active, phase + " missing bridge on frame " + i);
                    CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
                }
            }
            Assert.IsTrue(done(), phase + " at " + Game.PlayerXmm + "/" + Game.PlayerZmm + ", distance " + Bridge?.DistanceMm);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator HeldTouchCrossesGateAndCanReverseWithoutRegripping()
        {
            yield return StickUntil(Vector2.right, () => Game.PlayerXmm >= 19500, "East via floating stick");
            Assert.IsTrue(Read<ArenaHudTouchCapture>("_movementTouch").IsCaptured);
            yield return StickUntil(Vector2.up, () => Game.PlayerZmm >= -350 || Bridge.HasValue, "Turn north");
            Assert.IsTrue(ResourceLandExpedition.CanDepart(Game));
            yield return StickUntil(Vector2.right, () => Bridge.HasValue || Game.PlayerXmm > 22600, "Enter by stick", 15);
            Assert.IsTrue(Bridge.HasValue, "The held finger moved past the entrance instead of walking onto the bridge");
            yield return StickUntil(Vector2.right, () => Bridge?.DistanceMm >= 3600, "Held gesture must survive the handoff", 20);
            CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
            yield return StickUntil(Vector2.left, () => !Bridge.HasValue, "Reverse without a button", 25);
            phone.LiftAll();
            phone.Commit();
            yield return null;
            phone.Commit();
            yield return null;
            VillageOnly();
            Assert.AreEqual(0, phone.TapCount);
            Assert.IsFalse(Read<ArenaHudTouchCapture>("_movementTouch").IsCaptured);
            Assert.IsFalse(Read<ArenaHudTouchCapture>("_resourceTouch").IsCaptured);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator VillageGateSignHasAPhysicalSupportAndDoesNotSpanTheRoad()
        {
            yield return Approach();
            var sign = Read<Transform>("_resourceSign");
            Assert.IsTrue(sign != null && sign.gameObject.activeInHierarchy, "A visible sign must mark the path");
            foreach (var label in sign.GetComponentsInChildren<TextMesh>())
            {
                var box = label.GetComponent<Renderer>().bounds;
                Assert.LessOrEqual(Mathf.Max(box.size.x, box.size.z), 2.6f, "Floating text spans the gate");
                Assert.LessOrEqual(box.size.y, .55f, "This is a waypost, not an overhead headline");
            }
            Assert.IsTrue(sign.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled &&
                r.GetComponent<TextMesh>() == null && r.bounds.size.y > .45f && r.bounds.min.y <= .2f),
                "A text-only marker floats above the road. Place the sign on a grounded support.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator UncollectedSupplyStopsTheWalkAndExplainsWhy()
        {
            yield return Approach();
            // The seeded bag is a test arrangement, never a claimed combat drop.
            var bag = (SupplyBag)typeof(LootCatalog).GetMethod("Supply", Hidden).Invoke(LootCatalog.Version2,
                new object[] { 9863UL, BigInteger.One, Game.CurrentTick, 1, 0, BigInteger.One, 0 });
            Assert.IsNotNull(bag);
            typeof(SupplyDrops).GetMethod("Add", Hidden).Invoke(Game.Progression.Supplies,
                new object[] { bag, Game.PlayerXmm, Game.PlayerZmm });
            Assert.IsTrue(Game.LootOnGround);
            Assert.IsFalse(ResourceLandExpedition.CanDepart(Game));
            runtime.ScriptMove((10000, 0));
            for (int i = 0; i < 5; i++) yield return null;
            VillageOnly();
            Assert.AreSame(bag, Game.GroundSupplies.Single().Bag);
            StringAssert.IsMatch("(?i)(Beute|Vorr[aä]te|einsammeln|aufheben)", Read<string>("_message"),
                "A blocked entrance must explain the outstanding loot");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator MenuAndStorageReadbackFailureCannotStartTravel()
        {
            yield return Approach();
            var tick = Game.CurrentTick;
            runtime.OpenMenu(0);
            runtime.ScriptMove((10000, 0));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(runtime.MenuOpen);
            Assert.AreEqual(tick, Game.CurrentTick);
            VillageOnly();
            runtime.ScriptMove((0, 0));
            runtime.CloseMenu();
            yield return null;
            string primary = PlayerPrefs.GetString(Key), backup = PlayerPrefs.GetString(Key + "_backup");
            LogAssert.Expect(LogType.Error, "ARPG character save readback failed; no further overwrites allowed.");
            typeof(ArenaRuntime).GetMethod("WriteCharacterCheckpoint", Hidden).Invoke(runtime,
                new object[] { Game.Progression, "invalid QA checkpoint" });
            Assert.IsTrue(Read<bool>("_storageFault"));
            runtime.ScriptMove((10000, 0));
            for (int i = 0; i < 5; i++) yield return null;
            VillageOnly();
            Assert.AreEqual(primary, PlayerPrefs.GetString(Key));
            Assert.AreEqual(backup, PlayerPrefs.GetString(Key + "_backup"));
            Assert.IsTrue(Read<GameObject>("_hudFault").activeInHierarchy);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator DefeatAtGateRequiresRestartAndLeavesRouteClosed()
        {
            yield return Approach();
            var before = Game;
            typeof(ArenaSimulation).GetMethod("ApplyEnvironmentalDamage", Hidden).Invoke(Game, new object[] { 100000 });
            Assert.IsTrue(Game.GameOver);
            runtime.ScriptMove((10000, 0));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(ResourceLandExpedition.CanDepart(Game));
            VillageOnly();
            runtime.ScriptMove(null);
            phone.Tap(Layout, Layout.RestartRect.center);
            phone.Commit();
            yield return null;
            phone.Commit();
            yield return null;
            Assert.AreNotSame(before, Game);
            Assert.IsFalse(Game.GameOver);
            VillageOnly();
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator EnteringTheSmithyDoesNotOfferOutdoorTravel()
        {
            // Complete is the Core fixture for a standing house. Walk to its north door.
            typeof(VillageBuildingState).GetMethod("Complete", Hidden).Invoke(Game.Progression.Houses,
                new object[] { VillagePlace.Smithy });
            runtime.ScriptMove((0, 10000));
            yield return Until(() => Game.PlayerZmm >= 16500, "Approach door from north");
            runtime.ScriptMove((10000, 0));
            yield return Until(() => Game.PlayerXmm >= VillagePlaceLayout.LeaveXmm(VillagePlace.Smithy) - 350,
                "Align with the smithy door");
            runtime.ScriptMove((0, -10000));
            yield return Until(() => Game.InsidePlace != VillagePlace.None, "Enter smithy through its door");
            runtime.ScriptMove((10000, 0));
            for (int i = 0; i < 5; i++) yield return null;
            VillageOnly();
            Assert.AreEqual(VillagePlace.Smithy, Game.InsidePlace);
            Assert.IsFalse(ResourceLandExpedition.CanDepart(Game));
            Assert.IsFalse(OpenWorldPilotProjection.Capture(Game).HasWorldPose);
        }
    }
}
#endif
