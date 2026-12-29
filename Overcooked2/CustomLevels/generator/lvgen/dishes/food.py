"""Food modelled with lvgen.clay: the parts our dishes are put together from. Every part stands on y = 0 round the
origin; a dish lays them out with Clay.put()."""
import math
import random

import numpy as np

from lvgen.clay import Clay, TAU, mix, rgb

HERB, HERB2 = "#4fae3a", "#2f8a35"
SHELL = True  # draw a drink's glass: for the ticket only, in the kitchen the drink stands in the game's own glass
DISHES = True  # draw the bowl, steamer tray, leaf and dip a dish is served with, and a drink's straw: not when it still is in the pot


def scatter(n, r, seed=0, y=0.0, inner=0.0):
    """n even but irregular spots in a circle: [(x, y, z, yaw)]"""
    rnd = random.Random(seed)
    out = []
    for i in range(n):
        q = inner + (r - inner) * math.sqrt((i + 0.5) / n)
        a = i * 2.39996 + rnd.uniform(-0.25, 0.25)
        out.append((q * math.cos(a), y, q * math.sin(a), rnd.uniform(0, 360)))
    return out


def ring(n, r, y=0.0, start=0.0, arc=360.0):
    """n spots on a circle, each turned to follow it: [(x, y, z, yaw)]"""
    out = []
    for i in range(n):
        a = math.radians(start + arc * i / n)
        out.append((r * math.sin(a), y, r * math.cos(a), math.degrees(a)))
    return out


# ---- dishes to put it in
def bowl(soup, trim="#2f6fb0", body="#f6f3ec"):
    c = Clay()
    if not DISHES:
        return c.lathe([(0.293, 0.166), (0.27, 0.170), (0.0, 0.170)], [mix(soup, "#ffffff", 0.22), rgb(soup)], 28, gloss=1.0)
    c.lathe([(0.0, 0.0), (0.13, 0.0), (0.14, 0.02), (0.235, 0.065), (0.30, 0.135), (0.33, 0.19), (0.322, 0.2), (0.30, 0.182), (0.286, 0.16)], [body] * 6 + [trim, mix(body, "#8fa0b5", 0.25)], 28, gloss=0.7)
    c.lathe([(0.302, 0.136), (0.329, 0.186)], trim, 28, gloss=0.7)
    if soup:
        c.lathe([(0.293, 0.166), (0.27, 0.170), (0.0, 0.170)], [mix(soup, "#ffffff", 0.22), rgb(soup)], 28, gloss=1.0)
    return c


SOUP_Y = 0.168


def basket():
    """A bamboo steamer tray."""
    c = Clay()
    if not DISHES:
        return c
    c.lathe([(0.0, 0.0), (0.33, 0.0), (0.335, 0.012), (0.335, 0.10), (0.325, 0.112), (0.305, 0.112), (0.30, 0.10), (0.30, 0.03), (0.0, 0.03)],
            ["#b98a4a", "#c99a56", "#d9ad68", "#e6c07c", "#e6c07c", "#c99a56", "#a9793d", "#d8b47a"], 28, gloss=0.2)
    for y in (0.028, 0.078):
        c.lathe([(0.339, y), (0.341, y + 0.007), (0.339, y + 0.014)], "#a06f36", 28)
    for i in range(-3, 4):
        w = math.sqrt(0.29 ** 2 - (i * 0.08) ** 2)
        c.ball((i * 0.08, 0.034, 0), (0.012, 0.006, w), "#c49653", 1, box=0.5)
    return c


def leaf_mat(r=0.33, colour="#3d9440"):
    """A piece of banana leaf to serve on."""
    c = Clay()
    if not DISHES:
        return c
    for yaw in (0, 62, 121):
        c.leaf((-r * math.sin(math.radians(yaw)), 0.002, -r * math.cos(math.radians(yaw))), 2 * r, r * 0.95, mix(colour, "#7cc04f", 0.2 * (yaw > 0)), "#8fd05f", yaw=yaw, curl=0.02)
    return c


