"""What shines in Lantern Festival, made of clay: flames, candles, stars, moons, lanterns. Small as on a plate; the scenery puts them in
larger. Whatever is drawn with the gloss GLOW shines by itself, whatever the light. It has no shades of its own, so each lamp has a
brighter heart and darker edges. x is right, z is away from the chef, who looks down: what stands leans back a little."""
import math
import random

import numpy as np
from PIL import Image

from lvgen import clay
from lvgen.clay import GLOW, TAU, Clay, Painted, fewer, mix, rgb

FIRE = "#ff7a1f", "#ffb92e", "#fff38a"  # a flame: its edge, its body, its heart
EMBER = "#e8371c", "#ff7a1f", "#ffc83c"
SEA = "#1fb6d8", "#5ff0ff", "#e6ffff"  # the cold light of sea creatures
VIOLET = "#8a4dff", "#c79bff", "#f6eaff"
PINK = "#ff4f9a", "#ff9ccb", "#fff0f7"
LEAF = "#4fc94a", "#a4ff6b", "#f4ffd2"
GOLD = "#ffb020", "#ffd84f", "#fff7c2"


def glow(c):
    """The same model, all of it shining."""
    out = Clay().put(c)
    out.g = [np.full(len(g), GLOW) for g in out.g]
    return out


def lit(c, at, r, colour="#ffb92e", share=0.9, steps=4):
    """Light of a lamp at `at` falls on the model c: what lies nearer than r takes on its colour, in a few steps. What shines itself stays."""
    p, n, col, g = c.arrays()
    d, lamp = np.asarray(at, float) - p.mean(1), rgb(colour)
    far = np.maximum(np.linalg.norm(d, axis=1), 1e-6)
    faces = np.clip(np.einsum("ij,ij->i", n.mean(1), d) / far, 0, 1) * 0.7 + 0.3
    k = (np.round(np.clip(1 - far / r, 0, 1) ** 0.7 * faces * steps) / steps * share * (g < GLOW))[:, None]
    out = Clay()
    out.p, out.n, out.g = [p], [n], [g]
    out.c = [1 - (1 - col * (1 - k * (1 - lamp) * 0.75)) * (1 - lamp * k * 0.5)]
    return out


def flame(h=0.1, r=0.028, seed=0, colours=FIRE, back=18):
    """A flame that stands on y = 0: three drops, each brighter one a little nearer to the camera, so that all three show."""
    rnd, c, t = random.Random(seed), Clay(), np.linspace(0, 1, 7 if clay.LOD else 11)
    sway, way = rnd.uniform(0.25, 0.6), rnd.choice((-1, 1))
    for k, colour in enumerate(colours):
        s = 1 - 0.3 * k
        path = [(way * r * s * sway * math.sin(4.4 * q) * q * 1.5, h * s * q, 0) for q in t]
        off = r * (1 - s) * 1.9
        c.put(Clay().tube(path, [max(0.0012, r * s * math.sin(math.pi * min(1, 0.09 + 0.91 * q ** 0.72)) ** 0.85) for q in t], colour, fewer(10), GLOW, cap=False), (0, off * 0.866, -off * 0.5), pitch=back)
    return c


