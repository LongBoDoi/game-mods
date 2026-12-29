"""The bottom of Lantern Festival: the sea floor, the plateau of basalt columns that carries the kitchen, the river of fire west of it and the river
of sea sparks east of it, the land beyond them, the garlands of lanterns on its rim, and how everything down here is lit. A lamp is (x, y, z, reach, colour, strength):
night() paints its light on the models round it, sea_floor() on the ground and haze() into the water."""
import functools
import math
import random

import numpy as np
from PIL import Image

from lvgen import motion
from lvgen.scenery import lights
from lvgen.clay import GLOW, TAU, Clay, Painted, mix, rgb
from lvgen.scenery.seaturtle import TILE, floor

SEA = -5.0  # height of the sea floor; the kitchen's floor is 0
VIEW = -64.0, -29.0, 64.0, 44.0  # what is painted of the sea floor: x0, z0, x1, z1. More than the game's camera shows: Chef Cam's follows a chef
EYE = np.array((0.0, 30.5, -17.9))  # the camera; it looks down by 60 degrees
EYES = (EYE[0], EYE[2]), (-15, -10.4), (15, -10.4)  # (x, z) of it, and how far Chef Cam's goes with the chefs
FIRE, SPARK, DUSK = "#ff8a2a", "#38c8f0", "#a070ff"  # the light of the west, of the east, and of where both flow on together
WEST = [(-28.5, 30), (-26.2, 23), (-25.2, 17.0), (-26.6, 12.0), (-28.0, 7.0), (-27.9, 2.0), (-26.2, -2.5), (-23.2, -6.2), (-18.4, -9.3), (-12.5, -10.8), (-6.5, -12.0), (-1.2, -11.7)]  # the river of fire, from its spring to where it meets the other one
EAST = [(-x, z) for x, z in WEST]
FAR_WEST, FAR_EAST = [(-51, 10.6), (-46.5, 9.4), (-41, 7.4), (-36, 8.6), (-32, 6.5), (-28.4, 2.6)], [(51, 12.6), (46.8, 11.4), (41.5, 8.4), (36.5, 9.2), (32.4, 6.4), (28.4, 2.4)]  # a stream that joins each
AWAY = [(0, -11.5), (0.5, -14.5), (-0.3, -18), (0.4, -21), (0, -25), (-0.4, -29)]  # what flows on from where the two meet, into the dark
STREAMS = {FIRE: (WEST, FAR_WEST), SPARK: (EAST, FAR_EAST), DUSK: (AWAY,)}  # by the colour of their light


def along(way, step=0.5):
    """Points every `step` metres on a smooth line through the points (x, z) of way, and the direction there."""
    p = np.array([way[0], *way, way[-1]], float)
    out = []
    for a, b, c, d in zip(p, p[1:], p[2:], p[3:]):
        t = np.linspace(0, 1, max(2, int(np.hypot(*(c - b)) / step) + 1))[:-1, None]
        out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    out = np.concatenate([*out, p[-1:]])
    turn = np.gradient(out, axis=0)
    return out, turn / np.maximum(np.hypot(*turn.T), 1e-9)[:, None]


_half = [(18.6, 6.2, 5), (18.7, 6.2, 0), (19.0, 5.8, -5), (17.6, 4.5, -9.4), (12, 3.5, -11.2), (6, 3.3, -11.35), (0, 3.3, -11.35)]  # height over the sea floor
_back = [(17.3, 6.6, 10.0), (12.8, 6.9, 12.2), (8.6, 6.8, 11.7), (4.6, 6.4, 9.4), (0, 6.3, 8.7)]
_round = motion.smooth([*((-x, y, z) for x, y, z in _half), *_half[-2::-1], *_back, *((-x, y, z) for x, y, z in _back[-2::-1]), (-18.6, 6.2, 5)], 2.0)
LANE = [(1.012 * x, y + 0.3 * math.sin(TAU * 11 * i / (len(_round) - 1)) + 0.3 * max(0, -9 - z), min(z, 1.04 * z)) for i, (x, y, z) in enumerate(_round[:-1])]  # the way of the lantern dragon, up and down: round the kitchen and over the back of the stage, with room for its flames and paws
LANE += LANE[:1]


RIVERS = [(x, SEA + 0.3, z, 7.0, colour, 0.8) for colour, ways in STREAMS.items() for way in ways for x, z in along(way, 2.2)[0]]  # their light, as lamps


