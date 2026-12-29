"""What each of the dishes of Lantern Trench looks like: an animal of the deep sea, a submarine or what lies down there, made of what the
dish is made of. Put together from lvgen.dishes.food as in looks.py; scenery/abyss.py uses the animals too. x is right, z is away from the chef."""
from lvgen.dishes import food, inside
from lvgen.dishes import looks_turtleback as reef
from lvgen.dishes.looks_turtleback import *  # noqa: F401,F403  the parts of food.py, and eyes(), smile(), star(), tentacle(), paddle(), fluke(), broccoli()...
from lvgen.clay import curve, mix

_fit, _out, _top, _seen, _band, _shine, _waves = reef._fit, reef._drink_out, reef._drink_top, reef._drink_seen, reef._drink_band, reef._drink_shine, reef._drink_waves
GLOW, LAVA, ROCK = "#8ff5ff", "#ff7a1c", "#3a2a2c"
round_ = lambda n, r, make, start=0.0, arc=360.0, up=0.0: [(make(i), x, z, yaw, up) for i, (x, _, z, yaw) in enumerate(ring(n, r, start=start, arc=arc))]  # n things on a circle, for lay()


# ---- what lives and lies in the deep. All of it stands on y = 0; faces look to the chef
def on_dome(c, size, spots, at=(0, 0, 0)):
    """Lays things on an ellipsoid of half axes size: spots (model, degrees to the right of the chef's side, degrees above the horizon[, scale])."""
    size = np.broadcast_to(np.asarray(size, float), 3)
    for m, turn, up, *scale in spots:
        a, b = math.radians(turn), math.radians(up)
        d = np.array([math.sin(a) * math.cos(b), math.sin(b), -math.cos(a) * math.cos(b)])
        c.put(Clay().put(m, scale=scale[0] if scale else 1.0), tuple(np.asarray(at) + d * size), yaw=-turn, pitch=-(90 - up))
    return c


def strewn_on(c, size, n, make, seed=0, at=(0, 0, 0), low=20, scale=1.0):
    """The same with n things spread over its upper part."""
    return on_dome(c, size, [(make(i), i * 137.5 + 20 * seed, 90 - (90 - low) * math.sqrt((i + 0.5) / n), scale) for i in range(n)], at)


def porthole(r=0.05, rim="#d9a63c", glass=GLOW, bolts=6, thick=0.16):
    """A round window lying flat."""
    c = Clay().lathe([(r * 0.86, r * 0.1), (0, r * 0.2)], glass, 16, gloss=1.0).tube([(r * math.cos(a), r * 0.12, r * math.sin(a)) for a in np.linspace(0, TAU, 19)], r * thick, rim, 6, 0.7, cap=False)
    for i in range(bolts):
        c.ball((r * math.cos(i * TAU / bolts), r * 0.3, r * math.sin(i * TAU / bolts)), r * 0.11, mix(rim, "#ffffff", 0.45), 1, gloss=0.8)
    return c.ball((-r * 0.35, r * 0.17, r * 0.35), (r * 0.2, r * 0.05, r * 0.12), "#ffffff", 1, yaw=-45, gloss=1.0)


def submarine(size=0.2, hull="#f7c02a", trim="#d9742a", glass=GLOW, windows=3):
    """A submarine that sails to the left. size: half its length."""
    s, c = size, Clay()
    c.ball((0, s * 0.42, 0), (s, s * 0.42, s * 0.42), hull, 3, box=0.8, gloss=0.55).ball((0, s * 0.3, 0), (s * 1.02, s * 0.12, s * 0.44), trim, 3, box=0.8, gloss=0.4)
    c.ball((-s * 0.12, s * 0.86, 0), (s * 0.34, s * 0.22, s * 0.22), hull, 3, box=0.7, gloss=0.55).ball((-s * 0.12, s * 1.06, 0), (s * 0.37, s * 0.05, s * 0.25), trim, 2, box=0.7, gloss=0.4)
    c.tube([(s * 0.02, s * 1.0, 0), (s * 0.02, s * 1.5, 0), (-s * 0.1, s * 1.6, 0), (-s * 0.24, s * 1.6, 0)], s * 0.055, trim, 7, 0.5).ball((-s * 0.26, s * 1.6, 0), (s * 0.03, s * 0.075, s * 0.075), glass, 2, gloss=1.0)
    for i in range(windows):
        c.put(porthole(s * 0.17, trim, glass, 5), (s * (0.5 * (i - (windows - 1) / 2)) - s * 0.05, s * 0.63, -s * 0.36), pitch=-55)
    c.ball((s * 1.04, s * 0.42, 0), s * 0.09, trim, 2, gloss=0.6)
    for a in (30, 150, 270):
        c.ball((s * 1.08, s * (0.42 + 0.24 * math.sin(math.radians(a))), s * 0.24 * math.cos(math.radians(a))), (s * 0.04, s * 0.2, s * 0.1), mix(trim, "#ffffff", 0.35), 2, pitch=90 - a, gloss=0.6)
    for k in (-1, 1):
        c.ball((s * 0.74, s * 0.42, k * s * 0.42), (s * 0.18, s * 0.04, s * 0.2), trim, 2, box=0.6, gloss=0.4)
    return c


def dumbo(r=0.12, skin="#f2a0b4", ear=None, inner="#ffd9df", arms=8, wide=1.0):
    """A dumbo octopus: a round head with two ears like fins, its short arms spread like a skirt."""
    ear, c = ear or skin, Clay()
    for i in range(arms):
        a = (i + 0.5) * 360 / arms
        c.put(tentacle(r * 1.05 * wide, r * 0.27, skin, 0.75, 1 if i % 2 else -1, inner), (r * 0.42 * math.sin(math.radians(a)), 0, r * 0.42 * math.cos(math.radians(a))), yaw=a)
    c.ball((0, r * 0.42, 0), (r * 0.98, r * 0.42, r * 0.98), mix(skin, inner, 0.25), 3, gloss=0.4).ball((0, r * 0.95, r * 0.08), (r * 0.86, r * 0.8, r * 0.8), skin, 3, gloss=0.5)
    for k in (-1, 1):
        flap = Clay().ball((0, 0, 0), (r * 0.62, r * 0.12, r * 0.36), ear, 3, gloss=0.45).ball((k * r * 0.04, r * 0.07, -r * 0.03), (r * 0.44, r * 0.09, r * 0.22), inner, 2, gloss=0.4)
        c.put(flap, (k * r * 1.18, r * 1.38, r * 0.1), roll=k * 32, pitch=-22)
        c.ball((k * r * 0.62, r * 0.78, -r * 0.6), (r * 0.13, r * 0.08, r * 0.06), mix(skin, "#ff5a7a", 0.5), 1)
    return c.put(eyes(r * 0.2, r * 0.72), (0, r * 0.88, -r * 0.62)).put(smile(r * 0.36, "#6a2338", r * 0.035), (0, r * 0.84, -r * 0.76), pitch=-52)


def angler(r=0.13, skin="#5a4a94", belly=None, lamp="#ffe37a", inside_="#6a1f38", tail=True, teeth=7):
    """An anglerfish that looks at the chef with its mouth wide open, a lamp on its rod."""
    belly, c = belly or mix(skin, "#ffffff", 0.35), Clay()
    c.ball((0, r * 0.86, r * 0.1), (r, r * 0.86, r * 1.08), skin, 3, 0.03, 2, gloss=0.4)
    c.ball((0, r * 0.62, -r * 0.62), (r * 0.76, r * 0.42, r * 0.44), belly, 3, gloss=0.4).ball((0, r * 0.74, -r * 0.8), (r * 0.62, r * 0.3, r * 0.3), inside_, 3, gloss=0.4)
    for i in range(teeth):
        t = (i / (teeth - 1) - 0.5) * 2
        for up, far in ((1, 0.98), (-1, 1.06)):
            at = np.array([r * 0.6 * t, r * (0.74 + up * 0.3 * math.sqrt(max(0.0, 1 - 0.8 * t * t))), -r * (far - 0.2 * t * t)])
            c.tube([at, at + (0, -up * r * 0.26, -r * 0.03)], [r * 0.075, r * 0.008], "#fff8e4", 5, 0.6)
    c.tube(curve([(0, r * 1.68, 0), (0, r * 2.15, -r * 0.2), (0, r * 2.3, -r * 0.7), (0, r * 2.02, -r * 1.08)], 10), np.linspace(r * 0.075, r * 0.045, 10), skin, 6, 0.4)
    c.ball((0, r * 1.94, -r * 1.12), r * 0.27, lamp, 2, gloss=1.0).ball((-r * 0.08, r * 2.05, -r * 1.24), r * 0.1, "#ffffff", 1, gloss=1.0)
    for k in (-1, 1):
        c.put(paddle([(k * r * 0.8, 0), (k * r * 1.25, r * 0.12), (k * r * 1.62, r * 0.42)], [r * 0.24, r * 0.34, r * 0.05], belly), (0, r * 0.62, 0))
    if tail:
        c.put(fluke(r * 0.95, belly), (0, r * 0.8, r * 1.05), pitch=-30)
    return c.put(eyes(r * 0.2, r * 1.0), (0, r * 1.28, -r * 0.5))


def tubeworm(h=0.16, r=0.024, tube="#fff2dc", plume="#e0243a", seed=0, lean=0.0, feathers=7):
    """A giant tube worm: a white tube, out of which a red plume comes."""
    c, rnd = Clay(), random.Random(seed)
    tip = np.array([lean * h, h, rnd.uniform(-0.05, 0.05) * h])
    c.tube([(0, 0, 0), tip * 0.5 + (rnd.uniform(-0.1, 0.1) * r, 0, 0), tip], [r * 0.85, r * 0.95, r * 1.12], tube, 9, 0.35)
    for i in range(3):
        p = tip * (0.25 + 0.25 * i)
        c.tube([p, p + (0, r * 0.18, 0)], r * 1.12, mix(tube, "#c9a27a", 0.4), 9, 0.3)
    for i in range(feathers):
        a = i * TAU / max(1, feathers - 1)
        out = 0 if i == feathers - 1 else 1
        c.tube([tip - (0, r * 0.3, 0), tip + (out * r * 0.9 * math.cos(a), r * 1.6, out * r * 0.9 * math.sin(a)), tip + (out * r * 1.7 * math.cos(a), r * (2.4 + out * 0.2 + (1 - out) * 1.2), out * r * 1.7 * math.sin(a))], [r * 0.42, r * 0.62, r * 0.16], plume, 6, 0.6)
    return c


def isopod(size=0.2, shell="#d8b7c8", seam=None, leg=None, n=7, wide=0.62, face=True):
    """A giant isopod: plates like tiles one behind the other, its face to the chef. size: half its length."""
    seam, leg, c, s = seam or mix(shell, "#3a2030", 0.45), leg or mix(shell, "#3a2030", 0.3), Clay(), size
    for i in range(n):
        for k in (-1, 1):
            z, w = s * (0.55 - 1.15 * i / (n - 1)), s * wide * (0.9 - 0.3 * abs(i / (n - 1) - 0.45))
            c.tube([(k * w * 0.8, s * 0.12, z), (k * w * 1.22, s * 0.16, z), (k * w * 1.5, 0.004, z + s * 0.09 * (i - n / 2) / n * -2)], [s * 0.06, s * 0.05, s * 0.015], leg, 5, 0.4)
    c.ball((0, s * 0.14, 0), (s * wide * 0.92, s * 0.14, s * 0.92), seam, 3, gloss=0.3)
    for i in range(n):  # from the tail to the head, each plate over the next one behind
        t = i / (n - 1)
        w = s * wide * math.sqrt(max(0.1, 1 - (1.72 * (t - 0.5)) ** 2 * 0.62))
        c.ball((0, s * 0.13, s * (0.74 - 1.36 * t)), (w, s * (0.3 + 0.08 * math.sin(math.pi * t)), s * 0.2), mix(shell, "#ffffff", 0.1 * (i % 2)), 3, box=0.8, gloss=0.55)
    for x in (-0.5, 0, 0.5):
        c.put(paddle([(x * s * 0.5, s * 0.72), (x * s * 0.8, s * 0.92), (x * s * 1.0, s * 1.08)], [s * 0.12, s * 0.13, s * 0.02], shell), (0, s * 0.05, 0))
    for k in (-1, 1) if face else ():
        c.tube(curve([(k * s * 0.2, s * 0.24, -s * 0.8), (k * s * 0.45, s * 0.34, -s * 1.0), (k * s * 0.85, s * 0.2, -s * 0.95)], 7), np.linspace(s * 0.04, s * 0.012, 7), leg, 5, 0.4)
    return c.put(eyes(s * 0.1, s * 0.46), (0, s * 0.3, -s * 0.76)) if face else c


def squid(size=0.2, skin="#e0563c", light="#ffd0b8", arms=8, long=1.0, arm=None):
    """A giant squid that swims away from the chef: its arms come towards them. size: half its length."""
    c, s, arm = Clay(), size, arm or skin
    c.put(Clay().lathe([(0, 0), (s * 0.2, s * 0.02), (s * 0.27, s * 0.22), (s * 0.27, s * 0.55), (s * 0.19, s * 0.95), (s * 0.06, s * 1.22), (0, s * 1.27)], skin, 18, gloss=0.55), (0, s * 0.27, -s * 0.12), pitch=90)
    for k in (-1, 1):
        c.put(paddle([(k * s * 0.02, s * 0.68), (k * s * 0.3, s * 0.72), (k * s * 0.52, s * 0.62)], [s * 0.18, s * 0.22, s * 0.03], light, spots=skin), (0, s * 0.2, 0))
    c.ball((0, s * 0.26, -s * 0.2), (s * 0.24, s * 0.22, s * 0.2), skin, 3, gloss=0.5)
    for i in range(arms):
        t = i / (arms - 1) - 0.5
        c.put(tentacle(s * (0.75 if i % (arms - 1) else 1.05) * long, s * 0.068, arm, 0.55 + 0.5 * abs(t), 1 if t > 0 else -1, light), (t * s * 0.36, s * 0.05, -s * 0.3), yaw=180 - t * 105)
    for i, z in enumerate((0.1, 0.32, 0.54)):
        c.ball((0, s * 0.53, z * s), (s * 0.05, s * 0.012, s * 0.05), light, 1).ball(((-1) ** i * s * 0.13, s * 0.5, (z + 0.1) * s), (s * 0.035, s * 0.012, s * 0.035), light, 1)
    return c.put(eyes(s * 0.1, s * 0.34), (0, s * 0.34, -s * 0.24))


