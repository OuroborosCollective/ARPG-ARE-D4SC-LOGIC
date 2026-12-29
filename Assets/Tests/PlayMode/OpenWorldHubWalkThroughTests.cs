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
using Gate = AreArpg.Core.OpenWorldPilotGates.Gate;
using Spoke = AreArpg.Core.OpenWorldPilotSpoke;
using Space = AreArpg.Core.OpenWorldPilotProjection.Space;

namespace AreArpg.PlayMode.Tests
{
    // #878. Keep the existing explicit-action tests. Here the last Wildwood
    // approach, both connectors and both station approaches use only the stick.
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        [UnityTest, Timeout(1800000)]
        public IEnumerator Issue878HeldStickWalksThroughAschenzollAndBack() =>
            WalkHub878(Spoke.North, true);

        [UnityTest, Timeout(1800000)]
        public IEnumerator Issue878HeldStickWalksThroughRotwellenAndBack() =>
            WalkHub878(Spoke.South, true);

        [UnityTest, Timeout(1200000)]
        public IEnumerator Issue878UnvisitedAschenzollCannotBeUnlockedByWalkingThroughWildwood() =>
            WalkHub878(Spoke.North, false);

        static TextAsset HubFixture878(Spoke spoke, string file)
        {
            string path = $"Assets/Tests/PlayMode/OpenWorld{spoke}Fixture/{file}.txt";
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        // Use the original save with the real station visit. The locked case
        // keeps the ordinary Act II profile set up by StartVillage instead.
        IEnumerator LoadHubVillage878(Spoke spoke)
        {
            PlayerPrefs.SetString(Key, HubFixture878(spoke, "actual-unlocked-village").text);
            PlayerPrefs.Save();
            yield return Reopen();
            Assert.IsTrue(Game.IsVillage && Game.Progression.Woodland.ReachedAschenzoll);
            Assert.IsFalse(Game.Progression.Freight.Reported || Game.ArrivalScenePending);
        }

        IEnumerator ReachHubForest878()
        {
            // Supported village key only for setup. This keeps both spoke tests
            // independent of automatic village entry and of any private methods.
            for (int i = 0; i < 100 && !Bridge.HasValue && !ResourceLandExpedition.CanDepart(Game); i++)
            {
                long dx = ResourceLandExpedition.EntranceXmm - Game.PlayerXmm;
                long dz = ResourceLandExpedition.EntranceZmm - Game.PlayerZmm;
                runtime.ScriptMove(Math.Abs(dx) > 500 ? (Math.Sign(dx) * 10000, 0) : (0, Math.Sign(dz) * 10000));
                yield return null;
            }
            runtime.ScriptMove((0, 0));
            if (!Bridge.HasValue)
            {
                Assert.IsTrue(ResourceLandExpedition.CanDepart(Game), "Walk to the original village gate");
                yield return PressGateKey();
            }
            Assert.IsTrue(Bridge.HasValue);
            runtime.ScriptMove((10000, 0));
            yield return Until(() => Busy || Land != null, "Village bridge", 250);
            runtime.ScriptMove((0, 0));
            yield return Until(() => !Busy && Land != null, "Load Wildwood", 180);
            yield return null;
            Assert.IsTrue(ResidentForest && Land.AtReturn);
        }

        // Follow the published route at the hero's own speed, including combat
        // and collision ticks. Never set the actor position, step a second clock
        // or call the game's transition methods. The final gate is handled below.
        IEnumerator WalkHubPath878(Spoke spoke, Vector2Int[] path)
        {
            Assert.AreEqual(path[0].x, Land.Xmm);
            Assert.AreEqual(path[0].y, Land.Zmm);
            int steps = 0;
            long speed = ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000;
            for (int i = 1; i < path.Length - 1; i++)
            {
                int stale = 0;
                long best = long.MaxValue;
                for (int attempts = 0; ; attempts++)
                {
                    long x = Land.Xmm, z = Land.Zmm;
                    long dx = path[i].x - x, dz = path[i].y - z;
                    long d2 = dx * dx + dz * dz;
                    if (d2 <= (speed / 2 + 20) * (speed / 2 + 20)) break;
                    if (d2 < best) { best = d2; stale = 0; }
                    else stale++;
                    if (stale > 30 || attempts > 160)
                        Assert.Fail($"{spoke} waypoint {i} {path[i]} blocked at {x},{z}, encounter {Land.ActiveEncounterIndex}");
                    // In a steep bend the original full-speed step may be refused.
                    // Try a neighbouring bearing, still through the normal controls.
                    var direction = new Vector2(dx, dz).normalized;
                    if (stale > 0)
                    {
                        float angle = (stale % 2 == 0 ? -1 : 1) * ((stale + 1) / 2) * 8f * Mathf.Deg2Rad;
                        float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                        direction = new Vector2(direction.x * c - direction.y * s, direction.x * s + direction.y * c);
                    }
                    runtime.ScriptMove((Mathf.RoundToInt(direction.x * 10000), Mathf.RoundToInt(direction.y * 10000)));
                    yield return null;
                    steps++;
                    Assert.IsTrue(Land != null && !Game.GameOver && !Busy && !Read<bool>("_storageFault"));
                    Assert.IsFalse(Game.Progression.PilotNorthTransit.HasValue, "Departure before the physical gate");
                }
            }
            runtime.ScriptMove(null);
            yield return null;
            TestContext.WriteLine($"{spoke} Wildwood approach {steps} input frames to {Land.Xmm},{Land.Zmm}");
            Assert.AreEqual(Space.WildwoodExterior, OpenWorldPilotProjection.Capture(Game).Location);
        }

        void HubTouch878(Vector2 direction)
        {
            bool held = phone.StickDown;
            float yaw = Read<ArenaCameraRig>("_cameraRig").ViewYaw * Mathf.Deg2Rad;
            float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
            phone.Stick(Layout, new Vector2(direction.x * c - direction.y * s, direction.x * s + direction.y * c));
            phone.Commit();
            Assert.AreEqual(1, phone.TouchCount);
            Assert.AreEqual(0, phone.TapCount);
            Assert.AreEqual(held ? TouchPhase.Moved : TouchPhase.Began, phone.GetTouch(0).phase);
        }

        void HubFrame878(Spoke spoke)
        {
            var camera = Read<Camera>("_camera");
            Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask != 0, "Blank hub camera " + spoke);
            var fade = Read<Image>("_hudFade");
            if (fade.isActiveAndEnabled && fade.canvas != null && fade.canvas.isActiveAndEnabled)
                Assert.LessOrEqual(fade.color.a, .001f, "Black hub overlay " + spoke);
            Assert.IsFalse(Read<bool>("_storageFault") || Game.GameOver);
            Assert.IsFalse(Game.Progression.Freight.Reported, "A walk must not complete the freight investigation");
            Assert.IsTrue(OpenWorldPilotProjection.Capture(Game).HasWorldPose, "Unbound hub pose " + spoke);
        }

