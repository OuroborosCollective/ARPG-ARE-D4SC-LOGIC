"""Artifact-parser unit tests using labelled fixtures, NOT Unity or Steam evidence."""

import copy
import hashlib
import json
from pathlib import Path
import struct
import tempfile
import unittest
import zipfile

from scripts.ci import steam_playtest as steam


SHA = "a" * 40
LOCK = "b" * 64


def pe_fixture(machine=0x8664):
    """Minimal synthetic PE header; intentionally not a runnable Windows binary."""
    data = bytearray(512)
    data[:2] = b"MZ"
    struct.pack_into("<I", data, 0x3c, 0x80)
    data[0x80:0x84] = b"PE\0\0"
    struct.pack_into("<HHIIIHH", data, 0x84, machine, 1, 0, 0, 0, 240, 2)
    struct.pack_into("<H", data, 0x98, 0x20b)
    return bytes(data)


def candidate_fixture(root):
    """Files exist only inside a temporary unit-test directory."""
    candidate = root / "candidate"
    player = candidate / "player"
    for path in ("AshenCrypt.exe", "UnityPlayer.dll",
                 "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll"):
        dest = player / path
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_bytes(pe_fixture())
    for path in ("AshenCrypt_Data/globalgamemanagers",
                 "AshenCrypt_Data/Managed/AreArpg.Core.dll",
                 "AshenCrypt_Data/Managed/AreArpg.Runtime.dll"):
        dest = player / path
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_bytes(b"UNIT TEST FIXTURE - NOT A UNITY BUILD\n")
    report = {
        "schema": "ashen.windows-build.v1", "sourceSha": SHA,
        "unityVersion": "6000.6.8f1", "target": "StandaloneWindows64",
        "scriptingBackend": "Mono2x", "result": "Succeeded", "totalErrors": 0,
        "outputPath": "player/AshenCrypt.exe", "packageLockSha256": LOCK,
        "buildInputsSha256": "1" * 64, "settingsProjectionReceiptSha256": "2" * 64,
        "scenes": ["Assets/Scenes/AshenEntry.unity", "Assets/Scenes/Arena.unity",
                   "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity"],
    }
    (candidate / "build-report.json").write_text(json.dumps(report), encoding="utf-8")
    return candidate


class WindowsArtifactTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.candidate = candidate_fixture(self.root)

    def test_seal_and_independent_verify_preserve_exact_bytes_and_scope(self):
        result = steam.seal_candidate(self.candidate, SHA)
        self.assertEqual("ashen.windows-manifest.v1", result["schema"])
        self.assertFalse(result["runtimeVerified"])
        self.assertFalse(result["steamReadbackVerified"])
        self.assertEqual(6, len(result["files"]))
        self.assertEqual(result, steam.verify_candidate(self.candidate, SHA))
        exe = next(row for row in result["files"] if row["path"] == "AshenCrypt.exe")
        self.assertEqual(hashlib.sha256(pe_fixture()).hexdigest(), exe["sha256"])

    def test_wrong_source_and_invalid_revision_are_rejected(self):
        steam.seal_candidate(self.candidate, SHA)
        for revision in ("HEAD", "c" * 40):
            with self.subTest(revision=revision), self.assertRaises(ValueError):
                steam.verify_candidate(self.candidate, revision)

    def test_changed_missing_and_extra_file_are_rejected(self):
        steam.seal_candidate(self.candidate, SHA)
        file = self.candidate / "player/AshenCrypt_Data/Managed/AreArpg.Core.dll"
        original = file.read_bytes()
        file.write_bytes(original.replace(b"UNITY", b"STEAM"))
        with self.assertRaisesRegex(ValueError, "manifest"):
            steam.verify_candidate(self.candidate, SHA)
        file.unlink()
        with self.assertRaises(ValueError):
            steam.verify_candidate(self.candidate, SHA)
        file.write_bytes(original)
        extra = self.candidate / "player/AshenCrypt_Data/extra.bin"
        extra.write_bytes(b"not in the sealed build")
        with self.assertRaisesRegex(ValueError, "manifest"):
            steam.verify_candidate(self.candidate, SHA)

    def test_report_and_manifest_tampering_are_rejected(self):
        steam.seal_candidate(self.candidate, SHA)
        report = self.candidate / "build-report.json"
        original = report.read_bytes()
        report.write_bytes(original + b"\n")
        with self.assertRaisesRegex(ValueError, "manifest"):
            steam.verify_candidate(self.candidate, SHA)
        report.write_bytes(original)
        path = self.candidate / "manifest.json"
        manifest = json.loads(path.read_text())
        manifest["runtimeVerified"] = True
        path.write_text(json.dumps(manifest))
        with self.assertRaisesRegex(ValueError, "manifest"):
            steam.verify_candidate(self.candidate, SHA)

    def test_report_cannot_claim_failed_or_other_platform_build(self):
        path = self.candidate / "build-report.json"
        original = json.loads(path.read_text())
        for key, value in (("result", "Failed"), ("target", "Android"),
                           ("totalErrors", 1), ("totalErrors", False),
                           ("scriptingBackend", "IL2CPP"), ("unityVersion", "old"),
                           ("scenes", []), ("outputPath", "elsewhere.exe")):
            with self.subTest(key=key):
                row = copy.deepcopy(original)
                row[key] = value
                path.write_text(json.dumps(row))
                with self.assertRaises(ValueError):
                    steam.seal_candidate(self.candidate, SHA)

    def test_x86_and_corrupt_native_binaries_are_rejected(self):
        file = self.candidate / "player/UnityPlayer.dll"
        for data in (pe_fixture(0x14c), b"not PE", pe_fixture()[:90]):
            with self.subTest(data_length=len(data)):
                file.write_bytes(data)
                with self.assertRaisesRegex(ValueError, "PE|x64"):
                    steam.seal_candidate(self.candidate, SHA)

    def test_report_requires_private_input_provenance_digests(self):
        path = self.candidate / "build-report.json"
        original = json.loads(path.read_text(encoding="utf-8"))
        for key in ("buildInputsSha256", "settingsProjectionReceiptSha256"):
            for value in (None, "", "0" * 63, "A" * 64):
                changed = dict(original)
                changed[key] = value
                path.write_text(json.dumps(changed), encoding="utf-8")
                with self.subTest(key=key, value=value), self.assertRaisesRegex(ValueError, "provenance"):
                    steam.seal_candidate(self.candidate, SHA)
                self.assertFalse((self.candidate / "manifest.json").exists())
        path.write_text(json.dumps(original), encoding="utf-8")
        manifest = steam.seal_candidate(self.candidate, SHA)
        self.assertEqual(original["buildInputsSha256"], manifest["buildInputsSha256"])

    def test_two_scene_report_cannot_be_sealed_or_verified(self):
        path = self.candidate / "build-report.json"
        original = path.read_bytes()
        incomplete = json.loads(original)
        incomplete["scenes"] = incomplete["scenes"][:2]
        path.write_text(json.dumps(incomplete), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "scene"):
            steam.seal_candidate(self.candidate, SHA)
        self.assertFalse((self.candidate / "manifest.json").exists())

        path.write_bytes(original)
        steam.seal_candidate(self.candidate, SHA)
        sealed = (self.candidate / "manifest.json").read_bytes()
        path.write_text(json.dumps(incomplete), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "scene"):
            steam.verify_candidate(self.candidate, SHA)
        self.assertEqual(sealed, (self.candidate / "manifest.json").read_bytes())

    def test_staging_rejects_credentials_debug_and_project_material(self):
        for name in (".env", "steam_appid.txt", "upload.log", "private.key", "credentials.json",
                     "config.vdf", "Player.pdb", "source.cs", "scene.unity"):
            path = self.candidate / "player/AshenCrypt_Data" / name
            with self.subTest(name=name):
                path.write_bytes(b"fixture")
                with self.assertRaises(ValueError):
                    steam.seal_candidate(self.candidate, SHA)
                path.unlink()

    def test_mono_runtime_configuration_is_valid_player_content(self):
        path = self.candidate / "player/MonoBleedingEdge/etc/mono/config"
        path.parent.mkdir(parents=True)
        path.write_text("<configuration />", encoding="utf-8")
        result = steam.seal_candidate(self.candidate, SHA)
        self.assertIn("MonoBleedingEdge/etc/mono/config", [row["path"] for row in result["files"]])

    def test_symlink_and_windows_case_collisions_are_rejected(self):
        player = self.candidate / "player"
        link = player / "AshenCrypt_Data/linked.bin"
        link.symlink_to(player / "AshenCrypt.exe")
        with self.assertRaisesRegex(ValueError, "link|reparse"):
            steam.seal_candidate(self.candidate, SHA)
        link.unlink()
        (player / "AshenCrypt_Data/NAME.bin").write_bytes(b"a")
        (player / "AshenCrypt_Data/name.bin").write_bytes(b"b")
        with self.assertRaisesRegex(ValueError, "collision"):
            steam.seal_candidate(self.candidate, SHA)

    def test_reseal_preserves_original_manifest(self):
        steam.seal_candidate(self.candidate, SHA)
        original = (self.candidate / "manifest.json").read_bytes()
        (self.candidate / "player/AshenCrypt_Data/globalgamemanagers").write_bytes(b"changed")
        with self.assertRaises(ValueError):
            steam.seal_candidate(self.candidate, SHA)
        self.assertEqual(original, (self.candidate / "manifest.json").read_bytes())

    def test_pack_contains_only_verified_player_and_two_evidence_files(self):
        steam.seal_candidate(self.candidate, SHA)
        dest = self.root / "AshenCrypt-Windows.zip"
        result = steam.pack_candidate(self.candidate, SHA, dest)
        self.assertEqual(hashlib.sha256(dest.read_bytes()).hexdigest(), result["sha256"])
        with zipfile.ZipFile(dest) as bundle:
            self.assertIsNone(bundle.testzip())
            self.assertEqual(8, len(bundle.namelist()))
            self.assertEqual(pe_fixture(), bundle.read("AshenCrypt.exe"))
            self.assertIn("evidence/manifest.json", bundle.namelist())
        with self.assertRaises(ValueError):
            steam.pack_candidate(self.candidate, SHA, dest)
        with self.assertRaises(ValueError):
            steam.pack_candidate(self.candidate, SHA, self.candidate / "player/bad.zip")

    def test_exact_unity_directstorage_dlls_are_retained_and_checked_as_x64(self):
        for name in ("dstorage.dll", "dstoragecore.dll"):
            path = self.candidate / "player" / name
            path.write_bytes(pe_fixture(0x14c))
            with self.subTest(name=name), self.assertRaisesRegex(ValueError, "PE|x64"):
                steam.seal_candidate(self.candidate, SHA)
            path.write_bytes(pe_fixture())
        manifest = steam.seal_candidate(self.candidate, SHA)
        self.assertTrue({"dstorage.dll", "dstoragecore.dll"} <= {row["path"] for row in manifest["files"]})
        output = self.root / "directstorage-fixture.zip"
        steam.pack_candidate(self.candidate, SHA, output)
        with zipfile.ZipFile(output) as bundle:
            for name in ("dstorage.dll", "dstoragecore.dll"):
                self.assertEqual(pe_fixture(), bundle.read(name))

    def diagnostic_fixture(self):
        backup = self.candidate / "player/AshenCrypt_BackUpThisFolder_ButDontShipItWithYourGame"
        (backup / "x86_64").mkdir(parents=True)
        (backup / "x86_64/lib_burst_generated.txt").write_bytes(b"DIAGNOSTIC FIXTURE - NEVER SHIP\n")
        (backup / "empty-directory").mkdir()
        return backup

    def test_explicit_stage_preserves_diagnostics_and_binds_before_after_hashes(self):
        original_report = (self.candidate / "build-report.json").read_bytes()
        before = steam.player_inventory(self.candidate / "player")
        backup = self.diagnostic_fixture()
        with self.assertRaises(ValueError):
            steam.seal_candidate(self.candidate, SHA)
        result = steam.stage_candidate(self.candidate, SHA)
        retained = self.candidate / "nonshipping" / backup.name
        self.assertFalse(backup.exists())
        self.assertEqual(b"DIAGNOSTIC FIXTURE - NEVER SHIP\n", (retained / "x86_64/lib_burst_generated.txt").read_bytes())
        self.assertTrue((retained / "empty-directory").is_dir())
        self.assertEqual(before, steam.player_inventory(self.candidate / "player"))
        self.assertEqual(original_report, (self.candidate / "build-report.json").read_bytes())
        self.assertEqual(result["shippingBeforeSha256"], result["shippingAfterSha256"])
        self.assertEqual(result["backupBeforeSha256"], result["backupAfterSha256"])
        self.assertEqual(hashlib.sha256(Path(steam.__file__).read_bytes()).hexdigest(), result["packager"]["scriptSha256"])
        self.assertFalse(result["runtimeVerified"])
        self.assertEqual(result, steam.stage_candidate(self.candidate, SHA))
        manifest = steam.seal_candidate(self.candidate, SHA)
        self.assertEqual(steam.sha256_file(self.candidate / "staging-report.json"), manifest["stagingReportSha256"])
        with self.assertRaisesRegex(ValueError, "sealed"):
            steam.stage_candidate(self.candidate, SHA)
        output = self.root / "staged-fixture.zip"
        steam.pack_candidate(self.candidate, SHA, output)
        with zipfile.ZipFile(output) as bundle:
            self.assertIn("evidence/staging-report.json", bundle.namelist())
            self.assertIn("evidence/staging-plan.json", bundle.namelist())
            self.assertFalse(any("nonshipping" in name or "lib_burst_generated" in name for name in bundle.namelist()))
            for name in ("staging-plan.json", "staging-report.json"):
                self.assertNotIn(b"DIAGNOSTIC FIXTURE", bundle.read("evidence/" + name))
                self.assertNotIn(b"lib_burst_generated", bundle.read("evidence/" + name))

    def test_stage_refuses_unknown_player_files_before_moving_the_backup(self):
        backup = self.diagnostic_fixture()
        unexpected = self.candidate / "player/unknown.dll"
        unexpected.write_bytes(pe_fixture())
        with self.assertRaises(ValueError):
            steam.stage_candidate(self.candidate, SHA)
        self.assertTrue(backup.is_dir())
        self.assertTrue(unexpected.is_file())
        self.assertFalse((self.candidate / "nonshipping").exists())

    def test_stage_preserves_existing_archives_and_rejects_diagnostic_links(self):
        backup = self.diagnostic_fixture()
        existing = self.candidate / "nonshipping"
        existing.mkdir()
        with self.assertRaises(ValueError):
            steam.stage_candidate(self.candidate, SHA)
        self.assertTrue(backup.is_dir())
        existing.rmdir()
        pending = self.candidate / "staging-plan.json"
        pending.write_text("{}", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "incomplete"):
            steam.stage_candidate(self.candidate, SHA)
        self.assertEqual("{}", pending.read_text())
        self.assertTrue(backup.is_dir())
        pending.unlink()
        (backup / "link").symlink_to(self.candidate / "player/AshenCrypt.exe")
        with self.assertRaisesRegex(ValueError, "link|reparse"):
            steam.stage_candidate(self.candidate, SHA)
        self.assertTrue(backup.is_dir())

    def test_stage_receipt_and_preserved_diagnostics_remain_bound_after_seal(self):
        backup = self.diagnostic_fixture()
        steam.stage_candidate(self.candidate, SHA)
        steam.seal_candidate(self.candidate, SHA)
        path = self.candidate / "nonshipping" / backup.name / "x86_64/lib_burst_generated.txt"
        original = path.read_bytes()
        path.write_bytes(b"changed diagnostic fixture")
        with self.assertRaises(ValueError):
            steam.verify_candidate(self.candidate, SHA)
        path.write_bytes(original)
        receipt = self.candidate / "staging-report.json"
        data = json.loads(receipt.read_text())
        data["runtimeVerified"] = True
        receipt.write_text(json.dumps(data), encoding="utf-8")
        with self.assertRaises(ValueError):
            steam.verify_candidate(self.candidate, SHA)


