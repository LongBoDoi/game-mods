"""Round the kitchen of Lantern Trench: the deck of a research station on legs, its domes, the dark floor of the trench with fire in its cracks, black smokers, gardens that glow,
the bones of a whale, and who lives and works there. Fronts of what travels point to -z. x and z are the level's own everywhere, heights count from the sea floor,
in SWAY from the kitchen's floor."""
import math
import random

import numpy as np

from lvgen import motion
from lvgen.clay import TAU, Clay, curve, mix, rgb
from lvgen.dishes import looks_lanterntrench as deep
from lvgen.dishes.looks_turtleback import eyes
from lvgen.scenery import seaturtle
from lvgen.scenery.reef import _dune, _rock
from lvgen.scenery.seaturtle import SEA, TILE
from lvgen.scenery.swimmers import _body, _fish, _shoal, _weave, anglerfish, bubbles, jellyfish, jellyfish_arms
from lvgen.scenery.wreck import _shine

ASH = ("#3c7793", "#2b5f7e", "#1f4a69", "#163653", "#10273f", "#0b1a30")  # the sea floor, from the station's lamps out into the dark
WHITE, STEEL, DARK, YELLOW, ORANGE, LAMP, FIRE = "#e9eef0", "#8497a6", "#4a5a6a", "#f5b92e", "#ee7a2c", "#ffe98a", "#ff7a1c"
CYAN, PINK, LIME, VIOLET, BONE = "#5ff0e6", "#ff7ac8", "#b6f25a", "#a98cff", "#e4dcc2"


def _dim(c, how=0.22):
    """The blue of the deep water, the same all over a model."""
    c.c = [k * (1 - how) + rgb("#1c4a78") * how for k in c.c]
    return c


def _box(c, x, y, z, colour, gloss=0.3):
    """A box; x, y and z: from, to."""
    for axis, (a, b, d) in enumerate(((x, y, z), (y, z, x), (z, x, y))):
        for side in 0, 1:
            quad = [np.roll([a[side], b[i], d[j]], axis) for i, j in ((0, 0), (1, 0), (1, 1), (0, 1))]
            c.add([[quad[0], quad[1], quad[2]], [quad[0], quad[2], quad[3]]], np.tile(np.roll([2.0 * side - 1, 0, 0], axis), (2, 3, 1)), colour, gloss)
    return c


# ---- the station
def floor(rows):
    """The kitchen's floor: steel plates, all alike."""
    return seaturtle.floor(rows, "#b4c3cc", "#a6b6c0")


def platform(rows):
    """What the kitchen stands on: a rim with lamps, girders, eight legs with braces."""
    c, w, d = Clay(), len(rows[0]) * TILE / 2, len(rows) * TILE / 2
    for lo, hi, out, colour in (-0.1, -0.03, 0.85, STEEL), (-0.42, -0.1, 0.95, YELLOW), (-1.0, -0.42, 0.7, DARK):
        for s in (-1, 1):
            _box(c, sorted((s * (w - 0.1), s * (w + out))), (lo, hi), (-d - out, d + out), colour)
            _box(c, (-w + 0.1, w - 0.1), (lo, hi), sorted((s * (d - 0.1), s * (d + out))), colour)
    lamps = [(x, s * (d + 0.6)) for x in np.linspace(-w - 0.55, w + 0.55, 12) for s in (-1, 1)] + [(s * (w + 0.55), z) for z in np.linspace(-d, d, 7)[1:-1] for s in (-1, 1)]
    for x, z in lamps:
        c.lathe([(0.15, -0.03), (0.13, 0.05), (0.07, 0.07), (0.07, 0.2)], DARK, 10, (x, 0, z)).put(_shine(Clay().ball((0, 0.31, 0), 0.15, LAMP, 2, gloss=1.0)), (x, 0, z))
    feet = [(x, s * (d + 0.2)) for x in (-w + 0.4, -w / 3, w / 3, w - 0.4) for s in (-1, 1)]
    for x, z in feet:
        c.tube([(x, SEA - 0.4, z), (x, -0.9, z)], 0.38, STEEL, 12, 0.5).lathe([(1.0, SEA - 0.3), (0.95, SEA + 0.3), (0.5, SEA + 0.6), (0.4, SEA + 0.7)], DARK, 16, (x, 0, z))
        for y in (-4.4, -2.8):
            c.lathe([(0.4, y), (0.46, y + 0.05), (0.46, y + 0.3), (0.4, y + 0.35)], YELLOW, 12, (x, 0, z))
    for (x, z), (u, v) in zip(feet, feet[2:]):
        c.tube([(x, SEA + 0.9, z), (u, -1.2, v)], 0.13, DARK, 7).tube([(x, -1.2, z), (u, SEA + 0.9, v)], 0.13, DARK, 7)
    return c


def _window(r, light=LAMP):
    """A round lit window that looks to -z."""
    glass = _shine(Clay().put(Clay().lathe([(r, 0), (r * 0.5, r * 0.12), (0, r * 0.16)], light, 18, gloss=1.0), pitch=-90))
    return glass.tube([(r * math.cos(a), r * math.sin(a), -0.02) for a in np.linspace(0, TAU, 19)], r * 0.17, ORANGE, 7, 0.6, cap=False)


