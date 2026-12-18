import hashlib
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).resolve().parents[2] / "scripts/events/scene.py"
ENTRY_CHECKPOINT_TEST = "CryptLeadsToVillageAndResumesItsCheckpoint"
BRENNERHOF_TEST = "TheBrennerhofShowsGroundUnderEveryPlaceTheHeroCanReach"
ROAD_BEAR_TEST = "RoadBearReactsToHitsOptically"
HUNTER_TEST = "HuntedHunterStandsVisiblyOnTheAschestrasse"
HUNTER_RESCUE_TEST = "HunterBearRescuePersistsAndProjectsReviewedAnimations"
HERO_OWN_CLIPS_TEST = "StrikeGuardAndDodgeShowTheHerosOwnClipsWithoutForeignCaptures"
ANIMATION_TESTS = (
    "ArmedRunKeepsTheReviewedGrip",
    "StrikeReleasesGripAndResumesRunning",
)
CASES = (
    "DressedCryptFacesItsWallsInwardKeepsTheLaneFreeAndStaysPassive",
    "VillageArtAndVillagersStandOnTheVisibleGround",
    "PrivateVillageNpcFallbackFeetTouchTheGround",
    ROAD_BEAR_TEST,
    HUNTER_TEST,
    HUNTER_RESCUE_TEST,
    *ANIMATION_TESTS,
    HERO_OWN_CLIPS_TEST,
    BRENNERHOF_TEST,
    ENTRY_CHECKPOINT_TEST,
)


