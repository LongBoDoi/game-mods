"""What travels through Lantern Festival: the lantern dragon on its round and a procession of paper carps, what floats down the two rivers, and the swimmers.
Fronts point to -z. No daylight comes down here, so what shines has its light and shade painted on: bright where it looks up to the players, deep below."""
import math
import random

import numpy as np
from PIL import Image

from lvgen import motion
from lvgen.scenery import lights, trench
from lvgen.clay import GLOW, TAU, Clay, Painted, curve, mix, rgb
from lvgen.scenery.lampfolk import lampling, round_lantern
from lvgen.dishes.looks_turtleback import eyes
from lvgen.scenery.swimmers import _body, _eyes, _weave

PAPER = "#4a0a3a", "#a30f45", "#dc1f48", "#ff4f55", "#ffc08a"  # crimson paper with a lamp behind it, from its shade to its heart: orange would melt into the river of fire
JADE = "#0c78a6", "#22bfe2", "#7df2fb", "#ecffff"  # fins of sea light
GOLD = "#a85a12", "#e8931c", "#ffc93c", "#fff0a8"
CREAM = "#ff9a5a", "#ffd8a8", "#ffffff"


# ---- light and shade
def _ramp(tones, k, steps=10):
    """The colours between these tones, k from 0 (the first) to 1 (the last); in steps, to save colours."""
    k = np.round(np.clip(k, 0, 1) * steps) / steps
    return np.stack([np.interp(k, np.linspace(0, 1, len(tones)), [rgb(t)[i] for t in tones]) for i in range(3)], -1)


def _shining(c, colours):
    """The same shape, all of it shining in these colours, one for each triangle."""
    p, n, _, _ = c.arrays()
    out = Clay()
    out.p, out.n, out.c, out.g = [p], [n], [colours], [np.full(len(p), GLOW)]
    return out


def _up(c):
    """How far each triangle looks up: 1 to the players, 0 to the ground."""
    return 0.5 + 0.5 * c.arrays()[1].mean(1)[:, 1]


def _paper(c, tones):
    """The same shape with a lamp in it: from the last tone where it looks up down to the first where it looks to the ground."""
    return _shining(c, _ramp(tones, 1.16 * _up(c) - 0.16))


def _grown(c, tones):
    """The same shape; its grey says how far along these tones it is, and what looks to the ground stays behind."""
    return _shining(c, _ramp(tones, c.arrays()[2][:, 0] * np.clip(0.33 + 0.74 * _up(c), 0.4, 1)))


def _hide(c, keys, coats, n=14, around=12):
    """Adds a smooth shining body, see _body(). coats: [(z, its tones from the belly to the back)], each from that z on. Returns at(z, a) of _body()."""
    raw = Clay()
    at = _body(raw, keys, [(z, (np.full(3, float(i)),) * 3) for i, (z, _) in enumerate(coats)], n, around)
    c.put(_shining(raw, sum((raw.arrays()[2][:, :1] == i) * _ramp(tones, _up(raw)) for i, (_, tones) in enumerate(coats))))
    return at


def _flame(path, r, tones, n=7, m=7, foot=0.3):
    """A soft flame or fin along a curved line: thick near its foot, running out to a point, from the first tone to the last."""
    t = np.linspace(0, 1, m)
    fat = r * np.maximum(np.sin(math.pi * (foot + (1 - foot) * t)), 0.02) ** 0.85
    return _grown(Clay().tube(curve(path, m), fat, np.tile(t[:-1, None] * 1.15, 3), n, cap=False), tones)


def _petal(long, wide, tones, curl=0.25, thick=0.3, n=6, m=6):
    """A petal, leaf or fin that grows along +z, soft and flat, its tip bent up by curl."""
    t = np.linspace(0, 1, m)
    path = np.stack([0 * t, long * curl / thick * t ** 2, long * t], 1)
    fat = wide / 2 * np.maximum(np.sin(math.pi * (0.18 + 0.82 * t)), 0.02) ** 0.8
    return _grown(Clay().put(Clay().tube(path, fat, np.tile(t[:-1, None] * 1.2, 3), n, cap=False), scale=(1, thick, 1)), tones)


