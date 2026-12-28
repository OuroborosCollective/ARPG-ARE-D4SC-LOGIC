#!/usr/bin/env python3
"""Read one finished Unity 6 batch build's private unity.log and build.exit.

This is a prerequisite for release-cache comparison, not an artifact, source,
signature, cache-parity or upload verdict. Keep each attempt in a new directory.
No raw log data or paths are written to the public result.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import sys


def identity(info):
    return (info.st_dev, info.st_ino, info.st_mode, info.st_size,
            info.st_mtime_ns, info.st_ctime_ns)


def _read_run(directory, unity_version):
    if not re.fullmatch(r"6000\.[0-9]+\.[0-9]+[a-z][0-9]+", unity_version):
        raise ValueError("invalid Unity 6 editor version")
    log, status = directory / "unity.log", directory / "build.exit"
    before = [p.lstat() for p in (directory, log, status)]
    if not stat.S_ISDIR(before[0].st_mode) or any(
            not stat.S_ISREG(s.st_mode) for s in before[1:]):
        raise ValueError("a run directory and regular files are required")
    if before[2].st_size > 3 or before[1].st_size == 0:
        raise ValueError("empty log or malformed exit status")
    flags = os.O_RDONLY | getattr(os, "O_NOFOLLOW", 0) | getattr(os, "O_BINARY", 0)
    with os.fdopen(os.open(status, flags), "rb") as wrapper, os.fdopen(os.open(log, flags), "rb") as stream:
        snapshot = [identity(s) for s in before]

        def check_files():
            if (identity(os.fstat(stream.fileno())) != snapshot[1] or
                    identity(os.fstat(wrapper.fileno())) != snapshot[2] or
                    [identity(p.lstat()) for p in (directory, log, status)] != snapshot):
                raise ValueError("run evidence changed during readback")

        check_files()
        exit_text = wrapper.read(4)
        if exit_text not in (b"0", b"0\n", b"0\r\n"):
            raise ValueError("wrapper did not record a clean exit")
        digest = hashlib.sha256()
        stage = 0
        limit = 4 * 1024 * 1024
        while raw := stream.readline(limit + 1):
            if len(raw) > limit:
                raise ValueError("oversized Unity log line")
            digest.update(raw)
            line = raw.removesuffix(b"\n").removesuffix(b"\r")
            if line.startswith(b"Unity Editor version:"):
                version = re.fullmatch(rb"Unity Editor version:[ \t]+([0-9a-z.]+) \([0-9a-f]+\)", line)
                if stage != 0 or not version or version[1] != unity_version.encode("ascii"):
                    raise ValueError("unexpected editor or multiple sessions")
                stage = 1
            elif line.startswith(b"Build Finished"):
                if stage != 1 or line != b"Build Finished, Result: Success.":
                    raise ValueError("unsuccessful or repeated Unity build result")
                stage = 2
            elif line.startswith(b"Exiting batchmode"):
                if stage != 2 or line != b"Exiting batchmode successfully now!":
                    raise ValueError("unexpected Unity shutdown")
                stage = 3
            if (b"No space left on device" in line or b"Aborting batchmode" in line or
                    b"BuildFailedException" in line):
                raise ValueError("Unity recorded a build failure")
        check_files()
        if stage != 3 or before[2].st_mtime_ns < before[1].st_mtime_ns:
            raise ValueError("missing final build evidence or premature exit receipt")
        return {"schema": "are.arpg.unity-batch-readback.v1", "unity": unity_version,
                "log_sha256": digest.hexdigest(), "exit_sha256": hashlib.sha256(exit_text).hexdigest(),
                "wrapper_exit": 0, "unity_result": "Success", "batch_exit": "clean"}


def verify_run(directory, unity_version):
    """Report only the observed run and avoid disclosing private paths or log lines."""
    try:
        return _read_run(directory, unity_version)
    except OSError:
        raise ValueError("Cannot read the requested Unity run") from None
    except ValueError as exc:
        raise ValueError(f"Unity run refused: {exc}") from None


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run", required=True, type=Path)
    parser.add_argument("--unity-version", required=True)
    args = parser.parse_args(argv)
    try:
        evidence = verify_run(args.run, args.unity_version)
    except ValueError as exc:
        print(exc, file=sys.stderr)
        return 1
    print(json.dumps(evidence, sort_keys=True))
    return 0


if __name__ == "__main__":
    sys.exit(main())
