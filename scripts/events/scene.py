"""Extract the actual village and crypt verdicts from Unity PlayMode artifacts."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import xml.etree.ElementTree as ET

areas = {"DressedCryptFacesItsWallsInwardKeepsTheLaneFreeAndStaysPassive": "Crypt",
         "VillageArtAndVillagersStandOnTheVisibleGround": "Village",
         "PrivateVillageNpcFallbackFeetTouchTheGround": "Village"}
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("artifact_dir", type=Path, help="the single attempt directory accepted by validation")
args = parser.parse_args()

# Match the result file selected by the PlayMode validator for this attempt.
paths = sorted(args.artifact_dir.rglob("playmode-results.xml"))
if len(paths) != 1:
    parser.exit(1, f"Expected exactly one playmode-results.xml, found {len(paths)}.\n")
path = paths[0]
data = path.read_bytes()
root = ET.fromstring(data)
digest = hashlib.sha256(data).hexdigest()
cases = []
for test in root.iter("test-case"):
    if test.get("methodname") in areas and (test.get("classname") or "").endswith(".EntryJourneyRuntimeTests"):
        cases.append(dict(scene=areas[test.get("methodname")], test=test.get("methodname"), result=test.get("result"),
                          message=test.findtext("failure/message"), xml=str(path), sha256=digest))
report = dict(name="ashen.scene.reviewed", sourceSha=os.environ["SOURCE_SHA"],
              run=os.environ["GITHUB_RUN_ID"], attempt=os.environ["GITHUB_RUN_ATTEMPT"], cases=cases)
Path("scene-readback.json").write_text(json.dumps(report, indent=2))
missing = set(areas) - {c["test"] for c in cases}
failed = [c for c in cases if c["result"] not in {"Passed", "Skipped"}]
if missing or failed:
    raise SystemExit("Scene verification incomplete or failed. Inspect scene-readback.json")
skipped = [c["test"] for c in cases if c["result"] == "Skipped"]
if skipped:
    print("::warning::Private scene checks skipped and remain unverified: " + ", ".join(sorted(skipped)))
