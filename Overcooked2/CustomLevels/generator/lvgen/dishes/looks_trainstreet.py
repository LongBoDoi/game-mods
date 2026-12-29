"""What each of Train Street Market's own dishes looks like, put together from lvgen.dishes.food as in looks.py. x is right, z is away from the chef."""
from lvgen.dishes import inside
from lvgen.dishes.looks import *  # noqa: F401,F403  the parts, and lay(), soup(), rice_plate()...
from lvgen.dishes.looks_highland import around, chips, cut, leaf_mat, wedge  # the leaf lies flat there
from lvgen.clay import mix, rgb


# ---- food that the other levels don't have
def slanted(r, length, side, rings, slant=0.9, n=10, gloss=0.4):
    """A round bar along z that lies on the ground and is cut on the slant: the cut looks up and to the chef.
    side: its colours from the far end to the cut; rings: the cut from the rim inwards, [(share of r where it begins, colour)]."""
    a = np.linspace(0, TAU, n + 1)[:, None]
    at = lambda f, z: np.stack(np.broadcast_arrays(r * f * np.cos(a), r + r * f * np.sin(a), z + slant * r * f * np.sin(a)), 2)
    out = np.stack([np.cos(a), np.sin(a), 0 * a], 2) * np.ones((1, len(side) + 1, 1))
    c = Clay().grid(at(1.0, np.linspace(length / 2, -length / 2, len(side) + 1)), np.tile([rgb(q) for q in side], (n, 1, 1)), gloss, normals=out)
    return c.grid(at(np.array([f for f, _ in rings] + [0.0]), -length / 2), np.tile([rgb(q) for _, q in rings], (n, 1, 1)), gloss, normals=np.tile(np.array((0, slant, -1)) / math.hypot(1, slant), (n + 1, len(rings) + 1, 1)))


def leek_slices(n=5, r=0.09, seed=0, size=0.03, inner=0.0):
    """Leek cut on the slant into short pieces, from pale to green."""
    c, rnd = Clay(), random.Random(seed)
    for i, (x, _, z, _) in enumerate(scatter(n, r, seed, inner=inner)):
        side = (("#f3f8dc", "#a5d664", "#6fb23a"), ("#f8fbe8", "#cbe89a", "#8cc850"))[i % 2]
        c.put(slanted(size * rnd.uniform(0.85, 1), size * rnd.uniform(1.4, 1.9), side, [(1, "#eef7cc"), (0.87, "#a8d45e"), (0.7, "#fbfdee"), (0.5, "#bfe07a"), (0.3, "#f3f8cf")]), (x, rnd.uniform(0, 0.006), z), yaw=rnd.uniform(-60, 60))
    return c


def leek(length=0.3, r=0.034):
    """The white end of a leek with its leaves cut short."""
    c = Clay().tube([(-length / 2, r, 0), (-length * 0.1, r * 1.05, 0.004), (length * 0.2, r * 1.1, 0)], [r * 1.1, r, r * 1.05], ["#fbfaf0", "#dcebb0"], 10, 0.4)
    for i, (yaw, up) in enumerate(((78, 0.0), (90, 0.014), (103, 0.004))):
        c.leaf((length * 0.12, r * 0.7 + up, 0), length * 0.42, 0.075, ("#5fa53a", "#7cbc48", "#4b9434")[i], "#cfe89a", yaw=yaw, pitch=-6 - 5 * i, curl=0.15)
    return c


def lap_xuong(n=6, size=0.05, spread=0.052, seed=0):
    """A sweet pork sausage in slanting slices, dark red with white specks of fat, leaning on each other along x."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        s = Clay().slice((0, 0, 0), size, 0.018, [(0.8, "#b8352a"), (1, "#8e2219")], 14, rim="#7a1b14", gloss=0.7)
        for k in range(6):
            a, q = rnd.uniform(0, TAU), size * rnd.uniform(0.15, 0.72)
            s.ball((q * math.cos(a), 0.018, q * math.sin(a)), (0.0075, 0.003, 0.006), "#f6cdb4", 0, yaw=rnd.uniform(0, 90))
        c.put(s, ((i - (n - 1) / 2) * spread, size * 0.32, rnd.uniform(-0.006, 0.006)), yaw=rnd.uniform(-10, 10), roll=30)
    return c


def lap_xuong_whole(length=0.3, r=0.034):
    """A whole sweet sausage along x: dark red, white specks of fat, tied at its ends."""
    c, rnd, bow = Clay().put(sausage(length, r, "#94291f", 0, 0.09)), random.Random(4), lambda x: -length * 0.09 * (2 * x / length) ** 2
    for i in range(14):
        x, a = (i + 0.5) / 14 * length * 0.9 - length * 0.45, rnd.uniform(-0.6, 1.2)
        c.ball((x, r + r * 0.97 * math.cos(a), bow(x) - r * 0.97 * math.sin(a)), (0.008, 0.0035, 0.006), "#f0bfa6", 0, pitch=-math.degrees(a))
    for k in (-1, 1):
        c.ball((k * length * 0.505, r, bow(length / 2)), (0.013, 0.015, 0.015), "#e8cfa0", 1).ball((k * length * 0.535, r, bow(length / 2)), (0.012, 0.022, 0.020), "#8e2219", 1)
    return c


def _mai(size, colour, seed=0, detail=2):
    """One salted dried fruit: a wrinkled plum or apricot with sugar on it."""
    return Clay().ball((0, size * 0.75, 0), (size * 1.1, size * 0.8, size), colour, detail, 0.16, seed, gloss=0.3, spots=("#f7e6cf", 0.12))


def o_mai(n=9, r=0.1, seed=0, size=0.034):
    c, rnd = Clay(), random.Random(seed)
    for i, (x, _, z, yaw) in enumerate(scatter(n, r, seed)):
        c.put(_mai(size * rnd.uniform(0.85, 1.15), ("#5a2436", "#d9822b", "#7a3a1e", "#a8442a")[i % 4], i), (x, 0, z), yaw=yaw)
    return c


PIECES.update({
    "Leek": lambda: leek_slices(5, 0.1, 2, 0.04), "Cheese": lambda: lay(Clay(), (cheese(0.12), -0.03, 0.03, 20), (cheese(0.1), 0.06, -0.06, -35)), "DriedFruit": lambda: o_mai(8, 0.085, 1),
    "Orange": lambda: lay(Clay(), (orange(0.075), -0.05, 0.03), (orange(0.075), 0.05, -0.03, 30, 0.012)), "raw(Pepperoni)": lambda: lay(Clay(), (lap_xuong_whole(), 0, 0.03, 20), (lap_xuong_whole(), 0, -0.05, 12)),
    "raw(Leek)": lambda: lay(Clay(), (leek(), 0, 0.05, 20), (leek(), 0.01, -0.05, 12)),
})


inside.BITS.update(  # what stays in pieces in a mixing bowl, in all levels of the set
    Rice=lambda: _specks([((x, 0, z), (0, 1, 0)) for x, _, z, _ in scatter(130, 0.3, 3)], (0.021, 0.0085, 0.013), ["#fffdf6", "#f6efdc", "#fff8e6"], 3, n=6), Leek=lambda: leek_slices(8, 0.24, 4, 0.036),
    Pepperoni=lambda: strewn_slices(), DriedFruit=lambda: o_mai(9, 0.2, 3, 0.03))


def strewn_slices():
    return lay(Clay(), *[(lap_xuong(1, 0.045, seed=i), x, z, yaw) for i, (x, _, z, yaw) in enumerate(scatter(6, 0.19, 5))])


# ---- parts that more than one area uses
def _served(c):
    """What is put to it at the table: not there while the food is still in its cooker."""
    return c if food.DISHES else Clay()


def _sheet(pts, colour, gloss=0.3, under=None):
    """A thin sheet of points (u, v, 3), seen from above; under: the colour of its other side, where that shows."""
    pts = np.asarray(pts, float)
    n = np.cross(np.gradient(pts, axis=1), np.gradient(pts, axis=0))
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    n = np.where(n[..., 1:2] < 0, -n, n)
    c = Clay().grid(pts, colour, gloss, normals=n)
    return c.grid(pts - n * 0.004, under, gloss, normals=-n) if under is not None else c


def _strip(path, w, colour, gloss=0.4, shade=0.42):
    """A flat noodle along path (k, 3); one side of it lies in the shade of the next one."""
    path = np.asarray(path, float)
    d = np.gradient(path, axis=0)
    side = np.stack([-d[:, 2], 0 * d[:, 0], d[:, 0]], 1)
    side *= w / 2 / np.maximum(np.linalg.norm(side, axis=1, keepdims=True), 1e-9)
    return _sheet(np.stack([path - side, path - side * 0.45 + (0, w * 0.1, 0), path + side], 1), np.tile([mix(colour, "#b98f5c", shade), rgb(colour)], (len(path) - 1, 1, 1)), gloss)


def _specks(spots, size, colours, seed=0, gloss=0.25, n=4):
    """A low bump with n corners at each of spots [(point, normal)]: grains of rice, sesame, crumbs, brown patches. size: half its length, half its width, its height."""
    c, rnd, (ln, w, h) = Clay(), random.Random(seed), size
    for p, up in spots:
        p, up = np.asarray(p, float), np.asarray(up, float) / np.linalg.norm(up)
        d = np.cross(up, [rnd.gauss(0, 1) for _ in range(3)]); d /= np.linalg.norm(d)
        q = [(d * math.cos(a), np.cross(up, d) * math.sin(a)) for a in np.linspace(0, TAU, n, endpoint=False)]
        rim, m = [p + x * ln + y * w for x, y in q], [(x + y + up) / 2 ** 0.5 for x, y in q]
        c.add([(p + up * h, rim[i], rim[i - 1]) for i in range(n)], [(up, m[i], m[i - 1]) for i in range(n)], rnd.choice(colours), gloss)
    return c


_half = lambda c, r, h, *colours: lay(wedge(c, 0, 180), (cut(r, h, colours, 0, 180), 0, 0))  # the far half of something round, and its cut: colours from the bottom up


def _lean(m, x, z, h, yaw=0, tilt=43):
    """A part for lay(): m, h deep, leaning back with its front edge on the plate."""
    return Clay().put(m, pitch=-tilt), x, z, yaw, h / 2 * math.sin(math.radians(tilt))


def _slice(w, h, *layers):
    """A slice of a filled cake, its cut face up, w wide and h deep. layers: (colour, how far in from the edge), from the skin inwards."""
    c = Clay()
    for i, (colour, inside) in enumerate(layers):
        c.ball((0, 0.018 + 0.003 * i, 0), (w / 2 - inside, 0.018, h / 2 - inside), colour, 2, 0.02, i, 0.4, gloss=0.1)
    return c


def _dill(size=0.13, seed=0):
    """A feathery sprig that grows along +z."""
    c, rnd = Clay().tube([(0, 0.004, 0), (size * 0.05, 0.02, size * 0.5), (0, 0.012, size)], [0.0045, 0.0035, 0.001], "#7fb648", 4), random.Random(seed)
    for i in range(13):
        t, s = 0.1 + 0.9 * i / 12, (-1) ** i
        for k in (0.15, 0.5, 0.85, 1.25):
            ln, a = size * 0.44 * (1 - 0.6 * t) * (1.15 - 0.35 * abs(k - 0.7)), s * k + rnd.uniform(-0.1, 0.1)
            o, d = np.array([size * 0.05 * math.sin(math.pi * t), 0.008 + 0.012 * math.sin(math.pi * t), size * t]), np.array([math.sin(a), 0.14 * rnd.random(), math.cos(a)])
            w = np.array([d[2], 0, -d[0]]) * 0.0042
            c.add([o - w, o + d * ln * 0.7 + w, o + d * ln, o - w, o + d * ln, o + d * ln * 0.7 - w], [(0, 1, 0)] * 6, mix("#3f8f2f", "#86c94a", rnd.random() * 0.8), 0.2)
    return c


def _carrot(r=0.045, h=0.014):
    """A slice of carrot notched into a flower."""
    return Clay().lathe([(r * 0.95, 0), (r, h * 0.5), (r * 0.93, h), (r * 0.42, h * 1.05), (0, h * 1.05)], ["#d9640c", "#ea7a18", "#ff9430", "#ffbe62"], 25, gloss=0.4,
                        wobble=lambda a, q, y: (q * (1 + 0.17 * math.cos(5 * a) * (q > r * 0.5)), y))


def _omelette(n=14, r=0.07, seed=0):
    """Omelette cut into fine strips, in a loose heap."""
    c, rnd, t = Clay(), random.Random(seed), np.linspace(-1, 1, 7)
    for i, (x, _, z, yaw) in enumerate(scatter(n, r, seed)):
        p = np.stack([0.055 * t, 0.014 + 0.026 * (1 - math.hypot(x, z) / r) + 0.010 * np.cos(3 * t + i), 0.016 * np.sin(2.6 * t + i)], 1)
        c.put(_strip(p, 0.019, mix("#ffe25c", "#ffc22e", rnd.random()), shade=0.15), (x, 0, z), yaw=yaw)
    return c


def _whole_prawn(length=0.24, bend=1.9, colour="#f0713a", fat=1.0):
    """A prawn with its head on, lying in a bow: the head at +z, the tail at -z, its back at +x."""
    pale, dark = mix(colour, "#fff1e2", 0.6), mix(colour, "#b52a12", 0.5)
    t, r = np.linspace(-0.5, 0.5, 10), length / bend
    at = lambda k, off=0.0, y=0.028: np.array([(r + off * fat) * math.cos(bend * k) - r, y * fat, (r + off * fat) * math.sin(bend * k)])
    c = Clay().tube([at(k * 0.72 - 0.09) for k in t], np.array([0.008, 0.014, 0.018, 0.022, 0.025, 0.027, 0.028, 0.028, 0.027, 0.024]) * fat, [colour if i % 2 else pale for i in range(9)], 7, 0.5)
    c.tube([at(0.25), at(0.33), at(0.42), at(0.5), at(0.57, 0.006, 0.04)], np.array([0.026, 0.031, 0.026, 0.013, 0.002]) * fat, dark, 7, 0.6)
    for s in (-1, 1):
        c.ball(at(0.44, s * 0.02, 0.042), 0.0095 * fat, "#1f1a1a", 0, gloss=1.0)
        c.tube([at(0.5), at(0.6, s * 0.02, 0.05), at(0.56, s * 0.05, 0.03)], [0.005, 0.0045, 0.002], dark, 4)
    a = math.degrees(bend * -0.45)
    for d in (-32, 0, 32):
        c.leaf(at(-0.43), length * 0.2 * fat, length * 0.12 * fat, dark, pale, yaw=180 - a + d, pitch=-6, curl=0.05, n=3)
    return c


def _shreds(top, r, n, colours, seed=0, length=0.15, thick=0.009):
    """Shreds lying all over a heap. top(q): how high it is q from its middle."""
    c, rnd = Clay(), random.Random(seed)
    for x, _, z, yaw in scatter(n, r, seed):
        a, k, up = math.radians(yaw), rnd.uniform(-2.5, 2.5), thick * rnd.uniform(0.3, 2.2)
        at = [(x + length * t * math.cos(a + k * t), z + length * t * math.sin(a + k * t)) for t in (-0.5, -0.17, 0.17, 0.5)]
        c.tube([(p, top(math.hypot(p, q)) + up, q) for p, q in at], [thick * 0.6, thick, thick, thick * 0.6], rnd.choice(colours), 3, 0.3, cap=False)
    return c


_over = lambda wide, high: lambda x, z: high * math.sqrt(1 - min(0.97, math.hypot(x, z) / wide) ** 2)  # a dome, for _drape()


def _drape(top, r, colour, seed=0, thick=0.009):
    """Cheese, honey or chocolate poured over something. top(x, z): how high that is."""
    a, t = np.linspace(0, TAU, 33), np.linspace(1, 0, 7)
    far = [r * (1 + 0.17 * math.sin(4 * b + seed) + 0.12 * math.sin(7 * b + 2 * seed)) for b in a[:-1]]
    pts = [[(q * f * math.cos(b), top(q * f * math.cos(b), q * f * math.sin(b)) + thick * min(1, 8 * (1 - q)) ** 0.5, q * f * math.sin(b)) for q in t] for b, f in zip(a, [*far, far[0]])]
    return Clay().grid(pts, np.tile([mix(colour, "#c4761a", 0.3 * (j == 0 and thick > 0.005)) for j in range(6)], (32, 1, 1)), 1.0)


def _lotus(r=0.33, lift=0.0, colour="#3b8a63"):
    """A lotus leaf: round, its veins run out from the middle; lift: how high its rim stands."""
    if not food.DISHES:
        return Clay()
    t = np.radians([36 * k + d for k in range(10) for d in (-1.8, 1.8, 12, 24)] + [358.2])
    pts = [[(r * k * (0.97 + 0.03 * math.sin(5 * a)) * math.cos(a), 0.003 + lift * k ** 3 + 0.010 * k * k * (1 + math.sin(7 * a)), r * k * (0.97 + 0.03 * math.sin(5 * a)) * math.sin(a)) for k in (0, 0.3, 0.62, 0.88, 1)] for a in t]
    return _sheet(pts, np.array([[mix(colour, "#c4e6b0", 0.62) if i % 4 == 0 else mix(colour, "#8fce8a", 0.12 * (i % 4 - 1) + 0.05 * j) for j in range(4)] for i in range(40)]), 0.3, mix(colour, "#1f4a36", 0.4))


def _tray(r=0.335, leaf=False):
    """A flat round tray of woven bamboo, as snacks are carried about on in Hanoi; leaf: with a leaf in it."""
    if not food.DISHES:
        return Clay()
    a, q = np.linspace(0, TAU, 37), np.linspace(r * 0.95, 0, 9)
    pts = np.array([[(x * math.cos(t), 0.008, x * math.sin(t)) for x in q] for t in a])
    c = Clay().grid(pts, [[rgb(("#e2bb78", "#c99c56")[(i + j) % 2]) for j in range(8)] for i in range(36)], 0.15, normals=np.tile((0.0, 1.0, 0.0), (37, 9, 1)))
    c.tube([(r * 0.96 * math.cos(t), 0.014, r * 0.96 * math.sin(t)) for t in a], 0.0135, "#b07c3a", 6)
    return c.lathe([(r * 0.8, 0.010), (r * 0.77, 0.014), (0, 0.014)], ["#3f8a34", "#58a63f"], 24, wobble=lambda a, q, y: (q * (1 + 0.04 * math.sin(9 * a)), y)) if leaf else c


# ---- 1: from the pot
_WARE = dict(  # bowls with a broad painted lip: the colours of . x o, and what is painted, one row after the other from the broth outwards, 48 strokes round
    hanoi=("#f8f5ee #2a5fb4", ". xx.. x"), rose=("#fbf3ea #e2506e #5aa845", ". ..xxo... ..oxx... x"), stone=("#5a3a28 #ecd9b4", ". .x.....x.... x"), lacquer=("#c62f26 #f2c14a", ". xx.. ."),
    jade=("#7fbf9c #f2f7e6", ". ...x.. ."), teal=("#1f8a86 #f8f5ee", "xx.. ..xx ."), gold=("#2a2326 #e9b53a", "xxx. x.x. x.xx ."), waves=("#f8f5ee #2f78c4", "x... xx.. xxx. x"), slate=("#5b7288 #d5dfe4", ". x. x"), olive=("#7f8f3f #f3ecc8", ". x..x.... ."), wine=("#f6ecd6 #8a2a20", ". . x ."),
    platter=("#f8f5ee #2f8a5b", ". xxx. ."), leafy=("#f8f5ee #3f9e4a", "...x.... ..xxx... .xxxxx.. xxxxxxx."),
)


def _ware(broth, kind, out=0.335, wob=None, squash=1.0):
    """A bowl of _WARE. In the pot only the broth is left of it."""
    if not food.DISHES:
        return bowl(broth)
    paint, rows = (s.split() for s in _WARE[kind])
    paint, at = dict(zip(".xo", map(rgb, paint))), wob or (lambda a, q, y: (q, y))
    c = Clay().lathe([(0, 0), (0.13, 0), (0.135, 0.02), (0.22, 0.06), (0.292, 0.135), (out, 0.2), (out - 0.006, 0.207)], paint["."], 48, gloss=0.7, wobble=wob, squash=squash)
    ring_ = [[at(t % TAU, q, y) for q, y in zip(np.linspace(0.262, out - 0.006, len(rows) + 1), np.linspace(0.162, 0.207, len(rows) + 1))] for t in np.linspace(0, TAU, 49)]
    c.put(_sheet([[(q * math.cos(t), y, q * math.sin(t) * squash) for q, y in row] for t, row in zip(np.linspace(0, TAU, 49), ring_)], np.array([[paint[(row * 48)[i]] for row in rows] for i in range(48)]), 0.7))
    return c.lathe([(0.27, 0.166), (0.25, 0.17), (0, 0.17)], [mix(broth, "#ffffff", 0.22), broth], 28, gloss=1.0, squash=squash)


def _dish(broth, kind, *parts, **kw):
    return lay(_ware(broth, kind, **kw), *parts, y=SOUP_Y)


def _crock(broth, glaze, clay, ears=2, out=0.275):
    """A thick earthen pot with a bare rim and two ears, or one short handle."""
    if not food.DISHES:
        return bowl(broth)
    c = Clay().lathe([(0, 0), (out * 0.55, 0), (out * 0.8, 0.03), (out * 0.96, 0.1), (out, 0.16), (out, 0.196), (out - 0.013, 0.212), (out - 0.032, 0.205), (out - 0.038, 0.16)], [glaze] * 4 + [clay] * 4, 32, gloss=0.4)
    c.lathe([(out - 0.035, 0.166), (out - 0.055, 0.17), (0, 0.17)], [mix(broth, "#ffffff", 0.22), broth], 28, gloss=1.0)
    for s in (-1, 1) if ears == 2 else ():
        c.tube([(s * (out - 0.01), 0.165, -0.06), (s * (out + 0.035), 0.18, -0.045), (s * (out + 0.045), 0.182, 0), (s * (out + 0.035), 0.18, 0.045), (s * (out - 0.01), 0.165, 0.06)], 0.018, glaze, 8, 0.4)
    return c.tube([(out - 0.01, 0.172, 0), (out + 0.025, 0.182, 0), (0.328, 0.19, 0)], [0.036, 0.03, 0.034], glaze, 10, 0.4) if ears == 1 else c


def _chao(c, *parts, seed=5, grains=20):
    """Congee: grains of rice float on what the bowl c holds."""
    for x, _, z, yaw in scatter(grains, 0.225, seed):
        c.ball((x, SOUP_Y + 0.003, z), (0.013, 0.006, 0.022), "#fffdf3", 0, yaw=yaw)
    return lay(c, *parts, y=SOUP_Y)


def _chopsticks():
    """A pair along z, to lie across a bowl's rim."""
    c = Clay()
    for x in (0, 0.028) if food.DISHES else ():
        c.tube([(x * 1.3, 0, -0.195), (x, 0, 0), (x * 0.7, 0, 0.2)], [0.0115, 0.0095, 0.006], "#7a2f22", 6, 0.6)
    return c


