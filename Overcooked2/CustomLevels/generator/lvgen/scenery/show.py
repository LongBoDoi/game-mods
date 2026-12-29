"""The stage of Lantern Festival: a huge lotus lantern that opens and closes in its pool, lantern children who dance round it, a band and a paper lion, all on lily pads.
Heights are the world's: the stage lies at -0.3, the pads and all who stand on them at FLOOR."""
import math

import numpy as np

from lvgen import motion
from lvgen.scenery import lampfolk, lights, trench
from lvgen.clay import GLOW, TAU, Clay, curve, mix, rgb, rot
from lvgen.dishes.looks_turtleback import eyes

MID, FLOOR = 4.65, 0.06  # z of the lotus, whose x is 0; the height of the pads
ROUND = 3.02, 2.27  # half the width and the depth of the ring dance
GOLD, WOOD, RED, CREAM, CORAL = "#ffc23a", "#c98a4a", "#e8402c", "#fff0d2", "#ff6a52"
FIRES, LANTERN = [(-5.85, 7.8), (-3.95, 7.8)], (-6.0, 2.75)  # x and z of the bowls of fire in the west, and of a paper lantern: beside the barbecues a flame could be taken for a kitchen on fire
BUDS = [(3.95, 7.65, 0), (6.0, 6.55, 1), (6.1, 2.85, 2)]  # and of the shining buds in the east
LAMPS = [
    (0, 1.1, MID, 5.4, "#ff9cc4", 1.0), (0, 0.4, MID - 0.9, 3.0, "#ffc070", 0.6), *((x, 1.0, z, 2.7, "#ffa844", 0.8) for x, z in (*FIRES, LANTERN)),
    *((x, 0.9, z, 2.5, ("#5fe0ff", "#c79bff", "#ff9ccb")[k], 0.75) for x, z, k in BUDS)]


def _lit(c, at=(0, 0, 0), yaw=0, dark=0.75, lamps=()):
    """The model in the light of the stage and of more lamps."""
    return trench.night(c, [*LAMPS, *lamps], at, yaw, dark)


# ---- the lotus
RAMP = "#fffbe6", "#fff0c8", "#ffd9cf", "#ffb3d0", "#ff86ba", "#ff549e", "#e8308a"  # the light inside, from the heart of the flower to the tips of its petals
RINGS = [  # petals; radius of their feet and of the bud, its height, half the width of a petal; how much darker; how far they lean out when closed and when open
    (8, 0.4, 0.7, 1.74, 0.5, 0.22, 14, 78), (8, 0.31, 0.57, 1.5, 0.42, 0.1, 9, 65), (6, 0.22, 0.43, 1.16, 0.36, -0.02, 6, 52)]
HINGE = 0.4


def _ease(t):
    """From 0 to 1, slow at both ends."""
    t = min(1, max(0, t))
    return t * t * (3 - 2 * t)


BLOOM = [_ease(0.62 + 0.85 * math.sin(TAU * k / 24)) for k in range(24)]  # how far the lotus is open during a round


def _lean(ring, a):
    """How far a petal in this direction (0 = north) leans out in the open lotus, which turns to the players a little; the outer ring keeps clear of the dancers, who are near in the north and south."""
    north = math.cos(a)
    return RINGS[ring][-1] - (8 * north if ring else (12 + 7 * north) * north ** 2)


def _tone(k):
    """The colour of the light inside the lotus: k = 0 at its heart, 1 at the tips."""
    k = round(min(1, max(0, k)) * 40) / 40 * (len(RAMP) - 1)
    return mix(RAMP[int(k)], RAMP[min(len(RAMP) - 1, int(k) + 1)], k % 1)