        // The overlay canvas is checked each frame above. Also read the actual
        // game camera at each landing and in the middle of each connector.
        void CheckHubImage878(string phase)
        {
            var camera = Read<Camera>("_camera");
            var target = camera.targetTexture;
            Assert.IsNotNull(target, phase);
            var activeTexture = RenderTexture.active;
            var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                frame.Apply(false, false);
                int low = 765, high = 0;
                foreach (var pixel in frame.GetPixels32())
                {
                    int light = pixel.r + pixel.g + pixel.b;
                    low = Math.Min(low, light);
                    high = Math.Max(high, light);
                }
                TestContext.WriteLine($"{phase} camera RGB sum range {low}..{high}");
                Assert.Greater(high, low, "No scene detail in " + phase);
            }
            finally
            {
                RenderTexture.active = activeTexture;
                UnityEngine.Object.Destroy(frame);
            }
        }

        IEnumerator HubIdle878(Spoke spoke, Space place)
        {
            phone.LiftAll();
            for (int i = 0; i < 8; i++)
            {
                phone.Commit();
                yield return null;
                HubFrame878(spoke);
                Assert.IsFalse(Busy || Game.Progression.PilotNorthTransit.HasValue ||
                    Game.Progression.PilotNorthVisit?.Returning == true, "Idle return bounce " + spoke);
                Assert.AreEqual(place, OpenWorldPilotProjection.Capture(Game).Location);
            }
            var pose = OpenWorldPilotProjection.Capture(Game);
            var hero = Read<Transform>("_hero").position;
            if (place == Space.AschenzollStation || place == Space.RotwellenHarbour)
            {
                var native = Read<Transform>("_hero").localPosition;
                var projected = place == Space.AschenzollStation ? native + OpenWorldPilotNorthSurface.StationOrigin :
                    new Vector3(558f - native.z, 27.769254f + native.y, -433f + native.x);
                Assert.LessOrEqual(Vector3.Distance(projected, hero), .00025f, "The local actor must be drawn in the exterior");
            }
            Assert.AreEqual(pose.WorldXmm * .001f, hero.x, .15f);
            Assert.AreEqual(pose.WorldZmm * .001f, hero.z, .15f);
            CheckHubImage878($"{spoke} {place}");
            TestContext.WriteLine($"{spoke} settled at {place} {pose.WorldXmm},{pose.WorldZmm}");
        }

        // Test a movement request across the separating rock from the north.
        // On the harbour side east is the legal return, never a station shortcut.
        IEnumerator ApproachReturn878(Spoke spoke)
        {
            Assert.IsTrue(Game.CanBeginPilotNorthReturn);
            if (spoke == Spoke.North)
            {
                for (int i = 0; i < 28 && Game.PlayerZmm < -4300; i++)
                { HubTouch878(Vector2.up); yield return null; HubFrame878(spoke); }
                Assert.GreaterOrEqual(Game.PlayerZmm, -4300);
                Assert.IsFalse(Game.CanBeginPilotNorthReturn);
                for (int i = 0; i < 30; i++)
                {
                    HubTouch878(Vector2.left);
                    yield return null;
                    HubFrame878(spoke);
                    Assert.IsTrue(Game.InAschenzoll && !Game.InFjord && Game.PlayerXmm >= -14000);
                }
                Assert.LessOrEqual(Game.PlayerXmm, -13000, "Actually reached the separating shore");
                Assert.IsFalse(Game.CanStand(-15000, -4000));
                for (int i = 0; i < 32 && Game.PlayerXmm < -450; i++)
                { HubTouch878(Vector2.right); yield return null; HubFrame878(spoke); }
                Assert.LessOrEqual(Math.Abs(Game.PlayerXmm), 500);
            }
            else
            {
                Assert.IsTrue(Game.InFjord && Game.FjordPlace == FjordPlace.HarbourRoad);
                Assert.IsFalse(Game.CanStand(-13000, -4000));
                for (int i = 0; i < 10 && Game.PlayerXmm > -18500; i++)
                { HubTouch878(Vector2.left); yield return null; HubFrame878(spoke); }
                Assert.Less(Game.PlayerXmm, -17600, "Walk away from the harbour landing");
                Assert.IsFalse(Game.CanBeginPilotNorthReturn);
            }
            Assert.IsFalse(Game.Progression.PilotNorthVisit.Value.Returning);
        }

        static void CheckSpokeStep878(OpenWorldPilotProjection.Pose from, OpenWorldPilotProjection.Pose to)
        {
            long dx = to.WorldXmm - from.WorldXmm, dz = to.WorldZmm - from.WorldZmm;
            long speed = ArenaSimulation.PlayerSpeedMmPerTick;
            Assert.LessOrEqual(dx * dx + dz * dz, speed * speed,
                $"One connector tick jumped from {from.WorldXmm},{from.WorldZmm} to {to.WorldXmm},{to.WorldZmm}");
        }

        IEnumerator CrossHub878(Spoke spoke, bool reverse)
        {
            Vector2 direction = spoke == Spoke.North ? (reverse ? Vector2.down : Vector2.up)
                : (reverse ? Vector2.right : Vector2.down);
            long previousDistance = -1, length = 0;
            bool midway = false;
            int moving = 0, stalled = 0;
            for (int frame = 0; frame < 900; frame++)
            {
                var from = OpenWorldPilotProjection.Capture(Game);
                HubTouch878(direction);
                yield return null;
                HubFrame878(spoke);
                if (from.Location == Space.NorthTransit)
                    CheckSpokeStep878(from, OpenWorldPilotProjection.Capture(Game));
                if (reverse && spoke == Spoke.South && Game.Progression.EntryAct == 10)
                    Assert.Less(Game.PlayerXmm, -14000, "No harbour shortcut into Aschenzoll");
                if (!Busy && (reverse ? Land != null : Game.Progression.EntryAct == 10)) break;
                if (Busy) continue;
                long progress;
                if (reverse)
                {
                    var current = Game.Progression.PilotNorthVisit.Value;
                    if (!current.Returning)
                    {
                        if (frame > 36) Assert.Fail($"{spoke} return requires a separate action at {Game.PlayerXmm},{Game.PlayerZmm}");
                        continue;
                    }
                    Assert.AreEqual(spoke, current.Spoke);
                    length = current.LengthMm;
                    progress = length - current.DistanceMm;
                }
                else
                {
                    var current = Game.Progression.PilotNorthTransit.Value;
                    Assert.AreEqual(spoke, current.Spoke);
                    length = current.LengthMm;
                    progress = current.DistanceMm;
                }
                Assert.AreEqual(Space.NorthTransit, OpenWorldPilotProjection.Capture(Game).Location);
                Assert.GreaterOrEqual(progress, previousDistance, "The held finger reversed the route");
                if (previousDistance >= 0)
                    Assert.LessOrEqual(progress - previousDistance, ArenaSimulation.PlayerSpeedMmPerTick, "Skipped connector step");
                if (!midway && progress >= length / 2)
                {
                    var p = OpenWorldPilotProjection.Capture(Game);
                    var surface = Read<OpenWorldPilotNorthSurface>("_pilotNorthSurface");
                    var actor = Read<Transform>("_hero");
                    var point = actor.position;
                    Assert.LessOrEqual(Vector3.Distance(point, surface.WorldFromLocal(actor.localPosition)), .00025f);
                    Assert.AreEqual(p.WorldXmm * .001f, point.x, .15f);
                    Assert.AreEqual(p.WorldZmm * .001f, point.z, .15f);
                    CheckHubImage878($"{spoke} transit reverse={reverse}");
                    midway = true;
                }
                if (progress == previousDistance) stalled++;
                else { stalled = 0; moving++; }
                Assert.Less(stalled, 10, "The active connector lost the original finger");
                previousDistance = progress;
            }
            Assert.IsTrue(midway, "Missing connector midpoint");
            Assert.LessOrEqual(length - previousDistance, ArenaSimulation.PlayerSpeedMmPerTick, "Early destination commit");
            Assert.Greater(moving, 100, "The route must be walked without a shortcut");
            Assert.IsFalse(Busy);
            var landed = Read<ArenaHudTouchCapture>(reverse ? "_resourceTouch" : "_movementTouch");
            Assert.IsTrue(landed.IsCaptured, "The original stick is no longer captured at the landing");
            Assert.AreEqual(phone.GetTouch(0).fingerId, landed.FingerId, "A different finger owns the stick at the landing");
            TestContext.WriteLine($"{spoke} reverse={reverse} progress frames={moving} last distance={previousDistance}");
        }

        IEnumerator WalkHub878(Spoke spoke, bool unlocked)
        {
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            if (unlocked) yield return LoadHubVillage878(spoke);
            Assert.AreEqual(unlocked, Game.Progression.Woodland.ReachedAschenzoll);
            var camera = Read<Camera>("_camera");
            var previousTarget = camera.targetTexture;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            try
            {
                camera.targetTexture = target;
                yield return ReachHubForest878();
                string routeName = spoke == Spoke.South ? "south-route" : "north-route";
                var rows = HubFixture878(spoke, routeName).text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                var path = Array.ConvertAll(rows, row =>
                {
                    var fields = row.Split('\t');
                    return new Vector2Int(int.Parse(fields[0], CultureInfo.InvariantCulture), int.Parse(fields[1], CultureInfo.InvariantCulture));
                });
                yield return WalkHubPath878(spoke, path);
                var goal = path[path.Length - 1];
                var gate = spoke == Spoke.North ? Gate.AschenzollNorth : Gate.RotwellenFjordSouth;
                if (spoke == Spoke.South)
                {
                    // The surrounding 2.6 m gate radius is wider than the sampled
                    // 1 m approach. Proximity or an idle frame cannot start travel.
                    Assert.AreEqual(gate, OpenWorldPilotGates.Nearby(Game));
                    Assert.IsFalse(OpenWorldPilotSpokeGeometry.ValidGate(spoke, Land.Xmm, Land.Zmm));
                    for (int i = 0; i < 4; i++)
                    {
                        yield return null;
                        HubFrame878(spoke);
                        Assert.IsFalse(Game.Progression.PilotNorthTransit.HasValue);
                    }
                }
                bool reached = false;
                for (int frame = 0; frame < 24 && !Game.Progression.PilotNorthTransit.HasValue; frame++)
                {
                    long dx = goal.x - Land.Xmm, dz = goal.y - Land.Zmm;
                    var direction = new Vector2(dx, dz).normalized;
                    if (dx * dx + dz * dz < 350L * 350L) direction = spoke == Spoke.North ? Vector2.up : Vector2.down;
                    HubTouch878(direction);
                    yield return null;
                    HubFrame878(spoke);
                    Assert.IsTrue(Land != null && !Busy);
                    if (OpenWorldPilotGates.Nearby(Game) != gate ||
                        !OpenWorldPilotSpokeGeometry.ValidGate(spoke, Land.Xmm, Land.Zmm)) continue;
                    if (!reached)
                        TestContext.WriteLine($"{spoke} reached valid approach at {Land.Xmm},{Land.Zmm}, frame={frame}");
                    reached = true;
                    if (unlocked && !Game.Progression.PilotNorthTransit.HasValue)
                        Assert.AreEqual(OpenWorldPilotGates.Status.ExistingHandoffRequired, OpenWorldPilotGates.Check(Game, gate));
                    if (!unlocked)
                    {
                        Assert.AreEqual(OpenWorldPilotGates.Status.OriginalStoryLocked, OpenWorldPilotGates.Check(Game, gate));
                        Assert.IsFalse(Game.Progression.PilotNorthTransit.HasValue || Game.Progression.PilotNorthVisit.HasValue);
                    }
                }
                Assert.IsTrue(reached, $"The actual {spoke} gate was never reached: {Land.Xmm},{Land.Zmm}");
                if (!unlocked)
                {
                    Assert.IsFalse(Game.Progression.Woodland.ReachedAschenzoll);
                    yield return HubIdle878(spoke, Space.WildwoodExterior);
                    Assert.AreEqual(2, Game.Progression.EntryAct);
                    yield break;
                }
                Assert.IsTrue(Game.Progression.PilotNorthTransit.HasValue,
                    $"{spoke} was reached on foot but still needs a button at {Land.Xmm},{Land.Zmm}");
                var source = Game.Progression.ResourceLandRoute.Value;
                Assert.IsTrue(OpenWorldPilotSpokeGeometry.ValidGate(spoke, source.Xmm, source.Zmm));
                yield return CrossHub878(spoke, false);
                var place = spoke == Spoke.North ? Space.AschenzollStation : Space.RotwellenHarbour;
                yield return HubIdle878(spoke, place);
                Assert.IsFalse(Forest.isLoaded);
                Assert.AreEqual(source, Game.Progression.PilotNorthVisit.Value.Source);
                Assert.AreEqual(spoke, Game.Progression.PilotNorthVisit.Value.Spoke);
                Assert.AreEqual(OpenWorldPilotSpokeGeometry.LocalArrivalX(spoke), Game.PlayerXmm);
                Assert.AreEqual(OpenWorldPilotSpokeGeometry.LocalArrivalZ(spoke), Game.PlayerZmm);
                Assert.IsTrue(Game.Progression.Woodland.ReachedAschenzoll && !Game.AtJourneyPassage);
                yield return ApproachReturn878(spoke);
                yield return CrossHub878(spoke, true);
                yield return HubIdle878(spoke, Space.WildwoodExterior);
                Assert.IsTrue(ResidentForest && Land != null && Game.Progression.Woodland.ReachedAschenzoll);
                Assert.IsFalse(Game.Progression.PilotNorthVisit.HasValue);
                Assert.AreEqual(gate, OpenWorldPilotGates.Nearby(Game));
                Assert.AreEqual(source.Xmm, Land.Xmm);
                Assert.AreEqual(source.Zmm, Land.Zmm);
                Assert.AreEqual(source.ParkedTick, Game.CurrentTick);
                var maps = Read<JourneyMapCatalog>("_journeyMaps");
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), maps, out var saved));
                Assert.AreEqual(2, saved.EntryAct);
                Assert.IsFalse(saved.PilotNorthVisit.HasValue || saved.PilotNorthTransit.HasValue);
                Assert.AreEqual(source.Xmm, saved.ResourceLandRoute.Value.Xmm);
                Assert.AreEqual(source.Zmm, saved.ResourceLandRoute.Value.Zmm);
            }
            finally
            {
                if (camera != null) camera.targetTexture = previousTarget;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
#endif