def _ribbons(r=0.2, h=0.05, colour="#fffaf0", n=13, seed=1, w=0.03):
    """A nest of flat rice noodles."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        a0, turn, k = rnd.uniform(0, TAU), rnd.choice((-1, 1)) * rnd.uniform(2.6, 4.4), rnd.uniform(0, 6)
        rad = r * (0.3 + 0.7 * math.sqrt((i + 0.5) / n))
        top = h * (1 - 0.5 * (rad / r) ** 2)
        c.put(_strip([((rad * (1 + 0.09 * math.sin(4 * t + k))) * math.cos(a0 + turn * t), top * (0.6 + 0.4 * math.sin(4 * t + k)) + 0.006, rad * (1 + 0.1 * math.cos(3 * t + k)) * math.sin(a0 + turn * t)) for t in np.linspace(0, 1, 15)],
                     w, mix(colour, "#dfbf8a", rnd.uniform(0, 0.4))))
    return c


def _tress(way, n=8, gap=0.02, h=0.045, colour="#fffaf0", flat=0.0, thick=0.0105, curl=0.0, seed=1):
    """Noodles combed side by side along way(t) -> (x, z), t from 0 to 1; flat: the width of flat ones, curl: how crinkled they are."""
    c, rnd, t = Clay(), random.Random(seed), np.linspace(0, 1, 34 if curl else 15)
    p = np.array([(x, 0, z) for x, z in map(way, t)])
    d = np.gradient(p, axis=0)
    side = np.stack([-d[:, 2], 0 * t, d[:, 0]], 1) / np.linalg.norm(d, axis=1, keepdims=True)
    for i in range(n):
        k, tone = i - (n - 1) / 2, mix(colour, "#d9a95a", rnd.uniform(0, 0.3))
        q = p + side * (k * gap + curl * np.sin(t * 46 + rnd.uniform(0, 1.5)))[:, None]
        q[:, 1] = h * math.sqrt(1 - 0.8 * (2 * k / n) ** 2) * np.sin(np.pi * t) ** 0.35 + 0.004 * (i % 2) - 0.004 + curl * 0.6 * np.sin(t * 46 + i)
        c.put(_strip(q, flat, tone)) if flat else c.tube(q, thick, tone, 5, 0.35)
    return c


def _coil(r=0.115):
    """Round rice noodles rolled into a snail."""
    t = np.linspace(0, 1, 52)
    return Clay().tube([(r * (0.1 + 0.9 * k) * math.cos(4 * TAU * k), 0.0125 + 0.03 * (1 - k ** 3), r * (0.1 + 0.9 * k) * math.sin(4 * TAU * k)) for k in t], 0.0125, [mix("#fffaf0", "#d9b578", 0.3 * (i % 5 == 0)) for i in range(52)], 6, 0.35)


def _thin(length=0.19, width=0.095, lean="#dd5a5f", fat="#fbe3d4", seed=0, wave=0.008, vein=0.3):
    """A slice so thin that it falls in waves, with a rim of fat; it grows along +z."""
    rnd = random.Random(seed)
    u, v = np.linspace(0, 1, 9), (-1, -0.72, -0.25, 0.3, 1)
    half = width / 2 * (1 - np.abs(2 * u - 1) ** 3.4) ** 0.5
    pts = [[(x * b, 0.008 + wave * (math.sin(11 * a + seed) + 0.7 * math.sin(3 * x + 5 * a + seed)), a * length) for x in v] for a, b in zip(u, half)]
    col = np.array([[mix(q, fat, rnd.uniform(0, 0.16)) for q in (fat, lean, mix(lean, fat, vein), lean)] for _ in u[1:]])
    return _sheet(pts, col, 0.5, mix(lean, "#5e2a1c", 0.3))


def _bar(half, colours, length, gloss=0.35):
    """A bar along z. half: (half its width, height) from the bottom up; colours: one for each layer between them, the last one covers the top."""
    o = np.array([(-w, y) for w, y in half] + [(w, y) for w, y in half[::-1]])
    c, k = Clay().grid([[(x, y, z) for z in (-length / 2, length / 2)] for x, y in o], np.array([[rgb(q)] for q in (*colours, colours[-1], *colours[::-1])]), gloss), len(half)
    for z in (-length / 2, length / 2):
        for i, q in enumerate(colours):
            p = [(*o[j], z) for j in (i, i + 1, 2 * k - 2 - i, 2 * k - 1 - i)]
            c.add([p[0], p[1], p[2], p[0], p[2], p[3]], [(0, 0, z)] * 6 / np.abs(z), q, gloss)
    return c


def _breast(n=5, r=0.072, gap=0.04):
    """Boiled chicken breast in slices that lean back on each other along +z: white meat, the yellow skin round its upper side."""
    a, c, meat, skin = np.linspace(0, math.pi, 11), Clay(), "#fff3e0", "#f6bc3c"
    one = Clay().grid([[(1.25 * r * q * math.cos(t), r * q * math.sin(t), z) for q, z in ((1, 0), (1.04, 0.012), (1, gap * 1.2))] for t in a[::-1]], skin, 0.7)
    one.grid([[(1.25 * r * q * math.cos(t), r * q * math.sin(t), 0) for q in (0, 0.45, 0.86, 1)] for t in a], np.array([[mix(meat, "#e8b892", 0.45 * (i % 3 == 1)), rgb(meat), rgb(skin)] for i in range(10)]), 0.3, normals=np.tile((0.0, 0.0, -1.0), (11, 4, 1)))
    for i in range(n):
        c.put(one, (0.006 * (-1) ** i, 0.004, (i - (n - 1) / 2) * gap), pitch=40, scale=1 - 0.07 * abs(i - 1.5))
    return c


def _poached(r=0.11):
    """An egg slipped into the hot broth."""
    wob = lambda a, q, y: (q * (1 + 0.07 * math.sin(3 * a) + 0.05 * math.sin(5 * a)), y)
    c = Clay().lathe([(r * 1.02, 0), (r, 0.012), (r * 0.8, 0.028), (r * 0.5, 0.034), (0, 0.036)], ["#f3e6cc", "#ffffff", "#ffffff", "#fffdf6"], 26, gloss=0.8, wobble=wob)
    return c.ball((0.006, 0.034, 0), (r * 0.46, 0.038, r * 0.46), "#ffa21a", 3, gloss=1.0).ball((-0.014, 0.068, -0.016), (r * 0.09, 0.004, r * 0.07), "#fff3d0", 1)


def _sector(turn, colour, spread=56, n=15, thick=0.0075, seed=0, inner=0.02, outer=0.2):
    """Threads side by side in a piece of a pie whose middle lies at turn."""
    rnd = random.Random(seed)
    edge = [math.radians(turn + spread * k) for k in np.linspace(-0.5, 0.5, 7)]
    c = _sheet([[(q * math.sin(a), h, q * math.cos(a)) for q, h in ((inner * 0.6, 0.012), (inner + 0.05, 0.022), (outer - 0.04, 0.016), (outer - 0.012, 0.0))] for a in edge], mix(colour, "#8a5a1c", 0.28))
    for i in range(n):
        a, up = math.radians(turn + spread * ((i * 0.382 + 0.2) % 1 - 0.5) * (1 - 0.18 * (i * 3 // n))), 0.011 * (i * 3 // n)
        r0, r1, b = inner + rnd.uniform(0, 0.02), outer - rnd.uniform(0, 0.025), rnd.uniform(-0.05, 0.05)
        c.tube([(q * math.sin(a + k), up + h, q * math.cos(a + k)) for q, k, h in ((r0, 0, 0.012), ((r0 + r1) / 2, b, 0.024), (r1, 0, 0.004))], thick, mix(colour, "#ffffff", rnd.uniform(0, 0.25)), 4, 0.3)
    return c


def _tail_piece(length=0.2, colour="#e09a30", seed=0, flesh="#fff6e6"):
    """A flat piece of fish with its broad tail, which points to +z; the colour is that of fried fish."""
    dark = mix(colour, "#8a4a12" if flesh == "#fff6e6" else "#274a66", 0.5)
    c = Clay().ball((0, 0.026, 0), (length * 0.27, 0.028, length * 0.42), colour, 2, 0.04, seed, 0.8, gloss=0.4, spots=(dark, 0.16))
    c.ball((0, 0.028, -length * 0.37), (length * 0.2, 0.022, length * 0.08), flesh, 1).ball((0, 0.034, -length * 0.43), (0.008, 0.007, 0.006), "#c98a5a", 0)
    for s in (-1, 1):
        c.leaf((0, 0.026, length * 0.3), length * 0.52, length * 0.36, dark, mix(colour, "#ffd98a", 0.4), yaw=s * 32, pitch=-8, curl=0.05, n=4, tip=1.6)
        c.ball((0, 0.052, s * length * 0.13), (length * 0.2, 0.005, 0.007), mix(dark, "#3a2412", 0.3), 1, yaw=20)
    return c


def _quarter(size=0.06):
    """A wedge of tomato along x, lying on its skin."""
    t, c, skin, pulp = np.linspace(0, math.pi, 9), Clay(), "#c81f14", "#f0432a"
    at = lambda q, phi, k: (size * k * 1.15 * math.cos(q) if k else 0.0, size * 0.72 - size * k * math.sin(q) * math.cos(phi), size * k * math.sin(q) * math.sin(phi))
    c.grid([[at(q, phi, 1) for phi in np.linspace(-0.75, 0.75, 5)] for q in t], skin, 0.7)
    for s in (-0.75, 0.75):
        n = (0, math.sin(0.75), math.copysign(math.cos(0.75), s))
        c.grid([[(size * 1.15 * math.cos(q), size * 0.72 - size * k * math.sin(q) * math.cos(s), size * k * math.sin(q) * math.sin(s)) for k in (0, 0.3, 0.62, 0.84, 1)] for q in t],
               np.array([[rgb(q) for q in ("#f98a62", pulp if i % 2 else "#ffc648", pulp, skin)] for i in range(8)]), 0.6, normals=np.tile(n, (9, 5, 1)))
    return c


def _wonton(r=0.1, skin="#fdf1c6", inside="#f0905e"):
    """A prawn folded into thin dough: a half moon along x, its pleated hem at +z."""
    a, t = np.radians(np.linspace(-84, 84, 15)), np.radians(np.linspace(-86, 86, 37))
    fat, bow = lambda k: r * (0.07 + 0.38 * np.cos(k) ** 0.9), lambda k: r * (0.42 * np.cos(k) - 0.25)
    c = Clay().tube(np.stack([0.96 * r * np.sin(a), fat(a) * 0.8, bow(a)], 1), fat(a), [mix(skin, inside, 0.24 * math.cos(k) ** 2) for k in (a[1:] + a[:-1]) / 2], 10, 0.7)
    wave = np.cos(t * 13)
    c.tube(np.stack([1.1 * r * np.sin(t), fat(t) + 0.006 + 0.004 * wave, bow(t) * 1.1 + fat(t) * 0.85 + 0.006 * wave], 1), r * (0.115 + 0.03 * wave), [mix(skin, "#d9a860", 0.18 - 0.18 * w) for w in wave[1:]], 6, 0.6)
    for k in (-0.75, -0.38, 0.0, 0.38, 0.75):  # the folds run down from it
        c.tube([(1.04 * r * math.sin(k), fat(k) * 1.6, bow(k) + fat(k) * 0.55), (0.97 * r * math.sin(k), fat(k) * 1.82, bow(k) - 0.05 * fat(k))], [r * 0.055, r * 0.012], mix(skin, "#d9a860", 0.35), 4)
    return c


def pho_bo_tai():
    fan = Clay()
    for i in range(7):
        a = math.radians(-81 + 27 * i)
        fan.put(_thin(0.19, 0.105, seed=i), (0.02 * math.sin(a), 0.004 * i, 0.02 * math.cos(a)), yaw=math.degrees(a), pitch=-4)
    return _dish("#c07c36", "hanoi", (_ribbons(0.225, 0.045, seed=3), 0, 0), (fan, -0.02, -0.08, 0, 0.045), (leek_slices(5, 0.075, 3, 0.03), -0.02, -0.13, 0, 0.045), (herbs(3, 0.08, 2), -0.02, -0.08, 0, 0.08), (_chopsticks(), 0.225, 0, 0, 0.046), out=0.32)


def pho_ga_ta():
    return _dish("#f0c145", "rose", (_tress(lambda t: (-0.225 + 0.45 * t, -0.075 + 0.035 * math.sin(TAU * t)), 8, 0.021, 0.04, flat=0.027), 0, 0), (_breast(), -0.11, 0.07, -20, 0.012), (drumstick("#f3b93c"), 0.05, 0.09, 215, 0.005, 1.15),
                 (leek(0.2, 0.021), 0.13, -0.05, 65, 0.045), (leek(0.19, 0.019), 0.08, -0.08, 78, 0.045), (shredded(12, 0.045, "#2f7a2c", 4, 0.004, 0.07), -0.02, 0.0, 0, 0.055))


def pho_trung_chan():
    return _dish("#8f4d1e", "stone", (_ribbons(0.23, 0.035, seed=8), 0, 0), *around(7, 0.045, lambda i: _thin(0.165, 0.11, "#8f523a", "#c08a68", i, 0.005, 0.12), 0.2, 0.03), (_poached(0.115), 0, 0, 0, 0.055), (scallion(9, 0.2, 21), 0, 0, 0, 0.06))


def bun_thang():
    six = ["#ffc52e", "#f9e6c4", "#57a838"] * 2
    return _dish("#f2dc93", "lacquer", (noodles(0.235, 0.03, "#ffffff", 9, 5, 0.011), 0, 0), *[(_sector(60 * i + 8, q, seed=i), 0, 0, 0, 0.034) for i, q in enumerate(six)], (chilli(0.09), 0, 0, 25, 0.062))


def bun_ca_ha_noi():
    return _dish("#f0a83a", "jade", (_coil(), -0.1, 0.08), (_coil(0.1), -0.12, -0.1), (_tail_piece(seed=1), 0.03, -0.09, 118, 0.01), (_tail_piece(seed=2), 0.06, 0.02, 80, 0.026), (_tail_piece(seed=3), 0.05, 0.11, 42, 0.036),
                 (_dill(0.15, 1), -0.05, -0.02, -30, 0.05), (_dill(0.14, 2), -0.03, -0.03, 20, 0.05), (leek_slices(4, 0.06, 6, 0.032), -0.03, -0.17), wob=lambda a, q, y: (q * (1 + 0.035 * math.cos(12 * a) * max(0, (q - 0.25) / 0.08)) - 0.008, y))


def bun_sot_vang():
    return _dish("#d5381a", "teal", (Clay().ball((0, 0, 0), (0.115, 0.075, 0.115), "#e9d8b8", 2), 0, 0), (noodles(0.125, 0.115, "#fffaf0", 12, 9), 0, 0), *around(4, 0.185, lambda i: _quarter(0.07), 0.35, 0.004),
                 *[(_thin(0.12, 0.1, "#8f523a", "#c08a68", i, 0.01, 0.12), 0.23 * math.sin(a), 0.23 * math.cos(a), math.degrees(a) + 180, 0.012) for i, a in enumerate((1.13, 2.7, 4.27, 5.84))],
                 *[(Clay().lathe([(0.012, 0), (0, 0.001)], "#ff9a3c", 8, gloss=1.0), x, z, 0, 0.003) for x, _, z, _ in scatter(16, 0.24, 4)], (herbs(4, 0.09, 6), 0, 0, 0, 0.105), (_strew(9, 0.13, lambda i: scallion(1, 0, i), 0.118, 7), 0, 0))


def mi_van_than():
    return _dish("#c88a3a", "gold", (_tress(lambda t: (-0.2 + 0.37 * t, 0.085 + 0.03 * math.sin(6 * t)), 9, 0.021, 0.05, "#ffd23e", thick=0.009, curl=0.007), 0, 0), (_wonton(), -0.13, -0.07, 24, 0.0), (_wonton(), 0.01, -0.15, -3, 0.0), (_wonton(), 0.145, -0.065, -30, 0.0),
                 (boiled_egg(0.06), 0.15, 0.09, 30, 0.03), (prawn(size=1.25), 0.0, 0.05, 20, 0.055), (scallion(5, 0.08, 9), -0.1, 0.08, 0, 0.055), (scallion(6, 0.2, 10), 0, -0.03, 0, 0.002))


def bun_tom_hai_phong():
    return _dish("#ec7a44", "waves", (noodles(0.15, 0.07, "#fffaf0", 11, 14), -0.08, 0.05), *[(_whole_prawn(0.27, 1.5, fat=1.35), 0.0 + 0.085 * i, -0.02 - 0.015 * i, -14, 0.03 - 0.012 * i) for i in range(3)], (leek_slices(4, 0.06, 7, 0.032), -0.13, -0.12), (_dill(0.12, 3), -0.1, 0.02, -40, 0.075), (_dill(0.1, 4), -0.09, 0.02, 10, 0.075))


def _rib(length=0.21, meat="#a5593a", seed=0):
    """A sparerib along x; the bone looks out at both ends."""
    c = Clay().tube([(-length / 2, 0.03, 0), (length / 2, 0.034, 0)], 0.0135, "#fbf1dc", 7)
    for s in (-1, 1):
        for z in (-0.0095, 0.0095):
            c.ball((s * length * 0.5, 0.032, z), 0.0155, "#fbf1dc", 1)
    return c.ball((0, 0.034, 0), (length * 0.33, 0.038, 0.045), meat, 2, 0.08, seed, 0.8, gloss=0.6).ball((0, 0.056, -0.006), (length * 0.25, 0.018, 0.024), mix(meat, "#f3c09a", 0.5), 1, 0.1, seed, 0.8, gloss=0.6)


def _steak(size=0.1, skin="#7f929e", flesh="#fbcdb8", h=0.026):
    """A slice right through a fish: skin outside, open at the belly, which looks to -z."""
    t = np.radians(np.linspace(-146, 146, 15))
    out = np.stack([0.64 * size * np.sin(t) * (1 - 0.22 * (t / 2.55) ** 4), size * np.cos(t)], 1)
    ins = np.stack([0.15 * size * np.sin(t), -0.34 * size + 0.2 * size * np.cos(t)], 1)
    p = [ins * (1 - k) + out * k for k in (0, 0.45, 0.8, 1)]
    c = _sheet(np.stack([np.stack([q[:, 0], 0 * t + h - 0.004 * (i % 3 == 0), q[:, 1]], 1) for i, q in enumerate(p)], 1), np.array([[mix(flesh, "#e2a58a", 0.35 * (i % 2)), rgb(flesh), rgb(skin)] for i in range(14)]), 0.4)
    n = np.stack([np.sin(t), 0 * t, np.cos(t)], 1)
    c.grid(np.stack([np.stack([out[:, 0], 0 * t + y, out[:, 1]], 1) for y in (0, h - 0.004)], 1), skin, 0.6, normals=np.stack([n, n], 1))
    c.grid(np.stack([np.stack([ins[:, 0], 0 * t + y, ins[:, 1]], 1) for y in (0, h - 0.004)], 1), mix(flesh, "#c98a7a", 0.4), 0.2, normals=np.stack([-n, -n], 1))
    return c.ball((0, h, 0.02 * size), (0.1 * size, 0.004, 0.1 * size), "#d9b08a", 1)


def chao_suon():
    return _chao(_crock("#eed3a0", "#8a4a26", "#d29a66"), (_rib(seed=1), -0.03, 0.08, 14, 0.0, 1.25), (_rib(seed=2), 0.0, -0.06, -10, 0.0, 1.25), (_rib(seed=3), 0.01, 0.01, 68, 0.06, 1.2), (leek_slices(7, 0.205, 11, 0.032, 0.17), 0, 0))


def chao_ca_hanh():
    return _chao(_ware("#fbf2dc", "slate"), (_steak(0.12), -0.13, 0.05, 48, 0.0), (_steak(0.12), -0.02, 0.09, 12, 0.012), (_tail_piece(0.24, "#9fb2bd", 5, "#f7a99a"), 0.1, 0.03, 62, 0.012), (shredded(14, 0.055, "#6cb03a", 14, 0.006, 0.13), -0.05, -0.12, 0, 0.01), (shredded(9, 0.045, "#fbfbe6", 15, 0.006, 0.12), -0.04, -0.12, 0, 0.02),
                 (_dill(0.13, 5), -0.09, -0.14, -75, 0.02), (_dill(0.13, 6), -0.02, -0.16, 82, 0.02), (leek_slices(3, 0.045, 4, 0.034), 0.13, -0.12), grains=34)


def chao_tom():
    return _chao(_crock("#f9c795", "#c4582a", "#eda679", 1), *[(prawn(size=1.3), 0.105 * (i - 1), 0.085, 100, 0.0) for i in range(3)], *[(prawn(size=1.3), 0.105 * (i - 0.5), 0.0, 100, 0.02) for i in range(2)], (leek_slices(6, 0.2, 3, 0.032, 0.17), 0, 0), (scallion(8, 0.2, 17), 0, 0, 0, 0.004))


def chao_trung():
    swirl_ = _strip([((0.085 + 0.1 * k) * math.cos(TAU * 1.6 * k), 0.003, (0.085 + 0.1 * k) * math.sin(TAU * 1.6 * k)) for k in np.linspace(0, 1, 34)], 0.024, "#fffdf4")
    return _chao(_crock("#f8d874", "#2d2826", "#6a5c50"), (swirl_, 0, 0), (Clay().ball((0, 0.012, 0), (0.075, 0.05, 0.075), "#ff9d14", 3, gloss=1.0).ball((-0.02, 0.058, -0.022), (0.014, 0.004, 0.01), "#fff3d0", 1), 0, 0), (leek_slices(8, 0.205, 2, 0.032, 0.18), 0, 0))


def chao_dau():
    return _chao(_ware("#b0685c", "olive"), (beans(34, 0.1, 18, "#7a1f16", 0.022), 0, 0, 0, 0.004), (beans(16, 0.23, 19, "#8a2a1c", 0.02), 0, 0, 0, -0.004), grains=70)


def _braised(n, r, seed, size=0.056, lean="#7f3a22"):
    """Chunks of beef, soft from the pot, with streaks of fat."""
    c, rnd = Clay(), random.Random(seed)
    for x, _, z, yaw in scatter(n, r, seed):
        q, tone = size * rnd.uniform(0.85, 1.1), mix(lean, "#b56a48", rnd.random() * 0.5)
        c.ball((x, q * 0.72, z), (q * 1.1, q * 0.85, q), tone, 2, 0.12, rnd.randint(0, 99), 0.7, yaw=yaw, gloss=0.8)
        for k in (-0.35, 0.3):
            c.ball((x, q * 0.78, z), (q * 1.08, q * 0.86, q * 0.13), mix(tone, "#efc09a", 0.42), 1, 0.12, 3, 0.7, yaw=yaw + 6, gloss=0.8) if k < 0 else c.ball((x + 0.4 * q * math.sin(math.radians(yaw)), q * 0.74, z + 0.4 * q * math.cos(math.radians(yaw))), (q, q * 0.84, q * 0.1), mix(tone, "#4a1a10", 0.4), 1, 0.12, 4, 0.7, yaw=yaw)
    return c


def bo_sot_vang():
    return _dish("#7c2413", "wine", (_braised(7, 0.14, 21), -0.01, 0.02, 0, -0.012), (_braised(3, 0.05, 22, 0.05), 0, 0.02, 0, 0.05), (_quarter(0.062), 0.15, -0.09, -40, 0.004), (_quarter(0.062), -0.14, -0.1, 40, 0.004), (_quarter(0.06), 0.13, 0.14, 50, 0.004), (leek_slices(5, 0.08, 23, 0.034), 0.0, -0.17), (herbs(4, 0.1, 24), 0, 0.02, 0, 0.1))


def ca_sot_ca_chua():
    return _dish("#cf3318", "platter", (fish("#dd8f3a", 0.52, "#f6cf92"), 0.0, 0.01, 4, 0.0), (melted(0.075, "#d8351a", 3), 0.02, 0.0, 0, 0.082, (1.5, 1, 0.8)), (shredded(12, 0.06, "#7cbc48", 25, 0.005, 0.11), 0.03, 0.0, 0, 0.09), (shredded(8, 0.05, "#fbfbe6", 26, 0.005, 0.1), 0.03, 0.0, 0, 0.1),
                 (_quarter(0.05), -0.08, -0.13, 8, 0.0), (_quarter(0.05), 0.09, -0.13, -8, 0.0), (_quarter(0.05), -0.05, 0.135, 0, 0.0), (_quarter(0.05), 0.1, 0.13, 0, 0.0), (leek_slices(2, 0.03, 5, 0.034), -0.2, -0.05), (leek_slices(2, 0.03, 8, 0.034), 0.2, -0.08), squash=0.74)


def canh_tom_ca_chua():
    return _dish("#f4835a", "leafy", *[(prawn(size=1.45), x, z, yaw, 0.004) for x, z, yaw in ((0.11, 0.09, 60), (0.13, -0.05, 110), (0.02, -0.14, 160))], *[(_quarter(0.078), x, z, yaw, 0.006) for x, z, yaw in ((-0.02, 0.15, 10), (-0.13, 0.07, -38), (-0.14, -0.07, -100))],
                 *[(_dill(0.13, 30 + i), -0.03, 0.0, -40 + 75 * i, 0.012) for i in range(3)], (scallion(9, 0.22, 31), 0, 0, 0, 0.002))


def ga_ham_dau():
    return lay(_crock("#bd7526", "#4a6b3c", "#a3ad72"), (drumstick("#dc9440"), 0.05, 0.04, 40, -0.01, 1.2), (drumstick("#dc9440"), -0.06, -0.01, -48, 0.0, 1.2), (beans(38, 0.21, 33, "#8a2418", 0.021), 0, 0, 0, -0.006), (leek_slices(6, 0.2, 3, 0.038, 0.16), 0, 0, 0, -0.006), y=SOUP_Y)


# ---- 2: from the steamer
def _sticky(shape, colour="#fffdf6", n=340, seed=0):
    """Any shape as sticky rice: covered with grains."""
    p, rnd = shape.arrays()[0], random.Random(seed)
    face = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    size, c, on = np.linalg.norm(face, axis=1), Clay().put(shape), []
    c.c = [np.tile(mix(colour, "#d9cfb4", 0.35), (len(k), 1)) for k in c.c]
    share = np.cumsum(size * (face[:, 1] > -0.2 * size))
    for _ in range(n):
        i, (u, v) = np.searchsorted(share, rnd.random() * share[-1]), sorted((rnd.random(), rnd.random()))
        on.append((p[i, 0] * u + p[i, 1] * (v - u) + p[i, 2] * (1 - v), face[i]))
    return c.put(_specks(on, (0.024, 0.0115, 0.013), [mix(colour, "#cfc4a4", 0.07 * k) for k in range(4)], seed))


def _dome(r=0.2, h=0.15):
    return Clay().lathe([(r * 0.97, 0), (r, h * 0.16), (r * 0.92, h * 0.48), (r * 0.68, h * 0.8), (r * 0.36, h * 0.96), (0, h)], "#ffffff", 24)


def _banana_leaf(w=0.6, d=0.34, colour="#4d9b3a"):
    """A piece cut from a banana leaf, its rib along x."""
    if not food.DISHES:
        return Clay()
    pts = [[(x, 0.003 + 0.012 * abs(2 * x / w) ** 3 + 0.003 * (i % 2), z * d) for z in (-0.5, 0.06, 0.12, 0.5)] for i, x in enumerate(np.linspace(-w / 2, w / 2, 17))]
    return _sheet(pts, np.array([[mix(colour, "#8ccc55", 0.3 * (i % 2)), rgb("#cfe79a"), mix(colour, "#8ccc55", 0.3 * (i % 2))] for i in range(16)]), 0.3, mix(colour, "#1f4a26", 0.35))


def _lifted(c, scale=1.0):
    """In the steamer the food lies on a leaf whose edges stand up: low food has to lie higher there."""
    return c if food.DISHES else Clay().put(c, (0, 0.035, 0), scale=scale)


def _strew(n, r, make, top=0.0, seed=0):
    """n of what make(i) makes on a dome: top is its height in the middle, r where it would reach the ground."""
    return lay(Clay(), *[(make(i), x, z, yaw, top * math.sqrt(1 - (x * x + z * z) / r ** 2)) for i, (x, _, z, yaw) in enumerate(scatter(n, r * 0.72, seed))])


def _crisp(i):
    """A ring of fried shallot."""
    a = np.linspace(0.3 * i, 0.3 * i + 3.6 + 0.4 * (i % 3), 6)
    return Clay().tube([(0.016 * math.cos(t), 0.008 + 0.006 * math.sin(2 * t + i), 0.014 * math.sin(t)) for t in a], 0.0055, ("#9a4a18", "#c5732a", "#7f3a14")[i % 3], 4, 0.4)


def _flake(i):
    """A shaving of steamed mung bean."""
    return Clay().ball((0, 0.008, 0), (0.034, 0.006, 0.022), ("#ffe470", "#f7d04e", "#fff09c")[i % 3], 1, 0.1, i, pitch=14 * (i % 3 - 1), roll=12 * (i % 2), gloss=0.1)


def _shiitake(size=0.055, skin="#6e4226"):
    """A whole mushroom cap with a star cut into it."""
    c = Clay().lathe([(size * 0.8, 0), (size, size * 0.18), (size * 0.92, size * 0.42), (size * 0.55, size * 0.66), (0, size * 0.74)], ["#ecd6b0", skin, mix(skin, "#a8713f", 0.3), mix(skin, "#a8713f", 0.5)], 14, gloss=0.5)
    for k in range(3):
        c.ball((0, size * 0.40, 0), (size * 0.74, size * 0.38, size * 0.075), "#f3e2c0", 1, yaw=60 * k)
    return c


def _belly(size=0.075):
    """A cube of pork belly: skin, fat and lean."""
    w = size / 2
    return _bar([(w * 0.94, 0), (w, size * 0.1), (w, size * 0.42), (w, size * 0.66), (w, size * 0.86), (w * 0.9, size * 0.96)], ["#8a3f22", "#8a3f22", "#f3d0a2", "#9a4c2a", "#c2701f"], size, 0.8)


def xoi_xeo():
    return lay(_banana_leaf(0.46, 0.46), (_sticky(_dome(0.205, 0.152), "#ffc61e", seed=6), 0, 0), (_strew(24, 0.19, _flake, 0.153, 3), 0, 0), (_strew(20, 0.15, _crisp, 0.17, 5), 0, 0, 0, 0.008))


def xoi_lap_xuong():
    return _lifted(lay(_banana_leaf(0.6, 0.31), (_sticky(Clay().ball((0, 0.063, 0), (0.25, 0.064, 0.1), "#ffffff", 2, box=0.7)), 0, 0.045), (lap_xuong(7, 0.05, 0.058, 2), 0, 0.03, 0, 0.1, (1, 1, 1.3)), (lap_xuong_whole(0.36, 0.033), 0, -0.095, 0, 0.004), (scallion(14, 0.2, 40), 0, 0.03, 0, 0.085, (1.1, 1, 0.35))))


def xoi_thit_trung():
    mound = Clay().lathe([(0.225, 0), (0.24, 0.03), (0.226, 0.07), (0.19, 0.09), (0.15, 0.078), (0, 0.066)], "#ffffff", 26)
    return lay(_lotus(), (_sticky(mound, "#fff3d6", seed=2), 0, 0), *[(_belly(0.08), x, z, yaw, y) for x, z, yaw, y in ((-0.12, 0.06, 20, 0.068), (-0.03, 0.085, -15, 0.068), (-0.1, -0.045, 40, 0.068), (-0.075, 0.03, 70, 0.142))],
               (Clay().put(boiled_egg(0.075), pitch=-20), 0.09, 0.05, 24, 0.08), (Clay().put(boiled_egg(0.075), pitch=-26), 0.045, -0.085, -32, 0.085), (scallion(8, 0.13, 41), 0, 0.0, 0, 0.09), (chilli(0.09), 0.15, -0.05, -50, 0.085))


def xoi_thap_cam():
    c, long, wide = Clay(), 0.33, 0.16                                          # upright: the cone's tip at the origin, what is in it on top
    if food.DISHES:
        c.lathe([(wide * k / 8, long * k / 8) for k in range(9)] + [(wide * 0.96, long)], [("#4d9b3a", "#66b047")[k % 2] for k in range(9)], 24, gloss=0.3)
    c = lay(c, (_sticky(Clay().ball((0, -0.004, 0), (0.144, 0.055, 0.144), "#ffffff", 2, box=0.9), "#ffe6ae", seed=4), 0, 0), (_omelette(24, 0.07, 1), 0.0, 0.055, 0, 0.04), *[(lap_xuong(1, 0.052, seed=i), x, z, yaw, 0.036) for i, (x, z, yaw) in enumerate(((-0.085, 0.0, 170), (-0.045, -0.075, 215), (0.04, -0.08, 260)))],
            (scallion(6, 0.06, 42), 0, 0, 0, 0.05), y=long)
    return Clay().put(c, (0.305, 0.0, 0.1), yaw=-22, roll=64, scale=1.18) if food.DISHES else _lifted(Clay().put(c, (0, 0.02 - long, 0)), 1.5)


def xoi_nam():
    return lay(_lotus(0.31, 0.075, "#4a8a3f"), (_sticky(_dome(0.205, 0.132), "#dcb878", seed=8), 0, 0, 0, 0.004), *around(5, 0.125, lambda i: Clay().put(_shiitake(0.06), pitch=-26), 0.3, 0.085), (_shiitake(0.066), 0, 0, 20, 0.13), (_strew(26, 0.205, _crisp, 0.132, 7), 0, 0, 0, 0.012))


def _cuon(length=0.36, r=0.033, seed=0, inside_="#b06c4a", dark="#4a3024", bits=6):
    """A sheet of steamed rice batter rolled up along x; what is in it shows through."""
    x, rnd, white = np.linspace(-0.5, 0.5, 9) * length, random.Random(seed), "#f4ecda"
    c = Clay().put(Clay().tube([(k, 0, 0.002 * math.sin(40 * k + seed)) for k in x], [r * q for q in (0.86, 0.98, 1, 0.97, 1, 0.98, 1, 0.98, 0.86)], white, 10, 0.8), (0, r * 0.8, 0), scale=(1, 0.8, 1))
    c.put(Clay().tube([(k, 0, 0) for k in x * 1.02], [r * q for q in (0.6, 0.72, *(rnd.uniform(0.7, 0.8) for _ in range(5)), 0.72, 0.6)], [mix(inside_, white, 0.12 if i in (0, 7) else rnd.uniform(0.4, 0.6)) for i in range(8)], 8, 0.8), (0, r * 0.86, -r * 0.08), scale=(1, 1.02, 1))
    for i in range(bits):
        c.ball(((i + rnd.uniform(0.2, 0.8)) / bits * length * 0.9 - length * 0.45, r * 1.56, rnd.uniform(-0.45, 0.2) * r), (0.011, 0.004, 0.006), mix(dark, white, rnd.uniform(0, 0.3)), 0, yaw=rnd.uniform(0, 180), gloss=0.6)
    return c


def banh_cuon_thit():
    cha = Clay().slice((0, 0, 0), 0.055, 0.016, [(0.8, "#e3a578"), (1, "#8f4518")], 16, rim="#7a3812", gloss=0.5)  # cinnamon pork, which goes with it
    c = lay(_banana_leaf(0.58, 0.34), *[(_cuon(0.36, 0.033, i), -0.07 + 0.014 * (-1) ** i, -0.134 + 0.067 * i, 0, 0.006) for i in range(5)], (_strew(24, 0.13, _crisp, 0, 9), -0.07, 0.0, 78, 0.056, (1.1, 1, 0.55)),
            *[(Clay().put(cha, pitch=-24), 0.2, 0.1 - 0.062 * i, 0, 0.03) for i in range(4)], (herbs(3, 0.09, 44), 0.07, 0.0, 60, 0.06))
    return Clay().put(c, yaw=8)


def _lacquer_tray(r=0.262, colour="#b3261e"):
    """Red inside, black outside, with a golden rim and round corners."""
    if not food.DISHES:
        return Clay()
    return Clay().lathe([(0, 0), (r * 0.9, 0), (r, 0.034), (r * 0.965, 0.038), (r * 0.9, 0.012), (0, 0.012)], ["#2a1a18", "#2a1a18", "#e9b53a", colour, colour], 48, gloss=0.9, squash=0.86,
                        wobble=lambda a, q, y: (q / (abs(math.cos(a)) ** 6 + abs(math.sin(a)) ** 6) ** (1 / 6), y))


def _ear(i):
    """A shred of black mushroom."""
    return Clay().leaf((0, 0.004, -0.022), 0.05, 0.034, ("#33211b", "#4a3026")[i % 2], "#6b4a3a", yaw=0, curl=0.25, wave=0.09, n=5, gloss=0.6)


def banh_cuon_trung():
    def one(i):
        """A thick roll along z, cut open: the yolk runs out."""
        c = Clay().put(slanted(0.07, 0.25, ["#f4ecda", "#f9e8bb", "#f4ecda"], [(1, "#fbf5e8"), (0.87, "#ffd75e"), (0.68, "#fbf5e8"), (0.55, "#ffa21a")], 0.6, 18, 0.8), scale=(1, 0.85, 1))
        c.tube([(0.034, 0.108, 0.17), (0.03, 0.111, 0.05), (0.036, 0.108, -0.08)], 0.005, "#d9cba8", 4)  # where the skin ends
        return lay(c, (melted(0.05, "#ffa21a", i), 0.01 * (i - 1), -0.165, 0, -0.002), *[(_ear(i + k), 0.02 * (-1) ** k, 0.06 - 0.05 * k, 70 * i + 50 * k, 0.112) for k in range(4)], *[(_crisp(i + k), -0.025 * (-1) ** k, 0.075 - 0.045 * k, 0, 0.108) for k in range(4)])
    return lay(_lacquer_tray(), *[(one(i), x, 0.03, yaw, 0.012) for i, (x, yaw) in enumerate(((-0.152, 5), (0, 0), (0.152, -5)))])


def banh_cuon_tom():
    return lay(_tray(leaf=True), *around(9, 0.185, lambda i: Clay().put(_cuon(0.125, 0.042, i, "#f0642c", bits=2), yaw=90), 0.1, 0.012), (prawns(3, 0.062, 1, size=1.15), 0, 0, 0, 0.02), *around(6, 0.13, _ear, 0.4, 0.06), *around(9, 0.2, lambda i: scallion(1, 0, i), 0.12, 0.066))


_PYRAMID = ((0.94, 0), (1, 0.05), (0.92, 0.2), (0.62, 0.56), (0.32, 0.86), (0.15, 0.97), (0, 1))
_BUN = ((0.72, 0), (0.97, 0.14), (1, 0.38), (0.84, 0.7), (0.5, 0.92), (0.2, 0.99), (0, 1))


def _loaf(r, h, colour, outline=_BUN, p=2, half=False, gloss=0.5, cut="#fffaf0"):
    """Something that stands on the table and narrows upwards; p: 2 is round, 5 has four sides. half: only the part behind the cut, which looks to -z."""
    f = lambda a: 1 / (abs(math.cos(a)) ** p + abs(math.sin(a)) ** p) ** (1 / p)
    c = Clay().grid([[(r * q * f(a) * math.cos(a), h * y, r * q * f(a) * math.sin(a)) for q, y in outline] for a in np.linspace(0, math.pi if half else TAU, 17 if half else 33)], colour, gloss)
    for (q, y), (q1, y1) in zip(outline, outline[1:]) if half else ():
        a, b, d, e = (-r * q, h * y, 0), (r * q, h * y, 0), (r * q1, h * y1, 0), (-r * q1, h * y1, 0)
        c.add([a, b, d, a, d, e], [(0, 0, -1)] * 6, cut, 0.3)
    return c


def banh_gio():
    leaf_, tie = ("#3f8a34", "#58a63f"), "#f0dc9a"
    whole = _loaf(0.125, 0.19, leaf_[0], _PYRAMID, 5)
    for a in (0, 90):
        whole.put(Clay().tube([(-0.128, 0.008, 0), (-0.118, 0.04, 0), (-0.045, 0.158, 0), (0, 0.196, 0), (0.045, 0.158, 0), (0.118, 0.04, 0), (0.128, 0.008, 0)], 0.0055, tie, 5), yaw=a)
    whole.leaf((0, 0.18, 0), 0.07, 0.05, leaf_[1], tie, yaw=40, pitch=-50, n=4).leaf((0, 0.18, 0), 0.07, 0.05, leaf_[1], tie, yaw=-60, pitch=-40, n=4)
    open_ = _loaf(0.125, 0.17, "#f4ecd8", _PYRAMID, 5, True, 0.9, "#fbf6e8")
    open_.ball((0, 0.062, 0), (0.066, 0.046, 0.012), "#8a4a2c", 2, 0.1, 3)
    for i, (x, _, y, yaw) in enumerate(scatter(13, 0.052, 6)):
        open_.ball((x, 0.062 + y * 0.72, -0.012), (0.013, 0.010, 0.008), ("#6b3420", "#b5683f", "#f6ead8", "#3a2a22")[i % 4], 1, 0.1, i)
    flaps = Clay()
    for i, a in enumerate((-125, -60, 0, 60, 125)) if food.DISHES else ():
        flaps.leaf((0, 0.002, 0), 0.25, 0.18, leaf_[i % 2], "#b5dc7a", yaw=a + 180, curl=0.0, pitch=-2)
    return Clay().put(lay(Clay(), (whole, -0.155, 0.13, 20), (flaps, 0.09, -0.05, 0, 0, (1, 0.35, 1)), (open_, 0.09, -0.04, -8, 0.012, 1.2)), scale=0.96)


def _pleated(r, colour):
    """A steamed bun with its dough gathered at the top."""
    c = _loaf(r, r * 0.88, colour)
    for i in range(9):
        c.tube([(r * q * math.cos(i * TAU / 9 + k), r * 0.88 * y, r * q * math.sin(i * TAU / 9 + k)) for q, y, k in ((0.06, 1.0, 0), (0.3, 0.97, 0.25), (0.56, 0.885, 0.5), (0.8, 0.735, 0.65))], (0.011, 0.009, 0.007, 0.002), mix(colour, "#c9a878", 0.45), 4)
    return c.ball((0, r * 0.88, 0), (0.016, 0.012, 0.016), mix(colour, "#c9a878", 0.3), 1)


def banh_bao_lap_xuong():
    white = "#f6eedd"
    c = _loaf(0.21, 0.19, white, half=True).ball((0, 0.088, 0), (0.152, 0.068, 0.008), "#c07a3e", 2, 0.05, 2)
    c.ball((0.012, 0.086, -0.006), (0.062, 0.058, 0.010), "#ffffff", 2, gloss=0.7).ball((0.012, 0.084, -0.016), (0.034, 0.033, 0.008), "#ffab1c", 2, gloss=0.8)
    for x, y in ((-0.098, 0.098), (-0.064, 0.056), (0.108, 0.086)):
        c.put(lap_xuong(1, 0.039, seed=3), (x, y - 0.012, -0.006), pitch=-90)
    return lay(Clay(), (basket(), 0, 0, 0, 0, 0.99), (Clay().put(c, pitch=14), -0.06, -0.10, 10, 0.05), (_pleated(0.15, white), 0.115, 0.125, 0, 0.034))


def _com_cake(length=0.16, seed=0, w=0.082):
    c, rnd = _bar([(w * 0.95, 0), (w, 0.01), (w, 0.042), (w * 0.92, 0.052)], ["#7fb43a", "#8cc040", "#97ca4a"], length, 0.3), random.Random(seed)
    for _ in range(16):
        c.ball((rnd.uniform(-0.85, 0.85) * w, 0.053, rnd.uniform(-0.44, 0.44) * length), (0.011, 0.003, 0.006), ("#c4e27c", "#6a9e2e")[rnd.random() < 0.4], 0, yaw=rnd.uniform(0, 180))
    return c


def banh_com():
    slab = lambda i: _com_cake(0.082, i).ball((0, 0.027, -0.0405), (0.066, 0.0155, 0.003), "#ffcf3a", 2, 0.03, i, 0.5)
    ribbon = Clay()
    for a in (0, 90):
        ribbon.put(Clay().tube([(-0.0835, 0.0, 0), (-0.0835, 0.048, 0), (-0.076, 0.056, 0), (0.076, 0.056, 0), (0.0835, 0.048, 0), (0.0835, 0.0, 0)], 0.0065, "#d8281e", 5, 0.6), yaw=a)
    for a in (-50, 50, 130, 230):
        ribbon.leaf((0, 0.058, 0), 0.05, 0.03, "#d8281e", "#f0584a", yaw=a, pitch=-22, n=4)
    c = lay(Clay(), (_com_cake(seed=1), -0.11, 0.1, 6), (_com_cake(seed=2), 0.1, 0.11, -8), (_com_cake(seed=3), -0.02, 0.1, 14, 0.054), (ribbon, -0.02, 0.1, 14, 0.054), (slab(4), -0.105, -0.11, 10, 0, 1.12), (slab(5), 0.1, -0.12, -12, 0, 1.12))
    return Clay().put(c, scale=1.24)


def banh_dau_xanh():
    one = _bar([(0.046, 0), (0.049, 0.01), (0.049, 0.06), (0.043, 0.069)], ["#e9bc3f", "#f8d863", "#fde58a"], 0.097, 0.15)
    for a in (0, 60, 120):
        one.ball((0, 0.069, 0), (0.031, 0.0025, 0.006), "#dba22c", 0, yaw=a)
    paper = _sheet([[(x, 0.002, z) for z in (-0.232, -0.212, 0.212, 0.232)] for x in (-0.232, -0.212, 0.212, 0.232)], np.array([[rgb("#c8281e" if i == j == 1 else "#f2c14a") for j in range(3)] for i in range(3)]), 0.3) if food.DISHES else Clay()
    at = [(i * 0.101 - 0.101, k * 0.101 - 0.101, 0.0) for i in range(3) for k in range(3)] + [(i * 0.101 - 0.05, k * 0.101 - 0.05, 0.069) for i in range(2) for k in range(2)] + [(0, 0, 0.138)]
    return Clay().put(lay(Clay(), (paper, 0, 0), *[(one, 1.24 * x, 1.24 * z, 3 * ((i * 7) % 3 - 1), 1.24 * y + 0.004, 1.24) for i, (x, z, y) in enumerate(at)]), yaw=-24)


def gio_trung():
    c = Clay().tube([(x, 0.088, 0) for x in np.linspace(-0.24, 0.13, 10)], 0.088, [("#3f8a34", "#4f9a3c")[i % 2] for i in range(9)], 18, 0.35)
    c.tube([(0.12, 0.088, 0), (0.2, 0.088, 0)], 0.08, "#f0c8aa", 18, 0.5)
    for x in (-0.18, -0.07, 0.04):
        c.tube([(x - 0.005, 0.088, 0), (x + 0.005, 0.088, 0)], 0.0915, "#f0dc9a", 18, cap=False)
    for a in (0.5, 1.57, 2.6):
        c.tube([(-0.24, 0.088 + 0.09 * math.sin(a), -0.09 * math.cos(a)), (0.13, 0.088 + 0.09 * math.sin(a), -0.09 * math.cos(a))], 0.004, "#f0dc9a", 4)
    def cut_(i):
        s, rnd = Clay().slice((0, 0, 0), 0.084, 0.018, [(0.9, "#f7dac4"), (1, "#e2a888")], 20, rim="#d99a78", gloss=0.5), random.Random(i)
        s.ball((0, 0.018, 0), (0.044, 0.003, 0.044), "#fffaf0", 2).ball((0, 0.019, 0), (0.027, 0.005, 0.027), "#ffab1c", 2)
        for k in range(9):
            a, q = rnd.uniform(0, TAU), rnd.uniform(0.6, 0.82) * 0.084
            s.ball((q * math.cos(a), 0.018, q * math.sin(a)), (0.0055, 0.002, 0.0055), ("#fff3e6", "#ffc93c", "#5a3a2a")[k % 3], 0)
        return Clay().put(s, roll=-24)
    bulb = lambda: Clay().lathe([(0, 0), (0.016, 0.004), (0.026, 0.02), (0.018, 0.036), (0.007, 0.046), (0.008, 0.062)], ["#fbe9f0", "#fdf6fa", "#fdf6fa", "#e8f3cf", "#a9d46a"], 12, gloss=0.7)
    return lay(Clay(), (c, 0.0, 0.11, 6), *[(cut_(i), -0.17 + 0.085 * i, -0.09 - 0.012 * i, 0, 0.036) for i in range(4)], *[(Clay().put(bulb(), pitch=-70), x, z, yaw, 0.022) for x, z, yaw in ((0.2, -0.06, 30), (0.24, -0.12, 70), (0.2, -0.17, -20))])


def trung_hap_tom():
    c = Clay()
    if food.DISHES:
        c.lathe([(0, 0), (0.2, 0), (0.32, 0.022), (0.332, 0.03), (0.31, 0.026), (0.2, 0.01), (0, 0.01)], ["#e8eef4", "#e8eef4", "#2a5fb4", "#2a5fb4", "#f8f5ee", "#f8f5ee"], 36, gloss=0.8)
        c.lathe([(0.12, 0.01), (0.19, 0.045), (0.238, 0.11), (0.25, 0.165), (0.243, 0.172), (0.232, 0.166), (0.226, 0.13)], ["#2a5fb4", "#4a80d0", "#4a80d0", "#f8f5ee", "#f8f5ee", "#e4e9ef"], 36, gloss=0.8)
    c.lathe([(0.15, 0.03), (0.215, 0.08), (0.229, 0.14), (0.215, 0.15), (0, 0.153)], ["#f2b93a", "#f7c548", "#ffe08a", "#ffd65e"], 30, gloss=0.9)
    return lay(c, *around(3, 0.085, lambda i: Clay().put(prawn(size=1.25), yaw=80), 0.0, 0.15), (scallion(11, 0.19, 50), 0, 0, 0, 0.151), (chilli(0.06), 0.0, 0.0, 30, 0.152))


def tom_hap_hanh():
    onion = lambda r: Clay().lathe([(r * 0.76, 0.014), (r * 0.8, 0), (r, 0), (r * 1.03, 0.016), (r * 0.76, 0.016)], ["#fbf3ff", "#b87cc6", "#b87cc6", "#fbf3ff"], 16, gloss=0.5)
    rings = (0.062, -0.14, -0.17, 0.012), (0.045, -0.13, -0.16, 0.03), (0.066, 0.0, -0.2, 0.012), (0.048, 0.01, -0.19, 0.03), (0.06, 0.13, -0.17, 0.012), (0.042, 0.12, -0.17, 0.03), (0.05, -0.05, 0.03, 0.088), (0.046, 0.08, 0.07, 0.088)
    return _lifted(lay(_tray(leaf=True), *[(_whole_prawn(0.32, 1.1, fat=1.35), -0.17 + 0.088 * i, 0.04 + 0.005 * (-1) ** i, -6, 0.02) for i in range(5)], *[(onion(r), x, z, 0, y) for r, x, z, y in rings], (scallion(10, 0.2, 52), 0, -0.02, 0, 0.03)))


# ---- 3: from the oven. Nobody cuts a cake in its mould: there the moon cakes are whole
def _coiled(length=0.4, turns=6):
    """A sweet sausage with a string of dough wound round it, along x."""
    c, red, fat = Clay(), "#a32c20", ("#f6cdb4", 0.10)
    c.tube([(-length * 0.4, 0.074, 0), (length * 0.4, 0.074, 0)], 0.04, red, 12, 0.6)
    for s in (-1, 1):
        c.ball((s * length * 0.4, 0.074, 0), (0.048, 0.04, 0.04), red, 2, seed=s + 2, gloss=0.5, spots=fat)
    t = np.linspace(0, 1, turns * 12 + 1)
    a = TAU * (turns * t - 0.25)
    path = np.stack([length * 0.78 * (t - 0.5), 0.074 + 0.046 * np.sin(a), -0.046 * np.cos(a)], 1)
    c.tube(path, 0.031 * np.minimum(1, 0.45 + 6 * np.minimum(t, 1 - t)), [mix("#f6cf86", "#e39a3a", 0.5 + 0.5 * math.sin(k)) for k in a], 8, 0.5)
    for x, _, z, yaw in scatter(16, 1, 3):
        c.ball((x * length * 0.36, 0.149, z * 0.03), (0.007, 0.004, 0.0045), "#fff6e0", 0, yaw=yaw)
    return c


def banh_mi_lap_xuong():
    return lay(Clay(), *[(_coiled(), 0.01 * i, 0.165 * i, 5 * (-1) ** i) for i in (1, 0, -1)])


def _stick(r=0.035, length=0.54):
    """A long thin roll along x, split at the front, cheese and sausage in the split."""
    t = np.linspace(-1, 1, 11)
    c = Clay().tube([(length / 2 * k, r, 0) for k in t], [r * math.sqrt(max(0.1, 1 - abs(k) ** 8)) for k in t], "#dc9238", 9, 0.4)
    c.tube([(length * 0.44 * k, r * 1.45, -r * 0.72) for k in t[1:-1]], 0.010, "#ffd84f", 5, 0.6)
    for i in range(5):
        x = length * 0.18 * (i - 2)
        c.ball((x, r * 1.5, -r * 0.86), (0.024, 0.009, 0.009), "#b8352a", 1, gloss=0.6).ball((x + 0.03, r * 1.93, r * 0.1), (0.006, 0.005, 0.02), "#f8d794", 0, yaw=35)
    return c


def banh_mi_que():
    c = lay(Clay(), *[(_stick(), 0.26 * math.cos(math.radians(d)) - 0.24, 0.45 * math.sin(math.radians(d)), -d, up) for d, up in ((-15, 0), (-5, 0), (5, 0), (15, 0), (-9, 0.05), (4, 0.052))])
    if food.DISHES:  # a paper bag round their ends
        x, white, red = [0, 0.002, 0.03, 0.06, 0.09, 0.12, 0.15, 0.18, 0.24], "#fdfaf0", "#d8402f"
        bag = Clay().tube([(k, 0, 0) for k in x], [0.02] + [0.125 + 0.15 * k for k in x[1:]], [white, white, white, red, white, white, red, white, white], 18, 0.1, cap=False)
        c.put(bag, (-0.285, 0.075, 0), scale=(1, 0.46, 1))
    return Clay().put(c, yaw=-38)


def banh_mi_o_mai():
    """A loaf plaited of three strings of dough, dried fruit in the furrows."""
    c, t = Clay(), np.linspace(0, 1, 36)
    for s in range(3):
        a, slim = TAU * (1.5 * t + s / 3), np.sin(np.pi * (0.03 + 0.94 * t)) ** 0.5
        path = np.stack([0.55 * (t - 0.5), 0.056 + 0.032 * (1 + np.sin(2 * a)) * slim, 0.078 * np.sin(a) * slim], 1)
        c.tube(path, 0.056 * slim, [mix("#f3c877", "#d1802c", 0.5 + 0.5 * math.sin(2 * k)) for k in a], 10, 0.6)
    for i, (x, z, up) in enumerate(((-0.21, 0, 0.097), (-0.13, 0.05, 0.122), (-0.1, -0.06, 0.122), (-0.02, 0.01, 0.12), (0.05, -0.06, 0.122), (0.07, 0.05, 0.127), (0.14, -0.01, 0.117), (0.21, 0.03, 0.097), (0, -0.1, 0.082), (0.15, -0.075, 0.072))):
        c.put(_mai(0.032, ("#5a2436", "#e0702b", "#7a3a1e")[i % 3], i), (x, up, z), yaw=50 * i)
    return Clay().put(c, yaw=-28)


def banh_trung_muoi():
    yolk = lambda i: Clay().ball((0, 0.022, 0), (0.044, 0.038, 0.044), "#ff9414", 2, gloss=1.0)
    return lay(cake(0.2, 0.14, "#f9d568", "#ffe48e", cream="#fff3cf", layers=[(0.42, "#fff8e2")]), *around(7, 0.143, yolk, 0.3, 0.146), (shredded(30, 0.075, "#ffc22e", 3, 0.008, 0.07), 0, 0, 0, 0.145))


def _moon(r=0.175, h=0.12):
    """A round moon cake as it comes out of its mould: fluted side, a rim and a flower on top."""
    dark, skin, light = "#a35a1b", "#cf7f28", "#efb04e"
    c = Clay().lathe([(r * 0.93, 0), (r, h * 0.1), (r, h * 0.88), (r * 0.95, h), (r * 0.82, h), (r * 0.78, h * 0.94), (0, h * 0.94)], [dark, skin, mix(skin, light, 0.5), light, skin, dark], 64, gloss=0.5,
                     wobble=lambda a, q, y: (q * (1 + 0.035 * math.cos(16 * a) * (q > r * 0.8)), y))
    return lay(c, *around(8, r * 0.46, lambda i: Clay().ball((0, 0, 0), (r * 0.12, 0.014, r * 0.24), light, 1, gloss=0.5), 0.4, h * 0.94))


def _moon_square(w=0.108, h=0.1):
    """The square kind: ribs all round, a frame, a lozenge and corners on top."""
    dark, skin, light, top = "#a35a1b", "#cf7f28", "#efb04e", h * 0.95
    c = Clay().ball((0, h * 0.48, 0), (w, h * 0.48, w), dark, 2, box=0.3, gloss=0.5).ball((0, top, 0), (w * 0.16, 0.014, w * 0.16), light, 1, gloss=0.5)
    side = Clay().tube([(-w * 0.93, top, w * 0.9), (w * 0.93, top, w * 0.9)], w * 0.1, light, 6, 0.5).tube([(-w * 0.36, top, 0), (0, top, w * 0.36)], w * 0.08, light, 5, 0.5)
    side.ball((w * 0.56, top, w * 0.56), (w * 0.15, 0.012, w * 0.15), light, 1, gloss=0.5)
    for x in (-0.85, -0.51, -0.17, 0.17, 0.51, 0.85):
        side.tube([(x * w, 0.01, w * 0.96), (x * w, h * 0.88, w * 0.96)], w * 0.135, skin, 6, 0.4)
    return lay(c, *[(side, 0, 0, turn) for turn in (0, 90, 180, 270)])


def banh_nuong_thap_cam():
    s = _slice(0.225, 0.13, ("#cf7f28", 0), ("#eab465", 0.012))
    for k, (x, _, z, yaw) in enumerate(scatter(15, 1, 2)):
        s.ball((x * 0.086, 0.039, z * 0.044), (0.015, 0.005, 0.012), ("#5a2436", "#fff6dc", "#d9501b", "#7a3a1e")[k % 4], 1, yaw=yaw)
    return lay(Clay(), *[(_moon_square(), *at) for at in ((-0.12, 0.125, 3), (0.12, 0.125, -3), (-0.12, -0.115, -2))], _lean(s, 0.13, -0.075, 0.13, -4) if food.DISHES else (_moon_square(), 0.12, -0.115, 4))


def banh_nuong_trung():
    if not food.DISHES:
        return lay(Clay(), *around(3, 0.165, lambda i: _moon(0.145, 0.11)))
    s = _slice(0.265, 0.14, ("#cf7f28", 0), ("#a8562a", 0.014)).ball((0, 0.034, 0), (0.054, 0.012, 0.05), "#ff8f12", 2, gloss=0.8).ball((0, 0.037, 0), (0.034, 0.012, 0.03), "#ffb640", 2, gloss=0.8)
    for k, (x, _, z, yaw) in enumerate(scatter(14, 1, 2, inner=0.72)):
        s.ball((x * 0.1, 0.039, z * 0.042), (0.015, 0.005, 0.012), ("#4a1c30", "#f0802e", "#5e2a16")[k % 3], 1, yaw=yaw)
    return lay(Clay(), (_moon(), 0, 0.11), _lean(s, -0.142, -0.145, 0.14, 14), _lean(s, 0.142, -0.145, 0.14, -14))


def _pia(r=0.125, h=0.075):
    """A flaky cake: pale layers round its edge, a red stamp on top."""
    pale, gold, dot = "#fff0cc", "#e3b061", Clay().ball((0, 0, 0), (r * 0.12, 0.004, r * 0.14), "#d8301c", 1)
    c = Clay().lathe([(r * q, h * y) for q, y in ((0.82, 0), (0.98, 0.2), (1, 0.42), (0.93, 0.46), (0.96, 0.66), (0.88, 0.7), (0.89, 0.86), (0.7, 0.98), (0, 1))], [gold, pale, gold, pale, gold, pale, "#f7d58a", "#f2c468"], 26, gloss=0.3,
                     wobble=lambda a, q, y: (q * (1 + 0.02 * math.sin(3 * a + 90 * y)), y))
    return lay(c, (dot, 0, 0, 0, h), *around(6, r * 0.34, lambda i: dot, 0.0, h))


def banh_pia_dau():
    s = _slice(0.23, 0.095, ("#e3b061", 0), ("#fff3d6", 0.006), ("#e3b061", 0.013), ("#fff3d6", 0.018), ("#e6c23a", 0.025))
    return lay(leaf_mat(0.32), (_pia(), -0.12, 0.1, 0, 0.004), (_pia(), -0.11, 0.09, 40, 0.079), (_pia(), 0.14, 0.09, 20, 0.004), _lean(s, -0.09, -0.12, 0.095, 10), _lean(s, 0.15, -0.13, 0.095, -14))


def _slab(i):
    """A bar of baked banana cake, half a banana along its top and a slice of one in its cut side."""
    t, turn = np.linspace(-1, 1, 11), 180 * (i % 2)
    half = lambda r, long, colour: Clay().put(Clay().tube([(0.04 * (1 - k * k) - 0.022, 0, long * k) for k in t], [r * max(0.35, 1 - abs(k) ** 5) for k in t], colour, 8, 0.5), scale=(1, 0.42, 1))
    c = Clay().ball((0, 0.052, 0), (0.088, 0.052, 0.165), "#8f4726", 3, 0.02, i, 0.35, gloss=0.5).ball((-0.03, 0.055, -0.163), (0.034, 0.03, 0.006), "#ffe08a", 1).ball((-0.03, 0.055, -0.168), (0.013, 0.011, 0.004), "#fff3c8", 1)
    lay(c, (half(0.058, 0.138, "#d9892a"), 0, 0, turn, 0.096), (half(0.048, 0.13, "#ffe08a"), 0, 0, turn, 0.106), (half(0.018, 0.085, "#fff3c8"), 0, 0, turn, 0.1215))
    return lay(c, *[(_mai(0.023, colour, k, 1), x, z, 0, up) for k, (colour, x, z, up) in enumerate((("#3a0f24", 0.04, -0.158, 0.05), ("#d9601b", 0.022, -0.16, 0.008), ("#5a2436", 0.07, 0.07, 0.095), ("#e0702b", -0.068, -0.09, 0.095)))])


def banh_chuoi_nuong():
    return lay(Clay(), (_slab(0), -0.19, 0.03, 2), (_slab(1), 0, 0.03, -1), (_slab(2), 0.19, -0.02, -7))


def _roll(thick=0.05, r=0.1):
    """A cake rolled round cream and a banana, `thick` long, its spiral up."""
    a, far = np.linspace(0, 1.6 * TAU, 34), np.linspace(0.92, 0.47, 34) * r
    c = Clay().lathe([(r * 0.95, 0), (r, thick * 0.2), (r, thick * 0.85), (r * 0.94, thick), (0, thick)], ["#c9812e", "#d9923c", "#e8ad55", "#fffaf0"], 24, gloss=0.3)
    c.tube(np.stack([far * np.cos(a), np.full(34, thick), far * np.sin(a)], 1), 0.0105, "#f7c04a", 6)
    return c.lathe([(r * 0.36, thick), (r * 0.36, thick + 0.012), (r * 0.27, thick + 0.013), (0, thick + 0.012)], ["#f2b92e", "#ffd84f", "#fff0b0"], 14).ball((0, thick + 0.011, 0), (r * 0.08, 0.004, r * 0.08), "#c08a34", 0)


def banh_chuoi_sua():
    log = Clay().put(_roll(0.36), (0, 0.1, 0.18), yaw=180, pitch=90)  # along z
    for z in (-0.12, -0.04, 0.04, 0.12):
        log.put(banana(0.034, 0.014), (0, 0.196, z)).put(swirl(0.02), (0, 0.196, z + 0.04))
    return lay(Clay(), (log, -0.03, 0.1, 62), _lean(_roll(), -0.13, -0.14, 0.2, 8, 38), _lean(_roll(), 0.09, -0.15, 0.2, -10, 38))


def banh_socola_chuoi():
    slice_ = lambda i: Clay().put(banana(0.052, 0.016), pitch=-14)
    return lay(crust(0.27, 0.08, "#6e3a1c").lathe([(0.243, 0.064), (0, 0.07)], "#3a1a0c", 30, gloss=1.0), *around(11, 0.18, slice_, up=0.074), *around(6, 0.095, slice_, up=0.08), (chocolate(3, 0.036), 0, 0, 30, 0.085))


def _muffin(i):
    c = Clay().lathe([(0.066, 0), (0.098, 0.1), (0.094, 0.102), (0, 0.096)], "#f0c878", 56, gloss=0.1, wobble=lambda a, q, y: (q * (1 + 0.05 * math.sin(14 * a)), y))
    c.ball((0, 0.112, 0), (0.106, 0.058, 0.106), "#54290f", 3, 0.07, i, gloss=0.4)
    return lay(c, *around(3, 0.05, lambda k: _mai(0.031, ("#e0702b", "#a83a5a", "#f0a030")[(i + k) % 3], k + i), 0.4 + i, 0.15))


def banh_socola_o_mai():
    return lay(Clay(), *around(3, 0.135, _muffin))


def _cookie(i, chips=8, dipped=False, r=0.118):
    """A honey biscuit with bits of chocolate, one side dipped in more of it."""
    disc = lambda r, h, colours, gloss: Clay().lathe([(r * 0.93, 0), (r, h * 0.3), (r * 0.95, h * 0.76), (r * 0.6, h * 0.97), (0, h)], colours, 26, gloss=gloss, wobble=lambda a, q, y: (q * (1 + 0.02 * math.sin(5 * a + i)), y))
    c = disc(r, 0.033, ["#c98232", "#dc9a42", "#ecb258", "#f0ba62"], 0.3)
    for x, _, z, yaw in scatter(chips, r * 0.75, i):
        c.ball((x, 0.033, z), (0.017, 0.011, 0.014), "#3d1c0e", 1, yaw=yaw, gloss=0.6)
    return c.put(_half(disc(r * 1.04, 0.039, "#4a2312", 0.1), r, 0.036, "#4a2312"), yaw=60 + 90 * i) if dipped else c


def banh_quy_socola():
    return lay(Clay(), *[(_cookie(i, 8 * (i == 4)), -0.1 + 0.006 * (-1) ** i, 0.09, 0, 0.032 * i) for i in range(5)], (_cookie(5, 0), 0.14, 0.1), (_cookie(6, 7, True), 0.135, 0.09, 0, 0.032),
               _lean(_cookie(7, 7, True), -0.09, -0.12, 0.23, 10, 36), _lean(_cookie(8), 0.13, -0.12, 0.23, -14, 30))


def _puff(i, r=0.1):
    """A cream puff with chocolate on its lid."""
    c = Clay().ball((0, 0.4 * r, 0), (r, 0.41 * r, r), "#dc9a42", 2, 0.06, i, gloss=0.3).ball((0, 0.72 * r, 0), (0.97 * r, 0.25 * r, 0.97 * r), "#fff8e4", 2, 0.05, i + 3).ball((0, r, 0), (0.92 * r, 0.52 * r, 0.92 * r), "#e8ad55", 2, 0.05, i, gloss=0.3)
    return c.put(_drape(_over(0.98 * r, 0.59 * r), 0.74 * r, "#5a2c16", i, 0.004), (0, r, 0))


def banh_su_kem():
    return lay(Clay(), *around(4, 0.142, _puff, TAU / 8), (_puff(8), 0, 0, 0, 0.125))


def banh_pho_mai_o_mai():
    """A ring of buns round a pool of cheese."""
    bread = lambda i: Clay().ball((0, 0.066, 0), (0.092, 0.068, 0.088), "#d98a35", 2, 0.02, i, gloss=0.6).ball((0, 0.04, 0), (0.094, 0.04, 0.09), "#f3cb80", 2, 0.02, i)
    c = lay(Clay(), *around(8, 0.222, bread), (cheese(0.13, "#ffb92c"), 0, 0.02, -25, 0.09))
    c.lathe([(0.2, 0.05), (0.18, 0.096), (0.14, 0.106), (0, 0.1)], "#ffd02e", 64, gloss=0.8, wobble=lambda a, q, y: (q * (1 - 0.22 * abs(math.cos(4 * a)) ** 0.7 * (q > 0.15)), y))
    fruit = ("#5a2436", -0.09, -0.04), ("#e0702b", -0.035, -0.095), ("#8a2f4a", 0.045, -0.095), ("#7a3a1e", 0.1, -0.03), ("#e0702b", 0.09, 0.055), ("#5a2436", -0.085, 0.05)
    return lay(c, *[(_mai(0.036, colour, i), x, z, 0, 0.098) for i, (colour, x, z) in enumerate(fruit)])


# ---- 4: from the blender, and fruit. The glass is always the same: a drink's layers, what runs down inside it, what lies on top and what looks out tell it from the others
_glass = lambda colour, top, *layers: glass(colour, foam=top, layers=layers, straw=None)
_wall = lambda y: 0.1379 * (0.64 + 0.36 * y / 0.34)  # how far the drink in it reaches at the height y


def _top(c, *parts, low=0.6):
    """Parts as for lay() on top of a drink, pressed flat in the blender."""
    return c.put(lay(Clay(), *parts), (0, cup_top(), 0), scale=(1, 1 if food.DISHES else low, 1))


def _out(c, m, at, **turn):
    """What sticks out of a glass or sits on its rim: only when it is served, the blender has no room for it."""
    return c.put(m, at, **turn) if food.DISHES else c


def _straw(c, one, two="#ffffff", x=0.05, z=0.05, lean=14):
    return _out(c, Clay().tube([(0, 0.02 * i, 0) for i in range(9)], 0.0115, [one, two] * 5, 7, 0.6), (x, 0.27, z), roll=-lean, pitch=6)


def _runs(colour, y, deep, n=7, seed=0, wide=0.4):
    """Foam, honey or chocolate inside the glass, from the top of the drink down to y; n tongues of it run up to `deep` further."""
    rnd = random.Random(seed)
    tongues = [((i + rnd.uniform(-0.2, 0.2)) * TAU / n, rnd.uniform(0.45, 1) * deep, rnd.uniform(0.7, 1) * wide * TAU / n) for i in range(n)]
    low = lambda a: y - max(d * math.sqrt(max(0.0, 1 - (((a - t + math.pi) % TAU - math.pi) / w) ** 2)) for t, d, w in tongues)
    at = lambda a, _, up: (_wall(cup_top() if up else low(a)) * 1.006, cup_top() if up else low(a))
    return Clay().lathe([(1, 0), (1, 1)], colour, 84, gloss=0.7, wobble=at)


def _seen(n, y0, y1, make, seed=0):
    """What is seen through the glass between two heights: n of what make(i) makes, bent round the drink, its top outwards and level with it."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        (p, m, colours, gloss), y = make(i).arrays(), y0 + (y1 - y0) * (i + 0.5) / n
        up, a = np.clip(y + p[..., 2], 0.014, 0.285), 3.44 + i * 2.39996 + rnd.uniform(-0.15, 0.15) - p[..., 0] / _wall(y)
        far, s, k = _wall(up) + 0.0015 - p[..., 1].max() + p[..., 1], np.sin(a), np.cos(a)
        c.add(np.stack([far * s, up, far * k], -1), np.stack([m[..., 1] * s - m[..., 0] * k, m[..., 2], m[..., 1] * k + m[..., 0] * s], -1), colours, gloss[0])
    return c


