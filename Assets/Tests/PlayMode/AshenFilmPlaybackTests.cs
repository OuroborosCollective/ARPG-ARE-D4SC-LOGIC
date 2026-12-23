using System.Collections;
using System.Linq;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.Video;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        // Decoder coverage is independent of the mutually exclusive story choices.
        // AshenFilmChronicleTests exercises the actual unlocks and menu actions.
        [UnityTest] public IEnumerator AshenFilmPlaybackF04() => WatchFullFilm("F04", 12);
        [UnityTest] public IEnumerator AshenFilmPlaybackF05() => WatchFullFilm("F05", 12);
        [UnityTest] public IEnumerator AshenFilmPlaybackF08() => WatchFullFilm("F08", 18);
        [UnityTest] public IEnumerator AshenFilmPlaybackF09() => WatchFullFilm("F09", 18);
        [UnityTest] public IEnumerator AshenFilmPlaybackF10() => WatchFullFilm("F10", 24);
        [UnityTest] public IEnumerator AshenFilmPlaybackF11() => WatchFullFilm("F11", 18);
        [UnityTest] public IEnumerator AshenFilmPlaybackF12() => WatchFullFilm("F12", 18);
        [UnityTest] public IEnumerator AshenFilmPlaybackF13() => WatchFullFilm("F13", 18);
        [UnityTest] public IEnumerator AshenFilmPlaybackF14() => WatchFullFilm("F14", 12);
        [UnityTest] public IEnumerator AshenFilmPlaybackF16() => WatchFullFilm("F16", 24);
        [UnityTest] public IEnumerator AshenFilmPlaybackF33() => WatchFullFilm("F33", 18);
        [UnityTest] public IEnumerator AshenFilmPlaybackF36() => WatchFullFilm("F36", 30);

        private IEnumerator WatchFullFilm(string code, int seconds)
        {
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            FindButton("ChronicleFilms").onClick.Invoke();
            yield return null;
            var save = Game.Progression.SaveString();
            var hash = Game.ComputeWorldHash();
            var tick = Game.CurrentTick;
            var buttons = FilmButtons();
            var parent = (RectTransform)typeof(ArenaRuntime).GetField("_menuRoot", Flags).GetValue(_runtime);
            var cover = AshenUiTheme.Image("FilmOverlay", parent, null, Color.black, false);
            AshenUiTheme.Stretch(cover.rectTransform);
            cover.raycastTarget = true;
            var view = cover.gameObject.AddComponent<AshenFilmView>();
            typeof(AshenFilmView).GetMethod("Open", Flags).Invoke(view, new object[] { code, 1f });
            var player = view.GetComponent<VideoPlayer>();
            var picture = view.GetComponentsInChildren<RawImage>().Single(t => t.name == "FilmPicture");
#if UNITY_EDITOR_LINUX
            StringAssert.EndsWith("/" + code + ".webm", player.url);
#else
            StringAssert.EndsWith("/" + code + ".mp4", player.url);
#endif
            bool nativeEnd = false;
            string error = null;
            player.loopPointReached += _ => nativeEnd = true;
            player.errorReceived += (_, reason) => error = reason;
            var started = Time.realtimeSinceStartupAsDouble;
            long first = -1, last = -1;
            int samples = 0;
            ulong reportedFrames = 0;
            bool pictureChecked = false;
            while (player != null && error == null &&
                   Time.realtimeSinceStartupAsDouble - started < seconds + 30)
            {
                if (picture.isActiveAndEnabled && picture.texture != null && player.frame > last)
                {
                    if (first < 0)
                    {
                        first = player.frame;
                        reportedFrames = player.frameCount;
                        Assert.AreEqual(960, picture.texture.width);
                        Assert.AreEqual(540, picture.texture.height);
                        Assert.That(player.frameRate, Is.EqualTo(24f).Within(0.1f));
                        Assert.That(player.length, Is.EqualTo((double)seconds).Within(0.2));
                        Assert.AreEqual(VideoAudioOutputMode.Direct, player.audioOutputMode);
                        Assert.AreEqual(1, player.audioTrackCount);
                        Assert.AreEqual(2, player.GetAudioChannelCount(0));
                        Assert.AreEqual(48000, player.GetAudioSampleRate(0));
                        Assert.IsFalse(player.GetDirectAudioMute(0));
                    }
                    samples++;
                    last = player.frame;
                    if (!pictureChecked && last >= seconds * 12)
                    {
                        AssertFilmHasContrast(picture.texture);
                        pictureChecked = true;
                    }
                }
                yield return null;
            }
            yield return null;
            // The expected final frame comes from the source cut, independently of Unity's metadata.
            var elapsed = Time.realtimeSinceStartupAsDouble - started;
            bool finalFrame = last == seconds * 24L - 1;
            Debug.Log($"FilmAudit {code} frames={first}..{last}/{reportedFrames} samples={samples} " +
                      $"midpoint={pictureChecked} nativeEnd={nativeEnd} lastFrame={finalFrame} closed={player == null} elapsed={elapsed:F2}");
            Assert.That(elapsed, Is.InRange(seconds - 0.25, seconds + 20.0), code + " must play for its full duration");
            Assert.IsNull(error, code);
            Assert.IsTrue(nativeEnd || finalFrame, code + " must reach its own end");
            Assert.IsTrue(player == null && view == null, code + " must release the decoder and overlay");
            Assert.IsTrue(pictureChecked);
            Assert.That(first, Is.InRange(0L, 48L));
            Assert.GreaterOrEqual(last, (seconds - 2) * 24L);
            Assert.GreaterOrEqual(samples, seconds);
            Assert.AreEqual(ArenaRuntime.MenuQuests, _runtime.MenuTab);
            CollectionAssert.AreEqual(buttons, FilmButtons());
            Assert.AreEqual(tick, Game.CurrentTick);
            Assert.AreEqual(save, Game.Progression.SaveString());
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            _runtime.CloseMenu();
        }

        private static void AssertFilmHasContrast(Texture texture)
        {
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(64, 36, 0, RenderTextureFormat.ARGB32);
            var sample = new Texture2D(64, 36, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                sample.ReadPixels(new Rect(0, 0, 64, 36), 0, 0);
                var pixels = sample.GetPixels32();
                Assert.IsTrue(pixels.Any(p => !p.Equals(pixels[0])), "Uniform film texture at midpoint");
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(sample);
            }
        }
    }
}
