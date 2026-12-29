"""What people lost in the sea round Turtleback Reef: an old galleon, broken in two, where an octopus and a moray eel live now and a diver looks round (north-west
corner), and a treasure with a giant clam and a hermit crab (south-west corner). Models face -z and stand on y = 0, the sea floor."""
import math
import random

import numpy as np

from lvgen import motion
from lvgen.clay import TAU, Clay, mix, rgb, rot
from lvgen.dishes.looks_turtleback import claw, eyes, smile, star
from lvgen.scenery.seaturtle import SEA, sunk

SIDE, DECK, OAK, INSIDE = ("#f8a058", "#ee954e", "#e38a45"), ("#d58044", "#ca763c", "#bf6d35"), "#ab5c30", "#33201c"  # wood: the ship's side lies in the shade, so it is lighter than the decks
GOLD, PAINT, CLOTH, IRON, JAR = "#ffb92a", "#f04a30", "#ffeccb", "#5f6a80", "#e8854a"
LIGHT, FLAME, TREASURE, PEARL = (1.3, 0.95, 0.22), (1.3, 1.2, 0.6), (1.35, 0.88, 0.1), (1.3, 1.12, 1.02)  # more than 1: the water takes the rest
SKIN, SPOT, SUCKER, EEL, SUIT, MOUTH = "#ff6440", "#ff9068", "#ffe2cc", "#ffcf3a", "#ffcf8c", "#9c2a3c"
PINK, VIOLET, YELLOW, GREEN = (1.4, 0.45, 0.6), (0.92, 0.38, 1.0), (1.45, 0.88, 0.12), "#62bd4c"  # what grows on it
unit = lambda v: np.asarray(v, float) / np.linalg.norm(v)


# ---- parts of everything here
def _timber(c, path, half, thick, colour, gloss=0.15):
    """A beam or board with round edges along path (k,3). half: from its middle line to its edge, thick: half its thickness."""
    path = np.asarray(path, float)
    half = np.broadcast_to(np.asarray(half, float), path.shape)
    out = np.cross(np.gradient(path, axis=0), half)
    out *= thick / np.linalg.norm(out, axis=1, keepdims=True)
    ring = np.array([path + half * u + out * v for u, v in ((1, -0.4), (0.8, -1), (-0.8, -1), (-1, -0.4), (-1, 0.4), (-0.8, 1), (0.8, 1), (1, 0.4))])
    c.grid(ring, colour, gloss, wrap_u=True)
    for i, j in (0, 1), (-1, -2):
        c.add([[ring[0, i], ring[k, i], ring[k + 1, i]] for k in range(1, 7)], np.tile(unit(path[i] - path[j]), (6, 3, 1)), colour, gloss)
    return c


def _string(c, points, r, colour, n=8, gloss=0.3):
    """Something long and round along a soft curve through these points. r: its radius at each of them."""
    path = np.array(motion.smooth(points, 0.2))
    return c.tube(path, np.interp(np.linspace(0, 1, len(path)), np.linspace(0, 1, len(r)), r), colour, n, gloss)


def _hoop(r, thick, colour, n=20):
    """A ring that stands up and faces -z."""
    return Clay().tube([(r * math.cos(a), r * math.sin(a), 0) for a in np.linspace(0, TAU, n + 1)], thick, colour, 6, 0.5, cap=False)


def _shine(c, how=9.0):
    """Turns the normals up to the sun: a lamp seems to glow, light seems to come through a sail."""
    for k, n in enumerate(c.n):
        n = n + (0.0, how, 0.0)
        c.n[k] = n / np.linalg.norm(n, axis=2, keepdims=True)
    return c


def _shade(c, water=0.2):
    """The water takes the same share of the colours all over the model: sunk() paints steps, which show on a round head."""
    return sunk(c, 2 * SEA, most=water)


def _between(a, b, look=(0,) * 6, n=36):
    """The keys of something that stays at a for a while, moves to b, stays there and comes back. look: how far it turns to both sides at b."""
    keys = []
    for k in range(n):
        t = min(1, max(0, 0.5 + 0.8 * math.sin(TAU * k / n)))
        keys.append([p + (q - p) * t * t * (3 - 2 * t) + w * t * math.sin(2 * TAU * k / n) for p, q, w in zip(a, b, look)])
    return keys


def _fingers(size, colour, n=9, thick=0.13, seed=0, spread=1.1):
    """A finger coral, or an anemone if it has many thin ones."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        a, tilt = i * 2.4 + rnd.uniform(-0.2, 0.2), spread * math.sqrt((i + 0.2) / n)
        d, long = np.array([math.sin(tilt) * math.cos(a), math.cos(tilt), math.sin(tilt) * math.sin(a)]), size * rnd.uniform(0.75, 1.05)
        end = d * long + (0, long * 0.12, 0)
        c.tube([-d * 0.1, d * long * 0.55, end], [size * thick * k for k in (0.9, 1.0, 0.85)], [mix(colour, "#5a2a78", 0.25), colour], 6, cap=False)
        c.ball(end, size * thick * 0.98, mix(colour, "#fff6e0", 0.6), 1)
    return c


def _pipes(size, colour, n=4, seed=0):
    """Tube sponges, open at the top."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        a, h, r = i * TAU / n + rnd.uniform(-0.4, 0.4), size * (1.1 - 0.17 * i), size * 0.2
        pipe = Clay().lathe([(r * 0.7, -0.1), (r * 0.9, h * 0.6), (r * 1.15, h * 0.95), (r * 0.95, h), (r * 0.6, h * 0.9), (0, h * 0.75)], [colour, colour, mix(colour, "#fff6e0", 0.6), mix(colour, "#5a2a78", 0.4), "#3a2050"], 9)
        c.put(pipe, (r * 1.15 * math.cos(a), 0, r * 1.15 * math.sin(a)), yaw=90 - math.degrees(a), pitch=12)
    return c


