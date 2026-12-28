#!/usr/bin/env python3
"""Capture/recheck Unity source inputs and inspect a player identity stamp (#881).

Capture, verify and stamp hash actual checkout bytes under Assets, Packages
and ProjectSettings (including .meta), not Unity's later package cache or
effective build projection. Opt in to an exact local folder with --bind-package
NAME /absolute/directory. Only a matching direct dependency from both manifest
and lock can be bound. Its files appear under logical Packages/NAME paths.
Bound folders must not contain files or directories whose names begin with
a dot at any depth. Capture rejects these entries instead of skipping them.
Capture on a stable checkout before injecting
generated stamp/signing settings; recheck the same inputs to detect drift.
After the build and removal of generated stamps, the verification commands check the
artifact's exact stamp and ZIP digest against the verified source manifest.
None of these commands prove signature, installed identity, or runtime.
For a batch build, --unity-run also requires the selected run's unity.log and
build.exit to agree before and after archive verification. The operator pairs
that directory to the artifact. The log alone cannot prove its origin.
Run on a POSIX host with directory-relative file operations for both build targets.
Do not publish the private manifest or real-input diagnostics (paths may appear
on stderr); execute real private-input checks only with private logs.
"""
import argparse
from contextlib import ExitStack, contextmanager
from dataclasses import dataclass
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import secrets
import stat
import subprocess
import sys
import unicodedata
import zipfile


ROOTS = ("Assets", "Packages", "ProjectSettings")
APK_STAMP = "assets/ARE/BuildIdentity.json"
WINDOWS_STAMP = "ARE Ashen Crypt_Data/StreamingAssets/ARE/BuildIdentity.json"
BUNDLE_STAMPS = {module + "/" + APK_STAMP for module in
                 ("base", "UnityDataAssetPack", "UnityStreamingAssetPack")}
PLAYER_COMMANDS = ("verify-apk", "verify-aab", "verify-windows")
SECRET_SUFFIXES = {".keystore", ".jks", ".p12", ".pfx", ".pem", ".key"}
SCHEMA = "are.arpg.build-input-manifest.v1"


def canonical_bytes(value):
    return (json.dumps(value, ensure_ascii=False, sort_keys=True,
                       separators=(",", ":"), allow_nan=False) + "\n").encode("utf-8")


def path_key(path):
    return unicodedata.normalize("NFC", path).casefold()


def validate_relative(path):
    if not isinstance(path, str) or not path or "\\" in path or ":" in path:
        raise ValueError(f"noncanonical input path: {path!r}")
    if any(ord(c) < 32 or ord(c) == 127 for c in path):
        raise ValueError(f"noncanonical input path: {path!r}")
    value = PurePosixPath(path)
    if value.is_absolute() or value.as_posix() != path or ".." in value.parts:
        raise ValueError(f"noncanonical input path: {path!r}")
    if len(value.parts) < 2 or value.parts[0] not in ROOTS:
        raise ValueError(f"input must be under a Unity input root: {path!r}")
    return path


def reserved_identity_path(key):
    # The runtime requests Resources.Load<TextAsset>("ARE/BuildStamp").
    # Unity drops the file extension and merges logical keys across folders.
    # Treat a stale importer sidecar exactly like its reserved asset.
    asset = PurePosixPath(key.removesuffix(".meta"))
    parts = asset.parts
    if (parts[0] in ("assets", "packages") and parts[-3:-1] == ("resources", "are")
            and asset.stem == "buildstamp"):
        return True
    # The post-build inspector requires exactly one receipt name, including
    # when assets are split between install-time Android modules.
    return parts[:2] == ("assets", "streamingassets") and asset.name == "buildidentity.json"


def reject_secret(path):
    for part in PurePosixPath(path_key(path)).parts:
        if part == ".env" or part.startswith(".env.") or PurePosixPath(part).suffix in SECRET_SUFFIXES:
            raise ValueError(f"secret-like input not allowed: {path}")


def git(project, *args):
    return subprocess.check_output(
        ["git", "-C", str(project), *args], stderr=subprocess.PIPE)


