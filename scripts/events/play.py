"""Match a signed AAB and its trusted build receipt to an internal Play observation."""
import argparse
import hashlib
import json
import os
import re
from pathlib import Path

PACKAGE = "com.ouroboroscollective.areashencrypt"
SCOPE = "https://www.googleapis.com/auth/androidpublisher"
EDITS = f"https://androidpublisher.googleapis.com/androidpublisher/v3/applications/{PACKAGE}/edits"
VERSION_CODE = re.compile(r"[1-9][0-9]*")
UNPAIRED_SURROGATE = re.compile(r"[\ud800-\udfff]")
RELEASE_STATES = {"draft", "inProgress", "halted", "completed"}


def unique_json_object(pairs):
    fields = {}
    for key, value in pairs:
        if key in fields:
            raise ValueError(f"Duplicate JSON field {key!r}")
        fields[key] = value
    return fields


def reject_json_constant(token):
    raise ValueError(f"Invalid JSON constant {token!r}")


JSON_OPTIONS = {"object_pairs_hook": unique_json_object, "parse_constant": reject_json_constant}


def reject_unpaired_surrogates(payload, label):
    # The JSON parser combines valid escaped pairs but leaves lone escaped surrogates in strings.
    pending = [payload]
    while pending:
        item = pending.pop()
        if isinstance(item, dict):
            pending.extend(item)
            pending.extend(item.values())
        elif isinstance(item, list):
            pending.extend(item)
        elif isinstance(item, str) and UNPAIRED_SURROGATE.search(item):
            raise ValueError(f"{label} JSON contains an unpaired Unicode surrogate")


def read_receipt(path, label):
    try:
        data = path.read_bytes()
    except OSError as error:
        raise ValueError(f"{label} could not be read: {error.strerror or 'I/O error'}") from None
    try:
        # Preserve the JSON byte decoder's encoding detection, but reject invalid code units.
        receipt = json.loads(data.decode(json.detect_encoding(data)), **JSON_OPTIONS)
    except UnicodeDecodeError:
        raise ValueError(f"{label} JSON has invalid Unicode encoding") from None
    except RecursionError:
        raise ValueError(f"{label} JSON is nested too deeply") from None
    except ValueError as error:
        raise ValueError(f"{label} JSON is invalid: {error}") from None
    reject_unpaired_surrogates(receipt, label)
    return receipt


def build_receipt_field(parent, key, section=""):
    if not isinstance(parent, dict):
        raise ValueError(f"Build receipt {section or 'root'} must be an object")
    if key not in parent:
        field = f"{section}.{key}" if section else key
        raise ValueError(f"Missing build receipt field {field}")
    return parent[key]


def verified_build(path, receipt_path, source_sha):
    receipt = read_receipt(receipt_path, "Build receipt")
    source = build_receipt_field(receipt, "source")
    commit = build_receipt_field(source, "commit", "source")
    if not re.fullmatch(r"[0-9a-f]{40}", source_sha) or commit != source_sha:
        raise ValueError("Build receipt source revision does not match --source-sha")
    build = build_receipt_field(receipt, "build")
    bundle = build_receipt_field(build, "bundle", "build")
    status = build_receipt_field(build, "status", "build")
    package = build_receipt_field(bundle, "package", "build.bundle")
    if status != "built" or package != PACKAGE:
        raise ValueError("Expected a successful Ashen Crypt bundle build")
    version = str(build_receipt_field(bundle, "version_code", "build.bundle"))
    if not VERSION_CODE.fullmatch(version):
        raise ValueError("Invalid version code in the build receipt")
    expected_digest = build_receipt_field(bundle, "aab_sha256", "build.bundle")
    if not isinstance(expected_digest, str) or not re.fullmatch(r"[0-9a-f]{64}", expected_digest):
        raise ValueError("Invalid build receipt field build.bundle.aab_sha256: expected lowercase SHA-256 hex")
    digest = hashlib.sha256()
    try:
        with path.open("rb") as stream:
            for block in iter(lambda: stream.read(1024 * 1024), b""):
                digest.update(block)
    except OSError as error:
        raise ValueError(f"AAB could not be read: {error.strerror or 'I/O error'}") from None
    actual_digest = digest.hexdigest()
    if actual_digest != expected_digest:
        raise ValueError("AAB digest does not match the build receipt")
    return actual_digest, version


def publisher_releases(path, digest, version):
    receipt = read_receipt(path, "Publisher track receipt")
    status = receipt.get("status") if isinstance(receipt, dict) else None
    if (not isinstance(receipt, dict)
            or receipt.get("package") != PACKAGE or receipt.get("track") != "internal"
            or receipt.get("sha256") != digest or str(receipt.get("versionCode")) != version
            or not isinstance(status, str) or status not in RELEASE_STATES):
        raise ValueError("Publisher track receipt does not match the exact internal release")
    return [{"status": status, "versionCodes": [version]}]


def verify_edit_bundle(rows, digest, version):
    digests = set()
    for row in rows:
        if not isinstance(row, dict) or str(row.get("versionCode")) != version:
            continue
        sha256 = row.get("sha256")
        if isinstance(sha256, str) and re.fullmatch(r"[0-9a-fA-F]{64}", sha256):
            digests.add(sha256.lower())
    if len(digests) > 1:
        raise ValueError("Conflicting Google Play bundle digests for the expected version")
    if digest not in digests:
        raise ValueError("Exact bundle not found in Google Play edit")


