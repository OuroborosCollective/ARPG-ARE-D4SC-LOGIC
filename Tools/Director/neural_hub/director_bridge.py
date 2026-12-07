"""Sovott-only one-shot read bridge: the existing Director remains sole Unity owner.

This executable does not deploy a listener or grant Unity effects. The SSH caller
must already have broker authorization; root is used only for bounded Docker and
runuser calls. Every source, tool and output boundary fails closed.
"""
from __future__ import annotations
import argparse
import hashlib
import io
import json
import os
from pathlib import Path
import re
import secrets
import selectors
import signal
import stat
import subprocess
import tarfile
import time
import sys

REPOSITORY = "https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC"
SHA = re.compile(r"^[0-9a-f]{40}$")
SHA256 = re.compile(r"^[0-9a-f]{64}$")
DEPARTMENT = re.compile(r"^[a-z][a-z0-9_]{2,48}$")
ALLOWED_ACTION = "project_status"
CONFIG = Path("/var/lib/unityarpg/.local/share/unity-game-director/project.json")
DIRECTOR = Path("/var/lib/unityarpg/.local/share/unity-game-director/scripts/director.py")
MAX_ISSUE_BYTES = 65536
MAX_OUTPUT_BYTES = 262144
ALLOWED_IMAGE = re.compile(r"^sha256:[a-f0-9]{64}$")
IMAGE_SOURCE_FILES = ("docs/ARCHITECTURE.md", "Tools/Director/neural_catalog.json", *(
    "Tools/Director/neural_hub/" + name for name in (
        "advisory.mjs", "server.mjs", "start.mjs", "sources.mjs", "mcp_probe.mjs",
        "mcp_probe_catalog.mjs", "mcp_pagination.mjs", "package.json",
        "package-lock.json", "upstream_sources.json")))
_CANCEL_REQUESTED = False
_CANCELLATION_DEFERRED = False


def normalize_remote(value):
    if not isinstance(value, str):
        raise ValueError("INVALID_REMOTE")
    remote = value.strip()
    if remote.startswith("git@github.com:"):
        remote = "https://github.com/" + remote[len("git@github.com:"):]
    remote = remote.rstrip("/").removesuffix(".git").lower()
    if remote != REPOSITORY.lower():
        raise ValueError("UNTRUSTED_REPOSITORY")
    return remote


def validate_issues(obj):
    if not isinstance(obj, dict) or set(obj) != {"issues"} or not isinstance(obj["issues"], list):
        raise ValueError("INVALID_ISSUE_ROOT")
    if len(obj["issues"]) > 100:
        raise ValueError("TOO_MANY_ISSUES")
    seen = set()
    for row in obj["issues"]:
        if not isinstance(row, dict) or set(row) != {"number", "state", "title", "url"}:
            raise ValueError("INVALID_ISSUE")
        n = row["number"]
        if type(n) is not int or n < 1 or n > 10000000 or n in seen:
            raise ValueError("INVALID_ISSUE_NUMBER")
        seen.add(n)
        if row["state"] not in ("open", "closed") or not isinstance(row["title"], str) or not 1 <= len(row["title"]) <= 300:
            raise ValueError("INVALID_ISSUE_STATE")
        if row["url"] != REPOSITORY + "/issues/" + str(n):
            raise ValueError("ISSUE_ORIGIN_MISMATCH")
    return obj["issues"]


def assert_regular_issue_file(path):
    p = Path(path)
    st = p.lstat()
    if not stat.S_ISREG(st.st_mode) or stat.S_ISLNK(st.st_mode) or st.st_size > MAX_ISSUE_BYTES or st.st_size < 2:
        raise ValueError("INVALID_ISSUE_FILE")
    if st.st_mode & 0o022 or not st.st_mode & stat.S_IROTH:
        raise ValueError("ISSUE_FILE_PERMISSIONS")
    # Open without symlink following; verify same inode as lstat.
    fd = os.open(str(p), os.O_RDONLY | getattr(os, "O_NOFOLLOW", 0))
    try:
        fdstat = os.fstat(fd)
        if (fdstat.st_dev, fdstat.st_ino) != (st.st_dev, st.st_ino):
            raise ValueError("ISSUE_FILE_CHANGED")
        raw = os.read(fd, MAX_ISSUE_BYTES + 1)
    finally:
        os.close(fd)
    if len(raw) > MAX_ISSUE_BYTES:
        raise ValueError("ISSUE_FILE_TOO_LARGE")
    data = json.loads(raw.decode("utf-8", "strict"))
    validate_issues(data)
    return raw


