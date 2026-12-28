using System.IO;
using AreArpg.UnityClient;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// The Neuro-Wächter (owner decision of 9 December 2026): check nodes in the game runtime that turn signals into a node
    /// state by evidence with hysteresis, keep a bounded ring of events and a bounded local file, and answer a snapshot query.
    /// No new packages, nothing leaves the device, the Core is never touched.
    /// </summary>
    public sealed class NeuroWaechterTests
    {
        private string _dir;

        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "neuro-waechter-" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        [Test]
        public void ANodeNeedsRepeatedEvidenceBeforeItWarnsAndRecoversSlowly()
        {
            var w = new NeuroWaechter(_dir);
            var node = w.Node(NeuroWaechter.Anzeige);
            Assert.AreEqual(NeuroZustand.Ok, node.Zustand);
            for (int i = 0; i < NeuroWaechter.WarnEvidence - 1; i++) w.Evidence(NeuroWaechter.Anzeige, false, "Held weicht ab");
            Assert.AreEqual(NeuroZustand.Ok, node.Zustand, "A few bad frames are no finding");
            w.Evidence(NeuroWaechter.Anzeige, false, "Held weicht ab");
            Assert.AreEqual(NeuroZustand.Warnung, node.Zustand);
            for (int i = 0; i < NeuroWaechter.FailEvidence - NeuroWaechter.WarnEvidence; i++) w.Evidence(NeuroWaechter.Anzeige, false, "Held weicht ab");
            Assert.AreEqual(NeuroZustand.Fehler, node.Zustand);
            w.Evidence(NeuroWaechter.Anzeige, true, null);
            Assert.AreEqual(NeuroZustand.Fehler, node.Zustand, "One good frame does not clear a failure");
            for (int i = 0; i < NeuroWaechter.FailEvidence + 2; i++) w.Evidence(NeuroWaechter.Anzeige, true, null);
            Assert.AreEqual(NeuroZustand.Ok, node.Zustand, "Steady good evidence clears it");
            Assert.AreEqual(3, w.EventCount, "Ok -> Warnung -> Fehler -> Ok: three changes, no event for unchanged states");
        }

        [Test]
        public void TheEventRingAndTheLocalFileStayBounded()
        {
            var w = new NeuroWaechter(_dir);
            for (int i = 0; i < 4000; i++) { w.Report(NeuroWaechter.Kunst, NeuroZustand.Warnung, "Platzhalter " + i); w.Report(NeuroWaechter.Kunst, NeuroZustand.Ok, "gebunden " + i); }
            Assert.AreEqual(NeuroWaechter.RingSize, w.Events.Count);
            StringAssert.Contains("gebunden 3999", w.Events[w.Events.Count - 1].Nachricht);
            var file = new FileInfo(Path.Combine(_dir, NeuroWaechter.FileName));
            Assert.IsTrue(file.Exists);
            Assert.LessOrEqual(file.Length, NeuroWaechter.FileLimitBytes);
            StringAssert.Contains("gebunden 3999", File.ReadAllText(file.FullName), "The newest events are kept");
        }

        [Test]
        public void ASaveThatDoesNotLoadAgainIsAFailureAndAGoodOneClearsIt()
        {
            var w = new NeuroWaechter(_dir);
            w.CheckSaveNow("AC22|broken", s => false);
            Assert.AreEqual(NeuroZustand.Fehler, w.Node(NeuroWaechter.Spielstand).Zustand, "One unreadable checkpoint is a failure at once");
            w.CheckSaveNow("AC22|good", s => true);
            Assert.AreEqual(NeuroZustand.Ok, w.Node(NeuroWaechter.Spielstand).Zustand);
            w.CheckSaveNow("AC22|throws", s => throw new System.InvalidOperationException("boom"));
            Assert.AreEqual(NeuroZustand.Fehler, w.Node(NeuroWaechter.Spielstand).Zustand, "A crashing check counts as a failed readback");
        }

        [Test]
        public void TheFrameBudgetNodeWatchesSlowFramesAndMemory()
        {
            var w = new NeuroWaechter(_dir);
            for (int i = 0; i < NeuroWaechter.FrameWindow; i++) w.ObserveFrame(1f / 60f, 200L << 20);
            Assert.AreEqual(NeuroZustand.Ok, w.Node(NeuroWaechter.Bildbudget).Zustand);
            for (int i = 0; i < NeuroWaechter.FrameWindow; i++) w.ObserveFrame(i % 4 == 0 ? .08f : 1f / 60f, 200L << 20);
            Assert.AreNotEqual(NeuroZustand.Ok, w.Node(NeuroWaechter.Bildbudget).Zustand, "A quarter of the frames over 50 ms");
            var m = new NeuroWaechter(_dir);
            for (int i = 0; i < NeuroWaechter.FrameWindow; i++) m.ObserveFrame(1f / 60f, NeuroWaechter.MemoryLimitBytes + 1);
            Assert.AreNotEqual(NeuroZustand.Ok, m.Node(NeuroWaechter.Bildbudget).Zustand, "Memory over the limit");
        }

        [Test]
        public void ThePresentationNodeComparesTheHeroWithTheCore()
        {
            var w = new NeuroWaechter(_dir);
            for (int i = 0; i < 60; i++) w.ObservePresentation(10f, 20f, 10.4f, 20.3f);
            Assert.AreEqual(NeuroZustand.Ok, w.Node(NeuroWaechter.Anzeige).Zustand, "Interpolation between ticks is no deviation");
            for (int i = 0; i < 60; i++) w.ObservePresentation(10f, 20f, 16f, 20f);
            Assert.AreEqual(NeuroZustand.Fehler, w.Node(NeuroWaechter.Anzeige).Zustand, "Six metres off for a second is a failure");
        }

        [Test]
        public void AnIsolatedExteriorDisplacementDoesNotPersistAsACurrentFinding()
        {
            var w = new NeuroWaechter(_dir);
            var view = w.Node(NeuroWaechter.Anzeige);
            w.ObservePresentation(0f, 0f, 196.7f, 0f);
            Assert.AreEqual(1, view.Evidenz);
            StringAssert.Contains("196.7 m", view.Nachricht);
            w.ObservePresentation(0f, 0f, 0.1f, 0f);
            Assert.AreEqual(0, view.Evidenz);
            Assert.AreEqual(NeuroZustand.Ok, view.Zustand);
            Assert.AreEqual(0, view.Meldungen);
            Assert.AreEqual(0, w.EventCount);
            StringAssert.DoesNotContain("196.7 m", w.Snapshot());
        }

        [Test]
        public void FrameRecoveryClearsTheCurrentMessageAndRetainsTheHistory()
        {
            var w = new NeuroWaechter(_dir);
            var budget = w.Node(NeuroWaechter.Bildbudget);
            w.Report(NeuroWaechter.Region, NeuroZustand.Ok, "Gebiet 4 · Die alte Muehle");
            for (int i = 0; i < NeuroWaechter.FrameWindow + NeuroWaechter.FailEvidence; i++)
                w.ObserveFrame(.08f, 0);
            Assert.AreEqual(NeuroZustand.Fehler, budget.Zustand);
            w.ObserveFrame(.01f, 0);
            StringAssert.Contains("Langsame Bilder", budget.Nachricht);
            for (int i = 0; i < NeuroWaechter.FrameWindow + NeuroWaechter.FailEvidence; i++)
                w.ObserveFrame(.01f, 0);
            Assert.AreEqual(NeuroZustand.Ok, budget.Zustand);
            Assert.AreEqual(0, budget.Evidenz);
            Assert.AreEqual(3, budget.Meldungen);
            StringAssert.Contains("Langsame Bilder", w.Events[1].Nachricht);
            Assert.AreEqual("wieder in Ordnung", w.Events[2].Nachricht);
            StringAssert.Contains("Gebiet 4 · Die alte Muehle", w.Snapshot());
            Assert.AreEqual("", budget.AktuelleNachricht);
            StringAssert.Contains("Langsame Bilder", budget.Nachricht);
            StringAssert.DoesNotContain("Langsame Bilder", w.Snapshot().Split(new[] { "\"ereignisse\"" },
                System.StringSplitOptions.None)[0]);
        }

        [Test]
        public void TheSnapshotNamesEveryNodeAndTheLastEvents()
        {
            var w = new NeuroWaechter(_dir);
            w.Report(NeuroWaechter.Region, NeuroZustand.Ok, "Gebiet 14 Immergrün");
            w.Report(NeuroWaechter.Kunst, NeuroZustand.Warnung, "Kachel 3_4 fehlt");
            string json = w.Snapshot();
            foreach (string id in new[] { NeuroWaechter.Spielstand, NeuroWaechter.Anzeige, NeuroWaechter.Bildbudget, NeuroWaechter.Kunst, NeuroWaechter.Region })
                StringAssert.Contains("\"" + id + "\"", json);
            StringAssert.Contains("Kachel 3_4 fehlt", json);
            StringAssert.Contains("\"warnung\"", json);
            Assert.IsTrue(json.StartsWith("{") && json.EndsWith("}"));
            StringAssert.DoesNotContain("\n", json, "One line, readable by a script query");
        }
    }
}
