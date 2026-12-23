"""Readback CLI contracts. All bundle and receipt bytes in this module are test fixtures."""
import hashlib
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[2] / "scripts/events/play.py"
PACKAGE = "com.ouroboroscollective.areashencrypt"
SHA = "a" * 40


class FakeGoogleAuthError(Exception):
    """Stand-in for the base error exported by the optional Google Auth dependency."""


class PlayEventTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.aab = self.root / "bundle.aab"
        self.aab.write_bytes(b"fixture")
        self.digest = hashlib.sha256(self.aab.read_bytes()).hexdigest()
        self.build_file = self.root / "build.json"
        self.track_file = self.root / "track.json"
        self.build = {"source": {"commit": SHA}, "build": {"status": "built",
                      "bundle": {"package": PACKAGE, "version_code": 7, "aab_sha256": self.digest}}}
        self.track = {"package": PACKAGE, "track": "internal", "status": "completed",
                      "versionCode": "7", "sha256": self.digest}

    def run_cli(self, sha=SHA, observation=None, *, build_json=None, track_json=None, python_options=()):
        for path, raw, payload in ((self.build_file, build_json, self.build),
                                   (self.track_file, track_json, self.track)):
            if isinstance(raw, bytes):
                path.write_bytes(raw)
            else:
                path.write_text(json.dumps(payload) if raw is None else raw, encoding="utf-8")
        return subprocess.run([sys.executable, *python_options, str(SCRIPT), "--aab", str(self.aab),
                               "--source-sha", sha, "--build-receipt", str(self.build_file),
                               *(observation or ["--track-receipt", str(self.track_file)])],
                              capture_output=True, text=True)

    def test_reads_publisher_receipt_without_credentials(self):
        result = self.run_cli()
        self.assertEqual(result.returncode, 0, result.stderr)
        report = json.loads(result.stdout)
        self.assertEqual(report["observation"], "publisher-receipt")
        self.assertEqual(report["buildSourceSha"], SHA)
        self.assertEqual(report["releases"], [{"status": "completed", "versionCodes": ["7"]}])

    def test_reports_which_input_cannot_be_read(self):
        args = ["--aab", str(self.aab), "--source-sha", SHA,
                "--build-receipt", str(self.build_file), "--track-receipt", str(self.track_file)]
        self.build_file.write_text(json.dumps(self.build))
        self.track_file.write_text(json.dumps(self.track))
        for flag, label in (("--aab", "AAB"), ("--build-receipt", "Build receipt"),
                            ("--track-receipt", "Publisher track receipt")):
            for path in (self.root / "missing", self.root):
                with self.subTest(flag=flag, path=path.name):
                    broken = args.copy()
                    broken[broken.index(flag) + 1] = str(path)
                    result = subprocess.run([sys.executable, str(SCRIPT), *broken],
                                            capture_output=True, text=True)
                    self.assertEqual((result.returncode, result.stdout), (1, ""))
                    self.assertIn(f"Play readback failed: {label} could not be read: ", result.stderr)
                    self.assertNotIn(str(path), result.stderr)

    def test_rejects_wrong_revision_before_opening_google_session(self):
        result = self.run_cli("b" * 40, ["--edit-id", "existing-edit"])
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("source revision", result.stderr)
        self.assertEqual(result.stdout, "")

    def test_reports_missing_build_fields_with_their_receipt_paths(self):
        for field in ("source", "source.commit", "build", "build.status", "build.bundle",
                      "build.bundle.package", "build.bundle.version_code", "build.bundle.aab_sha256"):
            with self.subTest(field=field):
                receipt = json.loads(json.dumps(self.build))
                parent = receipt
                *parts, key = field.split(".")
                for part in parts:
                    parent = parent[part]
                del parent[key]
                result = self.run_cli(build_json=json.dumps(receipt))
                self.assertEqual((result.returncode, result.stdout), (1, ""))
                self.assertEqual(result.stderr, f"Play readback failed: Missing build receipt field {field}\n")

    def test_reports_non_object_build_sections_with_their_receipt_paths(self):
        for field, receipt in (("root", []), ("source", {**self.build, "source": None}),
                               ("build", {**self.build, "build": "built"}),
                               ("build.bundle", {**self.build, "build": {"status": "built", "bundle": []}})):
            with self.subTest(field=field):
                result = self.run_cli(build_json=json.dumps(receipt))
                self.assertEqual((result.returncode, result.stdout), (1, ""))
                self.assertEqual(result.stderr, f"Play readback failed: Build receipt {field} must be an object\n")

    def test_reports_missing_digest_before_opening_bundle(self):
        self.aab.unlink()
        del self.build["build"]["bundle"]["aab_sha256"]
        result = self.run_cli()
        self.assertEqual((result.returncode, result.stdout), (1, ""))
        self.assertEqual(result.stderr, "Play readback failed: Missing build receipt field build.bundle.aab_sha256\n")

    def test_reports_invalid_build_digest_before_opening_bundle(self):
        self.aab.unlink()
        for digest in (None, {}, "", "a" * 63, "g" * 64, "A" * 64):
            with self.subTest(digest=digest):
                self.build["build"]["bundle"]["aab_sha256"] = digest
                result = self.run_cli()
                self.assertEqual((result.returncode, result.stdout), (1, ""))
                self.assertEqual(result.stderr, "Play readback failed: Invalid build receipt field "
                                                "build.bundle.aab_sha256: expected lowercase SHA-256 hex\n")

    def test_edit_readback_reports_missing_dependencies_and_offline_readback_still_works(self):
        # Disable site packages and ignore PYTHONPATH so the test needs no Google installation.
        python_options = ("-I", "-S")
        offline = self.run_cli(python_options=python_options)
        self.assertEqual(offline.returncode, 0, offline.stderr)
        live = self.run_cli(observation=["--edit-id", "existing-edit"], python_options=python_options)
        self.assertEqual((live.returncode, live.stdout), (1, ""))
        self.assertEqual(live.stderr, "Play readback failed: Google Play edit readback requires "
                                      "google-auth and requests\n")

    def test_rejects_changed_bundle_before_opening_google_session(self):
        self.aab.write_bytes(b"different")
        result = self.run_cli(observation=["--edit-id", "existing-edit"])
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("AAB digest", result.stderr)
        self.assertEqual(result.stdout, "")

    def test_rejects_wrong_track_observation(self):
        for key, wrong in (("package", "other.app"), ("track", "alpha"),
                           ("sha256", "f" * 64), ("versionCode", "8"), ("status", "")):
            with self.subTest(key=key):
                original = self.track[key]
                self.track[key] = wrong
                result = self.run_cli()
                self.assertNotEqual(result.returncode, 0)
                self.assertIn("track receipt", result.stderr)
                self.assertEqual(result.stdout, "")
                self.track[key] = original

    def test_rejects_conflicting_fields_in_archived_receipts(self):
        build_json = json.dumps(self.build).replace(
            '"version_code": 7', '"version_code": 8, "version_code": 7')
        track_json = json.dumps(self.track).replace(
            '"track": "internal"', '"track": "alpha", "track": "internal"')
        for inputs, field in (({"build_json": build_json}, "version_code"),
                              ({"track_json": track_json}, "track")):
            with self.subTest(field=field):
                result = self.run_cli(**inputs)
                self.assertEqual(result.returncode, 1)
                self.assertEqual(result.stdout, "")
                self.assertIn(f"Duplicate JSON field {field!r}", result.stderr)

    def test_reports_nonscalar_publisher_status_as_invalid_receipt(self):
        # Even if the bundle, track and revision match, a release status must be a string.
        for status in (["completed"], {"status": "completed"}):
            with self.subTest(status=status):
                self.track["status"] = status
                result = self.run_cli()
                self.assertEqual((result.returncode, result.stdout), (1, ""))
                self.assertIn("Publisher track receipt", result.stderr)

    def test_reports_missing_publisher_status_as_invalid_receipt(self):
        del self.track["status"]
        for package in (PACKAGE, "other.app"):
            with self.subTest(package=package):
                self.track["package"] = package
                result = self.run_cli()
                self.assertEqual((result.returncode, result.stdout), (1, ""))
                self.assertIn("Publisher track receipt", result.stderr)

    def test_reports_missing_publisher_identity_fields_as_invalid_receipt(self):
        for field in ("package", "track", "sha256", "versionCode"):
            with self.subTest(field=field):
                receipt = {key: value for key, value in self.track.items() if key != field}
                result = self.run_cli(track_json=json.dumps(receipt))
                self.assertEqual((result.returncode, result.stdout), (1, ""))
                self.assertEqual(result.stderr, "Play readback failed: Publisher track receipt "
                                               "does not match the exact internal release\n")

    def test_reports_non_object_publisher_payloads_as_invalid_receipt(self):
        for receipt in (None, [], "internal"):
            with self.subTest(receipt=receipt):
                result = self.run_cli(track_json=json.dumps(receipt))
                self.assertEqual((result.returncode, result.stdout), (1, ""))
                self.assertEqual(result.stderr, "Play readback failed: Publisher track receipt "
                                               "does not match the exact internal release\n")

    def test_rejects_non_json_numbers_in_archived_receipts(self):
        for token in ("NaN", "Infinity", "-Infinity"):
            for receipt, payload in (("build_json", self.build), ("track_json", self.track)):
                with self.subTest(receipt=receipt, token=token):
                    raw = json.dumps(payload)[:-1] + f', "extra": {token}' + "}"
                    result = self.run_cli(**{receipt: raw})
                    self.assertEqual((result.returncode, result.stdout), (1, ""))
                    self.assertIn(f"Invalid JSON constant {token!r}", result.stderr)

    def test_reports_excessive_nesting_in_archived_receipts(self):
        raw = "[" * (sys.getrecursionlimit() * 2) + "0" + "]" * (sys.getrecursionlimit() * 2)
        for receipt in ("build_json", "track_json"):
            with self.subTest(receipt=receipt):
                result = self.run_cli(**{receipt: raw})
                self.assertEqual((result.returncode, result.stdout), (1, ""))
                self.assertTrue(result.stderr.startswith("Play readback failed:"), result.stderr)
                self.assertNotIn("Traceback", result.stderr)

    def test_malformed_archived_json_identifies_the_failed_receipt(self):
        for argument, label in (("build_json", "Build receipt"),
                                ("track_json", "Publisher track receipt")):
            with self.subTest(argument=argument):
                result = self.run_cli(**{argument: '{\n  "missing-close": '})
                self.assertEqual((result.returncode, result.stdout), (1, ""))
                self.assertIn(f"{label} JSON is invalid:", result.stderr)
                self.assertIn("line 2", result.stderr)

    def test_rejects_invalid_utf8_in_archived_receipt_metadata(self):
        for argument, label, payload in (("build_json", "Build receipt", self.build),
                                         ("track_json", "Publisher track receipt", self.track)):
            with self.subTest(argument=argument):
                raw = json.dumps({**payload, "note": "placeholder"}).encode("utf-8")
                # Bytes encoding a lone surrogate used to pass Python's JSON byte decoder.
                result = self.run_cli(**{argument: raw.replace(b"placeholder", b"\xed\xa0\x80")})
                self.assertEqual((result.returncode, result.stdout), (1, ""))
                self.assertEqual(result.stderr, f"Play readback failed: {label} JSON has invalid Unicode encoding\n")

    def test_rejects_escaped_lone_surrogates_in_archived_receipt_metadata(self):
        for argument, label, payload in (("build_json", "Build receipt", self.build),
                                         ("track_json", "Publisher track receipt", self.track)):
            for metadata in ({"note": ["\ud800"]}, {"\udfff": "note"}):
                with self.subTest(argument=argument, metadata=metadata):
                    result = self.run_cli(**{argument: json.dumps({**payload, **metadata})})
                    self.assertEqual((result.returncode, result.stdout), (1, ""))
                    self.assertEqual(result.stderr,
                                     f"Play readback failed: {label} JSON contains an unpaired Unicode surrogate\n")

    def test_reads_archived_receipts_with_escaped_supplementary_characters(self):
        metadata = {"\U0001f409": ["\U0001f31f", r"\ud800"]}
        result = self.run_cli(build_json=json.dumps({**self.build, **metadata}),
                              track_json=json.dumps({**self.track, **metadata}))
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(json.loads(result.stdout)["observation"], "publisher-receipt")

    def test_reads_archived_receipts_with_unicode_metadata(self):
        build = json.dumps({**self.build, "note": "Prüfung"}, ensure_ascii=False)
        track = json.dumps({**self.track, "note": "Prüfung"}, ensure_ascii=False)
        for encoding in ("utf-8", "utf-8-sig", "utf-16", "utf-16-le", "utf-16-be",
                         "utf-32", "utf-32-le", "utf-32-be"):
            with self.subTest(encoding=encoding):
                result = self.run_cli(build_json=build.encode(encoding), track_json=track.encode(encoding))
                self.assertEqual(result.returncode, 0, result.stderr)
                self.assertEqual(json.loads(result.stdout)["observation"], "publisher-receipt")

    def run_with_recorded_transport(self, options, *, version_codes=None, releases=None, bundles=None,
                                    payloads=None, raw_payloads=None, auth_failure=None, http_errors=None,
                                    stderr=None, redirects=(), connection_failure=None,
                                    credentials_path="fixture"):
        """A transport spy for method/path assertions only. No Play credentials or network."""
        from contextlib import redirect_stderr, redirect_stdout
        from io import StringIO
        import runpy
        from unittest.mock import MagicMock, patch

        self.build_file.write_text(json.dumps(self.build))
        auth = MagicMock()
        http = MagicMock()
        calls = []
        failure = FakeGoogleAuthError("private fixture details")
        if auth_failure == "credentials":
            auth.service_account.Credentials.from_service_account_info.side_effect = failure
        elif auth_failure == "private key":
            auth.service_account.Credentials.from_service_account_info.side_effect = ValueError(
                "private fixture details")

        def respond(method, url, **kwargs):
            calls.append((method, url.rsplit("/", 1)[-1]))
            if url.endswith(f"/{auth_failure}"):
                raise failure
            if url.endswith(f"/{connection_failure}"):
                raise ConnectionError(f"Connection failed for {url}")
            response = MagicMock()
            if url.endswith("/bundles"):
                default_bundle = {"sha256": self.digest, "versionCode": 7}
                data = {"bundles": [default_bundle] if bundles is None else bundles}
            elif url.endswith("/tracks/internal"):
                default = {"status": "draft", "versionCodes": ["5", "7"] if version_codes is None else version_codes}
                data = {"track": "internal", "releases": [default] if releases is None else releases}
            else:
                data = {"id": "fixture-edit"}
            endpoint = url.rsplit("/", 1)[-1]
            response.status_code = (http_errors or {}).get(endpoint, 200)
            if endpoint in redirects and kwargs.get("allow_redirects", True):
                # Simulate Requests returning a successful response from the redirect target.
                response.status_code = 200
            if response.status_code >= 400:
                # Requests HTTPError inherits OSError and includes the request URL.
                response.raise_for_status.side_effect = OSError(f"{response.status_code} for url: {url}")
            raw = (raw_payloads or {}).get(endpoint)
            if raw is None:
                raw = json.dumps((payloads or {}).get(endpoint, data))
            response.content = raw.encode("utf-8") if isinstance(raw, str) else raw
            # Model Requests' JSON fallback, which decodes response.text with replacement.
            response.json.side_effect = lambda **kwargs: json.loads(
                response.content.decode("utf-8", errors="replace"), **kwargs)
            return response

        transport = http.AuthorizedSession.return_value.__enter__.return_value
        transport.request.side_effect = respond
        transport.get.side_effect = lambda url, **kw: respond("GET", url, **kw)
        from types import SimpleNamespace

        modules = {"google.oauth2": auth, "google.auth.transport.requests": http,
                   "google.auth.exceptions": SimpleNamespace(GoogleAuthError=FakeGoogleAuthError)}
        stdout = StringIO()
        environment = os.environ.copy()
        environment.pop("GOOGLE_APPLICATION_CREDENTIALS", None)
        if credentials_path is not None:
            if credentials_path == "fixture":
                default_path = self.root / "service-account-fixture.json"
                default_path.write_text(json.dumps({"private_key": "fixture-key"}), encoding="utf-8")
                credentials_path = str(default_path)
            environment["GOOGLE_APPLICATION_CREDENTIALS"] = credentials_path
        with patch.dict(sys.modules, modules), patch.dict(os.environ, environment, clear=True), \
             patch.object(sys, "argv", [str(SCRIPT), "--aab", str(self.aab), *options]), \
             redirect_stdout(stdout), redirect_stderr(stderr if stderr is not None else StringIO()):
            try:
                runpy.run_path(str(SCRIPT), run_name="__main__")
            except SystemExit as exc:
                return exc.code, calls, stdout.getvalue()
        return 0, calls, stdout.getvalue()

    def test_legacy_call_cannot_attribute_an_arbitrary_sha_or_replace_an_edit(self):
        code, calls, output = self.run_with_recorded_transport(["--source-sha", "b" * 40])
        self.assertEqual(calls, [])
        self.assertNotEqual(code, 0)
        self.assertEqual(output, "")

    def test_edit_snapshot_only_uses_two_reads(self):
        code, calls, output = self.run_with_recorded_transport([
            "--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"])
        self.assertEqual(code, 0)
        self.assertEqual(calls, [("GET", "bundles"), ("GET", "internal")])
        report = json.loads(output)
        self.assertEqual(report["observation"], "edit-snapshot")
        self.assertEqual(report["releases"], [{"status": "draft", "versionCodes": ["7"]}])

    def test_edit_readback_explains_missing_credentials_configuration(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for path in (None, ""):
            with self.subTest(credentials_path=path):
                errors = StringIO()
                result = self.run_with_recorded_transport(options, credentials_path=path, stderr=errors)
                self.assertEqual(result, (1, [], ""))
                self.assertEqual(errors.getvalue(), "Play readback failed: Set GOOGLE_APPLICATION_CREDENTIALS "
                                 "to the service account JSON file for Google Play edit readback\n")

    def test_edit_readback_reports_unreadable_credentials_without_the_path(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for path in (self.root / "missing-service-account.json", self.root):
            with self.subTest(path=path.name):
                errors = StringIO()
                result = self.run_with_recorded_transport(options, credentials_path=str(path), stderr=errors)
                self.assertEqual(result, (1, [], ""))
                self.assertIn("Play readback failed: Could not read the service account JSON file "
                              "set by GOOGLE_APPLICATION_CREDENTIALS", errors.getvalue())
                self.assertNotIn(str(path), errors.getvalue())

    def test_edit_readback_reports_malformed_credentials_without_details(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        path = self.root / "private-service-account.json"
        for label, contents in (
                ("invalid JSON", b'{"fixture":'),
                ("invalid UTF-8", bytes([255])),
                ("duplicate field", b'{"fixture": "first", "fixture": "second"}'),
                ("non-JSON constant", b'{"fixture": NaN}'),
                ("unpaired surrogate in a value", br'{"private_key": "fixture-key", "extra": ["\ud800"]}'),
                ("unpaired surrogate in a key", br'{"private_key": "fixture-key", "extra": {"\udfff": 1}}'),
                ("decoder recursion limit", b"[" * (sys.getrecursionlimit() * 2))):
            with self.subTest(case=label):
                path.write_bytes(contents)
                errors = StringIO()
                result = self.run_with_recorded_transport(options, credentials_path=str(path), stderr=errors)
                self.assertEqual(result, (1, [], ""))
                self.assertEqual(errors.getvalue(),
                                 "Play readback failed: Invalid service account JSON in the file set by "
                                 "GOOGLE_APPLICATION_CREDENTIALS\n")

    def test_edit_readback_accepts_paired_surrogates_in_credentials(self):
        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        path = self.root / "service-account.json"
        path.write_bytes(br'{"private_key": "fixture-key", "extra": {"\ud83d\ude80": "\ud83d\ude80"}}')
        code, calls, output = self.run_with_recorded_transport(options, credentials_path=str(path))
        self.assertEqual((code, calls), (0, [("GET", "bundles"), ("GET", "internal")]))
        self.assertEqual(json.loads(output)["observation"], "edit-snapshot")

    def test_edit_readback_rejects_non_object_credentials_before_transport(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        path = self.root / "private-service-account.json"
        for payload in (None, [], 42, "fixture value", True):
            with self.subTest(payload=payload):
                path.write_text(json.dumps(payload), encoding="utf-8")
                errors = StringIO()
                result = self.run_with_recorded_transport(options, credentials_path=str(path), stderr=errors)
                self.assertEqual(result, (1, [], ""))
                self.assertEqual(errors.getvalue(),
                                 "Play readback failed: Invalid service account JSON in the file set by "
                                 "GOOGLE_APPLICATION_CREDENTIALS\n")

    def test_http_errors_report_the_step_without_exposing_the_edit_id(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "private-edit"]
        for endpoint, step, status, calls in (
                ("bundles", "bundles", 404, [("GET", "bundles")]),
                ("internal", "internal track", 503, [("GET", "bundles"), ("GET", "internal")])):
            with self.subTest(endpoint=endpoint):
                errors = StringIO()
                self.assertEqual(self.run_with_recorded_transport(
                    options, http_errors={endpoint: status}, stderr=errors), (1, calls, ""))
                self.assertEqual(errors.getvalue(),
                                 f"Play readback failed: Google Play {step} request failed (HTTP {status})\n")

    def test_connection_errors_report_the_step_without_exposing_the_edit_url(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "private-edit"]
        for endpoint, step, calls in (
                ("bundles", "bundles", [("GET", "bundles")]),
                ("internal", "internal track", [("GET", "bundles"), ("GET", "internal")])):
            with self.subTest(endpoint=endpoint):
                errors = StringIO()
                result = self.run_with_recorded_transport(options, connection_failure=endpoint, stderr=errors)
                self.assertEqual(result, (1, calls, ""))
                self.assertEqual(errors.getvalue(),
                                 f"Play readback failed: Google Play {step} request failed (network error)\n")

    def test_edit_snapshot_rejects_unsuccessful_http_responses_with_matching_json(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "private-edit"]
        for endpoint, step, calls in (
                ("bundles", "bundles", [("GET", "bundles")]),
                ("internal", "internal track", [("GET", "bundles"), ("GET", "internal")])):
            for status, redirects in ((302, (endpoint,)), (304, ())):
                with self.subTest(endpoint=endpoint, status=status):
                    errors = StringIO()
                    result = self.run_with_recorded_transport(
                        options, http_errors={endpoint: status}, stderr=errors, redirects=redirects)
                    self.assertEqual(result, (1, calls, ""))
                    self.assertEqual(errors.getvalue(),
                                     f"Play readback failed: Google Play {step} request failed (HTTP {status})\n")

    def test_edit_snapshot_rejects_partial_http_responses_with_matching_json(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for endpoint, step, calls in (
                ("bundles", "bundles", [("GET", "bundles")]),
                ("internal", "internal track", [("GET", "bundles"), ("GET", "internal")])):
            with self.subTest(endpoint=endpoint):
                errors = StringIO()
                result = self.run_with_recorded_transport(options, http_errors={endpoint: 206}, stderr=errors)
                self.assertEqual(result, (1, calls, ""))
                self.assertEqual(errors.getvalue(),
                                 f"Play readback failed: Google Play {step} request failed (HTTP 206)\n")

    def test_edit_snapshot_rejects_accepted_but_unfinished_requests(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for endpoint, step, calls in (
                ("bundles", "bundles", [("GET", "bundles")]),
                ("internal", "internal track", [("GET", "bundles"), ("GET", "internal")])):
            with self.subTest(endpoint=endpoint):
                errors = StringIO()
                result = self.run_with_recorded_transport(options, http_errors={endpoint: 202}, stderr=errors)
                self.assertEqual(result, (1, calls, ""))
                self.assertEqual(errors.getvalue(),
                                 f"Play readback failed: Google Play {step} request failed (HTTP 202)\n")

    def test_edit_snapshot_requires_http_ok_for_both_reads(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for endpoint, step, calls in (
                ("bundles", "bundles", [("GET", "bundles")]),
                ("internal", "internal track", [("GET", "bundles"), ("GET", "internal")])):
            for status in (201, 203):
                with self.subTest(endpoint=endpoint, status=status):
                    errors = StringIO()
                    result = self.run_with_recorded_transport(
                        options, http_errors={endpoint: status}, stderr=errors)
                    self.assertEqual(result, (1, calls, ""))
                    self.assertEqual(errors.getvalue(),
                                     f"Play readback failed: Google Play {step} request failed (HTTP {status})\n")

    def test_reports_excessive_nesting_in_edit_responses(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        raw = "[" * (sys.getrecursionlimit() * 2) + "0" + "]" * (sys.getrecursionlimit() * 2)
        for endpoint, calls in (
                ("bundles", [("GET", "bundles")]),
                ("internal", [("GET", "bundles"), ("GET", "internal")])):
            with self.subTest(endpoint=endpoint):
                errors = StringIO()
                result = self.run_with_recorded_transport(options, raw_payloads={endpoint: raw}, stderr=errors)
                self.assertEqual(result, (1, calls, ""))
                self.assertTrue(errors.getvalue().startswith("Play readback failed:"), errors.getvalue())
                self.assertNotIn("Traceback", errors.getvalue())

    def test_malformed_edit_json_identifies_the_failed_step(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for endpoint, step, calls in (
                ("bundles", "bundles", [("GET", "bundles")]),
                ("internal", "internal track", [("GET", "bundles"), ("GET", "internal")])):
            with self.subTest(endpoint=endpoint):
                errors = StringIO()
                result = self.run_with_recorded_transport(
                    options, raw_payloads={endpoint: "<html>temporarily unavailable</html>"}, stderr=errors)
                self.assertEqual(result, (1, calls, ""))
                self.assertIn(f"Google Play {step} JSON is invalid:", errors.getvalue())
                self.assertIn("line 1", errors.getvalue())
                self.assertNotIn("<html>", errors.getvalue())

    def test_edit_snapshot_rejects_unpaired_surrogates_without_producing_evidence(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        cases = (
            ("bundles", "bundles", {"bundles": [{"sha256": self.digest, "versionCode": 7}]},
             [("GET", "bundles")]),
            ("internal", "internal track",
             {"track": "internal", "releases": [{"status": "draft", "versionCodes": ["7"]}]},
             [("GET", "bundles"), ("GET", "internal")]),
        )
        for endpoint, step, valid, calls in cases:
            for metadata in ({"metadata": ["\ud800"]}, {"metadata": {"\udfff": "value"}}):
                with self.subTest(endpoint=endpoint, metadata=metadata):
                    errors = StringIO()
                    result = self.run_with_recorded_transport(
                        options, payloads={endpoint: {**valid, **metadata}}, stderr=errors)
                    self.assertEqual(result, (1, calls, ""))
                    self.assertEqual(errors.getvalue(),
                                     f"Play readback failed: Google Play {step} JSON contains "
                                     "an unpaired Unicode surrogate\n")

        payloads = {endpoint: {**valid, "metadata": ["\U0001f680"]} for endpoint, _, valid, _ in cases}
        code, calls, output = self.run_with_recorded_transport(options, payloads=payloads)
        self.assertEqual(code, 0)
        self.assertEqual(calls, [("GET", "bundles"), ("GET", "internal")])
        self.assertEqual(json.loads(output)["observation"], "edit-snapshot")

    def test_edit_snapshot_rejects_invalid_utf8_without_producing_evidence(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        bundle = {"bundles": [{"sha256": self.digest, "versionCode": 7}]}
        track = {"track": "internal", "releases": [{"status": "draft", "versionCodes": ["7"]}]}
        for endpoint, payload, step, calls in (
            ("bundles", bundle, "bundles", [("GET", "bundles")]),
            ("internal", track, "internal track", [("GET", "bundles"), ("GET", "internal")]),
        ):
            with self.subTest(endpoint=endpoint):
                stderr = StringIO()
                raw = json.dumps(payload)[:-1].encode("utf-8") + b', "extra": "\xff"}'
                result = self.run_with_recorded_transport(options, raw_payloads={endpoint: raw}, stderr=stderr)
                self.assertEqual(result, (1, calls, ""))
                self.assertIn(f"Google Play {step} JSON is not valid UTF-8", stderr.getvalue())

    def test_edit_snapshot_accepts_valid_utf8_and_an_optional_bom(self):
        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        bundle = {"bundles": [{"sha256": self.digest, "versionCode": 7}], "extra": "Grüße"}
        track = {"track": "internal", "releases": [{"status": "draft", "versionCodes": ["7"]}]}
        code, calls, output = self.run_with_recorded_transport(options, raw_payloads={
            "bundles": json.dumps(bundle, ensure_ascii=False).encode("utf-8"),
            "internal": json.dumps(track).encode("utf-8-sig"),
        })
        self.assertEqual((code, calls), (0, [("GET", "bundles"), ("GET", "internal")]))
        self.assertEqual(json.loads(output)["bundleSha256"], self.digest)

    def test_edit_snapshot_requires_exact_version_in_a_list(self):
        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for invalid in ("17", "7", {"7": True}, ["17"]):
            with self.subTest(version_codes=invalid):
                code, calls, output = self.run_with_recorded_transport(options, version_codes=invalid)
                self.assertEqual(calls, [("GET", "bundles"), ("GET", "internal")])
                self.assertEqual(code, 1)
                self.assertEqual(output, "")

    def test_edit_snapshot_rejects_malformed_lists_even_with_the_expected_version(self):
        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for invalid_code in (8, None, {"versionCode": "8"}, "missing", " 8", "８"):
            with self.subTest(invalid_code=invalid_code):
                code, calls, output = self.run_with_recorded_transport(
                    options, version_codes=["7", invalid_code])
                self.assertEqual(calls, [("GET", "bundles"), ("GET", "internal")])
                self.assertEqual(code, 1)
                self.assertEqual(output, "")

    def test_edit_snapshot_ignores_invalid_rows_before_a_valid_release(self):
        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for row in (None, "release", {"versionCodes": ["7"]},
                    {"status": ["completed"], "versionCodes": ["7"]}):
            with self.subTest(row=row):
                good = {"status": "completed", "versionCodes": ["7"]}
                code, calls, output = self.run_with_recorded_transport(options, releases=[row, good])
                self.assertEqual(calls, [("GET", "bundles"), ("GET", "internal")])
                self.assertEqual(code, 0)
                self.assertEqual(json.loads(output)["releases"], [good])

    def test_edit_snapshot_does_not_accept_invalid_rows_as_evidence(self):
        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        rows = [{"versionCodes": ["7"]}, {"status": ["completed"], "versionCodes": ["7"]}]
        code, _, output = self.run_with_recorded_transport(options, releases=rows)
        self.assertEqual(code, 1)
        self.assertEqual(output, "")

    def test_edit_snapshot_ignores_invalid_rows_before_exact_bundle(self):
        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        good = {"sha256": self.digest.upper(), "versionCode": 7}
        for row in (None, {"sha256": None, "versionCode": 7}, {"sha256": self.digest},
                    {"sha256": self.digest, "versionCode": 8}):
            with self.subTest(row=row):
                code, calls, output = self.run_with_recorded_transport(options, bundles=[row, good])
                self.assertEqual(code, 0)
                self.assertEqual(calls, [("GET", "bundles"), ("GET", "internal")])
                self.assertEqual(json.loads(output)["bundleSha256"], self.digest)

    def test_edit_snapshot_rejects_conflicting_digests_for_the_target_version(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        good = {"sha256": self.digest, "versionCode": 7}
        conflict = {"sha256": "f" * 64, "versionCode": "7"}
        for rows in ([good, conflict], [conflict, good]):
            with self.subTest(rows=rows):
                stderr = StringIO()
                code, calls, output = self.run_with_recorded_transport(options, bundles=rows, stderr=stderr)
                self.assertEqual((code, calls, output), (1, [("GET", "bundles")], ""))
                self.assertIn("Conflicting Google Play bundle digests for the expected version", stderr.getvalue())

    def test_edit_snapshot_accepts_repeated_rows_with_the_same_digest(self):
        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        rows = [{"sha256": self.digest, "versionCode": 7},
                {"sha256": self.digest.upper(), "versionCode": "7"}]
        code, calls, output = self.run_with_recorded_transport(options, bundles=rows)
        self.assertEqual((code, calls), (0, [("GET", "bundles"), ("GET", "internal")]))
        self.assertEqual(json.loads(output)["bundleSha256"], self.digest)

    def test_edit_snapshot_requires_digest_and_version_on_the_same_bundle(self):
        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        rows = [{"sha256": self.digest, "versionCode": 8}, {"sha256": "f" * 64, "versionCode": 7},
                {"sha256": self.digest, "versionCode": 7.0}]
        code, calls, output = self.run_with_recorded_transport(options, bundles=rows)
        self.assertEqual(code, 1)
        self.assertEqual(calls, [("GET", "bundles")])
        self.assertEqual(output, "")


    def test_edit_snapshot_reports_invalid_response_shapes_without_a_traceback(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for endpoint, field in (("bundles", "bundles"), ("internal", "releases")):
            expected_calls = [("GET", "bundles")]
            if endpoint == "internal":
                expected_calls.append(("GET", "internal"))
            for payload in (None, [], {field: None, "track": "internal"},
                            {field: {"unexpected": []}, "track": "internal"}):
                with self.subTest(endpoint=endpoint, payload=payload):
                    stderr = StringIO()
                    code, calls, output = self.run_with_recorded_transport(
                        options, payloads={endpoint: payload}, stderr=stderr)
                    self.assertEqual(code, 1)
                    self.assertEqual(calls, expected_calls)
                    self.assertEqual(output, "")
                    self.assertIn(f"Invalid Google Play {field} response", stderr.getvalue())
                    self.assertNotIn("Traceback", stderr.getvalue())

    def test_edit_snapshot_rejects_conflicting_fields_in_live_responses(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        bundle = '{"bundles":[{"sha256":"%s","versionCode":8,"versionCode":7}]}' % self.digest
        track = '{"track":"alpha","track":"internal","releases":[{"status":"completed","versionCodes":["7"]}]}'
        for endpoint, payload, field, expected_calls in (
            ("bundles", bundle, "versionCode", [("GET", "bundles")]),
            ("internal", track, "track", [("GET", "bundles"), ("GET", "internal")]),
        ):
            with self.subTest(endpoint=endpoint):
                stderr = StringIO()
                code, calls, output = self.run_with_recorded_transport(
                    options, raw_payloads={endpoint: payload}, stderr=stderr)
                self.assertEqual((code, output), (1, ""))
                self.assertEqual(calls, expected_calls)
                self.assertIn(f"Duplicate JSON field {field!r}", stderr.getvalue())

    def test_edit_snapshot_rejects_non_json_numbers_in_responses(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        bundle = {"bundles": [{"sha256": self.digest, "versionCode": 7}]}
        track = {"track": "internal", "releases": [{"status": "draft", "versionCodes": ["7"]}]}
        for endpoint, payload, expected_calls in (
            ("bundles", bundle, [("GET", "bundles")]),
            ("internal", track, [("GET", "bundles"), ("GET", "internal")]),
        ):
            for token in ("NaN", "Infinity", "-Infinity"):
                with self.subTest(endpoint=endpoint, token=token):
                    raw = json.dumps(payload)[:-1] + f', "extra": {token}' + "}"
                    stderr = StringIO()
                    code, calls, output = self.run_with_recorded_transport(
                        options, raw_payloads={endpoint: raw}, stderr=stderr)
                    self.assertEqual((code, output), (1, ""))
                    self.assertEqual(calls, expected_calls)
                    self.assertIn(f"Invalid JSON constant {token!r}", stderr.getvalue())

    def test_edit_snapshot_rejects_non_string_private_keys_before_transport(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        credentials = self.root / "malformed-key.json"
        for key in (None, 123, False, [], {"value": "private fixture details"}):
            with self.subTest(key_type=type(key).__name__):
                credentials.write_text(json.dumps({"private_key": key}), encoding="utf-8")
                stderr = StringIO()
                code, calls, output = self.run_with_recorded_transport(
                    options, credentials_path=str(credentials), stderr=stderr)
                self.assertEqual((code, calls, output), (1, [], ""))
                self.assertEqual(stderr.getvalue(),
                                 "Play readback failed: Google Play authentication or transport failed\n")

    def test_edit_snapshot_reports_google_auth_failures_without_raw_details(self):
        from io import StringIO

        options = ["--source-sha", SHA, "--build-receipt", str(self.build_file), "--edit-id", "fixture-edit"]
        for stage, expected_calls in (("credentials", []), ("private key", []),
                                      ("bundles", [("GET", "bundles")]),
                                      ("internal", [("GET", "bundles"), ("GET", "internal")])):
            with self.subTest(stage=stage):
                stderr = StringIO()
                code, calls, output = self.run_with_recorded_transport(
                    options, auth_failure=stage, stderr=stderr)
                self.assertEqual((code, output), (1, ""))
                self.assertEqual(calls, expected_calls)
                self.assertEqual(stderr.getvalue(),
                                 "Play readback failed: Google Play authentication or transport failed\n")