class SceneReadbackTests(unittest.TestCase):
    def run_readback(self, results, extra_results=None, additional_xml="", *, source_xml=None, source_state=None, scan_error=False,
                     source_sha="a" * 40, run_id="123", run_attempt="1"):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        root = Path(temporary.name)
        artifact = root / "artifacts"
        artifact.mkdir()
        def write_results(filename, cases):
            tests = "".join(
                '<test-case methodname="{0}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="{1}" />'
                .format(name, result)
                for name, result in cases.items()
            )
            if filename == "playmode-results.xml":
                tests += additional_xml
            (artifact / filename).write_text("<test-run>{}</test-run>".format(tests), encoding="utf-8")

        write_results("playmode-results.xml", results)
        if source_xml is not None:
            (artifact / "playmode-results.xml").write_bytes(source_xml)
        if extra_results is not None:
            write_results("other-results.xml", extra_results)
        candidate = artifact / "playmode-results.xml"
        if source_state == "missing":
            candidate.unlink()
        elif source_state == "duplicate":
            other = artifact / "other"
            other.mkdir()
            (other / candidate.name).write_bytes(candidate.read_bytes())
        elif source_state == "directory":
            candidate.unlink()
            candidate.mkdir()
        elif source_state == "linked":
            previous = root / "previous-attempt.xml"
            candidate.rename(previous)
            candidate.symlink_to(previous)
        elif source_state == "linked_attempt":
            previous = root / "previous-attempt"
            artifact.rename(previous)
            artifact.symlink_to(previous, target_is_directory=True)
        command = [sys.executable, str(SCRIPT), str(artifact)]
        if scan_error:
            blocked = artifact / "unreadable"
            (blocked / "nested").mkdir(parents=True)
            (blocked / "nested" / candidate.name).write_bytes(candidate.read_bytes())
            command = [sys.executable, "-c", """
import os
from pathlib import Path
import runpy
import sys

scan_directory = os.scandir
blocked = Path(sys.argv.pop())

def scan(path):
    if Path(path) == blocked:
        raise PermissionError(13, "Permission denied", str(blocked))
    return scan_directory(path)

os.scandir = scan
sys.argv.pop(0)
runpy.run_path(sys.argv[0], run_name="__main__")
""", str(SCRIPT), str(artifact), str(blocked)]
        env = os.environ.copy()
        for key, value in (("GITHUB_RUN_ID", run_id), ("GITHUB_RUN_ATTEMPT", run_attempt),
                           ("SOURCE_SHA", source_sha)):
            if value is None:
                env.pop(key, None)
            else:
                env[key] = value
        completed = subprocess.run(
            command,
            cwd=root,
            env=env,
            capture_output=True,
            text=True,
        )
        report_path = root / "scene-readback.json"
        report = json.loads(report_path.read_text(encoding="utf-8")) if report_path.exists() else None
        return completed, report

    def test_requires_full_source_revision_before_verifying_scenes(self):
        results = dict.fromkeys(CASES, "Passed")
        for source_sha in (None, "", "abc1234", "g" * 40, "a" * 40 + "\n"):
            with self.subTest(source_sha=source_sha):
                completed, report = self.run_readback(results, source_sha=source_sha)
                self.assertEqual(completed.returncode, 1)
                self.assertNotIn("Traceback", completed.stderr)
                self.assertEqual(report["status"], "failed")
                self.assertIn("SOURCE_SHA", report["problems"][0])
                self.assertEqual(report["cases"], [])

    def test_rejects_missing_or_invalid_workflow_run_identity(self):
        results = dict.fromkeys(CASES, "Passed")
        for variable, field, keyword in (
            ("GITHUB_RUN_ID", "run", "run_id"),
            ("GITHUB_RUN_ATTEMPT", "attempt", "run_attempt"),
        ):
            for value in (None, "", "0", "01", "-1", "123\n", "١"):
                with self.subTest(variable=variable, value=value):
                    completed, report = self.run_readback(results, **{keyword: value})
                    self.assertEqual(completed.returncode, 1)
                    self.assertNotIn("Traceback", completed.stderr)
                    self.assertEqual(report["status"], "failed")
                    self.assertIsNone(report[field])
                    self.assertIn(variable, report["problems"][0])
                    self.assertEqual(report["cases"], [])

    def test_records_valid_workflow_run_and_retry(self):
        results = dict.fromkeys(CASES, "Passed")
        completed, report = self.run_readback(results, run_id="123456789012", run_attempt="2")
        self.assertEqual(completed.returncode, 0, completed.stderr)
        self.assertEqual(report["status"], "verified")
        self.assertEqual(report["run"], "123456789012")
        self.assertEqual(report["attempt"], "2")

    def test_hero_own_clips_regression_is_required_in_scene_evidence(self):
        baseline = dict.fromkeys((name for name in CASES if name != HERO_OWN_CLIPS_TEST), "Passed")
        for verdict, status in ((None, "failed"), ("Skipped", "unverified"), ("Passed", "verified")):
            with self.subTest(verdict=verdict):
                results = baseline.copy()
                if verdict is not None:
                    results[HERO_OWN_CLIPS_TEST] = verdict
                completed, report = self.run_readback(results)
                self.assertEqual(1 if verdict is None else 0, completed.returncode)
                self.assertEqual(status, report["status"])
                if verdict is None:
                    self.assertIn(f"missing: {HERO_OWN_CLIPS_TEST}", report["problems"])
                else:
                    cases = [case for case in report["cases"] if case["test"] == HERO_OWN_CLIPS_TEST]
                    self.assertEqual([("Hero animation", verdict)],
                                     [(case["scene"], case["result"]) for case in cases])

    def test_retains_failed_report_when_nunit_source_cannot_be_read(self):
        for state, expected in (
            ("missing", "found 0"),
            ("duplicate", "found 2"),
            ("directory", "Cannot read NUnit PlayMode XML"),
        ):
            with self.subTest(state=state):
                result, report = self.run_readback({}, source_state=state)
                self.assertEqual(1, result.returncode)
                self.assertIn(expected, result.stderr)
                self.assertIsNotNone(report)
                self.assertEqual("failed", report["status"])
                self.assertIn(expected, report["problems"][0])
                self.assertEqual(("a" * 40, "123", "1"),
                                 (report["sourceSha"], report["run"], report["attempt"]))
                self.assertEqual([], report["cases"])
                self.assertNotIn("sha256", report)

    def test_rejects_nunit_source_linked_from_another_attempt(self):
        completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), source_state="linked")
        self.assertEqual(1, completed.returncode)
        self.assertEqual("failed", report["status"])
        self.assertIn("regular file", report["problems"][0])
        self.assertNotIn("sha256", report)

    def test_rejects_linked_attempt_directory(self):
        completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), source_state="linked_attempt")
        self.assertEqual(1, completed.returncode)
        self.assertEqual("failed", report["status"])
        self.assertIn("symbolic link", report["problems"][0])
        self.assertNotIn("sha256", report)

    def test_rejects_incomplete_nunit_source_search(self):
        completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), scan_error=True)
        self.assertEqual(1, completed.returncode)
        self.assertEqual("failed", report["status"])
        self.assertRegex(report["problems"][0], "Cannot scan.*unreadable")

    def test_rejects_nunit_result_nodes_outside_the_result_tree(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed"/>'
            for name in CASES
        )
        for contents, node, parent in (
            (f"<properties>{cases}</properties>", "test-case", "properties"),
            (f"<properties><test-suite>{cases}</test-suite></properties>", "test-suite", "properties"),
            (f"<test-run>{cases}</test-run>", "test-run", "test-run"),
        ):
            with self.subTest(node=node, parent=parent):
                xml = f"<test-run>{contents}</test-run>".encode()
                completed, report = self.run_readback({}, source_xml=xml)
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn(f"{node!r} under {parent!r}", report["problems"][0])
                self.assertEqual(hashlib.sha256(xml).hexdigest(), report["sha256"])
                self.assertEqual([], report["cases"])

    def test_rejects_unexplained_skipped_nunit_summaries(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed"/>'
            for name in CASES
        )
        for tag in ("test-run", "test-suite"):
            for verdict in ("Skipped", "Skipped:Ignored"):
                with self.subTest(tag=tag, verdict=verdict):
                    xml = (f'<test-run result="{verdict}">{cases}</test-run>' if tag == "test-run" else
                           f'<test-run result="Skipped"><test-suite result="{verdict}">{cases}</test-suite>'
                           '<test-case fullname="Other.Skip" result="Skipped"/></test-run>')
                    completed, report = self.run_readback({}, source_xml=xml.encode())
                    self.assertEqual(1, completed.returncode)
                    self.assertEqual("failed", report["status"])
                    self.assertIn(f"NUnit {tag}", report["problems"][0])
                    self.assertIn("no skipped tests or suites", report["problems"][0])

    def test_accepts_skipped_nunit_summary_with_skip_evidence(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed"/>'
            for name in CASES
        )
        for skipped in ('<test-case fullname="Other.Skip" result="Skipped"/>',
                        '<test-suite result="Skipped" label="Ignored" total="0"/>'):
            with self.subTest(skipped=skipped):
                xml = ('<test-run result="Skipped:Ignored"><test-suite result="Skipped">'
                       f'{cases}{skipped}</test-suite></test-run>')
                completed, report = self.run_readback({}, source_xml=xml.encode())
                self.assertEqual(0, completed.returncode, completed.stderr)
                self.assertEqual(len(CASES), len(report["cases"]))

    def test_rejects_duplicate_nunit_result_ids(self):
        cases = "".join(
            f'<test-case id="case-{index}" methodname="{name}" '
            'classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed"/>'
            for index, name in enumerate(CASES)
        )
        for suite_id, extra, expected in (
            ("suite-1", '<test-case id="case-0" name="Unrelated" result="Passed"/>', "test-case"),
            ("suite-1", '<test-suite id="suite-1"/>', "test-suite"),
            ("case-0", "", "suite/case"),
            (" case-0&#9;", "", "suite/case"),
        ):
            with self.subTest(kind=expected):
                xml = f'<test-run><test-suite id="{suite_id}">{cases}{extra}</test-suite></test-run>'.encode()
                completed, report = self.run_readback({}, source_xml=xml)
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn(f"duplicate NUnit {expected} ID", report["problems"][0])
                self.assertEqual(hashlib.sha256(xml).hexdigest(), report["sha256"])

    def test_checks_duplicate_idless_full_names_outside_scene_selection(self):
        for first, second, duplicate in (
            ('fullname="Other.Test"', 'fullname="Other.Test"', True),
            ('fullname="Other.Test"', 'id=" " fullname="Other.Test"', True),
            ('fullname="Other.Test"', 'fullname=" Other.Test "', True),
            ('id="case-1" fullname="Other.Test"', 'id="case-2" fullname="Other.Test"', False),
            ('fullname="Other.Test"', 'id="case-2" fullname="Other.Test"', False),
            ('name="Test" fullname="First.Test"', 'name="Test" fullname="Second.Test"', False),
        ):
            with self.subTest(first=first, second=second):
                extra = (f'<test-case {first} result="Passed"/>'
                         f'<test-suite><test-case {second} result="Skipped"/></test-suite>')
                completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), additional_xml=extra)
                self.assertEqual(int(duplicate), completed.returncode)
                self.assertEqual("failed" if duplicate else "verified", report["status"])
                self.assertEqual(len(CASES), len(report["cases"]))
                self.assertIn("sha256", report)
                if duplicate:
                    self.assertIn("duplicate NUnit test-case full name 'Other.Test' without IDs",
                                  report["problems"])

    def test_checks_identity_of_cases_outside_scene_selection(self):
        for attributes, valid in (
            ("", False),
            ('id=" " name="" fullname="&#9;"', False),
            ('id="case-1"', True),
            ('name="Test"', True),
            ('fullname="Other.Test"', True),
        ):
            for verdict in ("Passed", "Skipped"):
                with self.subTest(attributes=attributes, verdict=verdict):
                    extra = f'<test-suite><test-case {attributes} result="{verdict}"/></test-suite>'
                    completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), additional_xml=extra)
                    self.assertEqual(0 if valid else 1, completed.returncode, completed.stderr)
                    self.assertEqual("verified" if valid else "failed", report["status"])
                    self.assertEqual(len(CASES), len(report["cases"]))
                    self.assertIn("sha256", report)
                    if not valid:
                        self.assertIn("NUnit test-case has no test identity (id, name or fullname)",
                                      report["problems"])

    def test_does_not_verify_passing_scenes_from_a_non_executable_run(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed"/>'
            for name in CASES
        )
        for runstate in ("Ignored", "NotRunnable", "Skipped", " Ignored ", " NotRunnable ", " Skipped "):
            with self.subTest(runstate=runstate):
                xml = f'<test-run runstate="{runstate}">{cases}</test-run>'.encode()
                completed, report = self.run_readback({}, source_xml=xml)
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn(runstate, report["problems"][0])
                self.assertEqual(hashlib.sha256(xml).hexdigest(), report["sha256"])

    def test_distinguishes_an_invalid_run_from_an_ignored_run(self):
        cases = "".join(
            f'<test-case methodname="{name}" '
            'classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Skipped"/>'
            for name in CASES
        )
        for runstate, status, exit_code in ((" NotRunnable ", "failed", 1), ("Ignored", "unverified", 0)):
            with self.subTest(runstate=runstate):
                xml = (f'<test-run runstate="{runstate}" result="Skipped" total="{len(CASES)}" '
                       f'passed="0" skipped="{len(CASES)}">{cases}</test-run>').encode()
                completed, report = self.run_readback({}, source_xml=xml)
                self.assertEqual(exit_code, completed.returncode)
                self.assertEqual(status, report["status"])
                self.assertEqual(hashlib.sha256(xml).hexdigest(), report["sha256"])
                if exit_code:
                    self.assertRegex(report["problems"][0], "test-run.*runstate.*NotRunnable")

    def test_rejects_passing_cases_in_a_non_executable_suite(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed"/>'
            for name in CASES
        )
        for runstate in ("Ignored", "NotRunnable", "Skipped", " Ignored ", " NotRunnable ", " Skipped "):
            with self.subTest(runstate=runstate):
                xml = (f'<test-run><test-suite name="Outer" runstate="{runstate}">'
                       f'<test-suite name="Inner">{cases}</test-suite></test-suite></test-run>').encode()
                completed, report = self.run_readback({}, source_xml=xml)
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn("Outer", report["problems"][0])
                self.assertIn(runstate, report["problems"][0])
                self.assertEqual(hashlib.sha256(xml).hexdigest(), report["sha256"])

    def test_allows_non_executable_suite_with_only_skipped_cases(self):
        cases = {name: "Passed" for name in CASES if name != ROAD_BEAR_TEST}
        skipped_suite = ('<test-suite name="Private art" runstate="Ignored" result="Skipped:Ignored">'
                         f'<test-case methodname="{ROAD_BEAR_TEST}" '
                         'classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Skipped"/>'
                         '</test-suite>')
        completed, report = self.run_readback(cases, additional_xml=skipped_suite)
        self.assertEqual(0, completed.returncode)
        self.assertEqual("unverified", report["status"])

    def test_rejects_not_runnable_suite_even_when_reported_as_skipped(self):
        cases = {name: "Passed" for name in CASES if name != ROAD_BEAR_TEST}
        skipped_suite = ('<test-suite name="InvalidFixture" runstate="NotRunnable" result="Skipped">'
                         f'<test-case methodname="{ROAD_BEAR_TEST}" '
                         'classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Skipped"/>'
                         '</test-suite>')
        completed, report = self.run_readback(cases, additional_xml=skipped_suite)
        self.assertEqual(1, completed.returncode)
        self.assertEqual("failed", report["status"])
        self.assertRegex(report["problems"][0], "InvalidFixture.*runstate.*NotRunnable")

    def test_rejects_not_runnable_case_even_when_reported_as_skipped(self):
        for selected in (True, False):
            with self.subTest(selected=selected):
                cases = {name: "Passed" for name in CASES if not selected or name != ROAD_BEAR_TEST}
                case = (f'methodname="{ROAD_BEAR_TEST}" '
                        'classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"'
                        if selected else 'fullname="Other.BrokenCase"')
                completed, report = self.run_readback(
                    cases, additional_xml=f'<test-case {case} result="Skipped" runstate=" NotRunnable "/>')
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                name = ROAD_BEAR_TEST if selected else "BrokenCase"
                self.assertRegex(report["problems"][0], f"test-case.*{name}.*runstate.*NotRunnable")

    def test_rejects_failed_aggregate_even_when_scene_cases_pass(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed"/>'
            for name in CASES
        )
        for status in ("Failed", "Failed:Error", "Inconclusive"):
            for tag in ("test-run", "test-suite"):
                with self.subTest(status=status, tag=tag):
                    xml = (f'<test-run result="{status}">{cases}</test-run>' if tag == "test-run" else
                           f'<test-run result="Passed"><test-suite name="Scene tests" result="{status}">'
                           f'{cases}</test-suite></test-run>')
                    completed, report = self.run_readback({}, source_xml=xml.encode())
                    self.assertEqual(1, completed.returncode)
                    self.assertEqual("failed", report["status"])
                    self.assertIn(tag, report["problems"][0])
                    self.assertIn(status, report["problems"][0])

    def test_rejects_failure_counters_even_when_scene_cases_pass(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed"/>'
            for name in CASES
        )
        for tag in ("test-run", "test-suite"):
            for counter in ("failed", "inconclusive"):
                for count in ("1", "not-a-count"):
                    with self.subTest(tag=tag, counter=counter, count=count):
                        aggregate = f'<{tag} result="Passed" {counter}="{count}">{cases}</{tag}>'
                        xml = (aggregate if tag == "test-run" else f"<test-run>{aggregate}</test-run>").encode()
                        completed, report = self.run_readback({}, source_xml=xml)
                        self.assertEqual(1, completed.returncode)
                        self.assertEqual("failed", report["status"])
                        self.assertIn(f"NUnit {tag}", report["problems"][0])
                        self.assertIn(counter, report["problems"][0])
                        self.assertEqual(hashlib.sha256(xml).hexdigest(), report["sha256"])

    def test_rejects_invalid_verdicts_outside_the_selected_scene_cases(self):
        for verdict in ("Failed", "Inconclusive", "Bogus", None):
            with self.subTest(verdict=verdict):
                result = f' result="{verdict}"' if verdict is not None else ""
                extra = f'<test-case name="Unrelated"{result}/>'
                completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), additional_xml=extra)
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn(f"NUnit test-case 'Unrelated' reported invalid result {verdict!r}",
                              report["problems"])
                self.assertEqual(len(CASES), len(report["cases"]))
                self.assertIn("sha256", report)

    def test_checks_skip_metadata_outside_the_selected_scene_cases(self):
        for attribute, value in (
            ("runstate", "Ignored"), ("runstate", "NotRunnable"), ("runstate", "Skipped"),
            ("label", "Ignored"), ("label", "Explicit"),
            ("runstate", " Ignored "), ("runstate", " NotRunnable "), ("runstate", " Skipped "),
            ("label", " Ignored "), ("label", " Explicit "),
        ):
            for verdict in ("Passed", "Skipped"):
                with self.subTest(attribute=attribute, value=value, verdict=verdict):
                    extra = f'<test-case name="Unrelated" result="{verdict}" {attribute}="{value}"/>'
                    completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), additional_xml=extra)
                    self.assertEqual(len(CASES), len(report["cases"]))
                    self.assertIn("sha256", report)
                    if verdict == "Passed":
                        self.assertEqual(1, completed.returncode)
                        self.assertEqual("failed", report["status"])
                        self.assertIn("'Unrelated' reported Passed", report["problems"][0])
                        self.assertIn(repr(value), report["problems"][0])
                    elif attribute == "runstate" and value.strip() == "NotRunnable":
                        self.assertEqual(1, completed.returncode)
                        self.assertEqual("failed", report["status"])
                        self.assertIn(f"'Unrelated' reported invalid runstate {value!r}", report["problems"][0])
                    else:
                        self.assertEqual(0, completed.returncode)
                        self.assertEqual("verified", report["status"])

    def test_reconciles_optional_aggregate_counts_with_nested_cases(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" '
            'result="Passed"/>'
            for name in CASES
        )
        # Counts describe every case, including ones that do not appear in the scene report.
        cases += '<test-case name="Unrelated" result="Skipped"/>'
        for tag in ("test-run", "test-suite"):
            for attributes, wrong_counter in (
                (f'total="{len(CASES) + 1}" passed="{len(CASES)}" skipped="1"', None),
                (f'total="{len(CASES)}"', "total"),
                (f'passed="{len(CASES) - 1}"', "passed"),
                ('skipped="0"', "skipped"),
                ('passed="invalid"', "passed"),
                ('skipped="0_1"', "skipped"),
                ('skipped="١"', "skipped"),
                ('failed="0_0"', "failed"),
            ):
                with self.subTest(tag=tag, attributes=attributes):
                    aggregate = f'<{tag} {attributes}><test-suite>{cases}</test-suite></{tag}>'
                    xml = (aggregate if tag == "test-run" else f"<test-run>{aggregate}</test-run>").encode()
                    completed, report = self.run_readback({}, source_xml=xml)
                    self.assertEqual(hashlib.sha256(xml).hexdigest(), report["sha256"])
                    if wrong_counter is None:
                        self.assertEqual(0, completed.returncode)
                        self.assertEqual("verified", report["status"])
                    else:
                        self.assertEqual(1, completed.returncode)
                        self.assertEqual("failed", report["status"])
                        self.assertIn(f"NUnit {tag}", report["problems"][0])
                        self.assertIn(wrong_counter, report["problems"][0])

    def test_rejects_passed_aggregate_with_skip_label(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed"/>'
            for name in CASES
        )
        for tag in ("test-run", "test-suite"):
            for label in ("Ignored", "Explicit", " Ignored ", " Explicit "):
                for attrs in (f'result="Passed:{label}"', f'result="Passed" label="{label}"'):
                    with self.subTest(tag=tag, attrs=attrs):
                        xml = (f'<{tag} {attrs}>{cases}</{tag}>' if tag == "test-run" else
                               f'<test-run><{tag} {attrs}>{cases}</{tag}></test-run>').encode()
                        completed, report = self.run_readback({}, source_xml=xml)
                        self.assertEqual(1, completed.returncode)
                        self.assertEqual("failed", report["status"])
                        self.assertIn(f"NUnit {tag}", report["problems"][0])
                        self.assertIn(f"skip label {label!r}", report["problems"][0])
                        self.assertEqual(hashlib.sha256(xml).hexdigest(), report["sha256"])

    def test_rejects_nunit_failure_labels_despite_passing_scene_cases(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" '
            'result="Passed"/>'
            for name in CASES
        )
        for label in ("Error", "Cancelled", "Invalid"):
            for xml_label in (label, f" {label}&#x9;"):
                labeled_cases = cases.replace('result="Passed"', f'result="Passed" label="{xml_label}"', 1)
                for xml in (
                    f'<test-run result="Passed:{xml_label}">{cases}</test-run>',
                    f'<test-run><test-suite result="Passed" label="{xml_label}">{cases}</test-suite></test-run>',
                    f'<test-run>{labeled_cases}</test-run>',
                    f'<test-run>{cases}<test-case name="Other" result="Skipped" label="{xml_label}"/></test-run>',
                ):
                    with self.subTest(xml=xml):
                        completed, report = self.run_readback({}, source_xml=xml.encode())
                        self.assertEqual(1, completed.returncode)
                        self.assertEqual("failed", report["status"])
                        self.assertIn(f"failure label {label!r}", report["problems"][0])
                        self.assertEqual(hashlib.sha256(xml.encode()).hexdigest(), report["sha256"])

    def test_rejects_explicit_failure_records_even_when_scene_cases_pass(self):
        tests = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed"/>'
            for name in CASES
        )
        failure = "<failure><message>Teardown failed</message></failure>"
        for context in (failure, f'<test-suite result="Passed">{failure}</test-suite>'):
            with self.subTest(context=context):
                xml = f'<test-run result="Passed">{tests}{context}</test-run>'.encode()
                completed, report = self.run_readback({}, source_xml=xml)
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn("explicit failure record", report["problems"][0])
                self.assertEqual(hashlib.sha256(xml).hexdigest(), report["sha256"])

    def test_rejects_failed_assertions_outside_the_reviewed_scene_cases(self):
        for result in ("Failed", "Error", "Inconclusive", "Warning", "Passed"):
            with self.subTest(result=result):
                extra = ('<test-suite result="Passed"><test-case fullname="Other.Test" result="Passed">'
                         f'<assertions><assertion result="{result}"/></assertions></test-case></test-suite>')
                completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), additional_xml=extra)
                if result in {"Warning", "Passed"}:
                    self.assertEqual(0, completed.returncode, completed.stderr)
                else:
                    self.assertEqual(1, completed.returncode)
                    self.assertEqual("failed", report["status"])
                    self.assertIn(f"assertion reported {result}", report["problems"][0])

    def test_rejects_missing_or_unrecognized_assertion_verdicts(self):
        for attributes in ("", ' result=""', ' result="failed"', ' result="Unknown"'):
            with self.subTest(attributes=attributes):
                extra = (f'<test-case fullname="Other.Test" result="Passed"><assertions>'
                         f'<assertion{attributes}/></assertions></test-case>')
                completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), additional_xml=extra)
                self.assertEqual(1, completed.returncode)
                self.assertIn("invalid NUnit assertion result", report["problems"][0])

    def test_rejects_failed_assertions_even_when_misplaced(self):
        for assertion in (
            '<assertion result="Failed"/>',
            '<metadata><assertions><assertion result="Error"/></assertions></metadata>',
            '<assertions><metadata><assertion result="Inconclusive"/></metadata></assertions>',
        ):
            with self.subTest(assertion=assertion):
                extra = f'<test-case fullname="Other.Test" result="Passed">{assertion}</test-case>'
                completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), additional_xml=extra)
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn("NUnit assertion reported", report["problems"][0])

    def test_rejects_namespaced_assertion_evidence(self):
        for assertion in (
            '<n:assertions xmlns:n="urn:other"><assertion result="Failed"/></n:assertions>',
            '<assertions xmlns:n="urn:other"><n:assertion result="Failed"/></assertions>',
            '<assertions xmlns:n="urn:other"><assertion n:result="Failed"/></assertions>',
        ):
            with self.subTest(assertion=assertion):
                extra = f'<test-case fullname="Other.Test" result="Passed">{assertion}</test-case>'
                completed, report = self.run_readback(dict.fromkeys(CASES, "Passed"), additional_xml=extra)
                self.assertEqual(1, completed.returncode)
                self.assertIn("unexpected namespaced NUnit", report["problems"][0])

    def test_rejects_namespaced_nunit_result_elements_in_green_artifact(self):
        results = dict.fromkeys(CASES, "Passed")
        for node in (
            '<n:test-case xmlns:n="urn:example:nunit" name="bad" result="Failed"/>',
            '<test-suite xmlns="urn:example:nunit" result="Failed"/>',
            '<n:test-run xmlns:n="urn:example:nunit" result="Failed"/>',
            '<failure xmlns="urn:example:nunit"><message>Teardown failed</message></failure>',
        ):
            with self.subTest(node=node):
                completed, report = self.run_readback(results, additional_xml=node)
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn("unexpected namespaced NUnit element", report["problems"][0])

    def test_rejects_namespaced_nunit_evidence_attributes(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" '
            'result="Passed"/>'
            for name in CASES
        )
        for tag, attribute, value, xml in (
            ("test-run", "failed", "1", '<test-run n:failed="1">{cases}</test-run>'),
            ("test-suite", "runstate", "Ignored",
             '<test-run><test-suite n:runstate="Ignored">{cases}</test-suite></test-run>'),
            ("test-case", "classname", "OtherFixture",
             '<test-run>{cases}</test-run>'),
        ):
            with self.subTest(tag=tag, attribute=attribute, value=value):
                evidence = cases.replace('result="Passed"', f'result="Passed" n:{attribute}="{value}"', 1) \
                    if tag == "test-case" else cases
                xml = xml.format(cases=evidence).replace("<test-run", '<test-run xmlns:n="urn:example:nunit"', 1)
                completed, report = self.run_readback({}, source_xml=xml.encode())
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn(f"'{{urn:example:nunit}}{attribute}' on {tag}", report["problems"][0])

    def test_accepts_namespaced_metadata_that_does_not_supply_nunit_evidence(self):
        cases = "".join(
            f'<test-case methodname="{name}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" '
            'result="Passed" n:annotation="note"/>'
            for name in CASES
        )
        xml = ('<test-run xmlns:n="urn:example:nunit">'
               f'<properties n:result="metadata"/>{cases}</test-run>').encode()
        completed, report = self.run_readback({}, source_xml=xml)
        self.assertEqual(0, completed.returncode, completed.stderr)
        self.assertEqual("verified", report["status"])

    def test_rejects_passing_scene_cases_with_skip_metadata(self):
        for attribute, value in (
            ("runstate", "Ignored"), ("runstate", "NotRunnable"), ("runstate", "Skipped"),
            ("label", "Ignored"), ("label", "Explicit"),
        ):
            with self.subTest(attribute=attribute, value=value):
                results = {name: "Passed" for name in CASES if name != ROAD_BEAR_TEST}
                case = (f'<test-case methodname="{ROAD_BEAR_TEST}" '
                        f'classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" '
                        f'result="Passed" {attribute}="{value}"/>')
                completed, report = self.run_readback(results, additional_xml=case)
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn(ROAD_BEAR_TEST, report["problems"][0])
                self.assertIn(value, report["problems"][0])
                self.assertFalse(any(c["test"] == ROAD_BEAR_TEST for c in report["cases"]))

    def test_entry_journey_checkpoint_is_reported_as_required_evidence(self):
        for verdict, status in (("Passed", "verified"), ("Skipped", "unverified"),
                                ("Failed", "failed"), (None, "failed")):
            with self.subTest(verdict=verdict):
                results = {name: "Passed" for name in CASES if name != ENTRY_CHECKPOINT_TEST}
                if verdict is not None:
                    results[ENTRY_CHECKPOINT_TEST] = verdict
                completed, report = self.run_readback(results)
                self.assertEqual(1 if status == "failed" else 0, completed.returncode)
                self.assertEqual(status, report["status"])
                if verdict is None:
                    self.assertIn(f"missing: {ENTRY_CHECKPOINT_TEST}", report["problems"])
                else:
                    case, = (case for case in report["cases"] if case["test"] == ENTRY_CHECKPOINT_TEST)
                    self.assertEqual(("Entry journey checkpoint", verdict), (case["scene"], case["result"]))

    def test_hunter_rescue_is_reported_as_required_evidence(self):
        for verdict, status in (("Passed", "verified"), ("Skipped", "unverified"),
                                ("Failed", "failed"), (None, "failed")):
            with self.subTest(verdict=verdict):
                results = {name: "Passed" for name in CASES if name != HUNTER_RESCUE_TEST}
                if verdict is not None:
                    results[HUNTER_RESCUE_TEST] = verdict
                completed, report = self.run_readback(results)
                self.assertEqual(1 if status == "failed" else 0, completed.returncode)
                self.assertEqual(status, report["status"])
                if verdict is None:
                    self.assertIn(f"missing: {HUNTER_RESCUE_TEST}", report["problems"])
                else:
                    case, = (case for case in report["cases"] if case["test"] == HUNTER_RESCUE_TEST)
                    self.assertEqual(("Road bear encounter", verdict), (case["scene"], case["result"]))

    def test_brennerhof_verdict_controls_scene_readback(self):
        for verdict, expected in (
            ("Passed", "verified"), ("Skipped", "unverified"),
            ("Failed", "failed"), (None, "failed"),
        ):
            with self.subTest(verdict=verdict):
                results = {name: "Passed" for name in CASES if name != BRENNERHOF_TEST}
                if verdict is not None:
                    results[BRENNERHOF_TEST] = verdict
                completed, report = self.run_readback(results)
                self.assertEqual(0 if expected != "failed" else 1, completed.returncode)
                self.assertEqual(expected, report["status"])
                if verdict is None:
                    self.assertIn(f"missing: {BRENNERHOF_TEST}", report["problems"])
                else:
                    case, = (case for case in report["cases"] if case["test"] == BRENNERHOF_TEST)
                    self.assertEqual(("Brennerhof", verdict), (case["scene"], case["result"]))

    def test_road_bear_hit_reaction_controls_scene_readback(self):
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        reason = "Private RoadBear asset is not installed."
        for verdict, status in (("Passed", "verified"), ("Skipped", "unverified"),
                                ("Failed", "failed"), (None, "failed")):
            with self.subTest(verdict=verdict):
                results = {name: "Passed" for name in CASES if name != ROAD_BEAR_TEST}
                identity = f'methodname="{ROAD_BEAR_TEST}" classname="{fixture}" fullname="{fixture}.{ROAD_BEAR_TEST}"'
                message = f"<reason><message>{reason}</message></reason>" if verdict == "Skipped" else ""
                xml = f'<test-case {identity} result="{verdict}">{message}</test-case>' if verdict else ""
                completed, report = self.run_readback(results, additional_xml=xml)
                self.assertEqual(1 if status == "failed" else 0, completed.returncode)
                self.assertEqual(status, report["status"])
                if verdict is None:
                    self.assertIn(f"missing: {ROAD_BEAR_TEST}", report["problems"])
                else:
                    case, = (case for case in report["cases"] if case["test"] == ROAD_BEAR_TEST)
                    self.assertEqual(("Road bear encounter", verdict), (case["scene"], case["result"]))
                    if verdict == "Skipped":
                        self.assertEqual(reason, case["message"])

    def test_hunter_visibility_verdict_controls_scene_readback(self):
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        reason = "Requires the private hunter (Resources/ARE/Visuals/RoadHunter)"
        for verdict, status in (("Passed", "verified"), ("Skipped", "unverified"),
                                ("Failed", "failed"), (None, "failed")):
            with self.subTest(verdict=verdict):
                results = {name: "Passed" for name in CASES if name != HUNTER_TEST}
                identity = f'methodname="{HUNTER_TEST}" classname="{fixture}" fullname="{fixture}.{HUNTER_TEST}"'
                message = f"<reason><message>{reason}</message></reason>" if verdict == "Skipped" else ""
                xml = f'<test-case {identity} result="{verdict}">{message}</test-case>' if verdict else ""
                completed, report = self.run_readback(results, additional_xml=xml)
                self.assertEqual(1 if status == "failed" else 0, completed.returncode)
                self.assertEqual(status, report["status"])
                if verdict is None:
                    self.assertIn(f"missing: {HUNTER_TEST}", report["problems"])
                else:
                    case, = (case for case in report["cases"] if case["test"] == HUNTER_TEST)
                    self.assertEqual(("Road bear encounter", verdict), (case["scene"], case["result"]))
                    if verdict == "Skipped":
                        self.assertEqual(reason, case["message"])

    def test_armed_animation_verdicts_control_scene_readback(self):
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        reason = "The private hero weapon grip set is not installed."
        for name in ANIMATION_TESTS:
            for verdict, status in (("Passed", "verified"), ("Skipped", "unverified"),
                                    ("Failed", "failed"), (None, "failed")):
                with self.subTest(name=name, verdict=verdict):
                    results = {case: "Passed" for case in CASES if case != name}
                    identity = f'methodname="{name}" classname="{fixture}" fullname="{fixture}.{name}"'
                    message = f"<reason><message>{reason}</message></reason>" if verdict == "Skipped" else ""
                    xml = f'<test-case {identity} result="{verdict}">{message}</test-case>' if verdict else ""
                    completed, report = self.run_readback(results, additional_xml=xml)
                    self.assertEqual(1 if status == "failed" else 0, completed.returncode)
                    self.assertEqual(status, report["status"])
                    if verdict is None:
                        self.assertIn(f"missing: {name}", report["problems"])
                    else:
                        matches = [case for case in report["cases"] if case["test"] == name]
                        self.assertEqual(1, len(matches))
                        case = matches[0]
                        self.assertEqual(("Hero animation", verdict), (case["scene"], case["result"]))
                        if verdict == "Skipped":
                            self.assertEqual(reason, case["message"])

    def test_records_private_scene_skips_as_unverified_without_failing_smoke(self):
        result, report = self.run_readback({name: "Skipped" for name in CASES})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("remain unverified", result.stdout)
        self.assertEqual(["Skipped"] * len(CASES), [case["result"] for case in report["cases"]])

    def test_report_distinguishes_verified_unverified_and_failed_scenes(self):
        for result, expected in (
            ("Passed", "verified"),
            ("Skipped", "unverified"),
            ("Failed", "failed"),
            (None, "failed"),
        ):
            with self.subTest(result=result):
                results = {name: "Passed" for name in CASES[1:]}
                if result is not None:
                    results[CASES[0]] = result
                completed, report = self.run_readback(results)
                self.assertEqual(expected != "failed", completed.returncode == 0)
                self.assertEqual(expected, report.get("status"))

    def test_rejects_a_failed_private_scene_check(self):
        results = {name: "Passed" for name in CASES}
        results[CASES[0]] = "Failed"
        result, report = self.run_readback(results)
        self.assertNotEqual(0, result.returncode)
        self.assertEqual("Failed", report["cases"][0]["result"])

    def test_records_nunit_skip_reason_in_scene_report(self):
        reason = "Private scene art is not installed."
        result, report = self.run_readback(
            {name: "Passed" for name in CASES[1:]},
            additional_xml=f'<test-case methodname="{CASES[0]}" '
                           'classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Skipped">'
                           f"<reason><message>{reason}</message></reason></test-case>",
        )
        self.assertEqual(0, result.returncode, result.stderr)
        skipped = next(case for case in report["cases"] if case["test"] == CASES[0])
        self.assertEqual(("Skipped", reason), (skipped["result"], skipped["message"]))

    def test_rejects_missing_scene_check(self):
        result, _ = self.run_readback({name: "Passed" for name in CASES[:-1]})
        self.assertNotEqual(0, result.returncode)

    def test_report_identifies_source_xml_even_when_all_scene_checks_are_missing(self):
        result, report = self.run_readback({}, additional_xml='<test-case fullname="Other.Check" result="Passed" />')
        self.assertNotEqual(0, result.returncode)
        self.assertIn("missing:", result.stderr)
        self.assertEqual([], report["cases"])
        expected_xml = b'<test-run><test-case fullname="Other.Check" result="Passed" /></test-run>'
        self.assertEqual("artifacts/playmode-results.xml", Path(*Path(report["xml"]).parts[-2:]).as_posix())
        self.assertEqual(hashlib.sha256(expected_xml).hexdigest(), report["sha256"])

    def test_rejects_invalid_nunit_document_and_preserves_source_evidence(self):
        scene_cases = "".join(
            f'<test-case methodname="{name}" '
            'classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Passed" />'
            for name in CASES
        )
        for xml, problem in (
            (b"<test-run>", "malformed NUnit XML"),
            (b'<?xml version="1.0" encoding="unknown"?><test-run/>', "malformed NUnit XML"),
            (b'<?xml version="1.0" encoding="Shift_JIS"?><test-run/>', "malformed NUnit XML"),
            (f"<other>{scene_cases}</other>".encode(), "expected NUnit test-run root"),
        ):
            with self.subTest(xml=xml):
                result, report = self.run_readback({}, source_xml=xml)
                self.assertNotEqual(0, result.returncode)
                self.assertIn(problem, result.stderr)
                self.assertEqual("failed", report["status"])
                self.assertEqual([problem], report["problems"])
                self.assertEqual([], report["cases"])
                self.assertEqual("playmode-results.xml", Path(report["xml"]).name)
                self.assertEqual(hashlib.sha256(xml).hexdigest(), report["sha256"])

    def test_foreign_fixture_cannot_replace_a_missing_scene_check(self):
        result, report = self.run_readback(
            {name: "Passed" for name in CASES[:-1]},
            additional_xml=f'<test-case methodname="{CASES[-1]}" '
                           'classname="Other.EntryJourneyRuntimeTests" result="Passed" />',
        )
        self.assertNotEqual(0, result.returncode)
        self.assertNotIn(CASES[-1], {case["test"] for case in report["cases"]})

    def test_enclosing_scene_fixture_exposes_a_conflicting_case_identity(self):
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        method = ROAD_BEAR_TEST
        for fixture_name, case_identity, conflict in (
            (fixture, f'methodname="{method}"', True),
            (fixture, f'classname="Other.Fixture" name="{method}"', True),
            ("Other.Fixture", f'classname="Other.Fixture" name="{method}"', False),
        ):
            with self.subTest(fixture_name=fixture_name, case_identity=case_identity):
                result, report = self.run_readback(
                    dict.fromkeys(CASES, "Passed"),
                    additional_xml=f'<test-suite type="TestFixture" fullname="{fixture_name}">'
                                   f'<test-case id="extra" {case_identity} result="Skipped"/>'
                                   '</test-suite>',
                )
                if conflict:
                    self.assertEqual(1, result.returncode)
                    self.assertEqual("failed", report["status"])
                    self.assertIn(f"conflicting identity: {method}", report["problems"])
                else:
                    self.assertEqual(0, result.returncode, result.stderr)
                    self.assertEqual("verified", report["status"])

    def test_scene_case_must_agree_with_its_enclosing_fixture(self):
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        method = CASES[-1]
        for suite_type, attributes, conflict in (
            ("TestFixture", f'classname="{fixture}" fullname="{fixture}"', False),
            ("TestFixture", 'name="EntryJourneyRuntimeTests"', False),
            ("TestFixture", 'name=" OtherFixture "', True),
            ("TestFixture", 'name="OtherFixture" classname=" " fullname=" "', True),
            ("TestFixture", f'name="Display alias" fullname="{fixture}"', False),
            ("TestFixture", 'classname="Other.Fixture"', True),
            ("TestFixture", 'fullname="Other.Fixture"', True),
            ("TestFixture", f'classname="{fixture}" fullname="Other.Fixture"', True),
            (" &#x9;TestFixture ", 'fullname="Other.Fixture"', True),
            (" &#x9;TestFixture ", f'fullname="{fixture}"', False),
            ("ParameterizedFixture", 'fullname="Other.Fixture"', False),
        ):
            with self.subTest(suite_type=suite_type, attributes=attributes):
                contents = (f'<test-suite type="{suite_type}" {attributes}>'
                            '<test-suite type="ParameterizedMethod" fullname="Wrapper">'
                            f'<test-case methodname="{method}" classname="{fixture}" result="Passed"/>'
                            '</test-suite></test-suite>')
                result, report = self.run_readback(dict.fromkeys(CASES[:-1], "Passed"), additional_xml=contents)
                self.assertEqual(int(conflict), result.returncode)
                self.assertEqual("failed" if conflict else "verified", report["status"])
                self.assertEqual(not conflict, method in {case["test"] for case in report["cases"]})
                if conflict:
                    self.assertIn(f"conflicting identity: {method}", report["problems"])

    def test_anonymous_nested_fixture_keeps_the_enclosing_fixture_identity(self):
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        method = CASES[-1]
        for outer in (fixture, "Other.Fixture"):
            with self.subTest(outer=outer):
                contents = (f'<test-suite type="TestFixture" fullname="{outer}">'
                            '<test-suite type="TestFixture" name=" ">'
                            f'<test-case methodname="{method}" classname="{fixture}" result="Passed"/>'
                            '</test-suite></test-suite>')
                result, report = self.run_readback(dict.fromkeys(CASES[:-1], "Passed"), additional_xml=contents)
                if outer == fixture:
                    self.assertEqual(0, result.returncode, result.stderr)
                    self.assertEqual("verified", report["status"])
                else:
                    self.assertEqual(1, result.returncode, result.stderr)
                    self.assertEqual("failed", report["status"])
                    self.assertIn(f"conflicting identity: {method}", report["problems"])

    def test_rejects_multiple_verdicts_for_the_same_scene_check(self):
        result, report = self.run_readback(
            {name: "Passed" for name in CASES},
            additional_xml=f'<test-case methodname="{CASES[0]}" '
                           'classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="Skipped" />',
        )
        self.assertNotEqual(0, result.returncode)
        self.assertIn(f"duplicate: {CASES[0]}", result.stderr)
        self.assertEqual(["Passed", "Skipped"],
                         [case["result"] for case in report["cases"] if case["test"] == CASES[0]])

    def test_rejects_a_scene_check_with_conflicting_nunit_short_name(self):
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        method = CASES[-1]
        for fullname in ("", f' fullname="{fixture}.{method}"'):
            with self.subTest(fullname=fullname):
                completed, report = self.run_readback(
                    {name: "Passed" for name in CASES[:-1]},
                    additional_xml=f'<test-case methodname="{method}" classname="{fixture}"'
                                   f'{fullname} name="OtherTest" result="Passed"/>',
                )
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn(f"conflicting identity: {method}", report["problems"])
                self.assertNotIn(method, [case["test"] for case in report["cases"]])

    def test_rejects_a_scene_check_with_conflicting_nunit_identity(self):
        result, report = self.run_readback(
            {name: "Passed" for name in CASES[:-1]},
            additional_xml=f'<test-case methodname="{CASES[-1]}" '
                           'classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" '
                           f'fullname="Other.EntryJourneyRuntimeTests.{CASES[-1]}" result="Passed" />',
        )
        self.assertNotEqual(0, result.returncode)
        self.assertIn(f"conflicting identity: {CASES[-1]}", result.stderr)
        self.assertNotIn(CASES[-1], {case["test"] for case in report["cases"]})

    def test_rejects_conflicting_class_or_method_for_an_expected_fullname(self):
        name = CASES[0]
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        for classname, method in (("Other.EntryJourneyRuntimeTests", name), (fixture, "OtherMethod")):
            with self.subTest(classname=classname, method=method):
                result, _ = self.run_readback(
                    {case: "Passed" for case in CASES},
                    additional_xml=f'<test-case methodname="{method}" classname="{classname}" '
                                   f'fullname="{fixture}.{name}" result="Failed" />',
                )
                self.assertNotEqual(0, result.returncode)
                self.assertIn(f"conflicting identity: {name}", result.stderr)

    def test_checks_scene_short_name_when_method_does_not_match(self):
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        method = ENTRY_CHECKPOINT_TEST
        for classname, method_attribute, short_name, conflict in (
            (fixture, 'methodname="OtherTest"', method, True),
            (fixture, "", method, True),
            (fixture, 'methodname="OtherTest"', f" &#x9;{method} ", True),
            ("OtherFixture", 'methodname="OtherTest"', method, False),
            (fixture, 'methodname="OtherTest"', "OtherTest", False),
        ):
            with self.subTest(classname=classname, method_attribute=method_attribute, name=short_name):
                completed, report = self.run_readback(
                    dict.fromkeys(CASES, "Passed"),
                    additional_xml=f'<test-case {method_attribute} classname="{classname}" '
                                   f'name="{short_name}" result="Passed"/>',
                )
                self.assertEqual(int(conflict), completed.returncode, completed.stderr)
                self.assertEqual("failed" if conflict else "verified", report["status"])
                self.assertEqual(len(CASES), len(report["cases"]))
                if conflict:
                    self.assertIn(f"conflicting identity: {method}", report["problems"])

    def test_checks_padded_class_or_method_for_an_additional_scene_case(self):
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        method = ENTRY_CHECKPOINT_TEST
        for classname, methodname, name, conflict in (
            (f" &#x9;{fixture} ", method, "OtherName", True),
            (fixture, f" &#x9;{method} ", "OtherName", True),
            (f" {fixture} ", "OtherMethod", method, True),
            (" Other.Fixture ", f" {method} ", method, False),
        ):
            with self.subTest(classname=classname, methodname=methodname, name=name):
                completed, report = self.run_readback(
                    dict.fromkeys(CASES, "Passed"),
                    additional_xml=f'<test-case classname="{classname}" methodname="{methodname}" '
                                   f'name="{name}" result="Passed"/>',
                )
                self.assertEqual(int(conflict), completed.returncode, completed.stderr)
                self.assertEqual("failed" if conflict else "verified", report["status"])
                self.assertEqual(len(CASES), len(report["cases"]))
                if conflict:
                    self.assertIn(f"conflicting identity: {method}", report["problems"])

    def test_rejects_a_conflicting_scene_fullname_with_surrounding_whitespace(self):
        method = CASES[0]
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        for classname, other_method in (("Other.Fixture", method), (fixture, "OtherMethod")):
            with self.subTest(classname=classname, method=other_method):
                completed, report = self.run_readback(
                    {case: "Passed" for case in CASES},
                    additional_xml=f'<test-case id="foreign" methodname="{other_method}" '
                                   f'classname="{classname}" fullname=" &#x9;{fixture}.{method} " result="Passed"/>',
                )
                self.assertEqual(1, completed.returncode)
                self.assertEqual("failed", report["status"])
                self.assertIn(f"conflicting identity: {method}", report["problems"])
                self.assertEqual(len(CASES), len(report["cases"]))

    def test_report_records_why_scene_evidence_was_rejected(self):
        name = CASES[0]
        fixture = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests"
        result, report = self.run_readback(
            {case: "Failed" if case == CASES[1] else "Passed" for case in CASES if case != CASES[2]},
            additional_xml=f'<test-case methodname="OtherMethod" classname="{fixture}" '
                           f'fullname="{fixture}.{name}" result="Passed" />'
                           f'<test-case methodname="{name}" classname="{fixture}" result="Skipped" />',
        )
        self.assertNotEqual(0, result.returncode)
        self.assertEqual([
            f"conflicting identity: {name}",
            f"missing: {CASES[2]}",
            f"duplicate: {name}",
            f"failed: {CASES[1]}",
        ], report["problems"])

    def test_does_not_fill_a_missing_scene_from_another_xml(self):
        result, report = self.run_readback(
            {name: "Passed" for name in CASES[:-1]},
            {CASES[-1]: "Passed"},
        )
        self.assertNotEqual(0, result.returncode)
        self.assertEqual(set(CASES[:-1]), {case["test"] for case in report["cases"]})

    def test_ignores_conflicting_verdict_in_another_xml(self):
        result, report = self.run_readback(
            {name: "Passed" for name in CASES},
            {CASES[0]: "Failed"},
        )
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(len(CASES), len(report["cases"]))
        self.assertEqual({"playmode-results.xml"}, {Path(case["xml"]).name for case in report["cases"]})


if __name__ == "__main__":
    unittest.main()
