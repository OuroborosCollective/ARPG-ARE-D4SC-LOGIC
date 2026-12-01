using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;

namespace AshenCrypt.MemoryForge
{
    /// <summary>
    /// An externally admitted, immutable controller candidate. It is never registered, selected for spawns or
    /// consulted by the authoritative decision. The existing ControllerArtifact/ControllerAdmission contract is
    /// the only admission path; this type adds no second registry or promotion mechanism.
    /// </summary>
    public sealed class ShadowCandidate
    {
        public ControllerArtifact Artifact { get; }
        public ControllerAdmission Admission { get; }
        public string BaselineArchetypeId { get; }
        public string BaselineHash { get; }
        internal string BaselineArchetypeCanonical { get; }
        /// <summary>True only when the baseline scores are pure utility scores and the candidate keeps the exact
        /// same ordered rule set, so the host decision's priorities can be reused without recomputing them.</summary>
        internal bool CanReuseBaselineScores { get; }

        private ShadowCandidate(ControllerArtifact artifact, ControllerAdmission admission, ControllerArtifact baseline)
        {
            Artifact = artifact; Admission = admission; BaselineArchetypeId = baseline.ArchetypeId;
            BaselineHash = baseline.Hash; BaselineArchetypeCanonical = baseline.Archetype.Canonical;
            CanReuseBaselineScores = baseline.Network == null &&
                string.Equals(artifact.RulesCanonical, baseline.RulesCanonical, StringComparison.Ordinal);
        }

        /// <summary>Validates an already built candidate against the exact baseline controller and admission receipt.</summary>
        public static bool TryCreate(ControllerArtifact baseline, ControllerArtifact candidate, string expectedHash,
            ControllerAdmission admission, out ShadowCandidate shadow, out string error)
        {
            shadow = null; error = null;
            if (baseline == null) { error = "missing-baseline"; return false; }
            if (candidate == null) { error = "missing-model"; return false; }
            if (!string.Equals(candidate.Hash, expectedHash, StringComparison.Ordinal)) { error = "hash-mismatch"; return false; }
            if (admission == null || !string.Equals(admission.ControllerHash, candidate.Hash, StringComparison.Ordinal) ||
                admission.Failed != 0 || admission.Passed == 0) { error = "admission-rejected"; return false; }
            if (candidate.Network == null) { error = "missing-network"; return false; }
            if (!string.Equals(candidate.Archetype.Canonical, baseline.Archetype.Canonical, StringComparison.Ordinal))
            { error = "archetype-mismatch"; return false; }
            if (RuleActions(candidate) != RuleActions(baseline)) { error = "action-space-mismatch"; return false; }
            if (candidate.DecisionInterval != baseline.DecisionInterval || candidate.MinimumDuration != baseline.MinimumDuration ||
                candidate.Hysteresis != baseline.Hysteresis) { error = "timing-mismatch"; return false; }
            if (candidate.RuntimeVersion != baseline.RuntimeVersion || candidate.MemoryVersion != baseline.MemoryVersion)
            { error = "version-mismatch"; return false; }
            shadow = new ShadowCandidate(candidate, admission, baseline); return true;
        }

        private static ulong RuleActions(ControllerArtifact controller)
        {
            ulong actions = 0;
            foreach (var rule in controller.Rules) actions |= ActionSet.Of(rule.Action);
            return actions;
        }
    }

