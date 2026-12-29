"""The south of Lantern Festival. In the south-west corner a giant old anglerfish holds its lamp over the children while a story is read to them, in the
south-east corner a small research submarine looks at a flower in a garden of light, and a few folk sit on the steps between them.
A model that moves is made round its joint; x and z of what stands still are the level's, y counts from the sea floor."""
import functools
import math
import random

import numpy as np
from PIL import Image

from lvgen import motion
from lvgen.scenery import lights, trench
from lvgen.clay import GLOW, TAU, Clay, Painted, curve, mix, rgb, rot
from lvgen.scenery.lampfolk import lampling, ring
from lvgen.dishes.looks_turtleback import eyes
from lvgen.scenery.trench import EYE, SEA, night

# ---- where the main things are; heights are the world's
FISH, FISH_YAW, FISH_SIZE = np.array((-22.6, SEA, -2.05)), -37, 1.08
RUG = np.array((-20.75, SEA, -4.75))
LURE = np.array((0, -0.42, -2.75))  # its lamp, from the foot of its stalk
FLOWER, SUB, SUB_YAW = np.array((20.95, SEA, -4.8)), np.array((22.0, SEA + 2.05, -2.5)), 40
DARK = {lights.SEA: "#0b3a6e", lights.VIOLET: "#2c1a78", lights.LEAF: "#0c4a4a", lights.PINK: "#5a1a6e", lights.GOLD: "#8a3a10"}  # what each light fades into

STALK = np.array((0, 1.98, -0.32)) * FISH_SIZE  # where on the fish it grows
LAMP = FISH + rot(FISH_YAW) @ (STALK + LURE)
STEPS = [  # x, height in the world, z, yaw, size, the lantern on the knees; who sits there
    (-12.19, -1.99, -9.43, -50, 0.7, lights.GOLD, dict(skin="#ff8f5a", robe="#7a3ab8", hat="cone")), (-10.43, -2.56, -10.17, -49, 0.58, lights.EMBER, dict(skin="#ffd65a", robe="#2f8fd8", lamp=lights.PINK)),
    (-9.12, -2.98, -10.84, -17, 0.58, lights.FIRE, dict(skin="#ff7a8a", robe="#ffe0a0")),
    (10.43, -2.81, -10.45, 34, 0.58, lights.PINK, dict(skin="#ff70b4", robe="#8a5af0", lamp=lights.SEA)), (11.36, -2.82, -9.96, 52, 0.65, lights.GOLD, dict(skin="#9ae07a", robe="#e8782a", hat="cap", lamp=lights.VIOLET)),
]


def _knees(i):
    """Where in the world the lantern of somebody on the steps shines."""
    x, y, z, yaw, size, *_ = STEPS[i]
    return np.array((x, y, z)) + rot(yaw) @ np.array((0, 0.45, -0.95)) * size


LAMPS = [
    (*LAMP, 4.8, "#ffcf70", 0.6),
    (FLOWER[0], SEA + 1.7, FLOWER[2] + 0.2, 3.0, "#ffd0e4", 1.0), (23.0, SEA + 1.4, -1.3, 3.2, "#b07aff", 0.8), (22.0, SEA + 1.0, -0.6, 2.4, "#8dff9a", 0.6), (23.0, SEA + 0.8, -3.7, 2.2, "#a4ff6b", 0.5),
    *[(*_knees(i), 2.2, tones[1], 0.45) for i, (*_, tones, who) in enumerate(STEPS)],
    (-8.4, -3.8, -11.4, 1.6, "#ffd84f", 0.35), (6.5, -4.0, -11.4, 1.8, "#ff9ccb", 0.4), (8.3, -3.6, -11.4, 1.6, "#5ff0ff", 0.35), (12.1, -2.0, -9.1, 1.7, "#5ff0ff", 0.35), (15.5, -2.1, -8.5, 2.2, "#b8a0ff", 0.5),
]
STORY = [(*LAMP, 5.0, "#fff0cc", 0.85)]  # the same lamp for those who sit under it: paler, so that their own colours stay
SEARCH = [(SUB[0] - 0.8, SEA + 5.5, SUB[2] - 1.6, 8.0, "#fff0d8", 1.3)]  # what its lamps give back to the submarine


# ---- shapes and light
def _surface(at, us, vs, tone, wrap=False, both=False, gloss=0.35):
    """A smooth surface: at(u, v) -> its point; tone(u, v, point) -> its colour there. wrap: after the last u comes the first; both: a thin sheet, seen from both sides."""
    pts = np.array([[at(u, v) for v in vs] for u in us], float)
    end = np.concatenate([pts, pts[:1]]) if wrap else pts
    mid = (end[:-1, :-1] + end[1:, :-1] + end[:-1, 1:] + end[1:, 1:]) / 4
    middle = lambda q: [(a + b) / 2 for a, b in zip(q, [*q[1:], q[-1]])]
    cells = [[tone(u, v, p) for v, p in zip(middle(vs), row)] for u, row in zip(middle(us), mid)]
    c = Clay().grid(pts, np.array(cells), gloss, wrap_u=wrap)
    return c.grid(pts[::-1] - (0, 0.008, 0), np.array(cells[::-1]), gloss) if both else c


def _fade(tones, t):
    """From the heart (0) over the body to the edge (1) of something that shines in three tones."""
    edge, body, heart = tones
    return mix(heart, body, 2 * t) if t < 0.5 else mix(body, edge, min(1, 2 * t - 1))


def _orb(r, tones, at, yaw=0, n=20, rings=8, lean=0.0):
    """A ball of light round the origin, brightest where the camera looks at it, or with lean further up on its left side. at, yaw: where in the world it is."""
    eye = (EYE - at) / np.linalg.norm(EYE - at)
    right = np.cross(eye, (0, 1, 0)) / np.hypot(eye[0], eye[2])
    x, y, z = rot(-yaw) @ (eye + lean * (np.cross(right, eye) - right)) / math.sqrt(1 + 2 * lean ** 2)
    a = np.radians(np.linspace(150, 0, rings + 1))
    ball = Clay().lathe(np.stack([r * np.sin(a), r * np.cos(a)], 1), [_fade(tones, min(1, q / 1.75) ** 1.3) for q in (a[1:] + a[:-1]) / 2], n, gloss=GLOW)
    return Clay().put(ball, yaw=math.degrees(math.atan2(x, z)), pitch=math.degrees(math.acos(y)))


