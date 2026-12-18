"""Extract scene and hero animation verdicts from Unity PlayMode artifacts."""
import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import xml.etree.ElementTree as ET

areas = {"CryptLeadsToVillageAndResumesItsCheckpoint": "Entry journey checkpoint",
         "DressedCryptFacesItsWallsInwardKeepsTheLaneFreeAndStaysPassive": "Crypt",
         "VillageArtAndVillagersStandOnTheVisibleGround": "Village",
         "PrivateVillageNpcFallbackFeetTouchTheGround": "Village",
         "ArmedRunKeepsTheReviewedGrip": "Hero animation",
         "StrikeReleasesGripAndResumesRunning": "Hero animation",
         "StrikeGuardAndDodgeShowTheHerosOwnClipsWithoutForeignCaptures": "Hero animation",
         "RoadBearReactsToHitsOptically": "Road bear encounter",
         "HuntedHunterStandsVisiblyOnTheAschestrasse": "Road bear encounter",
         "HunterBearRescuePersistsAndProjectsReviewedAnimations": "Road bear encounter",
         "TheBrennerhofShowsGroundUnderEveryPlaceTheHeroCanReach": "Brennerhof"}
NON_EXECUTABLE_RUNSTATES = {"Ignored", "NotRunnable", "Skipped"}
NUNIT_SKIP_LABELS = {"Ignored", "Explicit"}
NUNIT_ACCEPTABLE_ASSERTION_RESULTS = {"Passed", "Warning"}
NUNIT_BAD_ASSERTION_RESULTS = {"Failed", "Error", "Inconclusive"}
NUNIT_FAILURE_LABELS = {"Error", "Cancelled", "Invalid"}
NUNIT_EVIDENCE_ATTRIBUTES = {
    "result", "runstate", "label", "total", "passed", "failed", "inconclusive", "skipped",
    "id", "name", "fullname",
}
SCENE_IDENTITY_ATTRIBUTES = {
    "test-suite": {"type", "classname"},
    "test-case": {"classname", "methodname"},
}
fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
methods_by_fullname = {f"{fixture}.{method}": method for method in areas}
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("artifact_dir", type=Path, help="the single attempt directory accepted by validation")
args = parser.parse_args()

cases = []
source_sha = os.environ.get("SOURCE_SHA", "")
report = dict(name="ashen.scene.reviewed", sourceSha=None,
              run=None, attempt=None, cases=cases)
report_path = Path("scene-readback.json")


def reject(problems):
    report.update(status="failed", problems=problems)
    report_path.write_text(json.dumps(report, indent=2))
    raise SystemExit("Scene verification incomplete or failed (" + "; ".join(problems) +
                     "). Inspect scene-readback.json")


if not re.fullmatch(r"[0-9a-f]{40}", source_sha):
    reject(["SOURCE_SHA must be a full 40-character lowercase Git commit SHA."])
report["sourceSha"] = source_sha

# GitHub supplies both values as positive decimal identifiers. Keep them as
# strings in the receipt, rejecting missing or malformed values before XML I/O.
problems = []
for variable, field in (("GITHUB_RUN_ID", "run"), ("GITHUB_RUN_ATTEMPT", "attempt")):
    value = os.environ.get(variable, "")
    if re.fullmatch(r"[1-9][0-9]*", value):
        report[field] = value
    else:
        problems.append(f"{variable} must be a positive decimal integer.")
if problems:
    reject(problems)


def reject_summary(aggregate, message):
    name = aggregate.get("fullname") or aggregate.get("name") or ""
    reject([f"NUnit {aggregate.tag} {name!r} {message}"])


def read_count(aggregate, counter, raw):
    try:
        if (raw.isascii() and raw.isdecimal()) or re.fullmatch(r"[+-]?[0-9]+", raw.strip()):
            return int(raw)
    except ValueError:
        pass  # Python can reject excessively long decimal strings.
    reject_summary(aggregate, f"has invalid {counter} count {raw!r}")


