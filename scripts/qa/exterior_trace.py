"""Decode an Ashen Crypt exterior capture to CSV for alignment with the device video.

Usage: python3 exterior_trace.py walk-<id>.bin > journey.csv
The boundary records include scene loads even if the scene never became active.
Render rows refer to the gameplay camera. A collider hit is not rendered ground.
A killed Android process can leave a partial last record; this is reported.

For a closed take, --audit checks an inclusive interval against the expected
OpenWorldPilotProjection.Space sequence, fixed movement limit and input source.
Use --build from the independent receipt on device. A matching ID alone cannot
prove signing, physical input, camera visibility or rendered ground.
Start at a frame with a recorded Core step before the first render. ACW1 only
identifies the initial active scene. It cannot enumerate preloaded scenes.
Top-level timings use Unity unscaled delta. render_gaps measure elapsed time
between successive render records, including any wait, not GPU duration.
Verify the initial scene inventory, clean exit and build receipt separately.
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
          "closed", "size_limit", "capture_error", "paused", "resumed"]


def read_header(stream):
    if take(stream, 4) != b"ACW1":
        raise ValueError("unknown capture format")
    return dict(zip(("build_guid", "build", "version", "device"), (string(stream) for _ in range(4))))


def records(stream):
    paused = False
    while True:
        first = stream.read(1)
        if not first and paused:
            return
        if not first:
            raise ValueError("capture ended without a pause or close record")
        kind = first[0]
        frame, seconds = unpack(stream, "id")
        if not 1 <= kind < len(EVENTS):
            raise ValueError(f"unknown record type {kind}")
        row = dict(event=EVENTS[kind], frame=frame, seconds=seconds)
        if kind <= 4:
            row["scene"], = unpack(stream, "Q")
            row["path"] = string(stream)
        elif kind == 5:
            row.update(zip(COLUMNS[5:11], unpack(stream, "QB?qqq")))
        elif kind == 6:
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
    writer = csv.DictWriter(out, COLUMNS)
    writer.writeheader()
    writer.writerows(records(stream))


def audit_exterior(stream, *, first, last, spaces, max_step_mm, source, build=None):
    """Check a marked outdoor interval. This does not verify pixels or sign a build."""
    meta = read_header(stream)
    if source not in ('touch', 'scripted'):
        raise ValueError('invalid input source')
    if source == 'touch' or build is not None:
        if not re.fullmatch(r'ac1-[0-9a-f]{16}', build or '') or build != meta['build']:
            raise ValueError('missing or mismatched build ID')
    if not (0 <= first < last and max_step_mm > 0 and len(spaces) >= 2):
        raise ValueError('provide an inclusive frame interval, a positive step limit and a route')

    active = hero = previous_step = previous_render = None
    scene = scene_path = path = None
    loaded = set()
    paused = closed = False
    prior_frame, prior_time = -1, 0
    peak = peak_gap = steps = touches = paired = 0
    route, visible_route, durations = [], [], []
    last_render_time, gaps = None, []

    def fail(reason):
        raise ValueError(f'frame {frame}: {reason}')

    for row in records(stream):
        event, frame, seconds = row['event'], row['frame'], row['seconds']

        if frame < prior_frame or not math.isfinite(seconds) or seconds < prior_time:
            fail('capture order')
        if (prior_frame < 0) != (event == 'initial'):
            fail('expected exactly one initial scene')
        prior_frame, prior_time = frame, seconds
        if event == 'closed':
            closed = True
        if event in ('initial', 'loaded'):
            loaded.add(row['scene'])
        elif event == 'unloaded':
            loaded.discard(row['scene'])
        if event in ('initial', 'active'):
            active, path = row['scene'], row['path']
        if event == 'paused':
            paused = True
        elif event == 'resumed':
            paused = False
        # Include events after the last render in the same frame. Consume the
        # whole stream even when the selected interval ends before the file.
        if not first <= frame <= last:
            continue
        if event in ('loaded', 'unloaded', 'active', 'paused', 'resumed') or paused:
            fail(f'{event} during exterior walk or pause')
        if not active or loaded != {active}:
            fail('unexpected loaded scene set')
        if event == 'step':
            pos = row['x_mm'], row['z_mm']
            if not row['has_world']:
                fail('unbound world position')
            if previous_step is not None and math.dist(pos, previous_step) > max_step_mm:
                fail('world step exceeds limit')
            previous_step = pos
            steps += 1
            if not route or route[-1] != row['space']:
                route.append(row['space'])
        if event != 'render':
            continue
        if frame != first + len(durations):
            fail('missing or duplicate gameplay frame')
        if not path or row['scene'] != active:
            fail('missing or changed scene')
        if hero is None:
            hero = row['hero']
            scene, scene_path = active, path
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
        peak_gap = max(peak_gap, gap)
        paired += 1
        if not visible_route or visible_route[-1] != route[-1]:
            visible_route.append(route[-1])
        previous_render = pos
        last_render_time = seconds
        durations.append(row['frame_seconds'] * 1000)

    if not closed:
        raise ValueError('capture was not closed')
    if len(durations) != last - first + 1:
        raise ValueError('incomplete frame interval')
    if route != spaces or visible_route != spaces:
        raise ValueError(f'expected route {spaces}, steps {route}, rendered {visible_route}')
    if not touches:
        raise ValueError('no touch input observed')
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
                   initial_scene_inventory=None, render_gaps=elapsed)
    for p in (50, 95, 99):
        elapsed[f'p{p}_ms'] = gaps[(len(gaps) * p + 99) // 100 - 1]
        summary[f'p{p}_ms'] = durations[(len(durations) * p + 99) // 100 - 1]
    for ms in (33.3, 50, 100):
        summary[f'over_{ms}_ms'] = sum(value > ms for value in durations)
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trace", type=Path)
    parser.add_argument("--audit", choices=("touch", "scripted"))
    parser.add_argument("--frames", type=int, nargs=2, metavar=("FIRST", "LAST"))
    parser.add_argument("--spaces", type=int, nargs="+", help="ordered numeric space IDs")
    parser.add_argument("--max-step-mm", type=int, help="one movement step at the tested speed")
    parser.add_argument("--build", help="expected ac1 ID, required for touch")
    args = parser.parse_args()
    if not args.audit and any(v is not None for v in (args.frames, args.spaces, args.max_step_mm, args.build)):
        parser.error("window arguments require --audit")
    if args.audit and not (args.frames and args.spaces and args.max_step_mm):
        parser.error("--audit requires --frames, --spaces and --max-step-mm")
    try:
        with args.trace.open("rb") as stream:
            if args.audit:
                result = audit_exterior(stream, first=args.frames[0], last=args.frames[1],
                                        spaces=args.spaces, max_step_mm=args.max_step_mm,
                                        source=args.audit, build=args.build)
                print(json.dumps(result, allow_nan=False))
            else:
                read_trace(stream, sys.stdout)
    except (OSError, ValueError) as error:
        parser.exit(2, f"{args.trace.name}: {error}\n")


if __name__ == "__main__":
    main()
