using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

/// <summary>
/// External harness for the real Core and the Memory Forge (issue #6). Wall-clock time is taken only here, around the
/// simulation, never inside its 100-ms tick. Results are managed-host measurements, not Android frame times.
/// </summary>
internal static class Program
{
    // Owner decision 2026-12-01: the rotation experiment uses a 13% p95 decision-path gate.
    private const double ShadowGateThreshold = 0.13;

    private sealed record Timing(string name, int operations, double meanMicroseconds, double p50BatchMeanMicroseconds,
        double p95BatchMeanMicroseconds, double p99BatchMeanMicroseconds, double maxBatchMeanMicroseconds,
        double allocatedBytesPerOperation);
    private sealed record TickTiming(string name, int batches, int ticks, double meanMicroseconds, double p50Microseconds,
        double p95Microseconds, double p99Microseconds, double maxMicroseconds, double allocatedBytesPerTick);

    private static Timing Measure(string name, int batches, int operations, Action action, Action reset = null)
    {
        // Warm up for at least 50 calls and 250 ms, so tiered JIT has promoted the hot paths before measuring.
        long warm = Stopwatch.GetTimestamp();
        for (int i = 0; i < 50 || Stopwatch.GetTimestamp() - warm < Stopwatch.Frequency / 4; i++) action();
        reset?.Invoke();
        var samples = new double[batches]; long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int batch = 0; batch < batches; batch++)
        {
            long start = Stopwatch.GetTimestamp(); for (int i = 0; i < operations; i++) action();
            samples[batch] = (Stopwatch.GetTimestamp() - start) * 1000000d / Stopwatch.Frequency / operations;
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated; Array.Sort(samples);
        return new Timing(name, batches * operations, samples.Average(), Percentile(samples, .50), Percentile(samples, .95),
            Percentile(samples, .99), samples[samples.Length - 1], (double)bytes / (batches * operations));
    }

    private static double Percentile(double[] sorted, double q) => sorted[Math.Min(sorted.Length - 1, (int)Math.Floor(q * sorted.Length))];

    /// <summary>The host's 1/5/15-minute load average (Linux), so timings taken on a shared machine can be judged.</summary>
    private static string HostLoad() => System.IO.File.Exists("/proc/loadavg") ? System.IO.File.ReadAllText("/proc/loadavg").Trim() : "unavailable";

    private static object Memory()
    {
        using var process = Process.GetCurrentProcess();
        return new { managedHeapBytes = GC.GetTotalMemory(false), workingSetBytes = process.WorkingSet64, peakWorkingSetBytes = process.PeakWorkingSet64 };
    }

    private static void Near(ArenaSimulation world, int npcId)
    {
        var npc = world.Npcs.Single(n => n.Id == npcId);
        npc.Xmm = world.PlayerXmm + 1000; npc.Zmm = world.PlayerZmm; npc.InteractionCooldownTicks = 0;
    }

