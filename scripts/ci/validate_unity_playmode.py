#!/usr/bin/env python3
"""Validate a GameCI PlayMode result before tolerating an action cleanup failure.

The GameCI action can return non-zero after Unity has completed a valid test run
because the entitlement-based Personal license has no classic ULF serial to
return. This validator never turns failed Unity tests green: it requires a
fresh NUnit XML whose test cases match the summary, with at least one passing
test, no failed/inconclusive results, known failure labels or explicit failure records. Each case must
identify a test by ID, name or full name. Cases without IDs must not repeat
the same full name. The log
and XML must be regular files in the same artifact directory. The attempt
directory itself must not be a symbolic link. The log must contain
UTF-8 text beyond whitespace and byte order marks (BOMs), with no NUL bytes,
Unity failure verdict or truncated final test-run exit line.
When the action failed, it also requires Unity's successful test-run exit marker.
"""
from __future__ import annotations

import argparse
from collections import Counter
import json
import os
import re
import stat
import sys
from itertools import chain
from pathlib import Path
import xml.etree.ElementTree as ET

SUCCESS_LOG_LINES = {
    "Test run completed. Exiting with code 0",
    "Test run completed. Exiting with code 0.",
    "Test run completed. Exiting with code 0 (Passed)",
    "Test run completed. Exiting with code 0 (Passed).",
    "Test run completed. Exiting with code 0 (Ok). Run completed.",
}
NON_EXECUTABLE_RUNSTATES = {"Ignored", "NotRunnable", "Skipped"}
NUNIT_SKIP_LABELS = {"Ignored", "Explicit"}
NUNIT_ACCEPTABLE_ASSERTION_RESULTS = {"Passed", "Warning"}
NUNIT_BAD_ASSERTION_RESULTS = {"Failed", "Error", "Inconclusive"}
NUNIT_FAILURE_LABELS = {"Error", "Cancelled", "Invalid"}
NUNIT_EVIDENCE_ATTRIBUTES = {
    "result", "runstate", "label", "total", "passed", "failed", "inconclusive", "skipped",
    "id", "name", "fullname",
}
UNITY_BATCHMODE_ABORT = "Aborting batchmode due to failure"
UNITY_TEST_EXIT_PREFIX = "Test run completed. Exiting with code"
# Match the longest known suffix after the parsed zero code first.
SUCCESS_LOG_SUFFIXES = tuple(
    line.removeprefix(UNITY_TEST_EXIT_PREFIX + " 0")
    for line in sorted(SUCCESS_LOG_LINES, key=len, reverse=True)
)
UNITY_VERDICT_PREFIXES = (UNITY_BATCHMODE_ABORT, UNITY_TEST_EXIT_PREFIX)
UNITY_FAILED_STATUS = "(Failed)"
LOG_SEGMENT_BOMS = re.compile(r"(?:\ufeff\s*)+")
# A later log message may begin immediately after the exit code.
# Match whitespace only after splitting into logical lines below.
UNITY_EXIT_LINE = re.compile(rf"^{re.escape(UNITY_TEST_EXIT_PREFIX)}\s+([+-]?[0-9]+)")


def _artifact_files(root: Path, *, mode: str = "playmode") -> tuple[Path, Path]:
    if mode not in {"playmode", "editmode"}:
        raise ValueError(f"Unknown Unity test mode {mode!r}")
    if root.is_symlink():
        raise ValueError(f"PlayMode attempt directory must not be a symbolic link: {root}")

    def fail_scan(error: OSError) -> None:
        # GameCI may leave no output directory at all. Keep the missing artifact diagnostic.
        if isinstance(error, FileNotFoundError) and error.filename == os.fspath(root):
            return
        # A partial scan cannot establish that each artifact is unique.
        raise error

    names = (f"{mode}-results.xml", f"{mode}.log")
    candidates: dict[str, list[Path]] = {name: [] for name in names}
    for directory, subdirectories, files in os.walk(root, onerror=fail_scan):
        # Match directory entries too, as the original glob did.
        for name in chain(subdirectories, files):
            matches = candidates.get(os.path.normcase(name))
            if matches is not None:
                matches.append(Path(directory) / name)
    for name in names:
        if len(candidates[name]) != 1:
            raise ValueError(f"expected exactly one {name} under {root}, found {len(candidates[name])}")
    result_path, log_path = (candidates[name][0] for name in names)
    for path in (result_path, log_path):
        if not stat.S_ISREG(path.lstat().st_mode):
            raise ValueError(f"expected a regular file for {path}")
    return result_path, log_path


