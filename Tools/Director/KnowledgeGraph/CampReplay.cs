using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

/// <summary>A bounded replay of the village pilot by operating the real Core. Only the player receives inputs.</summary>
internal static class CampReplay
{
    private const ulong Seed = 9902;
    private const int MaxTicks = 20000;

    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    public static byte[] Observe(string revision)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        progress.EnterVillage();
        progress.Social.EnableForge();
        var world = new ArenaSimulation(Seed, progress, BigInteger.One, LootCatalog.Version1);
        Require(world.CompleteArrivalScene(), "Village arrival was not admitted.");
        string startHash = world.ComputeWorldHash().ToString("X16", CultureInfo.InvariantCulture);
        var mara = world.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
        var archive = progress.Social.Forge.Archive;

        // Walk up the central lane first, then turn towards Mara to avoid the village buildings.
        int ticks = 0;
        while (world.PlayerZmm < -6250 && ticks < 100)
        {
            world.SetMoveInput(0, 10000);
            world.Step();
            ticks++;
        }

        MemoryEvent donation = null;
        NpcAgent listener = null;
        SocialResult greeting = null;
        int donationsAccepted = 0;
        while (ticks < MaxTicks)
        {
            if (!progress.CampDecisionMade)
            {
                Follow(world, mara);
                if (world.DonateCampRation().Accepted)
                {
                    donationsAccepted++;
                    donation = archive.Events.Last(e => e.Context == "camp.donation");
                }
            }
            else
            {
                Require(donation != null, "Camp decision lacks an accepted donation.");
                // Let the village's actual movement and contact policies determine who hears the news.
                listener = world.Npcs.Where(n => n.Mind?.Knowledge(donation.Id)?.Origin == KnowledgeOrigin.Reported)
                    .OrderBy(n => n.Id).FirstOrDefault();
                if (listener != null)
                {
                    Follow(world, listener);
                    greeting = world.InteractNpc(listener.Id, NpcAction.Greet);
                    if (greeting.Accepted && greeting.ChronicleEventId == donation.Id) break;
                }
                else world.SetMoveInput(0, 0);
            }
            world.Step();
            ticks++;
        }
        Require(ticks < MaxTicks && donationsAccepted == 2 && listener != null && greeting?.Accepted == true,
                "No admitted greeting about the final donation within the replay budget.");

        var known = listener.Mind.Knowledge(donation.Id);
        var witness = archive.Acquisitions.Single(k => k.Sequence == known.SourceSequence);
        var quest = archive.Events.Single(e => e.Kind == MemoryKind.Quest && e.CauseEventId == donation.Id);
        var entry = LivingChronicle.VisibleToPlayer(progress).Single(e => e.EventId == donation.Id &&
            e.Origin == ChronicleOrigin.Heard && e.KnowledgeSequence == known.Sequence);
        string region = progress.Regions.CurrentRegion(progress.EntryAct);
        string dialogueId = ChronicleFadenwerkBinding.DialogueId(greeting.ChronicleTextKey);
        Require(known.Origin == KnowledgeOrigin.Reported && witness.IsFact && witness.Knower == known.Source &&
                witness.Event.Id == donation.Id && known.Knower == greeting.ChronicleSpeakerId &&
                entry.SourceNpcId == known.Knower && entry.TextKey == greeting.ChronicleTextKey &&
                dialogueId != null && entry.RegionId == region && progress.CampDecisionRecorded,
                "Camp provenance disagrees across Core, Forge, quest, dialogue or region.");

