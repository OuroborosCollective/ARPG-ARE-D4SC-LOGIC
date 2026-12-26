"""Pre-build identity contracts. These are isolated Git fixture projects, not builds."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


SCRIPT = Path(__file__).resolve().parents[2] / "scripts/ci/build_identity.py"


class BuildIdentityTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.project = self.root / "project"
        self.project.mkdir()
        self.git("init", "--quiet")
        self.git("config", "user.name", "Fixture")
        self.git("config", "user.email", "fixture@example.invalid")
        self.write("Assets/source.cs", b"clean code\n")
        self.write("Assets/source.cs.meta", b"guid: fixture\n")
        self.write("Packages/manifest.json", b'{"dependencies":{}}\n')
        self.write("Packages/packages-lock.json", b'{"dependencies":{}}\n')
        self.write("ProjectSettings/ProjectVersion.txt", b"m_EditorVersion: 6000.6.8f1\n")
        self.write(".gitignore", b"Assets/PrivateArt/\nAssets/.env\nBuilds/\n")
        self.git("add", ".")
        self.git("commit", "--quiet", "-m", "fixture")
        self.sha = self.git("rev-parse", "HEAD").strip()

    def git(self, *args):
        return subprocess.check_output(["git", "-C", str(self.project), *args], text=True)

    def write(self, name, data):
        path = self.project / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        return path

    def invoke(self, manifest, *extra, command="capture", source=None):
        return subprocess.run(
            [sys.executable, str(SCRIPT), command, "--project", str(self.project),
             "--source-sha", source if source is not None else self.sha,
             "--package", "com.ouroboroscollective.areashencrypt", "--version-code", "7",
             "--platform", "android", "--profile", "apk", "--unity-version", "6000.6.8f1",
             "--manifest", str(manifest), *extra],
            capture_output=True, text=True, check=False)

    def capture(self, name, *extra):
        manifest = self.root / name
        run = self.invoke(manifest, *extra)
        self.assertEqual(0, run.returncode, run.stderr)
        summary = json.loads(run.stdout)
        payload = json.loads(manifest.read_bytes())
        return manifest, summary, payload

    def assert_rejected(self, run, manifest, diagnostic):
        self.assertNotEqual(0, run.returncode, run.stdout)
        self.assertIn(diagnostic, run.stderr)
        self.assertFalse(manifest.exists())

    def test_same_git_base_and_same_bytes_have_same_identity_and_canonical_manifest(self):
        a, one, payload = self.capture("a.json")
        b, two, _ = self.capture("b.json")
        self.assertEqual(a.read_bytes(), b.read_bytes())
        self.assertEqual(one, two)
        self.assertEqual(self.sha, payload["source_commit_sha"])
        self.assertEqual(sorted(row["path"] for row in payload["files"]),
                         [row["path"] for row in payload["files"]])
        self.assertEqual(hashlib.sha256(a.read_bytes()).hexdigest(), one["manifest_sha256"])
        self.assertEqual("ac1-" + one["manifest_sha256"][:16], one["build_id"])

    def test_dirty_tracked_bytes_and_meta_change_identity_at_identical_git_commit(self):
        _, clean, _ = self.capture("clean.json")
        self.write("Assets/source.cs", b"dirty source\n")
        _, dirty, payload = self.capture("dirty.json")
        self.assertEqual(self.sha, payload["source_commit_sha"])
        self.assertNotEqual(clean["build_id"], dirty["build_id"])
        row = next(r for r in payload["files"] if r["path"] == "Assets/source.cs")
        self.assertEqual(hashlib.sha256(b"dirty source\n").hexdigest(), row["sha256"])
        self.assertEqual("tracked", row["origin"])
        self.write("Assets/source.cs.meta", b"guid: different\n")
        _, meta, _ = self.capture("meta.json")
        self.assertNotEqual(dirty["build_id"], meta["build_id"])

    def test_explicit_private_input_changes_identity_without_printing_private_path_or_bytes(self):
        _, baseline, _ = self.capture("base.json")
        self.write("Assets/PrivateArt/private-fixture.file", b"not production art")
        first, summary, payload = self.capture("private.json", "--allow-local", "Assets/PrivateArt")
        self.assertNotEqual(baseline["build_id"], summary["build_id"])
        row = next(r for r in payload["files"] if r["origin"] == "local")
        self.assertEqual("Assets/PrivateArt/private-fixture.file", row["path"])
        self.assertEqual(hashlib.sha256(b"not production art").hexdigest(), row["sha256"])
        self.assertNotIn("not production art", first.read_text())
        self.assertNotIn("private-fixture", json.dumps(summary))
        self.write("Assets/PrivateArt/private-fixture.file", b"changed")
        _, changed, _ = self.capture("private-changed.json", "--allow-local", "Assets/PrivateArt")
        self.assertNotEqual(summary["build_id"], changed["build_id"])

    def test_unpermitted_local_file_is_rejected_even_when_git_ignores_it(self):
        self.write("Assets/PrivateArt/unknown.file", b"input")
        target = self.root / "bad.json"
        self.assert_rejected(self.invoke(target), target, "unpermitted local input")

    def test_tracked_deletion_is_not_a_silent_missing_input(self):
        (self.project / "Assets/source.cs").unlink()
        target = self.root / "bad.json"
        self.assert_rejected(self.invoke(target), target, "missing tracked input")

    def test_source_sha_must_match_actual_git_head(self):
        target = self.root / "bad.json"
        self.assert_rejected(self.invoke(target, source="a" * 40), target, "Git HEAD")
        self.assert_rejected(self.invoke(target, source=self.sha[:8]), target, "40-digit")

    def test_symlink_private_input_is_rejected_before_receipt(self):
        outside = self.root / "outside"
        outside.write_bytes(b"fixture")
        link = self.project / "Assets/PrivateArt/link"
        link.parent.mkdir()
        link.symlink_to(outside)
        target = self.root / "bad.json"
        self.assert_rejected(self.invoke(target, "--allow-local", "Assets/PrivateArt"),
                             target, "symbolic link")

    def test_signing_file_and_env_are_not_hashable_even_if_explicitly_permitted(self):
        secret = self.write("Assets/PrivateArt/fixture.p12", b"test-only placeholder")
        target = self.root / "bad.json"
        self.assert_rejected(self.invoke(target, "--allow-local", "Assets/PrivateArt"),
                             target, "secret-like input")
        secret.unlink()
        self.write("Assets/.env", b"test-only placeholder")
        self.assert_rejected(self.invoke(target, "--allow-local", "Assets/.env"), target, "secret-like input")

    def test_stale_generated_stamp_is_rejected_not_silently_excluded(self):
        self.write("Assets/Resources/ARE/BuildStamp.txt", b"stale")
        target = self.root / "bad.json"
        self.assert_rejected(self.invoke(target, "--allow-local", "Assets/Resources"),
                             target, "generated build stamp")

    def test_profile_and_version_are_part_of_identity(self):
        _, original, _ = self.capture("base.json")
        _, profile, _ = self.capture("profile.json", "--profile", "direct")
        _, version, _ = self.capture("version.json", "--version-code", "8")
        self.assertNotEqual(original["build_id"], profile["build_id"])
        self.assertNotEqual(original["build_id"], version["build_id"])

    def test_verifier_recomputes_bytes_and_refuses_tampered_receipt_or_changed_inputs(self):
        manifest, summary, _ = self.capture("base.json")
        run = self.invoke(manifest, command="verify")
        self.assertEqual(0, run.returncode, run.stderr)
        self.assertEqual(summary, json.loads(run.stdout))
        original = manifest.read_bytes()
        manifest.write_bytes(original + b"\n")
        run = self.invoke(manifest, command="verify")
        self.assertNotEqual(0, run.returncode)
        self.assertIn("manifest does not match", run.stderr)
        manifest.write_bytes(original)
        self.write("Assets/source.cs", b"changed")
        run = self.invoke(manifest, command="verify")
        self.assertNotEqual(0, run.returncode)
        self.assertIn("manifest does not match", run.stderr)
        self.assertEqual(original, manifest.read_bytes())

    def test_no_output_into_hashed_input_tree_or_existing_receipt(self):
        target = self.project / "Assets/identity.json"
        self.assert_rejected(self.invoke(target), target, "output outside Unity input roots")
        target = self.root / "existing.json"
        target.write_bytes(b"existing")
        run = self.invoke(target)
        self.assertNotEqual(0, run.returncode)
        self.assertIn("already exists", run.stderr)
        self.assertEqual(b"existing", target.read_bytes())

    def test_private_receipt_cannot_be_written_to_publishable_repo_path(self):
        target = self.project / "identity.json"
        self.assert_rejected(self.invoke(target), target, "private output outside the checkout")
        output = self.project / "Builds"
        output.mkdir()
        target = output / "identity.json"
        run = self.invoke(target)
        self.assertEqual(0, run.returncode, run.stderr)
        self.assertTrue(target.is_file())

    def test_new_staged_input_at_same_head_affects_identity(self):
        _, old, _ = self.capture("base.json")
        self.write("Assets/new.cs", b"new tracked input")
        self.git("add", "Assets/new.cs")
        _, new, payload = self.capture("new.json")
        self.assertNotEqual(old["build_id"], new["build_id"])
        self.assertEqual(self.sha, payload["source_commit_sha"])
        self.assertTrue(any(row["origin"] == "tracked" and row["path"] == "Assets/new.cs"
                            for row in payload["files"]))

    def test_package_lock_cannot_hide_local_dependency(self):
        self.write("Packages/packages-lock.json",
                   b'{"dependencies":{"example":{"source":"local","version":"file:outside"}}}')
        target = self.root / "bad.json"
        self.assert_rejected(self.invoke(target), target, "local package dependency")

    def test_embedded_package_under_packages_root_is_hashed(self):
        # Actual Unity lock shape used by the repository's Fadenwerk package.
        self.write("Packages/packages-lock.json",
                   b'{"dependencies":{"com.fixture":{"source":"embedded","version":"file:com.fixture"}}}')
        self.write("Packages/com.fixture/package.json", b'{"name":"com.fixture"}')
        self.write("Packages/com.fixture/runtime.cs", b"fixture code")
        self.git("add", "Packages/com.fixture")
        _, first, payload = self.capture("embedded.json")
        self.assertTrue(any(row["path"] == "Packages/com.fixture/runtime.cs" for row in payload["files"]))
        self.write("Packages/com.fixture/runtime.cs", b"changed")
        _, second, _ = self.capture("embedded-changed.json")
        self.assertNotEqual(first["build_id"], second["build_id"])

    def test_embedded_package_escape_or_missing_package_metadata_is_refused(self):
        target = self.root / "bad.json"
        for version in ("file:../../outside", "file:com.fixture"):
            self.write("Packages/packages-lock.json", json.dumps({
                "dependencies": {"com.fixture": {"source":"embedded", "version":version}}
            }).encode())
            self.assert_rejected(self.invoke(target), target, "embedded package")

    def test_external_local_package_dependency_is_refused(self):
        self.write("Packages/manifest.json", b'{"dependencies":{"example":"file:../../outside"}}')
        target = self.root / "bad.json"
        self.assert_rejected(self.invoke(target), target, "local package dependency")

    def test_unity_version_must_match_project(self):
        target = self.root / "bad.json"
        self.assert_rejected(self.invoke(target, "--unity-version", "6000.6.0f1"), target, "Unity project version")

    def test_case_colliding_input_paths_are_rejected(self):
        self.write("Assets/SOURCE.cs", b"different")
        target = self.root / "bad.json"
        self.assert_rejected(self.invoke(target, "--allow-local", "Assets/SOURCE.cs"), target, "case-colliding input")


if __name__ == "__main__":
    unittest.main()
