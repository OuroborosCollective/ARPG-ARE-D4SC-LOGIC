#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Path = AreArpg.TestFixtures.MansionRouteFixture;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        bool MansionGate876() =>
            (bool)typeof(ArenaRuntime).GetMethod("QueueResourceLand", Hidden).Invoke(runtime, null);

        string MansionStore876()
        {
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.AreEqual(Slot, Key);
            Assert.IsTrue(PlayerPrefs.HasKey(Key));
            return PlayerPrefs.GetString(Key);
        }

        // Like the original mansion fixture, use the actual fixed-step handler
        // for the long authored legs. No direct writes to position or inventory.
        static IEnumerable<int[]> MansionPath876(bool reverse)
        {
            var runs = Path.WalkToOldApproach.Split(' ');
            if (reverse) Array.Reverse(runs);
            foreach (string run in runs)
            {
                int x = run[0] == 'E' ? 10000 : run[0] == 'W' ? -10000 : 0;
                int z = run[0] == 'N' ? 10000 : run[0] == 'S' ? -10000 : 0;
                yield return new[] { reverse ? -x : x, reverse ? -z : z,
                    int.Parse(run.Substring(1), CultureInfo.InvariantCulture) };
            }
        }

        IEnumerator MansionMoves876(IEnumerable<int[]> legs, long goalX, long goalZ)
        {
            var step = typeof(ArenaRuntime).GetMethod("StepResourceLand", Hidden);
            Assert.IsNotNull(step);
            int steps = 0;
            foreach (var leg in legs)
            {
                long length = FixedMath.IntegerSqrt((long)leg[0] * leg[0] + (long)leg[1] * leg[1]);
                long dx = leg[0] * ArenaSimulation.PlayerSpeedMmPerTick / length;
                long dz = leg[1] * ArenaSimulation.PlayerSpeedMmPerTick / length;
                var args = new object[] { (long)leg[0], (long)leg[1] };
                for (int i = 0; i < leg[2]; i++)
                {
                    long x = Land.Xmm, z = Land.Zmm;
                    ulong time = Land.SkyTicks;
                    step.Invoke(runtime, args);
                    Assert.AreEqual(time + 1, Land.SkyTicks);
                    Assert.AreEqual(x + dx, Land.Xmm);
                    Assert.AreEqual(z + dz, Land.Zmm);
                    Assert.AreEqual(-1, Land.ActiveEncounterIndex, "Expected the quiet authored path");
                    Assert.AreEqual(Game.PlayerHealth, Land.ExpeditionHealth);
                    if (++steps % 40 == 0) yield return null;
                }
            }
            Assert.AreEqual(goalX, Land.Xmm);
            Assert.AreEqual(goalZ, Land.Zmm);
        }

        void MansionDoor876(bool entering)
        {
            Assert.IsTrue(Land.CanSetMansion);
            Assert.AreEqual(Path.KeeperXmm, Land.Xmm);
            Assert.AreEqual(Path.KeeperZmm, Land.Zmm);
            ulong time = Land.SkyTicks;
            Assert.IsTrue(MansionGate876());
            Assert.IsFalse(MansionGate876(), "Duplicate door request");
            typeof(ArenaRuntime).GetMethod("StepResourceLand", Hidden).Invoke(runtime, new object[] { 0L, 0L });
            Assert.AreEqual(time + 1, Land.SkyTicks);
            Assert.AreEqual(entering, Land.InMansion);
            Assert.IsFalse(Read<bool>("_resourceUnsaved"));
        }

        void MansionPacks876(ulong tick)
        {
            Assert.AreEqual(-1, Land.ActiveEncounterIndex);
            Assert.AreEqual(Game.PlayerHealth, Land.ExpeditionHealth);
            Assert.IsFalse(Game.GameOver || Game.LootOnGround);
            Assert.IsTrue(Land.HasGatherSeed);
            Assert.AreEqual(9, Land.GatherSpotCount);
            for (int j = 0; j < Land.GatherSpotCount; j++) Assert.AreEqual(0, Land.GatherSpotUses(j));
            int index = 8; // six historical guards, the night scribe and the ford
            Assert.AreEqual(index + 19, Land.EncounterCount);
            for (int i = 0; i < OpenWorldPilotPatrols.Count; i++)
                for (int m = 0; m < OpenWorldPilotPatrols.MemberCount(i); m++)
                {
                    var q = OpenWorldPilotPatrols.Position(i, m, tick);
                    Assert.AreEqual(240 + m * 60, Land.EncounterHealth(index));
                    Assert.AreEqual(q.X, Land.EncounterX(index));
                    Assert.AreEqual(q.Z, Land.EncounterZ(index));
                    index++;
                }
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator Issue876PilotMansionKeepsParkedVillageAndExactExpeditionReceipts()
        {
            // StartVillage owns an isolated slot. Use the same entry interaction,
            // camera and bridge controls as the existing live mansion regression.
            yield return Approach();
            var displayFaults = new List<string>();
            // The expedition ticks while the village stays parked. Observe the actual
            // watcher only after letting the renderer settle on a stationary step.
            IEnumerator ObserveRoom(string phase, bool indoor)
            {
                var hero = Read<Transform>("_hero");
                var watcher = Read<NeuroWaechter>("_neuro");
                Assert.IsNotNull(watcher);
                var index = typeof(NeuroWaechter).GetField("_frameIndex", Hidden);
                Assert.IsNotNull(index);
                long x = Land.Xmm, z = Land.Zmm;
                var expected = new Vector2((OpenWorldPilotProjection.WildwoodOffsetXmm + x) * .001f,
                                           (OpenWorldPilotProjection.WildwoodOffsetZmm + z) * .001f);
                var parked = new Vector2(Game.PlayerXmm * .001f, Game.PlayerZmm * .001f);
                Assert.Greater(Vector2.Distance(parked, expected), NeuroWaechter.PresentationToleranceMetres);
                float worst = 0f;
                const int frames = NeuroWaechter.FailEvidence + 3;
                for (int i = 0; i < frames; i++)
                {
                    int prior = (int)index.GetValue(watcher);
                    yield return null;
                    Assert.AreSame(watcher, Read<NeuroWaechter>("_neuro"));
                    Assert.AreEqual((prior + 1) % NeuroWaechter.FrameWindow, (int)index.GetValue(watcher),
                        "The normal watcher must sample the entire hold");
                    Assert.IsTrue(!Game.GameOver && !Busy && !Read<bool>("_storageFault"));
                    Assert.AreEqual(x, Land.Xmm);
                    Assert.AreEqual(z, Land.Zmm);
                    Assert.AreEqual(indoor, Land.UnderMansionRoof);
                    var pose = OpenWorldPilotProjection.Capture(Game);
                    Assert.AreEqual(indoor ? OpenWorldPilotProjection.Space.MansionInteriorInstance :
                        OpenWorldPilotProjection.Space.WildwoodExterior, pose.Location);
                    Assert.AreEqual(!indoor, pose.HasWorldPose, "Interiors remain separate instances");
                    if (i >= 2)
                        worst = Mathf.Max(worst, Vector2.Distance(expected, new Vector2(hero.position.x, hero.position.z)));
                }
                var node = watcher.Node(NeuroWaechter.Anzeige);
                string row = $"WATCH878 {phase} frames={frames} parkedGap={Vector2.Distance(parked,expected):F3} " +
                    $"visibleGap={worst:F4} state={node.Zustand} score={node.Evidenz} last={node.Nachricht}";
                TestContext.WriteLine(row);
                if (worst > .01f || node.Evidenz != 0 || node.Zustand != NeuroZustand.Ok) displayFaults.Add(row);
            }
            PilotMansionCheckpoint oracle = null;
            ulong priorGateTick = 0;
            for (int visit = 0; visit < 2; visit++)
            {
                Assert.IsTrue(ResourceLandExpedition.CanDepart(Game));
                string parkedSave = Game.SaveHealthCheckpoint();
                Assert.IsTrue(MansionGate876());
                var gate = Bridge.Value;
                if (visit != 0) Assert.Greater(gate.ParkedTick, priorGateTick);
                priorGateTick = gate.ParkedTick;
                oracle = new PilotMansionCheckpoint(parkedSave, gate, oracle);
                yield return ResourceLandPlayTests.CrossToWildwood(runtime);
                yield return Until(() => !Busy && Land != null, "Wildwood arrival", 180);
                Assert.IsTrue(Land.AtBridgeAnchor && !Land.InMansion);
                Assert.AreEqual(gate.ParkedTick, Game.CurrentTick);
                // The initial save precedes the first ordinary outdoor tick.
                oracle.At("departure", MansionStore876(), oracle.InitialPatrol, 0, false, Land.ReturnXmm, Land.ReturnZmm);
                MansionPacks876(oracle.InitialPatrol + Land.SkyTicks);
                ulong outside = oracle.InitialPatrol, start = 0;
                if (visit == 0)
                {
                    yield return MansionMoves876(MansionPath876(false), Path.WalkEndXmm, Path.WalkEndZmm);
                    yield return MansionMoves876(Path.OntoOldApproach, Path.OldApproachXmm, Path.OldApproachZmm);
                    yield return MansionMoves876(Path.Forecourt, Path.PorchXmm, Path.PorchZmm);
                    yield return MansionMoves876(Path.Keeper, Path.KeeperXmm, Path.KeeperZmm);
                    yield return ObserveRoom("porch", false);
                    outside += Land.SkyTicks;
                    MansionDoor876(true);
                    // The door changes phase before combat. Sky continues under
                    // the roof, while the patrol remains at its last outdoor tick.
                    oracle.At("door", MansionStore876(), outside, Land.SkyTicks, true, Path.KeeperXmm, Path.KeeperZmm);
                    yield return MansionMoves876(Path.Hall, Path.HallXmm, Path.HallZmm);
                    yield return MansionMoves876(Path.Salon, Path.SalonXmm, Path.SalonZmm);
                    yield return MansionMoves876(Path.Book, Path.BookXmm, Path.BookZmm);
                    yield return MansionMoves876(Path.Gallery, Path.GalleryXmm, Path.GalleryZmm);
                    yield return MansionMoves876(Path.Sacristy, Path.SacristyXmm, Path.SacristyZmm);
                    Assert.IsFalse(MansionGate876(), "No passage from inside the sacristy");
                    Assert.IsTrue(Land.UnderMansionRoof);
                    MansionPacks876(outside);
                    yield return ObserveRoom("sacristy", true);
                    ulong savedSky = Land.SkyTicks;
                    var pause = typeof(ArenaRuntime).GetMethod("OnApplicationPause", Hidden);
                    pause.Invoke(runtime, new object[] { true });
                    string saved;
                    try
                    {
                        saved = MansionStore876();
                        oracle.At("sacristy", saved, outside, savedSky, true, Path.SacristyXmm, Path.SacristyZmm);
                    }
                    finally { pause.Invoke(runtime, new object[] { false }); }
                    var previousGame = Game;
                    yield return Reopen();
                    yield return Until(() => !Busy && Land != null, "Reopen in the sacristy", 180);
                    Assert.AreNotSame(previousGame, Game);
                    Assert.IsTrue(Land.InMansion && Land.UnderMansionRoof);
                    Assert.AreEqual(Path.SacristyXmm, Land.Xmm);
                    Assert.AreEqual(Path.SacristyZmm, Land.Zmm);
                    Assert.AreEqual(saved, MansionStore876());
                    Assert.AreEqual(gate.ParkedTick, Game.CurrentTick);
                    Assert.GreaterOrEqual(Land.SkyTicks, savedSky);
                    yield return ObserveRoom("sacristy-cold", true);
                    MansionPacks876(outside);
                    yield return MansionMoves876(Path.Reversed(Path.Sacristy), Path.GalleryXmm, Path.GalleryZmm);
                    yield return MansionMoves876(Path.Reversed(Path.Gallery), Path.BookXmm, Path.BookZmm);
                    yield return MansionMoves876(Path.Reversed(Path.Book), Path.SalonXmm, Path.SalonZmm);
                    yield return MansionMoves876(Path.Reversed(Path.Salon), Path.HallXmm, Path.HallZmm);
                    yield return MansionMoves876(Path.Reversed(Path.Hall), Path.KeeperXmm, Path.KeeperZmm);
                    start = Land.SkyTicks;
                    MansionDoor876(false);
                    oracle.At("porch", MansionStore876(), outside + 1, Land.SkyTicks, false, Path.KeeperXmm, Path.KeeperZmm);
                    yield return MansionMoves876(Path.Reversed(Path.Keeper), Path.PorchXmm, Path.PorchZmm);
                    yield return MansionMoves876(Path.Reversed(Path.Forecourt), Path.OldApproachXmm, Path.OldApproachZmm);
                    yield return MansionMoves876(Path.Reversed(Path.OntoOldApproach), Path.WalkEndXmm, Path.WalkEndZmm);
                    yield return MansionMoves876(MansionPath876(true), Land.ReturnXmm, Land.ReturnZmm);
                }
                // The second outing immediately turns around. It must inherit
                // the entire patrol and use the new village tick for gathering.
                Assert.IsTrue(Land.AtBridgeAnchor);
                outside += Land.SkyTicks - start;
                MansionPacks876(outside);
                ulong expectedSky = Land.SkyTicks + 1;
                Assert.IsTrue(MansionGate876());
                Assert.IsFalse(MansionGate876(), "Duplicate return request");
                yield return ResourceLandPlayTests.CrossToVillage(runtime);
                VillageOnly();
                string home = MansionStore876();
                // One final live outdoor tick commits the return at the anchor.
                Assert.IsTrue(CharacterProgression.TryLoad(home, out var changed));
                Assert.IsTrue(changed.TryGetSection("openworld-pilot-moon.v1", out var recordedMoon));
                changed.SetSection("openworld-pilot-moon.v1", recordedMoon == "1" ? "2" : "1");
                string wrongMoon = changed.SaveString();
                Assert.IsTrue(CharacterProgression.TryLoad(wrongMoon, out var roundTrip));
                Assert.AreEqual(wrongMoon, roundTrip.SaveString());
                StringAssert.Contains("changed section openworld-pilot-moon.v1",
                    Assert.Throws<System.IO.InvalidDataException>(() =>
                        oracle.Home(wrongMoon, outside + 1, expectedSky)).Message);
                oracle.Home(home, outside + 1, expectedSky);
                Assert.AreEqual(gate.ParkedTick, Game.CurrentTick);
                Assert.AreEqual(home, Game.SaveHealthCheckpoint());
                yield return Reopen();
                VillageOnly();
                Assert.AreEqual(home, MansionStore876());
                Assert.AreEqual(gate.AnchorXmm, Game.PlayerXmm);
                Assert.AreEqual(gate.AnchorZmm, Game.PlayerZmm);
                Assert.IsTrue(ResourceLandExpedition.CanDepart(Game));
                TestContext.WriteLine($"Pilot mansion visit {visit + 1} parked={gate.ParkedTick}, patrol={outside + 1}");
                yield return null;
            }
            Assert.IsEmpty(displayFaults, string.Join("\n", displayFaults));
        }
    }
}
#endif
