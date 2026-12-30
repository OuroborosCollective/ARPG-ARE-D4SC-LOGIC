#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    // Exercise the actual binary callbacks on the live entry fixture even
    // without the private world. Calling a callback is not a rendered frame.
    public sealed partial class EntryJourneyRuntimeTests
    {
        private void InspectTraceRecords(System.Action<BinaryReader, long> check)
        {
            var output = typeof(ArenaRuntime).GetField("_exteriorTrace", Flags);
            var limit = typeof(ArenaRuntime).GetField("_traceLimit", Flags);
            Assert.IsNull(output.GetValue(_runtime));
            long saved = (long)limit.GetValue(_runtime);
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            using var reader = new BinaryReader(stream);
            try
            {
                output.SetValue(_runtime, writer);
                limit.SetValue(_runtime, 65536L);
                CallWorldInteraction("TraceScene", (byte)1, _scene);
                Assert.AreSame(writer, output.GetValue(_runtime));
                long afterInitial = stream.Position;
                stream.Position = 0;
                Assert.AreEqual(1, reader.ReadByte());
                Assert.AreEqual(Time.frameCount, reader.ReadInt32());
                reader.ReadDouble();
                Assert.AreEqual((ulong)_scene.handle.GetRawData(), reader.ReadUInt64());
                Assert.AreEqual(_scene.path, reader.ReadString());
                check(reader, afterInitial);
                Assert.AreSame(writer, output.GetValue(_runtime));
            }
            finally
            {
                output.SetValue(_runtime, null);
                limit.SetValue(_runtime, saved);
            }
        }

        [Test]
        public void Issue878InitialTraceBindsEverySceneAlreadyPresent()
        {
            Assert.IsTrue(_previous.isLoaded && _scene.isLoaded && _previous != _scene);
            InspectTraceRecords((reader, end) =>
            {
                Assert.Less(reader.BaseStream.Position, end, "Active scene alone omits the preloaded runner");
                Assert.AreEqual(Application.isEditor, reader.ReadBoolean());
                int count = reader.ReadInt32();
                Assert.AreEqual(SceneManager.sceneCount, count);
                for (int i = 0; i < count; i++)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    Assert.AreEqual((ulong)scene.handle.GetRawData(), reader.ReadUInt64());
                    Assert.AreEqual(scene.path, reader.ReadString());
                    Assert.AreEqual(scene.name, reader.ReadString());
                    Assert.AreEqual(scene.isLoaded, reader.ReadBoolean());
                }
                Assert.AreEqual(end, reader.BaseStream.Position);
            });
        }

        [Test]
        public void Issue878RecorderKeepsRepeatedCameraCallbacksAndAlternateTargets()
        {
            var camera = (Camera)WorldRuntimeField("_camera");
            var target = camera.targetTexture;
            var other = new RenderTexture(8, 8, 0);
            var eye = camera.transform.position;
            try
            {
                InspectTraceRecords((reader, start) =>
                {
                    var stream = reader.BaseStream;
                    stream.Position = start;
                    CallWorldInteraction("TraceCamera", camera);
                    long record = stream.Position - start;
                    Assert.Greater(record, 0L);
                    camera.transform.position = eye + Vector3.right;
                    CallWorldInteraction("TraceCamera", camera);
                    Assert.AreEqual(start + 2 * record, stream.Position, "Second camera pose lost in the same frame");
                    camera.targetTexture = other;
                    CallWorldInteraction("TraceCamera", camera);
                    Assert.AreEqual(start + 3 * record, stream.Position);
                    for (int i = 0; i < 3; i++)
                    {
                        stream.Position = start + i * record;
                        Assert.AreEqual(i == 2 ? 12 : 6, reader.ReadByte());
                        Assert.AreEqual(Time.frameCount, reader.ReadInt32());
                        reader.ReadDouble();
                        Assert.AreEqual((ulong)_scene.handle.GetRawData(), reader.ReadUInt64());
                        reader.ReadUInt64();
                        reader.ReadSingle(); reader.ReadSingle(); reader.ReadSingle();
                        Assert.AreEqual(i == 0 ? eye.x : eye.x + 1f, reader.ReadSingle(), .0001f);
                    }
                });
            }
            finally
            {
                camera.targetTexture = target;
                camera.transform.position = eye;
                Object.Destroy(other);
            }
        }

        // Observe the real scene manager on an isolated test scene. No authored
        // exterior, transition or gameplay input is asserted by this control.
        [UnityTest]
        public IEnumerator Issue878TraceRecordsRealSceneChangesAndUnloads()
        {
            var output = typeof(ArenaRuntime).GetField("_exteriorTrace", Flags);
            var limit = typeof(ArenaRuntime).GetField("_traceLimit", Flags);
            Assert.IsNull(output.GetValue(_runtime));
            long previousLimit = (long)limit.GetValue(_runtime);
            _runtime.enabled = false;
            using var data = new MemoryStream();
            var witness = SceneManager.CreateScene("SceneInventoryControl878");
            ulong key = (ulong)witness.handle.GetRawData();
            try
            {
                output.SetValue(_runtime, new BinaryWriter(data));
                limit.SetValue(_runtime, 1024L * 1024L);
                CallWorldInteraction("AttachExteriorTrace");
                Assert.IsTrue(SceneManager.SetActiveScene(witness));
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                yield return SceneManager.UnloadSceneAsync(witness);
                Assert.IsFalse(witness.isLoaded);
                Assert.IsNotNull(output.GetValue(_runtime));
            }
            finally
            {
                CallWorldInteraction("CloseExteriorTrace", (byte)7);
                limit.SetValue(_runtime, previousLimit);
                if (SceneManager.GetActiveScene() != _scene) SceneManager.SetActiveScene(_scene);
                if (witness.isLoaded) SceneManager.UnloadSceneAsync(witness);
            }

            using var reader = new BinaryReader(new MemoryStream(data.ToArray()));
            CollectionAssert.AreEqual(new byte[] { 65, 67, 87, 50 }, reader.ReadBytes(4));
            for (int i = 0; i < 4; i++) reader.ReadString();
            var events = new System.Collections.Generic.List<(byte, ulong)>();
            bool preloaded = false;
            while (true)
            {
                byte kind = reader.ReadByte();
                reader.ReadInt32();
                reader.ReadDouble();
                if (kind == 7) break;
                if (kind == 6 || kind == 12)
                {
                    // The graphical Editor may have rendered during unload.
                    Assert.AreEqual(81, reader.ReadBytes(81).Length);
                    continue;
                }
                Assert.That(kind, Is.InRange((byte)1, (byte)4));
                events.Add((kind, reader.ReadUInt64()));
                reader.ReadString();
                if (kind != 1) continue;
                Assert.IsTrue(reader.ReadBoolean());
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    ulong handle = reader.ReadUInt64();
                    reader.ReadString();
                    string name = reader.ReadString();
                    bool loaded = reader.ReadBoolean();
                    if (key == handle && loaded && name == "SceneInventoryControl878") preloaded = true;
                }
            }
            Assert.IsTrue(preloaded, "The extra scene was loaded before the recorder subscribed");
            ulong active = (ulong)_scene.handle.GetRawData();
            CollectionAssert.AreEqual(new (byte, ulong)[] { (1, active), (4, key), (4, active), (3, key) }, events);
            TestContext.WriteLine($"TRACE878 ACW2 preloaded={preloaded} sceneEvents={events.Count} bytes={reader.BaseStream.Length}");
            Assert.AreEqual(reader.BaseStream.Length, reader.BaseStream.Position);
        }
    }

