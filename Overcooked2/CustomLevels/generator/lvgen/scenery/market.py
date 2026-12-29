"""The floating market round the kitchen, modelled with lvgen.clay: boats full of goods, sellers in conical hats, stilt
houses, river plants, the kitchen's own deck. 1 unit = 1 m (a tile is 1.2 m, a chef about 1.3 m tall); y = 0 is the
waterline, but the deck's top is y = 0. Bows and house fronts point to -z."""
import math
import random

import numpy as np

from lvgen.clay import Clay, TAU, mix, rgb

WOOD = ("#a9713f", "#9a6336", "#b57d48", "#8d5a30", "#a56c3c")


def box(c, at, size, colour, yaw=0, pitch=0, roll=0, gloss=0.1, bottom=False):
    """A block standing on `at` (middle of its underside)."""
    x, y, z = (v / 2 for v in size)
    s = Clay()
    for n, a, b in (((0, 1, 0), (1, 0, 0), (0, 0, 1)), ((1, 0, 0), (0, 1, 0), (0, 0, 1)), ((-1, 0, 0), (0, 1, 0), (0, 0, 1)),
                    ((0, 0, 1), (1, 0, 0), (0, 1, 0)), ((0, 0, -1), (1, 0, 0), (0, 1, 0)), ((0, -1, 0), (1, 0, 0), (0, 0, 1)))[:6 if bottom else 5]:
        n, a, b, k = np.array(n, float), np.array(a, float), np.array(b, float), np.array([x, y, z])
        q = [(n + i * a + j * b) * k + (0, y, 0) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        s.add([[q[0], q[1], q[2]], [q[0], q[2], q[3]]], np.tile(n, (2, 3, 1)), colour, gloss)
    return c.put(s, at, yaw, pitch, roll)


def globe(r, colour, n=12, m=7, squash=(1, 1, 1), gloss=0.3):
    """A ball on the ground whose colour(u, v) varies: u goes round 0..1, v from the foot 0..1 up."""
    a, e = np.linspace(0, TAU, n + 1), np.linspace(-math.pi / 2, math.pi / 2, m + 1)
    nor = np.array([[(math.cos(t) * math.cos(p), math.sin(t), math.cos(t) * math.sin(p)) for t in e] for p in a])
    s = np.asarray(squash, float) * r
    col = np.array([[rgb(colour((i + 0.5) / n, (j + 0.5) / m)) for j in range(m)] for i in range(n)])
    return Clay().grid(nor * s + (0, s[1], 0), col, gloss, normals=nor)


# ---- goods
def watermelon(r=0.17):
    return globe(r, lambda u, v: "#2c6b2f" if int(u * 12) % 2 else "#6fb04a", 12, 6, (1.15, 1, 1))


def pumpkin(r=0.17):
    c = globe(r, lambda u, v: "#e88a1e" if int(u * 14) % 2 else "#d8741a", 14, 5, (1.1, 0.72, 1.1))
    return c.tube([(0, r * 1.35, 0), (0.02, r * 1.75, 0)], r * 0.14, "#5f7a33", 5)


def coconut(r=0.14):
    return globe(r, lambda u, v: mix("#7fb247", "#5d9438", (int(u * 9) % 2) * 0.6), 9, 5, (1, 1.12, 1))


def pineapple(r=0.11):
    c = globe(r, lambda u, v: "#e0a02a" if (int(u * 10) + int(v * 7)) % 2 else "#c27d1f", 10, 7, (1, 1.35, 1))
    for i in range(7):
        c.leaf((0, r * 2.55, 0), r * (2.2 if i < 5 else 2.6), r * 0.62, "#5aa345", yaw=i * 72 + 30 * (i > 4), pitch=-52 - 22 * (i > 4), curl=0.15, n=3)
    return c


def cabbage(r=0.15):
    c = globe(r, lambda u, v: mix("#a9d873", "#e2f2b4", v), 9, 5, (1, 0.8, 1))
    for i in range(5):
        c.leaf((0, 0.03, 0), r * 1.35, r * 1.4, "#7cbf52", "#d6efab", yaw=i * 72, pitch=-38, curl=0.3, wave=0.04, n=4)
    return c


def fruit(colour, r=0.085):
    return globe(r, lambda u, v: mix(colour, "#ffffff", 0.18 * (v > 0.7)), 8, 5)


def dragonfruit(r=0.1):
    c = globe(r, lambda u, v: "#e23a7f", 8, 5, (1, 1.2, 1))
    for i in range(6):
        c.leaf((0.7 * r * math.cos(i), r * (0.8 + 0.25 * (i % 3)), 0.7 * r * math.sin(i)), r * 0.8, r * 0.4, "#8fce5a", yaw=90 - math.degrees(i), pitch=-45, curl=0, n=2)
    return c


def bananas(n=6, colour="#f4c92f"):
    c = Clay()
    for i in range(n):
        a = -0.75 + 1.5 * i / (n - 1)
        c.tube([(0.03 * math.sin(a), 0.16, 0), (0.12 * math.sin(a), 0.12, -0.06), (0.19 * math.sin(a), 0.03, -0.1), (0.21 * math.sin(a), -0.05, -0.08)],
               [0.018, 0.031, 0.031, 0.012], [colour, colour, mix(colour, "#6b5a1a", 0.35)], 5, 0.3)
    return c


def flowers(colour="#f7b51e", n=9, r=0.17):
    """A bucket of flowers."""
    c = Clay().lathe([(0.10, 0), (0.14, 0.2), (0.12, 0.2)], "#8d99a6", 8)
    rnd = random.Random(n)
    for i in range(n):
        q, a = r * math.sqrt((i + 0.5) / n), i * 2.4
        c.ball((q * math.cos(a), 0.30 + rnd.uniform(-0.03, 0.05) - q * 0.25, q * math.sin(a)), (0.062, 0.045, 0.062), mix(colour, "#ffffff", rnd.uniform(0, 0.25)), 1)
    for i in range(6):
        c.leaf((0, 0.18, 0), 0.24, 0.10, "#4c9a3c", yaw=i * 60, pitch=-32, curl=0.1, n=3)
    return c


GOODS = dict(melon=(watermelon, 0.31), pumpkin=(pumpkin, 0.34), coconut=(coconut, 0.27), pineapple=(pineapple, 0.24), cabbage=(cabbage, 0.31),
             orange=(lambda: fruit("#ff9320"), 0.16), mango=(lambda: fruit("#ffc13a", 0.09), 0.17), tomato=(lambda: fruit("#e8402c", 0.08), 0.15), dragonfruit=(dragonfruit, 0.2),
             lime=(lambda: fruit("#8bc83f", 0.075), 0.145), banana=(bananas, 0.3), marigold=(lambda: flowers("#f7a51e"), 0.38), lotus=(lambda: flowers("#f38bb6"), 0.38), daisy=(lambda: flowers("#fff3e0", 10), 0.38))


def heap(kind, w, d, layers=2, seed=0):
    """Goods piled on a w x d rectangle."""
    make, step = GOODS[kind]
    one, rnd, c = make(), random.Random(seed), Clay()
    for k in range(layers):
        ww, dd = w - step * k, d - step * k
        nx, nz = max(1, int(ww / step)), max(1, int(dd / step))
        if k and (ww < step * 0.9 or dd < step * 0.9):
            break
        for i in range(nx):
            for j in range(nz):
                c.put(one, ((i - (nx - 1) / 2) * step + rnd.uniform(-0.02, 0.02), k * step * 0.68, (j - (nz - 1) / 2) * step + rnd.uniform(-0.02, 0.02)), yaw=rnd.uniform(0, 360), scale=rnd.uniform(0.92, 1.06))
    return c


def tray(kind, r=0.34, seed=0, layers=2):
    """A round bamboo tray of goods."""
    c = Clay().lathe([(r * 0.8, 0.0), (r, 0.10), (r * 1.04, 0.10), (r * 0.98, 0.05), (0, 0.045)], ["#c99a56", "#e3bd79", "#b98a4a", "#d8b47a"], 14)
    return c.put(heap(kind, r * 1.35, r * 1.35, layers, seed), (0, 0.05, 0))


# ---- people
def seller(shirt="#7a4a9a", skin="#e8b48a", sitting=True, trousers="#2d2a35", hat="#f0dfae", wave=0):
    """Someone in a conical hat, looking to -z."""
    c = Clay()
    y = 0.16 if sitting else 0.42
    if sitting:
        for s in (-1, 1):
            c.tube([(0.10 * s, 0.14, 0.02), (0.17 * s, 0.17, -0.20), (0.05 * s, 0.07, -0.26)], [0.085, 0.075, 0.06], trousers, 6)
    else:
        for s in (-1, 1):
            c.tube([(0.09 * s, 0.05, 0), (0.10 * s, 0.42, 0)], [0.07, 0.085], trousers, 6)
            c.ball((0.09 * s, 0.035, -0.04), (0.07, 0.04, 0.11), skin, 1)
    c.lathe([(0.17, y), (0.20, y + 0.10), (0.18, y + 0.30), (0.10, y + 0.42), (0, y + 0.44)], shirt, 10, squash=0.8)
    for s in (-1, 1):
        up = wave and s == wave
        hand = (0.40, y + 0.62, -0.10) if up else (0.17, y + 0.10, -0.24)
        elbow = (0.34, y + 0.34, -0.04) if up else (0.27, y + 0.20, -0.06)
        c.tube([(0.15 * s, y + 0.34, 0), (elbow[0] * s, elbow[1], elbow[2]), (hand[0] * s, hand[1], hand[2])], [0.062, 0.055, 0.04], [shirt, skin], 6)
        c.ball((hand[0] * s, hand[1], hand[2]), 0.05, skin, 1)
    h = y + 0.60
    c.ball((0, h, 0), (0.185, 0.19, 0.18), skin, 2)
    c.ball((0, h + 0.02, 0.045), (0.195, 0.19, 0.17), "#2a2020", 2)
    for s in (-1, 1):
        c.ball((0.07 * s, h + 0.01, -0.17), (0.022, 0.032, 0.015), "#1d1a1a", 1)
        c.ball((0.115 * s, h - 0.05, -0.145), (0.032, 0.02, 0.015), "#f29a86", 1)
    c.lathe([(0, h + 0.10), (0.41, h + 0.06), (0.42, h + 0.075), (0.21, h + 0.24), (0.02, h + 0.40), (0, h + 0.40)], ["#b7995e", "#c9ab6c", hat, mix(hat, "#ffffff", 0.15), hat], 16)
    return c


# ---- boats
def hull(length=5.0, beam=1.3, depth=0.42, lift=0.45, colour="#8a5a33", inside="#b98a55", trim="#5f3b20", stripe=None, blunt=2.4):
    """An open boat along z, afloat: y = 0 is the waterline. Returns the model and the height of its floor."""
    c = Clay()
    us, draft = np.linspace(-1, 1, 19), depth * 0.35
    half = lambda u: beam / 2 * max(0.0, 1 - abs(u) ** blunt) ** 0.62 + 0.05
    sheer = lambda u: depth - draft + lift * abs(u) ** 3
    keel = lambda u: -draft + (lift + draft) * 0.92 * abs(u) ** 5

    def shell(k, dy=0.0):
        pts = []
        for u in us:
            h, top, low = half(u) * k, sheer(u), keel(u) + dy
            low = min(low, top - 0.03)
            pts.append([(s * h * w, low + (top - low) * t, u * length / 2 * (1 - 0.02 * (1 - k))) for s, w, t in
                        ((-1, 1, 1), (-1, 0.94, 0.55), (-1, 0.70, 0.12), (0, 0, 0), (1, 0.70, 0.12), (1, 0.94, 0.55), (1, 1, 1))])
        return np.array(pts)
    out, mid = shell(1.0), np.array([rgb(stripe or colour), rgb(colour), rgb(trim), rgb(trim), rgb(colour), rgb(stripe or colour)])
    n = np.gradient(out, axis=1); m = np.gradient(out, axis=0)
    nor = np.cross(m, n); nor /= np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-9)
    axis = np.stack([np.zeros(len(us)), np.array([sheer(u) + 0.2 for u in us]), us * length / 2], 1)[:, None]
    nor *= np.sign(np.einsum("ijk,ijk->ij", nor, out - axis))[..., None]
    c.grid(out, np.tile(mid, (len(us) - 1, 1, 1)), 0.2, normals=nor)
    inn = shell(0.90, 0.05)
    c.grid(inn, inside, 0.1, normals=-nor)
    for s in (-1, 1):
        c.tube([(s * half(u) * 0.97, sheer(u) + 0.01, u * length / 2) for u in us], 0.035, trim, 5)
    floor = -draft + 0.10
    zs = np.linspace(-0.62, 0.62, 8) * length / 2
    c.grid(np.array([[(x * half(z / length * 2) * 0.80, floor, z) for x in (-1, 1)] for z in zs]), np.array([[rgb(mix(inside, trim, 0.25 * (i % 2)))] for i in range(7)]), 0.1, normals=np.tile((0, 1, 0), (8, 2, 1)))
    for u in (-0.72, 0.72):                                      # thwarts
        box(c, (0, sheer(u) - 0.09, u * length / 2), (half(u) * 1.85, 0.05, 0.26), mix(inside, "#ffffff", 0.1))
    return c, floor


