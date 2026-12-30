"""Validate the separate, exact licensed Unity #881 reader EditMode receipt."""
from pathlib import Path
import argparse
import json
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

if __package__:
    from .validate_unity_build_editmode import (
        VERSION, git, read_regular, sha256, source_snapshot, write_json_new,
    )
    from .validate_unity_playmode import _artifact_files, validate
else:
    from validate_unity_build_editmode import (
        VERSION, git, read_regular, sha256, source_snapshot, write_json_new,
    )
    from validate_unity_playmode import _artifact_files, validate

PREFIX = "AreArpg.EditMode.Tests.EditorBuildStamp881Tests."
EXPECTED = {
    PREFIX + 'Issue881ResourceMirrorPreservesCanonicalPublicId("apk","ac1-7eabded027c45c92")',
    PREFIX + 'Issue881ResourceMirrorPreservesCanonicalPublicId("aab","ac1-f37fb491da9c24e1")',
    PREFIX + 'Issue881ResourceMirrorPreservesCanonicalPublicId("windows","ac1-58bf3b920b7ab75f")',
    PREFIX + "Issue881ACommitWithTrailingLineBreaksIsNotASourceIdentity",
    PREFIX + "Issue881AnEnvironmentSourceCannotClaimAReceipt",
    PREFIX + "Issue881ReceiptBindsEveryFieldAndRejectsAPrefixCollision",
    PREFIX + "Issue881LocalSourceFallbackDoesNotPromoteMalformedIds",
}
EXTRA_INPUTS = (
    "Assets/Tests/EditMode/EditorBuildStamp881Tests.cs",
    "Assets/Tests/EditMode/EditorBuildStamp881Tests.cs.meta",
    "Assets/Scripts/Runtime/ReleaseDiagnostics.cs",
    "scripts/ci/build_identity.py",
    ".github/workflows/unity-identity-reader.yml",
    "scripts/ci/validate_unity_identity_reader.py",
    "Tests/Preflight/test_unity_identity_reader.py",
)


def snapshot(repo, source_sha, head_sha, run_id, attempt):
    row = source_snapshot(repo, source_sha, head_sha, run_id, attempt)
    row["schema"] = "ashen-crypt.public-identity-reader.source.v1"
    for rel in EXTRA_INPUTS:
        committed, working = git(repo, "show", f"HEAD:{rel}"), read_regular(repo / rel)
        if committed != working:
            raise ValueError(f"tracked identity source changed: {rel}")
        row["inputSha256"][rel] = sha256(working)
    return row


def verify_cases(root, outcome):
    summary = validate(root, outcome, mode="editmode")
    xml, log = _artifact_files(root, mode="editmode")
    xml_bytes, log_bytes = read_regular(xml), read_regular(log)
    if (summary["total"] != len(EXPECTED) or summary["passed"] != 7 or
            summary["failed"] or summary["inconclusive"] or summary["skipped"]):
        raise ValueError(f"expected exactly 7/7 reader passes and zero skips: {summary}")
    names = {}
    for case in ET.fromstring(xml_bytes).iter("test-case"):
        name = case.get("fullname")
        if not name or name in names or case.get("result") != "Passed":
            raise ValueError(f"invalid or duplicate reader case: {name!r}")
        names[name] = "Passed"
    if set(names) != EXPECTED:
        raise ValueError(f"identity reader cases differ: missing={sorted(EXPECTED - names.keys())}, unexpected={sorted(names.keys() - EXPECTED)}")
    if not re.search(r"(?m)^[ \t]*(?:Unity Editor version:|Initialize engine version:|Unity version:)\s*"
                     + re.escape(VERSION) + r"(?:\s|$)", log_bytes.decode("utf-8-sig")):
        raise ValueError("native editor version marker missing")
    return {"summary": summary, "caseResults": dict(sorted(names.items())), "actionOutcome": outcome,
            "result": {"path": xml.relative_to(root).as_posix(), "sha256": sha256(xml_bytes)},
            "editorLog": {"path": log.relative_to(root).as_posix(), "sha256": sha256(log_bytes)}}


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("phase", choices=("capture", "validate"))
    p.add_argument("--repo", type=Path, default=Path("."))
    p.add_argument("--source", type=Path, required=True)
    p.add_argument("--expected-sha", required=True)
    p.add_argument("--head-sha", required=True)
    p.add_argument("--run-id", required=True)
    p.add_argument("--run-attempt", required=True)
    p.add_argument("--artifact-dir", type=Path, required=True)
    p.add_argument("--receipt", type=Path)
    p.add_argument("--action-outcome", choices=("success", "failure"))
    a = p.parse_args(argv)
    try:
        row = snapshot(a.repo.resolve(), a.expected_sha, a.head_sha, a.run_id, a.run_attempt)
        if a.phase == "capture":
            if a.artifact_dir.exists() or a.artifact_dir.is_symlink():
                raise ValueError("reader artifact path must not exist before native run")
            write_json_new(a.source, row)
        else:
            if not a.receipt or not a.action_outcome:
                raise ValueError("validate requires receipt and actual action outcome")
            if json.loads(read_regular(a.source)) != row:
                raise ValueError("reader source or actual run/attempt identity changed")
            receipt = verify_cases(a.artifact_dir, a.action_outcome)
            write_json_new(a.receipt, {"schema":"ashen-crypt.public-identity-reader.receipt.v1",
                                       "status":"passed","source":row, **receipt})
            print("Native identity reader gate: 7/7 exact cases passed.")
        return 0
    except (OSError, ValueError, ET.ParseError, subprocess.SubprocessError) as error:
        print(f"::error::{error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
