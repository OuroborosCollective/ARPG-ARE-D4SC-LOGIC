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
               collider=32, ground=0, duration=.031, feet=0):
        return self.event(6, frame, struct.pack(
            '<QQ12fi?Qf', scene, hero, x, 1.05 + feet, 0, 0, 2, -3, 0, 0, 0, 1,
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

    # The Core parks the departure clock and keeps its Space until arrival.
    # These are ACW1 fixtures, independent of the authored gate dimensions.
    def retreat(self, start=1, *, distances=None, shown=None, lifts=(7, 8),
                missing=(), lateral=None, scripted=False, ticks=None, core_mm=None, foot_mm=None):
        origin, sign = (-26400, -1) if start == 1 else (-43000, 1)
        if distances is None:
            distances = [-500, 0, 500, 1000, 1500, 1500, 1500, 1000, 500, 0, -500]
        if shown is None:
            shown = distances
        rows = [self.scene()]
        for frame, distance in enumerate(distances, 2):
            x = (lateral or {}).get(frame, 0)
            if frame not in missing:
                y = (core_mm or {}).get(frame, 178)
                rows.append(self.event(5, frame, struct.pack(
                    '<QB?qqq', (ticks or {}).get(frame, 42), start, True, x, y, origin + sign * distance)))
            z = origin + sign * shown[frame - 2]
            floor = (foot_mm or {}).get(frame, 178) / 1000
            rows.append(self.event(6, frame, struct.pack(
                '<QQ12fi?Qf', 12, 22, x / 1000, 1.05 + floor, z / 1000, 0, 2, -3,
                0, 0, 0, 1, 0, .1, int(frame not in lifts), scripted, 32, floor)))
        rows.append(self.event(7, len(distances) + 2))
        return rows

    def turn(self, rows, start=1, **changes):
        options = dict(spaces=[start], last=struct.unpack_from('<i', rows[-1], 1)[0] - 1,
                       pilgrim_turn_mm=(-28100, -27700) if start == 1 else (-41700, -41300))
        options.update(changes)
        return self.audit(rows, **options)

    def test_return_in_departure_space_requires_a_separate_gate_check(self):
        rows = self.retreat()
        with self.assertRaisesRegex(ValueError, 'route'):
            self.audit(rows, spaces=[1], last=12)
        self.assertNotIn('pilgrim_turn', self.audit(self.rows()))
        for space, z in ((1, -27900), (18, -41500)):
            result = self.turn(self.retreat(space), space)
            self.assertEqual(result['spaces'], [space])
            self.assertEqual(result['paired_frames'], 11)
            turn = result['pilgrim_turn']
            self.assertEqual((turn['stop_first'], turn['stop_last'], turn['z_mm']), (7, 8, z))

    def test_scripted_retreat_keeps_its_source_and_needs_no_device_receipt(self):
        rows = self.retreat(scripted=True)
        result = self.turn(rows, source='scripted', build=None)
        self.assertEqual(result['source'], 'scripted')
        with self.assertRaisesRegex(ValueError, 'source'):
            self.turn(rows)

    def test_scripted_traversal_and_gate_turn_accept_zero_touches(self):
        rows = self.rows()
        for index in (2, 4, 6):
            rows[index] = self.render(index // 2 + 1, .62 if index == 4 else 0,
                                      touch=0, scripted=True)
        self.assertEqual(self.audit(rows, source='scripted', build=None)['touch_frames'], 0)
        turn = self.turn(self.retreat(scripted=True, lifts=range(2, 13)), source='scripted', build=None)
        self.assertEqual(turn['touch_frames'], 0)
        self.assertEqual(turn['pilgrim_turn']['stop_last'], 8)
        with self.assertRaisesRegex(ValueError, 'stop'):
            self.turn(self.retreat(scripted=True, lifts=range(2, 13), missing=(7, 8)),
                      source='scripted', build=None)

    def test_interpolated_frames_do_not_count_as_stationary_core_samples(self):
        for missing in ((7,), (8,), (7, 8)):
            with self.subTest(missing=missing), self.assertRaisesRegex(ValueError, 'stop'):
                self.turn(self.retreat(missing=missing), last=12)

    def test_high_render_rate_allows_intervening_stationary_frames(self):
        distances = [-500, 0, 500, 1000, 1500, 1500, 1500, 1500, 1000, 500, 0, -500]
        rows = self.retreat(distances=distances, missing=(8,), lifts=(7, 8, 9))
        turn = self.turn(rows, last=13)['pilgrim_turn']
        self.assertEqual((turn['stop_first'], turn['stop_last']), (7, 9))
        with self.assertRaisesRegex(ValueError, 'stop'):
            self.turn(self.retreat(distances=distances, missing=(8,), lifts=(7, 9)), last=13)

    def test_turn_needs_motion_with_touch_on_each_leg_and_a_release(self):
        for lifts in ((), (7,), tuple(range(2, 9)), tuple(range(7, 13))):
            with self.subTest(lifts=lifts), self.assertRaisesRegex(ValueError, 'stop|touch'):
                self.turn(self.retreat(lifts=lifts))

    def test_hero_cannot_slide_during_a_stationary_core_hold_or_vice_versa(self):
        drift = [-500, 0, 500, 1000, 1500, 1500, 1480, 1000, 500, 0, -500]
        for field in ('distances', 'shown'):
            with self.subTest(field=field), self.assertRaisesRegex(ValueError, 'stop'):
                self.turn(self.retreat(**{field: drift}))

    def test_wrong_gate_location_lane_and_route_are_rejected(self):
        for bounds in ((-30000, -29500), (-24000, -23000), (-50000, -30000),
                       (-27000, -29000), (-28000, -28000)):
            with self.subTest(bounds=bounds), self.assertRaisesRegex(ValueError, 'gate'):
                self.turn(self.retreat(), pilgrim_turn_mm=bounds)
        with self.assertRaisesRegex(ValueError, 'lane'):
            self.turn(self.retreat(lateral={7: 451}))
        for spaces in ([2], [1, 18], [18, 1, 18]):
            with self.subTest(spaces=spaces), self.assertRaisesRegex(ValueError, 'gate'):
                self.turn(self.retreat(), spaces=spaces)

    def test_both_views_must_leave_the_gate_and_return_to_the_departure_side(self):
        for index in (0, -1):
            partial = [-500, 0, 500, 1000, 1500, 1500, 1500, 1000, 500, 0, -500]
            partial[index] = 50
            for field in ('distances', 'shown'):
                with self.subTest(index=index, field=field), self.assertRaisesRegex(ValueError, 'side'):
                    self.turn(self.retreat(**{field: partial}))

    def test_hidden_core_excursion_cannot_be_averaged_out_at_the_camera(self):
        rows = self.retreat()
        rows.insert(11, self.event(5, 7, struct.pack('<QB?qqq', 42, 1, True, 0, 178, -28200)))
        with self.assertRaisesRegex(ValueError, 'gate'):
            self.turn(rows, last=12)

    def test_same_space_does_not_exempt_scene_pause_build_or_cover_checks(self):
        for extra in (self.scene(2, 7, 99), self.event(10, 7)):
            rows = self.retreat()
            rows.insert(11, extra)
            with self.assertRaisesRegex(ValueError, 'frame 7'):
                self.turn(rows, last=12)
        with self.assertRaisesRegex(ValueError, 'build'):
            self.turn(self.retreat(), build=None)
        with self.assertRaisesRegex(ValueError, 'closed'):
            self.turn(self.retreat()[:-1] + [self.event(10, 13)])

    def test_turn_cli_reports_the_observed_stop(self):
        import json
        import subprocess
        import sys
        import tempfile

        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / 'fixture.bin'
            path.write_bytes(self.stream(*self.retreat()).getvalue())
            args = [sys.executable, trace.__file__, str(path), '--audit', 'touch', '--frames', '2', '12',
                    '--spaces', '1', '--build', self.build, '--max-step-mm', '620',
                    '--pilgrim-turn-mm', '-28100', '-27700']
            run = subprocess.run(args, capture_output=True, text=True, check=False)
            self.assertEqual(run.returncode, 0, run.stderr)
            self.assertEqual(json.loads(run.stdout)['pilgrim_turn']['z_mm'], -27900)

    def test_lateral_motion_in_both_projections_is_not_a_stationary_stop(self):
        for offsets in ({7: 120, 8: 160}, {8: 12}):
            with self.subTest(offsets=offsets), self.assertRaisesRegex(ValueError, 'stop'):
                self.turn(self.retreat(lateral=offsets))

    def test_step_after_last_camera_does_not_count_as_a_return(self):
        rows = self.retreat()
        rows.insert(-1, self.event(5, 12, struct.pack('<QB?qqq', 42, 1, True, 0, 178, -25800)))
        with self.assertRaisesRegex(ValueError, 'frame 12.*after render'):
            self.turn(rows)

    def test_south_gate_marker_cannot_be_reached_without_motion_input_in_the_lane(self):
        lifts = tuple(range(3, 12))
        with self.assertRaisesRegex(ValueError, 'touch'):
            self.turn(self.retreat(lifts=lifts))

    def test_gate_tick_is_parked_during_approach_stop_and_retreat(self):
        for space in (1, 18):
            for frame in (5, 7, 8, 10):
                for tick in (41, 43):
                    with self.subTest(space=space, frame=frame, tick=tick):
                        with self.assertRaisesRegex(ValueError, f'frame {frame}.*tick'):
                            self.turn(self.retreat(space, ticks={frame: tick}), space)

    def test_gate_checks_intermediate_steps_before_the_same_render(self):
        rows = self.retreat()
        second_idle = next(i for i, row in enumerate(rows)
                           if row[0] == 5 and struct.unpack_from('<i', row, 1)[0] == 8)
        rows.insert(second_idle, self.event(5, 8, struct.pack('<QB?qqq', 43, 1, True, 0, 178, -27900)))
        with self.assertRaisesRegex(ValueError, 'frame 8.*tick'):
            self.turn(rows)

    def test_ordinary_district_ticks_outside_the_lane_may_advance(self):
        for space in (1, 18):
            rows = self.retreat(space, ticks={2: 41, 12: 43})
            self.assertEqual(self.turn(rows, space)['pilgrim_turn']['stop_last'], 8)

    def test_moving_hero_and_floor_together_cannot_hide_a_vertical_jump(self):
        for space in (1, 18):
            for frame in (5, 7, 9):
                for delta in (-178, -26, 26, 178):
                    with self.subTest(space=space, frame=frame, delta=delta), self.assertRaisesRegex(
                            ValueError, f'frame {frame}.*height'):
                        self.turn(self.retreat(space, foot_mm={frame: 178 + delta}), space)

    def test_turn_checks_height_on_interpolated_frames_too(self):
        distances = [-500, 0, 500, 1000, 1500, 1500, 1500, 1500, 1000, 500, 0, -500]
        rows = self.retreat(distances=distances, missing=(8,), lifts=(7, 8, 9), foot_mm={8: 0})
        with self.assertRaisesRegex(ValueError, 'frame 8.*height'):
            self.turn(rows)

    def test_same_paving_point_has_one_core_height_even_between_renders(self):
        for space, z in ((1, -27900), (18, -41500)):
            rows = self.retreat(space)
            idle = next(i for i, row in enumerate(rows)
                        if row[0] == 5 and struct.unpack_from('<i', row, 1)[0] == 8)
            rows.insert(idle, self.event(5, 8, struct.pack('<QB?qqq', 42, space, True, 0, 0, z)))
            with self.subTest(space=space), self.assertRaisesRegex(ValueError, 'frame 8.*height'):
                self.turn(rows, space)

    def test_village_plane_change_is_distinct_from_a_displayed_step(self):
        # Outside the strip the village uses a flat Core plane and the feet
        # follow the measured surface. Only the Core rises by 178 mm here.
        rows = self.retreat(core_mm={2: 0, 12: 0}, foot_mm={5: 202})
        audit = self.turn(rows)
        vertical = audit['vertical']
        self.assertEqual(vertical['core']['max_mm'], 178)
        self.assertEqual(vertical['core']['frame'], 3)
        for key in ('feet', 'ground'):
            self.assertAlmostEqual(vertical[key]['max_mm'], 24, places=3)
            self.assertEqual(vertical[key]['frame'], 5)
        self.assertAlmostEqual(audit['pilgrim_turn']['max_height_gap_mm'], 24, places=3)

    def test_route_reports_vertical_changes_without_assuming_a_flat_world(self):
        rows = self.rows()
        rows[4] = self.event(6, 3, struct.pack(
            '<QQ12fi?Qf', 12, 22, .62, 1.228, 0, 0, 2, -3, 0, 0, 0, 1, 0, .1, 1, False, 32, .178))
        result = self.audit(rows)
        self.assertAlmostEqual(result['vertical']['feet']['max_mm'], 178, places=3)
        self.assertEqual(result['vertical']['feet']['frame'], 3)
        self.assertEqual(result['vertical']['core']['max_mm'], 0)

    def test_both_height_limits_survive_binary32_storage(self):
        for space in (1, 18):
            for delta in (-25, 25):
                with self.subTest(space=space, delta=delta):
                    audit = self.turn(self.retreat(space, foot_mm={5: 178 + delta}), space)
                    self.assertAlmostEqual(audit['pilgrim_turn']['max_height_gap_mm'], 25, places=3)

    def test_raised_hero_and_collision_together_cannot_clear_a_court_crossing(self):
        for space in (1, 18):
            for height in (50, -50):
                with self.subTest(space=space, height=height):
                    rows = self.rows()
                    if space == 18:
                        rows[1], rows[3], rows[5] = self.step(2, 1, 0), self.step(3, 18, 620), self.step(4, 1, 0)
                    rows[4] = self.render(3, .62, ground=height, feet=height, duration=.071)
                    route = [18, 1, 18] if space == 1 else [1, 18, 1]
                    with self.assertRaisesRegex(ValueError, 'frame 3.*height'):
                        self.audit(rows, spaces=route)

    def test_court_grade_may_follow_either_endpoint_of_the_displayed_step(self):
        for y in (0, .4, .8):
            rows = self.rows()
            rows[3] = self.event(5, 3, struct.pack('<QB?qqq', 3, 18, True, 620, 800, 0))
            rows[4] = self.render(3, .62, feet=y, ground=y)
            rows[5] = self.step(4, 1, 0)
            self.assertEqual(self.audit(rows, spaces=[18, 1])['renders'], 3)

    def test_trace_touch_only_while_stationary_does_not_prove_a_walk(self):
        rows = self.rows()
        rows[4] = self.render(3, .62, touch=0, duration=.071)
        rows[6] = self.render(4, 0, touch=0)
        with self.assertRaisesRegex(ValueError, 'frame 3.*touch'):
            self.audit(rows)

    def test_touch_on_the_first_leg_cannot_cover_the_return(self):
        rows = self.rows()
        rows[6] = self.render(4, 0, touch=0)
        with self.assertRaisesRegex(ValueError, 'frame 4.*touch'):
            self.audit(rows)

    def test_touch_on_moving_approach_allows_release_at_crossing(self):
        rows = [self.scene(), self.step(2, 18, 0), self.render(2, 0, touch=0),
                self.step(3, 18, 300), self.render(3, .3),
                self.step(4, 1, 620), self.render(4, .62, touch=0),
                self.step(5, 1, 300), self.render(5, .3),
                self.step(6, 18, 0), self.render(6, 0, touch=0), self.event(7, 7)]
        self.assertEqual(self.audit(rows, last=6)['touch_frames'], 2)

    def test_step_after_camera_cannot_supply_touch_coverage_on_next_frame(self):
        rows = self.rows()
        rows.insert(3, self.step(2, 18, 300))
        with self.assertRaisesRegex(ValueError, 'frame 2.*after render'):
            self.audit(rows)

    def test_initial_village_frame_must_already_be_on_its_floor(self):
        rows = self.rows()
        rows[1] = self.step(2, 1, 0)
        rows[2] = self.render(2, 0, feet=50, ground=50)
        with self.assertRaisesRegex(ValueError, 'frame 2.*height'):
            self.audit(rows, spaces=[1, 18])

    def test_core_crossing_cannot_certify_a_stationary_display(self):
        for scripted in (False, True):
            with self.subTest(scripted=scripted):
                rows = self.rows()
                for frame in (2, 3, 4):
                    rows[2 * frame - 2] = self.render(frame, 0, scripted=scripted,
                                                      duration=.071 if frame == 3 else .031)
                with self.assertRaisesRegex(ValueError, 'stationary.*route'):
                    self.audit(rows, source='scripted' if scripted else 'touch')

    def test_submillimetre_pivot_noise_is_not_a_rendered_walk(self):
        rows = self.rows()
        rows[4] = self.render(3, .0001)
        with self.assertRaisesRegex(ValueError, 'stationary.*route'):
            self.audit(rows)

    # Small ACW1 protocol cases on a measured Z interval, no device or scene data.
    def crossing(self, *, start=18, shown=None, core=None, side=None):
        steps = core or [-33400, -32900, -32400, -31900, -31900, -32400, -32900, -33400, -33400]
        visible = shown or [-33400, -33400, -32900, -32400, -31900, -31900, -32400, -32900, -33400]
        self.assertEqual(len(steps), len(visible))
        rows = [self.scene()]
        for frame, (z, hero) in enumerate(zip(steps, visible), 2):
            if start == 1:
                z, hero = -65300 - z, -65300 - hero
            space = 19 - start if 5 <= frame < 9 else start
            rows.append(self.event(5, frame, struct.pack('<QB?qqq', 42, space, True, 0, 178, z)))
            x = (side or {}).get(frame, 0)
            rows.append(self.event(6, frame, struct.pack(
                '<QQ12fi?Qf', 12, 22, x / 1000, 1.228, hero / 1000, 0, 2, -3,
                0, 0, 0, 1, 0, .1, 1, False, 32, .178)))
        rows.append(self.event(7, 11))
        return rows

    def crossing_audit(self, rows, start=18, **changes):
        options = dict(last=10, spaces=[start, 19 - start, start], pilgrim_crossing_mm=(-33000, -32300))
        options.update(changes)
        return self.audit(rows, **options)

    def test_gate_crossings_observe_both_views_in_order_with_delayed_render(self):
        for start in (18, 1):
            with self.subTest(start=start):
                result = self.crossing_audit(self.crossing(start=start), start)
                proof = result['pilgrim_crossings']
                self.assertEqual(proof['z_mm'], [-33000, -32300])
                self.assertEqual([leg['from_space'] for leg in proof['legs']], [start, 19 - start])
                self.assertEqual([leg['core'][1] for leg in proof['legs']], [5, 9])
                self.assertEqual([leg['hero'][1] for leg in proof['legs']], [6, 10])
        self.assertIsNone(self.audit(self.rows())['pilgrim_crossings'])

    def test_nearby_visible_motion_cannot_replace_the_measured_far_side_or_return(self):
        for shown in ([-33400, -32900, -32400, -32400, -32400, -32400, -32900, -33400, -33400],
                      [-33400, -32900, -32400, -31900, -31900, -32400, -32900, -32900, -32900]):
            with self.subTest(shown=shown), self.assertRaisesRegex(ValueError, 'hero.*crossing'):
                self.crossing_audit(self.crossing(shown=shown))

    def test_render_crossing_cannot_substitute_for_a_missing_core_crossing(self):
        motion = [-33400, -32900, -32400, -32400, -32400, -32400, -32900, -33400, -33400]
        with self.assertRaisesRegex(ValueError, 'core.*crossing'):
            self.crossing_audit(self.crossing(core=motion))

    def test_crossing_requires_the_measured_lane_in_both_views(self):
        with self.assertRaisesRegex(ValueError, 'hero.*crossing'):
            self.crossing_audit(self.crossing(shown=[-33400, -32900, -32400, -31900, -31900,
                                                     -32400, -32900, -33400, -33400],
                                              side=dict.fromkeys(range(2, 11), 451)))

    def test_crossing_rejects_unrelated_spaces_reversed_limits_and_turn_mode(self):
        for fields in (dict(spaces=[18, 2, 18]), dict(pilgrim_crossing_mm=(-32000, -33000)),
                       dict(pilgrim_crossing_mm=(-43000, -31000)), dict(pilgrim_turn_mm=(-33000, -32300))):
            with self.subTest(fields=fields), self.assertRaisesRegex(ValueError, 'gate|crossing'):
                self.crossing_audit(self.crossing(), **fields)

    def test_crossing_cli_accepts_a_surveyed_round_trip_and_rejects_wrong_arch(self):
        import json
        import subprocess
        import sys
        import tempfile

        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / 'fixture.bin'
            path.write_bytes(self.stream(*self.crossing()).getvalue())
            args = [sys.executable, trace.__file__, str(path), '--audit', 'touch', '--frames', '2', '10',
                    '--spaces', '18', '1', '18', '--build', self.build, '--max-step-mm', '620',
                    '--pilgrim-crossing-mm']
            run = subprocess.run(args + ['-33000', '-32300'], capture_output=True, text=True)
            self.assertEqual(run.returncode, 0, run.stderr)
            self.assertEqual(len(json.loads(run.stdout)['pilgrim_crossings']['legs']), 2)
            wrong = subprocess.run(args + ['-35000', '-34000'], capture_output=True, text=True)
            self.assertEqual(wrong.returncode, 2)
            self.assertIn('missing measured gate crossing', wrong.stderr)

    # ACW2 extends the initial scene record. These are codec fixtures only.
    @staticmethod
    def initial2(scenes, *, editor=False, path='Path', handle=12):
        def text(value):
            raw = value.encode('utf-8')
            assert len(raw) < 128
            return bytes([len(raw)]) + raw

        data = struct.pack('<Q', handle) + text(path) + struct.pack('<?i', editor, len(scenes))
        for key, asset, name, loaded in scenes:
            data += struct.pack('<Q', key) + text(asset) + text(name) + struct.pack('<?', loaded)
        return ExteriorWindowTests.event(1, 1, data)

    def audit2(self, rows, **changes):
        options = dict(first=2, last=4, spaces=[18, 1, 18], max_step_mm=620,
                       source='touch', build=self.build)
        options.update(changes)
        return trace.audit_exterior(io.BytesIO(b'ACW2' + self.stream(*rows).getvalue()[4:]), **options)

    entry = (12, 'Path', 'AshenEntry', True)
    runner = (77, '', 'TestRunner', True)

    def editor_rows(self):
        initial = self.initial2([self.runner, (12, '', 'AshenEntry', True)], editor=True, path='')
        rows = self.rows()
        rows[0] = initial
        for i, x in ((2, 0), (4, .62), (6, 0)):
            rows[i] = self.render(i // 2 + 1, x, scripted=True)
        return rows

    def test_legacy_walk_remains_readable_but_cannot_supply_an_inventory(self):
        self.assertIsNone(self.audit(self.rows())['initial_scene_inventory'])
        with self.assertRaisesRegex(ValueError, 'inventory'):
            self.audit(self.rows(), require_inventory=True)

    def test_initial_inventory_is_bound_to_the_recorded_scene(self):
        rows = self.rows()
        rows[0] = self.initial2([self.entry])
        result = self.audit2(rows, require_inventory=True)
        self.assertEqual(result['initial_scene_inventory'],
                         [dict(scene=12, path='Path', name='AshenEntry', loaded=True)])
        self.assertFalse(result['editor'])
        self.assertEqual(result['alternate_renders'], 0)
        self.assertEqual(result['format'], 'ACW2')

    def test_preloaded_scene_is_detected_even_without_a_scene_change(self):
        rows = self.rows()
        rows[0] = self.initial2([self.entry, (77, 'Wood', 'Wildwood', True)])
        with self.assertRaisesRegex(ValueError, 'loaded scene set'):
            self.audit2(rows)
        # A real unload before the selected window removes it from that set.
        rows.insert(1, self.scene(3, 1, 77)[:-5] + b'\x04Wood')
        self.assertEqual(len(self.audit2(rows)['initial_scene_inventory']), 2)

    def test_malformed_or_different_initial_inventory_is_rejected(self):
        for inventory in ([], [self.runner], [self.entry, self.entry], [self.entry, (0, '', 'Test', True)],
                          [(12, 'Elsewhere', 'AshenEntry', True)]):
            with self.subTest(inventory=inventory), self.assertRaisesRegex(ValueError, 'inventory'):
                self.audit2([self.initial2(inventory)] + self.rows()[1:])
        for count in (-1, 2147483647):
            with self.assertRaisesRegex(ValueError, 'inventory'):
                self.audit2([self.initial2([])[:-4] + struct.pack('<i', count)] + self.rows()[1:])
        with self.assertRaisesRegex(ValueError, 'truncated'):
            self.audit2([self.initial2([self.entry])[:-1]])

    def test_pending_scene_must_finish_loading_before_the_walk(self):
        rows = self.rows()
        rows[0] = self.initial2([(12, 'Path', 'AshenEntry', False)])
        with self.assertRaisesRegex(ValueError, 'loaded scene set'):
            self.audit2(rows)
        rows.insert(1, self.scene(2, 1, 12))
        self.assertEqual(self.audit2(rows)['scene'], 12)

    def test_editor_runner_requires_exact_separate_handle_and_scripted_source(self):
        rows = self.editor_rows()
        for handle in (None, 12, 50, 0):
            with self.subTest(handle=handle), self.assertRaisesRegex(ValueError, 'runner|loaded scene set'):
                self.audit2(rows, source='scripted', editor_runner=handle)
        result = self.audit2(rows, source='scripted', editor_runner=77)
        self.assertEqual(result['editor_runner'], 77)
        self.assertEqual(result['path'], '')
        self.assertEqual(len(result['initial_scene_inventory']), 2)
        rows[0] = self.initial2([self.runner, (12, '', 'Wrong', True)], editor=True, path='')
        with self.assertRaisesRegex(ValueError, 'scene'):
            self.audit2(rows, source='scripted', editor_runner=77)

    def test_no_editor_exception_for_device_or_legacy_files(self):
        rows = self.rows()
        rows[0] = self.initial2([self.entry, self.runner])
        with self.assertRaisesRegex(ValueError, 'runner'):
            self.audit2(rows, editor_runner=77)
        rows[0] = self.initial2([self.entry], editor=True)
        with self.assertRaisesRegex(ValueError, 'editor'):
            self.audit2(rows)
        with self.assertRaisesRegex(ValueError, 'runner'):
            self.audit(self.rows(), editor_runner=77)
        rows = self.editor_rows()
        rows[0] = self.initial2([self.entry, self.runner])
        with self.assertRaisesRegex(ValueError, 'runner'):
            self.audit2(rows, source='scripted', editor_runner=77)

    def test_alternate_target_cannot_replace_or_duplicate_a_gameplay_frame(self):
        rows = self.editor_rows()
        opts = dict(source='scripted', editor_runner=77)
        other = b'\x0c' + rows[4][1:]
        for index in (4, 5):
            result = self.audit2(rows[:index] + [other] + rows[index:], **opts)
            self.assertEqual((result['renders'], result['alternate_renders']), (3, 1))
        for changed in (rows[:4] + [other] + rows[5:], rows[:4] + [rows[4]] + rows[4:]):
            with self.assertRaisesRegex(ValueError, 'missing or duplicate'):
                self.audit2(changed, **opts)
        rows = self.rows()
        rows[0] = self.initial2([self.entry])
        with self.assertRaisesRegex(ValueError, 'alternate'):
            self.audit2(rows[:4] + [b'\x0c' + rows[4][1:]] + rows[4:])
        with self.assertRaisesRegex(ValueError, 'unknown record type'):
            self.audit(self.rows()[:4] + [other] + self.rows()[4:])

    def test_alternate_target_cannot_hide_a_changed_hero_or_scene(self):
        rows = self.editor_rows()
        for change in (dict(hero=23), dict(scene=33), dict(scripted=False)):
            with self.subTest(change=change), self.assertRaisesRegex(ValueError, 'alternate'):
                other = b'\x0c' + self.render(3, .62, **dict({'scripted': True}, **change))[1:]
                self.audit2(rows[:4] + [other] + rows[4:], source='scripted', editor_runner=77)

    def test_csv_preserves_initial_inventory_and_alternate_pose(self):
        import contextlib
        import csv
        import json
        rows = self.editor_rows()
        rows.insert(4, b'\x0c' + rows[4][1:])
        out = io.StringIO()
        with contextlib.redirect_stderr(io.StringIO()):
            trace.read_trace(io.BytesIO(b'ACW2' + self.stream(*rows).getvalue()[4:]), out)
        decoded = list(csv.DictReader(io.StringIO(out.getvalue())))
        self.assertEqual(len(json.loads(decoded[0]['initial_scene_inventory'])), 2)
        self.assertEqual(decoded[4]['event'], 'alternate')
        self.assertAlmostEqual(float(decoded[4]['hero_x']), .62, places=5)

    def test_runner_cannot_waive_an_arbitrary_exterior_or_a_reused_handle(self):
        rows = self.editor_rows()
        opts = dict(source='scripted', editor_runner=77)
        rows[0] = self.initial2([self.runner, (12, 'Path', 'OtherExterior', True)], editor=True)
        with self.assertRaisesRegex(ValueError, 'runner|scene'):
            self.audit2(rows, **opts)
        rows = self.editor_rows()
        rows[1:1] = [self.scene(3, 1, 77), self.scene(2, 1, 77)]
        with self.assertRaisesRegex(ValueError, 'runner'):
            self.audit2(rows, **opts)

    def test_pending_slot_cannot_switch_asset_before_the_window(self):
        rows = self.rows()
        rows[0] = self.initial2([(12, 'Path', 'AshenEntry', False)])
        rows.insert(1, self.scene(2, 1, 12)[:-5] + b'\x04Wood')
        with self.assertRaisesRegex(ValueError, 'scene'):
            self.audit2(rows)

    def test_cli_keeps_the_editor_control_separate_from_device_audits(self):
        import json
        import subprocess
        import sys
        import tempfile

        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / 'editor.bin'
            path.write_bytes(b'ACW2' + self.stream(*self.editor_rows()).getvalue()[4:])
            args = [sys.executable, trace.__file__, str(path), '--frames', '2', '4',
                    '--spaces', '18', '1', '18', '--build', self.build, '--max-step-mm', '620',
                    '--require-inventory', '--editor-runner', '77']
            ok = subprocess.run(args + ['--audit', 'scripted'], capture_output=True, text=True)
            self.assertEqual(ok.returncode, 0, ok.stderr)
            self.assertEqual(json.loads(ok.stdout)['editor_runner'], 77)
            for rest in ([], ['--audit', 'touch']):
                wrong = subprocess.run(args + rest, capture_output=True, text=True)
                self.assertEqual(wrong.returncode, 2)
                self.assertFalse(wrong.stdout)

    def whole_rows(self, first=2):
        initial = self.editor_rows()[0]
        rows = [initial]
        for frame, (space, x) in enumerate(((18, 0), (1, 620), (18, 0)), first):
            rows.append(self.step(frame, space, x))
            rows.append(self.render(frame, x / 1000, scripted=True))
        return rows + [self.event(7, first + 2)]

    def test_whole_capture_binds_inventory_to_the_first_step(self):
        options = dict(source='scripted', editor_runner=77)
        for first in (1, 2, 3, 102):
            rows = self.whole_rows(first)
            with self.subTest(first=first):
                window = dict(first=first, last=first + 2, **options)
                self.assertEqual(self.audit2(rows, **window)['paired_frames'], 3)
                if first in (1, 2):
                    self.assertTrue(self.audit2(rows, require_whole=True, **window)['whole_capture'])
                else:
                    with self.assertRaisesRegex(ValueError, 'initial frame'):
                        self.audit2(rows, require_whole=True, **window)

    def test_whole_capture_closes_on_the_last_gameplay_render(self):
        options = dict(source='scripted', editor_runner=77)
        for close in (5, 50, 500):
            rows = self.whole_rows()
            rows[-1] = self.event(7, close)
            with self.subTest(close=close):
                self.assertEqual(self.audit2(rows, **options)['paired_frames'], 3)
                with self.assertRaisesRegex(ValueError, 'close frame'):
                    self.audit2(rows, require_whole=True, **options)

    def test_whole_capture_cannot_trim_a_leading_render_or_trailing_step(self):
        options = dict(source='scripted', editor_runner=77)
        rows = self.editor_rows()
        proof = self.audit2(self.whole_rows(), require_whole=True, **options)
        self.assertTrue(proof['whole_capture'])
        self.assertEqual(proof['paired_frames'], 3)
        # A selected sub-window can be valid even when the recorder opened
        # after the first tick or remained attached for one more Update.
        for bad in (rows[:1] + [self.render(1, 0, scripted=True)] + rows[1:],
                    rows[:-1] + [self.step(5, 18, 0), rows[-1]],
                    rows[:1] + [self.event(10, 1), self.event(11, 1)] + rows[1:]):
            with self.subTest(size=len(bad)):
                self.assertEqual(self.audit2(bad, **options)['paired_frames'], 3)
                with self.assertRaisesRegex(ValueError, 'outside the whole capture'):
                    self.audit2(bad, require_whole=True, **options)

    def test_whole_capture_needs_inventory_and_bound_gameplay_views(self):
        with self.assertRaisesRegex(ValueError, 'inventory'):
            self.audit(self.rows(), require_whole=True)
        rows = self.whole_rows()
        for index, frame in ((1, 2), (-1, 4)):
            other = bytes([12]) + self.render(frame, 0, scripted=True)[1:]
            with self.subTest(frame=frame), self.assertRaisesRegex(ValueError, 'boundary'):
                self.audit2(rows[:index] + [other] + rows[index:], require_whole=True,
                            source='scripted', editor_runner=77)

    def test_cli_reports_complete_capture_and_rejects_the_cut_window(self):
        import json
        import subprocess
        import sys
        import tempfile

        with tempfile.TemporaryDirectory() as root:
            path = Path(root) / 'walk.bin'
            args = [sys.executable, trace.__file__, str(path), '--audit', 'scripted',
                    '--frames', '2', '4', '--spaces', '18', '1', '18', '--max-step-mm', '620',
                    '--editor-runner', '77', '--require-whole']
            rows = self.whole_rows()
            path.write_bytes(b'ACW2' + self.stream(*rows).getvalue()[4:])
            ok = subprocess.run(args, capture_output=True, text=True)
            self.assertEqual(ok.returncode, 0, ok.stderr)
            self.assertTrue(json.loads(ok.stdout)['whole_capture'])
            rows = self.editor_rows()
            rows.insert(-1, self.step(5, 18, 0))
            path.write_bytes(b'ACW2' + self.stream(*rows).getvalue()[4:])
            bad = subprocess.run(args, capture_output=True, text=True)
            self.assertEqual(bad.returncode, 2)
            self.assertIn('outside the whole capture', bad.stderr)
            self.assertFalse(bad.stdout)

    def test_initial_frame_must_be_nonnegative_even_if_a_second_initial_follows(self):
        for version in ('ACW1', 'ACW2'):
            rows = self.rows()
            if version == 'ACW2':
                rows[0] = self.initial2([self.entry])
            audit = self.audit2 if version == 'ACW2' else self.audit
            negative = rows[0][:1] + struct.pack('<id', -1, 0) + rows[0][13:]
            for rest in (rows, rows[1:]):
                with self.subTest(version=version, duplicate=len(rest)), self.assertRaisesRegex(ValueError, 'frame -1'):
                    audit([negative] + rest)
            with self.assertRaisesRegex(ValueError, 'exactly one initial'):
                audit([rows[0]] + rows)

    def test_acw2_unload_requires_an_observed_scene_even_outside_the_interval(self):
        rows = self.rows()
        rows[0] = self.initial2([self.entry])
        for idx, frame in ((1, 1), (-1, 5)):
            with self.subTest(frame=frame), self.assertRaisesRegex(ValueError, 'unload'):
                self.audit2(rows[:idx] + [self.scene(3, frame, 77)] + rows[idx:])
        pair = [self.scene(2, 1, 77), self.scene(3, 1, 77)]
        self.assertEqual(self.audit2(rows[:1] + pair + rows[1:])['scene'], 12)
        with self.assertRaisesRegex(ValueError, 'unload'):
            self.audit2(rows[:1] + pair + [pair[-1]] + rows[1:])
        # ACW1 could never enumerate the scenes present before recording.
        self.assertIsNone(self.audit(self.rows()[:1] + [pair[-1]] + rows[1:])['initial_scene_inventory'])

    def test_runner_handle_cannot_hide_a_preloaded_world_asset(self):
        opts = dict(source='scripted', editor_runner=77)
        for path, name in (('Assets/Scenes/Wildwood.unity', 'Wildwood'), ('', 'Wildwood'),
                           ('Assets/Scenes/Wildwood.unity', 'TestRunner'), ('', ''),
                           ('Assets/TestRunner.unity', 'TestRunner')):
            rows = self.editor_rows()
            rows[0] = self.initial2([(77, path, name, True), (12, '', 'AshenEntry', True)], editor=True, path='')
            with self.subTest(path=path, name=name), self.assertRaisesRegex(ValueError, 'runner'):
                self.audit2(rows, **opts)
        rows[0] = self.initial2([self.runner, (12, 'Wildwood', 'AshenEntry', True)],
                                editor=True, path='Wildwood')
        with self.assertRaisesRegex(ValueError, 'fixture scene'):
            self.audit2(rows, **opts)

    def test_generated_runner_must_match_its_independent_unity_log_path_and_name(self):
        opts = dict(source='scripted', editor_runner=77)
        name = 'InitTestScene10adde67-5db2-4e83-931f-56830adfb76a'
        asset = 'Assets/' + name + '.unity'
        rows = self.editor_rows()
        rows[0] = self.initial2([(77, asset, name, True), (12, '', 'AshenEntry', True)], editor=True, path='')
        with self.assertRaisesRegex(ValueError, 'runner'):
            self.audit2(rows, **opts)
        self.assertEqual(self.audit2(rows, editor_runner_scene=asset, **opts)['editor_runner'], 77)
        with self.assertRaisesRegex(ValueError, 'runner'):
            self.audit2(rows, editor_runner_scene=asset.replace('10adde67', '10adde68'), **opts)
        for path, actual in ((asset, 'Wildwood'), (asset, name + 'Extra'),
                             ('Assets/Scenes/Wildwood.unity', 'Wildwood'), ('Assets/InitTestScene1.unity', 'InitTestScene1'),
                             (asset.replace('Assets/', 'Assets/Other/'), name)):
            rows[0] = self.initial2([(77, path, actual, True), (12, '', 'AshenEntry', True)], editor=True, path='')
            with self.subTest(path=path, name=actual), self.assertRaisesRegex(ValueError, 'runner'):
                self.audit2(rows, editor_runner_scene=path, **opts)
        with self.assertRaisesRegex(ValueError, 'runner'):
            self.audit2(self.editor_rows(), source='scripted', editor_runner_scene=asset)

    def test_active_change_alone_cannot_make_an_observed_scene_disappear(self):
        rows = self.rows()
        rows[0] = self.initial2([self.entry])
        switch = [self.scene(4, 1, 77), self.scene(4, 1, 12)]
        with self.assertRaisesRegex(ValueError, 'loaded scene set'):
            self.audit2(rows[:1] + switch + rows[1:])
        # An active-scene callback can precede its load callback. Both the
        # actual load and the subsequent unload still belong to the history.
        complete = switch[:1] + [self.scene(2, 1, 77)] + switch[1:] + [self.scene(3, 1, 77)]
        self.assertEqual(self.audit2(rows[:1] + complete + rows[1:])['scene'], 12)