def _dome(r, wall, seed=0, top=YELLOW, light=LAMP):
    """A house of the station: a round wall with lit windows, a dome with ribs, a lamp on top."""
    c = Clay().lathe([(r * 1.12, -0.4), (r * 1.1, 0.35), (r * 1.0, 0.5), (r, wall), (r * 1.06, wall + 0.05), (r * 1.06, wall + 0.35), (r * 0.98, wall + 0.42)], [DARK, DARK, WHITE, ORANGE, ORANGE, ORANGE], 40, gloss=0.45)
    up = [(r * 0.98 * math.cos(t), wall + 0.42 + r * 0.74 * math.sin(t)) for t in np.linspace(0, 1.36, 8)]
    c.lathe(up, WHITE, 40, gloss=0.6)
    for i in range(10):
        a = i * TAU / 10
        c.tube([(1.012 * q * math.cos(a), y, 1.012 * q * math.sin(a)) for q, y in up], 0.075, STEEL, 6, 0.5)
        if i % 5 != 2:
            c.put(Clay().put(_window(0.34 * r ** 0.4, light), (0, 0, -r * 0.99)), (0, (wall + 0.5) / 2 + 0.1, 0), yaw=-36 * i + 18 + 9 * seed)
        c.put(Clay().put(_window(0.27 * r ** 0.4, light), pitch=40), (r * 0.84 * math.sin(a + 0.31), wall + 0.42 + r * 0.42, -r * 0.84 * math.cos(a + 0.31)), yaw=-math.degrees(a + 0.31))
    q, y = up[-1]
    c.lathe([(q * 1.7, y - 0.12), (q * 1.7, y + 0.16), (q * 1.2, y + 0.3), (0, y + 0.32)], top, 20, gloss=0.5)
    return c.tube([(0, y + 0.3, 0), (0, y + 1.1, 0)], 0.06, DARK, 6).put(_shine(Clay().ball((0, y + 1.2, 0), 0.2, "#ff6a5a", 2, gloss=1.0)))


def _pipe(c, path, r=0.75):
    """A tube one can walk through, with rings and lit windows on its upper side."""
    line = curve(path, 25)
    c.tube(line, r, WHITE, 16, 0.5)
    for i in range(0, 25, 4):
        a, b = line[max(0, i - 1)], line[min(24, i + 1)]
        d = (b - a) / np.linalg.norm(b - a) * 0.14
        c.tube([line[i] - d, line[i] + d], r * 1.13, ORANGE if i % 8 else STEEL, 16, 0.5)
    for i in range(2, 24, 4):
        c.put(_shine(Clay().ball((0, 0, 0), (0.24, 0.07, 0.24), LAMP, 2, gloss=1.0)), tuple(line[i] + (0, r * 0.98, 0)))
    return c


def station():
    """Three houses and the tubes between them; one tube leads up into the deck."""
    c = Clay()
    for x, z, r, wall, seed in HOUSES:
        c.put(_dome(r, wall, seed, (YELLOW, ORANGE, YELLOW)[seed], (LAMP, "#9ff5ea", LAMP)[seed]), (x, 0, z))
    _pipe(c, [(-4.6, 1.2, 20.6), (-2.5, 1.2, 20.9), (0.0, 1.2, 20.6)]), _pipe(c, [(6.0, 1.2, 20.6), (8.0, 1.2, 20.2), (10.0, 1.2, 19.6)]), _pipe(c, [(2.6, 1.0, 17.8), (2.6, 1.0, 15.0), (2.6, 1.0, 12.5), (2.6, 1.0, 8.0)])
    for x, z, s in (-12.6, 21.6, 1.0), (15.6, 22.0, 1.15):  # tanks of air
        for k in (-0.62, 0.62):
            c.put(Clay().lathe([(0.5, 0), (0.55, 0.2), (0.55, 1.7), (0.4, 2.1), (0.14, 2.25), (0.14, 2.45), (0, 2.47)], [DARK, YELLOW, YELLOW, YELLOW, STEEL, STEEL], 16, gloss=0.6), (x + k * s, 0, z), scale=s)
    return _dim(c, 0.14)


HOUSES = (-7.6, 20.6, 2.9, 1.7, 0), (3.0, 21.0, 3.3, 2.0, 1), (12.4, 19.4, 2.5, 1.5, 2)  # x, z, half their width, height of the wall, which


# ---- the floor of the trench
def ground():
    """Ash, lit near the station and dark towards the edges of the picture, its tones in narrow rings."""
    a, q = np.meshgrid(np.linspace(0, TAU, 110, endpoint=False), (0, 7, 11, *np.linspace(13.5, 25, 60), 26.5, 28, 30, 32, 34.5, 38), indexing="ij")
    r = q * (1 + 0.08 * np.sin(4 * a + 0.1 * q + 1) + 0.05 * np.sin(7 * a - 0.12 * q))
    x, z = 1.55 * r * np.cos(a), 3.5 - r * np.sin(a)
    tones = np.stack([np.interp(q[:, 1:], np.linspace(13.5, 25, 6), k) for k in np.transpose([rgb(s) for s in ASH])], 2)
    return Clay().grid(np.stack([x, _dune(x, z), z], -1), tones, wrap_u=True)


