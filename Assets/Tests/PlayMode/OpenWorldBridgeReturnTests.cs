#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        // Use the original save on the Reisewald side. The first idle frame
        // enters the city connector, so start the touch before that frame.
        IEnumerator EnterCityConnector879(bool hold)
        {
            var save = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Tests/PlayMode/OpenWorldImmergruenFixture/actual-original-road-city-gate.txt");
            Assert.IsNotNull(save);
            Object.DestroyImmediate(runtime.gameObject);
            runtime = null;
            PlayerPrefs.SetString(Slot, save.text);
            PlayerPrefs.Save();
            Open();
            Assert.IsTrue(Game.InJourney && !Game.InImmergruen);
            if (hold) HubTouch878(Vector2.zero);
            yield return null;
            for (int i = 0; i < 10 && !Game.Progression.PilotCityTransit.HasValue; i++)
            {
                if (hold) HubTouch878(Vector2.up);
                yield return null;
            }
            Assert.IsTrue(Game.Progression.PilotCityTransit.HasValue, "Expected authored city entrance");
            Assert.IsFalse(Read<bool>("_storageFault"));
        }

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878SavedNorthWalkRestoresTheParkedVillageSeed()
        {
            // This original Act 10 visit predates the health checkpoint. Its village
            // was parked with a different seed than the fresh-run default.
            var save = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Tests/PlayMode/HiddenFjordFixture/actual-station-seam.txt");
            Assert.IsNotNull(save);
            Object.DestroyImmediate(runtime.gameObject);
            runtime = null;
            PlayerPrefs.SetString(Slot, save.text);
            PlayerPrefs.Save();
            Open();
            Assert.IsTrue(Game.InAschenzoll && Game.Progression.PilotNorthVisit.HasValue);
            var source = Game.Progression.PilotNorthVisit.Value.Source;
            Assert.AreEqual(71UL, source.VillageSeed);
            Assert.IsFalse(Game.CanBeginPilotNorthReturn);

            // Replay the walk around the western shore. Keep the final approach
            // and the return handoff in the running player loop.
            Game.SetMoveInput(0, -10000);
            for (int i = 0; i < 48; i++) Game.Step();
            Game.SetMoveInput(10000, 0);
            for (int i = 0; i < 21; i++) Game.Step();
            Assert.IsTrue(Game.InAschenzoll && !Game.GameOver);
            Assert.IsFalse(Game.CanBeginPilotNorthReturn);
            runtime.ScriptMove((0, -10000));
            yield return Until(() => Game.Progression.PilotNorthVisit?.Returning == true,
                "Walk through the south end of Aschenzoll");
            runtime.ScriptMove((0, 0));
            yield return null;
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.IsTrue(Game.Progression.PilotNorthVisit.Value.Returning);
            Game.SetMoveInput(0, -10000);
            for (int i = 0; i < 900 && Game.Progression.PilotNorthVisit.Value.DistanceMm > 0; i++)
                Game.Step();
            Assert.AreEqual(0L, Game.Progression.PilotNorthVisit.Value.DistanceMm);
            ulong moon = WorldSkyClock.CurrentLunarTicks(Game);
            TestContext.WriteLine($"NORTH878 parked={source.VillageSeed} active={Game.Progression.HealthCheckpointSeedOr(0)} moon={moon}");
            yield return null;
            yield return Until(() => !Busy, "Commit Wildwood return", 180f);
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.IsNotNull(Land, "The end of the return path must rebind the original Wildwood");
            Assert.IsTrue(Forest.isLoaded && !Game.Progression.PilotNorthVisit.HasValue);
            Assert.AreEqual(source.VillageSeed, Game.Progression.ResourceLandRoute.Value.VillageSeed);
            Assert.AreEqual(source.ParkedTick, Game.CurrentTick);
            Assert.AreEqual(source.Xmm, Land.Xmm);
            Assert.AreEqual(source.Zmm, Land.Zmm);
            Assert.Less(WorldSkyClock.LunarTicks(WorldSkyClock.CurrentLunarTicks(Game) +
                WorldSkyClock.TicksPerLunarCycle - moon), 30UL);
            yield return Reopen();
            yield return Until(() => Land != null && !Busy, "Reopen the returned Wildwood", 180f);
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.AreEqual(source.VillageSeed, Game.Progression.ResourceLandRoute.Value.VillageSeed);
            Assert.AreEqual(source.Xmm, Land.Xmm);
            Assert.AreEqual(source.Zmm, Land.Zmm);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Issue879CityConnectorRetainsHeldFingerOnEntryAndReversal()
        {
            yield return EnterCityConnector879(true);
            var local = Read<ArenaHudTouchCapture>("_movementTouch");
            var transit = Read<ArenaHudTouchCapture>("_resourceTouch");
            int finger = phone.GetTouch(0).fingerId;
            Assert.IsFalse(local.IsCaptured);
            Assert.AreEqual(finger, transit.FingerId);
            var origin = transit.Origin;
            long before = Game.Progression.PilotCityTransit.Value.DistanceMm;
            yield return StickUntil(Vector2.up, () => Game.Progression.PilotCityTransit.Value.DistanceMm > before,
                "Same finger advances through the city gate", 8);
            var knob = Read<RectTransform>("_hudStickKnob");
            Assert.Less(Vector2.Distance(knob.anchoredPosition, transit.Direction * ArenaHudLayout.StickRadius * .62f),
                .01f, "Travel stick must display the captured direction");
            yield return StickUntil(Vector2.down, () => !Game.Progression.PilotCityTransit.HasValue,
                "Reverse at the gate without lifting", 24);
            Assert.AreEqual(finger, local.FingerId);
            Assert.AreEqual(origin, local.Origin);
            Assert.IsFalse(transit.IsCaptured);
            phone.LiftAll();
            phone.Commit();
            yield return null;
            Assert.IsFalse(local.IsCaptured || transit.IsCaptured);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Issue879CityDiagnosticUsesTheRenderedOriginAndStillDetectsDrift()
        {
            yield return EnterCityConnector879(false);
            yield return null;
            var pose = OpenWorldPilotProjection.Capture(Game);
            Assert.AreEqual(OpenWorldPilotProjection.Space.CityTransit, pose.Location);
            var hero = Read<Transform>("_hero");
            var surface = Read<OpenWorldPilotCitySurface>("_pilotCitySurface");
            var expected = surface.LocalFromWorld(new Vector3(pose.WorldXmm * .001f, surface.Origin.y, pose.WorldZmm * .001f));
            Assert.AreEqual(expected.x, hero.position.x, .002f);
            Assert.AreEqual(expected.z, hero.position.z, .002f);
            var node = Read<NeuroWaechter>("_neuro").Node(NeuroWaechter.Anzeige);
            var observe = typeof(ArenaRuntime).GetMethod("UpdateNeuroWaechter", Hidden);
            for (int i = 0; i < NeuroWaechter.FailEvidence; i++) observe.Invoke(runtime, null);
            Assert.AreEqual(0, node.Evidenz, "A floating origin must not count as drift");
            var original = hero.position;
            try
            {
                hero.position += Vector3.right * 2.9f;
                observe.Invoke(runtime, null);
                Assert.AreEqual(1, node.Evidenz);
            }
            finally { hero.position = original; }
            observe.Invoke(runtime, null);
            Assert.AreEqual(0, node.Evidenz);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Issue879CityRoutesInventoryTapWithoutMoving()
        {
            yield return EnterCityConnector879(false);
            long distance = Game.Progression.PilotCityTransit.Value.DistanceMm;
            phone.Tap(Layout, Layout.MenuButtonRect(1).center);
            phone.Commit();
            yield return null;
            Assert.IsTrue(runtime.MenuOpen);
            Assert.AreEqual(1, runtime.MenuTab);
            phone.Commit();
            yield return null;
            Assert.AreEqual(distance, Game.Progression.PilotCityTransit.Value.DistanceMm);
            runtime.CloseMenu();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Issue879BridgeRoutesInventoryTapWithoutMoving()
        {
            yield return Approach();
            yield return PressGateKey();
            Assert.IsTrue(Bridge.HasValue);
            long distance = Bridge.Value.DistanceMm;
            phone.Tap(Layout, Layout.MenuButtonRect(1).center);
            phone.Commit();
            yield return null;
            Assert.IsTrue(runtime.MenuOpen);
            Assert.AreEqual(1, runtime.MenuTab);
            phone.Commit();
            yield return null;
            Assert.AreEqual(distance, Bridge.Value.DistanceMm);
            runtime.CloseMenu();
        }

        // Independent legacy control. Driving the supported keyboard binding for
        // setup keeps these cases reachable even when automatic entry is broken.
        sealed class GateKey : IPlayerDevice
        {
            public bool GetKey(KeyCode key) => key == KeyCode.J;
            public bool GetKeyDown(KeyCode key) => key == KeyCode.J;
            public bool GetMouseButton(int button) => false;
            public bool GetMouseButtonDown(int button) => false;
            public Vector3 MousePosition => Vector3.zero;
            public Vector2 MouseScrollDelta => Vector2.zero;
            public int TouchCount => 0;
            public Touch GetTouch(int index) => throw new System.ArgumentOutOfRangeException(nameof(index));
        }

        IEnumerator PressGateKey()
        {
            PlayerDevice.Scripted = new GateKey();
            try { yield return null; }
            finally { PlayerDevice.Scripted = phone; }
        }

        IEnumerator ReachLandingByLegacyInput()
        {
            yield return Approach();
            yield return PressGateKey();
            Assert.IsTrue(Bridge.HasValue, "Keyboard compatibility at the village gate");
            runtime.ScriptMove((10000, 0));
            yield return Until(() => Busy || Land != null, "Walk the full connector", 250);
            runtime.ScriptMove((0, 0));
            yield return Until(() => !Busy && Land != null, "Wait for Wildwood", 180);
            yield return null;
            Assert.IsTrue(Land.AtReturn);
            CheckPose(OpenWorldPilotProjection.Space.WildwoodExterior);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator LivePoseMonitorComparesBridgeHeroWithTransitInsteadOfParkedVillage()
        {
            yield return Approach();
            yield return PressGateKey();
            Assert.IsTrue(Bridge.HasValue);
            runtime.ScriptMove((10000, 0));
            yield return Until(() => Bridge?.DistanceMm >= 10000, "Walk ten metres away from the village anchor");
            runtime.ScriptMove((0, 0));
            for (int i = 0; i < NeuroWaechter.WarnEvidence + 2; i++) yield return null;
            CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
            var probe = Read<NeuroWaechter>("_neuro");
            var node = probe.Node(NeuroWaechter.Anzeige);
            var p = OpenWorldPilotProjection.Capture(Game);
            Assert.Greater(p.WorldXmm - Game.PlayerXmm, 9000L);
            Assert.AreEqual(0, node.Evidenz, "A correctly projected hero is being compared to his parked village pose: " + node.Nachricht);
            Assert.AreEqual(NeuroZustand.Ok, node.Zustand);

            // Negative control for the meter. An actual 2.9 m offset still counts,
            // and the next observed good frame must actively clear the evidence.
            var hero = Read<Transform>("_hero").position;
            probe.ObservePresentation(p.WorldXmm * .001f, p.WorldZmm * .001f, hero.x + 2.9f, hero.z);
            Assert.AreEqual(1, node.Evidenz);
            yield return null;
            Assert.AreEqual(0, node.Evidenz, "The bridge must keep reporting live frames");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator WildwoodWestboundTouchStartsReturnButIdleAndEastDoNot()
        {
            yield return ReachLandingByLegacyInput();
            runtime.ScriptMove(null);
            for (int i = 0; i < 6; i++)
            {
                yield return null;
                Assert.IsTrue(Land != null && !Busy && !Bridge.HasValue && Land.AtReturn);
            }
            yield return StickUntil(Vector2.right, () => Land == null || !Land.AtReturn, "Walk away from the return", 25);
            Assert.IsNotNull(Land);
            yield return StickUntil(Vector2.left, () => Busy || Bridge.HasValue || Land.Xmm < Land.ReturnXmm - 2600,
                "Walk west across the return radius", 30);
            Assert.IsTrue(Busy || Bridge.HasValue, "Walking back to the village still requires a separate action");
            yield return Until(() => !Busy && Bridge.HasValue, "Walk back from Wildwood", 180);
            Assert.IsTrue(Bridge.Value.Returning);
            Assert.IsNull(Land);
            yield return StickUntil(Vector2.left, () => Bridge.Value.LengthMm - Bridge.Value.DistanceMm >= 2400,
                "Westward stick must survive unloading the forest", 20);
            CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator OutdoorReturnKeepsTheWorldCameraVisibleBehindTheHud()
        {
            yield return ReachLandingByLegacyInput();
            yield return PressGateKey();
            yield return Until(() => !Busy && Bridge.HasValue, "Legacy return", 180);
            Assert.IsTrue(Bridge.Value.Returning);
            runtime.ScriptMove((-10000, 0));
            var camera = Read<Camera>("_camera");
            for (int frame = 0; frame < 12; frame++)
            {
                yield return null;
                Assert.IsTrue(camera.isActiveAndEnabled);
                Assert.AreNotEqual(0, camera.cullingMask);
                Assert.IsTrue(Bridge.HasValue && !Forest.isLoaded);
                CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
            }
        }
    }
}
#endif
