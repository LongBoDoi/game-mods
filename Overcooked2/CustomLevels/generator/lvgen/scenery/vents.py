"""The fire side of Lantern Festival: the lamp smith's forge in the west, and behind it, up to the north-west corner, black smokers with giant tube worms and
yeti crabs. What stands still is modelled where it stands: x and z are the level's, y counts from the sea floor. Whoever has a face looks to -z."""
import math
import random

import numpy as np

from lvgen import motion
from lvgen.scenery import lights, trench
from lvgen.clay import GLOW, TAU, Clay, curve, mix, rgb, rot
from lvgen.scenery.lampfolk import carp_lantern, lampling, star_lantern
from lvgen.dishes.looks_turtleback import claw, eyes
from lvgen.scenery.trench import SEA, night, river

STONE = "#8f86a8", "#a094b0", "#7d789c"  # basalt and pillow lava
IRON, STEEL, LEATHER, WOOD, GOLD, BRASS, WHITE = "#86a0e8", "#d8e4ff", "#c87a48", "#c08850", "#ffc23a", "#ffaa58", "#fffaf0"
HOT = "#c8341a", "#f0601c", "#ff9a2e", "#ffd45a"  # from the edge of a fire to its heart
CAMERA = -46  # the yaw of who looks at the player from here
FURNACE, SMITH, ANVIL, BELLOWS, RACK = (-23.7, 0, 7.0), (-24.5, 0, 3.65), (-22.75, 0, 3.0), (-25.84, 0, 7.1), (-23.6, 0, 1.05)
CRABS = (-22.5, 9.2, CAMERA), (-22.9, 13.9, -20)  # x, z, yaw
WORMS = -24.1, 10.0
SMOKERS = {  # name of the group -> chimneys: path, radii, pots, where a crack runs up (an angle), the seed of their shape
    "front": [
        ([(-23.4, -0.1, 11.5), (-23.0, 1.3, 11.6), (-23.4, 2.5, 11.5), (-23.1, 3.7, 11.5)], (1.25, 0.95, 0.78, 0.64), 4, -1.3, 5),
        ([(-25.2, -0.1, 11.2), (-25.0, 1.0, 11.2), (-25.3, 2.1, 11.2)], (0.85, 0.66, 0.56), 3, -0.9, 6),
        ([(-22.2, -0.1, 10.7), (-21.85, 0.9, 10.6), (-22.0, 1.9, 10.7)], (0.72, 0.52, 0.4), 3, -0.7, 7),
        ([(-21.0, -0.1, 12.6), (-21.1, 1.3, 12.7), (-20.8, 2.8, 12.6)], (1.0, 0.72, 0.52), 3, -1.1, 8)],
    "back": [
        ([(-22.6, -0.1, 18.0), (-22.2, 2.4, 18.0), (-22.6, 4.6, 18.1), (-22.0, 6.2, 18.0)], (1.6, 1.15, 0.9, 0.7), 4, None, 4),
        ([(-20.9, -0.1, 16.4), (-20.7, 1.6, 16.4), (-21.0, 3.2, 16.4)], (1.1, 0.8, 0.55), 3, None, 5)]}
LAMPS = [
    (-21.8, -4.4, 5.1, 4.5, "#ff7418", 0.8), (-23.7, -1.6, 7.0, 2.4, "#ff6a1f", 0.4), (*np.add(ANVIL, (0, 1.2 + SEA, 0)), 2.0, "#ffb63a", 0.35),  # before the furnace's mouth, its top, the star on the anvil
    (-24.7, -3.9, 1.0, 2.3, "#ffa030", 0.45), (-22.5, -3.9, 1.0, 2.3, "#ffa030", 0.45),  # the finished lanterns
    (-23.0, -4.5, 9.9, 2.6, "#ff5a18", 0.5), (-25.6, -4.5, 10.0, 2.2, "#ff5a18", 0.45),  # the cracks in the ground
    *((x, -3.8, z, 1.8, "#ffd060", 0.4) for x, z, _ in CRABS), *((x, SEA + y + 0.35, z, 2.2, "#ff6a1f", 0.45) for group in SMOKERS.values() for path, *_ in group for x, y, z in path[-1:]),
]
HEARTH = (-22.35, -3.8, 5.3, 4.8, "#ff7418", 0.8)  # the fire in the mouth as the models see it; in LAMPS its haze would veil the flames


