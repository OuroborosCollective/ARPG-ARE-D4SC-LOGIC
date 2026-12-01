using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

internal static class ShadowEvaluationTests
{
    private const string Revision = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static string Hash(string text) => ShadowEvaluationRecorder.Hash(text);

    private static bool Reject(Action operation)
    {
        try { operation(); return false; }
        catch (ArgumentException) { return true; }
        catch (InvalidOperationException) { return true; }
    }

    private static QuantizedNetwork Network(int restBias = 10000, int attackBias = 10000, int waitBias = 0)
    {
        int[] input = new int[2 * (int)Feature.Count];
        input[0 * (int)Feature.Count + (int)Feature.Danger] = 10000;
        input[1 * (int)Feature.Count + (int)Feature.Hostility] = 10000;
        int[] hiddenBias = new int[2];
        int[] output = new int[10 * 2];
        output[(int)ForgeAction.Attack * 2 + 0] = attackBias;
        int[] outputBias = new int[10];
        outputBias[(int)ForgeAction.Rest] = restBias;
        outputBias[(int)ForgeAction.Wait] = waitBias;
        return new QuantizedNetwork(2, input, hiddenBias, output, outputBias);
    }

    private static ShadowCandidate Candidate(ControllerArtifact baseline, int restBias = 10000, int attackBias = 10000, int waitBias = 0)
    {
        var candidate = new ControllerArtifact(baseline.Archetype, baseline.ControllerId + ".shadow", baseline.Version + 1,
            baseline.Rules, baseline.DecisionInterval, baseline.MinimumDuration, baseline.Hysteresis,
            baseline.RuntimeVersion, baseline.MemoryVersion, Network(restBias, attackBias, waitBias));
        var admission = ControllerAdmission.Run(candidate, "shadow-safety-v1", new[]
        {
            new RegressionCase(new ObservationFrame(ActionSet.Of(ForgeAction.Wait), Array.Empty<Observation>()), ForgeAction.Wait),
            new RegressionCase(new ObservationFrame(0, Array.Empty<Observation>()), ForgeAction.None)
        });
        if (!ShadowCandidate.TryCreate(baseline, candidate, candidate.Hash, admission, out var shadow, out var error))
            throw new Exception("Synthetic shadow candidate rejected: " + error);
        return shadow;
    }

    private static ShadowEvaluationRecorder Recorder(ulong seed, IEnumerable<NpcMind> minds)
    {
        var candidates = minds.Select(m => m.Controller).GroupBy(c => c.ArchetypeId, StringComparer.Ordinal)
            .Select(g => Candidate(g.First(), restBias: 0, waitBias: 10000)).ToArray();
        return new ShadowEvaluationRecorder(Revision, "synthetic-shadow-tests", seed, Hash("synthetic-shadow-input-v1"),
            candidates, syntheticFixture: true);
    }

    private static void Shadow(ArenaSimulation world, ShadowEvaluationRecorder recorder, bool everyTick = true)
    {
        world.ShadowEvaluation = recorder;
        world.ShadowRotation = everyTick ? ShadowEvaluationRotation.EveryTick : ShadowEvaluationRotation.ThreeOfHundred;
    }

    private sealed record StateSnapshot(ForgeAction Action, ulong StartedTick, ulong NextDecisionTick, ulong LastTick,
        ulong EvaluatedTick, ObservationFrame LastObservations, Decision LastDecision);

    private static StateSnapshot Snapshot(DecisionState state) => new StateSnapshot(state.Action, state.StartedTick,
        state.NextDecisionTick, state.LastTick, state.EvaluatedTick, state.LastObservations, state.LastDecision);

    public static void Run(Action<bool, string> check)
    {
        check(typeof(ArenaSimulation).GetProperty("ShadowEvaluation") != null,
            "shadow-evaluation-has-explicit-opt-in-host-boundary");
        check(typeof(ArenaSimulation).GetProperty("ShadowRotation") != null,
            "shadow-evaluation-has-deterministic-rotation-boundary");
        WolframGoldenVector(check);
        Rotation(check);
        Activation(check);
        PureEvaluationDoesNotMutate(check);
        ForbiddenAndEmptyMask(check);
        TieAndHysteresis(check);
        FastPathEquivalence(check);
        MissingOrDamagedModel(check);
        VillageTwins(check);
        HunterTwins(check);
        SaveLoadTwins(check);
        HunterDeathAndReloadTwins(check);
        VillageRestartTwins(check);
        AreaChangeDoesNotLeakShadow(check);
    }