def _weed(n=5, long=1.0, wide=1.2, seed=0):
    """Green strands that hang down on something at their back."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        h, k = long * rnd.uniform(0.5, 1), 1 if i % 2 else -1
        _timber(c, [(wide * (i / (n - 1) - 0.5) + 0.07 * k * math.sin(2.2 * q), 0.06 - h * q / 3, -0.1 * math.sin(q)) for q in range(4)], [(w, 0, 0) for w in (0.09, 0.11, 0.08, 0.015)], 0.04, mix(GREEN, "#1c5f48", 0.35 * (i % 3)))
    return c


def _dome(size, colour, seed=0):
    """A round coral, its upper half full of lighter knobs."""
    r = size * np.array((0.6, 0.5, 0.55))
    c = Clay().ball((0, 0, 0), r, colour, 3, 0.09, seed)
    for i in range(22):
        a, up = i * 2.4, (i + 0.5) / 22
        q = math.sqrt(1 - up * up)
        c.ball(0.92 * r * (q * math.cos(a), up, q * math.sin(a)), size * 0.15, mix(colour, "#fff6e0", 0.4), 1)
    return c


# ---- the galleon. x runs along it from the bow (-8) over the break (0) to the stern (8), y = 0 is the sand, side -1 is the one that looks to the south
def _skin(x, y, side=-1, out=0.0):
    """A place on its side, out metres outside the planks."""
    wide = 2.1 * (1 - max(0, (-x - 2) / 6.2) ** 2.4 - 0.1 * max(0, (x - 4) / 4) ** 2) * np.interp(y, (-1.2, -0.3, 0.6, 2, 4.6), (0.75, 0.93, 1, 0.93, 0.76))
    return np.array([x, y + 0.012 * x * x, side * (wide + out)])


def _nail(c, thing, x, y, side=-1, out=0.08):
    """Puts something that faces -z on the ship's side."""
    along, up = _skin(x + 0.3, y, side) - _skin(x - 0.3, y, side), _skin(x, y + 0.3, side) - _skin(x, y - 0.3, side)
    return c.put(thing, _skin(x, y, side, out), yaw=90 + 90 * side - math.degrees(math.atan2(along[2], along[0])), pitch=-side * math.degrees(math.atan2(up[2], up[1])))


def _window(r):
    """A round window with light behind it."""
    glass = Clay().put(Clay().lathe([(r, 0), (r * 0.8, r * 0.2), (r * 0.45, r * 0.32), (0, r * 0.36)], [LIGHT, LIGHT, FLAME], 20), pitch=-90)
    c = Clay().put(_shine(glass)).put(_hoop(r, 0.13, GOLD))
    for a in (0.0, math.pi / 2):
        _timber(c, [(q * r * math.cos(a), q * r * math.sin(a), -0.38 * r * (1 - q * q)) for q in np.linspace(-1, 1, 5)], (0.07 * math.sin(a), 0.07 * math.cos(a), 0), 0.05, OAK)
    return c


def _port(w=0.48, h=0.4):
    """An open gun port, its red lid folded up."""
    c = Clay().add([[(-w, -h, 0), (w, -h, 0), (w, h, 0)], [(-w, -h, 0), (w, h, 0), (-w, h, 0)]], np.tile((0, 0, -1.0), (2, 3, 1)), INSIDE)
    for s in -1, 1:
        _timber(c, [(-w - 0.08, s * h, -0.03), (w + 0.08, s * h, -0.03)], (0, 0.08, 0), 0.07, OAK)
        _timber(c, [(s * w, -h, -0.03), (s * w, h, -0.03)], (0.08, 0, 0), 0.07, OAK)
    return c.put(_shine(_timber(Clay(), [(0, h + 0.1, -0.12), (0, h + 0.8, -0.32)], (w, 0, 0), 0.06, PAINT), 0.8))