def _lit(c, at=(0, 0, 0), yaw=0, dark=0.45, strong=1.8):
    """A model in the light of this side; at: where it will stand, its height over the sea floor."""
    return night(c, [(*q[:5], q[5] * strong) for q in (HEARTH, *LAMPS[1:])], (at[0], SEA + at[1], at[2]), yaw, dark)


def _pillow(c, on, u, v, high, colour, gap):
    """A round stone on the surface on(u, v), which fills the field from u[0] to u[1] and v[0] to v[1] but for a gap at its edges."""
    q = np.array((-1, -0.88, -0.5, 0, 0.5, 0.88, 1))
    p = np.array([[on(np.interp(i * (1 - 0.15 * j * j), (-1, 1), u), np.interp(j * (1 - 0.15 * i * i), (-1, 1), v)) for j in q] for i in q])
    out = np.cross(np.gradient(p, axis=1), np.gradient(p, axis=0))
    out /= np.linalg.norm(out, axis=2, keepdims=True)
    p = p + (p[3, 3] - p) * gap / 2 / np.linalg.norm(p[0, 3] - p[3, 3]) + out * (high * np.sqrt((1 - q ** 4)[:, None] * (1 - q ** 4)))[..., None]
    return c.grid(p, colour, 0.3)


def _arch(r, n, size, colour):
    """A ring of n round stones that lies on y = 0."""
    c = Clay()
    for a in (np.arange(n) + 0.5) * TAU / n:
        c.ball((r * math.cos(a), 0, r * math.sin(a)), (size, size * 0.95, 0.88 * math.pi * r / n), colour, 3, box=0.6, yaw=-math.degrees(a))
    return c


# ---- the forge
BELLY = curve([(1.45, -0.1), (1.62, 0.42), (1.6, 0.95), (1.36, 1.5), (0.98, 1.98), (0.72, 2.35), (0.66, 2.7), (0.8, 3.0)], 60)  # the furnace's outline: radius, height
MOUTH = np.array((0, 0.95, -1.58))  # the middle of its mouth


def _wall(a, t):
    """A place on the furnace: a, the angle from its front to the right; t, how far up its outline, 0 to 1."""
    r, y = (np.interp(t * 59, np.arange(60), k) for k in BELLY.T)
    return np.array((r * math.sin(a), y, -r * math.cos(a)))


def furnace():
    """A pot-bellied furnace of pillow lava, its mouth at -z; the fire inside shines through the joints."""
    c, rnd = Clay(), random.Random(3)
    away = lambda p: np.linalg.norm(p - MOUTH)
    turns, ups = np.linspace(-2.5, 2.5, 31), np.linspace(0, 1, 17)
    for a0, a1 in zip(turns, turns[1:]):
        for t0, t1 in zip(ups, ups[1:]):
            far = away(_wall((a0 + a1) / 2, (t0 + t1) / 2))
            if far > 0.7:
                c.grid([[_wall(a, t) for t in (t0, t1)] for a in (a0, a1)], HOT[1] if far < 1.2 else HOT[0] if far < 1.8 else "#7a2a22", GLOW)
    rows = np.cumsum([0, 1.2, 1.2, 1.15, 1.1, 1, 0.85])
    for k, (t0, t1) in enumerate(zip(rows / rows[-1], rows[1:] / rows[-1])):
        n = max(6, round(TAU * np.hypot(*_wall(0, (t0 + t1) / 2)[[0, 2]]) / 1.02))
        cuts = [(i + 0.5 * (k % 2) + rnd.uniform(-0.12, 0.12)) * TAU / n for i in range(n)]
        for a0, a1 in zip(cuts, [*cuts[1:], cuts[0] + TAU]):
            mid = _wall((a0 + a1) / 2, (t0 + t1) / 2)
            if mid[2] < 0.9 and away(mid) > 0.8:
                _pillow(c, _wall, (a0, a1), (t0, t1), rnd.uniform(0.15, 0.23), STONE[rnd.randrange(3)], 0.07)
    mouth = Clay().lathe([(0.76, 0.1), (0.7, -0.15), (0.56, -0.4), (0.3, -0.58), (0, -0.62)], [HOT[1], HOT[2], HOT[3], "#fff2b0"], 20, gloss=GLOW).put(_arch(0.9, 9, 0.24, "#d0b8b0"), (0, 0.04, 0))
    c.put(mouth, MOUTH, pitch=-65)
    return c.lathe([(0.72, 3.0), (0.6, 2.8), (0.32, 2.65), (0, 2.6)], HOT[1:], 14, gloss=GLOW).put(_arch(0.78, 8, 0.19, "#b8a4ac"), (0, 3.02, 0))


