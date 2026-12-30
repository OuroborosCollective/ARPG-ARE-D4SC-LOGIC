using System;
using System.IO;
using System.Text;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AreArpg.UnityClient
{
    // Private QA capture on the identical signed player: create exterior-trace.on in
    // persistentDataPath before launch. The fixed-size numeric records avoid text
    // formatting on the render thread. A cold start always creates a separate file.
    public sealed partial class ArenaRuntime
    {
        private BinaryWriter _exteriorTrace;
        private const long TraceSessionLimit = 64L * 1024 * 1024;
        private long _traceLimit;
        private RenderTexture _traceTarget;

        private void OpenExteriorTrace(string folder)
        {
            if (!_entryProfile || !OpenWorldPilotRuntimeEnabled || _exteriorTrace != null) return;
            try
            {
                if (!File.Exists(Path.Combine(folder, "exterior-trace.on"))) return;
                var directory = Directory.CreateDirectory(Path.Combine(folder, "ExteriorTrace"));
                long available = 4 * TraceSessionLimit;
                foreach (var old in directory.EnumerateFiles("walk-*.bin")) available -= old.Length;
                _traceLimit = Math.Min(available, TraceSessionLimit);
                if (_traceLimit < 4096) { Debug.LogWarning("Exterior trace folder full."); return; }
                string path = Path.Combine(directory.FullName, "walk-" + Guid.NewGuid().ToString("N") + ".bin");
                _exteriorTrace = new BinaryWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write,
                    FileShare.Read, 32768), Encoding.UTF8);
                AttachExteriorTrace();
            }
            catch (Exception e) { TraceFault(e); }
        }

        private void AttachExteriorTrace()
        {
            _exteriorTrace.Write(Encoding.ASCII.GetBytes("ACW2"));
            _exteriorTrace.Write(Application.buildGUID);
            _exteriorTrace.Write(CurrentBuildIdentity());
            _exteriorTrace.Write(Application.version);
            _exteriorTrace.Write(SystemInfo.deviceModel);
            SceneManager.sceneLoaded += TraceSceneLoaded;
            SceneManager.sceneUnloaded += TraceSceneUnloaded;
            SceneManager.activeSceneChanged += TraceSceneChanged;
            RenderPipelineManager.endCameraRendering += TraceRenderedCamera;
            Camera.onPostRender += TraceCamera;
            TraceScene(1, SceneManager.GetActiveScene());
        }

        private void StepObservedSimulation()
        {
            _game.Step();
            TraceExteriorStep();
        }

        // Called once after each real fixed step, including catch-up and parked-route steps.
        private void TraceExteriorStep()
        {
            if (_exteriorTrace == null) return;
            try
            {
                if (!BeginTraceRecord(5)) return;
                var pose = OpenWorldPilotProjection.Capture(_game);
                _exteriorTrace.Write(_game.CurrentTick);
                _exteriorTrace.Write((byte)pose.Location);
                _exteriorTrace.Write(pose.HasWorldPose);
                _exteriorTrace.Write(pose.WorldXmm);
                _exteriorTrace.Write(pose.WorldYmm);
                _exteriorTrace.Write(pose.WorldZmm);
            }
            catch (Exception e) { TraceFault(e); }
        }

        private void TraceSceneLoaded(Scene scene, LoadSceneMode mode) => TraceScene(2, scene);
        private void TraceSceneUnloaded(Scene scene) => TraceScene(3, scene);
        private void TraceSceneChanged(Scene previous, Scene next) => TraceScene(4, next);
        private void TraceScene(byte kind, Scene scene)
        {
            try
            {
                if (!BeginTraceRecord(kind)) return;
                _exteriorTrace.Write((ulong)scene.handle.GetRawData());
                _exteriorTrace.Write(scene.path ?? "");
                if (kind == 1)
                {
                    // A scene that was loaded earlier has no sceneLoaded event in
                    // this trace. Include even slots still loading during Awake.
                    _traceTarget = _camera != null ? _camera.targetTexture : null;
                    _exteriorTrace.Write(Application.isEditor);
                    int count = SceneManager.sceneCount;
                    _exteriorTrace.Write(count);
                    for (int i = 0; i < count; i++)
                    {
                        Scene slot = SceneManager.GetSceneAt(i);
                        string path = slot.path ?? "", name = slot.name ?? "";
                        // Two string prefixes, handle, loaded bit and closing record.
                        if (_exteriorTrace.BaseStream.Position + 32 + Encoding.UTF8.GetByteCount(path)
                            + Encoding.UTF8.GetByteCount(name) > _traceLimit)
                            throw new IOException("Scene inventory exceeds trace capacity");
                        _exteriorTrace.Write((ulong)slot.handle.GetRawData());
                        _exteriorTrace.Write(path);
                        _exteriorTrace.Write(name);
                        _exteriorTrace.Write(slot.isLoaded);
                    }
                }
                _exteriorTrace.Flush();
            }
            catch (Exception e) { TraceFault(e); }
        }

        private void TraceRenderedCamera(ScriptableRenderContext context, Camera camera) => TraceCamera(camera);
        private void TraceCamera(Camera camera)
        {
            if (camera != _camera || _hero == null || _exteriorTrace == null) return;
            try
            {
                // Keep every submission. The Editor may inspect the same camera
                // on a second target. It cannot stand in for the gameplay view.
                if (!BeginTraceRecord(camera.targetTexture == _traceTarget ? (byte)6 : (byte)12)) return;
                var cameraTransform = camera.transform;
                _exteriorTrace.Write((ulong)SceneManager.GetActiveScene().handle.GetRawData());
                _exteriorTrace.Write(EntityId.ToULong(_hero.GetEntityId()));
                TracePoint(_hero.position);
                TracePoint(cameraTransform.position);
                Quaternion rotation = cameraTransform.rotation;
                _exteriorTrace.Write(rotation.x); _exteriorTrace.Write(rotation.y);
                _exteriorTrace.Write(rotation.z); _exteriorTrace.Write(rotation.w);
                _exteriorTrace.Write(_regionFade);
                _exteriorTrace.Write(Time.unscaledDeltaTime);
                _exteriorTrace.Write(PlayerDevice.touchCount);
                _exteriorTrace.Write(PlayerDevice.Scripted != null || _scriptedMove.HasValue);
                // Collision below the hero is a separate observation from the visible ground in the video.
                bool hit = Physics.Raycast(_hero.position + Vector3.up * .5f, Vector3.down,
                    out var footing, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                _exteriorTrace.Write(hit ? EntityId.ToULong(footing.collider.GetEntityId()) : 0UL);
                _exteriorTrace.Write(hit ? footing.point.y : float.NaN);
                if ((Time.frameCount & 63) == 0) _exteriorTrace.Flush();
            }
            catch (Exception e) { TraceFault(e); }
        }

        private void TracePoint(Vector3 value)
        {
            _exteriorTrace.Write(value.x); _exteriorTrace.Write(value.y); _exteriorTrace.Write(value.z);
        }

        private bool BeginTraceRecord(byte kind)
        {
            if (_exteriorTrace == null) return false;
            if (_exteriorTrace.BaseStream.Position + 1024 > _traceLimit)
            {
                CloseExteriorTrace(8);
                return false;
            }
            _exteriorTrace.Write(kind);
            _exteriorTrace.Write(Time.frameCount);
            _exteriorTrace.Write(Time.realtimeSinceStartupAsDouble);
            return true;
        }

        private void TracePause(bool paused)
        {
            try
            {
                if (BeginTraceRecord(paused ? (byte)10 : (byte)11)) _exteriorTrace.Flush();
            }
            catch (Exception e) { TraceFault(e); }
        }

        private void TraceFault(Exception error)
        {
            CloseExteriorTrace(9);
            Debug.LogWarning("Exterior trace stopped: " + error.GetType().Name);
        }

        private void CloseExteriorTrace(byte reason)
        {
            var output = _exteriorTrace;
            if (output == null) return;
            _exteriorTrace = null;
            _traceTarget = null;
            SceneManager.sceneLoaded -= TraceSceneLoaded;
            SceneManager.sceneUnloaded -= TraceSceneUnloaded;
            SceneManager.activeSceneChanged -= TraceSceneChanged;
            RenderPipelineManager.endCameraRendering -= TraceRenderedCamera;
            Camera.onPostRender -= TraceCamera;
            try { using (output) { output.Write(reason); output.Write(Time.frameCount); output.Write(Time.realtimeSinceStartupAsDouble); } }
            catch (IOException e) { Debug.LogWarning("Exterior trace incomplete: " + e.Message); }
        }
    }
}
