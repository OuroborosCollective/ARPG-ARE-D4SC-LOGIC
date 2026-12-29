"""Read-only host bridge contract tests. No fake Unity runtime is accepted."""
import json
import os
import tempfile
import hashlib
import subprocess
import unittest
import sys
import time
import signal
from pathlib import Path

from director_bridge import (
    validate_issues, normalize_remote, verify_workspace_readback, parse_probe_output,
    assert_regular_issue_file, checked, expected_snapshot_id, source_blob_digest,
)

SHA = "a" * 40
REPO = "https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC"


class BridgeContractTests(unittest.TestCase):
    def test_cancellation_on_cleanup_entry_removes_owned_containers_before_blocking(self):
        # A real signal at a deterministic Python call boundary. Git, Director
        # and Docker stay explicit command doubles; no runtime claim is made.
        for cleanup_number in (1, 2):
            script = """
import json, os, signal, sys
import director_bridge as bridge
from test_image_source import ExternalCommandDouble, bridge_fixture
commands = ExternalCommandDouble()
def external_commands(command, **kwargs):
    if command[:2] == ['docker', 'run']:
        commands.containers.add(command[command.index('--name') + 1])
    return commands(command, **kwargs)
signal.signal(signal.SIGTERM, bridge.handle_termination)
cleanup_calls = 0
def cancel_at_cleanup_entry(frame, event, arg):
    global cleanup_calls
    if event == 'call' and frame.f_code is bridge.cleanup_probe_container.__code__:
        cleanup_calls += 1
        if cleanup_calls == int(sys.argv[1]):
            sys.settrace(None)
            os.kill(os.getpid(), signal.SIGTERM)
    return cancel_at_cleanup_entry
reason = None
with bridge_fixture(external_commands) as (args, output):
    sys.settrace(cancel_at_cleanup_entry)
    try:
        bridge.main(args)
    except RuntimeError as exc:
        reason = str(exc)
    finally:
        sys.settrace(None)
assert reason == 'BROKER_CANCELLED', reason
assert not commands.containers, commands.containers
assert not output.getvalue(), output.getvalue()
assert commands.executions == int(sys.argv[1]) - 1, commands.executions
removals = [c for c in commands.calls if c[:3] == ['docker', 'rm', '-f']]
assert len(removals) == int(sys.argv[1]), removals
print(json.dumps({'cancelledAtCleanup': int(sys.argv[1]), 'remaining': [],
                  'advisoryPrinted': False, 'externalCommandsAreDoubles': True}))
"""
            with self.subTest(cleanup_number=cleanup_number):
                result = subprocess.run([sys.executable, "-B", "-c", script, str(cleanup_number)],
                                        cwd=Path(__file__).parent, capture_output=True,
                                        text=True, timeout=10)
                self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_cancellation_after_final_issue_readback_never_prints_advisory_success(self):
        # Full main control flow with explicit external doubles, and a real
        # signal after the last input readback but before response publication.
        script = """
import os, signal
from unittest.mock import patch
import director_bridge as bridge
from test_image_source import ExternalCommandDouble, bridge_fixture
original = bridge.assert_regular_issue_file
reads = 0
def cancel_after_final_readback(path):
    global reads
    result = original(path)
    reads += 1
    if reads == 2:
        os.kill(os.getpid(), signal.SIGTERM)
    return result
signal.signal(signal.SIGTERM, bridge.handle_termination)
reason = None
with bridge_fixture(ExternalCommandDouble()) as (args, output):
    with patch.object(bridge, 'assert_regular_issue_file', cancel_after_final_readback):
        try:
            bridge.main(args)
        except RuntimeError as exc:
            reason = str(exc)
assert reads == 2, reads
assert reason == 'BROKER_CANCELLED', reason
assert not output.getvalue(), output.getvalue()
"""
        result = subprocess.run([sys.executable, "-B", "-c", script],
                                cwd=Path(__file__).parent, capture_output=True,
                                text=True, timeout=10)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_cancellation_during_final_serialization_never_prints_advisory_success(self):
        # A real signal while preparing the final response, before publication.
        # External Git/Director/Docker calls remain the explicit repo doubles.
        script = """
import os, signal
from unittest.mock import patch
import director_bridge as bridge
from test_image_source import ExternalCommandDouble, bridge_fixture
original = bridge.json.dumps
def cancel_during_response_serialization(value, *args, **kwargs):
    encoded = original(value, *args, **kwargs)
    if isinstance(value, dict) and value.get('owner') == 'unityarpg' and 'imageSource' in value:
        os.kill(os.getpid(), signal.SIGTERM)
    return encoded
signal.signal(signal.SIGTERM, bridge.handle_termination)
reason = None
with bridge_fixture(ExternalCommandDouble()) as (args, output):
    with patch.object(bridge.json, 'dumps', cancel_during_response_serialization):
        try:
            bridge.main(args)
        except RuntimeError as exc:
            reason = str(exc)
assert reason == 'BROKER_CANCELLED', reason
assert not output.getvalue(), output.getvalue()
"""
        result = subprocess.run([sys.executable, "-B", "-c", script],
                                cwd=Path(__file__).parent, capture_output=True,
                                text=True, timeout=10)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_cancellation_reaps_a_child_that_has_closed_both_output_streams(self):
        # Real process and pipes: the readiness marker is written only after
        # the child closes stdout/stderr. Docker and Unity are not involved.
        with tempfile.TemporaryDirectory() as root:
            ready = Path(root) / "closed-stream-child.pid"
            child = ("import os,pathlib,time;os.close(1);os.close(2);"
                     "p=pathlib.Path(%r);t=p.with_name(p.name+'.tmp');t.write_text(str(os.getpid()));os.replace(t,p);time.sleep(30)") % str(ready)
            script = ("import signal,sys,director_bridge as bridge\n"
                      "signal.signal(signal.SIGTERM,bridge.handle_termination)\n"
                      "bridge.checked([sys.executable,'-c',%r],timeout=20)\n") % child
            process = subprocess.Popen([sys.executable, "-B", "-c", script],
                                       cwd=Path(__file__).parent,
                                       stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            pid = None
            try:
                deadline = time.monotonic() + 5
                while not ready.exists() and process.poll() is None and time.monotonic() < deadline:
                    time.sleep(0.01)
                self.assertTrue(ready.exists(), "child must close both pipes before cancellation")
                pid = int(ready.read_text())
                started = time.monotonic()
                process.send_signal(signal.SIGTERM)
                _, stderr = process.communicate(timeout=5)
                self.assertLess(time.monotonic() - started, 2.5)
                self.assertIn(b"BROKER_CANCELLED", stderr)
                with self.assertRaises(ProcessLookupError):
                    os.kill(pid, 0)
            finally:
                if process.poll() is None:
                    process.kill()
                process.communicate(timeout=5)
                if pid is not None:
                    try:
                        os.killpg(pid, signal.SIGKILL)
                    except ProcessLookupError:
                        pass

    def test_pending_cancellation_does_not_hide_cleanup_command_failure_or_limits(self):
        # Docker is substituted explicitly with a real, excessive-output child.
        # Cleanup must still enforce its byte bound and preserve that failure.
        script = """
import os, signal, sys
import director_bridge as bridge
original = bridge.checked
calls = []
def excessive_output_docker_double(command, **kwargs):
    calls.append(command)
    assert command[:2] == ['docker', 'ps'], command
    assert kwargs == {'timeout': 8, 'max_bytes': 4096}, kwargs
    return original([sys.executable, '-c',
        "import sys,time;sys.stdout.write('X'*8192);sys.stdout.flush();time.sleep(30)"], **kwargs)
bridge.checked = excessive_output_docker_double
signal.signal(signal.SIGTERM, bridge.handle_termination)
os.kill(os.getpid(), signal.SIGTERM)
try:
    bridge.cleanup_probe_container('test-only-container')
except RuntimeError as exc:
    assert str(exc).startswith('OUTPUT_LIMIT:'), str(exc)
else:
    raise AssertionError('cleanup must preserve the bounded command failure')
assert len(calls) == 1, calls
try:
    original([sys.executable, '-c', "raise AssertionError('must not launch')"])
except RuntimeError as exc:
    assert str(exc) == 'BROKER_CANCELLED', str(exc)
else:
    raise AssertionError('cleanup must restore cancellation checks without clearing the request')
"""
        result = subprocess.run([sys.executable, "-B", "-c", script],
                                cwd=Path(__file__).parent, capture_output=True,
                                text=True, timeout=5)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_cancellation_during_cleanup_is_delivered_after_removal_and_readback(self):
        # Docker is an explicit test double; the signal is sent to a real Python
        # process while cleanup is in progress, with no Docker operation claimed.
        with tempfile.TemporaryDirectory() as root:
            ready, removed, verified, continued = [Path(root) / name for name in
                                                   ("ready", "removed", "verified", "continued")]
            script = ("import signal,time,pathlib,director_bridge as bridge\n"
                      "signal.signal(signal.SIGTERM,bridge.handle_termination)\n"
                      "present=True\n"
                      "def external_docker(command,**kwargs):\n"
                      "    global present\n"
                      "    if command[:2]==['docker','ps']:\n"
                      "        if present:\n"
                      "            pathlib.Path(%r).write_text('ready')\n"
                      "            time.sleep(0.3)\n"
                      "            return 'test-only-container'\n"
                      "        pathlib.Path(%r).write_text('verified')\n"
                      "        return ''\n"
                      "    if command[:3]==['docker','rm','-f']:\n"
                      "        present=False\n"
                      "        pathlib.Path(%r).write_text('removed')\n"
                      "        return 'test-only-container'\n"
                      "    raise AssertionError(command)\n"
                      "bridge.checked=external_docker\n"
                      "bridge.cleanup_probe_container('test-only-container')\n"
                      "pathlib.Path(%r).write_text('continued')\n") % (
                          str(ready), str(verified), str(removed), str(continued))
            with subprocess.Popen([sys.executable, "-c", script], cwd=Path(__file__).parent,
                                  stdout=subprocess.PIPE, stderr=subprocess.PIPE) as process:
                try:
                    deadline = time.monotonic() + 5
                    while not ready.exists() and process.poll() is None and time.monotonic() < deadline:
                        time.sleep(0.01)
                    self.assertTrue(ready.exists(), "cleanup must have started")
                    process.send_signal(signal.SIGTERM)
                    _, stderr = process.communicate(timeout=5)
                    self.assertTrue(removed.exists(), "cancellation interrupted Docker removal")
                    self.assertTrue(verified.exists(), "cancellation interrupted cleanup readback")
                    self.assertFalse(continued.exists(), "cancellation was lost after cleanup")
                    self.assertIn(b"BROKER_CANCELLED", stderr)
                finally:
                    if process.poll() is None:
                        process.kill()
                    process.communicate(timeout=5)

    def test_broker_cancellation_reaps_the_child_and_runs_the_bridge_finally(self):
        # A real signal and child process test; the marker stands only for this
        # fixture's finally block, never for a Docker or Unity readback.
        with tempfile.TemporaryDirectory() as root:
            child_pid = Path(root) / "child.pid"
            finalized = Path(root) / "finalized"
            child = "import os,time,pathlib;p=pathlib.Path(%r);t=p.with_name(p.name+'.tmp');t.write_text(str(os.getpid()));os.replace(t,p);time.sleep(30)" % str(child_pid)
            script = ("import signal,sys,pathlib,director_bridge as bridge\n"
                      "if hasattr(bridge,'handle_termination'):\n"
                      "    signal.signal(signal.SIGTERM,bridge.handle_termination)\n"
                      "try:\n"
                      "    bridge.checked([sys.executable,'-c',%r],timeout=20)\n"
                      "finally:\n"
                      "    pathlib.Path(%r).write_text('finalized')\n") % (child, str(finalized))
            process = subprocess.Popen([sys.executable, "-c", script],
                                       cwd=Path(__file__).parent,
                                       stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            pid = None
            try:
                deadline = time.monotonic() + 5
                while not child_pid.exists() and process.poll() is None and time.monotonic() < deadline:
                    time.sleep(0.01)
                self.assertTrue(child_pid.exists(), "real child must have started")
                pid = int(child_pid.read_text())
                process.send_signal(signal.SIGTERM)
                _, stderr = process.communicate(timeout=5)
                self.assertTrue(finalized.exists(), "broker cancellation skipped the finally block")
                self.assertIn(b"BROKER_CANCELLED", stderr)
                with self.assertRaises(ProcessLookupError):
                    os.kill(pid, 0)
            finally:
                if process.poll() is None:
                    process.kill()
                process.communicate(timeout=5)
                if pid is not None:
                    try:
                        os.killpg(pid, signal.SIGKILL)
                    except ProcessLookupError:
                        pass

    def test_output_limit_terminates_streaming_child_without_waiting_for_exit(self):
        for stream in ("stdout", "stderr"):
            script = ("import sys,time;sys." + stream +
                      ".write('X'*8192);sys." + stream + ".flush();time.sleep(1.5)")
            started = time.monotonic()
            with self.subTest(stream=stream), self.assertRaisesRegex(RuntimeError, "OUTPUT_LIMIT"):
                checked([sys.executable, "-c", script], timeout=3, max_bytes=64)
            self.assertLess(time.monotonic() - started, 1.4)

    def test_only_exact_canonical_remote_is_allowed(self):
        self.assertEqual(REPO.lower(), normalize_remote(REPO + ".git"))
        self.assertEqual(REPO.lower(), normalize_remote(
            "git@github.com:OuroborosCollective/ARPG-ARE-D4SC-LOGIC.git"))
        for invalid in ["https://example.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC",
                        "https://github.com/OuroborosCollective/Other",
                        "https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC.evil.com",
                        "", "file:///etc/passwd"]:
            with self.subTest(invalid=invalid), self.assertRaises(ValueError):
                normalize_remote(invalid)

    def test_issue_record_is_bounded_and_exactly_one_source_namespace(self):
        issues = [{"number": 62, "state": "open", "title": "Asset-Eingang",
                   "url": REPO + "/issues/62"}]
        self.assertEqual(issues, validate_issues({"issues": issues}))
        self.assertEqual([], validate_issues({"issues": []}))
        for invalid in [
            {"issues": [dict(issues[0], state="draft")]},
            {"issues": [dict(issues[0], url=REPO + "/issues/63")]},
            {"issues": issues + issues},
            {"issues": [dict(issues[0], command="rm -rf /")]},
            {"issues": issues, "authorization": "granted"},
            {"issues": [dict(issues[0], title="x" * 301)]},
            {"issues": [{"number": True, "state": "open", "title": "foo",
                         "url": REPO + "/issues/1"}]},
        ]:
            with self.subTest(invalid=invalid), self.assertRaises(ValueError):
                validate_issues(invalid)

    def test_revision_readback_fails_on_stale_dirty_or_missing_inputs(self):
        clean = {"ok": True, "action": "project_status",
                 "data": {"source_commit_sha": SHA, "unity_version": "6000.7.1f1",
                          "tracked_changes": [], "untracked_game_inputs": [],
                          "project_root": "/var/lib/unityarpg/workspaces/ashen"}}
        self.assertEqual(SHA, verify_workspace_readback(
            clean, SHA, "/var/lib/unityarpg/workspaces/ashen"))
        for data in [
            {"source_commit_sha": "b" * 40},
            {"tracked_changes": ["Assets/A.cs"]},
            {"untracked_game_inputs": ["Assets/PrivateArt/Custom.prefab"]},
            {"unity_version": "2022.3.62f1"},
            {"project_root": "/var/lib/unityarpg/workspaces/other"},
        ]:
            row = json.loads(json.dumps(clean))
            row["data"].update(data)
            with self.subTest(data=data), self.assertRaises(ValueError):
                verify_workspace_readback(
                    row, SHA, "/var/lib/unityarpg/workspaces/ashen")
        with self.assertRaises(ValueError):
            verify_workspace_readback(
                {"ok": False, "data": clean["data"]}, SHA,
                "/var/lib/unityarpg/workspaces/ashen")

    def test_snapshot_input_bytes_remain_bound_to_commit_after_workspace_edits(self):
        with tempfile.TemporaryDirectory() as root:
            def git(*args):
                return subprocess.check_output(["git", "-C", root, *args])
            git("init", "-q")
            path = Path(root) / "catalog.json"
            original = b'{"catalog":1}\r\n'
            path.write_bytes(original)
            git("add", path.name)
            git("-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "-qm", "catalog")
            revision = git("rev-parse", "HEAD").decode().strip()
            path.write_bytes(b'{"catalog":2}\n')
            self.assertEqual(hashlib.sha256(original).hexdigest(), source_blob_digest(root, revision, path.name))

    def test_snapshot_digest_matches_hub_wire_format(self):
        self.assertEqual(expected_snapshot_id(SHA, "b" * 64, "c" * 64),
                         "66158f59f3c9fdbc590238fcd162bdc811ff95f781df31e7ef620f0ab1bba982")
        self.assertNotEqual(expected_snapshot_id(SHA, "b" * 64, "c" * 64),
                            "014723c4489116ff6fd9945c1fff026f71c8b922dd730394da2d19c4db969927")

    def test_untrusted_probe_output_does_not_grant_effects_or_source_truth(self):
        good = {"schema": "ashen.director.mcp-probe.v1",
                "status": "ADVISORY_ONLY", "execution": "NONE",
                "sourceRevisionVerified": False, "runtimeVerified": False,
                "snapshotId": "b" * 64, "sourceRevisionClaim": SHA,
                "department": "world_design", "advisorStatus": "ABSTAIN",
                "issueDigest": "c" * 64}
        stdout = "tools/list 200\n" + json.dumps(good) + "\n"
        self.assertEqual(good, parse_probe_output(
            stdout, SHA, "world_design", "c" * 64, good["snapshotId"]))
        for bad in [
            dict(good, runtimeVerified=True),
            dict(good, sourceRevisionVerified=True),
            dict(good, execution="WRITE"),
            dict(good, status="DEPLOYED"),
            dict(good, department="shaders"),
            dict(good, snapshotId="e" * 64),
            dict(good, sourceRevisionClaim="d" * 40),
            dict(good, issueDigest="d" * 64),
        ]:
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                parse_probe_output(json.dumps(bad), SHA, "world_design", "c" * 64, good["snapshotId"])

    def test_issue_file_requires_regular_non_symlink_bounded_no_secrets(self):
        with tempfile.TemporaryDirectory() as d:
            p = Path(d) / "issues.json"
            p.write_text('{"issues":[]}', encoding="utf-8")
            os.chmod(p, 0o644)
            self.assertEqual(b'{"issues":[]}', assert_regular_issue_file(p))
            os.chmod(p, 0o600)
            with self.assertRaises(ValueError):
                assert_regular_issue_file(p)
            os.chmod(p, 0o644)
            link = Path(d) / "link.json"
            link.symlink_to(p)
            with self.assertRaises(ValueError):
                assert_regular_issue_file(link)


if __name__ == "__main__":
    unittest.main()