_foam = lambda colour, h: Clay().ball((0, 0, 0), (0.123, h, 0.123), colour, 3, 0.035, 1, gloss=0.35)
_snow = lambda h, seed: Clay().ball((0, 0, 0), (0.12, h, 0.12), "#eef9ff", 3, 0.03, seed, gloss=0.6, spots=("#c4e6f7", 0.25))  # shaved ice


def _peach(r=0.06, h=0.018):
    """A slice of peach, lying: a half moon with red skin."""
    return _half(Clay().slice((0, 0, 0), r, h, [(0.3, "#d9583a"), (0.4, "#ff9a4a"), (0.86, "#ffb95a"), (1, "#f0563f")], 18, rim="#f0563f", gloss=0.4), r * 0.98, h, "#ffb95a")


def cacao_trung():
    c, dust = _glass("#43200f", "#ffd766").put(_runs("#ffcb48", 0.185, 0.035, 9, 2)), Clay()
    for x, _, z, yaw in scatter(26, 0.075, 3):
        x, z = x - 0.02, z - 0.03
        dust.ball((x, 0.091 * math.sqrt(1 - (x * x + z * z) / 0.123 ** 2), z), (0.004 + 0.0002 * (yaw % 25), 0.003, 0.006), "#8a4a1c", 0, yaw=yaw)
    return _top(c, (_foam("#ffd766", 0.09), 0, 0), (dust, 0, 0), (chocolate(2, 0.036), 0.035, 0.01, 25, 0.082))


