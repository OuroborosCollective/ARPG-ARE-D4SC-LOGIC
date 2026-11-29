"""Exercise the read-only CLI on historical game saves using the current Git revision."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile


def main(dll, evidence_dir=None):
    revision = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
    road = Path("Tests/CoreVerification/Fixtures/road-before-meeting-NMF1.txt")
    journey = Path("docs/evidence/worldforge-pilot-20261115/restored/journey-pilot-test-save.txt")
    folder = Path("Assets/Resources/ARE/JourneyMaps")
    maps = [folder / name for name in ("Wald_v1_731904.bytes", "Wald_v1_731905.bytes")]

    def run(save, *args, sha=revision, expected=0):
        result = subprocess.run(["dotnet", dll, sha, save, *args], capture_output=True)
        if result.returncode != expected:
            raise RuntimeError(result.stderr.decode() or f"Unexpected exit {result.returncode}: {args}")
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
    print("Verified static call sites, revision, save queries, cold reload and independent camp replay.")


if __name__ == "__main__":
    main(*sys.argv[1:])
