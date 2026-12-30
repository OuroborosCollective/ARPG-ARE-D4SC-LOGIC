"""Decode an Ashen Crypt exterior capture to CSV for alignment with the device video.

Usage: python3 exterior_trace.py walk-<id>.bin > journey.csv
The boundary records include scene loads even if the scene never became active.
Render rows refer to the gameplay camera. A collider hit is not rendered ground.
A killed Android process can leave a partial last record; this is reported.

For a closed take, --audit checks an inclusive interval against the expected
OpenWorldPilotProjection.Space sequence, fixed movement limit and input source.
Use --build from the independent receipt on device. A matching ID alone cannot
prove signing, physical input, camera visibility or rendered ground.
Start at a frame with a recorded Core step before the first render. ACW2
records all initial SceneManager slots. Use --require-inventory to exclude
legacy ACW1 captures which only identify the active scene. Only for scripted
Editor tests, supply --editor-runner with the separately observed decimal
handle of the suspended Test Runner scene. For the generated Unity runner,
also pass --editor-runner-scene with its Assets/InitTestScene<guid>.unity
path from that job's independent Editor log. Without a path, only the
in-memory TestRunner is eligible. Alternate targets are reported separately.
They cannot replace a gameplay camera submission.
For a dedicated route recording, --require-whole enforces ACW2 and a window
covering every event between initialization and close. Inventory must be
recorded on the first Core step's frame or the preceding warmup frame.
The last record before close must be a gameplay render on the close frame.
Ordinary marked windows can select one walk from a longer device recording.
Top-level timings use Unity unscaled delta. render_gaps measure elapsed time
between successive render records, including any wait, not GPU duration.
Vertical peaks compare consecutive samples within each stream in millimetres.
The Core plane can change at an approach while the feet stay on the same mesh.
For court and village, bracket the displayed height by both Core endpoints
and the local floor probe range. Other areas have their own height systems.
Multi-space touch audits require a moving Core sample with touch on each
leg up to its crossing. Touch counts cannot identify the finger that drove movement.
Compare the inventory, clean exit and build receipt with independent evidence.
Space labels at submission still come from the Core. To check the actual
court/village crossing, use --pilgrim-crossing-mm Z_MIN Z_MAX with bounds
surveyed on the tested map. Require each projection to pass both sides of
the arch in order in the 90 cm lane. This cannot prove visibility in pixels.
For a separate stop-and-reverse take, use --spaces 1 (village) or 18 (court)
and --pilgrim-turn-mm Z_MIN Z_MAX with the independently surveyed gate bounds.
Start and end outside the pilgrim strip on the departure side. Release all
touches in the gate for at least two stationary step frames, then walk back.
Touch count and direction of travel do not establish finger or actor facing.
Editor timings are never device measurements.
"""
import argparse
import csv
import json
import math
import re
import struct
import sys
from pathlib import Path


def take(stream, count):
    data = stream.read(count)
    if len(data) != count:
        raise ValueError("truncated capture")
    return data


def unpack(stream, fmt):
    fmt = "<" + fmt
    return struct.unpack(fmt, take(stream, struct.calcsize(fmt)))


def string(stream):
    length = 0
    for shift in range(0, 35, 7):
        byte, = unpack(stream, "B")
        length |= (byte & 127) << shift
        if byte < 128:
            if length > 65536:
                raise ValueError("invalid string length")
            return take(stream, length).decode("utf-8")
    raise ValueError("invalid string prefix")


COLUMNS = ("event frame seconds scene path tick space has_world x_mm y_mm z_mm "
           "hero hero_x hero_y hero_z camera_x camera_y camera_z qx qy qz qw "
           "fade frame_seconds touches scripted collider ground_y").split()
EVENTS = [None, "initial", "loaded", "unloaded", "active", "step", "render",
          "closed", "size_limit", "capture_error", "paused", "resumed", "alternate"]


def read_header(stream):
    magic = take(stream, 4)
    if magic not in (b"ACW1", b"ACW2"):
        raise ValueError("unknown capture format")
    meta = dict(zip(("build_guid", "build", "version", "device"), (string(stream) for _ in range(4))))
    return dict(meta, format=magic.decode('ascii'))