def soda_trung_sua():
    bubble = lambda q: Clay().ball((0, 0, 0), q, "#ffffff", 1, gloss=1.0)
    c = _glass("#fff0ae", "#ffffff", (0.2, "#ffc22e"), (0.32, "#ffd95e"), (0.46, "#ffe88c")).put(_seen(26, 0.03, 0.28, lambda i: bubble(0.008 + 0.004 * (i % 3)), 1))
    foam, yolk = Clay().ball((0, 0, 0), (0.123, 0.03, 0.123), "#ffffff", 2, 0.03, 1), Clay().ball((0, 0.02, 0), (0.054, 0.038, 0.054), "#ffa51a", 2, gloss=1.0)
    _top(c, (foam, 0, 0), (yolk, -0.02, -0.02), *[(bubble(0.008 + 0.005 * (i % 3)), x, z, 0, 0.022) for i, (x, _, z, _) in enumerate(scatter(12, 0.095, 4, inner=0.075))])
    return _straw(c, "#e8364f")


def kem_com():
    c = _glass("#fbfdee", "#c9e28c").put(_runs("#a4c94c", 0.16, 0.09, 6, 3, 0.5))
    scoop = Clay().ball((0, 0.045, 0), (0.082, 0.074, 0.082), "#b9da74", 3, 0.05, 2, gloss=0.3)
    for k in range(26):  # flakes of young rice
        y, a = 1 - 0.85 * (k + 0.5) / 26, k * 2.4
        q = 0.083 * math.sqrt(1 - y * y)
        scoop.ball((q * math.cos(a), 0.045 + 0.076 * y, q * math.sin(a)), (0.013, 0.004, 0.009), ("#7fa82e", "#dcefa6")[k % 2], 0, yaw=70 * k)
    _top(c, (scoop, -0.02, -0.015))
    for colour, yaw, up in (("#4b9434", 50, 72), ("#7cbc48", 95, 62), ("#3c8d2c", 0, 76)):
        _out(c, Clay().leaf((0, 0, 0), 0.17, 0.055, colour, "#a9d86a", curl=0.1), (0.055, 0.28, 0.045), yaw=yaw, pitch=-up)
    return c