def _half(way, decks, seed):
    """One half of the galleon, way 1: the stern, -1: the bow. decks: (from, to: metres from the break, height)."""
    c, rnd = Clay(), random.Random(seed)
    at = lambda u, y, side, out=0.0: _skin(way * u, y, side, out)
    up = lambda u, y, side, h: (at(u, y + h, side) - at(u, y - h, side)) / 2
    for side in -1, 1:
        for i in range(13):  # planks
            y = -1.3 + 0.42 * i
            u = max([rnd.uniform(-0.8, 0.8)] + [a for a, _, h in decks if a and all(y > g + 0.45 for b, _, g in decks if b < a)])
            while u < 7.9 and y < max(h for _, _, h in decks) + 0.3:
                end = u + rnd.uniform(2.2, 3.4)
                end = 8.0 if end > 7.2 else end
                us = np.linspace(u, end - 0.03, 5)
                _timber(c, [at(q, y, side) for q in us], [up(q, y, side, 0.2) for q in us], 0.07, SIDE[rnd.randrange(3)])
                u = end
        for k in range(4):  # ribs, the first ones stand free
            u, high = -1.5 + 0.75 * k, (1.1, 2.3, 1.8, 1.9)[k]
            ys = np.linspace(-1, high, 6)
            _timber(c, [at(u, y, side, -0.16) for y in ys], [(0.13 * s, 0, 0) for s in (1, 1, 1, 1, 0.9, 0.5)], 0.12, OAK)
        for a, b, y in decks:  # handrails on posts
            us = np.linspace(a + (0.9 if not a else 0), b, 6)
            _timber(c, [at(u, y + 0.75, side) for u in us], (0, 0, 0.14), 0.07, GOLD)
            for u in us:
                _timber(c, [at(u, y, side), at(u, y + 0.75, side)], (0.08, 0, 0), 0.08, OAK)
            _timber(c, [at(u, y - 0.12, side, 0.07) for u in us], [up(u, y, side, 0.09) for u in us], 0.08, OAK)
    for a, b, y in decks:
        for k in range(-4, 5):
            z = 0.47 * k
            us = [u for u in np.linspace(a, b, 15) if abs(at(u, y, 1)[2]) > abs(z) + 0.1]
            if us:
                us = np.linspace(us[0] + (rnd.uniform(-0.6, 0.7) if not a else 0), us[-1], 4)
                _timber(c, [(*at(u, y, 1)[:2], z) for u in us], (0, 0, 0.225), 0.06, DECK[rnd.randrange(3)])
        for q in (0, 0.33, 0.67) if a else ():  # the wall under the higher deck
            h = y - 0.2 - q * 1.2
            _timber(c, [(way * a, at(a, h, 1)[1], z) for z in (-1.9, 0, 1.9)], (0, 0.19, 0), 0.05, SIDE[2])
    dark = [at(0.9, y, side, -0.1) for side, y in ((-1, -1), (-1, 1.3), (1, 1.3), (1, -1))]  # its hold
    return c.add([dark[:3], [dark[0], dark[2], dark[3]]], np.tile((-way, 0.0, 0.0), (2, 3, 1)), INSIDE)


def _transom(c):
    """The end of the stern: boards from side to side, three windows and a lantern."""
    edge = lambda y: _skin(8, y, 1)
    for i in range(14):
        y = -1.3 + 0.42 * i
        w = edge(y)[2] * (1 if i < 13 else 0.62)
        _timber(c, [(8.05 + 0.14 * (1 - (q / w) ** 2), edge(y)[1], q) for q in np.linspace(-w, w, 7)], (0, 0.2, 0), 0.07, SIDE[i % 3])
    for y, r, z in (3.0, 0.7, 0), (2.9, 0.4, 1.15), (2.9, 0.4, -1.15):
        c.put(_window(r), (8.34 - 0.1 * abs(z), edge(y)[1], z), yaw=-90)
    return c.put(_lantern(), (8.05, edge(4.6)[1], 0), scale=1.15)


def _lantern():
    """A ship's lantern that still burns."""
    c = Clay().lathe([(0.12, 0), (0.3, 0.12), (0.26, 0.2)], GOLD, 10).lathe([(0.36, 0.72), (0.42, 0.76), (0.2, 1.0), (0, 1.12)], GOLD, 10)
    return c.put(_shine(Clay().lathe([(0.25, 0.18), (0.35, 0.72)], FLAME, 10)))


TILT = dict(pitch=20, roll=4)  # how the stern lies: it leans away from the camera, its end is up
STERN = (-26.1, -0.35, 12.3, 5.0)  # where it broke: x, height over the sea floor, z, yaw
MAST = lambda t: np.array([1.1 + 0.5 * t, 1.3 + 4.2 * t, 0.4])  # the stump of the main mast, from its foot (0) to its splinters (1)


def _aboard(x, y, z):
    """A place on the stern half -> the level's x, y, z."""
    return rot(STERN[3], **TILT) @ (x, y, z) + (STERN[0], STERN[1] + SEA, STERN[2])


