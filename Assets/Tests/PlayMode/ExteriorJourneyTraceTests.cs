#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.IO;
using System.Linq;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        [UnityTest]
        public IEnumerator LiveExteriorTraceContainsEveryVillageStepAndRenderedCamera()
        {
            string root = Path.Combine(Application.temporaryCachePath, "walk-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "exterior-trace.on"), "");
            var open = typeof(ArenaRuntime).GetMethod("OpenExteriorTrace", Hidden);
            Assert.IsNotNull(open, "The release player needs a real fixed-step and rendered camera recorder.");
            var camera = Read<Camera>("_camera");
            var previous = camera.targetTexture;
            var rect = camera.rect;
            float aspect = camera.aspect;
            var target = RenderTexture.GetTemporary(1280, 800, 24);
            try
            {
                // A graphical batch run has no Game view. As in the portal budget
                // run, let the normal player loop render the real camera to a target.
                camera.targetTexture = target;
                camera.rect = new Rect(0, 0, 1, 1);
                camera.aspect = 1280f / 800f;
                Assert.IsTrue(camera.isActiveAndEnabled);
                var hero = Read<Transform>("_hero");
                long startX = Game.PlayerXmm;
                var seen = new System.Collections.Generic.List<(int frame, Vector3 player, Vector3 eye, Quaternion rotation)>();
                open.Invoke(runtime, new object[] { root });
                int renders = 0;
                void Observe(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
                {
                    if (cam != camera) return;
                    renders++;
                    seen.Add((Time.frameCount, hero.position, cam.transform.position, cam.transform.rotation));
                }
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Observe;
                ulong start = Game.CurrentTick;
                ulong end;
                try
                {
                    yield return StickUntil(Vector2.right, () => Game.CurrentTick >= start + 5, "Capture moving village frames");
                    end = Game.CurrentTick;
                }
                finally
                {
                    UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Observe;
                    typeof(ArenaRuntime).GetMethod("CloseExteriorTrace", Hidden).Invoke(runtime, new object[] { (byte)7 });
                }
                using (var reader = new BinaryReader(File.OpenRead(Directory.GetFiles(Path.Combine(root, "ExteriorTrace")).Single())))
                {
                    CollectionAssert.AreEqual(new byte[] { 65,67,87,49 }, reader.ReadBytes(4));
                    for (int i = 0; i < 4; i++) reader.ReadString();
                    int steps = 0, frames = 0;
                    while (true)
                    {
                        byte kind = reader.ReadByte(); int frame = reader.ReadInt32(); reader.ReadDouble();
                        if (kind == 7) break;
                        switch (kind)
                        {
                            case 1:
                                Assert.AreEqual((ulong)village.handle.GetRawData(), reader.ReadUInt64()); reader.ReadString(); break;
                            case 5:
                                steps++;
                                Assert.AreEqual(start + (ulong)steps, reader.ReadUInt64());
                                reader.ReadByte();
                                Assert.IsTrue(reader.ReadBoolean());
                                reader.ReadInt64(); reader.ReadInt64(); reader.ReadInt64(); break;
                            case 6:
                                frames++;
                                Assert.AreEqual((ulong)village.handle.GetRawData(), reader.ReadUInt64());
                                Assert.AreEqual(EntityId.ToULong(Read<Transform>("_hero").GetEntityId()), reader.ReadUInt64());
                                Assert.LessOrEqual(frames, seen.Count, "Unexpected camera record");
                                var sample = seen[frames - 1];
                                Assert.AreEqual(sample.frame, frame);
                                if (frames > 1) Assert.AreEqual(seen[frames - 2].frame + 1, frame, "Camera gap");
                                Vector3 Point() => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                                Assert.AreEqual(sample.player, Point());
                                Assert.AreEqual(sample.eye, Point());
                                Assert.AreEqual(sample.rotation, new Quaternion(reader.ReadSingle(), reader.ReadSingle(),
                                    reader.ReadSingle(), reader.ReadSingle()));
                                reader.ReadSingle(); reader.ReadSingle(); // fade and elapsed time
                                reader.ReadInt32();
                                Assert.IsTrue(reader.ReadBoolean(), "Record simulated test input as such.");
                                reader.ReadUInt64(); reader.ReadSingle(); break;
                            default: Assert.Fail("Unexpected scene or capture event " + kind); break;
                        }
                    }
                    Assert.AreEqual(reader.BaseStream.Length, reader.BaseStream.Position);
                    Assert.AreEqual(end - start, (ulong)steps);
                    Assert.Greater(renders, 0, "Graphical player-camera evidence required.");
                    Assert.AreEqual(renders, frames);
                    Assert.GreaterOrEqual(steps, 5);
                    Assert.GreaterOrEqual(frames, 5);
                    Assert.Greater(Game.PlayerXmm, startX);
                    TestContext.WriteLine($"TRACE878 ticks={steps} renders={renders} records={frames} " +
                        $"first={seen[0].frame} last={seen[frames - 1].frame} dx={Game.PlayerXmm - startX}");
                }
            }
            finally
            {
                if (camera != null) { camera.targetTexture = previous; camera.rect = rect; camera.aspect = aspect; }
                RenderTexture.ReleaseTemporary(target);
                Directory.Delete(root, true);
            }
        }
    }
}
#endif