    /// <summary>
    /// Pure comparison of one already executed baseline decision with one candidate proposal. It reads only the
    /// frozen post-cognition ObservationFrame and never calls Decide, writes DecisionState, records outcomes or
    /// exposes a second action path. Candidate legality is enforced by the existing evaluator mask.
    /// </summary>
    public sealed class ShadowEvaluation
    {
        public ulong Sequence { get; }
        public string NpcId { get; }
        public string Role { get; }
        public ulong Tick { get; }
        public ulong EvaluatedTick { get; }
        public string BaselineControllerHash { get; }
        public string CandidateControllerHash { get; }
        public ForgeAction ActualAction { get; }
        public ForgeAction BaselineAction { get; }
        public ForgeAction CandidateAction { get; }
        public int ActualScore { get; }
        public int BaselineScore { get; }
        public int CandidateScore { get; }
        public bool ActualLegal { get; }
        public bool BaselineTie { get; }
        public bool CandidateTie { get; }
        public bool CandidateDiffers { get; }
        public bool CandidateDiffersFromActual { get; }
        public bool HysteresisSuppressed { get; }
        public bool CandidateWouldBeSuppressed { get; }
        public bool NoLegalAction { get; }
        public string ActualReason { get; }
        public string BaselineReason { get; }
        private readonly Decision _actual;
        private readonly Decision _proposal;
        private readonly ControllerArtifact _candidate;
        private readonly ObservationFrame _candidateObservations;
        private string _canonical;
        private string _candidateTrace;
        public string ActualTrace => _actual.CanonicalTrace;
        public string CandidateTrace
        {
            get
            {
                if (_candidateTrace != null) return _candidateTrace;
                var proposal = _proposal ?? UtilityEvaluator.Evaluate(_candidate, _candidateObservations);
                return _candidateTrace = proposal.CanonicalTrace;
            }
        }
        public ulong LegalMask { get; }
        public ulong CandidateLegalMask { get; }
        public ulong RunningAction { get; }
        public ulong StartedTick { get; }
        public int DecisionAge { get; }
        public int DecisionInterval { get; }
        public int MinimumDuration { get; }
        public int Hysteresis { get; }
        public string Canonical
        {
            get
            {
                if (_canonical != null) return _canonical;
                var text = new StringBuilder("shadow,").Append(NpcId).Append(',').Append(Role).Append(',')
                    .Append(ContractText.Number(Sequence)).Append(',').Append(ContractText.Number(Tick)).Append(',')
                    .Append(ContractText.Number(EvaluatedTick)).Append(',').Append(BaselineControllerHash).Append(',')
                    .Append(CandidateControllerHash).Append(',').Append(ContractText.Number((long)ActualAction)).Append(',')
                    .Append(ContractText.Number((long)BaselineAction)).Append(',').Append(ContractText.Number((long)CandidateAction)).Append(',')
                    .Append(ContractText.Number(ActualScore)).Append(',').Append(ContractText.Number(BaselineScore)).Append(',')
                    .Append(ContractText.Number(CandidateScore)).Append(',').Append(ActualLegal ? '1' : '0').Append(',')
                    .Append(BaselineTie ? '1' : '0').Append(',').Append(CandidateTie ? '1' : '0').Append(',')
                    .Append(CandidateDiffers ? '1' : '0').Append(',').Append(CandidateDiffersFromActual ? '1' : '0').Append(',')
                    .Append(HysteresisSuppressed ? '1' : '0').Append(',').Append(CandidateWouldBeSuppressed ? '1' : '0').Append(',')
                    .Append(NoLegalAction ? '1' : '0').Append(',').Append(ContractText.Number(LegalMask)).Append(',')
                    .Append(ContractText.Number(CandidateLegalMask)).Append(',').Append(ContractText.Number(RunningAction)).Append(',')
                    .Append(ContractText.Number(StartedTick)).Append(',').Append(ContractText.Number(DecisionAge)).Append(',')
                    .Append(ContractText.Number(DecisionInterval)).Append(',').Append(ContractText.Number(MinimumDuration)).Append(',')
                    .Append(ContractText.Number(Hysteresis)).Append(',').Append(ActualReason).Append(',').Append(BaselineReason).Append(',')
                    .Append(ActualTrace).Append(',').Append(CandidateTrace);
                return _canonical = text.ToString();
            }
        }