def verify_workspace_readback(data, expected_sha, expected_root):
    if not SHA.fullmatch(expected_sha) or not isinstance(data, dict) or data.get("ok") is not True or data.get("action") != ALLOWED_ACTION:
        raise ValueError("DIRECTOR_NOT_VERIFIED")
    row = data.get("data")
    if not isinstance(row, dict) or row.get("source_commit_sha") != expected_sha:
        raise ValueError("STALE_WORKTREE")
    if row.get("unity_version") != "6000.6.8f1" or row.get("project_root") != str(expected_root):
        raise ValueError("DIRECTOR_IDENTITY_DRIFT")
    if row.get("tracked_changes") != [] or row.get("untracked_game_inputs") != []:
        raise ValueError("DIRTY_UNITY_PROJECT")
    return expected_sha


def expected_snapshot_id(source_sha, architecture_sha256, catalog_sha256):
    # Wire format shared with readSnapshot in advisory.mjs.
    identity = [source_sha, architecture_sha256, catalog_sha256, "6000.6.8f1"]
    return hashlib.sha256(json.dumps(identity, separators=(",", ":")).encode("ascii")).hexdigest()


def parse_probe_output(stdout, expected_sha, department, issue_digest, snapshot_id):
    if not SHA.fullmatch(expected_sha) or not DEPARTMENT.fullmatch(department) or not SHA256.fullmatch(issue_digest):
        raise ValueError("INVALID_EXPECTATION")
    if not isinstance(stdout, str) or len(stdout.encode("utf-8")) > MAX_OUTPUT_BYTES:
        raise ValueError("INVALID_PROBE_OUTPUT")
    lines = [s for s in stdout.splitlines() if s.startswith("{")]
    if len(lines) != 1:
        raise ValueError("AMBIGUOUS_PROBE")
    data = json.loads(lines[0])
    required = {"schema": "ashen.director.mcp-probe.v1", "status": "ADVISORY_ONLY",
                "execution": "NONE", "sourceRevisionVerified": False,
                "runtimeVerified": False, "sourceRevisionClaim": expected_sha,
                "department": department, "issueDigest": issue_digest}
    if not isinstance(data, dict) or any(data.get(k) != v for k, v in required.items()):
        raise ValueError("PROBE_CONTRACT_MISMATCH")
    if not SHA256.fullmatch(snapshot_id) or data.get("snapshotId") != snapshot_id:
        raise ValueError("SNAPSHOT_DIGEST_MISMATCH")
    if data.get("advisorStatus") not in ("PROPOSE", "ABSTAIN"):
        raise ValueError("INVALID_PROBE_SNAPSHOT")
    if data.get("advisorStatus") == "ABSTAIN" and data.get("proposal") is not None:
        raise ValueError("UNSUPPORTED_PROPOSAL")
    return data


