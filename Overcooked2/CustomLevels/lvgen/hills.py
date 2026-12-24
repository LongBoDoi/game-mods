"""The mountains round Highland Market, modelled with lvgen.clay: rice terraces, a road, a stream, houses, people in the clothes of
the highlands, their animals and goods. 1 unit = 1 m (a tile is 1.2 m, a chef about 1.3 m tall); the yard's top is y = 0.
Fronts point to -z, as in market.py, whose boxes, goods and houses are used here too."""
import math
import random

import numpy as np

from lvgen import motion
from lvgen.clay import Clay, TAU, mix, rgb
from lvgen.market import GOODS, WOOD, box, heap

INDIGO, RED, OCHRE, WHITE, PINK, TEAL = "#33406e", "#c8402f", "#eba52c", "#f6efe0", "#e0559a", "#2f9a8c"
BROCADE = (RED, OCHRE, INDIGO, WHITE, PINK, TEAL)
EARTH, GRASS = "#96683c", "#7fb648"
VALLEY = -0.12  # the ground outside the yard

# ---- the lie of the land: the foot of the terraces from the south-west corner north, round and back south, and what is on them
FOOT = [(-18.6, 0, -20), (-18.4, 0, -14), (-18.4, 0, -8), (-18.5, 0, -3.5), (-19.6, 0, -1.6), (-22.6, 0, 0.2), (-23.6, 0, 3.5), (-23.0, 0, 7.6), (-20.6, 0, 10.6), (-16.5, 0, 12.2), (-9, 0, 12.5), (0, 0, 12.2),
        (9, 0, 12.5), (15.5, 0, 12.4), (20.2, 0, 11.6), (24.2, 0, 9.6), (25.0, 0, 6.4), (24.2, 0, 3.2), (21.6, 0, 1.0), (20.8, 0, -1.4), (20.7, 0, -6.0), (20.8, 0, -12), (21.0, 0, -20)]
LEVELS, RISE = 8, 0.42  # terraces one above the other, metres from one to the next
FALL = (19.6, 11.6)  # where the stream comes down the terraces
STREAM = [(FALL[0], 0, FALL[1] + 0.8), (19.4, 0, 8.5), (18.9, 0, 5.2), (19.5, 0, 1.8), (19.2, 0, -2.0), (19.5, 0, -6.0), (19.1, 0, -10.0), (19.6, 0, -14.0), (19.4, 0, -20)]
CROPS = dict(  # colours of the plants' tops and flanks, their height
    young=("#a9dc58", "#6fb53c", 0.09), green=("#86c94c", "#4f9d38", 0.17), ripe=("#f4d356", "#d6a02a", 0.21), flowers=("#f5b9d3", "#cb7ba6", 0.15), water=("#aadae9", "#9fd1e3", 0.0))


def _foot():
    """Points along FOOT, the way up from each, and how far along it they are."""
    p = np.array(motion.smooth(FOOT, 0.45))[:, [0, 2]]
    core = np.stack([np.clip(p[:, 0], -12, 12), np.clip(p[:, 1], -40, 7)], 1)
    n = p - core
    return p, n / np.linalg.norm(n, axis=1, keepdims=True), np.arange(len(p)) * 0.45


def _edges(run, z, west):
    """How far each terrace's lower edge lies from the foot: (LEVELS + 1, points)."""
    out = [np.zeros_like(run)]
    for k in range(LEVELS):
        w = 1.42 + 0.42 * np.sin(run * 0.23 + 1.7 * k) + 0.22 * np.sin(run * 0.61 + 2.9 * k)
        if k == 0:
            w = w + 1.5 * np.exp(-((z + 6.0) / 2.6) ** 2) * west  # room for the buffalo
        out.append(out[-1] + np.maximum(w, 0.8))
    return np.array(out)


def _crops(run, p):
    """What grows on each terrace at each point; None: the low bank between two fields."""
    rnd, out = random.Random(11), []
    fall = int(np.argmin(np.hypot(p[:, 0] - FALL[0], p[:, 1] - FALL[1])))
    for k in range(LEVELS):
        row, i, last = [], 0, None
        while len(row) < len(run):
            kind = rnd.choice([c for c in ("young", "green", "green", "ripe", "ripe", "ripe", "flowers", "water") if c != last])
            row += [kind] * rnd.randint(9, 24) + [None]
            last = kind
        row = row[:len(run)]
        if k == 0:  # the buffalo's field
            row = ["water" if x < 0 and -9.2 < z < -3.0 else c for c, (x, z) in zip(row, p)]
        for i in range(fall - 2, fall + 3):
            row[i] = "fall"
        out.append(row)
    return out


