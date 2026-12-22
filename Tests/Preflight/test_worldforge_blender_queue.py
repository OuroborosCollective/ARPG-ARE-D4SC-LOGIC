"""Private file-queue and export packaging contracts. Native Blender is verified separately."""
import importlib.util
import json
import os
import tempfile
import unittest
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from unittest.mock import patch

MODULE = Path(__file__).resolve().parents[2] / "scripts/forge/worldforge_blender.py"
spec = importlib.util.spec_from_file_location("worldforge_blender", MODULE)
intake = importlib.util.module_from_spec(spec)
spec.loader.exec_module(intake)


class BlenderQueueTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.work = Path(self.temp.name)
        self.root = self.work / "private"
        intake.prepare(self.root)

    def test_concurrent_submission_publishes_one_complete_private_copy(self):
        source = self.work / "Modell mit Leerzeichen.blend"
        source.write_bytes(b"queue transport fixture" * 100)
        with ThreadPoolExecutor(max_workers=4) as pool:
            ids = list(pool.map(lambda _: intake.submit(self.root, source), range(8)))
        self.assertEqual(len(set(ids)), 1)
        job = self.root / "queue" / ids[0]
        self.assertEqual(list(job.parent.iterdir()), [job])
        self.assertEqual((job / "source.blend").read_bytes(), source.read_bytes())
        source.write_bytes(b"edited source")
        self.assertNotEqual(intake.submit(self.root, source), ids[0])

    def test_ash_variant_content_key_binds_license_evidence_and_preserves_original_job(self):
        source = self.work / "source.glb"
        source.write_bytes(b"explicit queue test fixture")
        original = intake.submit(self.root, source)
        license_a, license_b = "1" * 64, "2" * 64
        variant = intake.submit(self.root, source, ash_license=license_a)
        self.assertEqual(variant, intake.submit(self.root, source, ash_license=license_a))
        self.assertNotEqual(original, variant)
        self.assertNotEqual(variant, intake.submit(self.root, source, ash_license=license_b))
        source_hash = intake.fingerprint(source)[0]
        self.assertEqual(intake.select_recipe(".glb", source_hash, variant, ash_license=license_a)[1], intake.EXPORTER)
        with self.assertRaises(ValueError):
            intake.select_recipe(".glb", source_hash, variant, ash_license=license_b)
        with self.assertRaises(ValueError):
            intake.submit(self.root, source, ash_license="not-a-digest")

    def test_failed_job_can_be_retried_and_damaged_result_is_recovered(self):
        source = self.work / "input.glb"
        source.write_bytes(b"queue transport fixture")
        key = intake.submit(self.root, source)
        queued, failed = (self.root / d / key for d in ("queue", "failed"))
        queued.rename(failed)
        (failed / "error.txt").write_text("test failure status", encoding="utf-8")
        self.assertEqual(intake.status(self.root, key)["state"], "failed")
        intake.retry(self.root, key)
        self.assertTrue((queued / "source.glb").is_file())
        self.assertFalse((queued / "error.txt").exists())
        result = self.root / "results" / key
        result.mkdir()
        (result / "receipt.json").write_text("{}", encoding="utf-8")
        (queued / "source.glb").unlink()
        queued.rmdir()
        self.assertEqual(intake.status(self.root, key)["state"], "damaged")
        self.assertEqual(intake.submit(self.root, source), key)
        self.assertTrue((queued / "source.glb").exists())
        self.assertEqual(len(list((self.root / "damaged").glob("*/previous/receipt.json"))), 1)

    def test_dangling_result_link_is_damaged_and_preserved_on_resubmission(self):
        source = self.work / "input.glb"
        source.write_bytes(b"queue transport fixture")
        key = intake.submit(self.root, source)
        queued = self.root / "queue" / key
        (queued / "source.glb").unlink()
        queued.rmdir()
        result = self.root / "results" / key
        target = self.work / "missing-export"
        result.symlink_to(target, target_is_directory=True)

        with self.subTest(phase="status"):
            self.assertEqual(intake.status(self.root, key)["state"], "damaged")
        with self.subTest(phase="resubmission"):
            self.assertEqual(intake.submit(self.root, source), key)
            self.assertFalse(result.is_symlink())
            previous, = (self.root / "damaged").glob("*/previous")
            self.assertEqual(previous.readlink(), target)
            self.assertEqual(intake.status(self.root, key)["state"], "queued")
            self.assertEqual((queued / "source.glb").read_bytes(), source.read_bytes())

    def test_worker_republishes_damaged_result_when_source_survives_interruption(self):
        source = self.work / "interrupted.glb"
        source.write_bytes(b"queue transport fixture")
        key = intake.submit(self.root, source)
        queued = self.root / "queue" / key
        result = self.root / "results" / key

        def write_export(output):
            (output / "model.fbx").write_bytes(b"Kaydara FBX Binary  \x00\x1a\x00")
            (output / "model.glb").write_bytes(b"glTF\x02\x00\x00\x00\x0c\x00\x00\x00")
            (output / "model.gltf").write_text(json.dumps({
                "asset": {"version": "2.0"}, "buffers": [{"uri": "model.bin", "byteLength": 1}],
            }), encoding="utf-8")
            (output / "model.bin").write_bytes(b"x")

        result.mkdir()
        write_export(result)
        intake.receipt(result, key, intake.fingerprint(source)[0], intake.VERSION, intake.EXPORTER)
        (queued / ".attempt-1").touch()
        self.assertEqual(intake.status(self.root, key)["state"], "ready")
        (result / "model.bin").write_bytes(b"damaged")
        self.assertEqual(intake.status(self.root, key)["state"], "damaged")

        def exporter(_source, output, _version, _recipe):
            write_export(output)
            return ["blender-fixture"]

        with patch.object(intake, "sandbox", side_effect=exporter), patch.object(intake.subprocess, "run"):
            intake.process(self.root, queued)

        self.assertEqual(intake.status(self.root, key)["state"], "ready")
        self.assertFalse(queued.exists())
        self.assertFalse((self.root / "failed" / key).exists())
        previous, = (self.root / "damaged").glob("*/previous")
        self.assertEqual((previous / "model.bin").read_bytes(), b"damaged")
        self.assertEqual((result / "model.bin").read_bytes(), b"x")

    def test_result_with_unrecorded_nonregular_entry_is_damaged(self):
        key = "a" * 64
        result = self.root / "results" / key
        result.mkdir()
        (result / "model.fbx").write_bytes(b"Kaydara FBX Binary  \x00\x1a\x00")
        (result / "model.glb").write_bytes(b"glTF\x02\x00\x00\x00\x0c\x00\x00\x00")
        (result / "model.gltf").write_text(json.dumps({
            "asset": {"version": "2.0"}, "buffers": [{"uri": "model.bin", "byteLength": 1}],
        }), encoding="utf-8")
        (result / "model.bin").write_bytes(b"x")
        (result / "textures").mkdir()
        intake.receipt(result, key, "b" * 64, intake.VERSION, intake.EXPORTER)
        self.assertEqual(intake.status(self.root, key)["state"], "ready")

        unexpected = result / "textures" / "unexpected"
        cases = {
            "directory symlink": lambda: unexpected.symlink_to(self.work, target_is_directory=True),
            "dangling symlink": lambda: unexpected.symlink_to(self.work / "missing"),
            "named pipe": lambda: os.mkfifo(unexpected),
        }
        for description, create in cases.items():
            with self.subTest(entry=description):
                create()
                try:
                    self.assertEqual(intake.status(self.root, key)["state"], "damaged")
                finally:
                    unexpected.unlink()
        self.assertEqual(intake.status(self.root, key)["state"], "ready")

    def test_separate_gltf_requires_every_buffer_and_texture_inside_the_result(self):
        gltf = self.work / "model.gltf"
        doc = {"asset": {"version": "2.0"}, "buffers": [{"uri": "model.bin", "byteLength": 14}],
               "bufferViews": [{"buffer": 0, "byteOffset": 2, "byteLength": 12},
                               {"buffer": 0, "byteLength": 2},
                               {"buffer": 0, "byteOffset": 1, "byteLength": 1}],
               "accessors": [{"bufferView": 1, "componentType": 5121, "count": 2, "type": "SCALAR"},
                             {"componentType": 5121, "count": 1, "type": "SCALAR"},
                             {"componentType": 5121, "count": 1, "type": "SCALAR",
                              "sparse": {"count": 1, "indices": {"bufferView": 1, "componentType": 5121},
                                         "values": {"bufferView": 2}}}],
               "images": [{"uri": "textures/stone%20moss.png"}, {"bufferView": 0, "mimeType": "image/png"}]}
        gltf.write_text(json.dumps(doc))
        (self.work / "model.bin").write_bytes(b"\x00uffer fixture")
        with self.assertRaises(ValueError):
            intake.check_gltf(self.work)
        (self.work / "textures").mkdir()
        (self.work / "textures/stone moss.png").write_bytes(b"image fixture")
        intake.check_gltf(self.work)
        (self.work / "model.bin").write_bytes(b"x")
        with self.assertRaisesRegex(ValueError, "buffer length"):
            intake.check_gltf(self.work)
        (self.work / "model.bin").write_bytes(b"\x00uffer fixture")
        for uri in ("../outside.png", "%2e%2e/other.png", "/etc/hosts", "https://example.org/a"):
            doc["images"][0]["uri"] = uri
            gltf.write_text(json.dumps(doc))
            with self.assertRaises(ValueError):
                intake.check_gltf(self.work)

    def test_sparse_indices_accept_unsigned_types_and_exact_view_boundaries(self):
        (self.work / "model.bin").write_bytes(bytes(16))
        for component_type, width in ((5121, 1), (5123, 2), (5125.0, 4)):
            with self.subTest(component_type=component_type):
                doc = {
                    "asset": {"version": "2.0"},
                    "buffers": [{"uri": "model.bin", "byteLength": 16}],
                    "bufferViews": [{"buffer": 0, "byteOffset": width, "byteLength": 2 * width},
                                    {"buffer": 0, "byteOffset": 12, "byteLength": 1}],
                    "accessors": [{"componentType": 5121, "count": 1, "type": "SCALAR", "sparse": {
                        "count": 1,
                        "indices": {"bufferView": 0, "byteOffset": float(width), "componentType": component_type},
                        "values": {"bufferView": 1},
                    }}],
                }
                (self.work / "model.gltf").write_text(json.dumps(doc), encoding="utf-8")
                intake.check_gltf(self.work)

    def test_sparse_accessor_accepts_whole_decimal_counts(self):
        (self.work / "model.bin").write_bytes(bytes([0, 42, 10, 20]))
        for base in ({}, {"bufferView": 2}):
            for accessor_count, sparse_count in ((2.0, 1), (2, 1.0)):
                with self.subTest(base=base, accessor_count=accessor_count, sparse_count=sparse_count):
                    doc = {
                        "asset": {"version": "2.0"},
                        "buffers": [{"uri": "model.bin", "byteLength": 4}],
                        "bufferViews": [{"buffer": 0, "byteLength": 1},
                                        {"buffer": 0, "byteOffset": 1, "byteLength": 1},
                                        {"buffer": 0, "byteOffset": 2, "byteLength": 2}],
                        "accessors": [{**base, "componentType": 5121, "count": accessor_count,
                                       "type": "SCALAR", "sparse": {
                                           "count": sparse_count,
                                           "indices": {"bufferView": 0, "componentType": 5121},
                                           "values": {"bufferView": 1},
                                       }}],
                    }
                    (self.work / "model.gltf").write_text(json.dumps(doc), encoding="utf-8")
                    intake.check_gltf(self.work)

    def test_gltf_accepts_decimal_and_exponent_spelling_of_integer_fields(self):
        (self.work / "model.bin").write_bytes(bytes([0, 42, 10, 20, 0, 0, 0, 0, 0]))
        doc = """{
            "asset": {"version": "2.0"},
            "buffers": [{"uri": "model.bin", "byteLength": 9.0}],
            "bufferViews": [
                {"buffer": 0e0, "byteLength": 1.0},
                {"buffer": 0.0, "byteOffset": 1.0, "byteLength": 1e0},
                {"buffer": 0.0, "byteOffset": 2.0, "byteLength": 6.0, "byteStride": 4.0},
                {"buffer": 0.0, "byteOffset": 8.0, "byteLength": 1.0}
            ],
            "accessors": [{
                "bufferView": 2.0, "byteOffset": 1.0, "type": "SCALAR",
                "componentType": 5121.0, "count": 2.0,
                "sparse": {"count": 1.0,
                           "indices": {"bufferView": 0.0, "byteOffset": 0.0, "componentType": 5121e0},
                           "values": {"bufferView": 1e0, "byteOffset": 0.0}}
            }],
            "images": [{"bufferView": 3.0, "mimeType": "image/png"}]
        }"""
        path = self.work / "model.gltf"
        path.write_text(doc, encoding="utf-8")
        intake.check_gltf(self.work)

    def test_gltf_rejects_fractional_view_index_even_when_float_rounds_to_integer(self):
        (self.work / "model.bin").write_bytes(b"ab")
        (self.work / "model.gltf").write_text("""{
            "asset": {"version": "2.0"},
            "buffers": [{"uri": "model.bin", "byteLength": 2}],
            "bufferViews": [{"buffer": 0, "byteLength": 1}, {"buffer": 0, "byteLength": 2}],
            "images": [{"bufferView": 1.00000000000000001, "mimeType": "image/png"}]
        }""", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "embedded image references a missing or invalid bufferView"):
            intake.check_gltf(self.work)

    def test_worker_rejects_non_json_numbers_before_publishing(self):
        for literal in ("NaN", "Infinity", "-Infinity", "1.25e-2", '"NaN"'):
            with self.subTest(literal=literal):
                source = self.work / "input.glb"
                source.write_text(literal, encoding="utf-8")
                key = intake.submit(self.root, source)

                def exporter(_source, output, _version, _recipe):
                    (output / "model.fbx").write_bytes(b"Kaydara FBX Binary  \x00\x1a\x00")
                    (output / "model.glb").write_bytes(b"glTF\x02\x00\x00\x00\x0c\x00\x00\x00")
                    (output / "model.bin").write_bytes(b"ab")
                    (output / "model.gltf").write_text(
                        '{"asset":{"version":"2.0"},"buffers":[{"uri":"model.bin","byteLength":2}],'
                        '"extras":{"exportValue":' + literal + '}}', encoding="utf-8")
                    return ["blender-fixture"]

                with (patch.object(intake, "sandbox", side_effect=exporter),
                      patch.object(intake.subprocess, "run")):
                    intake.process(self.root, self.root / "queue" / key)

                status = intake.status(self.root, key)
                published = (self.root / "results" / key).exists()
                if literal in ("NaN", "Infinity", "-Infinity"):
                    self.assertEqual(status["state"], "failed")
                    self.assertIn(f"model.gltf contains an invalid JSON number: {literal}", status["error"])
                    self.assertFalse(published)
                else:
                    self.assertEqual(status["state"], "ready")
                    self.assertTrue(published)

    def test_sparse_values_accept_exact_vector_and_padded_matrix_ranges(self):
        (self.work / "model.bin").write_bytes(bytes([0, 1]) + bytes(26))
        for shape, component_type, offset, length in (
            ("VEC2", 5123, 2.0, 10), ("MAT2", 5121, 0, 14),
            ("MAT3", 5121, 0, 23),
        ):
            with self.subTest(shape=shape):
                doc = {
                    "asset": {"version": "2.0"},
                    "buffers": [{"uri": "model.bin", "byteLength": 28}],
                    "bufferViews": [{"buffer": 0, "byteLength": 2},
                                    {"buffer": 0, "byteOffset": 4, "byteLength": length}],
                    "accessors": [{"componentType": component_type, "count": 2, "type": shape, "sparse": {
                        "count": 2, "indices": {"bufferView": 0, "componentType": 5121},
                        "values": {"bufferView": 1, "byteOffset": offset},
                    }}],
                }
                (self.work / "model.gltf").write_text(json.dumps(doc), encoding="utf-8")
                intake.check_gltf(self.work)

    def test_worker_rejects_invalid_sparse_index_values_without_publishing(self):
        for label, component_type, encoded_indices in (
            ("duplicate", 5121, bytes([1, 1])),
            ("descending", 5123, bytes([2, 0, 1, 0])),
            ("out of range", 5125, bytes([0, 0, 0, 0, 3, 0, 0, 0])),
            ("valid little-endian", 5123, bytes([0, 0, 2, 0])),
        ):
            with self.subTest(label=label):
                source = self.work / "input.glb"
                source.write_bytes(label.encode())
                key = intake.submit(self.root, source)
                data = bytes([255]) * 8 + encoded_indices + bytes(2)
                doc = {
                    "asset": {"version": "2.0"},
                    "buffers": [{"uri": "model.bin", "byteLength": len(data)}],
                    "bufferViews": [
                        {"buffer": 0, "byteOffset": 4, "byteLength": len(data) - 6},
                        {"buffer": 0, "byteOffset": len(data) - 2, "byteLength": 2},
                    ],
                    "accessors": [{"componentType": 5121, "count": 3, "type": "SCALAR", "sparse": {
                        "count": 2,
                        "indices": {"bufferView": 0, "byteOffset": 4, "componentType": component_type},
                        "values": {"bufferView": 1},
                    }}],
                }

                def exporter(_source, output, _version, _recipe):
                    (output / "model.fbx").write_bytes(b"Kaydara FBX Binary  \x00\x1a\x00")
                    (output / "model.glb").write_bytes(b"glTF\x02\x00\x00\x00\x0c\x00\x00\x00")
                    (output / "model.bin").write_bytes(data)
                    (output / "model.gltf").write_text(json.dumps(doc), encoding="utf-8")
                    return ["blender-fixture"]

                with (patch.object(intake, "sandbox", side_effect=exporter),
                      patch.object(intake.subprocess, "run")):
                    intake.process(self.root, self.root / "queue" / key)

                status = intake.status(self.root, key)
                published = (self.root / "results" / key).exists()
                if label == "valid little-endian":
                    self.assertEqual(status["state"], "ready")
                    self.assertTrue(published)
                else:
                    self.assertEqual(status["state"], "failed")
                    self.assertIn("glTF sparse index values", status["error"])
                    self.assertFalse(published)

    def test_dense_accessor_accepts_interleaved_data_ending_at_view_boundary(self):
        doc = {
            "asset": {"version": "2.0"},
            "buffers": [{"uri": "model.bin", "byteLength": 32}],
            "bufferViews": [{"buffer": 0, "byteLength": 32, "byteStride": 16, "target": 34962}],
            "accessors": [
                {"bufferView": 0, "componentType": 5126, "type": "VEC3", "count": 2},
                {"bufferView": 0, "byteOffset": 12.0, "componentType": 5126, "type": "SCALAR", "count": 2},
            ],
        }
        (self.work / "model.bin").write_bytes(bytes(32))
        (self.work / "model.gltf").write_text(json.dumps(doc), encoding="utf-8")
        intake.check_gltf(self.work)

    def test_dense_matrix_accessor_requires_four_byte_offset_alignment(self):
        (self.work / "model.bin").write_bytes(bytes(32))
        for shape, component, offset, valid in (
            ("MAT2", 5121, 1, False),
            ("MAT3", 5123, 2, False),
            ("MAT4", 5121, 1, False),
            ("MAT3", 5123, 4.0, True),
            ("VEC3", 5123, 2, True),
        ):
            with self.subTest(shape=shape, component=component, offset=offset):
                doc = {
                    "asset": {"version": "2.0"},
                    "buffers": [{"uri": "model.bin", "byteLength": 32}],
                    "bufferViews": [{"buffer": 0, "byteLength": 32}],
                    "accessors": [{"bufferView": 0, "type": shape, "count": 1,
                                   "componentType": component, "byteOffset": offset}],
                }
                (self.work / "model.gltf").write_text(json.dumps(doc), encoding="utf-8")
                if valid:
                    intake.check_gltf(self.work)
                else:
                    with self.assertRaisesRegex(ValueError, "glTF matrix accessor.*alignment"):
                        intake.check_gltf(self.work)

    def test_zero_initialized_accessor_without_buffer_view_or_offset_is_valid(self):
        doc = {
            "asset": {"version": "2.0"},
            "buffers": [{"uri": "model.bin", "byteLength": 4}],
            "accessors": [{"componentType": 5126, "type": "SCALAR", "count": 1}],
        }
        (self.work / "model.bin").write_bytes(bytes(4))
        (self.work / "model.gltf").write_text(json.dumps(doc), encoding="utf-8")
        intake.check_gltf(self.work)

    def test_accessor_accepts_valid_explicit_normalization(self):
        doc = {
            "asset": {"version": "2.0"},
            "buffers": [{"uri": "model.bin", "byteLength": 4}],
            "bufferViews": [{"buffer": 0, "byteLength": 4}],
            "accessors": [
                {"bufferView": 0, "componentType": 5121, "type": "SCALAR", "count": 1, "normalized": True},
                {"bufferView": 0, "componentType": 5126, "type": "SCALAR", "count": 1, "normalized": False},
                {"componentType": 5125, "type": "SCALAR", "count": 1, "normalized": False},
            ],
        }
        (self.work / "model.bin").write_bytes(bytes(4))
        (self.work / "model.gltf").write_text(json.dumps(doc), encoding="utf-8")
        intake.check_gltf(self.work)

    def test_accessor_accepts_numeric_bounds_for_float_and_integer_components(self):
        doc = {
            "asset": {"version": "2.0"},
            "buffers": [{"uri": "model.bin", "byteLength": 4}],
            "accessors": [
                {"componentType": 5126, "type": "VEC3", "count": 1,
                 "min": [-1.5, 0, 1e-6], "max": [1, 2.5, 3]},
                {"componentType": 5126, "type": "MAT2", "count": 1,
                 "max": [1, 0, 0, 1]},
                {"componentType": 5126, "type": "VEC2", "count": 1,
                 "min": [1.00000001, -3.40282347e38], "max": [1, 3.40282347e38]},
                {"componentType": 5120, "type": "VEC2", "count": 2, "normalized": True,
                 "min": [-128.0, 0], "max": [127, 0.0]},
                {"componentType": 5125, "type": "SCALAR", "count": 2,
                 "min": [0], "max": [4294967295]},
            ],
        }
        (self.work / "model.bin").write_bytes(bytes(4))
        (self.work / "model.gltf").write_text(json.dumps(doc), encoding="utf-8")
        intake.check_gltf(self.work)

    def test_buffer_view_target_accepts_standard_and_custom_integers(self):
        (self.work / "model.bin").write_bytes(bytes(4))
        doc = {
            "asset": {"version": "2.0"},
            "buffers": [{"uri": "model.bin", "byteLength": 4}],
            "bufferViews": [{"buffer": 0, "byteLength": 4, "target": target}
                            for target in (34962, 34963, 34964, 34962.0)],
        }
        (self.work / "model.gltf").write_text(json.dumps(doc), encoding="utf-8")
        intake.check_gltf(self.work)

    def test_worker_marks_malformed_gltf_as_failed_without_publishing(self):
        valid_doc = {"asset": {"version": "2.0"},
                     "buffers": [{"uri": "model.bin", "byteLength": 4}]}
        valid_view = {"buffer": 0, "byteLength": 1}
        embedded_image = {"bufferView": 0, "mimeType": "image/png"}
        accessor = {"componentType": 5121, "count": 1, "type": "SCALAR"}
        dense = {**accessor, "bufferView": 0}
        cases = {
            "dense data exceeds the view but fits the sidecar": {
                **valid_doc, "bufferViews": [valid_view], "accessors": [{**dense, "count": 2}],
            },
            "dense data exceeds the view after an offset": {
                **valid_doc, "bufferViews": [valid_view], "accessors": [{**dense, "byteOffset": 1}],
            },
            "dense interleaved data exceeds the view": {
                **valid_doc, "bufferViews": [{"buffer": 0, "byteLength": 4, "byteStride": 4}],
                "accessors": [{**dense, "count": 2}],
            },
            "dense stride below minimum": {
                **valid_doc, "bufferViews": [{"buffer": 0, "byteLength": 4, "byteStride": 1}],
                "accessors": [{**dense, "type": "VEC2", "count": 2}],
            },
            "valid view stride smaller than the accessor element": {
                **valid_doc,
                "buffers": [{"uri": "model.bin", "byteLength": 8}],
                "bufferViews": [{"buffer": 0, "byteLength": 8, "byteStride": 4}],
                "accessors": [{**dense, "type": "VEC2", "componentType": 5126}],
            },
            "unreferenced view with misaligned stride": {
                **valid_doc, "bufferViews": [{**valid_view, "byteStride": 6}],
            },
            "unreferenced view with excessive stride": {
                **valid_doc, "bufferViews": [{**valid_view, "byteStride": 256}],
            },
            "unreferenced view with nonnumeric stride": {
                **valid_doc, "bufferViews": [{**valid_view, "byteStride": "4"}],
            },
            "index buffer view with a vertex byte stride": {
                **valid_doc,
                "bufferViews": [{"buffer": 0, "byteLength": 4, "byteStride": 4, "target": 34963.0}],
                "accessors": [dense],
            },
            "accessors array is null": {**valid_doc, "accessors": None},
            "accessor is null": {**valid_doc, "accessors": [None]},
            "viewless accessor omits type": {
                **valid_doc, "accessors": [{"componentType": 5121, "count": 1}],
            },
            "viewless accessor uses an unknown component type": {
                **valid_doc, "accessors": [{**accessor, "componentType": 1234}],
            },
            "viewless accessor omits count": {
                **valid_doc, "accessors": [{"componentType": 5121, "type": "SCALAR"}],
            },
            "viewless accessor has zero count": {
                **valid_doc, "accessors": [{**accessor, "count": 0}],
            },
            "viewless accessor has a boolean count": {
                **valid_doc, "accessors": [{**accessor, "count": True}],
            },
            "accessor uses an offset without a bufferView": {
                **valid_doc, "accessors": [{**accessor, "byteOffset": 0}],
            },
            "accessor references absent views": {**valid_doc, "accessors": [{**accessor, "bufferView": 0}]},
            "accessor references past the last view": {
                **valid_doc, "bufferViews": [valid_view], "accessors": [{**accessor, "bufferView": 1}],
            },
            "accessor uses a boolean view index": {
                **valid_doc, "bufferViews": [valid_view], "accessors": [{**accessor, "bufferView": False}],
            },
            "geometry views with invalid container": {**valid_doc, "bufferViews": None},
            "geometry view with invalid object": {**valid_doc, "bufferViews": [None]},
            "geometry view with missing buffer": {**valid_doc, "bufferViews": [{"byteLength": 1}]},
            "geometry view past sidecar": {
                **valid_doc, "bufferViews": [{**valid_view, "byteOffset": 4}],
                "accessors": [{"bufferView": 0, "componentType": 5121, "count": 1, "type": "SCALAR"}],
            },
            "image with two valid sources": {**valid_doc, "bufferViews": [valid_view],
                                             "images": [{**embedded_image, "uri": "texture.png"}]},
            "embedded image with null URI": {**valid_doc, "bufferViews": [valid_view],
                                              "images": [{**embedded_image, "uri": None}]},
            "external image with null view": {**valid_doc,
                                               "images": [{"uri": "texture.png", "bufferView": None}]},
            "image with neither source": {**valid_doc, "images": [{}]},
            "embedded image without views": {**valid_doc, "images": [embedded_image]},
            "embedded image outside views": {**valid_doc, "bufferViews": [valid_view],
                                             "images": [{**embedded_image, "bufferView": 1}]},
            "embedded image with negative index": {**valid_doc, "bufferViews": [valid_view],
                                                    "images": [{**embedded_image, "bufferView": -1}]},
            "embedded image with boolean index": {**valid_doc, "bufferViews": [valid_view],
                                                   "images": [{**embedded_image, "bufferView": False}]},
            "embedded image with a vertex byte stride": {
                **valid_doc, "bufferViews": [{"buffer": 0, "byteLength": 4, "byteStride": 4}],
                "images": [embedded_image],
            },
            "embedded image with invalid view": {**valid_doc, "bufferViews": [None],
                                                 "images": [embedded_image]},
            "root": [],
            "asset": {**valid_doc, "asset": None},
            "buffers": {**valid_doc, "buffers": [None]},
            "missing buffer URI": {**valid_doc, "buffers": [{"bufferView": 0, "byteLength": 4}]},
            "null buffer URI": {**valid_doc, "buffers": [{"uri": None, "bufferView": 0, "byteLength": 4}]},
            "images array": {**valid_doc, "images": None},
            "image": {**valid_doc, "images": [None]},
            "deep JSON": '{"extras":' + "[" * 2000 + "0" + "]" * 2000 + "," + json.dumps(valid_doc)[1:],
        }
        cases.update({
            f"embedded image with {label} media type": {
                **valid_doc, "bufferViews": [valid_view], "images": [{"bufferView": 0, **fields}],
            }
            for label, fields in (
                ("missing", {}),
                ("null", {"mimeType": None}),
                ("non-string", {"mimeType": 1}),
                ("blank", {"mimeType": " "}),
            )
        })
        invalid_views = {
            "missing buffer index": {"byteLength": 1},
            "invalid buffer index": {**valid_view, "buffer": 1},
            "negative offset": {**valid_view, "byteOffset": -1},
            "boolean offset": {**valid_view, "byteOffset": False},
            "empty byte range": {**valid_view, "byteLength": 0},
            "boolean length": {**valid_view, "byteLength": True},
            "byte range beyond buffer": {**valid_view, "byteOffset": 4},
        }
        cases.update({
            name: {**valid_doc, "bufferViews": [view], "images": [embedded_image]}
            for name, view in invalid_views.items()
        })
        sparse_indices = {"bufferView": 0, "componentType": 5121}
        sparse_values = {"bufferView": 0}
        sparse = {"count": 1, "indices": sparse_indices, "values": sparse_values}
        cases.update({
            "float bound overflows binary32": {
                **valid_doc, "accessors": [{**accessor, "componentType": 5126, "max": [3.5e38]}],
            },
            "float bound overflows binary64": (
                '{"accessors":[{"componentType":5126,"count":1,"type":"SCALAR","min":[-1e400]}],'
                + json.dumps(valid_doc)[1:]
            ),
            "inverted second component on float accessor": {
                **valid_doc,
                "accessors": [{**accessor, "componentType": 5126, "type": "VEC2",
                               "min": [-2.5, 0.5], "max": [3.5, -0.5]}],
            },
            "inverted scalar integer bounds": {
                **valid_doc, "bufferViews": [valid_view],
                "accessors": [{**dense, "min": [2.0], "max": [1]}],
            },
            "inverted second component on normalized integer accessor": {
                **valid_doc,
                "accessors": [{**accessor, "type": "VEC2", "normalized": True,
                               "min": [0, 2], "max": [9, 1]}],
            },
            "negative minimum on unsigned dense accessor": {
                **valid_doc, "bufferViews": [valid_view],
                "accessors": [{**dense, "min": [-1]}],
            },
            "maximum above signed byte range": {
                **valid_doc,
                "accessors": [{**accessor, "componentType": 5120, "max": [128]}],
            },
            "fractional maximum on normalized sparse-only integer accessor": {
                **valid_doc, "bufferViews": [valid_view],
                "accessors": [{**accessor, "normalized": True, "sparse": sparse, "max": [0.5]}],
            },
            "wrong minimum component count on dense accessor": {
                **valid_doc, "bufferViews": [valid_view],
                "accessors": [{**dense, "min": [0, 0]}],
            },
            "null maximum on viewless accessor": {
                **valid_doc, "accessors": [{**accessor, "max": None}],
            },
            "boolean maximum on sparse-only accessor": {
                **valid_doc, "bufferViews": [valid_view],
                "accessors": [{**accessor, "sparse": sparse, "max": [False]}],
            },
            "wrong minimum component count on matrix accessor": {
                **valid_doc,
                "accessors": [{**accessor, "type": "MAT2", "min": [0, 0]}],
            },
            "normalized float accessor": {
                **valid_doc, "bufferViews": [{"buffer": 0, "byteLength": 4}],
                "accessors": [{**dense, "componentType": 5126, "normalized": True}],
            },
            "normalized unsigned int accessor without a view": {
                **valid_doc, "accessors": [{**accessor, "componentType": 5125, "normalized": True}],
            },
            "numeric normalized flag": {
                **valid_doc, "accessors": [{**accessor, "normalized": 0}],
            },
            "null normalized flag on sparse-only accessor": {
                **valid_doc, "bufferViews": [valid_view],
                "accessors": [{**accessor, "sparse": sparse, "normalized": None}],
            },
        })
        cases.update({
            f"sparse accessor with {label}": {
                **valid_doc, "bufferViews": [valid_view], "accessors": [{**accessor, "sparse": entry}],
            }
            for label, entry in (
                ("null sparse object", None),
                ("missing indices view", {**sparse, "indices": {"componentType": 5121}}),
                ("invalid indices view", {**sparse, "indices": {**sparse_indices, "bufferView": 1}}),
                ("missing values object", {"count": 1, "indices": sparse_indices}),
                ("boolean values view", {**sparse, "values": {"bufferView": False}}),
            )
        })
        for label, fields in (
            ("missing", {}),
            ("zero", {"count": 0}),
            ("negative", {"count": -1}),
            ("boolean", {"count": True}),
            ("fractional", {"count": 0.5}),
            ("larger than accessor count", {"count": 2}),
        ):
            cases[f"sparse accessor with {label} count"] = {
                **valid_doc, "bufferViews": [valid_view], "accessors": [{
                    **accessor, "sparse": {"indices": sparse_indices, "values": sparse_values, **fields},
                }],
            }
        for label, view, fields in (
            ("missing component type", valid_view, {}),
            ("signed component type", valid_view, {"componentType": 5120}),
            ("fractional component type", valid_view, {"componentType": 5121.5}),
            ("truncated index", valid_view, {"componentType": 5123}),
            ("offset beyond view", valid_view, {"componentType": 5121, "byteOffset": 1}),
            ("negative offset", valid_view, {"componentType": 5121, "byteOffset": -1}),
            ("boolean offset", valid_view, {"componentType": 5121, "byteOffset": False}),
            ("unaligned index offset", {"buffer": 0, "byteLength": 4},
             {"componentType": 5123, "byteOffset": 1}),
            ("unaligned view offset", {"buffer": 0, "byteOffset": 1, "byteLength": 2},
             {"componentType": 5123}),
        ):
            cases[f"sparse indices with {label}"] = {
                **valid_doc, "bufferViews": [view], "accessors": [{
                    **accessor, "sparse": {**sparse, "indices": {"bufferView": 0, **fields}},
                }],
            }
        for label, value_view, offset, shape, component_type in (
            ("boolean offset", valid_view, False, "SCALAR", 5121),
            ("negative offset", valid_view, -1, "SCALAR", 5121),
            ("fractional offset", valid_view, 0.5, "SCALAR", 5121),
            ("offset beyond view", valid_view, 1, "SCALAR", 5121),
            ("truncated vector", valid_view, 0, "VEC2", 5121),
            ("unaligned offset", {"buffer": 0, "byteLength": 4}, 1, "SCALAR", 5123),
            ("unaligned view", {"buffer": 0, "byteOffset": 1, "byteLength": 2}, 0, "SCALAR", 5123),
            ("truncated padded matrix", {"buffer": 0, "byteLength": 4}, 0, "MAT2", 5121),
        ):
            cases[f"sparse values with {label}"] = {
                **valid_doc, "bufferViews": [valid_view, value_view], "accessors": [{
                    **accessor, "type": shape, "componentType": component_type,
                    "sparse": {**sparse, "values": {"bufferView": 1, "byteOffset": offset}},
                }],
            }
        for target in ("34962", False, None, 34962.5):
            cases[f"unreferenced view with noninteger target {target!r}"] = {
                **valid_doc, "bufferViews": [{**valid_view, "target": target}],
            }
        for section in ("indices", "values"):
            for property_name, value in (("byteStride", 4), ("target", 34962)):
                cases[f"sparse {section} view with {property_name}"] = {
                    **valid_doc, "bufferViews": [valid_view, {**valid_view, property_name: value}],
                    "accessors": [{**accessor, "sparse": {
                        **sparse, section: {**sparse[section], "bufferView": 1},
                    }}],
                }
        for name, doc in cases.items():
            with self.subTest(entry=name):
                source = self.work / "input.glb"
                source.write_bytes(name.encode())
                key = intake.submit(self.root, source)
                queued = self.root / "queue" / key

                def exporter(_source, output, _version, _recipe):
                    (output / "model.fbx").write_bytes(b"Kaydara FBX Binary  \x00\x1a\x00")
                    (output / "model.glb").write_bytes(b"glTF\x02\x00\x00\x00\x0c\x00\x00\x00")
                    size = 8 if name == "valid view stride smaller than the accessor element" else 4
                    (output / "model.bin").write_bytes(bytes(size))
                    (output / "texture.png").write_bytes(b"image fixture")
                    (output / "model.gltf").write_text(doc if isinstance(doc, str) else json.dumps(doc), encoding="utf-8")
                    return ["blender-fixture"]

                # The pure Python scanner uses the interpreter recursion limit consistently.
                with (patch.object(json.scanner, "make_scanner", json.scanner.py_make_scanner),
                      patch.object(intake, "sandbox", side_effect=exporter),
                      patch.object(intake.subprocess, "run")):
                    intake.process(self.root, queued)

                status = intake.status(self.root, key)
                self.assertEqual(status["state"], "failed")
                self.assertIn("glTF", status["error"])
                self.assertFalse((self.root / "results" / key).exists())
                self.assertFalse(queued.exists())

    def test_invalid_id_never_addresses_another_directory(self):
        with self.assertRaises(ValueError):
            intake.status(self.root, "../results")

    def test_queued_job_selects_its_original_trusted_exporter_after_upgrade(self):
        import hashlib
        archive = self.work / "installed-recipes"
        version = "4.5.15"
        folder = archive / version
        folder.mkdir(parents=True)
        previous = b"# previous export configuration\n"
        recipe_hash = hashlib.sha256(previous).hexdigest()
        trusted = folder / (recipe_hash + ".py")
        trusted.write_bytes(previous)
        source_hash = hashlib.sha256(b"queued source").hexdigest()
        key = hashlib.sha256(f"{intake.SCHEMA}/{version}/{recipe_hash}/.blend/{source_hash}".encode()).hexdigest()
        self.assertEqual(intake.select_recipe(".blend", source_hash, key, archive), (version, trusted))
        trusted.write_bytes(previous + b"# changed")
        with self.assertRaisesRegex(ValueError, "checksum"):
            intake.select_recipe(".blend", source_hash, key, archive)

    def test_repeated_worker_interruptions_quarantine_one_job_and_allow_explicit_retry(self):
        source = self.work / "interrupted.blend"
        source.write_bytes(b"queue transport fixture")
        key = intake.submit(self.root, source)
        queued = self.root / "queue" / key
        # These markers are what survives two worker terminations before publication.
        for marker in (".attempt-1", ".attempt-2"):
            (queued / marker).touch()
        intake.process(self.root, queued)
        self.assertIn("interrupted twice", intake.status(self.root, key)["error"])
        self.assertFalse(queued.exists())
        intake.retry(self.root, key)
        self.assertEqual(sorted(p.name for p in queued.iterdir()), ["source.blend"])