def _soft_ice(colour, bits, r=0.088, h=0.15):
    """Soft ice cream, wound up to a point, with beans on it."""
    at = lambda k: np.array([r * (1 - k) ** 0.8 * math.cos(3 * TAU * k), h * k + 0.016, r * (1 - k) ** 0.8 * math.sin(3 * TAU * k)])
    t, thick = np.linspace(0, 1, 40), lambda k: 0.041 * (1 - k) ** 0.6 + 0.006
    c = Clay().tube([at(k) for k in t], [thick(k) for k in t], colour, 9, 0.35).ball((0, 0, 0), (r, h * 0.5, r), colour, 1)
    for i, k in enumerate((0.13, 0.18, 0.24, 0.29, 0.34, 0.5, 0.56, 0.62, 0.68, 0.88)):
        out, up = at(k) * (1, 0, 1), math.radians((50, 25, 65)[i % 3])
        c.ball(at(k) + thick(k) * (out / np.linalg.norm(out) * math.cos(up) + (0, math.sin(up), 0)), (0.014, 0.008, 0.010), bits, 1, yaw=50 * i, gloss=0.5)
    return c


def kem_dau_xanh():
    c = _glass("#e6d68a", "#f3e9b4").put(_runs("#f7efc6", 0.23, 0.03, 8, 4)).put(_seen(20, 0.03, 0.2, lambda i: Clay().ball((0, 0, 0), (0.011, 0.005, 0.008), "#a8922e", 1), 3))
    return _top(c, (_soft_ice("#f2e39a", "#a8922e"), 0, 0), low=0.4)


def kem_socola_chuoi():
    c = _glass("#ffe48e", "#5a2c16").put(_runs("#4a2312", 0.262, 0.17, 9, 5, 0.33))
    _top(c, *[(banana(0.044, 0.018), 0.06 * math.sin(a), 0.06 * math.cos(a), 0, 0.004) for a in (1.9, 3.3, 4.7)], (chocolate(2, 0.028), -0.005, 0.03, 20))
    k = np.linspace(-1.1, 1.1, 11)
    whole = Clay().tube(np.stack([0.112 * np.sin(k), 0.084 * (1 - np.cos(k)), 0 * k], 1), 0.024 * np.maximum(0.3, 1 - np.abs(k / 1.1) ** 5), ["#7a5a1c"] + ["#ffd22e"] * 8 + ["#7a5a1c"] * 2, 6, 0.4)
    return _out(c, whole, (0.11, 0.36, 0.02), roll=62, yaw=-10)


