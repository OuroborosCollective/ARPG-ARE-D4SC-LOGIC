#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    // Watch positions submitted to the gameplay camera at the one-tick test cadence.
    // Comparing only Core poses misses a dropped interpolation sample on either shore.
    internal sealed class ExteriorStride878
    {
        // Four binary32 ULPs at the far landing (197 m), in millimetres.
        const double RoundingMm = .062;
        double _x, _z;
        int _previous = -1;
        public int FirstFrame { get; private set; } = -1;
        public int LastFrame => _previous;
        public int Samples { get; private set; }
        public int Gaps { get; private set; }
        public int Overshoots { get; private set; }
        public int PeakFrame { get; private set; } = -1;
        public double PeakMm { get; private set; }

        public void Observe(int frame, float x, float z, long limitMm)
        {
            if (frame == _previous) return; // SRP and the legacy callback may report the same submission.
            if (Samples == 0) FirstFrame = frame;
            if (Samples > 0)
            {
                if (frame != _previous + 1) Gaps++;
                double dx = x - _x, dz = z - _z;
                double mm = System.Math.Sqrt(dx * dx + dz * dz) * 1000;
                if (!(mm <= limitMm + RoundingMm)) Overshoots++;
                if (mm > PeakMm) { PeakMm = mm; PeakFrame = frame; }
            }
            _previous = frame;
            _x = x;
            _z = z;
            Samples++;
        }

        public override string ToString() =>
            $"samples={Samples} gaps={Gaps} over={Overshoots} worstFrame={PeakFrame} maxXZmm={PeakMm:F4}";
    }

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
            Assert.IsTrue(ResidentForest && !Game.Progression.PilotNorthVisit.HasValue);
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
            Assert.AreEqual(expected.x, hero.localPosition.x, .002f);
            Assert.AreEqual(expected.z, hero.localPosition.z, .002f);
            Assert.AreEqual(pose.WorldXmm * .001f, hero.position.x, .002f);
            Assert.AreEqual(pose.WorldZmm * .001f, hero.position.z, .002f);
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
            readonly KeyCode _pressed;
            readonly bool _holdWest;
            public GateKey(KeyCode pressed = KeyCode.J, bool holdWest = false)
            {
                _pressed = pressed;
                _holdWest = holdWest;
            }
            public bool GetKey(KeyCode key) => key == _pressed || (_holdWest && key == KeyCode.A);
            public bool GetKeyDown(KeyCode key) => key == _pressed;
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

        // Stage a real checkpoint by walking around the house, then reopen.
        // The final approach and the crossing use only the normal touch loop.
        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878HeldDepartureRendersTheLastVillageStepBeforeTheBridge()
        {
            yield return ReopenVillageApproach878();
            yield return ObserveBridgeEntry(fromForest: false);
        }

        IEnumerator ReopenVillageApproach878()
        {
            Assert.IsTrue(CharacterProgression.TryLoad(Game.Progression.SaveString(), out var profile));
            var source = new ArenaSimulation(9863, profile);
            void Walk(long x, long z) { source.SetMoveInput(x, z); source.Step(); }
            for (int i = 0; i < 50 && source.PlayerXmm < 19500; i++) Walk(10000, 0);
            for (int i = 0; i < 50 && source.PlayerZmm < 1400; i++) Walk(0, 10000);
            for (int i = 0; i < 16 && source.PlayerXmm > 15000; i++) Walk(-10000, 0);
            Walk(0, 0);
            Walk(0, 0);
            Assert.That(source.PlayerZmm, Is.InRange(1400L, 2200L));
            Assert.That(source.PlayerXmm, Is.InRange(14300L, 15000L));
            PlayerPrefs.SetString(Key, source.SaveHealthCheckpoint());
            PlayerPrefs.Save();
            yield return Reopen();
            VillageOnly();
            Assert.AreEqual(source.PlayerXmm, Game.PlayerXmm);
            Assert.AreEqual(source.PlayerZmm, Game.PlayerZmm);
            Assert.IsFalse(ResourceLandExpedition.CanDepart(Game));
        }

        // Start from a genuine cold checkpoint. The full route separately
        // covers the outward trip, this test isolates a single held reversal.
        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878HeldReturnRendersTheLastWildwoodStepBeforeTheBridge()
        {
            yield return ReopenWildwoodLanding878();
            yield return ObserveBridgeEntry(fromForest: true);
        }

        IEnumerator ReopenWildwoodLanding878()
        {
            Assert.IsTrue(CharacterProgression.TryLoad(Game.Progression.SaveString(), out var profile));
            var source = new ArenaSimulation(9863, profile);
            void Walk(long x, long z) { source.SetMoveInput(x, z); source.Step(); }
            for (int i = 0; i < 50 && source.PlayerXmm < 19500; i++) Walk(10000, 0);
            for (int i = 0; i < 50 && !ResourceLandExpedition.CanDepart(source); i++) Walk(0, 10000);
            Assert.IsTrue(OpenWorldPilotBridge.TryBeginDeparture(source), "Reach the real east passage");
            for (int i = 0; i < 410; i++)
            {
                var state = source.Progression.OpenWorldPilotTransit.Value;
                if (state.DistanceMm == state.LengthMm) break;
                Walk(10000, 0);
            }
            var landing = new ResourceLandExpedition(Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood").bytes, true);
            Assert.IsTrue(OpenWorldPilotBridge.TryCompleteDeparture(source, landing) && landing.AtBridgeAnchor);
            PlayerPrefs.SetString(Key, source.SaveHealthCheckpoint());
            PlayerPrefs.Save();
            yield return Reopen();
            yield return Until(() => !Busy && Land != null, "Reopen the Wildwood landing", 180);
            Assert.IsTrue(ResidentForest && Land.AtBridgeAnchor && !Bridge.HasValue);
        }

        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878PauseAtVillageEdgeDoesNotSpendThePendingBridgeStep()
        {
            yield return ReopenVillageApproach878();
            yield return StickUntil(Vector2.right, () => ResourceLandExpedition.CanDepart(Game) || Bridge.HasValue,
                "Reach the first eligible village tick", 16);
            VillageOnly();
            Assert.IsTrue(ResourceLandExpedition.CanDepart(Game));
            yield return InterruptAtShore878(false);
            yield return StickUntil(Vector2.right, () => Bridge.HasValue, "Fresh east input after reopening", 8);
            Assert.IsFalse(Bridge.Value.Returning);
        }

        [UnityTest, Timeout(540000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878FocusLossAtWildwoodEdgeDoesNotSpendThePendingBridgeStep()
        {
            yield return ReopenWildwoodLanding878();
            yield return StickUntil(Vector2.right, () => !Land.AtReturn, "Step clear of the return", 30);
            yield return StickUntil(Vector2.left, () => Bridge.HasValue || (Land != null && Land.AtBridgeAnchor),
                "Walk back to the Wildwood anchor", 30);
            Assert.IsTrue(!Bridge.HasValue && Land != null && Land.AtBridgeAnchor && ResidentForest);
            yield return InterruptAtShore878(true);
            yield return StickUntil(Vector2.left, () => Bridge.HasValue, "Fresh west input after reopening", 8);
            Assert.IsTrue(Bridge.Value.Returning);
        }

        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878VillageShoreHonoursInventoryBeforeCrossing()
        {
            yield return ReopenVillageApproach878();
            yield return StickUntil(Vector2.right, () => ResourceLandExpedition.CanDepart(Game) || Bridge.HasValue,
                "Reach the first eligible village tick", 16);
            VillageOnly();
            Assert.IsNotNull(Read<object>("_villageBridgeStep"));
            ulong tick = Game.CurrentTick;
            PlayerDevice.Scripted = new GateKey(KeyCode.I);
            try { yield return null; }
            finally { PlayerDevice.Scripted = phone; }
            Assert.IsTrue(runtime.MenuOpen);
            Assert.AreEqual(1, runtime.MenuTab);
            Assert.AreEqual(tick, Game.CurrentTick);
            Assert.IsFalse(Bridge.HasValue || Busy);
            phone.LiftAll();
            phone.Commit();
            yield return null;
            runtime.CloseMenu();
        }

        [UnityTest, Timeout(540000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878WildwoodShoreHonoursInventoryBeforeCrossing()
        {
            yield return ReopenWildwoodLanding878();
            yield return StickUntil(Vector2.right, () => !Land.AtReturn, "Leave the return anchor", 30);
            yield return StickUntil(Vector2.left, () => Bridge.HasValue || (Land != null && Land.AtBridgeAnchor),
                "Reach the pending Wildwood step", 30);
            var land = Land;
            Assert.IsTrue(land != null && Busy && !Bridge.HasValue);
            Assert.AreSame(land, Read<ResourceLandExpedition>("_forestBridgeStep"));
            ulong tick = Game.CurrentTick, sky = land.SkyTicks;
            string checkpoint = PlayerPrefs.GetString(Key);
            phone.LiftAll();
            phone.Commit();
            try
            {
                PlayerDevice.Scripted = new GateKey(KeyCode.I, holdWest: true);
                for (int frame = 0; frame < 3; frame++)
                {
                    yield return null;
                    Assert.IsTrue(runtime.MenuOpen, "Inventory owns the deferred and following frames");
                    Assert.AreEqual(1, runtime.MenuTab);
                    Assert.IsTrue(Read<Canvas>("_menuCanvas").isActiveAndEnabled);
                    Assert.IsFalse(Bridge.HasValue || Busy || Read<bool>("_pilotReturnRequested"));
                    Assert.IsNull(Read<ResourceLandExpedition>("_forestBridgeStep"));
                    Assert.AreSame(land, Land);
                    Assert.AreEqual(tick, Game.CurrentTick);
                    Assert.AreEqual(sky, land.SkyTicks);
                    Assert.IsTrue(checkpoint == PlayerPrefs.GetString(Key), "A paused crossing must not write");
                    PlayerDevice.Scripted = new GateKey(KeyCode.A);
                }
                PlayerDevice.Scripted = new GateKey(KeyCode.Escape, holdWest: true);
                yield return null;
                Assert.IsFalse(runtime.MenuOpen || Busy || Bridge.HasValue);
                Assert.AreEqual(sky, land.SkyTicks);
            }
            finally { PlayerDevice.Scripted = phone; }
            yield return null;
            Assert.IsTrue(Land == land && land.AtBridgeAnchor && !Bridge.HasValue);
            yield return StickUntil(Vector2.left, () => Bridge.HasValue, "Fresh west input after inventory", 12);
            Assert.IsTrue(Bridge.Value.Returning);
        }

        [UnityTest, Timeout(540000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878FailedWildwoodRecoveryUsesTheVillageGate()
        {
            yield return ReopenWildwoodLanding878();
            var hero = Read<Transform>("_hero");
            var camera = Read<Camera>("_camera");
            var forest = hero.position;
            var gate = Read<Vector3>("_resourceDeparturePosition");
            Assert.Greater(Vector3.Distance(forest, gate), 100f, "The two poses must be distinguishable");
            var health = Game.PlayerHealth;
            var probe = typeof(ArenaRuntime).GetField("_resourceBeforeBindFaultForTests",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.IsNotNull(probe);
            Assert.IsNull(probe.GetValue(null));
            const string label = "QA interrupted resident Wildwood recovery";
            int attempts = 0;
            var release = typeof(ArenaRuntime).GetMethod("ReleaseOutdoorWildwood", Hidden);
            Assert.IsNotNull(release);
            release.Invoke(runtime, null);
            yield return null;
            Assert.IsTrue(Land == null && !Busy && Read<bool>("_resourceRequested"));
            Assert.LessOrEqual(Vector3.Distance(forest, hero.position), .00025f, "Retain the visible forest during recovery");
            Assert.IsTrue(Game.Progression.ResourceLandRoute.HasValue);
            var priorTarget = camera.targetTexture;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            int firstReady = -1, firstRender = -1;
            float distance = float.PositiveInfinity;
            Vector3 view = default;
            void Observe(Camera lens)
            {
                if (lens != camera || lens.targetTexture != target || firstRender >= 0 || attempts == 0 ||
                    Game.Progression.ResourceLandRoute.HasValue || !Game.IsVillage) return;
                firstRender = Time.frameCount;
                distance = Vector3.Distance(gate, hero.position);
                view = lens.WorldToViewportPoint(hero.position);
            }
            void Submitted(UnityEngine.Rendering.ScriptableRenderContext context, Camera lens) => Observe(lens);
            camera.targetTexture = target;
            Camera.onPostRender += Observe;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Submitted;
            try
            {
                probe.SetValue(null, (System.Action)(() => { attempts++; throw new System.InvalidOperationException(label); }));
                LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(label));
                for (int frame = 0; frame < 90 && (attempts == 0 || Busy || firstRender < 0 || firstReady < 0); frame++)
                {
                    yield return null;
                    if (firstReady < 0 && attempts != 0 && !Game.Progression.ResourceLandRoute.HasValue && Game.IsVillage)
                        firstReady = Time.frameCount;
                }
            }
            finally
            {
                probe.SetValue(null, null);
                Camera.onPostRender -= Observe;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Submitted;
                camera.targetTexture = priorTarget;
                RenderTexture.ReleaseTemporary(target);
            }
            TestContext.WriteLine($"rollback878 ready={firstReady} rendered={firstRender} distanceMm={distance * 1000f:F3} view={view}");
            Assert.IsTrue(firstReady >= 0 && firstRender >= 0 && firstRender <= firstReady,
                "Missing first gameplay camera frame after failed recovery");
            Assert.LessOrEqual(distance, .025f, "First visible village pose after failure");
            Assert.IsTrue(view.z > camera.nearClipPlane && view.x > 0 && view.x < 1 && view.y > 0 && view.y < 1,
                "The camera must follow the village fallback immediately");
            Assert.AreEqual(1, attempts);
            VillageOnly();
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.AreEqual(health, Game.PlayerHealth);
            Assert.AreSame(hero, Read<Transform>("_hero"));
            Assert.AreSame(camera, Read<Camera>("_camera"));
            Assert.AreEqual(village, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Assert.LessOrEqual(Vector3.Distance(gate, Read<Vector3>("_resourceDeparturePosition")), .025f);
            CheckPose(OpenWorldPilotProjection.Space.Village);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key),
                Read<JourneyMapCatalog>("_journeyMaps"), out var saved));
            Assert.IsFalse(saved.ResourceLandRoute.HasValue || saved.OpenWorldPilotTransit.HasValue);
            Assert.AreEqual(Game.Progression.SaveString(), saved.SaveString());
        }

        [UnityTest, Timeout(540000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878PendingForestStepSurvivesOutdoorContentLoss() =>
            RestorePendingForestStep878("ReleaseOutdoorWildwood");

        [UnityTest, Timeout(540000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878PendingForestStepSurvivesGuardViewLoss() =>
            RestorePendingForestStep878("ReleaseWildwoodViews");

        IEnumerator RestorePendingForestStep878(string release)
        {
            yield return ReopenWildwoodLanding878();
            yield return StickUntil(Vector2.right, () => !Land.AtReturn, "Leave the forest landing", 30);
            yield return StickUntil(Vector2.left, () => Bridge.HasValue || (Land != null && Land.AtBridgeAnchor),
                "Last live Wildwood step", 30);
            var before = Land;
            Assert.IsTrue(before != null && before.AtBridgeAnchor && Busy && !Bridge.HasValue);
            Assert.AreSame(before, Read<ResourceLandExpedition>("_forestBridgeStep"));
            var hero = Read<Transform>("_hero");
            var camera = Read<Camera>("_camera");
            var from = hero.position;
            var core = Game;
            var anchored = OpenWorldPilotProjection.Capture(core);
            long x = before.Xmm, z = before.Zmm;
            ulong sky = before.SkyTicks, tick = core.CurrentTick;
            var hp = core.PlayerHealth;
            var checkpoint = PlayerPrefs.GetString(Key);
            var method = typeof(ArenaRuntime).GetMethod(release, Hidden);
            Assert.IsNotNull(method);
            // Exercise the real disposal path, with no fabricated scene, route or tick.
            method.Invoke(runtime, null);
            phone.LiftAll();
            phone.Commit();
            yield return null;
            Assert.AreSame(before, Land);
            Assert.IsTrue(!Busy && !Bridge.HasValue && !Read<bool>("_storageFault"));
            Assert.IsNull(Read<ResourceLandExpedition>("_forestBridgeStep"));
            Assert.IsFalse(Read<bool>("_pilotReturnRequested"));
            Assert.AreEqual(sky, before.SkyTicks);
            Assert.IsTrue(checkpoint == PlayerPrefs.GetString(Key), "No save on an invalid presentation frame");
            Assert.LessOrEqual(Vector3.Distance(from, hero.position), .00025f, "Do not present a stale step");
            if (release == "ReleaseOutdoorWildwood") Assert.IsNull(Read<object>("_outdoorWildwood"));
            else Assert.IsNull(Read<Transform>("_wildwoodActorRoot"));
            // Let the ordinary recovery owner suspend the real expedition on the next poll.
            yield return null;
            Assert.IsNull(Land, "Lost views must not leave the return permanently busy");
            Assert.IsTrue(Read<bool>("_resourceRequested") && !Busy && !Bridge.HasValue);
            Assert.LessOrEqual(Vector3.Distance(from, hero.position), .00025f, "No village flash during recovery");
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key),
                Read<JourneyMapCatalog>("_journeyMaps"), out var saved));
            Assert.IsTrue(saved.ResourceLandRoute.HasValue && !saved.OpenWorldPilotTransit.HasValue);
            Assert.AreEqual(x, saved.ResourceLandRoute.Value.Xmm);
            Assert.AreEqual(z, saved.ResourceLandRoute.Value.Zmm);
            for (int frame = 0; frame < 90 && (Busy || Land == null); frame++)
            {
                yield return null;
                Assert.IsFalse(Read<bool>("_storageFault"));
                Assert.AreEqual(village, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                Assert.AreSame(hero, Read<Transform>("_hero"));
                Assert.AreSame(camera, Read<Camera>("_camera"));
                Assert.LessOrEqual(Vector3.Distance(from, hero.position), .7f, "No excursion to the parked village");
            }
            Assert.IsTrue(!Busy && Land != null && Land.AtBridgeAnchor && ResidentForest);
            Assert.AreNotSame(before, Land);
            Assert.AreSame(core, Game);
            Assert.IsNotNull(Read<Transform>("_wildwoodActorRoot"));
            Assert.AreEqual(sky, Land.SkyTicks);
            Assert.AreEqual(tick, Game.CurrentTick);
            Assert.AreEqual(hp, Game.PlayerHealth);
            var restored = OpenWorldPilotProjection.Capture(Game);
            Assert.IsTrue(anchored.HasWorldPose && restored.HasWorldPose && restored.Location == anchored.Location);
            Assert.AreEqual(anchored.WorldXmm, restored.WorldXmm);
            Assert.AreEqual(anchored.WorldZmm, restored.WorldZmm);
            CheckPose(OpenWorldPilotProjection.Space.WildwoodExterior);
            yield return StickUntil(Vector2.left, () => Bridge.HasValue, "Fresh west input after reload", 12);
            Assert.IsTrue(Bridge.Value.Returning);
        }

        // The village already settled this outing. A failure BEFORE a new
        // binding must preserve the return bridge, including its visible deck.
        [UnityTest, Timeout(540000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878FailedReentryKeepsTheReturnBridgeWalkable()
        {
            yield return ReopenWildwoodLanding878();
            yield return StickUntil(Vector2.right, () => !Land.AtReturn, "Leave the forest anchor", 30);
            yield return StickUntil(Vector2.left, () => !Busy && Bridge.HasValue &&
                Bridge.Value.LengthMm - Bridge.Value.DistanceMm >= 3200, "Walk onto the return deck", 40);
            Assert.IsTrue(Bridge.Value.Returning);
            var deck = Read<OpenWorldPilotBridgeSurface>("_pilotBridgeSurface");
            Assert.IsTrue(deck != null && deck.Active);
            var hero = Read<Transform>("_hero");
            var camera = Read<Camera>("_camera");
            ulong tick = Game.CurrentTick, sky = WorldSkyClock.CurrentLunarTicks(Game);
            var health = Game.PlayerHealth;
            var probe = typeof(ArenaRuntime).GetField("_resourceBeforeBindFaultForTests",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.IsNotNull(probe);
            Assert.IsNull(probe.GetValue(null));
            const string label = "QA interrupted returning bridge before second binding";
            int attempts = 0;
            try
            {
                probe.SetValue(null, (System.Action)(() => { attempts++; throw new System.InvalidOperationException(label); }));
                LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(label));
                yield return StickUntil(Vector2.right, () => attempts != 0 && !Busy, "Failed forest re-entry", 40);
                Assert.AreEqual(1, attempts);
                Assert.IsNull(Land);
                Assert.IsTrue(Bridge.HasValue && Bridge.Value.Returning);
                Assert.AreEqual(Bridge.Value.LengthMm, Bridge.Value.DistanceMm);
                Assert.AreSame(deck, Read<OpenWorldPilotBridgeSurface>("_pilotBridgeSurface"));
                Assert.IsTrue(deck.Active);
                CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
                Assert.IsTrue(ResidentForest);
                Assert.AreSame(hero, Read<Transform>("_hero"));
                Assert.AreSame(camera, Read<Camera>("_camera"));
                Assert.AreEqual(tick, Game.CurrentTick);
                Assert.AreEqual(health, Game.PlayerHealth);
                Assert.AreEqual(sky, WorldSkyClock.CurrentLunarTicks(Game));
                var message = Read<string>("_message");
                StringAssert.Contains("InvalidOperationException", message);
                StringAssert.DoesNotContain("Aschengrenze", message);
                Assert.IsTrue(message.Contains("Brücke") || message.Contains("bridge"), message);
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key),
                    Read<JourneyMapCatalog>("_journeyMaps"), out var saved));
                Assert.AreEqual(Bridge, saved.OpenWorldPilotTransit);
                Assert.IsFalse(saved.ResourceLandRoute.HasValue);
                for (int frame = 0; frame < 3; frame++)
                {
                    HubTouch878(Vector2.right);
                    yield return null;
                    Assert.AreEqual(1, attempts, "A held contact must not retry every frame");
                    Assert.IsTrue(!Busy && Bridge.HasValue && deck.Active);
                }
            }
            finally { probe.SetValue(null, null); }
            yield return StickUntil(Vector2.left, () => Bridge.HasValue &&
                Bridge.Value.LengthMm - Bridge.Value.DistanceMm >= 1240, "Step back after failed entry", 20);
            yield return StickUntil(Vector2.right, () => !Busy && Land != null, "Re-enter after a fresh approach", 30);
            Assert.IsTrue(!Bridge.HasValue && Land.AtBridgeAnchor && ResidentForest);
            Assert.AreEqual(tick, Game.CurrentTick);
            Assert.AreEqual(health, Game.PlayerHealth);
            Assert.AreEqual(sky, WorldSkyClock.CurrentLunarTicks(Game));
        }

        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878ReturnBridgeWalkKeepsAnimationBetweenCoreSteps()
        {
            yield return ReopenWildwoodLanding878();
            yield return StickUntil(Vector2.right, () => !Land.AtReturn, "Walk clear of the forest landing", 30);
            yield return StickUntil(Vector2.left, () => !Busy && Bridge.HasValue &&
                Bridge.Value.Returning && Bridge.Value.LengthMm - Bridge.Value.DistanceMm >= 3200,
                "Walk west onto the return bridge", 40);

            var hero = Read<Transform>("_hero");
            var camera = Read<Camera>("_camera");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            const string movementParameter = "MoveMagnitude";
            var animators = hero.GetComponentsInChildren<Animator>(true)
                .Where(a => a.isActiveAndEnabled && a.runtimeAnimatorController != null && a.parameters.Any(p => p.name == movementParameter &&
                    p.type == AnimatorControllerParameterType.Float)).ToArray();
            Assert.IsNotEmpty(animators, "Actual hero must have a movement animator");

            float previousCapture = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 60f;
                long distance = Bridge.Value.DistanceMm;
                int movementSteps = 0, rendersWithoutStep = 0;
                for (int i = 0; i < 18; i++)
                {
                    Assert.IsTrue(phone.StickDown);
                    phone.Commit();
                    yield return null;
                    Assert.IsTrue(Bridge.HasValue && Bridge.Value.Returning);
                    Assert.AreSame(hero, Read<Transform>("_hero"));
                    Assert.AreSame(camera, Read<Camera>("_camera"));
                    Assert.AreEqual(scene, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                    long next = Bridge.Value.DistanceMm;
                    Assert.LessOrEqual(next, distance, "West input must not advance back east");
                    if (next < distance) movementSteps++;
                    if (movementSteps > 0 && next == distance)
                    {
                        rendersWithoutStep++;
                        foreach (var animator in animators)
                            Assert.Greater(animator.GetFloat(movementParameter), .9f,
                                "Held bridge walk must animate on frames with no new Core step");
                    }
                    distance = next;
                }
                Assert.Greater(movementSteps, 0, "Held input must move the real transit");
                Assert.Greater(rendersWithoutStep, 0, "The camera must render between Core steps");

                bool tookStep = false;
                for (int i = 0; i < 8 && !tookStep; i++)
                {
                    phone.Commit();
                    yield return null;
                    Assert.IsTrue(Bridge.HasValue && Bridge.Value.Returning);
                    long next = Bridge.Value.DistanceMm;
                    tookStep = next < distance;
                    distance = next;
                }
                Assert.IsTrue(tookStep, "Release immediately after an observed moving step");
                Assert.Less(Read<float>("_pilotBridgeAccumulator") + Time.captureDeltaTime,
                    ArenaSimulation.TickMs * .001f, "Release must occur before another bridge step is due");
                phone.LiftAll();
                phone.Commit();
                yield return null;
                Assert.IsTrue(Bridge.HasValue && Bridge.Value.Returning);
                Assert.AreEqual(distance, Bridge.Value.DistanceMm, "Release must not spend another bridge step");
                foreach (var animator in animators)
                    Assert.Less(animator.GetFloat(movementParameter), .1f,
                        "The real hero must idle immediately when the bridge stick is released");
            }
            finally
            {
                phone.LiftAll();
                Time.captureDeltaTime = previousCapture;
            }
        }

        [UnityTest, Timeout(540000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878ReversingOnReturnBridgeWalksBackIntoWildwood()
        {
            yield return ReopenWildwoodLanding878();
            yield return StickUntil(Vector2.right, () => !Land.AtReturn, "Walk away from the forest landing", 30);
            var hero = Read<Transform>("_hero");
            var camera = Read<Camera>("_camera");
            int finger = phone.GetTouch(0).fingerId;
            yield return StickUntil(Vector2.left, () => !Busy && Bridge.HasValue &&
                Bridge.Value.LengthMm - Bridge.Value.DistanceMm >= 3200, "Walk west onto the return bridge", 40);
            Assert.IsTrue(Bridge.Value.Returning);
            ulong moon = WorldSkyClock.CurrentLunarTicks(Game);
            ulong parked = Game.CurrentTick;
            var health = Game.PlayerHealth;
            var oldPose = OpenWorldPilotProjection.Capture(Game);
            int events = 0;
            void Loaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => events++;
            void Unloaded(UnityEngine.SceneManagement.Scene s) => events++;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += Loaded;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += Unloaded;
            try
            {
                for (int i = 0; i < 40 && (Busy || Land == null); i++)
                {
                    HubTouch878(Vector2.right);
                    Assert.AreEqual(finger, phone.GetTouch(0).fingerId);
                    yield return null;
                    var pose = OpenWorldPilotProjection.Capture(Game);
                    Assert.IsTrue(oldPose.HasWorldPose && pose.HasWorldPose);
                    long dx = pose.WorldXmm - oldPose.WorldXmm, dz = pose.WorldZmm - oldPose.WorldZmm;
                    Assert.GreaterOrEqual(dx, 0L);
                    Assert.LessOrEqual(dx * dx + dz * dz, 620L * 620L);
                    Assert.AreSame(hero, Read<Transform>("_hero"));
                    Assert.AreSame(camera, Read<Camera>("_camera"));
                    Assert.AreEqual(village, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                    Assert.IsFalse(Read<bool>("_storageFault"));
                    oldPose = pose;
                }
                Assert.IsTrue(!Busy && Land != null && !Bridge.HasValue, "The return bridge must release at the forest end");
                Assert.IsTrue(ResidentForest && Land.AtBridgeAnchor);
                Assert.AreEqual(parked, Game.CurrentTick);
                Assert.AreEqual(health, Game.PlayerHealth);
                Assert.AreEqual(moon, WorldSkyClock.CurrentLunarTicks(Game));
                Assert.Zero(events);
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), Read<JourneyMapCatalog>("_journeyMaps"), out var saved));
                Assert.IsTrue(saved.ResourceLandRoute.HasValue && !saved.OpenWorldPilotTransit.HasValue);
                Assert.AreEqual(Land.Xmm, saved.ResourceLandRoute.Value.Xmm);
                Assert.AreEqual(Land.Zmm, saved.ResourceLandRoute.Value.Zmm);
                yield return StickUntil(Vector2.right, () => !Land.AtReturn, "Continue east without regripping", 15);
                Assert.AreEqual(finger, phone.GetTouch(0).fingerId);
                Assert.Zero(events);
            }
            finally
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Loaded;
                UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= Unloaded;
                phone.LiftAll();
                phone.Commit();
            }
        }

        // The last accepted shore step must remain the player's current shore
        // when they release the stick; a reverse without a new action must be free.
        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878ReleaseAtVillageEdgeCanStandAndReverse()
        {
            yield return ReopenVillageApproach878();
            yield return StickUntil(Vector2.right, () => ResourceLandExpedition.CanDepart(Game) || Bridge.HasValue,
                "Reach the first eligible village tick", 16);
            VillageOnly();
            Assert.IsTrue(ResourceLandExpedition.CanDepart(Game));
            Assert.IsNotNull(Read<object>("_villageBridgeStep"),"An actual accepted village step must be pending");
            yield return ReleaseAtShoreThenReverse878(false);
        }

        [UnityTest, Timeout(540000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878ReleaseAtWildwoodEdgeCanStandAndReverse()
        {
            yield return ReopenWildwoodLanding878();
            yield return StickUntil(Vector2.right, () => !Land.AtReturn, "Step clear of the return", 30);
            yield return StickUntil(Vector2.left, () => Bridge.HasValue || (Land != null && Land.AtBridgeAnchor),
                "Walk back to the Wildwood anchor", 30);
            Assert.IsTrue(!Bridge.HasValue && Land != null && Land.AtBridgeAnchor && ResidentForest);
            Assert.AreSame(Land,Read<ResourceLandExpedition>("_forestBridgeStep"),"An actual accepted Wildwood step must be pending");
            yield return ReleaseAtShoreThenReverse878(true);
        }

        IEnumerator ReleaseAtShoreThenReverse878(bool forest)
        {
            Assert.AreEqual(100,ArenaSimulation.TickMs);
            Assert.AreEqual(.1f,Time.captureDeltaTime,.0001f);
            var baseline=OpenWorldPilotProjection.Capture(Game);
            var shore=forest?OpenWorldPilotProjection.Space.WildwoodExterior:OpenWorldPilotProjection.Space.Village;
            Assert.IsTrue(baseline.HasWorldPose && baseline.Location==shore && phone.StickDown);
            var core=Game;var land=Land;var camera=Read<Camera>("_camera");var hero=Read<Transform>("_hero");
            Assert.IsNotNull(camera);Assert.IsNotNull(hero);
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Assert.AreEqual(village,scene);
            var hp=Game.PlayerHealth;
            var priorTarget=camera.targetTexture;
            var target=RenderTexture.GetTemporary(320,200,24);
            long speed=ArenaSimulation.PlayerSpeedMmPerTick*Game.Progression.MoveSpeedBp/10000L;
            var stride=new ExteriorStride878();
            int sceneEvents=0;
            void Loaded(UnityEngine.SceneManagement.Scene s,UnityEngine.SceneManagement.LoadSceneMode m)=>sceneEvents++;
            void Unloaded(UnityEngine.SceneManagement.Scene s)=>sceneEvents++;
            void Active(UnityEngine.SceneManagement.Scene a,UnityEngine.SceneManagement.Scene b)=>sceneEvents++;
            void Observe(Camera actual){if(actual==camera)stride.Observe(Time.frameCount,hero.position.x,hero.position.z,speed);}
            void Submitted(UnityEngine.Rendering.ScriptableRenderContext context,Camera actual)=>Observe(actual);
            ulong previousTick=Game.CurrentTick;
            ulong previousSky=land!=null?land.SkyTicks:0;
            void SameOwner(string phase)
            {
                Assert.AreSame(core,Game,phase);
                Assert.IsTrue(hero==Read<Transform>("_hero") && camera==Read<Camera>("_camera"),phase);
                Assert.AreEqual(scene,UnityEngine.SceneManagement.SceneManager.GetActiveScene(),phase);
                Assert.Zero(sceneEvents,phase);
                Assert.IsFalse(Game.GameOver||Read<bool>("_storageFault")||Forest.isLoaded,phase);
                Assert.AreEqual(hp,Game.PlayerHealth,phase);
                Assert.IsFalse(Bridge.HasValue,phase+" released or reversed input cannot commit the pending bridge");
                Assert.IsFalse(Busy,phase);
                Assert.AreSame(land,Land,phase+" shore owner cannot be disposed");
                Assert.IsTrue(Game.CurrentTick>=previousTick && Game.CurrentTick-previousTick<=1,phase+" no extra simulation tick");
                if(land!=null)Assert.IsTrue(land.SkyTicks==previousSky||land.SkyTicks==WorldSkyClock.LunarTicks(previousSky+1),phase+" no duplicate lunar tick");
                previousTick=Game.CurrentTick;previousSky=land!=null?land.SkyTicks:0;
            }
            try
            {
                camera.targetTexture=target;
                UnityEngine.SceneManagement.SceneManager.sceneLoaded+=Loaded;
                UnityEngine.SceneManagement.SceneManager.sceneUnloaded+=Unloaded;
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged+=Active;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=Submitted;
                Camera.onPostRender+=Observe;
                phone.LiftAll();phone.Commit();
                int firstReleaseFrame = Time.frameCount;
                for(int i=0;i<3;i++)
                {
                    yield return null;
                    SameOwner("Released frame "+i);
                    var p=OpenWorldPilotProjection.Capture(Game);
                    Assert.IsTrue(p.HasWorldPose && p.Location==shore);
                    Assert.AreEqual(baseline.WorldXmm,p.WorldXmm,"No extra bridge step while stopped");
                    Assert.AreEqual(baseline.WorldZmm,p.WorldZmm);
                    phone.Commit();
                }
                Assert.IsFalse(Read<ArenaHudTouchCapture>("_movementTouch").IsCaptured||Read<ArenaHudTouchCapture>("_resourceTouch").IsCaptured);
                var prev=baseline;
                for(int i=0;i<12;i++)
                {
                    HubTouch878(forest?Vector2.right:Vector2.left);
                    yield return null;
                    SameOwner("Reverse frame "+i);
                    var p=OpenWorldPilotProjection.Capture(Game);
                    Assert.IsTrue(p.HasWorldPose && p.Location==shore);
                    long dx=p.WorldXmm-prev.WorldXmm,dz=p.WorldZmm-prev.WorldZmm;
                    Assert.IsTrue(forest?dx>=0:dx<=0,"Direction must reverse on the same shore");
                    Assert.LessOrEqual(checked(dx*dx+dz*dz),speed*speed,"At most one ordinary input step");
                    prev=p;
                    if(System.Math.Abs(p.WorldXmm-baseline.WorldXmm)>=2*speed)break;
                }
                Assert.GreaterOrEqual(System.Math.Abs(prev.WorldXmm-baseline.WorldXmm),2*speed,"Must be able to walk freely away from the seam");
                int lastReverseFrame = Time.frameCount;
                phone.LiftAll();phone.Commit();yield return null;
                SameOwner("Last reversal submitted");
                Assert.LessOrEqual(stride.FirstFrame, firstReleaseFrame);
                Assert.GreaterOrEqual(stride.LastFrame, lastReverseFrame, "Camera stopped during reversal");
                TestContext.WriteLine($"SHOREREVERSAL878 {shore} start={baseline.WorldXmm},{baseline.WorldZmm} end={prev.WorldXmm},{prev.WorldZmm} {stride}");
                Assert.GreaterOrEqual(stride.Samples,4);Assert.Zero(stride.Gaps);Assert.Zero(stride.Overshoots);
                typeof(ArenaRuntime).GetMethod("SaveCharacter",Hidden,null,System.Type.EmptyTypes,null).Invoke(runtime,null);
                Assert.IsFalse(Read<bool>("_storageFault"));Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key),Read<JourneyMapCatalog>("_journeyMaps"),out var saved));
                Assert.IsFalse(saved.OpenWorldPilotTransit.HasValue);
                Assert.AreEqual(forest,saved.ResourceLandRoute.HasValue);
            }
            finally
            {
                phone.LiftAll();phone.Commit();
                Camera.onPostRender-=Observe;UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=Submitted;
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged-=Active;
                UnityEngine.SceneManagement.SceneManager.sceneUnloaded-=Unloaded;
                UnityEngine.SceneManagement.SceneManager.sceneLoaded-=Loaded;
                camera.targetTexture=priorTarget;RenderTexture.ReleaseTemporary(target);
            }
        }

        // Exercise the runtime lifecycle handlers in the Editor. Hardware suspend is checked separately.
        IEnumerator InterruptAtShore878(bool forest)
        {
            var before = OpenWorldPilotProjection.Capture(Game);
            Assert.IsTrue(before.HasWorldPose && phone.StickDown);
            runtime.SendMessage(forest ? "OnApplicationFocus" : "OnApplicationPause", !forest);
            phone.LiftAll();
            phone.Commit();
            runtime.SendMessage(forest ? "OnApplicationFocus" : "OnApplicationPause", forest);
            Assert.IsFalse(Busy || Read<ArenaHudTouchCapture>("_movementTouch").IsCaptured ||
                Read<ArenaHudTouchCapture>("_resourceTouch").IsCaptured);
            void SameShore()
            {
                var after = OpenWorldPilotProjection.Capture(Game);
                Assert.IsTrue(after.HasWorldPose && !Bridge.HasValue && !Busy && !Read<bool>("_storageFault"));
                Assert.AreEqual(before.Location, after.Location);
                Assert.AreEqual(before.WorldXmm, after.WorldXmm);
                Assert.AreEqual(before.WorldZmm, after.WorldZmm);
                Assert.AreEqual(forest, Land != null);
                Assert.AreEqual(village, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            }
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                SameShore();
                phone.Commit();
            }
            if (forest)
            {
                runtime.SendMessage("OnApplicationPause", true);
                runtime.SendMessage("OnApplicationPause", false);
            }
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var saved));
            Assert.IsFalse(saved.OpenWorldPilotTransit.HasValue);
            Assert.AreEqual(forest, saved.ResourceLandRoute.HasValue);
            yield return Reopen();
            if (forest) yield return Until(() => !Busy && Land != null, "Reopen interrupted return", 180);
            for (int i = 0; i < 3; i++) { yield return null; SameShore(); }
        }

        IEnumerator ObserveBridgeEntry(bool fromForest)
        {
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            var camera = Read<Camera>("_camera");
            var hero = Read<Transform>("_hero");
            var prior = camera.targetTexture;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            long speed = ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000L;
            var stride = new ExteriorStride878();
            void Observe(Camera actual)
            {
                if (actual == camera) stride.Observe(Time.frameCount, hero.position.x, hero.position.z, speed);
            }
            void Submitted(UnityEngine.Rendering.ScriptableRenderContext context, Camera actual) => Observe(actual);
            try
            {
                camera.targetTexture = target;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Submitted;
                Camera.onPostRender += Observe;
                yield return null;
                int firstMoveFrame = Time.frameCount;
                long start = fromForest ? Land.ReturnXmm : Game.PlayerXmm;
                bool west = false, landed = false;
                int finger = -1;
                for (int frame = 0; frame < 60; frame++)
                {
                    HubTouch878(west ? Vector2.left : Vector2.right);
                    if (frame == 0) finger = phone.GetTouch(0).fingerId;
                    Assert.AreEqual(finger, phone.GetTouch(0).fingerId);
                    var before = OpenWorldPilotProjection.Capture(Game);
                    yield return null;
                    Assert.AreSame(hero, Read<Transform>("_hero"));
                    Assert.AreSame(camera, Read<Camera>("_camera"));
                    Assert.AreEqual(village, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                    Assert.IsFalse(Game.GameOver || Read<bool>("_storageFault") || Forest.isLoaded);
                    var after = OpenWorldPilotProjection.Capture(Game);
                    long dx = after.WorldXmm - before.WorldXmm, dz = after.WorldZmm - before.WorldZmm;
                    Assert.IsTrue(before.HasWorldPose && after.HasWorldPose);
                    Assert.LessOrEqual(checked(dx * dx + dz * dz), speed * speed);
                    if (fromForest && !west && Land != null && !Land.AtReturn && Land.Xmm - start >= 7 * speed)
                        west = true;
                    if (!Bridge.HasValue) continue;
                    CheckPose(OpenWorldPilotProjection.Space.BridgeTransit);
                    if (!landed)
                    {
                        Assert.AreEqual(fromForest, west);
                        Assert.AreEqual(fromForest, Bridge.Value.Returning);
                        Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var saved));
                        if (fromForest) AssertReturnLanding(Bridge.Value, saved);
                        else
                        {
                            Assert.AreEqual(0L, Bridge.Value.DistanceMm, "First bridge frame must display the landing");
                            Assert.AreEqual(Bridge, saved.OpenWorldPilotTransit);
                            Assert.GreaterOrEqual(Bridge.Value.AnchorXmm - start, 3 * speed);
                        }
                        landed = true;
                    }
                    long distance = fromForest ? Bridge.Value.LengthMm - Bridge.Value.DistanceMm : Bridge.Value.DistanceMm;
                    if (!Busy && distance >= 3 * speed) break;
                }
                Assert.IsTrue(landed && !Busy && Bridge.HasValue);
                Assert.AreEqual(fromForest, Bridge.Value.Returning);
                Assert.GreaterOrEqual(fromForest ? Bridge.Value.LengthMm - Bridge.Value.DistanceMm : Bridge.Value.DistanceMm, 3 * speed);
                // This coroutine resumes before rendering. Require coverage up
                // to and including the last movement we just inspected.
                int lastMoveFrame = Time.frameCount;
                yield return null;
                Assert.LessOrEqual(stride.FirstFrame, firstMoveFrame);
                Assert.GreaterOrEqual(stride.LastFrame, lastMoveFrame, "Camera stopped before bridge movement");
                string direction = fromForest ? "WEST" : "EAST";
                TestContext.WriteLine($"{direction}878 {stride}");
                Assert.GreaterOrEqual(stride.Samples, fromForest ? 14 : 8);
                Assert.Zero(stride.Gaps, "Unobserved render during held touch");
                Assert.Zero(stride.Overshoots, "Two visible steps collapsed into one bridge frame. " + stride);
            }
            finally
            {
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Submitted;
                Camera.onPostRender -= Observe;
                phone.LiftAll();
                phone.Commit();
                if (camera != null) camera.targetTexture = prior;
                RenderTexture.ReleaseTemporary(target);
            }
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