        private ShadowEvaluation(ulong sequence, NpcMind mind, ulong tick, Decision actual, ForgeAction baselineAction,
            int baselineScore, string baselineReason, Decision proposal, ForgeAction candidateAction, int candidateScore,
            bool candidateTie, ShadowCandidate candidate, ObservationFrame candidateObservations, bool actualLegal, bool baselineTie,
            bool candidateDiffers, bool candidateDiffersFromActual, bool hysteresisSuppressed,
            bool candidateWouldBeSuppressed, bool noLegalAction, ulong legalMask, ulong candidateLegalMask)
        {
            Sequence = sequence; NpcId = mind.Id; Role = mind.Controller.ArchetypeId; Tick = tick;
            EvaluatedTick = mind.DecisionState.EvaluatedTick;
            BaselineControllerHash = mind.Controller.Hash; CandidateControllerHash = candidate.Artifact.Hash;
            ActualAction = actual.Action; BaselineAction = baselineAction; CandidateAction = candidateAction;
            ActualScore = actual.Score; BaselineScore = baselineScore; CandidateScore = candidateScore;
            ActualLegal = actualLegal; BaselineTie = baselineTie; CandidateTie = candidateTie;
            CandidateDiffers = candidateDiffers; CandidateDiffersFromActual = candidateDiffersFromActual;
            HysteresisSuppressed = hysteresisSuppressed; CandidateWouldBeSuppressed = candidateWouldBeSuppressed;
            NoLegalAction = noLegalAction; ActualReason = actual.Reason; BaselineReason = baselineReason;
            _actual = actual; _proposal = proposal;
            _candidate = proposal == null ? candidate.Artifact : null;
            _candidateObservations = proposal == null ? candidateObservations : null;
            LegalMask = legalMask; CandidateLegalMask = candidateLegalMask;
            RunningAction = (ulong)mind.DecisionState.Action; StartedTick = mind.DecisionState.StartedTick;
            DecisionAge = tick >= mind.DecisionState.StartedTick ? (int)Math.Min(int.MaxValue, tick - mind.DecisionState.StartedTick) : 0;
            DecisionInterval = mind.Controller.DecisionInterval; MinimumDuration = mind.Controller.MinimumDuration;
            Hysteresis = mind.Controller.Hysteresis;
        }

        public static ShadowEvaluation Evaluate(ShadowCandidate candidate, NpcMind mind, ObservationFrame frame,
            Decision actualDecision, ulong tick, ulong sequence = 0) =>
            EvaluateCore(candidate, mind, frame, actualDecision, tick, sequence, allowScoreReuse: true);

        /// <summary>Test-only reference path that always rebuilds the full candidate proposal.</summary>
        internal static ShadowEvaluation EvaluateReference(ShadowCandidate candidate, NpcMind mind, ObservationFrame frame,
            Decision actualDecision, ulong tick, ulong sequence = 0) =>
            EvaluateCore(candidate, mind, frame, actualDecision, tick, sequence, allowScoreReuse: false);

