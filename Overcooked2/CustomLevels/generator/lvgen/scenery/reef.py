"""The sea floor of Turtleback Reef and what grows on it: dunes, coral gardens on their rocks, sea grass, anemones and a forest of kelp.
x and z are the level's own everywhere, heights count from the sea floor."""
import math
import random

import numpy as np

from lvgen import motion
from lvgen.clay import TAU, Clay, mix, rgb
from lvgen.dishes.looks_turtleback import star
from lvgen.scenery.seaturtle import SEA, sunk

SAND = ("#93c8be", "#76b4b6", "#5f9ba5", "#44829b", "#2d6688", "#1b4a6d")  # from the turtle to the edges of the picture
PINK, ROSE, RED, ORANGE, YELLOW, MINT, VIOLET, SKY, LILAC, WEED = "#f08098", "#c4547c", "#e8604a", "#f4a850", "#f2c845", "#8fd2a8", "#a868cc", "#8c9ad4", "#b890d0", "#86c05a"  # as they look down there


def _dune(x, z):
    """How high the sand lies: long, soft dunes."""
    return 0.13 * np.sin(0.52 * x + 1.6 * np.sin(0.21 * z)) + 0.1 * np.sin(0.61 * z + 1.9 * np.sin(0.17 * x + 1)) + 0.05 * np.sin(0.9 * x - 0.8 * z)


def _deep(colour):
    """What to paint a thing with that shall have this colour a metre above the sea floor, after sunk()."""
    return tuple((rgb(colour) - 0.35 * rgb("#1d7398")) / 0.65)


def _paint(colour):
    """Four shades of one colour: in the shade, itself, lighter, the tips."""
    return [_deep(mix(colour, other, t)) for other, t in (("#2b3a6b", 0.42), (colour, 0), ("#fff3dc", 0.28), ("#fff3dc", 0.58))]


def _bands(p, n, f, levels, colours):
    """Triangles p with normals n, painted by f, a value at each corner: one colour below the first level, the next up to the second... The borders cut through the triangles: smooth lines."""
    c, corners = Clay(), np.concatenate([p, n, f[..., None]], 2)
    for lo, hi, colour in zip((-9e9, *levels), (*levels, 9e9), colours):
        whole, some = (f.min(1) >= lo) & (f.max(1) <= hi), (f.min(1) < hi) & (f.max(1) > lo)
        tris = [corners[whole]]
        for poly in corners[some & ~whole]:
            for level, side in (lo, 1), (hi, -1):
                cut = []
                for a, b in zip(poly, np.roll(poly, -1, 0)):
                    u, v = side * (a[6] - level), side * (b[6] - level)
                    cut += [a] if u >= 0 else []
                    cut += [a + (b - a) * u / (u - v)] if u * v < 0 else []
                poly = np.array(cut)
            tris += [poly[[0, i, i + 1]][None] for i in range(1, len(poly) - 1)]
        t = np.concatenate(tris)
        c.add(t[..., :3], t[..., 3:6], colour)
    return c


def floor():
    """The sand: lightest round the turtle, deep blue towards the edges of the picture. Its tones lie in rings so narrow that no border shows."""
    a, q = np.meshgrid(np.linspace(0, TAU, 110, endpoint=False), (0, 7, 11, *np.linspace(13.5, 25, 92), 26.5, 28, 30, 32, 34.5, 37), indexing="ij")
    r = q * (1 + 0.1 * np.sin(3 * a + 0.09 * q) + 0.06 * np.sin(5 * a - 0.12 * q + 2))
    x, z = 1.55 * r * np.cos(a) - 1.5, 3 - r * np.sin(a)
    tones = np.stack([np.interp(q[:, 1:], np.linspace(13.5, 25, 6), k) for k in np.transpose([rgb(s) for s in SAND])], 2)
    return Clay().grid(np.stack([x, _dune(x, z), z], -1), tones, wrap_u=True)