def _read_count(element: ET.Element, counter: str, raw: str) -> int:
    try:
        if (raw.isascii() and raw.isdecimal()) or re.fullmatch(r"[+-]?[0-9]+", raw.strip()):
            return int(raw)
    except ValueError:
        pass  # Python can reject excessively long decimal strings.
    name = element.get("fullname") or element.get("name") or ""
    raise ValueError(f"NUnit {element.tag} {name!r} has invalid {counter} count {raw!r}")


def _summary_name(element: ET.Element) -> str:
    return element.get("fullname") or element.get("name") or ""


def _validate_skipped_summary(element: ET.Element, passed: int, skipped: int) -> None:
    result = element.get("result", "")
    if result.partition(":")[0] != "Skipped" or not passed or skipped:
        return
    # NUnit can propagate a child's skip status without adding to its case count.
    if any(child.tag == "test-suite" and child.get("result", "").partition(":")[0] == "Skipped"
           for child in element):
        return
    name = element.get("fullname") or element.get("name") or ""
    raise ValueError(f"NUnit {element.tag} {name!r} reported {result!r} but contains no skipped tests or suites")


def _validate_suite_counts(suites: list[ET.Element]) -> None:
    # Aggregate each suite once, starting with the innermost suites.
    counts_by_suite: dict[ET.Element, tuple[int, int]] = {}
    for suite in reversed(suites):
        passed = skipped = 0
        for child in suite:
            if child.tag == "test-suite":
                child_passed, child_skipped = counts_by_suite[child]
                passed += child_passed
                skipped += child_skipped
            elif child.tag == "test-case":
                passed += child.get("result") == "Passed"
                skipped += child.get("result") == "Skipped"
        counts_by_suite[suite] = passed, skipped

        runstate = suite.get("runstate", "")
        if passed and runstate.strip() in NON_EXECUTABLE_RUNSTATES:
            name = suite.get("fullname") or suite.get("name") or ""
            raise ValueError(f"NUnit test-suite {name!r} has passed tests with runstate {runstate!r}")

        if runstate.strip() == "NotRunnable":
            name = suite.get("fullname") or suite.get("name") or ""
            raise ValueError(f"NUnit test-suite {name!r} reported invalid runstate {runstate!r}")

        _validate_skipped_summary(suite, passed, skipped)

        # Legacy results may omit suite counters. Verify each counter that exists.
        for counter, expected in (("total", passed + skipped), ("passed", passed), ("skipped", skipped)):
            value = suite.get(counter)
            # The normal NUnit spelling can be checked directly against the observed count.
            # Keep the parser for legacy spellings and the existing invalid-count diagnostic.
            if value is None or value == str(expected):
                continue
            if _read_count(suite, counter, value) != expected:
                name = suite.get("fullname") or suite.get("name") or ""
                raise ValueError(f"NUnit test-suite {name!r} counts do not match its test cases: "
                                 f"{counter}={value}, expected {expected}")


