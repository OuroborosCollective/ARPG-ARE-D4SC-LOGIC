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

        // Examine both imported views. Removing the rocks or culling vegetation
        // on the approach must not make the clearance check pass.
        [UnityTest, Timeout(540000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue331ProcessionPropsClearTheWalkFromBothSides()
        {
            VillageOnly();
            var faults = new List<string>();
            var hero = Read<Transform>("_hero");
            var approach = new List<(Mesh mesh, Matrix4x4 pose)>();
            void Check(string stage, bool court)
            {
                Assert.AreSame(hero, Read<Transform>("_hero"));
                Assert.AreEqual(village, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                var origin = Read<Transform>("_exteriorOrigin");
                var root = origin.GetComponentsInChildren<Transform>()
                    .Single(t => t.name == (court ? "Art_EntryCourtWorld" : "Bell courtyard verge"));
                var lawn = court ? root.Find("Glockenhof") : root;
                Assert.IsNotNull(lawn);
                var faces = new List<MeshRenderer>();
                foreach (Transform piece in lawn)
                {
                    if (piece.name != "Schiefergrat" && piece.name != "Schieferfindling" &&
                        piece.name != "Witwengras" && piece.name != "Rispengras") continue;
                    var visible = piece.GetComponentsInChildren<MeshRenderer>()
                        .Where(r => r.enabled && !r.forceRenderingOff).ToArray();
                    Assert.IsNotEmpty(visible, stage + " " + piece.name);
                    faces.AddRange(visible);
                }
                if (approach.Count == 0)
                {
                    Assert.GreaterOrEqual(faces.Count, 56, "The complete near verge must be present");
                    foreach (var r in faces) approach.Add((r.GetComponent<MeshFilter>().sharedMesh, r.transform.localToWorldMatrix));
                }
                else
                {
                    var remaining = faces.ToList();
                    var axes = new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.forward };
                    foreach (var (mesh, pose) in approach)
                    {
                        int i = remaining.FindIndex(r => r.GetComponent<MeshFilter>().sharedMesh == mesh &&
                            axes.All(a => Vector3.Distance(pose.MultiplyPoint3x4(a), r.transform.TransformPoint(a)) < .002f));
                        if (i < 0) faults.Add(stage + " lost or moved " + mesh.name);
                        else remaining.RemoveAt(i);
                    }
                }
                if (court)
                {
                    foreach (var group in new[] { "Prozessionslichter", "Aschewehen", "Einzelpflanzen" })
                    {
                        var part = root.Find(group);
                        Assert.IsNotNull(part);
                        var active = part.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && !r.forceRenderingOff).ToArray();
                        Assert.IsNotEmpty(active, group);
                        faces.AddRange(active);
                    }
                }
                EntryJourneyRuntimeTests.CheckCourtVerges331(root, faces, stage, faults);
            }

            Check("village", false);
            var player = new JourneyPlayer(() => runtime, 300);
            try
            {
                PlayerDevice.Scripted = player.Phone;
                yield return player.Travel("court", 0, ArenaSimulation.ReturnPassageZmm, 2);
                Assert.IsTrue(Game.InCourt && !Game.ArrivalScenePending);
                Check("court", true);
                yield return player.Travel("village", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                yield return player.Frame();
                Assert.IsTrue(Game.IsVillage && !Game.GameOver);
                Check("return", false);
                Assert.Zero(player.Deaths);
                Assert.Zero(player.Phone.TapCount);
                Assert.IsEmpty(faults, string.Join("\n", faults));
            }
            finally
            {
                player.Phone.LiftAll();
                PlayerDevice.Scripted = phone;
            }
        }

        // Check the emitted village mesh itself. Looking for a nearby paving
        // renderer cannot detect a second terrain surface above the player's feet.
        void CheckPilgrimRelief878(List<string> faults)
        {
            var origin = Read<Transform>("_exteriorOrigin");
            Assert.IsNotNull(origin);
            var terrain = origin.GetComponentsInChildren<BorderlandLandscape>()
                .Single(x => x.name == "WorldForge_" + RegionNetwork.Aschengrenze);
            var surface = terrain.GetComponent<MeshRenderer>();
            Assert.IsTrue(surface.enabled && !surface.forceRenderingOff);
            var mesh = terrain.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(mesh.isReadable);
            var v = mesh.vertices;
            for (int index = 0; index < v.Length; index++)
                v[index] = terrain.transform.TransformPoint(v[index]);
            int[] indices = mesh.triangles;
            float highest = float.NegativeInfinity;
            Vector3 at = default;
            int samples = 0;
            // Village and court share a world frame. Sample the centre and
            // both shoulders of the south path, including the gate landing.
            for (long z = -30000; z >= OpenWorldPilotPilgrimWalk.CourtOriginZmm; z -= 500)
                for (long x = -800; x <= 800; x += 800)
                {
                    float top = float.NegativeInfinity;
                    float px = x * .001f, pz = z * .001f;
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        Vector3 a = v[indices[i]], ab = v[indices[i+1]] - a, ac = v[indices[i+2]] - a;
                        float det = ab.x * ac.z - ab.z * ac.x;
                        if (Mathf.Abs(det) < .000001f) continue;
                        float s = ((px - a.x) * ac.z - (pz - a.z) * ac.x) / det;
                        float t = (ab.x * (pz - a.z) - ab.z * (px - a.x)) / det;
                        if (s >= -.00001f && t >= -.00001f && s + t <= 1.00001f)
                            top = Mathf.Max(top, a.y + ab.y * s + ac.y * t);
                    }
                    Assert.IsFalse(float.IsNegativeInfinity(top), $"Missing village terrain at {x},{z}");
                    float excess = top - OpenWorldPilotPilgrimWalk.FloorYmm(x, z) * .001f;
                    if (excess > highest) { highest = excess; at = new Vector3(px, top, pz); }
                    samples++;
                }
            TestContext.WriteLine($"RELIEF878 samples={samples} maximum={highest:F3}m at {at:F3}");
            if (highest > .025f) faults.Add($"Village terrain above pilgrim path by {highest:F3}m at {at:F3}");
        }

        // The visible doorway, monument and residents belong to both views of the
        // same court. Read the actual projected roots, including their door pose.
        Dictionary<string, Matrix4x4> CourtEntrance878(string stage, List<string> failures)
        {
            var result = new Dictionary<string, Matrix4x4>();
            var parts = Read<Transform>("_exteriorOrigin").GetComponentsInChildren<Transform>();
            void Require(string name, bool expected = true)
            {
                var candidates = parts.Where(t => t.name == name &&
                    t.GetComponentsInChildren<Renderer>().Any(r => r.enabled && !r.forceRenderingOff)).ToArray();
                var roots = candidates.Where(t => !candidates.Any(other => t != other && t.IsChildOf(other))).ToArray();
                if (roots.Length != (expected ? 1 : 0))
                    failures.Add($"{stage} {name} has {roots.Length} visible roots, expected {(expected ? 1 : 0)}");
                if (roots.Length == 1) result.Add(name, roots[0].localToWorldMatrix);
            }
            Require("Kinderkapelle_Wand_Links");
            Require("Kinderkapelle_Wand_Rechts");
            Require("Kinderkapelle_Tuersturz");
            Require("Kinderkapelle_Tuerblatt_Links");
            Require("Kinderkapelle_Tuerblatt_Rechts");
            Require("ARE_Engelempore");
            Require("Glockenwacht");
            Require("Dochtpilger", false);
            Require(CourtLore.SerachName, Game.Progression.SerachPerson.CanSpeak);
            TestContext.WriteLine($"PORCH878 {stage} open={Game.Progression.ChildChapelOpen} " +
                $"serach={Game.Progression.SerachPerson.CanSpeak} roots={string.Join(", ", result.Keys)}");
            return result;
        }

        void CompareCourtEntrance878(Dictionary<string, Matrix4x4> before, string stage, List<string> failures)
        {
            var after = CourtEntrance878(stage, failures);
            foreach (var item in before)
            {
                if (!after.TryGetValue(item.Key, out var matrix)) { failures.Add(stage + " lost " + item.Key); continue; }
                foreach (var axis in new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.forward })
                {
                    if ((item.Value.MultiplyPoint3x4(axis) - matrix.MultiplyPoint3x4(axis)).sqrMagnitude <= .02f * .02f) continue;
                    failures.Add(stage + " geometry moved at " + item.Key);
                    break;
                }
            }
        }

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

                    // The gate tower persists between both sides of the arch. The
                    // temporary chapter copy must no longer own a visible bell.
                    var art = Resources.Load<CourtBellArt>(CourtBellArt.ResourceKey);
                    Assert.IsTrue(art != null && art.Valid && meshes.Contains(art.SourceMesh));
                    var persistent = Read<Transform>("_gateTower");
                    Assert.IsNotNull(persistent);
                    Assert.IsTrue(persistent.gameObject.activeInHierarchy);
                    Assert.AreEqual(structure.name, persistent.name);
                    Assert.IsTrue(persistent.IsChildOf(Read<Transform>("_gateBuildings")));
                    Assert.IsFalse(Read<List<Transform>>("_chapterScenery").Where(t => t != null)
                        .Select(t => t.Find("Art_EntryCourtWorld/Glockenhof/Glockenturm"))
                        .Any(t => t != null && t.gameObject.activeInHierarchy), "A second live court tower survived");
                    var tower = persistent.GetComponentsInChildren<CourtBellVisual>().Single().transform;
                    Assert.AreSame(persistent, tower.parent);
                    var bell = tower.GetComponent<CourtBellVisual>();
                    Assert.IsNotNull(bell);
                    Assert.IsTrue(bell.isActiveAndEnabled);
                    Assert.AreSame(bell, Read<CourtBellVisual>("_gateBell"));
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
            CheckPilgrimRelief878(failures);
            var entrance = CourtEntrance878("approach", failures);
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

            CompareCourtEntrance878(entrance, "arrival", failures);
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
            CompareCourtEntrance878(entrance, "reopen", failures);
            yield return OutAndBack(true);
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }
    }
}
#endif