# ---- what grows there. Every model stands on y = 0, its size in metres
def _rock(r, h, seed=0):
    """A boulder, lighter on top, with patches of crust."""
    p, n, *_ = Clay().ball((0, 0, 0), (r, h, r), "#ffffff", 4 if r > 1.5 else 3, 0.14, seed).arrays()
    p, n = (v[p[..., 1].max(1) > -0.3 * h] for v in (p, n))
    x, z = p[..., 0] / r, p[..., 2] / r
    f = n[..., 1] + 0.3 * np.sin(3.1 * x + seed) * np.sin(2.7 * z + 2 * seed) + 0.14 * np.sin(7 * x + 3 * seed) * np.sin(6 * z + seed)
    return _bands(p, n, f, (0.3, 0.8, 1.06), [_deep(k) for k in ("#3d4f78", "#5a6a92", "#8089ab", mix("#8089ab", (VIOLET, ROSE, MINT)[seed % 3], 0.6))])


def _brain(r, h, colour, seed=0):
    """A brain coral: a dome with a maze of winding grooves."""
    p, n, *_ = Clay().ball((0, 0, 0), 1, colour, 4 if r > 0.7 else 3).arrays()
    p, n = (v[p[..., 1].max(1) > -0.1] for v in (p, n))
    f, slope, rnd, size = 0, 0, np.random.default_rng(seed), np.array([r, h, r])
    for _ in range(9):  # waves of one length in all directions: where they cancel out, a groove winds along
        k, late = rnd.normal(size=3), rnd.uniform(0, TAU)
        k *= 11 / np.linalg.norm(k)
        f, slope = f + np.cos(p @ k + late), slope + np.sin(p @ k + late)[..., None] * k
    n = n / size + 0.02 * slope * np.sign(f)[..., None]
    return _bands(p * size, n / np.linalg.norm(n, axis=2, keepdims=True), f, (-0.55, 0.55), [_deep(k) for k in (colour, mix(colour, "#1f4a70", 0.5), colour)])


def _table(r, colour, seed=0):
    """A table coral: wide plates with scalloped light edges, one above the other."""
    c, paint, a = Clay(), _paint(colour), np.linspace(0, TAU, 60, endpoint=False)[:, None]
    lobe = np.abs(np.sin(6 * a + 0.9 * np.sin(2 * a + seed))) - 0.6
    for i, (x, z, w, h) in enumerate(((0, 0, 1, 0.5), (0.36, 0.42, 0.62, 0.95), (-0.45, 0.4, 0.48, 0.8))):
        w, late = w * r, seed + 2.1 * i
        q, y, k = np.array([(0.1, -h - 0.3, 0), (0.93, -0.02, 1), (1, 0.06, 1), (0.92, 0.12, 1), (0.6, 0.1, 0.5), (0.25, 0.08, 0.1), (0, 0.1, 0)]).T
        out = w * q * (1 + 0.08 * np.sin(3 * a + late) + 0.06 * np.sin(2 * a + 2 * late) + 0.11 * k * lobe)
        c.grid(np.stack([x * r + out * np.cos(a), h + y + 0.08 * w * k * lobe + 0.07 * w * q ** 2 * np.sin(4 * a + 1.7 * late), z * r + out * np.sin(a)], -1), np.tile([paint[i] for i in (0, 1, 3, 1, 1, 1)], (60, 1)), wrap_u=True)
    return c


def _stag(size, colour, seed=0, stems=11):
    """A staghorn coral: a thicket of antlers with light tips."""
    c, rnd, paint = Clay(), random.Random(seed), _paint(colour)

    def grow(at, a, tilt, long, r, left):
        d = np.array([math.sin(tilt) * math.cos(a), math.cos(tilt), math.sin(tilt) * math.sin(a)])
        end = at + d * long
        c.tube([at, at + d * long * 0.5 - (0, 0.06 * long, 0), end], [r, r * 0.92, r * 0.84], [paint[1], paint[1 if left else 2]], 6, cap=False).ball(end, r * (0.84 if left else 0.98), paint[1 if left else 3], 1)
        for k in (-1, 1) if left else ():
            grow(end, a + k * rnd.uniform(0.35, 0.8), max(0.1, tilt + rnd.uniform(-0.5, 0.1)), long * rnd.uniform(0.6, 0.8), r * 0.86, left - 1)
    for i in range(stems):
        grow(np.array([0.0, -0.05, 0.0]), i * 2.4 + rnd.uniform(-0.2, 0.2), 1.05 * math.sqrt((i + 0.3) / stems) + 0.1, size * rnd.uniform(0.34, 0.42), size * 0.07, 2)
    return c