CRACKS = (  # points and half their width; the ends run out to nothing
    (((-33, 23), (-29.5, 20.5), (-27, 20.8), (-24, 18.2), (-21, 18.6), (-18.6, 16.4), (-16, 16.6)), 0.34), (((-27, 20.8), (-25.8, 23), (-22.6, 24.4)), 0.24), (((-24, 18.2), (-24.6, 15.4), (-22.8, 13.2), (-23.4, 11)), 0.26),
    (((20.6, 15.4), (23, 16.2), (25, 14.2), (28.4, 14.6), (31, 12.4)), 0.26), (((25, 14.2), (24.4, 12), (25.8, 10.4)), 0.2), (((-24.4, -9.6), (-21.4, -10.4), (-18, -9.4), (-14.6, -10.6)), 0.2), (((12, -10.4), (15.4, -9.6), (18.4, -10.6), (22, -9.2)), 0.2))


def cracks():
    """Fire that shines out of the ground."""
    c = Clay()
    for k, (points, half) in enumerate(CRACKS):
        line = curve([(x, z) for x, z in points], 14 * len(points))
        side = np.gradient(line, axis=0)[:, ::-1] * (1, -1)
        side /= np.linalg.norm(side, axis=1, keepdims=True)
        t = np.linspace(0, 1, len(line))
        w = half * np.sqrt(np.sin(math.pi * np.clip(t, 0.004, 0.996))) * (1 + 0.3 * np.sin(31 * t + k) + 0.2 * np.sin(57 * t + 2 * k))
        for share, colour, up in (2.0, "#33202c", 0.05), (1.0, "#e8481c", 0.075), (0.45, "#ffc23c", 0.095):
            rows = [[(x, _dune(x, z) + up, z) for x, z in line + side * (s * share * w)[:, None]] for s in (-1, 1)]
            c.add(*(_shine(Clay().grid(rows, colour, normals=np.tile((0.0, 1.0, 0.0), (2, len(line), 1)))).arrays()[:3]), 0.1)
    return c


def _on(c, model, x, z, up=0.0, **turn):
    """Puts a model on the sea floor."""
    return c.put(model, (x, float(_dune(x, z)) + up, z), **turn)


def _worms(n, r, seed, tall=1.5):
    """A thicket of tube worms."""
    c = Clay()
    for i, (x, _, z, _) in enumerate(deep.scatter(n, r, seed)):
        c.put(deep.tubeworm(tall * (0.65 + 0.35 * ((z + r) / (2 * r))) + 0.12 * (i % 3), 0.15, "#f2ead6", "#ff3a4c", i, 0.25 * x, 6), (x, -0.1, z))
    return c


def smokers():
    """The hot springs: chimneys with fire in them, and the worms that live on their warmth."""
    c = Clay()
    for x, z, h, r, seed in SMOKERS:
        _on(c, deep.smoker(h, r, "#4b3a48", FIRE, seed), x, z, -0.15)
    for i, (x, z, r) in enumerate(((-29.6, 18.4, 1.2), (-19.8, 20.8, 1.0), (-26.0, 16.6, 0.8), (-22.4, 21.6, 0.7))):
        _on(c, _rock(r, r * 0.6, i), x, z)
    for i, (x, z, n, r) in enumerate(((-22.6, 16.4, 10, 1.0), (-28.4, 16.2, 8, 0.9), (-18.6, 18.8, 8, 0.8), (-24.4, 22.4, 7, 0.8))):
        _on(c, _worms(n, r, i + 2), x, z)
    return _dim(c, 0.12)


SMOKERS = (-26.6, 18.6, 4.4, 1.25, 1), (-21.4, 19.6, 3.2, 1.0, 2), (-30.6, 21.4, 3.4, 1.1, 3), (-17.0, 22.6, 2.6, 0.85, 4), (27.6, 17.6, 2.8, 0.95, 5)  # x, z, height, half its width, which


def smoke():
    """Some of it, rising."""
    c, rnd = Clay(), random.Random(3)
    for i in range(6):
        c.ball((rnd.uniform(-0.12, 0.12), 0.45 + 0.62 * i, rnd.uniform(-0.12, 0.12)), 0.32 + 0.045 * (i % 4), mix("#5b6478", "#aab4c4", (i % 3) / 2), 2, 0.1, i)
    return c


# ---- gardens that glow
def _pen(h, colour, seed=0):
    """A sea pen: a feather that stands in the ash and shines."""
    c = Clay().put(deep.feather(h, h * 0.42, mix(colour, "#ffffff", 0.55), colour, 13), (0, h * 0.62, 0), pitch=-72)
    return _shine(c, 1.5).tube([(0, -0.2, 0.05), (0, h * 0.4, 0.02)], h * 0.05, mix(colour, "#ffffff", 0.4), 7)