        private static ShadowEvaluation EvaluateCore(ShadowCandidate candidate, NpcMind mind, ObservationFrame frame,
            Decision actualDecision, ulong tick, ulong sequence, bool allowScoreReuse)
        {
            if (candidate == null) throw new ArgumentNullException(nameof(candidate));
            if (mind == null) throw new ArgumentNullException(nameof(mind));
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            if (actualDecision == null) throw new ArgumentNullException(nameof(actualDecision));
            var state = mind.DecisionState;
            if (tick < state.LastTick || tick < state.StartedTick) throw new ArgumentException("Shadow tick moved backwards");
            if (state.LastTick != tick || state.LastDecision != actualDecision) throw new ArgumentException("Shadow decision is not the host's latest decision");
            if (!ReferenceEquals(frame, state.ActiveObservation)) throw new ArgumentException("Shadow frame is not the host's frozen predecision frame");
            if (state.LastObservations == null) throw new ArgumentException("Shadow has no evaluated observation frame");
            if (state.EvaluatedTick != tick) throw new ArgumentException("Shadow requires a fresh evaluated tick");
            if (!string.Equals(candidate.BaselineHash, mind.Controller.Hash, StringComparison.Ordinal))
                throw new ArgumentException("Shadow candidate belongs to another baseline controller");
            if (!string.Equals(candidate.BaselineArchetypeCanonical, mind.Controller.Archetype.Canonical, StringComparison.Ordinal))
                throw new ArgumentException("Shadow candidate archetype changed");
            ulong legal = state.LastObservations.LegalActions & mind.Controller.Archetype.AllowedActions;
            if (actualDecision.Action != ForgeAction.None && !ActionSet.Contains(legal, actualDecision.Action))
                throw new ArgumentException("Shadow actual action is outside the legal mask");
            var baseline = Summarize(actualDecision.Priorities);
            Decision proposal = null;
            ForgeAction proposalAction;
            int proposalScore;
            bool candidateTie;
            int runningValue = 0;
            bool runningLegal = false;
            if (allowScoreReuse && candidate.CanReuseBaselineScores)
            {
                EvaluateReusingPriorities(actualDecision.Priorities, candidate.Artifact.Network, state.LastObservations,
                    legal, state.Action, out proposalAction, out proposalScore, out candidateTie, out runningValue, out runningLegal);
            }
            else
            {
                proposal = UtilityEvaluator.Evaluate(candidate.Artifact, state.LastObservations);
                proposalAction = proposal.Action; proposalScore = proposal.Score; candidateTie = HasTie(proposal);
            }
            bool actualLegal = actualDecision.Action != ForgeAction.None && ActionSet.Contains(legal, actualDecision.Action);
            bool candidateDiffers = proposalAction != baseline.action;
            bool candidateDiffersFromActual = proposalAction != actualDecision.Action;
            bool hysteresisSuppressed = actualDecision.Action != baseline.action;
            bool candidateWouldBeSuppressed = false;
            bool stillLegal = ActionSet.Contains(legal, state.Action);
            if (stillLegal && proposalAction != state.Action)
            {
                int currentValue; bool currentLegal;
                if (proposal != null) Find(proposal.Priorities, state.Action, out currentLegal, out currentValue);
                else { currentLegal = runningLegal; currentValue = runningValue; }
                if (currentLegal &&
                    (tick - state.StartedTick < (ulong)mind.Controller.MinimumDuration ||
                     proposalScore - currentValue < mind.Controller.Hysteresis))
                    candidateWouldBeSuppressed = true;
            }
            bool noLegalAction = baseline.action == ForgeAction.None && proposalAction == ForgeAction.None;
            return new ShadowEvaluation(sequence, mind, tick, actualDecision, baseline.action, baseline.score,
                baseline.action != actualDecision.Action ? "highest-utility" : actualDecision.Reason, proposal,
                proposalAction, proposalScore, candidateTie, candidate, state.LastObservations,
                actualLegal, baseline.tie, candidateDiffers, candidateDiffersFromActual,
                hysteresisSuppressed, candidateWouldBeSuppressed, noLegalAction, legal,
                state.LastObservations.LegalActions & candidate.Artifact.Archetype.AllowedActions);
        }

        /// <summary>Reuses the host decision's utility priorities and adds only the candidate network. This is
        /// equivalent to a full evaluator pass because the candidate keeps the exact ordered baseline rule set and
        /// the baseline has no network; it only avoids rebuilding identical ActionScore lists.</summary>
        private static void EvaluateReusingPriorities(IReadOnlyList<ActionScore> priorities, QuantizedNetwork network,
            ObservationFrame observations, ulong legal, ForgeAction runningAction, out ForgeAction action, out int score,
            out bool tie, out int runningValue, out bool runningLegal)
        {
            var neural = network.Evaluate(observations, legal);
            action = ForgeAction.None; score = 0; tie = false; runningValue = 0; runningLegal = false;
            int maximum = int.MinValue, count = 0;
            foreach (var priority in priorities)
            {
                if (!priority.Legal) continue;
                int value = checked(priority.Value + neural[(int)priority.Action]);
                if (priority.Action == runningAction) { runningLegal = true; runningValue = value; }
                if (action == ForgeAction.None || value > maximum) { action = priority.Action; maximum = value; count = 1; }
                else if (value == maximum) count++;
            }
            if (action != ForgeAction.None) { score = maximum; tie = count > 1; }
        }

        private static void Find(IReadOnlyList<ActionScore> priorities, ForgeAction action, out bool legal, out int value)
        {
            foreach (var priority in priorities)
            {
                if (priority.Action != action) continue;
                legal = priority.Legal; value = priority.Value; return;
            }
            legal = false; value = 0;
        }