def _fan(r, wide, ribs, low, high, bend=0.15):
    """A fin like a fan that opens along +z, `wide` degrees to each side, with a round lobe for each rib. low, high: its colours at the root and at the edge."""
    lobe = lambda u: abs(math.cos(math.pi * u)) ** 0.7

    def at(u, k):
        """The point on or between the ribs, k of the way to the edge."""
        side = 2 * u / ribs - 1
        a, q = math.radians(wide) * side, r * k * (1 - 0.2 * k * k * (1 - lobe(u))) * (1 - 0.14 * side ** 2)
        return q * math.sin(a), r * (bend * k * k + 0.09 * lobe(u) * math.sin(math.pi * k ** 0.8)), q * math.cos(a)
    return _surface(at, np.linspace(-0.4, ribs + 0.4, ribs * 5 + 5), np.linspace(0, 1, 7), lambda u, k, p: mix(mix(low, high, k), "#ffffff", 0.2 * (lobe(u) > 0.9)), both=True)


def _there(c, at, yaw, lamps=(), dark=0.62, strong=1.0):
    """The model as it is lit where it stands. strong: less than 1 for what is so near to a river that its colours would drown in light."""
    p, nor, col, g = Clay().put(c).arrays()
    base = Clay()
    base.p, base.n, base.c, base.g = [p], [nor], [np.where((g < GLOW)[:, None], col * strong, col)], [g]
    return night(base, lamps or LAMPS, at, yaw, dark)


# ---- south west: the story
SKIN, DEEP, CREAM = "#a678f0", "#5b3fb0", "#ffd9d2"
_nose = [(-0.1 - 1.35 * math.sin(q), *(m + s * math.cos(q) ** 0.72 for m, s in ((0, 1.36), (1.1, 0.98), (1.1, -1.08)))) for q in np.radians(90 * np.linspace(0, 1, 20) ** 0.85)]
_LONG = np.concatenate([curve([(1.95, 0.14, 1.1, 0.84), (1.65, 0.28, 1.2, 0.7), (1.3, 0.6, 1.42, 0.44), (0.85, 1.0, 1.74, 0.16), (0.4, 1.28, 2.0, 0.03), _nose[0]], 28), _nose[1:]])  # along the fish: z, half its width, its back, its belly


def _on_face(a, y, out=0.0):
    """A point on the fish's face: a to the side (radians), at the height y."""
    q = max(0.0, 1 - ((y - 1.1) / (0.98 if y > 1.1 else 1.08)) ** 2) ** 0.5
    return (1.36 * q + out) * math.sin(a), y, -0.1 - (1.35 * q ** 1.1 + out) * math.cos(a)


def _eye(r):
    """An eye round the origin that looks down to the children."""
    look, a = np.array((0.06, 0.36, -0.93)), np.radians((180, 150, 120, 95, 72, 52, 45, 37, 20, 0))
    c = Clay().put(Clay().lathe(np.stack([r * np.sin(a), r * np.cos(a)], 1), ["#ffffff"] * 5 + ["#ffa31a", "#ffc23a", "#20202a", "#20202a"], 24, gloss=0.9), yaw=math.degrees(math.atan2(look[0], look[2])), pitch=math.degrees(math.acos(look[1])))
    for d, q in ((0.24, 0.22, 0), 0.15), ((-0.2, -0.18, 0), 0.09):  # glints: they stay under the lid
        c.ball(r * 0.93 * (look + d) / np.linalg.norm(look + d), r * q, "#ffffff", 2, gloss=1.0)
    return c


EYES = np.array((0.66, 1.72, -0.62))  # the left one, seen from the fish


def angler():
    """The giant anglerfish, looking to -z, with a sleepy smile; one of the children sits on its head."""
    def at(a, k):
        """The point at this angle round the fish in this row of _LONG."""
        z, w, top, low = _LONG[k]
        mid, s = 0.55 * low + 0.45 * top if z > 0 else 1.1, math.sin(a)
        return w * math.cos(a), mid + (top - mid if s > 0 else mid - low) * s, z

    def tone(a, k, p):
        """Dark on its back, light on its belly."""
        back = np.clip((p[2] + 0.2) / 2.0, 0, 1)
        return mix(mix(SKIN, DEEP, 0.8 * back), CREAM, 0.9 * np.clip((0.95 - p[1] - 0.25 * back) / 0.5, 0, 1))
    c = _surface(at, np.linspace(0, TAU, 88, endpoint=False), range(len(_LONG)), tone, wrap=True)
    a = np.radians(np.linspace(-66, 66, 27))  # the mouth: a long lip with the chin under it, two small round teeth, rosy cheeks at its ends
    lip = lambda out, low: [_on_face(q, 1.14 - low * math.cos(1.45 * q / a[-1]) + 0.24 * (q / a[-1]) ** 2, out) for q in a]
    c.tube(lip(0.015, 0.0), 0.05 * np.cos(np.linspace(-1.5, 1.5, 27)) ** 0.5, "#5a1c3c", 6)
    c.tube(lip(0.05, 0.17), 0.02 + 0.15 * np.cos(np.linspace(-1.5, 1.5, 27)), mix(SKIN, "#ffb8d8", 0.5), 9, 0.4)
    c.ball((0, 0.6, -0.66), (0.95, 0.53, 1.0), CREAM, 4, gloss=0.3)
    for s in (-1, 1):
        c.ball(_on_face(s * 0.21, 1.1, 0.08), (0.1, 0.13, 0.08), "#fff6ea", 2, box=0.7, gloss=0.6)
        c.ball(_on_face(s * 1.02, 1.42, -0.05), (0.1, 0.17, 0.26), mix(SKIN, "#ff6f9a", 0.65), 2, yaw=-s * 58, roll=-s * 20)
        c.put(_eye(0.38), EYES * (s, 1, 1))
        c.put(_fan(1.05, 50, 3, SKIN, "#e07ac8", -0.05), (s * 1.0, 0.22, -0.55), yaw=s * 128)  # its fins lie on the sand like paws
        for x, z, r in ((0.55, 0.3, 0.2), (0.95, 0.05, 0.13), (0.8, 0.7, 0.15), (0.4, 0.85, 0.12), (0.62, 1.15, 0.1), (1.1, 0.42, 0.1)):  # light spots on its back
            w, top, low = (np.interp(-z, -_LONG[:, 0], _LONG[:, j]) for j in (1, 2, 3))
            mid = 0.55 * low + 0.45 * top
            c.ball((s * x, mid + (top - mid) * math.sqrt(1 - (x / w) ** 2), z), (r, r * 0.25, r), mix(SKIN, "#ffffff", 0.35), 2, roll=-s * 52 * x / w, pitch=z * 16)
    for z, y, h in (0.95, 1.6, 0.3), (1.28, 1.36, 0.24), (1.56, 1.2, 0.18):  # the spines of its back
        c.tube([(0, y, z), (0, y + h * 0.7, z + h * 0.3), (0, y + h, z + h * 0.75)], [h * 0.45, h * 0.36, h * 0.16], "#e08ad0", 8, 0.4)
    c.put(_seat(lampling("#ffb84a", robe="#2a9ab0", lamp=lights.PINK, arms=(0.7, 0.7)), 0.56), (0.04, 1.9, 0.28), yaw=-8)
    return _there(Clay().put(c, scale=FISH_SIZE), FISH, FISH_YAW, STORY, strong=0.8)


