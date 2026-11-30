using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AshenCrypt.MemoryForge
{
    public enum LearningPartition { Train, Validation, Holdout }

    /// <summary>A whole scenario/seed group: every NPC and adjacent episode stays in this partition.</summary>
    public sealed class LearningSplitGroup
    {
        public string Scenario { get; }
        public ulong Seed { get; }
        public LearningPartition Partition { get; }
        public LearningSplitGroup(string scenario, ulong seed, LearningPartition partition)
        {
            Scenario = ContractText.Id(scenario); Seed = seed; Partition = partition;
            if (partition < LearningPartition.Train || partition > LearningPartition.Holdout)
                throw new ArgumentOutOfRangeException(nameof(partition));
        }
    }

    /// <summary>Frozen before replay/training. No per-row random split and no wall-clock inputs.</summary>
    public sealed class LearningSplitManifest
    {
        public const string Metrics = "ashen.learning-metrics.v1:actual-success=declared-scenario-predicate;damage=actual-hp-delta;resources=actual-debit;action-toggling=consecutive-selected-action-changes-per-npc;decisions=host-executions;evaluations=changed-evaluated-tick;utility=admitted-controller-without-personal-shadow-choice-agreement-only;timing=external-monotonic-duration;allocations=external-thread-allocated-bytes";
        private readonly LearningSplitGroup[] groups;
        public string CanonicalText { get; }
        public string Digest { get; }
        public LearningSplitManifest(IEnumerable<LearningSplitGroup> groups)
        {
            if (groups == null) throw new ArgumentNullException(nameof(groups));
            this.groups = groups.Take(1025).OrderBy(g => g.Seed).ThenBy(g => g.Scenario, StringComparer.Ordinal).ToArray();
            if (this.groups.Length == 0 || this.groups.Length > 1024) throw new ArgumentException("Split group quota");
            var seeds = new Dictionary<ulong, LearningPartition>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var text = new StringBuilder();
            LearningEvidenceRecorder.Fields(text, "ashen.learning-split.v1", Metrics);
            foreach (var group in this.groups)
            {
                string key = group.Scenario + ":" + ContractText.Number(group.Seed);
                if (!keys.Add(key) || seeds.TryGetValue(group.Seed, out var previous) && previous != group.Partition)
                    throw new ArgumentException("Overlapping scenario/seed group or neighboring-episode split");
                seeds[group.Seed] = group.Partition;
                LearningEvidenceRecorder.Fields(text, group.Scenario, ContractText.Number(group.Seed), group.Partition.ToString());
            }
            CanonicalText = text.ToString(); Digest = LearningEvidenceRecorder.Hash(CanonicalText);
        }
        internal LearningPartition Resolve(string scenario, ulong seed)
        {
            var group = groups.SingleOrDefault(g => g.Scenario == scenario && g.Seed == seed);
            if (group == null) throw new ArgumentException("Scenario/seed absent from frozen split");
            return group.Partition;
        }
        public bool Verify(string expectedDigest) => Digest == expectedDigest;
    }

    /// <summary>Immutable pre-effect observation; no live mind, simulation or writable arrays escape.</summary>
    public sealed class LearningDecisionRecord
    {
        public string NpcId { get; }
        public string Role { get; }
        public ulong Tick { get; }
        public ulong EvaluatedTick { get; }
        public ulong Sequence { get; }
        public ForgeAction Action { get; }
        public ForgeAction UtilityAction { get; }
        public bool UtilityIncludesAdmittedNetwork { get; }
        public ulong LegalMask { get; }
        public ulong PresentFeatures { get; }
        public string ControllerId { get; }
        public int ControllerVersion { get; }
        public string ControllerHash { get; }
        public string Reason { get; }
        public string SourceOwner { get; }
        public IReadOnlyList<int> Features { get; }
        public IReadOnlyList<int> EvaluatedFeatures { get; }
        public IReadOnlyList<int> PersonalWeights { get; }
        public string DecisionTrace { get; }
        public string UtilityTrace { get; }
        public ulong EvaluatedLegalMask { get; }
        internal LearningDecisionRecord(NpcMind mind, ObservationFrame frame, ulong tick, Decision decision, ulong sequence, string sourceOwner)
        {
            NpcId = mind.Id; Role = mind.Controller.ArchetypeId; Tick = tick;
            EvaluatedTick = mind.DecisionState.EvaluatedTick; Sequence = sequence; Action = decision.Action;
            LegalMask = frame.LegalActions & mind.Controller.Archetype.AllowedActions;
            PresentFeatures = frame.PresentFeatures; ControllerId = mind.Controller.ControllerId;
            ControllerVersion = mind.Controller.Version; ControllerHash = mind.Controller.Hash;
            Reason = decision.Reason; SourceOwner = sourceOwner;
            Features = Array.AsReadOnly(Enumerable.Range(0, (int)Feature.Count).Select(i => frame[(Feature)i]).ToArray());
            var evaluated = mind.DecisionState.LastObservations;
            EvaluatedFeatures = Array.AsReadOnly(Enumerable.Range(0, (int)Feature.Count).Select(i => evaluated[(Feature)i]).ToArray());
            EvaluatedLegalMask = evaluated.LegalActions & mind.Controller.Archetype.AllowedActions;
            PersonalWeights = Array.AsReadOnly(Enumerable.Range(0, PersonalCognition.ActionCount * PersonalCognition.NodeCount)
                .Select(i => mind.Cognition.Weight((ForgeAction)(i / PersonalCognition.NodeCount), i % PersonalCognition.NodeCount)).ToArray());
            var shadow = UtilityEvaluator.Evaluate(mind.Controller, frame);
            UtilityIncludesAdmittedNetwork = mind.Controller.Network != null;
            UtilityAction = shadow.Action; UtilityTrace = shadow.CanonicalTrace; DecisionTrace = decision.CanonicalTrace;
        }
        internal void Write(StringBuilder text)
        {
            LearningEvidenceRecorder.Fields(text, "decision", NpcId, Role, ContractText.Number(Tick), ContractText.Number(EvaluatedTick),
                ContractText.Number(Sequence), ContractText.Number((long)Action), ContractText.Number((long)UtilityAction),
                ContractText.Number(LegalMask), ContractText.Number(PresentFeatures), ControllerId,
                ContractText.Number(ControllerVersion), ControllerHash, Reason, SourceOwner,
                string.Join(",", Features.Select(v => ContractText.Number(v))),
                ContractText.Number(EvaluatedLegalMask), string.Join(",", EvaluatedFeatures.Select(v => ContractText.Number(v))),
                string.Join(",", PersonalWeights.Select(v => ContractText.Number(v))), DecisionTrace, UtilityTrace,
                UtilityIncludesAdmittedNetwork ? "shadow-includes-admitted-network" : "shadow-utility-only");
        }
    }

    /// <summary>Physical, host-observed effect; utility alternatives never receive outcome labels.</summary>
    public sealed class LearningOutcomeRecord
    {
        public string NpcId { get; }
        public ulong DecisionTick { get; }
        public ulong ImpactTick { get; }
        public ulong Sequence { get; }
        public ForgeAction Action { get; }
        public int Effect { get; }
        public string EffectKind { get; }
        public int ResourceDelta { get; }
        public string TargetId { get; }
        public ulong? CanonicalEventId { get; }
        public string EventChecksum { get; }
        internal LearningOutcomeRecord(LearningDecisionRecord decision, ulong tick, int effect, string effectKind,
            int resourceDelta, KnownMemory cause, string targetId)
        {
            NpcId = decision.NpcId; DecisionTick = decision.Tick; Sequence = decision.Sequence;
            ImpactTick = tick; Action = decision.Action; Effect = effect; EffectKind = effectKind;
            ResourceDelta = resourceDelta; CanonicalEventId = cause?.Event.Id; EventChecksum = cause?.Checksum;
            TargetId = targetId;
        }
        internal void Write(StringBuilder text)
        {
            LearningEvidenceRecorder.Fields(text, "outcome", NpcId, ContractText.Number(DecisionTick),
                ContractText.Number(ImpactTick), ContractText.Number(Sequence), ContractText.Number((long)Action),
                ContractText.Number(Effect), EffectKind, ContractText.Number(ResourceDelta),
                CanonicalEventId.HasValue ? ContractText.Number(CanonicalEventId.Value) : "unknown", EventChecksum ?? "unknown", TargetId);
        }
    }

    public sealed class LearningEvidenceExport
    {
        public string CanonicalText { get; }
        public string Digest { get; }
        public string TraceDigest { get; }
        public int DecisionCount { get; }
        public int OutcomeCount { get; }
        internal LearningEvidenceExport(string text, string trace, int decisions, int outcomes)
        {
            CanonicalText = text; Digest = LearningEvidenceRecorder.Hash(text);
            TraceDigest = LearningEvidenceRecorder.Hash(trace); DecisionCount = decisions; OutcomeCount = outcomes;
        }
    }

    /// <summary>
    /// Bounded, opt-in, transient observer. Never serialized by the game and never consulted to choose an action.
    /// Capture failures invalidate export, not the authoritative step. Source/binary authenticity needs the external replay verifier.
    /// </summary>
    public sealed class LearningEvidenceRecorder
    {
        public const int MaximumDecisions = 65536;
        public const int MaximumOutcomes = MaximumDecisions * 2;
        private readonly List<LearningDecisionRecord> decisions = new List<LearningDecisionRecord>();
        private readonly List<LearningOutcomeRecord> outcomes = new List<LearningOutcomeRecord>();
        private readonly Dictionary<string, LearningDecisionRecord> byAction = new Dictionary<string, LearningDecisionRecord>(StringComparer.Ordinal);
        private readonly HashSet<string> settled = new HashSet<string>(StringComparer.Ordinal);
        public string SourceRevision { get; }
        public string Scenario { get; }
        public ulong Seed { get; }
        public string InputSha256 { get; }
        public string SplitDigest { get; }
        public string EvidenceKind { get; }
        public LearningPartition Partition { get; }
        public string Fault { get; private set; }
        public IReadOnlyList<LearningDecisionRecord> Decisions => decisions.AsReadOnly();
        public IReadOnlyList<LearningOutcomeRecord> Outcomes => outcomes.AsReadOnly();
        public LearningEvidenceRecorder(string sourceRevision, string scenario, ulong seed, string inputSha256, LearningSplitManifest manifest,
            bool syntheticFixture = false)
        {
            if (!Hex(sourceRevision, 40) || !Hex(inputSha256, 64) || manifest == null)
                throw new ArgumentException("Missing exact source/input/split provenance");
            SourceRevision = sourceRevision; Scenario = ContractText.Id(scenario); Seed = seed;
            InputSha256 = inputSha256; SplitDigest = manifest.Digest; Partition = manifest.Resolve(scenario, seed);
            EvidenceKind = syntheticFixture ? "SYNTHETIC_FIXTURE" : "HOST_OBSERVED_REPLAY";
        }
        private static bool Hex(string value, int length) => value != null && value.Length == length &&
            value.All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f');
        public static string Hash(string text) => ContractText.Hash(text ?? throw new ArgumentNullException(nameof(text)));
        private static string Key(string npc, ulong tick) => npc + "/" + ContractText.Number(tick);
        private void Fail(string reason) { if (Fault == null) Fault = reason; }
        public void CaptureDecision(NpcMind mind, ObservationFrame frame, ulong tick, Decision decision, string sourceOwner)
        {
            if (Fault != null) return;
            try
            {
                if (mind == null || frame == null || decision == null ||
                    sourceOwner != "ArenaSimulation.StepForgeNpc" && sourceOwner != "ArenaSimulation.StepCompanion" && sourceOwner != "ArenaSimulation.ForgeCreatureMayAttack" ||
                    mind.DecisionState.LastTick != tick || mind.DecisionState.LastDecision != decision ||
                    !ReferenceEquals(frame, mind.DecisionState.ActiveObservation) || mind.DecisionState.Action != decision.Action ||
                    mind.DecisionState.LastObservations == null || mind.DecisionState.EvaluatedTick > tick ||
                    !ActionSet.Contains(frame.LegalActions & mind.Controller.Archetype.AllowedActions, decision.Action))
                { Fail("invalid-decision-origin"); return; }
                if (decisions.Count >= MaximumDecisions) { Fail("decision-quota"); return; }
                string key = Key(mind.Id, tick);
                if (byAction.ContainsKey(key)) { Fail("ambiguous-action-origin"); return; }
                var record = new LearningDecisionRecord(mind, frame, tick, decision, (ulong)decisions.Count + 1, sourceOwner);
                decisions.Add(record); byAction.Add(key, record);
            }
            catch (Exception) { Fail("capture-failed"); }
        }
        /// <summary>Call at an actual host effect boundary. Damage requires its actual target; self effects default to the acting NPC.</summary>
        public bool CaptureOutcome(NpcMind mind, ForgeAction executed, ulong impactTick, int effect, string effectKind,
            int resourceDelta = 0, KnownMemory cause = null, string targetId = null)
            => CaptureEffect(mind, executed, mind?.DecisionState.LastTick ?? 0, impactTick, effect, effectKind, resourceDelta, cause, false, targetId);

        /// <summary>The saved commitment tick is explicit: a later same-action decision cannot receive old credit.</summary>
        public bool CaptureCommittedOutcome(NpcMind mind, ForgeAction executed, ulong decisionTick, ulong impactTick,
            int effect, string effectKind, string targetId = null)
            => CaptureEffect(mind, executed, decisionTick, impactTick, effect, effectKind, 0, null, true, targetId);

        private bool CaptureEffect(NpcMind mind, ForgeAction executed, ulong decisionTick, ulong impactTick, int effect,
            string effectKind, int resourceDelta, KnownMemory cause, bool committed, string targetId)
        {
            if (Fault != null || effect == 0) return false;
            try
            {
                if (mind == null || !byAction.TryGetValue(Key(mind.Id, decisionTick), out var decision))
                { Fail("missing-original-action"); return false; }
                if (executed != decision.Action || mind.DecisionState.Action != executed ||
                    mind.DecisionState.LastTick != decisionTick ||
                    (committed ? impactTick <= decisionTick : impactTick != decisionTick) || mind.Controller.Hash != decision.ControllerHash ||
                    !ActionSet.Contains(decision.LegalMask, executed) || string.IsNullOrEmpty(effectKind)) return false;
                // These host effect boundaries do not emit a causal memory event. Even a true, own
                // acquisition does not prove that it caused this action. Never turn correlation into a label.
                if (cause != null) return false;
                if (effectKind == "damage" && string.IsNullOrEmpty(targetId))
                { Fail("missing-effect-target"); return false; }
                targetId = ContractText.Id(targetId ?? mind.Id);
                string effectKey = Key(targetId, decision.Sequence);
                if (settled.Contains(effectKey)) return false;
                if (outcomes.Count >= MaximumOutcomes) { Fail("outcome-quota"); return false; }
                var outcome = new LearningOutcomeRecord(decision, impactTick, effect, ContractText.Id(effectKind), resourceDelta, cause, targetId);
                outcomes.Add(outcome); settled.Add(effectKey); return true;
            }
            catch (Exception) { Fail("outcome-capture-failed"); return false; }
        }
        public LearningEvidenceExport Export(ulong worldHash, string saveSha256)
        {
            if (Fault != null || decisions.Count == 0 || !Hex(saveSha256, 64))
                throw new InvalidOperationException("Learning export lacks valid provenance: " + (Fault ?? "empty-or-invalid-save"));
            var trace = new StringBuilder();
            var sorted = decisions.OrderBy(d => d.NpcId, StringComparer.Ordinal).ThenBy(d => d.Tick).ThenBy(d => d.Sequence).ToArray();
            foreach (var row in sorted) row.Write(trace);
            var text = new StringBuilder();
            Fields(text, "ashen.learning-evidence.v1", SourceRevision, "BUILD_DECLARED", Scenario, ContractText.Number(Seed),
                InputSha256, SplitDigest, Partition.ToString(), worldHash.ToString("X16", CultureInfo.InvariantCulture), saveSha256,
                "unexecuted-alternatives=unknown", "canonical-event=only-if-proven", "scope=" + EvidenceKind);
            text.Append(trace);
            foreach (var row in outcomes.OrderBy(o => o.NpcId, StringComparer.Ordinal).ThenBy(o => o.DecisionTick)
                .ThenBy(o => o.Sequence).ThenBy(o => o.TargetId, StringComparer.Ordinal)) row.Write(text);
            return new LearningEvidenceExport(text.ToString(), trace.ToString(), decisions.Count, outcomes.Count);
        }
        internal static void Fields(StringBuilder text, params string[] fields)
        {
            foreach (string field in fields) text.Append(field.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(field);
            text.Append('\n');
        }
    }
}