def response_rows(payload, field):
    if isinstance(payload, dict):
        rows = payload.get(field, [])
        if isinstance(rows, list):
            return rows
    raise ValueError(f"Invalid Google Play {field} response: expected an object with an array")


def read_edit_response(session, url, step):
    # Requests connection failures inherit OSError and can include the edit URL.
    try:
        response = session.get(url, timeout=30, allow_redirects=False)
    except OSError:
        raise ValueError(f"Google Play {step} request failed (network error)") from None
    # Only HTTP OK represents a successful read of the requested representation.
    status = response.status_code
    if status != 200:
        raise ValueError(f"Google Play {step} request failed (HTTP {status})")
    try:
        # Requests can replace undecodable bytes before parsing JSON.
        payload = json.loads(response.content.decode("utf-8-sig"), **JSON_OPTIONS)
    except UnicodeDecodeError:
        raise ValueError(f"Google Play {step} JSON is not valid UTF-8") from None
    except RecursionError:
        raise ValueError(f"Google Play {step} JSON is nested too deeply") from None
    except ValueError as error:
        raise ValueError(f"Google Play {step} JSON is invalid: {error}") from None
    reject_unpaired_surrogates(payload, f"Google Play {step}")
    return payload


def edit_releases(edit_id, digest, version):
    if not re.fullmatch(r"[A-Za-z0-9_-]+", edit_id):
        raise ValueError("Invalid Google Play edit ID")

    try:
        from google.auth.exceptions import GoogleAuthError
        from google.auth.transport.requests import AuthorizedSession
        from google.oauth2 import service_account
    except ImportError:
        raise ValueError("Google Play edit readback requires google-auth and requests") from None

    credentials_path = os.environ.get("GOOGLE_APPLICATION_CREDENTIALS")
    if not credentials_path:
        raise ValueError("Set GOOGLE_APPLICATION_CREDENTIALS to the service account JSON file "
                         "for Google Play edit readback")

    try:
        with open(credentials_path, encoding="utf-8") as stream:
            info = json.load(stream, **JSON_OPTIONS)
        reject_unpaired_surrogates(info, "Service account")
    except OSError as error:
        raise ValueError("Could not read the service account JSON file set by "
                         f"GOOGLE_APPLICATION_CREDENTIALS: {error.strerror or 'I/O error'}") from None
    except (ValueError, RecursionError):
        raise ValueError("Invalid service account JSON in the file set by "
                         "GOOGLE_APPLICATION_CREDENTIALS") from None
    if not isinstance(info, dict):
        raise ValueError("Invalid service account JSON in the file set by "
                         "GOOGLE_APPLICATION_CREDENTIALS")

    auth_failure = "Google Play authentication or transport failed"
    if not isinstance(info.get("private_key"), str):
        raise ValueError(auth_failure)
    try:
        credentials = service_account.Credentials.from_service_account_info(info, scopes=[SCOPE])
    except (GoogleAuthError, ValueError):
        # Invalid PEM can raise a plain ValueError from the signing backend.
        raise ValueError(auth_failure) from None

    try:
        url = f"{EDITS}/{edit_id}"
        with AuthorizedSession(credentials) as session:
            bundles = read_edit_response(session, f"{url}/bundles", "bundles")
            bundle_rows = response_rows(bundles, "bundles")
            verify_edit_bundle(bundle_rows, digest, version)
            track = read_edit_response(session, f"{url}/tracks/internal", "internal track")
    except GoogleAuthError:
        raise ValueError(auth_failure) from None

    release_rows = response_rows(track, "releases")
    if track.get("track") != "internal":
        raise ValueError("Unexpected Google Play track")
    releases = []
    for release in release_rows:
        if not isinstance(release, dict):
            continue
        version_codes = release.get("versionCodes")
        # A scalar string would match substrings; a mapping would match its keys.
        if (not isinstance(version_codes, list)
                or version not in version_codes
                or any(not isinstance(code, str) or not VERSION_CODE.fullmatch(code)
                       for code in version_codes)):
            continue
        status = release.get("status")
        if isinstance(status, str) and status in RELEASE_STATES:
            releases.append({"status": status, "versionCodes": [version]})
    if not releases:
        raise ValueError("Exact bundle not found on internal track in the supplied edit")
    return releases


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--aab", type=Path, required=True)
    parser.add_argument("--source-sha", required=True, help="Expected full build revision")
    parser.add_argument("--build-receipt", type=Path, required=True,
                        help="Trusted build report with source.commit and build.bundle.aab_sha256")
    observed = parser.add_mutually_exclusive_group(required=True)
    observed.add_argument("--track-receipt", type=Path,
                          help="Read the authenticated publisher's archived play-receipt.json")
    observed.add_argument("--edit-id", help="Read an existing caller-owned edit, including staged changes")
    args = parser.parse_args()
    try:
        digest, version = verified_build(args.aab, args.build_receipt, args.source_sha)
        if args.track_receipt:
            observation = "publisher-receipt"
            releases = publisher_releases(args.track_receipt, digest, version)
        else:
            observation = "edit-snapshot"
            releases = edit_releases(args.edit_id, digest, version)
    except (ValueError, KeyError, OSError, TypeError) as error:
        parser.exit(1, f"Play readback failed: {error}\n")
    print(json.dumps(dict(name="ashen.play.track.readback", buildSourceSha=args.source_sha,
                          bundleSha256=digest, track="internal", releases=releases,
                          observation=observation, deviceTest="unverified")))


if __name__ == "__main__":
    main()