def _fan(size, colour, seed=0):
    """A sea fan: ribs that spread from one foot, in a thin web; it leans back."""
    c, rnd, paint = Clay(), random.Random(seed), _paint(colour)
    a, q = np.linspace(-1.15, 1.15, 25), np.linspace(0, 1, 6)
    edge = 1 - 0.12 * (a / 1.15) ** 2 + 0.05 * np.sin(7 * a + seed) + 0.04 * np.sin(13 * a + 2 * seed)
    at = lambda b, k: (size * k * math.sin(b), size * (0.12 + k * math.cos(b)), size * 0.1 * (b * k) ** 2)
    web = [[at(b, k * e) for k in q] for b, e in zip(a, edge)]
    for side in 1, -1:
        c.grid(web, paint[0], normals=np.tile((0.0, 0.0, side), (25, 6, 1)))
    for b in np.linspace(-0.95, 0.95, 6):
        for k in -0.15, 0, 0.15:
            tip = at(b + k, 0.99 * np.interp(b + k, a, edge))
            c.tube([at(b * 0.5, 0), at(b * 0.8, 0.3), at(b, 0.52 + rnd.uniform(-0.06, 0.06)), at(b + k / 2, 0.72), tip], [size * w for w in (0.045, 0.034, 0.028, 0.022, 0.016)], [paint[i] for i in (1, 1, 2, 3)], 5)
    return Clay().put(c.tube([(0, -0.2, 0), (0, size * 0.14, 0)], size * 0.06, paint[1], 7), pitch=38)


def _sponge(h, r, colour, seed=0):
    """Tube sponges: a bundle of soft pipes, open at the top."""
    c, rnd, paint = Clay(), random.Random(seed), _paint(colour)
    for i in range(6):
        a, off = i * TAU / 5 + rnd.uniform(-0.3, 0.3), r * 1.9 if i < 5 else 0
        k, w = h * (rnd.uniform(0.5, 0.85) if off else 1), r * rnd.uniform(0.85, 1.1)
        pipe = Clay().lathe([(w * 0.75, -0.2), (w * 0.85, k * 0.35), (w * 1.08, k * 0.8), (w * 1.1, k * 0.95), (w * 0.98, k), (w * 0.72, k * 0.985), (w * 0.62, k * 0.9), (w * 0.5, k * 0.7), (0, k * 0.66)],
                            [paint[1], paint[1], paint[1], paint[2], paint[3], paint[3], paint[0], _deep("#1c2a55")], 14)
        c.put(pipe, (off * math.cos(a), 0, off * math.sin(a)), yaw=90 - math.degrees(a), pitch=11 if off else 0)
    return c


def _rose(size, colour, seed=0):
    """A lettuce coral: ruffled cups with light edges, one in the other, like a rose."""
    c, paint, a = Clay(), _paint(colour), np.linspace(0, TAU, 40, endpoint=False)[:, None]
    q, y = np.array([(0, 0.2), (0.35, 0.2), (0.62, 0.6), (0.84, 0.94), (1, 1)]).T
    for i, (r, h) in enumerate(((0.5, 0.2), (0.35, 0.3), (0.2, 0.36))):
        ruffle = np.sin((8 - i) * a + seed + 2 * i) * q ** 3
        out = size * r * q * (1 + 0.12 * ruffle)
        cup = np.stack([out * np.cos(a), size * (h * y + 0.05 * r / 0.5 * np.cos((8 - i) * a + seed + 2 * i) * q ** 3), out * np.sin(a)], -1)
        p, n, colours, _ = Clay().grid(cup, np.tile([paint[k] for k in (0, 1, 1, 3)], (40, 1)), wrap_u=True).arrays()
        c.add(p, n, colours).add(p - n * 0.01, -n, colours)
    return c


