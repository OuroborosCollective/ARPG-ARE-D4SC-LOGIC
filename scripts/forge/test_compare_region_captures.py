"""Parser/measurement fixtures only. None of these records is Unity run evidence."""
import hashlib
import json
import os
import shutil
import stat
import struct
import subprocess
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zlib
from pathlib import Path

from PIL import Image

from compare_region_captures import CASES, PNG_FIELDS, compare


class RegionCaptureComparisonTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.args = {"area": "muehle", "output": self.root / "review"}
        for name, digit, value in (("before", "1", 100), ("after", "2", 111)):
            directory = self.root / name
            directory.mkdir()
            identity = digit * 40 + ":" + digit * 64
            note = dict(sourceIdentity=identity, area="muehle", unity="test", device="test", placement="fixture",
                        renderApi="test", renderPipeline="test", qualityLevel="test", colorSpace="test",
                        scenePath="", sceneGuid="", simulationTick="1", socialClockTick="1", core="0" * 16,
                        width=960, height=600, pixels=576000, changed=102, repeated=50, x=1, y=2, z=3,
                        detailCameraPosition=dict(x=0, y=0, z=1), detailCameraRotation=dict(x=0, y=0, z=0, w=1),
                        detailCameraFov=53, playModeFrame=8, lodBias=1,
                        lighting=dict(ambientMode="Flat", fogMode="Linear", fogEnabled=False, sunEnabled=False,
                                      ambientLight=dict(r=0, g=0, b=0, a=1), fogColor=dict(r=0, g=0, b=0, a=1),
                                      sunColor=dict(r=0, g=0, b=0, a=1), ambientIntensity=1, fogDensity=0,
                                      fogStart=1, fogEnd=10, sunIntensity=0, sunRotation=dict(x=0, y=0, z=0, w=1)))
            for view, field in PNG_FIELDS.items():
                image = Image.new("RGB", (960, 600))
                if view == "Detail":
                    image.paste((100, 0, 0), (0, 0, 100, 1))
                    image.putpixel((15, 10), (0, 0, value))
                    image.putpixel((16, 10), (value if name == "before" else value - 1, 0, 0))
                png = directory / f"muehle-{view}.png"
                image.save(png)
                note[field] = hashlib.sha256(png.read_bytes()).hexdigest()
            self.write_receipt(directory, note)
            self.args.update({name: directory, name + "_source": identity, name + "_xml": directory / "results.xml"})

    def write_receipt(self, directory, note):
        self.write_bound_manifest(directory, json.dumps(note).encode("utf8"), note["sourceIdentity"])

    def write_bound_manifest(self, directory, data, identity):
        (directory / "muehle.json").write_bytes(data)
        root = ET.Element("test-run")
        case = ET.SubElement(root, "test-case", result="Passed",
                             fullname="AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests." + CASES["muehle"])
        digest = hashlib.sha256(data).hexdigest()
        ET.SubElement(case, "output").text = f"ASHEN_REGION_NOTE muehle {identity} {digest}\n"
        ET.ElementTree(root).write(directory / "results.xml", encoding="utf8")

    def test_roi_threshold_and_private_sheet(self):
        report = compare(**self.args, roi=(15, 10, 2, 1))
        self.assertEqual((1, 2), (report["changedPixels"], report["comparedPixels"]))
        self.assertEqual("PENDING", report["visualReview"])
        self.assertEqual(50, report["before"]["sameViewRepeatChangedPixels"])
        sheet = self.args["output"] / "comparison.png"
        self.assertEqual(report["sheetSha256"], hashlib.sha256(sheet.read_bytes()).hexdigest())

    def test_sheet_identifies_different_dirty_sources_from_the_same_commit(self):
        directory = self.args["after"]
        note = json.loads((directory / "muehle.json").read_text())
        roi = (15, 10, 2, 1)
        commit = self.args["before_source"].split(":")[0]
        sheets = []
        for last_digit in "23":
            # The Git SHA and even the 12-character diff prefixes collide.
            identity = commit + ":" + "1" * 63 + last_digit
            note["sourceIdentity"] = self.args["after_source"] = identity
            self.write_receipt(directory, note)
            self.args["output"] = self.root / f"review-{last_digit}"
            report = compare(**self.args, roi=roi)
            self.assertEqual(identity, report["after"]["sourceIdentity"])
            self.assertEqual(1, report["changedPixels"])
            with Image.open(self.args["output"] / "comparison.png") as sheet:
                panel_width = sheet.width // 3
                header = sheet.crop((panel_width, 0, panel_width * 2, 30))
                sheets.append(hashlib.sha256(header.tobytes()).hexdigest())
        self.assertNotEqual(*sheets)

    def test_invalid_roi_is_rejected_before_reading_captures(self):
        self.args["before"] = self.root / "missing-capture"
        for roi in ((-1, 0, 1, 1), (0, -1, 1, 1), (0, 0, 0, 1),
                    (0, 0, 1, 0), (959, 0, 2, 1), (0, 599, 1, 2)):
            with self.subTest(roi=roi), self.assertRaisesRegex(ValueError, "ROI outside"):
                compare(**self.args, roi=roi)
        self.assertFalse(self.args["output"].exists())

    def test_output_symlink_is_rejected_before_reading_captures(self):
        self.args["before"] = self.root / "missing-capture"
        output = self.args["output"]
        target = self.root / "missing-target"
        output.symlink_to(target, target_is_directory=True)

        with self.assertRaisesRegex(ValueError, "Choose a new output directory"):
            compare(**self.args)
        self.assertEqual(target, output.readlink())
        self.assertFalse(target.exists())

    def test_invalid_output_parent_is_rejected_before_reading_captures(self):
        self.args["before"] = self.root / "missing-capture"
        missing_parent = self.root / "missing-parent"
        file_parent = self.root / "file-parent"
        file_parent.write_text("keep", encoding="utf-8")
        for parent in (missing_parent, file_parent):
            with self.subTest(parent=parent):
                self.args["output"] = parent / "review"
                with self.assertRaisesRegex(ValueError, "Output parent must be an existing directory"):
                    compare(**self.args)
        self.assertFalse(missing_parent.exists())
        self.assertEqual("keep", file_parent.read_text(encoding="utf-8"))

    def test_comparison_directory_is_private_with_a_permissive_umask(self):
        previous_umask = os.umask(0o022)
        try:
            compare(**self.args)
        finally:
            os.umask(previous_umask)

        output = self.args["output"]
        self.assertEqual({"comparison.png", "comparison.json"}, {p.name for p in output.iterdir()})
        if os.name == "posix":
            self.assertEqual(0o700, stat.S_IMODE(output.stat().st_mode))

    def test_changed_conditions_and_swapped_revisions(self):
        directory = self.args["after"]
        note = json.loads((directory / "muehle.json").read_text())
        note["detailCameraFov"] = 52
        self.write_receipt(directory, note)
        with self.assertRaisesRegex(ValueError, "detailCameraFov"):
            compare(**self.args)
        self.args["after_source"] = self.args["before_source"]
        with self.assertRaisesRegex(ValueError, "revision"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_mismatched_capture_conditions_are_reported_before_png_reads(self):
        directory = self.args["after"]
        note = json.loads((directory / "muehle.json").read_text())
        self.write_receipt(directory, {**note, "detailCameraFov": 52})
        missing_png = self.args["before"] / "muehle-Spielkamera.png"
        missing_png.unlink()

        with self.assertRaisesRegex(ValueError, "Capture conditions differ: detailCameraFov"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

        self.write_receipt(directory, note)
        with self.assertRaises(FileNotFoundError) as error:
            compare(**self.args)
        self.assertEqual(str(missing_png), error.exception.filename)

    def test_malformed_png_digests_are_reported_before_png_reads(self):
        directory = self.args["after"]
        note = json.loads((directory / "muehle.json").read_text())
        (self.args["before"] / "muehle-Spielkamera.png").unlink()

        for field, invalid in zip(PNG_FIELDS.values(), (None, "a" * 63, "g" * 64)):
            with self.subTest(field=field):
                self.write_receipt(directory, {**note, field: invalid})
                with self.assertRaisesRegex(ValueError, f"Invalid PNG digest for {field}"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_invalid_native_pose_or_projection_has_no_receipt(self):
        invalid = (
            ("x", float("inf")),
            ("z", "3"),
            ("detailCameraPosition", dict(x=False, y=0, z=1)),
            ("detailCameraRotation", dict(x=0, y=0, z=0, w=True)),
            ("detailCameraFov", True),
            ("lodBias", True),
        )
        originals = {side: json.loads((self.args[side] / "muehle.json").read_text())
                     for side in ("before", "after")}
        for field, value in invalid:
            with self.subTest(field=field):
                for side, note in originals.items():
                    self.write_receipt(self.args[side], {**note, field: value})
                self.args["output"] = self.root / field
                with self.assertRaisesRegex(ValueError, field):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_duplicate_manifest_fields_have_no_receipt(self):
        directory = self.args["before"]
        original = (directory / "muehle.json").read_bytes()
        for field, prefix, replacement in (
            ("sourceIdentity", b'{', b'{"sourceIdentity":"different revision",'),
            ("sunEnabled", b'"sunEnabled": false', b'"sunEnabled": true, "sunEnabled": false'),
        ):
            with self.subTest(field=field):
                self.assertIn(prefix, original)
                self.write_bound_manifest(directory, original.replace(prefix, replacement, 1),
                                          self.args["before_source"])
                self.args["output"] = self.root / field
                with self.assertRaisesRegex(ValueError, f"Duplicate manifest field: {field}"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_non_object_manifest_fails_with_a_cli_diagnostic(self):
        args = self.args
        for data in (b"[]", b"null", b'"manifest"'):
            with self.subTest(data=data):
                self.write_bound_manifest(args["before"], data, args["before_source"])
                result = subprocess.run([
                    sys.executable, str(Path(__file__).with_name("compare_region_captures.py")),
                    args["area"], str(args["before"]), str(args["after"]),
                    "--before-source", args["before_source"], "--after-source", args["after_source"],
                    "--before-xml", str(args["before_xml"]), "--after-xml", str(args["after_xml"]),
                    "--output", str(args["output"]),
                ], capture_output=True, text=True, check=False)
                self.assertEqual(1, result.returncode, result.stderr)
                self.assertIn("Region comparison failed: Expected a JSON object in capture manifest",
                              result.stderr)
                self.assertIn(str(args["before"] / "muehle.json"), result.stderr)
                self.assertNotIn("Traceback", result.stderr)
                self.assertFalse(args["output"].exists())

    def test_missing_manifest_fields_name_the_capture_in_the_cli(self):
        args = self.args
        manifest = args["after"] / "muehle.json"
        note = json.loads(manifest.read_text())
        for field in ("lighting", "playModeFrame", "detailPngSha256"):
            del note[field]
        self.write_receipt(args["after"], note)
        result = subprocess.run([
            sys.executable, str(Path(__file__).with_name("compare_region_captures.py")),
            args["area"], str(args["before"]), str(args["after"]),
            "--before-source", args["before_source"], "--after-source", args["after_source"],
            "--before-xml", str(args["before_xml"]), "--after-xml", str(args["after_xml"]),
            "--output", str(args["output"]),
        ], capture_output=True, text=True, check=False)
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn(f"Missing fields in capture manifest {manifest}: detailPngSha256, lighting, playModeFrame",
                      result.stderr)
        self.assertNotIn("Traceback", result.stderr)
        self.assertFalse(args["output"].exists())

    def test_unreadable_manifest_fails_with_a_cli_diagnostic(self):
        args = self.args
        manifest = args["before"] / "muehle.json"
        cases = {
            "truncated JSON": b'{"area":',
            "invalid UTF-8": b'{"area":"\xff"}',
            "JSON nested past the decoder limit": b'{"lighting":' + b"[" * 200_000 + b"0" + b"]" * 200_000 + b"}",
        }
        for case, data in cases.items():
            with self.subTest(case=case):
                self.write_bound_manifest(args["before"], data, args["before_source"])
                result = subprocess.run([
                    sys.executable, str(Path(__file__).with_name("compare_region_captures.py")),
                    args["area"], str(args["before"]), str(args["after"]),
                    "--before-source", args["before_source"], "--after-source", args["after_source"],
                    "--before-xml", str(args["before_xml"]), "--after-xml", str(args["after_xml"]),
                    "--output", str(args["output"]),
                ], capture_output=True, text=True, check=False)
                self.assertEqual(1, result.returncode, result.stderr)
                self.assertIn(f"Region comparison failed: Cannot parse capture manifest {manifest}:", result.stderr)
                self.assertNotIn("Traceback", result.stderr)
                self.assertFalse(args["output"].exists())

    def test_unknown_nunit_encoding_fails_with_a_cli_diagnostic(self):
        args = self.args
        args["before_xml"].write_bytes(
            b'<?xml version="1.0" encoding="unknown-encoding"?>' + args["before_xml"].read_bytes()
        )
        result = subprocess.run([
            sys.executable, str(Path(__file__).with_name("compare_region_captures.py")),
            args["area"], str(args["before"]), str(args["after"]),
            "--before-source", args["before_source"], "--after-source", args["after_source"],
            "--before-xml", str(args["before_xml"]), "--after-xml", str(args["after_xml"]),
            "--output", str(args["output"]),
        ], capture_output=True, text=True, check=False)
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn("Region comparison failed: Cannot parse NUnit XML", result.stderr)
        self.assertIn(str(args["before_xml"]), result.stderr)
        self.assertIn("unknown-encoding", result.stderr)
        self.assertNotIn("Traceback", result.stderr)
        self.assertFalse(args["output"].exists())

    def test_matching_invalid_scene_identity_has_no_receipt(self):
        originals = {side: json.loads((self.args[side] / "muehle.json").read_text())
                     for side in ("before", "after")}
        for index, (field, values) in enumerate((
            ("scenePath", {"scenePath": None}),
            ("sceneGuid", {"sceneGuid": 123}),
            ("sceneGuid", {"scenePath": "Assets/Scenes/Journey.unity", "sceneGuid": "not-a-guid"}),
            ("sceneGuid", {"sceneGuid": "a" * 32}),
        )):
            with self.subTest(values=values):
                for side, note in originals.items():
                    self.write_receipt(self.args[side], {**note, **values})
                self.args["output"] = self.root / f"review-{index}"
                with self.assertRaisesRegex(ValueError, field):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_named_scene_with_and_without_editor_guid(self):
        originals = {side: json.loads((self.args[side] / "muehle.json").read_text())
                     for side in ("before", "after")}
        for index, guid in enumerate(("", "a" * 32)):
            with self.subTest(guid=guid):
                for side, note in originals.items():
                    self.write_receipt(self.args[side], {**note, "scenePath": "Assets/Scenes/Journey.unity",
                                                        "sceneGuid": guid})
                self.args["output"] = self.root / f"review-{index}"
                report = compare(**self.args)
                self.assertEqual(guid, report["captureConfig"]["sceneGuid"])

    def test_native_dimensions_and_pixel_counts_reject_json_floats(self):
        directory = self.args["after"]
        original = json.loads((directory / "muehle.json").read_text())
        for field in ("width", "height", "pixels", "changed"):
            with self.subTest(field=field):
                self.write_receipt(directory, {**original, field: float(original[field])})
                self.args["output"] = self.root / field
                with self.assertRaisesRegex(ValueError, field):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_capture_clocks_match_native_unsigned_decimal_format(self):
        originals = {side: json.loads((self.args[side] / "muehle.json").read_text())
                     for side in ("before", "after")}
        for field in ("simulationTick", "socialClockTick"):
            for value in ("01", "18446744073709551616", 1):
                with self.subTest(field=field, value=value):
                    for side, note in originals.items():
                        self.write_receipt(self.args[side], {**note, field: value})
                    self.args["output"] = self.root / f"invalid-{field}-{type(value).__name__}-{value}"
                    with self.assertRaisesRegex(ValueError, field):
                        compare(**self.args)
                    self.assertFalse(self.args["output"].exists())

        for side, note in originals.items():
            self.write_receipt(self.args[side], {**note, "simulationTick": "18446744073709551615",
                                               "socialClockTick": "0"})
        self.args["output"] = self.root / "valid-clock-boundaries"
        report = compare(**self.args)
        self.assertEqual("18446744073709551615", report["captureConfig"]["simulationTick"])
        self.assertEqual("0", report["captureConfig"]["socialClockTick"])

    def test_matching_non_string_world_checksums_have_no_receipt(self):
        originals = {side: json.loads((self.args[side] / "muehle.json").read_text())
                     for side in ("before", "after")}
        for index, value in enumerate((None, 0, ["0" * 16])):
            with self.subTest(value=value):
                for side, note in originals.items():
                    self.write_receipt(self.args[side], {**note, "core": value})
                self.args["output"] = self.root / f"invalid-core-{index}"
                with self.assertRaisesRegex(ValueError, "Invalid native world identity"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

        for side, note in originals.items():
            self.write_receipt(self.args[side], {**note, "core": "FEDCBA9876543210"})
        self.args["output"] = self.root / "valid-core"
        self.assertEqual("FEDCBA9876543210", compare(**self.args)["captureConfig"]["core"])

    def test_apng_is_not_a_native_single_frame_capture(self):
        directory = self.args["before"]
        note = json.loads((directory / "muehle.json").read_text())
        path = directory / "muehle-Detail.png"
        with Image.open(path) as image:
            first_frame = image.copy()
        second_frame = Image.new("RGB", first_frame.size, (255, 0, 0))
        for default_image in (False, True):
            with self.subTest(default_image=default_image):
                first_frame.save(path, save_all=True, append_images=[second_frame], duration=100,
                                 default_image=default_image)
                with Image.open(path) as image:
                    self.assertEqual("image/apng", image.get_format_mimetype())
                self.write_receipt(directory, {
                    **note, PNG_FIELDS["Detail"]: hashlib.sha256(path.read_bytes()).hexdigest(),
                })
                self.args["output"] = self.root / f"apng-{default_image}"
                with self.assertRaisesRegex(ValueError, "Unexpected Unity RGB24 PNG: Detail"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_png_with_animation_control_after_image_data_has_no_receipt(self):
        directory = self.args["before"]
        path = directory / "muehle-Spielkamera.png"
        png = path.read_bytes()
        # Pillow identifies the format before reaching a misplaced animation header.
        payload = b"acTL" + struct.pack(">II", 2, 0)
        chunk = struct.pack(">I", 8) + payload + struct.pack(">I", zlib.crc32(payload))
        png = png[:-12] + chunk + png[-12:]
        path.write_bytes(png)
        note = json.loads((directory / "muehle.json").read_text())
        self.write_receipt(directory, {**note, PNG_FIELDS["Spielkamera"]: hashlib.sha256(png).hexdigest()})

        with self.assertRaisesRegex(ValueError, "Invalid Unity PNG: Spielkamera.*animation"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_rgb_png_with_transparency_is_not_a_native_rgb24_capture(self):
        directory = self.args["before"]
        note = json.loads((directory / "muehle.json").read_text())
        for view, field in PNG_FIELDS.items():
            with self.subTest(view=view):
                path = directory / f"muehle-{view}.png"
                original = path.read_bytes()
                with Image.open(path) as image:
                    rgb = image.copy()
                rgb.save(path, transparency=rgb.getpixel((0, 0)))
                with Image.open(path) as image:
                    self.assertEqual("RGB", image.mode)
                    self.assertEqual(0, image.convert("RGBA").getpixel((0, 0))[3])
                self.write_receipt(directory, {**note, field: hashlib.sha256(path.read_bytes()).hexdigest()})
                self.args["output"] = self.root / view
                try:
                    with self.assertRaisesRegex(ValueError, f"Invalid Unity PNG: {view}.*transparency"):
                        compare(**self.args)
                    self.assertFalse(self.args["output"].exists())
                finally:
                    path.write_bytes(original)

    def test_modified_or_unbound_picture_is_rejected(self):
        directory = self.args["before"]
        manifest = directory / "muehle.json"
        original = manifest.read_bytes()
        manifest.write_bytes(original + b" ")
        with self.assertRaisesRegex(ValueError, "does not bind"):
            compare(**self.args)
        manifest.write_bytes(original)
        (directory / "muehle-Bestand.png").write_bytes(b"replaced")
        with self.assertRaisesRegex(ValueError, "digest mismatch"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_sixteen_bit_rgb_is_not_a_native_rgb24_capture(self):
        def chunk(kind, payload):
            return (struct.pack(">I", len(payload)) + kind + payload
                    + struct.pack(">I", zlib.crc32(kind + payload)))

        directory = self.args["before"]
        path = directory / "muehle-Spielkamera.png"
        # A valid truecolor PNG with 16 bits per channel. Pillow exposes it as RGB.
        ihdr = struct.pack(">IIBBBBB", 960, 600, 16, 2, 0, 0, 0)
        rows = (b"\0" + b"\x12\x34" * (960 * 3)) * 600
        png = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr)
               + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b""))
        path.write_bytes(png)
        with Image.open(path) as image:
            self.assertEqual("RGB", image.mode)
            self.assertEqual((18, 18, 18), image.getpixel((0, 0)))
        note = json.loads((directory / "muehle.json").read_text())
        note[PNG_FIELDS["Spielkamera"]] = hashlib.sha256(png).hexdigest()
        self.write_receipt(directory, note)

        with self.assertRaisesRegex(ValueError, "Unexpected Unity RGB24 PNG: Spielkamera"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_corrupt_image_data_checksum_has_no_receipt(self):
        directory = self.args["before"]
        path = directory / "muehle-Spielkamera.png"
        png = bytearray(path.read_bytes())
        chunk_type = png.index(b"IDAT")
        length = int.from_bytes(png[chunk_type - 4:chunk_type], "big")
        png[chunk_type + 4 + length] ^= 1  # Change the chunk CRC, leaving the pixels intact.
        path.write_bytes(png)
        note = json.loads((directory / "muehle.json").read_text())
        note[PNG_FIELDS["Spielkamera"]] = hashlib.sha256(png).hexdigest()
        self.write_receipt(directory, note)

        with self.assertRaisesRegex(ValueError, "Invalid Unity PNG: Spielkamera"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_png_image_data_requires_complete_zlib_stream(self):
        directory = self.args["before"]
        path = directory / "muehle-Spielkamera.png"
        png = path.read_bytes()
        size = int.from_bytes(png[33:37], "big")
        self.assertEqual(b"IDAT", png[37:41])
        self.assertEqual(b"IEND", png[49 + size:53 + size])
        # Remove the Zlib checksum, then write a matching PNG chunk CRC.
        payload = b"IDAT" + png[41:41 + size - 4]
        truncated = (png[:33] + struct.pack(">I", len(payload) - 4) + payload
                     + struct.pack(">I", zlib.crc32(payload)) + png[45 + size:])
        path.write_bytes(truncated)
        note = json.loads((directory / "muehle.json").read_text())
        note[PNG_FIELDS["Spielkamera"]] = hashlib.sha256(truncated).hexdigest()
        self.write_receipt(directory, note)

        with self.assertRaisesRegex(ValueError, "Invalid Unity PNG: Spielkamera.*Zlib"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def write_game_camera_rows(self, rows, interlace=0):
        directory = self.args["before"]
        path = directory / "muehle-Spielkamera.png"
        png = path.read_bytes()

        def chunk(name, data):
            return struct.pack(">I", len(data)) + name + data + struct.pack(">I", zlib.crc32(name + data))

        header = png[16:28] + bytes((interlace,))
        compressed = zlib.compress(rows)
        halfway = len(compressed) // 2
        png = (png[:8] + chunk(b"IHDR", header) + chunk(b"IDAT", compressed[:halfway])
               + chunk(b"IDAT", compressed[halfway:]) + png[-12:])
        path.write_bytes(png)
        note = json.loads((directory / "muehle.json").read_text())
        note[PNG_FIELDS["Spielkamera"]] = hashlib.sha256(png).hexdigest()
        self.write_receipt(directory, note)

    def test_png_requires_exact_decompressed_scanline_data(self):
        # Both streams have valid checksums and keep the declared height of 600.
        for height in (599, 601):
            with self.subTest(height=height):
                self.write_game_camera_rows(bytes(height * (1 + 960 * 3)))
                with self.assertRaisesRegex(ValueError, "Invalid Unity PNG: Spielkamera.*scanline"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_png_pixel_decode_failure_identifies_the_capture_image(self):
        # Keep the scanline length and both checksums valid, but use an invalid row filter.
        self.write_game_camera_rows(b"\x05" + bytes(600 * (1 + 960 * 3) - 1))

        with self.assertRaisesRegex(ValueError, r"Cannot decode Unity PNG: .*before[/\\]muehle-Spielkamera\.png"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_interlaced_png_with_complete_scanlines_has_receipt(self):
        # Adam7 pass widths and heights for the 960 by 600 fixture.
        sizes = ((120, 75), (120, 75), (240, 75), (240, 150), (480, 150), (480, 300), (960, 300))
        self.write_game_camera_rows(bytes(sum(h * (1 + 3 * w) for w, h in sizes)), interlace=1)
        self.assertEqual("PENDING", compare(**self.args)["visualReview"])

    def test_invalid_png_dimensions_have_a_cli_diagnostic(self):
        args = self.args
        directory = args["before"]
        path = directory / "muehle-Spielkamera.png"
        png = path.read_bytes()
        # Change only IHDR; no large bitmap needs to be allocated.
        header = png[12:16] + struct.pack(">II", 20000, 20000) + png[24:29]
        invalid = png[:12] + header + struct.pack(">I", zlib.crc32(header)) + png[33:]
        path.write_bytes(invalid)
        note = json.loads((directory / "muehle.json").read_text())
        note[PNG_FIELDS["Spielkamera"]] = hashlib.sha256(invalid).hexdigest()
        self.write_receipt(directory, note)

        result = subprocess.run([
            sys.executable, str(Path(__file__).with_name("compare_region_captures.py")),
            args["area"], str(args["before"]), str(args["after"]),
            "--before-source", args["before_source"], "--after-source", args["after_source"],
            "--before-xml", str(args["before_xml"]), "--after-xml", str(args["after_xml"]),
            "--output", str(args["output"]),
        ], capture_output=True, text=True, check=False)
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn("Region comparison failed: Unexpected Unity RGB24 PNG: Spielkamera", result.stderr)
        self.assertNotIn("Traceback", result.stderr)
        self.assertFalse(args["output"].exists())

    def test_invalid_png_header_has_no_receipt(self):
        directory = self.args["before"]
        path = directory / "muehle-Spielkamera.png"
        png = path.read_bytes()
        note = json.loads((directory / "muehle.json").read_text())
        header = png[12:29] + b"\0"  # IHDR identifier plus a 14-byte payload.
        variants = {
            "oversized header": png[:8] + struct.pack(">I", 14) + header
            + struct.pack(">I", zlib.crc32(header)) + png[33:],
            "duplicate header": png[:-12] + png[8:33] + png[-12:],
        }
        for problem, invalid in variants.items():
            with self.subTest(problem=problem):
                path.write_bytes(invalid)
                self.write_receipt(directory, {
                    **note, PNG_FIELDS["Spielkamera"]: hashlib.sha256(invalid).hexdigest(),
                })
                self.args["output"] = self.root / problem
                with self.assertRaisesRegex(ValueError, "Invalid Unity PNG: Spielkamera"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_png_open_failure_identifies_the_capture_image(self):
        directory = self.args["after"]
        path = directory / "muehle-Spielkamera.png"
        png = bytearray(path.read_bytes())
        png[27] = 1  # Unsupported IHDR filter method, with a valid header CRC.
        png[29:33] = struct.pack(">I", zlib.crc32(png[12:29]))
        path.write_bytes(png)
        note = json.loads((directory / "muehle.json").read_text())
        note[PNG_FIELDS["Spielkamera"]] = hashlib.sha256(png).hexdigest()
        self.write_receipt(directory, note)

        with self.assertRaisesRegex(ValueError, "Cannot open Unity PNG") as error:
            compare(**self.args)
        self.assertIn(str(path), str(error.exception))
        self.assertFalse(self.args["output"].exists())

    def test_png_with_unknown_compression_method_has_no_receipt(self):
        directory = self.args["before"]
        path = directory / "muehle-Spielkamera.png"
        png = bytearray(path.read_bytes())
        png[26] = 1  # IHDR compression method; keep the actual pixels and all chunk CRCs valid.
        png[29:33] = struct.pack(">I", zlib.crc32(png[12:29]))
        path.write_bytes(png)

        note = json.loads((directory / "muehle.json").read_text())
        note[PNG_FIELDS["Spielkamera"]] = hashlib.sha256(png).hexdigest()
        self.write_receipt(directory, note)

        with self.assertRaisesRegex(ValueError, "Invalid Unity PNG: Spielkamera.*compression"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_png_image_data_chunks_must_be_consecutive(self):
        directory = self.args["before"]
        path = directory / "muehle-Spielkamera.png"
        png = path.read_bytes()
        note = json.loads((directory / "muehle.json").read_text())

        def chunk(kind, data):
            return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

        size = int.from_bytes(png[33:37], "big")
        self.assertEqual(b"IDAT", png[37:41])
        payload = png[41:41 + size]
        split = len(payload) // 2
        first = chunk(b"IDAT", payload[:split])
        second = chunk(b"IDAT", payload[split:])
        text = chunk(b"tEXt", b"Comment\x00comparison fixture")
        ending = png[45 + size:]

        def write_png(chunks):
            data = png[:33] + chunks + ending
            path.write_bytes(data)
            self.write_receipt(directory, {
                **note, PNG_FIELDS["Spielkamera"]: hashlib.sha256(data).hexdigest(),
            })

        write_png(first + second + text)
        self.assertEqual(1, compare(**self.args)["changedPixels"])

        write_png(chunk(b"IDAT", payload) + text + chunk(b"IDAT", b""))
        self.args["output"] = self.root / "nonconsecutive-idat"
        with self.assertRaisesRegex(ValueError, "nonconsecutive IDAT"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_png_suggested_palette_is_valid_and_precedes_image_data(self):
        directory = self.args["after"]
        path = directory / "muehle-Detail.png"
        png = path.read_bytes()
        note = json.loads((directory / "muehle.json").read_text())

        def palette(payload):
            chunk = b"PLTE" + payload
            return struct.pack(">I", len(payload)) + chunk + struct.pack(">I", zlib.crc32(chunk))

        def write_png(data):
            path.write_bytes(data)
            self.write_receipt(directory, {
                **note, PNG_FIELDS["Detail"]: hashlib.sha256(data).hexdigest(),
            })

        valid = palette(b"\0\x64\xff")
        write_png(png[:33] + valid + png[33:])
        self.assertEqual("PENDING", compare(**self.args)["visualReview"])
        invalid = {
            "duplicate": png[:33] + valid * 2 + png[33:],
            "after IDAT": png[:-12] + valid + png[-12:],
            "empty": png[:33] + palette(b"") + png[33:],
            "incomplete RGB": png[:33] + palette(b"\0\x64") + png[33:],
            "more than 256 entries": png[:33] + palette(b"\0" * (257 * 3)) + png[33:],
        }
        for index, (label, data) in enumerate(invalid.items()):
            with self.subTest(label=label):
                write_png(data)
                self.args["output"] = self.root / f"invalid-palette-{index}"
                with self.assertRaisesRegex(ValueError, "Invalid Unity PNG: Detail.*PLTE"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_png_chunk_types_require_four_ascii_letters(self):
        directory = self.args["before"]
        path = directory / "muehle-Spielkamera.png"
        original = path.read_bytes()
        note = json.loads((directory / "muehle.json").read_text())

        for kind in (b"vp1g", b"vp_g", b"vpAg"):
            with self.subTest(kind=kind):
                chunk = struct.pack(">I", 0) + kind + struct.pack(">I", zlib.crc32(kind))
                png = original[:33] + chunk + original[33:]
                path.write_bytes(png)
                self.write_receipt(directory, {
                    **note, PNG_FIELDS["Spielkamera"]: hashlib.sha256(png).hexdigest(),
                })
                self.args["output"] = self.root / kind.decode("ascii")
                if kind == b"vpAg":
                    compare(**self.args)
                    self.assertTrue((self.args["output"] / "comparison.png").is_file())
                else:
                    with self.assertRaisesRegex(ValueError, "Invalid Unity PNG: Spielkamera.*chunk type"):
                        compare(**self.args)
                    self.assertFalse(self.args["output"].exists())

    def test_unknown_critical_png_chunk_has_no_receipt(self):
        directory = self.args["before"]
        path = directory / "muehle-Detail.png"
        png = path.read_bytes()
        kind = b"ABCD"
        chunk = struct.pack(">I", 0) + kind + struct.pack(">I", zlib.crc32(kind))
        png = png[:33] + chunk + png[33:]
        path.write_bytes(png)

        note = json.loads((directory / "muehle.json").read_text())
        note[PNG_FIELDS["Detail"]] = hashlib.sha256(png).hexdigest()
        self.write_receipt(directory, note)

        with self.assertRaisesRegex(ValueError, "unknown critical chunk"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_invalid_png_end_has_no_receipt(self):
        directory = self.args["before"]
        path = directory / "muehle-Spielkamera.png"
        png = path.read_bytes()
        note = json.loads((directory / "muehle.json").read_text())
        variants = {
            "missing checksum": png[:-4],
            "invalid checksum": png[:-1] + bytes((png[-1] ^ 1,)),
            "repeat end chunk": png + png[-12:],
        }
        for index, (problem, invalid) in enumerate(variants.items()):
            with self.subTest(problem=problem):
                path.write_bytes(invalid)
                self.write_receipt(directory, {
                    **note, PNG_FIELDS["Spielkamera"]: hashlib.sha256(invalid).hexdigest(),
                })
                self.args["output"] = self.root / f"invalid-end-{index}"
                with self.assertRaisesRegex(ValueError, "Invalid Unity PNG: Spielkamera"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_same_capture_with_resaved_xml_is_rejected(self):
        before_xml = self.args["before_xml"]
        after_xml = self.args["after_xml"]
        ET.parse(before_xml).write(after_xml, encoding="utf-8", xml_declaration=True)
        self.assertNotEqual(before_xml.read_bytes(), after_xml.read_bytes())
        self.args.update(after=self.args["before"], after_source=self.args["before_source"])

        with self.assertRaisesRegex(ValueError, "same capture"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_same_capture_with_reformatted_manifest_is_rejected(self):
        before, after = self.args["before"], self.args["after"]
        for view in PNG_FIELDS:
            filename = f"muehle-{view}.png"
            shutil.copyfile(before / filename, after / filename)
        original = (before / "muehle.json").read_bytes()
        note = json.loads(original)
        reformatted = json.dumps(note, indent=2, sort_keys=True).encode("utf-8")
        self.assertNotEqual(original, reformatted)
        self.write_bound_manifest(after, reformatted, note["sourceIdentity"])
        self.args["after_source"] = note["sourceIdentity"]

        with self.assertRaisesRegex(ValueError, "same capture"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_same_capture_with_extra_manifest_metadata_is_rejected(self):
        before, after = self.args["before"], self.args["after"]
        for view in PNG_FIELDS:
            filename = f"muehle-{view}.png"
            shutil.copyfile(before / filename, after / filename)
        note = json.loads((before / "muehle.json").read_bytes())
        note["annotation"] = "copied capture"
        self.write_receipt(after, note)
        self.args["after_source"] = note["sourceIdentity"]

        with self.assertRaisesRegex(ValueError, "same capture"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_impossible_pixel_counts_are_rejected_before_reading_either_capture_image(self):
        before = self.args["before"]
        (before / "muehle-Spielkamera.png").unlink()
        after = self.args["after"]
        valid = json.loads((after / "muehle.json").read_text())
        for changed, repeated, reason in (
            (100, 0, "isolation"),
            (102, 51, "repeat"),
        ):
            with self.subTest(changed=changed, repeated=repeated):
                self.write_receipt(after, dict(valid, changed=changed, repeated=repeated))
                with self.assertRaisesRegex(ValueError, reason):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_invalid_native_repeat_count_has_no_receipt(self):
        directory = self.args["before"]
        note = json.loads((directory / "muehle.json").read_text())
        for repeated in (51, -1, False, 1.5):
            with self.subTest(repeated=repeated):
                self.args["output"] = self.root / f"review-{repeated}"
                note["repeated"] = repeated
                self.write_receipt(directory, note)
                with self.assertRaisesRegex(ValueError, "repeat"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_changed_count_cannot_exceed_frame_pixels(self):
        before = self.args["before"]
        after = self.args["after"]
        note = json.loads((after / "muehle.json").read_text())
        self.write_receipt(after, dict(note, changed=note["pixels"] + 1))
        (before / "muehle-Spielkamera.png").unlink()

        with self.assertRaisesRegex(ValueError, "Changed pixel count exceeds"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_native_detail_delta_must_exceed_one_hundred_pixels(self):
        directory = self.args["before"]
        note = json.loads((directory / "muehle.json").read_text())
        png = directory / "muehle-Detail.png"
        with Image.open(png) as image:
            detail = image.copy()
        detail.paste((0, 0, 0), (0, 0, 2, 1))
        detail.save(png)
        note["detailPngSha256"] = hashlib.sha256(png.read_bytes()).hexdigest()
        note.update(changed=100, repeated=0)
        self.write_receipt(directory, note)

        with self.assertRaisesRegex(ValueError, "isolation"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_matching_invalid_lighting_cannot_produce_a_receipt(self):
        dirs = (self.args["before"], self.args["after"])
        original = [json.loads((directory / "muehle.json").read_text()) for directory in dirs]
        for field, value in (("fogEnabled", 0), ("ambientMode", ""), ("fogDensity", float("inf")),
                             ("ambientLight", {"r": 0, "g": 0, "b": 0}),
                             ("sunIntensity", True), ("sunRotation", {"x": 0, "y": 0, "z": 0, "w": "1"})):
            with self.subTest(field=field):
                self.args["output"] = self.root / field
                for directory, note in zip(dirs, original):
                    self.write_receipt(directory, dict(note, lighting=dict(note["lighting"], **{field: value})))
                with self.assertRaisesRegex(ValueError, field):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_zero_camera_or_sun_rotation_cannot_produce_a_receipt(self):
        directories = (self.args["before"], self.args["after"])
        originals = [json.loads((directory / "muehle.json").read_text()) for directory in directories]
        zero = dict(x=0, y=0, z=0, w=0)
        for field in ("detailCameraRotation", "sunRotation"):
            with self.subTest(field=field):
                self.args["output"] = self.root / field
                for directory, note in zip(directories, originals):
                    invalid = (dict(note, detailCameraRotation=zero) if field == "detailCameraRotation"
                               else dict(note, lighting=dict(note["lighting"], sunRotation=zero)))
                    self.write_receipt(directory, invalid)
                with self.assertRaisesRegex(ValueError, field):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_duplicate_native_output_has_no_receipt(self):
        xml = self.args["before_xml"]
        tree = ET.parse(xml)
        case = tree.find("test-case")
        self.assertIsNotNone(case.find("output"))
        ET.SubElement(case, "output").text = "ASHEN_REGION_NOTE muehle conflicting receipt"
        tree.write(xml, encoding="utf8")

        with self.assertRaisesRegex(ValueError, "Expected one native output"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_native_output_with_child_elements_has_no_receipt(self):
        xml = self.args["before_xml"]
        tree = ET.parse(xml)
        output = tree.find("test-case/output")
        ET.SubElement(output, "unexpected").tail = (
            f"ASHEN_REGION_NOTE muehle {self.args['before_source']} {'0' * 64}\n"
        )
        tree.write(xml, encoding="utf8")

        with self.assertRaisesRegex(ValueError, "Expected one plain-text native output"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_duplicate_markers_for_requested_region_have_no_receipt(self):
        xml = self.args["before_xml"]
        tree = ET.parse(xml)
        output = tree.find("test-case/output")
        original = output.text
        for label, extra in (
            ("repeated", original),
            ("conflicting", f"ASHEN_REGION_NOTE muehle {self.args['before_source']} {'0' * 64}\n"),
        ):
            with self.subTest(label=label):
                output.text = original + extra
                tree.write(xml, encoding="utf8")
                self.args["output"] = self.root / label
                with self.assertRaisesRegex(ValueError, "does not bind"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_output_can_include_other_regions_and_diagnostics(self):
        xml = self.args["before_xml"]
        tree = ET.parse(xml)
        output = tree.find("test-case/output")
        other_marker = output.text.replace(" muehle ", " aschestrasse ")
        output.text = other_marker + "Unity diagnostic\n" + output.text
        tree.write(xml, encoding="utf8")

        self.assertEqual("PENDING", compare(**self.args)["visualReview"])

    def test_non_nunit_document_has_no_receipt(self):
        xml = self.args["before_xml"]
        run = ET.parse(xml).getroot()
        wrapper = ET.Element("archive")
        wrapper.append(run)
        ET.ElementTree(wrapper).write(xml, encoding="utf8")

        with self.assertRaisesRegex(ValueError, "Expected NUnit test-run"):
            compare(**self.args)
        self.assertFalse(self.args["output"].exists())

    def test_case_outside_nunit_result_hierarchy_has_no_receipt(self):
        xml = self.args["before_xml"]
        baseline = xml.read_bytes()
        for wrapper_tag in ("attachments", "test-run"):
            with self.subTest(wrapper=wrapper_tag):
                run = ET.fromstring(baseline)
                original = run.find("test-case")
                run.remove(original)
                ET.SubElement(run, wrapper_tag).append(original)
                ET.ElementTree(run).write(xml, encoding="utf8")
                self.args["output"] = self.root / wrapper_tag

                with self.assertRaisesRegex(ValueError, "outside the NUnit result hierarchy"):
                    compare(**self.args)
                self.assertFalse(self.args["output"].exists())

    def test_passed_case_in_nested_suites_of_failed_run_can_bind_capture(self):
        xml = self.args["before_xml"]
        run = ET.parse(xml).getroot()
        case = run.find("test-case")
        run.remove(case)
        run.set("result", "Failed")
        assembly = ET.SubElement(run, "test-suite", type="Assembly", result="Failed")
        fixture = ET.SubElement(assembly, "test-suite", type="TestFixture", result="Passed")
        fixture.append(case)
        ET.SubElement(assembly, "test-case", fullname="UnrelatedTest", result="Failed")
        ET.ElementTree(run).write(xml, encoding="utf8")

        self.assertEqual("PENDING", compare(**self.args)["visualReview"])

    def test_failed_or_wrong_test_has_no_receipt(self):
        xml = self.args["before_xml"]
        root = ET.parse(xml)
        case = root.find("test-case")
        for key, value in (("result", "Failed"), ("fullname", "unrelated")):
            with self.subTest(key=key):
                old = case.get(key)
                case.set(key, value)
                root.write(xml)
                with self.assertRaisesRegex(ValueError, "one passed"):
                    compare(**self.args)
                case.set(key, old)


if __name__ == "__main__":
    unittest.main()