def _lily(h, colour):
    """A sea lily: a stalk with rings, a crown of feathered arms."""
    c = Clay().tube([(0, -0.2, 0), (0.05 * h, h * 0.5, 0), (0, h, 0)], [0.055 * h ** 0.5] * 3, "#d9c7a0", 6)
    for i in range(1, 7):
        c.ball((0.05 * h * math.sin(math.pi * i / 7), h * i / 7, 0), (0.09 * h ** 0.5, 0.03, 0.09 * h ** 0.5), "#f2e4c0", 1)
    for i in range(10):
        a = i * TAU / 10
        path = curve([(0, h, 0), (0.2 * h * math.cos(a), h * 1.08, 0.2 * h * math.sin(a)), (0.36 * h * math.cos(a), h * 1.3, 0.36 * h * math.sin(a)), (0.3 * h * math.cos(a), h * 1.48, 0.3 * h * math.sin(a))], 9)
        c.tube(path, np.linspace(0.05, 0.02, 9) * h ** 0.5 * 1.3, [colour, mix(colour, "#ffffff", 0.45)] * 4 + [colour], 5, 0.4)
    return _shine(c, 0.8)


def _caps(n, r, colour, seed=0, tall=1.0):
    """A troop of glowing mushrooms, or what looks like them down there."""
    c, rnd = Clay(), random.Random(seed)
    for x, _, z, _ in deep.scatter(n, r, seed):
        h, w = tall * rnd.uniform(0.5, 1.1), rnd.uniform(0.24, 0.42)
        c.tube([(x, -0.1, z), (x + 0.05, h * 0.6, z), (x, h, z)], w * 0.26, "#dff2f0", 7).put(_shine(Clay().ball((0, 0, 0), (w, w * 0.55, w), colour, 3, spots=("#ffffff", 0.14), gloss=0.7), 1.2), (x, h, z))
    return c


def _basket(h, r, colour="#eef4ea"):
    """A glass sponge: a basket of white lace with a light in it."""
    return _shine(Clay().put(deep.lattice(h, r, colour, "#7fd8d2", 12, 9)), 0.8)


GARDENS = {  # name: (model, what it is told, x, z, yaw)
    "abyss garden west": ((_rock, (1.5, 0.8, 1), -25.0, 5.4, 0), (_rock, (1.1, 0.6, 2), -27.4, 2.0, 40), (_rock, (0.9, 0.5, 4), -24.2, -2.2, 80), (_basket, (2.6, 0.62), -26.4, 5.8, 0), (_basket, (1.9, 0.48), -25.2, 7.0, 0), (_basket, (2.1, 0.5), -27.6, 3.6, 0),
                          (_caps, (8, 0.95, CYAN, 1, 1.3), -24.0, 3.0, 0), (_caps, (6, 0.7, LIME, 2), -26.4, 0.2, 0), (_caps, (7, 0.8, PINK, 3, 1.1), -24.4, -4.4, 0), (deep.brittle, (0.95, "#ff9a4a", "#ffc27a", "#d8562c", 5, 0.12), -23.2, 0.6, 20), (deep.brittle, (0.8, VIOLET, "#cdbcff", "#6a4ad0", 5, 0.1), -25.4, -1.0, 50)),
    "abyss garden east": ((_rock, (1.2, 0.7, 3), 27.8, -4.6, 0), (_caps, (8, 0.9, VIOLET, 4, 1.2), 25.6, -5.4, 0), (_basket, (2.0, 0.5), 27.4, -3.4, 0), (_caps, (6, 0.7, CYAN, 5), 23.6, -7.0, 0), (deep.brittle, (0.9, LIME, "#dcf7a0", "#5a9a2c", 5, 0.11), 22.9, -4.6, 10)),
    "abyss garden south": (*((_caps, (6, 0.6, colour, i + 6, 0.9), x, -10.2, 0) for i, (x, colour) in enumerate(((-11.6, CYAN), (-1.6, PINK), (8.6, LIME)))), *((_rock, (0.8, 0.45, i), x, -10.4, 50 * i) for i, x in enumerate((-9.4, 1.2, 10.6))),
                           (_basket, (1.2, 0.34), -6.4, -10.4, 0), (deep.brittle, (0.8, "#ff9a4a", "#ffc27a", "#d8562c", 5, 0.1), 4.4, -10.4, 30), (deep.brittle, (0.7, PINK, "#ffc4e6", "#b8388a", 5, 0.09), -14.0, -9.6, 0)),
    "abyss garden north": ((_rock, (1.7, 0.9, 5), -13.6, 24.2, 0), (_basket, (2.4, 0.6), -14.6, 19.6, 0), (_caps, (8, 1.0, PINK, 9, 1.4), -13.6, 17.4, 0), (_caps, (7, 0.9, CYAN, 10, 1.3), 8.0, 24.2, 0), (_rock, (1.4, 0.8, 6), 18.8, 20.4, 0), (_caps, (7, 0.8, LIME, 11, 1.2), 18.4, 18.0, 0),
                           (_basket, (2.2, 0.55), 20.4, 21.4, 0), (deep.brittle, (1.1, VIOLET, "#cdbcff", "#6a4ad0", 5, 0.13), 7.4, 16.6, 0), (deep.brittle, (1.0, "#ff9a4a", "#ffc27a", "#d8562c", 5, 0.12), -2.4, 17.0, 40)),
}


