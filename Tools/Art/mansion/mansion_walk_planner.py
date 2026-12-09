"""Python mirror of the new mansion rules in ResourceLandExpedition (#280), for planning the Core test walks: plan(start, goal)
returns world waypoints whose straight 620 mm walks stay valid (BFS over the layout, string-pulled with a 40 mm side margin).
The layout comes from LAYOUT (default layout.json of the bake folder)."""
import json, math
import os
L = json.load(open(os.environ.get('LAYOUT', 'layout.json')))
MINX, MINZ, CELL, NX, NZ = int(L['x0'] * 1000), int(L['z0'] * 1000), 250, L['columns'], L['rows']
RX, RZ, C, S = 452968, 559225, 9781, 2079
R = 450; EAST, NORTH = 649740, 599760
def trunc(a, b): q = abs(a) // b; return q if a >= 0 else -q
def floordiv(v, s): return v // s
def local(x, z):
    dx, dz = x - RX, z - RZ
    return trunc(dx * C - dz * S, 10000), trunc(dx * S + dz * C, 10000)
def World(lx, lz): return RX + trunc(lx * C + lz * S, 10000), RZ + trunc(lz * C - lx * S, 10000)
def cell(lx, lz):
    i, j = floordiv(lx - MINX, CELL), floordiv(lz - MINZ, CELL)
    if i < 0 or j < 0 or i >= NX or j >= NZ: return '-'
    return L['classes'][j][i]
def west(lx, lz):
    # As Core's WestWingRoom: east of local X 0 the kitchen's own wall stands up to Z 34000.
    return ((-9000 <= lx <= -450 and 33000 <= lz <= 39000) or (-450 <= lx <= 400 and ((33000 <= lz <= 35500 and (lx <= 0 or lz >= 34000)) or 38000 <= lz <= 38940)) or
            (-11000 <= lx <= -9000 and 34000 <= lz <= 35000) or
            (-22000 <= lx <= -11000 and 33000 <= lz <= 39000) or (-24000 <= lx <= -22000 and 34000 <= lz <= 35000) or
            (-35000 <= lx <= -24000 and 33000 <= lz <= 39000) or (-37000 <= lx <= -35000 and 33000 <= lz <= 35000) or
            (-46000 <= lx <= -37000 and 32000 <= lz <= 39000))
FACES = [(-48353, 205, 28037, 41500), (-48395, -47190, 40319, 41500)]
RINGS = [(275087, 321918, 12000), (376621, 337660, 9000)]
def bounds(x, z): return R <= x <= EAST - R and R <= z <= NORTH - R
def passage(x, z):
    lx, lz = local(x, z); c = cell(lx, lz); return c in '.,:' or west(lx, lz)
def roof(x, z):
    lx, lz = local(x, z); return cell(lx, lz) == '.' or west(lx, lz)
def house(x, z):
    lx, lz = local(x, z); c = cell(lx, lz)
    if c in '.:#' or west(lx, lz): return True
    return any(f[0] - R < lx < f[1] + R and f[2] - R < lz < f[3] + R for f in FACES)
def valid(x, z, mansion):
    if not bounds(x, z) or (mansion and not passage(x, z)) or (not mansion and house(x, z)): return False
    return all((x - bx) ** 2 + (z - bz) ** 2 >= br * br for bx, bz, br in RINGS)
def walk(x, z, tx, tz, mansion=True, step=620):
    """Straight steps of at most `step` mm (integer interpolation) as the Core tests do; returns the positions."""
    dx, dz = tx - x, tz - z; n = max(1, math.ceil(math.hypot(dx, dz) / step)); pts = []
    for k in range(1, n + 1): pts.append((x + dx * k // n if dx >= 0 else x - (-dx * k) // n, z + dz * k // n if dz >= 0 else z - (-dz * k) // n))
    return pts

def plan(start, goal, mansion=True):
    """BFS over 250 mm cells of the local layout (mansion route cells), then string-pulled into world waypoints whose
    straight 620 mm walks stay valid."""
    from collections import deque
    def ok_cell(i, j):
        lx, lz = MINX + i * CELL + 125, MINZ + j * CELL + 125
        x, z = World(lx, lz); return valid(x, z, mansion)
    lx0, lz0 = local(*start); lx1, lz1 = local(*goal)
    s = ((lx0 - MINX) // CELL, (lz0 - MINZ) // CELL); g = ((lx1 - MINX) // CELL, (lz1 - MINZ) // CELL)
    prev = {s: None}; q = deque([s])
    while q:
        c = q.popleft()
        if c == g: break
        for d in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c[0] + d[0], c[1] + d[1])
            if n in prev or not (-200 <= n[0] < NX and 0 <= n[1] < NZ + 40) or not ok_cell(*n): continue
            prev[n] = c; q.append(n)
    if g not in prev: return None
    path = []; c = g
    while c is not None: path.append(c); c = prev[c]
    path.reverse()
    pts = [start] + [World(MINX + i * CELL + 125, MINZ + j * CELL + 125) for i, j in path[1:-1]] + [goal]
    out = [start]; k = 0
    while k < len(pts) - 1:
        best = None
        for m in range(len(pts) - 1, k, -1):
            if clear_line(pts[k], pts[m], mansion): best = m; break
        if best is None: return None  # no straight, valid leg onward: never hand back a waypoint the line test rejected
        out.append(pts[best]); k = best
    return out


def clear_line(a, b, mansion, step=50, side=40):
    """Valid every `step` mm along the segment and `side` mm to either side of it (so any tick sampling of it is valid)."""
    dx, dz = b[0] - a[0], b[1] - a[1]; L = math.hypot(dx, dz)
    if L == 0: return valid(*a, mansion)
    nx, nz = -dz / L, dx / L; n = max(1, math.ceil(L / step))
    for k in range(n + 1):
        x, z = a[0] + dx * k / n, a[1] + dz * k / n
        for o in (0, side, -side):
            if not valid(int(round(x + nx * o)), int(round(z + nz * o)), mansion): return False
    return True
