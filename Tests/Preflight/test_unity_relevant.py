"""The Unity PlayMode check runs only for pull requests that can change what Unity builds or how its result is judged.

Owner decision 2026-12-17 (option A): a documentation, tooling or Core-test-only pull request does not wait in the single
Unity licence queue. Everything that is not clearly outside the Unity project runs the full check (fail closed).
"""
import io
import subprocess
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path

from scripts.ci.unity_relevant import needs_unity, main


class UnityRelevantTests(unittest.TestCase):
    def test_documentation_and_notes_skip_the_unity_run(self):
        self.assertFalse(needs_unity(['docs/evidence/quality-sky-20261116/logbook-handoff.md', 'Memory.md', 'AGENTS.md']))

    def test_core_tests_preflight_tests_and_art_tools_skip_the_unity_run(self):
        self.assertFalse(needs_unity(['Tests/CoreVerification/CombatV2Tests.cs', 'Tests/Preflight/test_unity_contract.py',
                                      'Tools/Art/brennerhof/kiln_grid.py']))

    def test_other_workflows_and_the_test_guard_skip_the_unity_run(self):
        self.assertFalse(needs_unity(['.github/workflows/core-checks.yml', 'scripts/ci/test_guard.py']))

    def test_the_unity_project_always_runs(self):
        for path in ('Assets/Scripts/Runtime/AshenAtmosphere.cs', 'Assets/Tests/PlayMode/X.cs.meta',
                     'Packages/manifest.json', 'ProjectSettings/ProjectVersion.txt'):
            self.assertTrue(needs_unity([path]), path)

    def test_whatever_judges_the_unity_result_always_runs(self):
        for path in ('.github/workflows/unity-playmode-smoke.yml', 'scripts/ci/validate_unity_playmode.py',
                     'scripts/events/scene.py', 'scripts/ci/unity_relevant.py'):
            self.assertTrue(needs_unity([path]), path)

    def test_a_core_fixture_that_playmode_tests_read_runs(self):
        # ChamberDressingRuntimeTests reads Tests/CoreVerification/Fixtures/walkways-main-b20b41c-crypt.txt at run time.
        self.assertTrue(needs_unity(['Tests/CoreVerification/Fixtures/walkways-main-b20b41c-crypt.txt']))
        self.assertTrue(needs_unity(['Tests/CoreVerification/Fixtures/some-new-shared-record.txt']))
        self.assertFalse(needs_unity(['Tests/CoreVerification/WalkwayTests.cs']))

    def test_one_unity_file_among_documentation_runs(self):
        self.assertTrue(needs_unity(['Memory.md', 'docs/a.md', 'Assets/Scripts/Core/CombatActions.cs']))

    def test_unknown_files_and_an_empty_change_list_fail_closed(self):
        self.assertTrue(needs_unity(['some-new-root-file.txt']))
        self.assertTrue(needs_unity(['.gitattributes']))
        self.assertTrue(needs_unity([]))

    def test_a_path_that_climbs_out_of_a_skipped_folder_is_judged_by_where_it_lands(self):
        self.assertTrue(needs_unity(['docs/../Assets/Scripts/Core/CombatActions.cs']))
        self.assertTrue(needs_unity(['Tools/../../outside.cs']))

    def test_a_markdown_file_inside_the_unity_project_still_runs(self):
        self.assertTrue(needs_unity(['Assets/PrivateArt/README.md']))

    def test_git_paths_preserve_special_characters_and_directory_boundaries(self):
        cases = (
            ("docs/Überblick.md", False),
            ("docs/Notes\nAssets/Example.txt", False),
            ("Assets/Überblick.txt", True),
            ("docs\\unknown.txt", True),
            (" docs/unknown.txt", True),
        )
        with tempfile.TemporaryDirectory() as folder:
            def git(*args):
                return subprocess.check_output(
                    ["git", "-C", folder, "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid",
                     "-c", "core.quotePath=true", *args], text=True,
                ).strip()

            git("init", "-q")
            git("commit", "--allow-empty", "-qm", "base")
            for path, expected in cases:
                with self.subTest(path=path):
                    base = git("rev-parse", "HEAD")
                    changed = Path(folder) / path
                    changed.parent.mkdir(parents=True, exist_ok=True)
                    changed.write_text("fixture", encoding="utf-8")
                    git("add", "--", path)
                    git("commit", "-qm", "add fixture")
                    out = io.StringIO()
                    with redirect_stdout(out):
                        self.assertEqual(0, main(["--base", base, "--head", "HEAD", "--repo", folder]))
                    self.assertEqual(f"unity={str(expected).lower()}", out.getvalue().strip())

    def test_git_relative_diff_cannot_hide_assets_from_a_subdirectory(self):
        with tempfile.TemporaryDirectory() as folder:
            def git(*args):
                return subprocess.check_output(
                    ["git", "-C", folder, "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid",
                     *args], text=True,
                ).strip()

            git("init", "-q")
            git("config", "diff.relative", "true")
            docs = Path(folder) / "docs"
            docs.mkdir()
            notes = docs / "notes.md"
            notes.write_text("base", encoding="utf-8")
            git("add", ".")
            git("commit", "-qm", "base")
            base = git("rev-parse", "HEAD")
            assets = Path(folder) / "Assets"
            assets.mkdir()
            (assets / "example.txt").write_text("Unity input", encoding="utf-8")
            notes.write_text("changed", encoding="utf-8")
            git("add", ".")
            git("commit", "-qm", "change documentation and Unity input")

            out = io.StringIO()
            with redirect_stdout(out):
                self.assertEqual(0, main(["--base", base, "--head", "HEAD", "--repo", str(docs)]))
            self.assertEqual("unity=true", out.getvalue().strip())

    def test_git_submodule_ignore_cannot_hide_a_unity_asset_change(self):
        with tempfile.TemporaryDirectory() as folder:
            def git(*args):
                return subprocess.check_output(
                    ["git", "-C", folder, "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid",
                     *args], text=True,
                ).strip()

            git("init", "-q")
            git("commit", "--allow-empty", "-qm", "first asset revision")
            old_asset = git("rev-parse", "HEAD")
            git("commit", "--allow-empty", "-qm", "second asset revision")
            new_asset = git("rev-parse", "HEAD")

            asset_path = "Assets/Shared"
            notes = Path(folder) / "README.md"
            notes.write_text("base", encoding="utf-8")
            git("config", "-f", ".gitmodules", "submodule.shared.path", asset_path)
            git("config", "-f", ".gitmodules", "submodule.shared.url", "./shared")
            git("config", "-f", ".gitmodules", "submodule.shared.ignore", "all")
            git("add", "README.md", ".gitmodules")
            git("update-index", "--add", "--cacheinfo", f"160000,{old_asset},{asset_path}")
            git("commit", "-qm", "base with shared assets")
            base = git("rev-parse", "HEAD")

            notes.write_text("head", encoding="utf-8")
            git("add", "README.md")
            git("update-index", "--cacheinfo", f"160000,{new_asset},{asset_path}")
            git("commit", "-qm", "change shared assets and documentation")

            out = io.StringIO()
            with redirect_stdout(out):
                self.assertEqual(0, main(["--base", base, "--head", "HEAD", "--repo", folder]))
            self.assertEqual("unity=true", out.getvalue().strip())

    def test_when_git_cannot_answer_the_run_happens(self):
        with tempfile.TemporaryDirectory() as folder:
            out = io.StringIO()
            with redirect_stdout(out):
                code = main(['--base', '0' * 40, '--head', '1' * 40, '--repo', folder])
            self.assertEqual(0, code)
            self.assertIn('unity=true', out.getvalue())

    def test_ambiguous_merge_bases_cannot_skip_unity(self):
        with tempfile.TemporaryDirectory() as folder:
            repo = Path(folder)

            def git(*args):
                return subprocess.check_output(
                    ["git", "-C", folder, "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid",
                     *args], text=True,
                ).strip()

            git("init", "-q")
            git("commit", "--allow-empty", "-qm", "common ancestor")
            root = git("rev-parse", "HEAD")
            asset = repo / "Assets" / "sample.txt"
            asset.parent.mkdir()
            asset.write_text("Unity input", encoding="utf-8")
            git("add", ".")
            asset_tree = git("write-tree")
            empty_tree = git("rev-parse", f"{root}^{{tree}}")
            left = git("commit-tree", asset_tree, "-p", root, "-m", "add asset")
            right = git("commit-tree", empty_tree, "-p", root, "-m", "parallel history")
            base = git("commit-tree", asset_tree, "-p", left, "-p", right, "-m", "base merge")
            docs = repo / "docs" / "note.md"
            docs.parent.mkdir()
            docs.write_text("documentation", encoding="utf-8")
            git("add", ".")
            head = git("commit-tree", git("write-tree"), "-p", right, "-p", left, "-m", "head merge")

            self.assertCountEqual([left, right], git("merge-base", "--all", base, head).splitlines())
            out = io.StringIO()
            with redirect_stdout(out):
                self.assertEqual(0, main(["--base", base, "--head", head, "--repo", folder]))
            self.assertEqual("unity=true", out.getvalue().strip())


if __name__ == '__main__':
    unittest.main()
