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


def read_receipt(path):
    data = path.read_bytes()
    try:
        return json.loads(data, **JSON_OPTIONS)
    except RecursionError:
        raise ValueError("Receipt JSON is nested too deeply") from None


def verified_build(path, receipt_path, source_sha):
    receipt = read_receipt(receipt_path)
    if not re.fullmatch(r"[0-9a-f]{40}", source_sha) or receipt["source"]["commit"] != source_sha:
        raise ValueError("Build receipt source revision does not match --source-sha")
    build = receipt["build"]
    bundle = build["bundle"]
    if build["status"] != "built" or bundle["package"] != PACKAGE:
        raise ValueError("Expected a successful Ashen Crypt bundle build")
    version = str(bundle["version_code"])
    if not VERSION_CODE.fullmatch(version):
        raise ValueError("Invalid version code in the build receipt")
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    if digest.hexdigest() != bundle["aab_sha256"]:
        raise ValueError("AAB digest does not match the build receipt")
    return digest.hexdigest(), version


def publisher_releases(path, digest, version):
    receipt = read_receipt(path)
    status = receipt.get("status") if isinstance(receipt, dict) else None
    if (not isinstance(receipt, dict)
            or receipt.get("package") != PACKAGE or receipt.get("track") != "internal"
            or receipt.get("sha256") != digest or str(receipt.get("versionCode")) != version
            or not isinstance(status, str) or status not in RELEASE_STATES):
        raise ValueError("Publisher track receipt does not match the exact internal release")
    return [{"status": status, "versionCodes": [version]}]


def matches_bundle(row, digest, version):
    if not isinstance(row, dict):
        return False
    sha256 = row.get("sha256")
    return isinstance(sha256, str) and sha256.lower() == digest and str(row.get("versionCode")) == version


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
    # Report only the step and status for HTTP failures.
    status = response.status_code
    if not 200 <= status < 300:
        raise ValueError(f"Google Play {step} request failed (HTTP {status})")
    try:
        return response.json(**JSON_OPTIONS)
    except RecursionError:
        raise ValueError(f"Google Play {step} JSON is nested too deeply") from None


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
        credentials = service_account.Credentials.from_service_account_file(
            credentials_path, scopes=[SCOPE])
        url = f"{EDITS}/{edit_id}"
        with AuthorizedSession(credentials) as session:
            bundles = read_edit_response(session, f"{url}/bundles", "bundles")
            bundle_rows = response_rows(bundles, "bundles")
            if not any(matches_bundle(row, digest, version) for row in bundle_rows):
                raise ValueError("Exact bundle not found in Google Play edit")
            track = read_edit_response(session, f"{url}/tracks/internal", "internal track")
    except GoogleAuthError:
        raise ValueError("Google Play authentication or transport failed") from None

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
