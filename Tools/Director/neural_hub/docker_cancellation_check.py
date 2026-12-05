"""Real Docker component checks; no authorized Director or Unity runtime claim.

The cleanup-entry cases pause the original Python function with a test-only
trace hook. Docker commands, signals, child processes and removal are real.
Run explicitly in the image CI job; missing Docker/resource support is a failure.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import secrets
import signal
import subprocess
import sys
import tempfile
import time
import traceback

import director_bridge as bridge


REPOSITORY = Path(__file__).resolve().parents[3]
OWNER_LABEL = "ashen.cancellation-check"
PHASES = ("active-probe", "cleanup-call", "cleanup-first-line")


def command(args, *, timeout=10):
    return subprocess.run(args, check=True, capture_output=True, text=True, timeout=timeout).stdout.strip()


def container_names(name):
    return command(["docker", "ps", "-a", "--filter", "name=^/" + name + "$",
                    "--format", "{{.Names}}"]).splitlines()


def container_readback(name):
    found = container_names(name)
    if not found:
        return None
    if found != [name]:
        raise RuntimeError("AMBIGUOUS_TEST_CONTAINER")
    row, = json.loads(command(["docker", "inspect", "--type", "container", name]))
    if row["Name"] != "/" + name:
        raise RuntimeError("TEST_CONTAINER_IDENTITY_CHANGED")
    return row


def process_identity(pid):
    try:
        # starttime disambiguates a PID reused after the actual child is reaped.
        stat = Path("/proc", str(pid), "stat").read_text()
    except FileNotFoundError:
        return None
    return {"pid": pid, "starttime": stat.rsplit(") ", 1)[1].split()[19]}


def child_identities(pid):
    return [identity for child in Path("/proc", str(pid), "task", str(pid), "children").read_text().split()
            if (identity := process_identity(int(child))) is not None]


def same_process(identity):
    return process_identity(identity["pid"]) == identity


def docker_run(name, image_id, *, detached=False):
    args = ["docker", "run", "--rm", "--name", name,
            "--label", OWNER_LABEL + "=" + name,
            "--network", "none", "--read-only", "--cap-drop", "ALL",
            "--security-opt", "no-new-privileges", "--memory", "256m",
            "--cpus", "1", "--pids-limit", "64"]
    if detached:
        args.append("--detach")
    # This idle Node process is a timing fixture, never an advisory or Unity run.
    return args + [image_id, "node", "-e", "setInterval(() => {}, 1000)"]


def worker(args):
    if (not re.fullmatch(r"ashen-neural-probe-ci-[0-9a-f]{24}", args.name)
            or not re.fullmatch(r"sha256:[0-9a-f]{64}", args.image_id)):
        raise ValueError("INVALID_TEST_CONTAINER_IDENTITY")
    if container_names(args.name):
        raise RuntimeError("TEST_CONTAINER_NAME_COLLISION")
    directory = Path(args.directory)
    signal.signal(signal.SIGTERM, bridge.handle_termination)
    fired = False

    def timing_hook(frame, event, _arg):
        nonlocal fired
        target = "call" if args.phase == "cleanup-call" else "line"
        if not fired and frame.f_code is bridge.cleanup_probe_container.__code__ and event == target:
            fired = True
            sys.settrace(None)
            marker = directory / "boundary.pending"
            marker.write_text(json.dumps({
                "function": "cleanup_probe_container", "event": event,
                "line": frame.f_lineno, "testOnlyTimingHook": True,
            }))
            marker.replace(directory / "boundary.json")
            deadline = time.monotonic() + 20
            while not (directory / "release").exists():
                if time.monotonic() >= deadline:
                    raise TimeoutError("TEST_SIGNAL_RENDEZVOUS_TIMEOUT")
                time.sleep(0.01)
        return timing_hook

    try:
        try:
            if args.phase == "active-probe":
                bridge.checked(docker_run(args.name, args.image_id), timeout=35)
            else:
                bridge.checked(docker_run(args.name, args.image_id, detached=True), timeout=20)
                sys.settrace(timing_hook)
        finally:
            bridge.cleanup_probe_container(args.name)
        (directory / "continued").write_text("unexpected continuation")
        raise AssertionError("CANCELLATION_WAS_NOT_DELIVERED")
    except RuntimeError as exc:
        if str(exc) != "BROKER_CANCELLED":
            raise
        print(json.dumps({"status": "BLOCKED", "reason": str(exc), "phase": args.phase}))
        return 2
    finally:
        sys.settrace(None)


def inspect_isolation(row, name, image_id):
    host = row["HostConfig"]
    checks = {
        "ownedName": row["Name"] == "/" + name,
        "ownedLabel": row["Config"].get("Labels", {}).get(OWNER_LABEL) == name,
        "requestedImage": row["Config"]["Image"] == image_id,
        "actualImage": row["Image"] == image_id,
        "running": row["State"]["Running"] is True,
        "nonRootUser": row["Config"]["User"] == "node",
        "networkNone": host["NetworkMode"] == "none",
        "readOnly": host["ReadonlyRootfs"] is True,
        "allCapabilitiesDropped": "ALL" in host["CapDrop"],
        "noNewPrivileges": any(value in {"no-new-privileges", "no-new-privileges=true",
                                         "no-new-privileges:true"} for value in host["SecurityOpt"]),
        "memory256MiB": host["Memory"] == 256 * 1024 * 1024,
        "oneCpu": host["NanoCpus"] == 1_000_000_000,
        "pids64": host["PidsLimit"] == 64,
        "autoRemove": host["AutoRemove"] is True,
        "notPrivileged": host["Privileged"] is False,
        "noPublishedPorts": host["PortBindings"] in (None, {}),
        "noMounts": row["Mounts"] == [],
    }
    if not all(checks.values()):
        raise AssertionError("CONTAINER_ISOLATION_MISMATCH:" + json.dumps(checks, sort_keys=True))
    return {"containerId": row["Id"], "observedImageId": row["Image"],
            "containerPid": row["State"]["Pid"], "checks": checks}


def run_case(phase, image_id):
    name = "ashen-neural-probe-ci-" + secrets.token_hex(12)
    result = {"phase": phase, "containerName": name, "status": "FAIL",
              "componentOnly": True, "fallbackCleanupRequired": False}
    process = None
    original_children = []
    with tempfile.TemporaryDirectory(prefix="ashen-cancel-") as temporary:
        directory = Path(temporary)
        try:
            if container_names(name):
                raise RuntimeError("TEST_CONTAINER_NAME_COLLISION")
            process = subprocess.Popen([
                sys.executable, "-B", str(Path(__file__).resolve()), "worker",
                "--phase", phase, "--name", name, "--image-id", image_id,
                "--directory", temporary,
            ], stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, start_new_session=True)
            deadline = time.monotonic() + 25
            while True:
                if process.poll() is not None:
                    stdout, stderr = process.communicate()
                    raise RuntimeError(f"WORKER_EXITED_BEFORE_SIGNAL:{process.returncode}:{stdout}:{stderr}")
                boundary_ready = phase == "active-probe" or (directory / "boundary.json").exists()
                row = container_readback(name) if boundary_ready else None
                if row is not None and row["State"]["Running"]:
                    break
                if time.monotonic() >= deadline:
                    raise TimeoutError("TEST_CONTAINER_OR_BOUNDARY_TIMEOUT")
                time.sleep(0.05)
            result["isolationReadbackAtSignal"] = inspect_isolation(row, name, image_id)
            if phase != "active-probe":
                result["boundary"] = json.loads((directory / "boundary.json").read_text())
            original_children = child_identities(process.pid)
            if phase == "active-probe" and len(original_children) != 1:
                raise AssertionError("EXPECTED_ONE_ACTIVE_DOCKER_CHILD")
            result["childrenAtSignal"] = original_children
            process.send_signal(signal.SIGTERM)
            (directory / "release").touch()
            stdout, stderr = process.communicate(timeout=35)
            result.update(returnCode=process.returncode, stdout=stdout.strip(), stderr=stderr.strip(),
                          remainingOwnedContainersBeforeFallback=container_names(name),
                          survivingOriginalChildren=[item for item in original_children if same_process(item)],
                          continued=(directory / "continued").exists())
            response = json.loads(stdout)
            if (process.returncode != 2 or response != {"status": "BLOCKED", "reason": "BROKER_CANCELLED", "phase": phase}
                    or stderr or result["remainingOwnedContainersBeforeFallback"]
                    or result["survivingOriginalChildren"] or result["continued"]):
                raise AssertionError("CANCELLATION_COMPONENT_CONTRACT_FAILED")
            result["status"] = "PASS"
        except Exception as exc:
            result["error"] = type(exc).__name__ + ":" + str(exc)
            traceback.print_exc()
        finally:
            (directory / "release").touch()
            if process is not None and process.poll() is None:
                original_children.extend(child_identities(process.pid))
                try:
                    os.killpg(process.pid, signal.SIGKILL)
                except ProcessLookupError:
                    pass
                process.communicate(timeout=5)
            for identity in original_children:
                if same_process(identity):
                    try:
                        os.killpg(identity["pid"], signal.SIGKILL)
                    except ProcessLookupError:
                        pass
            # Test fallback is separate from the observed bridge cleanup result.
            row = container_readback(name)
            if row is not None:
                if row["Config"].get("Labels", {}).get(OWNER_LABEL) != name:
                    raise RuntimeError("REFUSING_UNOWNED_TEST_CONTAINER_REMOVAL")
                result["fallbackCleanupRequired"] = True
                result["status"] = "FAIL"
                result.setdefault("error", "BRIDGE_LEFT_OWNED_CONTAINER_REQUIRING_TEST_CLEANUP")
                command(["docker", "rm", "-f", name], timeout=15)
            result["remainingOwnedContainersAfterTest"] = container_names(name)
            if result["remainingOwnedContainersAfterTest"]:
                raise RuntimeError("TEST_CONTAINER_CLEANUP_FAILED")
    return result


def check(args):
    image_id = Path(args.image_id_file).read_text().strip()
    if not re.fullmatch(r"sha256:[0-9a-f]{64}", image_id):
        raise ValueError("INVALID_IMAGE_ID")
    revision = command(["git", "-C", str(REPOSITORY), "rev-parse", "HEAD"])
    if not re.fullmatch(r"[0-9a-f]{40}", args.source_revision) or revision != args.source_revision:
        raise ValueError("TEST_SOURCE_REVISION_MISMATCH")
    if command(["git", "-C", str(REPOSITORY), "status", "--porcelain"]):
        raise ValueError("TEST_SOURCE_CHECKOUT_DIRTY")
    inspected, = json.loads(command(["docker", "image", "inspect", image_id]))
    if (inspected["Id"] != image_id or inspected["Config"]["Labels"].get("org.opencontainers.image.revision") != revision
            or inspected["Config"]["Labels"].get("org.opencontainers.image.source") != bridge.REPOSITORY):
        raise ValueError("TEST_IMAGE_SOURCE_IDENTITY_MISMATCH")
    report = {"schema": "ashen.director.docker-cancellation-component.v1",
              "sourceRepository": bridge.REPOSITORY, "sourceRevision": revision, "imageId": image_id,
              "sourceFiles": {"Tools/Director/neural_hub/" + path.name: hashlib.sha256(path.read_bytes()).hexdigest()
                              for path in (Path(bridge.__file__), Path(__file__))},
              "componentOnly": True, "fullBridgeVerified": False, "unityRuntimeVerified": False,
              "productionDeployed": False, "cases": [], "status": "FAIL"}
    try:
        for phase in PHASES:
            report["cases"].append(run_case(phase, image_id))
        if all(case["status"] == "PASS" for case in report["cases"]):
            report["status"] = "PASS"
    finally:
        Path(args.output).write_text(json.dumps(report, indent=2, sort_keys=True) + "\n")
        print(json.dumps(report, sort_keys=True))
    return 0 if report["status"] == "PASS" else 1


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_subparsers(dest="mode", required=True)
    checker = modes.add_parser("check")
    checker.add_argument("--image-id-file", required=True)
    checker.add_argument("--source-revision", required=True)
    checker.add_argument("--output", required=True)
    child = modes.add_parser("worker")
    child.add_argument("--phase", choices=PHASES, required=True)
    child.add_argument("--name", required=True)
    child.add_argument("--image-id", required=True)
    child.add_argument("--directory", required=True)
    args = parser.parse_args()
    return check(args) if args.mode == "check" else worker(args)


if __name__ == "__main__":
    sys.exit(main())