# ---- starches
def noodles(r=0.2, h=0.05, colour="#fdf4dc", n=9, seed=1, thick=0.0125):
    """A nest of noodles."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        a0, turn = rnd.uniform(0, TAU), rnd.choice((-1, 1)) * rnd.uniform(3.4, 5.2)
        rad = r * (0.32 + 0.68 * math.sqrt((i + 0.5) / n))
        ox, oz, k = rnd.uniform(-1, 1) * (r - rad) * 0.7, rnd.uniform(-1, 1) * (r - rad) * 0.7, rnd.uniform(0, 6)
        top = h * (1 - 0.55 * (rad / r) ** 2)
        path = [(ox + rad * math.cos(a0 + turn * t) * (1 + 0.10 * math.sin(5 * t + k)),
                 top * (0.45 + 0.4 * math.sin(4.3 * t + k)) + thick,
                 oz + rad * math.sin(a0 + turn * t) * (1 + 0.12 * math.cos(4 * t + k))) for t in np.linspace(0, 1, 15)]
        c.tube(path, thick, mix(colour, "#e0b46a", rnd.uniform(0, 0.28)), 5, 0.35)
    return c


def rice(r=0.17, h=0.11, colour="#fffdf6", seed=2, grains=90, bits=()):
    """A dome of rice. bits: [(colour, count)] for fried rice."""
    c, rnd = Clay(), random.Random(seed)
    c.ball((0, h * 0.12, 0), (r, h * 0.9, r), mix(colour, "#d9cfb4", 0.35), 3, 0.05, seed, gloss=0.1)
    every = [colour] * grains + [b for b, n in bits for _ in range(n)]
    for i, col in enumerate(every):
        a, u = rnd.uniform(0, TAU), rnd.random()
        el = math.asin(0.04 + 0.95 * u)
        x, y, z = math.cos(el) * math.cos(a), math.sin(el), math.cos(el) * math.sin(a)
        s = 1.0 if i < grains else 1.25
        c.ball((x * r, h * 0.12 + y * h * 0.9, z * r), (0.0095 * s, 0.0085 * s, 0.021 * (s if i < grains else 0.8)), mix(col, "#cfc4a4", rnd.uniform(0, 0.16) if i < grains else 0), 1 if i >= grains else 0,
               yaw=rnd.uniform(0, 360), pitch=rnd.uniform(-35, 35), gloss=0.2)
    return c


def baguette(length=0.52):
    """A banh mi roll, split along the front; fillings go on it at y = 0.055."""
    c = Clay()
    c.ball((0, 0.036, 0.0), (length / 2, 0.046, 0.105), "#e9b469", 3, 0.02, 3, 0.85)
    c.ball((0, 0.05, 0.0), (length / 2 - 0.02, 0.036, 0.094), "#fff0cf", 3, 0.01, 4, 0.85)
    return c


def baguette_lid(length=0.52, colour="#d98a35"):
    c = Clay().ball((0, 0, 0), (length / 2, 0.06, 0.10), colour, 3, 0.02, 5, 0.85, gloss=0.35)
    for i in range(-2, 3):
        c.ball((i * length * 0.17, 0.052 - 0.006 * abs(i), 0), (0.012, 0.012, 0.06), "#f4cf8c", 1, 0, 0, yaw=38)
    return c


# ---- meat, fish, eggs
def meat_slices(n=5, colour="#a9573c", fat="#d98f74", size=0.085, spread=0.05, yaw=0, seed=0, grill=False):
    """Slices leaning on each other in a row along x."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        x = (i - (n - 1) / 2) * spread
        s = Clay().ball((0, 0, 0), (size * 0.62, size * 0.15, size), mix(colour, "#5e2a1c", rnd.uniform(0, 0.2)), 2, 0.08, seed + i, 0.7, gloss=0.35)
        s.ball((0, size * 0.03, 0), (size * 0.5, size * 0.145, size * 0.86), fat if not grill else mix(colour, "#c67a4a", 0.5), 2, 0.10, seed + i + 9, 0.75, gloss=0.35)
        if grill:
            for k in (-1, 0, 1):
                s.ball((0, size * 0.14, k * size * 0.45), (size * 0.5, size * 0.045, size * 0.07), "#4a2114", 1, 0, 0, 0.6)
        c.put(s, (x, size * 0.42 + rnd.uniform(0, 0.006), rnd.uniform(-0.008, 0.008)), yaw=yaw + rnd.uniform(-9, 9), roll=26)
    return c


def drumstick(colour="#c97a2e"):
    c = Clay().ball((0, 0.06, 0.03), (0.07, 0.058, 0.09), colour, 2, 0.06, 4, gloss=0.5)
    c.tube([(0, 0.055, -0.04), (0, 0.05, -0.10), (0, 0.048, -0.145)], [0.034, 0.016, 0.014], [colour, "#f3e6cf"], 7)
    return c.ball((0, 0.05, -0.155), (0.022, 0.018, 0.018), "#fbf2e0", 1, 0.1, 2)


def chicken_bits(n=6, r=0.09, colour="#d9973f", seed=0):
    c, rnd = Clay(), random.Random(seed)
    for x, y, z, yaw in scatter(n, r, seed):
        c.ball((x, 0.026 + rnd.uniform(0, 0.02), z), (0.045, 0.028, 0.033), mix(colour, "#8d4d18", rnd.uniform(0, 0.3)), 2, 0.12, rnd.randint(0, 99), 0.8, yaw=yaw, gloss=0.35)
    return c


def shredded(n=16, r=0.09, colour="#f3dcb8", seed=0, thick=0.009, length=0.09):
    """Shredded chicken, carrot sticks, onion threads."""
    c, rnd = Clay(), random.Random(seed)
    for i, (x, y, z, yaw) in enumerate(scatter(n, r, seed)):
        a, k = math.radians(yaw), rnd.uniform(-0.3, 0.3)
        d = np.array([math.cos(a), 0, math.sin(a)]) * length / 2
        s = np.array([-math.sin(a), 0, math.cos(a)]) * length * k
        p = np.array([x, 0.012 + (1 - math.hypot(x, z) / r) * 0.028 + rnd.uniform(0, 0.012), z])
        c.tube([p - d, p + s * 0.7 + (0, 0.007, 0), p + d], thick, mix(colour, "#ffffff", rnd.uniform(0, 0.25)), 4, 0.25)
    return c


def prawn(colour="#f58a53", size=1.0):
    """A cooked prawn lying on its side."""
    c = Clay()
    n = 11
    ang = np.linspace(-0.5, 4.0, n)
    rad = 0.047 * size
    path = [(rad * math.cos(a), 0.024 * size, rad * math.sin(a)) for a in ang]
    r = [0.012, 0.021, 0.026, 0.028, 0.028, 0.026, 0.023, 0.019, 0.015, 0.010, 0.006]
    cols = [colour if i % 2 else mix(colour, "#fff1e2", 0.62) for i in range(n - 1)]
    c.tube(path, [q * size for q in r], cols, 7, 0.45)
    e = np.array(path[-1])
    for d in (-24, 24):
        c.leaf(tuple(e), 0.036 * size, 0.026 * size, "#e2542c", yaw=math.degrees(math.atan2(-math.sin(4.0), math.cos(4.0))) + d - 0, curl=0.1)
    return c


def prawns(n=3, r=0.09, seed=0, colour="#f58a53", size=1.0, arc=360, start=0):
    c = Clay()
    for i, (x, y, z, yaw) in enumerate(ring(n, r, start=start, arc=arc)):
        c.put(prawn(colour, size), (x, 0.004 * (i % 2), z), yaw=yaw + 80, pitch=-10)
    return c


