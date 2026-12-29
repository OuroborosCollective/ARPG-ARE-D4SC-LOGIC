using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest]
        public IEnumerator Issue881SettingsAndEmptyReportAgreeWithoutTouchingTheSave()
        {
            _runtime.enabled = false;
            var prior = _runtime.Fehler;
            var folder = System.IO.Path.Combine(Application.temporaryCachePath, System.IO.Path.GetRandomFileName());
            Directory.CreateDirectory(folder);
            try
            {
                var report = new Fehlerbericht(folder);
                var save = Game.Progression.SaveString();
                var hash = Game.ComputeWorldHash();
                _runtime.OpenMenu(ArenaRuntime.MenuSettings);
                yield return null;
                Canvas.ForceUpdateCanvases();
                Assert.AreSame(report, _runtime.Fehler);
                Assert.AreEqual(0, report.Count);
                string identity = _runtime.CurrentFehlerKontext().Build;
                Assert.IsNotEmpty(identity);
                string exported = _runtime.FehlerberichtText();
                Assert.IsTrue(exported.Contains("(Build " + identity + ")"), "Report lacks the build identity");
                Assert.IsTrue(exported.Contains("Keine Fehler gespeichert."), "This is the zero-error case");
                Assert.IsFalse(exported.Contains(save), "A report must not include the save");
                Assert.IsTrue(FindButton("FehlerberichtKopieren").interactable);
                var labels = MenuText("FehlerberichtStatus").transform.parent.GetComponentsInChildren<Text>();
                Assert.IsTrue(labels.Any(t => t.isActiveAndEnabled && t.text.Contains(identity)
                    && t.cachedTextGenerator.characterCountVisible >= t.text.Length),
                    "The build shown in the report must also be readable in Settings");
                Assert.AreEqual(hash, Game.ComputeWorldHash());
                Assert.IsTrue(save == Game.Progression.SaveString(), "The checkpoint changed");
            }
            finally
            {
                typeof(Fehlerbericht).GetProperty(nameof(Fehlerbericht.Active)).SetValue(null, prior);
                _runtime.CloseMenu();
                Directory.Delete(folder, true);
            }
        }

        [UnityTest]
        public IEnumerator Issue881FrameLogReportsTheActualSlowFramesAndBuild()
        {
            _runtime.enabled = false;
            var host = new GameObject("QA Release profiling");
            string file = null;
            try
            {
                var log = host.AddComponent<PerformanceLog>();
                file = log.FilePath;
                Assert.IsTrue(File.Exists(file));
                var observed = new System.Collections.Generic.List<double>();
                int frames = 0, slow33 = 0, slow50 = 0, slow100 = 0;
                // Read the same completed frames as the logger, independently of
                // its aggregation. A missing platform counter has no measured peak.
                var counters = new[] { "system", "gc", "gfx" };
                var memory = counters.Select(name => (ProfilerRecorder)typeof(PerformanceLog)
                    .GetField("_" + name + "Memory", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(log)).ToArray();
                var peaks = new long[counters.Length];
                var samples = new int[counters.Length];
                float deadline = Time.realtimeSinceStartup + 10f;
                while (log.Lines == 0 && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    double ms = Time.unscaledDeltaTime * 1000.0;
                    observed.Add(ms);
                    frames++;
                    if (ms > 33.3) slow33++;
                    if (ms > 50) slow50++;
                    if (ms > 100) slow100++;
                    for (int i = 0; i < memory.Length; i++)
                    {
                        if (!memory[i].Valid || memory[i].Count == 0) continue;
                        long bytes = memory[i].LastValue;
                        if (bytes <= 0) continue;
                        peaks[i] = Math.Max(peaks[i], bytes);
                        samples[i]++;
                    }
                    log.Sample(Game.ChapterName, 0, Game.Monsters.Count(m => !m.IsDead), Game.GroundLoot.Count);
                }
                Assert.Greater(frames, 0);
                Assert.AreEqual(1, log.Lines);
                log.enabled = false;
                string[] lines = File.ReadAllLines(file);
                string[] keys = lines[1].Split(','), values = lines[2].Split(',');
                Assert.AreEqual(keys.Length, values.Length);
                string Value(string key)
                {
                    int i = Array.IndexOf(keys, key);
                    Assert.GreaterOrEqual(i, 0, key);
                    return values[i];
                }
                int Count(string key) => int.Parse(Value(key), CultureInfo.InvariantCulture);
                Assert.AreEqual(frames, Count("frames"));
                Assert.AreEqual(slow33, Count("over33_3ms"));
                Assert.AreEqual(slow50, Count("over50ms"));
                Assert.AreEqual(slow100, Count("over100ms"));
                observed.Sort();
                double p95 = observed[(int)Math.Ceiling(frames * .95) - 1];
                Assert.AreEqual(p95, double.Parse(Value("p95Ms"), CultureInfo.InvariantCulture),
                    Math.Max(1.0, p95 * .02), "The p95 value must describe this exact frame window");
                foreach (string key in new[] { "cpuMs", "gpuMs", "triangles", "drawCalls" })
                    if (Value(key) != "") Assert.GreaterOrEqual(double.Parse(Value(key), CultureInfo.InvariantCulture), 0, key);
                StringAssert.Contains("build=" + _runtime.CurrentFehlerKontext().Build, lines[0]);
                StringAssert.Contains("quality=", lines[0]);
                StringAssert.Contains("profile=", lines[0]);
                for (int i = 0; i < memory.Length; i++)
                {
                    string key = counters[i];
                    string expected = samples[i] == 0 ? "" :
                        (peaks[i] / (1024d * 1024)).ToString("0.0", CultureInfo.InvariantCulture);
                    TestContext.WriteLine($"MEM881 {key} {samples[i]}/{frames} peakMiB={expected}");
                    Assert.AreEqual(expected, Value(key + "PeakMB"), key + " peak over all measured frames");
                    Assert.AreEqual(samples[i], Count(key + "Samples"), key + " supported samples");
                }
            }
            finally
            {
                host.SetActive(false);
                UnityEngine.Object.Destroy(host);
                if (file != null && File.Exists(file)) File.Delete(file);
            }
        }
    }

    public sealed class NeuroWatcherRuntimeTests
    {
        private NeuroWaechter _previous;

        [SetUp]
        public void RememberWatcher() => _previous = NeuroWaechter.Active;

        [TearDown]
        public void RestoreWatcher()
        {
            typeof(NeuroWaechter).GetProperty(nameof(NeuroWaechter.Active))
                .GetSetMethod(true).Invoke(null, new object[] { _previous });
        }

        private enum Signal { Healthy, Slow, Memory, Displaced, Drifting }

        private static void Observe(NeuroWaechter watcher, Signal signal, int frames)
        {
            for (int i = 0; i < frames; ++i)
            {
                watcher.ObserveFrame(signal == Signal.Slow && i % 120 < 65 ? .08f : .05f,
                    signal == Signal.Memory ? 1544L << 20 : 1536L << 20);
                float x = signal == Signal.Displaced ? 2.9f : 2.5f;
                if (signal == Signal.Drifting) x = i % 2 == 0 ? 2.91f : 2.92f;
                watcher.ObservePresentation(0, 0, x, 0);
            }
        }

        // Include the same allocation in both runs. A silent meter must fail the test.
        private static long Measure(NeuroWaechter watcher, Signal signal, int frames, bool events)
        {
            if (!events)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                Observe(watcher, signal, frames);
                var control = new byte[4096];
                long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                GC.KeepAlive(control);
                Assert.GreaterOrEqual(bytes, 4096L);
                return bytes;
            }

            // Some Mono configurations expose the byte API but always return zero.
            using (var recorder = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 1,
                ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread))
            {
                Assert.IsTrue(recorder.Valid, "GC.Alloc unavailable");
                recorder.Start();
                Observe(watcher, signal, frames);
                var control = new byte[4096];
                recorder.Stop();
                GC.KeepAlive(control);
                Assert.Greater(recorder.Count, 0);
                long count = recorder.GetSample(0).Count;
                Assert.Greater(count, 0L);
                return count;
            }
        }

        [UnityTest]
        public IEnumerator Issue881StableWatcherSamplesDoNotAllocate()
        {
            bool events = GC.GetAllocatedBytesForCurrentThread() == 0;
            foreach (Signal signal in Enum.GetValues(typeof(Signal)))
            {
                var watcher = new NeuroWaechter(null);
                Observe(watcher, signal, 240);
                long control = Measure(watcher, signal, 0, events);
                long observed = Measure(watcher, signal, 1200, events);
                Debug.Log($"#881 {signal} {(events ? "events" : "bytes")} control={control} observed={observed}");
                Assert.AreEqual(control, observed, signal.ToString());
                Assert.AreEqual(signal == Signal.Healthy ? 0 : 2, watcher.EventCount);
                bool heroSignal = signal == Signal.Displaced || signal == Signal.Drifting;
                var node = watcher.Node(heroSignal ? NeuroWaechter.Anzeige : NeuroWaechter.Bildbudget);
                if (heroSignal) Assert.AreEqual("Held 2.9 m neben seiner Core-Position", node.Nachricht);
                Assert.AreEqual(signal == Signal.Healthy ? NeuroZustand.Ok : NeuroZustand.Fehler, node.Zustand);
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator Issue881WatcherRetainsThresholdsAndLastBadObservation()
        {
            var watcher = new NeuroWaechter(null);
            var budget = watcher.Node(NeuroWaechter.Bildbudget);
            Observe(watcher, Signal.Slow, 240);
            Assert.AreEqual(2, watcher.EventCount);
            Assert.AreEqual(NeuroZustand.Warnung, watcher.Events[0].Zustand);
            Assert.AreEqual(NeuroZustand.Fehler, watcher.Events[1].Zustand);
            Assert.AreEqual("Langsame Bilder: 65 von 120 über 50 ms", budget.Nachricht);
            Observe(watcher, Signal.Healthy, 52);
            Assert.AreEqual(24, budget.Evidenz);
            Assert.AreEqual("Langsame Bilder: 13 von 120 über 50 ms", budget.Nachricht);
            Observe(watcher, Signal.Healthy, 23);
            Assert.AreEqual(1, budget.Evidenz);
            Assert.AreEqual(NeuroZustand.Fehler, budget.Zustand);
            Observe(watcher, Signal.Healthy, 1);
            Assert.AreEqual(NeuroZustand.Ok, budget.Zustand);
            Assert.AreEqual("Langsame Bilder: 13 von 120 über 50 ms", budget.Nachricht);
            Assert.AreEqual("wieder in Ordnung", watcher.Events[2].Nachricht);

            Observe(watcher, Signal.Memory, 24);
            Assert.AreEqual("Speicher über 1536 MB: 1544 MB", budget.Nachricht);
            watcher.ObserveFrame(.05f, 1545L << 20);
            Assert.AreEqual("Speicher über 1536 MB: 1545 MB", budget.Nachricht);
            var hero = watcher.Node(NeuroWaechter.Anzeige);
            Observe(watcher, Signal.Displaced, 24);
            Assert.AreEqual("Held 2.9 m neben seiner Core-Position", hero.Nachricht);
            foreach (float x in new[] {2.94999f, 2.95f, 2.95001f, 3f, 9.99f, 100.05f, 2.91f})
            {
                watcher.ObservePresentation(0, 0, x, 0);
                float travelled = (float)Math.Sqrt(x * x);
                Assert.AreEqual("Held " + travelled.ToString("0.0", CultureInfo.InvariantCulture)
                    + " m neben seiner Core-Position", hero.Nachricht);
            }
            watcher.ObservePresentation(0, 0, 2.6f, 0);
            Assert.AreEqual("Held 2.6 m neben seiner Core-Position", hero.Nachricht);
            Observe(watcher, Signal.Healthy, 23);
            Assert.AreEqual(NeuroZustand.Fehler, hero.Zustand);
            Observe(watcher, Signal.Healthy, 1);
            Assert.AreEqual(NeuroZustand.Ok, hero.Zustand);
            Assert.AreEqual(0, hero.Evidenz);
            yield break;
        }
    }
}
