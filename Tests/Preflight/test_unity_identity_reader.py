"""Offline gate parser/receipt fixtures only; never native Unity evidence."""
import io
import json
import os
import subprocess
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path
from contextlib import redirect_stdout, redirect_stderr

from scripts.ci.validate_unity_build_editmode import SOURCE_FILES, VERSION
from scripts.ci.validate_unity_identity_reader import EXTRA_INPUTS, EXPECTED, main, snapshot, verify_cases
from Tests.Preflight.test_unity_build_editmode import result_xml

GREEN_LOG = f"Unity Editor version: {VERSION}\nTest run completed. Exiting with code 0 (Passed).\n"


class ReaderCaseGateTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.xml = self.root / "editmode-results.xml"
        self.log = self.root / "editmode.log"
        self.log.write_text(GREEN_LOG)
        self.write(EXPECTED)

    def write(self, names, skipped=()):
        ET.ElementTree(result_xml(names, skipped)).write(self.xml, encoding="utf-8")

    def test_exact_seven_names_pass(self):
        self.assertEqual(7, len(EXPECTED))
        self.assertEqual(7, verify_cases(self.root, "success")["summary"]["passed"])
        self.assertEqual("failure", verify_cases(self.root, "failure")["actionOutcome"])

    def test_missing_extra_or_substituted_case_refused(self):
        reduced = set(sorted(EXPECTED)[:-1])
        for names in (reduced, EXPECTED | {"foreign"}, reduced | {"foreign"}):
            self.write(names)
            with self.assertRaises(ValueError):
                verify_cases(self.root, "success")

    def test_skip_even_named_case_refused(self):
        self.write(EXPECTED, {sorted(EXPECTED)[0]})
        with self.assertRaises(ValueError):
            verify_cases(self.root, "success")

    def test_duplicate_case_name_different_id_refused(self):
        document = result_xml(EXPECTED)
        cases = list(document.iter("test-case"))
        cases[1].set("fullname", cases[0].get("fullname"))
        ET.ElementTree(document).write(self.xml, encoding="utf-8")
        with self.assertRaises(ValueError):
            verify_cases(self.root, "success")

    def test_failed_or_inconclusive_case_refused(self):
        for result in ("Failed", "Inconclusive"):
            document = result_xml(EXPECTED)
            next(document.iter("test-case")).set("result", result)
            ET.ElementTree(document).write(self.xml, encoding="utf-8")
            with self.assertRaises(ValueError):
                verify_cases(self.root, "success")

    def test_wrong_version_failed_or_incomplete_log_refused(self):
        for log in (GREEN_LOG.replace(VERSION, "6000.6.8f1"),
                    f"Unity Editor version: {VERSION}\n",
                    GREEN_LOG + "Test run completed. Exiting with code 2 (Failed).\n"):
            self.log.write_text(log)
            for outcome in ("success", "failure"):
                with self.assertRaises(ValueError):
                    verify_cases(self.root, outcome)

    def test_wrong_mode_or_duplicate_artifacts_refused(self):
        other = self.root / "other"
        other.mkdir()
        (other / self.xml.name).write_bytes(self.xml.read_bytes())
        with self.assertRaises(ValueError):
            verify_cases(self.root, "success")
        (other / self.xml.name).unlink()
        self.xml.rename(self.root / "playmode-results.xml")
        self.log.rename(self.root / "playmode.log")
        with self.assertRaises(ValueError):
            verify_cases(self.root, "success")


class ReaderSourceReceiptTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.git("init", "-q")
        self.git("config", "user.email", "fixture@example.invalid")
        self.git("config", "user.name", "Deterministic fixture")
        for path in (*SOURCE_FILES, *EXTRA_INPUTS):
            target = self.root / path
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text(f"fixture: {path}\n")
        (self.root / "ProjectSettings/ProjectVersion.txt").write_text(f"m_EditorVersion: {VERSION}\n")
        self.git("add", ".")
        self.git("commit", "-qm", "test receipt source")
        self.head = self.git("rev-parse", "HEAD")
        self.source = self.root / "source.json"
        self.receipt = self.root / "receipt.json"
        self.artifacts = self.root / "artifacts"
        self.args = [
            "--repo", str(self.root), "--source", str(self.source),
            "--expected-sha", self.head, "--head-sha", self.head,
            "--run-id", "123", "--run-attempt", "1",
            "--artifact-dir", str(self.artifacts),
        ]

    def git(self, *args):
        env = dict(os.environ, GIT_AUTHOR_DATE="2000-01-01T00:00:00+00:00",
                   GIT_COMMITTER_DATE="2000-01-01T00:00:00+00:00")
        return subprocess.check_output(["git", "-C", str(self.root), *args], text=True, env=env).strip()

    def run_fixture(self, argv):
        with redirect_stdout(io.StringIO()), redirect_stderr(io.StringIO()):
            return main(argv)

    def capture(self):
        self.assertEqual(0, self.run_fixture(["capture", *self.args]))

    def populate(self):
        self.artifacts.mkdir()
        ET.ElementTree(result_xml(EXPECTED)).write(self.artifacts / "editmode-results.xml", encoding="utf-8")
        (self.artifacts / "editmode.log").write_text(GREEN_LOG)

    def finish(self):
        return self.run_fixture(["validate", *self.args, "--action-outcome", "success", "--receipt", str(self.receipt)])

    def test_actual_git_source_fixture_receipt_binds_all_extra_paths(self):
        self.capture()
        self.populate()
        self.assertEqual(0, self.finish())
        report = json.loads(self.receipt.read_text())
        self.assertEqual(self.head, report["source"]["sourceRevision"])
        self.assertEqual("123", report["source"]["runId"])
        self.assertEqual(set((*SOURCE_FILES, *EXTRA_INPUTS)), set(report["source"]["inputSha256"]))
        self.assertEqual("passed", report["status"])

    def test_stale_artifact_path_or_source_receipt_refused_before_run(self):
        self.artifacts.mkdir()
        self.assertEqual(1, self.run_fixture(["capture", *self.args]))
        self.artifacts.rmdir()
        self.capture()
        self.assertEqual(1, self.run_fixture(["capture", *self.args]))

    def test_reader_source_drift_before_and_after_refused(self):
        path = self.root / EXTRA_INPUTS[0]
        original = path.read_bytes()
        path.write_text("changed")
        self.assertEqual(1, self.run_fixture(["capture", *self.args]))
        self.assertFalse(self.source.exists())
        path.write_bytes(original)
        self.capture()
        self.populate()
        path.write_text("changed after run")
        self.assertEqual(1, self.finish())
        self.assertFalse(self.receipt.exists())

    def test_tampered_run_or_attempt_refused(self):
        self.capture()
        self.populate()
        before = json.loads(self.source.read_text())
        before["runAttempt"] = "2"
        self.source.write_text(json.dumps(before))
        self.assertEqual(1, self.finish())
        self.assertFalse(self.receipt.exists())

    def test_wrong_checkout_or_unrelated_head_refused(self):
        for sha, head in (("0"*40, self.head), (self.head, "0"*40)):
            with self.assertRaises(ValueError):
                snapshot(self.root, sha, head, "123", "1")

    def test_actual_pr_merge_fixture_records_both_parents(self):
        self.git("checkout", "-qb", "feature")
        (self.root / "feature.txt").write_text("feature")
        self.git("add", "feature.txt")
        self.git("commit", "-qm", "feature")
        feature = self.git("rev-parse", "HEAD")
        self.git("checkout", "--detach", self.head)
        self.git("merge", "--no-ff", "-m", "fixture merge", feature)
        merge = self.git("rev-parse", "HEAD")
        report = snapshot(self.root, merge, feature, "123", "1")
        self.assertEqual(feature, report["prHeadRevision"])
        self.assertEqual([self.head, feature], report["parents"])

    def test_invalid_run_identity_refused(self):
        for run, attempt in (("0", "1"), ("123", "0"), ("wrong", "1")):
            with self.assertRaises(ValueError):
                snapshot(self.root, self.head, self.head, run, attempt)


if __name__ == "__main__":
    unittest.main()
