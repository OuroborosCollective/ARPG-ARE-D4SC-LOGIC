using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AshenCrypt.MemoryForge;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Native PlayMode execution of the shared production Core; no rendered/UI/device claim.</summary>
    public sealed class LearningEvidencePlayModeTests
    {
        private static LearningEvidenceRecorder Recorder(ulong seed) => new LearningEvidenceRecorder(
            "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "native-play-fixture", seed,
            LearningEvidenceRecorder.Hash("native-play-fixture-v1"),
            new LearningSplitManifest(new[] { new LearningSplitGroup("native-play-fixture", seed, LearningPartition.Train) }), syntheticFixture: true);
        private static void Invoke(CharacterProgression profile, string method, params object[] args) =>
            typeof(CharacterProgression).GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(profile, args);
        private static void Set(object owner, string property, object value) => owner.GetType().GetProperty(property).SetValue(owner, value);

        [UnityTest]
        public IEnumerator NativeColdLoadedBearSettlesOriginalActionExactlyOnce()
        {
            const ulong seed = 123;
            var profile = CharacterProgression.CreateEntryProfile();
            Invoke(profile, "DiscoverHungerClue"); Invoke(profile, "TravelHunger", 3, false); profile.Social.EnableForge();
            var world = new ArenaSimulation(seed, profile, 1, LootCatalog.Version1);
            var recorder = Recorder(seed); world.LearningEvidence = recorder;
            for (int i = 0; i < 200; i++)
            {
                long dx = -world.PlayerXmm, dz = -world.PlayerZmm;
                if (Math.Abs(dx) < 600 && Math.Abs(dz) < 600) { world.SetMoveInput(0, 0); break; }
                world.SetMoveInput(Math.Abs(dx) < 500 ? 0 : Math.Sign(dx) * 10000, Math.Abs(dz) < 500 ? 0 : Math.Sign(dz) * 10000);
                world.Step();
            }
            var bear = profile.Road.Bear;
            for (int i = 0; i < 150 && bear.BossWindupTicks == 0; i++) world.Step();
            Assert.Greater(bear.BossWindupTicks, 0);
            ulong committed = bear.Mind.DecisionState.LastTick; string npc = bear.Mind.Id;
            int delay = bear.BossWindupTicks; string save = profile.SaveString();
            Assert.IsTrue(CharacterProgression.TryLoad(save, out var loaded));
            Assert.AreEqual(save, loaded.SaveString());
            var resumed = new ArenaSimulation(seed, loaded, 1, LootCatalog.Version1) { LearningEvidence = recorder };
            int health = loaded.Road.HunterHealth;
            yield return null;
            for (int i = 0; i < delay; i++) resumed.Step();
            var settled = recorder.Outcomes.Where(o => o.NpcId == npc && o.DecisionTick == committed).ToArray();
            Assert.AreEqual(1, settled.Length); Assert.Greater(settled[0].ImpactTick, committed);
            Assert.AreEqual(health - loaded.Road.HunterHealth, settled[0].Effect);
            Assert.Greater(settled[0].Effect, 0);
            Assert.AreEqual("hunter", settled[0].TargetId);
            Assert.IsFalse(recorder.CaptureCommittedOutcome(loaded.Road.Bear.Mind, ForgeAction.Attack, committed,
                loaded.Social.Forge.ProcessedTicks, settled[0].Effect, "damage", settled[0].TargetId));
            Assert.DoesNotThrow(() => recorder.Export(resumed.ComputeWorldHash(), LearningEvidenceRecorder.Hash(loaded.SaveString())));
        }
        [UnityTest]
        public IEnumerator NativeObserverOnOffKeepsWorldAndSaveIdentical()
        {
            ArenaSimulation Village(bool enabled)
            {
                var profile = CharacterProgression.CreateEntryProfile(); Invoke(profile, "EnterVillage"); profile.Social.EnableForge();
                var world = new ArenaSimulation(71, profile, 1, LootCatalog.Version1);
                Assert.IsTrue(world.CompleteArrivalScene());
                if (enabled) world.LearningEvidence = Recorder(71);
                return world;
            }
            var recorded = Village(true); var off = Village(false);
            for (int i = 0; i < 30; i++) { recorded.Step(); off.Step(); }
            yield return null;
            Assert.AreEqual(off.ComputeWorldHash(), recorded.ComputeWorldHash());
            Assert.AreEqual(off.Progression.SaveString(), recorded.Progression.SaveString());
            Assert.IsNull(recorded.LearningEvidence.Fault);
            Assert.Greater(recorded.LearningEvidence.Decisions.Count, 0);
        }
        [UnityTest]
        public IEnumerator NativeOneRattlerStrikePreservesBothPhysicalTargets()
        {
            ArenaSimulation Arrange(bool capture)
            {
                // Adverse placement fixture, followed by the production windup and actual effects.
                var p = CharacterProgression.CreateEntryProfile(); Invoke(p, "TravelHunger", 7, false); p.Social.EnableForge();
                Set(p.Rattler, "Active", true); Set(p.Companion, "Status", CompanionStatus.Waiting);
                Set(p.Companion, "Health", CompanionState.MaximumHealth); Set(p.Companion, "Area", 7);
                Set(p.Companion, "AreaSeed", 0UL);
                var w = new ArenaSimulation(123, p, 1, LootCatalog.Version1);
                // The normal constructor binds the waiting companion's existing mind.
                Assert.IsNotNull(p.Social.Forge.Archive.Get("hunter"));
                Set(p.Companion, "Xmm", w.PlayerXmm + 1000); Set(p.Companion, "Zmm", w.PlayerZmm);
                p.Rattler.Creature.Xmm = w.PlayerXmm + 500; p.Rattler.Creature.Zmm = w.PlayerZmm;
                if (capture) w.LearningEvidence = Recorder(123);
                return w;
            }
            var world = Arrange(true); var off = Arrange(false); world.Step(); off.Step();
            var creature = world.Progression.Rattler.Creature; ulong committed = creature.Mind.DecisionState.LastTick;
            int player = world.PlayerHealth, companion = world.Progression.Companion.Health, windup = creature.BossWindupTicks;
            yield return null;
            for (int i = 0; i < windup; i++) { world.Step(); off.Step(); }
            var effects = world.LearningEvidence.Outcomes.Where(o => o.NpcId == creature.Mind.Id && o.DecisionTick == committed).ToArray();
            Assert.AreEqual(10, windup); Assert.AreEqual(280, player - world.PlayerHealth);
            Assert.AreEqual(280, companion - world.Progression.Companion.Health);
            Assert.AreEqual(2, effects.Length); Assert.AreEqual(560, effects.Sum(o => o.Effect));
            CollectionAssert.AreEqual(new[] { "hunter", "player" }, effects.Select(o => o.TargetId).OrderBy(id => id, StringComparer.Ordinal).ToArray());
            foreach (var effect in effects)
                Assert.IsFalse(world.LearningEvidence.CaptureCommittedOutcome(creature.Mind, ForgeAction.Attack,
                    committed, effect.ImpactTick, effect.Effect, "damage", effect.TargetId));
            Assert.AreEqual(off.ComputeWorldHash(), world.ComputeWorldHash());
            Assert.AreEqual(off.Progression.SaveString(), world.Progression.SaveString());
            Assert.AreEqual(8, creature.Mind.Cognition.Weight(ForgeAction.Attack, 2));
            Assert.IsNull(world.LearningEvidence.Fault);
            Assert.DoesNotThrow(() => world.LearningEvidence.Export(world.ComputeWorldHash(), LearningEvidenceRecorder.Hash(world.Progression.SaveString())));
        }
    }
}
