#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Pose = AreArpg.Core.OpenWorldPilotProjection.Pose;
using Space = AreArpg.Core.OpenWorldPilotProjection.Space;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        long StepLimit878 => ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000L;

        // Measure the actual world-space positions immediately around the change of
        // authority, including every frame during the additive scene's unload.
        Pose ReturnSample878(Pose before, long step)
        {
            var now = OpenWorldPilotProjection.Capture(Game);
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.IsTrue(before.HasWorldPose && now.HasWorldPose);
            Assert.IsTrue(now.Location == Space.WildwoodExterior || now.Location == Space.BridgeTransit);
            long dx = now.WorldXmm - before.WorldXmm, dz = now.WorldZmm - before.WorldZmm;
            var trace = $"{before.Location} ({before.WorldXmm},{before.WorldZmm}) -> " +
                $"{now.Location} ({now.WorldXmm},{now.WorldZmm}), one tick = {step} mm";
            if (before.Location != now.Location)
            {
                TestContext.WriteLine(trace);
                Assert.AreEqual(Space.WildwoodExterior, before.Location);
                Assert.AreEqual(Space.BridgeTransit, now.Location);
            }
            Assert.LessOrEqual(checked(dx * dx + dz * dz), step * step, trace);
            return now;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Issue878WestwardTouchKeepsMovingAcrossOffsetWildwoodExitWithoutJumping()
        {
            yield return ReachLandingByLegacyInput();
            runtime.ScriptMove(null);
            long step = StepLimit878;
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            yield return StickUntil(Vector2.up, () => Land.Zmm - Land.ReturnZmm > step, "Two steps off axis", 8);
            yield return StickUntil(Vector2.right, () => Land.Xmm - Land.ReturnXmm > 7 * step, "Walk into Wildwood", 14);
            Assert.IsFalse(Land.AtReturn);
            Assert.Greater(Land.Zmm - Land.ReturnZmm, step);
            var prior = OpenWorldPilotProjection.Capture(Game);
            Assert.AreEqual(Space.WildwoodExterior, prior.Location);
            Assert.IsTrue(phone.StickDown);
            int finger = phone.GetTouch(0).fingerId;
            int taps = phone.TapCount;
            long? firstBridgeX = null;
            for (int frame = 0; frame < 360; frame++)
            {
                float yaw = Read<ArenaCameraRig>("_cameraRig").ViewYaw * Mathf.Deg2Rad;
                phone.Stick(Layout, new Vector2(-Mathf.Cos(yaw), -Mathf.Sin(yaw)));
                phone.Commit();
                Assert.AreEqual(1, phone.TouchCount);
                Assert.AreEqual(finger, phone.GetTouch(0).fingerId);
                Assert.AreEqual(TouchPhase.Moved, phone.GetTouch(0).phase);
                Assert.AreEqual(taps, phone.TapCount);
                yield return null;
                prior = ReturnSample878(prior, step);
                if (prior.Location == Space.BridgeTransit)
                {
                    Assert.IsTrue(Bridge.HasValue && Bridge.Value.Returning);
                    firstBridgeX ??= prior.WorldXmm;
                    if (firstBridgeX.Value - prior.WorldXmm >= 3 * step) break;
                }
                else if (!Busy && Land.Xmm < Land.ReturnXmm - 2600) break;
            }
            Assert.IsTrue(firstBridgeX.HasValue, "One held westward touch walked past the return instead of entering it");
            Assert.GreaterOrEqual(firstBridgeX.Value - prior.WorldXmm, 3 * step, "The same finger must still move the bridge hero");
            Assert.IsTrue(phone.StickDown && !Busy && !Forest.isLoaded);
            Assert.IsNull(Land);
        }

        // Exercise the same physical seam even on builds missing automatic entry.
        // Leave the stick neutral before pressing the supported return binding.
        [UnityTest, Timeout(600000)]
        public IEnumerator Issue878LegacyReturnAtOffsetKeepsLastWildwoodAndFirstBridgePoseAdjacent()
        {
            yield return ReachLandingByLegacyInput();
            long step = StepLimit878;
            runtime.ScriptMove((0, -10000));
            yield return null;
            yield return null;
            runtime.ScriptMove((10000, 0));
            for (int i = 0; i < 3; i++) yield return null;
            runtime.ScriptMove((0, 0));
            yield return null;
            Assert.IsTrue(Land.AtReturn && Land.ActiveEncounterIndex < 0 && !Game.LootOnGround);
            Assert.Greater(Land.ReturnZmm - Land.Zmm, step);
            Assert.Greater(Land.Xmm - Land.ReturnXmm, 2 * step);
            var prior = OpenWorldPilotProjection.Capture(Game);
            Assert.AreEqual(Space.WildwoodExterior, prior.Location);
            yield return PressGateKey();
            for (int i = 0; i < 360; i++)
            {
                prior = ReturnSample878(prior, step);
                if (prior.Location == Space.BridgeTransit) break;
                yield return null;
            }
            Assert.AreEqual(Space.BridgeTransit, prior.Location);
            Assert.IsTrue(Bridge.HasValue && Bridge.Value.Returning);
        }
    }
}
#endif