def _garden(name):
    c = Clay()
    for model, told, x, z, yaw in GARDENS[name]:
        _on(c, model(*told), x, z, yaw=yaw)
    return _dim(c, 0.1)


# ---- the bones of a whale, a mine from an old war
def bones():
    """The skeleton lies along z, its head to the south."""
    c = Clay()
    spine = curve([(0.1, 0.9, -3.4), (0, 1.25, -1.6), (0.1, 1.25, 0.6), (0.3, 0.8, 3.0), (0.2, 0.35, 5.0), (-0.3, 0.2, 6.6)], 30)
    for i, p in enumerate(spine):
        r = float(np.interp(i, (0, 8, 29), (0.3, 0.34, 0.12)))
        c.ball(p, (r, r * 0.9, 0.15), BONE, 2, box=0.8).ball(p + (0, r * 0.9, 0), (r * 0.25, r * 0.7, 0.09), mix(BONE, "#ffffff", 0.3), 1)
    for i in range(9):
        p, w = spine[2 + 2 * i], 1.6 - 0.11 * abs(i - 3)
        for s in (-1, 1):
            if (i, s) not in ((4, 1), (7, -1)):  # two are gone
                c.tube(curve([p, p + (s * w * 0.62, 0.3, 0.05), p + (s * w, -0.45, 0.15), p + (s * w * 0.72, -1.35, 0.2)], 9), np.linspace(0.13, 0.06, 9), BONE, 7, 0.3)
    c.ball((0.1, 0.8, -4.3), (0.78, 0.62, 0.8), BONE, 3, 0.04, 2)
    for s in (-1, 1):
        c.tube(curve([(0.1 + s * 0.6, 0.75, -4.4), (0.1 + s * 0.62, 0.55, -5.6), (0.1 + s * 0.12, 0.4, -7.0)], 9), np.linspace(0.3, 0.12, 9), BONE, 8, 0.3).tube(curve([(0.1 + s * 0.8, 0.25, -4.2), (0.1 + s * 1.25, 0.15, -5.6), (0.1 + s * 0.3, 0.15, -7.2)], 9), np.linspace(0.17, 0.1, 9), mix(BONE, "#8a7a5a", 0.2), 7, 0.3)
        c.ball((0.1 + s * 0.62, 0.98, -4.7), (0.2, 0.22, 0.24), "#3a4256", 2)
    return _dim(c.put(_caps(5, 0.4, CYAN, 21, 0.6), (-0.9, 0, 2.6)).put(_caps(4, 0.35, LIME, 22, 0.5), (0.9, 0, -2.4)), 0.16)


def old_mine():
    """It floats at the end of its chain."""
    c = Clay()
    for i in range(9):
        c.put(Clay().tube([(0.09 * math.cos(a), 0.15 * math.sin(a), 0) for a in np.linspace(0, TAU, 9)], 0.035, "#6a7484", 5, cap=False), (0, 0.1 + 0.24 * i, 0), yaw=90 * (i % 2))
    return _dim(c.put(deep.mine(0.75, "#5f6b80", "#3a4252", "#ff5a4a"), (0, 2.2, 0)), 0.15)


# ---- who works there
def big_submarine():
    """The station's yellow submarine."""
    s, c = 2.0, Clay().put(deep.submarine(2.0, YELLOW, ORANGE, "#9ff5ea", 3), yaw=-90)
    for k in (-1, 1):  # windows on the other side too, lamps at its bow
        c.put(_shine(Clay().ball((0, 0, 0), (0.17, 0.17, 0.1), LAMP, 2, gloss=1.0)), (k * 0.42, s * 0.36, -s * 0.97))
    for i in range(3):
        c.put(deep.porthole(s * 0.17, ORANGE, "#9ff5ea", 5), (s * 0.36, s * 0.63, s * 0.5 * (i - 1) - 0.1), yaw=90, pitch=0, roll=-55)
    return c


def submersible():
    """A little one: a bubble of glass with somebody in it, two arms, two lamps."""
    c = Clay().ball((0, 0.85, 0.35), (0.72, 0.62, 0.95), WHITE, 3, box=0.8, gloss=0.6).ball((0, 0.55, 0.35), (0.76, 0.2, 1.0), ORANGE, 3, box=0.8, gloss=0.5)
    c.put(_shine(Clay().ball((0, 0.92, -0.5), 0.58, "#a9e9f4", 3, gloss=1.0), 0.6)).tube([(0.6 * math.cos(a), 0.92 + 0.6 * math.sin(a), -0.3) for a in np.linspace(0, TAU, 21)], 0.075, ORANGE, 7, 0.5, cap=False)
    c.ball((0, 1.0, -0.86), (0.26, 0.28, 0.24), "#f3c9a0", 2).put(eyes(0.07, 0.17), (0, 1.16, -1.02)).ball((0, 1.24, -0.8), (0.27, 0.13, 0.25), "#e8402c", 2)
    for k in (-1, 1):
        c.tube([(k * 0.72, 0.25, -0.5), (k * 0.74, 0.18, 0.4), (k * 0.72, 0.25, 1.2)], 0.12, DARK, 8, 0.4).tube([(k * 0.6, 0.5, -0.5), (k * 0.68, 0.4, -1.05), (k * 0.42, 0.3, -1.45)], 0.07, STEEL, 6, 0.5)
        c.put(_shine(Clay().ball((0, 0, 0), (0.16, 0.16, 0.12), LAMP, 2, gloss=1.0)), (k * 0.55, 1.5, -0.35)).ball((k * 0.82, 0.95, 0.85), (0.2, 0.2, 0.34), DARK, 2, gloss=0.4)
    return c.ball((0, 1.5, 0.5), (0.3, 0.12, 0.4), ORANGE, 2)


