#!/usr/bin/env python3
"""Seal the focused public Unity build EditMode receipt; no standalone test execution."""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import stat
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

# Retain the existing NUnit, suite/assertion, and Unity-exit validation.
if __package__:
    from .validate_unity_playmode import _artifact_files, validate
else:
    from validate_unity_playmode import _artifact_files, validate

VERSION = "6000.7.1f1"
NAMESPACE = "AreArpg.EditMode.Tests."
URP = NAMESPACE + "UrpBuildProjectionTests."
ANDROID = NAMESPACE + "AndroidPlayBundleTests."
URP_CASES = {
    URP + "RealPackageDefaultsAndDeclaredProjectionFieldsAreArchivedAndRestored",
    *{URP + f'UnexpectedProjectionFailsEvenAfterExactRestoration("{kind}")'
      for kind in ("authored-property", "foreign-runtime-reference", "invalid-prefilter-mode")},
    *{URP + f'NewPackagePrefilterFieldsRemainBoolean("{key}")'
      for key in ("m_PrefilterSSAOKeywords", "m_PrefilterExposure", "m_PrefilterVolumetricFog")},
    *{URP + f'AuthoredSsaoCannotChangeExceptForExactConstructorDefaultProjection("{kind}")'
      for kind in ("value", "partial", "downgrade", "nondefault-disabled")},
    *{URP + name for name in (
        "AnotherAuthoredVolumeComponentCannotUseTheSsaoProjectionException",
        "AChangedGeneratedVolumeDefaultIsNotAcceptedAsPackageOutput",
        "AProfileSelfReferenceCannotHideAnOrphanDefaultComponent",
        "APartialDefaultSetCannotPassASuccessfulOperation",
        "CorruptedBackupFailsAndRetainsItsJournalDespiteSuccessfulSourceRestoration",
        "OperationExceptionPropagatesAfterSourceRestoration")},
}
QUALITY_CASES = {
    *{ANDROID + f"SignedBundleQualityProjectionRestoresNativeSettingsOnSuccessAndFailure({a},{b})"
      for a in ("False", "True") for b in ("False", "True")},
    ANDROID + "UnfinishedAndroidQualityJournalRefusesAnotherProjectionBeforeTouchingSettings",
}
QUALITY_PERSISTENCE_EXPERIMENT = ANDROID + "HostedQualitySettingsScopedPersistencePreservesUnrelatedDirtyAsset"
QUALITY_PERSISTENCE_MARKER = "ARE_QUALITY_PERSISTENCE_EXPERIMENT result=passed qualityCallback=True sentinelExcluded=True originalBytesRestored=True"
PRIVATE_ART = ANDROID + "TheLauncherIconComesFromTheGamesOwnArtWhenItIsPresent"
PRIVATE_ART_REASON = "The launcher icon lives with the private art of the live workspace."
ANDROID_CASES = {
    *{ANDROID + name for name in (
        "TheBundleIsStampedWithItsSourceAndVersionCode",
        "Issue878AuthoringForestNeverBecomesAPlayableAndroidScene",
        "Issue878AndroidBuildRejectsStalePrivateAndMixedOutdoorProfiles",
        "GooglePlayBuildRefusesTheHistoricalCheckpointDeletionSymbol",
        "EveryLaterBundleCarriesAHigherVersionCode",
        "TheUploadKeyOnlyComesFromASigningFileOutsideTheProject",
        "APathIntoTheProjectIsRecognisedWhereTheFileSystemIgnoresCase",
        "AfterASignedBuildNoKeyPasswordStaysInTheGeneratedGradleFiles",
        "TheBundleSizeWarningOnlyAppearsAboveThreeGigabytes")},
    PRIVATE_ART,
}
STARTUP = NAMESPACE + "FehlerberichtTests."
STARTUP_CASES = {
    STARTUP + "OldErrorsRemainUnknownAndNewIdenticalErrorsAreNotFoldedAcrossBoots",
    STARTUP + "CurrentErrorWithoutBuildStampIsNotLabeledLegacy",
    STARTUP + "StartMarkersAreIncludedBeforeOldErrorsAndReportRemainsBounded",
    STARTUP + "StartupJournalKeepsPriorCrashMarkerAndMatchesOnlyThePidLifetime",
}
EXPECTED = URP_CASES | QUALITY_CASES | ANDROID_CASES | STARTUP_CASES | {QUALITY_PERSISTENCE_EXPERIMENT}
SOURCE_FILES = (
    "Assets/Editor/UrpBuildProjectionGuard.cs",
    "Assets/Editor/ArpgBuildTools.cs",
    "Assets/Tests/EditMode/UrpBuildProjectionTests.cs",
    "Assets/Tests/EditMode/AndroidPlayBundleTests.cs",
    "Assets/Scripts/Runtime/AndroidPlatformHints.cs",
    "Assets/Scripts/Runtime/ArenaRuntime.cs",
    "Assets/Scripts/Runtime/Fehlerbericht.cs",
    "Assets/Scripts/Runtime/FehlerberichtPresentation.cs",
    "Assets/Scripts/Runtime/OpenWorldExteriorPaths.cs",
    "Assets/Scripts/Runtime/StartupDiagnostics.cs",
    "Assets/Scripts/Runtime/StartupDiagnostics.cs.meta",
    "Assets/Scripts/Runtime/StartupJournal.cs",
    "Assets/Scripts/Runtime/StartupJournal.cs.meta",
    "Assets/Tests/EditMode/FehlerberichtTests.cs",
    "Assets/Settings/Rendering/AreUrpPipeline.asset",
    "Assets/Settings/Rendering/AreUrpGlobalSettings.asset",
    "Assets/Settings/Rendering/AreUrpDefaultVolumeProfile.asset",
    "ProjectSettings/QualitySettings.asset",
    "ProjectSettings/GraphicsSettings.asset",
    "ProjectSettings/ProjectVersion.txt",
    "Packages/manifest.json",
    "Packages/packages-lock.json",
    ".github/workflows/unity-build-editmode.yml",
    "scripts/ci/validate_unity_playmode.py",
    "scripts/ci/validate_unity_build_editmode.py",
    "Tests/Preflight/test_unity_build_editmode.py",
)


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def read_regular(path: Path) -> bytes:
    if not stat.S_ISREG(path.lstat().st_mode):
        raise ValueError(f"not a regular file: {path}")
    return path.read_bytes()