#if ASHEN_OPEN_WORLD_PALLISADE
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
                    CollectionAssert.AreEqual(new byte[] { 65,67,87,50 }, reader.ReadBytes(4));
                    for (int i = 0; i < 4; i++) reader.ReadString();
                    int steps = 0, frames = 0;
                    while (true)
                    {
                        byte kind = reader.ReadByte(); int frame = reader.ReadInt32(); reader.ReadDouble();
                        if (kind == 7) break;
                        switch (kind)
                        {
                            case 1:
                                Assert.AreEqual((ulong)village.handle.GetRawData(), reader.ReadUInt64());
                                Assert.AreEqual(village.path, reader.ReadString());
                                Assert.IsTrue(reader.ReadBoolean());
                                int count = reader.ReadInt32();
                                Assert.AreEqual(SceneManager.sceneCount, count);
                                for (int i = 0; i < count; i++)
                                {
                                    var slot = SceneManager.GetSceneAt(i);
                                    Assert.AreEqual((ulong)slot.handle.GetRawData(), reader.ReadUInt64());
                                    Assert.AreEqual(slot.path, reader.ReadString());
                                    Assert.AreEqual(slot.name, reader.ReadString());
                                    Assert.AreEqual(slot.isLoaded, reader.ReadBoolean());
                                }
                                break;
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
#endif
}
#endif