def terraces(part, parts=3):
    """One piece of the terraces: strips along the slope, wall, bank and rows of plants."""
    p, n, run = _foot()
    edge, crops = _edges(run, p[:, 1], p[:, 0] < 0), _crops(run, p)
    size = math.ceil((len(p) - 1) / parts)
    seg = range(part * size, min(len(p) - 1, (part + 1) * size))
    c, tris, nors, cols = Clay(), [], [], []
    at = lambda i, off, y: (p[i, 0] + n[i, 0] * off, y, p[i, 1] + n[i, 1] * off)

    def quad(i, a, b, ya, yb, nor, colour):
        """From offset a to b between the points i and i + 1; a, b, ya, yb are arrays over the points."""
        q = at(i, a[i], ya[i]), at(i + 1, a[i + 1], ya[i + 1]), at(i + 1, b[i + 1], yb[i + 1]), at(i, b[i], yb[i])
        tris.extend(((q[0], q[1], q[2]), (q[0], q[2], q[3]))); nors.extend((nor, nor, nor) * 2); cols.extend((colour, colour))

    flat = lambda y: np.full(len(p), y)
    shades = {k: [rgb(mix(k, "#ffffff", t)) for t in (0.0, 0.07, 0.14)] for k in {c for a, b, _ in CROPS.values() for c in (a, b)} | {EARTH, GRASS, "#7d5530"}}
    rnd = random.Random(part)
    jag = np.array([0.72 + 0.28 * (i % 2) for i in range(len(p))])
    for k in range(LEVELS):
        y0, y1 = VALLEY + k * RISE, VALLEY + (k + 1) * RISE
        low, high = edge[k], edge[k + 1]
        for i in seg:
            into = (-n[i, 0], 0.35, -n[i, 1])
            crop = crops[k][i]
            if crop == "fall":  # white water over the wall
                quad(i, low - 0.10, low - 0.02, flat(y0), flat(y1), (0, 1, 0), "#e4f4f9" if i % 2 else "#dcf0f7")  # lit from above, not in shade
                quad(i, low - 0.02, high - 0.10, flat(y1), flat(y1), (0, 1, 0), "#b0dbea" if i % 2 else "#bce1ed")
                continue
            quad(i, low, low + 0.06, flat(y0), flat(y1 + 0.05), into, shades[EARTH if (i + k) % 3 else "#7d5530"][rnd.randrange(3)])
            quad(i, low + 0.06, low + 0.26, flat(y1 + 0.05), flat(y1 + 0.05), (0, 1, 0), shades[GRASS][rnd.randrange(3)])
            a, b = low + 0.26, high
            if crop is None:
                quad(i, a, b, flat(y1 + 0.04), flat(y1 + 0.04), (0, 1, 0), shades[GRASS][rnd.randrange(3)])
                continue
            top, flank, h = CROPS[crop]
            rows = 5 if crop == "water" else 4
            for j in range(rows):
                o0, o1 = a + (b - a) * j / rows, a + (b - a) * (j + 1) / rows
                if not h:
                    quad(i, o0, o1, flat(y1), flat(y1), (0, 1, 0), shades[top if j % 2 else flank][0])
                    continue
                mid = (o0 + o1) / 2
                ridge = y1 + h * np.roll(jag, j)
                shade = rnd.randrange(3)
                quad(i, o0, mid, flat(y1), ridge, (-n[i, 0] * 0.6, 0.8, -n[i, 1] * 0.6), shades[flank][shade])
                quad(i, mid, o1, ridge, flat(y1), (n[i, 0] * 0.35, 0.95, n[i, 1] * 0.35), shades[top][shade])
    y = VALLEY + LEVELS * RISE
    for i in seg:  # the wood above
        for j in range(4):
            a, b = edge[LEVELS] + j * 3.2, edge[LEVELS] + (j + 1) * 3.2
            quad(i, a, b, flat(y + 0.5 * j), flat(y + 0.5 * (j + 1)), (-n[i, 0] * 0.2, 1, -n[i, 1] * 0.2), mix("#5f9c40", "#86bb52", ((i // 3 + j * 2) % 4) / 4))
    return c.add(tris, nors, cols, 0.1)


def ground(x, z):
    """The height of the land at a place outside the yard."""
    p, n, run = _foot()
    core = np.array([np.clip(x, -12, 12), np.clip(z, -40, 7)])
    v = np.array([x, z]) - core
    if not v.any():  # south of the yard, far from any slope
        return VALLEY
    v = v / np.linalg.norm(v)
    away = np.abs(np.arctan2(p[:, 1] - core[1], p[:, 0] - core[0]) - math.atan2(v[1], v[0]))
    i = int(np.argmin(np.where((np.abs(core[1] - 7) > 1e-6) | (z < 7), np.abs(p[:, 1] - z) + 100 * (np.sign(p[:, 0]) != np.sign(x)), np.minimum(away, TAU - away))))
    off = float(np.dot(np.array([x, z]) - p[i], n[i]))
    edge = _edges(run, p[:, 1], p[:, 0] < 0)[:, i]
    k = int(np.sum(edge <= off))
    return VALLEY + min(k, LEVELS) * RISE + 0.156 * max(0.0, off - edge[-1])


def _side(path, half, wob=0.0, seed=0):
    """The two edges of a strip along a path of (x, y, z): arrays of (x, z)."""
    q = np.array(path)[:, [0, 2]]
    d = np.gradient(q, axis=0)
    d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
    n, s = np.stack([-d[:, 1], d[:, 0]], 1), np.arange(len(q)) * 0.5 + seed
    return q, n, half + wob * np.sin(s * 1.3), half + wob * np.sin(s * 0.9 + 2)


def strip(c, path, offsets, ys, colours, gloss=0.1, wob=0.0, seed=0):
    """A band along the path: offsets across it (left is positive), heights and the colours between them (a list: by turns)."""
    q, n, a, b = _side(path, 0.0, wob, seed)
    rows = [q + n * (o + (a if o > 0 else -b)[:, None] * (abs(o) > 0.3)) for o in offsets]
    for r0, r1, y0, y1, colour in zip(rows, rows[1:], ys, ys[1:], colours):
        pts = np.array([[(r0[i, 0], y0, r0[i, 1]), (r1[i, 0], y1, r1[i, 1])] for i in range(len(q))])
        several = colour if isinstance(colour, tuple) else (colour,)
        c.grid(pts, np.array([[rgb(several[(i * 7 // 3) % len(several)])] for i in range(len(q) - 1)]), gloss, normals=np.tile((0.0, 1.0, 0.0), (len(q), 2, 1)))
    return c


def valley(road, rows):
    """The grass between the yard (rows, as in yard()) and the terraces, with the road on it and the bed of the stream in it."""
    c, rnd, step = Clay(), random.Random(3), 0.6
    inside = ponds(rows) | {(i, j) for j, row in enumerate(rows) for i, ch in enumerate(row) if ch != " "}
    p, n, _ = _foot()
    stream = np.array(motion.smooth(STREAM, 0.5))[:, [0, 2]]
    tones = [rgb(q) for q in ("#8cc152", "#87bc4e", "#90c556", "#82b84b")]
    tris, cols = [], []
    for i in range(int(52.8 / step)):
        for j in range(int(37 / step)):
            x, z = -26.4 + (i + 0.5) * step, -21 + (j + 0.5) * step
            if (round(x / 1.2) + len(rows[0]) // 2, len(rows) // 2 - round(z / 1.2)) in inside or np.hypot(*(stream - (x, z)).T).min() < 1.38:
                continue
            k = int(np.argmin(np.hypot(*(p - (x, z)).T)))
            if np.dot((x, z) - p[k], n[k]) > 0.7:
                continue
            q = [(x + sx * step / 2, VALLEY, z + sz * step / 2) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            tone = tones[int(2 + 1.99 * math.sin(x * 0.7 + 1.3 * math.sin(z * 0.5)) * math.cos(z * 0.6)) % 4]
            tris += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]; cols += [tone, tone]
    c.add(tris, np.tile((0, 1, 0), (len(tris), 3, 1)), cols, 0.1)
    way, brook = motion.smooth(road, 0.5), motion.smooth(STREAM, 0.5)
    strip(c, way, (1.0, 0.84, 0.48, 0.26, -0.26, -0.48, -0.84, -1.0), [VALLEY + h for h in (0.004, 0.03, 0.035, 0.02, 0.035, 0.02, 0.03, 0.004)],
          ("#b0ad5e", "#d9b27a", "#c39a63", "#d9b27a", "#c39a63", "#d9b27a", "#b0ad5e"), wob=0.07)  # one colour a band: patches made it restless
    for s in (1, -1):  # the stream's banks
        strip(c, brook, tuple(s * o for o in (1.86, 1.12, 0.92, 0.72)), [VALLEY + h for h in (0.006, 0.05, -0.04, -0.34)], (("#93c257", "#86b74d"), ("#a98a55", "#9c7d4b"), ("#7d6039", "#8a6b40")), wob=0.08, seed=5 * s)
    for i in range(150):  # stones beside the road and in the stream, tufts of grass and flowers
        path, near, far = (way, 1.55, 1.7) if i % 3 else (brook, 0.55, 0.95)
        a, b = (lambda k: (path[k], path[k + 1]))(rnd.randrange(len(path) - 1))
        dx, dz = b[0] - a[0], b[2] - a[2]
        ln, off = math.hypot(dx, dz), rnd.choice((-1, 1)) * rnd.uniform(near, far)
        x, z = a[0] - dz / ln * off, a[2] + dx / ln * off
        if abs(x) < len(rows[0]) * 0.6 + 0.6 and abs(z) < len(rows) * 0.6 + 0.6:  # not into the kerb of the yard
            continue
        if i % 3 != 1:
            r = rnd.uniform(0.08, 0.2)
            c.ball((x, VALLEY + (0.02 if i % 3 else -0.10), z), (r * 1.2, r * 0.8, r), rnd.choice(("#a7a69c", "#b9b5a6", "#8f9189")), 1, 0.15, i, 0.2)
        else:
            tuft(c, x, VALLEY, z, rnd)
    return c


def tuft(c, x, y, z, rnd, bloom=True):
    for k in range(4):
        c.leaf((x, y, z), rnd.uniform(0.16, 0.26), 0.07, rnd.choice(("#6fae3c", "#8cc152")), yaw=k * 90 + rnd.uniform(0, 60), pitch=-rnd.uniform(40, 70), curl=0.15, n=2)
    if bloom:
        colour = rnd.choice((PINK, "#ffd54a", "#ffffff", "#b071d6"))
        for k in range(3):
            c.ball((x + rnd.uniform(-0.09, 0.09), y + rnd.uniform(0.12, 0.2), z + rnd.uniform(-0.09, 0.09)), 0.035, colour, 0)
    return c


def flower_field(w, d, seed=0):
    """Buckwheat in rows along x."""
    c, rnd = Clay(), random.Random(seed)
    for j in range(max(1, int(d / 0.34))):
        z = -d / 2 + (j + 0.5) * d / max(1, int(d / 0.34))
        for i in range(int(w / 0.3)):
            x = -w / 2 + (i + 0.5) * 0.3 + rnd.uniform(-0.06, 0.06)
            h = rnd.uniform(0.2, 0.32)
            c.ball((x, h * 0.5, z), (0.13, h * 0.55, 0.12), rnd.choice(("#7fae4a", "#93a850")), 0)
            c.ball((x + rnd.uniform(-0.03, 0.03), h, z), (0.13, 0.07, 0.12), rnd.choice(("#f4b6d2", "#e893bd", "#fbd9e8", "#d978ab")), 0)
    return c


# ---- the yard
def ponds(rows):
    """The tiles that the stations close in: neither floor nor outside."""
    void = {(i, j) for j in range(-1, len(rows) + 1) for i in range(-1, len(rows[0]) + 1) if not (0 <= j < len(rows) and 0 <= i < len(rows[0])) or rows[j][i] == " "}
    edge, out = [(-1, -1)], {(-1, -1)}
    while edge:
        i, j = edge.pop()
        near = {(i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)} & void - out
        out |= near
        edge += near
    return void - out


def yard(rows, tile=1.2):
    """The floor of the kitchen that is drawn in rows, top at y = 0: square slabs, all alike, one on each tile. (The user got dizzy from
    flagstones of different shapes and from a star laid in the middle.) A pond gets a stone wall, the outer edge a kerb."""
    c, water, slab, joint = Clay(), ponds(rows), "#cbc5b3", "#bfb8a6"
    at = lambda i, j: ((i - len(rows[0]) // 2) * tile, (len(rows) // 2 - j) * tile)
    paved = {(i, j) for j, row in enumerate(rows) for i, ch in enumerate(row) if ch != " "}
    for y, half, colour in (-0.008, tile / 2, joint), (0.0, tile / 2 - 0.025, slab):  # deeper joints lie in shadow, and dark lines flicker
        tris = [[(x + a * half, y, z + b * half) for a, b in t] for x, z in (at(*p) for p in sorted(paved)) for t in (((-1, -1), (1, -1), (1, 1)), ((-1, -1), (1, 1), (-1, 1)))]
        c.add(tris, np.tile((0, 1, 0), (len(tris), 3, 1)), colour, 0.1)
    for i, j in sorted(paved):
        x, z = at(i, j)
        for a, b in (1, 0), (-1, 0), (0, 1), (0, -1):
            if (i + a, j - b) in water:
                box(c, (x + a * 0.67, -0.95, z + b * 0.67), (0.14 if a else tile, 0.98, 0.14 if b else tile), "#a39c8a")
            elif (i + a, j - b) not in paved:
                box(c, (x + a * 0.77, VALLEY - 0.02, z + b * 0.77), (0.34 if a else tile - 0.03, 0.04 - VALLEY, 0.34 if b else tile - 0.03), "#b1a996")
        for a, b in (1, 1), (1, -1), (-1, 1), (-1, -1):
            if not {(i + a, j), (i, j - b), (i + a, j - b)} & (paved | water):
                box(c, (x + a * 0.77, VALLEY - 0.02, z + b * 0.77), (0.34, 0.04 - VALLEY, 0.34), "#b1a996")
    return c


# ---- people
def villager(coat=INDIGO, skirt=RED, scarf=PINK, load=None, trousers=None, arms="down", hat=None, skin="#e2aa7e", trim=OCHRE):
    """Someone in the clothes of the highlands, looking to -z. load: goods in the basket on the back. trousers: a man's, instead of a skirt."""
    c, y = Clay(), 0.42
    for s in (-1, 1):
        c.tube([(0.09 * s, 0.04, 0), (0.10 * s, 0.42, 0)], [0.068, 0.085], trousers or INDIGO, 6)
        c.ball((0.09 * s, 0.03, -0.04), (0.07, 0.04, 0.11), "#3a2c26", 1)
    if not trousers:  # a pleated skirt with bands
        pleat = lambda a, q, h: (q * (1 + 0.05 * math.sin(14 * a) * (h < 0.4)), h)
        c.lathe([(0.31, 0.12), (0.325, 0.15), (0.31, 0.19), (0.29, 0.25), (0.265, 0.31), (0.22, 0.40), (0.17, 0.50)], [WHITE, skirt, trim, skirt, INDIGO, INDIGO], 28, wobble=pleat)
    c.lathe([(0.17, y), (0.20, y + 0.10), (0.18, y + 0.30), (0.10, y + 0.42), (0, y + 0.44)], coat, 10, squash=0.8)
    c.lathe([(0.195, y + 0.04), (0.207, y + 0.07), (0.205, y + 0.11)], trim, 12, squash=0.82)  # the sash
    c.tube([(-0.10, y + 0.40, -0.05), (0.0, y + 0.22, -0.165), (0.10, y + 0.40, -0.05)], 0.018, trim, 5)
    poses = dict(down=((0.27, 0.20, -0.02), (0.22, 0.06, -0.12)), carry=((0.26, 0.20, -0.10), (0.12, 0.20, -0.27)), up=((0.32, 0.40, -0.02), (0.36, 0.64, -0.06)), rein=((0.27, 0.22, -0.02), (0.26, 0.24, 0.24)))
    for s in (-1, 1):
        (ex, ey, ez), (hx, hy, hz) = poses["down" if arms in ("wave", "rein") and s < 0 else "up" if arms == "wave" else arms]
        c.tube([(0.15 * s, y + 0.34, 0), (ex * s, y + ey, ez), (hx * s, y + hy, hz)], [0.062, 0.056, 0.05], [coat, trim if not trousers else coat], 6)
        c.ball((hx * s, y + hy, hz), 0.052, skin, 1)
    h = y + 0.60
    c.ball((0, h, 0), (0.185, 0.19, 0.18), skin, 2).ball((0, h + 0.03, 0.045), (0.195, 0.19, 0.17), "#2a2020", 2)
    for s in (-1, 1):
        c.ball((0.07 * s, h + 0.01, -0.17), (0.022, 0.032, 0.015), "#1d1a1a", 1)
        c.ball((0.115 * s, h - 0.05, -0.145), (0.034, 0.022, 0.015), "#f0917c", 1)
    if hat:
        c.lathe([(0, h + 0.10), (0.41, h + 0.06), (0.42, h + 0.075), (0.21, h + 0.24), (0.02, h + 0.40), (0, h + 0.40)], ["#b7995e", "#c9ab6c", hat, mix(hat, "#ffffff", 0.15), hat], 16)
    else:  # a wound scarf with a coloured band
        c.lathe([(0.17, h + 0.05), (0.235, h + 0.08), (0.255, h + 0.13), (0.24, h + 0.19), (0.17, h + 0.235), (0, h + 0.25)], [scarf, trim, scarf, scarf, mix(scarf, "#ffffff", 0.2)], 14)
    return basket(c, load, (0, y + 0.02, 0.27)) if load else c


def piper():
    """A man who plays the khen, the mouth organ of bamboo pipes."""
    c = villager(trousers="#2d3350", scarf="#26313f", trim=TEAL, arms="carry")
    c.ball((0.05, 0.70, -0.32), (0.07, 0.07, 0.12), "#a9713f", 2).tube([(0.0, 0.92, -0.20), (0.05, 0.72, -0.32)], 0.018, "#c9a75e", 5)
    for k in range(6):
        x = -0.05 + 0.035 * k
        c.tube([(x, 0.64, -0.36), (x + 0.12, 0.80 + 0.02 * k, -0.50), (x + 0.34, 1.02 + 0.05 * k, -0.56)], 0.019, ("#e2c274", "#cfa954")[k % 2], 5)
    return c


def basket(c, load, at):
    """The basket the highlanders carry on their back."""
    x, y, z = at
    c.lathe([(0.10, 0.0), (0.15, 0.16), (0.21, 0.40), (0.225, 0.40), (0.20, 0.34), (0, 0.33)], ["#b9853f", "#d0a05a", "#8a5f2d", "#8a5f2d", "#8a5f2d"], 10) if at == (0, 0, 0) else \
        c.put(basket(Clay(), None, (0, 0, 0)), at)
    if load:
        make = GOODS[load][0]()
        c.put(make, (x, y + 0.34, z), scale=0.8 if load in ("marigold", "lotus", "daisy") else 0.62).put(make, (x + 0.09, y + 0.30, z + 0.05), yaw=70, scale=0.5)
        for s in (-1, 1):
            c.tube([(s * 0.10, y + 0.38, z - 0.10), (s * 0.15, y + 0.36, z - 0.32), (s * 0.13, y + 0.14, z - 0.12)], 0.013, "#7a4a24", 4)
    return c


def ploughing():
    """A buffalo and the farmer behind the plough, 4.4 m long."""
    c, him = Clay(), Clay()
    for s in (-1, 1):
        him.tube([(0.10 * s, 0.0, 0.10), (0.10 * s, 0.40, 0.05)], [0.07, 0.085], "#54483c", 6)
        him.tube([(0.14 * s, 0.68, -0.24), (0.20 * s, 0.52, -0.42), (0.10 * s, 0.50, -0.62)], [0.058, 0.05, 0.045], ["#8a5a9a", "#e2aa7e"], 6)
    him.ball((0, 0.56, -0.08), (0.18, 0.17, 0.30), "#8a5a9a", 2, pitch=-28)
    him.ball((0, 0.86, -0.36), (0.17, 0.17, 0.17), "#e2aa7e", 2)
    him.put(Clay().lathe([(0, 0.0), (0.41, -0.04), (0.42, -0.025), (0.21, 0.14), (0.02, 0.30), (0, 0.30)], ["#b7995e", "#c9ab6c", "#f0dfae", "#f7ecc9", "#f0dfae"], 16), (0, 0.95, -0.38), pitch=-14)
    him.tube([(0.02, 0.55, -0.60), (0.0, 0.22, -0.72), (0.0, 0.02, -0.95)], [0.03, 0.04, 0.05], "#7a5534", 5)
    him.tube([(0.0, 0.16, -0.75), (0, 0.42, -2.0)], 0.028, "#8d6238", 5)
    return c.put(buffalo(), (0, 0, -1.0)).put(him, (0, 0, 1.75))


# ---- animals, looking to -z
def legs(c, x, z, h, r, colour, hoof="#2f2a28"):
    for sx in (-1, 1):
        for sz in (-1, 1):
            c.tube([(sx * x, h, sz * z), (sx * x * 1.04, h * 0.45, sz * z * 1.05), (sx * x, 0.05, sz * z)], [r * 1.35, r, r * 0.85], colour, 6).ball((sx * x, 0.04, sz * z - 0.01), (r, 0.05, r * 1.15), hoof, 1)
    return c


def buffalo(colour="#6b6470", rider=False):
    c, dark = legs(Clay(), 0.21, 0.46, 0.50, 0.085, colour), mix(colour, "#2f2a35", 0.35)
    c.ball((0, 0.74, 0.02), (0.36, 0.33, 0.74), colour, 3, 0.03, 1, 0.75).ball((0, 0.93, -0.36), (0.22, 0.17, 0.30), colour, 2)
    c.tube([(0, 0.82, -0.55), (0, 0.80, -0.84)], [0.21, 0.17], colour, 8)
    c.ball((0, 0.77, -1.00), (0.16, 0.16, 0.27), colour, 2, pitch=14).ball((0, 0.68, -1.22), (0.12, 0.10, 0.09), "#a89ba6", 2)
    for s in (-1, 1):
        c.tube([(0.09 * s, 0.90, -0.93), (0.34 * s, 0.98, -0.86), (0.47 * s, 1.03, -0.62), (0.40 * s, 1.09, -0.42)], [0.055, 0.048, 0.034, 0.008], ["#4a4038", "#5d5046", "#8a7a68"], 7)
        c.ball((0.21 * s, 0.82, -0.88), (0.12, 0.035, 0.06), dark, 1, yaw=20 * s).ball((0.10 * s, 0.84, -1.12), 0.028, "#1d1a1a", 1).ball((0.05 * s, 0.70, -1.30), 0.018, "#4a3a40", 0)
    c.tube([(0, 0.86, 0.74), (0.04, 0.60, 0.84), (0.02, 0.40, 0.82)], [0.03, 0.022, 0.02], colour, 5).ball((0.02, 0.36, 0.82), (0.035, 0.07, 0.035), dark, 1)
    if rider:  # a child with a flute
        c.put(villager(coat=RED, trousers="#33406e", hat="#f0dfae", arms="carry"), (0, 0.72, 0.12), scale=0.72)
        c.tube([(-0.16, 1.15, -0.14), (0.20, 1.17, -0.12)], 0.014, "#e6c878", 5)
    return c


def horse(colour="#9a5a34", mane="#3a261c", pack=("pumpkin", "cabbage")):
    c = legs(Clay(), 0.17, 0.42, 0.62, 0.062, colour)
    c.ball((0, 0.82, 0.0), (0.25, 0.25, 0.62), colour, 3, 0.02, 2, 0.8)
    c.tube([(0, 0.92, -0.42), (0, 1.16, -0.66), (0, 1.32, -0.78)], [0.20, 0.145, 0.12], colour, 8)
    c.ball((0, 1.28, -0.95), (0.105, 0.115, 0.24), colour, 2, pitch=-26).ball((0, 1.17, -1.13), (0.082, 0.078, 0.09), mix(colour, "#f0d8c0", 0.5), 1)
    c.tube([(0, 1.46, -0.80), (0, 1.33, -0.60), (0, 1.10, -0.40)], [0.05, 0.065, 0.04], mane, 6)
    for s in (-1, 1):
        c.ball((0.065 * s, 1.47, -0.80), (0.03, 0.08, 0.03), colour, 1).ball((0.09 * s, 1.31, -0.98), 0.024, "#1d1a1a", 1)
        c.tube([(0.10 * s, 1.30, -0.86), (0.095 * s, 1.18, -1.05)], 0.014, RED, 4)
    c.tube([(0, 0.92, 0.60), (0.03, 0.72, 0.76), (0.02, 0.42, 0.74)], [0.05, 0.065, 0.02], mane, 6)
    for k, colour2 in enumerate((RED, OCHRE, INDIGO, OCHRE, RED)):  # the blanket
        c.tube([(0.262 * math.cos(a), 0.835 + 0.262 * math.sin(a), -0.20 + 0.10 * k) for a in np.linspace(-0.25, math.pi + 0.25, 11)], 0.055, colour2, 5)
    for s, kind in zip((-1, 1), pack or ()):
        c.put(basket(Clay(), None, (0, 0, 0)), (0.42 * s, 0.60, 0.0), scale=(1.05, 1.0, 1.35))
        c.put(heap(kind, 0.36, 0.5, 1, 3), (0.42 * s, 0.92, 0.0), scale=0.85)
    return c


def pig(colour="#4a4146"):
    c = legs(Clay(), 0.11, 0.18, 0.20, 0.045, colour)
    c.ball((0, 0.28, 0), (0.18, 0.17, 0.33), colour, 2).ball((0, 0.29, -0.32), (0.12, 0.12, 0.15), colour, 2).ball((0, 0.27, -0.47), (0.055, 0.05, 0.03), "#d9a0a0", 1)
    for s in (-1, 1):
        c.leaf((0.06 * s, 0.38, -0.32), 0.12, 0.10, mix(colour, "#d9a0a0", 0.3), yaw=140 * s, pitch=-20, curl=0.1, n=2).ball((0.055 * s, 0.33, -0.44), 0.015, "#ffffff", 0)
    return c


def hen(colour="#c9682c", chicks=0):
    c = Clay().ball((0, 0.20, 0.02), (0.11, 0.11, 0.16), colour, 2, pitch=10).ball((0, 0.34, -0.12), (0.06, 0.075, 0.06), mix(colour, "#ffffff", 0.2), 1)
    c.tube([(0, 0.24, -0.08), (0, 0.32, -0.12)], 0.06, mix(colour, "#ffffff", 0.1), 6).ball((0, 0.42, -0.12), (0.012, 0.035, 0.045), "#e0301c", 1).ball((0, 0.33, -0.19), (0.018, 0.014, 0.03), "#f2b01e", 0)
    for k in (-1, 0, 1):
        c.leaf((0.02 * k, 0.24, 0.12), 0.20, 0.09, mix(colour, "#33251c", 0.6), yaw=14 * k, pitch=-48, curl=0.3, n=3)
    for s in (-1, 1):
        c.tube([(0.04 * s, 0.10, 0.02), (0.045 * s, 0.0, 0.0)], 0.01, "#f2b01e", 4).ball((0.045 * s, 0.35, -0.16), 0.011, "#1d1a1a", 0)
    for k in range(chicks):
        a = 1.3 + 0.8 * k
        x, z = 0.34 * math.sin(a), 0.34 * math.cos(a)
        c.ball((x, 0.07, z), (0.05, 0.05, 0.06), "#ffd84a", 1).ball((x, 0.13, z - 0.04), 0.035, "#ffd84a", 1)
    return c


def duck(colour="#f6f2ea"):
    c = Clay().ball((0, 0.09, 0.02), (0.12, 0.09, 0.19), colour, 2).tube([(0, 0.13, -0.12), (0, 0.24, -0.15)], [0.055, 0.045], colour, 6)
    c.ball((0, 0.28, -0.16), (0.058, 0.055, 0.065), "#2f7a55" if colour != "#f6f2ea" else colour, 1).ball((0, 0.27, -0.245), (0.035, 0.014, 0.05), "#f2a51e", 1)
    return c.leaf((0, 0.13, 0.15), 0.12, 0.10, mix(colour, "#8a8a8a", 0.15), pitch=-22, curl=0.1, n=2)


def carp(coats=(("#e2502b", "#fff1de"), ("#f7f0e2", "#e8622f"), ("#f0a024", "#fff1de"))):
    """Three carp that swim together, as one sees them from above: heads to -z, backs at the surface."""
    c = Clay()
    for (coat, patch), x, z, yaw in zip(coats, (0.0, 0.38, -0.34), (-0.42, 0.10, 0.36), (0, 8, -8)):
        one = Clay().ball((0, 0, 0), (0.115, 0.05, 0.34), coat, 2, gloss=0.6).ball((0, 0.016, 0.06), (0.085, 0.045, 0.12), patch, 2, gloss=0.6).ball((0, 0.012, -0.24), (0.06, 0.042, 0.06), patch, 1, gloss=0.6)
        for s in (-1, 1):
            one.leaf((0.02 * s, 0.02, 0.29), 0.24, 0.12, coat, yaw=20 * s, curl=0.05, n=2).leaf((0.09 * s, 0.015, -0.10), 0.16, 0.09, patch, yaw=62 * s, curl=0.05, n=2)
        c.put(one, (x, 0, z), yaw)
    return c


# ---- things
def wheel(r=0.42):
    """A cart's wheel in the plane x = 0."""
    c = Clay().tube([(0, r * math.cos(a), r * math.sin(a)) for a in np.linspace(0, TAU, 21)], 0.045, "#6b4526", 5)
    for k in range(4):
        a = math.pi * k / 4
        c.tube([(0, r * math.cos(a), r * math.sin(a)), (0, -r * math.cos(a), -r * math.sin(a))], 0.024, "#a9713f", 4)
    return c.ball((0, 0, 0), (0.09, 0.08, 0.08), "#4a2f1c", 1)


def cart(goods=("pumpkin", "cabbage", "melon")):
    """A cart full of goods behind a buffalo, 4 m long; its middle is the origin."""
    c = Clay().put(buffalo(), (0, 0, -0.95))
    for s in (-1, 1):
        c.put(wheel(), (0.62 * s, 0.42, 1.15)).tube([(0.40 * s, 0.62, 1.9), (0.40 * s, 0.62, 0.3), (0.34 * s, 0.86, -1.2)], 0.035, "#8d6238", 5)
    c.tube([(-0.40, 0.96, -1.28), (0, 1.08, -1.30), (0.40, 0.96, -1.28)], 0.045, "#7a5534", 6).tube([(-0.6, 0.42, 1.15), (0.6, 0.42, 1.15)], 0.04, "#4a2f1c", 5)
    for i in range(5):
        box(c, (0, 0.60, 0.42 + i * 0.36), (0.98, 0.06, 0.33), WOOD[i])
    for s in (-1, 1):
        for y in (0.74, 0.92):
            c.tube([(0.49 * s, y, 0.28), (0.49 * s, y, 2.02)], 0.03, "#a56c3c", 5)
        for z in (0.30, 1.15, 2.0):
            c.tube([(0.49 * s, 0.62, z), (0.49 * s, 0.98, z)], 0.032, "#8d5a30", 5)
    for i, kind in enumerate(goods):
        c.put(heap(kind, 0.86, 1.16 / len(goods), 2, i), (0, 0.66, 0.92 + 1.16 / len(goods) * i))
    return c.put(villager(coat="#4a5a3a", trousers="#54483c", hat="#f0dfae", arms="carry"), (0, 0.32, 0.42), scale=0.92)


def led_horse():
    return Clay().put(horse(), (0.0, 0, 0.45)).put(villager(coat=INDIGO, trousers="#3a3a48", scarf=INDIGO, trim=TEAL, arms="rein"), (-0.24, 0, -1.10)).tube([(0.02, 0.66, -0.88), (0.0, 0.98, -0.72), (0.0, 1.16, -0.66)], 0.014, "#c9ab6c", 4)


def walkers(a=("cabbage", PINK, RED), b=("marigold", RED, TEAL)):
    """Two women on their way to the market, a child between them."""
    c = Clay().put(villager(load=a[0], scarf=a[1], skirt=a[2]), (-0.30, 0, -0.35)).put(villager(coat="#26313f", load=b[0], scarf=b[1], skirt=b[2], arms="wave", trim=PINK), (0.34, 0, 0.42))
    return c.put(villager(coat=TEAL, skirt=PINK, scarf=OCHRE, trim=WHITE), (0.36, 0, -0.75), scale=0.66)


def motorbike():
    """Parked, with flowers and cabbages for the whole market."""
    c = Clay()
    for z in (-0.56, 0.52):
        c.tube([(0, 0.27 + 0.25 * math.cos(a), z + 0.25 * math.sin(a)) for a in np.linspace(0, TAU, 17)], 0.055, "#2a2a2e", 6).ball((0, 0.27, z), (0.05, 0.11, 0.11), "#b9bcc4", 1)
    c.ball((0, 0.50, -0.12), (0.12, 0.15, 0.34), "#c8302a", 2).ball((0, 0.66, 0.16), (0.13, 0.06, 0.38), "#2a2a2e", 2, box=0.3).tube([(0, 0.30, -0.56), (0, 0.72, -0.44), (0, 0.90, -0.38)], [0.04, 0.05, 0.04], "#c8302a", 6)
    c.tube([(-0.30, 0.95, -0.30), (0, 0.90, -0.40), (0.30, 0.95, -0.30)], 0.022, "#8f939c", 5).ball((0, 0.80, -0.50), (0.08, 0.08, 0.05), "#fff3c4", 1)
    box(c, (0, 0.70, 0.52), (1.1, 0.05, 0.42), "#a56c3c")
    for s, kind in ((-1, "marigold"), (1, "lotus")):
        c.put(basket(Clay(), None, (0, 0, 0)), (0.44 * s, 0.42, 0.52), scale=1.15).put(GOODS[kind][0](), (0.44 * s, 0.66, 0.52), scale=1.1)
    return c.put(heap("cabbage", 0.5, 0.42, 2, 2), (0, 0.76, 0.52))


def rack(kinds=("#f4b92c", "#e8932a"), w=2.6):
    """Corn hung up to dry, in rows under a little roof."""
    c, rnd = Clay(), random.Random(5)
    for s in (-1, 1):
        c.tube([(s * w / 2, 0, 0), (s * w / 2, 1.65, 0)], 0.055, "#7a5534", 6)
    for j, y in enumerate((1.50, 1.02)):
        c.tube([(-w / 2 - 0.1, y, 0), (w / 2 + 0.1, y, 0)], 0.04, "#8d6238", 5)
        for i in range(int(w / 0.17)):
            x = -w / 2 + 0.14 + i * 0.17
            c.ball((x, y - 0.24 + rnd.uniform(-0.02, 0.02), rnd.uniform(-0.03, 0.03)), (0.07, 0.19, 0.07), kinds[(i + j) % len(kinds)], 1, 0.06, i).ball((x, y - 0.05, 0), (0.045, 0.06, 0.045), "#e6dba0", 0)
    for s in (-1, 1):
        box(c, (0, 1.62, s * 0.24), (w + 0.5, 0.06, 0.56), "#b8954e" if s > 0 else "#c8a55c", pitch=s * 24)
    return c


def haystack(h=1.7, seed=0):
    straw = lambda a, q, y: (q * (1 + 0.045 * math.sin(9 * a + 14 * y + seed)), y)
    c = Clay().lathe([(0.75, 0.0), (0.92, 0.25), (0.90, 0.6), (0.62, 1.1), (0.22, 1.5), (0.0, 1.6)], ["#c79a3f", "#e0b955", "#ebca6a", "#dcb450", "#f0d47c"], 22, wobble=straw)
    return Clay().put(c.tube([(0, 1.4, 0), (0.02, 1.95, 0)], 0.035, "#7a5534", 5), scale=h / 1.7)


def firewood(n=5):
    c, rnd = Clay(), random.Random(2)
    for j in range(3):
        for i in range(n - j):
            r, x = rnd.uniform(0.075, 0.095), (i - (n - j - 1) / 2) * 0.185
            c.tube([(x, 0.09 + j * 0.155, -0.42), (x, 0.09 + j * 0.155, 0.42)], r, rnd.choice(("#8a5f3a", "#7a5232", "#96693f")), 7, cap=False)
            for s in (-1, 1):
                c.ball((x, 0.09 + j * 0.155, s * 0.42), (r * 0.96, r * 0.96, 0.012), "#e3bd84", 1)
    return c


def jars(kinds=((0.30, 0.62, "#8a4a2c"), (0.24, 0.48, "#5a3a2a"), (0.20, 0.36, "#a8642f"))):
    """Jars of corn wine, tied up with cloth."""
    c = Clay()
    for (r, h, colour), (x, z) in zip(kinds, ((0, 0.12), (0.46, -0.10), (0.05, -0.38))):
        c.put(Clay().lathe([(r * 0.55, 0), (r * 0.95, h * 0.3), (r, h * 0.55), (r * 0.72, h * 0.86), (r * 0.5, h * 0.94)], [mix(colour, "#2a1810", 0.3), colour, mix(colour, "#ffffff", 0.12), colour], 14, gloss=0.6)
              .lathe([(r * 0.62, h * 0.86), (r * 0.60, h * 0.96), (0, h * 1.03)], RED, 12), (x, 0, z))
    return c


def flags(a, b, n=9, sag=0.45, seed=0):
    """Little flags cut from brocade on a rope between two points."""
    a, b = np.array(a, float), np.array(b, float)
    at = lambda t: a + (b - a) * t - (0, 4 * sag * t * (1 - t), 0)
    c = Clay().tube([at(t) for t in np.linspace(0, 1, 2 * n + 1)], 0.014, "#6b4a2c", 4)
    side = (b - a) / np.linalg.norm(b - a)
    out = np.cross(side, (0, 1, 0))
    for i in range(n):
        top, colour, second = at((i + 0.5) / n), BROCADE[(i + seed) % 6], BROCADE[(i * 2 + 3 + seed) % 6]
        tilt = out * 0.14
        for w, h, tone, lift in ((0.23, 0.62, colour, 0), (0.13, 0.34, second if second != colour else WHITE, 0.004)):
            p = [top - side * w, top + side * w, top - (0, h, 0) + tilt]
            for s in (-1, 1):
                c.add([[q + out * s * (lift + 0.002) for q in p]], np.tile(out * s + (0, 0.5, 0), (1, 3, 1)), tone)
    return c


def pole(h=3.0):
    """A bamboo pole that carries the flags."""
    c = Clay().tube([(0, 0, 0), (0.02, h * 0.5, 0), (0, h, 0)], [0.055, 0.05, 0.035], ["#a9b454", "#c9c464"], 7)
    for y in np.arange(0.45, h, 0.5):
        c.lathe([(0.056, y), (0.064, y + 0.02), (0.056, y + 0.04)], "#7f8a3c", 7)
    for k in range(5):
        c.leaf((0, h - 0.05, 0), 0.5, 0.11, "#7cb84a", yaw=k * 72, pitch=-35, curl=0.4, n=3)
    return c


# ---- buildings
def cloth(c, x, y, z, w, h, colours, seed=0):
    """A length of brocade hanging down in folds, seen from -z."""
    n, bands = 7, len(colours)
    pts = np.array([[(x - w / 2 + w * i / (n - 1), y - h * j / bands, z + 0.02 * math.sin(2.6 * i + seed)) for j in range(bands + 1)] for i in range(n)])
    col = np.array([[rgb(k) for k in colours]] * (n - 1))
    return c.grid(pts, col, 0.15, normals=np.tile((0.0, 0.25, -1.0), (n, bands + 1, 1))).grid(pts + (0, 0, 0.01), col * 0.8, 0.1, normals=np.tile((0.0, 0.0, 1.0), (n, bands + 1, 1)))


def thatch(c, w, d, y, h, seed=0, tones=("#d0ad62", "#bf9a50", "#dcbb74", "#b08a44")):
    """A gable roof of straw along x: its eaves at height y, its ridge h above."""
    rnd = random.Random(seed)
    for s in (-1, 1):
        rows, cols = 4, max(4, int(w / 0.34))
        for k in range(rows):
            t0, t1 = k / rows, (k + 1.25) / rows
            for i in range(cols):
                x0, x1 = -w / 2 + w * i / cols, -w / 2 + w * (i + 1) / cols
                drop = rnd.uniform(0, 0.06)
                q = [(x0, y + h * (1 - t0) + 0.03, s * d / 2 * t0), (x1, y + h * (1 - t0) + 0.03, s * d / 2 * t0), (x1, y + h * (1 - t1) + 0.09 - drop, s * d / 2 * t1), (x0, y + h * (1 - t1) + 0.09 - drop, s * d / 2 * t1)]
                nn = np.array((0, d / 2, s * h)) / math.hypot(d / 2, h)
                tone = rnd.choice(tones)
                c.add([[q[0], q[1], q[2]], [q[0], q[2], q[3]]], np.tile(nn, (2, 3, 1)), tone)
                low = [(px, py - 0.10, pz) for px, py, pz in q[2:]]
                c.add([[q[2], q[3], low[1]], [q[2], low[1], low[0]]], np.tile((0, 0, s), (2, 3, 1)), mix(tone, "#4a3010", 0.4))
    c.tube([(-w / 2 - 0.05, y + h + 0.05, 0), (w / 2 + 0.05, y + h + 0.05, 0)], 0.10, "#a5803c", 6)
    return c


def stall(seed=0):
    """Brocades for sale: cloths on a line, folded ones on the table, under a straw roof."""
    c, w, d = Clay(), 3.2, 1.7
    for x in (-w / 2, w / 2):
        for z in (-d / 2, d / 2):
            c.tube([(x, 0, z), (x, 2.05, z)], 0.055, "#a98a4a", 6)
    thatch(c, w + 0.5, d + 0.7, 1.95, 0.75, seed)
    box(c, (0, 0.55, -0.42), (w - 0.3, 0.08, 0.8), WOOD[2])
    for x in (-w / 2 + 0.35, w / 2 - 0.35):
        for z in (-0.72, -0.12):
            c.tube([(x, 0, z), (x, 0.56, z)], 0.04, "#7a5534", 5)
    cloth(c, 0, 0.60, -0.83, w - 0.3, 0.45, (RED, OCHRE, INDIGO, WHITE, INDIGO), seed)
    rnd = random.Random(seed)
    for i in range(5):  # piles of folded cloth
        for k in range(rnd.randint(2, 4)):
            box(c, (-1.12 + 0.56 * i, 0.63 + 0.075 * k, -0.42 + 0.02 * (k % 2)), (0.44, 0.07, 0.52), BROCADE[(i * 2 + k + seed) % 6], yaw=rnd.uniform(-6, 6))
    c.tube([(-w / 2, 1.82, -d / 2 - 0.12), (w / 2, 1.82, -d / 2 - 0.12)], 0.02, "#6b4a2c", 4)
    for i, x in enumerate((-1.32, 1.32)):  # cloths at both sides, the seller between them
        cloth(c, x, 1.80, -d / 2 - 0.13, 0.52, 0.98, (INDIGO, PINK, WHITE, RED, OCHRE, RED, INDIGO)[i:] + ((TEAL,) if i else ()), i)
    return c.put(villager(scarf=RED, skirt=PINK, arms="carry"), (0.1, 0.0, 0.30))


def mud_house(w=4.4, d=3.0, wall="#d9a45c", seed=0):
    """A house of rammed earth, as on the stone plateau of Ha Giang: grey tiles, a red door, corn under the eaves."""
    c, rnd, h = Clay(), random.Random(seed), 1.75
    box(c, (0, -0.4, 0), (w + 0.3, 0.62, d + 0.3), "#9a968a")
    for i in range(int(w / 0.5) * 2):  # stones of the foundation
        c.ball((-w / 2 + 0.25 * i, 0.03, -d / 2 - 0.16), (0.16, 0.13, 0.05), rnd.choice(("#b2aea0", "#87847a", "#a29e90")), 1, 0.1, i, 0.3)
    for k in range(5):  # layers of earth
        box(c, (0, 0.2 + k * h / 5, 0), (w - 0.02 * (k % 2), h / 5 + 0.002, d - 0.02 * (k % 2)), mix(wall, "#a8763c", 0.10 + 0.14 * (k % 2)))
    y = 0.2 + h
    for s in (-1, 1):
        c.add([[(s * (w / 2 - 0.01), y, -d / 2), (s * (w / 2 - 0.01), y, d / 2), (s * (w / 2 - 0.01), y + 1.0, 0)]], np.tile((s, 0, 0), (1, 3, 1)), mix(wall, "#a8763c", 0.1))
    ns, nr, W = int((w + 1.0) / 0.26), 6, w + 1.0
    for s in (-1, 1):  # rows of tiles, light and dark
        for i in range(ns):
            x = -W / 2 + (i + 0.5) * W / ns
            for k in range(nr):
                t0, t1, run = k / nr, (k + 1) / nr, d / 2 + 0.55
                yy = lambda t: y + 1.12 - 1.42 * t
                tone = rnd.choice(("#8d8378", "#7c736a", "#9a9086", "#6f675f") if i % 2 else ("#a49a8e", "#978d82"))
                q = [(x + e * W / ns * 0.5, yy(t) + (0.0 if t == t0 else 0.05), s * t * run) for e, t in ((-1, t0), (1, t0), (1, t1), (-1, t1))]
                c.add([[q[0], q[1], q[2]], [q[0], q[2], q[3]]], np.tile((0, 0.82, s * 0.57), (2, 3, 1)), tone)
                low = [(px, py - 0.09, pz) for px, py, pz in q[2:]]
                c.add([[q[2], q[3], low[1]], [q[2], low[1], low[0]]], np.tile((0, 0, s), (2, 3, 1)), mix(tone, "#2a2420", 0.4))
    box(c, (0, y + 1.10, 0), (W + 0.05, 0.13, 0.24), "#5f574f")
    box(c, (0, 0.2, -d / 2 - 0.03), (1.0, 1.42, 0.08), "#6b3a24")
    for s in (-1, 1):
        box(c, (s * 0.21, 0.22, -d / 2 - 0.06), (0.39, 1.32, 0.08), "#a83a2a")
        box(c, (s * 0.21, 0.95, -d / 2 - 0.085), (0.20, 0.30, 0.06), OCHRE)  # the red paper of the New Year
        box(c, (s * 1.35, 0.80, -d / 2 - 0.03), (0.72, 0.62, 0.08), "#6b3a24")
        box(c, (s * 1.35, 0.86, -d / 2 - 0.05), (0.56, 0.50, 0.08), "#3a2a22")
        for k in range(7):  # corn, bundled
            c.ball((s * (0.72 + 0.24 * k), y - 0.16 - 0.03 * (k % 2), -d / 2 - 0.34), (0.075, 0.17, 0.075), ("#f4b92c", "#e8932a", "#f7cf52")[k % 3], 1, 0.06, k)
    c.tube([(-W / 2 + 0.2, y + 0.02, -d / 2 - 0.34), (W / 2 - 0.2, y + 0.02, -d / 2 - 0.34)], 0.03, "#6b4a2c", 4)
    return c


def footbridge(length=3.4, w=1.15):
    """Bamboo over the stream, along x."""
    c = Clay()
    bow = lambda x: 0.16 + 0.24 * (1 - (2 * x / length) ** 2)
    n = int(length / 0.14)
    for i in range(n):
        x = -length / 2 + (i + 0.5) * length / n
        c.tube([(x, bow(x), -w / 2), (x, bow(x), w / 2)], 0.062, ("#d3b46c", "#c2a158", "#b8954e")[i % 3], 5)
    for s in (-1, 1):
        c.tube([(x, bow(x) + 0.52, s * w / 2) for x in np.linspace(-length / 2, length / 2, 9)], 0.034, "#a98a4a", 5)
        for x in np.linspace(-length / 2 + 0.08, length / 2 - 0.08, 5):
            c.tube([(x, -0.35, s * w / 2), (x, bow(x) + 0.54, s * w / 2)], 0.034, "#8d6f3a", 5)
    return c


# ---- plants and stones
def blossom_tree(h=2.6, seed=0, colours=("#f7a8c8", "#fbc7dc", "#ee86b2", "#fde3ee")):
    """A peach tree in flower."""
    c, rnd = Clay(), random.Random(seed)
    c.tube([(0, 0, 0), (0.08, h * 0.25, 0.03), (0.0, h * 0.48, 0)], [0.17, 0.13, 0.10], "#6b4a3a", 7)
    for i in range(6):
        a, up = i * TAU / 6 + rnd.uniform(-0.3, 0.3), rnd.uniform(0.62, 0.95)
        tip = (0.42 * h * math.cos(a) * rnd.uniform(0.7, 1), h * up, 0.42 * h * math.sin(a) * rnd.uniform(0.7, 1))
        c.tube([(0, h * 0.42, 0), (tip[0] * 0.5, h * (0.42 + up) / 2 + 0.06, tip[2] * 0.5), tip], [0.08, 0.05, 0.02], "#7a5545", 5)
        for k in range(7):
            r = rnd.uniform(0.22, 0.38)
            c.ball((tip[0] * rnd.uniform(0.35, 1.1) + rnd.uniform(-0.2, 0.2), tip[1] + rnd.uniform(-0.16, 0.2), tip[2] * rnd.uniform(0.35, 1.1) + rnd.uniform(-0.2, 0.2)), (r, r * 0.8, r), colours[(i + k) % 4], 1, 0.14, i * 5 + k)
    return c.ball((0, h * 0.92, 0), (0.42, 0.3, 0.42), colours[0], 2, 0.14, seed)


def cedar(h=3.4, seed=0, tone="#3f7f46"):
    """The tall conifers above Sa Pa."""
    c = Clay().tube([(0, 0, 0), (0, h * 0.3, 0)], [0.13, 0.10], "#6b4a34", 6)
    for k in range(5):
        y, r = h * (0.16 + 0.165 * k), 0.30 * h * (1 - 0.18 * k)
        wob = lambda a, q, yy, k=k: (q * (1 + 0.13 * math.sin(7 * a + 2 * k + seed) * (q > r * 0.6)), yy - 0.05 * math.sin(7 * a + 2 * k + seed) * (q > r * 0.6))
        c.lathe([(r, y), (r * 0.52, y + h * 0.13), (0.0, y + h * 0.27)], [mix(tone, "#a9d468", 0.10 + 0.08 * k), mix(tone, "#a9d468", 0.28 + 0.08 * k)], 14, wobble=wob)
    return c


def rocks(seed=0, n=4):
    """Pointed grey rocks of the stone plateau."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        h, a = rnd.uniform(0.4, 1.0), i * 2.4
        c.ball((0.42 * math.cos(a) * (i > 0), h * 0.35, 0.36 * math.sin(a) * (i > 0)), (h * 0.45, h * 0.75, h * 0.40), rnd.choice(("#9a9c9a", "#87898a", "#adada6")), 2, 0.22, seed * 9 + i, 0.25, yaw=rnd.uniform(0, 90))
    return tuft(tuft(c, 0.55, 0, -0.3, rnd), -0.5, 0, -0.35, rnd, False)