def petal(ring):
    """A petal of this ring, hinged in the origin, its outside to +z, cut out of the closed bud: two skins of lantern paper. Only the outer ring is deep pink outside, with light rims."""
    (_, foot, belly, high, wide, late, *_), rows = RINGS[ring], 17
    bud = curve([(foot, 0), (foot * 0.4 + belly * 0.6, 0.12 * high), (belly, 0.32 * high), (belly * 0.93, 0.52 * high), (belly * 0.62, 0.71 * high), (belly * 0.26, 0.87 * high), (0.03, high)], rows)
    half = curve([0.42, 0.72, 0.95, 1.0, 0.84, 0.48, 0.0], rows)[:, 0] * wide
    u = np.array([-1, -0.88, -0.66, -0.44, -0.22, 0, 0.22, 0.44, 0.66, 0.88, 1])

    def skin(out):
        """The points of one side; one edge lies over the neighbour, the other one under it."""
        turn = u[:, None] * half / np.maximum(bud[:, 0], 0.12)
        far = bud[:, 0] + 0.055 * u[:, None] + out * (1 - u[:, None] ** 4)
        return np.stack([far * np.sin(turn), np.broadcast_to(bud[:, 1], far.shape), far * np.cos(turn) - foot], 2)
    t, mid = (np.arange(rows - 1) + 0.5) / (rows - 1), (u[1:] + u[:-1]) / 2
    vein = 0.013 * (-1) ** np.arange(len(mid))
    c = Clay().grid(skin(-0.02), [[_tone(late + 0.86 * q ** 1.2 + 0.22 * abs(x) ** 2.5 + v) for q in t] for x, v in zip(mid, vein)], GLOW)
    back = skin(0.02)[::-1]
    if ring:
        return c.grid(back, [[_tone(0.95 - 0.4 * q) for q in t]] * len(mid), GLOW)
    c.grid(back[1:-1], [[mix("#ff8478", "#a8185c", round(20 * (0.95 * q ** 0.8 + 0.4 * abs(x) ** 2.5 + 3 * v)) / 20) for q in t] for x, v in zip(mid[1:-1], vein[1:-1])], GLOW)
    for edge in (back[:2], back[-2:]):
        c.grid(edge, "#ff9ccb", GLOW)
    return c


def heart():
    """The golden heart of the lotus: a pod full of seeds in a wreath of stamens."""
    c = Clay().lathe([(0.44, 0.04), (0.3, 0), (0.1, 0)], ["#ffc860", "#ffa020"], 16, gloss=GLOW)
    c.lathe([(0.1, 0), (0.2, 0.14), (0.29, 0.3), (0.27, 0.36), (0.14, 0.39), (0, 0.4)], ["#ff8a1e", "#ffa020", "#ffb52a", "#ffe07a", "#fffbe0"], 16, gloss=GLOW)
    for i in range(24):
        a, tilt = 2.4 * i, math.radians(24 + 24 * (i % 5) / 4)
        way = np.array([math.cos(a) * math.sin(tilt), math.cos(tilt), math.sin(a) * math.sin(tilt)]) * (0.62 - 0.05 * (i % 3))
        c.tube([way * 0.2, way], 0.018, "#ffa020", 5, GLOW).ball(way, 0.045, "#ffe07a", 1, gloss=GLOW)
    for i in range(6):
        c.ball((0.17 * math.cos(i * TAU / 6), 0.39, 0.17 * math.sin(i * TAU / 6)), 0.04, "#ff8a1e", 1, gloss=GLOW)
    return c


def fireflies():
    """Sparks that rise out of the open lotus."""
    c = Clay()
    for i in range(9):
        c.put(lights.lamps([(0.26 * math.cos(2.4 * i), 0.11 * i, 0.26 * math.sin(2.4 * i))], 0.045 + 0.012 * (i % 3)))
    return c


# ---- the pool and the lily pads
PADS = [(x * side, z, r, 90 - side * turn) for side in (-1, 1) for x, z, r, turn in ((4.9, 7.4, 1.32, 100), (5.72, 5.3, 0.8, 60), (5.0, 3.2, 1.32, 75))]  # x, z, radius and where the notch is


