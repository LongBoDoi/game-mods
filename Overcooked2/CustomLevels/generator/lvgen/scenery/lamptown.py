"""The town of the lantern folk in the north-east of Lantern Festival: houses of jellyfish, glass sponges and a snail's shell, a street with stalls, and the moon bridge.
What stands still is modelled where it stands: x and z are the level's, y counts from the sea floor. Houses, stalls and people face -z."""
import functools
import math
import random

import numpy as np

from lvgen import motion
from lvgen.scenery import lights, trench
from lvgen.clay import GLOW, TAU, Clay, curve, mix, rgb, rot
from lvgen.scenery.lampfolk import carp_lantern, lampling, ring, round_lantern, star_lantern
from lvgen.scenery.trench import SEA

VIOLET, CYAN, MINT, ROSE = ("#6a34c4", "#b98aff", "#f0e2ff"), ("#1a6fb8", "#54c4f2", "#d2f6ff"), ("#17867a", "#5cdcb6", "#d8ffec"), ("#a8347e", "#ff7fbc", "#ffdcee")  # dark, body, light
STONE, SAND, WOOD, BRASS = "#7c84c4", "#d8cfee", "#d69a62", "#ffc23a"

LAMPS = [
    (22.6, SEA + 0.8, 7.9, 3.4, "#ff9a3a", 0.8), (23.2, SEA + 4.0, 8.8, 2.8, "#ffb84a", 0.35), (23.8, SEA + 6.0, 9.6, 3.2, "#ff9ccb", 0.5),  # the pagoda: its door, its second floor, its top
    (24.2, SEA + 0.6, 8.0, 2.6, "#ff9a3a", 0.6),  # the snail's house
    (23.1, SEA + 0.5, 1.9, 3.4, "#ff9a3a", 0.9), (23.3, SEA + 0.5, 5.3, 3.2, "#ff8a5a", 0.8),  # the stalls
    (25.3, SEA + 2.9, 11.2, 2.8, "#ffd060", 0.4), (28.2, SEA + 2.7, 11.6, 2.8, "#ffd060", 0.4),  # the bridge
    (20.4, SEA + 4.4, 13.4, 2.8, "#8affc8", 0.4), (23.4, SEA + 5.6, 15.4, 2.8, "#5ff0ff", 0.4),  # the towers
    (20.5, SEA + 3.0, 12.3, 3.2, "#ffc45a", 0.7),  # the cord over the stairs
]
SUN = np.array((0.31, 0.92, 0.24))  # where the game's own light comes from


def _up(n, sun):
    """Normals that turn away from the sun bent up: the game's own light comes from behind and would leave what the player sees in the dark."""
    n = n + np.clip(-0.1 - 2.2 * (n @ sun), 0, 1)[..., None] * (0, 1.3, 0)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


def _night(c, at=(0, SEA, 0), yaw=0, dark=0.5, near=(), sun=SUN):
    """At night, by the light of the town, of what shines near this model and, less than elsewhere, of the river: its cyan makes warm colours grey.
    The sides that turn away from the game's own light are painted brighter."""
    p, n, colour, gloss = c.arrays()
    lit = trench.night(c, [*LAMPS, *near], at, yaw, dark, rivers=0.4).arrays()[2]
    sun = rot(yaw).T @ sun
    i, k = np.arange(len(p)), np.linalg.norm(p - np.roll(p, -1, 1), axis=2).argmax(1)
    face = (n[i, k] + n[i, (k + 1) % 3]) / 2  # in the middle of its longest side, which a triangle shares with the other half of its field: both get the same light
    bent, sunny = _up(face, sun), face @ sun
    day = 0.4 + 0.08 * bent[:, 1] + 0.62 * np.where(sunny > 0, sunny, 0.37 * np.maximum(bent @ sun, 0))
    lit = lit * np.where(gloss < GLOW, np.clip(0.95 / day, 1, 2.2) ** 0.85, 1)[:, None]
    eyes = (colour.min(1) > 0.97) & (gloss > 0.75)  # their white stays white
    out = Clay()
    out.p, out.n, out.g = [p], [_up(n, sun)], [np.where(eyes, GLOW, gloss)]
    out.c = [np.where(eyes[:, None], (0.85, 0.875, 0.95), lit / np.maximum(lit.max(1, keepdims=True), 1))]
    return out


def _turning(c, dark):
    """The same for what turns round as it moves: all its sides alike, by a warm light from above."""
    return _night(c, (0, 0, 0), 0, dark, [(0, 4, 0, 6, "#ffd0a0", 0.9)], np.array((0, 1, 0)))


def _look(x, z):
    """The yaw of somebody here who looks at the player."""
    return math.degrees(math.atan2(x, z + 18))