# ---- the lantern dragon
def _segment(front, back, high=(0.6, 0.6), legs=0):
    """A lantern of its body, front and back: how thick it is there and how high its middle lies. A golden rim, two flames on its back and one at each side. legs: 1 for the front ones, -1 for the hind ones."""
    c, gores = Clay(), 8
    z = 0.8 * np.array((-1, -0.92, -0.82, -0.7, -0.57, -0.42, -0.26, -0.09, 0.09, 0.26, 0.42, 0.57, 0.7, 0.82, 0.92, 1))
    r = np.interp(z, (-0.8, 0.8), (front, back)) * (1 - np.abs(z / 0.86) ** 2.3) ** 0.435
    y0 = lambda w: np.interp(w, (-0.7, 0.7), high)
    share = np.array([(i + q) / gores for i in range(gores) for q in (-0.07, 0.07, 0.36, 0.64)])
    a, bulge = math.pi / 2 - share * TAU, 1 + 0.06 * np.sin(math.pi * (share * gores % 1)) ** 0.6
    pts = np.stack([np.cos(a)[:, None] * r * bulge[:, None], y0(z) + np.sin(a)[:, None] * r * bulge[:, None], np.tile(z, (len(a), 1))], 2)
    body = Clay().grid(pts, "#ffffff", wrap_u=True)
    p, n = (q.mean(1).reshape(2, -1, 3).mean(0) for q in body.arrays()[:2])  # of a cell: both its triangles get one colour
    rib = np.repeat(np.array((0.52, 0.96, 1.0, 0.96))[np.arange(len(a)) % 4], len(z) - 1)
    near = (0.6 + 0.46 * n[:, 1]) * (1 - 0.78 * np.abs(p[:, 2] / 0.8) ** 1.7) * rib
    c.put(_shining(body, np.tile(_ramp(PAPER, near, 20), (2, 1))))
    ring = 0.81 * front
    c.put(_paper(Clay().tube([(ring * math.cos(b), y0(-0.68) + ring * math.sin(b), -0.68) for b in np.linspace(0, TAU, 19)], 0.065, GOLD[2], 6, cap=False), GOLD))
    for w, k in (-0.36, 1.45), (0.3, 1.1):
        h = float(y0(w) + np.interp(w, z, r)) - 0.05
        c.put(_flame([(0, h, w), (0, h + 0.2 * k, w + 0.05), (0, h + 0.33 * k, w + 0.2), (0, h + 0.36 * k, w + 0.45)], 0.11 * k, JADE))
    for s in (-1, 1):
        w, h = float(np.interp(0.4, z, r)), float(y0(0.4))
        c.put(_flame([(s * w * 0.9, h - 0.02, 0.3), (s * (w + 0.04), h - 0.03, 0.5), (s * (w + 0.07), h, 0.72), (s * (w + 0.03), h + 0.05, 0.95)], 0.085, JADE))
        if legs:
            paw = np.array((s * 0.64, 0.18, -0.32 * legs))
            c.put(_paper(Clay().tube(curve([(s * 0.4, 0.42, 0.0), (s * 0.6, 0.34, 0.06 * legs), paw], 6), [0.2, 0.19, 0.16, 0.12, 0.1, 0.1], PAPER[2], 8), PAPER)).put(_paper(Clay().ball(paw, (0.15, 0.11, 0.15), GOLD[2], 2), GOLD))
            for b in (-0.7, 0, 0.7):
                d = np.array((s * 0.1 + 0.7 * math.sin(b), 0, -math.cos(b))) * 0.115
                c.put(_flame([paw + d, paw + d * 1.7 + (0, 0.03, 0), paw + d * 2.4 + (0, 0.0, 0), paw + d * 2.9 - (0, 0.06, 0)], 0.045, GOLD, 6, 5))
    return c


def dragon_head():
    """Its friendly head: a paper lantern with golden horns, brows and whiskers in a mane of sea light."""
    c = Clay()
    at = _hide(c, [(-1.0, 0.72, 0, 0), (-0.97, 0.72, 0.26, 0.13), (-0.84, 0.74, 0.39, 0.24), (-0.66, 0.76, 0.37, 0.24), (-0.46, 0.84, 0.42, 0.33), (-0.16, 0.95, 0.54, 0.47), (0.14, 0.98, 0.58, 0.52), (0.42, 0.94, 0.52, 0.47), (0.7, 0.85, 0.36, 0.36), (0.78, 0.84, 0, 0)],
               [(-9, ("#8a1038", "#ff5a5a", "#ffa088")), (-0.64, ("#4a0a3a", "#d81f48", "#ff5562"))], 20, 20)
    _hide(c, [(-1.1, 0.44, 0, 0), (-1.07, 0.45, 0.25, 0.08), (-0.9, 0.44, 0.39, 0.13), (-0.5, 0.46, 0.42, 0.17), (0.0, 0.55, 0.44, 0.22), (0.35, 0.62, 0.34, 0.2), (0.42, 0.62, 0, 0)], [(-9, ("#b8602a", "#ffd68a", "#fff0c4"))], 14, 14)
    c.ball((0, 0.55, -0.92), (0.33, 0.06, 0.16), "#7a1420", 2)
    for s in (-1, 1):
        p, _ = at(-0.82, math.pi / 2 - s * 0.6)  # a nostril
        c.put(_paper(Clay().ball(p, (0.13, 0.1, 0.13), GOLD[2], 3), GOLD)).ball(p + (0.01 * s, 0.07, -0.05), (0.06, 0.05, 0.06), "#7a1420", 2)
        brow = [(s * 0.1, 1.34, -0.2), (s * 0.19, 1.52, -0.12), (s * 0.36, 1.56, -0.1), (s * 0.52, 1.42, -0.12), (s * 0.68, 1.46, 0.06)]
        c.put(_flame(brow, 0.085, GOLD, m=10, foot=0.12))
        c.ball((s * 0.43, 0.86, -0.42), (0.12, 0.1, 0.12), "#ff9a7a", 2, gloss=GLOW)  # a rosy cheek
        horn = curve([(s * 0.24, 1.42, 0.16), (s * 0.36, 1.7, 0.3), (s * 0.48, 1.94, 0.6), (s * 0.44, 2.1, 0.98)], 9)
        c.put(_paper(Clay().tube(horn, np.linspace(0.115, 0.03, 9), GOLD[2], 8), GOLD))
        c.put(_paper(Clay().tube(curve([horn[4], horn[4] + (s * 0.1, 0.18, -0.02), horn[4] + (s * 0.16, 0.38, 0.1)], 5), np.linspace(0.075, 0.02, 5), GOLD[2], 7), GOLD))
        way = curve([(s * 0.34, 0.64, -0.86), (s * 0.56, 0.66, -0.88), (s * 0.68, 0.76, -0.62), (s * 0.62, 0.86, -0.3), (s * 0.7, 1.0, 0.05)], 12)  # a whisker with a lamp at its tip
        c.put(_paper(Clay().tube(way, np.linspace(0.05, 0.025, 12), GOLD[2], 6), GOLD)).ball(way[-1], 0.075, lights.SEA[1], 2, gloss=GLOW)
    c.put(eyes(0.21, 0.58), (0, 1.08, -0.3), pitch=-6)
    c.put(_paper(Clay().ball((0, 1.5, 0.02), (0.12, 0.1, 0.12), GOLD[2], 3), lights.GOLD))
    for count, size, back, tones in ((13, 1.12, 0.4, ("#0c3f86", "#1c74cc", "#4fb4ff", "#c8ecff")), (10, 0.9, 0.24, JADE)):
        for i, turn in enumerate(np.radians(np.linspace(-34, 214, count))):
            out = np.array((math.cos(turn), math.sin(turn), 0.0))
            k = size * (1.0 + 0.2 * math.sin(turn) + 0.08 * (-1) ** i)
            foot = np.array((0, 0.96, back)) + out * 0.42
            c.put(_flame([foot, foot + out * 0.17 + (0, 0, 0.12), foot + out * 0.25 * k + (0, 0.02, 0.38 * k), foot + out * 0.2 * k + (0, 0.1, 0.72 * k)], 0.13, tones))
    return c