def validate(root: Path, action_outcome: str, *, mode: str = "playmode") -> dict[str, int | str]:
    result_path, log_path = _artifact_files(root, mode=mode)
    if result_path.parent != log_path.parent:
        raise ValueError("PlayMode result and log must be in the same directory")
    try:
        test_run = ET.parse(result_path).getroot()
    except (ET.ParseError, LookupError, ValueError) as error:
        raise ValueError(f"Cannot parse NUnit PlayMode XML: {error}") from error
    if test_run.tag != "test-run":
        raise ValueError(f"{result_path} is not a NUnit test-run document")

    # Result nodes belong directly under the run or a suite, never in metadata.
    result_ids: dict[str, str] = {}
    result_tags = {"test-run", "test-suite", "test-case"}
    namespaced_result_tags = result_tags | {"failure", "assertions", "assertion"}
    result_nodes: list[ET.Element] = []
    suites: list[ET.Element] = []
    cases: list[ET.Element] = []
    has_failure_record = False
    for parent in test_run.iter():
        # ElementTree would otherwise leave these nodes out of NUnit validation.
        if parent.tag.startswith("{") and parent.tag.rsplit("}", 1)[1] in namespaced_result_tags:
            raise ValueError(f"unexpected namespaced NUnit element {parent.tag!r}")
        # A failing assertion remains evidence even outside the usual container.
        if parent.tag == "assertion":
            if any(attr.startswith("{") and attr.rsplit("}", 1)[1] == "result"
                   for attr in parent.attrib):
                raise ValueError("unexpected namespaced NUnit assertion result")
            verdict = parent.get("result", "").strip()
            if verdict in NUNIT_BAD_ASSERTION_RESULTS:
                raise ValueError(f"NUnit assertion reported {verdict}")
            if verdict not in NUNIT_ACCEPTABLE_ASSERTION_RESULTS:
                raise ValueError(f"invalid NUnit assertion result {verdict!r}")
        if parent.tag in result_tags:
            result_nodes.append(parent)
            for attribute in parent.attrib:
                if attribute.startswith("{") and attribute.rsplit("}", 1)[1] in NUNIT_EVIDENCE_ATTRIBUTES:
                    raise ValueError(f"unexpected namespaced NUnit attribute {attribute!r} on {parent.tag}")
        if parent.tag == "test-suite":
            suites.append(parent)
        elif parent.tag == "test-case":
            cases.append(parent)
        elif parent.tag == "failure":
            has_failure_record = True
        if parent.tag in {"test-suite", "test-case"}:
            result_id = parent.get("id", "").strip()
            if result_id:
                previous_tag = result_ids.get(result_id)
                if previous_tag is not None:
                    result_kind = parent.tag if parent.tag == previous_tag else "suite/case"
                    raise ValueError(f"duplicate NUnit {result_kind} ID {result_id!r}")
                result_ids[result_id] = parent.tag
        for child in parent:
            if child.tag == "test-run" or (
                child.tag in {"test-suite", "test-case"}
                and parent.tag not in {"test-run", "test-suite"}
            ):
                raise ValueError(f"unexpected NUnit result node {child.tag!r} under {parent.tag!r}")

    attrs = test_run.attrib
    total = _read_count(test_run, "total", attrs.get("total", "0"))
    passed = _read_count(test_run, "passed", attrs.get("passed", "0"))
    failed = _read_count(test_run, "failed", attrs.get("failed", "0"))
    inconclusive = _read_count(test_run, "inconclusive", attrs.get("inconclusive", "0"))
    skipped = _read_count(test_run, "skipped", attrs.get("skipped", "0"))
    if total <= 0:
        raise ValueError("NUnit result contains no tests")
    if failed or inconclusive:
        raise ValueError(f"Unity tests failed: total={total} passed={passed} failed={failed} "
                         f"inconclusive={inconclusive} skipped={skipped}")
    if passed + skipped != total:
        raise ValueError(f"NUnit counts do not reconcile: total={total} passed={passed} skipped={skipped}")
    observed_passed = observed_skipped = 0
    fullnames_without_ids: set[str] = set()
    for case in cases:
        case_id = case.get("id", "")
        if not case_id.strip():
            fullname = case.get("fullname", "").strip()
            if fullname:
                if fullname in fullnames_without_ids:
                    raise ValueError(f"duplicate NUnit test-case full name {fullname!r} without IDs")
                fullnames_without_ids.add(fullname)
            elif not case.get("name", "").strip():
                raise ValueError("NUnit test-case has no test identity (id, name or fullname)")
        result = case.get("result")
        runstate = case.get("runstate", "")
        if result == "Passed":
            observed_passed += 1
            if runstate.strip() in NON_EXECUTABLE_RUNSTATES:
                name = case.get("fullname") or case.get("name") or case_id
                raise ValueError(f"NUnit test-case {name!r} reported Passed with runstate {runstate!r}")
            label = case.get("label", "")
            # A reason can also come from Assert.Pass; only known skip labels contradict Passed.
            if label.strip() in NUNIT_SKIP_LABELS:
                name = case.get("fullname") or case.get("name") or case_id
                raise ValueError(f"NUnit test-case {name!r} reported Passed with skip label {label!r}")
        elif result == "Skipped":
            observed_skipped += 1
            if runstate.strip() == "NotRunnable":
                name = case.get("fullname") or case.get("name") or case_id
                raise ValueError(f"NUnit test-case {name!r} reported invalid runstate {runstate!r}")
    # The total also catches missing or unexpected case results.
    if observed_passed != passed or observed_skipped != skipped or len(cases) != total:
        case_counts = Counter(case.get("result") for case in cases)
        raise ValueError(f"NUnit test-case counts do not match the summary: expected "
                         f"Passed={passed} Skipped={skipped}, found {dict(case_counts)!r}")
    if passed <= 0:
        raise ValueError(f"NUnit result contains no passed tests: total={total} skipped={skipped}")

    # A run-level execution state, when supplied, must agree with its results.
    runstate = test_run.get("runstate", "")
    if runstate.strip() in NON_EXECUTABLE_RUNSTATES:
        raise ValueError(f"NUnit test-run has passed tests with runstate {runstate!r}")

    # OneTimeTearDown may fail at suite level after its cases have passed.
    # Unity also appends labels to run results (for example Skipped:Ignored).
    for element in (test_run, *suites):
        result = element.get("result", "")
        status, _, result_label = result.partition(":")
        if status not in {"Passed", "Skipped"}:
            raise ValueError(f"NUnit {element.tag} {_summary_name(element)!r} reported invalid result {result!r}")
        if status == "Passed":
            for label in (result_label, element.get("label", "")):
                if label.strip() in NUNIT_SKIP_LABELS:
                    raise ValueError(f"NUnit {element.tag} {_summary_name(element)!r} reported Passed with skip label {label!r}")
        if element.tag == "test-suite":
            for counter in ("failed", "inconclusive"):
                raw_count = element.get(counter, "0")
                # Missing counters and the ordinary NUnit zero need no numeric parsing.
                if raw_count != "0" and (count := _read_count(element, counter, raw_count)) != 0:
                    raise ValueError(f"NUnit test-suite {_summary_name(element)!r} reported {counter}={count}")

    # A failure record is evidence of failure even if the NUnit metadata disagrees.
    if has_failure_record:
        raise ValueError("NUnit result contains an explicit failure record")

    # Known NUnit failure labels are contradictory even on a Passed or Skipped node.
    for element in result_nodes:
        label_attribute = element.get("label", "")
        # Case results were already checked as exactly Passed or Skipped.
        # Only run and suite results can still carry a label after a colon.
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
                raise ValueError(f"NUnit {element.tag} {name!r} reported failure label {label!r}")

    _validate_skipped_summary(test_run, passed, skipped)
    _validate_suite_counts(suites)

    has_log_content = False
    has_success_marker = False
    try:
        with log_path.open(encoding="utf-8-sig") as log:
            for raw_line in log:
                if "\0" in raw_line:
                    raise ValueError("PlayMode log contains a NUL byte")
                line = raw_line.lstrip()
                if not line:
                    continue
                # Empty concatenated UTF-8 segments are not editor output.
                if not has_log_content:
                    has_log_content = bool(line.replace("\ufeff", "").strip())
                # Any verdict, including one after a Unicode separator, needs
                # its complete prefix somewhere on this physical line.
                if UNITY_BATCHMODE_ABORT not in line and UNITY_TEST_EXIT_PREFIX not in line:
                    continue
                # Strip only indentation and CR/LF when accepting a physical
                # success line; Unicode whitespace can include line separators.
                if line.startswith(UNITY_TEST_EXIT_PREFIX):
                    has_success_marker |= raw_line.strip(" \t\r\n") in SUCCESS_LOG_LINES
                # Text streams split on CR/LF only. Also check for failures after
                # Unicode line separators in text forwarded to the editor log.
                for part in raw_line.splitlines():
                    # Record the boundary before removing padding, BOMs or
                    # an earlier verdict on the same physical line.
                    is_unterminated_physical_line = part == raw_line
                    part = part.lstrip()
                    while True:
                        # Empty concatenated UTF-8 segments can leave consecutive BOMs.
                        if boms := LOG_SEGMENT_BOMS.match(part):
                            part = part[boms.end():]
                        if not part.startswith(UNITY_VERDICT_PREFIXES):
                            break
                        # A failure marker can be followed immediately by more log output.
                        if part.startswith(UNITY_BATCHMODE_ABORT):
                            raise ValueError("Unity reported a batchmode failure")
                        exit_marker = UNITY_EXIT_LINE.match(part)
                        if not exit_marker:
                            suffix = part[len(UNITY_TEST_EXIT_PREFIX):]
                            # Only treat an unterminated physical line as truncated.
                            # Forwarded text can split a phrase across logical lines.
                            if (is_unterminated_physical_line
                                    and (not suffix or suffix[0].isspace())):
                                raise ValueError("Unity reported a missing or invalid test-run exit code")
                            break
                        # The regex captures only an optional sign and ASCII digits.
                        if exit_marker[1].strip("+-0"):
                            raise ValueError(f"Unity reported a nonzero test-run exit: {exit_marker[1]}")
                        # A zero code does not override an explicit failure verdict.
                        remainder = part[exit_marker.end():]
                        status = remainder.lstrip()
                        if status.startswith(UNITY_FAILED_STATUS):
                            raise ValueError("Unity reported a failed test-run verdict")
                        # A final partial failure status is not a bare zero
                        # exit. Require at least "(F" to identify the status.
                        if (is_unterminated_physical_line and status.startswith("(F")
                                and UNITY_FAILED_STATUS.startswith(status)):
                            raise ValueError("Unity reported a truncated test-run failure verdict")
                        # A complete success message may be immediately followed by
                        # another verdict. Stop at ordinary text to avoid matching
                        # incidental mentions, and keep the physical success rule above.
                        # Normalize padding before a status for failure scanning
                        # only; this cannot supply the physical success marker.
                        if status.startswith("("):
                            remainder = " " + status
                        for suffix in SUCCESS_LOG_SUFFIXES:
                            if remainder.startswith(suffix):
                                part = remainder[len(suffix):].lstrip()
                                break
    except UnicodeDecodeError as error:
        raise ValueError("PlayMode log contains invalid UTF-8") from error
    if not has_log_content:
        raise ValueError("PlayMode log is empty or contains only whitespace")
    if mode == "editmode" and not has_success_marker:
        raise ValueError("EditMode requires Unity's successful test-run completion marker")
    if action_outcome == "failure" and not has_success_marker:
        raise ValueError("GameCI action failed without Unity's successful test-run completion marker; "
                         "not treating the failure as ULF cleanup-only")
    if action_outcome not in {"success", "failure"}:
        raise ValueError(f"unexpected GameCI action outcome: {action_outcome!r}")
    return {"total": total, "passed": passed, "failed": failed, "inconclusive": inconclusive, "skipped": skipped}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("artifact_dir", type=Path)
    parser.add_argument("--action-outcome", required=True, choices=("success", "failure"))
    args = parser.parse_args(argv)
    try:
        summary = validate(args.artifact_dir, args.action_outcome)
    except (OSError, ValueError) as error:
        print(f"::error::{error}")
        # The workflow uploads each attempt directory even if no result passes validation.
        try:
            # Never attach the failure report to a different attempt.
            if args.artifact_dir.is_symlink():
                return 1
            args.artifact_dir.mkdir(parents=True, exist_ok=True)
            report = {"status": "failed", "actionOutcome": args.action_outcome, "problem": str(error)}
            (args.artifact_dir / "playmode-validation-failure.json").write_text(
                json.dumps(report, indent=2) + "\n", encoding="utf-8"
            )
        except OSError as report_error:
            print(f"::warning::Cannot save PlayMode validation failure report: {report_error}")
        return 1
    print("PlayMode artifact valid: " + ", ".join(f"{key}={value}" for key, value in summary.items()))
    return 0


if __name__ == "__main__":
    sys.exit(main())
