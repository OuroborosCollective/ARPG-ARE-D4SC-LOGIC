using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;

/// <summary>
/// Opt-in query projection of the independently reproduced camp receipt. It owns no gameplay state.
/// VERIFIED means observed in this managed replay, never a deployed Unity or Android claim.
/// </summary>
internal sealed class ObservedCampGraph
{
    private const string Contract = "ashen.observed-knowledge-graph.v1";
    private const string Scope = "MANAGED_CORE_REPLAY";
    private const string SourceBinding = "BUILD_DECLARED";
    private const string Core = "Assets/Scripts/Core/";
    private const string Forge = "Assets/AshenCrypt/MemoryForge/Core/";
    private const int MaxNodes = 128, MaxEdges = 256;

    private sealed record Node(string Id, string Kind, string CanonicalOwner, string SourceRevision,
        string SourceRef, string ReceiptSha256, string ProofRef, string ProofChecksum,
        ulong? Tick, ulong? Sequence, string ProofType, string ValidationStatus);
    private sealed record Edge(string FromId, string Relation, string ToId, string CanonicalOwner,
        string SourceRevision, string SourceRef, string ReceiptSha256, string ProofRef, string ProofChecksum,
        ulong? Tick, ulong? Sequence, string ProofType, string ValidationStatus);

    private readonly string revision, receiptSha, binarySha, sourceGraphDigest, digest;
    private readonly Node[] nodes;
    private readonly Edge[] edges;
    private readonly Dictionary<string, Node> byId;
    private readonly ILookup<string, Edge> verifiedOutgoing;