def repository_identity(project, source_sha):
    if re.fullmatch(r"[a-f0-9]{40}", source_sha) is None:
        raise ValueError("source revision must be an exact 40-digit lowercase Git SHA")
    top = Path(git(project, "rev-parse", "--show-toplevel").decode("utf-8").rstrip("\r\n")).resolve()
    if project != top:
        raise ValueError("project must be the Git checkout root")
    head = git(project, "rev-parse", "HEAD").decode("ascii").strip()
    if head != source_sha:
        raise ValueError("source SHA does not match Git HEAD")
    if git(project, "ls-files", "-u", "-z", "--", *ROOTS):
        raise ValueError("unmerged Git input paths")
    tracked = set()
    for args in (("ls-tree", "-r", "--name-only", "-z", "HEAD", "--", *ROOTS),
                 ("ls-files", "--cached", "-z", "--", *ROOTS)):
        for path in git(project, *args).decode("utf-8").split("\0"):
            if path:
                tracked.add(validate_relative(path))
    return tracked


def metadata_identity(info):
    return (info.st_dev, info.st_ino, info.st_mode, info.st_size,
            info.st_mtime_ns, info.st_ctime_ns)


def package_bindings(project, requested, outputs):
    """Only operator-selected roots, never paths inferred from the source tree."""
    roots = {}
    for name, value in requested:
        folder = Path(value)
        if (not re.fullmatch(r"[a-z0-9][a-z0-9._-]*", name) or name in roots or
                not folder.is_absolute() or value != str(folder) or
                any(c in value for c in ("\\", "?", "#", "%", ":")) or
                any(ord(c) < 32 or ord(c) == 127 for c in value) or
                not folder.is_dir() or folder.resolve(strict=True) != folder):
            raise ValueError("invalid or duplicate local package binding")
        for other in (project, *roots.values()):
            if folder.is_relative_to(other) or other.is_relative_to(folder):
                raise ValueError("overlapping local package roots")
        for target in outputs:
            if target is not None and target.parent.resolve(strict=True).is_relative_to(folder):
                raise ValueError("receipt output inside a local package")
        roots[name] = folder
    return roots


def inventory(project, bindings=None):
    files = {}
    seen = {}
    folders = set()

    def walk(directory, prefix, external=False):
        if directory.is_symlink() or not directory.is_dir():
            raise ValueError(f"missing or symbolic link input root/directory: {directory.name}")
        with os.scandir(directory) as entries:
            for entry in entries:
                rel = validate_relative(prefix + "/" + entry.name)
                if external and entry.name.startswith("."):
                    raise ValueError("hidden local package input")
                reject_secret(rel)
                key = path_key(rel)
                if key in seen and seen[key] != rel:
                    raise ValueError(f"case-colliding input paths: {seen[key]} and {rel}")
                seen[key] = rel
                info = entry.stat(follow_symlinks=False)
                if stat.S_ISLNK(info.st_mode):
                    raise ValueError(f"symbolic link input: {rel}")
                if stat.S_ISDIR(info.st_mode):
                    # Only the actual injection destinations must be free of folders.
                    if key in ("assets/resources/are/buildstamp.txt",
                               "assets/streamingassets/are/buildidentity.json"):
                        raise ValueError(f"generated build stamp already present: {rel}")
                    folders.add(rel)
                    walk(Path(entry.path), rel, external)
                elif stat.S_ISREG(info.st_mode):
                    files[rel] = metadata_identity(info)
                else:
                    raise ValueError(f"nonregular input: {rel}")

    for root in ROOTS:
        walk(project / root, root)
    for name, folder in (bindings or {}).items():
        prefix = f"Packages/{name}"
        if folder.resolve(strict=True) != folder or path_key(prefix) in seen:
            raise ValueError("local package moved or shadowed by project content")
        walk(folder, prefix, external=True)
    # A folder's importer sidecar is an ordinary hashed input. Only exempt it
    # after seeing the corresponding real directory, regardless of scan order.
    for rel in files:
        if rel.endswith(".meta") and rel[:-5] in folders:
            continue
        if reserved_identity_path(path_key(rel)):
            raise ValueError(f"generated build stamp already present: {rel}")
    return files


