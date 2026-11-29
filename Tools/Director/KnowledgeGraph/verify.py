"""Exercise the read-only CLI on historical game saves using the current Git revision."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys


def main(dll):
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
    print("Verified revision, stable export, three graph queries, save bytes and authored journey maps.")


if __name__ == "__main__":
    main(sys.argv[1])