    private ObservedCampGraph(string sourceRevision, byte[] verifiedReceipt)
    {
        revision = sourceRevision;
        receiptSha = Hash(verifiedReceipt);
        using var document = JsonDocument.Parse(verifiedReceipt);
        var root = document.RootElement;
        binarySha = Text(root, "binarySha256");
        sourceGraphDigest = Text(root, "sourceGraphDigest");
        if (Text(root, "schema") != "ashen.core-camp-replay.v2" || Text(root, "sourceRevision") != revision ||
            Text(root, "scope") != Scope || Text(root, "sourceBinding") != SourceBinding)
            throw new InvalidDataException("Unsupported verified camp receipt identity.");

        var action = root.GetProperty("action");
        var quest = root.GetProperty("campChoice");
        var witness = root.GetProperty("witness");
        var report = root.GetProperty("report");
        var greeting = root.GetProperty("greeting");
        var controller = root.GetProperty("controller");
        ulong actionTick = Number(action, "Tick"), questTick = Number(quest, "Tick");
        ulong witnessedTick = Number(witness, "LearnedTick"), reportTick = Number(report, "LearnedTick");
        ulong greetingTick = Number(greeting, "tick"), decisionTick = Number(controller, "EvaluatedTick");
        ulong witnessSequence = Number(witness, "Sequence"), reportSequence = Number(report, "Sequence");
        string actionId = "action:" + Id(action, "Id"), eventId = "event:" + Id(action, "Id");
        string questEvent = "event:" + Id(quest, "Id"), questId = "quest:" + Text(quest, "Context");
        string witnessId = "knowledge:" + Id(witness, "Sequence"), reportId = "knowledge:" + Id(report, "Sequence");
        string npc = "npc:" + Text(report, "Knower"), dialogue = "dialogue:" + Text(greeting, "dialogueId");
        string chronicle = "chronicle:" + Id(report, "Sequence"), region = "region:" + Text(root, "region");
        string policy = "controller:" + Text(controller, "ControllerId") + ":" + Text(controller, "Hash");
        string frame = "observation:" + Text(report, "Knower") + ":" + Id(controller, "EvaluatedTick");
        string decision = "decision:" + Text(report, "Knower") + ":" + Id(controller, "EvaluatedTick");
        const string projection = "projection:unity.npc-result";
        var nodeList = new List<Node>();
        var edgeList = new List<Edge>();

        string Source(string file) => "https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/blob/" + revision + "/" + file;
        string Proof(string section) => "sha256:" + receiptSha + "#/" + section;
        string Checksum(string section) => Hash(Canonical(root.GetProperty(section)));
        void AddNode(string id, string kind, string owner, string file, string section, ulong? tick,
                     ulong? sequence = null, string proof = Scope, string status = "VERIFIED") =>
            nodeList.Add(new Node(id, kind, owner, revision, Source(file), receiptSha, Proof(section),
                Checksum(section), tick, sequence, proof, status));
        void AddEdge(string from, string relation, string to, string owner, string file, string section,
                     ulong? tick, ulong? sequence = null, string status = "VERIFIED") =>
            edgeList.Add(new Edge(from, relation, to, owner, revision, Source(file), receiptSha, Proof(section),
                Checksum(section), tick, sequence, status == "VERIFIED" ? Scope : "UNPROVEN_BOUNDARY", status));

        AddNode(actionId, "accepted-camp-action", "AreArpg.Core.ArenaSimulation.DonateCampRation",
            Core + "ArpgSimulation.cs", "action", actionTick);
        AddNode(eventId, "canonical-event", "AshenCrypt.MemoryForge.MemoryArchive",
            Forge + "NpcMemory.cs", "action", actionTick);
        AddNode(questEvent, "canonical-event", "AshenCrypt.MemoryForge.MemoryArchive",
            Forge + "NpcMemory.cs", "campChoice", questTick);
        AddNode(questId, "camp-choice", "AreArpg.Core.CharacterProgression.CampDecisionRecorded",
            Core + "NpcForgeArrival.cs", "campChoice", questTick);
        AddNode(witnessId, "canonical-acquisition", "AshenCrypt.MemoryForge.MemoryArchive",
            Forge + "NpcMemory.cs", "witness", witnessedTick, witnessSequence);
        AddNode(reportId, "canonical-acquisition", "AshenCrypt.MemoryForge.MemoryArchive",
            Forge + "NpcMemory.cs", "report", reportTick, reportSequence);
        AddNode(npc, "knowing-npc", "AshenCrypt.MemoryForge.NpcMind",
            Forge + "NpcMemory.cs", "report", greetingTick);
        AddNode(dialogue, "bound-dialogue-key", "AreArpg.Core.ChronicleFadenwerkBinding",
            Core + "AuthoredHungerBinding.cs", "greeting", greetingTick);
        AddNode(chronicle, "heard-chronicle-reference", "AreArpg.Core.LivingChronicle",
            Core + "ChronicleKnowledge.cs", "greeting", greetingTick, reportSequence);
        AddNode(region, "current-region", "AreArpg.Core.RegionNetwork",
            Core + "RegionNetwork.cs", "region", greetingTick);
        AddNode(policy, "bound-controller", "AshenCrypt.MemoryForge.NpcArchetypeControllerRegistry",
            Forge + "ControllerRegistry.cs", "controller", null);
        AddNode(frame, "recorded-observation-frame", "AshenCrypt.MemoryForge.DecisionState.LastObservations",
            Forge + "UtilityEvaluator.cs", "controller", decisionTick);
        AddNode(decision, "recorded-controller-choice", "AshenCrypt.MemoryForge.DecisionState.LastDecision",
            Forge + "UtilityEvaluator.cs", "controller", decisionTick);
        AddNode(projection, "unity-projection-reference", "AreArpg.UnityClient.ArenaRuntime.PresentedNpcResult",
            "Assets/Scripts/Runtime/AshenFadenwerkText.cs", "unityDisplay", null, proof: "STATIC", status: "SOURCE_ONLY");

        // These are the existing source graph links checked by CampReplay against the real archive.
        AddEdge(actionId, "archived-as", eventId, "AreArpg.Core.ArenaSimulation.DonateCampRation",
            Core + "ArpgSimulation.cs", "action", actionTick);
        AddEdge(eventId, "causes", questEvent, "AreArpg.Core.ArenaSimulation.RecordCampDecision",
            Core + "NpcForgeArrival.cs", "campChoice", questTick);
        AddEdge(questEvent, "records-camp-choice", questId, "AreArpg.Core.CharacterProgression.CampDecisionRecorded",
            Core + "NpcForgeArrival.cs", "campChoice", questTick);
        AddEdge(eventId, "learned-" + Text(witness, "origin").ToLowerInvariant(), witnessId,
            "AshenCrypt.MemoryForge.MemoryArchive", Forge + "NpcMemory.cs", "witness", witnessedTick, witnessSequence);
        AddEdge(witnessId, "reported-to", reportId, "AshenCrypt.MemoryForge.MemoryArchive.Report",
            Forge + "NpcMemory.cs", "report", reportTick, reportSequence);
        AddEdge(reportId, "known-by", npc, "AshenCrypt.MemoryForge.NpcMind.Knowledge",
            Forge + "NpcMemory.cs", "report", reportTick, reportSequence);
        AddEdge(reportId, "spoken-in-accepted-greeting", dialogue, "AreArpg.Core.ArenaSimulation.InteractNpc",
            Core + "ArpgSimulation.cs", "greeting", greetingTick, reportSequence);
        AddEdge(dialogue, "heard-in-chronicle", chronicle, "AreArpg.Core.LivingChronicle.HearAtRealGreeting",
            Core + "ChronicleKnowledge.cs", "greeting", greetingTick, reportSequence);
        AddEdge(chronicle, "recorded-in-region", region, "AreArpg.Core.RegionNetwork.CurrentRegion",
            Core + "RegionNetwork.cs", "region", greetingTick, reportSequence);

        // Policy/frame evidence describes the recorded choice, not a causal effect of the donation.
        // The NPC is a sink, so sharing its identity cannot bridge donation -> controller causality.
        AddEdge(policy, "governs-recorded-choice", decision, "AshenCrypt.MemoryForge.UtilityEvaluator",
            Forge + "UtilityEvaluator.cs", "controller", decisionTick);
        AddEdge(frame, "evaluated-for-choice", decision, "AshenCrypt.MemoryForge.UtilityEvaluator",
            Forge + "UtilityEvaluator.cs", "controller", decisionTick);
        AddEdge(decision, "selected-for", npc, "AshenCrypt.MemoryForge.DecisionState",
            Forge + "UtilityEvaluator.cs", "controller", decisionTick);
        AddEdge(reportId, "causal-effect-on-controller-choice", decision, "AreArpg.Core.ArenaSimulation.StepForgeNpc",
            Core + "NpcForgeBehavior.cs", "controller", decisionTick, reportSequence, "UNVERIFIED");
        AddEdge(dialogue, "displayed-by", projection, "AreArpg.UnityClient.ArenaRuntime.PresentedNpcResult",
            "Assets/Scripts/Runtime/AshenFadenwerkText.cs", "unityDisplay", null, status: "UNVERIFIED");

        if (nodeList.Count > MaxNodes || edgeList.Count > MaxEdges)
            throw new InvalidDataException("Observed camp graph exceeds the inspection quota.");
        nodes = nodeList.OrderBy(node => node.Id, StringComparer.Ordinal).ToArray();
        edges = edgeList.OrderBy(edge => edge.FromId, StringComparer.Ordinal)
            .ThenBy(edge => edge.Relation, StringComparer.Ordinal).ThenBy(edge => edge.ToId, StringComparer.Ordinal).ToArray();
        byId = nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        if (edges.Any(edge => !byId.ContainsKey(edge.FromId) || !byId.ContainsKey(edge.ToId)))
            throw new InvalidDataException("Observed graph contains an orphan reference.");
        verifiedOutgoing = edges.Where(edge => edge.ValidationStatus == "VERIFIED")
            .ToLookup(edge => edge.FromId, StringComparer.Ordinal);
        ValidateCausality();
        digest = Hash(Canonical(JsonSerializer.SerializeToElement(new {
            Contract, SourceRevision = revision, SourceBinding, Scope, ReceiptSha256 = receiptSha,
            BinarySha256 = binarySha, SourceGraphDigest = sourceGraphDigest, Nodes = nodes, Edges = edges
        })));
    }