def read_inventory(stream, initial):
    editor, count = unpack(stream, 'Bi')
    if editor > 1 or not 0 < count <= 65536:
        raise ValueError('invalid scene inventory header')
    entries = {}
    for _ in range(count):
        handle, = unpack(stream, 'Q')
        path, name = string(stream), string(stream)
        ready, = unpack(stream, 'B')
        if not handle or handle in entries or ready > 1:
            raise ValueError('invalid scene inventory slot')
        entries[handle] = dict(scene=handle, path=path, name=name, loaded=bool(ready))
    if initial['scene'] not in entries or entries[initial['scene']]['path'] != initial['path']:
        raise ValueError('initial active scene disagrees with inventory')
    return bool(editor), list(entries.values())


def records(stream, version='ACW1'):
    paused = False
    while True:
        first = stream.read(1)
        if not first and paused:
            return
        if not first:
            raise ValueError("capture ended without a pause or close record")
        kind = first[0]
        frame, seconds = unpack(stream, "id")
        if not 1 <= kind < len(EVENTS) or (kind == 12 and version != 'ACW2'):
            raise ValueError(f"unknown record type {kind}")
        row = dict(event=EVENTS[kind], frame=frame, seconds=seconds)
        if kind <= 4:
            row["scene"], = unpack(stream, "Q")
            row["path"] = string(stream)
            if kind == 1 and version == 'ACW2':
                row['editor'], row['initial_scene_inventory'] = read_inventory(stream, row)
        elif kind == 5:
            row.update(zip(COLUMNS[5:11], unpack(stream, "QB?qqq")))
        elif kind in (6, 12):
            values = unpack(stream, "QQ12fi?Qf")
            row["scene"] = values[0]
            row.update(zip(COLUMNS[11:], values[1:]))
        yield row
        if kind == 10:
            paused = True
        elif kind == 11:
            paused = False
        if kind in (7, 8, 9):
            if stream.read(1):
                raise ValueError("bytes after final record")
            if kind != 7:
                raise ValueError(EVENTS[kind])
            return


def read_trace(stream, out):
    meta = read_header(stream)
    print(json.dumps(meta, ensure_ascii=False), file=sys.stderr)
    extra = ['editor', 'initial_scene_inventory'] if meta['format'] == 'ACW2' else []
    writer = csv.DictWriter(out, COLUMNS + extra)
    writer.writeheader()
    for row in records(stream, meta['format']):
        if 'initial_scene_inventory' in row:
            row['initial_scene_inventory'] = json.dumps(row['initial_scene_inventory'], ensure_ascii=False)
        writer.writerow(row)


