import hashlib
import shutil
import xml.etree.ElementTree as ET
from pathlib import Path

runner = Path("/var/lib/unityarpg/.local/share/are-arpg/serach-aschenvogt-spiel-20261202")
output = Path(".sdlc/runs/ASHEN-103/artifacts/mobile/verification")
images = Path("/tmp/OuroborosCollective/ARE Ashen Crypt/AshenCryptMansion")
checks = {
    "ashen103-mob001-mansion-final": [
        ("BothBrickSlotsBindTheAcquiredNormalMap", "Passed"),
        ("WalkToTheMansionRestartAtTheEntranceAndReturnToTheVillage", "Failed"),
    ],
    "ashen103-mob001-brick-red": [("BothBrickSlotsBindTheAcquiredNormalMap", "Failed")],
}

def preserve(source, destination):
    if destination.exists():
        assert destination.read_bytes() == source.read_bytes(), destination
    else:
        shutil.copy2(source, destination)
    print(destination.name, hashlib.sha256(destination.read_bytes()).hexdigest(), destination.stat().st_size)

for label, expected in checks.items():
    xml = runner / (label + ".xml")
    assert xml.stat().st_mtime_ns >= (runner / (label + ".auftrag")).stat().st_mtime_ns
    cases = [(t.get("name"), t.get("result")) for t in ET.parse(xml).iter("test-case")]
    assert cases == expected, cases
    preserve(xml, output / xml.name)

label = "ashen103-mob001-mansion-final"
start = (runner / (label + ".auftrag")).stat().st_mtime_ns
end = (runner / (label + ".xml")).stat().st_mtime_ns
next_run = (runner / "ashen103-mob001-mansion-slots.auftrag").stat().st_mtime_ns
for name in ["vorplatz-ohne-ziegelnormalen.jpg", "spielkamera.jpg", "vorplatz-augensicht.jpg"]:
    source = images / name
    if start <= source.stat().st_mtime_ns <= end:
        preserve(source, output / ("final-" + name))
    else:
        print(name, "working copy overwritten by later run; excluded from full-size final evidence")
    small = source.with_name(source.stem + "-small.jpg")
    assert end < small.stat().st_mtime_ns < next_run
    preserve(small, output / ("final-" + small.name))
assert (output / "final-vorplatz-augensicht-small.jpg").read_bytes() == (output / "final-vorplatz-ohne-ziegelnormalen-small.jpg").read_bytes()
