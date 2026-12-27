#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Globalization;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Geometry = AreArpg.Core.OpenWorldPilotSpokeGeometry;
using Spoke = AreArpg.Core.OpenWorldPilotSpoke;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        // Cold-start fixture for a short landing test. Walk the published route
        // in Core, with encounters and the real eligibility checks at both ends.
        // The separate full-length touch journeys still own end-to-end coverage.
        static void WalkToSpoke878(ArenaSimulation game, Spoke spoke, byte[] data, string route)
        {
            void Walk(long x, long z) { game.SetMoveInput(x, z); game.Step(); }
            Assert.IsTrue(game.IsVillage && game.Progression.Woodland.ReachedAschenzoll);
            for (int i = 0; i < 100 && !ResourceLandExpedition.CanDepart(game); i++)
            {
                long dx = ResourceLandExpedition.EntranceXmm - game.PlayerXmm;
                long dz = ResourceLandExpedition.EntranceZmm - game.PlayerZmm;
                if (Math.Abs(dx) > 500) Walk(Math.Sign(dx) * 10000, 0);
                else Walk(0, Math.Sign(dz) * 10000);
            }
            Assert.IsTrue(OpenWorldPilotBridge.TryBeginDeparture(game));
            for (int i = 0; i < 410; i++)
            {
                var bridge = game.Progression.OpenWorldPilotTransit.Value;
                if (bridge.DistanceMm == bridge.LengthMm) break;
                Walk(10000, 0);
            }
            var land = new ResourceLandExpedition(data, true);
            Assert.IsTrue(OpenWorldPilotBridge.TryCompleteDeparture(game, land) && land.AtReturn);
            var rows = route.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            long radius = ArenaSimulation.PlayerSpeedMmPerTick * game.Progression.MoveSpeedBp / 20000 + 20;
            bool north = spoke == Spoke.North;
            for (int i = 1; i < rows.Length; i++)
            {
                var pair = rows[i].Split('\t');
                int tx = int.Parse(pair[0], CultureInfo.InvariantCulture), tz = int.Parse(pair[1], CultureInfo.InvariantCulture);
                int stale = 0;
                long best = long.MaxValue;
                for (int step = 0; ; step++)
                {
                    long dx = tx - land.Xmm, dz = tz - land.Zmm, d2 = dx * dx + dz * dz;
                    if (d2 <= radius * radius && i < rows.Length - 1) break;
                    if (d2 < best) { best = d2; stale = 0; } else stale++;
                    Assert.IsTrue(step <= 160 && stale <= 30, $"Blocked on {spoke} route at {i}");
                    float len = Math.Max(1f, MathF.Sqrt(d2)), x = dx / len, z = dz / len;
                    if (stale > 0)
                    {
                        float angle = (stale % 2 == 0 ? -1 : 1) * ((stale + 1) / 2) * 8f * (MathF.PI / 180f);
                        float c = MathF.Cos(angle), s = MathF.Sin(angle);
                        (x, z) = (x * c - z * s, x * s + z * c);
                    }
                    if (i == rows.Length - 1 && d2 < 350L * 350L) { x = 0; z = north ? 1 : -1; }
                    bool free = land.ActiveEncounterIndex < 0;
                    long ix = (long)MathF.Round(x * 10000), iz = (long)MathF.Round(z * 10000), oldZ = land.Zmm;
                    land.AdvanceSkyTick();
                    land.Step(ix, iz, game.Progression.MoveSpeedBp);
                    bool outward = north ? iz > Math.Abs(ix) && land.Zmm > oldZ : -iz > Math.Abs(ix) && land.Zmm < oldZ;
                    if (!free || !outward || !Geometry.ValidGate(spoke, land.Xmm, land.Zmm)) continue;
                    Assert.AreEqual(OpenWorldPilotGates.Status.ExistingHandoffRequired,
                        OpenWorldPilotGates.Check(game, Geometry.Gate(spoke)));
                    Assert.IsTrue(north ? game.TryBeginPilotNorthTransit() : game.TryBeginPilotSouthTransit());
                    return;
                }
            }
            Assert.Fail("Did not reach the unlocked " + spoke + " gate");
        }

        static string ApproachLanding878(ArenaSimulation game, Spoke spoke, int remainingSteps)
        {
            for (int i = 0; i < 800; i++)
            {
                var trip = game.Progression.PilotNorthTransit.Value;
                long left = trip.LengthMm - trip.DistanceMm;
                if (left <= remainingSteps * ArenaSimulation.PlayerSpeedMmPerTick)
                {
                    Assert.Greater(left, 0);
                    game.SetMoveInput(0, 0);
                    return game.SaveHealthCheckpoint();
                }
                game.SetMoveInput(0, spoke == Spoke.North ? 10000 : -10000);
                game.Step();
            }
            throw new InvalidOperationException("Connector blocked");
        }

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878HeldTouchReachesRotwellenAnchorBeforeItsNextOrdinaryStep() =>
            HoldAcrossLanding878(Spoke.South);

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878HeldTouchReachesAschenzollAnchorBeforeItsNextOrdinaryStep() =>
            HoldAcrossLanding878(Spoke.North);

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878EveryHeldStepOntoTheHarbourRespectsWorldDistance() =>
            HoldAcrossLanding878(Spoke.South, true);

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878EveryHeldStepOntoTheStationRespectsWorldDistance() =>
            HoldAcrossLanding878(Spoke.North, true);

        IEnumerator HoldAcrossLanding878(Spoke spoke, bool measureStride = false)
        {
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            var maps = Read<JourneyMapCatalog>("_journeyMaps");
            var seed = (ulong)typeof(ArenaSimulation).GetField("_runSeed", Hidden).GetValue(Game);
            var catalog = (LootCatalog)typeof(ArenaSimulation).GetField("_lootCatalog", Hidden).GetValue(Game);
            ArenaSimulation Load(string raw)
            {
                Assert.IsTrue(CharacterProgression.TryLoad(raw, maps, out var saved));
                saved.Social.EnableForge();
                saved.UseCombatV2();
                var checkpoint = new ArenaSimulation(saved.HealthCheckpointSeedOr(seed), saved,
                    saved.UnlockedCryptDepth, catalog, maps);
                Assert.IsTrue(checkpoint.ResumeHealthCheckpoint());
                return checkpoint;
            }
            var source = Load(HubFixture878(spoke, "actual-unlocked-village").text);
            WalkToSpoke878(source, spoke, Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood").bytes,
                HubFixture878(spoke, spoke == Spoke.North ? "north-route" : "south-route").text);
            string near = ApproachLanding878(source, spoke, measureStride ? 24 : 6);
            PlayerPrefs.SetString(Key, near);
            PlayerPrefs.Save();
            yield return Reopen();
            yield return Until(() => !Busy && Land != null, "Reopen the original connector", 180);
            Assert.AreEqual(source.Progression.PilotNorthTransit, Game.Progression.PilotNorthTransit);
            Assert.IsTrue(Forest.isLoaded);
            var axis = spoke == Spoke.North ? Vector2.up : Vector2.down;
            // The original Wildwood outing owns the light at both ends of this path.
            // Compare the last crossing frame with the committed station, not elapsed wall time.
            ulong connectorSky = WorldSkyClock.CurrentLunarTicks(Game);
            Assert.Greater(Land.SkyTicks, 0UL, "A fresh sky would conceal a missing outing offset");
            HubTouch878(axis);
            int finger = phone.GetTouch(0).fingerId;
            int walked = 0;
            for (int frame = 0; frame < 300; frame++)
            {
                var before = OpenWorldPilotProjection.Capture(Game);
                if (before.Location == OpenWorldPilotProjection.Space.NorthTransit && !Busy)
                    connectorSky = WorldSkyClock.CurrentLunarTicks(Game);
                yield return null;
                HubFrame878(spoke);
                if (measureStride && before.Location == OpenWorldPilotProjection.Space.NorthTransit)
                {
                    var after = OpenWorldPilotProjection.Capture(Game);
                    long mx = after.WorldXmm - before.WorldXmm, mz = after.WorldZmm - before.WorldZmm;
                    long limit = ArenaSimulation.PlayerSpeedMmPerTick;
                    Assert.IsTrue(after.HasWorldPose);
                    Assert.LessOrEqual(mx * mx + mz * mz, limit * limit,
                        $"{spoke} held displacement ({mx},{mz}) mm in one 100 ms tick");
                    if (mx != 0 || mz != 0) walked++;
                }
                if (!Busy && Game.Progression.EntryAct == 10) break;
                phone.Commit();
                Assert.AreEqual(finger, phone.GetTouch(0).fingerId);
                Assert.AreEqual(TouchPhase.Moved, phone.GetTouch(0).phase);
            }
            if (measureStride) Assert.GreaterOrEqual(walked, 20);
            Assert.IsFalse(Busy);
            Assert.AreEqual(10, Game.Progression.EntryAct);
            Assert.AreEqual(spoke, Game.Progression.PilotNorthVisit.Value.Spoke);
            Assert.AreEqual(finger, Read<ArenaHudTouchCapture>("_movementTouch").FingerId);
            var cold = Load(PlayerPrefs.GetString(Key));
            Assert.AreEqual(10, cold.Progression.EntryAct);
            Assert.AreEqual(Geometry.LocalArrivalX(spoke), cold.PlayerXmm);
            Assert.AreEqual(Geometry.LocalArrivalZ(spoke), cold.PlayerZmm);
            long x = Game.PlayerXmm, z = Game.PlayerZmm;
            ulong tick = Game.CurrentTick;
            ulong landingSky = WorldSkyClock.CurrentLunarTicks(Game);
            ulong savedSky = WorldSkyClock.CurrentLunarTicks(cold);
            var sky = RenderSettings.skybox;
            float cloud = sky != null && sky.HasProperty("_CloudPhase") ? sky.GetFloat("_CloudPhase") : float.NaN;
            // Keep the original contact at its physical screen location through the rebase.
            phone.Commit();
            Assert.AreEqual(TouchPhase.Moved, phone.GetTouch(0).phase);
            Assert.AreEqual(finger, phone.GetTouch(0).fingerId);
            yield return null;
            HubFrame878(spoke);
            long dx = Game.PlayerXmm - x, dz = Game.PlayerZmm - z;
            TestContext.WriteLine($"{spoke} saved=({cold.PlayerXmm},{cold.PlayerZmm}) arrival=({x},{z}) " +
                $"next=({dx},{dz}) ticks={cold.CurrentTick}/{tick}/{Game.CurrentTick}");
            Assert.AreEqual(tick + 1, Game.CurrentTick, "First ordinary 100 ms tick");
            Assert.Greater(spoke == Spoke.North ? dz : -dx, 0, "Held movement must continue immediately");
            Assert.LessOrEqual(dx * dx + dz * dz, ArenaSimulation.PlayerSpeedMmPerTick * ArenaSimulation.PlayerSpeedMmPerTick);
            Assert.AreEqual(cold.PlayerXmm, x, "The landing frame must show the committed X");
            Assert.AreEqual(cold.PlayerZmm, z, "The landing frame must show the committed Z");
            Assert.AreEqual(cold.CurrentTick, tick, "The landing already advanced its new world");
            TestContext.WriteLine($"SKY878 {spoke} connector={connectorSky} landing={landingSky} saved={savedSky} cloud={cloud} next={WorldSkyClock.CurrentLunarTicks(Game)}");
            Assert.AreEqual(connectorSky, landingSky, "Light jumped while committing the destination");
            Assert.AreEqual(landingSky, savedSky, "The first cold station frame lost the outing");
            Assert.AreEqual(WorldSkyClock.LunarTicks(landingSky + 1), WorldSkyClock.CurrentLunarTicks(Game));
            Assert.AreEqual(2f * Mathf.PI * WorldSkyClock.PhaseTicks(landingSky) / (float)WorldSkyClock.TicksPerDay,
                cloud, .001f, "The sky material did not follow the original outing");
        }
    }
}
#endif