def eyes(c, length, beam, y, r=0.10):
    """The eyes painted on a Mekong boat's bow."""
    for s in (-1, 1):
        c.ball((s * beam * 0.30, y, -length * 0.435), (0.05, r, r * 1.35), "#ffffff", 2).ball((s * beam * 0.325, y, -length * 0.444), (0.045, r * 0.6, r * 0.7), "#1d1a1a", 1)
    return c


def sampan(goods, shirt="#7a4a9a", colour="#8a5a33", stripe=None, seed=0, pole=None, standing=False):
    """A little trading boat: goods = kinds from bow to stern, the seller at the back."""
    length, beam = 4.6, 1.25
    c, floor = hull(length, beam, colour=colour, stripe=stripe)
    room = length * 0.50 / len(goods)
    for i, kind in enumerate(goods):
        z = -length * 0.30 + room * (i + 0.5)
        c.put(heap(kind, 0.82, room * 0.92, 2, seed + i), (0, floor, z))
    c.put(seller(shirt, sitting=not standing), (0, floor + (0.12 if not standing else 0), length * 0.29))
    c.tube([(0.42, 0.95 if standing else 0.62, length * 0.24), (0.85, -0.18, length * 0.40)], 0.026, "#c49a5c", 5)       # the oar
    c.ball((0.86, -0.16, length * 0.405), (0.03, 0.16, 0.09), "#b98a4a", 1, pitch=20)
    if pole:                                                      # a cay beo: what hangs on the pole is what the boat sells
        c.tube([(-0.30, floor, -length * 0.36), (-0.30, 2.5, -length * 0.40)], [0.035, 0.02], "#cdb06a", 5)
        make = GOODS[pole][0]()
        for k in range(3):
            y = 2.38 - 0.42 * k
            c.tube([(-0.30, y + 0.12, -length * 0.395), (-0.30 + 0.09 * (-1) ** k, y - 0.05, -length * 0.395)], 0.008, "#6b5a3a", 3)
            c.put(make, (-0.30 + 0.10 * (-1) ** k, y - 0.32, -length * 0.395), yaw=50 * k, scale=0.95)
    return c


