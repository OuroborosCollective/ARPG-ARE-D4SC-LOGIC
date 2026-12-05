"""Image/source admission regressions with explicit external Git/Docker test doubles.

These do not claim a container run. CI also calls the production verifier against
the actual image before executing its real offline MCP canaries.
"""
import contextlib
import hashlib
import io
import json
from pathlib import Path
import tarfile
import tempfile
import unittest
from unittest.mock import patch

import director_bridge as bridge


SHA = "a" * 40
IMAGE = "sha256:" + "b" * 64
HUB = "Tools/Director/neural_hub/"
SOURCE_FILES = ("docs/ARCHITECTURE.md", "Tools/Director/neural_catalog.json", *(
    HUB + name for name in ("advisory.mjs", "server.mjs", "start.mjs", "sources.mjs",
                           "mcp_probe.mjs", "mcp_probe_catalog.mjs", "mcp_pagination.mjs",
                           "package.json", "package-lock.json", "upstream_sources.json")))


class ExternalCommandDouble:
    """Only the external command boundary is doubled; admission/main are real."""

    def __init__(self):
        self.files = {name: ("test-only bytes for " + name).encode() for name in SOURCE_FILES}
        self.image_files = dict(self.files)
        self.image = {"Id": IMAGE, "Config": {
            "User": "node", "WorkingDir": "/app/Tools/Director/neural_hub",
            "Entrypoint": ["docker-entrypoint.sh"], "Cmd": ["node", "start.mjs"],
            "Labels": {"org.opencontainers.image.revision": SHA,
                       "org.opencontainers.image.source": bridge.REPOSITORY}}}
        self.containers = set()
        self.executions = 0
        self.copied = []
        self.calls = []

    def __call__(self, command, **kwargs):
        self.calls.append(command)
        if command[0] == "git":
            if command[-2:] == ["rev-parse", "HEAD"]:
                return SHA
            if command[-2:] == ["status", "--porcelain"]:
                return ""
            if command[-3:] == ["remote", "get-url", "origin"]:
                return bridge.REPOSITORY
            if command[-3:-1] == ["cat-file", "blob"]:
                return self.files[command[-1].split(":", 1)[1]]
        if command[0] == "runuser":
            if command[-1] == "project_status":
                return json.dumps({"ok": True, "action": "project_status", "data": {
                    "source_commit_sha": SHA, "unity_version": "6000.6.8f1",
                    "project_root": "/var/lib/unityarpg/workspaces/test-only",
                    "tracked_changes": [], "untracked_game_inputs": []}})
            if command[-2:] == ["rev-parse", "HEAD"]:
                return SHA
            if command[-3:] == ["remote", "get-url", "origin"]:
                return bridge.REPOSITORY
        if command[:3] == ["docker", "image", "inspect"]:
            return IMAGE if command[-1] == "{{.Id}}" else json.dumps([self.image])
        if command[:2] == ["docker", "create"]:
            self.containers.add(command[command.index("--name") + 1])
            return "c" * 64
        if command[:2] == ["docker", "cp"]:
            self.assert_raw(kwargs)
            filename = command[2].split(":/app/", 1)[1]
            self.copied.append(filename)
            value = self.image_files[filename]
            data = io.BytesIO()
            with tarfile.open(fileobj=data, mode="w") as archive:
                member = tarfile.TarInfo(Path(filename).name)
                member.size = len(value)
                archive.addfile(member, io.BytesIO(value))
            return data.getvalue()
        if command[:2] == ["docker", "ps"]:
            name = command[command.index("--filter") + 1][7:-1]
            return name if name in self.containers else ""
        if command[:3] == ["docker", "rm", "-f"]:
            self.containers.discard(command[-1])
            return command[-1]
        if command[:2] == ["docker", "run"]:
            self.executions += 1
            snapshot = bridge.expected_snapshot_id(SHA,
                hashlib.sha256(self.files["docs/ARCHITECTURE.md"]).hexdigest(),
                hashlib.sha256(self.files["Tools/Director/neural_catalog.json"]).hexdigest())
            return json.dumps({"schema": "ashen.director.mcp-probe.v1",
                "status": "ADVISORY_ONLY", "execution": "NONE",
                "sourceRevisionVerified": False, "runtimeVerified": False,
                "sourceRevisionClaim": SHA, "department": "world_design",
                "issueDigest": hashlib.sha256(b'{"issues":[]}').hexdigest(),
                "snapshotId": snapshot, "advisorStatus": "ABSTAIN"})
        raise AssertionError("Unexpected external command: " + repr(command))

    @staticmethod
    def assert_raw(kwargs):
        if kwargs.get("raw") is not True:
            raise AssertionError("Image bytes must not pass through text decoding")


@contextlib.contextmanager
def bridge_fixture(commands):
    with tempfile.TemporaryDirectory() as directory:
        root = Path(directory)
        config = root / "project.json"
        config.write_text(json.dumps({"project_root": "/var/lib/unityarpg/workspaces/test-only"}))
        issues = root / "issues.json"
        issues.write_bytes(b'{"issues":[]}')
        issues.chmod(0o644)
        output = io.StringIO()
        with patch.object(bridge, "CONFIG", config), patch.object(bridge, "checked", commands), \
                patch.object(bridge.os, "geteuid", return_value=0), contextlib.redirect_stdout(output):
            yield ["--source", str(root), "--source-sha", SHA, "--unity-sha", SHA,
                   "--issues-file", str(issues), "--image-id", IMAGE,
                   "--department", "world_design"], output


class ImageSourceAdmissionTests(unittest.TestCase):
    def test_image_source_and_revision_must_match_before_any_code_runs(self):
        for field, value in [("org.opencontainers.image.revision", "d" * 40),
                             ("org.opencontainers.image.source", "https://example.invalid/other"),
                             ("org.opencontainers.image.revision", None)]:
            with self.subTest(field=field, value=value):
                commands = ExternalCommandDouble()
                commands.image["Config"]["Labels"][field] = value
                with bridge_fixture(commands) as (args, _), self.assertRaisesRegex(
                        ValueError, "IMAGE_SOURCE_IDENTITY_MISMATCH"):
                    bridge.main(args)
                self.assertEqual(0, commands.executions)
                self.assertEqual(set(), commands.containers)

    def test_correct_labels_and_metadata_do_not_hide_different_image_code(self):
        commands = ExternalCommandDouble()
        commands.image_files[HUB + "advisory.mjs"] += b"\n// stale or tampered executable bytes\n"
        with bridge_fixture(commands) as (args, _), self.assertRaisesRegex(
                ValueError, "IMAGE_SOURCE_BYTES_MISMATCH"):
            bridge.main(args)
        self.assertEqual(0, commands.executions)
        self.assertEqual(set(), commands.containers)

    def test_matching_source_bytes_are_read_without_starting_the_inspection_container(self):
        commands = ExternalCommandDouble()
        with bridge_fixture(commands) as (args, output):
            self.assertEqual(0, bridge.main(args))
        result = json.loads(output.getvalue())
        self.assertEqual(1, commands.executions)
        self.assertEqual(set(SOURCE_FILES), set(commands.copied))
        self.assertEqual(set(), commands.containers)
        self.assertFalse(any(command[:2] == ["docker", "start"] for command in commands.calls))
        self.assertEqual(SHA, result["imageSource"]["sourceRevision"])
        self.assertEqual(IMAGE, result["imageSource"]["imageId"])
        self.assertFalse(result["sourceRevisionVerified"])
        self.assertFalse(result["unityRuntimeVerified"])


if __name__ == "__main__":
    unittest.main()