        private static (ForgeAction action, int score, bool tie) Summarize(IReadOnlyList<ActionScore> priorities)
        {
            ForgeAction chosen = ForgeAction.None; int maximum = int.MinValue, count = 0;
            foreach (var priority in priorities)
            {
                if (!priority.Legal) continue;
                if (chosen == ForgeAction.None || priority.Value > maximum) { chosen = priority.Action; maximum = priority.Value; count = 1; }
                else if (priority.Value == maximum) count++;
            }
            return (chosen, chosen == ForgeAction.None ? 0 : maximum, count > 1);
        }

        private static bool HasTie(Decision decision)
        {
            int maximum = int.MinValue, count = 0;
            foreach (var priority in decision.Priorities)
            {
                if (!priority.Legal) continue;
                if (priority.Value > maximum) { maximum = priority.Value; count = 1; }
                else if (priority.Value == maximum) count++;
            }
            return count > 1;
        }
    }

    public sealed class ShadowEvaluationExport
    {
        public string CanonicalText { get; }
        public string Digest { get; }
        public int EvaluationCount { get; }
        public int CandidateDifferences { get; }
        public int HysteresisSuppressed { get; }
        public int SkippedArchetypes { get; }
        public string CandidateHashes { get; }
        internal ShadowEvaluationExport(string text, int evaluations, int differences, int suppressed, int skipped, string hashes)
        {
            CanonicalText = text; Digest = ShadowEvaluationRecorder.Hash(text); EvaluationCount = evaluations;
            CandidateDifferences = differences; HysteresisSuppressed = suppressed; SkippedArchetypes = skipped;
            CandidateHashes = hashes;
        }
    }

    /// <summary>
    /// Bounded, opt-in, transient observer. It is never serialized, never consulted to choose an action and never
    /// feeds outcomes back into the candidate. Capture failures invalidate the export, not the authoritative step.
    /// </summary>
    public sealed class ShadowEvaluationRecorder
    {
        public const int MaximumEvaluations = 65536;
        private readonly List<ShadowEvaluation> evaluations = new List<ShadowEvaluation>();
        private readonly Dictionary<string, ShadowEvaluation> byKey = new Dictionary<string, ShadowEvaluation>(StringComparer.Ordinal);
        private readonly SortedDictionary<string, ShadowCandidate> candidates;
        public string SourceRevision { get; }
        public string Scenario { get; }
        public ulong Seed { get; }
        public string InputSha256 { get; }
        public string Fault { get; private set; }
        public int EvaluatedCount => evaluations.Count;
        public int ReusedCount { get; private set; }
        public int SkippedArchetypes { get; private set; }
        public IReadOnlyList<ShadowEvaluation> Evaluations => new ReadOnlyCollection<ShadowEvaluation>(evaluations.ToArray());

        public ShadowEvaluationRecorder(string sourceRevision, string scenario, ulong seed, string inputSha256,
            IEnumerable<ShadowCandidate> candidates, bool syntheticFixture = false)
        {
            if (!Hex(sourceRevision, 40) || !Hex(inputSha256, 64) || candidates == null)
                throw new ArgumentException("Missing exact shadow source/input provenance");
            SourceRevision = sourceRevision; Scenario = ContractText.Id(scenario); Seed = seed; InputSha256 = inputSha256;
            this.candidates = new SortedDictionary<string, ShadowCandidate>(StringComparer.Ordinal);
            foreach (var candidate in candidates)
            {
                if (candidate == null) throw new ArgumentException("Null shadow candidate");
                if (this.candidates.ContainsKey(candidate.BaselineArchetypeId)) throw new ArgumentException("Duplicate shadow archetype candidate");
                this.candidates.Add(candidate.BaselineArchetypeId, candidate);
            }
            if (this.candidates.Count == 0) throw new ArgumentException("Empty shadow candidate set");
            EvidenceKind = syntheticFixture ? "SYNTHETIC_FIXTURE" : "HOST_OBSERVED_REPLAY";
        }