    private static void WolframGoldenVector(Action<bool, string> check)
    {
        int[] input = new int[2 * (int)Feature.Count];
        input[(int)Feature.Danger] = 10000;
        input[(int)Feature.Count + (int)Feature.Hostility] = 10000;
        int[] output = new int[10 * 2];
        output[(int)ForgeAction.Attack * 2 + 0] = 10000;
        output[(int)ForgeAction.Attack * 2 + 1] = 5000;
        int[] outputBias = new int[10]; outputBias[(int)ForgeAction.Rest] = 10000;
        var network = new QuantizedNetwork(2, input, new int[2], output, outputBias);
        var frame = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Attack, ForgeAction.Rest), new[]
        {
            new Observation(Feature.Danger, 7000), new Observation(Feature.Hostility, 3000)
        });
        var scores = network.Evaluate(frame, ActionSet.Of(ForgeAction.Wait, ForgeAction.Attack, ForgeAction.Rest));
        check(scores[(int)ForgeAction.Attack] == 8500 && scores[(int)ForgeAction.Rest] == 10000 &&
            scores[(int)ForgeAction.Wait] == 0,
            "shadow-wolfram-golden-vector-q10000-nearest-away");
    }

    private static void Rotation(Action<bool, string> check)
    {
        var archive = new MemoryArchive();
        var registry = ForgeDefaults.CreateRegistry();
        var minds = Enumerable.Range(0, 100)
            .Select(i => archive.Spawn("rotation." + i.ToString("D4"), "guard", registry)).ToArray();
        int total = 0;
        bool eachMindOnce = true;
        foreach (var mind in minds)
        {
            int count = 0;
            for (ulong decision = 0; decision < 33; decision++)
            {
                ulong tick = decision * 3;
                if (!ShadowEvaluationRotation.ThreeOfHundred.IsSelected(mind.Id, mind.Controller.DecisionInterval, tick)) continue;
                count++; total++;
            }
            if (count != 1) eachMindOnce = false;
        }
        check(total == 100 && eachMindOnce,
            "shadow-rotation-3-of-100-captures-each-mind-once-per-33-decisions");
        check(ShadowEvaluationRotation.EveryTick.ShouldCapture(minds[0], 1) &&
            ShadowEvaluationRotation.EveryTick.ShouldCapture(minds[0], 2) &&
            !ShadowEvaluationRotation.ThreeOfHundred.ShouldCapture(minds[0], 1) &&
            ShadowEvaluationRotation.ThreeOfHundred.IsSelected(minds[0].Id, 3, 0) ==
            ShadowEvaluationRotation.ThreeOfHundred.IsSelected(minds[0].Id, 3, 99),
            "shadow-rotation-every-tick-fixture-bypasses-sampling-and-default-is-periodic");
        check(Reject(() => new ShadowEvaluationRotation(0, 100)) &&
            Reject(() => new ShadowEvaluationRotation(101, 100)) &&
            Reject(() => new ShadowEvaluationRotation(1, 0)) &&
            Reject(() => ShadowEvaluationRotation.ThreeOfHundred.ShouldCapture(null, 0)) &&
            Reject(() => ShadowEvaluationRotation.ThreeOfHundred.IsSelected("guard", 0, 0)),
            "shadow-rotation-rejects-invalid-window-and-missing-mind");
    }

    private static void Activation(Action<bool, string> check)
    {
        var sampled = Village(true, everyTick: false);
        var full = Village(true);
        check(ReferenceEquals(sampled.ShadowRotation, ShadowEvaluationRotation.ThreeOfHundred) &&
            ReferenceEquals(full.ShadowRotation, ShadowEvaluationRotation.EveryTick),
            "shadow-rotation-default-is-3-of-100-and-fixture-is-explicit");
        for (int i = 0; i < 300; i++)
        {
            sampled.Step(); full.Step();
            check(sampled.ComputeWorldHash() == full.ComputeWorldHash(),
                "shadow-rotation-activation-does-not-change-authoritative-tick-" + i);
        }
        check(sampled.ShadowEvaluation.EvaluatedCount > 0 &&
            sampled.ShadowEvaluation.EvaluatedCount < full.ShadowEvaluation.EvaluatedCount &&
            sampled.ShadowEvaluation.EvaluatedCount <= 12,
            "shadow-rotation-activation-samples-real-village-minds-at-3-of-100");
    }

    private static void PureEvaluationDoesNotMutate(Action<bool, string> check)
    {
        var archive = new MemoryArchive();
        var mind = archive.Spawn("hunter", "companion", ForgeDefaults.CreateRegistry());
        var frame = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest, ForgeAction.Follow),
            new[] { new Observation(Feature.AllyDistance, 0), new Observation(Feature.Danger, 0) });
        var decision = UtilityEvaluator.Decide(mind.Controller, frame, mind.DecisionState, 1, eventChanged: true, cognition: mind.Cognition);
        var candidate = Candidate(mind.Controller);
        var before = Snapshot(mind.DecisionState);
        var shadow = ShadowEvaluation.Evaluate(candidate, mind, frame, decision, 1);
        var after = Snapshot(mind.DecisionState);
        check(before == after, "shadow-pure-evaluate-does-not-mutate-decision-state");
        check(shadow.ActualAction == decision.Action && shadow.BaselineAction == ForgeAction.Follow &&
            shadow.CandidateAction == ForgeAction.Rest && shadow.CandidateDiffers &&
            shadow.CandidateLegalMask == (ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest, ForgeAction.Follow) & mind.Controller.Archetype.AllowedActions),
            "shadow-reports-baseline-intent-candidate-proposal-and-legal-mask");
        check(shadow.Canonical.StartsWith("shadow,", StringComparison.Ordinal) &&
            shadow.Canonical.Contains(shadow.CandidateControllerHash),
            "shadow-row-is-deterministic-and-self-describing");
    }

    private static void ForbiddenAndEmptyMask(Action<bool, string> check)
    {
        var archive = new MemoryArchive();
        var mind = archive.Spawn("dorn", "guard", ForgeDefaults.CreateRegistry());
        var waitOnly = new ObservationFrame(ActionSet.Of(ForgeAction.Wait),
            new[] { new Observation(Feature.Danger, 10000), new Observation(Feature.Hostility, 10000) });
        var decision = UtilityEvaluator.Decide(mind.Controller, waitOnly, mind.DecisionState, 1, eventChanged: true, cognition: mind.Cognition);
        var candidate = Candidate(mind.Controller);
        var shadow = ShadowEvaluation.Evaluate(candidate, mind, waitOnly, decision, 1);
        check(shadow.CandidateAction == ForgeAction.Wait && !shadow.CandidateDiffers &&
            shadow.CandidateLegalMask == ActionSet.Of(ForgeAction.Wait),
            "shadow-forbidden-high-scored-action-cannot-win");

        var empty = new ObservationFrame(0, Array.Empty<Observation>());
        var none = UtilityEvaluator.Decide(mind.Controller, empty, mind.DecisionState, 2, eventChanged: true, cognition: mind.Cognition);
        var emptyShadow = ShadowEvaluation.Evaluate(candidate, mind, empty, none, 2);
        check(none.Action == ForgeAction.None && emptyShadow.NoLegalAction &&
            emptyShadow.BaselineAction == ForgeAction.None && emptyShadow.CandidateAction == ForgeAction.None &&
            emptyShadow.BaselineTie == false && emptyShadow.CandidateTie == false,
            "shadow-empty-mask-has-no-invented-proposal");
    }

    private static ControllerArtifact TieBaseline(int restWeight)
    {
        var archetype = new ArchetypeDefinition("shadowtie", Capability.Needs,
            ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest), (1UL << (int)Feature.Count) - 1, ForgeAction.Wait);
        int[] rest = new int[(int)Feature.Count]; rest[(int)Feature.Fatigue] = restWeight;
        var rules = new[]
        {
            new UtilityRule(ForgeAction.Wait, 0, 0, new int[(int)Feature.Count]),
            new UtilityRule(ForgeAction.Rest, 1, 0, rest)
        };
        return new ControllerArtifact(archetype, "shadow.tie", 1, rules, decisionInterval: 1, minimumDuration: 0, hysteresis: 300);
    }

    private static NpcMind TieMind(ControllerArtifact baseline)
    {
        var registry = new NpcArchetypeControllerRegistry();
        var frame = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest), Array.Empty<Observation>());
        var admission = ControllerAdmission.Run(baseline, "shadow-tie", new[] { new RegressionCase(frame, ForgeAction.Wait) });
        registry.Register(baseline, baseline.Hash, admission);
        var archive = new MemoryArchive();
        return archive.Spawn("tie", "shadowtie", registry);
    }

    private static void TieAndHysteresis(Action<bool, string> check)
    {
        var baseline = TieBaseline(0);
        var mind = TieMind(baseline);
        var frame = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest), Array.Empty<Observation>());
        var decision = UtilityEvaluator.Decide(baseline, frame, mind.DecisionState, 1, eventChanged: true, cognition: mind.Cognition);
        var candidate = Candidate(baseline, restBias: 10000, attackBias: 0);
        var shadow = ShadowEvaluation.Evaluate(candidate, mind, frame, decision, 1);
        check(decision.Action == ForgeAction.Wait && shadow.BaselineTie && shadow.CandidateTie == false &&
            shadow.CandidateAction == ForgeAction.Rest,
            "shadow-tie-preserves-strict-rule-order-and-reports-both-ties");

        var hysteresis = TieBaseline(10000);
        var hmind = TieMind(hysteresis);
        var zero = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest), Array.Empty<Observation>());
        var first = UtilityEvaluator.Decide(hysteresis, zero, hmind.DecisionState, 1, eventChanged: true, cognition: hmind.Cognition);
        var fatigue = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest),
            new[] { new Observation(Feature.Fatigue, 50) });
        var second = UtilityEvaluator.Decide(hysteresis, fatigue, hmind.DecisionState, 2, eventChanged: true, cognition: hmind.Cognition);
        var hcandidate = Candidate(hysteresis, restBias: 0, attackBias: 0);
        var hshadow = ShadowEvaluation.Evaluate(hcandidate, hmind, fatigue, second, 2);
        check(first.Action == ForgeAction.Wait && second.Action == ForgeAction.Wait && second.Reason == "hysteresis" &&
            hshadow.HysteresisSuppressed && hshadow.BaselineAction == ForgeAction.Rest &&
            hshadow.CandidateAction == ForgeAction.Rest && hshadow.CandidateWouldBeSuppressed,
            "shadow-running-action-and-hysteresis-are-reported-without-redeciding");
    }

    private static bool SameEvaluation(ShadowEvaluation a, ShadowEvaluation b) =>
        a.Sequence == b.Sequence && a.NpcId == b.NpcId && a.Role == b.Role && a.Tick == b.Tick &&
        a.EvaluatedTick == b.EvaluatedTick && a.BaselineControllerHash == b.BaselineControllerHash &&
        a.CandidateControllerHash == b.CandidateControllerHash && a.ActualAction == b.ActualAction &&
        a.BaselineAction == b.BaselineAction && a.CandidateAction == b.CandidateAction &&
        a.ActualScore == b.ActualScore && a.BaselineScore == b.BaselineScore && a.CandidateScore == b.CandidateScore &&
        a.ActualLegal == b.ActualLegal && a.BaselineTie == b.BaselineTie && a.CandidateTie == b.CandidateTie &&
        a.CandidateDiffers == b.CandidateDiffers && a.CandidateDiffersFromActual == b.CandidateDiffersFromActual &&
        a.HysteresisSuppressed == b.HysteresisSuppressed && a.CandidateWouldBeSuppressed == b.CandidateWouldBeSuppressed &&
        a.NoLegalAction == b.NoLegalAction && a.ActualReason == b.ActualReason && a.BaselineReason == b.BaselineReason &&
        a.LegalMask == b.LegalMask && a.CandidateLegalMask == b.CandidateLegalMask && a.RunningAction == b.RunningAction &&
        a.StartedTick == b.StartedTick && a.DecisionAge == b.DecisionAge && a.DecisionInterval == b.DecisionInterval &&
        a.MinimumDuration == b.MinimumDuration && a.Hysteresis == b.Hysteresis && a.Canonical == b.Canonical &&
        a.CandidateTrace == b.CandidateTrace;

    private static void FastPathEquivalence(Action<bool, string> check)
    {
        var archive = new MemoryArchive();
        var guard = archive.Spawn("dorn", "guard", ForgeDefaults.CreateRegistry());
        var guardFrame = new ObservationFrame(ActionSet.Of(ForgeAction.Wait),
            new[] { new Observation(Feature.Danger, 10000), new Observation(Feature.Hostility, 10000) });
        var guardDecision = UtilityEvaluator.Decide(guard.Controller, guardFrame, guard.DecisionState, 1,
            eventChanged: true, cognition: guard.Cognition);
        var guardCandidate = Candidate(guard.Controller);
        var fast = ShadowEvaluation.Evaluate(guardCandidate, guard, guardFrame, guardDecision, 1);
        var reference = ShadowEvaluation.EvaluateReference(guardCandidate, guard, guardFrame, guardDecision, 1);
        check(guardCandidate.CanReuseBaselineScores && SameEvaluation(fast, reference) &&
            fast.CandidateAction == ForgeAction.Wait,
            "shadow-fast-path-matches-full-evaluator-on-guard-frame");

        var tieBaseline = TieBaseline(0);
        var tieMind = TieMind(tieBaseline);
        var tieFrame = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest), Array.Empty<Observation>());
        var tieDecision = UtilityEvaluator.Decide(tieBaseline, tieFrame, tieMind.DecisionState, 1,
            eventChanged: true, cognition: tieMind.Cognition);
        var tieCandidate = Candidate(tieBaseline, restBias: 10000, attackBias: 0);
        check(SameEvaluation(ShadowEvaluation.Evaluate(tieCandidate, tieMind, tieFrame, tieDecision, 1),
                ShadowEvaluation.EvaluateReference(tieCandidate, tieMind, tieFrame, tieDecision, 1)) &&
            tieCandidate.CanReuseBaselineScores,
            "shadow-fast-path-matches-full-evaluator-on-tie-and-order");

        var hysteresisBaseline = TieBaseline(10000);
        var hysteresisMind = TieMind(hysteresisBaseline);
        var zero = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest), Array.Empty<Observation>());
        UtilityEvaluator.Decide(hysteresisBaseline, zero, hysteresisMind.DecisionState, 1, eventChanged: true,
            cognition: hysteresisMind.Cognition);
        var fatigue = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest),
            new[] { new Observation(Feature.Fatigue, 50) });
        var second = UtilityEvaluator.Decide(hysteresisBaseline, fatigue, hysteresisMind.DecisionState, 2,
            eventChanged: true, cognition: hysteresisMind.Cognition);
        var hysteresisCandidate = Candidate(hysteresisBaseline, restBias: 0, attackBias: 0);
        check(SameEvaluation(ShadowEvaluation.Evaluate(hysteresisCandidate, hysteresisMind, fatigue, second, 2),
                ShadowEvaluation.EvaluateReference(hysteresisCandidate, hysteresisMind, fatigue, second, 2)) &&
            hysteresisCandidate.CanReuseBaselineScores,
            "shadow-fast-path-matches-full-evaluator-on-hysteresis");

        int[] changedRest = new int[(int)Feature.Count]; changedRest[(int)Feature.Fatigue] = 10000;
        var changedRules = new[]
        {
            new UtilityRule(ForgeAction.Wait, 0, 0, new int[(int)Feature.Count]),
            new UtilityRule(ForgeAction.Rest, 1, 0, changedRest)
        };
        var changed = new ControllerArtifact(tieBaseline.Archetype, "shadow.tie.changed", 2, changedRules,
            decisionInterval: 1, minimumDuration: 0, hysteresis: 300, network: Network(0, 0));
        var changedAdmission = ControllerAdmission.Run(changed, "shadow-changed-rules", new[]
        {
            new RegressionCase(tieFrame, ForgeAction.Wait)
        });
        check(ShadowCandidate.TryCreate(tieBaseline, changed, changed.Hash, changedAdmission, out var changedShadow, out _) &&
            !changedShadow.CanReuseBaselineScores,
            "shadow-same-action-space-but-different-rules-does-not-reuse-baseline-scores");
        var changedDecision = UtilityEvaluator.Decide(tieBaseline, fatigue, tieMind.DecisionState, 2,
            eventChanged: true, cognition: tieMind.Cognition);
        var changedFast = ShadowEvaluation.Evaluate(changedShadow, tieMind, fatigue, changedDecision, 2);
        var changedReference = ShadowEvaluation.EvaluateReference(changedShadow, tieMind, fatigue, changedDecision, 2);
        check(SameEvaluation(changedFast, changedReference) && changedFast.CandidateAction == ForgeAction.Rest &&
            changedFast.CandidateScore == 50,
            "shadow-different-rules-still-use-the-full-candidate-evaluator");

        var networkedBaseline = new ControllerArtifact(tieBaseline.Archetype, "shadow.tie.networked", 1, tieBaseline.Rules,
            decisionInterval: 1, minimumDuration: 0, hysteresis: 300, network: Network(0, 0));
        var networkedMind = TieMind(networkedBaseline);
        var networkedDecision = UtilityEvaluator.Decide(networkedBaseline, fatigue, networkedMind.DecisionState, 1,
            eventChanged: true, cognition: networkedMind.Cognition);
        var networkedCandidate = Candidate(networkedBaseline, restBias: 0, attackBias: 0);
        check(!networkedCandidate.CanReuseBaselineScores &&
            SameEvaluation(ShadowEvaluation.Evaluate(networkedCandidate, networkedMind, fatigue, networkedDecision, 1),
                ShadowEvaluation.EvaluateReference(networkedCandidate, networkedMind, fatigue, networkedDecision, 1)),
            "shadow-network-baseline-never-reuses-utility-scores");
    }

    private static void MissingOrDamagedModel(Action<bool, string> check)
    {
        var baseline = ForgeDefaults.CreateRegistry().BindNew("guard");
        var good = Candidate(baseline);
        var candidateArtifact = good.Artifact;
        var admission = good.Admission;
        check(!ShadowCandidate.TryCreate(null, candidateArtifact, candidateArtifact.Hash, admission, out _, out var missingBaseline) &&
            missingBaseline == "missing-baseline", "shadow-rejects-missing-baseline-controller");
        check(!ShadowCandidate.TryCreate(baseline, candidateArtifact, "ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff", admission, out _, out var badHash) &&
            badHash == "hash-mismatch", "shadow-rejects-damaged-hash");
        var noNetwork = new ControllerArtifact(baseline.Archetype, "ashen.guard.shadow.nonet", 2, baseline.Rules,
            baseline.DecisionInterval, baseline.MinimumDuration, baseline.Hysteresis,
            baseline.RuntimeVersion, baseline.MemoryVersion);
        var noNetworkAdmission = ControllerAdmission.Run(noNetwork, "shadow-no-network", new[]
        {
            new RegressionCase(new ObservationFrame(ActionSet.Of(ForgeAction.Wait), Array.Empty<Observation>()), ForgeAction.Wait)
        });
        check(!ShadowCandidate.TryCreate(baseline, noNetwork, noNetwork.Hash, noNetworkAdmission, out _, out var noModel) &&
            noModel == "missing-network", "shadow-rejects-missing-network");
        check(Reject(() => new ShadowEvaluationRecorder(Revision, "synthetic-shadow-tests", 1, Hash("input"),
            Array.Empty<ShadowCandidate>(), syntheticFixture: true)),
            "shadow-recorder-rejects-empty-candidate-set");

        var archive = new MemoryArchive();
        var guard = archive.Spawn("dorn", "guard", ForgeDefaults.CreateRegistry());
        var frame = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest), Array.Empty<Observation>());
        var recorder = new ShadowEvaluationRecorder(Revision, "synthetic-shadow-tests", 1, Hash("input"),
            new[] { good }, syntheticFixture: true);
        var decision = UtilityEvaluator.Decide(guard.Controller, frame, guard.DecisionState, 1, eventChanged: true, cognition: guard.Cognition);
        check(recorder.Capture(guard, frame, 1, decision, "ArenaSimulation.StepForgeNpc"), "shadow-recorder-captures-real-host-decision");
        var merchant = archive.Spawn("mara", "merchant", ForgeDefaults.CreateRegistry());
        var merchantFrame = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest), Array.Empty<Observation>());
        var merchantDecision = UtilityEvaluator.Decide(merchant.Controller, merchantFrame, merchant.DecisionState, 1, eventChanged: true, cognition: merchant.Cognition);
        check(!recorder.Capture(merchant, merchantFrame, 1, merchantDecision, "ArenaSimulation.StepForgeNpc") &&
            recorder.Fault == null && recorder.SkippedArchetypes == 1,
            "shadow-missing-role-candidate-is-skipped-without-mutating-the-host");
        var export = recorder.Export(Hash("save"));
        check(export.EvaluationCount == 1 && export.SkippedArchetypes == 1 && export.Digest == ShadowEvaluationRecorder.Hash(export.CanonicalText),
            "shadow-export-is-bounded-and-sha256-covered");
        var tampered = new ObservationFrame(ActionSet.Of(ForgeAction.Wait, ForgeAction.Rest), Array.Empty<Observation>());
        check(!recorder.Capture(guard, tampered, 2, decision, "ArenaSimulation.StepForgeNpc") &&
            recorder.Fault == "invalid-shadow-origin" && Reject(() => recorder.Export(Hash("save"))),
            "shadow-substituted-frame-invalidates-export-not-the-authoritative-step");
    }

    private static ArenaSimulation Village(bool shadow, bool everyTick = true)
    {
        var profile = CharacterProgression.CreateEntryProfile(); profile.EnterVillage(); profile.Social.EnableForge();
        var world = new ArenaSimulation(71, profile, BigInteger.One, LootCatalog.Version1);
        if (!world.CompleteArrivalScene()) throw new Exception("Shadow village arrival failed");
        var mara = world.Npcs.Single(n => n.Id == 1);
        mara.Memory.Hunger = 960; mara.Xmm = ArenaSimulation.CampXmm; mara.Zmm = ArenaSimulation.CampZmm;
        if (shadow) Shadow(world, Recorder(71, world.Npcs.Select(n => n.Mind)), everyTick);
        return world;
    }

    private static void VillageTwins(Action<bool, string> check)
    {
        var a = Village(true); var b = Village(true); var off = Village(false);
        for (int i = 0; i < 30; i++)
        {
            a.Step(); b.Step(); off.Step();
            check(a.ComputeWorldHash() == b.ComputeWorldHash() && a.ComputeWorldHash() == off.ComputeWorldHash(),
                "shadow-village-does-not-change-authoritative-tick-" + i);
        }
        string save = a.Progression.SaveString();
        var one = a.ShadowEvaluation.Export(Hash(save));
        var two = b.ShadowEvaluation.Export(Hash(save));
        check(save == b.Progression.SaveString() && save == off.Progression.SaveString() &&
            one.CanonicalText == two.CanonicalText && one.Digest == two.Digest,
            "shadow-village-independent-replay-save-and-export-bytes-match");
        check(a.ShadowEvaluation.EvaluatedCount > 0 && one.CandidateDifferences > 0 &&
            a.Npcs.All(n => n.Mind.DecisionState.LastDecision != null),
            "shadow-village-records-real-dorf-npc-candidate-differences");
    }

    private static void HunterTwins(Action<bool, string> check)
    {
        var a = CompanionForgeTests.RescueFixture(); a.RecruitHunter();
        var b = CompanionForgeTests.RescueFixture(); b.RecruitHunter();
        var off = CompanionForgeTests.RescueFixture(); off.RecruitHunter();
        var hunter = a.Progression.Social.Forge.Archive.Get("hunter");
        Shadow(a, Recorder(73, new[] { hunter }));
        Shadow(b, Recorder(73, new[] { b.Progression.Social.Forge.Archive.Get("hunter") }));
        for (int i = 0; i < 60; i++)
        {
            a.Step(); b.Step(); off.Step();
            check(a.ComputeWorldHash() == b.ComputeWorldHash() && a.ComputeWorldHash() == off.ComputeWorldHash(),
                "shadow-hunter-does-not-change-authoritative-tick-" + i);
        }
        string save = a.Progression.SaveString();
        var one = a.ShadowEvaluation.Export(Hash(save));
        check(save == b.Progression.SaveString() && save == off.Progression.SaveString() &&
            one.CanonicalText == b.ShadowEvaluation.Export(Hash(save)).CanonicalText,
            "shadow-hunter-independent-replay-save-and-export-bytes-match");
        check(a.ShadowEvaluation.EvaluatedCount > 0 && one.CandidateDifferences > 0 &&
            a.Progression.Companion.Status == b.Progression.Companion.Status,
            "shadow-hunter-records-follow-wait-attack-candidate-without-changing-state");
    }

    private static void SaveLoadTwins(Action<bool, string> check)
    {
        var source = Village(true);
        for (int i = 0; i < 30; i++) source.Step();
        string save = source.Progression.SaveString();
        bool firstLoads = CharacterProgression.TryLoad(save, out var first);
        bool secondLoads = CharacterProgression.TryLoad(save, out var second);
        check(firstLoads && secondLoads, "shadow-village-save-load-fixture-is-valid");
        var a = new ArenaSimulation(71, first, BigInteger.One, LootCatalog.Version1);
        var b = new ArenaSimulation(71, second, BigInteger.One, LootCatalog.Version1);
        Shadow(a, Recorder(71, a.Npcs.Select(n => n.Mind)));
        for (int i = 0; i < 20; i++)
        {
            a.Step(); b.Step();
            check(a.ComputeWorldHash() == b.ComputeWorldHash(), "shadow-save-load-does-not-change-authoritative-tick-" + i);
        }
        check(a.Progression.SaveString() == b.Progression.SaveString() &&
            a.ShadowEvaluation.EvaluatedCount > 0,
            "shadow-save-load-preserves-native-bytes-and-shadow-records");
    }

    private static void HunterDeathAndReloadTwins(Action<bool, string> check)
    {
        var a = CompanionForgeTests.RescueFixture(); a.RecruitHunter();
        var b = CompanionForgeTests.RescueFixture(); b.RecruitHunter();
        var off = CompanionForgeTests.RescueFixture(); off.RecruitHunter();
        var hunterA = a.Progression.Social.Forge.Archive.Get("hunter");
        Shadow(a, Recorder(73, new[] { hunterA }));
        Shadow(b, Recorder(73, new[] { b.Progression.Social.Forge.Archive.Get("hunter") }));
        a.Step(); b.Step(); off.Step();
        check(a.ShadowEvaluation.EvaluatedCount > 0 && a.ComputeWorldHash() == b.ComputeWorldHash() &&
            a.ComputeWorldHash() == off.ComputeWorldHash(),
            "shadow-hunter-death-fixture-captures-before-lethal-hit");
        foreach (var world in new[] { a, b, off })
        {
            var c = world.Progression.Companion;
            c.Status = CompanionStatus.Waiting; c.Health = 40;
            c.Xmm = c.PreviousXmm = 5000; c.Zmm = c.PreviousZmm = 9000;
            world.Monsters.Add(new MonsterState { Id = 92, Kind = 0, Xmm = 6000, Zmm = 9000, Health = 10000, MaxHealth = 10000 });
        }
        a.Step(); b.Step(); off.Step();
        check(a.Progression.Companion.Status == CompanionStatus.Dead && a.Progression.Companion.Health == 0 &&
            a.ComputeWorldHash() == b.ComputeWorldHash() && a.ComputeWorldHash() == off.ComputeWorldHash(),
            "shadow-hunter-death-does-not-change-authoritative-death");
        for (int i = 0; i < 10; i++)
        {
            a.Step(); b.Step(); off.Step();
            check(a.ComputeWorldHash() == b.ComputeWorldHash() && a.ComputeWorldHash() == off.ComputeWorldHash(),
                "shadow-dead-hunter-does-not-change-authoritative-tick-" + i);
        }
        string save = a.Progression.SaveString();
        check(save == b.Progression.SaveString() && save == off.Progression.SaveString(),
            "shadow-hunter-death-save-bytes-match");
        bool loadedAok = CharacterProgression.TryLoad(save, out var loadedA);
        bool loadedBok = CharacterProgression.TryLoad(save, out var loadedB);
        bool loadedOffOk = CharacterProgression.TryLoad(save, out var loadedOff);
        check(loadedAok && loadedBok && loadedOffOk, "shadow-hunter-death-save-loads");
        var ra = new ArenaSimulation(73, loadedA, BigInteger.One, LootCatalog.Version1);
        var rb = new ArenaSimulation(73, loadedB, BigInteger.One, LootCatalog.Version1);
        var roff = new ArenaSimulation(73, loadedOff, BigInteger.One, LootCatalog.Version1);
        Shadow(ra, Recorder(73, new[] { loadedA.Social.Forge.Archive.Get("hunter") }));
        for (int i = 0; i < 20; i++)
        {
            ra.Step(); rb.Step(); roff.Step();
            check(ra.ComputeWorldHash() == rb.ComputeWorldHash() && ra.ComputeWorldHash() == roff.ComputeWorldHash(),
                "shadow-dead-hunter-reload-does-not-change-authoritative-tick-" + i);
        }
        check(ra.Progression.Companion.Status == CompanionStatus.Dead &&
            ra.Progression.SaveString() == rb.Progression.SaveString(),
            "shadow-dead-hunter-reload-keeps-death-and-native-bytes");
    }

    private static void VillageRestartTwins(Action<bool, string> check)
    {
        var a = Village(true); var b = Village(true); var off = Village(false);
        for (int i = 0; i < 30; i++) { a.Step(); b.Step(); off.Step(); }
        a.PrepareVillagePlayerRestart(); b.PrepareVillagePlayerRestart(); off.PrepareVillagePlayerRestart();
        string save = a.Progression.SaveString();
        check(save == b.Progression.SaveString() && save == off.Progression.SaveString(),
            "shadow-village-restart-save-bytes-match");
        bool laOk = CharacterProgression.TryLoad(save, out var la);
        bool lbOk = CharacterProgression.TryLoad(save, out var lb);
        bool loOk = CharacterProgression.TryLoad(save, out var lo);
        check(laOk && lbOk && loOk, "shadow-village-restart-save-loads");
        var ra = new ArenaSimulation(71, la, BigInteger.One, LootCatalog.Version1);
        var rb = new ArenaSimulation(71, lb, BigInteger.One, LootCatalog.Version1);
        var roff = new ArenaSimulation(71, lo, BigInteger.One, LootCatalog.Version1);
        Shadow(ra, Recorder(71, ra.Npcs.Select(n => n.Mind)));
        Shadow(rb, Recorder(71, rb.Npcs.Select(n => n.Mind)));
        for (int i = 0; i < 20; i++)
        {
            ra.Step(); rb.Step(); roff.Step();
            check(ra.ComputeWorldHash() == rb.ComputeWorldHash() && ra.ComputeWorldHash() == roff.ComputeWorldHash(),
                "shadow-village-restart-does-not-change-authoritative-tick-" + i);
        }
        check(ra.Progression.SaveString() == rb.Progression.SaveString() &&
            ra.Progression.SaveString() == roff.Progression.SaveString() &&
            ra.ShadowEvaluation.EvaluatedCount > 0,
            "shadow-village-restart-preserves-native-bytes-and-shadow-records");
    }

    private static void AreaChangeDoesNotLeakShadow(Action<bool, string> check)
    {
        var p = CharacterProgression.CreateEntryProfile(); p.EnterVillage(); p.Social.EnableForge();
        var village = new ArenaSimulation(71, p, BigInteger.One, LootCatalog.Version1);
        if (!village.CompleteArrivalScene()) throw new Exception("Shadow area-change arrival failed");
        Shadow(village, Recorder(71, village.Npcs.Select(n => n.Mind)));
        for (int i = 0; i < 10; i++) village.Step();
        string save = village.Progression.SaveString();
        bool paOk = CharacterProgression.TryLoad(save, out var pa);
        bool pbOk = CharacterProgression.TryLoad(save, out var pb);
        check(paOk && pbOk, "shadow-area-change-save-loads");
        pa.DiscoverHungerClue(); pa.TravelHunger(3, false);
        pb.DiscoverHungerClue(); pb.TravelHunger(3, false);
        var a = new ArenaSimulation(73, pa, BigInteger.One, LootCatalog.Version1);
        var b = new ArenaSimulation(73, pb, BigInteger.One, LootCatalog.Version1);
        check(a.ShadowEvaluation == null && b.ShadowEvaluation == null,
            "shadow-area-change-requires-new-explicit-opt-in");
        for (int i = 0; i < 20; i++)
        {
            a.Step(); b.Step();
            check(a.ComputeWorldHash() == b.ComputeWorldHash(),
                "shadow-area-change-does-not-change-authoritative-tick-" + i);
        }
        check(a.Progression.SaveString() == b.Progression.SaveString(),
            "shadow-area-change-preserves-native-bytes");
    }
}
