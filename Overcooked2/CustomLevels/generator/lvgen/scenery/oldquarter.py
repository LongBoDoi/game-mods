"""The old quarter round Train Street Market, modelled with lvgen.clay: the streets, tube houses with their shops, the city gate, trees, what
drives, walks and stands about. 1 unit = 1 m; y = 0 is the kitchen floor, the pavements lie at PAVE, the asphalt at ROAD.
Fronts point to -z, as in market.py, whose boxes and goods are used here too."""
import math
import random

import numpy as np

from lvgen.scenery.citizens import person, stool
from lvgen.clay import Clay, TAU, mix, rgb
from lvgen.scenery.market import box, heap

PAVE, ROAD, GRAVEL = -0.12, -0.17, -0.16
STONE, KERB, ASPHALT, LANE = "#cbbda5", "#b7afa0", "#70737b", "#a8a093"
WEST, NORTH, SOUTH = (-20.4, -16.4), (10.4, 12.6), (-13.2, -10.4)  # the asphalt of the west street (x), of the cross street and of the lane (z)


# ---- the ground
def flat(c, x0, x1, z0, z1, y, colour, gloss=0.1, step=3.0):
    """A level rectangle, in pieces of at most `step`."""
    xs, zs = (np.linspace(a, b, max(1, math.ceil((b - a) / step)) + 1) for a, b in ((x0, x1), (z0, z1)))
    pts = np.array([[(x, y, z) for z in zs] for x in xs])
    return c.grid(pts, colour, gloss, normals=np.tile((0.0, 1.0, 0.0), (len(xs), len(zs), 1)))


def blot(c, x, z, y, r, colour, squash=0.6, seed=0, n=11, gloss=0.1):
    """A flat patch with a soft outline: a puddle, a stain, a lid (squash 1, seed None)."""
    rnd = random.Random(seed)
    k = [1 if seed is None else rnd.uniform(0.72, 1.1) for _ in range(n)]
    p = [(x + r * k[i] * math.cos(i * TAU / n), y, z + r * k[i] * squash * math.sin(i * TAU / n)) for i in range(n)]
    return c.add([[(x, y, z), p[i], p[(i + 1) % n]] for i in range(n)], np.tile((0, 1, 0), (n, 3, 1)), colour, gloss)


def paving(c, x0, x1, z0, z1, nx, nz, colour=STONE, y=PAVE):
    """Large slabs, all alike, with joints only a little darker."""
    flat(c, x0, x1, z0, z1, y - 0.006, mix(colour, "#5a4a38", 0.13))
    dx, dz = (x1 - x0) / nx, (z1 - z0) / nz
    for i in range(nx):
        for j in range(nz):
            flat(c, x0 + i * dx + 0.02, x0 + (i + 1) * dx - 0.02, z0 + j * dz + 0.02, z0 + (j + 1) * dz - 0.02, y, colour)
    return c


def kerb(c, a, b, step=2.4):
    """Kerbstones from a to b, both (x, z), 0.2 wide."""
    (ax, az), (bx, bz) = a, b
    ln = math.hypot(bx - ax, bz - az)
    n = max(1, round(ln / step))
    for i in range(n):
        t = (i + 0.5) / n
        box(c, (ax + (bx - ax) * t, ROAD - 0.02, az + (bz - az) * t), (ln / n - 0.02, PAVE + 0.02 - ROAD + 0.02, 0.2), KERB, yaw=-math.degrees(math.atan2(bz - az, bx - ax)))
    return c


def leaves(c, spots, n, seed=0, y=PAVE, colours=("#d98a2b", "#c2532c", "#e8b63a", "#9c6b2e")):
    """Fallen leaves round some places: (x, z, how far)."""
    rnd, tris, cols = random.Random(seed), [], []
    for i in range(n):
        x, z, r = spots[i % len(spots)]
        a, q, turn, s = rnd.uniform(0, TAU), r * math.sqrt(rnd.random()), rnd.uniform(0, TAU), rnd.uniform(0.07, 0.11)
        x, z = x + q * math.cos(a), z + q * math.sin(a)
        p = [(x + s * k * math.cos(turn + b), y + 0.012, z + s * k * math.sin(turn + b)) for k, b in ((1.3, 0), (0.6, 1.57), (1.3, 3.14), (0.6, 4.71))]
        tone = rnd.choice(colours)
        tris += [(p[0], p[1], p[2]), (p[0], p[2], p[3])]; cols += [tone, tone]
    return c.add(tris, np.tile((0, 1, 0), (len(tris), 3, 1)), cols)


def ground(far=(-34.0, 34.0, -22.0, 32.0)):
    """Everything under one's feet outside the kitchen: the west street, the cross street in the north, the lane in the south, pavements in
    large slabs, plain gravel where the railway lies."""
    c, (x0, x1, z0, z1), (w0, w1) = Clay(), far, WEST
    flat(c, x0, 16.2, z0, z1, ROAD, ASPHALT)
    flat(c, 16.2, 19.8, z0, z1, GRAVEL, "#a59d90")
    flat(c, 19.8, x1, z0, z1, ROAD, ASPHALT)
    for a, b in ((z0, NORTH[0]), (NORTH[1], z1)):  # beyond the railway
        flat(c, 19.8, x1, a, b, PAVE - 0.02, STONE)
    # the ring round the kitchen, two corners cut round
    for i, j, a, b, nx, nz in ((-16.2, -15, -9, 9, 1, 15), (15, 16.2, -9, 9, 1, 15), (-15, 16.2, 9, 10.2, 26, 1), (-15, 16.2, -10.2, -9, 26, 1)):
        paving(c, i, j, a, b, nx, nz)
    for s in (-1, 1):
        for k in range(6):  # a quarter of a round slab, and its kerb
            t = [math.pi / 2 * (k + e) / 6 for e in (0, 1)]
            p = [(-15 - 1.2 * math.cos(u), s * (9 + 1.2 * math.sin(u))) for u in t]
            c.add([[(-15, PAVE, 9 * s), (p[0][0], PAVE, p[0][1]), (p[1][0], PAVE, p[1][1])]], np.tile((0, 1, 0), (1, 3, 1)), STONE)
            p = [(-15 - 1.3 * math.cos(u), s * (9 + 1.3 * math.sin(u))) for u in t]
            kerb(c, *p)
        kerb(c, (-15, 10.3 * s), (16.2, 10.3 * s))
    kerb(c, (-16.3, -9), (-16.3, 9))
    # the far sides
    far_side = "#c4b69d"
    paving(c, w0 - 2.1, w0 - 0.2, z0, 10.2, 2, 32)
    flat(c, x0, w0 - 2.1, z0, 10.2, PAVE, far_side)
    kerb(c, (w0 - 0.1, z0), (w0 - 0.1, 10.2)); kerb(c, (x0, 10.3), (w0, 10.3))
    for a, b in ((x0, w0), (w1, 16.2)):
        flat(c, a, b, NORTH[1] + 0.2, z1, PAVE, far_side); kerb(c, (a, NORTH[1] + 0.1), (b, NORTH[1] + 0.1))
    paving(c, w1, 16.2, *SOUTH, 22, 2, LANE, ROAD + 0.008); paving(c, w1 + 0.2, 16.2, z0, -13.4, 27, 7)
    kerb(c, (w1 + 0.1, z0), (w1 + 0.1, -13.2)); kerb(c, (w1, -13.3), (16.2, -13.3))
    # worn and mended asphalt, all in faint tones
    y = ROAD + 0.004
    for x in (-17.95, -16.95, -19.85, -18.95):
        flat(c, x - 0.16, x + 0.16, z0, z1, y, "#777a82")
    for x, z, w, d in ((-19.6, -6.2, 1.1, 1.9), (-17.2, 3.4, 1.0, 2.6), (-6.4, 12.0, 2.8, 1.1), (6.3, 11.2, 2.2, 0.9)):
        flat(c, x - w / 2, x + w / 2, z - d / 2, z + d / 2, y + 0.003, "#696c74")
    for k in range(int((z1 - z0) / 3)):  # the middle line, nearly gone
        z = z0 + 1 + 3 * k
        if not (4.2 < z < 9.8 or NORTH[0] - 1 < z < NORTH[1] + 0.5):
            flat(c, -18.46, -18.34, z, z + 1.3, y + 0.006, "#8f929a")
    for k in range(4):  # the zebra crossing before the gate
        flat(c, -20.1 + k, -19.6 + k, 5.4, 7.0, y + 0.006, "#b9bbbd")
    for x, z in ((-17.3, -3.4), (-19.5, 1.2), (-12.6, 11.7), (8.8, 12.2), (6.0, -11.7)):
        blot(c, x, z, y + 0.008, 0.36, "#595c64", 1, None, 14); blot(c, x, z, y + 0.011, 0.29, "#7d8088", 1, None, 14)
        for k in range(3):
            flat(c, x - 0.19, x + 0.19, z - 0.15 + 0.12 * k, z - 0.09 + 0.12 * k, y + 0.014, "#5f626a")
    leaves(c, ((-20.0, -5.2, 1.5), (-19.2, -3.4, 1.6)), 34, 1, ROAD + 0.01); leaves(c, ((-21.0, -5.9, 0.9), (-21.4, -2.9, 0.9)), 14, 2)
    leaves(c, ((-9.9, 11.4, 1.7), (1.1, 11.4, 1.7), (11.3, 11.4, 1.7)), 60, 3, ROAD + 0.01, ("#d9622e", "#c2432c", "#e8a33a", "#8a5a33"))
    for i, (x, z, r) in enumerate(((-16.95, -5.6, 0.42), (-19.9, 4.2, 0.36), (-7.0, -10.75, 0.42), (12.6, 11.0, 0.5))):
        blot(c, x, z, y + 0.005, r, "#7d8c9a", 0.62, i, gloss=0.8); blot(c, x - 0.05, z + 0.04, y + 0.009, r * 0.62, "#8d9dab", 0.6, i, gloss=0.8)
    return c


# ---- the city gate
def quad(c, a, b, d, e, n, colour, gloss=0.1):
    """Four corners in turn round a flat face that looks to n."""
    return c.add([[a, b, d], [a, d, e]], np.tile(np.asarray(n, float), (2, 3, 1)), colour, gloss)


def tufts(c, spots, seed=0, tone="#6f9a45", size=0.2):
    """Grass and little ferns that grow out of old walls and kerbs."""
    rnd = random.Random(seed)
    for x, y, z in spots:
        for k in range(4):
            c.leaf((x, y, z), size * rnd.uniform(0.7, 1.3), 0.07, mix(tone, "#a9c95a", rnd.random() * 0.6), yaw=k * 90 + rnd.uniform(0, 70), pitch=-rnd.uniform(35, 75), curl=0.2, n=2)
    return c


BRICK = ("#a97a5c", "#a07254", "#b28465", "#a5765a", "#ad8063")


def masonry(c, x0, x1, h, z, hole=None, seed=0, course=0.28, length=0.6, side=False):
    """A brick wall from x0 to x1 that looks to -z (side: from z = x0 to x1, looking to +x). hole = (middle, half width, spring): an arch through it."""
    rnd = random.Random(seed)
    at = (lambda x, y, off: (z + off, y, x)) if side else (lambda x, y, off: (x, y, z - off))
    n = (1, 0, 0) if side else (0, 0, -1)
    mid, a, spring = hole or (0, 0, -1)
    half = lambda y: a if y <= spring else math.sqrt(max(0.0, a * a - (y - spring) ** 2))
    rows = round(h / course)
    for j in range(rows):
        y0, y1 = h * j / rows, h * (j + 1) / rows
        old = 0.34 * max(0, 1 - y0 / 0.7) + 0.26 * max(0, 1 - (h - y1) / 0.6)  # damp below, rain above
        runs = [(x0, x1)] if y0 >= spring + a or not hole else [(x0, None), (None, x1)]
        for l, r in runs:
            e = lambda x, y, s: mid + s * half(y) if x is None else x  # the edge of the hole at this height
            quad(c, at(e(l, y0, 1), y0, 0), at(e(r, y0, -1), y0, 0), at(e(r, y1, -1), y1, 0), at(e(l, y1, 1), y1, 0), n, "#8a6a52")
            x = x0 - (length / 2 if j % 2 else 0)
            while x < x1:
                p, q = x + 0.018, x + length - 0.018
                p0, p1 = max(p, e(l, y0, 1)), max(p, e(l, y1, 1))
                q0, q1 = min(q, e(r, y0, -1)), min(q, e(r, y1, -1))
                if q0 - p0 > 0.03 or q1 - p1 > 0.03:
                    tone = mix(mix(rnd.choice(BRICK), "#d9b48c", rnd.random() * 0.12), "#5f6446", min(0.6, old * rnd.uniform(0.7, 1.3)))
                    quad(c, at(p0, y0 + 0.018, 0.012), at(max(p0, q0), y0 + 0.018, 0.012), at(max(p1, q1), y1 - 0.018, 0.012), at(p1, y1 - 0.018, 0.012), n, tone)
                x += length
    return c