def angler_lids():
    """The lids over both eyes of the fish: they turn about the line from one eye to the other."""
    c = Clay()
    for s in (-1, 1):
        lid = Clay().lathe([(0.415 * math.sin(q), 0.415 * math.cos(q)) for q in np.radians((84, 68, 52, 36, 18, 0))], mix(SKIN, DEEP, 0.3), 20)
        lid.tube([(0.41 * math.cos(q), 0.04, 0.41 * math.sin(q)) for q in np.linspace(0, TAU, 21)], 0.036, DEEP, 6, cap=False)
        c.put(lid, (s * EYES[0], 0, 0), roll=-s * 16)
    return _there(Clay().put(c, scale=FISH_SIZE), FISH + (0.4, 1.9, -0.5), FISH_YAW, STORY, strong=0.8)


def angler_tail():
    """The tail fin of the fish: it lies on its side and points to +z."""
    c = Clay().ball((0, 0, 0), (0.17, 0.16, 0.24), DEEP, 2).put(_fan(0.95, 60, 4, DEEP, "#ff9ad0", 0.2), (0, 0, 0.05), roll=48)
    return _there(Clay().put(c, scale=FISH_SIZE), FISH + (-1.3, 1.0, 1.6), FISH_YAW, STORY, strong=0.8)


def angler_lure():
    """The stalk on the fish's forehead, with its lamp; the origin is where it grows."""
    p = curve([(0, -0.25, 0.05), (0, 0.45, 0.0), (0, 0.98, -0.5), (0, 1.05, -1.3), (0, 0.78, -2.05), (0, 0.32, -2.58), LURE + (0, 0.34, 0.1)], 24)
    k = np.linspace(0, 1, 24)
    c = Clay().tube(p, 0.14 - 0.085 * k ** 0.7, [mix(SKIN, "#ffe0b0", 0.75 * q ** 2) for q in k], 9, 0.4)
    c.put(_orb(0.4, lights.GOLD, LAMP, FISH_YAW, 24), LURE)
    return _there(c, FISH + (0.5, 2.6, -0.7), FISH_YAW, STORY, strong=0.8)


def _breath(joint, turn=lambda t: (0, 0, 0)):
    """The keys of a part of the fish, which moves along as it breathes. joint: where it is fixed; turn(t): how it turns by itself."""
    keys = []
    for t in np.arange(48) / 48:
        lift = math.sin(TAU * t)
        x, y, z = FISH + (0, 0.02 + 0.02 * lift, 0) + rot(FISH_YAW, 0.8 * lift) @ joint
        pitch, yaw, roll = turn(t)
        keys.append([x, y, z, 0.8 * lift + pitch, FISH_YAW + yaw, roll])
    return keys


def _seat(c, size, back=0):
    """Somebody sitting down, the head bent back by so many degrees; the hem stays on the ground."""
    (p, n, col, g), neck = c.arrays(), 0.55
    a = np.radians(back) * np.clip((p[..., 1] - neck) / 0.6 + 0.5, 0, 1)
    turned = lambda q, y: np.stack([q[..., 0], y + (q[..., 1] - y) * np.cos(a) - q[..., 2] * np.sin(a), (q[..., 1] - y) * np.sin(a) + q[..., 2] * np.cos(a)], -1)
    out = Clay()
    out.p, out.n, out.c, out.g = [turned(p, neck) * (1, 0.88, 1) * size], [turned(n, 0)], [col], [g]
    return out


LISTENERS = [  # x, z, yaw, how far they look up, the colour of their cushion; who they are
    (-22.05, -4.5, -72, 14, "#3aa6a0", dict(skin="#ff8a3c", robe="#3a5fd0", arms=(0.9, 0.9))),
    (-21.65, -5.5, -98, 16, "#f2c14e", dict(skin="#ff7fb0", robe="#1f9a78", lamp=lights.PINK, hat="cone", arms=(0.0, 0.3))),
    (-20.75, -5.95, -118, 18, "#3aa6a0", dict(skin="#7ed957", robe="#c2385a", lamp=lights.LEAF, arms=(0.3, 0.0))),
]


def listener(i):
    """One of the children on a cushion."""
    x, z, yaw, back, cushion, who = LISTENERS[i]
    c = Clay().lathe([(0.42, 0.0), (0.5, 0.07), (0.44, 0.15), (0, 0.17)], [mix(cushion, "#30204a", 0.25), cushion, cushion], 18)
    return _there(c.put(_seat(lampling(**who), 0.68, back), (0, 0.13, 0)), (x, SEA, z), yaw, STORY, strong=0.62)