def mine(r=0.12, skin="#5a5f6e", horn="#2f333d", tip="#e8402c", n=13):
    """An old sea mine: a ball with horns."""
    c = Clay().ball((0, r, 0), r, skin, 3, gloss=0.6).tube([(r * 1.0 * math.cos(a), r, r * 1.0 * math.sin(a)) for a in np.linspace(0, TAU, 25)], r * 0.06, mix(skin, "#000000", 0.3), 6, 0.4, cap=False)
    knob = Clay().lathe([(r * 0.16, -r * 0.03), (r * 0.13, r * 0.1), (r * 0.09, r * 0.13), (r * 0.08, r * 0.28)], horn, 9, gloss=0.5).ball((0, r * 0.31, 0), r * 0.12, tip, 2, gloss=1.0)
    return on_dome(c, r, [(knob, 0, 90)] + [(knob, 360 / 6 * i, 38) for i in range(6)] + [(knob, 360 / 6 * i + 30, -4) for i in range(n - 7)], (0, r, 0))


def helmet(r=0.14, metal="#e2a13c", glass=GLOW, trim=None):
    """The helmet of a diver, its window to the chef."""
    trim = trim or mix(metal, "#7a3f12", 0.45)
    c = Clay().lathe([(r * 1.12, 0), (r * 1.16, r * 0.12), (r * 0.98, r * 0.24), (r * 0.8, r * 0.3)], [trim, metal, metal], 24, gloss=0.6).ball((0, r * 0.98, 0), (r * 0.96, r * 0.92, r * 0.96), metal, 3, gloss=0.65)
    for i in range(10):
        c.ball((r * 1.08 * math.cos(i * TAU / 10), r * 0.2, r * 1.08 * math.sin(i * TAU / 10)), r * 0.07, mix(metal, "#ffffff", 0.5), 1, gloss=0.8)
    on_dome(c, r * 0.94, [(porthole(r * 0.52, trim, glass, 8), 0, 34), (porthole(r * 0.26, trim, glass, 5), 82, 24), (porthole(r * 0.26, trim, glass, 5), -82, 24)], (0, r * 0.98, 0))
    return c.tube([(0, r * 1.86, r * 0.1), (0, r * 2.02, r * 0.1)], r * 0.2, trim, 10, 0.5)


def anchor(size=0.2, colour="#5a6478", thick=0.13):
    """An anchor lying flat, its ring away from the chef. size: half its length."""
    s, t, c = size, size * thick, Clay()
    c.tube([(0, t, s * 0.7), (0, t, -s * 0.85)], [t, t * 1.2], colour, 9, 0.5).tube([(-s * 0.42, t, s * 0.48), (s * 0.42, t, s * 0.48)], t * 0.85, colour, 8, 0.5)
    c.tube([(s * 0.17 * math.cos(a), t, s * (0.86 + 0.17 * math.sin(a))) for a in np.linspace(0, TAU, 17)], t * 0.55, colour, 7, 0.5, cap=False)
    a = np.linspace(-1.15, 1.15, 15)
    c.tube([(s * 0.78 * math.sin(q), t, s * (-0.1 - 0.78 * math.cos(q))) for q in a], [t * (0.75 + 0.5 * math.cos(q)) for q in a], colour, 9, 0.5)
    for k in (-1, 1):
        c.ball((k * s * 0.42, t, s * 0.48), t * 1.25, colour, 2, gloss=0.5)
        c.put(paddle([(0, -s * 0.16), (0, s * 0.02), (0, s * 0.26)], [s * 0.16, s * 0.15, 0.003], colour, 0.5), (k * s * 0.73, 0, -s * 0.38), yaw=k * 12)
    return c


def gulper(path, r=0.05, skin="#54406e", mouth="#d9546a", tip="#ff86b0", teeth=True):
    """A gulper eel along path (x, z): from its head, all mouth, to its glowing tail."""
    line = curve([(x, z) for x, z in path], 26)
    k = np.linspace(0, 1, 26)
    fat = r * np.interp(k, (0, 0.12, 0.3, 0.8, 1), (0.95, 0.9, 0.62, 0.26, 0.06))
    c = Clay().tube([(x, max(f, 0.006), z) for (x, z), f in zip(line, fat)], fat, skin, 10, 0.45)
    c.ball((line[-1][0], r * 0.18, line[-1][1]), r * 0.2, tip, 2, gloss=1.0)
    d = line[0] - line[2]
    yaw = math.degrees(math.atan2(d[0], d[1]))
    head, a = Clay(), np.linspace(0, TAU, 25)
    head.put(Clay().lathe([(r * 0.7, -r * 0.5), (r * 1.35, r * 0.7), (r * 1.75, r * 1.85), (r * 1.68, r * 1.95), (r * 1.2, r * 0.8), (0, r * 0.1)], [skin, skin, mix(skin, "#ffffff", 0.3), mouth, mouth], 24, gloss=0.45), pitch=62)
    for i in range(12) if teeth else ():
        b = i * TAU / 12
        p = rot(0, 62) @ np.array([r * 1.7 * math.cos(b), r * 1.92, r * 1.7 * math.sin(b)])
        head.ball(p, r * 0.13, "#fff8e4", 1, gloss=0.6)
    head.put(eyes(r * 0.34, r * 1.0), (0, r * 1.0, r * 0.35), yaw=180)
    p = head.arrays()[0]
    return c.put(head, (line[0][0], max(0.0, -float(p[..., 1].min())), line[0][1]), yaw=yaw)


def smoker(h=0.2, r=0.07, rock=ROCK, lava=LAVA, seed=0, smoke=0):
    """A hot spring in the deep: a rough chimney, fire in its mouth, dark or white smoke."""
    rnd = random.Random(seed)
    late = rnd.uniform(0, TAU)
    rough = lambda a, q, y: (q * (1 + 0.1 * math.sin(3 * a + late + 9 * y / h) + 0.07 * math.sin(7 * a + 2 * late)) if q > r * 0.4 else q, y)
    c = Clay().lathe([(r * 1.35, 0), (r * 1.0, h * 0.16), (r * 0.86, h * 0.4), (r * 0.74, h * 0.62), (r * 0.62, h * 0.86), (r * 0.6, h), (r * 0.42, h * 0.99), (r * 0.36, h * 0.93), (0, h * 0.95)],
                     [mix(rock, "#000000", 0.2), rock, mix(rock, "#8a6a5a", 0.2), rock, mix(rock, "#c98a5a", 0.35), mix(rock, "#c98a5a", 0.5), lava, mix(lava, "#fff0a0", 0.5)], 21, gloss=0.25, wobble=rough)
    for i in range(3):
        a = late + i * 2.1
        c.tube([(r * q * math.cos(a), h * y, r * q * math.sin(a)) for q, y in ((0.5, 1.0), (0.68, 0.94), (0.8, 0.72), (0.92, 0.5 - 0.1 * i))], [r * 0.11, r * 0.12, r * 0.1, r * 0.13], lava, 6, 0.8)
    for i in range(smoke):
        c.ball((r * 0.3 * math.sin(2 * i + late), h * 1.08 + r * 0.62 * i, r * 0.2 * math.cos(i)), r * (0.42 + 0.13 * i), "#f4ece0", 2, 0.06, i)
    return c


def sperm_whale(size=0.2, skin="#6a4636", belly="#e8cfae", tooth="#fff8e4"):
    """A sperm whale that swims to the left, leaning so that one sees its square head. size: half its length."""
    s, c = size, Clay()
    c.ball((-s * 0.48, s * 0.36, 0), (s * 0.54, s * 0.36, s * 0.34), skin, 3, box=0.62, gloss=0.5)
    c.tube(curve([(-s * 0.2, s * 0.36, 0), (s * 0.3, s * 0.36, 0), (s * 0.7, s * 0.4, 0), (s * 1.0, s * 0.55, 0)], 12), np.linspace(s * 0.35, s * 0.08, 12) + s * 0.03 * np.sin(np.linspace(0, math.pi, 12)), skin, 14, 0.5)
    c.ball((-s * 0.5, s * 0.1, -s * 0.03), (s * 0.42, s * 0.08, s * 0.15), belly, 2, gloss=0.4)
    for i in range(7):
        c.ball((-s * (0.86 - 0.11 * i), s * 0.17, -s * 0.17), (s * 0.025, s * 0.045, s * 0.025), tooth, 1, gloss=0.6)
    c.put(paddle([(0, 0), (s * 0.1, -s * 0.2), (s * 0.26, -s * 0.36)], [s * 0.14, s * 0.13, s * 0.02], skin), (-s * 0.02, s * 0.1, -s * 0.24))
    c.put(fluke(s * 0.42, skin), (s * 0.98, s * 0.55, 0), yaw=90, roll=0, pitch=-22)
    return c.put(reef._eye(s * 0.075), (-s * 0.16, s * 0.36, -s * 0.3), pitch=-55)


def brittle(r=0.2, disc="#d98a3a", arm="#f0b060", band="#a8521c", arms=5, thick=0.026):
    """A brittle star: a small disc and long thin arms that wind."""
    c = Clay()
    for i in range(arms):
        a = math.pi / 2 + i * TAU / arms
        pts = [(r * q * math.cos(a + 0.35 * math.sin(4.5 * q)), thick * 0.9, r * q * math.sin(a + 0.35 * math.sin(4.5 * q))) for q in np.linspace(0.15, 1, 17)]
        c.tube(pts, np.linspace(thick, thick * 0.3, 17), [band if j % 3 == 2 else arm for j in range(17)], 7, 0.4)
    return c.ball((0, thick, 0), (r * 0.3, thick * 1.5, r * 0.3), disc, 3, gloss=0.45)


def deep_fish(size=0.2, high=0.42, skin="#5a6a86", fins="#8fa6c0", belly=None, teeth=0, lights=0, eye=0.13, mouth="#5a1c2c", glow=GLOW, tail=1.0):
    """A fish lying on its side, its head to the left: with teeth a fangtooth, with lights a lanternfish. size: half its length, high: half its height as a share of that."""
    s, h, c = size, size * high, Clay()
    belly = belly or mix(skin, "#ffffff", 0.45)
    c.put(paddle([(s * 0.5, 0), (s * 0.78, h * 0.5 * tail), (s * 1.0, h * 1.05 * tail)], [h * 0.22, h * 0.26, 0.003], fins), (0, s * 0.06, 0)).put(paddle([(s * 0.5, 0), (s * 0.78, -h * 0.5 * tail), (s * 1.0, -h * 1.05 * tail)], [h * 0.22, h * 0.26, 0.003], fins), (0, s * 0.06, 0))
    for k, x0 in ((1, -0.1), (-1, 0.05)):
        c.put(paddle([(s * x0, k * h * 0.7), (s * (x0 + 0.22), k * h * 1.18), (s * (x0 + 0.5), k * h * 1.1)], [h * 0.3, h * 0.24, 0.003], fins), (0, s * 0.05, 0))
    c.ball((-s * 0.12, s * 0.16, 0), (s * 0.74, s * 0.17, h), skin, 3, 0.015, 1, gloss=0.6).ball((-s * 0.1, s * 0.13, -h * 0.34), (s * 0.66, s * 0.155, h * 0.64), belly, 3, gloss=0.55)
    c.put(paddle([(0, 0), (s * 0.18, -s * 0.05), (s * 0.34, -s * 0.12)], [h * 0.13, h * 0.2, 0.003], fins), (-s * 0.1, s * 0.27, -h * 0.05))
    if teeth:
        c.ball((-s * 0.7, s * 0.2, -h * 0.12), (s * 0.24, s * 0.1, h * 0.3), mouth, 2, gloss=0.4)
        for i in range(teeth):
            x = -s * (0.9 - 0.36 * i / max(1, teeth - 1))
            for k in (-1, 1):
                c.tube([(x, s * 0.27, -h * 0.12 + k * h * 0.32), (x - s * 0.02, s * 0.3, -h * 0.12 + k * h * 0.04)], [s * 0.032, s * 0.004], "#fff8e4", 5, 0.6)
    else:
        c.tube([(-s * 0.84, s * 0.2, -h * 0.05), (-s * 0.7, s * 0.29, -h * 0.2), (-s * 0.56, s * 0.31, -h * 0.18)], s * 0.018, mix(skin, "#000000", 0.5), 5)
    for i in range(lights):
        t = i / max(1, lights - 1)
        c.ball((-s * 0.5 + s * 0.95 * t, s * (0.29 - 0.1 * t), -h * (0.52 - 0.3 * t)), s * 0.042, glow, 2, gloss=1.0)
    return c.put(reef._eye(s * eye), (-s * 0.5, s * 0.2, h * 0.34), pitch=-20)


def feather(length=0.3, width=0.13, rib="#f2c03a", barb="#f7d866", n=13):
    """A sea pen lying along z, like a quill."""
    c = Clay().tube([(0, 0.014, -length * 0.5), (0, 0.022, 0), (0, 0.014, length * 0.5)], [0.02, 0.016, 0.004], rib, 7, 0.4)
    for i in range(n):
        t = (i + 0.5) / n
        w = width * math.sin(math.pi * (0.12 + 0.82 * t)) ** 0.7
        for k in (-1, 1):
            z = length * (-0.22 + 0.68 * t)
            c.tube([(0, 0.018, z), (k * w * 0.6, 0.026, z + w * 0.3), (k * w, 0.012, z + w * 0.75)], [0.008, 0.013, 0.005], barb if i % 2 else mix(barb, "#ffffff", 0.25), 6, 0.45)
    return c