# ---- what the houses are made of
def _spun(rows, n, colour, push=None, gloss=0.3):
    """A round shape: rows are (radius, height) from the bottom to the top; push(angle, radius, height) may bend them; colour(i, j): of the field i round and j up."""
    push = push or (lambda b, r, y: (r, y))
    pts = [[(r * math.cos(b), y, r * math.sin(b)) for r, y in (push(b, *row) for row in rows)] for b in np.arange(n) * TAU / n]
    return Clay().grid(pts, np.array([[rgb(colour(i, j)) for j in range(len(rows) - 1)] for i in range(n)]), gloss, wrap_u=True)


def _on(c, thing, r, turn, y):
    """Puts something that faces -z on a round wall, turn degrees to the right of its front."""
    a = math.radians(turn)
    return c.put(thing, (r * math.sin(a), y, -r * math.cos(a)), yaw=-turn)


def _light(r, frame=None):
    """A round window full of light that faces -z."""
    c = Clay()
    for k, (q, tone) in enumerate(zip((1.0, 0.8, 0.45), lights.GOLD)):
        c.put(Clay().lathe([(r * q, 0), (0, r * 0.12)], tone, 14, gloss=GLOW), (0, -r * 0.1 * k, -r * 0.05 * k), pitch=-90)
    if frame:
        c.put(ring(r, r * 0.2, frame, 14))
        for x, y in (r, 0), (0, r):
            c.tube([(-x, -y, -r * 0.26), (x, y, -r * 0.26)], r * 0.08, frame, 4)
    return c


def _door(w, h, frame):
    """An open door, round at its top, that faces -z: light falls out of it."""
    c, a = Clay(), np.linspace(0, math.pi, 9)
    arch = lambda s: [(-w / 2 * s, 0), *((-w / 2 * s * math.cos(b), (h - w / 2 + w / 2 * math.sin(b)) * s) for b in a), (w / 2 * s, 0)]
    for k, (s, tone) in enumerate(zip((1, 0.76, 0.48), lights.GOLD)):
        edge, z = arch(s), -0.03 * k
        c.add([[(0, h * s * 0.3, z), (*p, z), (*q, z)] for p, q in zip(edge, edge[1:] + edge[:1])], np.tile((0.0, 0.0, -1.0), (len(edge), 3, 1)), tone, GLOW)
    return c.tube([(*p, 0) for p in arch(1.06)], 0.1 * w, frame, 6, 0.4)


def _bell(r, tones, high=0.55, lobes=12, clover=True, lamps=True):
    """The bell of a jellyfish as a roof, high * r high. Its edge, at y = 0, shines; clover: four rings shine in its middle; lamps: small ones hang on its front."""
    dark, body, light = tones
    rows = curve([(0.8, -0.05), (0.97, -0.1), (1.04, 0.02), (0.96, 0.33 * high), (0.78, 0.63 * high), (0.52, 0.86 * high), (0.26, 0.97 * high), (0.0, high)], 15)
    top = lambda q: r * float(np.interp(q, rows[::-1, 0], rows[::-1, 1]))

    def push(b, q, y):
        edge, flap = max(0.0, (q - 0.6) / 0.44) ** 2, abs(math.sin(lobes * b / 2)) ** 0.8
        return r * q * (1 - 0.1 * edge * (1 - flap)), r * (y - 0.12 * edge * flap)
    c = _spun(rows[5:], lobes * 4, lambda i, j: mix(mix(body, dark, 0.1 + 0.5 * j / 9), light, 0.4 * max(0, 1 - j / 4) + 0.3 * max(0, j - 5) / 4 + (0.22 if i % 4 in (1, 2) else 0)), push, 0.5)
    c.put(_spun(rows[1:6], lobes * 4, lambda i, j: mix(light, body, (1, 0.8, 0.0, 0.45)[j]), push, GLOW))
    for a in np.arange(4) * TAU / 4 if clover else ():
        ring = []
        for b in np.arange(18) * TAU / 16:  # its point is towards the middle
            q, w = 0.34 + 0.23 * math.cos(b), 0.17 * math.sin(b) * (1 + 0.4 * math.cos(b))
            x, z = q * math.cos(a) - w * math.sin(a), q * math.sin(a) + w * math.cos(a)
            ring.append((x * r, top(math.hypot(x, z)) + 0.02 * r, z * r))
        c.tube(ring, 0.045 * r, lights.PINK[1], 6, GLOW, cap=False)
    front = [b for b in (np.arange(lobes) + 0.5) * TAU / lobes if lamps and math.sin(b) < -0.3 and abs(math.cos(b)) > 0.2]
    return c.put(lights.lamps([(r * math.cos(b), -0.24 * r - 0.06, r * math.sin(b)) for b in front], 0.1))


