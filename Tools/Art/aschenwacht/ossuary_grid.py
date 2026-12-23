"""Append the 84 by 92 metre western burial garden (Totenhain) to the original station bake.

station_layout_cs.py calls extend() on the grid that station_grid.py bakes, before it writes CourtLayout.cs. The garden
only frees cells: no cell of the original bake is blocked and its heights stay as they are, so every place that could be
stood on before can still be stood on. It frees no cell more than MAX_STEP_MM above or below its own ground, so the
garden meets the old frame without a ledge.

The 48 grave groups come from totenhain_grabgruppen.csv next to this file (public footprints, no art):
one row per group without a header: model, x, z, width, height, depth, yaw (game metres and degrees).
OssuaryAuthoring.BuildGrabhain places the private models from the same rows.

Without the private bake, the station grid can be read back from the CourtLayout.cs that main had before the Totenhain:

    git show 3cd2ba5:Assets/Scripts/Core/CourtLayout.cs > /tmp/court-before.cs
    python3 -I ossuary_grid.py /tmp/court-before.cs /tmp/station-grid.json
    python3 -I station_layout_cs.py /tmp/station-grid.json Assets/Scripts/Core/CourtLayout.cs 0 -36.8 -5.25 59
"""
import csv
import itertools
import json
import math
import re
import sys
from pathlib import Path

FOOTPRINTS = Path(__file__).resolve().with_name('totenhain_grabgruppen.csv')
WEST_COLUMNS, WEST_HEIGHT_COLUMNS = 336, 168  # 84 m of 250 mm walk cells and of 500 mm height cells
LEVELS = '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz'
# The largest height step between two neighbouring walkable cells of the court before the Totenhain (measured on the bake).
# A cell the garden frees lies at most this far above or below the garden's ground (0 mm), so no ledge opens at its edge:
# the old court frame is 1.15 m high at its two western corners, and the bilinear heights lift the garden's last column there.
MAX_STEP_MM = 150


def grave_groups(path=FOOTPRINTS):
    """(x, z, half width along x, half depth along z) of each grave group, with the wanderer's radius of 0.42 m added."""
    beds = []
    with open(path, newline='') as source:
        for _, x, z, w, h, d, yaw in csv.reader(source):
            angle = math.radians(float(yaw))
            half_x = (abs(math.cos(angle)) * float(w) + abs(math.sin(angle)) * float(d)) / 2 + .42
            half_z = (abs(math.sin(angle)) * float(w) + abs(math.cos(angle)) * float(d)) / 2 + .42
            beds.append((float(x), float(z), half_x, half_z))
    if len(beds) != 48:
        raise ValueError('expected 48 grave groups in %s, found %d' % (path, len(beds)))
    return beds


OWNER_PIECES = Path(__file__).resolve().with_name('totenhain_ownerstuecke.csv')


def owner_blocks(path=OWNER_PIECES):
    """(x, z, half along x, half along z) of the owner's pieces (owner order 2026-12-17), the wanderer's 0.42 m added.

    One row per piece without a header: model, x, z, scale, yaw, block width along x, block depth along z (game metres).
    OssuaryAuthoring.BuildOwnerPieces places the private models from the model rows; a row whose model is "-" only
    blocks (the cemetery gate's two pillars), a row with no block size only places a model (the gate's picture).
    """
    blocks = []
    with open(path, newline='') as source:
        for model, x, z, scale, yaw, width, depth in csv.reader(source):
            if float(width) > 0 and float(depth) > 0:
                blocks.append((float(x), float(z), float(width) / 2 + .42, float(depth) / 2 + .42))
    return blocks


def height_mm(heights, x, z, min_x=-127500, min_z=-47500, base=-200):
    """CourtLayout.HeightMm of the extended grid: bilinear between the centres of the 500 mm height cells, edges clamped."""
    def sample(column, row):
        row = max(0, min(len(heights) - 1, row))
        column = max(0, min(len(heights[row]) - 1, column))
        return LEVELS.index(heights[row][column]) * 50
    fx, fz = x - min_x - 250, z - min_z - 250
    cx, cz = fx // 500, fz // 500
    wx, wz = fx - cx * 500, fz - cz * 500
    south = sample(cx, cz) * (500 - wx) + sample(cx + 1, cz) * wx
    north = sample(cx, cz + 1) * (500 - wx) + sample(cx + 1, cz + 1) * wx
    return base + (south * (500 - wz) + north * wz) // 250000


