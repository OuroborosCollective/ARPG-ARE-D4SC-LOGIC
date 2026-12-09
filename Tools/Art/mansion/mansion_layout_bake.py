"""Bake the new mansion's walk layout (issue #280 step 2) from its visible ground-floor geometry and the Wildwood DEM.

usage: python3 -I mansion_layout_bake.py <bake folder> <Wildwood.bytes>

Reads tris.bin + index.json (mansion_mesh_dump.cs.txt; prefab space = the Wildwood local mansion frame in metres, ground floor
at demo y -8.4 = world 65.5 m, the west wing's floor). Writes layout.json (rows of cell classes, 250 mm cells) and layout.png.

Cell classes (both rules use the hero's centre; its radius of 0.45 m is already part of every obstacle):
  '.' inside the house: walkable on the Mansion route only, solid outside it; floor height; under the roof
  ',' the south porch: walkable on both; floor height
  'b' the forecourt band within BAND m of the porch: walkable outside the Mansion route; height blends from the floor at the
      porch edge to the DEM at BAND m (ResourceLandExpedition applies the blend, the presentation shapes the ground to it)
  ':' the porch strip along the facade (within the hero's radius of a wall): walkable on the Mansion route only; floor height
  '#' solid on both: walls, furniture, columns, lamp posts, the house footprint and the embankment east of it
  '-' no effect: the Wildwood's own rules
"""
import json, sys, pathlib, struct, bisect
import numpy as np

CELL, FLOOR_Y, LOW, HIGH, RADIUS = 0.25, -8.4, 0.40, 1.85, 0.45
FLOOR_MM, FOUNDATION_MM = 65500, 63460       # world floor; the bottom of the brick plinth (demo ground -10.44)
X0, X1, Z0, Z1 = -4.0, 66.0, -14.0, 46.0
NX, NZ = int(round((X1 - X0) / CELL)), int(round((Z1 - Z0) / CELL))
PORCH = (5.55, 50.30, 3.69, 8.65)            # the porch floor's main rectangle (x0, x1, z0, z1)
BAND = 8.0
HALL_SEED = (28.0, 12.0)                     # in the hall behind the south door
WEST_DOOR_X = (3.83, 4.43)                   # the kitchen's west door frame (prefab builder)
# The annex between the west wing's east wall (x 0) and the kitchen (x 3.83), north of the stair hall's bay (z 33.47) up to its
# own north wall (z 39.39); the west wing's east wall is open at z 31.53-35.95 and 37.55-39.39 (its wall pieces Ost_A/B/C).
ANNEX = (0.0, 3.83, 33.47, 39.39)
WING_GAPS = ((31.53, 35.95), (37.55, 39.39))
RX, RZ, COS, SIN = 452968, 559225, 9781, 2079

def cell_center(ix, iz): return X0 + (ix + 0.5) * CELL, Z0 + (iz + 0.5) * CELL

def samples(tris, spacing=0.08):
    a, b, c = tris[:, 0], tris[:, 1], tris[:, 2]
    n = np.cross(b - a, c - a); ln = np.linalg.norm(n, axis=1)
    ny = np.where(ln > 1e-12, n[:, 1] / np.maximum(ln, 1e-12), 0.0)
    edges = np.maximum.reduce([np.linalg.norm(a - b, axis=1), np.linalg.norm(b - c, axis=1), np.linalg.norm(c - a, axis=1)])
    steps = np.clip(np.ceil(edges / spacing).astype(int), 1, 400)
    pts, nys = [], []
    for k in np.unique(steps):
        pick = steps == k
        u, v = np.meshgrid(np.arange(k + 1), np.arange(k + 1)); keep = (u + v) <= k
        u, v = u[keep] / k, v[keep] / k; w = 1 - u - v
        p = a[pick, None, :] * w[None, :, None] + b[pick, None, :] * u[None, :, None] + c[pick, None, :] * v[None, :, None]
        pts.append(p.reshape(-1, 3)); nys.append(np.repeat(ny[pick], len(u)))
    return np.concatenate(pts), np.concatenate(nys)