def dragon_tail():
    """The last lantern of the dragon runs out into a plume."""
    c = Clay().put(_segment(0.32, 0.2, (0.6, 0.74)))
    for i, turn in enumerate(np.linspace(-1, 1, 7)):
        c.put(_flame([(0.1 * turn, 0.74, 0.55), (0.3 * turn, 0.8 + 0.04 * (i % 2), 0.95), (0.5 * turn, 0.92, 1.35), (0.42 * turn, 1.1, 1.95 - 0.35 * abs(turn))], 0.13, JADE))
    return c


def pearl():
    """The pearl of light that leads the dragon, in a wreath of small flames."""
    c = _paper(Clay().ball((0, 0.7, 0), 0.34, "#ffffff", 3), ("#5a7cff", "#8ad4ff", "#e8ffff", "#ffffff"))
    for i in range(6):
        a = i * TAU / 6
        p = lambda r, q, y: (r * math.cos(a + q), 0.7 + y, r * math.sin(a + q))
        c.put(_flame([p(0.36, 0, -0.05), p(0.5, 0.25, 0), p(0.55, 0.62, 0.04), p(0.66, 0.95, 0.12)], 0.085, lights.GOLD))
    return c


def star_trail(count, size, seed):
    """Little stars that the dragon's tail leaves behind."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(count):
        at = rnd.uniform(-0.55, 0.55), rnd.uniform(0.5, 1.2), ((i + 0.5) / count - 0.5) * 1.5
        c.put(lights.star(size * rnd.uniform(0.6, 1), size * 0.35, (lights.GOLD, lights.SEA, lights.GOLD)[i % 3]), at, yaw=rnd.uniform(0, 72), pitch=-25)
    return c


# ---- the procession
def carp(tones, patch, fins):
    """A paper carp, lit from inside: tones from its belly to its back, patches in a second colour, thin fins."""
    c, line, spot = Clay(), (mix(patch, "#3a1030", 0.35),) * 2, (mix(patch, "#3a1030", 0.3), patch, mix(patch, "#ffffff", 0.25))
    _hide(c, [(-0.62, 0.46, 0, 0), (-0.59, 0.46, 0.14, 0.11), (-0.44, 0.47, 0.25, 0.22), (-0.16, 0.48, 0.29, 0.28), (0.14, 0.47, 0.24, 0.25), (0.38, 0.46, 0.14, 0.16), (0.56, 0.46, 0.07, 0.11), (0.6, 0.46, 0, 0)],
          [(-9, spot), (-0.36, line), (-0.32, tones), (-0.12, spot), (0.1, line), (0.14, tones), (0.32, spot), (0.44, line), (0.48, tones)], 12, 16)
    _eyes(c, 0.19, 0.58, -0.44, 0.085)
    for s in (-1, 1):
        c.put(_petal(0.42, 0.26, fins), (s * 0.2, 0.36, -0.24), yaw=s * 48, pitch=8)
        c.put(_petal(0.24, 0.15, fins), (s * 0.15, 0.34, 0.2), yaw=s * 40, pitch=8)
        c.put(_petal(0.62, 0.3, fins, 0.12), (s * 0.02, 0.46, 0.5), yaw=s * 22, pitch=-10)
        c.tube(curve([(s * 0.1, 0.44, -0.58), (s * 0.2, 0.4, -0.7), (s * 0.3, 0.42, -0.72)], 5), [0.022, 0.02, 0.016, 0.012, 0.006], fins[-1], 5, GLOW, cap=False)
    return c.put(_flame([(0, 0.7, -0.22), (0, 0.88, -0.08), (0, 0.94, 0.12), (0, 0.86, 0.34)], 0.1, fins))


CARPS = {  # tones of belly, sides and back, patches, fins
    "carp gold": (("#d8601c", "#ffb52e", "#ffe07a"), "#f0401f", lights.FIRE), "carp pink": (("#e04a8c", "#ffb4d2", "#fff0f4"), "#ff4f9a", lights.PINK), "carp blue": (("#1f7cc8", "#8aeaff", "#e6ffff"), "#1f86e8", lights.SEA),
    "carp violet": (("#6a3ad8", "#cda6ff", "#f6eaff"), "#8a4dff", lights.VIOLET), "carp green": (("#38a048", "#b8ff86", "#f4ffd2"), "#38b04a", lights.LEAF), "carp white": (("#f08a4a", "#ffe0c0", "#ffffff"), "#ff6a2a", CREAM)}


# ---- what floats down the rivers
def lotus(tones, pad):
    """A lotus of paper with a small flame in its heart."""
    c = _paper(Clay().lathe([(0.52, 0), (0.6, 0.03), (0.56, 0.07), (0, 0.06)], pad, 12), (mix(pad, "#0a1a3a", 0.6), pad))
    for count, lean, long, wide, out, y in ((8, 20, 0.52, 0.34, 0.16, 0.06), (7, 48, 0.44, 0.3, 0.12, 0.09)):
        for i in range(count):
            a = (i + 0.5 * (count % 2)) * 360 / count
            c.put(_petal(long, wide, tones, 0.3, 0.32, n=5, m=5), (out * math.sin(math.radians(a)), y, out * math.cos(math.radians(a))), yaw=a, pitch=-lean)
    c.ball((0, 0.16, 0), (0.17, 0.1, 0.17), lights.GOLD[1], 2, gloss=GLOW)
    return c.put(lights.flame(0.42, 0.12, 1, back=10), (0, 0.2, 0))


def _fold(c, colour, out, *corners):
    """Adds a flat piece of folded paper that is seen from the side of out and shines."""
    c.add([[corners[0], p, q] for p, q in zip(corners[1:], corners[2:])], np.tile(np.asarray(out, float) / np.linalg.norm(out), (len(corners) - 2, 3, 1)), colour, GLOW)


def paper_boat(rim="#ff5a7a", sail=True, wide=0.42):
    """A folded paper boat with a coloured edge, lit by the candles that it carries before and behind its peak."""
    c, tip, foot = Clay(), 0.86, 0.5
    for s in (-1, 1):
        for e in (-1, 1):
            bow, side, keel, low = (0, 0.52, e * tip), (s * wide, 0.32, 0), (0, 0, e * foot), (s * 0.12, 0, 0)
            inside, floor, top = (s * wide * 0.8, 0.31, 0), (0, 0.1, e * foot * 0.8), (0, 0.5, e * tip * 0.84)
            _fold(c, "#8fb4d8", (s, -0.35, e * 0.5), bow, side, low, keel)
            _fold(c, rim, (s * 0.4, 1, 0), bow, side, inside, top)
            _fold(c, "#e88a34", (-s, 0.9, -e * 0.4), top, inside, floor)
            _fold(c, "#ffc85a", (-s, 1.4, -e * 0.4), inside, floor, (0, 0.1, 0))
            if sail:
                _fold(c, "#fffaf0" if s < 0 else "#f6d8b0", (s, 0.5, e * 0.4), (0, 0.98, 0), (s * 0.15, 0.1, 0), (0, 0.1, e * 0.26))
    for e in (-1, 1) if sail else ():
        c.put(lights.candle(0.2, 0.055, drips=0, size=1.5), (0, 0.1, e * 0.4))
    return c


def child_in_boat():
    """A lantern child that rides down the river in a paper boat."""
    lantern = Clay().put(round_lantern(2.2, lights.PINK, 0.95), roll=-8)
    child = lampling("#ffa050", "#fff0d0", "#e02c4a", lights.GOLD, (0.9, 0.3), (None, lantern))
    child = _shining(child, child.arrays()[2] * np.where(_up(child) < 0.45, 0.65, 1)[:, None])
    return Clay().put(paper_boat("#ffffff", False, 0.54), scale=1.4).put(child, (0, 0.33, 0.05), scale=0.72)


def _plate(c, x, z, r, seed, crack=True):
    """Adds a broken plate of cold crust, about r from its middle to its edge: dark stone, its edges and cracks glow."""
    rnd, rock = random.Random(seed), "#54383c"
    n = max(6, round(8 * r) + 2)
    rim = [(r * q * math.cos(a), r * q * math.sin(a)) for a, q in ((TAU * (i + rnd.uniform(-0.28, 0.28)) / n, rnd.uniform(0.78, 1.12)) for i in range(n))]
    ring = lambda k, y: np.array([(x + u * k, y, z + v * k) for u, v in rim + rim[:1]])
    grow = 0.05 / r
    for (k0, y0), (k1, y1), colour, gloss in (((1 + grow, 0.0), (1, 0.02), "#ffcf4a", GLOW), ((1, 0.02), (1 - 0.4 * grow, 0.12), "#ff6a1f", GLOW), ((1 - 0.4 * grow, 0.12), (1 - 2.2 * grow, 0.18), mix(rock, "#ff7a3a", 0.35), 0.2), ((1 - 2.2 * grow, 0.18), (0.5, 0.2), rock, 0.2), ((0.5, 0.2), (0.0, 0.21), mix(rock, "#8a6a70", 0.25), 0.2)):
        c.grid([ring(k0, y0), ring(k1, y1)], colour, gloss, normals=np.tile((0.0, 1.0, 0.0), (2, n + 1, 1)))
    for i in (0, n // 3, 2 * n // 3) if crack else ():  # three cracks that meet
        u, v = np.add(rim[i], rim[i + 1]) / 2
        w = rnd.uniform(-0.16, 0.16) * r
        way = curve([(x, 0.21, z), (x + u * 0.35 - v * w, 0.21, z + v * 0.35 + u * w), (x + u * 0.62 + v * w, 0.19, z + v * 0.62 - u * w), (x + u * 0.96, 0.14, z + v * 0.96)], 7)
        c.tube(way, np.linspace(0.022, 0.036, 7), ["#ff8a2a", "#ff8a2a", "#ff9a30", "#ffae38", "#ffc040", "#ffcf4a"], 5, GLOW, cap=False)


def crust(*plates):
    """Plates of cold crust that drift on the fire side by side: (x, z, r, seed)."""
    c = Clay()
    for x, z, r, seed in plates:
        _plate(c, x, z, r, seed, r > 0.5)
    return c


# ---- the swimmers
def lanternfish():
    """A small dark fish with rows of lights along its sides and a lamp on its nose."""
    c, blue = Clay(), ("#26328f", "#4a78f0", "#b4d0ff")
    at = _hide(c, [(-0.5, 0.26, 0, 0), (-0.47, 0.26, 0.1, 0.1), (-0.32, 0.27, 0.19, 0.2), (-0.08, 0.27, 0.2, 0.23), (0.18, 0.27, 0.12, 0.16), (0.36, 0.27, 0.05, 0.08), (0.4, 0.27, 0, 0)], [(-9, blue)], 11, 12)
    _eyes(c, 0.15, 0.37, -0.33, 0.095)
    for s in (-1, 1):
        for i in range(5):
            p, n = at(-0.16 + 0.12 * i, math.pi / 2 - s * 0.78)
            c.ball(p + n * 0.01, 0.045 - 0.004 * i, lights.GOLD[1], 1, gloss=GLOW)
        c.put(_petal(0.26, 0.15, blue), (s * 0.15, 0.24, -0.1), yaw=s * 50)
        c.put(_petal(0.34, 0.16, blue, 0.1), (0, 0.27, 0.34), yaw=s * 26)
    c.tube(curve([(0, 0.44, -0.36), (0, 0.56, -0.5), (0, 0.52, -0.64)], 5), 0.018, blue[2], 5, GLOW)
    return c.ball((0, 0.5, -0.66), 0.09, lights.GOLD[2], 2, gloss=GLOW)


def comb_jelly(tones, r):
    """A comb jelly: eight ribs of light that shimmer in all colours, a soft glowing heart, two long threads. Its glass bell is a picture of its own."""
    c, hues = Clay(), ("#ff5a8a", "#ffb040", "#f4ff70", "#5affa0", "#5ad8ff", "#8a7aff", "#ff7ae8")
    t = np.linspace(0.07, 0.9, 13)
    for i in range(8):
        a, out = (i + 0.5) * TAU / 8, np.sin(t * math.pi) ** 0.8
        path = r * np.stack([out * math.cos(a), 1.3 + 1.25 * np.cos(t * math.pi), out * math.sin(a)], 1)
        c.tube(path, r * 0.075 * np.sin(np.linspace(0.1, 0.96, 13) * math.pi) ** 0.5, [mix(hues[(k // 2 + 2 * i) % 7], "#ffffff", 0.3) for k in range(12)], 5, GLOW, cap=False)
    c.put(_paper(Clay().ball((0, 1.3 * r, 0), (r * 0.32, r * 0.75, r * 0.32), tones[1], 2), tones))
    for s in (-1, 1):
        way = r * curve([(s * 0.35, 0.6, 0), (s * 0.7, -0.3, 0.1), (s * 0.45, -1.0, -0.05), (s * 0.75, -1.65, 0.1)], 9)
        c.tube(way, r * np.linspace(0.05, 0.015, 9), tones[1], 5, GLOW, cap=False)
    return c


def bell(tones, r):
    """The glass bell of a comb jelly and the light round it: a see-through picture that leans towards the camera."""
    def paint(w=112):
        y, x = np.mgrid[0:w, 0:w] / (w - 1) * 2 - 1
        y, d = -y, np.hypot(x / 0.5, y / 0.57)
        inside, rim, heart = np.clip((1.03 - d) / 0.07, 0, 1), np.exp(-((d - 0.93) / 0.09) ** 2), np.exp(-(d / 0.55) ** 2)
        shine = np.exp(-(((x + 0.2) / 0.1) ** 2 + ((y - 0.3) / 0.09) ** 2))
        a = np.clip(inside * (0.24 + 0.14 * d ** 3 + 0.16 * heart) + rim * 0.5 + shine * 0.6 + (1 - inside) * 0.5 * np.clip(1.95 - d, 0, 1) ** 2, 0, 1) * np.clip((1 - np.maximum(abs(x), abs(y))) / 0.1, 0, 1)
        k = np.clip(rim + heart * 0.5, 0, 1)[..., None]
        hue = (rgb(tones[0]) * (1 - k) + rgb(tones[1]) * k) * (1 - shine[..., None]) + shine[..., None]
        return Image.fromarray((np.dstack([np.clip(hue, 0, 1), a]) * 255).astype(np.uint8), "RGBA")
    up, out, mid = np.array((0, 0.72, 0.69)), 2.05 * r, np.array((0, 1.3 * r, 0))
    c = Painted(paint, -out, mid[2] - out * up[2], out, mid[2] + out * up[2])
    a, b, d, e = (tuple(mid + np.array((x * out, 0, 0)) + up * y * out) for x, y in ((-1, -1), (-1, 1), (1, 1), (1, -1)))
    c.add([[a, b, d], [a, d, e]], np.tile((0.0, 0.69, -0.72), (2, 3, 1)), "#ffffff")
    return c


def chain_link(tones, bells=False):
    """A piece of a chain of lights as long as a house: a bright thread that hangs in bows from one glass bell to the next, with lamps on it. bells: the piece in front, whose many bells pull all the others."""
    c = Clay()
    glass = _paper(Clay().lathe([(0.26, 0.0), (0.28, 0.1), (0.2, 0.3), (0.08, 0.4), (0, 0.42)], tones[1], 9), tones)
    if bells:
        c.put(_paper(Clay().tube([(0, 1.1, -0.9), (0, 1.1, 0), (0, 1.2, 0.72)], 0.07, tones[1], 6), tones)).put(_paper(Clay().ball((0, 1.24, -1.12), (0.17, 0.17, 0.26), tones[1], 2), lights.PINK))
        for i in range(6):
            c.put(glass, ((-1) ** i * 0.05, 1.1, -0.85 + 0.27 * i), roll=-(-1) ** i * 74, pitch=-14)
        return c
    bow = lambda z: 1.2 - 0.32 * (1 - (z / 0.72) ** 2)
    c.put(_paper(Clay().tube([(0, bow(z), z) for z in np.linspace(-0.72, 0.72, 9)], 0.045, tones[1], 5, cap=False), tones))
    c.put(glass, (0, 1.12, -0.72), scale=0.75).put(_paper(Clay().ball((0, 1.06, -0.72), (0.13, 0.15, 0.13), tones[1], 2), tones[1:]))
    for z, long in (-0.36, 0.3), (0, 0.42), (0.36, 0.22):
        low = bow(z) - long
        c.tube([(0, bow(z), z), (0, low, z)], 0.02, tones[0], 4, GLOW, cap=False).put(_paper(Clay().ball((0, low, z), (0.085, 0.11, 0.085), tones[1], 1), tones[1:]))
    return c


EEL = "#38236e", "#6a42b4", "#b48af0"


def eel_head():
    """A gulper eel's head: a round soft pouch with a wide smile, small eyes far in front."""
    c = Clay()
    _hide(c, [(-0.95, 0.72, 0, 0), (-0.91, 0.72, 0.3, 0.09), (-0.68, 0.76, 0.56, 0.2), (-0.25, 0.78, 0.62, 0.32), (0.2, 0.74, 0.46, 0.34), (0.6, 0.68, 0.27, 0.26), (0.9, 0.66, 0.22, 0.22), (0.94, 0.66, 0, 0)], [(-9, EEL)], 16, 18)
    _hide(c, [(-1.04, 0.5, 0, 0), (-0.99, 0.5, 0.36, 0.1), (-0.7, 0.43, 0.64, 0.32), (-0.22, 0.4, 0.67, 0.4), (0.24, 0.48, 0.46, 0.34), (0.6, 0.62, 0.2, 0.2), (0.66, 0.62, 0, 0)], [(-9, ("#6a2a7a", "#d0589f", "#ff9ad0"))], 16, 18)
    for s in (-1, 1):
        for z, x in ((-0.35, 0.36), (0.0, 0.33), (0.35, 0.24), (0.68, 0.15)):  # its lights begin on the cheeks
            c.ball((s * x, 0.76 + 0.33 * math.cos(x * 1.6) - 0.05 * (z > 0.3) - 0.07 * (z > 0.6), z), 0.05, lights.PINK[1], 1, gloss=GLOW)
    return c.put(eyes(0.15, 0.4), (0, 0.83, -0.72), pitch=-14)