def extend(grid):
    report = grid['report']
    assert len(grid['walk']) == 474 and len(grid['heights'][0]) == 174 and report['cols'] == 348
    assert (report['min_x'], report['min_z'], report['height_base']) == (-43.5, -47.5, -.2)
    beds = grave_groups()
    pieces = owner_blocks()
    heights = ['4' * WEST_HEIGHT_COLUMNS + line for line in grid['heights']]  # level 4: the garden's ground at 0 mm
    rows = []
    for row, encoded in enumerate(grid['walk']):
        original = ''.join(int(n) * c for n, c in re.findall(r'(\d+)([.#])', encoded))
        z = -47.5 + (row + .5) * .25
        cells = list('#' * WEST_COLUMNS + original)
        nearby = [(gx, hx) for gx, gz, hx, hz in beds if abs(z - gz) < hz]
        for col in range(354):
            x = -127.5 + (col + .5) * .25
            garden = -125 < x < -42.6 and -45 < z < 45
            gate = -44 < x < -39 and abs(z - 3) < 2.15
            if garden:
                # The two burial beds flank a north–south processional aisle.
                grave = any(abs(x - gx) < 1.62 for gx in (-114, -104, -64, -54)) and any(abs(z - gz) < 2 for gz in (-33, -22, -11, 15, 26, 37))
                shrine = abs(x + 84) < 5 and abs(z - 32) < 4.4
                tree = any(abs(x - t) < 2 for t in (-120, -48)) and any(abs(z - t) < 2 for t in (-38, -18, 20, 39))
                garden = not (grave or shrine or tree or any(abs(x - gx) < hx for gx, hx in nearby))
            # Only frees cells; a cell of the original bake is never blocked here. A cell on the raised corners of the old frame
            # (or lifted towards them by the bilinear heights) stays blocked.
            # The owner's pieces stand on cells the garden or its gate would free; the gate's pillars narrow the gate.
            if any(abs(x - px) < hx and abs(z - pz) < hz for px, pz, hx, hz in pieces):
                garden = gate = False
            if (garden or gate) and abs(height_mm(heights, -127375 + col * 250, -47375 + row * 250)) <= MAX_STEP_MM:
                cells[col] = '.'
        rows.append(''.join(str(len(list(g))) + k for k, g in itertools.groupby(cells)))
    grid['walk'] = rows
    grid['heights'] = heights
    report.update(min_x=report['min_x'] - 84, cols=report['cols'] + WEST_COLUMNS, height_cols=report['height_cols'] + WEST_HEIGHT_COLUMNS)
    return grid


def grid_from_layout(text):
    """The station grid (walk and height rows plus frame) written into a CourtLayout.cs without the Totenhain."""
    def const(name):
        return int(re.search(r'\b%s = (-?\d+)L?\b' % name, text).group(1))

    def rows(name):
        block = re.search(r'%s =\s*\{(.*?)\};' % name, text, re.S).group(1)
        return re.findall(r'"([^"]*)"', block)

    report = {'min_x': const('MinXmm') / 1000, 'min_z': const('MinZmm') / 1000, 'height_base': const('HeightBaseMm') / 1000,
              'cols': const('Columns'), 'rows': const('RowCount'), 'height_cols': const('HeightColumns'), 'height_rows': const('HeightRowCount')}
    if report['cols'] != 348:
        raise ValueError('expected the court before the Totenhain (348 columns), found %d' % report['cols'])
    return {'report': report, 'walk': rows('WalkRows'), 'heights': rows('HeightRows')}


if __name__ == '__main__':
    if len(sys.argv) != 3:
        sys.exit('usage: python3 -I ossuary_grid.py <CourtLayout.cs before the Totenhain> <station-grid.json>')
    grid = grid_from_layout(open(sys.argv[1], encoding='utf-8').read())
    json.dump(grid, open(sys.argv[2], 'w'), indent=0)
    print('station grid', sys.argv[2], grid['report'])
