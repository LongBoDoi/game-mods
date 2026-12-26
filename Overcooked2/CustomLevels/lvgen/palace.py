"""The palace of the merfolk in the north-east corner of the sea round Turtleback Reef, grown from shells, and its people.
What stands still is modelled where it stands: x and z are the level's, y counts from the sea floor."""
import math
import random

import numpy as np

from lvgen import motion
from lvgen.clay import TAU, Clay, mix, rgb
from lvgen.looks_turtleback import eyes
from lvgen.seaturtle import SEA, sunk

CREAM, PEACH, PINK, CORAL, LILAC, GOLD, PEARL, STONE = "#fff1dc", "#ffbf86", "#ff9aa8", "#ff6f5e", "#b48cff", "#ffb93a", "#fff1f4", "#7d74b8"
LIGHTS = GLEAM, GLOW, EMBER = "#fff2a6", "#ffd44f", "#ff9d3a"  # of windows and lanterns


def _seen(c, y=SEA):
    """Through the water, but what has one of the LIGHTS' colours shines: it keeps its colour and is lit as from above."""
    own = [q.copy() for q in c.c]
    sunk(c, y, most=0.24)
    for k, q in enumerate(own):
        lamp = np.any([np.abs(q - rgb(light)).sum(1) < 1e-6 for light in LIGHTS], axis=0)
        c.c[k] = np.round(np.where(lamp[:, None], q, c.c[k]) * 15) / 15  # so that few different colours are left
        n = c.n[k] + np.where(lamp, 9.0, 1.5)[:, None, None] * np.array((0, 1, 0))  # the sun comes from behind: the sides that the player sees would be dark
        c.n[k] = n / np.linalg.norm(n, axis=2, keepdims=True)
    return c


# ---- what the palace is made of
def _spun(at, n, rows, colours):
    """A closed smooth shape: at(angle, row) -> its point; the rows run from the bottom to the top. colours: one for each angle and row."""
    return Clay().grid([[at(TAU * i / n, k) for k in rows] for i in range(n)], np.array([[rgb(colours(i, j)) for j in range(len(rows) - 1)] for i in range(n)]), 0.35, wrap_u=True)


def _pearl(r, colour=PEARL):
    """A pearl round the origin, with its glint."""
    return Clay().ball((0, 0, 0), r, colour, 3 if r > 0.3 else 2, gloss=0.9).ball((-r * 0.3, r * 0.66, -r * 0.45), r * 0.32, "#ffffff", 1)


def _disc(c, r, y, z, colour):
    """A round spot of light that faces -z."""
    a = np.arange(25) * TAU / 24
    p = np.stack([r * np.cos(a), y + r * np.sin(a), 0 * a + z], 1)
    return c.add([[(0, y, z), p[i], p[i + 1]] for i in range(24)], np.tile((0, 0, -1), (24, 3, 1)), colour, 0.6)


def _window(r, frame):
    """A round window that swells out, with light behind it, facing -z."""
    c = Clay().tube([(r * math.cos(a), r * math.sin(a), 0) for a in np.linspace(0, TAU, 13)], r * 0.24, frame, 5, 0.5, cap=False)
    return c.put(Clay().lathe([(r, 0), (r * 0.85, r * 0.3), (r * 0.5, r * 0.5), (0, r * 0.58)], [EMBER, GLOW, GLEAM], 12), pitch=-90)


def _facing(a):
    """The yaw of what stands on a round wall at this angle and looks out."""
    return math.degrees(math.atan2(-math.cos(a), -math.sin(a)))