def eel_piece(front, back, lamp=False):
    """A piece of its long body, front and back: how thick it is there, with a soft fin and two lines of lights; the last one ends in a lamp."""
    long = 0.68
    z = np.linspace(-long, long, 8)
    r = np.interp(z, (-long, long), (front, back))
    c = _paper(Clay().tube(np.stack([0 * z, 0 * z + 0.66, z], 1), r, EEL[1], 12), EEL)
    c.put(_flame([(0, 0.66 + front * 0.8, -long), (0, 0.72 + front, -long * 0.3), (0, 0.74 + back, long * 0.5), (0, 0.66 + back, long * 1.1)], 0.075, lights.VIOLET, foot=0.1))
    for s in (-1, 1):
        for w in np.linspace(-long * 0.75, long * 0.75, 4):
            k = float(np.interp(w, z, r))
            c.ball((s * k * 0.8, 0.66 + k * 0.6, w), 0.045, lights.PINK[1], 1, gloss=GLOW)
    if lamp:
        c.put(_paper(Clay().ball((0, 0.68, long + 0.22), (0.25, 0.25, 0.32), "#ffffff", 3), lights.PINK)).put(_flame([(0, 0.7, long + 0.42), (0, 0.76, long + 0.62), (0, 0.9, long + 0.82)], 0.12, lights.PINK))
    return c