def diver(suit, metal):
    """One of the crew in a heavy suit, walking with a lamp."""
    c = Clay()
    for s, z in (-1, -0.28), (1, 0.28):
        c.ball((0.22 * s, 0.13, z - 0.08), (0.18, 0.14, 0.3), DARK, 2, box=0.7).tube([(0.22 * s, 0.2, z), (0.25 * s, 0.6, z * 0.6 - 0.08), (0.17 * s, 0.95, 0)], [0.16, 0.19, 0.23], suit, 9)
    c.ball((0, 1.15, 0), (0.4, 0.46, 0.34), suit, 3, box=0.8).put(deep.helmet(0.44, metal, "#a9f4ee"), (0, 1.42, 0))
    for k in (-1, 1):
        c.lathe([(0.16, 0.8), (0.17, 1.4), (0.1, 1.55), (0, 1.57)], YELLOW, 10, (k * 0.17, 0, 0.42), gloss=0.6)
    c.tube([(-0.38, 1.35, 0), (-0.62, 1.1, -0.35), (-0.45, 1.2, -0.8)], [0.18, 0.16, 0.13], suit, 8).tube([(0.38, 1.35, 0), (0.7, 1.0, 0.1), (0.72, 0.75, -0.2)], [0.18, 0.16, 0.13], suit, 8)
    return _dim(c.ball((-0.45, 1.2, -0.85), 0.15, DARK, 2).put(_shine(Clay().ball((-0.45, 1.05, -1.0), (0.19, 0.24, 0.19), LAMP, 2, gloss=1.0))), 0.08)


# ---- who lives there
def dumbo_octopus(skin, inner):
    """A dumbo octopus, waving its ears."""
    return _shine(Clay().put(deep.dumbo(0.62, skin, None, inner)), 0.35)


def giant_squid():
    """It hangs over the ground, its arms to the chefs; the two long ones move by themselves."""
    return _dim(deep.squid(3.0, "#e0503c", "#ffc0a4", 8, 0.8), 0.1)


def crawler(kind):
    """Isopods, sea pigs and sea spiders: what walks on the ground."""
    return _dim({"isopod": lambda: deep.isopod(0.95, "#cdb4d4", "#6a4a78", "#9a7aa8", 7), "sea pig": lambda: deep.sea_pig(0.75, "#ffb8bc"), "sea spider": lambda: deep.spider(0.24, "#ffb04a", "#ff7a3c", 0.95)}[kind](), 0.1)


def gulper_eel(front=True):
    """All mouth; its tail glows. The hind part follows on a way of its own."""
    c, skin = Clay(), ("#4a3d86", "#5d4fa0", "#8a7cc8")
    if front:
        _body(c, [(-0.9, 0.75, 0.52, 0.5), (-0.4, 0.75, 0.42, 0.4), (0.3, 0.75, 0.26, 0.26), (1.2, 0.75, 0.2, 0.2), (1.9, 0.75, 0.16, 0.16)], [(-9, skin)], 12, 14)
        c.put(Clay().lathe([(0.45, 0), (0.75, 0.55), (0.86, 0.95), (0.8, 0.98), (0.6, 0.5), (0, 0.1)], [skin[1], skin[1], skin[2], "#ff5f8a", "#d0386a"], 26), (0, 0.75, -0.6), pitch=-64)
        return c.put(eyes(0.15, 0.5), (0, 1.24, -0.62))
    c.tube(curve([(0, 0.75, -0.1), (0, 0.75, 0.9), (0, 0.75, 1.9)], 9), np.linspace(0.165, 0.05, 9), skin[1], 9)
    return c.put(_shine(Clay().ball((0, 0.75, 2.0), 0.16, PINK, 2, gloss=1.0)))


LIGHTS = {"lanternfish": ("#7ff5ff", (0.21, 0.19, [(-9, ("#3f63a8", "#5a86c8", "#b4d0ec"))], ["#5a86c8", "#8fb4e4"], 0.24, 0.12)),
          "hatchetfish": ("#b8ff6a", (0.34, 0.17, [(-9, ("#c4d6e4", "#dfeaf2", "#ffffff"))], ["#a9c4d8", "#dfeaf2"], 0.2, 0.04, 0.1)),
          "viperfish": ("#ff8ad8", (0.17, 0.17, [(-9, ("#6a3f9a", "#8a58bc", "#c4a0e4"))], ["#8a58bc", "#ff9ae0"], 0.22, 0.14, 0.14))}