def _wall(r, h, tones):
    """The round wall under a bell, with soft folds like the foot of an anemone."""
    dark, body, light = tones
    rows = curve([(1.16, -0.1), (1.12, 0.05), (1.0, 0.22), (1.03, 0.55), (0.98, 0.85), (0.9, 1.05)], 9)
    return _spun(rows, 40, lambda i, j: mix(mix(body, light, 0.75), dark, 0.5 if j == 0 else 0.22 if i % 4 == 0 else 0), lambda b, q, y: (r * q * (1 + 0.03 * math.cos(10 * b)), h * y))


def _jelly_house(r, h, tones, wall):
    """A house under the bell of a jellyfish."""
    c = _wall(r * 0.78, h, wall).put(_bell(r, tones), (0, h * 0.98, 0), pitch=-4)
    c.put(_door(r * 0.5, h * 0.66, tones[0]), (0, 0.02, -r * 0.88))
    for turn in (-52, 52):
        _on(c, _light(r * 0.18, tones[0]), r * 0.81, turn, h * 0.5)
    return c


def _balcony(r, tones):
    """A round balcony with a rail."""
    dark, body, light = tones
    c = Clay().lathe([(r, -0.08), (r * 1.04, 0), (r, 0.05), (0.6 * r, 0.05)], [dark, body, light], 28)
    for a in np.arange(14) * TAU / 14:
        c.tube([(r * math.cos(a), y, r * math.sin(a)) for y in (0.05, 0.36)], 0.035, body, 5)
    return c.put(ring(r, 0.05, light, 28), (0, 0.38, 0), pitch=90)


def _pagoda():
    """The moon pagoda: two floors under the bells of two jellyfish, a child on its balcony. Its great lamp stands on top, see crown()."""
    c = _wall(1.35, 2.0, CYAN).put(_bell(1.75, VIOLET, 0.36, 14, clover=False), (0, 1.95, 0))
    c.put(_door(0.95, 1.35, VIOLET[0]), (0, 0.02, -1.52))
    c.put(_wall(0.9, 1.8, MINT), (0, 2.25, 0)).put(_bell(1.25, ROSE, 0.42, clover=False), (0, 4.0, 0))
    c.put(_balcony(1.22, ROSE), (0, 2.6, 0))
    _on(c, Clay().put(lampling("#ff8a9a", robe="#ffe08a", arms=(0.9, 0.0)), scale=0.5), 1.02, -30, 2.65)
    for turn in (-55, 55):
        _on(c, _light(0.32, VIOLET[0]), 1.4, turn, 1.0)
    for turn in (-66, 0, 66):
        _on(c, _light(0.28, ROSE[0]), 0.94, turn, 3.3)
    return c


def crown():
    """The great lamp on the pagoda, which turns: the shadows of fish swim round on its light, under a third bell."""
    c = Clay().lathe([(0.46, -0.1), (0.53, 0.3), (0.53, 0.6), (0.46, 0.95)], [lights.GOLD[1], lights.GOLD[2], lights.GOLD[1]], 18, gloss=GLOW)
    for turn in range(0, 360, 90):
        fish = Clay().ball((0, 0, 0), (0.15, 0.1, 0.03), VIOLET[0], 2)
        for s in (-1, 1):
            fish.ball((-0.19, s * 0.05, 0), (0.09, 0.045, 0.02), VIOLET[0], 1, roll=-s * 35)
        _on(c, fish, 0.55, turn, 0.42)
    for y in (0.0, 0.85):
        c.lathe([(0.54, y - 0.05), (0.58, y), (0.54, y + 0.05)], ROSE[0], 18)
    c.put(_bell(0.74, ("#7a2fc0", "#c88aff", "#fff0fa"), 0.6, 10, lamps=False), (0, 0.95, 0))
    return _turning(c, 0.75)