class SteamReadbackPreparationTests(unittest.TestCase):
    def test_ids_reject_placeholders_booleans_and_invalid_ranges(self):
        for value in (0, -1, True, "123", 2**32, None):
            with self.subTest(value=value), self.assertRaises(ValueError):
                steam.positive_uint32(value, "app")
        self.assertEqual(123, steam.positive_uint32(123, "app"))

    def test_redaction_removes_keys_and_recursive_secret_values(self):
        secret = "TEST_SECRET_NOT_A_CREDENTIAL"
        row = {"response": {"token": "hidden", "description": "echo " + secret,
                            "items": [{"password": "hidden", "buildid": 123}]},
               secret: "reflected as a field"}
        text = json.dumps(steam.redact_response(row, secret))
        self.assertNotIn(secret, text)
        self.assertNotIn("hidden", text)
        self.assertIn("123", text)

    def test_readback_requires_real_key_before_any_request(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            candidate = candidate_fixture(root)
            steam.seal_candidate(candidate, SHA)
            config = root / "external-steam-config.json"
            config.write_text(json.dumps({"playtestAppId": 123, "windowsDepotId": 124}))
            with self.assertRaisesRegex(ValueError, "ARE_STEAM_PUBLISHER_KEY"):
                steam.capture_readback(candidate, SHA, config, 321, "public", "", root / "readback.json")
            self.assertFalse((root / "readback.json").exists())

    def test_readback_expectation_does_not_assert_remote_or_runtime_success(self):
        with tempfile.TemporaryDirectory() as folder:
            candidate = candidate_fixture(Path(folder))
            steam.seal_candidate(candidate, SHA)
            envelope = steam.readback_expectation(candidate, SHA, 123, 124, 321, "public")
            self.assertFalse(envelope["steamReadbackVerified"])
            self.assertFalse(envelope["runtimeVerified"])
            self.assertEqual(321, envelope["expectedBuildId"])
            self.assertIn("source=" + SHA, envelope["expectedDescriptionMarker"])


if __name__ == "__main__":
    unittest.main()