def storyteller():
    """The oldest of the folk, with a white beard and golden glasses, behind a small table on which the picture book lies."""
    c, white = lampling("#c8b6f4", robe="#2fae8c", belly="#efe4ff", hat="cap", arms=(0.95, -0.35)), "#fbf7ff"
    for x, y, z, r in (0, 0.64, -0.5, 0.16), (-0.17, 0.68, -0.46, 0.13), (0.17, 0.68, -0.46, 0.13), (-0.09, 0.52, -0.6, 0.13), (0.09, 0.52, -0.6, 0.13), (0, 0.38, -0.65, 0.11):
        c.ball((x, y, z), (r, r * 1.05, r * 0.8), white, 2, gloss=0.2)
    for s in (-1, 1):
        c.ball((s * 0.21, 1.2, -0.4), (0.14, 0.05, 0.06), white, 2, roll=-s * 16)
        c.tube([(s * 0.18 + 0.155 * math.cos(q), 1.01 + 0.15 * math.sin(q), -0.6 + 0.05 * math.sin(q)) for q in np.linspace(0, TAU, 17)], 0.022, "#ffc23a", 5, 0.8, cap=False)
    c = _seat(c.tube([(-0.04, 1.03, -0.61), (0.04, 1.03, -0.61)], 0.02, "#ffc23a", 5, 0.8), 1.0, 18)
    c.lathe([(0.3, 0.0), (0.2, 0.1), (0.17, 0.24), (0.42, 0.34), (0.42, 0.4), (0, 0.4)], "#8a6a5a", 14, at=(0, 0, -1.08))
    book = Clay().ball((0, 0.02, 0), (0.62, 0.035, 0.42), "#d8344a", 2, box=0.3)
    page = lambda u: 0.05 + 0.09 * math.sin(math.pi * min(1, 0.25 + 0.75 * u))
    for s in (-1, 1):
        book.put(_surface(lambda u, v: (s * 0.57 * u, page(u), 0.37 * v), np.linspace(0, 1, 6)[::s], (-1, -0.33, 0.33, 1), lambda u, v, p: rgb("#fff6dc")))
        book.put(_surface(lambda u, v: (s * 0.57 * u, 0.02 + v * (page(u) - 0.02), -0.37), np.linspace(0, 1, 6)[::-s], (0, 1), lambda u, v, p: rgb("#e8dcc0")))
    moon = Clay().tube([(0.15 * math.cos(q), 0, 0.15 * math.sin(q)) for q in np.linspace(-2.2, 2.2, 13)], 0.012 + 0.06 * np.cos(np.linspace(-1.5, 1.5, 13)), "#ff9f1a", 6)
    book.put(moon, (-0.27, 0.135, 0.0), yaw=20, scale=(1, 0.25, 1))  # a moon on the one page, a fish on the other
    book.ball((0.27, 0.13, 0.05), (0.16, 0.02, 0.1), "#8a5fe0", 2).ball((0.44, 0.1, 0.05), (0.05, 0.02, 0.09), "#8a5fe0", 1)
    c.put(book, (0, 0.42, -1.08), pitch=5)
    return _there(c, TELLER, TELLER_YAW, STORY, strong=0.8)


TELLER, TELLER_YAW = np.array((-20.35, SEA, -3.45)), 12


def story_rug():
    """The round rug under the lamp."""
    x, _, z = RUG
    c = Clay().lathe([(1.36, 0.0), (1.38, 0.05), (1.22, 0.07), (0.9, 0.07), (0.6, 0.07), (0.3, 0.07), (0, 0.07)], ["#a83a2a", "#c2482e", "#e2b06a", "#e2b06a", "#f0c888", "#f0c888"], 44, at=(x, 0, z))
    return _there(c, (0, SEA, 0), 0, STORY, 0.5, 0.62)


# ---- south east: the garden of light
def _shine(tones, t):
    """From the heart (0) over its three tones to the dark (1)."""
    return _fade(tones, t / 0.7) if t < 0.7 else mix(tones[0], DARK[tones], (t - 0.7) / 0.3)


def _mushroom(r, h, tones, lean, high=0.55, seed=0):
    """A mushroom whose light shines through its hat: brightest at the top, a bright rim, with spots of light. lean: how far its hat stands to the side; high: of the hat."""
    rnd = random.Random(seed)
    way = curve([(0, -0.05, 0), (0.1 * lean, h * 0.4, 0), (lean, h, 0)], 9)
    c = Clay().tube(way, np.interp(np.linspace(0, 1, 9), (0, 0.15, 0.6, 1), (r * 0.3, r * 0.2, r * 0.14, r * 0.17)), [mix("#8f86d8", tones[1], k ** 2) for k in np.linspace(0, 1, 9)], 9, 0.3)
    dome = lambda b: (r * math.cos(b) ** 0.8, r * high * math.sin(b))
    rows = [(0.2 * r, 0.02 * r), (0.88 * r, -0.1 * r), *(dome(b) for b in np.radians(np.linspace(-14, 90, 9)))]

    def at(a, k):
        """A point of the hat."""
        q = rows[k][0] * (1 + 0.035 * math.sin(8 * a) * rows[k][0] / r)
        return q * math.cos(a), rows[k][1], q * math.sin(a)
    hat = _surface(at, np.linspace(0, TAU, 32, endpoint=False), range(len(rows)), lambda a, k, p: _shine(tones, (0.9, 0.6, 0.1, 0.85, 0.72, 0.6, 0.5, 0.42, 0.36, 0.3)[int(k)]), wrap=True, gloss=GLOW)
    for i in range(7):
        a, b, s = i * 2.4 + rnd.uniform(-0.3, 0.3), math.radians(90 - 62 * math.sqrt((i + 0.3) / 7)), r * rnd.uniform(0.09, 0.15)
        x, y = dome(b)
        spot = Clay().ball((0, 0, 0), (s, s * 0.35, s), tones[1], 2, gloss=GLOW).ball((0, s * 0.16, 0), (s * 0.6, s * 0.3, s * 0.6), tones[2], 2, gloss=GLOW)
        hat.put(spot, (x * math.cos(a), y, x * math.sin(a)), yaw=90 - math.degrees(a), pitch=0.75 * (90 - math.degrees(b)))
    return c.put(hat, way[-1], roll=-18 * lean)


