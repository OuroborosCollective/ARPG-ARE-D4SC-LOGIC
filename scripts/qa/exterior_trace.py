"""Decode an Ashen Crypt exterior capture to CSV for alignment with the device video.

Usage: python3 exterior_trace.py walk-<id>.bin > journey.csv
The boundary records include scene loads even if the scene never became active.
Render rows refer to the gameplay camera. A collider hit is not rendered ground.
A killed Android process can leave a partial last record; this is reported.
"""
import argparse
import csv
import json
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


def read_trace(stream, out):
    if take(stream, 4) != b"ACW1":
        raise ValueError("unknown capture format")
    meta = dict(zip(("build_guid", "build", "version", "device"), (string(stream) for _ in range(4))))
    print(json.dumps(meta, ensure_ascii=False), file=sys.stderr)
    writer = csv.DictWriter(out, COLUMNS)
    writer.writeheader()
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
        writer.writerow(row)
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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trace", type=Path)
    args = parser.parse_args()
    try:
        with args.trace.open("rb") as stream:
            read_trace(stream, sys.stdout)
    except (OSError, ValueError) as error:
        parser.exit(2, f"{args.trace.name}: {error}\n")


if __name__ == "__main__":
    main()
