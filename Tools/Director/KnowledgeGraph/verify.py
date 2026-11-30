"""Exercise the read-only CLI on historical game saves using the current Git revision."""
import hashlib
import json
import os
from collections import Counter
from pathlib import Path
import subprocess
import sys
import tempfile


def canonical_rows(text):
    """Independent decoder for the documented length:value field grammar (ASCII identifiers/traces here)."""
    records, offset = [], 0
    while offset < len(text):
        start, fields = offset, []
        while text[offset] != "\n":
            colon = text.index(":", offset)
            size_text = text[offset:colon]
            assert size_text.isdecimal() and str(int(size_text)) == size_text
            size = int(size_text)
            offset = colon + 1
            fields.append(text[offset:offset + size])
            assert len(fields[-1]) == size
            offset += size
        offset += 1
        records.append((fields, text[start:offset]))
    return records


def learning_content_comparison(train, holdout):
    """Behavioral content comparison: exclude seed, IDs, ticks, sequences, weights and trace formatting."""
    train_rows = [fields for fields, _ in canonical_rows(train["dataset"]["canonical"])[1:] if fields[0] == "decision"]
    holdout_rows = [fields for fields, _ in canonical_rows(holdout["dataset"]["canonical"])[1:] if fields[0] == "decision"]
    def observation(row):
        return (row[2], row[8], row[9], row[15])  # role, effective legal/presence masks, immediate features
    def decision(row):
        return (*observation(row), row[6], row[7])  # actual and read-only shadow choices
    train_observations, holdout_observations = set(map(observation, train_rows)), set(map(observation, holdout_rows))
    train_counts, holdout_counts = Counter(map(decision, train_rows)), Counter(map(decision, holdout_rows))
    train_by_actor_tick = {(row[1], row[3]): row for row in train_rows}
    paired = [(train_by_actor_tick[(row[1], row[3])], row) for row in holdout_rows if (row[1], row[3]) in train_by_actor_tick]
    def outcome_contexts(data):
        rows = [fields for fields, _ in canonical_rows(data["dataset"]["canonical"])[1:]]
        decisions = {row[5]: row for row in rows if row[0] == "decision"}
        roles = {row[1]: row[2] for row in decisions.values()}
        result = []
        for row in rows:
            if row[0] != "outcome":
                continue
            captured = decisions[row[4]]
            target = "self" if row[11] == row[1] else "player" if row[11] == "player" else roles.get(row[11], "unknown-external-target-role")
            context = (*observation(captured), captured[6], row[7], target)
            result.append((context, row[6], row[8], row[1], int(row[2])))
        return result
    train_labels, holdout_labels = outcome_contexts(train), outcome_contexts(holdout)
    train_label_counts, holdout_label_counts = Counter(row[0] for row in train_labels), Counter(row[0] for row in holdout_labels)
    train_effects = {row[:3] for row in train_labels}
    train_last_tick = max(int(row[3]) for row in train_rows)
    return {
        "schema": "ashen.learning-content-comparison.v1", "sourceRevision": holdout["sourceRevision"],
        "trainSeed": train["seed"], "holdoutSeed": holdout["seed"],
        "trainReplayProtocol": train.get("replayProtocol"), "holdoutReplayProtocol": holdout.get("replayProtocol"),
        "trainInputVariant": train.get("inputVariant"), "holdoutInputVariant": holdout.get("inputVariant"),
        "trainInputSha256": train["inputSha256"], "holdoutInputSha256": holdout["inputSha256"],
        "trainDatasetSha256": train["dataset"]["sha256"], "holdoutDatasetSha256": holdout["dataset"]["sha256"],
        "normalization": ["role", "effectiveLegalMask", "presentFeatures", "immediateFeatures", "actualAction", "shadowAction"],
        "excluded": ["seed", "scenario", "npcId", "tick", "evaluatedTick", "sequence", "personalWeights", "traceText", "sourceMetadata"],
        "trainDecisionOccurrences": len(train_rows), "holdoutDecisionOccurrences": len(holdout_rows),
        "trainUniqueDecisionPatterns": len(train_counts), "holdoutUniqueDecisionPatterns": len(holdout_counts),
        "sharedUniqueDecisionPatterns": len(train_counts.keys() & holdout_counts.keys()),
        "holdoutNovelDecisionPatterns": len(holdout_counts.keys() - train_counts.keys()),
        "holdoutOccurrencesSeenInTrain": sum(count for key, count in holdout_counts.items() if key in train_counts),
        "holdoutNovelDecisionOccurrences": sum(count for key, count in holdout_counts.items() if key not in train_counts),
        "trainUniqueObservationPatterns": len(train_observations), "holdoutUniqueObservationPatterns": len(holdout_observations),
        "sharedUniqueObservationPatterns": len(train_observations & holdout_observations),
        "holdoutNovelObservationPatterns": len(holdout_observations - train_observations),
        "sameNpcTickPairs": len(paired),
        "sameNpcTickContentChanges": sum(decision(a) != decision(b) for a, b in paired),
        "sameNpcTickLegalMaskChanges": sum(a[8] != b[8] for a, b in paired),
        "sameNpcTickTrustChanges": sum(a[15].split(",")[5] != b[15].split(",")[5] for a, b in paired),
        "sameNpcTickGratitudeChanges": sum(a[15].split(",")[7] != b[15].split(",")[7] for a, b in paired),
        "sameNpcTickActualActionChanges": sum(a[6] != b[6] for a, b in paired),
        "labelledContextNormalization": ["role", "effectiveLegalMask", "presentFeatures", "immediateFeatures", "actualAction", "effectKind", "targetRelationOrRole"],
        "trainOutcomeOccurrences": len(train_labels), "holdoutOutcomeOccurrences": len(holdout_labels),
        "trainUniqueLabelledContexts": len(train_label_counts), "holdoutUniqueLabelledContexts": len(holdout_label_counts),
        "sharedUniqueLabelledContexts": len(train_label_counts.keys() & holdout_label_counts.keys()),
        "holdoutNovelLabelledContexts": len(holdout_label_counts.keys() - train_label_counts.keys()),
        "holdoutOutcomesInSeenContexts": sum(count for key, count in holdout_label_counts.items() if key in train_label_counts),
        "holdoutOutcomesInNovelContexts": sum(count for key, count in holdout_label_counts.items() if key not in train_label_counts),
        "holdoutNovelContextAndEffectOccurrences": sum(row[:3] not in train_effects for row in holdout_labels),
        "holdoutNovelOutcomeContextsByNpc": dict(sorted(Counter(row[3] for row in holdout_labels if row[0] not in train_label_counts).items())),
        "trainLastDecisionTick": train_last_tick,
        "holdoutOutcomeOccurrencesWithinTrainTickRange": sum(row[4] <= train_last_tick for row in holdout_labels),
        "holdoutNovelOutcomeOccurrencesWithinTrainTickRange": sum(row[4] <= train_last_tick and row[0] not in train_label_counts for row in holdout_labels),
        "limits": "One authored village ration-help variant; overlap is reported, not prohibited. No statistical independence or policy generalization claim."
    }