def hip_roof(w, d, h, ridge, tile="#9a4a35", lift=0.22, rib=0.2, rows=4):
    """A curved tile roof with raised corners: eaves w x d at y = 0, the ridge (its length) at h."""
    c = Clay()
    for s, (a, b) in ((0, (w, d)), (1, (d, w)), (2, (w, d)), (3, (d, w))):  # south, east, north, west
        top_a, top_b = (ridge, 0.16) if s % 2 == 0 else (0.16, ridge)
        cols = max(4, 2 * round(a / rib / 2) + 1)
        us, ts = np.linspace(-1, 1, cols + 1), np.linspace(0, 1, rows + 1)
        pts = np.array([[(u * (a + (top_a - a) * t) / 2, h * (0.55 * t + 0.45 * t * t) + lift * abs(u) ** 5 * (1 - t) ** 2, -(b + (top_b - b) * t) / 2) for t in ts] for u in us])
        col = np.array([[rgb(mix(tile, "#e0a07c" if i % 2 else "#4f2a20", 0.14 if i % 2 else 0.12 + 0.05 * (j % 2))) for j in range(rows)] for i in range(cols)])
        c.put(Clay().grid(pts, col, 0.15), yaw=-90 * s)
        c.put(Clay().grid(np.stack([pts[:, 0], pts[:, 0] - (0, 0.09, 0)], 1), mix(tile, "#2a1610", 0.45), normals=np.tile((0.0, 0.0, -1.0), (cols + 1, 2, 1))), yaw=-90 * s)
        c.put(Clay().tube([pts[-1, k] + (0, 0.02, 0) for k in range(rows + 1)] , [0.05] * rows + [0.04], mix(tile, "#e9c9a0", 0.35), 5), yaw=-90 * s)
    return c.tube([(-ridge / 2 - 0.12, h + 0.20, 0), (-ridge / 2, h + 0.05, 0), (ridge / 2, h + 0.05, 0), (ridge / 2 + 0.12, h + 0.20, 0)], [0.03, 0.075, 0.075, 0.03], mix(tile, "#e9c9a0", 0.35), 6)


def city_gate(w=6.0, d=1.7, h=4.15, a=2.0, spring=1.45):
    """An old gate of the city: weathered brick, one wide arch with the street running through, a little pavilion on top, a wall with a
    side door towards the houses (-x). Its south face is z = 0; it stands on the asphalt."""
    c, stone, W = Clay(), "#c4ab84", w / 2
    masonry(c, -W, W, h, 0, (0, a, spring), 1)
    masonry(c, 0, d, h, W, None, 2, side=True)
    quad(c, (-W, 0, 0), (-W, 0, d), (-W, h, d), (-W, h, 0), (-1, 0, 0), BRICK[1])
    way = [(s * a, y) for s, y in ((-1, 0.0), (-1, spring))] + [(-a * math.cos(t), spring + a * math.sin(t)) for t in np.linspace(0, math.pi, 13)[1:-1]] + [(a, spring), (a, 0.0)]
    for k, (p, q) in enumerate(zip(way, way[1:])):  # the inside of the passage
        n = np.array([-(p[0] + q[0]), 2 * spring - p[1] - q[1] if p[1] + q[1] > 2 * spring else 0, 0]); n = n / np.linalg.norm(n)
        quad(c, (*p, 0), (*q, 0), (*q, d), (*p, d), n, mix("#7f5f4a", "#a07a5c", 0.4 * (k % 2)))
    for p, q in ((((-W, 0), (-a, 0)), *zip(way[1:], way[2:-1]), ((a, 0), (W, 0)))):  # its back, open too: the sun shines through
        quad(c, (*p, d), (*q, d), (q[0], h, d), (p[0], h, d), (0, 0, 1), BRICK[1])
    for k in range(17):  # the stones of the arch
        t0, t1 = (math.pi * (k + e) / 17 for e in (0.03, 0.97))
        for r0, r1, z0, z1, nn in ((a - 0.01, a + 0.32, -0.06, -0.06, (0, 0, -1)), (a + 0.32, a + 0.32, -0.06, 0.02, None)):
            p = [(-r0 * math.cos(t0), spring + r0 * math.sin(t0), z0), (-r1 * math.cos(t0), spring + r1 * math.sin(t0), z1), (-r1 * math.cos(t1), spring + r1 * math.sin(t1), z1), (-r0 * math.cos(t1), spring + r0 * math.sin(t1), z0)]
            quad(c, *p, nn or (-math.cos((t0 + t1) / 2), math.sin((t0 + t1) / 2), 0), mix(stone, "#8f7b5c", 0.10 + 0.22 * (k % 2)))
    for s in (-1, 1):  # foot, and the course the arch springs from
        x, ln = s * (W + a) / 2, W - a
        box(c, (x, -0.02, d / 2), (ln + 0.16, 0.36, d + 0.16), "#8d8272"); box(c, (x, spring - 0.10, d / 2), (ln + 0.06, 0.12, d + 0.10), stone)
    for y, out, k in ((h, 0.10, 0), (h + 0.12, 0.17, 1)):
        box(c, (0, y, d / 2), (w + 2 * out, 0.12, d + 2 * out), mix(stone, "#8f7b5c", 0.3 * k))
    y = h + 0.24
    for k in range(9):  # the parapet: posts, and between them stone lattice
        x = -W + 0.08 + (w - 0.16) * k / 8
        box(c, (x, y, 0.02), (0.17, 0.52, 0.17), stone); box(c, (x, y + 0.52, 0.02), (0.23, 0.06, 0.23), "#dcc9a2")
        if k < 8:
            m = x + (w - 0.16) / 16
            box(c, (m, y, 0.02), (0.56, 0.38, 0.08), mix(stone, "#8f7b5c", 0.35))
            for dx in (-0.14, 0.14):
                box(c, (m + dx, y + 0.09, -0.02), (0.14, 0.2, 0.03), "#57483a")
    for s in (0, 1):
        box(c, (W - 0.06, y, 0.55 + 0.7 * s), (0.08, 0.38, 0.55), mix(stone, "#8f7b5c", 0.35)); box(c, (W - 0.06, y, 0.9 + 0.72 * s), (0.17, 0.52, 0.17), stone)
    y0 = h - 0.65
    box(c, (0, y0, -0.05), (1.7, 0.56, 0.08), "#8a4a34"); box(c, (0, y0 + 0.06, -0.08), (1.54, 0.44, 0.08), "#e2d0a6")  # a tablet, too worn to read
    for k in range(3):
        box(c, (-0.44 + 0.44 * k, y0 + 0.17, -0.095), (0.2, 0.22, 0.08), "#b99a6a")
    # the pavilion
    pw, pd, ph, z = 3.0, 1.15, 1.12, d / 2 + 0.05
    box(c, (0, y, z), (pw + 0.4, 0.14, pd + 0.3), "#a89474"); box(c, (0, y + 0.14, z), (pw, ph, pd), "#e3b45f")
    for k in range(4):
        x = -pw / 2 + 0.07 + (pw - 0.14) * k / 3
        box(c, (x, y + 0.14, z - pd / 2), (0.15, ph, 0.10), "#c98f45")
        if k < 3:
            m = x + (pw - 0.14) / 6
            box(c, (m, y + 0.20, z - pd / 2 + 0.02), (0.46, 0.62, 0.08), "#4a3428"); c.ball((m, y + 0.82, z - pd / 2 + 0.0), (0.23, 0.16, 0.03), "#4a3428", 2)
    box(c, (pw / 2, y + 0.34, z), (0.06, 0.52, 0.5), "#4a3428")
    c.put(hip_roof(pw + 0.8, pd + 0.75, 0.68, 2.0), (0, y + 0.14 + ph, z))
    # the side wall with its door
    x0, x1, hh = -W - 1.95, -W, 2.24
    masonry(c, x0, x1, hh, 0.45, (-W - 0.95, 0.5, 1.1), 3)
    quad(c, (x0, hh, 0.45), (x1, hh, 0.45), (x1, hh, 1.1), (x0, hh, 1.1), (0, 1, 0), BRICK[1]); quad(c, (-W - 1.5, 0, 0.9), (-W - 0.4, 0, 0.9), (-W - 0.4, 1.7, 0.9), (-W - 1.5, 1.7, 0.9), (0, 0, -1), "#5a4436")
    box(c, ((x0 + x1) / 2, hh, 0.77), (1.95, 0.12, 0.8), stone)
    for i in range(7):
        box(c, (x0 + 0.14 + 0.278 * i, hh + 0.12, 0.77), (0.25, 0.09, 0.62), mix("#9a4a35", "#d98a64", 0.3 * (i % 2)))
    tufts(c, [(-2.7, h + 0.2, -0.12), (2.5, h + 0.2, -0.1), (-0.9, h + 0.22, -0.1), (W + 0.1, h + 0.2, 1.2), (-W - 1.2, hh + 0.2, 0.6), (-2.95, 0.3, -0.1), (2.2, spring + 0.03, -0.06)], 4)
    for k in range(5):  # a young fig has taken root in the joints
        c.leaf((2.55, 2.75 + 0.05 * k, -0.02), 0.34, 0.15, ("#4f8f3c", "#6fae48")[k % 2], yaw=180 + (k - 2) * 38, pitch=20 - 26 * (k % 3), curl=0.35, n=3)
    return c.tube([(2.55, 2.8, -0.03), (2.6, 2.3, -0.05), (2.5, 1.75, -0.04), (2.62, 1.3, -0.03)], [0.035, 0.028, 0.02, 0.006], "#8a7a60", 5)


# ---- tube houses
GREEN, WHITE, WOOD = "#3f7f6a", "#f6eeda", "#7a4f30"
OCHRE, SUN, ROSE, MINT, CREAM, SKY = "#e9b44c", "#f0c463", "#e6ab98", "#b7cfa4", "#efdfba", "#bcd3d6"


def window(c, x, y, w, h, z=0.0, leaf=GREEN, opened=0):
    """A tall window with two louvred leaves in the wall z = `z`; opened: how many degrees the leaves stand open."""
    box(c, (x, y - 0.06, z - 0.02), (w + 0.18, h + 0.14, 0.06), WHITE); box(c, (x, y, z - 0.04), (w, h, 0.05), "#4a382e")
    for s in (-1, 1):
        one, m = box(Clay(), (-s * w / 4, 0, 0), (w / 2 - 0.02, h - 0.03, 0.04), leaf), -s * w / 4
        for k in range(6):
            y0 = 0.08 + (h - 0.17) * k / 6
            quad(one, (m - w / 4 + 0.07, y0, -0.024), (m + w / 4 - 0.07, y0, -0.024), (m + w / 4 - 0.07, y0 + (h - 0.17) / 6 * 0.55, -0.024), (m - w / 4 + 0.07, y0 + (h - 0.17) / 6 * 0.55, -0.024), (0, 0, -1), mix(leaf, "#173a30", 0.35))
        c.put(one, (x + s * w / 2, y + 0.01, z - 0.08), yaw=-s * opened)
    return c


def bush(c, at, r, colour="#5a9c40", bloom=None, seed=0, n=3):
    """A round shrub; bloom: the colour of its flowers."""
    rnd, (x, y, z) = random.Random(seed), at
    for k in range(n):
        q, a = r * 0.45 * (k > 0), k * 2.4 + seed
        c.ball((x + q * math.cos(a), y + r * (0.75 + 0.2 * (k % 2)), z + q * math.sin(a)), r * rnd.uniform(0.68, 0.85), mix(colour, "#b6d66a", 0.22 * rnd.random()), 1 if r < 0.12 else 2, 0.12, seed * 7 + k)
    for k in range(7 if bloom else 0):
        a, t = k * 2.4, 0.35 + 0.09 * k
        c.ball((x + r * 1.05 * math.sin(t) * math.cos(a), y + r * 0.8 + r * math.cos(t), z + r * 1.05 * math.sin(t) * math.sin(a)), r * 0.24, mix(bloom, "#ffffff", 0.2 * (k % 2)), 1)
    return c


def blades(c, at, n, length, width, colour="#5a9c40", seed=0, pitch=(25, 65)):
    """A rosette of simple leaves, each folded once."""
    rnd, (x, y, z) = random.Random(seed), at
    for k in range(n):
        a, e, ln = k * 2.4 + seed, math.radians(rnd.uniform(*pitch)), length * rnd.uniform(0.8, 1.15)
        out, side = np.array([math.cos(a), 0, math.sin(a)]), np.array([-math.sin(a), 0, math.cos(a)]) * width / 2
        p0 = np.array([x, y, z]); p1 = p0 + ln * 0.55 * (out * math.cos(e) + (0, math.sin(e), 0)); p2 = p1 + ln * 0.5 * (out * math.cos(e * 0.1) + (0, math.sin(e * 0.1) - 0.25, 0))
        up, tone = np.array([-out[0] * 0.5, 0.85, -out[2] * 0.5]), mix(colour, "#c2dd76", rnd.random() * 0.35)
        for d in (1, -1):
            c.add([[p0, p1 - side, p1 + side], [p2, p1 - side, p1 + side]], np.tile(up * d, (2, 3, 1)), tone if d > 0 else mix(tone, "#1f3a18", 0.3))
    return c


def pot(kind="bush", r=0.15, colour="#b5593a", seed=0, bloom=None):
    """A potted plant: bush, blades (a palm lily) or tall (a small fig)."""
    c = Clay().lathe([(r * 0.68, 0), (r, r * 1.35), (r * 1.1, r * 1.4), (r * 1.1, r * 1.6), (r * 0.9, r * 1.6), (0, r * 1.5)], [colour, colour, mix(colour, "#ffffff", 0.15), mix(colour, "#ffffff", 0.15), "#5a4030"], 8)
    if kind == "blades":
        return blades(c, (0, r * 1.5, 0), 11, r * 3.0, r * 0.75, seed=seed)
    if kind == "tall":
        return bush(c.tube([(0, r * 1.4, 0), (r * 0.2, r * 4, 0)], r * 0.16, "#7a5a3a", 5), (r * 0.2, r * 3.7, 0), r * 1.6, bloom=bloom, seed=seed, n=4)
    return bush(c, (0, r * 1.45, 0), r * 1.25, bloom=bloom, seed=seed)