def coals():
    """A heap of glowing coal in a ring of stones."""
    r = 0.55
    c, rnd = _arch(r, 9, 0.18, STONE[1]), random.Random(5)
    c.ball((0, 0, 0), (r, 0.2, r), HOT[1], 2, gloss=GLOW)
    for i in range(12):
        a, q = i * 2.4, r * 0.8 * math.sqrt(i / 12)
        at, size, cold = (q * math.cos(a), 0.34 * (1 - q / r) + 0.12, q * math.sin(a)), rnd.uniform(0.15, 0.2), i % 4 == 2
        c.ball(at, size, "#5a4a5c" if cold else HOT[1 + i % 2], 1, 0.12, i, gloss=0.2 if cold else GLOW)
        if not cold:
            c.ball(np.add(at, (size * 0.3, size * 0.5, -size * 0.35)), size * 0.62, HOT[2 + i % 2], 1, gloss=GLOW)
    return c


def anvil():
    """An anvil on a piece of a basalt column, its horn at -x."""
    c = Clay().lathe([(0.6, 0), (0.58, 0.2), (0.52, 0.26), (0, 0.26)], [STONE[0], mix(STONE[1], "#ffffff", 0.3), STONE[1]], 6, gloss=0.25)
    for y, h, long, wide, colour in (0.34, 0.09, 0.42, 0.3, IRON), (0.5, 0.13, 0.22, 0.15, IRON), (0.71, 0.13, 0.52, 0.27, STEEL):
        c.ball((0.05, y, 0), (long, h, wide), colour, 3, box=0.35, gloss=0.7)
    return c.tube([(-0.38, 0.73, 0), (-0.62, 0.74, 0), (-0.84, 0.78, 0), (-1.05, 0.86, 0)], [0.22, 0.19, 0.12, 0.03], STEEL, 10, 0.7)


def rack():
    """The frame on which finished lanterns hang, along x."""
    c = Clay()
    for s in (-1, 1):
        c.tube([(s * 2.42, 0, 0.1), (s * 2.38, 0.9, 0), (s * 2.32, 1.95, -0.05)], [0.12, 0.09, 0.08], WOOD, 8, 0.3)
        c.ball((s * 2.42, 0.06, 0.1), (0.24, 0.12, 0.24), STONE[1], 2).ball((s * 2.75, 2.02, 0), 0.13, BRASS, 2, gloss=0.8)
    return c.tube(curve([(-2.73, 2.0, 0), (-2.32, 1.87, 0), (0, 1.8, 0), (2.32, 1.87, 0), (2.73, 2.0, 0)], 11), 0.075, mix(WOOD, "#ffffff", 0.15), 8, 0.3)


