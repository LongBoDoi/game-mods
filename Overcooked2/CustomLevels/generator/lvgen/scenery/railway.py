"""The railway side of Train Street Market and the guests in its middle, modelled with lvgen.clay: the track and its train, the houses whose doors
open right at the rails, the crossing, low tables with everybody round them. 1 unit = 1 m (a chef is about 1.3 m tall); fronts point to -z, as in market.py."""
import math
import random

import numpy as np

from lvgen.scenery import hills
from lvgen.scenery.citizens import LEGS, person, stool
from lvgen.clay import Clay, TAU, mix, rgb
from lvgen.scenery.market import box, globe, heap, lantern

OCHRE, ROSE, SAGE, CREAM = "#e9b44c", "#e3a798", "#bcd0a0", "#f3e6c6"  # walls
GREEN, BLUE, RED, BLOOM, LEAF, PAVING = "#3f7f6a", "#2f6fd0", "#d9342b", "#e23a8a", "#5a9c40", "#cbbda5"
IRON, TIMBER, BAMBOO, WHITE, STRAW = "#3c434b", "#9a6336", "#d8b878", "#f6f2e8", "#f0dfae"
round_ = lambda r, k, n, at=0.0: (r * math.cos(TAU * k / n + at), r * math.sin(TAU * k / n + at))  # x and z of the k-th of n places on a circle
unit = lambda v: np.asarray(v, float) / np.linalg.norm(v, axis=-1, keepdims=True)


def together(*parts):
    """Several models as one mesh, which saves draw calls: (function, x, y, z, yaw) each."""
    c = Clay()
    for make, *at, yaw in parts:
        c.put(make(), at, yaw)
    return c


# ---- people
def someone(mouth=False, beard=None, glasses=False, phones=None, towel=None, **look):
    """citizens.person, laughing, with a beard, with glasses, with headphones or a towel round the neck."""
    c, h = person(**look), LEGS[look.get("legs", "stand")][0] + 0.60
    if mouth:
        c.ball((0, h - 0.085, -0.158), (0.055, 0.036, 0.022), "#7d2420", 1).ball((0, h - 0.068, -0.170), (0.040, 0.011, 0.014), "#ffffff", 1)
    if beard:
        c.ball((0, h - 0.17, -0.13), (0.08, 0.13, 0.05), beard, 2)
    for s in (-1, 1) if glasses else ():
        c.tube([(0.072 * s + 0.045 * math.cos(a), h + 0.012 + 0.045 * math.sin(a), -0.185) for a in np.linspace(0, TAU, 9)], 0.009, "#4a3a2c", 3, cap=False)
    if phones:
        c.tube([(0.205 * math.cos(a), h + 0.02 + 0.215 * math.sin(a), 0.02) for a in np.linspace(0, math.pi, 7)], 0.02, phones, 4)
        for s in (-1, 1):
            c.ball((0.195 * s, h, 0.0), (0.04, 0.07, 0.07), phones, 1)
    if towel:
        c.tube([(0.135 * math.cos(a), h - 0.19 - 0.02 * math.sin(a), 0.115 * math.sin(a)) for a in np.linspace(0, TAU, 11)], 0.038, towel, 5, cap=False)
    return c


sitter = lambda **look: someone(**{"legs": "sit", **look})


def seat(c, r, yaw, who, colour=BLUE, size=1.0, shift=0.0):
    """Someone on a stool r from the middle who looks at it: yaw 0 is the north side, 90 east. shift: along the table's edge. size: a child is smaller."""
    a = math.radians(yaw)
    x, z = r * math.sin(a) + shift * math.cos(a), r * math.cos(a) - shift * math.sin(a)
    return c.put(stool(colour), (x, 0, z), yaw).put(who, (x, 0.25 * (1 - size), z), yaw, scale=size)


def cone_hat(colour=STRAW):
    return Clay().lathe([(0.0, 0.05), (0.37, 0.0), (0.38, 0.015), (0.20, 0.17), (0.02, 0.31), (0, 0.31)], ["#b7995e", "#c9ab6c", colour, mix(colour, "#ffffff", 0.15), colour], 16)