def disk(rc):
    r = int(np.ceil(rc)); y, x = np.mgrid[-r:r + 1, -r:r + 1]
    return (x * x + y * y) <= rc * rc + 1e-9

def dilate(mask, kern):
    r = kern.shape[0] // 2; out = np.zeros_like(mask); pad = np.pad(mask, r)
    for dz, dx in zip(*np.nonzero(kern)): out |= pad[dz:dz + mask.shape[0], dx:dx + mask.shape[1]]
    return out

def erode(mask, kern): return ~dilate(~mask, kern)

def flood(free, seed):
    reach = np.zeros_like(free); stack = [seed]
    while stack:
        iz, ix = stack.pop()
        if iz < 0 or ix < 0 or iz >= NZ or ix >= NX or reach[iz, ix] or not free[iz, ix]: continue
        reach[iz, ix] = True; stack += [(iz + 1, ix), (iz - 1, ix), (iz, ix + 1), (iz, ix - 1)]
    return reach

def chamfer(mask):
    """Distance in cells from every cell to the nearest set cell (two-pass chamfer with 1 and sqrt 2 steps)."""
    INF = 1e9; dd = np.where(mask, 0.0, INF); r2 = 2 ** 0.5
    for j in range(NZ):
        for i in range(NX):
            v = dd[j, i]
            if j > 0:
                v = min(v, dd[j - 1, i] + 1)
                if i > 0: v = min(v, dd[j - 1, i - 1] + r2)
                if i < NX - 1: v = min(v, dd[j - 1, i + 1] + r2)
            if i > 0: v = min(v, dd[j, i - 1] + 1)
            dd[j, i] = v
    for j in range(NZ - 1, -1, -1):
        for i in range(NX - 1, -1, -1):
            v = dd[j, i]
            if j < NZ - 1:
                v = min(v, dd[j + 1, i] + 1)
                if i > 0: v = min(v, dd[j + 1, i - 1] + r2)
                if i < NX - 1: v = min(v, dd[j + 1, i + 1] + r2)
            if i < NX - 1: v = min(v, dd[j, i + 1] + 1)
            dd[j, i] = v
    return dd

def fill_holes(mask):
    outside = flood(~mask, (0, 0)); return ~outside