def fish(colour="#e6a04c", length=0.4, belly="#f7dca6", grill=True):
    """A whole cooked fish along x."""
    c = Clay()
    c.ball((0, 0.045, 0), (length * 0.36, 0.045, 0.085), colour, 3, 0.02, 1, gloss=0.5)
    c.ball((-0.01, 0.038, -0.022), (length * 0.31, 0.04, 0.07), belly, 2, 0.02, 2, gloss=0.4)
    for d in (-28, 28):
        c.leaf((length * 0.31, 0.045, 0), 0.105, 0.06, mix(colour, "#8f4f18", 0.35), yaw=90 + d, curl=0.05)
    c.leaf((0.02, 0.075, 0.04), 0.09, 0.07, mix(colour, "#8f4f18", 0.3), yaw=60, pitch=-30, curl=0.1)
    c.ball((-length * 0.265, 0.072, -0.022), 0.0135, "#ffffff", 1).ball((-length * 0.27, 0.082, -0.026), 0.0075, "#22201d", 1)
    if grill:
        for k in (-0.05, 0.005, 0.06):
            c.ball((k, 0.088, -0.005), (0.008, 0.006, 0.05), "#7a3b14", 1, yaw=18)
    return c


def fish_fillet(colour="#e8a13f", w=0.13, d=0.07, seed=0):
    c = Clay().ball((0, 0.028, 0), (w, 0.03, d), colour, 3, 0.09, seed, 0.75, gloss=0.25, spots=(mix(colour, "#a75c17", 0.5), 0.22))
    return c


def fried_egg(r=0.105, seed=0):
    c, rnd = Clay(), random.Random(seed)
    k = [rnd.uniform(0, TAU) for _ in range(3)]
    wob = lambda a, q, y: (q * (1 + (0.13 * math.sin(3 * a + k[0]) + 0.08 * math.sin(5 * a + k[1])) * min(1, q / r)), y)
    c.lathe([(r, 0.0), (r * 1.0, 0.007), (r * 0.9, 0.014), (r * 0.45, 0.018), (0, 0.02)], ["#e9b765", "#fbf2dd", "#ffffff", "#ffffff"], 26, gloss=0.6, wobble=wob)
    return c.ball((0.006, 0.02, 0.0), (r * 0.40, 0.026, r * 0.40), "#ffb21c", 2, gloss=1.0)


def boiled_egg(r=0.055):
    """Half an egg, yolk up."""
    c = Clay().lathe([(0, 0), (r * 0.6, 0.004), (r * 0.95, 0.022), (r, 0.036), (r * 0.9, 0.04), (r * 0.55, 0.04)], "#fffaf0", 16, gloss=0.6, squash=1.3)
    return c.ball((0, 0.036, 0), (r * 0.56, 0.012, r * 0.66), "#ffae1f", 2, gloss=0.6)


# ---- vegetables and fruit
def cucumber(r=0.045, h=0.012):
    return Clay().slice((0, 0, 0), r, h, [(0.28, "#e9f7c0"), (0.52, "#c4e88c"), (0.86, "#dcf3a8"), (1, "#3f9438")], 14, rim="#2f7f30")


def tomato(r=0.05, h=0.014):
    return Clay().slice((0, 0, 0), r, h, [(0.24, "#f7a98a"), (0.8, "#ef4b2f"), (1, "#c92a1a")], 14, wedge=(0.3, 0.76, "#ff9a62", 5), rim="#c92a1a", gloss=0.45)


def carrot(r=0.036, h=0.014):
    return Clay().slice((0, 0, 0), r, h, [(0.42, "#ffb04a"), (1, "#f5821f")], 10, rim="#e06d10")


def onion_rings(n=4, r=0.035, seed=0, colour="#fbf3ff", edge="#c79ad0", spread=0.07):
    c, rnd = Clay(), random.Random(seed)
    for x, y, z, yaw in scatter(n, spread, seed):
        q = r * rnd.uniform(0.7, 1.15)
        c.lathe([(q * 0.74, 0.010), (q * 0.78, 0.0), (q, 0.0), (q * 1.02, 0.012), (q * 0.74, 0.012)], [colour, edge, edge, colour], 12, (x, rnd.uniform(0, 0.012), z), gloss=0.4)
    return c


def scallion(n=9, r=0.12, seed=0, colour="#6cc24a"):
    c, rnd = Clay(), random.Random(seed)
    for x, y, z, yaw in scatter(n, r, seed):
        c.lathe([(0.0125, 0), (0.0125, 0.011), (0.006, 0.011), (0.006, 0.004)], [colour, mix(colour, "#ffffff", 0.45), "#3c8d2c"], 7, (x, rnd.uniform(0, 0.006), z))
    return c


