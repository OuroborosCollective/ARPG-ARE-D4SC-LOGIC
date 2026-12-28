"""Pre-build identity contracts. These are isolated Git fixture projects, not builds."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest import mock
import zipfile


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

    def test_receipt_under_searchable_parent_needs_no_directory_listing(self):
        ancestor = self.root / "search-only"
        folder = ancestor / "private"
        folder.mkdir(parents=True)
        manifest = folder / "source.json"
        ancestor.chmod(0o100)
        try:
            for command in ("capture", "verify"):
                run = self.invoke(manifest, command=command)
                self.assertEqual(0, run.returncode, run.stderr)
            self.assertTrue(manifest.is_file())
        finally:
            ancestor.chmod(0o700)

    def test_moved_receipt_directory_cancels_the_write(self):
        from scripts.ci import build_identity

        folder = self.root / "reports"
        archived = self.root / "archived"
        folder.mkdir()
        with build_identity.receipt_path(folder / "digest.json", self.project) as target:
            folder.rename(archived)
            with self.assertRaises((ValueError, FileNotFoundError)):
                build_identity.create_private_receipt(target, b"{}")
        self.assertEqual([], list(archived.iterdir()))

    def recorded_io(self, manifest, *extra, command="capture"):
        # Observe real filesystem operations in a separate process. Audit hooks are process-wide.
        probe = """
import json, os, sys
from pathlib import Path
sys.path.insert(0, str(Path(sys.argv[1]).parent))
import build_identity
events = {"read": [], "publish": []}
def observe(event, args):
    if event == "open" and isinstance(args[0], str) and not args[2] & os.O_CREAT:
        events["read"].append(Path(args[0]).name)
    if event == "os.link":
        src, dst, a, b = args
        held = a >= 0 and b >= 0 and os.path.samestat(os.fstat(a), os.fstat(b))
        events["publish"].append([str(dst), held and os.path.samestat(os.fstat(a), folder.stat())])
