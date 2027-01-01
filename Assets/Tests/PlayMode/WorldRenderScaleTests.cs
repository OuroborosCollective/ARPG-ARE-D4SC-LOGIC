using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using System.Reflection;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Open beta, 2026-12-16 (owner's option A of 2026-12-15, decided by his representative under his delegation): on
    /// Android the 3D world is drawn with at most the target tablet's pixels (Galaxy Tab A9, 1340 × 800) and stretched to
    /// the screen; HUD and menus stay sharp. Many phones and tablets carry the same weak chips with two to five times the
    /// pixels and would otherwise run far slower and hotter than the target device.
    /// </summary>
    public class WorldRenderScaleTests
    {
        [Test]
        public void TheTargetTabletAndSmallerScreensDrawAtFullResolution()
        {
            Assert.AreEqual(1f, ArenaRuntime.WorldRenderScaleFor(1340, 800), "Galaxy Tab A9");
            Assert.AreEqual(1f, ArenaRuntime.WorldRenderScaleFor(800, 1340), "Galaxy Tab A9 held upright");
            Assert.AreEqual(1f, ArenaRuntime.WorldRenderScaleFor(1280, 720), "a small phone");
        }

        [Test]
        public void BiggerScreensDrawTheWorldWithTheTargetTabletsPixels()
        {
            // The owner's new tablet (Lordwit, Helio G99 like the Tab A9, 2944 × 1840): 1310 × 819.
            Assert.AreEqual(.445f, ArenaRuntime.WorldRenderScaleFor(2944, 1840), .001f);
            // A common phone (2400 × 1080): about 1543 × 694.
            Assert.AreEqual(.643f, ArenaRuntime.WorldRenderScaleFor(2400, 1080), .001f);
            foreach (var (w, h) in new[] { (1920, 1080), (2400, 1080), (2560, 1600), (2944, 1840), (3200, 1440) })
            {
                float s = ArenaRuntime.WorldRenderScaleFor(w, h);
                double drawn = (double)(w * s) * (h * s);
                Assert.LessOrEqual(drawn, 1340.0 * 800.0 * 1.001, w + "x" + h + " draws no more pixels than the target tablet");
                Assert.Greater(drawn, 1340.0 * 800.0 * .99, w + "x" + h + " still draws as many as the target tablet");
            }
        }

        [Test]
        public void LowMemoryAndroidStartupSkipsTheHighestTextureMip()
        {
            Assert.AreEqual(1, AndroidStartupTextureBudget.RequiredMipLimit(3789, 0), "Lenovo physical memory tier");
            Assert.AreEqual(1, AndroidStartupTextureBudget.RequiredMipLimit(4096, 0), "inclusive tier boundary");
            Assert.AreEqual(1, AndroidStartupTextureBudget.RequiredMipLimit(2048, 0));
            Assert.AreEqual(1, AndroidStartupTextureBudget.RequiredMipLimit(1, 0));
        }

        [Test]
        public void StartupTextureBudgetLeavesLargerAndUnknownDevicesUnchanged()
        {
            foreach (int memory in new[] { -1, 0, 4097, 6144, 8192, int.MaxValue })
                foreach (int configured in new[] { 0, 1, 2, 3 })
                    Assert.AreEqual(configured, AndroidStartupTextureBudget.RequiredMipLimit(memory, configured));
        }

        [Test]
        public void StartupTextureBudgetNeverIncreasesTextureResolutionOrCompounds()
        {
            foreach (int configured in new[] { 1, 2, 3 })
                Assert.AreEqual(configured, AndroidStartupTextureBudget.RequiredMipLimit(3789, configured));
            int once = AndroidStartupTextureBudget.RequiredMipLimit(3789, 0);
            Assert.AreEqual(once, AndroidStartupTextureBudget.RequiredMipLimit(3789, once));
        }

        [Test]
        public void GraphicsAutoUsesConservativeMemoryTiersButExplicitChoicesWin()
        {
            foreach (int memory in new[] { -1, 0, 3789, 4096 })
                Assert.AreEqual(AndroidGraphicsMode.Low, AndroidGraphicsSettings.Resolve(AndroidGraphicsMode.Auto, memory));
            foreach (int memory in new[] { 4097, 6144, 8192, int.MaxValue })
                Assert.AreEqual(AndroidGraphicsMode.Medium, AndroidGraphicsSettings.Resolve(AndroidGraphicsMode.Auto, memory));
            foreach (int memory in new[] { 0, 3789, 8192 })
                foreach (var mode in new[] { AndroidGraphicsMode.Low, AndroidGraphicsMode.Medium, AndroidGraphicsMode.High })
                    Assert.AreEqual(mode, AndroidGraphicsSettings.Resolve(mode, memory));
            Assert.AreEqual(AndroidGraphicsMode.Low, AndroidGraphicsSettings.Resolve((AndroidGraphicsMode)99, 0));
        }

        [Test]
        public void GraphicsPresetsResolveByUniqueNameNotByIndexAndFailSafely()
        {
            var names = new[] { "Ultra", "High", "Medium", "Low" };
            Assert.AreEqual(3, AndroidGraphicsSettings.StartupQualityIndex(names, AndroidGraphicsMode.Auto, 3789));
            Assert.AreEqual(2, AndroidGraphicsSettings.StartupQualityIndex(names, AndroidGraphicsMode.Auto, 8192));
            Assert.AreEqual(1, AndroidGraphicsSettings.StartupQualityIndex(names, AndroidGraphicsMode.High, 3789));
            Assert.AreEqual(1, AndroidGraphicsSettings.StartupQualityIndex(new[] { "Medium", "Low" }, AndroidGraphicsMode.High, 3789));
            Assert.AreEqual(-1, AndroidGraphicsSettings.StartupQualityIndex(new[] { "High", "High" }, AndroidGraphicsMode.High, 3789));
            Assert.AreEqual(-1, AndroidGraphicsSettings.StartupQualityIndex(new[] { "Ultra" }, AndroidGraphicsMode.Auto, 0));
            Assert.AreEqual(-1, AndroidGraphicsSettings.FindQualityIndex(null, AndroidGraphicsMode.Low));
            Assert.AreEqual(AndroidGraphicsMode.Auto, AndroidGraphicsSettings.ModeAt(names, 0));
            Assert.AreEqual(AndroidGraphicsMode.High, AndroidGraphicsSettings.ModeAt(names, 1));
            // Actual current Unity project quality names and authored monotonic LOD biases are checked natively.
            int original = QualitySettings.GetQualityLevel(); int originalMip = QualitySettings.globalTextureMipmapLimit;
            try
            {
                float previous = 0f;
                foreach (var mode in new[] { AndroidGraphicsMode.Low, AndroidGraphicsMode.Medium, AndroidGraphicsMode.High })
                {
                    int index = AndroidGraphicsSettings.FindQualityIndex(QualitySettings.names, mode);
                    Assert.GreaterOrEqual(index, 0, "authored Unity preset exists");
                    QualitySettings.SetQualityLevel(index, true);
                    Assert.Greater(QualitySettings.lodBias, previous, "existing authored LOD bias increases");
                    previous = QualitySettings.lodBias;
                }
            }
            finally
            {
                QualitySettings.SetQualityLevel(original, true);
                if (QualitySettings.globalTextureMipmapLimit != originalMip) QualitySettings.globalTextureMipmapLimit = originalMip;
            }
        }

        [Test]
        public void GraphicsChoiceIsStoredSeparatelyAndRereadWithoutChangingLiveQuality()
        {
            const string key = "QA_ashen_graphics_choice_v1";
            Assert.IsTrue(Application.isEditor, "test slot is editor-only");
            bool had = PlayerPrefs.HasKey(key); int old = PlayerPrefs.GetInt(key, 0);
            var read = typeof(ArenaRuntime).GetMethod("ReadAndroidGraphicsPreference", BindingFlags.NonPublic | BindingFlags.Static);
            var store = typeof(ArenaRuntime).GetMethod("StoreAndroidGraphicsPreference", BindingFlags.NonPublic | BindingFlags.Static);
            int current = QualitySettings.GetQualityLevel(); int mips = QualitySettings.globalTextureMipmapLimit;
            try
            {
                PlayerPrefs.DeleteKey(key);
                Assert.AreEqual(AndroidGraphicsMode.Auto, read.Invoke(null, new object[] { key }));
                foreach (var mode in new[] { AndroidGraphicsMode.Low, AndroidGraphicsMode.Medium, AndroidGraphicsMode.High, AndroidGraphicsMode.Auto })
                {
                    Assert.AreEqual(true, store.Invoke(null, new object[] { mode, key }));
                    Assert.AreEqual(mode, read.Invoke(null, new object[] { key }));
                    Assert.AreEqual((int)mode, PlayerPrefs.GetInt(key, -1));
                    Assert.AreEqual(current, QualitySettings.GetQualityLevel(), "choice does not change current session");
                    Assert.AreEqual(mips, QualitySettings.globalTextureMipmapLimit);
                }
                Assert.AreEqual(false, store.Invoke(null, new object[] { (AndroidGraphicsMode)99, key }));
                Assert.AreEqual(false, store.Invoke(null, new object[] { AndroidGraphicsMode.High, AndroidGraphicsSettings.PreferenceKey }));
                PlayerPrefs.SetInt(key, 99);
                Assert.AreEqual(AndroidGraphicsMode.Auto, read.Invoke(null, new object[] { key }));
            }
            finally
            {
                if (had) PlayerPrefs.SetInt(key, old); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void GraphicsLowAndMediumComposeWithScreenBudgetAndKeepTheMemoryFloor()
        {
            foreach (var (w, h) in new[] { (1340, 800), (2400, 1080), (7680, 4320) })
            {
                float low = ArenaRuntime.WorldRenderScaleFor(w, h, AndroidGraphicsMode.Low);
                float mid = ArenaRuntime.WorldRenderScaleFor(w, h, AndroidGraphicsMode.Medium);
                float high = ArenaRuntime.WorldRenderScaleFor(w, h, AndroidGraphicsMode.High);
                Assert.LessOrEqual(low, mid); Assert.LessOrEqual(mid, high);
                Assert.LessOrEqual(high, ArenaRuntime.WorldRenderScaleFor(w, h));
                Assert.GreaterOrEqual(low, ArenaRuntime.MinimumWorldRenderScale);
            }
            Assert.AreEqual(.75f, ArenaRuntime.WorldRenderScaleFor(1340, 800, AndroidGraphicsMode.Low), .001f);
            Assert.AreEqual(.9f, ArenaRuntime.WorldRenderScaleFor(1340, 800, AndroidGraphicsMode.Medium), .001f);
            Assert.AreEqual(1f, ArenaRuntime.WorldRenderScaleFor(1340, 800, AndroidGraphicsMode.High), .001f);
            Assert.AreEqual(20f, AndroidGraphicsSettings.ShadowDistance(AndroidGraphicsMode.Low));
            Assert.AreEqual(40f, AndroidGraphicsSettings.ShadowDistance(AndroidGraphicsMode.Medium));
            Assert.AreEqual(60f, AndroidGraphicsSettings.ShadowDistance(AndroidGraphicsMode.High));
            foreach (var mode in new[] { AndroidGraphicsMode.Low, AndroidGraphicsMode.Medium, AndroidGraphicsMode.High })
                Assert.AreEqual(1, AndroidGraphicsSettings.TextureMipLimit(mode, 3789, 0));
            Assert.AreEqual(1, AndroidGraphicsSettings.TextureMipLimit(AndroidGraphicsMode.Low, 8192, 0));
            Assert.AreEqual(0, AndroidGraphicsSettings.TextureMipLimit(AndroidGraphicsMode.High, 8192, 0));
            Assert.AreEqual(3, AndroidGraphicsSettings.TextureMipLimit(AndroidGraphicsMode.Low, 3789, 3));
            foreach (int memory in new[] { -1, 0 })
            {
                foreach (int configured in new[] { 0, 1, 3 })
                {
                    Assert.AreEqual(AndroidGraphicsMode.Low, AndroidGraphicsSettings.Resolve(AndroidGraphicsMode.Auto, memory));
                    Assert.AreEqual(configured, AndroidGraphicsSettings.StartupMipLimit(AndroidGraphicsMode.Auto, AndroidGraphicsMode.Low, memory, configured));
                    Assert.AreEqual(configured, AndroidGraphicsSettings.StartupMipLimit((AndroidGraphicsMode)99, AndroidGraphicsMode.Low, memory, configured));
                    Assert.AreEqual(System.Math.Max(1, configured), AndroidGraphicsSettings.StartupMipLimit(AndroidGraphicsMode.Low, AndroidGraphicsMode.Low, memory, configured));
                    Assert.AreEqual(configured, AndroidGraphicsSettings.StartupMipLimit(AndroidGraphicsMode.Low, AndroidGraphicsMode.High, memory, configured));
                }
            }
            foreach (int memory in new[] { 3789, 4096 })
                foreach (var mode in new[] { AndroidGraphicsMode.Low, AndroidGraphicsMode.Medium, AndroidGraphicsMode.High })
                    Assert.AreEqual(1, AndroidGraphicsSettings.StartupMipLimit(mode, mode, memory, 0));
            Assert.AreEqual(1, AndroidGraphicsSettings.StartupMipLimit(AndroidGraphicsMode.Auto, AndroidGraphicsMode.Low, 3789, 0));
            Assert.AreEqual(1, AndroidGraphicsSettings.StartupMipLimit(AndroidGraphicsMode.Low, AndroidGraphicsMode.Low, 8192, 0));
            Assert.AreEqual(0, AndroidGraphicsSettings.StartupMipLimit(AndroidGraphicsMode.High, AndroidGraphicsMode.High, 8192, 0));
            Assert.AreEqual(3, AndroidGraphicsSettings.StartupMipLimit(AndroidGraphicsMode.High, AndroidGraphicsMode.High, 3789, 3));
            Assert.AreEqual(2530000L, AndroidGraphicsSettings.RenderedTriangleCeiling);
        }

        [Test]
        public void AResizedWindowGetsItsOwnScale()
        {
            // Review of #432: Android allows split screen (androidResizeableActivity); the scale follows the new window.
            float full = ArenaRuntime.WorldRenderScaleFor(2944, 1840);
            Assert.IsFalse(ArenaRuntime.WorldScaleIsStale(full, 2944, 1840), "the same window keeps its scale");
            Assert.IsTrue(ArenaRuntime.WorldScaleIsStale(full, 1472, 1840), "half the tablet in split screen needs a new scale");
            Assert.IsFalse(ArenaRuntime.WorldScaleIsStale(1f, 1340, 800), "the target tablet stays at full scale");
            Assert.IsTrue(ArenaRuntime.WorldScaleIsStale(1f, 2400, 1080), "a full-scale world on a bigger window is stale");
        }

        [Test]
        public void HugeScreensKeepAFloorAndNonsenseSizesStayAtFullScale()
        {
            Assert.AreEqual(ArenaRuntime.MinimumWorldRenderScale, ArenaRuntime.WorldRenderScaleFor(7680, 4320), "an 8K screen keeps the floor");
            Assert.AreEqual(1f, ArenaRuntime.WorldRenderScaleFor(0, 0), "an unknown screen size changes nothing");
        }
    }
}