def _pen(h, tones):
    """A sea pen: a feather of light on a thick stalk, its flat side to -z."""
    way = curve([(0, 0, 0), (0.02, h * 0.35, 0.02), (0.14, h * 0.75, h * 0.12), (0.35, h, h * 0.3)], 16)
    c = Clay().ball((0, 0.05, 0), (h * 0.09, h * 0.1, h * 0.09), "#7a6ac0", 2).tube(way, np.linspace(0.055, 0.02, 16) * h, [mix("#8f86d8", tones[2], k) for k in np.linspace(0, 1, 16)], 7, 0.3)
    for i in range(4, 16):
        k, leaf = (i - 4) / 11, Clay()
        size = h * 0.42 * math.sin(math.pi * (0.16 + 0.74 * k)) ** 0.8
        for j, tone in enumerate(tones):
            leaf.ball((0, 0.012 * j * h, size * (0.52 + 0.16 * j)), (size * (0.2 - 0.045 * j), size * 0.05, size * (0.5 - 0.13 * j)), tone, 1, gloss=GLOW)
        for s in (-1, 1):
            c.put(Clay().put(leaf, yaw=s * (78 - 42 * k)), way[i], pitch=-78 + 26 * k)
    return c


def _bulbs(places, tones, at):
    """Round bulbs of light on short stalks: (x, z, height, radius). at: where in the world."""
    c, green = Clay(), mix("#6a62b8", tones[0], 0.4)
    for x, z, h, r in places:
        c.tube(curve([(x * 0.55, -0.05, z * 0.55), (x * 0.9, h * 0.55, z * 0.9), (x, h, z)], 6), np.linspace(r * 0.34, r * 0.2, 6), green, 7, 0.3)
        c.lathe([(r * 0.2, -r * 0.1), (r * 0.62, r * 0.12), (r * 0.7, r * 0.34)], green, 12, at=(x, h, z), gloss=0.3)
        c.put(_orb(r, (mix(tones[0], DARK[tones], 0.55), tones[1], tones[2]), np.asarray(at) + (x, h + r, z), n=20, rings=9, lean=0.4), (x, h + r, z))
    return c


def _sea_fan(r, tones):
    """A sea fan: ribs of light on a dark web, standing up and leaning back, its face to -z."""
    wide, ribs = 66, 6
    c = Clay().put(_fan(r, wide, ribs, DARK[tones], mix(DARK[tones], tones[0], 0.7), 0.12))
    for i in range(ribs + 1):
        side, k = 2 * i / ribs - 1, np.linspace(0, 1, 8)
        q, a = r * (0.1 + (0.9 - 0.14 * side ** 2) * k), math.radians(wide) * side
        p = np.stack([q * math.sin(a), r * (0.12 * k * k + 0.09), q * math.cos(a)], 1)
        c.tube(p, np.linspace(0.05, 0.032, 8) * r, [_fade((mix(DARK[tones], tones[0], 0.6), tones[0], tones[1]), 1 - v) for v in k], 6, GLOW)
        c.ball(p[-1], r * 0.085, tones[1], 2, gloss=GLOW).ball(p[-1] + (0, r * 0.05, -r * 0.02), r * 0.055, tones[2], 2, gloss=GLOW)
    return Clay().tube([(0, -0.05, 0), (0, 0.2, 0.05)], [0.13, 0.08], DARK[tones], 7).put(c, (0, 0.12, 0), pitch=-52)


def star_flower():
    """The flower that the scientist looks at: long petals of light, a wreath of threads round a golden heart, its leaves on the ground."""
    c = Clay()
    for i in range(6):
        c.put(Clay().leaf((0, 0, 0.1), 1.05, 0.6, "#1f8a7a", "#5fe0c0", curl=0.12), (0, 0.08, 0), yaw=60 * i + 25, pitch=-8)
    c.tube(curve([(0, 0, 0), (0.0, 0.35, 0.03), (0, 0.6, 0)], 6), [0.13, 0.1, 0.09, 0.09, 0.12, 0.2], "#3fb08a", 8, 0.3)
    bloom, tones = Clay(), ("#ff3f9a", "#ff9ad0", "#fff4fa")

    def at(u, k):
        """A petal along +z that rises, then bends back at its tip."""
        w = math.sin(math.pi * min(1, 0.1 + 0.9 * k ** 1.3)) ** 0.7
        return 0.21 * u * w, 0.26 * math.sin(math.pi * 0.8 * k) - 0.16 * k ** 3 + 0.1 * u * u * w * (1 - k), k
    petal = _surface(at, np.linspace(-1, 1, 7), np.linspace(0.03, 1, 11), lambda u, k, p: _fade(tones, min(8, round(1 + 6 * k + 2 * u * u)) / 8), both=True, gloss=GLOW)
    for i in range(9):
        bloom.put(petal, (0, 0.02 * (i % 2), 0), yaw=40 * i, scale=(1, 1, 1 - 0.1 * (i % 2)))
    for a in np.arange(16) * TAU / 16:  # the wreath
        p = [np.array((q * math.cos(a), y, q * math.sin(a))) for q, y in ((0.12, 0.12), (0.3, 0.27), (0.46, 0.33))]
        bloom.tube(p, [0.035, 0.03, 0.025], ["#5a2ae0", "#8a4dff", "#8a4dff"], 5, GLOW).ball(p[-1], 0.05, "#8ff4ff", 1, gloss=GLOW)
    bloom.lathe([(0.2, 0.1), (0.21, 0.22), (0.12, 0.34), (0, 0.38)], ["#ff9a1f", "#ffc23a", "#fff3a0"], 14, gloss=GLOW)
    for a in np.arange(5) * TAU / 5:
        bloom.ball((0.13 * math.cos(a), 0.36, 0.13 * math.sin(a)), 0.055, "#fffbe0", 1, gloss=GLOW)
    return _there(c.put(bloom, (0, 0.6, 0), pitch=-14), FLOWER, SUB_YAW)


# ---- the submarine
WHITE, ORANGE, GREY = "#fffaf0", "#f4560e", "#56628e"


def _indoors(c):
    """The model by the lamp of the cabin: painted, so that it is bright behind the window whatever the light outside."""
    p, nor, col, _ = c.arrays()
    d = np.array((0.0, 0.75, -0.55)) - p.mean(1)
    k = 0.8 + 0.5 * np.clip(np.einsum("ij,ij->i", nor.mean(1), d) / np.linalg.norm(d, axis=1), 0, 1)
    out = Clay()
    out.p, out.n, out.c, out.g = [p], [nor], [np.clip(col * rgb("#fff0d0") * np.round(k * 8)[:, None] / 8, 0, 1)], [np.zeros(len(p))]
    return lights.glow(out)