def herbs(n=3, size=0.085, seed=0, colour=HERB):
    """A sprig: leaves fanning from one point."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        c.leaf((0, 0.006, 0), size * rnd.uniform(0.85, 1.1), size * 0.56, mix(colour, HERB2, rnd.random() * 0.7), yaw=-65 + 130 * (i + 0.5) / n + rnd.uniform(-8, 8), pitch=-rnd.uniform(14, 30), curl=0.3)
    return c


def lettuce(n=4, size=0.15, seed=0, colour="#8fd14f", spread=150, turn=0):
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        c.leaf((0, 0.004 + 0.004 * i, 0), size * rnd.uniform(0.9, 1.1), size * 0.95, mix(colour, "#4fa535", rnd.random() * 0.6), "#d8f3a6",
               yaw=turn - spread / 2 + spread * (i + 0.5) / n, pitch=-rnd.uniform(8, 20), curl=0.22, wave=0.055, n=12)
    return c


def bok_choy(size=0.13):
    c = Clay()
    for i, yaw in enumerate((-34, -12, 12, 34)):
        c.leaf((0, 0.012 + 0.003 * i, size * 0.4), size * 0.95, size * 0.62, mix("#3f9a3b", "#6dbb45", 0.3 * (i % 2)), "#cfeeb0", yaw=yaw, pitch=-14, curl=0.2, wave=0.03)
        c.ball((math.sin(math.radians(yaw)) * size * 0.25, 0.022, size * 0.22), (size * 0.12, 0.018, size * 0.34), "#eef9dc", 1, yaw=yaw)
    return c


def mushroom(size=0.05, colour="#b9825a"):
    """A mushroom slice standing on its cut side."""
    c = Clay().ball((0, size * 0.18, size * 0.35), (size, size * 0.24, size * 0.62), colour, 2, 0.03, 1, 0.9)
    c.ball((0, size * 0.24, size * 0.28), (size * 0.84, size * 0.2, size * 0.48), "#f5e6cf", 2, 0.03, 2, 0.9)
    return c.ball((0, size * 0.2, -size * 0.45), (size * 0.3, size * 0.2, size * 0.55), "#f7ecd9", 1, 0, 0, 0.8)


def corn_bits(n=26, r=0.12, seed=0, y=0.0):
    c, rnd = Clay(), random.Random(seed)
    for x, _, z, yaw in scatter(n, r, seed):
        c.ball((x, y + 0.012 + rnd.uniform(0, 0.012), z), (0.0155, 0.013, 0.013), mix("#ffd23c", "#f0a818", rnd.random() * 0.6), 1, 0, 0, 0.75, yaw=yaw, gloss=0.5)
    return c


def corn_cob(length=0.11, r=0.042):
    c = Clay()
    for i in range(6):
        for k in range(9):
            a = TAU * k / 9 + 0.35 * (i % 2)
            c.ball(((i - 2.5) * length / 6, r + r * 0.86 * math.cos(a), r * 0.86 * math.sin(a)), (length / 11, 0.013, 0.0155), "#ffd03a" if (i + k) % 3 else "#f7b722", 1, 0, 0, 0.7, gloss=0.5)
    c.tube([(-length / 2, r, 0), (length / 2, r, 0)], r * 0.8, "#f1d58a", 9)
    return c


def potato_bits(n=6, r=0.1, seed=0, colour="#f6d77e", size=0.036):
    c, rnd = Clay(), random.Random(seed)
    for x, _, z, yaw in scatter(n, r, seed):
        c.ball((x, size * 0.72, z), size * rnd.uniform(0.85, 1.1), mix(colour, "#d9a546", rnd.random() * 0.4), 2, 0.05, rnd.randint(0, 99), 0.5, yaw=yaw)
    return c


def pineapple(r=0.055, h=0.016):
    """A pineapple ring."""
    c = Clay()
    wob = lambda a, q, y: (q * (1 + (0.05 * math.cos(9 * a) if q > r * 0.7 else 0)), y)
    c.lathe([(r * 0.34, h), (r * 0.30, h * 0.4), (r * 0.36, 0), (r, 0), (r * 1.02, h * 0.5), (r * 0.94, h), (r * 0.62, h * 1.08), (r * 0.34, h)],
            ["#f0a81c", "#f0a81c", "#f0a81c", "#e2920f", "#f7b321", "#ffd84a", "#ffe681"], 27, wobble=wob, gloss=0.5)
    return c


def pineapple_bits(n=5, r=0.08, seed=0):
    c, rnd = Clay(), random.Random(seed)
    for x, _, z, yaw in scatter(n, r, seed):
        c.slice((x, 0.004 + rnd.uniform(0, 0.01), z), 0.042, 0.018, [(0.35, "#fff0a0"), (1, "#ffd23a")], 3, yaw=yaw, rim="#eda719", gloss=0.5)
    return c


def banana(r=0.036, h=0.016):
    return Clay().slice((0, 0, 0), r, h, [(0.22, "#e8c873"), (0.7, "#fff4c4"), (1, "#ffe48c")], 12, rim="#f2c94a")


def orange(r=0.062, h=0.012, half=False):
    return Clay().slice((0, 0, 0), r, h, [(0.84, "#fff0d2"), (1, "#ff9a1f")], 18, wedge=(0.1, 0.8, "#ffab2e", 8), rim="#f5820f", gloss=0.45)


def melon(size=0.07, colour="#ff5a52"):
    """A wedge of watermelon lying on its side."""
    c = Clay()
    for r0, r1, col in ((0, 0.80, colour), (0.80, 0.88, "#fbe9cf"), (0.88, 1.0, "#3c9a3f")):
        a = np.linspace(-0.62, 0.62, 9)
        for i in range(8):
            q = [(size * r * math.sin(t), y, size * r * math.cos(t)) for t in (a[i], a[i + 1]) for r in (r0, r1) for y in (0.0, size * 0.34)]
            up = [q[1], q[3], q[7], q[5]]
            c.add([up[0], up[1], up[2]], [[0, 1, 0]] * 3, col, 0.4).add([up[0], up[2], up[3]], [[0, 1, 0]] * 3, col, 0.4)
            if r1 == 1.0:
                n0, n1 = (math.sin(a[i]), 0, math.cos(a[i])), (math.sin(a[i + 1]), 0, math.cos(a[i + 1]))
                c.add([q[2], q[3], q[7]], [n0, n0, n1], "#2f7f36").add([q[2], q[7], q[6]], [n0, n1, n1], "#2f7f36")
        for s, e in ((-1, 0), (1, 8)):
            t = a[e]
            n = (s * math.cos(t), 0, -s * math.sin(t))
            q = [(size * r * math.sin(t), y, size * r * math.cos(t)) for r in (r0, r1) for y in (0.0, size * 0.34)]
            c.add([q[0], q[1], q[3]], [n] * 3, mix(col, "#7a1d18", 0.12), 0.3).add([q[0], q[3], q[2]], [n] * 3, mix(col, "#7a1d18", 0.12), 0.3)
    for x, z in ((-0.14, 0.45), (0.16, 0.5), (0.0, 0.62), (-0.03, 0.32)):
        c.ball((x * size, size * 0.345, z * size), (size * 0.035, size * 0.02, size * 0.065), "#2a1a16", 1)
    return c


def strawberry(size=0.042):
    c = Clay().ball((0, size * 0.72, 0), (size * 0.8, size * 0.78, size), "#ea2f3a", 2, 0.02, 1, gloss=0.6, spots=("#ff7d6a", 0.12))
    for k in range(5):
        c.leaf((0, size * 0.8, -size * 0.86), size * 0.75, size * 0.36, "#4aa83a", yaw=k * 72, pitch=-30, curl=0.4)
    return c


def peach(r=0.055, h=0.02):
    c = Clay()
    a = np.linspace(-1.15, 1.15, 9)
    path = [(r * math.sin(t), h, r * (math.cos(t) - 0.35)) for t in a]
    return c.tube(path, [0.004, 0.013, 0.018, 0.021, 0.022, 0.021, 0.018, 0.013, 0.004], ["#ffb45a", "#ffa24c", "#ff8f46", "#ffa24c", "#ffb45a", "#ff8f46", "#ffa24c", "#ffb45a"], 7, 0.5)


def ice(n=4, r=0.06, seed=0, size=0.032, y=0.0):
    c, rnd = Clay(), random.Random(seed)
    for x, _, z, yaw in scatter(n, r, seed):
        c.ball((x, y + size * 0.8, z), size, mix("#dff4ff", "#a9dcf5", rnd.random() * 0.6), 2, 0, 0, 0.32, yaw=yaw, pitch=rnd.uniform(-25, 25), roll=rnd.uniform(-25, 25), gloss=1.0)
    return c


def chocolate(n=3, size=0.034):
    c = Clay()
    for i in range(n):
        c.ball(((i - (n - 1) / 2) * size * 1.7, size * 0.5, 0), (size * 0.8, size * 0.36, size), "#5b3018", 2, 0, 0, 0.35, yaw=-18 + 16 * i, roll=8, gloss=0.6)
    return c


def drizzle(r=0.1, colour="#f0a01c", turns=5, thick=0.007, y=0.0, seed=0):
    rnd = random.Random(seed)
    path = [(-r + 2 * r * t, y + thick, r * 0.75 * math.sqrt(max(0.05, 1 - (2 * t - 1) ** 2)) * math.sin(t * turns * TAU + rnd.random())) for t in np.linspace(0, 1, turns * 8 + 1)]
    return Clay().tube(path, thick, colour, 6, 0.9)


def chilli(length=0.07, colour="#e0281c"):
    path = [(length * (t - 0.5), 0.011 + 0.012 * math.sin(math.pi * t), length * 0.16 * math.sin(2.4 * t)) for t in np.linspace(0, 1, 7)]
    c = Clay().tube(path, [0.010, 0.0115, 0.0115, 0.010, 0.008, 0.005, 0.0015], colour, 6, 0.8)
    return c.tube([path[0], (path[0][0] - 0.018, path[0][1] + 0.006, path[0][2])], 0.004, "#4c9a34", 5)


def roll(length=0.2, r=0.036, skin="#e9f1df", ends=("#7cc04f", "#ff9a62", "#fff6e0"), marks=(), gloss=0.5, bump=0.0, seed=0):
    """A rice-paper or fried roll along x. ends: the filling's colours at the cut. marks: [(x share, colour, length share)]
    what shows through the skin."""
    c = Clay().ball((0, r, 0), (length / 2, r, r), skin, 3, bump, seed, 0.62, gloss=gloss, spots=(mix(skin, "#8a4a12", 0.35), 0.18) if bump else None)
    for x, col, ln in marks:
        c.ball((x * length, r * 1.12, 0), (length * ln, r * 0.92, r * 0.72), mix(col, skin, 0.25), 2, 0.05, seed, 0.8, gloss=gloss)
    if ends:
        for s in (-1, 1):
            c.ball((s * length * 0.475, r, 0), (0.012, r * 0.86, r * 0.86), ends[-1], 1)
            for k, col in enumerate(ends[:-1]):
                a = TAU * k / max(1, len(ends) - 1) + 0.6
                c.ball((s * (length * 0.475 + 0.006), r + r * 0.42 * math.sin(a), r * 0.42 * math.cos(a)), (0.012, r * 0.42, r * 0.42), col, 1)
    return c


def dip(colour="#c8431f", r=0.075, bits="#ffd27a"):
    """A little dish of dipping sauce."""
    if not DISHES:
        return Clay()
    c = Clay().lathe([(0, 0), (r * 0.6, 0), (r, 0.03), (r * 1.02, 0.036), (r * 0.9, 0.034), (r * 0.82, 0.026)], "#ffffff", 18, gloss=0.8)
    c.lathe([(r * 0.86, 0.028), (0, 0.029)], colour, 18, gloss=1.0)
    for x, _, z, _ in scatter(5, r * 0.6, 3):
        c.ball((x, 0.03, z), 0.007, bits, 0)
    return c


def bun(r=0.105, colour="#fff6e6", seed=0, mark=None, pleats=True):
    """A steamed bun."""
    wob = (lambda a, q, y: (q * (1 + 0.05 * math.sin(9 * a) * min(1, y / (r * 0.7))), y)) if pleats else None
    c = Clay().lathe([(r * 0.72, 0.0), (r * 0.98, r * 0.16), (r, r * 0.38), (r * 0.82, r * 0.70), (r * 0.45, r * 0.92), (r * 0.16, r * 0.99), (0.0, r * 0.93)], colour, 27, wobble=wob, gloss=0.25)
    if mark:
        c.ball((0, r * 0.95, 0), (r * 0.16, r * 0.06, r * 0.16), mark, 1, gloss=0.3)
    return c


def glass(drink, h=0.34, r=0.14, foam=None, layers=(), straw="#ff5f57"):
    """A tall drink, shaped like the game's glass (DRINK times as big). layers: [(share of the height, colour)] from the
    bottom up, over the main colour."""
    c = Clay()
    rad = lambda t: r * (0.64 + 0.36 * t)
    stops = [0.0] + [s for s, _ in layers] + [0.86]
    cols = [rgb(col) for _, col in layers] + [rgb(drink)]
    pts, seg = [(0, 0.012), (rad(0) * 0.96, 0.012)], ["#dbeef5"]
    for a, b, col in zip(stops, stops[1:], cols):
        for k in range(1, 4):
            t = a + (b - a) * k / 3
            pts.append((rad(t) * 0.985, max(0.02, t * h))); seg.append(mix(col, "#ffffff", 0.10 if k == 2 else 0.0))
    top = pts[-1][1]
    pts.append((0, top)); seg.append(mix(foam or drink, "#ffffff", 0.25))
    c.lathe(pts, seg, 20, gloss=0.9)
    if SHELL:                                                                    # a thick foot and a rim
        c.lathe([(0, 0), (rad(0), 0.0), (rad(0) * 1.0, 0.02)], "#e4f3f8", 20, gloss=1.0)
        c.lathe([(rad(0.86), top - 0.004), (rad(1), h), (rad(1) * 0.93, h + 0.004), (rad(0.86) * 0.93, top)], "#e9f6fb", 20, gloss=1.0)
    if straw and DISHES:
        c.tube([(0.02, top - 0.01, 0.0), (0.075, h * 1.32, 0.03)], 0.0105, straw, 7, 0.6)
    return c


def cup_top(h=0.34):
    """Height of a glass's drink, where ice and fruit go."""
    return 0.86 * h


