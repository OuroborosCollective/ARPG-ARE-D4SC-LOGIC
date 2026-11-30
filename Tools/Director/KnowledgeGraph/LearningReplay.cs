using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

/// <summary>
/// External replay driver. It operates public player commands and observes the existing simulation;
/// it never edits NPC state, injects enemies, chooses an NPC policy or writes a game save owner.
/// </summary>
internal static class LearningReplay
{
    private const int HungerTicks = 5000;
    private const int HoldoutHungerTicks = 13000;
    private const int ReceiptLimit = 64 * 1024 * 1024;
    private const string ReplayProtocol = "ashen.learning-replay-protocol.v2";
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    // Frozen groups include all NPCs and all adjacent episodes of each scenario/seed.
    private static readonly LearningSplitManifest Split = new LearningSplitManifest(new[] {
        new LearningSplitGroup("village-hunger", 9902, LearningPartition.Train),
        new LearningSplitGroup("hunter-follow-wait", 9903, LearningPartition.Validation),
        new LearningSplitGroup("village-hunger", 9904, LearningPartition.Holdout)
    });

    private static string Number(ulong value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Hash(string value) => Hash(Utf8.GetBytes(value));
    private static string BinaryHash => Hash(File.ReadAllBytes(typeof(LearningReplay).Assembly.Location));
    private static string InputVariant(string scenario, ulong seed) => scenario == "village-hunger"
        ? seed == 9904 ? "ilyan-ration-help-then-natural-hunger.v1" : "idle-natural-hunger.v1"
        : "hunter-rescue-follow-wait.v1";
    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidDataException(message); }

    private sealed record Command(string Operation, int A = 0, int B = 0)
    {
        public string Canonical => Operation + ":" + A.ToString(CultureInfo.InvariantCulture) + ":" + B.ToString(CultureInfo.InvariantCulture) + "\n";
    }

    private sealed class Runner
    {
        public ArenaSimulation World { get; private set; }
        public readonly List<Command> Inputs = new List<Command>();
        public readonly StringBuilder Trace = new StringBuilder();
        public readonly LearningEvidenceRecorder Recorder;
        public readonly ulong Seed;
        public int Steps, PlayerDamage, HunterDamage, CompanionDamage, BearDamage, CampDebits, ProvisionsDebits, FocusDebits;
        public int Reloads, DelayedReloads, Recruits, Waits, RationsShared;
        public long StepTimestampTicks, StepAllocatedBytes;
        public readonly string StartSave;
        public readonly ulong StartWorldHash;

        public Runner(ulong seed, LearningEvidenceRecorder recorder = null)
        {
            Seed = seed; Recorder = recorder;
            // Same standard authored village entry as the existing CampReplay, not an NPC fixture.
            var progress = CharacterProgression.CreateEntryProfile();
            Require(progress.EnterVillage(), "Standard village entry failed.");
            progress.Social.EnableForge();
            World = new ArenaSimulation(seed, progress, BigInteger.One, LootCatalog.Version1);
            World.LearningEvidence = recorder;
            StartWorldHash = World.ComputeWorldHash(); StartSave = progress.SaveString();
        }