def submarine():
    """The research submarine, looking to -z, its middle in the origin: white and orange, a big round window with the scientist behind it, two headlights, a magnifying glass in its hand."""
    rows = curve([(1.5, 0.12), (1.3, 0.3), (0.9, 0.55), (0.35, 0.76), (-0.15, 0.82), (-0.5, 0.78)], 16)
    c = _surface(lambda a, k: (rows[k][1] * math.cos(a), rows[k][1] * math.sin(a), rows[k][0]), np.linspace(0, TAU, 32, endpoint=False), range(16),
                 lambda a, k, p: rgb(ORANGE if p[1] < -0.2 or 0.75 < p[2] < 1.05 else WHITE), wrap=True, gloss=0.6)
    c.put(ring(0.8, 0.075, ORANGE, 24), (0, 0, -0.52))
    for a in np.arange(10) * TAU / 10:
        c.ball((0.86 * math.cos(a), 0.86 * math.sin(a), -0.56), 0.035, "#ffe0a0", 1, gloss=0.9)
    # the cabin full of light: its back wall, the scientist
    c.put(_surface(lambda a, k: (0.76 * math.cos(k) * math.cos(a), 0.76 * math.cos(k) * math.sin(a), 0.4 * math.sin(k)), np.linspace(0, TAU, 24, endpoint=False), np.radians((0, 14, 30, 50, 70, 90)),
                   lambda a, k, p: _fade(("#c8641e", "#ffb83e", "#fff0b0"), min(1, round(math.hypot(p[0], p[1] - 0.25) / 0.17) / 5)), wrap=True, gloss=GLOW), (0, 0, -0.52))
    who = Clay().put(lampling("#38a4f0", "#eefaff", "#e8483a", lights.SEA, arms=(0.3, 0.3)), (0, -0.62, -0.62), pitch=12, scale=0.72)
    c.put(_indoors(who))
    for s in (-1, 1):  # a headlight, a pod that drives it, a runner, a fin
        lamp = Clay().lathe([(0.19, -0.06), (0.23, -0.05), (0.2, 0.12), (0.12, 0.28), (0, 0.3)], ORANGE, 14, gloss=0.6)
        lamp.lathe([(0, -0.07), (0.07, -0.065), (0.13, -0.05), (0.19, -0.02)], ["#ffffff", "#fff3c0", "#ffd84f"], 14, gloss=GLOW)
        c.tube([(s * 0.5, 0.55, -0.35), (s * 0.8, 0.72, -0.55)], 0.05, GREY, 6).put(lamp, (s * 0.84, 0.72, -0.62), pitch=78)
        c.tube([(s * 0.7, -0.1, 0.35), (s * 1.02, -0.05, 0.35)], 0.08, GREY, 6)
        c.put(Clay().lathe([(0, -0.42), (0.14, -0.36), (0.2, -0.15), (0.2, 0.2), (0.12, 0.42), (0, 0.46)], [ORANGE, ORANGE, WHITE, ORANGE, ORANGE], 14, gloss=0.6), (s * 1.08, -0.05, 0.35), pitch=90)
        c.tube([(s * 0.42, -1.02, -0.6), (s * 0.45, -1.08, -0.4), (s * 0.45, -1.08, 0.7), (s * 0.42, -1.0, 0.9)], 0.055, GREY, 6)
        for z in (-0.2, 0.5):
            c.tube([(s * 0.42, -0.6, z), (s * 0.45, -1.06, z)], 0.045, GREY, 6)
        c.ball((s * 0.36, 0, 1.28), (0.32, 0.05, 0.2), ORANGE, 2, gloss=0.5, yaw=s * 20)
    c.ball((0, 0.42, 1.22), (0.05, 0.34, 0.24), ORANGE, 2, gloss=0.5, pitch=24)
    c.put(ring(0.3, 0.05, GREY, 16), (0, 0, 1.62))
    for i in range(3):
        c.ball((0.13 * math.cos(i * TAU / 3), 0.13 * math.sin(i * TAU / 3), 1.6), (0.14, 0.055, 0.03), "#ffd84f", 1, gloss=0.6, roll=i * 120)
    c.lathe([(0.34, 0.7), (0.32, 0.9), (0.24, 0.99), (0, 1.02)], [WHITE, ORANGE, ORANGE], 18, at=(0, 0, 0.12), gloss=0.5)  # the hatch
    c.tube([(0.16, 0.95, 0.3), (0.2, 1.5, 0.42)], 0.025, GREY, 5).ball((0.2, 1.52, 0.42), 0.075, lights.EMBER[1], 2, gloss=GLOW)
    # the hand with the glass, in which the flower looks larger
    c.tube(curve([(0.35, -0.72, -0.5), (0.6, -0.85, -0.95), (0.6, -0.66, -1.45), (0.32, -0.6, -1.74)], 9), 0.055, GREY, 7, 0.5).ball((0.26, -0.6, -1.75), (0.1, 0.09, 0.09), GREY, 2, box=0.4)
    lens = ring(0.34, 0.05, "#ffc23a", 24).tube([(0.36, 0, 0), (0.62, 0, 0)], 0.045, ORANGE, 7).ball((0, 0, 0), (0.32, 0.32, 0.04), "#bff4ff", 3, gloss=GLOW)
    for a in np.arange(5) * TAU / 5 + 0.3:
        lens.ball((0.14 * math.cos(a), 0.14 * math.sin(a), -0.04), (0.11, 0.075, 0.02), "#ff6fb0", 2, gloss=GLOW, roll=math.degrees(a))
    c.put(lens.ball((0, 0, -0.06), (0.08, 0.08, 0.02), "#ffd84f", 2, gloss=GLOW), (-0.35, -0.6, -1.75), pitch=48)
    return _there(c, SUB, SUB_YAW, SEARCH, 0.85)


