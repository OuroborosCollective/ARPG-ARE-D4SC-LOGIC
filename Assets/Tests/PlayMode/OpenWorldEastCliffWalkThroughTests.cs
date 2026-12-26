#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Globalization;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Space = AreArpg.Core.OpenWorldPilotProjection.Space;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        const string EastCliffFixture878 = "Assets/Tests/PlayMode/OpenWorldCliffMovementFixture/";

        static TextAsset EastFixture878(string file)
        {
            string path = EastCliffFixture878 + file + ".txt";
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            Assert.IsNotNull(asset, "Real authored fixture: " + path);
            return asset;
        }

        void EastCliffFrame878()
        {
            var camera = Read<Camera>("_camera");
            Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask != 0, "Blank cliff camera");
            var fade = Read<Image>("_hudFade");
            if (fade.isActiveAndEnabled && fade.canvas != null && fade.canvas.isActiveAndEnabled)
                Assert.LessOrEqual(fade.color.a, .001f, "Cliff overlay obscures the outdoor route");
            Assert.IsTrue(Game.IsVillage && Land != null && !Busy && !Game.GameOver && !Read<bool>("_storageFault"));
            Assert.IsFalse(Game.Progression.PilotUpperCliffVisit.HasValue || Game.Progression.PilotBlackCityTechnicalVisit.HasValue);
            Assert.IsFalse(Game.Progression.Freight.Reported, "Approach must not complete the freight investigation");
        }

        void AssertEastFinger878()
        {
            var capture = Read<ArenaHudTouchCapture>("_resourceTouch");
            Assert.IsTrue(capture.IsCaptured, "The original stick is no longer captured");
            Assert.AreEqual(phone.GetTouch(0).fingerId, capture.FingerId, "A different finger owns the stick");
        }

        long EastCliffDistanceBudget878(ulong beforeSky)
        {
            // Derive elapsed fixed ticks from the real persisted sky clock, not
            // from render frame count (the runtime can catch up several ticks).
            ulong ticks = WorldSkyClock.LunarTicks(Land.SkyTicks + WorldSkyClock.TicksPerLunarCycle - beforeSky);
            Assert.LessOrEqual(ticks, 5UL);
            return (long)ticks * ArenaSimulation.PlayerSpeedMmPerTick;
        }

        IEnumerator WalkEastCliffWaypoints878(Vector2Int[] path)
        {
            Assert.AreEqual(path[0].x, Land.Xmm);
            Assert.AreEqual(path[0].y, Land.Zmm);
            long speed = ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000;
            for (int i = 1; i < path.Length - 1; i++)
            {
                int stale = 0;
                long best = long.MaxValue;
                for (int attempt = 0; ; attempt++)
                {
                    long dx = path[i].x - Land.Xmm, dz = path[i].y - Land.Zmm;
                    long d2 = dx * dx + dz * dz;
                    if (d2 <= (speed / 2 + 20) * (speed / 2 + 20)) break;
                    if (d2 < best) { best = d2; stale = 0; }
                    else stale++;
                    Assert.Less(stale, 31, "Actual east waypoint " + i + " blocked at " + Land.Xmm + "," + Land.Zmm);
                    Assert.Less(attempt, 200);
                    var direction = new Vector2(dx, dz).normalized;
                    if (stale > 0)
                    {
                        float angle = (stale % 2 == 0 ? -1 : 1) * ((stale + 1) / 2) * 8f * Mathf.Deg2Rad;
                        float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                        direction = new Vector2(direction.x * c - direction.y * s, direction.x * s + direction.y * c);
                    }
                    runtime.ScriptMove((Mathf.RoundToInt(direction.x * 10000), Mathf.RoundToInt(direction.y * 10000)));
                    yield return null;
                    EastCliffFrame878();
                    Assert.IsFalse(Game.Progression.PilotCliffVisit.HasValue, "Departure before the physical cliff seam");
                }
            }
            runtime.ScriptMove(null);
            yield return null;
        }

        // Exercise the existing lower approach only. The upper lunar gate and
        // technical-city admission remain separate; this is not a city unlock test.
        [UnityTest, Timeout(1800000)]
        public IEnumerator Issue878HeldStickWalksOntoEastCliffAndReturnsToWildwood()
        {
            PlayerPrefs.SetString(Key, EastFixture878("actual-unlocked-village").text);
            PlayerPrefs.Save();
            yield return Reopen();
            Assert.IsTrue(Game.IsVillage && Game.Progression.Woodland.ReachedAschenzoll);
            Assert.IsFalse(Game.Progression.Freight.Reported);

            var camera = Read<Camera>("_camera");
            var previousTarget = camera.targetTexture;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            try
            {
                camera.targetTexture = target;
                yield return ReachHubForest878();
                var rows = EastFixture878("east-route").text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                var path = Array.ConvertAll(rows, row =>
                {
                    var fields = row.Split('\t');
                    return new Vector2Int(int.Parse(fields[0], CultureInfo.InvariantCulture), int.Parse(fields[1], CultureInfo.InvariantCulture));
                });
                var gate = path[path.Length - 1];
                Assert.AreEqual(OpenWorldPilotCliffPath.GateXmm, gate.x);
                Assert.AreEqual(OpenWorldPilotCliffPath.GateZmm, gate.y);
                yield return WalkEastCliffWaypoints878(path);
                Assert.IsFalse(Game.CanBeginPilotCliffVisit, "The tested waypoint must precede the exact anchor");

                // From the last authored waypoint, all movement, including
                // the seam, is a single continuous touch; no extra J or button.
                for (int i = 0; i < 80 && !Game.Progression.PilotCliffVisit.HasValue; i++)
                {
                    var direction = new Vector2(gate.x - Land.Xmm, gate.y - Land.Zmm).normalized;
                    HubTouch878(direction);
                    yield return null;
                    EastCliffFrame878();
                    if (Game.Progression.PilotCliffVisit.HasValue)
                        Assert.IsTrue(OpenWorldPilotCliffPath.ValidAnchor(Land.Xmm, Land.Zmm));
                }
                Assert.IsTrue(Game.Progression.PilotCliffVisit.HasValue, "Walking to the east cliff required an extra action");
                AssertEastFinger878();
                CheckPose(Space.CliffApproach);
                CheckHubImage878("East cliff seam");
                var original = Game.Progression.PilotCliffVisit.Value;
                Assert.LessOrEqual(original.LocalXmm, gate.x, "Automatic join must not point back from an east-side overshoot");
                var parkedTick = Game.CurrentTick;

                for (int i = 0; i < 90 && Game.Progression.PilotCliffVisit.Value.DistanceMm < 12000; i++)
                {
                    var before = Game.Progression.PilotCliffVisit.Value;
                    ulong beforeSky = Land.SkyTicks;
                    HubTouch878(new Vector2(before.Tangent.X, before.Tangent.Z).normalized);
                    yield return null;
                    EastCliffFrame878();
                    AssertEastFinger878();
                    var after = Game.Progression.PilotCliffVisit.Value;
                    Assert.GreaterOrEqual(after.DistanceMm, before.DistanceMm);
                    Assert.LessOrEqual(after.DistanceMm - before.DistanceMm, EastCliffDistanceBudget878(beforeSky));
                    Assert.AreEqual(original.LocalXmm, Land.Xmm);
                    Assert.AreEqual(original.LocalZmm, Land.Zmm);
                    Assert.AreEqual(parkedTick, Game.CurrentTick);
                    CheckPose(Space.CliffApproach);
                }
                Assert.GreaterOrEqual(Game.Progression.PilotCliffVisit.Value.DistanceMm, 12000, "Held stick did not walk the lower approach");
                CheckHubImage878("East cliff real road");

                for (int i = 0; i < 90 && Game.Progression.PilotCliffVisit.HasValue; i++)
                {
                    var before = Game.Progression.PilotCliffVisit.Value;
                    ulong beforeSky = Land.SkyTicks;
                    HubTouch878(new Vector2(-before.Tangent.X, -before.Tangent.Z).normalized);
                    yield return null;
                    EastCliffFrame878();
                    AssertEastFinger878();
                    if (Game.Progression.PilotCliffVisit.HasValue)
                    {
                        var after = Game.Progression.PilotCliffVisit.Value;
                        Assert.LessOrEqual(after.DistanceMm, before.DistanceMm);
                        Assert.LessOrEqual(before.DistanceMm - after.DistanceMm, EastCliffDistanceBudget878(beforeSky));
                        CheckPose(Space.CliffApproach);
                    }
                }
                Assert.IsFalse(Game.Progression.PilotCliffVisit.HasValue, "Held stick cannot return from the lower cliff");
                Assert.AreEqual(original.LocalXmm, Land.Xmm);
                Assert.AreEqual(original.LocalZmm, Land.Zmm);
                Assert.AreEqual(parkedTick, Game.CurrentTick);
                AssertEastFinger878();
                CheckPose(Space.WildwoodExterior);
                CheckHubImage878("East cliff returned Wildwood");

                phone.LiftAll();
                for (int i = 0; i < 6; i++)
                {
                    phone.Commit();
                    yield return null;
                    EastCliffFrame878();
                    Assert.IsFalse(Game.Progression.PilotCliffVisit.HasValue, "Idle re-entry at the saved seam");
                }
                Assert.IsFalse(Read<ArenaHudTouchCapture>("_resourceTouch").IsCaptured);
                Assert.IsTrue(Game.CanBeginPilotCliffVisit, "Returned anchor remains available for a deliberate departure");
                // A fresh westbound movement at the eligible anchor is walking
                // inside Wildwood, not a second automated cliff entrance.
                long returnedX = Land.Xmm;
                for (int i = 0; i < 10 && Land.Xmm >= returnedX; i++)
                {
                    HubTouch878(Vector2.left);
                    yield return null;
                    EastCliffFrame878();
                    Assert.IsFalse(Game.Progression.PilotCliffVisit.HasValue, "Westbound movement is not east-cliff departure");
                }
                Assert.Less(Land.Xmm, returnedX, "Actually walked west from the eligible anchor");
                Assert.IsTrue(Game.Progression.ResourceLandRoute.HasValue);
                Assert.IsFalse(Game.Progression.PilotUpperCliffVisit.HasValue || Game.Progression.PilotBlackCityTechnicalVisit.HasValue);
            }
            finally
            {
                phone.LiftAll();
                phone.Commit();
                if (camera != null) camera.targetTexture = previousTarget;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
#endif