# ---- from the mountains
def sausage(length=0.22, r=0.034, colour="#b5492e", cuts=3, bend=0.12):
    """A sausage along x, with cuts where the skin burst."""
    t = np.linspace(-1, 1, 11)
    path = [(length / 2 * k, r, -length * bend * k * k) for k in t]
    c = Clay().tube(path, [r * math.sqrt(max(0.05, 1 - abs(k) ** 7)) for k in t], colour, 9, 0.6)
    for k in np.linspace(-0.5, 0.5, cuts):
        c.ball((length / 2 * k, r * 1.86, -length * bend * k * k), (r * 0.22, r * 0.2, r * 0.75), mix(colour, "#f3b083", 0.6), 1, yaw=24)
    return c


def bacon(length=0.26, w=0.062, lean="#a8402c", fat="#f2cfae", seed=0):
    """A wavy rasher along x."""
    x, half = np.linspace(-1, 1, 19), np.array([-1, -0.45, -0.1, 0.25, 0.6, 1]) * w / 2
    top = np.array([[(length / 2 * k, 0.016 + 0.013 * math.sin(7.5 * k + seed), z + 0.012 * math.sin(3 * k + seed)) for z in half] for k in x])
    col = np.tile(np.array([rgb(q) for q in (fat, lean, mix(lean, fat, 0.65), lean, fat)]), (len(x) - 1, 1, 1))
    up = np.zeros_like(top); up[..., 1] = 1
    return Clay().grid(top, col, 0.45, normals=up).grid(top - (0, 0.007, 0), mix(lean, "#5e2a1c", 0.3), 0.2, normals=-up)


