"""The giant sea turtle that carries the kitchen of Turtleback Reef: its shell under and round the floor, head, flippers and tail. It swims to the
east (+x). What moves is modelled with its joint in the origin and points to +z; the level turns it into its place (SWAY in turtleback.py).
floor() also lays the tiles of Lantern Festival."""
import math
import random

import numpy as np

from lvgen.clay import TAU, Clay, mix, rgb
from lvgen.dishes.looks_turtleback import spiral, star

TILE = 1.2
SEA = -6.0  # height of the sea floor; the kitchen's floor is 0
SHELL, PLATE, SEAM, EDGE = "#8f5f38", "#a9743f", "#e2bd78", "#6d4529"
SKIN, SCALE, LINE, BELLY = "#86ad58", "#4c7d43", "#d3dca0", "#e6dfb0"


def floor(rows, slab="#d3cdb4", joint="#c5bea4"):
    """The kitchen's floor, top at y = 0: square slabs, all alike, one on each tile (the user got dizzy from patterns)."""
    c = Clay()
    at = lambda i, j: ((i - len(rows[0]) // 2) * TILE, (len(rows) // 2 - j) * TILE)
    paved = sorted((i, j) for j, row in enumerate(rows) for i, ch in enumerate(row) if ch != " ")
    for y, half, colour in (-0.008, TILE / 2, joint), (0.0, TILE / 2 - 0.025, slab):
        tris = [[(x + a * half, y, z + b * half) for a, b in t] for x, z in (at(*p) for p in paved) for t in (((-1, -1), (1, -1), (1, 1)), ((-1, -1), (1, 1), (-1, 1)))]
        c.add(tris, np.tile((0, 1, 0), (len(tris), 3, 1)), colour, 0.1)
    return c


def sunk(c, y=SEA, water="#1d7398", most=0.42):
    """The colours of a model seen through the water: the deeper, the bluer. y: the height in the world at which the model's own 0 lies."""
    for k, p in enumerate(c.p):
        t = np.round(np.clip((p[:, :, 1].mean(1) + y) / SEA, 0, 1) * 6)[:, None] / 6 * most  # in six steps, to save colours
        c.c[k] = c.c[k] * (1 - t) + rgb(water) * t
    return c


def outline(rows, out=0.0, n=112):
    """A smooth oval round the kitchen, out metres outside its wall: [(x, z)], counter-clockwise from the east."""
    half = TILE / 2
    corners = np.array([((i - len(rows[0]) // 2) * TILE + a * half, (len(rows) // 2 - j) * TILE + b * half) for j, row in enumerate(rows) for i, ch in enumerate(row) if ch != " " for a in (-1, 1) for b in (-1, 1)])
    w, d = np.abs(corners).max(0)
    for power in np.arange(4.0, 1.99, -0.05):  # the roundest oval that all corners fit in
        size = float((np.abs(corners[:, 0] / w) ** power + np.abs(corners[:, 1] / d) ** power).max()) ** (1 / power)
        if size > 1.045:
            break
    a = np.linspace(0, TAU, n, endpoint=False)
    r = (np.abs(np.cos(a)) ** power + np.abs(np.sin(a)) ** power) ** (-1 / power) * size
    x, z = w * r * np.cos(a), d * r * np.sin(a)
    tx, tz = np.roll(x, -1) - np.roll(x, 1), np.roll(z, -1) - np.roll(z, 1)
    k = np.hypot(tx, tz)
    return np.stack([x + out * tz / k, z - out * tx / k], 1)


def shell(rows, plates=28, wide=1.55):
    """The shell round the kitchen: a flat top under the wall, then its rim of plates that bends down to the water."""
    c, n = Clay(), plates * 4
    ring = lambda out: outline(rows, out, n)
    edge = ring(0.12)
    top = [[(0, -0.03, 0), (*edge[i][:1], -0.03, edge[i][1]), (*edge[(i + 1) % n][:1], -0.03, edge[(i + 1) % n][1])] for i in range(n)]
    c.add(top, np.tile((0, 1, 0), (n, 3, 1)), SHELL, 0.2)
    # across the rim: out from the wall, height, and how much a plate bulges there
    across = [(0.12, -0.03, 0), (0.2, 0.03, 0.2), (0.55, 0.05, 1), (0.95, -0.06, 1), (wide * 0.86, -0.3, 0.7), (wide, -0.52, 0.2), (wide - 0.02, -0.78, 0), (wide - 0.45, -1.05, 0), (wide - 1.6, -1.5, 0)]
    fine = [0.0, 0.07, 0.3, 0.7, 0.93, 1.0]  # along one plate: its seams are narrow
    lines = {out: ring(out) for out, *_ in across}
    pts, cells = np.zeros((plates * 5 + 1, len(across), 3)), []
    for i in range(plates * 5 + 1):
        p, q = divmod(i, 5)
        s = (p + fine[q]) * 4
        lump = math.sin(math.pi * fine[q]) ** 0.5
        for j, (out, y, bulge) in enumerate(across):
            u, v = lines[out][int(s) % n], lines[out][(int(s) + 1) % n]
            x, z = u + (v - u) * (s % 1)
            pts[i, j] = (x, y + 0.085 * bulge * lump, z)
        if i < plates * 5:
            body = PLATE if p % 2 else mix(PLATE, SHELL, 0.45)
            for j in range(len(across) - 1):
                seam = q in (0, 4) and 0 < j < 5 or j == 0
                cells.append(rgb(SEAM) if seam else mix(body, "#ffffff", 0.10) if j == 2 else rgb(body) if j < 5 else mix(EDGE, "#1f4a58", 0.25 * (j - 5)))
    return c.grid(pts[::-1], np.array(cells).reshape(plates * 5, -1, 3)[::-1], 0.3)


def growth(rows):
    """What has settled on the old shell between the kitchen's wall and the rim: cushions of coral, starfish and shells, the largest where there is most room."""
    rnd, c, edge = random.Random(4), Clay(), outline(rows, 0.0, 224)
    turn = np.arctan2(edge[:, 1], edge[:, 0])
    order = np.argsort(turn)
    tiles = np.array([((i - len(rows[0]) // 2) * TILE, (len(rows) // 2 - j) * TILE) for j, row in enumerate(rows) for i, ch in enumerate(row) if ch != " "])
    spots, taken = [], []
    for p in np.stack(np.meshgrid(np.arange(-17, 17, 0.2), np.arange(-10, 10, 0.2)), -1).reshape(-1, 2):
        if np.hypot(*p) < np.interp(math.atan2(p[1], p[0]), turn[order], np.hypot(*edge[order].T), period=TAU):
            spots.append((min(np.hypot(*np.maximum(np.abs(tiles - p) - TILE / 2, 0).T).min(), np.hypot(*(edge - p).T).min()), *p))
    for room, x, z in sorted(spots, reverse=True):
        if room < 0.3 or any(math.dist((x, z), q) < 0.35 + room + r for r, *q in taken):
            continue
        taken.append((room, x, z))
        k = len(taken)
        if k % 5 in (0, 2):
            c.put(star(room, "#e98f4e", h=0.09) if k % 2 else spiral(room), (x, -0.03, z), yaw=rnd.uniform(0, 360))
            continue
        colour, a = ("#d9776b", "#dba548", "#a07ab8", "#6aa894")[k % 4], rnd.uniform(0, TAU)
        for i, size in enumerate((0.62, 0.5, 0.4)):
            at = (x + 0.5 * room * math.cos(a + i * 2.1), 0.0, z + 0.5 * room * math.sin(a + i * 2.1))
            c.ball(at, (size * room, size * room * 0.8, size * room), mix(colour, "#fff4e6", 0.14 * i), 2, bump=0.09, seed=k + i, gloss=0.3)
    return c


def _scales(long, wide, size, seed, gap=0.09):
    """Scales that cover a strip: polygons [(x, y)] in 0..long and -wide..wide, about size across, gap metres apart. Each is what lies nearer to its own seed than to any other."""
    rnd, seeds, out = random.Random(seed), [], []
    for i in range(-1, int(long / size) + 2):
        for j in range(-1, int(2 * wide / (size * 0.87)) + 2):
            seeds.append(np.array([(i + 0.5 * (j % 2) + rnd.uniform(-0.17, 0.17)) * size, -wide + (j + 0.5 + rnd.uniform(-0.17, 0.17)) * size * 0.87]))
    walls = [((1, 0), long), ((-1, 0), 0), ((0, 1), wide), ((0, -1), wide)]
    for a in seeds:
        poly = [a + size * 3 * np.array(k) for k in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for n, d in [(np.array(n, float), d - gap / 2) for n, d in walls] + [((b - a) / np.linalg.norm(b - a), (b @ b - a @ a) / 2 / np.linalg.norm(b - a) - gap / 2) for b in seeds if 0 < np.linalg.norm(b - a) < size * 2.6]:
            cut = []
            for p, q in zip(poly, poly[1:] + poly[:1]):
                u, v = p @ n - d, q @ n - d
                cut += [p] if u <= 0 else []
                cut += [p + (q - p) * u / (u - v)] if u * v < 0 else []
            poly = cut
            if not poly:
                break
        if len(poly) > 2 and abs(sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(poly, poly[1:] + poly[:1]))) > size * size * 0.16:
            out.append(poly)
    return out


def _scaled(c, at, long, wide, size, seed, colour=SCALE, lift=0.03):
    """Lays scales on a surface: at(x, y) -> (place, normal) there."""
    for k, poly in enumerate(_scales(long, wide, size, seed)):
        rim = [p + (q - p) * t for p, q in zip(poly, poly[1:] + poly[:1]) for t in (0, 1 / 3, 2 / 3)]
        mid = sum(rim) / len(rim)
        rings = [[mid + (p - mid) * f for p in rim] for f in (1.0, 0.8)]
        lay = [[np.add(*(np.array(v) * f for v, f in zip(at(*p), (1, h)))) for p in ring] for ring, h in zip(rings, (0.004, lift))]
        up = [[np.array(at(*p)[1]) for p in ring] for ring in rings]
        top, n0 = at(*mid)
        top, shade = np.array(top) + np.array(n0) * lift * 1.25, mix(colour, SKIN, 0.16 * (k % 3))
        for i in range(len(rim)):
            j = (i + 1) % len(rim)
            c.add([[lay[0][i], lay[0][j], lay[1][j]], [lay[0][i], lay[1][j], lay[1][i]]], [[up[0][i], up[0][j], up[1][j]], [up[0][i], up[1][j], up[1][i]]], mix(shade, LINE, 0.25), 0.3)
            c.add([lay[1][i], lay[1][j], top], [up[1][i], up[1][j], n0], shade, 0.35)
    return c


def limb(path, widths, thick=0.32, size=0.95, seed=0, n=44, around=16):
    """A flat, smooth limb along path [(x, z)], half as wide as widths say, with scales on top and a light belly."""
    t, k = np.linspace(0, 1, n), np.linspace(0, 1, len(path))
    line = np.array(path, float)
    x, z, w = (np.interp(t, k, v) for v in (line[:, 0], line[:, 1], widths))
    for _ in range(9):  # rounder than the points it was drawn with
        x[1:-1], z[1:-1], w[1:-1] = ((v[:-2] + 2 * v[1:-1] + v[2:]) / 4 for v in (x, z, w))
    dx, dz = np.gradient(x), np.gradient(z)
    m = np.hypot(dx, dz)
    high = thick * np.sqrt(np.maximum(w, 1e-4))

    def at(i, b):
        """On the surface: i counts along the limb (0 to n - 1), b is the angle round it: 0 at its right edge, half a turn at its left one."""
        X, Z, WW, H, DX, DZ = (np.interp(i, np.arange(n), v) for v in (x, z, w, high, dx / m, dz / m))
        return np.array([X + DZ * WW * math.cos(b), H * math.sin(b), Z - DX * WW * math.cos(b)]), np.array([DZ * math.cos(b) * H, math.sin(b) * WW, -DX * math.cos(b) * H]) / math.hypot(H * math.cos(b), WW * math.sin(b))
    a = np.linspace(0, TAU, around, endpoint=False)
    pts = np.array([[at(i, b)[0] for i in range(n)] for b in a])
    c = Clay().grid(pts, np.array([rgb(LINE if math.sin(b + TAU / around / 2) > -0.1 else BELLY) for b in a for _ in range(n - 1)]), 0.35, wrap_u=True, normals=np.array([[at(i, b)[1] for i in range(n)] for b in a]))
    long, wide = float(np.hypot(np.diff(x), np.diff(z)).sum()), max(widths)
    return _scaled(c, lambda u, v: at(u / long * (n - 1), math.acos(max(-1, min(1, v / wide)))), long * 0.985, wide * 0.97, size, seed)


def front_flipper(side=1):
    """side 1: the one on the right of a turtle that swims to +z."""
    return limb([(side * x, z) for x, z in ((-1.2, 0.2), (0.9, 0.7), (3.2, 1.0), (5.6, 0.2), (7.4, -1.7), (8.3, -4.0))], (1.3, 1.45, 1.55, 1.3, 0.85, 0.06), seed=3)


def back_flipper(side=1):
    return limb([(side * x, z) for x, z in ((-0.9, 0.8), (0.6, -0.1), (1.9, -1.4), (2.7, -3.0), (2.9, -4.3))], (1.0, 1.1, 1.2, 0.95, 0.1), seed=5, n=40)


def tail():
    return limb([(0, 1.0), (0, 0), (0, -1.0), (0.05, -2.3)], (0.75, 0.62, 0.42, 0.03), 0.42, 0.6, 7, 24, 14)


def head():
    """Neck and head, from the joint to the beak 5.6 m, with a friendly face that looks up to the player."""
    c = Clay()
    prof = [(-1.2, 1.5, 0.95), (0.0, 1.5, 0.95), (0.8, 1.5, 0.95), (1.5, 1.72, 1.1), (2.3, 2.05, 1.35), (3.1, 2.2, 1.45), (3.9, 2.02, 1.32), (4.6, 1.5, 1.05), (5.1, 0.92, 0.7), (5.4, 0.42, 0.36), (5.52, 0.02, 0.04)]
    n = 56
    z = np.interp(np.linspace(0, 1, n), (0, 0.72, 1), (-1.2, 4.4, 5.52))
    w, h = (np.interp(z, [p[0] for p in prof], [p[i] for p in prof]) for i in (1, 2))
    for _ in range(4):
        w[1:-1], h[1:-1] = ((v[:-2] + 2 * v[1:-1] + v[2:]) / 4 for v in (w, h))
    lift = np.interp(z, (-1.2, 1.5, 3.0, 5.5), (-0.75, -0.45, -0.05, -0.3))

    def at(i, b):
        W, H, Y, Z = (np.interp(i, np.arange(n), v) for v in (w, h, lift, z))
        k = np.interp(i, np.arange(n), np.gradient(w) / np.gradient(z))
        v = np.array([math.cos(b) * H, math.sin(b) * W, -k * H * 0.8])
        return np.array([W * math.cos(b), Y + H * math.sin(b), Z]), v / np.linalg.norm(v)
    a = np.linspace(0, TAU, 28, endpoint=False)
    beak = lambda i: z[i] > 4.75
    c.grid(np.array([[at(i, b)[0] for i in range(n)] for b in a]), np.array([rgb("#dcb567" if beak(i) else LINE if math.sin(b + 0.11) > -0.05 else BELLY) for b in a for i in range(n - 1)]), 0.4, wrap_u=True,
           normals=np.array([[at(i, b)[1] for i in range(n)] for b in a]))
    # scales on the crown and the neck, larger ones than on the limbs
    _scaled(c, lambda u, v: at(np.interp(u - 1.2, z, np.arange(n)), math.pi / 2 - v / 1.75), 5.75, 2.35, 1.05, 12, lift=0.05)
    for s in (-1, 1):  # big eyes high on the sides of the head, a lid above each
        x, y, k = s * 1.62, 0.72, 3.45
        c.ball((x, y, k), (0.66, 0.62, 0.7), "#fffdf4", 3, gloss=0.9).ball((x + s * 0.12, y + 0.27, k + 0.06), (0.5, 0.42, 0.52), "#2a1c16", 3, gloss=1.0)
        c.ball((x + s * 0.02, y + 0.63, k + 0.24), (0.16, 0.09, 0.16), "#ffffff", 2, gloss=1.0).ball((x + s * 0.24, y + 0.6, k - 0.16), (0.08, 0.06, 0.08), "#ffffff", 1, gloss=1.0)
        c.tube([(x + s * d, y + e, k + 0.8 * q) for q, d, e in ((-1, -0.1, -0.05), (-0.62, -0.42, 0.33), (0, -0.56, 0.47), (0.62, -0.42, 0.33), (1, -0.1, -0.05))], [0.1, 0.2, 0.24, 0.2, 0.1], SKIN, 8, 0.35)
        c.ball((s * 0.27, 0.42, 5.05), (0.08, 0.05, 0.11), "#5a3a20", 1)  # a nostril
    return c