def stern():
    """The stern half of the galleon with its castle, a window of the captain's cabin and the stump of the main mast."""
    c = _transom(_half(1, [(0, 3.9, 1.4), (3.9, 6.1, 2.6), (6.1, 8.0, 3.8)], 3))
    for x in 2.2, 4.8, 6.7:
        _nail(c, _port(), x, 0.75)
    _nail(c, _window(0.74), 7.05, 2.75, out=0.16)
    c.tube([MAST(t) for t in (0, 0.5, 0.93)], [0.3, 0.27, 0.25], DECK[0], 10)
    for i in range(6):
        a = i * TAU / 6
        c.tube([MAST(0.9) + (0.15 * math.cos(a), 0, 0.15 * math.sin(a)), MAST(1 + 0.09 * (i * 5 % 3)) + (0.17 * math.cos(a), 0, 0.17 * math.sin(a))], [0.11, 0.01], SIDE[i % 3], 5)
    c.tube([(6.4, 3.6, 0.25), (6.4, 6.0, 0.25), (6.4, 8.2, 0.25)], [0.2, 0.17, 0.11], DECK[0], 8)
    grown = lambda thing: Clay().put(thing, pitch=-65)  # out of the ship's side
    for thing, x, y in (grown(_fingers(0.85, PINK, 12, seed=1)), 7.85, 1.7), (_weed(5, 1.2, 1.2, 3), 5.0, 2.35), (_weed(5, 0.9, 1.0, 4), 7.0, 3.75), (Clay().put(star(0.36, dots=None), pitch=-90), 5.95, 3.05):
        _nail(c, thing, x, y)
    for thing, *at in (_pipes(0.85, VIOLET, 4, 5), 8.0, 4.7, -1.75), (_fingers(0.6, YELLOW, 9, seed=6), 3.6, 1.45, 1.4), (_dome(0.95, PINK, 7), 0.3, -0.25, -2.6), (_pipes(0.8, YELLOW, 4, 8), -0.5, -0.35, -2.5), (_fingers(0.7, VIOLET, 11, 0.11, 9), 1.2, -0.3, -2.9):
        c.put(thing, at)
    return sunk(Clay().put(c, **TILT), STERN[1] + SEA)


def bow():
    """The bow half, its open hold with barrels, the foremast."""
    c = _half(-1, [(0, 3.4, 1.4), (3.4, 7.6, 2.5)], 8)
    c.tube([(-2.6, 1.3, 0), (-2.6, 5.8, 0)], [0.24, 0.17], DECK[0], 8)
    for thing, *at in (_fingers(0.8, YELLOW, 10, seed=11), -4.4, 2.6, 1.0), (_pipes(1.0, PINK, 4, 12), -5.4, 2.6, -0.4), (_fingers(0.7, VIOLET, 9, seed=13), -1.4, 1.5, -1.2), (_dome(0.9, GREEN, 14), -0.9, 1.45, 1.1):
        c.put(thing, at)
    _barrel(c, (0.2, 0.35, 0.4), yaw=70)
    _barrel(c, (1.0, 0.4, 1.3), yaw=20)
    return sunk(Clay().put(c, pitch=10, roll=3), SEA - 0.4)


def mast():
    """The upper part of the main mast, which lies behind the ship with its crow's nest and a pennant."""
    c = Clay().tube([(0, 0, 0), (0, 0, 4), (0, 0, 7.2)], [0.27, 0.22, 0.12], DECK[0], 10)
    nest = Clay().lathe([(0, 0), (0.65, 0), (0.76, 0.12), (0.92, 0.85), (1.0, 0.9), (1.0, 1.0), (0.86, 1.0), (0.8, 0.9), (0.62, 0.15), (0, 0.15)], [OAK, OAK, DECK[1], GOLD, GOLD, GOLD, OAK, OAK, INSIDE], 16)
    c.put(nest, (0, 0, 4.4), pitch=90)
    _timber(c, [(0.1 - 0.35 * k, 0.12 + 0.1 * math.sin(1.4 * k), 6.75) for k in range(7)], [(0, 0, 0.4 - 0.06 * k) for k in range(7)], 0.04, PAINT)
    c = Clay().put(c, pitch=-12)
    for thing, *at in (_fingers(1.1, YELLOW, 12, seed=22), 1.4, -0.1, 3.4), (_dome(1.3, VIOLET, 23), -1.0, 0, 2.6), (_fingers(1.0, PINK, 13, 0.1, 24), -1.9, -0.1, 4.6), (_dome(1.2, GREEN, 25), -1.6, 0, 3.6):
        c.put(thing, at)
    return sunk(c)


def _barrel(c, at, **turn):
    """A barrel with iron hoops, lying along z."""
    k = Clay().lathe([(0, -0.52), (0.32, -0.52), (0.4, -0.3), (0.42, -0.2), (0.45, 0), (0.42, 0.2), (0.4, 0.3), (0.32, 0.52), (0, 0.52)], [DECK[2], SIDE[0], IRON, SIDE[1], SIDE[1], IRON, SIDE[0], DECK[2]], 12)
    return c.put(Clay().put(k, pitch=90), at, **turn)