        public string EvidenceKind { get; }

        private static bool Hex(string value, int length) => value != null && value.Length == length &&
            value.All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f');

        public static string Hash(string text) => ContractText.Hash(text ?? throw new ArgumentNullException(nameof(text)));

        private void Fail(string reason) { if (Fault == null) Fault = reason; }

        public bool Capture(NpcMind mind, ObservationFrame frame, ulong tick, Decision decision, string sourceOwner)
        {
            if (Fault != null) return false;
            try
            {
                if (mind == null || frame == null || decision == null ||
                    sourceOwner != "ArenaSimulation.StepForgeNpc" && sourceOwner != "ArenaSimulation.StepCompanion" &&
                    sourceOwner != "ArenaSimulation.ForgeCreatureMayAttack" ||
                    mind.DecisionState.LastTick != tick || mind.DecisionState.LastDecision != decision ||
                    !ReferenceEquals(frame, mind.DecisionState.ActiveObservation) || mind.DecisionState.Action != decision.Action ||
                    mind.DecisionState.LastObservations == null || mind.DecisionState.EvaluatedTick > tick)
                { Fail("invalid-shadow-origin"); return false; }
                ulong legal = frame.LegalActions & mind.Controller.Archetype.AllowedActions;
                if (decision.Action != ForgeAction.None && !ActionSet.Contains(legal, decision.Action))
                { Fail("invalid-shadow-origin"); return false; }
                if (mind.DecisionState.EvaluatedTick != tick) { ReusedCount++; return false; }
                if (!candidates.TryGetValue(mind.Controller.ArchetypeId, out var candidate) ||
                    !string.Equals(candidate.BaselineHash, mind.Controller.Hash, StringComparison.Ordinal))
                { SkippedArchetypes++; return false; }
                if (evaluations.Count >= MaximumEvaluations) { Fail("shadow-quota"); return false; }
                string key = mind.Id + "/" + ContractText.Number(tick);
                if (byKey.ContainsKey(key)) { Fail("ambiguous-shadow-origin"); return false; }
                var evaluation = ShadowEvaluation.Evaluate(candidate, mind, frame, decision, tick, (ulong)evaluations.Count + 1);
                evaluations.Add(evaluation); byKey.Add(key, evaluation); return true;
            }
            catch (Exception) { Fail("shadow-capture-failed"); return false; }
        }

        public ShadowEvaluationExport Export(string saveSha256)
        {
            if (Fault != null || evaluations.Count == 0 || !Hex(saveSha256, 64))
                throw new InvalidOperationException("Shadow export lacks valid provenance: " + (Fault ?? "empty-or-invalid-save"));
            var sorted = evaluations.OrderBy(e => e.NpcId, StringComparer.Ordinal).ThenBy(e => e.Tick).ThenBy(e => e.Sequence).ToArray();
            var text = new StringBuilder("AshenCrypt.ShadowEvaluation.v1\n");
            text.Append("source=").Append(SourceRevision).Append('\n');
            text.Append("scenario=").Append(Scenario).Append('\n');
            text.Append("seed=").Append(ContractText.Number(Seed)).Append('\n');
            text.Append("input=").Append(InputSha256).Append('\n');
            text.Append("candidate=").Append(string.Join(",", candidates.Values.Select(c => c.Artifact.Hash))).Append('\n');
            text.Append("evaluations=").Append(ContractText.Number(sorted.Length)).Append('\n');
            text.Append("reused=").Append(ContractText.Number(ReusedCount)).Append('\n');
            text.Append("skipped-archetypes=").Append(ContractText.Number(SkippedArchetypes)).Append('\n');
            text.Append("save=").Append(saveSha256).Append('\n');
            foreach (var row in sorted) text.Append(row.Canonical).Append('\n');
            return new ShadowEvaluationExport(text.ToString(), sorted.Length,
                sorted.Count(e => e.CandidateDiffers), sorted.Count(e => e.HysteresisSuppressed), SkippedArchetypes,
                string.Join(",", candidates.Values.Select(c => c.Artifact.Hash)));
        }
    }
}