def barge(goods, colour="#7c4a2a", roof="#c9a25e", stripe="#c23b2a", seed=0):
    """A big trading boat with a rounded bamboo roof, a red bow and eyes."""
    length, beam = 8.4, 2.3
    c, floor = hull(length, beam, 0.85, 0.75, colour, stripe=stripe, blunt=2.8)
    eyes(c, length, beam, 0.88, 0.13)
    z0, z1, w, h = 0.3, 3.0, 1.02, 1.55                             # the roof
    a = np.linspace(0, math.pi, 11)
    for k, shade in ((1.0, 1), (0.96, -1)):
        zs = np.linspace(z0, z1, 10)
        pts = np.array([[(-math.cos(t) * w * k, 0.62 + math.sin(t) * (h - 0.62) * k, z) for t in a] for z in zs])
        nor = np.array([[(-math.cos(t) * shade, math.sin(t) * shade, 0) for t in a] for _ in zs])
        col = np.array([[rgb(mix(roof, "#7a5a2c", 0.12 * ((i + j) % 2) + 0.35 * (shade < 0) + 0.3 * (i % 3 == 2))) for j in range(10)] for i in range(9)])
        c.grid(pts, col, 0.1, normals=nor)
    for z in (z0, z1):
        c.tube([(-math.cos(t) * w, 0.62 + math.sin(t) * (h - 0.62), z) for t in a], 0.045, "#8a5f2d", 5)
    room = length * 0.36 / len(goods)
    for i, kind in enumerate(goods):
        c.put(heap(kind, 1.6, room * 0.92, 3, seed + i), (0, floor + 0.12, -length * 0.33 + room * (i + 0.5)))
    c.put(seller("#2f6f9a", sitting=False), (0.35, floor + 0.25, 3.55))
    return c.put(seller("#c2553f", hat="#f3e6bd"), (-0.35, floor + 0.38, 0.12))