def submarine_window():
    """The glass of the round window: hardly to be seen but for its rim and a glint."""
    def paint():
        """From above: x to the right, the dome's front edge below."""
        y, x = np.mgrid[1:0:64j, -1:1:64j]
        far = np.hypot(x, 1 - y)
        glint = np.clip(1 - np.abs(np.hypot(x - 0.1, 1 - y) - 0.72) / 0.07, 0, 1) * np.clip(1 - np.abs(np.arctan2(1 - y, x) - 2.3) / 0.45, 0, 1) ** 0.5
        a = np.where(far < 1, np.clip(0.07 + 0.22 * far ** 4 + 0.85 * glint, 0, 1), 0)
        return Image.fromarray((np.dstack([*(np.full_like(x, v) for v in rgb("#d8f6ff")), a]) * 255).astype(np.uint8), "RGBA")
    c = Painted(paint, -0.8, -1.32, 0.8, -0.52)
    q = np.radians((90, 72, 54, 36, 18, 0))
    dome = Clay().put(Clay().lathe(np.stack([0.8 * np.sin(q), 0.8 * np.cos(q)], 1), "#d8f6ff", 24), (0, 0, -0.52), pitch=-90)
    c.p, c.n, c.c, c.g = dome.p, dome.n, dome.c, dome.g
    return c


def submarine_light():
    """The soft light in front of its headlights: two beams that meet on the flower."""
    x0, z0, x1, z1 = -1.35, -3.2, 1.35, -0.7

    def paint():
        """From above, as Painted wants it."""
        z, x = np.mgrid[z1:z0:56j, x0:x1:60j]
        k = (z1 - z) / (z1 - z0)
        beams = sum(np.exp(-((x - s * 0.84 * (1 - 0.9 * k)) / (0.13 + 0.5 * k)) ** 2) for s in (-1, 1))
        a = np.clip(0.62 * beams * (1 - k) ** 1.1 * np.clip(k * 9, 0, 1), 0, 1)
        return Image.fromarray((np.dstack([*(np.full_like(x, v) for v in rgb("#fff2c8")), a]) * 255).astype(np.uint8), "RGBA")
    c = Painted(paint, x0, z0, x1, z1)
    c.add([[(x0, -1.05, z0), (x0, 0.7, z1), (x1, 0.7, z1)], [(x0, -1.05, z0), (x1, 0.7, z1), (x1, -1.05, z0)]], np.tile((0.0, 1.0, 0.0), (2, 3, 1)), "#fff2c8")
    return c


# ---- the steps between them
def onlooker(i):
    """One of the folk who sit on a step to see the lantern dragon pass, a lantern on the knees."""
    x, y, z, yaw, size, tones, who = STEPS[i]
    c = Clay().put(_seat(lampling(**who, arms=(-0.2, -0.2)), size, 30), (0, 0, 0.1))
    c.put(lights.lantern(0.1, 0.16, tones, 7, tassel=False), (0, 0.05, -0.6 * size), scale=2.1 * size)
    return _there(c, (x, y, z), yaw, [*LAMPS, (*_knees(i), 2.4, tones[1], 1.0)], 0.88, (1, 0.8, 0.5, 1, 1)[i])


def snail(tones, skin):
    """A snail that carries its light in its house, creeping to -z."""
    c = Clay().put(Clay().tube([(0, 0.0, 0.62), (0, 0.05, 0.35), (0, 0.07, 0.0), (0, 0.13, -0.34), (0, 0.2, -0.5)], [0.02, 0.12, 0.17, 0.15, 0.14], skin, 10, 0.5), scale=(1.15, 1, 1))
    c.put(eyes(0.085, 0.2), (0, 0.28, -0.52), pitch=-15)
    def at(t, a):
        """A point of the house: a tube rolled up to its middle, a round its thickness."""
        q = 0.3 * math.exp(-0.15 * t)
        out = q * (1 + 0.5 * math.cos(a))
        return out * math.cos(t), 0.7 * q * math.sin(a) + 0.012 * t, out * math.sin(t)
    house = _surface(at, np.linspace(0, 2.4 * TAU, 40), np.linspace(-0.6, math.pi + 0.6, 7), lambda t, a, p: _shine(tones, 1 - 0.95 * math.sin(max(0.0, min(math.pi, a)))), gloss=GLOW)
    house.ball((0.3, 0.03, 0.02), (0.14, 0.17, 0.05), mix(skin, DARK[tones], 0.35), 2)
    return c.put(house, (-0.06, 0.26, 0.16), yaw=-10, pitch=22)


def _anemone(r, tones, seed):
    """An anemone: a thick foot with a cushion of soft arms, their tips full of light."""
    dim = mix(DARK[tones], tones[0], 0.55)
    c, rnd = Clay().lathe([(r * 0.62, 0), (r * 0.5, r * 0.3), (r * 0.62, r * 0.55), (0, r * 0.6)], mix("#8f86d8", tones[0], 0.35), 16), random.Random(seed)
    for i in range(24):
        a, q = i * 2.4, math.sqrt((i + 0.5) / 24)
        out = np.array([math.cos(a), 0, math.sin(a)]) * r
        p = [out * 0.55 * q + (0, r * 0.5, 0), out * 0.8 * q + (0, r * (1.0 - 0.25 * q * q), 0), out * (1.12 * q + rnd.uniform(-0.03, 0.06)) + (0, r * (1.2 - 0.6 * q * q), 0)]
        c.tube(p, [r * 0.12, r * 0.12, r * 0.13], [dim, tones[0], tones[0]], 6, GLOW, cap=False).ball(p[-1], r * 0.15, tones[1], 2, gloss=GLOW)
        c.ball(p[-1] + np.array((0, r * 0.08, -r * 0.05)), r * 0.09, tones[2], 1, gloss=GLOW)
    return c