        public void Input(string operation, int a = 0, int b = 0) => Apply(new Command(operation, a, b));
        public void Apply(Command command)
        {
            var before = World.Progression;
            int hp = World.PlayerHealth, hunter = before.Road.HunterHealth, companion = before.Companion.Health;
            int bear = before.Road.Bear.Health, camp = before.Social.CampProvisions, focus = World.Resource;
            BigInteger provisions = before.Social.Provisions;
            switch (command.Operation)
            {
                case "arrival": Require(World.CompleteArrivalScene(), "Arrival scene was not admitted."); break;
                case "move": World.SetMoveInput(command.A, command.B); break;
                case "step":
                    long allocated = GC.GetAllocatedBytesForCurrentThread(), started = Stopwatch.GetTimestamp();
                    World.Step();
                    StepTimestampTicks += Stopwatch.GetTimestamp() - started;
                    StepAllocatedBytes += GC.GetAllocatedBytesForCurrentThread() - allocated;
                    Steps++;
                    break;
                case "story": Require(World.ActOnHunger((HungerAction)command.A).Accepted, "Story input was not admitted."); break;
                case "help": Require(World.InteractNpc(command.A, NpcAction.Help).Accepted, "Existing NPC ration help rejected."); RationsShared++; break;
                case "skill": World.ActivateSkill(command.A); break;
                case "passage":
                    var next = World.TryTraversePassage();
                    Require(next != null, "The existing passage contract rejected the input.");
                    World = next; World.LearningEvidence = Recorder;
                    break;
                case "reload":
                    string saved = World.Progression.SaveString();
                    Require(CharacterProgression.TryLoad(saved, out var loaded) && loaded.SaveString() == saved,
                        "Production save failed exact cold-load readback.");
                    bool delayed = World.Progression.Road.Bear.BossWindupTicks > 0;
                    World = new ArenaSimulation(Seed, loaded, BigInteger.One, LootCatalog.Version1);
                    World.LearningEvidence = Recorder; // external sidecar survives; never serialized in the game save
                    Reloads++; if (delayed) DelayedReloads++;
                    break;
                case "recruit": Require(World.RecruitHunter().Accepted, "Existing hunter recruitment rejected."); Recruits++; break;
                case "wait": Require(World.DismissCompanion().Accepted, "Existing safe-place wait rejected."); Waits++; break;
                default: throw new InvalidDataException("Unknown learning replay input.");
            }
            var after = World.Progression;
            PlayerDamage += Math.Max(0, hp - World.PlayerHealth);
            HunterDamage += Math.Max(0, hunter - after.Road.HunterHealth);
            CompanionDamage += Math.Max(0, companion - after.Companion.Health);
            BearDamage += Math.Max(0, bear - after.Road.Bear.Health);
            CampDebits += Math.Max(0, camp - after.Social.CampProvisions);
            ProvisionsDebits += (int)BigInteger.Max(0, provisions - after.Social.Provisions);
            FocusDebits += Math.Max(0, focus - World.Resource);
            Inputs.Add(command);
            Trace.Append(Inputs.Count.ToString(CultureInfo.InvariantCulture)).Append(':')
                .Append(Number(after.Social.Forge.ProcessedTicks)).Append(':').Append(Number(World.CurrentTick)).Append(':')
                .Append(World.ComputeWorldHash().ToString("X16", CultureInfo.InvariantCulture)).Append('\n');
        }

        public object PhysicalMetrics() => new {
            ticks = Steps, damageUnit = "actual-health-points-lost",
            playerDamage = PlayerDamage, roadHunterDamage = HunterDamage, companionDamage = CompanionDamage,
            bearDamage = BearDamage, campRationsDebited = CampDebits, playerProvisionsDebited = ProvisionsDebits,
            rationsSharedWithNpc = RationsShared,
            focusDebited = FocusDebits, resourceUnit = "actual-debit-without-netting-recovery",
            playerHealth = World.PlayerHealth, campRations = World.Progression.Social.CampProvisions,
            playerProvisions = World.Progression.Social.Provisions.ToString(CultureInfo.InvariantCulture),
            reloads = Reloads, delayedReloads = DelayedReloads, recruits = Recruits, waits = Waits
        };
        public object Performance(string mode) => new {
            mode, scope = "ArenaSimulation.Step-only", steps = Steps,
            elapsedStopwatchTicks = StepTimestampTicks, stopwatchFrequency = Stopwatch.Frequency,
            elapsedMilliseconds = (double)StepTimestampTicks * 1000 / Stopwatch.Frequency,
            allocatedBytes = StepAllocatedBytes, allocationScope = "current-managed-thread"
        };
    }