def checked(command, timeout=30, max_bytes=MAX_OUTPUT_BYTES, *, raw=False):
    """Drain both child streams under strict byte/time limits; kill the whole group on failure."""
    if not isinstance(max_bytes, int) or max_bytes < 1 or timeout <= 0:
        raise ValueError("INVALID_COMMAND_LIMITS")
    _raise_if_cancelled()
    deadline = time.monotonic() + timeout
    buffers = {}
    with subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                          start_new_session=True) as process:
        with selectors.DefaultSelector() as selector:
            try:
                _raise_if_cancelled()
                for stream in (process.stdout, process.stderr):
                    os.set_blocking(stream.fileno(), False)
                    buffers[stream] = bytearray()
                    selector.register(stream, selectors.EVENT_READ)
                while selector.get_map():
                    _raise_if_cancelled()
                    remaining = deadline - time.monotonic()
                    if remaining <= 0:
                        raise subprocess.TimeoutExpired(command, timeout)
                    for key, _ in selector.select(min(remaining, 0.2)):
                        stream = key.fileobj
                        buffer = buffers[stream]
                        try:
                            chunk = os.read(stream.fileno(), min(8192, max_bytes + 1 - len(buffer)))
                        except BlockingIOError:
                            continue
                        if not chunk:
                            selector.unregister(stream)
                            stream.close()
                            continue
                        buffer.extend(chunk)
                        if len(buffer) > max_bytes:
                            raise RuntimeError("OUTPUT_LIMIT:" + command[0])
                # EOF does not mean the child exited. Keep cancellation bounded
                # even if it closes both pipes and continues running.
                while True:
                    _raise_if_cancelled()
                    remaining = deadline - time.monotonic()
                    if remaining <= 0:
                        raise subprocess.TimeoutExpired(command, timeout)
                    try:
                        process.wait(timeout=min(remaining, 0.2))
                        break
                    except subprocess.TimeoutExpired:
                        continue
                _raise_if_cancelled()
                if process.returncode != 0:
                    raise RuntimeError("COMMAND_FAILED:" + command[0] + ":" + str(process.returncode))
                output = bytes(buffers[process.stdout])
                return output if raw else output.decode("utf-8", "strict").strip()
            except BaseException:
                # start_new_session isolates the Docker CLI and any inherited child pipes.
                try:
                    os.killpg(process.pid, signal.SIGKILL)
                except ProcessLookupError:
                    pass
                try:
                    process.wait(timeout=3)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()
                raise


def source_blob_digest(checkout, revision, filename):
    content = checked(["git", "-C", str(checkout), "cat-file", "blob", revision + ":" + filename], raw=True)
    return hashlib.sha256(content).hexdigest()


def handle_termination(signum, _frame):
    """Latch cancellation without interrupting entry into an owned-resource cleanup."""
    global _CANCEL_REQUESTED
    _CANCEL_REQUESTED = True


def _raise_if_cancelled():
    if _CANCEL_REQUESTED and not _CANCELLATION_DEFERRED:
        raise RuntimeError("BROKER_CANCELLED")


def cleanup_probe_container(name):
    """Verify Docker's actual container state, not merely its detached CLI lifetime."""
    # The signal handler never raises, including before this function's first
    # instruction. Only cleanup defers safe checkpoints; command limits remain.
    global _CANCELLATION_DEFERRED
    previous = _CANCELLATION_DEFERRED
    _CANCELLATION_DEFERRED = True
    try:
        lookup = ["docker", "ps", "-a", "--filter", "name=^/" + name + "$",
                  "--format", "{{.Names}}"]
        remaining = checked(lookup, timeout=8, max_bytes=4096).splitlines()
        if remaining:
            if remaining != [name]:
                raise RuntimeError("AMBIGUOUS_PROBE_CONTAINER")
            checked(["docker", "rm", "-f", name], timeout=10, max_bytes=4096)
        if checked(lookup, timeout=8, max_bytes=4096):
            raise RuntimeError("DOCKER_PROBE_CLEANUP_FAILED")
    finally:
        _CANCELLATION_DEFERRED = previous
    # Preserve any cleanup failure; cancellation is delivered only once the
    # absence readback succeeded, before the caller can continue bridge work.
    _raise_if_cancelled()


def inspect_git_checkout(path, expected_sha):
    if not SHA.fullmatch(expected_sha):
        raise ValueError("INVALID_SOURCE_SHA")
    path = Path(path).resolve(strict=True)
    actual = checked(["git", "-C", str(path), "rev-parse", "HEAD"])
    if actual != expected_sha or checked(["git", "-C", str(path), "status", "--porcelain"]) != "":
        raise ValueError("BRIDGE_SOURCE_DRIFT")
    normalize_remote(checked(["git", "-C", str(path), "remote", "get-url", "origin"]))
    return path