LAMPS = [(3.6, 1.2, 14.4, 4.5, lights.VIOLET[1], 0.8), (6.9, 1.4, 14.4, 3.8, lights.PINK[1], 0.7)]  # the comb jellies
SCENERY = {
    "dragon head": dragon_head, "dragon neck": lambda: _segment(0.5, 0.56, (0.86, 0.62)), "dragon lantern": lambda: _segment(0.56, 0.56), "dragon arms": lambda: _segment(0.56, 0.56, legs=1), "dragon legs": lambda: _segment(0.56, 0.56, legs=-1), "dragon tail": dragon_tail, "dragon pearl": pearl, "dragon stars": lambda: star_trail(9, 0.2, 1), "dragon stars far": lambda: star_trail(6, 0.14, 2),
    **{f"dragon lantern {i}": lambda a=a, b=b: _segment(a, b) for i, (a, b) in enumerate(((0.55, 0.5), (0.49, 0.44), (0.43, 0.38), (0.37, 0.32)), 2)},
    "halo of the dragon": lambda: lights.halo(2.1, "#ff4a5a", 0.55, (0, 0.6, 0), 0.28), "halo of the dragon head": lambda: lights.halo(2.6, "#ff6a5a", 0.5, (0, 0.9, 0), 0.42), "halo of the pearl": lambda: lights.halo(2.1, "#8ad4ff", 0.75, (0, 0.7, 0), 0.34),
    **{k: lambda v=v: Clay().put(carp(*v), scale=1.12) for k, v in CARPS.items()}, "halo warm": lambda: lights.halo(1.6, "#ffa850", 0.65, (0, 0.45, 0), 0.42), "halo cold": lambda: lights.halo(1.6, "#7ad0ff", 0.65, (0, 0.45, 0), 0.42), "halo pink": lambda: lights.halo(1.6, "#ff7ac0", 0.65, (0, 0.45, 0), 0.42),
    "lotus lantern": lambda: Clay().put(lotus(lights.PINK, "#1f7a5a"), scale=1.13), "lotus lantern white": lambda: Clay().put(lotus(CREAM, "#1f7a5a"), scale=1.13), "paper boat": lambda: Clay().put(paper_boat(), scale=1.2),
    "paper boat child": child_in_boat, "crust": lambda: crust((0, 0, 0.8, 1), (0.42, 1.0, 0.36, 2), (-0.36, -0.98, 0.3, 3)), "crust small": lambda: crust((0, 0, 0.55, 5), (-0.3, 0.76, 0.28, 6)), "fire lotus": lambda: Clay().put(lotus(lights.EMBER, "#6a2a2a"), scale=1.2),
    "festival lanternfish": lambda: Clay().put(lanternfish(), scale=1.25), "festival lanternfish small": lambda: Clay().put(lanternfish(), scale=1.0), "halo of the lanternfish": lambda: lights.halo(2.0, "#ffd070", 0.4, (0, 0.5, 0), 0.4), "comb jelly": lambda: comb_jelly(lights.VIOLET, 1.05), "comb jelly bell": lambda: bell(lights.VIOLET, 1.05), "comb jelly rose": lambda: comb_jelly(lights.PINK, 0.8), "comb jelly rose bell": lambda: bell(lights.PINK, 0.8),
    "chain of lights bells": lambda: chain_link(lights.SEA, True), "chain of lights blue": lambda: chain_link(lights.SEA), "chain of lights violet": lambda: chain_link(lights.VIOLET), "chain of lights pink": lambda: chain_link(lights.PINK),
    "gulper eel": eel_head, "gulper eel body": lambda: eel_piece(0.24, 0.2), "gulper eel back": lambda: eel_piece(0.2, 0.14), "gulper eel tail": lambda: eel_piece(0.14, 0.07, True), "halo of the gulper eel": lambda: lights.halo(1.7, "#ff7ac0", 0.7, (0, 0.68, 0.9), 0.3),
}