def check_passing_case(test, name=None):
    runstate = test.get("runstate", "")
    if runstate.strip() in NON_EXECUTABLE_RUNSTATES:
        reject([f"NUnit test-case {name if name is not None else case_identity(test)!r} "
                f"reported Passed with runstate {runstate!r}"])
    label = test.get("label", "")
    if label.strip() in NUNIT_SKIP_LABELS:
        reject([f"NUnit test-case {name if name is not None else case_identity(test)!r} "
                f"reported Passed with skip label {label!r}"])


def case_identity(test):
    return test.get("fullname") or test.get("name") or test.get("id") or ""


def fixture_identities(suite):
    identities = frozenset(identity for attr in ("classname", "fullname")
                           if (identity := suite.get(attr, "").strip()))
    if identities:
        return identities
    # A display name can differ when a qualified identity is present.
    # Without one, a supplied fixture name must still agree with the scene.
    name = suite.get("name", "").strip()
    if name == fixture.rpartition(".")[2]:
        name = fixture
    return frozenset({name}) if name else frozenset()


def scan_error(error):
    if isinstance(error, FileNotFoundError) and error.filename == os.fspath(args.artifact_dir):
        return
    report["artifactDir"] = str(args.artifact_dir)
    reject([f"Cannot scan NUnit PlayMode artifact directory: {error}"])


# Like the validator, only read evidence from the selected attempt.
if args.artifact_dir.is_symlink():
    report["artifactDir"] = str(args.artifact_dir)
    reject(["PlayMode attempt directory must not be a symbolic link."])

# Match the validator: an incomplete scan cannot establish that the result is unique.
paths = []
result_name = "playmode-results.xml"
for directory, subdirectories, files in os.walk(args.artifact_dir, onerror=scan_error):
    for entries in (subdirectories, files):
        paths.extend(Path(directory) / name for name in entries if os.path.normcase(name) == result_name)
if len(paths) != 1:
    report["artifactDir"] = str(args.artifact_dir)
    reject([f"Expected exactly one playmode-results.xml, found {len(paths)}."])
path = paths[0]
try:
    if not stat.S_ISREG(path.lstat().st_mode):
        report["xml"] = str(path)
        reject([f"Cannot read NUnit PlayMode XML: expected a regular file for {path}"])
    data = path.read_bytes()
except OSError as error:
    report["xml"] = str(path)
    reject([f"Cannot read NUnit PlayMode XML: {error}"])
source = dict(xml=str(path), sha256=hashlib.sha256(data).hexdigest())
report.update(source)


try:
    root = ET.fromstring(data)
except (ET.ParseError, LookupError, ValueError):
    reject(["malformed NUnit XML"])
if root.tag != "test-run":
    reject(["expected NUnit test-run root"])

# Keep independent artifact readbacks consistent with the PlayMode validator.
result_ids = {}
enclosing_fixtures = {}
no_fixture = frozenset()
result_tags = {"test-run", "test-suite", "test-case"}
namespaced_result_tags = result_tags | {"failure", "assertions", "assertion"}
evidence_by_tag = {tag: NUNIT_EVIDENCE_ATTRIBUTES | SCENE_IDENTITY_ATTRIBUTES.get(tag, set())
                   for tag in result_tags}
