using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;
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
            }
            finally
            {
                host.SetActive(false);
                UnityEngine.Object.Destroy(host);
                if (file != null && File.Exists(file)) File.Delete(file);
            }
        }
    }
}