# ---- the banks
def lantern(r=0.2, colour="#e2382c"):
    c = globe(r, lambda u, v: mix(colour, "#ffd27a", 0.35 * (abs(v - 0.5) < 0.2)), 10, 6, (1, 0.92, 1), 0.4)
    c.lathe([(r * 0.42, 0), (r * 0.42, r * 0.10), (r * 0.36, r * 0.12)], "#f2b632", 8).lathe([(r * 0.36, r * 1.74), (r * 0.4, r * 1.76), (r * 0.4, r * 1.9), (0, r * 1.92)], "#f2b632", 8)
    return c.tube([(0, 0, 0), (0, -r * 1.1, 0)], [r * 0.05, r * 0.12], "#f2b632", 5)


def garland(a, b, n=6, sag=0.5, colours=("#e2382c", "#f7a51e", "#f0567f", "#3f9ed0", "#6dbb45"), r=0.17):
    """Lanterns on a string between two points."""
    a, b = np.array(a, float), np.array(b, float)
    at = lambda t: a + (b - a) * t - (0, 4 * sag * t * (1 - t), 0)
    c = Clay().tube([at(t) for t in np.linspace(0, 1, 2 * n + 1)], 0.012, "#5a4632", 4)
    for i in range(n):
        c.put(lantern(r, colours[i % len(colours)]), at((i + 0.5) / n) - (0, r * 1.95, 0))
    return c