def git(repo: Path, *args: str) -> bytes:
    return subprocess.run(["git", "-C", str(repo), *args], check=True,
                          capture_output=True, timeout=30).stdout


def source_snapshot(repo: Path, expected_sha: str, head_sha: str, run_id: str,
                    run_attempt: str) -> dict:
    if not all(re.fullmatch(r"[0-9a-f]{40}", s) for s in (expected_sha, head_sha)):
        raise ValueError("source and PR head must be full commit SHAs")
    if not all(re.fullmatch(r"[1-9][0-9]*", s) for s in (run_id, run_attempt)):
        raise ValueError("missing GitHub run or attempt identity")
    actual_sha = git(repo, "rev-parse", "HEAD").decode("ascii").strip()
    if actual_sha != expected_sha:
        raise ValueError(f"checked-out revision mismatch: expected {expected_sha}, got {actual_sha}")
    # In pull_request workflows github.sha is the synthetic merge commit,
    # while the event head is the reviewed branch. Bind both identities.
    headers = git(repo, "cat-file", "-p", "HEAD").split(b"\n\n", 1)[0].splitlines()
    parents = [line.split()[1].decode("ascii") for line in headers if line.startswith(b"parent ")]
    if head_sha != actual_sha and (len(parents) != 2 or parents[1] != head_sha):
        raise ValueError("checked-out merge commit does not contain the event PR head as second parent")
    inputs = {}
    for rel in SOURCE_FILES:
        committed = git(repo, "show", f"HEAD:{rel}")
        working = read_regular(repo / rel)
        if committed != working:
            raise ValueError(f"tracked source changed: {rel}")
        inputs[rel] = sha256(working)
    version = (repo / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8")
    if f"m_EditorVersion: {VERSION}" not in version.splitlines():
        raise ValueError(f"project must pin Unity {VERSION}")
    return {
        "schema": "ashen-crypt.public-build-editmode.source.v1",
        "sourceRevision": actual_sha, "prHeadRevision": head_sha,
        "parents": parents,
        "tree": git(repo, "rev-parse", "HEAD^{tree}").decode("ascii").strip(),
        "runId": run_id, "runAttempt": run_attempt, "unityVersion": VERSION,
        "inputSha256": inputs,
    }


def validate_cases(root: Path, action_outcome: str) -> dict:
    summary = validate(root, action_outcome, mode="editmode")
    xml, log = _artifact_files(root, mode="editmode")
    xml_bytes, log_bytes = read_regular(xml), read_regular(log)
    if summary["total"] != len(EXPECTED) or len(EXPECTED) != 37:
        raise ValueError(f"expected exactly 37 focused Editor cases, got {summary['total']}")
    cases = {}
    for case in ET.fromstring(xml_bytes).iter("test-case"):
        name = case.get("fullname")
        if not name or name in cases:
            raise ValueError(f"missing or duplicate focused case identity: {name!r}")
        result = case.get("result")
        if result == "Skipped":
            reason = case.findtext("reason/message", default="")
            if name != PRIVATE_ART or reason != PRIVATE_ART_REASON:
                raise ValueError(f"unexpected skipped focused case: {name}")
        elif result != "Passed":
            raise ValueError(f"non-passing focused case: {name}")
        cases[name] = result
    if set(cases) != EXPECTED:
        raise ValueError(f"focused identities mismatch; missing={sorted(EXPECTED - cases.keys())}, "
                         f"unexpected={sorted(cases.keys() - EXPECTED)}")
    if summary["passed"] not in (36, 37):
        raise ValueError(f"expected 36 or 37 passing cases, got {summary['passed']}")
    # Confirm the native log reports the approved engine version, not just
    # a directory name or the version selected in the action input.
    if not re.search(r"(?m)^[ \t]*(?:Unity Editor version:|Initialize engine version:"
                     r"|Unity version:)\s*" + re.escape(VERSION) + r"(?:\s|$)", log_bytes.decode("utf-8-sig")):
        raise ValueError(f"native editor version marker missing for {VERSION}")
    if not re.search(r"(?m)^[ \t]*" + re.escape(QUALITY_PERSISTENCE_MARKER) + r"[ \t]*\r?$",
                     log_bytes.decode("utf-8-sig")):
        raise ValueError("scoped quality persistence native proof marker missing")
    return {
        "summary": summary, "caseResults": dict(sorted(cases.items())),
        "qualityTransactionPassed": len(QUALITY_CASES), "urpPassed": len(URP_CASES),
        "startupDiagnosticPassed": sum(cases[name] == "Passed" for name in STARTUP_CASES),
        "qualityPersistenceExperimentPassed": cases[QUALITY_PERSISTENCE_EXPERIMENT] == "Passed",
        "privateArtSkipped": cases[PRIVATE_ART] == "Skipped",
        "actionOutcome": action_outcome,
        "result": {"path": xml.relative_to(root).as_posix(), "sha256": sha256(xml_bytes)},
        "editorLog": {"path": log.relative_to(root).as_posix(), "sha256": sha256(log_bytes)},
    }


def write_json_new(path: Path, data: dict) -> None:
    with path.open("x", encoding="utf-8") as file:
        json.dump(data, file, sort_keys=True, indent=2)
        file.write("\n")


def main(argv: list[str] | None = None) -> int:
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("phase", choices=("capture", "validate"))
    p.add_argument("--repo", type=Path, default=Path("."))
    p.add_argument("--source", type=Path, required=True)
    p.add_argument("--expected-sha", required=True)
    p.add_argument("--head-sha", required=True)
    p.add_argument("--run-id", required=True)
    p.add_argument("--run-attempt", required=True)
    p.add_argument("--artifact-dir", type=Path)
    p.add_argument("--action-outcome", choices=("success", "failure"))
    p.add_argument("--receipt", type=Path)
    args = p.parse_args(argv)
    try:
        now = source_snapshot(args.repo, args.expected_sha, args.head_sha,
                              args.run_id, args.run_attempt)
        if args.phase == "capture":
            if args.artifact_dir is None or args.artifact_dir.exists() or args.artifact_dir.is_symlink():
                raise ValueError("fresh non-existent artifact directory required before Unity")
            write_json_new(args.source, now)
        else:
            if args.artifact_dir is None or args.action_outcome is None or args.receipt is None:
                raise ValueError("validate requires artifacts, action outcome, and output receipt")
            if json.loads(read_regular(args.source)) != now:
                raise ValueError("source revision, run identity or input bytes differ after Unity")
            proof = validate_cases(args.artifact_dir, args.action_outcome)
            report = {"schema": "ashen-crypt.public-build-editmode.receipt.v1",
                      "status": "passed", "source": now, **proof}
            write_json_new(args.receipt, report)
            print(f"Focused Unity EditMode gate: {proof['summary']}")
        return 0
    except (OSError, ValueError, ET.ParseError, subprocess.SubprocessError) as error:
        print(f"::error::{error}")
        return 1


if __name__ == "__main__":
    sys.exit(main())