def spider(r=0.07, body="#f0b83c", leg="#4c9a34", long=0.24, legs=8):
    """A sea spider: hardly a body, very long legs."""
    c = Clay()
    for i in range(legs):
        a = math.radians(20 + 140 * (i // 2) / (legs / 2 - 1))
        k = 1 if i % 2 else -1
        x, z = k * math.sin(a), math.cos(a)
        c.tube(curve([(x * r * 0.6, r * 0.6, z * r * 0.6), (x * long * 0.55, r * 1.6, z * long * 0.55), (x * long, 0.006, z * long)], 9), np.linspace(0.013, 0.007, 9), leg, 6, 0.5)
    return c.ball((0, r * 0.7, 0), (r * 0.72, r * 0.5, r * 1.1), body, 3, 0.05, 2, gloss=0.4).put(eyes(r * 0.24, r * 0.7), (0, r * 0.85, -r * 0.72))


def sea_pig(size=0.15, skin="#f2b5b0", leg=None):
    """A sea pig: a plump sea cucumber that walks on fat legs. It walks to the chef. size: half its length."""
    s, c, leg = size, Clay(), leg or mix(skin, "#ffffff", 0.25)
    for i in range(5):
        for k in (-1, 1):
            z = s * (0.68 - 0.34 * i)
            c.tube([(k * s * 0.36, s * 0.36, z), (k * s * 0.62, s * 0.24, z), (k * s * 0.7, 0.0, z)], [s * 0.13, s * 0.12, s * 0.1], leg, 8, 0.45)
    c.ball((0, s * 0.52, 0), (s * 0.52, s * 0.42, s), skin, 3, 0.03, 4, gloss=0.5)
    for k in (-1, 1):
        for z, up in ((-0.45, 0.5), (0.35, 0.55)):
            c.tube([(k * s * 0.22, s * 0.84, z * s), (k * s * 0.36, s * (0.95 + up * 0.4), z * s + s * 0.1), (k * s * 0.42, s * (1.0 + up), z * s + s * 0.22)], [s * 0.08, s * 0.065, s * 0.03], leg, 6, 0.45)
    for i in range(7):
        a = math.radians(-60 + 20 * i)
        c.ball((s * 0.3 * math.sin(a), s * 0.3, -s * (0.86 + 0.14 * math.cos(a))), s * 0.09, leg, 1, gloss=0.4)
    return c.put(eyes(s * 0.11, s * 0.34), (0, s * 0.62, -s * 0.84))


def lattice(h=0.26, r=0.07, colour="#f2d79a", hole="#c9903c", n=10, rows=8):
    """A glass sponge: a woven basket like a vase, lying away from the chef or standing."""
    c = Clay().lathe([(r * 0.5, 0), (r * 0.72, h * 0.2), (r * 0.98, h * 0.6), (r, h * 0.9), (r * 0.8, h * 0.98), (0, h * 0.9)], [hole, hole, hole, colour, hole], 18, gloss=0.3)
    at = lambda a, t: ((np.interp(t, (0, 0.2, 0.6, 1), (0.52, 0.75, 1.02, 1.04)) * r) * math.cos(a), h * 0.94 * t, (np.interp(t, (0, 0.2, 0.6, 1), (0.52, 0.75, 1.02, 1.04)) * r) * math.sin(a))
    for i in range(n):
        for k in (-1, 1):
            c.tube([at(i * TAU / n + k * 1.7 * t, t) for t in np.linspace(0, 1, 9)], r * 0.075, colour, 5, 0.5, cap=False)
    return c.tube([at(a, 1.0) for a in np.linspace(0, TAU, 21)], r * 0.13, mix(colour, "#ffffff", 0.3), 6, 0.5, cap=False)


# ---- what stays in pieces in a mixing bowl, what is fried for a plate, what lies on a plate until the dish is whole
def salami(r=0.04, h=0.01, colour="#c23a2c"):
    """A slice of pepperoni."""
    c = Clay().lathe([(r * 0.94, 0), (r, h * 0.6), (r * 0.92, h), (0, h * 0.8)], [mix(colour, "#5a1410", 0.4), mix(colour, "#5a1410", 0.25), colour], 14, gloss=0.7)
    for x, _, z, _ in scatter(5, r * 0.65, 4):
        c.ball((x, h * 0.95, z), (r * 0.12, r * 0.04, r * 0.12), "#f0a890", 0)
    return c


def leek(r=0.03, h=0.014):
    """A ring of leek."""
    return Clay().slice((0, 0, 0), r, h, [(0.3, "#f6f8d4"), (0.55, "#dcefa0"), (0.75, "#f0f6c4"), (1, "#7fbf4a")], 12, rim="#5da33a", gloss=0.35)


some = lambda n, r, seed, make: lay(Clay(), *[(make(), x, z, yaw, 0.004 * (i % 3)) for i, (x, _, z, yaw) in enumerate(scatter(n, r, seed))])
inside.BITS.update(Tomato=lambda: some(5, 0.19, 3, lambda: tomato(0.06)), Pepperoni=lambda: some(6, 0.21, 5, lambda: salami(0.05)), Leek=lambda: some(10, 0.24, 7, lambda: leek(0.034)))
inside.BASE.update(Tomato=("#f0a070", 0.6))
PIECES.setdefault("Cheese", lambda: lay(Clay(), (cheese(0.11), -0.05, 0.02, 20), (cheese(0.09), 0.07, 0.0, -30)))

DOUGH, BROWN, GOLD, CREAM, CHOC, BERRY, JUICY = "#e2a552", "#b8702a", "#f4c65c", "#fff1d2", "#4a2616", "#c3142d", "#e8442c"


def _loaf(size, colour=DOUGH, n=0, seed=1):
    """A baked body of half axes size, lighter below its brown top; n cuts across it."""
    x, y, z = size
    c = Clay().ball((0, y * 0.8, 0), size, colour, 3, 0.02, seed, 0.85, gloss=0.35).ball((0, y * 0.92, 0), (x * 0.93, y * 0.95, z * 0.9), mix(colour, BROWN, 0.55), 3, 0.02, seed, 0.85, gloss=0.4)
    for i in range(n):
        c.ball((x * 1.5 * ((i + 0.5) / n - 0.5), y * 1.82, 0), (x * 0.05, y * 0.09, z * 0.5), CREAM, 1, yaw=28)
    return c


def _flat_star(r, arms, slim, h, colours, turn=0.0, n=80):
    """A star of dough: colours for its foot, its side, its rim and its top."""
    a = np.arange(n) * TAU / n
    q = r * (slim + (1 - slim) * (0.5 + 0.5 * np.cos(arms * (a - math.pi / 2 - turn))) ** 1.2)
    return reef._dough_rows(np.stack([q * np.cos(a), q * np.sin(a)], 1), (0, 0), [(0.04, 0), (0, h * 0.4), (0.05, h * 0.85), (0.2, h), (0.24, h * 0.82), (1, h * 0.8)], colours)


# ---- 1 from the oven
def sun_star_pizza():
    c = _flat_star(0.3, 10, 0.68, 0.05, [BROWN, DOUGH, GOLD, "#d8391f", "#d8391f"])
    c.put(melted(0.13, "#ffd257", 2), (0, 0.042, 0))
    for m, x, z, yaw, up in round_(10, 0.2, lambda i: melted(0.03, "#ffd257", i), 0, 360, 0.042):
        c.put(m, (x, up, z), yaw=yaw)
    for m, x, z, yaw, up in round_(5, 0.105, lambda i: tomato(0.048), 36, 360, 0.054):
        c.put(m, (x, up, z), yaw=yaw)
    return _fit(c.put(eyes(0.026, 0.07), (0, 0.06, 0.01)).put(smile(0.05, thick=0.005), (0, 0.062, -0.035)))


def isopod_bread():
    c = isopod(0.25, "#e2a552", BROWN, "#c98238", 7)
    for i in range(6):  # a slice of pepperoni on every plate, cheese that ran out between them
        z = 0.25 * (0.6 - 1.36 * i / 6)
        for x in (-0.062, 0.062) if 0 < i < 5 else (0,):
            c.put(salami(0.036), (x, 0.0325 + 0.25 * (0.3 + 0.08 * math.sin(math.pi * i / 6)) - 0.013 * (x != 0), z), roll=-x * 300)
        c.tube([(-0.13, 0.055, z - 0.021), (-0.08, 0.1, z - 0.021), (0, 0.118, z - 0.021), (0.08, 0.1, z - 0.021), (0.13, 0.055, z - 0.021)], 0.009, "#ffd257", 5, 0.8)
    return _fit(c)


def volcano_calzone():
    c = Clay().put(smoker(0.21, 0.2, "#d99a48", "#e63a1c", 3))
    for i, (x, _, z, yaw) in enumerate(ring(6, 0.2, start=20)):
        c.put(salami(0.045), (x * (1 - 0.1 * (i % 2)), 0.05 + 0.03 * (i % 2), z * (1 - 0.1 * (i % 2))), yaw=yaw, pitch=62)
    c.lathe([(0.125, 0.19), (0.13, 0.205), (0.1, 0.212), (0, 0.206)], ["#e2a552", "#f0b858", "#ea4322"], 20, gloss=0.8)
    for a, y in ((200, 0.05), (262, 0.02), (318, 0.07)):
        b = math.radians(a)
        c.tube([(q * math.cos(b), h, q * math.sin(b)) for q, h in ((0.1, 0.212), (0.135, 0.18), (0.165, 0.12), (0.2, y))], [0.022, 0.024, 0.024, 0.03], "#ffd257", 7, 0.8)
    return _fit(c.put(tomato(0.05), (0.0, 0.212, 0.0)))


def submarine_loaf():
    c = submarine(0.28, "#f0b43c", "#b8702a", "#fff1c2", 3)
    for k in (-0.62, -0.32, 0.0, 0.3):
        c.ball((k * 0.28 + 0.03, 0.232, 0.03), (0.012, 0.006, 0.05), CREAM, 1, yaw=28)
    return _fit(lay(Clay(), (melted(0.2, "#ffd257", 1), 0, 0), (c, 0, 0, 14, 0.008)))


def torpedo_rolls():
    def one(i):
        c = _loaf((0.17, 0.05, 0.05), DOUGH, 3, i).ball((-0.165, 0.042, 0), (0.03, 0.04, 0.04), "#c23a2c", 2, gloss=0.7)
        for a in (0, 90, 180, 270):
            c.put(Clay().ball((0.04, 0, 0), (0.035, 0.007, 0.022), BROWN, 1, box=0.6), (0.14, 0.042, 0), pitch=a, yaw=0, roll=0) if a % 180 else c.ball((0.175, 0.042 + (a - 90) / 90 * 0.04, 0), (0.028, 0.026, 0.007), BROWN, 1, box=0.6)
        return c.put(salami(0.03), (-0.02, 0.087, 0), roll=0)
    return _fit(lay(Clay(), (one(1), 0.02, -0.12, 6), (one(2), -0.03, 0.0, 4), (one(3), 0.03, 0.12, 6), (one(4), 0.0, -0.05, 10, 0.075)))


def black_smoker_cake():
    c = Clay().put(patty(0.27, 0.03, CHOC, 1, "#7a4a2c", 0.2))
    for h, r, x, z, seed in ((0.24, 0.075, 0.02, 0.07, 1), (0.17, 0.06, -0.13, 0.02, 2), (0.13, 0.055, 0.14, -0.04, 3), (0.08, 0.045, -0.03, -0.12, 4)):
        c.put(smoker(h, r, "#5a2f1c", "#ff8a1c", seed, 2 if h > 0.12 else 0), (x, 0.03, z))
    return _fit(c)


def sperm_whale_cake():
    c = Clay().put(sperm_whale(0.27, "#5b3120", CREAM), yaw=16)
    for x, up in ((-0.05, 0.02), (0.0, 0.05), (0.045, 0.02)):  # it blows milk
        c.put(swirl(0.032), (-0.21 + x, 0.2 + up, 0.055))
    return _fit(lay(Clay(), (patty(0.25, 0.012, "#fff6e6", 3, "#ffffff"), 0, 0), (c, 0, 0, 0, 0.012)))


def vampire_squid_cake():
    c, r = Clay(), 0.15
    for i in range(8):  # its cloak: arms with skin between them
        a = 22.5 + 45 * i
        c.put(tentacle(0.17, 0.03, "#5a1a22", 0.5, 1 if i % 2 else -1, "#ff9aa5"), (0.1 * math.sin(math.radians(a)), 0.0, 0.1 * math.cos(math.radians(a))), yaw=a)
    c.lathe([(0.235, 0.0), (0.225, 0.03), (0.16, 0.08), (0.1, 0.13)], ["#7a1a28", "#8f2030", "#8f2030"], 32, gloss=0.6, wobble=lambda a, q, y: (q * (1 + 0.1 * math.cos(8 * a) * (y < 0.06)), y))
    c.ball((0, 0.17, 0.03), (r * 0.82, r * 0.78, r * 0.86), CHOC, 3, gloss=0.6)
    for k in (-1, 1):
        c.ball((k * 0.13, 0.24, 0.06), (0.055, 0.014, 0.032), "#8f2030", 2, roll=k * 34)
        c.ball((k * 0.052, 0.2, -0.085), 0.034, "#7fd8ff", 2, gloss=1.0).ball((k * 0.052, 0.208, -0.114), 0.015, "#14283a", 2, gloss=1.0)
    return _fit(c.put(cherry(0.032, 2), (0, 0.27, 0.03)))


def diving_helmet_pie():
    c = helmet(0.16, "#e8b04e", "#fff0b8", BROWN)
    on_dome(c, 0.158, [(apple_slices(3, 0.05, 0.03), 0, 32)], (0, 0.157, 0))
    return _fit(c)


def lantern_pie():
    fruit = [(Clay().ball((0, 0.016, 0), 0.03, BERRY, 2, gloss=1.0) if i % 2 else apple_slices(2, 0.045, 0.026), 0.115 * math.sin(i), 0.115 * math.cos(i), 57 * i, 0.0) for i in range(6)]
    c = pie("#ffb52e", *fruit, r=0.2, lattice=True)
    for a in range(0, 360, 60):
        b = math.radians(a)
        c.tube([(0.2 * math.cos(b), 0.075, 0.2 * math.sin(b)), (0.19 * math.cos(b), 0.13, 0.19 * math.sin(b)), (0.1 * math.cos(b), 0.2, 0.1 * math.sin(b)), (0, 0.225, 0)], 0.012, BROWN, 6, 0.4)
    return _fit(c.lathe([(0.045, 0.21), (0.04, 0.235), (0, 0.245)], BROWN, 12).tube([(0.045 * math.cos(a), 0.275 + 0.04 * math.sin(a), 0) for a in np.linspace(0, TAU, 15)], 0.009, GOLD, 6, 0.6, cap=False))


def tubeworm_tarts():
    c = Clay().put(patty(0.2, 0.03, BROWN, 4, "#8a4a1c"))
    for i, (x, _, z, _) in enumerate(scatter(8, 0.13, 3)):
        c.put(tubeworm(0.11 + 0.075 * ((z + 0.13) / 0.26) + 0.02 * (i % 2), 0.031, "#f2cf8e", BERRY, i, x * 1.2), (x, 0.02, z))
    return _fit(c)


def dumbo_muffins():
    def one(skin, i):
        c = Clay().lathe([(0.055, 0), (0.078, 0.07), (0.08, 0.074)], ["#e8a0b4", "#e8a0b4"], 20, gloss=0.3, wobble=lambda a, q, y: (q * (1 + 0.05 * math.cos(12 * a)), y))
        c.put(dumbo(0.075, skin, None, "#fff1e6", 5), (0, 0.055, 0))
        return c.put(cherry(0.022, 1), (0, 0.185, 0.01))
    return _fit(lay(Clay(), (one("#f6a8b8", 0), -0.12, -0.06, 14), (one("#ffd9b0", 1), 0.12, -0.05, -14), (one("#f28a9a", 2), 0.0, 0.12)))


def porthole_tart():
    c = porthole(0.24, BROWN, "#fff0bc", 12, 0.13)
    for i in range(3):  # waves of apple
        c.put(apple_slices(5, 0.055, 0.052, ("#e8402c", "#8cc63f")[i % 2]), (0.012 * (-1) ** i, 0.045, 0.085 - 0.085 * i))
    return _fit(c)


def gulper_strudel():
    c = gulper([(-0.14, -0.1), (0.02, -0.17), (0.18, -0.08), (0.16, 0.08), (0.0, 0.12), (-0.12, 0.2), (0.02, 0.27), (0.16, 0.25)], 0.062, DOUGH, "#ffd257", GOLD)
    for i, (x, z, yaw) in enumerate(((0.1, -0.15, 20), (0.185, 0.0, 80), (0.08, 0.115, 165))):
        c.ball((x, 0.09, z), (0.03, 0.008, 0.012), CREAM, 1, yaw=yaw + 40)
    return _fit(c.put(apple_slices(4, 0.05, 0.03), (-0.2, 0.05, -0.12), yaw=60))


def sea_mine_cake():
    c = mine(0.15, "#5b3120", "#3a1a10", BERRY)
    c.put(reef._glaze_poured((0.152, 0.152, 0.152), reef._glaze_drips(48, (-90, 26, 16), (-30, 18, 14), (-150, 20, 14), (60, 20, 20), (140, 24, 20)), "#fff3e0"), (0, 0.15, 0))
    return _fit(on_dome(c, 0.158, [(eyes(0.026, 0.075), 0, 30)], (0, 0.15, 0)))


def anchor_biscuits():
    one = lambda i: anchor(0.16, ("#5b3120", "#e2a552")[i], 0.15)
    return _fit(lay(Clay(), (one(1), -0.1, 0.03, -18), (one(0), 0.1, -0.01, 16, 0.02), (apple_slices(4, 0.06, 0.032, "#e8402c"), 0.0, -0.19, 0), (chocolate(3, 0.028), 0.0, 0.2)))


# ---- 2 from the pot. Each shows its broth, and an animal that looks out of it
_nest = lambda *parts, broth, seed=1, trim="#2b3f7a", noodle="#ffe9b0", body="#33406a": soup(broth, (noodles(0.2, 0.05, noodle, 9, seed), 0, 0.01), *parts, trim=trim, body=body)  # night-blue bowls
_broth = lambda broth, *parts, trim="#2b3f7a", body="#33406a": soup(broth, *parts, trim=trim, body=body)
_greens = lambda *at: [(bok_choy(0.13), 0.7 * x, 0.7 * z, yaw, 0.012) for x, z, yaw in at]


def anglerfish_ramen():
    return _nest((angler(0.088, "#f3a58a", "#ffe0d0", "#ffe37a"), 0.03, 0.0, 0, 0.012), *_greens((-0.16, 0.03, -60), (0.17, 0.08, 50)), (fish_fillet("#f7d9b8", 0.07, 0.04, 2), -0.12, -0.13, 30, 0.02), broth="#d98a3a", seed=3)


def kraken_ramen():
    arms = [(Clay().put(tentacle(0.17, 0.026, "#a8432c", 1.0, k, "#f3b59a", 0.13)), x, z, yaw, 0.0) for x, z, yaw, k in ((-0.13, 0.05, -40, -1), (0.14, 0.06, 40, 1), (-0.04, 0.13, -12, -1), (0.07, 0.14, 18, 1), (-0.17, -0.07, -95, 1), (0.17, -0.06, 95, -1))]
    return _nest(*arms, (Clay().ball((0, 0.04, 0), (0.08, 0.075, 0.075), "#a8432c", 3, 0.03, 1, gloss=0.5), 0, 0.02), (boiled_egg(0.05), -0.045, -0.09, 0, 0.03), (boiled_egg(0.05), 0.055, -0.09, 0, 0.03), broth="#8a4a26", seed=5)


def jellyfish_ramen():
    def one(r):
        c = Clay().ball((0, r * 0.35, 0), (r, r * 0.7, r), "#c98a5a", 3, 0.02, 1, gloss=0.6, spots=("#f0d0a4", 0.1))
        for i in range(5):
            c.tube([((i - 2) * r * 0.38 + 0.008 * math.sin(6 * t + i), 0.012, -r * (0.6 + 1.7 * t)) for t in np.linspace(0, 1, 8)], np.linspace(0.011, 0.005, 8), "#fbe3bb", 5, 0.4)
        return c.put(eyes(r * 0.22, r * 0.75), (0, r * 0.75, -r * 0.55))
    return _nest((one(0.075), -0.08, 0.05, 8, 0.03), (one(0.06), 0.1, 0.09, -8, 0.03), (one(0.052), 0.07, -0.04, -4, 0.04), (shredded(12, 0.07, "#fbe3bb", 3, 0.012, 0.09), -0.13, -0.09, 0, 0.02), broth="#e2b45a", seed=7)


def glow_forest_noodles():
    caps = [(Clay().tube([(0, 0, 0), (0.004, h, 0)], [r * 0.3, r * 0.22], "#f6ecd2", 7).ball((0, h, 0), (r, r * 0.55, r), "#7ae0c0", 2, gloss=0.8, spots=("#e8fff4", 0.25)), x, z, 0, 0.02) for x, z, h, r in ((-0.09, 0.08, 0.14, 0.05), (0.0, 0.11, 0.18, 0.055), (0.09, 0.06, 0.12, 0.045), (-0.02, 0.0, 0.08, 0.035), (0.05, -0.04, 0.06, 0.03))]
    return _nest(*caps, *_greens((-0.15, -0.03, -100), (0.16, -0.03, 100)), (mushroom(0.05), -0.05, -0.13, 10, 0.03), (mushroom(0.05), 0.05, -0.14, -20, 0.03), broth="#3f8f86", seed=9, noodle="#fff6cf")


def barreleye_noodles():
    c = deep_fish(0.2, 0.42, "#c9b48a", "#e8d6b0", eye=0.01)
    c.ball((-0.12, 0.05, -0.01), (0.075, 0.045, 0.06), "#fff7dc", 2, gloss=1.0)
    return _nest((c, 0.02, 0.03, 6, 0.03), (boiled_egg(0.045), -0.14, 0.05, 0, 0.075), (boiled_egg(0.045), -0.085, -0.01, 0, 0.08), (scallion(10, 0.2, 3), 0, 0, 0, 0.05), broth="#e0a83a", seed=11)


def submarine_ramen():
    return _nest((submarine(0.15, "#b85c3c", "#6e2c1c", "#ffe7b0"), 0.0, 0.02, 10, 0.02), *_greens((-0.13, 0.11, -30), (0.14, 0.11, 30), (0.14, -0.1, 130)), broth="#9a5a2c", seed=13)


def black_smoker_chili():
    c = _broth("#a8321c", (smoker(0.17, 0.085, "#5e2a1c", "#ff8a1c", 2, 3), -0.01, 0.05), (smoker(0.09, 0.055, "#6e3422", "#ff8a1c", 5, 1), 0.14, 0.0), (beans(38, 0.24, 5, "#ffc72e", 0.02), 0, 0), (stew_bits(5, 0.2, "#8a4028", 6, 0.035), 0, -0.02))
    return c


def sea_mine_stew():
    ball = lambda r: mine(r, "#8a4a30", "#5a2a1a", "#ffc72e")
    return _broth("#b9702c", (ball(0.07), -0.09, 0.05, 10, 0.01), (ball(0.06), 0.1, 0.07, 40, 0.01), (ball(0.052), 0.03, -0.08, 0, 0.01), (beans(22, 0.24, 8, "#ffc72e", 0.02), 0, 0), (mushroom(0.055), -0.14, -0.1, 30, 0.01), (mushroom(0.05), 0.17, -0.07, -40, 0.01))


def brittle_star_stew():
    return _broth("#e8cf7a", (brittle(0.24, "#f6dca8", "#fbe7c2", "#d9a860", thick=0.024), 0, -0.01, 0, 0.012), (beans(24, 0.24, 2, "#ffb52e", 0.02), 0, 0), *_greens((-0.16, -0.12, -140), (0.16, -0.12, 140), (0.0, 0.13, 0)))


def gulper_hotpot():
    ell = gulper([(-0.1, -0.13), (0.04, -0.16), (0.16, -0.08), (0.17, 0.06), (0.06, 0.16), (-0.08, 0.15), (-0.13, 0.05), (-0.05, 0.0)], 0.042, "#f0b090", "#e8583c", "#ffd9c0")
    return _broth("#cf7a34", (ell, 0.01, 0.0, 0, 0.004), (mushroom(0.05), 0.05, -0.06, 20, 0.01), (mushroom(0.045), 0.08, 0.05, -60, 0.01), *_greens((-0.17, 0.1, -40)))


def periscope_soup():
    c = Clay().tube([(0, 0, 0), (0, 0.15, 0), (0.0, 0.18, -0.012), (0.0, 0.188, -0.065)], [0.028, 0.028, 0.032, 0.036], "#c98a5a", 12, 0.5).lathe([(0.04, 0.1), (0.042, 0.112), (0.04, 0.124)], "#8a5230", 12)
    c.ball((0, 0.188, -0.07), (0.031, 0.031, 0.012), GLOW, 2, gloss=1.0).ball((0.01, 0.2, -0.08), 0.008, "#ffffff", 1)
    rings = Clay()
    for r in (0.07, 0.115, 0.165):
        rings.tube([(r * math.cos(a), 0.004, r * math.sin(a)) for a in np.linspace(0, TAU, 33)], 0.004, "#fff3cf", 5, 0.8, cap=False)
    return _broth("#e6c06a", (rings, 0, 0.02), (c, 0, 0.02), (mushroom(0.06), -0.15, -0.09, 20, 0.004), (mushroom(0.055), 0.17, 0.09, 200, 0.004), (chicken_bits(5, 0.05, "#f3d3a0", 3), 0.12, -0.13), (chicken_bits(4, 0.04, "#f3d3a0", 6), -0.15, 0.12), (herbs(3, 0.08, 1), -0.03, -0.17))


def fangtooth_stew():
    return _broth("#c8502c", (deep_fish(0.19, 0.6, "#8fa0b0", "#5a6a7c", teeth=6, eye=0.12), 0.02, 0.02, 0, 0.008), (beans(30, 0.24, 4, "#ffc72e", 0.02), 0, 0), (herbs(3, 0.07, 3), 0.17, -0.12, 60))


def isopod_hotpot():
    return _broth("#b0642c", (isopod(0.16, "#b86a50", "#6e2c1c", "#8a4028", 6), 0.0, 0.02, 24, 0.0), (mushroom(0.055), -0.17, -0.02, 60, 0.006), (mushroom(0.05), 0.16, -0.1, -30, 0.006), *_greens((-0.1, 0.14, -30), (0.17, 0.1, 60)))


def white_squid_soup():
    return _broth("#7fae5a", (squid(0.15, "#fff0d8", "#f0c9a0", 8), 0.0, -0.01, 18, 0.0), (boiled_egg(0.055), -0.16, 0.05, 0, 0.0), (boiled_egg(0.05), 0.16, -0.09, 30, 0.0), *_greens((-0.12, -0.14, 200), (0.16, 0.09, 70)))


def hatchetfish_soup():
    fishy = lambda s, k: deep_fish(s, 0.72, "#dfe8f0", "#a9c4d3", "#ffffff", lights=5, eye=0.17, glow="#5fd0ff", tail=0.6)
    drops = [(Clay().ball((0, 0.006, 0), (0.05, 0.008, 0.02), "#fff0a8", 2, 0.1, i), x, z, yaw) for i, (x, _, z, yaw) in enumerate(scatter(9, 0.22, 8))]
    return _broth("#f0b838", *drops, (fishy(0.13, 0), -0.05, 0.08, 8, 0.004), (fishy(0.11, 1), 0.09, -0.06, -6, 0.004), (scallion(8, 0.22, 2), 0, 0, 0, 0.002))


def captain_nemos_hotpot():
    flag = Clay().tube([(0, 0, 0), (0, 0.17, 0)], 0.007, "#d9b070", 6).grid([[(0.0, 0.17 - 0.07 * v, 0), (0.05, 0.172 - 0.07 * v, 0.008), (0.1, 0.165 - 0.07 * v, -0.004)] for v in (0, 1)], "#e8402c", normals=np.tile((0.0, 0.3, -1.0), (2, 3, 1)))
    flag.grid([[(0.0, 0.17 - 0.07 * v, 0.002), (0.05, 0.172 - 0.07 * v, 0.01), (0.1, 0.165 - 0.07 * v, -0.002)] for v in (0, 1)], "#b82c1c", normals=np.tile((0.0, 0.3, 1.0), (2, 3, 1)))
    return _nest((meat_slices(4, "#a8553d", "#dd9a80", 0.075, 0.045), -0.1, 0.08, 20, 0.03), (salmon(0.15, 0.075), 0.12, 0.05, -50, 0.035), (shredded(14, 0.07, "#fbe3bb", 9, 0.013, 0.09), 0.02, -0.12, 0, 0.03), (porthole(0.055, "#d9a63c", GLOW), 0.0, 0.0, 0, 0.07), (flag, -0.02, 0.12, 0, 0.03), broth="#a8662c", seed=15)


# ---- 3 from the fryer, with something fresh
_bed = lambda seed=0, n=7, size=0.2: lettuce(n, size, seed, spread=360)  # a sea-floor of leaves
CRISP, CRISP2 = "#e6a043", "#c9782a"


def _ringed(n, r, make, start=0.0):
    return [(make(), x, z, yaw, 0.004 * (i % 2)) for i, (x, _, z, yaw) in enumerate(ring(n, r, start=start))]


def fangtooth_in_weeds():
    return _fit(lay(Clay(), (_bed(3), 0, 0), (deep_fish(0.24, 0.55, CRISP, "#f0c070", "#f4cf8a", teeth=7, eye=0.12, mouth="#7a2a1a"), 0.01, 0.0, 6, 0.03), (herbs(4, 0.1, 2), 0.18, -0.16, 60, 0.03)))


def anglerfish_platter():
    return _fit(lay(Clay(), (_bed(5), 0, 0), *_ringed(6, 0.2, lambda: tomato(0.055), 200)[:4], (angler(0.115, CRISP, "#f6d296", "#ff4a2c", "#8a2418"), 0.0, 0.04, 0, 0.03)))


def krill_swarm():
    c = Clay().put(_bed(8, 8, 0.23))
    for i, (x, _, z, _) in enumerate(scatter(8, 0.2, 2)):
        c.put(prawn("#e8953c", 1.15), (x, 0.045 + 0.01 * (i % 2), z), yaw=200 + 12 * (i % 3), pitch=-10)
        c.ball((x + 0.02, 0.1, z - 0.045), 0.009, "#20202a", 1, gloss=1.0)
    return _fit(c)


def vent_shrimp_salad():
    c = lay(Clay(), *_ringed(9, 0.23, lambda: cucumber(0.055)), *_ringed(6, 0.13, lambda: tomato(0.055), 20))
    c.put(smoker(0.12, 0.07, "#4c8a3a", "#ff4a2c", 1), (0, 0.01, 0.0))
    for i, (x, _, z, yaw) in enumerate(ring(6, 0.125, start=30)):
        c.put(prawn("#e8953c", 1.2), (x, 0.045, z), yaw=yaw + 80, pitch=-16)
    return _fit(c)


def diver_nuggets():
    one = lambda i: helmet(0.075, ("#e6a043", "#d98f34", "#efb45a")[i % 3], "#fff0a0", "#a85f1e")
    return _fit(lay(Clay(), *[(pineapple(0.1, 0.022), x, z) for x, z in ((-0.13, -0.08), (0.13, -0.08), (0.0, 0.13))], (one(0), -0.13, -0.08, 12, 0.02), (one(1), 0.13, -0.08, -12, 0.02), (one(2), 0.0, 0.13, 0, 0.02), (pineapple_bits(6, 0.05, 2), 0.0, -0.02)))


def treasure_chest_chicken():
    c = Clay().ball((0, 0.06, 0.02), (0.17, 0.06, 0.1), CRISP2, 3, 0.02, 1, 0.45, gloss=0.35)
    c.put(Clay().ball((0, 0.045, 0), (0.17, 0.055, 0.1), CRISP, 3, 0.02, 2, 0.5, gloss=0.4), (0, 0.15, 0.1), pitch=-38)
    for x in (-0.12, 0.0, 0.12):
        c.ball((x, 0.06, 0.02), (0.014, 0.066, 0.107), "#7a4218", 2, box=0.45).put(Clay().ball((0, 0.045, 0), (0.014, 0.061, 0.106), "#7a4218", 2, box=0.5), (x, 0.15, 0.1), pitch=-38)
    c.put(chicken_bits(8, 0.1, "#f0b458", 4), (0, 0.105, 0.0)).ball((0, 0.075, -0.09), (0.022, 0.026, 0.012), "#ffd23c", 2, gloss=0.9)
    for x, z in ((-0.1, -0.02), (0.02, -0.03), (0.11, 0.0)):
        c.ball((x, 0.15, z), 0.034, "#ea3323", 2, gloss=1.0)
    return _fit(lay(Clay(), (_bed(6), 0, 0), (c, 0, 0.0, 10, 0.02), (tomato(0.05), -0.2, -0.13, 0, 0.03), (tomato(0.05), 0.19, -0.14, 0, 0.03)))


def shipwreck_basket():
    c = Clay()
    for k in (-1, 1):  # a broken hull of chips, chicken for its cargo
        for i in range(5):
            y, z = 0.018 + 0.036 * i, k * (0.075 + 0.016 * i)
            c.tube([(-0.25 - 0.012 * i, y + 0.03, z * 0.25), (-0.15, y, z), (0.05, y, z), (0.16 - 0.03 * (i % 3), y, z * 1.02)], 0.018, ("#f4c23f", "#e8ae34", "#f8d060")[(i + k) % 3], 6, 0.35)
    for i in range(3):
        c.tube([(-0.1 + 0.1 * i, 0.03, 0.02), (-0.08 + 0.1 * i, 0.28 - 0.06 * i, 0.03)], 0.014, "#e0a030", 6, 0.35).tube([(-0.16 + 0.1 * i, 0.2 - 0.05 * i, 0.02), (0.0 + 0.1 * i, 0.22 - 0.05 * i, 0.02)], 0.012, "#f4c23f", 6, 0.35)
    c.put(chicken_bits(9, 0.09, "#c9782a", 5), (-0.03, 0.1, 0.0)).put(chicken_bits(6, 0.07, "#c9782a", 8), (0.23, 0.0, -0.05))
    return _fit(lay(Clay(), (chips(22, 0.16, 5), 0.0, -0.04), (c, 0, 0.02, 14, 0.01)))


def tubeworm_fries():
    c, rnd = Clay(), random.Random(3)
    for i, (x, _, z, _) in enumerate(scatter(26, 0.15, 6)):
        h = 0.15 + 0.07 * (z + 0.15) / 0.3 + rnd.uniform(-0.02, 0.02)
        tip = (x * 1.35, h, z * 1.2)
        c.tube([(x * 0.9, 0.0, z * 0.9), tip], 0.0165, ("#f4c23f", "#f8d060", "#e8ae34")[i % 3], 4, 0.35).ball(tip, (0.023, 0.034, 0.023), "#e0281c", 1, 0.1, i, gloss=0.9)
    return _fit(lay(Clay(), *_ringed(8, 0.21, lambda: tomato(0.058)), (c, 0, 0, 0, 0.01)))


def glass_sponge_fries():
    c = Clay()
    for i in range(14):
        a = i * TAU / 14
        for k in (-1, 1):
            c.tube([(0.1 * math.cos(a), 0.0, 0.1 * math.sin(a)), (0.135 * math.cos(a + k * 0.7), 0.24, 0.135 * math.sin(a + k * 0.7))], 0.0145, ("#f4c23f", "#e8ae34")[k > 0], 4, 0.35)
    for y, r in ((0.075, 0.118), (0.155, 0.13), (0.24, 0.142)):
        c.tube([(r * math.cos(a), y, r * math.sin(a)) for a in np.linspace(0, TAU, 25)], 0.015, "#ffd86a", 7, 0.8, cap=False)
    return _fit(lay(Clay(), (melted(0.24, "#ffd257", 3), 0, 0), (c, 0, 0.01, 0, 0.008), (cheese(0.08), -0.19, -0.13, 30, 0.01), (cheese(0.07), 0.2, -0.12, -30, 0.01)))


def porthole_rings():
    c = Clay().put(_bed(9))
    for x, z, r, up in ((-0.12, 0.08, 0.085, 0.03), (0.11, 0.1, 0.078, 0.03), (0.0, -0.08, 0.095, 0.045), (-0.18, -0.09, 0.06, 0.03), (0.18, -0.08, 0.06, 0.03)):
        c.put(porthole(r, CRISP, "#8fd0c0", 8, 0.24), (x, up, z), pitch=-10)
    for x, z, k in ((0.0, -0.08, 1), (0.11, 0.1, 0.8)):  # somebody looks out
        c.put(eyes(0.02 * k, 0.055 * k), (x, 0.075, z)).put(smile(0.035 * k, thick=0.004), (x, 0.08, z - 0.03 * k))
    return _fit(c)


def feather_star_prawns():
    c = Clay().put(pineapple(0.11, 0.03), (0, 0, 0))
    for i in range(9):
        a = i * 40
        c.put(reef._fried_prawn(0.16, 0.026, i, 12, 0.055, 0.4 * (-1) ** i), (0.075 * math.sin(math.radians(a)), 0.02, 0.075 * math.cos(math.radians(a))), yaw=a, pitch=-6)
    return _fit(c.put(pineapple(0.075, 0.025), (0, 0.055, 0)).put(eyes(0.022, 0.06), (0, 0.082, 0.0)))


def submarine_fish():
    c = submarine(0.24, CRISP, "#3f9438", "#e9f7c0", 0)
    for i in range(3):
        c.put(cucumber(0.05, 0.012), (0.13 * (i - 1), 0.152, -0.082), pitch=-52)
    return _fit(lay(Clay(), *_ringed(8, 0.25, lambda: cucumber(0.05), 22), (c, 0, 0.02, 10, 0.01)))


def octopus_chicken():
    c = Clay()
    for i in range(8):
        c.put(reef._in_batter([(0.02 * math.sin(3 * t), 0.03 + 0.04 * (1 - t), 0.09 + 0.17 * t) for t in np.linspace(0, 1, 8)], np.linspace(0.036, 0.012, 8), i, 10, 8), yaw=22.5 + 45 * i)
    c.ball((0, 0.12, 0.01), (0.115, 0.105, 0.11), CRISP, 3, 0.04, 3, gloss=0.4, spots=(CRISP2, 0.18)).put(melted(0.1, "#ffd257", 2), (0, 0.205, 0.02), scale=(1, 2.2, 1))
    c.put(eyes(0.027, 0.09), (0, 0.13, -0.09)).put(smile(0.05, thick=0.006), (0, 0.115, -0.112), pitch=-50)
    return _fit(lay(Clay(), *_ringed(8, 0.22, lambda: tomato(0.055), 0), (c, 0, 0, 0, 0.012)))


def pirate_fish():
    c = deep_fish(0.24, 0.46, CRISP, "#f0c070", "#f4cf8a", eye=0.13)
    c.ball((-0.12, 0.092, 0.045), (0.034, 0.02, 0.034), "#20202a", 2, gloss=0.6).tube([(-0.2, 0.05, 0.03), (-0.12, 0.103, 0.045), (-0.02, 0.09, 0.09)], 0.007, "#20202a", 5)
    hat = Clay().ball((0, 0.02, 0), (0.1, 0.02, 0.05), "#2b2b38", 2, box=0.8).ball((0, 0.05, 0.01), (0.06, 0.045, 0.035), "#2b2b38", 2).ball((0, 0.055, -0.025), 0.016, "#ffffff", 1)
    return _fit(lay(Clay(), (_bed(2), 0, 0), (c, 0, 0, 4, 0.03), (hat, -0.11, 0.13, -8, 0.05), (pineapple(0.065), 0.15, -0.16, 0, 0.03), (pineapple(0.065), 0.03, -0.2, 0, 0.035)))


def anchor_chain_basket():
    c = Clay().put(chips(20, 0.13, 7), (-0.06, 0.0, -0.03)).put(anchor(0.2, "#f4c23f", 0.13), (-0.06, 0.03, -0.02), yaw=-14)
    for i, (x, z) in enumerate(((-0.02, 0.19), (0.07, 0.235), (0.155, 0.2), (0.205, 0.125), (0.225, 0.035), (0.215, -0.055), (0.175, -0.14))):
        ring_ = fried_ring(0.052, 0.016, CRISP, i)
        c.put(ring_, (x, 0.012, z), yaw=40 * i) if i % 2 == 0 else c.put(ring_, (x, 0.05, z), yaw=30 * i, roll=72)
    return _fit(c)


def sea_floor_crawlers():
    bug = lambda i: isopod(0.115, (CRISP, "#f0b458")[i % 2], CRISP2, CRISP2, 6)
    return _fit(lay(Clay(), *_ringed(9, 0.23, lambda: cucumber(0.055)), (bug(0), -0.11, 0.06, 14, 0.012), (bug(1), 0.12, 0.07, -12, 0.012), *[(prawn("#f0853c", 1.25), x, z, yaw, 0.012) for x, z, yaw in ((-0.12, -0.14, 60), (0.02, -0.13, 20), (0.14, -0.13, -30))]))


# ---- 4 from the frying pan. They lie flat, as in a pan
YOLK, OMELETTE, FRIED = "#ffc93c", "#f8c23a", "#d98f3a"


def _cake_of(r, h=0.03, colour=OMELETTE, edge=FRIED, seed=1, n=26, share=0.16):
    """A pancake with a brown rim. """
    wob = lambda a, q, y: (q * (1 + 0.025 * math.sin(4 * a + seed) + 0.015 * math.sin(7 * a + 2 * seed)), y)
    return Clay().lathe([(r * 0.95, 0), (r, h * 0.45), (r * 0.94, h * 0.95), (r * 0.8, h), (0, h * 1.04)], [edge, edge, mix(edge, colour, 0.5), colour], n, gloss=0.4, wobble=wob)


def yeti_crab_pancake():
    c = Clay().put(crab_limbs(0.13, "#f0b45a", 0.07, 3, 0.012)).put(_cake_of(0.145, 0.045, "#f6cf82"))
    for k in (-1, 1):  # its white fur, on its claws and at its sides
        for i in range(9):
            a = math.radians(-60 + 24 * i)
            c.leaf((k * (0.14 + 0.028 * math.sin(a)), 0.03, -0.115 + 0.055 * math.cos(a)), 0.05, 0.016, "#fff8ea", yaw=k * (30 + 24 * i), pitch=-20, curl=0.2)
        c.put(prawn("#f2764a", 1.1), (k * 0.055, 0.045, 0.045), yaw=60 * k + 90, pitch=-8)
    return _fit(c.put(eyes(0.026, 0.09), (0, 0.045, -0.07)).put(smile(0.05, thick=0.005), (0, 0.05, -0.105)))


def lanternfish_pancakes():
    one = lambda s, i: deep_fish(s, 0.5, "#f2bf5c", "#d98f3a", "#ffe2a0", lights=6, eye=0.14, glow="#ffe72e")
    c = lay(Clay(), (one(0.24, 0), 0.0, 0.08, 6), (one(0.17, 1), 0.07, -0.13, -8))
    return _fit(c.put(corn_bits(20, 0.09, 3), (-0.17, 0.0, -0.13)))


def jellyfish_pancakes():
    c = Clay()
    for i in range(6):
        t = i / 5 - 0.5
        c.tube([(t * 0.3 + 0.018 * math.sin(6 * q + i), 0.014, -0.04 - (0.24 - 0.2 * t * t) * q) for q in np.linspace(0, 1, 11)], np.linspace(0.019, 0.006, 11), ("#6a63c4", "#f6cf82")[i % 2], 6, 0.6)
    a = np.linspace(-0.12, math.pi + 0.12, 25)
    edge = np.concatenate([np.stack([0.2 * np.cos(a), 0.2 * np.sin(a)], 1), [[-0.12, -0.05], [-0.06, -0.025], [0, -0.05], [0.06, -0.025], [0.12, -0.05]]])
    c.put(reef._dough_rows(edge, (0, 0.05), [(0.02, 0), (0, 0.02), (0.06, 0.042), (0.25, 0.05), (1, 0.056)], [FRIED, FRIED, "#eebb68", "#f6d58e"]))
    for x, z, k in ((-0.1, 0.09, 1), (0.1, 0.09, 1), (0.0, 0.145, 1.1), (-0.05, 0.05, 0.8), (0.13, 0.03, 0.8), (-0.14, 0.02, 0.8)):
        c.put(blueberry(0.026 * k), (x, 0.045, z))
    return _fit(c.put(eyes(0.024, 0.08), (0.03, 0.05, 0.03)).put(smile(0.045, thick=0.005), (0.03, 0.057, -0.005)))


def sea_pen_omelette():
    c = Clay().put(feather(0.58, 0.15, "#2f7a3c", YOLK, 15))
    for i in range(7):
        c.ball((0, 0.035, -0.08 + 0.055 * i), (0.016, 0.012, 0.022), "#256332", 2, gloss=0.6)
    c.put(kelp(4, 0.13, 2, spread=100), (0, 0.004, -0.17), yaw=180)
    return _fit(Clay().put(c, yaw=24))


def comb_jelly_omelette():
    c = Clay().ball((0, 0.045, 0), (0.15, 0.055, 0.22), YOLK, 3, 0.015, 2, gloss=0.7).ball((0, 0.05, -0.17), (0.075, 0.03, 0.06), mix(YOLK, "#ffffff", 0.5), 2, gloss=0.7)
    for k in (-0.72, -0.26, 0.26, 0.72):  # its combs of light: rows of corn
        for i in range(11):
            t = (i / 10 - 0.5) * 1.75
            w = math.sqrt(max(0, 1 - t * t * 0.95))
            c.ball((0.15 * k * w, 0.045 + 0.055 * w * math.sqrt(1 - k * k * 0.9) + 0.004, 0.22 * t), (0.013, 0.01, 0.009), ("#ff9a1c", "#fff06a")[i % 2], 1, gloss=0.8)
    for k in (-1, 1):
        c.tube([(k * (0.12 + 0.05 * math.sin(3 * t)), 0.01, -0.08 - 0.24 * t) for t in np.linspace(0, 1, 10)], np.linspace(0.011, 0.005, 10), "#fff0b0", 5, 0.5)
    return _fit(c.put(eyes(0.022, 0.07), (0, 0.085, -0.1)))


def flapjack_octopus():
    skin = "#f09a4a"
    c = _flat_star(0.23, 8, 0.8, 0.035, [FRIED, FRIED, skin, skin, skin])
    for i in range(8):
        a = math.pi / 2 + i * TAU / 8
        c.tube([(q * math.cos(a), 0.026 + 0.012 * (1 - q / 0.23), q * math.sin(a)) for q in (0.08, 0.15, 0.225)], [0.016, 0.014, 0.008], "#f8c08a", 6, 0.4)
    c.ball((0, 0.045, 0.01), (0.11, 0.055, 0.1), skin, 3, gloss=0.5)
    for k in (-1, 1):
        c.ball((k * 0.115, 0.075, 0.05), (0.04, 0.012, 0.025), "#f8c08a", 2, roll=k * 22)
    for i, (x, _, z, yaw) in enumerate(ring(8, 0.185, start=22.5)):
        c.ball((x, 0.045, z), 0.02, "#f6d77e", 2, box=0.5, yaw=yaw)
    return _fit(c.put(eyes(0.03, 0.1), (0, 0.065, -0.055)).put(smile(0.045, thick=0.005), (0, 0.073, -0.083), pitch=-40))


def sea_pig_hash():
    c = Clay().put(sea_pig(0.16, "#eec27a", "#8fc65a"))
    strewn_on(c, (0.085, 0.072, 0.165), 9, lambda i: leek(0.022, 0.008), 1, (0, 0.082, 0), 20)
    return _fit(lay(Clay(), (_cake_of(0.23, 0.02, "#e8b458", "#a8651f", 3), 0, 0), (c, 0, 0, 24, 0.016), (some(7, 0.05, 4, lambda: leek(0.026)), 0.15, -0.1, 0, 0.022)))


def giant_squid_omelette():
    c = squid(0.22, YOLK, "#fff0b0", 8, 1.0, "#f2764a")
    for i in range(6):
        c.put(leek(0.024, 0.01), (0.035 * (-1) ** i, 0.112 - 0.006 * i, 0.0 + 0.03 * i))
    return _fit(Clay().put(c, yaw=20))


def ghost_shark_rosti():
    c = deep_fish(0.25, 0.36, "#f3dfae", "#cfe3a0", "#fff7e0", eye=0.16, tail=0.5)
    c.tube([(0.1, 0.02, 0), (0.22, 0.016, 0.01), (0.32, 0.012, 0.05), (0.4, 0.008, 0.04)], [0.03, 0.02, 0.01, 0.003], "#f3dfae", 7, 0.4)
    for i in range(7):  # the seams on its head and back: rings of leek
        c.put(leek(0.022, 0.008), (-0.09 + 0.045 * i, 0.083 - 0.003 * i, 0.01 * (-1) ** i))
    c.put(shredded(16, 0.1, "#f0cf80", 3, 0.007, 0.07), (0.02, 0.0, -0.15)).leaf((-0.02, 0.05, 0.05), 0.12, 0.05, "#cfe3a0", yaw=30, pitch=-24)
    return _fit(Clay().put(c, yaw=-14))


def sea_spider_pancake():
    c = spider(0.085, "#f2bf4a", "#5da33a", 0.29)
    strewn_on(c, (0.062, 0.043, 0.095), 14, lambda i: Clay().ball((0, 0.003, 0), (0.012, 0.009, 0.01), "#ffd23c", 1, gloss=0.6), 0, (0, 0.06, 0.02), 10)
    return _fit(lay(Clay(), (_cake_of(0.17, 0.018, "#f2cc7c", FRIED, 5), 0, 0), (c, 0, 0, 0, 0.012)))


def glass_sponge_waffle():
    c = Clay().put(lattice(0.42, 0.105, "#f0b84c", "#b8702a", 11), (0, 0.105, -0.2), pitch=90, scale=(1, 1, 0.62))
    c.put(drizzle(0.12, "#ff9a1c", 4, 0.011, seed=3), (0, 0.135, 0.06), yaw=80).put(corn_bits(22, 0.075, 4), (0, 0.05, 0.22), pitch=20)
    return _fit(Clay().put(c, yaw=-28))


def giant_eye_pancakes():
    c = _cake_of(0.25, 0.028, "#f6d596", FRIED, 2).put(_cake_of(0.19, 0.026, "#fff3d8", "#e8b45a", 5), (0, 0.026, 0))
    c.lathe([(0.125, 0.052), (0.12, 0.066), (0, 0.072)], ["#4a50b0", "#5b63c8"], 28, gloss=1.0)
    for i in range(18):
        a = i * TAU / 18
        c.tube([(0.07 * math.cos(a), 0.0715, 0.07 * math.sin(a)), (0.115 * math.cos(a), 0.068, 0.115 * math.sin(a))], [0.004, 0.006], ("#8f9af0", "#ffb52e")[i % 2], 4, 0.8)
    c.ball((0, 0.07, 0), (0.055, 0.02, 0.055), "#1c1c38", 3, gloss=1.0).ball((-0.03, 0.09, 0.035), (0.02, 0.006, 0.014), "#ffffff", 1, yaw=-40, gloss=1.0)
    for m, x, z, yaw, up in round_(7, 0.215, lambda i: blueberry(0.022, i), 12):
        c.put(m, (x, 0.024, z), yaw=yaw)
    return _fit(c)


def treasure_map_tortilla():
    edge = [(-0.27, -0.18), (-0.1, -0.2), (0.08, -0.18), (0.27, -0.2), (0.25, -0.05), (0.27, 0.08), (0.25, 0.2), (0.1, 0.18), (-0.08, 0.2), (-0.26, 0.18), (-0.24, 0.05), (-0.27, -0.06)]
    c = reef._dough_rows(curve(edge, 72, True), (0, 0), [(0.0, 0), (0, 0.014), (0.05, 0.024), (0.12, 0.022), (1, 0.022)], [FRIED, "#b8702a", "#e8b048", "#f8d478"])
    for i, (x, z) in enumerate(((-0.2, -0.12), (-0.155, -0.07), (-0.1, -0.05), (-0.045, -0.065), (0.0, -0.03), (0.02, 0.03), (0.06, 0.075))):
        c.ball((x, 0.026, z), (0.016, 0.008, 0.012), "#ff9a1c", 1, yaw=-40)
    for turn in (45, -45):  # X marks the spot
        c.ball((0.15, 0.028, 0.09), (0.05, 0.01, 0.013), "#d8301c", 1, yaw=turn)
    c.put(reef._palm_tree(0.09, 0.055, 6, 0.02), (-0.15, 0.02, 0.09)).put(potato_bits(3, 0.03, 2, size=0.026), (-0.13, 0.018, 0.07))
    for y in (0, 1):
        c.tube([(0.07 + 0.07 * y, 0.026, -0.12), (0.095 + 0.07 * y, 0.026, -0.1), (0.12 + 0.07 * y, 0.026, -0.12)], 0.006, "#5a8fd0", 5)
    for x, z in ((-0.06, 0.12), (-0.03, 0.09), (0.2, -0.03)):
        c.put(potato_bits(1, 0.0, 3, size=0.028), (x, 0.018, z))
    return _fit(c)


def frilled_shark_pancake():
    path = [(-0.22, -0.1), (-0.08, -0.15), (0.08, -0.11), (0.18, 0.0), (0.12, 0.1), (-0.02, 0.09), (-0.12, 0.14), (-0.05, 0.22), (0.1, 0.23), (0.22, 0.2)]
    c = gulper(path, 0.047, "#e8b45a", "#c23a2c", "#2f7a3c")
    line = curve(path, 40)
    for i in range(3, 9):
        d = line[i + 1] - line[i]
        for k in (-1, 1):  # its frills, red as a prawn's tail
            c.leaf((line[i][0], 0.05, line[i][1]), 0.065, 0.026, "#f2664a", yaw=math.degrees(math.atan2(d[0], d[1])) + k * 78, pitch=-8, curl=0.3)
    for i in range(14, 38, 3):
        d = line[i + 1] - line[i]
        c.leaf((line[i][0], 0.05 - i * 0.0007, line[i][1]), 0.05, 0.03, "#2f7a3c", yaw=math.degrees(math.atan2(d[0], d[1])) + 160, pitch=-24, curl=0.2)
    return _fit(c)


def oarfish_omelette():
    path = curve([(-0.26, -0.1), (-0.14, -0.15), (0.0, -0.1), (0.1, -0.13), (0.22, -0.06), (0.17, 0.05), (0.03, 0.04), (-0.12, 0.05), (-0.2, 0.13), (-0.08, 0.19), (0.08, 0.16), (0.25, 0.2)], 60)
    fat = np.interp(np.linspace(0, 1, 60), (0, 0.06, 0.6, 1), (0.03, 0.044, 0.036, 0.008))
    c = Clay().put(Clay().tube([(x, 0, z) for x, z in path], fat, [mix("#ffe79a", OMELETTE, 0.5 * (i % 4 == 0)) for i in range(60)], 10, 0.6), (0, 0.03, 0), scale=(1, 0.62, 1))
    for i in range(2, 56, 2):  # the red crest along its back
        d = path[i + 1] - path[i]
        c.leaf((path[i][0], 0.045, path[i][1]), 0.075 if i < 8 else 0.042, 0.02, "#e8402c" if i % 4 else "#5da33a", yaw=math.degrees(math.atan2(d[0], d[1])) - 70, pitch=-34, curl=0.2)
    for x, z in ((0.0, -0.095), (0.17, 0.05), (-0.12, 0.05), (0.0, 0.18)):
        c.put(kelp(2, 0.07, 1, width=0.02), (x, 0.045, z), yaw=x * 300)
    return _fit(c.put(eyes(0.02, 0.04), (-0.25, 0.04, -0.1)))


def dumbo_pancakes():
    c = lay(Clay(), *[(_cake_of(0.2 - 0.012 * i, 0.028, "#f6cf82", FRIED, i), 0.008 * (-1) ** i, 0, 0, 0.026 * i) for i in range(3)])
    c.put(melted(0.15, "#ffa51c", 3), (0, 0.078, 0), scale=(1, 1.2, 1))
    return _fit(c.put(dumbo(0.095, "#f8c46a", "#e8a03c", "#ffeec2"), (0, 0.088, 0.02)))


# ---- 5 from the blender. What rises out of a glass (_out) is there only when it is served
def _drink(colour, foam, layers=(), *bands, seen=()):
    """A glass of it. bands: (colour, from, to) in the drink, each a height or a wave of _waves(); seen: things in it, as for reef._drink_seen()."""
    c, line = glass(colour, foam=foam, layers=list(layers), straw=None), lambda y: y if callable(y) else lambda a: y
    for paint, low, high in bands:
        c.put(_band(paint, line(low), line(high)))
    return _shine(_seen(c, *seen))


def medusa(r=0.1, bell="#ff6a5c", light="#ffd9c4", long=0.24, arms=8, lamps=None):
    """A jellyfish that floats upright, the edge of its bell at y = 0."""
    c = Clay().lathe([(r * 0.7, r * 0.1), (r * 1.02, -r * 0.06), (r * 1.04, r * 0.16), (r * 0.9, r * 0.55), (r * 0.52, r * 0.86), (0, r * 0.97)], [light, bell, bell, mix(bell, light, 0.3), mix(bell, light, 0.5)], 26, gloss=0.9,
                     wobble=lambda a, q, y: (q * (1 + 0.05 * math.cos(8 * a)) if y < r * 0.3 else q, y))
    for i in range(arms):
        a = (i + 0.5) * TAU / arms
        c.tube([(r * (0.85 + 0.12 * math.sin(6 * q + i)) * math.cos(a), -long * (0.85 + 0.15 * (-1) ** i) * q, r * (0.85 + 0.12 * math.sin(6 * q + i)) * math.sin(a)) for q in np.linspace(0, 1, 9)], np.linspace(r * 0.12, r * 0.03, 9), (light, bell)[i % 2], 6, 0.6)
        if lamps:
            c.ball((r * 1.02 * math.cos(a), r * 0.14, r * 1.02 * math.sin(a)), r * 0.13, lamps, 1, gloss=1.0)
    return c.put(eyes(r * 0.2, r * 0.7), (0, r * 0.5, -r * 0.8), pitch=-30).put(smile(r * 0.4, thick=r * 0.04), (0, r * 0.32, -r * 1.0), pitch=-62)


_foam = reef._drink_foam
_bubble = lambda colour, r=0.02: Clay().ball((0, 0, 0), (r, 0.006, r), colour, 2, gloss=1.0)
_grapes = lambda *at: [(reef._grape(), x, z, 0, 0.004) for x, z in at]
_berries = lambda *at: [(blackberry(0.034), x, z, 0, 0.004) for x, z in at]


def lantern_light():
    c = _drink("#ffb52e", "#fff0a0", [(0.4, "#ff8a1c")], ("#ff8a1c", 0.1, _waves(0.15, 0.02, 5)), ("#ffe06a", _waves(0.24, 0.014, 6), 0.3))
    _top(c, (peach(0.07), -0.045, -0.05, 20), (peach(0.06), 0.055, -0.055, -30), (ice(2, 0.03, 2, 0.03), 0.02, 0.05))
    _out(c, Clay().tube(curve([(0.02, 0, 0.05), (0.05, 0.13, 0.07), (0.0, 0.23, 0.05), (-0.09, 0.24, 0.0), (-0.13, 0.17, -0.04)], 14), np.linspace(0.017, 0.01, 14), "#6a4a2c", 8, 0.5), (0, cup_top() - 0.02, 0))
    return _out(c, Clay().ball((0, 0, 0), 0.062, "#ffe04a", 3, gloss=1.0).ball((-0.02, 0.025, -0.04), 0.022, "#ffffff", 2, gloss=1.0), (-0.132, cup_top() + 0.1, -0.045))


def twilight_zone():
    c = _drink("#ff9a3c", "#ffd08a", [(0.28, "#2a1450"), (0.52, "#7a3a86")], ("#7a3a86", 0.075, _waves(0.11, 0.016, 5)), ("#ff9a3c", 0.17, _waves(0.2, 0.014, 5, 1)), seen=[(_bubble("#8ff5ff", 0.01), a, y) for a, y in ((-34, 0.06), (-8, 0.1), (20, 0.05), (38, 0.11), (180, 0.08))])
    _top(c, *_berries((-0.055, -0.05), (0.0, -0.085), (0.06, -0.05)), (peach(0.07), 0.0, 0.03))
    return _out(c, deep_fish(0.15, 0.7, "#dfe8f0", "#a9c4d3", "#ffffff", lights=5, eye=0.17, glow="#5fd0ff", tail=0.6), (0.01, cup_top() + 0.11, 0.035), pitch=-38)


def midnight_ink():
    c = _drink("#24103e", "#4a2468", [(0.35, "#12081f")], ("#4a2468", _waves(0.13, 0.03, 3), _waves(0.17, 0.03, 3, 0.8)), ("#4a2468", _waves(0.22, 0.02, 4), _waves(0.245, 0.02, 4, 0.8)))
    _top(c, *_berries((-0.05, -0.06), (0.03, -0.08), (0.075, -0.03), (-0.02, 0.02)), (ice(1, 0, 3, 0.03), 0.02, 0.07))
    return _out(c, squid(0.15, "#e8e0f4", "#b49ad8", 8, 0.8), (0, cup_top() + 0.09, 0.03), pitch=-64, yaw=8)


def vampire_squid_shake():
    c = _drink("#a877bd", "#f1def6", [(0.3, "#5e2c78")], ("#a877bd", 0.09, _waves(0.13, 0.024, 4)), ("#f1def6", _waves(0.245, 0.016, 7), 0.3))
    _top(c, (_foam("#f1def6", 0.04, 2), 0, 0), *_berries((-0.07, -0.05), (0.07, -0.05)))
    v = Clay().lathe([(0.135, 0.0), (0.13, 0.02), (0.075, 0.075), (0.055, 0.12)], ["#7a1a34", "#a02a48", "#a02a48"], 32, gloss=0.6, wobble=lambda a, q, y: (q * (1 + 0.13 * math.cos(8 * a) * (y < 0.03)), y)).ball((0, 0.145, 0), (0.075, 0.08, 0.075), "#8a2038", 3, gloss=0.6)
    for k in (-1, 1):
        v.ball((k * 0.085, 0.19, 0.01), (0.045, 0.012, 0.028), "#c2405c", 2, roll=k * 34).ball((k * 0.034, 0.155, -0.058), 0.025, "#7fd8ff", 2, gloss=1.0).ball((k * 0.034, 0.16, -0.079), 0.012, "#14283a", 2, gloss=1.0)
    return _out(c, v, (0, cup_top() + 0.02, 0.01))


def abyss_fizz():
    c = _drink("#7a3fb0", "#c9a0ea", [(0.4, "#4c2288")], ("#4c2288", 0.1, _waves(0.15, 0.016, 7)), seen=[(_bubble("#d9b8f4", 0.008 + 0.004 * (i % 3)), 47 * i, 0.04 + 0.031 * (i % 8)) for i in range(20)])
    _top(c, (_foam("#c9a0ea", 0.034, 3, 7, "#efe0fb"), 0, 0), *[(reef._grape(0.028), x, z, 0, 0.03) for x, z in ((-0.05, -0.05), (0.01, -0.08), (0.06, -0.04))])
    return _out(c, deep_fish(0.16, 0.42, "#5a3fb0", "#b48af0", lights=6, eye=0.15, glow="#fff06a"), (0.015, cup_top() + 0.1, 0.03), pitch=-36, roll=14)


def trench_sunset():
    c = _drink("#ffb04a", "#ffe0a0", [(0.34, "#6a2f98"), (0.55, "#d8508a")], ("#d8508a", 0.1, _waves(0.125, 0.012, 6)), ("#ffb04a", 0.18, _waves(0.2, 0.012, 6, 2)))
    _top(c, *_grapes((-0.06, -0.055), (-0.005, -0.085), (0.055, -0.06)), (ice(2, 0.03, 5, 0.03), 0, 0.03))
    sun = Clay().slice((0, 0, 0), 0.11, 0.03, [(0.75, "#ffd24a"), (1, "#ff8f3c")], 24, rim="#ff8f3c", gloss=0.6)
    for i in range(9):
        a = math.radians(-20 + 27.5 * i)
        sun.put(Clay().ball((0, 0, 0), (0.024, 0.012, 0.012), "#ffc22e", 1), (0.142 * math.cos(a), 0.012, 0.142 * math.sin(a)), yaw=-math.degrees(a))
    return _out(c, sun.put(eyes(0.021, 0.065), (0, 0.03, 0.03), pitch=30).put(smile(0.045, thick=0.005), (0, 0.032, -0.012)), (0, cup_top() + 0.07, 0.05), pitch=-66)


def ghost_jelly_shake():
    c = _drink("#d9c4ee", "#ffffff", [(0.32, "#9a6cc8")], ("#d9c4ee", 0.09, _waves(0.13, 0.02, 5)), ("#ffffff", _waves(0.25, 0.014, 6), 0.3))
    _top(c, (_foam("#ffffff", 0.036, 4), 0, 0), *[(reef._grape(0.028), x, z, 0, 0.028) for x, z in ((-0.06, -0.05), (0.06, -0.05))])
    return _out(c, medusa(0.15, "#c9b4f0", "#ffffff", 0.21, 10), (0, cup_top() + 0.045, 0.0))


def bottomless_slush():
    c = _drink("#3c1a68", "#1a0a30", [(0.25, "#12061f")], ("#5e3496", _waves(0.1, 0.05, 1), _waves(0.13, 0.05, 1)), ("#5e3496", _waves(0.19, 0.05, 1, 0.6), _waves(0.215, 0.05, 1, 0.6)))
    _top(c, *_grapes((-0.075, -0.035), (0.075, -0.035)), *_berries((-0.03, -0.08), (0.035, -0.08)))
    for i, (a, h) in enumerate(((200, 1.0), (255, 0.8), (320, 0.95), (20, 1.1), (90, 0.85), (145, 1.05))):  # somebody down there wants it back
        s, k = math.cos(math.radians(a)), math.sin(math.radians(a))
        path = curve([(0.05 * s, 0, 0.05 * k), (0.085 * s, 0.09 * h, 0.085 * k), (0.12 * s, 0.17 * h, 0.12 * k), (0.175 * s, 0.17 * h, 0.175 * k), (0.17 * s, 0.12 * h, 0.17 * k)], 14)
        arm = Clay().tube(path, np.linspace(0.028, 0.008, 14), "#d0568c", 8, 0.6)
        for j in range(2, 13, 2):
            arm.ball(path[j] - np.array([0, 0, 0.02 * (1 - j / 18)]), 0.0085, "#ffd3e4", 1)
        _out(c, arm, (0, cup_top() - 0.01, 0.01))
    return c


def tubeworm_cooler():
    c = _drink("#ff6a5c", "#ffc0b4", [(0.4, "#e8303c")], ("#e8303c", 0.1, _waves(0.15, 0.022, 5)), seen=[(Clay().ball((0, 0, 0), (0.007, 0.004, 0.011), "#3a1418", 1), 40 * i, 0.06 + 0.03 * (i % 5)) for i in range(9)])
    _top(c, (melon(0.07), -0.02, -0.06, 10), (ice(2, 0.03, 4, 0.03), 0.06, 0.03))
    for i, (x, z, h) in enumerate(((-0.07, 0.03, 0.17), (-0.015, 0.06, 0.23), (0.045, 0.02, 0.19), (0.085, 0.05, 0.13), (0.01, -0.005, 0.12))):
        _out(c, tubeworm(h, 0.024, "#fff2dc", "#e0243a", i, x * 2.2), (x, cup_top() - 0.02, z))
    return c


def vent_fire():
    flame = lambda y, high, late: lambda a: y + high * abs(math.sin(4 * a + late)) ** 0.7
    c = _drink("#ff4a2c", "#5a2a24", [(0.3, "#8a1a1c")], ("#ff8f2c", 0.05, flame(0.09, 0.09, 0)), ("#ffd24a", 0.05, flame(0.07, 0.05, 0.3)))
    _top(c, (melon(0.06), -0.06, -0.055, 20), (peach(0.06), 0.055, -0.055, -20))
    return _out(c, smoker(0.16, 0.075, "#54302c", "#ff7a1c", 4, 3), (0, cup_top() - 0.015, 0.03))


def flapjack_float():
    c = _drink("#ff9db0", "#fff4f4", [(0.3, "#f0566c")], ("#ff9db0", 0.085, _waves(0.12, 0.02, 6)), ("#fff4f4", _waves(0.25, 0.016, 5), 0.3))
    _top(c, (_foam("#fff4f4", 0.036, 5), 0, 0), (melon(0.05), -0.07, -0.05, 30, 0.02), (melon(0.05), 0.07, -0.05, -30, 0.02))
    return _out(c, dumbo(0.095, "#ff8f8a", "#ffb3a8", "#ffe4dc"), (0, cup_top() + 0.03, 0.015))


def gulper_gulp():
    c = _drink("#b8285a", "#e0486e", [(0.4, "#4a1a50")], ("#4a1a50", 0.1, _waves(0.15, 0.03, 3)), seen=[(_bubble("#ff86b0", 0.009), a, 0.08 + 0.03 * (i % 4)) for i, a in enumerate(range(-60, 300, 45))])
    _top(c, *_berries((-0.05, -0.05), (0.05, -0.05)), (melon(0.05), 0, -0.02))
    head = Clay().lathe([(0.1, 0.0), (0.125, 0.06), (0.165, 0.14), (0.158, 0.15), (0.11, 0.06), (0, 0.02)], ["#4a3a78", "#5a4890", "#7a64b8", "#ff5f80", "#d03058"], 26, gloss=0.5)
    for i in range(16):
        a = i * TAU / 16
        head.tube([(0.16 * math.cos(a), 0.142, 0.16 * math.sin(a)), (0.15 * math.cos(a), 0.175, 0.15 * math.sin(a))], [0.011, 0.001], "#fff8e4", 5, 0.6)
    head.put(blackberry(0.036), (0.035, 0.04, 0.03)).put(melon(0.055), (-0.03, 0.05, 0.03), yaw=20, pitch=-30)
    return _out(c, head.put(eyes(0.032, 0.11), (0, 0.075, -0.125), pitch=-38), (0, cup_top() + 0.03, 0.0))


def sunken_sun():
    c = _drink("#ffa51c", "#ffd98a", [(0.3, "#ff6a1c")], ("#ff6a1c", 0.08, _waves(0.12, 0.024, 4)), seen=[(Clay().slice((0, 0, 0), 0.036, 0.004, [(0.8, "#ffc04a"), (1, "#fff0d2")], 14), a, y) for a, y in ((-24, 0.19), (26, 0.15), (180, 0.17))])
    _top(c, (orange(0.07, 0.014), -0.03, -0.04, 0, 0.0), (peach(0.06), 0.06, -0.05, -30, 0.004))
    _out(c, anchor(0.15, "#c8862c", 0.13), (0.0, cup_top() + 0.13, 0.04), pitch=-66, yaw=0, roll=-14)
    return _out(c, orange(0.08, 0.016), (0.135, 0.34, -0.02), pitch=-60, yaw=-20)


def submarine_shake():
    c = _drink("#ffc27a", "#fff8ea", [(0.35, "#ff9a2c")], ("#ffc27a", 0.1, _waves(0.14, 0.018, 6)), ("#fff8ea", _waves(0.25, 0.016, 5), 0.3), seen=[(porthole(0.03, "#c8722c", GLOW, 6), a, 0.18) for a in (-34, 0, 34)])
    _top(c, (_foam("#fff8ea", 0.036, 6), 0, 0), (orange(0.045, 0.012), -0.06, -0.06, 0, 0.026), (orange(0.045, 0.012), 0.06, -0.06, 0, 0.026))
    return _out(c, submarine(0.145, "#ff9a2c", "#c8541c", GLOW, 3), (0, cup_top() + 0.02, 0.02), yaw=8)


def alarm_jelly():
    c = _drink("#ff7a2c", "#ffb06a", [(0.36, "#5a1a5e")], ("#c03a4c", 0.105, _waves(0.15, 0.02, 5)), ("#ff7a2c", 0.16, _waves(0.18, 0.02, 5, 1)))
    _top(c, *_berries((-0.06, -0.05), (0.06, -0.05)), (orange(0.055, 0.014), 0, -0.02))
    return _out(c, medusa(0.135, "#e8283c", "#ff9a8a", 0.2, 9, "#5fd8ff"), (0, cup_top() + 0.045, 0.0))


def pearl_diver():
    c = _drink("#ffcf9a", "#fffaf0", [(0.3, "#ffa85c")], ("#ffa85c", 0.08, _waves(0.11, 0.018, 6)), ("#fffaf0", _waves(0.25, 0.014, 7), 0.3), seen=[(Clay().ball((0, 0, 0), (0.017, 0.004, 0.017), "#fffdf8", 1, gloss=1.0), 26 * i, 0.036 + 0.02 * (i % 2)) for i in range(14)])
    _top(c, (_foam("#fffaf0", 0.034, 7), 0, 0), (peach(0.05), -0.07, -0.06, 30, 0.024), (peach(0.05), 0.07, -0.06, -30, 0.024))
    return _out(c, helmet(0.1, "#e8a03c", GLOW, "#a85f1e"), (0, cup_top() + 0.024, 0.02))


# ---- 6 from the steamer
RICE = "#fffdf6"
_greenery = lambda *at, size=0.075: [(broccoli(size, i), x, z, 40 * i, 0.0) for i, (x, z) in enumerate(at)]
_beans = lambda n=20, r=0.24, seed=3: (beans(n, r, seed, "#ffc72e", 0.02), 0, 0)
_bits = lambda n, r, seed=1: chicken_bits(n, r, "#f3d3a0", seed)
STEAMY = "#f6dfb8"  # steamed chicken


def _rice_ball(size, n=60, seed=1, tint=RICE):
    """A body of rice of half axes size, on y = 0."""
    x, y, z = np.broadcast_to(size, 3)
    grain = lambda i: Clay().ball((0, 0, 0), (0.0095, 0.0075, 0.02), mix(tint, "#cfc4a4", 0.05 * (i % 4)), 0, yaw=71 * i, gloss=0.2)
    return strewn_on(Clay().ball((0, y, 0), (x, y, z), mix(tint, "#d9cfb4", 0.22), 3, 0.02, seed, gloss=0.1), (x, y, z), n, grain, seed, (0, y, 0), 0)


def _custard(top, side, *parts, bowl="#2b3f7a"):
    """Egg custard with parts on it; served in a small bowl."""
    c = Clay()
    if food.DISHES:
        c.lathe([(0, 0), (0.15, 0), (0.16, 0.02), (0.24, 0.05), (0.285, 0.105), (0.3, 0.16), (0.288, 0.166), (0.272, 0.13)], [bowl, bowl, mix(bowl, "#6a86d0", 0.3), mix(bowl, "#6a86d0", 0.3), "#8fd0e8", "#8fd0e8", "#cfe3f2"], 40, gloss=0.8)
    c.lathe([(0.17, 0.03), (0.24, 0.08), (0.27, 0.13), (0.255, 0.142), (0, 0.146)], [side, side, top, top], 34, gloss=0.9)
    return _fit(c.put(lay(Clay(), *parts), (0, 0.14, 0)))


def ghost_octopus_rice():
    c = Clay().put(_rice_ball((0.12, 0.115, 0.115), 90, 2), (0, 0.045, 0.02))
    for i in range(8):
        c.put(tentacle(0.17, 0.034, "#fff4e0", 0.7, 1 if i % 2 else -1, STEAMY), (0.07 * math.sin((i + 0.5) * TAU / 8), 0, 0.07 * math.cos((i + 0.5) * TAU / 8)), yaw=(i + 0.5) * 45)
    c.put(eyes(0.034, 0.1), (0, 0.16, -0.085)).put(smile(0.045, thick=0.006), (0, 0.125, -0.1), pitch=-58)
    return _fit(lay(Clay(), (c, 0, 0), (_bits(4, 0.03, 1), -0.21, -0.17), (_bits(4, 0.03, 2), 0.21, -0.17)))


def diver_rice():
    c = Clay().put(_rice_ball((0.15, 0.14, 0.145), 110, 3), (0, 0.03, 0)).tube([(0.175 * math.cos(a), 0.03, 0.175 * math.sin(a)) for a in np.linspace(0, TAU, 25)], 0.032, "#ff9a3c", 8, 0.5, cap=False)
    window = Clay().put(porthole(0.082, "#ff8a1c", STEAMY, 8, 0.18)).put(eyes(0.021, 0.06), (0, 0.012, 0.012)).put(smile(0.035, thick=0.004), (0, 0.018, -0.025))
    on_dome(c, (0.15, 0.14, 0.145), [(window, 0, 30), (porthole(0.045, "#ff8a1c", STEAMY, 0), 84, 22), (porthole(0.045, "#ff8a1c", STEAMY, 0), -84, 22), (carrot(0.05, 0.03), 0, 90)], (0, 0.17, 0))
    return _fit(lay(Clay(), (c, 0, 0.02), (_bits(5, 0.035, 3), -0.2, -0.16), (_bits(5, 0.035, 5), 0.2, -0.16)))


def sausage_octopus_rice():
    one = lambda up: reef._sausage_octopus(0.05, up)
    return _fit(lay(Clay(), (_rice_ball((0.27, 0.045, 0.24), 120, 4), 0, 0), (one((3,)), -0.12, 0.02, 14, 0.06), (one((0,)), 0.12, 0.02, -14, 0.06), (one((0, 3)), 0.0, -0.1, 0, 0.05)))


def submarine_rice():
    c = Clay().put(sausage(0.42, 0.075, "#cf4a30", 0, 0.0), (0, 0.05, 0)).put(_rice_ball((0.085, 0.05, 0.07), 34, 5), (-0.02, 0.18, 0))
    c.tube([(0.03, 0.26, 0), (0.03, 0.32, 0), (-0.05, 0.325, 0)], 0.014, "#cf4a30", 7, 0.6)
    for x in (-0.12, 0.0, 0.12):
        c.put(boiled_egg(0.042), (x, 0.125, -0.06), pitch=-58)
    for a in (30, 150, 270):
        c.ball((0.235, 0.125 + 0.05 * math.sin(math.radians(a)), 0.05 * math.cos(math.radians(a))), (0.01, 0.045, 0.022), "#ffc93c", 2, pitch=90 - a)
    return _fit(lay(Clay(), (_rice_ball((0.27, 0.04, 0.2), 110, 6), 0, 0), (c, 0, 0.0, 10, 0.01)))


def isopod_rice():
    c, s = isopod(0.24, "#fff6e2", "#e0b050", "#f0b83c", 7), 0.24
    for i in range(7):
        for x in (-0.55, 0, 0.55):
            w = s * 0.62 * math.sqrt(1 - (1.72 * (i / 6 - 0.5)) ** 2 * 0.62)
            c.ball((x * w, s * (0.13 + (0.3 + 0.08 * math.sin(math.pi * i / 6)) * (0.99 if not x else 0.9)), s * (0.74 - 1.36 * i / 6)), (0.021, 0.014, 0.015), "#ffc72e", 1, yaw=40 * i, gloss=0.7)
    return _fit(lay(Clay(), (c, 0, 0, 14), (beans(12, 0.05, 3, "#ffc72e", 0.02), 0.23, -0.12), (beans(12, 0.05, 6, "#ffc72e", 0.02), -0.22, 0.1)))


def sea_mine_rice():
    c = _rice_ball(0.15, 110, 7)
    knob = Clay().ball((0, 0.012, 0), (0.026, 0.022, 0.026), "#f0a81c", 2, gloss=0.6).ball((0, 0.042, 0), (0.017, 0.022, 0.017), "#ffd23c", 2, gloss=0.8)
    on_dome(c, 0.15, [(knob, 0, 90)] + [(knob, 60 * i + 30, 40) for i in range(6)] + [(knob, 60 * i, -2) for i in range(6)], (0, 0.15, 0))
    on_dome(c, 0.152, [(eyes(0.027, 0.075), 0, 24)], (0, 0.15, 0))
    return _fit(lay(Clay(), (c, 0, 0.04), (boiled_egg(0.065), -0.18, -0.13), (boiled_egg(0.065), 0.18, -0.13), _beans(8, 0.06, 5)))


def whale_rice():
    c = Clay().put(_rice_ball((0.21, 0.1, 0.13), 130, 8), (-0.05, 0, 0)).tube(curve([(0.1, 0.09, 0), (0.2, 0.09, 0), (0.27, 0.15, 0)], 7), np.linspace(0.075, 0.025, 7), RICE, 10, 0.1)
    c.put(fluke(0.11, "#e9ecdf"), (0.275, 0.155, 0), yaw=90, pitch=-24)
    for i in range(3):  # its spout: broccoli
        c.put(broccoli(0.075, i), (-0.13 + 0.05 * (i - 1), 0.185 + 0.02 * (i == 1), 0.02 * (i != 1)), roll=-24 * (i - 1))
    c.put(reef._eye(0.026), (-0.14, 0.12, -0.1), pitch=-48).put(smile(0.05, thick=0.006), (-0.19, 0.08, -0.105), pitch=-60, yaw=24)
    c.put(paddle([(0, 0), (0.03, -0.06), (0.08, -0.1)], [0.04, 0.036, 0.004], "#e9ecdf"), (-0.02, 0.05, -0.1))
    return _fit(lay(Clay(), (c, 0, 0.03, 8), *_greenery((-0.2, -0.15), (0.05, -0.19), (0.22, -0.1))))


def anglerfish_rice():
    return _fit(lay(Clay(), (_rice_ball((0.25, 0.035, 0.2), 90, 9), 0, 0.02), (angler(0.115, "#fff3d8", "#ff9a3c", "#ffc21c", "#c8401c"), 0, 0.03, 0, 0.04), (carrot(0.045, 0.018), -0.18, -0.14, 0, 0.01), (carrot(0.045, 0.018), 0.18, -0.14, 0, 0.01), (carrot(0.04, 0.018), -0.1, -0.2, 0, 0.0), (carrot(0.04, 0.018), 0.1, -0.2, 0, 0.0)))


def coral_chicken():
    reef_ = [(broccoli(0.1 - 0.012 * (i % 3), i), x, z, 50 * i, 0.0) for i, (x, z) in enumerate(((-0.17, 0.12), (-0.06, 0.18), (0.07, 0.17), (0.18, 0.1), (-0.22, 0.0), (0.23, -0.02)))]
    return _fit(lay(Clay(), *reef_, (deep_fish(0.19, 0.5, STEAMY, "#e8b878", "#fff4dc", eye=0.14), 0.0, -0.04, 6, 0.02), (_bits(5, 0.04, 2), -0.12, -0.2), (_bits(4, 0.035, 4), 0.14, -0.2)))


def squid_chicken():
    c = squid(0.2, STEAMY, "#ffd0a0", 8, 0.95, "#ff8a2c")
    return _fit(lay(Clay(), (c, 0, 0.0, 14, 0.01), *_greenery((-0.2, 0.12), (-0.24, 0.0), (0.24, 0.1), (0.25, -0.03), size=0.08)))


def whale_bone_custard():
    bone = "#fff3da"
    c = Clay().tube([(-0.09, 0.03, 0), (0.05, 0.035, 0), (0.2, 0.02, 0)], [0.02, 0.018, 0.007], bone, 8, 0.4).ball((-0.14, 0.03, 0), (0.07, 0.035, 0.045), bone, 2, gloss=0.4).ball((-0.16, 0.052, -0.022), 0.014, "#5a3a24", 1)
    for i in range(6):
        for k in (-1, 1):
            c.tube([(-0.07 + 0.04 * i, 0.035, 0), (-0.06 + 0.04 * i, 0.05, k * (0.07 - 0.006 * i)), (-0.04 + 0.04 * i, 0.004, k * (0.11 - 0.011 * i))], [0.011, 0.01, 0.005], bone, 6, 0.4)
    return _custard("#ffd34f", "#f0b43a", (c, -0.01, 0.0, 12), (_bits(4, 0.03, 3), -0.13, -0.14), (_bits(4, 0.03, 6), 0.14, 0.13))


def flapjack_custard():
    return _custard("#ffc24a", "#f0a43a", (dumbo(0.105, "#ff9a3c", "#ff7a1c", "#ffe0b8", 8, 1.1), 0, 0.02), *[(carrot(0.034, 0.012), x, z) for x, z in ((-0.19, -0.05), (0.19, -0.05), (-0.13, 0.16), (0.13, 0.16))], bowl="#6a2f4a")


def deep_garden_custard():
    lamp = lambda: Clay().tube([(0, 0, 0), (0.01, 0.12, 0)], 0.009, "#e8a02c", 6).ball((0.012, 0.135, 0), 0.026, "#ffd23c", 2, gloss=1.0)
    return _custard("#ffdc6a", "#f0b83c", *[(broccoli(0.1 - 0.01 * i, i), x, z, 60 * i) for i, (x, z) in enumerate(((-0.1, 0.07), (0.02, 0.13), (0.12, 0.05), (-0.04, -0.02)))], (lamp(), -0.17, -0.04), (lamp(), 0.07, -0.08), (lamp(), 0.18, -0.03, 180), (boiled_egg(0.05), -0.06, -0.15), bowl="#1f5a5e")


def gulper_sausages():
    a = gulper([(-0.12, -0.12), (0.03, -0.15), (0.17, -0.08), (0.16, 0.06), (0.03, 0.1), (-0.06, 0.17), (0.06, 0.23)], 0.055, "#cf4a30", "#ffc72e", "#ffc72e")
    return _fit(lay(Clay(), (a, 0, 0), (sausage(0.2, 0.033, "#b5402a", 3), -0.17, 0.14, 60), (beans(12, 0.07, 2, "#ffc72e", 0.021), -0.24, -0.16), (beans(9, 0.05, 4, "#ffc72e", 0.021), 0.04, -0.02), (beans(8, 0.05, 6, "#ffc72e", 0.021), 0.22, 0.17)))


def tubeworm_sausages():
    c = Clay()
    for i, (x, _, z, _) in enumerate(scatter(7, 0.13, 5)):
        h = 0.15 + 0.4 * (z + 0.13) * 0.5
        c.put(tubeworm(h, 0.036, "#d9583c", "#ff8f2c", i, x), (x, 0, z))
    return _fit(lay(Clay(), (c, 0, 0.02), *[(broccoli(0.075, i), x, z, yaw) for i, (x, _, z, yaw) in enumerate(ring(8, 0.22, start=10))]))


def lantern_carrots():
    def lamp(i):  # a paper lantern: slices of carrot in ribs
        c = Clay().lathe([(0.03, 0.02), (0.075, 0.05), (0.09, 0.1), (0.075, 0.15), (0.03, 0.18), (0, 0.182)], ["#ff7a1c", "#ff9a2c", "#ff9a2c", "#ff7a1c", "#ff7a1c"], 16, gloss=0.7, wobble=lambda a, q, y: (q * (1 + 0.05 * math.cos(8 * a)), y))
        c.lathe([(0.034, 0), (0.036, 0.022), (0, 0.022)], "#4c8a3a", 10).lathe([(0.036, 0.176), (0.034, 0.198), (0, 0.2)], "#4c8a3a", 10)
        return c.tube([(0.03 * math.cos(a), 0.2 + 0.035 * math.sin(a), 0) for a in np.linspace(0, math.pi, 9)], 0.006, "#4c8a3a", 5).put(eyes(0.018, 0.05), (0, 0.12, -0.076), pitch=-50)
    return _fit(lay(Clay(), (lamp(0), -0.13, 0.03, 10), (lamp(1), 0.13, 0.03, -10), (lamp(2), 0.0, -0.09, 0, 0.0), *_greenery((-0.2, -0.14), (0.2, -0.14), (0.0, 0.15), (-0.12, 0.17), (0.12, 0.17), size=0.08)))
