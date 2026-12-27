#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    // Observe after the camera rig's ordinary LateUpdate, without moving or retargeting it.
    [DefaultExecutionOrder(31000)]
    public sealed class ChapelCameraWitness878 : MonoBehaviour
    {
        internal Action Observe;
        internal Exception Failure;
        void LateUpdate()
        {
            if (Failure != null || Observe == null) return;
            try { Observe(); }
            catch (Exception e) { Failure = e; }
        }
    }

    public sealed partial class EntryJourneyRuntimeTests
    {
        const int ChapelWidth878 = 1280, ChapelHeight878 = 800;

        // Take an unmodified scene-camera image first. A second same-frame render measures
        // noise. The control affects only the hero's body and clothing, never any scenery.
        void CheckChapelHero878(Camera camera, string label, bool required, List<string> failures)
        {
            var hero = (Transform)WorldRuntimeField("_hero");
            var weapon = (Transform)WorldRuntimeField("_weaponHost");
            var body = hero.GetComponentsInChildren<Renderer>().Where(r =>
                (r is SkinnedMeshRenderer || r is MeshRenderer) && r.enabled && !r.forceRenderingOff &&
                (weapon == null || !r.transform.IsChildOf(weapon))).ToArray();
            var animator = hero.GetComponentsInChildren<Animator>().FirstOrDefault(a =>
                a.avatar != null && a.avatar.isValid && a.isHuman);
            var head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            var chest = animator != null ? animator.GetBoneTransform(HumanBodyBones.Chest) : null;
            Vector3 Window(Transform bone, float fallback)
            {
                var v = camera.WorldToViewportPoint(bone != null ? bone.position : hero.position + Vector3.up * fallback);
                v.x = .5f + (v.x - .5f) * camera.aspect * ChapelHeight878 / ChapelWidth878;
                return v;
            }
            Vector3 upper = Window(head, .55f), torso = Window(chest, .12f);
            var previous = RenderTexture.active;
            var original = camera.targetTexture;
            var eye = camera.transform.position;
            var rotation = camera.transform.rotation;
            var hash = Game.ComputeWorldHash();
            var rt = RenderTexture.GetTemporary(ChapelWidth878, ChapelHeight878, 24);
            var image = new Texture2D(ChapelWidth878, ChapelHeight878, TextureFormat.RGB24, false);
            var request = new RenderPipeline.StandardRequest { destination = rt };
            Color32[] ReadFrame()
            {
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                image.Apply(false, false);
                RenderTexture.active = previous;
                return image.GetPixels32();
            }
            try
            {
                Assert.IsTrue(RenderPipeline.SupportsRenderRequest(camera, request), "Live pipeline must support camera readback");
                var first = ReadFrame();
                string path = Environment.GetEnvironmentVariable("ARE_878_EVIDENCE_DIR");
                if (!string.IsNullOrEmpty(path))
                {
                    Directory.CreateDirectory(path);
                    using (var file = new FileStream(System.IO.Path.Combine(path, "chapel878-" + label + ".png"), FileMode.CreateNew, FileAccess.Write))
                    {
                        byte[] png = image.EncodeToPNG();
                        file.Write(png, 0, png.Length);
                    }
                }
                var visible = ReadFrame();
                Color32[] without;
                try
                {
                    foreach (var renderer in body) renderer.forceRenderingOff = true;
                    without = ReadFrame();
                }
                finally
                {
                    foreach (var renderer in body) if (renderer != null) renderer.forceRenderingOff = false;
                }
                int Delta(Color32 a, Color32 b) => Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);
                int Hits(Vector3 v)
                {
                    if (v.z <= camera.nearClipPlane || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) return 0;
                    int cx = Mathf.RoundToInt(v.x * rt.width), cy = Mathf.RoundToInt(v.y * rt.height), count = 0;
                    for (int y = Math.Max(0, cy - 72); y < Math.Min(rt.height, cy + 72); y++)
                    for (int x = Math.Max(0, cx - 72); x < Math.Min(rt.width, cx + 72); x++)
                    {
                        int k = y * rt.width + x;
                        if (Delta(visible[k], without[k]) > 24 + 3 * Delta(first[k], visible[k])) count++;
                    }
                    return count;
                }
                int headHits = Hits(upper), chestHits = Hits(torso);
                var fade = (Image)WorldRuntimeField("_hudFade");
                string row = label + " frame=" + Time.frameCount + " tick=" + Game.CurrentTick + " court=" + Game.InCourt +
                    " core=" + Game.PlayerXmm + "," + Game.PlayerZmm + " hero=" + hero.position.ToString("F3") +
                    " eye=" + eye.ToString("F3") + " head=" + upper.ToString("F3") + " chest=" + torso.ToString("F3") +
                    " headPixels=" + headHits + " chestPixels=" + chestHits + " renderers=" + body.Length +
                    " fade=" + (fade != null && fade.isActiveAndEnabled ? fade.color.a : 0f) + " required=" + required;
                TestContext.WriteLine(row);
                if (required && (!camera.isActiveAndEnabled || camera.cullingMask == 0 ||
                    !body.Any(r => r is SkinnedMeshRenderer) || Math.Max(headHits, chestHits) < 420)) failures.Add(row);
                // A close-up of just the head passed the old visibility check.
                // Keep both landmarks inside the picture while walking out of the chapel.
                if (label == "court-exit" && (headHits < 420 || chestHits < 420))
                    failures.Add("Approach cropped the hero at the court exit. " + row);
                Assert.AreEqual(original, camera.targetTexture, label + " render target");
                Assert.AreEqual(eye, camera.transform.position, label + " camera location");
                Assert.AreEqual(rotation, camera.transform.rotation, label + " camera rotation");
                Assert.AreEqual(hash, Game.ComputeWorldHash(), label + " readback changed simulation");
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(image);
            }
        }

        [UnityTest, Timeout(1200000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878ChapelApproachAndReturnShowTheHeroInTheLiveCamera()
        {
            var device = PlayerDevice.Scripted;
            var screen = ArenaRuntime.HudScreenOverride;
            var failures = new List<string>();
            var samples = new HashSet<string>();
            var submitted = new HashSet<string>();
            Camera camera = null;
            ChapelCameraWitness878 witness = null;
            bool measuring = false;
            int sampledFrame = -1;
            string sampledLabel = null;
            Vector3 sampledEye = default;
            Quaternion sampledRotation = default;
            void Submitted(ScriptableRenderContext context, Camera actual)
            {
                // Exclude the three explicit readbacks. Some batch runs have no ordinary
                // Game view submission. Report the distinction, never invent a display.
                if (measuring || actual != camera || sampledFrame != Time.frameCount || sampledLabel == null) return;
                if (actual.transform.position == sampledEye && actual.transform.rotation == sampledRotation)
                    submitted.Add(sampledLabel);
            }
            try
            {
                // Fixture boundary: load the authentic first-court checkpoint using the
                // existing Core transition. Combat in the preceding crypt is out of scope.
                var profile = CharacterProgression.CreateEntryProfile();
                profile.Social.EnableForge();
                Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterCourt", Flags).Invoke(profile, null));
                string checkpoint = profile.SaveString();
                Assert.IsTrue(CharacterProgression.TryLoad(checkpoint, NativeJourneyMaps, out var saved) && saved.InCourt);
                foreach (var root in _scene.GetRootGameObjects()) Object.Destroy(root);
                yield return null;
                PlayerPrefs.SetString(_keys[0], checkpoint);
                PlayerPrefs.Save();
                var player = new JourneyPlayer(() => _runtime, 720);
                PlayerDevice.Scripted = player.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(ChapelWidth878, ChapelHeight878);
                UseFrameClock(PlayerRunFrame);
                _runtime = new GameObject("ChapelWalk878").AddComponent<ArenaRuntime>();
                yield return player.Frame();
                Assert.IsTrue(Game.InCourt && Game.Progression.EntryAct == 1);
                Assert.AreEqual(CourtLayout.SpawnXmm, Game.PlayerXmm);
                Assert.AreEqual(CourtLayout.SpawnZmm, Game.PlayerZmm);
                Assert.AreEqual(100, ArenaSimulation.TickMs);
                Assert.IsTrue(PassiveArtVisuals.Has("EntryCourtWorld") && PassiveArtVisuals.Has("EntryVillageWorld"));
                camera = (Camera)WorldRuntimeField("_camera");
                var rig = camera.GetComponent<ArenaCameraRig>();
                var previous = Game;
                int crossing = -100;
                string arrival = null, requested = null;
                bool walkingToExit = false, walkingToChapel = true;
                int movingStickFrames = 0;
                witness = _runtime.gameObject.AddComponent<ChapelCameraWitness878>();
                RenderPipelineManager.endCameraRendering += Submitted;
                witness.Observe = () =>
                {
                    var game = Game;
                    if (!ReferenceEquals(previous, game))
                    {
                        crossing = Time.frameCount;
                        arrival = game.InCourt ? "court-return" : game.IsVillage && !game.ArrivalScenePending ? "village-reentry" : null;
                        previous = game;
                    }
                    if (game.ArrivalScenePending || _runtime.SceneOpen || rig.Cinematic) return;
                    if (((ArenaHudTouchCapture)WorldRuntimeField("_movementTouch")).IsCaptured &&
                        (game.PlayerXmm != game.PrevPlayerXmm || game.PlayerZmm != game.PrevPlayerZmm)) movingStickFrames++;
                    string label = requested;
                    requested = null;
                    int age = Time.frameCount - crossing;
                    if (arrival != null && (age == 0 || age == 1 || age == 10))
                        label = arrival + (age == 0 ? "-immediate" : age == 1 ? "-next" : "-settled");
                    if (walkingToChapel && game.InCourt && game.PlayerZmm >= 53000 && !samples.Contains("chapel-approach"))
                        label = "chapel-approach";
                    if (walkingToExit && game.InCourt && !samples.Contains("court-exit") &&
                        Math.Abs(game.PlayerXmm - CourtLayout.ExitXmm) <= 4000 &&
                        Math.Abs(game.PlayerZmm - CourtLayout.ExitZmm) <= 4000) label = "court-exit";
                    if (label == null || !samples.Add(label)) return;
                    sampledFrame = Time.frameCount; sampledLabel = label;
                    sampledEye = camera.transform.position; sampledRotation = camera.transform.rotation;
                    measuring = true;
                    try { CheckChapelHero878(camera, label, !label.EndsWith("-immediate", StringComparison.Ordinal), failures); }
                    finally { measuring = false; }
                };

                // From this point onward only the live phone stick and visible buttons act.
                yield return player.WalkTo("sealed chapel", () => new Vector2Int((int)ChildChapel.DoorXmm, 62800), 650);
                walkingToChapel = false;
                Assert.IsTrue(Game.InCourt && !Game.Progression.ChildChapelOpen);
                Assert.LessOrEqual(Math.Abs(Game.PlayerXmm - ChildChapel.DoorXmm), 650L);
                Assert.LessOrEqual(Math.Abs(Game.PlayerZmm - 62800L), 650L);
                if (witness.Failure != null) throw witness.Failure;
                Assert.Greater(movingStickFrames, 0, "A captured stick must move the player");
                Assert.IsFalse(Game.CanStand(ChildChapel.DoorXmm, ChildChapel.DoorZmm));
                requested = "chapel-door";
                yield return player.Frame();
                walkingToExit = true;
                yield return player.Travel("bell court exit", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                walkingToExit = false;
                yield return player.Settle();
                if ((bool)WorldRuntimeField("_hungerJournalOpen"))
                {
                    player.Phone.Tap(player.Layout, ArenaRuntime.HungerToggleRect(player.Layout).center);
                    yield return player.Frame(); yield return player.Frame();
                }
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending && !_runtime.SceneOpen && !rig.Cinematic);
                requested = "village-before-return";
                yield return player.Frame();
                yield return player.Travel("court return", 0, ArenaSimulation.ReturnPassageZmm, 2);
                Assert.IsTrue(Game.InCourt);
                for (int i = 0; i < 12; i++) yield return player.Frame();
                yield return player.Travel("village reentry", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                for (int i = 0; i < 12; i++) yield return player.Frame();
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending && !_runtime.SceneOpen);
                Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
                if (witness.Failure != null) throw witness.Failure;
                TestContext.WriteLine("Captured moving-stick frames=" + movingStickFrames + " player frames=" + player.Frames);
                TestContext.WriteLine("Frames with an additional ordinary camera submission at the sampled pose: " +
                    submitted.Count + "/" + samples.Count + " " + string.Join(", ", submitted.OrderBy(v => v)));
                CollectionAssert.AreEquivalent(new[] { "chapel-approach", "chapel-door", "court-exit", "village-before-return",
                    "court-return-immediate", "court-return-next", "court-return-settled",
                    "village-reentry-immediate", "village-reentry-next", "village-reentry-settled" }, samples);
                Assert.IsEmpty(failures, "Hero occluded in gameplay:\n" + string.Join("\n", failures));
            }
            finally
            {
                RenderPipelineManager.endCameraRendering -= Submitted;
                if (witness != null) { witness.Observe = null; Object.Destroy(witness); }
                PlayerDevice.Scripted = device;
                ArenaRuntime.HudScreenOverride = screen;
            }
        }
    }
}
#endif