def sail(w=3.4, h=2.7, seed=1):
    """A torn sail that hangs from its yard, with two patches."""
    rnd = random.Random(seed)
    long = [h * (1 - 0.32 * abs(math.sin(2.7 * u + seed)) - rnd.uniform(0, 0.25)) for u in np.linspace(0, math.pi, 23)]
    pts = np.array([[(w * (u / 22 - 0.5) * (1 - 0.06 * v), -long[u] * v, -0.5 * math.sin(math.pi * u / 22) * math.sin(2.4 * v) + 0.13 * math.sin(u * 1.2) * v ** 0.5) for v in np.linspace(0, 1, 9)] for u in range(23)])
    cloth = np.array([[mix(CLOTH, "#d9a56a", 0.5 if (4 <= u < 8 and 2 <= v < 5) or (13 <= u < 16 and 4 <= v < 6) else 0) for v in range(8)] for u in range(22)])
    c = _shine(Clay().grid(pts[::-1], cloth[::-1], 0.1), 0.4)  # nobody sees its back
    return _shade(c.tube([(-w * 0.56, 0.05, 0.05), (0, 0.05, 0.05), (w * 0.56, 0.05, 0.05)], [0.08, 0.14, 0.08], OAK, 8), 0.12)


# ---- who lives there
def _arm(c, points, axis, turns=1.1, r=0.36, step=0.24):
    """An octopus's arm along these points; its end curls round axis. Suckers on the inside of every bend."""
    path, axis = [np.array(p) for p in motion.smooth([tuple(p) for p in points], 0.25)], unit(axis)
    way = path[-1] - path[-2]
    way = unit(way - axis * (way @ axis))
    for i in range(18):
        a = TAU * turns / 18
        way = way * math.cos(a) + np.cross(axis, way) * math.sin(a)
        path.append(path[-1] + way * step * (1 - 0.7 * i / 18))
    path = np.array(path)
    size = r * (1 - 0.84 * np.linspace(0, 1, len(path)) ** 1.1)
    c.tube(path, size, SKIN, 8, 0.4)
    for i in range(3, len(path) - 5, 3):
        bend = path[i - 1] + path[i + 1] - 2 * path[i]
        if np.linalg.norm(bend) > 1e-3:
            c.ball(path[i] + unit(bend) * size[i] * 0.66, size[i] * 0.6, SUCKER, 2, gloss=0.4)
    return c


def octopus_hug():
    """The two arms with which the octopus holds the mast."""
    c = Clay()
    for t0, turns, late in (0.3, 1.6, -0.9), (0.12, 1.2, 0.2):
        around = [MAST(t0 + 0.031 * k) + (0.6 * math.cos(late + TAU * k / 8), 0, 0.6 * math.sin(late + TAU * k / 8)) for k in range(int(8 * turns))]
        _arm(c, [(2.2, 1.9, -1.2), *around], (0, 1, 0), 0.5)
    return _shade(Clay().put(c, **TILT))


RAIL = {-1: (1.2, 2.45, -1.75), 1: (2.95, 2.45, -1.75)}  # where two more arms hang over the ship's side


def octopus_arm(way):
    """An arm that hangs over the rail, way -1: the left one."""
    c = _arm(Clay(), [(-way * 1.0, -0.5, 0.6), (0, 0, 0), (way * 0.45, -0.2, -0.6), (way * 0.55, -1.2, -0.85), (way * 0.4, -2.0, -0.9)], (0, 0.2, -way))
    return _shade(Clay().put(c, yaw=STERN[3], **TILT))


def octopus_wave():
    """The arm that greets."""
    return _shade(_arm(Clay(), [(0, 0, 0), (-0.7, 0.3, -0.2), (-1.3, 0.9, -0.3), (-1.5, 1.8, -0.2), (-1.3, 2.5, 0)], (0, -0.3, 1), 1.0))


def octopus():
    """Its head, with a friendly face that looks up to the chefs."""
    c = Clay().ball((0, 1.3, 0.3), (1.22, 1.4, 1.2), SKIN, 4, gloss=0.5).ball((0, 0.6, -0.1), (1.1, 0.8, 1.05), SKIN, 4, gloss=0.5)
    for turn, up, r in (-20, 62, 0.3), (75, 40, 0.26), (140, 60, 0.2), (200, 25, 0.24), (-75, 30, 0.22), (25, 84, 0.17), (-130, 50, 0.26):
        c.ball(rot(turn, -up) @ (0, 0, 1) * (1.2, 1.38, 1.18) + (0, 1.3, 0.3), (r, r, 0.07), SPOT, 2, gloss=0.5, yaw=turn, pitch=-up)
    c.put(eyes(0.42, 1.12), (0, 0.72, -0.86), pitch=-20)
    c.put(smile(0.62, MOUTH, 0.055), (0, 0.55, -1.12), pitch=-80)
    return _shade(Clay().put(c, pitch=24))


def eel():
    """A moray eel, its head at -z, long enough to come 2 m out of its port."""
    c = _string(Clay(), [(-1.2, 0, 3.4), (-0.4, 0, 3.1), (0, 0, 2.2), (0, 0, 1), (0, 0.06, 0)], (0.36, 0.38, 0.38, 0.4, 0.33), EEL, 10)
    c.ball((0, 0.24, -0.45), (0.36, 0.27, 0.72), EEL, 3, gloss=0.4).ball((0, -0.1, -0.42), (0.29, 0.14, 0.6), EEL, 2, gloss=0.4, pitch=-14).ball((0, 0.06, -0.62), (0.25, 0.12, 0.46), MOUTH, 2, pitch=-6)
    _timber(c, [(0, 0.36 + 0.05 * (-1) ** k, 0.15 + 0.25 * k) for k in range(10)], [(0, 0.05 + 0.2 * min(1, k / 4), 0) for k in range(10)], 0.05, PAINT)
    for k in range(9):
        a = 0.35 + (k % 2) * 2.4 + 0.3 * (k * 5 % 3 - 1)
        c.ball((0.36 * math.cos(a), 0.34 * math.sin(a), 0.1 + 0.26 * k), (0.13, 0.13, 0.16), "#e08a28", 1)
    return _shade(c.put(eyes(0.18, 0.5), (0, 0.34, -0.5)), 0.12)


