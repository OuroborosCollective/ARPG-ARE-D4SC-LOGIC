"""Issue #312: a Unity test that needs private art is skipped only when that art is absent.

Play 1.0.3 went out with green suites while `ArmedRunKeepsTheReviewedGrip`, `StrikeReleasesGripAndResumesRunning` and
about thirty more tests had never run: they were ignored whenever `ARE_ENTRY_EVIDENCE_DIR` was unset, and the main
editor, where the private art lives, does not set it. An evidence folder is a place for pictures, not a reason to
run or skip a test. The only tests that may depend on it are the ones whose whole purpose is taking pictures and
the authoring fixtures listed below, which write project assets.
"""
import pathlib
import re
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
TESTS = ROOT / "Assets" / "Tests"

# `if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR"))) Assert.Ignore(...)`:
# the unset variable alone decides. A condition that also asks for the art (`art == null && ...`) is not matched.
ENV_ONLY_IGNORE = re.compile(
    r'if\s*\(\s*string\.IsNullOrEmpty\(\s*(?:System\.)?Environment\.GetEnvironmentVariable\(\s*"ARE_ENTRY_EVIDENCE_DIR"\s*\)\s*\)\s*\)'
    r'\s*\{?\s*Assert\.Ignore\(')
# `string directory = Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR"); if (string.IsNullOrEmpty(directory)) Assert.Ignore(...)`
VARIABLE_IGNORE = re.compile(
    r'(\w+)\s*=\s*(?:System\.)?Environment\.GetEnvironmentVariable\(\s*"ARE_ENTRY_EVIDENCE_DIR"\s*\)\s*;'
    r'\s*if\s*\(\s*string\.IsNullOrEmpty\(\s*\1\s*\)\s*\)\s*\{?\s*Assert\.Ignore\(')
# Authoring tests: they run an editor builder against the project and write its assets (a rebuilt bow clip, a combat
# controller, a dungeon preview prefab) before they restore them. In the main editor that is the owner's art, so they
# stay a deliberate request made in a throwaway project. This list may only shrink.
AUTHORING_TESTS_ON_REQUEST = {
    "Assets/Tests/EditMode/BowAnimationEditModeTests.cs",
    "Assets/Tests/EditMode/CombatArtBuilderEditModeTests.cs",
    "Assets/Tests/EditMode/DungeonPreviewEditModeTests.cs",
}
METHOD = re.compile(r'(?:public|private|internal|protected)\s+(?:static\s+)?[\w<>\[\], ]+?\s+(\w+)\s*\([^;{]*\)\s*\{')


def env_gated_tests(text):
    """Names of the methods in which the unset evidence folder alone ignores the test."""
    methods = [(m.start(), m.group(1)) for m in METHOD.finditer(text)]
    found = []
    for pattern in (ENV_ONLY_IGNORE, VARIABLE_IGNORE):
        for match in pattern.finditer(text):
            owner = [name for start, name in methods if start < match.start()]
            found.append(owner[-1] if owner else "?")
    return found


class PrivateArtTestGates(unittest.TestCase):
    def test_the_rule_finds_both_shapes_and_leaves_an_art_check_alone(self):
        env_only = 'public IEnumerator A() { if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR")))\n Assert.Ignore("x"); }'
        variable = 'public void B() { string d = Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR"); if (string.IsNullOrEmpty(d)) Assert.Ignore("x"); }'
        with_art = 'public void C() { if (art == null && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR"))) Assert.Ignore("x"); }'
        pictures = 'public IEnumerator D() { string d = Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR"); if (string.IsNullOrEmpty(d)) yield break; }'
        self.assertEqual(env_gated_tests(env_only), ["A"])
        self.assertEqual(env_gated_tests(variable), ["B"])
        self.assertEqual(env_gated_tests(with_art), [])
        self.assertEqual(env_gated_tests(pictures), [])

    def test_no_test_is_ignored_only_because_the_evidence_folder_is_unset(self):
        offenders = []
        for path in sorted(TESTS.rglob("*.cs")):
            if path.relative_to(ROOT).as_posix() in AUTHORING_TESTS_ON_REQUEST:
                continue
            for name in env_gated_tests(path.read_text(encoding="utf-8", errors="replace")):
                # A test that exists only to take pictures has nothing to do without a folder for them.
                if name.endswith("PicturesOnRequest"):
                    continue
                offenders.append("%s: %s" % (path.relative_to(ROOT).as_posix(), name))
        for listed in sorted(AUTHORING_TESTS_ON_REQUEST):
            self.assertTrue((ROOT / listed).is_file(), listed + " is listed as an authoring test but does not exist")
            # The exemption is for the request itself: a listed fixture that lost its gate would write project assets in
            # every run of the main editor.
            self.assertTrue(env_gated_tests((ROOT / listed).read_text(encoding="utf-8", errors="replace")),
                            listed + " writes project assets and must stay behind its request (ARE_ENTRY_EVIDENCE_DIR)")
        self.assertEqual(offenders, [], "%d tests are skipped whenever ARE_ENTRY_EVIDENCE_DIR is unset, private art or not" % len(offenders))


if __name__ == "__main__":
    unittest.main()