def _spire(r, h, shrink, whorls, low, high, seam, around, windows=()):
    """A shell that stands on its wide end and winds up to a pearl. shrink: the size of a whorl against the one below; around: corners of a turn; windows: (turns from the start, radius)."""
    size = lambda u: shrink ** max(u, -0.6)  # the first turn comes out of the ground
    at = lambda t, k: (r * size(t + k) * (1 + 0.2 * math.sin(math.pi * k ** 1.3) ** 0.8), h * (1 - size(t + k)))
    turns, across = np.arange(-around * 5 // 4, whorls * around + 1) / around, (0, 0.1, 0.27, 0.5, 0.75, 0.92, 1)
    tone = lambda t: mix(low, high, min(1, max(0, round(t / 2) * 2 / whorls)))
    shades = (seam, 0.6), (seam, 0.25), ("#ffffff", 0), ("#ffffff", 0.35), ("#ffffff", 0.2), (seam, 0.25)
    c = Clay().grid([[(q * math.cos(TAU * t), y, q * math.sin(TAU * t)) for q, y in (at(t, k) for k in across)] for t in turns], np.array([[mix(tone(t), *shade) for shade in shades] for t in turns[:-1]]), 0.4)
    for t, w in windows:
        q, y = at(t, 0.5)
        c.put(_window(w, seam), (q * math.cos(TAU * t), y, q * math.sin(TAU * t)), yaw=_facing(TAU * t), pitch=15)
    q, y = at(whorls + 1, 0)
    return c.put(_pearl(q * 1.6), (0, y + q * 0.7, 0))


def _parasol(r, h):
    """A roof like a limpet: its eight ribs run up to a golden knob."""
    rows = (0.8, -0.1), (1.0, -0.14), (1.0, 0.0), (0.72, 0.13), (0.45, 0.36), (0.2, 0.7), (0.05, 1.0)
    lobe = lambda a: abs(math.sin(4 * a)) ** 0.7

    def at(a, k):
        """The point at this angle in this row."""
        q = r * k[0] * (1 - 0.13 * k[0] ** 2 * (1 - lobe(a)))
        return q * math.cos(a), h * k[1] + 0.16 * r * k[0] ** 3 * lobe(a), q * math.sin(a)
    return _spun(at, 32, rows, lambda i, j: mix(mix(LILAC, "#6a35c0", 0.35 if i % 4 in (0, 3) else 0), "#ffffff", 0.08 * j)).put(_pearl(r * 0.17, GOLD), (0, h + r * 0.1, 0))


def _tower(r, h, windows):
    """A round tower that widens to its foot and under its roof. windows: (angle in degrees, height as a share)."""
    rows = (1.5, -0.1), (1.15, 0.12), (0.95, 0.4), (0.92, 0.8), (1.12, 0.97), (0.9, 1.02)
    c = _spun(lambda a, k: (r * k[0] * math.cos(a), h * k[1], r * k[0] * math.sin(a)), 16, rows, lambda i, j: (PEACH, mix(CREAM, PEACH, 0.4), CREAM, CREAM, GOLD)[j])
    for a, y in windows:
        a = math.radians(a)
        c.put(_window(r * 0.4, CORAL), (r * 0.95 * math.cos(a), h * y, r * 0.95 * math.sin(a)), yaw=_facing(a))
    return c.put(_parasol(r * 1.8, r * 2.3), (0, h * 0.98, 0))


def _scallop(r, hole, ribs=9, wide=1.95, deep=0.7, tones=(CORAL, PINK, CREAM)):
    """A scallop that stands upright and faces -z, its ribs like rays round a hole of this radius. wide: radians to each side; deep: how far it swells out; tones: from the hole to the edge."""
    b = np.array([(i + q) / ribs * 2 - 1 for i in range(ribs) for q in (0, 0.1, 0.3, 0.5, 0.7, 0.9)] + [1.0]) * wide
    v = np.linspace(0, 1, 9)

    def at(a, k, back=0):
        """The point at this angle, k of the way from the hole to the edge."""
        lobe = abs(math.sin(ribs * math.pi * (a / wide + 1) / 2)) ** 0.6
        q = hole + (r * (1 - 0.1 * (a / wide) ** 2) - hole) * k * (1 - 0.1 * k * k * (1 - lobe))
        return q * math.sin(a), q * math.cos(a), back * r - deep * math.sin(math.pi * min(1, 0.1 + 0.78 * k)) ** 0.8 - 0.06 * r * k * lobe
    inner, middle, outer = tones
    shades = [mix(inner, middle, k / 0.5) if k < 0.5 else mix(middle, outer, (k - 0.5) / 0.4) if k < 0.9 else rgb(outer) for k in v[1:]]
    c = Clay().grid([[at(a, k) for k in v] for a in b], np.array([[mix(q, "#d63a6a", 0.42 if i % 6 in (0, 5) else 0) for q in shades] for i in range(len(b) - 1)]), 0.4)
    c.grid([[at(a, k, 0.08) for k in v[::2]] for a in b[::-3]], mix(outer, "#d63a6a", 0.4), 0.2)
    return c.grid([[at(a, 1), at(a, 1, 0.08)] for a in b], outer, 0.3)


def _gate():
    """The gate: an open scallop, in its middle a round door full of light with pearls about it."""
    c = _scallop(3.7, 1.15)
    for a in np.radians(np.arange(-120, 121, 20)):
        c.put(_pearl(0.2), (1.25 * math.sin(a), 1.25 * math.cos(a), -0.42))
    for i, (r, colour) in enumerate(((1.3, EMBER), (1.05, GLOW), (0.72, GLEAM))):  # light all the way down a long hall
        _disc(c, r, r - 1.3, -0.3 - 0.02 * i, colour)
    return c


def _lantern():
    """A light in an open shell on a stem of coral."""
    c = Clay().tube([(0, -0.3, 0), (0.1, 0.6, 0.05), (0, 1.2, 0)], [0.17, 0.11, 0.14], CORAL, 6, 0.4)
    return c.put(_scallop(0.62, 0.1, 6, math.pi, -0.15, (CREAM, PINK, CORAL)), (0, 1.2, 0), pitch=70).put(_window(0.33, GOLD), (0, 1.37, -0.06), pitch=70)


def _terrace():
    """The flat rock under the palace, with round edges and sand on top."""
    sand = "#f3d79c"
    blob = lambda a: 1 + 0.06 * math.sin(3 * a) + 0.045 * math.sin(5 * a)
    rows = (1.12, -0.4), (1.1, 0.18), (1.05, 0.45), (0.99, 0.6), (0.9, 0.63), (0.5, 0.65), (0.0, 0.65)
    return _spun(lambda a, k: (5.3 * k[0] * blob(a) * math.cos(a), k[1], 4.8 * k[0] * blob(a) * math.sin(a)), 40, rows, lambda i, j: (STONE, STONE, mix(STONE, "#ffffff", 0.25), mix(sand, STONE, 0.35), sand, sand)[j])


def _boulder(c, x, z, r, h, seed):
    """One more round stone, h above the sea floor."""
    return c.ball((x, h * 0.25, z), (r, h * 0.75, r * 0.85), mix(STONE, "#ffffff", 0.12 * (seed % 3)), 3, 0.13, seed)


def _anemone(r, colour, tip):
    """An anemone: soft arms with light tips round its mouth."""
    c, rnd = Clay().ball((0, r * 0.2, 0), (r * 0.72, r * 0.5, r * 0.72), mix(colour, "#5a2a70", 0.3), 2), random.Random(0)
    for i in range(16):
        a, q = i * 2.4, math.sqrt((i + 0.5) / 16)
        out = np.array([math.cos(a), 0, math.sin(a)]) * r
        c.tube([out * 0.55 * q + (0, r * 0.4, 0), out * 0.85 * q + (0, r * (1.05 - 0.35 * q), 0), out * (1.15 * q + rnd.uniform(-0.05, 0.1)) + (0, r * (1.3 - 0.65 * q), 0)], [r * 0.13, r * 0.12, r * 0.1], colour, 5, cap=False)
        c.ball(out * (1.17 * q) + (0, r * (1.33 - 0.65 * q), 0), r * 0.15, tip, 1)
    return c


def _tree(h, colour, seed):
    """A coral like a little tree, its twigs spread to the left and right, with light tips."""
    c, rnd = Clay(), random.Random(seed)

    def grow(at, a, long, r, left):
        """A twig, and those that grow out of its end."""
        end = at + long * np.array([math.sin(a), math.cos(a), rnd.uniform(-0.2, 0.2)])
        c.tube([at, (at + end) / 2 + (0.06 * long * math.cos(a), 0, 0), end], [r, r * 0.86, r * 0.74], colour if left else mix(colour, "#ffffff", 0.35), 6, cap=False)
        if not left:
            c.ball(end, r * 0.95, mix(colour, "#ffffff", 0.6), 1)
        for k in (-1, 0, 1)[(left == 2):] if left else ():
            grow(end, a + 0.62 * k + rnd.uniform(-0.12, 0.12), long * rnd.uniform(0.62, 0.8), r * 0.72, left - 1)
    grow(np.array([0.0, -0.2, 0.0]), 0.0, h * 0.42, h * 0.075, 3)
    return c


def _cottage(roof, high):
    """The shell of a snail that somebody lives in, its door to -z."""
    c = _spire(1.15, 2.7, 0.62, 4, mix(roof, CREAM, 0.55), roof, high, 14, ((0.93, 0.26),))
    for r, colour in (0.62, high), (0.5, EMBER), (0.4, GLOW):
        _disc(c, r, r * 0.9 - 0.1, 0.6 * r - 1.67, colour)
    return c


def palace():
    """The palace itself on its rock."""
    c = Clay().put(_terrace(), (24.7, 0, 14.6))
    c.put(_spire(2.5, 7.6, 0.74, 7, "#ffecc0", "#ff9a5c", "#f0705a", 22, ((0.63, 0.42), (1.62, 0.4), (1.8, 0.4), (2.7, 0.33), (3.75, 0.27))), (24.6, 0.4, 16.6), roll=14)
    c.put(_spire(1.25, 6.6, 0.84, 9, "#ffd0d4", "#ff6f9c", "#e04a86", 16, ((1.72, 0.26), (3.7, 0.22), (5.7, 0.18))), (20.4, 0.4, 15.6), roll=11)
    for r, h, x, z, *windows in (1.0, 4.0, 27.6, 15.0, (250, 0.6), (200, 0.6)), (0.75, 2.5, 20.7, 11.9, (250, 0.62)), (0.75, 2.5, 27.3, 11.5, (250, 0.62)):
        c.put(_tower(r, h, windows), (x, 0.5, z), roll=11)
    c.put(_gate(), (24.0, 1.55, 11.6), yaw=14, pitch=42, roll=12)
    c.put(_scallop(3.4, 0.6, 8, 1.5, -0.25, ("#ffc95e", "#ffb0a8", CREAM)), (23.9, 1.0, 11.5), yaw=190, pitch=84)
    return _seen(c)


def garden():
    """What grows round the palace, the lanterns that lead from it to the turtle, and the shells of the village behind it."""
    c = Clay()
    for i, (x, z, r, h) in enumerate(((19.9, 10.0, 1.0, 0.8), (18.9, 13.4, 0.9, 1.0), (28.9, 10.4, 1.2, 1.1), (30.4, 13.4, 1.3, 1.5), (21.4, 19.0, 1.4, 1.1))):
        _boulder(c, x, z, r, h, i)
    for x, z, y, r, colour, tip in (19.3, 12.3, 0.75, 0.5, "#ff6fa0", "#ffe6c0"), (28.4, 9.9, 0.85, 0.6, "#ff7a6a", "#fff0c0"), (22.3, 17.6, 0.6, 0.6, "#c86be0", "#ffd6f4"):
        c.put(_anemone(r, colour, tip), (x, y, z))
    for x, z, y, h, colour in (18.9, 13.4, 0.8, 1.7, "#ff8a3c"), (29.6, 12.4, 0.8, 2.3, "#ff5f8f"), (22.3, 19.2, 0.4, 2.6, "#ffc23e"):
        c.put(_tree(h, colour, round(x)), (x, y, z), pitch=25)
    for x, z in ((26.4, 8.4), (24.6, 7.2), (22.5, 7.1), (21.4, 5.9)):
        c.put(_lantern(), (x, 0, z))
    for x, z, yaw, size, *colours in (20.2, 21.8, 40, 1.0, "#7fd8c8", "#2f8fa8"), (22.9, 24.4, 20, 1.15, "#ffb35a", "#e0603a"), (28.6, 20.6, 60, 1.2, "#ff9ab0", "#c0407a"):
        c.put(_cottage(*colours), (x, -0.15, z), yaw=yaw, scale=size, roll=8)
    return _seen(c)


def flag():
    """A pennant on a golden pole that flows to -x like everything in the current."""
    c = Clay().tube([(0, -0.3, 0), (0, 1.0, 0)], 0.05, GOLD, 5).ball((0, 1.05, 0), 0.1, GOLD, 1)
    u = np.linspace(0, 1, 9)
    pts = np.array([[(-1.7 * q, 0.68 + s * 0.3 * (1 - q) - 0.1 * q, 0.13 * math.sin(6 * q) * q ** 0.5) for s in (-1, 0, 1)] for q in u])
    for side in (pts, pts[::-1]):
        c.grid(side, CORAL, 0.3)
    return _seen(c, 0)


# ---- the people
def _along(d):
    """The yaw and pitch that turn +z into this direction."""
    x, y, z = np.asarray(d, float) / np.linalg.norm(d)
    return dict(yaw=math.degrees(math.atan2(x, z)), pitch=-math.degrees(math.asin(y)))


def _head(skin, hair, fin, style):
    """A head round the origin that looks to -z, with ears like fins. style: how the hair is worn."""
    c = Clay().ball((0, 0, 0), (0.27, 0.25, 0.25), skin, 3).put(eyes(0.085, 0.215), (0, -0.045, -0.185), pitch=-14).ball((0, -0.115, -0.215), (0.06, 0.04, 0.03), "#9c3445", 1)
    for k in (-1, 1):
        c.ball((k * 0.17, -0.085, -0.17), (0.055, 0.035, 0.03), mix(skin, "#ff5a6e", 0.45), 1)
        c.ball((k * 0.29, 0.02, 0.04), (0.035, 0.11, 0.09), fin, 1, yaw=k * 25, roll=-k * 18)
    dark = mix(hair, "#40205a", 0.18)

    def lock(at, by, thick):
        """A strand from at, swinging out by this much."""
        x, y, z = at
        c.tube([(x + by[0] * t + 0.05 * math.sin(5 * t), y + by[1] * t, z + by[2] * t + 0.05 * math.cos(6 * t)) for t in (0, 0.3, 0.6, 0.85, 1)], [thick * q for q in (0.8, 1, 0.9, 0.6, 0.12)], [hair, hair, dark, dark, dark], 6)
    if style != "bald":
        c.ball((0, 0.055, 0.045), (0.3, 0.27, 0.28), hair, 2).ball((0.07, 0.2, -0.15), (0.2, 0.09, 0.11), hair, 2, roll=-14).ball((-0.13, 0.18, -0.14), (0.12, 0.08, 0.1), dark, 1, roll=24)
    if style == "long":
        for x, y, z, w in ((-0.24, -0.62, 0.22, 0.11), (-0.1, -0.7, 0.42, 0.13), (0.1, -0.66, 0.46, 0.13), (0.26, -0.55, 0.26, 0.11)):
            lock((x * 0.75, 0.05, 0.12), (x, y, z), w)
    elif style == "bun":
        c.ball((0, 0.36, 0.12), (0.17, 0.15, 0.17), hair, 2)
    elif style == "spiky":
        for x, z in ((0, -0.08), (-0.13, 0.02), (0.13, 0.02), (0, 0.13)):
            lock((x, 0.2, z), (x * 0.8, 0.26, z + 0.12), 0.11)
    elif style == "pigtails":
        for k in (-1, 1):
            c.ball((k * 0.3, 0.1, 0.1), 0.075, GOLD, 1)
            lock((k * 0.3, 0.1, 0.1), (k * 0.3, -0.12, 0.4), 0.13)
    elif style == "curls":
        for i in range(9):
            a, y = i * 2.4, 0.3 - 0.045 * i
            c.ball((0.27 * math.cos(a) * (0.5 + 0.09 * i) ** 0.5, y, 0.12 + 0.2 * math.sin(a)), 0.15, (hair, dark)[i % 2], 2)
    elif style == "bald":  # but for the sides, and a beard down to the chest
        for x, y, z, *r in (-0.24, -0.02, 0.06, 0.13, 0.21, 0.18), (0.24, -0.02, 0.06, 0.13, 0.21, 0.18), (0, -0.24, -0.16, 0.22, 0.17, 0.13), (0, -0.44, -0.2, 0.17, 0.2, 0.1), (0, -0.64, -0.2, 0.09, 0.16, 0.07):
            c.ball((x, y, z), r, hair, 2)
        c.ball((0, -0.04, -0.27), 0.065, mix(skin, "#ff5a6e", 0.45), 2)
    return c


SITTING = (0, 0.02, 0.1), (0, 0.06, -0.2), (0.0, -0.02, -0.5), (0.03, -0.3, -0.72), (0.08, -0.56, -0.95)
UPRIGHT = (0, 0.1, 0), (0, -0.25, 0.04), (0.02, -0.6, 0.1), (0.05, -0.9, 0.0), (0.08, -1.02, -0.25)
FLAT = (0, 0, 0), (0, -0.06, 0.35), (0, 0.0, 0.75), (0, 0.13, 1.05), (0, 0.3, 1.25)


def _folk(skin, hair, tail, fin, style, look, arms, path=UPRIGHT, top=None, lean=0, wide=1.0):
    """One of the merfolk from the hip (the origin), facing -z. look: yaw and pitch of the head; arms: (side, elbow, hand); path: the tail from the hip to its fin; lean: how far the chest bends forward."""
    c, body = Clay(), Clay()
    p = np.array(motion.smooth(path, 0.14))
    k = np.linspace(0, 1, len(p))
    c.tube(p, 0.19 * wide * (1 - k) ** 0.8 + 0.05, [mix(tail, fin, round(q * 4) / 4 * 0.7) for q in k], 9, 0.5)
    end = p[-1] - p[-3]
    lobes = Clay()
    for s in (-1, 1):
        lobes.ball((s * 0.17, 0, 0.17), (0.12, 0.035, 0.27), fin, 2, yaw=s * 42)
        c.ball((s * 0.2 * wide, -0.02, 0.0), (0.05, 0.13, 0.12), fin, 1, roll=s * 30)
    c.put(lobes, p[-1] - end * 0.1, **_along(end))
    body.lathe([(0.17 * wide, -0.06), (0.155 * wide, 0.1), (0.175, 0.3), (0.13, 0.42), (0.06, 0.52)], skin, 10, squash=0.8)
    if top:
        body.lathe([(0.17, 0.2), (0.195, 0.26), (0.19, 0.34), (0.15, 0.4)], top, 10, squash=0.85)
    for side, elbow, hand in arms:
        body.put(_arm(skin, elbow, hand), (side * 0.17, 0.4, 0))
    body.put(_head(skin, hair, fin, style), (0, 0.7, -0.02), yaw=look[0], pitch=look[1] + lean)
    return c.put(body, pitch=-lean)


def _arm(skin, elbow, hand):
    """An arm from the shoulder (the origin) over the elbow to the hand."""
    return Clay().tube([(0, 0, 0), elbow, hand], [0.065, 0.055, 0.045], skin, 6).ball(hand, 0.075, skin, 1)


def _seahorse():
    """A seahorse as tall as three chefs that swims to -z, its tail rolled up behind it."""
    c, body, belly, fin = Clay(), "#2fd3b4", "#fff0c0", "#ff8a4a"
    p = np.array(motion.smooth([(0, 2.62, -0.62), (0, 2.78, -0.3), (0, 2.6, 0.02), (0, 2.2, 0.02), (0, 1.7, -0.16), (0, 1.2, -0.05), (0, 0.8, 0.35), (0, 0.55, 0.85), (0, 0.5, 1.4), (0, 0.78, 1.8), (0, 1.12, 1.7), (0, 1.14, 1.4), (0, 0.94, 1.36)], 0.11))
    k = np.linspace(0, 1, len(p))
    r = np.interp(k, (0, 0.06, 0.13, 0.24, 0.36, 0.5, 0.68, 0.85, 1), (0.2, 0.27, 0.25, 0.3, 0.46, 0.36, 0.2, 0.12, 0.05))
    ring = np.arange(len(p)) % 3 == 0
    c.tube(p, r * np.where(ring, 1.1, 0.97), [mix(body, belly, 0.45) if q else body for q in ring], 12, 0.5)
    front = (p[:, 1] < 2.35) & (p[:, 1] > 0.95) & (p[:, 2] < 0.2)
    c.tube(p[front] - (0, 0, 0.11), r[front] * np.sin(np.linspace(0.5, math.pi - 0.5, front.sum())) ** 0.5 * 0.9, belly, 12, 0.5)
    c.tube([(0, 2.62, -0.7), (0, 2.45, -1.0), (0, 2.32, -1.28), (0, 2.28, -1.38)], [0.2, 0.12, 0.1, 0.14], body, 9, 0.5)
    for x in (-1, 1):
        c.put(eyes(0.13, 0.0), (x * 0.2, 2.58, -0.72), pitch=-10, yaw=-x * 45)
        c.ball((x * 0.27, 2.28, -0.1), (0.05, 0.2, 0.16), fin, 1, roll=x * 20, pitch=20)
    for y, z, q in ((3.02, -0.5, 0.11), (3.12, -0.28, 0.13), (3.02, -0.05, 0.11), (2.84, 0.16, 0.09)):
        c.ball((0, y, z), (q * 0.7, q * 1.7, q), fin, 1, pitch=(z + 0.28) * 70)
    for i in range(7):  # the fin on its back
        a = math.radians(-20 + 24 * i)
        c.ball((0, 1.35 + 0.42 * math.cos(a), 0.36 + 0.36 * math.sin(a)), (0.045, 0.34, 0.13), fin if i % 2 else mix(fin, belly, 0.4), 1, pitch=math.degrees(a))
    return c


PEOPLE = dict(
    queen=dict(skin="#c98f62", hair="#eceaf5", tail="#7a4fd0", fin="#c7a4ff", style="bun", top="#ffe6b8"),
    old=dict(skin="#a56a44", hair="#ffffff", tail="#3fae6a", fin="#b7e07a", style="bald", wide=1.35),
    piper=dict(skin="#f2b98e", hair="#ff8a2b", tail="#2f7fe0", fin="#8fd0ff", style="spiky"),
    rider=dict(skin="#8a5233", hair="#2b2b52", tail="#ff5f8f", fin="#ffc0d6", style="curls", top="#ffd23e"),
    girl=dict(skin="#f0b488", hair="#ff7fb0", tail="#ffc23e", fin="#ff8a3c", style="long", top="#8f62d8"),
    daughter=dict(skin="#d08a58", hair="#2f2a4a", tail="#ff8a30", fin="#fff0d6", style="pigtails", top="#ffe45e"),
    son=dict(skin="#f0c09a", hair="#6fbf4a", tail="#7a5cf0", fin="#9fe8ff", style="spiky"),
)
QUEEN, OLD, PEARL_AT, GIRL = (23.5, 2.6, 10.1), (20.65, 2.05, 10.35), (19.9, 1.45, 9.9), (23.6, 1.4, -1.05)  # where the hosts are: their hips, and the middle of the pearl
DOWN = lambda s: (s, (s * 0.14, -0.2, 0.0), (s * 0.2, -0.42, -0.12))  # an arm that hangs


def rider():
    """A rider on a big seahorse, both hands on its neck."""
    path = (0, 0.1, 0), (0.2, 0.05, -0.1), (0.5, -0.25, -0.1), (0.62, -0.7, 0.0), (0.7, -0.95, 0.2)
    c = _seahorse().put(_folk(**PEOPLE["rider"], path=path, look=(0, 30), arms=[(s, (s * 0.08, -0.16, -0.2), (-s * 0.02, -0.12, -0.45)) for s in (-1, 1)]), (0, 2.35, 0.42))
    return _seen(Clay().put(c, (0, -0.3, 0)), SEA + 6.4)


def child(who):
    """One of the children, swimming, the arms stretched out ahead."""
    c = _folk(**PEOPLE[who], path=FLAT, look=(-25, 50), lean=62, arms=[(s, (s * 0.05, 0.25, -0.05), (-s * 0.02, 0.5, -0.02)) for s in (-1, 1)])
    return _seen(Clay().put(c, (0, 0.35, 0), scale=0.95), SEA + 3.5)


def hosts():
    """Who stays in one place: the old queen at the gate, the oldest merman, who rubs a great pearl until it shines, and the girl on her rock. The arms they move are not here."""
    c = Clay()
    crown = Clay().lathe([(0.17, 0), (0.2, 0.12), (0.17, 0.11), (0.15, 0)], GOLD, 12)
    for i in range(6):
        crown.ball((0.19 * math.cos(i * TAU / 6), 0.17, 0.19 * math.sin(i * TAU / 6)), (0.05, 0.09, 0.05), GOLD, 1)
    queen = _folk(**PEOPLE["queen"], look=(0, 35), arms=(DOWN(1),)).put(crown, (0, 1.05, 0.19), pitch=30)
    c.put(queen, QUEEN, yaw=30, scale=1.25)
    c.put(_folk(**PEOPLE["old"], look=(-15, 25), arms=(DOWN(1),)), OLD, yaw=40, scale=1.2)
    c.put(_pearl(0.62), PEARL_AT).put(_scallop(0.85, 0.1, 7, math.pi, -0.2), (PEARL_AT[0], 0.75, PEARL_AT[2]), pitch=90)
    _boulder(_boulder(c, GIRL[0] + 0.1, GIRL[2] - 0.05, 1.05, 1.4, 4), GIRL[0] + 1.2, GIRL[2] + 0.1, 0.8, 0.8, 5)
    c.put(_anemone(0.42, "#46cdb4", "#eafff0"), (GIRL[0] + 1.4, 0.65, GIRL[2] + 0.2))
    return _seen(c.put(_folk(**PEOPLE["girl"], path=SITTING, look=(10, 40), arms=(DOWN(1),)), GIRL, yaw=25, scale=1.25))


def piper():
    """A young merman who blows a conch as a horn; the origin is where his fin stands."""
    c = _folk(**PEOPLE["piper"], look=(0, 25), arms=[(1, (0.02, -0.1, -0.25), (-0.12, 0.05, -0.5)), (-1, (-0.1, -0.12, -0.2), (-0.04, 0.0, -0.45))])
    horn = Clay().put(_spire(0.26, 0.95, 0.66, 4, "#ffe6d0", "#ff9a8a", CORAL, 10), (0, 0, 0.9), pitch=-90)
    horn.put(Clay().lathe([(0.0, 0.1), (0.3, 0.02), (0.44, -0.2), (0.38, -0.14), (0.0, 0.12)], [CORAL, PINK, CREAM, CREAM], 14), (0, 0, 0.9), pitch=-90)
    return _seen(Clay().put(c.put(horn, (0, 0.58, -0.28), **_along((-0.1, -0.05, -1))), (0, 1.3, 0), scale=1.25), SEA + 0.9)


def arm(who):
    """The arm that waves, from its shoulder up."""
    return _seen(Clay().put(_arm(PEOPLE[who]["skin"], (-0.24, 0.14, -0.05), (-0.4, 0.56, -0.1)), scale=1.25), SEA + 2.5)


def rubbing():
    """The arm of the oldest merman, a sponge in its hand; it points to -z."""
    return _seen(Clay().put(_arm(PEOPLE["old"]["skin"], (0.06, -0.06, -0.3), (0, 0, -0.62)).ball((0, -0.05, -0.68), (0.15, 0.1, 0.12), "#ffd23e", 2, 0.1), scale=1.2), SEA + 2.5)


def _shoulder(hip, yaw, scale):
    """Where in the level the arm begins that lifts itself: the right one of somebody who looks at the player."""
    a = math.radians(yaw)
    return hip[0] - 0.17 * scale * math.cos(a), SEA + hip[1] + 0.4 * scale, hip[2] + 0.17 * scale * math.sin(a)


SCENERY = {"palace": palace, "palace garden": garden, "palace flag": flag, "palace hosts": hosts, "merfolk rider": rider, "merfolk daughter": lambda: child("daughter"), "merfolk son": lambda: child("son"), "merfolk piper": piper,
           "merfolk arm of the queen": lambda: arm("queen"), "merfolk arm of the girl": lambda: arm("girl"), "merfolk arm with a sponge": rubbing}
ON_WATER = [("palace", 0, 0, 0, 1), ("palace garden", 0, 0, 0, 1), ("palace hosts", 0, 0, 0, 1)]
SWIM = [
    ("way of the rider", [(23.4, 6.1, 9.3), (22.0, 6.6, 8.9), (19.9, 6.8, 9.4), (20.1, 6.4, 10.3), (22.2, 6.1, 10.4), (23.4, 6.5, 10.2), (23.4, 6.1, 9.3)], 22, ["merfolk rider"]),
    ("way of the children", [(28.5, 3.2, 8.8), (25.2, 3.6, 8.4), (21.6, 3.6, 8.6), (18.7, 3.9, 10.8), (17.9, 3.8, 14.5), (20.0, 3.8, 19.5), (25, 4, 20.5), (29.5, 3.5, 19), (31, 3, 15), (30.6, 2.8, 11), (28.5, 3.2, 8.8)], 48, ["merfolk daughter", "merfolk son"]),
]
SWAY = [
    ("merfolk arm of the queen", 2.8, 0.0, motion.swing(_shoulder(QUEEN, 30, 1.25), turn=(0, 0, 24), rest=(0, 30, 8))),
    ("merfolk arm of the girl", 2.4, 0.3, motion.swing(_shoulder(GIRL, 25, 1.25), turn=(0, 0, 26), rest=(0, 25, 8))),
    ("merfolk arm with a sponge", 2.6, 0.0, motion.swing(_shoulder(OLD, 40, 1.2), turn=(7, 18, 0), rest=(-30, 40, 0))),
    ("merfolk piper", 5.0, 0.0, motion.swing((26.2, SEA + 0.8, 10.0), turn=(4, 6, 3), rest=(0, 30, 6), late=0.25)),
    *[("palace flag", 5.0, late, motion.swing(top, turn=(0, 7, 3), rest=(0, 10, 11), late=0.25)) for late, top in ((0.4, (26.6, -2.7, 11.5)), (0.7, (26.4, 0.9, 15.0)))],
]