def diver():
    """A diver in a helmet of brass who holds up a lamp and waves."""
    c = Clay()
    for s, z in (-1, -0.42), (1, 0.42):
        c.ball((0.24 * s, 0.17, z - 0.08), (0.21, 0.18, 0.36), IRON, 2, box=0.7)
        _string(c, [(0.24 * s, 0.25, z), (0.28 * s, 0.7, z * 0.7 - 0.1), (0.2 * s, 1.1, 0)], (0.18, 0.21, 0.26), SUIT)
    c.ball((0, 1.3, 0), (0.43, 0.52, 0.37), SUIT, 3, box=0.8)
    c.lathe([(0.46, 0.96), (0.48, 1.02), (0.46, 1.12)], OAK, 14, squash=0.85)
    c.lathe([(0.55, 1.56), (0.55, 1.64), (0.42, 1.76), (0.3, 1.8)], GOLD, 16, squash=0.9, gloss=0.8)
    c.ball((0, 2.16, 0), 0.58, GOLD, 4, gloss=1.0)
    for yaw, r in (0, 0.32), (90, 0.2), (-90, 0.2):
        w = Clay().put(Clay().lathe([(r, 0), (0, 0.05)], "#1f4668", 16, gloss=1.0), pitch=-90).put(_hoop(r, 0.075, "#e08c1c", n=16)).ball((-r * 0.35, r * 0.4, -0.05), (r * 0.25, r * 0.2, 0.03), "#d8f4ff", 1)
        c.put(Clay().put(w, (0, 2.18, -0.52)), yaw=yaw)
    for path in ((-0.42, 1.5, 0), (-0.75, 1.8, -0.7), (-0.4, 2.5, -1.35)), ((0.42, 1.5, 0), (0.95, 1.6, -0.05), (1.1, 2.25, -0.2)):
        _string(c, path, (0.21, 0.19, 0.16), SUIT).ball(path[-1], 0.2, PAINT, 2)
    _string(c, [(0.1, 2.3, 0.45), (0.3, 2.9, 1.1), (0.2, 3.3, 2.4), (-0.2, 3.1, 4.6)], (0.09, 0.09), PAINT, 6)  # the hose to the pump on the ship above
    return _shade(c.put(_lantern(), (-0.4, 1.4, -1.5), scale=0.95), 0.22)


# ---- the treasure
def _coin(c, at, r, **turn):
    """A gold coin with a bright middle."""
    return c.slice(at, r, 0.3 * r, [(0.7, (1.4, 1.15, 0.45)), (1, TREASURE)], 10, gloss=0.8, **turn)


def _valve(way, r=1.4, high=0.85):
    """One half of a giant clam in four folds, with its soft lip; the hinge in the origin, its opening at -z. way 1: the upper half, -1: the lower one."""
    c, a, v = Clay(), np.linspace(-1.35, 1.35, 49), np.linspace(0, 1, 9)
    fold = np.cos(TAU * a / 0.675)
    for face, lift, size, colours in (1, 1.0, 1.0, [(1.3, 1.02, 0.78)] * 6 + [(1.35, 0.78, 0.5)] * 2), (-1, 0.75, 0.94, ["#fff4ee"] * 5 + ["#ffb9c6"] * 3):  # its outside, its inside
        p = np.array([[(1.2 * r * size * q * math.sin(b), way * high * lift * math.sin(math.pi * q ** 0.6) ** 0.8 * (1 - (b / 1.36) ** 2) ** 0.5 * (1 + 0.3 * way * f * q) + 0.17 * f * q * q, -r * size * q * math.cos(b)) for q in v] for b, f in zip(a, fold)])
        c.grid(p[::-way * face], [[rgb(k) for k in colours]] * 48, 0.5)
    return c.tube([(1.18 * r * math.sin(b), way * 0.09 + 0.16 * f, -0.98 * r * math.cos(b)) for b, f in zip(a[5:-5], fold[5:-5])], 0.075, (0.72, 0.36, 0.86), 6, 0.5)


def clam():
    """The lower half of a giant clam, and on its soft body a pearl that glows."""
    c = _valve(-1).ball((0, 0, -0.5), (1.1, 0.42, 0.46), PINK, 3, gloss=0.5)
    return _shine(Clay().put(c, yaw=CLAM[3], pitch=CLAM[4]), 1.2).put(Clay().ball((0, 0.62, -0.42), 0.42, PEARL, 4, gloss=1.0), yaw=CLAM[3])