def salmon(length=0.2, w=0.1, flesh="#f58a5c", line="#ffd0ae", skin="#8d9aa3"):
    """A fillet along x: stripes of fat, skin on the far side."""
    c = Clay().ball((0, 0.03, 0), (length / 2, 0.032, w / 2), flesh, 3, 0.03, 2, 0.75, gloss=0.4)
    c.ball((0, 0.026, w * 0.43), (length * 0.46, 0.026, w * 0.10), skin, 2, 0, 0, 0.7, gloss=0.6)
    for i in range(5):
        x = (i - 2) * length * 0.18
        c.tube([(x - 0.014, 0.0585, -w * 0.36), (x + 0.012, 0.0635, 0.0), (x - 0.006, 0.0585, w * 0.34)], 0.0035, line, 4, 0.3)
    return c


def cheese(size=0.1, colour="#ffc93c"):
    """A wedge with holes, its tip to the chef."""
    h, c = size * 0.62, Clay()
    a, b, t = (-size * 0.5, size * 0.5), (size * 0.5, size * 0.5), (0.0, -size * 0.75)
    for p, q in ((t, b), (b, a), (a, t)):
        n = np.array([q[1] - p[1], 0, p[0] - q[0]]); n = n / np.linalg.norm(n)
        f = [(p[0], 0, p[1]), (q[0], 0, q[1]), (q[0], h, q[1]), (p[0], h, p[1])]
        side = mix(colour, "#e8a21c", 0.35 if q != a else 0.8)
        c.add([f[0], f[1], f[2]], [n] * 3, side, 0.3).add([f[0], f[2], f[3]], [n] * 3, side, 0.3)
    c.add([(a[0], h, a[1]), (b[0], h, b[1]), (t[0], h, t[1])], [(0, 1, 0)] * 3, mix(colour, "#ffffff", 0.18), 0.3)
    for x, z, r in ((-0.14, 0.22, 0.10), (0.16, 0.10, 0.075), (0.0, -0.22, 0.07), (0.2, 0.34, 0.05)):
        c.ball((x * size, h, z * size), (r * size, 0.003, r * size), "#e09a1c", 1)
    return c


