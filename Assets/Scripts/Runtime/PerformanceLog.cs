using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AreArpg.Core;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using Unity.Profiling.SystemMetrics;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Owner request 2026-11-26 (System Metrics Mali, Profiling Core): a performance log for development builds, made for
    /// the target tablet (Galaxy Tab A9, Mali-G57). Once a second it writes one line: the area, frame rate, mean and worst
    /// frame time, the Core's own step time, enemies and loot on the ground, the memory in use, and the Mali GPU counters
    /// (active cycles, fragment and vertex load, shader arithmetic, texture and load/store load) where the GPU has them.
    /// Written to <c>persistentDataPath/PerformanceLog/perf-&lt;time&gt;.csv</c>; the owner sends the file after playing.
    /// </summary>
    public sealed class PerformanceLog : MonoBehaviour
    {
        private readonly List<(string name, ProfilerRecorder recorder)> _gpu = new List<(string, ProfilerRecorder)>();
        private ProfilerRecorder _systemMemory, _gcMemory, _gfxMemory;
        private StreamWriter _file;
        // Keep the original CSV prefix and optional Mali columns. Never
        // overwrite another session or delete an earlier diagnostic export.
        private const long SessionBytes = 2L * 1024 * 1024, FolderBytes = 8L * 1024 * 1024;
        private long _remaining;
        private readonly FrameWindow _window = new FrameWindow();
        private readonly FrameTiming[] _timings = new FrameTiming[1];
        private ulong _lastTimestamp;
        private ProfilerRecorder _triangles, _drawCalls;
        private double _windowStart;
        private double? _stepSum;
        private bool _timingAvailable;

        private static string Cell(string text) => (text ?? "").Replace(',', ' ').Replace('\n', ' ').Replace('\r', ' ');

        private static string Quality()
        {
            int index = QualitySettings.GetQualityLevel();
            var names = QualitySettings.names;
            return index.ToString(CultureInfo.InvariantCulture) + " " +
                (index >= 0 && index < names.Length ? Cell(names[index]) : "");
        }

        private static string Profile()
        {
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as
                UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            string scale = pipeline == null ? "" : pipeline.renderScale.ToString("0.000", CultureInfo.InvariantCulture);
            return Application.platform + " " + (Application.isEditor ? "editor" : Debug.isDebugBuild ? "development" : "player") +
                " " + SystemInfo.graphicsDeviceType + " " + Screen.width + "x" + Screen.height +
                " targetFps=" + Application.targetFrameRate + " renderScale=" + scale;
        }

        private static ProfilerRecorder RenderCounter(string name)
        {
            try { return ProfilerRecorder.StartNew(ProfilerCategory.Render, name, 1); }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is NotSupportedException)
            { return default; }
        }

        private static long ReadCount(ProfilerRecorder recorder) =>
            recorder.Valid && recorder.Count > 0 ? recorder.LastValue : -1;

        private void Timings(out double cpuMs, out double gpuMs)
        {
            cpuMs = gpuMs = 0;
            if (!_timingAvailable) return;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timings) == 0) return;
            var timing = _timings[0];
            // The platform may return the same completed frame more than once.
            if (timing.frameStartTimestamp <= _lastTimestamp) return;
            _lastTimestamp = timing.frameStartTimestamp;
            cpuMs = timing.cpuFrameTime;
            gpuMs = timing.gpuFrameTime;
        }

        private bool WriteLine(string line)
        {
            int bytes = Encoding.UTF8.GetByteCount(line) + Encoding.UTF8.GetByteCount(_file.NewLine);
            if (bytes > _remaining)
            {
                CloseFile();
                Debug.LogWarning("ARE_PERFORMANCE_LOG local limit reached. Existing logs retained.");
                return false;
            }
            _file.WriteLine(line);
            _remaining -= bytes;
            return true;
        }

        public string FilePath { get; private set; }
        public int Lines { get; private set; }

        private void OnEnable()
        {
            _window.Reset();
            _stepSum = 0;
            Lines = 0;
            _lastTimestamp = 0;
            _timingAvailable = FrameTimingManager.IsFeatureEnabled();
            _triangles = RenderCounter("Triangles Count");
            _drawCalls = RenderCounter("Draw Calls Count");
            _systemMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            _gcMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            _gfxMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            var mali = SystemMetricsMali.Instance;
            if (mali != null && mali.Active)
            {
                Gpu("GpuActiveCycles", mali.GpuCycles);
                Gpu("GpuFragmentUtilization", mali.GpuFragmentUtilization);
                Gpu("GpuVertexComputeUtilization", mali.GpuVertexAndComputeUtilization);
                Gpu("ShaderArithmeticUtilization", mali.GpuShaderArithmeticUtilization);
                Gpu("ShaderTextureUtilization", mali.GpuShaderTextureUtilization);
                Gpu("ShaderLoadStoreUtilization", mali.GpuShaderLoadStoreUtilization);
            }
            try
            {
                string folder = Path.Combine(Application.persistentDataPath, "PerformanceLog");
                Directory.CreateDirectory(folder);
                _remaining = FolderBytes;
                foreach (string previous in Directory.EnumerateFiles(folder, "perf-*.csv"))
                {
                    _remaining -= new FileInfo(previous).Length;
                    if (_remaining < 4096) break;
                }
                _remaining = Math.Min(SessionBytes, _remaining);
                if (_remaining < 4096)
                {
                    Debug.LogWarning("ARE_PERFORMANCE_LOG folder full. Existing logs retained.");
                    return;
                }
                FilePath = Path.Combine(folder, "perf-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture) + ".csv");
                _file = new StreamWriter(new FileStream(FilePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
                if (!WriteLine("# " + Cell(SystemInfo.deviceModel) + " | " + Cell(SystemInfo.graphicsDeviceName) + " | " + Cell(Application.version) +
                    " | Mali counters " + (_gpu.Count > 0 ? "on" : "off") + " | build=" + ArenaRuntime.CurrentBuildIdentity() +
                    " | quality=" + Quality() + " | profile=" + Profile() + " | CPU/GPU averages; triangle/draw maxima; empty=unavailable")) return;
                var header = new StringBuilder("seconds,area,fps,frameMs,worstFrameMs,coreStepMs,enemies,groundLoot,systemMB,gcMB,gfxMB");
                foreach (var (name, _) in _gpu) header.Append(',').Append(name);
                header.Append(',').Append(FrameWindow.Header).Append(",quality,profile");
                if (!WriteLine(header.ToString())) return;
                _file.Flush();
            }
            catch (Exception error)
            {
                Debug.LogWarning("ARE_PERFORMANCE_LOG could not open its file: " + error.Message);
                CloseFile();
            }
            _windowStart = Time.realtimeSinceStartupAsDouble;
        }

        private void Gpu(string name, ProfilerRecorderHandle handle)
        {
            if (!handle.Valid) return;
            var recorder = new ProfilerRecorder(handle);
            recorder.Start();
            _gpu.Add((name, recorder));
        }

        /// <summary>One frame: its time and the Core's step time in it; a line is written once a second.</summary>
        public void Sample(string area, double coreStepMs, int enemies, int groundLoot) =>
            RecordFrame(area, null, coreStepMs, enemies, groundLoot);

        internal void SampleRuntime(ArenaSimulation game, double? coreStepMs, int enemies, int groundLoot) =>
            RecordFrame(null, game, coreStepMs, enemies, groundLoot);

        private void RecordFrame(string area, ArenaSimulation game, double? coreStepMs, int enemies, int groundLoot)
        {
            if (_file == null) return;
            double frameMs = Time.unscaledDeltaTime * 1000.0;
            Timings(out double cpu, out double gpu);
            long system = ReadCount(_systemMemory), gc = ReadCount(_gcMemory), gfx = ReadCount(_gfxMemory);
            _window.Add(frameMs, cpu, gpu, ReadCount(_triangles), ReadCount(_drawCalls), system, gc, gfx);
            // An unmeasured route frame makes the whole step average unavailable.
            _stepSum += coreStepMs;
            double now = Time.realtimeSinceStartupAsDouble;
            double elapsed = now - _windowStart;
            if (elapsed < 1d && _window.Count < FrameWindow.Capacity) return;
            // Resolve the area only when writing a row. Never retain the simulation
            // or report its parked chapter, enemy count or loot for a route.
            if (game != null)
            {
                if (coreStepMs.HasValue) area = game.ChapterName;
                else
                {
                    var location = OpenWorldPilotProjection.Capture(game).Location;
                    if (location != OpenWorldPilotProjection.Space.Unsupported) area = location.ToString();
                }
            }
            var c = CultureInfo.InvariantCulture;
            var line = new StringBuilder(384);
            line.Append(now.ToString("0.0", c)).Append(',').Append(Cell(area)).Append(',');
            if (elapsed > 0) line.Append((_window.Count / elapsed).ToString("0.0", c));
            line.Append(',').Append(_window.Mean.ToString("0.00", c)).Append(',').Append(_window.Worst.ToString("0.00", c))
                .Append(',');
            if (_stepSum.HasValue) line.Append((_stepSum.Value / _window.Count).ToString("0.000", c));
            line.Append(',');
            if (coreStepMs.HasValue) line.Append(enemies);
            line.Append(',');
            if (coreStepMs.HasValue) line.Append(groundLoot);
            // Keep the original three columns as the final sample of this interval.
            line.Append(',').Append(FrameWindow.Mb(system)).Append(',').Append(FrameWindow.Mb(gc))
                .Append(',').Append(FrameWindow.Mb(gfx));
            foreach (var (_, recorder) in _gpu)
            {
                long value = ReadCount(recorder);
                line.Append(',');
                if (value >= 0) line.Append(value.ToString(c));
            }
            line.Append(',');
            _window.Append(line);
            line.Append(',').Append(Quality()).Append(',').Append(Profile());
            try
            {
                if (!WriteLine(line.ToString())) return;
                _file.Flush();
                Lines++;
            }
            catch (Exception error) { Debug.LogWarning("ARE_PERFORMANCE_LOG write failed: " + error.Message); CloseFile(); }
            _windowStart = now;
            _window.Reset();
            _stepSum = 0;
        }

        private void OnDisable()
        {
            foreach (var (_, recorder) in _gpu) recorder.Dispose();
            _gpu.Clear();
            if (_triangles.Valid) _triangles.Dispose();
            if (_drawCalls.Valid) _drawCalls.Dispose();
            if (_systemMemory.Valid) _systemMemory.Dispose();
            if (_gcMemory.Valid) _gcMemory.Dispose();
            if (_gfxMemory.Valid) _gfxMemory.Dispose();
            CloseFile();
        }

        private void CloseFile()
        {
            try { _file?.Dispose(); } catch (Exception) { }
            _file = null;
        }
    }
}
