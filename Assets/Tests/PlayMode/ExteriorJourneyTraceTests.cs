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
            try
            {
                open.Invoke(runtime, new object[] { root });
                int renders = 0;
                var camera = Read<Camera>("_camera");
                void Observe(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
                { if (cam == camera) renders++; }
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
                        byte kind = reader.ReadByte(); reader.ReadInt32(); reader.ReadDouble();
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
                                for (int i = 0; i < 12; i++) reader.ReadSingle();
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
                }
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
#endif
