"""What each of the dishes of Turtleback Reef looks like: something from the sea, made of what the dish is made of. Put together from
lvgen.food as in looks.py. x is right, z is away from the chef. Lantern Festival takes its parts and helpers from here too."""
from lvgen.dishes import food, inside
from lvgen.dishes.looks_highland import *  # noqa: F401,F403  the parts of food.py, and lay(), soup(), drink(), around(), wedge(), cut()...
from lvgen.clay import curve, fewer, mix, rgb, rot
from lvgen import clay


# ---- what sea animals are made of. All of them stand on y = 0
def eyes(size=0.02, gap=0.055, white="#ffffff", iris="#20202a"):
    """Two eyes side by side, looking up at the chef."""
    c = Clay()
    for k in (-1, 1):
        x = k * gap / 2
        c.ball((x, size, 0), size, white, 2, gloss=0.8).ball((x, size * 1.32, -size * 0.5), size * 0.66, iris, 2, gloss=1.0)
        c.ball((x + size * 0.22, size * 1.86, -size * 0.62), size * 0.2, "#ffffff", 1, gloss=1.0)
    return c


def _eye(size):
    """One of eyes(), for an animal seen from the side."""
    c = eyes(size, 0.0)
    c.p, c.n, c.c, c.g = (v[:3] for v in (c.p, c.n, c.c, c.g))
    return c


def smile(width=0.05, colour="#5a2418", thick=0.004):
    """A mouth, to lie on something flat (or put() with a pitch)."""
    return Clay().tube([(width * (t - 0.5), thick, -width * 0.38 * math.sin(math.pi * t)) for t in np.linspace(0, 1, 9)], thick, colour, 6, 0.5)


def star(r=0.12, colour="#f08a4b", dots="#ffd9a8", h=0.036, arms=5, slim=0.36, turn=0.0):
    """A starfish, one arm away from the chef."""
    reach = lambda a: slim + (1 - slim) * (0.5 + 0.5 * math.cos(arms * (a - math.pi / 2 - turn))) ** 1.4
    c = Clay().lathe([(r, 0), (r * 0.98, h * 0.45), (r * 0.72, h * 0.8), (r * 0.36, h), (0, h * 1.12)], [mix(colour, "#5a2418", 0.25), colour, colour, mix(colour, "#ffffff", 0.12)], arms * 8,
                     gloss=0.35, wobble=lambda a, q, y: (q * reach(a), y))
    for i in range(arms) if dots else ():
        a = math.pi / 2 + turn + i * TAU / arms
        for k in (0.24, 0.45, 0.64, 0.8):
            c.ball((r * k * math.cos(a), h * (1.1 - 0.42 * k), r * k * math.sin(a)), r * (0.075 - 0.045 * k), dots, 1, gloss=0.4)
    return c


def scallop(r=0.12, colour="#ffd2a6", rib="#ef9a63", h=0.05, ribs=8):
    """A fan shell lying on its open side, the hinge to the chef. The middle of its box is x = z = 0."""
    a, v = np.linspace(-1.22, 1.22, 4 * ribs + 1), np.linspace(0, 1, 9)
    pts = np.zeros((len(a), len(v), 3))
    for i, b in enumerate(a):
        wave = (-1) ** i
        for j, q in enumerate(v):
            edge = r * 1.55 * q * (1 + 0.035 * wave * q) * (1 - 0.13 * (b / 1.22) ** 2)
            pts[i, j] = (edge * math.sin(b), h * math.sin(math.pi * min(1, 0.12 + 0.88 * q)) ** 0.7 * (1 - 0.3 * (b / 1.22) ** 2) * (1 + 0.16 * wave * q), edge * math.cos(b) - r * 0.8)
    bands = [mix(rib if i % 4 in (1, 2) else colour, "#ffffff", 0.22 if j % 3 == 2 else 0.0) for i in range(len(a) - 1) for j in range(len(v) - 1)]
    c = Clay().grid(pts, bands, 0.45)
    for k in (-1, 1):  # the ears beside the hinge
        c.ball((k * r * 0.2, h * 0.28, -r * 0.76), (r * 0.24, h * 0.24, r * 0.12), rib, 1, box=0.6, gloss=0.4)
    return c


def spiral(r=0.12, colour="#ffe2b8", stripe="#c9692f", turns=2.1, fat=0.44, flat=0.85):
    """A nautilus or a snail's shell lying on its side, its mouth to the right, seen from above."""
    n, c, grow = round(turns * 14), Clay(), 0.17
    t = np.linspace(0, turns * TAU, n + 1)
    q = r * np.exp(grow * (t - t[-1])) / (1 + fat)
    path = [(b * math.cos(a - t[-1]), b * fat * 1.15, -b * math.sin(a - t[-1])) for a, b in zip(t, q)]
    return c.put(Clay().tube(path, q * fat * 1.32, [stripe if i % 4 == 3 else colour for i in range(n + 1)], 10, 0.55), scale=(1, flat, 1))


def tentacle(length=0.2, r=0.024, colour="#c9506a", curl=1.1, side=1, suckers="#f7c4c4", lift=0.0):
    """An arm growing along +z that curls up at its end, to the right (side 1) or left. lift raises its tip."""
    p, a, path, n = np.zeros(3), 0.0, [], 15
    for i in range(n):
        t = i / (n - 1)
        path.append((p[0], r * (1 - 0.8 * t) + lift * t * t, p[2]))
        a = curl * TAU * 0.62 * t ** 2.4
        p = p + np.array([side * math.sin(a), 0, math.cos(a)]) * length / n * (1.45 - 0.6 * t)
    c = Clay().tube(path, [r * (1 - 0.82 * i / (n - 1)) for i in range(n)], colour, 8, 0.5)
    for i in range(2, n - 2) if suckers else ():
        k = r * (1 - 0.82 * i / (n - 1))
        c.ball((path[i][0], path[i][1] + k * 0.9, path[i][2]), (k * 0.42, k * 0.3, k * 0.42), suckers, 1, gloss=0.5)
    return c


def claw(size=0.07, colour="#e2532f", side=1):
    """A crab's claw pointing away from the chef, its thumb inside. side: 1 the right one, -1 the left one."""
    c = Clay().ball((0, size * 0.34, size * 0.3), (size * 0.42, size * 0.33, size * 0.5), colour, 2, gloss=0.55)
    for x, bend, r, end in ((side * 0.2, side * 0.12, 0.23, 1.32), (-side * 0.24, -side * 0.1, 0.16, 1.12)):
        path = [(size * (x + bend * math.sin(math.pi * t) * 1.6 - x * 0.9 * t * t), size * 0.34, size * (0.5 + (end - 0.5) * t)) for t in np.linspace(0, 1, 7)]
        c.tube(path, [size * r * (1 - t) ** 0.6 + 0.001 for t in np.linspace(0, 1, 7)], [colour] * 4 + [mix(colour, "#fff2e0", 0.75)] * 3, 7, 0.5)
    return c


def crab_limbs(r=0.13, colour="#e2532f", claws=0.075, legs=3, up=0.012):
    """Legs and claws to put round something round of radius r: with eyes() on it, it is a crab. The claws point to the chef."""
    c = Clay()
    for k in (-1, 1):
        for i in range(legs):
            a = math.radians(18 - 30 * i + 14)
            x, z = r * 0.8 * math.cos(a), r * 0.8 * math.sin(a)
            out = [(k * (x + d * r * 0.62 * math.cos(a)), up + r * (0.2 * math.sin(math.pi * min(1, d * 1.25)) + 0.02), z + d * r * 0.62 * math.sin(a)) for d in (0, 0.45, 0.75, 1.0)]
            c.tube(out, [r * 0.085, r * 0.08, r * 0.055, r * 0.012], colour, 6, 0.5)
        c.tube([(k * r * 0.62, up + r * 0.12, -r * 0.6), (k * r * 1.05, up + r * 0.18, -r * 0.92)], r * 0.09, colour, 6, 0.5)
        c.put(claw(claws, colour, k), (k * r * 1.05, up, -r * 0.88), yaw=180 + k * 28)
    return c


def paddle(path, widths, colour, thick=0.3, up=0.0, gloss=0.45, spots=None):
    """Something flat and smooth along path (points (x, z)), such as a flipper or a tail fin. widths: half of its width at each point; thick: its height as a share of that."""
    n = len(path) * 3
    t, k = np.linspace(0, 1, n), np.linspace(0, 1, len(path))
    x, z, r = (np.interp(t, k, v) for v in (*zip(*path), widths))
    r = np.convolve(np.pad(r, 1, mode="edge"), (0.25, 0.5, 0.25), "valid")
    r[-1] = min(r[-1], 0.002)
    colours = [mix(colour, spots, 0.55) if spots and i % 3 == 1 else colour for i in range(n)]
    return Clay().put(Clay().tube(np.stack([x, 0 * x, z], 1), r, colours, 12, gloss), (0, up + max(widths) * thick, 0), scale=(1, thick, 1))


def flippers(r=0.13, colour="#6fae5a", spots="#4b8a3e", head=True, up=0.0):
    """The limbs of a sea turtle that swims away from the chef, to put round a shell of radius r: two long front flippers, two short ones, a tail, a head with eyes."""
    c = Clay()
    for k in (-1, 1):
        c.put(paddle([(k * r * x, r * z) for x, z in ((0.55, 0.55), (0.95, 0.82), (1.3, 0.78), (1.62, 0.5), (1.78, 0.16))], [r * w for w in (0.2, 0.25, 0.24, 0.17, 0.03)], colour, spots=spots), (0, up, 0))
        c.put(paddle([(k * r * x, r * z) for x, z in ((0.5, -0.6), (0.82, -0.88), (1.05, -1.18))], [r * w for w in (0.18, 0.2, 0.06)], colour, spots=spots), (0, up, 0))
    c.put(paddle([(0, -r * 0.9), (0, -r * 1.12), (0, -r * 1.32)], [r * 0.12, r * 0.08, 0.002], colour), (0, up, 0))
    if head:
        c.ball((0, up + r * 0.3, r * 1.2), (r * 0.27, r * 0.24, r * 0.34), colour, 2, gloss=0.45, spots=(spots, 0.12)).ball((0, up + r * 0.16, r * 0.98), (r * 0.2, r * 0.15, r * 0.26), colour, 2, gloss=0.4)
        c.put(eyes(r * 0.085, r * 0.34), (0, up + r * 0.4, r * 1.26))
    return c


def fin(size=0.08, colour="#7f93a6"):
    """A shark's fin standing up along x, its tip bent back to the left."""
    t = np.linspace(0, 1, 9)
    lead, back = [size * (0.55 - 0.72 * q ** 1.6) for q in t], [size * (-0.5 + 0.42 * math.sin(math.pi * 0.62 * q) - 0.13 * q ** 3) for q in t]
    c = Clay()
    for s in (-1, 1):
        c.grid([[(a + (b - a) * k, size * 1.15 * q, s * size * 0.12 * math.sin(math.pi * k) * (1 - 0.85 * q)) for k in np.linspace(0, 1, 6)[::-s]] for q, a, b in zip(t, lead, back)], colour, 0.4)
    return c


def fluke(size=0.1, colour="#5b7fa6"):
    """A tail fin lying flat, its ends to the left and right, its root to the chef: a whale's or, put() with roll=90, a fish's."""
    c = Clay().put(paddle([(0, -size * 0.25), (0, size * 0.1), (0, size * 0.42)], [size * 0.17, size * 0.13, size * 0.16], colour))
    for k in (-1, 1):
        c.put(paddle([(k * size * x, size * z) for x, z in ((0.0, 0.3), (0.3, 0.42), (0.62, 0.6), (0.95, 0.62))], [size * w for w in (0.16, 0.21, 0.15, 0.02)], colour))
    return c


def kelp(n=5, length=0.2, seed=0, colours=("#2f7a3c", "#3f9446", "#256332"), spread=60, width=0.036):
    """Ribbons of seaweed that grow from one point away from the chef, wavy at the edges."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        c.leaf((0.012 * (i - (n - 1) / 2), 0.004 + 0.004 * (i % 2), 0), length * rnd.uniform(0.75, 1), width * rnd.uniform(0.8, 1.2), colours[i % len(colours)], mix(colours[i % len(colours)], "#c8e08a", 0.4),
               yaw=(i - (n - 1) / 2) * spread / max(1, n - 1) + rnd.uniform(-5, 5), curl=rnd.uniform(0.08, 0.22), wave=0.05, gloss=0.55)
    return c


def coral(size=0.12, colour="#ff7d6e", seed=0, branches=5, thick=0.1):
    """A branching coral standing up, tips lighter."""
    c, rnd = Clay(), random.Random(seed)

    def grow(at, a, tilt, length, r, depth):
        d = np.array([math.sin(tilt) * math.cos(a), math.cos(tilt), math.sin(tilt) * math.sin(a)])
        end = at + d * length
        c.tube([at, at + d * length * 0.5 + np.array([0, 0.03 * length, 0]), end], [r, r * 0.86, r * 0.74], [colour, colour if depth else mix(colour, "#fff4e6", 0.4)], 6, 0.35).ball(end, r * 0.8, mix(colour, "#fff4e6", 0.55 if not depth else 0.0), 1, gloss=0.35)
        for k in (-1, 1) if depth else ():
            grow(end, a + k * rnd.uniform(0.5, 1.2), min(1.25, tilt + rnd.uniform(0.05, 0.5)), length * rnd.uniform(0.6, 0.8), r * 0.74, depth - 1)
    for i in range(branches):
        grow(np.zeros(3), i * TAU / branches + rnd.uniform(-0.3, 0.3), rnd.uniform(0.25, 0.6), size * rnd.uniform(0.34, 0.46), size * thick, 2)
    return c


# ---- for a whole dish
def _fit(c, r=0.335, high=0.355):
    """The dish as large as the plate has room for, in its middle."""
    p = c.arrays()[0].reshape(-1, 3)
    flat, low = p[:, [0, 2]], p[:, 1].min()
    m = (flat.min(0) + flat.max(0)) / 2
    for k in range(300):  # towards the farthest corner in smaller and smaller steps: the middle of the circle round all
        d = flat - m
        m = m + d[np.argmax((d ** 2).sum(1))] / (k + 2) * 0.5
    s = min(r / float(np.sqrt(((flat - m) ** 2).sum(1)).max()), high / float(p[:, 1].max() - low))
    return Clay().put(c, (-m[0] * s, -low * s, -m[1] * s), scale=s)


def _other_way_round(c):
    """The same with left and right exchanged."""
    (p, n, col, gloss), out = c.arrays(), Clay()
    out.p, out.n, out.c, out.g = [p[:, ::-1] * (-1, 1, 1)], [n[:, ::-1] * (-1, 1, 1)], [col], [gloss]
    return out


# ---- food that the markets don't have
def broccoli(size=0.07, seed=0, stalk=True):
    """A floret, standing."""
    c, rnd = Clay(), random.Random(seed)
    if stalk:
        c.tube([(0, 0, 0), (0, size * 0.35, 0), (0, size * 0.75, 0)], [size * 0.24, size * 0.26, size * 0.42], ["#cfe39a", "#a9cf6e"], 8, 0.35)
    base = size * 0.72 if stalk else size * 0.2
    for i in range(8):
        a, q = i * TAU / 7, 0 if i == 7 else size * 0.44
        c.ball((q * math.cos(a), base + (size * 0.22 if i == 7 else rnd.uniform(-0.04, 0.05) * size), q * math.sin(a)), size * rnd.uniform(0.32, 0.4), ("#3f8f35", "#4ba03c", "#357e30")[i % 3], 2, 0.16, seed + i, gloss=0.15, spots=("#76bd52", 0.22))
    return c


def blueberry(size=0.028, seed=0):
    c = Clay().ball((0, size * 0.92, 0), size, "#4256a8", 2, 0.02, seed, gloss=0.35, spots=("#6f83cc", 0.18))
    for i in range(5):
        a = i * TAU / 5
        c.ball((size * 0.3 * math.cos(a), size * 1.86, size * 0.3 * math.sin(a) - size * 0.1), (size * 0.17, size * 0.1, size * 0.17), "#283468", 0)
    return c


def blueberries(n=6, r=0.07, seed=0, size=0.028):
    return lay(Clay(), *[(blueberry(size, i), x, z, yaw) for i, (x, _, z, yaw) in enumerate(scatter(n, r, seed))])


def fried_ring(r=0.07, thick=0.02, colour="#e09a3a", seed=0):
    """An onion ring in batter."""
    a = np.linspace(0, TAU, 19)
    return Clay().tube([(r * math.cos(q), thick, r * math.sin(q)) for q in a], [thick * (1 + 0.14 * math.sin(5 * q + seed)) for q in a[:-1]] + [thick * (1 + 0.14 * math.sin(seed))], [colour, mix(colour, "#b8651d", 0.25), mix(colour, "#ffe0a0", 0.3)] * 6 + [colour], 8, 0.3, cap=False)


def rice_in_pot():
    return "#efe6cf", [(rice(0.24, 0.06, "#fffdf6", 3, 120), 0, 0, 0, -0.01)]


PIECES.update({  # what lies on a plate until the dish is whole, and on the griddle or in the roasting tray before it is done
    "pot(Rice)": lambda: rice(0.145, 0.115, "#fffdf6", 2, 70), "Seaweed": lambda: lay(Clay(), (kelp(5, 0.24, 1, spread=70), 0, -0.12)), "Fish": lambda: lay(Clay(), (salmon(0.2, 0.09), 0, 0.05, 12), (salmon(0.2, 0.09), 0, -0.05, 5)),
    "Prawn": lambda: PIECES["raw(Prawn)"](), "fry(Fish)": lambda: lay(Clay(), (fish_fillet("#e0982f", 0.13, 0.06, 1), 0, 0.055, 10), (fish_fillet("#d98a2f", 0.125, 0.058, 2), 0, -0.055, -6)),
    "fry(Potato)": lambda: chips(26, 0.1), "fry(Onion)": lambda: lay(Clay(), (fried_ring(0.07), -0.045, 0.03), (fried_ring(0.062, seed=2), 0.06, 0.035, 0, 0.012), (fried_ring(0.066, seed=4), 0.01, -0.05, 0, 0.022)),
    "raw(Egg)": lambda: fried_egg(0.13, 3), "raw(Potato)": lambda: potato_bits(9, 0.1, 4, size=0.042), "raw(Chicken)": lambda: stew_bits(7, 0.1, "#f3b8a4", 9, 0.045), "raw(Corn)": lambda: corn_bits(40, 0.12, 7),
    "raw(Broccoli)": lambda: lay(Clay(), *around(4, 0.075, lambda i: broccoli(0.075, i), 0.4), (broccoli(0.08, 7), 0, 0, 0, 0.01)),
})
# what is boiled or fried for a plate, and what stays in pieces in a mixing bowl
inside.SOUPS["Rice"] = rice_in_pot
inside.FRIED.update({f: lambda f=f: Clay().put(PIECES[f"fry({f})"](), scale=1.8) for f in ("Fish", "Onion")})
inside.BASE["Blueberry"] = ("#8d8fd8", 1)
inside.BITS.update(Blueberry=lambda: blueberries(9, 0.24, 5, 0.034), Seaweed=lambda: lay(Clay(), *[(kelp(2, 0.2, i, width=0.045), x, z, yaw) for i, (x, _, z, yaw) in enumerate(scatter(5, 0.14, 4))]))


# ---- 1 from the oven: everything is baked from one bowl of batter
_BAKED, _CRUMB = "#b9641c", "#f6cf82"  # dough: its brown foot, its inside


def _dough_rows(edge, core, rows, colours, gloss=0.35):
    """Dough or icing of any outline: edge (k, 2) from above, anticlockwise. rows: (share of the way from the edge to the line `core`, height) from the
    foot upwards, each a number or one for every point of the edge. colours: one, or one for each two rows."""
    edge, core = np.asarray(edge, float), np.asarray(core, float).reshape(-1, 2)
    near = core[np.argmin(((edge[:, None] - core[None]) ** 2).sum(2), 1)]
    at = lambda t, y: np.stack([edge[:, 0] + (near[:, 0] - edge[:, 0]) * t, np.zeros(len(edge)) + y, edge[:, 1] + (near[:, 1] - edge[:, 1]) * t], 1)
    if isinstance(colours, list):
        colours = np.tile([rgb(c) for c in colours], (len(edge), 1, 1))
    return Clay().grid(np.stack([at(t, y) for t, y in rows], 1), colours, gloss, wrap_u=True)


def _dough_skin(path, r, th, side=(0, 0, 1), wide=1.0):
    """The skin of a body along path (k, 3), which bends in the plane across `side`: points (angles, k, 3) for a grid. th: the angles round the body,
    0 at `side`, a quarter turn on its back, (n,) or (n, k). r: (k,) or (n, k)."""
    path, side = np.asarray(path, float), np.asarray(side, float)
    t = np.gradient(path, axis=0)
    t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
    up = np.cross(side, t)
    th = np.asarray(th, float)
    th = th[:, None] if th.ndim == 1 else th
    return path + (np.cos(th) * r * wide)[..., None] * side + (np.sin(th) * r)[..., None] * up


def _baked_dome(r, colour, gloss=0.4):
    """The upper half of an ellipsoid of half axes r, standing on y = 0."""
    return Clay().put(Clay().lathe([(math.cos(t), math.sin(t)) for t in np.linspace(0, math.pi / 2, 8)], colour, 28, gloss=gloss), scale=r)


def _glaze_poured(r, low, colour, edge=None, grow=0.008, gloss=0.9):
    """Icing, chocolate or caramel that ran down over a dome of half axes r round the origin. low: how far, in degrees from its top, in each of the directions from +x to +z. edge: the colour of its thin end."""
    a, low = np.arange(len(low)) * TAU / len(low), np.radians(low)
    ring = lambda t, g: np.stack([(r[0] + g) * np.sin(t) * np.cos(a), (r[1] + g) * np.cos(t), (r[2] + g) * np.sin(t) * np.sin(a)], 1)
    rows = [ring(low, -0.004), ring(low - 0.02, grow * 0.8)] + [ring(low.min() * k + (low - low.min()) * k ** 3, grow) for k in (0.93, 0.8, 0.65, 0.5, 0.33, 0.16, 0)]
    return Clay().grid(np.stack(rows, 1), np.tile([rgb(edge or colour)] + [rgb(colour)] * 7, (len(a), 1, 1)), gloss, wrap_u=True)


def _glaze_drips(base, *at, n=72):
    """How far down icing ran in n directions, in degrees: base, and more in its drips. at: (direction: 0 right, -90 to the chef; how much more; half of its width)."""
    a = np.arange(n) * 360 / n
    return base + sum(deep * np.exp(-(((a - way + 180) % 360 - 180) / wide) ** 4) for way, deep, wide in at)


def _iced_strawberry(size=0.045):
    """A whole strawberry leaning back: its tip to the chef, its leaves up."""
    side = [(0, 0), (0.4, 0.12), (0.76, 0.52), (0.93, 1.1), (0.78, 1.55), (0, 1.78)]
    c = Clay().lathe(side, ["#f23440", "#ee2a39", "#e62238", "#dc1e34", "#dc1e34"], 11, gloss=0.8)
    for i in range(14):
        a, y = i * 2.4, 0.3 + 1.0 * ((i * 0.618) % 1)
        d, flat = np.array((math.cos(a), 0, math.sin(a))), np.array((-math.sin(a), 0, math.cos(a)))
        m = d * (np.interp(y, [h for _, h in side], [q for q, _ in side]) + 0.02) + (0, y, 0)
        c.add([[m - flat * 0.06, m + (0, 0.1, 0), m + flat * 0.06], [m - flat * 0.06, m + flat * 0.06, m - (0, 0.1, 0)]], [[d] * 3] * 2, "#ffe27a", 0.3)
    a = np.arange(20) * TAU / 20
    q = 0.4 + 0.75 * (0.5 + 0.5 * np.cos(5 * a)) ** 1.4
    c.grid(np.stack([np.stack([q * k * np.cos(a), 1.86 - 0.42 * (q * k) ** 2, q * k * np.sin(a)], 1) for k in (1, 0.55, 0)], 1), "#55b636", 0.4, wrap_u=True)
    c.tube([(0, 1.8, 0), (0.06, 2.15, 0.06)], 0.1, "#6b9e3a", 5)
    return Clay().put(c, (0, size * 0.5, -size * 0.75), pitch=44, scale=size)


def _star_biscuit(r=0.17):
    """A plump honey biscuit with a face, one arm away from the chef."""
    a, h = np.arange(50) * TAU / 50, 0.028 + 0.12 * r
    q = r * (0.4 + 0.6 * (0.5 + 0.5 * np.cos(5 * (a - math.pi / 2))) ** 0.9)
    edge = np.stack([q * np.cos(a), q * np.sin(a)], 1)
    c = _dough_rows(edge, (0, 0), [(0.05, 0), (0, h * 0.35), (0.05, h * 0.68), (0.2, h * 0.92), (0.55, h * 1.06), (1, h * 1.12)], ["#8f4517", "#ad5f22", "#c97d33", "#d89244", "#d89244"])
    run = 0.27 + 0.05 * np.sin(10 * a + 1) + 0.04 * np.sin(15 * a)
    c.put(_dough_rows(edge, (0, 0), [(run, h * 0.84), (run + 0.05, h * 1.08), (0.62, h * 1.22), (1, h * 1.27)], ["#e06a00", "#ff930a", "#ffa01c"], 1.0))
    for i in range(5):
        b = math.pi / 2 + i * TAU / 5
        for k in (0.42, 0.61, 0.78):
            c.ball((r * k * math.cos(b), h * (1.3 - 0.34 * k), r * k * math.sin(b)), r * (0.115 - 0.055 * k), "#ffe27a", 1, gloss=1.0)
    return c.put(eyes(r * 0.17, r * 0.4), (0, h * 1.06, 0.03 * r)).put(smile(r * 0.4, thick=r * 0.026), (0, h * 1.26, -r * 0.16))


def starfish_biscuits():
    lean = lambda r, tilt: Clay().put(_star_biscuit(r), pitch=-tilt)
    return lay(Clay(), (lean(0.256, 14), 0.008, -0.036, 7, 0.05), (lean(0.12, 20), -0.165, 0.143, -14, 0.075), (lean(0.122, 24), 0.192, -0.115, 24, 0.043))


def _clam_fan(r=0.27, h=0.05, ribs=7, thick=0.026):
    """One half of a clam baked of brownie: a fan with ribs and a scalloped edge, its hinge at the origin, open to the chef and upwards."""
    a = np.linspace(-1.36, 1.36, ribs * 8 + 1)
    wave = np.cos(ribs * math.pi * a / 1.36)
    far = r * (1 - 0.1 * (a / 1.36) ** 2)
    full = np.clip((1.36 - np.abs(a)) * 9, 0, 1)  # its two sides meet at the ends

    def row(q, up):
        d = far * q * (1 + 0.06 * wave * q ** 2)
        return np.stack([d * np.sin(a), h * abs(2 * q - 1) ** 2.4 + 0.012 * wave * q ** 1.5 + thick / 2 + (up - thick / 2) * full, -d * np.cos(a)], 1)
    rows = [row(q, 0) for q in (0.06, 0.25, 0.45, 0.65, 0.84, 1.0)] + [row(1.01, thick)] + [row(q, thick) for q in (0.93, 0.8, 0.6, 0.4, 0.2, 0.06)]
    bands = [[rgb("#8f5029" if j in (5, 6) else ("#3f1c0d", "#7a4122")[int(w > 0)]) for j in range(len(rows) - 1)] for w in wave[1:] + wave[:-1]]
    return Clay().grid(np.stack(rows, 1), bands, 0.6).ball((0, h * 0.8, -0.005), (r * 0.26, h * 0.45, 0.02), "#4a2210", 1, gloss=0.5)


def clam_brownie():
    c = Clay().put(_clam_fan(), (0, 0.0, 0.12), pitch=6, scale=(1.15, 1, 1.05)).put(_clam_fan(), (0, 0.085, 0.11), roll=180, pitch=78, scale=(1.15, 1, 1))
    a = np.linspace(-1.36, 1.36, 57)
    frill = np.cos(8 * math.pi * a / 1.36)
    full = np.clip((1.36 - np.abs(a)) * 25, 0, 1)  # it ends inside of the shell
    rows = [np.stack([0.31 * q * np.sin(a), 0.045 + (y - 0.045 + k * frill) * full, 0.12 - 0.268 * q * np.cos(a)], 1) for q, y, k in ((0.86, 0.06, 0.0), (0.92, 0.084, 0.013), (0.84, 0.106, 0.015), (0.68, 0.1, 0.008), (0.4, 0.105, 0.0), (0.05, 0.12, 0))]
    c.grid(np.stack(rows, 1), "#fff3da", 0.6)
    c.ball((0, 0.156, -0.045), 0.064, "#ffb81c", 3, gloss=1.0)
    return c.put(eyes(0.043, 0.15), (0, 0.27, 0.1))


def whale_cake():
    blue = "#4a5bd6"
    p = curve([(-0.25, 0.095, 0.0), (-0.247, 0.095, 0.05), (-0.225, 0.095, 0.088), (-0.165, 0.098, 0.12), (-0.075, 0.1, 0.13), (0.025, 0.096, 0.117), (0.105, 0.095, 0.088), (0.165, 0.123, 0.058), (0.198, 0.172, 0.038), (0.208, 0.22, 0.026), (0.21, 0.245, 0.0)], 31)
    path, r, s = np.stack([p[:, 0], p[:, 1], 0 * p[:, 0]], 1), np.maximum(p[:, 2], 0), np.linspace(0, 1, 31)
    skin = lambda grow, th: _dough_skin(path, r + grow, th, wide=1.15)
    body = skin(0, np.linspace(0, TAU, 25))
    body[..., 1] = np.maximum(body[..., 1], 0)
    c = Clay().grid(body, [[rgb(blue if j > 24 else "#fff2c8" if i % 2 or j < 4 else "#f3bf6a") for j in range(30)] for i in range(24)], 0.3)
    low = 0.5 + 0.1 * np.sin(s * 44 - 1) * np.clip((s - 0.42) * 12, 0, 1) - 7 * np.maximum(0, s - 0.7)  # how high the icing ends, in radians above its flank
    k = np.linspace(0, 1, 13)[:, None]
    c.grid(skin(np.where((k == 0) | (k == 1), 0.0, 0.01), low + (math.pi - 2 * low) * k), blue, 0.8)
    mouth = low + 0.03 + np.clip(s - 0.36, 0, 1) ** 0.8
    c.tube(skin(0.008, (math.pi - mouth)[None])[0][3:15], 0.0055, "#231f55", 6, 0.5)
    c.put(eyes(0.036, 0), skin(0, (math.pi - low - 0.3)[None])[0][10] - (0, 0.014, 0), yaw=26)
    c.put(fluke(0.15, blue), (0.208, 0.215, 0), pitch=-52, yaw=16)
    c, top = Clay().put(c, (-0.02, 0, -0.01), yaw=-26), (-0.105, 0.225, -0.05)
    for x in (-1, 1):  # what it blows: milk-white icing, and the berries on it
        c.tube([(top[0] + x * (0.012 + 0.085 * t ** 1.5), top[1] + 0.09 * math.sin(2.5 * t), top[2]) for t in np.linspace(0, 1, 9)], [0.017, 0.015, 0.014, 0.013, 0.013, 0.013, 0.012, 0.012, 0.011], "#eef1ff", 7, 0.8)
    for x, y in ((-0.098, 0.018), (0.098, 0.018), (-0.055, 0.066), (0.055, 0.066), (0, 0.078)):
        c.put(blueberry(0.027), (top[0] + x, top[1] + y, top[2]))
    return c


def _cake_cut(profile, colours, turn=30, size=48):
    """The two cut faces for wedge() of a cake with this profile: its layers as on its side."""
    c = Clay()
    for s in (-1, 1):
        a = math.radians(turn + s * size / 2)
        d = np.array((math.sin(a), 0, -math.cos(a)))
        for (r0, y0), (r1, y1), colour in zip(profile, profile[1:], colours):
            q = [(0, y0, 0), d * r0 + (0, y0, 0), d * r1 + (0, y1, 0), (0, y1, 0)]
            c.add([q[:3], [q[0], q[2], q[3]]], [[(-s * math.cos(a), 0, -s * math.sin(a))] * 3] * 2, colour, 0.2)
    return c


def coral_cake():
    h, jam, top = 0.095, "#ff5f80", "#ff9db4"
    side, layers = [(0.232, 0), (0.24, 0.01), (0.24, 0.032), (0.24, 0.05), (0.24, 0.078), (0.236, 0.09)], [_BAKED, _CRUMB, jam, _CRUMB, _CRUMB]
    ice = [(0.243, h * 0.74), (0.251, h * 0.8), (0.252, h * 0.92), (0.24, h + 0.009), (0.2, h + 0.012), (0, h + 0.013)]
    run = lambda a, q, y: (q, y - 0.017 * (1 + math.sin(7 * a) + 0.5 * math.sin(4 * a)) if y < h * 0.85 else y)
    c = Clay().lathe(side, layers, 30, gloss=0.25).lathe(ice, ["#ff86a3", "#ff94ad", top, top, top], 30, gloss=0.7, wobble=run)
    c = lay(wedge(c), (_cake_cut(side, layers), 0, 0), (_cake_cut([(0.246, h * 0.78)] + ice[1:], [top] * 5), 0.0015, -0.0026))
    berries = [(_iced_strawberry(0.048), x, z, yaw, h + 0.004) for x, z, yaw in ((-0.165, -0.02, 35), (-0.075, -0.14, 12), (0.18, 0.06, -40))]
    return lay(c, (coral(0.285, "#ee2f45", 6, 5, 0.09), -0.005, 0.045, 0, h), *berries, (_iced_strawberry(0.054), 0.125, -0.215, -20))


def _urchin_bun(r=0.1, seed=0, jaw=9):
    """A round bun, split and filled with strawberry cream like a wide grin, its top dipped in chocolate, needles of chocolate all round."""
    c, low, up = Clay(), np.array((0, r * 0.7, 0)), np.array((0, r * 0.76, 0))
    c.ball(low - (0, r * 0.08, 0), (r, r * 0.62, r), "#eda94a", 3, gloss=0.4)
    c.lathe([(r * 0.9, r * 0.56), (r * 0.98, r * 0.68), (r * 0.98, r * 0.84), (r * 0.88, r)], "#ff5f80", 26, (0, 0, -r * 0.05), 0.7)
    top = Clay().lathe([(r * 0.9, 0), (r, r * 0.05), (r * 0.99, r * 0.2), (r * 0.9, r * 0.45), (r * 0.7, r * 0.67), (r * 0.4, r * 0.82), (0, r * 0.88)], "#f3b75c", 26, gloss=0.5)
    a = np.arange(28) * 360 / 28
    top.put(_glaze_poured((r * 1.05, r * 0.89, r * 1.05), 80 - 48 * np.exp(-(((a - 270) / 56) ** 4)) + 4 * np.sin(np.radians(7 * a)), "#5a2a14", "#3c1a0c", r * 0.05))
    for i in range(54):
        y = 1 - 1.5 * (i + 0.5) / 54
        q, b = math.sqrt(1 - y * y), i * 2.39996 + seed
        d = np.array([q * math.cos(b), y, q * math.sin(b)])
        if max(d @ (0.31, 0.63, -0.71), d @ (-0.31, 0.63, -0.71)) > 0.88 or d[2] < -0.4 and abs(d[0]) < 0.6 and -0.3 < y < 0.4 or -0.12 < y < 0.03 and d[2] < 0:  # its face
            continue
        needle = lambda at: Clay().tube([at, at + d * r * 0.82], [r * 0.115, r * 0.01], ("#6b3419", "#4a210f")[i % 2], 5, 0.7, cap=False)
        if y > 0:
            top.put(needle(d * r * 0.86))
        else:
            c.put(needle(d * (r * 0.9, r * 0.58, r * 0.9) + low))
    top.put(eyes(r * 0.3, r * 0.66), (0, r * 0.34, -r * 0.74))
    return c.put(top, up + (0, r * math.sin(math.radians(jaw)) * 0.9, 0), pitch=jaw)


def urchin_buns():
    return lay(Clay(), (_urchin_bun(0.095, 1), -0.154, 0.083), (_urchin_bun(0.095, 2), 0.153, 0.083), (_urchin_bun(0.105, 3), 0, -0.118))


def seahorse_bread():
    """The loaf lies on its side: its belly to the left, its tail rolled up at the front."""
    p = curve([(-0.045, 0.24, 0.045), (0.015, 0.25, 0.052), (0.068, 0.205, 0.056), (0.072, 0.13, 0.066), (0.03, 0.05, 0.086), (0.005, -0.03, 0.088), (0.028, -0.115, 0.066), (0.05, -0.185, 0.047), (0.02, -0.25, 0.037), (-0.045, -0.272, 0.032),
                     (-0.1, -0.235, 0.027), (-0.1, -0.175, 0.022), (-0.052, -0.158, 0.018), (-0.03, -0.192, 0.002)], 160)
    path = np.stack([p[:, 0], p[:, 2] * 0.8, p[:, 1]], 1)
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
    t = np.gradient(path, axis=0)
    out = np.cross((0, 1, 0), t)
    out /= np.linalg.norm(out, axis=1, keepdims=True)
    # rows of plaits: each lies over the next one, and all of them run down to the belly and the back like a V
    n, shape, tones = 21, (0.8, 1.0, 1.06, 1.0), ("#a9520f", "#e9962a", "#f9b640", "#e9962a")
    pale = {"#a9520f": "#e0a21c", "#e9962a": "#ffd838", "#f9b640": "#ffee7a"}  # cheese on its belly
    th = np.linspace(-2.0, 2.0, 13)
    rows = np.array([(i + k / 4) / n for i in range(n) for k in range(4)])
    far = np.clip(rows * 1.04 - 0.02 + 0.03 * (np.abs(th)[:, None] - 0.6), 0, 1) * s[-1]
    at = lambda table: np.stack([np.interp(far, s, table[:, k]) for k in range(table.shape[1])], -1)
    r = at(p[:, 2:])[..., 0] * np.tile(shape, n)
    skin = at(path) + (np.cos(th)[:, None] * r)[..., None] * (0, 1, 0) + (np.sin(th)[:, None] * r)[..., None] * at(out)
    skin[..., 1] = np.maximum(skin[..., 1], 0)
    col = [[rgb(tones[j % 4] if q < 0.55 else pale[tones[j % 4]]) for j in range(4 * n - 1)] for q in (th[1:] + th[:-1]) / 2]
    c = Clay().grid(skin, col, 0.8)
    for x, z, a, q in ((-0.075, 0.285, 105, 1.0), (-0.035, 0.3, 85, 1.15), (0.012, 0.3, 65, 1.1), (0.06, 0.28, 45, 1.0), (0.1, 0.235, 20, 0.95), (0.125, 0.18, 0, 0.9)):  # its mane of honey
        d = np.array((math.cos(math.radians(a)), 0.25, math.sin(math.radians(a))))
        c.tube([np.array((x, 0.05, z)) - d * 0.02, np.array((x, 0.05, z)) + d * 0.045 * q], [0.02 * q, 0.002], "#ff930a", 7, 1.0)
    c.ball((-0.07, 0.06, 0.225), (0.07, 0.058, 0.058), "#f4a835", 3, gloss=0.7, yaw=-24)
    c.tube([(-0.1, 0.055, 0.21), (-0.155, 0.046, 0.175), (-0.2, 0.042, 0.145), (-0.213, 0.042, 0.136)], [0.044, 0.026, 0.024, 0.031], ["#f4a835", "#f4a835", "#ffdf98"], 10, 0.7)
    fan = [[(0.07 + q * 0.13 * math.cos(b), 0.05 + 0.035 * q + 0.006 * (-1) ** i, 0.02 + q * (0.13 + 0.012 * (-1) ** i) * math.sin(b)) for q in (0.2, 0.7, 1.0)] for i, b in enumerate(np.linspace(1.0, -1.0, 13))]
    c.grid(fan, [[rgb(("#ffee7a", "#ffc928")[i % 2])] * 2 for i in range(12)], 0.5)
    return Clay().put(c.put(eyes(0.036, 0), (-0.075, 0.09, 0.215)), (0.012, 0, -0.022))


def crab_scones():
    dome, up = np.array((0.19, 0.098, 0.15)), 0.06
    c = Clay().lathe([(0.158, 0), (0.186, 0.022), (0.193, 0.044), (0.178, 0.055), (0.178, 0.066)], [_BAKED, "#dc9238", "#eeb050", "#ffa81c"], 36, gloss=0.3, squash=0.79, wobble=lambda a, q, y: (q * (1 + 0.018 * math.sin(5 * a + 1) + 0.012 * math.sin(11 * a)), y))
    c.put(_baked_dome(dome, "#e8932e"), (0, up, 0))
    c.put(_glaze_poured(dome, _glaze_drips(56, (-142, 30, 13), (-116, 12, 10), (-66, 16, 10), (-38, 30, 12), (-5, 14, 12), (40, 22, 15), (100, 16, 20), (165, 20, 14)), "#ff5f80", "#e8315a", 0.009), (0, up, 0))
    for a, t, q in ((60, 36, 0.02), (128, 44, 0.024), (12, 50, 0.016), (178, 54, 0.014), (92, 10, 0.014), (-168, 62, 0.012), (-15, 63, 0.012)):  # drops of honey
        a, t = math.radians(a), math.radians(t)
        d = np.array((math.sin(t) * math.cos(a), math.cos(t), math.sin(t) * math.sin(a)))
        m = d / dome / np.linalg.norm(d / dome)
        c.ball(d * (dome + 0.0085) + (0, up, 0), (q, 0.006, q), "#ffb01c", 2, gloss=1.0, yaw=math.degrees(math.atan2(m[0], m[2])), pitch=math.degrees(math.acos(m[1])))
    c.put(crab_limbs(0.18, "#ea7a22", 0.115))
    return c.put(eyes(0.043, 0.11), (0, 0.122, -0.075)).put(smile(0.085, thick=0.006), (0, 0.092, -0.142), pitch=-62)


def manta_tart():
    half = [(0, -0.16), (0.06, -0.17), (0.13, -0.165), (0.21, -0.13), (0.285, -0.07), (0.335, 0.0), (0.315, 0.025), (0.225, 0.04), (0.145, 0.085), (0.08, 0.15), (0.028, 0.215)]
    edge = curve(half + [(-x, z) for x, z in half[:0:-1]], 96, True)
    x = np.linspace(-0.2, 0.2, 41)
    core = np.stack([x, -0.02 - 0.3 * x ** 2], 1)
    crimp = 0.006 * np.sin(np.arange(96) * TAU / 4)
    c = _dough_rows(edge, core, [(0.06, 0), (0, 0.03), (0.03, 0.05 + crimp), (0.1, 0.062 + crimp), (0.17, 0.05), (0.19, 0.042), (0.5, 0.05), (1, 0.056)], [_BAKED, "#d98a2c", "#f0b04a", "#f0b04a", "#b5691c", "#5b34b0", "#6a3fc4"], 0.7)
    c.tube(curve([(0, 0.03, 0.19), (0.004, 0.032, 0.24), (0.03, 0.036, 0.28), (0.075, 0.04, 0.31), (0.12, 0.05, 0.312)], 12), np.linspace(0.028, 0.006, 12), "#e09a38", 8, 0.4)
    for k in (-1, 1):
        c.tube(curve([(k * 0.085, 0.035, -0.145), (k * 0.108, 0.045, -0.195), (k * 0.1, 0.055, -0.24), (k * 0.066, 0.06, -0.262)], 8), [0.032, 0.031, 0.029, 0.027, 0.025, 0.022, 0.018, 0.008], "#e09a38", 8, 0.4)
        for px, pz, q in ((0.135, -0.05, 0.02), (0.185, -0.075, 0.015), (0.19, -0.015, 0.018), (0.24, -0.04, 0.014), (0.275, -0.005, 0.011), (0.115, 0.02, 0.015), (0.07, 0.075, 0.013)):
            c.ball((k * px, 0.05, pz), (q, 0.006, q), "#fff8ea", 2, gloss=0.5)
    for i, (z, q) in enumerate(((-0.02, 0.031), (0.04, 0.029), (0.093, 0.026), (0.14, 0.022))):
        c.put(blueberry(q, i), (0, 0.05, z))
    c.put(eyes(0.038, 0.155), (0, 0.055, -0.12)).put(smile(0.08, "#2a1a50", 0.005), (0, 0.055, -0.09))
    for q in c.p:  # it beats its wings
        q[..., 1] += 0.3 * q[..., 0] ** 2
    return c


def jellyfish_flan():
    bell, size, gap = (0.192, 0.142, 0.18), 0.038, 0.11
    c = Clay().lathe([(0.15, 0.03), (0.2, 0.012), (0.224, 0.0), (0.23, 0.014), (0.2, 0.046), (0.16, 0.07)], ["#f0a520", "#f0a520", "#ffeeb0", "#ffd968", "#ffd968"], 72, gloss=0.8, squash=0.94,
                     wobble=lambda a, q, y: (q * (1 + 0.06 * math.cos(11 * a) * (y < 0.03)), y + 0.014 * (1 - math.cos(11 * a)) * (y < 0.02)))
    c.put(_baked_dome(bell, "#ffcb38", 0.8), (0, 0.05, 0))
    c.put(_glaze_poured(bell, _glaze_drips(48, (-162, 24, 11), (-138, 32, 8), (-90, 5, 20), (-43, 26, 8), (-18, 14, 11), (18, 28, 12), (60, 18, 14), (110, 26, 15), (165, 14, 12)), "#b84a08", "#ee8a18", 0.009, 1.0), (0, 0.05, 0))
    c.put(eyes(size, gap), (0, 0.075, -0.152))
    for k in (-1, 1):  # it is half asleep
        c.put(Clay().lathe([(size, -size * 0.2), (size * 1.14, 0), (size * 1.03, size * 0.5), (size * 0.6, size * 0.95), (0, size * 1.1)], ["#7a3a0c", "#ffbe2c", "#ffbe2c", "#ffbe2c"], 18, gloss=0.6), (k * gap / 2, 0.075 + size, -0.152), pitch=50, yaw=k * 8)
    c.put(smile(0.045, thick=0.005), (0, 0.066, -0.183), pitch=-66)
    c, z = Clay().put(c, (0, 0, 0.11)), np.linspace(0, 1, 16)
    for i, x in enumerate((-0.17, -0.125, -0.02, 0.095, 0.15)):  # thin threads of honey
        path = np.stack([x * (1 + 0.4 * z) + 0.02 * np.sin(z * 10 + i * 2.2) * z ** 0.5, 0.013 + 0 * z, -0.02 - (0.29 - 3.2 * x * x) * z], 1)
        c.tube(path, np.append(0.014 - 0.005 * z[:-1], 0.003), "#f2920f", 6, 1.0)
    for i, x in enumerate((-0.075, 0.045)):  # and frilly ribbons of custard
        mid, wide = x * (1 + 0.3 * z) + 0.018 * np.sin(z * 6 + i * 2.5), 0.036 * (1 - 0.6 * z)
        frill = np.sin(z * 26 + np.array([0, 0, 0, 2.6, 2.6])[:, None])
        rows = [(mid + s * wide * (1 + 0.25 * f), 0.012 + 0.012 * (1 - abs(s)) + 0.007 * abs(s) * (1 + f), -0.02 - 0.25 * z) for s, f in zip((1, 0.6, 0, -0.6, -1), frill)]
        c.grid(np.stack([np.stack(q, 1) for q in rows]), "#ffd24a", 0.8)
    return c


def _macaron_half(r=0.12, colour="#ff7f9f", foot="#ffb3c4"):
    """The upper shell of a macaron: a smooth dome on its ruffled foot."""
    w = lambda a, q, y: (q * (1 + 0.02 * math.sin(13 * a + 90 * y) + 0.015 * math.sin(7 * a)), y) if 0.001 < y < 0.024 else (q, y)
    return Clay().lathe([(0, 0.0), (r * 0.92, 0.0), (r * 1.01, 0.008), (r * 1.0, 0.02), (r * 0.95, 0.026), (r * 0.98, 0.036), (r * 0.9, 0.054), (r * 0.65, 0.068), (r * 0.3, 0.075), (0, 0.076)],
                        ["#ffc9d4", foot, foot, foot, colour, colour, colour, colour, colour], 28, gloss=0.5, wobble=w)


def _pearl_macaron(r=0.125):
    c = Clay().put(_macaron_half(r), (0, 0.07, 0), roll=180)
    frill = lambda a, q, y: (q * (1 + 0.045 * math.sin(9 * a)), y + 0.006 * math.sin(9 * a + 1)) if q > r * 0.7 else (q, y)
    c.lathe([(r * 0.8, 0.066), (r * 0.98, 0.08), (r * 0.9, 0.097), (r * 0.72, 0.093), (r * 0.5, 0.097), (0, 0.098)], ["#ff86a2", "#ff86a2", "#ff86a2", "#ee2c4e", "#ee2c4e"], 45, gloss=0.6, wobble=frill)
    c.put(_macaron_half(r), (0, 0.085, r * 0.95) + np.array((0, math.sin(math.radians(36)), -math.cos(math.radians(36)))) * r, pitch=36)
    return c.ball((0, 0.126, -r * 0.54), r * 0.33, "#ffffff", 3, gloss=1.0)


def pearl_macarons():
    c = lay(Clay(), (_pearl_macaron(0.12), -0.165, 0.1, 14, 0.006), (_pearl_macaron(0.12), 0.165, 0.1, -14, 0.006), (_pearl_macaron(0.13), 0, -0.14, 0, 0.006))
    return lay(c, (_iced_strawberry(0.05), -0.195, -0.14, 25), (_iced_strawberry(0.05), 0.195, -0.14, -25))


def nautilus_roll():
    """The roll lies on its side and swims to the left."""
    turns, n, end = 2.15, 72, math.radians(-84)
    t = np.linspace(0, 1, n + 1)
    a, q = end + (1 - t) * turns * TAU, 0.15 * np.exp(-0.155 * (1 - t) * turns * TAU)
    path, r = np.stack([q * np.cos(a), q * 0.42 + 0.7 * (0.138 - q * 0.92), q * np.sin(a)], 1), q * 0.5
    skin = _dough_skin(path, r, np.linspace(-1.9, 1.9, 13), side=(0, 1, 0))
    skin[..., 1] = np.maximum(skin[..., 1], 0)
    stripe = lambda i, j: i < n * 0.85 and (i % 4 == 0 and j < 9 or i % 4 == 1 and j < 5)
    c = Clay().grid(skin, [[rgb("#5a2a12" if stripe(i, j) else "#ffca50") for i in range(n)] for j in range(12)], 0.6)
    near = q - r * 0.93
    c.tube(np.stack([near * np.cos(a), path[:, 1] + r * 0.5, near * np.sin(a)], 1)[30:], 0.0085 * t[30:] ** 1.5, "#fffaf0", 6, 0.5).tube(skin[:, -1], 0.012, "#fffaf0", 6, 0.5).ball((0, 0.084, 0), 0.017, "#5a2a12", 1)
    m, d, w = path[-1], np.array((math.sin(end), 0, -math.cos(end))), np.array((math.cos(end), 0, math.sin(end)))  # its mouth, the way it swims, and to the chef
    s = np.linspace(0, 1, 11)[:, None]
    for i, (side, up, wave) in enumerate(((-0.95, 0.0, 0.6), (-0.6, 0.5, -0.7), (-0.2, 0.0, 0.8), (0.15, 0.55, -0.5), (0.5, 0.0, 0.7), (0.85, 0.45, -0.6), (1.05, -0.1, 0.8))):
        line = m + d * (0.03 + 0.165 * s) + w * (0.05 * side * (1 + 0.9 * s) + 0.03 * wave * np.sin(4.6 * s)) + np.array((0, 1, 0)) * (-0.035 + 0.06 * up - 0.01 * s)
        c.tube(line, np.append(0.017 - 0.008 * s[:-1, 0], 0.003), ("#fff0cf", "#f59a24")[i % 2], 7, 0.6)
    c.ball(m + d * 0.035, (0.07, 0.06, 0.066), "#fff0cf", 3, gloss=0.5).ball(m + d * 0.028 + (0, 0.036, 0), (0.074, 0.042, 0.064), "#8a4420", 3, gloss=0.7)
    c.put(eyes(0.037, 0), m + d * 0.055 + w * 0.045 + (0, 0.01, 0))
    return Clay().put(c, (0.075, 0, 0.055), scale=1.24)


def _clownfish_fin(outline, core, y, n=40):
    """A flat biscuit with a dark edge."""
    return _dough_rows(curve(outline, n, True), core, [(0.0, y - 0.014), (-0.02, y), (0.05, y + 0.008), (0.13, y + 0.011), (0.16, y + 0.012), (1, y + 0.02)], ["#3a1a0e", "#3a1a0e", "#3a1a0e", "#ff9a2a", "#ffae3e"], 0.5)


def clownfish_cheesecake():
    """It lies on its side and looks to the left."""
    fish = [(0.17, 0.03), (0.12, 0.1), (0.03, 0.145), (-0.08, 0.15), (-0.17, 0.115), (-0.225, 0.045), (-0.235, -0.015), (-0.2, -0.085), (-0.12, -0.135), (-0.01, -0.145), (0.09, -0.115), (0.155, -0.055), (0.175, -0.015)]
    edge, h = curve(fish, 72, True), 0.11
    core = np.stack([np.linspace(-0.12, 0.08, 30), np.zeros(30)], 1)
    c = Clay().put(_clownfish_fin([(0.14, -0.03), (0.2, -0.05), (0.26, -0.095), (0.31, -0.11), (0.325, -0.06), (0.308, 0), (0.325, 0.06), (0.31, 0.11), (0.26, 0.095), (0.2, 0.05), (0.14, 0.03)], (0.2, 0), 0.07))
    c.put(_clownfish_fin([(0.12, 0.08), (0.13, 0.15), (0.09, 0.19), (0.04, 0.18), (0.01, 0.17), (-0.03, 0.205), (-0.09, 0.21), (-0.13, 0.16), (-0.12, 0.1)], [(-0.09, 0.13), (-0.04, 0.13), (0, 0.13), (0.05, 0.12), (0.08, 0.11)], 0.085))
    c.put(_clownfish_fin([(-0.075, -0.1), (-0.1, -0.17), (-0.07, -0.215), (-0.015, -0.2), (0.02, -0.12)], (-0.04, -0.13), 0.03)).put(_clownfish_fin([(0.06, -0.09), (0.06, -0.15), (0.09, -0.185), (0.135, -0.15), (0.13, -0.06)], (0.095, -0.1), 0.035))
    c.put(_dough_rows(edge, core, [(0.03, 0), (0, 0.006), (0, 0.022), (0, 0.024), (0, h * 0.9), (0.05, h)], ["#8f4a18", "#b5691c", "#b5691c", "#ffdf9c", "#ffdf9c"], 0.4))
    u = np.arange(72) * TAU / 72
    run = h * 0.74 - 0.016 * np.sin(7 * u) - 0.01 * np.sin(4 * u + 1)
    c.put(_dough_rows(edge, core, [(0.0, run - 0.004), (-0.035, run + 0.004), (-0.035, h * 0.95), (0.06, h + 0.01), (0.5, h + 0.018), (1, h + 0.02)], ["#e8640a", "#ff7d0a", "#ff7d0a", "#ff8a16", "#ff921f"], 0.9))
    tip = int(np.argmin(edge[:, 0]))
    far, near = edge[:tip + 1][::-1], np.concatenate([edge[tip:], edge[:1]])
    v = np.array((1, 1, 1, 0.95, 0.7, 0.35, 0, -0.35, -0.7, -0.95, -1, -1, -1))
    out = np.array((0.004, 0.011, 0.009, 0, 0, 0, 0, 0, 0, 0, -0.009, -0.011, -0.004))
    y = h + np.array((-0.085, -0.04, 0.002, 0.014, 0.02, 0.025, 0.027, 0.025, 0.02, 0.014, 0.002, -0.04, -0.085))
    for x0, bulge, w in ((-0.115, 0.03, 0.023), (0.015, 0.035, 0.027), (0.128, 0.015, 0.014)):  # its bands of cream
        rows = []
        for off, lift in ((-w - 0.011, -0.004), (-w, 0.0), (w, 0.0), (w + 0.011, -0.004)):
            x = x0 + bulge * (1 - v ** 2) + off
            hi, lo = np.interp(x, far[:, 0], far[:, 1]), np.interp(x, near[:, 0], near[:, 1])
            rows.append(np.stack([x, y + lift, (hi + lo) / 2 + v * (hi - lo) / 2 + out], 1))
        c.grid(np.stack(rows, 1), [[rgb("#3a1a0e"), rgb("#fffaf0"), rgb("#3a1a0e")]] * (len(v) - 1), 0.6)
    c.put(_clownfish_fin([(0.0, -0.03), (0.04, -0.07), (0.085, -0.065), (0.095, -0.03), (0.075, 0.005), (0.03, 0.01)], (0.03, -0.02), h + 0.032, 24))
    c.put(eyes(0.045, 0), (-0.163, h + 0.008, 0.025))
    return c.tube(curve([(-0.222, h + 0.008, -0.028), (-0.2, h + 0.016, -0.052), (-0.17, h + 0.02, -0.054), (-0.15, h + 0.021, -0.038)], 9), 0.006, "#5a2410", 6, 0.5)


def _treasure_coin(r=0.036):
    """A coin of honey sugar."""
    return Clay().lathe([(r, 0), (r * 0.97, 0.012), (r * 0.82, 0.0125), (r * 0.76, 0.009), (r * 0.4, 0.009), (0, 0.016)], ["#ffb010", "#ffd23c", "#c97708", "#f59f10", "#ffd23c"], 14, gloss=1.0)


def treasure_pie():
    w, d, h, gold = 0.2, 0.105, 0.125, "#ffb010"
    a = np.arange(40) * TAU / 40
    f = 1 / (np.abs(np.cos(a)) ** 7 + np.abs(np.sin(a)) ** 7) ** (1 / 7)
    edge = np.stack([w * f * np.cos(a), d * f * np.sin(a)], 1)
    core = np.stack([np.linspace(-0.1, 0.1, 21), np.zeros(21)], 1)
    crimp = 0.005 * np.sin(np.arange(40) * TAU / 4)
    c = _dough_rows(edge, core, [(0.12, 0), (0.08, 0.006), (0.06, 0.036), (0.11, 0.041), (0.05, 0.046), (0.03, 0.076), (0.08, 0.081), (0.02, 0.086), (0.0, h - 0.01), (-0.07, h - 0.004 + crimp), (-0.07, h + 0.014 + crimp), (0.06, h + 0.02 + crimp), (0.14, h + 0.002), (0.6, h + 0.012), (1, h + 0.02)],
                    [_BAKED, "#dc9238", "#9a5218", "#9a5218", "#e39a35", "#9a5218", "#9a5218", "#e39a35", "#f0b45a", "#f6c874", "#f6c874", "#b5691c", "#8a1f3a", "#8a1f3a"], 0.35)
    for x in (-0.13, 0.13):
        c.ball((x, h * 0.5, -d * 0.985), (0.019, h * 0.49, 0.01), gold, 2, box=0.35, gloss=1.0, pitch=4).ball((x, h + 0.012, -d * 0.98), (0.02, 0.013, 0.022), gold, 2, box=0.45, gloss=1.0)
    c.ball((0, h * 0.78, -d * 1.03), (0.036, 0.038, 0.013), gold, 2, box=0.45, gloss=1.0).ball((0, h * 0.84, -d * 1.155), (0.011, 0.011, 0.006), "#5a2410", 1).ball((0, h * 0.7, -d * 1.155), (0.006, 0.016, 0.005), "#5a2410", 1)
    lid, b = Clay(), np.linspace(0, math.pi, 13)
    n = np.stack([0 * b, np.sin(b), -np.cos(b)], 1)
    for k, one, two, s in ((1.0, "#e39a35", "#9a5218", 1), (0.86, "#c9792a", "#9a5218", -1)):  # its outside and its hollow
        row = lambda x: np.stack([0 * b + x, d * 0.95 * k * np.sin(b), -d - d * k * np.cos(b)], 1)
        lid.grid(np.stack([row(-w * k), row(w * k)], 1), [[rgb(two if i % 3 == 2 else one)] for i in range(12)], 0.35, normals=np.stack([n * s] * 2, 1))
        for e in (-1, 1):
            p = row(e * w * k)
            lid.add([((e * w * k, 0, -d), p[i], p[i + 1]) for i in range(12)], [[(e * s, 0, 0)] * 3] * 12, one, 0.35)
    lid.grid([[(x * w * k, 0, -d - z * d * k) for k in (1, 0.86)] for x, z in ((-1, 1), (1, 1), (1, -1), (-1, -1), (-1, 1))], "#f6c874", normals=np.tile((0.0, -1.0, 0.0), (5, 2, 1)))
    lid.tube([(-w, 0, 0), (-w, 0, -2 * d), (w, 0, -2 * d), (w, 0, 0)], 0.014, "#f6c874", 8, 0.4)
    for x in (-0.13, 0.13):
        lid.tube([(x, d * math.sin(q), -d - d * 1.05 * math.cos(q)) for q in np.linspace(0, math.pi, 9)], 0.014, gold, 6, 1.0)
    c.put(lid, (0, h + 0.02, d), pitch=101)
    for x, z, up, yaw in ((-0.125, -0.03, 0.0, 20), (-0.04, -0.045, 0.01, -10), (0.055, -0.04, 0.008, 15), (0.135, -0.02, 0.0, -25), (-0.085, 0.04, 0.018, 10), (0.0, 0.03, 0.035, 5), (0.09, 0.045, 0.02, -15)):
        c.put(_iced_strawberry(0.043), (x, h + up, z), yaw=yaw)
    for i, (x, z, up) in enumerate(((-0.083, -0.055, 0.022), (0.008, -0.062, 0.02), (0.1, -0.05, 0.018), (-0.15, 0.035, 0.018), (-0.045, 0.0, 0.05), (0.05, 0.005, 0.045), (0.15, 0.04, 0.02))):
        c.put(blueberry(0.028, i), (x, h + up, z))
    c = Clay().put(c, (0.012, 0, 0.045), yaw=-14)
    for x, z, up, tilt in ((-0.19, -0.135, 0, 0), (-0.13, -0.19, 0, 0), (-0.158, -0.158, 0.012, 9), (0.03, -0.205, 0, 0), (0.17, -0.165, 0, 0)):
        c.put(_treasure_coin(), (x, up, z), yaw=x * 200, pitch=tilt)
    return Clay().put(c.put(_iced_strawberry(0.045), (-0.055, 0, -0.18), yaw=20).put(blueberry(0.03, 3), (0.1, 0, -0.195)), scale=0.96)


# ---- 2 sushi: rice from the pot, the rest raw
_SUSHI_RICE, _SUSHI_GRAINS = "#f6ead0", ("#ffffff", "#fffdf6", "#fff6e2")  # between the grains, and the grains
_SUSHI_NORI, _SUSHI_NORI_LIT = "#122b23", "#24503f"
_SUSHI_SALMON, _SUSHI_SALMON_DARK, _SUSHI_SALMON_LIT, _SUSHI_FAT = "#ff7436", "#ea5420", "#ff9c6c", "#ffcfae"
_SUSHI_SKIN, _SUSHI_RIM, _SUSHI_FLESH, _SUSHI_SEEDS, _SUSHI_HEART = "#2f8a34", "#4cab3e", "#d2ee92", "#aedb6b", "#e6f7b8"  # a cucumber from the outside inwards
_SUSHI_CARROT, _SUSHI_CARROT_DARK, _SUSHI_CARROT_LIT = "#ff8c1f", "#f26a10", "#ffbe55"
_SUSHI_PRAWN, _SUSHI_PRAWN_PALE, _SUSHI_PRAWN_TAIL = "#f5572f", "#ffd2bb", "#e2301c"
_SUSHI_LINE = "#4a1c12"  # mouths, and the thin edges of a clownfish's bands: soy sauce


# -- shapes


def _sushi_skin(path, wide, high, up=(0, 1, 0)):
    """The surface of a body along path (k, 3). wide, high: half its width and height, [(t, size)...] or one number. at(t, a, out) is a point of it: t from 0 to 1 along the path,
    a the angle in degrees (0 its left side, 90 its back, 180 its right side, 270 its belly), out: how far above it; at(t) is the middle."""
    path, up, ts = np.asarray(path, float), np.asarray(up, float), np.linspace(0, 1, len(path))
    w, h = (np.array([[0, q], [1, q]] if np.isscalar(q) else q, float).T for q in (wide, high))
    d = np.gradient(path, axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    b = up - d * (d @ up)[:, None]
    b /= np.linalg.norm(b, axis=1, keepdims=True)
    s = np.cross(d, b)

    def at(t, a=None, out=0.0):
        t, a = np.broadcast_arrays(np.asarray(t, float), np.radians(0 if a is None else a))
        p, q, r = (np.stack([np.interp(t, ts, v[:, i]) for i in range(3)], -1) for v in (path, s, b))
        return p if a is None else p + (np.cos(a) * (np.interp(t, *w) + out))[..., None] * q + (np.sin(a) * (np.interp(t, *h) + out))[..., None] * r
    at.mid = lambda t: (at(t, 0) + at(t, 180)) / 2
    return at


def _sushi_body(at, steps, paint, n=14, gloss=0.4, span=None, lift=0.0):
    """The body whose skin is at. steps: how many along it, or the places t where one ends. paint: a colour, or paint(t, a) for each cell. span(t): only from one angle to another, as a
    sheet lift thick that is wrapped round it."""
    t = np.linspace(0, 1, steps + 1) if isinstance(steps, int) else np.asarray(steps, float)
    k = len(t) - 1
    if span:
        u, out = np.concatenate([[0], np.linspace(0, 1, n - 1), [1]]), np.concatenate([[-0.004], np.full(n - 1, lift), [-0.004]])
        lo, hi = (np.array([span(q)[i] for q in t]) for i in (0, 1))
        a = lo + (hi - lo) * u[:, None]
    else:
        a, out = np.linspace(0, 360, n + 1)[:, None] * np.ones(k + 1), np.zeros(n + 1)
    on, back = np.clip(t + 0.01, 0, 1), np.clip(t - 0.01, 0, 1)
    ahead = at.mid(on) - at.mid(back)
    nor = np.cross(at(on, a) - at(back, a), at(t, a + 1) - at(t, a - 1))
    size = np.linalg.norm(nor, axis=2, keepdims=True)
    ends = np.where(t[:, None] < 0.5, -1, 1) * ahead / np.linalg.norm(ahead, axis=1, keepdims=True)
    nor = np.where(size > 1e-9, nor / np.maximum(size, 1e-12), ends)
    if callable(paint):
        paint = np.array([[rgb(paint((t[j] + t[j + 1]) / 2, (a[i, j] + a[i + 1, j]) / 2 % 360)) for j in range(k)] for i in range(n)])
    return Clay().grid(at(t, a, out[:, None]), paint, gloss, normals=nor)


def _sushi_slab(outline, h=0.03, paint="#ffffff", middle=None, gloss=0.45, rows=((0.0, 1.0), (0.5, 1.0), (0.86, 0.95), (1.0, 0.55), (0.97, 0.0))):
    """Something cut out of a slice, lying flat, its edge round. outline: points (x, z) round middle. paint: a colour, or paint(i, j) for the cell at corner i, row j from the middle out."""
    o = np.asarray(outline, float)
    m = o.mean(0) if middle is None else np.asarray(middle, float)
    x, z = (o - m).T
    if (x * np.roll(z, -1) - np.roll(x, -1) * z).sum() > 0:
        o = o[::-1]
    pts = np.array([[(m[0] + (x - m[0]) * q, h * y, m[1] + (z - m[1]) * q) for q, y in rows] for x, z in o])
    if callable(paint):
        paint = np.array([[rgb(paint(i, j)) for j in range(len(rows) - 1)] for i in range(len(o))])
    return Clay().grid(pts, paint, gloss, wrap_u=True)


def _sushi_fin(points, h=0.03, colour=_SUSHI_SALMON, ray=_SUSHI_FAT, edge=_SUSHI_SALMON_DARK, every=4, n=32, root=(0.0, 0.0), first=2):
    """A fin lying flat, with rays that run from its root to its edge. points (x, z): round it."""
    return _sushi_slab(curve(points, n, True), h, lambda i, j: edge if j == 3 else ray if i % every == first and j < 3 else colour, root, rows=((0.0, 1.0), (0.45, 1.0), (0.88, 0.8), (1.0, 0.45), (0.98, 0.0)))


def _sushi_riced(c, n=150, seed=0, size=0.014, low=-0.35):
    """Puts n grains of rice on everything in c that has the colour of rice."""
    p, _, col, _ = c.arrays()
    p, rnd = p[np.abs(col - rgb(_SUSHI_RICE)).max(1) < 0.002], random.Random(seed)
    face = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    area = np.linalg.norm(face, axis=1)
    up = face / np.maximum(area, 1e-12)[:, None]
    share = np.cumsum(area * (up[:, 1] > low))
    for _ in range(n):
        i, (u, v) = np.searchsorted(share, rnd.random() * share[-1]), sorted((rnd.random(), rnd.random()))
        q, m = p[i, 0] * u + p[i, 1] * (v - u) + p[i, 2] * (1 - v), up[i]
        d = np.cross(m, [rnd.gauss(0, 1) for _ in range(3)])
        d /= np.linalg.norm(d)
        s = np.cross(m, d)
        rim = [(q + d * math.cos(a) * size + s * math.sin(a) * size * 0.5, d * math.cos(a) * 0.5 + s * math.sin(a) + m * 0.7) for a in np.linspace(0, TAU, 5, endpoint=False)]
        c.add([(q + m * size * 0.42, rim[j][0], rim[j - 1][0]) for j in range(5)], [(m, rim[j][1] / np.linalg.norm(rim[j][1]), rim[j - 1][1] / np.linalg.norm(rim[j - 1][1])) for j in range(5)], rnd.choice(_SUSHI_GRAINS), 0.3)
    return c


# -- food
def _sushi_maki(r=0.08, h=0.05, heart=_SUSHI_SALMON, core=0.46, seed=0, grains=26, n=18):
    """A slice of a maki roll, its cut face up: nori, rice, and in the middle what it is filled with."""
    c = Clay().lathe([(r * 0.97, 0), (r, h * 0.94), (r * 0.98, h * 1.04), (r * 0.87, h * 1.04), (r * 0.86, h * 0.9)], _SUSHI_NORI, n, gloss=0.2)
    c.lathe([(r * 0.88, h * 0.98), (r * 0.78, h * 1.1), (r * core, h * 1.12)], ["#f6ead2", _SUSHI_RICE], n, gloss=0.1)
    _sushi_riced(c, grains, seed, r * 0.17)
    k = r * core
    top = lambda q: h * 1.12 + k * np.interp(q, [0, 0.6, 0.96, 1.02], [0.22, 0.2, 0.12, -0.05])
    c.lathe([(q * k, top(q)) for q in (1.02, 0.96, 0.6, 0)], heart, 14, gloss=0.35)
    for x in (-0.52, 0.0, 0.52) if heart == _SUSHI_SALMON else ():               # lines of fat
        z = np.linspace(-1, 1, 7) * math.sqrt(0.86 - x * x)
        x = x + 0.12 - 0.2 * z ** 2
        c.tube(np.stack([x * k, top(np.hypot(x, z)) - 0.02 * k, z * k], 1), k * 0.085, _SUSHI_FAT, 5, 0.3)
    return c


def _sushi_cuke(r=0.05, h=0.01, bend=0.0, n=12, half=False):
    """A slice of cucumber. bend: how far its left and right side hang down, over something round. half: only its far half."""
    a = np.linspace(0, math.pi if half else TAU, n + 1)[:, None]
    q, y = np.array([0, 0.3, 0.56, 0.84, 0.99, 1.0]) * r, np.array([1, 1, 1, 1, 0.75, -0.2]) * h
    x, z = np.cos(a) * q, np.sin(a) * q
    tones = np.tile([rgb(v) for v in (_SUSHI_HEART, _SUSHI_SEEDS, _SUSHI_FLESH, _SUSHI_RIM, _SUSHI_SKIN)], (n, 1, 1))
    nor = np.stack([np.cos(a) * (0, 0, 0, 0, 0.7, 1) + 2 * bend * x / r ** 2, np.tile((1, 1, 1, 1, 0.7, 0.1), (n + 1, 1)), np.sin(a) * (0, 0, 0, 0, 0.7, 1)], 2)
    return Clay().grid(np.stack([x, y - bend * (x / r) ** 2, z], 2), tones, 0.35, normals=nor / np.linalg.norm(nor, axis=2, keepdims=True))


def _sushi_salmon(length=0.12, width=0.07, curl=0.03, seed=0, n=9):
    """A thin slice of salmon growing along +z, arched, with lines of fat across it."""
    u, v = np.linspace(0, 1, n + 1), np.array([-1, -0.92, -0.4, 0.4, 0.92, 1])
    half = width / 2 * np.array([0.5, *(np.sin(np.pi * (0.2 + 0.72 * u[1:-1])) ** 0.45), 0.35])
    pts = [[(x * b, (0.007 if abs(x) < 0.95 else -0.003) + curl * math.sin(math.pi * q * 0.9) - curl * 0.5 * x * x, (q + 0.05 * (1 - abs(x)) * (0 < q)) * length) for q, b in zip(u, half)] for x in v]
    return Clay().grid(pts, [[rgb(_SUSHI_SALMON_DARK if i in (0, 4) else _SUSHI_FAT if (j + seed) % 3 == 1 else _SUSHI_SALMON) for j in range(n)] for i in range(5)], 0.5)


def _sushi_rose(r=0.14, h=0.11, rings=((3, 0.16, 1.0, 66), (4, 0.42, 0.96, 52), (5, 0.72, 0.8, 42), (6, 1.0, 0.56, 36))):
    """Slices of salmon rolled up as a rose. rings: (how many petals, share of r, share of h, half its angle) from the middle outwards."""
    c, w = Clay().ball((0, h * 0.3, 0), (r * 0.62, h * 0.42, r * 0.62), _SUSHI_SALMON_DARK, 1), np.linspace(-1, 1, 8)
    up = ((0.0, 0.0), (0.45, 0.005), (0.85, 0.006), (1.0, 0.0), (0.86, -0.006), (0.4, -0.006))  # how high, how far out: up its outside, down its inside
    tones = [rgb(q) for q in (_SUSHI_SALMON_DARK, _SUSHI_SALMON, _SUSHI_FAT, _SUSHI_FAT, _SUSHI_SALMON)]
    for k, (n, far, high, half) in enumerate(rings):
        for i in range(n):
            a = (i + 0.37 * k) * TAU / n
            wide = lambda y, out, q: (r * far * (0.62 + 0.38 * y ** 0.7) + 0.02 * r / 0.14 * y ** 4 * (k > 0)) * (1 - 0.15 * q ** 4) + out  # its two ends are tucked in
            pts = [[(wide(y, out, q) * math.sin(a + b), h * high * y * (1 - 0.32 * q ** 4) + 0.004, wide(y, out, q) * math.cos(a + b)) for y, out in up] for q, b in zip(w, w * math.radians(half))]
            c.grid(pts[::-1], [tones] * 7, 0.45)
    return c


def _sushi_carrot_fish(size=0.1):
    """Cut out of a slice of carrot, lying flat, its head to the left."""
    edge = [(-0.5, 0.0), (-0.4, 0.17), (-0.15, 0.28), (0.12, 0.2), (0.26, 0.07), (0.5, 0.25), (0.44, 0.0), (0.5, -0.25), (0.26, -0.07), (0.12, -0.2), (-0.15, -0.28), (-0.4, -0.17)]
    c = _sushi_slab(curve([(x * size * 1.25, z * size * 1.25) for x, z in edge], 26, True), size * 0.2, lambda i, j: (_SUSHI_CARROT_LIT, _SUSHI_CARROT, _SUSHI_CARROT, _SUSHI_CARROT_DARK)[j], (-0.1 * size, 0))
    return c.put(eyes(size * 0.15, size * 0.29), (-0.33 * size, size * 0.12, 0.06 * size), pitch=40)


def _sushi_tail_fan(size=0.08, colour=_SUSHI_PRAWN_TAIL, ray=_SUSHI_SALMON_LIT, h=0.018):
    """The fan at the end of a prawn's tail, lying flat; it grows along +z."""
    edge = [(size * q * math.sin(a), size * q * math.cos(a)) for a in np.radians(np.linspace(-68, 68, 21)) for q in [0.84 + 0.16 * abs(math.cos(a * 180 / 68 * 1.25))]]
    return _sushi_slab([(size * 0.12, -size * 0.12), (-size * 0.12, -size * 0.12), *edge], h, lambda i, j: ray if i % 4 == 1 and 0 < j < 3 else colour, (0, size * 0.02), 0.6)


def _sushi_prawn(path, fat=0.03, tail=0.08, rings=11, roll=0, up=(0, 1, 0)):
    """A cooked prawn without its head, in red and white rings, along path from its thick end to the fan of its tail. roll turns the fan."""
    at = _sushi_skin(path, *[[(0, 0.0), (0.03, fat * 0.7), (0.1, fat * 0.95), (0.35, fat), (0.8, fat * 0.7), (1, fat * 0.45)]] * 2, up)
    c = _sushi_body(at, [0, 0.03, *np.linspace(0.1, 1, rings)], lambda t, a: _SUSHI_PRAWN_PALE if round((t - 0.1) / 0.9 * (rings - 1) - 0.5) % 2 else _SUSHI_PRAWN, 10, 0.6)
    d = at.mid(1.0) - at.mid(0.95)
    d /= np.linalg.norm(d)
    return c.put(_sushi_tail_fan(tail), at.mid(1.0) - d * tail * 0.05, yaw=math.degrees(math.atan2(d[0], d[2])), pitch=-math.degrees(math.asin(d[1])), roll=roll)


# -- the dishes
def salmon_maki():
    tilt, c = 24, Clay()
    way = np.array([(-0.115, 0.1), (-0.01, 0.13), (0.09, 0.1), (0.172, 0.025), (0.225, -0.07)])
    ahead = np.gradient(way, axis=0)
    for i in range(4, -1, -1):
        r = (0.112, 0.118, 0.11, 0.095, 0.076)[i]
        c.put(_sushi_maki(r, 0.04, seed=i, core=0.5), (way[i, 0], 0.32 * r + 0.012 * (4 - i) / 4, way[i, 1]), yaw=-math.degrees(math.atan2(ahead[i, 1], ahead[i, 0])), roll=16)
    # its head
    at = _sushi_skin(curve([(-0.318, 0.05, 0.02), (-0.285, 0.055, 0.04), (-0.235, 0.064, 0.066), (-0.18, 0.068, 0.09), (-0.125, 0.064, 0.1)], 12),
                     [(0, 0), (0.06, 0.034), (0.25, 0.07), (0.55, 0.11), (0.85, 0.122), (1, 0.1)], [(0, 0), (0.06, 0.026), (0.25, 0.05), (0.55, 0.068), (0.85, 0.07), (1, 0.05)])
    c.put(_sushi_body(at, 12, lambda t, a: _SUSHI_SALMON_DARK if a < 40 or a > 330 else _SUSHI_SALMON_LIT if 150 < a < 250 else _SUSHI_SALMON, 16, 0.4))
    c.tube(at(np.linspace(0.03, 0.42, 7), np.linspace(116, 128, 7) + 12 * np.sin(np.linspace(0, math.pi, 7)), 0.002), [0.003, 0.006, 0.0065, 0.0065, 0.0065, 0.006, 0.002], _SUSHI_LINE, 6, 0.4)
    c.tube(at(np.linspace(0.68, 0.72, 9) + 0.06 * np.sin(np.linspace(0, math.pi, 9)), np.linspace(40, 165, 9), 0.002), 0.006, _SUSHI_FAT, 6, 0.4)
    c.put(eyes(0.035, 0.07), at(0.42, 74, -0.012), pitch=tilt, yaw=8)
    # its tail and its fins
    c.put(_sushi_fin([(0.0, 0.07), (0.034, 0.0), (0.075, -0.045), (0.13, -0.11), (0.13, -0.14), (0.06, -0.125), (0.0, -0.095), (-0.06, -0.125), (-0.13, -0.14), (-0.13, -0.11), (-0.075, -0.045), (-0.034, 0.0)], 0.036, n=36, first=0), (0.24, 0.006, -0.135), yaw=-30)
    top = [(-0.075, -0.02), (-0.06, 0.04), (-0.01, 0.085), (0.055, 0.1), (0.04, 0.05), (0.07, 0.01), (0.06, -0.03)]
    c.put(_sushi_fin(top, 0.03, n=28), (0.0, 0.005, 0.232), yaw=6).put(_sushi_fin(top, 0.03, n=28), (-0.05, 0.03, -0.012), yaw=160, scale=0.8)
    return _fit(Clay().put(c, pitch=-tilt))


def sea_cucumber_maki():
    line = curve([(0.235, 0.1, -0.03), (0.17, 0.112, 0.07), (0.04, 0.12, 0.12), (-0.09, 0.122, 0.085), (-0.165, 0.128, 0.0), (-0.185, 0.15, -0.075)], 50)
    fat = np.array([(0, 0.088), (0.15, 0.11), (0.4, 0.122), (0.75, 0.118), (1, 0.108)])
    at, belt = _sushi_skin(line, fat, fat), _sushi_skin(line, fat + (0, 0.013), fat + (0, 0.013))
    c = _sushi_riced(_sushi_body(at, 24, lambda t, a: _SUSHI_RICE if a > 300 or a < 18 else "#f6ead2", 18, 0.1), 80, 1, 0.0155, -0.9)
    skin = lambda t, a: (_SUSHI_SKIN, _SUSHI_SKIN, _SUSHI_RIM)[int(a / 13) % 3]
    c.put(_sushi_body(at, 24, skin, 18, 0.45, lambda t: (22, 200), 0.009))       # the skin of a cucumber on its back
    for t in (0.2, 0.5, 0.78):
        c.put(_sushi_body(belt, [t - 0.035, t - 0.034, t + 0.034, t + 0.035], _SUSHI_NORI, 20, 0.45))
    for i in range(13):                                                          # soft thorns in three rows
        t = 0.05 + 0.07 * i
        for a in (62, 95, 130) if min(abs(t - q) for q in (0.2, 0.5, 0.78)) > 0.055 else ():
            t_ = t + 0.03 * (a == 95)
            c.tube([at(t_, a, 0.0), at(t_, a, 0.02), at(t_, a, 0.042)], [0.022, 0.0165, 0.004], ["#7cc653", "#a8e65c"], 6, 0.4)
    # its hind end shows how the roll was cut
    c.put(Clay().put(_sushi_maki(0.094, 0.03, _SUSHI_SEEDS, 0.42, 3, 26), pitch=-50), at.mid(0.0) + (0, 0.012, 0.012), yaw=-26)
    # its face is a slice of cucumber in the middle of its arms
    face = Clay().put(_sushi_cuke(0.118, 0.03, n=20))
    for i in range(11):
        a = (i + 0.5) * TAU / 11
        d = np.array([math.sin(a), 0, math.cos(a)])
        face.tube(curve([d * 0.1, d * 0.145 + (0, 0.014, 0), d * 0.178 + (0, 0.045, 0)], 5), [0.021, 0.021, 0.02, 0.018, 0.017], "#7cc653", 7, 0.4, cap=False).ball(d * 0.18 + (0, 0.05, 0), 0.022, _SUSHI_FLESH, 1, gloss=0.4)
    c.put(face, line[-1] + (0, 0.03, -0.03), pitch=-46, yaw=6)
    c.put(eyes(0.045, 0.1), line[-1] + (0.0, 0.085, -0.03), yaw=6)
    c.put(smile(0.08, _SUSHI_LINE, 0.007), line[-1] + (0.004, 0.02, -0.085), pitch=-42, yaw=6)
    return _fit(c)


def dragon_maki():
    line = curve([(0.19, 0.12, 0.22), (0.09, 0.07, 0.26), (-0.08, 0.06, 0.25), (-0.2, 0.06, 0.14), (-0.1, 0.06, 0.02), (0.08, 0.06, -0.05), (0.17, 0.058, -0.15), (0.07, 0.054, -0.25), (-0.12, 0.044, -0.25), (-0.26, 0.03, -0.17)], 80)
    r = [(0, 0.06), (0.3, 0.068), (0.7, 0.064), (0.9, 0.046), (1, 0.026)]
    at = _sushi_skin(line, r, r)
    c, kelp_ = _sushi_riced(_sushi_body(at, 34, _SUSHI_RICE, 8, 0.1), 110, 1, 0.0155), ("#1f7a3a", "#2f9a45")
    for i, (t, a, turn, size) in enumerate(((0.17, 20, 40, 0.13), (0.34, 160, 110, 0.15), (0.66, 160, -50, 0.12), (0.8, 160, 40, 0.13), (0.98, 90, 34, 0.15), (0.98, 90, -34, 0.15), (0.98, 90, 0, 0.17))):  # leaves like a leafy sea dragon's
        d = at.mid(min(1, t + 0.01)) - at.mid(max(0, t - 0.01))
        c.leaf(at(t, a, -0.012), size, size * 0.46, kelp_[i % 2], "#a3dc62", yaw=math.degrees(math.atan2(d[0], d[2])) + turn, pitch=-20, curl=0.18, wave=0.03, n=4, gloss=0.5)
    n = 19
    for i in range(n):                                                           # its scales lie over each other towards its tail
        t = 0.09 + 0.89 * i / n
        d, q = at(min(1, t + 0.01), 90) - at(max(0, t - 0.01), 90), float(np.interp(t, *np.array(r).T))
        c.put(_sushi_cuke(q * 1.14, 0.010, q * 0.5, 11), at(t, 90) + (0, 0.006, 0), yaw=math.degrees(math.atan2(d[0], d[2])), pitch=-math.degrees(math.atan2(d[1], math.hypot(d[0], d[2]))) - 14)
    # its head looks to the chef out of a mane of salmon
    head = Clay()
    for i in range(9):
        head.put(Clay().put(_two_faced(_sushi_salmon(0.175, 0.085, 0.02, i, 7)), pitch=-60), (0, -0.01, 0.02 + 0.004 * (i % 2)), roll=-128 + 32 * i)
    nose = _sushi_skin(curve([(0, 0, 0.05), (0, 0.004, 0), (0, -0.002, -0.06), (0, -0.014, -0.12), (0, -0.02, -0.165)], 24), [(0, 0.02), (0.2, 0.074), (0.42, 0.076), (0.66, 0.05), (0.92, 0.05), (1, 0.012)], [(0, 0.02), (0.2, 0.07), (0.42, 0.068), (0.66, 0.044), (0.92, 0.042), (1, 0.012)])
    head.put(_sushi_body(nose, 12, lambda t, a: _SUSHI_SALMON_LIT if 200 < a < 340 else _SUSHI_SALMON, 14, 0.5))
    head.put(eyes(0.04, 0.086), nose(0.44, 90, -0.02), pitch=-4)
    for k in (-1, 1):
        head.ball(nose(0.92, 90 - k * 34, 0.0), 0.0105, _SUSHI_LINE, 1)
        head.leaf((k * 0.045, 0.05, 0.0), 0.13, 0.06, kelp_[1], "#a3dc62", yaw=k * 26, pitch=-58, curl=0.12, n=4, gloss=0.5)
        p = nose(0.8, 90 - k * 80)
        head.tube(curve([p, p + (k * 0.04, 0.03, -0.02), p + (k * 0.08, 0.02, 0.0), p + (k * 0.1, 0.05, 0.0)], 8), np.linspace(0.0095, 0.005, 8), _SUSHI_SALMON_DARK, 6, 0.5)
    c.put(head, (0.215, 0.185, 0.2), yaw=-12, pitch=-8, scale=1.1)
    return _fit(c)


def clownfish_nigiri():
    ends = (0.24, 0.27, 0.38, 0.41), (0.52, 0.55, 0.66, 0.69), (0.83, 0.86, 0.93, 0.96)  # its bands, each with a thin dark edge

    def paint(t, a):
        return next(("#ffffff" if q[1] < t < q[2] else _SUSHI_LINE for q in ends if q[0] < t < q[3]), _SUSHI_SALMON)

    def one(i):
        """Its head to the left."""
        c = _sushi_riced(Clay().ball((0.005, 0.045, 0), (0.125, 0.047, 0.066), _SUSHI_RICE, 3, 0.03, i, 0.62, gloss=0.1), 60, i, 0.0145)
        t = np.linspace(0, 1, 20)
        at = _sushi_skin(np.stack([-0.155 + 0.29 * t, 0.115 + 0.012 * np.sin(math.pi * t), 0 * t], 1), [(0, 0), (0.04, 0.026), (0.18, 0.057), (0.4, 0.07), (0.7, 0.054), (0.88, 0.03), (1, 0.022)],
                         [(0, 0), (0.04, 0.026), (0.18, 0.055), (0.4, 0.068), (0.7, 0.056), (0.88, 0.034), (1, 0.026)])
        c.put(_sushi_body(at, [0, 0.03, 0.09, 0.17, *ends[0], *ends[1], 0.76, *ends[2], 1], paint, 12, 0.5))
        c.put(eyes(0.027, 0.054), at(0.17, 104, -0.014), yaw=34)
        c.tube(at(np.linspace(0.03, 0.16, 5), np.array([176, 186, 190, 187, 178]), 0.001), [0.002, 0.004, 0.0045, 0.004, 0.002], _SUSHI_LINE, 5, 0.4)
        fin_ = lambda pts, h=0.014, n=18: _sushi_fin(pts, h, ray=_SUSHI_SALMON_LIT, edge=_SUSHI_LINE, every=3, n=n)
        tail = fin_([(0, 0.02), (0.02, 0.03), (0.075, 0.05), (0.085, 0.0), (0.075, -0.05), (0.02, -0.03), (0, -0.02)], 0.02)
        c.put(Clay().put(tail, pitch=-60).put(tail, pitch=120), (0.13, 0.115, 0))
        c.put(Clay().put(fin_([(-0.06, -0.01), (-0.04, 0.03), (0.0, 0.042), (0.05, 0.03), (0.06, -0.01)], n=14), pitch=-90), (0.01, 0.185, 0.008))
        return c.put(fin_([(0, 0.02), (0.05, 0.03), (0.07, 0.0), (0.05, -0.03), (0, -0.02)], n=14), (-0.03, 0.1, -0.062), yaw=50, roll=-10)
    return _fit(lay(Clay(), (one(0), 0.03, 0.17, -14), (one(1), -0.07, 0.0, -10), (one(2), 0.05, -0.17, -14)))


def lobster_nigiri():
    c = _sushi_riced(Clay().ball((0, 0.055, -0.03), (0.135, 0.057, 0.2), _SUSHI_RICE, 3, 0.03, 1, 0.6, gloss=0.1), 150, 1, 0.016)
    # its tail is a prawn's, in rings, and ends over the edge of the rice
    wide = np.array([(0, 0), (0.06, 0.03), (0.2, 0.06), (0.42, 0.072), (0.45, 0.066), (0.8, 0.052), (1, 0.036)])
    at = _sushi_skin(curve([(0, 0.125, 0.17), (0, 0.142, 0.08), (0, 0.145, 0.0), (0, 0.142, -0.1), (0, 0.12, -0.18), (0, 0.075, -0.235)], 40), wide, wide * (1, 0.8))
    rings = np.linspace(0.44, 1, 11)
    c.put(_sushi_body(at, [0, 0.05, 0.12, 0.22, 0.32, 0.4, *rings], lambda t, a: _SUSHI_PRAWN_TAIL if t < 0.44 else (_SUSHI_PRAWN_PALE, _SUSHI_PRAWN)[int((t - 0.44) / 0.056) % 2], 14, 0.7))
    c.put(_sushi_tail_fan(0.125, h=0.022), (0, 0.062, -0.225), yaw=180, pitch=20)
    for k in (-1, 1):
        c.tube(curve([(k * 0.045, 0.13, 0.12), (k * 0.11, 0.14, 0.12), (k * 0.155, 0.12, 0.17)], 6), [0.019, 0.017, 0.016, 0.016, 0.017, 0.018], _SUSHI_PRAWN_TAIL, 8, 0.6)
        c.put(claw(0.13, _SUSHI_PRAWN_TAIL, k), (k * 0.16, 0.085, 0.165), yaw=k * 4)
        c.tube(curve([(k * 0.02, 0.135, 0.15), (k * 0.05, 0.19, 0.25), (k * 0.16, 0.2, 0.33), (k * 0.27, 0.16, 0.25), (k * 0.31, 0.1, 0.1)], 14), np.linspace(0.0095, 0.005, 14), _SUSHI_PRAWN, 5, 0.5)
        for i in range(3):
            z = 0.075 - 0.05 * i
            c.tube(curve([(k * 0.05, 0.12, z), (k * 0.11, 0.142, z - 0.015), (k * 0.165, 0.07, z - 0.03)], 6), [0.011, 0.011, 0.01, 0.009, 0.007, 0.003], _SUSHI_PRAWN, 6, 0.5)
    c.put(eyes(0.028, 0.072), (0, 0.155, 0.12))
    return _fit(c)


def orca_onigiri():
    """It lies on its far side and leans back, so that its whole flank is seen. Its head to the right."""
    tilt, c = 14, Clay()
    at = _sushi_skin(curve([(0.27, 0.14, 0.13), (0.17, 0.13, 0.12), (0.05, 0.125, 0.065), (-0.06, 0.12, -0.045), (-0.13, 0.12, -0.19)], 40), [(0, 0), (0.05, 0.07), (0.2, 0.128), (0.45, 0.14), (0.72, 0.085), (0.9, 0.038), (1, 0.03)],
                     [(0, 0), (0.05, 0.09), (0.2, 0.155), (0.45, 0.17), (0.72, 0.105), (0.9, 0.05), (1, 0.038)], (0, 0, 1))
    near = lambda t: float(np.interp(t, [0, 0.08, 0.2, 0.32, 0.46, 0.6, 0.76, 0.9, 1], [6, 6, -6, -16, -22, 12, -24, -65, -85]))
    side = lambda a: (a + 180) % 360 - 180
    c.put(_sushi_body(at, 24, lambda t, a: _SUSHI_NORI if not -130 < side(a) < near(t) + 14 else _SUSHI_RICE if t > 0.05 and side(a) < near(t) - 5 else "#f6ead2", 20, 0.15))
    _sushi_riced(c, 120, 2, 0.0165)
    c.put(_sushi_body(at, 24, _SUSHI_NORI, 12, 0.45, lambda t: (near(t), 200), 0.009))
    c.ball(at(0.41, 40, 0.0), (0.074, 0.016, 0.04), "#fffaf0", 2, yaw=-26, pitch=-40, roll=6, gloss=0.2)
    c.put(eyes(0.042, 0.08), at(0.2, 34, -0.014), pitch=tilt, yaw=-8)
    c.tube(at(np.linspace(0.03, 0.25, 9), -8 - 22 * np.sin(np.linspace(0, math.pi, 9)), 0.004), [0.002, 0.006, 0.0075, 0.0075, 0.0075, 0.0075, 0.0075, 0.006, 0.002], _SUSHI_LINE, 6, 0.4)
    black = lambda pts, h, n=26: _sushi_fin(pts, h, _SUSHI_NORI, _SUSHI_NORI, _SUSHI_NORI_LIT, n=n)
    c.put(black([(0.075, -0.03), (0.045, 0.06), (-0.02, 0.14), (-0.06, 0.155), (-0.055, 0.08), (-0.08, -0.03)], 0.05), at(0.47, 90) * (1, 0, 1) + (0, 0.1, -0.014), yaw=22)
    c.put(black([(0.05, 0.02), (0.055, -0.06), (-0.01, -0.14), (-0.045, -0.135), (-0.055, -0.06), (-0.045, 0.02)], 0.036), at(0.4, -58, -0.01), yaw=24, pitch=20)
    tail = at.mid(1.0) - at.mid(0.9)
    whale = [(0.034, -0.03), (0.038, 0.02), (0.1, 0.04), (0.165, 0.035), (0.125, 0.095), (0.045, 0.11), (0, 0.08)]
    c.put(black(whale + [(-x, z) for x, z in whale[-2::-1]], 0.04, 36), at.mid(0.97) * (1, 0, 1) + (0, 0.1, 0), yaw=math.degrees(math.atan2(tail[0], tail[2])))
    return _fit(Clay().put(c, pitch=-tilt))


def anemone_gunkan():
    """One large one: its arms are sticks of carrot that sway in the current."""
    c, h = Clay(), 0.155
    c.lathe([(0.162, 0), (0.168, h * 0.3), (0.175, h * 0.7), (0.18, h), (0.166, h * 1.02), (0.162, h * 0.9)], _SUSHI_NORI, 30, gloss=0.45, squash=0.88)
    c.lathe([(0.172, h * 0.97), (0.188, h * 1.03), (0.187, h * 1.1), (0.168, h * 1.18), (0.09, h * 1.25), (0, h * 1.28)], _SUSHI_RICE, 30, gloss=0.1, squash=0.88)
    _sushi_riced(c, 90, 2, 0.0175, 0.0)
    rings = (5, 18, ((0.02, 0), (0.035, 0.05), (0.06, 0.085), (0.07, 0.12))), (8, 0, ((0.07, 0), (0.095, 0.045), (0.15, 0.065), (0.17, 0.105))), (11, 90, ((0.12, 0), (0.17, 0.03), (0.25, 0.03), (0.295, 0.07)))  # how many, from which angle, their way: outwards and up
    for n, turn, way in rings:
        for i in range(n):
            a = math.radians(turn + (i + 0.5 * (n == 11)) * 360 / n)
            front = max(0.0, -math.sin(a)) ** 2                                  # those above its face stand up more
            path = curve([(math.cos(a) * q + 0.03 * k ** 2 / 9, h * 1.06 + y * (1 + 0.35 * front), math.sin(a) * q * (0.94 - 0.24 * front)) for k, (q, y) in enumerate(way)], 8)
            c.tube(path, np.interp(np.linspace(0, 1, 8), [0, 0.3, 1], [0.025, 0.028, 0.019]), [_SUSHI_CARROT_DARK] + [_SUSHI_CARROT] * 7, 7, 0.5, cap=False).ball(path[-1], 0.0255, _SUSHI_CARROT_LIT, 1, gloss=0.6)
    c.put(eyes(0.049, 0.108), (0, 0.092, -0.16))
    return _fit(c.put(smile(0.076, _SUSHI_CARROT_LIT, 0.007), (0, 0.056, -0.155), pitch=-72))


def sea_serpent_roll():
    lean, c, front = 24, Clay(), (0, 0, -1)                                       # 0 degrees is the outer side of its bends, 90 the side to the chef
    band = lambda n: lambda t, a: _SUSHI_RICE if int(t * n) % 5 == 4 else _SUSHI_NORI

    def arch(points, r, n, fins, k=12):
        at = _sushi_skin(curve(points, 40), r, r, front)
        c.put(_sushi_body(at, n, band(n), k, 0.45))
        for t in fins:
            c.put(_sushi_cuke(0.05, 0.018), at(t, 0, -0.004) + (0, 0, 0.004), pitch=-90)
        return at
    arch([(-0.04, -0.03, 0.05), (-0.035, 0.1, 0.05), (0.06, 0.205, 0.04), (0.155, 0.1, 0.03), (0.16, -0.03, 0.03)], 0.058, 25, (0.26, 0.4, 0.54, 0.68))
    arch([(0.23, -0.06, -0.05), (0.235, 0.05, -0.05), (0.305, 0.125, -0.06), (0.375, 0.05, -0.07), (0.38, -0.06, -0.07)], 0.05, 20, (0.32, 0.5, 0.68))
    arch([(-0.195, -0.05, 0.06), (-0.21, 0.07, 0.07), (-0.195, 0.17, 0.09), (-0.205, 0.25, 0.08)], 0.056, 15, (0.32, 0.55))
    # its head, towards the chef; its crest are the tails of prawns
    head = Clay()
    at = _sushi_skin(curve([(0, 0.0, 0.07), (0, 0.006, 0.0), (0, -0.006, -0.08), (0, -0.02, -0.15)], 24), [(0, 0.02), (0.2, 0.066), (0.42, 0.072), (0.68, 0.056), (0.88, 0.06), (1, 0.012)], [(0, 0.02), (0.2, 0.062), (0.42, 0.066), (0.68, 0.046), (0.88, 0.046), (1, 0.012)])
    head.put(_sushi_body(at, 14, lambda t, a: _SUSHI_RICE if t > 0.4 and (a > 338 or a < 20 or 160 < a < 360) else _SUSHI_NORI, 18, 0.45))
    for k in (-1, 1):
        head.tube(at(np.linspace(0.42, 0.99, 8), 90 - k * 72, 0.001), 0.0045, _SUSHI_LINE, 5, 0.3).ball(at(0.9, 90 - 34 * k, 0.0), 0.01, _SUSHI_NORI_LIT, 1)
    c.put(Clay().put(head, scale=1.12), (-0.215, 0.27, 0.05), yaw=42, pitch=-14)
    c.put(eyes(0.042, 0.084), (-0.203, 0.318, 0.03), yaw=20, pitch=-lean)
    for i, turn in enumerate((-38, 34, 0)):
        c.put(Clay().put(_two_faced(_sushi_prawn([(0, 0, 0), (0, 0, 0.03), (0, 0, 0.065)], 0.026, 0.1, 5)), pitch=-86), (-0.19, 0.315, 0.06 - 0.004 * i), roll=turn - 8)
    # its tail ends in the cut of the roll
    at = arch([(0.445, -0.08, -0.14), (0.45, 0.0, -0.145), (0.475, 0.08, -0.16)], 0.044, 5, ())
    c.put(Clay().put(_sushi_maki(0.047, 0.012, _SUSHI_PRAWN, 0.45, 5, 14), pitch=-60), at.mid(1.0), yaw=-10)
    _sushi_riced(c, 70, 3, 0.0125)
    return _fit(Clay().put(c, pitch=lean))


def parrotfish_roll():
    """Seen from its side, its mouth to the left."""
    tilt, r, h, c = 30, 0.2, 0.1, Clay()
    # what sticks out of the roll: the tail is a prawn, the fins are salmon
    c.put(_sushi_prawn(curve([(0.13, 0.05, -0.01), (0.2, 0.052, -0.005), (0.28, 0.052, 0.01)], 10), 0.058, 0.155, 6), (0, 0, 0))
    top = [(0.0, -0.05)] + [((0.17 + 0.075 * q) * math.sin(a), (0.17 + 0.075 * q) * math.cos(a) - 0.14) for a, q in zip(np.radians(np.linspace(-46, 60, 11)), [0.4, 0.8, 0.6, 1.0, 0.7, 1.15, 0.8, 1.25, 0.85, 1.2, 0.5])]
    c.put(_sushi_fin(top, 0.05, n=36, every=6, root=(0, 0.0)), (0, 0.025, 0.14))
    low = [(-0.05, 0.05), (0.06, 0.05), (0.075, -0.02), (0.085, -0.075), (0.03, -0.055), (-0.02, -0.04)]
    c.put(_sushi_fin(low, 0.045, n=24, every=4, root=(0, 0.03)), (0.035, 0.025, -0.175))
    c.lathe([(r * 0.97, 0), (r, h * 0.12), (r, h * 0.9), (r * 0.98, h), (r * 0.9, h), (r * 0.89, h * 0.9)], _SUSHI_NORI, 32, gloss=0.35)
    c.lathe([(r * 0.91, h * 0.94), (r * 0.8, h * 1.08), (r * 0.4, h * 1.14), (0, h * 1.16)], _SUSHI_RICE, 32, gloss=0.1)
    _sushi_riced(c, 110, 4, 0.0165)
    y = h * 1.16
    for x, bow, wide in ((0.062, 0.03, 0.022), (0.128, 0.03, 0.017)):           # bands of salmon behind its gills
        z = np.linspace(-1, 1, 11) * (math.sqrt(0.172 ** 2 - x * x) + 0.004)
        top = np.interp(np.hypot(x - bow * (z / 0.17) ** 2, z), [0, 0.08, 0.16, 0.182], [h * 1.16, h * 1.14, h * 1.08, h * 0.94])
        c.tube(np.stack([x - bow * (z / 0.17) ** 2, top - wide * 0.5, z], 1), wide * np.sqrt(np.maximum(0.12, 1 - np.linspace(-1, 1, 11) ** 6)), [_SUSHI_SALMON, _SUSHI_SALMON, _SUSHI_FAT] * 4, 8, 0.4)
    # its lips
    for s, k in ((1, 1.0), (-1, 0.9)):
        at = _sushi_skin(curve([(-0.13, y - 0.01, -0.036 + s * 0.014), (-0.18, y, -0.036 + s * 0.026 * k), (-0.228, y - 0.012, -0.036 + s * 0.034 * k), (-0.258, y - 0.032, -0.036 + s * 0.022 * k)], 14), *[[(0, 0.004), (0.15, 0.026 * k), (0.5, 0.043 * k), (0.8, 0.036 * k), (0.95, 0.02 * k), (1, 0.004)]] * 2)
        c.put(_sushi_body(at, [0, 0.1, 0.22, 0.38, 0.43, 0.58, 0.63, 0.78, 0.83, 0.92, 1], lambda t, a: _SUSHI_FAT if 0.38 < t < 0.43 or 0.58 < t < 0.63 or 0.78 < t < 0.83 else _SUSHI_SALMON, 12, 0.6))
    c.put(eyes(0.05, 0.1), (-0.072, y - 0.012, 0.08), pitch=tilt)
    c.put(_sushi_prawn(curve([(-0.01, y + 0.002, -0.05), (0.03, y + 0.02, -0.07), (0.065, y + 0.024, -0.1)], 8), 0.032, 0.095, 6), (0, 0, 0))
    return _fit(Clay().put(c, pitch=-tilt))


def turtle_rice():
    c, r, h = Clay(), 0.2, 0.165
    c.lathe([(r, 0.02), (r * 0.99, h * 0.35), (r * 0.88, h * 0.62), (r * 0.66, h * 0.85), (r * 0.35, h * 0.97), (0, h)], _SUSHI_RICE, 28, gloss=0.1)
    _sushi_riced(c, 120, 5, 0.017)
    c.tube([(r * 1.01 * math.cos(a), 0.024, r * 1.01 * math.sin(a)) for a in np.linspace(0, TAU, 29)], 0.024, [(_SUSHI_SKIN, _SUSHI_RIM)[i % 2] for i in range(29)], 8, 0.4, cap=False)
    c.put(_sushi_cuke(0.078, 0.017), (0, h + 0.004, -0.016), pitch=-10)
    for i in range(6):
        a = (i + 0.5) * TAU / 6
        c.put(Clay().put(_sushi_cuke(0.072, 0.017), pitch=46), (0.156 * math.sin(a), h * 0.69, 0.156 * math.cos(a)), yaw=math.degrees(a))
    c.put(flippers(r * 0.9, _SUSHI_CARROT, _SUSHI_CARROT_LIT, head=False), yaw=180)
    c.ball((0, 0.05, -0.2), (0.05, 0.036, 0.05), _SUSHI_CARROT, 2, gloss=0.45).ball((0, 0.088, -0.258), (0.08, 0.068, 0.072), _SUSHI_CARROT, 3, gloss=0.45)
    c.put(eyes(0.037, 0.084), (0, 0.116, -0.275)).put(smile(0.058, _SUSHI_LINE, 0.005), (0, 0.1, -0.33), pitch=-42)
    return Clay().put(_fit(c), yaw=22)


def poke_lagoon():
    c, h = Clay(), 0.15
    if food.DISHES:
        wave = lambda a, q, y: (q, y + 0.011 * math.sin(8 * a) * max(0.0, (y - 0.1) / 0.05))
        c.lathe([(0, 0), (0.15, 0), (0.17, 0.018), (0.265, 0.06), (0.318, 0.118), (0.332, h), (0.328, h + 0.013), (0.308, h + 0.011), (0.298, h - 0.006), (0.288, 0.118), (0.275, 0.1)], ["#0f8fa8", "#0f8fa8", "#14a5bb", "#1cb8c9", "#1cb8c9", "#1cb8c9", "#23c3d2", "#1cb8c9", "#1cb8c9", "#f4fffd"], 48, gloss=0.6, wobble=wave)
    c.lathe([(0.29, 0.108), (0.25, 0.112), (0.16, 0.113), (0, 0.113)], ["#a6f0e6", "#4fd6d8", "#2fc3d4"], 36, gloss=0.9)
    sand = Clay().ball((-0.055, 0.1, 0.085), (0.2, 0.075, 0.15), _SUSHI_RICE, 3, 0.05, 3, gloss=0.1)
    c.put(_sushi_riced(sand, 120, 3, 0.0165, 0.2))
    for i, (x, y, z, yaw) in enumerate(((0.17, 0.14, 0.03, 20), (0.2, 0.135, -0.05, -25), (0.115, 0.14, -0.04, 50), (0.15, 0.195, -0.005, -8), (0.24, 0.13, 0.03, 65))):
        cube = Clay().ball((0, 0, 0), 0.04, _SUSHI_SALMON, 2, 0.03, i, 0.35, gloss=0.5)
        for k in (-0.45, 0.1, 0.62):
            cube.tube([(-0.037, 0.034, k * 0.04 - 0.008), (0, 0.0425, k * 0.04 + 0.004), (0.037, 0.034, k * 0.04 - 0.008)], 0.0034, _SUSHI_FAT, 4, 0.3)
        c.put(cube, (x, y, z), yaw=yaw, pitch=-12)
    for x, z, r in ((-0.2, -0.085, 0.058), (-0.095, -0.1, 0.062), (0.015, -0.105, 0.06), (-0.14, -0.175, 0.064), (-0.02, -0.19, 0.068), (0.1, -0.175, 0.064)):
        c.put(Clay().put(_sushi_cuke(r, 0.02, n=10, half=True), pitch=-68), (x, 0.1, z), yaw=8 * (-1) ** round(100 * x))
    c.put(star(0.08, _SUSHI_CARROT, _SUSHI_CARROT_LIT, 0.034), (-0.14, 0.165, 0.045), yaw=14, pitch=-28)
    # a palm: its trunk is a stick of carrot, its leaves are cucumber skin
    path = curve([(0.0, 0.14, 0.1), (0.012, 0.22, 0.11), (0.05, 0.315, 0.115)], 9)
    c.tube(path, np.linspace(0.021, 0.015, 9), [(_SUSHI_CARROT, _SUSHI_CARROT_DARK)[i % 2] for i in range(9)], 8, 0.4)
    for i in range(7):
        c.leaf(path[-1], 0.125, 0.05, (_SUSHI_SKIN, _SUSHI_RIM)[i % 2], _SUSHI_FLESH, yaw=i * 360 / 7 + 14, pitch=-14, curl=0.24, n=5, gloss=0.5)
    return _fit(c)


def sashimi_shell():
    c = Clay()
    if food.DISHES:                                                              # an open scallop, its hinge to the chef
        a, ribs = np.linspace(-1.16, 1.16, 55), 9
        v, up = np.array([0, 0.12, 0.3, 0.5, 0.7, 0.86, 0.97, 1.0, 0.99]), np.array([0.03, 0.012, 0.004, 0.012, 0.045, 0.092, 0.13, 0.135, 0.12])
        pts = np.array([[(math.sin(b) * q * (r + 0.02 * w * q), y + 0.013 * w * q * (j < 8), math.cos(b) * q * (r + 0.02 * w * q)) for j, (q, y) in enumerate(zip(v, up))]
                        for b, r, w in zip(a, 0.6 * (1 - 0.27 * (a / 1.16) ** 2), np.cos(a / 1.16 * math.pi * ribs))])
        c.grid(pts, [[rgb(("#efe6ff", "#c3aef5", "#a184e6", "#a184e6", "#c3aef5", "#efe6ff")[i % 6])] * 8 for i in range(54)], 0.5)
        for k in (-1, 1):
            c.ball((k * 0.06, 0.035, -0.005), (0.078, 0.03, 0.05), "#a184e6", 2, box=0.6, gloss=0.6)
    c.put(_sushi_riced(Clay().ball((0, 0.03, 0.235), (0.315, 0.085, 0.215), _SUSHI_RICE, 3, 0.04, 2, gloss=0.1), 190, 2, 0.0175))
    for b in (-52, 0, 52):
        d = np.array([math.sin(math.radians(b)), 0, math.cos(math.radians(b))])
        c.put(_sushi_prawn(curve([d * 0.12 + (0, 0.08, 0), d * 0.2 + (0, 0.115, 0), d * 0.27 + (0, 0.12, 0)], 8), 0.052, 0.13, 7), (0, 0, 0.22 - 0.02 * (b != 0)))
    c.put(_sushi_rose(0.13, 0.12), (0, 0.095, 0.225))
    for i, x in enumerate((-0.15, 0.15, -0.08, 0.08, 0.0)):
        c.put(Clay().put(_sushi_cuke(0.07, 0.016), pitch=-30), (1.45 * x, 0.075 + 0.009 * (i // 2), 0.045 - 0.012 * (i // 2) + 3 * x * x), yaw=-x * 160)
    return _fit(Clay().put(c, pitch=-16))


def kelp_salad():
    c = Clay()

    def blade(x, z, tip, h, w, tone, seed):
        """A ribbon of kelp that stands up, wavy at its edges, its face to the chef."""
        t = np.linspace(0, 1, 15)
        mid = curve([(x, 0, z), (x + (tip - x) * 0.2 + 0.028 * math.sin(seed), h * 0.35, z + 0.03), (x + (tip - x) * 0.6 - 0.036 * math.sin(seed), h * 0.72, z + 0.07), (tip, h, z + 0.11)], 15)
        half = w / 2 * np.interp(t, [0, 0.2, 0.55, 0.85, 1], [0.5, 0.85, 1, 0.8, 0.05])
        across, wave = (-1, -0.55, -0.12, 0.12, 0.55, 1), np.sin(25 * t + seed)
        pts = [[p + (q * b * (1 + 0.13 * v * abs(q)), 0.02 * v * q * abs(q), 0.02 * v * q * abs(q) - 0.012 * abs(q)) for p, b, v in zip(mid, half, wave)] for q in across]
        nor = np.array([[(0.5 * q, 0.5 + 0.45 * v * q, -0.8) for v in wave] for q in across])
        nor /= np.linalg.norm(nor, axis=2, keepdims=True)
        colours = [[rgb("#a3dc62" if i == 2 else tone if i in (1, 3) else mix(tone, "#0f4a24", 0.22)) for _ in range(14)] for i in range(5)]
        return Clay().grid(pts, colours, 0.6, normals=nor).grid(pts, colours, 0.6, normals=-nor)  # from behind too: a plate turns with its chef
    dark, green, light = "#1f7a3a", "#2f9a45", "#4cb84c"
    for i, (x, z, tip, h, w, tone) in enumerate(((-0.14, 0.1, -0.31, 0.24, 0.085, dark), (-0.09, 0.11, -0.2, 0.31, 0.09, green), (-0.035, 0.12, -0.09, 0.35, 0.09, dark), (0.03, 0.11, 0.03, 0.33, 0.09, light), (0.09, 0.12, 0.15, 0.35, 0.09, dark), (0.14, 0.1, 0.28, 0.27, 0.085, green),
                                                 (-0.1, 0.01, -0.27, 0.15, 0.07, light), (-0.02, 0.02, -0.11, 0.21, 0.075, green), (0.05, 0.0, 0.11, 0.19, 0.075, light), (0.12, 0.02, 0.25, 0.15, 0.07, dark))):
        c.put(blade(x, z, tip, h, w, tone, i * 1.9))
    c.put(_sushi_riced(Clay().ball((0, 0.0, 0.01), (0.255, 0.115, 0.125), _SUSHI_RICE, 3, 0.05, 4, gloss=0.1), 150, 4, 0.0175))
    for i, (x, z) in enumerate(((-0.2, 0.0), (-0.15, -0.07), (-0.075, -0.105), (0.01, -0.115), (0.09, -0.1), (0.165, -0.06), (0.21, 0.015))):
        c.put(Clay().put(_sushi_cuke(0.058, 0.014), pitch=-24), (x, 0.02 + 0.007 * (i % 2), z - 0.03), yaw=x * 60)
    for x, y, z, turn, size in ((-0.15, 0.17, 0.02, -14, 0.13), (0.15, 0.2, 0.04, 12, 0.13), (0.005, 0.12, -0.06, 8, 0.12)):
        c.put(Clay().put(_sushi_carrot_fish(size), pitch=-48), (x, y, z), roll=turn)
    return _fit(c)


# ---- 3 from the griddle: eggs, bacon, sausages... all with brown marks
_curve_through = lambda points, n=6, closed=False: curve(points, n * (len(points) - 1 + closed) + (not closed), closed)  # n points for each piece of the way


# -- parts of area 3


def _long_body(path, r, colour, side=None, flat=1.0, n=10, gloss=0.5, twist=0.0):
    """A body along path. r: half its width at each point, flat: its height as a share of that, side: where its right side looks if it doesn't lie on the ground.
    colour: one, or colour(i, a) between the points i and i + 1, a degrees round it (0 right, 90 on top); twist: how many degrees that is turned at each point."""
    path, n = np.asarray(path, float), fewer(n)
    t = np.gradient(path, axis=0)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    s = np.cross((0, 1, 0), t) if side is None else np.broadcast_to(np.asarray(side, float), path.shape)
    s = s / np.linalg.norm(s, axis=1, keepdims=True)
    a = np.linspace(TAU, 0, n, endpoint=False)[:, None, None] + np.radians(np.broadcast_to(twist, len(path)))[None, :, None]
    pts = path + np.broadcast_to(np.asarray(r, float), len(path))[:, None] * (np.cos(a) * s + flat * np.sin(a) * np.cross(t, s))
    if callable(colour):
        colour = [[rgb(colour(i, 360 - (j + 0.5) * 360 / n)) for i in range(len(path) - 1)] for j in range(n)]
    return Clay().grid(pts, colour, gloss, wrap_u=True)


def _thick_slice(outline, h, bands, gloss=0.35, bulge=0.12):
    """A thick slice of something with a round edge. outline: a closed line of (x, z) round (0, 0); bands: its colours from the foot over the edge to the middle, six or fewer (the last goes on)."""
    line = np.asarray(outline, float)
    if (np.roll(line[:, 1], -1) * line[:, 0] - np.roll(line[:, 0], -1) * line[:, 1]).sum() < 0:
        line = line[::-1]
    pts = [[(x * f, h * y, z * f) for f, y in ((0.92, 0), (1.0, 0.3), (1.0, 0.68), (0.94, 0.94), (0.8, 1.0), (0.45, 1 + bulge * 0.7), (0, 1 + bulge))] for x, z in line]
    bands = [*bands] + [bands[-1]] * (6 - len(bands))
    return Clay().grid(pts, np.tile([rgb(q) for q in bands], (len(line), 1, 1)), gloss, wrap_u=True)


def _thick_slice_top(outline, h, bulge=0.12):
    """How high that slab is at (x, z)."""
    line = np.asarray(outline, float)
    a, r = np.arctan2(line[:, 1], line[:, 0]), np.hypot(line[:, 0], line[:, 1])
    return lambda x, z: h * (1 + np.interp(math.hypot(x, z) / np.interp(math.atan2(z, x), a, r, period=TAU), (0, 0.45, 0.8, 0.94, 1), (bulge, bulge * 0.7, 0, -0.06, -0.32)))


def _grill_marks(top, *lines, colour="#4a1f12", r=0.007):
    """The brown bars where something lay on the griddle. top(x, z): how high it is there. lines: (x, z, x, z) from and to."""
    c, n = Clay(), 4 if clay.LOD else 7
    for x0, z0, x1, z1 in lines:
        at = [(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t) for t in np.linspace(0, 1, n)]
        c.tube([(x, top(x, z), z) for x, z in at], [r * 0.45] + [r] * (n - 2) + [r * 0.45], colour, 4 if clay.LOD else 5, 0.25)
    return c


def _crumbs(spots, size, colours, seed=0, gloss=0.3, n=5):
    """A low bump with n corners at each of spots [(point, normal)]: coarse meat, toasted patches, freckles. size: half its length, half its width, its height."""
    c, rnd, (ln, w, h) = Clay(), random.Random(seed), size
    for p, up in spots:
        p, up = np.asarray(p, float), np.asarray(up, float) / np.linalg.norm(up)
        d = np.cross(up, [rnd.gauss(0, 1) for _ in range(3)])
        d /= np.linalg.norm(d)
        q = [(d * math.cos(a), np.cross(up, d) * math.sin(a)) for a in np.linspace(0, TAU, n, endpoint=False)]
        k = rnd.uniform(0.7, 1.25)
        rim, m = [p + (x * ln + y * w) * k for x, y in q], [(x + y + up) / 2 ** 0.5 for x, y in q]
        c.add([(p + up * h, rim[i], rim[i - 1]) for i in range(n)], [(up, m[i], m[i - 1]) for i in range(n)], rnd.choice(colours), gloss)
    return c


def _minced(outline, h, seed=0, n=70, side="#6b2f1c", top="#9c4c28"):
    """Minced meat pressed into a shape and grilled."""
    rnd, line, high = random.Random(seed), np.asarray(outline, float), _thick_slice_top(outline, h)
    c, spots = _thick_slice(line, h, (side, side, mix(side, top, 0.5), top), 0.4), []
    for _ in range(n):
        (x, z), f = rnd.choice(line), rnd.random() ** 0.5 * 0.97
        spots.append(((x * f, high(x * f, z * f) - 0.001, z * f), (x * f ** 6 * 4, 1, z * f ** 6 * 4)))
    return c.put(_crumbs(spots, (0.017, 0.012, 0.0055), ["#7d3a1f", "#b8653a", "#8a4324", "#c97f50"], seed))


def _on_plate(c):
    """Without what would stick through the plate."""
    p, n, col, g = c.arrays()
    keep, out = (p[..., 1] > 0).any(1), Clay()
    p = p[keep]
    p[..., 1] = np.maximum(p[..., 1], 0)
    out.p, out.n, out.c, out.g = [p], [n[keep]], [col[keep]], [g[keep]]
    return out


def _on_ball(c, part, at, r, turn, up, off=0.0):
    """Lay a part on an ellipsoid (at, r) as if it were the ground: turn degrees to the right of the side that looks at the chef, up degrees above the horizon."""
    a, b = math.radians(turn), math.radians(up)
    n = np.array([math.sin(a) * math.cos(b), math.sin(b), -math.cos(a) * math.cos(b)])
    return c.put(part, np.asarray(at) + n * r + n * off, yaw=-turn, pitch=up - 90)


def _tooth(at, to, r=0.016, colour="#ffd23c"):
    """A pointed bit from at to to."""
    at, to = np.asarray(at, float), np.asarray(to, float)
    return Clay().tube([at, at + (to - at) * 0.55, to], [r, r * 0.72, r * 0.08], colour, 5, 0.5)


def _sunny_egg(r=0.15, seed=0, yolk=0.06, at=(0.0, 0.0), rays=0):
    """A fried egg with a crisp brown rim. yolk: its size, at: where it lies, rays: so many tongues has the white, like a sun."""
    k = [random.Random(seed).uniform(0, TAU) for _ in range(3)]
    far = lambda a: 1 + (0.1 * math.cos(rays * a) if rays else 0.08 * math.sin(3 * a + k[0]) + 0.05 * math.sin(5 * a + k[1])) + 0.012 * math.sin(17 * a + k[2])
    c = Clay().lathe([(r, 0), (r * 1.01, 0.010), (r * 0.93, 0.018), (r * 0.86, 0.019), (r * 0.45, 0.024), (0, 0.026)], ["#a8561a", "#d98f35", "#ffe9bd", "#ffffff", "#ffffff"], 44 if clay.LOD else 66, gloss=0.6,
                     wobble=lambda a, q, y: (q * (1 + (far(a) - 1) * min(1, q / r)), y))
    return _on_plate(c.ball((at[0], 0.022, at[1]), (yolk, yolk * 0.72, yolk), "#ffa514", 3, gloss=1.0))


def _rasher(path, side=None, w=0.1, seed=0, thick=0.008):
    """A rasher of bacon along path, w wide (one width or one for each point). side: the way its width runs, one for the whole or one for each point; if none is given it lies flat."""
    path = np.asarray(path, float)
    side = np.cross((0, 1, 0), np.gradient(path, axis=0)) if side is None else np.broadcast_to(np.asarray(side, float), path.shape)
    side, t = side / np.linalg.norm(side, axis=1, keepdims=True), np.linspace(0, 1, len(path))
    pts = np.stack([path + side * (w * (v + 0.045 * np.sin(8 * t + seed + 4 * v)))[:, None] for v in (-0.5, -0.33, -0.06, 0.08, 0.37, 0.5)])
    up = np.cross(np.gradient(pts, axis=1), np.gradient(pts, axis=0))
    up /= np.maximum(np.linalg.norm(up, axis=2, keepdims=True), 1e-9)
    lanes = np.repeat(np.array([rgb(q) for q in ("#ffdcb2", "#cf3a26", "#ffe6c6", "#c2301f", "#ffd6a6")])[:, None], len(path) - 1, axis=1)
    c = Clay()
    for s in (-1, 1):
        c.grid(pts + s * up * thick / 2, lanes, 0.5, normals=s * up)
        e = 0 if s < 0 else -1
        c.grid(np.stack([pts[e] + up[e] * thick / 2, pts[e] - up[e] * thick / 2]), "#d98a4e", 0.3, normals=np.stack([side * s, side * s]))
    return c


def _onion_ring(r=0.05, h=0.022, thick=0.26, skin="#a8529c", flesh="#fff2fb"):
    """One ring of a red onion."""
    q = 1 - thick
    return Clay().lathe([(r * 0.96, 0), (r, h * 0.5), (r * 0.95, h), (r * (q + 0.06), h), (r * q, h * 0.5), (r * (q + 0.05), 0)], [skin, skin, flesh, flesh, mix(flesh, skin, 0.35)], fewer(24), gloss=0.5)


def _onion_petal(length=0.12, w=0.05, lift=0.4, skin="#a8529c", flesh="#fff2fb"):
    """One leaf of an onion along +z, hollow side up, its tip lifted."""
    t = np.linspace(0, 1, 5 if clay.LOD else 8)
    half = w / 2 * np.sin(np.pi * (0.16 + 0.8 * t)) ** 0.6
    half[-1] *= 0.35
    up = np.array([[(x * q, length * lift * v ** 2.2 + 0.6 * q * x * x, length * v) for v, q in zip(t, half)] for x in (-1, -0.7, 0, 0.7, 1)])
    n = np.cross(np.gradient(up, axis=1), np.gradient(up, axis=0))
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    n = np.where(n[..., 1:2] < 0, -n, n)
    lanes = [[rgb(flesh if 0 < j < 3 else mix(flesh, skin, 0.7))] * (len(t) - 1) for j in range(4)]
    return Clay().grid(up, lanes, 0.5, normals=n).grid(up - n * w * 0.11, skin, 0.5, normals=-n)


# -- 1: octopuses cut out of sausages
def _sausage_octopus(r=0.055, up=(), colour="#dc3f28"):
    """A sausage that stands on its cut end: the lower half is slit into eight arms, which curl in the heat. up: the arms it throws up, counted from the right side over the back."""
    c = Clay().lathe([(r * q, r * y) for q, y in ((0.9, 0.5), (0.96, 0.95), (1.14, 1.55), (1.24, 2.3), (1.1, 2.98), (0.7, 3.45), (0, 3.65))], colour, fewer(20), gloss=0.8)
    for i in range(8):
        a = (i + 0.5) * TAU / 8
        way = ((0.6, 1.0), (1.15, 0.9), (1.7, 1.25), (2.0, 1.95), (1.85, 2.5), (1.5, 2.55)) if i in up else ((0.5, 1.05), (0.95, 0.68), (1.3, 0.36), (1.75, 0.3), (2.2, 0.55), (2.3, 1.05), (1.98, 1.2))
        path = _curve_through([(r * q * math.cos(a), r * y, r * q * math.sin(a)) for q, y in way], 1 if clay.LOD else 2)
        c.put(_long_body(path, r * np.linspace(0.36, 0.14, len(path)), lambda i, b: "#ffb492" if 25 < b < 155 else colour, (math.sin(a), 0, -math.cos(a)), 0.85, 8))
    c.put(eyes(r * 0.47, r * 1.02), (0, r * 2.12, -r * 1.0))
    return c.put(smile(r * 0.95, "#6e1a12", r * 0.1), (0, r * 1.98, -r * 1.24), pitch=-62)


def octopus_breakfast():
    c = _sunny_egg(0.29, 8, 0.088, (0.0, -0.165))
    for x, z, yaw, roll, up in ((-0.175, 0.0, 10, 9, (3,)), (0.175, 0.0, -10, -9, (0,)), (0.0, 0.15, 0, 0, (0, 3))):
        c.put(_sausage_octopus(0.057, up), (x, 0.015, z), yaw=yaw, roll=roll)
    return c


# -- 2: a sea of bacon
def _bacon_breaker(h=0.2, w=0.1, seed=0, run=1.0):
    """A rasher as a breaking wave: it rises from the left and curls over to the right, where its tip is at x = 0. run: how long its back is."""
    s = np.linspace(0, 1, 22 if clay.LOD else 34)
    turn = np.radians(np.interp(s, (0, 0.12, 0.34, 0.5, 1), (4, 14, 68, -10, -350)))
    path = np.cumsum(np.stack([np.cos(turn), np.sin(turn), 0 * s], 1) * np.interp(s, (0, 0.2, 0.5, 1), (run, 1, 1.1, 0.42))[:, None], axis=0)
    path = (path - path[0]) * h / path[:, 1].max()
    return _rasher(path - (path[:, 0].max(), -0.006, 0), (0, 0, 1), w, seed)


def bacon_waves():
    c = Clay().put(_sunny_egg(0.15, 5, 0.082, rays=11), (0.005, 0.13, 0.15), pitch=-40)
    for x, z, h, i in ((0.025, 0.045, 0.185, 1), (0.265, 0.045, 0.185, 2), (-0.05, -0.07, 0.15, 3), (0.133, -0.07, 0.15, 4), (0.316, -0.07, 0.15, 5)):
        c.put(_bacon_breaker(h, 0.095, i, 0.1), (x, 0, z))
    return c


# -- 3: the captain
def captains_breakfast():
    c = Clay().put(Clay().lathe([(0.175, 0), (0.19, 0.018), (0.18, 0.042), (0.13, 0.058), (0, 0.066)], ["#c9801e", "#eda52a", "#ffc63a", "#ffcf4a"], 36, gloss=0.4, wobble=lambda a, q, y: (q * (1 + 0.012 * math.sin(7 * a)), y)), (0, 0, 0.02))
    v = np.linspace(0, 1, 10 if clay.LOD else 17)
    for i in (-3, 3, -2, 2, -1, 1, 0):                                           # the beard
        way = np.stack([0.056 * i * (1 + 0.3 * v) + (0.017 * np.sin(8.5 * v + 0.6) + 0.02 * v ** 5) * (-1 if i < 0 else 1), 0.014 + 0.062 * (1 - v) ** 0.8 + 0.008 * np.sin(17 * v) + 0.03 * v ** 9 + 0.010 * (3 - abs(i)),
                        (-0.1 + 0.006 * i * i) * (1 - v) + (-0.335 + 0.0175 * i * i) * v], 1)
        c.put(_rasher(way, (1, 0, 0), 0.09 * (1 - 0.68 * v ** 2.2), i + 3))
    for k in (-1, 1):
        c.put(sausage(0.155, 0.028, "#a83c26", 3, 0.3), (k * 0.079, 0.1, -0.142), yaw=180 - k * 12)
        c.put(tomato(0.052, 0.018), (k * 0.15, 0.056, 0.03), roll=-k * 16, pitch=-12)
    c.ball((0, 0.12, -0.088), 0.041, "#ef3322", 3, gloss=1.0)
    c.put(eyes(0.038, 0.09), (0, 0.055, 0.014))
    cap = Clay().lathe([(0.115, 0), (0.12, 0.05)], "#8a2a1a", 32, gloss=0.6).lathe([(0.118, 0.046), (0.155, 0.1), (0.166, 0.118), (0.15, 0.135), (0, 0.145)], ["#ffffff", "#ffe9bd", "#ffffff", "#ffffff"], 32, gloss=0.5)
    cap.ball((0, 0.0, -0.085), (0.12, 0.012, 0.075), "#4a160e", 3, gloss=0.9).ball((0, 0.082, -0.13), (0.048, 0.038, 0.028), "#ffa514", 2, gloss=1.0, pitch=-20)
    return c.put(cap, (0, 0.1, 0.158), pitch=26, scale=0.92)


# -- 4: the monster
def _curly_fry(points, r=0.03, n=5):
    """An arm cut from a potato, ridged, its tip toasted."""
    path = _curve_through(points, 3 if clay.LOD else n)
    t = np.linspace(0, 1, len(path))
    last = len(path) - 1
    return _long_body(path, r * (1 - 0.7 * t ** 1.6) * (1 + 0.05 * (np.arange(last + 1) % 2)), lambda i, a: "#c9781f" if i > last * 0.86 else ("#ffc936", "#f7b02a")[i % 2] if 15 < a < 165 else "#d98a28", n=9, gloss=0.4)


def sea_monster_hash():
    rnd, at, r, n = random.Random(4), np.array((0, 0.02, 0.05)), np.array([0.18, 0.25, 0.17]), 95 if clay.LOD else 130
    c = Clay().ball(at, r, "#d98a28", 3, 0.03, 2, gloss=0.3)
    for i in range(n):                                                           # shreds of potato, fried brown
        y, a = -0.02 + 0.98 * i / n, i * 2.4
        q = math.sqrt(1 - y * y)
        up = np.array([q * math.cos(a), y, q * math.sin(a)])
        p, d = up * r + at, np.cross(up, [rnd.gauss(0, 1) for _ in range(3)])
        d *= rnd.uniform(0.03, 0.045) / np.linalg.norm(d)
        c.tube([p - d, p + up * 0.006, p + d], [0.004, 0.011, 0.004], ("#ffc14d", "#e89a2e", "#b8641a", "#f7b03c")[i % 4], 4, 0.4, cap=False)
    c = _on_plate(c)
    _on_ball(c, _sunny_egg(0.115, 2, 0.058), at, r, 0, 64)
    _on_ball(c, Clay().ball((0, 0, 0), (0.026, 0.012, 0.031), "#20202a", 2, gloss=1.0).ball((0.012, 0.008, 0.014), 0.009, "#ffffff", 1), at, r, 0, 60, 0.066)
    on = lambda b, e, k=1.0: at + r * k * (math.sin(b) * math.cos(e), math.sin(e), -math.cos(b) * math.cos(e))
    t = np.linspace(-1, 1, 15)
    lip = lambda v: (0.9 * v, 0.28 + 0.34 * v * v)
    c.put(_long_body([on(*lip(v), 1.02) for v in t], [0.05 * math.sqrt(1.03 - v * v) for v in t], "#5a1a12", [on(lip(v)[0], lip(v)[1] + 0.1) - on(*lip(v)) for v in t], 0.35))
    for v in (-0.75, -0.45, -0.15, 0.15, 0.45, 0.75):
        b, e = lip(v)
        c.put(_tooth(on(b, e + 0.16, 1.06), on(b, e - 0.02, 1.13), 0.02, "#ffe07a"))
    for v in (-0.6, -0.3, 0.0, 0.3, 0.6):
        b, e = lip(v)
        c.put(_tooth(on(b, e - 0.2, 1.08), on(b, e - 0.03, 1.13), 0.018, "#ffe07a"))
    for k in (-1, 1):
        for way in (((0.1, 0.04, -0.03), (0.19, 0.034, -0.11), (0.17, 0.032, -0.22), (0.09, 0.032, -0.26), (0.045, 0.034, -0.215), (0.08, 0.034, -0.185)), ((0.12, 0.05, 0.0), (0.21, 0.04, -0.03), (0.27, 0.07, -0.03), (0.29, 0.14, 0.0), (0.26, 0.19, 0.02), (0.215, 0.175, 0.02)),
                    ((0.1, 0.14, 0.08), (0.18, 0.2, 0.12), (0.235, 0.265, 0.12), (0.22, 0.325, 0.1), (0.165, 0.33, 0.08), (0.16, 0.295, 0.07))):
            c.put(_curly_fry([(k * x, y, z) for x, y, z in way], 0.033))
        c.put(_onion_ring(0.058, 0.03), (k * 0.281, 0.085, -0.02), roll=k * -16)
        c.put(_onion_ring(0.056, 0.03), (k * 0.2, 0.215, 0.12), roll=k * -42)
    return c


# -- 5: the anglerfish
def anglerfish_patty():
    c, h, r = Clay(), 0.09, 0.195
    a = np.linspace(-math.pi + 0.55, math.pi - 0.4, 34)
    line = [((r + 0.004 * math.sin(11 * b)) * math.cos(b) - 0.05, (r + 0.004 * math.sin(9 * b)) * 0.96 * math.sin(b)) for b in a] + [(x - 0.05, z) for x, z in ((-0.13, 0.05), (-0.07, 0.022), (-0.015, 0.0), (-0.07, -0.05), (-0.12, -0.085))]
    c.put(_minced(line, h, 3, 110), (0.05, 0, 0))
    c.put(_thick_slice([(0.13 * math.cos(b), 0.12 * math.sin(b)) for b in np.linspace(0, TAU, 20, endpoint=False)], 0.03, ("#5a1410", "#5a1410", "#8a1f18")), (-0.03, 0, 0))
    top = lambda x, z: h * (1.13 - 0.16 * (math.hypot(x, z) / r) ** 2)
    c.put(_grill_marks(top, (0.075, 0.12, 0.06, 0.02), (0.12, 0.085, 0.09, -0.06), (0.165, 0.05, 0.12, -0.07), r=0.0085))
    for t in (0.12, 0.38, 0.64, 0.86):                                           # teeth of cheese
        u, w = np.array((-0.17, 0.055, 0.08)) * (1 - t) + np.array((-0.02, 0.06, 0.005)) * t, np.array((-0.155, 0.045, -0.105)) * (1 - t) + np.array((-0.02, 0.05, -0.005)) * t
        c.put(_tooth(u + (0, 0, 0.012), u + (-0.008, -0.004, -0.062 * (1.1 - t)), 0.021)).put(_tooth(w - (0, 0, 0.012), w + (-0.012, 0.01, 0.066 * (1.12 - t)), 0.021))
    for turn, ln, up in ((55, 0.14, 0.03), (125, 0.14, 0.03), (90, 0.13, 0.062)):  # fins of onion
        c.put(_onion_petal(ln, 0.085, 0.22), (0.178, up, 0), yaw=turn)
    for i in range(3):
        c.put(_onion_petal(0.085, 0.06, 0.2), (0.05 + 0.045 * i, 0.04, 0.155 - 0.017 * i), yaw=8 + 17 * i)
    c.put(cheese(0.1), (0.055, h * 1.05, -0.075), yaw=205, scale=(1, 0.3, 1))
    c.tube(_curve_through([(-0.01, 0.09, 0.14), (-0.04, 0.15, 0.2), (-0.14, 0.18, 0.21), (-0.23, 0.15, 0.17), (-0.26, 0.11, 0.12)], 3 if clay.LOD else 5), 0.011, "#7a3a22", 7, 0.5)
    c.put(_onion_ring(0.056, 0.03), (-0.26, 0.075, 0.09), pitch=-15)
    c.ball((-0.26, 0.092, 0.086), 0.038, "#ffe45c", 2, gloss=1.0)
    return c.put(eyes(0.04, 0.086), (0.005, 0.082, 0.085))


# -- 6: squids
def _sausage_squid(r=0.055, colour="#c24f30"):
    """A sausage as a squid that swims away from the chef: fins of potato at its far end, arms cut from the end it turns to the chef."""
    c, fine = Clay(), 2 if clay.LOD else 3
    c.put(_long_body([(0, r, r * v) for v in np.linspace(-1.9, 4.0, 12)], [r * q for q in (0.8, 0.98, 1.03, 1.04, 1.04, 1.02, 1.0, 0.97, 0.92, 0.84, 0.7, 0.3)], colour, n=16, gloss=0.8))
    for i in range(6):
        x = (i - 2.5) * 0.4
        path = _curve_through([(r * 0.6 * x, r * 0.9, -r * 1.6), (r * 1.1 * x, r * 0.5, -r * 2.5), (r * 1.9 * x, r * 0.34, -r * 3.5), (r * 2.6 * x, r * 0.36, -r * (4.5 - 0.25 * abs(x))), (r * 3.4 * x, r * 0.8, -r * (4.7 - 0.6 * abs(x))), (r * 3.3 * x, r * 1.25, -r * (4.3 - 0.6 * abs(x)))], fine)
        c.put(_long_body(path, r * np.linspace(0.38, 0.15, len(path)), lambda i, b: "#ffb492" if 40 < b < 140 else colour, flat=0.9, n=8))
    line = [(r * 1.95 * x, r * 1.65 * z) for x, z in _curve_through([(0, 1.05), (0.4, 0.4), (1.0, -0.3), (0.62, -0.8), (0, -0.7), (-0.62, -0.8), (-1.0, -0.3), (-0.4, 0.4)], 2 if clay.LOD else 3, True)]
    cap = _thick_slice(line, r, ("#a8622a", "#a8622a", "#d98a28", "#f0a830", "#ffcf52"), bulge=0.35)
    cap.put(_grill_marks(_thick_slice_top(line, r, 0.35), *[(-r * q, r * (k - 0.1), r * q, r * (k + 0.1)) for k, q in ((-0.72, 1.05), (-0.05, 0.95), (0.62, 0.5))], r=0.0055, colour="#a8581a"))
    c.put(cap, (0, r * 0.7, r * 4.0)).put(eyes(r * 0.6, r * 1.75), (0, r * 0.95, -r * 0.8))
    return c.put(_grill_marks(lambda x, z: r + math.sqrt(max(0, r * r - x * x)), *[(-r * 0.75, r * (k - 0.2), r * 0.75, r * (k + 0.2)) for k in (0.4, 1.2, 2.0)], r=0.0065))


def squid_sausages():
    return lay(Clay(), *[(_onion_ring(r, 0.03), x, z) for x, z, r in ((-0.22, -0.055, 0.068), (-0.145, -0.19, 0.052), (0.2, 0.12, 0.07), (0.1, 0.23, 0.052))],
               (_sausage_squid(0.0455), -0.075, 0.042, -32, 0.006), (_sausage_squid(0.0455), 0.08, -0.045, -32, 0.006))


# -- 7: jellyfish
def _mushroom_jelly(r=0.11, arms=((-0.6, 1), (0.6, 1), (-0.25, 0), (0.25, 0)), long=2.6, skin="#a9683f"):
    """A mushroom, lying, as a jellyfish: its cap is the bell, arms flow from under it towards the chef. arms: (how far to the right, bacon or cheese)."""
    c, cream, m = Clay(), "#fbe8c8", Clay()
    m.lathe([(r * q, r * y) for q, y in ((0.97, 0), (1.05, 0.1), (1.05, 0.3), (0.95, 0.6), (0.74, 0.85), (0.4, 1.03), (0, 1.09))], [mix(skin, cream, 0.5)] + [skin] * 5, fewer(30), gloss=0.55)
    a = np.linspace(0, TAU, 41)
    m.grid([[(r * q * math.cos(b), r * y, r * q * math.sin(b)) for q, y in ((0.2, 0.12), (0.97, 0))] for b in a], [[rgb(("#f6dcb8", "#c08a62")[i % 2])] for i in range(40)], 0.2, normals=np.tile((0.0, -1.0, 0.0), (41, 2, 1)))
    m.lathe([(r * 0.3, -r * 0.8), (r * 0.27, -r * 0.3), (r * 0.3, r * 0.1)], cream, fewer(14), gloss=0.3).ball((0, -r * 0.8, 0), (r * 0.3, r * 0.05, r * 0.3), "#f0d6ae", 1)
    c.put(m, (0, r * 0.42, 0), pitch=62)
    for i, (x, meat) in enumerate(arms):
        x, t = x * r, np.linspace(0, 1, 9 if clay.LOD else 15)
        ln = long * r * (1 - 0.22 * abs(x) / r)
        path = [(x * (1 + 0.35 * v) + r * 0.13 * math.sin(8 * v + 2 * i), r * 0.38 * (1 - v) ** 1.5 + 0.014 + 0.010 * math.sin(16 * v + 2 * i), r * 0.1 - ln * v) for v in t]
        if meat:
            c.put(_rasher(path, (1, 0, 0), r * 0.42 * (1 - 0.25 * t), i))
        else:
            c.tube(path, [r * (0.12 - 0.04 * v) for v in t], "#ffcb2e", 6, 0.8).ball(path[-1], r * 0.13, "#ffcb2e", 1, gloss=0.8)
    return _on_plate(c).put(eyes(r * 0.25, r * 0.6), (0, r * 1.18, -r * 0.02)).put(smile(r * 0.4, "#5a2418", r * 0.035), (0, r * 1.29, -r * 0.27), pitch=-30)


def jellyfish_mushrooms():
    small = ((-0.62, 1), (0.62, 1), (0.05, 0), (-1.0, 0), (1.0, 0))
    return lay(Clay(), (_mushroom_jelly(0.09, small, 2.3), -0.193, 0.11, 8), (_mushroom_jelly(0.09, small, 2.3), 0.193, 0.11, -8), (_mushroom_jelly(0.142, ((-0.5, 1), (0.5, 1), (-0.98, 1), (0.98, 1), (-0.74, 0), (0.74, 0), (0.12, 0)), 2.1), 0.0, 0.0))


# -- 8: the crab
def _tomato_claw(r=0.07, h=0.045):
    """Half a tomato with a notch: a crab's pincer, open to the right."""
    line = [(r * math.cos(b), r * math.sin(b)) for b in np.linspace(0.42, TAU - 0.42, 22)] + [(r * 0.5, -r * 0.16), (r * 0.12, 0.0), (r * 0.5, r * 0.16)]
    c = _thick_slice(line, h, ("#c4230f", "#c4230f", "#dc3420", "#f2452e"), 0.7, 0.05)
    for a in (70, 125, 180, 235, 290):
        x, z = r * 0.54 * math.cos(math.radians(a)), r * 0.54 * math.sin(math.radians(a))
        c.ball((x, h * 1.0, z), (r * 0.27, h * 0.12, r * 0.17), "#ff9a55", 1, yaw=-a, gloss=0.8)
        c.ball((x * 0.95, h * 1.1, z * 0.95), (r * 0.07, h * 0.06, r * 0.04), "#ffe69a", 0, yaw=-a)
    return c


def crab_steak():
    w, d, h = 0.2, 0.16, 0.09
    line = [(w * x, d * z) for x, z in _curve_through([(1, 0.05), (0.8, 0.7), (0.3, 0.98), (-0.3, 0.92), (-0.85, 0.72), (-1.0, 0.0), (-0.75, -0.75), (-0.2, -0.95), (0.4, -0.92), (0.85, -0.65)], 3, True)]
    steak = _thick_slice(line, h, ("#7a3520", "#7a3520", "#e8a868", "#a04e2a"), 0.5)
    steak.put(_grill_marks(_thick_slice_top(line, h), *[(x - s * 0.04, -q, x + s * 0.04, q) for s in (-1, 1) for x, q in ((-0.13, 0.075), (-0.065, 0.115), (0.065, 0.115), (0.13, 0.075))], r=0.008))
    c = Clay().put(steak, (0, 0, 0.035)).put(_sunny_egg(0.1, 4, 0.05), (0.0, h * 1.06, 0.07))
    c.put(eyes(0.038, 0.1), (0, 0.078, -0.078)).put(smile(0.075, "#3a120a", 0.0065), (0, 0.074, -0.12), pitch=-45)
    for k in (-1, 1):
        for i in range(3):
            a = math.radians(38 - 27 * i)
            path = [(k * (0.165 + 0.13 * v) * math.cos(a), 0.04 + 0.05 * math.sin(math.pi * min(1, v * 1.2)) - 0.03 * v, 0.035 + (0.13 + 0.14 * v) * math.sin(a)) for v in np.linspace(0, 1, 7)]
            c.put(_long_body(path, [0.024, 0.025, 0.024, 0.021, 0.017, 0.010, 0.003], "#a04e2a", n=8))
        c.put(_long_body([(k * 0.13, 0.04, -0.055), (k * 0.18, 0.055, -0.085), (k * 0.205, 0.045, -0.125)], [0.03, 0.027, 0.024], "#a04e2a", n=8))
        c.put(_tomato_claw(0.078), (k * 0.207, 0.025, -0.163), yaw=90 + k * 12, roll=-10)
    return c


# -- 9: the moray eel
def _half_potato(r=0.08, seed=0):
    """Half a potato, its cut side up, with the marks of the griddle."""
    k, h = random.Random(seed).uniform(0, TAU), r * 0.66
    line = [(r * math.cos(a) * (1 + 0.06 * math.sin(2 * a + k)), r * 0.7 * math.sin(a) * (1 + 0.08 * math.sin(3 * a + k))) for a in np.linspace(0, TAU, 14 if clay.LOD else 28, endpoint=False)]
    c = _thick_slice(line, h, ("#8f4f22", "#a8622a", "#c47a30", "#f0a830", "#ffe07a"), 0.45, 0.06)
    return c.put(_grill_marks(_thick_slice_top(line, h, 0.06), *[(r * (q - 0.14), -r * 0.44, r * (q + 0.14), r * 0.44) for q in (-0.45, 0, 0.45)], colour="#96521c", r=r * 0.055))


def _baby_potato(r=0.08, seed=0):
    """A small potato in its skin, grilled whole."""
    q = (r, r * 0.68, r * 0.74)
    c = Clay().ball((0, q[1], 0), q, "#cf9448", 3, 0.045, seed, gloss=0.45)
    for turn, up in ((-65, 50), (50, 28), (120, 60), (-20, 22), (75, 66), (-110, 40)):  # its eyes
        _on_ball(c, Clay().ball((0, 0, 0), (r * 0.09, r * 0.03, r * 0.05), "#8a5524", 1), (0, q[1], 0), np.array(q) * 1.01, turn, up)
    return c.put(_grill_marks(lambda x, z: q[1] * (1 + math.sqrt(max(0, 1 - (x / q[0]) ** 2 - (z / q[2]) ** 2))), *[(r * (k - 0.12), -r * 0.5, r * (k + 0.12), r * 0.4) for k in (-0.4, 0, 0.4)], colour="#7a431a", r=r * 0.06))


def _moray(path, r):
    """An eel lying on its side along path (from its tail to its neck), in long rashers of bacon, a wavy fin of cheese along its back, which is on the right."""
    path, r, k = np.asarray(path, float), np.asarray(r, float), np.arange(len(path))
    t = np.linspace(0, 1, len(path))
    lanes = ((15, "#ffdcb2"), (60, "#cf3a26"), (90, "#ffe6c6"), (135, "#c2301f"), (270, "#ffdcb2"), (361, "#c2301f"))
    c = _long_body(path, r * (1 + 0.04 * np.sin(t * 40)), lambda i, a: next(col for far, col in lanes if a < far), n=24, twist=13 * np.sin(t * 24))
    s = np.cross((0, 1, 0), np.gradient(path, axis=0))
    s /= np.linalg.norm(s, axis=1, keepdims=True)
    high = (0.032 + 0.007 * np.sin(t * 60)) * np.sin(np.pi * np.clip((k + 0.7) / (len(path) + 2.5), 0, 1)) ** 0.5
    rim = np.stack([path + s * (r * 0.85)[:, None], path + s * (r + high)[:, None]])
    for q in (-1, 1):
        c.grid(rim + (0, q * 0.007, 0), [[rgb(("#ffcb2e", "#f7ae1c")[i % 2]) for i in k[1:]]], 0.6, normals=np.broadcast_to((0.0, q, 0.0), rim.shape))
    return c


def _moray_head():
    """It lies on its side and looks to the left with its mouth wide open."""
    line = _curve_through([(0.12, 0.066), (0.06, 0.09), (0.0, 0.098), (-0.06, 0.084), (-0.12, 0.074), (-0.165, 0.066), (-0.182, 0.047), (-0.16, 0.03), (-0.095, 0.012), (-0.02, -0.004), (-0.07, -0.032), (-0.122, -0.064), (-0.138, -0.084), (-0.115, -0.1), (-0.055, -0.098), (0.01, -0.092), (0.08, -0.078), (0.13, -0.05), (0.145, 0.01)], 1 if clay.LOD else 2, True)
    h = 0.1
    c, top = _thick_slice(line, h, ("#a82818", "#a82818", "#c2301f", "#d8402a"), 0.6, 0.3), _thick_slice_top(line, h, 0.3)
    c.put(_thick_slice([(0.09 * math.cos(b), 0.062 * math.sin(b)) for b in np.linspace(0, TAU, 14, endpoint=False)], 0.035, ("#5a1410",)), (-0.05, 0, -0.01))
    for x, z, ln in ((-0.155, 0.04, 0.04), (-0.12, 0.03, 0.046), (-0.085, 0.022, 0.04), (-0.055, 0.014, 0.026)):
        c.put(_tooth((x, 0.066, z), (x + 0.004, 0.066, z - ln), 0.0125, "#ffe07a"))
    for x, z, ln in ((-0.118, -0.07, 0.04), (-0.088, -0.05, 0.036), (-0.06, -0.034, 0.024)):
        c.put(_tooth((x, 0.06, z), (x - 0.008, 0.066, z + ln), 0.012, "#ffe07a"))
    for x, z, r in ((-0.05, -0.066, 0.011), (-0.005, -0.055, 0.015), (0.045, -0.06, 0.012), (0.03, -0.018, 0.013), (0.085, -0.03, 0.016), (0.075, 0.03, 0.013), (-0.11, 0.052, 0.011), (-0.075, 0.058, 0.009)):  # spots of cheese
        c.ball((x, top(x, z), z), (r, 0.005, r), "#ffcb2e", 1, gloss=0.7)
    return c.put(eyes(0.04, 0.086), (-0.012, h * 1.08, 0.056))


def moray_potatoes():
    c = Clay()
    for i, (x, z, y, yaw, pitch, roll) in enumerate(((-0.1, -0.2, 0.0, 20, -12, 3), (0.062, -0.215, 0.0, -14, -12, 0), (-0.06, 0.02, 0.02, 10, -6, 0), (0.105, 0.03, 0.03, 60, -4, 0), (-0.072, -0.085, 0.055, 30, -14, 4), (0.085, -0.1, 0.055, -28, -12, -6))):
        c.put(_half_potato(0.098, i), (x, y, z), yaw=yaw, pitch=pitch, roll=roll)
    c.put(_baby_potato(0.085, 1), (-0.21, 0, -0.1), yaw=60).put(_baby_potato(0.085, 4), (0.195, 0, -0.15), yaw=-42)
    c.put(melted(0.06, "#ffd23c", 2), (0.005, 0.125, -0.095), pitch=-14).put(scallion(10, 0.075, 4), (0.005, 0.135, -0.095), pitch=-14)
    path = _curve_through([(0.1, 0.05, -0.075), (0.185, 0.075, -0.06), (0.248, 0.08, 0.03), (0.21, 0.085, 0.135), (0.1, 0.09, 0.185), (-0.02, 0.1, 0.17), (-0.07, 0.105, 0.15)], 3 if clay.LOD else 7)
    t = np.linspace(0, 1, len(path))
    return _on_plate(c).put(_moray(path, 0.03 + 0.03 * t ** 0.7)).put(_moray_head(), (-0.15, 0.055, 0.115), yaw=-14, scale=0.88)


# -- 10: the jolly roger
def _sausage_bone(length=0.5, r=0.034, colour="#e8935f"):
    """A sausage slit at both ends, which open in the heat: a bone."""
    c = sausage(length, r, colour, 0, 0.0)
    for s in (-1, 1):
        for q in (-1, 1):
            c.ball((s * (length / 2 + 0.012), r, q * r * 0.85), (r * 1.35, r * 0.95, r * 0.82), colour, 2, gloss=0.6, yaw=s * q * -32)
        c.ball((s * (length / 2 + 0.03), r * 1.1, 0), (r * 0.55, r * 0.7, r * 0.34), "#fff0dc", 1)
        c.put(_grill_marks(lambda x, z: r + math.sqrt(max(0, r * r - z * z)), *[(s * length * k - 0.012, -r * 0.8, s * length * k + 0.012, r * 0.8) for k in (0.27, 0.35, 0.43)], r=0.006, colour="#8a3f1a"))
    return c


def pirate_grill():
    c, h = Clay(), 0.1
    for k in (-1, 1):
        c.put(_sausage_bone(0.53, 0.036), (0, 0.012 * (k > 0), -0.015), yaw=k * 36)
    skull = [(0.165 * x, 0.16 * z) for x, z in _curve_through([(1, 0.2), (0.74, 0.8), (0, 1.0), (-0.74, 0.8), (-1, 0.2), (-0.86, -0.42), (-0.55, -0.66), (-0.5, -1.02), (0, -1.12), (0.5, -1.02), (0.55, -0.66), (0.86, -0.42)], 3, True)]
    c.put(_minced(skull, h, 5, 70), (0, 0.03, 0.03))
    y, top = 0.03 + h * 1.08, _thick_slice_top(skull, h, 0.4)
    c.put(_onion_ring(0.056, 0.022, 0.24), (-0.068, y - 0.004, 0.0)).put(_eye(0.036), (-0.068, y - 0.012, 0.0))
    c.put(_onion_ring(0.056, 0.022, 0.24), (0.068, y - 0.004, 0.0)).ball((0.068, y + 0.01, 0.0), (0.046, 0.014, 0.046), "#3a150d", 2, gloss=0.7)
    for k in (-1, 1):
        c.ball((k * 0.011, y + 0.004, -0.062), (0.011, 0.007, 0.018), "#33120c", 1, yaw=k * -20)
    for i in range(4):
        c.ball(((i - 1.5) * 0.036, y - 0.012, -0.113), (0.017, 0.014, 0.024), "#fff2fb", 2, box=0.6, gloss=0.6)
    v = np.linspace(-1.45, 1.45, 11 if clay.LOD else 17)
    for i in range(3):                                                           # a kerchief of bacon, knotted at its right side
        x, z = 0.172 * np.sin(v), 0.02 + (0.016 + 0.043 * i) * np.cos(v) ** 0.55
        on = lambda dz: np.array([top(a, b + dz) for a, b in zip(x, z)])
        c.put(_rasher(np.stack([x, 0.038 + on(0) + 0.004 * i, z + 0.03], 1), np.stack([0 * x, on(0.015) - on(-0.015), 0 * x + 0.03], 1), 0.026 + 0.036 * np.cos(v) ** 0.55, i))
    c.ball((0.187, 0.105, 0.05), (0.026, 0.03, 0.032), "#cf3a26", 2, gloss=0.6)
    for turn, ln in ((62, 0.11), (100, 0.13)):
        t, a = np.linspace(0, 1, 8), math.radians(turn)
        c.put(_rasher(np.stack([0.192 + math.sin(a) * ln * t, 0.105 - 0.04 * t + 0.012 * np.sin(9 * t), 0.05 + math.cos(a) * ln * t], 1), w=0.045, seed=turn))
    return c


# -- 11: the reef
def _table_mushroom(r=0.12, h=0.16, skin="#a8693f"):
    """A mushroom with a wide flat cap, like a table coral."""
    cream = "#fbe8c8"
    return Clay().lathe([(r * 0.42, 0), (r * 0.31, h * 0.3), (r * 0.29, h * 0.55), (r * 0.42, h - r * 0.36), (r * 0.96, h - r * 0.34), (r * 1.05, h - r * 0.22), (r * 0.98, h - r * 0.06), (r * 0.72, h + r * 0.1), (r * 0.38, h + r * 0.2), (0, h + r * 0.23)],
                        ["#ecd2a8", cream, cream, "#e2bd8e", cream, mix(skin, cream, 0.55), skin, skin, skin], fewer(30), gloss=0.5)


def _shimeji(size=0.26, n=8, skin="#b87a4c"):
    """A bunch of small mushrooms that grow from one foot, like a branching coral."""
    c, cream = Clay().ball((0, 0.02, 0), (size * 0.24, size * 0.16, size * 0.2), "#ffdfae", 2), "#ffe2b4"
    for i in range(n):
        a = i * 2.4 + 0.5
        q = 0.66 * math.sqrt((i + 0.4) / n)
        d = np.array((q * math.cos(a), 0, q * math.sin(a) * 0.6))
        ln = size * (0.98 - 0.42 * q * q + 0.1 * math.sin(5 * i))
        top = d * ln + (0, ln * math.sqrt(1 - q * q * 0.6), 0)
        c.tube([d * size * 0.12, d * ln * 0.45 + (0, top[1] * 0.5, 0), top], size * np.array((0.07, 0.055, 0.06)), cream, fewer(8), 0.3, cap=False)
        c.ball(top, (size * 0.14, size * 0.095, size * 0.14), (skin, "#a8693f")[i % 2], 2, gloss=0.6, roll=-40 * d[0], pitch=40 * d[2]).ball(top - (0, size * 0.026, 0), (size * 0.12, size * 0.055, size * 0.12), cream, 1, roll=-40 * d[0], pitch=40 * d[2])
    return _on_plate(c)


def _seagrass(n=8, h=0.2, seed=0, wide=0.1):
    """A tuft of chives. wide: how far its tips are from the middle."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        x, z = (i / (n - 1) - 0.5) * 2, rnd.uniform(-1, 1)
        q = h * rnd.uniform(0.7, 1.0)
        c.tube([(wide * k * x, q * y, 0.03 * y * z) for k, y in ((0.2, 0), (0.3, 0.4), (0.55, 0.75), (1, 1))], [0.0075, 0.0075, 0.006, 0.0015], ("#4ba03c", "#6cc24a", "#357e30")[i % 3], 5, 0.5, cap=False)
    return c


def _tomato_anemone(r=0.08, h=0.08, n=9):
    c = Clay().lathe([(r * 0.7, 0), (r * 0.98, h * 0.3), (r, h * 0.62), (r * 0.86, h * 0.9), (r * 0.5, h * 0.86), (0, h * 0.8)], ["#c4230f", "#e8351f", "#f2452e", "#ff8a4a", "#ffc25a"], fewer(26), gloss=0.9)
    for i in range(n):
        a = i * TAU / n
        path = _curve_through([(q * math.cos(a), y, q * math.sin(a)) for q, y in ((r * 0.72, h * 0.75), (r * 0.98, h * 1.2), (r * 1.25, h * 1.32))], 1 if clay.LOD else 2)
        c.put(_long_body(path, r * np.linspace(0.27, 0.07, len(path)), lambda i, b: "#ff8a5a" if 30 < b < 150 else "#e8351f", (math.sin(a), 0, -math.cos(a)), 0.6, 7, 0.8))
    for x, _, z, yaw in scatter(7, r * 0.42, 3):
        c.ball((x, h * 0.86, z), (0.007, 0.005, 0.011), "#fff0b0", 0, yaw=yaw)
    return c


def _tomato_fish(size=0.05):
    """A small tomato as a fish that swims to the left."""
    c = Clay().ball((0, 0, 0), (size * 1.25, size * 0.75, size * 0.95), "#f03a24", 3, gloss=1.0)
    for way, wide in (((0.9, 0), (1.6, 0.45), (2.0, 0.95)), (0.3, 0.4, 0.1)), (((0.9, 0), (1.6, -0.45), (2.0, -0.95)), (0.3, 0.4, 0.1)), (((-0.1, 0.8), (0.7, 1.4)), (0.4, 0.05)):
        c.put(paddle([(size * x, size * z) for x, z in way], [size * w for w in wide], "#ff8a4a"), (0, -size * 0.1, 0))
    return c.put(eyes(size * 0.36, size * 0.8), (-size * 0.62, size * 0.3, size * 0.1))


def reef_vegetables():
    c = lay(Clay(), (_shimeji(0.255), -0.19, 0.1), (_seagrass(8, 0.25, 1, 0.07), -0.068, 0.186), (_seagrass(6, 0.17, 2, 0.05), 0.0, -0.11), (_tomato_anemone(0.09, 0.09), 0.152, -0.137))
    c.put(_table_mushroom(0.108, 0.22), (0.083, -0.008, 0.08), pitch=28).put(_table_mushroom(0.08, 0.12), (0.228, -0.006, 0.03), pitch=28, roll=-6)
    for i in range(3):                                                           # a sea rose
        for k in range(7 - i):
            c.put(_onion_petal(0.13 - 0.028 * i, 0.095 - 0.012 * i, 0.3 + 0.35 * i), (-0.147, 0.006 + 0.02 * i, -0.132), yaw=(k + 0.5 * i) * 360 / (7 - i))
    c.ball((-0.147, 0.05, -0.132), (0.024, 0.03, 0.024), "#e9b7e2", 2)
    return _on_plate(c).put(_tomato_fish(0.061), (0.0, 0.12, -0.01), yaw=14, roll=8)


# -- 12: the turtle
def _grilled_mushroom(size=0.05, skin="#a8623a", flesh="#fbe8c8"):
    """A slice of a mushroom, its cap away from the chef."""
    half = [(0, 1.0), (0.55, 0.88), (0.95, 0.5), (1.0, 0.12), (0.72, -0.06), (0.34, -0.02), (0.27, -0.45), (0.34, -0.9)]
    line = _curve_through(half + [(0, -1.0)] + [(-x, z) for x, z in half[:0:-1]], 1 if clay.LOD else 3, True)
    c = _thick_slice([(size * x, size * z) for x, z in line], size * 0.3, (skin, skin, mix(skin, flesh, 0.35), mix(skin, flesh, 0.35), flesh), 0.35, 0.05)
    for k in (-1, 1):
        c.ball((k * size * 0.4, size * 0.31, size * 0.17), (size * 0.22, size * 0.03, size * 0.07), "#8a4e2c", 1, yaw=k * -8)
    return c


def turtle_omelette():
    at, r = np.array((0, 0.02, 0.01)), np.array((0.19, 0.13, 0.175))
    c = Clay().put(flippers(0.17, "#ee3e2a", "#ff9a6a", head=False), yaw=180)
    shell = Clay().ball(at, r, "#ffbe2c", 3, gloss=0.5)
    c.put(_on_plate(shell)).lathe([(0.17, 0.0), (0.203, 0.02), (0.199, 0.045), (0.17, 0.055)], ["#c9781f", "#e8a02a", "#ffc93a"], 32, (0, 0, 0.01), 0.4, squash=0.93, wobble=lambda a, q, y: (q * (1 + 0.02 * math.sin(9 * a)), y))
    on = lambda a, up, k=1.01: at + r * k * (math.sin(a) * math.cos(up), math.sin(up), math.cos(a) * math.cos(up))
    for i in range(6):
        a, b = (i + 0.5) * TAU / 6, (i + 1.5) * TAU / 6
        c.tube([on(a + (b - a) * v, 0.98) for v in np.linspace(0, 1, 5)], 0.0095, "#fff3b0", 5, 0.8)
        c.tube([on(a, u) for u in np.linspace(0.98, 0.12, 5)], 0.0095, "#fff3b0", 5, 0.8)
        if i != 3:                                                               # nobody sees the one at the back
            _on_ball(c, _grilled_mushroom(0.046), at, r, i * 60, 34)
    _on_ball(c, _grilled_mushroom(0.054), at, r, 0, 84)
    c.ball((0, 0.066, -0.23), (0.07, 0.062, 0.068), "#ee3e2a", 3, gloss=1.0)
    return c.put(eyes(0.029, 0.076), (0, 0.092, -0.255)).put(smile(0.056, "#6e1a12", 0.0055), (0, 0.075, -0.297), pitch=-50)


# ---- 4 from the blender. The glass is always the same: the drink's layers and waves, and above all what rises out of it tell one from the other
def _drink_wall(y):
    """How far the drink in its glass reaches at the height y."""
    return 0.1379 * (0.64 + 0.36 * y / 0.34)


def _drink_band(colour, low, high, n=80, turn=(0, TAU), gloss=0.8, out=1.008):
    """Another colour on the drink, seen through the glass, between the heights low(a) and high(a). a: the angle, 0 is the front, pi / 2 the right."""
    a = np.linspace(*turn, n + 1)
    y = np.clip([[low(t), high(t)] for t in a], 0.014, cup_top())
    r, s, k = _drink_wall(y) * out, np.sin(a)[:, None], -np.cos(a)[:, None]
    return Clay().grid(np.stack([r * s, y, r * k], 2), colour, gloss, normals=np.tile(np.stack([s, 0 * s - 0.1, k], 2), (1, 2, 1)))


def _drink_seen(c, *things, wall=None):
    """Things in the drink, seen through the glass. things: (model, angle in degrees, 0 is the front, height): what lies flat on y = 0 is bent round the drink, +z becomes up.
    wall(height): the radius of what they are bent round, if it isn't the drink."""
    for m, turn, y in things:
        p, n, col, g = m.arrays()
        up, a = y + p[..., 2], math.radians(turn) + p[..., 0] / (wall or _drink_wall)(y)
        up = up if wall else np.clip(up, 0.014, cup_top() - 0.002)
        r, s, k = (wall(up) if wall else _drink_wall(up) * 1.012) + p[..., 1], np.sin(a), np.cos(a)
        q, nn = np.stack([r * s, up, -r * k], -1), np.stack([n[..., 0] * k + n[..., 1] * s, n[..., 2], n[..., 0] * s - n[..., 1] * k], -1)
        for gloss in np.unique(g):  # what shines goes on shining
            c.add(q[g == gloss], nn[g == gloss], col[g == gloss], gloss)
    return c


def _drink_shine(c):
    """The sides of the drink catch the light from above, or yellow would look like mustard; a streak of light runs down the glass, on the left."""
    for p, n, col in zip(c.p, c.n, c.c):
        m = p.mean(1)
        a = np.degrees(np.arctan2(m[:, 0], -m[:, 2]))
        side = (np.abs(n[:, :, 1]).max(1) < 0.3) & (np.abs(np.hypot(m[:, 0], m[:, 2]) - _drink_wall(m[:, 1])) < 0.016) & (m[:, 1] < cup_top())
        n[side] += (0, 0.55, 0)
        n[side] /= np.linalg.norm(n[side], axis=2, keepdims=True)
        streak = side & (a > -54) & (a < -36) & food.SHELL
        col[streak] = col[streak] * 0.62 + 0.38
    return c


def _drink_top(c, *parts, low=0.6):
    """Parts as for lay() on the drink, pressed flat in the blender."""
    return c.put(lay(Clay(), *parts), (0, cup_top(), 0), scale=(1, 1 if food.DISHES else low, 1))


def _drink_out(c, m, at, **turn):
    """What rises out of the glass or sits on its rim: only when it is served, the blender has no room for it."""
    return c.put(m, at, **turn) if food.DISHES else c


def _drink_foam(colour, h=0.05, seed=1, bubbles=0, white=None):
    """Foam that fills the glass to its rim; bubbles: how many larger ones stand round it."""
    c = Clay().ball((0, 0, 0), (0.123, h, 0.123), colour, 3, 0.035, seed, gloss=0.35)
    for i, (x, _, z, _) in enumerate(scatter(bubbles, 0.108, seed, inner=0.085)):
        c.ball((x, h * 0.55, z), 0.017 + 0.007 * (i % 3), white or colour, 2, gloss=0.5)
    return c


_grape = lambda r=0.031: Clay().ball((0, 0.026, 0), r, "#7a2f9e", 2, gloss=1.0)
_drink_waves = lambda y, high, n, turn=0.0: lambda a: y + high * math.sin(n * a + turn)  # the edge of a layer, for _drink_band()


def _flat_cut(rows, colours, h=0.02, gloss=0.4, rim=None):
    """Something flat, h thick, on y = 0. rows: lines of as many points (x, z) each, from one edge to the other; colours: one for each strip between two rows."""
    q, c = np.asarray(rows, float), Clay()
    at = lambda p, y: np.stack([p[..., 0], np.full(p.shape[:-1], y), p[..., 1]], -1)
    for i, colour in enumerate(colours):
        for y, up in ((h, 1.0), (0.0, -1.0)):
            c.grid(at(q[i:i + 2], y), colour, gloss, normals=np.tile((0.0, up, 0.0), (2, q.shape[1], 1)))
    m = q.shape[1] - 1
    for line, inner, cols in ((q[0], q[1], [colours[0]] * m), (q[-1], q[-2], [colours[-1]] * m), (q[:, 0], q[:, 1], colours), (q[:, -1], q[:, -2], colours)):
        for a, b, k, colour in zip(line, line[1:], inner, cols):
            d = b - a
            if math.hypot(*d) > 1e-6:
                nn = np.array([d[1], 0, -d[0]]) / math.hypot(*d)
                nn = -nn if nn[0] * (k - a)[0] + nn[2] * (k - a)[1] > 0 else nn
                f = [at(a, 0.0), at(b, 0.0), at(b, h), at(a, h)]
                c.add([f[0], f[1], f[2], f[0], f[2], f[3]], [nn] * 6, rim or mix(colour, "#5a2418", 0.12), gloss)
    return c


def _two_faced(m):
    """Something flat that lies on y = 0 without an underside, and the same again below it: it can be seen from both sides."""
    return Clay().put(m).put(m, roll=180)


def _far_half_slice(c, r, h, *colours):
    """The far half of something round, and its cut: colours from the bottom up."""
    return lay(wedge(c, 0, 180), (cut(r, h, colours, 0, 180), 0, 0))


def blue_lagoon():
    c = glass("#8fd8f7", foam="#ffffff", layers=[(0.3, "#2f6fd6"), (0.58, "#3fa9f0")], straw=None)
    c.put(_drink_band("#3fa9f0", lambda a: 0.075, _drink_waves(0.108, 0.02, 6))).put(_drink_band("#8fd8f7", lambda a: 0.165, _drink_waves(0.198, 0.02, 6, 1.5))).put(_drink_band("#ffffff", _drink_waves(0.258, 0.016, 6, 3), lambda a: 0.3))
    _drink_shine(c)
    splash = [(Clay().ball((0, 0, 0), q, "#ffffff", 2, gloss=0.5), x, z, 0, y) for x, z, y, q in ((-0.062, 0.03, 0.05, 0.036), (0.064, 0.025, 0.05, 0.034), (-0.024, -0.008, 0.045, 0.029), (0.028, -0.008, 0.047, 0.026), (0.0, 0.085, 0.05, 0.03))]
    _drink_top(c, (_drink_foam("#ffffff", 0.04, 1), 0, 0), *splash, (ice(1, 0.0, 3, 0.031), 0.062, -0.054, 20, 0.018), (blueberry(0.031, 0), -0.07, -0.046, 0, 0.014), (blueberry(0.031, 1), -0.01, -0.082, 0, 0.012))
    tail = Clay().put(fluke(0.225, "#3a62c4"), pitch=-62).tube(curve([(0, -0.13, -0.05), (0, -0.07, -0.03), (0, 0.0, 0.0), (0, 0.075, 0.035)], 9), np.interp(np.linspace(0, 1, 9), (0, 0.6, 1), (0.062, 0.04, 0.012)), "#3a62c4", 14, 0.45)
    return _drink_out(c, tail, (0, 0.395, 0.04))


def coral_cooler():
    c = glass("#ff4f4a", foam="#ffa86a", layers=[(0.36, "#ffd53a")], straw=None)
    c.put(_drink_band("#ffd53a", lambda a: 0.1, _drink_waves(0.132, 0.02, 5))).put(_drink_band("#ffa86a", _drink_waves(0.262, 0.012, 6, 2), lambda a: 0.3))
    _drink_shine(c)
    _drink_top(c, (ice(2, 0.03, 3, 0.031), -0.055, -0.062, 0, -0.012), (strawberry(0.052), 0.03, -0.078, 165, 0.0))
    _drink_out(c, pineapple(0.1, 0.02), (0.148, 0.35, 0.026), pitch=-62, yaw=-14)
    return _drink_out(c, coral(0.265, "#f0343e", 0, 4, 0.125), (-0.045, cup_top() - 0.03, 0.03), yaw=10)


def _palm_tree(h=0.17, length=0.12, n=7, bend=0.04):
    """A palm tree."""
    t = np.linspace(0, 1, 9)
    c = Clay().tube(np.stack([bend * t ** 1.6, h * t, 0 * t], 1), [0.016 - 0.006 * k + 0.0025 * (i % 2) for i, k in enumerate(t)], ["#a8713a", "#c08a4a"] * 4 + ["#a8713a"], 8, 0.3)
    for i in range(n):
        c.leaf((bend, h - 0.004, 0), length, length * 0.42, ("#3fa53a", "#5cbf45", "#2f8f38")[i % 3], "#b6e07a", yaw=i * 360 / n + 14, pitch=-22 + 8 * (i % 2), curl=0.42, gloss=0.4)
    return c


def island_sunset():
    c = glass("#ffd53a", foam="#ffb42e", layers=[(0.3, "#ff5f16"), (0.6, "#ff961c")], straw=None)
    c.put(_drink_band("#ff961c", lambda a: 0.075, _drink_waves(0.108, 0.02, 6))).put(_drink_band("#ffd53a", lambda a: 0.17, _drink_waves(0.204, 0.02, 6, 1.5)))
    _drink_shine(c)
    sand = Clay().put(pineapple(0.08, 0.036), scale=(1, 1, 0.9))
    _drink_top(c, (sand, 0.022, -0.02, 0, 0.002), (ice(1, 0.0, 3, 0.03), -0.078, -0.045, 20, -0.012))
    _drink_out(c, _two_faced(_far_half_slice(orange(0.135, 0.012), 0.132, 0.012, "#ffb84a")), (-0.03, 0.345, 0.07), pitch=-68)
    return _drink_out(c, _palm_tree(0.165, 0.115, bend=0.05), (0.02, cup_top() + 0.03, -0.02))


def _melon_bitten(r=0.13, h=0.03, wide=0.72):
    """A slice of watermelon standing on nothing yet: its tip is bitten off, the marks of the teeth show."""
    a = np.linspace(-wide, wide, 25)
    bite = [r * (0.36 + 0.09 * abs(math.sin(4.4 * t + 0.3)) + 0.12 * t) for t in a]
    line = lambda f: [(q * math.sin(t), q * math.cos(t)) for t, q in zip(a, f)]
    c = _flat_cut([line(bite), line([r * 0.78] * 25), line([r * 0.87] * 25), line([r] * 25)], ["#ff3f45", "#fff4dc", "#2f8f3f"], h, 0.5)
    for x, z in ((-0.36, 0.55), (-0.1, 0.62), (0.16, 0.66), (0.4, 0.52), (0.02, 0.5)):
        c.ball((x * r, h, z * r), (r * 0.035, r * 0.02, r * 0.06), "#2a1a16", 1, gloss=0.8)
    return c


def shark_bite():
    c = glass("#f0283a", foam="#ffd9dc", straw=None)
    saw = lambda a, k=0.0: 1 - abs((a * 11 / TAU + k) % 1 * 2 - 1)
    c.put(_drink_band("#7d0f22", lambda a: 0.17, lambda a: 0.285, 110)).put(_drink_band("#ffffff", lambda a: 0.274 - 0.07 * saw(a), lambda a: 0.285, 110, out=1.014)).put(_drink_band("#ffffff", lambda a: 0.15, lambda a: 0.155 + 0.06 * saw(a, 0.5), 110, out=1.014))
    _drink_shine(c)
    _drink_top(c, (_drink_foam("#ffd9dc", 0.04, 2), 0, 0), (strawberry(0.048), -0.062, -0.052, 160, 0.03), (ice(2, 0.03, 3, 0.03), 0.05, -0.06, 0, 0.012))
    _drink_out(c, _melon_bitten(0.14), (0.118, 0.33, -0.012), pitch=-68, yaw=-26)
    return _drink_out(c, fin(0.185, "#6595c2"), (-0.034, cup_top() + 0.02, 0.03), yaw=8)


def octopus_ink():
    c = glass("#35185f", foam="#7a46b4", layers=[(0.3, "#1c0c38")], straw=None)
    c.put(_drink_band("#54298c", _drink_waves(0.12, 0.022, 5), _drink_waves(0.17, 0.02, 5, 1.0)))
    _drink_seen(c, *[(Clay().ball((0, 0, 0), (0.026, 0.012, 0.026), colour, 2, gloss=1.0), a, y) for a, y, colour in ((-20, 0.1, "#8d44b4"), (14, 0.066, "#4256a8"), (22, 0.15, "#8d44b4"), (180, 0.12, "#8d44b4"))])
    _drink_shine(c)
    _drink_top(c, (blueberry(0.03, 1), -0.03, -0.087), (ice(1, 0, 3, 0.027), 0.032, -0.083, 24, -0.004),
               *[] if food.DISHES else [(Clay().ball((0, 0.02, 0), 0.034, "#8d44b4", 2, gloss=1.0), x, z) for x, z in ((-0.04, 0.0), (0.04, 0.0), (0.0, 0.06))])
    skin, pale = "#b04fd6", "#f3d0ff"
    head = Clay().ball((0, 0.075, 0), (0.095, 0.1, 0.09), skin, 3, gloss=0.9).put(eyes(0.029, 0.078), (0, 0.08, -0.068), pitch=-28).put(smile(0.042, "#5a1a78", 0.005), (0, 0.045, -0.083), pitch=-62)
    head.tube([(0, 0.17, 0), (0.004, 0.2, 0.004), (0.018, 0.222, 0.008)], [0.012, 0.009, 0.011], "#7a8a34", 7).leaf((0.0, 0.176, 0.0), 0.11, 0.085, "#5cb83c", yaw=62, pitch=-14, curl=0.25)
    _drink_out(c, head, (0, cup_top() + 0.01, 0.03))
    for a in (-146, -104, -76, -46, 46, 76, 104, 146):
        s, k = math.sin(math.radians(a)), -math.cos(math.radians(a))
        path = curve([(0.05 * s, 0.31, 0.05 * k + 0.02), (0.115 * s, 0.35, 0.115 * k + 0.01), (0.165 * s, 0.335, 0.165 * k), (0.17 * s, 0.26, 0.17 * k), (0.185 * s, 0.215, 0.185 * k), (0.215 * s, 0.215, 0.215 * k), (0.213 * s, 0.245, 0.213 * k)], 14)
        arm = Clay().tube(path, [0.027 * (1 - 0.72 * t) for t in np.linspace(0, 1, 14)], skin, 7, 0.6)
        for j in range(4, 13, 2):
            q = 0.027 * (1 - 0.72 * j / 13)
            arm.ball(path[j] + np.array([0.0, 0.0, -1.0]) * q * 0.86, q * 0.42, pale, 1, gloss=0.5)
        if abs(a) == 104:  # a berry on the tip of each
            arm.put(blueberry(0.029, 3) if a < 0 else Clay().ball((0, 0.026, 0), 0.029, "#6a2690", 2, gloss=1.0), path[-1] + np.array([0, 0.002, 0]))
        _drink_out(c, arm, (0, 0, 0))
    return c


def _shell_half(r, colour, rib, lining, h=0.05):
    """One half of a scallop shell, to be seen from both sides."""
    p, n, col, _ = scallop(r, colour, rib, h, 6).arrays()
    return Clay().add(p, n, col, 0.45).add(p - n * 0.0015, -n, col * 0.6 + rgb(lining) * 0.4, 0.6)


def pearl_milkshake():
    """Blueberries are the pearls: at the bottom of the glass as in bubble tea."""
    c = glass("#ffdc52", foam="#fffdf4", layers=[(0.32, "#ffc22e")], straw=None)
    c.put(_drink_band("#fffdf4", _drink_waves(0.236, 0.022, 6), lambda a: 0.3))
    _drink_seen(c, *[(Clay().slice((0, 0, 0), 0.036, 0.004, [(0.22, "#e8b23a"), (0.7, "#fff6c8"), (1, "#ffe98a")], 12), a, y) for a, y in ((-22, 0.135), (24, 0.185), (180, 0.15))],
                *[(Clay().ball((0, 0, 0), (0.019, 0.004, 0.019), "#4256a8", 1, gloss=1.0), 26 * i + 13 * (row % 2), 0.036 + 0.033 * row) for row, n in ((0, 14), (1, 14)) for i in range(n)])
    _drink_shine(c)
    coin = Clay().put(Clay().slice((0, 0, 0), 0.042, 0.018, [(0.22, "#e8b23a"), (0.7, "#fff6c8"), (1, "#ffe068")], 14, rim="#ffd02e"), pitch=-26)
    _drink_top(c, (_drink_foam("#fffdf4", 0.04, 3), 0, 0), (coin, -0.056, -0.052, 20, 0.022), (coin, 0.008, -0.078, 0, 0.016), (blueberry(0.028, 1), 0.066, -0.066, 0, 0.02), (ice(1, 0, 4, 0.028), 0.085, -0.02, 30, 0.004))
    up, low = (_shell_half(r, "#8deafc", "#1fb2e6", "#ffffff") for r in (0.135, 0.086))
    shell = Clay().put(low, (0, 0.066, -0.004), pitch=168).put(up, (0, 0.114, 0.104), pitch=-114, yaw=180).ball((0, 0.082, 0.002), 0.048, "#fff4fb", 3, gloss=1.0)
    return _drink_out(c, shell, (0, cup_top() + 0.02, 0.02))


def _strawberry_fish(size=0.052):
    """A strawberry that swims along +z: its leaves are the tail."""
    c = Clay().ball((0, size * 0.72, 0), (size * 0.78, size * 0.74, size * 1.12), "#f0283a", 2, 0.02, 1, gloss=0.7, spots=("#ff8d7a", 0.1))
    for yaw in (150, 172, 195, 215):
        c.leaf((0, size * 0.75, -size * 0.85), size * 0.95, size * 0.5, "#4fb63c", yaw=yaw, pitch=-14, curl=0.25, n=4)
    return c


def whirlpool_shake():
    n, served = 36, food.DISHES
    c = glass("#ff4f7d", foam="#ff4f7d", straw=None)
    paint = lambda *deep: np.array([[mix(("#ff4f7d", "#fff4ec", "#ffc928")[i // 6 % 3], "#8f1240", k) for k in deep] for i in range(n)])
    y, a = np.linspace(0.014, 0.286, 15), np.linspace(0, TAU, n + 1)[:, None]
    turn = a + 5.2 * y
    c.grid(np.stack([_drink_wall(y) * 1.02 * np.cos(turn), y * np.ones_like(turn), _drink_wall(y) * 1.02 * np.sin(turn)], 2), paint(*[0] * 14), 0.8, normals=np.stack([np.cos(turn), 0 * turn + 0.45, np.sin(turn)], 2) / 1.0966)
    r, y = np.array([0.122, 0.142, 0.158, 0.163, 0.153, 0.133, 0.107, 0.081, 0.057, 0.037, 0.021, 0.006]), np.array([0.03, 0.062, 0.09, 0.114, 0.13, 0.124, 0.1, 0.072, 0.046, 0.024, 0.01, 0.004])
    r, y, lean = r * (1 if served else 0.8), y * (1 if served else 0.6), np.interp(range(12), (0, 3), (0, 0.45 if served else 0))  # it leans to the chef
    at = lambda b: np.stack(np.broadcast_arrays(r * np.cos(b), cup_top() + y + lean * r * np.sin(b), r * np.sin(b)), -1)
    c.grid(at(a - 3.0 * np.linspace(0, 1, 12) ** 1.3), paint(0, 0, 0, 0, 0, 0, 0.1, 0.25, 0.4, 0.6, 0.8), 0.6)
    for t, m, inwards in ((232, _strawberry_fish(), 40), (32, _strawberry_fish(), 85), (325, banana(0.045, 0.016), 0), (112, ice(1, 0, 3, 0.028), 0)):  # they are carried round
        if inwards:
            m.put(eyes(0.0165, 0.046), (0.006, 0.064, 0.03), yaw=t + inwards, pitch=-12 - 22 * math.sin(math.radians(t)))
        c.put(Clay().put(m, (0, 0.006, 0), roll=-30), at(math.radians(t))[5 if served else 7], yaw=-t - inwards, pitch=22 * math.cos(math.radians(t)) * served, scale=1 if served else 0.7)
    for i, t in enumerate((76, 92, 134, 152, 170, 190, 272, 290, 350, 5)):  # its crest foams
        c.ball(at(math.radians(t))[4], (0.017, 0.022, 0.014)[i % 3], "#ffffff", 2, gloss=0.5)
    return c


def _chunk_of_pineapple(r=0.062, h=0.038):
    return Clay().slice((0, 0, 0), r, h, [(0.35, "#fff0a0"), (1, "#ffd21f")], 3, rim="#f0ab12", gloss=0.5)


def _pineapple_half(length, r, colours=("#f0b02c", "#b86a14")):
    """The lower half of a pineapple along x, its cut on top at y = 0: rind in diamonds, a thorn on each."""
    n, m, c = 8, 9, Clay()
    at = lambda i, j, k=1.0: (lambda x, b: (x * length / 2, -r * k * (1 - abs(x) ** 2.8) ** 0.5 * math.sin(b), -r * k * (1 - abs(x) ** 2.8) ** 0.5 * math.cos(b)))(math.sin(math.pi * (max(0, min(m, j)) / m - 0.5)), math.pi * max(0, min(n, i)) / n)
    for i in range(n + 1):
        for j in range(m + 1):
            if (i + j) % 2 == 0:
                q, mid = [np.array(at(i + u, j + v)) for u, v in ((-1, 0), (0, 1), (1, 0), (0, -1))], np.array(at(i, j, 1.1))
                for p1, p2 in zip(q, q[1:] + q[:1]):
                    nn = np.cross(p2 - p1, mid - p1)
                    if np.linalg.norm(nn) > 1e-9:
                        nn = nn / np.linalg.norm(nn) * (1 if nn @ mid > 0 else -1)
                        inner = [p1 * 0.25 + mid * 0.75, p2 * 0.25 + mid * 0.75]
                        c.add([p1, p2, inner[1], p1, inner[1], inner[0]], [nn] * 6, colours[1], 0.3).add([inner[0], inner[1], mid], [nn] * 3, colours[0], 0.5)
    rim = [[at(i, j, 1 if j % 2 else 1.1) for j in range(m + 1)] for i in (0, n)]
    return c.grid(rim, "#ffe768", 0.5, normals=np.tile((0.0, 1.0, 0.0), (2, m + 1, 1)))


def treasure_colada():
    c = glass("#fff0a8", foam="#fffdf4", layers=[(0.28, "#ffb81c"), (0.52, "#ffd53a")], straw=None)
    c.put(_drink_band("#ffd53a", lambda a: 0.07, _drink_waves(0.1, 0.016, 6))).put(_drink_band("#fffdf4", _drink_waves(0.236, 0.02, 6), lambda a: 0.3))
    _drink_shine(c)
    _drink_top(c, (_drink_foam("#fffdf4", 0.03, 3), 0, 0), (ice(1, 0, 3, 0.027), 0.07, -0.074, 20, 0.0), (_chunk_of_pineapple(0.046, 0.032), -0.045, -0.078, 20, 0.012), *[] if food.DISHES else [(pineapple(0.07, 0.03), 0, 0.02, 0, 0.012)])
    half = lambda inside_: Clay().put(_pineapple_half(0.25, 0.085)).put(Clay().lathe([(0.102, 0.001), (0.102, 0.004), (0, 0.004)], inside_, 24, squash=0.68, gloss=0.5))
    chest = Clay().put(half("#c9760e"), (0, 0.1, 0)).put(half("#f0a51a"), (0, 0.142, 0.1), pitch=-70)
    for i, (x, _, z, yaw) in enumerate(scatter(10, 0.08, 3)):
        chest.put(banana(0.038, 0.013), (x, 0.109 + 0.014 * (i % 3), z * 0.62), yaw=yaw, pitch=(i % 4 - 1.5) * 13, roll=(i % 3 - 1) * 15)
    for i, a in enumerate((58, 76, 94, 112, 130)):
        chest.leaf((0.11, 0.1, 0.0), 0.12, 0.045, ("#3fa53a", "#5cbf45")[i % 2], "#b6e07a", yaw=a, pitch=-26 - 10 * (i % 2), curl=0.15)
    flag = Clay().tube([(0, -0.12, 0), (0, 0.12, 0)], 0.005, "#a8713a", 6).ball((0, 0.122, 0), 0.009, "#ffd23a", 1, gloss=1.0)
    flag.put(_flat_cut([[(0, 0.11), (0.0, 0.035)], [(-0.045, 0.1), (-0.045, 0.045)], [(-0.1, 0.075), (-0.1, 0.07)]], ["#e8283c", "#e8283c"], 0.005), (0, 0, 0), pitch=-90)
    return _drink_out(_drink_out(c, chest, (-0.015, cup_top() + 0.004, 0.0)), flag, (0.122, 0.42, 0.045), roll=8, yaw=180)


def _lightning_flash(size=0.2, colour="#ff9414", h=0.012):
    """A flash of lightning, lying flat, its point to the chef."""
    left, right = ((0.02, 1.0), (-0.28, 0.42), (0.0, 0.46), (-0.18, 0.0)), ((0.34, 1.0), (0.12, 0.62), (0.4, 0.66), (-0.14, 0.0))
    fine = lambda side: np.stack([np.interp(np.linspace(0, 3, 13), range(4), [p[i] * size for p in side]) for i in (0, 1)], 1)
    a, b = fine(left), fine(right)
    return _flat_cut([a + (b - a) * k / 4 for k in range(5)], [colour] * 4, h, 0.6)


def _storm_wave(size=0.2, depth=0.13):
    """A breaking wave that stands along x and curls to the right, its crest of crushed ice."""
    n = 20
    out, inn = curve([(-0.6, -0.05), (-0.62, 0.36), (-0.44, 0.76), (-0.08, 1.02), (0.32, 1.0), (0.6, 0.74), (0.62, 0.42)], n), curve([(0.34, -0.05), (0.1, 0.16), (-0.02, 0.4), (0.06, 0.62), (0.24, 0.72), (0.42, 0.64), (0.58, 0.42)], n)
    mid, half, deep = (out + inn) / 2, (out - inn) / 2, depth / size / 2 * np.linspace(1, 0.35, n) ** 0.7
    b = np.linspace(0, TAU, 25)
    pts = [[(*(mid[i] + half[i] * math.cos(q)), deep[i] * math.sin(q)) for i in range(n)] for q in b]
    nor = np.array([[(*(half[i] * math.cos(q) / max(1e-4, half[i] @ half[i])), math.sin(q) / deep[i]) for i in range(n)] for q in b])
    c = Clay().grid(np.array(pts) * size, np.array([[rgb(("#2447b0", "#2447b0", "#5b95ea", "#1b3590", "#1b3590", "#5b95ea")[i % 6])] * (n - 1) for i in range(24)]), 0.7, normals=nor / np.linalg.norm(nor, axis=2, keepdims=True))
    for i in range(6, n):
        for z in (-0.72, 0.1) if i % 2 else (-0.3, 0.72):
            c.ball((out[i][0] * size, out[i][1] * size, deep[i] * z * size), size * (0.115 + 0.045 * ((i * 7) % 5) / 4), "#f2fbff", 2, 0.04, i, gloss=0.6, spots=("#c9eafb", 0.16))
    return c


def deep_sea_storm():
    c = glass("#6a35b0", foam="#4a72d6", layers=[(0.42, "#16246a")], straw=None)
    c.put(_drink_band("#6a35b0", _drink_waves(0.125, 0.026, 5), lambda a: 0.2))
    _drink_seen(c, *[(Clay().put(_lightning_flash(0.225, "#ff9c1a", 0.004)), a, 0.035) for a in (4, 184)])
    _drink_shine(c)
    _drink_top(c, (_grape(0.03), -0.078, -0.05), (_grape(0.03), -0.03, -0.085), (blueberry(0.028), 0.028, -0.086), (ice(1, 0, 3, 0.027), 0.082, -0.048, 20, -0.01))
    _drink_out(c, _two_faced(orange(0.1, 0.01)), (0.115, 0.385, 0.066), pitch=-66, yaw=-10)
    return _drink_out(c, _storm_wave(0.22), (-0.02, cup_top() - 0.006, 0.02))


def _melon_spike(size=0.05):
    """A tiny slice of watermelon that points along +z."""
    at = lambda z, w: [(-w * size, z * size), (0, (z - 0.12 * (w > 0.3)) * size), (w * size, z * size)]
    return _flat_cut([at(0, 0.55), at(0.16, 0.5), at(0.26, 0.45), at(1.1, 0.02)], ["#2f8f3f", "#f6fbdc", "#ff3f4c"], size * 0.36, 0.5)


def sea_dragon_fizz():
    c = glass("#5cc64a", foam="#d9f7a6", layers=[(0.44, "#6c2ba0")], straw=None)
    c.put(_drink_band("#5cc64a", _drink_waves(0.13, 0.024, 5), lambda a: 0.2))
    rnd = random.Random(2)
    _drink_seen(c, *[(Clay().ball((0, 0, 0), (q, 0.004, q), "#f2ffd8", 1, gloss=1.0), 137.5 * i, 0.03 + 0.24 * i / 19) for i in range(20) for q in (0.006 + 0.005 * rnd.random(),)])
    _drink_shine(c)
    _drink_top(c, (_drink_foam("#d9f7a6", 0.03, 5, 6, "#f2ffd8"), 0, 0), (_grape(), -0.07, -0.05, 0, 0.012), (_grape(), -0.02, -0.085, 0, 0.008), (Clay().put(_two_faced(Clay().put(melon(0.105), scale=(1, 0.5, 1))), pitch=-58), -0.05, 0.012, -20, 0.024), (ice(1, 0, 3, 0.03), 0.04, -0.06, 20, 0.01))
    hold = lambda turn, y, off: ((_drink_wall(y) + off) * math.sin(math.radians(turn)), y, -(_drink_wall(y) + off) * math.cos(math.radians(turn)))  # beside the glass
    way = curve([hold(-28, 0.172, 0.018), hold(-36, 0.150, 0.018), hold(-26, 0.124, 0.018), hold(0, 0.118, 0.02), hold(26, 0.134, 0.024), hold(46, 0.168, 0.028), hold(57, 0.215, 0.032), hold(63, 0.27, 0.036),
                    (0.158, 0.325, -0.066), (0.152, 0.372, -0.06), (0.13, 0.412, -0.055), (0.114, 0.44, -0.055), (0.106, 0.465, -0.055)], 36)
    fat = np.interp(np.linspace(0, 1, 36), (0, 0.2, 0.36, 0.55, 0.68, 0.8, 0.9, 1), (0.007, 0.012, 0.017, 0.029, 0.037, 0.032, 0.025, 0.027))
    d = Clay().tube(way, fat, ["#2f9440", "#2f9440", "#86d65c"] * 12, 9, 0.5)
    side = np.gradient(way, axis=0)
    side = np.stack([-side[:, 1], side[:, 0], 0 * side[:, 0]], 1) / np.linalg.norm(side[:, :2], axis=1, keepdims=True)  # to the left of the way up: the belly
    k = slice(17, 34)
    d.tube((way + side * fat[:, None] * 0.42 + np.array([0, 0, -1]) * fat[:, None] * 0.42)[k], fat[k] * 0.68, (["#f4fbd0", "#d3ec94"] * 9)[:17], 7, 0.4)
    for i in (15, 19, 23, 27, 30, 33):
        p, s = way[i] - side[i] * fat[i] * 0.8, side[i]
        d.put(_stood_up(_melon_spike(0.046 + 0.014 * (17 < i < 32)), -s), p)
    head = Clay().ball((0, 0, 0), (0.04, 0.034, 0.036), "#2f9440", 3, gloss=0.5).tube([(-0.02, -0.004, 0), (-0.052, -0.014, -0.006), (-0.078, -0.02, -0.01)], [0.024, 0.017, 0.02], "#86d65c", 9, 0.5).ball((-0.08, -0.02, -0.01), (0.012, 0.02, 0.02), "#86d65c", 2, gloss=0.5)
    head.put(eyes(0.02, 0.046), (-0.004, 0.012, -0.022), pitch=-34)
    for r, s in ((-20, 0.04), (14, 0.05), (46, 0.042)):
        head.put(_stood_up(_melon_spike(s), (math.sin(math.radians(r)), math.cos(math.radians(r)), 0)), (0.02 * math.sin(math.radians(r)), 0.024, 0.008))
    d.put(head, (0.094, 0.472, -0.055))
    d.leaf((0.155, 0.325, -0.09), 0.075, 0.055, "#86d65c", "#f4fbd0", yaw=118, pitch=-20, curl=0.2, wave=0.05)
    return _drink_out(c, d, (0, 0, 0))


def _stood_up(m, up):
    """What lies on y = 0 and points along +z, stood up so that it points along up (x, y) and its top looks to the chef."""
    return Clay().put(Clay().put(m, pitch=-90), roll=-math.degrees(math.atan2(up[0], up[1])))


def _banana_dolphin():
    """A dolphin that jumps to the left out of the glass: a banana, peeled below, its stalk slit open as the beak, a grape in it."""
    n, m = 14, 10
    way = curve([(0.17, 0.0, 0), (0.16, 0.09, 0), (0.11, 0.175, 0), (0.03, 0.222, 0), (-0.055, 0.215, 0), (-0.115, 0.175, 0)], n)
    fat = np.interp(np.linspace(0, 1, n), (0, 0.25, 0.55, 0.8, 0.92, 1), (0.02, 0.036, 0.05, 0.05, 0.044, 0.03))
    c, b, side = Clay(), np.linspace(0, TAU, m + 1), np.array([0.0, 0.0, 1.0])
    d = np.gradient(way, axis=0)
    back = np.stack([d[:, 1], -d[:, 0], 0 * d[:, 0]], 1) / np.linalg.norm(d, axis=1, keepdims=True)
    nor = np.array([[back[i] * math.cos(q) + side * math.sin(q) for i in range(n)] for q in b])
    c.grid(way + nor * fat[None, :, None], np.array([[rgb("#ffd01f" if math.cos((q + p) / 2) > -0.35 else "#fff4cf")] * (n - 1) for q, p in zip(b, b[1:])]), 0.5, normals=nor)
    c.ball(way[-1], 0.031, "#ffd01f", 2, gloss=0.5)
    for jaw, r in (([(-0.115, 0.184, 0), (-0.16, 0.182, 0), (-0.198, 0.19, 0)], 0.021), ([(-0.112, 0.158, 0), (-0.152, 0.126, 0), (-0.19, 0.108, 0)], 0.018)):
        c.tube(jaw, [r, r * 0.8, r * 0.62], ["#ffd01f", "#8a6a1c", "#8a6a1c"], 7, 0.4)
    c.ball((-0.205, 0.148, -0.012), 0.032, "#8d44b4", 2, gloss=1.0)
    c.put(eyes(0.0195, 0.05), (-0.09, 0.222, -0.028), pitch=-38, yaw=6)
    c.put(fin(0.08, "#f5b916"), (0.055, 0.258, 0), roll=-14)
    for s in (-1, 1):
        c.leaf((-0.02, 0.17, s * 0.04), 0.1, 0.05, "#f5b916", "#ffd01f", yaw=90 + s * 62, pitch=26, curl=0.05, n=4)
    return c


def banana_dolphins():
    c = glass("#b57ae0", foam="#ecd8ff", layers=[(0.34, "#ffd53a")], straw=None)
    c.put(_drink_band("#ffd53a", lambda a: 0.1, _drink_waves(0.13, 0.024, 5))).put(_drink_band("#ecd8ff", _drink_waves(0.25, 0.018, 6, 2), lambda a: 0.3))
    _drink_shine(c)
    _drink_top(c, (_drink_foam("#ecd8ff", 0.03, 3), 0, 0), (_grape(), -0.075, -0.045, 0, 0.012), (_grape(), -0.03, -0.085, 0, 0.008), (_grape(), 0.03, -0.08, 0, 0.01), (ice(1, 0, 3, 0.028), 0.08, -0.045, 20, 0.004),
               *[] if food.DISHES else [(banana(0.042, 0.016), x, z, 0, 0.02) for x, z in ((-0.03, 0.02), (0.045, 0.03), (0.0, 0.08))])
    for x, y, z in ((0.045, 0.025, 0.06), (0.0, -0.045, -0.035)):
        _drink_out(c, _banana_dolphin(), (x, cup_top() + y, z), pitch=18, scale=0.84)
    return c


def _melon_shark():
    """A shark cut from a watermelon, fruit in its wide open mouth."""
    centre, size, lift, n = np.array([0.0, 0.137, -0.02]), np.array([0.235, 0.137, 0.235]), math.radians(42), 48
    ahead, right, over = np.array([0, math.sin(lift), -math.cos(lift)]), np.array([1.0, 0, 0]), np.array([0, math.cos(lift), math.sin(lift)])
    at = lambda t, q, k=1.0: centre + size * k * (ahead * math.cos(t) + math.sin(t) * (right * math.cos(q) + over * math.sin(q)))
    lip = lambda q: 1 / math.hypot(math.cos(q) / math.radians(62), math.sin(q) / math.radians(46 if math.sin(q) > 0 else 44))  # how far the mouth is open that way
    rind = lambda i, j: "#f3f9d2" if j == 0 or 0.62 * n < i < 0.88 * n and j < 5 else "#8ad75e" if i // 2 % 3 == 2 else "#1f7f3c"
    outward = lambda p: ((p - centre) / size ** 2) / np.linalg.norm((p - centre) / size ** 2)
    qs = np.linspace(0, TAU, n + 1)
    skin = [[at(lip(q) + (math.pi - lip(q)) * v, q) for v in np.linspace(0, 1, 11)] for q in qs]
    c = Clay().grid(skin, np.array([[rgb(rind(i, j)) for j in range(10)] for i in range(n)]), 0.6, normals=np.array([[outward(p) for p in row] for row in skin]))
    c.grid([[at(lip(q), q, k) for k in (1.0, 0.88)] for q in qs], "#f3f9d2", 0.5, normals=np.tile(ahead, (n + 1, 2, 1)))
    deep = centre + ahead * 0.03
    c.grid([[deep + (at(lip(q), q, 0.88) - deep) * k for k in (1.0, 0.0)] for q in qs], "#e01f36", 0.5, normals=np.tile(ahead, (n + 1, 2, 1)))
    for i in range(17):  # its teeth
        p = at(lip(TAU * (i + 0.5) / 17), TAU * (i + 0.5) / 17, 0.94)
        to = centre + ahead * 0.09 - p
        c.tube([p - to * 0.05, p + to / np.linalg.norm(to) * 0.03 + ahead * 0.008, p + to / np.linalg.norm(to) * 0.058 + ahead * 0.012], [0.026, 0.0145, 0.001], "#ffffff", 6, 0.6)
    half, bit = _far_half_slice(orange(0.066, 0.034), 0.064, 0.034, "#ffb84a"), _chunk_of_pineapple()
    fruit = lay(Clay(), (half, -0.062, 0.018, 24, 0.012), (bit, 0.006, 0.05, 40, 0.0), (half, 0.066, 0.02, -30, 0.014), (bit, -0.075, -0.035, 10, 0.004), (half, 0.004, -0.042, 0, 0.02), (bit, 0.075, -0.038, -20, 0.006))
    c.put(fruit, centre + ahead * 0.06, pitch=-(90 - 42))
    c.put(eyes(0.041, 0.2), (0, 0.245, -0.06), pitch=-24)
    c.put(Clay().put(fin(0.14, "#1f7f3c"), yaw=90), (0.02, 0.236, 0.09), roll=42)
    for k in (-1, 1):
        c.put(paddle([(k * 0.18, -0.05), (k * 0.26, -0.03), (k * 0.31, 0.05)], [0.058, 0.05, 0.01], "#1f7f3c"), (0, 0.02, 0))
    tail = Clay().put(fluke(0.15, "#1f7f3c"), yaw=40)
    return Clay().put(c, yaw=32).put(tail, (0.135, 0.16, 0.165), pitch=-42)


def watermelon_shark():
    """The drink is a slice of watermelon that stands on its rind."""
    c = glass("#ff4a50", foam="#ffd9dc", layers=[(0.2, "#2f8f3f"), (0.3, "#f3f9d2")], straw=None)
    _drink_seen(c, *[(Clay().ball((0, 0, 0), (0.009, 0.0025, 0.015), "#2a1a16", 1, gloss=0.8), 137.5 * i, 0.13 + 0.12 * (i % 5) / 4) for i in range(17)])
    _drink_shine(c)
    half, bit = _far_half_slice(orange(0.05, 0.022), 0.048, 0.022, "#ffb84a"), _chunk_of_pineapple(0.05, 0.03)
    _drink_top(c, (_drink_foam("#ffd9dc", 0.03, 3), 0, 0), (bit, -0.075, -0.05, 20, 0.012), (ice(1, 0, 3, 0.028), 0.08, -0.05, 20, 0.004), (half, 0.0, -0.09, 0, 0.012),
               *[] if food.DISHES else [(half, 0.03, 0.02, 30, 0.014), (bit, -0.03, 0.05, 40, 0.014)])
    return _drink_out(c, _melon_shark(), (0, cup_top() + 0.004, 0.015), scale=0.66)


# ---- 5 from the fryer
_FRY_TONES = ("#eda63a", "#f3b24a", "#e59a30")  # batter fried golden
_FRY_CRUMBS = ("#ffd587", "#c9761f", "#f7bf55")
_FRY_PRAWN, _FRY_PRAWN_PALE, _FRY_PRAWN_TAIL = "#f4693f", "#ffd9c4", "#ec3f27"
_FRY_CHEESE, _FRY_KELP, _FRY_MOUTH = "#ffb91c", "#1f6430", "#5a2418"


# -- parts


def _fry_sheet(pts, colours, gloss=0.4, seen=(0, 1, 0), thick=0.004):
    """A thin crisp sheet of points (u, v, 3) that can be seen from both sides; seen: where its first side looks."""
    pts = np.asarray(pts, float)
    n = np.cross(np.gradient(pts, axis=1), np.gradient(pts, axis=0))
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    n = n * (1 if (n @ np.asarray(seen, float)).sum() > 0 else -1)
    return Clay().grid(pts, colours, gloss, normals=n).grid(pts - n * thick, colours, gloss, normals=-n)


def _fry_crumbs(spots, size=0.014, seed=0, colours=_FRY_CRUMBS, high=0.6, n=4):
    """A crumb at each of spots [(point, normal)]."""
    c, rnd = Clay(), random.Random(seed)
    for p, up in spots:
        p, up, s = np.asarray(p, float), np.asarray(up, float) / np.linalg.norm(up), size * rnd.uniform(0.8, 1.3)
        d = np.cross(up, [rnd.gauss(0, 1) for _ in range(3)])
        d /= np.linalg.norm(d)
        q = [d * math.cos(a) + np.cross(up, d) * math.sin(a) * 0.8 for a in np.linspace(0, TAU, n, endpoint=False)]
        c.add([(p + up * s * high, p + q[i] * s, p + q[i - 1] * s) for i in range(n)], [(up, (q[i] + up) * 0.7, (q[i - 1] + up) * 0.7) for i in range(n)], rnd.choice(colours), 0.3)
    return c


def _in_batter(path, r, seed=0, crumbs=40, n=9, flat=1.0, rough=0.05, crumb=0.014, seen=(0, 1, 0)):
    """Something fried along path (k, 3), r: how thick at each point, flat: its height to its width. Its crumbs lie on the side that is seen."""
    rnd, path, k = random.Random(seed), np.asarray(path, float), len(path)
    r = np.broadcast_to(np.asarray(r, float), k)
    t = np.gradient(path, axis=0)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    side = np.cross((0, 1, 0), t)
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    up = np.cross(t, side) * flat
    pts = [[path[i] + (side[i] * math.cos(a) + up[i] * math.sin(a)) * r[i] * (1 + rnd.uniform(-rough, rough)) for i in range(k)] for a in np.linspace(TAU, 0, n, endpoint=False)]
    c, spots = Clay().grid(pts, [[rgb(rnd.choice(_FRY_TONES)) for _ in range(k - 1)] for _ in range(n)], 0.4, wrap_u=True), []
    while len(spots) < crumbs:
        s, a = rnd.uniform(0.35, k - 1.35), rnd.uniform(0, TAU)
        i, f = int(s), s % 1
        at = lambda q: q[i] * (1 - f) + q[i + 1] * f
        out = at(side) * math.cos(a) + at(up) * math.sin(a)
        if out @ seen > -0.1:
            spots.append((at(path) + out * at(r), at(side) * math.cos(a) * flat + at(up) * math.sin(a) / flat))
    return c.put(_fry_crumbs(spots, crumb, seed))


def _fry_veil(root, tip, ribs=6, wave=0.012, colours=("#ff8f24", "#ffb63f"), edge="#d4541a"):
    """A flowing fin between root(u) and tip(u), u from 0 to 1, its side to the chef: ribs, another colour at its edge."""
    pts = []
    for u in np.linspace(0, 1, 2 * ribs + 1):
        a, b = np.asarray(root(u), float), np.asarray(tip(u), float)
        pts.append([a + (b - a) * v + np.array((0, 0, wave * v * math.sin(u * ribs * math.pi) - 0.02 * v * v)) for v in (0, 0.45, 0.9, 1)])
    return _fry_sheet(pts, np.array([[rgb(edge if j == 2 else colours[i % 2]) for j in range(3)] for i in range(2 * ribs)]), 0.5, (0, 0, -1))


def _prawn_tail(size=0.085):
    """The red tail of a prawn, a fan along +z."""
    c = Clay()
    for d in (-38, 0, 38):
        c.put(Clay().tube([(0, 0, size * q) for q in (0, 0.35, 0.72, 1)], [size * w for w in (0.12, 0.21, 0.25, 0.05)], [_FRY_PRAWN_TAIL, _FRY_PRAWN_TAIL, "#d4351f"], 6, 0.6), yaw=d, scale=(1, 0.4, 1))
    return c


def _fried_prawn(length=0.24, fat=0.042, seed=0, crumbs=20, tail=0.09, curl=0.0):
    """A prawn in batter, straight along +z or curled (by the angle curl) to the right. Its own colour shows before its red tail."""
    r = length / curl if curl else 0
    at = lambda q: (r * (math.cos(curl * (q - 0.5)) - math.cos(curl / 2)), fat, r * (math.sin(curl * (q - 0.5)) + math.sin(curl / 2))) if curl else (0, fat, length * q)
    c = _in_batter([at(q) for q in np.linspace(0, 1, 10)], fat * np.array((0, 0.72, 0.96, 1.05, 1.06, 1.02, 0.95, 0.87, 0.78, 0.55)), seed, crumbs, 8)
    c.tube([at(0.94), at(1.02), at(1.12)], [fat * 0.68, fat * 0.6, fat * 0.42], [_FRY_PRAWN_PALE, _FRY_PRAWN], 7, 0.5)
    return c.put(_prawn_tail(tail), at(1.09), yaw=-math.degrees(curl * 0.6))


def _fish_in_batter(length=0.42, seed=0, way=1, bow=0.6, turn=40):
    """A fish in batter that leans back with its side to the chef, its head to the left (way 1) or right, its silver tail and fins bare. bow: how far its ends come up."""
    ln, x = length, length * np.array((-0.5, -0.485, -0.44, -0.36, -0.24, -0.1, 0.05, 0.18, 0.27, 0.33))
    high, up = ln * np.array((0, 0.045, 0.092, 0.135, 0.165, 0.168, 0.14, 0.095, 0.06, 0.045)), lambda v: bow * v * v / ln
    c = _in_batter(np.stack([way * x, up(x), 0 * x], 1), high * 0.72, seed, 70, 12, 1 / 0.72, 0.04, ln * 0.036, (0, 0.3, -1))
    silver, y = dict(wave=0.006, colours=("#6f93ab", "#a9c4d3"), edge="#dbe8ee"), up(ln * 0.33)
    for k in (-1, 1):
        c.put(_fry_veil(lambda u: (way * ln * 0.31, y + k * ln * (0.004 + 0.036 * u), 0), lambda u: (way * ln * (0.44 + 0.16 * math.sin(0.4 + 1.9 * u)), y + ln * (0.03 + k * (0.02 + 0.24 * u)), 0), 4, **silver))
    c.put(_fry_veil(lambda u: (way * ln * (0.26 * u - 0.2), ln * (0.15 - 0.03 * u) + up(ln * (0.26 * u - 0.2)), 0.004), lambda u: (way * ln * (0.26 * u - 0.08), ln * (0.29 - 0.11 * u) + up(ln * 0.1), 0.004), 5, **silver))
    c.put(_fry_veil(lambda u: (way * ln * -0.12, ln * -0.075 * u, -ln * 0.115), lambda u: (way * ln * (0.07 - 0.02 * u), ln * (0.01 - 0.15 * u), -ln * 0.17), 3, **silver))
    at = lambda v, q, d: rot(0, turn) @ np.array((way * ln * v, ln * q + up(ln * v), -ln * d))
    c = Clay().put(c, pitch=turn).put(_eye(ln * 0.07), at(-0.35, 0.035, 0.085) - (0, ln * 0.07, 0))
    return c.tube([at(-0.485 + 0.03 * k + 0.012 * k * k, -0.03 - 0.022 * math.sin(k * 0.8), 0.025 + 0.018 * k) for k in np.linspace(0, 3, 6)], ln * 0.011, _FRY_MOUTH, 4)


def _onion_fin(r=0.06, spread=0.95, waves=3):
    """A fin cut from a slice of red onion, along +x: its rings run across it, its edge is wavy."""
    rows = (0.12, "#fdf4ff"), (0.4, "#c98fd8"), (0.51, "#fdf4ff"), (0.68, "#c98fd8"), (0.79, "#fdf4ff"), (0.91, "#a35bb5"), (1.0, None)
    at = lambda k, q: r * q * (1 + 0.1 * q * math.cos(math.pi * waves * k))
    return _fry_sheet([[(at(k, q) * math.cos(k * spread), at(k, q) * math.sin(k * spread), 0) for q, _ in rows] for k in np.linspace(-1, 1, 2 * waves + 1)],
                      np.array([[rgb(q) for _, q in rows[:-1]]] * (2 * waves)), 0.5, (0, 0, -1), 0.009)


def _fry_flag(at, high=0.2, long=0.12, colour="#e8402c"):
    """A pennant on a stick, for what is served."""
    x, y, z = at
    c = Clay().tube([(x, y, z), (x, y + high, z)], 0.0085, "#c98a4a", 6).ball((x, y + high, z), 0.014, "#ffd23c", 1, gloss=0.8)
    return c.put(_fry_sheet([[(x + long * v, y + high - 0.01 - 0.03 * v - long * 0.7 * u * (1 - v), z - 0.012 * math.sin(5 * v)) for u in (0, 0.5, 1)] for v in np.linspace(0, 1, 6)], colour, 0.3, (0, 0, -1)))


# -- fritters
def prawn_tempura():
    """A sea fan of prawns, on paper folded like a shell."""
    fan = lay(Clay(), *[(_fried_prawn(ln, fat, i, crumbs, tail), 0.055 * math.sin(a), 0.055 * math.cos(a), math.degrees(a), up) for i, (ln, fat, crumbs, tail, a, up) in enumerate(
        [(0.31, 0.045, 22, 0.105, a, 0) for a in np.linspace(-0.8, 0.8, 5)] + [(0.2, 0.042, 13, 0.095, k * a, up) for a, up in ((1.38, 0.0), (1.0, 0.05), (0.38, 0.06)) for k in (-1, 1)])])
    c = Clay().put(fan, (0, 0.03, -0.14), pitch=-41)
    if food.DISHES:
        edge = lambda i: 1 + 0.05 * abs(math.sin(math.pi * i / 4))
        c.put(_fry_sheet([[(q * edge(i) * math.sin(b), 0.012 * q * (i % 4 > 0), q * edge(i) * math.cos(b)) for q in (0.03, 0.22, 0.39, 0.44)] for i, b in enumerate(np.linspace(-1.52, 1.52, 37))],
                         np.array([[rgb("#ffffff" if j == 2 else ("#4fa3ec", "#2f7fd0")[i % 4 in (0, 3)]) for j in range(3)] for i in range(36)]), 0.2), (0, 0.008, -0.15), pitch=-38)
    return _fit(lay(c, (dip("#d8361f", 0.09), 0, -0.2)))


def _octopus_ball(seed=0, r=0.085):
    """A ball of dough with a sauce cap, a face, and prawns for its short curled arms."""
    c, a = Clay().lathe([(r * math.cos(b), r * (1.12 + 0.97 * math.sin(b))) for b in np.linspace(-0.95, math.pi / 2, 8)], "#eda63a", 16, gloss=0.45), np.linspace(0, TAU, 21)
    edge = [0.66 + 0.15 * math.sin(5 * b + seed) + 0.06 * math.sin(2 * b + 2 * seed) for b in a[:-1]]
    c.grid([[(r * 1.05 * math.sin(e * k) * math.cos(b), r * 1.12 + r * 1.02 * math.cos(e * k), r * 1.05 * math.sin(e * k) * math.sin(b)) for k in (1.4, 1.32, 0.9, 0.42, 0)] for b, e in zip(a, [*edge, edge[0]])], "#5a2712", 1.0)
    for i in range(6):
        b = TAU * (i + 0.5) / 6
        path = [(r * d * math.sin(b + turn), r * y, -r * d * math.cos(b + turn)) for d, y, turn in ((0.4, 0.42, 0), (0.9, 0.27, 0), (1.14, 0.22, 0.04), (1.36, 0.28, 0.13), (1.44, 0.48, 0.24), (1.3, 0.68, 0.32))]
        c.tube(path, [r * w for w in (0.34, 0.33, 0.3, 0.25, 0.18, 0.08)], [_FRY_PRAWN, _FRY_PRAWN, "#ffb999", _FRY_PRAWN, _FRY_PRAWN_TAIL], 6, 0.5)
    c.put(eyes(r * 0.29, r * 0.82), (0, r, -r * 0.8))
    return c.tube([(r * x, r * y, -r * 1.02) for x, y in ((-0.2, 0.98), (-0.08, 0.87), (0.08, 0.87), (0.2, 0.98))], r * 0.055, _FRY_MOUTH, 4)


def octopus_balls():
    return _fit(lay(Clay(), *[(_octopus_ball(i), x, z, 0, y) for i, (x, z, y) in enumerate(((-0.14, 0.18, 0), (0.14, 0.18, 0), (0, 0, 0.02), (-0.14, -0.18, 0), (0.14, -0.18, 0)))]))


def golden_fish():
    """A goldfish in batter, its scales are grains of corn."""
    x = np.array((-0.185, -0.175, -0.15, -0.11, -0.05, 0.01, 0.06, 0.1, 0.135))
    high = np.array((0, 0.034, 0.066, 0.1, 0.122, 0.114, 0.088, 0.058, 0.036))
    c = _in_batter(np.stack([x, 0 * x, 0 * x], 1), high * 0.74, 3, 120, 14, 1 / 0.74, 0.03, 0.017, (0, 0.3, -1))
    for i in range(7):
        for a in np.radians(np.arange(-48, 72, 24) + 12 * (i % 2)):
            at = -0.075 + 0.028 * i
            q = np.interp(at, x, high)
            c.ball((at, q * math.sin(a), -q * 0.76 * math.cos(a)), (0.0165, 0.0165, 0.0125), ("#ffe63f", "#ffd31c")[i % 2], 1, box=0.6, gloss=0.9)
    for k in (-1, 1):  # a tail of two long lobes, as goldfish have
        c.put(_fry_veil(lambda u: (0.125, 0.004 + k * (0.004 + 0.028 * u), 0.004 * k), lambda u: (0.19 + 0.155 * math.sin(0.5 + 2.2 * u) - 0.06 * u, k * (0.02 + 0.245 * u - 0.035 * math.sin(math.pi * u)), 0.012 * k)))
    c.put(_fry_veil(lambda u: (0.15 * u - 0.07, 0.115 - 0.05 * u * u, 0.01), lambda u: (0.17 * u, 0.215 + 0.02 * math.sin(math.pi * u) - 0.11 * u * u, 0.01), 7))
    c.put(_fry_veil(lambda u: (0.05 * u - 0.03, 0.012 * u - 0.104, -0.02), lambda u: (0.02 + 0.1 * u, 0.06 * u - 0.205, -0.03), 4)).put(_fry_veil(lambda u: (-0.05, -0.045 * u, -0.08), lambda u: (0.06 - 0.02 * u, 0.01 - 0.11 * u, -0.115), 4))
    c.ball((-0.186, 0.004, -0.012), (0.018, 0.016, 0.026), "#f0632a", 2, gloss=0.7).ball((-0.18, -0.024, -0.012), (0.016, 0.013, 0.023), "#f0632a", 2, gloss=0.7)
    turn = 57
    c = Clay().put(c, pitch=turn)
    for at, size in (((-0.115, 0.03, -0.066), 0.036), ((-0.098, 0.09, 0.014), 0.031)):
        c.put(_eye(size), rot(0, turn) @ np.array(at) - (0, size, 0))
    return _fit(c)


def _croquette_crab(seed=0, w=0.13, crumbs=30):
    """A croquette that laughs: potato and running cheese in its open mouth, prawn tails for claws."""
    q = np.sin(np.linspace(-math.pi / 2, math.pi / 2, 10))
    deep, lip = lambda d: [d * (1 - k * k) ** 0.42 for k in q], lambda x, d: -d * math.sqrt(max(0.05, 1 - (x / w) ** 2))
    c = _in_batter([(w * k, 0.036, 0) for k in q], deep(0.09), seed, 6, 10, 0.4)
    c.ball((0, 0.054, -0.006), (w * 0.97, 0.018, 0.094), "#ffc21a", 2, 0.03, seed + 1, gloss=0.9).ball((0, 0.082, -0.008), (w * 0.9, 0.042, 0.088), "#fff0b4", 2, 0.05, seed, gloss=0.2)
    for x, down, wide in ((-0.62 * w, 0.034, 0.018), (-0.12 * w, 0.042, 0.028), (0.3 * w, 0.02, 0.017), (0.66 * w, 0.03, 0.022)):
        c.tube([(x, 0.056, lip(x, 0.088)), (x, 0.044, lip(x, 0.102)), (x, 0.05 - down, lip(x, 0.104))], [wide * 1.3, wide * 1.15, wide * 0.8], "#ffc21a", 7, 0.9, cap=False).ball((x, 0.05 - down, lip(x, 0.104)), wide * 0.9, "#ffc21a", 1, gloss=0.9)
    c.put(_in_batter([(w * 1.03 * k, 0, 0) for k in q], deep(0.1), seed + 5, crumbs, 12, 0.62), (0, 0.132, 0.022), pitch=16)
    for k in (-1, 1):
        c.tube([(k * w * 0.78, 0.07, -0.03), (k * w * 1.05, 0.085, -0.065), (k * w * 1.14, 0.13, -0.065), (k * w * 1.04, 0.175, -0.04)], [0.022, 0.026, 0.024, 0.017], [_FRY_PRAWN, _FRY_PRAWN_PALE, _FRY_PRAWN], 7, 0.5)
        c.put(Clay().put(_prawn_tail(0.115), yaw=k * 12), (k * w * 1.04, 0.165, -0.04), pitch=-60)
        for i in range(3):
            c.tube([(k * w * 0.8, 0.04, 0.045 * i - 0.03), (k * w * 1.12, 0.06, 0.055 * i - 0.035), (k * w * 1.3, 0.006, 0.065 * i - 0.045)], [0.016, 0.015, 0.005], _FRY_PRAWN, 5, 0.5)
    return c.put(eyes(0.031, 0.082), (0, 0.162, -0.048))


def crab_croquettes():
    """A crab with her two children on her back."""
    return _fit(lay(Clay(), (_croquette_crab(1, 0.15), 0, -0.05, 0, 0, 1.4), (_croquette_crab(2, crumbs=16), -0.112, 0.1, -10, 0.262, 0.68), (_croquette_crab(3, crumbs=16), 0.112, 0.1, 10, 0.262, 0.68)))


def _lifebuoy(big=0.15, thick=0.05, seed=0, rope=True):
    """An onion ring in batter with four bands of red sauce and a rope of chives. The onion shows in its hole."""
    a, at = np.linspace(0, TAU, 25), lambda b, r=big, y=thick: (r * math.cos(b), y, r * math.sin(b))
    c = Clay().tube([at(b) for b in a], thick, [_FRY_TONES[(2 * i + seed) % 3] for i in range(25)], 10, 0.45, cap=False)
    c.lathe([(big - thick * 0.8, thick * 1.3), (big - thick * 1.2, thick * 1.18), (big - thick * 1.24, thick * 0.5), (big - thick * 0.8, thick * 0.35)], ["#c78fd6", "#fff6ff", "#ffffff"], 24, gloss=0.5)
    rnd, spots = random.Random(seed), []
    while len(spots) < 40:
        b, e = rnd.uniform(0, TAU), rnd.uniform(0.1, 2.9)
        if abs((b % (TAU / 4)) - TAU / 8) > 0.34:  # not on the sauce
            n = np.array((math.cos(b) * math.cos(e), math.sin(e), math.sin(b) * math.cos(e)))
            spots.append((np.array(at(b)) + n * thick, n))
    c.put(_fry_crumbs(spots, 0.015, seed))
    for i in range(4):
        m = TAU * (i + 0.5) / 4
        c.tube([at(m + d) for d in (-0.3, -0.22, 0, 0.22, 0.3)], thick * 1.08, ["#fff6e2", "#e3261c", "#e3261c", "#fff6e2"], 10, 0.9)
    return c.tube([at(b, big + thick * (0.95 + 0.62 * abs(math.sin(2 * (b - TAU / 8)))), thick * 1.1) for b in np.linspace(0, TAU, 49)], 0.0095, "#5cb83c", 4, 0.5, cap=False) if rope else c


def lifebuoy_rings():
    c = _fry_flag((0, 0, 0.13), 0.4, 0.18, "#4fa3ec") if food.DISHES else Clay()  # the mast they are thrown over
    lay(c, (_lifebuoy(0.15, 0.052, 1, False), 0, 0.13, 20), (_lifebuoy(0.145, 0.052, 2, False), 0.012, 0.13, 65, 0.088))
    return _fit(c.put(_lifebuoy(0.172, 0.057, 4), (0, 0.13, -0.118), pitch=-46))


def _corn_star(r=0.17):
    """A puffed star full of corn, with a happy face. One arm points away from the chef."""
    reach = lambda a: 0.47 + 0.53 * (0.5 + 0.5 * math.cos(5 * (a - math.pi / 2))) ** 1.1
    rows, tones = ((0.92, 0.0), (1, 0.3), (0.95, 0.62), (0.8, 0.86), (0.5, 1.0), (0, 1.04)), ["#a8541a", "#d07a22", "#e89a30", "#f3b24a", "#f3b24a"]
    a = np.linspace(0, TAU, 60, endpoint=False)
    c = Clay().grid([[(r * reach(b) * q * math.cos(b), r * 0.38 * y, r * reach(b) * q * math.sin(b)) for q, y in rows] for b in a], np.array([[rgb(q) for q in tones] for _ in a]), 0.45, wrap_u=True)
    for i in range(5):
        b = math.pi / 2 + i * TAU / 5
        for q, wide in ((0.45, (-0.13, 0.13)), (0.6, (-0.085, 0.085)), (0.74, (-0.075, 0.075)), (0.87, (0,))):
            for w in wide:
                c.ball((r * (q * math.cos(b) - w * math.sin(b)), r * 0.38 * (1.04 - 0.4 * q ** 3), r * (q * math.sin(b) + w * math.cos(b))), (r * 0.088, r * 0.085, r * 0.078), ("#ffe63f", "#ffd31c")[(i + round(q * 50)) % 2], 1, box=0.75, yaw=-math.degrees(b), gloss=0.8)
    return c.put(eyes(r * 0.15, r * 0.4), (0, r * 0.36, r * 0.04)).put(smile(r * 0.38, _FRY_MOUTH, r * 0.03), (0, r * 0.4, -r * 0.14))


def corn_starfish():
    lean = lambda r: Clay().put(_corn_star(r), (0, r * 0.5, 0), pitch=-28)
    return _fit(lay(Clay(), (lean(0.185), 0.0, 0.13, 0, 0.055), (lean(0.175), -0.15, -0.09, -13), (lean(0.175), 0.15, -0.09, 13)))


def _puff_shell(r=0.12, deep=0.05, ribs=7, spread=1.2):
    """Half a scallop of puff pastry, hollow side up: its hinge at the origin, ribs from there to its wavy edge along +z."""
    a, out = np.linspace(-spread, spread, 4 * ribs + 1), lambda i, b, q: r * 1.55 * q * (1 + 0.06 * math.cos(math.pi * i / 2) * q) * (1 - 0.13 * (b / spread) ** 2)
    pts = [[(out(i, b, q) * math.sin(b), deep * (0.22 * q * math.cos(math.pi * i / 2) - math.sin(math.pi * min(1, 0.1 + 0.86 * q)) ** 0.7 * (1 - 0.3 * (b / spread) ** 2)), out(i, b, q) * math.cos(b)) for q in (0.06, 0.35, 0.68, 0.9, 1.0)] for i, b in enumerate(a)]
    return _fry_sheet(pts, np.array([[rgb("#b8621a" if j == 3 else "#d98a2e" if i % 4 in (1, 2) else "#ffd98a") for j in range(4)] for i in range(4 * ribs)]), 0.5, thick=0.008)


def _cheese_scallop(r=0.12, seed=0):
    """Wide open: its lid leans back and looks at the chef, the lower shell is full of melted cheese and corn."""
    hinge = np.array((0, r * 0.42, r * 0.5))
    c = Clay().put(_puff_shell(r * 1.02, r * 0.4), hinge, yaw=180).put(_puff_shell(r, r * 0.32), hinge, pitch=-66)
    for k in (-1, 1):
        c.ball((k * r * 0.28, r * 0.46, r * 0.5), (r * 0.3, r * 0.17, r * 0.14), "#e09a34", 1, box=0.6, gloss=0.4)
    c.ball((0, r * 0.4, -r * 0.2), (r * 1.13, r * 0.2, r * 0.66), _FRY_CHEESE, 3, 0.03, seed, gloss=1.0)
    for x, down, wide in ((-0.7, 0.24, 0.13), (-0.12, 0.33, 0.2), (0.3, 0.16, 0.13), (0.68, 0.24, 0.16)):
        z = 0.42 * x * x - 0.98
        c.tube([(r * x, r * 0.44, r * (z + 0.22)), (r * x, r * 0.42, r * z), (r * x, r * (0.4 - down), r * (z - 0.03))], [r * wide * 1.35, r * wide * 1.2, r * wide * 0.85], _FRY_CHEESE, 7, 1.0, cap=False).ball((r * x, r * (0.4 - down), r * (z - 0.03)), r * wide * 0.95, _FRY_CHEESE, 1, gloss=1.0)
    for i, (x, z) in enumerate(((-0.62, -0.1), (-0.34, -0.02), (0, 0.02), (0.34, -0.02), (0.62, -0.1), (-0.48, -0.36), (-0.17, -0.3), (0.17, -0.3), (0.48, -0.36), (-0.24, -0.58), (0.08, -0.6), (0.36, -0.6))):
        c.ball((r * x, r * 0.63, r * z), (r * 0.145, r * 0.17, r * 0.14), ("#ffee3a", "#ffe01c")[i % 2], 1, box=0.75, yaw=40 * x, gloss=1.0)
    return c.put(eyes(r * 0.2, r * 0.56), rot(0, -66) @ np.array((0, r * -0.1, r * 0.72)) + hinge - (0, r * 0.2, 0))


def scallop_puffs():
    return _fit(lay(Clay(), (_cheese_scallop(0.19, 1), 0.05, 0.05, 6), (_cheese_scallop(0.105, 2), -0.2, -0.17, -14)))


def _kelp_ribbon(length=0.3, wide=0.05, seed=0, bend=0.0, sway=0.03):
    """A ribbon of kelp along +z that winds as in a current, golden batter along its edges. bend: how far it leans over."""
    rnd, (green, vein) = random.Random(seed), (("#1f6b30", "#4f9a3c"), ("#175427", "#3d8534"), ("#2a7f38", "#62ab45"))[seed % 3]
    line = lambda v: (length * bend * v * v + sway * math.sin(11 * v + 0.5 * seed) * min(1, 0.25 + 1.4 * v), 0.02 * math.sin(6 * v + seed) * v, length * v * (1 - 0.3 * bend * bend * v))
    pts = []
    for v in np.linspace(0, 1, 18):
        half, (x, y, z), d = wide * max(0.03, math.sin(math.pi * min(1, 0.22 + 0.78 * v)) ** 0.45), line(v), np.subtract(line(v + 0.02), line(v - 0.02))
        d /= math.hypot(d[0], d[2])
        pts.append([(x + d[2] * k * half, y + 0.35 * half * abs(k), z - d[0] * k * half) for k in (-1, -0.68, -0.12, 0.12, 0.68, 1)])
    c = _fry_sheet(pts, np.array([[rgb(q) for q in ("#eda838", green, vein, green, "#eda838")]] * 17), 0.6)
    spots = [(np.array(line(v)) + (wide * k, 0.006 + 0.3 * wide * abs(k), 0), (0, 1, 0)) for v, k in ((rnd.uniform(0.25, 0.9), rnd.uniform(-0.5, 0.5)) for _ in range(5))]
    return c.put(_fry_crumbs(spots, 0.015, seed, ("#ffd587", "#f2b043"), 0.7))


def kelp_crisps():
    """Somebody lives in it."""
    c = Clay()
    for i, (x, a, up, ln, bend) in enumerate(((-0.045, -9, 8, 0.33, -0.5), (0.045, 9, 8, 0.33, 0.5), (-0.035, -8, 11, 0.42, -0.2), (0.04, 8, 11, 0.42, 0.22), (0.0, 0, 13, 0.46, 0.0), (-0.035, -14, 24, 0.29, -0.3), (0.035, 14, 24, 0.29, 0.3))):
        c.put(_kelp_ribbon(ln, 0.05, i, bend), (x, 0, 0.06), yaw=a, pitch=-up)
    c.put(eyes(0.036, 0.09), (0, 0.092, 0.16))
    if food.DISHES:  # a paper cone with blue waves
        a, far = np.linspace(0, TAU, 33), 0.22
        at = lambda b, y: ((0.012 + 0.116 * y) * math.cos(b), (0.012 + 0.116 * y) * math.sin(b), far * (y - 1) + 0.09)
        rows = (0, 0.36, 0.52, 0.68, 0.84, 1)
        cone = _fry_sheet([[at(b, y + 0.04 * math.sin(5 * b) * (0 < y < 1)) for y in rows] for b in a], np.array([[rgb(("#ffffff", "#2f7fd0")[j % 2]) for j in range(5)] for _ in range(32)]), 0.3)
        c.put(cone.tube([at(b, 1) for b in a], 0.0075, "#ffffff", 6, 0.4, cap=False), pitch=-12)
    return _fit(Clay().put(c, pitch=-14))


def _puffer(r=0.13, seed=0, way=1):
    """A blown-up fish: a potato ball, pale in front and crisp behind, with short spikes and fins of onion. It looks to the left (way 1) or right."""
    c = Clay().ball((0, r * 0.96, 0), (r * 1.02, r * 0.94, r), "#e39a30", 3, 0.02, seed, gloss=0.35, spots=("#d1822a", 0.25)).ball((0, r * 0.84, -r * 0.14), (r * 0.95, r * 0.8, r * 0.93), "#ffeeab", 3, 0.01, seed, gloss=0.35)
    spikes, k = [], 74
    for i in range(k):
        y, b = 0.98 - 1.5 * i / k, i * 2.39996
        n = np.array((math.sqrt(1 - y * y) * math.cos(b), y, math.sqrt(1 - y * y) * math.sin(b)))
        if n[2] > -0.42 or y > 0.84:  # not in its face
            spikes.append((np.array((0, r * 0.96, 0)) + n * r * 0.98, n))
    c.put(_fry_crumbs(spikes, r * 0.12, seed, ("#b8621a", "#cf7a22"), 2.4)).put(eyes(r * 0.27, r * 0.86), (0, r * 1.02, -r * 0.74))
    c.put(Clay().lathe([(r * 0.05, 0.0), (r * 0.17, r * 0.03), (r * 0.2, r * 0.1), (r * 0.12, r * 0.14), (r * 0.09, r * 0.08), (0, r * 0.06)], ["#ef8a3c", "#ef8a3c", "#ef8a3c", "#8e2f1a", "#8e2f1a"], 12, gloss=0.6), (0, r * 0.78, -r * 1.05), pitch=-72)
    c = Clay().put(c, yaw=way * 22)
    for size, spread, waves, roll, x, y, z, lean in ((1.15, 0.8, 5, 0, 0.8, 1.25, 0.35, 30), (0.62, 0.95, 3, 192, -0.86, 0.72, -0.05, 20), (0.62, 0.9, 3, 65, 0.2, 1.75, 0.2, 30)):  # tail, breast, back
        c.put(Clay().put(_onion_fin(r * size, spread, waves), roll=roll if way > 0 else 180 - roll), (way * r * x, r * y, r * z), pitch=lean)
    return c


def pufferfish_balls():
    return _fit(lay(Clay(), (_puffer(0.15, 1, -1), 0.03, 0.13), (_puffer(0.088, 2, -1), -0.115, -0.17), (_puffer(0.088, 3, 1), 0.135, -0.165)))


def _fried_eel(side=1, lift=0.0, seed=0):
    """One half of a heart, side: 1 the right one. Its cut end lies at the point of the heart, its head looks out of the notch to the chef. lift: how high it crosses the other one."""
    k, r = 34, 0.052
    way, s = curve([(-0.09, 0, -0.29), (0.0, 0, -0.225), (0.15, 0, -0.1), (0.255, 0, 0.04), (0.235, 0, 0.18), (0.135, 0, 0.215), (0.066, 0, 0.13), (0.07, 0, 0.01)], k), np.linspace(0, 1, k)
    way[:, 0] *= side
    way[:, 1] = r * 1.05 + lift * np.exp(-(s / 0.2) ** 2) + 0.05 * np.clip((0.14 - s) / 0.14, 0, 1) + 0.075 * np.clip((s - 0.72) / 0.28, 0, 1) ** 1.3
    fat = r * np.interp(s, (0, 0.1, 0.4, 1), (1.05, 1.02, 1.08, 1.0))
    c = _in_batter(way, fat, seed, 70, 10, rough=0.03)
    for i in range(4, k - 5, 5):
        c.tube(way[i:i + 3], fat[i:i + 3] * 1.07, _FRY_KELP, 12, 0.6, cap=False)
    c.put(_fry_sheet([[way[i] + (0, fat[i] * (0.95 + h * (1 + 0.25 * math.sin(2.1 * i))), 0) for h in (0, 0.42)] for i in range(5, k - 2)], "#2f8a3c", 0.5, (side, 0, 0)))
    d = way[0] - way[1]
    d /= np.linalg.norm(d)
    end = Clay().lathe([(r * 1.06, 0), (r * 1.02, 0.009), (r * 0.84, 0.010), (r * 0.7, 0.010), (r * 0.58, 0.010), (0, 0.014)], ["#c9761f", "#ffd95e", "#ffd95e", _FRY_KELP, "#ffffff"], 18, gloss=0.3)  # potato, seaweed, white fish
    c.put(end, way[0] - d * 0.004, yaw=math.degrees(math.atan2(d[0], d[2])), pitch=90 - math.degrees(math.asin(d[1])))
    x, y, z = way[-1]
    c.ball((x, y + 0.006, z - 0.02), (0.066, 0.052, 0.082), "#f0ab40", 3, gloss=0.45).ball((x, y - 0.016, z - 0.034), (0.06, 0.036, 0.074), "#ffe09a", 2, gloss=0.4).put(eyes(0.029, 0.074), (x, y + 0.026, z - 0.034))
    return c.tube([(x + q, y + 0.002 + 0.9 * abs(q) ** 1.3, z - 0.034 - 0.08 * math.sqrt(1 - (q / 0.066) ** 2)) for q in np.linspace(-0.046, 0.046, 7)], 0.0045, _FRY_MOUTH, 5)


def eel_rolls():
    return _fit(lay(Clay(), (_fried_eel(-1, 0.0, 1), 0, 0), (_fried_eel(1, 0.12, 2), 0, 0)))


# -- with chips, and the catch of the day
def _fried_chips(spots, seed=0, r=0.0145):
    """Chips, each from one point to another."""
    c, rnd = Clay(), random.Random(seed)
    for a, b in spots:
        c.tube([a, (np.asarray(a) + b) / 2 + (0, rnd.uniform(-0.006, 0.006), 0), b], r * rnd.uniform(0.9, 1.15), rnd.choice(("#ffd453", "#ffc93c", "#f9b833")), 4, 0.35)
    return c


def _chip_heap(n, wide, deep, y, seed, lean=0.8):
    """Chips that stand in a row along x, those at its ends lean outwards."""
    rnd, spots = random.Random(seed), []
    for i in range(n):
        x, z = wide * (2 * (i + rnd.random()) / n - 1), rnd.uniform(-deep, deep)
        d = np.array((lean * x / wide + rnd.uniform(-0.5, 0.5), 1.0, 0.7 * z / deep + rnd.uniform(-0.3, 0.3)))
        d *= rnd.uniform(0.06, 0.08) / np.linalg.norm(d)
        m = np.array((x, y + rnd.uniform(0, 0.03), z))
        spots.append((m - d, m + d))
    return _fried_chips(spots, seed)


def _paper_boat(long=0.34, wide=0.2, high=0.13):
    """A boat folded of paper: a blue bottom, a white side, a red line along its brim, a sharp fold in the middle."""
    c, rows = Clay(), ((0, "#55a8f0"), (0.4, "#ffffff"), (0.82, "#e8402c"), (0.93, "#ffffff"), (1, None))
    at = lambda k, v, s: (k * long * (0.6 + 0.4 * v), v * (high + 0.15 * abs(k) ** 1.6), s * wide * (1 - abs(k)) ** 0.9 * (0.72 + 0.28 * v))
    for s, end in ((-1, -1), (-1, 1), (1, -1), (1, 1)):
        c.put(_fry_sheet([[at(end * k, v, s) for v, _ in rows] for k in np.linspace(0, 1, 6)], np.array([[rgb(q) for _, q in rows[:-1]]] * 5), 0.25, (0, 0, s), 0.006))
    return c.grid([[at(k, 0, s) for s in (-1, 1)] for k in np.linspace(-1, 1, 5)], "#55a8f0", 0.2)


def fish_and_chips():
    """Two fish look out from their boat."""
    c = lay(Clay(), (_paper_boat(), 0, 0)).ball((0, 0.1, 0), (0.2, 0.05, 0.1), "#d8962a", 2, 0.1, 3)
    lay(c, (_chip_heap(24, 0.2, 0.02, 0.21, 1), 0, 0.07), (_chip_heap(20, 0.18, 0.01, 0.15, 4, 0.7), 0, -0.08))
    for k in (-1, 1):
        c.put(_fish_in_batter(0.34, 3 + k, -k, 0.9), (k * 0.125, 0.25, 0.03 * k - 0.03))
    return _fit(c.put(_fry_flag((0, 0.2, 0.09), 0.17, 0.12)))


def _beach_bucket(r0=0.115, r1=0.165, h=0.21):
    """A child's bucket with a starfish on it, its red handle up."""
    a, b = r0 + (r1 - r0) * 0.72, "#25c6da"
    c = Clay().lathe([(0, 0.004), (r0, 0), (a, h * 0.72), (a + 0.006, h * 0.74), (r1 + 0.004, h * 0.95), (r1 + 0.014, h * 0.97), (r1 + 0.014, h * 1.05), (r1 - 0.004, h * 1.05), (r1 - 0.01, h * 0.8)], [b, b, b, b, b, "#ffffff", "#ffffff", "#0e8296"], 28, gloss=0.7)
    c.put(star(0.078, "#ff8a2a", "#ffe0b0", 0.02), (0, h * 0.46, -r0 - 0.026), pitch=-76)
    c.tube(curve([(-r1 - 0.012, h * 0.95, 0), (-r1, h * 1.3, r1 * 0.75), (0, h * 1.5, r1 * 1.15), (r1, h * 1.3, r1 * 0.75), (r1 + 0.012, h * 0.95, 0)], 15), 0.0095, "#f0452f", 6, 0.6)
    for k in (-1, 1):
        c.ball((k * (r1 + 0.012), h * 0.95, 0), 0.02, "#f0452f", 2, gloss=0.7)
    return c


def _cheese_spade(size=0.15):
    """A toy spade along z, its blade to the chef: cheese, with chips for a handle."""
    c = Clay().ball((0, 0.016, -size * 0.55), (size * 0.5, 0.017, size * 0.62), "#ffc72b", 3, box=0.5, gloss=0.4)
    for x, z, r in ((-0.2, -0.75, 0.11), (0.17, -0.45, 0.085), (-0.12, -0.22, 0.06), (0.24, -0.88, 0.05)):
        c.ball((x * size, 0.032, z * size), (r * size, 0.003, r * size), "#e08f14", 1)
    return c.tube([(0, 0.018, 0), (0, 0.018, size * 1.15)], 0.0145, "#f7b733", 4, 0.35).tube([(-size * 0.3, 0.02, size * 1.15), (size * 0.3, 0.02, size * 1.15)], 0.0155, "#ffd453", 4, 0.35)


def prawn_and_chips():
    c, rnd, spots = _beach_bucket().ball((0, 0.17, 0), (0.13, 0.05, 0.13), "#d8962a", 2, 0.1, 3), random.Random(5), []
    for x, _, z, _ in scatter(40, 0.122, 6):
        spots.append(((x * 0.8, 0.14, z * 0.8), (x * 1.4 + rnd.uniform(-0.02, 0.02), 0.31 + rnd.uniform(-0.03, 0.045) - 1.6 * (x * x + z * z), z * 1.4 + rnd.uniform(-0.02, 0.02))))
    c.put(_fried_chips(spots, 4)).put(Clay().put(_fried_prawn(0.2, 0.042, 5, 18, 0.1), pitch=-52), (-0.05, 0.2, 0.0), yaw=-50)
    curled = lambda i: _fried_prawn(0.23, 0.044, i, 20, 0.09, 2.4)
    return _fit(lay(Clay(), (c, -0.03, 0.1), (curled(1), -0.11, -0.108, -118), (curled(2), 0.083, -0.221, -78), (_cheese_spade(), 0.215, -0.1, -14)))


def _fishing_net(r=0.31, h=0.115, floor=0.15, mesh=0.085):
    """A net held open by a rope with floats, its rim up and down as on waves."""
    c, wave = Clay(), lambda b: -math.cos(6 * b)
    if not food.DISHES:
        return c

    def at(b, q):
        """What lies at the angle b, q from the middle or on the rim."""
        rim = r * (1 + 0.05 * wave(b))
        q = min(q, rim)
        return (q * math.cos(b), 0.008 + h * (1 + 0.24 * wave(b)) * (max(0, q - floor) / (rim - floor)) ** 1.7, q * math.sin(b))
    c.put(_fry_sheet([[at(b, q) for q in (0.02, floor, 0.21, 0.265, 1)] for b in np.linspace(0, TAU, 37)], "#1b6796", 0.2, thick=0.003))
    for s in (-1, 1):
        for o in np.arange(-3, 4) * mesh:
            e = math.sqrt(0.33 ** 2 - o * o)
            c.tube([at(math.atan2(s * (t - o), o + t), math.hypot(o, t)) for t in np.linspace(-e, e, 10)], 0.0075, "#a5e6f5", 4, 0.3, cap=False)
    c.tube([at(b, 1) for b in np.linspace(0, TAU, 43)], 0.0135, [("#f3dca6", "#d9a85c")[i % 2] for i in range(43)], 6, 0.3, cap=False)
    for i in range(6):
        b = TAU * (i + 0.5) / 6
        c.ball(at(b, 1), (0.05, 0.04, 0.04), ("#f0452f", "#fff6e8")[i % 2], 2, gloss=0.8, yaw=90 - math.degrees(b))
    return c


def _onion_hoop(r=0.08, thick=0.022, seed=0):
    """An onion ring in batter, the onion shows in its hole."""
    return fried_ring(r, thick, "#e9a23a", seed).lathe([(r - thick * 0.85, thick * 0.5), (r - thick * 1.14, thick), (r - thick * 0.8, thick * 1.62)], ["#ffffff", "#c78fd6"], 18, gloss=0.5)


def sea_basket():
    up = 0.03 if food.DISHES else 0.0
    c = lay(_fishing_net(), (_fish_in_batter(0.46, 3, 1, 0.5, 44), 0, 0.105, -8, up + 0.09))
    for r, x, y, z, tilt, turn in ((0.085, -0.15, 0.08, 0.2, -38, -10), (0.08, -0.03, 0.11, 0.23, -40, 0), (0.08, 0.0, 0.0, -0.1, -20, 0)):
        c.put(_onion_hoop(r, 0.023, round(20 * r)), (x, up + y, z), pitch=tilt, yaw=turn)
    for k in (-1, 1):
        c.put(Clay().put(_fried_prawn(0.2, 0.042, k + 1, 18, 0.095, k * 1.9), yaw=k * 60), (k * 0.03, up, -0.185), pitch=-10)
    return _fit(c)


# ---- 6 from the pot: soups and pasta
# -- bowls, and what floats in them
def _basin(way, rows, n=48, foot=(0.0, 0.0), gloss=0.6):
    """A bowl of any outline. way(a): its rim (x, z) in the direction a, a quarter turn is away from the chef; rows, from the foot over the rim down into the broth:
    (share of the way from the foot to the rim, height, colour from the row before to here). A height may depend on a, a colour on the step round."""
    at = lambda q, k: q(k) if callable(q) else q
    turns = np.linspace(0, TAU, n, endpoint=False)
    pts = [[(foot[0] + (x - foot[0]) * f, at(y, a), foot[1] + (z - foot[1]) * f) for f, y, _ in rows] for a in turns for x, z in [way(a)]]
    return Clay().grid(pts, [[rgb(at(q, i)) for _, _, q in rows[1:]] for i in range(n)], gloss, wrap_u=True)


def _broth(way, level, colour, share=0.93, n=48, foot=(0.0, 0.0)):
    """What a _basin() is filled with."""
    return _basin(way, [(share, level - 0.006, None), (share * 0.92, level, mix(colour, "#ffffff", 0.22)), (0, level, colour)], n, foot, 1.0)


def _bowlful(ware, broth, meal, at=(0, SOUP_Y, 0), grow=1.0):
    """The meal in its bowl; as long as it is in the pot only the meal on its broth. What nobody can see below the broth is left out."""
    seen = Clay()
    for p, n, c, g in zip(meal.p, meal.n, meal.c, meal.g):
        k = (p[..., 1].max(1) > -0.004) | (np.hypot(p[..., 0], p[..., 2]).max(1) > 0.28)
        seen.p.append(p[k]); seen.n.append(n[k]); seen.c.append(c[k]); seen.g.append(g[k])
    return ware.put(seen, at) if food.DISHES else bowl(broth).put(seen, (0, SOUP_Y, 0), scale=grow)


_circle = lambda r: lambda a: (r * math.cos(a), r * math.sin(a))


def _cream_swirl(r=0.2, turns=1.6, thick=0.011, colour="#fff8ec", inner=0.15, start=0.0):
    """Cream or milk stirred into a soup."""
    t = np.linspace(0, 1, 30)
    q = r * (inner + (1 - inner) * t)
    return Clay().put(Clay().tube(np.stack([q * np.cos(TAU * turns * t + start), 0 * t, q * np.sin(TAU * turns * t + start)], 1), thick * (0.35 + 1.3 * np.sin(np.pi * t) ** 0.7), colour, 5, 0.9), scale=(1, 0.32, 1))


def _fat_eyes(colour, *spots):
    """Round drops of fat or oil that float on a soup. spots: (x, z, r)."""
    c = Clay()
    for x, z, r in spots:
        c.lathe([(r, 0.0005), (r * 0.8, 0.0035), (0, 0.004)], colour, 10, (x, 0, z), gloss=1.0)
    return c


def _poured(top, r, colour, seed=0, thick=0.010, arms=5, deep=0.2, n=40):
    """Sauce poured over something. top(x, z): how high that is; deep: how different the lengths of its arms are."""
    a, t = np.linspace(0, TAU, n, endpoint=False), np.linspace(1, 0, 7)
    far = [r * (1 + deep * math.sin(arms * b + seed) + 0.45 * deep * math.sin((arms + 4) * b + 2 * seed)) for b in a]
    pts = [[(q * f * math.cos(b), top(q * f * math.cos(b), q * f * math.sin(b)) + thick * min(1, 7 * (1 - q)) ** 0.5, q * f * math.sin(b)) for q in t] for b, f in zip(a, far)]
    return Clay().grid(pts, [[rgb(mix(colour, "#7a1408", 0.25))] + [rgb(colour)] * 5] * n, 1.0, wrap_u=True)


_mound = lambda wide, high: lambda x, z: high * math.sqrt(1 - min(0.97, math.hypot(x, z) / wide) ** 2)  # a dome, for _poured()


def _sprig(size=0.07, leaves=3, spread=100):
    """A few leaves of parsley that grow from one point away from the chef."""
    c = Clay()
    for i in range(leaves):
        k = (i - (leaves - 1) / 2) / max(1, leaves - 1)
        c.leaf((0, 0.006, 0), size * (1 - 0.25 * abs(k)), size * 0.58, ("#4fae3a", "#3b9636")[i % 2], yaw=spread * k, pitch=-24, curl=0.3, n=3)
    return c


# -- fish, prawns, vegetables
def _little_smile(width, colour, thick):
    """smile() for those that are too small for so many corners."""
    return Clay().tube([(width * (t - 0.5), thick, -width * 0.38 * math.sin(math.pi * t)) for t in np.linspace(0, 1, 5)], thick, colour, 4, 0.5)


def _silver_fish(length=0.24, back="#5f9ad0", flank="#d6e6f0", belly="#ffffff", bow=0.10, eye=0.0195):
    """A whole little fish seen from the side, lying on the ground: its head to the left, its back away from the chef. bow: how much it arches its back.
    put() with a pitch of -40 it shows its side to the chef."""
    t, eye = np.linspace(0, 1, 11), eye * length / 0.24
    x, z = length * (0.80 * t - 0.5), -4 * bow * length * (t - 0.5) ** 2
    w = length * np.interp(t, (0, 0.05, 0.16, 0.36, 0.6, 0.82, 1), (0.04, 0.11, 0.18, 0.215, 0.17, 0.085, 0.045))
    d = np.stack([np.gradient(x), np.gradient(z)], 1)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    q = np.linspace(0, TAU, 11)
    pts = [[(x[i] - d[i, 1] * w[i] * math.cos(a), w[i] * 0.5 * math.sin(a), z[i] + d[i, 0] * w[i] * math.cos(a)) for i in range(11)] for a in q[:-1]]
    tone = [back if math.cos(a) > 0.25 else flank if math.cos(a) > -0.45 else belly for a in (q[1:] + q[:-1]) / 2]
    c = Clay().grid(pts, [[rgb(k)] * 10 for k in tone], 0.7, wrap_u=True)
    end = math.degrees(math.atan2(d[-1, 0], d[-1, 1]))
    for k in (-36, 36):
        c.leaf((x[-1] - 0.004, 0, z[-1]), length * 0.33, length * 0.2, back, flank, yaw=end + k, curl=0.03, n=3, tip=1.3)
    c.leaf((-length * 0.03, 0.0, z[5] + w[5] * 0.7), length * 0.27, length * 0.19, back, flank, yaw=62, curl=0.05, n=3)
    c.leaf((-length * 0.10, w[4] * 0.47, z[4] - w[4] * 0.12), length * 0.17, length * 0.11, back, flank, yaw=112, pitch=-14, curl=0.1, n=3)
    return c.put(eyes(eye, eye * 2.0), (-length * 0.315, w[2] * 0.30, z[2] + w[2] * 0.22)).put(_little_smile(length * 0.11, "#3a5a72", length * 0.013), (-length * 0.375, w[1] * 0.46, z[1] - w[1] * 0.35), pitch=-22, roll=14)


def _pink_prawn(size=1.0, colour="#f8703c", face=False):
    """A cooked prawn curled up on its side. face: with its head, eyes and feelers."""
    pale, dark, r = mix(colour, "#fff1e2", 0.68), mix(colour, "#c2200c", 0.6), 0.052 * size
    a = np.linspace(-0.4, 3.75, 10)
    path = [(r * math.cos(q), 0.03 * size, r * math.sin(q)) for q in a]
    c = Clay().tube(path, np.array([0.014, 0.027, 0.033, 0.034, 0.032, 0.029, 0.025, 0.020, 0.014, 0.008]) * size, [colour if i % 2 else pale for i in range(9)], 7, 0.55)
    for d in (-30, 6, 42):
        c.leaf(path[-1], 0.046 * size, 0.027 * size, dark, colour, yaw=math.degrees(math.atan2(-math.sin(a[-1]), math.cos(a[-1]))) + d, curl=0.1, n=2)
    if face:
        c.ball((r * math.cos(-0.62), 0.03 * size, r * math.sin(-0.62)), (0.026 * size, 0.024 * size, 0.03 * size), dark, 2, gloss=0.6)
        c.put(eyes(0.0125 * size, 0.027 * size), (r * 0.80, 0.046 * size, -r * 0.62))
        for k in (-1, 1):
            c.tube([(r * 0.72, 0.036 * size, -r * 0.95), (r * (0.3 + 0.1 * k), 0.052 * size, -r * 1.6), (r * (-0.5 + 0.5 * k), 0.034 * size, -r * (1.9 + 0.2 * k))], [0.004 * size, 0.0035 * size, 0.002 * size], dark, 4)
    return c


def _cherry_tomato(r=0.036):
    c = Clay().ball((0, r * 0.8, 0), r, "#e5281c", 2, gloss=1.0)
    return c.lathe([(r * 0.8, r * 1.52), (r * 0.3, r * 1.84), (0, r * 1.86)], "#4fae3a", 20, wobble=lambda a, q, y: (q * (0.55 + 0.45 * math.cos(5 * a)) if q > r * 0.5 else q, y))


def _peeled_potato(r=0.045, detail=2):
    """A round new potato, peeled where it looks up."""
    return Clay().ball((0, r * 0.62, 0.004), r, "#c98d45", detail, gloss=0.3).ball((0, r * 0.75, -r * 0.13), r * 0.95, "#ffdc7a", detail, gloss=1.0)


def _cutout(outline, h, top, side, core=None, inner=0.8, gloss=0.35):
    """Something flat cut from a sheet, h thick. outline: its corners (x, z) round the origin; top, side: a colour, or one a corner; core: the colour of the inside."""
    p, n = np.asarray(outline, float), len(outline)
    row = lambda q: [rgb(q)] * n if isinstance(q, str) else list(map(rgb, q))
    at = lambda f, y: np.stack([p[:, 0] * f, np.full(n, y), p[:, 1] * f], 1)
    c = Clay().grid(np.stack([at(0.97, 0), at(1, h * 0.35), at(0.985, h * 0.8), at(0.95, h)], 1), [[q] * 3 for q in row(side)], gloss, wrap_u=True)
    return c.grid(np.stack([at(0.95, h), at(inner, h * 1.02), at(0, h * 1.02)], 1), [[q, rgb(core) if core else q] for q in row(top)], gloss, normals=np.tile((0.0, 1.0, 0.0), (n, 3, 1)), wrap_u=True)


def _mushroom_slice(size=0.14, skin="#9c5c34", flesh="#f2d4a2", gills="#a9703f"):
    """A slice of mushroom lying flat, its cap to the left."""
    cap = [(-0.02 + 0.50 * math.cos(a), 0.46 * math.sin(a)) for a in np.radians(np.linspace(80, 280, 12))]
    o = [(0.53, 0.0), (0.57, 0.20), (0.36, 0.115), (0.18, 0.115), (0.07, 0.15), (0.12, 0.36)] + cap + [(0.12, -0.36), (0.07, -0.15), (0.18, -0.115), (0.36, -0.115), (0.57, -0.20)]
    brown = [5 <= i <= 17 for i in range(len(o))]
    c = _cutout([(x * size, z * size) for x, z in o], size * 0.18, [skin if b else flesh for b in brown], [skin if b else "#d9b57e" for b in brown], flesh)
    for k in (-1, 1):
        c.tube([(x * size, size * 0.18, k * z * size) for x, z in ((0.11, 0.05), (0.035, 0.12), (0.05, 0.31))], [size * 0.012, size * 0.03, size * 0.012], gills, 4, cap=False)
    return c


def _mushroom_fish(size=0.14):
    """The cap is its head, the stem its tail."""
    return _mushroom_slice(size).put(eyes(size * 0.115, size * 0.25), (-size * 0.2, size * 0.17, size * 0.08)).put(smile(size * 0.2, "#6e3a1c", size * 0.022), (-size * 0.2, size * 0.19, -size * 0.15))


def _mushroom_jellyfish(r=0.14, skin="#a8673a", n=30):
    """A whole mushroom with a spotted cap and a face; its rim stands on y = 0, the gills below."""
    dark, light = mix(skin, "#5e3218", 0.5), mix(skin, "#e8a868", 0.4)
    rows = ((0.0, -0.02), (0.55, 0.05), (0.92, -0.01), (1.0, 0.06), (1.03, 0.2), (0.96, 0.46), (0.78, 0.73), (0.46, 0.92), (0.0, 1.0))
    wave = lambda i, q, y: q * (1 + 0.035 * math.cos(TAU * i / 3) * max(0, 1 - 3 * abs(y - 0.06)) * (q > 0.6))
    c = Clay().grid([[(r * wave(i, q, y) * math.cos(a), r * y, r * wave(i, q, y) * math.sin(a)) for q, y in rows] for i, a in enumerate(np.linspace(0, TAU, n, endpoint=False))],
                    [[rgb("#f6e2bd" if i % 2 else "#cfa06a")] * 2 + [rgb("#f6e2bd"), dark, rgb(skin), rgb(skin), light, light] for i in range(n)], 0.7, wrap_u=True)
    for a, q, y, up, k in ((-137, 0.87, 0.60, 34, 0.13), (-43, 0.87, 0.60, 34, 0.13), (-90, 0.62, 0.83, 59, 0.17), (-160, 0.99, 0.35, 15, 0.09), (-20, 0.99, 0.35, 15, 0.09), (-128, 0.36, 0.95, 78, 0.10), (60, 0.62, 0.83, 59, 0.16)):  # pale spots
        c.put(Clay().ball((0, 0, 0), (r * k, r * 0.045, r * k), "#ffe3b0", 1, gloss=0.5), (r * q * math.cos(math.radians(a)), r * y, r * q * math.sin(math.radians(a))), yaw=90 - a, pitch=90 - up)
    return c.put(eyes(r * 0.2, r * 0.6), (0, r * 0.36, -r * 0.86), pitch=-82).put(smile(r * 0.34, "#4a2210", r * 0.035), (0, r * 0.17, -r * 1.0), pitch=-88)


# -- pasta, cheese, lava
def _pasta_ribbon(path, up, w, t=0.006, colour="#f6c04d", ruffle=0.0, waves=8, gloss=0.4):
    """A flat ribbon along path (k, 3). up: where its width points, one direction or one a point; w, t: half its width and thickness; ruffle: how far its edges wave."""
    path = np.asarray(path, float)
    go = np.gradient(path, axis=0)
    go /= np.linalg.norm(go, axis=1, keepdims=True)
    up = np.broadcast_to(np.asarray(up, float), path.shape)
    up = up - go * np.sum(up * go, 1, keepdims=True)
    up = up / np.linalg.norm(up, axis=1, keepdims=True)
    out, s = np.cross(up, go), np.linspace(0, 1, len(path))
    rows = [path + up * (np.broadcast_to(w, len(path)) * math.cos(q))[:, None] + out * (t * math.sin(q) + ruffle * abs(math.cos(q)) ** 3 * np.sin(waves * TAU * s + (0 if math.cos(q) > 0 else 2)))[:, None] for q in np.linspace(0, TAU, 8, endpoint=False)]
    return Clay().grid([np.concatenate([path[:1], r, path[-1:]]) for r in rows], colour, gloss, wrap_u=True)


def _pasta_tube(path, r=0.02, colour="#ffd257", dark="#f0b033", hole="#a8571a", gloss=0.45, n=10):
    """A short tube with ridges, open at its end."""
    path = np.asarray(path, float)
    go = np.gradient(path, axis=0)
    go /= np.linalg.norm(go, axis=1, keepdims=True)
    side = np.cross(go, (0.31, 0.2, 0.93))
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    up = np.cross(side, go)
    ring = lambda k, f, off=0.0: [path[k] + go[k] * off + (side[k] * math.cos(q) + up[k] * math.sin(q)) * r * f for q in np.linspace(0, TAU, n, endpoint=False)]
    c = Clay().grid(np.array([ring(k, 1.0) for k in range(len(path))]).transpose(1, 0, 2), [[rgb(dark if i % 2 else colour)] * (len(path) - 1) for i in range(n)], gloss, wrap_u=True)
    c.grid(np.array([ring(-1, 1.0), ring(-1, 0.98, r * 0.12), ring(-1, 0.62, r * 0.1), ring(-1, 0.55, -r * 0.4)]).transpose(1, 0, 2), [[rgb(mix(colour, "#ffffff", 0.3))] * 2 + [rgb(hole)]] * n, gloss, wrap_u=True)
    return c.grid(np.array([ring(-1, 0.55, -r * 0.4), ring(-1, 0.0, -r * 0.4)]).transpose(1, 0, 2), hole, 0.1, wrap_u=True)


def _pasta_shell(length=0.15, colour="#ffe296", dark="#f0a62c", inner="#f9b92f", ribs=16, face=False):
    """A ribbed pasta shell along x, blunt at the left and pointed at the right, its opening up. face: somebody lives in it."""
    fat, wide, n, bend = length * 0.42, 126, 8, 0.12
    t, v = np.linspace(0, 1, n), np.radians(np.linspace(-wide, wide, ribs + 1))
    env = lambda k: max(0.0, 1 - (1 - (k / 0.42 if k < 0.42 else (1 - k) / 0.58)) ** 2) ** 0.55
    def at(k, q, i, f):
        r = fat * env(k) * f * (1 + (0.085 * math.cos(math.pi * i) if f == 1 else 0)) * (1 - 0.3 * max(0.0, (abs(math.degrees(q)) - 80) / (wide - 80)) ** 2)
        return length * (k - 0.5) * (0.94 if f < 1 else 1), fat - r * math.cos(q) + bend * length * (2 * k - 1) ** 2, r * math.sin(q)
    c = Clay()
    for f, step in ((1.0, 1), (0.84, 4)):  # outside and inside
        w = v[::step]
        pts = np.array([[at(k, q, i * step, f) for k in t] for i, q in enumerate(w)])
        mid = np.stack([pts[..., 0], fat + bend * length * (pts[..., 0] / length * 2) ** 2, 0 * pts[..., 0]], 2)
        nor = np.cross(np.gradient(pts, axis=1), np.gradient(pts, axis=0))
        nor /= np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-9)
        c.grid(pts, [[rgb((colour, dark)[i % 2] if f == 1 else inner)] * (n - 1) for i in range(len(w) - 1)], 0.5, normals=np.where((np.sum(nor * (pts - mid), 2, keepdims=True) > 0) == (f == 1), nor, -nor))
    for i in (0, ribs):  # its rolled edges
        c.tube([(np.array(at(k, v[i], i, 1.0)) + at(k, v[i], i, 0.84)) / 2 for k in t], [length * 0.012] + [length * 0.028] * (n - 2) + [length * 0.012], "#fff0b8", 5, 0.5)
    return c.put(eyes(length * 0.15, length * 0.33), (0.0, fat * 0.95, length * 0.02)) if face else c


def _fusillo(length=0.2, r=0.036, colour="#ff8a2a", turns=2.3, start=0.0):
    """A pasta spiral, standing."""
    q, pale, rings = np.linspace(0, TAU, 8, endpoint=False), mix(colour, "#fff0c0", 0.42), round(9 * turns)
    def ring(t):
        b, f = turns * TAU * t + start, min(1, 6 * min(t, 1 - t) + 0.4)
        return [(r * f * (math.cos(k) * math.cos(b) - 0.36 * math.sin(k) * math.sin(b)), length * t, r * f * (math.cos(k) * math.sin(b) + 0.36 * math.sin(k) * math.cos(b))) for k in q]
    c = Clay().grid(np.array([ring(t) for t in np.linspace(0, 1, rings)]).transpose(1, 0, 2), [[rgb(pale if i in (0, 3, 4, 7) else colour)] * (rings - 1) for i in range(8)], 0.45, wrap_u=True)
    return c.ball((0, length * 0.99, 0), r * 0.42, colour, 1, gloss=0.45)


def _cheese_sail(top, foot, clew, thick=0.013, colour="#ffab14"):
    """A thin triangle of cheese with holes, upright along x, its three corners (x, y); it is blown out a little to the chef."""
    a, b, d = map(np.asarray, (top, foot, clew))
    c = Clay()
    bulge = lambda u, v: 0.028 * math.sin(math.pi * u) * math.sin(math.pi * v * 0.9 + 0.1)
    at = lambda u, v, s: (*(a * (1 - v) + b * v) * (1 - u) + (a * (1 - v) + d * v) * u, s * thick / 2 - bulge(u, v))
    for s in (-1, 1):
        c.grid([[at(u, v, s) for v in np.linspace(0, 1, 6)] for u in np.linspace(0, 1, 5)], colour, 0.35, normals=np.tile((0.0, 0.0, float(s)), (5, 6, 1)))
    rim = [(0, v) for v in np.linspace(0, 1, 6)] + [(u, 1) for u in np.linspace(0.25, 1, 4)] + [(1, v) for v in np.linspace(0.8, 0, 5)]
    c.grid([[at(u, v, s) for s in (-1, 1)] for u, v in rim], "#ffd98a", 0.35)
    for u, v, r in ((0.3, 0.55, 0.013), (0.66, 0.8, 0.016), (0.22, 0.85, 0.011)):
        x, y, z = at(u, v, -1)
        c.ball((x, y, z), (r, r, 0.003), "#cf7a0a", 1).ball((x, y, z + thick), (r, r, 0.003), "#cf7a0a", 1)
    return c


def _lava(way, arms, edge, core, thick=0.012, lip=0.0):
    """What runs down a mountain. way: the mountain's outline (r, y) from where the lava begins to its foot; up to the share lip the lava covers all of it;
    arms: (direction, how far down 0..1, half the width at the top), in degrees, in their order round the mountain."""
    way = curve(way, 40)
    go = np.gradient(way, axis=0)
    out = np.stack([-go[:, 1], go[:, 0]], 1) / np.linalg.norm(go, axis=1, keepdims=True)
    at = lambda table, k: np.stack([np.interp(k * 39, range(40), table[:, i]) for i in (0, 1)], 1)
    u, cols, tone = np.linspace(0, 1, 7), [], []
    for (turn, far, w), (then, _, v) in zip(arms, arms[1:] + arms[:1]):
        gap = (then - v - turn - w) % 360
        for x, more in [(x, 0) for x in (-1, -0.98, -0.88, -0.5, 0, 0.5, 0.88, 0.98, 1)] + [(1, gap / 3), (1, gap * 2 / 3)]:
            round_ = (1 - x ** 4) ** 0.5
            k = lip + (0.05 + (far - lip - 0.05) * (1 - x ** 6) ** 0.34) * u
            lift = (1 - (1 - round_) * np.minimum(1, 4 * u)) * (1 - u ** 5) ** 0.5
            if lip:
                k, lift = np.concatenate([(0, lip / 3, lip * 2 / 3), k]), np.concatenate([(0, 1, 1), lift])
            p = at(way, k) + at(out, k) * (thick * lift - 0.003)[:, None]
            a = np.radians(turn + (w * x + more) * (way[0, 0] / p[:, 0]) ** (0 if more else 0.4)) + 0.25 * np.sin(6 * k + turn) * np.clip(k - lip - 0.05, 0, 1)
            cols.append(np.stack([p[:, 0] * np.cos(a), p[:, 1], p[:, 0] * np.sin(a)], 1)[::-1])
            tone.append([rgb(core if x in (-0.5, 0) else edge)] * (len(k) - 1))
    return Clay().grid(cols, tone, 1.0, wrap_u=True)


# -- the dishes
def bouillabaisse():
    foam, navy, blue, sky, orange = "#ffffff", "#1d4a9e", "#2f7fdc", "#8ad4f7", "#f27c1a"
    lip = lambda h: lambda a: h + 0.007 * math.sin(9 * a)
    c = _basin(_circle(0.30), [(0.55, 0, None), (0.76, 0.02, navy), (0.93, 0.085, navy), (1.0, 0.145, navy), (1.025, lip(0.178), blue), (1.02, lip(0.196), foam), (0.985, lip(0.202), foam), (0.95, 0.19, foam), (0.92, 0.15, sky)], 54)
    c.put(_broth(_circle(0.30), SOUP_Y, orange))
    # the wave that breaks over it, drawn on the inside of a cone: (how far along it, how high)
    crest = curve([(-0.45, 0.15), (-0.37, 0.215), (-0.26, 0.29), (-0.13, 0.335), (0.0, 0.338), (0.095, 0.305), (0.13, 0.25), (0.10, 0.21)], 22)
    hollow = curve([(0.36, 0.15), (0.17, 0.16), (0.03, 0.175), (-0.05, 0.21), (-0.05, 0.256), (0.0, 0.276), (0.05, 0.262), (0.07, 0.23)], 22)
    on = lambda s, y, d: ((0.258 + 0.06 * (y - 0.15) / 0.2 + d) * math.sin(s / 0.28), y, (0.258 + 0.06 * (y - 0.15) / 0.2 + d) * math.cos(s / 0.28))
    for d in (-1, 1):
        pts = np.array([[on(*(p * (1 - k) + q * k), d * 0.022 * math.sin(math.pi * k)) for k in np.linspace(0, 1, 7)] for p, q in zip(crest, hollow)])
        nor = np.cross(np.gradient(pts, axis=1), np.gradient(pts, axis=0))
        nor /= np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-9)
        c.grid(pts, [[rgb(b) for b in ((sky if i < 3 else foam, sky, blue, sky, blue, navy) if d < 0 else (foam, blue, blue, blue, blue, navy))] for i in range(21)], 0.5, normals=np.where(np.sum(nor * pts * (1, 0, 1), 2, keepdims=True) * d > 0, nor, -nor))
    for i, (k, r) in enumerate(((3.4, 0.017), (5.2, 0.022), (6.8, 0.017), (8.4, 0.027), (10.0, 0.022), (11.7, 0.031), (13.4, 0.024), (15, 0.031), (16.4, 0.024), (17.8, 0.030), (19.3, 0.024), (20.6, 0.026))):
        s, y = crest[int(k)] * (1 - k % 1) + crest[int(k) + 1] * (k % 1)
        c.ball(on(s, y - 0.008, -0.010 - 0.006 * (i % 2)), r, foam, 2, 0.05, i, gloss=0.4)
    leap = Clay().put(Clay().put(_other_way_round(_silver_fish(0.34)), yaw=-20), pitch=-42)
    return _bowlful(c, orange, lay(Clay(), (_fat_eyes("#ffab3d", (0.05, -0.215, 0.022), (0.2, 0.09, 0.02), (-0.19, 0.0, 0.024), (-0.23, -0.06, 0.014), (0.235, 0.03, 0.013), (-0.02, -0.05, 0.016)), 0, 0), (leap, 0.045, 0.01, 0, 0.064), (_pink_prawn(1.4), 0.15, -0.15, 200, 0.0), (_pink_prawn(1.4), -0.125, -0.16, 60, 0.0),
                                      (_cherry_tomato(0.044), 0.01, -0.2), (_cherry_tomato(0.04), 0.23, -0.015), (_cherry_tomato(0.04), -0.215, -0.045), (_sprig(0.08), 0.025, -0.13)))


def pearl_chowder():
    ribs, n = 15, 60
    way = lambda a: (0.312 * math.cos(a) * (1 + 0.03 * math.cos(ribs * a)), -0.062 + 0.254 * math.sin(a) * (1 + 0.03 * math.cos(ribs * a)))
    wave, foot = lambda h: lambda a: h + 0.012 * math.cos(ribs * a), (0, 0.08)
    out, deep, pale = "#ff7ea0", "#de4f7c", "#ffcbd8"
    rib = lambda i: deep if i % 4 in (1, 2) else out
    c = _basin(way, [(0.5, 0, None), (0.88, 0.07, rib), (1.0, wave(0.145), rib), (1.012, wave(0.163), out), (0.985, wave(0.172), out), (0.95, 0.158, lambda i: out if i % 4 in (1, 2) else pale), (0.9, 0.12, pale)], n, foot)
    c.put(_broth(way, 0.15, "#fff0d2", 0.93, 40, foot))
    lid = Clay()
    b, q = np.linspace(-1.2, 1.2, 37), np.linspace(0, 1, 6)
    for side in (0, 1):
        far = lambda i, k, p: 0.24 * (1 - 0.10 * (k / 1.2) ** 2) * (0.05 + 0.95 * p) * (1 + 0.03 * math.cos(TAU * i / 4) * p)
        pts = np.array([[(far(i, k, p) * math.sin(k) * 1.14, far(i, k, p) * math.cos(k), 0.052 * math.sin(math.pi * min(1, 0.12 + 0.78 * p)) * (1 - 0.5 * (k / 1.2) ** 2) + (0.018 - 0.012 * p) * side) for p in q] for i, k in enumerate(b)])
        nor = np.cross(np.gradient(pts, axis=1), np.gradient(pts, axis=0))
        nor /= np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-9)
        lid.grid(pts, [[rgb((deep if i % 4 in (1, 2) else out) if side or j == 4 else (out if i % 4 in (1, 2) else pale)) for j in range(5)] for i in range(36)], 0.5, normals=np.where((nor[..., 2:] > 0) == bool(side), nor, -nor))
    c.put(lid, (0, 0.112, 0.165), pitch=22).put(eyes(0.032, 0.085), (0, 0.296, 0.244), pitch=-10)
    left = Clay().put(Clay().put(_silver_fish(0.26), yaw=10), pitch=-36)
    pearls = [(_peeled_potato(r, 3 if r > 0.05 else 2), x, z, yaw) for r, x, z, yaw in ((0.072, 0.0, 0.035, 0), (0.047, -0.2, -0.065, 100), (0.047, -0.112, -0.12, 80), (0.047, 0.0, -0.142, 0), (0.047, 0.112, -0.12, -80), (0.047, 0.2, -0.065, -100))]
    return _bowlful(c, "#fff0d2", lay(Clay(), *pearls, (left, -0.165, 0.05, 0, 0.036), (_other_way_round(left), 0.165, 0.05, 0, 0.036), (_sprig(0.075), -0.05, -0.07, -34, 0.004), (_sprig(0.075), 0.05, -0.07, 34, 0.004), (_sprig(0.07), 0.0, 0.105, 0, 0.004)), (0, 0.15, -0.055))


def lobster_bisque():
    wood = lambda i: ("#b8743a", "#cf8a48", "#a9652f")[i // 3 % 3]
    c = _basin(_circle(0.285), [(0.82, 0, None), (0.95, 0.10, wood), (1.02, 0.186, wood), (1.02, 0.198, "#e0a562"), (0.95, 0.2, "#e0a562"), (0.92, 0.19, "#8a4f24"), (0.90, 0.15, "#8a4f24")], 45, gloss=0.3)
    for y, r in ((0.045, 0.255), (0.135, 0.281)):
        c.lathe([(r - 0.004, y - 0.013), (r + 0.006, y - 0.010), (r + 0.007, y + 0.011), (r + 0.003, y + 0.014)], "#f2b632", 36, gloss=1.0)
    soup_ = "#ff8d5c"
    c.put(_broth(_circle(0.285), SOUP_Y, soup_, n=36))
    red, pale, deep = "#e8301a", "#ffa587", "#b81f12"
    lob = Clay().ball((0, 0.062, -0.055), (0.082, 0.074, 0.10), red, 3, gloss=0.8).ball((0, 0.042, -0.078), (0.07, 0.054, 0.095), pale, 2, gloss=0.4)
    lob.put(eyes(0.032, 0.08), (0, 0.098, -0.10)).put(smile(0.066, "#6e120a", 0.006), (0, 0.054, -0.168), pitch=-52)
    for i, (z, y, w) in enumerate(((0.045, 0.03, 0.082), (0.087, 0.045, 0.078), (0.128, 0.056, 0.071), (0.167, 0.058, 0.063), (0.20, 0.050, 0.054))):  # the back, up and over the rim
        lob.ball((0, y, z), (w, 0.05, 0.027), red, 2, gloss=0.8).ball((0, y - 0.001, z + 0.021), (w * 0.95, 0.049, 0.013), pale, 2, gloss=0.4)
    for a in (-66, -33, 33, 66, 0):
        lob.put(paddle([(0, 0), (0, 0.045), (0, 0.095)], [0.014, 0.034, 0.016], red if a % 66 else deep, 0.35), (0.012 * a / 33, 0.052, 0.208), yaw=a, pitch=-24)
    for k in (-1, 1):
        lob.tube([(k * 0.05, 0.05, -0.05), (k * 0.13, 0.074, -0.045), (k * 0.19, 0.06, -0.085), (k * 0.195, 0.045, -0.12)], [0.024, 0.022, 0.022, 0.024], [red, pale, red], 7, 0.6)
        lob.put(claw(0.145, red, k), (k * 0.193, 0.026, -0.10), yaw=180 + k * 4)
        lob.tube(curve([(k * 0.03, 0.10, -0.14), (k * 0.075, 0.15, -0.15), (k * 0.13, 0.17, -0.02), (k * 0.165, 0.12, 0.10)], 7), [0.008, 0.008, 0.007, 0.007, 0.006, 0.004, 0.002], deep, 5)
        for z, d in ((0.0, 0.0), (0.05, 0.03)):
            lob.tube([(k * 0.06, 0.03, z), (k * 0.125, 0.045, z + d), (k * 0.165, 0.004, z + d * 1.7)], [0.011, 0.010, 0.004], red, 5, 0.5)
    return _bowlful(c, soup_, lay(Clay(), (_cream_swirl(0.238, 1.5, 0.013), 0, 0), (lob, 0, 0.0), (_cherry_tomato(0.047), -0.195, 0.095), (_cherry_tomato(0.047), 0.195, 0.095), (_sprig(0.08), -0.135, 0.135, -20), (_sprig(0.08), 0.135, 0.135, 20)), grow=0.95)


def spaghetti_marina():
    way = lambda a: (-0.085 + 0.215 * math.cos(a), 0.2 * math.sin(a) * (1 - 0.22 * math.cos(a)))
    blue, deep, pale = "#3f9be0", "#2a78c4", "#f2fbff"
    belly = lambda i: "#bfe3f7" if i % 3 == 0 else pale
    whale = _basin(way, [(0.5, 0, None), (0.86, 0.012, belly), (1.0, 0.05, belly), (1.045, 0.10, belly), (1.045, 0.15, blue), (1.0, 0.19, blue), (0.93, 0.205, blue), (0.88, 0.2, deep), (0.84, 0.18, deep), (0.81, 0.14, deep)], 42, (-0.085, 0))
    whale.put(_broth(way, SOUP_Y, "#e8452a", 0.84, 36, (-0.085, 0)))
    whale.tube([(0.05, 0.092, 0), (0.12, 0.088, 0), (0.175, 0.105, 0), (0.205, 0.16, 0.0), (0.205, 0.23, 0.0)], [0.09, 0.08, 0.06, 0.042, 0.03], blue, 12, 0.6)
    whale.tube([(-0.085 + (way(a)[0] + 0.085) * 1.055, 0.124 + 0.04 * (a - 3.75) ** 2, way(a)[1] * 1.055) for a in np.linspace(3.0, 4.5, 10)], 0.008, "#143a66", 6)
    whale.put(paddle([(0.0, 0.0), (0.03, -0.06), (0.09, -0.10), (0.14, -0.11)], [0.03, 0.042, 0.034, 0.006], blue), (-0.02, 0.012, -0.17))
    c = Clay().put(whale, yaw=-24).put(fluke(0.125, blue), (0.186, 0.232, 0.083), pitch=-58, yaw=-8).put(eyes(0.034, 0.086), (-0.186, 0.186, -0.165))
    nest, gold = lay(Clay().ball((0, 0, 0), (0.15, 0.05, 0.15), "#f0b83c", 2), (noodles(0.165, 0.065, "#ffd75e", 8, 3, 0.0125), 0, 0)), ("#ffd75e", "#f7c545")
    for i in range(6):  # its spout
        a = i * TAU / 6 + 0.25
        nest.tube([(0.012 * math.cos(a) + q * math.cos(a), y, 0.05 + 0.012 * math.sin(a) + q * math.sin(a)) for q, y in curve([(0, 0.05), (0, 0.11), (0.012, 0.16), (0.045, 0.182), (0.075, 0.155), (0.072, 0.125), (0.052, 0.128)], 9)], 0.0105, gold[i % 2], 5, 0.35)
    lay(nest, (_poured(_mound(0.17, 0.078), 0.118, "#e2321c", 1, n=32), 0, 0), *[(_pink_prawn(1.1), x, z, yaw, 0.045) for x, z, yaw in ((-0.105, 0.07, 280), (0.12, 0.0, 80), (0.045, -0.115, 160))], (_sprig(0.065), -0.01, 0.0, 0, 0.08))
    return _bowlful(c, "#e8452a", nest, (-0.078, SOUP_Y - 0.004, -0.035), 1.45)


def shipwreck_pasta():
    sea, foam, sauce = "#0f98ad", "#e8fbff", "#ffc93c"
    lip = lambda h: lambda a: h + 0.007 * math.sin(12 * a)
    c = _basin(_circle(0.325), [(0.6, 0, None), (0.8, 0.012, sea), (0.95, 0.04, sea), (1.02, lip(0.086), sea), (1.015, lip(0.100), foam), (0.98, lip(0.100), foam), (0.94, 0.08, sea), (0.88, 0.05, "#5fd0d2")], 48)
    c.put(_broth(_circle(0.325), 0.062, sauce, 0.90, 36))
    pasta, shade = "#fff0be", "#ffd27c"
    ship, s = Clay(), np.linspace(1, -1, 9)
    beam = lambda k: 0.095 * (1 - max(0.0, -k) ** 2.4) ** 0.62 * (1 - 0.15 * max(0.0, k) ** 2)
    sheer = lambda k: 0.05 * k * k + 0.035 * max(0.0, -k) ** 3
    for i, (wide, y) in enumerate(((0.70, 0.010), (0.90, 0.050), (1.06, 0.094))):  # its planks run from the stern round the bow and back
        half = [(0.01 + (0.225 + 0.02 * i) * k, y + sheer(k) * (0.5 + 0.25 * i), beam(k) * wide) for k in s]
        ship.put(_pasta_ribbon(curve(half + [(x, h, -z) for x, h, z in half[-2::-1]], 25), (0, 1, 0), 0.029, 0.010, (shade, pasta, shade)[i], 0.006, 11))
    deck = np.array([[(0.01 + 0.235 * k, 0.084 + sheer(k) * 0.95, beam(k) * 0.98 * q) for q in (-1, -0.33, 0.33, 1)] for k in s])
    ship.grid(deck, np.tile([rgb("#d99a42"), rgb("#e8b05a"), rgb("#d99a42")], (8, 1, 1)), 0.3, normals=np.tile((0.0, 1.0, 0.0), (9, 4, 1)))
    rig = Clay().put(_pasta_tube([(0, 0.0, 0), (0.004, 0.13, 0), (0, 0.268, 0)], 0.0165)).leaf((0.012, 0.248, 0), 0.10, 0.06, "#e8402c", "#ff6a50", yaw=90, roll=-60, curl=0.06, n=4)
    rig.put(_cheese_sail((0.028, 0.222), (0.028, 0.03), (0.235, 0.055))).put(_cheese_sail((-0.028, 0.232), (-0.028, 0.045), (-0.205, 0.08)))
    ship.put(rig, (0.01, 0.088, 0.0), pitch=4, roll=3)
    for x in (-0.05, 0.05, 0.15):
        ship.put(_pasta_tube([(x, 0.068, -0.05), (x, 0.072, -0.145)], 0.0195))
    ship.put(_silver_fish(0.16), (-0.14, 0.112, -0.056), pitch=-60)
    swell, t = Clay(), np.linspace(-1, 1, 9)  # waves of cheese
    for x, z, w in ((0.0, -0.14, 0.055), (-0.25, 0.02, 0.04), (0.26, 0.045, 0.036), (-0.015, -0.235, 0.05), (0.2, -0.085, 0.036), (-0.2, -0.085, 0.036)):
        swell.tube(np.stack([x + w * t, 0.004 + 0 * t, z + w * 0.45 * np.abs(np.sin(np.pi * t))], 1), 0.0075 * (1.15 - np.abs(t)), "#fff3c0", 5, 0.8)
    return _bowlful(c, sauce, lay(Clay(), (Clay().put(Clay().put(ship, roll=-9), pitch=22), 0.0, 0.05, 6, -0.034), (swell, 0, 0), (Clay().put(_silver_fish(0.24), pitch=-34), -0.14, -0.165, 0, 0.026), (Clay().put(_other_way_round(_silver_fish(0.2)), pitch=-34), 0.15, -0.165, 0, 0.022)), (0, 0.062, 0), 0.95)


def jellyfish_pasta():
    glaze, glow, sauce, gold = "#262b68", "#5fd3ea", "#fff1dc", ("#ffd84f", "#f7bf3a", "#ffe382")
    lip = lambda h: lambda a: h + 0.006 * math.sin(8 * a)
    c = _basin(_circle(0.297), [(0.55, 0, None), (0.76, 0.018, glaze), (0.94, 0.085, glaze), (1.01, 0.145, glaze), (1.03, lip(0.172), glow), (1.0, lip(0.187), glow), (0.95, 0.177, glaze), (0.91, 0.14, glaze)], 44)
    c.put(_broth(_circle(0.297), 0.156, sauce, n=36))
    for i, a in enumerate(np.radians(np.linspace(195, 345, 9))):
        y, q = ((0.112, 0.292), (0.07, 0.27))[i % 2]
        c.ball((q * math.cos(a), y, q * math.sin(a)), (0.011, 0.007)[i % 2], glow, 1, gloss=0.5)
    out = food.DISHES
    def drift(x, z, r, arms, far, seed, main, turn=0.0):
        """One jellyfish: its cap leans back, its arms drift to the chef; those of the main one hang over the rim of the bowl."""
        m = Clay()
        for i in range(arms):
            k = 2 * i / (arms - 1) - 1
            t = np.linspace(0, 1, 11 if main else 8)
            px = r * 0.8 * k + (0.02 if main else 0.0) * t * k + 0.018 * t ** 0.5 * np.sin(8.5 * t + 1.9 * i + seed)
            path = list(zip(px, np.maximum(0.011, 0.045 - 0.11 * t), -(far - abs(k) * 0.05) * t + 0.01))
            if out and main:
                a = px[-1]
                path += [(a, 0.044, -0.293 + 0.5 * a * a - z), (a, 0.031, -0.314 + 1.0 * a * a - z), (a * 1.0, -0.02, -0.317 + 1.2 * a * a - z), (a + 0.010 * (-1) ** i, -0.065 - 0.022 * (i % 3), -0.306 + 1.2 * a * a - z)]
            m.tube(path, [0.0125] * (len(path) - 1) + [0.007], gold[i % 3], 6 if main else 5, 0.4)
        return Clay().put(m.put(_mushroom_jellyfish(r, n=27 if main else 18), (0, r * 0.22, 0), pitch=64), yaw=turn), x, z
    return _bowlful(c, sauce, lay(Clay(), drift(-0.195, 0.0, 0.072, 4, 0.15, 1.0, False, 20), drift(0.195, 0.0, 0.072, 4, 0.15, 2.2, False, -20), drift(0.0, 0.075, 0.135, 7, 0.33, 0.4, True), (_sprig(0.08), -0.17, 0.12, -40, 0.004), (_sprig(0.08), 0.17, 0.12, 40, 0.004)), (0, 0.156, 0), 0.98)


def seashell_pasta():
    red, light, dots, sauce = "#ee4530", "#ff7f5e", "#ffe6bd", "#ffc01f"
    far = lambda a: 0.215 + 0.125 * (0.5 + 0.5 * math.cos(5 * (a - math.pi / 2))) ** 1.25
    rows = ((1.0, 0.0), (1.02, 0.022), (0.93, 0.05), (0.66, 0.082), (0.32, 0.110), (0.06, 0.142), (-0.06, 0.150), (-0.17, 0.142), (-0.24, 0.108))
    c = Clay().grid([[(q * math.cos(a), y, q * math.sin(a)) for k, y in rows for q in [0.215 + (far(a) - 0.215) * k if k > 0 else 0.215 + 0.12 * k]] for a in np.linspace(0, TAU, 60, endpoint=False)],
                    [[rgb("#b8321f")] + [rgb(red)] * 4 + [rgb(light)] * 2 + [rgb("#b8321f")]] * 60, 0.6, wrap_u=True)
    for i in range(5):
        a = math.pi / 2 + i * TAU / 5
        for q, y, r in ((0.240, 0.117, 0.020), (0.274, 0.090, 0.0165), (0.304, 0.066, 0.013)):
            c.ball((q * math.cos(a), y, q * math.sin(a)), (r, r * 0.8, r), dots, 1, gloss=0.4)
    c.put(_broth(_circle(0.215), 0.126, sauce, 0.92, 32))
    for a, w, deep in ((-2.36, 0.038, 0.09), (0.12, 0.036, 0.095)):  # some of the sauce runs over
        way = [(q * math.cos(a), y, q * math.sin(a)) for q, y in ((0.18, 0.132), (0.207, 0.152), (0.226, 0.138), (0.240, deep + 0.02), (0.250, deep))]
        c.tube(way, [w * 1.2, w, w * 0.8, w * 0.7, w * 0.7], sauce, 8, 1.0).ball(way[-1], w * 0.78, sauce, 2, gloss=1.0)
    open_, back = Clay().put(_pasta_shell(0.155), pitch=-16), Clay().put(_pasta_shell(0.155), (0, 0.10, 0), pitch=158)
    cream = Clay().ball((0, 0.01, 0), (0.046, 0.02, 0.044), "#fffdf6", 2, gloss=0.6).ball((0.003, 0.030, 0), (0.032, 0.017, 0.031), "#fffdf6", 2, gloss=0.6).ball((0, 0.046, 0.003), (0.017, 0.017, 0.017), "#fffdf6", 2, gloss=0.6)
    meal = lay(Clay().ball((0, -0.012, 0.03), (0.17, 0.075, 0.14), sauce, 2, gloss=1.0), (back, -0.135, 0.055, 35, -0.005), (open_, 0.135, 0.055, 145, 0.02), (back, 0.015, 0.115, 5, 0.03), (open_, -0.055, 0.02, 12, 0.062), (back, 0.075, 0.0, -30, 0.045), (open_, -0.145, -0.055, 60, 0.0), (back, 0.155, -0.05, 100, -0.02),
               (Clay().put(_pasta_shell(0.215, face=True), pitch=-26), 0.0, -0.115, 0, 0.012), (cream, 0.03, 0.08, 0, 0.126), (_sprig(0.065), 0.055, 0.09, 50, 0.135))
    return _bowlful(c, sauce, meal, (0, 0.126, 0), 1.26)


def kelp_forest_soup():
    skin, spot, brown, tan, light, soup_ = "#58ad48", "#2f7d34", "#8f5426", "#b87434", "#e6b566", "#a4dd4b"
    c = Clay()
    for k in (-1, 1):
        c.put(paddle([(k * 0.13, -0.08), (k * 0.22, -0.145), (k * 0.285, -0.10), (k * 0.30, -0.01)], [0.045, 0.054, 0.040, 0.008], skin, spots=spot), (0, 0.004, 0))
        c.put(paddle([(k * 0.13, 0.17), (k * 0.19, 0.205), (k * 0.215, 0.225)], [0.045, 0.045, 0.018], skin, spots=spot), (0, 0.004, 0))
    c.ball((0, 0.085, -0.252), (0.068, 0.06, 0.075), skin, 3, gloss=0.5).ball((0, 0.06, -0.2), (0.058, 0.045, 0.08), skin, 2, gloss=0.4)
    c.put(eyes(0.027, 0.072), (0, 0.118, -0.254)).put(smile(0.055, "#1f5226", 0.005), (0, 0.083, -0.320), pitch=-50)
    plate = lambda i: (light if i % 6 == 0 else brown if i // 6 % 2 else tan)
    c.put(_basin(lambda a: (0.232 * math.cos(a), 0.03 + 0.222 * math.sin(a)), [(0.7, 0.03, None), (0.92, 0.042, brown), (1.03, 0.075, light), (1.04, 0.10, plate), (0.985, 0.148, plate), (0.955, 0.158, light), (0.92, 0.152, light), (0.89, 0.11, brown)], 48, (0, 0.03), 0.5))
    c.put(_broth(lambda a: (0.232 * math.cos(a), 0.222 * math.sin(a)), 0.132, soup_, 0.93, 36), (0, 0, 0.03))
    meal = Clay().put(_cream_swirl(0.19, 1.25, 0.015, "#ffffff", 0.35, 3.0))
    for i, (q, x, z, up) in enumerate(((0.115, 0.01, 0.095, 0.045), (0.098, -0.125, 0.04, 0.026), (0.092, 0.13, 0.035, 0.022), (0.068, -0.01, -0.03, 0.02))):  # trees with a trunk
        meal.tube([(x, -0.01, z), (x * 0.97, up + q * 0.4, z)], [q * 0.3, q * 0.24], "#c5df93", 8, 0.35).put(broccoli(q, i, stalk=False), (x, up + q * 0.5, z), yaw=40 * i)
    lay(meal, *[(Clay().ball((0, q * 0.6, 0), q, "#ffdc78", 2, 0.05, i, 0.5, gloss=0.5), x, z, yaw) for i, (q, x, z, yaw) in enumerate(((0.037, 0.06, -0.115, 20), (0.034, -0.105, -0.085, 50), (0.032, 0.125, -0.07, 10), (0.03, -0.03, -0.14, 35)))])
    return _bowlful(c, soup_, meal, (0, 0.132, 0.03), 1.35)


def anemone_pasta():
    pink, deep, light, sauce = "#e8407e", "#b32a62", "#ff8fb4", "#e32f1b"
    fold = lambda i: deep if i % 4 == 0 else pink
    frill = lambda a: (0.262 * math.cos(a) * (1 + 0.025 * math.cos(12 * a)), 0.262 * math.sin(a) * (1 + 0.025 * math.cos(12 * a)))
    c = _basin(frill, [(1.14, 0.0, None), (1.12, 0.02, fold), (0.97, 0.055, fold), (0.95, 0.095, fold), (1.03, 0.135, fold), (1.06, 0.156, light), (1.0, 0.168, light), (0.93, 0.158, light), (0.88, 0.12, deep)], 48)
    c.put(_broth(_circle(0.262), 0.142, sauce, 0.92, 32))
    meal = Clay().ball((0, 0, 0), (0.17, 0.05, 0.17), sauce, 2, gloss=1.0)
    for count, r, tilt, length, turn in ((14, 0.182, 62, 0.125, 0.1), (9, 0.118, 38, 0.142, 0.35), (4, 0.055, 18, 0.145, 0.78)):
        for i in range(count):
            a, b = i * TAU / count + turn, math.radians(tilt)
            go, up = np.array([math.sin(a), 0, math.cos(a)]), np.array([0, 1.0, 0])
            path = [go * r + go * length * (k * math.sin(b * 0.7) + 0.35 * k * k * math.sin(b)) + up * length * (k * math.cos(b * 0.7) + 0.02) for k in (0, 0.55, 1.0)]
            meal.put(_pasta_tube(path, 0.0245, "#ffe88f", "#ffcf4a", n=8))
    swim = Clay().put(_mushroom_fish(0.175), pitch=-38)
    lay(meal, (swim, -0.118, -0.155, 14, 0.09), (_other_way_round(swim), 0.122, -0.15, -14, 0.09), (swim, 0.0, 0.0, 0, 0.15))
    return _bowlful(c, sauce, meal, (0, 0.142, 0), 1.0)


def coral_garden_pasta():
    glaze, light, deep, sauce = "#7a4fd0", "#c9a9ff", "#52309c", "#ffd04a"
    knob = lambda h: lambda a: h + 0.012 * abs(math.sin(6 * a))
    c = _basin(_circle(0.305), [(0.6, 0, None), (0.78, 0.012, deep), (0.95, 0.055, glaze), (1.02, 0.10, glaze), (1.03, knob(0.125), light), (0.99, knob(0.138), light), (0.94, 0.13, glaze), (0.9, 0.09, deep)], 48)
    c.put(_broth(_circle(0.305), 0.108, sauce, 0.93, 36))
    red, orange, yellow = "#f0402c", "#ff8a1c", "#ffc41f"
    meal = Clay().ball((0, 0, 0.05), (0.22, 0.05, 0.16), sauce, 2, gloss=0.8)
    for i, (x, z, roll, pitch, length, r, turns, colour) in enumerate(((0.0, 0.13, 0, 22, 0.25, 0.047, 2.7, red), (-0.065, 0.115, 22, 20, 0.215, 0.044, 2.4, yellow), (0.065, 0.115, -22, 20, 0.215, 0.044, 2.4, orange), (-0.135, 0.075, 46, 14, 0.2, 0.042, 2.2, orange), (0.135, 0.075, -46, 14, 0.2, 0.042, 2.2, yellow))):
        meal.put(_fusillo(length, r, colour, turns, i), (x, 0.0, z), roll=roll, pitch=pitch)
    swim = Clay().put(_pink_prawn(1.35, face=True), pitch=-16)
    lay(meal, (broccoli(0.096, 2), -0.08, -0.01, 0, 0.004), (broccoli(0.096, 5), 0.085, -0.01, 30, 0.004), (swim, -0.125, -0.135, 40, 0.004), (_other_way_round(swim), 0.125, -0.135, -40, 0.004))
    for i, (x, _, z, yaw) in enumerate(scatter(14, 0.07, 3)):  # grated cheese
        meal.ball((x * 0.8, 0.012 + 0.012 * (i % 3), z - 0.155), (0.034, 0.007, 0.009), ("#ff9d14", "#fff0b0")[i % 2], 0, yaw=yaw, pitch=10)
    return _bowlful(c, sauce, meal, (0, 0.108, 0), 0.94)


def lagoon_stew():
    glaze, light, dark, stew = "#12a07c", "#7fe6b8", "#0b6b55", "#f2a71a"
    n, turns = 42, np.linspace(0, TAU, 42, endpoint=False)
    body = lambda a: (-0.045 + 0.25 * math.cos(a) * (1 - 0.10 * min(0.0, math.cos(a)) * math.cos(a)), 0.24 * math.sin(a) * (1 - 0.18 * math.cos(a) ** 3))
    hole = lambda a: (0.026 + 0.19 * math.cos(a), 0.192 * math.sin(a))
    rows = ((0.74, 0.0, 0.0), (0.98, 0.0, 0.09), (1.01, 0.0, 0.15), (0.985, 0.12, 0.178), (0.98, 0.55, 0.192), (0.98, 0.94, 0.192), (0.98, 1.03, 0.182), (0.98, 1.1, 0.15))
    band = lambda i, j: light if j == 5 or 1 <= j <= 4 and any(k <= i < k + 4 for k in (7, 13, 26, 32)) else dark if j in (0, 6) else glaze
    c = Clay().grid([[(body(a)[0] * f * (1 - k) + hole(a)[0] * k, y, body(a)[1] * f * (1 - k) + hole(a)[1] * k) for f, k, y in rows] for a in turns], [[rgb(band(i, j)) for j in range(7)] for i in range(n)], 0.8, wrap_u=True)
    c.put(_broth(lambda a: (0.19 * math.cos(a), 0.192 * math.sin(a)), SOUP_Y, stew, 0.96, 28), (0.026, 0, 0))
    for k in (-1, 1):
        c.put(paddle([(0.18, 0), (0.255, k * 0.07), (0.295, k * 0.135)], [0.05, 0.05, 0.02], glaze, 0.35, spots=light), (0, 0.11, 0))
    for x, z in ((-0.12, 0.205), (-0.045, 0.23), (0.03, 0.222)):
        c.put(paddle([(x, z), (x + 0.025, z + 0.045), (x + 0.06, z + 0.082)], [0.044, 0.036, 0.006], light, 0.4), (0, 0.12, 0))
    c.put(paddle([(-0.03, -0.215), (0.02, -0.255), (0.085, -0.275)], [0.04, 0.045, 0.008], light, 0.4), (0, 0.075, 0))
    c.put(eyes(0.034, 0.072), (-0.237, 0.176, 0.035)).put(smile(0.075, "#064034", 0.007), (-0.232, 0.194, -0.045), pitch=-8, yaw=8)
    leap, slab = Clay().put(_silver_fish(0.195, bow=0.15), pitch=-26), Clay().put(_mushroom_slice(0.095), pitch=-16)
    meal = lay(Clay(), (leap, -0.02, -0.103, 0, 0.022), (_other_way_round(leap), -0.01, 0.125, 0, 0.02), (_pink_prawn(0.95), 0.13, 0.03, 100, 0.0), (_pink_prawn(0.95), -0.125, 0.0, 270, 0.0), (slab, 0.115, -0.10, 140, 0.004), (slab, -0.105, -0.095, 20, 0.004), (slab, 0.095, 0.12, 200, 0.004), (slab, -0.11, 0.105, -40, 0.004),
               *around(3, 0.042, lambda i: _peeled_potato(0.036), 0.3, 0.0), (_sprig(0.07, 4, 220), 0, -0.01, 0, 0.045))
    return _bowlful(c, stew, meal, (0.026, SOUP_Y, 0), 1.42)


def volcano_soup():
    rock, edge, soup_, mash, crust, hot, lava = "#3f4a63", "#7683a3", "#e0331c", "#ffe7a4", "#dd9a3e", "#ffb21a", "#e5281c"
    n, rnd = 26, random.Random(4)
    bump = [1 + rnd.uniform(-0.03, 0.03) for _ in range(n)]
    c = _basin(lambda a: tuple(0.32 * bump[round(a / TAU * n) % n] * q for q in (math.cos(a), math.sin(a))), [(0.6, 0, None), (0.8, 0.02, rock), (0.96, 0.06, lambda i: rock if i % 2 else "#4d5975"), (1.03, 0.105, lambda i: "#4d5975" if i % 3 else rock), (1.0, 0.13, edge), (0.93, 0.126, edge), (0.89, 0.09, rock)], n, gloss=0.25)
    c.put(_broth(_circle(0.32), 0.10, soup_, 0.92, 36))
    slope = [(0.21, -0.012), (0.185, 0.012), (0.155, 0.055), (0.13, 0.105), (0.114, 0.155), (0.104, 0.20), (0.098, 0.222), (0.086, 0.230), (0.074, 0.216), (0.068, 0.18)]
    heap = lambda a: tuple((1 + 0.035 * math.cos(9 * a + 1) + 0.02 * math.cos(4 * a)) * q for q in (math.cos(a), math.sin(a)))
    hill = _basin(heap, [(q, y, k) for (q, y), k in zip(slope, [None, mash, mash, mash, mix(mash, crust, 0.3), mix(mash, crust, 0.65), crust, crust, crust, "#b8481c"])], 45, gloss=0.35)
    hill.lathe([(0.08, 0.196), (0.055, 0.204), (0.028, 0.208), (0, 0.209)], [lava, "#ff6a1f", hot], 20, gloss=1.0)
    for x, z, r in ((0.02, -0.018, 0.019), (-0.026, 0.006, 0.015), (0.012, 0.026, 0.016)):  # it boils
        hill.ball((x, 0.207, z), r, "#ffd23c", 2, gloss=1.0)
    hill.put(_lava(slope[6::-1], [(-172, 0.62, 15), (-122, 1.0, 20), (-66, 0.98, 22), (-10, 0.72, 16), (45, 0.95, 20), (100, 0.6, 16), (145, 0.95, 17)], "#cf1d10", "#ef3a1c", 0.018))
    hill.put(_lava(slope[::-1], [(-150, 0.74, 15), (-95, 0.88, 17), (-40, 0.78, 15), (20, 0.72, 15), (75, 0.6, 14), (125, 0.76, 14)], "#ff9d12", "#ffc53a", 0.021, 0.36))
    face = star(0.092, "#ffb21a", "#fff0b0", 0.032).put(eyes(0.0155, 0.036), (0, 0.030, 0.008)).put(smile(0.034, "#8a4a08", 0.004), (0, 0.034, -0.022), pitch=-10)
    meal = lay(Clay(), (hill, 0, 0.08), (Clay().put(face, pitch=-14), -0.13, -0.18, 12, 0.012), (_cherry_tomato(0.047), 0.12, -0.19), (_cherry_tomato(0.04), -0.252, -0.03), (_cherry_tomato(0.038), 0.25, -0.02), *[(Clay().ball((0, 0.018, 0), 0.033, "#ffdc78", 2, 0.05, i, 0.5), x, z, yaw) for i, (x, z, yaw) in enumerate(((0.02, -0.235, 20), (0.205, -0.12, 50), (-0.22, -0.105, 10)))])
    return _bowlful(c, soup_, meal, (0, 0.10, 0), 1.0)


# ---- 7 from the roasting tray
# -- shapes


def _frame(points, n, lift=(0, 1, 0)):
    """For _body(): its middle line, which way its side and its top look, half its width, its reach up and down, at n places."""
    q = curve(points, n)
    t = np.gradient(q[:, :3], axis=0)
    side = np.cross(lift, t)
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    top = np.cross(t, side)
    return q[:, :3], side, top / np.linalg.norm(top, axis=1, keepdims=True), *np.maximum(q[:, 3:], 0).T


def _body(points, colour, n=24, m=18, gloss=0.6, lift=(0, 1, 0), rough=0.0):
    """A smooth solid through points (x, y, z, half its width, its reach up, its reach down). colour: one, or colour(share of the length, angle);
    where it runs to the right, 0 degrees is its side to the chef, 90 its top, 180 its far side. lift: where up is, not along it. rough: minced meat."""
    p, side, top, w, up, down = _frame(points, n, lift)
    a, rnd = -np.arange(m) * TAU / m, random.Random(n)
    out = [p + (side * (w * math.cos(b))[:, None] + top * ((up if math.sin(b) > 0 else down) * math.sin(b))[:, None]) * [[1 + rnd.uniform(-rough, rough)] for _ in p] for b in a]
    if callable(colour):
        colour = np.array([[rgb(colour((j + 0.5) / (n - 1), math.degrees(b) % 360)) for j in range(n - 1)] for b in a - TAU / m / 2])
    return Clay().grid(out, colour, gloss, wrap_u=True)


def _share(points, x, axis=0):
    """Where along a _body() that runs along x (or z: axis 2) it reaches x."""
    return float(np.interp(x, [q[axis] for q in points], np.linspace(0, 1, len(points))))


def _on(points, t, angle, off=0.0, lift=(0, 1, 0)):
    """The spot on a _body() at a share of its length and an angle, off above its skin."""
    p, side, top, w, up, down = _frame(points, 121, lift)
    i, b = int(round(t * 120)), math.radians(angle)
    return p[i] + side[i] * (w[i] + off) * math.cos(b) + top[i] * ((up if math.sin(b) > 0 else down)[i] + off) * math.sin(b)


def _string(points, spots, thick, colour, gloss=0.4, off=0.0, n=6):
    """A cord on a _body() over spots (share of its length, angle)."""
    return Clay().tube([_on(points, t, a, off) for t, a in spots], thick, colour, n, gloss, cap=False)


def _mince_bumps(points, n, size, colours, seed=0, lift=(0, 1, 0), ends=(0.08, 0.92)):
    """Low bumps all over a _body(): minced meat."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        t, a = ends[0] + (ends[1] - ends[0]) * (i + rnd.random()) / n, i * 137.5 + rnd.uniform(-25, 25)
        at, k = _on(points, t, a, -0.001, lift), rnd.uniform(0.7, 1.3) * size
        up = _on(points, t, a, 0.02, lift) - at
        up /= np.linalg.norm(up)
        d = np.cross(up, [rnd.gauss(0, 1) for _ in range(3)])
        d /= np.linalg.norm(d)
        way = [d * math.cos(b) + np.cross(up, d) * math.sin(b) * 0.7 for b in np.arange(6) * TAU / 6]
        c.add([(at + up * k * 0.35, at + way[j] * k, at + way[j - 1] * k) for j in range(6)], [(up, way[j] + up, way[j - 1] + up) for j in range(6)], colours[i % len(colours)], 0.5)
    return c


def _shades(*colours, steps=8):
    """share of 0..1 -> a colour between the given ones, in steps: a dish has few colours."""
    tones = [mix(colours[min(int(k), len(colours) - 2)], colours[min(int(k), len(colours) - 2) + 1], k - min(int(k), len(colours) - 2)) for k in np.linspace(0, len(colours) - 1, steps)]
    return lambda t: tones[int(min(max(t, 0), 0.999) * steps)]


def _lying(c, length, r):
    """What was turned round the y axis, laid along x on the plate."""
    return Clay().put(Clay().put(c, (0, -length / 2, 0)), (0, r, 0), roll=-90)


# -- food
def _drumstick(length=0.2, r=0.055, colour="#c9742a"):
    """A roast leg along x, its bone to the right, its middle at x = 0."""
    dark, light = mix(colour, "#7a3a12", 0.45), mix(colour, "#ffc46a", 0.35)
    c = Clay().lathe([(0, 0), (r * 0.55, length * 0.03), (r * 0.9, length * 0.13), (r, length * 0.27), (r * 0.9, length * 0.43), (r * 0.62, length * 0.58), (r * 0.4, length * 0.69), (r * 0.36, length * 0.75), (r * 0.24, length * 0.75)],
                     [light, light, colour, colour, colour, dark, dark, dark], 14, gloss=0.8)
    c.lathe([(r * 0.22, length * 0.73), (r * 0.2, length * 0.92)], "#fbf1dc", 8, gloss=0.4)
    for z in (-1, 1):
        c.ball((0, length * 0.94, z * r * 0.17), r * 0.27, "#fffaf0", 1, gloss=0.5)
    return _lying(c, length, r)


def _spud(size=0.045, seed=0, colour="#f2bd52"):
    """A small round potato, browned in the oven."""
    return Clay().ball((0, size * 0.86, 0), (size * 1.12, size * 0.88, size), colour, 2, 0.05, seed, gloss=0.5, spots=("#dc9a38", 0.16))


def _baby_carrot(length=0.13, r=0.024, green=True):
    """A small whole carrot along x, its tip to the right."""
    c = Clay().lathe([(0, 0), (r * 0.75, length * 0.02), (r, length * 0.12), (r * 0.92, length * 0.4), (r * 0.66, length * 0.75), (r * 0.3, length * 0.96), (0, length)], ["#f07a18", "#ff9430", "#ff8a24", "#ff9430", "#f5821f", "#e56c10"], 10, gloss=0.6)
    for k in (-1, 0, 1) if green else ():
        c.tube([(0, length * 0.02, 0), (k * r * 0.5, -length * 0.13, 0.3 * r * k), (k * r * 1.1, -length * 0.26, 0.5 * r * k)], [r * 0.3, r * 0.34, r * 0.14], ("#5cb03c", "#77c24a")[k % 2], 5, 0.4)
    return _lying(c, length, r)


def _carrot_coin(r=0.036, h=0.013, n=11):
    """A slice of carrot."""
    return Clay().lathe([(r * 0.96, 0), (r, h * 0.5), (r * 0.9, h), (r * 0.46, h * 1.04), (0, h * 1.04)], ["#e06d10", "#f07a18", "#ff962e", "#ffbc5c"], n, gloss=0.6)


def _whole_tomato(r=0.045, turn=0.0):
    """A small whole tomato with its green star."""
    c = Clay().ball((0, r * 0.9, 0), (r, r * 0.92, r), "#e23a24", 2, 0.01, 1, gloss=1.0)
    return c.lathe([(r * 0.78, r * 1.56), (r * 0.34, r * 1.83), (0, r * 1.86)], ["#4aa83a", "#5cb846"], 10, gloss=0.4, wobble=lambda a, q, y: (q * (1 if round((a - turn % 1) / TAU * 10) % 2 else 0.42), y + (0 if round((a - turn % 1) / TAU * 10) % 2 else r * 0.24) * (q > r * 0.5)))


def _cob(length=0.2, r=0.045, thin=0.8, rows=9):
    """A roast corn cob along x, its cut ends pale; thin: how thick its right end is."""
    n, c, wide = max(3, round(length / (r * 0.64))), Clay(), lambda t: r * (1 - (1 - thin) * t)
    c.lathe([(0, 0), (wide(0) * 0.4, 0), (wide(0) * 0.8, 0), (wide(1) * 0.8, length), (wide(1) * 0.4, length), (0, length)], ["#fff0b8", "#ffdf74", "#e6a51c", "#ffdf74", "#fff0b8"], 12)
    for i in range(n):
        t = (i + 0.5) / n
        for k in range(rows):
            a = TAU * (k + 0.5 * (i % 2)) / rows
            c.ball((wide(t) * 0.8 * math.cos(a), t * length, wide(t) * 0.8 * math.sin(a)), (wide(t) * 0.29, length / n * 0.56, wide(t) * 0.29), ("#ffd23c", "#ffc62a", "#ffdc5a", "#f0a81c")[(i * 3 + k * 5) % 7 % 4], 1, box=0.75, gloss=0.6)
    return _lying(c, length, r)


def _onion(r=0.06, h=0.028):
    """A thick ring of a red onion."""
    return Clay().lathe([(r * 0.72, h * 0.55), (r * 0.75, 0), (r * 0.98, 0), (r * 1.03, h * 0.5), (r * 0.96, h), (r * 0.78, h), (r * 0.72, h * 0.55)], ["#f3e2f6", "#f3e2f6", "#b678c4", "#c78fd2", "#fdf6ff", "#f3e2f6"], 18, gloss=0.6)


def _light_broccoli(size=0.06, seed=0):
    """A small floret, coarser than broccoli()."""
    c, rnd = Clay().tube([(0, 0, 0), (0, size * 0.35, 0), (0, size * 0.75, 0)], [size * 0.24, size * 0.26, size * 0.42], ["#cfe39a", "#a9cf6e"], 6, 0.35), random.Random(seed)
    for i in range(7):
        a, q = i * TAU / 6, 0 if i == 6 else size * 0.44
        c.ball((q * math.cos(a), size * 0.72 + (size * 0.22 if i == 6 else rnd.uniform(-0.04, 0.05) * size), q * math.sin(a)), size * rnd.uniform(0.35, 0.42), ("#3f8f35", "#4ba03c", "#357e30")[i % 3], 1, 0.14, seed + i, gloss=0.15, spots=("#76bd52", 0.22))
    return c


# -- what makes an animal of it
_side_eye = lambda size=0.03: Clay().put(_eye(size), (0, -size, 0))  # its middle at 0


def _face(size=0.032, gap=0.076, *parts):
    """eyes() and more (as for lay()) on a plane that looks to -z: put() it with pitch=42 to look at the chef, and with a roll."""
    return lay(Clay().put(eyes(size, gap), (0, -size, 0), pitch=-33), *parts)


def _wing(*points, colour="#b8641f"):
    """A roast wing through points (x, y, z, how thick)."""
    a, b = np.array(points[-2][:3]), np.array(points[-1][:3])
    return _body([(*q[:3], q[3], q[3] * 0.85, q[3] * 0.85) for q in points] + [(*(b + (b - a) * 0.12), 0, 0, 0)], colour, 14, 10, 0.8)


def _flat(path, widths, colour, thick=0.28, up=0.0, n=0, gloss=0.6):
    """Something flat along path (points (x, z)), as paddle() but lighter: a fin or a flipper. widths: half of its width at each point."""
    y = up + max(widths) * thick
    return _body([(x, y, z, w, w * thick, w * thick) for (x, z), w in zip(path, widths)], colour, n or 3 * len(path), 8, gloss)


def _tail(size=0.1, colour="#7f97a8", notch=0.65):
    """A fish's tail standing in the x-y plane, its root at 0, its lobes to the right."""
    c = _flat([(0, 0), (size * 0.3, 0), (size * notch, 0)], [size * w for w in (0.14, 0.3, 0.05)], colour)
    for k in (-1, 1):
        c.put(_flat([(0, 0), (size * 0.4, k * size * 0.22), (size * 0.8, k * size * 0.55), (size * 1.05, k * size * 0.85)], [size * w for w in (0.12, 0.27, 0.24, 0.02)], colour, 0.24))
    return Clay().put(c, (0, 0, size * 0.07), pitch=-90)


# -- from the roasting tray
def _captains_cap():
    """White on top, a blue band with a gold badge, a dark visor to the chef. Paper: only on the plate."""
    if not food.DISHES:
        return Clay()
    c = Clay().lathe([(0.082, 0), (0.084, 0.034)], "#2f63b8", 24, gloss=0.4)
    c.lathe([(0.084, 0.034), (0.112, 0.052), (0.116, 0.066), (0.095, 0.08), (0.05, 0.086), (0, 0.087)], ["#dfe6ef", "#ffffff", "#ffffff", "#ffffff", "#ffffff"], 24, gloss=0.3)
    c.lathe([(0.0845, 0.004), (0.0865, 0.008), (0.0845, 0.012)], "#ffd24a", 24, gloss=0.8)
    a = np.linspace(-1.05, 1.05, 11)
    for s, colour in ((0.0, "#1d2c4c"), (-0.006, "#141e36")):
        c.grid([[(q * math.sin(b), 0.006 + s - 0.45 * (q - 0.08) * (1 if q > 0.09 else 0), -q * math.cos(b)) for q in (0.078, 0.08 + 0.045 * math.cos(b * 0.9) ** 0.6)] for b in a], colour, 0.9, normals=np.tile((0, 1.0 if s == 0 else -1.0, 0), (11, 2, 1)))
    gold, anchor = "#f5b52a", Clay()
    anchor.tube([(0, 0, -0.024), (0, 0, 0.018)], 0.0055, gold, 6, 0.9).tube([(-0.014, 0, 0.011), (0.014, 0, 0.011)], 0.0045, gold, 6, 0.9).tube([(0.0075 * math.cos(b), 0, 0.025 + 0.0075 * math.sin(b)) for b in np.linspace(0, TAU, 9)], 0.0035, gold, 5, 0.9, cap=False)
    anchor.tube([(0.024 * math.cos(b), 0, 0.002 + 0.024 * math.sin(b)) for b in np.linspace(math.pi * 1.05, math.pi * 1.95, 9)], [0.001] + [0.0055] * 7 + [0.001], gold, 6, 0.9)
    return c.put(anchor, (0, 0.089, -0.05), pitch=-9, scale=1.7)


def captains_chicken():
    """It sits on its tail, its legs to the chef, and salutes."""
    tone = _shades("#e9a24a", "#d27e2c", "#ad5c1f")
    c = _body([(0, 0.0, 0, 0.08, 0.08, 0.08), (0, 0.012, 0, 0.135, 0.125, 0.12), (0, 0.065, 0, 0.172, 0.165, 0.15), (0, 0.125, 0, 0.165, 0.155, 0.145), (0, 0.18, 0.005, 0.13, 0.118, 0.115),
               (0, 0.23, 0.012, 0.098, 0.09, 0.09), (0, 0.275, 0.018, 0.078, 0.07, 0.07), (0, 0.3, 0.02, 0.045, 0.04, 0.04), (0, 0.306, 0.02, 0, 0, 0)], lambda t, a: tone(t * 1.1), 20, 20, 0.8, lift=(0, 0, -1))
    leg = _drumstick(0.22, 0.062, "#c4702a")
    for s in (-1, 1):
        c.put(leg, (s * 0.15, 0.008, -0.11), yaw=90 - s * 52, roll=20)
    c.put(_wing((-0.12, 0.185, 0.0, 0.02), (-0.155, 0.185, -0.005, 0.038), (-0.215, 0.18, -0.02, 0.036), (-0.235, 0.2, -0.035, 0.03), (-0.19, 0.25, -0.05, 0.028), (-0.11, 0.285, -0.055, 0.016)))
    c.put(_wing((0.11, 0.18, 0.0, 0.02), (0.16, 0.165, -0.005, 0.04), (0.21, 0.12, -0.02, 0.036), (0.205, 0.075, -0.05, 0.032), (0.165, 0.06, -0.09, 0.02)))
    c.put(_captains_cap(), (0, 0.262, 0.028), pitch=16)
    c.put(eyes(0.036, 0.08), (0, 0.176, -0.085), pitch=6)
    c.put(_baby_carrot(0.1, 0.028, False), (0, 0.14, -0.14), yaw=90, roll=-4)
    c = Clay().put(c, (0, 0, 0.08))
    return _fit(lay(c, *[(_spud(0.058, i), x, z, 40 * i) for i, (x, z) in enumerate(((0, -0.165), (-0.135, -0.145), (0.135, -0.145)))],
                    *[(_baby_carrot(0.17, 0.034), x, z, yaw) for x, z, yaw in ((-0.068, -0.215, 98), (0.068, -0.215, 82), (-0.215, -0.185, 55), (0.215, -0.185, 125))]), high=0.355 if food.DISHES else 0.295)  # as large in the oven, where it has no cap


def pirate_chicken():
    """It lies on its back, a corn cob for its lost leg."""
    tone = _shades("#eba54c", "#d27e2c", "#b0601f")
    c = _body([(-0.262, 0.1, 0, 0, 0, 0), (-0.25, 0.1, 0, 0.05, 0.05, 0.05), (-0.21, 0.105, 0, 0.09, 0.085, 0.085), (-0.14, 0.11, 0, 0.108, 0.1, 0.1), (-0.06, 0.12, 0, 0.135, 0.12, 0.115), (0.03, 0.125, 0, 0.16, 0.135, 0.12), (0.1, 0.12, 0, 0.15, 0.12, 0.115),
               (0.155, 0.11, 0, 0.1, 0.08, 0.08), (0.18, 0.105, 0, 0, 0, 0)], lambda t, a: tone(0.75 - 0.5 * t), 22, 20, 0.8)
    c.put(_drumstick(0.23, 0.066, "#c06c25"), (0.17, 0.05, 0.1), yaw=-18, roll=12).put(_cob(0.23, 0.05, 0.75), (0.21, 0.066, -0.083), yaw=22, roll=14)
    for s in (-1, 1):
        c.put(_wing((-0.05, 0.12, s * 0.12, 0.02), (-0.03, 0.115, s * 0.15, 0.04), (0.02, 0.1, s * 0.17, 0.042), (0.075, 0.1, s * 0.155, 0.03), (0.1, 0.11, s * 0.13, 0.012)))
    # the bandana: half a tomato with its green star, knotted at the side
    red, seam = "#de3420", "#c4281a"
    c.put(_body([(-0.285, 0.105, 0, 0, 0, 0), (-0.275, 0.105, 0, 0.05, 0.05, 0.05), (-0.24, 0.108, 0, 0.092, 0.088, 0.09), (-0.195, 0.11, 0, 0.107, 0.102, 0.1), (-0.15, 0.11, 0, 0.114, 0.107, 0.1), (-0.145, 0.11, 0, 0.09, 0.09, 0.09)], red, 14, 20, 1.0))
    c.tube([(-0.15, 0.11 + 0.108 * math.sin(b), -0.114 * math.cos(b)) for b in np.linspace(-0.6, math.pi + 0.6, 17)], 0.012, seam, 7, 0.9)
    for k in range(5):
        c.leaf((-0.262, 0.172, 0), 0.062, 0.03, "#4aa83a", yaw=72 * k, pitch=5, roll=38, curl=0.05, n=3)
    for yaw, w in ((-70, 0.05), (-32, 0.042)):
        c.put(_body([(0, 0, 0, 0.012, 0.01, 0.01), (0.04, 0.006, 0, w * 0.5, 0.008, 0.008), (0.1, 0, 0, w * 0.55, 0.006, 0.006), (0.115, -0.004, 0, 0, 0, 0)], red, 8, 8, 0.9), (-0.14, 0.13, 0.115), yaw=yaw, roll=10)
    c.ball((-0.145, 0.135, 0.118), 0.024, seam, 2, gloss=0.9)
    c = Clay().put(c, yaw=58)
    patch = Clay().ball((0, 0, 0), (0.047, 0.05, 0.022), "#24222c", 2, gloss=0.6).tube([(-0.085, 0.074, 0.05), (-0.035, 0.034, 0.0), (0.035, -0.02, 0.0), (0.075, -0.06, 0.04)], 0.007, "#24222c", 6)
    beak = _body([(0, 0, 0.02, 0.042, 0.024, 0.024), (0, 0, -0.02, 0.032, 0.022, 0.022), (0, -0.006, -0.055, 0.014, 0.011, 0.011), (0, -0.009, -0.066, 0, 0, 0)], "#ffc04a", 8, 10, 0.7)
    c.put(_face(0.037, 0.09, (patch, 0.045, -0.052, 0, 0), (beak, 0.004, -0.062, 0, -0.056)), (-0.085, 0.215, 0.045), pitch=42, roll=30)
    return _fit(lay(c, (_whole_tomato(0.052, 0.1), -0.2, -0.13), (_whole_tomato(0.046, 0.3), -0.12, -0.2), (_whole_tomato(0.05, 0.5), 0.21, 0.13)))


def _sea(r=0.326):
    """The sea: blue paper with a wavy edge and little crests. Only on the plate."""
    if not food.DISHES:
        return Clay()
    c = Clay().lathe([(r * 0.97, 0.001), (r, 0.005), (r * 0.92, 0.007), (0, 0.007)], ["#2f8fd0", "#6cc3ee", "#3fa3dc"], 80, gloss=0.6, wobble=lambda a, q, y: (q * (1 + 0.035 * math.cos(10 * a) * (q > r * 0.9)), y))
    for i in range(7):
        a = 0.3 + i * TAU / 7
        c.tube([((r * 0.87 + 0.007 * math.sin(math.pi * k)) * math.cos(a + 0.2 * (k - 0.5)), 0.009, (r * 0.87 + 0.007 * math.sin(math.pi * k)) * math.sin(a + 0.2 * (k - 0.5))) for k in np.linspace(0, 1, 5)], [0.001, 0.005, 0.006, 0.005, 0.001], "#dff4fd", 5, 0.5)
    return c


def _broccoli_palm(height=0.24, bend=0.07, seed=0):
    """Broccoli grown as a palm tree: a long bent stalk along x, its florets hang all round."""
    t = np.linspace(0, 1, 9)
    c = Clay().tube(np.stack([bend * t ** 1.6, height * 0.86 * t, 0 * t], 1), 0.027 - 0.012 * t, ["#c3dd8a", "#a3c765"] * 5, 9, 0.4)
    for i in range(7):
        a = i * TAU / 7 + 0.35
        for q, y, size, hang in ((0.045, 0.004, (0.046, 0.028, 0.034), 14), (0.094, -0.022, (0.036, 0.021, 0.026), 42)):
            c.ball((bend + q * math.cos(a), height * 0.86 + y, q * math.sin(a)), size, ("#3f8f35", "#4ba03c", "#357e30")[(i + (q > 0.05)) % 3], 1 if q > 0.05 else 2, 0.13, seed + i, yaw=-math.degrees(a), roll=-hang, gloss=0.2, spots=("#76bd52", 0.22))
    return c.ball((bend, height * 0.86 + 0.022, 0), (0.042, 0.03, 0.042), "#4ba03c", 2, 0.14, seed, gloss=0.2, spots=("#76bd52", 0.22))


def treasure_island():
    """A hill of mashed potato in the sea, two crossed legs on the spot where the gold is."""
    shore = lambda a, q, y: (q * (1 + 0.06 * math.sin(3 * a + 1) + 0.035 * math.sin(5 * a)), y)
    c = _sea()
    if food.DISHES:
        c.lathe([(0.262, 0.007), (0.25, 0.012), (0.2, 0.012)], "#f4fbfe", 42, gloss=0.6, wobble=shore)
    c.lathe([(0.236, 0.0), (0.24, 0.014), (0.21, 0.034), (0.165, 0.072), (0.1, 0.1), (0, 0.108)], ["#e3a63e", "#f0c056", "#ffd873", "#ffe28c", "#ffe9a6"], 42, gloss=0.25, wobble=shore)
    heap = Clay().lathe([(0.09, 0), (0.06, 0.04), (0.025, 0.07), (0, 0.075)], "#f0a818", 14)
    for i, (x, _, z, yaw) in enumerate(scatter(42, 0.094, 3)):
        heap.ball((x, 0.012 + 0.068 * (1 - math.hypot(x, z) / 0.094), z), (0.0195, 0.015, 0.0165), ("#ffd23c", "#ffc62a", "#ffe066")[i % 3], 1, box=0.75, yaw=yaw, gloss=0.7)
    leg = _drumstick(0.3, 0.056, "#c4702a")
    return lay(c, (_broccoli_palm(0.27, -0.13, 1), -0.06, 0.1, 0, 0.07), (_broccoli_palm(0.22, 0.13, 5), 0.02, 0.13, 0, 0.06), (heap, 0.14, 0.0, 0, 0.045), (leg, -0.045, -0.1, 40, 0.06), (leg, -0.045, -0.1, 140, 0.095), (_spud(0.042, 1), 0.12, -0.14, 0, 0.035), (_spud(0.03, 3), 0.17, -0.1, 50, 0.035))


def _fish_head(skin, lift, line="#4a7490"):
    """Looks to the left, its nose lifted, seen from its side, its neck at 0."""
    pts = [(-0.186, -0.012, 0, 0, 0, 0), (-0.18, -0.012, 0, 0.024, 0.024, 0.028), (-0.15, -0.008, 0, 0.038, 0.042, 0.044), (-0.11, -0.002, 0, 0.05, 0.066, 0.06), (-0.06, 0, 0, 0.058, 0.084, 0.074), (-0.01, 0, 0, 0.058, 0.086, 0.076), (0.03, 0, 0, 0.05, 0.075, 0.07)]
    c = _body(pts, skin, 20, 16, 0.9)
    c.put(_string(pts, [(_share(pts, -0.012 - 0.024 * math.cos(math.radians(a))), a) for a in range(-65, 79, 13)], 0.0075, line))
    c.put(_string(pts, [(_share(pts, x), a) for x, a in ((-0.182, -5), (-0.16, -16), (-0.135, -16), (-0.115, -4))], 0.006, "#7a3a2c"))
    (x, y, z), k = _on(pts, _share(pts, -0.094), 38, 0.0), math.radians(-lift)
    return Clay().put(c, roll=-lift).put(_side_eye(0.04), (x * math.cos(k) - y * math.sin(k), x * math.sin(k) + y * math.cos(k), z))


def fish_boat():
    """A viking ship: a baked potato with a fish's head and tail, tomato slices as shields, a grilled fillet as the sail."""
    skin = lambda t, a: "#5f8aa6" if 42 < a < 142 else "#d3e0e5"
    hull = [(-0.225, 0.11, 0, 0, 0, 0), (-0.215, 0.109, 0, 0.04, 0.02, 0.03), (-0.17, 0.104, 0, 0.095, 0.045, 0.076), (-0.09, 0.098, 0, 0.13, 0.05, 0.094), (0, 0.095, 0, 0.138, 0.05, 0.095), (0.09, 0.098, 0, 0.13, 0.05, 0.094), (0.17, 0.104, 0, 0.095, 0.045, 0.076),
            (0.215, 0.109, 0, 0.04, 0.02, 0.03), (0.225, 0.11, 0, 0, 0, 0)]
    c = _body(hull, lambda t, a: "#e0a244" if 40 < a < 140 else "#b87830", 26, 20, 0.5).ball((0, 0.14, 0), (0.185, 0.02, 0.098), "#ffeaa6", 3, 0.03, 2, gloss=0.3)
    for t, a in ((0.3, -34), (0.42, -52), (0.52, -30), (0.63, -50), (0.72, -28)):  # the potato's eyes
        c.ball(_on(hull, t, a, -0.002), (0.011, 0.006, 0.006), "#8a5320", 1)
    c.put(_fish_head(skin, 52), (-0.178, 0.18, 0))
    c.put(_body([(0.14, 0.1, 0, 0.03, 0.03, 0.03), (0.19, 0.13, 0, 0.045, 0.05, 0.045), (0.23, 0.18, 0, 0.03, 0.036, 0.034), (0.25, 0.225, 0, 0.016, 0.022, 0.022)], skin, 12, 12, 0.9))
    c.put(_tail(0.12, "#5f8aa6"), (0.247, 0.21, 0), roll=66)
    for x in (-0.1, 0, 0.1):
        c.put(tomato(0.046, 0.016), (x, 0.122, -0.122 + 0.9 * x * x), pitch=-52, yaw=-x * 90)
    for i, x in enumerate((-0.052, 0.052)):  # the crew
        c.put(lay(_spud(0.042, i, "#eba943"), (eyes(0.0165, 0.036), 0, -0.026, 0, 0.038)), (x, 0.146, -0.055))
    u, v = np.linspace(-1, 1, 13), np.linspace(0, 1, 9)
    at = lambda x, y, off: (x * (0.15 - 0.03 * y), 0.03 + 0.22 * y, -0.05 * math.cos(1.35 * x) * math.sin(math.pi * (0.12 + 0.8 * y)) - off * math.cos(1.1 * x))
    tones = np.array([[rgb("#d9923a" if i in (2, 3, 8, 9) else "#fff4dc") for j in range(8)] for i in range(12)])
    sail = Clay().grid([[at(x, y, 0.02) for y in v] for x in u], tones, 0.4, normals=np.tile((0, 0.1, -0.995), (13, 9, 1))).grid([[at(x, y, 0.0) for y in v] for x in u], "#d9b27a", 0.2, normals=np.tile((0, 0, 1.0), (13, 9, 1)))
    rim = [at(x, 0, 0.01) for x in u] + [at(1, y, 0.01) for y in v[1:]] + [at(x, 1, 0.01) for x in u[::-1][1:]] + [at(-1, y, 0.01) for y in v[::-1][1:]]
    sail.tube(rim, 0.013, "#e3a550", 6, 0.4, cap=False).tube([(0, -0.02, 0.0), (0, 0.265, 0.0)], [0.009, 0.009], "#a8743a", 8, 0.4).ball((0, 0.27, 0), 0.015, "#ffd24a", 1, gloss=0.8)
    return _fit(c.put(sail, (0.015, 0.145, 0.02), pitch=36))


def reef_fish():
    """Lying on its side: x along it, its back away from the chef. Its scales are slices of carrot, laid like tiles."""
    silver, back = "#c9dbe3", "#5f93ae"
    body = [(-0.3, 0.05, 0.0, 0, 0, 0), (-0.29, 0.05, 0.0, 0.035, 0.03, 0.03), (-0.245, 0.05, 0.003, 0.085, 0.055, 0.045), (-0.165, 0.05, 0.006, 0.135, 0.078, 0.05), (-0.06, 0.05, 0.004, 0.155, 0.088, 0.05), (0.05, 0.05, 0.0, 0.132, 0.076, 0.05), (0.13, 0.05, 0.0, 0.085, 0.052, 0.042),
            (0.185, 0.05, 0, 0.045, 0.034, 0.03), (0.215, 0.05, 0, 0.034, 0.026, 0.025)]
    gill = _share(body, -0.12)
    c = _body(body, lambda t, a: "#d9782a" if t > gill else back if a > 125 else silver, 26, 18, 0.9)
    c.put(_tail(0.135, back), (0.2, 0.05, 0), pitch=90)
    c.put(_flat([(-0.13, 0.12), (-0.05, 0.19), (0.05, 0.19), (0.13, 0.1)], [0.03, 0.055, 0.045, 0.01], back, up=0.035)).put(_flat([(-0.05, -0.12), (0.02, -0.19), (0.09, -0.19)], [0.04, 0.04, 0.01], back, up=0.035))
    line, half = [q[0] for q in body], [(q[3], q[4]) for q in body]
    for i in range(6):
        x = 0.165 - 0.05 * i
        w, up = (float(np.interp(x, line, [h[k] for h in half])) for k in (0, 1))
        for k in range(-3, 4):
            z = (k + 0.5 * (i % 2)) * 0.056
            if abs(z) < w * 0.96:
                y = math.sqrt(1 - (z / w) ** 2)
                c.put(_carrot_coin(0.042, 0.014, 10), (x, 0.05 + up * y - 0.002, z), pitch=math.degrees(math.atan2(z / w ** 2, y / up)), roll=15)
    c.put(_string(body, [(_share(body, -0.125 - 0.02 * math.sin(math.radians(a))), a) for a in range(12, 169, 12)], 0.009, back))
    c.put(_string(body, [(_share(body, x), a) for x, a in ((-0.293, 60), (-0.27, 45), (-0.245, 42), (-0.22, 49))], 0.0065, "#7a3a2c", off=0.001))
    c.put(_side_eye(0.043), _on(body, _share(body, -0.212), 104, 0.0))
    return _fit(lay(c, (broccoli(0.115, 0), -0.17, 0.19), (_light_broccoli(0.085, 1), -0.075, 0.23), (_light_broccoli(0.08, 2), 0.2, 0.15), (_light_broccoli(0.1, 3), 0.11, -0.185), (_light_broccoli(0.07, 4), 0.2, -0.15), (_light_broccoli(0.065, 5), -0.21, -0.16)))


def swordfish_bake():
    """Jumps out of the vegetables: on its side, a bit raised, its back to the upper right."""
    back, side, belly = "#3a6d9c", "#5c90ba", "#e9f1f4"
    pts = [(-0.135, 0.135, 0.115, 0.014, 0.012, 0.012), (-0.112, 0.135, 0.109, 0.042, 0.034, 0.034), (-0.062, 0.135, 0.09, 0.07, 0.054, 0.048), (0.0, 0.132, 0.05, 0.088, 0.066, 0.052), (0.072, 0.125, -0.01, 0.084, 0.063, 0.05), (0.132, 0.112, -0.08, 0.06, 0.048, 0.04), (0.17, 0.095, -0.145, 0.036, 0.032, 0.03), (0.188, 0.082, -0.19, 0.024, 0.022, 0.02)]
    c = _body(pts, lambda t, a: belly if a < 66 or a > 300 else side if a < 105 else back, 24, 20, 0.9)
    c.put(_body([(-0.31, 0.15, 0.19, 0, 0, 0), (-0.29, 0.148, 0.182, 0.009, 0.009, 0.009), (-0.21, 0.14, 0.15, 0.018, 0.016, 0.016), (-0.115, 0.135, 0.108, 0.031, 0.028, 0.028)], "#8db4cf", 10, 10, 0.9))
    c.put(_tail(0.13, back, 0.5), (0.184, 0.085, -0.18), pitch=90, yaw=62)
    c.put(Clay().put(fin(0.17, back), yaw=180), (0.035, 0.14, 0.09), pitch=80, yaw=38)
    c.put(_flat([(0, 0), (0.01, -0.05), (0.045, -0.1)], [0.022, 0.026, 0.003], back, 0.3), (-0.035, 0.165, 0.02))
    c.put(_string(pts, [(0.31 - 0.02 * math.sin(math.radians(a)), a) for a in range(20, 151, 13)], 0.006, back))
    c.put(_string(pts, [(0.05 + 0.075 * k, 30 - 12 * k + 5 * k * k) for k in np.linspace(0, 3, 9)], 0.006, "#7a3a2c", off=0.001))
    c.put(_side_eye(0.036), _on(pts, 0.2, 88, 0.0))
    return _fit(lay(c, (_cob(0.15, 0.05, 1), -0.19, -0.08, 28), (_cob(0.14, 0.05, 1), 0.03, -0.185, -18), (_spud(0.056, 2), -0.085, -0.145), (_spud(0.052, 4), -0.09, -0.245), (_spud(0.052, 5), 0.135, -0.255),
                    (_onion(0.062), -0.175, -0.185, 0, 0.0), (_onion(0.066), -0.1, -0.03, 0, 0.03), (_onion(0.056), 0.02, -0.09, 0, 0.05)))


def _jet(reach=0.09, high=0.1, thick=0.016):
    """Half an onion ring as a jet of water: up from 0 and over to the right."""
    k = np.linspace(0, 1, 11)
    return Clay().tube(np.stack([reach * k ** 1.3, high * np.sin(np.pi * 0.86 * k ** 0.8), 0 * k], 1), thick * (0.75 + 0.6 * k * (1.4 - k)), ["#fdf6ff"] * 6 + ["#e9d3ee", "#d3a8dc", "#c78fd2", "#b678c4", "#b678c4"], 7, 0.6)


def whale_roast():
    """Seen from its side: a roast tied with string, its throat ridges of mashed potato, onion as its fountain."""
    pts = [(-0.29, 0.12, 0, 0, 0, 0), (-0.28, 0.12, 0, 0.055, 0.05, 0.05), (-0.24, 0.123, 0, 0.115, 0.1, 0.095), (-0.165, 0.125, 0, 0.155, 0.13, 0.118), (-0.07, 0.123, 0, 0.158, 0.13, 0.118), (0.02, 0.118, 0.005, 0.135, 0.11, 0.105), (0.1, 0.118, 0.015, 0.095, 0.08, 0.08), (0.155, 0.145, 0.03, 0.06, 0.054, 0.054),
           (0.19, 0.19, 0.045, 0.038, 0.036, 0.036), (0.205, 0.235, 0.055, 0.028, 0.028, 0.028)]
    c = _body(pts, lambda t, a: "#efc066" if a < 24 or a > 260 else "#833c1a" if 62 < a < 118 else "#a4502a", 28, 24, 0.8)
    for k in range(6):
        a = 18 - 16 * k
        c.put(_string(pts, [(t, a + 6 * math.sin(math.pi * t)) for t in np.linspace(0.07, 0.7 - 0.03 * k, 13)], 0.015 * np.array([0.5, 0.85] + [1] * 8 + [0.85, 0.55, 0.15]), "#ffeaa8", 0.3, -0.002))
    for x in (0.0, 0.06, 0.115):
        c.put(_string(pts, [(_share(pts, x), a) for a in range(28, 200, 14)], 0.0075, "#f7e6c0", 0.2))
    c.put(_side_eye(0.038), _on(pts, _share(pts, -0.17), 44, 0.0))
    c.put(fluke(0.15, "#a4502a"), (0.203, 0.215, 0.05), pitch=-58, roll=-8)
    for yaw in (8, 172, -48, -92, 228):
        c.put(_jet(), (-0.1, 0.245, 0.01), yaw=yaw)
    return _fit(lay(c, (_spud(0.06, 1), 0.045, -0.165), (_spud(0.054, 2), 0.15, -0.12), (_spud(0.05, 3), 0.235, -0.055), (_onion(0.058), 0.155, -0.215), (_onion(0.054), -0.075, -0.215), (_onion(0.05), 0.255, -0.14)))


def kraken_roast():
    """Its head is one big ball of minced meat, its arms are carrots."""
    c = Clay()
    for a, ln, side in ((118, 0.29, -1), (158, 0.27, -1), (202, 0.27, 1), (242, 0.29, 1), (282, 0.29, 1), (322, 0.25, 1), (38, 0.25, -1), (78, 0.29, -1)):
        c.put(tentacle(ln, 0.038, "#ff8a24", 1.15, side, "#ffd08a" if 100 < a < 290 or a == 78 else None, 0.07), (0.07 * math.sin(math.radians(a)), 0.012, 0.07 * math.cos(math.radians(a))), yaw=a)
    head = [(0, 0.02, 0, 0.1, 0.1, 0.1), (0, 0.07, 0, 0.118, 0.118, 0.11), (0, 0.13, 0.005, 0.13, 0.125, 0.12), (0, 0.19, 0.015, 0.14, 0.13, 0.13), (0, 0.25, 0.028, 0.122, 0.112, 0.112), (0, 0.295, 0.038, 0.072, 0.066, 0.066), (0, 0.31, 0.041, 0, 0, 0)]
    c.put(_body(head, "#a4502c", 20, 20, 0.7, (0, 0, -1), 0.012)).put(_mince_bumps(head, 70, 0.0145, ("#c26c3e", "#82391d", "#b25c33"), 3, (0, 0, -1), (0.2, 0.97)))
    c.put(eyes(0.042, 0.1), (0, 0.125, -0.115), pitch=4)
    for s in (-1, 1):  # the brows
        c.put(_body([(-0.05, 0, 0, 0, 0, 0), (-0.045, 0.0, 0, 0.012, 0.01, 0.01), (0, 0.007, -0.004, 0.017, 0.013, 0.013), (0.045, 0, 0, 0.012, 0.01, 0.01), (0.05, 0, 0, 0, 0, 0)], "#6b2f17", 9, 8, 0.7), (s * 0.052, 0.212, -0.118), roll=s * 20, pitch=20)
    ring = lambda a, r=0.21: (r * math.sin(math.radians(a)), r * math.cos(math.radians(a)))
    return _fit(lay(c, *[(_whole_tomato(0.05, i * 0.3), *ring(a)) for i, a in enumerate((180, 96, 264))], *[(_onion(0.055), *ring(a, 0.215)) for a in (138, 222)]))


def submarine_meatloaf():
    """Its nose to the left and away, its propeller to the right."""
    meat, bits = "#a4502c", ("#c26c3e", "#82391d", "#b25c33")
    pts = [(-0.3, 0.1, 0, 0, 0, 0), (-0.29, 0.1, 0, 0.05, 0.044, 0.044), (-0.255, 0.1, 0, 0.09, 0.08, 0.078), (-0.18, 0.1, 0, 0.118, 0.102, 0.1), (-0.05, 0.1, 0, 0.121, 0.105, 0.1), (0.08, 0.1, 0, 0.118, 0.102, 0.1), (0.17, 0.1, 0, 0.088, 0.078, 0.078), (0.24, 0.1, 0, 0.046, 0.044, 0.044), (0.262, 0.1, 0, 0.032, 0.032, 0.032)]
    c = _body(pts, meat, 24, 20, 0.6, rough=0.012).put(_mince_bumps(pts, 110, 0.0125, bits, 5))
    grain = lambda i: Clay().ball((0, 0, 0), 0.0165, ("#ffd23c", "#ffc62a")[i % 2], 1, box=0.8, gloss=0.8)
    for x in (-0.235, 0.15):
        for i, a in enumerate(range(-40, 200, 24)):
            c.put(grain(i), _on(pts, _share(pts, x), a, 0.002))
    for i, x in enumerate(np.linspace(-0.2, 0.115, 9)):
        c.put(grain(i), _on(pts, _share(pts, x), 58, 0.002))
    for x in (-0.15, -0.035, 0.08):
        c.put(_carrot_coin(0.048, 0.02, 14), _on(pts, _share(pts, x), 14, -0.004), pitch=-76)
    c.put(_body([(0, 0.15, 0, 0.08, 0.056, 0.056), (0, 0.21, 0, 0.076, 0.053, 0.053), (0, 0.262, 0, 0.07, 0.05, 0.05), (0, 0.277, 0, 0.05, 0.036, 0.036), (0, 0.279, 0, 0, 0, 0)], meat, 12, 16, 0.6, (0, 0, -1), 0.012), (-0.03, 0, 0))
    for i, b in enumerate(np.linspace(0, TAU, 12, endpoint=False)):
        c.put(grain(i), (-0.03 + 0.074 * math.cos(b), 0.25, 0.053 * math.sin(b)))
    c.tube([(-0.02, 0.262, 0), (-0.02, 0.3, 0), (-0.034, 0.317, -0.008), (-0.08, 0.317, -0.03)], [0.018, 0.018, 0.02, 0.028], "#ff8a24", 9, 0.6).put(_side_eye(0.03), (-0.086, 0.318, -0.037))
    blade = Clay().put(paddle([(0, 0), (0.05, 0.012), (0.1, 0.0)], [0.014, 0.036, 0.01], "#ff8a24", 0.3), pitch=30)
    for k in range(4):
        c.put(blade, (0.275, 0.1, 0), roll=90 * k + 45, yaw=90)
    return _fit(Clay().put(c.ball((0.28, 0.1, 0), 0.026, "#ffd23c", 2, gloss=0.8), yaw=26))


def _tube_coral(r=0.026, h=0.12, colour="#ff8a24"):
    """A piece of carrot hollowed out, standing."""
    return Clay().lathe([(r * 0.8, 0), (r * 0.9, h * 0.5), (r * 1.08, h * 0.95), (r * 1.0, h), (r * 0.72, h), (r * 0.6, h * 0.88), (0, h * 0.86)], [mix(colour, "#c4500a", 0.3), colour, "#ffb45a", "#ffc87a", "#e06d10", "#b84a08"], 10, gloss=0.6)


def coral_vegetables():
    branches = coral(0.27, "#ff8226", 17, 3, 0.14)
    branches.c = [np.where(k[:, 2:] > 0.35, rgb("#ffcf52"), k) for k in branches.c]  # golden tips: pale ones look like fingers
    c = lay(Clay(), (branches, -0.015, 0.03), (broccoli(0.15, 1), 0.16, 0.12), (_light_broccoli(0.12, 2), -0.17, -0.07))
    for x, z, h, r in ((-0.15, 0.12, 0.21, 0.056), (-0.235, 0.06, 0.14, 0.05)):
        c.put(Clay().put(_cob(h, r, 0.95, 8), (h / 2, -r, 0)), (x, 0, z), roll=90)
    for x, z, h in ((0.11, -0.01, 0.13), (0.17, -0.01, 0.17), (0.232, 0.0, 0.13), (0.14, -0.07, 0.09), (0.205, -0.07, 0.075)):
        c.put(_tube_coral(0.035, h), (x, 0, z), roll=-60 * (x - 0.17), pitch=6)
    return _fit(lay(c, (lay(star(0.12, "#ff8a24", "#ffd08a", 0.05), (eyes(0.029, 0.062), 0, 0.0, 0, 0.046)), -0.005, -0.12, 10), (_light_broccoli(0.075, 3), 0.12, -0.15)))


def _anemone(r=0.09, seed=0):
    """A stuffed tomato, onion strips growing out of it."""
    c = Clay().lathe([(0, 0), (r * 0.6, 0.0), (r * 0.94, r * 0.32), (r * 1.02, r * 0.68), (r * 0.94, r * 1.05), (r * 0.72, r * 1.24), (r * 0.6, r * 1.2), (0, r * 1.05)], ["#b8261a", "#d8301f", "#e23a24", "#e23a24", "#ee4a30", "#ff8a66", "#c83020"], 20, gloss=1.0)
    for n, q, far, up in ((10, 0.5, 1.28, 0.72), (6, 0.22, 0.6, 1.12)):
        for i in range(n):
            a = TAU * (i + 0.5 * (n == 6)) / n + seed
            d = np.array([math.cos(a), 0, math.sin(a)])
            c.tube([d * r * (q + (far - q) * t) + (0, r * (1.1 + up * math.sin(math.pi * 0.66 * t ** 0.8)), 0) for t in np.linspace(0, 1, 6)], r * np.array([0.13, 0.15, 0.15, 0.14, 0.13, 0.06]), ["#fdeaff", "#fdeaff", "#f3cdfa", "#cf8fdd", "#b064c8"], 5, 0.6)
    return c.put(eyes(r * 0.28, r * 0.64), (0, r * 0.64, -r * 0.88), pitch=4)


def anemone_tomatoes():
    return _fit(lay(Clay(), (_anemone(0.108, 0.2), 0, 0.12), (_anemone(0.1, 0.5), -0.155, -0.06), (_anemone(0.1, 0.9), 0.155, -0.06), (_light_broccoli(0.09, 1), 0.0, -0.1), (_light_broccoli(0.09, 2), -0.2, 0.12), (_light_broccoli(0.09, 3), 0.2, 0.12), (_light_broccoli(0.065, 4), -0.07, -0.19), (_light_broccoli(0.06, 5), 0.075, -0.19)))


def _plate(points, t0, t1, a0, a1, up, colour, gloss=0.9, n=6):
    """A raised piece of a _body()'s skin between two shares of its length and two angles, its corners round."""
    k = np.linspace(-1, 1, n)
    soft = lambda x, y: x * math.sqrt(1 - 0.32 * y * y)
    at = lambda x, y: _on(points, (t0 + t1) / 2 + soft(x, y) * (t1 - t0) / 2, (a0 + a1) / 2 + soft(y, x) * (a1 - a0) / 2, up * min(1, 3.2 * (1 - max(abs(x), abs(y)))) ** 0.5 - 0.002)
    pts = np.array([[at(x, y) for y in k] for x in k])
    nor = np.cross(np.gradient(pts, axis=1), np.gradient(pts, axis=0))
    nor /= np.linalg.norm(nor, axis=2, keepdims=True)
    out = pts - np.array([points[len(points) // 2][:3]])
    return Clay().grid(pts, colour, gloss, normals=np.where((nor * out).sum(2, keepdims=True) < 0, -nor, nor))


def _potato_flipper(path, widths, up=0.0):
    """A flipper cut from a potato, its skin round the edge. path: points (x, z)."""
    return _flat(path, [w * 1.1 for w in widths], "#c07d33", 0.3, up).put(_flat(path, [w * 0.88 for w in widths], "#fbd271", 0.42, up))


def sea_turtle_roast():
    """The roast is scored like the shell of a turtle that swims to the chef; the rest of it is potato."""
    r, c = 0.165, Clay()
    for k in (-1, 1):
        c.put(_potato_flipper([(k * r * x, r * z) for x, z in ((0.55, 0.5), (0.95, 0.74), (1.35, 0.72), (1.7, 0.42), (1.8, 0.3))], [r * w for w in (0.24, 0.32, 0.34, 0.24, 0.1)]))
        c.put(_potato_flipper([(k * r * x, r * z) for x, z in ((0.5, -0.6), (0.85, -0.86), (1.1, -1.1))], [r * w for w in (0.2, 0.26, 0.12)]))
    shell = [(0, 0.05, -0.2, 0, 0, 0), (0, 0.05, -0.192, 0.05, 0.03, 0.03), (0, 0.05, -0.15, 0.115, 0.075, 0.04), (0, 0.05, -0.06, 0.16, 0.118, 0.045), (0, 0.05, 0.05, 0.165, 0.12, 0.045), (0, 0.05, 0.13, 0.125, 0.085, 0.04), (0, 0.05, 0.175, 0.06, 0.035, 0.03), (0, 0.05, 0.183, 0, 0, 0)]
    c.put(_body(shell, "#dc935e", 22, 22, 0.6))
    for t0, t1 in ((0.16, 0.34), (0.37, 0.53), (0.56, 0.71), (0.74, 0.88)):
        for a0, a1 in ((66, 114), (24, 60), (120, 156), (-6, 18), (162, 186)):
            c.put(_plate(shell, t0, t1, a0, a1, 0.014, "#8a4022"))
    c = Clay().put(c, (0.03, 0, 0.03), yaw=206)
    head = _body([(0.03, 0.06, 0.06, 0.045, 0.045, 0.04), (0, 0.08, 0.0, 0.06, 0.06, 0.05), (-0.03, 0.09, -0.06, 0.066, 0.062, 0.052), (-0.045, 0.088, -0.1, 0.045, 0.04, 0.036), (-0.052, 0.086, -0.115, 0, 0, 0)], "#ffcf66", 14, 14, 0.5)
    c.put(head, (-0.075, 0, -0.16)).put(eyes(0.033, 0.078), (-0.1, 0.106, -0.225), yaw=22).put(smile(0.05, thick=0.005), (-0.118, 0.092, -0.268), pitch=-50, yaw=22)
    return _fit(lay(c, (broccoli(0.11, 1), 0.2, 0.17), (_light_broccoli(0.095, 2), -0.2, 0.15)))


# ---- 8 from the steamer
# -- smooth bodies
_unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
_ease = lambda k: (1 - np.cos(np.linspace(0, math.pi, k + 1))) / 2  # 0 to 1, denser at both ends


def _form(*keys, up=(0, 1, 0)):
    """The skin of a smooth body through rings (x, y, z, half its width, half its height), round at its ends: at(t, a, off) is the point t (0 to 1) along it, off above the skin,
    a round it: 0 where `up` looks, pi / 2 on the right hand of who walks along it (to the chef if it runs to the right)."""
    q = curve(keys, 12 * len(keys))
    cap = lambda e, d: [[*(e[:3] + d * e[3:].mean() * math.sin(b)), *(e[3:] * math.cos(b))] for b in np.linspace(0, math.pi / 2, 7)[1:]]
    q = np.concatenate([cap(q[0], _unit(q[0, :3] - q[1, :3]))[::-1], q, cap(q[-1], _unit(q[-1, :3] - q[-2, :3]))])
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q[:, :3], axis=0), axis=1))])
    d = _unit(np.gradient(q[:, :3], axis=0))
    h = _unit(np.asarray(up, float) - d * (d @ np.asarray(up, float))[:, None])
    rows = np.concatenate([q, np.cross(h, d), h], 1).T

    def at(t, a, off=0.0):
        t, a = np.broadcast_arrays(t, a)
        m = np.stack([np.interp(t * s[-1], s, row) for row in rows], -1)
        return m[..., :3] + m[..., 5:8] * ((m[..., 3] + off) * np.sin(a))[..., None] + m[..., 8:] * ((m[..., 4] + off) * np.cos(a))[..., None]
    return at


def _normal(at, t, a):
    t = np.clip(t, 0.005, 0.995)
    n = np.cross(at(t + 0.004, a) - at(t - 0.004, a), at(t, a + 0.03) - at(t, a - 0.03))
    return _unit(n * np.sign((n * (at(t, a, 1.0) - at(t, a))).sum(-1, keepdims=True)))


def _skin(at, colour, t=None, a=(0, TAU), n=16, off=0.0, gloss=0.45):
    """What at(t, a, off) describes, or a patch of it, as a surface. colour: one, or colour(t, a)."""
    t, a = _ease(fewer(20)) if t is None else np.asarray(t, float), np.linspace(*a, fewer(n) + 1)
    (x, y), mid = np.meshgrid(t, a), lambda v: (v[1:] + v[:-1]) / 2
    return Clay().grid(at(x, y, off), [[rgb(colour(i, j)) for i in mid(t)] for j in mid(a)] if callable(colour) else colour, gloss, normals=_normal(at, x, y))


def _stick(c, thing, at, t, a, spin=0, off=0.0, scale=1.0):
    """Put a thing on a skin: its upper side looks away from it, its far side along the body, turned by spin degrees."""
    n, b = _normal(at, t, a), math.radians(spin)
    d = _unit(at(min(1.0, t + 0.01), a) - at(max(0.0, t - 0.01), a))
    d = _unit(d - n * (d @ n))
    z = d * math.cos(b) + np.cross(n, d) * math.sin(b)
    m, (p, q, col, gloss) = np.stack([np.cross(n, z), n, z]), thing.arrays()
    c.p.append(p * scale @ m + at(t, a, off)); c.n.append(q @ m); c.c.append(col); c.g.append(gloss)
    return c


def _line(at, ways, r, colour, off=0.0, gloss=0.5):
    """A thin string on a skin, through the spots (t, a)."""
    q = curve(ways, fewer(4 * len(ways)))
    return Clay().tube(at(q[:, 0], q[:, 1], off), r, colour, fewer(6), gloss)


def _grin(c, centre, r, wide=0.55, low=-0.25, thick=0.006, colour="#5a2418", yaw=0.0):
    """A smile on a round face (r: number or 3) that looks to the chef, or `yaw` radians to the right of it."""
    b = np.linspace(-1, 1, fewer(11))
    d = _unit(np.stack([np.sin(b * wide + yaw), low - 0.3 * wide * (1 - b * b), -np.cos(b * wide + yaw)], 1))
    return c.tube(np.asarray(centre, float) + d * r, thick * (1.1 - 0.5 * b ** 4), colour, 6, 0.5)


def _blade(base, along, side, colour, rib=None, thick=0.16, gloss=0.45, blunt=0.8):
    """A fin, a flipper or a leaf: from base along `along` (its length), `side` wide to each side, like a flat cushion. rib: the colour of every other strip along it."""
    base, along, side = (np.asarray(v, float) for v in (base, along, side))
    u, v = np.linspace(0, 1, fewer(8) + 1), np.array((-1, -0.33, 0.33, 1) if clay.LOD else (-1, -0.6, -0.2, 0.2, 0.6, 1))
    half = np.maximum(np.sin(math.pi * u ** blunt), 0) ** 0.7
    up, c = _unit(np.cross(along, side)) * np.linalg.norm(side) * thick, Clay()
    for s in (1, -1):
        pts = base + along * u[:, None, None] + side * (half[:, None] * v)[..., None] + s * up * (half[:, None] * (1 - v * v))[..., None]
        nor = np.cross(np.gradient(pts, axis=0), np.gradient(pts, axis=1))
        nor = _unit(nor * np.sign(nor @ (s * up))[..., None] + 1e-9 * s * up)
        c.grid(pts, [[rgb(rib if rib and j % 2 else colour) for j in range(len(v) - 1)] for _ in u[1:]], gloss, normals=nor)
    return c


def _frond(keys, wide, colour="#2c7a40", vein="#7fc45a", side=(1, 0, 0), waves=3.2, turn=0.0):
    """A ribbon of seaweed along the keys (x, y, z), `side` wide, wavy at its edges."""
    t, u = np.linspace(0, 1, fewer(16) + 1), np.array((-1, -0.55, -0.13, 0.13, 0.55, 1))
    p = curve(keys, len(t))
    d = _unit(np.gradient(p, axis=0))
    s = _unit(np.asarray(side, float) - d * (d @ np.asarray(side, float))[:, None])
    half = (wide / 2 * np.minimum(1, 0.35 + 2.2 * t) * (1 - t ** 5) ** 0.6)[:, None, None]
    pts = p[:, None] + half * (s[:, None] * u[:, None] + np.cross(d, s)[:, None] * (0.42 * u * u * np.sin(waves * TAU * t[:, None] + turn + 0.9 * np.sign(u)))[..., None])
    nor = _unit(np.cross(np.gradient(pts, axis=0), np.gradient(pts, axis=1)) + 1e-9)
    col = [[rgb(q) for q in (mix(colour, "#0f3a22", 0.25), colour, vein, colour, mix(colour, "#0f3a22", 0.25))]] * (len(t) - 1)
    return Clay().grid(pts, col, 0.6, normals=nor).grid(pts, col, 0.6, normals=-nor)


# -- food from the steamer
def _rice_coat(shape, n=300, seed=0, gap=0.0165, size=(0.0195, 0.0092, 0.0105), low=-0.3, colours=("#ffffff", "#fdf8ea", "#f6eedb")):
    """Grain beside grain of steamed rice on any shape. low: how far down a grain may look."""
    p, rnd, on, c = shape.arrays()[0], random.Random(seed), np.zeros((0, 3)), Clay()
    face = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    area = np.linalg.norm(face, axis=1)
    share = np.cumsum(area * (face[:, 1] >= low * area))
    for _ in range(n * 8):
        i, (u, v) = np.searchsorted(share, rnd.random() * share[-1]), sorted((rnd.random(), rnd.random()))
        q = p[i, 0] * u + p[i, 1] * (v - u) + p[i, 2] * (1 - v)
        if len(on) < n and (len(on) == 0 or ((on - q) ** 2).sum(1).min() > gap ** 2):
            on, up = np.concatenate([on, [q]]), face[i] / area[i]
            d = _unit(np.cross(up, [rnd.gauss(0, 1) for _ in range(3)]))
            e = np.cross(up, d)
            rim, out = [q + d * size[0], q + e * size[1], q - d * size[0], q - e * size[1]], [d + up, e + up, up - d, up - e]
            c.add([(q + up * size[2], rim[k], rim[k - 1]) for k in range(4)], [(up, _unit(out[k]), _unit(out[k - 1])) for k in range(4)], colours[len(on) % len(colours)], 0.3)
    return c


_UNDER = "#f0e8d4"  # between the grains


def _rice_body(at, n=300, seed=0, **kw):
    c = _skin(at, _UNDER, gloss=0.1)
    return c.put(_rice_coat(c, n, seed, **kw))


_PRAWN, _PALE, _TAIL = "#f4682f", "#ffdcc2", "#e53b1c"


def _prawn(*keys, rings=7, fan=0.055, up=(0, 1, 0), wide=0.42, colour=_PRAWN, pale=_PALE, n=12):
    """A boiled prawn without its head along the keys (x, y, z, half its width, half its height), thick end first: rings that lap over each other, a red fan at the end."""
    body, fat, step = _form(*keys, up=up), max(k[3] for k in keys), 2 if clay.LOD else 3
    at = lambda t, a, off=0.0: body(t, a, off + 0.10 * fat * (1 - (t * rings) % 1.0))
    c = _skin(at, lambda t, a: pale if int(t * rings) % 2 else colour, np.linspace(0, 1, step * rings + 1), n=n, gloss=0.55)
    mid = lambda t: (body(t, 0.0) + body(t, math.pi)) / 2
    d, w = _unit(mid(0.99) - mid(0.92)), _unit(body(0.93, math.pi / 2) - body(0.93, -math.pi / 2))
    for k in (-1, 0, 1) if fan else ():
        b = 0.62 * k
        c.put(_blade(mid(0.985) - d * fan * 0.15, (d * math.cos(b) + w * math.sin(b)) * fan * (1.1 if k else 1.2), (w * math.cos(b) - d * math.sin(b)) * fan * wide, _TAIL, "#ff7a50"))
    return c


def _scales(at, spots, size, colours):
    """Fish scales on a skin at the spots (row, t, a), over each other like roof tiles, their round ends to the tail; each row in its colour."""
    c, b = Clay(), np.linspace(-1.9, 1.9, 8)
    for i, t, a in spots:
        long, wide = np.linalg.norm(at(t + 0.01, a) - at(t - 0.01, a)) / 0.02, np.linalg.norm(at(t, a + 0.05) - at(t, a - 0.05)) / 0.1
        rim, n = at(t + size * 1.1 * np.cos(b) / long, a + size * np.sin(b) / wide, 0.005 + 0.004 * np.cos(b)), _normal(at, t, a)
        c.add([(at(t, a, 0.006), x, y) for x, y in zip(rim, rim[1:])], [(n, n, n)] * 7, colours[i % len(colours)], 0.35)
    return c


def _whole_fish(at, back, side, belly, gloss=0.6):
    """The skin of a fish that lies on its side, its belly to the chef."""
    edge = lambda t, a: math.sin(a) + 0.1 * math.sin(9 * t)
    return _skin(at, lambda t, a: back if edge(t, a) < -0.42 else belly if edge(t, a) > 0.6 else side, n=22, gloss=gloss)


def _kelp_bed(turns, length, wide=0.085):
    """Ribbons of seaweed lying on the plate, from the middle out in the directions `turns` (degrees, 0 is away from the chef)."""
    c = Clay()
    for i, b in enumerate(map(math.radians, turns)):
        d, e, ln = np.array((math.sin(b), 0, math.cos(b))), np.array((math.cos(b), 0, -math.sin(b))), length * (1, 0.9, 0.96)[i % 3]
        c.put(_frond([d * ln * q + e * ln * w * (-1) ** i + (0, y, 0) for q, w, y in ((0, 0, 0.03), (0.35, 0.05, 0.034), (0.7, -0.05, 0.03), (1, 0.02, 0.018))], wide, ("#27773d", "#35904a")[i % 2], side=e, turn=i))
    return c


def _kernel(r, i=0):
    """A grain of corn."""
    return Clay().ball((0, r * 0.8, 0), (r, r * 0.84, r * 0.88), ("#ffd23c", "#ffd23c", "#f9b821")[i % 3], 1 if clay.LOD or r < 0.022 else 2, box=0.84, gloss=0.7)


def _carrot_flower(r):
    """A slice of carrot, notched."""
    return Clay().lathe([(r * 0.95, 0), (r, r * 0.12), (r * 0.9, r * 0.26), (r * 0.4, r * 0.3), (0, r * 0.3)], ["#e8730f", "#ff8a1f", "#ff9a33", "#ffc062"], 25, gloss=0.5, wobble=lambda a, q, y: (q * (1 + 0.16 * math.cos(5 * a) * (q > r * 0.5)), y))


def _mushroom_cut(size, skin="#8f5029", flesh="#ffeccc", h=0.2):
    """A slice through a mushroom lying flat, its cap away from the chef."""
    half = [(0.0, 0.88), (0.38, 0.82), (0.74, 0.6), (0.97, 0.24), (1.0, -0.04), (0.86, -0.2), (0.56, -0.12), (0.3, -0.16), (0.27, -0.45), (0.34, -0.74), (0.0, -0.84)]
    out, mid = np.array(half + [(-x, z) for x, z in half[-2:0:-1]]), np.array((0.0, 0.12))
    r = np.linalg.norm(out - mid, axis=1, keepdims=True)
    inner = mid + (out - mid) * (1 - np.where(out[:, 1:] > -0.14, 0.27, 0.1) / r)
    rows = [(out, 0), (out, h), (inner, h), (inner * 0 + mid, h)]
    pts = np.stack([np.stack([q[:, 0], np.full(len(q), y), q[:, 1]], 1) for q, y in rows], 1) * size
    side = np.array([[*_unit(o - mid), 0.0] for o in out])[:, [0, 2, 1]]
    top = np.tile((0.0, 1.0, 0.0), (len(out), 1))
    c = Clay().grid(pts, [[rgb(skin if j < 2 else flesh) for j in range(3)] for _ in out], 0.4, wrap_u=True, normals=np.stack([side, _unit(side + top * 0.7), top, top], 1))
    return c.tube([(size * x, size * h, size * z) for x, z in ((-0.62, 0.02), (-0.3, 0.1), (0, 0.12), (0.3, 0.1), (0.62, 0.02))], size * 0.045, skin, 4, 0.2)


def _toadstool(r, h, skin="#a5633a", stem="#fbeed6", dots=7, seed=0):
    """A whole mushroom, standing: r its cap, h where that begins."""
    c = Clay().lathe([(r * 0.46, 0), (r * 0.5, h * 0.12), (r * 0.36, h * 0.5), (r * 0.36, h * 1.1)], stem, fewer(16), gloss=0.3)
    prof = [(1.0, 0.1), (0.95, 0.42), (0.74, 0.72), (0.4, 0.92), (0.0, 0.98)]
    c.lathe([(r * 0.34, h * 1.02), (r * 0.9, h - r * 0.04)] + [(r * q, h + r * y) for q, y in prof], ["#d8b27c", skin, skin, skin, mix(skin, "#ffd9a8", 0.12), mix(skin, "#ffd9a8", 0.12)], fewer(24), gloss=0.55)
    for i in range(dots):
        a, q = i * 2.4 + seed, (0.12, 0.62, 0.66, 0.6, 0.9, 0.9, 0.88)[i % 7]
        y = np.interp(q, [p for p, _ in prof][::-1], [y for _, y in prof][::-1])
        c.ball((r * q * math.cos(a), h + r * y, r * q * math.sin(a)), (r * 0.17, r * 0.1, r * 0.17), "#ffeccb", 1 if clay.LOD else 2, gloss=0.4)
    return c


# -- the dishes
def _on_leaf(c, scale=1.0, x=0.0, z=0.0):
    """The finished dish, moved into its circle. In the steamer it lies on a leaf whose edges stand up: a little higher there."""
    return Clay().put(c, (x, 0.0 if food.DISHES else 0.045, z), scale=scale)


def fish_in_kelp():
    at = _form((-0.275, 0.07, -0.004, 0.03, 0.034), (-0.22, 0.078, 0.0, 0.1, 0.066), (-0.11, 0.086, 0.006, 0.148, 0.084), (0.02, 0.084, 0.006, 0.138, 0.08), (0.13, 0.07, 0.0, 0.088, 0.057), (0.215, 0.062, 0.0, 0.038, 0.032), (0.245, 0.06, 0.0, 0.03, 0.022))
    fins = "#6f93b5", "#a9c4da"
    c = _whole_fish(at, "#6c8cab", "#bdd2e2", "#f8faf6")
    for s in (-1, 1):
        c.put(_blade((0.23, 0.06, 0), (0.105, 0.0, 0.1 * s), (0.026 * s, 0, -0.036), *fins))
    c.put(_blade((-0.1, 0.08, 0.11), (0.17, 0.0, 0.06), (-0.024, 0, 0.055), *fins))
    for i, (mid, slant, wide) in enumerate(((0.45, 0.05, 0.15), (0.64, 0.045, 0.13), (0.82, 0.03, 0.10))):
        band = lambda t, a, off=0.0: at(mid + wide * (t - 0.5) * (1 + 0.16 * np.sin(5 * a + i)) - slant * np.sin(a), a, off + 0.014 * (1 - (2 * t - 1) ** 4))
        c.put(_skin(band, lambda t, a: "#6fb552" if 0.4 < t < 0.6 else "#1f6e3c" if 0.12 < t < 0.88 else "#15502d", (0, 0.05, 0.4, 0.6, 0.95, 1), n=26, gloss=0.9))
        _stick(c, star((0.066, 0.06, 0.046)[i], "#ff8a1f", None if clay.LOD else "#ffd08a", 0.022), at, mid - 0.015, 0.3, 25 * i + 10, 0.013)
    c.put(_eye(0.04), (-0.225, 0.114, 0.028)).put(_line(at, [(0.04, 1.0), (0.085, 0.84), (0.13, 0.68), (0.155, 0.42)], 0.006, "#3f5468"))
    c.put(_line(at, [(0.285, -1.0), (0.32, -0.4), (0.325, 0.3), (0.29, 1.0)], 0.005, "#7f9db8"))
    return _on_leaf(lay(Clay(), (_kelp_bed((-2, 24, 50), 0.3), 0.03, 0.03), (_kelp_bed((112, 134, 157, 180), 0.31), 0.04, -0.03), (Clay().put(c, yaw=-26), 0, 0, 0, 0.012)), 0.94, -0.012)


def coral_fish():
    at = _form((-0.17, 0.0, 0.0, 0.03, 0.03), (-0.12, 0.0, 0.0, 0.092, 0.058), (-0.02, 0.0, 0.004, 0.122, 0.072), (0.08, 0.0, 0.0, 0.085, 0.05), (0.14, 0.0, 0.0, 0.034, 0.026), (0.155, 0, 0, 0.03, 0.02))
    dark, light = "#2676bd", "#4fa3dd"
    f = _whole_fish(at, dark, light, "#fff4dc")
    f.put(_scales(at, [(i, 0.4 + 0.07 * i, -0.42 + 0.44 * j + 0.22 * (i % 2)) for i in range(7) for j in range(4 - i % 2 - i // 5)], 0.03, ("#86caf2", "#5fb0e6")))
    for s in (-1, 1):
        f.put(_blade((0.145, 0, 0), (0.12, 0.0, 0.10 * s), (0.026 * s, 0, -0.038), dark, light))
    f.put(_blade((-0.07, 0.0, 0.10), (0.17, 0.0, 0.055), (-0.026, 0, 0.062), dark, light)).put(_blade((-0.005, 0.062, -0.03), (0.09, 0.03, -0.055), (0.022, 0, 0.032), dark, light))
    f.put(_line(at, [(0.04, 1.05), (0.085, 0.88), (0.135, 0.74), (0.175, 0.5)], 0.006, "#1f4a78"))
    f.put(_eye(0.038), (-0.115, 0.045, 0.02), pitch=26)
    c = lay(Clay(), (broccoli(0.15, 1), -0.2, 0.13), (broccoli(0.16, 2), 0.16, 0.16), (broccoli(0.09, 4), -0.25, -0.1))
    c.put(Clay().put(f, yaw=20), (0.04, 0.125, -0.075), pitch=-30, scale=1.18)
    for i, (x, y, z, r) in enumerate(((-0.19, 0.215, -0.07, 0.019), (-0.225, 0.25, -0.01, 0.023), (-0.19, 0.3, 0.05, 0.028), (-0.115, 0.315, 0.13, 0.033))):
        c.put(_kernel(r, 0), (x, y - r, z), yaw=40 * i)
    for i, (x, _, z, yaw) in enumerate(scatter(26, 0.1, 5)):
        c.put(_kernel(0.0225, i), (x * 2.3, 0.004, z - 0.2), yaw=yaw)
    return _on_leaf(_other_way_round(c), 0.89, 0.012, 0.012)  # not the way the fish in kelp looks


def crab_rice():
    at = _form((-0.11, 0.09, 0.03, 0.12, 0.066), (0, 0.1, 0.03, 0.155, 0.09), (0.11, 0.09, 0.03, 0.12, 0.066))
    c = _rice_body(at, 360, 3)
    for t, a, r in ((0.5, -0.35, 0.074), (0.27, -0.2, 0.05), (0.73, -0.2, 0.05), (0.37, -1.05, 0.042), (0.63, -1.05, 0.042)):
        _stick(c, _carrot_flower(r), at, t, a, off=0.004)
    for k in (-1, 1):
        c.put(_prawn((k * 0.16, 0.06, -0.06, 0.036, 0.036), (k * 0.235, 0.066, -0.09, 0.045, 0.045), (k * 0.25, 0.062, -0.19, 0.041, 0.041), (k * 0.175, 0.055, -0.245, 0.029, 0.029), (k * 0.115, 0.05, -0.205, 0.016, 0.016), fan=0.065))
        for i in range(3):
            z = 0.13 - 0.085 * i
            c.put(_prawn((k * 0.17, 0.06, z * 0.8, 0.023, 0.023), (k * 0.245, 0.08, z, 0.02, 0.02), (k * 0.3, 0.02, z * 1.05, 0.011, 0.011), rings=5, fan=0, n=8)).ball((k * 0.31, 0.012, z * 1.07), (0.016, 0.012, 0.012), _TAIL, 1, gloss=0.6)
    c.put(eyes(0.04, 0.115), (0, 0.142, -0.085)).put(_line(at, [(0.4, 1.42), (0.45, 1.6), (0.5, 1.66), (0.55, 1.6), (0.6, 1.42)], 0.0065, "#5a2418", 0.012))
    return _on_leaf(Clay().put(leaf_mat(0.34), (0, 0.004, 0), yaw=30).put(c, (0, 0.006, 0.01)), 0.95)


def seal_rice():
    c, egg = Clay(), [0.97, 1.02, 0.9, 1.04, 0.95, 1.0, 0.92, 1.05, 0.97]
    if food.DISHES:
        c.lathe([(0, 0), (0.29, 0), (0.334, 0.022), (0.336, 0.032), (0.322, 0.03), (0.285, 0.012), (0.24, 0.012), (0.0, 0.012)], ["#1b6fb8", "#1b6fb8", "#ffffff", "#ffffff", "#8fd8f5", "#3fb0e6", "#2b97d6"], 40, gloss=0.8)
    up = 0.012 if food.DISHES else 0.0
    c.lathe([(0.262, up), (0.275, up + 0.012), (0.27, up + 0.04), (0.255, up + 0.048), (0.0, up + 0.05)], ["#eaa21c", "#ffbf2a", "#ffe384", "#ffd545"], 45, gloss=0.6, wobble=lambda a, q, y: (q * np.interp(a / TAU * 8, range(9), egg[:8] + egg[:1]), y))
    small = dict(gap=0.0145, size=(0.0165, 0.0082, 0.0085))
    s, white = _rice_body(_form((-0.05, 0.13, -0.05, 0.09, 0.09), (0.02, 0.1, 0.0, 0.13, 0.102), (0.1, 0.09, 0.06, 0.13, 0.09), (0.18, 0.066, 0.11, 0.082, 0.056), (0.235, 0.08, 0.135, 0.038, 0.032)), 330, 1, **small), "#fffaf0"
    head = Clay().ball((0, 0, 0), (0.118, 0.104, 0.108), _UNDER, 3)
    head.put(_rice_coat(head, 170, 2, **small))
    for k in (-1, 1):
        s.put(_blade((0.225, 0.08, 0.13), (0.085, 0.085, 0.045 + 0.055 * k), (0.026 * k, 0, -0.042), white, "#efe6d2"))
    s.put(_blade((-0.12, 0.06, -0.02), (-0.15, -0.045, -0.02), (0.012, 0, 0.055), white, "#efe6d2")).put(_blade((0.06, 0.06, -0.08), (0.10, -0.045, -0.13), (0.05, 0, 0.032), white, "#efe6d2"))
    head.put(eyes(0.036, 0.112, "#1d1f27", "#0c0d12"), (0, -0.012, -0.073))
    for k in (-1, 1):
        head.ball((k * 0.056 - 0.011, 0.052, -0.103), 0.0115, "#ffffff", 1, gloss=1.0)
        head.ball((k * 0.024, -0.03, -0.104), (0.031, 0.024, 0.024), white, 2, gloss=0.4)
        for j in (-1, 0, 1):
            head.tube([(k * 0.036, -0.028 + 0.007 * j, -0.122), (k * 0.09, -0.02 + 0.015 * j, -0.126), (k * 0.138, -0.03 + 0.028 * j, -0.108)], [0.0044, 0.0038, 0.0024], "#1c3a2a", 5)
    head.ball((0, -0.009, -0.126), (0.022, 0.015, 0.013), "#14261d", 2, gloss=0.9)
    s.put(head, (-0.07, 0.195, -0.1), yaw=12, pitch=12)
    return _on_leaf(lay(c, (s, -0.02, -0.012, 0, up + 0.042, 0.95)))


def _carrot_log(length, r, i=0):
    """A stick of carrot along x, its pale heart at the ends."""
    c = Clay().tube([(x * length / 2, 0, 0) for x in (-1, -0.94, 0.94, 1)], [r * 0.86, r, r, r * 0.86], ("#f47a12", "#ff9026")[i % 2], fewer(12), 0.5)
    for s in (-1, 1):
        c.tube([(s * (length / 2 - 0.004), 0, 0), (s * (length / 2 + 0.0015), 0, 0)], r * 0.48, "#ffc468", 8, 0.4)
    return c


def treasure_rice():
    w, d, h, r = 0.42, 0.235, 0.13, 0.0235
    c = Clay()
    for i in range(3):
        for z in (-1, 1):
            c.put(_carrot_log(w, r, i), (0, r + 0.043 * i, z * (d / 2 - r)))
        for x in (-1, 1):
            c.put(_carrot_log(d - 0.05, r * 0.95, i + 1), (x * (w / 2 - r - 0.012), r + 0.043 * i, 0), yaw=90)
    lid = Clay()                                                                 # its hinge at the origin; closed it would reach to -z
    for i in range(6):
        a = (i + 0.35) * math.pi / 5.7
        lid.put(_carrot_log(w, r, i), (0, d * 0.46 * math.sin(a), -d / 2 - d * 0.46 * math.cos(a)))
    for x in (-1, 1):
        lid.put(Clay().lathe([(d * 0.44, -0.008), (d * 0.44, 0.008), (0, 0.008)], ["#ffb24e", "#ffb24e"], 20).lathe([(0, -0.008), (d * 0.44, -0.008)], "#ffb24e", 20), (x * (w / 2 - 0.022), 0, -d / 2), roll=90)
    c.put(lid, (0, h + 0.008, d / 2 - 0.004), pitch=112)
    for x in (-0.14, 0.14):
        for j in range(3):
            c.put(_kernel(0.0185), (x, r + 0.043 * j, -d / 2 + 0.004), pitch=-90)
    c.put(star(0.062, "#ffd06e", None if clay.LOD else "#ffffff", 0.018), (0, h * 0.52, -d / 2 - 0.002), pitch=-90)
    c.put(_rice_body(_form((-0.12, h - 0.03, 0, 0.1, 0.06), (0, h - 0.02, 0, 0.105, 0.095), (0.12, h - 0.03, 0, 0.1, 0.06)), 230, 4, low=0.1))
    for i, (x, _, z, yaw) in enumerate(scatter(22, 0.085, 4)):
        c.put(_kernel(0.0245, i), (x * 1.35 + 0.02, h + 0.066 - 3.2 * x * x - 4 * z * z, z - 0.02), yaw=yaw, pitch=-40 * (z < -0.03))
    for i, (x, y, z, yaw) in enumerate(((0.05, 0.135, -0.125, 20), (0.095, 0.13, -0.13, 70), (0.075, 0.0, -0.2, 130), (0.12, 0.0, -0.17, 40), (0.165, 0.0, -0.19, 110), (0.11, 0.0, -0.225, 10), (0.03, 0.0, -0.19, 150), (0.2, 0.0, -0.15, 60), (-0.2, 0, -0.17, 60), (-0.16, 0, -0.2, 0))):
        c.put(_kernel(0.0245, i), (x, y, z), yaw=yaw)
    return _on_leaf(Clay().put(c, yaw=-20), 0.96, 0.0, -0.015)


def _whelk(r0=0.165, high=0.34, turns=3.4, grow=1.66, slim=0.45, fat=0.58):
    """A pointed shell round the y axis, its tip up: at(t, a, off), t from the tip to the mouth, a = 0 is up."""
    keys = []
    for i in range(round(turns * 9) + 1):
        b = i / 9 - turns
        s = grow ** b
        keys.append((r0 * slim * s * math.sin(b * TAU), high * (1 - s), r0 * slim * s * math.cos(b * TAU), r0 * fat * s, r0 * fat * s))
    return _form(*keys)


def hermit_crab_rice():
    at, t = _whelk(), np.linspace(0, 0.93, fewer(64) + 1)
    shell = _skin(at, _UNDER, t, n=14, gloss=0.1).put(Clay().ball((0, 0, 0), 0.085, "#6e4124", 2), at(0.9, 0.0) * 0.5 + at(0.9, math.pi) * 0.5)
    for a, n, colours in (((-2.5, -0.42), 300, {}), ((-0.42, 0.75), 130, dict(colours=("#c98f52", "#b87c42", "#dba868")))):  # a stripe boiled with the mushrooms winds up to the tip
        shell.put(_rice_coat(_skin(at, _UNDER, t, a, 8), n, 5, low=-1.0, **colours))
    for i in range(10):
        q = 0.88 - 0.07 * i
        _stick(shell, _mushroom_cut(0.066 * 1.66 ** (-(0.93 - q) * 3.6)), at, q, -1.25, 90, 0.004)
    c = Clay().put(shell, (-0.05, 0.165, 0.07), roll=-65)
    h = Clay()                                                                   # who lives in it, looking to the chef
    h.put(_skin(_form((0, 0.09, 0.09, 0.076, 0.066), (0, 0.092, 0.02, 0.08, 0.068), (0, 0.085, -0.035, 0.07, 0.056)), lambda t, a: _PALE if 0.32 < t < 0.46 else _PRAWN, np.linspace(0, 1, 15), gloss=0.7))
    for k, size in ((-1, 0.125), (1, 0.165)):
        h.tube([(k * 0.05, 0.065, -0.02), (k * 0.11, 0.07, -0.05), (k * 0.125, 0.055, -0.09)], [0.024, 0.024, 0.02], [_PALE, _PRAWN], 8, 0.6)
        h.put(claw(size, _PRAWN, k), (k * 0.12, 0.008, -0.06), yaw=180 - k * 6)
        for i in range(3):
            z = 0.02 + 0.045 * i
            h.tube(curve([(k * 0.06, 0.06, z), (k * 0.13, 0.1, z + 0.01 * i), (k * 0.19, 0.075, z - 0.005 + 0.02 * i), (k * 0.22, 0.004, z - 0.02 + 0.03 * i)], 7), [0.02, 0.02, 0.02, 0.018, 0.016, 0.012, 0.005], [_PRAWN, _PRAWN, _PALE, _PALE, _PRAWN, _TAIL], 7, 0.6)
        h.tube([(k * 0.024, 0.13, -0.035), (k * 0.043, 0.19, -0.055)], 0.0135, _PRAWN, 7, 0.6)
    h.put(eyes(0.036, 0.09), (0, 0.182, -0.062))
    _grin(h, (0, 0.085, -0.035), (0.075, 0.062, 0.066), 0.5, 0.25)
    return _on_leaf(c.put(h, (-0.035, 0, 0.0), yaw=4), 1.04, 0.02)


def _twist(base, tip, r, turns, colours, k=30):
    """A horn of strings twisted round each other."""
    base, tip, k, c = np.asarray(base, float), np.asarray(tip, float), fewer(k), Clay()
    d = _unit(tip - base)
    u = _unit(np.cross(d, (0, 0, 1)))
    v, t = np.cross(d, u), np.linspace(0, 1, k)
    for i, colour in enumerate(colours):
        b = turns * TAU * t + i * TAU / len(colours)
        c.tube(base + d * (np.linalg.norm(tip - base) * t)[:, None] + (u * np.cos(b)[:, None] + v * np.sin(b)[:, None]) * (r * 0.45 * (1 - t))[:, None], r * (0.7 - 0.62 * t), colour, 8, 0.6)
    return c


def narwhal_rice():
    at = _form((-0.15, 0.115, -0.05, 0.105, 0.1), (-0.05, 0.12, -0.02, 0.142, 0.118), (0.06, 0.108, 0.03, 0.125, 0.1), (0.14, 0.108, 0.07, 0.074, 0.062), (0.185, 0.155, 0.095, 0.038, 0.033), (0.195, 0.205, 0.105, 0.027, 0.023))
    c = _skin(at, _UNDER, a=(1.0, TAU - 1.0), gloss=0.1)
    c.put(_rice_coat(c, 300, 6, low=-0.7))
    skin = lambda t, a, off=0.0: at(t, a * (1 + 0.08 * np.sin(22 * t)), off + 0.014 * (1 - (a / 1.35) ** 6))
    c.put(_skin(skin, lambda t, a: "#e3eef6" if abs(a) > 1.12 else "#7ba6cb", _ease(fewer(24)), (-1.35, 1.35), 16, gloss=0.7))
    for i, (t, a, r) in enumerate(((0.3, 0.62, 0.012), (0.33, -0.35, 0.013), (0.38, 0.2, 0.017), (0.42, 0.78, 0.011), (0.44, -0.6, 0.016), (0.47, 0.42, 0.013), (0.49, -0.1, 0.02), (0.54, 0.8, 0.015), (0.56, 0.3, 0.012), (0.58, -0.5, 0.015), (0.62, 0.02, 0.013), (0.66, 0.6, 0.014), (0.7, -0.3, 0.012))):
        _stick(c, Clay().lathe([(r, 0), (r * 0.7, 0.003), (0, 0.004)], "#416f9e", 9, gloss=0.6, wobble=lambda b, q, y: (q * (1 + 0.16 * math.cos(2 * b + i)), y)), skin, t, a)
    c.put(fluke(0.155, "#4f7ca8"), (0.195, 0.2, 0.105), yaw=26, pitch=-46)
    for k, z in ((-1, 0.07), (1, -0.13)):
        c.put(_blade((-0.02, 0.08, z), (0.07, -0.035, 0.10 * -k), (0.036, 0, 0.012), "#7ba6cb", "#4f7ca8"))
    c.put(_twist((-0.17, 0.2, -0.08), (-0.27, 0.335, 0.0), 0.037, 3.0, ("#ff7d12", "#ffd08a")))
    c.put(eyes(0.035, 0.115), (-0.15, 0.14, -0.14), yaw=14).put(_line(at, [(0.1, 1.5), (0.14, 1.72), (0.19, 1.75), (0.23, 1.6)], 0.006, "#5a2418", 0.012))
    return _on_leaf(lay(Clay().put(basket(), scale=(0.86, 1, 0.86)), (c, 0.01, 0, 0, 0.05 if food.DISHES else 0)), 0.94, -0.022)


def sea_custard():
    c, y = Clay(), 0.17
    if food.DISHES:
        wave = lambda a, q, h: (q * (1 + 0.035 * abs(math.sin(5 * a)) * (h > 0.1)), h + (0.016 * abs(math.sin(5 * a)) if h > 0.14 else 0))
        c.lathe([(0.0, 0), (0.15, 0), (0.16, 0.02), (0.22, 0.05), (0.272, 0.11), (0.295, 0.18), (0.286, 0.19), (0.274, 0.182), (0.258, 0.15)], ["#1b5aa8", "#1b5aa8", "#2676c8", "#2676c8", "#3d9be0", "#ffffff", "#ffffff", "#cfe3f2"], 60, gloss=0.8, wobble=wave)
    c.lathe([(0.17, 0.03), (0.24, 0.09), (0.268, 0.155), (0.25, 0.17), (0, 0.175)], ["#eeb02e", "#f7c23a", "#ffe07a", "#ffd34f"], 34, gloss=0.9)
    c.put(_prawn((-0.14, y + 0.03, 0.05, 0.05, 0.046), (-0.165, y + 0.022, -0.03, 0.054, 0.048), (-0.11, y + 0.018, -0.115, 0.051, 0.046), (0.0, y + 0.015, -0.15, 0.046, 0.042), (0.105, y + 0.015, -0.115, 0.038, 0.035), (0.16, y + 0.02, -0.03, 0.028, 0.026), (0.155, y + 0.03, 0.04, 0.02, 0.018), rings=9, fan=0.09))
    head = _form((-0.142, y + 0.03, 0.045, 0.054, 0.05), (-0.13, y + 0.036, 0.1, 0.05, 0.046), (-0.105, y + 0.04, 0.145, 0.03, 0.027), (-0.075, y + 0.045, 0.175, 0.011, 0.011))
    c.put(_skin(head, _TAIL, gloss=0.7)).put(_eye(0.034), (-0.128, y + 0.062, 0.098))
    for k in range(3):
        c.tube([(-0.1, y + 0.02, 0.05 - 0.04 * k), (-0.055, y + 0.022, 0.045 - 0.035 * k)], [0.011, 0.005], _TAIL, 6, 0.6)
    for far, end in ((0.07, 0.235), (-0.03, 0.29)):
        c.tube(curve([(-0.085, y + 0.045, 0.165), (far * 0.5 - 0.06, y + 0.09, 0.225), (far, y + 0.06, end)], fewer(10)), 0.0055, _TAIL, 5, 0.6)
    r = 0.095
    cap = Clay().lathe([(r * 0.8, 0), (r, r * 0.18), (r * 0.92, r * 0.42), (r * 0.55, r * 0.66), (0, r * 0.74)], ["#ecd6b0", "#8a4e2a", "#9c5d35", "#a86a40"], fewer(24), gloss=0.55)
    c.put(cap.put(star(r * 0.74, "#ffe9c4", None, r * 0.3), (0, r * 0.5, 0)), (0.025, y, 0.03), pitch=-14)
    return _on_leaf(c.put(herbs(3, 0.14, 4), (0.045, y, 0.12), yaw=8), 1.06)


def _corn_piece(length, r):
    """A piece of a corn cob along z, lying on y = 0."""
    c, n = Clay().tube([(0, r, -length / 2), (0, r, length / 2)], r * 0.86, "#f1d58a", 12), max(3, round(length / 0.034))
    for i in range(n):
        for k in range(10):
            a = TAU * k / 10 + 0.31 * (i % 2)
            if math.sin(a) > -0.6:                                               # nobody sees the ones below
                c.ball((r * 0.86 * math.cos(a), r + r * 0.86 * math.sin(a), ((i + 0.5) / n - 0.5) * length), (r * 0.3, r * 0.3, length / n * 0.56), "#ffd23c" if (i * 3 + k) % 7 else "#f2ae1c", 1, box=0.8, gloss=0.6)
    for z in (-1, 1):
        c.ball((0, r, z * length / 2), (r * 0.84, r * 0.84, 0.004), "#fff6d2", 2).ball((0, r, z * (length / 2 + 0.003)), (r * 0.42, r * 0.42, 0.004), "#f0cf74", 1)
    return c


def lobster_and_corn():
    c = _prawn((0, 0.065, 0.0, 0.08, 0.06), (0, 0.06, -0.08, 0.072, 0.052), (0, 0.05, -0.155, 0.058, 0.04), (0, 0.036, -0.215, 0.044, 0.026), rings=6, fan=0.105, n=16, wide=0.38)
    c.put(_skin(_form((0, 0.065, 0.0, 0.072, 0.052), (0, 0.075, 0.05, 0.09, 0.072), (0, 0.07, 0.11, 0.07, 0.057), (0, 0.065, 0.16, 0.03, 0.028), (0, 0.075, 0.195, 0.008, 0.008)), _TAIL, gloss=0.7))
    for k in (-1, 1):
        c.tube([(k * 0.05, 0.06, 0.09), (k * 0.13, 0.075, 0.07), (k * 0.185, 0.07, 0.1), (k * 0.19, 0.05, 0.13)], [0.02, 0.022, 0.024, 0.02], [_PRAWN, _PALE, _PRAWN], 9, 0.6)
        c.put(claw(0.14, _TAIL, k), (k * 0.19, 0.02, 0.085), yaw=k * 6)
        for i in range(3):
            c.tube([(k * 0.06, 0.05, 0.05 - 0.035 * i), (k * 0.12, 0.07, 0.035 - 0.05 * i), (k * 0.165, 0.004, 0.02 - 0.065 * i)], [0.011, 0.009, 0.004], _PRAWN, 6, 0.5)
        c.tube(curve([(k * 0.02, 0.09, 0.15), (k * 0.05, 0.14, 0.2), (k * 0.1, 0.13, 0.26), (k * 0.07, 0.1, 0.31)], 12), 0.0055, _TAIL, 5, 0.5)
        c.put(_corn_piece(0.2, 0.062), (k * 0.2, 0, -0.115), yaw=k * 14)
    return _on_leaf(c.put(eyes(0.03, 0.082), (0, 0.105, 0.112)), 0.955, 0.0, 0.012)


def sea_snail_omelette():
    foot = _form((0.285, 0.018, 0.0, 0.02, 0.014), (0.2, 0.034, -0.01, 0.06, 0.03), (0.05, 0.042, -0.01, 0.088, 0.04), (-0.1, 0.05, -0.01, 0.08, 0.048), (-0.185, 0.085, -0.02, 0.068, 0.06), (-0.23, 0.15, -0.03, 0.062, 0.058), (-0.24, 0.18, -0.04, 0.06, 0.054))
    yolk, pale, dark = "#ffb81f", "#ffdc5e", "#1b4a2f"
    c = _skin(foot, yolk, gloss=0.6)
    for k in (-1, 1):                                                            # a frill round its foot
        frill = lambda t, v, off=0.0: foot(t, k * 1.95, 0.036 * v * np.minimum(1, 7 * np.minimum(t, 0.78 - t)) ** 0.5) + np.stack([0 * v, 0.002 + off + 0.009 * v * np.sin(58 * t + k), 0 * v], -1)
        c.put(_skin(frill, "#ffe88f", np.linspace(0.01, 0.775, fewer(44) + 1), (0, 1), 2, gloss=0.5))
    s = Clay().lathe([(0, -0.065), (0.165, -0.065), (0.182, -0.048), (0.182, 0.048), (0.165, 0.065), (0, 0.065)], [dark, pale, pale, pale, dark], fewer(40), gloss=0.5)
    t = np.linspace(0, 1, fewer(80))
    sp = lambda turn, r1: np.stack([r1 * t * np.cos(2.6 * TAU * t + turn), np.full(len(t), 0.066), r1 * t * np.sin(2.6 * TAU * t + turn)], 1)
    s.tube(sp(0, 0.157), 0.012 + 0.014 * np.minimum(1, 3 * t), pale, 8, 0.8).tube(sp(math.pi, 0.163), 0.0125, dark, 6, 0.8)
    c.put(s, (0.05, 0.183, 0.045), pitch=-64)
    for k in (-1, 1):
        c.tube([(-0.24 + k * 0.025, 0.19, -0.05), (-0.245 + k * 0.05, 0.262, -0.06)], 0.014, yolk, 8, 0.6)
    _grin(c, (-0.24, 0.18, -0.04), (0.066, 0.058, 0.064), 0.6, 0.05)
    return _on_leaf(c.put(eyes(0.036, 0.116), (-0.245, 0.252, -0.065)), 0.97, 0.012, -0.03)


def _baby_corn(h=0.2, r=0.035):
    """Baby corn standing on its end."""
    at = _form((0, r * 0.4, 0, r * 0.9, r * 0.9), (0, h * 0.4, 0, r, r), (0, h * 0.75, 0, r * 0.78, r * 0.78), (0, h * 0.93, 0, r * 0.4, r * 0.4), up=(0, 0, -1))
    rows = round(h / 0.019)
    bumpy = lambda t, a, off=0.0: at(t, a, off + 0.006 * np.abs(np.sin(t * rows * math.pi)) ** 0.6 * np.abs(np.sin(4 * a)) ** 0.6)
    return _skin(bumpy, lambda t, a: "#ffe26c" if (int(t * rows) + int(a * 4 / math.pi)) % 2 else "#fbc52e", np.linspace(0, 1, (1 if clay.LOD else 2) * rows + 1), n=13 if clay.LOD else 24, gloss=0.5)


def sea_garden():
    c = Clay()
    if food.DISHES:
        c.lathe([(0.0, 0.0), (0.27, 0.0), (0.325, 0.03), (0.336, 0.052), (0.32, 0.052), (0.29, 0.02), (0.22, 0.018), (0.0, 0.018)], ["#138f9c", "#1fb0b8", "#ffffff", "#ffffff", "#a6ece6", "#45c9d0", "#2fb5c4"], 40, gloss=0.8, wobble=lambda a, q, y: (q, y + (0.009 * math.sin(10 * a) if y > 0.04 else 0)))
    house = _toadstool(0.135, 0.165, seed=0.6)
    house.put(_blade((0, 0.0, -0.066), (0, 0.11, 0.014), (0.036, 0, 0), "#7a4426", "#5e3018", blunt=0.45)).ball((0.014, 0.047, -0.076), 0.0065, "#ffd23c", 1, gloss=1.0).put(eyes(0.034, 0.09), (0, 0.205, -0.113))
    parts = [(broccoli(0.15, 1), -0.18, 0.12), (broccoli(0.13, 2), 0.21, 0.12), (broccoli(0.085, 3), 0.22, -0.1), (house, 0.03, 0.05), (_toadstool(0.08, 0.1, "#c98a55", seed=3), -0.09, -0.13)]
    parts += [(_baby_corn(hh, 0.037), x, z) for hh, x, z in ((0.23, -0.25, -0.01), (0.17, -0.205, -0.08), (0.15, 0.1, -0.14), (0.11, 0.145, -0.2))]
    for x, z, r in ((-0.03, -0.262, 0.021), (0.022, -0.285, 0.014), (0.03, -0.24, 0.011)):
        parts.append((Clay().ball((0, r * 0.9, 0), r, "#dff7ff", 2, gloss=1.0), x, z))  # bubbles of sugar
    return _on_leaf(lay(c, *parts, y=0.018 if food.DISHES else 0), 0.99)


def _sea_horse():
    """A prawn that stands on its tail like a sea horse, looking to the right."""
    up = (0, 0, -1)
    c = _prawn((-0.01, 0.325, 0, 0.036, 0.034), (-0.022, 0.275, 0, 0.033, 0.031), (0.0, 0.225, 0, 0.05, 0.043), (0.008, 0.17, 0, 0.048, 0.04), (-0.014, 0.115, 0, 0.034, 0.032), (-0.02, 0.07, 0, 0.026, 0.024), (0.005, 0.032, 0, 0.021, 0.02), (0.048, 0.026, 0, 0.017, 0.017), (0.075, 0.056, 0, 0.013, 0.013), (0.052, 0.084, 0, 0.010, 0.010), rings=13, fan=0.05, up=up)
    face = _form((-0.02, 0.328, 0, 0.036, 0.032), (0.02, 0.332, 0, 0.032, 0.028), (0.062, 0.312, 0, 0.015, 0.014), (0.092, 0.303, 0, 0.0145, 0.0135), up=up)
    c.put(_skin(face, _PRAWN, gloss=0.6)).put(_eye(0.027), (0.008, 0.325, -0.03))
    for x, y, u, v in ((-0.005, 0.345, 0.0, 0.055), (-0.03, 0.335, -0.035, 0.045), (-0.045, 0.31, -0.055, 0.018), (-0.045, 0.23, -0.055, 0.01), (-0.04, 0.185, -0.05, -0.012)):
        c.put(_blade((x, y, 0), (u, v, 0), (-v * 0.28, u * 0.28, 0), _TAIL))
    return c


def prawn_forest():
    c = Clay()                                                                   # upright here, all of it leans back a little
    for k, horse in ((-1, _sea_horse()), (1, _other_way_round(_sea_horse()))):
        c.put(horse, (k * 0.132, -0.036, -0.05), scale=1.1)
    for i, (x, h, lean) in enumerate(((-0.235, 0.35, -0.045), (-0.11, 0.42, -0.02), (0.0, 0.40, 0.0), (0.11, 0.42, 0.02), (0.235, 0.35, 0.045))):
        c.put(_frond([(x, 0.053, 0.05), (x + 0.02 * (-1) ** i + lean * 0.3, h * 0.38, 0.05), (x - 0.02 * (-1) ** i + lean * 0.7, h * 0.7, 0.05), (x + lean, h, 0.05)], 0.095, ("#23703a", "#2f8a45")[i % 2], turn=i))
    c = Clay().put(c, (0, 0, -0.105), pitch=38)
    return _on_leaf(lay(c, (broccoli(0.1, 1), -0.24, -0.12), (broccoli(0.1, 2), 0.24, -0.12), (broccoli(0.1, 3), 0.0, -0.15)), 0.98)


def stingray_fillet():
    c = Clay().lathe([(0.315, 0), (0.325, 0.014), (0.31, 0.03), (0.275, 0.026), (0.24, 0.034), (0.2, 0.028), (0.0, 0.03)], ["#e9a420", "#ffbf2a", "#ffdf72", "#ffcb3e", "#ffdf72", "#ffcb3e"], 44, gloss=0.5, wobble=lambda a, q, y: (q * (1 + 0.025 * math.sin(5 * a) + 0.015 * math.sin(11 * a)), y))
    tall = lambda x: 0.085 * np.exp(-(x / 0.3) ** 2) + 0.03 * (1 - x * x) + 0.006

    def ray(q, x, off=0.0):                                                      # q from its front edge to the back, x from wing to wing
        q, x = np.broadcast_arrays(q, x)
        b = np.abs(x)
        front, back, tip = -0.235 + 0.225 * b ** 1.5, 0.165 - 0.10 * b, np.sqrt(np.maximum(0, 1 - b ** 7))
        z = (front + back) / 2 - (back - front) / 2 * tip * np.cos(math.pi * q)
        return np.stack([0.3 * x, tall(x) * np.sin(math.pi * q) ** 0.75 + 0.085 * b ** 2.4 + 0.012 * np.sin(9 * b) + off, z], -1)
    r = _skin(ray, lambda q, x: "#7f9fbb" if q < 0.08 else "#fffaf1", np.linspace(0, 1, 25), (-1, 1), 34, gloss=0.5)
    for k in (-1, 1):
        for q in (0.22, 0.35, 0.72, 0.85):                                       # the flakes of the fillet
            r.put(_line(ray, [(q, k * 0.86), (q, k * 0.6), (q, k * 0.32)], 0.003, "#e9d3bd"))
    r.tube(curve([(0, 0.035, 0.14), (0.0, 0.05, 0.2), (-0.03, 0.07, 0.27), (-0.10, 0.075, 0.3)], 14), np.linspace(0.024, 0.005, 14), "#fffaf1", 8, 0.4)
    for q, x, s in ((0.52, -0.56, 0.07), (0.52, 0.56, 0.07), (0.64, 0.0, 0.06)):
        _stick(r, _mushroom_cut(s), ray, q, x, 0, 0.002)
    r.put(eyes(0.036, 0.105), (0, 0.083, -0.135))
    _grin(r, (0, 0.05, -0.125), (0.1, 0.062, 0.1), 0.42, 0.58)
    for i, b in enumerate((205, 228, 250, 296, 318, 338, 20, 62, 140, 160)):
        q = (0.275, 0.24, 0.285)[i % 3]
        c.lathe([(0.017, 0), (0.017, 0.014), (0.008, 0.014), (0.008, 0.004)], ["#6cc24a", "#b9e39a", "#3c8d2c"], 9, (q * math.cos(math.radians(b)), 0.028, q * math.sin(math.radians(b))), 0.4)
    return _on_leaf(lay(c, (r, 0, 0.0, 16, 0.034)))