def _sponge(r, h, tones, fire, windows):
    """A glass sponge as a tower: a vase in a net of crossing ribs, which ends in a round lamp. windows: (degrees to the right of its front, height as a share)."""
    dark, body, light = tones
    rows = curve([(0.78, -0.05), (0.8, 0.05), (1.0, 0.32), (0.98, 0.6), (0.8, 0.84), (0.9, 0.95), (1.05, 1.0)], 15)
    wide = lambda y: float(np.interp(y, rows[:, 1], rows[:, 0]))
    c = _spun(rows, 26, lambda i, j: mix(mix(dark, body, 0.3 + 0.5 * j / 14), fire[1], 0.35 * max(0, j - 8) / 6), lambda b, q, y: (r * q, h * y))
    for k in range(10):
        a, way = k * TAU / 5, 1 if k < 5 else -1
        c.tube([((wide(y) + 0.03) * r * math.cos(a + way * 3.4 * y), y * h, (wide(y) + 0.03) * r * math.sin(a + way * 3.4 * y)) for y in np.linspace(0.02, 0.95, 13)], 0.065, light, 5, 0.4, cap=False)
    c.tube([(r * (1.12 + 0.07 * math.cos(9 * b)) * math.cos(b), h + 0.05 * math.sin(9 * b), r * (1.12 + 0.07 * math.cos(9 * b)) * math.sin(b)) for b in np.arange(56) * TAU / 54], 0.1, light, 6, 0.4, cap=False)
    dome = lambda b: (0.95 * r * math.cos(b), h + 0.8 * r * math.sin(b))
    c.put(Clay().lathe([dome(b) for b in np.linspace(0, math.pi / 2, 7)], [mix(body, fire[0], 0.6), fire[0], mix(*fire[:2], 0.5), fire[1], fire[1], fire[2]], 20, gloss=GLOW))
    for a in np.arange(3) * TAU / 6:
        c.tube([(q * math.cos(a), y + 0.03, q * math.sin(a)) for q, y in map(dome, np.linspace(0, math.pi, 11))], 0.055, dark, 5, 0.4, cap=False)
    for turn, y in windows:
        _on(c, _light(0.2, light), r * wide(y) + 0.06, turn, h * y)
    return c


