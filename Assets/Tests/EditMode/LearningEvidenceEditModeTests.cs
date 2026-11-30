using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AshenCrypt.MemoryForge;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    public sealed class LearningEvidenceEditModeTests
    {
        private const string Revision = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private static LearningEvidenceRecorder Recorder() => new LearningEvidenceRecorder(Revision,
            "native-edit-fixture", 71, LearningEvidenceRecorder.Hash("native-edit-fixture-v1"),
            new LearningSplitManifest(new[] { new LearningSplitGroup("native-edit-fixture", 71, LearningPartition.Train) }), syntheticFixture: true);
        private static ArenaSimulation Village(bool capture)
        {
            var profile = CharacterProgression.CreateEntryProfile();
            typeof(CharacterProgression).GetMethod("EnterVillage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(profile, null);
            profile.Social.EnableForge();
            var world = new ArenaSimulation(71, profile, 1, LootCatalog.Version1);
            Assert.IsTrue(world.CompleteArrivalScene());
            // Explicit test placement/need fixture; the normal host must perform the ration debit.
            var mara = world.Npcs.Single(n => n.Id == 1);
            // Fixture-only reflection respects the production setter's assembly boundary.
            mara.Memory.GetType().GetProperty("Hunger").SetValue(mara.Memory, 960);
            mara.Xmm = ArenaSimulation.CampXmm; mara.Zmm = ArenaSimulation.CampZmm;
            if (capture) world.LearningEvidence = Recorder();
            return world;
        }
        [Test]
        public void NativeReplayAndExportAreIdenticalAcrossCulturesAndObserverOff()
        {
            var original = CultureInfo.CurrentCulture;
            try
            {
                var a = Village(true); var b = Village(true); var off = Village(false);
                for (int i = 0; i < 30; i++) { a.Step(); b.Step(); off.Step(); }
                Assert.AreEqual(a.ComputeWorldHash(), off.ComputeWorldHash());
                Assert.AreEqual(a.Progression.SaveString(), off.Progression.SaveString());
                var saveHash = LearningEvidenceRecorder.Hash(a.Progression.SaveString());
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                var one = a.LearningEvidence.Export(a.ComputeWorldHash(), saveHash);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                var two = b.LearningEvidence.Export(b.ComputeWorldHash(), LearningEvidenceRecorder.Hash(b.Progression.SaveString()));
                Assert.AreEqual(one.CanonicalText, two.CanonicalText);
                Assert.AreEqual(one.TraceDigest, two.TraceDigest);
                Assert.AreEqual(one.Digest, LearningEvidenceRecorder.Hash(one.CanonicalText));
                var eat = a.LearningEvidence.Outcomes.Single(o => o.NpcId == "mara" && o.Action == ForgeAction.Eat);
                Assert.AreEqual(600, eat.Effect); Assert.AreEqual(-1, eat.ResourceDelta);
                Assert.IsNull(eat.CanonicalEventId);
            }
            finally { CultureInfo.CurrentCulture = original; }
        }
        [Test]
        public void NativeGroupedSplitAndMissingProvenanceFailClosed()
        {
            Assert.Throws<ArgumentException>(() => new LearningSplitManifest(new[] {
                new LearningSplitGroup("first", 71, LearningPartition.Train),
                new LearningSplitGroup("adjacent", 71, LearningPartition.Holdout) }));
            var recorder = Recorder();
            Assert.Throws<InvalidOperationException>(() => recorder.Export(0, new string('b', 64)));
            var world = Village(false);
            Assert.IsFalse(recorder.CaptureOutcome(world.Npcs[1].Mind, ForgeAction.Eat, 10, 600, "hunger-reduction"));
            Assert.AreEqual("missing-original-action", recorder.Fault);
            world.LearningEvidence = recorder;
            Assert.DoesNotThrow(world.Step);
            Assert.Throws<InvalidOperationException>(() => recorder.Export(world.ComputeWorldHash(), LearningEvidenceRecorder.Hash(world.Progression.SaveString())));
        }
        [Test]
        public void NativeOutcomeDoesNotConfuseTrueKnowledgeWithProvenActionCause()
        {
            var archive = new MemoryArchive(); var mind = archive.Spawn("mara", "merchant", ForgeDefaults.CreateRegistry());
            var e = archive.Append(MemoryKind.Help, "player", "mara", 0, 1000, false, "food", new RelationshipChange());
            Assert.IsTrue(archive.Learn("mara", e.Id, KnowledgeOrigin.Self, "mara", 0));
            var frame = new ObservationFrame(ActionSet.Of(ForgeAction.Eat), new[] { new Observation(Feature.Hunger, 9000), new Observation(Feature.Food, 10000) });
            var decision = UtilityEvaluator.Decide(mind.Controller, frame, mind.DecisionState, 1, cognition: mind.Cognition);
            var recorder = Recorder(); recorder.CaptureDecision(mind, frame, 1, decision, "ArenaSimulation.StepForgeNpc");
            Assert.IsFalse(recorder.CaptureOutcome(mind, ForgeAction.Eat, 1, 600, "hunger-reduction", cause: mind.Knowledge(e.Id)));
            Assert.IsTrue(recorder.CaptureOutcome(mind, ForgeAction.Eat, 1, 600, "hunger-reduction", -1));
            Assert.IsFalse(recorder.CaptureOutcome(mind, ForgeAction.Eat, 1, 600, "hunger-reduction", -1));
            Assert.AreEqual(1, recorder.Outcomes.Count);
        }
    }
}