def cascade(c, x, y, z, w, drop, colour="#e23a8a", seed=0, n=16):
    """Bougainvillea over a rail: x to x + w at height y, hanging down in front of z."""
    rnd = random.Random(seed)
    for k in range(n):
        t, f = (k + 0.5) / n, rnd.random()
        r = rnd.uniform(0.09, 0.16)
        c.ball((x + w * t, y + 0.10 - f * drop * math.sin(math.pi * min(1, 0.25 + t)), z - 0.05 - 0.08 * rnd.random()), (r, r * 0.8, r * 0.8), "#5a9c40" if k % 4 == 1 else mix(colour, "#ffd0e4", rnd.random() * 0.3), 1, 0.15, seed + k)
    return c


def garment(c, x, y, z, colour, kind="shirt", s=1.0):
    """Something on a clothes line, seen from both sides."""
    parts = dict(shirt=[(-0.15, 0.15, 0, -0.42), (-0.27, 0.27, 0, -0.14)], trousers=[(-0.13, 0.13, 0, -0.12), (-0.13, -0.02, -0.1, -0.55), (0.02, 0.13, -0.1, -0.55)], sheet=[(-0.36, 0.36, 0, -0.55)])[kind]
    for k, (a, b, t, u) in enumerate(parts):
        for d in (-1, 1):
            quad(c, *[(x + px * s, y + py * s, z + d * (0.006 + 0.002 * k)) for px, py in ((a, u), (b, u), (b, t), (a, t))], (0, 0.3, d), colour)
    return c


def laundry(c, x0, x1, y, z, seed=0):
    rnd, x = random.Random(seed), x0 + 0.25
    c.tube([(x0, y, z), ((x0 + x1) / 2, y - 0.05, z), (x1, y, z)], 0.012, "#e8e2d2", 3)
    while x < x1 - 0.2:
        kind = rnd.choice(("shirt", "trousers", "shirt", "sheet"))
        garment(c, x, y - 0.03, z, rnd.choice(("#ffffff", "#5b8fd0", "#e8604a", "#f4c542", "#7fb9a5", "#e79ab8", "#3f5a8a")), kind, 0.85)
        x += 0.62 if kind == "sheet" else 0.42
    return c


def birdcage(r=0.16, bird="#f0b32c"):
    """A bamboo cage with a singing bird, hung by its hook at y = 0."""
    c, y = Clay(), -r * 2.75
    for k in range(9):
        a = k * TAU / 9
        c.tube([(q * math.cos(a), y + h, q * math.sin(a)) for q, h in ((r, 0.02), (r, r * 1.35), (r * 0.72, r * 2.0), (0.01, r * 2.4))], 0.010, "#c08a45", 3, cap=False)
    for h in (0.0, r * 1.35):
        c.lathe([(r * 1.06, y + h), (r * 1.06, y + h + 0.03), (r * 0.94, y + h + 0.03)], "#a06a30", 10)
    c.lathe([(r, y + 0.012), (0, y + 0.012)], "#d9b273", 10).tube([(0, y + r * 2.35, 0), (0, 0, 0)], 0.012, "#6b4a2a", 4)
    return c.ball((0, y + r * 0.8, 0), (r * 0.26, r * 0.28, r * 0.42), bird, 1).ball((0, y + r * 1.12, -r * 0.28), r * 0.2, bird, 1).ball((0, y + r * 1.1, -r * 0.5), (0.012, 0.012, 0.03), "#e2592c", 0)


def awning(c, w, y, depth, drop, colours):
    """Canvas on a frame: from the wall down and out, a scalloped edge hanging in front."""
    n, z = max(2, round(w / 0.3)), 0.0
    nn = np.array([0, depth, -drop]) / math.hypot(depth, drop)
    for i in range(n):
        x0, x1, tone = -w / 2 + w * i / n, -w / 2 + w * (i + 1) / n, colours[i % len(colours)]
        a, b, d, e = (x0, y, z), (x1, y, z), (x1, y - drop, z - depth), (x0, y - drop, z - depth)
        quad(c, a, b, d, e, nn, tone)
        low, m = y - drop - 0.12, (x0 + x1) / 2
        quad(c, e, d, (x1, low, z - depth), (x0, low, z - depth), (0, 0, -1), mix(tone, "#40302a", 0.12))
        c.add([[(x0, low, z - depth), (x1, low, z - depth), (m, low - 0.08, z - depth)]], np.tile((0.0, 0.0, -1.0), (1, 3, 1)), mix(tone, "#40302a", 0.12))
    for s, tone in ((-1, colours[0]), (1, colours[(n - 1) % len(colours)])):
        c.add([[(s * w / 2, y, z), (s * w / 2, y - drop, z - depth), (s * w / 2, y - drop, z)]], np.tile((float(s), 0.0, 0.0), (1, 3, 1)), mix(tone, "#40302a", 0.2))
    return c


