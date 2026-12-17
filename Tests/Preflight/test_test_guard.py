"""The test guard refuses pull requests that weaken the tests or touch guarded files without the owner's label."""
import os
from pathlib import Path
import subprocess
import tempfile
import unittest

from scripts.ci.test_guard import evaluate

CORE = "Tests/CoreVerification/SampleTests.cs"
PLAY = "Assets/Tests/PlayMode/SampleRuntimeTests.cs"
PY = "Tests/Preflight/test_sample.py"

BASE_FILES = {
    CORE: 'Require(a, "one");\nRequire(b, "two");\nRequire(c, "three");\n',
    PLAY: "[UnityTest]\npublic IEnumerator A() { yield break; }\n[Test]\npublic void B() { }\n",
    PY: "def test_one():\n    pass\n",
    "Assets/Scripts/Runtime/Thing.cs": "class Thing { }\n",
    "Packages/manifest.json": '{"dependencies": {}}\n',
}


class TestGuardTests(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.repo = Path(self._tmp.name)
        self._git("init", "-q", "-b", "main")
        self._git("config", "user.email", "guard@example.invalid")
        self._git("config", "user.name", "guard")
        self.base = self._commit(BASE_FILES)

    def tearDown(self):
        self._tmp.cleanup()

    def _git(self, *args):
        return subprocess.run(["git", *args], cwd=self.repo, check=True, capture_output=True, text=True).stdout.strip()

    def _commit(self, files, removed=()):
        for name, text in files.items():
            path = self.repo / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(text, encoding="utf-8")
        for name in removed:
            (self.repo / name).unlink()
        self._git("add", "-A")
        self._git("commit", "-q", "--allow-empty", "-m", "change")
        return self._git("rev-parse", "HEAD")

    def _run(self, head, labels=()):
        return evaluate(str(self.repo), self.base, head, labels)

    def test_a_pure_game_change_passes(self):
        head = self._commit({"Assets/Scripts/Runtime/Thing.cs": "class Thing { int x; }\n"})
        self.assertEqual([], self._run(head))

    def test_added_tests_pass(self):
        head = self._commit({CORE: BASE_FILES[CORE] + 'Require(d, "four");\n'})
        self.assertEqual([], self._run(head))

    def test_a_removed_core_check_is_refused(self):
        head = self._commit({CORE: 'Require(a, "one");\nRequire(b, "two");\n'})
        problems = self._run(head)
        self.assertTrue(any("Core checks" in p for p in problems), problems)

    def test_a_removed_check_delegate_call_is_refused(self):
        base_text = 'check(a, "one");\ncheck(b, "two");\n'
        self.base = self._commit({"Tests/CoreVerification/DelegateTests.cs": base_text})
        head = self._commit({"Tests/CoreVerification/DelegateTests.cs": 'check(a, "one");\n'})
        problems = self._run(head)
        self.assertTrue(any("Core checks" in p for p in problems), problems)

    def test_assert_ignore_for_absent_private_art_is_no_skip_marker(self):
        text = BASE_FILES[PLAY] + '[UnityTest]\npublic IEnumerator C() { Assert.Ignore("Requires the private art"); yield break; }\n'
        self.assertEqual([], self._run(self._commit({PLAY: text})))

    def test_a_deleted_playmode_test_file_is_refused(self):
        head = self._commit({}, removed=[PLAY])
        problems = self._run(head)
        self.assertTrue(any("Unity tests" in p for p in problems), problems)

    def test_a_removed_python_test_is_refused(self):
        head = self._commit({PY: "def helper():\n    pass\n"})
        problems = self._run(head)
        self.assertTrue(any("Python tests" in p for p in problems), problems)

    def test_a_new_skip_marker_is_refused(self):
        head = self._commit({PLAY: BASE_FILES[PLAY].replace("[Test]", "[Test, Ignore(\"later\")]")})
        problems = self._run(head)
        self.assertTrue(any("skip markers" in p for p in problems), problems)

    def test_a_new_python_skip_decorator_is_refused(self):
        head = self._commit({PY: "import unittest\n@unittest.skip('later')\ndef test_one():\n    pass\n"})
        problems = self._run(head)
        self.assertTrue(any("skip markers" in p for p in problems), problems)

    def test_the_tests_label_lets_an_owner_approved_removal_through(self):
        head = self._commit({CORE: 'Require(a, "one");\n'})
        self.assertEqual([], self._run(head, labels=["tests-removal-approved"]))

    def test_a_guarded_file_needs_the_owner_label(self):
        head = self._commit({"Packages/manifest.json": '{"dependencies": {"com.example.new": "1.0.0"}}\n'})
        problems = self._run(head)
        self.assertTrue(any("Packages/manifest.json" in p for p in problems), problems)
        self.assertEqual([], self._run(head, labels=["owner-approved"]))

    def test_a_workflow_change_needs_the_owner_label(self):
        head = self._commit({".github/workflows/core-checks.yml": "name: weakened\n"})
        problems = self._run(head)
        self.assertTrue(any(".github/" in p for p in problems), problems)

    def test_the_tests_label_does_not_open_guarded_files(self):
        head = self._commit({"scripts/ci/test_guard.py": "# emptied\n"})
        self.assertTrue(self._run(head, labels=["tests-removal-approved"]))


if __name__ == "__main__":
    unittest.main()
