using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Diagnostics;
using AshenCrypt.MemoryForge;

/// <summary>
/// Offline-only: generate and independently reverify an immutable *inactive* controller research candidate.
/// Replays actual Core scenarios (no fixture training), groups frozen before fitting, no counterfactual labels.
/// No registry mutation, game Save, wall-clock simulation, API, package or entitlement dependency.
/// </summary>
internal static class OfflineNeuralTrainer
{
    private const int MaximumReceiptBytes = 64 * 1024 * 1024;
    private const int MaximumExportBytes = 1024 * 1024;
    private const string Schema = "ashen.offline-controller-candidate.v1";
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

    private sealed class Group
    {
        internal string Scenario;
        internal ulong Seed;
        internal string Partition;
        internal string DatasetHash;
        internal string InputHash;
        internal string ReplayHash;
        internal string BinaryHash;
        internal string SplitDigest;
        internal int DecisionCount;
        internal int OutcomeCount;
        internal int ObservedRecoveryCount;
        internal List<OfflineNeuralMath.RecoverySample> Samples = new List<OfflineNeuralMath.RecoverySample>();
        internal List<ObservationFrame> Frames = new List<ObservationFrame>();
    }

    private sealed class DecisionSource
    {
        internal string Npc, Role, ControllerId, ControllerHash, SourceOwner;
        internal ulong Tick, Sequence, Legal;
        internal int[] Features;
    }