def cacao_mat_ong():
    c = _top(_glass("#7a3a18", "#96562c", (0.2, "#ffb01c"), (0.3, "#c4701c")), (ice(4, 0.055, 4), 0, 0, 0, -0.02), (drizzle(0.085, "#ffb52e", 3, 0.008), -0.01, -0.01, 20, 0.032))
    dipper = Clay().tube([(0, -0.3, 0), (0, 0, 0)], 0.008, "#c98a45", 6).ball((0, 0.075, 0), (0.02, 0.012, 0.02), "#f5b020", 1, gloss=1.0)
    for i, q in enumerate((0.024, 0.034, 0.038, 0.034, 0.024)):
        dipper.lathe([(q * 0.6, 0.017 * i - 0.004), (q, 0.017 * i), (q, 0.017 * i + 0.007), (q * 0.6, 0.017 * i + 0.012)], ("#f2a516", "#d9a05a")[i % 2], 12, gloss=0.8)
    return _out(c, dipper, (0.075, 0.385, 0.03), roll=-20, pitch=6)


def nuoc_o_mai():
    c = _glass("#74224c", "#9a3a68").put(_seen(10, 0.02, 0.09, lambda i: _mai(0.024, ("#3a0f24", "#4a1a2c")[i % 2], i, 1), 2))
    pick = Clay().tube([(-0.16, 0, 0), (0.13, 0, 0)], 0.0045, "#e3bd7c", 5).ball((0.135, 0, 0), 0.011, "#d8301c", 1)
    lay(pick, *[(_mai(0.032, ("#8a3a2a", "#5a2436")[i % 2], i + 1), 0.067 * i, 0, 30 * i, -0.024) for i in (-1, 0, 1)])
    _top(c, (ice(5, 0.065, 6), 0, 0, 0, -0.02), *[(_mai(0.036, "#5a2436", i), x, -0.07) for i, x in enumerate((-0.05, 0.04)) if not food.DISHES])
    return _out(c, pick, (0, 0.37, -0.03), yaw=-12, roll=-8)


def o_mai_mat_ong():
    c = _glass("#ffb01c", "#ffcf66").put(_seen(14, 0.02, 0.13, lambda i: _mai(0.026, ("#7a3a1e", "#c4471b", "#5a2436")[i % 3], i, 1), 5))
    cell = lambda i=0: Clay().lathe([(0.026, 0), (0.029, 0.02), (0.021, 0.02), (0.019, 0.008), (0, 0.008)], ["#b5690a", "#ffbe3a", "#b5690a", "#f08c0c"], 6, gloss=0.1)
    comb = lay(cell(), *[(cell(), 0.0508 * math.cos(k * TAU / 6), 0.0508 * math.sin(k * TAU / 6)) for k in range(6)])
    return _top(c, (ice(3, 0.05, 7), 0.01, 0.065, 0, -0.02), (Clay().put(comb, pitch=-32), -0.02, 0.005, 12, 0.05), (_mai(0.036, "#a8442a", 3), 0.035, -0.08), (_mai(0.034, "#5a2436", 5), -0.045, -0.085))


def o_mai_cam():
    c = _top(_glass("#ff8a14", "#ffb45a", (0.2, "#5a1a38"), (0.3, "#8a2f34"), (0.4, "#c85a24")), (ice(3, 0.05, 8), 0.02, 0.03, 0, -0.02), (_mai(0.036, "#5a2436"), -0.05, -0.04), (_mai(0.034, "#7a3a1e", 1), 0.02, -0.065))
    return _straw(_out(c, orange(0.085, 0.018), (0.125, 0.335, -0.03), pitch=-62, yaw=-18), "#3aa655", "#3aa655")


def nuoc_dao():
    c = _glass("#ffb494", "#ffd9c4").put(_seen(8, 0.05, 0.22, lambda i: Clay().put(_peach(0.045, 0.004), yaw=70 * i), 6))
    _top(c, (ice(3, 0.045, 9), 0.03, 0.045, 0, -0.02), *[(Clay().put(_peach(0.066), pitch=-24), -0.055 + 0.026 * i, 0.02 - 0.034 * i, -24 + 14 * i, 0.012 + 0.008 * i) for i in range(3)])
    half = Clay().ball((0, 0, 0), (0.074, 0.055, 0.074), "#f0563f", 3, 0.02, 1, spots=("#ff8a5a", 0.3)).ball((0, 0.012, 0), (0.065, 0.048, 0.065), "#ffc060", 2).ball((0, 0.054, 0), (0.022, 0.012, 0.029), "#a8442a", 1, 0.1)
    for yaw in (-20, 40):
        half.leaf((0, 0, 0.06), 0.09, 0.045, "#4fae3a", yaw=yaw, curl=0.1)
    return _straw(_out(c, half, (0.115, 0.335, -0.03), pitch=-55, yaw=-20), "#ffffff", "#ff9a8a", -0.01, 0.07, -6)


def nuoc_cam_dau():
    c, half = _glass("#ee2f3c", "#ff6a5a", (0.3, "#ffb01c"), (0.4, "#ff8c1c"), (0.5, "#fa5f28")), Clay().put(_half(orange(0.076, 0.018), 0.075, 0.018, "#ffb84a"), pitch=-60)
    _top(c, (ice(3, 0.045, 10), 0, 0.03, 0, -0.02), (strawberry(0.046), -0.05, -0.04, 150), (half, 0.032, -0.05, -14, 0.013))
    return _straw(_out(c, strawberry(0.052), (0.125, 0.37, 0), pitch=80, yaw=-20, roll=12), "#ffd23c", x=0, z=0.07, lean=-6)


def sinh_to_dao_dau():
    y, a = np.linspace(0.03, 0.27, 60), np.linspace(0, 3 * TAU, 60)
    c = _glass("#ff7fa4", "#ffd3de").tube(np.stack([_wall(y) * 0.93 * np.cos(a), y, _wall(y) * 0.93 * np.sin(a)], 1), 0.0095, "#ffd0a0", 6)
    slices_ = [(Clay().put(_peach(0.055), pitch=-35), x, x - 0.035, yaw, 0.05) for x, yaw in ((0.03, 14), (0.05, -20))]
    return _straw(_top(c, (_foam("#ffd3de", 0.06), 0, 0), (strawberry(0.046), -0.04, -0.03, 150, 0.047), *slices_), "#ff5f8a", x=0, z=0.07, lean=8)


def chuoi_mat_ong_da():
    c = _glass("#fff3c8", "#ffffff").put(_runs("#f2a516", 0.275, 0.15, 7, 7, 0.36))
    coins = [(Clay().put(banana(0.04, 0.018), pitch=-44), x, z, yaw, 0.055) for x, z, yaw in ((-0.05, -0.062, 25), (0.026, -0.07, -12))]
    return _straw(_top(c, (_snow(0.095, 5), 0, 0), (_drape(_over(0.128, 0.105), 0.08, "#f7a81a", 1, 0.004), 0, 0), *coins), "#3aa655", "#3aa655", 0.03, 0.06)


def che_dau_da():
    bean = lambda i: Clay().ball((0, 0, 0), (0.019, 0.008, 0.013), ("#2a0e14", "#4a161a", "#64221e")[i % 3], 1, gloss=0.8)
    c = _glass("#7a3424", "#eef9ff", (0.17, "#ffb01c"), (0.25, "#b8641c")).put(_runs("#eef9ff", 0.215, 0.03, 10, 9)).put(_seen(38, 0.02, 0.15, bean, 8))
    spoon = Clay().tube([(0, 0, 0), (0, 0.15, 0)], 0.009, "#cfd8de", 6, 1.0).ball((0, 0.16, 0), (0.02, 0.035, 0.007), "#dfe7ec", 2, gloss=1.0)
    return _out(_top(c, (_snow(0.08, 3), 0, 0), (_drape(_over(0.121, 0.081), 0.068, "#f7a81a", 3, 0.004), 0, 0), (beans(10, 0.042, 4, "#4a1a1c", 0.017), 0, -0.015, 0, 0.074)), spoon, (0.06, 0.27, 0.05), roll=-20, pitch=8)


def hoa_qua_dam():
    c, s = soup("#ff9db0", (ice(5, 0.085, 5, 0.052), 0, 0.02, 0, 0.004), trim="#ffd23c", body="#2f9fa8"), 0.062
    berry = Clay().ball((0, s * 0.5, 0), (s * 0.82, s * 0.5, s), "#ea2f3a", 2, 0.02, 1, gloss=0.6, spots=("#ff7d6a", 0.1)).ball((0, s * 0.86, 0), (s * 0.66, s * 0.17, s * 0.82), "#ff7a7a", 1, gloss=0.5).ball((0, s * 0.98, 0), (s * 0.28, s * 0.07, s * 0.5), "#fff0ec", 1)
    lay(c, *around(12, 0.2, lambda i: Clay().put(berry if i % 2 else banana(0.066, 0.028), pitch=16), TAU / 24, SOUP_Y + 0.012))
    return lay(c, (strawberry(0.066), 0.045, -0.045, 150, SOUP_Y + 0.045), (banana(0.062, 0.026), -0.055, -0.065, 0, SOUP_Y + 0.04), (banana(0.062, 0.026), 0.06, 0.07, 0, SOUP_Y + 0.05))