def night(c, lamps=(), at=(0, 0, 0), yaw=0, dark=0.45, rivers=1.0):
    """The colours of a model where no daylight comes: dark and blue, but for the light of the rivers and of these lamps, which stand in the world.
    at, yaw: where the model will stand; rivers: how much of their light reaches it. What shines itself stays as it is."""
    p, n, col, g = Clay().put(c, at, yaw=yaw).arrays()
    mid, face = p.mean(1), n.mean(1)
    face = face / np.maximum(np.linalg.norm(face, axis=1, keepdims=True), 1e-9)
    light = np.zeros_like(col) + np.array((0.62, 0.74, 1.0)) * dark
    for x, y, z, reach, colour, strong in (*((*q, much * rivers) for *q, much in RIVERS), *lamps):
        d = np.array((x, y, z)) - mid
        far = np.linalg.norm(d, axis=1)
        near = far < reach
        fall = (1 - far[near] / reach) ** 1.5 * (0.35 + 0.65 * np.clip(np.einsum("ij,ij->i", face[near], d[near]) / np.maximum(far[near], 1e-6), 0, 1))
        light[near] += rgb(colour) * (fall * strong)[:, None] * 1.7
    beyond = p[:, (1, 2, 0)]  # both halves of a square get the same light, or its edge would look like a saw: they share their longest side
    side = np.linalg.norm(beyond - p, axis=2).argmax(1)
    _, pair, count = np.unique(np.round((p + beyond)[np.arange(len(p)), side] * 500).astype(int), axis=0, return_inverse=True, return_counts=True)
    light = np.stack([np.bincount(pair.reshape(-1), light[:, k]) for k in range(3)], 1)[pair.reshape(-1)] / count[pair.reshape(-1), None]
    out = Clay()
    lit = np.where((g >= GLOW)[:, None], col, np.clip(col * light + (light - light.min(1, keepdims=True)) * 0.13, 0, 1))
    (out.p, out.n), out.g, out.c = ([q] for q in c.arrays()[:2]), [g], [np.round(lit * 40) / 40]  # in steps, to save colours
    return out


def few(models, n=250):
    """These models (name -> what makes one), all in the n colours that serve them best together; what shines keeps its own."""
    roots = lambda colours: Image.fromarray((np.sqrt(colours) * 255 + 0.5).astype(np.uint8)[None])  # the dark shades stay apart

    @functools.cache
    def made():
        out = {name: make() for name, make in models.items()}
        best = roots(np.concatenate([c.arrays()[2][~c.shining()] for c in out.values()])).quantize(n, Image.Quantize.MAXCOVERAGE, 5)
        for c in out.values():
            p, nor, colours, g = c.arrays()
            near = np.asarray(roots(colours).quantize(palette=best, dither=0).convert("RGB"))[0] / 255
            c.p, c.n, c.c, c.g = [p], [nor], [np.where(c.shining()[:, None], colours, near ** 2)], [g]
        return out
    return {name: lambda name=name: made()[name] for name in models}


def _noise(x, z, size, seed):
    """Soft hills between 0 and 1, about size metres wide."""
    rnd = np.random.RandomState(seed).rand(64, 64)
    u, v = x / size, z / size
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    a, b = (t * t * (3 - 2 * t) for t in (u - i, v - j))
    at = lambda k, m: rnd[(i + k) % 64, (j + m) % 64]
    return (at(0, 0) * (1 - a) + at(1, 0) * a) * (1 - b) + (at(0, 1) * (1 - a) + at(1, 1) * a) * b


