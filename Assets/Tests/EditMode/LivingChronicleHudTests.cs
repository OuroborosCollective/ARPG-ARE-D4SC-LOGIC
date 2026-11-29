using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    public sealed class LivingChronicleHudTests
    {
        [TestCase(1007f, 601f)]
        [TestCase(1920f, 1080f)]
        public void ChronicleTouchTargetsStayInsideLogicalModal(float width, float height)
        {
            var layout = new ArenaHudLayout(width, height, new Rect(0, 0, width, height));
            Rect tab = ArenaRuntime.ChronicleTabRect(layout);
            Rect previous = ArenaRuntime.ChroniclePreviousRect(layout);
            Rect next = ArenaRuntime.ChronicleNextRect(layout);
            Assert.GreaterOrEqual(tab.width, 80f);
            Assert.GreaterOrEqual(tab.height, 30f);
            Assert.GreaterOrEqual(previous.width, 65f);
            Assert.GreaterOrEqual(next.width, 65f);
            Assert.Greater(tab.xMin, 0f);
            Assert.Greater(tab.yMin, 0f);
            Assert.LessOrEqual(tab.xMax, layout.Width);
            Assert.LessOrEqual(next.xMax, layout.Width);
            Assert.LessOrEqual(next.yMax, layout.Height);
            Assert.IsFalse(previous.Overlaps(next));
            Assert.IsFalse(tab.Overlaps(previous));
            Assert.IsFalse(tab.Overlaps(next));
            foreach (Rect rect in new[] { tab, previous, next })
            {
                Vector2 center = rect.center;
                Vector2 native = layout.ToScreenTouch(center);
                Vector2 recovered = layout.ToGuiTouch(native);
                Assert.That(recovered.x, Is.EqualTo(center.x).Within(.1f));
                Assert.That(recovered.y, Is.EqualTo(center.y).Within(.1f));
            }
        }

        [TestCase(1340f, 800f, 37f, 21f, 23f, 39f)]
        [TestCase(1920f, 1080f, 29f, 31f, 63f, 17f)]
        public void ChronicleTabletTargetsRespectAsymmetricSafeAreaAndRenderedTouchMapping(
            float width, float height, float left, float bottom, float right, float top)
        {
            var safeArea = new Rect(left, bottom, width - left - right, height - bottom - top);
            var layout = new ArenaHudLayout(width, height, safeArea);
            Assert.That(layout.SafeArea, Is.EqualTo(safeArea));
            Rect[] targets =
            {
                ArenaRuntime.ChronicleTabRect(layout),
                ArenaRuntime.ChroniclePreviousRect(layout),
                ArenaRuntime.ChronicleNextRect(layout),
                ArenaRuntime.HungerToggleRect(layout)
            };
            string[] names = { "Chronicle tab", "Older", "Newer", "Close" };

            for (int i = 0; i < targets.Length; i++)
            {
                Rect target = targets[i];
                // Drawing uses the GUI matrix; physical touches use a bottom-left origin.
                // Compare those independent production paths, including both asymmetric offsets.
                Vector3 drawnTopLeft = layout.GuiMatrix.MultiplyPoint3x4(
                    new Vector3(target.xMin, target.yMin, 0f));
                Vector3 drawnBottomRight = layout.GuiMatrix.MultiplyPoint3x4(
                    new Vector3(target.xMax, target.yMax, 0f));
                Rect physical = Rect.MinMaxRect(drawnTopLeft.x, height - drawnBottomRight.y,
                    drawnBottomRight.x, height - drawnTopLeft.y);
                Assert.That(physical.width, Is.GreaterThanOrEqualTo(44f), names[i]);
                Assert.That(physical.height, Is.GreaterThanOrEqualTo(44f), names[i]);
                Assert.That(physical.xMin, Is.GreaterThanOrEqualTo(safeArea.xMin), names[i]);
                Assert.That(physical.xMax, Is.LessThanOrEqualTo(safeArea.xMax), names[i]);
                Assert.That(physical.yMin, Is.GreaterThanOrEqualTo(safeArea.yMin), names[i]);
                Assert.That(physical.yMax, Is.LessThanOrEqualTo(safeArea.yMax), names[i]);

                for (int other = i + 1; other < targets.Length; other++)
                    Assert.IsFalse(target.Overlaps(targets[other]), names[i] + " overlaps " + names[other]);

                Vector2[] samples =
                {
                    target.center,
                    new Vector2(target.xMin + 1f, target.yMin + 1f),
                    new Vector2(target.xMax - 1f, target.yMin + 1f),
                    new Vector2(target.xMin + 1f, target.yMax - 1f),
                    new Vector2(target.xMax - 1f, target.yMax - 1f)
                };
                foreach (Vector2 sample in samples)
                {
                    Vector3 drawn = layout.GuiMatrix.MultiplyPoint3x4(new Vector3(sample.x, sample.y, 0f));
                    var physicalTouch = new Vector2(drawn.x, height - drawn.y);
                    Assert.IsTrue(layout.IsWithinSafeArea(physicalTouch), names[i]);
                    Assert.IsTrue(physical.Contains(physicalTouch), names[i]);
                    Assert.That(Vector2.Distance(physicalTouch, layout.ToScreenTouch(sample)),
                        Is.LessThan(.01f), names[i] + " drawing and touch disagree");
                    Vector2 recovered = layout.ToGuiTouch(physicalTouch);
                    Assert.That(Vector2.Distance(sample, recovered), Is.LessThan(.01f), names[i]);
                    for (int candidate = 0; candidate < targets.Length; candidate++)
                        Assert.AreEqual(candidate == i, targets[candidate].Contains(recovered),
                            names[i] + " touch must select only its own target, not " + names[candidate]);
                }
            }

            Vector2[] systemInsets =
            {
                new Vector2(left * .5f, safeArea.center.y),
                new Vector2(width - right * .5f, safeArea.center.y),
                new Vector2(safeArea.center.x, bottom * .5f),
                new Vector2(safeArea.center.x, height - top * .5f)
            };
            foreach (Vector2 touch in systemInsets)
            {
                Assert.IsFalse(layout.IsWithinSafeArea(touch), "System insets cannot start a journal touch");
                foreach (Rect target in targets)
                    Assert.IsFalse(target.Contains(layout.ToGuiTouch(touch)), "Inset touch selected a journal target");
            }
        }
    }
}