def ware(which):
    """Every second of the finished lanterns, from the beam they hang on (the origin) down."""
    c = Clay()
    for i, x in list(enumerate((-1.8, -0.7, 0.48, 1.66)))[which::2]:
        c.tube([(x, 0.06, 0), (x, -0.7, 0)], 0.03, BRASS, 5)
        if i % 2 == 0:
            tones, fat = ((lights.EMBER, 2.2), (lights.PINK, 3.0))[i // 2]
            c.put(lights.lantern(0.105, 0.17, tones, 7, BRASS, tassel=False, fat=fat), (x, -1.5, 0), scale=4.6)
        elif i == 1:
            c.put(star_lantern(0.5, ("#ff9a1e", "#ffd040", "#fffbe0"), stick=0.01), (x, -1.6, 0), yaw=CAMERA)
        else:
            c.put(carp_lantern(0.85, stick=0.01), (x, -1.1, 0), yaw=-10)
    return c


SKIN, TURN, SIZE = "#55b0d4", -60, 1.42  # the smith's skin, where he looks, how large he is


def _strong(c, side, *way):
    """A strong arm from the shoulder through these points, a rolled-up sleeve at its upper end and a mitten at the other."""
    way = curve([(side * 0.42, 0.82, -0.02), *way], 9)
    c.tube(way, [0.17, 0.19, 0.19, 0.17, 0.16, 0.17, 0.17, 0.14, 0.12], ["#f0e2cc"] * 3 + [SKIN] * 6, 9, 0.35)
    return c.ball(way[-1], (0.17, 0.16, 0.17), LEATHER, 2, gloss=0.3)


def smith():
    """The old lamp smith: a white beard, a leather apron, tongs in one hand. The arm with the hammer isn't here."""
    c = lampling(SKIN, "#c8ecec", "#8a3a34", lights.FIRE, arms=())
    c.grid([[(r * 1.04 * math.sin(a), y, -r * 1.04 * math.cos(a)) for r, y in ((0.6, 0.1), (0.57, 0.24), (0.52, 0.4), (0.47, 0.56))] for a in np.linspace(-1.0, 1.0, 9)], LEATHER, 0.3)
    white = "#ffffff", "#dfe8f4"
    for i, x in enumerate((-0.27, 0.27, -0.18, 0.18, -0.08, 0.08, 0)):  # beard, moustache, brows
        c.tube(curve([(x * 0.9, 0.78, -0.42), (x * 1.15, 0.62, -0.6), (x * 0.9, 0.3 + abs(x) * 0.7, -0.66), (x * 0.5, 0.2 + abs(x), -0.6)], 7), [0.07, 0.12, 0.13, 0.12, 0.09, 0.05, 0.015], white[i % 2], 7, 0.2)
    for s in (-1, 1):
        c.tube(curve([(s * 0.02, 0.83, -0.52), (s * 0.15, 0.8, -0.56), (s * 0.28, 0.83, -0.5), (s * 0.36, 0.93, -0.42)], 7), [0.06, 0.085, 0.085, 0.07, 0.05, 0.03, 0.01], white[0], 7, 0.2)
        c.ball((s * 0.2, 1.15, -0.39), (0.13, 0.05, 0.06), white[0], 2, roll=-s * 16, pitch=20)
    _strong(c, -1, (-0.72, 0.66, -0.3), (-0.5, 0.6, -0.72))
    for s in (-1, 1):  # the tongs
        c.tube([(-0.5 + s * 0.05, 0.6, -0.6), (-0.42 - s * 0.03, 0.62, -0.95), (-0.26 + s * 0.09, 0.64, -1.15), (-0.2 + s * 0.02, 0.64, -1.3)], 0.035, IRON, 5, 0.6)
    return Clay().put(c, scale=SIZE)


def hammer():
    """The smith's other arm with his hammer; the origin is the shoulder, the hammer ahead."""
    c = _strong(Clay(), 1, (0.68, 0.72, -0.32), (0.56, 0.74, -0.7))
    c.tube([(0.58, 0.74, -0.52), (0.44, 0.74, -1.42)], [0.06, 0.075], WOOD, 7, 0.3)
    head = Clay().lathe([(0, -0.36), (0.18, -0.36), (0.23, -0.29), (0.23, -0.14), (0.16, -0.09), (0.16, 0.1), (0.23, 0.15), (0.23, 0.3), (0.18, 0.37), (0, 0.37)], [STEEL] * 4 + [GOLD] + [STEEL] * 4, 14, gloss=0.8)
    return Clay().put(c.put(head, (0.43, 0.74, -1.42)), (-0.42 * SIZE, -0.82 * SIZE, 0.02 * SIZE), scale=SIZE)


def sparks():
    """What flies from the anvil at a blow."""
    c, rnd = Clay(), random.Random(4)
    for i in range(11):
        a, up, q = (i - 5) * 0.42, rnd.uniform(0.2, 1.2), rnd.uniform(0.7, 1.15)  # away from the smith
        d = np.array((math.cos(a) * math.cos(up), math.sin(up), math.sin(a) * math.cos(up)))
        c.tube([d * q * 0.6, d * q * 0.85, d * q], [0.01, 0.06, 0.02], ("#ffc040", "#fff2a0")[i % 2], 5, GLOW)
    return c


def _from(at, yaw, p):
    """A place in the frame of who stands at `at` -> the level's x, y (world height), z."""
    return np.array(at) + (0, SEA, 0) + rot(yaw) @ p


def fold():
    """One fold of the bellows."""
    return Clay().lathe([(0.46, -0.05), (0.6, 0.09), (0.65, 0.18), (0.6, 0.27), (0.46, 0.41)], ["#a8584a", "#ffd2bc", "#ffe4d6", "#e0a090"], 20, gloss=0.35)


def helper():
    """The upper board of the bellows (the origin) and the smith's helper, who treads on it."""
    c = Clay().lathe([(0.5, 0), (0.65, 0.03), (0.67, 0.1), (0.6, 0.14), (0, 0.14)], [WOOD, mix(WOOD, "#ffffff", 0.2), WOOD, mix(WOOD, "#ffffff", 0.1)], 20, gloss=0.3)
    for a in np.arange(9) * TAU / 9:
        c.ball((0.58 * math.cos(a), 0.14, 0.58 * math.sin(a)), 0.05, GOLD, 1, gloss=0.8)
    return c.put(lampling("#9a80e8", "#ece0ff", "#2f62c0", lights.GOLD, arms=(0.75, 0.35), hat="cap"), (0, 0.12, 0), scale=0.9)


def forge():
    """All of the forge that stands still."""
    c = Clay().put(furnace(), FURNACE, yaw=-40)
    c.put(anvil(), ANVIL, yaw=-58, scale=1.15).put(coals(), (-22.6, 0, 4.95)).put(rack(), RACK)
    c.put(fold(), BELLOWS).tube(curve([(-25.7, 0.25, 6.65), (-25.45, 0.3, 6.45), (-25.0, 0.4, 6.4)], 5), [0.2, 0.17, 0.15, 0.15, 0.2], BRASS, 10, 0.7)
    return _lit(c, strong=1.1)


# ---- the smokers and who lives at their feet
def _chimney(c, path, r, pots, crack, seed):
    """A crooked chimney of black crust along path, r: its radius at each point. It has grown in rings like pots on each other; fire shines out of its throat, its joints and its crack."""
    n, rows = 20, pots * 5 + 1
    way, a, rnd = curve([(*p, q) for p, q in zip(path, r)], rows), np.linspace(0, TAU, n, endpoint=False), random.Random(seed)
    o = [rnd.uniform(0, TAU) for _ in range(3)]
    wide = lambda b, k: 0.86 + 0.24 * abs(math.sin(math.pi * k / 5)) ** 0.55 + 0.07 * math.sin(3 * b + o[0] + 0.5 * k) + 0.05 * math.sin(5 * b + o[1] - 0.35 * k)

    def at(b, k, off=0.0):
        """The place at this angle and this height (in rows), off metres outside the crust."""
        x, y, z, q = (np.interp(k, np.arange(rows), w) for w in way.T)
        return x + (q * wide(b, k) + off) * math.cos(b), y, z + (q * wide(b, k) + off) * math.sin(b)
    tone = [mix("#7b7498", "#b8806c", min(1, (k / rows) ** 2 + 0.2 * (k % 5 == 4))) for k in range(rows - 1)]
    c.grid([[at(b, k) for k in range(rows)] for b in a], np.array([[mix(q, "#3a3456", 0.4 if k % 5 == 0 else 0.1 + 0.1 * math.sin(2 * b + k)) for k, q in enumerate(tone)] for b in a]), 0.2, wrap_u=True)
    fires = [(np.linspace(-1, 1, 13) * rnd.uniform(0.7, 1.1) + rnd.uniform(-1.1, -0.5), np.full(13, 5.0 * j), (0, 1)) for j in range(1, pots)]
    if crack is not None:
        fires.append((crack + 0.22 * np.sin(np.linspace(0, 5, 13)), np.linspace(0, 10, 13), (1, 0)))
    for turn, high, way_out in fires:
        for wider, off, colour in (0.55, 0.03, HOT[0]), (0.36, 0.05, HOT[1]), (0.16, 0.065, HOT[3]):
            half = wider * np.sin(np.linspace(0.12, math.pi - 0.12, 13)) ** 0.6
            c.grid([[at(t + s * w * way_out[0] * 0.32, k + s * w * way_out[1], off) for t, k, w in zip(turn, high, half)] for s in (-1, 1)], colour, GLOW)
    x, y, z, q = way[-1]
    lip = Clay().lathe([(0.98, -0.04), (1.14, 0.05), (1.1, 0.2), (0.88, 0.24), (0.76, 0.1)], ["#c08a74", "#e0b094", "#ffdcb8", "#e0683a"], n, gloss=0.25)
    lip.lathe([(0.78, 0.14), (0.68, -0.1), (0.42, -0.3), (0, -0.36)], [HOT[0], HOT[1], HOT[3]], n, gloss=GLOW)
    return c.put(lip, (x, y, z), scale=(q * 0.92, q, q * 0.92))


def smokers(group):
    """One group of black smokers."""
    c = Clay()
    for chimney in SMOKERS[group]:
        _chimney(c, *chimney)
    return c


def vents():
    """The smokers in front, on a bed of pillow lava with cracks that run to the river."""
    c = smokers("front")
    for i, (x, z, r, h) in enumerate(((-24.5, 10.7, 0.7, 0.45), (-23.0, 10.25, 0.62, 0.35), (-21.2, 10.4, 0.6, 0.4), (-20.3, 11.6, 0.7, 0.5), (-24.95, 10.2, 0.45, 0.3), (-21.6, 11.6, 0.8, 0.7), (-24.4, 12.1, 0.9, 0.8))):
        c.ball((x, 0.05, z), (r, h, r * 0.85), STONE[i % 3], 3, 0.1, i, gloss=0.25)
    for way in ([(-23.5, 10.2), (-24.2, 9.6), (-25.3, 9.6), (-26.2, 9.2)], [(-22.3, 10.0), (-21.9, 9.35), (-21.1, 9.0)], [(-21.6, 13.4), (-22.7, 14.2), (-23.8, 13.9), (-25.0, 14.8)]):
        c.put(river(way, HOT, lambda x, z: np.minimum(np.interp(x, (-26.2, -25.7), (0, 0.2)), np.interp(z, (9.0, 9.5), (0, 0.2))), 3))  # they run dry at their ends
    return _lit(c)


def puff(*balls):
    """A puff of dark smoke: soft balls (x, y, z, radius), the fire below shines on their undersides."""
    c, t = Clay(), np.array((0, 0.42, 0.7, 0.95, 1.2, 1.5, 1.8, 2.1, 2.4, 2.75, math.pi))
    tones = np.array([np.interp((t[1:] + t[:-1]) / 2, (0.2, 0.55, 0.85, 1.2, 2, 3), k) for k in np.array([rgb(k) for k in ("#f08a34", "#a04e2e", "#68404a", "#543c50", "#5c465a", "#705a72")]).T]).T
    for *at, r in balls:
        c.put(Clay().lathe([(r * math.sin(q), -r * math.cos(q)) for q in t], list(tones), 16, gloss=GLOW), at, pitch=42)
    return c


def _plume():
    """The red plume of a tube worm: soft ribs with light edges."""
    turn = np.linspace(0, TAU, 28, endpoint=False)
    rib, pts = np.cos(7 * turn), []
    for a, e in zip(turn, rib):
        wide = lambda q, y: 0.24 * q * (1 + (0.1 + 0.16 * y) * e)
        pts.append([(wide(q, y) * math.cos(a), 0.85 * y * (1 + 0.05 * e), wide(q, y) * math.sin(a)) for q, y in ((0.4, 0), (0.85, 0.16), (1.0, 0.4), (0.92, 0.66), (0.55, 0.9), (0.12, 1.0))])
    tones = [[mix("#ff4450", "#ffb8a0", 0.16 * j) if up else mix("#c01c38", "#ffb8a0", 0.03 * j) for j in range(5)] for up in rib + np.roll(rib, -1) >= 0]
    return Clay().grid(pts, np.array(tones), 0.4, wrap_u=True)


def worms():
    """Giant tube worms that stand together: white tubes with red plumes."""
    c, rnd, plume = Clay(), random.Random(3), _plume()
    for i in range(7):
        a, q = i * 2.4 + 0.4, math.sqrt((i + 0.3) / 7)
        x, z, h = 0.8 * q * math.cos(a), 0.8 * q * math.sin(a), rnd.uniform(0.75, 1.0) * (1.6 - 0.8 * q)
        way = curve([(x * 0.8, -0.05, z * 0.8), (x * 1.05 + 0.06, h * 0.5, z * 1.05), (x * 1.45, h, z * 1.45)], 6)
        c.tube(way, [0.13, 0.14, 0.14, 0.15, 0.17, 0.19], ["#e8d8d0", WHITE] * 3, 8, 0.4)
        c.put(plume, way[-1], yaw=rnd.uniform(0, 60), roll=-math.degrees(x * 0.35), pitch=math.degrees(z * 0.35))
    return c


def crab():
    """A white, furry yeti crab with a friendly face that carries a lamp on its back."""
    c = Clay().ball((0, 0.42, 0.06), (0.5, 0.34, 0.42), WHITE, 3, gloss=0.3).put(eyes(0.16, 0.38), (0, 0.6, -0.24), pitch=-20)
    c.tube([(0.13 * q, 0.47 - 0.05 * (1 - q * q), -0.36 - 0.02 * (1 - q * q)) for q in np.linspace(-1, 1, 7)], 0.025, "#7a2a38", 5)
    for s in (-1, 1):
        c.ball((s * 0.29, 0.5, -0.29), (0.07, 0.045, 0.03), "#ff8a8a", 1)
        for a in (0.45, 0.0, -0.45):
            c.tube([(s * 0.35, 0.32, a * 0.5), (s * 0.62, 0.38, a * 0.8), (s * 0.74, 0.0, a * 1.05)], [0.1, 0.1, 0.05], [WHITE, "#ffcdb0"], 6, 0.3)
        arm = curve([(s * 0.36, 0.42, -0.2), (s * 0.7, 0.52, -0.38), (s * 0.68, 0.7, -0.6)], 5)
        for i, p in enumerate(arm):  # soft fur
            c.ball(p, 0.13 + 0.025 * i, ("#ffffff", "#f2e8e0")[i % 2], 2, 0.16, i, gloss=0.1)
        c.put(claw(0.36, "#ffe6d4", s), arm[-1] + (0, -0.08, -0.05), yaw=180 + s * 10, pitch=20)
    for x, y, z, r in (-0.17, 0.7, -0.06, 0.12), (0.17, 0.7, -0.06, 0.12), (0, 0.74, -0.12, 0.14):
        c.ball((x, y, z), r, "#ffffff", 2, 0.16, gloss=0.1)
    return c.put(lights.lantern(0.1, 0.17, lights.GOLD, 6, tassel=False), (0, 0.7, 0.2), scale=3.2)


# ---- what moves
BEAT = np.interp(np.arange(50) / 50, (0, 0.18, 0.62, 0.76, 0.85, 0.89, 0.93, 1), (0, 0, 1, 1, 0, 0.15, 0, 0))  # the hammer: 0 on the anvil, 1 raised
BLOW = np.interp(np.arange(50) / 50, (0, 0.83, 0.86, 0.9, 0.96, 1), (-2.4, -2.4, 0, 0.3, -2.4, -2.4))  # the sparks: how high over the anvil; else under the sea floor
SHOULDER = _from(SMITH, TURN, (0.42 * SIZE, 0.82 * SIZE, -0.02 * SIZE))


def _smoke(path, n, far, high):
    """The smoke of a chimney: n large puffs and n small ones that part on their way. Each comes out of the throat, rises and drifts away with the current
    and, out of sight, goes back under the sea floor and up inside the chimney."""
    x, y, z = path[-1]
    for name, part, late in ("vent puff a", 0.6, 0), ("vent puff b", -0.6, 0.45):
        seen = motion.smooth([(x, y - 0.6, z), (x, y, z), *((x - (far + part) * q ** 1.6, y + (high - part) * q, z) for q in (0.2, 0.4, 0.6, 0.8, 1))], 0.2)
        seen += motion.smooth([seen[-1], (-46, 10, z)], 0.8)[1:]  # as far as Chef Cam sees
        way = [*seen, (-51, 2.0, z), (-51, -2.6, z), (path[0][0], -2.6, path[0][2]), *path[:-1]]
        roll = np.interp(range(len(way)), (3, 11, len(seen), len(seen) + 1), (90, 0, 0, 90))  # upright in the narrow chimney, wide outside
        keys = [[a, b + SEA, c, 0, CAMERA + 12 * math.sin(k / 6), roll[k]] for k, (a, b, c) in enumerate(way)]
        yield from ((name, len(way) / 2, (k + late) / n, keys) for k in range(n))


MODELS = {
    "forge": forge, "forge smith": lambda: _lit(smith(), SMITH, TURN, 0.95), "forge hammer": lambda: _lit(hammer(), SMITH, TURN, 0.9),
    "forge ware a": lambda: _lit(ware(0), (RACK[0], 1.8, RACK[2]), 0, 0.6), "forge ware b": lambda: _lit(ware(1), (RACK[0], 1.8, RACK[2]), 0, 0.6),
    "bellows fold": lambda: _lit(fold(), BELLOWS), "bellows helper": lambda: _lit(helper(), (BELLOWS[0], 1.0, BELLOWS[2]), CAMERA, 0.7),
    "vents": vents, "smokers back": lambda: _lit(smokers("back")), "tube worms": lambda: _lit(worms(), (WORMS[0], 0, WORMS[1]), 0, 0.8), "yeti crab": lambda: _lit(crab(), (CRABS[0][0], 0, CRABS[0][1]), CAMERA, 0.6)}
SCENERY = {
    "forge star": lambda: lights.star(0.42, 0.12, ("#ff7a1f", "#ffc23c", "#fff6c0")), "forge sparks": sparks, "forge fire": lambda: Clay().put(lights.fire(0.42, 0.95, 4, 2, lights.GOLD), yaw=CAMERA),
    "vent puff a": lambda: puff((0, 0, 0, 0.56), (0.55, 0.12, 0.04, 0.38), (-0.5, -0.1, 0.02, 0.42), (0.14, 0.52, 0.06, 0.36), (-0.3, 0.42, 0.04, 0.26)), "vent puff b": lambda: puff((0.3, 0, 0, 0.4), (-0.3, 0.2, 0.04, 0.5), (-0.75, -0.05, 0.02, 0.26), (0.62, 0.3, 0.05, 0.24)),
    **trench.few(MODELS, 256)}
BEYOND = [  # more of them beyond the river, for a camera that sees farther than the game's: x, z, yaw, size. The smokers are made at their place behind the kitchen: x and z only shift them
    ("tube worms", -31.8, 1.6, 0, 1), ("tube worms", -37.2, -2.2, 0, 0.85), ("tube worms", -34.6, 12, 80, 1.1), ("tube worms", -33.6, -9.2, 20, 1), ("tube worms", -26.4, -14.2, 60, 1.05), ("tube worms", -17.4, -15, 0, 1),
    ("tube worms", -39.2, 11.7, 0, 1.2), ("tube worms", -3.2, -20.3, 30, 0.9), ("smokers back", -12.6, -20.6, 0, 0.62), ("yeti crab", -29.5, -7.0, -46, 1), ("yeti crab", -33.9, -0.1, -20, 1)]
ON_WATER = [*BEYOND, ("forge", 0, 0, 0, 1), ("forge smith", SMITH[0], SMITH[2], TURN, 1, SMITH[1]), ("forge star", ANVIL[0], ANVIL[2], 0, 1, 0.98), ("vents", 0, 0, 0, 1), ("smokers back", 0, 0, 0, 1)]
SWAY = [
    ("forge hammer", 5.5, 0, [[*SHOULDER, 10 + 62 * q * q * (3 - 2 * q), TURN, 0] for q in BEAT]), ("forge sparks", 5.5, 0, [[ANVIL[0], SEA + 1.1 + q, ANVIL[2], 0, 0, 0] for q in BLOW]),
    ("forge fire", 3.4, 0, motion.swing((FURNACE[0], SEA + 2.75, FURNACE[2]), move=(0, 0.05, 0), turn=(4, 0, 6), late=0.25)), ("forge fire", 2.9, 0.5, motion.swing(_from(FURNACE, -40, (0, 0.6, -1.35)), move=(0, 0.05, 0), turn=(4, 0, 6), late=0.25)),
    *[("bellows fold", 3, 0, motion.swing((BELLOWS[0], SEA + 0.36 * k, BELLOWS[2]), move=(0, 0.08 * k, 0))) for k in (1, 2)],
    ("bellows helper", 3, 0, motion.swing((BELLOWS[0], SEA + 1.06, BELLOWS[2]), move=(0, 0.22, 0), rest=(0, CAMERA, 0))),
    ("forge ware a", 6, 0, motion.swing((RACK[0], SEA + 1.8, RACK[2]), turn=(4, 0, 0))), ("forge ware b", 7, 0.4, motion.swing((RACK[0], SEA + 1.8, RACK[2]), turn=(4, 0, 0))),
    *_smoke(SMOKERS["front"][0][0], 6, 3.6, 4.4), *_smoke(SMOKERS["front"][1][0], 5, 2.6, 3.2),
    ("tube worms", 6, 0, motion.swing((WORMS[0], SEA, WORMS[1]), turn=(4, 0, 5), late=0.25)),
    *[("yeti crab", 8, 0.4 * k, motion.swing((x, SEA, z), move=(0.2, 0, 0.1), turn=(0, 5, 2), rest=(0, yaw, 0), late=0.2)) for k, (x, z, yaw) in enumerate(CRABS)],
]