GROWS = {  # what stands in the garden and on the steps: x, height in the world, z, yaw; its model
    "violet mushroom": (23.0, SEA, -0.75, 0, lambda: _mushroom(1.1, 2.3, lights.VIOLET, 0.25)),
    "green mushroom": (22.0, SEA, -0.3, 0, lambda: _mushroom(0.72, 1.4, lights.LEAF, -0.1, 0.7, seed=3)),
    "blue mushroom": (23.95, SEA, -1.6, 0, lambda: _mushroom(0.62, 1.1, lights.SEA, 0.1, 0.8, seed=5)),
    "garden bulbs": (22.9, SEA, -3.9, 0, lambda: _bulbs([(0, 0, 0.5, 0.36), (0.5, -0.25, 0.25, 0.26), (-0.4, -0.35, 0.18, 0.2)], lights.LEAF, (22.9, SEA, -3.9))),
    "sea pen": (21.9, SEA, -5.6, 40, lambda: _pen(1.3, lights.VIOLET)),
    "step fan": (15.66, -2.68, -8.25, 35, lambda: _sea_fan(0.8, lights.VIOLET)),
    "pink anemone": (6.51, -4.5, -11.38, 0, lambda: _anemone(0.4, lights.PINK, 6)),
    "blue anemone": (12.09, -2.44, -9.03, 0, lambda: _anemone(0.3, lights.SEA, 13)),
}
CREEPS = {"gold snail": (-8.37, -4.37, -11.18, -90, lights.GOLD, "#ffb0a8"), "blue snail": (8.27, -4.16, -11.18, -60, lights.SEA, "#b8d8ff")}


def grown(name):
    """Something that grows, lit where it stands."""
    *at, yaw, make = GROWS[name]
    return _there(make(), at, yaw)


def creeping(name):
    """A snail, lit where it is."""
    *at, yaw, tones, skin = CREEPS[name]
    return _there(Clay().put(snail(tones, skin), scale=0.75), at, yaw, dark=0.85, strong=0.5 if at[0] < 0 else 1.0)


MODELS = {
    "angler": angler, "angler lids": angler_lids, "angler tail": angler_tail, "angler lure": angler_lure, "story rug": story_rug, "storyteller": storyteller, **{f"listener {i}": functools.partial(listener, i) for i in range(len(LISTENERS))},
    "submarine": submarine, "star flower": star_flower,
    **{f"onlooker {i}": functools.partial(onlooker, i) for i in range(len(STEPS))}, **{name: functools.partial(grown, name) for name in GROWS}, **{name: functools.partial(creeping, name) for name in CREEPS}}
SCENERY = {"angler light": lambda: lights.halo(1.6, "#ffc860", 0.5, LURE), "submarine window": submarine_window, "submarine light": submarine_light, **trench.few(MODELS, 256)}
BEYOND = [  # what else grows beyond the river, for a camera that sees farther than the game's: x, z, yaw, size
    ("violet mushroom", 33.6, 2.9, 0, 1.15), ("blue mushroom", 32.3, 1.2, 0, 1.1), ("garden bulbs", 35, -1.6, 0, 1.3), ("blue anemone", 31.4, -2.2, 0, 1.6), ("sea pen", 36.6, -6, 40, 1.2), ("green mushroom", 35.2, -8.4, 0, 1.2),
    ("pink anemone", 32.6, -9.6, 0, 1.5), ("green mushroom", 38.6, 12.0, 0, 1.4), ("sea pen", 32.4, 12.4, 40, 1.3), ("violet mushroom", 35.2, 13.1, 0, 1.3), ("blue anemone", 33.2, 10.6, 0, 1.4), ("step fan", 38.6, 5.6, 35, 1.2),
    ("garden bulbs", 41.6, 11.9, 0, 1.4), ("violet mushroom", 23.8, -16.4, 0, 1.2), ("blue mushroom", 25.8, -13.8, 0, 1.3), ("sea pen", 22.6, -13.6, 20, 1.2), ("garden bulbs", 15.6, -15, 0, 1.3), ("pink anemone", 13.8, -15.8, 0, 1.4),
    ("step fan", 7.4, -15.1, 35, 0.9), ("green mushroom", 14.8, -19, 0, 1.2), ("blue anemone", 2.6, -18.6, 0, 1.6), ("pink anemone", -8.2, -16, 0, 1.4), ("garden bulbs", -8.6, -19.4, 0, 1.2)]
ON_WATER = [("story rug", 0, 0, 0, 1), *BEYOND]
_blink = lambda t: (58 - 82 * np.interp(t, (0, 0.5, 0.56, 0.62, 0.72, 1), (0, 0, 1, 1, 0, 0)), 0, 0)  # the lids go down, stay for half a second, and up again
SWAY = [
    ("angler", 9, 0, _breath(np.zeros(3))), ("angler lids", 9, 0, _breath(EYES * (0, 1, 1) * FISH_SIZE, _blink)),
    ("angler tail", 9, 0, _breath(np.array((0, 0.97, 1.85)) * FISH_SIZE, lambda t: (0, 24 + 7 * math.sin(TAU * t), 0))),
    (("angler lure", "angler light"), 9, 0, _breath(STALK, lambda t: (2.5 * math.sin(TAU * (t - 0.2)), 0, 2.5 * math.sin(2 * TAU * t)))),
    ("storyteller", 6.5, 0.1, motion.swing(TELLER, turn=(1.5, 5, 2), rest=(0, TELLER_YAW, 0), late=0.25)),
    *[(f"listener {i}", 5 + 0.7 * i, 0.23 * i, motion.swing((x, SEA + 0.03, z), turn=(1.5, 5, 3), rest=(0, yaw, 0), late=0.25)) for i, (x, z, yaw, *_) in enumerate(LISTENERS)],
    (("submarine", "submarine window", "submarine light"), 9, 0, motion.swing(SUB, move=(0, 0.1, 0), turn=(2, 4, 2), rest=(-6, SUB_YAW, 0), late=0.25)),
    ("star flower", 7, 0.3, motion.swing(FLOWER, turn=(2, 0, 2.5), rest=(0, SUB_YAW, 0), late=0.25)),
    *[(f"onlooker {i}", 5.5 + 0.6 * i, 0.27 * i % 1, motion.swing((x, y, z), turn=(1.5, 6, 2), rest=(0, yaw, 0), late=0.25)) for i, (x, y, z, yaw, *_) in enumerate(STEPS)],
    *[(name, 5.5 + 0.35 * i, 0.3 * i % 1, motion.swing((x, y, z), turn=(2, 0, 2.5), rest=(0, yaw, 0), late=0.25)) for i, (name, (x, y, z, yaw, _)) in enumerate(GROWS.items())],
    *[(name, 31 + 6 * i, 0.5 * i, motion.swing((x, y, z), move=(0.12, 0, 0), turn=(0, 9, 0), rest=(0, yaw, 0), late=0.25)) for i, (name, (x, y, z, yaw, *_)) in enumerate(CREEPS.items())],
]
