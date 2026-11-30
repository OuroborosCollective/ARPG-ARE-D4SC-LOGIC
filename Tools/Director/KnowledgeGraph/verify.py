"""Exercise the read-only CLI on historical game saves using the current Git revision."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile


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

    def run(save, *args, sha=revision, expected=0, error=None):
        result = subprocess.run(["dotnet", dll, sha, save, *args], capture_output=True)
        if result.returncode != expected:
            raise RuntimeError(result.stderr.decode() or f"Unexpected exit {result.returncode}: {args}")
        if error is not None:
            assert error in result.stderr.decode(), result.stderr.decode()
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