def _anemone(size, colour, tip, seed=0):
    """An anemone: a thick foot and a crown of soft arms with round tips."""
    c, rnd, foot, arm = Clay(), random.Random(seed), _paint(colour), _paint(tip)
    c.lathe([(size * 0.36, -0.2), (size * 0.3, size * 0.12), (size * 0.42, size * 0.3), (size * 0.3, size * 0.36), (0, size * 0.3)], [foot[1], foot[1], foot[2], foot[0]], 16)
    for i in range(30):
        a, q = i * 2.4, 0.35 + 0.65 * math.sqrt(i / 30)
        out, side = np.array([math.cos(a), 0, math.sin(a)]), np.array([-math.sin(a), 0, math.cos(a)]) * rnd.uniform(-0.12, 0.12)
        long = size * rnd.uniform(0.34, 0.42)
        path = [out * size * 0.36 * q + (0, size * 0.28, 0) + long * ((out * q * 1.3 + side) * t + (0, (1.35 - 0.5 * q) * t - 0.8 * q * t * t, 0)) for t in (0, 0.35, 0.7, 1)]
        c.tube(path, [size * w for w in (0.074, 0.07, 0.062, 0.056)], foot[1:], 6, cap=False).ball(path[-1], size * 0.072, arm[1 + i % 2], 2)
    return c


def _sunny(c):
    """Leaves are lit from above on both sides, as if the light fell through them."""
    c.n = [(n * 0.7 + (0, 0.65, 0)) / np.linalg.norm(n * 0.7 + (0, 0.65, 0), axis=2, keepdims=True) for n in c.n]
    return c


def _grass(h, seed=0):
    """Sea grass: a large tuft and a small one, their blades spread like a fountain."""
    c, rnd, paint = Clay(), random.Random(seed), _paint(WEED)
    for x, z, size, blades in (0, 0, h, 20), (0.95, -0.35, 0.65 * h, 12):
        for i in range(blades):
            q, k = math.sqrt((i + 0.3) / blades), size * rnd.uniform(0.7, 1)
            out = q * np.array([math.cos(2.4 * i), 0, math.sin(2.4 * i)])
            path = [(x, k * (t - 0.3 * q * t * t) - 0.1, z) + out * (0.18 * size + 0.8 * k * t ** 1.7) for t in (0, 0.35, 0.7, 1)]
            c.tube(path, [0.08, 0.11, 0.08, 0.01], [paint[j] for j in (0, 1, 1 + i % 2)], 3, cap=False)
    return _sunny(c)


def _kelp(h, seed=0):
    """Kelp: long wavy ribbons that rise side by side."""
    c, rnd, paint = Clay(), random.Random(seed), _paint(WEED)
    t = np.linspace(0, 1, 13)
    for i in range(8):
        k, late, back, out = h * rnd.uniform(0.55, 1), rnd.uniform(0, TAU), rnd.uniform(0.2, 0.5), rnd.uniform(-0.35, 0.2)
        mid = k * np.stack([out * t + 0.075 * np.sqrt(t) * np.sin(8 * t + late), t - 0.05, back * t ** 1.5], 1)
        ahead = np.gradient(mid, axis=0)
        side = np.stack([ahead[:, 1], -ahead[:, 0], 0 * t], 1) / np.hypot(ahead[:, 0], ahead[:, 1])[:, None]
        half = 0.275 * (0.2 + 0.85 * np.sin(math.pi * t ** 0.7)) * np.sqrt(1 - t ** 6)
        pts = [[m + s * x * b + (0, 0, b * (0.35 * abs(x) + 0.3 * x * math.sin(9 * u + late))) for x in (-1, -0.16, 0.16, 1)] for u, m, s, b in zip(t, mid, side, half)]
        p, m, colours, _ = Clay().grid(pts, np.array([[paint[j], paint[j + 1], paint[j]] for j in (0, 0, 0, 1, 1, 1, 1, 1, 1, 2, 2, 2)])).arrays()
        c.put(Clay().add(p, m, colours).add(p - m * 0.004, -m, colours), (0.4 * math.cos(2.4 * i), 0, 0.3 * math.sin(2.4 * i)), yaw=rnd.uniform(-30, 30))
    return _sunny(c)


