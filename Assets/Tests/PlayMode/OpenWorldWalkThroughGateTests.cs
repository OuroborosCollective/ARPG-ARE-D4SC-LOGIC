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
        static Scene Forest => SceneManager.GetSceneByPath(Zone);
        ArenaHudLayout Layout => new ArenaHudLayout(1280, 800, new Rect(0, 0, 1280, 800),
            Game.CombatV2, Game.CombatV2 && Game.Progression.Healing.Learned);

        void Open()
        {
            Assert.IsTrue(SceneManager.SetActiveScene(village));
            var host = new GameObject("ARE walk-through entrance QA");
            host.SetActive(false);
            runtime = host.AddComponent<ArenaRuntime>();
            typeof(ArenaRuntime).GetField("EditorTestSaveKey", Hidden).SetValue(runtime, Slot);
            host.SetActive(true);
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.Contains(Key, Keys);
        }

        [UnitySetUp]
        public IEnumerator StartVillage()
        {
            oldSaves = null;
            Assert.IsFalse(Forest.isLoaded, "Do not touch an existing Wildwood session.");
            Assert.GreaterOrEqual(SceneUtility.GetBuildIndexByScenePath(Zone), 0);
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

        IEnumerator Reopen()
        {
            Assert.IsFalse(Busy);
            Object.DestroyImmediate(runtime.gameObject);
            runtime = null;
            float end = Time.realtimeSinceStartup + 150f;
            do { yield return null; } while (Forest.isLoaded && Time.realtimeSinceStartup < end);
            Assert.IsFalse(Forest.isLoaded);
            Open();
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
            Assert.AreEqual(Forest, SceneManager.GetActiveScene());
            Assert.IsTrue(Forest.isLoaded && Land.AtReturn);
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
