#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Place878 = AreArpg.Core.OpenWorldPilotProjection.Space;
using Object = UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        // #878. No replacement world, direct passage calls, route flags or pose writes
        // during the outdoor journey. The real runtime receives stick and UI touches.
        [UnityTest, Timeout(3600000), Category("PlayerRun")]
        public IEnumerator Issue878OutdoorJoinsStayVisibleAndGroundedThroughSevenCrossings()
        {
            yield return OutdoorJourney878(false);
        }

        // Keep one actual game alive from the opening fight through all seven
        // district crossings. At the eastern sign hand the same finger to the
        // bridge, the loaded Wildwood and both return projections.
        [UnityTest, Timeout(7200000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878NewJourneyWalksPastTheMillToWildwoodAndBack()
        {
            yield return OutdoorJourney878(true);
        }

        IEnumerator ContinueToWildwood878(JourneyPlayer player, List<string> faults)
        {
            const string zone = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
            Assert.IsFalse(SceneManager.GetSceneByPath(zone).isLoaded, "Existing Wildwood session");
            Assert.IsTrue(Game.IsVillage && !Game.GameOver);
            Assert.IsNull(WorldRuntimeField("_scriptedMove"));
            yield return player.Settle();
            yield return player.PickUpAll();
            Assert.IsFalse(Game.LootOnGround);
            yield return player.WalkTo("village east road", () => new Vector2Int(15000, 0), 750);
            yield return player.Settle();
            Assert.IsFalse(Game.Progression.OpenWorldPilotTransit.HasValue);
            Assert.IsFalse(Game.Progression.ResourceLandRoute.HasValue);
            var sameVillage = Game;
            int hunger = Game.Progression.HungerStage;
            var supply = Game.Progression.SupplyChoice;
            var phone = player.Phone;
            Assert.IsFalse(phone.StickDown || phone.Busy);
            int taps = phone.TapCount, finger = -1;
            var camera = (Camera)WorldRuntimeField("_camera");
            var rig = (ArenaCameraRig)WorldRuntimeField("_cameraRig");
            var hero = (Transform)WorldRuntimeField("_hero");
            var fade = (Image)WorldRuntimeField("_hudFade");
            var before = OpenWorldPilotProjection.Capture(Game);
            Assert.AreEqual(Place878.Village, before.Location);
            long limit = ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000L;
            var order = new[] { Place878.Village, Place878.BridgeTransit, Place878.WildwoodExterior,
                Place878.BridgeTransit, Place878.Village };
            int index = 0, east = 1, eastSteps = 0;
            OpenWorldPilotTransitState? departure = null;
            InspectJoin878("08-east-road", faults);
            for (int i = 0; i < 1400 && index < order.Length - 1; i++)
            {
                float yaw = rig.ViewYaw * Mathf.Deg2Rad;
                phone.Stick(player.Layout, new Vector2(east * Mathf.Cos(yaw), east * Mathf.Sin(yaw)));
                phone.Commit();
                Assert.AreEqual(1, phone.TouchCount);
                var touch = phone.GetTouch(0);
                if (i == 0) finger = touch.fingerId;
                Assert.AreEqual(finger, touch.fingerId);
                Assert.AreEqual(i == 0 ? TouchPhase.Began : TouchPhase.Moved, touch.phase);
                Assert.AreEqual(taps, phone.TapCount);
                yield return null;
                Assert.AreSame(sameVillage, Game);
                Assert.IsFalse(Game.GameOver || (bool)WorldRuntimeField("_storageFault"));
                var now = OpenWorldPilotProjection.Capture(Game);
                Assert.IsTrue(before.HasWorldPose && now.HasWorldPose, "Frame " + i + " " + now.Location);
                long dx = now.WorldXmm - before.WorldXmm, dz = now.WorldZmm - before.WorldZmm;
                Assert.LessOrEqual(checked(dx * dx + dz * dz), limit * limit,
                    $"Frame {i}: {before.Location} to {now.Location} ({dx},{dz}) at {limit} mm");
                Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask != 0, "Camera lost on frame " + i);
                Assert.IsFalse(fade.isActiveAndEnabled && fade.color.a > .001f, "Fade on frame " + i);
                Assert.AreEqual(now.WorldXmm * .001f, hero.position.x, .95f, "Visual X on frame " + i);
                Assert.AreEqual(now.WorldZmm * .001f, hero.position.z, .95f, "Visual Z on frame " + i);
                if (now.Location == Place878.BridgeTransit)
                {
                    var path = (OpenWorldPilotBridgeSurface)WorldRuntimeField("_pilotBridgeSurface");
                    Assert.IsNotNull(path);
                    Assert.IsTrue(path.TryGround(hero.position.x, hero.position.z, out float ground));
                    Assert.AreEqual(ground + 1.05f, hero.position.y, .025f);
                }
                if (now.Location != before.Location)
                {
                    index++;
                    Assert.AreEqual(order[index], now.Location);
                    var bridge = Game.Progression.OpenWorldPilotTransit;
                    Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
                    Assert.AreEqual(hunger, saved.HungerStage);
                    Assert.AreEqual(supply, saved.SupplyChoice);
                    Assert.IsTrue(saved.Road.FavorClaimed);
                    if (index == 1)
                    {
                        Assert.IsTrue(bridge.HasValue && !bridge.Value.Returning);
                        departure = bridge;
                        Assert.AreEqual(bridge, saved.OpenWorldPilotTransit);
                    }
                    if (index == 2)
                    {
                        Assert.IsFalse(bridge.HasValue || saved.OpenWorldPilotTransit.HasValue);
                        Assert.IsTrue(Game.ActiveResourceLand != null && Game.ActiveResourceLand.AtReturn);
                        Assert.AreEqual(zone, SceneManager.GetActiveScene().path);
                        Assert.IsTrue(saved.ResourceLandRoute.HasValue);
                        Assert.AreEqual(departure.Value.ParkedTick, saved.ResourceLandRoute.Value.ParkedTick);
                        Assert.AreEqual(departure.Value.Seed, saved.ResourceLandRoute.Value.VillageSeed);
                    }
                    if (index == 3)
                    {
                        Assert.IsTrue(bridge.HasValue && bridge.Value.Returning);
                        Assert.AreEqual(departure.Value.AnchorXmm, bridge.Value.AnchorXmm);
                        Assert.AreEqual(departure.Value.AnchorZmm, bridge.Value.AnchorZmm);
                        Assert.IsFalse(SceneManager.GetSceneByPath(zone).isLoaded || saved.ResourceLandRoute.HasValue);
                        Assert.AreEqual(bridge, saved.OpenWorldPilotTransit);
                    }
                    if (index == 4)
                    {
                        Assert.AreEqual(_scene, SceneManager.GetActiveScene());
                        Assert.IsFalse(bridge.HasValue || saved.OpenWorldPilotTransit.HasValue ||
                            saved.ResourceLandRoute.HasValue || Game.ActiveResourceLand != null);
                        Assert.AreEqual(departure.Value.AnchorXmm, Game.PlayerXmm);
                        Assert.AreEqual(departure.Value.AnchorZmm, Game.PlayerZmm);
                    }
                    InspectJoin878((7 + index).ToString("00") + "-" + now.Location, faults);
                }
                if (index == 2 && east > 0 && !((bool)WorldRuntimeField("_resourceBusy")))
                {
                    var land = Game.ActiveResourceLand;
                    if (++eastSteps > 30) Assert.Fail("Held touch stalled on the Wildwood landing");
                    if (!land.AtReturn && land.Xmm - land.ReturnXmm >= 7 * limit)
                    {
                        InspectJoin878("09-wildwood-interior-path", faults);
                        east = -1;
                    }
                }
                before = now;
            }
            Assert.AreEqual(4, index, "Held touch stopped on " + before.Location);
            phone.Stick(player.Layout, null);
            for (int i = 0; i < 6; i++)
            {
                phone.Commit();
                yield return null;
                Assert.AreEqual(Place878.Village, OpenWorldPilotProjection.Capture(Game).Location, "Idle bounce");
            }
            Assert.AreEqual(taps, phone.TapCount);
            Assert.IsFalse(Game.GameOver || (bool)WorldRuntimeField("_storageFault"));
            TestContext.WriteLine("JOIN878 crypt, court, village, road, mill, village, bridge, Wildwood, bridge, village. One gate finger.");
        }

        private System.Action<string> _joinTrace878;

        IEnumerator OutdoorJourney878(bool newJourney)
        {
            var device = PlayerDevice.Scripted;
            var screen = ArenaRuntime.HudScreenOverride;
            var camera = (Camera)WorldRuntimeField("_camera");
            var previous = camera.targetTexture;
            var walk = RenderTexture.GetTemporary(320, 200, 24);
            var faults = new List<string>();
            var player = new JourneyPlayer(() => _runtime, newJourney ? 12000 : 9000);
            try
            {
                // This observes test frames only. Game progress always comes from
                // the same virtual finger and 100 ms clock, even on a slow renderer.
                string dir = Environment.GetEnvironmentVariable("ARE_878_EVIDENCE_DIR");
                if (!string.IsNullOrEmpty(dir))
                {
                    var path = System.IO.Path.Combine(dir, newJourney ? "fresh-frames.tsv" : "court-frames.tsv");
                    System.IO.File.WriteAllText(path, "stage\tframe\tstep\ttick\tarea\tx\tz\tcamera\tseconds\n");
                    _joinTrace878 = label =>
                    {
                        var world = Game;
                        var pose = OpenWorldPilotProjection.Capture(world);
                        var line = FormattableString.Invariant($"{label}\t{Time.frameCount}\t{player.Frames}\t{world.CurrentTick}\t{pose.Location}\t{world.PlayerXmm}\t{world.PlayerZmm}\t{camera.transform.position:F2}\t{Time.realtimeSinceStartupAsDouble:F4}\n");
                        System.IO.File.AppendAllText(path, line);
                    };
                    player.FrameTrace878 = _joinTrace878;
                    _joinTrace878("start");
                }
                if (!newJourney)
                {
                    _runtime.enabled = false;
                    yield return ArriveAtCourt();
                    Assert.IsTrue(Game.InCourt);
                }
                Assert.AreEqual(100, ArenaSimulation.TickMs);
                PlayerDevice.Scripted = player.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UseFrameClock(PlayerRunFrame);
                // Only transit frames use the small target. Every seam is rendered
                // separately from the same unmodified camera at the owner's aspect.
                camera.targetTexture = walk;
                _runtime.enabled = true;
                if (newJourney)
                {
                    Assert.AreEqual(1, Game.Progression.EntryAct);
                    Assert.IsFalse(Game.InCourt);
                    Assert.IsNull(WorldRuntimeField("_scriptedMove"));
                    yield return player.Settle();
                    yield return player.FightAll("crypt");
                    yield return player.PickUpAll();
                    yield return player.Travel("crypt passage", ArenaSimulation.PassageZmm, 1);
                    Assert.IsTrue(Game.InCourt);
                }
                for (int i = 0; i < 10; i++) yield return player.Frame();

                yield return Cross878(player, faults, "01-court-village", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                Assert.IsTrue(Game.IsVillage);
                yield return player.Settle();
                if ((bool)WorldRuntimeField("_hungerJournalOpen"))
                {
                    player.Phone.Tap(player.Layout, ArenaRuntime.HungerToggleRect(player.Layout).center);
                    yield return player.Frame();
                    yield return player.Frame();
                }
                Assert.IsFalse(Game.ArrivalScenePending || _runtime.SceneOpen);
                yield return Cross878(player, faults, "02-village-court", 0, ArenaSimulation.ReturnPassageZmm, 2);
                Assert.IsTrue(Game.InCourt);
                yield return Cross878(player, faults, "03-court-village", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending);
                Assert.IsFalse(Game.HungerForwardOpen, "Ilyan is still required");
                yield return player.Story(HungerAction.HearIlyan, () => NpcSpot(player, 0), 1800,
                    () => Game.Progression.HungerStage >= 1);
                yield return Cross878(player, faults, "04-village-road", 0, ArenaSimulation.PassageZmm, 3);
                Assert.IsFalse(Game.HungerForwardOpen, "The bandage is still required");
                yield return player.Story(HungerAction.InspectTrail, () => new Vector2Int(0, -2000), 1500,
                    () => Game.Progression.HungerStage >= 2);
                yield return player.RescueHunter();
                yield return Cross878(player, faults, "05-road-mill", 0, ArenaSimulation.PassageZmm, 4);
                yield return player.Story(HungerAction.InspectShelter, () => new Vector2Int(-4000, -2000), 1500,
                    () => Game.Progression.HungerStage >= 3);
                yield return Cross878(player, faults, "06-mill-road", 0, ArenaSimulation.ReturnPassageZmm, 3);
                yield return Cross878(player, faults, "07-road-village", 0, ArenaSimulation.ReturnPassageZmm, 2);
                Assert.IsTrue(Game.IsVillage && Game.Progression.Road.FavorClaimed);
                Assert.AreEqual(3, Game.Progression.HungerStage);
                if (newJourney) yield return ContinueToWildwood878(player, faults);
                var watcher = (NeuroWaechter)WorldRuntimeField("_neuro");
                Assert.IsNotNull(watcher);
                foreach (var e in watcher.Events)
                    if (e.Knoten == NeuroWaechter.Anzeige && e.Zustand != NeuroZustand.Ok)
                        faults.Add("Crossing diagnostic " + e.Nachricht);
                Assert.IsEmpty(faults, "Outdoor joins:\n" + string.Join("\n", faults));
            }
            finally
            {
                player.FrameTrace878 = null;
                _joinTrace878 = null;
                if (camera != null) camera.targetTexture = previous;
                RenderTexture.ReleaseTemporary(walk);
                PlayerDevice.Scripted = device;
                ArenaRuntime.HudScreenOverride = screen;
                TestContext.WriteLine(string.Join("\n", faults));
            }
        }

        IEnumerator Cross878(JourneyPlayer player, List<string> faults, string edge, long x, long z, int expected)
        {
            var source = Game;
            yield return player.WalkTo(edge, () => new Vector2Int((int)x, (int)z), 3200);
            Assert.AreSame(source, Game, "Unexpected passage before approach: " + edge);
            InspectJoin878(edge + "-approach", faults);

            // JourneyPlayer.Travel yields nested input coroutines. Observe each real
            // frame, including the very first frame after the authoritative handoff.
            var steps = new Stack<IEnumerator>();
            steps.Push(player.Travel(edge, x, z, expected));
            bool crossed = false;
            while (steps.Count > 0)
            {
                var stage = steps.Peek();
                if (!stage.MoveNext()) { steps.Pop(); continue; }
                if (stage.Current is IEnumerator child) { steps.Push(child); continue; }
                var before = OpenWorldPilotProjection.Capture(Game);
                yield return stage.Current;
                if (crossed || ReferenceEquals(source, Game)) continue;
                crossed = true;
                var after = OpenWorldPilotProjection.Capture(Game);
                if (!before.HasWorldPose || !after.HasWorldPose)
                    faults.Add(edge + " missing world endpoint " + before.Location + " -> " + after.Location);
                else
                {
                    double dx = after.WorldXmm - before.WorldXmm, dz = after.WorldZmm - before.WorldZmm;
                    double jump = Math.Sqrt(dx * dx + dz * dz);
                    if (jump > NeuroWaechter.PresentationToleranceMetres * 1000)
                        faults.Add(edge + " unwalked world displacement " + jump.ToString("F0") + " mm in one frame");
                }
                InspectJoin878(edge + "-arrival", faults);
            }
            Assert.IsTrue(crossed);
            Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
            Assert.AreEqual(expected, saved.EntryAct, edge + " persisted act");
            Assert.AreEqual(Game.InCourt, saved.InCourt, edge + " persisted location");
        }

        void InspectJoin878(string label, List<string> faults)
        {
            var camera = (Camera)WorldRuntimeField("_camera");
            var hero = (Transform)WorldRuntimeField("_hero");
            var fade = (Image)WorldRuntimeField("_hudFade");
            if (!camera.isActiveAndEnabled || camera.cullingMask == 0 || (fade.isActiveAndEnabled && fade.color.a > .001f))
                faults.Add(label + " blank view or region fade " + fade.color.a);
            var pose = OpenWorldPilotProjection.Capture(Game);
            var watcher = (NeuroWaechter)WorldRuntimeField("_neuro");
            Assert.IsNotNull(watcher, label);
            var view = watcher.Node(NeuroWaechter.Anzeige);
            var localGap = new Vector2(hero.position.x - Game.PlayerXmm * .001f,
                hero.position.z - Game.PlayerZmm * .001f).magnitude;
            TestContext.WriteLine($"WATCH878 {label} frame={pose.Location} localGap={localGap:F3} " +
                $"score={view.Evidenz} state={view.Zustand} last={view.Nachricht}");
            if (view.Zustand != NeuroZustand.Ok || view.Evidenz >= NeuroWaechter.WarnEvidence)
                faults.Add(label + " presentation monitor " + view.Nachricht);
            if (pose.HasWorldPose)
            {
                var delta = new Vector2(hero.position.x - pose.WorldXmm * .001f, hero.position.z - pose.WorldZmm * .001f);
                if (delta.magnitude > .95f) faults.Add(label + " hero/world mismatch " + delta.magnitude.ToString("F2") + " m");
            }

            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(1280, 800, 24);
            var pixels = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                _joinTrace878?.Invoke(label + "-render");
                camera.Render();
                _joinTrace878?.Invoke(label + "-read");
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
                pixels.Apply(false, false);
                SaveShot878(pixels, label);
                _joinTrace878?.Invoke(label + "-saved");
                var rgb = pixels.GetRawTextureData<byte>();
                int low = 255, high = 0;
                for (int k = 0; k < rgb.Length; k += 31)
                {
                    low = Math.Min(low, rgb[k]);
                    high = Math.Max(high, rgb[k]);
                }
                if (high - low < 3) faults.Add(label + " blank rendered frame " + low + " to " + high);
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                var floor = hero.position - Vector3.up * 1.05f;
                // Terrain belongs to the loaded Wildwood. Looking only in the
                // parked entry scene would confuse its backdrop with the actual ground.
                var groundScene = pose.Location == Place878.WildwoodExterior ? SceneManager.GetActiveScene() : _scene;
                var roots = groundScene.GetRootGameObjects();
                var surfaces = roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>())
                    .Where(r => r.enabled && r.isVisible && !r.forceRenderingOff && r.sharedMaterial != null &&
                        (camera.cullingMask & (1 << r.gameObject.layer)) != 0 && !r.transform.IsChildOf(hero) &&
                        r.bounds.size.x >= 1f && r.bounds.size.z >= 1f && r.bounds.SqrDistance(floor) <= 1f &&
                        GeometryUtility.TestPlanesAABB(planes, r.bounds) && r.TryGetComponent(out MeshFilter mesh) &&
                        mesh.sharedMesh != null && mesh.sharedMesh.vertexCount >= 3)
                    .Select(r => r.name).Take(4).ToArray();
                if (pose.Location == Place878.WildwoodExterior)
                {
                    foreach (var terrain in roots.SelectMany(root => root.GetComponentsInChildren<Terrain>()))
                    {
                        if (!terrain.isActiveAndEnabled || !terrain.drawHeightmap || terrain.terrainData == null ||
                            (camera.cullingMask & (1 << terrain.gameObject.layer)) == 0) continue;
                        var local = floor - terrain.transform.position;
                        var size = terrain.terrainData.size;
                        if (local.x < 0 || local.x > size.x || local.z < 0 || local.z > size.z) continue;
                        var at = new Vector3(floor.x, terrain.SampleHeight(floor) + terrain.transform.position.y, floor.z);
                        if (Mathf.Abs(at.y - floor.y) < 1f && GeometryUtility.TestPlanesAABB(planes, new Bounds(at, Vector3.one)))
                            surfaces = surfaces.Concat(new[] { terrain.name }).ToArray();
                    }
                }
                if (surfaces.Length == 0) faults.Add(label + " no nearby visible terrain or paving mesh");
                TestContext.WriteLine(label + " act=" + Game.Progression.EntryAct + " tick=" + Game.CurrentTick +
                    " pose=" + pose.Location + " hero=" + hero.position.ToString("F3") + " camera=" +
                    camera.transform.position.ToString("F3") + " fade=" + fade.color.a + " surfaces=" + string.Join(",", surfaces));
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
        }
    }
}
#endif
