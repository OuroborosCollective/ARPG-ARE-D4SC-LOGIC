"""Inspect and seal Windows player bytes; never claim a player ran or Steam is live.

Steam's documented publisher GETs are collected separately. Their documentation
does not specify response schemas, so collection deliberately exits 2 and leaves
steamReadbackVerified false until a real account response is commissioned.
https://partner.steamgames.com/doc/webapi/ISteamApps
https://partner.steamgames.com/doc/webapi_overview/auth
"""

import argparse
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import struct
import subprocess
import sys
from urllib import error, parse, request
import zipfile


UNITY_VERSION = "6000.6.8f1"
PROJECT_ROOT = Path(__file__).resolve().parents[2]
JSON_LIMIT = 16 * 1024 * 1024
API_LIMIT = 8 * 1024 * 1024
DIRECT_STORAGE_DLLS = ("dstorage.dll", "dstoragecore.dll")
BACKUP_DIRECTORY = "AshenCrypt_BackUpThisFolder_ButDontShipItWithYourGame"
STAGING_FILES = ("staging-plan.json", "staging-report.json")
ROOT_ENTRIES = {
    "AshenCrypt.exe", "UnityPlayer.dll", "UnityCrashHandler64.exe",
    "AshenCrypt_Data", "MonoBleedingEdge", "D3D12", "WinPixEventRuntime.dll",
    *DIRECT_STORAGE_DLLS,
}
REQUIRED = (
    "AshenCrypt.exe", "UnityPlayer.dll", "AshenCrypt_Data/globalgamemanagers",
    "AshenCrypt_Data/Managed/AreArpg.Core.dll",
    "AshenCrypt_Data/Managed/AreArpg.Runtime.dll",
    "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll",
)
SCENES = ["Assets/Scenes/AshenEntry.unity", "Assets/Scenes/Arena.unity",
          "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity"]
FORBIDDEN_SUFFIXES = {".cs", ".unity", ".prefab", ".meta", ".pem", ".key",
                      ".pfx", ".p12", ".keystore", ".jks", ".log", ".pdb",
                      ".mdb", ".zip", ".apk", ".aab", ".vdf"}
FORBIDDEN_NAMES = {"assets", "packages", "projectsettings", "library", "temp",
                   "logs", "ssfn", "steam_appid.txt", "steamcmd.exe",
                   "steamcmd.sh", "steamcmd", "loginusers.vdf"}
SECRET_FIELD = re.compile(r"key|token|password|credential|secret|authorization|cookie", re.I)


