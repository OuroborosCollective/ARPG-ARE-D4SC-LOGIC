import io
import json
import os
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import patch

from scripts.ci.validate_unity_playmode import main, validate


GREEN_XML = '''<?xml version="1.0"?><test-run result="Skipped:Ignored" total="2" passed="1" failed="0" inconclusive="0" skipped="1"><test-case fullname="ok" result="Passed"/><test-case fullname="skip" result="Skipped"/></test-run>'''
RED_XML = '''<?xml version="1.0"?><test-run total="2" passed="1" failed="1" inconclusive="0" skipped="0"><test-case fullname="bad" result="Failed"/><test-case fullname="ok" result="Passed"/></test-run>'''
GREEN_LOG = "Test run completed. Exiting with code 0 (Passed).\n"


class UnityPlayModeValidatorTests(unittest.TestCase):
    def _fixture(self, xml, log=GREEN_LOG):
        folder = tempfile.TemporaryDirectory()
        root = Path(folder.name)
        (root / "playmode-results.xml").write_text(xml, encoding="utf-8")
        (root / "playmode.log").write_text(log, encoding="utf-8")
        return folder, root

    def test_accepts_green_result_after_cleanup_failure(self):
        folder, root = self._fixture(GREEN_XML)
        self.addCleanup(folder.cleanup)
        result = validate(root, "failure")
        self.assertEqual({"total": 2, "passed": 1, "failed": 0, "inconclusive": 0, "skipped": 1}, result)

    def test_rejects_artifacts_when_a_subdirectory_cannot_be_scanned(self):
        folder, root = self._fixture(GREEN_XML)
        with folder:
            blocked = root / "unreadable"
            blocked.mkdir()
            (blocked / "playmode-results.xml").write_text(RED_XML, encoding="utf-8")
            scan_directory = os.scandir

            def scan(path):
                if Path(path) == blocked:
                    raise PermissionError(13, "Permission denied", str(blocked))
                return scan_directory(path)

            # Simulate the filesystem error even when the test runner is privileged.
            with patch("os.scandir", side_effect=scan):
                for outcome in ("success", "failure"):
                    with self.subTest(outcome=outcome), redirect_stdout(io.StringIO()):
                        self.assertEqual(1, main([str(root), "--action-outcome", outcome]))
                        report = json.loads((root / "playmode-validation-failure.json").read_text(encoding="utf-8"))
                        self.assertEqual("failed", report["status"])
                        self.assertEqual(outcome, report["actionOutcome"])
                        self.assertIn(str(blocked), report["problem"])

    def test_rejects_result_and_log_from_different_directories(self):
        folder, root = self._fixture(GREEN_XML)
        with folder:
            other = root / "other-run"
            other.mkdir()
            (root / "playmode.log").rename(other / "playmode.log")
            for outcome in ("success", "failure"):
                with self.subTest(outcome=outcome):
                    with self.assertRaisesRegex(ValueError, "same directory"):
                        validate(root, outcome)

    def test_rejects_artifact_links_to_another_attempt(self):
        for filename in ("playmode-results.xml", "playmode.log"):
            folder, root = self._fixture(GREEN_XML)
            with folder, tempfile.TemporaryDirectory() as other:
                artifact = root / filename
                previous = Path(other) / filename
                previous.write_bytes(artifact.read_bytes())
                artifact.unlink()
                artifact.symlink_to(previous)
                for outcome in ("success", "failure"):
                    with self.subTest(filename=filename, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "regular file"):
                            validate(root, outcome)

    def test_rejects_linked_attempt_directory_without_writing_through_it(self):
        folder, previous = self._fixture(GREEN_XML)
        with folder, tempfile.TemporaryDirectory() as workspace:
            attempt = Path(workspace) / "attempt"
            attempt.symlink_to(previous, target_is_directory=True)
            for outcome in ("success", "failure"):
                with self.subTest(outcome=outcome), redirect_stdout(io.StringIO()) as output:
                    self.assertEqual(1, main([str(attempt), "--action-outcome", outcome]))
                    self.assertIn("symbolic link", output.getvalue())
            self.assertFalse((previous / "playmode-validation-failure.json").exists())

    def test_rejects_empty_or_blank_unity_log_even_when_results_pass(self):
        for log in ("", " \n\t\n", "\ufeff", "\ufeff \n\t\n"):
            folder, root = self._fixture(GREEN_XML, log)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(log=log, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "PlayMode log is empty"):
                            validate(root, outcome)

    def test_rejects_logs_containing_only_utf8_segment_boms_and_whitespace(self):
        for log in ("\ufeff\ufeff", "\ufeff \ufeff\r\n\t", "\n \ufeff\t\n\ufeff\n"):
            folder, root = self._fixture(GREEN_XML, log)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(log=log, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "PlayMode log is empty"):
                            validate(root, outcome)

    def test_blank_bom_segments_do_not_hide_a_physical_success_marker(self):
        folder, root = self._fixture(GREEN_XML, "\ufeff\ufeff\n" + GREEN_LOG + "\t\ufeff")
        with folder:
            self.assertEqual(1, validate(root, "failure")["passed"])

    def test_rejects_invalid_utf8_playmode_logs(self):
        for log in (b"\xff\xfe", GREEN_LOG.encode("utf-8") + b"\xe2\x82"):
            folder, root = self._fixture(GREEN_XML)
            with folder:
                (root / "playmode.log").write_bytes(log)
                for outcome in ("success", "failure"):
                    with self.subTest(log=log, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "invalid UTF-8"):
                            validate(root, outcome)

    def test_rejects_nul_bytes_in_playmode_logs(self):
        abort = "Aborting batchmode due to failure: Editor crashed"
        for log in ("\0", "\0" + abort + "\n" + GREEN_LOG, GREEN_LOG + "\0"):
            folder, root = self._fixture(GREEN_XML, log)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(log=log, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "PlayMode log contains a NUL byte"):
                            validate(root, outcome)

    def test_rejects_run_with_only_skipped_tests(self):
        xml = '<test-run total="1" passed="0" failed="0" inconclusive="0" skipped="1"><test-case fullname="skip" result="Skipped"/></test-run>'
        folder, root = self._fixture(xml)
        self.addCleanup(folder.cleanup)
        for outcome in ("success", "failure"):
            with self.subTest(outcome=outcome), self.assertRaisesRegex(ValueError, "no passed tests"):
                validate(root, outcome)

    def test_rejects_summary_without_test_cases(self):
        summary_only = GREEN_XML[:GREEN_XML.index("<test-case")] + "</test-run>"
        folder, root = self._fixture(summary_only)
        self.addCleanup(folder.cleanup)
        for outcome in ("success", "failure"):
            with self.subTest(outcome=outcome), self.assertRaisesRegex(ValueError, "test-case counts"):
                validate(root, outcome)

    def test_rejects_result_entries_without_a_test_identity(self):
        for name, result in (("ok", "Passed"), ("skip", "Skipped")):
            for identity in ("", 'id=" " name=" " fullname=" " '):
                xml = GREEN_XML.replace(f'fullname="{name}" ', identity)
                folder, root = self._fixture(xml)
                with folder:
                    for outcome in ("success", "failure"):
                        with self.subTest(result=result, identity=identity, outcome=outcome):
                            with self.assertRaisesRegex(ValueError, "test-case.*no test identity"):
                                validate(root, outcome)

    def test_accepts_legacy_results_with_only_name_or_id(self):
        for attribute in ("name", "id"):
            folder, root = self._fixture(GREEN_XML.replace("fullname=", f"{attribute}="))
            with folder:
                with self.subTest(attribute=attribute):
                    self.assertEqual(1, validate(root, "success")["passed"])

    def test_rejects_case_results_that_disagree_with_summary(self):
        for changed_case in ('result="Skipped"', 'result="Unknown"', 'label="MissingResult"'):
            with self.subTest(changed_case=changed_case):
                xml = GREEN_XML.replace('result="Passed"', changed_case)
                folder, root = self._fixture(xml)
                with folder, self.assertRaisesRegex(ValueError, "test-case counts"):
                    validate(root, "success")

    def test_rejects_passing_cases_marked_as_unable_to_run(self):
        for runstate in ("Ignored", "NotRunnable", "Skipped", " Ignored ", " NotRunnable ", " Skipped "):
            xml = GREEN_XML.replace('fullname="ok"', f'fullname="ok" runstate="{runstate}"')
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(runstate=runstate, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, f"ok.*Passed.*{runstate}"):
                            validate(root, outcome)

    def test_rejects_passing_cases_with_nunit_skip_labels(self):
        for label in ("Ignored", "Explicit", " Ignored ", " Explicit "):
            xml = GREEN_XML.replace('result="Passed"/>', f'result="Passed" label="{label}"/>')
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(label=label, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, f"ok.*Passed.*skip label {label!r}"):
                            validate(root, outcome)

    def test_rejects_nunit_failure_labels_despite_green_summary(self):
        for label in ("Error", "Cancelled", "Invalid"):
            for xml_label in (label, f" {label}&#x9;"):
                variants = (
                    GREEN_XML.replace('result="Skipped:Ignored"', f'result="Skipped:{xml_label}"'),
                    GREEN_XML.replace('result="Passed"/>', f'result="Passed" label="{xml_label}"/>'),
                    GREEN_XML.replace('result="Skipped"/>', f'result="Skipped" label="{xml_label}"/>'),
                    GREEN_XML.replace('<test-case fullname="ok" result="Passed"/>',
                                      f'<test-suite result="Passed" label="{xml_label}">'
                                      '<test-case fullname="ok" result="Passed"/></test-suite>'),
                )
                for xml in variants:
                    folder, root = self._fixture(xml)
                    with folder:
                        for outcome in ("success", "failure"):
                            with self.subTest(xml=xml, outcome=outcome):
                                with self.assertRaisesRegex(ValueError, f"failure label {label!r}"):
                                    validate(root, outcome)

    def test_accepts_a_passing_case_with_an_assert_pass_reason(self):
        xml = GREEN_XML.replace(
            'result="Passed"/>',
            'result="Passed"><reason><message>Probe complete.</message></reason></test-case>',
        )
        folder, root = self._fixture(xml)
        with folder:
            for outcome in ("success", "failure"):
                with self.subTest(outcome=outcome):
                    self.assertEqual(1, validate(root, outcome)["passed"])

    def test_accepts_a_passing_explicit_case(self):
        xml = GREEN_XML.replace('fullname="ok"', 'fullname="ok" runstate="Explicit"')
        folder, root = self._fixture(xml)
        with folder:
            self.assertEqual(1, validate(root, "success")["passed"])

    def test_rejects_passed_descendants_of_suites_marked_as_unable_to_run(self):
        for runstate in ("Ignored", "NotRunnable", "Skipped", " Ignored ", " NotRunnable ", " Skipped "):
            cases = GREEN_XML.replace(
                '<test-case fullname="ok" result="Passed"/>',
                f'<test-suite fullname="Fixture" result="Skipped" runstate="{runstate}">'
                '<test-suite result="Passed"><test-case fullname="ok" result="Passed"/>'
                '</test-suite></test-suite>',
            )
            folder, root = self._fixture(cases)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(runstate=runstate, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, f"Fixture.*passed.*{runstate}"):
                            validate(root, outcome)

    def test_rejects_passed_cases_when_the_run_is_marked_as_unable_to_run(self):
        for runstate in ("Ignored", "NotRunnable", "Skipped", " Ignored ", " NotRunnable ", " Skipped "):
            xml = GREEN_XML.replace("<test-run ", f'<test-run runstate="{runstate}" ')
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(runstate=runstate, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, f"NUnit test-run.*passed.*{runstate}"):
                            validate(root, outcome)

    def test_rejects_not_runnable_suite_even_when_reported_as_skipped(self):
        xml = GREEN_XML.replace(
            '<test-case fullname="skip" result="Skipped"/>',
            '<test-suite name="InvalidFixture" result="Skipped" runstate=" NotRunnable ">'
            '<test-case fullname="skip" result="Skipped"/></test-suite>',
        )
        folder, root = self._fixture(xml)
        with folder:
            for outcome in ("success", "failure"):
                with self.subTest(outcome=outcome):
                    with self.assertRaisesRegex(ValueError, "InvalidFixture.*runstate.*NotRunnable"):
                        validate(root, outcome)

    def test_rejects_not_runnable_case_even_when_reported_as_skipped(self):
        xml = GREEN_XML.replace('fullname="skip"', 'fullname="BrokenCase" runstate=" NotRunnable "')
        folder, root = self._fixture(xml)
        with folder:
            for outcome in ("success", "failure"):
                with self.subTest(outcome=outcome):
                    with self.assertRaisesRegex(ValueError, "BrokenCase.*runstate.*NotRunnable"):
                        validate(root, outcome)

    def test_accepts_ignored_suite_containing_only_skipped_cases(self):
        xml = GREEN_XML.replace(
            '<test-case fullname="skip" result="Skipped"/>',
            '<test-suite result="Skipped" runstate="Ignored">'
            '<test-case fullname="skip" result="Skipped"/></test-suite>',
        )
        folder, root = self._fixture(xml)
        with folder:
            self.assertEqual(1, validate(root, "failure")["skipped"])

    def test_rejects_duplicate_case_ids_even_when_summary_matches(self):
        for second_id in ("1-42", " 1-42 ", "&#9;1-42"):
            xml = ('<test-run result="Passed" total="2" passed="2">'
                   '<test-suite result="Passed"><test-case id="1-42" fullname="Fixture.ok" result="Passed"/>'
                   f'<test-case id="{second_id}" fullname="Fixture.ok" result="Passed"/></test-suite></test-run>')
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(outcome=outcome), self.assertRaisesRegex(ValueError, "duplicate NUnit test-case ID"):
                        validate(root, outcome)

    def test_rejects_a_suite_id_reused_by_another_result(self):
        for duplicate in (
            '<test-suite id="1-42" result="Passed"><test-case id="1-43" result="Passed"/></test-suite>',
            '<test-case id="1-42" result="Passed"/>',
        ):
            xml = ('<test-run result="Passed" total="2" passed="2">'
                   '<test-suite id="1-42" result="Passed"><test-case id="1-44" result="Passed"/></test-suite>'
                   f'{duplicate}</test-run>')
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(duplicate=duplicate, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "duplicate NUnit.*ID.*1-42"):
                            validate(root, outcome)

    def test_cli_preserves_rejected_attempt_diagnostic_for_artifact_upload(self):
        for outcome in ("success", "failure"):
            with self.subTest(outcome=outcome), tempfile.TemporaryDirectory() as folder:
                attempt = Path(folder) / "artifacts-attempt"
                with redirect_stdout(io.StringIO()):
                    self.assertEqual(1, main([str(attempt), "--action-outcome", outcome]))
                report_path = attempt / "playmode-validation-failure.json"
                report = json.loads(report_path.read_text(encoding="utf-8"))
                self.assertEqual("failed", report["status"])
                self.assertEqual(outcome, report["actionOutcome"])
                self.assertIn("expected exactly one playmode-results.xml", report["problem"])

    def test_cli_reports_unreadable_nunit_xml_as_a_validation_error(self):
        for encoding in ("unknown-nunit-encoding", "shift_jis", "UTF-8"):
            xml = GREEN_XML.replace('version="1.0"', f'version="1.0" encoding="{encoding}"')
            if encoding == "UTF-8":
                xml = xml.removesuffix("</test-run>")
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    output = io.StringIO()
                    with self.subTest(encoding=encoding, outcome=outcome), redirect_stdout(output):
                        self.assertEqual(1, main([str(root), "--action-outcome", outcome]))
                        self.assertIn("::error::Cannot parse NUnit PlayMode XML", output.getvalue())

    def test_rejects_result_nodes_outside_the_nunit_result_tree(self):
        case = '<test-case fullname="Fixture.ok" result="Passed"/>'
        for misplaced in (
            f"<output>{case}</output>",
            f'<output><test-suite result="Passed">{case}</test-suite></output>',
            f'<test-run result="Passed">{case}</test-run>',
        ):
            xml = f'<test-run result="Passed" total="1" passed="1">{misplaced}</test-run>'
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(misplaced=misplaced, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "unexpected NUnit result node"):
                            validate(root, outcome)

    def test_rejects_namespaced_nunit_result_elements_in_green_artifact(self):
        for node in (
            '<n:test-case xmlns:n="urn:example:nunit" name="bad" result="Failed"/>',
            '<test-suite xmlns="urn:example:nunit" result="Failed"/>',
            '<n:test-run xmlns:n="urn:example:nunit" result="Failed"/>',
            '<failure xmlns="urn:example:nunit"><message>Teardown failed</message></failure>',
        ):
            xml = GREEN_XML.replace("</test-run>", f"{node}</test-run>")
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(node=node, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "unexpected namespaced NUnit element"):
                            validate(root, outcome)

    def test_rejects_namespaced_nunit_evidence_attributes(self):
        for node, attribute in (
            ("test-run", 'n:failed="1"'),
            ("test-suite", 'n:runstate="Ignored"'),
            ("test-case", 'n:label="Error"'),
        ):
            xml = ('<test-run xmlns:n="urn:example:nunit" result="Passed" total="1" passed="1">'
                   '<test-suite result="Passed"><test-case name="ok" result="Passed"/>'
                   '</test-suite></test-run>')
            xml = xml.replace(f"<{node} ", f"<{node} {attribute} ", 1)
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(node=node, attribute=attribute, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "namespaced NUnit attribute"):
                            validate(root, outcome)

    def test_rejects_failed_run_even_when_all_cases_passed(self):
        xml = ('<test-run result="Failed:Error" total="1" passed="1" failed="0">'
               '<test-case fullname="ok" result="Passed"/></test-run>')
        folder, root = self._fixture(xml)
        self.addCleanup(folder.cleanup)
        for outcome in ("success", "failure"):
            with self.subTest(outcome=outcome), self.assertRaisesRegex(ValueError, "test-run.*Failed"):
                validate(root, outcome)

    def test_rejects_duplicate_case_fullnames_without_ids(self):
        for identity, second_name in (('', "Fixture.ok"), (' id=" "', "Fixture.ok"),
                                      ('', " Fixture.ok ")):
            xml = ('<test-run result="Passed" total="2" passed="2">'
                   f'<test-suite result="Passed"><test-case fullname="Fixture.ok"{identity} result="Passed"/></test-suite>'
                   f'<test-suite result="Passed"><test-case fullname="{second_name}" result="Passed"/></test-suite>'
                   '</test-run>')
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(identity=identity, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "duplicate NUnit test-case full name.*Fixture.ok"):
                            validate(root, outcome)

    def test_accepts_same_case_fullname_with_distinct_ids(self):
        xml = ('<test-run result="Passed" total="2" passed="2">'
               '<test-case id="1-41" fullname="Fixture.ok" result="Passed"/>'
               '<test-case id="1-42" fullname="Fixture.ok" result="Passed"/>'
               '</test-run>')
        folder, root = self._fixture(xml)
        with folder:
            self.assertEqual(2, validate(root, "failure")["passed"])

    def test_rejects_failed_fixture_teardown_with_passing_cases(self):
        xml = ('<test-run result="Skipped:Ignored" total="2" passed="1" skipped="1">'
               '<test-suite fullname="Fixture" result="Failed" site="TearDown">'
               '<failure><message>OneTimeTearDown failed</message></failure>'
               '<test-case fullname="Fixture.ok" result="Passed"/></test-suite>'
               '<test-case fullname="skip" result="Skipped"/></test-run>')
        folder, root = self._fixture(xml)
        self.addCleanup(folder.cleanup)
        for outcome in ("success", "failure"):
            with self.subTest(outcome=outcome), self.assertRaisesRegex(ValueError, "test-suite.*Failed"):
                validate(root, outcome)

    def test_rejects_suite_failure_counts_despite_passing_status(self):
        for counter in ("failed", "inconclusive"):
            xml = ('<test-run result="Passed" total="1" passed="1">'
                   f'<test-suite fullname="Fixture" result="Passed" {counter}="1">'
                   '<test-case fullname="Fixture.ok" result="Passed"/></test-suite></test-run>')
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(counter=counter, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, f"test-suite.*Fixture.*{counter}=1"):
                            validate(root, outcome)

    def test_rejects_unverified_run_or_suite_result_with_passing_case(self):
        for node in ("test-run", "test-suite"):
            for result in ("", ' result=""', ' result="Unknown"'):
                run_result = result if node == "test-run" else ' result="Passed"'
                suite_result = result if node == "test-suite" else ' result="Passed"'
                xml = (f'<test-run{run_result} total="1" passed="1">'
                       f'<test-suite{suite_result}><test-case fullname="Fixture.ok" result="Passed"/>'
                       '</test-suite></test-run>')
                folder, root = self._fixture(xml)
                with folder:
                    for outcome in ("success", "failure"):
                        with self.subTest(node=node, result=result, outcome=outcome):
                            with self.assertRaisesRegex(ValueError, f"NUnit {node}.*result"):
                                validate(root, outcome)

    def test_rejects_skipped_summary_with_only_passed_cases(self):
        for tag in ("test-run", "test-suite"):
            for result in ("Skipped", "Skipped:Ignored"):
                run_result = result if tag == "test-run" else "Skipped:Ignored"
                suite_result = result if tag == "test-suite" else "Passed"
                extra_case = ('<test-case fullname="Other.skip" result="Skipped"/>'
                              if tag == "test-suite" else "")
                xml = (
                    f'<test-run result="{run_result}" total="{1 + bool(extra_case)}" '
                    f'passed="1" skipped="{int(bool(extra_case))}">'
                    f'<test-suite fullname="Assembly" result="{suite_result}">'
                    '<test-suite fullname="Fixture" result="Passed" passed="1" skipped="0">'
                    '<test-case fullname="Fixture.ok" result="Passed"/>'
                    f'</test-suite></test-suite>{extra_case}</test-run>'
                )
                folder, root = self._fixture(xml)
                with folder:
                    for outcome in ("success", "failure"):
                        with self.subTest(tag=tag, result=result, outcome=outcome):
                            with self.assertRaisesRegex(ValueError, f"{tag}.*Skipped.*no skipped tests"):
                                validate(root, outcome)

    def test_accepts_skipped_aggregate_with_an_empty_skipped_child_suite(self):
        # NUnit can propagate a skipped child suite even if it has no test cases.
        xml = (
            '<test-run result="Skipped:Ignored" total="1" passed="1" skipped="0">'
            '<test-suite result="Skipped" label="Ignored" total="1" passed="1" skipped="0">'
            '<test-suite result="Skipped" label="Ignored" total="0" passed="0" skipped="0"/>'
            '<test-case fullname="Fixture.ok" result="Passed"/>'
            '</test-suite></test-run>'
        )
        folder, root = self._fixture(xml)
        with folder:
            for outcome in ("success", "failure"):
                with self.subTest(outcome=outcome):
                    self.assertEqual(1, validate(root, outcome)["passed"])

    def test_rejects_passed_run_or_suite_with_skip_label(self):
        for tag in ("test-run", "test-suite"):
            for label in ("Ignored", "Explicit", " Ignored ", " Explicit "):
                for result_fields in (f'result="Passed:{label}"', f'result="Passed" label="{label}"'):
                    xml = GREEN_XML
                    if tag == "test-run":
                        xml = xml.replace('result="Skipped:Ignored"', result_fields)
                    else:
                        xml = xml.replace("<test-case", f"<test-suite {result_fields}><test-case", 1)
                        xml = xml.replace("</test-run>", "</test-suite></test-run>")
                    folder, root = self._fixture(xml)
                    with folder:
                        for outcome in ("success", "failure"):
                            with self.subTest(tag=tag, fields=result_fields, outcome=outcome):
                                with self.assertRaisesRegex(ValueError, f"{tag}.*Passed.*skip label.*{label}"):
                                    validate(root, outcome)

    def test_rejects_non_decimal_nunit_counters_that_python_accepts(self):
        for counter, valid, malformed in (("passed", "1", "0_1"), ("total", "2", "٢"), ("failed", "0", "0_0")):
            for tag in ("test-run", "test-suite"):
                xml = GREEN_XML
                if tag == "test-run":
                    xml = xml.replace(f'{counter}="{valid}"', f'{counter}="{malformed}"', 1)
                else:
                    xml = xml.replace("<test-case", f'<test-suite result="Skipped" {counter}="{malformed}"><test-case', 1)
                    xml = xml.replace("</test-run>", "</test-suite></test-run>")
                folder, root = self._fixture(xml)
                with folder:
                    for outcome in ("success", "failure"):
                        with self.subTest(tag=tag, counter=counter, outcome=outcome):
                            with self.assertRaisesRegex(ValueError, f"{tag}.*invalid {counter} count"):
                                validate(root, outcome)

    def test_rejects_suite_summary_that_disagrees_with_its_nested_cases(self):
        for summary in ('total="1" passed="1" skipped="0"',
                        'total="2" passed="2" skipped="0"',
                        'total="2" passed="1" skipped="-1"'):
            xml = (
                '<test-run result="Skipped:Ignored" total="2" passed="1" skipped="1">'
                f'<test-suite fullname="Assembly" result="Skipped:Ignored" {summary}>'
                '<test-suite fullname="Fixture" result="Skipped:Ignored" total="2" passed="1" skipped="1">'
                '<test-case fullname="Fixture.ok" result="Passed"/>'
                '<test-case fullname="Fixture.skip" result="Skipped"/>'
                '</test-suite></test-suite></test-run>'
            )
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(summary=summary, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "test-suite.*Assembly.*counts"):
                            validate(root, outcome)

    def test_accepts_matching_summary_for_nested_suites_and_direct_cases(self):
        xml = (
            '<test-run result="Skipped:Ignored" total="3" passed="2" skipped="1">'
            '<test-suite result="Skipped:Ignored" total="3" passed="2" skipped="1">'
            '<test-suite result="Skipped:Ignored" total="2" passed="1" skipped="1">'
            '<test-case fullname="Nested.ok" result="Passed"/>'
            '<test-case fullname="Nested.skip" result="Skipped"/>'
            '</test-suite><test-case fullname="Direct.ok" result="Passed"/></test-suite></test-run>'
        )
        folder, root = self._fixture(xml)
        with folder:
            self.assertEqual(2, validate(root, "success")["passed"])

    def test_rejects_explicit_failure_records_despite_green_status_and_counts(self):
        failure = "<failure><message>Unity reported an error</message></failure>"
        for node in ("test-run", "test-suite", "test-case"):
            xml = (
                '<test-run result="Passed" total="1" passed="1" failed="0" inconclusive="0" skipped="0">'
                '<test-suite fullname="Fixture" result="Passed" failed="0" inconclusive="0">'
                '<test-case fullname="Fixture.ok" result="Passed"></test-case></test-suite></test-run>'
            ).replace(f"</{node}>", failure + f"</{node}>")
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(node=node, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "explicit failure record"):
                            validate(root, outcome)

    def test_explicit_assertion_results_must_agree_with_green_counts(self):
        for result in ("Failed", "Error", "Inconclusive", "Warning", "Passed"):
            assertion = f'<assertions><assertion result="{result}"/></assertions>'
            xml = GREEN_XML.replace('<test-case fullname="ok" result="Passed"/>',
                                    f'<test-case fullname="ok" result="Passed">{assertion}</test-case>')
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(result=result, outcome=outcome):
                        if result in {"Warning", "Passed"}:
                            self.assertEqual(1, validate(root, outcome)["passed"])
                        else:
                            with self.assertRaisesRegex(ValueError, f"assertion reported {result}"):
                                validate(root, outcome)

    def test_rejects_missing_or_unrecognized_assertion_verdicts(self):
        for attributes in ("", ' result=""', ' result="failed"', ' result="Unknown"'):
            assertion = f'<assertions><assertion{attributes}/></assertions>'
            xml = GREEN_XML.replace('<test-case fullname="ok" result="Passed"/>',
                                    f'<test-case fullname="ok" result="Passed">{assertion}</test-case>')
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(attributes=attributes, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "invalid NUnit assertion result"):
                            validate(root, outcome)

    def test_rejects_failed_assertions_even_when_misplaced(self):
        for assertion in (
            '<assertion result="Failed"/>',
            '<metadata><assertions><assertion result="Error"/></assertions></metadata>',
            '<assertions><metadata><assertion result="Inconclusive"/></metadata></assertions>',
        ):
            xml = GREEN_XML.replace('<test-case fullname="ok" result="Passed"/>',
                                    f'<test-case fullname="ok" result="Passed">{assertion}</test-case>')
            folder, root = self._fixture(xml)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(assertion=assertion, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "NUnit assertion reported"):
                            validate(root, outcome)

    def test_rejects_namespaced_assertion_evidence(self):
        for assertion in (
            '<n:assertions xmlns:n="urn:other"><assertion result="Failed"/></n:assertions>',
            '<assertions xmlns:n="urn:other"><n:assertion result="Failed"/></assertions>',
            '<assertions xmlns:n="urn:other"><assertion n:result="Failed"/></assertions>',
        ):
            with self.subTest(assertion=assertion):
                xml = GREEN_XML.replace('<test-case fullname="ok" result="Passed"/>',
                                        f'<test-case fullname="ok" result="Passed">{assertion}</test-case>')
                folder, root = self._fixture(xml)
                with folder:
                    with self.assertRaisesRegex(ValueError, "unexpected namespaced NUnit"):
                        validate(root, "success")

    def test_rejects_successful_exit_marker_embedded_in_other_log_text(self):
        folder, root = self._fixture(GREEN_XML, "Unexpected output: " + GREEN_LOG)
        self.addCleanup(folder.cleanup)
        with self.assertRaisesRegex(ValueError, "completion marker"):
            validate(root, "failure")

    def test_does_not_treat_a_unicode_separator_as_a_cleanup_success_line(self):
        folder, root = self._fixture(GREEN_XML, "Unexpected output:\u2028" + GREEN_LOG)
        with folder, self.assertRaisesRegex(ValueError, "completion marker"):
            validate(root, "failure")

    def test_rejects_cleanup_success_marker_padded_with_nonphysical_line_separators(self):
        for separator in ("\v", "\f", "\x1c", "\x1d", "\x1e", "\x85", "\u2028", "\u2029"):
            for log in (separator + GREEN_LOG, GREEN_LOG.rstrip("\n") + separator + "\n"):
                with self.subTest(log=log):
                    folder, root = self._fixture(GREEN_XML, log)
                    with folder:
                        self.assertEqual(1, validate(root, "success")["passed"])
                        with self.assertRaisesRegex(ValueError, "completion marker"):
                            validate(root, "failure")

    def test_accepts_cleanup_success_marker_with_horizontal_padding_and_crlf(self):
        folder, root = self._fixture(GREEN_XML, " \t" + GREEN_LOG.rstrip("\n") + "\t \r\n")
        with folder:
            self.assertEqual(1, validate(root, "failure")["passed"])

    def test_rejects_truncated_test_exit_marker_after_a_successful_marker(self):
        for suffix in ("", " ", " (Failed)"):
            log = GREEN_LOG + f"Test run completed. Exiting with code{suffix}"
            folder, root = self._fixture(GREEN_XML, log)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(suffix=suffix, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "missing or invalid test-run exit code"):
                            validate(root, outcome)

    def test_rejects_truncated_final_exit_marker_after_boms(self):
        marker = "Test run completed. Exiting with code"
        for prefix in ("\ufeff", "\t\ufeff \ufeff\t"):
            for suffix in ("", " (Failed)"):
                folder, root = self._fixture(GREEN_XML, GREEN_LOG + prefix + marker + suffix)
                with folder:
                    for outcome in ("success", "failure"):
                        with self.subTest(prefix=prefix, suffix=suffix, outcome=outcome):
                            with self.assertRaisesRegex(ValueError, "missing or invalid test-run exit code"):
                                validate(root, outcome)

    def test_rejects_truncated_final_exit_marker_joined_to_a_successful_verdict(self):
        success = GREEN_LOG.rstrip("\n")
        marker = "Test run completed. Exiting with code"
        for separator in ("", "\t\ufeff "):
            for outcome in ("success", "failure"):
                with self.subTest(separator=separator, outcome=outcome):
                    folder, root = self._fixture(GREEN_XML, GREEN_LOG + success + separator + marker)
                    with folder, self.assertRaisesRegex(ValueError, "missing or invalid test-run exit code"):
                        validate(root, outcome)

    def test_rejects_truncated_final_failed_status_after_a_zero_exit_code(self):
        marker = "Test run completed. Exiting with code 0"
        for status in ("(F", "(Fail", "(Failed"):
            for prefix in ("", GREEN_LOG.rstrip("\n") + "\ufeff "):
                for outcome in ("success", "failure"):
                    with self.subTest(status=status, prefix=prefix, outcome=outcome):
                        folder, root = self._fixture(GREEN_XML, GREEN_LOG + prefix + marker + " " + status)
                        with folder, self.assertRaisesRegex(ValueError, "truncated test-run failure verdict"):
                            validate(root, outcome)

    def test_accepts_complete_final_zero_exit_verdict_without_newline(self):
        for suffix in ("", " (Passed).", " (Frame timing summary)"):
            with self.subTest(suffix=suffix):
                folder, root = self._fixture(
                    GREEN_XML, GREEN_LOG + "Test run completed. Exiting with code 0" + suffix
                )
                with folder:
                    self.assertEqual(1, validate(root, "failure")["passed"])

    def test_preserves_line_boundaries_for_incomplete_exit_marker_after_bom(self):
        marker = "Test run completed. Exiting with code"
        for forwarded in ("\ufeff" + marker + "\n", "\ufeff\u2028" + marker):
            with self.subTest(forwarded=forwarded):
                folder, root = self._fixture(GREEN_XML, GREEN_LOG + forwarded)
                with folder:
                    self.assertEqual(1, validate(root, "failure")["passed"])

    def test_rejects_explicit_failed_verdict_even_with_zero_exit_code(self):
        failed_exit = "Test run completed. Exiting with code 0 (Failed). Run completed.\n"
        for log in (GREEN_LOG + failed_exit, failed_exit + GREEN_LOG):
            folder, root = self._fixture(GREEN_XML, log)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(log=log, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "Unity reported a failed test-run verdict"):
                            validate(root, outcome)

    def test_rejects_failure_joined_to_a_successful_unity_verdict(self):
        for success, separator in (
            ("Test run completed. Exiting with code 0 (Ok). Run completed.", ""),
            ("Test run completed. Exiting with code 0 (Passed).", "\t"),
            ("Test run completed. Exiting with code 0.", ""),
        ):
            for failure, diagnostic in (
                ("Aborting batchmode due to failure", "batchmode failure"),
                ("Test run completed. Exiting with code 2 (Failed).", "nonzero test-run exit"),
                ("Test run completed. Exiting with code 0 (Failed).", "failed test-run verdict"),
            ):
                folder, root = self._fixture(GREEN_XML, GREEN_LOG + success + separator + failure + "\n")
                with folder:
                    for outcome in ("success", "failure"):
                        with self.subTest(success=success, failure=failure, outcome=outcome):
                            with self.assertRaisesRegex(ValueError, diagnostic):
                                validate(root, outcome)

    def test_checks_joined_failure_after_noncanonical_zero_without_accepting_it_for_cleanup(self):
        prefix = "Test run completed. Exiting with code"
        for zero in ("\t0", " +0", " 00", " -0"):
            verdict = prefix + zero + " (Passed)."
            folder, root = self._fixture(GREEN_XML, verdict + "\n")
            with folder:
                self.assertEqual(1, validate(root, "success")["passed"])
                with self.assertRaisesRegex(ValueError, "completion marker"):
                    validate(root, "failure")

            for marker, diagnostic in (
                ("Aborting batchmode due to failure", "batchmode failure"),
                (prefix + " 2 (Failed).", "nonzero test-run exit"),
                (prefix, "missing or invalid test-run exit code"),
            ):
                for outcome in ("success", "failure"):
                    with self.subTest(zero=zero, marker=marker, outcome=outcome):
                        folder, root = self._fixture(GREEN_XML, GREEN_LOG + verdict + "\ufeff " + marker)
                        with folder, self.assertRaisesRegex(ValueError, diagnostic):
                            validate(root, outcome)

    def test_checks_joined_failure_after_noncanonical_status_spacing(self):
        for spacing in ("", "\t", "  ", "\u00a0"):
            verdict = f"Test run completed. Exiting with code 0{spacing}(Passed)."
            folder, root = self._fixture(GREEN_XML, verdict + "\n")
            with folder:
                self.assertEqual(1, validate(root, "success")["passed"])
                with self.assertRaisesRegex(ValueError, "completion marker"):
                    validate(root, "failure")

            for outcome in ("success", "failure"):
                with self.subTest(spacing=spacing, outcome=outcome):
                    log = GREEN_LOG + verdict + "Aborting batchmode due to failure\n"
                    folder, root = self._fixture(GREEN_XML, log)
                    with folder, self.assertRaisesRegex(ValueError, "batchmode failure"):
                        validate(root, outcome)

    def test_rejects_failure_in_a_joined_bom_prefixed_log_segment(self):
        success = "Test run completed. Exiting with code 0 (Passed)."
        for failure, diagnostic in (
            ("Aborting batchmode due to failure", "batchmode failure"),
            ("Test run completed. Exiting with code 2 (Failed).", "nonzero test-run exit"),
            ("Test run completed. Exiting with code 0 (Failed).", "failed test-run verdict"),
        ):
            folder, root = self._fixture(GREEN_XML, GREEN_LOG + f"{success}\ufeff\t{failure}\n")
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(failure=failure, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, diagnostic):
                            validate(root, outcome)

    def test_rejects_failure_after_repeated_boms_at_log_boundary(self):
        success = "Test run completed. Exiting with code 0 (Passed)."
        for prefix in ("", success, "Earlier message\u2028"):
            for failure, diagnostic in (
                ("Aborting batchmode due to failure", "batchmode failure"),
                ("Test run completed. Exiting with code 2 (Failed).", "nonzero test-run exit"),
                ("Test run completed. Exiting with code 0 (Failed).", "failed test-run verdict"),
            ):
                log = GREEN_LOG + f"{prefix}\ufeff\t\ufeff\ufeff{failure}\n"
                folder, root = self._fixture(GREEN_XML, log)
                with folder:
                    for outcome in ("success", "failure"):
                        with self.subTest(prefix=prefix, failure=failure, outcome=outcome):
                            with self.assertRaisesRegex(ValueError, diagnostic):
                                validate(root, outcome)

    def test_rejects_nonzero_unity_exit_even_with_green_results(self):
        failed_exit = "Test run completed. Exiting with code 2 (Failed). Run completed.\n"
        for log in (GREEN_LOG + failed_exit, failed_exit + GREEN_LOG):
            folder, root = self._fixture(GREEN_XML, log)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(log=log, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "Unity reported a nonzero test-run exit"):
                            validate(root, outcome)

    def test_rejects_unity_failure_verdict_with_unicode_horizontal_whitespace(self):
        for verdict, diagnostic in (
            ("code\u00a02 (Failed).", "nonzero test-run exit"),
            ("code 0\u2009(Failed).", "failed test-run verdict"),
        ):
            folder, root = self._fixture(GREEN_XML, GREEN_LOG + f"Test run completed. Exiting with {verdict}\n")
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(verdict=verdict, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, diagnostic):
                            validate(root, outcome)

    def test_does_not_join_verdict_tokens_across_logical_lines(self):
        for verdict in ("code\u20282", "code 0\u2028(Failed)."):
            with self.subTest(verdict=verdict):
                folder, root = self._fixture(GREEN_XML, GREEN_LOG + f"Test run completed. Exiting with {verdict}\n")
                with folder:
                    self.assertEqual(1, validate(root, "failure")["passed"])

    def test_rejects_nonzero_unity_exit_with_horizontal_spacing_before_code(self):
        for separator, code in (("  ", "2"), ("\t", "-2")):
            log = GREEN_LOG + f"Test run completed. Exiting with code{separator}{code} (Failed).\n"
            folder, root = self._fixture(GREEN_XML, log)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(separator=separator, code=code, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, f"Unity reported a nonzero test-run exit: {code}"):
                            validate(root, outcome)

    def test_rejects_nonzero_unity_exit_with_adjacent_log_output(self):
        log = GREEN_LOG + "Test run completed. Exiting with code 12Editor shutdown\n"
        folder, root = self._fixture(GREEN_XML, log)
        with folder:
            for outcome in ("success", "failure"):
                with self.subTest(outcome=outcome):
                    with self.assertRaisesRegex(ValueError, "Unity reported a nonzero test-run exit: 12$"):
                        validate(root, outcome)

    def test_reports_nonzero_unity_exit_even_when_digits_exceed_integer_conversion_limit(self):
        # Adjacent log output can add digits to the captured code.
        code = "-" + "0" * 5000 + "2"
        log = GREEN_LOG + f"Test run completed. Exiting with code {code}Editor shutdown\n"
        folder, root = self._fixture(GREEN_XML, log)
        with folder:
            for outcome in ("success", "failure"):
                with self.subTest(outcome=outcome):
                    with self.assertRaisesRegex(ValueError, "Unity reported a nonzero test-run exit"):
                        validate(root, outcome)

    def test_ignores_zero_exit_with_long_padding_next_to_an_exact_success_marker(self):
        code = "+" + "0" * 5000
        log = f"Test run completed. Exiting with code {code}Editor shutdown\n" + GREEN_LOG
        folder, root = self._fixture(GREEN_XML, log)
        with folder:
            for outcome in ("success", "failure"):
                with self.subTest(outcome=outcome):
                    self.assertEqual(1, validate(root, outcome)["passed"])

    def test_accepts_completion_marker_emitted_by_gameci(self):
        for prefix in ("", "\ufeff"):
            log = prefix + "Test run completed. Exiting with code 0 (Ok). Run completed.\n"
            folder, root = self._fixture(GREEN_XML, log)
            with folder, self.subTest(prefix=prefix):
                self.assertEqual(1, validate(root, "failure")["passed"])

    def test_rejects_explicitly_positive_unity_exit_even_with_green_results(self):
        failed_exit = "Test run completed. Exiting with code +2 (Failed). Run completed.\n"
        for log in (GREEN_LOG + failed_exit, failed_exit + GREEN_LOG):
            folder, root = self._fixture(GREEN_XML, log)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(log=log, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "Unity reported a nonzero test-run exit"):
                            validate(root, outcome)

    def test_rejects_unity_batchmode_abort_after_passing_results(self):
        marker = "Aborting batchmode due to failure"
        for suffix in ("", ": The Editor stopped unexpectedly.", ":\nThe Editor stopped unexpectedly."):
            abort = marker + suffix + "\n"
            for log in (abort, GREEN_LOG + "\n" + abort):
                folder, root = self._fixture(GREEN_XML, log)
                with folder:
                    for outcome in ("success", "failure"):
                        with self.subTest(log=log, outcome=outcome):
                            with self.assertRaisesRegex(ValueError, "Unity reported a batchmode failure"):
                                validate(root, outcome)

    def test_rejects_batchmode_abort_with_spacing_before_reason_separator(self):
        for separator in (" : ", "\t: "):
            log = GREEN_LOG + f"Aborting batchmode due to failure{separator}Editor crashed\n"
            folder, root = self._fixture(GREEN_XML, log)
            with folder:
                for outcome in ("success", "failure"):
                    with self.subTest(separator=separator, outcome=outcome):
                        with self.assertRaisesRegex(ValueError, "Unity reported a batchmode failure"):
                            validate(root, outcome)

    def test_rejects_batchmode_abort_with_adjacent_log_output(self):
        log = GREEN_LOG + "Aborting batchmode due to failureEditor shutdown\n"
        folder, root = self._fixture(GREEN_XML, log)
        with folder:
            for outcome in ("success", "failure"):
                with self.subTest(outcome=outcome):
                    with self.assertRaisesRegex(ValueError, "Unity reported a batchmode failure"):
                        validate(root, outcome)

    def test_rejects_failure_markers_after_unicode_log_line_separators(self):
        for separator in ("\u0085", "\u2028", "\u2029"):
            for marker, diagnostic in (
                ("Aborting batchmode due to failure: Editor stopped", "batchmode failure"),
                ("Test run completed. Exiting with code 2 (Failed).", "nonzero test-run exit"),
            ):
                log = GREEN_LOG + f"Last editor message{separator}{marker}\n"
                folder, root = self._fixture(GREEN_XML, log)
                with folder:
                    for outcome in ("success", "failure"):
                        with self.subTest(separator=separator, marker=marker, outcome=outcome):
                            with self.assertRaisesRegex(ValueError, diagnostic):
                                validate(root, outcome)

    def test_rejects_failure_markers_at_start_of_a_bom_prefixed_log_line(self):
        for prefix in ("", "Earlier message\u2028"):
            for marker, diagnostic in (
                ("Aborting batchmode due to failure", "batchmode failure"),
                ("Test run completed. Exiting with code 2 (Failed).", "nonzero test-run exit"),
                ("Test run completed. Exiting with code 0 (Failed).", "failed test-run verdict"),
            ):
                folder, root = self._fixture(GREEN_XML, GREEN_LOG + f"{prefix}\ufeff\t{marker}\n")
                with folder:
                    for outcome in ("success", "failure"):
                        with self.subTest(prefix=prefix, marker=marker, outcome=outcome):
                            with self.assertRaisesRegex(ValueError, diagnostic):
                                validate(root, outcome)

    def test_does_not_use_an_embedded_bom_as_a_success_marker_or_line_separator(self):
        bom_marker = "\ufeff" + GREEN_LOG
        folder, root = self._fixture(GREEN_XML, "Earlier message\n" + bom_marker)
        with folder:
            self.assertEqual(1, validate(root, "success")["passed"])
            with self.assertRaisesRegex(ValueError, "without Unity's successful"):
                validate(root, "failure")

        incidental = "Earlier message\ufeffAborting batchmode due to failure\n"
        folder, root = self._fixture(GREEN_XML, GREEN_LOG + incidental)
        with folder:
            self.assertEqual(1, validate(root, "failure")["passed"])

    def test_accepts_log_containing_an_incidental_mention_of_the_abort_marker(self):
        for prefix in ("", "Test run completed. Exiting with code 0 (Passed)."):
            with self.subTest(prefix=prefix):
                log = GREEN_LOG + prefix + "Expected diagnostic: Aborting batchmode due to failure : Example\n"
                folder, root = self._fixture(GREEN_XML, log)
                with folder:
                    self.assertEqual(1, validate(root, "failure")["passed"])

    def test_rejects_failed_test_even_when_action_succeeded(self):
        folder, root = self._fixture(RED_XML)
        self.addCleanup(folder.cleanup)
        with self.assertRaisesRegex(ValueError, "Unity tests failed"):
            validate(root, "success")

    def test_rejects_action_failure_without_successful_unity_marker(self):
        folder, root = self._fixture(GREEN_XML, "Docker exited with code 2\n")
        self.addCleanup(folder.cleanup)
        with self.assertRaisesRegex(ValueError, "completion marker"):
            validate(root, "failure")


if __name__ == "__main__":
    unittest.main()
