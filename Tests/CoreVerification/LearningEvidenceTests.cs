using System;
using System.Linq;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

internal static class LearningEvidenceTests
{
    // Explicit synthetic inputs for adverse/unit cases. Actual baseline provenance belongs to LearningReplay.
    private const string Revision = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private static LearningEvidenceRecorder Recorder(ulong seed, string scenario = "synthetic-learning-tests") =>
        new LearningEvidenceRecorder(Revision, scenario, seed, LearningEvidenceRecorder.Hash("synthetic-fixture-input-v1"),
            new LearningSplitManifest(new[] { new LearningSplitGroup(scenario, seed, LearningPartition.Train) }), syntheticFixture: true);
    private static bool Reject(Action operation)
    {
        try { operation(); return false; }
        catch (ArgumentException) { return true; }
        catch (InvalidOperationException) { return true; }
    }
    public static void Run(Action<bool, string> check)
    {
        check(typeof(ArenaSimulation).GetProperty("LearningEvidence") != null,
            "learning-evidence-has-explicit-opt-in-host-boundary");
        Twins(check);
        SubstitutedFrame(check);
        FramesAndExclusions(check);
        SplitAndProvenance(check);
        DelayedColdLoad(check);
        RattlerMultipleTargets(check);
    }
    private static void SubstitutedFrame(Action<bool, string> check)
    {
        var archive = new MemoryArchive(); var npc = archive.Spawn("mara", "merchant", ForgeDefaults.CreateRegistry());
        var actual = new ObservationFrame(ActionSet.Of(ForgeAction.Eat), new[] { new Observation(Feature.Hunger, 9000), new Observation(Feature.Food, 10000) });
        var changed = new ObservationFrame(ActionSet.Of(ForgeAction.Eat), new[] { new Observation(Feature.Hunger, 1000), new Observation(Feature.Food, 10000) });
        var decision = UtilityEvaluator.Decide(npc.Controller, actual, npc.DecisionState, 1, cognition: npc.Cognition);
        var recorder = Recorder(1);
        recorder.CaptureDecision(npc, changed, 1, decision, "ArenaSimulation.StepForgeNpc");
        check(recorder.Fault == "invalid-decision-origin" && recorder.Decisions.Count == 0 &&
            Reject(() => recorder.Export(0, new string('a', 64))), "learning-rejects-substituted-predecision-frame");
    }
    private static ArenaSimulation Village(bool capture)
    {
        var profile = CharacterProgression.CreateEntryProfile(); profile.EnterVillage(); profile.Social.EnableForge();
        var world = new ArenaSimulation(71, profile, 1, LootCatalog.Version1);
        if (!world.CompleteArrivalScene()) throw new Exception("Learning test arrival failed");
        // Explicit needs/position fixture; production EatAtCamp must still consume the real ration.
        var mara = world.Npcs.Single(n => n.Id == 1);
        mara.Memory.Hunger = 960; mara.Xmm = ArenaSimulation.CampXmm; mara.Zmm = ArenaSimulation.CampZmm;
        if (capture) world.LearningEvidence = Recorder(71);
        return world;
    }
    private static LearningEvidenceExport Export(ArenaSimulation world) => world.LearningEvidence.Export(
        world.ComputeWorldHash(), LearningEvidenceRecorder.Hash(world.Progression.SaveString()));
    private static void Twins(Action<bool, string> check)
    {
        var a = Village(true); var b = Village(true); var off = Village(false);
        int provisions = a.Progression.Social.CampProvisions;
        for (int i = 0; i < 30; i++)
        {
            a.Step(); b.Step(); off.Step();
            check(a.ComputeWorldHash() == b.ComputeWorldHash() && a.ComputeWorldHash() == off.ComputeWorldHash(),
                "learning-export-does-not-change-authoritative-tick-" + i);
        }
        string save = a.Progression.SaveString();
        var one = Export(a); var two = Export(b);
        check(save == b.Progression.SaveString() && save == off.Progression.SaveString() &&
            one.CanonicalText == two.CanonicalText && one.Digest == two.Digest && one.TraceDigest == two.TraceDigest,
            "learning-independent-replay-bytes-trace-world-and-save-match-on-off");
        var eat = a.LearningEvidence.Outcomes.Single(o => o.NpcId == "mara" && o.Action == ForgeAction.Eat);
        var decision = a.LearningEvidence.Decisions.Single(d => d.Sequence == eat.Sequence);
        check(eat.Effect == 600 && eat.ResourceDelta == -1 && eat.TargetId == "mara" && a.Progression.Social.CampProvisions == provisions - 1 &&
            decision.Features[(int)Feature.Hunger] == 9600 && decision.PersonalWeights[(int)ForgeAction.Eat * 4] == 0 &&
            a.Npcs[1].Mind.Cognition.Weight(ForgeAction.Eat, 0) > 0,
            "learning-captures-real-food-debit-and-pre-effect-weights");
        check(a.LearningEvidence.Outcomes.All(o => !o.CanonicalEventId.HasValue) &&
            one.CanonicalText.Contains("unexecuted-alternatives=unknown") && one.CanonicalText.Contains("BUILD_DECLARED") &&
            one.CanonicalText.Contains("SYNTHETIC_FIXTURE"),
            "learning-no-invented-event-or-counterfactual-reward");
        check(one.Digest == LearningEvidenceRecorder.Hash(one.CanonicalText) &&
            one.Digest != LearningEvidenceRecorder.Hash(one.CanonicalText + "x"), "learning-export-digest-covers-exact-bytes");
        var ordered = a.LearningEvidence.Decisions.OrderBy(d => d.NpcId, StringComparer.Ordinal).ThenBy(d => d.Tick).ThenBy(d => d.Sequence);
        int previous = -1;
        foreach (var row in ordered)
        {
            string marker = "8:decision" + row.NpcId.Length + ":" + row.NpcId + row.Role.Length + ":" + row.Role +
                row.Tick.ToString().Length + ":" + row.Tick + row.EvaluatedTick.ToString().Length + ":" + row.EvaluatedTick +
                row.Sequence.ToString().Length + ":" + row.Sequence;
            int at = one.CanonicalText.IndexOf(marker, StringComparison.Ordinal);
            if (at <= previous) throw new Exception("Learning canonical row order invalid");
            previous = at;
        }
        check(previous > 0, "learning-canonical-order-is-npc-tick-sequence-inside-whole-seed-scenario");
        check(Reject(() => a.LearningEvidence = Recorder(72)), "learning-observer-cannot-be-attached-to-foreign-seed");
    }
    private static void FramesAndExclusions(Action<bool, string> check)
    {
        var archive = new MemoryArchive(); var registry = ForgeDefaults.CreateRegistry();
        var npc = archive.Spawn("mara", "merchant", registry); var other = archive.Spawn("dorn", "guard", registry);
        var ev = archive.Append(MemoryKind.Help, "player", "mara", 0, 5000, false, "food", new RelationshipChange(trust: 500));
        archive.Learn("mara", ev.Id, KnowledgeOrigin.Self, "mara", 0);
        archive.Report("mara", "dorn", ev.Id, 0);
        var reported = other.Knowledge(ev.Id);
        archive.Learn("dorn", ev.Id, KnowledgeOrigin.Refuted, "dorn", 0);
        var refuted = other.Knowledge(ev.Id);
        var recorder = Recorder(1);
        ObservationFrame Frame(int hunger) => new ObservationFrame(ActionSet.Of(ForgeAction.Eat),
            new[] { new Observation(Feature.Hunger, hunger), new Observation(Feature.Food, 10000) });
        var first = Frame(7000);
        var decision = UtilityEvaluator.Decide(npc.Controller, first, npc.DecisionState, 1, cognition: npc.Cognition);
        recorder.CaptureDecision(npc, first, 1, decision, "ArenaSimulation.StepForgeNpc");
        check(!recorder.CaptureOutcome(npc, ForgeAction.Attack, 1, 100, "damage") &&
            !recorder.CaptureOutcome(npc, ForgeAction.Eat, 0, 100, "hunger-reduction") &&
            !recorder.CaptureOutcome(npc, ForgeAction.Eat, 1, 0, "hunger-reduction"),
            "learning-rejects-illegal-backdated-and-ineffective-labels");
        check(!recorder.CaptureOutcome(npc, ForgeAction.Eat, 1, 600, "hunger-reduction", cause: reported) &&
            !recorder.CaptureOutcome(npc, ForgeAction.Eat, 1, 600, "hunger-reduction", cause: refuted) &&
            !recorder.CaptureOutcome(npc, ForgeAction.Eat, 1, 600, "hunger-reduction", cause: npc.Knowledge(ev.Id)),
            "learning-rejects-foreign-reported-refuted-and-unproven-causal-labels");
        check(recorder.CaptureOutcome(npc, ForgeAction.Eat, 1, 600, "hunger-reduction", -1) &&
            !recorder.CaptureOutcome(npc, ForgeAction.Eat, 1, 600, "hunger-reduction", -1) && recorder.Outcomes.Count == 1,
            "learning-one-actual-effect-per-original-action-and-target");
        var second = Frame(9500);
        decision = UtilityEvaluator.Decide(npc.Controller, second, npc.DecisionState, 2, cognition: npc.Cognition);
        recorder.CaptureDecision(npc, second, 2, decision, "ArenaSimulation.StepForgeNpc");
        check(recorder.Decisions[1].Features[(int)Feature.Hunger] == 9500 &&
            recorder.Decisions[1].EvaluatedFeatures[(int)Feature.Hunger] == 7000 &&
            recorder.Decisions[1].Tick == 2 && recorder.Decisions[1].EvaluatedTick == 1 &&
            recorder.Decisions[0].Features[(int)Feature.Hunger] == 7000,
            "learning-current-frame-is-not-retained-evaluation-and-old-capture-is-immutable");
        check(!recorder.CaptureCommittedOutcome(npc, ForgeAction.Eat, 1, 3, 600, "hunger-reduction") &&
            !recorder.CaptureOutcome(npc, ForgeAction.Eat, 3, 600, "hunger-reduction"),
            "learning-delayed-effect-cannot-borrow-later-same-action-decision");
        check(recorder.Decisions.All(d => d.NpcId == "mara") && other.Cognition.Weight(ForgeAction.Eat, 0) == 0,
            "learning-does-not-export-another-npcs-knowledge-or-train-it");
        // Exercise real online learning to saturation; a physical effect remains an outcome afterwards.
        for (ulong tick = 3; tick < 25; tick++)
        {
            UtilityEvaluator.Decide(npc.Controller, second, npc.DecisionState, tick, true, npc.Cognition);
            npc.Cognition.RecordOutcome(ForgeAction.Eat, tick, 600);
        }
        decision = UtilityEvaluator.Decide(npc.Controller, second, npc.DecisionState, 25, true, npc.Cognition);
        recorder.CaptureDecision(npc, second, 25, decision, "ArenaSimulation.StepForgeNpc");
        check(!npc.Cognition.RecordOutcome(ForgeAction.Eat, 25, 600) &&
            recorder.CaptureOutcome(npc, ForgeAction.Eat, 25, 600, "hunger-reduction", -1),
            "learning-saturated-weights-do-not-discard-physical-outcome");
    }
    private static void SplitAndProvenance(Action<bool, string> check)
    {
        check(Reject(() => new LearningSplitManifest(new[] {
            new LearningSplitGroup("hunger", 71, LearningPartition.Train),
            new LearningSplitGroup("hunger", 71, LearningPartition.Holdout) })) &&
            Reject(() => new LearningSplitManifest(new[] {
            new LearningSplitGroup("episode-one", 71, LearningPartition.Train),
            new LearningSplitGroup("episode-two", 71, LearningPartition.Validation) })),
            "learning-split-rejects-overlap-and-neighboring-episode-leakage");
        var a = new LearningSplitGroup("hunger", 71, LearningPartition.Train);
        var b = new LearningSplitGroup("hunter", 123, LearningPartition.Holdout);
        var split = new LearningSplitManifest(new[] { a, b });
        check(split.CanonicalText == new LearningSplitManifest(new[] { b, a }).CanonicalText &&
            split.Verify(split.Digest) && !split.Verify(new string('f', 64)) && split.CanonicalText.Contains("shadow-choice-agreement-only"),
            "learning-split-and-metrics-frozen-before-run-with-canonical-digest");
        check(Reject(() => new LearningEvidenceRecorder("unknown", "hunger", 71, new string('a', 64), split)) &&
            Reject(() => new LearningEvidenceRecorder(Revision, "hunger", 71, "", split)) &&
            Reject(() => Recorder(1).Export(0, new string('a', 64))),
            "learning-missing-origin-fails-closed");
        var archive = new MemoryArchive(); var mind = archive.Spawn("mara", "merchant", ForgeDefaults.CreateRegistry());
        var missing = Recorder(1);
        check(!missing.CaptureOutcome(mind, ForgeAction.Eat, 2, 600, "hunger-reduction") && missing.Fault != null &&
            Reject(() => missing.Export(0, new string('a', 64))), "learning-outcome-without-original-decision-cannot-export");
    }
    private static void DelayedColdLoad(Action<bool, string> check)
    {
        const ulong seed = 123;
        var world = HunterEncounterTests.Road(seed, true);
        var recorder = Recorder(seed); world.LearningEvidence = recorder;
        HunterEncounterTests.Move(world, 0, 0);
        var bear = world.Progression.Road.Bear;
        for (int i = 0; i < 150 && bear.BossWindupTicks == 0; i++) world.Step();
        check(bear.BossWindupTicks > 0, "learning-real-road-bear-committed-windup");
        ulong originalTick = bear.Mind.DecisionState.LastTick;
        string originalNpc = bear.Mind.Id;
        int delay = bear.BossWindupTicks;
        string saved = world.Progression.SaveString();
        check(CharacterProgression.TryLoad(saved, out var loaded) && loaded.SaveString() == saved,
            "learning-real-owner-save-before-delayed-impact");
        var resumed = new ArenaSimulation(seed, loaded, 1, LootCatalog.Version1) { LearningEvidence = recorder };
        CharacterProgression.TryLoad(saved, out var noOriginProfile);
        var noOrigin = new ArenaSimulation(seed, noOriginProfile, 1, LootCatalog.Version1) { LearningEvidence = Recorder(seed) };
        int health = loaded.Road.HunterHealth;
        for (int i = 0; i < delay; i++) { resumed.Step(); noOrigin.Step(); }
        var settled = recorder.Outcomes.Where(o => o.NpcId == originalNpc && o.DecisionTick == originalTick).ToArray();
        check(loaded.Road.HunterHealth < health && settled.Length == 1 && settled[0].ImpactTick > originalTick &&
            settled[0].Effect == health - loaded.Road.HunterHealth && settled[0].TargetId == "hunter" &&
            loaded.Road.Bear.Mind.DecisionState.LastTick == originalTick,
            "learning-delayed-real-impact-credited-to-original-action-once-after-cold-load");
        check(!recorder.CaptureCommittedOutcome(loaded.Road.Bear.Mind, ForgeAction.Attack, originalTick, loaded.Social.Forge.ProcessedTicks,
            settled[0].Effect, "damage", settled[0].TargetId) && recorder.Outcomes.Count(o => o.NpcId == originalNpc && o.DecisionTick == originalTick) == 1,
            "learning-repeat-settlement-cannot-duplicate-saved-action");
        check(noOrigin.LearningEvidence.Fault == "missing-original-action" && Reject(() => Export(noOrigin)) &&
            noOrigin.Progression.SaveString() == resumed.Progression.SaveString() && noOrigin.ComputeWorldHash() == resumed.ComputeWorldHash(),
            "learning-fresh-observer-fails-origin-without-interrupting-real-gameplay");
        check(Export(resumed).OutcomeCount > 0, "learning-retained-external-session-exports-cold-load-settlement");
    }
    private static void RattlerMultipleTargets(Action<bool, string> check)
    {
        ArenaSimulation Arrange(bool capture)
        {
            // Explicit adverse placement fixture. Production announces and resolves the actual strike.
            var p = CharacterProgression.CreateEntryProfile(); p.TravelHunger(7, false); p.Social.EnableForge(); p.Rattler.Active = true;
            p.Companion.Status = CompanionStatus.Waiting; p.Companion.Health = CompanionState.MaximumHealth;
            p.Companion.Area = 7; p.Companion.AreaSeed = 0; p.Social.Forge.Ensure("hunter", "companion");
            var w = new ArenaSimulation(123, p, 1, LootCatalog.Version1);
            p.Companion.Xmm = w.PlayerXmm + 1000; p.Companion.Zmm = w.PlayerZmm;
            p.Rattler.Creature.Xmm = w.PlayerXmm + 500; p.Rattler.Creature.Zmm = w.PlayerZmm;
            if (capture) w.LearningEvidence = Recorder(123);
            return w;
        }
        var world = Arrange(true); var off = Arrange(false); world.Step(); off.Step();
        var creature = world.Progression.Rattler.Creature; ulong committed = creature.Mind.DecisionState.LastTick;
        int player = world.PlayerHealth, companion = world.Progression.Companion.Health, windup = creature.BossWindupTicks;
        for (int i = 0; i < windup; i++) { world.Step(); off.Step(); }
        var effects = world.LearningEvidence.Outcomes.Where(o => o.NpcId == creature.Mind.Id && o.DecisionTick == committed).ToArray();
        check(windup == 10 && player - world.PlayerHealth == 280 && companion - world.Progression.Companion.Health == 280 &&
            effects.Length == 2 && effects.Sum(o => o.Effect) == 560 &&
            effects.Select(o => o.TargetId).OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(new[] { "hunter", "player" }),
            "learning-one-committed-rattler-strike-preserves-both-real-target-effects");
        check(world.ComputeWorldHash() == off.ComputeWorldHash() && world.Progression.SaveString() == off.Progression.SaveString() &&
            creature.Mind.Cognition.Weight(ForgeAction.Attack, 2) == 8,
            "learning-multi-target-recording-preserves-original-once-personal-learning");
        check(effects.All(o => !world.LearningEvidence.CaptureCommittedOutcome(creature.Mind, ForgeAction.Attack,
                committed, o.ImpactTick, o.Effect, "damage", o.TargetId)) &&
            world.LearningEvidence.Outcomes.Count(o => o.NpcId == creature.Mind.Id && o.DecisionTick == committed) == 2 &&
            Export(world).OutcomeCount >= 2, "learning-multi-target-settlement-rejects-repeat-of-each-actual-target");
    }
}