def sea_floor(lamps=()):
    """The bottom, all in one picture: dark sand with the light of the rivers and of the lamps on it, which ends in the dark on all sides."""
    x0, z0, x1, z1 = VIEW

    def paint(w=2048):
        h = round(w * (z1 - z0) / (x1 - x0))
        x, z = np.meshgrid(x0 + (np.arange(w) + 0.5) / w * (x1 - x0), z1 - (np.arange(h) + 0.5) / h * (z1 - z0))
        lumps = 0.6 * _noise(x + 99, z + 99, 5.2, 1) + 0.4 * _noise(x + 99, z + 99, 2.1, 2)
        sand = (rgb("#0c1a36") * (1 - lumps[..., None]) + rgb("#1a3560") * lumps[..., None]) * (0.55 + 0.45 * np.clip(1.25 - np.hypot(x / 34, (z - 3) / 26), 0, 1))[..., None]
        light = np.zeros((h, w, 3))
        for colour, ways in STREAMS.items():
            far = functools.reduce(np.minimum, (np.hypot(x - a, z - b) for way in ways for a, b in along(way, 0.8)[0]))
            light = np.maximum(light, rgb(colour) * (0.85 * np.exp(-(far / 2.4) ** 2) + 0.28 * np.exp(-(far / 6.5) ** 2))[..., None])  # not their sum: where they meet it would be white
        for a, y, b, reach, colour, strong in lamps:
            wide = reach ** 2 - (y - SEA) ** 2
            if wide > 0:
                light += rgb(colour) * (strong * math.sqrt(wide) / reach * np.exp(-2.6 * ((x - a) ** 2 + (z - b) ** 2) / wide))[..., None]
        rnd, m = random.Random(8), w / (x1 - x0)
        for _ in range(1250):  # beyond the rivers small creatures shine in the sand, mostly in swarms
            a, b, r = rnd.uniform(x0, x1), rnd.uniform(z0, z1), rnd.choice((0.08, 0.12, 0.2))
            i, j = int((z1 - b) * m), int((a - x0) * m)
            if (abs(a) > 29.5 or b < -13.5) and lumps[i, j] > rnd.uniform(0.3, 0.75) and light[i, j].max() < 0.6:
                part = np.s_[max(0, i - 16):i + 16, max(0, j - 16):j + 16]
                far = np.hypot(x[part] - a, z[part] - b) / r
                light[part] += rgb((WARM if a < 0 else COLD)[rnd.randrange(4)][1]) * (1.6 * np.exp(-far ** 2) + 0.14 * np.exp(-(far / 2.4) ** 2))[..., None]
        edge = np.clip(np.minimum(np.minimum(x - x0, x1 - x), np.minimum(z - z0, z1 - z)) / 8, 0, 1)
        out = (sand + light * (0.42 + 0.2 * lumps[..., None])) * (edge ** 2 * (3 - 2 * edge))[..., None]
        return Image.fromarray((np.clip(out / (1 + 0.25 * out.max(2, keepdims=True)), 0, 1) * 255).astype(np.uint8))
    c = Painted(paint, *VIEW)
    c.add([[(x0, 0, z0), (x0, 0, z1), (x1, 0, z1)], [(x0, 0, z0), (x1, 0, z1), (x1, 0, z0)]], np.tile((0.0, 1.0, 0.0), (2, 3, 1)), "#1b2f5e")
    return c