def fire(r=0.07, h=0.14, n=6, seed=0, colours=FIRE):
    """A small fire: n flames round a large one."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        a = i * TAU / n + rnd.uniform(-0.2, 0.2)
        c.put(flame(h * rnd.uniform(0.5, 0.75), r * 0.42, seed + i, colours), (r * 0.72 * math.cos(a), 0, r * 0.72 * math.sin(a)), roll=-14 * math.cos(a))
    return c.put(flame(h, r * 0.62, seed + 9, colours), (0, h * 0.02, -r * 0.1))


def candle(h=0.12, r=0.022, colour="#fff3d6", drips=3, seed=0, size=1.0):
    """A candle with drops of wax down its sides; its upper end is lit through by the flame. size: of the flame."""
    rnd, n = random.Random(seed), fewer(14)
    warm = mix(colour, "#ffd27a", 0.45)
    c = Clay().lathe([(r * 1.03, 0), (r, h * 0.06), (r, h * 0.72)], colour, n, gloss=0.35)
    c.lathe([(r, h * 0.72), (r * 0.99, h * 0.97), (r * 0.82, h), (r * 0.3, h * 0.965)], warm, n, gloss=GLOW)
    for i in range(drips):
        a, low = -math.pi / 2 + (i - (drips - 1) / 2) * 1.1 + rnd.uniform(-0.3, 0.3), h * rnd.uniform(0.35, 0.7)
        x, z = r * 1.02 * math.cos(a), r * 1.02 * math.sin(a)
        c.tube([(x * 0.9, h * 0.985, z * 0.9), (x, h * 0.93, z), (x, low, z)], [r * 0.16, r * 0.2, r * 0.27], mix(colour, "#ffffff", 0.35), 6, 0.5).ball((x, low, z), r * 0.28, mix(colour, "#ffffff", 0.35), 1, gloss=0.5)
    c.tube([(0, h * 0.95, 0), (0, h + r * 0.55, 0)], r * 0.09, "#4a3222", 5)
    return c.put(flame(r * 3.7 * size, r * 0.92 * size, seed), (0, h + r * 0.2, 0))


def star(r=0.12, h=0.035, colours=GOLD, arms=5, slim=0.42, turn=0.0):
    """A cut star lying on y = 0, one point away from the chef; its facets are light and dark in turn."""
    c, top = Clay(), np.array((0, h, 0))
    at = lambda i: np.array((math.cos(math.pi / 2 + turn + i * math.pi / arms), 0, math.sin(math.pi / 2 + turn + i * math.pi / arms))) * r * (slim if i % 2 else 1)
    for i in range(2 * arms):
        a, b = at(i), at(i + 1)
        c.add([[top, a, b]], [[(0, 1, 0)] * 3], colours[1] if i % 2 else colours[0], GLOW)
        c.add([[a, b, b - (0, h * 0.4, 0)], [a, b - (0, h * 0.4, 0), a - (0, h * 0.4, 0)]], [[(a + b)] * 3] * 2, mix(colours[0], "#7a3a10", 0.35), 0.3)
    c.put(Clay().ball((0, h * 0.62, 0), (r * 0.2, h * 0.6, r * 0.2), colours[2], 1, gloss=GLOW))
    return Clay().put(c, (0, h * 0.4, 0))


def moon(r=0.14, h=0.05, colours=GOLD, bite=0.62, turn=35):
    """A crescent lying on y = 0, open to the right. bite: how much of it is missing."""
    n, m = fewer(30), 6
    a, v = np.linspace(-1, 1, n + 1), np.linspace(-1, 1, m + 1)
    pts, cells = np.zeros((n + 1, m + 1, 3)), []
    for i, q in enumerate(a):
        b = q * (math.pi - 0.62)
        out, thick = np.array((-math.cos(b), math.sin(b))) * r, r * bite * 1.02 * math.cos(q * math.pi / 2) ** 0.8 + 0.0008
        for j, w in enumerate(v):
            x, z = out * (1 - thick / r * (w + 1) / 2)
            pts[i, j] = x, h * math.sqrt(max(0, 1 - w * w)) * (thick / (r * bite)) ** 0.6, z
    for i in range(n):
        cells += [colours[2] if j in (1, 2) else colours[1] if j < 5 else colours[0] for j in range(m)]
    return Clay().put(Clay().grid(pts[::-1], [rgb(k) for k in cells], GLOW), yaw=-turn)


def rays(r0=0.1, r1=0.16, n=12, colours=GOLD, h=0.018, short=0.75):
    """The rays of a sun lying on y = 0, long and short in turn, from r0 to r1."""
    c = Clay()
    for i in range(n):
        a, r, w = i * TAU / n + math.pi / 2, r1 if i % 2 == 0 else r0 + (r1 - r0) * short, math.pi / n * 0.86
        q = lambda b, k, y=0.0: (k * math.cos(b), y, k * math.sin(b))
        tip, back = q(a, r), q(a, r0, h)
        for s, colour in ((-1, colours[0]), (1, colours[1])):
            c.add([[q(a + s * w, r0), tip, back]], [[(0, 1, 0)] * 3], colour, GLOW)
    return c


def lantern(r=0.1, h=0.17, colours=("#d8281c", "#ff5a2e", "#ffb060"), ribs=10, gold="#ffc23a", tassel=True, fat=2.2):
    """A round paper lantern standing on y = 0 (its tassel lies to the chef), lit from inside: each field between two ribs is brighter in its middle."""
    k = 4
    n, m = ribs * k, 6 if clay.LOD else 9
    t, a = np.linspace(-1, 1, m + 1), np.linspace(0, TAU, n, endpoint=False) + math.pi / ribs
    q = np.array([(1 - abs(w) ** fat * 0.62) for w in t])
    puff = lambda j: 1 + 0.045 * math.sin(math.pi * (j % k) / k)
    pts = np.array([[(r * g * puff(j) * math.cos(b), h * (0.5 + 0.41 * w), r * g * puff(j) * math.sin(b)) for g, w in zip(q, t)] for j, b in enumerate(a)])
    shade = lambda j, i: colours[0] if j % k in (0, k - 1) and abs(t[i] + 1 / m) > 0.72 else colours[1] if j % k in (0, k - 1) or abs(t[i] + 1 / m) > 0.5 else colours[2]
    c = Clay().grid(pts, [rgb(shade(j, i)) for j in range(n) for i in range(m)], GLOW, wrap_u=True)
    for y, s in ((h * 0.09, -1), (h * 0.91, 1)):
        c.lathe([(r * 0.44, y - s * h * 0.02), (r * 0.46, y + s * h * 0.045), (r * 0.36, y + s * h * 0.09), (0, y + s * h * 0.09)][::s], [gold, mix(gold, "#ffffff", 0.25), gold][::s], fewer(16), gloss=0.8)
    if tassel:
        c.put(tassel_of(h * 0.62, colours[0], gold), (0, 0.004, -r * 0.8))
    return c


def tassel_of(length=0.1, colour="#d8281c", gold="#ffc23a"):
    """A tassel that lies on y = 0 and points to the chef, with a gold knot."""
    c = Clay().ball((0, length * 0.11, -length * 0.1), length * 0.12, gold, 1, gloss=0.8)
    for i in range(5):
        x = (i - 2) * 0.09 * length
        c.tube([(x * 0.3, length * 0.1, -length * 0.16), (x * 1.3, length * 0.09, -length * 0.55), (x * 2.0, length * 0.05, -length * (1.0 - 0.03 * abs(i - 2)))], [length * 0.055, length * 0.06, length * 0.035], mix(colour, "#ffffff", 0.12 * (i % 2)), 5, 0.4)
    return c


def lamps(points, r=0.012, colours=GOLD):
    """Little round lamps at these places."""
    c = Clay()
    for i, p in enumerate(points):
        c.ball(p, r, colours[1], 1, gloss=GLOW).ball(np.asarray(p, float) + (0, r * 0.62, -r * 0.5), r * 0.55, colours[2], 1, gloss=GLOW)
    return c


def window(w, h):
    """A lit window that stands on y = 0 and looks to the chef, round at the top."""
    a = np.linspace(0, math.pi, 7)
    edge = [(-w / 2, 0), *[(-w / 2 * math.cos(b), h - w / 2 + w / 2 * math.sin(b)) for b in a], (w / 2, 0)]
    c, mid, frame = Clay(), (0, h * 0.45), "#4a3222"
    for (x0, y0), (x1, y1) in zip(edge, edge[1:] + edge[:1]):
        c.add([[(x0, y0, 0), (x1, y1, 0), (*mid, 0)]], [[(0, 0, -1)] * 3], GOLD[1], GLOW)
        c.tube([(x0, y0, 0), (x1, y1, 0)], w * 0.09, frame, 5, 0.3)
    c.ball((0, h * 0.42, 0), (w * 0.26, h * 0.24, w * 0.04), GOLD[2], 1, gloss=GLOW)
    return c.tube([(0, 0, -w * 0.04), (0, h, -w * 0.04)], w * 0.05, frame, 4, 0.3).tube([(-w / 2, h * 0.5, -w * 0.04), (w / 2, h * 0.5, -w * 0.04)], w * 0.05, frame, 4, 0.3)


# ---- for the scenery
def halo(r, colour, strong, at=(0, 0, 0), hole=0):
    """The light in the water round a lamp that moves, whose middle is `at`: a see-through disc. It lies flat, so it looks the same whichever way the lamp turns.
    hole: the share of r in its middle that stays clear, so that the lamp keeps its own colours."""
    def paint(size=64):
        y, x = np.mgrid[0:size, 0:size] / (size - 1) * 2 - 1
        d = np.hypot(x, y)
        a = np.clip(1 - d, 0, 1) ** 1.8 * strong * (np.clip(d / hole, 0.15, 1) ** 2 if hole else 1)
        return Image.fromarray(np.dstack([*(np.full((size, size), v * 255) for v in rgb(colour)), a * 255]).astype(np.uint8), "RGBA")
    x, y, z = at
    c = Painted(paint, x - r, z - r, x + r, z + r)
    c.add([[(x - r, y, z - r), (x - r, y, z + r), (x + r, y, z + r)], [(x - r, y, z - r), (x + r, y, z + r), (x + r, y, z - r)]], np.tile((0.0, 1.0, 0.0), (2, 3, 1)), colour)
    return c
