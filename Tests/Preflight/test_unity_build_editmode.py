"""Offline gate parser fixtures only. These do not simulate or execute Unity."""
import json
import os
import subprocess
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path

from scripts.ci.validate_unity_build_editmode import (
    ANDROID_CASES, EXPECTED, PRIVATE_ART, PRIVATE_ART_REASON, QUALITY_CASES,
    SOURCE_FILES, STARTUP_CASES, URP_CASES, VERSION, main, sha256, source_snapshot, validate_cases,
    QUALITY_PERSISTENCE_EXPERIMENT, QUALITY_PERSISTENCE_MARKER,
)

GREEN_LOG = (f"Unity Editor version: {VERSION} (d6f3d73be958)\n"
             f"{QUALITY_PERSISTENCE_MARKER}\nTest run completed. Exiting with code 0 (Passed).\n")


def result_xml(names=EXPECTED, skipped=(), skip_reason=PRIVATE_ART_REASON):
    skipped = set(skipped)
    attrs = dict(result="Passed", total=str(len(names)), passed=str(len(names)-len(skipped)),
                 skipped=str(len(skipped)), failed="0", inconclusive="0")
    doc = ET.Element("test-run", attrs)
    suite = ET.SubElement(doc, "test-suite", attrs | {"id": "1", "fullname": "Editor"})
    for index, name in enumerate(sorted(names), 2):
        case = ET.SubElement(suite, "test-case", id=str(index), fullname=name,
                             result="Skipped" if name in skipped else "Passed")
        if name in skipped:
            case.set("label", "Ignored")
            ET.SubElement(ET.SubElement(case, "reason"), "message").text = skip_reason
    return doc


class FocusedEditModeValidatorTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.xml = self.root / "editmode-results.xml"
        self.log = self.root / "editmode.log"
        self.log.write_text(GREEN_LOG)
        self.write(result_xml())

    def write(self, doc):
        ET.ElementTree(doc).write(self.xml, encoding="utf-8", xml_declaration=True)

    def test_exact_case_contract(self):
        self.assertEqual((17, 5, 10, 4, 37),
                         tuple(map(len, (URP_CASES, QUALITY_CASES, ANDROID_CASES, STARTUP_CASES, EXPECTED))))
        self.assertIn(QUALITY_PERSISTENCE_EXPERIMENT, EXPECTED)
        self.assertNotIn(QUALITY_PERSISTENCE_EXPERIMENT, URP_CASES | QUALITY_CASES | ANDROID_CASES)
        self.assertEqual(4, sum("SignedBundleQualityProjection" in x for x in QUALITY_CASES))
        report = validate_cases(self.root, "success")
        self.assertEqual(37, report["summary"]["passed"])
        self.assertEqual(4, report["startupDiagnosticPassed"])
        self.assertTrue(report["qualityPersistenceExperimentPassed"])
        self.assertEqual(17, report["urpPassed"])
        self.assertEqual(5, report["qualityTransactionPassed"])
        self.assertFalse(report["privateArtSkipped"])
        self.assertEqual(sha256(self.xml.read_bytes()), report["result"]["sha256"])
        self.assertEqual(sha256(self.log.read_bytes()), report["editorLog"]["sha256"])

    def test_workflow_selects_exact_diagnostic_cases_and_binds_their_inputs(self):
        workflow = (Path(__file__).resolve().parents[2] /
                    ".github/workflows/unity-build-editmode.yml").read_text()
        filter_line = next(line for line in workflow.splitlines()
                           if "-testFilter " in line)
        selected = set(filter_line.split('"')[1].split(";"))
        self.assertEqual(selected, {
            "AreArpg.EditMode.Tests.UrpBuildProjectionTests",
            "AreArpg.EditMode.Tests.AndroidPlayBundleTests",
        } | STARTUP_CASES)
        for path in (
            "Assets/Scripts/Runtime/AndroidPlatformHints.cs",
            "Assets/Scripts/Runtime/ArenaRuntime.cs",
            "Assets/Scripts/Runtime/Fehlerbericht.cs",
            "Assets/Scripts/Runtime/FehlerberichtPresentation.cs",
            "Assets/Scripts/Runtime/OpenWorldExteriorPaths.cs",
            "Assets/Scripts/Runtime/StartupDiagnostics.cs",
            "Assets/Scripts/Runtime/StartupDiagnostics.cs.meta",
            "Assets/Scripts/Runtime/StartupJournal.cs",
            "Assets/Scripts/Runtime/StartupJournal.cs.meta",
            "Assets/Tests/EditMode/FehlerberichtTests.cs",
        ):
            self.assertIn(path, SOURCE_FILES)
            self.assertIn(f"      - '{path}'", workflow)

    def test_only_exact_private_art_skip_is_accepted(self):
        self.write(result_xml(skipped={PRIVATE_ART}))
        self.assertTrue(validate_cases(self.root, "success")["privateArtSkipped"])
        for case in EXPECTED - {PRIVATE_ART}:
            with self.subTest(case=case):
                self.write(result_xml(skipped={case}))
                with self.assertRaisesRegex(ValueError, "unexpected skipped"):
                    validate_cases(self.root, "success")
        self.write(result_xml(skipped={PRIVATE_ART}, skip_reason="different reason"))
        with self.assertRaisesRegex(ValueError, "unexpected skipped"):
            validate_cases(self.root, "success")

    def test_missing_extra_or_substituted_case_is_rejected(self):
        a = sorted(QUALITY_CASES)[0]
        for names in (EXPECTED-{a}, EXPECTED|{"foreign"}, (EXPECTED-{a})|{"foreign"},
                      EXPECTED-{QUALITY_PERSISTENCE_EXPERIMENT},
                      (EXPECTED-{QUALITY_PERSISTENCE_EXPERIMENT})|{"foreign"},
                      EXPECTED - STARTUP_CASES,
                      (EXPECTED - {sorted(STARTUP_CASES)[0]}) | {"foreign"}):
            self.write(result_xml(names))
            with self.assertRaises(ValueError):
                validate_cases(self.root, "success")

    def test_duplicate_case_name_with_different_ids_is_rejected(self):
        doc = result_xml()
        cases = list(doc.iter("test-case"))
        cases[1].set("fullname", cases[0].get("fullname"))
        self.write(doc)
        with self.assertRaisesRegex(ValueError, "duplicate focused case"):
            validate_cases(self.root, "success")

    def test_hidden_failed_inconclusive_or_setup_failure_is_rejected(self):
        for result in ("Failed", "Inconclusive"):
            doc = result_xml()
            next(doc.iter("test-case")).set("result", result)
            self.write(doc)
            with self.assertRaises(ValueError):
                validate_cases(self.root, "success")
        doc = result_xml()
        doc.find("test-suite").set("result", "Failed")
        self.write(doc)
        with self.assertRaises(ValueError):
            validate_cases(self.root, "success")

    def test_native_log_marker_required_even_with_action_success(self):
        for log in ("", "editor\n", GREEN_LOG.replace("6000.7.1f1", "6000.6.8f1"),
                    GREEN_LOG + "Test run completed. Exiting with code 2 (Failed).\n",
                    GREEN_LOG + "Aborting batchmode due to failure\n"):
            self.log.write_text(log)
            for outcome in ("success", "failure"):
                with self.subTest(log=log, outcome=outcome), self.assertRaises(ValueError):
                    validate_cases(self.root, outcome)

    def test_scoped_persistence_native_marker_is_required(self):
        self.log.write_text(GREEN_LOG.replace(QUALITY_PERSISTENCE_MARKER, "unrelated log"))
        with self.assertRaisesRegex(ValueError, "scoped quality persistence native proof marker missing"):
            validate_cases(self.root, "success")

    def test_personal_license_cleanup_failsafe_with_complete_native_evidence(self):
        report = validate_cases(self.root, "failure")
        self.assertEqual("failure", report["actionOutcome"])
        with self.assertRaises(ValueError):
            validate_cases(self.root, "cancelled")

    def test_rejects_stale_duplicate_wrong_mode_or_split_artifacts(self):
        sub = self.root / "another"
        sub.mkdir()
        (sub / self.xml.name).write_bytes(self.xml.read_bytes())
        with self.assertRaises(ValueError):
            validate_cases(self.root, "success")
        (sub / self.xml.name).unlink()
        self.log.rename(sub / self.log.name)
        with self.assertRaises(ValueError):
            validate_cases(self.root, "success")
        self.xml.rename(self.root / "playmode-results.xml")
        (sub / self.log.name).rename(self.root / "playmode.log")
        with self.assertRaises(ValueError):
            validate_cases(self.root, "success")

    def test_rejects_symlink_artifact(self):
        self.xml.rename(self.root / "target.xml")
        self.xml.symlink_to(self.root / "target.xml")
        with self.assertRaises(ValueError):
            validate_cases(self.root, "success")


class FocusedSourceReceiptTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.git("init", "-q")
        self.git("config", "user.email", "fixture@example.invalid")
        self.git("config", "user.name", "Deterministic fixture")
        for path in SOURCE_FILES:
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
        return subprocess.check_output(["git", "-C", str(self.root), *args], text=True,
                                       env=env).strip()

    def capture(self):
        self.assertEqual(0, main(["capture", *self.args]))

    def populate(self):
        self.artifacts.mkdir()
        ET.ElementTree(result_xml()).write(self.artifacts / "editmode-results.xml", encoding="utf-8")
        (self.artifacts / "editmode.log").write_text(GREEN_LOG)

    def finish(self):
        return main(["validate", *self.args, "--action-outcome", "success", "--receipt", str(self.receipt)])

    def test_actual_git_source_readback_and_receipt(self):
        self.capture()
        self.populate()
        self.assertEqual(0, self.finish())
        report = json.loads(self.receipt.read_text())
        self.assertEqual(self.head, report["source"]["sourceRevision"])
        self.assertEqual("123", report["source"]["runId"])
        self.assertEqual(set(SOURCE_FILES), set(report["source"]["inputSha256"]))
        self.assertEqual("passed", report["status"])

    def test_stale_artifact_path_or_source_receipt_fails_before_editor(self):
        self.artifacts.mkdir()
        self.assertEqual(1, main(["capture", *self.args]))
        self.artifacts.rmdir()
        self.capture()
        self.assertEqual(1, main(["capture", *self.args]))

    def test_edited_input_or_tampered_stamp_blocks_pass_receipt(self):
        self.capture()
        self.populate()
        path = self.root / "ProjectSettings/QualitySettings.asset"
        original = path.read_bytes()
        path.write_text("changed")
        self.assertEqual(1, self.finish())
        self.assertFalse(self.receipt.exists())
        path.write_bytes(original)
        before = json.loads(self.source.read_text())
        before["runAttempt"] = "2"
        self.source.write_text(json.dumps(before))
        self.assertEqual(1, self.finish())
        self.assertFalse(self.receipt.exists())

    def test_startup_diagnostic_drift_is_bound_before_and_after_editor(self):
        path = self.root / "Assets/Scripts/Runtime/StartupJournal.cs"
        original = path.read_bytes()
        path.write_text("changed before editor")
        self.assertEqual(1, main(["capture", *self.args]))
        self.assertFalse(self.source.exists())
        path.write_bytes(original)
        self.capture()
        self.populate()
        path.write_text("changed after editor")
        self.assertEqual(1, self.finish())
        self.assertFalse(self.receipt.exists())

    def test_graphics_settings_drift_is_bound_before_and_after_editor(self):
        path = self.root / "ProjectSettings/GraphicsSettings.asset"
        original = path.read_bytes()
        path.write_text("changed before editor")
        self.assertEqual(1, main(["capture", *self.args]))
        self.assertFalse(self.source.exists())
        path.write_bytes(original)
        self.capture()
        self.assertEqual(sha256(original), json.loads(self.source.read_text())["inputSha256"]["ProjectSettings/GraphicsSettings.asset"])
        self.populate()
        path.write_text("changed after editor")
        self.assertEqual(1, self.finish())
        self.assertFalse(self.receipt.exists())

    def test_wrong_expected_revision_or_unrelated_pr_head_rejected(self):
        for sha, head in (("0"*40, self.head), (self.head, "0"*40)):
            with self.assertRaises(ValueError):
                source_snapshot(self.root, sha, head, "123", "1")

    def test_pr_merge_commit_records_real_branch_head(self):
        self.git("checkout", "-qb", "feature")
        (self.root / "feature.txt").write_text("feature")
        self.git("add", "feature.txt")
        self.git("commit", "-qm", "feature")
        feature = self.git("rev-parse", "HEAD")
        self.git("checkout", "--detach", self.head)
        self.git("merge", "--no-ff", "-m", "fixture merge", feature)
        merge = self.git("rev-parse", "HEAD")
        report = source_snapshot(self.root, merge, feature, "123", "1")
        self.assertEqual(feature, report["prHeadRevision"])
        self.assertEqual([self.head, feature], report["parents"])


if __name__ == "__main__":
    unittest.main()
