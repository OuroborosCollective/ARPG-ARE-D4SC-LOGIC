import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).resolve().parents[2] / "scripts/events/scene.py"
CASES = (
    "DressedCryptFacesItsWallsInwardKeepsTheLaneFreeAndStaysPassive",
    "VillageArtAndVillagersStandOnTheVisibleGround",
    "PrivateVillageNpcFallbackFeetTouchTheGround",
)


class SceneReadbackTests(unittest.TestCase):
    def run_readback(self, results):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        root = Path(temporary.name)
        artifact = root / "artifacts"
        artifact.mkdir()
        tests = "".join(
            '<test-case methodname="{0}" classname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests" result="{1}" />'
            .format(name, result)
            for name, result in results.items()
        )
        (artifact / "playmode-results.xml").write_text("<test-run>{}</test-run>".format(tests), encoding="utf-8")
        env = os.environ.copy()
        env.update(SOURCE_SHA="a" * 40, GITHUB_RUN_ID="123", GITHUB_RUN_ATTEMPT="1")
        completed = subprocess.run(
            [sys.executable, str(SCRIPT), str(artifact)],
            cwd=root,
            env=env,
            capture_output=True,
            text=True,
        )
        report_path = root / "scene-readback.json"
        report = json.loads(report_path.read_text(encoding="utf-8")) if report_path.exists() else None
        return completed, report

    def test_records_private_scene_skips_as_unverified_without_failing_smoke(self):
        result, report = self.run_readback({name: "Skipped" for name in CASES})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("remain unverified", result.stdout)
        self.assertEqual(["Skipped"] * len(CASES), [case["result"] for case in report["cases"]])

    def test_rejects_a_failed_private_scene_check(self):
        results = {name: "Passed" for name in CASES}
        results[CASES[0]] = "Failed"
        result, report = self.run_readback(results)
        self.assertNotEqual(0, result.returncode)
        self.assertEqual("Failed", report["cases"][0]["result"])

    def test_rejects_missing_scene_check(self):
        result, _ = self.run_readback({name: "Passed" for name in CASES[:-1]})
        self.assertNotEqual(0, result.returncode)


if __name__ == "__main__":
    unittest.main()