def inspect_learning(run, scratch, evidence_dir, revision):
    """Real replay exports and external measurements; hostile inputs below are explicitly synthetic tests."""
    groups = (("village-hunger", 9902, "Train"), ("hunter-follow-wait", 9903, "Validation"),
              ("village-hunger", 9904, "Holdout"))
    receipts, partitions = {}, {}
    for scenario, seed, partition in groups:
        first = run("observe-learning", scenario, str(seed))
        second = run("observe-learning", scenario, str(seed))
        assert first == second, "Independent learning replay bytes, saves, world/trace or outcomes differ"
        data = json.loads(first)
        sha = lambda text: hashlib.sha256(text.encode()).hexdigest()
        digest = hashlib.sha256(first).hexdigest()
        assert data["schema"] == "ashen.learning-replay.v1" and data["scope"] == "MANAGED_CORE_REPLAY"
        assert data["sourceRevision"] == revision and data["sourceBinding"] == "BUILD_DECLARED"
        assert len(data["binarySha256"]) == 64 and data["seed"] == seed and data["scenario"] == scenario
        assert data["partition"] == partition and data["tickMilliseconds"] == 100
        assert data["replayProtocol"] == "ashen.learning-replay-protocol.v2"
        expected_variant = "ilyan-ration-help-then-natural-hunger.v1" if seed == 9904 else \
            "idle-natural-hunger.v1" if seed == 9902 else "hunter-rescue-follow-wait.v1"
        assert data["inputVariant"] == expected_variant
        assert data["syntheticFixtures"] == "EXCLUDED" and data["success"]
        assert data["coldReloadSameBytes"] and data["exporterOnOffUnchanged"] and data["exportUnchanged"]
        assert sha(data["inputCanonical"]) == data["inputSha256"]
        assert sha(data["authorityTrace"]) == data["authorityTraceSha256"]
        assert sha(data["finalSave"]) == data["saveSha256"]
        assert len(data["inputCanonical"].splitlines()) - 4 == data["inputCount"]
        assert len(data["authorityTrace"].splitlines()) == data["inputCount"]
        assert all(int(line.split(":")[0]) == i + 1 for i, line in enumerate(data["authorityTrace"].splitlines()))
        assert sha(data["splitCanonical"]) == data["splitDigest"]
        split = canonical_rows(data["splitCanonical"])
        assert split[0][0] == ["ashen.learning-split.v1", data["metricsContract"]]
        assert [row[0] for row in split[1:]] == [[s, str(n), p] for s, n, p in groups]
        for fields, _ in split[1:]:
            key = (fields[0], int(fields[1]))
            if key in partitions:
                assert partitions[key] == fields[2]
            partitions[key] = fields[2]

        dataset = data["dataset"]
        assert dataset["schema"] == "ashen.learning-evidence.v1" and sha(dataset["canonical"]) == dataset["sha256"]
        rows = canonical_rows(dataset["canonical"])
        header = rows[0][0]
        assert header == ["ashen.learning-evidence.v1", revision, "BUILD_DECLARED", scenario, str(seed),
                          data["inputSha256"], data["splitDigest"], partition, data["worldHash"], data["saveSha256"],
                          "unexecuted-alternatives=unknown", "canonical-event=only-if-proven", "scope=HOST_OBSERVED_REPLAY"]
        decisions = [fields for fields, _ in rows[1:] if fields[0] == "decision"]
        outcomes = [fields for fields, _ in rows[1:] if fields[0] == "outcome"]
        assert len(decisions) == data["decisions"] > 0 and len(outcomes) == data["outcomes"] > 0
        assert len(rows) == 1 + len(decisions) + len(outcomes)
        assert sha("".join(raw for fields, raw in rows[1:] if fields[0] == "decision")) == dataset["decisionTraceSha256"]
        assert decisions == sorted(decisions, key=lambda row: (row[1], int(row[3]), int(row[5])))
        assert outcomes == sorted(outcomes, key=lambda row: (row[1], int(row[2]), int(row[4]), row[11]))
        by_sequence, previous, toggles, evaluations, agreements, network_comparisons = {}, {}, 0, 0, 0, 0
        for row in decisions:
            assert len(row) == 22 and len(row[15].split(",")) == len(row[17].split(",")) == 14
            assert len(row[18].split(",")) == 40 and len(row[12]) == 64
            assert row[1] and row[2] and row[10] and row[14].startswith("ArenaSimulation.")
            tick, evaluated, sequence, action, utility, mask = map(int, row[3:9])
            assert evaluated <= tick and mask & (1 << action) and mask & (1 << utility)
            assert sequence not in by_sequence and row[21] in ("shadow-utility-only", "shadow-includes-admitted-network")
            old = previous.get(row[1])
            toggles += old is not None and old[6] != row[6]
            evaluations += old is None or old[4] != row[4]
            agreements += action == utility
            network_comparisons += row[21] == "shadow-includes-admitted-network"
            previous[row[1]], by_sequence[sequence] = row, row
        assert set(by_sequence) == set(range(1, len(decisions) + 1))
        settled = set()
        for row in outcomes:
            assert len(row) == 12
            decision = by_sequence[int(row[4])]
            assert row[1] == decision[1] and row[2] == decision[3] and row[5] == decision[6]
            assert int(row[3]) >= int(row[2]) and int(row[6]) != 0 and row[7]
            assert row[11] and (row[4], row[11]) not in settled
            settled.add((row[4], row[11]))
            assert row[11] != row[1] if row[7] == "damage" else row[11] == row[1]
            # Current physical hooks prove no canonical causal event: neither foreign knowledge nor invented IDs.
            assert row[9:11] == ["unknown", "unknown"]
        assert data["actionToggles"] == toggles and data["evaluations"] == evaluations
        shadow = data["utilityShadow"]
        assert shadow["comparisons"] == len(decisions) and shadow["agreements"] == agreements
        assert shadow["admittedNetworkComparisons"] == network_comparisons == 0
        assert shadow["outcomeLabels"] == "UNKNOWN_UNEXECUTED" and "without-personal-cognition" in shadow["scope"]
        physical = data["physicalMetrics"]
        if scenario == "village-hunger":
            assert physical["ticks"] == data["scenarioTickBudget"] == (13000 if seed == 9904 else 5000)
            assert physical["campRationsDebited"] > 0 and physical["playerDamage"] == 0
            assert any(row[5] == "4" and int(row[8]) < 0 and int(row[6]) > 0 for row in outcomes)
            assert not data["delayedOutcomes"]
            if seed == 9904:
                assert physical["rationsSharedWithNpc"] == physical["playerProvisionsDebited"] == 1
                assert data["inputCanonical"].splitlines().count("help:0:0") == 1
                assert "one-accepted-ilyan-ration-help" in data["successPredicate"]
                assert any(row[1] == "ilyan" and int(row[15].split(",")[5]) > 0 and int(row[15].split(",")[7]) > 0
                           and int(row[8]) & (1 << 8) for row in decisions)
            else:
                assert physical["rationsSharedWithNpc"] == physical["playerProvisionsDebited"] == 0
                assert "help:0:0" not in data["inputCanonical"].splitlines()
        else:
            assert physical["bearDamage"] == 6500 and physical["delayedReloads"] == 1
            assert physical["recruits"] == 2 and physical["waits"] == 1
            assert physical["playerDamage"] > 0 and "UNAVAILABLE" in data["hunterCombat"]
            delayed = data["delayedOutcomes"]
            assert len(delayed) == 1 and delayed[0]["ImpactTick"] > delayed[0]["DecisionTick"]
            assert delayed[0]["Effect"] > 0 and delayed[0]["action"] == "Attack" and delayed[0]["CanonicalEventId"] is None
            assert delayed[0]["TargetId"] == "player"
            assert any(row[1] == "hunter" and row[5] == "7" and int(row[6]) > 0 for row in outcomes)

        original = Path(scratch, scenario + "-" + str(seed) + ".json")
        original.write_bytes(first)
        readback = run("verify-learning", original, digest)
        assert json.loads(readback)["receiptSha256"] == digest and json.loads(readback)["replayMatches"]
        bounded_readback = None
        if scenario == "hunter-follow-wait":
            bounded_readback = run("verify-learning", original, digest, managed_heap_limit="2000000")
            assert json.loads(bounded_readback)["receiptSha256"] == digest and json.loads(bounded_readback)["replayMatches"]
            print("Verified small learning receipt under a 32 MiB managed heap.")
        performance = run("measure-learning", scenario, str(seed))
        measured = json.loads(performance)
        assert measured["receiptSha256"] == digest and measured["binarySha256"] == data["binarySha256"]
        assert measured["inputSha256"] == data["inputSha256"]
        assert measured["sourceRevision"] == revision and measured["seed"] == seed and measured["scenario"] == scenario
        assert measured["replayProtocol"] == data["replayProtocol"] and measured["inputVariant"] == expected_variant
        assert not measured["deterministicDataContainsMeasurements"]
        assert all(measured["environment"][field] for field in ("framework", "os", "architecture", "runtimeVersion", "measuredUtc"))
        assert {row["mode"] for row in measured["runs"]} == {"capture-disabled", "capture-enabled"}
        for row in measured["runs"]:
            assert row["steps"] == physical["ticks"] and row["elapsedStopwatchTicks"] > 0
            assert row["stopwatchFrequency"] > 0 and row["elapsedMilliseconds"] > 0 and row["allocatedBytes"] > 0
        receipts[(scenario, seed)] = (first, original, digest)
        if evidence_dir:
            target = Path(evidence_dir, "learning", scenario + "-" + str(seed))
            target.mkdir(parents=True, exist_ok=True)
            files = {"replay-a.json": first, "replay-b.json": second, "readback.json": readback, "performance.json": performance,
                     "dataset.txt": dataset["canonical"].encode(), "inputs.txt": data["inputCanonical"].encode(),
                     "authority-trace.txt": data["authorityTrace"].encode(), "final-save.txt": data["finalSave"].encode(),
                     "split-manifest.txt": data["splitCanonical"].encode()}
            if bounded_readback is not None:
                files["bounded-memory-readback.json"] = bounded_readback
            for name, content in files.items():
                (target / name).write_bytes(content)
            (target / "sha256.json").write_text(json.dumps({name: hashlib.sha256(content).hexdigest()
                                                            for name, content in files.items()}, sort_keys=True, indent=2) + "\n")
        print("Verified real learning replay:", scenario, seed, partition, len(decisions), "decisions", len(outcomes), "outcomes")
    assert len(partitions) == 3 and set(partitions.values()) == {"Train", "Validation", "Holdout"}
    assert len({seed for scenario, seed in partitions}) == len(partitions), "Adjacent same-seed episodes cross sets"
    train = json.loads(receipts[("village-hunger", 9902)][0])
    holdout = json.loads(receipts[("village-hunger", 9904)][0])
    comparison = learning_content_comparison(train, holdout)
    if evidence_dir:
        Path(evidence_dir, "learning", "holdout-content-comparison.json").write_text(json.dumps(comparison, sort_keys=True, indent=2) + "\n")
    assert comparison["holdoutNovelDecisionOccurrences"] > 0 and comparison["holdoutNovelObservationPatterns"] > 0, \
        "A different seed alone supplied no behavioral holdout novelty"
    assert comparison["sameNpcTickTrustChanges"] > 0 and comparison["sameNpcTickGratitudeChanges"] > 0
    assert comparison["sameNpcTickLegalMaskChanges"] > 0
    assert comparison["holdoutNovelLabelledContexts"] > 0 and comparison["holdoutOutcomesInNovelContexts"] > 0, \
        "Holdout novelty must include actual outcome-joined contexts, not just unlabelled observations"
    assert comparison["holdoutNovelOutcomeOccurrencesWithinTrainTickRange"] > 0, \
        "Additional holdout duration alone must not explain all labelled novelty"
    print("Holdout content comparison:", json.dumps(comparison, sort_keys=True))
    if evidence_dir:
        frozen = {
            "schema": "ashen.learning-dataset-freeze.v2", "sourceRevision": revision, "sourceBinding": "BUILD_DECLARED",
            "scope": "MANAGED_CORE_REPLAY", "binarySha256": train["binarySha256"],
            "replayProtocol": train["replayProtocol"], "splitDigest": train["splitDigest"],
            "metricsContract": train["metricsContract"], "trainingExecuted": False, "groups": []
        }
        for scenario, seed, partition in groups:
            receipt, _, digest = receipts[(scenario, seed)]
            item = json.loads(receipt)
            assert item["binarySha256"] == train["binarySha256"] and item["splitDigest"] == train["splitDigest"]
            assert item["sourceRevision"] == revision and item["replayProtocol"] == train["replayProtocol"]
            frozen["groups"].append({"scenario": scenario, "seed": seed, "partition": partition,
                "inputVariant": item["inputVariant"], "inputSha256": item["inputSha256"],
                "scenarioTickBudget": item["scenarioTickBudget"],
                "datasetSha256": item["dataset"]["sha256"], "receiptSha256": digest})
        payload = (json.dumps(frozen, sort_keys=True, indent=2) + "\n").encode()
        Path(evidence_dir, "learning", "dataset-freeze.json").write_bytes(payload)
        Path(evidence_dir, "learning", "dataset-freeze.sha256").write_text(hashlib.sha256(payload).hexdigest() + "  dataset-freeze.json\n")

    # Tampered receipts are isolated fixtures. A matching self-computed digest is insufficient: each must fail fresh replay.
    first, original, digest = receipts[("hunter-follow-wait", 9903)]
    def encoded(item):
        text = json.dumps(item, separators=(",", ":"))
        for character in "<>&'+":
            text = text.replace(character, "\\u" + format(ord(character), "04X"))
        return (text + "\n").encode()
    assert encoded(json.loads(first)) == first, "Hostile mutations must preserve the real producer's JSON encoding"
    run("verify-learning", original, "0" * 64, expected=2, error="Learning receipt digest differs")
    mutations = {
        "foreign-revision": lambda item: item.update(sourceRevision="f" * 40),
        "foreign-binary": lambda item: item.update(binarySha256="0" * 64),
        "missing-origin": lambda item: item.pop("inputSha256"),
        "changed-world": lambda item: item.update(worldHash="0" * 16),
        "counterfactual-label": lambda item: item["utilityShadow"].update(outcomeLabels="success"),
        "late-wrong-action": lambda item: item["delayedOutcomes"][0].update(action="Wait"),
        "duplicate-settlement": lambda item: item["delayedOutcomes"].append(dict(item["delayedOutcomes"][0])),
        "foreign-event": lambda item: item["delayedOutcomes"][0].update(CanonicalEventId=99999),
        "wrong-target": lambda item: item["delayedOutcomes"][0].update(TargetId="hunter"),
        "split-overlap": lambda item: item.update(splitCanonical=item["splitCanonical"] + "18:hunter-follow-wait4:99035:Train\n"),
        "dataset-tampering": lambda item: item["dataset"].update(canonical=item["dataset"]["canonical"].replace("320", "321", 1)),
    }
    for label, change in mutations.items():
        altered = json.loads(first)
        change(altered)
        # Recompute the altered public digest fields too. Only an independent real replay can establish origin.
        altered["splitDigest"] = hashlib.sha256(altered["splitCanonical"].encode()).hexdigest()
        altered["dataset"]["sha256"] = hashlib.sha256(altered["dataset"]["canonical"].encode()).hexdigest()
        hostile = encoded(altered)
        assert hostile != first, label
        original.write_bytes(hostile)
        run("verify-learning", original, hashlib.sha256(hostile).hexdigest(), expected=2,
            error="Learning receipt disagrees with an independently executed Core replay")
        print("Rejected synthetic learning receipt:", label)
    original.write_bytes(b"not-json\n")
    run("verify-learning", original, hashlib.sha256(original.read_bytes()).hexdigest(), expected=2,
        error="Learning receipt is missing valid required provenance")
    with original.open("wb") as oversized:
        oversized.truncate(64 * 1024 * 1024 + 1)
    run("verify-learning", original, "0" * 64, expected=2, error="Learning receipt exceeds the 64 MiB limit")
    original.write_bytes(first)
    run("observe-learning", "village-hunger", "9903", expected=2, error="absent from the frozen replay protocol")
    run("observe-learning", "unknown", "9902", expected=2, error="absent from the frozen replay protocol")
    run("observe-learning", "village-hunger", "09902", expected=2, error="canonical unsigned seed")
    print("Verified grouped split, canonical schema, actual metrics and self-consistent hostile learning receipts.")