def sha256_file(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def exact_sha(value):
    if not isinstance(value, str) or re.fullmatch(r"[0-9a-f]{40}", value) is None:
        raise ValueError("An exact lowercase 40-digit source SHA is required")
    return value


def positive_uint32(value, label):
    if type(value) is not int or not 0 < value < 2**32:
        raise ValueError(label + " must be a positive uint32, not a placeholder")
    return value


def ordinary_path(path):
    """Reject symlinks/junctions at every existing path component."""
    path = Path(os.path.abspath(path))
    for item in (path, *path.parents):
        info = item.lstat()
        if stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & 0x400:
            raise ValueError("Symlink or reparse point is forbidden in artifact paths")
    return path


def _unique_pairs(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError("Duplicate JSON member")
        result[key] = value
    return result


def json_file(path):
    path = ordinary_path(path)
    if not path.is_file() or path.stat().st_size > JSON_LIMIT:
        raise ValueError("Missing or oversized JSON document")
    value = json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=_unique_pairs)
    if not isinstance(value, dict):
        raise ValueError("JSON document must be an object")
    return value


def json_bytes(value):
    return (json.dumps(value, sort_keys=True, indent=2, ensure_ascii=False) + "\n").encode("utf-8")


def write_new_json(path, value):
    ordinary_path(path.parent)
    try:
        with path.open("xb") as stream:
            stream.write(json_bytes(value))
    except FileExistsError:
        raise ValueError("Evidence output already exists; preserve it and choose a new path") from None


def inspect_x64_pe(path):
    """Header/layout check only; it cannot establish that the program is runnable."""
    with path.open("rb") as stream:
        header = stream.read(64)
        if len(header) != 64 or header[:2] != b"MZ":
            raise ValueError("Native player file has no PE DOS header")
        offset = struct.unpack_from("<I", header, 0x3c)[0]
        if not 64 <= offset <= 1024 * 1024:
            raise ValueError("Invalid PE header offset")
        stream.seek(offset)
        pe = stream.read(26)
    if len(pe) != 26 or pe[:4] != b"PE\0\0":
        raise ValueError("Native player file has no PE signature")
    machine, = struct.unpack_from("<H", pe, 4)
    characteristics, = struct.unpack_from("<H", pe, 22)
    magic, = struct.unpack_from("<H", pe, 24)
    if machine != 0x8664 or magic != 0x20b or not characteristics & 2:
        raise ValueError("Native player file is not an executable x64 PE32+ image")


def _safe_player_component(name, *, diagnostics=False):
    lower = name.casefold()
    if (name.startswith(".") or name.endswith((".", " ")) or
            any(ord(c) < 32 or c in '<>:"\\|?*' for c in name) or
            re.fullmatch(r"(con|prn|aux|nul|com[1-9]|lpt[1-9])(\..*)?", lower) or
            (not diagnostics and (lower in FORBIDDEN_NAMES or "backupthisfolder" in lower or
            lower.startswith("ssfn") or Path(lower).suffix in FORBIDDEN_SUFFIXES or
            re.search(r"(^|[_.-])(secrets?|credentials?|passwords?)([_.-]|$)", lower)))):
        raise ValueError("Forbidden project, credential, debug or unsafe Windows path in player staging")


def player_inventory(player, *, _exclude_backup=False):
    player = ordinary_path(player)
    if not player.is_dir():
        raise ValueError("Player staging directory is missing")
    entries = []
    seen = set()
    for directory, dirs, files in os.walk(player, followlinks=False):
        if _exclude_backup and Path(directory) == player and BACKUP_DIRECTORY in dirs:
            dirs.remove(BACKUP_DIRECTORY)  # Only stage uses this, after separately inventorying that exact directory.
        for name in sorted(dirs + files):
            path = Path(directory) / name
            ordinary_path(path)
            _safe_player_component(name)
            relative = path.relative_to(player).as_posix()
            if relative.split("/")[0] not in ROOT_ENTRIES:
                raise ValueError("Unexpected top-level entry in player staging")
            if relative.casefold() in seen:
                raise ValueError("Case-insensitive Windows path collision in staging")
            seen.add(relative.casefold())
            info = path.stat()
            if stat.S_ISDIR(info.st_mode):
                continue
            if not stat.S_ISREG(info.st_mode) or info.st_nlink != 1:
                raise ValueError("Only regular, singly linked player files may be uploaded")
            entries.append({"path": relative, "bytes": info.st_size, "sha256": sha256_file(path)})
            if len(entries) > 100000:
                raise ValueError("Player file count exceeds bounded validation limit")
    entries.sort(key=lambda item: item["path"])
    names = {row["path"] for row in entries if row["bytes"] > 0}
    if not set(REQUIRED) <= names:
        raise ValueError("Windows player lacks required executable, game data or Mono runtime")
    for name in (REQUIRED[0], REQUIRED[1], REQUIRED[-1]):
        inspect_x64_pe(player / name)
    for name in DIRECT_STORAGE_DLLS:
        if (player / name).exists():
            if not (player / name).is_file():
                raise ValueError("DirectStorage dependency must be an x64 PE file")
            inspect_x64_pe(player / name)
    return entries


def _build_metadata(candidate, source_sha):
    candidate = ordinary_path(candidate)
    source_sha = exact_sha(source_sha)
    report_path = candidate / "build-report.json"
    report = json_file(report_path)
    required = {"schema": "ashen.windows-build.v1", "sourceSha": source_sha,
                "unityVersion": UNITY_VERSION, "target": "StandaloneWindows64",
                "scriptingBackend": "Mono2x", "result": "Succeeded"}
    if any(report.get(key) != value for key, value in required.items()):
        raise ValueError("Windows BuildReport schema, revision, version, backend or result mismatch")
    if type(report.get("totalErrors")) is not int or report["totalErrors"] != 0:
        raise ValueError("Windows BuildReport must report zero errors")
    if report.get("scenes") != SCENES:
        raise ValueError("Windows BuildReport has an unexpected scene list")
    lock_hash = report.get("packageLockSha256")
    if not isinstance(lock_hash, str) or re.fullmatch(r"[0-9a-f]{64}", lock_hash) is None:
        raise ValueError("Windows BuildReport has no package-lock SHA256")
    for key in ("buildInputsSha256", "settingsProjectionReceiptSha256"):
        value = report.get(key)
        if not isinstance(value, str) or re.fullmatch(r"[0-9a-f]{64}", value) is None:
            raise ValueError("Windows BuildReport has no private input provenance: " + key)
    output = report.get("outputPath")
    expected_output = candidate / "player/AshenCrypt.exe"
    if output != "player/AshenCrypt.exe" and output != str(expected_output):
        raise ValueError("Windows BuildReport outputPath does not name this player")
    return {
        "schema": "ashen.windows-manifest.v1", "sourceSha": source_sha,
        "unityVersion": UNITY_VERSION, "target": "StandaloneWindows64",
        "scriptingBackend": "Mono2x", "packageLockSha256": lock_hash,
        "buildInputsSha256": report["buildInputsSha256"],
        "settingsProjectionReceiptSha256": report["settingsProjectionReceiptSha256"],
        "buildReportSha256": sha256_file(report_path),
        "evidenceKind": "ARTIFACT_BYTES_AND_REPORTED_BUILD_RESULT",
        "runtimeVerified": False, "steamReadbackVerified": False,
    }


def _inventory_hash(rows):
    return hashlib.sha256(json_bytes(rows)).hexdigest()


def _backup_inventory(folder):
    folder = ordinary_path(folder)
    if not folder.is_dir():
        raise ValueError("The canonical nonshipping backup must be a directory")
    rows, seen = [], set()
    for directory, dirs, files in os.walk(folder, followlinks=False):
        for name in sorted(dirs + files):
            path = ordinary_path(Path(directory) / name)
            _safe_player_component(name, diagnostics=True)
            relative = path.relative_to(folder).as_posix()
            if relative.casefold() in seen:
                raise ValueError("Case-insensitive collision in nonshipping diagnostics")
            seen.add(relative.casefold())
            info = path.stat()
            if stat.S_ISDIR(info.st_mode):
                rows.append({"path": relative, "kind": "directory"})
            elif stat.S_ISREG(info.st_mode) and info.st_nlink == 1:
                rows.append({"path": relative, "kind": "file", "bytes": info.st_size, "sha256": sha256_file(path)})
            else:
                raise ValueError("Nonshipping diagnostics must be ordinary singly linked files")
            if len(rows) > 100000:
                raise ValueError("Nonshipping diagnostics exceed bounded inventory size")
    return sorted(rows, key=lambda row: row["path"])


def _packager_provenance():
    result = {"scriptSha256": sha256_file(Path(__file__)), "gitHead": None, "scriptMatchesGitHead": None}
    try:
        head = subprocess.run(["git", "-C", str(PROJECT_ROOT), "rev-parse", "HEAD"],
                              check=True, capture_output=True, timeout=10).stdout.decode("ascii").strip()
        result["gitHead"] = exact_sha(head)
        committed = subprocess.run(["git", "-C", str(PROJECT_ROOT), "show", "HEAD:scripts/ci/steam_playtest.py"],
                                   check=True, capture_output=True, timeout=10).stdout
        result["scriptMatchesGitHead"] = hashlib.sha256(committed).hexdigest() == result["scriptSha256"]
    except (OSError, ValueError, subprocess.SubprocessError):
        if result["gitHead"] is not None:
            result["scriptMatchesGitHead"] = False
    return result


def _completed_stage_report(candidate, source_sha, files):
    plan_path = candidate / STAGING_FILES[0]
    plan = json_file(plan_path)
    keys = {"schema", "sourceSha", "buildReportSha256", "sourcePath", "retainedPath", "packager",
            "shippingBeforeSha256", "shippingFileCount", "backupBeforeSha256", "backupFileCount", "backupBytes"}
    if (set(plan) != keys or plan["schema"] != "ashen.windows-stage-plan.v1" or plan["sourceSha"] != source_sha or
            plan["sourcePath"] != "player/" + BACKUP_DIRECTORY or plan["retainedPath"] != "nonshipping/" + BACKUP_DIRECTORY or
            plan["buildReportSha256"] != sha256_file(candidate / "build-report.json")):
        raise ValueError("Staging plan does not match the candidate or canonical move")
    packager = plan["packager"]
    if (not isinstance(packager, dict) or set(packager) != {"scriptSha256", "gitHead", "scriptMatchesGitHead"} or
            not isinstance(packager["scriptSha256"], str) or re.fullmatch(r"[0-9a-f]{64}", packager["scriptSha256"]) is None):
        raise ValueError("Invalid packager provenance in staging plan")
    if packager["gitHead"] is None:
        if packager["scriptMatchesGitHead"] is not None:
            raise ValueError("Unknown packager Git origin cannot claim a committed match")
    elif exact_sha(packager["gitHead"]) and type(packager["scriptMatchesGitHead"]) is not bool:
        raise ValueError("Packager Git origin must distinguish actual script bytes")
    if os.path.lexists(candidate / plan["sourcePath"]):
        raise ValueError("Nonshipping backup remains inside the player")
    backup = _backup_inventory(candidate / plan["retainedPath"])
    shipping_hash, backup_hash = _inventory_hash(files), _inventory_hash(backup)
    counts = {"shippingFileCount": len(files), "backupFileCount": sum(row["kind"] == "file" for row in backup),
              "backupBytes": sum(row.get("bytes", 0) for row in backup)}
    if (plan["shippingBeforeSha256"] != shipping_hash or plan["backupBeforeSha256"] != backup_hash or
            any(type(plan[key]) is not int or plan[key] != value for key, value in counts.items())):
        raise ValueError("Staging changed shipping bytes or preserved diagnostic bytes")
    return {**plan, "schema": "ashen.windows-stage.v1", "status": "STAGED", "planSha256": sha256_file(plan_path),
            "shippingAfterSha256": shipping_hash, "backupAfterSha256": backup_hash,
            "runtimeVerified": False, "steamReadbackVerified": False}


def inspect_candidate(candidate, source_sha):
    candidate = ordinary_path(candidate)
    manifest = _build_metadata(candidate, source_sha)
    manifest["files"] = player_inventory(candidate / "player")
    if any(os.path.lexists(candidate / name) for name in STAGING_FILES):
        expected = _completed_stage_report(candidate, source_sha, manifest["files"])
        if json_file(candidate / STAGING_FILES[1]) != expected:
            raise ValueError("Staging receipt differs from independently read bytes")
        manifest["stagingReportSha256"] = sha256_file(candidate / STAGING_FILES[1])
    return manifest


def stage_candidate(candidate, source_sha):
    """Preserve exactly Unity's named nonshipping directory; never filter arbitrary output."""
    candidate = ordinary_path(candidate)
    if os.path.lexists(candidate / "manifest.json"):
        raise ValueError("A sealed candidate cannot be staged again")
    if os.path.lexists(candidate / STAGING_FILES[1]):
        inspect_candidate(candidate, source_sha)
        return json_file(candidate / STAGING_FILES[1])
    archive = candidate / "nonshipping"
    if os.path.lexists(candidate / STAGING_FILES[0]) or os.path.lexists(archive):
        raise ValueError("Existing archive or incomplete staging plan: preserve it and inspect before retrying")
    metadata = _build_metadata(candidate, source_sha)
    source = candidate / "player" / BACKUP_DIRECTORY
    backup = _backup_inventory(source)
    files = player_inventory(candidate / "player", _exclude_backup=True)
    plan = {"schema": "ashen.windows-stage-plan.v1", "sourceSha": source_sha,
            "buildReportSha256": metadata["buildReportSha256"], "sourcePath": "player/" + BACKUP_DIRECTORY,
            "retainedPath": "nonshipping/" + BACKUP_DIRECTORY, "packager": _packager_provenance(),
            "shippingBeforeSha256": _inventory_hash(files), "shippingFileCount": len(files),
            "backupBeforeSha256": _inventory_hash(backup), "backupFileCount": sum(row["kind"] == "file" for row in backup),
            "backupBytes": sum(row.get("bytes", 0) for row in backup)}
    write_new_json(candidate / STAGING_FILES[0], plan)
    archive.mkdir()  # Exclusive creation; no existing archive is merged or overwritten.
    source.rename(archive / BACKUP_DIRECTORY)
    report = _completed_stage_report(candidate, source_sha, player_inventory(candidate / "player"))
    write_new_json(candidate / STAGING_FILES[1], report)
    inspect_candidate(candidate, source_sha)
    return report


def seal_candidate(candidate, source_sha):
    candidate = Path(candidate)
    if (candidate / "manifest.json").exists():
        return verify_candidate(candidate, source_sha)
    manifest = inspect_candidate(candidate, source_sha)
    write_new_json(candidate / "manifest.json", manifest)
    return verify_candidate(candidate, source_sha)


def verify_candidate(candidate, source_sha):
    candidate = Path(candidate)
    actual = inspect_candidate(candidate, source_sha)
    if json_file(candidate / "manifest.json") != actual:
        raise ValueError("Sealed manifest does not match independently read candidate bytes")
    return actual


def pack_candidate(candidate, source_sha, output):
    candidate = ordinary_path(candidate)
    output = Path(os.path.abspath(output))
    ordinary_path(output.parent)
    if output.is_relative_to(candidate / "player"):
        raise ValueError("ZIP output must be outside player staging")
    manifest = verify_candidate(candidate, source_sha)
    evidence_files = ("manifest.json", "build-report.json") + (STAGING_FILES if "stagingReportSha256" in manifest else ())
    if output.exists():
        raise ValueError("ZIP output already exists; preserve the previous artifact")
    with output.open("xb") as stream:
        try:
            with zipfile.ZipFile(stream, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
                for row in manifest["files"]:
                    archive.write(candidate / "player" / row["path"], row["path"])
                for name in evidence_files:
                    archive.write(candidate / name, "evidence/" + name)
            verify_candidate(candidate, source_sha)
        except Exception:
            stream.close()
            output.unlink()
            raise
    # Read the completed ZIP, rather than treating ZipFile.close as verification.
    with zipfile.ZipFile(output) as archive:
        for row in manifest["files"]:
            digest = hashlib.sha256()
            with archive.open(row["path"]) as file:
                for chunk in iter(lambda: file.read(1024 * 1024), b""):
                    digest.update(chunk)
            if digest.hexdigest() != row["sha256"]:
                raise ValueError("ZIP payload differs from the sealed manifest")
        for name in evidence_files:
            if archive.read("evidence/" + name) != (candidate / name).read_bytes():
                raise ValueError("ZIP evidence differs from the sealed candidate")
    return {"file": output.name, "bytes": output.stat().st_size,
            "sha256": sha256_file(output), "runtimeVerified": False}


def redact_response(value, secret):
    if isinstance(value, dict):
        return {str(k).replace(secret, "[REDACTED]") if secret else k:
                "[REDACTED]" if SECRET_FIELD.search(str(k)) else redact_response(v, secret)
                for k, v in value.items()}
    if isinstance(value, list):
        return [redact_response(item, secret) for item in value]
    if isinstance(value, str) and secret:
        return value.replace(secret, "[REDACTED]")
    return value


def readback_expectation(candidate, source_sha, app_id, depot_id, build_id, branch):
    verify_candidate(candidate, source_sha)
    for value, label in ((app_id, "Playtest app ID"), (depot_id, "Windows depot ID"),
                         (build_id, "Expected build ID")):
        positive_uint32(value, label)
    if not isinstance(branch, str) or re.fullmatch(r"[A-Za-z0-9_.-]{1,64}", branch) is None:
        raise ValueError("An explicit Steam branch is required (public denotes default)")
    digest = sha256_file(Path(candidate) / "manifest.json")
    return {
        "schema": "ashen.steam-readback-capture.v1", "sourceSha": source_sha,
        "manifestSha256": digest, "requestedPlaytestAppId": app_id,
        "requestedWindowsDepotId": depot_id, "expectedBuildId": build_id,
        "expectedBranch": branch,
        "expectedDescriptionMarker": "source=" + source_sha + ";manifest=" + digest,
        "steamReadbackVerified": False, "runtimeVerified": False,
        "status": "RESPONSE_CONTRACT_UNVERIFIED",
        "nextAction": "Inspect authentic build/branch/depot responses, confirm the description marker and commission a strict response parser; then install and launch through Steam.",
    }


class _NoRedirect(request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def capture_readback(candidate, source_sha, config_path, build_id, branch, api_key, output):
    if not api_key or re.fullmatch(r"[0-9A-Fa-f]{32}", api_key) is None:
        raise ValueError("ARE_STEAM_PUBLISHER_KEY must contain a real publisher API key")
    candidate = ordinary_path(candidate)
    config_path = ordinary_path(config_path)
    output = Path(os.path.abspath(output))
    ordinary_path(output.parent)
    if config_path.is_relative_to(PROJECT_ROOT) or config_path.is_relative_to(candidate):
        raise ValueError("Steam configuration must be outside the repository and candidate")
    if output.is_relative_to(candidate / "player") or output.exists():
        raise ValueError("Readback requires a new output file outside player staging")
    config = json_file(config_path)
    result = readback_expectation(candidate, source_sha, config.get("playtestAppId"),
                                  config.get("windowsDepotId"), build_id, branch)
    result["observedAtUtc"] = datetime.now(timezone.utc).isoformat()
    result["responses"] = []
    opener = request.build_opener(_NoRedirect())
    for method in ("GetAppBuilds", "GetAppBetas", "GetAppDepotVersions"):
        endpoint = "https://partner.steam-api.com/ISteamApps/" + method + "/v1/"
        parameters = {"appid": result["requestedPlaytestAppId"]}
        if method == "GetAppBuilds":
            parameters["count"] = 100
        req = request.Request(endpoint + "?" + parse.urlencode(parameters),
                              headers={"x-webapi-key": api_key, "Accept": "application/json"})
        record = {"endpoint": endpoint}
        try:
            with opener.open(req, timeout=30) as response:
                if response.status != 200 or response.headers.get_content_type() != "application/json":
                    raise ValueError("Unexpected HTTP status or content type")
                raw = response.read(API_LIMIT + 1)
                if len(raw) > API_LIMIT:
                    raise ValueError("Publisher response exceeds bounded size limit")
                payload = json.loads(raw.decode("utf-8"), object_pairs_hook=_unique_pairs)
                record.update({"httpStatus": response.status, "responseSha256": hashlib.sha256(raw).hexdigest(),
                               "redactedResponse": redact_response(payload, api_key)})
        except error.HTTPError as failure:
            record.update({"httpStatus": failure.code, "error": "Publisher HTTP request failed; response body withheld"})
        except (error.URLError, OSError, ValueError):
            # Never render an exception that may include a URL, header or response body.
            record["error"] = "Publisher request or JSON validation failed; details withheld"
        result["responses"].append(record)
    if any("error" in row for row in result["responses"]):
        result["status"] = "READBACK_CAPTURE_BLOCKED"
    verify_candidate(candidate, source_sha)
    write_new_json(output, result)
    if json_file(output) != result:
        raise ValueError("Stored readback does not match the captured evidence")
    return result


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("command", choices=("stage", "seal", "verify", "pack", "readback"))
    parser.add_argument("--candidate", required=True, type=Path)
    parser.add_argument("--source-sha", required=True)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--config", type=Path)
    parser.add_argument("--build-id", type=int)
    parser.add_argument("--branch")
    args = parser.parse_args(argv)
    try:
        if args.command == "stage":
            result = stage_candidate(args.candidate, args.source_sha)
            print(json.dumps({"status": "STAGED_NOT_SEALED", "sourceSha": args.source_sha,
                              "shippingFileCount": result["shippingFileCount"], "backupBytes": result["backupBytes"],
                              "runtimeVerified": False, "steamReadbackVerified": False}))
            return 0
        if args.command == "seal":
            result = seal_candidate(args.candidate, args.source_sha)
        elif args.command == "verify":
            result = verify_candidate(args.candidate, args.source_sha)
        elif args.command == "pack":
            if args.output is None:
                parser.error("pack requires --output")
            result = pack_candidate(args.candidate, args.source_sha, args.output)
        else:
            config = args.config or (Path(os.environ["ARE_STEAM_CONFIG"]) if os.environ.get("ARE_STEAM_CONFIG") else None)
            if config is None or args.output is None or args.build_id is None or args.branch is None:
                parser.error("readback requires --config/ARE_STEAM_CONFIG, --output, --build-id and --branch")
            result = capture_readback(args.candidate, args.source_sha, config, args.build_id,
                                      args.branch, os.environ.get("ARE_STEAM_PUBLISHER_KEY", ""), args.output)
            print(json.dumps({"status": result["status"], "steamReadbackVerified": False,
                              "nextAction": result["nextAction"]}))
            return 2
        print(json.dumps({"status": "ARTIFACT_VERIFIED", "sourceSha": args.source_sha,
                          "fileCount": len(result.get("files", [])), "runtimeVerified": False,
                          "steamReadbackVerified": False,
                          **({"archive": result} if args.command == "pack" else {})}))
        return 0
    except (OSError, ValueError, zipfile.BadZipFile) as failure:
        print("Windows/Steam artifact check failed: " + str(failure), file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