# ---- the ways. Heights count from the sea floor
def _down(way, late, end, start=99):
    """The way of what floats down a river from z = start on, swinging a little from bank to bank, then past the columns to its end. late: how far on in its swing it begins, 0 to 1."""
    line, turn = trench.along(way, 2.0)
    off = 0.3 * np.sin(TAU * (np.arange(len(line)) * 2.0 / 11 + late))
    pts = [(float(x + tz * o), 0.07, float(z - tx * o)) for (x, z), (tx, tz), o in zip(line, turn, off) if abs(x) > 15.5 and z < start]
    return [*pts, *((math.copysign(x, pts[-1][0]), 0.07, z) for x, z in ((14, -11.3), (12.2, -12.0), (10.4, -12.4))), *end]


def _train(count, *who, after=0):
    """Who follows whom on a way with room for count, the first one in front. after: how many places behind the first the first of them comes."""
    who = [None] * after + [*who]
    return (who + [None] * (count - len(who)))[::-1]


_strung = lambda colour, halo: [f"chain of lights {colour}", (f"chain of lights {colour}", "halo " + halo), *[f"chain of lights {colour}"] * 2]
_lit = ("dragon lantern", "halo of the dragon")
DRAGON = [("dragon pearl", "halo of the pearl"), None, ("dragon head", "halo of the dragon head"), "dragon neck", _lit, "dragon arms", *[_lit, "dragon lantern"] * 2, _lit, "dragon legs", _lit, "dragon lantern 2", ("dragon lantern 3", "halo of the dragon"), "dragon lantern 4", ("dragon lantern 5", "halo of the dragon"), "dragon tail", None, "dragon stars", "dragon stars far"]
CHAIN = [(16.8, 8.8, 17.8), (14.4, 6.2, 15.0), (11.6, 3.6, 13.5), (8, 2.8, 12.9), (3, 3.2, 12.8), (-2, 2.7, 12.9), (-6.5, 3.0, 12.9), (-11, 4.0, 13.2), (-14, 6.6, 15.2), (-14.5, 9.0, 18), (-9, 10, 24), (9, 10, 24), (15.5, 9.8, 22), (16.8, 8.8, 17.8)]
EELS = [(-21.5, 8.6, 17.5), (-17, 5.8, 14.6), (-11.5, 3.6, 13.3), (-5, 3.2, 12.9), (1, 3.4, 12.9), (7, 3.2, 12.9), (12.5, 3.6, 13.2), (17.5, 5.8, 14.8), (21.5, 8.6, 18), (17, 9, 29), (0, 9, 33), (-17, 9, 29), (-21.5, 8.6, 17.5)]
SHOAL = [(13.6, 4.1, 16.2), (14.0, 4.0, 15.9), (14.8, 4.1, 15.8), (15.6, 4.2, 15.9), (16.0, 4.3, 16.2), (15.6, 4.4, 16.5), (14.8, 4.4, 16.6), (14.0, 4.2, 16.5), (13.6, 4.1, 16.2)]  # east of the tickets, which hide the rest of the north
SINK = [(-8.4, 0.07, -12.85), (-4.4, 0.07, -13.0), (-2.4, 0.07, -12.7), (-1.1, 0.07, -12.0), (-0.75, -0.2, -11.75), (-0.7, -1.6, -11.7)]  # into the whirl
AWAY = [(7.5, 0.07, -12.8), (4.4, 0.07, -13.0), (2.0, 0.07, -13.6), (0.7, 0.07, -15.3), (-0.2, 0.07, -18.0), (0.3, 0.07, -21.0), (0.1, 0, -23.4), (0, -1.6, -25)]  # past it and on to the south, where they sink into the dark
SWIM = [
    ("way of the lantern dragon", trench.LANE, 120, _train(84, *DRAGON)),
    ("way of the carps", _weave(trench.LANE, 0.16, 6.0), 120, _train(84, *[q for kind, halo in zip(CARPS, ("warm", "pink", "cold", "pink", "cold", "warm")) for q in ((kind, "halo " + halo), None)], after=46)),
    ("way of the lotus lanterns", _down(trench.EAST, 0.55, AWAY), 180, [("lotus lantern", "halo pink"), None, ("lotus lantern white", "halo warm"), None, None, None] * 5),
    ("way of the paper boats", [(48.3, 0.07, 11.94), *[(x, 0.07, z) for x, z in trench.FAR_EAST[1:]], *_down(trench.EAST, 0.55, AWAY, 1)], 168, [None, ("paper boat", "halo warm"), None, None, None, ("paper boat child", "halo warm"), None, None] * 3 + [None, ("paper boat", "halo warm"), None, None]),  # too high for the bridge, they come from the side; as fast as the lotuses, always between two places of theirs
    ("way of the crust", _down(trench.WEST, 0.9, SINK), 162, ["crust", None, "fire lotus", None, "crust small", None] * 5),
    ("way of the chain of lights", _weave(CHAIN, 0.3, 7.0), 160, _train(59, "chain of lights bells", *_strung("blue", "cold"), *_strung("violet", "pink"), *_strung("pink", "pink")[:3])),
    ("way of the gulper eel", _weave(EELS, 0.28, 5.0), 160, _train(105, "gulper eel", "gulper eel body", "gulper eel back", ("gulper eel tail", "halo of the gulper eel"), after=60)),
    *[(f"way of lanternfish {i}", _weave([(x + a, y + b, z + 0.6 * d) for x, y, z in SHOAL], 0.1, 4.0), 15, [("festival lanternfish", "halo of the lanternfish") if i % 3 == 0 else "festival lanternfish small"]) for i, (a, b, d) in enumerate(((0, 0, 0), (1.8, 0.35, 0.6), (0.5, -0.3, 1.6), (-1.4, 0.3, 1.2), (-1.8, -0.1, -0.5), (-0.4, 0.4, -1.6), (1.4, -0.2, -1.2)))],
]
LEANING = "way of the chain of lights", "way of the gulper eel"  # their parts follow the slope of the way
SWAY = [(("comb jelly", "comb jelly bell"), 16, 0, motion.swing((3.6, -0.1, 14.5), (0.4, 0.35, 0.15), (4, 0, 5), late=0.2)), (("comb jelly rose", "comb jelly rose bell"), 13, 0.4, motion.swing((6.9, 0.35, 14.5), (0.3, 0.3, 0.15), (4, 0, 5), late=0.2))]
