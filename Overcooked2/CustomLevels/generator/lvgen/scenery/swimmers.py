"""What swims and crawls round Turtleback Reef: a whale shark, two mantas, the turtle's children, shoals, jellyfish, seahorses, a puffer fish, crabs and
bubbles; and the axolotls and fish of the palace (palace.py). Fronts point to -z. A body is a skin over a few keys along z, a fin lies between its two edges, dots and patches lie on either.
The swimmers of Lantern Festival (parade.py) are made with its body, eyes and weave too."""
import math
import random

import numpy as np

from lvgen import motion
from lvgen.clay import TAU, Clay, curve, mix, rgb, rot
from lvgen.dishes.looks_turtleback import crab_limbs, eyes
from lvgen.scenery.seaturtle import BELLY, PLATE, SEA, SEAM, SHELL, SKIN, limb, sunk


# ---- what they are made of
def _skin(c, p, colours, gloss=0.4, closed=False, side=1, glow=0.0):
    """Adds a sheet of points p[u, v] to c. closed: its last row is its first; side: -1 to see it from behind; glow turns its normals up, as if light shone through.
    Returns at(u, v) -> (place, normal) on it, u and v from 0 to 1."""
    q = np.concatenate([p[-2:-1], p, p[1:2]]) if closed else p
    n = side * np.cross(np.gradient(q, axis=1), np.gradient(q, axis=0))
    n = n[1:-1] if closed else n
    n = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9) + (0, glow, 0)
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    c.grid(p, colours, gloss, normals=n)

    def at(u, v):
        i, j = (min(int(k * (m - 1)), m - 2) for k, m in ((u, len(p)), (v, len(p[0]))))
        f, g = u * (len(p) - 1) - i, v * (len(p[0]) - 1) - j
        return [(1 - f) * ((1 - g) * k[i, j] + g * k[i, j + 1]) + f * ((1 - g) * k[i + 1, j] + g * k[i + 1, j + 1]) for k in (p, n)]
    return at


def _body(c, keys, paint, n=14, around=12):
    """Adds a smooth body through keys [(z, y, half its width, half its height)], from nose to tail. paint: [(z, (back, side, belly))], each from that z on.
    Returns at(z, a) -> (place, normal) on it; a is the angle round it, a quarter turn on the back."""
    fine = curve(keys, 200)
    zs = np.array(sorted({*fine[np.linspace(0, 199, n).astype(int), 0], *(z for z, _ in paint[1:])}))
    turn = np.linspace(TAU, 0, around + 1)
    y, w, h = (np.interp(zs, fine[:, 0], fine[:, k]) for k in (1, 2, 3))
    p = np.stack([np.cos(turn)[:, None] * w, y + np.sin(turn)[:, None] * h, np.tile(zs, (around + 1, 1))], 2)
    coats = [[coat for z, coat in paint if z < (u + v) / 2][-1] for u, v in zip(zs, zs[1:])]
    layers = [0 if s > 0.4 else 1 if s > -0.3 else 2 for s in np.sin(turn[:-1] - math.pi / around)]
    at = _skin(c, p, np.array([[rgb(coat[k]) for coat in coats] for k in layers]), closed=True)
    return lambda z, a: at(1 - a / TAU % 1, np.interp(z, zs, np.linspace(0, 1, len(zs))))