    public static object Query(string revision, string path, string expectedDigest, string[] args)
    {
        if (!((args.Length == 1 && (args[0] == "export" || args[0] == "unverified")) ||
              (args.Length == 2 && args[0] == "dependents") || (args.Length == 3 && args[0] == "why")))
            throw new ArgumentException("Expected export, unverified, dependents NODE or why FROM TO.");
        var graph = new ObservedCampGraph(revision, CampReplay.ReadVerified(revision, path, expectedDigest));
        object result = args[0] switch {
            "export" => new { Nodes = graph.nodes, Edges = graph.edges },
            "unverified" => graph.edges.Where(edge => edge.ValidationStatus != "VERIFIED").ToArray(),
            "dependents" => graph.verifiedOutgoing[args[1]].Select(edge => edge.ToId)
                .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            _ => graph.Why(args[1], args[2])
        };
        return new {
            Contract, SourceRevision = revision, SourceBinding, Scope, ReceiptSha256 = graph.receiptSha,
            BinarySha256 = graph.binarySha, SourceGraphDigest = graph.sourceGraphDigest,
            Digest = graph.digest, Query = args[0], Result = result
        };
    }

    private object Why(string from, string to)
    {
        if (byId.TryGetValue(from, out var start) && byId.ContainsKey(to) && start.ValidationStatus == "VERIFIED")
        {
            var pending = new Queue<string>();
            var visited = new HashSet<string>(StringComparer.Ordinal) { from };
            var previous = new Dictionary<string, Edge>(StringComparer.Ordinal);
            pending.Enqueue(from);
            while (pending.Count > 0)
            {
                string current = pending.Dequeue();
                if (current == to)
                {
                    var path = new List<string> { to };
                    var proofs = new List<Edge>();
                    while (previous.TryGetValue(path[^1], out var edge))
                    {
                        proofs.Add(edge);
                        path.Add(edge.FromId);
                    }
                    path.Reverse(); proofs.Reverse();
                    return new { Status = "VERIFIED", Nodes = path.ToArray(), Edges = proofs.ToArray() };
                }
                foreach (var edge in verifiedOutgoing[current])
                    if (visited.Add(edge.ToId)) { previous.Add(edge.ToId, edge); pending.Enqueue(edge.ToId); }
            }
        }
        return new { Status = "UNVERIFIED", Nodes = Array.Empty<string>(), Edges = Array.Empty<Edge>() };
    }

