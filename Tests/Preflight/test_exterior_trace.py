"""Binary decoder regression checks; no device/Unity runtime claims."""
import importlib.util
import io
import struct
import unittest
from pathlib import Path

SPEC = importlib.util.spec_from_file_location("exterior_trace", Path(__file__).resolve().parents[2] / "scripts/qa/exterior_trace.py")
trace = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(trace)

def record(kind, payload=b""):
    return bytes([kind]) + struct.pack("<id", 1, 0.1) + payload

def capture(*records):
    return io.BytesIO(b"ACW1" + b"\0" * 4 + record(1, struct.pack("<Q", 1) + b"\0") + b"".join(records))

RENDER = record(6, struct.pack("<QQ12fi?Qf", 1, 2, *([0.0] * 12), 0, False, 0, 0.0))

class ExteriorTracePauseTests(unittest.TestCase):
    def test_paused_capture_preserves_pause_across_render_and_scene(self):
        for later in (RENDER, record(4, struct.pack("<Q", 1)+b"\0")):
            with self.subTest(later=later):
                out=io.StringIO()
                trace.read_trace(capture(record(10),later),out)
                self.assertIn("paused",out.getvalue())
    def test_resumed_capture_requires_close_or_new_pause(self):
        with self.assertRaisesRegex(ValueError,"without a pause"):
            trace.read_trace(capture(record(10),RENDER,record(11)),io.StringIO())
        trace.read_trace(capture(record(10),RENDER,record(11),record(10),RENDER),io.StringIO())
    def test_truncated_render_is_still_rejected_even_when_paused(self):
        with self.assertRaisesRegex(ValueError,"truncated capture"):
            trace.read_trace(capture(record(10),RENDER[:-1]),io.StringIO())