def _fin(c, lead, trail, colours, under=None, thick=0.05, sides=(1,), n=7, m=4):
    """Adds a fin between its front and its back edge, both lists of places from the root to the tip. colours: from the root to the tip; under: of its lower side; sides (1, -1): a pair.
    Returns at(u, v) on its upper side, u from the root to the tip, v from front to back."""
    k = np.linspace(0, 1, m + 1)[:, None]
    for s in sides:
        a, b = (curve(e, n)[:, None] * (s, 1, 1) for e in (lead, trail))
        sheet = a * (1 - k) + b * k
        up = np.cross(np.gradient(sheet, axis=1), np.gradient(sheet, axis=0))
        turned = 1 if up[..., 1].sum() >= 0 else -1
        fat = turned * up / np.maximum(np.linalg.norm(up, axis=2, keepdims=True), 1e-9) * thick * np.sin(math.pi * k) ** 0.7 * np.linspace(1, 0.3, n)[:, None, None]
        low, top = (_skin(c, sheet + side * fat, np.array([[rgb(paint[i * len(paint) // (n - 1)])] * m for i in range(n - 1)]), side=side * turned, glow=0.5) for side, paint in ((-1, under or colours), (1, colours)))
    return top


def _patch(c, at, rim, colour, lift=0.012):
    """Adds a patch of colour on a surface at(u, v) -> (place, normal), within rim [(u, v)]."""
    (p0, n0), edge = at(*np.mean(rim, 0)), [at(*q) for q in rim]
    for (p, n), (q, m) in zip(edge, edge[1:] + edge[:1]):
        c.add([p0 + n0 * lift * 1.5, p + n * lift, q + m * lift], [n0, n, m], colour, 0.4)


def _dot(c, at, u, v, r, colour):
    """Adds a round patch of radius r."""
    e = 1e-2
    ku, kv = (r * 2 * e / np.linalg.norm(p[0] - q[0]) for p, q in ((at(u + e, v), at(u - e, v)), (at(u, v + e), at(u, v - e))))
    _patch(c, at, [(u + ku * math.cos(t), v + kv * math.sin(t)) for t in np.arange(8) * TAU / 8], colour)


def _eyes(c, x, y, z, r):
    """Adds an eye at each side of a head, like those of the turtle: looking outwards and up to the chefs."""
    for s in (-1, 1):
        p, d = np.array([s * x, y, z]), np.array([0.6 * s, 0.74, -0.3])
        c.ball(p, r, "#fffdf4", 2, gloss=0.9).ball(p + d * r * 0.42, r * 0.72, "#2a1c16", 2, gloss=1.0).ball(p + d * r * 0.98 + (0, r * 0.12, -r * 0.2), r * 0.24, "#ffffff", 1, gloss=1.0)
    return c


# ---- the whale shark
SHARK, FRECKLE = ("#3b5f94", "#5480b4", "#eef0e0"), "#a9b9c4"


def _freckled(c, keys, paint, start, end, n, around, behind=0.0):
    """Adds a piece of the shark's body with rows of light dots on its back, small ones on the head. behind: how far this piece's 0 lies behind that of the shark."""
    at, z, k, rnd = _body(c, keys, paint, n, around), start, 0, random.Random(2)
    while z < end:
        r = float(np.interp(z + behind, (-5.2, -3.6, -1, 3), (0.055, 0.1, 0.135, 0.1)))
        count = max(2, int(np.interp(z, [q[0] for q in keys], [q[2] for q in keys]) * 2.5 / (r * 4.6)))
        for a in 0.15 + (math.pi - 0.3) * (np.arange(count) + 0.25 + 0.5 * (k % 2)) / count:
            if not -3.8 < z < -2.6 or 0.8 < a < 2.34:  # none on the gills
                _dot(c, at, z + r * rnd.uniform(-1.1, 1.1), a + rnd.uniform(-0.6, 0.6) / count, r * rnd.uniform(0.65, 1.2), FRECKLE)
        z, k = z + r * 4.3, k + 1
    return at


def whale_shark():
    """All of it but the tail, which swings on a way of its own."""
    c = Clay()
    _body(c, [(-5.78, 0.86, 0, 0), (-5.68, 0.86, 0.5, 0.08), (-5.25, 0.86, 1.0, 0.16), (-4.4, 0.84, 1.17, 0.2), (-3.6, 0.84, 0.9, 0.2)], [(-9, ("#dfe8e6",) * 3)], 14, 16)  # its lower lip
    at = _freckled(c, [(-5.6, 1.0, 0, 0), (-5.5, 1.0, 0.46, 0.12), (-5.1, 1.0, 0.88, 0.36), (-4.3, 1.0, 1.1, 0.58), (-3.2, 0.98, 1.16, 0.75), (-1.8, 0.97, 1.12, 0.84), (-0.2, 0.98, 1.0, 0.82), (1.0, 1.0, 0.82, 0.72), (2.1, 1.05, 0.55, 0.54), (2.5, 1.06, 0.0, 0.0)],
                   [(-9, SHARK)], -5.0, 1.9, 28, 20)
    _fin(c, [(0.95, 0.8, -2.9), (1.55, 0.74, -2.6), (2.05, 0.64, -1.8), (2.25, 0.5, -0.8)], [(0.95, 0.72, -1.5), (1.4, 0.68, -1.4), (1.85, 0.6, -1.15), (2.25, 0.5, -0.8)], SHARK[1::-1], SHARK[2:], 0.1, (1, -1), 9)
    _fin(c, [(0, 1.65, 0.0), (0, 2.02, 0.7), (0, 2.32, 1.5)], [(0, 1.55, 1.5), (0, 1.85, 1.42), (0, 2.32, 1.56)], SHARK[1::-1], thick=0.1)
    for s in (0, 1):
        for i in range(5):  # gills
            c.tube([at(-3.55 + 0.17 * i, abs(math.pi * s - a))[0] for a in (0.25, 0.5, 0.75)], 0.028, "#1c2f52", 4)
    _eyes(c, 1.0, 1.26, -4.45, 0.25)
    lip = [at(z, 0.1)[0] for z in (-4.4, -4.8, -5.2, -5.45, -5.57)]
    c.tube([*lip, *[p * (-1, 1, 1) for p in lip[::-1]]], 0.045, "#1c2f52", 6)
    return sunk(c, SEA + 1)


def whale_shark_tail():
    """Its joint is in the origin, 1.7 m behind the middle of the whale shark."""
    c = Clay()
    _freckled(c, [(-0.5, 1.03, 0, 0), (-0.35, 1.03, 0.45, 0.42), (0.2, 1.04, 0.57, 0.55), (1.3, 1.1, 0.36, 0.42), (2.4, 1.16, 0.17, 0.26), (3.1, 1.2, 0.05, 0.16)], [(-9, SHARK)], 0.2, 2.3, 14, 16, 1.7)
    _fin(c, [(0, 1.3, 2.0), (0.12, 1.8, 2.75), (0.5, 2.3, 3.75)], [(0, 1.15, 2.95), (0.15, 1.65, 3.05), (0.5, 2.3, 3.8)], SHARK[1::-1], thick=0.09)
    _fin(c, [(0, 1.1, 2.1), (-0.08, 0.65, 2.7), (-0.25, 0.3, 3.3)], [(0, 1.2, 2.95), (-0.08, 0.8, 2.95), (-0.25, 0.3, 3.35)], SHARK[1::-1], thick=0.09)
    return sunk(c, SEA + 1)


# ---- the mantas: a body and two wings, so that they can beat
MANTA = "#5a6fb4", "#7486c4", "#eef0e6"


def manta():
    """The body with the horns and the whip."""
    c = Clay()
    _body(c, [(-1.12, 0.3, 0, 0), (-1.1, 0.3, 0.36, 0.07), (-0.9, 0.31, 0.52, 0.17), (-0.4, 0.33, 0.6, 0.27), (0.25, 0.32, 0.5, 0.25), (0.85, 0.3, 0.26, 0.14), (1.25, 0.3, 0.07, 0.06)], [(-9, MANTA)], 16, 14)
    _fin(c, [(0.52, 0.3, -0.85), (0.56, 0.28, -1.2), (0.4, 0.24, -1.55)], [(0.26, 0.3, -0.95), (0.32, 0.28, -1.25), (0.4, 0.24, -1.58)], MANTA[:1], thick=0.07, sides=(1, -1), n=6, m=3)
    c.tube(curve([(0, 0.32, 1.1), (0, 0.34, 1.9), (0.1, 0.34, 2.7), (0.02, 0.36, 3.4)], 10), np.linspace(0.055, 0.012, 10), MANTA[0], 5)
    return sunk(_eyes(c, 0.55, 0.38, -0.78, 0.12), -2.5)


def manta_wing(side):
    """A wing, its joint in the middle of the body."""
    c = Clay()
    at = _fin(c, [(0.3, 0, -0.8), (1.0, 0.04, -0.72), (1.8, -0.04, -0.2), (2.45, -0.26, 0.75)], [(0.2, -0.02, 0.95), (0.8, 0.01, 0.85), (1.5, -0.05, 0.62), (2.45, -0.26, 0.8)], MANTA[:1], MANTA[2:], 0.12, (side,), 10, 6)
    _patch(c, at, [(0.06, 0.14), (0.2, 0.1), (0.36, 0.14), (0.42, 0.24), (0.32, 0.27), (0.2, 0.3), (0.13, 0.42), (0.06, 0.4)], "#f2f3e6", 0.02)
    return sunk(c, -2.5)


# ---- the turtle's children
def turtle_child():
    """Shell, head, hind flippers and tail."""
    c = Clay()
    a, q = np.linspace(TAU, 0, 29), np.sin(np.linspace(0, math.pi / 2, 8)[::-1]) * 0.998
    x, z = np.cos(a)[:, None] * q, np.sin(a)[:, None] * q
    dome = _skin(c, np.stack([0.66 * x * (1 - 0.14 * z), 0.2 + 0.42 * (1 - x * x - z * z) ** 0.4, 0.78 * z], 2), SEAM, 0.35, closed=True, side=-1)
    at = lambda x, z: dome(1 - math.atan2(z, x) / TAU % 1, 1 - math.asin(min(1, math.hypot(x, z) / 0.998)) / (math.pi / 2))
    _body(c, [(-0.86, 0.2, 0, 0), (-0.8, 0.2, 0.38, 0.05), (-0.45, 0.2, 0.66, 0.1), (0.05, 0.2, 0.72, 0.11), (0.5, 0.2, 0.55, 0.09), (0.84, 0.2, 0.2, 0.05), (0.9, 0.2, 0, 0)], [(-9, (SHELL, SHELL, BELLY))], 14, 12)
    rows = -0.84, -0.32, 0.24, 0.78  # three plates along the middle, four at each side
    plates = [([(-0.24, u), (0.24, u), (0.38, (u + v) / 2), (0.24, v), (-0.24, v), (-0.38, (u + v) / 2)], PLATE) for u, v in zip(rows, rows[1:])]
    for s in (-1, 1):
        for b0, b1, *inner in ((-68, -30, (0.38, -0.58), (0.24, -0.84)), (-30, 4, (0.38, -0.04), (0.38, -0.58)), (4, 38, (0.38, 0.51), (0.38, -0.04)), (38, 72, (0.24, 0.78), (0.38, 0.51))):
            plates.append(([(s * x, z) for x, z in [(0.88 * math.cos(b), 0.88 * math.sin(b)) for b in np.radians(np.linspace(b0, b1, 4))] + inner], mix(PLATE, SHELL, 0.45)))
    for rim, colour in plates:
        m = np.mean(rim, 0)
        _patch(c, at, [m + (np.add(p, np.subtract(r, p) * t) - m) * 0.88 for p, r in zip(rim, rim[1:] + rim[:1]) for t in (0, 0.5)], colour, 0.03)
    _body(c, [(-1.5, 0.3, 0, 0), (-1.46, 0.29, 0.1, 0.09), (-1.3, 0.33, 0.25, 0.21), (-1.08, 0.36, 0.3, 0.25), (-0.86, 0.32, 0.22, 0.18), (-0.6, 0.28, 0.18, 0.13)], [(-9, (SKIN, SKIN, BELLY))], 12, 12)
    _eyes(c, 0.24, 0.44, -1.2, 0.12)
    hind = [limb([(s * x, z) for x, z in ((0, 0), (0.4, 0.4), (0.64, 1.0))], (0.26, 0.3, 0.06), 0.4, 0.42, 5, 10, 8) for s in (-1, 1)]
    for s, leg in zip((-1, 1), hind):
        c.put(leg, (s * 0.4, 0.2, 0.6), scale=0.5)
    return sunk(c.put(limb([(0, 0), (0, 0.6)], (0.14, 0.02), 0.4, 0.4, 7, 6, 6), (0, 0.2, 0.8), scale=0.5), -1.8)


def child_flipper(side):
    """A front flipper, its joint in the origin."""
    big = limb([(side * x, z) for x, z in ((-0.2, 0.04), (0.5, -0.2), (1.24, 0.0), (1.8, 0.6), (2.0, 1.24))], (0.28, 0.36, 0.36, 0.26, 0.05), 0.4, 0.5, 3, 14, 8)
    return sunk(Clay().put(big, scale=0.5), -1.8)


# ---- who lives at the palace. Their colours are those above the water: who places them sinks them
def _paw(c, path, r, colour):
    """A short leg along path, with four fingers."""
    c.tube(path, r, colour, 7, 0.5).ball(path[-1], r * 1.15, colour, 1)
    d = np.subtract(path[-1], path[-2]) / np.linalg.norm(np.subtract(path[-1], path[-2]))
    side = np.cross(d, (0, 1, 0))
    for k in (-1.5, -0.5, 0.5, 1.5):
        c.tube([path[-1], path[-1] + d * r * 2.2 + side * k * r * 1.1], [r * 0.5, r * 0.32], colour, 5)


def axolotl(skin, belly, gill):
    """An axolotl that smiles, all of it but the tail: feathery gills like a mane, four short legs."""
    c = Clay()
    at = _body(c, [(-1.1, 0.34, 0, 0), (-1.08, 0.34, 0.26, 0.1), (-0.95, 0.35, 0.46, 0.2), (-0.66, 0.37, 0.57, 0.29), (-0.36, 0.36, 0.42, 0.27), (-0.12, 0.35, 0.31, 0.24), (0.3, 0.36, 0.38, 0.28), (0.72, 0.36, 0.3, 0.26), (1.05, 0.36, 0.17, 0.19), (1.2, 0.36, 0, 0)], [(-9, (skin, skin, belly))], 22, 18)
    lip = [at(z, a)[0] for z, a in ((-0.74, 0.3), (-0.84, 0.08), (-0.97, 0.0), (-1.06, 0.1))]
    c.tube(curve([*lip, *[p * (-1, 1, 1) for p in lip[::-1]]], 17), 0.03, "#8f2f50", 5)
    for s in (-1, 1):
        p, n = at(-0.8, math.pi / 2 - s * 0.98)
        c.ball(p, 0.085, "#2a1c26", 2, gloss=1.0).ball(p + n * 0.055 + (0, 0.03, -0.03), 0.03, "#ffffff", 1, gloss=1.0)
        _dot(c, at, -0.72, math.pi / 2 - s * 1.38, 0.085, mix(skin, gill, 0.5))
        for i, (out, up, back) in enumerate(((0.62, 0.5, -0.12), (0.78, 0.26, 0.12), (0.66, 0.06, 0.36))):  # the gills, each a stalk with a fringe on both sides
            stalk = curve([(s * 0.4, 0.42 - 0.07 * i, -0.42 + 0.05 * i), (s * (0.4 + out * 0.55), 0.42 + up * 0.75, -0.42 + back * 0.4), (s * (0.4 + out), 0.42 + up, -0.42 + back)], 9)
            c.tube(stalk, np.linspace(0.07, 0.025, 9), mix(skin, gill, 0.45), 6)
            for k in range(2, 9):
                for t in (-1, 1):
                    c.tube([stalk[k], stalk[k] + (s * 0.07, 0.03 + t * 0.07, 0.03 + t * 0.15 * (1.15 - 0.07 * k))], [0.036, 0.012], gill, 5)
        _paw(c, [(s * 0.26, 0.24, -0.02), (s * 0.55, 0.16, -0.08), (s * 0.7, 0.05, -0.24)], 0.075, skin)
        _paw(c, [(s * 0.24, 0.24, 0.72), (s * 0.52, 0.16, 0.8), (s * 0.68, 0.05, 0.7)], 0.075, skin)
    return c


def axolotl_tail(skin, gill):
    """Its joint in the origin; the fin leans, so that the chefs see it from above."""
    c = Clay()
    _body(c, [(-0.25, 0, 0, 0), (-0.15, 0, 0.17, 0.17), (0.3, 0, 0.15, 0.16), (0.9, 0.02, 0.08, 0.1), (1.6, 0.04, 0.02, 0.03)], [(-9, (skin,) * 3)], 12, 10)
    for s in (1, -1):
        _fin(c, [(0, 0, -0.1), (s * 0.24, s * 0.17, 0.25), (s * 0.36, s * 0.25, 0.85), (0, 0.04, 1.8)], [(0, 0.03, 1.2), (0, 0.03, 1.4), (0, 0.04, 1.6), (0, 0.04, 1.83)], [mix(skin, gill, 0.2), mix(skin, gill, 0.5)], thick=0.03, n=9, m=5)
    return c


def lionfish():
    """Striped, its fins spread like fans."""
    red, white, c = ("#b8402c", "#d2553a", "#f0b89a"), ("#fff0de",) * 3, Clay()
    stripes = [(-9, red), *[(z + d, coat) for z in (-0.52, -0.3, -0.06, 0.18, 0.4) for d, coat in ((0, white), (0.07, red))]]
    _body(c, [(-0.85, 0.5, 0, 0), (-0.82, 0.5, 0.13, 0.12), (-0.6, 0.52, 0.26, 0.28), (-0.2, 0.54, 0.31, 0.36), (0.25, 0.53, 0.22, 0.27), (0.6, 0.52, 0.1, 0.15), (0.72, 0.52, 0, 0)], stripes, 18, 14)

    def fan(root, tips, r=0.022):
        """Rays from the root to the tips with skin between them, ringed in red and white."""
        for a, b in zip(tips, tips[1:]):
            for q, colour in (1.0, "#f3c3a4"), (0.62, "#c8503a"), (0.44, "#f6d9c0"):
                p, up = np.array([root, np.add(root, np.subtract(a, root) * 0.82 * q), np.add(root, np.subtract(b, root) * 0.82 * q)]), (0, 0.01 * (1.6 - q), 0)
                for side in (1, -1):
                    c.add(p + np.multiply(up, side), np.tile((0, side, 0), (3, 1)), colour, 0.3)
        for t in tips:
            c.tube([np.add(root, np.subtract(t, root) * k) for k in np.linspace(0, 1, 6)], np.linspace(r * 1.6, r * 0.5, 6), ["#b8402c", "#fff0de"] * 3, 5)
    for s in (-1, 1):
        fan((s * 0.24, 0.48, -0.3), [(s * (0.24 + 0.98 * math.sin(a)), 0.56 + 0.12 * math.sin(a), -0.3 - 0.98 * math.cos(a)) for a in np.radians(np.linspace(38, 150, 9))])
    for i, z in enumerate(np.linspace(-0.42, 0.32, 8)):  # the spines on its back
        c.tube([(0, 0.8 - 0.1 * abs(z), z), (0.05 * (-1) ** i, 1.3 - 0.25 * abs(z), z + 0.12), (0.1 * (-1) ** i, 1.5 - 0.4 * abs(z), z + 0.3)], [0.03, 0.025, 0.008], ["#b8402c", "#fff0de", "#b8402c"], 5)
    fan((0, 0.52, 0.6), [(0.42 * math.sin(a), 0.52 + 0.3 * math.sin(a), 0.6 + 0.6 * math.cos(a)) for a in np.radians(np.linspace(-48, 48, 6))])
    return _eyes(c, 0.2, 0.68, -0.6, 0.1)


def anglerfish(lamp):
    """A round one from the deep, all mouth, with a light of the colours lamp on its rod."""
    c, skin = Clay(), ("#4a3f8c", "#5d50a6", "#8a7cc8")
    at = _body(c, [(-0.72, 0.62, 0, 0), (-0.7, 0.62, 0.36, 0.3), (-0.5, 0.63, 0.58, 0.5), (-0.1, 0.65, 0.66, 0.6), (0.35, 0.63, 0.46, 0.44), (0.68, 0.6, 0.2, 0.22), (0.86, 0.6, 0.1, 0.14)], [(-9, skin)], 16, 16)
    mouth = np.array([(0.4 * math.cos(t), 0.6 + 0.24 * math.sin(t), -0.7 - 0.05 * math.cos(2 * t)) for t in np.linspace(0, TAU, 21)])
    c.ball((0, 0.6, -0.63), (0.39, 0.23, 0.1), "#3a1838", 2).tube(mouth, 0.055, skin[2], 6, cap=False)
    for i in (*range(2, 9), *range(12, 19)):  # teeth, from above and from below
        c.tube([mouth[i], mouth[i] * (0.94, 1, 1) + (0, 0.13 if i > 10 else -0.13, -0.03)], [0.035, 0.004], "#fff6e0", 5)
    for z, a, r in ((-0.15, 1.1, 0.08), (0.05, 2.0, 0.1), (0.3, 1.3, 0.07), (0.1, 0.6, 0.07)):
        _dot(c, at, z, a, r, skin[2])
    c.tube(curve([(0, 1.18, -0.2), (0, 1.62, -0.4), (0, 1.72, -0.85), (0, 1.5, -1.12)], 10), np.linspace(0.05, 0.03, 10), skin[1], 6)
    c.ball((0, 1.42, -1.16), 0.19, lamp[1], 2, gloss=1.0).ball((0, 1.5, -1.2), 0.13, lamp[0], 2, gloss=1.0)
    fins = [skin[1], "#e06aa8"]
    _fin(c, [(0.52, 0.55, -0.15), (0.85, 0.6, -0.15), (1.08, 0.55, 0.1)], [(0.5, 0.5, 0.2), (0.8, 0.52, 0.3), (1.08, 0.52, 0.26)], fins, sides=(1, -1), n=6, m=3)
    _fin(c, [(0, 1.15, 0.1), (0.05, 1.4, 0.3), (0.12, 1.42, 0.6)], [(0, 0.95, 0.45), (0.05, 1.1, 0.6), (0.12, 1.4, 0.66)], fins, n=6, m=3)
    for s in (1, -1):
        _fin(c, [(0, 0.6, 0.75), (s * 0.2, 0.6 + s * 0.14, 0.95), (s * 0.36, 0.6 + s * 0.25, 1.3)], [(0, 0.6, 1.15), (s * 0.18, 0.6 + s * 0.12, 1.25), (s * 0.36, 0.6 + s * 0.25, 1.36)], fins, n=6, m=3)
    return _eyes(c, 0.42, 0.98, -0.42, 0.15)


# ---- shoals
def _fish(size, high, wide, paint, fins, tall=0.24, fork=0.1, comb=0.12):
    """A fish of this length. high and wide: half of its body; paint as in _body(); fins: colours from the root to the tip; tall and fork: its tail; comb: how high the fins on its back stand."""
    c = Clay()
    _body(c, [(-0.48, 0, 0, 0), (-0.46, 0, wide * 0.4, high * 0.28), (-0.36, 0.01, wide * 0.85, high * 0.68), (-0.16, 0.01, wide, high), (0.06, 0.01, wide * 0.84, high * 0.88), (0.24, 0, wide * 0.42, high * 0.45), (0.36, 0, wide * 0.2, high * 0.28)], paint, 11, 10)
    for s in (1, -1):
        _fin(c, [(0, 0, 0.3), (0, s * tall * 0.55, 0.4), (0, s * tall, 0.5 + fork)], [(0, 0, 0.46), (0, s * tall * 0.5, 0.48), (0, s * tall, 0.52 + fork)], fins, thick=0.035, n=5, m=2)
        _fin(c, [(0, s * high * 0.9, -0.2), (0, s * (high + comb), -0.02), (0, s * (high * 0.7 + comb), 0.24)], [(0, s * high * 0.7, 0.1), (0, s * high * 0.7, 0.14), (0, s * high * 0.5, 0.26)], fins, thick=0.03, n=5, m=2)
    _fin(c, [(wide * 0.9, -0.02, -0.16), (wide + 0.12, -0.04, -0.1), (wide + 0.2, -0.07, 0.02)], [(wide * 0.9, -0.03, -0.02), (wide + 0.07, -0.05, 0.02), (wide + 0.2, -0.07, 0.05)], fins, thick=0.025, sides=(1, -1), n=5, m=2)
    _eyes(c, wide * 0.78, high * 0.42, -0.31, 0.07)
    return sunk(Clay().put(c, (0, size * (high + comb), 0), scale=size), -2)


WHITE, INK, CLOWN, LEMON = ("#fff6ea",) * 3, ("#2b2233",) * 3, ("#ff7a1f", "#ff8f33", "#ffb05e"), ("#ffd01c", "#ffdf4a", "#fff0a0")
TANG = "#1f5fe8", "#3a7cff", "#7ab0ff"
FISH = {  # what the shoals are made of, and who swims alone
    "clownfish": lambda k: _fish(k, 0.22, 0.2, [(-9, CLOWN), (-0.27, INK), (-0.25, WHITE), (-0.16, INK), (-0.14, CLOWN), (0.0, INK), (0.02, WHITE), (0.12, INK), (0.14, CLOWN), (0.28, WHITE)], CLOWN[1:2] * 2 + INK[:1]),
    "butterflyfish": lambda k: _fish(k, 0.34, 0.19, [(-9, LEMON), (-0.38, INK), (-0.29, LEMON), (0.2, ("#ff9a1f",) * 3), (0.3, WHITE)], ["#ffc814", "#ffd83a", WHITE[0]], 0.2, 0.0, 0.1),
    "gramma": lambda k: _fish(k, 0.21, 0.19, [(-9, ("#9a35d6", "#b355e6", "#d79af0")), (0.0, ("#e0559a",) * 3), (0.06, ("#ffc21a", "#ffd34a", "#ffe89a"))], ["#ffc21a", "#ffd34a"], 0.22, 0.12),
    "anthias": lambda k: _fish(k, 0.2, 0.18, [(-9, ("#ff9088", "#ffb0a4", "#ffe0d0"))], ["#ff9f98", "#ffc8b8", "#ee70c8"], 0.28, 0.2),
    "fusilier": lambda k: _fish(k, 0.19, 0.18, [(-9, ("#2f9bff", "#5cc0ff", "#e4f4ff")), (0.12, ("#ffd52e",) * 3)], ["#ffd52e"], 0.26, 0.16, 0.08),
    "blue tang": lambda k: _fish(k, 0.27, 0.19, [(-9, TANG), (-0.24, (INK[0], *TANG[1:])), (0.24, LEMON)], [TANG[0], "#ffd52e"], 0.24, 0.1, 0.1),
    "parrotfish": lambda k: _fish(k, 0.23, 0.2, [(-9, ("#ff8ab0",) * 3), (-0.4, ("#19b8a6", "#38d0b4", "#ffd98a")), (-0.24, ("#ff8ab0", "#ffa8c0", "#ffd98a")), (-0.18, ("#19b8a6", "#38d0b4", "#ffd98a")), (0.22, ("#7a6cf0",) * 3)], ["#ff8ab0", "#7a6cf0"], 0.22, 0.06, 0.1),
    "moorish idol": lambda k: _fish(k, 0.33, 0.18, [(-9, ("#ff9a1f",) * 3), (-0.42, WHITE), (-0.3, INK), (-0.12, WHITE), (0.02, LEMON), (0.12, INK), (0.28, WHITE)], [WHITE[0], WHITE[0], INK[0]], 0.18, 0.0, 0.3),
}


# ---- jellyfish, seahorses, a puffer fish, crabs, bubbles
def jellyfish(colour, light, r):
    """Its bell."""
    c, a, q = Clay(), np.linspace(TAU, 0, 31), np.linspace(1, 0, 9)
    out = r * np.sin(q * 1.75) * (1 + 0.04 * q ** 4 * np.cos(10 * a)[:, None])
    p = np.stack([out * np.cos(a)[:, None], np.tile(r * 0.8 * (np.cos(q * 1.75) + 0.18), (31, 1)), out * np.sin(a)[:, None]], 2)
    at = _skin(c, p, np.tile([rgb(light if k > 0.86 else mix(colour, light, 0.35) if k > 0.6 else colour) for k in (q[1:] + q[:-1]) / 2], (30, 1, 1)), 0.6, closed=True, side=-1)
    for i in range(6):
        _patch(c, at, [((i + 0.5) / 6 + 0.032 * math.sin(t) * (1.4 - 0.4 * math.cos(t)), 0.64 + 0.17 * math.cos(t)) for t in np.arange(10) * TAU / 10], light)
    return sunk(c, -2)


def jellyfish_arms(colour, light, r):
    """What hangs from it."""
    c, rnd, t = Clay(), random.Random(0), np.linspace(0, 1, 9)
    for i in range(8):
        a, long, late = i * TAU / 8, rnd.uniform(1.3, 1.9), rnd.uniform(0, TAU)
        out, thick, paint = (0.8, 0.1, mix(colour, light, 0.6)) if i % 2 else (0.3, 0.16, light)
        path = np.stack([out * math.cos(a) + 0.09 * t * np.sin(5 * t + late), 0.05 - long * t, out * math.sin(a) + 0.09 * t * np.cos(5 * t + late)], 1)
        c.tube(r * path, r * thick * np.sqrt(1 - t ** 4), paint, 6, 0.5)
    c.n = [(n + (0, 1.5, 0)) / np.linalg.norm(n + (0, 1.5, 0), axis=2, keepdims=True) for n in c.n]  # lit from above all over, as if light shone through
    return sunk(c, -3)


def seahorse(colour, light, fin):
    """A seahorse, standing."""
    c = Clay()
    spine = curve([(0.17, -0.02), (0.25, -0.1), (0.2, -0.2), (0.07, -0.2), (0.0, -0.06), (0.06, 0.12), (0.26, 0.22), (0.56, 0.22), (0.86, 0.12), (1.12, 0.02), (1.34, 0.02), (1.5, -0.06)], 46)
    fat = np.interp(np.linspace(0, 1, 46), (0, 0.2, 0.45, 0.6, 0.72, 0.85, 1), (0.02, 0.05, 0.1, 0.19, 0.24, 0.15, 0.17))
    c.tube([(0, y, z) for y, z in spine], fat * np.where(np.arange(46) % 3 == 0, 1.07, 0.97), [mix(colour, light, 0.6) if i % 3 == 0 else colour for i in range(46)], 10, 0.45)
    c.ball((0, 1.52, -0.12), (0.17, 0.18, 0.22), colour, 2).tube([(0, 1.5, -0.25), (0, 1.43, -0.42), (0, 1.38, -0.6)], [0.09, 0.06, 0.075], [colour, light], 8)
    for i in range(4):
        c.tube([(0, 1.64 - 0.09 * i, -0.08 + 0.07 * i), (0, 1.84 - 0.15 * i, 0.13 * i)], [0.05, 0.005], light, 5)
    _fin(c, [(0, 0.98, 0.2), (0, 0.98, 0.45), (0, 0.84, 0.62)], [(0, 0.56, 0.36), (0, 0.6, 0.52), (0, 0.72, 0.64)], [fin, mix(fin, light, 0.4)], thick=0.03)
    return sunk(_eyes(c, 0.13, 1.58, -0.15, 0.09), -2.5)


def puffer_fish():
    """A round one with spines."""
    c, fins = Clay(), ["#f0962e"]
    at = _body(c, [(-0.62, 0.55, 0, 0), (-0.6, 0.55, 0.14, 0.1), (-0.45, 0.56, 0.4, 0.36), (-0.1, 0.58, 0.56, 0.52), (0.28, 0.57, 0.44, 0.42), (0.52, 0.55, 0.17, 0.18), (0.64, 0.55, 0.09, 0.12)], [(-9, ("#ffb52e", "#ffd060", "#fff3d6"))], 14, 16)
    rnd = random.Random(4)
    for i in range(46):
        p, n = at(rnd.uniform(-0.42, 0.42), i * 2.4)
        c.tube([p - n * 0.02, p + n * 0.13 + (0, 0, 0.04)], [0.035, 0.002], "#fff3d6", 4, cap=False)
    for z, a, r in ((-0.2, 1.1, 0.09), (-0.2, 2.1, 0.08), (0.05, 1.57, 0.11), (0.1, 0.7, 0.08), (0.1, 2.45, 0.09), (0.3, 1.2, 0.07), (0.3, 1.95, 0.07)):
        _dot(c, at, z, a, r, "#9a5a22")
    for s in (1, -1):
        _fin(c, [(0, 0.55, 0.6), (0, 0.55 + s * 0.12, 0.72), (0, 0.55 + s * 0.2, 0.92)], [(0, 0.55, 0.88), (0, 0.55 + s * 0.1, 0.92), (0, 0.55 + s * 0.2, 0.95)], fins, thick=0.03, n=5, m=2)
    _fin(c, [(0.5, 0.55, -0.12), (0.74, 0.56, -0.12), (0.86, 0.52, 0.04)], [(0.5, 0.52, 0.12), (0.72, 0.52, 0.16), (0.86, 0.52, 0.08)], fins, thick=0.03, sides=(1, -1), n=5, m=2)
    _fin(c, [(0, 1.02, 0.12), (0, 1.2, 0.26), (0, 1.22, 0.42)], [(0, 0.92, 0.36), (0, 1.02, 0.42), (0, 1.22, 0.44)], fins, thick=0.03, n=5, m=2)
    c.tube([(0.1 * math.cos(t), 0.55 + 0.06 * math.sin(t), -0.62) for t in np.linspace(0, TAU, 9)], 0.035, "#e07a4a", 5, cap=False)
    return sunk(_eyes(c, 0.34, 0.82, -0.36, 0.15), -2)


def crab(r=0.5, colour="#ff6a3a"):
    """A crab that shows its face; it walks sideways."""
    c, light = Clay().put(crab_limbs(r, colour, r * 0.62, 3, 0.02)), "#ffd9b0"
    c.ball((0, r * 0.5, 0), (r * 1.05, r * 0.42, r * 0.8), colour, 3, gloss=0.5).ball((0, r * 0.36, -r * 0.1), (r * 0.98, r * 0.3, r * 0.74), light, 2)
    for x, z, q in ((-0.5, 0.2, 0.13), (0.5, 0.2, 0.13), (0, 0.36, 0.16), (-0.24, -0.06, 0.1), (0.24, -0.06, 0.1)):
        c.ball((r * x, r * (0.5 + 0.42 * math.sqrt(1 - (x / 1.05) ** 2 - (z / 0.8) ** 2)), r * z), (r * q, r * 0.05, r * q), light, 2)
    for s in (-1, 1):
        c.tube([(s * r * 0.28, r * 0.6, -r * 0.6), (s * r * 0.32, r * 1.0, -r * 0.75)], r * 0.07, colour, 5)
    return sunk(c.put(eyes(r * 0.2, r * 0.64), (0, r * 0.9, -r * 0.76)), -3)


def bubbles():
    """A loose string of them."""
    c, rnd, y = Clay(), random.Random(0), 0.0
    for _ in range(7):
        r = rnd.uniform(0.09, 0.24)
        p = np.array([rnd.uniform(-0.3, 0.3), y + r, rnd.uniform(-0.3, 0.3)])
        c.ball(p, r, "#c9f0f4", 2, gloss=1.0).ball(p + np.array([0.1, 0.8, -0.45]) * r, r * 0.3, "#ffffff", 1, gloss=1.0)
        y += r * 2 + rnd.uniform(0.15, 0.4)
    return c


SHOALS = "butterflyfish", "clownfish", "fusilier", "anthias", "gramma"
JELLIES = {"pink": ("#ff86b8", "#ffd9ea", 0.8), "violet": ("#b98cff", "#ece0ff", 0.6), "peach": ("#ffa27a", "#ffe6c8", 0.7)}
SCENERY = {
    "whale shark": whale_shark, "whale shark tail": whale_shark_tail, "manta": manta, "manta wing e": lambda: manta_wing(1), "manta wing w": lambda: manta_wing(-1),
    "turtle child": turtle_child, "turtle child flipper r": lambda: child_flipper(1), "turtle child flipper l": lambda: child_flipper(-1),
    **{f + small: lambda f=f, k=k: FISH[f](k) for f in SHOALS for small, k in (("", 1.1), (" small", 0.85))},
    **{f"jellyfish {k}": lambda j=j: jellyfish(*j) for k, j in JELLIES.items()}, **{f"jellyfish {k} arms": lambda j=j: jellyfish_arms(*j) for k, j in JELLIES.items()},
    "seahorse gold": lambda: seahorse("#ffa726", "#ffe9a8", "#ff7a4a"), "seahorse rose": lambda: seahorse("#ff7fa6", "#ffd3da", "#d070e0"),
    "puffer fish": puffer_fish, "crab": crab, "crab child": lambda: crab(0.26, "#ff9a4a"), "bubbles": bubbles,
}


# ---- how they move. Heights in ways count from the sea floor, those of what stays in its place from the kitchen's floor. All rounds are parts of two minutes: what meets whom repeats
def _weave(points, swing, every, back=0.0, start=0.0):
    """The closed way through points that weaves by swing to both sides every so many metres, as a fish does. back: metres it lags behind, for a tail; start: the share of the round where it begins."""
    way = np.array(motion.smooth(points, 1.0)[:-1])
    ahead = np.roll(way, -1, 0) - np.roll(way, 1, 0)
    ahead /= np.linalg.norm(ahead, axis=1, keepdims=True)
    run = np.cumsum(np.linalg.norm(way - np.roll(way, 1, 0), axis=1)) / every
    aside = swing * np.sin(TAU * run * round(run[-1]) / run[-1])
    way += np.stack([ahead[:, 2], 0 * run, -ahead[:, 0]], 1) * aside[:, None] - ahead * back
    way = np.roll(way, -round(start * len(way)), 0)
    return [tuple(map(float, p)) for p in (*way, way[0])]


def _shoal(fish, seconds, points, seed, start=0.0):
    """Seven fish, one amid six others that swim higher and lower in turn, each on its own way beside that through points."""
    rnd = random.Random(seed)
    for i in range(7):
        a, r = (i + 0.5) * TAU / 6, 1.15 * (i > 0)
        way = [(x + r * math.cos(a) + rnd.uniform(-0.06, 0.06), y + (i > 0) * 0.3 * (-1) ** i + rnd.uniform(-0.06, 0.06), z + r * math.sin(a) + rnd.uniform(-0.06, 0.06)) for x, y, z in points[:-1]]
        yield f"{fish} {i}", _weave([*way, way[0]], 0.07, 3.0, start=start), seconds, [fish if i % 3 else fish + " small"]


def _flight(points, n):
    """The places and turns of an animal on a closed way: it looks where it goes, up and down too, and leans into the curves."""
    way = np.array(motion.smooth(points, 0.2))
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(way, axis=0), axis=1))]
    p = np.stack([np.interp(np.linspace(0, run[-1], n, endpoint=False), run, way[:, k]) for k in range(3)], 1)
    d = np.roll(p, -1, 0) - np.roll(p, 1, 0)
    yaw = np.degrees(np.unwrap(np.arctan2(d[:, 0], d[:, 2]))) + 180
    lean = 3 * ((np.roll(yaw, -1) - np.roll(yaw, 1) + 180) % 360 - 180)
    for _ in range(4):
        lean = (np.roll(lean, 1) + 2 * lean + np.roll(lean, -1)) / 4
    pitch = np.degrees(np.arctan2(d[:, 1], np.hypot(d[:, 0], d[:, 2])))
    return np.column_stack([p, pitch, yaw, np.clip(lean, -16, 16)]).tolist()


def hung(keys, hinge, turn):
    """The places and turns of a limb that hangs at hinge on a body with these keys, turned against it by turn(share of the round) -> (pitch, yaw, roll)."""
    out = []
    for i, (x, y, z, pitch, yaw, roll) in enumerate(keys):
        body = rot(yaw, pitch, roll)
        p, w, r = turn(i / len(keys))
        m = body @ rot(w, p, r)
        angles = [math.degrees(a) for a in (math.asin(-m[1, 2]), math.atan2(m[0, 2], m[2, 2]), math.atan2(m[1, 0], m[1, 1]))]
        if out:
            angles[1] = out[-1][4] + (angles[1] - out[-1][4] + 180) % 360 - 180
        out.append([*(body @ hinge + (x, y, z)), *angles])
    return out


def _gliding(points, seconds, beats):
    """A manta on its round: its body and its beating wings."""
    keys = _flight(points, 140)
    yield "manta", seconds, 0.0, keys
    for s, wing in (1, "manta wing e"), (-1, "manta wing w"):
        yield wing, seconds, 0.0, hung(keys, (0, 0.32, 0), lambda q: (0, 0, s * (6 + 17 * math.sin(TAU * beats * q))))


def _paddling(x, y, z, strokes, late=0.0):
    """A child of the turtle that keeps up with her: now it falls back a little, now it hurries on."""
    keys = [[x + 0.7 * math.sin(TAU * q), y + 0.22 * math.sin(2 * TAU * q + 1), z + 0.2 * math.cos(TAU * q), 8 * math.cos(2 * TAU * q + 1), -90 + 9 * math.sin(TAU * q + 0.6), 5 * math.sin(2 * TAU * q)] for q in np.arange(72) / 72]
    yield "turtle child", 24, late, keys
    for s, limb in (1, "turtle child flipper r"), (-1, "turtle child flipper l"):
        yield limb, 24, late, hung(keys, (s * 0.42, 0.2, -0.35), lambda q: (0, s * 22 * math.sin(TAU * strokes * q), s * 26 * math.cos(TAU * strokes * q)))


def _pulsing(kind, x, y, z, seconds, beats, late, rise):
    """A jellyfish that rises and sinks, its arms a little behind."""
    height = lambda q: y + rise * math.sin(TAU * q) + 0.13 * math.sin(TAU * beats * q)
    for part, lag in (kind, 0.0), (kind + " arms", 0.02):
        yield part, seconds, late, [[x + 0.3 * math.sin(TAU * (q - lag)), height(q - lag), z + 0.3 * math.cos(TAU * (q - lag)), 5 * math.sin(TAU * (q - 2 * lag)), 0, 5 * math.cos(TAU * (q - 2 * lag))] for q in np.arange(72) / 72]


def _scuttling(kind, x, z, late):
    """A crab that runs sideways to the right, waits, runs back and waits again."""
    keys = []
    for q in np.arange(120) / 120:
        there, back = (np.interp(q, (t, t + 0.35), (0, math.pi)) for t in (0, 0.5))
        step = math.sin(TAU * 28 * q) if q % 0.5 < 0.35 else 0
        keys.append([x + 1.3 * (math.cos(back) - math.cos(there)), SEA + 0.05 + 0.04 * abs(step), z, 0, 0, 4 * step])
    return kind, 24, late, keys


SHARK_WAY = [(-38, 1.6, -4), (-33, 1.8, -1.2), (-27, 1.85, -0.4), (-22, 1.7, -0.3), (-17, 1.25, -0.1), (-10, 0.9, 0.6), (0, 0.9, 2.6), (8, 0.9, 1.6), (12.5, 1.1, -3.2), (10.5, 1.4, -8.6), (4.5, 1.45, -10.7), (-1.5, 1.4, -10.8), (-7.5, 1.2, -9), (-11, 1.0, -5),
             (-13.5, 1.0, -1.9), (-17.5, 1.3, -0.5), (-22, 1.7, -0.4), (-27, 1.85, -0.3), (-32, 1.8, 0.2), (-39, 1.6, 3), (-45, 1.5, 3), (-48, 1.5, -1), (-44.5, 1.5, -4.6), (-38, 1.6, -4)]
SWIM = [  # the starts keep the shoals out of the whale shark's way
    ("way of the whale shark", SHARK_WAY, 120, ["whale shark"]), ("way of its tail", _weave(SHARK_WAY, 0.2, 5.0, 1.7), 120, ["whale shark tail"]),
    *_shoal("butterflyfish", 40, [(-13, 2.8, 4.2), (-18, 2.6, 4.4), (-22.4, 2.5, 4.5), (-23.4, 2.5, 3.4), (-19.5, 2.5, 2.3), (-13, 2.8, 2.4), (-11, 2.9, 3.4), (-13, 2.8, 4.2)], 1, 0.95),
    *_shoal("clownfish", 15, [(20, 2.3, -8.1), (20.5, 2.4, -9.2), (21.7, 2.4, -9.1), (22.2, 2.3, -7.9), (21.1, 2.3, -7), (20, 2.3, -8.1)], 2),
    *_shoal("fusilier", 60, [(-13.5, 1.8, -7.2), (-10.5, 1.8, -8.2), (-7.5, 1.8, -10.2), (-4, 1.8, -11), (-1, 1.8, -10.8), (1, 1.9, -9), (1.2, 2.3, -5.5), (0.5, 2.5, -2), (-2, 2.5, -0.9), (-5, 2.5, -2), (-9, 2.4, -3.6), (-13, 2.0, -5.4), (-13.5, 1.8, -7.2)], 3, 0.5),
    *_shoal("anthias", 60, [(9, 2.4, 5), (13.5, 2.5, 7), (15.8, 2.6, 9.6), (12.8, 2.7, 12.4), (10, 2.7, 15), (5.5, 2.6, 15.8), (0, 2.6, 15.8), (-4, 2.5, 12.5), (-1, 2.4, 7.5), (4, 2.4, 5), (9, 2.4, 5)], 4),
    *_shoal("gramma", 40, [(-14.8, 3.0, -5.6), (-15.4, 3.35, -8), (-17.4, 3.5, -9.9), (-21, 3.5, -10.6), (-24.6, 3.5, -10.3), (-27.4, 3.5, -8.2), (-27.4, 3.5, -4.9), (-24.6, 3.4, -2.3), (-19, 3.3, -1.9), (-15.4, 3.2, -2.4), (-14.2, 3.0, -4.2), (-14.8, 3.0, -5.6)], 5, 0.93),
    ("way of the puffer fish", _weave([(4.4, 1.4, -5.8), (4.3, 1.4, -8.2), (5, 1.4, -10.4), (6.6, 1.5, -11), (8.5, 1.6, -10.8), (9, 1.5, -9.2), (7.8, 1.4, -7), (6, 1.4, -5.2), (4.4, 1.4, -5.8)], 0.05, 3), 60, ["puffer fish"]),
    *[(f"bubbles {i}", [(x, -3.2, z), (x, 9, z)], 15, ["bubbles"] * 2) for i, (x, z) in enumerate(((24.3, 1.8), (-1.4, 23.5)))],
]
SWAY = [
    # round the turtle's neck: past the palace, under her chin and out over the corals. The round begins out of sight, for there the yaw jumps by a whole turn
    *_gliding([(29.5, -2.4, 2.6), (25.5, -2.5, 4.9), (21.5, -2.7, 5.2), (18.2, -3.5, 4.2), (16.3, -4.25, 1.2), (16.4, -4.25, -1.6), (18.2, -3.4, -4.3), (21.5, -2.2, -5.5), (25.5, -1.7, -5.3), (29.5, -1.9, -3.2), (30.8, -2.2, -0.2), (29.5, -2.4, 2.6)], 40, 9),
    # over the kelp forest, always in sight, so an eight: its turns cancel out
    *_gliding([(-6.2, 0.3, 15.3), (-2, 0.3, 13.5), (1.6, 0.3, 13.3), (3.2, 0.3, 15.2), (1.4, 0.3, 17.2), (-2, 0.3, 17), (-6.2, 0.3, 15.3), (-10.4, 0.3, 13.5), (-13.4, 0.3, 13.3), (-14.9, 0.3, 15.2), (-13.4, 0.3, 17.2), (-10.4, 0.3, 17), (-6.2, 0.3, 15.3)], 60, 13),
    *_paddling(-21.5, -1.5, 5.0, 7), *_paddling(-22.0, -1.5, 1.6, 8, 0.4), *_paddling(-11.9, -3.0, -11.2, 7, 0.7),
    *_pulsing("jellyfish pink", 15.7, -1.1, 14.6, 24, 9, 0.0, 0.7), *_pulsing("jellyfish peach", 14.5, -2.4, 18.6, 20, 9, 0.4, 0.8), *_pulsing("jellyfish violet", -18.6, -0.6, 7.3, 24, 8, 0.6, 0.5),
    ("seahorse gold", 6.0, 0.0, motion.swing((16.2, -4.6, -8.6), move=(0.1, 0.25, 0), turn=(0, 6, 4), rest=(0, -90, -30), late=0.2)),
    ("seahorse rose", 6.0, 0.15, motion.swing((17.75, -4.6, -8.6), move=(0.1, 0.25, 0), turn=(0, 6, 4), rest=(0, 90, 30), late=0.2)),
    _scuttling("crab", -5.3, -10.2, 0.0), *[_scuttling("crab child", -7.2 - 1.3 * i, -10.3 - 0.15 * i, 0.985 - 0.015 * i) for i in range(2)],
]
