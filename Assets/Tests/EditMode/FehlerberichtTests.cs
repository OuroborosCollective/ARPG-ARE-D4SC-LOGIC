using System.IO;
using System.Threading;
using AreArpg.UnityClient;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// Issue #337 (owner 2026-12-14, "Fehler teilen aus dem Spiel heraus ist toll"): the game keeps its newest errors on the
    /// device, survives a restart or a freeze, and builds one shareable report. No new packages, nothing leaves the device
    /// unless the player taps "teilen", no save game and no personal data in the report.
    /// </summary>
    public sealed class FehlerberichtTests
    {
        private string _dir;

        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "fehlerbericht-" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        private static FehlerKontext Kontext() => new FehlerKontext
        {
            Version = "1.0.10", Build = "abc12345 / 29999999", Geraet = "Galaxy Tab A9", System = "Android 14", Grafik = "Mali-G57 (Vulkan)",
            SpeicherMb = 512, Gebiet = "Aschengrenze", Akt = 3, WeltHash = "00ff", Neuro = "{\"knoten\":{}}"
        };

        [Test]
        public void OnlyErrorsExceptionsAndAssertsAreKept()
        {
            var b = new Fehlerbericht(_dir);
            Assert.IsTrue(b.Record(FehlerArt.Ausnahme, "NullReferenceException: x", "at A.B()"));
            Assert.IsTrue(b.Record(FehlerArt.Fehler, "Journey map validation failed", ""));
            Assert.IsTrue(b.Record(FehlerArt.Pruefung, "Assertion failed", ""));
            Assert.IsFalse(b.Record(FehlerArt.Keiner, "a plain log line", ""), "Logs and warnings are no errors");
            Assert.AreEqual(3, b.Count);
        }

        [Test]
        public void TheRingStaysBoundedAndARepeatedErrorIsCountedOnce()
        {
            var b = new Fehlerbericht(_dir);
            for (int i = 0; i < Fehlerbericht.RingSize + 20; i++) b.Record(FehlerArt.Fehler, "Fehler " + i, "");
            Assert.AreEqual(Fehlerbericht.RingSize, b.Count, "Only the newest errors are kept");
            Assert.AreEqual("Fehler " + (Fehlerbericht.RingSize + 19), b.Entries[b.Count - 1].Nachricht);
            for (int i = 0; i < 500; i++) b.Record(FehlerArt.Ausnahme, "Frame error", "at Update()");
            Assert.AreEqual(Fehlerbericht.RingSize, b.Count, "An error repeated every frame takes one entry");
            Assert.AreEqual(500, b.Entries[b.Count - 1].Anzahl);
            var huge = new string('x', 20000);
            b.Record(FehlerArt.Ausnahme, huge, huge);
            Assert.LessOrEqual(b.Entries[b.Count - 1].Nachricht.Length, Fehlerbericht.MessageLimit);
            Assert.LessOrEqual(b.Entries[b.Count - 1].Stack.Length, Fehlerbericht.StackLimit);
        }

        [Test]
        public void TheErrorsSurviveARestartAndClearingRemovesThem()
        {
            var first = new Fehlerbericht(_dir);
            first.Record(FehlerArt.Ausnahme, "InvalidOperationException: Wildwood", "at EnterResourceLand()");
            var second = new Fehlerbericht(_dir); // the game was closed or froze and started again
            Assert.AreEqual(1, second.Count);
            Assert.AreEqual("InvalidOperationException: Wildwood", second.Entries[0].Nachricht);
            Assert.AreEqual("at EnterResourceLand()", second.Entries[0].Stack);
            second.Clear();
            Assert.AreEqual(0, second.Count);
            Assert.AreEqual(0, new Fehlerbericht(_dir).Count, "Clearing also empties the file");
        }

        [Test]
        public void ADamagedFileNeverBreaksTheGame()
        {
            File.WriteAllText(Path.Combine(_dir, Fehlerbericht.FileName), "{not json\n\u0000\u0001\n");
            var b = new Fehlerbericht(_dir);
            Assert.AreEqual(0, b.Count);
            Assert.IsTrue(b.Record(FehlerArt.Fehler, "after damage", ""));
            Assert.AreEqual(1, new Fehlerbericht(_dir).Count);
        }

        [Test]
        public void ErrorsFromOtherThreadsAreKept()
        {
            var b = new Fehlerbericht(_dir);
            var threads = new Thread[4];
            for (int t = 0; t < threads.Length; t++)
            {
                int id = t;
                threads[t] = new Thread(() => { for (int i = 0; i < 10; i++) b.Record(FehlerArt.Fehler, "T" + id + "-" + i, ""); });
                threads[t].Start();
            }
            foreach (var t in threads) t.Join();
            Assert.AreEqual(40, b.Count);
        }

        [Test]
        public void TheReportNamesVersionDevicePlaceAndEveryErrorButStaysBounded()
        {
            var b = new Fehlerbericht(_dir);
            b.Record(FehlerArt.Ausnahme, "InvalidOperationException: Wildwood", "at EnterResourceLand()");
            string report = b.Build(Kontext());
            foreach (string part in new[] { "ASHEN CRYPT FEHLERBERICHT", "1.0.10", "abc12345 / 29999999", "Galaxy Tab A9", "Android 14", "Mali-G57",
                         "Aschengrenze", "Akt 3", "InvalidOperationException: Wildwood", "at EnterResourceLand()", "{\"knoten\":{}}" })
                StringAssert.Contains(part, report);
            for (int i = 0; i < Fehlerbericht.RingSize; i++) b.Record(FehlerArt.Ausnahme, "E" + i + new string('m', 500), new string('s', 1500));
            report = b.Build(Kontext());
            Assert.LessOrEqual(report.Length, Fehlerbericht.ReportLimit, "Small enough for the Android share intent");
            StringAssert.Contains("E" + (Fehlerbericht.RingSize - 1), report, "The newest error is never cut off");
        }

        [Test]
        public void OldErrorsRemainUnknownAndNewIdenticalErrorsAreNotFoldedAcrossBoots()
        {
            File.WriteAllText(Path.Combine(_dir, Fehlerbericht.FileName),
                "{\"Wann\":\"2026-12-31T01:28:26Z\",\"Art\":\"Fehler\",\"Nachricht\":\"mesh\",\"Stack\":\"at Awake()\",\"Anzahl\":1}\n");
            var first = new Fehlerbericht(_dir);
            first.SetBuildIdentity("1.0.23 / 0d8f99a8 / 31462663");
            first.Record(FehlerArt.Fehler, "mesh", "at Awake()");
            first.Record(FehlerArt.Fehler, "mesh", "at Awake()");
            Assert.AreEqual(2, first.Count);
            Assert.AreEqual("", first.Entries[0].Build);
            Assert.AreEqual(2, first.Entries[1].Anzahl);
            var second = new Fehlerbericht(_dir);
            second.SetBuildIdentity("1.0.23 / 0d8f99a8 / 31462663");
            second.Record(FehlerArt.Fehler, "mesh", "at Awake()");
            Assert.AreEqual(3, second.Count);
            Assert.AreEqual(1, second.Entries[2].Anzahl);
            var report = second.Build(Kontext());
            StringAssert.Contains("Build: unbekannt (Altbestand)", report);
            StringAssert.Contains("Build: 1.0.23 / 0d8f99a8 / 31462663", report);
        }

        [Test]
        public void CurrentErrorWithoutBuildStampIsNotLabeledLegacy()
        {
            File.WriteAllText(Path.Combine(_dir, Fehlerbericht.FileName),
                "{\"Wann\":\"2026-12-31T01:28:26Z\",\"Art\":\"Fehler\",\"Nachricht\":\"old mesh\",\"Anzahl\":1}\n");
            var first = new Fehlerbericht(_dir);
            first.Record(FehlerArt.Fehler, "current without stamp", "");
            var afterReload = new Fehlerbericht(_dir);
            string report = afterReload.Build(Kontext());
            StringAssert.Contains("[Build: unbekannt (nicht erfasst)]\ncurrent without stamp", report);
            StringAssert.Contains("[Build: unbekannt (Altbestand)]\nold mesh", report);
        }

        [Test]
        public void StartMarkersAreIncludedBeforeOldErrorsAndReportRemainsBounded()
        {
            var b = new Fehlerbericht(_dir);
            for (int i = 0; i < Fehlerbericht.RingSize; i++)
                b.Record(FehlerArt.Fehler, i.ToString() + new string('m', 500), new string('s', 1500));
            var context = Kontext();
            context.Startup = "Android-Prozesshistorie" + new string('x', 5000);
            string report = b.Build(context);
            Assert.LessOrEqual(report.Length, Fehlerbericht.ReportLimit);
            StringAssert.Contains("Android-Prozesshistorie", report);
            StringAssert.Contains("Fehler (", report);
            Assert.Less(report.IndexOf("Android-Prozesshistorie"), report.IndexOf("Fehler ("));
        }

        [Test]
        public void StartupJournalKeepsPriorCrashMarkerAndMatchesOnlyThePidLifetime()
        {
            var first = new StartupJournal(_dir, 17, "old", 1000);
            first.Mark(StartupStage.CourtBendStarted, 1100);
            first.LowMemory(1200);
            var second = new StartupJournal(_dir, 18, "new", 2000);
            Assert.AreEqual("old", second.BuildForExit(17, 1500));
            Assert.AreEqual("unbekannt", second.BuildForExit(17, 900));
            Assert.AreEqual("unbekannt", second.BuildForExit(17, 2000));
            Assert.AreEqual("unbekannt", second.BuildForExit(18, 2100));
            StringAssert.Contains("CourtBendStarted LowMemory-Warnungen=1", second.Describe());
        }

        [Test]
        public void AnEmptyReportSaysSo()
        {
            StringAssert.Contains("Keine Fehler gespeichert", new Fehlerbericht(_dir).Build(Kontext()));
            Assert.AreEqual(0, new Fehlerbericht(null).Count, "Without a folder it still works, only in memory");
        }
    }
}