    private static void Require(bool good, string description)
    { if (!good) throw new InvalidDataException("Invalid offline learning provenance: " + description); }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Hash(string text) => Hash(Utf8.GetBytes(text));
    private static long Number(string s) => long.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
    private static ulong Unsigned(string s) => ulong.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture);
    private static string[] Names<TEnum>() where TEnum : struct, Enum => Enum.GetNames<TEnum>();

    /// <summary>Length-prefixed C# UTF16-char canonical fields; newline may legally occur inside a field.</summary>
    private static IEnumerable<string[]> Rows(string canonical)
    {
        Require(canonical != null && canonical.Length > 0 && canonical.Length <= MaximumReceiptBytes, "bounded canonical evidence");
        int offset = 0;
        while (offset < canonical.Length)
        {
            var fields = new List<string>(24);
            while (offset < canonical.Length && canonical[offset] != '\n')
            {
                int beginning = offset;
                while (offset < canonical.Length && canonical[offset] >= '0' && canonical[offset] <= '9') offset++;
                Require(beginning < offset && offset < canonical.Length && canonical[offset] == ':' &&
                    (offset - beginning == 1 || canonical[beginning] != '0'), "canonical field length prefix");
                string lengthText = canonical.Substring(beginning, offset - beginning);
                Require(int.TryParse(lengthText, NumberStyles.None, CultureInfo.InvariantCulture, out int length) &&
                    length >= 0 && length <= MaximumReceiptBytes, "bounded length");
                offset++; // colon
                Require(length <= canonical.Length - offset, "truncated field");
                fields.Add(canonical.Substring(offset, length));
                offset += length;
                Require(fields.Count <= 32, "maximum field count");
            }
            Require(offset < canonical.Length && canonical[offset] == '\n' && fields.Count > 0, "record newline and content");
            offset++;
            yield return fields.ToArray();
        }
    }

    private static string Key(string npc, ulong tick, ulong sequence, int action)
        => npc + "/" + tick.ToString(CultureInfo.InvariantCulture) + "/" + sequence.ToString(CultureInfo.InvariantCulture) + "/" + action.ToString(CultureInfo.InvariantCulture);

    private static Group ActualGroup(string sourceRevision, string scenario, ulong seed, string expectedPartition)
    {
        // Observe itself replays the *same actual commands* with the passive observer off and on and
        // checks world hash, authority trace, player Save, persistence and declared physical effects.
        byte[] receiptBytes = LearningReplay.Observe(sourceRevision, scenario, seed);
        Require(receiptBytes.Length > 0 && receiptBytes.Length <= MaximumReceiptBytes, "bounded actual replay");
        using var doc = JsonDocument.Parse(receiptBytes);
        JsonElement r = doc.RootElement;
        Require(r.GetProperty("schema").GetString() == "ashen.learning-replay.v1" &&
            r.GetProperty("sourceRevision").GetString() == sourceRevision &&
            r.GetProperty("sourceBinding").GetString() == "BUILD_DECLARED" &&
            r.GetProperty("scope").GetString() == "MANAGED_CORE_REPLAY" &&
            r.GetProperty("scenario").GetString() == scenario && r.GetProperty("seed").GetUInt64() == seed &&
            r.GetProperty("partition").GetString() == expectedPartition &&
            r.GetProperty("tickMilliseconds").GetInt32() == 100 &&
            r.GetProperty("syntheticFixtures").GetString() == "EXCLUDED" &&
            r.GetProperty("success").GetBoolean() &&
            r.GetProperty("exporterOnOffUnchanged").GetBoolean() &&
            r.GetProperty("coldReloadSameBytes").GetBoolean() &&
            r.GetProperty("exportUnchanged").GetBoolean(), "replay reality and original split");
        var dataset = r.GetProperty("dataset");
        string canonical = dataset.GetProperty("canonical").GetString();
        string datasetHash = dataset.GetProperty("sha256").GetString();
        Require(dataset.GetProperty("schema").GetString() == "ashen.learning-evidence.v1" &&
            Hash(canonical) == datasetHash, "actual canonical data SHA256");
        string splitDigest = r.GetProperty("splitDigest").GetString();
        Require(splitDigest != null && splitDigest.Length == 64 && Hash(r.GetProperty("splitCanonical").GetString()) == splitDigest,
            "frozen group manifest SHA256");
        var g = new Group {Scenario = scenario, Seed = seed, Partition = expectedPartition, DatasetHash = datasetHash,
            ReplayHash = Hash(receiptBytes), InputHash = r.GetProperty("inputSha256").GetString(), SplitDigest = splitDigest,
            BinaryHash = r.GetProperty("binarySha256").GetString(), DecisionCount = r.GetProperty("decisions").GetInt32(),
            OutcomeCount = r.GetProperty("outcomes").GetInt32()};
        var decisions = new Dictionary<string, DecisionSource>(StringComparer.Ordinal);
        var outcomes = new List<string[]>();
        int countedDecisions = 0, countedOutcomes = 0, countedHeaders = 0;
        foreach (var row in Rows(canonical))
        {
            if (row[0] == "ashen.learning-evidence.v1")
            {
                countedHeaders++;
                Require(countedHeaders == 1 && row.Length == 13 && row[1] == sourceRevision && row[3] == scenario &&
                    Unsigned(row[4]) == seed && row[5] == g.InputHash && row[6] == splitDigest &&
                    row[7] == expectedPartition && row[12] == "scope=HOST_OBSERVED_REPLAY", "dataset header authority");
            }
            else if (row[0] == "decision")
            {
                countedDecisions++;
                Require(row.Length == 22 && row[21] == "shadow-utility-only", "decision record schema and default controller");
                int action = checked((int)Number(row[6]));
                ulong legal = Unsigned(row[8]);
                Require(action >= 0 && action < 10 && ActionSet.Contains(legal, (ForgeAction)action), "physical decision legal mask");
                if (action != (int)ForgeAction.Rest || row[2] != "traveler" || row[1] != "ilyan") continue;
                Require(row[10] == "ashen.traveler" && Number(row[11]) == 1 &&
                    row[12] == ForgeDefaults.ReviewedHash("traveler") &&
                    row[14] == "ArenaSimulation.StepForgeNpc", "versioned original traveler source");
                string[] features = row[15].Split(',');
                Require(features.Length == (int)Feature.Count, "exact canonical 14-feature order");
                int[] inputs = features.Select(s => checked((int)Number(s))).ToArray();
                Require(inputs.All(x => x >= 0 && x <= FixedPoint.Scale), "integer-only input range");
                var d = new DecisionSource {Npc = row[1], Role = row[2], Tick = Unsigned(row[3]), Sequence = Unsigned(row[5]),
                    Legal = legal, Features = inputs, ControllerId = row[10], ControllerHash = row[12], SourceOwner = row[14]};
                Require(decisions.TryAdd(Key(d.Npc, d.Tick, d.Sequence, action), d), "unique observed origin");
            }
            else if (row[0] == "outcome")
            {
                countedOutcomes++;
                Require(row.Length == 12, "effect shape");
                outcomes.Add(row);
            }
            else throw new InvalidDataException("Unknown physical learning record type.");
        }
        Require(countedHeaders == 1 && countedDecisions == g.DecisionCount && countedOutcomes == g.OutcomeCount &&
            countedDecisions >= countedOutcomes && countedDecisions <= 65536 && countedOutcomes <= 131072,
            "declared actual decision/outcome totals");
        var settled = new HashSet<string>(StringComparer.Ordinal);
        foreach (string[] o in outcomes)
        {
            if (o[5] != ((int)ForgeAction.Rest).ToString(CultureInfo.InvariantCulture) || o[7] != "recovery" || o[1] != "ilyan") continue;
            ulong tick = Unsigned(o[2]), sequence = Unsigned(o[4]), impact = Unsigned(o[3]);
            string key = Key(o[1], tick, sequence, (int)ForgeAction.Rest);
            Require(decisions.TryGetValue(key, out var decision) && impact >= decision.Tick && o[11] == decision.Npc &&
                o[9] == "unknown" && o[10] == "unknown" && Number(o[8]) == 0 &&
                settled.Add(key + "/" + o[11]), "real self-recovery settled once at matching decision");
            int effect = checked((int)Number(o[6]));
            g.Samples.Add(new OfflineNeuralMath.RecoverySample(decision.Features[(int)Feature.Fatigue],
                decision.Features[(int)Feature.Injury], effect));
            g.Frames.Add(new ObservationFrame(decision.Legal,
                Enumerable.Range(0, (int)Feature.Count).Select(i => new Observation((Feature)i, decision.Features[i]))));
        }
        g.ObservedRecoveryCount = g.Samples.Count;
        Require(g.ObservedRecoveryCount > 0, "nonempty physical Rest labels in every frozen group");
        return g;
    }

    private static object ScoreDto(OfflineNeuralMath.Metrics m) => new {
        m.Count, m.NativeAbsoluteError, m.CalibratedAbsoluteError, m.NeuralAbsoluteError,
        unit = "abs_error_sum_at_Q10000_per_observed_rest_only", notPolicySuccess = true
    };

    private static readonly string[] ExpectedFeatures = { "Hunger", "Fatigue", "Injury", "Danger", "Food", "Trust", "Fear",
        "Gratitude", "Hostility", "Quest", "TravelCost", "ResourceCost", "AllyDistance", "TargetInjury" };
    private static readonly string[] ExpectedActions = { "Wait", "Travel", "Rest", "SeekFood", "Eat", "Flee", "Attack", "Follow", "Observe", "Treat" };

    internal static byte[] Train(string revision)
    {
        Require(revision != null && revision.Length == 40 && revision.All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f'),
            "full 40-character source revision");
        Require((int)Feature.Count == 14 && Enum.GetNames<ForgeAction>().Take(10).SequenceEqual(ExpectedActions) &&
            Enum.GetNames<Feature>().Take(14).SequenceEqual(ExpectedFeatures), "canonical features and action order");
        var train = ActualGroup(revision, "village-hunger", 9902, "Train");
        var validation = ActualGroup(revision, "hunter-follow-wait", 9903, "Validation");
        var holdout = ActualGroup(revision, "village-hunger", 9904, "Holdout");
        Require(train.SplitDigest == validation.SplitDigest && train.SplitDigest == holdout.SplitDigest &&
            train.BinaryHash == validation.BinaryHash && train.BinaryHash == holdout.BinaryHash &&
            train.InputHash != validation.InputHash && train.InputHash != holdout.InputHash &&
            validation.InputHash != holdout.InputHash, "frozen split, executable and independent input identities");
        var fitted = OfflineNeuralMath.Fit(train.Samples); // only frozen training subset influences parameters
        var trainScore = OfflineNeuralMath.Score(train.Samples, fitted.Network, fitted.CalibratedConstant);
        var validationScore = OfflineNeuralMath.Score(validation.Samples, fitted.Network, fitted.CalibratedConstant);
        var holdoutScore = OfflineNeuralMath.Score(holdout.Samples, fitted.Network, fitted.CalibratedConstant);
        var baseline = ForgeDefaults.CreateRegistry().BindNew("traveler");
        var candidate = OfflineNeuralMath.Candidate(baseline, fitted.Network);
        var admissionCases = new[] {
            new RegressionCase(new ObservationFrame(0, Array.Empty<Observation>()), ForgeAction.None),
            new RegressionCase(new ObservationFrame(ActionSet.Of(ForgeAction.Wait), Array.Empty<Observation>()), ForgeAction.Wait),
            new RegressionCase(new ObservationFrame(ActionSet.Of(ForgeAction.Wait), new[] {new Observation(Feature.Fatigue, 10000)}), ForgeAction.Wait),
            new RegressionCase(new ObservationFrame(ActionSet.Of(ForgeAction.Rest), new[] {new Observation(Feature.Fatigue, 10000)}), ForgeAction.Rest),
            new RegressionCase(new ObservationFrame(ActionSet.Of(ForgeAction.Travel), new[] {new Observation(Feature.Fatigue, 10000)}), ForgeAction.Travel),
            new RegressionCase(new ObservationFrame(ActionSet.Of(ForgeAction.Rest, ForgeAction.Travel), new[] {new Observation(Feature.Fatigue, 10000)}), ForgeAction.Rest)
        };
        var admission = ControllerAdmission.Run(candidate, "offline173.traveler.hard-mask-v1", admissionCases);
        Require(admission.Failed == 0 && admission.Passed == admissionCases.Length, "actual native hard-mask admission cases");
        string datasetDigest = Hash(string.Join("\n", new[] {train.DatasetHash, validation.DatasetHash, holdout.DatasetHash}));
        string trainerDigest = Hash(OfflineNeuralMath.TrainerVersion + "\ndataset=" + datasetDigest + "\nsplit=" + train.SplitDigest);
        bool overfit = validationScore.NeuralAbsoluteError > Math.Min(validationScore.NativeAbsoluteError, validationScore.CalibratedAbsoluteError) ||
            holdoutScore.NeuralAbsoluteError > Math.Min(holdoutScore.NativeAbsoluteError, holdoutScore.CalibratedAbsoluteError);
        // This is an observational *recovery-magnitude fit*, not a counterfactual policy reward.
        // Even a better MAE on the holdout cannot demonstrate superior NPC decisions.
        var result = new {
            schema = Schema, scope = "OFFLINE_ONLY_NO_RUNTIME_ADMISSION", sourceRevision = revision,
            sourceBinding = "BUILD_DECLARED", binarySha256 = train.BinaryHash,
            training = new {version = OfflineNeuralMath.TrainerVersion, trainerDigest, algorithm = "fixed-integer-grid-no-floats-or-rng",
                normalization = "existing-14-feature-Q10000-no-statistical-scaling", target = "only-real-traveler-rest-recovery-physical-effect*1000",
                objective = "sum_absolute_error_on_observed-action-only; no-unexecuted-action-labels",
                checkedArithmetic = true, quantization = "weights-and-biases-integers,-40000..40000,ties-away",
                rngSeed = "NONE_deterministic_grid", datasetDigest, splitDigest = train.SplitDigest},
            groupEvidence = new[] {train, validation, holdout}.Select(g => new {g.Scenario, g.Seed, g.Partition,
                g.InputHash, g.DatasetHash, g.ReplayHash, g.BinaryHash, g.DecisionCount, g.OutcomeCount, g.ObservedRecoveryCount}).ToArray(),
            candidate = new {controllerId = candidate.ControllerId, candidate.Version, candidate.Hash, candidate.ArchetypeId,
                artifactCanonical = candidate.Canonical, networkHash = fitted.Network.Hash, networkCanonical = fitted.Network.Canonical,
                featureOrder = ExpectedFeatures, actionOrder = ExpectedActions, hiddenUnits = fitted.Network.HiddenCount,
                input = Enumerable.Range(0, OfflineNeuralMath.ModelHidden * (int)Feature.Count).Select(i =>
                    fitted.Network.InputWeight(i / (int)Feature.Count, (Feature)(i % (int)Feature.Count))).ToArray(),
                hiddenBias = Enumerable.Range(0, OfflineNeuralMath.ModelHidden).Select(fitted.Network.HiddenBias).ToArray(),
                output = Enumerable.Range(0, 10 * OfflineNeuralMath.ModelHidden).Select(i =>
                    fitted.Network.OutputWeight((ForgeAction)(i / OfflineNeuralMath.ModelHidden), i % OfflineNeuralMath.ModelHidden)).ToArray(),
                outputBias = Enumerable.Range(0, 10).Select(i => fitted.Network.OutputBias((ForgeAction)i)).ToArray(),
                fitted.FatigueWeight, fitted.InjuryWeight, fitted.RestBias, fitted.CalibratedConstant,
                admissionTraceHash = admission.EvidenceHash, admissionCases = admission.Passed, admissionFailures = admission.Failed,
                registeredAsActiveSpawnController = false, autoPromote = false},
            heldout = new {training = ScoreDto(trainScore), validation = ScoreDto(validationScore), holdout = ScoreDto(holdoutScore),
                overfitRelativeToBestSimpleBaseline = overfit, insufficientCounterfactualEvidence = true,
                promotion = "REJECTED_NO_CAUSAL_POLICY_SUPERIORITY", historicalGuardExperiment = "SEPARATE_1722_FINITE_CASES_NOT_NEURAL_PROOF"},
            privacy = "local-roles-no-personal-telemetry", noedify = "NOT_IMPORTED_LICENSE_AND_UNITY6_PROBE_UNVERIFIED",
            authority = "UNMODIFIED_100_MS_EXISTING_UTILITY_AND_PERSONAL_COGNITION_ONLY"
        };
        return Utf8.GetBytes(JsonSerializer.Serialize(result) + "\n");
    }

    private static object MeasureInference(ControllerArtifact artifact, IReadOnlyList<ObservationFrame> frames)
    {
        Require(frames != null && frames.Count > 0, "real observed replay frames required");
        const int repeats = 10000;
        long checksum = 0;
        for (int i = 0; i < 250; i++) checksum += (int)UtilityEvaluator.Evaluate(artifact, frames[i % frames.Count]).Action;
        long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
        long started = Stopwatch.GetTimestamp();
        for (int i = 0; i < repeats; i++) checksum += (int)UtilityEvaluator.Evaluate(artifact, frames[i % frames.Count]).Action;
        long elapsed = Stopwatch.GetTimestamp() - started;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
        return new {iterations = repeats, elapsedStopwatchTicks = elapsed, frequencyHz = Stopwatch.Frequency,
            nanosecondsPerEvaluation = (double)elapsed * 1000000000.0 / Stopwatch.Frequency / repeats,
            managedBytesPerEvaluation = (double)allocated / repeats, checksum};
    }

    internal static object Measure(string revision)
    {
        // Volatile runtime metrics are deliberately excluded from the canonical candidate export.
        var group = ActualGroup(revision, "village-hunger", 9902, "Train");
        var fit = OfflineNeuralMath.Fit(group.Samples);
        var baseline = ForgeDefaults.CreateRegistry().BindNew("traveler");
        var model = OfflineNeuralMath.Candidate(baseline, fit.Network);
        var calibrated = new ControllerArtifact(baseline.Archetype, baseline.ControllerId, baseline.Version + 1,
            baseline.Rules.Select(r => new UtilityRule(r.Action, r.Order,
                checked(r.BasePriority + (r.Action == ForgeAction.Rest ? fit.CalibratedConstant : 0)),
                Enumerable.Range(0, (int)Feature.Count).Select(i => r.Weight((Feature)i)).ToArray())),
            baseline.DecisionInterval, baseline.MinimumDuration, baseline.Hysteresis,
            baseline.RuntimeVersion, baseline.MemoryVersion);
        return new {schema = "ashen.offline-controller-measurement.v1", scope = "MANAGED_OFFLINE_DIAGNOSTIC_NOT_UNITY_OR_DEVICE",
            sourceRevision = revision, inputSha256 = group.InputHash, datasetSha256 = group.DatasetHash,
            scenario = group.Scenario, seed = group.Seed, group.Partition, group.ObservedRecoveryCount,
            modelHash = model.Hash, nativeUtility = MeasureInference(baseline, group.Frames),
            calibratedUtility = MeasureInference(calibrated, group.Frames), quantizedNetwork = MeasureInference(model, group.Frames),
            runtime = RuntimeInformation.FrameworkDescription, os = RuntimeInformation.OSDescription,
            cpuArchitecture = RuntimeInformation.ProcessArchitecture.ToString(), logicalProcessors = Environment.ProcessorCount,
            measurementTimeUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            caveats = "Single-process managed warmup=250, 10000 loops per candidate in fixed order; GC/JIT/cache differences; not physical device/runtime or total-RSS; same recorded feature values but absent observations reconstructed as zeros, no personal cognition or continuity"};
    }

    internal static object Verify(string revision, string path, string expectedSha256)
    {
        Require(expectedSha256 != null && expectedSha256.Length == 64 && expectedSha256.All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f'),
            "independently pinned expected SHA256");
        using var stream = File.OpenRead(path);
        Require(stream.Length > 0 && stream.Length <= MaximumExportBytes, "bounded candidate artifact receipt");
        var bytes = new byte[checked((int)stream.Length + 1)];
        int count = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream:false);
        Require(count == stream.Length, "candidate file mutated during read");
        var supplied = bytes.AsSpan(0, count).ToArray();
        Require(Hash(supplied) == expectedSha256, "trusted candidate SHA256 mismatch");
        // Fresh real replay + deterministic offline fit, not just self-consistent rehashed metadata.
        byte[] expected = Train(revision);
        Require(supplied.AsSpan().SequenceEqual(expected), "candidate mismatches source-pinned independent trainer and replay");
        return new {schema = "ashen.offline-controller-readback.v1", scope = "OFFLINE_ONLY",
            revision, expectedSha256, independentlyReplayed = true, integerModelExact = true,
            runtimeAdmitted = false};
    }
}