option = "--artifact-receipt" if "--artifact-receipt" in sys.argv else "--manifest"
folder = Path(sys.argv[sys.argv.index(option) + 1]).parent
sys.addaudithook(observe)
result = build_identity.main(sys.argv[2:])
print(json.dumps(events), file=sys.stderr)
sys.exit(result)
"""
        result = subprocess.run(
            [sys.executable, "-B", "-c", probe, str(SCRIPT), command, "--project", str(self.project),
             "--source-sha", self.sha, "--package", "com.ouroboroscollective.areashencrypt",
             "--version-code", "7", "--platform", "android", "--profile", "apk",
             "--unity-version", "6000.6.8f1", "--manifest", str(manifest), *extra],
            capture_output=True, text=True, check=False)
        self.assertEqual(0, result.returncode, result.stderr)
        return json.loads(result.stderr.splitlines()[-1])

    def test_metadata_is_validated_from_the_same_read_as_its_digest(self):
        self.write("Packages/packages-lock.json",
                   b'{"dependencies":{"com.fixture":{"source":"embedded","version":"file:com.fixture"}}}')
        self.write("Packages/com.fixture/package.json", b'{"name":"com.fixture"}')
        self.git("add", "Packages/com.fixture")
        manifest = self.root / "source.json"
        events = self.recorded_io(manifest)
        rows = json.loads(manifest.read_bytes())["files"]
        for name in ("manifest.json", "packages-lock.json", "ProjectVersion.txt", "package.json"):
            with self.subTest(name=name):
                row, = [r for r in rows if Path(r["path"]).name == name]
                self.assertEqual(hashlib.sha256((self.project / row["path"]).read_bytes()).hexdigest(),
                                 row["sha256"])
                self.assertEqual(1, events["read"].count(name))

    def test_both_private_receipts_are_published_relative_to_the_held_directory(self):
        folder = self.root / "private"
        folder.mkdir()
        manifest, receipt = folder / "source.json", folder / "package.json"
        capture = self.recorded_io(manifest)
        stamp, _ = self.stamp(manifest)
        apk = self.apk_fixture("candidate.apk", stamp)
        check = self.recorded_io(manifest, "--artifact", str(apk), "--artifact-receipt",
                                 str(receipt), command="verify-apk")
        self.assertEqual({manifest, receipt}, set(folder.iterdir()))
        for path, events in ((manifest, capture), (receipt, check)):
            with self.subTest(receipt=path.name):
                self.assertEqual(0, path.stat().st_mode & 0o077)
                self.assertEqual([[path.name, True]], events["publish"])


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

    def test_reserved_logical_stamp_locations_must_be_free(self):
        # Resources.Load<TextAsset>("ARE/BuildStamp") omits the extension
        # and shares the same resource key across all included folders.
        for index, name in enumerate((
                "Assets/PrivateArt/X/Resources/ARE/BuildStamp.txt",
                "Assets/Resources/ARE/BuildStamp.bytes",
                "Packages/com.test.pilot/Runtime/Resources/are/buildstamp.csv",
                "Assets/Resources/ARE/BuiLdStAmP.json.meta",
                "Assets/Resources/ARE/BuildStamp",
                "Assets/StreamingAssets/Old/BuildIdentity.json",
                "Assets/StreamingAssets/qa/buildIDENTITY.JSON.meta")):
            with self.subTest(name=name):
                created = [p for p in (self.project / name).parents if not p.exists()]
                artifact = self.write(name, b"stale declaration")
                target = self.root / f"bad-{index}.json"
                try:
                    self.assert_rejected(self.invoke(target, "--allow-local", name),
                                         target, "generated build stamp")
                    self.assertEqual(artifact.read_bytes(), b"stale declaration")
                finally:
                    artifact.unlink()
                    for p in created:
                        p.rmdir()

    def test_other_resources_and_ordinary_project_names_still_bind(self):
        names = ("Assets/Resources/Story/ARE/BuildStamp.txt", "Assets/ARE/BuildStamp.bytes",
                 "Assets/PrivateArt/Resources/ARE/BuildStamp.legacy.txt",
                 "Assets/Resources/ARE/BuildStampProfile.json", "Assets/Resources/ARE/BuildIdentity.json",
                 "Assets/StreamingAssets/ARE/BuildIdentity.old.json", "ProjectSettings/BuildStamp.txt")
        args = []
        for name in names:
            self.write(name, b"unrelated")
            args += ["--allow-local", name]
        target, _, _ = self.capture("allowed.json", *args)
        self.assertEqual(self.invoke(target, *args, command="verify").returncode, 0)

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

    def assert_package_refusal(self, result, target, reason):
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertTrue(result.stderr.startswith("Build input identity refused: "), result.stderr)
        self.assert_rejected(result, target, reason)

    def bind_folder(self):
        name = "com.fixture.editor"
        folder = self.root / "editor package"
        folder.mkdir()
        (folder / "package.json").write_text(json.dumps({
            "name": name, "version": "1.0.0", "dependencies": {"com.unity.ugui": "2.0.0"}}))
        (folder / "Editor.cs").write_bytes(b"// first\n")
        uri = "file:" + str(folder)
        self.write("Packages/manifest.json", json.dumps({"dependencies": {name: uri}}).encode())
        self.write("Packages/packages-lock.json", json.dumps({"dependencies": {name: {
            "version": uri, "source": "local", "depth": 0,
            "dependencies": {"com.unity.ugui": "2.0.0"}}}}).encode())
        return folder, ("--bind-package", name, str(folder))

    def test_explicit_folder_uses_actual_bytes_and_keeps_paths_private(self):
        folder, binding = self.bind_folder()
        refused = self.root / "refused.json"
        self.assert_package_refusal(self.invoke(refused), refused, "local package")
        original, info, data = self.capture("first.json", *binding)
        self.assertEqual(self.sha, data["source_commit_sha"])
        self.assertNotIn(str(folder), original.read_text())
        rows = {r["path"]: r for r in data["files"] if r["origin"] == "local-package"}
        key = "Packages/com.fixture.editor/"
        self.assertEqual({key + "Editor.cs", key + "package.json"}, set(rows))
        self.assertEqual(hashlib.sha256(b"// first\n").hexdigest(), rows[key + "Editor.cs"]["sha256"])
        stamp = self.invoke(original, *binding, command="stamp")
        self.assertEqual(0, stamp.returncode, stamp.stderr)
        self.assertEqual(info["build_id"], json.loads(stamp.stdout)["build_id"])
        self.assertNotIn("com.fixture.editor", stamp.stdout)
        self.assertNotIn(str(self.root), stamp.stdout)
        (folder / "Editor.cs").write_bytes(b"// other\n")
        for action in ("verify", "stamp"):
            changed = self.invoke(original, *binding, command=action)
            self.assertNotEqual(0, changed.returncode)
            self.assertEqual("", changed.stdout)
        _, other, _ = self.capture("second.json", *binding)
        self.assertNotEqual(info["build_id"], other["build_id"])

    def test_package_binding_requires_matching_request_manifest_lock_and_description(self):
        folder, binding = self.bind_folder()
        manifest = self.project / "Packages/manifest.json"
        lock = self.project / "Packages/packages-lock.json"
        desc = folder / "package.json"
        for path, body in (
                (manifest, '{"dependencies":{}}'),
                (manifest, '{"dependencies":{"com.fixture.editor":"file:../other"}}'),
                (lock, '{"dependencies":{}}'),
                (lock, lock.read_text().replace('"local"', '"embedded"')),
                (lock, lock.read_text().replace('"depth": 0', '"depth": 1')),
                (lock, lock.read_text().replace("editor package", "other")),
                (desc, '{"name":"com.wrong"}'),
                (desc, '{"name":"com.fixture.editor","name":"com.fixture.editor"}'),
                (desc, desc.read_text().replace("2.0.0", "file:../not-bound"))):
            with self.subTest(path=path, body=body):
                prior = path.read_bytes()
                try:
                    path.write_text(body)
                    target = self.root / "mismatch.json"
                    self.assert_package_refusal(self.invoke(target, *binding), target, "package")
                finally:
                    path.write_bytes(prior)

    def test_package_binding_denies_aliases_overlap_and_writes_into_the_input(self):
        folder, binding = self.bind_folder()
        alias = self.root / "link"
        alias.symlink_to(folder, target_is_directory=True)
        for args in (binding + binding, binding[:-1] + (str(alias),),
                     binding[:-1] + (str(self.project),), binding[:-1] + (str(self.root),),
                     binding[:-1] + ("../package",), binding + ("--bind-package", "com.other", str(folder))):
            with self.subTest(args=args):
                out = self.root / "bad-path.json"
                self.assert_package_refusal(self.invoke(out, *args), out, "package")
        target = folder / "unexpected.json"
        self.assert_package_refusal(self.invoke(target, *binding), target, "package")
        (self.project / "Packages/Com.Fixture.Editor").mkdir()
        out = self.root / "overlap.json"
        self.assert_package_refusal(self.invoke(out, *binding), out, "package")

    def test_external_package_refuses_hidden_entries_at_any_depth(self):
        folder, binding = self.bind_folder()
        for name in (".gitignore", "Subdir/.index", "Subdir/Editor/.config/settings"):
            with self.subTest(name=name):
                f = folder / name
                f.parent.mkdir(parents=True, exist_ok=True)
                f.write_bytes(b"hidden")
                out = self.root / "hidden.json"
                try:
                    self.assert_package_refusal(self.invoke(out, *binding), out, "hidden local package input")
                finally:
                    f.unlink()

    def test_external_package_gets_the_same_input_checks(self):
        folder, binding = self.bind_folder()
        for name, why in (("credentials.jks", "secret"), ("editor.cs", "case-colliding"),
                          ("Resources/ARE/BuildStamp.txt", "stamp"), ("link", "symbolic link")):
            with self.subTest(name=name):
                f = folder / name
                f.parent.mkdir(parents=True, exist_ok=True)
                if name == "link":
                    f.symlink_to(folder / "package.json")
                else:
                    f.write_bytes(b"conflict")
                try:
                    out = self.root / "bad-file.json"
                    self.assert_package_refusal(self.invoke(out, *binding), out, why)
                finally:
                    f.unlink()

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

    def stamp(self, manifest):
        run = self.invoke(manifest, command="stamp")
        self.assertEqual(0, run.returncode, run.stderr)
        return run.stdout.encode("utf-8"), json.loads(run.stdout)

    def apk_fixture(self, name, stamp=None, shadow=None):
        # Actual ZIP bytes with only the minimum structural fixture entries.
        # Not a Unity build, signed package, Android install, or runtime test.
        path = self.root / name
        with zipfile.ZipFile(path, 'w', compression=zipfile.ZIP_STORED) as archive:
            for entry in ('AndroidManifest.xml', 'classes.dex',
                          'lib/arm64-v8a/libil2cpp.so', 'lib/arm64-v8a/libunity.so'):
                archive.writestr(entry, b'ZIP fixture, not an Android binary' * 40)
            if stamp is not None:
                archive.writestr('assets/ARE/BuildIdentity.json', stamp)
            if shadow is not None:
                archive.writestr('assets/are/buildidentity.JSON', shadow)
        return path

    def apk_check(self, manifest, apk, receipt):
        return self.invoke(manifest, '--artifact', str(apk), '--artifact-receipt', str(receipt),
                           command='verify-apk')


    # Structural ZIP fixtures only, never signed builds, launches or device evidence.
    def player_inputs(self, kind):
        flags = ('--profile', kind, '--platform', 'windows' if kind == 'windows' else 'android')
        manifest, _, _ = self.capture(kind + '-inputs.json', *flags)
        run = self.invoke(manifest, *flags, command='stamp')
        self.assertEqual(0, run.returncode, run.stderr)
        return manifest, flags, run.stdout.encode('utf-8')

    def pack_player(self, kind, paths, *, omit=None, empty=None, extra=()):
        windows = ('ARE Ashen Crypt.exe', 'UnityPlayer.dll',
                   'ARE Ashen Crypt_Data/globalgamemanagers',
                   'ARE Ashen Crypt_Data/Managed/AreArpg.Runtime.dll',
                   'ARE Ashen Crypt_Data/Managed/AreArpg.Core.dll')
        bundle = ('BundleConfig.pb', 'base/manifest/AndroidManifest.xml', 'base/dex/classes.dex',
                  'base/lib/arm64-v8a/libil2cpp.so', 'base/lib/arm64-v8a/libunity.so')
        archive = self.root / ('sample.zip' if kind == 'windows' else 'sample.aab')
        with zipfile.ZipFile(archive, 'w', compression=zipfile.ZIP_DEFLATED) as z:
            for entry in (windows if kind == 'windows' else bundle) + tuple(extra):
                if entry != omit:
                    z.writestr(entry, b'' if entry == empty else bytes(range(256)) * 4)
            for name, payload in paths:
                z.writestr(name, payload)
        return archive

    def player_check(self, kind, manifest, flags, archive, receipt):
        return self.invoke(manifest, *flags, '--artifact', str(archive),
                           '--artifact-receipt', str(receipt), command='verify-' + kind)

    def test_resource_folder_names_are_not_build_stamps(self):
        for suffix in ("", ".legacy"):
            with self.subTest(suffix=suffix):
                folder = "Assets/Resources/ARE/BuildStamp" + suffix
                self.write(folder + "/Story.txt", b"unrelated story")
                self.write(folder + ".meta", b"folderAsset: yes")
                self.git("add", "Assets")
                self.git("commit", "-qm", "add unrelated resource folder")
                self.sha = self.git("rev-parse", "HEAD").strip()
                args = ("--allow-local", folder, "--allow-local", folder + ".meta")
                target, _, _ = self.capture("folder" + suffix + ".json", *args)
                self.assertEqual(self.invoke(target, *args, command="verify").returncode, 0)

    def test_player_archive_rejects_file_directory_prefix_collisions_in_either_order(self):
        for kind, prefix in (("windows", "ARE Ashen Crypt_Data/StreamingAssets"),
                             ("aab", "base/assets")):
            manifest, flags, stamp = self.player_inputs(kind)
            identity = (prefix + "/ARE/BuildIdentity.json", stamp)
            for i, member in enumerate((prefix.split("/")[0], prefix.upper())):
                for reverse in (True, False):
                    with self.subTest(kind=kind, member=member, reverse=reverse):
                        paths = [identity, (member, b"file at a directory name")]
                        archive = self.pack_player(kind, paths[::-1] if reverse else paths)
                        out = self.root / f"{kind}-{i}-{reverse}.receipt"
                        self.assert_rejected(self.player_check(kind, manifest, flags, archive, out),
                                             out, "ambiguous archive member")
            for reverse in (True, False):
                paths = [identity, (prefix + "/", b""), (prefix + "/ARE/", b"")]
                archive = self.pack_player(kind, paths[::-1] if reverse else paths)
                out = self.root / f"{kind}-dirs-{reverse}.receipt"
                run = self.player_check(kind, manifest, flags, archive, out)
                self.assertEqual(0, run.returncode, run.stderr)


    def test_exact_stamp_injection_destinations_cannot_be_folders(self):
        for i, path in enumerate(("Assets/Resources/ARE/BuildStamp.txt",
                                  "Assets/StreamingAssets/ARE/BuildIdentity.json")):
            with self.subTest(path=path):
                folder = self.project / path
                folder.mkdir(parents=True)
                target = self.root / f"folder-at-output-{i}.json"
                try:
                    self.assert_rejected(self.invoke(target), target, "generated build stamp")
                finally:
                    folder.rmdir()


    # Synthetic archive fixtures exercise the private CLI boundary only. They
    # are not a Unity build, device run or release-cache equivalence proof.
    def prepare_batch_check(self):
        manifest, flags, stamp = self.player_inputs("aab")
        artifact = self.pack_player("aab", [("base/assets/ARE/BuildIdentity.json", stamp)])
        folder = self.root / "unity-run"
        folder.mkdir()
        target = self.root / "release.receipt"
        opts = (*flags, "--unity-run", str(folder), "--artifact", str(artifact),
                "--artifact-receipt", str(target))

        def verify():
            return self.invoke(manifest, *opts, command="verify-aab")

        return verify, folder, target

    _editor = b"Unity Editor version:    6000.6.8f1 (237b6593792b)\n"
    _built = b"Build Finished, Result: Success.\n"
    _done = b"Exiting batchmode successfully now!\n"

    def test_batch_exit_zero_cannot_reverse_a_failed_or_incomplete_unity_build(self):
        verify, folder, target = self.prepare_batch_check()
        for body in (b"Build Finished, Result: Failure.\n",
                     self._built, self._done, self._done + self._built,
                     self._built + self._built + self._done,
                     self._built + self._done + self._editor,
                     self._built + self._done + b"No space left on device\n",
                     self._built + b"Aborting batchmode due to failure\n" + self._done):
            with self.subTest(body=body):
                (folder / "unity.log").write_bytes(self._editor + b"PrivatePlantName\n" + body)
                (folder / "build.exit").write_bytes(b"0\n")
                run = verify()
                self.assert_rejected(run, target, "Unity run refused")
                self.assertNotIn("PrivatePlantName", run.stderr + run.stdout)

    def test_batch_requires_matching_editor_and_real_exit_status(self):
        verify, folder, target = self.prepare_batch_check()
        for editor, wrapper in ((self._editor.replace(b"8f1", b"7f1"), b"0\n"),
                                (self._editor, b"1\n"), (self._editor, b"00\n"),
                                (self._editor, b"0\n1"), (self._editor, b"")):
            with self.subTest(editor=editor, wrapper=wrapper):
                (folder / "unity.log").write_bytes(editor + self._built + self._done)
                (folder / "build.exit").write_bytes(wrapper)
                self.assert_rejected(verify(), target, "Unity run refused")

    def test_batch_rejects_replaced_or_premature_exit_and_missing_files(self):
        import os
        verify, folder, target = self.prepare_batch_check()
        self.assert_rejected(verify(), target, "Cannot read the requested Unity run")
        log, status = folder / "unity.log", folder / "build.exit"
        log.write_bytes(self._editor + self._built + self._done)
        real = self.root / "earlier.exit"
        real.write_bytes(b"0\n")
        status.symlink_to(real)
        self.assert_rejected(verify(), target, "Unity run refused")
        status.unlink()
        status.write_bytes(b"0\n")
        os.utime(status, (1, 1))
        self.assert_rejected(verify(), target, "Unity run refused")
        self.assertEqual(b"0\n", real.read_bytes())

    def test_batch_readback_adds_only_run_evidence_to_the_existing_archive_receipt(self):
        verify, folder, target = self.prepare_batch_check()
        log = (self._editor + b"PrivatePlantName\n" + self._built + self._done).replace(b"\n", b"\r\n")
        (folder / "unity.log").write_bytes(log)
        (folder / "build.exit").write_bytes(b"0\r\n")
        run = verify()
        self.assertEqual(0, run.returncode, run.stderr)
        self.assertEqual(run.stdout.encode("utf-8"), target.read_bytes())
        self.assertNotIn("PrivatePlantName", run.stdout + run.stderr)
        self.assertNotIn(str(folder), run.stdout)
        receipt = json.loads(run.stdout)
        self.assertEqual("not-verified", receipt["runtime_status"])
        self.assertEqual("not-verified", receipt["signature_status"])
        evidence = receipt["unity_batch"]
        self.assertEqual("operator-supplied", evidence["artifact_association"])
        self.assertEqual("6000.6.8f1", evidence["unity"])
        self.assertEqual(hashlib.sha256(log).hexdigest(), evidence["log_sha256"])
        self.assertEqual(hashlib.sha256(b"0\r\n").hexdigest(), evidence["exit_sha256"])

    def test_batch_refuses_evidence_changed_during_archive_inspection(self):
        manifest, flags, stamp = self.player_inputs("aab")
        artifact = self.pack_player("aab", [("base/assets/ARE/BuildIdentity.json", stamp)])
        target = self.root / "release.receipt"
        folder = self.root / "unity-run"
        folder.mkdir()
        log = self._editor + self._built + self._done
        (folder / "unity.log").write_bytes(log)
        (folder / "build.exit").write_bytes(b"0\n")
        # Run the real archive check. Both reads are valid on their own.
        probe = r"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(sys.argv[1]).parent))
import build_identity
folder = Path(sys.argv[sys.argv.index("--unity-run") + 1])
inspect = build_identity.player_identity_receipt
def change_after_inspection(*args, **kwargs):
    result = inspect(*args, **kwargs)
    with (folder / "unity.log").open("ab") as stream:
        stream.write(b"\n")
    (folder / "build.exit").write_bytes(b"0\n")
    return result
build_identity.player_identity_receipt = change_after_inspection
sys.exit(build_identity.main(sys.argv[2:]))
"""
        run = subprocess.run(
            [sys.executable, "-B", "-c", probe, str(SCRIPT), "verify-aab",
             "--project", str(self.project), "--source-sha", self.sha,
             "--package", "com.ouroboroscollective.areashencrypt", "--version-code", "7",
             "--unity-version", "6000.6.8f1", "--manifest", str(manifest), *flags,
             "--unity-run", str(folder), "--artifact", str(artifact),
             "--artifact-receipt", str(target)], capture_output=True, text=True, check=False)
        self.assertEqual(log + b"\n", (folder / "unity.log").read_bytes())
        self.assertEqual(1, run.returncode)
        self.assertEqual("", run.stdout)
        self.assert_rejected(run, target, "Unity batch changed during archive verification")

    def test_batch_context_is_invalid_without_a_player_archive(self):
        target = self.root / "unused.json"
        run = self.invoke(target, "--unity-run", str(self.root))
        self.assert_rejected(run, target, "requires player verification")

    def test_windows_and_bundle_verify_exact_identity_and_whole_file(self):
        for kind, prefix in [('windows', 'ARE Ashen Crypt_Data/StreamingAssets'),
                             ('aab', 'base/assets')]:
            manifest, flags, stamp = self.player_inputs(kind)
            location = prefix + '/ARE/BuildIdentity.json'
            archive = self.pack_player(kind, [(location, stamp)])
            out = self.root / (kind + '.receipt')
            run = self.player_check(kind, manifest, flags, archive, out)
            self.assertEqual(0, run.returncode, run.stderr)
            self.assertEqual(run.stdout.encode('utf-8'), out.read_bytes())
            result = json.loads(run.stdout)
            self.assertEqual(json.loads(stamp), result['identity'])
            self.assertEqual(hashlib.sha256(stamp).hexdigest(), result['stamp_sha256'])
            self.assertEqual(location, result['stamp_path'])
            self.assertEqual(hashlib.sha256(archive.read_bytes()).hexdigest(), result['artifact_sha256'])
            self.assertEqual(archive.stat().st_size, result['artifact_size_bytes'])
            self.assertEqual('not-verified', result['runtime_status'])
            self.assertEqual('not-verified', result['signature_status'])
            self.assertEqual('not-verified', result['install_status'])
            self.assertEqual('not-verified', result['package_metadata_status'])
            self.assertNotIn(str(self.root), run.stdout)
            previous = out.read_bytes()
            again = self.player_check(kind, manifest, flags, archive, out)
            self.assertNotEqual(0, again.returncode)
            self.assertEqual(previous, out.read_bytes())

    def test_bundle_split_stamp_requires_the_module_manifest(self):
        manifest, flags, raw = self.player_inputs('aab')
        for pack in ('UnityDataAssetPack', 'UnityStreamingAssetPack'):
            where = pack + '/assets/ARE/BuildIdentity.json'
            bundle = self.pack_player('aab', [(where, raw)])
            target = self.root / (pack + '.receipt')
            self.assert_rejected(self.player_check('aab', manifest, flags, bundle, target), target,
                                 'asset pack manifest')
            bundle = self.pack_player('aab', [(where, raw)], extra=(pack + '/manifest/AndroidManifest.xml',))
            check = self.player_check('aab', manifest, flags, bundle, target)
            self.assertEqual(0, check.returncode, check.stderr)
            self.assertEqual(where, json.loads(check.stdout)['stamp_path'])

    def test_any_unbound_or_ambiguous_embedded_stamp_is_refused(self):
        out = self.root / 'denied.json'
        for kind, where in [('windows', 'ARE Ashen Crypt_Data/StreamingAssets/ARE/BuildIdentity.json'),
                            ('aab', 'base/assets/ARE/BuildIdentity.json')]:
            manifest, flags, raw = self.player_inputs(kind)
            for entries in [[], [('unused/BuildIdentity.json', raw)], [(where, raw + b' ')],
                            [(where.lower(), raw)], [(where, raw), (where.lower(), raw)],
                            [(where, raw), ('extra/BuildIdentity.json', raw)],
                            [(where, raw), ('extra/../' + where, raw)],
                            [(where, raw), (where.replace('/', '\\'), raw)],
                            [(where, raw), ('UnityDataAssetPack/assets/ARE/BuildIdentity.json', raw)]]:
                with self.subTest(kind=kind, names=[name for name, data in entries]):
                    path = self.pack_player(kind, entries)
                    run = self.player_check(kind, manifest, flags, path, out)
                    self.assertNotEqual(0, run.returncode)
                    self.assertFalse(out.exists())

    def test_player_empty_or_missing_required_members_and_payload_damage(self):
        out = self.root / 'denied.json'
        for kind, where, required in [
                ('windows', 'ARE Ashen Crypt_Data/StreamingAssets/ARE/BuildIdentity.json',
                 ['ARE Ashen Crypt.exe', 'UnityPlayer.dll', 'ARE Ashen Crypt_Data/globalgamemanagers',
                  'ARE Ashen Crypt_Data/Managed/AreArpg.Runtime.dll', 'ARE Ashen Crypt_Data/Managed/AreArpg.Core.dll']),
                ('aab', 'base/assets/ARE/BuildIdentity.json',
                 ['BundleConfig.pb', 'base/manifest/AndroidManifest.xml', 'base/dex/classes.dex',
                  'base/lib/arm64-v8a/libunity.so', 'base/lib/arm64-v8a/libil2cpp.so'])]:
            manifest, flags, raw = self.player_inputs(kind)
            for option in ('empty', 'omit'):
                for name in required:
                    with self.subTest(kind=kind, member=name, option=option):
                        path = self.pack_player(kind, [(where, raw)], **{option: name})
                        self.assert_rejected(self.player_check(kind, manifest, flags, path, out), out,
                                             'missing or empty')
            path = self.pack_player(kind, [(where, raw)])
            data = bytearray(path.read_bytes())
            # Damage a ZIP member outside the stamp, leaving the central directory intact.
            data[30 + len(required[0]) + 3] ^= 0x40
            path.write_bytes(data)
            self.assertNotEqual(0, self.player_check(kind, manifest, flags, path, out).returncode)
            self.assertFalse(out.exists())

    def test_player_refuses_wrong_target_or_changed_source_without_a_receipt(self):
        path = 'ARE Ashen Crypt_Data/StreamingAssets/ARE/BuildIdentity.json'
        manifest, flags, raw = self.player_inputs('aab')
        archive = self.pack_player('windows', [(path, raw)])
        target = self.root / 'denied.json'
        self.assert_rejected(self.player_check('windows', manifest, flags, archive, target),
                             target, 'requires Windows identity')
        self.assert_rejected(self.player_check('aab', manifest, flags, archive, target),
                             target, 'requires Android identity')
        manifest, flags, raw = self.player_inputs('windows')
        archive = self.pack_player('windows', [(path, raw)])
        self.write('Assets/source.cs', b'input drift\n')
        self.assert_rejected(self.player_check('windows', manifest, flags, archive, target),
                             target, 'manifest does not match')


    def test_stamp_is_canonical_and_contains_only_public_identity(self):
        self.write('Assets/PrivateArt/private-name.bin', b'private fixture bytes')
        manifest, summary, _ = self.capture('inputs.json', '--allow-local', 'Assets/PrivateArt')
        run = self.invoke(manifest, '--allow-local', 'Assets/PrivateArt', command='stamp')
        self.assertEqual(0, run.returncode, run.stderr)
        stamp = json.loads(run.stdout)
        self.assertEqual({'schema', 'build_id', 'manifest_sha256', 'source_commit_sha', 'package',
                          'version_code', 'platform', 'profile', 'unity_editor_version'}, set(stamp))
        self.assertEqual('are.arpg.build-identity.v1', stamp['schema'])
        for key in ('build_id', 'manifest_sha256', 'source_commit_sha'):
            self.assertEqual(summary[key], stamp[key])
        self.assertEqual(7, stamp['version_code'])
        self.assertEqual('apk', stamp['profile'])
        self.assertEqual(run.stdout, json.dumps(stamp, ensure_ascii=False, sort_keys=True,
                                                separators=(',', ':')) + '\n')
        self.assertNotIn('private-name', run.stdout)
        self.assertNotIn('private fixture bytes', run.stdout)

    def test_stamp_refuses_manifest_drift(self):
        manifest, _, _ = self.capture('inputs.json')
        self.write('Assets/source.cs', b'drift')
        run = self.invoke(manifest, command='stamp')
        self.assertNotEqual(0, run.returncode)
        self.assertIn('manifest does not match', run.stderr)
        self.assertEqual('', run.stdout)

    def test_stale_streaming_identity_is_refused_even_when_local_path_allowed(self):
        self.write('Assets/StreamingAssets/ARE/BuildIdentity.json', b'stale')
        target = self.root / 'bad.json'
        self.assert_rejected(self.invoke(target, '--allow-local', 'Assets/StreamingAssets'),
                             target, 'generated build stamp')

    def test_apk_readback_binds_actual_zip_bytes_to_exact_stamp_without_install_claim(self):
        manifest, _, _ = self.capture('inputs.json')
        raw, stamp = self.stamp(manifest)
        apk = self.apk_fixture('test.apk', raw)
        receipt = self.root / 'apk-receipt.json'
        run = self.apk_check(manifest, apk, receipt)
        self.assertEqual(0, run.returncode, run.stderr)
        got = json.loads(receipt.read_bytes())
        self.assertEqual(got, json.loads(run.stdout))
        self.assertEqual('are.arpg.apk-identity-receipt.v1', got['schema'])
        self.assertEqual(stamp, got['identity'])
        self.assertEqual(hashlib.sha256(apk.read_bytes()).hexdigest(), got['apk_sha256'])
        self.assertEqual(apk.stat().st_size, got['apk_size_bytes'])
        self.assertEqual(hashlib.sha256(raw).hexdigest(), got['stamp_sha256'])
        for key in ('signature_status', 'android_install_status', 'android_runtime_status',
                    'android_manifest_identity_status'):
            self.assertEqual('not-verified', got[key])

    def test_apk_missing_wrong_shadow_or_noncanonical_stamp_is_refused(self):
        manifest, _, _ = self.capture('inputs.json')
        raw, _ = self.stamp(manifest)
        for index, (payload, shadow, diagnostic) in enumerate((
                (None, None, 'missing identity stamp'),
                (raw.replace(b'"version_code":7', b'"version_code":8'), None, 'identity stamp does not match'),
                (raw + b'\n', None, 'identity stamp does not match'),
                (raw, raw, 'ambiguous identity stamp'))):
            with self.subTest(index=index):
                apk = self.apk_fixture(f'bad-{index}.apk', payload, shadow)
                receipt = self.root / f'bad-{index}.json'
                self.assert_rejected(self.apk_check(manifest, apk, receipt), receipt, diagnostic)

    def test_apk_receipt_does_not_overwrite_existing_or_source_artifact(self):
        manifest, _, _ = self.capture('inputs.json')
        raw, _ = self.stamp(manifest)
        apk = self.apk_fixture('test.apk', raw)
        original = apk.read_bytes()
        for target in (apk, manifest):
            run = self.apk_check(manifest, apk, target)
            self.assertNotEqual(0, run.returncode)
        self.assertEqual(original, apk.read_bytes())
        receipt = self.project / 'public.json'
        self.assert_rejected(self.apk_check(manifest, apk, receipt), receipt, 'private output')

    def test_apk_receipt_rejects_source_drift_and_corrupt_zip(self):
        manifest, _, _ = self.capture('inputs.json')
        raw, _ = self.stamp(manifest)
        apk = self.apk_fixture('test.apk', raw)
        receipt = self.root / 'receipt.json'
        baseline = (self.project / 'Assets/source.cs').read_bytes()
        self.write('Assets/source.cs', b'drift')
        self.assert_rejected(self.apk_check(manifest, apk, receipt), receipt, 'manifest does not match')
        self.write('Assets/source.cs', baseline)
        apk.write_bytes(b'not a ZIP')
        self.assert_rejected(self.apk_check(manifest, apk, receipt), receipt, 'APK')

    def test_apk_readback_rejects_real_same_size_archive_swap_between_inspection_and_stamp(self):
        # A controlled timing hook changes only the parent symlink while the
        # existing inspector reads a second real ZIP. Never fake the digest,
        # stamp, inode, or parser. The fixture is not a signed APK/runtime.
        manifest, _, _ = self.capture('inputs.json')
        raw, identity = self.stamp(manifest)
        left, right = self.root / 'left', self.root / 'right'
        left.mkdir()
        right.mkdir()
        self.apk_fixture('original.apk', raw).rename(left / 'artifact.apk')
        alternate = raw.replace(b'"version_code":7', b'"version_code":8')
        self.assertNotEqual(raw, alternate)
        self.apk_fixture('alternate.apk', alternate).rename(right / 'artifact.apk')
        a, b = left / 'artifact.apk', right / 'artifact.apk'
        self.assertEqual(a.stat().st_size, b.stat().st_size)
        self.assertNotEqual(hashlib.sha256(a.read_bytes()).digest(), hashlib.sha256(b.read_bytes()).digest())
        link = self.root / 'parent'
        link.symlink_to(left, target_is_directory=True)
        sys.path.insert(0, str(SCRIPT.parent))
        try:
            import build_identity
            import unity_contract
            inspect_real = unity_contract.inspect_apk

            def inspect_during_swap(path):
                link.unlink()
                link.symlink_to(right, target_is_directory=True)
                try:
                    result = inspect_real(path)
                    self.assertEqual(hashlib.sha256(b.read_bytes()).hexdigest(), result['sha256'])
                    return result
                finally:
                    link.unlink()
                    link.symlink_to(left, target_is_directory=True)

            with mock.patch.object(unity_contract, 'inspect_apk', side_effect=inspect_during_swap):
                with self.assertRaisesRegex(ValueError, 'APK digest.*identity readback'):
                    build_identity.apk_identity_receipt(link / 'artifact.apk', identity)
        finally:
            sys.path.remove(str(SCRIPT.parent))


if __name__ == "__main__":
    unittest.main()