def melted(r=0.09, colour="#ffd257", seed=0, y=0.0):
    """Cheese that ran out flat."""
    wob = lambda a, q, h: (q * (1 + 0.18 * math.sin(3 * a + seed) + 0.10 * math.sin(5 * a + 2 * seed)), h)
    return Clay().lathe([(r, y), (r * 0.96, y + 0.008), (r * 0.6, y + 0.013), (0, y + 0.014)], [mix(colour, "#e8961c", 0.45), colour, mix(colour, "#ffffff", 0.2)], 20, gloss=0.7, wobble=wob)


def beans(n=14, r=0.1, seed=0, colour="#a63d22", size=0.017, y=0.0):
    c, rnd = Clay(), random.Random(seed)
    for x, _, z, yaw in scatter(n, r, seed):
        c.ball((x, y + size * 0.7 + rnd.uniform(0, size * 0.7), z), (size * 1.35, size * 0.8, size * 0.85), mix(colour, "#e8906a", rnd.random() * 0.3), 1, yaw=yaw, gloss=0.7)
    return c


def apple(r=0.06, colour="#8cc63f"):
    c = Clay().lathe([(0, 0.004), (r * 0.5, 0.0), (r * 0.92, r * 0.5), (r, r), (r * 0.8, r * 1.5), (r * 0.4, r * 1.66), (0, r * 1.45)], [colour, colour, mix(colour, "#f7c04a", 0.12), colour, mix(colour, "#f7c04a", 0.3), mix(colour, "#7a4a1c", 0.4)], 18, gloss=0.7)
    c.tube([(0, r * 1.4, 0), (r * 0.12, r * 1.95, 0)], r * 0.07, "#6b4423", 5)
    return c.leaf((r * 0.08, r * 1.75, 0), r * 0.9, r * 0.5, "#5cb03c", yaw=60, curl=0.2)


def apple_slices(n=5, r=0.055, spread=0.034, skin="#8cc63f"):
    """A fan of slices leaning on each other along x."""
    one = Clay()
    a = np.linspace(-1.25, 1.25, 9)
    for s in (-1, 1):
        pts = np.array([[(s * 0.007 * (1 - q * 0.4), r * q * math.cos(t), r * q * math.sin(t)) for q in (0.0, 0.5, 1.0)] for t in a])
        one.grid(pts, "#fff3c9", 0.3, normals=np.tile((float(s), 0.0, 0.0), (*pts.shape[:2], 1)))
    one.tube([(0, r * math.cos(t), r * math.sin(t)) for t in a], 0.0075, skin, 5, 0.6)
    c = Clay()
    for i in range(n):
        c.put(one, ((i - (n - 1) / 2) * spread, 0.006, 0), roll=-38)
    return c


def cherry(size=0.03, n=2):
    """Cherries on their stalks, which meet above."""
    c = Clay()
    for i in range(n):
        x = (i - (n - 1) / 2) * size * 2.3
        c.ball((x, size, 0), size, "#c3142d", 2, 0.02, i, gloss=1.0).ball((x - size * 0.35, size * 1.5, -size * 0.55), size * 0.2, "#ff9aa5", 0)
        c.tube([(x, size * 1.8, 0), (x * 0.6, size * 3.0, size * 0.3), (0, size * 3.9, size * 0.5)], size * 0.09, "#5d8a34", 4)
    return c


def grapes(n=12, r=0.022, colour="#6a2c86", length=0.13):
    """A bunch lying along z, its stalk away from the chef."""
    c, rnd = Clay(), random.Random(n)
    for i in range(n):
        t = (i + 0.5) / n
        a = i * 2.4
        w = length * 0.38 * math.sqrt(t)
        c.ball((w * math.cos(a), r + r * 0.9 * (1 + math.sin(a)) * math.sqrt(t), length * (t - 0.5)), r, mix(colour, "#c78ae0", rnd.random() * 0.25), 2 if n < 9 else 1, gloss=0.9)
    c.tube([(0, r * 1.5, length * 0.45), (0.004, r * 2, length * 0.75)], r * 0.16, "#7a5a2c", 5)
    return c.leaf((0, r * 2, length * 0.55), length * 0.5, length * 0.42, "#6fae3c", yaw=40, pitch=-15, curl=0.2)


def blackberry(size=0.036, colour="#3d1c4f"):
    c = Clay()
    for i in range(15):
        y = 1 - 2 * (i + 0.5) / 15
        q, a = math.sqrt(1 - y * y), i * 2.4
        c.ball((size * 0.72 * q * math.cos(a), size * 0.85 + size * 0.7 * y, size * 0.72 * q * math.sin(a)), size * 0.36, mix(colour, "#8a4aa8", 0.22 * (i % 3)), 1, gloss=0.9)
    for k in range(4):
        c.leaf((0, size * 1.6, 0), size * 0.6, size * 0.3, "#5cb03c", yaw=k * 90, curl=0.25)
    return c


def stick(length=0.5, r=0.006, colour="#d9b070"):
    """A bamboo skewer along x, pointed at the left."""
    return Clay().tube([(-length / 2, 0, 0), (-length * 0.44, 0, 0), (length / 2, 0, 0)], [r * 0.2, r, r], colour, 5)


def chunk(size, colour, seed=0, char="#4a2114"):
    """A grilled cube, round a skewer along z, with marks of the grid on top."""
    x, y, z = np.broadcast_to(size, 3)
    c = Clay().ball((0, 0, 0), size, colour, 2, 0.05, seed, 0.45, gloss=0.35)
    for k in (-0.4, 0.4) if char else ():
        for up in (-1, 1):
            c.ball((0, up * y * 0.95, k * z), (x * 0.8, y * 0.09, z * 0.12), char, 1, box=0.6)
    return c


def cob(length=0.22, r=0.055, colour="#ffd03a", dark="#e0a01c"):
    """A piece of a cob round a skewer along z."""
    c, n = Clay().tube([(0, 0, -length / 2), (0, 0, length / 2)], r * 0.86, "#f1d58a", 10), max(3, round(length / 0.034))
    for i in range(n):
        for k in range(10):
            a = TAU * k / 10 + 0.31 * (i % 2)
            c.ball((r * 0.86 * math.cos(a), r * 0.86 * math.sin(a), ((i + 0.5) / n - 0.5) * length), (r * 0.3, r * 0.3, length / n * 0.55), colour if (i * 3 + k) % 7 else dark, 0, box=0.7, gloss=0.5)
    return c