    private static void Move(Runner run, long x, long z, int limit = 300)
    {
        for (int tick = 0; tick < limit; tick++)
        {
            long dx = x - run.World.PlayerXmm, dz = z - run.World.PlayerZmm;
            if (Math.Abs(dx) < 600 && Math.Abs(dz) < 600) { run.Input("move"); return; }
            run.Input("move", Math.Abs(dx) < 500 ? 0 : Math.Sign(dx) * 10000,
                Math.Abs(dz) < 500 ? 0 : Math.Sign(dz) * 10000);
            run.Input("step");
        }
        throw new InvalidDataException("Player route failed to reach its existing world target.");
    }

    private static Runner Plan(string scenario, ulong seed)
    {
        Require((scenario == "village-hunger" && (seed == 9902 || seed == 9904)) ||
            (scenario == "hunter-follow-wait" && seed == 9903), "Scenario/seed absent from the frozen replay protocol.");
        var run = new Runner(seed);
        run.Input("arrival");
        if (scenario == "village-hunger")
        {
            if (seed == 9904)
            {
                // One real existing ration-help transaction changes Ilyan's needs and local relationship.
                Move(run, 0, -6250);
                for (int i = 0; i < 120; i++)
                {
                    var ilyan = run.World.Npcs.Single(n => n.Id == 0);
                    long dx = ilyan.Xmm - run.World.PlayerXmm, dz = ilyan.Zmm - run.World.PlayerZmm;
                    if (dx * dx + dz * dz <= 1800L * 1800) break;
                    run.Input("move", Math.Abs(dx) < 500 ? 0 : Math.Sign(dx) * 10000,
                        Math.Abs(dz) < 500 ? 0 : Math.Sign(dz) * 10000);
                    run.Input("step");
                }
                run.Input("move"); run.Input("help", 0);
                Require(run.RationsShared == 1 && run.ProvisionsDebits == 1,
                    "Holdout did not complete one real Ilyan ration-help transaction.");
                // Leave the conversation normally so proximity-only Observe does not mask his actual recovery/needs.
                Move(run, 0, -6250); Move(run, 0, -23000);
            }
            // The normal +1/20 tick rule must make food necessary again after help's existing hunger reduction.
            while (run.Steps < (seed == 9904 ? HoldoutHungerTicks : HungerTicks)) run.Input("step");
            Require(run.CampDebits > 0 && !run.World.GameOver, "No real hunger/ration effect within the frozen budget.");
            return run;
        }

        // Reach Ilyan through the existing central lane and ask about the missing food in person.
        Move(run, 0, -6250);
        for (int i = 0; i < 120; i++)
        {
            var ilyan = run.World.Npcs.Single(n => n.Id == 0);
            long dx = ilyan.Xmm - run.World.PlayerXmm, dz = ilyan.Zmm - run.World.PlayerZmm;
            if (dx * dx + dz * dz <= 1800L * 1800) break;
            run.Input("move", Math.Abs(dx) < 500 ? 0 : Math.Sign(dx) * 10000,
                Math.Abs(dz) < 500 ? 0 : Math.Sign(dz) * 10000);
            run.Input("step");
        }
        run.Input("move"); run.Input("story", (int)HungerAction.HearIlyan);
        Move(run, 0, run.World.PlayerZmm); Move(run, 0, 23000); run.Input("passage");
        Require(run.World.Progression.EntryAct == 3, "Actual village exit did not enter the road.");
        Move(run, 0, 3000);
        bool resumedStrike = false;
        for (int i = 0; i < 700 && !run.World.GameOver && !run.World.Progression.Road.Bear.IsDead; i++)
        {
            var road = run.World.Progression.Road; var bear = road.Bear;
            if (!resumedStrike && bear.BossWindupTicks > 0 && road.StrikePlayer)
            {
                // Accept one announced hit after a real save/load. All later strikes use the existing dodge route.
                run.Input("move"); int delay = bear.BossWindupTicks; run.Input("reload");
                for (int t = 0; t < delay; t++) run.Input("step");
                resumedStrike = true;
            }
            road = run.World.Progression.Road; bear = road.Bear;
            if (bear.BossWindupTicks > 0 && road.StrikePlayer)
                run.Input("move", run.World.PlayerXmm >= road.StrikeX ? 10000 : -10000, 0);
            else
            {
                long dx = bear.Xmm - run.World.PlayerXmm, dz = bear.Zmm - run.World.PlayerZmm;
                run.Input("move", dx * dx + dz * dz > 2700L * 2700 ? Math.Sign(dx) * 10000 : 0,
                    dx * dx + dz * dz > 2700L * 2700 ? Math.Sign(dz) * 10000 : 0);
            }
            run.Input("skill", 0); run.Input("skill", 1); run.Input("skill", 3);
            if (run.World.PlayerHealth < 1000) run.Input("skill", 2);
            run.Input("step");
        }
        Require(!run.World.GameOver && run.World.Progression.Road.Rescued && resumedStrike,
            "Natural road rescue or the preserved delayed strike was not completed.");
        Move(run, (int)HunterEncounter.HunterX, (int)HunterEncounter.HunterZ); run.Input("recruit");
        Move(run, 0, 13000); Move(run, 0, 9000); run.Input("wait");
        long waitX = run.World.Progression.Companion.Xmm, waitZ = run.World.Progression.Companion.Zmm;
        for (int i = 0; i < 40; i++) run.Input("step");
        Require(run.World.Progression.Companion.Status == CompanionStatus.Waiting &&
            run.World.Progression.Companion.Xmm == waitX && run.World.Progression.Companion.Zmm == waitZ,
            "Existing waiting companion moved during the declared wait episode.");
        run.Input("reload"); run.Input("recruit"); Move(run, 0, 12000);
        Require(run.World.Progression.Companion.Status == CompanionStatus.Following && run.Recruits == 2 && run.Waits == 1,
            "Companion follow/wait/resume sequence failed.");
        return run;
    }