result_nodes = []
aggregates = []
test_cases = []
cases_without_ids = []
has_failure_record = False
for parent in root.iter():
    # ElementTree would otherwise leave these nodes out of NUnit validation.
    if parent.tag.startswith("{") and parent.tag.rsplit("}", 1)[1] in namespaced_result_tags:
        reject([f"unexpected namespaced NUnit element {parent.tag!r}"])
    # A failing assertion remains evidence even outside the usual container.
    if parent.tag == "assertion":
        if any(attr.startswith("{") and attr.rsplit("}", 1)[1] == "result"
               for attr in parent.attrib):
            reject(["unexpected namespaced NUnit assertion result"])
        verdict = parent.get("result", "").strip()
        if verdict in NUNIT_BAD_ASSERTION_RESULTS:
            reject([f"NUnit assertion reported {verdict}"])
        if verdict not in NUNIT_ACCEPTABLE_ASSERTION_RESULTS:
            reject([f"invalid NUnit assertion result {verdict!r}"])
    if parent.tag in result_tags:
        result_nodes.append(parent)
        if parent.tag == "test-case":
            test_cases.append(parent)
        else:
            aggregates.append(parent)
        for attribute in parent.attrib:
            if attribute.startswith("{") and attribute.rsplit("}", 1)[1] in evidence_by_tag[parent.tag]:
                reject([f"unexpected namespaced NUnit attribute {attribute!r} on {parent.tag}"])
    elif parent.tag == "failure":
        has_failure_record = True
    if parent.tag in {"test-suite", "test-case"}:
        result_id = parent.get("id", "").strip()
        if result_id:
            previous_tag = result_ids.get(result_id)
            if previous_tag is not None:
                kind = parent.tag if parent.tag == previous_tag else "suite/case"
                reject([f"duplicate NUnit {kind} ID {result_id!r}"])
            result_ids[result_id] = parent.tag
        elif parent.tag == "test-case":
            cases_without_ids.append(parent)
    # ElementTree visits parents first. A closer TestFixture replaces the
    # enclosing identity only when it actually supplies an identity.
    if parent.tag == "test-suite":
        identities = enclosing_fixtures.get(parent, no_fixture)
        if parent.get("type", "").strip() == "TestFixture":
            identities = fixture_identities(parent) or identities
    else:
        identities = no_fixture
    for child in parent:
        if identities and child.tag in {"test-suite", "test-case"}:
            enclosing_fixtures[child] = identities
        if child.tag == "test-run" or (
            child.tag in {"test-suite", "test-case"}
            and parent.tag not in {"test-run", "test-suite"}
        ):
            reject([f"unexpected NUnit result node {child.tag!r} under {parent.tag!r}"])

# Count the complete NUnit tree once, including cases outside the scene selection.
case_counts = {}
for aggregate in reversed(aggregates):
    total = passed = skipped = 0
    for child in aggregate:
        if child.tag == "test-case":
            total += 1
            result = child.get("result")
            passed += result == "Passed"
            skipped += result == "Skipped"
        elif child.tag == "test-suite":
            child_total, child_passed, child_skipped = case_counts[child]
            total += child_total
            passed += child_passed
            skipped += child_skipped
    case_counts[aggregate] = total, passed, skipped

for aggregate in aggregates:
    runstate = aggregate.get("runstate", "")
    total, passed, skipped = case_counts[aggregate]
    if runstate.strip() in NON_EXECUTABLE_RUNSTATES and passed:
        reject_summary(aggregate, f"has passed tests with runstate {runstate!r}")

    # An aggregate can record a failure independently of its scene cases.
    for counter in ("failed", "inconclusive"):
        count = aggregate.get(counter, "0")
        # Missing counters and the ordinary NUnit zero need no numeric parsing.
        if count != "0" and read_count(aggregate, counter, count) != 0:
            reject_summary(aggregate, f"reported {counter}={count}")

    # Some NUnit results omit summary counters; verify each one that is present.
    for counter, expected in (("total", total), ("passed", passed), ("skipped", skipped)):
        count = aggregate.get(counter)
        # As in the PlayMode validator, exact matches need no numeric parsing.
        if count is None or count == str(expected):
            continue
        value = read_count(aggregate, counter, count)
        if value != expected:
            reject_summary(aggregate, f"counts do not match its test cases: "
                                      f"{counter}={value}, expected {expected}")

    # A suite can fail during teardown after all of its individual cases pass.
    result = aggregate.get("result")
    if result is not None:
        status, _, result_label = result.partition(":")
        if status not in {"Passed", "Skipped"}:
            reject_summary(aggregate, f"reported invalid result {result!r}")
        if status == "Passed":
            for label in (result_label, aggregate.get("label", "")):
                if label.strip() in NUNIT_SKIP_LABELS:
                    reject_summary(aggregate, f"reported Passed with skip label {label!r}")
        elif passed and not skipped:
            # An empty skipped child suite can propagate its status without adding a test case.
            if not any(child.tag == "test-suite" and child.get("result", "").partition(":")[0] == "Skipped"
                       for child in aggregate):
                reject_summary(aggregate, f"reported {result!r} but contains no skipped tests or suites")