def clam_lid():
    """The upper half, closed."""
    return _shade(_shine(Clay().put(_valve(1), pitch=CLAM[4]), 1.2), 0.28)


def treasure():
    """What stands still in the south-west corner."""
    c = Clay().put(clam(), CLAM[:3]).put(chest(), (-19.9, 0, -5.7), yaw=-28, scale=0.85)
    c.put(anchor(), (-22.94, 0.2, -5.4), yaw=182, pitch=93, scale=0.73)
    for x, z, turn in (-22.9, -8.8, dict(yaw=70, pitch=80)), (-21.5, -10.2, dict(yaw=-50, pitch=84)):
        c.put(amphora(), (x, 0.3, z), **turn)
    c.put(_fingers(0.9, PINK, 12, seed=31), (-24.2, -0.1, -4.9)).put(_pipes(0.8, YELLOW, 4, 32), (-23.8, -0.1, -3.9))
    for i, (x, z) in enumerate(((-19.3, -6.6), (-18.8, -7.0), (-19.6, -7.4), (-21.25, -5.8), (-21.9, -5.0), (-22.0, -7.8))):
        _coin(c, (x, 0.2, z), 0.24, yaw=50 * i, pitch=12 * (-1) ** i, roll=10)
    return _shade(c, 0.25)