def _lit_fish(kind, size):
    """A fish of a shoal, with rows of lights on its back."""
    glow, (high, *how) = LIGHTS[kind]
    c = _fish(size, high, *how)
    y = size * (high + (how[5 - 1] if len(how) > 5 - 1 else 0.12))
    for z in (-0.2, -0.02, 0.14):
        for k in (-1, 1):
            c.put(_shine(Clay().ball((0, 0, 0), size * 0.05, glow, 1, gloss=1.0)), (k * how[0] * size * 0.5, y + high * size * (0.86 - 0.9 * abs(z)), z * size))
    return c


JELLIES = {"glow blue": ("#4fa8ff", "#d2f4ff", 0.85), "glow pink": ("#ff6ab8", "#ffe0f2", 0.7), "glow green": ("#58e8a8", "#e4fff0", 0.6)}
SCENERY = {
    "abyss floor": ground, "abyss cracks": cracks, "abyss station": station, "abyss smokers": smokers, "abyss smoke": smoke, **{name: lambda name=name: _garden(name) for name in GARDENS},
    "abyss bones": bones, "abyss mine": old_mine, "abyss submarine": big_submarine, "abyss submersible": submersible, "abyss diver yellow": lambda: diver("#e8b84a", "#e08a2c"), "abyss diver red": lambda: diver("#d8583c", "#d9c27a"),
    "abyss dumbo pink": lambda: dumbo_octopus("#ff9ab8", "#ffe0e8"), "abyss dumbo gold": lambda: dumbo_octopus("#ffb84a", "#fff0c8"), "abyss dumbo violet": lambda: dumbo_octopus("#b09aff", "#ece4ff"),
    "abyss squid": giant_squid, **{f"abyss {k}": lambda k=k: crawler(k) for k in ("isopod", "sea pig", "sea spider")}, "abyss angler": lambda: anglerfish(("#ffffff", "#8ffff0")), "abyss angler gold": lambda: anglerfish(("#ffffff", "#ffd84a")),
    "abyss gulper": gulper_eel, "abyss gulper tail": lambda: gulper_eel(False), **{f + small: lambda f=f, k=k: _lit_fish(f, k) for f in LIGHTS for small, k in (("", 1.15), (" small", 0.9))},
    **{f"abyss jellyfish {k}": lambda j=j: _shine(jellyfish(*j), 0.6) for k, j in JELLIES.items()}, **{f"abyss jellyfish {k} arms": lambda j=j: _shine(jellyfish_arms(*j), 0.6) for k, j in JELLIES.items()},
    **{f"abyss pen {i}": lambda i=i, k=k: _pen(1.9 - 0.2 * i, k, i) for i, k in enumerate((CYAN, PINK, "#ffb04a", LIME))}, "abyss lily rose": lambda: _lily(1.9, "#ff6f8f"), "abyss lily gold": lambda: _lily(1.5, "#ffb42e"), "abyss bubbles": bubbles,
}
ON_WATER = [*((name, 0, 0, 0, 1) for name in ("abyss floor", "abyss cracks", "abyss station", "abyss smokers", *GARDENS)), ("abyss bones", 25.6, 4.6, -6, 1)]  # mesh, x, z, yaw, scale


# ---- how they move
def _stands(mesh, seconds, x, z, yaw=0, turn=(4, 0, 6), up=0.0):
    """What grows at x, z and sways with the current."""
    return mesh, seconds, (x * 0.031 + z * 0.017) % 1, motion.swing((x, SEA + float(_dune(x, z)) + up, z), turn=turn, rest=(0, yaw, 0), late=0.25)


def _hovers(mesh, seconds, late, at, yaw=0, move=(0.5, 0.6, 0.3), turn=(8, 12, 6)):
    return mesh, seconds, late, motion.swing(at, move=move, turn=turn, rest=(0, yaw, 0), late=0.25)


def _drifts(kind, x, y, z, seconds, beats, late, rise):
    """A jellyfish that rises and sinks, its arms a little behind."""
    height = lambda q: y + rise * math.sin(TAU * q) + 0.12 * math.sin(TAU * beats * q)
    for part, lag in (kind, 0.0), (kind + " arms", 0.02):
        yield part, seconds, late, [[x + 0.3 * math.sin(TAU * (q - lag)), height(q - lag), z + 0.3 * math.cos(TAU * (q - lag)), 5 * math.sin(TAU * (q - 2 * lag)), 0, 5 * math.cos(TAU * (q - 2 * lag))] for q in np.arange(72) / 72]


def _oval(x, z, a, b, y, n=8, start=0.0):
    """A closed way round x, z, clockwise from above."""
    way = [(x + a * math.sin(start + TAU * i / n), y, z + b * math.cos(start + TAU * i / n)) for i in range(n)]
    return [*way, way[0]]