    private void ValidateCausality()
    {
        var incoming = nodes.ToDictionary(node => node.Id, _ => 0, StringComparer.Ordinal);
        foreach (var edge in edges.Where(edge => edge.ValidationStatus == "VERIFIED"))
        {
            var from = byId[edge.FromId]; var to = byId[edge.ToId];
            if (from.Tick.HasValue && to.Tick.HasValue && from.Tick.Value > to.Tick.Value)
                throw new InvalidDataException("Observed graph refers to a future causal source.");
            incoming[edge.ToId]++;
        }
        var ready = new SortedSet<string>(incoming.Where(pair => pair.Value == 0).Select(pair => pair.Key), StringComparer.Ordinal);
        int visited = 0;
        while (ready.Count != 0)
        {
            string node = ready.Min; ready.Remove(node); visited++;
            foreach (var edge in verifiedOutgoing[node]) if (--incoming[edge.ToId] == 0) ready.Add(edge.ToId);
        }
        if (visited != nodes.Length) throw new InvalidDataException("Observed causal graph contains a cycle.");
    }

    private static string Text(JsonElement node, string key) => node.GetProperty(key).GetString();
    private static ulong Number(JsonElement node, string key) => node.GetProperty(key).GetUInt64();
    private static string Id(JsonElement node, string key) => Number(node, key).ToString(CultureInfo.InvariantCulture);
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    // Ordinal object keys, preserved array order, UTF-8 without a BOM or insignificant whitespace.
    // Graph arrays are sorted above; all numeric values are integers from canonical owners.
    private static byte[] Canonical(JsonElement value)
    {
        using var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            Write(value, writer);
        return output.ToArray();
    }

    private static void Write(JsonElement value, Utf8JsonWriter writer)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in value.EnumerateObject().OrderBy(property => property.Name, StringComparer.Ordinal))
            { writer.WritePropertyName(property.Name); Write(property.Value, writer); }
            writer.WriteEndObject();
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in value.EnumerateArray()) Write(item, writer);
            writer.WriteEndArray();
        }
        else value.WriteTo(writer);
    }
}