        string save = progress.SaveString();
        ulong beforeInspection = world.ComputeWorldHash();
        Require(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save &&
                LivingChronicle.VisibleToPlayer(loaded).Any(e => e.KnowledgeSequence == known.Sequence &&
                    e.EventId == donation.Id && e.SourceNpcId == known.Knower),
                "Cold-load readback lost the heard event or its source.");
        var graph = CausalKnowledgeGraph.Build(archive, revision);
        string witnessId = "knowledge:" + witness.Sequence, reportId = "knowledge:" + known.Sequence;
        Require(graph.HasEdge(witnessId, reportId, "reported-to"), "Unbound report edge.");
        var fadenwerk = "dialogue:" + dialogueId;
        string journal = "chronicle:" + known.Sequence;
        object Link(string from, string relation, string to) => new { from, relation, to };
        var sourceLinks = new[] {
            ("action:" + donation.Id, "archived-as", "event:" + donation.Id),
            ("event:" + donation.Id, "causes", "event:" + quest.Id),
            ("event:" + donation.Id, "learned-" + witness.Origin.ToString().ToLowerInvariant(), witnessId),
            (witnessId, "reported-to", reportId),
            (reportId, "known-by", "npc:" + known.Knower)
        };
        Require(sourceLinks.All(link => graph.HasEdge(link.Item1, link.Item3, link.Item2)),
                "Observed camp links disagree with the canonical archive graph.");
        var state = listener.Mind.DecisionState;
        var decision = state.LastDecision;
        var frame = state.LastObservations;
        Require(decision != null && frame != null, "The listener has no recorded controller evaluation.");
        var reproduced = UtilityEvaluator.Evaluate(listener.Mind.Controller, frame);
        bool prioritiesReproduced = decision.Priorities.Count == reproduced.Priorities.Count &&
            decision.Priorities.Zip(reproduced.Priorities).All(pair =>
                pair.First.Action == pair.Second.Action && pair.First.Legal == pair.Second.Legal &&
                pair.First.Value == pair.Second.Value && pair.First.Contributions == pair.Second.Contributions);
        bool selectedActionLegal = ActionSet.Contains(frame.LegalActions &
            listener.Mind.Controller.Archetype.AllowedActions, decision.Action);
        Require(prioritiesReproduced && selectedActionLegal && state.Action == decision.Action &&
                state.StartedTick <= state.EvaluatedTick && state.EvaluatedTick <= state.LastTick &&
                state.LastTick <= world.CurrentTick && world.CurrentTick == (ulong)ticks,
                "Recorded controller priorities, legal action or tick continuity cannot be reproduced.");
        // Evaluate is read-only. Decide would mutate continuity and is deliberately never called here.
        Require(progress.SaveString() == save && world.ComputeWorldHash() == beforeInspection,
                "Graph/controller inspection changed the owning simulation or save.");
        var receipt = new {
            schema = "ashen.core-camp-replay.v2", sourceRevision = revision, sourceBinding = "BUILD_DECLARED",
            binarySha256 = Digest(File.ReadAllBytes(typeof(CampReplay).Assembly.Location)),
            scope = "MANAGED_CORE_REPLAY", seed = Seed, ticks, startHash,
            worldHash = world.ComputeWorldHash().ToString("X16", CultureInfo.InvariantCulture),
            saveDigest = Digest(Encoding.UTF8.GetBytes(save)), coldReloadSameBytes = true, inspectionUnchanged = true,
            donationsAccepted, sourceGraphDigest = graph.Digest,
            action = new { donation.Id, donation.Tick, donation.Actor, donation.Target, donation.Context, donation.Checksum },
            campChoice = new { quest.Id, quest.CauseEventId, quest.Tick, quest.Context, quest.Checksum },
            witness = new { witness.Knower, witness.Sequence, witness.LearnedTick, witness.Checksum, origin = witness.Origin.ToString() },
            report = new { known.Knower, known.Source, known.Sequence, known.SourceSequence, known.LearnedTick, known.Checksum, origin = known.Origin.ToString() },
            greeting = new { greeting.ChronicleSpeakerId, greeting.ChronicleTextKey, greeting.ChronicleEventId,
                dialogueId, tick = world.CurrentTick, greeting.Accepted },
            region,
            controller = new {
                listener.Mind.Controller.ControllerId, listener.Mind.Controller.Hash, listener.Mind.Controller.Version,
                listener.Mind.Controller.ArchetypeId, state.EvaluatedTick, state.StartedTick, state.NextDecisionTick, state.LastTick,
                action = decision.Action.ToString(), score = decision.Score, reason = decision.Reason,
                explanation = decision.CanonicalTrace,
                legalActions = frame.LegalActions, allowedActions = listener.Mind.Controller.Archetype.AllowedActions,
                observations = Enumerable.Range(0, (int)Feature.Count)
                    .Where(i => (frame.PresentFeatures & (1UL << i)) != 0)
                    .Select(i => new { feature = ((Feature)i).ToString(), value = frame[(Feature)i] }).ToArray(),
                priorities = decision.Priorities.Select(p => new { Action = p.Action.ToString(), p.Legal, p.Value, p.Contributions }).ToArray(),
                prioritiesReproduced, selectedActionLegal,
                causalLinkToDonation = "UNVERIFIED"
            },
            unityDisplay = "UNVERIFIED",
            edges = new[] {
                Link("action:" + donation.Id, "archived-as", "event:" + donation.Id),
                Link("event:" + donation.Id, "causes", "event:" + quest.Id),
                Link("event:" + quest.Id, "records-camp-choice", "quest:" + quest.Context),
                Link("event:" + donation.Id, "learned-" + witness.Origin.ToString().ToLowerInvariant(), witnessId),
                Link(witnessId, "reported-to", reportId),
                Link(reportId, "known-by", "npc:" + known.Knower),
                Link(reportId, "spoken-in-accepted-greeting", fadenwerk),
                Link(fadenwerk, "heard-in-chronicle", journal),
                Link(journal, "recorded-in-region", "region:" + region)
            }
        };
        return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(receipt) + "\n");
    }

    public static object Verify(string revision, string path, string expectedDigest)
    {
        var supplied = ReadVerified(revision, path, expectedDigest);
        return new { schema = "ashen.core-camp-readback.v1", scope = "MANAGED_CORE_REPLAY",
                     sourceRevision = revision, sourceBinding = "BUILD_DECLARED",
                     receiptSha256 = Digest(supplied), replayMatches = true };
    }

    internal static byte[] ReadVerified(string revision, string path, string expectedDigest)
    {
        const int limit = 64 * 1024;
        // Bound the bytes read from the same handle, including a file growing after the length check.
        using var input = File.OpenRead(path);
        Require(input.Length <= limit, "Receipt exceeds the pilot limit.");
        var buffer = new byte[limit + 1];
        int length = input.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        Require(length <= limit, "Receipt exceeds the pilot limit.");
        var supplied = buffer.AsSpan(0, length).ToArray();
        string digest = Digest(supplied);
        Require(expectedDigest == digest, "Receipt digest differs from the supplied independent pin.");
        Require(Observe(revision).AsSpan().SequenceEqual(supplied),
                "Receipt disagrees with an independently executed Core replay of this binary and revision.");
        return supplied;
    }

    private static void Follow(ArenaSimulation world, NpcAgent target)
    {
        long dx = target.Xmm - world.PlayerXmm, dz = target.Zmm - world.PlayerZmm;
        world.SetMoveInput(Math.Abs(dx) > 700 ? Math.Sign(dx) * 10000 : 0,
                           Math.Abs(dz) > 700 ? Math.Sign(dz) * 10000 : 0);
    }
}