def tin(c, w, y, depth, drop, colour="#8fa3a8", z=0.0):
    """A lean-to of corrugated iron, some sheets rusty."""
    n = round(w / 0.13)
    for i in range(n):
        x0, x1 = -w / 2 + w * i / n, -w / 2 + w * (i + 1) / n
        tone = mix(mix(colour, "#b5714a", 0.45 * (i // 5 % 3 == 1)), "#ffffff" if i % 2 else "#3a4448", 0.12)
        quad(c, (x0, y, z), (x1, y, z), (x1, y - drop, z - depth), (x0, y - drop, z - depth), (0.35 * (-1) ** i, 1, -drop / depth), tone)
    return quad(c, (-w / 2, y - drop, z - depth), (w / 2, y - drop, z - depth), (w / 2, y - drop - 0.05, z - depth), (-w / 2, y - drop - 0.05, z - depth), (0, 0, -1), mix(colour, "#30383a", 0.4))


def balcony(c, w, y, kind="iron", d=0.58, colour=None):
    """A slab with a balustrade before the wall z = 0. kind: iron, urns (glazed green) or wall."""
    box(c, (0, y - 0.12, -d / 2), (w, 0.12, d), WHITE, bottom=True)
    for s in (-1, 1):
        box(c, (s * (w / 2 - 0.2), y - 0.3, -d * 0.3), (0.12, 0.18, d * 0.55), WHITE)
    if kind == "wall":
        tone = colour or CREAM
        box(c, (0, y, -d + 0.04), (w, 0.42, 0.08), tone); box(c, (0, y + 0.42, -d + 0.04), (w + 0.04, 0.06, 0.13), WHITE)
        for s in (-1, 1):
            box(c, (s * (w / 2 - 0.04), y, -d / 2), (0.08, 0.42, d), tone)
        for k in range(3):
            box(c, ((k - 1) * w * 0.3, y + 0.1, -d - 0.002), (w * 0.2, 0.22, 0.02), mix(tone, "#7a5a3a", 0.35))
        return c
    tone, n = colour or ("#3a4a48" if kind == "iron" else "#4f9a7a"), round(w / (0.13 if kind == "iron" else 0.2))
    for k in range(n + 1):
        x = -w / 2 + 0.04 + (w - 0.08) * k / n
        if kind == "iron":
            c.tube([(x, y, -d + 0.04), (x, y + 0.48, -d + 0.04)], 0.013, tone, 3, cap=False)
        else:
            c.tube([(x, y, -d + 0.05), (x, y + 0.13, -d + 0.05), (x, y + 0.27, -d + 0.05), (x, y + 0.42, -d + 0.05)], [0.045, 0.072, 0.036, 0.05], tone, 6, cap=False)
    top = tone if kind == "iron" else WHITE
    box(c, (0, y + 0.46 if kind == "iron" else y + 0.42, -d + 0.05), (w, 0.04 if kind == "iron" else 0.07, 0.05 if kind == "iron" else 0.13), top)
    for s in (-1, 1):
        box(c, (s * (w / 2 - 0.03), y + 0.42, -d / 2), (0.05, 0.05, d), top)
        for z in (-0.15, -0.35):
            c.tube([(s * (w / 2 - 0.03), y, z), (s * (w / 2 - 0.03), y + 0.44, z)], 0.013 if kind == "iron" else 0.035, tone, 4, cap=False)
    return c


def gable(c, w, d, y, h, tile="#b5533a", over=0.35, wall=OCHRE):
    """A tiled roof over a house of depth d (z from 0): eaves to the street and to the back."""
    z, run = d / 2, d / 2 + over
    for s in (-1, 1):
        cols, rows = 2 * round(w / 0.3) + 1, 5
        ts = np.linspace(0, 1, rows + 1)
        lip = h * over / (d / 2)
        pts = np.array([[(-w / 2 - 0.06 + (w + 0.12) * i / cols, y + h - (h + lip) * t + 0.05, z + s * run * t) for t in ts] for i in range(cols + 1)])
        col = np.array([[rgb(mix(tile, "#e8a37c" if i % 2 else "#4f2a20", (0.16 if i % 2 else 0.10) + 0.07 * ((i * 5 + j * 3) % 4 == 0))) for j in range(rows)] for i in range(cols)])
        c.grid(pts, col, 0.15, normals=np.tile(np.array((0.0, z, s * h)) / math.hypot(z, h), (cols + 1, rows + 1, 1)))
        c.grid(np.stack([pts[:, -1], pts[:, -1] - (0, 0.09, 0)], 1), mix(tile, "#2a1610", 0.45), normals=np.tile((0.0, 0.0, float(s)), (cols + 1, 2, 1)))
        c.add([[(s * (w / 2 - 0.01), y, 0), (s * (w / 2 - 0.01), y, d), (s * (w / 2 - 0.01), y + h, z)]], np.tile((float(s), 0.0, 0.0), (1, 3, 1)), mix(wall, "#8a6a4a", 0.12))
        box(c, (s * w / 2, y + h - 0.02, z), (0.14, 0.22, 0.5), WHITE)
    return box(c, (0, y + h, z), (w + 0.1, 0.12, 0.2), mix(tile, "#3a1810", 0.35))


def tank(blue=False):
    """A water tank on the roof."""
    c, tone = Clay(), "#4f86c6" if blue else "#cdd6da"
    c.tube([(-0.5, 0.62, 0), (0.5, 0.62, 0)], 0.33, tone, 12)
    for x in (-0.5, -0.17, 0.17, 0.5):
        c.tube([(x - 0.02, 0.62, 0), (x + 0.02, 0.62, 0)], 0.35, mix(tone, "#50606a", 0.35), 12, cap=False)
    for x in (-0.36, 0.36):
        for z in (-0.24, 0.24):
            c.tube([(x, 0, z), (x, 0.45, z * 0.8)], 0.03, "#7a7f86", 4, cap=False)
    return c


def sign(c, w, y, z, board="#a8322a", ink="#f6d98a", h=0.3, seed=0):
    """A shop's board: blocks of paint that no one can read."""
    rnd, x = random.Random(seed), -w * 0.36
    box(c, (0, y, z), (w, h, 0.06), mix(board, "#20100c", 0.3)); box(c, (0, y + 0.03, z - 0.015), (w - 0.06, h - 0.06, 0.06), board)
    while x < w * 0.36 - 0.05:
        k = rnd.uniform(0.07, 0.17)
        box(c, (x + k / 2, y + h * 0.3, z - 0.03), (k, h * 0.4, 0.05), ink)
        x += k + 0.06
    return c


# what a shop shows before its open front, z from -0.2 to -1.1: each function adds it to a house of width w
def bowl(c, at, r, what="#e8c27a"):
    x, y, z = at
    c.lathe([(r * 0.5, 0), (r, r * 0.75), (r * 0.9, r * 0.75), (r * 0.8, r * 0.6), (0, r * 0.62)], ["#f4f1e8", "#3f6fb0", what, what], 8, at=at)
    return c.ball((x + r * 0.2, y + r * 0.66, z), (r * 0.4, r * 0.12, r * 0.3), "#6fae48", 0)


def steam(c, at):
    """Little clouds over a pot."""
    for k, (dx, dy, r) in enumerate(((0, 0, 0.11), (0.07, 0.17, 0.13), (-0.03, 0.36, 0.12), (0.08, 0.54, 0.09), (0.02, 0.70, 0.06))):
        c.ball((at[0] + dx, at[1] + dy, at[2]), (r, r * 0.85, r), mix("#ffffff", "#dfe8ea", 0.12 * k), 1, 0.1, k)
    return c


def stockpot(c, x, z):
    """The big pot of a phở kitchen on its stove, steaming."""
    box(c, (x, 0, z), (0.66, 0.36, 0.6), "#8a4a34"); box(c, (x, 0.08, z - 0.3), (0.26, 0.16, 0.03), "#ffb13a")
    c.lathe([(0.27, 0.36), (0.29, 0.42), (0.29, 0.82), (0.31, 0.84), (0.27, 0.84), (0.27, 0.78), (0, 0.78)], ["#aeb8be", "#cbd4d9", "#e4eaed", "#e4eaed", "#aeb8be", "#c98a3f"], 14, at=(x, 0, z))
    c.tube([(x + 0.1, 0.8, z), (x + 0.32, 1.14, z - 0.06)], 0.018, "#8a6242", 4)
    return steam(c, (x - 0.02, 0.95, z))


def pho_shop(c, w, seed=0):
    x = -w / 2 + 0.42
    stockpot(c, x, -1.08)
    box(c, (0.42, 0, -0.62), (1.5, 0.62, 0.5), "#c9d3d6"); box(c, (0.42, 0.62, -0.62), (1.56, 0.05, 0.56), "#e8eef0")  # the counter
    box(c, (0.14, 0.67, -0.5), (0.86, 0.42, 0.28), "#a9c9cf"); box(c, (0.14, 1.09, -0.5), (0.92, 0.05, 0.34), "#d9483b")
    for k in range(3):  # beef and chicken in the glass case
        c.ball((-0.14 + 0.28 * k, 0.86, -0.65), (0.11, 0.09, 0.03), ("#a8432f", "#e8c078", "#c25a3f")[k], 1)
    for k in range(4):
        bowl(c, (0.72 + 0.17 * (k % 3), 0.67, -0.78 + 0.18 * (k // 3)), 0.085, ("#e8c27a", "#d8623a", "#7cbf52", "#e8c27a")[k])
    bush(c, (1.0, 0.66, -0.46), 0.1, "#5fae3c", seed=1)
    return c.put(person("#f4f1e8", "#33406e", "bun", ("cap", "#ffffff"), arms="hold", band="#d9483b"), (x + 0.62, 0, -1.02), yaw=80)


def silk_lantern(colour="#e2382c", r=0.16, form=0):
    """A lantern of the old quarter, hung by its string at y = 0: round, garlic, spindle or drum."""
    shape = (((0.35, 0), (0.85, 0.5), (1, 1.0), (0.85, 1.5), (0.35, 2.0)), ((0.3, 0), (0.95, 0.45), (0.98, 0.85), (0.5, 1.5), (0.28, 2.1)), ((0.12, 0), (0.62, 0.75), (0.8, 1.3), (0.62, 1.85), (0.2, 2.6)), ((0.62, 0), (0.7, 0.1), (0.7, 1.9), (0.62, 2.0)))[form]
    top, gold = -0.16 - shape[-1][1] * r, "#f2b632"
    c = Clay().lathe([(q * r, top + y * r) for q, y in shape], [mix(colour, "#ffe08a", 0.22 * (k % 2)) for k in range(len(shape) - 1)], 8)
    c.lathe([(shape[-1][0] * r, -0.16), (shape[-1][0] * r * 0.9, -0.12), (0, -0.12)], gold, 6).lathe([(shape[0][0] * r, top - 0.03), (shape[0][0] * r, top)], gold, 6)
    return c.tube([(0, top, 0), (0, top - r * 1.3, 0)], [r * 0.08, r * 0.16], gold, 3, cap=False).tube([(0, -0.12, 0), (0, 0, 0)], 0.01, "#5a4632", 3, cap=False)


LIGHTS = ("#e2382c", "#f7a51e", "#e8558a", "#3f9ed0", "#6dbb45", "#8a5ab0", "#f0c93a")


def lantern_shop(c, w, seed=0):
    rnd = random.Random(seed)
    for j, z in enumerate((-0.98, -1.16)):
        c.tube([(-w / 2 + 0.1, 1.74 - 0.12 * j, z), (w / 2 - 0.1, 1.74 - 0.12 * j, z)], 0.018, "#6b4a2a", 4)
        n = round(w / 0.42)
        for k in range(n):
            x, one, y = -w / 2 + 0.24 + (w - 0.48) * k / (n - 1), silk_lantern(LIGHTS[(k * 3 + j * 2) % 7], rnd.uniform(0.13, 0.18), (k + j) % 4), 1.74 - 0.12 * j - rnd.uniform(0, 0.25)
            if abs(x - 0.62) >= 0.42:  # none before the seller's face
                c.put(one, (x, y, z))
    for k in range(5):  # some stand on a bench
        r = 0.17
        c.put(silk_lantern(LIGHTS[(k * 2 + 1) % 7], r, k % 2), (-0.86 + 0.42 * k, 0.32 + 0.16 + 2.1 * r + 0.04, -0.55))
    box(c, (0, 0, -0.55), (w - 0.5, 0.30, 0.42), WOOD)
    return c.put(person("#8a5ab0", "#2d2a35", "bob", arms="hold"), (0.62, 0, -0.98), yaw=20)


def dress(c, x, z, colour):
    """A long dress on a stand."""
    c.tube([(x, 0, z), (x, 0.5, z)], 0.02, "#6b4a2a", 4).lathe([(0.12, 0), (0.12, 0.02), (0, 0.03)], "#6b4a2a", 8, at=(x, 0, z))
    c.lathe([(0.22, 0.12), (0.17, 0.5), (0.115, 0.72), (0.15, 0.92), (0.13, 1.02), (0.05, 1.08), (0.045, 1.16), (0, 1.18)], [colour, colour, mix(colour, "#ffffff", 0.12), colour, colour, WHITE, WHITE], 10, at=(x, 0, z), squash=0.75)
    for s in (-1, 1):
        c.tube([(x + 0.13 * s, 0.98, z), (x + 0.2 * s, 0.74, z - 0.03), (x + 0.21 * s, 0.52, z - 0.06)], [0.05, 0.04, 0.045], colour, 6)
    return c


def silk_shop(c, w, seed=0):
    tones = ("#d9342b", "#f0a83a", "#f3d24a", "#6dbb6a", "#3fa0a8", "#4a6fc0", "#8a5ab0", "#e2659a", "#f4ecd8")
    dress(c, -w / 2 + 0.32, -0.92, "#e2558a"); dress(c, w / 2 - 0.32, -0.92, "#3fa0a8")
    box(c, (0, 0, -0.66), (w - 1.1, 0.42, 0.6), WOOD)
    n = int((w - 1.15) / 0.125)
    for k in range(n):  # bolts of silk side by side, more on top
        x = -(n - 1) * 0.0625 + 0.125 * k
        c.tube([(x, 0.49, -0.94), (x, 0.49, -0.38)], 0.066, tones[(k * 2 + seed) % 9], 7)
        if k % 2 and k < n - 1:
            c.tube([(x + 0.06, 0.60, -0.9), (x + 0.06, 0.60, -0.4)], 0.062, tones[(k * 2 + 5 + seed) % 9], 7)
    for k in range(5):  # and standing against the door
        c.tube([(-0.42 + 0.21 * k, 0.45, -0.2), (-0.42 + 0.21 * k, 1.25, -0.16)], 0.07, tones[(k * 4 + 1 + seed) % 9], 7)
    return c


def hats(c, at, n):
    """Conical hats, one in the other."""
    for k in range(n):
        c.lathe([(0.27, 0), (0.02, 0.194), (0, 0.194)], mix("#f0dfae", "#a9874a", 0.28 * (k % 2)), 12, at=(at[0], at[1] + 0.055 * k, at[2]))
    return c


def wicker(c, at, r=0.2, h=0.24, tone="#cf9f58", lid=False):
    """A round basket."""
    c.lathe([(r * 0.72, 0), (r * 0.95, h * 0.55), (r, h), (r * 1.06, h), (r * 1.06, h + 0.03), (r * 0.9, h + 0.03), (r * 0.8, h * 0.4), (0, h * 0.4)], [mix(tone, "#7a5526", 0.25), tone, "#a9793a", "#a9793a", "#a9793a", mix(tone, "#5a3a1a", 0.45), mix(tone, "#5a3a1a", 0.5)], 11, at=at)
    return c.lathe([(r * 1.1, h + 0.02), (r * 0.5, h + 0.10), (0, h + 0.13)], mix(tone, "#fff0c0", 0.25), 11, at=at) if lid else c


def basket_shop(c, w, seed=0):
    x = -w / 2 + 0.34
    for k in range(4):
        wicker(c, (x, 0.2 * k, -0.86), 0.25 - 0.012 * k, 0.24, ("#cf9f58", "#dcb36c", "#c08f4a")[k % 3])
    for k in range(3):
        wicker(c, (x + 0.60, 0.2 * k, -0.62), 0.24, 0.22, ("#dcb36c", "#b9853f", "#cf9f58")[k], k == 2)
    hats(c, (x + 1.15, 0, -0.95), 5); hats(c, (x + 1.62, 0, -0.62), 8); hats(c, (x + 1.68, 0, -1.08), 3)
    for k in range(4):  # trays leaning on the front, brooms
        c.slice((x + 0.35 + 0.5 * k, 0.86, -0.3), 0.24, 0.03, [(0.8, "#e3c17c"), (1, "#b9853f")], 12, pitch=-72)
    for k in range(3):
        q = w / 2 - 0.22 - 0.1 * k
        c.tube([(q, 0.42, -0.42), (q + 0.04, 1.25, -0.22)], 0.018, "#c49a5c", 4).tube([(q, 0.02, -0.52), (q, 0.44, -0.42)], [0.11, 0.035], "#d8b25a", 6)
    return c


def crate(c, at, kind, h, seed):
    """A box of fruit, tipped towards the street."""
    (x, y, z), w, d = at, 0.52, 0.46
    box(c, (x, y, z), (w, h, d), "#a9713f")
    s = Clay().put(heap(kind, w - 0.06, d - 0.06, 1, seed), (0, 0.03, 0)); box(s, (0, -0.03, 0), (w, 0.07, d), "#c08a52")
    return c.put(s, (x, y + h + 0.03, z), pitch=-14)


def kumquat(h=1.0, seed=0, colour="#3f7f4a", glaze="#3f6fb0"):
    """A kumquat tree for the New Year in a glazed pot: a green cone full of golden fruit."""
    c, r = Clay().lathe([(0.15, 0), (0.21, 0.08), (0.22, 0.2), (0.18, 0.27), (0.21, 0.30), (0.17, 0.30), (0, 0.28)], [glaze, "#f4f1e8", glaze, "#f4f1e8", glaze, "#5a4030"], 10), h * 0.34
    c.tube([(0, 0.28, 0), (0, 0.28 + h * 0.3, 0)], 0.03, "#7a5a3a", 5)
    for k, (q, y) in enumerate(((1.0, 0.36), (0.80, 0.60), (0.54, 0.82), (0.28, 1.0))):
        c.ball((0, 0.28 + h * y * 0.9, 0), (r * q, h * 0.17, r * q), mix(colour, "#8cc152", 0.12 * k), 2, 0.12, seed + k)
    for k in range(30):
        t, a = (k + 0.5) / 30, k * 2.4
        q = r * (1.05 - 0.80 * t)
        c.ball((q * math.cos(a), 0.28 + h * (0.27 + 0.72 * t), q * math.sin(a)), 0.036, "#ff9d1c" if k % 3 else "#ffbe3a", 0)
    return c


def fruit_shop(c, w, seed=0):
    kinds, n = ("orange", "dragonfruit", "mango", "lime", "tomato", "pineapple", "banana"), int((w - 0.3) / 0.56)
    for k in range(n):
        x = -(n - 1) * 0.28 + 0.56 * k
        crate(c, (x, 0, -0.95), kinds[(k + seed) % 7], 0.18, k); crate(c, (x, 0, -0.46), kinds[(k + 3 + seed) % 7], 0.46, k + 9)
    return c


def tree_shop(c, w, seed=0):
    """Trees for the New Year: kumquats and a branch of peach blossom."""
    for k, (x, z, h) in enumerate(((-0.42, -0.92, 1.05), (-0.36, -0.42, 1.3), (0.12, -0.75, 0.9))):
        c.put(kumquat(h, seed + k, glaze=("#3f6fb0", "#b5593a", "#3f8f7a")[k]), (x * w / 1.3, 0, z))
    x = w / 2 - 0.45
    c.lathe([(0.13, 0), (0.2, 0.2), (0.1, 0.44), (0.13, 0.5), (0, 0.48)], "#8a4a2c", 9, at=(x, 0, -0.7))
    rnd = random.Random(seed)
    for k in range(7):
        a = k * 2.4
        tip = np.array([x + 0.34 * math.cos(a) * rnd.uniform(0.6, 1), rnd.uniform(1.0, 1.45), -0.7 + 0.28 * math.sin(a)])
        c.tube([(x, 0.45, -0.7), tuple(tip)], [0.022, 0.008], "#6b4a3a", 4)
        for m in range(4):
            c.ball(tuple(tip + np.array([rnd.uniform(-0.12, 0.12), rnd.uniform(-0.25, 0.08), rnd.uniform(-0.1, 0.1)])), rnd.uniform(0.05, 0.085), rnd.choice(("#f58ab5", "#f9b3cf", "#e8609a")), 1)
    return c.put(person("#c2553f", "#33406e", hat="#f0dfae", arms="hold"), (0.62, 0, -1.0), yaw=-20)


def paper_shop(c, w, seed=0):
    """Red and gold paper for the festivals: fans, drums, star lanterns, streamers."""
    for k in range(int(w / 0.3)):
        x = -w / 2 + 0.24 + 0.3 * k
        tone = ("#e2382c", "#f2b632", "#e2382c", "#e8558a")[k % 4]
        for m in range(3):
            c.ball((x, 1.42 - 0.19 * m - 0.06 * (k % 2), -1.02), (0.085, 0.085, 0.03), tone, 1); c.ball((x, 1.42 - 0.19 * m - 0.06 * (k % 2), -1.05), (0.035, 0.035, 0.02), "#fff0b0", 0)
    for k, tone in enumerate(("#e2382c", "#3f9ed0", "#f2b632")):  # drums on the bench
        x = -0.66 + 0.5 * k
        c.lathe([(0.15, 0.36), (0.19, 0.48), (0.15, 0.60), (0, 0.60)], [tone, mix(tone, "#ffffff", 0.2), "#f6e8c8"], 10, at=(x, 0, -0.62))
    box(c, (0, 0, -0.62), (w - 0.5, 0.36, 0.44), WOOD)
    for k in range(5):  # pinwheels in a bucket, balls of many colours in a net
        a = -0.5 + 0.25 * k
        q = (w / 2 - 0.42 + 0.34 * math.sin(a), 1.02 - 0.12 * abs(a), -0.95)
        c.tube([(w / 2 - 0.42, 0.2, -0.95), q], 0.012, "#c49a5c", 3)
        for m in range(4):
            c.ball((q[0] + 0.07 * math.cos(m * 1.57 + a), q[1] + 0.07 * math.sin(m * 1.57 + a), q[2] - 0.02), (0.055, 0.055, 0.015), LIGHTS[(m + k) % 7], 0)
    c.lathe([(0.12, 0), (0.15, 0.26), (0.12, 0.26), (0, 0.22)], "#3f8f7a", 8, at=(w / 2 - 0.42, 0, -0.95))
    for k in range(9):
        c.ball((-w / 2 + 0.36 + 0.17 * (k % 3), 0.1 + 0.15 * (k // 3), -0.98 + 0.07 * (k % 2)), 0.1, LIGHTS[(k * 3) % 7], 1)
    return c


def cafe(c, w, seed=0):
    """A coffee house: a bench by the door, plants, little tables."""
    for s in (-1, 1):
        c.put(pot("tall", 0.17, "#e8dcc0", seed + s), (s * (w / 2 - 0.24), 0, -0.42)).put(pot("blades", 0.13, "#3f6f9a", seed + 2 + s), (s * (w / 2 - 0.26), 0, -0.86))
    box(c, (0, 0.24, -0.42), (w - 1.1, 0.06, 0.34), WOOD); box(c, (0, 0.38, -0.23), (w - 1.1, 0.26, 0.05), WOOD)
    for s in (-1, 1):
        box(c, (s * (w / 2 - 0.68), 0, -0.42), (0.06, 0.24, 0.3), "#5a3a24")
    for x, tone, look in ((-0.36, "#4f8fc0", "short"), (0.3, "#f0a0b8", "tail")):
        c.put(person(tone, "#3a4a6a", look, legs="sit", arms="mouth"), (x, 0.0, -0.46))
    c.lathe([(0.03, 0), (0.03, 0.36), (0.24, 0.37), (0.24, 0.40), (0, 0.40)], ["#4a4a4a", WOOD, WOOD, "#a9713f"], 10, at=(0, 0, -0.96))
    for x in (-0.08, 0.09):
        c.lathe([(0.035, 0.40), (0.045, 0.49), (0, 0.48)], ["#f4f1e8", "#5a3620"], 7, at=(x, 0, -0.96))
    return c


def tube_house(w=2.8, d=4.2, floors=2, wall=OCHRE, leaf=GREEN, rail="iron", roof="terrace", shade=("#d9483b", WHITE), board="#a8322a", shop=None, extras=(), seed=0, ground=2.0, storey=1.95):
    """A house of the old quarter: narrow and deep, its front in the plane z = 0. roof: terrace, tiles or tin. shade: an awning's stripes, "tin" or None.
    shop: a function that adds the goods before and in the open front. extras: laundry, birds, bloom, plants, aircon, pediment."""
    c, rnd, h = Clay(), random.Random(seed), ground + storey * (floors - 1)
    box(c, (0, 0, d / 2), (w - 0.02, h, d), wall)
    side = mix(wall, "#8a6a4a", 0.10)
    for s in (-1, 1):  # corner pilasters, darker damp at the foot of the side walls
        box(c, (s * (w / 2 - 0.08), 0, 0), (0.16, h, 0.10), mix(wall, "#ffffff", 0.25)); box(c, (s * w / 2, 0, d / 2), (0.02, 0.5, d - 0.1), mix(side, "#7a7a6a", 0.35))
    # the open shop
    box(c, (0, 0, 0.0), (w - 0.36, ground - 0.22, 0.04), "#43332a"); box(c, (0, -0.02, -0.1), (w - 0.2, 0.10, 0.3), "#a59a88")
    for s in (-1, 1):
        for k in range(2):  # folding doors
            box(c, (s * (w / 2 - 0.26 - 0.10 * k), 0.08, -0.05 - 0.03 * k), (0.05, ground - 0.34, 0.22), mix(leaf, "#173a30", 0.15 * k), yaw=s * 14)
    for k in range(3):  # shelves deep inside
        box(c, (0, 0.38 + 0.4 * k, -0.02), (w - 0.9, 0.04, 0.05), "#8a6242")
        for i in range(int((w - 1.1) / 0.21)):
            box(c, (-(w - 1.2) / 2 + 0.21 * i, 0.42 + 0.4 * k, -0.02), (0.14, rnd.uniform(0.12, 0.24), 0.06), rnd.choice(("#d9a24a", "#c2553f", "#7fa8a0", "#e8dcc0", "#8a5a78")))
    if shade == "tin":
        tin(c, w - 0.1, ground - 0.06, 0.95, 0.32)
    elif shade:
        awning(c, w - 0.1, ground - 0.06, 0.9, 0.34, shade)
    # the floors above
    for f in range(1, floors):
        y, wide = ground + storey * (f - 1), w >= 2.7
        box(c, (0, y - 0.06, 0), (w + 0.04, 0.12, 0.16), WHITE)
        with_rail = rail if f == 1 else None
        if with_rail:
            balcony(c, w - 0.14, y + 0.06, with_rail)
            if board:
                sign(c, w * 0.62, y - 0.14, -0.62, board, seed=seed)
        for i, x in enumerate((-w * 0.23, w * 0.23) if wide else (0,)):
            tall = 1.42 if f == 1 else 1.05
            window(c, x, y + (0.12 if f == 1 else 0.42), 0.72 if wide else 0.92, tall, 0, leaf, rnd.choice((0, 0, 68, 110)) if f == 1 else rnd.choice((0, 0, 0, 80)))
            if f > 1:
                box(c, (x, y + 0.3, -0.06), (0.95, 0.06, 0.18), WHITE)
                if (i + seed) % 2:
                    for k in range(3):
                        bush(c, (x - 0.26 + 0.26 * k, y + 0.34, -0.12), 0.09, bloom=("#e23a8a", "#f4b92c", "#ffffff")[(k + seed) % 3], seed=k)
    y = ground + 0.06
    if floors == 1 and board:
        sign(c, w * 0.5, ground - 0.02, -0.04, board, seed=seed)
    if floors > 1:
        if "laundry" in extras:
            laundry(c, -w / 2 + 0.12, w / 2 - 0.12, y + 1.32, -0.5, seed)
        if "birds" in extras:
            for k in range(2):
                c.put(birdcage(bird=("#f0b32c", "#4f9ad0")[k]), (w * (0.30 - 0.56 * k), y + 1.58, -0.36))
        if "bloom" in extras:
            cascade(c, -w / 2 + 0.05, y + 0.46, -0.58, w * 0.62, 0.55, seed=seed)
        if "plants" in extras:
            for k in range(int(w / 0.48)):
                c.put(pot(("bush", "blades", "tall")[(k + seed) % 3], 0.11, ("#b5593a", "#3f6f9a", "#e8dcc0")[(k * 2 + seed) % 3], seed + k, ("#e8402c", None, None)[k % 3]), (-w / 2 + 0.32 + 0.48 * k, y, -0.42))
        if "aircon" in extras:
            box(c, (w * 0.0, y + 1.62 if w >= 2.7 else y + 1.66, -0.12), (0.5, 0.3, 0.22), "#e6e8e6"); c.ball((-0.08, y + 1.77, -0.235), (0.11, 0.11, 0.01), "#8d979c", 1)
    # what is on top
    if roof == "tiles":
        box(c, (0, h - 0.16, 0.02), (w + 0.08, 0.12, 0.22), WHITE); gable(c, w, d, h, 0.95, wall=wall)
    else:
        box(c, (0, h - 0.04, 0.02), (w + 0.10, 0.12, 0.26), WHITE); box(c, (0, h + 0.08, 0.02), (w + 0.18, 0.08, 0.34), mix(WHITE, "#b09a78", 0.25))
        for x, z, a, b in ((0, 0.06, w, 0.12), (-w / 2 + 0.05, d / 2, 0.1, d), (w / 2 - 0.05, d / 2, 0.1, d), (0, d - 0.05, w, 0.1)):
            box(c, (x, h, z), (a, 0.5, b), mix(wall, "#ffffff", 0.12)); box(c, (x, h + 0.5, z), (a + 0.05, 0.06, b + 0.06), WHITE)
        flat(c, -w / 2, w / 2, 0, d, h + 0.02, "#b9a58c")
        if roof == "tin":
            box(c, (0, h, d * 0.62), (w - 0.3, 1.2, d * 0.6), mix(wall, "#ffffff", 0.2)); tin(c, w, h + 1.65, d * 0.72, 0.4, "#6f98a8", d + 0.05)
        else:
            c.put(tank(seed % 2 == 0), (-w * 0.12, h + 0.02, d * 0.62), yaw=8)
            for k in range(3):
                c.put(pot(("tall", "bush", "blades")[k], 0.17, "#b5593a", seed + k), (-w / 2 + 0.45 + 0.6 * k, h + 0.02, 0.45))
            laundry(c, -w / 2 + 0.2, w / 2 - 0.2, h + 1.25, d * 0.33, seed + 3)
            for s in (-1, 1):
                c.tube([(s * (w / 2 - 0.2), h, d * 0.33), (s * (w / 2 - 0.2), h + 1.3, d * 0.33)], 0.022, "#8a8f95", 4)
    if "pediment" in extras:
        c.add([[(-w * 0.36, h + 0.5, -0.02), (w * 0.36, h + 0.5, -0.02), (0, h + 1.02, -0.02)]], np.tile((0.0, 0.0, -1.0), (1, 3, 1)), mix(wall, "#ffffff", 0.2)); c.ball((0, h + 0.68, -0.03), (0.13, 0.13, 0.04), WHITE, 2)
        for s in (-1, 1):
            c.tube([(s * w * 0.38, h + 0.5, 0.0), (0, h + 1.06, 0.0)], 0.05, WHITE, 5)
    return shop(c, w, seed) or c if shop else c


def row(*houses):
    """Houses wall to wall from x = 0 on, each what tube_house() is told."""
    c, x = Clay(), 0.0
    for h in houses:
        c.put(tube_house(**h), (x + h["w"] / 2, 0, 0))
        x += h["w"]
    return c


# ---- trees
def tree_pit(c, r=0.72):
    """The kerb round a street tree, earth inside."""
    for a, b, w, d in ((0, -r, 2 * r + 0.16, 0.16), (0, r, 2 * r + 0.16, 0.16), (-r, 0, 0.16, 2 * r - 0.16), (r, 0, 0.16, 2 * r - 0.16)):
        box(c, (a, -0.05, b), (w, 0.21, d), KERB)
    return flat(c, 0.06 - r, r - 0.06, 0.06 - r, r - 0.06, 0.07, "#8a6b4a")


def banyan(h=3.9, reach=2.4, seed=0, lean=1.25, clumps=10, tone="#48873a"):
    """An old street tree: several trunks grown together, limbs that carry clumps of leaves with sky between them, roots hanging from them.
    lean: how far the crown stands towards -z."""
    c, rnd = tree_pit(Clay()), random.Random(seed)
    for k in range(7):  # trunks and the roots they stand on
        a, q = k * TAU / 7, 0.17
        foot = (0.50 * math.cos(a + 0.2), 0.05, 0.50 * math.sin(a + 0.2))
        c.tube([foot, (0.26 * math.cos(a), 0.36, 0.26 * math.sin(a)), (q * math.cos(a), h * 0.32, q * math.sin(a)), (q * 1.3 * math.cos(a + 0.5), h * 0.62, q * 1.3 * math.sin(a + 0.5) - lean * 0.3)], [0.05, 0.12, 0.13, 0.10], ("#8a7460", "#7d6854", "#96806a")[k % 3], 6, cap=False)
    for i in range(clumps):
        a, outer = i * 2.4 + rnd.uniform(-0.2, 0.2), i < clumps * 0.7
        q = reach * (rnd.uniform(0.70, 0.90) if outer else rnd.uniform(0.15, 0.4))
        tip = np.array([q * math.cos(a), h * (rnd.uniform(0.82, 0.94) if outer else rnd.uniform(1.0, 1.1)), q * math.sin(a) - lean])
        mid = np.array([tip[0] * 0.45, h * 0.79, tip[2] * 0.45 - lean * 0.2])
        c.tube([(0, h * 0.56, -lean * 0.25), mid, tip], [0.12, 0.085, 0.04], "#7d6854", 6, cap=False)
        for k in range(5):  # a clump: flat and ragged, lighter on top
            r, b, off = reach * rnd.uniform(0.13, 0.20), k * 2.4 + i, reach * 0.19 * (k > 0)
            at = tip + (off * math.cos(b), rnd.uniform(-0.05, 0.12) + 0.12 * (k == 0), off * math.sin(b))
            leaf = mix(tone, "#a9cf5a", rnd.uniform(0, 0.35) + 0.22 * (k == 0))
            c.ball(tuple(at), (r, r * 0.55, r), leaf, 2, 0.2, seed * 31 + i * 5 + k, spots=(mix(leaf, "#c2dd76", 0.35), 0.25))
            blades(c, (at[0], at[1] + r * 0.12, at[2]), 8, r * 1.75, r * 0.62, mix(leaf, "#b9d466", 0.15), seed + i * 7 + k, (0, 40))
        for k in range(2):  # hanging roots
            p = mid + (tip - mid) * rnd.uniform(0.0, 0.5) + (rnd.uniform(-0.12, 0.12), -0.05, rnd.uniform(-0.12, 0.12))
            long = rnd.uniform(0.7, 1.2) if p[2] > -1.1 else 0.3  # not down to those who drive past
            c.tube([tuple(p), (p[0] + 0.03, p[1] - long / 2, p[2]), (p[0], p[1] - long, p[2] + 0.02)], [0.018, 0.014, 0.004], "#a08c70", 3, cap=False)
    return c


def almond_tree(h=4.0, reach=1.5, seed=0):
    """A bàng, the street tree with its branches in tiers and big leaves at their ends, a few of them already red."""
    c, rnd = tree_pit(Clay(), 0.42), random.Random(seed)
    c.tube([(0, 0, 0), (0.05, h * 0.4, 0.02), (0, h * 0.98, 0)], [0.17, 0.12, 0.05], "#8a7058", 7)
    for t, (y, r, n) in enumerate(((0.71, 1.0, 7), (0.86, 0.76, 6), (1.0, 0.42, 4))):
        for i in range(n):
            a = i * TAU / n + t * 0.5 + rnd.uniform(-0.15, 0.15)
            q = reach * r * rnd.uniform(0.78, 1.0)
            c.tube([(0, h * y - 0.14, 0), (q * math.cos(a), h * y + 0.05, q * math.sin(a))], [0.055, 0.02], "#8a7058", 4, cap=False)
            for k, s in enumerate((0.55, 0.95)):
                at, m = (s * q * math.cos(a), h * y + 0.06, s * q * math.sin(a)), reach * rnd.uniform(0.17, 0.22)
                tone = mix("#4f9640", "#a9cf5a", rnd.uniform(0.05, 0.4))
                c.ball(at, (m, m * 0.36, m), tone, 2, 0.2, seed * 17 + t * 50 + i * 3 + k, spots=("#b9d466", 0.18))
                blades(c, (at[0], at[1] + 0.02, at[2]), 9, m * 1.9, m * 0.75, mix(tone, "#c9dd6a", 0.15), seed + i * 5 + k, (2, 30))
            if rnd.random() < 0.6:
                blades(c, (at[0], at[1] + 0.05, at[2]), 3, m * 1.7, m * 0.8, "#cf5a30", seed + i, (5, 35))
    return c


# ---- what drives in the street; all look to -z
def tyre(c, x, z, r=0.22, fat=0.045, colour="#2a2a2e", hub="#b9bcc4", n=5):
    """A wheel in the plane x."""
    c.tube([(x, r + (r - fat) * math.cos(a), z + (r - fat) * math.sin(a)) for a in np.linspace(0, TAU, 13)], fat, colour, n, cap=False)
    if fat < 0.03:
        for k in range(3):
            a = math.pi * k / 3 + 0.3
            c.tube([(x, r + (r - fat) * math.cos(a), z + (r - fat) * math.sin(a)), (x, r - (r - fat) * math.cos(a), z - (r - fat) * math.sin(a))], 0.007, hub, 3, cap=False)
    return c.ball((x, r, z), (fat * 1.1, r * 0.42, r * 0.42) if fat > 0.03 else (0.03, 0.04, 0.04), hub, 1)


def scooter(colour):
    """A motorbike without its rider: 1.5 m long, the saddle at y = 0.62."""
    c, dark = Clay(), mix(colour, "#101018", 0.35)
    tyre(c, 0, -0.54); tyre(c, 0, 0.50)
    c.ball((0, 0.42, -0.55), (0.07, 0.06, 0.20), colour, 2, pitch=14).tube([(0, 0.24, -0.54), (0, 0.56, -0.44), (0, 0.84, -0.34)], [0.03, 0.045, 0.03], "#8f939c", 5, cap=False)
    box(c, (0, 0.24, -0.08), (0.24, 0.07, 0.44), dark); box(c, (0, 0.30, -0.30), (0.34, 0.42, 0.06), colour, pitch=-14)
    c.ball((0, 0.46, 0.34), (0.14, 0.15, 0.36), colour, 2, box=0.7).ball((0, 0.60, 0.22), (0.13, 0.05, 0.36), "#2a2a2e", 2, box=0.6)
    c.ball((0, 0.80, -0.38), (0.11, 0.09, 0.09), colour, 2).ball((0, 0.80, -0.46), (0.06, 0.05, 0.03), "#fff3c4", 1).ball((0, 0.50, 0.70), (0.07, 0.03, 0.03), "#ff5a3c", 0)
    c.tube([(-0.27, 0.87, -0.24), (0, 0.85, -0.35), (0.27, 0.87, -0.24)], 0.02, "#2a2a2e", 4)
    for s in (-1, 1):
        c.tube([(0.2 * s, 0.87, -0.28), (0.25 * s, 1.0, -0.3)], 0.01, "#2a2a2e", 3, cap=False).ball((0.25 * s, 1.02, -0.3), (0.05, 0.035, 0.012), "#b9c6cf", 0)
    return c.tube([(0.13, 0.22, 0.2), (0.15, 0.24, 0.72)], [0.03, 0.045], "#9aa0a8", 5)


def rider(c, z=0.12, y=0.22, **looks):
    return c.put(person(legs="ride", **{"arms": "bars", **looks}), (0, y, z))


def bicycle(colour="#3f6f5a"):
    """The saddle is at y = 0.66."""
    c = Clay()
    tyre(c, 0, -0.50, 0.27, 0.018, "#2a2a2e", "#a9adb4", 4); tyre(c, 0, 0.44, 0.27, 0.018, "#2a2a2e", "#a9adb4", 4)
    head, seat, foot, back, front = (0, 0.70, -0.36), (0, 0.62, 0.16), (0, 0.25, 0.04), (0, 0.27, 0.44), (0, 0.27, -0.50)
    for a, b in ((head, seat), (head, foot), (seat, foot), (seat, back), (foot, back), (head, front)):
        c.tube([a, b], 0.018, colour, 4, cap=False)
    c.ball((0, 0.66, 0.18), (0.08, 0.03, 0.13), "#3a2c26", 1).tube([(-0.22, 0.84, -0.22), (0, 0.80, -0.36), (0.22, 0.84, -0.22)], 0.014, "#8f939c", 4).tube([(0, 0.80, -0.36), head], 0.016, "#8f939c", 4, cap=False)
    return box(c, (0, 0.56, 0.48), (0.2, 0.025, 0.36), "#6b6f76")


def bunch(c, at, r, colours, n=12, seed=0):
    """A round bunch of flowers with some green showing."""
    rnd = random.Random(seed)
    c.ball((at[0], at[1] + r * 0.15, at[2]), (r * 0.9, r * 0.6, r * 0.9), "#5f9f45", 1, 0.15, seed)
    for k in range(n):
        t, a = math.sqrt((k + 0.5) / n), k * 2.4
        c.ball((at[0] + r * t * math.cos(a), at[1] + r * (0.85 - 0.5 * t * t), at[2] + r * t * math.sin(a)), r * rnd.uniform(0.22, 0.32), mix(colours[k % len(colours)], "#ffffff", rnd.random() * 0.2), 1)
    return c


def cyclo(hood="#2f7fb0", seat="#c8302a", guests=(dict(shirt="#f4a04a", trousers="#e8dcc0", hat="#f6ecd0", hair="bob", arms="hold"),), driver=True):
    """The three-wheeler of the old quarter: guests in front in the wide seat under a folded-back hood, the driver high behind them."""
    c = Clay()
    for s in (-1, 1):
        tyre(c, 0.50 * s, -0.42, 0.29, 0.022, "#2a2a2e", "#c9cdd2", 4)
        c.ball((0.50 * s, 0.60, -0.42), (0.05, 0.02, 0.24), "#d8dde0", 1)  # mudguards
        box(c, (0.40 * s, 0.34, -0.40), (0.05, 0.34, 0.66), seat); c.tube([(0.41 * s, 0.70, -0.74), (0.41 * s, 0.70, -0.06)], 0.03, "#d8dde0", 5)
    tyre(c, 0, 0.86, 0.29, 0.022, "#2a2a2e", "#c9cdd2", 4)
    box(c, (0, 0.24, -0.42), (0.80, 0.10, 0.74), "#d8dde0", bottom=True); box(c, (0, 0.34, -0.36), (0.76, 0.12, 0.56), mix(seat, "#ffffff", 0.12)); box(c, (0, 0.36, -0.07), (0.78, 0.62, 0.09), seat, pitch=8)
    box(c, (0, 0.14, -0.90), (0.56, 0.04, 0.30), "#8d5a30"); c.tube([(-0.32, 0.26, -0.78), (-0.26, 0.16, -1.02), (0.26, 0.16, -1.02), (0.32, 0.26, -0.78)], 0.018, "#d8dde0", 4)
    for k in range(2, 6):  # the hood, folded back like a fan
        t = [math.radians(20 + 17 * (k + e)) for e in (0, 1)]
        p, m = [(x, 0.86 + 0.42 * math.sin(a), 0.10 - 0.378 * math.cos(a)) for x, a in ((-0.44, t[0]), (0.44, t[0]), (0.44, t[1]), (-0.44, t[1]))], (t[0] + t[1]) / 2
        quad(c, *p, (0, math.sin(m), -math.cos(m)), mix(hood, "#ffffff", 0.14 * (k % 2)))
    for s in (-1, 1):
        c.add([[(0.44 * s, 0.86, 0.10), (0.44 * s, 0.86 + 0.42 * math.sin(a), 0.10 - 0.378 * math.cos(a)), (0.44 * s, 0.86 + 0.42 * math.sin(b), 0.10 - 0.378 * math.cos(b))] for a, b in zip(np.radians([54, 71, 88, 105]), np.radians([71, 88, 105, 122]))],
              np.tile((float(s), 0.0, 0.0), (4, 3, 1)), mix(hood, "#20303a", 0.15))
        c.tube([(0.44 * s, 0.70, 0.0), (0.44 * s, 0.86, 0.10), (0.44 * s, 1.20, -0.12)], 0.014, "#d8dde0", 4, cap=False)
    c.tube([(0, 0.32, 0.0), (0, 0.42, 0.5), (0, 0.29, 0.86)], 0.028, "#8f1f1c", 5, cap=False).tube([(0, 0.4, 0.48), (0, 0.80, 0.56)], 0.022, "#8f1f1c", 5, cap=False).ball((0, 0.84, 0.56), (0.09, 0.04, 0.13), "#3a2c26", 1)
    c.tube([(-0.26, 1.02, 0.16), (0, 0.98, 0.10), (0.26, 1.02, 0.16)], 0.016, "#d8dde0", 4)
    for k, look in enumerate(guests):
        c.put(person(legs="sit", **look), ((k - (len(guests) - 1) / 2) * 0.36, 0.20, -0.38), scale=0.92 if len(guests) > 1 else 1)
    if driver:
        rider(c, 0.52, 0.42, shirt="#6f8f5a", trousers="#3a4a3a", hat=("cap", "#7a8a4a"))
    return c


def moped_tree():
    """A kumquat tree on its way home for the New Year."""
    c = rider(scooter("#2f6fb0"), shirt="#f4f1e8", trousers="#33406e", hat=("helmet", "#f0a83a"))
    box(c, (0, 0.60, 0.62), (0.44, 0.04, 0.44), "#8f939c")
    c.put(kumquat(1.15, 3), (0, 0.63, 0.66))
    return c.tube([(-0.13, 0.75, 0.42), (-0.1, 1.0, 0.24), (0.1, 1.0, 0.24), (0.13, 0.75, 0.42)], 0.012, "#e8dcc0", 3)


def moped_family():
    """Father, mother and a child between them, another standing in front."""
    c = rider(scooter("#c8302a"), 0.02, shirt="#4f8fc0", trousers="#3a3f4a", hat=("helmet", "#e8e4da"))
    c.put(person("#f2c53a", "#c2553f", "tail", ("helmet", "#e8558a"), legs="ride", arms="hold"), (0, 0.26, 0.29), scale=0.66)
    c.put(person("#e88aa8", "#5a4a7a", "tail", ("helmet", "#6dbb45"), legs="ride", arms="hold"), (0, 0.22, 0.56))
    return c.put(person("#6dbb45", "#33406e", "short", ("helmet", "#f0a83a"), arms="hold"), (0, 0.30, -0.18), scale=0.58)


def moped_blossom():
    """A tall branch of peach blossom behind the rider."""
    c, rnd = rider(scooter("#3f8f7a"), shirt="#c2553f", trousers="#2f3a52", hat=("helmet", "#3f6fb0")), random.Random(4)
    c.lathe([(0.10, 0.62), (0.14, 0.70), (0.14, 0.86), (0, 0.86)], "#8a5a33", 8, at=(0, 0, 0.62))
    c.tube([(0, 0.8, 0.62), (0.03, 1.2, 0.7), (-0.02, 1.6, 0.76)], [0.035, 0.028, 0.015], "#6b4a3a", 5)
    for k in range(9):
        a, y = k * 2.4, 1.0 + 0.085 * k
        q = 0.44 - 0.022 * k
        tip = np.array([q * math.cos(a) * 0.95, y + 0.2, 0.74 + q * math.sin(a)])
        c.tube([(0, y - 0.1, 0.68), tuple(tip)], [0.016, 0.006], "#6b4a3a", 3, cap=False)
        for m in range(4):
            c.ball(tuple(tip + np.array([rnd.uniform(-0.11, 0.11), rnd.uniform(-0.12, 0.1), rnd.uniform(-0.11, 0.11)])), rnd.uniform(0.055, 0.095), rnd.choice(("#f58ab5", "#f9b3cf", "#e8609a", "#fde3ee")), 1)
    return c


def moped_baskets():
    """Baskets and trays piled higher than the rider."""
    c = rider(scooter("#e0a030"), 0.0, shirt="#7a5a9a", trousers="#2d2a35", hat="#f0dfae")
    box(c, (0, 0.60, 0.56), (0.96, 0.04, 0.5), "#8d6238")
    for s in (-1, 1):
        for k in range(2):
            wicker(c, (0.30 * s, 0.64 + 0.27 * k, 0.56), 0.25, 0.27, ("#cf9f58", "#dcb36c")[(k + (s > 0)) % 2])
    for k in range(3):
        wicker(c, (0.02 * k, 1.17 + 0.2 * k, 0.56), 0.25 - 0.02 * k, 0.22, ("#e3c17c", "#c08f4a", "#dcb36c")[k], k == 2)
    for s in (-1, 1):
        c.put(Clay().slice((0, 0, 0), 0.26, 0.03, [(0.8, "#e3c17c"), (1, "#b9853f")], 11), (0.56 * s, 0.62, 0.56), roll=-90 * s)
    return c


def flower_bike(riding=True):
    """A bicycle laden with flowers on both sides and on top."""
    c = bicycle()
    for s in (-1, 1):
        wicker(c, (0.27 * s, 0.30, 0.52), 0.2, 0.3)
        bunch(c, (0.28 * s, 0.62, 0.52), 0.25, (("#f06a9a", "#f9b3cf"), ("#f7c83a", "#ffffff"))[s > 0], 13, 2 + s)
    bunch(c, (0, 0.80, 0.42), 0.21, ("#d9342b", "#e8604a"), 11, 5); bunch(c, (0, 0.80, 0.70), 0.21, ("#8a5ab0", "#c9a0e0"), 11, 6)
    wicker(c, (0, 0.64, -0.60), 0.15, 0.16); bunch(c, (0, 0.82, -0.60), 0.17, ("#ffffff", "#f7e08a"), 10, 7)
    return rider(c, 0.10, 0.26, shirt="#e8b0c0", trousers="#2d2a35", hat="#f0dfae") if riding else c


def balloon_bike():
    """A seller with a cloud of balloons."""
    c = rider(bicycle("#a8322a"), 0.10, 0.26, shirt="#4f9a7a", trousers="#5a4a3a", hat=("cap", "#d9342b"))
    c.tube([(0, 0.58, 0.55), (0, 1.45, 0.62)], 0.018, "#c49a5c", 4)
    for k in range(13):
        t, a = math.sqrt((k + 0.5) / 13), k * 2.4
        x, y, z, tone = 0.40 * t * math.cos(a), 1.86 - 0.34 * t * t, 0.62 + 0.42 * t * math.sin(a), LIGHTS[(k * 3) % 7]
        c.tube([(0, 1.35, 0.62), (x, y - 0.12, z)], 0.005, "#e8e4da", 3, cap=False).ball((x, y, z), (0.125, 0.15, 0.125), tone, 2, gloss=0.6)
    return c


# ---- animals
def dog(colour="#c98a4a"):
    c, dark, w = Clay(), mix(colour, "#3a2418", 0.45), 0.06
    for s in (-1, 1):
        for z, k in ((-0.15, s), (0.16, -s)):
            c.tube([(0.065 * s, 0.24, z), (0.07 * s, 0.03, z - w * k)], [0.045, 0.03], colour, 5).ball((0.07 * s, 0.02, z - w * k - 0.015), (0.032, 0.02, 0.045), "#f0e0c8", 0)
    c.ball((0, 0.29, 0.02), (0.105, 0.11, 0.25), colour, 2).ball((0, 0.27, -0.12), (0.09, 0.10, 0.10), "#f0e0c8", 1)
    c.ball((0, 0.45, -0.27), (0.10, 0.095, 0.10), colour, 2).ball((0, 0.42, -0.37), (0.05, 0.045, 0.07), "#f0e0c8", 1).ball((0, 0.44, -0.435), 0.02, "#2a2020", 0)
    for s in (-1, 1):
        c.ball((0.075 * s, 0.52, -0.24), (0.032, 0.055, 0.03), dark, 1, roll=-22 * s).ball((0.045 * s, 0.475, -0.355), 0.014, "#1d1a1a", 0)
    return c.tube([(0, 0.36, 0.24), (0.02, 0.48, 0.32), (0.01, 0.56, 0.27)], [0.032, 0.028, 0.02], colour, 5)


def cat(colour="#e8963a", asleep=False):
    c, pale = Clay(), mix(colour, "#ffffff", 0.6)
    if asleep:
        c.ball((0, 0.08, 0), (0.17, 0.085, 0.13), colour, 2).ball((-0.12, 0.09, -0.07), (0.075, 0.065, 0.07), colour, 2)
        c.tube([(0.14, 0.05, 0.04), (0.12, 0.05, -0.10), (0.0, 0.045, -0.14)], [0.035, 0.032, 0.02], mix(colour, "#5a3010", 0.3), 5)
        ear = (-0.12, 0.155, -0.07)
    else:
        c.ball((0, 0.13, 0.03), (0.085, 0.13, 0.11), colour, 2).ball((0, 0.12, -0.04), (0.055, 0.09, 0.05), pale, 1).ball((0, 0.30, -0.03), (0.08, 0.072, 0.075), colour, 2).ball((0, 0.28, -0.095), (0.035, 0.025, 0.02), pale, 0)
        c.tube([(0.05, 0.03, 0.12), (0.16, 0.03, 0.08), (0.17, 0.05, -0.03)], [0.03, 0.028, 0.018], mix(colour, "#5a3010", 0.3), 5)
        for s in (-1, 1):
            c.ball((0.03 * s, 0.02, -0.07), (0.026, 0.02, 0.04), pale, 0).ball((0.032 * s, 0.315, -0.098), 0.012, "#1d1a1a", 0)
        ear = (0, 0.37, -0.03)
    for s in (-1, 1):
        c.lathe([(0.028, 0), (0, 0.055)], colour, 4, at=(ear[0] + 0.045 * s, ear[1] - 0.01, ear[2]))
    return c


# ---- who walks; all go to -z
def porter(goods=("orange", "cabbage"), **looks):
    """A woman with a shoulder pole and two baskets."""
    c = person(legs="walk", arms="pole", left="down", **{"shirt": "#7a5a9a", "trousers": "#2d2a35", "hat": "#f0dfae", "hair": "bun", **looks})
    c.tube([(0.16, 0.80, -0.92), (0.16, 0.895, -0.45), (0.16, 0.915, 0), (0.16, 0.895, 0.45), (0.16, 0.80, 0.92)], [0.016, 0.022, 0.026, 0.022, 0.016], "#c49a5c", 5)
    for s, kind in zip((-1, 1), goods):
        z = 0.86 * s
        wicker(c, (0.16, 0.12, z), 0.24, 0.17)
        if kind in ("pink", "yellow"):
            bunch(c, (0.16, 0.32, z), 0.25, ("#f06a9a", "#f9b3cf", "#ffffff") if kind == "pink" else ("#f7c83a", "#fff0b0", "#f0a03a"), 13, s + 3)
        else:
            c.put(heap(kind, 0.34, 0.34, 2, s + 3), (0.16, 0.23, z))
        for k in range(3):
            a = k * TAU / 3 + 0.5
            c.tube([(0.16, 0.81, z), (0.16 + 0.24 * math.cos(a), 0.28, z + 0.24 * math.sin(a))], 0.007, "#6b4a2a", 3, cap=False)
    return c


def school_class(n=4):
    """A teacher and her pupils, one behind the other, each with a hand on the satchel in front."""
    c = person("#f4f7fb", "#f4f7fb", "tail", legs="walk", arms="wave", left="down", dress=("long", "#e8f0fa"))
    out = Clay().put(c, (0, 0, -0.94))
    for k in range(n):
        kid = person("#ffffff", ("#33508a", "#33508a", "#5a4a7a")[k % 3], ("short", "tail", "bob")[k % 3], ("cap", "#f7c83a"), legs="walk", arms="push" if k else "wave", left="down")
        box(kid, (0, 0.52, 0.22), (0.30, 0.34, 0.16), ("#e8604a", "#3f8fd0", "#6dbb45", "#e8558a", "#f0a03a")[k % 5]); box(kid, (0, 0.56, 0.31), (0.20, 0.14, 0.04), "#f4f1e8")
        out.put(kid, (0.05 * (-1) ** k, 0, -0.34 + 0.44 * k), scale=0.70)
    return out


def bird_man():
    """An old man who takes his bird for a walk."""
    c = person("#d9cba8", "#4a4438", "short", ("cap", "#5a4a3a"), legs="walk", arms="hold", left="down", hair_colour="#e8e4da")
    c.ball((0, 0.88, -0.165), (0.07, 0.09, 0.035), "#f0ece2", 1).tube([(-0.24, 0.52, -0.12), (-0.25, 0.0, -0.22)], 0.016, "#6b4a2a", 4).tube([(0.10, 0.66, -0.28), (0.10, 0.70, -0.42)], 0.012, "#6b4a2a", 4)
    return c.put(birdcage(0.15), (0.10, 0.70, -0.42))


def dog_walker():
    c = person("#f0a03a", "#3f5a8a", "short", ("cap", "#3f8fd0"), legs="walk", arms="hold", left="down")
    return Clay().put(c, (-0.10, 0, 0.35), scale=0.86).put(dog(), (0.12, 0, -0.72)).tube([(0.0, 0.52, 0.10), (0.05, 0.38, -0.25), (0.12, 0.40, -0.52)], 0.01, "#a8322a", 3, cap=False)


def tourists():
    """Two visitors, one with a map, one with a camera."""
    a = person("#6fb0c8", "#c9b28a", "short", ("cap", "#f4f1e8"), legs="walk", arms="hold", hair_colour="#c98a4a"); box(a, (0, 0.52, 0.24), (0.32, 0.44, 0.20), "#c2553f"); box(a, (0, 0.62, -0.32), (0.34, 0.02, 0.24), "#f4f1e8", pitch=30)
    b = person("#e8c04a", "#4f6f9a", "tail", legs="walk", arms="mouth", hair_colour="#d9a24a"); box(b, (0, 0.82, -0.28), (0.13, 0.09, 0.08), "#2a2a2e"); box(b, (0, 0.52, 0.24), (0.28, 0.36, 0.17), "#3f8f7a")
    return Clay().put(a, (-0.06, 0, -0.38)).put(b, (0.08, 0, 0.42))


def parasol(r=0.8, colours=("#d9342b", "#f4f1e8"), h=0.0, rise=0.3, n=10):
    """Its cloth only: the rim at height h."""
    c = Clay()
    for k in range(n):
        p = [(r * math.cos(a), h, r * math.sin(a)) for a in (k * TAU / n, (k + 1) * TAU / n)]
        m = (k + 0.5) * TAU / n
        for d in (1, -1):
            c.add([[p[0], p[1], (0, h + rise, 0)]], np.tile((d * math.cos(m) * 0.4, float(d), d * math.sin(m) * 0.4), (1, 3, 1)), mix(colours[k % len(colours)], "#40302a", 0 if d > 0 else 0.35))
    return c.ball((0, h + rise, 0), 0.03, "#c49a5c", 0)


def ladies():
    """A woman in a long dress under a parasol, a child with a balloon at her side."""
    c = person("#e2558a", "#f4ecd8", "bun", legs="walk", arms="wave", left="down", dress=("long", "#e2558a"))
    c.tube([(0.36, 0.86, -0.06), (0.10, 1.52, 0.02)], 0.013, "#c49a5c", 4).put(parasol(0.46, ("#f7d9a0", "#f4ecd8"), 0, 0.17, 9), (0.10, 1.38, 0.02))
    c = Clay().put(c, (-0.05, 0, 0.12))
    kid = person("#f7c83a", "#3f5a8a", "bob", legs="walk", arms="down", left="wave")
    return c.put(kid, (-0.08, 0, -0.52), scale=0.64).tube([(-0.31, 0.68, -0.56), (-0.34, 1.12, -0.52)], 0.006, "#e8e4da", 3, cap=False).ball((-0.34, 1.26, -0.52), (0.12, 0.145, 0.12), "#e2382c", 2)


# ---- who sits and works on the pavements
def low_table(w=0.62, d=0.62, h=0.36, colour="#3f7fd0"):
    c = box(Clay(), (0, h - 0.04, 0), (w, 0.04, d), colour)
    for x in (-1, 1):
        for z in (-1, 1):
            c.tube([(x * (w / 2 - 0.05), 0, z * (d / 2 - 0.05)), (x * (w / 2 - 0.06), h - 0.03, z * (d / 2 - 0.06))], 0.024, mix(colour, "#101820", 0.2), 4, cap=False)
    return c


def seated(c, x, z, yaw, seat="#2f6fd0", **looks):
    """Someone on a low stool."""
    return c.put(stool(seat), (x, 0, z)).put(person(legs="sit", **looks), (x, 0, z), yaw=yaw)


def pho_table(seed=0):
    """Three guests over their bowls."""
    c = low_table(colour=("#3f7fd0", "#d9342b")[seed % 2])
    looks = ((dict(shirt="#f4f1e8", hair="short"), dict(shirt="#e88a4a", hair="tail"), dict(shirt="#6dbb8a", hair="bob")), (dict(shirt="#d9608a", hair="bun"), dict(shirt="#5b8fd0", hair="short"), dict(shirt="#f2c53a", hair="short")))[seed % 2]
    for k, (yaw, look) in enumerate(zip((0, 120, 240), looks)):
        a = math.radians(yaw + 20)
        x, z = math.sin(a), math.cos(a)
        seated(c, 0.60 * x, 0.60 * z, yaw + 20, ("#d9342b", "#2f6fd0")[(k + seed) % 2], trousers=("#33406e", "#4a3f3a", "#5a4a7a")[k], arms=("mouth", "hold")[k % 2], **look)
        bowl(c, (0.19 * x, 0.36, 0.19 * z), 0.09)
    return c.lathe([(0.035, 0.36), (0.035, 0.46), (0.05, 0.50), (0, 0.50)], "#d9342b", 6)


def tea_stall():
    """Iced tea at the kerb: an old woman, her low table with glass jars, three guests on stools, a faded parasol leaning over."""
    c = low_table(0.95, 0.5, 0.34, "#8d6238")
    for k, (x, z, r, h, tone) in enumerate(((-0.34, 0.08, 0.075, 0.17, "#e8a33a"), (-0.16, 0.12, 0.075, 0.17, "#c2553f"), (0.02, 0.1, 0.07, 0.15, "#f4e6b0"), (0.2, 0.13, 0.065, 0.13, "#7cbf52"))):
        c.lathe([(r, 0.34), (r, 0.34 + h), (r * 0.6, 0.34 + h + 0.03), (0, 0.34 + h + 0.03)], [mix(tone, "#ffffff", 0.25), "#d9342b", "#d9342b"], 8, at=(x, 0, z))
    c.lathe([(0.09, 0.34), (0.11, 0.42), (0.08, 0.52), (0.03, 0.55), (0, 0.58)], "#b9c2c6", 9, at=(0.37, 0, 0.04)).tube([(0.45, 0.42, 0.0), (0.54, 0.52, -0.05)], [0.022, 0.012], "#b9c2c6", 4)
    for x in (-0.28, -0.12, 0.06, 0.2):
        c.lathe([(0.026, 0.34), (0.034, 0.42), (0, 0.41)], ["#dfeee8", "#c9a24a"], 6, at=(x, 0, -0.14))
    seated(c, 0.02, 0.62, 0, "#8a5a33", shirt="#8a6aa8", trousers="#2d2a35", hair="bun", hair_colour="#cfcac0", arms="carry")
    for x, z, yaw, seat, look in ((-0.62, -0.52, 215, "#2f6fd0", dict(shirt="#6f9a5a", hat=("cap", "#7a8a4a"), arms="mouth")), (0.04, -0.72, 180, "#d9342b", dict(shirt="#f4f1e8", hair="short", arms="hold")), (0.68, -0.50, 142, "#2f6fd0", dict(shirt="#e88aa8", hair="tail", arms="mouth"))):
        seated(c, x, z, yaw, seat, trousers="#3a4660", **look)
    return c


def chess_players():
    """Two old men over a board, a third gives advice."""
    c = low_table(0.56, 0.56, 0.32, "#a9713f"); box(c, (0, 0.32, 0), (0.46, 0.02, 0.46), "#ecd9a8")
    for k in range(4):
        box(c, (0, 0.332, -0.17 + 0.113 * k), (0.42, 0.012, 0.012), "#8a5a33"); box(c, (-0.17 + 0.113 * k, 0.332, 0), (0.012, 0.012, 0.42), "#8a5a33")
    for k, (x, z) in enumerate(((-0.17, -0.17), (-0.06, -0.06), (0.05, -0.17), (0.17, -0.06), (-0.17, 0.17), (0.05, 0.06), (0.17, 0.17), (-0.06, 0.17))):
        c.lathe([(0.036, 0.34), (0.036, 0.37), (0, 0.37)], "#c8302a" if z < 0 else "#2f343c", 7, at=(x, 0, z))
    seated(c, 0.02, -0.58, 180, "#d9342b", shirt="#f4f1e8", trousers="#4a4438", hair_colour="#dcd8cc", arms="hold"); seated(c, -0.02, 0.58, 0, "#2f6fd0", shirt="#8fb0c4", trousers="#3a3f4a", hat=("cap", "#5a4a3a"), hair_colour="#dcd8cc", arms="mouth")
    return c.put(cat("#e8963a", asleep=True), (-0.78, 0, 0.34), yaw=40).put(person("#c9a86a", "#4a3f3a", "short", hair_colour="#8a8680", arms="hold"), (0.74, 0, 0.20), yaw=70)


def flower_stand():
    """A flower seller beside her loaded bicycle."""
    c = Clay().put(flower_bike(False), (-0.10, 0, 0.12), yaw=90, roll=0)
    for k, (x, z, tones) in enumerate(((-0.62, -0.52, ("#f06a9a", "#ffffff")), (-0.22, -0.58, ("#f7c83a", "#f0a03a")), (0.18, -0.54, ("#d9342b", "#f58a7a")))):
        c.lathe([(0.10, 0), (0.14, 0.24), (0.12, 0.24), (0, 0.2)], ("#4f86c6", "#c2553f", "#3f8f7a")[k], 8, at=(x, 0, z)); bunch(c, (x, 0.36, z), 0.19, tones, 11, k)
    return c.put(person("#4f9a8a", "#2d2a35", "bun", "#f0dfae", arms="hold"), (0.62, 0, -0.30), yaw=25).ball((0.68, 0.74, -0.62), (0.11, 0.09, 0.11), "#f06a9a", 1, 0.2, 3)


def barber():
    """The street barber: a mirror and a shelf on the wall z = 0, his customer under a white cloth."""
    c = box(Clay(), (0, 0.72, -0.04), (0.62, 0.72, 0.05), WOOD); box(c, (0, 0.78, -0.06), (0.50, 0.60, 0.05), "#c9e2ea")
    c.add([[(-0.18, 0.86, -0.092), (0.02, 0.86, -0.092), (0.18, 1.32, -0.092)], [(-0.18, 0.86, -0.092), (0.18, 1.32, -0.092), (-0.02, 1.32, -0.092)]], np.tile((0.0, 0.0, -1.0), (2, 3, 1)), "#e8f4f8")
    box(c, (0, 0.60, -0.12), (0.74, 0.05, 0.22), WOOD)
    for k in range(5):
        c.lathe([(0.03, 0.65), (0.03, 0.74), (0.012, 0.78), (0, 0.78)], ("#4f9ad0", "#e8604a", "#f4f1e8", "#6dbb45", "#f0a03a")[k], 6, at=(-0.28 + 0.14 * k, 0, -0.12))
    c.tube([(0, 0, -0.78), (0, 0.24, -0.78)], 0.05, "#8f939c", 6); box(c, (0, 0.24, -0.78), (0.42, 0.08, 0.42), "#a8322a"); box(c, (0, 0.30, -1.0), (0.42, 0.42, 0.07), "#a8322a", pitch=-8)
    man = person("#f4f7f8", "#4a3f3a", "short", legs="sit", arms="hold")
    man.lathe([(0.27, 0.30), (0.25, 0.42), (0.17, 0.62), (0.08, 0.72)], "#f4f7f8", 12)
    c.put(man, (0, 0.06, -0.76), yaw=180)
    return c.put(person("#5b8fd0", "#33406e", "short", arms="push", left="wave"), (0.10, 0, -1.34), yaw=180)


def sweeper():
    """The street sweeper with her green handcart."""
    c = Clay()
    box(c, (0.42, 0.24, 0.1), (0.66, 0.52, 0.92), "#3f8f5a"); box(c, (0.42, 0.76, 0.1), (0.72, 0.05, 0.98), "#2f6f45")
    bush(c, (0.36, 0.66, 0.02), 0.2, "#8a9a4a", seed=4); bush(c, (0.5, 0.66, 0.34), 0.16, "#b5813f", seed=5)
    for s in (-1, 1):
        tyre(c, 0.42 + 0.38 * s, 0.12, 0.2, 0.035)
        c.tube([(0.42 + 0.24 * s, 0.72, 0.56), (0.42 + 0.22 * s, 0.84, 0.86)], 0.018, "#8f939c", 4)
    c.tube([(0.20, 0.84, 0.86), (0.64, 0.84, 0.86)], 0.02, "#8f939c", 4)
    c.put(person("#f08a2a", "#3f5a4a", "bun", "#f0dfae", arms="push", band="#f7f08a"), (-0.36, 0, 0.05), yaw=20)
    return c.tube([(-0.32, 0.92, -0.08), (-0.62, 0.10, -0.72)], 0.015, "#c49a5c", 4).tube([(-0.60, 0.16, -0.68), (-0.70, 0.0, -0.92)], [0.05, 0.15], "#c9a24a", 6)


def parked(n=5, seed=0, turn=24):
    """Motorbikes side by side along x, slanting."""
    c, rnd, tones = Clay(), random.Random(seed), ("#3f6fb0", "#c8302a", "#e8e4da", "#3f8f7a", "#2f343c", "#e0a030", "#8a5ab0")
    for k in range(n):
        c.put(scooter(tones[(k * 3 + seed) % 7]), ((k - (n - 1) / 2) * 0.62, 0, rnd.uniform(-0.05, 0.05)), yaw=turn + rnd.uniform(-5, 5))
    return c


# ---- what stands about
def wires(poles, anchor=None, homes=(), h=4.1, seed=2):
    """Concrete poles at (x, z) and the tangle of cables from one to the next and to an anchor (x, y, z) on a wall, with coils and boxes in it.
    homes: (number of the pole, x, y, z), single lines across the street or to the houses."""
    c, rnd = Clay(), random.Random(seed)
    for x, z in poles:
        c.tube([(x, 0, z), (x, h, z)], [0.10, 0.07], "#b9b5aa", 8); box(c, (x, 0, z), (0.28, 0.14, 0.28), "#a39f94")
        for y in (h - 0.22, h - 0.58):
            box(c, (x, y, z), (0.62, 0.06, 0.08), "#6b6f76")
        box(c, (x + 0.12, h - 1.45, z), (0.18, 0.34, 0.26), "#8d959b")
        for m in range(3):  # coils that no one came back for
            r, y = rnd.uniform(0.11, 0.17), h - 0.75 - 0.24 * m
            c.tube([(x + 0.10 + 0.05 * m, y + r * math.cos(a), z + r * math.sin(a)) for a in np.linspace(0, TAU, 10)], 0.022, "#3a3d45", 4, cap=False)
    ends = [(x, h, z) for x, z in poles] + ([anchor] if anchor else [])
    for a, b in zip(ends, ends[1:]):
        for m in range(6):
            off, sag, low = rnd.uniform(-0.24, 0.24), rnd.uniform(0.15, 0.55), 0.16 + 0.11 * m
            c.tube([(a[0] + (b[0] - a[0]) * t + off * (1 - 0.4 * math.sin(math.pi * t)), a[1] + (b[1] - a[1]) * t - low - 4 * sag * t * (1 - t), a[2] + (b[2] - a[2]) * t) for t in np.linspace(0, 1, 8)], rnd.choice((0.012, 0.016, 0.020)), ("#4a4d55", "#3d4048", "#5a5d64")[m % 3], 3, cap=False)
    for k, x, y, z in homes:
        x0, z0 = poles[k]
        c.tube([(x0 + (x - x0) * t, h - 0.3 + (y - h + 0.3) * t - 1.2 * t * (1 - t), z0 + (z - z0) * t) for t in np.linspace(0, 1, 8)], 0.014, "#3d4048", 3, cap=False)
    return c


def hydrant():
    c = Clay().lathe([(0.12, 0), (0.12, 0.05), (0.085, 0.06), (0.085, 0.36), (0.11, 0.38), (0.10, 0.44), (0.04, 0.52), (0, 0.52)], "#d9342b", 9)
    return c.tube([(-0.16, 0.27, 0), (0.16, 0.27, 0)], 0.045, "#e8b63a", 6).tube([(0, 0.27, 0), (0, 0.27, -0.14)], 0.05, "#e8b63a", 6)


def bin_():
    """A dustbin on two wheels."""
    c = box(Clay(), (0, 0.06, 0), (0.36, 0.56, 0.36), "#3f8f5a"); box(c, (0, 0.62, -0.01), (0.42, 0.07, 0.44), "#2f6f45", pitch=4); box(c, (0, 0.30, -0.185), (0.18, 0.16, 0.02), "#f4f1e8")
    return c.tube([(-0.17, 0.05, 0.17), (0.17, 0.05, 0.17)], 0.05, "#2a2a2e", 6)


def street_lamp(c, x, z, h=2.7):
    """A cast-iron lamp from the time of the villas."""
    c.lathe([(0.14, 0), (0.15, 0.08), (0.08, 0.16), (0.055, 0.5), (0.035, h - 0.3), (0.06, h - 0.26), (0.03, h - 0.2)], "#2f5a4c", 7, at=(x, 0, z))
    c.lathe([(0.03, h - 0.2), (0.12, h - 0.14), (0.14, h + 0.06), (0.17, h + 0.08), (0.05, h + 0.2), (0, h + 0.26)], ["#2f5a4c", "#fff0c0", "#2f5a4c", "#2f5a4c", "#2f5a4c"], 6, at=(x, 0, z))
    return c


def festoon(c, a, b, n, sag):
    """A dark cord with little lights and, further apart, silk lanterns."""
    a, b = np.array(a, float), np.array(b, float)
    at = lambda t: a + (b - a) * t - (0, 4 * sag * t * (1 - t), 0)
    c.tube([at(t) for t in np.linspace(0, 1, 13)], 0.012, "#3a3a40", 3, cap=False)
    for k in range(3 * n):
        if k % 3 == 1:
            c.put(silk_lantern(("#e2382c", "#f2a52e")[(k // 3) % 2], 0.15, (1, 2)[(k // 3) % 2]), at((k + 0.5) / 3 / n))
        else:
            c.ball(at((k + 0.5) / 3 / n) - (0, 0.05, 0), (0.035, 0.045, 0.035), "#fff0b8", 0)
    return c


def lamps(length=18.0, n=3, along="z"):
    """Street lamps in a row with festoons between them."""
    c = Clay()
    at = (lambda s: (0, s)) if along == "z" else (lambda s: (s, 0))
    s = np.linspace(-length / 2, length / 2, n)
    for k in range(n):
        street_lamp(c, *at(s[k]))
    for k in range(n - 1):
        (x0, z0), (x1, z1) = at(s[k]), at(s[k + 1])
        festoon(c, (x0, 2.45, z0), (x1, 2.45, z1), round((s[1] - s[0]) / 0.95), 0.32)
    return c