    /// <summary>
    /// The supported world: the three village NPCs with the causal camp decision (two donations, the second one the
    /// cause), a real meeting in which Mara tells Ilyan, and 10,000 ticks of 100 ms. Per-tick timings give p50/p95.
    /// </summary>
    private static object CausalVillage(ulong seed, int ticks, string graphRevision = null)
    {
        var p = CharacterProgression.CreateEntryProfile(); p.EnterVillage(); p.Social.EnableForge();
        var world = new ArenaSimulation(seed, p, BigInteger.One, LootCatalog.Version1);
        if (!world.CompleteArrivalScene()) throw new Exception("arrival scene not pending");
        for (int i = 0; i < 2; i++) { Near(world, SocialLedger.MaraNpcId); if (!world.DonateCampRation().Accepted) throw new Exception("donation refused"); }
        if (!p.CampDecisionMade) throw new Exception("camp decision missing");
        var mara = world.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId); var ilyan = world.Npcs.Single(n => n.Id == 0);
        var perTick = new double[ticks];
        using var process = Process.GetCurrentProcess();
        TimeSpan cpuStart = process.TotalProcessorTime; long allocated = GC.GetAllocatedBytesForCurrentThread(); long wallStart = Stopwatch.GetTimestamp();
        for (int tick = 0; tick < ticks; tick++)
        {
            if (tick < 300) { ilyan.Xmm = mara.Xmm + 850; ilyan.Zmm = mara.Zmm; }
            long start = Stopwatch.GetTimestamp(); world.Step();
            perTick[tick] = (Stopwatch.GetTimestamp() - start) * 1000000d / Stopwatch.Frequency;
        }
        long wall = Stopwatch.GetTimestamp() - wallStart; long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        process.Refresh(); TimeSpan cpu = process.TotalProcessorTime - cpuStart;
        var sorted = (double[])perTick.Clone(); Array.Sort(sorted);
        int slowest = Array.IndexOf(perTick, sorted[sorted.Length - 1]);
        var archive = p.Social.Forge.Archive; string save = p.SaveString(); string token = archive.Save();
        // Save and reload: the reloaded profile must write the same bytes and carry the same archive checksum.
        bool reloaded = CharacterProgression.TryLoad(save, out var loaded);
        string reloadedToken = reloaded ? loaded.Social.Forge.Archive.Save() : "";
        object inspection = null;
        if (graphRevision != null)
        {
            var graph = CausalKnowledgeGraph.Build(archive, graphRevision);
            var report = archive.Acquisitions.First(k => k.Knower == "ilyan" && k.Origin == KnowledgeOrigin.Reported);
            string source = "knowledge:" + report.SourceSequence;
            string recipient = "npc:" + report.Knower;
            if (graph.Why(source, recipient).Count == 0)
                throw new InvalidOperationException("Real camp encounter did not yield a graph path.");
            ulong previousHash = world.ComputeWorldHash();
            inspection = new {
                graph.SourceRevision, graph.Digest, nodes = graph.Nodes.Count, edges = graph.Edges.Count,
                build = Measure("causal-village-graph-build", 30, 5, () => CausalKnowledgeGraph.Build(archive, graphRevision)),
                why = Measure("causal-village-graph-why", 30, 50, () => graph.Why(source, recipient)),
                chronicle = Measure("causal-village-visible-chronicle", 30, 50, () => LivingChronicle.VisibleToPlayer(p))
            };
            if (previousHash != world.ComputeWorldHash() || save != p.SaveString())
                throw new InvalidOperationException("Inspection mutated the measured village.");
        }
        return new
        {
            name = "causal-village-3-npcs", seed, ticks, simulatedSeconds = ticks / 10.0, villageNpcs = world.Npcs.Count,
            cpuMilliseconds = cpu.TotalMilliseconds, wallMilliseconds = wall * 1000d / Stopwatch.Frequency,
            tickMicroseconds = new { p50 = Percentile(sorted, .50), p95 = Percentile(sorted, .95), p99 = Percentile(sorted, .99), max = sorted[sorted.Length - 1], maxAtTick = slowest, mean = sorted.Average() },
            allocatedBytes = bytes, allocatedBytesPerTick = (double)bytes / ticks,
            events = archive.Events.Count, acquisitions = archive.Acquisitions.Count,
            reportedAcquisitions = archive.Acquisitions.Count(k => k.Origin == KnowledgeOrigin.Reported),
            saveBytes = System.Text.Encoding.UTF8.GetByteCount(save), archiveTokenBytes = System.Text.Encoding.UTF8.GetByteCount(token),
            worldHash = world.ComputeWorldHash().ToString("X16"), archiveChecksum = token.Substring(token.LastIndexOf('.') + 1),
            saveReload = new { loads = reloaded, sameSaveBytes = reloaded && loaded.SaveString() == save, sameArchiveToken = reloadedToken == token },
            memory = Memory(), inspection
        };
    }

    /// <summary>
    /// The Forge evaluator over N archive minds: one decision for every mind per sweep, plus recall for every mind.
    /// Every mind knows the same number of its own memories, so the sweeps differ only in N.
    /// These are evaluator measurements; the actual game world holds three village NPCs, not N.
    /// </summary>
    private static object Minds(int count, NpcArchetypeControllerRegistry registry, int sweeps)
    {
        const int MemoriesPerMind = 16;
        var archive = new MemoryArchive();
        string[] archetypes = { "traveler", "guard" };
        for (int i = 0; i < count; i++) archive.Spawn("mind." + i.ToString("D4"), archetypes[i % archetypes.Length], registry);
        for (int i = 0; i < count * MemoriesPerMind; i++)
        {
            string mind = "mind." + (i % count).ToString("D4");
            var e = archive.Append(MemoryKind.Help, "player", mind, (ulong)i, 5000, false, "provisions", new RelationshipChange(trust: 1, gratitude: 1));
            archive.Learn(mind, e.Id, KnowledgeOrigin.Self, mind, (ulong)i);
        }
        var minds = archive.Minds.ToArray();
        var frames = minds.Select(m => new ObservationFrame(m.Controller.Archetype.AllowedActions,
            new[] { new Observation(Feature.Danger, 10000), new Observation(Feature.Hostility, 5000) })).ToArray();
        ulong now = (ulong)(count * MemoriesPerMind);
        Action sweep = () => { for (int i = 0; i < minds.Length; i++) { UtilityEvaluator.Evaluate(minds[i].Controller, frames[i]); minds[i].Relevant(now); } };
        var timing = Measure("forge-evaluator-" + count + "-minds-sweep", sweeps, 1, sweep);
        long saveStart = Stopwatch.GetTimestamp(); string token = archive.Save(); double saveMs = (Stopwatch.GetTimestamp() - saveStart) * 1000d / Stopwatch.Frequency;
        long loadStart = Stopwatch.GetTimestamp(); bool loads = MemoryArchive.TryLoad(token, registry, out var restored); double loadMs = (Stopwatch.GetTimestamp() - loadStart) * 1000d / Stopwatch.Frequency;
        return new { name = "forge-evaluator-" + count + "-minds", minds = count, memoriesPerMind = MemoriesPerMind, events = archive.Events.Count, acquisitions = archive.Acquisitions.Count,
            note = "evaluator and recall over archive minds; not world NPCs", sweep = timing, perMindMicroseconds = timing.meanMicroseconds / count,
            archiveTokenBytes = System.Text.Encoding.UTF8.GetByteCount(token), saveMilliseconds = saveMs, loadMilliseconds = loadMs,
            reloadSameToken = loads && restored.Save() == token, memory = Memory() };
    }

    private static QuantizedNetwork ShadowNetwork()
    {
        int[] input = new int[2 * (int)Feature.Count];
        input[(int)Feature.Danger] = 10000;
        input[(int)Feature.Count + (int)Feature.Hostility] = 10000;
        int[] hiddenBias = new int[2];
        int[] output = new int[10 * 2];
        int[] outputBias = new int[10];
        outputBias[(int)ForgeAction.Wait] = 10000;
        return new QuantizedNetwork(2, input, hiddenBias, output, outputBias);
    }

    private static (ControllerArtifact baseline, ShadowCandidate candidate) ShadowCandidateFor(string role)
    {
        var registry = ForgeDefaults.CreateRegistry();
        var baseline = registry.BindNew(role);
        var candidate = new ControllerArtifact(baseline.Archetype, baseline.ControllerId + ".shadow.benchmark",
            baseline.Version + 1, baseline.Rules, baseline.DecisionInterval, baseline.MinimumDuration,
            baseline.Hysteresis, baseline.RuntimeVersion, baseline.MemoryVersion, ShadowNetwork());
        var admission = ControllerAdmission.Run(candidate, "shadow-benchmark-safety-v1", new[]
        {
            new RegressionCase(new ObservationFrame(ActionSet.Of(ForgeAction.Wait), Array.Empty<Observation>()), ForgeAction.Wait),
            new RegressionCase(new ObservationFrame(0, Array.Empty<Observation>()), ForgeAction.None)
        });
        if (!ShadowCandidate.TryCreate(baseline, candidate, candidate.Hash, admission, out var shadow, out var error))
            throw new InvalidOperationException("Benchmark shadow candidate rejected: " + error);
        return (baseline, shadow);
    }

    /// <summary>Synthetic archive minds, explicitly not world NPCs: same frame and controller per role, scaled 1..100.</summary>
    private static object ShadowMinds(int count, string role, int batches = 30)
    {
        var registry = ForgeDefaults.CreateRegistry();
        var built = ShadowCandidateFor(role);
        var baseArchive = new MemoryArchive(); var shadowArchive = new MemoryArchive(); var recorderArchive = new MemoryArchive();
        for (int i = 0; i < count; i++)
        {
            string suffix = role + "." + i.ToString("D4");
            baseArchive.Spawn("base." + suffix, role, registry);
            shadowArchive.Spawn("shadow." + suffix, role, registry);
            recorderArchive.Spawn("rec." + suffix, role, registry);
        }
        var baseMinds = baseArchive.Minds.ToArray(); var shadowMinds = shadowArchive.Minds.ToArray(); var recorderMinds = recorderArchive.Minds.ToArray();
        var frame = new ObservationFrame(built.baseline.Archetype.AllowedActions, new[]
        {
            new Observation(Feature.Danger, 0), new Observation(Feature.Hostility, 0), new Observation(Feature.AllyDistance, 0)
        });
        ulong tick = 0;
        Action baseSweep = () => { foreach (var mind in baseMinds) { tick++; UtilityEvaluator.Decide(mind.Controller, frame, mind.DecisionState, tick, true, mind.Cognition); } };
        Action shadowSweep = () => { foreach (var mind in shadowMinds) { tick++; var decision = UtilityEvaluator.Decide(mind.Controller, frame, mind.DecisionState, tick, true, mind.Cognition); ShadowEvaluation.Evaluate(built.candidate, mind, frame, decision, tick); } };
        ShadowEvaluationRecorder NewRecorder() => new ShadowEvaluationRecorder(new string('a', 40), "synthetic-shadow-benchmark-" + role, 1,
            ShadowEvaluationRecorder.Hash("synthetic-shadow-benchmark-input"), new[] { built.candidate }, syntheticFixture: true);
        var recorder = NewRecorder();
        string owner = role == "companion" ? "ArenaSimulation.StepCompanion" : "ArenaSimulation.StepForgeNpc";
        Action recorderSweep = () => { foreach (var mind in recorderMinds) { tick++; var decision = UtilityEvaluator.Decide(mind.Controller, frame, mind.DecisionState, tick, true, mind.Cognition); recorder.Capture(mind, frame, tick, decision, owner); } };
        var baselineTiming = Measure("shadow-baseline-" + role + "-" + count, batches, 1, baseSweep);
        var shadowTiming = Measure("shadow-evaluate-" + role + "-" + count, batches, 1, shadowSweep);
        var recorderTiming = Measure("shadow-recorder-" + role + "-" + count, batches, 1, recorderSweep, () => recorder = NewRecorder());
        return new
        {
            name = "shadow-evaluator-" + role + "-" + count + "-minds", role, minds = count, synthetic = true,
            note = "synthetic archive minds; not world NPCs; one sweep = one decision per mind",
            repetitions = batches, baseline = baselineTiming, shadow = shadowTiming, recorder = recorderTiming,
            shadowOverBaselineP50 = baselineTiming.p50BatchMeanMicroseconds > 0 ? shadowTiming.p50BatchMeanMicroseconds / baselineTiming.p50BatchMeanMicroseconds - 1 : 0,
            shadowOverBaselineP95 = baselineTiming.p95BatchMeanMicroseconds > 0 ? shadowTiming.p95BatchMeanMicroseconds / baselineTiming.p95BatchMeanMicroseconds - 1 : 0,
            recorderOverBaselineP95 = baselineTiming.p95BatchMeanMicroseconds > 0 ? recorderTiming.p95BatchMeanMicroseconds / baselineTiming.p95BatchMeanMicroseconds - 1 : 0,
            baselineHash = built.baseline.Hash, candidateHash = built.candidate.Artifact.Hash,
            evaluations = recorder.EvaluatedCount, recorderFault = recorder.Fault ?? "none", memory = Memory()
        };
    }

    /// <summary>All minds keep deciding every sweep; only a deterministic round-robin subset is shadow-evaluated.
    /// The selection is based on the sweep counter, never on wall-clock time or random state.</summary>
    private static object ShadowRotation(int count, int sample, string role, int batches = 30)
    {
        if (count <= 0 || sample <= 0 || sample > count) throw new ArgumentOutOfRangeException(nameof(sample));
        var registry = ForgeDefaults.CreateRegistry();
        var built = ShadowCandidateFor(role);
        var baseArchive = new MemoryArchive(); var shadowArchive = new MemoryArchive(); var recorderArchive = new MemoryArchive();
        for (int i = 0; i < count; i++)
        {
            string suffix = role + "." + i.ToString("D4");
            baseArchive.Spawn("base." + suffix, role, registry);
            shadowArchive.Spawn("shadow." + suffix, role, registry);
            recorderArchive.Spawn("rec." + suffix, role, registry);
        }
        var baseMinds = baseArchive.Minds.ToArray(); var shadowMinds = shadowArchive.Minds.ToArray(); var recorderMinds = recorderArchive.Minds.ToArray();
        var frame = new ObservationFrame(built.baseline.Archetype.AllowedActions, new[]
        {
            new Observation(Feature.Danger, 0), new Observation(Feature.Hostility, 0), new Observation(Feature.AllyDistance, 0)
        });
        ulong tick = 0;
        int shadowSweepIndex = 0, recorderSweepIndex = 0;
        var selected = new bool[count];
        Action baseSweep = () => { foreach (var mind in baseMinds) { tick++; UtilityEvaluator.Decide(mind.Controller, frame, mind.DecisionState, tick, true, mind.Cognition); } };
        Action shadowSweep = () =>
        {
            Array.Clear(selected, 0, selected.Length);
            for (int k = 0; k < sample; k++) selected[(shadowSweepIndex * sample + k) % count] = true;
            for (int i = 0; i < shadowMinds.Length; i++)
            {
                var mind = shadowMinds[i]; tick++;
                var decision = UtilityEvaluator.Decide(mind.Controller, frame, mind.DecisionState, tick, true, mind.Cognition);
                if (selected[i]) ShadowEvaluation.Evaluate(built.candidate, mind, frame, decision, tick);
            }
            shadowSweepIndex++;
        };
        ShadowEvaluationRecorder NewRecorder() => new ShadowEvaluationRecorder(new string('a', 40), "synthetic-shadow-rotation-benchmark-" + role, 1,
            ShadowEvaluationRecorder.Hash("synthetic-shadow-rotation-benchmark-input"), new[] { built.candidate }, syntheticFixture: true);
        var recorder = NewRecorder();
        string owner = role == "companion" ? "ArenaSimulation.StepCompanion" : "ArenaSimulation.StepForgeNpc";
        Action recorderSweep = () =>
        {
            Array.Clear(selected, 0, selected.Length);
            for (int k = 0; k < sample; k++) selected[(recorderSweepIndex * sample + k) % count] = true;
            for (int i = 0; i < recorderMinds.Length; i++)
            {
                var mind = recorderMinds[i]; tick++;
                var decision = UtilityEvaluator.Decide(mind.Controller, frame, mind.DecisionState, tick, true, mind.Cognition);
                if (selected[i]) recorder.Capture(mind, frame, tick, decision, owner);
            }
            recorderSweepIndex++;
        };
        var baselineTiming = Measure("shadow-rotation-baseline-" + role + "-" + count, batches, 1, baseSweep);
        var shadowTiming = Measure("shadow-rotation-" + sample + "-of-" + count + "-" + role, batches, 1, shadowSweep, () => shadowSweepIndex = 0);
        var recorderTiming = Measure("shadow-rotation-recorder-" + sample + "-of-" + count + "-" + role, batches, 1, recorderSweep,
            () => { recorder = NewRecorder(); recorderSweepIndex = 0; });
        return new
        {
            name = "shadow-rotation-" + sample + "-of-" + count + "-" + role + "-minds", role, minds = count,
            sampledMinds = sample, sampling = "deterministic-round-robin-sweep-counter", synthetic = true,
            note = "all minds decide every sweep; only the selected subset is shadow-evaluated",
            repetitions = batches, baseline = baselineTiming, shadow = shadowTiming, recorder = recorderTiming,
            shadowOverBaselineP50 = baselineTiming.p50BatchMeanMicroseconds > 0 ? shadowTiming.p50BatchMeanMicroseconds / baselineTiming.p50BatchMeanMicroseconds - 1 : 0,
            shadowOverBaselineP95 = baselineTiming.p95BatchMeanMicroseconds > 0 ? shadowTiming.p95BatchMeanMicroseconds / baselineTiming.p95BatchMeanMicroseconds - 1 : 0,
            recorderOverBaselineP95 = baselineTiming.p95BatchMeanMicroseconds > 0 ? recorderTiming.p95BatchMeanMicroseconds / baselineTiming.p95BatchMeanMicroseconds - 1 : 0,
            gateThreshold = ShadowGateThreshold,
            shadowGatePassed = baselineTiming.p95BatchMeanMicroseconds > 0 &&
                shadowTiming.p95BatchMeanMicroseconds / baselineTiming.p95BatchMeanMicroseconds - 1 <= ShadowGateThreshold,
            recorderGatePassed = baselineTiming.p95BatchMeanMicroseconds > 0 &&
                recorderTiming.p95BatchMeanMicroseconds / baselineTiming.p95BatchMeanMicroseconds - 1 <= ShadowGateThreshold &&
                recorder.Fault == null && recorder.EvaluatedCount == batches * sample,
            gatePassed = baselineTiming.p95BatchMeanMicroseconds > 0 &&
                shadowTiming.p95BatchMeanMicroseconds / baselineTiming.p95BatchMeanMicroseconds - 1 <= ShadowGateThreshold &&
                recorderTiming.p95BatchMeanMicroseconds / baselineTiming.p95BatchMeanMicroseconds - 1 <= ShadowGateThreshold &&
                recorder.Fault == null && recorder.EvaluatedCount == batches * sample,
            expectedEvaluations = batches * sample, evaluations = recorder.EvaluatedCount,
            recorderFault = recorder.Fault ?? "none", baselineHash = built.baseline.Hash, candidateHash = built.candidate.Artifact.Hash,
            memory = Memory()
        };
    }

    private static ArenaSimulation ShadowVillageWorld(bool shadow)
    {
        var profile = CharacterProgression.CreateEntryProfile(); profile.EnterVillage(); profile.Social.EnableForge();
        var world = new ArenaSimulation(71, profile, BigInteger.One, LootCatalog.Version1);
        if (!world.CompleteArrivalScene()) throw new InvalidOperationException("Shadow benchmark arrival failed");
        var mara = world.Npcs.Single(n => n.Id == 1);
        mara.Memory.Hunger = 960; mara.Xmm = ArenaSimulation.CampXmm; mara.Zmm = ArenaSimulation.CampZmm;
        if (shadow)
        {
            var candidates = world.Npcs.Select(n => n.Mind.Controller).GroupBy(c => c.ArchetypeId, StringComparer.Ordinal)
                .Select(g => ShadowCandidateFor(g.Key).candidate).ToArray();
            world.ShadowEvaluation = new ShadowEvaluationRecorder(new string('a', 40), "synthetic-shadow-village", 71,
                ShadowEvaluationRecorder.Hash("synthetic-shadow-village-input"), candidates, syntheticFixture: true);
        }
        return world;
    }

    private static TickTiming MeasureTicks(string name, int batches, int ticks, Action step)
    {
        for (int warm = 0; warm < 300; warm++) step();
        var samples = new double[batches * ticks];
        long allocated = GC.GetAllocatedBytesForCurrentThread(); int index = 0;
        for (int batch = 0; batch < batches; batch++)
            for (int tick = 0; tick < ticks; tick++)
            {
                long start = Stopwatch.GetTimestamp(); step();
                samples[index++] = (Stopwatch.GetTimestamp() - start) * 1000000d / Stopwatch.Frequency;
            }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Array.Sort(samples);
        return new TickTiming(name, batches, ticks, samples.Average(), Percentile(samples, .50), Percentile(samples, .95),
            Percentile(samples, .99), samples[samples.Length - 1], (double)bytes / samples.Length);
    }

    private static object ShadowVillageTicks(int batches = 30, int ticks = 100)
    {
        var on = ShadowVillageWorld(true); var full = ShadowVillageWorld(true); full.ShadowRotation = ShadowEvaluationRotation.EveryTick;
        var off = ShadowVillageWorld(false);
        var onTiming = MeasureTicks("shadow-village-on-3-npcs", batches, ticks, on.Step);
        var fullTiming = MeasureTicks("shadow-village-full-3-npcs", batches, ticks, full.Step);
        var offTiming = MeasureTicks("shadow-village-off-3-npcs", batches, ticks, off.Step);
        string onSave = on.Progression.SaveString(); string offSave = off.Progression.SaveString();
        var export = on.ShadowEvaluation.Export(ShadowEvaluationRecorder.Hash(onSave));
        return new
        {
            name = "shadow-village-3-npcs", batches, ticks, actualWorldNpcs = on.Npcs.Count,
            on = onTiming, off = offTiming,
            sampling = "3-of-100-default", full = fullTiming,
            overheadP50 = offTiming.p50Microseconds > 0 ? onTiming.p50Microseconds / offTiming.p50Microseconds - 1 : 0,
            overheadP95 = offTiming.p95Microseconds > 0 ? onTiming.p95Microseconds / offTiming.p95Microseconds - 1 : 0,
            fullOverheadP95 = offTiming.p95Microseconds > 0 ? fullTiming.p95Microseconds / offTiming.p95Microseconds - 1 : 0,
            identicalWorldHash = on.ComputeWorldHash() == off.ComputeWorldHash(), identicalSave = onSave == offSave,
            identicalFullWorldHash = on.ComputeWorldHash() == full.ComputeWorldHash(),
            evaluations = on.ShadowEvaluation.EvaluatedCount, fullEvaluations = full.ShadowEvaluation.EvaluatedCount,
            evaluationRatio = full.ShadowEvaluation.EvaluatedCount > 0
                ? (double)on.ShadowEvaluation.EvaluatedCount / full.ShadowEvaluation.EvaluatedCount : 0,
            candidateDifferences = export.CandidateDifferences,
            shadowFault = on.ShadowEvaluation.Fault ?? "none", memory = Memory()
        };
    }

    private static void Main(string[] args)
    {
        var results = new List<object>(); var registry = ForgeDefaults.CreateRegistry();
        if (args.Contains("--manifest")) { foreach (var c in registry.Versions) Console.WriteLine(c.ArchetypeId + " " + c.Hash); return; }
        string sha = Array.IndexOf(args, "--sha") is int at && at >= 0 && at + 1 < args.Length ? args[at + 1] : "unknown";
        if (args.Contains("--shadow-rotation"))
        {
            string loadBeforeRotation = HostLoad();
            var scenarios = new List<object>();
            // Discard one full scenario so tiered JIT and the first GC phase do not contaminate the measured p95.
            ShadowRotation(100, 3, "guard", batches: 10);
            foreach (var role in new[] { "guard", "companion" })
                foreach (var sample in new[] { 3, 4 }) scenarios.Add(ShadowRotation(100, sample, role, batches: 1000));
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                sourceSha = sha, runtime = RuntimeInformation.FrameworkDescription, os = RuntimeInformation.OSDescription,
                architecture = RuntimeInformation.ProcessArchitecture.ToString(), processorCount = Environment.ProcessorCount,
                hostLoadAverage = new { before = loadBeforeRotation, after = HostLoad() },
                measurement = "Managed .NET host measurements from an external harness; batch-mean/percentile values, not Unity or Android evidence",
                sampling = "Deterministic round-robin over the sweep counter; all 100 minds decide every sweep, only 3 or 4 selected minds are shadow-evaluated",
                syntheticScaling = true, scenarios
            }, new JsonSerializerOptions { WriteIndented = true }));
            return;
        }
        if (args.Contains("--shadow-evaluation"))
        {
            string loadBeforeShadow = HostLoad();
            var scenarios = new List<object>();
            foreach (var role in new[] { "guard", "companion" })
                foreach (var count in new[] { 1, 10, 50, 100 }) scenarios.Add(ShadowMinds(count, role));
            var village = ShadowVillageTicks();
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                sourceSha = sha, runtime = RuntimeInformation.FrameworkDescription, os = RuntimeInformation.OSDescription,
                architecture = RuntimeInformation.ProcessArchitecture.ToString(), processorCount = Environment.ProcessorCount,
                hostLoadAverage = new { before = loadBeforeShadow, after = HostLoad() },
                measurement = "Managed .NET host measurements from an external harness; batch-mean/percentile and per-tick values, not Unity or Android evidence",
                syntheticScaling = true, scenarios, village
            }, new JsonSerializerOptions { WriteIndented = true }));
            return;
        }
        if (args.Contains("--causal-inspection"))
        {
            Console.WriteLine(JsonSerializer.Serialize(CausalVillage(6107, 10000, sha),
                new JsonSerializerOptions { WriteIndented = true }));
            return;
        }
        var guard = registry.BindNew("guard");
        var frame = new ObservationFrame(guard.Archetype.AllowedActions, new[] { new Observation(Feature.Danger, 10000), new Observation(Feature.Hostility, 10000) });
        results.Add(Measure("utility-guard-without-formatting", 40, 100, () => UtilityEvaluator.Evaluate(guard, frame)));
        results.Add(Measure("utility-guard-with-decision-trace", 40, 100, () => { var trace = UtilityEvaluator.Evaluate(guard, frame).CanonicalTrace; if (trace.Length == 0) throw new Exception("Missing trace"); }));
        var archive = new MemoryArchive(); archive.Spawn("ilyan", "traveler", registry);
        for (int i = 0; i < 1000; i++) { var e = archive.Append(MemoryKind.Help, "player", "ilyan", (ulong)i, 5000, false, "provisions", new RelationshipChange(trust: 1, gratitude: 1)); archive.Learn("ilyan", e.Id, KnowledgeOrigin.Self, "ilyan", (ulong)i); }
        results.Add(Measure("memory-recall-64-from-1000-events", 40, 50, () => archive.Get("ilyan").Relevant(2000)));
        results.Add(Measure("archive-save-1000-events", 20, 5, () => archive.Save()));
        string saved = archive.Save(); results.Add(Measure("archive-load-1000-events", 20, 5, () => { if (!MemoryArchive.TryLoad(saved, registry, out _)) throw new Exception("Benchmark restore failed"); }));
        var p = CharacterProgression.CreateEntryProfile(); p.EnterVillage(); p.Social.EnableForge(); var world = new ArenaSimulation(71, p, BigInteger.One, LootCatalog.Version1);
        results.Add(Measure("actual-core-village-tick-3-npcs", 40, 100, world.Step));
        results.Add(Measure("actual-core-village-save", 30, 10, () => p.SaveString()));
        string loadBefore = HostLoad();
        var causal = CausalVillage(6107, 10000);
        var minds = new[] { 10, 100, 1000 }.Select(n => Minds(n, ForgeDefaults.CreateRegistry(), n >= 1000 ? 20 : 40)).ToArray();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            sourceSha = sha, runtime = RuntimeInformation.FrameworkDescription, os = RuntimeInformation.OSDescription,
            architecture = RuntimeInformation.ProcessArchitecture.ToString(), processorCount = Environment.ProcessorCount,
            hostLoadAverage = new { before = loadBefore, after = HostLoad() },
            archiveEvents = archive.Events.Count, archiveTokenBytes = System.Text.Encoding.UTF8.GetByteCount(saved), actualVillageNpcs = world.Npcs.Count,
            measurement = "Managed host measurements from an external harness; batch-mean and per-tick percentiles, not device frame-time evidence",
            results, causalVillage = causal, forgeEvaluator = minds
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