class PilgrimTurn:
    """One marked approach, release and retreat, in the departure space."""

    def __init__(self, spaces, bounds):
        # OpenWorldPilotPilgrimWalk edges and the 90 cm SouthWallTests lane.
        # The gate itself must be measured separately on the tested map.
        court, village = -43000, -26400
        if (list(spaces) not in ([1], [18]) or len(bounds) != 2
                or not court < bounds[0] < bounds[1] < village):
            raise ValueError('gate requires one departure space (1 or 18) and ordered pilgrim Z bounds')
        self.bounds = list(bounds)
        self.edge, self.sign = (village, -1) if spaces[0] == 1 else (court, 1)
        self.near, self.far = sorted(self.sign * (z - self.edge) for z in bounds)
        self.length = village - court
        self.core = self.shown = None
        self.step_y = self.max_height_gap = None
        self.step_point = self.hero_point = None
        self.stepped = self.moved = self.advanced = False
        self.stop_first = self.stop_last = None
        self.stop_z = None
        self.parked_tick = None
        self.core_touch = [False, False]
        self.shown_touch = [False, False]

    def progress(self, frame, point, previous):
        x, z = point
        depth = self.sign * (z - self.edge)
        if previous is None and depth >= 0:
            raise ValueError(f'frame {frame}: start on the departure side')
        if depth > self.far:
            raise ValueError(f'frame {frame}: passed the marked gate')
        if depth >= 0 and abs(x) > 450:
            raise ValueError(f'frame {frame}: outside the pilgrim lane')
        if previous is not None and max(depth, previous) >= 0:
            if self.stop_last is None and depth < previous:
                raise ValueError(f'frame {frame}: reversed without a stationary stop in the gate')
            if self.stop_last is not None and depth > previous:
                raise ValueError(f'frame {frame}: turned away from the departure side again')
        return depth

    def step(self, frame, point, tick, y_mm):
        depth = self.progress(frame, point, self.core)
        # The straight section belongs to the walk. Outside it ordinary
        # district simulation may still advance before or after the turn.
        if depth > 0:
            if self.parked_tick is None:
                self.parked_tick = tick
            elif tick != self.parked_tick:
                raise ValueError(f'frame {frame}: pilgrim departure tick changed')
            if point == self.step_point and y_mm != self.step_y:
                raise ValueError(f'frame {frame}: different Core height at the same paving point')
        self.step_y = y_mm
        self.moved |= self.step_point != point
        self.advanced |= self.core != depth
        self.step_point, self.core = point, depth
        self.stepped = True

    def render(self, frame, hero, touches, feet_mm):
        # Round binary32 metres to the Core's integer millimetre grid.
        point = tuple(round(value * 1000) for value in hero)
        depth = self.progress(frame, point, self.shown)
        # Match Issue878PilgrimPavingPersistsAcrossBothGateCrossings on
        # the inner slabs. Neither projection may still be on the approach.
        # At a settled stop both also refer to the same point near an edge.
        on_slab = 500 < min(depth, self.core) and max(depth, self.core) < self.length - 500
        if on_slab or (depth > 0 and point == self.step_point == self.hero_point):
            # ACW1 stores the pivot as binary32 metres. Normalize to a
            # micrometre before comparing either inclusive 25 mm boundary.
            gap = round(abs(feet_mm - self.step_y), 3)
            if gap > 25:
                raise ValueError(f'frame {frame}: pilgrim height gap {gap:.3f} mm exceeds 25 mm')
            self.max_height_gap = max(self.max_height_gap or 0, gap)
        leg = int(self.stop_last is not None)
        if touches and min(depth, self.core) >= 0:
            self.core_touch[leg] |= self.advanced
            self.shown_touch[leg] |= depth != self.shown
        # CurrentTick is parked on this path. Require two separate release
        # frames with actual step records, not two renders of one stale step.
        if self.stop_last is None:
            if (touches or self.moved or self.core < self.near or point != self.hero_point
                    or point != self.step_point):
                self.stop_first = None
            elif self.stepped:
                if self.stop_first is None:
                    self.stop_first = frame
                else:
                    self.stop_last, self.stop_z = frame, self.step_point[1]
        self.shown, self.hero_point = depth, point
        self.stepped = self.moved = self.advanced = False

    def result(self, source):
        if self.stop_last is None:
            raise ValueError('missing stationary stop at the gate')
        if max(self.core, self.shown) >= 0:
            raise ValueError('missing return to the departure side')
        if source == 'touch' and not all(self.core_touch + self.shown_touch):
            raise ValueError('missing touch during approach or retreat')
        return dict(stop_first=self.stop_first, stop_last=self.stop_last,
                    z_mm=self.stop_z, parked_tick=self.parked_tick, requested_z_mm=self.bounds,
                    max_height_gap_mm=self.max_height_gap)


class PilgrimCrossings:
    """Bracket the measured arch independently in Core and submitted hero positions."""

    def __init__(self, spaces, bounds):
        if len(bounds) != 2 or not -43000 < bounds[0] < bounds[1] < -26400:
            raise ValueError('crossing requires ordered Z bounds inside the pilgrim path')
        self.bounds = list(bounds)
        self.legs = {i: dict(from_space=a, to_space=b, core=None, hero=None)
                     for i, (a, b) in enumerate(zip(spaces, spaces[1:]))
                     if (a, b) in ((18, 1), (1, 18))}
        if not self.legs:
            raise ValueError('no court/village crossing on requested route')
        self.before = {}

    def observe(self, stream, index, frame, point):
        x, z = point
        lo, hi = self.bounds
        # The Core keeps the departure space on the path. A displayed step
        # may finish later, including on a hold in the destination space.
        for i in (index - 1, index):
            leg = self.legs.get(i)
            if leg is None or leg[stream] is not None:
                continue
            key = i, stream
            if abs(x) > 450:
                self.before.pop(key, None)
                continue
            before, after = (z < lo, z > hi) if leg['from_space'] == 18 else (z > hi, z < lo)
            if before and index == i:
                self.before[key] = frame
            elif after and key in self.before:
                leg[stream] = [self.before[key], frame]

    def result(self):
        for i, leg in self.legs.items():
            for stream in ('core', 'hero'):
                if leg[stream] is None:
                    raise ValueError(f'{stream} missing measured gate crossing on leg {i + 1}')
        return dict(z_mm=self.bounds, legs=list(self.legs.values()))