def verify_image_source(checkout, revision, image_id):
    """Compare image source bytes to Git blobs without executing image code.

    The broker's immutable image pin remains the approval boundary for the CI
    archive and dependency layers. OCI claims alone cannot establish that its
    executable application files correspond to the requested source revision.
    """
    if not SHA.fullmatch(revision) or not ALLOWED_IMAGE.fullmatch(image_id):
        raise ValueError("INVALID_IMAGE_OR_SOURCE_SHA")
    checkout = inspect_git_checkout(checkout, revision)
    deadline = time.monotonic() + 30

    def bounded(command, **kwargs):
        remaining = deadline - time.monotonic()
        if remaining <= 0:
            raise RuntimeError("IMAGE_SOURCE_CHECK_TIMEOUT")
        return checked(command, timeout=min(8, remaining), **kwargs)

    inspected = json.loads(bounded(["docker", "image", "inspect", image_id]))
    if (not isinstance(inspected, list) or len(inspected) != 1
            or not isinstance(inspected[0], dict) or inspected[0].get("Id") != image_id):
        raise ValueError("DOCKER_IMAGE_DRIFT")
    config = inspected[0].get("Config")
    labels = config.get("Labels") if isinstance(config, dict) else None
    if (not isinstance(labels, dict)
            or labels.get("org.opencontainers.image.revision") != revision
            or labels.get("org.opencontainers.image.source") != REPOSITORY):
        raise ValueError("IMAGE_SOURCE_IDENTITY_MISMATCH")
    if (config.get("User") != "node" or config.get("WorkingDir") != "/app/Tools/Director/neural_hub"
            or config.get("Entrypoint") != ["docker-entrypoint.sh"]
            or config.get("Cmd") != ["node", "start.mjs"] or config.get("Volumes")):
        raise ValueError("IMAGE_SOURCE_CONFIG_MISMATCH")
    name = "ashen-neural-inspect-" + secrets.token_hex(12)
    hashes = {}
    try:
        # A stopped container exposes the real root filesystem through Docker,
        # not a hash script supplied by the image being verified.
        bounded(["docker", "create", "--name", name, "--network", "none", "--read-only",
                 "--cap-drop", "ALL", "--security-opt", "no-new-privileges",
                 "--entrypoint", "/bin/true", image_id])
        for filename in IMAGE_SOURCE_FILES:
            expected = bounded(["git", "-C", str(checkout), "cat-file", "blob",
                                revision + ":" + filename], raw=True)
            archive_bytes = bounded(["docker", "cp", name + ":/app/" + filename, "-"],
                                    max_bytes=MAX_OUTPUT_BYTES + 10240, raw=True)
            try:
                with tarfile.open(fileobj=io.BytesIO(archive_bytes), mode="r:") as archive:
                    members = archive.getmembers()
                    if (len(members) != 1 or not members[0].isfile()
                            or members[0].name not in (Path(filename).name, "./" + Path(filename).name)
                            or not 0 <= members[0].size <= MAX_OUTPUT_BYTES):
                        raise ValueError("INVALID_IMAGE_SOURCE_ARCHIVE")
                    actual = archive.extractfile(members[0]).read(MAX_OUTPUT_BYTES + 1)
            except tarfile.TarError as exc:
                raise ValueError("INVALID_IMAGE_SOURCE_ARCHIVE") from exc
            if actual != expected:
                raise ValueError("IMAGE_SOURCE_BYTES_MISMATCH:" + filename)
            hashes[filename] = hashlib.sha256(actual).hexdigest()
    finally:
        cleanup_probe_container(name)
    return {"imageId": image_id, "sourceRevision": revision, "sourceFiles": hashes,
            "verification": "IMAGE_FILES_MATCH_GIT_BLOBS", "imageExecutedForVerification": False}