def house(w=5.0, d=3.6, wall="#4fa3a5", roof="#b5533a", trim="#f3e3c0", seed=0, shop=None, thatch=False):
    """A house on stilts: front to -z, a veranda before it, floor at y = 0.9."""
    c, rnd, fl, h = Clay(), random.Random(seed), 0.9, 2.3
    for x in np.linspace(-w / 2 + 0.2, w / 2 - 0.2, 4):
        for z in (-d / 2 - 1.1, -d / 2 + 0.1, d / 2 - 0.2):
            c.tube([(x, -0.8, z), (x, fl, z)], 0.085, "#6b4a2d", 6)
    n = int((d + 1.4) / 0.3)
    for i in range(n):                                            # the floor, boards along x
        box(c, (rnd.uniform(-0.05, 0.05), fl - 0.08, -d / 2 - 1.3 + (i + 0.5) * (d + 1.4) / n), (w + 0.2, 0.10, (d + 1.4) / n - 0.025), WOOD[rnd.randrange(5)])
    n = int(w / 0.27)
    for i in range(n):                                            # the walls, boards upright
        x = -w / 2 + (i + 0.5) * w / n
        box(c, (x, fl, -d / 2), (w / n - 0.012, h, 0.08), mix(wall, "#ffffff", rnd.uniform(0, 0.16)))
    for s in (-1, 1):
        for i in range(int(d / 0.3)):
            box(c, (s * w / 2, fl, -d / 2 + 0.15 + i * 0.3), (0.08, h, 0.285), mix(wall, "#1d2a30", rnd.uniform(0.04, 0.2)))
    if shop:                                                      # an open shop front with goods on a bench
        box(c, (0, fl + 0.55, -d / 2 - 0.05), (w * 0.62, 1.15, 0.12), "#3a2a20")
        box(c, (0, fl, -d / 2 - 0.42), (w * 0.66, 0.5, 0.62), WOOD[1])
        for i, kind in enumerate(shop):
            c.put(tray(kind, 0.33, seed + i), ((i - (len(shop) - 1) / 2) * 0.74, fl + 0.5, -d / 2 - 0.42))
        box(c, (0, fl + 1.78, -d / 2 - 0.45), (w * 0.72, 0.06, 0.95), "#f0b23c", pitch=-16)
    else:
        box(c, (-w * 0.2, fl, -d / 2 - 0.03), (0.95, 1.75, 0.10), "#6b3f24")
        box(c, (-w * 0.2, fl, -d / 2 - 0.05), (0.78, 1.62, 0.10), "#8f5a34")
        box(c, (w * 0.22, fl + 0.72, -d / 2 - 0.03), (1.15, 0.95, 0.10), trim)
        box(c, (w * 0.22, fl + 0.80, -d / 2 - 0.05), (0.98, 0.79, 0.10), "#2f4a5a")
        for s in (-1, 1):
            box(c, (w * 0.22 + s * 0.84, fl + 0.74, -d / 2 - 0.10), (0.5, 0.9, 0.05), "#3f8a5a", yaw=-s * 28)
    ends = [-w / 2, w / 2]
    for s in (-1, 1):                                             # gables, then two slopes of roofing
        c.add([[(s * w / 2, fl + h, -d / 2), (s * w / 2, fl + h, d / 2), (s * w / 2, fl + h + 1.25, 0)]], np.tile((s, 0, 0), (1, 3, 1)), mix(wall, "#ffffff", 0.1))
        ns, nr = int((w + 0.9) / 0.32), 5
        for i in range(ns):
            x = -(w + 0.9) / 2 + (i + 0.5) * (w + 0.9) / ns
            for k in range(nr):
                t0, t1 = k / nr, (k + 1) / nr
                run = d / 2 + (0.75 if s < 0 else 0.35)
                y = lambda t: fl + h + 1.38 - 1.62 * t * run / (d / 2 + 0.35)
                tone = mix(roof, "#ffe0b0", rnd.uniform(0, 0.18)) if not thatch else mix("#c8a55c", "#8f6f35", rnd.uniform(0, 0.55))
                q = [(x + e * (w + 0.9) / ns * 0.49, y(t) + (0.05 if t == t0 else 0.09), s * t * run) for e, t in ((-1, t0), (1, t0), (1, t1), (-1, t1))]
                nn = np.array((0, 0.76, s * 0.65))
                c.add([[q[0], q[1], q[2]], [q[0], q[2], q[3]]], np.tile(nn, (2, 3, 1)), tone, 0.15)
                low = [(px, py - 0.07, pz) for px, py, pz in q[2:]]
                c.add([[q[2], q[3], low[1]], [q[2], low[1], low[0]]], np.tile((0, 0, s), (2, 3, 1)), mix(tone, "#3a2010", 0.45), 0.1)
    box(c, (0, fl + h + 1.36, 0), (w + 1.0, 0.13, 0.26), mix(roof, "#3a1810", 0.4) if not thatch else "#7a5c2c")
    for x in ends:                                                # veranda posts and rail
        c.tube([(x * 0.98, fl, -d / 2 - 1.15), (x * 0.98, fl + h + 0.02, -d / 2 - 1.05)], 0.06, trim, 6)
    if not shop:
        c.tube([(-w / 2, fl + 0.6, -d / 2 - 1.15), (w / 2, fl + 0.6, -d / 2 - 1.15)], 0.04, trim, 5)
        for x in np.linspace(-w / 2, w / 2, 11)[1:-1]:
            c.tube([(x, fl, -d / 2 - 1.15), (x, fl + 0.6, -d / 2 - 1.15)], 0.025, trim, 4)
    return c