# ---- things on and round a table
def table(w=0.8, d=0.66, h=0.40, colour=TIMBER, boards=3):
    """Boards along x on four legs."""
    c = Clay()
    for i in range(boards):
        box(c, (0, h - 0.045, (i - (boards - 1) / 2) * d / boards), (w, 0.045, d / boards - 0.012), mix(colour, "#ffffff", 0.08 + 0.08 * (i % 2)))
    for i in range(4):
        box(c, ((w / 2 - 0.05) * (-1) ** i, 0, (d / 2 - 0.05) * (-1) ** (i // 2)), (0.055, h - 0.045, 0.055), mix(colour, "#20100a", 0.25))
    return c


def round_table(r=0.40, h=0.40, colour="#e9eef0", cloth=None):
    c = Clay().lathe([(0.02, h - 0.045), (r * 0.96, h - 0.045), (r, h - 0.02), (r * 0.97, h), (0, h)], colour, 18, gloss=0.35)
    for k in range(3):
        (x, z), (u, v) = round_(r * 0.45, k, 3, 0.5), round_(r * 0.72, k, 3, 0.5)
        c.tube([(x, h - 0.03, z), (u, 0, v)], 0.024, IRON, 5)
    if cloth:
        c.lathe([(r * 1.10, h - 0.20), (r * 1.03, h - 0.005), (r, h + 0.006), (0, h + 0.006)], [cloth, cloth, mix(cloth, "#ffffff", 0.25)], 28, wobble=lambda a, q, y: (q * (1 + 0.035 * math.sin(7 * a) * (y < h - 0.1)), y))
    return c


def bowl(r=0.11, soup="#e6b05e", bits=("#7fbf4a", "#9a5236", RED), noodles="#fbf0d2"):
    """Noodle soup."""
    c = Clay().lathe([(r * 0.45, 0), (r * 0.92, r * 0.5), (r, r * 0.85), (r * 0.88, r * 0.82), (0, r * 0.72)], [WHITE, "#4f86c6", "#ffffff", soup], 12, gloss=0.4)
    c.ball((0, r * 0.74, 0), (r * 0.6, r * 0.2, r * 0.5), noodles, 1)
    for k in range(6):
        x, z = round_(r * 0.55, k, 6)
        c.ball((x, r * 0.86, z), (r * 0.26, r * 0.10, r * 0.17), bits[k % len(bits)], 1, yaw=40 * k)
    return c


def steam(c, x, y, z, n=4, r=0.045):
    for k in range(n):
        c.ball((x + 0.03 * math.sin(2 * k), y + 0.065 * k, z + 0.025 * math.cos(3 * k)), r * (1 - 0.17 * k), "#fbfaf6", 1)
    return c


def glass(drink="#c8782a", straw=None, h=0.14, r=0.04):
    c = Clay().lathe([(r * 0.8, 0), (r, h), (r * 0.88, h), (0, h * 0.86)], [drink, "#eef4f6", mix(drink, "#ffffff", 0.45)], 8, gloss=0.6)
    return c.tube([(0, h * 0.8, 0), (r * 0.9, h * 1.65, 0)], 0.010, straw, 3) if straw else c


def plate(food, r=0.12, n=7, size=0.03, high=1.0, colour=WHITE):
    """n pieces of food on a plate; food: their colours, by turns."""
    c = Clay().lathe([(r * 0.6, 0), (r, 0.025), (r * 0.9, 0.025), (0, 0.014)], [colour, colour, mix(colour, "#8a7a68", 0.12)], 12, gloss=0.4)
    for k in range(n):
        q, a = r * 0.70 * math.sqrt((k + 0.35) / n), 2.4 * k
        c.ball((q * math.cos(a), 0.018 + size * high * (1.1 - q / r), q * math.sin(a)), (size * 1.3, size * 0.85, size), food[k % len(food)], 1, yaw=50 * k)
    return c


def sticks(c, x, y, z, yaw=0, colour="#8a5a30"):
    """A pair of chopsticks."""
    a = math.radians(yaw)
    for o in (-0.012, 0.012):
        p = np.array([(x + o * math.sin(a), y, z + o * math.cos(a))] * 2)
        c.tube(p + [(-0.10 * math.cos(a), 0.0, 0.10 * math.sin(a)), (0.10 * math.cos(a), 0.0, -0.10 * math.sin(a))], 0.007, colour, 3)
    return c


def bottle(colour="#c8302a", cap="#f2b632", h=0.17, r=0.03):
    return Clay().lathe([(r, 0), (r, h * 0.6), (r * 0.45, h * 0.8), (r * 0.45, h * 0.84), (r * 0.5, h), (0, h)], [colour, colour, colour, cap, cap], 8, gloss=0.5)


def teapot(colour="#8a4a2c", r=0.075):
    c = Clay().lathe([(r * 0.6, 0), (r, r * 0.7), (r * 0.85, r * 1.25), (r * 0.4, r * 1.5), (0, r * 1.55)], colour, 10, gloss=0.5).ball((0, r * 1.7, 0), r * 0.2, colour, 1)
    return c.tube([(r * 0.8, r * 0.6, 0), (r * 1.5, r * 0.9, 0), (r * 1.8, r * 1.4, 0)], [r * 0.28, r * 0.2, r * 0.15], colour, 5).tube([(-r * 0.7, r * 1.2, 0), (-r * 1.5, r * 1.1, 0), (-r * 0.85, r * 0.4, 0)], r * 0.13, colour, 4)


def kettle(r=0.10):
    c = Clay().lathe([(r * 0.95, 0), (r, r * 0.5), (r * 0.8, r * 1.1), (r * 0.35, r * 1.35), (0, r * 1.4)], "#b9c0c7", 12, gloss=0.8).ball((0, r * 1.5, 0), r * 0.17, "#2a2a2e", 1)
    c.tube([(r * 0.8, r * 0.5, 0), (r * 1.5, r * 0.9, 0), (r * 1.8, r * 1.35, 0)], [r * 0.25, r * 0.17, r * 0.13], "#a5adb5", 5)
    return c.tube([(-r * 0.75, r * 1.05, 0), (-r * 0.5, r * 2.1, 0), (r * 0.5, r * 2.1, 0), (r * 0.75, r * 1.05, 0)], r * 0.09, "#3a3a3e", 4)


def bag(colour=RED, r=0.15):
    """A school bag that leans against something at its back."""
    c = Clay().ball((0, r * 1.05, 0), (r, r * 1.15, r * 0.6), colour, 2, box=0.6).ball((0, r * 0.75, -r * 0.5), (r * 0.7, r * 0.5, r * 0.3), mix(colour, "#ffffff", 0.25), 1, box=0.6)
    return c.tube([(-r * 0.4, r * 1.9, r * 0.2), (0, r * 2.35, r * 0.2), (r * 0.4, r * 1.9, r * 0.2)], r * 0.09, mix(colour, "#000000", 0.4), 4)


# ---- plants
def pot(r=0.14, h=None, colour="#b8683c"):
    h, rim = h or r * 1.4, mix(colour, "#ffffff", 0.18)
    return Clay().lathe([(r * 0.68, 0), (r * 0.98, h * 0.86), (r * 1.1, h * 0.86), (r * 1.1, h), (r * 0.92, h), (0, h * 0.92)], [colour, colour, rim, rim, "#5a4030"], 12, gloss=0.25)


def plant(kind="bush", r=0.14, colour="#b8683c", seed=0):
    """A potted plant: "bush", "leaves" (long ones) or a bush in flower: the colour of its flowers."""
    c, rnd, h = pot(r, None, colour), random.Random(seed), r * 1.4
    if kind == "leaves":
        for i in range(8):
            c.leaf((0, h * 0.9, 0), r * rnd.uniform(2.1, 3.0), r * 0.85, mix(LEAF, "#b9e068", rnd.random() * 0.7), yaw=i * 45 + rnd.uniform(-12, 12), pitch=-rnd.uniform(32, 76), curl=0.35, n=2)
        return c
    for i in range(4):
        x, z = round_(r * 0.55 * (i > 0), i, 3)
        c.ball((x, h + r * (0.55 + 0.4 * (i == 0)), z), r * rnd.uniform(0.75, 1.0), mix(LEAF, "#a9dc58", rnd.random() * 0.45), 2, 0.14, seed * 5 + i)
    for i in range(0 if kind == "bush" else 11):
        q, a = r * 1.15 * math.sqrt((i + 0.4) / 11), 2.4 * i
        c.ball((q * math.cos(a), h + r * (1.75 - 0.95 * (q / r / 1.15) ** 2), q * math.sin(a)), r * 0.24, mix(kind, "#ffffff", rnd.random() * 0.3), 1)
    return c


# ---- animals, looking to -z
def dog(coat="#d99a4e", chest="#fbeedd"):
    """It lies, head up."""
    c = Clay().ball((0, 0.12, 0.10), (0.135, 0.12, 0.25), coat, 2).ball((0, 0.15, -0.10), (0.11, 0.12, 0.12), chest, 2)
    c.ball((0, 0.27, -0.19), (0.105, 0.10, 0.115), coat, 2).ball((0, 0.24, -0.29), (0.055, 0.045, 0.07), chest, 1).ball((0, 0.26, -0.36), 0.022, "#2a2020", 1)
    for s in (-1, 1):
        c.tube([(0.08 * s, 0.07, -0.08), (0.085 * s, 0.04, -0.34)], [0.045, 0.04], coat, 5).ball((0.105 * s, 0.29, -0.15), (0.03, 0.085, 0.05), mix(coat, "#3a2010", 0.4), 1, roll=18 * s)
        c.ball((0.045 * s, 0.30, -0.28), 0.018, "#1d1a1a", 1)
    return c.tube([(0, 0.10, 0.33), (0.10, 0.06, 0.43), (0.20, 0.05, 0.40)], [0.035, 0.03, 0.02], coat, 5)


def cat(coat="#e9a04a", belly="#fff3e2"):
    """It sits."""
    c = Clay().ball((0, 0.11, 0.02), (0.085, 0.12, 0.10), coat, 2).ball((0, 0.10, -0.06), (0.05, 0.08, 0.045), belly, 1)
    c.ball((0, 0.26, -0.03), (0.08, 0.072, 0.072), coat, 2).ball((0, 0.24, -0.09), (0.035, 0.025, 0.02), belly, 1)
    for s in (-1, 1):
        c.tube([(0.045 * s, 0.30, -0.02), (0.062 * s, 0.375, -0.02)], [0.034, 0.002], mix(coat, "#3a2010", 0.25), 4).ball((0.032 * s, 0.275, -0.095), 0.012, "#1d1a1a", 1)
        c.ball((0.04 * s, 0.02, -0.09), (0.025, 0.02, 0.035), belly, 1)
    return c.tube([(0, 0.04, 0.10), (0.11, 0.03, 0.13), (0.16, 0.04, 0.02)], [0.026, 0.024, 0.018], coat, 5)


def asleep(coat="#e9a04a"):
    """A cat curled up."""
    dark = mix(coat, "#3a2010", 0.25)
    c = Clay().ball((0, 0.07, 0), (0.12, 0.08, 0.17), coat, 2).ball((0.03, 0.10, -0.16), 0.07, coat, 2).tube([(0, 0.05, 0.16), (-0.13, 0.04, 0.08), (-0.15, 0.04, -0.08)], [0.03, 0.028, 0.02], dark, 5)
    for s in (-1, 1):
        c.tube([(0.03 + 0.04 * s, 0.14, -0.15), (0.03 + 0.055 * s, 0.20, -0.15)], [0.028, 0.002], dark, 4)
    return c


# ---- the guests in the middle: a table with everything on it and round it, at most 2.3 x 2.3 m and 1.3 m high
def family():
    """Father, mother and a girl with noodle soups, the baby in a high chair."""
    c = table(1.0, 0.74, 0.40, "#a8683a")
    seat(c, 0.80, -90, sitter(shirt="#4f8a4a", trousers="#8a7650", arms="hold", left="reach", glasses=True).put(bowl(0.09), (0.04, 0.44, -0.33)), RED)
    seat(c, 0.66, -22, sitter(shirt="#ee7d5a", trousers="#5a4a7a", hair="tail", arms="hold", left="reach"), RED, shift=0.12)
    seat(c, 0.66, 180, sitter(shirt="#f2c230", trousers="#3f7fa8", hair="bob", arms="hold"), BLUE, 0.74, shift=0.22)
    x, z = 0.82, 0.02  # the high chair
    for i in range(4):
        c.tube([(x + 0.17 * (-1) ** i, 0, z + 0.17 * (-1) ** (i // 2)), (x + 0.12 * (-1) ** i, 0.42, z + 0.12 * (-1) ** (i // 2))], 0.022, "#d8a860", 5)
    box(c, (x, 0.40, z), (0.32, 0.04, 0.32), "#f0c463")
    box(c, (x + 0.15, 0.44, z), (0.04, 0.34, 0.30), "#f0c463")
    box(c, (x - 0.20, 0.53, z), (0.18, 0.03, 0.36), "#fbf6ea")
    c.put(sitter(shirt="#8fd0e8", trousers="#f6f2e8", hair_colour="#5a3a28", arms="wave", left="hold", mouth=True), (x + 0.02, 0.30, z), 90, scale=0.56)
    c.put(bowl(0.055, "#f2d9a0", ("#f2a03a", "#7fbf4a")), (x - 0.21, 0.56, z + 0.02))
    for x, z in ((-0.08, 0.16), (-0.12, -0.19)):
        c.put(bowl(0.105), (x, 0.40, z), 40)
        sticks(c, x + 0.17, 0.41, z + 0.02, 75)
    c.put(plate(("#6fb53c", "#8fce5a", "#5a9c40", RED), 0.12, 8, 0.04), (0.20, 0.40, 0.18)).put(plate(("#d9932e", "#e8ab48"), 0.11, 6, 0.035), (0.30, 0.40, -0.10))
    for x, z, what in ((0.09, -0.02, bottle()), (0.02, 0.05, bottle("#3a2418", "#d9342b")), (-0.33, -0.22, glass()), (-0.36, 0.22, glass()), (0.36, 0.26, glass("#f4a52e", RED))):
        c.put(what, (x, 0.40, z))
    return c.put(bag("#e2559a", 0.13), (-0.42, 0, -0.62), 160)


def chess():
    """Two old men over a game of co tuong, a third who watches, their tea and a bird in its cage."""
    c = table(0.66, 0.74, 0.40, "#7a4a2a", 2)
    box(c, (0, 0.40, 0), (0.54, 0.035, 0.62), "#e8c27c")
    for i in range(5):
        box(c, (0, 0.435, (i - 2) * 0.13), (0.46, 0.003, 0.012), "#a8743c")
        if i % 2 == 0:
            box(c, ((i - 2) * 0.10, 0.435, 0), (0.012, 0.003, 0.54), "#a8743c")
    for k, (i, j) in enumerate(((-2, -2), (-2, 0), (-2, 2), (-1, -1), (-1, 1), (0, 1), (0, -2), (2, -2), (2, 0), (2, 2), (1, -1), (1, 0), (1, 2))):
        colour = RED if k < 7 else "#26433a"
        c.lathe([(0.040, 0.437), (0.042, 0.465), (0.024, 0.468), (0, 0.468)], ["#d9a860", "#fbeecb", colour], 9, at=(i * 0.10, 0, j * 0.13))
    seat(c, 0.76, -90, sitter(shirt="#d5e2e6", trousers="#6a6052", hair_colour="#f2efe8", beard="#f7f4ee", arms="lap", left="reach"), "#8a5a34")
    seat(c, 0.76, 90, sitter(shirt="#c98a5a", trousers="#4a4a58", hair="none", glasses=True, arms="chin", left="lap", band="#f3e6c6"), "#8a5a34")
    c.put(someone(shirt="#6f8f5a", trousers="#5a4a3a", hat=("cap", "#a9a08c"), hair_colour="#c9c4ba", arms="hips", left="chin"), (0.10, 0, 0.72), -6)
    c.put(stool(RED), (-0.40, 0, -0.68)).lathe([(0.15, 0.25), (0.16, 0.27), (0, 0.26)], "#c9a05a", 12, at=(-0.40, 0, -0.68)).put(teapot(), (-0.43, 0.27, -0.66), 200)
    for x, z in ((-0.32, -0.74), (-0.31, -0.62)):
        c.lathe([(0.018, 0), (0.028, 0.045), (0, 0.035)], [WHITE, "#b98a3a"], 8, at=(x, 0.27, z))
    c.put(cage(), (0.50, 0.44, -0.62))
    box(c, (0.50, 0, -0.62), (0.30, 0.05, 0.30), TIMBER)
    return c


def cage(r=0.13):
    """A bird in its bamboo cage; its hook is at y = 0."""
    c = Clay().lathe([(r * 0.9, -0.40), (r * 1.05, -0.38), (r * 1.05, -0.34), (0, -0.35)], "#a8743c", 12).lathe([(r * 0.62, -0.115), (r * 0.66, -0.10), (0.0, -0.045)], "#a8743c", 10)
    for k in range(8):
        x, z = round_(r, k, 8)
        c.tube([(x, -0.35, z), (x, -0.18, z), (x * 0.62, -0.10, z * 0.62)], 0.011, "#c9954f", 3, cap=False)
    c.tube([(0, -0.05, 0), (0, 0.0, 0)], 0.009, IRON, 3).ball((0, -0.25, 0.0), (0.038, 0.042, 0.06), "#f7cf3a", 1).ball((0, -0.205, -0.04), 0.03, "#f7cf3a", 1).ball((0, -0.205, -0.075), 0.012, "#e8622f", 1)
    return c


def students():
    """Four of them with iced tea and snacks, laughing; a guitar and school bags on the ground."""
    c = round_table(0.42, 0.40, "#4fb0a8")
    seat(c, 0.76, -82, sitter(shirt="#ffffff", trousers="#2f3f6a", phones=RED, arms="hold", left="wave", mouth=True).put(glass("#e08a2c", RED), (-0.36, 0.90, -0.07)), BLUE)
    seat(c, 0.74, -6, sitter(shirt="#ffffff", dress=("long", "#ffffff"), trousers="#ffffff", hair="bob", arms="mouth", left="hold", mouth=True), RED)
    seat(c, 0.76, 80, sitter(shirt="#f29a3a", trousers="#5a6b8a", hat=("cap", "#3f7fd0"), arms="reach", left="lap", mouth=True), BLUE)
    seat(c, 0.76, 176, sitter(shirt="#7fa6d6", trousers="#2f3f6a", hair="bun", arms="hold"), RED, 0.94, shift=-0.16)
    box(c, (0.17, 0.48, -0.47), (0.09, 0.014, 0.15), "#2a2a2e")  # her telephone
    box(c, (0.17, 0.495, -0.47), (0.075, 0.002, 0.125), "#bfe6ff")
    for k, (x, z) in enumerate(((-0.26, 0.10), (0.02, 0.29), (0.27, 0.12), (0.10, -0.28))):
        c.put(glass(("#d9822b", "#e89a3a")[k % 2], (RED, WHITE, "#2f9a4a", "#f2c230")[k]), (x, 0.40, z), 70 * k)
    c.lathe([(0.09, 0.40), (0.13, 0.46), (0.115, 0.46), (0, 0.42)], [RED, RED, "#f7efe0"], 10, at=(-0.07, 0, -0.03))  # chips
    for k in range(11):
        a = 2.4 * k
        box(c, (-0.07 + 0.055 * math.cos(a), 0.44 + 0.01 * (k % 3), -0.03 + 0.055 * math.sin(a)), (0.022, 0.10, 0.022), "#f7c93a", yaw=40 * k, pitch=30 * math.cos(3 * k), roll=30 * math.sin(2 * k))
    c.put(plate(("#4a3a30", "#6a5a4a", "#3a2c24"), 0.11, 12, 0.018, 1.2), (0.17, 0.40, 0.0)).put(plate(("#c9702a", "#e09a45"), 0.10, 6, 0.032), (-0.14, 0.40, -0.25))
    c.put(guitar(), (-0.70, 0.03, -0.70), 62)
    return c.put(bag(RED, 0.14), (0.62, 0, -0.52), -40).put(bag("#f2b632", 0.14), (0.66, 0, 0.62), 40)


def guitar():
    """It lies on its back, the neck towards -z."""
    c = Clay().ball((0, 0.02, 0.24), (0.17, 0.05, 0.15), "#d9954a", 2, gloss=0.5).ball((0, 0.02, 0.06), (0.13, 0.05, 0.12), "#d9954a", 2, gloss=0.5).ball((0, 0.052, 0.13), (0.055, 0.02, 0.055), "#4a2c1a", 1)
    box(c, (0, 0.045, -0.20), (0.045, 0.03, 0.44), "#5a3420")
    box(c, (0, 0.04, -0.46), (0.075, 0.03, 0.12), "#8a5230")
    return box(c, (0, 0.06, 0.28), (0.12, 0.015, 0.03), "#5a3420")


def cake():
    c = Clay().lathe([(0.17, 0), (0.18, 0.012), (0, 0.012)], "#ffffff", 14).lathe([(0.14, 0.012), (0.145, 0.05), (0.14, 0.06), (0.145, 0.10), (0.13, 0.115), (0, 0.115)], ["#f9d9df", "#c9723a", "#f9d9df", "#fff4ea", "#fff4ea"], 14)
    for k in range(7):
        x, z = round_(0.10 * (k < 6), k, 6)
        c.ball((x, 0.135 + 0.01 * (k == 6), z), (0.026, 0.028, 0.026), "#e02a34", 1)
    for x, z in ((0.045, 0.03), (-0.045, 0.02), (0.0, -0.05)):
        c.tube([(x, 0.11, z), (x, 0.21, z)], 0.010, "#6fb0dc", 4).ball((x, 0.228, z), (0.012, 0.02, 0.012), "#ffb52e", 1)
    return c


def couple():
    """She is given a rose, and there is cake; their dog looks out from under the table."""
    c = round_table(0.36, 0.40, cloth="#f7c6cf")
    seat(c, 0.74, -90, sitter(shirt="#5f9fd8", trousers="#cdb98f", hair_colour="#5a3a28", arms="hold", left="reach"), "#f4efe4")
    seat(c, 0.74, 90, sitter(shirt="#d8304a", dress="#d8304a", trousers="#e8b48a", hair="tail", hair_colour="#3a2420", arms="chin", left="hold", mouth=True), "#f4efe4")
    c.tube([(-0.30, 0.47, -0.12), (-0.22, 0.60, -0.10)], 0.008, "#4f8a3a", 3).ball((-0.21, 0.625, -0.10), (0.042, 0.038, 0.042), "#e02a34", 1).leaf((-0.27, 0.52, -0.11), 0.08, 0.04, LEAF, yaw=60, pitch=-20, n=2)
    c.put(cake(), (0.0, 0.41, 0.05), scale=1.05)
    for x, z, drink, straw in ((-0.24, 0.12, "#f79a2a", RED), (0.24, 0.14, "#f07aa8", "#ffffff")):
        c.put(glass(drink, straw, 0.19, 0.045), (x, 0.41, z), 90)
    c.put(plate(("#fff4ea", "#f9d9df", "#e02a34"), 0.09, 4, 0.034), (0.23, 0.41, -0.10), 60).put(plate(("#fff4ea", "#f9d9df", "#e02a34"), 0.09, 4, 0.034), (-0.03, 0.41, -0.22))
    c.put(dog(), (0.10, 0, -0.36), -14)
    box(c, (-0.52, 0, -0.56), (0.26, 0.20, 0.26), "#8f6fc4", yaw=20)  # a present
    for yaw in (20, 110):
        box(c, (-0.52, 0.001, -0.56), (0.27, 0.205, 0.05), "#f7d24a", yaw=yaw)
    for s in (-1, 1):
        c.ball((-0.52 + 0.05 * s, 0.235, -0.56), (0.055, 0.035, 0.03), "#f7d24a", 1, yaw=20)
    for k, (x, z, colour, y) in enumerate(((0.60, 0.50, "#f0567f", 1.14), (0.80, 0.42, "#ffd24a", 0.98))):  # balloons on her stool
        c.tube([(0.74, 0.20, 0.10), (x + 0.03, 0.6, z - 0.1), (x, y - 0.13, z)], 0.006, "#ffffff", 3).ball((x, y, z), (0.12, 0.14, 0.12), colour, 2, gloss=0.6)
    return c


def porters():
    """Three men from the market with big bowls; their hats, a carrying pole and its baskets beside them."""
    c = table(1.06, 0.58, 0.40, "#b98a5a")
    big = lambda: bowl(0.145, "#d98a3a", ("#7fbf4a", "#8a4a30", "#f2c230"))
    seat(c, 0.86, -90, sitter(shirt="#8a5f3c", trousers="#4a4a52", towel="#f0e6d2", arms="mouth").put(big(), (0, 0.66, -0.31), pitch=-28), RED)
    seat(c, 0.60, -4, sitter(shirt="#5f7f4a", trousers="#4a3a30", towel="#e8553a", arms="mouth", left="hold"), RED)
    seat(c, 0.86, 90, sitter(shirt="#4a6a9a", trousers="#5a5048", towel="#f0e6d2", arms="hips", left="reach", mouth=True), RED)
    for x, z in ((-0.02, 0.05), (0.33, -0.04)):
        c.put(big(), (x, 0.40, z), 30)
    sticks(c, 0.30, 0.42, 0.18, 20)
    c.tube([(0.09, 0.70, 0.36), (0.06, 0.53, 0.20)], 0.008, "#8a5a30", 3)
    for x, z, what in ((-0.30, 0.16, glass("#b9c94a")), (0.12, -0.19, glass("#b9c94a")), (0.20, 0.17, glass("#b9c94a")), (-0.24, -0.17, plate(("#d9a45c", "#c98a42"), 0.09, 8, 0.024)), (-0.06, -0.20, bottle("#3a2418", "#d9342b"))):
        c.put(what, (x, 0.40, z))
    c.tube([(-0.92, 0.05, -0.60), (0.0, 0.07, -0.56), (0.90, 0.05, -0.62)], 0.026, "#c9954f", 5)
    for x, kind in ((-0.62, "cabbage"), (0.66, "orange")):
        c.lathe([(0.17, 0.0), (0.24, 0.17), (0.26, 0.17), (0.23, 0.12), (0, 0.11)], [BAMBOO, "#b9853f", "#a87a3a", "#a87a3a"], 12, at=(x, 0, -0.76))
        c.put(heap(kind, 0.33, 0.33, 2, 3), (x, 0.10, -0.76), scale=0.95)
    return c.put(cone_hat(), (0.02, 0.02, -0.72)).put(cone_hat("#e9d092"), (0.62, 0.30, 0.50), 20, 32).put(cone_hat(), (-0.62, 0.02, 0.50), 0, 0)


def half_melon(r=0.15):
    c = Clay().lathe([(r * 0.3, 0), (r * 0.85, r * 0.4), (r, r * 0.9), (r * 0.9, r * 0.92), (0, r * 0.92)], ["#2c6b2f", "#4f9440", "#eef7d0", "#e8423a"], 14, gloss=0.4)
    for k in range(7):
        x, z = round_(r * 0.55 * (k > 0), k, 6)
        c.ball((x, r * 0.93, z), (0.010, 0.006, 0.014), "#2a1a18", 0, yaw=60 * k)
    return c


def grandmother():
    """She peels a mandarin for her two grandchildren, over a tray of fruit; the cat waits."""
    c = Clay()
    for k in range(3):
        x, z = round_(0.30, k, 3, 0.4)
        c.tube([(x * 0.7, 0.30, z * 0.7), (x, 0, z)], 0.028, "#8a5f2d", 5)
    c.lathe([(0.40, 0.29), (0.50, 0.35), (0.52, 0.35), (0.48, 0.32), (0, 0.315)], ["#c99a56", "#e3bd79", "#b98a4a", "#dcb878"], 20)
    for what, x, z, size in ((half_melon(), -0.20, 0.06, 1.0), ("dragonfruit", 0.20, 0.22, 0.95), ("dragonfruit", 0.33, 0.06, 0.95), ("orange", 0.02, 0.27, 0.85), ("orange", -0.12, 0.33, 0.85), ("mango", 0.10, -0.13, 0.9), ("mango", 0.24, -0.16, 0.9), ("orange", 0.12, 0.08, 0.85), ("banana", -0.04, -0.28, 1.0),
                             ("lime", -0.33, -0.13, 1.0), ("lime", -0.24, -0.23, 1.0), ("lime", -0.36, 0.0, 0.9), ("mango", 0.36, -0.10, 0.9)):
        c.put(what if isinstance(what, Clay) else hills.GOODS[what][0](), (x, 0.32 + (0.06 if what == "banana" else 0), z), 70 * x, scale=size)
    seat(c, 0.82, 4, sitter(shirt="#8a4a7a", dress="#5a3a5f", trousers="#5a3a5f", hair="bun", hair_colour="#efece4", glasses=True, arms="hold", left="reach"), "#a8743c")
    c.ball((0.0, 0.47, 0.46), 0.045, "#ff9320", 1)
    seat(c, 0.80, -78, sitter(shirt="#4fb0dc", trousers="#e8a53a", hat=("cap", RED), arms="hold", left="wave", mouth=True), RED, 0.72)
    seat(c, 0.80, 98, sitter(shirt="#ffd24a", dress="#f0708f", trousers="#e8b48a", hair="bob", arms="reach", left="mouth"), BLUE, 0.66)
    for k in range(4):  # the boy's pinwheel
        c.leaf((-0.80, 0.80, -0.10), 0.16, 0.11, (RED, "#f7d24a", "#3f9ed0", "#6dbb45")[k], yaw=20 + 90 * k, pitch=-20, curl=0.3, n=2)
    c.tube([(-0.79, 0.62, -0.10), (-0.80, 0.80, -0.10)], 0.010, "#8a5a30", 3).ball((-0.80, 0.82, -0.10), 0.022, "#ffffff", 1)
    return c.put(cat(), (0.16, 0, -0.66), 165)


def parasol(r=1.0, h=1.9, colours=("#f3e6c6", "#e8704a"), tilt=7):
    """A big sunshade over a round table with two friends and their coconuts."""
    c, top, n, a = round_table(0.40, 0.40, "#f0c463"), Clay(), 16, np.linspace(0, TAU, 17)
    rings = ((0.0, 0.0), (0.38, -0.05), (0.74, -0.16), (1.0, -0.30), (0.985, -0.39))  # share of r, metres below the top
    for lift, shade in ((0.0, 0.0), (-0.012, 0.35)):  # the cloth from above and from below
        pts = np.array([[(q * r * math.cos(t), y + lift - 0.035 * (k == 4) * (i % 2), q * r * math.sin(t)) for k, (q, y) in enumerate(rings)] for i, t in enumerate(a)])
        nor = np.array([[(0.35 * q * math.cos(t), 1 - 0.2 * q, 0.35 * q * math.sin(t)) for q, _ in rings] for t in a]) * (1 if not shade else -1)
        top.grid(pts, np.array([[mix(colours[i // 2 % 2], "#3a2010", shade)] * 4 for i in range(n)]), normals=nor)
    top.ball((0, 0.02, 0), (0.05, 0.05, 0.05), colours[1], 1)
    c.put(top, (0, h - 0.05, 0), 30, tilt).tube([(0, 0, 0), (0, h - 0.08, 0)], 0.028, "#f6f2e8", 6).lathe([(0.20, 0), (0.18, 0.07), (0, 0.08)], "#8f8a80", 10)
    seat(c, 0.72, 150, sitter(shirt="#f6f2e8", trousers="#c9563a", hair="tail", arms="hold"), BLUE)
    seat(c, 0.72, 215, sitter(shirt="#3f9a8c", trousers="#3a3f5a", hair_colour="#4a3024", arms="reach", left="lap"), RED)
    for x, z in ((0.13, -0.24), (-0.20, -0.22)):  # green coconuts to drink from
        c.put(globe(0.075, lambda u, v: "#8fc04a" if v < 0.8 else "#fbf6e6", 9, 5, (1, 1.1, 1)), (x, 0.40, z)).tube([(x, 0.53, z), (x + 0.05, 0.64, z + 0.02)], 0.011, RED, 3)
    return c.put(plate(("#f9d24a", "#f28a3a", "#e8423a"), 0.10, 7, 0.028), (0.0, 0.40, 0.10))


def jar(colour, lid=RED, r=0.065, h=0.17):
    """A glass jar of sweets."""
    return Clay().lathe([(r * 0.9, 0), (r, h * 0.12), (r, h * 0.72), (r * 0.75, h * 0.84), (r * 0.8, h * 0.84), (r * 0.8, h), (0, h)], [mix(colour, "#ffffff", 0.3), colour, "#dfeaec", lid, lid, lid], 10, gloss=0.7)


def tea_stall():
    """A woman behind her little counter: kettle, jars of sweets, glasses, a box of ice, and somebody who waits for his tea."""
    c = Clay()
    box(c, (0, 0, -0.10), (1.30, 0.46, 0.46), "#8a5a34")
    for i in range(4):
        box(c, (-0.48 + 0.32 * i, 0.04, -0.335), (0.27, 0.36, 0.02), "#b07a48")
    box(c, (0, 0.46, -0.10), (1.42, 0.045, 0.58), "#c9925a")
    for k, (colour, lid) in enumerate((("#f2a03a", RED), ("#e8607a", "#3f7fd0"), ("#7a4a2a", "#f2b632"), ("#8fc04a", RED))):
        c.put(jar(colour, lid), (-0.60 + 0.155 * k, 0.505, 0.06))
    c.lathe([(0.17, 0.505), (0.19, 0.53), (0, 0.515)], ["#a9b2ba", "#ccd3d9"], 14, at=(-0.36, 0, -0.20))
    for k in range(6):
        x, z = round_(0.105 * (k > 0), k, 5)
        c.put(glass(("#d98a32", "#f1f6f7", "#f1f6f7")[k % 3], None, 0.10, 0.036), (-0.36 + x, 0.52, -0.20 + z))
    c.lathe([(0.12, 0.505), (0.13, 0.60), (0.09, 0.61), (0, 0.60)], ["#c2553f", "#7a3020", "#f28a2a"], 10, at=(0.32, 0, -0.06)).put(kettle(0.115), (0.32, 0.61, -0.06), 150)
    steam(c, 0.13, 0.84, -0.17, 3, 0.05)
    c.put(plate(("#f0c463", "#d9932e"), 0.10, 7, 0.03), (0.08, 0.505, -0.24)).put(hills.GOODS["banana"][0](), (0.58, 0.56, -0.18), 30, scale=0.8)
    c.put(someone(shirt="#c2407a", trousers="#2d2a35", hat=STRAW, arms="reach", left="hold"), (0.02, -0.10, 0.50))
    box(c, (0.86, 0, 0.34), (0.42, 0.32, 0.32), "#3f86c9")  # the box of ice
    box(c, (0.86, 0.32, 0.34), (0.45, 0.06, 0.35), "#f6f2e8")
    for k in range(4):  # stools for more guests, one in the other
        c.put(stool((BLUE, RED)[k % 2]), (-0.92, 0.075 * k, 0.40), 12 * k)
    return seat(c, 0.80, 206, sitter(shirt="#e9e2d0", trousers="#5f6b4a", hair_colour="#8d867c", arms="lap", left="hold").put(glass("#d98a32"), (-0.02, 0.46, -0.31)), RED)


def kumquat():
    """The little orange tree of the New Year in a blue and white pot."""
    c, rnd = pot(0.27, 0.38, "#f1f3f4"), random.Random(4)
    c.lathe([(0.225, 0.10), (0.262, 0.24)], "#3f6fb5", 12).lathe([(0.300, 0.33), (0.303, 0.37)], "#3f6fb5", 12)
    c.tube([(0, 0.34, 0), (0.02, 0.62, 0)], [0.045, 0.03], "#7a5a3a", 6)
    for y, r, n in ((0.60, 0.33, 6), (0.82, 0.25, 5), (1.02, 0.0, 1)):
        for k in range(n):
            x, z = round_(r * 0.72, k, n, y * 3)
            c.ball((x, y, z), 0.20 if n > 1 else 0.19, mix("#3f8a3c", "#7cbc48", rnd.random() * 0.7), 2, 0.16, k + n)
    for k in range(46):
        y = 0.50 + 0.70 * (k + 0.5) / 46
        r = 0.46 * math.sqrt(max(0.02, 1 - ((y - 0.62) / 0.62) ** 2)) * rnd.uniform(0.93, 1.0)
        c.ball((r * math.cos(2.4 * k), y, r * math.sin(2.4 * k)), rnd.uniform(0.036, 0.046), ("#ff9320", "#ffae2e", "#f57f17")[k % 3], 1)
    return c


def bougainvillea(seed=0, tones=("#e23a8a", "#f0609f", "#d02a7a", "#f58ab8")):
    """In a big earthen jar, leaning over its rim."""
    c, rnd = Clay().lathe([(0.20, 0), (0.33, 0.20), (0.34, 0.34), (0.25, 0.47), (0.28, 0.51), (0.22, 0.51), (0, 0.46)], ["#a85a34", "#b8683c", "#b8683c", "#c87a4a", "#c87a4a", "#5a4030"], 14, gloss=0.35), random.Random(seed)
    c.tube([(0, 0.46, 0), (0.05, 0.70, 0.02), (0.0, 0.90, 0)], [0.05, 0.04, 0.03], "#7a5a42", 6)
    for k in range(7):
        a, out = 0.9 * k + rnd.uniform(-0.2, 0.2), rnd.uniform(0.38, 0.52)
        tip = np.array((out * math.cos(a), rnd.uniform(0.62, 0.88), out * math.sin(a)))
        c.tube([(0, 0.80, 0), tip * (0.5, 0, 0.5) + (0, 1.02, 0), tip], [0.022, 0.016, 0.008], "#7a5a42", 4)
        for t in (0.45, 0.75, 1.05):
            q = tip * (t, 0, t) + (0, 1.0 - 0.32 * t * t, 0)
            c.ball(q, rnd.uniform(0.11, 0.16), tones[(k + int(9 * t)) % 4], 2, 0.2, 7 * k + int(9 * t))
        c.leaf(tip * (0.8, 0, 0.8) + (0, 0.80, 0), 0.24, 0.13, LEAF, yaw=90 - math.degrees(a), pitch=-20, curl=0.4, n=2)
    return c.ball((0, 1.06, 0), (0.19, 0.13, 0.19), tones[1], 2, 0.2, seed)


def fountain(r=0.80):
    """An old stone fountain: water falls from the bowl into the basin, where lotus and gold fish live."""
    stone, light, dark = "#b3ad9f", "#c9c3b4", "#8f897c"
    c = Clay().lathe([(r, -0.02), (r, 0.10), (r * 0.94, 0.12), (r * 0.94, 0.30), (r, 0.32), (r, 0.39), (r * 0.80, 0.39), (r * 0.80, 0.27)], [dark, stone, stone, stone, light, light, dark], 8)
    c.lathe([(r * 0.82, 0.29), (0, 0.29)], "#4f9fc0", 8, gloss=0.8)
    c.lathe([(0.15, 0.28), (0.17, 0.36), (0.09, 0.42), (0.075, 0.62), (0.12, 0.70), (0.30, 0.78), (0.33, 0.84), (0.29, 0.84), (0.26, 0.80)], [stone, light, stone, stone, stone, light, light, dark], 14)
    c.lathe([(0.27, 0.815), (0, 0.815)], "#7cc4dc", 14, gloss=0.8).lathe([(0.06, 0.80), (0.07, 0.90), (0.04, 0.98), (0.06, 1.02), (0, 1.07)], [stone, light, stone, light], 10)
    for k in range(4):  # the water
        (x, z), (u, v), (p, q) = round_(0.31, k, 4, 0.4), round_(0.40, k, 4, 0.4), round_(0.44, k, 4, 0.4)
        c.tube([(x, 0.85, z), (u, 0.76, v), (p, 0.30, q)], [0.035, 0.030, 0.045], "#cdeaf4", 6, gloss=0.8)
        c.lathe([(0.105, 0.293), (0.085, 0.312), (0, 0.300)], "#e6f6fb", 9, at=(p, 0, q))
    for k in range(5):  # carp and lotus
        x, z = round_(0.55, k, 5, 1.0)
        if k % 2:
            c.ball((x, 0.295, z), (0.035, 0.016, 0.095), ("#f0702a", "#fff1de")[k // 2], 1, yaw=50 * k, gloss=0.6)
        else:
            c.lathe([(0.10, 0.302), (0, 0.300)], "#4f9a4a", 9, at=(x, 0, z)).lathe([(0.065, 0.306), (0, 0.304)], "#6fb85a", 9, at=(x + 0.10, 0, z + 0.05))
            for i in range(6):
                c.leaf((x, 0.30, z), 0.085, 0.05, "#f5a3c4", "#ffe3ee", yaw=60 * i, pitch=-38, n=2)
            c.ball((x, 0.33, z), 0.02, "#f7c93a", 1)
    return c


def waiter():
    """He carries a tray with two steaming bowls."""
    c = someone(shirt="#fbf8f0", trousers="#2f3446", dress="#a83a30", legs="walk", arms="push", hat=("cap", "#a83a30"))
    c.lathe([(0.24, 0.665), (0.265, 0.69), (0.25, 0.69), (0, 0.675)], ["#5a3420", "#8a5a34", "#a8743c"], 16, at=(0, 0, -0.52), squash=0.78)
    for s in (-1, 1):
        steam(c.put(bowl(0.10), (0.115 * s, 0.68, -0.52), 60 * s), 0.115 * s, 0.80, -0.52, 4, 0.04)
    return c


# ---- the narrow houses along the rails: the front at z = 0, a storey is 2 m
def window(c, x, y, w, h, z=0.0, frame=CREAM, shutter=GREEN, pane="#38525e", bars=0, turn=0, ajar=22, cross=True):
    """A window or a door in a wall at z, its lower edge at y; the shutters stand open beside it. turn: for a wall that looks another way."""
    s = Clay()
    box(s, (x, y, z - 0.005), (w, h, 0.01), pane)
    if cross:
        box(s, (x, y + h * 0.58, z - 0.012), (w, 0.035, 0.012), frame)
        box(s, (x, y, z - 0.012), (0.035, h, 0.012), frame)
    for e in (-1, 1):
        box(s, (x + e * (w / 2 + 0.03), y, z - 0.03), (0.06, h, 0.06), frame)
        if shutter:
            leaf = box(Clay(), (e * w / 4, 0, 0), (w / 2, h, 0.03), shutter)
            for k in range(3):
                box(leaf, (e * w / 4, h * (0.08 + 0.31 * k), -0.018), (w / 2 - 0.08, h * 0.22, 0.012), mix(shutter, "#ffffff", 0.2))
            s.put(leaf, (x + e * (w / 2 + 0.05), y, z - 0.05), e * ajar)
    box(s, (x, y + h, z - 0.035), (w + 0.16, 0.07, 0.07), frame)
    if y > 0.1:
        box(s, (x, y - 0.05, z - 0.045), (w + 0.18, 0.05, 0.09), frame)
    for k in range(bars):
        box(s, (x + w * ((k + 0.5) / bars - 0.5), y, z - 0.03), (0.022, h, 0.022), "#5b666c")
    return c.put(s, yaw=turn)


door = lambda c, x, w=0.78, leaf=GREEN, ajar=62, **k: window(c, x, 0.0, w, 1.50, shutter=leaf, pane="#4a342a", ajar=ajar, cross=False, **k)


def shell(w, wall, h=4.0, d=3.6, recess=None, back="#7a5238", band=CREAM):
    """The walls of a house, with a darker foot and a moulding at each floor. recess: (x, width) of an open shop front."""
    c = Clay()
    if recess:
        x, ww, deep, top = *recess, 0.45, 1.58
        box(c, (0, top, d / 2), (w, h - top, d), wall)
        box(c, (0, -0.2, (d + deep) / 2), (w, top + 0.2, d - deep), wall)
        box(c, (x, -0.2, deep - 0.01), (ww, top + 0.2, 0.02), back)
        for a, b in ((-w / 2, x - ww / 2), (x + ww / 2, w / 2)):
            box(c, ((a + b) / 2, -0.2, deep / 2), (b - a, top + 0.2, deep), wall)
            box(c, ((a + b) / 2, 0, -0.01), (b - a, 0.30, 0.03), mix(wall, "#7a6248", 0.45))
        box(c, (x, -0.2, deep / 2), (ww, 0.19, deep), "#b9ab94")
    else:
        box(c, (0, -0.2, d / 2), (w, h + 0.2, d), wall)
        box(c, (0, 0, -0.01), (w, 0.30, 0.03), mix(wall, "#7a6248", 0.45))
    box(c, (0, 1.86, -0.03), (w, 0.09, 0.08), band)
    return box(c, (0, h - 0.07, -0.05), (w, 0.13, 0.12), band)


def balcony(c, y, w, d=0.40, x=0.0, rail="#5b6f6c", high=0.46):
    box(c, (x, y - 0.09, -d / 2), (w, 0.09, d), "#d9ceb6")
    for s in (-1, 1):
        box(c, (x + s * (w / 2 - 0.02), y + high, -d / 2), (0.04, 0.04, d), rail)
        box(c, (x + s * (w / 2 - 0.02), y, -d / 2), (0.03, high, 0.03), rail)
        box(c, (x + s * w * 0.36, y - 0.24, -0.09), (0.08, 0.16, 0.18), "#c9bda4")
    box(c, (x, y + high, -d + 0.02), (w, 0.04, 0.04), rail)
    n = round(w / 0.27)
    for i in range(n + 1):
        box(c, (x - w / 2 + 0.02 + i * (w - 0.04) / n, y, -d + 0.02), (0.04, high, 0.03), rail)
    return c


def tiles(c, w, d, y, h, wall, seed=0, z=0.0, rows=5):
    """A gable roof of old tiles, its ridge along x: eaves at height y, the ridge h above. wall: the colour of the gables."""
    rnd, cols, run = random.Random(seed), round(w / 0.32), d / 2
    up = unit((0, run, h))
    for s in (-1, 1):
        for k in range(rows):
            (z0, y0), (z1, y1) = ((s * run * t, y + h * (1 - t)) for t in (k / rows, (k + 1) / rows))
            for i in range(cols):
                a, b, tone = -w / 2 + w * i / cols, -w / 2 + w * (i + 1) / cols, mix("#a94a33", "#cb7050", rnd.uniform(0.1, 0.75))
                q = [(a, y0 + 0.02, z + z0), (b, y0 + 0.02, z + z0), (b, y1 + 0.08, z + z1), (a, y1 + 0.08, z + z1)]
                c.add([[q[0], q[1], q[2]], [q[0], q[2], q[3]]], np.tile(up * (1, 1, s), (2, 3, 1)), tone)
            box(c, (0, y1 + 0.005, z + z1), (w, 0.075, 0.012), "#7d3a28")
        x = s * (w / 2 - 0.05)
        c.add([[(x, y, z - run), (x, y, z + run), (x, y + h, z)]], np.tile((s, 0, 0), (1, 3, 1)), wall)
    return box(c, (0, y + h - 0.02, z), (w + 0.10, 0.14, 0.22), "#8f4531")


def tin(c, w, z0, z1, y0, y1, colour="#7f97a3", n=9):
    """Corrugated sheet that falls from z1 to the front."""
    up = unit((0, z1 - z0, y0 - y1))
    for i in range(n):
        a, b, tone = -w / 2 + w * i / n, -w / 2 + w * (i + 1) / n, mix(colour, "#ffffff", 0.13 * (i % 2))
        q = [(a, y1, z1), (b, y1, z1), (b, y0, z0), (a, y0, z0)]
        c.add([[q[0], q[1], q[2]], [q[0], q[2], q[3]]], np.tile(up, (2, 3, 1)), tone, 0.3)
        box(c, ((a + b) / 2, y0 - 0.05, z0), (b - a, 0.05, 0.02), mix(tone, "#2a2a2a", 0.35))
    return c


def awning(c, x, w, y=1.72, d=0.46, colours=("#f3e6c6", GREEN), n=5):
    """Canvas over a shop front, in a few broad stripes."""
    for i in range(n):
        a, b, tone = x - w / 2 + w * i / n, x - w / 2 + w * (i + 1) / n, colours[i % 2]
        q = [(a, y, -0.02), (b, y, -0.02), (b, y - 0.20, -d), (a, y - 0.20, -d)]
        c.add([[q[0], q[1], q[2]], [q[0], q[2], q[3]]], np.tile((0, 0.92, -0.40), (2, 3, 1)), tone)
        box(c, ((a + b) / 2, y - 0.31, -d), (b - a, 0.115, 0.012), mix(tone, "#6a4a30", 0.12))
    return c


def laundry(c, a, b, seed=0, n=5):
    """Shirts, trousers and towels on a line between two points."""
    a, b, rnd = np.array(a, float), np.array(b, float), random.Random(seed)
    yaw = -math.degrees(math.atan2(b[2] - a[2], b[0] - a[0]))
    c.tube([a, (a + b) / 2 - (0, 0.05, 0), b], 0.009, "#f3eee2", 3, cap=False)
    for i in range(n):
        t, one = (i + 0.5) / n, Clay()
        colour = ("#ffffff", "#6fb0dc", "#f0a0b4", "#f7d24a", "#e8684a", "#8fc4a8", "#5f6fb0")[(i * 3 + seed) % 7]
        if (i + seed) % 3 == 0:  # a shirt
            box(one, (0, -0.32, 0), (0.24, 0.31, 0.03), colour)
            for s in (-1, 1):
                box(one, (0.155 * s, -0.17, 0), (0.12, 0.14, 0.03), colour, roll=24 * s)
        elif (i + seed) % 3 == 1:  # a towel
            box(one, (0, -0.36, 0), (0.22, 0.36, 0.02), colour)
            box(one, (0, -0.31, 0), (0.224, 0.05, 0.026), mix(colour, "#ffffff", 0.6) if colour != "#ffffff" else "#e8684a")
        else:  # trousers
            box(one, (0, -0.12, 0), (0.22, 0.12, 0.03), colour)
            for s in (-1, 1):
                box(one, (0.06 * s, -0.42, 0), (0.095, 0.31, 0.03), colour)
        c.put(one, a + (b - a) * t - (0, 0.2 * t * (1 - t), 0), yaw + rnd.uniform(-5, 5), rnd.uniform(-9, 3))
    return c


def lanterns(colours=(RED, "#f7a51e", RED), gap=0.85):
    """They hang in a row along x from y = 0."""
    c = Clay()
    for k, colour in enumerate(colours):
        x = (k - (len(colours) - 1) / 2) * gap
        c.put(lantern(0.12, colour), (x, -0.32, 0)).tube([(x, -0.10, 0), (x, 0, 0)], 0.010, IRON, 3)
    return c


def cascade(c, x, y, z, n=9, seed=0, tones=("#e23a8a", "#f0609f", "#d02a7a")):
    """Bougainvillea that hangs over a rail or a wall."""
    rnd = random.Random(seed)
    for i in range(n):
        t = i / (n - 1)
        c.ball((x + rnd.uniform(-0.28, 0.28), y + 0.10 - 0.62 * t, z - 0.10 * math.sin(math.pi * t) + rnd.uniform(-0.03, 0.03)), rnd.uniform(0.09, 0.15) * (1.1 - 0.45 * t), tones[i % 3] if i % 4 else LEAF, 2, 0.2, seed * 11 + i)
    return c


def tank(c, x, y, z, r=0.30, w=0.95):
    """A steel water tank on its frame, as on every roof of the city."""
    for s in (-1, 1):
        box(c, (x + s * w * 0.32, y, z), (0.05, 0.30, 0.5), "#6a6f75")
    return c.put(Clay().lathe([(0, 0), (r * 0.75, 0.02), (r, 0.10), (r, w * 0.36), (r * 1.03, w * 0.40), (r, w * 0.44), (r, w - 0.10), (r * 0.75, w - 0.02), (0, w)], ["#b4bec6", "#b4bec6", "#ccd5dc", "#9aa5ae", "#9aa5ae", "#ccd5dc", "#b4bec6", "#b4bec6"], 12, gloss=0.8), (x + w / 2, y + 0.28 + r, z), roll=90)


def terrace(c, w, d, y, colour, floor="#c2b49c"):
    """A flat roof with a low wall."""
    box(c, (0, y, d / 2), (w - 0.1, 0.04, d - 0.1), floor)
    box(c, (0, y, 0.06), (w, 0.34, 0.12), colour)
    for s in (-1, 1):
        box(c, (s * (w / 2 - 0.06), y, d / 2), (0.12, 0.34, d), colour)
    return box(c, (0, y + 0.34, 0.05), (w + 0.02, 0.05, 0.18), CREAM)


def yellow_house(corner=False):
    """Green shutters, a balcony with bougainvillea, an old tiled roof. corner: with windows and a creeper on its side to +x too."""
    w = 2.8
    c = shell(w, OCHRE, 3.9)
    if corner:
        for x, y in ((0.9, 0.7), (2.6, 0.7), (0.9, 2.3), (2.6, 2.3)):
            window(c, x, y, 0.56, 0.86, -w / 2, turn=-90)
        for k in range(9):
            c.ball((w / 2 + 0.02, 0.2 + 0.32 * k, 1.75 + 0.16 * math.sin(1.7 * k)), (0.07, 0.22, 0.22), (LEAF, "#74b34c", LEAF, BLOOM)[k % 4], 2, 0.2, k)
    door(c, -0.72)
    window(c, 0.66, 0.66, 0.62, 0.72, bars=4)
    box(c, (0.66, 0.42, -0.13), (0.80, 0.16, 0.20), "#9a6336")
    for k in range(6):
        c.ball((0.34 + 0.13 * k, 0.62 + 0.03 * (k % 2), -0.14), 0.075, (LEAF, "#ffd24a", "#ff7a4a")[k % 3], 1)
    c.tube([(-0.10, 1.62, 0), (-0.10, 1.66, -0.16)], 0.014, IRON, 4).put(lantern(0.105), (-0.10, 1.43, -0.17))
    for x in (-0.66, 0.66):
        window(c, x, 1.98, 0.56, 1.22, ajar=14)
    balcony(c, 1.98, 2.7)
    c.put(plant("leaves", 0.10, seed=1), (-1.16, 1.98, -0.20)).put(plant("#ffffff", 0.09, "#3f6fb5", 2), (0.0, 1.98, -0.20))
    cascade(c, 1.02, 2.40, -0.40, 10, 3)
    return tiles(c, w + 0.1, 4.3, 3.88, 0.95, OCHRE, 1, 1.8)


def cafe_house():
    """A coffee house: guests on the balcony who wait for the train, plants on the roof."""
    w = 3.2
    c = shell(w, SAGE, 4.0, recess=(-0.25, 2.3))
    for k in range(3):  # the counter and what is on it and behind it
        box(c, (-0.95 + 0.42 * k, 0, 0.22), (0.40, 0.56, 0.36), ("#a56c3c", "#b57d48")[k % 2])
    box(c, (-0.53, 0.56, 0.20), (1.36, 0.05, 0.44), "#e9d6ae")
    c.put(kettle(0.08), (-0.98, 0.61, 0.20), 20).put(jar("#6a4028", "#f2b632", 0.05, 0.14), (-0.74, 0.61, 0.14)).put(jar("#c98a42", RED, 0.05, 0.14), (-0.60, 0.61, 0.22))
    for k in range(4):
        c.put(glass(("#5a3420", "#fbf3df")[k % 2], None, 0.09, 0.035), (-0.38 + 0.11 * k, 0.61, 0.16))
    box(c, (-0.5, 0.92, 0.42), (1.5, 0.04, 0.10), "#d9b27c")
    for k in range(7):
        c.lathe([(0.04, 0), (0.05, 0.09), (0, 0.09)], (RED, "#f7efe0", "#4fb0a8", "#f2b632")[k % 4], 8, at=(-1.1 + 0.2 * k, 0.96, 0.40))
    box(c, (0.56, 0, 0.43), (0.52, 1.4, 0.03), "#3a2a22")  # the way in
    awning(c, -0.25, 2.5)
    box(c, (1.25, 0.34, -0.05), (0.42, 0.60, 0.05), "#2c3a36")  # a board with a cup drawn on it
    box(c, (1.25, 0.30, -0.06), (0.48, 0.04, 0.08), TIMBER)
    c.ball((1.25, 0.70, -0.08), (0.085, 0.065, 0.008), "#f6f2e8", 1).ball((1.35, 0.71, -0.08), (0.03, 0.035, 0.006), "#f6f2e8", 1)
    for k in range(3):
        box(c, (1.25, 0.40 + 0.07 * k, -0.08), (0.26 - 0.05 * k, 0.018, 0.008), ("#f7d24a", "#f6f2e8", "#f0a0b4")[k])
    for x in (-0.95, 0.0, 0.95):
        window(c, x, 1.98, 0.62, 1.22, shutter="#b5794a", ajar=10)
    balcony(c, 1.98, 3.1, 0.46, rail="#8a5f3c")
    c.put(round_table(0.17, 0.42, "#f6f2e8"), (0.15, 1.98, -0.22)).put(glass("#5a3420", RED), (0.15, 2.40, -0.24))
    c.put(sitter(shirt="#e8684a", hair="bob", arms="mouth", left="lap", legs="tuck"), (-0.30, 2.06, -0.16), -34)
    c.put(sitter(shirt="#f6f2e8", trousers="#6a7f5a", hat=("cap", "#e9e2d0"), arms="reach", left="hold", legs="tuck"), (0.62, 2.06, -0.16), 28)
    c.put(plant("leaves", 0.11, "#3f6fb5", 4), (-1.30, 1.98, -0.22)).put(plant("#ffd24a", 0.10, seed=5), (1.32, 1.98, -0.22))
    terrace(c, w, 3.6, 3.98, SAGE)
    tank(c, 0.80, 4.0, 2.4)
    for k in range(5):
        c.put(plant(("bush", BLOOM, "leaves", "#ff9a3a", "bush")[k], 0.15, ("#b8683c", "#3f6fb5")[k % 2], k), (-1.25 + 0.52 * k, 4.0, 0.36))
    return c.put(plant("leaves", 0.20, seed=8), (-1.1, 4.0, 1.5)).put(table(0.7, 0.5, 0.36), (-0.35, 4.0, 1.6)).put(stool(RED), (-0.35, 4.0, 1.12)).put(stool(BLUE), (0.25, 4.0, 1.65))


def laundry_house():
    """The narrow one: a line for the washing along the balcony, birds in their cages below it, a tin roof."""
    w, sky = 2.4, "#4f8fb8"
    c = shell(w, ROSE, 3.7)
    door(c, -0.58, 0.72, sky)
    window(c, 0.56, 0.62, 0.64, 0.72, shutter=sky, bars=4)
    for x in (-0.55, 0.55):
        window(c, x, 1.98, 0.52, 1.10, shutter=sky, ajar=12)
    balcony(c, 1.98, 2.3, rail="#7a8f98")
    for s in (-1, 1):
        c.tube([(1.10 * s, 2.44, -0.38), (1.10 * s, 2.98, -0.40)], 0.014, "#7a8f98", 4)
    for x, y in ((-0.02, 1.88), (1.0, 1.88)):
        c.put(cage(0.12), (x, y, -0.32))
    c.put(plant("#ff7a4a", 0.10, seed=7), (0.0, 1.98, -0.18))
    for k in range(2):  # electricity meters
        box(c, (0.02, 1.10 + 0.20 * k, -0.05), (0.13, 0.17, 0.10), "#b9c0c4")
    c.tube([(0.02, 1.47, -0.05), (0.02, 1.86, -0.05)], 0.016, "#4a4f55", 3)
    tin(c, w + 0.16, -0.45, 3.6, 3.74, 4.45)
    box(c, (0, 3.7, 3.5), (w, 0.72, 0.12), ROSE)
    for s in (-1, 1):  # what the slope leaves open at the sides
        c.add([[(s * w / 2, 3.68, 0), (s * w / 2, 3.68, 3.6), (s * w / 2, 4.42, 3.6)]], np.tile((s, 0, 0), (1, 3, 1)), ROSE)
    return c


def hat_house():
    """A shop for conical hats, baskets and brooms; upstairs an old woman and her cat look out."""
    w, wood = 2.8, "#9a5f38"
    c = shell(w, CREAM, 3.8, recess=(0.0, 2.2), back="#8a6544", band="#d9a45c")
    box(c, (0, 0, 0.20), (2.1, 0.34, 0.40), "#b57d48")
    for k in range(4):
        for j in range(3 + k % 2):
            c.put(cone_hat((STRAW, "#e9d092")[k % 2]), (-0.80 + 0.53 * k, 0.34 + 0.065 * j, 0.06), 40 * j, scale=0.66)
    awning(c, 0, 2.4, colours=("#d9584a", "#f3e6c6"), n=5)
    for s in (-1, 1):
        c.put(hills.basket(Clay(), None, (0, 0, 0)), (1.22 * s, 0, -0.14), scale=(0.9, 0.8, 0.9))
        for k in range(3):
            c.tube([(1.18 * s + 0.05 * k, 0.12, -0.12), (1.20 * s + 0.07 * (k - 1), 1.05, -0.05)], 0.012, "#a87a3a", 4).ball((1.20 * s + 0.07 * (k - 1), 1.10, -0.05), (0.05, 0.13, 0.035), ("#d9b46a", "#c99a4c")[k % 2], 1)
    for x in (-0.86, 0.0, 0.86):
        window(c, x, 2.32, 0.56, 0.86, shutter=wood, frame="#c98a5a", ajar=26 if x else 14)
    c.put(someone(shirt="#7a5a9a", hair="bun", hair_colour="#efece4", arms="lap"), (0.0, 1.72, 0.06), -20)
    c.put(cat("#5a5550", "#ffffff"), (0.86, 2.33, -0.04), 30).put(plant("#e23a8a", 0.085, seed=4), (-0.86, 2.32, -0.08))
    tiles(c, w + 0.1, 4.2, 3.78, 0.85, CREAM, 4, 1.8)
    c.tube([(0.7, 4.3, 1.4), (0.7, 5.25, 1.4)], 0.02, "#6a6f75", 4)  # an aerial
    for k in range(3):
        c.tube([(0.7 - 0.26 + 0.05 * k, 5.2 - 0.14 * k, 1.4), (0.7 + 0.26 - 0.05 * k, 5.2 - 0.14 * k, 1.4)], 0.013, "#8f969c", 3)
    return c


def brick_house():
    """Bare brick: a folding gate with a motorbike behind it, a cage of plants upstairs, sheets on the roof."""
    w, brick, iron = 3.0, "#c27a55", "#3f8f94"
    c = shell(w, brick, 3.8, recess=(-0.35, 1.9), back="#5f5148", band="#d9cdb4")
    for k in range(9):  # courses of darker brick
        box(c, (0.62 + 0.2 * (k % 2), 0.42 + 0.36 * k, -0.004), (0.42, 0.10, 0.012), mix(brick, "#7a3f2a", 0.25))
        box(c, (-1.05 + 0.35 * (k % 3), 2.02 + 0.19 * k, -0.004), (0.36, 0.09, 0.012), mix(brick, "#ffe0c0", 0.18))
    for k in range(6):  # the gate, pushed half open
        box(c, (-1.26 + 0.125 * k, 0, -0.02 - 0.05 * (k % 2)), (0.10, 1.56, 0.03), mix(iron, "#ffffff", 0.14 * (k % 2)))
    bike = Clay().put(hills.wheel(0.21), (0, 0.23, -0.40)).put(hills.wheel(0.21), (0, 0.23, 0.42)).ball((0, 0.42, -0.02), (0.11, 0.14, 0.30), "#3f7fd0", 2).ball((0, 0.58, 0.18), (0.12, 0.05, 0.28), "#2a2a2e", 1)
    bike.tube([(0, 0.25, -0.40), (0, 0.76, -0.30)], 0.04, "#3f7fd0", 5).tube([(-0.25, 0.80, -0.22), (0.25, 0.80, -0.22)], 0.02, "#8f939c", 4).ball((0, 0.70, -0.37), (0.07, 0.07, 0.05), "#fff3c4", 1)
    c.put(bike, (0.10, 0, 0.12), 62)
    window(c, 1.06, 0.70, 0.44, 0.66, shutter=None, frame="#e9dcc0", bars=3)
    for x in (-0.80, 0.80):
        window(c, x, 1.98, 0.62, 1.16, shutter="#5aa39a", ajar=8)
    balcony(c, 1.98, 2.9, 0.44, rail=iron)
    for k in range(5):
        c.put(plant(("leaves", "bush", "#ff7a4a", "leaves", "#ffd24a")[k], 0.115, ("#b8683c", "#8a9aa5")[k % 2], 20 + k), (-1.16 + 0.58 * k, 1.98, -0.22))
    terrace(c, w, 3.6, 3.78, mix(brick, "#ffffff", 0.08))
    for z in (0.75, 1.55):
        for x in (-1.25, 1.25):
            c.tube([(x, 3.8, z), (x, 4.72, z)], 0.022, "#8f969c", 4)
    laundry(c, (-1.25, 4.68, 0.75), (1.25, 4.68, 0.75), 1, 6)
    for k, colour in enumerate(("#ffffff", "#f7c6cf", "#bfe0ef")):
        box(c, (-0.82 + 0.82 * k, 3.98, 1.55), (0.72, 0.68, 0.02), colour, pitch=-4 + 3 * k)
    c.tube([(-1.25, 4.68, 1.55), (1.25, 4.68, 1.55)], 0.009, "#f3eee2", 3)
    return tank(c, 0.55, 3.8, 2.75)


# ---- life on the walkway: the wall at z = 0.6 behind them, the rails before them; nothing reaches further than z = -0.65
def rail_cafe():
    """Coffee at a tiny table; they have pulled in their feet, one takes a picture of the train."""
    c = round_table(0.27, 0.42, "#b5794a")
    seat(c, 0.52, -86, sitter(shirt="#3f7fa8", trousers="#8a7650", legs="tuck", arms="mouth", left="lap", hair_colour="#8a5a34"), RED)
    seat(c, 0.52, 86, sitter(shirt="#f0a0b4", dress="#f6f2e8", trousers="#e8b48a", hair="tail", legs="tuck", arms="hold", left="chin"), BLUE)
    seat(c, 0.50, 4, sitter(shirt="#f6f2e8", trousers="#4a5a7a", legs="tuck", arms="mouth", hat=("cap", "#e8a53a"), mouth=True), RED)
    box(c, (0.0, 0.67, 0.22), (0.17, 0.10, 0.06), "#2c3036")  # the camera
    c.tube([(0, 0.72, 0.19), (0, 0.72, 0.13)], 0.04, "#5b666c", 8)
    for x, z, what in ((-0.12, 0.04, glass("#4a2a1a", WHITE, 0.13)), (0.12, 0.05, glass("#6a4028", RED, 0.13)), (0.0, -0.13, glass("#f2d9a0", None, 0.09, 0.05))):
        c.put(what, (x, 0.42, z))
    return c.put(plate(("#4a3a30", "#8a5a34"), 0.075, 7, 0.016), (-0.13, 0.42, -0.12))


def fanner():
    """A woman with a fan of palm leaf; the stove stands at her left, to +x."""
    c = Clay().put(someone(shirt="#d8607a", trousers="#3a3540", hat=STRAW, legs="squat", arms="reach", left="lap"), (0, 0, 0), -78)
    return c.put(Clay().ball((0, 0, 0), (0.15, 0.012, 0.13), "#e3c886", 2).tube([(0, 0, 0.10), (0, 0, 0.24)], 0.014, "#8a5a30", 4), (0.54, 0.36, 0.04), -80, 0, 24)


def stove():
    """Sweetcorn and skewers over charcoal."""
    c = Clay()
    c.lathe([(0.20, 0), (0.25, 0.20), (0.26, 0.24), (0.21, 0.24), (0.19, 0.18), (0, 0.18)], ["#8a4a2c", "#b8683c", "#d08858", "#6a3420", "#ff7a2a"], 14, at=(0.32, 0, 0.12))
    for k in range(6):
        x, z = round_(0.12 * (k > 0), k, 5)
        c.ball((0.32 + x, 0.19, 0.12 + z), (0.05, 0.03, 0.045), ("#ffb03a", "#e8421e", "#4a2a24")[k % 3], 1)
    for k in range(5):  # the grate
        box(c, (0.32, 0.245, 0.12 + 0.085 * (k - 2)), (0.46, 0.012, 0.014), IRON)
    for k in range(3):
        c.tube([(0.16, 0.29, 0.02 + 0.10 * k), (0.28, 0.285, 0.02 + 0.10 * k), (0.40, 0.29, 0.02 + 0.10 * k)], [0.030, 0.042, 0.016], ("#f7c93a", "#e8a02a", "#f2b632")[k], 7)
    for k in range(3):
        c.tube([(0.47, 0.27, -0.08 + 0.16 * k), (0.47, 0.285, 0.10 + 0.16 * k)], 0.028, ("#a8502e", "#c26a34", "#8a3f28")[k], 5)
    steam(c, 0.34, 0.38, 0.12, 5, 0.06)
    c.lathe([(0.15, 0.0), (0.21, 0.17), (0.23, 0.17), (0.20, 0.12), (0, 0.11)], [BAMBOO, "#b9853f", "#a87a3a", "#a87a3a"], 12, at=(0.84, 0, 0.18))
    for k in range(7):  # corn that waits
        x, z = round_(0.09 * (k > 0), k, 6)
        c.tube([(0.84 + x, 0.13, 0.10 + z), (0.84 + x, 0.20, 0.30 + z)], [0.045, 0.022], ("#f7c93a", "#8fc04a")[k % 2], 6)
    return c.put(cat("#f3efe6", "#ffffff"), (0.52, 0, -0.38), 150)


def homework():
    """A child writes at a plastic stool; grandfather sits by in his cane chair with the newspaper."""
    c, cane = Clay(), "#c9954f"
    c.put(stool(BLUE, 0.34), (-0.42, 0, -0.12), scale=(1.25, 1, 1.25))
    for s in (-1, 1):
        box(c, (-0.42 + 0.068 * s, 0.342, -0.12), (0.13, 0.012, 0.19), "#fdfaf0", yaw=6)
    for k in range(3):
        box(c, (-0.49, 0.354, -0.17 + 0.05 * k), (0.09, 0.002, 0.010), "#6f8fc4")
    c.put(sitter(shirt="#ffffff", trousers="#2f4f8a", hair="bob", legs="tuck", arms="hold", left="chin"), (-0.42, 0.06, 0.32), 0, scale=0.70).put(stool(RED, 0.20), (-0.42, 0, 0.32), scale=0.9)
    c.tube([(-0.36, 0.38, -0.02), (-0.33, 0.50, 0.03)], 0.010, "#f2b632", 4)
    c.put(bag("#e2559a", 0.12), (-0.80, 0, 0.36), 10)
    for s in (-1, 1):  # the cane chair
        c.tube([(0.48 + 0.25 * s, 0, -0.10), (0.48 + 0.25 * s, 0.42, -0.10), (0.48 + 0.25 * s, 0.44, 0.32), (0.48 + 0.23 * s, 0.86, 0.46)], 0.026, cane, 5).tube([(0.48 + 0.23 * s, 0, 0.42), (0.48 + 0.23 * s, 0.44, 0.34)], 0.026, cane, 5)
    box(c, (0.48, 0.20, 0.12), (0.48, 0.05, 0.46), "#d9ab66")
    box(c, (0.48, 0.24, 0.34), (0.46, 0.58, 0.04), "#d9ab66", pitch=16)
    c.put(someone(shirt="#e9e2d0", trousers="#6f7a8a", hair_colour="#f2efe8", glasses=True, legs="sit", arms="hold", beard="#f7f4ee"), (0.48, 0, 0.14))
    for s in (-1, 1):  # the newspaper: grey lines, nothing to read
        box(c, (0.48 + 0.115 * s, 0.44, -0.20), (0.23, 0.30, 0.012), "#f3f0e6", yaw=16 * s, pitch=22)
        for k in range(3):
            box(c, (0.48 + 0.115 * s, 0.50 + 0.07 * k, -0.215 + 0.028 * k), (0.17, 0.018, 0.012), "#b9b5aa", yaw=16 * s, pitch=22)
    c.put(stool(RED, 0.22), (0.92, 0, -0.02)).put(teapot("#f1f3f4", 0.06), (0.90, 0.22, 0.0), 160)
    return c.lathe([(0.018, 0), (0.028, 0.045), (0, 0.035)], [WHITE, "#b98a3a"], 8, at=(0.96, 0.22, -0.08))


def hens():
    """Hens in a basket, a cock under a dome of bamboo, one that got out."""
    c = Clay().lathe([(0.25, 0), (0.34, 0.16), (0.36, 0.22), (0.33, 0.22), (0.30, 0.12), (0, 0.12)], [BAMBOO, "#c99a56", "#a87a3a", "#a87a3a", "#e0c98a"], 14, at=(-0.45, 0, 0.12))
    for x, z, yaw, coat in ((-0.56, 0.02, 40, "#c9682c"), (-0.32, 0.06, -30, "#f3ead8"), (-0.44, 0.28, 170, "#7a4a34")):
        c.put(hills.hen(coat), (x, 0.06, z), yaw)
    c.put(hills.hen("#b8402a"), (0.42, 0, 0.16), 60, scale=1.15)
    for k in range(9):
        x, z = round_(0.36, k, 9)
        c.tube([(0.42 + x, 0, 0.16 + z), (0.42 + x * 0.92, 0.30, 0.16 + z * 0.92), (0.42 + x * 0.35, 0.58, 0.16 + z * 0.35)], 0.014, "#c9954f", 3, cap=False)
    for r, y in ((0.36, 0.03), (0.33, 0.30), (0.13, 0.58)):
        c.tube([(0.42 + r * math.cos(a), y, 0.16 + r * math.sin(a)) for a in np.linspace(0, TAU, 13)], 0.018, "#a8743c", 4, cap=False)
    c.put(hills.hen("#f0e0c0", 2), (0.02, 0, -0.36), -70, scale=0.9)
    return c.put(plate(("#f2c230", "#e8a02a"), 0.10, 9, 0.016), (-0.26, 0, -0.38))


def racks():
    """Rice paper and chillies dry in the sun."""
    c = Clay()
    for x in (-0.62, 0.22):
        for s in (-1, 1):
            c.tube([(x + 0.36 * s, 0, 0.40), (x + 0.36 * s, 0.62, 0.42)], 0.022, "#8a5f2d", 4).tube([(x + 0.36 * s, 0, -0.42), (x + 0.36 * s, 0.24, -0.40)], 0.022, "#8a5f2d", 4)
        frame = Clay()
        for k in range(6):
            box(frame, (-0.375 + 0.15 * k, 0, 0), (0.028, 0.02, 0.92), "#c9954f")
        for k in range(5):
            box(frame, (0, 0.012, -0.42 + 0.21 * k), (0.80, 0.02, 0.028), "#d9ab66")
        for k in range(6):
            frame.lathe([(0.165, 0.045), (0, 0.05)], ("#f7eed8", "#efe2c4")[k % 2], 12, at=(-0.19 + 0.38 * (k % 2), 0, -0.30 + 0.30 * (k // 2)), gloss=0.3)
        c.put(frame, (x, 0.42, 0), 0, -23)
    c.lathe([(0.30, 0.20), (0.36, 0.26), (0.38, 0.26), (0.35, 0.225), (0, 0.22)], ["#c99a56", "#e3bd79", "#b98a4a", "#dcb878"], 18, at=(1.02, 0, 0.12)).put(stool(BLUE, 0.20), (1.02, 0, 0.12))
    rnd = random.Random(3)
    for k in range(34):  # chillies
        q, a = 0.30 * math.sqrt((k + 0.5) / 34), 2.4 * k
        c.ball((1.02 + q * math.cos(a), 0.25 + 0.03 * rnd.random() + 0.05 * (1 - q / 0.3), 0.12 + q * math.sin(a)), (0.060, 0.018, 0.020), ("#d9281e", "#e8402c", "#b81e18")[k % 3], 1, yaw=rnd.uniform(0, 180))
    return c


def bicycles():
    """Two of them against the wall, one with bread for sale."""
    c = Clay().put(bicycle("#d9553a"), (-0.20, 0, 0.36), 82, roll=-9).put(bicycle("#4f9fc0", False), (0.36, 0, 0.12), 97, roll=-7)
    c.lathe([(0.17, 0.56), (0.24, 0.76), (0.22, 0.76), (0, 0.70)], [BAMBOO, "#a87a3a", "#a87a3a"], 12, at=(-0.08, 0, 0.17))
    for k in range(7):
        c.ball((-0.08 + 0.11 * math.cos(2.4 * k) * (k > 0), 0.79, 0.17 + 0.09 * math.sin(2.4 * k)), (0.13, 0.05, 0.045), ("#e0a04a", "#d08a38")[k % 2], 1, yaw=50 * k, pitch=12)
    return c


def washing_up():
    """Bowls are washed in big tubs, right on the ground."""
    c = Clay()
    for x, z, r, colour in ((0.10, -0.12, 0.30, "#e2559a"), (0.70, 0.08, 0.27, "#3f86c9")):
        c.lathe([(r * 0.8, 0), (r, 0.18), (r * 1.05, 0.19), (r * 0.93, 0.18), (r * 0.9, 0.13)], colour, 14, at=(x, 0, z), gloss=0.5).lathe([(r * 0.92, 0.135), (0, 0.135)], "#a9d8e8", 14, at=(x, 0, z), gloss=0.7)
        for k in range(6):
            a, q = 2.4 * k, r * 0.55 * math.sqrt((k + 0.4) / 6)
            if colour == "#e2559a":
                c.ball((x + q * math.cos(a), 0.145, z + q * math.sin(a)), 0.065 - 0.005 * k, "#ffffff", 1)
            else:
                c.lathe([(0.05, 0.12), (0.10, 0.19), (0.085, 0.19), (0, 0.13)], [WHITE, "#4f86c6", "#ffffff"], 10, at=(x + q * math.cos(a), 0.01 * k, z + q * math.sin(a)))
    for k in range(5):
        c.lathe([(0.06, 0), (0.115, 0.07), (0.10, 0.07), (0, 0.02)], [WHITE, "#4f86c6", "#ffffff"], 12, at=(0.48, 0.045 * k, 0.40))
    c.put(someone(shirt="#f2b632", trousers="#4a3f5a", hair="bun", legs="squat", arms="hold", left="reach"), (-0.42, 0, 0.0), -74).put(stool(RED, 0.14), (-0.44, 0, 0.0))
    return c.put(plate((WHITE,), 0.09, 1, 0.01), (-0.14, 0.33, -0.06), 0, 50)


def pots(seed=0, n=5, w=1.9):
    """Plants along a wall."""
    c, rnd, kinds = Clay(), random.Random(seed), ("leaves", "#ff7a4a", "bush", BLOOM, "leaves", "#ffd24a", "#ffffff")
    for k in range(n):
        r = rnd.uniform(0.11, 0.17)
        c.put(plant(kinds[(k * 2 + seed) % 7], r, ("#b8683c", "#3f6fb5", "#8a9aa5", "#c9954f")[(k + seed) % 4], seed * 9 + k), ((k + 0.5) / n * w - w / 2, 0, 0.36 + rnd.uniform(-0.12, 0.06)))
    return c


# ---- the railway: x = 0 is the middle of the track, z runs as in the level
RAIL = 0.05  # the height of the rails' top
STREET = 10.25, 12.95  # where the street runs over the track, from south to north
SOUTH, NORTH = -22.0, 32.0
UP = (0.0, 1.0, 0.0)


def along(c, x, y, z0, z1, w, h, colour, gloss=0.1):
    """A long thin thing along z, in pieces: previews get the depth of very long triangles wrong."""
    n = math.ceil((z1 - z0) / 2.4)
    for i in range(n):
        box(c, (x, y, z0 + (i + 0.5) * (z1 - z0) / n), (w, h, (z1 - z0) / n), colour, gloss=gloss)
    return c


def track():
    """Gravel, concrete sleepers and two rails; planks where the street runs over them."""
    c, rnd = Clay(), random.Random(7)
    xs, zs = (-1.62, -1.32, -0.62, 0.62, 1.32, 1.62), np.arange(SOUTH, NORTH + 0.1, 1.8)
    pts = np.array([[(x, -0.06 if abs(x) < 1.5 else -0.15, z) for x in xs] for z in zs])
    col = np.array([[mix("#a39a8a", "#8f8677" if j == 2 else "#b3aa9a", 0.45 + 0.25 * math.sin(1.9 * i + 2.2 * j)) for j in range(5)] for i in range(len(zs) - 1)])
    c.grid(pts, col, 0.05, normals=np.tile(UP, (*pts.shape[:2], 1)))
    for z in np.arange(SOUTH + 0.6, NORTH, 1.2):
        if not STREET[0] - 0.3 < z < STREET[1] + 0.3:
            box(c, (0, -0.07, z), (1.96, 0.055, 0.40), "#b8ae9c")
    for x in (-0.5, 0.5):  # rust below, a bright line on top
        for w, y0, y1, colour in ((0.15, -0.03, 0.0, "#84705c"), (0.075, 0.0, 0.04, "#75655a"), (0.085, 0.036, RAIL, "#cfd0cc")):
            along(c, x, y0, SOUTH, NORTH, w, y1 - y0, colour, 0.5)
    z0, z1 = STREET
    for i in range(3):
        for x, w in ((-1.10, 1.02), (0, 0.84), (1.10, 1.02)):
            box(c, (x, -0.06, z0 + (i + 0.5) * (z1 - z0) / 3), (w, 0.10, (z1 - z0) / 3 - 0.025), mix("#94866f", "#ffffff", 0.05 * (i % 2)))
    for s in (-1, 1):  # up to the rails and down again
        low = -0.17 if s < 0 else -0.10  # the street's end in the east lies higher
        q = [(s * 1.6, 0.038, z0), (s * 1.6, 0.038, z1), (s * 2.3, low, z1), (s * 2.3, low, z0)]
        c.add([[q[0], q[1], q[2]], [q[0], q[2], q[3]]], np.tile((0.28 * s, 0.96, 0), (2, 3, 1)), "#7d7f84")
    for i in range(70):  # stones that have rolled down, weeds
        s, z, r = rnd.choice((-1, 1)), rnd.uniform(SOUTH, NORTH), rnd.uniform(0.05, 0.10)
        if not z0 - 0.4 < z < z1 + 0.4:
            c.ball((s * rnd.uniform(1.28, 1.60), -0.08, z), (r * 1.2, r * 0.8, r), rnd.choice(("#b7ae9f", "#9c9384", "#a9a191")), 1, 0.15, i)
    for i, z in enumerate((-9.4, -6.1, -3.2, 0.7, 3.4, 6.8, 9.2, 14.6)):
        hills.tuft(c, 1.66 * (-1) ** i, -0.10, z, rnd)
    return c


def slabs(c, x0, x1, z0, z1, y=-0.05, colour=PAVING, step=1.2):
    """A strip of pavement along z with a kerb towards the track: slabs, all alike."""
    along(c, (x0 + x1) / 2, -0.20, z0, z1, x1 - x0, 0.19 + y, mix(colour, "#8a7a5a", 0.22))
    n, near = round((z1 - z0) / step), x1 if abs(x1) < abs(x0) else x0
    for i in range(n):
        box(c, ((x0 + x1) / 2, y - 0.012, z0 + (i + 0.5) * (z1 - z0) / n), (x1 - x0 - 0.02, 0.012, (z1 - z0) / n - 0.03), colour)
    return along(c, near, -0.20, z0, z1, 0.13, 0.215 + y, "#b5ac9b")


def platforms():
    """The pavement between the kitchen and the track, the walkway of those who live behind it, the street's end in the east."""
    c = Clay()
    for z0, z1 in ((-20.95, STREET[0]), (STREET[1], 26.15)):
        slabs(c, -2.64, -1.74, z0, z1)
        slabs(c, 1.74, 4.2, z0, z1, -0.04, "#c6b8a0")
    for x, w, colour in ((-1.93, 0.07, "#cf5a48"), (-1.84, 0.05, "#f3eee2")):  # keep behind the line
        along(c, x, -0.05, -20.95, STREET[0], w, 0.025, colour)
    box(c, (8.3, -0.20, sum(STREET) / 2), (12.0, 0.10, STREET[1] - STREET[0]), "#70737b")
    c.put(asleep("#8f8a86"), (-2.30, -0.05, -4.7), 70)
    for z in (-7.8, 2.6):  # drains
        box(c, (-2.36, -0.05, z), (0.36, 0.008, 0.36), "#8d8779")
        for k in range(3):
            box(c, (-2.36 + 0.09 * (k - 1), -0.042, z), (0.03, 0.004, 0.27), "#5f5a52")
    return c


def posts(n=10, gap=2.4):
    """Low red and white posts with a chain, along z round the origin."""
    c = Clay()
    for i in range(n):
        z = (i - (n - 1) / 2) * gap
        c.lathe([(0.075, 0), (0.05, 0.03), (0.05, 0.20), (0.05, 0.32), (0.05, 0.42), (0.03, 0.46), (0, 0.465)], ["#8d8779", RED, WHITE, RED, RED, RED], 8, at=(0, 0, z), gloss=0.3)
        if i:
            c.tube([(0, 0.38 - 0.62 * t * (1 - t), z - gap * t) for t in np.linspace(0, 1, 6)], 0.014, "#e9e2d2", 3, cap=False)
    return c


# ---- the train, front to -z, y = 0 on the rails; -x is the side that the kitchen sees
NAVY, CRIMSON, STEEL = "#2c5aa0", "#c8382e", "#b6bcbc"
SECTION = [(-1.10, 0.46), (-1.20, 0.58), (-1.20, 1.24), (-1.20, 1.37), (-1.20, 2.20), (-1.20, 2.33), (-1.07, 2.60), (-0.72, 2.80), (0, 2.90)]
SECTION += [(-x, y) for x, y in SECTION[-2::-1]]


def prism(c, section, zs, colour, gloss=0.3):
    """A section, from its lower left corner over the top to the lower right one, drawn out along z. colour(i, j): of its edge i between zs[j] and zs[j + 1]."""
    q = np.array(section, float)
    n = unit(np.stack([-np.diff(q[:, 1]), np.diff(q[:, 0])], 1))
    for i in range(len(n)):
        ends = [n[i] + n[k] if 0 <= k < len(n) and n[i] @ n[k] > 0.77 else n[i] for k in (i - 1, i + 1)]  # flat corners look round
        pts = np.array([[(*q[i], z), (*q[i + 1], z)] for z in zs])
        c.grid(pts, np.array([[rgb(colour(i, j))] for j in range(len(zs) - 1)]), gloss, normals=np.tile([(*unit(e), 0) for e in ends], (len(zs), 1, 1)))
    return c


def fan(c, x, y, z, r=0.42, ring="#8f979c"):
    """A round fan in a roof."""
    c.lathe([(r * 1.12, 0), (r * 1.08, 0.07), (r * 0.92, 0.07), (r * 0.90, 0.02), (0, 0.02)], [ring, mix(ring, "#ffffff", 0.3), ring, "#2f363c"], 16, at=(x, y, z))
    for k in range(3):
        box(c, (x, y + 0.02, z), (r * 1.7, 0.02, r * 0.26), "#aab2b6", yaw=60 * k + 15)
    return c.ball((x, y + 0.05, z), (r * 0.22, 0.03, r * 0.22), "#e8b23a", 1)


def running_gear(c, z0, z1):
    """What is below the floor; hardly more than its outer side can be seen."""
    box(c, (0, 0.10, (z0 + z1) / 2), (1.60, 0.42, z1 - z0 - 0.5), "#33383e")
    for z in (z0 + 1.35, z1 - 1.35):
        for s in (-1, 1):
            box(c, (0.93 * s, 0.20, z), (0.10, 0.20, 1.50), "#4a5057")
            for e in (-0.45, 0.45):
                c.put(Clay().lathe([(0.25, 0), (0.25, 0.06), (0.20, 0.07), (0.07, 0.06), (0, 0.09)], ["#2a2e33", "#8a9096", "#5b6268", "#c9b27a"], 12), (0.95 * s, 0.25, z + e), roll=-90 * s)
    return c


def leaning_out(c, z, yaw=90, y=0.80, x=-1.28, **look):
    """The upper half of someone at a window."""
    p, n, colour, _ = someone(**look).arrays()
    k = p[..., 1].max(1) > 0.60
    return c.put(Clay().add(p[k], n[k], colour[k]), (x, y, z), yaw)


def engine(z=-18.0, length=8.4):
    """The diesel locomotive."""
    c, half = Clay(), SECTION[:9]
    ys, xs = np.array([y for _, y in half]), np.array([-x for x, _ in half])
    nose = lambda x, y, out=0.0: (x, y, z + 0.52 * max(0.0, y - 1.50) + 0.24 * (x / 1.2) ** 2 - out)  # its rounded face, the windscreen leaning back
    wide = lambda y: 0.94 * float(np.interp(y, ys, xs))
    red_below = lambda i, j=0: (CRIMSON, CRIMSON, "#f3e6c6", NAVY, NAVY, "#24497f", "#2f5fa6", "#3568b2")[min(i, 15 - i)]
    ring = np.array([nose(-0.94 * x, y) for x, y in zip(xs, ys)] + [nose(0.94 * x, y) for x, y in list(zip(xs, ys))[-2::-1]])
    full = np.array([(x, y, z + 0.95) for x, y in SECTION])
    for i in range(16):  # from the face to the full section
        q = [ring[i], ring[i + 1], full[i + 1], full[i]]
        n = np.cross(q[3] - q[0], q[1] - q[0])
        c.add([[q[0], q[1], q[2]], [q[0], q[2], q[3]]], np.tile(unit(n), (2, 3, 1)), red_below(i), 0.35)
    t = np.linspace(-1, 1, 7)
    face = np.array([[nose(wide(y) * u, y) for u in t] for y in ys])
    c.grid(face, np.array([[rgb(red_below(i))] * 6 for i in range(8)]), 0.35, normals=unit([[(0.4 * u, 0.42 if y > 1.6 else 0.0, -1) for u in t] for y in ys]))
    for s in (-1, 1):  # windscreen, headlights, handrails, buffers
        for lift, x0, x1, y0, y1, colour in ((0.006, 0.03, 0.90, 1.62, 2.30, "#f3e6c6"), (0.014, 0.08, 0.84, 1.68, 2.24, "#27404f")):
            pane = np.array([[nose(s * x, y, lift) for x in np.linspace(x0, x1, 4)] for y in (y0, y1)])
            c.grid(pane, colour, 0.8, normals=np.tile(unit((0.1 * s, 0.45, -0.9)), (2, 4, 1)))
        c.ball(nose(0.74 * s, 0.98, -0.02), (0.17, 0.17, 0.07), "#e2e4e2", 2).ball(nose(0.74 * s, 0.98, 0.03), (0.12, 0.12, 0.06), "#fff3b8", 2, gloss=0.8)
        c.ball(nose(0.42 * s, 0.98, 0.0), (0.06, 0.06, 0.04), "#ff6a4a", 1)
        c.tube([nose(1.02 * s, 1.18, 0.05), nose(1.02 * s, 1.62, 0.05)], 0.02, "#f3e6c6", 4)
        c.put(Clay().lathe([(0.06, 0), (0.06, 0.16), (0.15, 0.17), (0.15, 0.21), (0, 0.22)], "#4a5057", 10), (0.62 * s, 0.46, z + 0.10), pitch=-90)
    box(c, (0, 0.05, z + 0.12), (1.90, 0.42, 0.12), "#3a4046", pitch=-14)
    box(c, (0, 0.10, z + 0.02), (1.70, 0.07, 0.10), "#e8b23a", pitch=-14)
    c.tube([(0, 0.40, z + 0.1), (0, 0.40, z - 0.14)], 0.05, "#2a2e33", 6)
    box(c, (0, 2.56, z + 0.70), (0.46, 0.20, 0.34), "#24497f").ball((0, 2.67, z + 0.53), (0.13, 0.09, 0.05), "#fff3b8", 2, gloss=0.8)
    end = z + length
    prism(c, SECTION, [z + 0.95, z + 2.7, z + 4.4, z + 6.4, end], lambda i, j: mix(red_below(i), "#ffffff", 0.05 * (j % 2)) if 5 <= i <= 10 else red_below(i))
    back(c, end, NAVY)
    for s in (-1, 1):
        box(c, (1.205 * s, 0.62, z + 2.05), (0.03, 1.62, 0.56), "#24497f")  # the cab's door and window
        box(c, (1.215 * s, 1.52, z + 2.05), (0.03, 0.56, 0.40), "#27404f")
        box(c, (1.205 * s, 1.50, z + 1.30), (0.03, 0.66, 0.70), "#f3e6c6")
        box(c, (1.215 * s, 1.55, z + 1.30), (0.03, 0.56, 0.58), "#27404f")
        c.tube([(1.25 * s, 0.70, z + 1.70), (1.25 * s, 1.55, z + 1.70)], 0.018, "#f3e6c6", 4)
        box(c, (1.14 * s, 0.28, z + 2.05), (0.16, 0.05, 0.50), "#8a9096")
        for k in range(3):  # louvres
            box(c, (1.205 * s, 1.50, z + 3.55 + 1.55 * k), (0.03, 0.62, 1.20), "#24497f")
            for j in range(3):
                box(c, (1.22 * s, 1.56 + 0.19 * j, z + 3.55 + 1.55 * k), (0.03, 0.07, 1.08), "#5f86c0")
    leaning_out(c, z + 1.30, 70, shirt="#6f8fb8", hat=("cap", "#2a3350"), arms="sill", mouth=True)
    fan(fan(c, 0, 2.90, z + 6.0, 0.50), 0, 2.90, z + 7.3, 0.50)
    box(c, (0, 2.84, z + 3.7), (1.00, 0.12, 1.90), "#c9cfd2")  # the hood over the engine, exhausts, horns
    for k in range(2):
        box(c, (0, 2.95, z + 3.2 + 1.0 * k), (0.62, 0.05, 0.62), "#aab2b6")
    for x in (-0.24, 0.24):
        c.lathe([(0.10, 2.86), (0.09, 3.06), (0.065, 3.06), (0, 2.96)], ["#5b6268", "#8a9096", "#1f2226"], 9, at=(x, 0, z + 4.95))
        c.put(Clay().lathe([(0.02, 0), (0.03, 0.22), (0.075, 0.30), (0, 0.26)], "#e8b23a", 8), (x * 0.45, 2.90, z + 1.75), pitch=-90)
    for x in (-0.86, 0.86):
        box(c, (x, 2.70, z + 5.1), (0.10, 0.05, 6.0), "#f3e6c6", roll=-30 * np.sign(x))
    return running_gear(c, z + 0.6, end)


def back(c, z, colour, front=False):
    """The flat end of a wagon."""
    q = [(x, y, z) for x, y in SECTION]
    return c.add([[(0, 1.6, z), a, b] for a, b in zip(q, q[1:] + q[:1])], np.tile((0, 0, -1 if front else 1), (len(q), 3, 1)), colour)


def coach(c, k, z0, z1, passengers=()):
    """A coach. k: which roof it has. passengers: (the window, from the front, how they look)."""
    roof = (STEEL, "#d9cdac", "#93b0b5", STEEL)[k]
    paint = lambda i, j: (mix(NAVY, "#101820", 0.3), NAVY, "#f3e6c6", CRIMSON, "#f3e6c6", mix(roof, "#2a3036", 0.35), roof, roof)[min(i, 15 - i)]
    zs = np.linspace(z0, z1, 8)
    prism(c, SECTION, zs, lambda i, j: mix(paint(i, j), "#ffffff", 0.16 * (j % 2)) if 6 <= i <= 9 else paint(i, j))
    back(back(c, z0, mix(NAVY, "#101820", 0.25), True), z1, NAVY)
    box(c, (0, 0.55, z0 - 0.21), (1.0, 1.85, 0.44), "#3a3f45")  # the bellows to the next one
    n = 6
    at = [z0 + 0.98 + (i + 0.5) * (z1 - z0 - 1.96) / n for i in range(n)]
    for i, z in enumerate(at):
        box(c, (-1.205, 1.44, z), (0.03, 0.72, 0.62), "#f3e6c6")
        box(c, (-1.215, 1.49, z), (0.03, 0.62, 0.51), "#2b4555")
        if i not in dict(passengers):  # a blind or a curtain
            box(c, (-1.232, 1.49 + 0.31 * ((i + k) % 2), z), (0.012, 0.31 if (i + k) % 2 else 0.62, 0.51 if (i + k) % 2 else 0.14), "#f2c46a")
        box(c, (-1.23, 1.44, z), (0.08, 0.04, 0.64), "#f3e6c6")
    box(c, (1.21, 1.49, (z0 + z1) / 2), (0.02, 0.62, z1 - z0 - 1.9), "#2b4555")
    for z in (z0 + 0.50, z1 - 0.50):
        for s in (-1, 1):
            box(c, (1.205 * s, 0.60, z), (0.03, 1.66, 0.60), mix(CRIMSON, "#3a1010", 0.25))
            box(c, (1.215 * s, 1.44, z), (0.03, 0.62, 0.36), "#2b4555")
            box(c, (1.14 * s, 0.30, z), (0.18, 0.05, 0.56), "#8a9096")
            for e in (-0.35, 0.35):
                c.tube([(1.24 * s, 0.75, z + e), (1.24 * s, 1.75, z + e)], 0.016, "#f3e6c6", 4)
    mid = (z0 + z1) / 2
    if k in (0, 3):  # a board to walk on, ventilators beside it
        box(c, (0, 2.89, mid), (0.40, 0.06, z1 - z0 - 0.8), "#a8845a")
        for i in range(10):
            c.ball((0.62 * (-1) ** i, 2.86, z0 + 0.75 + (i // 2) * (z1 - z0 - 1.5) / 4), (0.13, 0.13, 0.24), "#8f979c" if k else "#6f8f96", 2)
    elif k == 1:  # two coolers
        for z in (mid - 1.45, mid + 1.45):
            box(c, (0, 2.76, z), (1.30, 0.25, 1.75), "#efeadb")
            fan(fan(c, 0, 3.0, z - 0.42, 0.30), 0, 3.0, z + 0.42, 0.30)
        box(c, (0, 2.88, mid), (0.50, 0.06, 0.50), "#8a9096")
    else:  # the kitchen of the dining car: skylights and a chimney
        for i in range(4):
            box(c, (0, 2.84, z0 + 1.0 + 1.0 * i), (0.90, 0.10, 0.74), "#f4f1e6")
            box(c, (0, 2.94, z0 + 1.0 + 1.0 * i), (0.74, 0.015, 0.58), "#5fa8c4", gloss=0.8)
        c.lathe([(0.16, 2.80), (0.13, 2.86), (0.12, 3.00), (0.18, 3.02), (0.14, 3.09), (0, 3.11)], ["#5b6268", "#8a9096", "#5b6268", "#8a9096", "#8a9096"], 10, at=(0.30, 0, z1 - 1.0))
        c.lathe([(0.12, 2.82), (0.10, 2.98), (0, 3.02)], "#8a9096", 9, at=(-0.35, 0, z1 - 0.8))
    for i, look in passengers:
        leaning_out(c, at[i], **look)
    return running_gear(c, z0, z1)


def train():
    """Locomotive and four coaches, 36 m, in one piece."""
    c = engine()
    aboard = (
        ((0, dict(shirt="#f2c230", hair="tail", arms="wave", left="sill", mouth=True)), (2, dict(shirt="#5f9fd8", hair_colour="#b9b4ac", glasses=True, arms="sill")), (4, dict(shirt="#e8684a", hair="bob", arms="chin", left="sill"))),
        ((1, dict(shirt="#8fc4a8", hair="bob", hair_colour="#6a4028", arms="sill")), (4, dict(shirt="#ffffff", hat=("cap", "#e8a53a"), arms="sill", mouth=True, yaw=60))),
        ((0, dict(shirt="#9a7fc4", hair="bun", hair_colour="#efece4", arms="sill")), (3, dict(shirt="#3f9a8c", arms="chin", left="sill")), (5, dict(shirt="#f0a0b4", hair="tail", arms="sill", yaw=115))),
        ((1, dict(shirt="#e23a6a", hair="bob", arms="wave", left="wave", mouth=True)), (3, dict(shirt="#6f8f5a", hair_colour="#5a3a28", beard="#5a3a28", arms="sill"))),
    )
    for k in range(4):
        z0 = -9.18 + 6.87 * k
        coach(c, k, z0, z0 + 6.45, aboard[k])
    him = someone(shirt="#3f66a8", trousers="#2a3350", hat=("cap", CRIMSON), arms="wave", left="down")  # the guard at the last door
    him.lathe([(0.055, 0.86), (0.075, 0.90), (0.065, 1.02), (0.03, 1.06)], [IRON, "#ffe07a", IRON], 8, at=(0.37, 0, -0.09), gloss=0.8)
    c.put(him, (-1.13, 0.36, 17.38), 82)
    return c.put(asleep(), (0.02, 2.95, 13.2), 30)  # a cat that travels for nothing


# ---- the crossing
def barrier():
    """The arm lies across the street, to -z, for good: no one crosses here; lamps, cross and bell look to +x, where people wait."""
    c = Clay()
    box(c, (0, 0, 0), (0.34, 0.06, 0.34), "#8d8779")
    box(c, (0, 0.06, 0), (0.24, 0.70, 0.24), "#e8b23a")
    box(c, (0, 0.76, 0), (0.28, 0.05, 0.28), "#5f5a52")
    a = math.radians(90)
    at = lambda t: np.array((-0.15, 0.62 + t * math.cos(a), -t * math.sin(a)))
    for k in range(7):
        c.tube([at(0.02 + 0.35 * k), at(0.02 + 0.35 * (k + 1))], 0.052 - 0.003 * k, (RED, WHITE)[k % 2], 6)
    c.ball(at(2.5), 0.06, RED, 1).ball((-0.15, 0.62, 0), (0.06, 0.09, 0.09), IRON, 1)
    box(c, tuple(at(-0.42)), (0.12, 0.26, 0.22), IRON, pitch=-90)
    z = 0.42  # the signal
    c.tube([(0, 0, z), (0, 1.98, z)], 0.04, "#d9d5ca", 6).lathe([(0.09, 0), (0.06, 0.08)], "#8d8779", 8, at=(0, 0, z))
    box(c, (0.04, 1.02, z), (0.07, 0.26, 0.56), "#2c3036")
    for s, colour in ((-1, "#ff4a36"), (1, "#7a241e")):
        c.ball((0.085, 1.15, z + 0.14 * s), (0.035, 0.085, 0.085), colour, 2, gloss=0.7)
        c.tube([(0.07, 1.15 + 0.11 * math.sin(t), z + 0.14 * s + 0.11 * math.cos(t)) for t in np.linspace(0, math.pi, 6)], 0.022, "#2c3036", 4)
    for s in (-1, 1):
        for k, colour in enumerate((RED, WHITE, WHITE, RED)):
            box(c, (0.05 + 0.012 * s, 1.62 + 0.17 * (k - 1.5) * 0.62 * s - 0.05, z + 0.17 * (k - 1.5)), (0.02, 0.10, 0.19), colour, pitch=-32 * s)
    return c.lathe([(0.12, 1.98), (0.11, 2.02), (0.07, 2.10), (0, 2.13)], "#e8b23a", 12, at=(0, 0, z), gloss=0.7).ball((0, 1.975, z), 0.03, "#8a6420", 1)


def bicycle(colour="#3f8f86", basket=True):
    """It stands on its wheels, the front one at -z."""
    c = Clay()
    for z in (-0.42, 0.42):
        c.tube([(0, 0.26 + 0.24 * math.cos(a), z + 0.24 * math.sin(a)) for a in np.linspace(0, TAU, 17)], 0.026, "#2f2f33", 4, cap=False)
        for k in range(3):
            y, x = round_(0.23, k, 6, 0.3)
            c.tube([(0, 0.26 + y, z + x), (0, 0.26 - y, z - x)], 0.008, "#c9ccd0", 3, cap=False)
        c.ball((0, 0.26, z), 0.035, "#b9bcc4", 1)
    for a, b in (((0.25, 0.08), (0.60, 0.17)), ((0.25, 0.08), (0.60, -0.29)), ((0.44, 0.13), (0.68, -0.28)), ((0.74, -0.26), (0.26, -0.42)), ((0.25, 0.08), (0.26, 0.42)), ((0.52, 0.15), (0.26, 0.42))):
        c.tube([(0, *a), (0, *b)], 0.022, colour, 5)
    c.tube([(-0.23, 0.76, -0.16), (-0.19, 0.78, -0.25), (0.19, 0.78, -0.25), (0.23, 0.76, -0.16)], 0.017, "#c9ccd0", 5).ball((0, 0.64, 0.18), (0.07, 0.035, 0.12), "#4a2f22", 1)
    box(c, (0, 0.54, 0.45), (0.15, 0.02, 0.36), "#8f939c")
    c.ball((0, 0.25, 0.08), (0.02, 0.07, 0.07), "#8f939c", 1)
    for s in (-1, 1):
        box(c, (0.10 * s, 0.20 + 0.10 * (s > 0), 0.08), (0.09, 0.02, 0.05), "#2f2f33")
    if basket:
        c.lathe([(0.10, 0.52), (0.14, 0.70), (0.12, 0.70), (0.09, 0.56), (0, 0.55)], [BAMBOO, "#a87a3a", "#a87a3a", "#a87a3a"], 10, at=(0, 0, -0.44))
    return c


def bunch(colour, r=0.13, n=8, seed=0):
    """A bouquet, as sellers tie them on their bicycles: blooms outside, a paper cone below."""
    c, rnd = Clay().lathe([(0.02, 0), (r * 0.8, 0.20)], "#f3ecd8", 8), random.Random(seed)
    for k in range(n):
        q, a = r * math.sqrt((k + 0.4) / n), 2.4 * k
        c.ball((q * math.cos(a), 0.25 - 0.35 * q * q / r, q * math.sin(a)), 0.055, mix(colour, "#ffffff", rnd.uniform(0, 0.3)), 1)
    for k in range(3):
        c.leaf((0, 0.16, 0), r * 1.5, 0.07, LEAF, yaw=120 * k + 40, pitch=-24, n=2)
    return c


def flower_bicycle():
    """A woman who sells flowers waits with her bicycle, which one hardly sees for flowers."""
    c = Clay().put(bicycle("#2f6f9a", False))
    for k, (x, y, z, colour) in enumerate(((-0.20, 0.44, 0.34, "#e23a6a"), (0.20, 0.44, 0.34, "#f7b51e"), (-0.20, 0.44, 0.60, "#ffffff"), (0.20, 0.44, 0.60, "#b071d6"), (-0.10, 0.62, 0.40, "#f7b51e"), (0.10, 0.64, 0.46, "#f38bb6"),
                                           (0.0, 0.66, 0.62, "#ff7a3a"), (-0.09, 0.56, -0.44, "#f38bb6"), (0.10, 0.56, -0.46, "#ffffff"))):
        c.put(bunch(colour, seed=k), (x, y, z), 40 * k, 0, -34 * np.sign(x) * (k < 4))
    return c.put(someone(shirt="#8fc4a8", trousers="#3a3540", hat=STRAW, legs="walk", arms="push"), (0.42, 0, 0.10), 14)


def school_run():
    """A girl in white with her bicycle, her little brother on the rack; they wait for the train."""
    c = Clay().put(bicycle("#c8406a"))
    c.put(someone(shirt="#ffffff", dress=("long", "#ffffff"), trousers="#ffffff", hair="tail", arms="push"), (0.40, 0, -0.02), 8).put(cone_hat(), (0, 0.60, -0.44), scale=0.55)
    return c.put(someone(shirt="#f2c230", trousers="#2f4f8a", legs="ride", arms="wave", left="bars", hat=("cap", "#3f7fd0"), mouth=True), (0, 0.33, 0.42), 30, scale=0.62).put(bag("#3f9ed0", 0.11), (0, 0.66, 0.60), 210)


def hut():
    """Where the keeper of the crossing sits when no train comes; the rails are at -z."""
    c, wall, trim = Clay(), "#3f9f98", "#f3ead2"
    box(c, (0, 0, 0), (1.42, 0.10, 1.22), "#a39c8a")
    box(c, (0, 0.10, 0), (1.26, 1.50, 1.06), wall)
    for i in range(5):  # boards
        box(c, (-0.504 + 0.252 * i, 0.12, -0.535), (0.235, 1.46, 0.02), mix(wall, "#ffffff", 0.05 + 0.07 * (i % 2)))
        box(c, (0.635, 0.12, -0.42 + 0.21 * i), (0.02, 1.46, 0.195), mix(wall, "#ffffff", 0.05 + 0.07 * (i % 2)))
    window(c, -0.22, 0.72, 0.56, 0.56, -0.55, frame=trim, shutter=None)
    box(c, (0.36, 0.10, -0.55), (0.42, 1.28, 0.03), "#2c6f6a")
    c.ball((0.22, 0.72, -0.575), 0.025, "#e8b23a", 1)
    window(c, 0.0, 0.72, 0.50, 0.52, -0.65, frame=trim, shutter=None, turn=-90)
    for i in range(9):  # a tin roof, falling to the front
        q = [(-0.80 + 0.178 * (i + e), y, z) for e, y, z in ((0, 1.92, 0.72), (1, 1.92, 0.72), (1, 1.58, -0.86), (0, 1.58, -0.86))]
        tone = mix("#b8563f", "#ffffff", 0.10 * (i % 2))
        c.add([[q[0], q[1], q[2]], [q[0], q[2], q[3]]], np.tile((0, 0.98, -0.21), (2, 3, 1)), tone)
        box(c, (-0.80 + 0.178 * (i + 0.5), 1.545, -0.86), (0.178, 0.04, 0.02), mix(tone, "#3a1810", 0.4))
    for z, high in ((-0.26, 0.05), (0.26, 0.16)):
        box(c, (0, 1.58, z), (1.26, high, 0.53), wall)
    c.tube([(0.45, 1.75, 0.35), (0.45, 2.15, 0.35)], 0.05, "#6a6f75", 7).lathe([(0.10, 2.13), (0.0, 2.21)], "#6a6f75", 8, at=(0.45, 0, 0.35))
    c.tube([(-0.60, 1.50, -0.62), (-0.60, 1.42, -0.74)], 0.012, IRON, 3).lathe([(0.05, 1.20), (0.07, 1.23), (0.06, 1.38), (0.03, 1.42)], [IRON, "#ffd86a", IRON], 8, at=(-0.60, 0, -0.74), gloss=0.7)
    c.put(plant("#ffffff", 0.11, "#3f6fb5", 3), (-0.52, 0.0, -0.72)).put(plant("leaves", 0.10, seed=2), (-0.20, 0.0, -0.74))
    return c


def keeper():
    """The keeper of the crossing with his rolled flag."""
    c = someone(shirt="#3f66a8", trousers="#2a3350", hat=("cap", "#2a3350"), arms="pole", left="down")
    c.lathe([(0.187, 0.50), (0.200, 0.53), (0.196, 0.56)], "#e8b23a", 12, squash=0.82)  # his belt
    c.tube([(0.17, 0.62, -0.17), (0.17, 1.30, -0.20)], 0.013, "#8a5a30", 4).tube([(0.17, 0.98, -0.185), (0.17, 1.12, -0.19), (0.17, 1.28, -0.20)], [0.035, 0.042, 0.03], "#ffd21e", 7)
    return c