    private static (byte[] receipt, Runner disabled, Runner enabled) Execute(string revision, string scenario, ulong seed)
    {
        // First run obtains actual ordered player inputs. The recorded run then consumes those exact inputs open-loop.
        var disabled = Plan(scenario, seed);
        string inputs = "ashen.learning-input.v1\ninitial=standard-village-entry;forge=existing-defaults;tick-ms=100\nscenario=" +
            scenario + "\nseed=" + Number(seed) + "\n" + string.Concat(disabled.Inputs.Select(c => c.Canonical));
        string inputHash = Hash(inputs);
        var recorder = new LearningEvidenceRecorder(revision, scenario, seed, inputHash, Split);
        var enabled = new Runner(seed, recorder);
        Require(disabled.StartSave == enabled.StartSave && disabled.StartWorldHash == enabled.StartWorldHash,
            "Recorder changed the initial authoritative state.");
        foreach (var command in disabled.Inputs) enabled.Apply(command);
        string save = enabled.World.Progression.SaveString();
        ulong worldHash = enabled.World.ComputeWorldHash();
        string trace = enabled.Trace.ToString();
        Require(save == disabled.World.Progression.SaveString() && worldHash == disabled.World.ComputeWorldHash() &&
            trace == disabled.Trace.ToString() && JsonSerializer.Serialize(enabled.PhysicalMetrics()) == JsonSerializer.Serialize(disabled.PhysicalMetrics()),
            "Recorder on/off changed the actual authoritative trace, effects, world or save bytes.");
        Require(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save,
            "Final game save failed exact cold-load readback.");
        var dataset = recorder.Export(worldHash, Hash(save));
        Require(enabled.World.ComputeWorldHash() == worldHash && enabled.World.Progression.SaveString() == save,
            "Dataset export changed the actual simulation/save.");
        int toggles = 0, evaluations = 0;
        foreach (var group in recorder.Decisions.GroupBy(d => d.NpcId, StringComparer.Ordinal))
        {
            LearningDecisionRecord previous = null;
            foreach (var record in group.OrderBy(d => d.Tick).ThenBy(d => d.Sequence))
            {
                if (previous != null && previous.Action != record.Action) toggles++;
                if (previous == null || previous.EvaluatedTick != record.EvaluatedTick) evaluations++;
                previous = record;
            }
        }
        if (scenario == "village-hunger")
            Require(recorder.Outcomes.Any(o => o.Action == ForgeAction.Eat && o.ResourceDelta < 0 && o.Effect > 0),
                "Real ration consumption lacks a captured legal Eat outcome.");
        if (scenario == "village-hunger" && seed == 9904)
            Require(recorder.Outcomes.Any(o => o.NpcId == "ilyan" && o.Action == ForgeAction.Eat && o.ResourceDelta < 0 && o.Effect > 0) &&
                recorder.Decisions.Any(d => d.NpcId == "ilyan" && d.Features[(int)Feature.Trust] > 0 &&
                d.Features[(int)Feature.Gratitude] > 0 && ActionSet.Contains(d.LegalMask, ForgeAction.Observe)),
                "Holdout ration help did not produce actual local social observations and later natural food consumption.");
        var delayed = recorder.Outcomes.Where(o => o.ImpactTick > o.DecisionTick).ToArray();
        if (scenario == "hunter-follow-wait")
            Require(delayed.Any(o => o.Action == ForgeAction.Attack && o.EffectKind == "damage" && o.Effect > 0) &&
                recorder.Outcomes.Any(o => o.NpcId == "hunter" && o.Action == ForgeAction.Follow),
                "Natural hunter replay lacks the actual delayed hit or follow effect.");
        var receipt = new {
            schema = "ashen.learning-replay.v1", scope = "MANAGED_CORE_REPLAY", sourceRevision = revision,
            sourceBinding = "BUILD_DECLARED", binarySha256 = BinaryHash,
            replayProtocol = ReplayProtocol, inputVariant = InputVariant(scenario, seed),
            scenarioTickBudget = scenario == "village-hunger" ? (int?)(seed == 9904 ? HoldoutHungerTicks : HungerTicks) : null,
            scenario, seed, partition = recorder.Partition.ToString(), tickMilliseconds = ArenaSimulation.TickMs,
            inputSha256 = inputHash, inputCanonical = inputs, inputCount = disabled.Inputs.Count,
            splitCanonical = Split.CanonicalText, splitDigest = Split.Digest, metricsContract = LearningSplitManifest.Metrics,
            startWorldHash = enabled.StartWorldHash.ToString("X16", CultureInfo.InvariantCulture), startSaveSha256 = Hash(enabled.StartSave),
            worldHash = worldHash.ToString("X16", CultureInfo.InvariantCulture), saveSha256 = Hash(save), finalSave = save,
            authorityTrace = trace, authorityTraceSha256 = Hash(trace), coldReloadSameBytes = true, exporterOnOffUnchanged = true,
            exportUnchanged = true, syntheticFixtures = "EXCLUDED", success = true,
            successPredicate = scenario == "village-hunger" ? seed == 9904
                ? "one-accepted-ilyan-ration-help-changes-local-social-observations-then-natural-hunger-causes-legal-consumption"
                : "natural-hunger-causes-legal-ration-consumption-and-player-survives" :
                "real-road-rescue-follow-safe-wait-cold-load-and-resume-with-preserved-delayed-hit",
            actualController = "existing-admitted-controller-with-personal-cognition-and-persisted-continuity",
            physicalMetrics = enabled.PhysicalMetrics(),
            decisions = dataset.DecisionCount, outcomes = dataset.OutcomeCount, evaluations, actionToggles = toggles,
            utilityShadow = new { comparisons = dataset.DecisionCount,
                agreements = recorder.Decisions.Count(d => d.Action == d.UtilityAction),
                admittedNetworkComparisons = recorder.Decisions.Count(d => d.UtilityIncludesAdmittedNetwork),
                scope = "controller-utility-and-any-admitted-network-without-personal-cognition-or-continuity",
                outcomeLabels = "UNKNOWN_UNEXECUTED" },
            hunterCombat = scenario == "hunter-follow-wait" ? "UNAVAILABLE_NO_LIVING_ELIGIBLE_TARGET_AFTER_RESCUE_ON_THIS_ROUTE" : "OUTSIDE_SCENARIO",
            delayedOutcomes = delayed.Select(o => new { o.NpcId, o.DecisionTick, o.ImpactTick, o.Sequence,
                action = o.Action.ToString(), o.Effect, o.EffectKind, o.CanonicalEventId, o.TargetId }).ToArray(),
            dataset = new { schema = "ashen.learning-evidence.v1", canonical = dataset.CanonicalText, sha256 = dataset.Digest,
                decisionTraceSha256 = dataset.TraceDigest },
            unityDisplay = "UNVERIFIED", targetDevicePerformance = "UNVERIFIED"
        };
        return (Utf8.GetBytes(JsonSerializer.Serialize(receipt) + "\n"), disabled, enabled);
    }

