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