# ---- river plants and a bird
def lotus(seed=0, r=1.2, pads=9, blooms=3):
    c, rnd = Clay(), random.Random(seed)
    for i in range(pads):
        q, a, s = r * math.sqrt((i + 0.4) / pads), i * 2.4 + rnd.uniform(-0.3, 0.3), rnd.uniform(0.26, 0.42)
        ang = np.linspace(0.22, TAU - 0.22, 13) + rnd.uniform(0, TAU)
        y = 0.02 + 0.012 * (i % 4)
        o, tone = np.array((q * math.cos(a), y, q * math.sin(a))), mix("#3f9a4a", "#7cc65a", rnd.random())
        rim = [o + (s * math.cos(t), 0.03 + 0.012 * math.sin(3 * t), s * math.sin(t)) for t in ang]
        c.add([[o, rim[k], rim[k + 1]] for k in range(12)], np.tile((0, 1, 0), (12, 3, 1)), [mix(tone, "#ffffff", 0.10 * (k % 2)) for k in range(12)], 0.4)
    for i in range(blooms):
        a, q = i * 2.1 + rnd.random(), r * rnd.uniform(0.2, 0.75)
        b = Clay()
        for ring_, (m, tilt, ln) in enumerate(((7, -24, 0.27), (6, -52, 0.24), (4, -74, 0.19))):
            for k in range(m):
                b.leaf((0, 0, 0), ln, 0.15, mix("#f06aa0", "#ffe3ee", 0.25 * ring_ + 0.15), "#ffd9e8", yaw=k * 360 / m + 25 * ring_, pitch=tilt, curl=0.25, n=4)
        b.ball((0, 0.06, 0), (0.06, 0.05, 0.06), "#f7c93a", 1)
        c.put(b, (q * math.cos(a), 0.10 + 0.12 * (i % 2), q * math.sin(a)))
    return c


