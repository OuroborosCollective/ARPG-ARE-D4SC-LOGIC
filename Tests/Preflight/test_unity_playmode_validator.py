import tempfile
import unittest
from pathlib import Path

from scripts.ci.validate_unity_playmode import validate


GREEN_XML = '''<?xml version="1.0"?><test-run total="2" passed="1" failed="0" inconclusive="0" skipped="1"><test-case fullname="ok" result="Passed"/><test-case fullname="skip" result="Skipped"/></test-run>'''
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