def hash_file(path, expected, metadata=None):
    digest = hashlib.sha256()
    flags = os.O_RDONLY | getattr(os, "O_NOFOLLOW", 0) | getattr(os, "O_BINARY", 0)
    with os.fdopen(os.open(path, flags), "rb") as stream:
        if metadata_identity(os.fstat(stream.fileno())) != expected:
            raise ValueError(f"input changed during capture: {path.name}")
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
            if metadata is not None:
                metadata.extend(block)
        if metadata_identity(os.fstat(stream.fileno())) != expected:
            raise ValueError(f"input changed during capture: {path.name}")
    if metadata_identity(path.lstat()) != expected:
        raise ValueError(f"input changed during capture: {path.name}")
    return digest.hexdigest()


def unique_object(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError("duplicate key in package metadata")
        result[key] = value
    return result


UNITY_METADATA = ("Packages/manifest.json", "Packages/packages-lock.json",
                  "ProjectSettings/ProjectVersion.txt")


def check_bound_packages(metadata, bindings):
    manifest, lock = (json.loads(metadata[p].decode("utf-8-sig"), object_pairs_hook=unique_object)
                      for p in UNITY_METADATA[:2])
    if not all(isinstance(d, dict) and isinstance(d.get("dependencies"), dict) for d in (manifest, lock)):
        raise ValueError("invalid Unity package metadata")
    for name, folder in bindings.items():
        descriptor = metadata.get(f"Packages/{name}/package.json")
        entry = lock["dependencies"].get(name)
        uri = "file:" + str(folder)
        if (manifest["dependencies"].get(name) != uri or not isinstance(entry, dict) or
                entry.get("source") != "local" or type(entry.get("depth")) is not int or
                entry["depth"] != 0 or entry.get("version") != uri or not descriptor):
            raise ValueError("local package binding must match manifest, direct lock and package.json")
        data = json.loads(descriptor.decode("utf-8-sig"), object_pairs_hook=unique_object)
        if not isinstance(data, dict) or data.get("name") != name:
            raise ValueError("local package name mismatch")
        deps = data.get("dependencies", {})
        if (not isinstance(deps, dict) or deps != entry.get("dependencies", {}) or
                any(not isinstance(v, str) or v.lower().startswith("file:") for v in deps.values())):
            raise ValueError("local package dependencies differ or refer to another folder")


def check_package_metadata(metadata, unity_version, bindings=None):
    if any(path not in metadata for path in UNITY_METADATA):
        raise ValueError("missing Unity package or project version metadata")
    if bindings:
        check_bound_packages(metadata, bindings)
    version_lines = re.findall(r"^m_EditorVersion:\s*(\S+)\s*$",
                               metadata[UNITY_METADATA[2]].decode("utf-8-sig"), re.MULTILINE)
    if version_lines != [unity_version]:
        raise ValueError("Unity project version does not match requested editor version")
    for path in UNITY_METADATA[:2]:
        data = json.loads(metadata[path].decode("utf-8-sig"),
                          object_pairs_hook=unique_object)
        if not isinstance(data, dict) or not isinstance(data.get("dependencies"), dict):
            raise ValueError("invalid Unity package metadata")
        for name, value in data["dependencies"].items():
            if bindings and name in bindings:
                # The exact manifest and lock entries were checked together above.
                continue
            if isinstance(value, str) and value.lower().startswith("file:"):
                raise ValueError("local package dependency is outside the manifest contract")
            if not isinstance(value, dict):
                continue
            if value.get("source") == "embedded":
                # Unity's own lock file may use file:<name> for an embedded package.
                # Only the matching, inventoried Packages/<name> tree is permitted.
                embedded = f"Packages/{name}/package.json"
                if (not re.fullmatch(r"[a-z0-9][a-z0-9._-]*", name) or
                        value.get("version") != f"file:{name}" or embedded not in metadata):
                    raise ValueError("embedded package missing or outside the inventoried package root")
                package = json.loads(metadata[embedded].decode("utf-8-sig"),
                                     object_pairs_hook=unique_object)
                if not isinstance(package, dict) or package.get("name") != name:
                    raise ValueError("embedded package name does not match the inventoried package")
            elif value.get("source") == "local" or str(value.get("version", "")).lower().startswith("file:"):
                raise ValueError("local package dependency is outside the manifest contract")


def snapshot(project, source_sha, package, version_code, platform, profile, unity_version, allow_local,
             bindings=None):
    project = project.resolve(strict=True)
    if not re.fullmatch(r"[A-Za-z][A-Za-z0-9_]*(?:\.[A-Za-z][A-Za-z0-9_]*)+", package):
        raise ValueError("invalid package identifier")
    if not 1 <= version_code <= 2100000000:
        raise ValueError("invalid version code")
    if not re.fullmatch(r"[a-z0-9][a-z0-9-]{0,62}", profile):
        raise ValueError("invalid build profile")
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+[a-z][0-9]+", unity_version):
        raise ValueError("invalid Unity editor version")
    local = {validate_relative(path) for path in allow_local}
    for path in local:
        reject_secret(path)
    tracked = repository_identity(project, source_sha)
    files = inventory(project, bindings)
    external = {}
    if bindings:
        for path in files:
            parts = path.split("/", 2)
            if parts[0] == "Packages" and parts[1] in bindings:
                external[path] = bindings[parts[1]] / parts[2]
    # External bytes may never substitute for a missing Git input.
    physical = files.keys() - external.keys()
    missing = tracked - physical
    if missing:
        raise ValueError(f"missing tracked input: {min(missing)}")
    for path in local:
        if path not in physical and not any(p.startswith(path + "/") for p in physical):
            raise ValueError(f"permitted local input path missing: {path}")
    for path in physical:
        if path not in tracked and not any(path == p or path.startswith(p + "/") for p in local):
            raise ValueError(f"unpermitted local input: {path}")
    # Decode the exact bytes that supplied each manifest digest, including embedded packages.
    metadata = {}
    rows = []
    for path in sorted(files):
        if path in UNITY_METADATA or re.fullmatch(r"Packages/[^/]+/package\.json", path):
            metadata[path] = bytearray()
        digest = hash_file(external.get(path, project / path), files[path], metadata.get(path))
        origin = "tracked" if path in tracked else "local"
        rows.append({"path": path, "origin": "local-package" if path in external else origin,
                     "size_bytes": files[path][3], "sha256": digest})
    check_package_metadata(metadata, unity_version, bindings)
    if inventory(project, bindings) != files or repository_identity(project, source_sha) != tracked:
        raise ValueError("Unity inputs or Git index changed during capture")
    return {"schema": "are.arpg.build-input-manifest.v2" if bindings else SCHEMA,
            "scope": "unity-project-source-roots-and-local-packages" if bindings else "unity-project-source-roots",
            "source_commit_sha": source_sha, "package": package,
            "version_code": version_code, "platform": platform, "profile": profile,
            "unity_editor_version": unity_version, "input_roots": list(ROOTS),
            "files": rows}


def validate_receipt_path(target, project):
    for root in ROOTS:
        if target.is_relative_to(project / root):
            raise ValueError("manifest output outside Unity input roots required")
    if target.is_relative_to(project):
        # The only in-checkout destination is a genuinely Git-ignored Builds path.
        # This reduces accidental publication of private input names and hashes.
        if not target.is_relative_to(project / "Builds"):
            raise ValueError("private output outside the checkout or in ignored Builds required")
        try:
            git(project, "check-ignore", "--quiet", "--", target.relative_to(project).as_posix())
        except subprocess.CalledProcessError as error:
            raise ValueError("private output outside the checkout or in ignored Builds required") from error


@dataclass(frozen=True)
class ReceiptPath:
    directory: int
    requested: Path
    parent: Path
    project: Path

    def validate(self):
        # A long capture can outlive a folder rotation. Check the original name
        # and the canonical directory against the open handle at each commit.
        if (self.requested.parent.resolve(strict=True) != self.parent or
                not os.path.samestat(self.parent.lstat(), os.fstat(self.directory))):
            raise ValueError("private receipt directory changed during validation")
        validate_receipt_path(self.parent / self.requested.name, self.project)


@contextmanager
def receipt_path(path, project):
    parent = path.parent.resolve(strict=True)
    if path.name in ("", ".", ".."):
        raise ValueError("private receipt file name required")
    if os.name != "posix" or not {os.open, os.stat, os.link, os.unlink} <= os.supports_dir_fd:
        raise ValueError("private receipt handling requires directory-relative file operations")
    # Searching by name does not require listing the ancestors on Linux.
    access = getattr(os, "O_PATH", getattr(os, "O_SEARCH", os.O_RDONLY))
    flags = access | os.O_DIRECTORY | os.O_NOFOLLOW
    directory = os.open(parent.anchor, flags)
    try:
        for part in parent.parts[1:]:
            child = os.open(part, flags, dir_fd=directory)
            os.close(directory)
            directory = child
        target = ReceiptPath(directory, path, parent, project)
        target.validate()
        yield target
    finally:
        os.close(directory)


def receipt_exists(target):
    try:
        os.stat(target.requested.name, dir_fd=target.directory, follow_symlinks=False)
        return True
    except FileNotFoundError:
        return False


def receipt_matches(target, payload):
    target.validate()
    try:
        fd = os.open(target.requested.name, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK,
                     dir_fd=target.directory)
    except FileNotFoundError:
        return False
    with os.fdopen(fd, "rb") as stream:
        matched = stat.S_ISREG(os.fstat(fd).st_mode) and stream.read(len(payload) + 1) == payload
    target.validate()
    return matched


def create_private_receipt(target, payload):
    target.validate()
    directory, name = target.directory, target.requested.name
    temporary = ".build-receipt-" + secrets.token_hex(16)
    fd = os.open(temporary, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600, dir_fd=directory)
    try:
        with os.fdopen(fd, "wb") as stream:
            stream.write(payload)
            stream.flush()
            os.fsync(stream.fileno())
            created = os.fstat(stream.fileno())
        target.validate()
        try:
            os.link(temporary, name, src_dir_fd=directory, dst_dir_fd=directory, follow_symlinks=False)
        except FileExistsError as error:
            raise ValueError("manifest already exists; choose a fresh path") from error
        try:
            target.validate()
            if not os.path.samestat(created, os.stat(name, dir_fd=directory, follow_symlinks=False)):
                raise ValueError("private receipt changed during publication")
        except (OSError, ValueError, RuntimeError):
            # Roll back only our own link through the same held directory.
            if os.path.samestat(created, os.stat(name, dir_fd=directory, follow_symlinks=False)):
                os.unlink(name, dir_fd=directory)
            raise
    finally:
        os.unlink(temporary, dir_fd=directory)


def public_identity(data, digest):
    # Never embed the private manifest, input paths, signatures, or an artifact's
    # self-referential digest. Use the same exact bytes for injection/readback.
    return {"schema": "are.arpg.build-identity.v1", "build_id": "ac1-" + digest[:16],
            "manifest_sha256": digest, **{key: data[key] for key in (
                "source_commit_sha", "package", "version_code", "platform", "profile",
                "unity_editor_version")}}


def apk_identity_receipt(path, identity):
    """Preserve the original APK API and receipt schema."""
    return player_identity_receipt(path, identity, "verify-apk")


def _stamp_member(archive, kind, expected):
    names = {}
    matches = []
    for entry in archive.infolist():
        name = entry.filename
        if kind != "APK":
            # Never resolve an ambiguous name depending on the extraction platform.
            parts = name.removesuffix("/").split("/")
            if ("\\" in name or ":" in name or any(ord(c) < 32 for c in name)
                    or any(part in ("", ".", "..") or part.endswith((" ", ".")) for part in parts)
                    or stat.S_ISLNK(entry.external_attr >> 16)):
                raise ValueError(f"{kind} ambiguous archive member")
            folded = tuple(path_key(part) for part in parts)
            if folded in names:
                raise ValueError(f"{kind} ambiguous archive member")
            names[folded] = entry.is_dir()
        if path_key(name.rsplit("/", 1)[-1]) == "buildidentity.json":
            matches.append(entry)
    # Sorting by components puts a directory immediately before its first
    # child regardless of ZIP order. Explicit directory entries are valid.
    ordered = sorted(names)
    for parent, child in zip(ordered, ordered[1:]):
        if not names[parent] and child[:len(parent)] == parent:
            raise ValueError(f"{kind} ambiguous archive member")
    if len(matches) > 1:
        raise ValueError(f"{kind} ambiguous identity stamp")
    paths = {"APK": {APK_STAMP}, "AAB": BUNDLE_STAMPS, "Windows": {WINDOWS_STAMP}}
    if not matches or matches[0].filename not in paths[kind]:
        raise ValueError(f"{kind} missing identity stamp at expected path")
    entry = matches[0]
    if kind == "AAB":
        module = entry.filename.split("/", 1)[0]
        manifest = module + "/manifest/AndroidManifest.xml"
        if manifest not in archive.NameToInfo or archive.getinfo(manifest).file_size == 0:
            raise ValueError("AAB missing or empty asset pack manifest")
    if entry.file_size != len(expected) or archive.read(entry) != expected:
        raise ValueError(f"{kind} identity stamp does not match verified source manifest")
    return entry.filename


def player_identity_receipt(path, identity, command):
    """Bind the whole verified archive to the public bytes from the current input manifest.

    ZIP integrity and the embedded identity cannot prove a signature, effective
    build projection, install, package metadata or runtime.
    """
    from unity_contract import inspect_apk, inspect_player_archive

    if command not in PLAYER_COMMANDS:
        raise ValueError("unsupported player verification command")
    kind, platform, extension = {
        "verify-apk": ("APK", "Android", ".apk"),
        "verify-aab": ("AAB", "Android", ".aab"),
        "verify-windows": ("Windows", "Windows", ".zip"),
    }[command]
    if identity["platform"] != platform.lower() or path.suffix.lower() != extension:
        raise ValueError(f"{kind} readback requires {platform} identity and a {extension} file")
    initial = path.lstat()
    if not stat.S_ISREG(initial.st_mode):
        raise ValueError(f"{kind} input must be a non-symlink regular file")
    original = metadata_identity(initial)
    checked = inspect_apk(path) if kind == "APK" else inspect_player_archive(path, kind)
    expected = canonical_bytes(identity)
    flags = os.O_RDONLY | getattr(os, "O_NOFOLLOW", 0) | getattr(os, "O_BINARY", 0)
    with os.fdopen(os.open(path, flags), "rb") as stream:
        if metadata_identity(os.fstat(stream.fileno())) != original:
            raise ValueError(f"{kind} changed during identity readback")
        with zipfile.ZipFile(stream) as archive:
            stamp = _stamp_member(archive, kind, expected)
        # The structural inspector opened the path separately. Bind its digest
        # to the very descriptor from which the stamp was read, even if a
        # parent symlink was retargeted to a same-size archive and restored.
        stream.seek(0)
        observed = hashlib.sha256()
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            observed.update(block)
        if observed.hexdigest() != checked["sha256"]:
            raise ValueError(f"{kind} digest changed during identity readback")
        if metadata_identity(os.fstat(stream.fileno())) != original:
            raise ValueError(f"{kind} changed during identity readback")
    if metadata_identity(path.lstat()) != original or checked["size_bytes"] != initial.st_size:
        raise ValueError(f"{kind} changed during identity readback")
    if kind != "APK":
        return {"schema": f"are.arpg.{kind.lower()}-identity-receipt.v1", "identity": identity,
                "stamp_path": stamp, "stamp_sha256": hashlib.sha256(expected).hexdigest(),
                "artifact_sha256": checked["sha256"], "artifact_size_bytes": checked["size_bytes"],
                "signature_status": "not-verified", "package_metadata_status": "not-verified",
                "install_status": "not-verified", "runtime_status": "not-verified"}
    return {"schema": "are.arpg.apk-identity-receipt.v1", "identity": identity,
            "stamp_path": APK_STAMP, "stamp_sha256": hashlib.sha256(expected).hexdigest(),
            "apk_sha256": checked["sha256"], "apk_size_bytes": checked["size_bytes"],
            "signature_status": "not-verified", "android_manifest_identity_status": "not-verified",
            "android_install_status": "not-verified", "android_runtime_status": "not-verified"}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("command", choices=("capture", "verify", "stamp") + PLAYER_COMMANDS)
    parser.add_argument("--project", type=Path, required=True)
    parser.add_argument("--source-sha", required=True)
    parser.add_argument("--package", required=True)
    parser.add_argument("--version-code", type=int, required=True)
    parser.add_argument("--platform", choices=("android", "windows"), required=True)
    parser.add_argument("--profile", required=True)
    parser.add_argument("--unity-version", required=True)
    parser.add_argument("--allow-local", action="append", default=[])
    parser.add_argument("--bind-package", action="append", nargs=2, default=[], metavar=("NAME", "DIR"),
                        help="Bind a direct file: dependency to this exact private absolute folder. "
                             "Bound folders reject dot-prefixed files and directories at any depth.")
    parser.add_argument("--manifest", type=Path, required=True,
                        help="Private receipt outside the Unity input roots; capture never overwrites.")
    parser.add_argument("--artifact", type=Path, help="APK, Play bundle or Windows player ZIP to inspect.")
    parser.add_argument("--artifact-receipt", type=Path,
                        help="New private player receipt for artifact verification.")
    parser.add_argument("--unity-run", type=Path,
                        help="Also check this private batch directory's unity.log and build.exit.")
    args = parser.parse_args(argv)
    try:
        if args.unity_run is not None and args.command not in PLAYER_COMMANDS:
            raise ValueError("--unity-run requires player verification")
        with ExitStack() as receipts:
            project = args.project.resolve(strict=True)
            bindings = package_bindings(project, args.bind_package, (args.manifest, args.artifact_receipt))
            target = receipts.enter_context(receipt_path(args.manifest, project))
            if args.command in PLAYER_COMMANDS:
                if args.artifact is None or args.artifact_receipt is None:
                    raise ValueError(f"{args.command} requires --artifact and --artifact-receipt")
                output = receipts.enter_context(receipt_path(args.artifact_receipt, project))
                if receipt_exists(output):
                    raise ValueError("artifact receipt already exists; choose a fresh path")
            elif args.artifact is not None or args.artifact_receipt is not None:
                raise ValueError("artifact arguments require verify-apk, verify-aab or verify-windows")
            if args.command == "capture" and receipt_exists(target):
                raise ValueError("manifest already exists; choose a fresh path")
            data = snapshot(project, args.source_sha, args.package, args.version_code,
                            args.platform, args.profile, args.unity_version, args.allow_local, bindings)
            payload = canonical_bytes(data)
            digest = hashlib.sha256(payload).hexdigest()
            if args.command == "capture":
                create_private_receipt(target, payload)
            elif not receipt_matches(target, payload):
                raise ValueError("manifest does not match current source inputs and profile")
            if args.command == "stamp":
                sys.stdout.buffer.write(canonical_bytes(public_identity(data, digest)))
                return 0
            if args.command in PLAYER_COMMANDS:
                if args.unity_run is not None:
                    from release_readback import verify_run
                    batch = verify_run(args.unity_run, args.unity_version)
                result = player_identity_receipt(args.artifact, public_identity(data, digest), args.command)
                if args.unity_run is not None:
                    if batch != verify_run(args.unity_run, args.unity_version):
                        raise ValueError("Unity batch changed during archive verification")
                    result["unity_batch"] = {**batch, "artifact_association": "operator-supplied"}
                receipt = canonical_bytes(result)
                target.validate()
                create_private_receipt(output, receipt)
                sys.stdout.buffer.write(receipt)
                return 0
    except (OSError, ValueError, RuntimeError, zipfile.BadZipFile, subprocess.CalledProcessError) as error:
        print(f"Build input identity refused: {error}", file=sys.stderr)
        return 1
    # Deliberately no local paths, private bytes, keys or manifest rows on stdout.
    print(json.dumps({"build_id": "ac1-" + digest[:16], "manifest_sha256": digest,
                      "source_commit_sha": args.source_sha, "file_count": len(data["files"])},
                     sort_keys=True))
    return 0


if __name__ == "__main__":
    sys.exit(main())