def hyacinth(seed=0, n=14, r=0.8):
    """Water hyacinth: a floating clump with violet flowers."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        q, a = r * math.sqrt((i + 0.5) / n), i * 2.4
        for k in range(3):
            c.leaf((q * math.cos(a), 0.0, q * math.sin(a)), rnd.uniform(0.24, 0.36), 0.20, mix("#3f8f3a", "#86c94f", rnd.random()), yaw=a * 57.3 + k * 120, pitch=-rnd.uniform(25, 60), curl=0.25, n=4)
        if i % 4 == 1:
            for k in range(5):
                c.ball((q * math.cos(a) + rnd.uniform(-0.05, 0.05), 0.26 + 0.05 * k, q * math.sin(a) + rnd.uniform(-0.05, 0.05)), 0.05, mix("#a46fd8", "#e0c4f7", rnd.random() * 0.6), 1)
    return c


def nipa(seed=0, n=9, size=2.6):
    """Water palm: fronds straight out of the river."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        yaw, tilt, ln = i * 360 / n + rnd.uniform(-14, 14), rnd.uniform(48, 78), size * rnd.uniform(0.75, 1.1)
        f, tone = Clay(), mix("#3f8a3c", "#8cc152", rnd.random() * 0.8)
        f.tube([(0, ln * (0.10 * math.sin(math.pi * t) - 0.24 * t * t), ln * t) for t in np.linspace(0, 1, 6)], [0.05, 0.045, 0.04, 0.03, 0.02, 0.006], "#9a8a4a", 4)
        for k in range(11):
            t = 0.2 + 0.78 * k / 10
            y = ln * (0.10 * math.sin(math.pi * t) - 0.24 * t * t)
            for s in (-1, 1):
                f.leaf((0, y, ln * t), ln * 0.36 * math.sin(math.pi * (0.25 + 0.7 * t)) + 0.1, 0.13, mix(tone, "#ffffff", 0.08 * (k % 2)), yaw=s * (62 - 26 * t), pitch=12, curl=0.05, n=2)
        c.put(f, (0.12 * math.sin(math.radians(yaw)), -0.05, 0.12 * math.cos(math.radians(yaw))), yaw=yaw, pitch=-tilt)
    return c


