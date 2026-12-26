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
            var device = PlayerDevice.Scripted;
            var screen = ArenaRuntime.HudScreenOverride;
            var camera = (Camera)WorldRuntimeField("_camera");
            var previous = camera.targetTexture;
            var walk = RenderTexture.GetTemporary(320, 200, 24);
            var faults = new List<string>();
            var player = new JourneyPlayer(() => _runtime, 9000);
            try
            {
                _runtime.enabled = false;
                yield return ArriveAtCourt();
                Assert.IsTrue(Game.InCourt);
                Assert.AreEqual(100, ArenaSimulation.TickMs);
                PlayerDevice.Scripted = player.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UseFrameClock(PlayerRunFrame);
                // Only transit frames use the small target. Every seam is rendered
                // separately from the same unmodified camera at the owner's aspect.
                camera.targetTexture = walk;
                _runtime.enabled = true;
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
                Assert.IsEmpty(faults, "Outdoor joins:\n" + string.Join("\n", faults));
            }
            finally
            {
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
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
                pixels.Apply(false, false);
                SaveShot878(pixels, label);
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                var floor = hero.position - Vector3.up * 1.05f;
                var surfaces = _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshRenderer>())
                    .Where(r => r.enabled && r.isVisible && !r.forceRenderingOff && r.sharedMaterial != null &&
                        (camera.cullingMask & (1 << r.gameObject.layer)) != 0 && !r.transform.IsChildOf(hero) &&
                        r.bounds.size.x >= 1f && r.bounds.size.z >= 1f && r.bounds.SqrDistance(floor) <= 1f &&
                        GeometryUtility.TestPlanesAABB(planes, r.bounds) && r.TryGetComponent(out MeshFilter mesh) &&
                        mesh.sharedMesh != null && mesh.sharedMesh.vertexCount >= 3)
                    .Select(r => r.name).Take(4).ToArray();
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