def haze(lamps, strong=0.5, cell=48):
    """The water round every lamp that stands still shines a little: see-through discs, all with one picture. Each stands a bit in front of its lamp and
    faces the game's camera, but hardly beside the lamp for Chef Cam's either."""
    n, up, square = math.ceil(len(lamps) ** 0.5), np.array((0, 0.5, 0.75 ** 0.5)), ((-1, -1), (-1, 1), (1, 1), (-1, -1), (1, 1), (1, -1))

    def paint():
        y, x = np.mgrid[0:cell, 0:cell] / (cell - 1) * 2 - 1
        out = np.zeros((n, cell, n, cell, 4))
        for i, (*_, colour, power) in enumerate(lamps):
            out[i // n, :, i % n, :, :3] = rgb(colour)
            out[i // n, :, i % n, :, 3] = np.clip(1 - np.hypot(x, y), 0, 1) ** 2 * min(0.9, power * strong)
        return Image.fromarray((out.reshape(n * cell, n * cell, 4) * 255 + 0.5).astype(np.uint8), "RGBA")
    c, uvs = Painted(paint, 0, 0, 1, 1), []
    for i, (x, y, z, reach, *_) in enumerate(lamps):
        at, r = np.array((x, y, z)), reach / 2
        at = at + (EYE - at) / np.linalg.norm(EYE - at) * r * 0.6  # so far that nothing at the lamp's foot cuts it
        c.add(np.array([at + (a * r, 0, 0) + up * b * r for a, b in square]).reshape(2, 3, 3), np.tile((0.0, 0.75 ** 0.5, -0.5), (2, 3, 1)), "#ffffff")
        uvs += [((i % n + (a + 1) / 2) / n, 1 - (i // n + (1 - b) / 2) / n) for a, b in square]
    c.uvs = lambda: np.array(uvs).reshape(-1, 3, 2)
    return c


def river(way, tones, wide=1.15, seed=1, fade=(-99, -98)):
    """A stream of light over the sea floor: tones from its bank to its middle, the brighter ones in long drops. wide: half its width, or a function of x and z;
    fade: from which z to which it comes out of the dark."""
    line, turn = along(way, 0.3)
    s, n, c = np.arange(len(line)) * 0.3, len(tones), Clay()
    wave = lambda size, k: _noise(s + 50, np.full(len(s), 7.7 * k), size, seed)
    half = (wide(*line.T) if callable(wide) else wide) * (0.75 + 0.6 * wave(3.4, 1))
    side = np.stack([turn[:, 1], -turn[:, 0]], 1)
    for k, colour in enumerate(tones):
        middle = (wave(2.6, 10 + k) - 0.5) * 1.1 * k / n  # the drops lie now left, now right
        broad = (1 - k / n) * (np.clip(2.6 * wave(1.9 - 0.2 * k, 20 + k) - 0.45, 0, 1) if k else 1 + 0.16 * wave(0.9, 3))
        y = 0.03 + 0.012 * k
        a, b = (np.stack([p[:, 0], np.full(len(p), y), p[:, 1]], 1) for p in (line + side * (half * np.clip(middle + q * broad, -1, 1))[:, None] for q in (-1, 1)))
        tris = np.concatenate([np.stack([a[:-1], a[1:], b[1:]], 1), np.stack([a[:-1], b[1:], b[:-1]], 1)])
        tris = tris[np.linalg.norm(np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0]), axis=1) > 1e-4]
        shade = np.round(np.interp(tris[:, :, 2].mean(1), fade, (0, 1)) * 12) / 12  # in steps, to save colours
        c.add(tris, np.tile((0.0, 1.0, 0.0), (len(tris), 3, 1)), rgb(colour) * shade[:, None] ** (1 + k), GLOW)
    return c


def _joined(way, arm, tones, seed):
    """A river with the stream that joins it, whose layers lie between its own."""
    broad = lambda x, z: np.interp(abs(x), (1.2, 3.6, 13, 16), (0.45, 1.9, 1.9, 1.15))  # room for what floats round the columns, then a funnel into the whirl
    return river(way, tones, broad, seed).put(river(arm, tones, 0.75, seed + 4), (0, -0.006, 0))


def whirl():
    """Where the two rivers meet: an eddy of dark water, in which thin streams of fire and of sparks wind towards a bright eye."""
    c, rnd, r, arms = Clay(), random.Random(4), 1.7, 6

    def flat(a, b, y, colour):  # what lies between two lines (x, z)
        c.grid([np.stack([e[:, 0], np.full(len(e), y), e[:, 1]], 1) for e in (a, b)], colour, GLOW, normals=np.tile((0.0, 1.0, 0.0), (2, len(a), 1)))
    ring = np.linspace(0, TAU, 41)
    for k, tone in enumerate(("#1d1a58", "#2c2272", "#432e8e", "#6844ac")):
        edge = r * (1 - 0.24 * k) * (1 + 0.03 * np.sin(5 * ring + k))
        flat(np.stack([edge * np.cos(ring), edge * np.sin(ring)], 1), np.zeros((41, 2)), 0.012 * k, tone)
    t = np.linspace(0, 1, 34)
    for i in range(arms):
        tones, turn, far = (lights.FIRE, lights.SEA)[i % 2], i * TAU / arms + 3.7 * t ** 0.8, r * (0.98 - 0.84 * t ** 0.8)
        line = np.stack([np.cos(turn), np.sin(turn)], 1)
        for k, wide in enumerate((0.21, 0.09)):
            half = wide * np.sin(math.pi * np.clip(0.02 + 0.98 * t, 0, 1) ** 0.6) * (0.35 + 0.65 * far / r)
            flat(line * (far - half)[:, None], line * (far + half)[:, None], 0.05 + 0.012 * k, tones[k])
        for _ in range(13):  # sparks beside each stream
            j, off, big = rnd.randrange(3, 30), rnd.gauss(0, 0.17), rnd.uniform(0.03, 0.075)
            x, z = line[j] * (far[j] + off)
            c.ball((x, 0.07, z), (big, big * 0.4, big), tones[1 + (big < 0.05)], 1, gloss=GLOW)
    for k, tone in enumerate(("#ff8fc0", "#ffc4dc", "#fff4f8")):
        c.ball((0, 0.05, 0), (0.44 - 0.13 * k, 0.1 + 0.04 * k, 0.44 - 0.13 * k), tone, 2, gloss=GLOW)
    return c


def tiles(rows):
    """The middles of the kitchen's tiles."""
    return np.array([((i - len(rows[0]) // 2) * TILE, (len(rows) // 2 - j) * TILE) for j, row in enumerate(rows) for i, ch in enumerate(row) if ch != " "])


def beside(rows, x, z):
    """How far a point is from the kitchen's wall; 0 under it."""
    return float(np.hypot(*np.maximum(np.abs(tiles(rows) - (x, z)) - TILE / 2, 0).T).min())


HEX = 0.62  # from the middle of a column to its corner
STAGE = -0.3  # height of the stage: what lies outside the kitchen but between its halves


def stage(rows):
    """The middles of the tiles that the kitchen bends round."""
    return np.array([((i - len(row) // 2) * TILE, (len(rows) // 2 - j) * TILE) for j, row in enumerate(rows) for i, ch in enumerate(row) if ch == " " and row[:i].strip() and row[i:].strip()])


def columns(rows, lamps=()):
    """The plateau: six-sided columns of basalt side by side, level with the floor round the kitchen, a bit lower on the stage, then going down like steps."""
    rnd, high = random.Random(5), {}
    show = stage(rows)
    for i in range(-24, 25):
        for j in range(-20, 21):
            x, z = HEX * 1.5 * i, HEX * math.sqrt(3) * (j + 0.5 * (i % 2))
            d = beside(rows, x, z)
            aside = float(np.hypot(*np.maximum(np.abs(show - (x, z)) - TILE / 2, 0).T).min())
            far = 4.6 if z > 8 else 1.3 + min(1.2, max(0.0, abs(x) - 2.6) * 0.5) if z < -8 else 2.5  # in the south a bay, where the rivers meet
            if d < 0.35:
                high[i, j] = x, z, -0.09
            elif aside < 0.9:
                high[i, j] = x, z, STAGE
            elif d < 1.25:
                high[i, j] = x, z, -0.09 - rnd.choice((0.0, 0.07, 0.14))
            elif d < far and rnd.random() < 1.3 - (d - 1.25) / (far - 1.25) * 0.75:
                high[i, j] = x, z, max(SEA + 0.25, -0.8 - (d - 1.25) * 3.9 / (far - 1.25) - rnd.uniform(0, 0.9))
            elif d < far + 1.6 and z > -8 and rnd.random() < 0.16:
                high[i, j] = x, z, SEA + rnd.uniform(0.2, 1.0)
    under = {k for k, (x, z, _) in high.items() if beside(rows, x, z) == 0 and all((k[0] + a, k[1] + b) in high for a in (-1, 0, 1) for b in (-1, 0, 1))}  # the kitchen's floor lies on these
    return night(_basalt(high, rnd, HEX, under), lamps, dark=0.6)


def _basalt(high, rnd, size, unseen=()):
    """Six-sided columns side by side. high: (line, row) -> x, z and height of each; unseen: which of them aren't drawn."""
    c, ring = Clay(), [(size * math.cos(k * TAU / 6), size * math.sin(k * TAU / 6)) for k in range(6)]
    for (i, j), (x, z, y) in ((k, v) for k, v in high.items() if k not in unseen):
        stone, a = mix(("#56708c", "#4d6884", "#637c96")[rnd.randrange(3)], "#7f8aa6", 0.25 * rnd.randrange(3) / 2), i % 2
        top, rim = ([(x + s * u, y - low, z + s * v) for u, v in ring] for s, low in ((0.86, 0), (1.0, 0.07)))
        flat = np.array([[(x, y, z), top[k], top[(k + 1) % 6]] for k in range(6)])
        half = (flat + np.roll(flat, -1, 1)) / 2  # each of the six in four, so that light falls softly on it
        flat = np.concatenate([half, *(np.stack([flat[:, k], half[:, k], half[:, k - 1]], 1) for k in range(3))])
        c.add(flat, np.tile((0.0, 1.0, 0.0), (24, 3, 1)), stone, 0.25)
        beyond = (i + 1, j + a), (i, j + 1), (i - 1, j + a), (i - 1, j + a - 1), (i, j - 1), (i + 1, j + a - 1)
        for k in range(6):
            m, out = (k + 1) % 6, np.array([math.cos((k + 0.5) * TAU / 6), 0.0, math.sin((k + 0.5) * TAU / 6)])
            c.add([[top[k], rim[k], rim[m]], [top[k], rim[m], top[m]]], np.tile(out * 0.6 + (0, 0.8, 0), (2, 3, 1)), mix(stone, "#c8d6f0", 0.3), 0.3)
            low = high.get(beyond[k], (0, 0, SEA))[2] - 0.1
            if low < y - 0.08 and any(out @ (a - x, 0, b - z) > -0.05 * math.hypot(a - x, b - z) for a, b in EYES):  # only what a camera can see
                levels = np.linspace(y - 0.07, low, max(2, int((y - low) / 0.8) + 1))
                p, q = rim[k], rim[m]
                for u, v in zip(levels, levels[1:]):
                    c.add([[(p[0], u, p[2]), (p[0], v, p[2]), (q[0], v, q[2])], [(p[0], u, p[2]), (q[0], v, q[2]), (q[0], u, q[2])]], np.tile(out, (2, 3, 1)), mix(stone, "#1c2444", 0.3), 0.2)
    return c


CLIFF = 1.0  # size of the columns in the north and beyond the rivers


def _wall():
    """The columns behind the stage, where the trench rises: (line, row) -> x, z, height."""
    rnd, high = random.Random(9), {}
    for i in range(-12, 13):
        for j in range(6, 17):
            x, z = CLIFF * 1.5 * i, CLIFF * math.sqrt(3) * (j + 0.5 * (i % 2))
            foot = 13.2 + 2.2 * float(_noise(np.array(x + 60), np.array(3.0), 4.0, 3))
            if z > foot:
                high[i, j] = x, z, min(2.6, SEA + 0.5 + (z - foot) * 0.5 + 2.0 * float(_noise(np.array(x + 60), np.array(z), 3.0, 4)) + rnd.uniform(0, 0.7))
    for i in (-15, -14, -13, 13, 14, 15):  # at its ends it falls to the rivers, behind the smokers and the town's hill
        for j in range(8, 17):
            x, z = CLIFF * 1.5 * i, CLIFF * math.sqrt(3) * (j + 0.5 * (i % 2))
            low = 1 - (abs(i) - 12) / 4
            if z > (22.8 + 1.5 * (i - 12) if i > 0 else 13.5 + 5 * (abs(i) - 12)) and rnd.random() < low + 0.35:
                high[i, j] = x, z, SEA + 0.25 + (0.6 + (z - 14) * 0.5) * low * rnd.uniform(0.6, 1.2)
    return high


BANKS = [  # groups of columns beyond the rivers: x and z of their middle, how far they reach, how high
    (-33.0, 16.5, 2.4, 2.0), (-39.5, 17.5, 3.4, 3.2), (-36.6, 2.2, 2.4, 1.4), (-33.0, -4.0, 2.2, 1.2), (-41.5, -5.0, 3.4, 2.6), (-31.0, -12.5, 2.6, 1.7), (-38.5, -14.5, 3.0, 2.2), (-21.5, -16.0, 2.4, 1.3), (-12.0, -17.4, 2.6, 1.6), (-4.8, -17.0, 1.7, 0.8),
    (34.8, 17.6, 2.4, 2.0), (40.0, 17.0, 3.4, 3.0), (38.0, 1.8, 2.4, 1.3), (32.8, -6.0, 2.4, 1.4), (41.5, -3.0, 3.4, 2.6), (29.5, -14.0, 2.5, 1.6), (38.0, -13.5, 3.0, 2.2), (19.5, -16.8, 2.4, 1.3), (10.4, -17.6, 2.6, 1.6), (5.2, -16.8, 1.6, 0.8),
    (38.5, 26.0, 3.2, 2.4), (-38.5, 26.0, 3.2, 2.4), (-28.5, 30.4, 2.4, 2.4), (28.5, 30.4, 2.4, 2.4), (-49.6, 10.3, 2.3, 2.2), (49.6, 12.2, 2.3, 2.2)]  # from under the last four spring the rivers and the streams that join them


def _far_columns():
    """The columns of BANKS: (line, row) -> x, z, height."""
    rnd, high = random.Random(14), {}
    for x0, z0, wide, tall in BANKS:
        for i in range(math.ceil((x0 - wide) / 1.5 / CLIFF), math.floor((x0 + wide) / 1.5 / CLIFF) + 1):
            for j in range(math.floor((z0 - wide) / math.sqrt(3) / CLIFF) - 1, math.ceil((z0 + wide) / math.sqrt(3) / CLIFF) + 1):
                x, z = CLIFF * 1.5 * i, CLIFF * math.sqrt(3) * (j + 0.5 * (i % 2))
                off = math.hypot(x - x0, z - z0) / wide
                if off < 1 and rnd.random() < 1.7 - off:
                    high[i, j] = x, z, SEA + 0.2 + tall * (1 - off ** 1.5) * rnd.uniform(0.75, 1.1) + rnd.uniform(0, 0.3)
    return high


def far_lights():
    """Small lamps that others have set on the cliff and beyond the rivers: warm in the west, cold in the east. (x, y, z, colours)"""
    rnd = random.Random(21)
    places = sorted((v for v in _wall().values() if v[1] < 23 and abs(v[0]) < 18.5), key=lambda v: rnd.random())[:22]
    places += [q for x0, z0, wide, _ in BANKS for q in sorted((v for v in _far_columns().values() if math.hypot(v[0] - x0, v[1] - z0) < wide), key=lambda v: v[2] + rnd.uniform(0, 1.2))[-2 if wide > 2.5 else -1:]]
    return [(x + rnd.uniform(-0.3, 0.3), y, z, (WARM if x < 0 else COLD)[rnd.randrange(4)]) for x, z, y in places]


def _set(c, lamps):
    """These small lamps, put on c."""
    for i, (x, y, z, tones) in enumerate(lamps):
        r = (0.2, 0.14, 0.17)[i % 3]
        c.ball((x, y + r, z), (r, r * 1.25, r), tones[1], 2, gloss=GLOW).ball((x, y + r * 1.1, z - r * 0.35), (r * 0.62, r * 0.8, r * 0.7), tones[2], 1, gloss=GLOW)
    return c


def cliff(lamps=()):
    """The north side of the trench: basalt that rises in steps, with far lamps on it."""
    return _set(night(_basalt(_wall(), random.Random(6), CLIFF), lamps, dark=0.42), far_lights()[:22])


def banks(lamps=()):
    """The land beyond the rivers, for Chef Cam: groups of columns with lamps on them."""
    return _set(night(_basalt(_far_columns(), random.Random(3), CLIFF), lamps, dark=0.5), far_lights()[22:])


# ---- the festival's lanterns round the kitchen
WARM = lights.EMBER, lights.GOLD, ("#d8281c", "#ff5a2e", "#ffb060"), lights.FIRE  # three tones each: edge, body, heart
COLD = lights.SEA, lights.VIOLET, lights.LEAF, lights.PINK


SAG = 0.45  # how low the cord of a garland hangs between two posts


def _hung(way):
    """Where the lanterns of a garland hang, about 1.6 m apart: way are the tops of its posts, (x, y, z)."""
    out = []
    for a, b in zip(np.array(way, float), np.array(way, float)[1:]):
        n = max(1, round(np.linalg.norm(b - a) / 1.6))
        out += [a + (b - a) * t - (0, 4 * SAG * t * (1 - t), 0) for t in (np.arange(n) + 0.5) / n]
    return out


def garland(way, colours):
    """Posts with a cord from top to top, paper lanterns hanging on it in turn round, wide and long."""
    c, cord = Clay(), "#3a2c44"
    for x, y, z in way:
        c.tube([(x, -0.15, z), (x, (y - 0.15) / 2, z), (x, y, z)], [0.09, 0.07, 0.055], "#8a5a3c", 7, 0.3).ball((x, y + 0.05, z), 0.11, "#ffc23a", 1, gloss=0.8)
    for a, b in zip(np.array(way, float), np.array(way, float)[1:]):
        c.tube([a + (b - a) * t - (0, 4 * SAG * t * (1 - t), 0) for t in np.linspace(0, 1, 9)], 0.022, cord, 4)
    for i, p in enumerate(_hung(way)):
        r, h, fat = ((0.1, 0.17, 2.2), (0.115, 0.13, 2.6), (0.08, 0.2, 4.0))[i % 3]
        lamp = lights.lantern(r, h, colours[i % len(colours)], 7, tassel=False, fat=fat)
        lamp.put(Clay().tube([(0, 0.01, 0), (0, -0.055, 0)], [0.012, 0.02], colours[i % len(colours)][0], 5, 0.4))
        c.put(lamp, p - (0, h * 3.6, 0), yaw=20 * i, scale=3.6)
    return c


def garland_lamps(way, colours):
    """The light of a garland, for LAMPS."""
    return [(x, y - 0.25, z, 2.6, colours[i % len(colours)][1], 0.5) for i, (x, y, z) in enumerate(_hung(way))]


def tea_lights(places, colours):
    """Small lamps in shells of stone along the south rim, where nothing may stand high: (x, y, z)."""
    c = Clay()
    for i, (x, y, z) in enumerate(places):
        tone = colours[i % len(colours)]
        c.put(Clay().lathe([(0.1, 0), (0.17, 0.05), (0.2, 0.15), (0.17, 0.16)], "#7c86a0", 8, gloss=0.3), (x, y, z))
        c.put(Clay().ball((0, 0.17, 0), (0.15, 0.1, 0.15), tone[1], 2, gloss=GLOW).ball((0, 0.22, -0.03), (0.085, 0.07, 0.085), tone[2], 1, gloss=GLOW), (x, y, z))
    return c


# ---- what stands here and how: for the level's module, together with that of the other modules
_west, _north = [(-17.4, 2.3, -4.5), (-17.4, 2.3, 0.0), (-17.4, 2.3, 4.5), (-16.9, 2.3, 8.6)], [(-14.6, 2.3, 10.0), (-10.8, 2.3, 10.0), (-7.7, 2.3, 9.9)]
_east, _north_east = ([(-x, y, z) for x, y, z in way] for way in (_west, _north))
GARLANDS = {"garland west": (_west, WARM), "garland north west": (_north, WARM), "garland east": (_east, COLD), "garland north east": (_north_east, COLD)}
SMALL = [(x, -0.12, -10.1) for x in (-7.4, -4.4, -1.5, 1.5, 4.4, 7.4)]  # the tea lights
LAMPS = [(0, SEA + 0.5, -11.4, 5, "#ff9ad0", 0.3), *((x, y + 0.3, z, 2.0, "#ffd84f" if x < 0 else "#5ff0ff", 0.5) for x, y, z in SMALL), *(lamp for way, colours in GARLANDS.values() for lamp in garland_lamps(way, colours)), *((x, y + 0.3, z, 2.6, tones[1], 0.6) for x, y, z, tones in far_lights())]


def scenery(rows, lamps):
    """Mesh name -> its shape. rows() gives the kitchen's rows; lamps are all that stand still, those of the other modules too."""
    return {
        "trench floor": lambda: floor(rows(), "#8d969d", "#838c93"), "columns": lambda: columns(rows(), lamps), "trench bed": lambda: sea_floor(lamps), "trench haze": lambda: haze(lamps), "cliff": lambda: cliff(lamps), "far banks": lambda: banks(lamps),
        "river of fire": lambda: _joined(WEST, FAR_WEST, ("#8a1f10", "#e8481a", "#ff8a2a", "#ffd04a"), 1), "river of sparks": lambda: _joined(EAST, FAR_EAST, ("#0f4a8a", "#1a8ad0", "#38c8f0", "#b8f6ff"), 2),
        "river of dusk": lambda: river(AWAY, ("#2c1a6e", "#5a35c0", "#a070ff", "#ecd8ff"), lambda x, z: np.interp(z, (-16.5, -13.2, -11.5), (1.0, 2.3, 0.9)), 4, (-29, -21)), "whirl": whirl,
        "tea lights": lambda: tea_lights(SMALL, [WARM[1]] * 3 + [COLD[0]] * 3), **{name: (lambda way=way, colours=colours: garland(way, colours)) for name, (way, colours) in GARLANDS.items()}}


ON_DECK = [(name, 0, 0, 0, 0) for name in ("trench floor", "columns", "cliff", "far banks", "trench haze", "tea lights", *GARLANDS)]
ON_WATER = [*((name, 0, 0, 0, 1) for name in ("trench bed", "river of fire", "river of sparks")), ("river of dusk", 0, 0, 0, 1, 0.004)]  # its layers lie between theirs
SWAY = [("whirl", 60, 0, motion.spin((0, SEA + 0.08, -10.95)))]