conflicting = set()
unselected = []
for test in test_cases:
    method = test.get("methodname")
    fullname = test.get("fullname")
    classname = test.get("classname", "")
    identities = enclosing_fixtures.get(test, no_fixture)
    # Match the fallback identity comparison below when looking for conflicts.
    fullname_method = methods_by_fullname.get((fullname or "").strip())
    if method not in areas or classname != fixture:
        if fullname_method is not None:
            conflicting.add(fullname_method)
        # Normalize only to detect conflicts. Only exact class and method names
        # can supply a scene verdict.
        if classname.strip() == fixture or fixture in identities:
            for candidate in ((method or "").strip(), test.get("name", "").strip()):
                if candidate in areas:
                    conflicting.add(candidate)
        unselected.append(test)
        continue
    name = test.get("name")
    # These scene checks are non-parameterized and have no custom NUnit names.
    # Legacy XML may omit either name, but supplied names must agree.
    if ((fullname is not None and fullname != f"{fixture}.{method}")
            or (name is not None and name != method)
            or identities - {fixture}):
        conflicting.add(method)
        if fullname_method is not None:
            conflicting.add(fullname_method)
        continue
    result = test.get("result")
    if result == "Passed":
        check_passing_case(test, method)
    message_path = "reason/message" if result == "Skipped" else "failure/message"
    cases.append(dict(scene=areas[method], test=method, result=result,
                      message=test.findtext(message_path), **source))
counts = Counter(c["test"] for c in cases)
missing = sorted(set(areas) - counts.keys())
duplicates = sorted(name for name, count in counts.items() if count > 1)
failed = sorted({c["test"] for c in cases if c["result"] not in {"Passed", "Skipped"}})
problems = [f"{label}: {', '.join(names)}" for label, names in
            (("conflicting identity", sorted(conflicting)), ("missing", missing),
             ("duplicate", duplicates), ("failed", failed)) if names]
skipped = [c["test"] for c in cases if c["result"] == "Skipped"]
if problems:
    reject(problems)
# Preserve case diagnostics above, but never verify an artifact with an explicit failure.
if has_failure_record:
    reject(["NUnit result contains an explicit failure record"])
# Match the PlayMode validator's fallback identity across the entire artifact.
fullnames_without_ids = set()
for test in cases_without_ids:
    fullname = test.get("fullname", "").strip()
    if fullname:
        if fullname in fullnames_without_ids:
            reject([f"duplicate NUnit test-case full name {fullname!r} without IDs"])
        fullnames_without_ids.add(fullname)
# Selected cases already have a recognized fixture and method identity.
for test in unselected:
    if not (test.get("id", "").strip() or test.get("name", "").strip()
            or test.get("fullname", "").strip()):
        reject(["NUnit test-case has no test identity (id, name or fullname)"])
    result = test.get("result")
    if result not in {"Passed", "Skipped"}:
        reject([f"NUnit test-case {case_identity(test)!r} reported invalid result {result!r}"])
    if result == "Passed":
        check_passing_case(test)
# Keep scene diagnostics, but never verify a known failure label on a result node.
for element in result_nodes:
    # NUnit treats NotRunnable as Invalid even if a report lists the node as skipped.
    runstate = element.get("runstate", "")
    if runstate.strip() == "NotRunnable":
        name = (element.get("fullname") or element.get("name") or element.get("id")
                or element.get("methodname") or "")
        reject([f"NUnit {element.tag} {name!r} reported invalid runstate {runstate!r}"])
    label_attribute = element.get("label", "")
    # Case results are already checked as exactly Passed or Skipped.
    if element.tag == "test-case":
        if not label_attribute:
            continue
        raw_labels = (label_attribute,)
    else:
        raw_labels = (label_attribute, element.get("result", "").partition(":")[2])
    for raw_label in raw_labels:
        label = raw_label.strip()
        if label in NUNIT_FAILURE_LABELS:
            name = element.get("fullname") or element.get("name") or element.get("id") or ""
            reject([f"NUnit {element.tag} {name!r} reported failure label {label!r}"])
report["status"] = "unverified" if skipped else "verified"
report_path.write_text(json.dumps(report, indent=2))
if skipped:
    print("::warning::Private scene checks skipped and remain unverified: " + ", ".join(sorted(skipped)))