def chest():
    """An open chest full of gold and jewels."""
    c = Clay()
    for y in 0.17, 0.48, 0.79:
        for a, b in (((-0.95, -0.6), (0.95, -0.6)), ((0.95, -0.6), (0.95, 0.6)), ((0.95, 0.6), (-0.95, 0.6)), ((-0.95, 0.6), (-0.95, -0.6))):
            _timber(c, [(a[0], y, a[1]), (b[0], y, b[1])], (0, 0.155, 0), 0.06, DECK[int(y * 10) % 3])
    arc = lambda a, x: (x, 0.98 + 0.62 * math.cos(a), 0.62 + 0.62 * math.sin(a))
    for k in range(6):
        _timber(c, [arc(math.radians(-60 + 33 * k), x) for x in (-0.98, 0.98)], np.subtract(arc(math.radians(-44 + 33 * k), 0), arc(math.radians(-76 + 33 * k), 0)) / 2, 0.06, DECK[k % 3])
    for x in -0.7, 0.7:
        _timber(c, [(x, y, -0.68) for y in (0.02, 0.5, 0.96)], (0.09, 0, 0), 0.05, GOLD, 0.6)
        _timber(c, [arc(math.radians(a), x) for a in np.linspace(-76, 121, 8)], (0.09, 0, 0), 0.09, GOLD, 0.6)
    c.ball((0, 0.82, 0), (0.86, 0.42, 0.52), TREASURE, 3, 0.1, 2, gloss=0.8)
    rnd = random.Random(4)
    for i in range(16):
        a, q = i * 2.4, 0.75 * math.sqrt((i + 0.5) / 16)
        at = (0.95 * q * math.cos(a), 0.82 + 0.44 * math.sqrt(1 - q * q), 0.6 * q * math.sin(a))
        if i % 4 == 3:
            c.ball(at, 0.17, ("#ff3b5c", "#35d07f", "#4a8bff", "#ff3b5c")[i // 4], 1, gloss=1.0)
        else:
            _coin(c, at, 0.19, yaw=rnd.uniform(0, 360), pitch=rnd.uniform(-35, 35), roll=rnd.uniform(-35, 35))
    return c


def anchor(h=2.7):
    """An old anchor, standing."""
    c = Clay().tube([(0, 0.1, 0), (0, h, 0)], [0.17, 0.12], IRON, 8)
    arc = [(1.15 * math.sin(a), 1.15 - 1.15 * math.cos(a), 0) for a in np.linspace(-1.25, 1.25, 13)]
    c.tube(arc, [0.06, 0.11, 0.13, 0.15, 0.16, 0.17, 0.18, 0.17, 0.16, 0.15, 0.13, 0.11, 0.06], IRON, 8)
    for s in -1, 1:
        _timber(c, [(s * 0.83, 0.35, 0), (s * 0.97, 0.53, 0), (s * 1.14, 1.01, 0)], [(s * 0.21, -0.21, 0), (s * 0.22, -0.14, 0), (s * 0.03, 0, 0)], 0.1, IRON)
    _timber(c, [(-0.9, h * 0.84, 0), (0, h * 0.84, 0), (0.9, h * 0.84, 0)], [(0, 0.1, 0), (0, 0.16, 0), (0, 0.1, 0)], 0.15, DECK[0])
    return c.put(_hoop(0.3, 0.08, IRON, 14), (0, h + 0.28, 0))


def amphora(h=1.5):
    """A jar for wine or oil."""
    c = Clay().lathe([(h * k, h * y) for k, y in ((0.05, 0), (0.17, 0.12), (0.29, 0.4), (0.3, 0.58), (0.2, 0.74), (0.1, 0.82), (0.1, 0.94), (0.15, 0.97), (0.15, 1.0), (0.08, 1.0), (0.07, 0.9), (0, 0.88))],
                     [JAR] * 2 + ["#ffd9a0"] + [JAR] * 6 + [INSIDE] * 2, 14)
    for s in -1, 1:
        _string(c, [(s * h * 0.09, h * 0.92, 0), (s * h * 0.27, h * 0.9, 0), (s * h * 0.24, h * 0.68, 0)], (h * 0.035,) * 2, JAR, 6)
    return c


def crab():
    """A hermit crab that lives in a teapot."""
    pot, blue, shell = "#fffaf0", "#3f7fe0", "#ff7038"
    t = Clay().lathe([(0.3, 0), (0.5, 0.14), (0.62, 0.42), (0.56, 0.72), (0.36, 0.92), (0.38, 0.99), (0.3, 0.99), (0, 0.9)], [pot, pot, blue, pot, pot, blue, INSIDE], 16, gloss=0.7)
    _string(t, [(0.5, 0.35, 0), (0.85, 0.5, 0), (0.98, 0.85, 0), (1.12, 0.98, 0)], (0.2, 0.13, 0.1, 0.1), pot)
    _string(t, [(-0.45, 0.75, 0), (-0.9, 0.85, 0), (-0.95, 0.4, 0), (-0.52, 0.25, 0)], (0.08,) * 2, blue)
    c = Clay().put(t, (0, 0.42, 0.55), pitch=-68)
    c.ball((0, 0.4, -0.55), (0.36, 0.3, 0.36), shell, 2, gloss=0.5).put(eyes(0.16, 0.36), (0, 0.6, -0.68))
    for s in -1, 1:
        c.put(claw(0.5, shell, s), (s * 0.42, 0.05, -0.75), yaw=180 + s * 18)
        for k in range(3):
            a = math.radians(5 - 32 * k)
            _string(c, [(s * 0.2, 0.35, -0.5), (s * 0.62 * math.cos(a), 0.5, -0.5 + 0.6 * math.sin(a)), (s * 1.0 * math.cos(a), 0.0, -0.5 + 1.0 * math.sin(a))], (0.09, 0.08, 0.03), shell, 6)
    return _shade(_shine(c, 0.5), 0.22)


PORT, CLAM = _aboard(*_skin(4.8, 0.72)), (-22.4, 0.1, -3.9, -32, 48)  # the eel's port; where the clam's hinge is, its yaw and pitch
SCENERY = {
    "wreck stern": stern, "wreck bow": bow, "wreck mast": mast, "wreck sail": sail, "wreck octopus": octopus, "wreck octopus hug": octopus_hug, "wreck octopus left": lambda: octopus_arm(-1), "wreck octopus right": lambda: octopus_arm(1),
    "wreck octopus wave": octopus_wave, "wreck eel": eel, "wreck diver": diver, "treasure": treasure, "treasure clam": clam_lid, "treasure crab": crab,
}
ON_WATER = [(m, STERN[0], STERN[2], STERN[3], 1, STERN[1]) for m in ("wreck stern", "wreck octopus hug")] + [("wreck bow", -26.8, 17.6, 78, 1, -0.4), ("wreck mast", -22.6, 21.3, 132, 1), ("treasure", 0, 0, 0, 1)]
SWAY = [
    ("wreck octopus", 7.0, 0.0, motion.swing(_aboard(2.2, 2.0, -1.4), turn=(2, 3, 2), rest=(0, -32, 0), late=0.25)),
    ("wreck octopus wave", 6.0, 0.0, motion.swing(_aboard(1.5, 2.0, -1.2), turn=(0, 4, 6), late=0.25)),
    ("wreck octopus left", 6.5, 0.3, motion.swing(_aboard(*RAIL[-1]), turn=(1.5, 0, 4), late=0.25)), ("wreck octopus right", 7.5, 0.7, motion.swing(_aboard(*RAIL[1]), turn=(1.5, 0, 4), late=0.25)),
    ("wreck eel", 14.0, 0.0, _between((*PORT + (0.1, 0.05, 1.2), -5, 4, 0), (*PORT + (-0.12, -0.15, -1.7), -5, 4, 0), (0, 0, 0, 3, 8, 0))),
    ("wreck diver", 6.0, 0.0, motion.swing((-26.7, SEA - 0.1, 8.4), turn=(2, 4, 2), rest=(0, -72, 0), late=0.25)),
    ("wreck sail", 6.0, 0.0, motion.swing(_aboard(6.4, 7.0, 0.0), turn=(5, 0, 1), rest=(42, 5, 4), late=0.25)), ("wreck sail", 7.0, 0.5, motion.swing((-27.2, SEA + 4.0, 19.9), turn=(5, 0, 1), rest=(38, -8, -4), late=0.25)),
    ("treasure clam", 16.0, 0.0, _between((CLAM[0], CLAM[1] + SEA, CLAM[2], 0, CLAM[3], 0), (CLAM[0], CLAM[1] + SEA, CLAM[2], 40, CLAM[3], 0))),
    ("treasure crab", 5.0, 0.0, motion.swing((-20.9, SEA, -7.05), turn=(0, 6, 2), rest=(0, -24, 0), late=0.25)),
]