def bamboo(length=0.36, r=0.042, colour="#8a9a4a", inside="#fffdf0"):
    """A tube of bamboo along x, open at the right, filled."""
    c = Clay().tube([(-length / 2, r, 0), (length / 2, r, 0)], r, colour, 14, 0.3, cap=False)
    for x in (-length * 0.47, length * 0.1):
        c.tube([(x - 0.006, r, 0), (x + 0.006, r, 0)], r * 1.1, mix(colour, "#5f6b2c", 0.4), 14, 0.3)
    c.ball((length / 2 - 0.002, r, 0), (0.012, r * 0.9, r * 0.9), inside, 2, 0.05, 3)
    return c.ball((-length / 2, r, 0), (0.004, r * 0.95, r * 0.95), mix(colour, "#e6e0a0", 0.5), 1)


def patty(r=0.085, h=0.028, colour="#dc9238", seed=0, spots="#b8651d", share=0.14):
    return Clay().ball((0, h * 0.85, 0), (r, h, r), colour, 3, 0.05, seed, gloss=0.35, spots=(spots, share))


def crust(r=0.2, h=0.075, colour="#dfa24c"):
    """The bottom and the crimped edge of a pie; its filling goes on at y = h * 0.8."""
    wob = lambda a, q, y: (q * (1 + (0.035 * math.sin(16 * a) if y > h * 0.7 else 0)), y)
    return Clay().lathe([(r * 0.82, 0), (r * 0.96, h * 0.8), (r * 1.06, h * 0.95), (r * 1.02, h * 1.15), (r * 0.9, h * 1.1), (r * 0.86, h * 0.8)], [mix(colour, "#8a4a1c", 0.3), colour, mix(colour, "#ffe0a0", 0.35), mix(colour, "#ffe0a0", 0.2), colour], 48, gloss=0.35, wobble=wob)


def pie(filling, *fruit, r=0.2, lattice=True):
    """fruit: (model, x, z, yaw, height) laid on the filling."""
    h = 0.075 * r / 0.2
    c = crust(r, h).lathe([(r * 0.9, h * 0.82), (0, h * 0.92)], filling, 24, gloss=0.8)
    for m, x, z, yaw, up in fruit:
        c.put(m, (x, h * 0.9 + up, z), yaw=yaw)
    for k in (-0.5, 0.0, 0.5) if lattice else ():
        w = r * 0.9 * math.sqrt(1 - k * k)
        for turn in (0, 90):
            c.put(Clay().ball((0, 0, 0), (w, r * 0.03, r * 0.055), "#eebb68", 2, 0.04, 1, 0.6, gloss=0.35), (k * r if turn else 0, h * (1.12 if turn else 1.05), 0 if turn else k * r), yaw=turn)
    return c


def cake(r=0.19, h=0.1, side="#e0a14a", top="#f4c877", cream=None, layers=()):
    """A round cake. layers: [(height share, colour)] bands on its side; cream: what covers the top and runs over the edge."""
    c = Clay().lathe([(r * 0.97, 0), (r, h * 0.1), (r, h * 0.88), (r * 0.94, h), (0, h * 1.02)], [mix(side, "#7a4218", 0.3), side, mix(side, top, 0.5), top], 30, gloss=0.25)
    for t, colour in layers:
        c.lathe([(r * 1.003, h * t - 0.006), (r * 1.012, h * t), (r * 1.003, h * t + 0.006)], colour, 30, gloss=0.4)
    if cream:
        wob = lambda a, q, y: (q, y - 0.022 * (1 + math.sin(7 * a) + 0.4 * math.sin(3 * a)) if q > r * 1.005 else y)
        c.lathe([(r * 1.02, h * 0.8), (r * 1.015, h * 1.0), (r * 0.9, h * 1.09), (0, h * 1.1)], cream, 42, gloss=0.6, wobble=wob)
    return c


def swirl(r=0.03, colour="#fffaf0"):
    """A dab of cream."""
    return Clay().lathe([(r, 0), (r * 1.05, r * 0.4), (r * 0.7, r * 0.8), (r * 0.72, r * 1.0), (r * 0.35, r * 1.4), (0, r * 1.8)], colour, 12, gloss=0.4, wobble=lambda a, q, y: (q * (1 + 0.10 * math.sin(6 * a + 40 * y)), y))


def blossoms(n=5, r=0.05, seed=0, colour="#f29ac0", size=0.016):
    """Buckwheat flowers."""
    c = Clay()
    for x, _, z, yaw in scatter(n, r, seed):
        for k in range(5):
            a = TAU * k / 5 + yaw
            c.ball((x + size * 0.75 * math.cos(a), 0.008, z + size * 0.75 * math.sin(a)), (size * 0.55, size * 0.25, size * 0.55), mix(colour, "#ffffff", 0.25 * (k % 2)), 0)
        c.ball((x, 0.012, z), size * 0.3, "#fff0a0", 0)
    return c


def iron_plate(r=0.3):
    """The hot black plate that eggs come to the table on."""
    if not DISHES:
        return Clay()
    c = Clay().lathe([(r * 0.9, 0), (r, 0.03), (r * 0.985, 0.04), (r * 0.9, 0.016), (0, 0.014)], ["#2b2b30", "#4a4a52", "#3a3a40", "#34343a"], 30, gloss=0.7)
    for s in (-1, 1):
        c.ball((s * r * 1.04, 0.032, 0), (0.035, 0.01, 0.06), "#3a3a40", 1, box=0.6, gloss=0.6)
    return c
