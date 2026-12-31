using AreArpg.UnityClient;
using NUnit.Framework;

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