def _pad(c, at, r, notch, inner=0.0, squash=1.0, veins=14):
    """A lily pad with an upturned rim, a notch at this angle and light veins. inner: where it begins."""
    k = np.array([*np.linspace(inner / r, 1 - 0.27 / r, 6), 1 - 0.11 / r, 1])
    lift = [0] * 6 + [0.03, 0.12]
    a = np.linspace(1, 0, 49)
    turn = lambda q, w: math.radians(notch) + 0.16 * q ** 0.7 + (TAU - 0.32 * q ** 0.7) * w
    put = lambda q, w, y=0.0: (at[0] + r * q * math.cos(turn(q, w)), at[1] + y, at[2] + r * q * squash * math.sin(turn(q, w)))
    pts = np.array([[put(q, w, y + 0.02 * q ** 4 * math.sin(TAU * 5 * w)) for q, y in zip(k, lift)] for w in a])
    c.grid(pts, [[*(mix("#2c9a8c", "#1d7a86", q) for q in k[1:-1]), rgb("#8af5c8")]] * 48, 0.3)
    c.grid(pts[::-1, -2:] - (0, 0.02, 0), "#c85a94", 0.3)
    for i in range(2 * veins):  # each is forked near the rim
        p = np.array([put(q, (i // 2 + 0.5) / veins + (-1) ** i * 0.06 * max(0, q - 0.55), 0.012) for q in np.linspace(max(0.1, inner / r + 0.02), 0.86, 6)])
        side = np.cross(np.gradient(p, axis=0), (0, 1, 0))
        side *= 0.055 * np.linspace(1, 0.45, 6)[:, None] / np.linalg.norm(side, axis=1, keepdims=True)
        c.grid([p - side, p + side], "#48ac9c", 0.3, normals=np.tile((0.0, 1.0, 0.0), (2, 6, 1)))
    return c


def pads():
    """The lily pads: a wide one for the dance with the pool in its middle, and three on each side for the band and the lion."""
    c = _pad(Clay(), (0, FLOOR, MID), 3.62, 118, 1.75, 0.79, 17)
    for x, z, r, notch in PADS:
        _pad(c, (x, FLOOR, z), r, notch, veins=round(6 + 6 * r))
    return _lit(c, dark=0.45)


def pool():
    """The pool in which the lotus stands, with candles on its golden rim."""
    c, far = Clay().lathe([(0.55, 0), (0.3, 0.12), (0.34, 0.3)], "#6fc04e", 14), np.linspace(1.65, 0.5, 14)
    c.lathe([(r, 0) for r in far], [mix(mix("#1c4a90", "#6a5ac8", min(1, 2 * q)), "#ff9ab8", max(0, 2 * q - 1)) for q in np.linspace(0, 1, 13)], 40, gloss=GLOW)
    for r, a, long in (1.1, 0.4, 1.3), (1.32, 2.6, 1.7), (1.2, 4.6, 1.0), (1.46, 5.2, 1.1), (1.44, 1.2, 0.8):  # ripples
        w = np.linspace(a + long, a, 12)
        c.grid([[((r + s * 0.035 * math.sin(math.pi * q)) * math.cos(b), 0.012, (r + s * 0.035 * math.sin(math.pi * q)) * math.sin(b)) for s in (-1, 1)] for q, b in zip(np.linspace(0, 1, 12), w)], "#8fc4ff", GLOW)
    c.lathe([(1.8, -0.02), (1.82, 0.08), (1.77, 0.15), (1.67, 0.14), (1.63, -0.01)], ["#d8963a", GOLD, "#ffe08a", GOLD], 40, gloss=0.7)
    rim = [(1.72 * math.sin(a), 0.13, 1.72 * math.cos(a)) for a in (np.arange(8) + 0.5) * TAU / 8]
    for i, p in enumerate(rim):
        c.put(lights.candle(0.11, 0.028, CREAM, 2, i, size=1.25), p, scale=2.6)
    return _lit(c, (0, FLOOR + 0.02, MID), lamps=[(x * 0.95, 0.85, MID + z - 0.15, 1.2, "#ffc070", 0.9) for x, _, z in rim])


# ---- the ring dance
BEAT = 2.5  # seconds of one stroke of the drum: all move to it
KIDS = [  # skin, belly, coat, lamp, lantern, its colours, hat
    ("#f08a4b", CREAM, "#c8283c", lights.GOLD, "star", ("#ff4a26", "#ff9a2e", "#fff0a0"), None),
    ("#4aa8e8", "#e4f6ff", "#f0b02e", lights.SEA, "carp", ("#ff5a2e", "#ffb02e", "#fff0a0"), "cap"),
    ("#6fc04e", CREAM, "#8a4dc8", lights.LEAF, "round", lights.PINK, None),
    ("#f07aa8", "#ffe8f0", "#3a6fd0", lights.PINK, "star", ("#1fb6d8", "#5ff0ff", "#e6ffff"), "cone"),
    ("#f0b02e", CREAM, "#2f9a66", lights.GOLD, "carp", ("#ff4f9a", "#ffb0d8", "#fff0f7"), "cap"),
    ("#8a6ae8", "#e4f6ff", "#f08a4b", lights.VIOLET, "round", lights.GOLD, None),
    ("#3ac0b0", "#e4f6ff", "#c8283c", lights.SEA, "star", ("#ffb020", "#ffd84f", "#fff7c2"), "cone"),
    ("#f08a4b", CREAM, "#3a6fd0", lights.GOLD, "carp", ("#1fb6d8", "#8ff4ff", "#ffffff"), "cap"),
    ("#f07aa8", "#ffe8f0", "#f0b02e", lights.PINK, "round", lights.EMBER, None),
]
KID = 0.69  # their size
LANTERNS = {  # what makes it, and where its middle is in a child's raised hand
    "star": (lambda colours: lampfolk.star_lantern(0.55, colours, 0.5), (0.61, 2.11, -0.22)), "carp": (lambda colours: lampfolk.carp_lantern(0.85, colours, 0.72), (0.61, 2.11, -0.39)),
    "round": (lambda colours: lampfolk.round_lantern(3.4, colours, 1.45), (1.03, 2.21, -0.39))}


def _lantern_at(i):
    """Where the lantern of a child shines, as seen from its feet."""
    return tuple(KID * q for q in LANTERNS[KIDS[i][4]][1])


def child(i):
    """One of the children who dance, lit by the lantern it holds up."""
    skin, belly, robe, lamp, kind, colours, hat = KIDS[i]
    c = lampfolk.lampling(skin, belly, robe, lamp, arms=(-0.3, 1.0), holds=(None, LANTERNS[kind][0](colours)), hat=hat)
    x, y, z = np.add(_lantern_at(i), (0, FLOOR, MID - ROUND[1]))
    return _lit(Clay().put(c, scale=KID), (0, FLOOR, MID - ROUND[1]), lamps=[(x, y, z - 0.3, 2.0, colours[1], 0.6), (-0.4, 1.6, z - 1.2, 2.6, "#ffe4c8", 0.5)])


def _dance():
    """The way of a child round the lotus, rocking from foot to foot; it looks at the lotus or at the players."""
    turns = [(TAU * i / 108, TAU * 18 * i / 108) for i in range(108)]  # 18 steps
    return [[ROUND[0] * math.sin(a), FLOOR + 0.05 * abs(math.sin(b)), MID - ROUND[1] * math.cos(a), 0, 55 * math.sin(a), 6 * math.sin(b)] for a, b in turns]


# ---- the band
BAND = {  # who: x, z, yaw, size, looks
    "drummer": (-4.9, 8.0, 0, 0.9, dict(skin="#f08a4b", belly=CREAM, robe="#3a6fd0", hat="cap")),
    "cymbals": (-5.75, 5.4, -28, 0.86, dict(skin="#3ac0b0", belly="#e4f6ff", robe="#c8283c", hat="cap")),
    "small drums": (-5.15, 3.85, -14, 0.88, dict(skin="#6fc04e", belly=CREAM, robe="#f08a4b", lamp=lights.LEAF, hat="cone")),
    "harpist": (5.72, 7.55, 32, 0.9, dict(skin="#4aa8e8", belly="#e4f6ff", robe="#8a4dc8", lamp=lights.SEA)),
    "lute": (5.75, 5.45, 26, 0.86, dict(skin="#f07aa8", belly="#ffe8f0", robe="#2f9a66", lamp=lights.PINK, hat="cap")),
}
SHOULDER = lambda side: (side * 0.4, 0.74, -0.08)


def _limb(skin, hand, thing=None):
    """An arm, its shoulder in the origin, and what it holds."""
    hand = np.array(hand, float)
    c = Clay().tube([(0, 0, 0), hand / 2 - (0, 0.08, 0), hand], [0.1, 0.095, 0.075], skin, 7, 0.4).ball(hand, (0.1, 0.09, 0.1), skin, 1, gloss=0.4)
    return c.put(thing, hand) if thing else c


def _drum(r, h, colour=RED, flower=CORAL):
    """A barrel drum with golden nails round its skin and a flower painted on it."""
    c = Clay().lathe([(r * 0.84, 0), (r * 1.02, h * 0.3), (r * 1.05, h * 0.6), (r * 0.94, h * 0.94)], colour, 20, gloss=0.6)
    c.lathe([(r * 0.95, h * 0.84), (r * 1.0, h * 0.92), (r * 0.95, h), (r * 0.88, h * 1.01)], [GOLD, "#ffe08a", GOLD], 20, gloss=0.7)
    c.lathe([(r * q, h * (1.02 - 0.02 * q)) for q in (0.88, 0.76, 0.4, 0)], ["#e0a45a", "#ffd9a0", "#ffd9a0"], 20, gloss=0.3)
    petal = [(q * r, 0.17 * r * math.sin(math.pi * ((q - 0.12) / 0.48) ** 1.3) ** 0.8) for q in np.linspace(0.12, 0.6, 7)]
    for i in range(12):
        a = i * TAU / 12
        c.ball((r * 1.03 * math.cos(a), h * 0.74, r * 1.03 * math.sin(a)), r * 0.07, GOLD, 1, gloss=0.8)
        if i < 8:
            c.put(Clay().grid([[(-w, 0, q) for q, w in petal], [(w, 0, q) for q, w in petal]], flower, 0.3, normals=np.tile((0.0, 1.0, 0.0), (2, 7, 1))), (0, h * 1.025, 0), yaw=45 * i)
    return c.ball((0, h * 1.02, 0), (r * 0.12, 0.03, r * 0.12), GOLD, 1)


def _stick(length):
    """A drumstick that points to -z, with a round end."""
    return Clay().tube([(0, 0, 0.1), (0, 0, -length)], 0.035, WOOD, 6).ball((0, 0, -length), 0.08, CREAM, 1)


def _cymbal():
    """A golden cymbal, its hollow side to +y."""
    return Clay().lathe([(0, -0.12), (0.126, -0.1), (0.176, -0.03), (0.42, 0.03)], [RED, RED, GOLD], 18, gloss=0.8).lathe([(0.42, 0.03), (0.168, 0.0), (0, -0.06)], "#d8963a", 18, gloss=0.6)


def _harp():
    """A harp of pearl whose strings are threads of light; it stands upright and faces -z."""
    c, pearl = Clay(), "#fff0ff"
    neck = curve([(-0.5, 1.42), (-0.3, 1.54), (0.05, 1.28), (0.34, 1.14), (0.62, 1.04)], 13)
    c.tube([(-0.5, 0.05, 0), (-0.55, 0.7, 0), (-0.5, 1.42, 0)], [0.09, 0.065, 0.08], pearl, 8, 0.7)
    c.tube([(*p, 0) for p in neck], np.linspace(0.08, 0.11, 13), pearl, 8, 0.7)
    c.tube([(-0.5, 0.06, 0), (-0.1, 0.36, 0), (0.3, 0.7, 0), (0.62, 1.04, 0)], [0.18, 0.16, 0.14, 0.11], "#ff9ccb", 10, 0.5)
    for i in range(7):
        x = -0.36 + 0.125 * i
        c.tube([(x, 0.14 + (x + 0.42) * 0.86, -0.02), (x, float(np.interp(x, neck[:, 0], neck[:, 1])), -0.02)], 0.024, mix("#5ff0ff", "#c79bff", i / 6), 5, GLOW)
    return c.ball((-0.5, 1.58, 0), 0.13, "#e6ffff", 2, gloss=GLOW)


def _lute():
    """A moon lute, its round face to -z, its neck to +x, with strings of light."""
    c = Clay().put(Clay().lathe([(0.26, -0.06), (0.35, 0), (0.35, 0.07), (0.32, 0.1)], "#a85a2c", 20, gloss=0.5).lathe([(0.32, 0.1), (0.11, 0.11), (0, 0.11)], ["#ffdf9c", "#a85a2c"], 20, gloss=0.4), pitch=-90)
    c.tube([(0.3, 0, -0.05), (1.0, 0, -0.05)], 0.055, "#a85a2c", 6, 0.4).ball((1.06, 0, -0.05), (0.13, 0.09, 0.06), GOLD, 1)
    for k in (-1, 1):
        c.ball((0.98, k * 0.12, -0.05), 0.05, RED, 1).ball((1.12, k * 0.12, -0.05), 0.05, RED, 1)
        c.tube([(-0.2, 0.045 * k, -0.125), (0.95, 0.03 * k, -0.12)], 0.014, "#fffbe0", 4, GLOW)
    return c


def _bowl(seed):
    """A golden bowl on three feet in which a fire burns."""
    c = Clay().lathe([(0.05, 0.16), (0.2, 0.2), (0.29, 0.36), (0.31, 0.42), (0.24, 0.4), (0, 0.36)], [GOLD, GOLD, "#ffe08a", "#ffe08a", "#c8283c"], 14, gloss=0.7)
    for k in range(3):
        a = k * TAU / 3 - math.pi / 2
        c.tube([(0.2 * math.cos(a), 0.26, 0.2 * math.sin(a)), (0.25 * math.cos(a), 0, 0.25 * math.sin(a))], [0.04, 0.05], GOLD, 5, 0.6)
    return c.put(lights.fire(0.07, 0.19, 4, seed), (0, 0.36, 0), scale=3)


def _buds(colours, seed):
    """Three buds of water lilies that shine."""
    c = Clay()
    for i, (x, z, h, r) in enumerate(((0, 0, 0.75, 0.17), (-0.24, -0.16, 0.45, 0.13), (0.22, -0.2, 0.3, 0.12))):
        c.tube([(x * 0.3, 0, z * 0.3), (x, h * 0.55, z), (x, h, z)], [0.04, 0.03, 0.035], "#2f9a66", 5)
        c.lathe([(r * q, h + r * y) for q, y in ((0.2, 0), (0.8, 0.5), (1, 1.1), (0.84, 1.8), (0.42, 2.4), (0, 2.9))], [colours[0], colours[0], colours[1], colours[1], colours[2]], 15, (x, 0, z), GLOW, wobble=lambda a, q, y: (q * (1 + 0.08 * math.cos(5 * a + seed)), y))
    return c


def _where(who, at):
    """Where a point of somebody in the band is in the world."""
    x, z, yaw, size, _ = BAND[who]
    return tuple(rot(yaw) @ np.array(at) * size + (x, FLOOR, z))


def _ahead(who):
    """Some light on the face of somebody in the band."""
    x, y, z = _where(who, (0, 1.6, -1.6))
    return x, y, z, 2.4, "#ffd9a8" if x < 0 else "#e8e4ff", 0.8


ARMS = {  # mesh: whose, which side, hand, what it holds, seconds, offset, turn, rest
    **{f"arm of the drummer {k}": ("drummer", s, (-s * 0.14, 0.1, -0.45), lambda s=s: Clay().put(_stick(0.68), yaw=-s * 6), BEAT, k / 2, (17, 0, 0), (17, 0, 0)) for k, s in enumerate((-1, 1))},
    **{f"arm with a small stick {k}": ("small drums", s, (0, 0.1, -0.42), lambda: _stick(0.36), BEAT / 2, k / 2, (13, 0, 0), (-2, 0, 0)) for k, s in enumerate((-1, 1))},
    **{f"arm with a cymbal {k}": ("cymbals", s, (-s * 0.02, -0.12, -0.46), lambda s=s: Clay().put(_cymbal(), roll=180 - s * 33, pitch=-37), BEAT * 2, k / 2, (0, 16, 0), (0, -s * 4, 0)) for k, s in enumerate((-1, 1))},
    "arm of the harpist": ("harpist", -1, (-0.24, 0.22, -0.57), None, BEAT * 2, 0.0, (9, 14, 0), (0, 0, 0)),
    "arm of the lute player": ("lute", -1, (0.24, -0.2, -0.84), None, BEAT / 2, 0.0, (8, 4, 0), (0, 0, 0)),
}


def arm(name):
    """An arm of somebody in the band that moves."""
    who, side, hand, thing, *_ = ARMS[name]
    *_, yaw, size, looks = BAND[who]
    return _lit(Clay().put(_limb(looks["skin"], hand, thing and thing()), scale=size), _where(who, SHOULDER(side)), yaw, lamps=[_ahead(who)])


def band():
    """The players and their instruments, the bowls of fire and the buds that light them; the arms they move are not here."""
    c = Clay()
    for who, (x, z, yaw, size, looks) in BAND.items():
        c.put(lampfolk.lampling(**looks, arms=()), (x, FLOOR, z), yaw=yaw, scale=size)

    def hold(who, thing, at, **turn):
        """Puts something before somebody, as seen by them."""
        c.put(Clay().put(thing, at, **turn), _where(who, (0, 0, 0)), yaw=BAND[who][2], scale=BAND[who][3])
    hold("drummer", _drum(0.7, 0.66), (0, 0.06, -1.32), pitch=-14)
    for s, *colours in (-1, "#1fb6d8", "#3a6fd0"), (1, "#f0b02e", RED):
        hold("small drums", _drum(0.36, 0.5, *colours), (s * 0.4, 0.02, -0.92), pitch=-12)
    hold("harpist", _limb(BAND["harpist"][4]["skin"], (-0.25, -0.14, -0.42)), SHOULDER(1))
    hold("lute", _lute(), (-0.05, 0.46, -0.7), pitch=28, roll=30)
    hold("lute", _limb(BAND["lute"][4]["skin"], (0.25, 0.2, -0.42)), SHOULDER(1))
    c.put(_harp(), (4.75, FLOOR, 7.15), yaw=8, pitch=24)
    for i, (x, z) in enumerate(FIRES):
        c.put(_bowl(i), (x, FLOOR, z))
    c.put(Clay().lathe([(0.26, 0), (0.22, 0.07), (0.1, 0.12), (0.1, 0.24), (0.2, 0.3), (0, 0.3)], WOOD, 12, gloss=0.4).put(lights.lantern(tassel=False), (0, 0.24, 0), scale=4), (LANTERN[0], FLOOR, LANTERN[1]))
    for x, z, k in BUDS:
        c.put(_buds((lights.SEA, lights.VIOLET, lights.PINK)[k], k), (x, FLOOR, z))
    return _lit(c, lamps=[_ahead(who) for who in BAND])


# ---- the lion
LION, HEAD, BODY = (4.6, 0.6, 3.0), 22, 66  # its neck; the yaws of its head and its body
GLEAM = [(3.6, 1.8, 1.4, 3.0, "#ffd9a8", 0.9), (6.6, 2.0, 3.2, 2.4, "#ffd9a8", 0.8)]  # more light for its face and its tail


def lion():
    """The lion's head of paper, its neck in the origin: it looks to -z and smiles."""
    c = Clay().ball((0, 0.14, -0.42), (0.5, 0.43, 0.44), "#ffb52a", 3, gloss=0.4)
    for r, z, n, size, *tones in (0.56, -0.16, 13, 0.19, CORAL, "#ffe0a0"), (0.46, 0.06, 10, 0.21, CORAL, RED):  # its mane
        for i in range(n):
            a = TAU * (i + 0.5) / n
            c.ball((r * 1.05 * math.cos(a), 0.12 + r * math.sin(a), z), size, tones[i % 2], 2, gloss=0.3)
    for s in (-1, 1):
        c.ball((s * 0.4, 0.56, -0.34), (0.16, 0.18, 0.08), GOLD, 2, roll=-s * 28).ball((s * 0.4, 0.56, -0.4), (0.09, 0.11, 0.05), CORAL, 1, roll=-s * 28)
        c.ball((s * 0.19, -0.04, -0.82), (0.23, 0.17, 0.19), "#ffffff", 2, gloss=0.4).ball((s * 0.24, 0.55, -0.68), (0.18, 0.08, 0.1), "#ffffff", 2, roll=-s * 6)
        c.ball((s * 0.42, 0.06, -0.66), (0.1, 0.08, 0.06), CORAL, 1)
    c.ball((0, -0.24, -0.74), (0.36, 0.12, 0.28), RED, 2).ball((0, -0.17, -0.93), (0.22, 0.06, 0.12), "#ff9ccb", 1)
    c.ball((0, 0.09, -1.0), (0.14, 0.1, 0.09), RED, 2, gloss=0.8).put(eyes(0.16, 0.44), (0, 0.19, -0.74), pitch=-26)
    c.lathe([(0.17, 0), (0.15, 0.06), (0, 0.08)], RED, 12, (0, 0.55, -0.44), 0.7).ball((0, 0.68, -0.46), 0.12, "#fff7c2", 2, gloss=GLOW)
    return _lit(c, LION, HEAD, 0.85, GLEAM)


def lion_body():
    """Its body, frills of paper from the neck (the origin) back to +z with pearls on them, its tail, and the shoes of the two who dance under it."""
    c, rows, tones = Clay(), [], []
    for i in range(5):
        r, y = 0.42 - 0.025 * i, 0.3 * i
        rows += [(r * 1.16, y), (r * 0.94, y + 0.3)]
        tones += [(CORAL, GOLD, CREAM)[i % 3], mix((GOLD, CREAM, CORAL)[i % 3], "#5a1c28", 0.35)]
    c.put(Clay().lathe([*rows, (0, 1.56)], [*tones[:-1], CREAM], 24, gloss=0.3, wobble=lambda a, r, y: (r * (1 + 0.04 * math.cos(12 * a)), y)), pitch=90)
    for i in range(5):
        c.ball((0, 0.5 - 0.025 * i, 0.3 * i + 0.03), 0.075, "#fff7c2", 1, gloss=GLOW)
    c.tube([(0, 0.1, 1.4), (0, 0.3, 1.65), (0, 0.6, 1.7)], [0.12, 0.09, 0.08], GOLD, 7)
    for x, y, z, r in (0, 0.8, 1.65, 0.2), (0.12, 0.66, 1.65, 0.15), (-0.12, 0.66, 1.65, 0.15):
        c.ball((x, y, z), r, CORAL if x else CREAM, 2)
    for z in 0.3, 1.15:
        for s in (-1, 1):
            c.ball((s * 0.36, 0.08 - 0.54, z - 0.06), (0.14, 0.09, 0.2), RED, 1, gloss=0.5).lathe([(0.12, -0.44), (0.12, -0.2)], CREAM, 8, (s * 0.34, 0, z))
    return _lit(c, LION, BODY, 0.85, GLEAM)


MODELS = {
    "lily pads": pads, "lotus pool": pool, "lotus heart": heart, "lotus fireflies": fireflies, "show band": band, "show lion": lion, "show lion body": lion_body,
    **{f"lotus petal {k}": (lambda k=k: petal(k)) for k in range(len(RINGS))}, **{f"dancer {i}": (lambda i=i: child(i)) for i in range(len(KIDS))}, **{name: (lambda name=name: arm(name)) for name in ARMS}}
SCENERY = {"glow of the lotus": lambda: lights.halo(2.5, "#ff9cb4", 0.4), **{f"light of dancer {i}": (lambda i=i: lights.halo(0.6, KIDS[i][5][1], 0.55, _lantern_at(i))) for i in range(len(KIDS))},
           **trench.few(MODELS)}
ON_WATER = [("lily pads", 0, 0, 0, 1, -trench.SEA), ("show band", 0, 0, 0, 1, -trench.SEA), ("lotus pool", 0, MID, 0, 1, FLOOR + 0.02 - trench.SEA)]
SWAY = [
    *[(f"lotus petal {k}", 24, 0, [[foot * math.sin(a), HINGE, MID + foot * math.cos(a), shut + (_lean(k, a) - shut) * s, math.degrees(a), 0] for s in BLOOM])
      for k, (n, foot, *_, shut, _) in enumerate(RINGS) for a in (TAU * (i + 0.5 * (k > 0)) / n for i in range(n))],
    ("lotus heart", 24, 0, [[0, HINGE - 0.12 + 0.2 * s, MID, 0, 0, 0] for s in BLOOM]),
    ("lotus fireflies", 24, 0, [[0, HINGE + 0.15 + 1.0 * s, MID, 0, 15 * i, 0] for i, s in enumerate(BLOOM)]),
    ("glow of the lotus", 24, 0, [[0, 2.05 - 1.05 * s, MID, 51.4 - 63 * s, 0, 0] for s in BLOOM]),  # over the closed bud the players see only its edge
    *[((f"dancer {i}", f"light of dancer {i}"), 18 * BEAT, i / len(KIDS), _dance()) for i in range(len(KIDS))],
    *[(name, seconds, late, motion.swing(_where(who, SHOULDER(side)), turn=turn, rest=(rest[0], rest[1] + BAND[who][2], rest[2]))) for name, (who, side, _, _, seconds, late, turn, rest) in ARMS.items()],
    ("show lion", BEAT * 2, 0, motion.swing(LION, move=(0, 0.06, 0), turn=(6, 12, 4), rest=(24, HEAD, 0), late=0.25)),
    ("show lion body", BEAT * 2, 0, motion.swing(LION, turn=(0, 4, 0), rest=(0, BODY, 0), late=0.1)),
]