class Dem:
    def __init__(self, path):
        d = open(path, 'rb').read(); o = [0]
        def i32():
            v = struct.unpack_from('<i', d, o[0])[0]; o[0] += 4; return v
        assert i32() == 0x31524C57; i32(); i32()
        for _ in range(9): i32()
        self.C, self.R = 417, 385
        self.xs = [i32() for _ in range(self.C)]; self.zs = [i32() for _ in range(self.R)]
        self.h = struct.unpack_from('<%dh' % (self.C * self.R), d, o[0])
    def lower(self, axis, mm):
        i = bisect.bisect_left(axis, mm)
        if i < len(axis) and axis[i] == mm: return min(i, len(axis) - 2)
        return i - 1
    def height(self, x, z):  # ResourceLandExpedition.HeightAt, integer millimetres
        c, r = self.lower(self.xs, x), self.lower(self.zs, z)
        dx, dz = x - self.xs[c], z - self.zs[r]; sx, sz = self.xs[c + 1] - self.xs[c], self.zs[r + 1] - self.zs[r]; area = sx * sz
        east, north = dx * sz, dz * sx; at = r * self.C + c; h = self.h
        if east + north <= area: hh = h[at] * (area - east - north) + h[at + 1] * east + h[at + self.C] * north
        else: hh = h[at + self.C + 1] * (east + north - area) + h[at + 1] * (area - north) + h[at + self.C] * (area - east)
        return int(hh * 1000 // (128 * area)) if hh >= 0 else -int((-hh * 1000) // (128 * area))

def world(lx_mm, lz_mm):  # inverse of ResourceLandExpedition.MansionLocal (exact enough for sampling)
    return RX + (lx_mm * COS + lz_mm * SIN) // 10000, RZ + (-lx_mm * SIN + lz_mm * COS) // 10000

def single_opening(zc, opening, cell=CELL):
    """The kitchen door's one clear run of rows as (z0, z1). Two runs with blocked rows between them are refused: taking their
    min..max would turn the wall between them into part of the passage."""
    rows = np.flatnonzero(opening)
    if rows.size == 0:
        raise ValueError("kitchen west door: no clear row")
    if np.any(np.diff(rows) != 1):
        raise ValueError("kitchen west door: %d separate clear runs; refusing an ambiguous opening" % (np.count_nonzero(np.diff(rows) != 1) + 1))
    return zc[rows[0]] - cell / 2, zc[rows[-1]] + cell / 2


def main():
    d = pathlib.Path(sys.argv[1]); dem = Dem(sys.argv[2])
    index = json.loads((d / 'index.json').read_text())
    tris = np.fromfile(d / 'tris.bin', dtype=np.float32).reshape(-1, 3, 3).astype(np.float64)
    deco = ('SM_Picture', 'SM_Sconce', 'SM_Cobweb', 'SM_Chandelier')
    keep = np.zeros(len(tris), bool); lamp = np.zeros(len(tris), bool); at = 0
    for e in index:
        n = e['tris']
        if not any(e['mesh'].startswith(s) for s in deco): keep[at:at + n] = True
        if e['mesh'].startswith('SM_LampPost'): lamp[at:at + n] = True
        at += n
    assert at == len(tris)
    p, ny = samples(tris[keep]); pl, _ = samples(tris[lamp])
    def cells(pts):
        ok = (pts[:, 0] >= X0) & (pts[:, 0] < X1) & (pts[:, 2] >= Z0) & (pts[:, 2] < Z1); pts = pts[ok]
        return pts, ((pts[:, 0] - X0) / CELL).astype(int), ((pts[:, 2] - Z0) / CELL).astype(int)
    p_ok = (p[:, 0] >= X0) & (p[:, 0] < X1) & (p[:, 2] >= Z0) & (p[:, 2] < Z1); ny = ny[p_ok]
    p, ix, iz = cells(p); pl, lix, liz = cells(pl)
    floor = np.zeros((NZ, NX), bool); block = np.zeros((NZ, NX), bool); geom = np.zeros((NZ, NX), bool); lamps = np.zeros((NZ, NX), bool)
    up = (ny > 0.7) & (np.abs(p[:, 1] - FLOOR_Y) <= 0.4); floor[iz[up], ix[up]] = True
    band_y = (p[:, 1] > FLOOR_Y + LOW) & (p[:, 1] < FLOOR_Y + HIGH); block[iz[band_y], ix[band_y]] = True
    low = p[:, 1] < FLOOR_Y + HIGH; geom[iz[low], ix[low]] = True
    lamps[liz, lix] = True
    floor = erode(dilate(floor, disk(2)), disk(2))
    rk = disk(RADIUS / CELL)
    free = floor & ~dilate(block, rk)
    # the passage to the west wing: through the kitchen's west door frame to the west wing's rooms (x <= 0.4 m)
    door_cols = [i for i in range(NX) if WEST_DOOR_X[0] - CELL <= cell_center(i, 0)[0] <= WEST_DOOR_X[1] + CELL]
    zc = np.array([cell_center(0, j)[1] for j in range(NZ)])
    opening = np.array([not block[j, door_cols].any() for j in range(NZ)]) & (zc > 34.0) & (zc < 39.1)
    gap = single_opening(zc, opening)
    xc = np.array([cell_center(i, 0)[0] for i in range(NX)])
    connector = np.zeros((NZ, NX), bool)
    ax0, ax1, az0, az1 = ANNEX
    connector[np.ix_((zc >= az0 + RADIUS) & (zc <= az1 - RADIUS), (xc >= ax0 + RADIUS) & (xc <= ax1 - RADIUS))] = True   # the annex room
    connector[np.ix_((zc >= gap[0] + RADIUS) & (zc <= gap[1] - RADIUS), (xc >= ax1 - RADIUS) & (xc <= WEST_DOOR_X[1] + 0.5))] = True  # kitchen door
    for g0, g1 in WING_GAPS:                                                                                # into the west wing
        lo, hi = max(g0, az0) + RADIUS, min(g1, az1) - RADIUS
        if hi > lo: connector[np.ix_((zc >= lo) & (zc <= hi), (xc >= -0.25) & (xc <= ax0 + RADIUS))] = True
    reach = flood(free | connector, (int((HALL_SEED[1] - Z0) / CELL), int((HALL_SEED[0] - X0) / CELL)))
    # the porch: the union of the porch floor units (Veranda group) as built
    porch_box = np.zeros((NZ, NX), bool); vtri = np.zeros(len(tris), bool); at = 0
    for e in index:
        n = e['tris']
        if e['group'] == 'Veranda' and 'External_Floor' in e['mesh']:
            porch_box[np.ix_((zc >= e['min'][2]) & (zc <= e['max'][2]), (xc >= e['min'][0]) & (xc <= e['max'][0]))] = True
            vtri[at:at + n] = True
        at += n
    # the house footprint at body height without the porch floor, holes filled; the annex box around the passage belongs to it
    ph, _ = samples(tris[keep & ~vtri]); ph, hix, hiz = cells(ph)
    geom_house = np.zeros((NZ, NX), bool); lowh = ph[:, 1] < FLOOR_Y + HIGH; geom_house[hiz[lowh], hix[lowh]] = True
    annex = np.zeros((NZ, NX), bool); annex[np.ix_((zc >= ANNEX[2] - 0.1) & (zc <= ANNEX[3] + 0.5), (xc >= ANNEX[0]) & (xc <= ANNEX[1] + 0.6))] = True
    foot = fill_holes(geom_house | annex) & ~porch_box
    solid_out = dilate(foot | lamps, rk)
    # DEM per cell (in-map), distances
    demc = np.zeros((NZ, NX), np.int64); inmap = np.zeros((NZ, NX), bool)
    for j in range(NZ):
        for i in range(NX):
            x, z = cell_center(i, j); wx, wz = world(int(round(x * 1000)), int(round(z * 1000)))
            if 0 <= wx <= 649740 and 0 <= wz <= 599760: demc[j, i] = dem.height(int(wx), int(wz)); inmap[j, i] = True
    dist_foot = chamfer(foot | porch_box) * CELL
    dx = np.maximum(np.maximum(PORCH[0] - xc, 0), xc - PORCH[1])[None, :]; dz = np.maximum(np.maximum(PORCH[2] - zc, 0), zc - PORCH[3])[:, None]
    dist_porch = np.sqrt(dx * dx + dz * dz)
    s_emb = FOUNDATION_MM - dist_foot * 1000                          # 1:1 slope down from the plinth (presentation)
    base = np.where(inmap, np.maximum(demc, s_emb), 0).astype(np.int64)
    band = inmap & ~(foot | porch_box) & (dist_porch <= BAND) & ~solid_out
    # band height: from the floor at the porch edge to the ground at BAND m, along the line from the porch's nearest point
    bandh = np.zeros((NZ, NX), np.int64)
    for j, i in zip(*np.nonzero(band)):
        x, z = xc[i], zc[j]; px, pz = min(max(x, PORCH[0]), PORCH[1]), min(max(z, PORCH[2]), PORCH[3]); dd = dist_porch[j, i]
        if dd < 1e-6: bandh[j, i] = FLOOR_MM; continue
        ox, oz = px + (x - px) * BAND / dd, pz + (z - pz) * BAND / dd
        oi, oj = int((ox - X0) / CELL), int((oz - Z0) / CELL)
        outer = base[oj, oi] if 0 <= oi < NX and 0 <= oj < NZ and inmap[oj, oi] else demc[j, i]
        bandh[j, i] = int(round(FLOOR_MM + (outer - FLOOR_MM) * dd / BAND))
    embank = inmap & ~(foot | porch_box) & ~band & (s_emb > demc + 50) & (dist_foot <= 20)   # raised more than 5 cm: solid
    # inside = reached cells of the house (its footprint, the door thresholds and the passage); porch = reached cells outside it
    porch = reach & ~foot & ~connector
    cls = np.full((NZ, NX), '-', '<U1')
    cls[band] = 'b'
    cls[solid_out | embank | foot | porch_box] = '#'
    cls[reach & (foot | connector)] = '.'
    cls[porch & solid_out] = ':'
    cls[porch & ~solid_out] = ','
    # the picture's ground: under the house below the plinth, under the porch just below its boards (no dip before its edge), the
    # band as the rules walk it, elsewhere the plinth's 1:1 slope where it stands above the Wildwood (at most 5 cm on open ground)
    under = np.where(porch_box | porch, np.minimum(demc, FLOOR_MM - 50), np.minimum(demc, FOUNDATION_MM - 100))
    terrain = np.where(foot | porch_box | porch, under, np.where(band, bandh, np.maximum(demc, np.where(dist_foot <= 20, s_emb, 0)).astype(np.int64)))
    # report
    rows = [''.join(cls[j]) for j in range(NZ)]
    print('cells', NX, NZ, 'indoor', int((cls == '.').sum()), 'porch', int(((cls == ',') | (cls == ':')).sum()), 'band', int(band.sum()), 'embankment', int(embank.sum()))
    print('west door opening z %.2f..%.2f (centres %.2f..%.2f)' % (gap[0], gap[1], gap[0] + RADIUS, gap[1] - RADIUS))
    print('embankment width max %.1f m; band height %d..%d' % ((dist_foot * embank).max(), bandh[band].min(), bandh[band].max()))
    # porch <-> house openings (the doors)
    opens = [(round(xc[i], 2), round(zc[j], 2)) for j, i in zip(*np.nonzero(porch)) if j + 1 < NZ and cls[j + 1, i] == '.']
    xs = sorted(set(o[0] for o in opens)); runs = []
    for x in xs:
        if runs and abs(x - runs[-1][1]) <= CELL + 1e-6: runs[-1][1] = x
        else: runs.append([x, x])
    print('porch->house openings (x runs):', runs)
    hrows = []
    for j in range(NZ):
        line = []
        for i in range(NX):
            if cls[j, i] == 'b':
                v = (bandh[j, i] - 50000) // 10
                line.append(ALPHA[v // 62] + ALPHA[v % 62])
            else: line.append('--')
        hrows.append(''.join(line))
    out = {'cell': CELL, 'x0': X0, 'z0': Z0, 'columns': NX, 'rows': NZ, 'floor_mm': FLOOR_MM, 'foundation_mm': FOUNDATION_MM,
           'porch': PORCH, 'band': BAND, 'west_door': [round(gap[0], 3), round(gap[1], 3)], 'classes': rows, 'band_heights': hrows}
    (d / 'layout.json').write_text(json.dumps(out))
    np.savez_compressed(d / 'terrain.npz', terrain=terrain, inmap=inmap, foot=foot | porch_box, x0=X0, z0=Z0, cell=CELL)
    img = np.full((NZ, NX, 3), 255, np.uint8)
    col = {'.': (90, 190, 90), ',': (200, 170, 90), ':': (230, 140, 40), 'b': (160, 200, 230), '#': (40, 40, 40), '-': (255, 255, 255)}
    for k, v in col.items(): img[cls == k] = v
    img[embank] = (120, 80, 60)
    from PIL import Image
    Image.fromarray(img[::-1]).resize((NX * 3, NZ * 3), Image.NEAREST).save(d / 'layout.png')

ALPHA = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz"

if __name__ == '__main__':
    main()
