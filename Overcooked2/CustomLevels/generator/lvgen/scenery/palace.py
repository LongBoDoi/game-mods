"""The palace of the axolotls in the north-east corner of the sea round Turtleback Reef, grown from shells, and who lives there: axolotls and fish.
What stands still is modelled where it stands: x and z are the level's, y counts from the sea floor."""
import math
import random

import numpy as np

from lvgen import motion
from lvgen.scenery import swimmers
from lvgen.clay import TAU, Clay, mix, rgb
from lvgen.dishes.looks_turtleback import eyes
from lvgen.scenery.seaturtle import SEA, sunk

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


# ---- who lives here
def seahorse():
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
    return _seen(Clay().put(c, (0, -0.3, 0)), SEA + 6.4)


AXOLOTLS = dict(king=("#ff9db6", "#ffdce4", "#e8346e"), gold=("#ffd257", "#fff0b0", "#ff7a3a"), child=("#8f9cf0", "#dfe2ff", "#5a3fc0"))  # skin, belly, gills
TAIL = 0, 0.36, 1.0  # where an axolotl's tail is hinged


def axolotl(who, size=1.0, y=SEA + 2):
    """One of the axolotls. The king wears a crown."""
    c = swimmers.axolotl(*AXOLOTLS[who])
    if who == "king":
        crown = Clay().lathe([(0.17, 0), (0.2, 0.12), (0.17, 0.11), (0.15, 0)], GOLD, 12)
        for i in range(6):
            crown.ball((0.19 * math.cos(i * TAU / 6), 0.17, 0.19 * math.sin(i * TAU / 6)), (0.05, 0.09, 0.05), GOLD, 1)
        c.put(crown, (0, 0.58, -0.45), pitch=-12, scale=1.4)
    return _seen(Clay().put(c, scale=size), y)


def tail(who, size=1.0):
    """The tail of that axolotl."""
    return _seen(Clay().put(swimmers.axolotl_tail(*AXOLOTLS[who][::2]), scale=size), SEA + 2)


def child():
    """A small axolotl that swims, in one piece."""
    c = swimmers.axolotl(*AXOLOTLS["child"]).put(swimmers.axolotl_tail(*AXOLOTLS["child"][::2]), TAIL, yaw=12)
    return _seen(Clay().put(c, scale=0.6), SEA + 3.5)


def treasures():
    """The great pearl that the golden axolotl guards, and the lionfish's rock."""
    c = Clay().put(_pearl(0.62), PEARL_AT).put(_scallop(0.85, 0.1, 7, math.pi, -0.2), (PEARL_AT[0], 0.75, PEARL_AT[2]), pitch=90)
    x, z = ROCK
    _boulder(_boulder(c, x, z, 1.05, 1.4, 4), x + 1.1, z + 0.15, 0.8, 0.8, 5)
    return _seen(c.put(_anemone(0.42, "#46cdb4", "#eafff0"), (x + 1.3, 0.65, z + 0.25)))


def _wagging(who, size, place, seconds, late, turn):
    """An axolotl that stays in its place and wags its tail. place: x, y over the sea floor, z, pitch, yaw, roll."""
    x, y, z, *rest = place
    keys = motion.swing((x, SEA + y, z), move=(0.05, 0.1, 0), turn=turn, rest=rest, late=0.2, n=48)
    yield f"axolotl {who}", seconds, late, keys
    yield f"axolotl {who} tail", seconds, late, swimmers.hung(keys, np.multiply(TAIL, size), lambda q: (-24, 24 * math.sin(2 * TAU * q), 0))


PEARL_AT, ROCK = (19.9, 1.45, 9.9), (23.1, -1.4)  # the middle of the pearl; x and z of the rock
SCENERY = {"palace": palace, "palace garden": garden, "palace flag": flag, "palace treasures": treasures, "great seahorse": seahorse,
           "axolotl king": lambda: axolotl("king", 1.35), "axolotl king tail": lambda: tail("king", 1.35), "axolotl gold": lambda: axolotl("gold"), "axolotl gold tail": lambda: tail("gold"), "axolotl child": child,
           "lionfish": lambda: _seen(Clay().put(swimmers.lionfish(), scale=1.15), SEA + 2), "anglerfish": lambda: _seen(swimmers.anglerfish(LIGHTS), SEA + 2),
           **{f: lambda f=f: swimmers.FISH[f](1.6) for f in ("blue tang", "parrotfish", "moorish idol")}}
ON_WATER = [("palace", 0, 0, 0, 1), ("palace garden", 0, 0, 0, 1), ("palace treasures", 0, 0, 0, 1)]
SWIM = [
    ("way of the great seahorse", [(23.4, 6.1, 9.3), (22.0, 6.6, 8.9), (19.9, 6.8, 9.4), (20.1, 6.4, 10.3), (22.2, 6.1, 10.4), (23.4, 6.5, 10.2), (23.4, 6.1, 9.3)], 22, ["great seahorse"]),
    ("way round the palace", [(28.5, 4.2, 8.3), (25.2, 4.6, 7.9), (21.6, 4.5, 8.2), (18.7, 4.2, 10.8), (17.9, 3.8, 14.5), (20.0, 3.8, 19.5), (25, 4, 20.5), (29.5, 3.5, 19), (31, 3, 15), (30.6, 3.4, 11), (28.5, 4.2, 8.3)], 48,
     ["axolotl child", "blue tang", "moorish idol", "axolotl child", "parrotfish"]),
]
SWAY = [
    *_wagging("king", 1.35, (23.8, 2.0, 10.5, 4, 24, 4), 5.0, 0.0, (4, 5, 3)), *_wagging("gold", 1.0, (20.9, 1.5, 10.8, 0, 42, 4), 6.0, 0.4, (3, 5, 2)),
    ("lionfish", 7.0, 0.0, motion.swing((ROCK[0], SEA + 1.9, ROCK[1]), move=(0.15, 0.15, 0), turn=(4, 9, 4), rest=(8, 30, 6), late=0.25)),
    ("anglerfish", 5.0, 0.0, motion.swing((26.3, SEA + 1.7, 9.7), move=(0.1, 0.15, 0), turn=(4, 7, 3), rest=(2, 32, 6), late=0.25)),
    *[("palace flag", 5.0, late, motion.swing(top, turn=(0, 7, 3), rest=(0, 10, 11), late=0.25)) for late, top in ((0.4, (26.6, -2.7, 11.5)), (0.7, (26.4, 0.9, 15.0)))],
]