def inspect_observed(run, original, digest, data, revision):
    """Independent CLI contract checks; hostile receipts are test inputs, never runtime evidence."""
    def inspect(*args, expected=0, pin=digest, error=None):
        return run("inspect-camp", original, pin, *args, expected=expected, error=error)

    exported = inspect("export")
    assert exported == inspect("export"), "Observed graph bytes changed across independent replays"
    result = json.loads(exported)
    assert result["Contract"] == "ashen.observed-knowledge-graph.v1"
    assert result["Scope"] == "MANAGED_CORE_REPLAY" and result["SourceBinding"] == "BUILD_DECLARED"
    assert result["SourceRevision"] == revision and result["ReceiptSha256"] == digest
    assert result["BinarySha256"] == data["binarySha256"]
    nodes, edges = result["Result"]["Nodes"], result["Result"]["Edges"]
    ids = [node["Id"] for node in nodes]
    assert ids == sorted(set(ids)) and len(nodes) > 10
    assert edges == sorted(edges, key=lambda e: (e["FromId"], e["Relation"], e["ToId"]))
    for record in [*nodes, *edges]:
        assert record["CanonicalOwner"] and record["SourceRef"] and record["ProofRef"]
        assert record["SourceRevision"] == revision and record["ReceiptSha256"] == digest
        assert record["ProofType"] and record["ValidationStatus"]
        assert "Tick" in record and "Sequence" in record
    assert all(edge["FromId"] in ids and edge["ToId"] in ids for edge in edges)
    # Independently recompute the documented canonical JSON digest without a tool hash helper.
    canonical = {key: result[key] for key in (
        "Contract", "SourceRevision", "SourceBinding", "Scope", "ReceiptSha256", "BinarySha256", "SourceGraphDigest")}
    canonical.update(Nodes=nodes, Edges=edges)
    encoded = json.dumps(canonical, ensure_ascii=False, sort_keys=True, separators=(",", ":")).encode()
    assert hashlib.sha256(encoded).hexdigest() == result["Digest"]

    action = "action:" + str(data["action"]["Id"])
    event = "event:" + str(data["action"]["Id"])
    npc = "npc:" + data["report"]["Knower"]
    dialogue = "dialogue:" + data["greeting"]["dialogueId"]
    decision = "decision:" + data["report"]["Knower"] + ":" + str(data["controller"]["EvaluatedTick"])
    for target in (npc, dialogue, "quest:" + data["campChoice"]["Context"]):
        answer = json.loads(inspect("why", action, target))["Result"]
        assert answer["Status"] == "VERIFIED" and answer["Nodes"][0] == action and answer["Nodes"][-1] == target
        assert len(answer["Edges"]) == len(answer["Nodes"]) - 1
        assert all(edge["ValidationStatus"] == "VERIFIED" for edge in answer["Edges"])
    assert event in json.loads(inspect("dependents", action))["Result"]
    for target in (decision, "projection:unity.npc-result", "npc:unwitnessed"):
        answer = json.loads(inspect("why", action, target))["Result"]
        assert answer["Status"] == "UNVERIFIED" and not answer["Nodes"] and not answer["Edges"]
    unknown = json.loads(inspect("unverified"))["Result"]
    assert {edge["Relation"] for edge in unknown} == {"causal-effect-on-controller-choice", "displayed-by"}
    assert all(edge["ValidationStatus"] == "UNVERIFIED" for edge in unknown)
    assert all(edge["ValidationStatus"] == "VERIFIED" for edge in edges if edge not in unknown)

    controller = data["controller"]
    assert controller["prioritiesReproduced"] and controller["selectedActionLegal"]
    assert controller["causalLinkToDonation"] == data["unityDisplay"] == "UNVERIFIED"
    chosen = next(row for row in controller["priorities"] if row["Action"] == controller["action"])
    assert chosen["Legal"] and chosen["Value"] == controller["score"]
    assert controller["EvaluatedTick"] <= controller["LastTick"] <= data["ticks"]
    assert controller["reason"] in ("highest-utility", "minimum-duration", "hysteresis")
    assert controller["observations"] and controller["legalActions"]
    inspect("export", pin="0" * 64, expected=2)
    inspect("why", action, expected=2)
    inspect("unknown-command", expected=2)

    original_bytes = original.read_bytes()
    # Preserve the producer's actual JSON encoding. Otherwise a reformat alone
    # could explain the failed byte comparison and conceal ineffective mutations.
    def receipt_bytes(item):
        text = json.dumps(item, separators=(",", ":"))
        for character in "<>&'+":
            text = text.replace(character, "\\u" + format(ord(character), "04X"))
        return (text + "\n").encode()
    assert receipt_bytes(json.loads(original_bytes)) == original_bytes
    mutations = {
        "foreign-revision": lambda item: item.update(sourceRevision="f" * 40),
        "foreign-binary": lambda item: item.update(binarySha256="0" * 64),
        "future-report": lambda item: item["report"].update(LearnedTick=item["ticks"] + 1),
        "orphan-source": lambda item: item["report"].update(SourceSequence=999999),
        "self-parent": lambda item: item["campChoice"].update(CauseEventId=item["campChoice"]["Id"]),
        "missing-action": lambda item: item.pop("action"),
        "missing-witness": lambda item: item.pop("witness"),
        "missing-encounter-report": lambda item: item.pop("report"),
        "controller-choice": lambda item: item["controller"].update(action="Attack"),
        "controller-mask": lambda item: item["controller"].update(legalActions=0),
        "dialogue-substitution": lambda item: item["greeting"].update(dialogueId="ashen.forged"),
        "orphan-edge": lambda item: item["edges"][0].update(to="event:missing"),
        "cyclic-edge": lambda item: item["edges"][0].update(to=item["edges"][0]["from"]),
    }
    for label, change in mutations.items():
        altered = json.loads(original_bytes)
        change(altered)
        hostile = receipt_bytes(altered)
        assert hostile != original_bytes, label
        original.write_bytes(hostile)
        pin = hashlib.sha256(hostile).hexdigest()
        inspect("export", pin=pin, expected=2,
                error="Receipt disagrees with an independently executed Core replay")
        print("Rejected self-consistent hostile receipt:", label)
    oversized = original_bytes + b" " * (65537 - len(original_bytes))
    original.write_bytes(oversized)
    inspect("export", pin=hashlib.sha256(oversized).hexdigest(), expected=2, error="Receipt exceeds the pilot limit")
    original.write_bytes(original_bytes)
    assert inspect("export") == exported and original.read_bytes() == original_bytes
    return exported