def _snail(r, tones):
    """The shell of a snail on its edge, which somebody lives in: its mouth is the door, windows follow its coil. About 1.45 r high."""
    dark, body, light = tones
    turns, t = 3.3, np.linspace(0, 1, 80)
    size = 2.4 ** (turns * (t - 1))
    a = math.radians(238) + TAU * turns * (1 - t)
    out = np.clip((t - 0.93) / 0.07, 0, 1) ** 2
    path = np.stack([0.6 * r * size * np.cos(a), 0.6 * r * size * np.sin(a) + 0.84 * r, -0.4 * r * (1 - size) - 0.42 * r * out], 1)
    fat = 0.3 * r * size * (1 + 0.15 * out)
    away = np.stack([np.cos(a), np.sin(a), 0 * a], 1)
    d = np.gradient(path, axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    side = np.cross(d, away)
    side *= -np.sign(side[:, 2:]) / np.linalg.norm(side, axis=1, keepdims=True)
    away = np.cross(side, d) * np.sign(np.einsum("ij,ij->i", np.cross(side, d), away))[:, None]
    b = np.linspace(0, TAU, 15)
    normal = away[:, None] * np.cos(b)[None, :, None] + side[:, None] * np.sin(b)[None, :, None]
    tone = lambda i, j: mix(mix(light, body, 0.25 + 0.75 * t[i]), dark, 0.75 * abs(math.cos((b[j] + b[j + 1]) / 2)) ** 3 + (0.18 if i % 6 < 2 else 0))
    c = Clay().grid(path[:, None] + normal * fat[:, None, None], np.array([[tone(i, j) for j in range(14)] for i in range(79)]), 0.5, normals=normal)
    turned = dict(yaw=math.degrees(math.atan2(-d[-1][0], -d[-1][2])), pitch=math.degrees(math.asin(d[-1][1])))
    c.put(ring(1.05, 0.17, light, 18).put(_light(1), (0, 0, 0.1)), path[-1], scale=fat[-1], **turned)
    for q in (0.71, 0.785, 0.85, 0.92):
        i = round(q * 79)
        c.put(_light(fat[i] * 0.5, light), path[i] + side[i] * fat[i] * 1.06, pitch=8)
    return c


# ---- the ground
def _pillow(rx, rz, h, seed):
    """A flat rock with round edges and sand on its top."""
    k = [random.Random(seed + i).uniform(0, TAU) for i in range(3)]
    blob = lambda b: 1 + 0.05 * math.sin(2 * b + k[0]) + 0.05 * math.sin(3 * b + k[1]) + 0.03 * math.sin(5 * b + k[2])
    rows = (1.05, -0.1), (1.08, 0.3 * h), (1.05, 0.7 * h), (0.98, 0.93 * h), (0.9, h), (0.76, h), (0.62, h), (0.47, h), (0.32, h), (0.16, h), (0.0, h)
    c = _spun(rows, 44, lambda i, j: STONE if j < 2 else mix(STONE, SAND, 0.5) if j < 4 else SAND, lambda b, q, y: (q * blob(b), y), 0.15)
    return Clay().put(c, scale=(rx, 1, rz))


def _path(way):
    """A trodden path over the sea floor along the points (x, z), brighter in its middle; it begins as a point."""
    line, turn = trench.along(way, 0.25)
    side = np.stack([turn[:, 1], -turn[:, 0]], 1)
    half = 0.7 * (1 + 0.12 * np.sin(np.arange(len(line)) * 0.55)) * np.clip((np.arange(len(line)) + 0.2) / 8, 0, 1) ** 0.7
    pts = [[(p[0] + s[0] * q * w, 0.035, p[1] + s[1] * q * w) for q in (-1, -0.75, 0, 0.75, 1)] for p, s, w in zip(line, side, half)]
    return Clay().grid(pts, np.array([[rgb(mix("#ffdcae", "#4a5a9a", k)) for k in (0.6, 0.1, 0.1, 0.6)]] * (len(line) - 1)), 0.1, normals=np.tile((0.0, 1.0, 0.0), (len(line), 5, 1)))


def _stairs(steps, wide):
    """Steps, each a flat round slab: (x, y, z) of their tops."""
    c = Clay()
    for x, y, z in steps:
        c.put(Clay().lathe([(0.99, -0.3), (1.0, -0.06), (0.93, 0.0), (0.6, 0.0), (0, 0.0)], [mix(STONE, "#2a2a60", 0.4), "#ffe8c8", "#d8b898", "#d8b898"], 24), (x, y, z), scale=(wide, 1, 0.7 * wide))
    return c


# ---- the town
def ground():
    """The hill of the town, its stairs, the street and the rocks on the other bank."""
    c = Clay()
    for i, (x, z, rx, rz, h) in enumerate(((22.9, 10.7, 1.75, 1.6, 0.5), (21.6, 15.6, 2.0, 2.4, 1.4), (21.3, 20.2, 2.1, 2.6, 2.5), (29.7, 16.0, 1.9, 1.7, 0.4), (28.6, 19.5, 1.5, 1.4, 0.6))):
        c.put(_pillow(rx, rz, h, 7 * i), (x, 0, z))
    c.put(_path([(22.6, 1.7), (22.8, 2.8), (23.1, 4.6), (22.8, 6.4), (22.9, 7.9)]))
    c.put(_stairs([(22.95, 0.17, 8.4), (22.95, 0.34, 8.8), (22.95, 0.5, 9.2)], 0.95))
    c.put(_stairs([(21.35 - 0.06 * k * k, 0.28 * (k + 1), 12.1 + 0.36 * k) for k in range(5)], 0.62))
    return _night(c, near=[(20.8, SEA + 2.6, 11.4, 3.2, "#ffc870", 0.9)])


def houses():
    """The houses that stand in front."""
    c = Clay()
    c.put(_pagoda(), (22.9, 0.48, 10.7), yaw=2, roll=5)
    c.put(_snail(1.8, ROSE), (25.5, -0.1, 9.2), yaw=30, roll=4)
    c.put(_sponge(0.75, 3.4, MINT, lights.SEA, ((-20, 0.4), (30, 0.6))), (20.2, 0, 13.4), yaw=20, roll=8)
    return _night(c, dark=0.55, near=[(24.6, SEA + 2.6, 7.4, 3.2, "#ff80b8", 0.5), (22.6, SEA + 4.4, 7.8, 4.2, "#d8a8ff", 0.5), (22.1, SEA + 4.0, 8.9, 2.4, "#ffb8e8", 1.0)])


def houses_behind():
    """The houses up on the hill and on the other bank."""
    c = Clay()
    c.put(_sponge(0.8, 3.8, CYAN, lights.SEA, ((-10, 0.35), (30, 0.6))), (23.3, 0.6, 15.8), yaw=20, roll=7)
    c.put(_jelly_house(1.4, 1.7, ROSE, VIOLET), (21.0, 1.4, 16.4), yaw=20, roll=6)
    c.put(_jelly_house(1.5, 1.8, CYAN, MINT), (21.6, 2.5, 20.4), yaw=20, roll=6)
    c.put(_jelly_house(1.5, 1.7, MINT, ROSE), (29.6, 0.4, 16.0), yaw=30, roll=6)
    c.put(_sponge(0.8, 4.0, VIOLET, lights.VIOLET, [(-10, 0.4)]), (28.4, 0.6, 19.4), yaw=20, roll=7)
    return _night(c, dark=0.45)


def _over(x, y=0.0):
    """Where in the level a point of the bridge is, x from its highest place and y over its planks. In the west (-2.3) it begins on the terrace of the pagoda, in the east (3) on the bank."""
    low, end = (0.5, -2.3) if x < 0 else (0.0, 3.0)
    return 26.5 + 0.99 * x, low + (2.0 - low) * math.cos(math.pi / 2 * x / end) ** 2 + y, 12.0 + 0.14 * x


def bridge():
    """The moon bridge over the river of sparks, so high that the lotus lanterns pass under it, with two lamps on it. The paper boats are too high for it."""
    c, xs, wide = Clay(), np.linspace(-2.3, 3.0, 23), 0.65
    red, dark = "#ff6f6a", "#a8324e"
    side = lambda x, s, y: np.add(_over(x, y), (-0.14 * s, 0, 0.99 * s))  # s metres to the north of its middle
    c.grid([[side(x, s, 0.12) for s in np.linspace(-wide, wide, 5)] for x in xs], np.array([[rgb(mix(red, "#ffd0b0", 0.35 * (i % 2)))] * 4 for i in range(22)]), 0.3)
    for s in (-wide, wide):
        c.tube([side(x, s, 0.02) for x in xs], 0.13, dark, 7, 0.3).tube([side(x, s, 0.62) for x in xs], 0.06, "#ff8f80", 6, 0.6)
        for x in xs[1::2]:
            c.tube([side(x, s, 0), side(x, s, 0.62)], 0.05, red, 6)
        for x in xs[[0, -1]]:
            c.tube([side(x, s, -0.3), side(x, s, 0.8)], 0.1, dark, 7)
    for x in (-1.5, 1.6):
        c.tube([side(x, -wide, 0), side(x, -wide, 1.2)], [0.11, 0.07], dark, 7).put(lights.lantern(0.1, 0.16, lights.GOLD, 7, tassel=False), side(x, -wide, 1.15), scale=2.8)
    return _night(c, dark=0.6, near=[(x, SEA + 3.2, 11.6, 3.2, "#ffc880", 0.9) for x in (25.4, 28.2)])


# ---- the street
def _mooncake(r):
    """A moon cake with its flower."""
    rows = (0.95, 0.0), (1.0, 0.12), (1.0, 0.42), (0.9, 0.58), (0.72, 0.52), (0.4, 0.62), (0.2, 0.52), (0.0, 0.6)
    tone = lambda i, j: ("#c9782e", "#dc9440", "#f2ba66", "#dc9440", "#ffd68a" if i % 4 else "#dc9440", "#dc9440", "#ffe8b0")[j]
    return _spun(rows, 32, tone, lambda b, q, y: (r * q * (1 + 0.05 * q ** 6 * math.cos(16 * b)), r * y), 0.4)


def _counter():
    """A counter bent round the one who sells, with a cloth in soft folds."""
    a, h = np.radians(np.linspace(340, 200, 29)), 0.8
    rows = (0.86, 0.0), (0.86, h), (1.3, h - 0.05), (1.34, h - 0.12), (1.3, h - 0.3), (1.36, 0.0)
    pts = [[(r * math.cos(b), y, r * math.sin(b)) for r, y in ((q * (1 + 0.025 * math.sin(16 * b) * (y < h - 0.2 and q > 1)), y) for q, y in rows)] for b in a]
    return Clay().grid(pts, np.array([[rgb(k) for k in (ROSE[1], "#fff0dc", "#fff0dc", BRASS, ROSE[1])]] * 28), 0.3)


def _parasol():
    """The shell of a limpet as a parasol, its edge at y = 0."""
    dark, body, light = VIOLET
    rows = (0.96, -0.03), (1.03, 0.0), (0.9, 0.1), (0.68, 0.23), (0.42, 0.4), (0.18, 0.54), (0.0, 0.6)
    fold = lambda b, q, y: (1.3 * q * (1 - 0.08 * q * q * (1 - abs(math.cos(5 * b)) ** 0.7)), y)
    c = _spun(rows, 40, lambda i, j: mix(body, light, 0.85) if i // 4 % 2 == 0 and j else mix(body, dark, 0.0 if j else 0.4), fold)
    return c.ball((0, 0.6, 0), 0.12, BRASS, 2, gloss=0.8)


def cake_stall():
    """Moon cakes for the festival, under a parasol with a moon."""
    c = Clay().put(Clay().tube([(0, 0, 0), (0, 2.8, 0)], 0.08, WOOD, 8).put(_parasol(), (0, 2.1, 0), pitch=6), (0.05, 0, 0.8), roll=16)
    c.put(_counter())
    for b in np.radians((210, 240, 270, 300, 330)):
        c.put(_mooncake(0.27), (1.08 * math.cos(b), 0.77, 1.08 * math.sin(b)), yaw=math.degrees(b))
    return _night(Clay().put(c, CAKES, yaw=32), dark=0.75, near=CAKE_LIGHT)


def moon():
    """The sign of the moon cakes, which swings on the tip of the parasol."""
    return Clay().put(lights.moon(0.62, 0.2), (0, 0.45, 0), pitch=-55)


def bouquet():
    """Lanterns on sticks, like flowers in a vase; the sticks begin in the origin."""
    c = Clay()
    lamp = lambda colours, stick: Clay().tube([(0, 0, 0), (0, stick, 0)], 0.03, WOOD, 5).put(lights.lantern(0.1, 0.16, colours, 7, tassel=False), (0, stick, 0), scale=3)
    for roll, pitch, thing in (
            (4, 8, star_lantern(0.52, stick=1.7)), (30, 4, carp_lantern(0.62, stick=1.45)), (-31, 2, star_lantern(0.46, lights.PINK, 1.35)),
            (17, -8, lamp(lights.SEA, 1.2)), (-13, -10, lamp(lights.LEAF, 1.1)), (52, -6, lamp(lights.VIOLET, 1.1))):
        c.put(thing, roll=roll, pitch=pitch)
    return _night(c, (VASE[0], SEA + 0.45, VASE[2]), 34, 0.65)


def vase():
    """The tall basket of the one who sells lanterns."""
    c = _spun(curve([(0.34, 0), (0.44, 0.3), (0.36, 0.62), (0.46, 0.8), (0.36, 0.76), (0.0, 0.6)], 12), 24, lambda i, j: mix(WOOD, "#ffe6b0", 0.5 * (j % 2)) if j < 8 else "#5a3a4a")
    return _night(Clay().put(c, VASE), dark=0.7)


def _along(a, b):
    """How a cord from a to b is turned: its yaw and its roll."""
    return math.degrees(math.atan2(a[2] - b[2], b[0] - a[0])), math.degrees(math.asin((b[1] - a[1]) / math.dist(a, b)))


def cord(a, b, colours):
    """A cord with lanterns from the origin to the right, as long as the way from a to b (x, y, z)."""
    long, n = math.dist(a, b), len(colours)
    c, low = Clay(), lambda t: -2.8 * t * (1 - t)
    c.tube([(long * t, low(t), 0) for t in np.linspace(0, 1, 13)], 0.025, WOOD, 4)
    for i, tones in enumerate(colours):
        t = (i + 0.7) / (n + 0.4)
        c.put(lights.lantern(0.1, 0.15, tones, 7, tassel=False, fat=2.6), (long * t, low(t) - 0.5, 0), yaw=20 * i, scale=3.2)
    return _night(c, (a[0], a[1] + SEA, a[2]), _along(a, b)[0], 0.8)


def person(name):
    """One of the PEOPLE."""
    (x, y, z), turn, size, who = PEOPLE[name]
    return _night(Clay().put(lampling(**who()), scale=size), (x, y + SEA, z), _look(x, z) + turn, 0.85, CAKE_LIGHT)


def family():
    """A father who carries his child over the bridge; the child holds a star lantern."""
    c = lampling("#6fd86a", "#f4ffd8", "#7a4ae0", arms=(0.3, 0.3))
    c.put(lampling("#ff9ac8", "#fff0f4", "#ff5a4a", holds=(star_lantern(0.5, stick=0.7), None), arms=(0.6, 0.6)), (0, 1.22, 0.12), scale=0.6)
    return _turning(c, 0.8)


def follower():
    """His older child, with a carp lantern."""
    return _turning(Clay().put(lampling("#ff7a5a", robe="#2f9ad0", holds=(carp_lantern(0.6), None), arms=(0.9, 0.2)), scale=0.7), 0.8)


def _walk(behind):
    """What clip() is told for one of a family that walks the WALK, so many metres behind the first, rocking from foot to foot. On the bridge they stop twice, to look at the river."""
    fine = np.array(motion.smooth(WALK, 0.1))
    run = np.append(0, np.cumsum(np.linalg.norm(np.diff(fine, axis=0), axis=1)))
    there, back = run[np.flatnonzero(np.diff(np.sign(fine[:, 0] - 26.2)))]
    gone = np.concatenate([np.arange(0, there, STEP), [there] * 11, np.arange(there + STEP, back, STEP), [back] * 11, np.arange(back + STEP, run[-1], STEP)])
    place = lambda s: np.stack([np.interp(s % run[-1], run, q) for q in fine.T], 1)
    ahead = place(gone - behind + 0.2) - place(gone - behind - 0.2)
    rest = np.isin(gone, (there, back))
    yaw = np.unwrap(np.where(rest, 25, np.degrees(np.arctan2(ahead[:, 0], ahead[:, 2])) + 180), period=360)
    yaw = np.convolve([*(yaw[-2:] - 360), *yaw, *(yaw[:2] + 360)], np.ones(5) / 5, "valid")  # nobody turns round in one step
    return [[x, y + SEA, z, 0, turn, (2 if still else 4) * (-1) ** i] for i, ((x, y, z), turn, still) in enumerate(zip(place(gone - behind), yaw, rest))]


CAKES, VASE, CROWN = (24.1, 0, 2.8), (24.2, 0, 6.3), (22.52, SEA + 4.9, 10.7)
CAKE_LIGHT = [(23.6, SEA + 2.0, 1.9, 3.0, "#ffc878", 0.5)]
PEOPLE = {  # where they stand, how far they turn away from the player, their size, their looks
    "baker": ((24.15, 0.02, 2.9), 25, 1.0, lambda: dict(skin="#ff9a7a", robe="#e8402c", holds=(None, _mooncake(0.26)), arms=(0.1, 0.8), hat="cap")),
    "guest": ((22.5, 0, 2.1), -45, 1.0, lambda: dict(skin="#58b8f0", robe="#ff7ab8", arms=(0, 0.5))),
    "lantern seller": ((23.0, 0, 6.4), 0, 1.0, lambda: dict(skin="#5fd0a0", belly="#eafff0", robe="#ff5a8a", arms=(0.6, 0.2), hat="cone")),
    "child with a lantern": ((23.3, 0, 4.4), -10, 0.65, lambda: dict(skin="#c08aff", robe="#5ad8ff", holds=(Clay().put(round_lantern(3.4), yaw=180), None), arms=(0.8, 0))),
    "host": ((22.25, 0.34, 8.75), 0, 0.85, lambda: dict(skin="#ff86b0", robe="#3a6ad8", holds=(star_lantern(), None), arms=(0.8, 0.3))),
}
CORDS = {"lamps over the bridge": ((23.55, 4.65, 11.1), (28.95, 2.45, 15.6), (lights.PINK, lights.LEAF, lights.SEA, lights.VIOLET)), "lamps to the tower": ((21.6, 4.5, 10.9), (20.0, 3.5, 13.3), (lights.LEAF, lights.GOLD))}


THERE = [_over(x, 0.1) for x in (2.8, 2.0, 1.2, 0.4, -0.4, -1.1, -1.8)]
WALK = [(29.9, 0, 13.2), (29.8, 0, 12.6), *THERE, (24.1, 0.4, 11.9), (24.1, 0, 12.8), (24.7, 0.1, 12.6), *THERE[::-1], (29.2, 0, 13.0), (29.4, 0, 13.6), (29.9, 0, 13.2)]  # from the far bank over the bridge, round behind the pagoda, and back
STEP = 0.36


MODELS = {
    "lamptown ground": ground, "lamptown houses": houses, "lamptown houses behind": houses_behind, "moon bridge": bridge, "cake stall": cake_stall, "lantern vase": vase, "lantern bouquet": bouquet, "pagoda crown": crown,
    "family": family, "follower": follower, **{name: functools.partial(person, name) for name in PEOPLE}, **{name: functools.partial(cord, *q) for name, q in CORDS.items()}}
SCENERY = {"light of the family": lambda: lights.halo(1.3, "#ffb040", 0.45, (-0.5, 2.6, 0)), "light of the follower": lambda: lights.halo(1.0, "#ff9a40", 0.4, (-0.5, 1.4, 0)), "cake moon": moon,
           **trench.few(MODELS, 256)}
ON_WATER = [(name, 0, 0, 0, 1) for name in ("lamptown ground", "lamptown houses", "lamptown houses behind", "moon bridge", "cake stall", "lantern vase")]
SWAY = [
    ("pagoda crown", 30, 0, motion.spin(CROWN)),
    ("lantern bouquet", 6.5, 0.2, motion.swing((VASE[0], SEA + 0.45, VASE[2]), turn=(3, 0, 3), rest=(0, 34, 0), late=0.25)),
    ("cake moon", 5.0, 0.0, motion.swing((23.87, SEA + 2.66, 4.02), turn=(0, 0, 7), rest=(0, 32, 4))),
    *[((name, "light of the " + name), 0.58 * len(keys), 0, keys) for name, keys in (("family", _walk(0)), ("follower", _walk(1.15)))],
    *[(name, 3.6 + 0.5 * i, 0.27 * i % 1, motion.swing((x, y + SEA, z), turn=(0, 5, 3), rest=(0, _look(x, z) + turn, 0), late=0.25)) for i, (name, ((x, y, z), turn, *_)) in enumerate(PEOPLE.items())],
    *[(name, 7.0 + i, 0.4 * i, motion.swing((a[0], a[1] + SEA, a[2]), turn=(5, 0, 0), rest=(0, *_along(a, b)))) for i, (name, (a, b, _)) in enumerate(CORDS.items())],
]