    public static byte[] Observe(string revision, string scenario, ulong seed) => Execute(revision, scenario, seed).receipt;

    public static byte[] Measure(string revision, string scenario, ulong seed)
    {
        var result = Execute(revision, scenario, seed);
        // Timing, allocations and environment never enter canonical dataset bytes or a simulation input.
        return Utf8.GetBytes(JsonSerializer.Serialize(new {
            schema = "ashen.learning-performance.v1", scope = "MANAGED_CORE_EXTERNAL_MEASUREMENT",
            sourceRevision = revision, sourceBinding = "BUILD_DECLARED", binarySha256 = BinaryHash, scenario, seed,
            replayProtocol = ReplayProtocol, inputVariant = InputVariant(scenario, seed),
            receiptSha256 = Hash(result.receipt), inputSha256 = result.enabled.Recorder.InputSha256,
            environment = new { framework = RuntimeInformation.FrameworkDescription, os = RuntimeInformation.OSDescription,
                architecture = RuntimeInformation.ProcessArchitecture.ToString(), processorCount = Environment.ProcessorCount,
                runtimeVersion = Environment.Version.ToString(), measuredUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) },
            runs = new[] { result.disabled.Performance("capture-disabled"), result.enabled.Performance("capture-enabled") },
            methodology = "single-process-cold-sequential-disabled-then-enabled;no-warmup;no-device-or-policy-superiority-claim",
            deterministicDataContainsMeasurements = false
        }) + "\n");
    }

    public static object Verify(string revision, string path, string expectedDigest)
    {
        using var input = File.OpenRead(path);
        long observedLength = input.Length;
        Require(observedLength <= ReceiptLimit, "Learning receipt exceeds the 64 MiB limit.");
        // Snapshot once. The extra byte detects growth while reading the same handle without reserving the full quota.
        var buffer = new byte[checked((int)observedLength + 1)];
        int length = input.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        Require(length == observedLength, "Learning receipt length changed while reading.");
        byte[] supplied = buffer.AsSpan(0, length).ToArray();
        Require(expectedDigest == Hash(supplied), "Learning receipt digest differs from the supplied independent pin.");
        try
        {
            using var document = JsonDocument.Parse(supplied);
            var root = document.RootElement;
            Require(root.GetProperty("schema").GetString() == "ashen.learning-replay.v1", "Unknown learning receipt schema.");
            string scenario = root.GetProperty("scenario").GetString(); ulong seed = root.GetProperty("seed").GetUInt64();
            Require(Observe(revision, scenario, seed).AsSpan().SequenceEqual(supplied),
                "Learning receipt disagrees with an independently executed Core replay of this binary and revision.");
            return new { schema = "ashen.learning-readback.v1", scope = "MANAGED_CORE_REPLAY", sourceRevision = revision,
                sourceBinding = "BUILD_DECLARED", receiptSha256 = Hash(supplied), replayMatches = true };
        }
        catch (Exception error) when (error is JsonException || error is KeyNotFoundException || error is OverflowException)
        { throw new InvalidDataException("Learning receipt is missing valid required provenance.", error); }
    }
}