def runner_identity(asset):
    """Match only an in-memory test runner or Unity's generated test scene."""
    if asset is None:
        return '', 'TestRunner'
    match = re.fullmatch(r'Assets/(InitTestScene[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})\.unity', asset)
    if not match:
        raise ValueError('invalid generated editor runner path')
    return asset, match.group(1)


def audit_exterior(stream, *, first, last, spaces, max_step_mm, source, build=None,
                   pilgrim_turn_mm=None, pilgrim_crossing_mm=None,
                   require_inventory=False, editor_runner=None, editor_runner_scene=None,
                   require_whole=False):
    """Check a marked outdoor interval. This does not verify pixels or sign a build."""
    meta = read_header(stream)
    if (require_inventory or require_whole) and meta['format'] != 'ACW2':
        raise ValueError('missing initial scene inventory')
    if editor_runner is not None and (meta['format'] != 'ACW2' or source != 'scripted' or editor_runner <= 0):
        raise ValueError('runner requires a scripted ACW2 Editor capture and positive scene handle')
    if editor_runner_scene is not None and editor_runner is None:
        raise ValueError('runner scene requires an independent runner handle')
    if source not in ('touch', 'scripted'):
        raise ValueError('invalid input source')
    if source == 'touch' or build is not None:
        if not re.fullmatch(r'ac1-[0-9a-f]{16}', build or '') or build != meta['build']:
            raise ValueError('missing or mismatched build ID')
    if pilgrim_turn_mm is not None and pilgrim_crossing_mm is not None:
        raise ValueError('gate crossing and turn require separate windows')
    crossing = PilgrimCrossings(spaces, pilgrim_crossing_mm) if pilgrim_crossing_mm is not None else None
    turn = PilgrimTurn(spaces, pilgrim_turn_mm) if pilgrim_turn_mm is not None else None
    if not (0 <= first < last and max_step_mm > 0 and (turn is not None or len(spaces) >= 2)):
        raise ValueError('provide an inclusive frame interval, a positive step limit and a route')

    active = hero = previous_step = previous_render = None
    scene = scene_path = path = None
    prior_floor = current_floor = None
    rendered_step = None
    touched_leg = displayed_motion = False
    first_display = None
    loaded, pending, scene_paths = set(), set(), {}
    inventory = editor = None
    fixture_scene = None
    alternate_renders = 0
    paused = closed = False
    seen_initial = False
    last_sample = None
    prior_frame, prior_time = 0, 0
    peak = peak_gap = steps = touches = paired = 0
    route, submitted_spaces, durations = [], [], []
    last_render_time, gaps = None, []

    # A step (including catch-up) and a render are independent samples.
    # Preserve the first largest change and its destination frame per stream.
    heights = {}
    vertical = {key: dict(max_mm=None, frame=None) for key in ('core', 'feet', 'ground')}

    def measure_height(key, mm):
        if key in heights:
            delta = abs(mm - heights[key])
            peak = vertical[key]['max_mm']
            if peak is None or delta > peak:
                vertical[key] = dict(max_mm=delta, frame=frame)
        heights[key] = mm

    def fail(reason):
        raise ValueError(f'frame {frame}: {reason}')

    for row in records(stream, meta['format']):
        event, frame, seconds = row['event'], row['frame'], row['seconds']

        if frame < prior_frame or not math.isfinite(seconds) or seconds < prior_time:
            fail('capture order')
        if event == 'initial':
            if seen_initial:
                fail('expected exactly one initial scene')
            if require_whole and frame not in (first - 1, first):
                fail('initial frame must match or immediately precede the first Core step')
            seen_initial = True
        elif not seen_initial:
            fail('expected exactly one initial scene')
        prior_frame, prior_time = frame, seconds
        if event == 'closed':
            if require_whole and frame != last:
                fail('close frame must match the last gameplay render')
            closed = True
        if editor_runner is not None and event in ('loaded', 'unloaded', 'active') and row['scene'] == editor_runner:
            fail('runner scene changed during capture')
        if inventory is not None and event in ('loaded', 'unloaded', 'active'):
            handle = row['scene']
            if not handle or (handle in scene_paths and scene_paths[handle] != row['path']):
                fail('scene handle or path disagrees with capture')
            if event == 'unloaded':
                if handle not in loaded and handle not in pending:
                    fail('unload of an unobserved scene')
                scene_paths.pop(handle, None)
            else:
                # An activation proves presence even if the load callback
                # follows later. Changing focus back does not unload it.
                if event == 'active' and handle not in loaded:
                    pending.add(handle)
                scene_paths[handle] = row['path']
        if event == 'initial' and 'initial_scene_inventory' in row:
            editor = row['editor']
            inventory = row['initial_scene_inventory']
            for slot in inventory:
                scene_paths[slot['scene']] = slot['path']
                (loaded if slot['loaded'] else pending).add(slot['scene'])
            if editor and source == 'touch':
                fail('editor capture cannot establish device input')
            if editor_runner is not None:
                if (not editor or len(inventory) != 2 or editor_runner not in loaded
                        or editor_runner == row['scene']):
                    fail('runner must be the separate loaded Editor scene')
                runner = next(s for s in inventory if s['scene'] == editor_runner)
                if (runner['path'], runner['name']) != runner_identity(editor_runner_scene):
                    fail('runner handle does not match the expected scene path and name')
                # EntryJourneyRuntimeTests creates an in-memory AshenEntry.
                entry = next(s for s in inventory if s['scene'] == row['scene'])
                if entry['path'] or entry['name'] != 'AshenEntry':
                    fail('runner requires the AshenEntry fixture scene')
                fixture_scene = row['scene']
        elif event in ('initial', 'loaded'):
            pending.discard(row['scene'])
            loaded.add(row['scene'])
        elif event == 'unloaded':
            pending.discard(row['scene'])
            loaded.discard(row['scene'])
        if fixture_scene is not None and event == 'unloaded' and row['scene'] == fixture_scene:
            fail('runner fixture scene unloaded during capture')
        if event in ('initial', 'active'):
            active, path = row['scene'], row['path']
        if event == 'paused':
            paused = True
        elif event == 'resumed':
            paused = False
        # The initial scene inventory can precede the first input frame.
        # Every intervening event must survive the caller's frame selection.
        if require_whole and event not in ('initial', 'closed'):
            if not first <= frame <= last:
                fail(f'{event} outside the whole capture interval')
            if last_sample is None and event != 'step':
                fail('opening boundary must be a Core step')
            last_sample = event

        # Include events after the last render in the same frame. Consume the
        # whole stream even when the selected interval ends before the file.
        if not first <= frame <= last:
            continue
        if event in ('loaded', 'unloaded', 'active', 'paused', 'resumed') or paused:
            fail(f'{event} during exterior walk or pause')
        expected = {active} if editor_runner is None else {active, editor_runner}
        if not active or pending or loaded != expected:
            fail('unexpected loaded scene set')
        if event == 'step':
            if frame < first + len(durations):
                fail('Core step after render')
            pos = row['x_mm'], row['z_mm']
            if not row['has_world']:
                fail('unbound world position')
            if previous_step is not None and math.dist(pos, previous_step) > max_step_mm:
                fail('world step exceeds limit')
            if turn:
                turn.step(frame, pos, row['tick'], row['y_mm'])
            measure_height('core', row['y_mm'])
            prior_floor, current_floor = current_floor, (row['space'], row['y_mm'])
            previous_step = pos
            steps += 1
            if not route or route[-1] != row['space']:
                route.append(row['space'])
            if crossing:
                crossing.observe('core', len(route) - 1, frame, pos)
        if event == 'alternate':
            if (editor_runner is None or row['scene'] != active or not row['scripted']
                    or not row['hero'] or (hero is not None and row['hero'] != hero)
                    or not all(math.isfinite(row[key]) for key in COLUMNS[12:22])):
                fail('unexpected alternate camera submission')
            # An inspection may come first. Bind the hero even in that order.
            if hero is None:
                hero = row['hero']
            alternate_renders += 1
            continue
        if event != 'render':
            continue
        if frame != first + len(durations):
            fail('missing or duplicate gameplay frame')
        if (not path and active != fixture_scene) or row['scene'] != active:
            fail('missing or changed scene')
        if scene is None:
            scene, scene_path = active, path
        if hero is None:
            hero = row['hero']
        if not hero or row['hero'] != hero:
            fail('missing or changed hero')
        if row['scripted'] != (source == 'scripted'):
            fail('different input source')
        if row['touches'] < 0:
            fail('invalid touch count')
        touches += int(row['touches'] > 0)
        if row['fade'] != 0 or not (0 < row['frame_seconds'] < math.inf):
            fail('fade or invalid frame duration')
        if not all(math.isfinite(row[key]) for key in COLUMNS[12:22]):
            fail('non-finite pose')
        if not row['collider'] or not abs(row['hero_y'] - 1.05 - row['ground_y']) <= .075:
            fail('missing collision or foot gap above 75 mm')
        pos = row['hero_x'], row['hero_z']
        if previous_render is not None:
            interval = (seconds - last_render_time) * 1000
            if not (0 < interval < math.inf):
                fail('invalid render timestamp gap')
            gaps.append(interval)
            peak = max(peak, 1000 * math.dist(pos, previous_render))
            if peak > max_step_mm + .062:  # ExteriorStride878 binary32 allowance, in mm.
                fail('displayed stride exceeds limit')
        # ACW1 stores projected Core X/Z in millimetres and the displayed
        # hero in metres. Keep both in the shared exterior frame.
        if previous_step is None:
            fail('missing Core step before render in this interval')
        gap = math.dist((1000 * pos[0], 1000 * pos[1]), previous_step)
        if gap > max_step_mm + 1:  # same interpolation bound as the gate walk
            fail('hero outside Core projection bound')
        feet_mm = (row['hero_y'] - 1.05) * 1000
        measure_height('feet', feet_mm)
        measure_height('ground', row['ground_y'] * 1000)
        # A collider carried along with the hero can keep a perfect foot
        # gap. In the court and village use the independent step heights.
        # VillageFootHeight probes from +0.5 m, CourtFootOffset within
        # 0.2 m. Retain both endpoints for interpolation, including ramps.
        if current_floor[0] in (1, 18) and (prior_floor is None or prior_floor[0] in (1, 18)):
            lo = hi = current_floor[1]
            if prior_floor is not None:
                lo, hi = sorted((prior_floor[1], current_floor[1]))
            if not lo - 500 <= round(feet_mm, 3) <= hi + 500:
                fail('height outside court/village step and floor range')
        shown = tuple(round(value * 1000) for value in pos)
        if first_display is None:
            first_display = shown
        displayed_motion |= shown != first_display
        if crossing:
            crossing.observe('hero', len(route) - 1, frame, shown)
        if turn:
            turn.render(frame, pos, row['touches'], feet_mm)
        elif source == 'touch':
            # A stationary initial tap cannot authorize the walk, and an
            # outward touch must not be counted for the return leg too.
            if rendered_step is not None and rendered_step != previous_step and row['touches']:
                touched_leg = True
            if submitted_spaces and submitted_spaces[-1] != route[-1]:
                if not touched_leg:
                    fail('no touch during motion on this route leg')
                touched_leg = False
            rendered_step = previous_step
        peak_gap = max(peak_gap, gap)
        paired += 1
        if not submitted_spaces or submitted_spaces[-1] != route[-1]:
            submitted_spaces.append(route[-1])
        previous_render = pos
        last_render_time = seconds
        durations.append(row['frame_seconds'] * 1000)

    if not closed:
        raise ValueError('capture was not closed')
    if require_whole and last_sample != 'render':
        raise ValueError('closing boundary must be a gameplay render')
    if len(durations) != last - first + 1:
        raise ValueError('incomplete frame interval')
    if route != spaces or submitted_spaces != spaces:
        raise ValueError(f'expected route {spaces}, steps {route}, rendered {submitted_spaces}')
    if source == 'touch' and not touches:
        raise ValueError('no touch input observed')
    if not turn and not displayed_motion:
        raise ValueError('stationary displayed hero throughout the route')
    # Consecutive frames were checked above, and last > first.
    worst = max(gaps)
    elapsed = dict(count=len(gaps), window_ms=math.fsum(gaps), max_ms=worst,
                   max_at_frame=first + 1 + gaps.index(worst))
    gaps.sort()
    durations.sort()
    summary = dict(first=first, last=last, scene=scene, path=scene_path, hero=hero,
                   source=source, build=meta['build'], renders=len(durations), steps=steps,
                   spaces=route, touch_frames=touches, max_render_mm=peak,
                   paired_frames=paired, max_projection_gap_mm=peak_gap,
                   format=meta['format'], initial_scene_inventory=inventory, editor=editor,
                   editor_runner=editor_runner, alternate_renders=alternate_renders,
                   render_gaps=elapsed, vertical=vertical)
    for p in (50, 95, 99):
        elapsed[f'p{p}_ms'] = gaps[(len(gaps) * p + 99) // 100 - 1]
        summary[f'p{p}_ms'] = durations[(len(durations) * p + 99) // 100 - 1]
    for ms in (33.3, 50, 100):
        summary[f'over_{ms}_ms'] = sum(value > ms for value in durations)
    if require_whole:
        summary['whole_capture'] = True
    summary['pilgrim_crossings'] = crossing.result() if crossing else None
    if turn:
        summary['pilgrim_turn'] = turn.result(source)
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trace", type=Path)
    parser.add_argument("--audit", choices=("touch", "scripted"))
    parser.add_argument("--frames", type=int, nargs=2, metavar=("FIRST", "LAST"))
    parser.add_argument("--spaces", type=int, nargs="+", help="ordered numeric space IDs")
    parser.add_argument("--max-step-mm", type=int, help="one movement step at the tested speed")
    parser.add_argument("--build", help="expected ac1 ID, required for touch")
    parser.add_argument("--require-inventory", action="store_true", help="require an ACW2 scene inventory")
    parser.add_argument("--require-whole", action="store_true",
                        help="require ACW2, adjacent capture boundaries and every sample of the walk")
    parser.add_argument("--editor-runner", type=int, help="independently observed suspended Editor scene handle")
    parser.add_argument("--editor-runner-scene", help="generated test scene asset path from the Editor log")
    parser.add_argument("--pilgrim-turn-mm", type=int, nargs=2, metavar=("Z_MIN", "Z_MAX"),
                        help="single-space retreat through the measured gate interval in world mm")
    parser.add_argument("--pilgrim-crossing-mm", type=int, nargs=2, metavar=("Z_MIN", "Z_MAX"),
                        help="verify both projections across each measured court/village gate passage in world mm")
    args = parser.parse_args()
    window = (args.frames, args.spaces, args.max_step_mm, args.build, args.editor_runner,
              args.editor_runner_scene, args.pilgrim_turn_mm, args.pilgrim_crossing_mm)
    if not args.audit and (args.require_inventory or args.require_whole or any(v is not None for v in window)):
        parser.error("window arguments require --audit")
    if args.audit and not (args.frames and args.spaces and args.max_step_mm):
        parser.error("--audit requires --frames, --spaces and --max-step-mm")
    try:
        with args.trace.open("rb") as stream:
            if args.audit:
                result = audit_exterior(stream, first=args.frames[0], last=args.frames[1],
                                        spaces=args.spaces, max_step_mm=args.max_step_mm,
                                        source=args.audit, build=args.build,
                                        pilgrim_turn_mm=args.pilgrim_turn_mm,
                                        pilgrim_crossing_mm=args.pilgrim_crossing_mm,
                                        require_inventory=args.require_inventory, require_whole=args.require_whole,
                                        editor_runner=args.editor_runner,
                                        editor_runner_scene=args.editor_runner_scene)
                print(json.dumps(result, allow_nan=False))
            else:
                read_trace(stream, sys.stdout)
    except (OSError, ValueError) as error:
        parser.exit(2, f"{args.trace.name}: {error}\n")


if __name__ == "__main__":
    main()