def banana_tree(seed=0, h=2.2):
    c, rnd = Clay(), random.Random(seed)
    c.tube([(0, 0, 0), (0.05, h * 0.5, 0), (0.02, h, 0.03)], [0.17, 0.13, 0.09], ["#93a85a", "#a9bf62"], 8)
    for i in range(8):
        yaw = i * 45 + rnd.uniform(-10, 10)
        c.leaf((0.02, h - 0.08 + 0.03 * i, 0.03), rnd.uniform(1.5, 1.9), 0.52, mix("#4f9f3f", "#9fd45a", rnd.random() * 0.7), "#d3ec9a", yaw=yaw, pitch=-rnd.uniform(38, 66), curl=0.42, wave=0.012, n=7)
    c.tube([(0.1, h - 0.1, -0.1), (0.32, h - 0.12, -0.32), (0.38, h - 0.5, -0.38)], 0.035, "#7a8f3f", 5)
    for k in range(3):
        c.put(bananas(7, "#b7c93a"), (0.38, h - 0.62 - 0.13 * k, -0.38), yaw=120 * k)
    return c.ball((0.38, h - 1.0, -0.38), (0.07, 0.12, 0.07), "#8a2f55", 1)


def egret():
    c = Clay().ball((0, 0.52, 0.02), (0.11, 0.11, 0.21), "#ffffff", 2, pitch=-14)
    c.tube([(0, 0.58, -0.13), (0, 0.74, -0.22), (0, 0.86, -0.15), (0, 0.97, -0.19)], [0.05, 0.034, 0.03, 0.038], "#ffffff", 6)
    c.ball((0, 0.99, -0.21), (0.045, 0.045, 0.06), "#ffffff", 1).tube([(0, 0.98, -0.25), (0, 0.955, -0.40)], [0.018, 0.004], "#f2a51e", 5)
    c.leaf((0, 0.5, 0.18), 0.17, 0.12, "#eef3f7", pitch=10, curl=0.0, n=2)
    for s in (-1, 1):
        c.tube([(0.04 * s, 0.44, 0.03), (0.045 * s, 0.22, 0.06), (0.04 * s, 0, 0.0)], 0.011, "#3a352e", 4)
    return c


def islet(seed=0):
    """A mud bank with grass on it, for trees."""
    c = Clay().ball((0, -0.12, 0), (3.5, 0.34, 2.6), "#8a6b45", 3, 0.06, seed)
    return c.ball((0, 0.02, 0), (3.0, 0.42, 2.1), "#6fae48", 3, 0.08, seed + 1, spots=("#86c257", 0.3))


def mooring(h=1.1, bird=False):
    c = Clay().tube([(0, -0.8, 0), (0.02, h, 0)], [0.11, 0.095], "#7a5534", 7).lathe([(0.095, h), (0.10, h + 0.03), (0, h + 0.05)], "#c9a774", 7)
    for y in (0.35, 0.43, 0.51):
        c.lathe([(0.11, y), (0.135, y + 0.035), (0.11, y + 0.07)], "#d9c79a", 7)
    return c.put(egret(), (0.02, h + 0.05, 0), yaw=30) if bird else c


# ---- the kitchen's deck
def deck(w, d, seed=1, board=0.40, thick=0.16):
    """Planks along x, top at y = 0, on beams, with fat bamboo floats showing under the rim."""
    c, rnd = Clay(), random.Random(seed)
    rows = round(d / board)
    for j in range(rows):
        z, x = -d / 2 + (j + 0.5) * d / rows, -w / 2 - rnd.uniform(0, 2.6)
        while x < w / 2:
            ln = rnd.uniform(2.6, 4.2)
            a, b = max(x, -w / 2 - rnd.uniform(0, 0.07)), min(x + ln, w / 2 + rnd.uniform(0, 0.07))
            if b - a > 0.05:
                box(c, ((a + b) / 2, -thick, z), (b - a - 0.02, thick - rnd.uniform(0, 0.004), d / rows - 0.022), mix(WOOD[rnd.randrange(5)], "#d9b27c", rnd.uniform(0.1, 0.42)))
            x += ln
    box(c, (0, -thick - 0.10, 0), (w - 0.1, 0.11, d - 0.1), "#4a2f1c")
    for s in (-1, 1):
        for y in (-0.36, -0.52):
            c.tube([(-w / 2 - 0.1, y, s * (d / 2 - 0.05)), (w / 2 + 0.1, y, s * (d / 2 - 0.05))], 0.10, "#b9a24f", 7)
            c.tube([(s * (w / 2 - 0.05), y, -d / 2 - 0.1), (s * (w / 2 - 0.05), y, d / 2 + 0.1)], 0.10, "#a8924a", 7)
    return c