def dia_o_mai():
    """A round lacquer tray: oranges and dried fruit in turn, more fruit in the middle."""
    red, gold = "#b5231c", "#f0b83c"
    c = Clay().lathe([(0.27, 0), (0.3, 0.006), (0.325, 0.05), (0.31, 0.057), (0.292, 0.022), (0, 0.022)], [red, red, gold, red, "#3a100c"], 42, gloss=0.8)
    c.lathe([(0.115, 0.02), (0.112, 0.056), (0.102, 0.056), (0.1, 0.02)], [red, gold, red], 30, gloss=0.8)
    half, wall = Clay().put(_half(orange(0.072, 0.02), 0.07, 0.02, "#ffb84a"), pitch=-20), Clay().ball((0, 0.036, 0), (0.007, 0.02, 0.095), gold, 1, box=0.4, gloss=0.6)
    for i, colour in enumerate(("#5a2436", "#e0702b", "#8a4a1e")):
        heap = lay(Clay(), *[(_mai(0.036, colour, 8 * i + k), 0.05 * (-1) ** k, 0.205 + 0.042 * (-1) ** (k // 2), 70 * k, 0.022) for k in range(4)])
        lay(c, (heap, 0, 0, 120 * i), (lay(Clay(), *[(half, 0, 0.16 + 0.045 * k, 0, 0.03 + 0.004 * k) for k in range(3)]), 0, 0, 120 * i + 60))
    lay(c, *around(6, 0.205, lambda i: wall, TAU / 12))
    return lay(c, *around(4, 0.052, lambda i: _mai(0.038, ("#a83a5a", "#f0a030", "#5a2436", "#d9501b")[i], 30 + i), 0.5, 0.022), (_mai(0.036, "#e0702b", 40), 0, 0, 0, 0.06))


# ---- 5: from the pan
def _rice(profile, colour, grains=300, bits=(), seed=0, squash=1.0):
    """Fried rice pressed into a shape: profile as for lathe(), from the foot up. bits: [(colour, count)], what is diced between the grains."""
    c, rnd = Clay().lathe(profile, mix(colour, "#8a4a14", 0.3), 28, gloss=0.1, squash=squash), random.Random(seed)
    sides = list(zip(profile, profile[1:]))
    area = [math.dist(p, q) * (p[0] + q[0]) for p, q in sides]

    def spot():
        (r0, y0), (r1, y1) = rnd.choices(sides, area)[0]
        t, a = rnd.random(), rnd.uniform(0, TAU)
        r = r0 + (r1 - r0) * t
        return (r * math.cos(a), max(0.023, y0 + (y1 - y0) * t), r * math.sin(a) * squash), ((y1 - y0) * math.cos(a), r0 - r1, (y1 - y0) * math.sin(a))
    c.put(_specks([spot() for _ in range(grains)], (0.023, 0.0105, 0.012), [mix(colour, "#a8702c", 0.045 * k) for k in range(5)] + [mix(colour, "#ffffff", 0.25)], seed))
    for col, n in bits:
        for _ in range(n):
            c.ball(spot()[0], (0.015, 0.0125, 0.015), col, 0, yaw=rnd.uniform(0, 360), gloss=0.25)
    return c


_peanuts = lambda n, r, seed: _specks([((x, 0, z), (0, 1, 0)) for x, _, z, _ in scatter(n, r, seed)], (0.02, 0.0145, 0.014), ["#e2b272", "#edc489", "#d59d58"], seed, 0.4, 6)


def _boat(length=0.62, width=0.42, h=0.11):
    """A boat folded from banana leaf, its ends pinned with toothpicks."""
    if not food.DISHES:
        return Clay()
    u, v = np.linspace(-1, 1, 19), (-1, -0.86, -0.6, 0, 0.6, 0.86, 1)
    pts = [[(s * length / 2, 0.004 + h * (t ** 4 + 0.5 * s ** 6), t * width / 2 * max(0.02, 1 - abs(s) ** 2.6) ** 0.7) for t in v] for s in u]
    green = np.array([[rgb("#8fd05f" if j in (0, 5) else ("#46a044", "#3b8f3f")[i % 2]) for j in range(6)] for i in range(18)])
    c = _sheet(pts, green, 0.2, green * 0.8)
    for s in (-1, 1):
        c.tube([(s * length * 0.45, h, -0.055), (s * length * 0.45, h, 0.055)], 0.005, "#f0d9a0", 5)
    return c


def _pan(r=0.22):
    """The little pan that stays on the coals while the guests eat from it."""
    if not food.DISHES:
        return Clay()
    c = Clay().lathe([(r * 0.82, 0), (r, 0.05), (r * 1.01, 0.06), (r * 0.95, 0.056), (r * 0.82, 0.016), (0, 0.014)], ["#7d838b", "#d5dade", "#eef1f3", "#a4aab2", "#8b9199"], 30, gloss=0.9)
    for s in (-1, 1):
        c.tube([(s * r * 0.97, 0.05, -0.05), (s * r * 1.2, 0.056, -0.036), (s * r * 1.2, 0.056, 0.036), (s * r * 0.97, 0.05, 0.05)], 0.010, "#5a5f67", 6, 0.6)
    return c


def _cow():
    """The iron plate shaped like a cow, on its board, that bò né comes to the table on."""
    if not food.DISHES:
        return Clay()
    c = Clay().put(Clay().lathe([(0.262, 0), (0.27, 0.006), (0.265, 0.02), (0, 0.02)], ["#8a5a2a", "#a8713a", "#c08a4a"], 30, squash=0.8), (0.055, 0, 0))
    c.put(Clay().lathe([(0.2, 0.02), (0.235, 0.05), (0.226, 0.058), (0.198, 0.036), (0, 0.034)], ["#2b2b30", "#5a5a64", "#44444c", "#34343a"], 30, gloss=0.7, squash=0.84), (0.055, 0, 0))
    c.ball((-0.215, 0.04, 0), (0.075, 0.026, 0.056), "#3a3a42", 2, box=0.8, gloss=0.7).ball((-0.285, 0.04, 0), (0.032, 0.026, 0.044), "#6a6a74", 2, box=0.8, gloss=0.7)
    for s in (-1, 1):
        c.tube([(-0.2, 0.05, s * 0.045), (-0.205, 0.056, s * 0.085), (-0.24, 0.066, s * 0.11), (-0.275, 0.07, s * 0.108)], [0.016, 0.014, 0.010, 0.003], "#f0e3c4", 7, 0.5)
        c.ball((-0.15, 0.045, s * 0.09), (0.018, 0.010, 0.034), "#3a3a42", 1, yaw=s * 25).ball((-0.235, 0.064, s * 0.03), 0.009, "#f6f3ec", 1).ball((-0.303, 0.058, s * 0.017), (0.006, 0.006, 0.008), "#2b2b30", 0)
    return c


def com_rang_trung():
    dome = lambda q: 0.175 * math.sqrt(max(0.0, 1 - (q / 0.205) ** 2.2))
    c = _rice([(q, dome(q)) for q in (0.205, 0.198, 0.18, 0.145, 0.1, 0.05, 0)], "#ffd24a", 300, [("#6fb23a", 16)], 1)

    def over(a, q, y):
        q *= 1 + 0.17 * math.sin(4 * a + 0.4) + 0.08 * math.sin(7 * a)
        return q, dome(q) + y
    c.lathe([(0.155, 0.0), (0.15, 0.012), (0.105, 0.017), (0.05, 0.018), (0, 0.018)], ["#e9b765", "#fbf2dd", "#ffffff", "#ffffff"], 32, gloss=0.6, wobble=over)
    c.ball((0, 0.19, -0.012), (0.06, 0.036, 0.06), "#ffa61c", 2, gloss=1.0)
    return lay(c, (leek_slices(11, 0.26, 1, 0.038, 0.24), 0, 0))


def com_rang_bo():
    c = _rice([(0.285, 0), (0.287, 0.018), (0.25, 0.052), (0.17, 0.072), (0, 0.08)], "#c98a48", 420, [("#6fb23a", 16), ("#7a4218", 12)], 2, 0.82)
    return lay(c, (meat_slices(4, "#5a2818", "#94503a", 0.1, 0.066), -0.04, 0.05, 12, 0.055), (meat_slices(2, "#5a2818", "#94503a", 0.094, 0.064, seed=4), 0.06, -0.06, -14, 0.058), (leek_slices(7, 0.17, 6, 0.036), 0, -0.02, 0, 0.068),
               (shredded(9, 0.12, "#8cc850", 3, 0.009, 0.12), 0, 0, 0, 0.1))


def com_rang_ga():
    c = _rice([(0.225, 0), (0.24, 0.018), (0.236, 0.055), (0.205, 0.084), (0.13, 0.095), (0, 0.098)], "#f7a552", 360, [("#ffe27a", 14), ("#6fb23a", 12)], 3)
    return lay(c, (_omelette(22, 0.09, 4), 0.09, -0.07, 0, 0.082), (_omelette(18, 0.08, 6), -0.08, 0.09, 0, 0.088), (drumstick("#a34a14"), -0.035, -0.01, 218, 0.092, 1.5), (scallion(8, 0.17, 5), 0, 0, 0, 0.094))


def com_rang_tom():
    dome = [(0.18 * math.cos(a), 0.165 * math.sin(a)) for a in np.linspace(0, math.pi / 2, 7)]
    c = _rice(dome, "#ffcf98", 340, [("#ffcf33", 16), ("#6fb23a", 14), ("#f0703f", 8)], 4)
    return lay(c, *around(6, 0.191, lambda i: Clay().put(prawn("#f0603a", 1.32), pitch=36), 0.0, 0.062), (_omelette(20, 0.08, 7), 0, 0, 0, 0.145), (scallion(6, 0.06, 8), 0, 0, 0, 0.18))


def com_rang_lap_xuong():
    c = _rice([(0.275, 0), (0.287, 0.025), (0.266, 0.07), (0.215, 0.09), (0.165, 0.076), (0.135, 0.035), (0.125, 0)], "#fff0c6", 420, [("#a32c20", 14), ("#6fb23a", 14)], 5)
    return lay(c, *around(12, 0.212, lambda i: Clay().put(lap_xuong(1, 0.06, seed=i), roll=-14), up=0.078), (fried_egg(0.128, 2), 0, 0, 0, 0.05))


def com_rang_thap_cam():
    c = _rice([(0.235, 0.006), (0.25, 0.045), (0.215, 0.092), (0.12, 0.122), (0, 0.13)], "#ffe6a0", 380, [("#ff8f2e", 14), ("#a32c20", 10), ("#6fb23a", 10)], 6, 0.56)
    c = lay(c, *[(prawn("#f0703f", 1.25), x, 0.05, yaw, 0.118 - abs(x) * 0.1) for x, yaw in ((-0.15, 70), (0.015, 100), (0.165, 40))],
            *[(Clay().put(lap_xuong(2, 0.05, 0.05, i), roll=-8), x, -0.055, 0, 0.098) for i, x in enumerate((-0.16, 0.06))], *[(Clay().put(_carrot(0.054), pitch=-34), x, -0.066, 0, up) for x, up in ((-0.047, 0.128), (0.16, 0.108))])
    return lay(Clay(), (_boat(), 0, 0, -21), (c, 0, 0, -21))


def cha_com():
    h, r = 0.062, 0.118

    def cake(i):
        c = Clay().lathe([(r * 0.9, 0), (r, h * 0.25), (r, h * 0.7), (r * 0.88, h), (0, h * 1.05)], ["#a8661a", "#d08a2c", "#d9a540", "#93b83c"], 24, gloss=0.35, wobble=lambda a, q, y: (q * (1 + 0.02 * math.sin(5 * a + i)), y))
        return c.put(_specks([((x, h * 1.02, z), (0, 1, 0)) for x, _, z, _ in scatter(56, r * 0.95, i)], (0.017, 0.009, 0.008), ["#dcec94", "#6f9a30", "#c4dc6c", "#d9983a"], i))
    half = _half(cake(7), r * 0.97, h, "#c98a34", "#f0c4a4", "#e8b696", "#eec2a0", "#93b83c")
    half.put(_specks([((x, h * (0.25 + 0.17 * (i % 4)), 0), (0, 0, -1)) for i, (x, _, _, _) in enumerate(scatter(26, r * 0.85, 9))], (0.011, 0.007, 0.004), ["#7fa83a", "#a8cc50"]))
    return lay(_lotus(0.31), (cake(1), -0.115, 0.08, 0, 0.008), (cake(2), 0.125, 0.07, 0, 0.008), (cake(5), 0.0, 0.04, 0, 0.07), (half, 0.02, -0.15, 8, 0.01), (_served(chilli(0.09)), -0.17, -0.11, -40, 0.01))


def trung_duc_thit():
    """A thick omelette with meat and leek all through it, its front half cut into strips. In the pan it is still whole."""
    r, h, bits = 0.25, 0.09, ["#8a4630", "#74382a", "#a05a3c", "#5fa53a"]
    c = Clay().lathe([(r * 0.86, 0), (r * 0.98, h * 0.22), (r, h * 0.55), (r * 0.95, h * 0.85), (r * 0.8, h), (r * 0.45, h * 1.04), (0, h * 1.04)], ["#b0661a", "#d08a2c", "#dd9a30", "#e2a036", "#eeb23c", "#f4bc44"], 36, gloss=0.35,
                     wobble=lambda a, q, y: (q * (1 + 0.025 * math.sin(5 * a) + 0.015 * math.sin(11 * a)), y))
    for k, n, size, colours in ((1, 34, (0.036, 0.024, 0.003), ["#c9822a", "#b8681c", "#ffd257", "#d98f2c"]), (2, 32, (0.021, 0.016, 0.010), bits)):
        c.put(_specks([((x, h * (1.045 - 0.05 * (math.hypot(x, z) / r) ** 4), z), (0, 1, 0)) for x, _, z, _ in scatter(n, 0.88 * r, k)], size, colours, k, n=9 - 2 * k))
    if not food.DISHES:
        return lay(c, (leek_slices(6, 0.15, 3, 0.036), 0, 0, 0, h))
    in_it = lambda w, n, k: _specks([((w * ((i + 0.5) / n - 0.5), 0, h * (0.27 * (i * 2 % 3) - 0.27 + 0.04 * (i % 2))), (0, 1, 0)) for i in range(n)], (0.020, 0.013, 0.006), bits, k, n=5)
    strip = lambda i, w: lay(_slice(w, h, ("#d9932a", 0), ("#ffdc6a", 0.011)), (in_it(w * 0.86, round(w * 40), i), 0, 0, 0, 0.039))
    c = _half(c, r * 0.97, h, "#c98328", "#ffd84f", "#ffe384", "#ffe384", "#ffd84f", "#d9932a").put(in_it(r * 1.8, 26, 3), (0, h / 2, 0), pitch=-90)
    return lay(Clay(), (c, 0, 0.05), _lean(strip(1, 0.36), -0.02, -0.045, h, -4, 24), _lean(strip(2, 0.32), 0.02, -0.15, h, 5, 24), (leek_slices(4, 0.06, 3, 0.036), 0.0, 0.16, 0, h * 1.02))


def trung_ran_hanh():
    def egg(h, k, r=0.1):
        """A piece of the rolled omelette, standing on its end: the leek is rolled in."""
        c, rnd = Clay().lathe([(r * 0.94, 0), (r, 0.01), (r, h - 0.01), (r * 0.94, h), (0, h)], ["#d9932a", "#f7bf38", "#d9932a", "#ffe384"], 22, gloss=0.4, wobble=lambda a, q, y: (q * (1 + 0.03 * math.sin(3 * a + k)), y)), random.Random(k)
        turn = lambda v: ((0.012 + 0.076 * v) * math.cos(13 * v + k), h, (0.012 + 0.076 * v) * math.sin(13 * v + k))
        c.tube([turn(v) for v in np.linspace(0, 1, 27)], 0.0075, "#dd9a2c", 5)
        side = [(rnd.uniform(0, TAU), rnd.uniform(0.1, 0.9)) for _ in range(round(h * 130))]
        c.put(_specks([((r * math.cos(a), h * t, r * math.sin(a)), (math.cos(a), 0, math.sin(a))) for a, t in side], (0.026, 0.016, 0.003), ["#dd9a2c", "#cf8426", "#6fb23a"], k, n=6))
        return c.put(_specks([(np.array(turn(v + 0.05)) * (0.86, 1, 0.86), (0, 1, 0)) for v in np.linspace(0.16, 0.95, 15)], (0.0145, 0.011, 0.007), ["#5fa53a", "#8cc850", "#4b9434"], k, n=6))
    c = Clay().put(egg(0.17, 0), (-0.27, 0.1, 0), roll=-90)
    for i, (x, lean) in enumerate(((-0.055, 64), (0.055, 52), (0.17, 42))):
        c.put(egg(0.062, i + 1), (x, 0.1 * math.sin(math.radians(lean)), 0), roll=-lean)
    return lay(Clay(), (c, 0, 0.03, 27), (leek_slices(4, 0.07, 3, 0.04), -0.12, -0.15), (_served(herbs(3, 0.1, 4)), 0.15, 0.13, 20))


def bun_bo_nam_bo():
    c = soup("#eadbb8", trim="#2f8f8a", body="#1f6a70").lathe([(0.25, SOUP_Y), (0.2, 0.2), (0.1, 0.222), (0, 0.226)], "#e6d6b2", 24)
    return lay(c, (noodles(0.255, 0.05, "#fffaf0", 9, 3), 0, 0), (noodles(0.17, 0.05, "#fffaf0", 5, 8), -0.05, -0.05, 0, 0.035), (lettuce(4, 0.2, 4, spread=170), -0.03, 0.05, -10, 0.045), (meat_slices(5, "#6b2f1f", "#a05a40", 0.105, 0.055), 0.07, 0.0, 24, 0.06),
               (_peanuts(9, 0.08, 5), -0.07, -0.13, 0, 0.055), (_peanuts(9, 0.07, 6), 0.07, 0.0, 0, 0.13), (herbs(3, 0.11, 7), -0.13, 0.0, -70, 0.075), (chilli(0.09), 0.14, -0.15, 30, 0.045), y=SOUP_Y)


def bun_cha_ha_noi():
    def cha(i, r=0.088, h=0.046):
        """A little patty of minced pork from the coals."""
        c = Clay().lathe([(r * 0.88, 0), (r, h * 0.4), (r * 0.93, h * 0.85), (r * 0.6, h * 1.05), (0, h * 1.1)], ["#5e2a16", "#8a4322", "#a85a30", "#b0643a"], 18, gloss=0.5, wobble=lambda a, q, y: (q * (1 + 0.05 * math.sin(3 * a + i)), y))
        for k in (-0.42, 0.0, 0.42):
            c.tube([(-r * 0.75 * math.sqrt(1 - k * k), h * 1.03, k * r), (0, h * 1.13, k * r), (r * 0.75 * math.sqrt(1 - k * k), h * 1.03, k * r)], 0.0085, "#3a170c", 4)
        return c
    sauce = soup("#d8813a", (cha(1), -0.13, 0.06, 20, -0.012), (cha(2), 0.05, 0.13, -30, -0.012), (cha(3), 0.12, -0.03, 50, -0.012), (cha(4), -0.02, 0.0, 70, 0.02),
                 *[(_carrot(0.06), x, z, 25 * i, 0.002) for i, (x, z) in enumerate(((-0.15, -0.11), (0.12, -0.16), (-0.01, -0.17)))], (chilli(0.09), -0.09, 0.19, 10, 0.004), trim="#2f6fb0")
    return lay(_tray(0.33), (noodles(0.14, 0.1, "#fffaf0", 10, 12), -0.15, 0.087, 0, 0.012), (sauce, 0.09, -0.06, 0, 0.012, 0.7), (herbs(4, 0.12, 14), 0.09, 0.15, 20, 0.012), (herbs(3, 0.1, 15), -0.17, -0.12, -90, 0.012))


def cha_ca_la_vong():
    c, rnd = Clay(), random.Random(3)
    for i, (x, z, yaw, up) in enumerate(((-0.11, 0.06, 20, 0), (0.02, 0.11, -15, 0), (0.12, 0.03, 70, 0), (0.08, -0.09, 10, 0), (-0.07, -0.08, -25, 0), (0.0, 0.01, 40, 0.035))):
        c.ball((x, 0.048 + up, z), (0.066, 0.034, 0.046), mix("#f7b51c", "#e89a1a", rnd.random() * 0.6), 2, 0.06, i, 0.55, yaw=yaw, gloss=0.45, spots=("#b8661a", 0.16))
    c = lay(c, *[(_dill(0.16, i), 0.03 * math.sin(a), 0.03 * math.cos(a), math.degrees(a), 0.085) for i, a in enumerate((0.3, 1.6, 2.7, 3.9, 5.2))], (leek_slices(6, 0.15, 5, 0.034), 0, 0, 0, 0.07))
    return lay(Clay(), (_pan(), 0.03, -0.075), (c, 0.03, -0.075), (leaf_mat(0.14), -0.12, 0.16), (noodles(0.11, 0.09, "#fffaf0", 8, 12), -0.12, 0.16, 0, 0.004), (_peanuts(9, 0.05, 3), 0.17, 0.18), (_dill(0.12, 9), 0.05, 0.18, 40))


def pho_tron_ga():
    flat = Clay().put(noodles(0.215, 0.22, "#fbeccb", 11, 7, 0.0165), scale=(1, 0.42, 1))
    return lay(Clay(), (lettuce(9, 0.3, 5, spread=360), 0, 0, 0, 0, (1, 0.45, 1)), (flat, 0, 0, 0, 0.034), (chicken_bits(5, 0.085, "#d98a2c", 3), -0.1, 0.02, 0, 0.075), (drumstick("#c06a1c"), 0.075, 0.0, 140, 0.075, 1.3), (_peanuts(14, 0.17, 6), 0, -0.02, 0, 0.09),
               (chilli(0.1), -0.05, -0.17, 10, 0.075), (herbs(3, 0.11, 8), -0.05, 0.13, -20, 0.09))


def mi_xao_tom():
    c, rnd = Clay().lathe([(0.2, 0.03), (0.1, 0.034), (0, 0.036)], "#a8601c", 24, gloss=0.9), random.Random(5)
    for i in range(17):                                                          # fried crisp into a nest
        r, y, k, w = 0.172 + 0.098 * (i % 6) / 5, 0.025 + 0.088 * (i // 6 + rnd.uniform(0, 0.4)) / 2.6, rnd.uniform(0, TAU), rnd.randint(4, 7)
        a = np.linspace(k, k + rnd.uniform(4.2, 6.2), 22)
        c.tube([((r + 0.014 * math.sin(w * t)) * math.cos(t), y + 0.014 * math.sin((w + 2) * t + k), (r + 0.014 * math.sin(w * t)) * math.sin(t)) for t in a], 0.0105, mix("#f2b440", "#c47a22", rnd.random() * 0.8), 5, 0.4)
    return lay(c, (prawns(4, 0.085, colour="#f0603a", size=1.25), 0, 0, 20, 0.045), (prawn("#f0603a", 1.25), 0, 0.0, 200, 0.085), (leek_slices(6, 0.15, 4, 0.036), 0, 0, 0, 0.06), (shredded(8, 0.12, "#8cc850", 6, 0.009, 0.11), 0, 0, 0, 0.09))


def nom_bo_kho():
    top = lambda q: 0.135 * max(0.0, 1 - (q / 0.25) ** 2)
    c = Clay().lathe([(q, top(q)) for q in (0.25, 0.2, 0.14, 0.07, 0)], "#c98a34", 22)
    c.put(_shreds(top, 0.234, 210, ["#ff8a26", "#ff9a3c", "#e2f3b0", "#cfe89a", "#dcf0a4"], 2, 0.17, 0.0105))
    dry = lambda i: Clay().ball((0, 0, 0), (0.105, 0.010, 0.048), ("#7a2216", "#681a10", "#8a2c1c")[i % 3], 2, 0.16, i, 0.6, gloss=0.8, spots=("#4f130b", 0.2))  # beef, dried and glazed
    return lay(Clay(), (lettuce(5, 0.284, 3, spread=230), 0, 0.03, 0, 0, (1, 0.5, 1)), (c, 0, -0.02), *[(Clay().put(dry(i), pitch=-16, roll=9 * (-1) ** i), 0.085 * math.sin(a), 0.01 + 0.06 * math.cos(a), math.degrees(a) + 90, 0.158 + 0.006 * i) for i, a in enumerate((0.3, 2.4, 4.3, 1.4, 5.4))],
               (_peanuts(16, 0.2, 4), 0, -0.05, 0, 0.09), (herbs(3, 0.11, 5), -0.02, 0.05, 0, 0.18), (chilli(0.1), 0.16, -0.17, 30, 0.055))


def bo_ne():
    steak = Clay().ball((0, 0.03, 0), (0.105, 0.032, 0.075), "#6b2f1f", 3, 0.04, 2, 0.6, gloss=0.6)
    for k in (-0.6, -0.2, 0.2, 0.6):
        steak.put(Clay().tube([(0, 0.058, -0.066), (0, 0.064, 0), (0, 0.058, 0.066)], 0.006, "#35140c", 4), (0.105 * k, 0, 0), yaw=18)
    return lay(Clay(), (_cow(), 0, 0), (melted(0.1, "#8a3a14", 2), 0.0, -0.07, 0, 0.034), (steak, 0.0, -0.075, -12, 0.036), (fried_egg(0.11, 3), 0.1, 0.05, 0, 0.038), (lettuce(4, 0.13, 7, spread=150), -0.05, 0.05, -20, 0.036), (scallion(6, 0.07, 8), 0.0, -0.075, 0, 0.1))


# ---- 6: from the fryer
def _crust(length, radius, colour, seed=0, dark="#a8571a", crumbs=60, bend=0.0, rough=0.04, flat=1.0, n=9, k=14, gloss=0.35, crumb=0.014):
    """Something in a crust along x, lying on y = 0. radius(t): half its width at t from -1 to 1; flat: height to width; bend: how far its ends come to the chef."""
    rnd, t, a = random.Random(seed), np.sin(np.linspace(-math.pi / 2, math.pi / 2, k + 1)), np.linspace(0, TAU, n, endpoint=False)[:, None]
    wide = np.array([max(0.0, radius(v)) for v in t])
    up, r = wide.max() * flat, wide * np.array([[1 + rnd.uniform(-rough, rough) for _ in t] for _ in a])
    pts = np.stack([np.tile(t * length / 2, (n, 1)), up + r * np.cos(a) * flat, -r * np.sin(a) - bend * t ** 2], 2)
    c = Clay().grid(pts, [[mix(colour, dark, rnd.uniform(0, 0.22)) for _ in range(k)] for _ in a], gloss, wrap_u=True)
    on = [(rnd.uniform(-0.96, 0.96), rnd.uniform(-1.9, 1.9)) for _ in range(crumbs)]
    return c.put(_specks([((v * length / 2, up + radius(v) * math.cos(b) * flat, -radius(v) * math.sin(b) - bend * v * v), (0, math.cos(b), -math.sin(b))) for v, b in on], (crumb, crumb * 0.75, crumb * 0.6),
                           [mix(colour, "#fff0c0", 0.4), mix(colour, dark, 0.45), mix(colour, dark, 0.8)], seed, n=5))


def _rod(r, p=8, open_=False):
    """radius() of a stick with round ends; open_: the right end is cut."""
    return lambda t: r * max(0.0, 1 - (min(0, t) if open_ else t) ** p) ** 0.5


def _cut_end(r, wrap, filling, bits, seed=0, n=13):
    """What shows where a roll is cut, facing right."""
    c = Clay().lathe([(r, 0), (r * 0.84, 0.003), (0, 0.005)], [wrap, filling], 14)
    return Clay().put(c.put(_specks([((x, 0.005, z), (0, 1, 0)) for x, _, z, _ in scatter(n, r * 0.72, seed)], (r * 0.27, r * 0.19, r * 0.12), bits, seed, n=5)), roll=-90)


def _tub(r0, r1, h, colour, n=24, m=1, rim="#fffaf0"):
    """An empty cup or basket, colour(i, j) round it and up. Nothing while the food still is in the fryer."""
    if not food.DISHES:
        return Clay()
    a, t = np.linspace(0, TAU, n + 1)[:, None], np.linspace(0, 1, m + 1)
    r = r0 + (r1 - r0) * t
    pts = np.stack([np.cos(a) * r, np.tile(h * t, (n + 1, 1)), np.sin(a) * r], 2)
    nor = np.stack([np.cos(a) * h, np.full((n + 1, 1), r0 - r1), np.sin(a) * h], 2) / math.hypot(h, r1 - r0) * np.ones((1, m + 1, 1))
    col = np.array([[rgb(colour(i, j)) for j in range(m)] for i in range(n)])
    c = Clay().grid(pts, col, 0.2, normals=nor).grid(pts * (0.98, 1, 0.98), col * 0.8, 0.1, normals=-nor).lathe([(r0, 0.004), (0, 0.004)], col[0, 0], n)
    return c.tube(pts[:, -1], 0.007, rim, 5)


def _newspaper(w=0.52, d=0.42):
    """Yesterday's, under street food."""
    if not food.DISHES:
        return Clay()
    flat = lambda x0, z0, x1, z1, y, colour: ([((x0, y, z0), (x1, y, z0), (x1, y, z1)), ((x0, y, z0), (x1, y, z1), (x0, y, z1))], np.tile((0.0, 1.0, 0.0), (2, 3, 1)), colour, 0.05)
    c = Clay().add(*flat(-w / 2, -d / 2, w / 2, d / 2, 0.003, "#ece7da")).add(*flat(-w * 0.46, d * 0.33, w * 0.46, d * 0.43, 0.004, "#3d4046"))
    for i in range(11):
        for x in (-0.46, -0.13, 0.2):
            c.add(*flat(w * x, d * (0.27 - 0.07 * i), w * (x + 0.26), d * (0.295 - 0.07 * i), 0.004, "#a3a5a8"))
    return c


def pho_mai_que():
    stick = lambda i: _crust(0.5, _rod(0.034, 10), "#e39a30", i, crumbs=90, rough=0.06)
    pull = Clay()                                                                # one is broken in two, the cheese holds on
    for s in (-1, 1):
        pull.put(_crust(0.19, _rod(0.037, 10, True), "#e39a30", 9 + s, crumbs=50, rough=0.06), (s * 0.187, 0, 0), yaw=0 if s < 0 else 180).ball((s * 0.09, 0.037, 0), (0.022, 0.033, 0.033), "#ffd84a", 2, gloss=0.5)
    for y, z, r in ((0.056, 0.0, 0.019), (0.034, 0.02, 0.014), (0.026, -0.018, 0.016)):
        pull.tube([(0.095 * t, y - 0.03 * (1 - t * t), z) for t in np.linspace(-1, 1, 9)], [r * (0.45 + 0.75 * t * t) for t in np.linspace(-1, 1, 9)], "#ffd84a", 6, 0.6)
    return lay(Clay(), (stick(0), 0.035, 0.1, 25), (stick(1), -0.05, -0.08, 25), (stick(2), -0.1, 0.045, -65, 0.06), (stick(3), 0.09, -0.03, -65, 0.06), (pull, 0.0, 0.01, 12, 0.122))


def nem_ha_noi():
    nem = lambda i, ln=0.34, r=0.058: _crust(ln, _rod(r, 8, True), "#cf8528", i, "#8a4a14", 30, rough=0.03, crumb=0.02).put(_cut_end(r * 0.98, "#e0a040", "#b87a52", ["#ff8a26", "#ff8a26", "#6b3a26", "#8a4a30", "#ffd257"], i), (ln / 2, r, 0))
    pile = lay(Clay(), *[(nem(3 * k + i), 0.012 * (-1) ** i, (i - (2 - k) / 2) * 0.118, 0, 0.1 * k) for k in range(3) for i in range(3 - k)])
    return lay(_tray(0.33), (pile, 0.015, 0.04, 126, 0.01), (dip("#d8661e", 0.085), 0.19, -0.14, 0, 0.012), (_served(_carrot(0.036)), 0.19, -0.14, 0, 0.04), (_served(herbs(4, 0.12, 5)), -0.17, 0.06, -70, 0.012))


def _parcel(w, h, seed=0, cut=False):
    """A square parcel fried brown, folded like an envelope. cut: only its far half, the filling shows."""
    rnd, u = random.Random(seed), np.array([-1, -0.94, -0.78, -0.4, 0, 0.4, 0.78, 0.94, 1])
    top = lambda x, z: h * max(0.0, (1 - x ** 6) * (1 - z ** 6)) ** 0.5
    v = u[4:] if cut else u
    c = Clay().grid([[(w * x, top(x, z), w * z) for z in v] for x in u], [[mix("#dc9230", "#a8571a", rnd.uniform(0, 0.25)) for _ in v[1:]] for _ in u[1:]], 0.4)
    c.put(_specks([((w * x, top(x, z), w * z), (0, 1, 0)) for x, z in ((rnd.uniform(-0.8, 0.8), rnd.uniform(0.1 if cut else -0.8, 0.8)) for _ in range(12 if cut else 24))], (0.019, 0.015, 0.007), ["#f2bd5c", "#b8661a", "#eeb04a"], seed, n=5))
    for x, z in ((-1, 1), (1, 1)) if cut else ((-1, -1), (-1, 1), (1, -1), (1, 1)):
        c.tube([(w * x * t, top(x * t, z * t) + 0.001, w * z * t) for t in (0.86, 0.45, 0.02)], 0.0055, "#a8611a", 4, cap=False)
    if cut:
        for a, b in zip(u, u[1:]):
            p, q, r, s = (w * a, 0, 0), (w * b, 0, 0), (w * b, top(b, 0), 0), (w * a, top(a, 0), 0)
            c.add([(p, q, r), (p, r, s)], np.tile((0.0, 0.0, -1.0), (2, 3, 1)), "#e8a850")
        c.put(_specks([((w * x, h * y, 0), (0, 0, -1)) for x in np.linspace(-0.8, 0.8, 9) for y in (0.24, 0.5, 0.76)], (0.0125, 0.0095, 0.006), ["#f58a6a", "#ffb09a", "#8a4630", "#ffd257", "#a05a3c"], seed, n=5))
    return c


def nem_vuong():
    whole, half = lambda i: _parcel(0.095, 0.078, i), lambda i: _parcel(0.1, 0.085, i, True)
    return lay(Clay(), (whole(1), -0.13, 0.13, 6), (whole(2), 0.085, 0.14, -8), (whole(3), -0.03, 0.1, 30, 0.075), (half(4), -0.14, -0.09, 8), (half(5), 0.075, -0.1, -8), (prawn("#f0603a", 1.25), 0.215, 0.0, 120, 0.004), (prawn("#f0603a", 1.2), -0.04, -0.2, 20, 0.004),
               (dip("#d8661e", 0.075), 0.175, -0.19), (_served(herbs(3, 0.1, 6)), -0.17, -0.15, -120))


def nem_chua_ran():
    def finger(i, ln=0.18, r=0.038):
        return _crust(ln, _rod(r, 8, True), "#d9702a", i, "#a03c14", 50, rough=0.05).put(_cut_end(r * 0.98, "#e39a48", "#f4a29c", ["#fbd3c8", "#e97f78", "#fbd3c8"], i, 8), (ln / 2, r, 0))
    c = lay(Clay(), *[(finger(i), x, z, yaw, up) for i, (x, z, yaw, up) in enumerate(((0.14, 0.09, 150, 0), (0.0, 0.12, 115, 0), (-0.12, 0.08, 160, 0), (0.13, -0.05, 125, 0), (0.0, -0.02, 152, 0), (-0.12, -0.05, 112, 0), (0.07, 0.05, 110, 0.068), (-0.06, 0.05, 145, 0.068), (0.0, -0.05, 172, 0.07), (0.0, 0.03, 130, 0.135)))])
    return lay(_newspaper(), (c, 0.0, 0.03, 0, 0.004), (dip("#d8301c", 0.08, "#ffb08a"), 0.19, -0.13, 0, 0.004))


def banh_tom_ho_tay():
    rnd = random.Random(71)
    c = Clay().lathe([(0.225, 0), (0.24, 0.016), (0.215, 0.036), (0.12, 0.046), (0, 0.046)], ["#a8611a", "#c9822a", "#e0982f", "#eeb046"], 44, gloss=0.4,
                     wobble=lambda a, q, y: (q * (1 + 0.05 * math.sin(5 * a) + 0.05 * math.sin(11 * a + 1) + 0.03 * math.sin(17 * a)), y))
    for i in range(28):                                                          # the batter blew bubbles and ran out into a crisp edge
        a, q, k = rnd.uniform(0, TAU), 0.245 * rnd.random() ** 0.42, rnd.uniform(0.7, 1.3)
        c.ball((q * math.cos(a), 0.012 + 0.03 * (1 - (q / 0.25) ** 4), q * math.sin(a)), (0.034 * k, 0.017 * k, 0.027 * k), mix("#f0b24a", "#b8701f", rnd.random() ** 1.5), 1, 0.12, i, yaw=rnd.uniform(0, 180), gloss=0.45)
    c.put(_specks([((x, 0.05, z), (0, 1, 0)) for x, _, z, _ in scatter(50, 0.21, 5)], (0.015, 0.012, 0.012), ["#ffd27a", "#b8701f", "#f2bd5c"], 5, n=5))
    return lay(Clay(), (c, -0.01, 0.045), *[(_whole_prawn(0.3, 2.1, "#ee6236", 1.3), x, z, yaw - 90, 0.05) for x, z, yaw in ((-0.015, 0.13, -6), (0.035, 0.02, 4), (-0.035, -0.085, -4))], (dip("#d8661e", 0.08), 0.185, -0.175), (_served(herbs(3, 0.105, 7)), -0.155, -0.145, -130))


def banh_ran_ngot():
    r = 0.09
    sesame = lambda i, ys, size: _specks([(np.array(v) * r * 1.01, v) for v in ((math.cos(k * 2.4 + i) * math.sqrt(1 - y * y), y, math.sin(k * 2.4 + i) * math.sqrt(1 - y * y)) for k, y in enumerate(ys))], size, ["#fff3d2", "#ffe9b8"], i)
    ball = lambda i: Clay().ball((0, 0, 0), r, "#b8621a", 2, 0.02, i, gloss=1.0, spots=("#9c4c12", 0.15)).put(sesame(i, np.linspace(0.97, -0.5, 38), (0.0145, 0.009, 0.006)))
    half = Clay().lathe([(0, -r), (r * 0.5, -r * 0.87), (r * 0.87, -r * 0.5), (r, 0), (r * 0.9, 0.003), (r * 0.66, 0.003), (0, 0.012)], ["#b8621a", "#b8621a", "#b8621a", "#8f4612", "#fff0cc", "#f0bc2c"], 22, gloss=0.05).put(beans(5, r * 0.42, 3, "#ffe07a", 0.017), (0, 0.004, 0)).put(sesame(1, np.linspace(-0.05, -0.8, 26), (0.0145, 0.009, 0.006)))
    return lay(Clay(), *[(ball(i), x, z, 0, r) for i, (x, z) in enumerate(((-0.12, 0.02), (0.065, 0.045), (-0.045, 0.2), (0.14, 0.2)))], (ball(5), 0.01, 0.115, 0, r + 0.125), (_drape(_over(1.015 * r, 1.015 * r), 0.072, "#ef9a1c", 1), 0.01, 0.115, 0, r + 0.125),
               (Clay().put(half, pitch=-66, yaw=-14), 0.055, -0.15, 0, r + 0.007), (dip("#f0a01c", 0.075), -0.15, -0.18))


def banh_ran_man():
    def dumpling(i):
        """Snipped open with scissors: meat and carrot look out."""
        c = _crust(0.25, lambda t: 0.078 * max(0.0, 1 - abs(t) ** 2.2) ** 0.7, "#eaa93e", i, "#c47a22", 26, n=12, k=16, rough=0.025, crumb=0.02).ball((0, 0.146, 0), (0.086, 0.014, 0.04), "#5e2a16", 2)
        return c.put(_specks([((0.095 * x, 0.153, 0.04 * z), (0, 1, 0)) for x, _, z, _ in scatter(17, 0.75, i)], (0.0185, 0.0145, 0.014), ["#ff8a26", "#ff8a26", "#9a5236", "#7a3a22"], i, n=5))
    return lay(Clay(), *[(dumpling(i), 0.202 * math.sin(a), 0.202 * math.cos(a), math.degrees(a) - 90) for i, a in enumerate(np.linspace(0, TAU, 5, endpoint=False))], (dip("#d8481c", 0.085), 0, 0, 0, 0.03), (_served(_carrot(0.036)), 0, 0, 0, 0.06))


def _quay(length=0.5, seed=0):
    """A dough stick along x: two strands grown together, a little twisted, blown up in the oil."""
    c, t, rnd = Clay(), np.linspace(-1, 1, 31), random.Random(seed)
    for s in (seed, seed + math.pi):
        c.tube([(length / 2 * v, 0.058 + 0.025 * math.cos(4.2 * v + s), 0.028 * math.sin(4.2 * v + s)) for v in t], [0.033 * max(0.04, 1 - abs(v) ** 9) ** 0.5 * (1 + 0.05 * math.sin(17 * v + s)) for v in t],
               [mix("#e6a340", "#b8701f", 0.6 * abs(v) ** 6 + rnd.uniform(0, 0.16)) for v in t[1:]], 8, 0.45)
    return c


def quay():
    up = 0.066 if food.DISHES else 0.0  # they lie on the rim of their basket
    return lay(_tub(0.16, 0.215, 0.105, lambda i, j: ("#dcb06a", "#a8743a")[(i + j) % 2], 30, 4, "#8a5a2a"),
               *[(_quay(0.52, i), x, z, yaw, up + y) for i, (x, z, yaw, y) in enumerate(((0.0, 0.165, -4, 0), (0.0, 0.05, 3, 0), (0.0, -0.075, -5, 0), (0.02, 0.04, 48, 0.08)))])


def chuoi_chien_mat_ong():
    def one(i, bend=0.11):
        """A small banana in batter, its bare tip out."""
        c = _crust(0.38, lambda t: 0.05 * max(0.0, 1 - abs(t) ** 3.4) ** 0.5, "#e8a636", i, "#b8681c", 50, bend=bend, n=10, k=16)
        c.tube([(0.19 * v, 0.05, -bend * v * v) for v in (-0.8, -0.93, -1.04, -1.12)], [0.040, 0.034, 0.022, 0.014], "#ffe38a", 8, 0.4).tube([(0.19 * v, 0.05, -bend * v * v) for v in (-1.11, -1.24)], [0.013, 0.011], "#7a5a2c", 6)
        return c.tube([(0.19 * v, 0.099 - 0.05 * abs(v) ** 5, -bend * v * v + 0.018 * math.sin(11 * v + i)) for v in np.linspace(-0.72, 0.82, 17)], 0.0115, "#ffb52e", 6, 1.0)
    return lay(leaf_mat(0.33), (_served(melted(0.1, "#ffb52e", 2)), 0.05, -0.1, 0, 0.004), *[(one(i), x, z, yaw, up) for i, (x, z, yaw, up) in enumerate(((0.04, 0.2, 2, 0.004), (0.01, 0.09, -4, 0.004), (0.02, -0.02, -10, 0.004), (0.045, 0.09, -22, 0.08)))], *[(banana(0.048, 0.022), x, z, 0, 0.008 + 0.008 * (i % 2)) for i, (x, z) in enumerate(((0.0, -0.2), (0.078, -0.185), (0.156, -0.195)))])


def ca_vien_chien():
    r, at = 0.054, (-0.195, -0.087, 0.021)

    def one(k):
        c = Clay().put(stick(0.47, 0.009), (-0.01, r, 0))
        for i, x in enumerate(at):
            c.ball((x, r, 0), r, "#eeb65e", 2, 0.03, 3 * k + i, gloss=0.4, spots=("#c9822a", 0.2))
        sauce = [(x, 0.019 * math.sin(58 * x + k)) for x in np.linspace(at[0] - 0.035, at[-1] + 0.03, 28)]
        return c.tube([(x, r + 0.006 + math.sqrt(max(0.0002, r * r - z * z - min((x - b) ** 2 for b in at))), z) for x, z in sauce], 0.0085, "#d8301c", 5, 1.0)
    return lay(Clay(), *[(one(k), 0.118 * k - 0.174, 0.063 - 0.043 * k, 110) for k in range(3)], (fish("#e0932c", 0.38, "#f3c47c"), 0.095, -0.19, 0, 0, 0.72))  # what they are made of


def ca_tam_bot():
    def fillet(i, cut=False):
        c = _crust(0.33, lambda t: 0.076 * max(0.0, 1 - (max(0, t) if cut else abs(t)) ** 3) ** 0.5 * (1 - 0.42 * max(-0.4, t)), "#e8a736", i, "#b8681c", 80, flat=0.62, n=12, k=16)
        for d in (-26, 26):
            c.leaf((0.14, 0.05, 0), 0.095, 0.064, "#8fa6b5", "#d3dfe6", yaw=90 + d, curl=0.05)
        return c.put(Clay().put(_cut_end(0.087, "#c9822a", "#fffaf0", ["#ffffff", "#e6d3b6"], i, 10), yaw=180), (-0.165, 0.054, 0), scale=(1, 0.62, 1)) if cut else c
    return lay(Clay(), (fillet(1), -0.09, 0.1, -36), (fillet(2), 0.02, 0.02, -42, 0.004), (fillet(3, True), 0.1, -0.085, -38), (_served(_dill(0.14, 4)), 0.02, 0.04, 235, 0.09), (_served(_dill(0.12, 5)), 0.06, 0.02, 200, 0.09), (dip("#fff3c4", 0.085, "#7cc04f"), -0.17, -0.17))


def ga_vien_pho_mai():
    r, up = 0.074, 0.055 if food.DISHES else 0.01  # out of their box

    def nugget(i):
        c = Clay().ball((0, 0, 0), (r * 1.12, r * 0.92, r), "#dc9638", 2, 0.12, i, gloss=0.3)
        on = [(math.cos(k * 2.4 + i) * math.sqrt(1 - y * y), y, math.sin(k * 2.4 + i) * math.sqrt(1 - y * y)) for k, y in enumerate(np.linspace(0.95, -0.4, 34))]
        return c.put(_specks([(np.array(v) * (r * 1.14, r * 0.94, r * 1.02), v) for v in on], (0.017, 0.013, 0.009), ["#f2bf68", "#b8661f", "#e8a848"], i, n=5))
    heap = [(x, z, r * 0.9 + y + up) for x, z, y in ((-0.09, 0.09, 0), (0.055, 0.11, 0), (0.105, -0.015, 0), (-0.11, -0.05, 0), (0.0, 0.0, 0.01), (0.03, -0.115, 0), (-0.045, 0.045, 0.1), (0.065, 0.04, 0.095), (0.0, -0.055, 0.1), (0.01, 0.02, 0.17))]
    top = lambda x, z: max((y + r * 0.98 * math.sqrt(max(0.0, 1 - ((x - p) ** 2 + (z - q) ** 2) / (r * 1.1) ** 2)) for p, q, y in heap if math.hypot(x - p, z - q) < r * 1.1), default=up)
    soft = lambda x, z: max(top(x, z), sum(top(x + 0.028 * i, z + 0.028 * j) for i in (-1, 0, 1) for j in (-1, 0, 1)) / 9) + 0.013
    return lay(Clay(), (_tub(0.18, 0.238, 0.12, lambda i, j: "#d9a868", 4, rim="#f0cf9a"), 0, 0, 45), *[(nugget(i), x, z, 47 * i, y) for i, (x, z, y) in enumerate(heap)], (_drape(soft, 0.1, "#ffd23c", 2), 0, 0.01), (_served(cheese(0.115)), 0.175, -0.185, -25))


def khoai_lac_pho_mai():
    c, rnd = Clay(), random.Random(4)
    for i, (x, _, z, yaw) in enumerate(scatter(30, 0.115, 5)):
        h = rnd.uniform(0.09, 0.125)
        c.ball((x * 1.25, 0.2 + h * 0.4 - 0.4 * (x * x + z * z) + 0.012 * (i % 3), z * 1.25), (0.0165, h, 0.0165), mix("#ffd04a", "#f0a030", 0.2 * (i % 4)), 1, box=0.55, yaw=yaw * 0.1, pitch=190 * z, roll=-190 * x)
    c.put(_specks([((x * 1.25, 0.335 - 2.2 * (x * x + z * z) + rnd.uniform(-0.03, 0.01), z * 1.25 - 0.02), (0, 1, -0.6)) for x, _, z, _ in scatter(60, 0.125, 8)], (0.015, 0.012, 0.009), ["#ff7a1a", "#ff9a1f"], 1, n=5))  # the powder it is shaken with
    c = lay(_tub(0.115, 0.165, 0.22, lambda i, j: ("#fffaf0", "#e8402c")[i // 2 % 2], 28), (c, 0, 0), (_drape(lambda x, z: 0.33 - 4.5 * (x * x + z * z), 0.115, "#ffd23c", 2), 0, -0.02))
    fallen = lambda i: Clay().ball((0, 0.016, 0), (0.09, 0.0165, 0.0165), "#fcc544", 1, box=0.55).put(_specks([((0.024 * k - 0.07, 0.032, 0.004 * (-1) ** k), (0, 1, 0)) for k in range(7)], (0.013, 0.010, 0.007), ["#ff7a1a", "#ff9a1f"], i, n=5))
    return lay(Clay(), (c, -0.05, 0.05), (cheese(0.17), 0.18, -0.12, -28), (fallen(1), -0.09, -0.2, 20), (fallen(2), -0.02, -0.25, -14), (fallen(3), -0.06, -0.225, 65, 0.03))


def ga_ran_dua_gop():
    def leg(i):
        c = _crust(0.27, lambda t: 0.086 * max(0.0, 1 - max(0.0, t) ** 4) ** 0.5 * (0.3 + 0.7 * min(1.0, (t + 1) / 1.25) ** 1.3), "#cc7a2a", i, "#8f4a14", 90, rough=0.09, n=12, k=16, crumb=0.018)
        c.tube([(-0.11, 0.086, 0), (-0.2, 0.086, 0)], [0.022, 0.016], "#f3e6cf", 7)
        return c.ball((-0.208, 0.086, 0.015), 0.02, "#fbf2e0", 1).ball((-0.208, 0.086, -0.015), 0.02, "#fbf2e0", 1)
    top = lambda q: 0.09 * max(0.0, 1 - (q / 0.13) ** 2)
    pickle = Clay().lathe([(q, top(q)) for q in (0.13, 0.1, 0.05, 0)], "#e0701a", 18).put(_shreds(top, 0.125, 90, ["#ff8a26", "#ff9a3c", "#ffb05a", "#f57a18"], 3, 0.13, 0.0115))
    c = lay(Clay(), (leg(1), -0.09, 0.09, 62), (leg(2), 0.07, 0.11, 78), (leg(3), -0.12, -0.06, 40), (pickle, 0.16, -0.11), *[(_carrot(0.05), x, z, 20 * i, 0.006 * i) for i, (x, z) in enumerate(((-0.03, -0.215), (0.05, -0.245)))], (_served(herbs(3, 0.1, 5)), 0.18, -0.05, 20, 0.07))
    return Clay().put(c, (0, 0.005, 0), scale=0.89)


def tom_khoai_chien():
    def shrimp(i):
        c = _crust(0.24, lambda t: 0.043 * max(0.0, 1 - abs(t) ** 5) ** 0.5 * (1 - 0.22 * t), "#eaa93c", i, "#b8681c", 70, bend=0.02, rough=0.08)
        c.ball((0.12, 0.043, -0.02), (0.022, 0.019, 0.019), "#f0603a", 1, gloss=0.6)
        for d in (-28, 28):
            c.leaf((0.128, 0.046, -0.022), 0.08, 0.05, "#ea4a2a", "#ffb09a", yaw=95 + d, curl=0.1)
        return c
    return lay(Clay(), *[(shrimp(i), 0.134 * math.sin(a), -0.02 + 0.134 * math.cos(a), math.degrees(a) - 90, 0.01 * (i % 2)) for i, a in enumerate(np.linspace(-1.4, 1.4, 5))], (chips(34, 0.13, 5), -0.02, -0.12), (dip("#d8301c", 0.075), 0.165, -0.185))