def main(dll, evidence_dir=None):
    revision = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
    road = Path("Tests/CoreVerification/Fixtures/road-before-meeting-NMF1.txt")
    journey = Path("docs/evidence/worldforge-pilot-20261115/restored/journey-pilot-test-save.txt")
    folder = Path("Assets/Resources/ARE/JourneyMaps")
    maps = [folder / name for name in ("Wald_v1_731904.bytes", "Wald_v1_731905.bytes")]

    def run(save, *args, sha=revision, expected=0, error=None, managed_heap_limit=None):
        environment = None
        if managed_heap_limit is not None:
            environment = dict(os.environ, DOTNET_GCHeapHardLimit=managed_heap_limit)
        result = subprocess.run(["dotnet", dll, sha, save, *args], capture_output=True, env=environment)
        if result.returncode != expected:
            raise RuntimeError(result.stderr.decode() or f"Unexpected exit {result.returncode}: {args}")
        if error is not None:
            assert error in result.stderr.decode(), result.stderr.decode()
        if expected != 0:
            print("Expected CLI rejection:", result.stderr.decode().strip())
        return result.stdout

    before = hashlib.sha256(road.read_bytes()).digest()
    export = run(road, "export")
    assert run(road, "export") == export
    graph = json.loads(export)
    assert graph["SourceRevision"] == revision and graph["Proof"] == "SOURCE_ONLY"
    edges = graph["Result"]["Edges"]
    assert edges and all(edge["ValidationStatus"] == "SOURCE_ONLY" for edge in edges)
    origin, target = edges[0]["FromId"], edges[0]["ToId"]
    assert target in json.loads(run(road, "dependents", origin))["Result"]
    assert json.loads(run(road, "why", origin, target))["Result"] == [origin, target]
    assert json.loads(run(road, "unverified"))["Result"] == edges
    assert json.loads(run(road, "why", "npc:missing", target))["Result"] == []
    assert hashlib.sha256(road.read_bytes()).digest() == before
    run(road, "export", sha="0" * 40, expected=2)
    run(journey, "export", expected=2)
    assert json.loads(run(journey, "export", "--map", *maps))["SourceRevision"] == revision
    regional = Path("Assets/Resources/ARE/RegionalMaps")
    regional_maps = [regional / name for name in ("region.aschenstrasse.v1.bytes", "region.alte-muehle.v1.bytes")]
    assert run(road, "export", "--map", *maps, *regional_maps) == export
    run(road, "export", "--map", *maps, regional_maps[0], expected=2)
    callers = json.loads(run("callers", "AreArpg.Core.SocialLedger.DonateCampRation"))
    assert any(row["Caller"] == "M:AreArpg.Core.ArenaSimulation.DonateCampRation" and
               row["Callee"] == "M:AreArpg.Core.SocialLedger.DonateCampRation(System.Int32)"
               for row in callers["CallSites"])
    run("callers", "AreArpg.Core.Unknown.NoSuchMethod", expected=2)
    with tempfile.TemporaryDirectory() as scratch:
        inspect_learning(run, scratch, evidence_dir, revision)
        receipt = run("observe-camp")
        digest = hashlib.sha256(receipt).hexdigest()
        data = json.loads(receipt)
        assert data["scope"] == "MANAGED_CORE_REPLAY" and data["coldReloadSameBytes"]
        assert data["action"]["Id"] == data["campChoice"]["CauseEventId"] == data["greeting"]["ChronicleEventId"]
        assert data["witness"]["Sequence"] == data["report"]["SourceSequence"]
        original = Path(scratch, "receipt.json")
        original.write_bytes(receipt)
        readback = run("verify-camp", original, digest)
        assert json.loads(readback)["receiptSha256"] == digest
        observed = inspect_observed(run, original, digest, data, revision)
        run("verify-camp", original, "0" * 64, expected=2)
        # Even a self-consistent digest cannot authenticate a changed world hash.
        changed = receipt.replace(data["worldHash"].encode(), b"0000000000000000", 1)
        original.write_bytes(changed)
        run("verify-camp", original, hashlib.sha256(changed).hexdigest(), expected=2)
        if evidence_dir:
            target = Path(evidence_dir)
            target.mkdir(exist_ok=True, parents=True)
            (target / "camp-replay.json").write_bytes(receipt)
            (target / "camp-replay.sha256").write_text(digest + "  camp-replay.json\n")
            (target / "camp-readback.json").write_bytes(readback)
            (target / "camp-observed-graph.json").write_bytes(observed)
    print("Verified static call sites, revision, save queries, cold reload and independent camp replay.")


if __name__ == "__main__":
    main(*sys.argv[1:])