def main(argv=None):
    p = argparse.ArgumentParser(description="Sovott-delegated read-only Neural-to-Director preflight")
    p.add_argument("--source", required=True)
    p.add_argument("--source-sha", required=True)
    p.add_argument("--unity-sha", required=True)
    p.add_argument("--issues-file", required=True)
    p.add_argument("--image-id", required=True)
    p.add_argument("--department", required=True)
    a = p.parse_args(argv)
    _raise_if_cancelled()
    if os.geteuid() != 0:
        raise ValueError("BROKER_OWNER_REQUIRED")
    if not DEPARTMENT.fullmatch(a.department):
        raise ValueError("INVALID_DEPARTMENT")
    if not ALLOWED_IMAGE.fullmatch(a.image_id) or not SHA.fullmatch(a.unity_sha):
        raise ValueError("INVALID_IMAGE_OR_UNITY_SHA")
    path = inspect_git_checkout(a.source, a.source_sha)
    issue_bytes = assert_regular_issue_file(a.issues_file)
    digest = hashlib.sha256(issue_bytes).hexdigest()
    issue_path = Path(a.issues_file).resolve(strict=True)
    # Never derive the Unity worktree path or executable from the model.
    config = json.loads(CONFIG.read_text(encoding="utf-8"))
    root = config.get("project_root")
    if not isinstance(root, str) or not root.startswith("/var/lib/unityarpg/workspaces/"):
        raise ValueError("INVALID_DIRECTOR_ROOT")
    status = checked(["runuser", "-u", "unityarpg", "--", sys.executable, str(DIRECTOR),
                      "--config", str(CONFIG), ALLOWED_ACTION], timeout=25)
    verify_workspace_readback(json.loads(status), a.unity_sha, root)
    if checked(["runuser", "-u", "unityarpg", "--", "git", "-C", root, "rev-parse", "HEAD"]) != a.unity_sha:
        raise ValueError("GIT_IDENTITY_CHANGED")
    normalize_remote(checked(["runuser", "-u", "unityarpg", "--", "git", "-C", root,
                               "remote", "get-url", "origin"]))
    image_source = verify_image_source(path, a.source_sha, a.image_id)
    source_hashes = {
        "ASHEN_ARCHITECTURE_SHA256": source_blob_digest(path, a.source_sha, "docs/ARCHITECTURE.md"),
        "ASHEN_CATALOG_SHA256": source_blob_digest(path, a.source_sha, "Tools/Director/neural_catalog.json"),
        "ASHEN_SOURCES_SHA256": source_blob_digest(path, a.source_sha, "Tools/Director/neural_hub/upstream_sources.json"),
    }
    container_name = "ashen-neural-probe-" + secrets.token_hex(12)
    cmd = ["docker", "run", "--rm", "--name", container_name,
           "--network", "none", "--read-only",
           "--cap-drop", "ALL", "--security-opt", "no-new-privileges",
           "--memory", "256m", "--cpus", "1", "--pids-limit", "64",
           "-e", "NEURAL_HUB_LOCAL_ONLY=1",
           "-e", "ASHEN_REPOSITORY_SHA=" + a.source_sha,
           "-e", "ASHEN_ISSUES_FILE=/tmp/ashen-public-issues.json"]
    for key, value in sorted(source_hashes.items()):
        cmd.extend(["-e", key + "=" + value])
    cmd.extend(["-v", str(issue_path) + ":/tmp/ashen-public-issues.json:ro",
                a.image_id, "node", "mcp_probe.mjs", a.department])
    try:
        output = checked(cmd, timeout=45)
    finally:
        cleanup_probe_container(container_name)
    snapshot_id = expected_snapshot_id(a.source_sha, source_hashes["ASHEN_ARCHITECTURE_SHA256"],
                                       source_hashes["ASHEN_CATALOG_SHA256"])
    result = parse_probe_output(output, a.source_sha, a.department, digest, snapshot_id)
    # Independent second read after the tool call; no source or Unity mutation.
    reread = checked(["runuser", "-u", "unityarpg", "--", sys.executable, str(DIRECTOR),
                      "--config", str(CONFIG), ALLOWED_ACTION], timeout=25)
    verify_workspace_readback(json.loads(reread), a.unity_sha, root)
    if hashlib.sha256(assert_regular_issue_file(a.issues_file)).hexdigest() != digest:
        raise ValueError("ISSUES_CHANGED_DURING_RUN")
    result["unityWorktreeShaVerified"] = a.unity_sha
    result["unityRuntimeVerified"] = False
    result["owner"] = "unityarpg"
    result["imageSource"] = image_source
    response = json.dumps(result, ensure_ascii=False, sort_keys=True)
    # This checkpoint commits the prepared response for publication. A signal
    # during serialization must still reject it; output already begun cannot be recalled.
    _raise_if_cancelled()
    print(response)
    return 0


if __name__ == "__main__":
    try:
        signal.signal(signal.SIGTERM, handle_termination)
        sys.exit(main())
    except (ValueError, OSError, RuntimeError, subprocess.TimeoutExpired, json.JSONDecodeError) as exc:
        print(json.dumps({"ok": False, "status": "BLOCKED",
                          "reason": str(exc)[:160],
                          "execution": "NONE", "unityRuntimeVerified": False}))
        sys.exit(2)
