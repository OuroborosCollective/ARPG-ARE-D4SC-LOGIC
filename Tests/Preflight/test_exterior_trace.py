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


# Tiny binary protocol fixtures exercise the reader, never the game or a device.
class ExteriorWindowTests(unittest.TestCase):
    build = 'ac1-1234567890abcdef'

    @staticmethod
    def stream(*rows, build='ac1-1234567890abcdef'):
        def field(value):
            data = value.encode('utf-8')
            assert len(data) < 128
            return bytes([len(data)]) + data

        header = b'ACW1' + b''.join(map(field, ('guid', build, 'version', 'test')))
        return io.BytesIO(header + b''.join(rows))

    @staticmethod
    def event(kind, frame, payload=b''):
        return struct.pack('<Bid', kind, frame, frame / 10) + payload

    def scene(self, kind=1, frame=1, handle=12):
        return self.event(kind, frame, struct.pack('<Q', handle) + b'\x04Path')

    def step(self, frame, space, x, world=True):
        return self.event(5, frame, struct.pack('<QB?qqq', frame, space, world, x, 0, 0))

    def render(self, frame, x, *, scene=12, hero=22, fade=0, touch=1, scripted=False,
               collider=32, ground=0, duration=.031):
        return self.event(6, frame, struct.pack(
            '<QQ12fi?Qf', scene, hero, x, 1.05, 0, 0, 2, -3, 0, 0, 0, 1,
            fade, duration, touch, scripted, collider, ground))

    def rows(self):
        return [self.scene(), self.step(2, 18, 0), self.render(2, 0),
                self.step(3, 1, 620), self.render(3, .62, duration=.071),
                self.step(4, 18, 0), self.render(4, 0), self.event(7, 5)]

    def audit(self, rows, **changes):
        options = dict(first=2, last=4, spaces=[18, 1, 18], max_step_mm=620,
                       source='touch', build=self.build)
        options.update(changes)
        return trace.audit_exterior(self.stream(*rows), **options)

    def test_window_and_frame_statistics(self):
        result = self.audit(self.rows())
        self.assertEqual(result['spaces'], [18, 1, 18])
        self.assertEqual((result['renders'], result['steps']), (3, 3))
        self.assertEqual(result['over_50_ms'], 1)
        self.assertAlmostEqual(result['p95_ms'], 71, places=3)
        self.assertAlmostEqual(result['max_render_mm'], 620, places=2)

    def test_additive_load_unload_cannot_hide_behind_same_active_scene(self):
        rows = self.rows()
        rows[3:3] = [self.scene(2, 3, 92), self.scene(3, 3, 92)]
        with self.assertRaisesRegex(ValueError, 'loaded'):
            self.audit(rows)

    def test_positive_control_before_window_and_load_on_last_frame(self):
        rows = self.rows()
        rows[:1] = [self.scene(handle=11), self.scene(2), self.scene(4), self.scene(3, 1, 11)]
        self.assertEqual(self.audit(rows)['scene'], 12)
        rows.insert(-1, self.scene(2, 4, 77))
        with self.assertRaisesRegex(ValueError, 'loaded'):
            self.audit(rows)

    def test_pause_eof_is_decodable_but_never_a_closed_walk(self):
        rows = self.rows()[:-1] + [self.event(10, 5)]
        trace.read_trace(self.stream(*rows), io.StringIO())
        with self.assertRaisesRegex(ValueError, 'closed'):
            self.audit(rows)
        with self.assertRaisesRegex(ValueError, 'pause'):
            self.audit(rows[:3] + [self.event(10, 2)] + rows[3:-1] + [self.event(7, 5)])

    def test_invalidated_frame_fails_with_its_number(self):
        for fields in (dict(scene=13), dict(hero=23), dict(fade=.01), dict(scripted=True),
                       dict(collider=0), dict(ground=.08), dict(ground=float('nan')),
                       dict(duration=0), dict(duration=float('inf'))):
            with self.subTest(fields=fields), self.assertRaisesRegex(ValueError, 'frame 3'):
                rows = self.rows()
                rows[4] = self.render(3, .62, **fields)
                self.audit(rows)

    def test_frame_gaps_duplicates_and_missing_last_frame(self):
        rows = self.rows()
        for changed in (rows[:4] + rows[5:], rows[:4] + rows[4:5] + rows[4:], rows[:-2] + rows[-1:]):
            with self.assertRaises(ValueError):
                self.audit(changed)

    def test_jump_in_either_projection_even_when_scene_stays_active(self):
        for index, change in ((3, self.step(3, 1, 621)), (3, self.step(3, 1, 620, False)),
                              (4, self.render(3, .621)), (4, self.render(3, float('nan')))):
            with self.subTest(index=index), self.assertRaisesRegex(ValueError, 'frame 3'):
                rows = self.rows()
                rows[index] = change
                self.audit(rows)

    def test_order_and_input_must_come_from_capture(self):
        with self.assertRaisesRegex(ValueError, 'route'):
            self.audit(self.rows(), spaces=[18, 2, 18])
        rows = self.rows()
        for index in (2, 4, 6):
            rows[index] = self.render(index // 2 + 1, .62 if index == 4 else 0, touch=0)
        with self.assertRaisesRegex(ValueError, 'touch'):
            self.audit(rows)

    def test_editor_route_cannot_pass_as_device_input(self):
        rows = self.rows()
        for index in (2, 4, 6):
            rows[index] = self.render(index // 2 + 1, .62 if index == 4 else 0, scripted=True)
        self.assertEqual(self.audit(rows, source='scripted', build=None)['source'], 'scripted')
        with self.assertRaisesRegex(ValueError, 'source'):
            self.audit(rows)

    def test_build_identity_and_final_record_must_match(self):
        for build in (None, 'unknown', 'ac1-aaaaaaaaaaaaaaaa'):
            with self.subTest(build=build), self.assertRaisesRegex(ValueError, 'build'):
                self.audit(self.rows(), build=build)
        with self.assertRaisesRegex(ValueError, 'after final'):
            self.audit(self.rows() + [self.event(7, 6)])

    def test_a_still_loaded_scene_from_before_the_window_is_visible_to_the_audit(self):
        rows = self.rows()
        rows.insert(1, self.scene(2, 1, 80))
        with self.assertRaisesRegex(ValueError, 'scene'):
            self.audit(rows)

    def test_core_and_hero_can_each_walk_smoothly_in_different_places(self):
        rows = self.rows()
        for index in (2, 4, 6):
            x = .62 if index == 4 else 0
            rows[index] = self.render(index // 2 + 1, x + 196.7)
        with self.assertRaisesRegex(ValueError, 'projection'):
            self.audit(rows)

    def test_two_ticks_cannot_claim_a_crossing_that_was_never_rendered(self):
        rows = self.rows()
        rows.insert(4, self.step(3, 18, 0))
        with self.assertRaisesRegex(ValueError, 'route'):
            self.audit(rows)

    def test_render_time_cannot_reverse_or_be_non_finite(self):
        for seconds in (float('nan'), .01):
            rows = self.rows()
            rows[4] = rows[4][:5] + struct.pack('<d', seconds) + rows[4][13:]
            with self.assertRaisesRegex(ValueError, 'order'):
                self.audit(rows)

    def test_realtime_pause_outside_selected_interval_is_allowed(self):
        rows = self.rows()
        rows[1:1] = [self.event(10, 1), self.event(11, 1)]
        self.assertEqual(self.audit(rows)['renders'], 3)

    def test_first_render_needs_a_step_in_the_same_window(self):
        rows = [self.scene(), self.step(1, 18, 100000), self.render(2, 0),
                self.step(3, 18, 0), self.render(3, 0), self.step(4, 1, 620),
                self.render(4, .62), self.step(5, 18, 0), self.render(5, 0),
                self.event(7, 6)]
        with self.assertRaisesRegex(ValueError, 'frame 2.*step'):
            self.audit(rows, last=5)
        self.assertEqual(self.audit(rows, first=3, last=5)['paired_frames'], 3)

    def test_equal_camera_timestamps_cannot_show_elapsed_time(self):
        rows = self.rows()
        for index in (3, 4):
            rows[index] = rows[index][:5] + struct.pack('<d', .2) + rows[index][13:]
        with self.assertRaisesRegex(ValueError, 'frame 3.*timestamp'):
            self.audit(rows)

    def test_camera_gaps_are_independent_of_unscaled_frame_times(self):
        rows = self.rows()
        for index in (5, 6, 7):
            rows[index] = rows[index][:5] + struct.pack('<d', 4.5) + rows[index][13:]
        result = self.audit(rows)
        self.assertAlmostEqual(result['p95_ms'], 71, places=3)
        gaps = result['render_gaps']
        self.assertEqual(gaps['count'], 2)
        self.assertAlmostEqual(gaps['window_ms'], 4300)
        self.assertAlmostEqual(gaps['p95_ms'], 4200)
        self.assertAlmostEqual(gaps['max_ms'], 4200)
        self.assertEqual(gaps['max_at_frame'], 4)
        self.assertIsNone(result['initial_scene_inventory'])
