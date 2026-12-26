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
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        const int ArrivalWidth878 = 1280, ArrivalHeight878 = 800;

        static int ColourDelta878(Color32 a, Color32 b) =>
            Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);

        static void SaveShot878(Texture2D pixels, string label)
        {
            string path = Environment.GetEnvironmentVariable("ARE_878_EVIDENCE_DIR");
            if (string.IsNullOrEmpty(path)) return;
            Directory.CreateDirectory(path);
            using (var output = new FileStream(System.IO.Path.Combine(path, label + ".png"), FileMode.CreateNew, FileAccess.Write))
            {
                byte[] png = pixels.EncodeToPNG();
                output.Write(png, 0, png.Length);
            }
        }

        // Compare an untouched shot with a second unchanged render (noise floor)
        // and a same-frame control without the speaker. If a wall obscures the actor,
        // its face contributes no pixels even when its bounds are in the frustum.
        static void CheckSpeaker878(Camera camera, Transform actor, string speaker, int line, List<string> failures)
        {
            var subject = actor.GetComponentsInChildren<Renderer>()
                .Where(r => r.enabled && !r.forceRenderingOff && (r is SkinnedMeshRenderer || r is MeshRenderer)).ToArray();
            Assert.IsTrue(subject.Any(r => r is SkinnedMeshRenderer), "Expected actual character art for " + speaker);
            var prior = camera.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(ArrivalWidth878, ArrivalHeight878, 24);
            var pixels = new Texture2D(ArrivalWidth878, ArrivalHeight878, TextureFormat.RGB24, false);
            Color32[] Render()
            {
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, ArrivalWidth878, ArrivalHeight878), 0, 0);
                pixels.Apply(false, false);
                return pixels.GetPixels32();
            }
            try
            {
                camera.targetTexture = target;
                var animator = actor.GetComponentsInChildren<Animator>()
                    .FirstOrDefault(a => a.avatar != null && a.avatar.isValid && a.isHuman);
                var head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
                Vector3 face = head != null ? head.position : actor.position + Vector3.up * .55f;
                Vector3 view = camera.WorldToViewportPoint(face);
                var baseline = Render();
                SaveShot878(pixels, "arrival-" + line + "-" + speaker);
                var visible = Render();
                foreach (var renderer in subject) renderer.forceRenderingOff = true;
                var without = Render();

                // Exclude the authored letterbox and subtitles. The small face
                // window must contain a distinct stable signal from the speaker.
                const int radius = 72;
                int cx = Mathf.RoundToInt(view.x * ArrivalWidth878), cy = Mathf.RoundToInt(view.y * ArrivalHeight878);
                int hits = 0;
                for (int y = Math.Max(0, cy - radius); y < Math.Min(ArrivalHeight878, cy + radius); y++)
                for (int x = Math.Max(0, cx - radius); x < Math.Min(ArrivalWidth878, cx + radius); x++)
                {
                    int i = y * ArrivalWidth878 + x;
                    int noise = ColourDelta878(baseline[i], visible[i]);
                    if (ColourDelta878(visible[i], without[i]) > 24 + 3 * noise) hits++;
                }
                string observation = speaker + " line " + line + " face=" + view.ToString("F3") +
                    " eye=" + camera.transform.position.ToString("F3") + " visible face-window pixels=" + hits;
                TestContext.WriteLine(observation);
                if (view.z <= camera.nearClipPlane || view.x < .1f || view.x > .9f ||
                    view.y < .32f || view.y > .83f || hits < 420) failures.Add(observation);
            }
            finally
            {
                foreach (var renderer in subject) if (renderer != null) renderer.forceRenderingOff = false;
                camera.targetTexture = prior;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
        }

        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator Issue878ArrivalShowsEverySpeakerWhileStoryOwnsTheCameraAndInput()
        {
            var device = PlayerDevice.Scripted;
            var screen = ArenaRuntime.HudScreenOverride;
            bool language = UiText.English;
            float priorScale = Time.timeScale;
            try
            {
                var phone = new ScriptedPhone();
                PlayerDevice.Scripted = phone;
                ArenaRuntime.HudScreenOverride = new Vector2(ArrivalWidth878, ArrivalHeight878);
                UiText.SetEnglish(false, false);
                Time.timeScale = 1f;
                UseFrameClock(.05f);
                _runtime.enabled = false;
                ArrangeCryptKill();
                CollectCryptLoot();
                MoveStory(0, 24000);
                TravelStoryWithArrivalScene();
                Assert.IsTrue(Game.ArrivalScenePending && Game.IsVillage);
                Assert.IsTrue(PassiveArtVisuals.Has("EntryVillageWorld"), "This test requires the private village");
                _runtime.enabled = true;
                yield return null;
                yield return null;
                var camera = (Camera)WorldRuntimeField("_camera");
                var rig = camera.GetComponent<ArenaCameraRig>();
                var gameplay = (GameObject)WorldRuntimeField("_hudGameplay");
                var actors = (Dictionary<int, Transform>)WorldRuntimeField("_npcVisuals");
                var seen = new HashSet<string>();
                var blocked = new List<string>();
                ulong tick = Game.CurrentTick;
                long x = Game.PlayerXmm, z = Game.PlayerZmm;
                for (int i = 0; i < ArrivalScene.Lines.Length; i++)
                {
                    var line = ArrivalScene.Lines[i];
                    var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                    Assert.AreEqual(i, _runtime.SceneLineIndex);
                    Assert.IsTrue(_runtime.SceneOpen && rig.Cinematic && Game.ArrivalScenePending);
                    Assert.IsFalse(gameplay.activeInHierarchy);
                    Assert.AreEqual(tick, Game.CurrentTick);
                    Assert.AreEqual(x, Game.PlayerXmm);
                    Assert.AreEqual(z, Game.PlayerZmm);
                    var name = (Text)WorldRuntimeField("_sceneSpeaker");
                    var label = (Text)WorldRuntimeField("_sceneText");
                    Assert.AreEqual(line.Text, label.text);
                    string speaker = line.SpeakerId == 0 ? "Ilyan" : line.SpeakerId == 1 ? "Mara" : "Dorn";
                    Assert.AreEqual(speaker, name.text);
                    seen.Add(speaker);

                    float shown = (float)WorldRuntimeField("_sceneLineShown");
                    Assert.Less(Time.time - shown, .5f);
                    phone.Tap(layout, layout.SkillRect(0).center);
                    phone.Commit();
                    yield return null;
                    phone.Commit();
                    yield return null;
                    Assert.AreEqual(i, _runtime.SceneLineIndex, "An early attack tap may not skip the reading interval");
                    Assert.AreEqual(tick, Game.CurrentTick);
                    for (int frame = 0; frame < 32 && Time.time - shown < 1.1f; frame++) yield return null;
                    Assert.GreaterOrEqual(Time.time - shown, .6f);
                    Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask != 0);
                    Canvas.ForceUpdateCanvases();
                    CheckGateGlyphs(label, speaker);
                    CheckSpeaker878(camera, actors[line.SpeakerId], speaker, i, blocked);
                    Assert.AreEqual(tick, Game.CurrentTick);

                    phone.Tap(layout, new Vector2(layout.Width / 2, layout.Height / 2));
                    phone.Commit();
                    yield return null;
                    phone.Commit();
                    yield return null;
                }
                CollectionAssert.AreEquivalent(new[] { "Mara", "Dorn", "Ilyan" }, seen);
                Assert.IsFalse(Game.ArrivalScenePending || _runtime.SceneOpen || rig.Cinematic);
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
                Assert.IsFalse(new ArenaSimulation(1, saved, System.Numerics.BigInteger.One, LootCatalog.Version1,
                    NativeJourneyMaps).ArrivalScenePending, "A completed arrival must survive restart");
                for (int i = 0; i < 6; i++) yield return null;
                Assert.Greater(Game.CurrentTick, tick, "The game must resume after dialogue");
                Assert.IsEmpty(blocked, "Speaker obscured in the actual game camera:\n" + string.Join("\n", blocked));
            }
            finally
            {
                Time.timeScale = priorScale;
                PlayerDevice.Scripted = device;
                ArenaRuntime.HudScreenOverride = screen;
                UiText.SetEnglish(language, false);
            }
        }
    }
}
#endif