GULPER = _oval(-9.5, 15.9, 5.4, 0.9, 3.2, 12)
LANE = [(x, 2.5, z) for x, z in ((0, 13.0), (8, 13.0), (15, 12.9), (19.6, 11.0), (20.8, 6), (20.8, 0), (20.6, -6), (18.6, -10.6), (12, -12), (0, -12), (-12, -12), (-18.6, -10.6), (-20.6, -6), (-20.8, 0), (-20.8, 6), (-19.6, 11.0), (-15, 12.9), (-8, 13.0), (0, 13.0))]
SWIM = [
    ("lane of the submarine", LANE, 120, ["abyss submarine", "abyss submersible"]),
    ("walk of the divers", _oval(-1.0, 16.6, 1.7, 0.5, 0.3), 24, ["abyss diver yellow"]), ("walk of the other diver", _oval(9.0, 16.2, 1.5, 0.45, 0.3, start=2.0), 24, ["abyss diver red"]),
    ("way of the angler", _weave(_oval(-25.4, 11.0, 2.6, 1.3, 2.8), 0.08, 3), 40, ["abyss angler"]), ("way of the golden angler", _weave(_oval(26.8, -1.8, 2.2, 1.2, 3.4, start=1.0), 0.08, 3), 40, ["abyss angler gold"]),
    ("way of the gulper", _weave(GULPER, 0.12, 4), 40, ["abyss gulper"]), ("way of its glowing tail", _weave(GULPER, 0.3, 4, 1.8), 40, ["abyss gulper tail"]),
    *_shoal("lanternfish", 40, _oval(-25.6, 1.6, 2.0, 4.6, 4.3), 1), *_shoal("hatchetfish", 60, _oval(5.5, 16.4, 10.5, 1.5, 5.0, 12), 2, 0.4), *_shoal("viperfish", 40, _oval(26.4, 9.6, 2.6, 3.4, 4.2), 3),
    ("crawl of the isopods", _oval(22.7, 1.0, 0.3, 3.6, 0.3), 60, ["abyss isopod"] * 2), ("crawl of the sea pigs", _oval(-23.4, 9.0, 0.7, 1.9, 0.3), 80, ["abyss sea pig"] * 3), ("crawl of the sea spider", _oval(17.2, 15.3, 0.7, 0.4, 0.3), 40, ["abyss sea spider"]),
    *((f"smoke {i}", [(x, h - 4.4, z), (x + 0.6, h + 7, z)], 14, ["abyss smoke"] * 3) for i, (x, z, h, _, _) in enumerate(SMOKERS)),
    *((f"air {i}", [(x, -3.2, z), (x, 11, z)], 16, ["abyss bubbles"] * 2) for i, (x, z) in enumerate(((-4.0, 23.6), (15.6, 22.9), (22.6, 9.4), (-22.4, -6.6)))),
]
SWAY = [
    *_drifts("abyss jellyfish glow blue", 17.4, -1.6, 15.0, 24, 9, 0.0, 0.7), *_drifts("abyss jellyfish glow pink", -17.0, -1.6, 15.6, 20, 8, 0.4, 0.7), *_drifts("abyss jellyfish glow green", 23.6, -1.8, 11.6, 24, 9, 0.6, 0.6),
    *_drifts("abyss jellyfish glow blue", -23.6, -2.0, -7.4, 20, 8, 0.3, 0.6),
    _hovers("abyss dumbo pink", 7.0, 0.0, (-23.4, -2.6, 6.6), 12), _hovers("abyss dumbo gold", 8.0, 0.4, (23.6, -2.4, -4.8), -10), _hovers("abyss dumbo violet", 7.5, 0.7, (-11.8, -1.2, 18.2), 8), _hovers("abyss dumbo gold", 7.0, 0.2, (8.0, -1.0, 18.8), -6),
    _hovers("abyss squid", 11.0, 0.0, (23.6, -3.4, 18.6), 24, (0.4, 0.5, 0.5), (3, 5, 3)),
    _stands("abyss mine", 9.0, -27.0, -5.4), _stands("abyss mine", 10.0, 28.6, 9.4),
    *(_stands(f"abyss pen {i % 4}", 5.0 + 0.4 * (i % 3), x, z, 30 * (i % 3 - 1)) for i, (x, z) in enumerate(((-22.8, 4.6), (-28.0, 6.8), (-26.0, -3.0), (-23.0, -9.0), (24.4, -8.6), (27.0, -6.6), (22.6, 7.6), (-16.2, 18.0), (-15.6, 23.0), (18.2, 23.6), (21.4, 17.2), (10.4, 23.4), (-3.4, 24.4), (-12.4, -10.6), (5.8, -10.0), (13.6, -9.8)))),
    *(_stands(f"abyss lily {('rose', 'gold')[i % 2]}", 6.0, x, z) for i, (x, z) in enumerate(((-27.8, 0.4), (-24.6, 8.6), (28.4, 0.6), (26.2, -8.0), (22.6, 13.4), (-11.2, 22.6), (7.8, 18.2), (17.4, 24.4), (-3.6, -9.8), (16.6, -10.0)))),
]