# ---- the gardens
STAR = 0.45, _deep(ORANGE), _deep("#ffe6b8"), 0.12
GARDENS = {  # name: rocks (x, z, half their width, height), and what grows on and beside them: (model, what it is told, x, z, yaw)
    "reef garden west": (((-24.6, 4.6, 1.9, 0.9), (-26.6, 3.0, 1.6, 0.9), (-22.7, 5.8, 1.1, 0.5), (-23.0, 3.9, 0.55, 0.35), (-25.4, -1.7, 1.3, 0.45)), (
        (_table, (1.35, SKY, 1), -23.9, 4.7, 160), (_sponge, (1.4, 0.25, YELLOW, 1), -25.9, 5.5, 0), (_stag, (1.7, PINK, 2), -24.6, 2.3, 0), (_brain, (0.75, 0.6, MINT, 3), -22.6, 0.9, 0), (star, STAR, -22.2, -0.4, 20),
        (_brain, (0.7, 0.55, LILAC, 1), -22.5, -1.6, 0), (_rose, (1.4, YELLOW, 2), -25.5, -1.6, 0))),
    "reef garden corner": (((22.4, -4.8, 1.75, 0.8), (20.8, -7.5, 1.4, 0.5), (22.9, -8.0, 1.6, 0.6), (20.4, -10.8, 1.5, 0.6), (20.5, -6.4, 0.55, 0.45), (22.0, -9.8, 0.6, 0.35)), (
        (_table, (1.35, LILAC, 2), 22.6, -4.8, 160), (_sponge, (1.5, 0.27, YELLOW, 3), 23.1, -6.5, 0), (_brain, (0.8, 0.65, MINT, 6), 21.05, -5.6, 0), (star, STAR, 19.2, -5.6, 20),
        (_rose, (1.6, RED, 2), 18.4, -10.5, 0), (_stag, (1.8, PINK, 4), 20.6, -10.6, 0))),
    "reef garden east": (((26.7, 6.1, 1.5, 0.7), (25.2, 5.0, 0.55, 0.35)), (
        (_stag, (1.6, VIOLET, 3), 26.4, 6.1, 0), (_sponge, (1.3, 0.25, YELLOW, 5), 27.9, 6.4, 0), (_rose, (1.3, PINK, 4), 27.4, 4.8, 0))),
    "reef garden south": (((-10.8, -11.0, 1.2, 0.4), (1.7, -10.9, 1.1, 0.35), (8.4, -10.9, 1.1, 0.35), (-1.0, -10.7, 0.5, 0.3)), (
        (_fan, (1.05, VIOLET, 7), -11.0, -10.9, -8), (_brain, (0.6, 0.45, PINK, 8), -9.9, -10.9, 0),
        (_brain, (0.55, 0.42, MINT, 9), 0.2, -10.7, 0), (_stag, (1.3, ORANGE, 5, 8), 1.7, -10.8, 0), (star, STAR, 5.4, -10.8, 50), (_sponge, (1.0, 0.2, YELLOW, 9), 8.0, -10.8, 0), (_rose, (1.1, PINK, 9), 9.6, -10.6, 0))),
    "reef garden north": (((15.8, 15.0, 1.5, 0.7), (-15.6, 15.6, 1.5, 0.7), (3.0, 19.5, 2.2, 1.0), (-9.5, 19.5, 2.0, 0.9), (5.3, 18.2, 0.8, 0.5), (-11.6, 18.6, 0.7, 0.4)), (
        (_table, (1.6, SKY, 3), 15.8, 15.2, 160), (_brain, (0.9, 0.7, PINK, 11), 13.7, 14.2, 0), (_brain, (1.0, 0.8, MINT, 12), -15.4, 15.4, 0), (_table, (1.8, ROSE, 4), 3.2, 19.6, 200), (_sponge, (1.8, 0.33, YELLOW, 7), 0.4, 19.0, 0), (_stag, (2.4, PINK, 8), -9.4, 19.4, 0))),
}


