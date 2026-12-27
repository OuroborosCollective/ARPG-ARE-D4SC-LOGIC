#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        // The landmark crossing test compares adjacent views. Here the same side of each
        // gate must retain its scale AND stay put during several ordinary walking ticks.
        // No assumption about transit state, duration, bearing or camera aim between them.
        [UnityTest, Timeout(480000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878CourtGateSideStepsAndReversalKeepTheStreetAndTowerStill()
        {
            var failures = new List<string>();
            int hunger = Game.Progression.HungerStage;
            var supply = Game.Progression.SupplyChoice;
            string serach = Game.Progression.SerachQuestStatus;
            int health = Game.PlayerHealth;
            var day = Game.SkyDay;
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);

            IEnumerator OutAndBack(bool court)
            {
                var sim = Game;
                var start = OpenWorldPilotProjection.Capture(sim);
                var site = court ? OpenWorldPilotProjection.Space.BellCourt : OpenWorldPilotProjection.Space.Village;
                Assert.IsTrue(start.HasWorldPose && start.Location == site && !sim.AtAnyPassage);
                // Both side lanes are clear on the authored map at these checkpoints.
                int sign = court ? -1 : 1;
                long stride = ArenaSimulation.PlayerSpeedMmPerTick * sim.Progression.MoveSpeedBp / 10000;
                long startX = sim.PlayerXmm, startZ = sim.PlayerZmm;
                var prefab = Resources.Load<GameObject>("ARE/Visuals/" + (court ? "EntryCourtWorld" : "EntryVillageWorld"));
                Assert.IsNotNull(prefab);
                var structure = prefab.transform.Find(court ? "Glockenhof/Glockenturm" : "VillagePalisadeRimPass1/SouthWall");
                Assert.IsNotNull(structure);
                var meshes = new HashSet<Mesh>(structure.GetComponentsInChildren<MeshFilter>(true)
                    .Select(f => f.sharedMesh).Where(m => m != null));
                var hero = Read<Transform>("_hero");
                MeshRenderer Locate()
                {
                    if (!court)
                        return village.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>())
                            .Where(r => r.enabled && !r.forceRenderingOff && r.TryGetComponent(out MeshFilter f) && meshes.Contains(f.sharedMesh))
                            .OrderBy(r => r.bounds.SqrDistance(hero.position)).FirstOrDefault();

                    // CourtBellVisual extracts the bronze from the authored tower when
                    // the court becomes live. Follow precisely that tower in this chapter.
                    var art = Resources.Load<CourtBellArt>(CourtBellArt.ResourceKey);
                    Assert.IsTrue(art != null && art.Valid && meshes.Contains(art.SourceMesh));
                    var tower = Read<List<Transform>>("_chapterScenery").Where(t => t != null)
                        .Select(t => t.Find("Art_EntryCourtWorld/Glockenhof/Glockenturm")).Single(t => t != null);
                    var bell = tower.GetComponent<CourtBellVisual>();
                    Assert.IsNotNull(bell);
                    Assert.AreSame(bell, typeof(AshenAtmosphere).GetField("_courtBellVisual", Hidden)
                        .GetValue(Read<AshenAtmosphere>("_atmosphere")));
                    Assert.AreEqual(Game.Progression.Bell != BellState.Broken, bell.BellVisible);
                    Assert.AreEqual(Game.Progression.Bell == BellState.Broken ? 4 : 0, bell.VisibleFragmentCount);
                    var filter = tower.GetComponentsInChildren<MeshFilter>().Single(f => f.sharedMesh == art.TowerWithoutBell);
                    var body = filter.GetComponent<MeshRenderer>();
                    Assert.IsTrue(body.enabled && body.gameObject.activeInHierarchy && !body.forceRenderingOff);
                    Assert.AreEqual(village, body.gameObject.scene);
                    return body;
                }

                var marker = Locate();
                Assert.IsNotNull(marker, site + " needs a live piece of the authored structure");
                Vector3 anchor = marker.bounds.center;
                float maxDrift = 0f, maxError = 0f, farthest = 0f, projected = 0f;
                int moves = 0;
                long previousX = startX, previousZ = startZ;
                ulong previousTick = sim.CurrentTick;
                var observer = runtime.gameObject.AddComponent<ChapelCameraWitness878>();
                try
                {
                    observer.Observe = () =>
                    {
                        Assert.AreSame(sim, Game, "A side step must not take the passage");
                        var pose = OpenWorldPilotProjection.Capture(sim);
                        Assert.IsTrue(pose.HasWorldPose && pose.Location == site);
                        if (sim.PlayerXmm != previousX || sim.PlayerZmm != previousZ)
                        {
                            Assert.AreEqual(previousTick + 1, sim.CurrentTick, "One captured movement tick");
                            moves++;
                        }
                        previousX = sim.PlayerXmm; previousZ = sim.PlayerZmm; previousTick = sim.CurrentTick;
                        var local = new Vector2(sim.PlayerXmm - startX, sim.PlayerZmm - startZ);
                        var world = new Vector2(pose.WorldXmm - start.WorldXmm, pose.WorldZmm - start.WorldZmm);
                        if (local.magnitude > farthest) { farthest = local.magnitude; projected = world.magnitude; }
                        maxError = Mathf.Max(maxError, Mathf.Abs(local.magnitude - world.magnitude));
                        if (marker == null || !marker.gameObject.activeInHierarchy) marker = Locate();
                        Assert.IsNotNull(marker, site + " lost its landmark");
                        Assert.IsTrue(marker.enabled && !marker.forceRenderingOff, site + " disabled its landmark");
                        maxDrift = Mathf.Max(maxDrift, Vector3.Distance(anchor, marker.bounds.center) * 1000f);
                    };
                    yield return null;
                    yield return StickUntil(sign * Vector2.right, () => sign * (sim.PlayerXmm - startX) > stride * 2,
                        site + " walk across the approach", 12);
                    int finger = phone.GetTouch(0).fingerId;
                    yield return StickUntil(-sign * Vector2.right, () => Mathf.Abs(sim.PlayerXmm - startX) < stride / 2f,
                        site + " turn back", 12);
                    Assert.AreEqual(finger, phone.GetTouch(0).fingerId);
                    Assert.AreEqual(TouchPhase.Moved, phone.GetTouch(0).phase);
                    phone.LiftAll();
                    phone.Commit();
                    yield return null;
                    long restX = sim.PlayerXmm, restZ = sim.PlayerZmm;
                    for (int i = 0; i < 3; i++)
                    {
                        phone.Commit();
                        yield return null;
                        Assert.AreEqual(restX, sim.PlayerXmm, "No automatic travel after release");
                        Assert.AreEqual(restZ, sim.PlayerZmm, "No automatic travel after release");
                    }
                    if (observer.Failure != null) throw observer.Failure;
                    Assert.GreaterOrEqual(moves, 5);
                    Assert.Greater(farthest, 2f * stride);
                    Assert.AreEqual(0, phone.TapCount);
                    Assert.IsFalse(sim.AtAnyPassage || sim.GameOver || runtime.SceneOpen || Read<bool>("_storageFault"));
                    CheckPose(site);
                    string report = $"{site} ticks={moves} source=({startX},{startZ}) local={farthest:F1} " +
                        $"world={projected:F1} discrepancy={maxError:F1} landmarkDrift={maxDrift:F1} mm";
                    TestContext.WriteLine(report);
                    // Two millimetres cover integer X/Z quantisation at the two ends of the chord.
                    if (maxError > 2f || maxDrift > 2f) failures.Add(report);
                }
                finally
                {
                    observer.Observe = null;
                    Object.Destroy(observer);
                }
            }

            VillageOnly();
            yield return OutAndBack(false);
            // Use the ordinary passage driver for setup. Do not prescribe its future path.
            var player = new JourneyPlayer(() => runtime, 240);
            try
            {
                PlayerDevice.Scripted = player.Phone;
                yield return player.Travel("court return", 0, ArenaSimulation.ReturnPassageZmm, 2);
                Assert.IsTrue(Game.InCourt && !Game.ArrivalScenePending);
                Assert.AreEqual(0, player.Deaths);
                Assert.AreEqual(0, player.Phone.TapCount);
            }
            finally
            {
                player.Phone.LiftAll();
                PlayerDevice.Scripted = phone;
            }

            // The passage itself must have committed an ordinary checkpoint. A cold read
            // must keep its lawful unlit return, never fabricate a visit or a journal choice.
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var saved));
            Assert.IsTrue(saved.InCourt);
            yield return Reopen();
            yield return null;
            Assert.IsTrue(Game.InCourt && !Game.CheckpointLanternLit && !Game.ArrivalScenePending);
            Assert.AreEqual(OpenWorldPilotProjection.CourtReturnXmm, Game.PlayerXmm);
            Assert.AreEqual(OpenWorldPilotProjection.CourtReturnZmm, Game.PlayerZmm);
            Assert.AreEqual(hunger, Game.Progression.HungerStage);
            Assert.AreEqual(supply, Game.Progression.SupplyChoice);
            Assert.AreEqual(serach, Game.Progression.SerachQuestStatus);
            Assert.AreEqual(health, Game.PlayerHealth);
            Assert.AreEqual(day, Game.SkyDay);
            Assert.IsFalse(Busy || Bridge.HasValue || Game.Progression.ResourceLandRoute.HasValue || runtime.SceneOpen);
            yield return OutAndBack(true);
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }
    }
}
#endif