def _ground(x, z):
    """How high one stands at x, z: on the sand or on a rock."""
    high = [_dune(x, z)]
    for a, b, r, h in (rock for rocks, _ in GARDENS.values() for rock in rocks):
        if math.hypot(x - a, z - b) < r:
            high.append(_dune(a, b) + h * math.sqrt(1 - ((x - a) ** 2 + (z - b) ** 2) / r ** 2))
    return float(max(high))


def _garden(name):
    """A coral garden: rocks and what grows on them."""
    c, (rocks, plants) = Clay(), GARDENS[name]
    for i, (x, z, r, h) in enumerate(rocks):
        c.put(_rock(r, h, i), (x, _dune(x, z), z), yaw=70 * i)
    for model, told, x, z, yaw in plants:
        c.put(model(*told), (x, _ground(x, z) - (model not in (star, _rose)) * 0.1, z), yaw)
    return sunk(c)


def _sway(mesh, seconds, x, z, yaw=0, turn=(3, 0, 5)):
    """What grows at x, z and moves with the current, which comes from the east: the farther west, the later."""
    return mesh, seconds, (x * 0.031 + z * 0.017) % 1, motion.swing((x, SEA + _ground(x, z) - 0.05, z), turn=turn, rest=(0, yaw, 0), late=0.25)


SCENERY = {
    "reef floor": floor, **{name: lambda name=name: _garden(name) for name in GARDENS},
    "reef anemone rose": lambda: sunk(_anemone(1.5, ROSE, PINK, 1)), "reef anemone mint": lambda: sunk(_anemone(1.4, MINT, YELLOW, 2)),
    "reef fan violet": lambda: sunk(_fan(1.6, VIOLET, 1)), "reef fan red": lambda: sunk(_fan(1.35, RED, 1)),
    **{f"reef kelp {k}": lambda k=k: sunk(_kelp(3.8 + 0.6 * k, k)) for k in range(3)}, "reef grass": lambda: sunk(_grass(1.4, 1)),
}
ON_WATER = [("reef floor", 0, 0, 0, 1), *[(name, 0, 0, 0, 1) for name in GARDENS]]
SWAY = [
    _sway("reef anemone rose", 5.0, 22.6, -8.0), _sway("reef anemone mint", 5.5, 20.7, -7.6, 40), _sway("reef anemone rose", 5.0, -24.0, -0.9),
    _sway("reef fan violet", 6.0, -26.2, 3.4, 15, (2, 0, 3)), _sway("reef fan red", 6.0, 22.0, -3.8, 0, (2, 0, 3)), _sway("reef fan violet", 6.0, 22.6, -10.4, 0, (2, 0, 3)),
    *[_sway("reef grass", 4.5, *at) for at in ((-25.4, 0.4, -100), (-24.0, 0.7, 170), (-26.4, 1.0, 60), (-23.2, 6.9, 180), (19.7, -9.0, -10), (24.4, -4.4, -90), (3.5, -10.9, -60), (11.0, -10.5, 100), (-12.6, 14.6, -60))],
    *[_sway(f"reef kelp {i % 3}", 7.0, x, z, 24 * (i % 3 - 1)) for i, (x, z) in enumerate((
        (-12.4, 17.6), (-13.8, 18.4), (-12.9, 19.4), (-14.6, 20.0), (-13.3, 21.0),
        (-5.6, 19.4), (-4.2, 20.0), (-5.4, 21.0), (-3.6, 21.6), (-4.8, 22.6), (-2.8, 22.8),
        (6.4, 20.2), (7.6, 21.0), (6.0, 21.8), (7.6, 22.8), (6.4, 23.8)))],
]
