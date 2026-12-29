"""What each of the dishes of Lantern Festival looks like: a light, made of what the dish is made of. Put together from lvgen.food as in
looks.py and from the flames and lamps of lights.py. x is right, z is away from the chef."""
from lvgen.dishes import food, inside, looks_highland
from lvgen.scenery import lights
from lvgen.dishes.looks_turtleback import *  # noqa: F401,F403  the parts of food.py and looks.py, and what sea animals are made of
from lvgen.dishes.looks_turtleback import (  # noqa: F401  and its helpers
    _baby_carrot, _basin, _blade, _body, _bowlful, _broth, _carrot_coin, _carrot_flower, _circle, _crumbs, _dough_rows, _drink_band, _drink_foam,
    _drink_out, _drink_seen, _drink_shine, _drink_top, _drink_wall, _drink_waves, _drumstick, _eye, _fit, _flat, _form, _fry_crumbs, _in_batter, _line,
    _little_smile, _long_body, _mushroom_cut, _normal, _on, _on_ball, _other_way_round, _prawn, _prawn_tail, _rasher, _scales, _shades, _share,
    _silver_fish, _skin, _stick, _thick_slice, _thick_slice_top, _toadstool, _tooth, _two_faced, _unit, _whole_tomato, _wing)
from lvgen.clay import GLOW, mix, rgb, rot


# ---- food on a skewer, round the z axis and 0.15 long or more, and what the other levels of the set don't cook
def _skewered_prawn(colour, tail, char=None):
    """A prawn stretched along its skewer."""
    n = 9
    z = np.linspace(-0.085, 0.07, n)
    c = Clay().tube([(0, 0.012 * math.cos(18 * q), q) for q in z], [0.03, 0.05, 0.06, 0.063, 0.063, 0.06, 0.055, 0.047, 0.036], [colour if i % 2 else mix(colour, "#fff1e2", 0.6) for i in range(n - 1)], 10, 0.45)
    for turn in range(0, 360, 60):
        c.put(Clay().leaf((0, 0.012, 0.062), 0.07, 0.044, tail, curl=0.24), roll=turn)
    for k in (-0.04, 0.0, 0.035) if char else ():
        for up in (-1, 1):
            c.ball((0, 0.006 + up * 0.059, k), (0.036, 0.007, 0.008), char, 1, yaw=20)
    return c


def _skewered_tomato(colour, char=None):
    c = Clay().ball((0, 0, 0), (0.074, 0.074, 0.078), colour, 3, gloss=0.8)
    for i in range(6):
        a = i * TAU / 6
        c.ball((0.03 * math.cos(a), 0.03 * math.sin(a), 0.07), (0.022 * abs(math.cos(a)) + 0.009, 0.022 * abs(math.sin(a)) + 0.009, 0.008), "#4f8f35", 1)
    for k in range(5) if char else ():
        a = k * TAU / 5
        c.ball((0.058 * math.cos(a), 0.058 * math.sin(a), 0.03 * (-1) ** k), 0.021, char, 1, gloss=0.2)
    return c


FRESH = dict(looks_highland.FRESH, Prawn=lambda: _skewered_prawn("#a9bac4", "#7f95a3"), Tomato=lambda: _skewered_tomato("#e23a2a"))
DONE = dict(looks_highland.DONE, Prawn=lambda: _skewered_prawn("#f2743c", "#d8401f", "#7a2c14"), Tomato=lambda: _skewered_tomato("#c8301c", "#5a1a10"))


def _carrot_fries(n=22, r=0.1, seed=6):
    c = Clay()
    for i, (x, _, z, yaw) in enumerate(scatter(n, r, seed)):
        c.ball((x, 0.018 + 0.026 * (i % 4), z), (0.014, 0.014, 0.066), ("#ff8a1c", "#f07414", "#e0641a")[i % 3], 1, box=0.7, yaw=yaw, pitch=9 * (i % 3 - 1))
    return c


PIECES["fry(Carrot)"] = _carrot_fries
inside.FRIED["Carrot"] = lambda: Clay().put(_carrot_fries(), scale=1.8)
inside.BASE["Orange"] = "#ffb347", 0.6
inside.BITS["Orange"] = lambda: lay(Clay(), *around(4, 0.17, lambda i: orange(0.075), 0.5))


# ==== 1 cakes and buns from the oven
_CAKE_CRUST, _SPONGE, _SPONGE_CUT = "#a9581a", "#eda23a", "#f9c667"  # baked golden: its foot, its side, its cut
_CAKE_CREAM = "#fff8ec"
_CHERRY_RED, _CHERRY_DARK = "#d3122e", "#8f0a20"
_CHOCOLATE, _CHOCOLATE_LIT, _CHOCOLATE_DARK = "#54290f", "#7a4120", "#341708"
_ORANGE_PEEL, _ORANGE_PULP = "#ee6c06", "#ff8f12"  # of an orange
_HONEY_LIGHT = "#ff9a0c", "#ffc02c", "#ffed9a"  # it shines: its edge, its body, its heart


def _icing_runs(*drips, base=0.0):
    """How far icing ran down in each direction (radians). drips: (direction in degrees: 0 right, -90 to the chef; how far; half its width)."""
    return lambda a: base + sum(far * math.exp(-(((math.degrees(a) - way + 180) % 360 - 180) / wide) ** 4) for way, far, wide in drips)


def _surface_seen_from(pts, colour, gloss, way):
    """A surface of points (u, v, 3) that is seen from `way`. colour: one, or rows of them."""
    pts, colour = np.asarray(pts, float), colour if isinstance(colour, str) else np.array([[rgb(q) for q in row] for row in colour])
    if (np.cross(np.gradient(pts, axis=1), np.gradient(pts, axis=0)).sum((0, 1)) * way).sum() < 0:
        pts, colour = pts[::-1], colour if isinstance(colour, str) else colour[::-1]
    return Clay().grid(pts, colour, gloss)


def _glossy_cherry(r=0.038, stalk=1):
    """A glossy cherry. stalk: which way it bends, 0 for none."""
    c = Clay().ball((0, r * 0.95, 0), (r, r * 0.95, r), _CHERRY_RED, 2, gloss=1.0).ball((-r * 0.36, r * 1.52, -r * 0.48), (r * 0.2, r * 0.17, r * 0.15), "#ffc2c8", 1, gloss=0.5)
    return c.tube([(0, r * 1.7, 0), (stalk * r * 0.25, r * 2.5, r * 0.25), (stalk * r * 0.9, r * 3.2, r * 0.4)], [r * 0.09, r * 0.09, r * 0.13], "#5f9a34", 5, 0.4) if stalk else c


def _orange_wheel(r=0.06, h=0.016, shine=False, n=20):
    """A slice of orange lying down, eight wedges. shine: light falls through it."""
    c, n = Clay(), fewer(n)
    c.lathe([(r * 0.95, 0), (r, h * 0.35), (r, h * 0.75), (r * 0.94, h), (r * 0.86, h), (0, h)], [_ORANGE_PEEL, _ORANGE_PEEL, _ORANGE_PEEL, "#ffa648", "#ffddaa"], n, gloss=0.12)
    for i in range(8):
        a, w = i * TAU / 8, TAU / 16 * 0.84
        p = [(r * k * math.cos(a + b), h + r * 0.02, r * k * math.sin(a + b)) for k, b in ((0.12, 0), (0.78, -w), (0.84, 0), (0.78, w))]
        c.add([[p[0], p[1], p[2]], [p[0], p[2], p[3]]], [[(0, 1, 0)] * 3] * 2, ["#ffb01f", "#ff930f"] if shine else [_ORANGE_PULP, "#f07c08"], GLOW if shine else 0.12)
    return c


# ---- the dishes
def _striped_candle(h=0.1, r=0.028, seed=0, size=1.2):
    """A white birthday candle with a cherry-red stripe round it, burning."""
    c, t = lights.candle(h, r, "#fff6ea", 0, seed, size=size), np.linspace(0, 1, 26 if not clay.LOD else 17)
    a = -0.6 + t * TAU * 1.75
    return c.tube(np.stack([r * np.cos(a), h * (0.04 + 0.66 * t), r * np.sin(a)], 1), r * 0.27, "#e01832", 5, 0.6)


def candle_cake():
    r, h = 0.267, 0.115
    n = fewer(56)
    c = Clay().lathe([(r * 0.97, 0), (r, 0.012), (r, 0.042), (r + 0.004, 0.047), (r + 0.004, 0.058), (r, 0.063), (r, h)], [_CAKE_CRUST, _SPONGE, _CHERRY_RED, _CHERRY_RED, _CHERRY_RED, _SPONGE_CUT], n, gloss=0.25)
    run = _icing_runs((-162, 0.044, 10), (-137, 0.02, 10), (-112, 0.056, 10), (-88, 0.018, 10), (-63, 0.05, 10), (-38, 0.022, 10), (-14, 0.046, 10), (11, 0.03, 10), (169, 0.024, 10))
    ice = lambda a, q, y: (q, y - run(a)) if y < h - 0.012 else (q, y)
    c.lathe([(r, h - 0.026), (r + 0.013, h - 0.02), (r + 0.015, h - 0.004), (r + 0.004, h + 0.012), (r * 0.9, h + 0.018), (r * 0.78, h + 0.012), (r * 0.76, h + 0.002)], _CAKE_CREAM, 96 if not clay.LOD else 64, gloss=0.6, wobble=ice)
    c = lights.lit(c, (0, h + 0.1, 0.0), 0.29, "#ffb04a", 0.8)
    c.lathe([(r * 0.78, h + 0.004), (r * 0.63, h + 0.007), (r * 0.47, h + 0.008), (r * 0.29, h + 0.008), (0, h + 0.008)], ["#8f0a20", "#b0101f", "#d0281c", "#ee4c1e"], n, gloss=1.0)
    for i in range(9):
        a = math.radians(-90 + i * 40)
        c.put(lights.lit(_glossy_cherry(0.037, (-1) ** i), (-0.7 * r * math.cos(a), 0.1, -0.7 * r * math.sin(a)), 0.24, "#ff9a3a", 0.5), (r * 0.87 * math.cos(a), h + 0.012, r * 0.87 * math.sin(a)))
    for x, z, high, seed in ((0, 0.085, 0.1, 1), (-0.1, -0.015, 0.085, 2), (0.1, -0.015, 0.085, 5)):
        c.put(_striped_candle(high, 0.031, seed, 1.12), (x, h + 0.006, z))
    return c


def _sun_tart_wedge(r0, r1, half, high=0.036, peel=0.01, pith=0.006, puff=0.03):
    """A wedge of orange as a ray along +z from r0 to r1: peel, white pith, in it the pulp, swelling with juice."""
    t = np.linspace(0, 1, 15 if not clay.LOD else 8) ** 0.9
    flat, w = 0 * t + high, half * (1 - t) ** 0.84
    white, pulp = np.maximum(w - peel, 0), np.maximum(w - peel - pith, 0)
    fat, bulge = puff * np.minimum(1, pulp / 0.05), ((0, 0.35, 0.7, 0.9, 1), (1.0, 0.92, 0.62, 0.3, 0))
    cross = [(pulp * k, flat + fat * up) for k, up in zip(*bulge)] + [(white, flat), (np.maximum(w - peel * 0.4, 0), flat * 0.97), (w, flat * 0.7), (w, flat * 0.25), (w * 0.9, 0 * t)]
    tones, c = ["#ff8208", "#ff7600", "#fa6800", "#ee5a00", "#ffe2b0", "#ff7c0a", "#fb6c02", "#ec5c00", "#cc4c00"], Clay()
    for s in (-1, 1):
        c.put(_surface_seen_from([np.stack([s * x, y, r0 + (r1 - r0) * t], 1) for x, y in cross], [[q] * (len(t) - 1) for q in tones], 0.4, (0, 1, 0)))
    for k, u, ln in ((0, 0.5, 0.28), (-0.36, 0.3, 0.26), (0.36, 0.3, 0.26), (-0.72, 0.18, 0.24), (0.72, 0.18, 0.24), (0, 0.2, 0.22))[:3 if clay.LOD else 6]:
        v = u + ln * np.array((0, 0.3, 0.7, 1))
        c.tube(np.stack([k * np.interp(v, t, pulp), high - 0.004 + np.interp(v, t, fat) * np.interp(abs(k), *bulge), r0 + (r1 - r0) * v], 1), [0.0008, 0.0066, 0.0053, 0.0008], "#ffa02c", 4 if clay.LOD else 6, 0.4)
    return c


def _sun_tart_shade(w=0.12, h=0.088):
    """The right half of its sunglasses, lying on y = 0, its middle at x = 0."""
    line = _smooth_outline([(-0.45 * w, 0.46 * h), (0.55 * w, 0.58 * h), (0.52 * w, -0.05 * h), (0.24 * w, -0.52 * h), (-0.2 * w, -0.52 * h), (-0.47 * w, -0.1 * h)], fewer(44), 0.018)
    c = _dough_rows(line, (0, 0), [(-0.03, 0), (-0.05, 0.012), (0.02, 0.02), (0.13, 0.02), (0.17, 0.014)], ["#0a0812", "#110e20", "#221d3a", "#0c0a18"], 0.35)
    c.put(_dough_rows(line, (0, 0), [(0.15, 0.014), (1, 0.015)], "#120e28", GLOW)).put(_dough_rows(line * (0.72, 0.5) + (0, -0.15 * h), (0, -0.15 * h), [(0, 0.0165), (1, 0.017)], "#2a2160", GLOW))
    for x, q in ((-0.1, 0.085), (0.17, 0.035)):
        c.put(_inside_of([((x + a) * w, b * h) for a, b in ((-q - 0.12, -0.26), (q - 0.12, -0.26), (q + 0.1, 0.28), (-q + 0.1, 0.28))], 0.019, "#9cc0ff", GLOW))
    return c.tube([(0.056, 0.012, 0.038), (0.086, 0.006, 0.042), (0.108, -0.012, 0.045)], 0.0085, "#110e20", 8, 0.4)


def sun_tart():
    """The sun on its holiday: custard in a crust, wedges of orange for rays, dark glasses and a broad grin."""
    c, r, b = Clay(), 0.184, np.linspace(-1, 1, fewer(23))
    for i in range(8):
        c.put(_sun_tart_wedge(0.15, 0.338, 0.084), yaw=(i + 0.5) * 45)
    c = lights.lit(c, (0, 0.14, 0), 0.25, "#ff9a1c", 0.4)
    c.lathe([(r * 0.93, 0.0), (r * 1.02, 0.03), (r * 1.03, 0.055), (r * 0.98, 0.07), (r * 0.9, 0.066)], ["#8f470f", "#b5651c", "#d98a30", "#b5651c"], 96 if not clay.LOD else 48, gloss=0.4, wobble=lambda a, q, y: (q * (1 + 0.018 * math.cos(24 * a)), y))
    c.lathe([(r * 0.92, 0.06), (r * 0.8, 0.078), (r * 0.6, 0.088), (r * 0.3, 0.094), (0, 0.095)], ["#ffa514", "#ffc423", "#ffdb4a", "#ffe97e"], fewer(48), gloss=GLOW)
    face, shade = Clay().tube([(-0.026, 0.014, 0.062), (0, 0.018, 0.068), (0.026, 0.014, 0.062)], 0.0095, "#110e20", 8, 0.4), _sun_tart_shade()
    face.put(shade, (0.074, 0, 0.04)).put(_other_way_round(shade), (-0.074, 0, 0.04))
    lip = lambda wide, z, deep, k: np.stack([wide * b, z + 0.034 * b ** 2 - deep * (1 - np.abs(b) ** k)], 1)
    for wide, z, deep, k, y, tone in ((0.098, -0.062, 0.066, 2.6, 0.004, "#7a1c14"), (0.088, -0.066, 0.026, 6, 0.006, "#ffffff")):  # the mouth, the teeth in it
        face.put(_inside_of(np.concatenate([lip(wide, z, deep, k), lip(wide, z, 0, k)[1:-1][::-1]]), y, tone, GLOW))
    c.put(face, (0, 0.094, 0.0), pitch=-3)
    return _fit(Clay().put(Clay().put(c, yaw=-7), pitch=-28))


def _glaze_tongues(q, *spots, wide=0.05):
    """A smooth line with round tongues: spots (place, how long)."""
    return sum(far * np.exp(-(((q - at) / wide) ** 4)) for at, far in spots)


def _honey_drop(length=0.07, r=0.02):
    """A shining drop that hangs from the origin towards the chef."""
    t = np.linspace(0, 1, 10)
    fat = lambda k: np.append(r * k * (0.14 + 0.86 * np.clip((t[:-1] - 0.25) / 0.45, 0, 1) ** 1.5) * np.sqrt(np.clip((1 - t[:-1]) / 0.3, 0.02, 1)), 0.0006)
    way = lambda up, z0, z1: np.stack([0 * t, r + up + 0 * t, -(z0 + (z1 - z0) * t)], 1)
    c = Clay().tube(way(0, 0, length), fat(1), _HONEY_LIGHT[0], fewer(12), GLOW, cap=False).tube(way(r * 0.4, length * 0.3, length * 0.97), fat(0.74), _HONEY_LIGHT[1], fewer(10), GLOW, cap=False)
    return c.ball((-r * 0.12, r * 1.75, -length * 0.76), (r * 0.36, r * 0.36, r * 0.5), "#fffbe0", 1, gloss=GLOW)


def _croissant_skin(big=0.2, fat=0.11):
    """The skin of a crescent open to the right: at(q, th, off, grow), q from -1 (the upper horn) to 1 (the lower one), th 0 outside, a quarter turn on top, a half turn inside."""
    def at(q, th, off=0.0, grow=1.0):
        q, th = np.broadcast_arrays(np.asarray(q, float), np.asarray(th, float))
        slim = fat * np.maximum(1 - np.abs(q) ** 2.2, 0) ** 0.75
        a, r = math.pi + q * 2.15, slim * grow + off
        way = np.stack([np.cos(a), 0 * a, np.sin(a)], -1)
        return way * (big + (r * np.cos(th))[..., None]) + np.stack([0 * a, slim * 0.86 + 0.004 + r * np.sin(th) * 0.95, 0 * a], -1)
    return at


def _croissant_dough(at, sides=15):
    """The dough of a croissant: the middle roll lies on top, from there each next one looks out from under the last."""
    steps, lift, tone = [0.0, 0.14, 0.27, 0.287], [1.0, 1.0, 1.035, 0.9], ["#eb9a2e", "#f4ab3e", "#a5521a"]
    for k in range(4):
        a = 0.287 + 0.165 * k
        steps += [a + 0.165 * q for q in (0.12, 0.45, 0.86, 1.0)]
        lift += [0.93, 0.99, 1.045, 0.86]
        tone += ["#cf7a26", "#eb9a2e", "#fbc060", "#98470f"]
    steps, lift = [min(q, 0.93) for q in steps] + [0.975, 1.0], lift + [0.9, 1.0]
    tone += ["#c06a1e", "#a5521a"]
    s, up = np.array([-q for q in steps[:0:-1]] + steps), np.array(lift[:0:-1] + lift)
    th = np.linspace(-0.7, math.pi + 0.7, fewer(sides))
    return _surface_seen_from(np.stack([at(s, b, 0, up) for b in th]), [tone[::-1] + tone] * (len(th) - 1), 0.75, (0, 1, 0))


def moon_croissant():
    at = _croissant_skin()
    c = _croissant_dough(at)
    q = np.linspace(-0.97, 0.06, 44 if not clay.LOD else 30)
    end = np.sqrt(np.clip((0.06 - q) / 0.3, 0, 1))
    drip = _glaze_tongues(q, (-0.75, 0.7), (-0.55, 0.95), (-0.37, 0.6), (-0.21, 0.3), wide=0.055)
    for colour, inside_, off, grow in (("#f98a00", 0.0, 0.007, 1.03), (_HONEY_LIGHT[1], 0.27, 0.013, 1.04)):
        hi, lo = 0.75 + (1.0 + drip - inside_) * end, 0.75 - (1.35 - inside_ * 0.8) * end
        rows = [[at(b, l + (h - l) * v, off * (0.15 if v in (0, 1) else 1), grow) for b, l, h in zip(q, lo, hi)] for v in (0, 0.06, 0.3, 0.65, 0.94, 1)]
        c.put(_surface_seen_from(rows, colour, GLOW, (0, 1, 0)))
    q = np.linspace(-0.86, -0.12, 24)
    wide = 0.26 * np.sqrt(np.clip(1 - ((q + 0.49) / 0.37) ** 2, 0, 1)) + 0.001
    c.put(_surface_seen_from([[at(b, 1.02 + 0.2 * b + v * w, 0.018 * (1 - 0.3 * v * v), 1.045) for b, w in zip(q, wide)] for v in (-1, 0, 1)], _HONEY_LIGHT[2], GLOW, (0, 1, 0)))
    for x, long, r in ((-0.75, 0.08, 0.021), (-0.55, 0.12, 0.026), (-0.37, 0.075, 0.019)):
        m = at(x, 2.75)
        c.put(_honey_drop(long, r), (m[0], 0.012, m[2] + 0.012))

    def top(x, z, off=0.0):
        """The spot on the dough above (x, z)."""
        r = 0.11 * max(0.0, 1 - abs((math.pi - abs(math.atan2(z, x))) / 2.15) ** 2.2) ** 0.75
        return np.array((x, r * 0.86 + 0.004 + 0.95 * math.sqrt(max(0.0, r * r - (math.hypot(x, z) - 0.2) ** 2)) + off, z))
    line = lambda pts, r=0.0066: c.tube([top(x, z, 0.002) for x, z in curve(pts, 11)], r, "#6b2c10", 6, 0.5)
    line([(-0.215, 0.026), (-0.185, 0.003), (-0.15, 0.0), (-0.122, 0.022)])  # it is asleep
    for x, z, dx in ((-0.2, 0.012, -0.012), (-0.168, -0.001, -0.004), (-0.136, 0.008, 0.008)):
        line([(x, z), (x + dx * 0.6, z - 0.012), (x + dx, z - 0.022)], 0.0048)
    line([(-0.195, -0.055), (-0.165, -0.078), (-0.13, -0.074), (-0.108, -0.05)])
    c.ball(top(-0.225, -0.035, -0.003), (0.02, 0.008, 0.015), "#ff7a4a", 2, gloss=0.3, roll=20)
    c = Clay().put(c, yaw=8)
    for x, z, r, turn in ((0.13, -0.05, 0.062, 0.2), (0.225, 0.045, 0.045, -0.25)):
        c.put(lights.star(r, 0.03, _HONEY_LIGHT, turn=turn), (x, 0.02, z), pitch=-24)
    for x, z, r in ((0.04, -0.24, 0.05), (0.115, -0.225, 0.065), (0.19, -0.215, 0.055), (0.25, -0.2, 0.038), (0.09, -0.275, 0.036), (0.16, -0.265, 0.042)):
        c.ball((x, r * 0.62, z), (r, r * 0.8, r * 0.85), "#f4f7ff", 2, gloss=0.4)
    return _fit(c)


def _lava_stream(at, ways, wide, n=16):
    """Jam that runs down a slope at(angle, share of the way down, off): dark at its edges, its middle shines. ways: (share, angle) from above to below."""
    k, t = curve(ways, n), np.linspace(0, 1, n)
    w = wide * (0.8 + 0.2 * np.cos(t * 9)) * np.sqrt(np.clip((1 - t) * 6, 0, 1))
    w[-1] = 0.0005
    pts = np.array([[at(a + v * q / 0.2, s, 0.002 + 0.02 * (1 - v * v) ** 0.7) for v in (-1, -0.72, -0.42, -0.17, 0.17, 0.42, 0.72, 1)] for (s, a), q in zip(k, w)])
    c = Clay()
    for i, (colour, gloss) in enumerate(((_CHERRY_RED, 1.0), ("#ff3a14", GLOW), ("#ff8a1c", GLOW), ("#ffe05a", GLOW), ("#ff8a1c", GLOW), ("#ff3a14", GLOW), (_CHERRY_RED, 1.0))):
        c.put(_surface_seen_from(pts[:, i:i + 2], colour, gloss, (0, 1, -0.5)))
    return c


def _three_tongued_fire(w=0.1, h=0.17, colours=("#ff4a14", "#ffa01c", "#ffe98a")):
    """A fire that stands on y = 0 and looks to the chef, from behind it is the same: 2.3 w wide, three smooth shapes, each brighter one smaller and a little nearer."""
    way = [(0, 0), (0.94, -0.02), (0.98, 0.34), (1.02, 0.54), (0.86, 0.8), (0.82, 0.6), (0.58, 0.52), (0.62, 0.86), (0.1, 1.12), (0.2, 0.82), (-0.3, 0.55), (-0.5, 0.66), (-0.6, 0.94), (-1.04, 0.66), (-0.98, 0.34), (-0.94, -0.02), (0, 0)]
    t = np.linspace(0, 1, 7 if not clay.LOD else 4, endpoint=False)[:, None]
    line = np.concatenate([(1 - t) ** 2 * a + 2 * t * (1 - t) * b + t ** 2 * e for a, b, e in (np.array(way[i:i + 3]) for i in range(0, 16, 2))])
    c = Clay()
    for i, (colour, k) in enumerate(zip(colours, (1, 0.68, 0.36))):
        c.put(_flat_light(line * k * (w, h) + (0, 0.05 * i * h), colour, 0.012 + 0.004 * i))
    return c


def volcano_cake():
    top = 0.215
    prof = curve([(0.09, top), (0.11, top + 0.004), (0.125, top - 0.03), (0.143, 0.14), (0.17, 0.09), (0.202, 0.044), (0.228, 0.012), (0.23, 0)], 15)
    ridge = lambda a: math.cos(9 * a + 0.5 * math.sin(2 * a + 1))

    def at(a, t, off=0.0):
        r, y = (float(np.interp(t, np.linspace(0, 1, 15), prof[:, i])) for i in (0, 1))
        r = r * (1 + 0.075 * ridge(a) * t ** 0.7) + off * 0.7
        return np.array((r * math.cos(a), y + off * 0.7, r * math.sin(a)))
    n = 72 if not clay.LOD else 54
    way, down = np.linspace(0, TAU, n, endpoint=False), np.linspace(1, 0, 12)
    tones = [("#33160a", "#47200d", "#5c2c12"), ("#3b1a0b", "#522610", "#6d3718"), ("#3b1a0b", "#522610", "#74401d")]
    tone = lambda a, j: "#8a3a18" if j > 9 else "#6a2e13" if j == 9 else tones[min(2, j // 3)][0 if ridge(a) < -0.45 else 2 if ridge(a) > 0.45 else 1]
    c = Clay().grid([[at(a, t) for t in down] for a in way], [[rgb(tone(a + TAU / n / 2, j)) for j in range(11)] for a in way], 0.6, wrap_u=True)
    c.lathe([(0.092, top), (0.074, top - 0.03)], "#a5421a", n)
    c.lathe([(0.087, top - 0.02), (0.066, top - 0.01), (0.035, top - 0.003), (0, top)], ["#ff3a14", "#ff8a1c", "#ffe05a"], fewer(24), gloss=GLOW)
    for ways, wide in ((((0.0, -1.5), (0.3, -1.68), (0.6, -1.45), (0.97, -1.62)), 0.045), (((0.0, -2.55), (0.35, -2.72), (0.78, -2.5)), 0.036), (((0.0, -0.55), (0.35, -0.72), (0.86, -0.5)), 0.037), (((0, 0.9), (0.6, 0.8)), 0.03), (((0, 2.4), (0.6, 2.5)), 0.03)):
        c.put(_lava_stream(at, ways, wide))
    c.put(_three_tongued_fire(0.092, 0.175), (0, top - 0.022, -0.012), pitch=36)
    for i, a in enumerate((-155, -123, -57, -25, 8, 174)):
        a = math.radians(a)
        c.put(lights.lit(_glossy_cherry(0.048, (-1) ** i), (-0.12 * math.cos(a), 0.12, -0.12 * math.sin(a)), 0.22, "#ff8a2a", 0.6), (0.277 * math.cos(a), 0, 0.277 * math.sin(a)))
    return c


def _flat_light(points, colour, thick=0.0006):
    """A flat shape of light in the plane z = 0, seen from both sides: its outline (x, y) round its middle. thick: half of how deep it is, with an edge if it can be seen."""
    p = np.asarray(points, float)
    m, c, q = p.mean(0), Clay(), np.roll(p, -1, 0)
    for z in (-thick, thick):
        c.add([[(*m, z), (*a, z), (*b, z)] for a, b in zip(p, q)], [[(0, 0, z)] * 3] * len(p), colour, GLOW)
    if thick > 0.002:
        c.grid(np.array([[(*a, thick), (*a, -thick)] for a in p]), colour, GLOW, wrap_u=True)
    return c


def _lighthouse_beam(side, length=0.24, near=0.02, far=0.066, colours=lights.GOLD):
    """A cone of light to one side of a lamp at the origin, in three tones."""
    c = Clay()
    for i, (colour, k, q) in enumerate(zip(colours, (1, 0.7, 0.36), (1, 0.94, 0.84))):
        a, x, b = near * k, side * length * q, far * k
        beam = _flat_light([(0, -a), (x, -b), (x + side * 0.014, -b * 0.5), (x + side * 0.02, 0), (x + side * 0.014, b * 0.5), (x, b), (0, a)], colour)
        c.put(beam, (0, 0, -0.004 * i)).put(beam, (0, 0, 0.004 * i))
    return c


def lighthouse_cake():
    n, t = fewer(36), Clay()
    wide = lambda y: 0.13 - 0.18 * y
    ys = np.linspace(0.015, 0.2, 6)
    for i, (a, b) in enumerate(zip(ys, ys[1:])):
        t.lathe([(wide(a) - 0.003, a), (wide(a) + 0.005, a + 0.006), (wide(b) + 0.005, b - 0.005), (wide(b) - 0.003, b)], _CAKE_CREAM if i % 2 == 0 else "#dc1631", n, gloss=0.7)
    t.lathe([(0.075, 0.19), (0.114, 0.201), (0.119, 0.211), (0.114, 0.22), (0.04, 0.221)], ["#c97a24", _SPONGE, _SPONGE_CUT, "#ffd98a"], n, gloss=0.4)
    t.lathe([(0.06, 0.219), (0.066, 0.235), (0.066, 0.272), (0.06, 0.29)], [lights.GOLD[0], lights.GOLD[1], lights.GOLD[0]], n, gloss=GLOW).ball((0, 0.252, -0.036), (0.04, 0.028, 0.038), lights.GOLD[2], 2, gloss=GLOW)
    for a in (-155, -115, -65, -25, 90):
        a = math.radians(a)
        t.tube([(0.072 * math.cos(a), 0.22, 0.072 * math.sin(a)), (0.072 * math.cos(a), 0.29, 0.072 * math.sin(a))], 0.0055, _CHERRY_DARK, 5)
    t.put(_glossy_cherry(0.076, 0), (0, 0.276, 0), scale=(1.08, 0.86, 1.08)).tube([(0, 0.405, 0), (0.014, 0.432, 0.0), (0.05, 0.445, 0.0)], [0.0065, 0.0065, 0.0095], "#5f9a34", 6, 0.4)
    for side in (-1, 1):
        t.put(_lighthouse_beam(side, 0.27, 0.024, 0.074), (side * 0.055, 0.255, 0))
    for y in (0.07, 0.144):
        t.put(lights.window(0.042, 0.054), (0, y - 0.026, -wide(y) - 0.007), pitch=-10)
    c, a = Clay(), np.arange(72) * TAU / 72
    for r, y, h, colour, k in ((0.3, 0, 0.036, "#5fb4ea", 9), (0.232, 0.026, 0.03, "#9ad6f6", 8), (0.172, 0.042, 0.034, _SPONGE, 6)):
        q = r * (1 + 0.05 * np.sin(k * a + r * 40))
        edge = np.stack([q * np.cos(a), q * np.sin(a) * 0.8], 1)
        c.put(_dough_rows(edge, (0, 0), [(0.05, y), (0, y + h * 0.4), (0.03, y + h * 0.8), (0.1, y + h), (1, y + h * 1.1)], colour, 0.6))
        if k > 6:
            c.tube([(x, y + h * 0.78, z) for x, z in np.concatenate([edge, edge[:1]])], 0.0125, _CAKE_CREAM, 6, 0.6, cap=False)
    c = lights.lit(c, (0, 0.27, 0.0), 0.3, "#ffd070", 0.6)
    c.put(t, (0, 0.045, -0.02), pitch=31)
    return _fit(c.put(_glossy_cherry(0.055), (-0.155, 0.055, -0.1)).put(_glossy_cherry(0.048, -1), (0.16, 0.055, -0.095)))


def _rounded_square(half, n=40, power=8):
    """A square with round corners, anticlockwise from above."""
    a = np.arange(n) * TAU / n
    f = half / (np.abs(np.cos(a)) ** power + np.abs(np.sin(a)) ** power) ** (1 / power)
    return np.stack([f * np.cos(a), f * np.sin(a)], 1)


def _flame_behind_glass(w=0.05, h=0.13, colours=("#ffb52a", "#ffe162", "#fffbd6")):
    """A flame drawn flat, as wide as 2 w, in three tones; it stands on y = 0 and looks to the chef."""
    line = curve([(0, 0), (0.5, 0.03), (0.86, 0.2), (0.9, 0.42), (0.62, 0.66), (0.34, 0.83), (0.2, 1.06), (0.02, 0.86), (-0.3, 0.68), (-0.78, 0.46), (-0.88, 0.22), (-0.5, 0.03)], 30, True)
    c = Clay()
    for i, (colour, k) in enumerate(zip(colours, (1, 0.7, 0.4))):
        c.put(_flat_light([(x * w * k, h * (0.07 * i + y * k)) for x, y in line], colour), (0, 0, -0.0035 * i))
    return c


def _whole_orange(r=0.06):
    """An orange with a leaf."""
    c = Clay().ball((0, r * 0.94, 0), (r, r * 0.94, r), "#f98a14", 3, gloss=0.6)
    c.ball((r * 0.1, r * 1.84, r * 0.1), (r * 0.16, r * 0.07, r * 0.16), "#5c8f2c", 1)
    return c.leaf((r * 0.1, r * 1.84, r * 0.1), r * 1.1, r * 0.62, "#4fa838", yaw=70, pitch=-20, curl=0.3)


def chocolate_lantern():
    c = Clay().put(_dough_rows(_rounded_square(0.14), (0, 0), [(0.06, 0), (0, 0.008), (0, 0.03), (0.1, 0.032)], [_CAKE_CRUST, _SPONGE, _SPONGE], 0.3))
    c.put(_dough_rows(_rounded_square(0.134), (0, 0), [(-0.05, 0.024), (-0.06, 0.034), (0.0, 0.046), (0.1, 0.05), (1, 0.05)], [_CHOCOLATE, _CHOCOLATE, _CHOCOLATE_LIT, _CHOCOLATE], 0.8))
    c.put(_dough_rows(_rounded_square(0.1, power=12), (0, 0), [(0, 0.048), (0, 0.24)], "#ff6a0c", GLOW))
    b = np.arange(24) * TAU / 24
    round_ = lambda w, h: [(w * np.sign(math.cos(v)) * abs(math.cos(v)) ** 0.55, h * np.sign(math.sin(v)) * abs(math.sin(v)) ** 0.55) for v in b]
    for turn in (0, 90, 180, 270):
        pane = Clay().put(_flat_light(round_(0.081, 0.083), "#ff8f17"), (0, 0.142, 0)).put(_flame_behind_glass(0.06, 0.15), (0, 0.062, -0.003))
        c.put(Clay().put(pane, (0, 0, -0.1015)), yaw=turn)
        c.put(Clay().tube([(0.111, 0.045, 0.111), (0.111, 0.246, 0.111)], 0.0175, _CHOCOLATE, fewer(10), 0.8).ball((0.111, 0.052, 0.111), 0.026, _CHOCOLATE_LIT, 1, gloss=0.8), yaw=turn)
    c.put(_dough_rows(_rounded_square(0.156), (0, 0), [(0.2, 0.226), (0, 0.234), (-0.02, 0.245), (0.02, 0.257), (0.3, 0.27), (0.6, 0.29), (0.72, 0.306), (1, 0.31)], [_CHOCOLATE_DARK, _CHOCOLATE, _CHOCOLATE_LIT, _CHOCOLATE, _CHOCOLATE, _CHOCOLATE, _CHOCOLATE], 0.8))
    c.lathe([(0.046, 0.296), (0.046, 0.316), (0.063, 0.32), (0.063, 0.332), (0.036, 0.341), (0, 0.343)], [_CHOCOLATE, _CHOCOLATE_LIT, _CHOCOLATE_LIT, _CHOCOLATE_LIT, _CHOCOLATE], fewer(20), gloss=0.8)
    c.tube([(0.043 * math.cos(v), 0.364 + 0.043 * math.sin(v), 0) for v in np.linspace(-0.5 * math.pi, 1.5 * math.pi, 19)], 0.0135, "#f0a63a", 8, 0.6, cap=False)
    c = lights.lit(Clay().put(c, yaw=20), (0, 0.1, -0.2), 0.2, "#ff8a1c", 0.8)
    c = Clay().put(_seen_lower(c, 20, 0.6), (0, 0, 0.05))
    c.put(_whole_orange(0.082), (0.23, 0, -0.07), yaw=10)
    for i, (x, z, yaw) in enumerate(((-0.225, -0.05, -34), (-0.165, -0.125, -16), (-0.08, -0.17, 0))):
        c.put(_orange_wheel(0.09, 0.019, n=22), (x, 0.032 + 0.006 * i, z), yaw=yaw, pitch=-22)
    return _fit(c)


TALL = 0.46  # what is slender would be tiny on the plate at the usual height


def _seen_lower(c, up, tall):
    """An upright model as the chef would see it from only `up` degrees above the table: what is above its foot leans away from him, its foot stays flat on the plate. tall: the share of its height that is left."""
    s, t = math.sin(math.radians(up)) / _TO_CHEF[1], (math.cos(math.radians(up)) + tall * _TO_CHEF[2]) / _TO_CHEF[1]
    m, (p, n, col, g), out = np.array([[1, 0, 0], [0, tall, t], [0, 0, s]]), c.arrays(), Clay()
    out.p, out.n, out.c, out.g = [p @ m], [_unit(n @ np.linalg.inv(m).T)], [col], [g]
    return out


# ---- firefly_muffins
def _chocolate_drop(r):
    """A drop of chocolate as it is baked into biscuits: round, with a point."""
    return Clay().lathe([(r, -r * 0.3), (r, r * 0.2), (r * 0.78, r * 0.62), (r * 0.34, r * 0.95), (0, r * 1.25)], [_CHOCOLATE, _CHOCOLATE, _CHOCOLATE_LIT, _CHOCOLATE_LIT], fewer(14), gloss=0.5)


def _golden_muffin(r=0.28, high=0.15):
    """A golden muffin with large drops of chocolate, r wide; high: its cup of pleated paper. A lamp shines on its front."""
    c, dome, k = Clay(), np.array((r, r * 0.5, r)), 18
    a = np.arange(2 * k) * TAU / (2 * k)
    fold, tones = np.tile((1.03, 0.97), k), ("#3152ad", "#223a86") if food.DISHES else ("#d99a42", "#c07c2c")
    c.grid([[(r * q * f * math.cos(b), y, r * q * f * math.sin(b)) for q, y in ((0.7, 0), (0.9, high))] for b, f in zip(a, fold)], [[rgb(tones[i % 2])] for i in range(2 * k)], 0.3, wrap_u=True)
    side = [(0.84, -0.12), (0.97, -0.07), (1.0, 0.08), (0.95, 0.31), (0.8, 0.6), (0.55, 0.835), (0.28, 0.96), (0, 1.0)]
    c.lathe([(r * q, high + dome[1] * y) for q, y in side], ["#7a3a12", "#9a5118", "#ad6120", "#b96c26", "#c0752c", "#c0752c", "#c0752c"], fewer(40), gloss=0.4)
    light = Clay().lathe([(0.225, 0), (0.22, 0.003), (0.195, 0.004), (0.17, 0.005), (0.145, 0.006), (0.09, 0.006), (0, 0.006)], ["#c97d2c", "#c97d2c", "#d98f34", "#eba53c", "#ffbe48", "#ffbe48"], fewer(40), gloss=0.4)
    c.put(_pressed_on(light, (0, high, 0), dome * 1.01, 0, 50))
    for turn, up in ((-64, 30), (-46, 7), (-19, 0), (12, 7), (39, 1), (58, 22)):
        _on_ball(c, _chocolate_drop(r * 0.14), (0, high, 0), dome * 1.02, turn, up)
    return c


def _sitting_firefly(lamp=0.12):
    """A firefly of chocolate as it sits before the chef, the middle of its tail at 0: that is a round lamp, its wings are two slices of apple."""
    c, tones = Clay(), ("#ff8a0a", "#ffd42e", "#fffbd0")
    c.put(_shining_ball((lamp, lamp * 1.06, lamp), tones, (0.36, 0.76), up=26, n=36))
    c.lathe([(0.093, 0.074), (0.1, 0.086), (0.086, 0.12), (0.05, 0.135)], _CHOCOLATE, fewer(28), gloss=0.6)
    y = 0.185
    c.ball((0, y, 0), (0.11, 0.098, 0.095), _CHOCOLATE_LIT, 3, gloss=0.6)
    c.put(eyes(0.048, 0.104), (0, y - 0.02, -0.066), pitch=-8).put(smile(0.075, "#ffd9b0", 0.0062), (0, y - 0.045, -0.088), pitch=-58)
    for k in (-1, 1):
        c.tube(curve([(k * 0.03, y + 0.08, 0), (k * 0.045, y + 0.135, 0), (k * 0.09, y + 0.16, 0)], 7), 0.0095, _CHOCOLATE, 6, 0.6).ball((k * 0.097, y + 0.163, 0), 0.024, tones[1], 2, gloss=GLOW)
    wing = Clay().put(_two_faced(_apple_half_slice(0.14, "#dc1f2e", 0.02)), (0.14, 0, 0), yaw=180, scale=(1.08, 1, 0.92))
    wing = Clay().put(Clay().put(wing, yaw=-36), (0.03, y - 0.085, 0.045), pitch=-64)
    return c.put(wing).put(_other_way_round(wing))


# ---- carousel_cake
def _milk_seahorse(size=0.3):
    """It looks to the left and stands on y = 0, its flat side to the chef: milk white, its mane is orange."""
    k = curve([(-0.02, 0.86, 0.12), (0.1, 0.76, 0.12), (0.09, 0.62, 0.14), (0.01, 0.46, 0.175), (0.05, 0.3, 0.135), (0.13, 0.17, 0.095), (0.09, 0.06, 0.07), (-0.04, 0.045, 0.06), (-0.11, 0.13, 0.046), (-0.03, 0.18, 0.03)], 27)
    r = k[:, 2] * np.where(np.arange(27) % 2, 1.05, 0.95)
    c = Clay().tube([(x, y, 0) for x, y, _ in k], r, [("#f1e9dd", "#ddd0be")[i % 2] for i in range(27)], fewer(12), 0.4)
    c.tube([(-0.02, 0.86, 0), (-0.18, 0.79, 0), (-0.28, 0.735, 0), (-0.32, 0.715, 0)], [0.11, 0.076, 0.064, 0.08], "#f1e9dd", fewer(10), 0.4)
    for x, y, a, q in ((-0.04, 0.95, 105, 0.9), (0.08, 0.93, 72, 1.15), (0.18, 0.84, 38, 1.2), (0.22, 0.7, 8, 1.1), (0.2, 0.56, -12, 0.9)):
        d = np.array((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
        c.tube([np.array((x, y, 0)) - d * 0.06, np.array((x, y, 0)) + d * 0.05 * q, np.array((x, y, 0)) + d * 0.16 * q], [0.085 * q, 0.062 * q, 0.008], "#ff7a0a", fewer(8), 0.6)
    c.ball((-0.055, 0.88, -0.1), 0.052, "#2a1208", 2, gloss=1.0)
    return Clay().put(c, scale=(size, size, size * 1.15))


def carousel_cake():
    """Three seahorses of milk cream ride under a striped roof with lamps; their floor is sponge cake with slices of orange."""
    n, big, floor, rim = fewer(48), 0.3, 0.065, 0.395
    c = Clay().lathe([(big - 0.016, 0), (big, 0.012), (big, floor - 0.016), (big - 0.012, floor), (big - 0.03, floor + 0.002)], [_CAKE_CRUST, _SPONGE, _SPONGE, "#f9c667"], n, gloss=0.3)
    c.lathe([(big - 0.03, floor), (0.15, floor + 0.002)], "#e8640a", n, gloss=0.8)
    for a in range(-90 - 60, -90 + 61, 30):
        b = math.radians(a)
        c.put(_orange_wheel(0.038, 0.012, n=16), ((big - 0.004) * math.cos(b), floor * 0.52, (big - 0.004) * math.sin(b)), yaw=-90 - a, pitch=-86)
    drum = np.arange(24) * TAU / 24
    c.grid([[(0.165 * math.cos(b), y, 0.165 * math.sin(b)) for y in (floor, rim)] for b in drum], [[rgb(("#c92e08", "#d93c0c")[i % 2])] for i in range(24)], GLOW, wrap_u=True)
    k, m = 14, 4
    b = np.arange(k * m) * TAU / (k * m) + math.pi / 2 + TAU / k / 2
    rows = ((0.272, rim - 0.012), (0.282, rim + 0.004), (0.282, rim + 0.032), (0.268, rim + 0.044), (0.2, rim + 0.058), (0.08, rim + 0.1), (0.012, rim + 0.14))
    roof = [[(q * math.cos(v), y - (0.02 * abs(math.sin(k * (v - b[0]) / 2)) if j == 0 else 0), q * math.sin(v)) for j, (q, y) in enumerate(rows)] for v in b]
    c.put(_surface_seen_from(roof + roof[:1], [[rgb("#c2350a")] * 3 + [rgb(("#ff7d0c", _CAKE_CREAM)[i // m % 2])] * 2 + [rgb("#e0560a")] for i in range(k * m)], 0.6, (0, 1, 0)))
    c.put(lights.lamps([(0.286 * math.cos(v), rim + 0.02, 0.286 * math.sin(v)) for v in np.arange(k) * TAU / k + math.pi / 2], 0.022))
    for turn, up in ((-59, 0.02), (0, 0.004), (59, 0.02)):
        v = math.radians(turn - 90)
        x, z = 0.235 * math.cos(v), 0.235 * math.sin(v)
        c.tube([(x - 0.036, floor, z), (x - 0.036, rim, z)], 0.0095, "#ffd24a", 7, 0.8)
        c.put(_milk_seahorse(), (x, floor + up, z - 0.02), yaw=turn * -0.3)
    c.put(lights.star(0.06, 0.026), (0, rim + 0.174, 0), pitch=-66)
    return _fit(_seen_lower(c, 21, 0.58))


def galaxy_roll():
    r, h = 0.3, 0.1
    n = fewer(60)
    c = Clay().lathe([(r - 0.02, 0), (r, 0.012), (r + 0.003, h * 0.5), (r, h - 0.012), (r - 0.01, h + 0.002), (r - 0.03, h)], [_CAKE_CRUST, "#c97a24", "#c97a24", "#dc9238", "#f0b04a"], n, gloss=0.4)
    tones = ["#b8468a", "#9c3c78", "#7c305f", "#5c2544", "#45192a", "#381512", "#33140a"]
    qs = np.linspace(0.03, r - 0.03, 8)
    c.lathe([(q, h) for q in qs[::-1]], tones[::-1], n, gloss=0.4)
    m = 52 if not clay.LOD else 34
    t = np.linspace(0, 1, m + 1)
    edge = ["#ffb52e", "#ffb04a", "#ffa566", "#f79c7c", "#eba38c", "#dfae96", "#d9b48c", "#d9b48c"]  # an arm from the core outwards: less and less light
    core = ["#fff7c2", "#fff2b4", "#ffedb4", "#ffeabc", "#ffeccb", "#fff0dc", _CAKE_CREAM, _CAKE_CREAM]
    for arm in range(2):
        q, a = 0.035 + (r - 0.062) * t ** 0.85, arm * math.pi + 0.6 - t * TAU * 1.15
        w = 0.012 + 0.016 * np.sin(math.pi * np.minimum(1, t * 0.86 + 0.14)) ** 0.8
        w[-1] = 0.001
        way = np.stack([np.cos(a), np.sin(a)], 1)
        pts = np.array([[((q0 + v * w0) * d[0], h + 0.002 + 0.014 * (1 - v * v), (q0 + v * w0) * d[1]) for v in (-1, -0.6, 0, 0.6, 1)] for q0, w0, d in zip(q, w, way)])
        for k in range(8):
            i, j = round(m * k / 8), round(m * (k + 1) / 8)
            c.put(_surface_seen_from(pts[i:j + 1], [(edge[k], core[k], core[k], edge[k])] * (j - i), GLOW if k < 5 else 0.6, (0, 1, 0)))
    c.ball((0, h, 0), (0.064, 0.034, 0.064), "#ffbe32", 2, gloss=GLOW).ball((0, h + 0.014, -0.004), (0.045, 0.03, 0.045), "#fff7c2", 2, gloss=GLOW)
    for i, (a, q, size) in enumerate(((20, 0.215, 0.046), (75, 0.135, 0.028), (130, 0.245, 0.04), (195, 0.155, 0.036), (245, 0.235, 0.048), (300, 0.14, 0.03), (335, 0.255, 0.034))):
        a = math.radians(a)
        c.put(lights.star(size, 0.014, ("#ffd84f", "#fff7c2", "#ffffff"), 4, 0.34, i), (q * math.cos(a), h + 0.012, q * math.sin(a)))
    for i, (a, q) in enumerate(((5, 0.115), (62, 0.2), (96, 0.24), (112, 0.17), (160, 0.21), (222, 0.2), (232, 0.115), (275, 0.235), (290, 0.18), (352, 0.235))):
        a = math.radians(a)
        c.ball((q * math.cos(a), h + 0.005, q * math.sin(a)), (0.0085, 0.0115, 0.0075)[i % 3], ("#ffffff", "#ffb8e0", "#a8d8ff", "#ffffff")[i % 4], 1, gloss=GLOW)
    return _fit(Clay().put(c, pitch=-25))


def _sugar_cloud(*balls):
    """A cloud of sugar foam. balls: (x, y, z, r)."""
    c = Clay()
    for x, y, z, r in balls:
        c.ball((x, y + r * 0.62, z), (r, r * 0.82, r * 0.88), "#f1f5ff", 2, gloss=0.4)
    return c


def rainbow_cake():
    radii = [0.135, 0.186, 0.234, 0.28, 0.316]
    colours, dark = ["#6fc832", "#ffd23c", "#ff8a14", "#dc1631"], ["#4d9a2a", "#d99a1c", "#d86410", _CHERRY_DARK]
    front, back = -0.055, 0.055
    prof, tone = [(radii[0], back - 0.008), (radii[0], front + 0.01)], [dark[0]]
    for z, way in ((front, 1), (back, -1)):
        for i in range(4)[::way]:
            a, b = (radii[i], radii[i + 1])[::way]
            prof += [(a + way * 0.007, z - way * 0.004), (b - way * 0.007, z - way * 0.004)]
            tone += [colours[i], colours[i]]
        if way > 0:
            prof += [(radii[4] + 0.002, front + 0.012), (radii[4] + 0.002, back - 0.012)]
            tone += ["#dc1631", "#dc1631"]
    prof, turns = prof + [prof[0]], np.linspace(0, math.pi, 27 if not clay.LOD else 19)
    ways = [(1, 0, -0.06)] + [(math.cos(a), math.sin(a), 0) for a in turns] + [(-1, 0, -0.06)]
    pts = np.array([[(q * x, q * y + drop, z) for q, z in prof] for x, y, drop in ways])
    arch = Clay().grid(pts[::-1], [[rgb(q) for q in (tone + dark)[:len(prof) - 1]]] * (len(ways) - 1), 0.05)
    for q in radii[1:4]:
        arch.tube([(q * x, q * y + drop, front - 0.003) for x, y, drop in ways], 0.0072, "#fff3a8", 6, GLOW, cap=False)
    sun = Clay().put(lights.rays(0.078, 0.13, 14, lights.GOLD, 0.012)).put(_orange_wheel(0.086, 0.02, True, 24))
    arch = lights.lit(arch, (0, 0.03, front - 0.05), 0.2, "#ffd84f", 0.25)
    c = Clay().put(arch.put(sun, (0, 0.022, -0.02), pitch=-90), (0, 0.055, 0.0), pitch=54)
    left = ((-0.24, 0.03, -0.075, 0.07), (-0.31, 0.0, -0.06, 0.052), (-0.165, 0.0, -0.095, 0.052), (-0.285, 0.0, -0.13, 0.048), (-0.215, 0.0, -0.15, 0.056))
    c.put(_sugar_cloud(*left)).put(_sugar_cloud(*[(-x, y, z, r) for x, y, z, r in left]))
    c.put(_sugar_cloud((-0.075, 0.0, -0.14, 0.05), (0.0, 0.0, -0.155, 0.058), (0.08, 0.0, -0.14, 0.048), (-0.135, 0, -0.15, 0.04), (0.14, 0, -0.15, 0.042)))
    c.put(_glossy_cherry(0.045), (-0.265, 0.065, -0.155)).put(_glossy_cherry(0.045, -1), (-0.185, 0.055, -0.168))
    c.put(apple_slices(3, 0.064, 0.036, "#6fc832"), (0.225, 0.062, -0.168), yaw=-8, pitch=-18)
    return _fit(c)


def _apple_half_slice(r=0.055, skin="#d8232f", h=0.02, flesh="#fff0c4"):
    """Half a slice of apple lying down, its skin away from the chef, two pips at its core."""
    a = np.linspace(-0.12, math.pi + 0.12, 11 if not clay.LOD else 8)
    c = _surface_seen_from([[(r * k * math.cos(b), h, r * k * math.sin(b)) for k in (0.0, 0.55, 0.96)] for b in a], flesh, 0.3, (0, 1, 0))
    c.tube([(r * math.cos(b), h * 0.6, r * math.sin(b)) for b in a], h * 0.6, skin, 6 if not clay.LOD else 4, 0.7)
    for k in (-1, 1):
        c.ball((k * r * 0.17, h * 1.02, r * 0.26), (r * 0.07, h * 0.12, r * 0.13), "#6b3517", 1, gloss=0.5, yaw=-k * 25)
    return c


_STAINED_RED, _STAINED_GREEN, _STAINED_GOLD = ("#cc0f30", "#ff4c3e"), ("#1c963a", "#7edc50"), ("#ff9a12", "#ffd445", "#fff4b4")  # each pane: its edge, its middle


def _stained_glass_arc(x, z, r, a0, a1, n):
    """n points round (x, z), from a0 to a1 degrees."""
    a = np.radians(np.linspace(a0, a1, n))
    return np.stack([x + r * np.cos(a), z + r * np.sin(a)], 1)


def _stained_glass_arch(half, foot, spring, r, x=0.0, n=8):
    """The outline of a window with a pointed arch, anticlockwise from above: half its width, its foot, where the arch begins, the radius of its two arcs."""
    right = _stained_glass_arc(half - r, spring, r, 0, math.degrees(math.acos(1 - half / r)), n)
    return np.array([(-half, foot), (half, foot), *right, *(right[:-1] * (-1, 1))[::-1]]) + (x, 0)


def _stained_glass_within(p, edge):
    """What of a convex outline p lies within another one."""
    p, edge = np.asarray(p, float), np.asarray(edge, float)
    for a, b in zip(edge, np.roll(edge, -1, 0)):
        f, out = (p - a) @ (a[1] - b[1], b[0] - a[0]), []  # f: how far to the left of this side
        for u, v, i, j in zip(p, np.roll(p, -1, 0), f, np.roll(f, -1)):
            if i >= 0:
                out.append(u)
            if i * j < 0:
                out.append(u + (v - u) * i / (i - j))
        p = np.array(out)
    return p[np.hypot(*(p - np.roll(p, 1, 0)).T) > 1e-6]


def _stained_glass_pane(p, tones, y, lead=0.0055, steps=(0, 0.014, 0.03)):
    """A pane of jelly in its dark lead. p: its outline, anticlockwise from above; steps: how far inside the lead each tone begins. It is one surface, so it stays whole when it is laid into the plate."""
    p = np.asarray(p, float)
    q = np.roll(p, -1, 0)
    e, m = q - p, np.stack(np.meshgrid(*(np.linspace(a, b, 25)[1:-1] for a, b in zip(p.min(0), p.max(0)))), -1).reshape(-1, 1, 2)
    t = np.clip(((m - p) * e).sum(2) / (e ** 2).sum(1), 0, 1)[..., None]
    room, u, v = np.linalg.norm(m - p - t * e, axis=2).min(1), p - m, q - m
    turn = np.arctan2(u[..., 0] * v[..., 1] - u[..., 1] * v[..., 0], (u * v).sum(2))
    best = (room * (turn.sum(1) > 3) * (turn > 0).mean(1) ** 6).argmax()  # its middle: inside, far from the sides, and nearly all of them are seen from there
    m, room = m[best, 0], room[best]
    rows = [(1, y, "#3a1609")] + [(1 - (lead + w) / room, y + 0.003 + 0.001 * i, tone) for i, (w, tone) in enumerate(zip(steps, tones)) if lead + w < room * 0.9] + [(0, y + 0.006, None)]
    pts = np.stack([np.insert(m + (p - m) * k, 1, high, 1) for k, high, _ in rows], 1)
    return Clay().grid(pts, [[rgb(tone) for *_, tone in rows[:-1]]] * len(p), GLOW, wrap_u=True, normals=np.tile((0.0, 1.0, 0.0), (*pts.shape[:2], 1)))


def stained_glass_tart():
    """A church window in a frame of dark pastry: two lancets, a round window above them. It is built lying down and then leans on the plate."""
    crust, light, dark, y = "#8f4716", "#bf702d", "#4a1e08", 0.045
    half, spring, far, w, turn, rose, r = 0.198, 0.25, 0.36, 0.0705, 0.125, (0, 0.394), 0.086
    arc, wall = _stained_glass_arc, _stained_glass_arch(half, 0.0, spring, far, n=fewer(14))
    frame = [(0.012, 0), (0.0, 0.01), (0.0, 0.052), (0.007, 0.066), (0.018, 0.071), (0.029, 0.066), (0.037, y - 0.01)]
    c = _in_frames(wall, frame, [dark, crust, crust, light, light, crust], 0.5, 1, 0).put(_inside_of(wall, 0, dark), roll=180)
    c.put(_dough_rows(_nested(wall, 0.036), [(0, z) for z in np.linspace(0.16, 0.36, 9)], [(k, y - 0.01) for k in (0, 0.35, 0.7, 1)], "#3a1609", 0.1))
    joints = [(half, z, 0.0) for z in (0.075, 0.155, 0.235)] + [(*arc(half - far, spring, far, a, a, 1)[0], math.radians(a)) for a in (12, 26, 40, 53)]
    for s in (-1, 1):  # cut like the stones of an arch
        for x, z, a in joints:
            c.tube([(s * (x - k * math.cos(a)), high - 0.0008, z - k * math.sin(a)) for k, high in frame[3:6]], 0.0031, dark, 5, 0.2)
    bar = [(-0.0135, y - 0.004), (-0.011, y + 0.016), (-0.006, y + 0.02), (-0.001, y + 0.016), (0.0015, y - 0.002)], [crust, light, light, crust], 0.4, 1, 0
    round_, inner = r + 0.012, far - 0.0355
    side = np.concatenate([arc(*rose, round_, 40, -46, fewer(9)), arc(0.0845 + w - turn, 0.2, turn + 0.012, 57, 17, fewer(6)), arc(half - far, spring, inner, -1, 25, fewer(5))])
    top = arc(half - far, spring, inner, 29, 59.6, fewer(7))
    top = np.concatenate([arc(*rose, round_, 136, 44, fewer(10)), top, (top[:-1] * (-1, 1))[::-1]])
    low = arc(0.0845 - w + turn, 0.2, turn + 0.012, 160, 133, 4)
    for p in (side, (side * (-1, 1))[::-1], top, np.concatenate([[(0, 0.21)], low, arc(*rose, round_, 295, 245, 5), (low * (-1, 1))[::-1]])):
        c.put(_stained_glass_pane(p, _STAINED_GREEN, y, 0.0036, (0, 0.007)))
    for x in (-0.0845, 0.0845):
        hole, h = _stained_glass_arch(w, 0.03, 0.2, turn, x), 0.086
        c.put(_in_frames(hole, *bar))
        for z in (0.103, 0.103 + 2 * h):
            c.put(_stained_glass_pane(_stained_glass_within([(x, z - h), (x + w, z), (x, z + h), (x - w, z)], hole), _STAINED_GOLD, y))
        for s in (-1, 1):
            for z in (0.103 - h, 0.103 + h):
                c.put(_stained_glass_pane(_stained_glass_within(np.array([(x + s * w, z - h), (x + s * w, z + h), (x, z)])[::s], hole), _STAINED_RED if s * x > 0 else _STAINED_GREEN, y))
    c.put(_in_frames(arc(*rose, r, 0, 360, fewer(30) + 1)[:-1], *bar)).put(_stained_glass_pane(arc(*rose, 0.036, 0, 360, fewer(20) + 1)[:-1], _STAINED_GOLD, y, 0.004, (0, 0.008, 0.018)))
    for a in range(0, 360, 60):
        c.put(_stained_glass_pane(np.concatenate([arc(*rose, 0.036, a + 30, a - 30, 3), arc(*rose, r, a - 30, a + 30, 6)]), _STAINED_RED, y, 0.0045, (0, 0.009)))
    c = lights.lit(c, (0, 0.2, 0.22), 0.34, "#ffe08a", 0.45).put(_in_frames(wall, [(0.0285, 0.0665), (0.0345, y + 0.001)], ["#ffb52e"], GLOW, 1, 0))
    c.put(lights.lit(_in_frames([(-0.285, -0.062), (0.285, -0.062), (0.285, 0.0), (-0.285, 0.0)], [(0.008, 0), (0, 0.008), (0, 0.036), (0.007, 0.046), (0.018, 0.05)], [dark, crust, crust, light, light], 0.5, 6, 2), (0, 0.12, 0.08), 0.3, "#ffe08a", 0.5))
    for i in range(5):
        c.put(lights.lit(_apple_half_slice(0.064, ("#dc1f2e", "#7cc23c")[i % 2]), (0, 0.1, 0.16), 0.24, "#ffd84f", 0.5), ((i - 2) * 0.104, 0.05 + 0.012 * (i % 2), (-0.02, -0.037)[i % 2]), pitch=-20)
    return _fit(Clay().put(c, pitch=-28))


def _plaited_dough(path, wide, colours, turns=3.0, n=60):
    """Three strands plaited along path (k, 3), wide (k,) half as wide."""
    n = n if not clay.LOD else n * 2 // 3
    p, t = curve(path, n), np.linspace(0, 1, n)
    w = np.interp(t, np.linspace(0, 1, len(wide)), wide)
    d = np.gradient(p, axis=0)
    side = np.cross((0, 1, 0), d)
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    c, run = Clay(), np.cumsum(1 / np.maximum(w, 0.012))
    run = run / run[-1] * turns * TAU
    for k in range(3):
        f = run + k * TAU / 3
        line = p + side * (w * 0.62 * np.sin(f))[:, None] + np.array((0, 1, 0)) * (w * (0.5 + 0.34 * np.sin(2 * f)))[:, None]
        c.tube(line, np.append(w[:-1] * 0.5, 0.001), colours[k], fewer(9), 0.8)
    return c


_COMET_ICE = "#3a8ff2", "#8ad0ff", "#cdeeff"  # its cold light: the edge doesn't shine, so that it is seen on the white plate


def _comet_brioche_tongue(line, wide):
    """A tongue of its light along a line (x, z), wide at its root: three tones."""
    c, t = Clay(), np.linspace(0, 1, fewer(18))
    for i, (tone, k, far) in enumerate(zip(_COMET_ICE, (1, 0.72, 0.4), (1, 0.88, 0.7))):
        p = curve(line, 61)[np.round(60 * far * t).astype(int)]
        d = _unit(np.gradient(p, axis=0))
        out = np.stack([-d[:, 1], d[:, 0]], 1) * (wide * k * (1 - t ** 1.7) + 0.0004)[:, None]
        c.grid(np.insert(np.stack([p - out, p, p + out]), 1, 0.005 * i, 2), tone, GLOW if i else 0.6, normals=np.tile((0.0, 1.0, 0.0), (3, len(t), 1)))
    return c


def _comet_brioche_honey(way, r, tones=("#d9780a", "#f39a18", "#ffbe3e")):
    """Honey on the side of a ball that looks to `way`, blown back over it in tongues of different lengths; three tones, one on the other."""
    c, v = Clay(), np.linspace(0, TAU, 85 if not clay.LOD else 40)
    lick = np.abs(np.cos(v * 3.5 + 0.5 * np.sin(v * 2 + 1))) ** 1.3 * (0.7 + 0.3 * np.sin(v * 2 + 2.4))
    for i, (tone, far, wave) in enumerate(zip(tones, (0.92, 0.72, 0.42), (0.62, 0.5, 0.2))):
        q = np.outer(far + wave * lick, (1, 0.97, 0.8, 0.5, 0.25, 0))
        c.put(_surface_seen_from(np.stack([np.sin(q) * np.cos(v)[:, None], np.cos(q), np.sin(q) * np.sin(v)[:, None]], 2) * (r + np.array((-0.002, 0.004, 0.006, 0.006, 0.006, 0.006)) + 0.004 * i * np.array((0, 1, 1, 1, 1, 1)))[:, None], tone, 1.0, (0, 1, 0)))
    return Clay().put(c, **_facing(way))


def comet_brioche():
    """A round brioche with honey and sugar pearls that flies to the lower left; its plait lies in a long tail of icy light."""
    c, r, way = Clay(), 0.138, _unit(np.array((-0.72, 0.68, -0.1)))
    for i, (tone, k) in enumerate(zip(_COMET_ICE, (1.3, 1.2, 1.09))):
        c.lathe([(r * k, 0.005 * i), (0, 0.005 * i)], tone, fewer(48), gloss=GLOW if i else 0.6)
    for wide, *line in ((0.085, (0.0, 0.082), (0.16, 0.118), (0.3, 0.165), (0.43, 0.24)), (0.085, (0.0, -0.082), (0.16, -0.118), (0.3, -0.145), (0.43, -0.155)), (0.13, (0.0, 0.0), (0.2, 0.0), (0.4, 0.02), (0.6, 0.06))):
        c.put(_comet_brioche_tongue(line, wide))
    ball = Clay().ball((0, 0, 0), r, "#c8701c", 3, gloss=0.8).put(_comet_brioche_honey(way, r))
    side = _unit(np.cross(way, (0, 0, 1)))
    for i in range(7):
        a, q = i * 2.4 + 0.4, 0.72 * math.sqrt((i + 0.6) / 7)
        ball.ball((way * math.cos(q) + (side * math.cos(a) + np.cross(way, side) * math.sin(a)) * math.sin(q)) * (r + 0.014), (0.0135, 0.0115, 0.0135), "#fffaf0", 1, box=0.7, gloss=0.3, yaw=i * 40)
    bun = _plaited_dough([(0.05, 0.05, 0.0), (0.16, 0.045, 0.0), (0.27, 0.036, 0.006), (0.38, 0.03, 0.018), (0.47, 0.02, 0.036)], (0.095, 0.088, 0.068, 0.042, 0.01), ("#d98426", "#e8982f", "#f3ab42"), 2.2).put(ball, (0, r * 0.95, 0))
    for x, z in ((-0.25, 0.0), (0.0, 0.24), (0.0, -0.24)):
        bun = lights.lit(bun, (x, 0.09, z), 0.2, "#a6e2ff", 0.7)
    c = Clay().put(c.put(bun), yaw=-42)
    for x, z, size in ((-0.05, 0.31, 0.062), (0.4, 0.0, 0.074), (0.2, -0.16, 0.046)):
        c.put(lights.star(size, 0.022, ("#5ab6ff", "#c4eaff", "#ffffff"), 4, 0.36), (x, 0.012, z))
    return _fit(Clay().put(c, pitch=-28))


def firefly_muffins():
    """A big firefly with a lamp for a tail and slices of apple for wings sits on a golden muffin with drops of chocolate."""
    return _fit(_seen_lower(_golden_muffin().put(_sitting_firefly(), (0, 0.33, -0.14)), 30, 0.5))


# ---- lampshade_flan
def lampshade_flan():
    """A bedside lamp: its wide shade in pleats is flan with a cap of caramel and a fringe of orange peel, its foot is a slice of orange."""
    k, m, up, high, r0, r1 = 14, 4, 0.3, 0.2, 0.25, 0.08
    n = k * m
    a = np.arange(n) * TAU / n - math.pi / 2
    q = (r0 + (r1 - r0) * np.array((0, 0.35, 0.7, 1.0))[None]) * np.tile([1.0, 0.985, 0.92, 0.985], k)[:, None]
    pts = np.stack([q * np.cos(a)[:, None], np.tile(up + high * np.array((0, 0.35, 0.7, 1.0)), (n, 1)), q * np.sin(a)[:, None]], 2)
    front, side = (("#fffdf0", "#fffbe2", "#fff3bc"), ("#fff0a6", "#ffeb92", "#ffe07a")), (("#fff0b4",) * 3, ("#ffd970",) * 3)
    c = Clay()
    for i in range(n):  # only the front of the shade shines
        shines = min(i, n - 1 - i) * 360 / n < 58
        c.grid(pts[[i, (i + 1) % n]], [[rgb(t) for t in (front if shines else side)[i % m in (1, 2)]]], GLOW if shines else 0.5)
    c.lathe([(r0 * 0.99, -0.012), (r0 * 1.025, -0.008), (r0 * 1.03, 0.014), (r0 * 0.98, 0.02)], [_ORANGE_PEEL, "#ff8412", "#ff9a2c"], 28 * 4 if clay.LOD else 28 * 6, (0, up, 0), 0.6, lambda b, q, y: (q, y - 0.03 * abs(math.cos(k * b)) ** 0.6 if y < 0 else y))
    run = _icing_runs((-160, 0.024, 18), (-122, 0.036, 18), (-90, 0.016, 16), (-58, 0.032, 18), (-20, 0.024, 18), (30, 0.03, 18), (90, 0.024, 20), (150, 0.03, 18))
    c.lathe([(r1 + 0.012, high - 0.01), (r1 + 0.013, high - 0.003), (r1 + 0.003, high + 0.013), (r1 * 0.7, high + 0.02), (0, high + 0.022)], ["#7c2f08", "#94400c", "#b5540f", "#b5540f"], 56 if clay.LOD else 96, (0, up, 0), 1.0, lambda b, q, y: (q + run(b) * 0.85, y - run(b)) if y < high else (q, y))
    s = np.linspace(0, 1, 30)
    for turn, colour in ((0, "#b5540f"), (math.pi, "#ffc35a")):
        c.tube(np.stack([0.02 * np.cos(s * 15 + turn), 0.04 + (up - 0.02) * s, 0.02 * np.sin(s * 15 + turn)], 1), 0.024, colour, fewer(10), 0.7)
    return _fit(_seen_lower(c, 16, 0.72).put(_seen_lower(_orange_wheel(0.15, 0.05, n=36), 32, 0.72)))


# ==== 2 skewers from the barbecue
# Most dishes are built upright, seen from -z, and then lean back until the chef sees them like that.
_STICK_WOOD, _GOLD_WIRE = "#d9a35a", "#ffc23a"
_GRILLED_MEAT, _MEAT_CHAR, _MEAT_INSIDE = "#a94e2b", "#4f1d0e", "#e08a63"
_GRILLED_CHICKEN, _CHICKEN_CHAR, _CHICKEN_INSIDE = "#eb9c3a", "#8a4516", "#ffe0a4"
_GRILLED_SAUSAGE, _SAUSAGE_CHAR = "#cc4a2c", "#64200f"
_GRILLED_CORN = "#ffd43a", "#ffc428", "#e8951e"
_ONION_FLESH, _ONION_PEEL = "#fff0fa", "#a94fa3"
_RIPE_TOMATO, _GREEN_STAR = "#e8321c", "#55b33c"
_TOMATO_BULB = "#ff5a1f", "#ffae2e", "#fff0a0"


def _seen_leaning(c, back, *more):
    """What was built upright, leaning back so far that the chef looks at its front, as large as the plate has room for. more: parts for lay() that lie on the plate."""
    return _fit(lay(Clay().put(c, pitch=back), *more))


def _skewer_from(a, b, r=0.012, point=0.06):
    """A wooden skewer from a to b, where it is pointed."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = (b - a) / np.linalg.norm(b - a)
    return Clay().tube([a, b - d * point, b] if point else [a, b], [r, r, r * 0.12] if point else r, _STICK_WOOD, fewer(10), 0.4)


def _along(path, *shares):
    """Points on a line at these shares of its length."""
    way = curve(path, 90)
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(way, axis=0), axis=1))])
    return [np.array([np.interp(k * s[-1], s, way[:, i]) for i in range(3)]) for k in shares]


# -- grilled food
def _grilled_block(size, colours, seed, soft=4.4, wide=0.1):
    """A grilled cube, its corners round. size: half of its edges; colours: its crust, the marks of the grill (two bars on each of the four sides round x), the inside that
    shows at the cut ends. soft: 2 is a ball, more is a cube. wide: a bar."""
    (sx, sy, sz), rnd, (crust, char, inside_), bars = np.broadcast_to(np.asarray(size, float), 3), random.Random(seed), colours, (-0.36, 0.36)
    cuts, n = sorted([-1, -0.97, -0.86, -0.7, 0.7, 0.86, 0.97, 1, *[b + k * wide for b in bars for k in (-1, 1)]]), 12 if clay.LOD else 24
    turn, bend = [rnd.uniform(0, TAU) for _ in range(3)], lambda v: math.copysign(abs(v) ** (2 / soft), v)
    a, pts = np.arange(n) * TAU / n, []
    for b in a + math.pi / n * (n % 8 == 0):
        k = [(1 - abs(x) ** soft) ** (1 / soft) * (1 + 0.035 * math.sin(2 * b + 2 * x + turn[0]) + 0.03 * math.sin(3 * b - 3 * x + turn[1])) for x in cuts]
        pts.append([(x * sx, q * sy * bend(math.sin(b)), q * sz * bend(math.cos(b))) for x, q in zip(cuts, k)])
    middle = lambda i: abs((math.degrees(a[i] + math.pi / n * (1 + (n % 8 == 0))) + 45) % 90 - 45) < 28
    tone = lambda x, i: char if middle(i) and any(abs(x - b) < 0.05 for b in bars) else inside_ if abs(x) > 0.86 else crust
    return Clay().grid(pts, [[rgb(tone((p + q) / 2, i)) for p, q in zip(cuts, cuts[1:])] for i in range(n)], 0.5, wrap_u=True)


_MEAT_CUBE, _CHICKEN_CUBE = (_GRILLED_MEAT, _MEAT_CHAR, _MEAT_INSIDE), (_GRILLED_CHICKEN, _CHICKEN_CHAR, _CHICKEN_INSIDE)


def _grilled_link(path, r, marks, look=(0, 0, -1), n=18):
    """A sausage along path, its ends round, with slanting grill marks on the side that looks to `look`."""
    way = curve(path, 90)
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(way, axis=0), axis=1))])
    long, look = s[-1], np.asarray(look, float)
    ends, bars = r * np.array((0, 0.05, 0.2, 0.5, 1.0)), [r * 1.1 + (long - 2.2 * r) * (i + 0.5) / marks for i in range(marks)]
    at = np.array(sorted([*ends, *(long - ends), *[b + k * r * 0.17 for b in bars for k in (-1, 1)], *[(p + q) / 2 for p, q in zip(bars, bars[1:])]]))
    dark = [any(abs((p + q) / 2 - b) < r * 0.05 for b in bars) for p, q in zip(at, at[1:])]
    near = np.minimum(at, long - at)
    fat = r * np.sqrt(np.maximum(0, 1 - np.clip(1 - near / r, 0, 1) ** 2))
    a = np.linspace(TAU, 0, fewer(n), endpoint=False)[:, None]
    on = np.clip(at + 0.7 * r * np.cos(a) * np.clip((near - 0.5 * r) / (1.2 * r), 0, 1), 0, long)
    p, t = (np.stack([np.interp(on, s, v[:, i]) for i in range(3)], -1) for v in (way, np.gradient(way, axis=0)))
    t /= np.linalg.norm(t, axis=-1, keepdims=True)
    side = np.cross(look, t)
    side /= np.linalg.norm(side, axis=-1, keepdims=True)
    pts = p + fat[:, None] * (np.cos(a)[..., None] * side + np.sin(a)[..., None] * np.cross(t, side))
    mid = a[:, 0] - math.pi / fewer(n)
    return Clay().grid(pts, [[rgb(_SAUSAGE_CHAR if d and math.sin(b) > 0.2 else _GRILLED_SAUSAGE) for d in dark] for b in mid], 0.8, wrap_u=True)


def _corn_grains(spots, size, tone):
    """Grains of corn, size: a number or 3. spots: [(x, y, z)], tone(i, spot): its colour, and whether it shines."""
    c = Clay()
    for i, p in enumerate(spots):
        colour, shines = tone(i, p)
        c.ball(p, size, colour, 1, box=0.8, gloss=GLOW if shines else 0.8)
    return c


_CORN_TONE = lambda i, p: (_GRILLED_CORN[2 if i % 11 == 5 else i % 2], False)


def _grilled_cob(length, r, r1=None, n=11, tone=_CORN_TONE, seen=None):
    """A piece of a corn cob standing on y = 0, its cut ends pale. r1: how thick it is at its upper end, if not the same. seen: from where one looks at it (x, z); the grains behind are left out."""
    r1, spots = r if r1 is None else r1, []
    rows = max(2, round(length / ((r + r1) * 0.29)))
    for i in range(rows):
        t, a = (i + 0.5) / rows, TAU * (np.arange(n) + 0.5 * (i % 2)) / n
        q = (r + (r1 - r) * t) * 0.8
        spots += [(q * math.cos(b), t * length, q * math.sin(b)) for b in a if seen is None or math.cos(b) * seen[0] + math.sin(b) * seen[1] > -0.35]
    c = Clay().lathe([(0, 0), (r * 0.42, -0.001), (r * 0.8, 0), (r1 * 0.8, length), (r1 * 0.42, length + 0.001), (0, length)], ["#fff0b8", "#ffe27e", "#d98f1c", "#ffe27e", "#fff0b8"], fewer(20), gloss=0.4)
    return c.put(_corn_grains(spots, ((r + r1) * 0.15, length / rows * 0.56, (r + r1) * 0.15), tone))


def _grilled_tomato(r, detail=2):
    """A small whole tomato round the origin, its green star on top."""
    return Clay().ball((0, 0, 0), (r, r * 0.94, r), _RIPE_TOMATO, detail, gloss=1.0).put(_tomato_star(r))


def _tomato_star(r, reach=0.8, up=0.94):
    """The green star of a tomato with the radius r round the origin."""
    return Clay().lathe([(r * reach, r * (up + 0.02) * math.sqrt(1 - reach * reach) + r * 0.05), (r * 0.42, r * up * 0.94), (0, r * (up + 0.04))], _GREEN_STAR, 10, gloss=0.4,
                        wobble=lambda a, q, y: (q if q < r * 0.5 or round(a * 10 / TAU) % 2 else r * 0.3, y if q < r * 0.5 or round(a * 10 / TAU) % 2 else r * up * 0.97))


def _light_inside(r, tones, skin, rings=(72, 56, 34), n=24):
    """A round lamp that looks to -z: rings of light, the brightest where one sees deepest into it, behind them its skin, which doesn't shine.
    tones: as in lights; rings: where each begins, in degrees."""
    ring = lambda *a: [(r * math.sin(math.radians(b)), r * math.cos(math.radians(b))) for b in a]
    (a, b, d), c = rings, Clay()
    c.lathe(ring(180, 150, 120, 95, a), skin, fewer(n), gloss=0.9)
    c.lathe(ring(a, b, (b + d) / 2, d, d / 2, 0), [tones[0], tones[1], tones[1], tones[2], tones[2]], fewer(n), gloss=GLOW)
    return Clay().put(c, pitch=-90)


def _shining_colours(c, *tones):
    """The same model; what has one of these colours shines."""
    (p, n, col, g), out = c.arrays(), Clay()
    on = (np.abs(col[:, None] - np.array([rgb(t) for t in tones])).max(2) < 1e-6).any(1)
    out.p, out.n, out.c, out.g = [p], [n], [col], [np.where(on, GLOW, g)]
    return out


_ONION_SIDE = (0.0, -0.93), (0.3, -0.92), (0.66, -0.74), (0.93, -0.36), (1.0, 0.04), (0.88, 0.44), (0.58, 0.75), (0.28, 0.93), (0.13, 1.12), (0.09, 1.34), (0, 1.36)


def _ribbed_onion_lamp(r, rings):
    """An onion in which a lamp burns, its tip up; it looks to -z. Its veins are the ribs of the lantern. rings: as in _light_inside()."""
    c, (low, high) = _light_inside(r * 0.985, ("#d59bff", "#f0d8ff", "#fffdf2"), _ONION_FLESH, rings), (_ONION_SIDE[1:7], _ONION_SIDE[6:])
    c.lathe([(r * q, r * y) for q, y in high], _ONION_PEEL, fewer(16), gloss=0.7).lathe([(0, -r * 1.0), (r * 0.2, -r * 0.98), (r * 0.34, -r * 0.9)], _ONION_PEEL, fewer(12))
    for b in np.radians((-180, -146, -112, -68, -34, 0)):
        c.tube(curve([(r * q * math.cos(b), r * y, r * q * math.sin(b)) for q, y in low], fewer(14)), r * 0.05, _ONION_PEEL, 5, 0.5, cap=False)
    return c


def _mushroom_cap(r, flat, gills=("#f8e6c4", "#d0a06a")):
    """A mushroom's cap, its rim on y = 0, the gills below. flat: how high it is, as a share of r."""
    rows = ((0.0, 0.10), (0.5, 0.08), (0.9, 0.0), (1.0, 0.05), (1.03, 0.2), (0.95, 0.47), (0.76, 0.74), (0.44, 0.93), (0.0, 1.0))
    (dark, skin, light), n = map(rgb, ("#8a4f29", "#b26c3a", "#c8844d")), fewer(30) // 2 * 2
    c = Clay().grid([[(r * q * math.cos(b), r * y * flat, r * q * math.sin(b)) for q, y in rows] for b in np.arange(n) * TAU / n],
                    [[rgb(gills[i % 2])] * 2 + [rgb(gills[0]), dark, skin, skin, light, light] for i in range(n)], 0.7, wrap_u=True)
    for turn, q, k in ((-120, 0.6, 0.16), (-62, 0.72, 0.13), (-88, 0.25, 0.14), (30, 0.6, 0.15), (150, 0.55, 0.16), (-170, 0.86, 0.1), (-15, 0.88, 0.1)):
        y, b = np.interp(q, [v for v, _ in rows[:3:-1]], [v for _, v in rows[:3:-1]]), math.radians(turn)
        c.put(Clay().ball((0, 0, 0), (r * k, r * 0.04, r * k), "#ffe6bd", 1, gloss=0.5), (r * q * math.cos(b), r * y * flat, r * q * math.sin(b)), yaw=90 - turn, pitch=math.degrees(math.atan(q * 0.9)))
    return c


# -- fire
_TOMATO_FIRE = _RIPE_TOMATO, "#ff7a1f", "#ffb92e", "#fff38a"


def _flame_of(h, w, tongues, seeds=(), tones=_TOMATO_FIRE, steps=(1.0, 0.78, 0.55, 0.32), shine=1, fat=0.5):
    """A flame standing on y = 0, seen from -z: the same tongues again and again, each time smaller (steps), brighter (tones) and nearer. shine: from which tone on it glows
    (the first is cut from a tomato). tongues: (where it stands, how far its tip leans, its height, its width) as shares of w, w, h, w. seeds: of the tomato, (x, y) as shares of w, h."""
    c, q, off, wide_ = Clay(), np.linspace(0, 1, 8 if clay.LOD else 16), 0.0, max(t[3] for t in tongues) * w / 2
    for i, (colour, s) in enumerate(zip(tones, steps)):
        flat = 0.14 if i else fat
        for x, lean, high, wide in tongues:
            path = np.stack([w * s * (x + lean * q ** 1.6 + 0.07 * wide * np.sin(6.2 * q)), h * (high * s * q + 0.07 * (1 - s)), 0 * q], 1)
            body = np.maximum(0.0008, w * 0.5 * wide * s * np.sin(np.pi * np.minimum(1, 0.1 + 0.9 * q ** 0.75)) ** 0.8)
            c.put(Clay().tube(path, body, colour, 8 if clay.LOD else 16, GLOW if i >= shine else 0.9, cap=False), (0, 0, -off), scale=(1, 1, flat))
        off += wide_ * s * flat * (1.05 if i else 0.9)
    for x, y in seeds:
        c.ball((x * w, y * h, -off + wide_ * 0.12), (w * 0.026, h * 0.032, w * 0.02), "#ffe9a0", 1, gloss=0.8)
    return c


def _small_flame(h, w):
    """The flame of a candle."""
    return _flame_of(h, w, ((0.0, 0.12, 1.0, 1.0),), (), ("#ff6a1c", "#ffb92e", "#fff6a8"), (1.0, 0.68, 0.38), 0, 0.6)


# ---- torch_skewer
def torch_skewer():
    c = Clay().tube([(0, -0.44, 0), (0, -0.43, 0), (0, 0.02, 0)], [0.024, 0.032, 0.038], _STICK_WOOD, fewer(14), 0.4)
    c.tube([(0.04 * math.cos(b), -0.19 + 0.02 * b / TAU, 0.04 * math.sin(b)) for b in np.linspace(0, 4 * TAU, fewer(48))], 0.01, _GOLD_WIRE, 5, 0.9)
    for n, far, y, size, lean in ((3, 0.04, -0.03, 0.06, 6), (5, 0.115, 0.08, 0.074, 12)):
        for i in range(n):
            a = 360 * (i + (0.5 if n == 3 else 0.0)) / n
            block = Clay().put(_grilled_block(size, _MEAT_CUBE, i + n), pitch=-lean)
            c.put(block, (far * math.sin(math.radians(a)), y, -far * math.cos(math.radians(a))), yaw=-a, roll=(4, -5, 3)[i % 3])
    c = lights.lit(c, (0, 0.28, -0.14), 0.24, "#ffb92e")
    c.put(_flame_of(0.46, 0.36, ((-0.3, -0.5, 0.62, 0.56), (0.33, -0.1, 0.74, 0.52), (0.0, -0.3, 1.0, 0.84)), ((-0.12, 0.62), (0.1, 0.5), (-0.3, 0.4), (0.27, 0.36))), (0, 0.1, 0.02))
    return _seen_leaning(Clay().put(c, roll=-36), 60)


def _grilled_sausage(path, r, bars, up=(0, 0, -1), slant=0.07):
    """A fat sausage along path, its ends round. bars: where the marks of the grill cross the side that looks to `up`, as shares of its length; slant: how far one end of a mark lies before its middle."""
    at, t = _form(*((*p, r, r) for p in path), up=up), np.linspace(0, 1, fewer(30))  # so many rings, because the light of lamps falls on it
    c = _skin(at, "#b5452a", t - 0.1 * np.sin(TAU * t), n=18, gloss=0.8)
    for q in bars:
        c.put(_line(at, [(q + slant * k, -k) for k in (-1, 0, 1)], r * 0.17, _SAUSAGE_CHAR, -r * 0.085))
    return c


def _halved_tomato_lamp(r):
    """Half a tomato whose cut side looks to -z; yellow light shines through its three chambers and shows the seeds."""
    c = Clay().lathe([(r * 0.7, -r * 0.6), (r, -r * 0.15), (r, r * 0.12), (r * 0.95, r * 0.2), (r * 0.84, r * 0.22)], "#ee2410", fewer(28), gloss=0.9)
    c.lathe([(r * 0.84, r * 0.22), (r * 0.74, r * 0.21), (0, r * 0.215)], ["#ff3a14", "#ff8a1e"], fewer(28), gloss=GLOW)
    half = [(-0.29, 0.63), (-0.4, 0.5), (-0.31, 0.26), (-0.11, 0.12)]
    edge = r * curve([(0, 0.7), *half, *((-x, z) for x, z in half[::-1])], fewer(27), True)
    chamber = _dough_rows(edge, (0, 0.42 * r), [(0, r * 0.222), (0.34, r * 0.235), (1, r * 0.24)], ["#ffc21e", "#ffee7a"], GLOW)
    chamber.put(_flat_seeds([(0.46, -0.6), (0.55, 0), (0.46, 0.6)], r, r * 0.25, "#e8871a", GLOW, 0.07))
    for k in range(3):
        c.put(chamber, yaw=120 * k)
    return Clay().put(c, pitch=-90)


# ---- marquee_arrow
def marquee_arrow():
    x, y, half, high, r = 0.09, -0.06, 0.35, 0.34, 0.098  # of its head: its middle, half its width, its height, how thick
    shaft = [(-0.27, 0.36, 0), (-0.14, 0.36, 0), (-0.02, 0.3, 0), (0.07, 0.15, 0), (x, 0.02, 0), (x, -0.18, 0)]
    c = _grilled_sausage(shaft, 0.105, (0.24, 0.31, 0.38)).put(_grilled_sausage([(x + half * k, y, -0.02) for k in (-1, 0, 1)], r, ()))
    wing = _grilled_sausage([(-half * k, high * k, -0.07) for k in (1, 0.5, 0)], r, (0.37, 0.47, 0.57), slant=-0.09)
    c.put(wing, (x, y - high, 0)).put(_other_way_round(wing), (x, y - high, 0))
    lamps = [(*p[:2], -0.105) for p in _along(shaft, 0, 0.5)] + [(x, y, -0.02 - r), (x - half, y, -0.07 - r), (x + half, y, -0.07 - r), (x, y - high, -0.07 - r)]
    for p in lamps:
        c = lights.lit(c, np.add(p, (0, 0, -0.03)), 0.12, "#ffb92e", 0.7)
    for p in lamps:
        c.put(_halved_tomato_lamp(0.088), p)
    return _seen_leaning(c, 68)


# ---- fairy_lights
def _corn_lamp(r):
    """A short corn cob round the origin that shines from its middle."""
    far = lambda p: math.hypot(p[0] * 1.15, (p[1] - r) * 0.85) / r if p[2] < 0 else 2
    tone = lambda i, p: ("#fff3a8", True) if far(p) < 0.42 else ("#ffd84f", True) if far(p) < 0.7 else (_GRILLED_CORN[i % 2], False)
    return Clay().put(_grilled_cob(r * 2.0, r * 0.76, n=12, tone=tone, seen=(0, -1)), (0, -r, 0))


def _lamp_socket(r):
    return Clay().lathe([(r * 0.36, 0), (r * 0.36, r * 0.26), (r * 0.2, r * 0.36), (r * 0.14, r * 0.5), (0, r * 0.52)], ["#5a4030", "#7a5a44", "#5a4030", "#5a4030"], fewer(14), gloss=0.6)


def fairy_lights():
    c, r = Clay(), 0.094
    for s in (-1, 1):
        c.put(_skewer_from((s * 0.35, -0.33, 0), (s * 0.325, 0.34, 0), 0.016))
    tomato_lamp = _light_inside(r, _TOMATO_BULB, _RIPE_TOMATO, (49, 37, 22)).put(_tomato_star(r, 0.78, 1.0), pitch=-24)
    corn_lamp, onion_lamp = _corn_lamp(r), _ribbed_onion_lamp(r * 0.96, (60, 44, 26))
    for y, sag, hung in ((0.28, 0.1, ((-0.21, tomato_lamp), (0.0, onion_lamp), (0.21, corn_lamp))), (0.02, 0.12, ((-0.115, corn_lamp), (0.115, tomato_lamp)))):
        cord = lambda x: y - sag * (1 - (x / 0.34) ** 2)
        c.tube([(x, cord(x), 0.0) for x in np.linspace(-0.34, 0.34, fewer(21))], 0.009, "#4a5a34", 6, 0.4)
        for x, lamp in hung:
            c.put(_lamp_socket(r), (x, cord(x) - r * 0.44, 0)).put(lamp, (x, cord(x) - r * 1.4, 0))
    return _seen_leaning(c, 54)


# ---- lantern_kebab
def _meat_slice(r, h, seed):
    """A thick round slice of grilled meat on y = 0, slanting marks on its edge."""
    per, w = 4 if clay.LOD else 6, random.Random(seed).uniform(0, TAU)
    n = 9 * per
    side = ((0.0, 0.0), (0.86, 0.0), (0.97, 0.1), (1.0, 0.3), (1.0, 0.7), (0.97, 0.9), (0.86, 1.0), (0.0, 1.0))
    wave = lambda b: 1 + 0.022 * math.sin(5 * b + w) + 0.014 * math.sin(9 * b + 2 * w)
    at = lambda b, q, y: (r * q * wave(b) * math.cos(b + 0.5 * (y - 0.5) * h / r), h * y, r * q * wave(b) * math.sin(b + 0.5 * (y - 0.5) * h / r))
    return Clay().grid([[at((i + 0.5) * TAU / n + w, q, y) for q, y in side] for i in range(n)],
                       [[rgb("#d9803e" if j in (1, 5) else _MEAT_CHAR if 1 < j < 5 and i % per == 0 else "#953f23") for j in range(7)] for i in range(n)], 0.6, wrap_u=True)


def lantern_kebab():
    c, y, thick, high = Clay(), 0.0, 0.046, 0.078
    c.put(_skewer_from((0, 0.3, 0), (0, 0.6, 0), 0.014))
    def shine(k, p):  # one round heart of light, whose edge is lost in the dark
        b = math.hypot(p[0], (p[1] - 0.21) * 1.1) if p[2] < 0 else 1
        return ("#fff8d0", True) if b < 0.1 else ("#ffe069", True) if b < 0.165 else ("#ffb92e", True) if b < 0.21 else (("#f5ad24", "#ec9a1c")[k % 2], False)
    for i, (r, q) in enumerate(((0.225, 0.236), (0.285, 0.262), (0.285, 0.236), (0.225, 0))):
        c.put(_meat_slice(r, thick, i), (0, y, 0))
        y += thick
        if q:
            c.lathe([(q * 0.9, y - 0.004), (q * 0.9, y + high + 0.004)], "#ff8a14", fewer(24), gloss=GLOW)
            n = round(q * 160)
            a = [(-math.pi / 2 + (k + 0.5 * row) * TAU / n, row) for row in (0, 1) for k in range(n)]
            c.put(_corn_grains([(q * math.cos(b), y + high * (0.25 + 0.5 * row), q * math.sin(b)) for b, row in a if math.sin(b) < 0.35], (0.0215, high * 0.28, 0.0215), shine))
            y += high
    c = lights.lit(c, (0, y / 2, -0.3), 0.24, "#ffb03a", 0.5)
    onion = Clay().lathe([(0.175, 0), (0.17, 0.022), (0.128, 0.05), (0.062, 0.073), (0, 0.078)], [_ONION_PEEL, "#ffd8f3", _ONION_PEEL, _ONION_PEEL], fewer(26), gloss=0.7)
    c.put(onion, (0, y, 0)).put(onion, roll=180)
    c.tube([(0.032 * math.cos(b), y + 0.105 + 0.032 * math.sin(b), 0) for b in np.linspace(0, TAU, fewer(20))], 0.009, _GOLD_WIRE, 6, 0.9, cap=False)
    c.put(Clay().put(lights.tassel_of(0.16, _ONION_PEEL), pitch=-90), (0, -0.068, 0))
    return _seen_leaning(c, 58)


# ---- campfire_skewers
def campfire_skewers():
    c, log = Clay(), Clay().put(Clay().put(_grilled_cob(0.41, 0.064, n=8, seen=(0, -1)), (0, -0.33, 0)), pitch=90)
    c.put(log, (0, 0.064, -0.14), yaw=50).put(log, (0, 0.094, -0.14), yaw=-50)
    for foot, tip in (((-0.43, 0, -0.3), (-0.19, 0.32, -0.03)), ((0.43, 0, -0.3), (0.19, 0.32, -0.03)), ((0.1, 0, -0.5), (-0.05, 0.33, -0.17))):
        at = lambda t: np.add(foot, np.subtract(tip, foot) * t)
        c.put(_skewer_from(foot, at(1.2), 0.016)).put(_grilled_sausage([at(0.38), at(0.69), at(1)], 0.078, (0.3, 0.44, 0.58, 0.72), _TO_CHEF, 0.1))
    c = lights.lit(c, (0, 0.2, -0.02), 0.4, "#ffb92e")
    fire = _flame_of(0.54, 0.48, ((-0.36, -0.2, 0.74, 0.5), (0.36, 0.2, 0.84, 0.5), (0.0, 0.05, 1.0, 0.9)), ((-0.1, 0.6), (0.13, 0.52), (-0.28, 0.38), (0.3, 0.42)), steps=(1.0, 0.84, 0.62, 0.38))
    return _fit(c.put(fire, (0, 0.03, -0.05), pitch=46))


# ---- sparkler_prawns
_FIERY_PRAWN = {"colour": "#ee4a24", "pale": "#ffc09a", "up": (0, 0, -1)}


def _prawn_face():
    """The round head of a prawn at the origin; it looks to -z."""
    return Clay().ball((0, 0, 0), (0.062, 0.054, 0.052), _FIERY_PRAWN["colour"], 2, gloss=0.6).put(eyes(0.032, 0.068), (0.002, 0.005, -0.025), pitch=-60).put(smile(0.035, thick=0.004), (0.002, -0.02, -0.05), pitch=-75)


def _sparkler(r, sparks):
    """A burst of light, grains of corn flying off as its sparks, at these angles; it looks to -z."""
    n = 12
    c, far = Clay(), lambda a: (1.0, 0.5, 0.8, 0.5)[round(a * 2 * n / TAU) % 4]
    for k, (tone, s) in enumerate(zip(lights.GOLD, (1.0, 0.76, 0.48))):
        star = Clay().lathe([(r * s, 0), (r * s * 0.3, 0.012), (0, 0.016)], tone, 2 * n, gloss=GLOW, wobble=lambda a, q, y: (q * (far(a) if q > r * s * 0.5 else 1), y))
        c.put(star, (0, 0, -0.012 * k), pitch=-90)
    for i, turn in enumerate(sparks):
        q, a = r * (1.2 if i % 2 else 1.12), math.radians(turn)
        c.ball((q * math.cos(a), q * math.sin(a), -0.004), 0.03 if i % 2 else 0.026, _GRILLED_CORN[0], 1, box=0.8, gloss=0.8)
    return c


def _prawn_on_its_stick(way):
    """A prawn curled round a stick, its tail to the right, or with way = -1 to the left."""
    side = lambda x, *more: (way * x, *more)
    c = _skewer_from(side(0.045, -0.21, 0.0), side(0.045, 0.26, 0.0), 0.013, 0)
    c.put(_prawn(*(side(*k) for k in ((-0.02, 0.13, 0, 0.05, 0.046), (-0.06, 0.08, 0, 0.062, 0.055), (-0.065, 0.0, 0, 0.06, 0.053), (-0.03, -0.075, 0, 0.051, 0.045), (0.04, -0.105, 0, 0.041, 0.037), (0.1, -0.08, 0, 0.031, 0.028), (0.12, -0.03, 0, 0.022, 0.02))),
                            rings=9, fan=0.08, **_FIERY_PRAWN))
    return c.put(_prawn_face(), (0, 0.15, -0.01))


def sparkler_prawns():
    c, big, sparks = Clay(), 1.18, (-30, 30, 90, 150, 210)
    for x, y, turn, way, at in ((-0.265, 0.1, 10, -1, sparks), (0.265, 0.1, -10, 1, sparks), (-0.045, -0.2, 0, 1, (43, 90, 137))):
        c.put(Clay().put(_prawn_on_its_stick(way), scale=big).put(_sparkler(0.125, at), (way * 0.045 * big, 0.38, -0.01)), (x, y, 0), roll=turn)
    return _seen_leaning(c, 58)


# ---- candelabra
def candelabra():
    c = Clay().put(_mushroom_cap(0.175, 0.66), (0, -0.06, 0), pitch=-22)
    c.tube([(0, 0.0, 0), (0, 0.22, 0)], 0.02, _STICK_WOOD, fewer(12), 0.4).ball((0, 0.1, 0), (0.038, 0.032, 0.038), _GOLD_WIRE, 2, gloss=0.9)
    for s in (-1, 1):
        c.tube(curve([(0, 0.1, 0), (s * 0.1, 0.06, 0), (s * 0.22, 0.07, 0), (s * 0.255, 0.14, 0)], fewer(16)), 0.018, _STICK_WOOD, fewer(10), 0.4)
    candle = Clay().lathe([(0, -0.02), (0.045, 0.0), (0.058, 0.04), (0.06, 0.09), (0.052, 0.14), (0.034, 0.17), (0.012, 0.178), (0, 0.178)], _RIPE_TOMATO, fewer(20), gloss=1.0)
    for k in range(6):
        candle.leaf((0.012 * math.sin(k * TAU / 6), 0.184, -0.012 * math.cos(k * TAU / 6)), 0.085, 0.04, _GREEN_STAR, "#3f8a2c", yaw=180 - 60 * k, pitch=50, curl=0.14, n=4)
    candle.lathe([(0.034, 0.17), (0.02, 0.182), (0, 0.185)], "#3f8a2c", 12)
    for x, y in ((-0.255, 0.14), (0.255, 0.14), (0, 0.22)):
        c.put(_mushroom_cap(0.105, 0.8), (x, y + 0.07, 0), roll=180, pitch=-24)
        c.put(lights.lit(candle, (0, 0.24, -0.03), 0.11, "#ffc25a"), (x, y + 0.075, -0.012))
        c.put(_small_flame(0.19, 0.115), (x, y + 0.255, -0.02))
    return _seen_leaning(c, 62)


# ---- street_lamp
def street_lamp():
    way = [(-0.13, 0.0, 0), (-0.13, 0.2, 0), (-0.13, 0.4, 0), (-0.07, 0.5, 0), (0.05, 0.51, 0), (0.12, 0.43, 0)]
    c = Clay().tube(curve(way, 30), 0.016, _STICK_WOOD, 8, 0.4)
    for i, p in enumerate(_along(way, 0.115, 0.265, 0.415, 0.565)):
        c.put(_grilled_block((0.052, 0.056, 0.056), _CHICKEN_CUBE, i), p, roll=90)
    foot = Clay().lathe([(0, -0.05), (0.12, -0.05), (0.132, -0.03), (0.132, 0.0), (0.122, 0.01), (0.1, 0.011), (0.093, 0.012), (0.068, 0.013), (0.061, 0.014), (0, 0.015)],
                        [_ONION_PEEL] * 4 + [_ONION_FLESH, _ONION_PEEL, _ONION_FLESH, _ONION_PEEL, _ONION_FLESH], fewer(30), gloss=0.6)
    c.put(foot, (-0.13, 0, 0), pitch=-30)  # so that its cut side is seen
    hat = _shining_colours(_mushroom_cap(0.17, 0.6, ("#ffe27a", "#ffb92e")), "#ffe27a", "#ffb92e")
    c = lights.lit(lights.lit(c, (0.12, 0.28, -0.05), 0.3, "#fff0c0"), (0.12, 0.2, -0.08), 0.42, "#ffe9a8")
    c.put(Clay().put(_ribbed_onion_lamp(0.105, (66, 50, 30)), roll=180), (0.12, 0.28, 0)).put(hat, (0.12, 0.34, 0))
    edge = [(0.27 * math.cos(a), 0.097 * math.sin(a)) for a in np.arange(fewer(40)) * TAU / fewer(40)]
    pool = _dough_rows(edge, (0.12, 0), [(0, 0), (0.02, 0.003), (0.29, 0.004), (1, 0.006)], ["#ffd884", "#ffd884", "#fff0bc"], GLOW)  # the brightest right under the lamp
    return _seen_leaning(c, 62, (pool, 0.03, 0.03, 0, -0.112))


# ---- ferris_wheel
def _ferris_cabin(food_):
    """Food that hangs from y = 0 in a bow of gold wire."""
    c = Clay().ball((0, 0, 0.01), 0.022, _GOLD_WIRE, 1, gloss=0.9).put(food_, (0, -0.105, 0), pitch=-14)
    return c.tube([(-0.068, -0.105, 0), (-0.06, -0.055, 0), (0, 0, 0), (0.06, -0.055, 0), (0.068, -0.105, 0)], 0.007, _GOLD_WIRE, 6, 0.9, cap=False)


def ferris_wheel():
    """Upright, looking to the chef; then it leans back."""
    r, hub, wood = 0.255, np.array((0, 0.46, 0)), "#8c5226"
    c = Clay().ball((0, 0, 0.03), (0.36, 0.03, 0.05), wood, 3, box=0.3, gloss=0.5)
    for s in (-1, 1):
        c.tube([hub + (0, 0.01, 0.05), (s * 0.28, 0, 0.05)], 0.024, wood, fewer(10), 0.5)
    c.tube([hub + (r * math.cos(b), r * math.sin(b), 0) for b in np.linspace(0, TAU, fewer(49))], 0.02, "#e8a02c", fewer(8), 0.7, cap=False)
    cabins = _grilled_block(0.068, _CHICKEN_CUBE, 0), _grilled_tomato(0.076, 3), Clay().put(_grilled_cob(0.13, 0.068), (0, -0.065, 0))
    for i, b in enumerate(np.arange(6) * TAU / 6):
        at = hub + (r * 1.1 * math.cos(b), r * 1.1 * math.sin(b), 0)
        c.tube([hub, at], 0.0105, wood, 6, 0.5).put(_ferris_cabin(cabins[i % 3]), at - (0, 0, 0.03))
    c = lights.lit(c, hub - (0, 0, 0.1), 0.34, "#ffc83c", 0.6)
    bulb = Clay().put(Clay().lathe([(0, -0.016), (0.031, -0.002), (0.023, 0.016), (0.013, 0.023), (0, 0.025)], ["#ffa81c", *lights.GOLD], fewer(18), gloss=GLOW), pitch=-90)
    for b in (np.arange(12) + 0.5) * TAU / 12:
        c.put(bulb, hub + (r * math.cos(b), r * math.sin(b), -0.012))
    for x in (-0.3, -0.15, 0, 0.15, 0.3):
        c.put(bulb, (x, 0, -0.02), scale=0.85)
    c.put(Clay().lathe([(0.066, 0), (0.07, 0.03), (0.06, 0.045), (0.05, 0.046)], [wood, _GOLD_WIRE, _GOLD_WIRE], fewer(24), gloss=0.9), hub, pitch=-90)
    return _seen_leaning(c.put(_light_inside(0.056, lights.GOLD, "#ffa81c", (84, 58, 36)), hub - (0, 0, 0.03)), 60)


# ---- torchlight
def torchlight():
    c, dark = Clay(), "#7a4a24"
    for i in range(3):
        c.put(_grilled_block((0.062, 0.076, 0.076), _CHICKEN_CUBE, i), (0.21 + 0.142 * i, 0.09, 0))
        c.put(Clay().lathe([(0, 0), (0.07, 0), (0.078, 0.008), (0.078, 0.02), (0.07, 0.028), (0, 0.028)], dark, fewer(20), gloss=0.7), (0.295 + 0.142 * i, 0.09, 0), roll=90)
    c.put(Clay().put(_grilled_cob(0.16, 0.08, 0.125, n=12), roll=90), (0.15, 0.115, 0))
    lens = Clay().lathe([(0.125, 0.0), (0.133, 0.012), (0.125, 0.026), (0.108, 0.026)], dark, fewer(26), gloss=0.7).lathe([(0.108, 0.02), (0.066, 0.026), (0, 0.028)], ["#ffd84f", "#fff6c0"], fewer(26), gloss=GLOW)
    c.put(lens, (0.0, 0.115, 0), roll=90)
    for k, (colour, w, far) in enumerate((("#ffb020", 0.58, 0.205), ("#ffd84f", 0.41, 0.182), ("#fff3a8", 0.24, 0.15))):
        b, high = np.linspace(-w, w, fewer(17)), 0.006 + 0.005 * k
        near = np.stack([0 * b, 0 * b + high, 0.17 * b], 1)
        c.grid(np.array([near, near + far * np.stack([-np.cos(b), 0 * b, np.sin(b)], 1)]), colour, GLOW, normals=np.tile((0.0, 1.0, 0.0), (2, len(b), 1)))
    return _fit(Clay().put(c, yaw=-40))


# ---- hot_air_balloon
def hot_air_balloon():
    r, side = 0.27, [(0.24, -1.12), (0.36, -1.0), (0.62, -0.76), (0.84, -0.46), (0.97, -0.14), (1.0, 0.14), (0.95, 0.4), (0.82, 0.63), (0.61, 0.82), (0.34, 0.95), (0.0, 1.0)]
    n, cuts = 10, (0, 0.13, 0.5, 0.87)
    m, red, white, vein = 4, ["#ffc23a", "#ff9a24", "#ff6a1c"] + [_RIPE_TOMATO] * 7, ["#fff6c0", "#ffe27a", "#ffd9a0"] + [_ONION_FLESH] * 7, ["#ffc23a", "#ff9a24", "#ff6a1c"] + ["#c987c6"] * 7
    a = [TAU * (i + k) / n + math.pi / n - math.pi / 2 for i in range(n) for k in cuts]
    puff = lambda j: 1 + 0.05 * math.sin(math.pi * cuts[j % m])
    c = Clay().grid([[(r * q * puff(j) * math.cos(b), r * y, r * q * puff(j) * math.sin(b)) for q, y in side] for j, b in enumerate(a)], [[rgb(q) for q in (red if j // m % 2 else vein if j % m in (0, 3) else white)] for j in range(m * n)], 0.8, wrap_u=True)
    c = _shining_colours(c, *red[:3], *white[:3]).lathe([(r * 0.24, -r * 1.12), (0, -r * 0.95)], "#ff7a1f", fewer(20), gloss=GLOW)
    c.tube([(0, r * 0.95, 0), (0.004, r * 1.12, -0.004)], [0.018, 0.013], "#4a9a34", 6, 0.4)
    for k in range(5):
        c.leaf((0, r * 1.02, 0), r * 0.86, r * 0.42, _GREEN_STAR, "#3f8a2c", yaw=72 * k + 180, pitch=16, curl=0.18, n=6)
    c = Clay().put(c, (0, 0.6, 0))
    for s in (-1, 1):
        c.tube([(s * 0.06, 0.305, -0.02), (s * 0.1, 0.09, -0.03)], 0.008, _STICK_WOOD, 5)
    c.lathe([(0.0, -0.02), (0.085, -0.02), (0.11, 0.09), (0.092, 0.09), (0.08, 0.05), (0, 0.05)], ["#b87c3c", _STICK_WOOD, _STICK_WOOD, "#8a5a2a", "#8a5a2a"], fewer(22), gloss=0.3)
    for y in (0.0, 0.04, 0.085):
        c.lathe([(0.086 + 0.22 * y, y - 0.014), (0.1 + 0.22 * y, y), (0.086 + 0.22 * y, y + 0.014)], "#b87c3c", fewer(22), gloss=0.3)
    c.put(_small_flame(0.14, 0.085), (0.012, 0.2, 0.0))
    c.put(_prawn((-0.045, 0.125, -0.02, 0.043, 0.04), (-0.05, 0.08, -0.02, 0.046, 0.043), (-0.01, 0.04, -0.02, 0.042, 0.04), (0.045, 0.06, -0.02, 0.034, 0.032), (0.062, 0.105, -0.02, 0.025, 0.023), (0.058, 0.14, -0.02, 0.018, 0.017), rings=7, fan=0.07, **_FIERY_PRAWN)).put(_prawn_face(), (-0.038, 0.145, -0.028), scale=0.84)
    for s in (-1, 1):
        c.tube(curve([(-0.038 + s * 0.02, 0.18, -0.03), (-0.038 + s * 0.045, 0.212, -0.03), (-0.038 + s * 0.08, 0.205, -0.03)], 6), 0.0045, _FIERY_PRAWN["colour"], 5, 0.5)
    return _seen_leaning(c, 68)


# ---- glow_worm
def _shining_cob(r):
    """A fat bead of corn round the origin, its rows round the x axis: where one looks at it, from above and the chef, it shines yellow-green as a glow worm does."""
    look, spots = np.array((0, 0.8, -0.6)), []
    for k, x in enumerate((-0.6, -0.2, 0.2, 0.6)):
        q = 0.8 * r * math.sqrt(1 - x * x * 0.9)
        n = round(TAU * q / (0.41 * r))
        spots += [(x * r, q * math.sin(b), q * math.cos(b)) for b in (np.arange(n) + 0.5 * (k % 2)) * TAU / n if math.sin(b) > -0.35]
    def tone(i, p):
        up = np.dot(p, look) / r
        return ("#fdffc4", True) if up > 0.66 else ("#ecf64e", True) if up > 0.4 else (_GRILLED_CORN[i % 2], False)
    return Clay().ball((0, 0, 0), (0.8 * r, 0.87 * r, 0.87 * r), "#a58a12", 2).put(_corn_grains(spots, 0.195 * r, tone))


def glow_worm():
    spots = (-0.215, -0.2, 0.1), (-0.07, -0.25, 0.072), (0.06, -0.255, 0.072), (0.175, -0.2, 0.072), (0.215, -0.085, 0.072), (0.125, 0.0, 0.072), (0.0, 0.015, 0.072), (-0.125, 0.04, 0.072), (-0.2, 0.14, 0.074), (-0.115, 0.245, 0.08), (0.02, 0.27, 0.074), (0.14, 0.245, 0.062)
    c = Clay()
    for i, (x, z, r) in enumerate(spots):
        if i > 8:
            c = lights.lit(c, (x, r, z), 0.2, "#d8f24a")
            c.put(_shining_cob(r), (x, r, z), yaw=(-32, -8, 14)[i - 9])
        elif i % 2:
            c.put(_mushroom_cap(r * 1.08, 1.0), (x, r * 0.45, z)).ball((x, r * 0.5, z), r * 0.8, "#f8e6c4", 1)
        else:
            c.put(_grilled_block(r, (_GRILLED_MEAT, _GRILLED_MEAT if i == 0 else _MEAT_CHAR, _GRILLED_MEAT), i, soft=2.1, wide=0.12), (x, r * 0.95, z), pitch=-42, roll=20)
    (x, z, r) = spots[0]
    c.put(eyes(0.038, 0.09), (x, r * 1.35, z - 0.055)).put(smile(0.075, thick=0.006), (x, r * 1.02, z - 0.1), pitch=-50)
    for s in (-1, 1):
        c.tube(curve([(x + s * 0.03, r * 1.8, z + 0.01), (x + s * 0.06, r * 2.4, z + 0.03), (x + s * 0.1, r * 2.55, z + 0.02)], 7), 0.009, _MEAT_CHAR, 6, 0.4).ball((x + s * 0.105, r * 2.55, z + 0.02), 0.022, "#ecf24a", 2, gloss=GLOW)
    return _fit(c)


# ==== 3 from the pan, put together on the plate with raw vegetables and cheese
_TO_CHEF = np.array((0, 0.743, -0.669))  # from a dish to his eyes
_YOLK_LIGHT = "#ff9a12", "#ffc01e", "#ffe668"  # what shines: its edge, its body, its heart
_CHEESE_LIGHT = "#ffa51a", "#ffcb2e", "#fff09a"
_TOMATO_LIGHT = "#e0261a", "#ff5a34", "#ffb38a"


# -- light
def _shining_ball(r, colours=lights.GOLD, bands=(0.4, 0.78), turn=0, up=48, n=22):
    """A round lamp, its middle at the origin. Its tones lie in rings round the spot that looks to the chef (turn degrees to his right, up above his
    horizon), the brightest there. r: a number or 3."""
    a, b = (q * math.pi / 2 for q in bands)
    t = np.array([*np.linspace(math.pi, b, 4), a, 0] if clay.LOD else [*np.linspace(math.pi, b, 8), (a + b) / 2, a, a / 2, 0])
    tones = [colours[0] if q > b else colours[1] if q > a else colours[2] for q in (t[1:] + t[:-1]) / 2]
    ball = Clay().lathe(np.stack([np.sin(t), np.cos(t)], 1), tones, fewer(n), gloss=GLOW)
    return Clay().put(Clay().put(ball, yaw=-turn, pitch=up - 90), scale=r)


def _facing(way):
    """How to turn what stands on y = 0 so that its upper side looks along way: for put()."""
    x, y, z = np.asarray(way, float) / np.linalg.norm(way)
    return dict(yaw=math.degrees(math.atan2(x, z)), pitch=math.degrees(math.acos(y)))


def _light_beam(top, r0, foot, r1, colours=lights.GOLD, way=(0, 1, 0)):
    """Light that falls from a lamp at top (a round opening; way: where its back looks) onto the plate at foot; the brightest on its side to the chef."""
    side = [180, 135, 90, 70, 50, 20] if clay.LOD else [*range(180, 90, -15), *range(90, 0, -10)]
    turn = np.array([-q for q in side] + [0] + side[::-1])
    a, way = np.radians(turn)[:, None], np.asarray(way, float) / np.linalg.norm(way)
    near = np.array((0, 0, -1.0)) + way * way[2]
    near /= np.linalg.norm(near)
    tones = [[rgb(colours[2 if q < 20 else 1 if q < 50 else 0])] for q in np.abs(turn[1:] + turn[:-1]) / 2]
    high = np.asarray(top, float) + (np.cos(a) * near + np.sin(a) * np.cross(near, way)) * r0
    return Clay().grid(np.stack([high, np.asarray(foot, float) + np.concatenate([np.sin(a), 0 * a, -np.cos(a)], 1) * r1], 1)[::-1], tones[::-1], GLOW)


def _light_pool(r, colours=lights.GOLD, y=0.004):
    """Light lying on the plate, the brightest in its middle."""
    return Clay().lathe([(r, 0), (r * 0.97, y), (r * 0.72, y * 1.2), (r * 0.4, y * 1.4), (0, y * 1.5)], [colours[0], colours[0], colours[1], colours[2]], fewer(36), gloss=GLOW)


# -- food
def _egg_white(edge, h=0.034):
    """The white of a fried egg of any outline (k, 2), crisp and brown at its rim."""
    return _dough_rows(edge, (0, 0), [(0, 0), (0, h * 0.35), (0.05, h * 0.68), (0.14, h * 0.78), (0.45, h), (1, h * 1.08)], ["#a8561a", "#dd9238", "#ffe0a4", "#ffffff", "#ffffff"], 0.6)


def _egg_edge(r, seed=0, n=54):
    """The outline of an egg that ran out in the pan."""
    a, k = np.arange(fewer(n)) * TAU / fewer(n), [random.Random(seed + i).uniform(0, TAU) for i in range(3)]
    q = r * (0.93 + 0.055 * np.sin(3 * a + k[0]) + 0.035 * np.sin(5 * a + k[1]) + 0.012 * np.sin(13 * a + k[2]))
    return np.stack([q * np.cos(a), q * np.sin(a)], 1)


def _fried_sausage(points, r=0.036, cuts=3, colour="#c04a28", first=0.2):
    """A sausage along points (x, y, z), its skin burst where it looks to the chef. first: where the first cut is, as a share of its length."""
    q, b = curve(points, 8 if clay.LOD else 14), np.linspace(0, math.pi / 2, 4 if clay.LOD else 6)[1:]
    ends = [(p - o) / np.linalg.norm(p - o) for p, o in ((q[0], q[1]), (q[-1], q[-2]))]
    path = np.concatenate([(q[0] + np.outer(np.sin(b), ends[0]) * r)[::-1], q, q[-1] + np.outer(np.sin(b), ends[1]) * r])
    t = np.gradient(path, axis=0)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    side = np.cross(t, _TO_CHEF)
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    c = _long_body(path, r * np.concatenate([np.cos(b)[::-1], np.ones(len(q)), np.cos(b)]), colour, side, n=16, gloss=0.8)
    up, m = np.cross(side, t), len(b)
    for k in np.linspace(first, 1 - first, cuts) * (len(q) - 1) + m:
        i, f = int(k), k % 1
        p, d, u, s = (v[i] * (1 - f) + v[i + 1] * f for v in (path, t, up, side))
        for wide, off, tone in ((0.24, 0.93, "#7e2a16"), (0.17, 1.02, "#ffbf8e")):
            c.tube([p + d * w * r * 0.6 + r * off * (u * math.cos(w * 0.95) + s * math.sin(w * 0.95)) for w in np.linspace(-1, 1, 5)], [r * 0.03, r * wide * 0.8, r * wide, r * wide * 0.8, r * 0.03], tone, 4 if clay.LOD else 6, 0.4, cap=False)
    return c


def _tomato_coin(r=0.07, h=0.02, glows=False):
    """A slice of tomato with chambers of jelly and pale seeds. glows: lit from behind."""
    g, flesh, jelly = (GLOW, "#ff4a2c", "#ffa23c") if glows else (0.6, "#ee4229", "#ff8a3c")
    c = Clay().lathe([(r * 0.95, 0), (r, h * 0.45), (r * 0.97, h * 0.9), (r * 0.9, h)], ["#b01c10", "#cc2616", "#dc3420"], fewer(28), gloss=0.7).lathe([(r * 0.9, h), (0, h * 1.02)], flesh, fewer(28), gloss=g)
    line, y = [(0.3, 0), (0.44, -19), (0.7, -25), (0.79, -14), (0.81, 0), (0.79, 14), (0.7, 25), (0.44, 19)], h * 1.06
    at = lambda q, a: (r * q * math.sin(a), y, r * q * math.cos(a))
    for i in range(5):
        a = i * TAU / 5
        rim, m = [at(q, a + math.radians(b)) for q, b in line], at(0.6, a)
        c.add([(m, rim[k - 1], p) for k, p in enumerate(rim)], [[(0, 1, 0)] * 3] * len(rim), jelly, g)
        c.put(_flat_seeds([(0.62, a - 0.16), (0.62, a + 0.16)], r, y, "#fff2b8", g))
    return c


def _flat_seeds(spots, r, y, colour, gloss, size=0.07):
    """Seeds in a cut fruit: small flat drops that point to its middle. spots: (share of r, angle)."""
    c = Clay()
    for q, a in spots:
        d, s = np.array((math.sin(a), 0, math.cos(a))), np.array((math.cos(a), 0, -math.sin(a)))
        m = d * r * q + (0, y * 1.03, 0)
        rim = [m + d * r * size * 1.5, m + s * r * size * 0.75, m - d * r * size * 1.7, m - s * r * size * 0.75]
        c.add([(m + (0, r * size * 0.3, 0), rim[k - 1], rim[k]) for k in range(4)], [[(0, 1, 0)] * 3] * 4, colour, gloss)
    return c


def _cucumber_coin(r=0.06, h=0.018, glows=False, seeds=8, tones=None):
    """A slice of cucumber: a dark green rim, pale flesh, a ring of seeds. glows: lit from behind; tones: of its flesh, outside and inside."""
    g, (flesh, core) = GLOW if glows else 0.4, tones or (("#a6f562", "#7fe34e") if glows else ("#dff6a8", "#c0e87c"))
    side = ([(r * 0.97, 0), (r, h * 0.7)], ["#2c7a34"]) if clay.LOD else ([(r * 0.95, 0), (r, h * 0.3), (r, h * 0.75)], ["#235f2a", "#2c7a34"])
    c = Clay().lathe([*side[0], (r * 0.94, h)], [*side[1], "#48a046"], fewer(26), gloss=0.5)
    c.lathe([(r * 0.94, h), (r * 0.6, h * 1.02), (r * 0.22, h * 1.03), (0, h * 1.03)], [flesh, core, flesh], fewer(26), gloss=g)
    return c.put(_flat_seeds([(0.42, k * TAU / seeds) for k in range(seeds)], r, h * 1.04, "#fbffe0", g, 0.085))


def _frilly_leaf(length=0.2, spread=58, seed=0, ruffle=0.075, bulge=0.1, tones=("#2f8230", "#4fa836", "#93d44e", "#d9f2a4")):
    """A leaf of lettuce that grows from the origin along +z: a pale rib, an edge full of frills. spread: half its angle in degrees; bulge: how far
    its middle rises, as a share of its length. tones: near its foot, its blade, its edge, its ribs."""
    rnd, (n, m) = random.Random(seed), (13, 3) if clay.LOD else (44, 7)
    a, q, p = np.linspace(-1, 1, n + 1), np.linspace(0.05, 1, m + 1), [rnd.uniform(0, TAU) for _ in range(3)]
    wave = 0.65 * np.sin(13 * a + p[0]) + 0.35 * np.sin(21 * a + p[1])
    r = length * (1 - 0.3 * np.abs(a) ** 2.5 + 0.05 * np.sin(7 * a + p[2]) + 0.035 * wave)[:, None] * q
    y = length * (bulge * np.sin(math.pi * 0.85 * q) + ruffle * wave[:, None] * q ** 3 + 0.05 * (1 - np.cos(9 * a))[:, None] * q)
    b = np.radians(spread) * a[:, None]

    def tone(x, j):
        if abs(x) < 1.1 / n and j < m - 1:
            return tones[3]
        blade = tones[2] if j == m - 1 else tones[1] if j >= m * 0.4 else tones[0]
        return mix(blade, tones[3], 0.4) if min(abs(abs(x) - 0.36), abs(abs(x) - 0.7)) < 0.6 / n else blade
    return Clay().grid(np.stack([r * np.sin(b), y, r * np.cos(b)], 2), [[rgb(tone(x, j)) for j in range(m)] for x in (a[1:] + a[:-1]) / 2], 0.35)


def _lettuce_bed(n, length, seed=0, tilt=0.0, up=0.0, **kw):
    """n leaves of lettuce from the middle out, tilted by so many degrees upwards."""
    c = Clay()
    for i in range(n):
        a = (i + 0.3 * math.sin(3 * i + seed)) * TAU / n + seed
        c.put(_frilly_leaf(length * (1, 0.93, 0.97)[i % 3], seed=seed * 10 + i, **kw), (0, up + 0.004 * (i % 2), 0), yaw=math.degrees(a), pitch=-tilt)
    return c


# -- faces
def _bright_eyes(size=0.03, gap=0.08, up=48):
    """Two eyes for a shining face, which would wash out eyes(): their middles at y = 0, they look up degrees above the horizon."""
    c, d = Clay(), np.array((0, math.sin(math.radians(up)), -math.cos(math.radians(up))))
    for k in (-1, 1):
        at = np.array((k * gap / 2, 0, 0))
        c.ball(at, size, "#ffffff", 2, gloss=GLOW).ball(at + d * size * 0.48, size * 0.7, "#1d1a26", 2, gloss=GLOW)
        c.ball(at + d * size * 1.05 + np.array((0.24, 0.2, 0.16)) * size, size * 0.21, "#ffffff", 1, gloss=GLOW)
    return c


def _laughing_mouth(w=0.08):
    """An open laughing mouth that lies flat, w wide."""
    b = np.linspace(0, math.pi, 13)
    line = [(w / 2 * math.cos(q), -w * 0.5 * math.sin(q) ** 0.8) for q in b] + [(w * x, w * y) for x, y in ((-0.3, -0.07), (0, -0.11), (0.3, -0.07))]
    m = np.mean(line, 0)
    c = Clay().put(_thick_slice(np.asarray(line) - m, w * 0.08, ("#8a2414",), GLOW, 0.05), (m[0], 0, m[1]))
    return c.ball((0, w * 0.065, -w * 0.37), (w * 0.21, w * 0.04, w * 0.1), "#ff6a52", 2, gloss=GLOW)


# ---- sunny_morning
def sunny_morning():
    c, n, v = Clay(), 10, np.linspace(0, 1, 11 if clay.LOD else 20)
    lamp, bacon = (0, 0.12, 0), Clay()
    for i in range(n):
        a = i * TAU / n
        d, e = np.array((math.sin(a), 0, math.cos(a))), np.array((math.cos(a), 0, -math.sin(a)))
        path = [d * (0.13 + 0.205 * q) + e * (0.034 * math.sin(q * 5.2) * q) + (0, 0.02 + 0.016 * math.sin(11 * q + 0.4), 0) for q in v]
        bacon.put(_rasher(path, e, 0.1 * (1 - 0.78 * v ** 2.4), i, 0.009))
    c.put(lights.lit(bacon, lamp, 0.24, "#ffc83c", 0.7, 3))
    c.put(lights.rays(0.15, 0.272, n, ("#ffa51a", "#ffd23c"), 0.02, 1), (0, 0.002, 0), yaw=180 / n)
    c.put(lights.lit(_egg_white(_egg_edge(0.2, 3)), lamp, 0.26, "#ffc83c", 0.75, 3), (0, 0.018, 0))
    at, r = np.array((0, 0.05, -0.004)), np.array((0.125, 0.088, 0.125))
    c.put(_shining_ball(r, _YOLK_LIGHT, (0.52, 0.84), up=66, n=36), at)
    c.put(_bright_eyes(0.031, 0.088, 68), at + (0, 0.093, 0.025))
    _on_ball(c, _laughing_mouth(0.1), at, r, 0, 60, -0.002)
    for k in (-1, 1):
        _on_ball(c, Clay().ball((0, 0, 0), (0.022, 0.006, 0.015), "#ff8420", 2, gloss=GLOW), at, r, k * 54, 50)
    return _fit(Clay().put(c, pitch=-20))


# ---- solar_eclipse
def _tongues(n, low, high, seed=0, steps=10, sharp=1.5, wide=0.35):
    """The outline of something with n pointed tongues, like the fire round the sun: low at their feet, high (from, to) at their tips, long and short in turn, no two as wide."""
    rnd, m = random.Random(seed), max(4, steps // 2) if clay.LOD else steps
    turn = np.cumsum([0] + [rnd.uniform(1 - wide, 1 + wide) for _ in range(n)])
    turn, line = turn / turn[-1] * TAU, []
    for i in range(n):
        far = high[i % 2] * rnd.uniform(0.96, 1.04)
        for u in np.arange(m) / m:
            q, a = low + (far - low) * (1 - abs(2 * u - 1)) ** sharp, turn[i] + (turn[i + 1] - turn[i]) * u
            line.append((q * math.cos(a), q * math.sin(a)))
    return np.array(line)


def _sparkle(r=0.09, colours=("#ffd23c", "#fff6c0", "#ffffff"), h=0.014):
    """A flash of light lying flat: four long points, four short ones, a white-hot heart."""
    c = lights.star(r * 0.55, h * 0.7, colours[:2] + colours[1:2], 4, 0.3, math.pi / 4).put(lights.star(r, h, (colours[0], colours[1], colours[2]), 4, 0.2), (0, h * 0.4, 0))
    return c.put(_shining_ball((r * 0.24, r * 0.12, r * 0.24), (colours[1], colours[2], colours[2]), up=80, n=14), (0, h * 1.3, 0))


def _fried_patty(r=0.16, h=0.06, seed=0, tones=("#4a2214", "#6b3520", "#7d4227"), crumbs=("#8a4c2e", "#5a2a18", "#a05c38", "#4a2214"), n=70):
    """A round patty of minced meat. tones: its foot, its edge, its top."""
    rnd = random.Random(seed)
    k = [rnd.uniform(0, TAU) for _ in range(2)]
    line = [(r * (1 + 0.014 * math.sin(7 * a + k[0]) + 0.01 * math.sin(11 * a + k[1])) * math.cos(a), r * (1 + 0.014 * math.sin(5 * a + k[1])) * math.sin(a)) for a in np.linspace(0, TAU, 26 if clay.LOD else 44, endpoint=False)]
    c, top, spots = _thick_slice(line, h, (tones[0], tones[0], tones[1], tones[2]), 0.4), _thick_slice_top(line, h), []
    for i in range(n):
        q, a = math.sqrt((i + 0.5) / n) * 0.97, i * 2.4
        x, z = r * q * math.cos(a), r * q * math.sin(a)
        spots.append(((x, top(x, z) - 0.001, z), (x / r * q ** 5 * 3, 1, z / r * q ** 5 * 3)))
    return c.put(_crumbs(spots, (0.017, 0.012, 0.005), crumbs, seed))


def solar_eclipse():
    c, r = Clay(), 0.2
    c.put(lights.lit(_egg_white(_tongues(16, 0.252, (0.335, 0.295), 4, 10, 1.25), 0.03), (0, 0.06, 0), 0.31, "#ffb52e", 0.85, 3))
    for low, high, y, seed, tone in ((0.226, (0.288, 0.258), 0.036, 9, "#ff8412"), (0.218, (0.256, 0.238), 0.044, 7, "#ffc21e")):
        c.put(_dough_rows(_tongues(20, low, high, seed, 8, 1.4), (0, 0), [(0, 0), (0.02, y), (1, y + 0.002)], tone, GLOW))
    c.lathe([(r * 1.1, 0.044), (r * 1.06, 0.064), (r * 0.9, 0.07)], "#fff6b8", fewer(54), gloss=GLOW)
    moon = _fried_patty(r, 0.066, 3, ("#1c0c08", "#24100a", "#2e160e"), ("#44231a", "#221009", "#52291c", "#1a0b07"), 46)
    for x, z, q in ((-0.085, 0.05, 0.04), (0.03, -0.09, 0.05), (-0.1, -0.075, 0.024), (0.02, 0.075, 0.027), (0.115, -0.02, 0.022)):  # it is the moon: craters
        y = 0.069 + 0.006 * (1 - (x * x + z * z) / r ** 2)
        moon.lathe([(q, -0.004), (q * 0.9, 0.007), (q * 0.72, 0.006), (q * 0.62, -0.001), (0, -0.002)], ["#4a271a", "#5e3424", "#1a0a06", "#170906"], fewer(22), (x, y, z), 0.3)
    b = math.radians(46)
    gem = np.array((math.cos(b), 0, math.sin(b))) * r * 1.03
    c.put(lights.lit(moon, gem + (0, 0.1, 0), 0.2, "#ffa52e", 0.8, 4), (0, 0.04, 0))
    c.put(_sparkle(0.135), gem + (0, 0.1, 0), yaw=-12)
    return _fit(Clay().put(c, pitch=-27))


# ---- for ufo_burger
def _saucer_dome(r=0.112):
    """The glass dome of a flying saucer, behind it a green pilot with large dark eyes. Its middle is the origin."""
    size, c = np.array((r, r * 1.05, r)), Clay()
    c.ball((0, 0, 0), size, "#a9e2f2", 3, gloss=1.0)
    face = Clay().ball((0, 0, 0), (r * 0.58, r * 0.14, r * 0.62), "#86dc40", 2, gloss=0.6).put(smile(r * 0.34, "#2c6a1c", r * 0.035), (0, r * 0.1, -r * 0.22))
    for k in (-1, 1):
        face.ball((k * r * 0.25, r * 0.12, r * 0.1), (r * 0.15, r * 0.06, r * 0.24), "#1d1a26", 2, yaw=k * 22, gloss=1.0).ball((k * r * 0.25 + r * 0.04, r * 0.17, r * 0.19), r * 0.045, "#ffffff", 1, gloss=1.0)
    _on_ball(c, face, (0, 0, 0), size, 0, 36)
    return _on_ball(c, Clay().ball((0, 0, 0), (r * 0.07, r * 0.03, r * 0.26), "#ffffff", 1, yaw=-30, gloss=1.0), (0, 0, 0), size, -62, 44)


# ---- for headlight_car
def _cucumber_cab(w=0.15, h=0.155, front=-0.075, back=0.21, slant=0.8):
    """The cabin of a car: half a cucumber lying lengthwise on y = 0. It is cut off askew in front, its pale inside is the windscreen."""
    n, m, dark, pale = *((12, 6) if clay.LOD else (24, 14)), "#246a2d", "#f1ffd2"
    c, box = Clay(), lambda v: math.copysign(abs(v) ** 0.72, v)
    side, t = np.array([(w * box(math.cos(b)), h * box(math.sin(b))) for b in np.linspace(math.pi, 0, n + 1)]), np.linspace(0, 1, m + 1)
    fat = np.sqrt(1 - np.clip((t - 0.45) / 0.56, 0, 1) ** 3)
    c.grid([[(x * f, y * f, (front + slant * y) * (1 - u) + back * u) for u, f in zip(t, fat)] for x, y in side], [[rgb("#5aa845" if i % 4 == 1 else ("#2c7a34", dark)[i % 2])] * m for i in range(n)], 0.6)
    pane = _thick_slice([(x, (y - 0.42 * h) * math.hypot(1, slant)) for x, y in side], 0.016, (dark, dark, "#3f9440", "#3f9440", pale), 0.9, 0.02)
    for x, wide in ((-0.066, 0.011), (-0.036, 0.005)):                           # the sky in it
        p, q = (x - wide, 0.0168, -0.03), (x + wide + 0.045, 0.0168, 0.055)
        pane.add([[p, (x + wide, 0.0168, -0.03), q], [p, q, (x - wide + 0.045, 0.0168, 0.055)]], [[(0, 1, 0)] * 3] * 2, "#ffffff", 1.0)
    c.put(pane, (0, 0.42 * h, front + slant * 0.42 * h), pitch=-math.degrees(math.atan2(1, slant)))
    for k in (-1, 1):
        c.ball((k * w * 0.93, h * 0.47, 0.07), (0.013, 0.036, 0.07), pale, 3 - clay.LOD, box=0.45, gloss=0.9, roll=k * 16)
    return c


# ---- for fire_bowl
def _brazier_rasher(h=0.3, w=0.14, seed=0):
    """A rasher that stands up from the origin like a tall tongue of fire, crinkled, its broad side to the chef."""
    v = np.linspace(0, 1, 15 if clay.LOD else 34)
    path = np.stack([0.05 * np.sin(5.2 * v + seed) * v ** 0.6, h * v, 0.016 * np.sin(17 * v + seed)], 1)
    return _rasher(path, (1, 0, 0), w * (1 - 0.93 * v ** 3.2), seed, 0.01)


def ufo_burger():
    hub, foot, light, rnd = np.array((0.0, 0.215, 0.19)), np.array((0.0, 0.046, -0.02)), ("#ffc83c", "#ffe88a", "#fffbe0"), random.Random(4)
    c = lights.lit(_lettuce_bed(9, 0.28, 2, 3, 0.002, ruffle=0.045, bulge=0.045), foot + (0, 0.12, 0), 0.27, "#fff0a0", 0.8, 3)
    c.put(_light_pool(0.163, light, 0.008), foot).put(_light_beam(hub - (0, 0.03, 0.01), 0.055, foot + (0, 0.01, 0), 0.142, light))
    s, spots = Clay().lathe([(0.07, -0.05), (0.2, -0.04), (0.3, -0.014), (0.325, 0.006), (0.31, 0.024), (0.2, 0.045), (0, 0.06)], ["#4a2214", "#5a2a18", "#6b3520", "#7d4227", "#8a4c2e", "#8a4c2e"], fewer(48), gloss=0.4), []
    for i in range(80):
        q, d = rnd.uniform(0.22, 0.325), np.array((math.cos(i * 2.4), 0, math.sin(i * 2.4)))
        spots.append((d * q + (0, np.interp(q, (0.2, 0.31, 0.325), (0.044, 0.023, 0.005)), 0), d * (3 if q > 0.31 else 0.4) + (0, 1, 0)))
    s.put(_crumbs(spots, (0.026, 0.019, 0.009), ("#a05c38", "#74391f", "#b06a42", "#8f5030"), 4))
    a = np.arange(fewer(80)) * TAU / fewer(80)
    corner = 0.09 * np.sin(2 * a) ** 4                                           # a square slice of cheese, molten
    edge = np.stack([(0.2 + corner) * np.cos(a), (0.2 + corner) * np.sin(a)], 1)
    s.put(_dough_rows(edge, (0, 0), [(0, 0.032), (-0.015, 0.05 - corner * 0.12), (0.03, 0.062 - corner * 0.14), (0.1, 0.068 - corner * 0.12), (0.4, 0.075), (1, 0.08)], ["#e8961c", "#ffbe2a", "#ffc93a", "#ffd04a", "#ffd65a"], 0.7))
    for b in (np.arange(8) + 0.5) * TAU / 8:
        s.put(_shining_ball(0.031, lights.GOLD, (0.3, 0.7), up=60, n=14), (0.292 * math.sin(b), 0.03, 0.292 * math.cos(b)))
    return _fit(c.put(s.put(_saucer_dome(), (0, 0.075, 0)), hub, pitch=27, roll=-8))


# ---- desk_lamp
def _cheese_holes(spots):
    """Holes in cheese that lie flat: (x, y, z, r)."""
    c = Clay()
    for x, y, z, r in spots:
        c.ball((x, y, z), (r, r * 0.14, r), "#e2981a", 2, gloss=0.2).ball((x, y + r * 0.04, z + r * 0.16), (r * 0.72, r * 0.13, r * 0.66), "#c57c10", 1, gloss=0.2)
    return c


def desk_lamp():
    c = Clay()
    foot, elbow, head = np.array((-0.17, 0.05, -0.09)), np.array((-0.24, 0.21, 0.09)), np.array((-0.03, 0.325, 0.19))
    way, spot, r1 = np.array((-0.32, 0.5, 0.78)), np.array((0.13, 0.0, -0.12)), 0.2
    way = way / np.linalg.norm(way)
    lamp = head - way * 0.125
    base = Clay().lathe([(0.112, 0), (0.124, 0.012), (0.124, 0.046), (0.114, 0.058), (0, 0.06)], ["#e39a1c", "#f2ad26", "#ffc938", "#ffd65a"], fewer(36), gloss=0.5)
    base.put(_cheese_holes([(-0.055, 0.059, -0.06, 0.023), (0.05, 0.059, -0.072, 0.017), (0.075, 0.059, 0.025, 0.021), (-0.08, 0.059, 0.035, 0.015)]))
    c.put(lights.lit(base, spot + (0, 0.1, 0), 0.42, "#fff0a0", 0.6, 3), foot * (1, 0, 1))
    for points in ([foot + (0.01, 0.02, 0), (foot + elbow) / 2 + (-0.025, 0.01, 0), elbow], [elbow, (elbow + head) / 2 + (-0.015, 0.025, 0), head + way * 0.012]):
        c.put(lights.lit(_fried_sausage(points, 0.036), spot + (0, 0.12, 0), 0.4, "#ffc83c", 0.7, 3))
    c.ball(elbow + _TO_CHEF * 0.024, 0.027, "#ffd24a", 2, gloss=0.9)
    shade = Clay().lathe([(0.104, 0), (0.124, 0.002)], "#ff9c7c", fewer(36), gloss=0.5)
    shade.lathe([(0.124, 0.002), (0.13, 0.016), (0.127, 0.05), (0.104, 0.092), (0.06, 0.118), (0, 0.122)], ["#ff6a48", "#ee3a24", "#e2301f", "#e2301f", "#d62a1a"], fewer(36), gloss=0.9)
    shade.lathe([(0, 0.05), (0.06, 0.04), (0.104, 0)], ["#fff09a", "#ffb92e"], fewer(36), gloss=GLOW)
    shade.lathe([(0.075, 0.108), (0.03, 0.13), (0, 0.132)], "#4fae3a", 20, gloss=0.4, wobble=lambda a, q, y: (q * (1 if round(a / TAU * 20) % 4 < 2 else 0.45), y + 0.01 * (q > 0.05 and round(a / TAU * 20) % 4 > 1)))
    c.put(shade, lamp, **_facing(way))
    run = lambda a, q, y: (q * (1 + 0.075 * math.sin(5 * a) + 0.045 * math.sin(3 * a + 1)), y)
    c.put(lights.lit(Clay().lathe([(r1 * 0.97, 0), (r1, 0.006), (r1 * 0.95, 0.012), (r1 * 0.8, 0.013), (0, 0.013)], ["#e8941a", "#f7b02a", "#ffc02e", "#ffc02e"], fewer(60), gloss=0.7, wobble=run), (0, 0.05, 0), r1, "#ffd84a", 0.6, 2), spot)
    c.put(_light_beam(lamp - way * 0.004, 0.062, spot + (0, 0.012, 0), r1 * 0.59, _CHEESE_LIGHT, way))
    for x, z, q in ((-0.15, -0.055, 0.017), (0.045, -0.172, 0.02), (0.158, -0.035, 0.018), (-0.075, -0.152, 0.012)):
        c.ball(spot + (x, 0.012, z), (q, 0.004, q * 0.9), "#d98312", 2, gloss=0.3)
    return _fit(c)


def headlight_car():
    c, wheel = Clay(), _cucumber_coin(0.108, 0.06, tones=("#f6ffdc", "#d6f29a")).lathe([(0, 0), (0.105, 0)], "#235f2a", fewer(26))
    c.put(_cucumber_cab(), (0, 0.165, 0.025))
    b = np.arange(fewer(32)) * TAU / fewer(32)
    nose = [(0.19 * np.sign(x) * abs(x) ** 0.5, 0.085 * np.sign(z) * abs(z) ** 0.5) for x, z in zip(np.cos(b), np.sin(b))]
    c.put(_thick_slice(nose, 0.045, ("#1f5a2a", "#2c7a34"), 0.6, 0.05), (0, 0.128, -0.227), pitch=-58)
    c.put(_fried_sausage([(-0.17, 0.05, -0.255), (0, 0.04, -0.282), (0.17, 0.05, -0.255)], 0.028, 0, "#a5dd62"))
    for k in (-1, 1):
        c.put(_tinted(_grilled_link([(k * 0.08, 0.125, -0.25), (k * 0.08, 0.13, 0.0), (k * 0.08, 0.125, 0.285)], 0.086, 4, (0, 0.85, -0.5)), "#a8602a", 0.3))
        for z in (-0.125, 0.155):
            c.put(Clay().put(wheel, roll=-k * 90), (k * 0.155, 0.108, z))
        egg = lights.lit(_egg_white(_egg_edge(0.09, 4 + k, 40), 0.03), (0, 0.06, 0), 0.1, "#ffc83c", 0.5, 3)
        c.put(egg.put(_shining_ball((0.055, 0.046, 0.055), ("#ffa414", "#ffcb2a", "#fff09a"), (0.45, 0.8), up=90, n=26), (0, 0.026, 0)), (k * 0.1, 0.152, -0.26), pitch=-58)
    return _fit(Clay().put(c, yaw=-36))


# ---- traffic_light
def _signal_hood(r, colour, inner, h=0.075, out=0.05):
    """The hood over a lamp that lies flat: a piece of peel bent round its far half. h: how far it stands out, out: how far its front edge lies above its foot."""
    a, lip = np.linspace(-0.15, math.pi + 0.15, 9 if clay.LOD else 19), lambda b: 0.25 + 0.75 * max(0, math.sin(b)) ** 0.8
    at = lambda b, q, y: (q * (1 + 0.12 * y) * math.cos(b), y * h * lip(b), q * (1 + 0.12 * y) * math.sin(b) + out * y * max(0, math.sin(b)))
    c = Clay()
    for s, q, tone in ((1, r * 1.16, colour), (-1, r * 1.04, inner)):
        c.grid([[at(b, q, y) for y in (0, 0.5, 1)] for b in a], tone, 0.4, normals=np.array([[(s * math.cos(b), 0.2 * s, s * math.sin(b))] * 3 for b in a]))
    return c.grid([[at(b, q, 1) for q in (r * 1.04, r * 1.16)] for b in a], "#8fd054", 0.4, normals=np.tile((0.0, 1.0, 0.0), (len(a), 2, 1)))


def traffic_light():
    peel, dark, flesh = "#2c7a34", "#14381f", "#cdf08e"
    w, l, r, gap = 0.128, 0.3, 0.087, 0.192
    box = curve([(w, -l * 0.76), (w * 0.88, -l * 0.95), (0, -l), (-w * 0.88, -l * 0.95), (-w, -l * 0.76), (-w, 0), (-w, l * 0.76), (-w * 0.88, l * 0.95), (0, l), (w * 0.88, l * 0.95), (w, l * 0.76), (w, 0)], 36 if clay.LOD else 84, True)[::-1]
    rows = ((0, 0, 0), (0.86, 0.94, 0.0), (1, 1, 0.03), (1.0, 1.0, 0.065), (0.95, 0.98, 0.083), (0.9, 0.955, 0.085), (0.87, 0.945, 0.075), (0, 0, 0.075))
    case, c = Clay().grid([[(x * f, y, z * g) for f, g, y in rows] for x, z in box], np.tile([rgb(q) for q in ("#1f5a2a", "#1f5a2a", peel, "#48a046", flesh, flesh, dark)], (len(box), 1, 1)), 0.4, wrap_u=True), Clay()
    for z, tone in ((gap, "#ff5a34"), (0.0, "#ffc83c"), (-gap, "#9cf25a")):
        for k in (-1, 1):                                                        # flaps of peel at both sides
            wing = [(w * 0.9, 0.055), (w * 1.62, 0.085), (w * 1.6, 0.04), (w * 0.9, -0.06)]
            c.put(_thick_slice([(k * (x - w * 1.2), q) for x, q in wing], 0.035, ("#1f5a2a", peel, "#8fd054", peel), 0.4, 0.04), (k * w * 1.2, 0.02, z))
        case.put(_signal_hood(r, peel, "#1f5a2a", 0.05, 0.018), (0, 0.073, z))
        case = lights.lit(case, (0, 0.12, z), 0.125, tone, 0.7, 3)
    c.put(case)
    c.put(_tomato_coin(r, 0.024, True), (0, 0.075, gap)).put(_cucumber_coin(r, 0.024, True), (0, 0.075, -gap))
    c.put(_egg_white(_egg_edge(r * 1.03, 7, 40), 0.024), (0, 0.075, 0)).put(_shining_ball((r * 0.68, r * 0.5, r * 0.68), _YOLK_LIGHT, (0.5, 0.82), up=74, n=30), (0, 0.093, 0))
    c = Clay().put(c, pitch=-36)
    return _fit(c.put(_cucumber_coin(0.17, 0.035, seeds=12), (0, -0.19, -0.26)))


# ---- magma_steak
def _cut_off(line, at, way, mark):
    """What is left of a closed line [(corner, mark of the next edge)] on the side of `at` that `way` doesn't look at; the new edge gets the mark."""
    out, side = [], [(np.asarray(p) - at) @ way for p, _ in line]
    for i, (p, old) in enumerate(line):
        j = (i + 1) % len(line)
        if side[i] <= 0:
            out.append((p, old))
        if side[i] * side[j] < 0:
            out.append((np.asarray(p) + (np.asarray(line[j][0]) - p) * side[i] / (side[i] - side[j]), mark if side[i] <= 0 else old))
    return out


def _cracked(outline, seeds, rough=0.12):
    """An outline broken into one piece round each of the seeds: [(corners, for each edge: is it a crack)], and the cracks: [(points from end to end)].
    They run zigzag, the same on both their sides."""
    pieces, cracks = [], []
    for i, s in enumerate(seeds):
        line = [(p, None) for p in outline]
        for j, o in enumerate(seeds):
            if j != i:
                way = np.subtract(o, s) / np.linalg.norm(np.subtract(o, s))
                line = _cut_off(line, (np.asarray(s) + o) / 2, way, j)
        pts, crack = [], []
        for (a, on), (b, _) in zip(line, line[1:] + line[:1]):
            steps = []
            if on is not None:
                lo, hi = (a, b) if i < on else (b, a)
                rnd, way = random.Random(97 * min(i, on) + max(i, on)), np.subtract(hi, lo)
                steps = [np.add(lo, way * t + np.array((-way[1], way[0])) * rnd.uniform(-1, 1) * rough) for t in ((0.3, 0.65) if np.linalg.norm(way) > 0.09 else (0.5,))]
                if i < on:
                    cracks.append([lo, *steps, hi])
                steps = steps if i < on else steps[::-1]
            pts += [a, *steps]
            crack += [on is not None] * (len(steps) + 1)
        pieces.append((np.array(pts), crack))
    return pieces, cracks


def _molten(path, wide, tones=("#ffb52a", "#ffdc48", "#fff6b0"), flat=0.42):
    """What runs out of the hot steak along path (points (x, y, z, share of wide)): the brightest in its middle."""
    q, b = curve(path, 9 if clay.LOD else 30), np.linspace(0, math.pi / 2, 3 if clay.LOD else 7)[1:]
    end = (q[-1, :3] - q[-2, :3]) / np.linalg.norm(q[-1, :3] - q[-2, :3])
    way = np.concatenate([q[:, :3], q[-1, :3] + np.outer(np.sin(b), end) * wide * q[-1, 3]])
    fat = wide * np.concatenate([q[:, 3], np.cos(b) * q[-1, 3]])
    return _long_body(way, fat, lambda i, a: tones[2 if abs(a - 90) < 20 else 1 if abs(a - 90) < 62 or i > len(q) * 0.7 else 0], flat=flat, n=12 if clay.LOD else 18, gloss=GLOW)


def _lava_pool(spots, layers):
    """A pool that ran together from several spots (x, z, size). layers: (how near to them, height, colour, gloss), from its edge to its hot middle."""
    c, mid = Clay(), np.mean([q[:2] for q in spots], 0)
    q, a = np.linspace(0.42, 0.02, 60)[:, None], np.linspace(0, TAU, 33 if clay.LOD else 66, endpoint=False)
    x, z = mid[0] + q * np.cos(a), mid[1] + q * np.sin(a)
    heat = sum(np.exp(-((x - u) ** 2 + (z - v) ** 2) / r ** 2) for u, v, r in spots)
    for level, y, tone, gloss in layers:
        far = q[np.argmax(heat > level, 0), 0]
        far = (np.roll(far, 1) + 2 * far + np.roll(far, -1)) / 4
        c.put(_dough_rows(np.stack([far * np.cos(a), far * np.sin(a)], 1), (0, 0), [(0, 0), (0, y * 0.6), (0.12, y), (1, y * 1.1)], tone, gloss), (mid[0], 0, mid[1]))
    return c


def _crust_piece(pts, crack, h, rnd):
    """One piece of the steak's broken crust, fat along its outer edge, on it the bars of the grill. crack: for each of its edges, whether it lies at a crack."""
    c = Clay()
    m, tilt, up = np.mean(pts, 0), np.array((rnd.uniform(-0.1, 0.1), rnd.uniform(-0.1, 0.1))), h * rnd.uniform(1.0, 1.12)
    far, top = np.linalg.norm(pts - m, axis=1)[:, None], np.array((-tilt[0], 1, -tilt[1]))
    high = lambda w, y: (w[0], up * y + (w - m) @ tilt * y, w[1])
    for (q0, y0), (q1, y1), tone, edge in (((0.02, 0), (0.014, 0.5), "#5a2818", "#ff7a1f"), ((0.014, 0.5), (0.014, 0.84), "#7d3c24", "#c04a1c"), ((0.014, 0.84), (0.028, 1), "#ffdca8", "#80381e"), ((0.028, 1), (1, 1.0), "#54291a", "#54291a")):
        p, q = (np.array([high(w, y) for w in (pts - (pts - m) / far * f if f < 1 else 0 * pts + m)]) for f, y in ((q0, y0), (q1, y1)))
        for k in range(len(pts)):
            e = (k + 1) % len(pts)
            n = np.cross(q[k] - p[k], p[e] - p[k])
            n = top if q1 == 1 else n / max(np.linalg.norm(n), 1e-9) * (1 if n @ ((p[k] + q[k] + p[e]) / 3 - (m[0], up * 0.3, m[1])) > 0 else -1)
            c.add([(p[k], p[e], q[e]), (p[k], q[e], q[k])], [[n] * 3] * 2, edge if crack[k] else tone, 0.35)
    d, inner = np.array((0.5, 0.866)), pts - (pts - m) / far * 0.034
    for off in np.arange(-6, 7) * 0.062:
        u, hit = inner @ (d[1], -d[0]) - off, []
        for k in range(len(u)):
            if u[k] * u[k - 1] < 0:
                hit.append((inner[k] + (inner[k - 1] - inner[k]) * u[k] / (u[k] - u[k - 1])) @ d)
        if hit and max(hit) - min(hit) > 0.035:
            a, b = (np.array((d[1], -d[0])) * off + d * w for w in (min(hit), max(hit)))
            c.tube([np.add(high(a + (b - a) * t, 1), (0, 0.0005, 0)) for t in (0, 0.15, 0.85, 1)], [0.003, 0.0085, 0.0085, 0.003], "#26100a", 4 if clay.LOD else 6, 0.2)
    return c


def magma_steak():
    line = curve([(-0.33, 0.02), (-0.29, 0.15), (-0.15, 0.215), (0.01, 0.18), (0.15, 0.2), (0.28, 0.17), (0.335, 0.06), (0.28, -0.05), (0.15, -0.075), (0.05, -0.12), (-0.06, -0.19), (-0.2, -0.18), (-0.3, -0.1)], 40 if clay.LOD else 64, True)[::-1]
    seeds = [(-0.25, 0.09), (-0.24, -0.07), (-0.09, 0.13), (-0.09, -0.03), (-0.09, -0.18), (0.07, 0.03), (0.13, 0.16), (0.23, 0.01), (0.29, 0.13)]
    (pieces, cracks), c, h, rnd = _cracked(line, seeds), Clay(), 0.1, random.Random(3)
    c.put(_dough_rows((line - line.mean(0)) * 0.95 + line.mean(0), (0, 0), [(0, 0), (0, h * 0.7), (1, h * 0.72)], ["#c42a12", "#ff5a18"], GLOW))
    for pts, crack in pieces:
        c.put(_crust_piece(pts, crack, h, rnd))
    for way in cracks:                                                           # the hottest runs in the middle of the cracks
        c.tube([(x, h * 0.74, z) for x, z in way], 0.0085, "#ffdc48", 5, GLOW)
        for x, z in (way[0], way[-1]):
            c.ball((x, h * 0.74, z), 0.0085, "#ffdc48", 1, gloss=GLOW)
    turn, at, feet = rot(0, -14, 0), np.array((0, 0.012, 0.09)), []
    c = Clay().put(c, at, pitch=-14)
    for way in cracks:
        for e, i in ((way[0], way[1]), (way[-1], way[-2])):
            if e[1] < -0.04 and sum(np.linalg.norm(np.subtract(e, w[k])) < 0.01 for w in cracks for k in (0, -1)) == 1:  # a crack that opens to the chef runs over
                (x, y, z), (a, b, d) = turn @ (e[0], h * 0.84, e[1]) + at, turn @ (i[0], h * 0.78, i[1]) + at
                o = np.subtract(e, i) / np.linalg.norm(np.subtract(e, i)) * (0.5, 0) + (0, -1)
                feet.append((x + o[0] * 0.08, z - 0.085))
                c.put(_molten([((x + a) / 2, (y + b) / 2, (z + d) / 2, 0.3), (x, y + 0.004, z, 0.45), (x + o[0] * 0.025, y * 0.72, z - 0.026, 0.75), (x + o[0] * 0.045, y * 0.36, z - 0.04, 0.85), (x + o[0] * 0.08, 0.022, z - 0.085, 0.9)], 0.036))
    c.put(_lava_pool([(x, z, 0.085) for x, z in feet] + [(-0.02, -0.12, 0.12), (-0.2, -0.08, 0.08), (0.2, -0.05, 0.1), (-0.06, -0.24, 0.06), (0.12, -0.2, 0.055)], ((0.3, 0.014, "#d42a14", 0.9), (0.5, 0.02, "#ff7a1c", 0.9), (0.88, 0.024, "#ffb52a", GLOW), (1.1, 0.027, "#ffdc48", GLOW))))
    for x, z, y, tilt, turn in ((-0.305, -0.1, 0.02, -28, -6), (0.29, -0.1, 0.02, -28, 24)):
        c.put(Clay().put(_tomato_coin(0.068, 0.022, True), pitch=tilt), (x, y, z), yaw=turn)
    return _fit(c)


# ---- festive_tree
def _shining_tomato(r=0.03):
    """A small tomato lit from inside, with its green star: a bauble."""
    c = _shining_ball(r, _TOMATO_LIGHT, (0.3, 0.74), turn=-14, up=56, n=16)
    return c.lathe([(r * 0.62, r * 0.84), (r * 0.2, r * 1.04), (0, r * 1.05)], "#4fae3a", 10, gloss=0.4, wobble=lambda a, q, y: (q * (1 if round(a / TAU * 10) % 2 else 0.35), y))


def _sausage_present(length=0.165, r=0.035):
    """A short fat sausage with a ribbon of chives round it."""
    c = _fried_sausage([(-length / 2 + r, r, 0), (0, r, 0), (length / 2 - r, r, 0)], r, 2, "#d9683c", first=0.02)
    a = np.linspace(0, TAU, 11 if clay.LOD else 21)
    c.tube([(0, r + r * 1.05 * math.cos(q), r * 1.05 * math.sin(q)) for q in a], r * 0.2, "#a4e05a", 5, 0.4, cap=False)
    for k in (-1, 1):
        c.ball((k * r * 0.5, r * 2.2, -r * 0.1), (r * 0.52, r * 0.22, r * 0.34), "#a4e05a", 1, roll=k * 24, gloss=0.4)
    return c


def festive_tree():
    t, bulbs, up = Clay(), [], 0.085
    t.put(_fried_sausage([(0, 0.0, 0), (0, 0.06, 0), (0, 0.12, 0)], 0.052, 0, "#b8432a"))
    tiers = ((0.255, 0.0, 0.105), (0.205, 0.075, 0.175), (0.15, 0.15, 0.24), (0.096, 0.215, 0.3))
    for i, (r, y0, y1) in enumerate(tiers):
        t.lathe([(r * 0.72, up + y0 + 0.02), (0.01, up + y1)], "#2a7430", fewer(20))
        t.put(_lettuce_bed((7, 6, 5, 4)[i], math.hypot(r, y1 - y0), i, -math.degrees(math.atan2(y1 - y0, r)), up + y1, spread=48 + 4 * i, ruffle=0.075, bulge=0.12))
        for a in ((-64, -23, 23, 64), (-44, 0, 44), (-24, 26), (0,))[i]:
            b = math.radians(a)
            t.put(_shining_tomato(0.033 - 0.002 * i), (r * 0.9 * math.sin(b), up + y0 + 0.028, -r * 0.9 * math.cos(b)))
    for i in range(3):                                                           # a string of lamps winds round the tree
        at = lambda a: (lambda b, y: ((0.27 - 0.72 * y) * math.sin(b), up + y, (0.72 * y - 0.27) * math.cos(b)))(math.radians(a), 0.066 + 0.0735 * (i + a / 360))
        t.tube([at(a) for a in np.linspace(-88, 88, 9 if clay.LOD else 17)], 0.0045, "#ffc83c", 5, GLOW)
        bulbs += [at(a) for a in np.linspace(-66, 66, 6 - i)]
    t.put(lights.lamps(bulbs, 0.016))
    c = Clay().put(t, pitch=30)
    c.put(lights.star(0.088, 0.034), np.array((0, up + 0.315, 0)) @ rot(0, 30, 0).T, pitch=-46)
    c.put(_sausage_present(), (-0.115, 0, -0.1), yaw=22).put(_sausage_present(), (0.115, 0, -0.1), yaw=-22)
    return _fit(c)


def fire_bowl():
    c, n, bacon = Clay(), 32 if clay.LOD else 72, Clay()
    c.lathe([(0.1, 0), (0.108, 0.012), (0.09, 0.026), (0.045, 0.045), (0.034, 0.075), (0.045, 0.1), (0.08, 0.115)], [_GOLD_CAP, "#ffd65a", _GOLD_CAP, "#e89a1c", _GOLD_CAP, "#ffd65a"], fewer(30), gloss=0.9)
    c.lathe(curve([(0.05, 0.1), (0.15, 0.118), (0.235, 0.165), (0.285, 0.23), (0.295, 0.29)], 9 if clay.LOD else 16), "#e2301f", n, gloss=1.0)
    c.lathe([(0.295, 0.29), (0.307, 0.302), (0.303, 0.32), (0.28, 0.324), (0.262, 0.31), (0.25, 0.27)], ["#e2301f", "#ff6a48", "#ff9c7c", "#ff7a52", "#f4551e"], n, gloss=0.7)
    c.lathe([(0.25, 0.27), (0.2, 0.21), (0.1, 0.19), (0, 0.188)], ["#ff7a1c", "#ffa51a", "#ffc83c"], n, gloss=GLOW)
    for x, z, h, w, seed, roll in ((-0.155, 0.03, 0.31, 0.12, 0, 10), (-0.06, 0.1, 0.43, 0.13, 2, 3), (0.08, 0.1, 0.38, 0.12, 4, -5), (0.17, 0.03, 0.31, 0.12, 1, -10)):
        bacon.put(_brazier_rasher(h, w, seed), (x, 0.2, z), roll=roll)
    c.put(lights.lit(bacon, (0, 0.33, -0.08), 0.3, "#ffb52e", 0.5, 3))
    c.put(_flame_of(0.3, 0.37, ((-0.3, -0.1, 0.72, 0.4), (0.3, 0.1, 0.8, 0.4), (0.0, 0.05, 1.0, 0.6)), (), ("#ff8a1c", "#ffb92e", "#ffe066", "#fffbd8"), (1.0, 0.8, 0.58, 0.34), 0, 0.3), (0, 0.2, 0.1))
    return _fit(_lettuce_bed(8, 0.2, 2, 2, ruffle=0.05, bulge=0.08).put(Clay().put(c, (0, 0.015, 0), pitch=31)))


# ---- moon_landing
def _cheese_moon(r=0.3, low=-0.16):
    """The upper part of a big round cheese: a moon whose holes are craters full of light."""
    t = np.linspace(math.acos(-low / r), 0, 7 if clay.LOD else 14)
    ball = Clay().lathe(np.stack([r * np.sin(t), r * np.cos(t) + low], 1), "#f7bf3a", fewer(56), gloss=0.4)
    c = Clay()
    for turn, up, q in ((-73, 38, 0.044), (-26, 38, 0.044), (12, 45, 0.03), (40, 35, 0.046), (78, 47, 0.036), (-104, 53, 0.034), (-4, 63, 0.022), (125, 50, 0.05), (180, 47, 0.045), (-135, 50, 0.05)):
        b, e = np.radians((turn, up))
        way = np.array((math.sin(b) * math.cos(e), math.sin(e), -math.cos(b) * math.cos(e)))
        at = way * (r - q * q / r * 0.2) + (0, low, 0)
        ball = lights.lit(ball, at + way * 0.05, q * 2.1, "#fff3a0", 0.9, 3)
        hole = Clay().lathe([(q * 1.24, -0.016), (q * 1.1, 0.008), (q * 0.95, 0.005)], ["#ffd65a", "#c9800f"], fewer(26), gloss=0.3)
        hole.lathe([(q * 0.96, 0.006), (q * 0.74, 0.003), (q * 0.45, 0.003), (0, 0.003)], ["#ffb92e", "#ffe15a", "#fffbd0"], fewer(26), gloss=GLOW)
        c.put(hole, at, **_facing(way))
    return c.put(ball)


def _cucumber_flag(w=0.13, h=0.075):
    """A long slice of cucumber that waves on its stick, seen from both sides."""
    c, x = Clay().tube([(0, 0, 0), (0, 0.2, 0)], 0.0065, "#e8c88a", 6, 0.3), np.linspace(0, 1, 6 if clay.LOD else 14)
    rows, tones = (0, 0.13, 0.36, 0.64, 0.87, 1), ("#2c7a34", "#e4f8b4", "#b4e06c", "#e4f8b4", "#2c7a34")
    for s in (-1, 1):
        pts = np.array([[(w * k, 0.195 - h * q - 0.012 * k * k, 0.016 * math.sin(6.5 * k) + s * 0.003) for k in x] for q in rows])
        c.grid(pts, [[rgb(t)] * (len(x) - 1) for t in tones], 0.4, normals=np.tile((0.0, 0.0, float(s)), (*pts.shape[:2], 1)))
        for k in (0.2, 0.4, 0.6, 0.8):
            c.ball((w * k, 0.195 - h * 0.5 - 0.012 * k * k, 0.016 * math.sin(6.5 * k) + s * 0.004), (w * 0.055, h * 0.075, 0.003), "#fbffe0", 1, gloss=0.4)
    return c


def moon_landing():
    c, hull = _cheese_moon(), np.array((-0.03, 0.25, -0.005))
    c.put(_cucumber_flag(), (0.115, 0.09, 0.06), pitch=12, roll=-6)
    legs = Clay()
    for x, z in ((-0.145, -0.1), (0.115, -0.115), (0.11, 0.09), (-0.165, 0.08)):
        foot, start = np.array((x, math.sqrt(0.09 - x * x - z * z) - 0.16, z)), hull + (np.sign(x) * 0.05, -0.02, np.sign(z) * 0.03)
        legs.tube([start, (start + foot) / 2 + (np.sign(x) * 0.022, 0.025, 0), foot], 0.0145, "#2f8a3a", 8, 0.5).put(_cucumber_coin(0.038, 0.016, seeds=0), foot - (0, 0.006, 0), **_facing(foot + (0, 0.16, 0)))
    c.put(legs)
    egg = _egg_white(_egg_edge(0.128, 5, 48), 0.045).put(_shining_ball((0.062, 0.055, 0.062), _YOLK_LIGHT, (0.48, 0.82), up=74, n=30), (0, 0.042, 0))
    c.ball(hull - (0, 0.012, -0.01), (0.085, 0.05, 0.07), "#fff6e2", 2, gloss=0.4)
    c.put(lights.lit(egg, (0, 0.1, 0), 0.13, "#ffc83c", 0.6, 3), hull, pitch=-34)
    c.tube([hull + (0.045, 0.06, 0.06), hull + (0.06, 0.115, 0.075)], 0.0065, "#2f8a3a", 6, 0.4).put(_shining_ball(0.019, _TOMATO_LIGHT, n=14), hull + (0.061, 0.122, 0.075))
    return _fit(c)


def _tiki_head(deep=0.5):
    """The skin of the mask, as from _turned_skin(), and on(x, y): the spot (a, t) on it that is seen there from the front. deep: as a share of its width."""
    at = _turned_skin([(0.02, -0.03), (0.11, -0.027), (0.17, 0.01), (0.212, 0.1), (0.236, 0.25), (0.252, 0.4), (0.25, 0.49), (0.22, 0.54), (0.05, 0.555)], lambda a: 1 / np.hypot(np.sin(a), np.cos(a) / deep))
    t = np.linspace(0, 1, 101)
    high, wide = at(t, 0.0)[:, 1], at(t, math.pi / 2)[:, 0]

    def on(x, y):
        s = x / np.interp(y, high, wide)
        return math.atan2(s, deep * math.sqrt(1 - s * s)), float(np.interp(y, high, t))
    return at, on


def _tiki_lock(x, lean, h, w, seed):
    """A lock of its hair: a rasher that stands up like a tongue of fire."""
    v = np.linspace(0, 1, 10 if clay.LOD else 30)
    path = np.stack([x + lean * v ** 1.3 + 0.03 * np.sin(5.4 * v + seed) * v ** 0.5, 0.565 + h * v, 0.012 * np.sin(13 * v + seed) - (0.02 if x else 0.045)], 1)
    return _rasher(path, (1, -0.8 * lean / h, 0), w * (1 - 0.92 * v ** 3.4), seed, 0.012)


def _tiki_cheese(r=0.268, deep=0.56):
    """The band round its forehead: a slice of cheese that melts."""
    drip = lambda a: sum(far * math.exp(-(((math.degrees(a) - way + 180) % 360 - 180) / 8) ** 2) for way, far in ((-152, 0.06), (-128, 0.03), (-90, 0.045), (-55, 0.03), (-26, 0.065)))
    c = Clay().lathe([(r - 0.02, 0.485), (r, 0.49), (r + 0.006, 0.52), (r, 0.56), (r - 0.03, 0.575), (0, 0.58)], ["#f2a81e", "#ffc42e", "#ffcf3e", "#ffdc5a", "#ffdc5a"], fewer(64), gloss=0.8, squash=deep,
                     wobble=lambda a, q, y: (q, y - drip(a) * (y < 0.5)))
    for x, y, q in ((-0.14, 0.528, 0.021), (0.02, 0.534, 0.026), (0.165, 0.526, 0.018)):
        c.ball((x, y, -deep * math.sqrt((r + 0.004) ** 2 - x * x)), (q, q * 0.9, 0.006), "#d98312", 1, yaw=-0.6 * math.degrees(math.asin(x / r)), gloss=0.3)
    return c


def _tiki_fire():
    """The flames behind its hair, the same from behind: three tones, each brighter one smaller and nearer."""
    line = np.array([(-0.2, 0), (-0.455, 0.25), (-0.27, 0.16), (-0.31, 0.345), (-0.16, 0.2), (-0.12, 0.4), (0, 0.22),
                     (0.115, 0.415), (0.16, 0.2), (0.31, 0.355), (0.27, 0.16), (0.455, 0.265), (0.2, 0)])  # up to a tip, down between two tongues, up again ...
    u, c = np.linspace(0, 1, fewer(9))[:, None], Clay()
    edge = np.concatenate([a + (b - a) * u + 0.3 * u * (1 - u) * (a - b)[::-1] * (1, -1) for a, b in zip(line, line[1:])])
    for i, colour in enumerate(("#ff5a1c", "#ff9a1c", "#ffd23c")):
        for s in (-1, 1):
            rows = [np.insert(edge * k, 2, s * (0.002 + 0.004 * i), 1) for k in (1 - 0.18 * i, 0)]
            c.grid(np.stack(rows, 1), colour, GLOW, normals=np.full((len(edge), 2, 3), (0, 0, s)))
    return c


def tiki_mask():
    """A mask cut from a cucumber, light in it, its hair on fire. Upright, looking to the chef; then it leans back."""
    (at, on), pale, clear = _tiki_head(), "#8fd050", ("#ff8c14", "#ffc52a", "#fff3a0")
    c = _skin(at, lambda t, a: ("#2c7a34", "#246a2d", "#358a3b", "#246a2d")[int(a * 30 / TAU) % 4], n=32, gloss=0.2)
    for k in (-1, 1):
        c.put(_cucumber_coin(0.1, 0.04, tones=("#c8ee82", "#a2da5e")), (k * 0.283, 0.285, 0.01), pitch=-90)
    for x, y, r in ((0, 0.13, 0.2), (-0.11, 0.35, 0.14), (0.11, 0.35, 0.14)):
        c = lights.lit(c, (x, y, -0.23), r, "#ffc83c", 0.5, 3)
    for k in (-1, 1):
        b = np.arange(fewer(28)) * TAU / fewer(28)
        c.put(_cut_light(at, [on(k * 0.114 + x, 0.338 + y) for x, y in zip(0.086 * np.cos(b), 0.074 * np.sin(b))], None, clear, "#1c4a22", 0.01, (1, 0.8, 0.56)))
        pupil = Clay().ball((0, 0.005, 0), (0.031, 0.012, 0.035), "#143a1a", 2, gloss=GLOW).ball((0.011, 0.017, 0.013), 0.01, "#ffffff", 1, gloss=GLOW)
        _stick(c, pupil, at, *on(k * 0.108, 0.334)[::-1])
        for y in (0.27, 0.24):
            c.put(_line(at, [on(k * x, y + z)[::-1] for x, z in ((0.215, 0.012), (0.15, -0.012))], 0.006, pale))
    grin = curve([(-0.19, 0.212), (-0.1, 0.172), (0, 0.16), (0.1, 0.172), (0.19, 0.212), (0.168, 0.105), (0.095, 0.038), (0, 0.02), (-0.095, 0.038), (-0.168, 0.105)], fewer(40), True)
    c.put(_cut_light(at, [on(*p) for p in grin], [on(x, 0.085 + 1.6 * x * x) for x in (-0.12, -0.06, 0, 0.06, 0.12)], ("#e8480c", "#ff7a14", "#ffa51e"), "#a4e064", 0.01, (1, 0.8, 0.5)))
    for x in (-0.11, -0.037, 0.037, 0.11):                                       # its teeth
        top, low, w = 0.168 + 1.1 * x * x, 0.096 + 1.5 * x * x, 0.0335
        c.put(_cut_light(at, [on(*p) for p in _rounded([(x - w, top), (x + w, top), (x + w * 0.96, low), (x - w * 0.96, low)], 0.22)], None, ("#ffdc5a", "#fff6b8"), None, shares=(1, 0.72), off=0.008))
    for x in (-0.09, -0.045, 0, 0.045, 0.09):
        c.put(_line(at, [on(x * 1.05, 0.004 + 1.2 * x * x)[::-1], on(x * 0.9, 1.4 * x * x - 0.02)[::-1]], 0.006, pale))
    brow = curve([(-0.213, 0.388), (-0.172, 0.436), (-0.097, 0.453), (0.0, 0.415), (0.097, 0.453), (0.172, 0.436), (0.213, 0.388)], fewer(24))
    c.tube([at(*on(*p)[::-1], 0.012) for p in brow], [0.01] + [0.022] * (len(brow) - 2) + [0.01], pale, fewer(8), 0.5)
    c.put(_skin(_form(*((*at(*on(0, y)[::-1]), w, w * 0.9) for y, w in ((0.42, 0.022), (0.34, 0.028), (0.275, 0.04), (0.25, 0.042))), up=(0, 0, -1)), pale, n=14, gloss=0.5))
    for k in (-1, 1):
        c.ball(at(*on(k * 0.045, 0.247)[::-1], 0.014), (0.03, 0.025, 0.028), pale, 2, gloss=0.5)
    hair = Clay()
    for lock in ((-0.2, -0.13, 0.2, 0.105, 1), (0.2, 0.13, 0.2, 0.105, 2.6), (-0.108, -0.06, 0.3, 0.11, 0.2), (0.112, 0.065, 0.3, 0.11, 3.4), (0.0, 0.0, 0.36, 0.115, 5)):
        hair.put(_tiki_lock(*lock))
    c.put(_tiki_cheese()).put(lights.lit(hair, (0, 0.6, -0.14), 0.24, "#ffb52e", 0.5, 3))
    return _seen_leaning(c.put(_tiki_fire(), (0, 0.55, 0.05)), 62)


# ---- fire_engine
def _beacon(r=0.036, colours=lights.SEA):
    """A signal lamp on a dark foot."""
    c = Clay().lathe([(r * 1.15, 0), (r * 1.15, r * 0.35), (r * 0.9, r * 0.45)], "#3a3f4a", fewer(18), gloss=0.6)
    return c.put(_shining_ball((r, r * 1.15, r), colours, n=20), (0, r * 0.9, 0))


def fire_engine():
    c, red, glass = Clay(), "#e2301f", "#9fdcf2"
    c.ball((0, 0.135, 0.09), (0.105, 0.078, 0.18), red, 3, box=0.4, gloss=0.9).ball((0, 0.16, -0.155), (0.108, 0.115, 0.095), red, 3, box=0.45, gloss=0.9)
    c.ball((0, 0.075, 0.0), (0.1, 0.03, 0.235), "#3a2a2a", 2, box=0.4, gloss=0.4)
    c.ball((0, 0.205, -0.232), (0.084, 0.044, 0.02), glass, 3 - clay.LOD, box=0.45, gloss=1.0, pitch=8)
    for x, w in ((-0.045, 0.012), (-0.017, 0.006)):                              # the sky in the windscreen
        c.add([[(x - w, 0.182, -0.2575), (x + w, 0.182, -0.2575), (x + w + 0.022, 0.236, -0.2505)], [(x - w, 0.182, -0.2575), (x + w + 0.022, 0.236, -0.2505), (x - w + 0.022, 0.236, -0.2505)]], [[(0, 0.2, -1)] * 3] * 2, "#eafbff", 0.8)
    c.lathe([(0.052, 0.272), (0.02, 0.285), (0, 0.286)], "#4fae3a", 20, (0, 0, -0.11), 0.4, wobble=lambda a, q, y: (q * (1 if round(a / TAU * 20) % 4 < 2 else 0.4), y))
    c.tube([(0, 0.28, -0.11), (0.006, 0.31, -0.1)], 0.007, "#3f8a30", 6)
    for k in (-1, 1):
        c.ball((k * 0.1, 0.205, -0.165), (0.012, 0.042, 0.05), glass, 3 - clay.LOD, box=0.45, gloss=1.0)
        c.put(_beacon(0.038), (k * 0.062, 0.266, -0.165))
        c.put(_shining_ball((0.034, 0.034, 0.022), lights.GOLD, n=22), (k * 0.066, 0.115, -0.25))
        for z in (-0.15, 0.07, 0.205):
            c.put(Clay().put(_cucumber_coin(0.064, 0.045), roll=-k * 90), (k * 0.084, 0.064, z))
        c.put(Clay().put(_tomato_coin(0.056, 0.016), roll=-k * 90), (k * 0.1, 0.168, 0.015))
        c.put(_fried_sausage([(k * 0.052, 0.245, -0.01), (k * 0.052, 0.262, 0.12), (k * 0.052, 0.285, 0.33)], 0.022, 4, "#d8784c", first=0.12))
    for i in range(6):
        z = 0.02 + 0.052 * i
        c.tube([(-0.052, 0.254 + 0.02 * i / 5 + 0.008, z), (0.052, 0.254 + 0.02 * i / 5 + 0.008, z)], 0.0105, "#ecd096", 6, 0.3)
    c.put(_fried_sausage([(-0.1, 0.075, -0.235), (0, 0.062, -0.262), (0.1, 0.075, -0.235)], 0.022, 0, "#a5dd62"))
    return _fit(Clay().put(c, yaw=38))


# ==== 4 roasts from the oven
_ROAST_SKIN = _shades("#f4b152", "#de8a32", "#b3611f")  # of a chicken, from its lightest to its darkest side


# -- shapes
def _leant(c, back, at=(0, 0, 0)):
    """What was built upright, looking to the chef, leans back."""
    return Clay().put(c, at, pitch=back)


def _leant_spot(p, back, at=(0, 0, 0)):
    """Where a spot of it is then."""
    return rot(0, back) @ np.asarray(p, float) + at


def _pressed_on(flat, at, r, turn=0, up=40, spin=0):
    """What lies flat on y = 0, pressed onto an ellipsoid (at, r) and bent with it: on the side that looks `turn` degrees to the right of the chef and `up` degrees above the horizon. Its far side stays above."""
    a, b, s = (math.radians(v) for v in (turn, up, spin))
    look, right = np.array((math.sin(a) * math.cos(b), math.sin(b), -math.cos(a) * math.cos(b))), np.array((math.cos(a), 0, math.sin(a)))
    high = np.cross(right, look)
    right, high, r = right * math.cos(s) + high * math.sin(s), high * math.cos(s) - right * math.sin(s), np.broadcast_to(np.asarray(r, float), 3)
    p, n, col, g = flat.arrays()
    d = p[..., :1] * right + look / np.linalg.norm(look / r) + p[..., 2:] * high
    d = d / np.linalg.norm(d / r, axis=-1, keepdims=True)
    y = _unit(d / r ** 2)
    x = _unit(right - y * (y @ right)[..., None])
    out = Clay()
    out.p, out.n, out.c, out.g = [np.asarray(at) + d + y * p[..., 1:2]], [n[..., :1] * x + n[..., 1:2] * y + n[..., 2:] * np.cross(x, y)], [col], [g]
    return out


def _star_edge(r=0.05, slim=0.46, arms=5, n=60, soft=1.0, turn=0.0):
    """The outline of a star, one arm away from the chef."""
    a = np.arange(n) * TAU / n
    q = r * (slim + (1 - slim) * (0.5 + 0.5 * np.cos(arms * (a - math.pi / 2 - turn))) ** soft)
    return np.stack([q * np.cos(a), q * np.sin(a)], 1)


def _sickle_edge(r=0.05, bite=0.72, off=0.45, n=40):
    """The outline of a crescent, open to the upper right, and the line in its middle."""
    b = np.linspace(-2.25, 2.25, n // 2)
    out = np.stack([-r * np.cos(b), r * np.sin(b)], 1)
    c = np.linspace(2.25, -2.25, n // 2)
    hole = np.stack([-r * bite * np.cos(c) * 1.0 + r * off * 0.62, r * 0.999 * np.sin(c) * (0.62 + 0.38 * np.abs(np.sin(c)))], 1)
    return np.concatenate([out, hole[1:-1]])[::-1], np.stack([-r * 0.72 * np.cos(b * 0.72), r * 0.86 * np.sin(b * 0.78)], 1)


def _window_cut(edge, core, colours=("#ff9a1c", "#ffcf3a", "#fff6b4"), flesh="#ffd98c", high=0.004):
    """A hole cut into the skin of a fruit, light behind it: the thin pale cut edge, then three tones, the brightest in the middle."""
    n = lambda *tones: np.tile([rgb(q) for q in tones], (len(edge), 1, 1))
    c = _dough_rows(edge, core, [(-0.17, -0.003), (-0.12, high), (0.02, high * 1.2), (0.06, high * 0.3)], n(flesh, flesh, mix(flesh, "#ff8a1e", 0.6)), 0.4)
    return c.put(_dough_rows(edge, core, [(0.04, high * 0.5), (0.26, high * 0.8), (0.56, high), (1, high)], n(*colours), GLOW))


def _flat_fire(edge, core, colours=lights.FIRE, h=0.012, sizes=(1, 0.72, 0.44)):
    """Fire of any outline (x, z), anticlockwise, lying on y = 0: three tones, each brighter one smaller, a little higher and closer to its root. core: the line in its middle, from its root on."""
    c, core = Clay(), np.asarray(core, float)
    for k, (colour, s) in enumerate(zip(colours, sizes)):
        c.put(_dough_rows(core[0] + (np.asarray(edge) - core[0]) * s, core[0] + (core - core[0]) * s, [(0, h * k), (0.03, h * (k + 0.8)), (1, h * (k + 1))], colour, GLOW))
    return c


# -- food
def _carrot_candle(h=0.11, r=0.022):
    """A carrot as a candle: standing on its thin end, its upper end lit through by the flame that belongs on it."""
    n = fewer(14)
    c = Clay().lathe([(r * 0.62, 0), (r * 0.8, h * 0.28), (r * 0.76, h * 0.31), (r * 0.9, h * 0.56), (r * 0.86, h * 0.59), (r * 0.98, h * 0.8)], ["#e8690c", "#d95c08", "#f57c14", "#e0640a", "#ff8a1f"], n, gloss=0.6)
    c.lathe([(r * 0.98, h * 0.8), (r, h * 0.93), (r * 0.84, h), (r * 0.4, h * 0.99), (0, h * 0.98)], ["#ff9a26", "#ffb23c", "#ffd766", "#fff0a0"], n, gloss=GLOW)
    return c.tube([(0, h * 0.96, 0), (0, h + r * 0.55, 0)], r * 0.1, "#4a3222", 5)


# ---- the dishes
def genie_lamp_chicken():
    """The lamp stands upright and looks to the left."""
    front = (0, 0, -1)
    way = [(0.235, 0.165, 0, 0, 0, 0), (0.225, 0.165, 0, 0.05, 0.055, 0.05), (0.165, 0.16, 0, 0.1, 0.115, 0.1), (0.06, 0.156, 0, 0.126, 0.15, 0.13), (-0.05, 0.152, 0, 0.114, 0.135, 0.12), (-0.135, 0.152, 0, 0.07, 0.08, 0.075), (-0.2, 0.182, 0, 0.047, 0.049, 0.048),
           (-0.245, 0.24, 0, 0.037, 0.037, 0.036), (-0.265, 0.3, 0, 0.037, 0.037, 0.036), (-0.275, 0.33, 0, 0.051, 0.051, 0.051)]
    c = _body(way, lambda t, a: _ROAST_SKIN(0.35 + 0.6 * abs(t * 1.25 - 0.42)), fewer(34), fewer(22), 0.3, front)
    c.lathe([(0.05, -0.006), (0.06, 0.004), (0.055, 0.018), (0.032, 0.014), (0, 0.004)], ["#ffc83c", "#ffe07a", "#e08a1c", "#7a3a12"], fewer(18), (-0.276, 0.328, 0), 0.8)
    collar = Clay().lathe([(0.066, -0.016), (0.078, -0.012), (0.082, 0), (0.078, 0.012), (0.066, 0.016)], ["#e08a1c", "#ffc83c", "#ffe07a", "#ffc83c"], fewer(22), gloss=0.9)
    c.put(_turned_along(collar, (-0.86, 0.5, 0)), (-0.158, 0.158, 0))
    c.lathe([(0.146, -0.036), (0.158, -0.026), (0.156, -0.006), (0.12, 0.022), (0.084, 0.042), (0.076, 0.075)], ["#c8231c", "#ffe9ae", "#d62a1e", "#c8231c", "#a81a18"], fewer(28), (0.045, 0, 0), 0.8)
    lid = Clay().lathe([(0.098, -0.008), (0.112, 0.004), (0.098, 0.018)], ["#e08a1c", "#ffd24a"], fewer(26), gloss=0.9)
    lid.lathe([(0.09, 0.012), (0.106, 0.034), (0.109, 0.062), (0.096, 0.09), (0.066, 0.107), (0.036, 0.104), (0.014, 0.09), (0, 0.084)], ["#a81a18", "#c8231c", "#d62a1e", "#e23a28", "#e8583a", "#c8231c", "#7a3a1c"], fewer(26), gloss=1.0)
    lid.tube([(0, 0.084, 0), (0.004, 0.124, 0), (0.022, 0.155, 0)], [0.011, 0.01, 0.014], "#6b4423", 6).leaf((0.008, 0.118, 0), 0.11, 0.062, "#5cb03c", yaw=78, pitch=-14, curl=0.22)
    c.put(lid, (0.045, 0.262, -0.01))
    c.put(_drumstick(0.29, 0.074, "#c9702a"), (0.135, 0.058, -0.15), roll=14, yaw=-6)
    c.put(_wing((-0.05, 0.18, -0.115, 0.02), (-0.075, 0.155, -0.135, 0.036), (-0.04, 0.125, -0.155, 0.038), (0.005, 0.14, -0.16, 0.028), (0.01, 0.165, -0.15, 0.014)))
    c.put(_cut_onion_ring(0.0815, 0.0215), (0.282, 0.24, 0), pitch=-90)
    tip = np.array((-0.276, 0.338, 0))
    c = lights.lit(c, tip + (0.03, 0.09, -0.03), 0.3, share=0.6).put(lights.flame(0.22, 0.066, 3, back=0), tip)
    return _fit(_seen_lower(c, 20, 0.55), high=TALL)


def _cut_onion_ring(r=0.12, thick=0.012):
    """A thin ring of a red onion."""
    return Clay().lathe([(r - thick, 0.0), (r - thick * 0.6, -thick * 0.9), (r + thick * 0.6, -thick * 0.9), (r + thick, 0.0), (r + thick * 0.6, thick * 0.9), (r - thick * 0.6, thick * 0.9), (r - thick, 0.0)], ["#e9c9f0", "#b678c4", "#a85ab8", "#a85ab8", "#fdf0ff", "#fdf0ff"], fewer(40), gloss=0.7)


def _crown_rib(h=0.13):
    """A rib that stands up out of the roast: meat round its foot, then the bare bone with its knob."""
    c = Clay().lathe([(0.042, 0), (0.034, h * 0.24), (0.017, h * 0.46)], ["#a4502c", "#8a3c20"], fewer(12), gloss=0.6)
    return c.lathe([(0.016, h * 0.4), (0.015, h * 0.88)], "#ffeecb", fewer(10), gloss=0.4).ball((0, h, 0), (0.036, 0.032, 0.036), "#fff6e0", 2, gloss=0.5)


def _browned_fin(r=0.07, h=0.022, span=180):
    """A piece of tomato as a fin, its round edge browned in the oven."""
    a = math.pi / 2 + np.radians(np.linspace(-span / 2, span / 2, fewer(span // 9)))
    rim = [(r * 1.01 * math.cos(b), r * 1.01 * math.sin(b), -h * 0.12) for b in a]
    return _tomato_piece(r, h, span).tube(rim, h * 0.36, "#d98a34", fewer(8), 0.6)


def _cored_carrot_slice(r=0.06, h=0.03):
    """A thick slice of carrot lying flat: its darker skin, in its middle the pale core with short rays."""
    c = Clay().lathe([(r * 0.95, 0), (r, h * 0.35), (r, h * 0.75), (r * 0.9, h), (r * 0.5, h * 1.03), (r * 0.44, h * 1.06), (0, h * 1.08)], ["#b8480a", "#c9500a", "#e0620c", "#ff8a1f", "#ee7413", "#ffbe58"], fewer(24), gloss=0.5)
    for i in range(8):
        b = TAU * (i + 0.5) / 8
        c.ball((r * 0.68 * math.cos(b), h * 1.02, r * 0.68 * math.sin(b)), (r * 0.12, h * 0.05, r * 0.03), "#ffbe58", 1, yaw=-math.degrees(b), gloss=0.4)
    return c


def _glowing_potato_slice(r=0.06):
    """A round slice of potato lying on y = 0, its rim brown from the oven, the fire inside shines through it."""
    return Clay().lathe([(r * 0.95, 0), (r, 0.008), (r * 0.86, 0.017)], ["#a8561c", "#c9782c"], fewer(20), gloss=0.5).lathe([(r * 0.86, 0.017), (r * 0.52, 0.0185), (0, 0.0185)], ["#f7ab36", "#ffd368"], fewer(20), gloss=GLOW)


def _onion_porthole(r=0.06):
    """A round window lying on y = 0, light behind its glass; its frame is a ring of red onion."""
    a = np.linspace(0, TAU, fewer(28), endpoint=False)
    c = _dough_rows(np.stack([r * 0.78 * np.cos(a), r * 0.78 * np.sin(a)], 1), (r * 0.2, -r * 0.2), [(0, r * 0.22), (0.3, r * 0.3), (0.66, r * 0.36), (1, r * 0.38)], list(lights.SEA), GLOW)
    return c.lathe([(r * 1.0, -r * 0.45), (r * 1.08, r * 0.1), (r * 1.05, r * 0.36), (r * 0.95, r * 0.46), (r * 0.78, r * 0.46), (r * 0.72, r * 0.36), (r * 0.72, r * 0.2)], ["#9a4aac", "#a85ab8", "#b469c6", "#fdf3ff", "#fdf3ff", "#b678c4"], fewer(28), gloss=0.7)


def _crisp_chicken():
    """A plump roast chicken on its back, its neck away from the chef: a breast of two round halves, a drumstick on either side."""
    skin = _shades("#bd661f", "#96481a", "#6b2f10", steps=20)
    t, a = np.linspace(0, 1, fewer(26) + 1), -np.arange(fewer(36)) * TAU / fewer(36)
    wide, high = (np.interp(t, (0, 0.03, 0.1, 0.25, 0.45, 0.65, 0.82, 0.93, 0.98, 1), q) for q in ((0, 0.38, 0.58, 0.8, 0.96, 1.04, 0.92, 0.62, 0.36, 0), (0, 0.4, 0.6, 0.78, 0.94, 1, 0.86, 0.6, 0.36, 0)))
    up = np.sin(a)[:, None]
    cleft = 1 - 0.13 * np.exp(-(np.cos(a)[:, None] / 0.2) ** 2) * np.sin(math.pi * np.clip(t * 1.4 - 0.3, 0, 1)) * (up > 0)
    pts = np.stack([0.128 * wide * np.cos(a)[:, None], 0.07 + np.where(up > 0, 0.105, 0.065) * high * up * cleft, np.broadcast_to(-0.155 + 0.32 * t, (len(a), len(t)))], 2)
    c = Clay().grid(pts, [[skin(0.62 - 0.55 * math.sin(b - math.pi / len(a))) for _ in t[1:]] for b in a], 0.95, wrap_u=True)
    for s in (-1, 1):
        c.put(_drumstick(0.22, 0.064, "#94481a"), (s * 0.08, 0.052, -0.1), yaw=90 + s * 30, roll=-4)
    return c


def crown_of_candles():
    """The crown is built standing, then it leans back: its front is seen like that of a crown on a cushion."""
    c, n, k, back = Clay(), 5, 60 if clay.LOD else 100, 22
    a = np.linspace(0, TAU, k, endpoint=False)
    peak = (0.5 + 0.5 * np.cos(2 * n * (a + math.pi / 2))) ** 1.5                # 1 where a candle or a rib stands
    rows = [(0.19, 0.0, 0), (0.198, -0.025, 0), (0.236, -0.03, 0), (0.246, -0.018, 0), (0.252, 0.03, 0.1), (0.258, 0.07, 0.62), (0.256, 0.088, 0.9), (0.24, 0.1, 1), (0.218, 0.086, 0.9), (0.203, 0.04, 0)]
    pts = np.array([[(r * math.cos(b), y + 0.075 * q * up, r * math.sin(b)) for r, y, up in rows] for b, q in zip(a, peak)])
    c.grid(pts, [rgb(q) for _ in a for q in ("#6e2c15", "#6e2c15", "#8a3c20", "#a4502c", "#ad5830", "#b86238", "#cc7a4a", "#a4502c", "#6e2c15")], 0.75, wrap_u=True)
    c.lathe([(0.21, 0.035), (0, 0.04)], "#6e2c15", fewer(24))
    for q0, y, r, m in ((0, -0.006, 0.249, fewer(50)), (0.07, 0.086, 0.262, k)):  # gold wire, along its lower edge and up and down over its points
        b = np.linspace(0, TAU, m + 1)
        c.tube(np.stack([r * np.cos(b), y + q0 * np.interp(b, np.append(a, TAU), np.append(peak, peak[0])), r * np.sin(b)], 1), 0.0085, "#ffc83c", fewer(7), 0.9, cap=False)
    lamps = []
    for i in range(2 * n):
        b = math.radians(-90 + 180 / n * i)
        out = np.array((math.cos(b), 0, math.sin(b)))
        at, lean = out * 0.24 + (0, 0.165, 0), dict(roll=-10 * math.cos(b), pitch=10 * math.sin(b))
        if i % 2 == 0:
            c.put(_carrot_candle(0.1, 0.034), at, **lean)
            lamps.append(at + rot(0, lean["pitch"], lean["roll"]) @ (0, 0.103, 0))
        elif i not in (3, 7):                                                    # there only slivers of a rib would look out behind the outer flames
            c.put(_crown_rib(0.115), at - (0, 0.012, 0), **lean)
        if math.sin(b) < 0.35:
            c.put(_carrot_coin(0.036, 0.014, fewer(14)), (0.25 * math.cos(b), 0.052, 0.25 * math.sin(b)), yaw=-90 - math.degrees(b), pitch=-86)
    for i, (x, z, y) in enumerate(((0.125, 0.0, 0.06), (-0.125, 0.0, 0.06), (0.075, 0.125, 0.07), (-0.075, 0.125, 0.07))):
        c.put(_roast_potato(0.084, i, 1.0), (x, y, z), yaw=50 * i)
    for at in lamps:
        c = lights.lit(c, at + (0, 0.05, 0), 0.19, share=0.7, steps=3)
    c = _leant(c, back, (0, 0.06, 0))
    for i, at in enumerate(lamps):
        c.put(lights.flame(0.135, 0.039, i + 2, back=22), _leant_spot(at, back, (0, 0.06, 0)))
    return _fit(c, high=TALL)


def _mince_crumbs(shape, n=60, size=(0.018, 0.013, 0.006), seed=0, colours=("#7d3a1f", "#b8653a", "#8a4324", "#c97f50"), seen=0.0):
    """Coarse bits all over a piece of minced meat, where the chef sees it."""
    p, nor = shape.arrays()[:2]
    p, nor, rnd = p.mean(1), nor.mean(1), random.Random(seed)
    face = [i for i in range(len(p)) if nor[i] @ (0, 0.74, -0.67) > seen]
    return _crumbs([(p[i], nor[i]) for i in rnd.sample(face, min(n, len(face)))], size, colours, seed)


def fireplace_loaf():
    """Upright, looking to the chef, its hearth at y = 0; then it leans back."""
    back, meat = 42, "#a4502c"
    c = Clay().ball((0, 0.14, 0.05), (0.235, 0.15, 0.06), meat, 3, box=0.3, gloss=0.5)
    c.ball((0, 0.012, 0.0), (0.275, 0.024, 0.11), "#8a3c20", 3, box=0.35, gloss=0.5)
    c.ball((0, 0.288, 0.03), (0.3, 0.032, 0.1), "#8a3c20", 3, box=0.35, gloss=0.6)
    c.put(_mince_crumbs(c, 60, (0.02, 0.013, 0.005), 3, ("#7d3a1f", "#b8653a"), 0.6))
    c.ball((0, 0.313, 0.03), (0.272, 0.016, 0.088), "#dc2f1c", 3, box=0.4, gloss=1.0)  # tomato glaze runs down the front of the mantelpiece
    for x, ln in ((-0.225, 0.075), (-0.155, 0.035), (-0.06, 0.055), (0.03, 0.028), (0.12, 0.062), (0.195, 0.034), (0.245, 0.08)):
        c.tube([(x, 0.318, -0.045), (x, 0.31, -0.068), (x, 0.29, -0.078), (x, 0.29 - ln * 0.7, -0.078), (x, 0.285 - ln, -0.074)], [0.018, 0.02, 0.018, 0.0145, 0.018], "#dc2f1c", 8, 1.0)
    arch = [(-0.108, 0.0), *[(-0.108 * math.cos(b), 0.07 + 0.108 * math.sin(b)) for b in np.linspace(0, math.pi, 13)], (0.108, 0.0)]
    c.put(_dough_rows(arch[::-1], (0, 0.08), [(0, 0), (0.03, 0.012), (0.5, 0.012), (1, 0.012)], ["#3a130a", "#4a180c", "#6e2410"], 0.1), (0, 0.02, -0.004), pitch=-90)
    for i, b in enumerate(np.linspace(-0.1, math.pi + 0.1, 5)):                   # the stones round it: slices of mushroom, their caps outside
        m = Clay().put(_mushroom_cut(0.066, "#c07a48", h=0.36), yaw=-math.degrees(b) + 90)
        c.put(m, (0.158 * math.cos(b), 0.078 + 0.142 * math.sin(b), -0.01), pitch=-90)
    for x, y, r in ((-0.06, 0.034, 0.036), (0.06, 0.034, 0.036), (0.0, 0.034, 0.04)):
        c.put(_whole_tomato(r, 0.2 + x), (x, y, -0.05 - 0.03 * (x == 0)))
    for s in (-1, 1):
        c.put(_toadstool_of_roast(0.06, 0.05), (s * 0.19, 0.325, 0.03))
    c.put(Clay().put(tomato(0.056, 0.018), yaw=18), (0, 0.38, 0.05), pitch=-90)
    c = lights.lit(c, (0, 0.09, -0.1), 0.2, "#ff9a2e")
    c = _leant(c, back)
    for x, y, h, r, k in ((-0.055, 0.05, 0.1, 0.036, 1), (0.055, 0.05, 0.11, 0.036, 2), (0.0, 0.05, 0.16, 0.05, 3)):
        c.put(lights.flame(h, r, k, ("#e8371c", "#ff9a22", "#fff08a"), back=back - 4), _leant_spot((x, y, -0.05 - 0.016 * (x == 0)), back))
    return _fit(c)


def _toadstool_of_roast(r, h, skin="#a5633a", stem="#fbe3bb"):
    """A whole roast mushroom, standing: r its cap, h where that begins."""
    c = Clay().lathe([(r * 0.42, 0), (r * 0.46, h * 0.15), (r * 0.36, h * 0.6), (r * 0.4, h * 1.1)], stem, fewer(14), gloss=0.3)
    return c.lathe([(r * 0.36, h * 1.02), (r * 0.9, h - r * 0.04), (r, h + r * 0.12), (r * 0.94, h + r * 0.42), (r * 0.74, h + r * 0.7), (r * 0.4, h + r * 0.88), (0, h + r * 0.94)], ["#d8b27c", skin, skin, skin, mix(skin, "#ffd9a8", 0.14), mix(skin, "#ffd9a8", 0.14)], fewer(22), gloss=0.7)


def chandelier_roast():
    """Upright, looking to the chef, its middle at 0; then it leans back so far that it is seen from the front."""
    back, gold = 50, "#c98618"
    c = Clay()
    c.tube([(0, 0.275, 0.0), (0, -0.09, 0.0)], 0.014, gold, fewer(8), 0.9)
    c.tube([(0.032 * math.cos(b), 0.3 + 0.032 * math.sin(b), 0) for b in np.linspace(0, TAU, fewer(15))], 0.01, gold, 6, 0.9, cap=False)
    c.put(Clay().put(_roast_potato(0.072, 3, 1.0), (0, -0.062, 0)), (0, 0.115, 0), scale=(1.0, 1.3, 1.0))
    c.lathe([(0.02, 0.19), (0.042, 0.196), (0.042, 0.21), (0.02, 0.218)], ["#ffc83c", "#ffe07a", "#ffc83c"], fewer(18), gloss=0.9)
    lamps = []
    for x, y, z in ((-0.265, 0.03, 0.0), (0.265, 0.03, 0.0), (-0.14, -0.03, -0.06), (0.14, -0.03, -0.06), (0.0, -0.075, -0.1)):
        if x:
            c.tube(curve([(0, -0.045, 0), (x * 0.45, y - 0.1, z * 0.6), (x * 0.86, y - 0.085, z), (x, y - 0.04, z)], fewer(14)), 0.0125, gold, 7, 0.9)
        c.put(Clay().put(_roast_potato(0.054, int(x * 100) + 2), (0, -0.046, 0)), (x, y, z))
        c.put(_carrot_candle(0.09, 0.0225), (x, y + 0.034, z))
        lamps.append((x, y + 0.125, z))
    for p in lamps:
        c = lights.lit(c, np.array(p) + (0, 0.03, -0.03), 0.14, share=0.6, steps=3)
    for x, y, z, r in ((-0.265, -0.026, 0, 0.026), (0.265, -0.026, 0, 0.026), (-0.14, -0.088, -0.06, 0.028), (0.14, -0.088, -0.06, 0.028), (0.0, -0.133, -0.1, 0.036)):
        c.put(_tomato_drop(r), (x, y, z))
    c = _leant(c, back)
    for i, p in enumerate(lamps):
        c.put(lights.flame(0.105, 0.03, i, back=back - 6), _leant_spot(p, back))
    return _fit(c)


def _tomato_drop(r=0.03):
    """A small tomato that hangs down like a drop of glass, light in its middle. Its thin end is at y = 0."""
    side = [(0, 0), (0.16, -0.12), (0.4, -0.62), (0.8, -1.25), (1.0, -1.85), (0.82, -2.45), (0.42, -2.82), (0, -2.92)]
    c = Clay().lathe([(r * q, r * y) for q, y in side[::-1]], ["#b51a12", "#d8281c", "#e8351f", "#e8351f", "#e8351f", "#d8281c", "#c8231c"], fewer(16), gloss=1.0)
    c.ball((0, -r * 1.85, -r * 0.5), (r * 0.62, r * 0.72, r * 0.62), "#ff6a2e", 2, gloss=GLOW).ball((0, -r * 1.8, -r * 0.86), (r * 0.34, r * 0.44, r * 0.34), "#ffd08a", 2, gloss=GLOW)
    return c.lathe([(r * 0.34, -r * 0.5), (r * 0.4, -r * 0.34), (r * 0.18, r * 0.08), (0, r * 0.12)], "#5cb846", fewer(10), gloss=0.5)


def _roast_potato(size=0.05, seed=0, long=1.15):
    """A small potato standing on y = 0, golden above, brown where it lay in the tray."""
    m, tone = 6 if clay.LOD else 8, _shades("#a04c18", "#cc7024", "#ee9636", "#ffae44", "#ffb854")
    c = Clay().lathe([(math.sin(b), -math.cos(b)) for b in np.linspace(0, math.pi, m + 1)], [tone((i + 0.5) / m) for i in range(m)], fewer(18), gloss=0.55)
    c, at, half = Clay().put(c, (0, size * 0.86, 0), scale=(size * long, size * 0.88, size)), (0, size * 0.86, 0), (size * long, size * 0.88, size)
    for turn, up in ((-52, 38), (30, 62), (64, 24)):
        c.put(_pressed_on(Clay().ball((0, 0, 0), (size * 0.13, size * 0.045, size * 0.085), "#a8601f", 1), at, half, turn + 31 * seed % 50 - 25, up))
    return c


def lanternfish_roast():
    """Upright, looking to the left; then it leans back."""
    back, dark, side = 38, "#255f94", "#3f8cc2"
    skin = lambda t, a: "#d98a32" if 225 < a < 300 else "#efb04c" if 212 < a < 316 else "#fbd992" if a > 316 and a < 329 else dark if 42 < a < 138 else side
    way = [(-0.205, 0.19, 0, 0, 0, 0), (-0.198, 0.19, 0, 0.05, 0.075, 0.07), (-0.15, 0.192, 0, 0.1, 0.145, 0.13), (-0.055, 0.195, 0, 0.13, 0.18, 0.165), (0.045, 0.195, 0, 0.115, 0.155, 0.145), (0.13, 0.195, 0, 0.075, 0.095, 0.09), (0.185, 0.198, 0, 0.038, 0.05, 0.048), (0.215, 0.2, 0, 0.026, 0.04, 0.038)]
    c = Clay()
    for k in (-1, 1):                                                            # its tail and its fins: pieces of tomato
        c.put(_browned_fin(0.135, 0.034, 90), (0.185, 0.2, 0), roll=-90 + 52 * k)
    for x, y, roll in ((-0.005, 0.345, 6), (0.075, 0.312, -24)):
        c.put(_browned_fin(0.075, 0.03), (x, y - 0.012, 0.004 * roll / 6), roll=roll)
    c.put(_body(way, skin, fewer(30), fewer(28), 0.95))
    c.put(lights.lamps([_on(way, t, 13 - 26 * (t - 0.62) ** 2 / 0.05, 0.002) for t in (0.47, 0.57, 0.67, 0.765, 0.85)], 0.019, lights.SEA))
    c.put(Clay().tube([_on(way, t, a, 0.001) for t, a in ((0.085, 8), (0.12, -8), (0.18, -20), (0.25, -27), (0.33, -27), (0.4, -20))], [0.004, 0.0075, 0.008, 0.008, 0.0075, 0.004], "#173f66", 7, 0.6))
    lamp = np.array((-0.295, 0.175, -0.05))
    c.tube(curve([(-0.075, 0.355, 0), (-0.1, 0.42, -0.005), (-0.185, 0.45, -0.02), (-0.27, 0.395, -0.04), tuple(lamp + (0, 0.105, 0))], fewer(18)), np.linspace(0.0145, 0.009, fewer(18)), dark, 8, 0.7)
    c = lights.lit(c, lamp + (0, -0.02, -0.04), 0.22, "#e2b4ff", 0.8, 8)
    c.put(_eye(0.07), _on(way, 0.265, 22, -0.022) - (0, 0.03, 0), pitch=-46).put(_onion_lamp(0.068), lamp)
    c = _leant(c, back, (0, 0.02, 0.05))
    for i, x in enumerate((-0.216, -0.108, 0.0, 0.108, 0.216)):                  # its bed, every other slice on top
        c.put(Clay().put(tomato(0.076, 0.022), yaw=40 * i), (x, 0.022 * (i % 2 == 0), 0.9 * x * x), pitch=-10)
    return _fit(c)


def _onion_lamp(r=0.05):
    """A red onion that shines from inside, hanging from its shoot; its middle at 0."""
    prof = [(0, -1.14), (0.12, -1.08), (0.5, -0.9), (0.88, -0.5), (1.0, -0.02), (0.86, 0.46), (0.48, 0.82), (0.22, 1.1), (0.13, 1.5)]
    c, ribs = Clay(), 7
    n = ribs * 4
    pts = np.array([[(r * q * (1 + 0.05 * (j % 4 == 2)) * math.cos(b), r * y, r * q * (1 + 0.05 * (j % 4 == 2)) * math.sin(b)) for q, y in prof] for j, b in enumerate(np.linspace(0, TAU, n, endpoint=False) - math.pi / 2 - TAU / n * 2)])
    tone = lambda j, i: "#a83fcf" if j % 4 == 3 or i in (0, 7) else "#e19bf5" if j % 4 in (0, 2) and i in (1, 2, 5, 6) else "#f3ccff" if j % 4 in (0, 2) or i in (1, 6) else "#fff4ff"
    c.grid(pts, [rgb(tone(j, i)) for j in range(n) for i in range(len(prof) - 1)], GLOW, wrap_u=True)
    return c.lathe([(r * 0.24, r * 1.0), (r * 0.18, r * 1.62), (0, r * 1.64)], "#6cc24a", 8, gloss=0.4)


def _projector_reel(r):
    """A reel of film that looks to -z: the cap of a roast mushroom, its pale spots in a ring."""
    side = [(0.84, -0.24), (0.97, -0.16), (1.0, -0.02), (0.98, 0.08), (0.9, 0.11), (0.82, 0.08), (0.7, 0.2), (0.4, 0.34), (0, 0.4)]
    c = Clay().lathe([(r * q, r * y) for q, y in side], ["#56301a", "#683a20", "#84502c", "#e6b67a", "#cf9558", "#6b3c1f", "#7c4826", "#8d542e"], fewer(40), gloss=0.45)
    for b in np.arange(5) * TAU / 5 + math.pi / 2:
        c.ball((r * 0.5 * math.cos(b), r * 0.29, r * 0.5 * math.sin(b)), (r * 0.19, r * 0.07, r * 0.19), "#ffeecb", 2, gloss=0.4)
    return Clay().put(c.ball((0, r * 0.39, 0), (r * 0.13, r * 0.06, r * 0.13), "#ffeecb", 2, gloss=0.4), pitch=-90)


def _projector_leg(top, foot, r=0.048):
    """A carrot that stands on its point."""
    t, q = np.array(((0, 0.5), (0.04, 0.85), (0.12, 1.0), (0.3, 0.96), (0.33, 0.9), (0.55, 0.8), (0.58, 0.73), (0.8, 0.55), (0.94, 0.36), (1, 0.12))).T
    return Clay().tube(np.add(top, np.subtract(foot, top) * t[:, None]), r * q, ["#f07a18", "#ff9430", "#ff8a24", "#e0640a", "#ff8a24", "#e0640a", "#ff8a24", "#f5821f", "#e56c10", "#e56c10"], fewer(14), 0.6)


def _projector_body(size):
    """Roast chicken in the shape of a box round the origin, darker below."""
    c, tone = Clay().ball((0, 0, 0), size, "#e08f34", 3, 0.03, 2, 0.4, gloss=0.6), _shades("#9c4e18", "#c8722a", "#e8943a", "#f6ae48", "#ffc05c")
    c.c = [np.array([tone(0.5 + 0.5 * y / size[1]) for y in c.p[0][..., 1].mean(1)])]
    return c


def film_projector():
    """A film projector on three legs that shines to the left. Upright, then it leans back."""
    c, mid, cold = Clay(), np.array((0.08, 0.4, 0)), ("#4fc3f0", "#b4ecff", "#ffffff")
    for x, z in ((-0.21, 0.03), (0.21, 0.03), (0, -0.07)):
        c.put(_projector_leg(mid + (x * 0.3, -0.1, z * 0.4 - 0.01), (mid[0] + x, 0, z)))
    for k in (-2, 2, -1, 1, 0):
        c.leaf(mid + (0.026 * k, -0.115, 0.006 * abs(k) - 0.05), 0.1, 0.05, ("#5cb03c", "#77c24a")[k % 2], yaw=180 - 9 * k, pitch=58, curl=0.2, n=4)
    c.put(_projector_body((0.19, 0.122, 0.095)), mid).put(_mushroom_cut(0.096, flesh="#fbdcae"), mid + (-0.066, -0.006, -0.088), pitch=-90)
    lens = Clay().lathe([(0.058, 0), (0.066, 0.0), (0.07, 0.05), (0.073, 0.055), (0.086, 0.11), (0.07, 0.112), (0.06, 0.1)], ["#e8690c", "#ff8a1f", "#c9500a", "#ff9430", "#ffb04a", "#c9500a"], fewer(26), gloss=0.6)
    c = lights.lit(c.put(lens, mid - (0.165, 0, 0), roll=90), mid + (-0.325, 0.02, -0.1), 0.22, cold[1], 0.7)
    c.put(_projector_reel(0.155), mid + (-0.135, 0.25, 0.02)).put(_projector_reel(0.128), mid + (0.15, 0.225, 0.02))
    c.put(_drumstick(0.32, 0.08, "#b8641f"), mid + (0.215, -0.015, -0.075), roll=16)
    glass = mid - (0.275, 0, 0)
    for i, (colour, k, far) in enumerate(zip(cold, (1, 0.68, 0.36), (0.24, 0.233, 0.22))):
        beam = _flat_light([(0, -0.064 * k), (-far, -0.24 * k), (-far - 0.022, -0.12 * k), (-far - 0.03, 0), (-far - 0.022, 0.12 * k), (-far, 0.24 * k), (0, 0.064 * k)], colour)
        c.put(beam, glass - (0, 0, 0.004 * i)).put(beam, glass + (0, 0, 0.004 * i))
    return _seen_leaning(c.ball(glass, (0.022, 0.058, 0.058), cold[2], 2, gloss=GLOW), 58)


def _turned_along(c, up, right=None):
    """The model turned so that what was up looks along `up`, and what was right as near to `right` as that allows."""
    y = _unit(np.asarray(up, float))
    x = _unit(np.cross((0, 0, 1.0), y) if right is None else right - y * (y @ np.asarray(right, float)))
    m, (p, n, col, g), out = np.stack([x, y, np.cross(x, y)]), c.arrays(), Clay()
    out.p, out.n, out.c, out.g = [p @ m], [n @ m], [col], [g]
    return out


def _eye_looking(size, look, at):
    """An eye with its middle at `at`, its pupil towards `look`."""
    return Clay().put(_turned_along(Clay().put(Clay().put(_eye(size), (0, -size, 0)), pitch=57), look), at)


def _carved_apple(r=0.11, face="star"):
    """A red baked apple as a lantern: a picture cut into its front, light in it, its lid lifted a little, a handle of carrot."""
    c, at, half, cut = Clay(), np.array((0, r * 0.92, 0)), np.array((r, r * 0.92, r)), math.radians(56)
    side = [(0.0, 0.03), (0.3, -0.02)] + [(math.cos(b), 0.92 + 0.92 * math.sin(b)) for b in np.linspace(-1.12, cut, 9)]
    c.lathe([(r * q, r * y) for q, y in side], ["#7a1512", "#96181a", "#b01c1a", "#c4211b", "#d3281d", "#dc2d1f", "#e03222", "#e03222", "#e23826", "#e4422c"], fewer(28), gloss=1.0)
    q, y = side[-1]
    c.lathe([(r * q, r * y), (r * q * 0.98, r * (y + 0.05)), (r * q * 0.84, r * (y + 0.02))], ["#ffe3a0", "#ffd27a"], fewer(26), gloss=0.3)
    c.lathe([(r * q * 0.88, r * (y + 0.02)), (r * q * 0.66, r * (y + 0.12)), (0, r * (y + 0.18))], ["#ffb92e", "#fff08a"], fewer(20), gloss=GLOW)
    lid = Clay().lathe([(0, 0.0), (r * q * 0.94, 0.0), (r * q * 1.05, r * 0.07), (r * 0.46, r * 0.22), (r * 0.25, r * 0.27), (r * 0.1, r * 0.19), (0, r * 0.15)], ["#ffd27a", "#ffe3a0", "#dc2d1f", "#e23826", "#c4211b", "#7a3a1c"], fewer(24), gloss=1.0)
    lid.tube([(0, r * 0.14, 0), (r * 0.05, r * 0.44, 0), (r * 0.2, r * 0.62, 0)], [r * 0.06, r * 0.055, r * 0.08], "#6b4423", 6)
    lid.leaf((r * 0.08, r * 0.4, 0), r * 0.66, r * 0.38, "#5cb03c", yaw=80, pitch=-18, curl=0.25)
    c.put(lid, (0, r * (y + 0.27), r * 0.1), pitch=12)
    on = lambda m, turn, up, spin=0: c.put(_pressed_on(m, at, half, turn, up, spin))
    if face == "star":
        on(_window_cut(_star_edge(r * 0.66, 0.4, n=50, soft=1.35), (0, 0)), 0, 15)
    elif face == "moon":
        on(_window_cut(*_sickle_edge(r * 0.62, 0.66, 0.6)), 0, 14, -24)
    else:
        a, b = np.arange(16) * TAU / 16, np.linspace(-1, 1, 13)
        for k in (-1, 1):
            on(_window_cut(np.stack([r * 0.16 * np.cos(a), r * 0.24 * np.sin(a)], 1), (0, 0)), k * 24, 33)
        low, up = np.stack([r * 0.66 * b, r * (0.12 * b * b - 0.42 * (1 - b * b))], 1), np.stack([r * 0.66 * b, r * (0.12 * b * b - 0.1 * (1 - b * b) + 0.05 * (1 - abs(b)))], 1)[::-1]
        on(_window_cut(np.concatenate([low, up[1:-1]]), np.stack([r * 0.5 * b, r * (0.1 * b * b - 0.24 * (1 - b * b))], 1)), 0, 6)
    hoop = [(r * 1.0 * math.cos(b), r * 1.25 + r * 1.32 * math.sin(b), 0) for b in np.linspace(0.0, math.pi, fewer(17))]
    return c.tube(hoop, r * 0.06, "#ff8a24", 7, 0.6)


def baked_apple_lamps():
    """Three in a row, the largest in the middle; the outer ones don't rise above it like two round ears."""
    c = Clay()
    for s in (-1, 1):                                                            # their bed: two carrots, point to point
        c.put(_baby_carrot(0.25, 0.056), (s * 0.13, 0.0, -0.105), yaw=90 - s * 90 + s * 12 + 180)
    c = lights.lit(c, (0, 0.12, -0.08), 0.34, "#ffb92e", 0.7, 3)
    for x, z, r, face, yaw in ((-0.205, 0.01, 0.112, "star", 8), (0.205, 0.01, 0.112, "moon", -8), (0.0, -0.03, 0.15, "face", 0)):
        c.put(_carved_apple(r, face), (x, 0.055, z), yaw=yaw, pitch=18)
    return _fit(c)


def miners_helmet():
    """A roast potato is the miner. Upright, looking to the chef; then all of it leans back."""
    n, back, half, at, head = fewer(40), 50, np.array((0.192, 0.178, 0.12)), np.array((0, 0.14, 0)), np.array((0.236, 0.152, 0.122))
    front = lambda x, y: -head[2] * math.sqrt(max(0, 1 - (x / head[0]) ** 2 - ((y - at[1]) / head[1]) ** 2))
    tone = _shades("#cf7a28", "#f0a03c", "#ffb84c", "#ffc05a")
    c = Clay().put(Clay().lathe([(math.sin(b), -math.cos(b)) for b in np.linspace(0, math.pi, 13)], [tone(i / 11 * 1.3) for i in range(12)], fewer(36), gloss=0.6), at, scale=head)
    for turn, up, s in ((-62, -14, 0.016), (58, -24, 0.014), (30, -46, 0.013), (-34, -44, 0.015)):  # its spots
        c.put(_pressed_on(Clay().ball((0, 0, 0), (s, s * 0.35, s * 0.7), "#b8661f", 1), at, head, turn, up))
    c.put(eyes(0.048, 0.136), (0, 0.09, front(0.068, 0.135) + 0.022), pitch=-28)
    c.tube([(0.074 * k, 0.05 + 0.032 * k * k, front(0.074 * k, 0.05 + 0.032 * k * k) - 0.002) for k in np.linspace(-1, 1, 11)], [0.004] + [0.01] * 9 + [0.004], "#7a3514", 7, 0.5)
    hat = Clay().put(Clay().lathe([(math.cos(b), math.sin(b)) for b in np.linspace(0, math.pi / 2, 10)], ["#8f4022", "#9c4a28", "#a4502c", "#a4502c", "#ae5830", "#b86238", "#c26c3e", "#c97746", "#cd7e4c"], n, gloss=0.95), scale=half)
    peak = lambda a, q, y: (q * (1 + 0.16 * max(0, -math.sin(a)) ** 2 * (q > 0.18)), y + 0.012 * max(0, -math.sin(a)) ** 2 * (q > 0.18))
    hat.lathe([(0.17, -0.014), (0.214, -0.022), (0.228, -0.01), (0.216, 0.007), (0.18, 0.016)], ["#6e2c15", "#8a3c20", "#c26c3e", "#a4502c"], n, gloss=0.8, wobble=peak, squash=0.68)
    band = []
    for y, off in ((0.014, -0.002), (0.018, 0.011), (0.052, 0.011), (0.057, -0.002)):  # a strip of tomato
        q = math.sqrt(1 - (y / half[1]) ** 2)
        band.append([((half[0] * q + off) * math.cos(b), y, (half[2] * q + off) * math.sin(b)) for b in np.linspace(0, TAU, n, endpoint=False)])
    hat.grid(np.array(band).transpose(1, 0, 2), [rgb(q) for _ in range(n) for q in ("#a81e15", "#e2331f", "#f0563c")], 1.0, wrap_u=True)
    for g, r in ((-48, 0.013), (0, 0.018), (48, 0.013)):                          # its ridges run from the front to the back
        b, g = np.linspace(-1.1, 1.1, 15), math.radians(g)
        hat.tube([(half[0] * math.sin(g) * math.cos(q), half[1] * math.cos(g) * math.cos(q) + 0.003, half[2] * math.sin(q)) for q in b], [0.004] + [r] * 13 + [0.004], "#8a3c20", 8, 0.9)
    c.put(hat, (0, 0.212, 0.008), pitch=8)
    c = _leant(c, back)
    spot, look = _leant_spot((0, 0.312, -0.124), back), _unit(np.array((0, 0.78, -0.62)))
    c = lights.lit(c, spot + look * 0.1, 0.24, "#ffd84f", 0.9)
    c.put(_turned_along(_potato_lamp(0.058), look), spot)
    c.put(_turned_along(_ray_fan(0.07, 0.155, range(6, 175, 42), ("#ffb01f", "#ffe04f"), wide=17), look, (1, 0, 0)), spot + look * 0.02)
    return _fit(c, high=TALL)


def _dragon_wing(size=0.2, colour="#a04c1c", skin="#c46a2a"):
    """A crisp wing standing in the x-y plane, its root at 0, spread to the upper right: three fingers with skin between them."""
    tips = [(0.12, 1.0), (0.72, 0.86), (1.05, 0.38), (0.72, -0.08)]
    rim = []
    for (x0, y0), (x1, y1) in zip(tips, tips[1:]):
        for t in np.linspace(0, 1, 6, endpoint=False):
            m = 1 - 0.26 * math.sin(math.pi * t)
            rim.append(((x0 + (x1 - x0) * t) * m, (y0 + (y1 - y0) * t) * m))
    rim.append(tips[-1])
    c = Clay()
    for s in (-1, 1):
        pts = [[(size * x * k, size * y * k, s * 0.004 - size * 0.12 * math.sin(math.pi * k * 0.8)) for k in (0, 0.4, 0.75, 1)] for x, y in rim]
        c.grid(pts, [rgb(q) for _ in rim[1:] for q in (colour, skin, "#e08a3c")], 0.5, normals=np.tile((0, 0, float(s)), (len(rim), 4, 1)))
    for x, y in tips:
        c.tube([(size * x * k, size * y * k, -size * 0.12 * math.sin(math.pi * k * 0.8)) for k in (0, 0.35, 0.7, 1.03)], [size * 0.07, size * 0.06, size * 0.045, size * 0.016], "#7d3a14", fewer(8), 0.7)
    return c


def dragon_breath():
    """Upright, looking to the left, a drumstick its hind leg; then it leans back a little. It roasts its own tomatoes."""
    back, front, c = 20, (0, 0, -1), Clay()
    tail = [(0.1, 0.09, 0.04, 0.08, 0.08, 0.08), (0.19, 0.074, 0.03, 0.073, 0.073, 0.073), (0.26, 0.068, 0.0, 0.059, 0.059, 0.059), (0.31, 0.094, -0.04, 0.046, 0.046, 0.046), (0.328, 0.145, -0.07, 0.033, 0.033, 0.033), (0.322, 0.186, -0.085, 0.023, 0.023, 0.023), (0.316, 0.21, -0.09, 0.016, 0.016, 0.016)]
    c.put(_body(tail, lambda t, a: _ROAST_SKIN(0.7 - 0.5 * t), fewer(24), fewer(16), 0.8, front))
    c.put(_potato_wedge(0.12, 0.125, 0.036), (0.317, 0.193, -0.092), roll=8)
    way = [(0.215, 0.13, 0, 0, 0, 0), (0.205, 0.13, 0, 0.055, 0.055, 0.055), (0.15, 0.135, 0, 0.11, 0.11, 0.11), (0.06, 0.145, 0, 0.142, 0.138, 0.13), (-0.02, 0.165, 0, 0.128, 0.128, 0.12), (-0.075, 0.22, 0, 0.09, 0.092, 0.09), (-0.1, 0.285, 0, 0.068, 0.07, 0.068), (-0.11, 0.345, 0, 0.06, 0.062, 0.062)]
    c.put(_body(way, lambda t, a: _ROAST_SKIN(0.75 - 0.7 * t), fewer(30), fewer(24), 0.8, front))
    c.put(Clay().put(_drumstick(0.29, 0.088, "#c9702a"), (0, -0.088, 0)), (0.05, 0.085, -0.16), roll=-168)
    for t, r in ((0.5, 0.062), (0.61, 0.066), (0.72, 0.06), (0.83, 0.052)):      # its belly: slices of potato, each above the last
        p = _on(way, t, 112, -0.004, front)
        c.put(_turned_along(_glowing_potato_slice(r), _on(way, t, 112, 0.01, front) - p + (0, -0.003, 0)), p)
    c.put(_dragon_wing(0.29), (0.028, 0.225, -0.09), roll=14, yaw=10)
    c.put(_dragon_wing(0.27), (0.026, 0.25, 0.07), roll=10, yaw=-10)
    neck, big = np.array((-0.1, 0.345, 0)), 1.28                                 # its head, built where it belongs, then made larger
    head = _body([(-0.05, 0.4, 0, 0, 0, 0), (-0.056, 0.398, 0, 0.045, 0.045, 0.045), (-0.1, 0.385, 0, 0.08, 0.078, 0.078), (-0.16, 0.362, 0, 0.074, 0.07, 0.07), (-0.225, 0.335, 0, 0.052, 0.056, 0.056), (-0.275, 0.318, 0, 0.046, 0.05, 0.05), (-0.3, 0.31, 0, 0.026, 0.03, 0.03), (-0.306, 0.308, 0, 0, 0, 0)], _ROAST_SKIN(0.2), fewer(22), fewer(20), 0.8, front)
    head.put(_body([(-0.11, 0.315, 0, 0.035, 0.045, 0.045), (-0.165, 0.272, 0, 0.03, 0.044, 0.044), (-0.215, 0.243, 0, 0.024, 0.038, 0.038), (-0.24, 0.23, 0, 0.012, 0.02, 0.02), (-0.246, 0.227, 0, 0, 0, 0)], _ROAST_SKIN(0.45), fewer(14), fewer(14), 0.8, front))
    head.ball((-0.285, 0.345, -0.03), (0.017, 0.015, 0.017), _ROAST_SKIN(0.2), 1, gloss=0.8).put(_eye(0.044), (-0.135, 0.385, -0.055), pitch=-34)
    for z in (-1, 1):
        head.put(_potato_wedge(0.1, 0.05, 0.032), (-0.085, 0.442, z * 0.036), roll=-26, pitch=z * 14)
    c.put(head, neck * (1 - big), scale=big)
    mouth = neck + (np.array((-0.262, 0.276, -0.02)) - neck) * big
    for i, (x, z, r) in enumerate(((-0.255, -0.09, 0.062), (-0.155, -0.1, 0.076))):
        c.put(_whole_tomato(r, 0.3 * i), (x, 0, z))
    c = lights.lit(c, mouth + (-0.04, -0.09, -0.1), 0.34, "#ffa63a", 0.9)
    edge = np.array(curve([(0.02, 0.026), (-0.07, 0.052), (-0.15, 0.092), (-0.25, 0.125), (-0.225, 0.068), (-0.33, 0.052), (-0.265, 0.004), (-0.335, -0.052), (-0.232, -0.058), (-0.24, -0.12), (-0.14, -0.088), (-0.07, -0.05), (0.02, -0.026)], fewer(78), True))
    fire = _flat_fire(edge * (0.84, 1), [(-0.03 - 0.018 * i, 0) for i in range(9)], ("#ef3c1c", "#ff9a22", "#fff08a"), 0.012)
    c = _leant(c, back)
    return _fit(c.put(_turned_along(fire, (0, 0.74, -0.67), (0.82, 0.42, 0.4)), _leant_spot(mouth, back)))


def _ray_fan(r0, r1, turns, colours=lights.GOLD, h=0.014, wide=13):
    """Rays that lie on y = 0 round the middle, one at each of these angles (0 is to the right, 90 away from the chef), long and short in turn."""
    c = Clay()
    at = lambda b, r, y=0.0: (r * math.cos(math.radians(b)), y, r * math.sin(math.radians(b)))
    for i, b in enumerate(turns):
        tip, foot = at(b, r1 if i % 2 == 0 else r0 + (r1 - r0) * 0.62), at(b, r0, h)
        for s, colour in ((-1, colours[0]), (1, colours[1])):
            c.add([[at(b + s * wide, r0), tip, foot]], [[(0, 1, 0)] * 3], colour, GLOW)
    return c


def potato_submarine():
    """A submarine: a whole potato, its windows framed with rings of onion, a mushroom as its tower. Built upright, diving to the left; then it leans back."""
    back = 24
    look = np.array((0, math.sin(math.radians(48 - back)), -math.cos(math.radians(48 - back))))  # where the camera is for it
    tone = _shades("#8f4718", "#c06f24", "#e8973a", "#ffb54c", "#ffc25e", steps=14)
    hull = [(-0.262, 0.0, 0, 0, 0, 0), (-0.254, 0.0, 0, 0.06, 0.06, 0.06), (-0.2, 0.002, 0, 0.122, 0.124, 0.118), (-0.09, 0.004, 0, 0.158, 0.166, 0.152), (0.05, 0, 0, 0.152, 0.15, 0.15), (0.17, -0.002, 0, 0.114, 0.118, 0.108), (0.24, 0.002, 0, 0.062, 0.06, 0.06), (0.27, 0.004, 0, 0.036, 0.036, 0.036)]
    c = _body(hull, lambda t, a: tone(0.5 + 0.55 * math.sin(math.radians(a))), fewer(34), fewer(28), 0.6)
    for t, a in ((0.24, 66), (0.3, 52), (0.74, 62), (0.36, -30), (0.62, -26)):   # the brown spots of its skin
        c.put(_turned_along(Clay().ball((0, 0, 0), (0.021, 0.006, 0.012), "#b5702a", 1, gloss=0.4), _on(hull, t, a, 0.02) - _on(hull, t, a)), _on(hull, t, a))
    bow, ahead = np.array((-0.226, 0.03, -0.074)), np.array((-0.72, 0.25, -0.65))
    c = lights.lit(c, bow + ahead * 0.06, 0.17, "#ffe27a", 0.8, 8)
    for x in (-0.107, 0.022, 0.146):
        c.put(_turned_along(_onion_porthole(0.058), look + (x * 0.8, 0, 0)), _on(hull, _share(hull, x), 20, -0.004))
    c.put(_toadstool(0.1, 0.09, "#9c4f2c"), (0.015, 0.13, 0.0))
    c.tube(curve([(0.075, 0.23, 0), (0.078, 0.33, 0), (0.066, 0.362, 0), (0.015, 0.366, 0)], fewer(16)), 0.016, "#ffc83c", 8, 0.8)
    for up in (0, 180):                                                          # two slices of mushroom are its propeller
        c.put(Clay().put(_two_faced(_mushroom_cut(0.085, h=0.12)), (0, 0.092, 0), pitch=-90), (0.288, 0, 0), roll=up)
    c.ball((0.288, 0, 0), (0.034, 0.028, 0.028), "#ffc83c", 2, gloss=0.8)
    lamp = Clay().lathe([(0.05, -0.02), (0.058, 0.0), (0.058, 0.014), (0.048, 0.026)], ["#c9861c", "#ffc83c", "#ffe07a"], fewer(22), gloss=0.9).lathe([(0.049, 0.022), (0.034, 0.034), (0.016, 0.041), (0, 0.042)], lights.GOLD, fewer(22), gloss=GLOW)
    c.put(_turned_along(lamp, ahead), bow)
    return _fit(_leant(Clay().put(c, roll=9), back))


def rocket_fish():
    """Built flying to the right, then turned. look: where the camera is for it."""
    skin = lambda t, a: "#f2efe2" if a < 40 or a > 300 else "#8fc0dc" if a < 95 else "#3f7fae"
    way = [(-0.24, 0, 0, 0.044, 0.044, 0.044), (-0.2, 0, 0, 0.056, 0.056, 0.056), (-0.1, 0, 0, 0.084, 0.084, 0.084), (0.02, 0, 0, 0.096, 0.096, 0.096), (0.13, 0, 0, 0.088, 0.088, 0.088), (0.21, 0, 0, 0.064, 0.064, 0.064), (0.265, 0, 0, 0.034, 0.034, 0.034), (0.29, 0, 0, 0, 0, 0)]
    c, n, look = _body(way, skin, fewer(28), fewer(24), 0.9), fewer(22), np.array((-0.5, 0.74, -0.45))
    for x in (-0.135, -0.035, 0.06):
        port = Clay().lathe([(0.046, 0), (0.053, 0.008), (0.047, 0.022), (0.035, 0.022)], ["#b5702a", "#e8a83c", "#ffe08a"], n, gloss=0.6).lathe([(0.036, 0.02), (0.022, 0.024), (0, 0.026)], ["#ffc22e", "#fff2a0"], n, gloss=GLOW)
        c.put(port, _on(way, _share(way, x), 62, -0.004), pitch=-28)
    c.put(_eye_looking(0.046, look, _on(way, _share(way, 0.165), 62, -0.008)))
    c.tube([_on(way, _share(way, x), a, 0.001) for x, a in ((0.268, 62), (0.25, 40), (0.225, 24), (0.198, 20))], [0.003, 0.007, 0.007, 0.004], "#2c5a80", 6, 0.5)
    for k in (-1, 1):
        c.put(_flat([(-0.07, k * 0.06), (-0.16, k * 0.115), (-0.27, k * 0.185)], [0.056, 0.06, 0.02], "#ff8a24", 0.3, -0.02))
    c.put(_flat([(-0.07, 0.06), (-0.17, 0.1), (-0.26, 0.145)], [0.05, 0.048, 0.016], "#ff9a34", 0.3, -0.02), pitch=-90)
    c.put(Clay().put(_carrot_coin(0.06, 0.034, n), roll=90), (-0.222, 0, 0))
    c = lights.lit(c, (-0.3, 0.06, -0.03), 0.22, "#ffb23c")
    edge = curve([(0, -0.042), (0.05, -0.074), (0.12, -0.09), (0.21, -0.11), (0.14, -0.052), (0.21, -0.04), (0.32, 0.006), (0.205, 0.034), (0.142, 0.044), (0.23, 0.112), (0.13, 0.094), (0.05, 0.074), (0, 0.042)], fewer(100), True)
    c.put(_turned_along(_flat_fire(edge, [(0.03 + 0.024 * i, 0) for i in range(9)], h=0.014), look, (-1, 0, 0)), (-0.235, 0, 0))
    return _fit(Clay().put(Clay().put(c, roll=12), yaw=-48))


def _potato_lamp(r=0.08):
    """A roast potato cut open along +y, a lens that shines set into its cut side."""
    c = Clay().lathe([(0, -r * 1.05), (r * 0.62, -r * 0.92), (r * 0.98, -r * 0.45), (r * 1.08, r * 0.05), (r, r * 0.36), (r * 0.93, r * 0.42), (r * 0.7, r * 0.42)], ["#a8622a", "#b8722a", "#c98a34", "#dda044", "#a8622a", "#ffe7a4"], fewer(28), gloss=0.55)
    c.lathe([(r * 0.74, r * 0.4), (r * 0.72, r * 0.52), (r * 0.64, r * 0.53)], ["#d9861f", "#ffcf4a"], fewer(28), gloss=0.9)
    return c.lathe([(r * 0.65, r * 0.5), (r * 0.48, r * 0.6), (r * 0.26, r * 0.67), (0, r * 0.7)], ["#ffb01f", "#ffe04f", "#fffce4"], fewer(26), gloss=GLOW)


def _fire_feather(length=0.2, w=0.05, tones=("#e8540c", "#ff8a24"), lift=0.12, bend=0.0, burning=0.45):
    """A feather cut from a carrot along +z: orange from its root on, its outer part (the share `burning` of it) turns into flame. bend: how far its tip swings to the right."""
    t, u = np.linspace(0, 1, 7 if clay.LOD else 14), np.array((1, 0, -1) if clay.LOD else (1, 0.5, 0, -0.5, -1))
    half = w / 2 * np.sin(math.pi * (0.1 + 0.9 * t ** 0.9)) ** 0.75
    half[-1] = 0.001
    x0, y0 = bend * length * t ** 2.2, lift * length * t ** 1.6
    pts = np.array([[(x + h * v, y + w * 0.22 * (1 - v * v) * (1 - 0.6 * q), length * q) for v in u] for x, y, h, q in zip(x0, y0, half, t)])
    c, k, up, rim = Clay(), int(round((len(t) - 1) * (1 - burning))), np.tile((0, 1.0, 0), (len(t), len(u), 1)), (0, len(u) - 2)
    c.grid(pts[:k + 1], [rgb(tones[0] if j in rim and not clay.LOD else tones[1]) for _ in range(k) for j in range(len(u) - 1)], 0.6)
    c.grid(pts[k:], [rgb(lights.FIRE[0] if j in rim and not clay.LOD else lights.FIRE[1 if j else 0]) for _ in t[k + 1:] for j in range(len(u) - 1)], GLOW, normals=up[k:])
    c.grid(pts[:, ::len(u) - 1] - (0, 0.004, 0), tones[0], 0.4, normals=-up[:, :2])
    q = np.linspace(1 - burning * 0.9, 0.95, 4 if clay.LOD else 6)
    return c.tube([(np.interp(v, t, x0), np.interp(v, t, y0) + w * 0.2, length * v) for v in q], np.interp(q, t, half) * np.interp(q, (q[0], q[1], q[-2], q[-1]), (0.05, 0.42, 0.45, 0.1)), lights.FIRE[2], 4 if clay.LOD else 6, GLOW, cap=False)


def phoenix_roast():
    """A roast chicken with wings of carrot, its head away from the chef; all of it leans towards the chef."""
    c, tones = Clay(), (("#e8690c", "#ffa03a"), ("#d9480a", "#ff8a24"))
    for i, (turn, ln, bend) in enumerate(((180, 0.27, 0.0), (160, 0.25, -0.12), (200, 0.25, 0.12), (140, 0.2, -0.22), (220, 0.2, 0.22))):
        b = math.radians(turn)
        c.put(_fire_feather(ln, 0.07, tones[i % 2], 0.02, bend, 0.46), (0.03 * math.sin(b), 0.012 + 0.004 * (i == 0), -0.1), yaw=turn)
    for s in (-1, 1):
        for i, (x, z, turn, ln) in enumerate(((0.09, 0.0, 116, 0.16), (0.11, 0.02, 102, 0.195), (0.135, 0.04, 88, 0.215), (0.155, 0.065, 73, 0.23), (0.17, 0.09, 57, 0.24), (0.175, 0.11, 41, 0.245), (0.17, 0.125, 25, 0.24), (0.155, 0.13, 9, 0.225))):
            c.put(_fire_feather(ln, 0.064, tones[i % 2], 0.1, -0.1 * s, 0.38), (s * x, 0.03 + 0.005 * i, z), yaw=s * turn)
        for i, (x, z, turn, ln) in enumerate(((0.14, 0.115, 14, 0.12), (0.145, 0.105, 34, 0.12), (0.125, 0.085, 56, 0.125), (0.105, 0.06, 78, 0.125), (0.085, 0.035, 100, 0.12), (0.06, 0.09, 50, 0.13), (0.065, 0.065, 74, 0.12))):
            c.put(_carrot_leaf(ln, 0.062), (s * x, 0.06 + 0.005 * i, z), yaw=s * turn)
    c = lights.lit(c.put(_crisp_chicken()), (0, 0.06, -0.24), 0.14, lights.FIRE[1], 0.9, 8)
    head = [(0, 0.085, 0.12, 0.05, 0.05, 0.05), (0, 0.1, 0.165, 0.048, 0.048, 0.045), (0, 0.11, 0.205, 0.055, 0.055, 0.046), (0, 0.11, 0.245, 0.04, 0.04, 0.036), (0, 0.11, 0.258, 0, 0, 0)]
    c.put(_body(head, "#d9862f", fewer(16), fewer(18), 0.85))
    for k in (-2, 2, -1, 1, 0):                                                  # a collar of feathers
        c.put(_carrot_leaf(0.085, 0.05), (k * 0.012, 0.146 - 0.012 * abs(k), 0.152), yaw=180 - k * 26, pitch=2)
    for k, h in ((-1, 0.08), (1, 0.08), (0, 0.12)):
        c.put(lights.flame(h, 0.022 + 0.004 * (k == 0), 2 + k, back=66), (k * 0.024, 0.13 + 0.006 * (k == 0), 0.236), yaw=k * 28)
    c.put(_tooth((0, 0.158, 0.196), (0, 0.178, 0.142), 0.026, "#ffb02e")).put(eyes(0.026, 0.066), (0, 0.136, 0.202), pitch=14)
    return _fit(Clay().put(c, pitch=-22))


def _carrot_leaf(length=0.1, w=0.05):
    """A short feather of carrot along +z, one that doesn't burn."""
    t, u = np.linspace(0, 1, 6 if clay.LOD else 10), np.array((1, 0, -1) if clay.LOD else (1, 0.5, 0, -0.5, -1))
    half = w / 2 * np.sin(math.pi * (0.16 + 0.84 * t ** 1.4)) ** 0.6
    half[-1] = 0.002
    pts = np.array([[(h * v, w * 0.26 * (1 - v * v) * (1 - 0.6 * q) + 0.05 * length * q, length * q) for v in u] for h, q in zip(half, t)])
    c = Clay().grid(pts, [rgb("#f07a18" if j in (0, len(u) - 2) and not clay.LOD else "#ffa544") for _ in t[1:] for j in range(len(u) - 1)], 0.6)
    return c.grid(pts[:, ::len(u) - 1] - (0, 0.004, 0), "#e0640a", 0.4, normals=np.tile((0, -1.0, 0), (len(t), 2, 1)))


def _potato_wedge(h=0.07, w=0.06, thick=0.03):
    """A pointed wedge of potato standing in the x-y plane: pale yellow, its edges brown and crisp."""
    c, half = Clay(), thick / 2
    edge = [(-w / 2, 0.0), (-w * 0.3, h * 0.45), (w * 0.1, h), (w * 0.2, h * 0.94), (w * 0.4, h * 0.4), (w / 2, 0.0)]
    for s in (-1, 1):
        c.add([((0, h * 0.25, s * half), (*p, s * half * 0.8), (*q, s * half * 0.8)) for p, q in zip(edge, edge[1:])], [[(0, 0.1, s)] * 3] * (len(edge) - 1), ["#ffe890", "#ffe890", "#ffe890", "#ffdc74", "#ffdc74"], 0.45)
    return c.tube([(*p, 0) for p in edge], [half * 0.8, half * 0.72, half * 0.6, half * 0.6, half * 0.72, half * 0.8], "#e0962c", fewer(8), 0.5)


def _tomato_piece(r=0.07, h=0.022, span=180):
    """A piece of a slice of tomato standing in the x-y plane, its point at 0, its skin above: half of it, or a wedge."""
    a = math.pi / 2 + np.radians(np.linspace(-span / 2, span / 2, max(6, span // 15) + 1))
    arc, look = lambda q, z: [(r * q * math.cos(b), r * q * math.sin(b), z) for b in a], lambda *n: np.tile(np.array(n, float), (len(a), 2, 1))
    c = Clay()
    for q0, q1, colour in ((0, 0.28, "#ff9a7a"), (0.28, 0.8, "#f4543a"), (0.8, 1.0, "#d8281c")):
        c.grid(np.stack([arc(q0, -h / 2), arc(q1, -h / 2)], 1), colour, 0.5, normals=look(0, 0, -1))
    c.grid(np.stack([arc(1, h / 2), arc(1.03, 0), arc(1, -h / 2)], 1), "#c4201a", 0.7).grid(np.stack([arc(0, h / 2), arc(1, h / 2)], 1), "#d8281c", 0.4, normals=look(0, 0, 1))
    for b, s in ((a[0], 1), (a[-1], -1)):
        c.grid([[(q * r * math.cos(b), q * r * math.sin(b), z) for q in (0, 1)] for z in (-h / 2, h / 2)], "#d8281c", 0.4, normals=np.tile((s * math.sin(b), -s * math.cos(b), 0.0), (2, 2, 1)))
    k = max(2, round(span / 45))
    for b in a[0] + (a[-1] - a[0]) * (np.arange(k) + 0.5) / k:
        c.ball((r * 0.55 * math.cos(b), r * 0.55 * math.sin(b), -h * 0.5), (r * 0.17, r * 0.09, h * 0.12), "#ffb27a", 1, roll=math.degrees(b), gloss=0.7)
    return c


# ==== 5 fritters


# -- parts
def _smooth_outline(corners, n=80, soft=0.02):
    """A closed line through these corners (x, z), rounded, the way round that _dough_rows() wants. soft: how far from a corner the rounding begins."""
    p = np.asarray(corners, float)
    if (p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1]).sum() < 0:
        p = p[::-1]
    q = np.concatenate([p, p[:1]])
    s = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(q, axis=0).T))])
    line = np.stack([np.interp(np.linspace(0, s[-1], n, endpoint=False), s, q[:, k]) for k in (0, 1)], 1)
    for _ in range(round(2 * (soft * n / s[-1]) ** 2)):
        line = (np.roll(line, 1, 0) + 2 * line + np.roll(line, -1, 0)) / 4
    return line


def _evenly(points, n):
    """n points on the straight lines from point to point."""
    p = np.asarray(points, float)
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    return np.stack([np.interp(np.linspace(0, s[-1], n), s, p[:, k]) for k in range(p.shape[1])], 1)


# ---- firework_fritter
def _tinted(c, colour, share):
    """The same model with some of a colour mixed in; what shines keeps its own."""
    p, n, col, g = c.arrays()
    out = Clay()
    out.p, out.n, out.c, out.g = [p], [n], [np.where((g < GLOW)[:, None], col * (1 - share) + rgb(colour) * share, col)], [g]
    return out


def _firework_grain(r):
    """A grain of corn along x, its pale foot at the left, white-hot inside."""
    half = [(-1.0, 0.3), (-0.6, 0.66), (0.0, 0.94), (0.5, 0.94), (0.88, 0.6), (0.96, 0.0)]
    line = curve([(x * r, -z * r) for x, z in half] + [(x * r, z * r) for x, z in half[-2::-1]], 11 if clay.LOD else 30, True)
    rim = [[rgb("#ffe6a4" if x < -0.6 * r else q) for q in ("#f08a0c", "#ffab18")] for x, _ in line]
    c = _dough_rows(line, (0.1 * r, 0), [(0.1, 0), (0, 0.4 * r), (0.15, 0.7 * r)], np.array(rim), 0.9)
    c.put(_dough_rows(line, (0.08 * r, 0), [(0.15, 0.7 * r), (0.36, 0.88 * r), (1, r)], ["#ffcf2c", "#ffe04a"], GLOW))
    return c.ball((-0.02 * r, 0.94 * r, 0.1 * r), (0.46 * r, 0.2 * r, 0.42 * r), "#fffbd0", 2 - clay.LOD, gloss=GLOW)


def _firework_trail(a, flown, wide, tones, ahead, crumbs=None):
    """What a spark draws behind it that flies from the middle of a burst at the angle a and falls: thicker outwards. flown: how much of its way it has behind it. tones: the trail, the
    light on it, its heart; ahead: the spark itself, along x; crumbs: a seed, if the trail is of batter."""
    way = lambda b: np.array((math.cos(b), 0.0, math.sin(b)))
    steep = way(a + 0.6 * math.cos(a))
    p0, p1, p2 = steep * 0.078, steep * 0.202, way(a) * 0.285
    at = lambda q: (lambda s: p0 * (1 - s) ** 2 + 2 * p1 * s * (1 - s) + p2 * s * s)(np.asarray(q, float)[..., None] * flown)
    fat, t, c = lambda q: wide * (0.18 + 0.82 * q ** 1.2), np.linspace(0, 1, fewer(12)), Clay()
    if crumbs is None:
        c.tube(at(t), fat(t), tones[0], 5 if clay.LOD else 8, 0.5, cap=False)
    else:
        c.put(_in_batter(at(t), fat(t), crumbs, 6, 6 if clay.LOD else 9, 1.0, 0.07, 0.009))
        c.c[0] = c.c[0] * 0.6 + rgb(tones[0]) * 0.4
    for k, (tone, w, start) in enumerate(((tones[1], 0.7, 0.05), (tones[2], 0.34, 0.25))):
        q = start + (1 - start) * t
        c.put(Clay().tube(at(q), fat(q) * w * np.minimum(1, 0.2 + 5 * t), tone, 4 if clay.LOD else 6, GLOW, cap=False), (0, wide * (0.6 + 0.3 * k), 0))
    x, _, z = at(1.0) - at(0.98)
    return Clay().put(c, (0, 0.03, 0), scale=(1, 0.65, 1)).put(ahead, at(1.0) + (0, 0.022, 0), yaw=-math.degrees(math.atan2(z, x)))


def firework_fritter():
    """A burst over a paper that is the night sky: trails of batter fall from its white-hot heart, a grain of corn flies ahead of each."""
    c, n = Clay(), 9
    light = ("#c21f6a", "#ff5aa8", "#ffd6ea"), ("#1478b8", "#3fc8f0", "#dcfbff"), ("#2f8f3a", "#7fe05a", "#eaffc8")
    for i in range(n):
        a, tones = math.pi / 2 + i * TAU / n, light[min(i, n - 1 - i) % 3]
        pearl = Clay().ball((0, 0, 0), 0.02, tones[1], 2 - clay.LOD, gloss=GLOW).ball((0, 0.013, -0.007), 0.012, tones[2], 1, gloss=GLOW)
        c.put(_firework_trail(a, 1.0, 0.022, ("#ec7814", "#ffb026", "#fff0a0"), _firework_grain(0.041), i))
        c.put(_firework_trail(a + math.pi / n, 0.6, 0.013, tones, pearl))
    c.put(lights.rays(0.034, 0.085, 18, ("#ffd23c", "#fff3a8", "#ffffff"), 0.012, 0.7), (0, 0.035, 0))
    c.put(_shining_ball(0.04, ("#ffd23c", "#fff3a8", "#ffffff"), up=48), (0, 0.045, 0))
    if food.DISHES:
        r, sky = 0.335, Clay()
        sky.lathe([(0, 0), (r * 0.97, 0.0), (r, 0.009), (r * 0.985, 0.016), (r * 0.962, 0.013), (r * 0.86, 0.008), (r * 0.7, 0.006), (r * 0.5, 0.005), (r * 0.3, 0.0045), (0, 0.004)],
                  ["#0c1138", "#0c1138", "#3450b8", "#5a78e0", "#0b1038", "#0d1340", "#111a4e", "#192563", "#26367f"], 48 if clay.LOD else 96, gloss=0.35, wobble=lambda a, q, y: (q * (1 + 0.018 * math.cos(16 * a) * (q > r * 0.9)), y))
        for x, z, q in ((-0.24, 0.165, 0.02), (0.255, 0.13, 0.016), (0.2, -0.235, 0.018), (-0.215, -0.22, 0.015)):
            sky.put(lights.star(q, 0.004, ("#a9c4ff", "#ffffff", "#ffffff"), 4, 0.34), (x, 0.01, z))
        c = sky.put(c)
    return _fit(Clay().put(c, pitch=-30))


# ---- lightning_bolts
def _nested(corners, w):
    """The corners of a many-sided shape (x, z), anticlockwise from above, each side moved inwards by w."""
    p = np.asarray(corners, float)
    d = np.roll(p, -1, 0) - p
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    q, out = p + np.stack([-d[:, 1], d[:, 0]], 1) * w, []
    for i in range(len(p)):
        (a, u), (b, v) = (q[i - 1], d[i - 1]), (q[i], d[i])
        out.append(a + u * ((b - a)[0] * v[1] - (b - a)[1] * v[0]) / (u[0] * v[1] - u[1] * v[0]))
    return np.array(out)


def _inside_of(line, y, colour, gloss=0.4):
    """The flat surface within a closed line (k, 2), anticlockwise from above: its ears are cut off one after the other."""
    p, left, c = np.asarray(line, float), list(range(len(line))), Clay()
    turn = lambda a, b, d: (b[0] - a[0]) * (d[1] - a[1]) - (b[1] - a[1]) * (d[0] - a[0])
    while len(left) > 2:
        best = None
        for k, j in enumerate(left):
            i, m = left[k - 1], left[(k + 1) % len(left)]
            size = turn(p[i], p[j], p[m])
            if size > 1e-10 and not any(turn(p[i], p[j], p[q]) > 1e-12 and turn(p[j], p[m], p[q]) > 1e-12 and turn(p[m], p[i], p[q]) > 1e-12 for q in left if q not in (i, j, m)):
                fat = size / max(((p[a] - p[b]) ** 2).sum() for a, b in ((i, j), (j, m), (m, i)))
                if best is None or fat > best[0]:
                    best = fat, k, (i, j, m)
        if best is None:
            break
        c.add([[(p[q][0], y, p[q][1]) for q in best[2]]], [[(0, 1, 0)] * 3], colour, gloss)
        left.pop(best[1])
    return c


def _in_frames(corners, rows, colours, gloss=0.4, m=6, soft=2):
    """Something flat with many sides, one frame inside the other. rows: (how far inwards, height) from the foot upwards; colours: one for each two rows, and the last for the middle.
    m: points on a side, soft: how round its corners are."""
    def line(w):
        p = _nested(corners, w)
        q = np.concatenate([p[i] + (p[(i + 1) % len(p)] - p[i]) * np.linspace(0, 1, m, endpoint=False)[:, None] for i in range(len(p))])
        for _ in range(soft):
            q = (np.roll(q, 1, 0) + 2 * q + np.roll(q, -1, 0)) / 4
        return q
    pts = np.stack([np.stack([q[:, 0], np.full(len(q), y), q[:, 1]], 1) for q, y in ((line(w), y) for w, y in rows)], 1)
    c = Clay().grid(pts, np.tile([rgb(q) for q in colours[:len(rows) - 1]], (len(pts), 1, 1)), gloss, wrap_u=True)
    return c.put(_inside_of(pts[:, -1][:, [0, 2]], rows[-1][1], colours[-1], gloss)) if len(colours) == len(rows) else c


_FLASH = [(-0.16, 0.5), (-0.33, -0.09), (-0.075, -0.09), (-0.15, -0.52), (0.34, 0.13), (0.09, 0.13), (0.22, 0.5)]  # the corners of a flash of lightning 1 long
_FLASH_HEART = [(-0.02, 0.37), (-0.135, 0.012), (0.05, 0.012), (-0.05, -0.24), (0.135, 0.043), (-0.02, 0.043), (0.075, 0.37)]


def _cheese_run(at, wide, long, h):
    """Molten cheese that runs over an edge h high at `at` (x, z), down and towards the chef: it hangs from the edge as a drop, long as wide as it wants."""
    x, z = at
    p = [(x, h * y, z + k * long) for k, y in ((0.95, 0.98), (0.45, 1.12), (0.0, 1.05), (-0.22, 0.78), (-0.34, 0.42), (-0.36, 0.2))]
    c = Clay().tube(p, [wide * w for w in (0.8, 1.0, 0.86, 0.78, 0.92, 1.0)], lights.GOLD[1], fewer(9), GLOW, cap=False).ball(p[-1], wide * 1.04, lights.GOLD[1], 2, gloss=GLOW)
    return c.tube([np.array(q) + (0, wide * 0.55, -wide * 0.55) for q in p[1:]], [wide * w for w in (0.1, 0.36, 0.34, 0.42, 0.3)], lights.GOLD[2], 5, GLOW)


def _cheese_bolt(length=0.5, seed=0, runs=()):
    """A flash of lightning, its point to the chef: a croquette of potato, open on top, full of molten cheese that shines. runs: where some of it runs over the edge: (number of the side, share of its length, how wide)."""
    s, h, m = length, 0.12 * length, 5 if clay.LOD else 8
    way = [(x * s, z * s) for x, z in _FLASH]
    c = _in_frames(way, [(0.03 * s, 0), (0, h * 0.4), (0.002 * s, h * 0.74), (0.018 * s, h), (0.048 * s, h * 1.02), (0.058 * s, h * 0.95)], ["#a04e12", "#b9641c", "#cf7d28", "#e39a38", "#c97426"], m=m)
    c.put(_in_frames(way, [(0.057 * s, h * 0.9), (0.065 * s, h * 1.0), (0.077 * s, h * 1.0), (0.088 * s, h * 0.93)], ["#f7cf72", "#ffe39a", "#f7cf72"], 0.2, m=m))
    c.put(_in_frames(way, [(0.086 * s, h * 0.84), (0.098 * s, h * 0.99), (0.112 * s, h * 1.04)], [lights.GOLD[0], lights.FIRE[1], lights.GOLD[1]], GLOW, m=m))
    c.put(_in_frames(_nested([(x * s, z * s) for x, z in _FLASH_HEART], 0.016 * s), [(0, h * 1.0), (0.012 * s, h * 1.12)], [lights.GOLD[2], lights.GOLD[2]], GLOW, m=m))
    rnd, spots = random.Random(seed), []
    for i, (a, b) in enumerate(zip(way, way[1:] + way[:1])):
        a, b = np.array(a), np.array(b)
        d = (b - a) / np.linalg.norm(b - a)
        out = np.array((d[1], -d[0]))
        for _ in range(round(np.linalg.norm(b - a) / 0.013)):
            q, f = a + (b - a) * rnd.uniform(0.06, 0.94), rnd.random()
            w = -out * 0.024 * s * f
            spots.append(((q[0] + w[0], h * (0.35 + 0.7 * f), q[1] + w[1]), (out[0] * (1 - f), f + 0.1, out[1] * (1 - f))))
        for _, t, wide, long in (r for r in runs if r[0] == i):
            c.put(_cheese_run(a + (b - a) * t, wide * s, long * s, h))
    return c.put(_fry_crumbs(spots, 0.0125, seed))


def lightning_bolts():
    spark = lambda r: lights.star(r, r * 0.3, arms=4, slim=0.34)
    big, small = _cheese_bolt(0.62, 1, ((1, 0.28, 0.028, 0.1), (1, 0.62, 0.021, 0.1), (3, 0.42, 0.024, 0.12))), _cheese_bolt(0.33, 2, ((1, 0.45, 0.034, 0.1),))
    return _fit(Clay().put(lay(Clay(), (big, -0.03, 0.0, 0, 0.0), (_other_way_round(small), 0.215, -0.165, 0, 0), (spark(0.062), 0.2, 0.17, 10, 0.02), (spark(0.048), -0.27, -0.2, 20, 0.02)), pitch=-30))


# ---- light_bulb_croquettes
def _half_bulb(r=0.1, seed=0):
    """A pear-shaped croquette cut in half, cut side up, round end away from the chef: crust, potato with pieces of chicken, and an egg yolk that shines round the wire of a light bulb."""
    way = curve([(0.44, 0.62), (0.48, 0.9), (0.68, 1.25), (0.93, 1.7), (1.0, 2.12), (0.88, 2.56), (0.53, 2.92), (0.0, 3.06)], fewer(22)) * r
    line, core = np.concatenate([way, way[-2:0:-1] * (-1, 1)]), _evenly([(0, 0.95 * r), (0, 2.1 * r)], 20)
    far = np.sqrt(((line[:, None] - core[None]) ** 2).sum(2)).min(1)
    rim, h = lambda w: np.minimum(w * r / far, 0.9), 0.6 * r
    c = _dough_rows(line, core, [(0.35, 0), (rim(0.05), h * 0.2), (0, h * 0.55), (rim(0.015), h * 0.86), (rim(0.07), h), (rim(0.13), h), (rim(0.17), h * 0.93)], ["#a04e12", "#b9641c", "#cf7d28", "#e39a38", "#e8a846", "#c97426"])
    c.put(_dough_rows(line, core, [(rim(0.165), h * 0.9), (rim(0.22), h * 0.97), (0.45, h * 0.99), (1, h)], ["#ffe08e", "#ffeeb4", "#ffeeb4"], 0.25))
    rnd = random.Random(seed)
    for a, q in ((18, 0.76), (72, 0.78), (138, 0.77), (196, 0.74), (247, 0.86), (300, 0.92)):
        a = math.radians(a)
        c.ball((q * r * math.cos(a), h * 0.98, r * (2.02 + q * math.sin(a))), (r * 0.15, r * 0.07, r * 0.105), ("#d58a52", "#e6a670")[rnd.randrange(2)], 2, 0.16, rnd.randrange(99), 0.55, yaw=rnd.uniform(0, 180), gloss=0.35)
    c = lights.lit(c, (0, h * 1.8, 2.02 * r), 1.5 * r, lights.GOLD[1], 0.7)
    at = (0, h * 0.96, 2.02 * r)
    c.lathe([(r * 0.62, 0), (r * 0.6, r * 0.07), (r * 0.5, r * 0.12), (r * 0.34, r * 0.145), (0, r * 0.15)], [lights.FIRE[1], lights.FIRE[1], lights.GOLD[1], lights.GOLD[1]], fewer(22), at, GLOW)
    for k in (-1, 1):
        c.tube([(k * r * 0.17, h * 1.02, r * 0.72), (k * r * 0.2, h * 1.06, r * 1.3), (k * r * 0.33, h * 1.32, r * 1.86)], r * 0.048, "#7a3f16", 5, 0.6)
    wire = [(-0.33, 1.84), (-0.26, 2.22), (-0.11, 1.92), (0.0, 2.3), (0.11, 1.92), (0.26, 2.22), (0.33, 1.84)]
    c.tube([(r * x, h * 1.36, r * z) for x, z in wire], r * 0.075, "#ffffff", 6, GLOW)
    for i, (z, w) in enumerate(((0.58, 0.51), (0.36, 0.49), (0.14, 0.43))):
        c.ball((0, h * 0.5, z * r), (w * r, h * 0.54, r * 0.13), ("#7a3f16", "#985322")[i % 2], 2, box=0.8, gloss=0.7)
    return c.ball((0, h * 0.5, -0.05 * r), (r * 0.24, h * 0.34, r * 0.12), "#54280f", 1, gloss=0.6)


def light_bulb_croquettes():
    side = _half_bulb(0.088, 1)
    return _fit(Clay().put(lay(Clay(), (side, -0.075, -0.07, -56), (_other_way_round(side), 0.075, -0.07, 56), (_half_bulb(0.138, 3), 0.0, -0.06, 0, 0.03)), pitch=-32))


# ---- meteor_nuggets
def _reach_of(lump, ways):
    """Where rays from the origin leave a lump round it."""
    a, b, d = lump.arrays()[0].transpose(1, 0, 2)
    e, f, out = b - a, d - a, []
    for w in ways:
        w = np.asarray(w, float) / np.linalg.norm(w)
        h = np.cross(w, f)
        det = (e * h).sum(1)
        det = np.where(np.abs(det) < 1e-12, 1e-12, det)
        u, q = (-a * h).sum(1) / det, np.cross(-a, e)
        v, t = (q @ w) / det, (f * q).sum(1) / det
        out.append(w * t[(u > -1e-6) & (v > -1e-6) & (u + v < 1 + 1e-6) & (t > 0)].max())
    return np.array(out)


def _meteor(r=0.1, seed=0, tail=3.0):
    """A nugget that falls to the chef: molten yolk shines in its cracks, flames of batter stream round it and behind it."""
    rnd = random.Random(seed)
    rock = Clay().ball((0, 0, 0), (r, r * 0.94, r), "#b0641f", 3, 0.13, seed, gloss=0.35)
    ways = [np.array((rnd.gauss(0, 1), abs(rnd.gauss(0, 1)), rnd.gauss(0, 1))) for _ in range(34)]
    rock.put(_fry_crumbs([(p, p) for p in _reach_of(rock, ways)], r * 0.12, seed, ("#dd9a3c", "#7c3c10", "#c97a2a"), 0.5, 5))
    # the cracks: (right, up, away) from its middle
    for path in (((-0.85, 0.35, 0.05), (-0.5, 0.72, -0.1), (-0.12, 0.8, -0.38), (0.22, 0.85, -0.2), (0.5, 0.65, -0.45), (0.85, 0.35, -0.35)), ((-0.12, 0.8, -0.38), (-0.05, 0.5, -0.75), (-0.3, 0.2, -0.95)), ((0.22, 0.85, -0.2), (0.28, 0.85, 0.3), (0.05, 0.6, 0.75))):
        at = _reach_of(rock, _evenly(path, 11 if clay.LOD == 0 else 7))
        at[1:-1] += [[rnd.uniform(-0.07, 0.07) * r for _ in range(3)] for _ in at[1:-1]]
        w = np.sin(np.linspace(0.4, math.pi - 0.25, len(at))) ** 0.7
        rock.tube(at * 0.985, r * 0.105 * w, lights.EMBER[1], 5, GLOW).tube(at * 1.03, r * 0.062 * w, lights.FIRE[2], 5, GLOW)
    c = lights.lit(Clay().put(rock, (0, r, 0)), (0, r * 0.3, -r * 1.7), r * 2.1, lights.EMBER[1])
    for k, (n, wide, ln, thick, colour, gloss, up) in enumerate(((5, 0.98, 1.0, 0.52, "#e2401a", 0.5, 0.5), (4, 0.7, 0.8, 0.44, lights.EMBER[1], GLOW, 0.78), (3, 0.4, 0.62, 0.34, lights.EMBER[2], GLOW, 1.02))):
        for i in range(n):
            x, t = wide * (2 * i / (n - 1) - 1), np.linspace(0, 1, fewer(10))
            far = tail * ln * (1 - 0.34 * abs(x)) * rnd.uniform(0.86, 1.08)
            path = [(r * (x * (1 - 0.35 * q) + 0.2 * math.sin(5 * q + i * 2 + k) * q), r * up, r * (-0.1 + far * q)) for q in t]
            c.tube(path, [r * thick * (1 - q) ** 0.8 * min(1, 0.6 + 2 * q) + 0.0006 for q in t], colour, fewer(9), gloss, cap=False)
    return c.ball((0, r * 0.55, -r * 0.3), (r * 1.2, r * 0.55, r * 1.06), "#e2401a", 2, gloss=0.5).ball((0, r * 0.62, -r * 0.27), (r * 1.08, r * 0.56, r * 1.02), lights.EMBER[1], 2, gloss=GLOW).ball((0, r * 0.66, -r * 0.2), (r * 0.98, r * 0.56, r * 1.0), lights.EMBER[2], 2, gloss=GLOW)


def meteor_nuggets():
    return _fit(Clay().put(lay(Clay(), (_meteor(0.125, 3, 2.7), 0.09, -0.1, -40), (_meteor(0.07, 5), -0.17, -0.13, -40), (_meteor(0.062, 8), 0.215, 0.17, -40)), pitch=-26))


# ---- for sunburst_onion
def _onion_flower_petal(length, wide, bend, tones, gloss=0.4, seed=0):
    """A leaf of a red onion in thick golden batter along +z, its hollow side up. bend: how far its tip hangs out; tones: of the onion, three, from the batter to its middle."""
    line = _smooth_outline([(s * x * wide, z * length) for s, x, z in ((-1, 0.2, 0), (-1, 0.5, 0.38), (-1, 0.42, 0.68), (1, 0, 1.06), (1, 0.42, 0.68), (1, 0.5, 0.38), (1, 0.2, 0))], 14 if clay.LOD else 40, 0.022)
    core, thick, k = np.stack([np.zeros(14), np.linspace(0.04, 0.7, 14) * length], 1), 0.13 * wide, np.linspace(0, 1, 4 if clay.LOD else 8)
    way = core[np.argmin(((line[:, None] - core) ** 2).sum(2), 1)] - line

    def row(t, y):
        x, z = (line + way * t).T
        return t, thick * y + 0.9 * x ** 2 / wide + 0.2 * z - bend * length * np.maximum(z / length, 0) ** 2.5
    c = _dough_rows(line, core, [row(*q) for q in ((1, -0.1), (0, 0.3), (0.04, 1), (0.16, 1), (0.21, 0.74))], ["#c97426", "#e59a30", "#f7bf5c", "#dd9230"], 0.4)
    c.put(_dough_rows(line, core, [row(0.2 + 0.8 * q, 0.76) for q in k], [mix(mix(*tones[:2], min(1, 2 * q)), tones[2], max(0, 2 * q - 1)) for q in (k[1:] + k[:-1]) / 2], gloss))
    rim = np.stack([*(line + way * 0.1).T, row(0.1, 0.96)[1]], 1)[:, [0, 2, 1]]
    return c.put(_fry_crumbs([(p, (0, 1, 0)) for p in random.Random(seed).sample([*rim[len(rim) // 8:-len(rim) // 8]], 5)], 0.009, seed, ("#ffd98a", "#d98a2c", "#ffcb70")))


def _onion_heart_lamp(r):
    """A little onion round the origin, full of light, its violet tip up. It looks to -z."""
    c = _shining_ball(r, up=0, n=30).lathe([(q * r, y * r) for q, y in ((0.7, 0.72), (0.42, 0.95), (0.22, 1.2), (0.09, 1.5), (0, 1.66))], [lights.GOLD[1], lights.GOLD[0], "#c060c8", "#a43abf"], fewer(16), gloss=GLOW)
    for a in np.radians((-160, -125, -90, -55, -20)):
        c.tube(curve([(q * r * math.cos(a), y * r, q * r * math.sin(a)) for q, y in ((0.55, -0.85), (0.92, -0.4), (1, 0), (0.8, 0.6), (0.42, 0.95), (0.22, 1.2))], fewer(11)), r * 0.035, lights.GOLD[0], 5, GLOW, cap=False)
    return c


# ---- for spark_wheel
def _wheel_spark(a0, sweep, far, wide):
    """A streak of sparks that leaves a turning wheel at the angle a0 and flies on, round its middle by sweep, until it is far from it: there it bursts into a star."""
    c, t = Clay(), np.linspace(0, 1, fewer(16))
    way = lambda q: np.stack([(0.11 + (far - 0.11) * q ** 1.15) * f(a0 + sweep * q) for f in (np.cos, np.sin)], 1)
    for lift, w, colour, gloss in ((0.012, 1.0, "#f2600c", 0.5), (0.02, 0.7, "#ffcb2e", GLOW), (0.028, 0.34, lights.GOLD[2], GLOW)):
        x, z = way(0.1 * (1 - w) + t * (0.9 + 0.1 * w)).T
        c.put(Clay().tube(np.stack([x, 0 * x, z], 1), wide * w * (1 - t) ** 0.6 * np.minimum(1, 0.5 + 4 * t) + 0.0006, colour, fewer(8), gloss, cap=False), (0, lift, 0), scale=(1, 0.5, 1))
    (x, z), = way(np.array([1.05]))
    return c.put(lights.star(0.047, 0.016, arms=4, slim=0.36), (x, 0.02, z), yaw=-math.degrees(a0 + sweep))


# ---- for shooting_stars
def _yellow_kernel(r):
    """A grain of corn along x, its narrow pale end at the left."""
    c = Clay().ball((0, 0, 0), (r * 1.15, r * 0.8, r), "#ffb61e", 2, box=0.62, gloss=1.0)
    x = c.p[0][..., :1] / r
    c.p = [c.p[0] * np.concatenate([1 + 0 * x, 0.8 + 0.24 * x, 0.8 + 0.24 * x], -1)]
    c.c = [np.where(x.mean(1) < -0.5, rgb("#ffe9a0"), c.c[0])]
    return c


def _pale_star(r, face):
    """A plump star of potato, on each point a grain of corn. It bends its head to the right, where it flies to."""
    points = [math.radians(80 + 36 * i) for i in range(10)]
    line, h = _smooth_outline([(r * q * math.cos(a), r * q * math.sin(a)) for q, a in zip((1.12, 0.54) * 5, points)], fewer(70 if face else 50), 0.09 * r), 0.36 * r
    c = _dough_rows(line, (0, 0), [(0.08, 0), (0, h * 0.4), (0.05, h * 0.8), (0.16, h * 1.05), (0.5, h * 1.26), (1, h * 1.34)], ["#c9781c", "#eaa733", "#ffd650", "#ffec92", "#fff3b4"], 0.45)
    for b in points[::2]:
        c.put(_yellow_kernel(r * 0.16), (r * 0.69 * math.cos(b), h * 1.16, r * 0.69 * math.sin(b)), yaw=-math.degrees(b), roll=-12)
    return c.put(eyes(r * 0.165, r * 0.42), (0, h * 1.14, r * 0.02)).put(smile(r * 0.4, "#5a2418", r * 0.035), (0, h * 1.32, -r * 0.18)) if face else c


def _light_tail(length, wide, bands):
    """What a shooting star draws behind it from the origin to the upper left: ribbons of light side by side, (edge, heart, share of the length) each."""
    c = Clay()
    for i, (edge, heart, ln) in enumerate(bands):
        q = np.linspace(0, 1, fewer(20))
        a = math.radians(152) - 0.6 * q * ln
        ahead = np.stack([np.cos(a), np.sin(a)], 1)
        way = np.cumsum(ahead, 0) / len(q) * ln * length
        out = wide * ((len(bands) - 1) / 2 - i) * (1 - 0.2 * q)[:, None] + np.outer(wide / 2 * np.minimum(1, (1 - q) / 0.3) ** 0.8, (1, 0.55, -0.55, -1))
        pts = way[:, None] + out[..., None] * np.stack([ahead[:, 1], -ahead[:, 0]], 1)[:, None]
        c.grid(np.stack([pts[..., 0], np.broadcast_to((0, 0.1 * wide, 0.1 * wide, 0), out.shape), pts[..., 1]], -1), [rgb(k) for _ in q[1:] for k in (edge, heart, edge)], GLOW)
    return c


def _shooting_star(r, tail, bands, face=False):
    """A star with its tail, tail: how many times longer than r."""
    return _light_tail(r * tail, r * 0.43, bands).put(_pale_star(r, face), (0, r * 0.05, 0))


# ---- for bonfire_basket
def _iron_fire_basket():
    """A cage of a few thick bars, wider at its top, on three legs."""
    c, iron = Clay(), "#39404f"
    at = lambda a, *way: [(q * math.cos(a), y, q * math.sin(a)) for q, y in way]
    for a in np.arange(6) * TAU / 6:
        c.tube(curve(at(a, (0.125, 0.13), (0.158, 0.2), (0.18, 0.29), (0.193, 0.39), (0.22, 0.435)), fewer(10)), 0.0165, iron, fewer(10), 0.25)
    for r, y in ((0.125, 0.135), (0.196, 0.38)):
        c.tube([p for a in np.linspace(0, TAU, fewer(32) + 1) for p in at(a, (r, y))], 0.02, mix(iron, "#8fa0b8", 0.2), fewer(8), 0.25, cap=False)
    for a in np.radians((-145, -35, 90)):
        c.tube(curve(at(a, (0.11, 0.14), (0.13, 0.09), (0.17, 0.04), (0.23, 0.012)), fewer(9)), 0.021, iron, fewer(10), 0.25)
    return c


def _potato_log(r, seed):
    """A thick piece of a potato along z, its golden cut end at the origin looks to -z, its brown skin is the bark."""
    c = Clay().lathe([(r * 0.9, -0.14), (r, -0.07), (r, -0.012), (r * 0.9, 0), (r * 0.8, 0.002), (r * 0.42, 0.003), (0, 0.003)], ["#8a4f20", "#9a5a24", "#a05c26", "#f0a92e", "#ffcb4a", "#ffe28a"], fewer(18), gloss=0.35, wobble=lambda a, q, y: (q * (1 + 0.05 * math.sin(2 * a + seed) + 0.03 * math.sin(3 * a + 2 * seed)), y))
    return Clay().put(c, pitch=-90)


def sunburst_onion():
    """An onion cut open as a flower and fried, a lamp in its heart."""
    c = Clay()
    for n, turn, r0, up, lift, *petal in ((8, 0.5, 0.06, 0.0, 6, 0.275, 0.21, 0.22, ("#7a1d96", "#9a33b8", "#c878dc")),
                                          (7, 0.0, 0.055, 0.025, 34, 0.215, 0.175, 0.2, ("#a43abf", "#d08ae4", "#fff2ff")),
                                          (6, 0.5, 0.055, 0.045, 60, 0.13, 0.12, 0.1, ("#d977d8", "#ffc56b", "#fff7c2"), GLOW)):
        for i in range(n):
            a = math.radians(360 * (i + turn) / n)
            c.put(_onion_flower_petal(*petal, seed=i), (r0 * math.sin(a), up, r0 * math.cos(a)), yaw=math.degrees(a), pitch=-lift * (0.7 + 0.3 * math.cos(a)), roll=13 - 5 * math.sin(a))
    c.put(_onion_heart_lamp(0.08), (0, 0.12, 0), pitch=30)
    return _fit(Clay().put(c, pitch=-12))


# ---- firework_rockets
def _prawn_rocket(length=0.2, r=0.05, sauce="#e3261c", seed=0, stick=1):
    """A prawn in batter as a rocket that flies along +z: a pointed cap, bands of sauce, its red tail as the fins, fire and sparks below. stick: on its right (1) or left side."""
    c = _in_batter([(0, 0, length * q) for q in np.linspace(0, 1, 7)], [r * 0.84, r * 1.0, r * 1.04, r * 1.04, r * 1.04, r * 1.02, r * 0.94], seed, 24, fewer(13), rough=0.025, crumb=0.0135)
    c.tube([(0, 0, length * 0.97), (0, 0, length), (0, 0, length + r * 1.1), (0, 0, length + r * 2.2)], [r * 1.0, r * 1.24, r * 0.74, r * 0.05], sauce, fewer(15), 0.9)
    for q, colour in ((0.38, sauce), (0.53, "#fff6e2"), (0.68, sauce)):
        c.tube([(0, 0, length * q - 0.0145), (0, 0, length * q - 0.008), (0, 0, length * q + 0.008), (0, 0, length * q + 0.0145)], [r * 1.02, r * 1.12, r * 1.12, r * 1.02], colour, fewer(15), 0.8)
    c.tube([(0, 0, -r * z) for z in (-0.35, 0.05, 0.4, 0.75, 1.1, 1.4)], [r * w for w in (0.9, 0.93, 0.88, 0.76, 0.62, 0.45)], ["#f4693f", "#ffe3d2", "#f4693f", "#ffe3d2", "#f4693f"], fewer(13), 0.6)
    c.put(_prawn_tail(r * 2.4), (0, 0, -r * 1.05), yaw=180)
    c.tube([(stick * r * 1.02, 0.0, length * 0.62), (stick * r * 1.02, 0, -length * 0.5), (stick * r * 1.02, 0, -length * 0.5 - r * 3.2)], 0.0085, "#d9a860", 5, 0.3)
    rnd = random.Random(seed)
    for k, (colour, n, ln, wide, thick) in enumerate(((lights.FIRE[0], 5, 2.5, 0.62, 0.34), (lights.FIRE[1], 4, 2.0, 0.42, 0.28), (lights.FIRE[2], 3, 1.45, 0.2, 0.21))):
        for i in range(n):
            a, t = wide * (2 * i / (n - 1) - 1), np.linspace(0, 1, fewer(8))
            far = ln * (1 - 0.18 * (i % 2)) * rnd.uniform(0.92, 1.06)
            c.tube([(r * far * q * math.sin(a), r * 0.27 * k, -r * (2.0 + far * q * math.cos(a))) for q in t], [r * thick * math.sin(math.pi * (0.2 + 0.8 * q)) + 0.0006 for q in t], colour, fewer(8), GLOW, cap=False)
    return c


def firework_rockets():
    return _fit(Clay().put(lay(Clay(), (_prawn_rocket(0.17, 0.054, "#3f9a3b", 1, -1), -0.2, 0.0, -9), (_prawn_rocket(0.215, 0.058, "#e3261c", 2), 0.0, 0.075, 0, 0.03), (_prawn_rocket(0.17, 0.054, "#ffb81c", 3), 0.2, 0.0, 9), (lights.star(0.05, 0.015, arms=4, slim=0.34), -0.135, 0.33, 10), (lights.star(0.042, 0.013, arms=4, slim=0.34), 0.15, 0.36, -8)), pitch=-32))


# ---- matchsticks
def _brick(lo, hi, colour, top=None):
    """A box from corner to corner, its underside left out."""
    (x0, y0, z0), (x1, y1, z1), c = lo, hi, Clay()
    for n, q in (((0, 1, 0), ((x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1))), ((0, 0, -1), ((x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0))), ((0, 0, 1), ((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1))),
                 ((-1, 0, 0), ((x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0))), ((1, 0, 0), ((x1, y0, z0), (x1, y0, z1), (x1, y1, z1), (x1, y1, z0)))):
        c.grid([[np.array(q[0], float) * (1 - a) * (1 - b) + np.array(q[1], float) * a * (1 - b) + np.array(q[2], float) * a * b + np.array(q[3], float) * (1 - a) * b for b in (0, 0.5, 1)] for a in (0, 0.25, 0.5, 0.75, 1)],
               top if top and n[1] else colour, 0.25, normals=np.tile(np.array(n, float), (5, 3, 1)))
    return c


def _carrot_match(length=0.3, thick=0.02, seed=0, burnt=False):
    """A stick of carrot in thin batter along z, its head of cheese to the chef, at the origin."""
    c, rnd = Clay().ball((0, 0, length / 2), (thick, thick, length / 2), "#f58a24", 2, 0.02, seed, 0.3, gloss=0.4), random.Random(seed)
    c.put(_fry_crumbs([((rnd.uniform(-0.7, 0.7) * thick, thick * 0.96, rnd.uniform(0.2, 0.9) * length), (0, 1, 0)) for _ in range(5)], 0.011, seed, ("#ffc66a", "#ffb04a", "#d9661a")))
    return c.ball((0, thick * 0.08, 0), (thick * 1.35, thick * 1.35, thick * 1.75), "#8a4a1c" if burnt else "#ffd02e", 2, gloss=0.9)


def matchsticks():
    """A box of matches, its drawer pulled out to the chef; one match burns."""
    c, w, t = Clay(), 0.022, 0.0215
    for i in range(5):
        c.put(_carrot_match(0.36, t, i), ((i - 2) * 0.047, w, -0.235 + 0.006 * (-1) ** i))
    for i in range(4):
        c.put(_carrot_match(0.34, t, 9 + i), ((i - 1.5) * 0.047, w + 0.04, -0.218 - 0.008 * (-1) ** i))
    if food.DISHES:
        card, inside_, teal = "#e9c98a", "#fff0cc", "#12929e"
        c.put(_brick((-0.125, 0, -0.27), (0.125, 0.004, 0.1), inside_))
        for lo, hi in (((-0.137, 0, -0.28), (-0.124, 0.062, 0.1)), ((0.124, 0, -0.28), (0.137, 0.062, 0.1)), ((-0.137, 0, -0.283), (0.137, 0.05, -0.27))):
            c.put(_brick(lo, hi, card, inside_))
        c.put(_brick((-0.15, 0, 0.03), (0.15, 0.104, 0.31), teal, "#22b3bf")).put(_brick((-0.152, 0.02, 0.05), (0.152, 0.082, 0.29), "#6b3a22"))
        c.put(_brick((-0.128, 0.004, 0.028), (0.128, 0.096, 0.031), "#0b5f68"))
        badge = lights.star(0.088, 0.014, ("#f0a01c", "#ffcf3a", "#fff0b0"))
        badge.g = [0 * g + 0.4 for g in badge.g]
        c.put(badge, (0, 0.103, 0.165), yaw=180)
    else:  # nobody fries a box: tied up with chives
        for z in (-0.02, 0.012):
            c.put(_brick((-0.122, 0, z), (0.122, 0.089, z + 0.02), "#4fae3f", "#6cc552"))
    lean = Clay().put(_carrot_match(0.3, 0.0235, 20, True), pitch=26)
    c.put(lean, (0.255, 0.175, -0.2), yaw=-52)
    c = lights.lit(c, (0.255, 0.26, -0.22), 0.3, "#ffb92e")
    c.put(lights.flame(0.225, 0.06, 3), (0.255, 0.175, -0.205))
    return _fit(Clay().put(c, yaw=16))


def spark_wheel():
    """A Catherine wheel on its stick: a carrot rolled up in golden batter round a shining hub, sparks flying off its rim as it turns."""
    c, turns, q = Clay(), 2.4, np.linspace(0, 1, fewer(80))
    c.tube([(0, 0.0, -0.4), (0, 0.0, 0.05)], 0.022, "#c98a45", fewer(12), 0.4)
    a, fat = (q - 1) * turns * TAU - 0.4, 0.014 + 0.019 * q
    r = 0.05 + 2 * turns * (0.014 * q + 0.0095 * q * q)
    at = lambda r, y: np.stack([r * np.cos(a), 0 * a + y, r * np.sin(a)], 1)
    carrot = at(r + 0.09 * np.maximum(0, 20 * q - 19) ** 1.5, 0.045)
    c.tube(carrot, np.append(fat[:-1], 0.6 * fat[-1]), ["#d8380a" if i % 5 == 0 else "#f0440a" for i in range(len(a))], fewer(13), 0.6)
    c.tube(at(r + fat, 0.045 + 0.5 * fat)[q < 0.93], 0.0115, "#f2ae3c", fewer(8), 0.5)
    c = lights.lit(c, (0, 0.1, 0), 0.1, lights.GOLD[1], 0.7)
    x, _, z = carrot[-1] - carrot[-2]
    for i, turn in enumerate((-44, 44, -22, 22, 0)):
        c.leaf(carrot[-1], 0.085 + 0.01 * i, 0.03, ("#3f9a3b", "#5cb83f")[i % 2], "#a9dc6c", yaw=math.degrees(math.atan2(x, z)) + turn, pitch=-10, curl=0.08)
    for i in range(1, 6):  # the carrot's end is the sixth
        c.put(_wheel_spark(i * TAU / 6 - 1.6, 1.4, 0.285, 0.038))
    c.put(_shining_ball(0.052, up=88), (0, 0.05, 0))
    return _fit(Clay().put(Clay().put(c, yaw=-32), pitch=-25))


def shooting_stars():
    """A star of potato with grains of corn and its two children, light and molten cheese trailing behind them."""
    bands = ("#ff8a1a", "#ffb02e", 0.78), ("#ffd23c", "#fff3a8", 1.0), ("#1fb6d8", "#7ff0ff", 0.84)
    stars = (_shooting_star(0.215, 2.15, bands, True), 0.1, -0.06), (_shooting_star(0.09, 2.4, bands[:2]), 0.24, 0.24), (_shooting_star(0.09, 2.3, bands[1:]), -0.2, -0.26)
    return _fit(Clay().put(lay(Clay(), *stars), pitch=-28))


# ---- candle_corn_dogs
def _corn_candle(h=0.25, r=0.056, seed=0):
    """A corn cob on its end, dipped in batter that runs down it like wax, and burning."""
    n, rnd = fewer(48), random.Random(seed)
    a = np.arange(n) * TAU / n
    low = 0.66 * h + 0.012 * np.sin(3 * a)
    for way, deep, wide in ((-92, 0.46, 13), (-48, 0.24, 11), (-138, 0.3, 12), (-8, 0.4, 13), (40, 0.25, 12), (90, 0.42, 14), (140, 0.28, 12), (185, 0.36, 12)):
        low = low - deep * rnd.uniform(0.85, 1.15) * h * np.exp(-(((np.degrees(a) - way - rnd.uniform(-6, 6) + 180) % 360 - 180) / wide) ** 4)
    c, rows = Clay().lathe([(0, 0), (r * 0.86, 0), (r * 0.88, h * 0.8)], ["#d99a1c", "#e8a81c"], fewer(14)), max(3, round(h * 0.74 / (r * 0.5)))
    for i in range(rows):
        for k in range(10):
            b = TAU * (k + 0.5 * (i % 2)) / 10
            if h * 0.74 * i / rows < low[round(b / TAU * n) % n]:  # the others are under the batter
                c.ball((r * 0.85 * math.cos(b), h * 0.74 * (i + 0.5) / rows, r * 0.85 * math.sin(b)), (r * 0.29, h * 0.4 / rows, r * 0.29), ("#ffe23a", "#ffd21c", "#ffda2a")[(i + 2 * k) % 3], 1, box=0.8, yaw=-math.degrees(b), gloss=0.9)
    ring = lambda q, y: np.stack([r * q * np.cos(a), np.zeros(n) + y, r * q * np.sin(a)], 1)
    rows = [ring(1.0, low), ring(1.24, low + 0.008), ring(1.27, low + 0.022), ring(1.14, low * 0.6 + 0.4 * h * 0.88), ring(1.13, h * 0.94), ring(1.06, h * 1.0), ring(0.88, h * 1.01), ring(0.8, h * 0.985)]
    c.grid(np.stack(rows, 1), np.tile([rgb(q) for q in ("#a04e12", "#c06a1e", "#d98a2c", "#dd9230", "#e8a038", "#f3b24a", "#f3b24a")], (n, 1, 1)), 0.8, wrap_u=True)
    c.lathe([(r * 0.82, h * 0.99), (r * 0.5, h * 0.98), (0, h * 0.985)], [lights.GOLD[1], lights.GOLD[2]], fewer(16), gloss=GLOW)
    c.tube([(0, h * 0.97, 0), (0, h * 1.02 + r * 0.35, 0)], r * 0.09, "#4a3222", 5)
    c = lights.lit(c, (0, h + r * 1.9, -r * 0.8), r * 4.4, "#ffb92e")
    return c.put(lights.flame(0.15, 0.043, seed), (0, h + r * 0.05, 0))


def _corn_husk(n=7, length=0.17, wide=0.085, seed=0):
    """The green leaves of a corn cob, peeled down: they lie round its foot."""
    c, rnd = Clay(), random.Random(seed)
    for i in range(n):
        c.leaf((0, 0.004 + 0.004 * (i % 2), 0), length * rnd.uniform(0.85, 1.1), wide, ("#6fae3a", "#8cc653", "#5a9a30")[i % 3], "#d5eda6", yaw=360 * i / n + rnd.uniform(-10, 10), pitch=-10, curl=0.3, n=4 if clay.LOD else 8)
    return c


def candle_corn_dogs():
    c, back = Clay(), 24
    for (x, z), h, r, s in (((-0.165, -0.02), 0.19, 0.058, 1), ((0.0, 0.05), 0.25, 0.062, 2), ((0.165, -0.03), 0.15, 0.058, 4)):
        c.put(Clay().put(_corn_candle(h, r, s), pitch=back), (x, 0.012, z))
    for (x, z), s in (((-0.19, -0.03), 1), ((0.0, -0.02), 2), ((0.19, -0.03), 3)):
        c.put(_corn_husk(6, 0.15, 0.08, s), (x, 0, z), yaw=30 * s)
    return _fit(c)


# ---- lantern_puffs
def _cheese_puff_lantern(r=0.08, ribs=8):
    """A round puff of choux dough with ribs that hangs from its top, y = 0: molten cheese shines out of its slits and drips from it as a tassel."""
    k, m, h = 5, fewer(12), 0.9 * r
    t, a = np.linspace(-0.985, 0.985, m + 1), (np.arange(ribs * k) - 1) * TAU / (ribs * k)
    a = a + TAU / (ribs * k) * np.array([(0.25, -0.25, -0.3, 0, 0.3)[j % k] for j in range(ribs * k)])
    puff = lambda j: (0.9, 0.9, 1.03, 1.06, 1.03)[j % k]
    pts = np.array([[(r * (1 - abs(w) ** 2.3) ** 0.5 * puff(j) * math.cos(b), h * w - h, r * (1 - abs(w) ** 2.3) ** 0.5 * puff(j) * math.sin(b)) for w in t] for j, b in enumerate(a)])

    def tone(j, i):
        w = abs(t[i] + t[i + 1]) / 2
        if j % k in (0, 1, k - 1) and w < (0.86, 0.72, 0, 0, 0.72)[j % k]:
            return lights.GOLD[2] if w < 0.42 and j % k == 0 else lights.GOLD[1] if w < 0.5 else lights.GOLD[0]
        return "#6b300c" if w > 0.86 else "#85400f" if w > 0.68 else ("#b9641c", "#a04e12")[j % 2]
    c = _shining_colours(Clay().grid(pts, [rgb(tone(j, i)) for j in range(len(a)) for i in range(m)], 0.55, wrap_u=True), *lights.GOLD)
    for y in (-0.01 * r, -2 * h + 0.01 * r):
        c.lathe([(r * 0.42, y - r * 0.1), (r * 0.44, y + r * 0.0), (r * 0.34, y + r * 0.09), (0, y + r * 0.09)], ["#c41f18", "#e3261c", "#f04a34"], fewer(14), gloss=0.8)
    for x, ln in ((-0.17, 0.5), (0.0, 0.72), (0.17, 0.54)):
        c.tube([(x * r, -2 * h, 0), (x * r * 1.2, -2 * h - ln * r * 0.6, 0), (x * r * 1.3, -2 * h - ln * r, 0)], [r * 0.085, r * 0.07, r * 0.105], lights.GOLD[1], 6, GLOW)
    return c


def lantern_puffs():
    """A garland: five lanterns on a cord of chives with a loop at each end."""
    c = Clay()
    for x, z, r, up in ((-0.3, 0.21, 0.104, 0), (0.3, 0.21, 0.104, 0), (-0.168, 0.05, 0.117, 0.02), (0.168, 0.05, 0.117, 0.02), (0.0, -0.02, 0.135, 0.05)):
        c.put(_cheese_puff_lantern(r), (x, 0.06 + up, z), pitch=64)
    loop = [(0.345 + 0.026 * math.cos(b), 0.3 + 0.026 * math.sin(b)) for b in np.linspace(-2.2, 3.6, 9)]
    half = [(0.0, -0.002), (0.08, 0.012), (0.168, 0.066), (0.24, 0.135), (0.3, 0.23)] + loop
    rope = curve([(-x, z) for x, z in half[:0:-1]] + half, fewer(70))
    c.tube([(x, 0.085 + 0.05 * math.exp(-(x / 0.1) ** 2), z) for x, z in rope], 0.0095, "#3f9a3b", 6, 0.5)
    return _fit(Clay().put(c, pitch=-10))


def bonfire_basket():
    """A fire basket: thick pieces of potato as the logs in an iron cage, out of it flames cut from carrots."""
    c = Clay()
    for i, (x, y, r) in enumerate(((-0.063, 0.205, 0.06), (0.063, 0.2, 0.056), (0.0, 0.31, 0.066), (-0.126, 0.31, 0.056), (0.128, 0.305, 0.058))):
        c.put(_potato_log(r, i), (x, y, -0.05 - 0.1 * y - 0.01 * (i % 2)))
    c = lights.lit(c.put(_iron_fire_basket()), (0, 0.5, -0.16), 0.34, lights.FIRE[1])
    c.lathe([(0.105, 0.14), (0.135, 0.2), (0.155, 0.29), (0.165, 0.38)], ["#c93a0a", "#e2540c", lights.FIRE[0]], fewer(20), gloss=GLOW, squash=0.35)
    c.put(_flame_of(0.36, 0.36, ((-0.3, -0.25, 0.62, 0.5), (0.3, 0.2, 0.72, 0.5), (0.0, 0.08, 1.0, 0.74)), tones=(["#f4680f", "#f4680f", "#dc4f08"] * 5, "#ff9a1f", "#ffcf3a", "#fff6a8")), (0, 0.365, 0.03))
    return _fit(_seen_lower(c, 20, 0.5), high=TALL)


# ---- planet_rings
def _banded_planet(r):
    """A ball of chicken in crisp batter with wavy bands of darker and paler gold; its side that looks at the sun, up on the left, shines. Its middle is the origin."""
    tones = ("#a04e12", "#c97426", "#eda63a", "#b9641c", "#dd9230", "#f3b24a", "#b9641c", "#e59a30", "#c97426", "#a85616")
    n, edges = fewer(36), np.array([-1, -0.78, -0.6, -0.4, -0.24, -0.02, 0.2, 0.38, 0.6, 0.8, 1])
    a, y = np.arange(n) * TAU / n, np.sort(np.concatenate([edges, (edges[1:] + edges[:-1]) / 2]))
    up = lambda q, b: np.clip(q + 0.035 * (1 - q * q) * math.sin(3 * b + 5 * q), -1, 1)
    pts = [[(r * math.sqrt(1 - up(q, b) ** 2) * math.cos(b), r * up(q, b), r * math.sqrt(1 - up(q, b) ** 2) * math.sin(b)) for q in y] for b in a]
    c, rnd = Clay().grid(pts, np.tile([rgb(q) for q in np.repeat(tones, 2)], (n, 1, 1)), 0.4, wrap_u=True), random.Random(4)
    ways = [np.array([rnd.gauss(0, 1) for _ in range(3)]) for _ in range(70)]
    return c.put(_fry_crumbs([(w / np.linalg.norm(w) * r, w) for w in ways], 0.0125, 2))


def _sunlit(r):
    """The side of a ball round the origin that looks at the sun, up on the left: it shines."""
    q = [math.radians(b) for b in (52, 44, 36, 29, 22, 11, 0)]
    return Clay().put(Clay().lathe([(1.012 * r * math.sin(b), 1.012 * r * math.cos(b)) for b in q], [lights.FIRE[1], lights.FIRE[1], lights.GOLD[1], lights.GOLD[1], lights.GOLD[2], lights.GOLD[2]], fewer(32), gloss=GLOW), pitch=38, roll=48)


def _night_side(c, share=0.5):
    """The same model, darker where it looks away from the sun."""
    p, n, col, g = c.arrays()
    k = (np.round(np.clip(0.3 - n.mean(1) @ np.array((-0.66, 0.6, 0.45)), 0, 1) * 3) / 3 * share * (g < GLOW))[:, None]
    out = Clay()
    out.p, out.n, out.c, out.g = [p], [n], [col * (1 - k) + rgb("#5a2210") * k], [g]
    return out


def planet_rings():
    """Saturn with two onion rings round it, a moon and stars."""
    r, rings, tilt = 0.166, Clay(), dict(pitch=20, roll=17)
    for r0, r1 in ((0.202, 0.242), (0.26, 0.326)):
        w, m, a = (r1 - r0) / 2, (r0 + r1) / 2, np.linspace(0, TAU, fewer(60))
        rings.put(Clay().tube([(m * math.cos(b), 0, m * math.sin(b)) for b in a], w, [("#eda63a", "#f3b24a", "#e59a30")[i % 3] for i in range(len(a))], fewer(10), 0.45, cap=False), scale=(1, 0.4, 1))
        rings.lathe([(r0 + 0.004, -0.009), (r0 - 0.009, 0.0), (r0 + 0.002, 0.009), (r0 + 0.012, 0.0125)], ["#fff2fb", "#b678c4", "#fff2fb"], fewer(48), gloss=0.5)
    c = _night_side(Clay().put(_banded_planet(r), **tilt)).put(_sunlit(r)).put(rings, **tilt)
    c = lights.lit(Clay().put(c, (0, 0.18, 0)), (-0.13, 0.31, 0.06), 0.2, lights.GOLD[1])
    c.put(_night_side(Clay().ball((0, 0, 0), 0.044, "#c97426", 3, gloss=0.4)).put(_sunlit(0.044)), (-0.235, 0.044, -0.215))
    for x, z, size in ((0.24, -0.215, 0.055), (-0.245, 0.215, 0.05), (0.09, -0.3, 0.03)):
        c.put(lights.star(size, size * 0.3, arms=4, slim=0.34), (x, 0.03, z), pitch=-24)
    return _fit(c)


# ==== 6 drinks: the glass is always the same, so what shines in it and what rises out of it tell one from the other

def _held_up(m, spin=0, lean=60, turn=0, scale=1.0):
    """What lies on y = 0, stood up so that its top looks to the chef. spin turns it like the hand of a clock, lean: how steep it stands, turn: how far it looks to the side."""
    return Clay().put(Clay().put(m, yaw=spin), pitch=-lean, yaw=turn, scale=scale)


def _lamp_ball(r=0.1, tones=lights.VIOLET, cuts=(0.42, 0.78), n=30):
    """A shining ball round the origin whose rings of light look to the camera, the last tone in the middle. cuts: how far each tone reaches from there, the last one first, as a share of r."""
    ends = [15, *[math.degrees(math.acos(k)) for k in cuts[::-1]], 90]
    up, cols = [-90, -50, -15, 15], [tones[0]] * 3
    for a, b, tone in zip(ends, ends[1:], tones):
        up += [(a + b) / 2, b]
        cols += [tone] * 2
    return Clay().put(Clay().lathe([(r * math.cos(math.radians(a)), r * math.sin(math.radians(a))) for a in up], cols, fewer(n), gloss=GLOW), pitch=-42)


def _seen_spot(r, u, v):
    """The place on a ball round the origin that the camera sees u to the right of its middle and v above it, both as a share of r."""
    w = math.sqrt(max(0.0, 1 - u * u - v * v))
    return np.array((u, 0.669 * v + 0.743 * w, 0.743 * v - 0.669 * w)) * r


def _light_drop(r=0.03, tones=lights.GOLD, h=0.006, tall=1.0, n=24, cuts=(0.42, 0.74)):
    """A flat drop of light lying on y = 0, its heart in the middle. tall: longer along z."""
    c = Clay().lathe([(r, 0), (r * 0.97, h * 0.7), (r * cuts[1], h), (r * cuts[0], h * 1.15), (0, h * 1.2)], [tones[0], tones[0], tones[1], tones[2]], fewer(n), gloss=GLOW)
    return Clay().put(c, scale=(1, 1, tall))


def _rim_spot(turn, y=0.345, out=0.142):
    """A place on the rim of the glass. turn: degrees, 0 is the front, 90 the right."""
    return out * math.sin(math.radians(turn)), y, -out * math.cos(math.radians(turn))


def _airy(c, up=0.6):
    """Foam, cream, wax: light comes through it from above, so that its lower sides are not grey."""
    for i, n in enumerate(c.n):
        n = n + (0, up, 0)
        c.n[i] = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    return c


def _raspberry(r=0.036):
    """A raspberry, its tip up."""
    c = Clay().ball((0, r * 0.8, 0), (r * 0.8, r * 0.85, r * 0.8), "#a80f3a", 1, gloss=0.4)
    for k, (y, q, n) in enumerate(((0.36, 0.7, 7), (0.86, 0.72, 8), (1.3, 0.5, 6), (1.6, 0.17, 3))):
        for i in range(n):
            a = (i + 0.5 * k) * TAU / n
            c.ball((r * q * math.cos(a), r * y, r * q * math.sin(a)), r * 0.35, ("#e0245a", "#f2487a")[i % 2], 1, gloss=0.8)
    return c


_plump_grape = lambda r=0.031, colour="#7a2f9e": Clay().ball((0, r * 0.85, 0), r, colour, 2, gloss=1.0)


def _half_peach(r=0.07, h=0.024, leaf=True):
    """Half a peach lying on y = 0, its cut up, the stone in it; its cleft and a leaf away from the chef."""
    way = lambda a, q, y: (q * (1 - 0.14 * math.exp(-(((a - math.pi / 2) / 0.3) ** 2))), y)
    c = Clay().lathe([(0, -h), (r * 0.72, -h * 0.8), (r, 0.0), (r * 0.98, h * 0.7), (r * 0.9, h), (r * 0.5, h * 0.98), (r * 0.32, h * 0.92), (0, h * 0.9)],
                     ["#f2604a", "#f2604a", "#f2604a", "#ff8a62", "#ffc45c", "#f7703a", "#d8382e"], fewer(32), gloss=0.5, wobble=way)
    c.ball((0, h * 0.95, -r * 0.03), (r * 0.25, r * 0.2, r * 0.33), "#8a4a26", 2, 0.07, 3, gloss=0.3)
    return c.leaf((0, 0.0, r * 0.84), r * 0.95, r * 0.55, "#5cb83c", yaw=48, curl=0.15) if leaf else c


def _milk_cloud(r=0.12, h=0.05, puffs=6, size=0.05, colour="#ffffff", seed=0, turn=0.3):
    """A cloud of foam lying on y = 0: a lumpy hill, puffs round it."""
    c, rnd = Clay().ball((0, 0, 0), (r, h, r), colour, 3, 0.1, seed, gloss=0.35), random.Random(seed)
    for i in range(puffs):
        a, q = turn + i * TAU / puffs, size * rnd.uniform(0.85, 1.12)
        c.ball((r * 0.8 * math.cos(a), h * 0.3, r * 0.8 * math.sin(a)), (q, q * 0.92, q), colour, 3 - clay.LOD, gloss=0.35)
    return c


def _lava_blob(r=0.05, tall=1.2, waist=0.0, tones=("#cf0f49", "#ff3d76", "#ff93b4")):
    """A blob of hot wax for the side of the lamp, with a glint. waist: it is about to part into an upper and a lower one."""
    way = lambda a, q, y: (q * (1 - waist * (0.5 + 0.5 * math.cos(2 * a)) ** 2 + 0.05 * math.sin(a) + 0.03 * math.sin(3 * a + 20 * r)), y)
    c = Clay().lathe([(r, 0), (r * 0.97, 0.005), (r * 0.84, 0.0075), (r * 0.5, 0.0085), (0, 0.009)], [tones[0], tones[0], tones[1], tones[2]], fewer(26), gloss=GLOW, wobble=way)
    return Clay().put(c, scale=(1, 1, tall)).ball((-r * 0.36, 0.0105, r * tall * 0.5), (r * 0.17, 0.002, r * 0.1), "#fff0f5", 1, gloss=GLOW)


def _undistorted(m, turn):
    """What lies flat on y = 0, for _drink_seen(): drawn so that it keeps its shape for the chef, who looks down on the glass, `turn` degrees to its side."""
    b = math.radians((turn + 90) % 180 - 90)
    out = Clay()
    for p, n, col, g in zip(m.p, m.n, m.c, m.g):
        x, y, z = np.moveaxis(p, -1, 0)
        out.p.append(np.stack([x / math.cos(b), y, z / 0.669 - 1.11 * math.sin(b) * x / math.cos(b)], -1)); out.n.append(n); out.c.append(col); out.g.append(g)
    return out


def _ice_cube_in_drink(size=0.032):
    """An ice cube seen in a drink, flat: three faces between bright edges."""
    at = lambda k: np.array((0, 0, 0)) if k is None else np.array((math.cos(math.radians(k)), 0, math.sin(math.radians(k)))) * size
    c = Clay()
    for ends, colour, h, share in (((90, 30, -30, -90, -150, 150), "#ffffff", 0.003, 1.0), ((90, 30, None, 150), "#eefaff", 0.005, 0.84), ((150, None, -90, -150), "#bfe6f7", 0.005, 0.84), ((30, -30, -90, None), "#92cbe8", 0.005, 0.84)):
        p = np.array([at(k) for k in ends])
        m = p.mean(0) + (0, h, 0)
        p = m + (p - p.mean(0)) * share
        c.add([(m, a, b) for a, b in zip(p, np.roll(p, -1, 0))], [[(0, 1, 0)] * 3] * len(p), colour, 0.6)
    return c


# -- the lava lamp
def _bent_back(c, y0, share):
    """What stands higher than y0 leans away from the chef, who sees it longer then. share: how far, for each metre up."""
    out = Clay()
    for p, n, col, g in zip(c.p, c.n, c.c, c.g):
        up = np.maximum(p[..., 1] - y0, 0)
        off, slope = share * up ** 2 / (up + 0.05), share * up * (up + 0.1) / (up + 0.05) ** 2
        out.p.append(p + off[..., None] * (0, 0, 1)); out.n.append(_unit(n - (slope * n[..., 2])[..., None] * (0, 1, 0))); out.c.append(col); out.g.append(g)
    return out


# -- the northern lights
def _ribbon_of_light(way, wide, tones, deep=0.02, rows=18):
    """A ribbon of northern lights: it stands on a wide, curved foot, its middle pale and its edges dark, and ends in a soft point. way: its middle line (x, y, z) from below, wide: half its width at the foot, deep: how far the foot curves; tones: from its foot to its tip."""
    rows, c = fewer(rows), Clay()
    u, pale = np.array((-1, -0.8, -0.6, -0.4, -0.15, 0.1, 0.4, 0.72, 1)), (-0.9, 0.05, 0.05, 0.5, 0.5, 0.05, 0.05, -0.9)
    p, t = curve(way, rows + 1), np.linspace(0, 1, rows + 1)
    out = np.array((0, 0.743, -0.669))
    side = _unit(np.cross(out, _unit(np.gradient(p, axis=0))))
    half = wide * np.maximum(1 - t ** 1.8, 0.0) ** 0.9 + 0.0008
    pts = p[None] + side[None] * (half[None, :, None] * u[:, None, None]) + np.array((0, 0, 1.0)) * (deep * half[None, :] / wide * np.sin(2.6 * u + 0.4)[:, None])[..., None]
    grade = [mix(tones[0], tones[1], v / 0.4) if v < 0.4 else mix(tones[1], tones[2], (v - 0.4) / 0.6) for v in np.floor(6 * t[:-1]) / 5]
    cells = np.array([[mix(tone, "#ffffff", k) if k > 0 else mix(tone, tones[2], -k) for tone in grade] for k in pale])
    for s in (1, -1):
        c.grid(pts + out * 0.001 * s, cells, GLOW, normals=np.tile(out * s, (*pts.shape[:2], 1)))
    return c


# -- the jar with fireflies
_FIREFLY_GLOW = "#ffd21a", "#fff24a", "#ffffff"


def _firefly_wings(r):
    """Four small wings for a dot of light round the origin, in the x-y plane, spread to both sides."""
    c = Clay()
    wing = Clay().lathe([(0, -0.1), (1, 0), (0.6, 0.1), (0, 0.12)], ["#9fd6fb", "#9fd6fb", "#f4fcff"], fewer(16), gloss=GLOW)
    for k in (-1, 1):
        for lean, long in ((58, 0.58), (100, 0.42)):
            a = math.radians(lean)
            c.put(Clay().put(wing, pitch=-90, scale=(0.56 * long * r, r, long * r)), (k * r * (0.78 + long) * math.sin(a), r * (0.78 + long) * math.cos(a), 0.05 * r), roll=-k * lean)
    return c


def _winged_light(r=0.046):
    """A firefly as one sees it at night, round the origin: a ball of light with small wings."""
    return _lamp_ball(r, _FIREFLY_GLOW, (0.46, 0.8), 26).put(_firefly_wings(r), pitch=42)


def _winged_light_in_juice(r=0.044):
    """The same, flat on y = 0, and the juice that it lights up."""
    c = Clay()
    for k, q, colour in ((0, 1.46, "#b6ea58"), (1, 1.22, "#d4f56a")):
        c.lathe([(r * q * s, 0.001 + 0.0005 * k) for s in (1, 0.75, 0.5, 0.25, 0)], colour, fewer(26), gloss=GLOW)
    c.put(Clay().put(_firefly_wings(r), pitch=90), (0, 0.003, 0), scale=(1, 0.3, 1))
    return c.put(_light_drop(r, _FIREFLY_GLOW, 0.007, n=24, cuts=(0.46, 0.8)), (0, 0.003, 0))


# -- the crystal ball
def _crystal_with_star(r=0.15):
    """A ball of glass round the origin: violet mist winds round the one star in it, a window is mirrored on the left. Its edge doesn't shine."""
    edge = "#34189c"
    c = _lamp_ball(r, (edge, "#5527cf", "#7a45f2", "#9d6cff"), (0.4, 0.66, 0.87), 40)
    for col, gloss in zip(c.c, c.g):
        gloss[(col == rgb(edge)).all(1)] = 1.0
    q = np.linspace(0, 1, fewer(30))
    for base in (0.4, 0.4 + math.pi):
        way = [_seen_spot(r * 1.004, (0.38 + 0.28 * k) * math.cos(base + 2.9 * k), (0.38 + 0.28 * k) * math.sin(base + 2.9 * k)) for k in q]
        c.tube(way, [r * 0.1 * math.sin(math.pi * (0.06 + 0.94 * k)) ** 0.7 + 0.0008 for k in q], "#d9b8ff", 6, GLOW)
    c.put(lights.star(r * 0.42, r * 0.12, ("#ffb81c", "#ffe14a", "#fffbe0")), _seen_spot(r * 1.0, 0, 0), pitch=-42)
    glint = [_seen_spot(r * 1.006, 0.82 * math.cos(b), 0.82 * math.sin(b)) for b in np.linspace(2.0, 2.85, 9)]
    return c.tube(glint, [0.002, 0.009, 0.012, 0.013, 0.013, 0.013, 0.012, 0.009, 0.002], "#ffffff", 6, GLOW)


def _golden_claws(r, y, foot=0.336, k=4):
    """A stand on the rim of the glass: a ring and k claws that hold a ball of the radius r whose middle is at the height y. None is right in front."""
    gold = "#d07f0c", "#f9ab1a", "#ffd447"
    c = Clay().lathe([(0.126, foot - 0.022), (0.146, foot - 0.026), (0.159, foot - 0.012), (0.16, foot + 0.004), (0.15, foot + 0.018), (0.126, foot + 0.022)], [gold[0], gold[0], gold[1], gold[2], gold[1]], fewer(44), gloss=1.0)
    n, m = fewer(30) * k, fewer(9)
    a, v = np.arange(n) * TAU / n, np.linspace(0, 1, m + 1)
    claw = (0.5 - 0.5 * np.cos(k * a)) ** 7  # 1 along the back of a claw, 0 between two
    up = np.radians(-42 + (6 + 60 * claw)[:, None] * v)
    q = r + 0.002 + 0.02 * claw[:, None] ** 0.6 * (1 - v ** 1.5) + 0.004 * (1 - v)
    pts = np.stack([q * np.cos(up) * np.sin(a)[:, None], y + q * np.sin(up), -q * np.cos(up) * np.cos(a)[:, None]], 2)
    tones = [gold[2] if b > 0.72 else gold[1] if b > 0.12 else gold[0] for b in (claw + np.roll(claw, -1)) / 2]
    return _airy(c.grid(pts, [rgb(tone) for tone in tones for _ in range(m)], 1.0, wrap_u=True), 0.6)


# -- the dragon
def _peach_wing(size=0.2, h=0.02):
    """A slice of peach cut as a wing, lying on y = 0, its root at the origin, spread to the upper right: red where the stone was, its skin round it."""
    tips = [(0.0, -0.12), (0.5, -0.16), (1.0, 0.2), (1.06, 0.92), (0.3, 0.8), (-0.06, 0.25)]
    line = []
    for i, (a, b) in enumerate(zip(tips, tips[1:] + tips[:1])):
        a, b = np.array(a), np.array(b)
        for t in np.linspace(0, 1, fewer(8), endpoint=False):
            bow = math.sin(math.pi * t) * (0.12 if i in (1, 2) else -0.07 if i in (3, 4) else 0.02)
            line.append(((a + (b - a) * t) * (1 - bow)) * size)
    n = lambda *tones: np.tile([rgb(q) for q in tones], (len(line), 1, 1))
    c = _dough_rows(line, (0, 0), [(1, 0), (0.02, 0), (-0.03, h * 0.5), (0.03, h), (0.1, h * 1.05), (0.55, h * 1.05), (0.8, h), (1, h * 0.9)], n("#ffb04a", "#e8402e", "#ff6a44", "#ffb04a", "#ffc95e", "#ff9a46", "#e0342a"), 0.05)
    for x, z in tips[1:4]:
        c.tube([(x * size * k, h * 1.02, z * size * k) for k in (0.12, 0.5, 0.86)], [0.009, 0.006, 0.0015], "#f2603c", fewer(6), 0.5)
    return c


def _dragon_of_raspberry():
    """The head of a little dragon round the origin, looking to the chef."""
    red, light, cream, c = "#e3203c", "#f7485a", ("#ffcf8a", "#ffe9bf"), Clay()
    c.ball((0, 0, 0), (0.094, 0.084, 0.084), red, 3, gloss=0.8)
    c.ball((0, -0.026, -0.076), (0.062, 0.038, 0.052), light, 3, gloss=0.8)
    c.ball((0, -0.056, -0.062), (0.052, 0.022, 0.05), cream[0], 2, gloss=0.5)
    for k in (-1, 1):
        c.ball((k * 0.026, 0.002, -0.112), (0.011, 0.009, 0.01), "#7d0f24", 1)
        c.tube(curve([(k * 0.044, 0.062, 0.012), (k * 0.064, 0.094, 0.026), (k * 0.07, 0.124, 0.05), (k * 0.058, 0.146, 0.082)], 9), np.linspace(0.022, 0.003, 9), [cream[0], cream[1]] * 4 + [cream[1]], 9, 0.5)
        c.leaf((k * 0.08, 0.012, 0.014), 0.085, 0.05, "#c4163a", light, yaw=k * 74, pitch=-24, curl=0.05, n=5)
    for i, (y, z, h) in enumerate(((0.082, -0.022, 0.034), (0.09, 0.016, 0.042), (0.078, 0.052, 0.036))):
        c.tube([(0, y - 0.012, z), (0, y + h, z + h * 0.7)], [0.015, 0.0015], "#ffb04a", 6, 0.5)
    return c


def lava_lamp():
    c = glass("#ff8a1c", foam="#ffb45a", layers=[(0.45, "#ffbe32"), (0.7, "#ffa026")], straw=None)
    c.put(_drink_band("#ffa026", _drink_waves(0.143, 0.01, 4), lambda a: 0.16)).put(_drink_band("#ff8a1c", _drink_waves(0.228, 0.01, 4, 2), lambda a: 0.245))
    if not food.DISHES:
        _drink_seen(c, *[(_lava_blob(*blob), turn, y) for blob, turn, y in (((0.05, 1.2), -16, 0.2), ((0.036, 1.3), 20, 0.12), ((0.05, 1.2), 180, 0.19))])
        _drink_shine(c)
        return _drink_top(c, *[(_raspberry(0.034), x, z) for x, z in ((-0.05, -0.04), (0.02, 0.06))], (orange(0.05, 0.012), 0.04, -0.03, 0, 0.01), (ice(1, 0, 3, 0.028), -0.05, 0.05, 20))
    pool = lambda a: 0.135 + 0.045 * max(0.0, math.cos(a + 0.12)) ** 14 + 0.04 * max(0.0, -math.cos(a)) ** 14 + 0.008 * math.sin(3 * a)  # the wax gathers at the bottom and wells up
    for tone, less in (("#cf0f49", 0.0), ("#ff3d76", 0.011)):
        c.put(lights.glow(_drink_band(tone, lambda a: 0.1, lambda a, less=less: pool(a) - less, 96, out=1.014 + less / 5)))
    _drink_shine(c)
    y, r = (0.246, 0.262, 0.30, 0.34, 0.38, 0.42, 0.46, 0.50, 0.53), (0.12, 0.1295, 0.139, 0.1445, 0.139, 0.125, 0.106, 0.083, 0.064)
    c.lathe(list(zip(r, y)), ["#ff8a1c", "#ff8a1c", "#ff8a1c", "#ff841a", "#ff7e18", "#ff7816", "#ff7014", "#ff6812"], fewer(36), gloss=0.9)
    skin = lambda q: np.where(q < 0.262, _drink_wall(q) * 1.014, np.interp(q, y, r) * 1.01)
    _drink_seen(c, *[(_lava_blob(*blob), turn, up) for blob, turn, up in (((0.046, 1.3, 0.12), 12, 0.262), ((0.054, 1.2), -13, 0.36), ((0.034, 1.2), 15, 0.435), ((0.019, 1.15), -9, 0.492), ((0.05, 1.2), 170, 0.27), ((0.045, 1.3), 192, 0.39))], wall=skin)
    steel = "#2a3563", "#42579a", "#8fa4e4"
    c.lathe([(0.066, 0.518), (0.077, 0.523), (0.075, 0.535), (0.055, 0.555), (0.034, 0.572), (0.016, 0.579), (0, 0.58)], [steel[0], steel[2], steel[1], steel[1], steel[1], steel[2]], fewer(30), gloss=1.0)
    c = _bent_back(c, 0.31, 0.5)
    c.lathe([(0.138, 0), (0.145, 0.008), (0.14, 0.02), (0.109, 0.105), (0.115, 0.113), (0.11, 0.122), (0.1, 0.122)], [steel[0], steel[2], steel[1], steel[2], steel[2], steel[0]], fewer(34), gloss=1.0)
    c.put(_raspberry(0.042), (-0.175, 0, 0.0)).put(_raspberry(0.044), (-0.14, 0, -0.09))
    c.put(ice(1, 0, 3, 0.032), (0.105, 0, -0.14), yaw=20)
    return c.put(_held_up(_two_faced(orange(0.085, 0.012)), lean=62, turn=-14), (0.18, 0.078, -0.03))


def _banana_moon(r=0.135, fat=0.044):
    """A peeled banana bent like the crescent moon, asleep. It lies on y = 0, its hollow side to the right."""
    n, m = fewer(30), 12
    a, b = np.linspace(-1, 1, n + 1), np.linspace(0, TAU, m + 1)
    pts, nor = np.zeros((m + 1, n + 1, 3)), np.zeros((m + 1, n + 1, 3))
    for i, q in enumerate(a):
        t, w = q * math.radians(122), fat * math.cos(q * 1.42) ** 0.75
        out = np.array((-math.cos(t), 0, math.sin(t)))
        for j, k in enumerate(b):
            nor[j, i] = out * math.cos(k) + np.array((0, 1, 0)) * math.sin(k)
            pts[j, i] = out * (r - w) + nor[j, i] * w + (0, fat, 0)
    tone = lambda k: lights.GOLD[2] if math.sin(k) > 0.75 else lights.GOLD[1] if math.sin(k) > 0.1 else lights.GOLD[0]
    c = Clay().grid(pts, np.array([[rgb(tone((b[j] + b[j + 1]) / 2))] * n for j in range(m)]), GLOW, normals=nor)
    for s, colour in ((-1, "#6b4a1c"), (1, "#8a7a2a")):
        t = s * math.radians(122)
        at, way = np.array((-math.cos(t) * (r - 0.008), fat, math.sin(t) * (r - 0.008))), np.array((math.sin(t), 0, math.cos(t))) * s
        c.tube([at - way * 0.006, at + way * (0.012 if s < 0 else 0.03)], [0.012, 0.008], colour, 7, 0.4)
    for x in (-0.026, 0.02):  # its closed eyes and its smile
        c.put(smile(0.03, "#7a3f12", 0.0034), (-r + fat + x, fat * 1.93, 0.02))
    return c.put(smile(0.024, "#b0401c", 0.0034), (-r + fat - 0.002, fat * 1.93, -0.022))


def moonlight_shake():
    c = glass("#ffe07a", foam="#fffaf0", layers=[(0.3, "#ffcf4a")], straw=None)
    c.put(_drink_band("#fffaf0", _drink_waves(0.25, 0.014, 6), lambda a: 0.3))
    _drink_shine(c)
    coin = Clay().put(banana(0.042, 0.018), pitch=-28)
    if not food.DISHES:
        return _drink_top(c, (_milk_cloud(0.1, 0.045, 6, 0.04), 0, 0), (_banana_moon(0.078, 0.025), -0.012, 0.026, -20, 0.062), (coin, 0.02, -0.074, 0, 0.045), (ice(1, 0, 3, 0.028), 0.075, -0.03, 20, 0.03))
    sleeve = lambda y: _drink_wall(y) * 1.03 + 0.006
    c.lathe([(sleeve(0.05), 0.05), (sleeve(0.05) + 0.004, 0.053), (sleeve(0.13) + 0.004, 0.13), (sleeve(0.23) + 0.004, 0.23), (sleeve(0.23), 0.234)], ["#ffc83c", "#1c2874", "#2b3f9a", "#ffc83c"], fewer(40), gloss=0.5)
    _drink_seen(c, (lights.star(0.044, 0.004), -24, 0.115), (lights.star(0.031, 0.004), 14, 0.175), (lights.star(0.026, 0.004), 24, 0.09), *[(lights.star(0.034, 0.004), a, 0.13) for a in (85, 135, 180, 225, 270)], wall=lambda y: sleeve(y) + 0.004)
    c.put(lights.lit(_airy(_milk_cloud(0.128, 0.07, 7, 0.055, "#ffffff", 4, 0.5)), (0.0, 0.16, 0.0), 0.2, "#fff0a0"), (0, 0.325, 0))
    c.put(_held_up(_banana_moon(0.132), spin=-20, lean=60), (-0.012, 0.44, 0.0))
    for x, y, z, r in ((0.09, 0.47, 0.03, 0.042), (0.15, 0.4, 0.02, 0.03)):
        c.put(_held_up(lights.star(r, 0.012), spin=12), (x, y, z))
    return c.put(coin, (0.075, 0.372, -0.115)).put(ice(1, 0, 3, 0.027), (-0.1, 0.355, -0.1), yaw=20)


def aurora_smoothie():
    c = glass("#2d2086", foam="#6ae08c", layers=[(0.26, "#3fa83c")], straw=None)
    c.put(_drink_band("#2d2086", _drink_waves(0.074, 0.014, 4), lambda a: 0.1))
    edge = _drink_waves(0.235, 0.016, 3, 0.6)
    for s0, s1, colour, gloss in ((0.0, 0.012, "#f2ffd0", GLOW), (0.011, 0.034, "#8dff78", GLOW), (0.032, 0.07, "#3fd88a", 0.8)):
        c.put(_drink_band(colour, lambda a, s=s0: edge(a) + s, lambda a, s=s1: edge(a) + s, 60, gloss=gloss, out=1.014))
    _drink_seen(c, *[(_undistorted(lights.star(r, 0.003, ("#dfe8ff", "#ffffff", "#ffffff"), 4, 0.34), turn), turn, y) for r, turn, y in ((0.03, 22, 0.16), (0.022, -4, 0.13), (0.028, 160, 0.14), (0.028, 205, 0.16))])
    _drink_shine(c)
    _drink_top(c, (ice(1, 0, 3, 0.03), 0.045, -0.07, 20, 0.0), *[] if food.DISHES else [(_plump_grape(0.034), -0.075, -0.045), (_plump_grape(0.034), -0.02, -0.08), (apple_slices(3, 0.05, 0.03), 0.03, 0.05), (_plump_grape(), -0.05, 0.02)])
    if not food.DISHES:
        return c
    for wide, z, tones, way in ((0.066, 0.07, ("#b8fff0", "#1cd9de", "#0a7cd0"), ((0, 0.002), (0.1, -0.012), (0.2, 0.0), (0.27, 0.042), (0.328, 0.112))),
                                (0.052, 0.0, ("#e6ff9a", "#4eea48", "#0f9a4c"), ((0, -0.056), (0.075, -0.072), (0.15, -0.084), (0.21, -0.068), (0.262, -0.018))),
                                (0.052, 0.0, ("#f0c8ff", "#a44cff", "#4a1cc8"), ((0, 0.062), (0.06, 0.06), (0.115, 0.076), (0.16, 0.112), (0.2, 0.172)))):
        c.put(_ribbon_of_light([(x, 0.28 + 0.883 * s, z + 0.469 * s) for s, x in way], wide, tones))
    bunch = lay(Clay(), *[(_plump_grape(0.034), x, z, 0, y) for x, y, z in ((-0.056, 0.0, 0.01), (0.0, 0.004, 0.0), (0.054, 0.0, 0.012), (-0.03, -0.045, -0.008), (0.028, -0.044, -0.008), (-0.002, -0.09, 0.0), (-0.026, 0.022, 0.05), (0.03, 0.022, 0.05))])
    bunch.leaf((0.0, 0.05, 0.03), 0.085, 0.07, "#5cb83c", yaw=-60, pitch=-24).tube([(0.0, 0.05, 0.02), (0.012, 0.095, 0.04)], 0.006, "#7a5a2c", 6)
    c.put(bunch, (-0.066, 0.3, -0.15))
    return c.put(apple_slices(3, 0.085, 0.032), (0.145, 0.315, -0.07), pitch=-40, yaw=-24)


def _half_turned(profile, colours):
    """The half of what lathe() would make that is away from the chef."""
    a = np.linspace(0, math.pi, fewer(24) + 1)
    c = Clay()
    for (r0, y0), (r1, y1), colour in zip(profile, profile[1:], colours):
        nn = np.array((y1 - y0, r0 - r1)) / max(1e-9, math.hypot(y1 - y0, r0 - r1))
        pts = np.array([[(r * math.cos(b), y, r * math.sin(b)) for r, y in ((r0, y0), (r1, y1))] for b in a])
        c.grid(pts, colour, 0.4, normals=np.array([[(nn[0] * math.cos(b), nn[1], nn[0] * math.sin(b))] * 2 for b in a]))
    return c


def _orange_sun(r=0.12, rays=0.21):
    """The sun that comes up: half an orange, its cut to the chef, lit from within, rays round it. It lies on y = 0, flat side to the chef."""
    c = _half_turned([(0, -0.012), (r * 0.94, -0.012), (r, 0.0), (r * 0.97, 0.016), (r * 0.88, 0.02), (r * 0.8, 0.018), (0, 0.018)], ["#ff8a14", "#ff8a14", "#ff8a14", "#ffa02a", "#fff0c4", "#fff0c4"])
    for i in range(5):  # its segments
        a0, a1 = math.radians(i * 36 + 2.5), math.radians(i * 36 + 33.5)
        at = lambda q, k: (r * q * math.cos(k) + r * 0.05 * math.cos((a0 + a1) / 2), 0.022, r * q * math.sin(k) + r * 0.05 * math.sin((a0 + a1) / 2))
        t = np.linspace(a0, a1, 6)
        for q0, q1, colour in ((0.0, 0.4, "#fff7c2"), (0.4, 0.74, "#ffc82e")):
            c.grid([[at(q0, k), at(q1, k)] for k in t], colour, GLOW, normals=np.tile((0.0, 1.0, 0.0), (6, 2, 1)))
    for i in range(7):
        a, far, w = math.radians(12 + 26 * i), rays if i % 2 else rays * 0.86, math.radians(10.5)
        at = lambda b, k, y=0.0: (k * math.cos(b), y, k * math.sin(b))
        for s, colour in ((-1, "#ff9a1e"), (1, "#ffd24a")):
            for y, up in ((0.012, 1.0), (-0.004, -1.0)):
                c.add([[at(a + s * w, r * 1.06), at(a, far), at(a, r * 1.06, y)]], [[(0, up, 0)] * 3], colour, GLOW)
    return c


def sunrise_smoothie():
    c = glass("#ffc62e", foam="#ffcf9a", layers=[(0.24, "#e8321e"), (0.46, "#ff5f1c"), (0.68, "#ff951c")], straw=None)
    for colour, low, turn in (("#ff5f1c", 0.082, 0), ("#ff951c", 0.156, 1.5), ("#ffc62e", 0.231, 3.0)):
        c.put(_drink_band(colour, lambda a, low=low: low - 0.01, _drink_waves(low + 0.012, 0.012, 7, turn)))
    path = lambda a: [(_light_drop(w, ("#ffd24a", "#fff0a0", "#fffbe0"), 0.004, 0.2, cuts=(0.4, 0.8)), a + d, y) for w, d, y in ((0.036, 0, 0.262), (0.05, 4, 0.224), (0.04, -5, 0.186), (0.056, 3, 0.145), (0.036, -4, 0.105), (0.026, 3, 0.07))]
    _drink_seen(c, *path(0), *path(180))
    _drink_shine(c)
    if not food.DISHES:
        return _drink_top(c, (_drink_foam("#ffce7a", 0.035, 2), 0, 0), (ice(1, 0, 3, 0.028), -0.06, -0.05, 20, 0.014), (_half_peach(0.05), 0.045, -0.02, 20, 0.03), (orange(0.045, 0.012), -0.02, 0.05, 0, 0.032))
    c.put(_held_up(_orange_sun(0.13, 0.22), lean=60), (0, 0.345, 0.022))
    clouds = Clay()  # long banks of them lie before the sun in the morning
    for y, z, colour, row in ((0.348, 0.0, "#ffd873", ((-0.075, 0.074), (0.012, 0.06), (0.085, 0.066))), (0.332, -0.046, "#ffb070", ((-0.092, 0.056), (0.0, 0.08), (0.088, 0.054))), (0.318, -0.078, "#ff8a78", ((-0.048, 0.05), (0.036, 0.056)))):
        for i, (x, w) in enumerate(row):
            clouds.ball((x, y + 0.005 * (i % 2), z), (w, 0.032, 0.038), colour, 3 - clay.LOD, 0.04, round(x * 900), gloss=0.15)
    c.put(lights.lit(_airy(clouds), (0, 0.42, 0.0), 0.12, "#ffe08a", share=0.6))
    c.put(ice(1, 0, 3, 0.028), (-0.05, 0.345, -0.13), yaw=20)
    return c.put(_held_up(_half_peach(0.072), spin=14, lean=60, turn=-16), (0.135, 0.36, -0.08))


def _cream_tower(r=0.13, h=0.23, tones=("#ff4f9a", "#fff2fb", "#7a3ad0"), ribs=6, turns=0.85):
    """Cream from the piping bag, standing: ribs in several colours that wind up to its tip."""
    n, m = ribs * (4 if clay.LOD else 8), 9 if clay.LOD else 16
    t, a = np.linspace(0, 1, m + 1), np.linspace(0, TAU, n + 1)
    wide = np.interp(t, (0, 0.08, 0.3, 0.55, 0.8, 1), (0.86, 1.0, 0.82, 0.55, 0.26, 0.0))
    pts = np.array([[(r * q * (1 + 0.13 * math.cos(ribs * b)) * math.cos(b + turns * TAU * k), h * k, r * q * (1 + 0.13 * math.cos(ribs * b)) * math.sin(b + turns * TAU * k)) for q, k in zip(wide, t)] for b in a])
    cells = np.array([[rgb(tones[int((i + 0.5) / n * ribs + 0.5) % ribs % len(tones)])] * m for i in range(n)])
    return Clay().grid(pts[:-1], cells, 0.5, wrap_u=True)


def nebula_shake():
    n, m = fewer(48), 14
    c = glass("#4a1f96", foam="#c79bff", straw=None)
    y, a = np.linspace(0.014, 0.29, m + 1), np.linspace(0, TAU, n + 1)[:, None]
    turn = a - 7.5 * y
    band = [("#4a1f96", "#35127a", "#e8307e", "#ffd6ee")[k] for k in (0, 0, 1, 1, 0, 2, 2, 3)]
    cells = np.array([[rgb(band[int(i / n * 24) % 8])] * m for i in range(n)])
    c.grid(np.stack([_drink_wall(y) * 1.012 * np.cos(turn), y * np.ones_like(turn), _drink_wall(y) * 1.012 * np.sin(turn)], 2), cells, 0.8, normals=np.stack([np.cos(turn), 0 * turn + 0.1, np.sin(turn)], 2) / 1.005)
    _drink_seen(c, *[(lights.star(r, 0.004, lights.SEA), t, h) for r, t, h in ((0.034, -26, 0.21), (0.03, 18, 0.13), (0.022, -20, 0.09), (0.022, 34, 0.225), (0.03, 100, 0.18), (0.03, 170, 0.15), (0.03, 240, 0.19))])
    _drink_shine(c)
    if not food.DISHES:
        return _drink_top(c, (_cream_tower(0.1, 0.09), 0, 0), (_raspberry(0.032), -0.078, -0.063), (_plump_grape(0.031), 0.074, -0.067), (ice(1, 0, 3, 0.026), 0.0, -0.105))
    c.put(lights.lit(_cream_tower(0.128, 0.22), (0, 0.23, -0.03), 0.13, "#5ff0ff", share=0.7), (0, 0.305, 0.015))
    for turn, thing in ((-56, _raspberry(0.034)), (-26, _raspberry(0.032)), (4, ice(1, 0, 3, 0.027)), (34, _plump_grape(0.032)), (62, _plump_grape(0.033))):
        c.put(thing, _rim_spot(turn, 0.322, 0.122), yaw=20)
    ring = Clay().lathe([(0.158, 0), (0.18, -0.005), (0.205, 0), (0.2, 0.003), (0.184, 0.005), (0.168, 0.004), (0.158, 0)], [lights.VIOLET[0], lights.SEA[0], lights.SEA[0], lights.SEA[1], lights.SEA[2], lights.VIOLET[1]], fewer(48), gloss=GLOW)
    c.put(ring, (0, 0.415, 0.02), pitch=26, roll=-15)
    return c.put(_held_up(lights.star(0.072, 0.022, lights.SEA), lean=60), (0, 0.512, 0.015))


def firefly_jar():
    juice, pale, clear = ("#64b02a", "#76c032", "#88d03a"), ("#c3ec9a", "#dcf6bd", "#f4fde8"), "#d2f2a8"
    if not food.DISHES:
        c = glass(juice[2], foam="#d8f58c", layers=[(0.4, juice[0])], straw=None)
        _drink_seen(c, *[(_undistorted(_winged_light_in_juice(r), turn), turn, y) for r, turn, y in ((0.04, -18, 0.2), (0.036, 20, 0.1), (0.04, 165, 0.17))])
        _drink_shine(c)
        return _drink_top(c, (banana(0.045, 0.018), -0.045, -0.03, 0, 0.004), (apple_slices(3, 0.055, 0.03), 0.045, 0.03), (ice(1, 0, 3, 0.03), 0.03, -0.07, 20), (banana(0.045, 0.018), -0.03, 0.06, 0, 0.004))
    # a jar of its own round the glass
    side = [(0.146, 0.014), (0.149, 0.034), (0.15, 0.1), (0.15, 0.17), (0.15, 0.24), (0.15, 0.305), (0.15, 0.32), (0.149, 0.345), (0.143, 0.362), (0.128, 0.378), (0.113, 0.384)]
    c = Clay().lathe([(0.1, 0.0), (0.134, 0.002), *side], [pale[0], pale[1], pale[2], juice[0], juice[0], juice[1], juice[2], "#eefcd0", clear, clear, clear, clear], fewer(44), gloss=1.0)
    for p, n, col in zip(c.p, c.n, c.c):  # light runs down it on both sides
        m = (p.min(1) + p.max(1)) / 2
        a, wall = np.degrees(np.arctan2(m[:, 0], -m[:, 2])), m[:, 1] > 0.03
        n[wall] = _unit(n[wall] + (0, 0.5, 0))
        streak = wall & (m[:, 1] < 0.36) & (((a > -66) & (a < -48)) | ((a > 54) & (a < 66)))
        col[streak] = col[streak] * 0.45 + 0.55
    things = (_winged_light_in_juice(0.046), -17, 0.219), (_winged_light_in_juice(0.044), 18, 0.12), (_ice_cube_in_drink(0.028), 23, 0.262), (_ice_cube_in_drink(0.026), -28, 0.09), (_winged_light_in_juice(0.046), 165, 0.2)
    _drink_seen(c, *[(_undistorted(m, turn), turn, y) for m, turn, y in things], wall=lambda q: np.interp(q, [y for _, y in side], [r for r, _ in side]) * 1.006)
    c.lathe([(0.113, 0.384), (0.111, 0.402), (0.119, 0.406), (0.121, 0.416), (0.115, 0.424), (0.102, 0.422), (0.098, 0.398)], [pale[0], pale[1], pale[2], pale[2], pale[2], pale[0]], fewer(36), gloss=1.0).lathe([(0.1, 0.4), (0, 0.4)], "#e6fab8", fewer(30), gloss=0.8)
    wire = "#a8702a"
    c.tube([(0.116 * math.cos(q), 0.393, 0.116 * math.sin(q)) for q in np.linspace(0, TAU, fewer(40) + 1)], 0.006, wire, 7, 0.8, cap=False)
    c.put(Clay().tube([(0.124 * math.cos(q), 0.2 * math.sin(q), 0.0) for q in np.linspace(0, math.pi, fewer(30))], 0.007, wire, 8, 0.8), (0, 0.393, 0), pitch=26)
    c.put(_winged_light(0.05), (-0.045, 0.47, 0.0), roll=6).put(_winged_light(0.045), (0.052, 0.515, 0.06), roll=-6)
    for x, y, z, lean in ((-0.205, 0.05, -0.01, 60), (-0.165, 0.05, -0.085, 56)):
        c.put(_held_up(_two_faced(banana(0.052, 0.013)), lean=lean, turn=14), (x, y, z))
    return c.put(apple_slices(3, 0.085, 0.032), (0.17, 0.05, -0.1), pitch=-36, yaw=-14)


def crystal_ball():
    c = glass("#ff9420", foam="#ffc06a", layers=[(0.3, "#5b2a9e")], straw=None)
    c.put(_drink_band("#ff9420", _drink_waves(0.088, 0.014, 5), lambda a: 0.11))
    _drink_seen(c, *[(_undistorted(_ice_cube_in_drink(0.036), turn), turn, 0.2) for turn in (15, 165)])
    _drink_shine(c)
    if not food.DISHES:
        return _drink_top(c, *[(_plump_grape(0.034), x, z) for x, z in ((-0.06, -0.02), (-0.01, 0.06), (0.0, -0.07))], (orange(0.05, 0.012), 0.055, 0.0, 0, 0.008), (ice(1, 0, 3, 0.028), -0.06, 0.05, 20))
    r, y = 0.148, 0.43
    c.put(lights.lit(_golden_claws(r, y), (0, y, -0.1), 0.2, "#c79bff", share=0.3)).put(_crystal_with_star(r), (0, y, 0))
    for turn in (-11.5, 11.5):
        c.put(_plump_grape(0.034), _rim_spot(turn, 0.315, 0.168))
    return c.put(_held_up(_two_faced(orange(0.082, 0.012)), lean=58, turn=16), (-0.155, 0.245, -0.075))


def _wax_over_rim(colour, drips, depth=0.03, n=84):
    """Cream that runs over the rim of the glass and down its outside. drips: (angle in degrees, how far down, half its width in degrees)."""
    n, w = fewer(n), _drink_wall
    pts = np.zeros((n, 8, 3))
    for i, a in enumerate(np.linspace(0, 360, n, endpoint=False)):
        low = 0.318 - depth
        for at, far, wide in drips:
            d = abs((a - at + 180) % 360 - 180) / wide
            low = min(low, 0.318 - far * (1 - d ** 2.6) ** 0.5 if d < 1 else 1)
        s, k = math.sin(math.radians(a)), -math.cos(math.radians(a))
        for j, (r, y) in enumerate(((w(low) + 0.002, low), (w(low) + 0.012, low + 0.004), (w(low) + 0.016, low + 0.014), (max(w(low) + 0.012, 0.142), max(low + 0.03, 0.325)), (0.15, 0.345), (0.141, 0.36), (0.118, 0.362), (0.09, 0.35))):
            pts[i, j] = r * s, y, r * k
    return _airy(Clay().grid(pts, colour, 0.6, wrap_u=True), 0.8)


def candle_shake():
    c = glass("#ff9f70", foam="#ffe9d6", layers=[(0.35, "#ff8058")], straw=None)
    c.put(_drink_band("#ff9f70", lambda a: 0.1, _drink_waves(0.132, 0.012, 5)))
    _drink_shine(c)
    if not food.DISHES:
        return _drink_top(c, (_drink_foam("#fff0e2", 0.035, 2), 0, 0), (_half_peach(0.056), -0.03, 0.02, -20, 0.03), (_half_peach(0.046, leaf=False), 0.03, -0.05, 30, 0.026), (ice(1, 0, 3, 0.028), 0.07, 0.03, 20, 0.012))
    c.put(_wax_over_rim("#fff0dc", [(-62, 0.12, 14), (-27, 0.2, 16), (8, 0.1, 15), (40, 0.16, 16), (74, 0.08, 14), (110, 0.16, 15), (150, 0.09, 14), (190, 0.18, 15), (230, 0.08, 14), (268, 0.15, 15)]))
    blue = ("#1c4a9c", "#2f6fd0", "#ffffff")
    c.lathe([(0.1, 0), (0.165, 0.004), (0.186, 0.034), (0.182, 0.041), (0.173, 0.037), (0.156, 0.016), (0.09, 0.012)], [blue[0], blue[1], blue[2], blue[2], blue[1], blue[0]], fewer(36), gloss=0.9)
    c.tube([(0.212 + 0.036 * math.cos(q), 0.044 + 0.034 * math.sin(q), 0) for q in np.linspace(0, TAU, fewer(20))], 0.0095, blue[1], 8, 0.9)
    c = lights.lit(c, (0, 0.44, 0), 0.26, "#ffc23a")
    for r, y, tone in ((0.122, 0.3612, "#ffd98a"), (0.09, 0.3625, "#ffe9a6"), (0.05, 0.3638, "#fffbdc")):
        c.lathe([(r, y - 0.004), (r * 0.99, y), (0, y)], tone, fewer(28), gloss=GLOW)
    c.tube([(0, 0.34, 0), (0.002, 0.392, 0)], 0.0055, "#4a3222", 6)
    c.put(lights.flame(0.215, 0.066, 3), (0, 0.366, 0))
    return c.put(_held_up(_half_peach(0.068), spin=16, lean=58, turn=-14), (0.135, 0.335, -0.088)).put(ice(1, 0, 3, 0.026), (-0.1, 0.366, -0.07), yaw=20)


def dragon_fire():
    c = glass("#c21468", foam="#e8508e", layers=[(0.4, "#860c4c")], straw=None)
    c.put(_drink_band("#c21468", _drink_waves(0.122, 0.014, 5), lambda a: 0.145))
    _drink_seen(c, *[(_undistorted(_ice_cube_in_drink(0.036), turn), turn, y) for turn, y in ((13, 0.135), (165, 0.2))])
    _drink_shine(c)
    if not food.DISHES:
        return _drink_top(c, (_raspberry(0.034), -0.07, -0.05), (_half_peach(0.05), 0.0, 0.03, 0, 0.012), (_raspberry(0.034), 0.02, -0.07), (ice(1, 0, 3, 0.027), 0.075, -0.05, 20))
    wing = _held_up(_peach_wing(0.2), lean=34)
    c.put(wing, (0.045, 0.38, 0.06)).put(_other_way_round(wing), (-0.045, 0.38, 0.06))
    d = Clay().ball((0, 0.33, 0.01), (0.092, 0.1, 0.08), "#e3203c", 3, gloss=0.8)
    at, turn = np.array((0.012, 0.44, -0.03)), 34
    d.put(_dragon_of_raspberry(), at, yaw=turn, pitch=-8)
    for k in (-1, 1):
        d.put(_eye_looking(0.038, (-0.12, 0.72, -0.68), at + rot(turn, -8) @ np.array((k * 0.044, 0.036, -0.062))))
    flame = _flame_of(0.17, 0.1, ((0.0, 0.3, 1.0, 0.85), (-0.3, -0.45, 0.72, 0.6), (0.3, 0.75, 0.66, 0.55)), (), ("#ff9a14", "#ffd52e", "#fffbc8"), (1.0, 0.7, 0.42), 0, 0.5)
    for p in flame.p:  # narrow where it leaves the mouth
        p[..., 0] *= np.interp(p[..., 1], (0, 0.1), (0.3, 1.05))
    mouth = np.array((-0.085, 0.41, -0.13))
    c.put(lights.lit(d, mouth + (-0.05, 0, -0.02), 0.15, "#ffd23c", share=0.6))
    c.put(Clay().put(flame, roll=86), mouth, pitch=42)
    for x in (-0.066, 0.066):
        c.ball((x, 0.345, -0.135), (0.032, 0.022, 0.028), "#e3203c", 2, gloss=0.8)
        for j in (-1, 0, 1):
            c.ball((x + j * 0.018, 0.342, -0.162), (0.008, 0.0095, 0.011), "#ffe9bf", 1, gloss=0.6)
    return c.put(_raspberry(0.042), (0.0, 0.315, -0.155), pitch=-30)


def _mirror_ball(r=0.11, rows=9, n=18, seed=2):
    """A ball of little mirrors, some of which throw light."""
    c, rnd = Clay().ball((0, 0, 0), r * 0.97, "#4a3a86", 2, gloss=0.6), random.Random(seed)
    b = np.radians(np.linspace(-84, 84, rows + 1))
    at = lambda e, a: np.array((math.cos(e) * math.cos(a), math.sin(e), math.cos(e) * math.sin(a))) * r
    for i in range(rows):
        m = max(6, round(n * math.cos((b[i] + b[i + 1]) / 2)))
        for j in range(m):
            a0, a1 = TAU * (j + 0.05) / m, TAU * (j + 0.95) / m
            e0, e1 = b[i] * 0.95 + b[i + 1] * 0.05, b[i] * 0.05 + b[i + 1] * 0.95
            q, mid = [at(e0, a0), at(e0, a1), at(e1, a1), at(e1, a0)], at((e0 + e1) / 2, (a0 + a1) / 2)
            k = rnd.random()
            colour, gloss = (rnd.choice(("#ff4fb4", "#4fe6ff", "#ffe04a", "#ffffff", "#ffffff")), GLOW) if k < 0.42 else (rnd.choice(("#f0eaff", "#cdc2f2", "#a698dc")), 1.0)
            c.add([q[0], q[1], q[2], q[0], q[2], q[3]], [mid / r] * 6, colour, gloss)
    return c


def disco_ball():
    c = glass("#c9a0ee", foam="#f2e6ff", layers=[(0.3, "#a874dc")], straw=None)
    c.put(_drink_band("#c9a0ee", lambda a: 0.08, _drink_waves(0.115, 0.014, 5))).put(_drink_band("#f6ecff", _drink_waves(0.252, 0.014, 6, 2), lambda a: 0.3))
    party = (("#ff3fa4", "#ff8fd0", "#ffe6f5"), ("#1fc4e8", "#7df0ff", "#f0ffff"), ("#ffb81c", "#ffe45c", "#fffbd0"))
    _drink_seen(c, *[(_light_drop(0.02, party[(i + row) % 3], 0.003, 0.7, n=15), i * 45 + 22 * (row % 2) - 10, y) for row, y in enumerate((0.065, 0.125, 0.185, 0.24)) for i in range(8)])
    _drink_shine(c)
    _drink_top(c, (_drink_foam("#f6ecff", 0.04, 3), 0, 0), (ice(1, 0, 3, 0.028), -0.078, -0.055, 20, 0.018), *[] if food.DISHES else [(_plump_grape(0.032), x, z, 0, 0.02) for x, z in ((0.02, -0.06), (0.06, 0.0), (-0.02, 0.04))])
    _drink_out(c, _mirror_ball(0.118), (0, 0.442, 0.01), pitch=24, roll=-12)
    for at, k in (((-0.13, 0.4, -0.06), 0), ((0.13, 0.4, -0.06), 1), ((0.02, 0.4, -0.13), 2)):
        c = lights.lit(c, at, 0.12, party[k][1], share=0.8, steps=3)
    for x, y, z, r, k in ((-0.165, 0.5, 0.0, 0.07, 0), (0.17, 0.455, 0.0, 0.058, 1), (0.105, 0.534, 0.06, 0.05, 2)):
        _drink_out(c, _held_up(lights.star(r, 0.012, party[k], 4, 0.26)), (x, y, z))
    return _drink_out(c, lay(Clay(), *[(_plump_grape(0.028), x, z, 0, y) for x, y, z in ((0.0, 0.0, 0.0), (0.05, 0.0, 0.01), (0.025, -0.04, 0.0), (0.0, 0.03, 0.04), (0.05, 0.03, 0.04))]).leaf((0.03, 0.06, 0.04), 0.08, 0.06, "#6fae3c", yaw=30, pitch=-20), (0.07, 0.32, -0.12))


def _neon_heart(size=0.13, thick=0.017, tones=("#ff2a86", "#ff8cc6", "#fff2fa")):
    """A heart bent of a glass tube, lying on y = 0 with its point to the chef; the gas in it shines white."""
    t = np.linspace(0, TAU, fewer(46) + 1)
    way = np.stack([16 * np.sin(t) ** 3, 0 * t, 13 * np.cos(t) - 5 * np.cos(2 * t) - 2 * np.cos(3 * t) - np.cos(4 * t)], 1) / 16 * size
    c = Clay()
    for wide, up, tone in zip((1.0, 0.64, 0.32), (0.0, 0.5, 0.92), tones):
        c.tube(way + np.array((0, thick * up, 0)), thick * wide, tone, fewer(8), GLOW, cap=False)
    return c


def neon_heart():
    c = glass("#e8265c", foam="#ff8fae", layers=[(0.3, "#c0133f")], straw=None)
    c.put(_drink_band("#e8265c", lambda a: 0.08, _drink_waves(0.112, 0.014, 5)))
    _drink_shine(c)
    pink = "#ff2a86", "#ff8cc6", "#fff2fa"
    _drink_top(c, (_drink_foam("#ff9db8", 0.03, 4), 0, 0), (_raspberry(0.034), -0.078, -0.05, 0, 0.01), (_raspberry(0.032), -0.02, -0.088, 0, 0.004), (ice(1, 0, 3, 0.028), 0.045, -0.075, 20, 0.004), *[] if food.DISHES else [(melon(0.07), 0.07, 0.0, 30, 0.026), (_neon_heart(0.052, 0.008), -0.012, 0.038, 0, 0.04)])
    if not food.DISHES:
        return c
    for low, tones in ((0.13, lights.SEA), (0.2, pink)):  # two tubes round the glass
        for thick, colour, off in ((0.0064, tones[0], 0.004), (0.0036, tones[1], 0.007)):
            c.tube([((_drink_wall(low) + off) * math.cos(q), low, (_drink_wall(low) + off) * math.sin(q)) for q in np.linspace(0, TAU, fewer(40) + 1)], thick, colour, fewer(7), GLOW, cap=False)
    c = lights.lit(c, (0, 0.45, 0), 0.17, "#ff6ab0")
    c.put(_held_up(_neon_heart(0.128, tones=pink), lean=62), (0, 0.465, 0.02))
    c.put(_held_up(_neon_heart(0.062, 0.012, lights.SEA), lean=62), (0, 0.472, 0.018))
    c.tube([(0, 0.3, -0.02), (0, 0.352, -0.032)], 0.013, pink[0], 8, GLOW)
    return c.put(_held_up(_two_faced(melon(0.13)), lean=60, turn=-24), (0.128, 0.3, -0.045))


def _firework(r=0.1, tones=lights.GOLD, n=10, thick=0.0074):
    """A burst of fireworks, a disc that lies on y = 0: drops of light fly from its middle, every other one is already fading; small sparks between them."""
    c, m = Clay(), 4 if clay.LOD else 6
    for i in range(n):
        a = i * TAU / n + 0.13
        d, e = (np.array((math.cos(b), 0.0, math.sin(b))) for b in (a, a + math.pi / n))
        c.tube([d * r * q for q in (0.22, 0.5, 0.78, 0.93, 1.0)], [thick * q for q in (0.2, 0.6, 1.0, 0.86, 0.3)], tones[1] if i % 2 else mix(*tones[:2], 0.25), m, GLOW if i % 2 else 0.9, cap=False)
        c.tube([e * r * q for q in (0.16, 0.36, 0.52, 0.58)], [thick * q for q in (0.2, 0.5, 0.75, 0.25)], tones[2], m, GLOW, cap=False).ball(e * r * 0.8, thick * 0.62, tones[1], 1, gloss=GLOW)
    return c


def fireworks_fizz():
    c = glass("#ff9a1c", foam="#ffb84a", layers=[(0.32, "#e8283c"), (0.6, "#ff8a62")], straw=None)
    c.put(_drink_band("#ff8a62", lambda a: 0.09, _drink_waves(0.112, 0.014, 6))).put(_drink_band("#ff9a1c", lambda a: 0.18, _drink_waves(0.208, 0.014, 6, 1.5)))
    _drink_seen(c, *[(Clay().ball((0, 0, 0), (q, 0.004, q), "#fff6d2", 1, gloss=GLOW), 137.5 * i, 0.03 + 0.24 * i / 17) for i in range(18) for q in (0.0065 + 0.0035 * (i % 3),)])
    _drink_shine(c)
    if not food.DISHES:
        return _drink_top(c, (ice(1, 0, 3, 0.03), 0.02, -0.095, 20, 0.0), (orange(0.048, 0.012), 0.05, 0.03, 0, 0.004), (_half_peach(0.048, leaf=False), -0.05, 0.02, 0, 0.004), (melon(0.065), 0.0, -0.06, 0, 0.0))
    bursts = ((-0.16, 0.43, 0.035, 0.098, ("#ff2f7a", "#ff8ab8", "#fff0f6"), -0.04), (0.0, 0.482, 0.13, 0.112, lights.GOLD, 0.0), (0.16, 0.43, 0.035, 0.098, lights.SEA, 0.05))
    c.put(_light_drop(0.128, ("#f08a1c", "#ffa62e", "#ffc84a"), 0.006), (0, 0.3, 0))  # their light on the drink
    for x, y, z, r, tones, foot in bursts:
        c.put(Clay().tube([(foot, 0.29, 0.05), (x * 0.8 + foot * 0.2, (y + 0.3) / 2, z + 0.02), (x, y, z)], 0.0035, "#c98a24", 5, 0.8))
    for at, colour in (((-0.09, 0.38, -0.02), "#ff8ab8"), ((0.0, 0.4, 0.05), "#ffd84f"), ((0.09, 0.38, -0.02), "#5ff0ff")):
        c = lights.lit(c, at, 0.13, colour, share=0.7, steps=3)
    c.put(ice(1, 0, 3, 0.03), (-0.045, 0.332, -0.138), yaw=24)
    c.put(_held_up(_two_faced(melon(0.15)), lean=62, turn=-4), (0.004, 0.296, -0.085))
    c.put(_held_up(_two_faced(orange(0.066, 0.01)), lean=60, turn=16), (-0.112, 0.338, -0.075)).put(_held_up(_half_peach(0.06), spin=12, lean=56, turn=-16), (0.1, 0.33, -0.105))
    for x, y, z, r, tones, foot in bursts:
        c.put(_held_up(_firework(r, tones), lean=60), (x, y, z))
    return c


# ==== 7 soups and noodles
_SOUP_NOODLES = "#fff0c2", "#ffdf98", "#f9cd72"


# ---- bowls
def _soup_bowl(way, h, body, rim, inner, n=48):
    """A bowl of any outline (as for _basin), h deep. body: a colour, or one for each step round."""
    return _basin(way, [(0.66, 0, None), (0.72, 0.006, body), (0.86, h * 0.26, body), (0.95, h * 0.56, body), (0.995, h * 0.94, body), (1.022, h + 0.002, rim), (1.0, h + 0.014, rim), (0.95, h + 0.006, inner), (0.91, h - 0.035, inner)], n)


# ---- food
def _soup_strands(way, n=4, gap=0.022, r=0.0125, colours=_SOUP_NOODLES, k=24):
    """n noodles side by side along a smooth line through `way`."""
    p = curve(way, fewer(k))
    side, c, thin = _unit(np.cross((0, 1, 0), np.gradient(p, axis=0))), Clay(), np.ones(len(p))
    thin[[0, -1]] = 0.6
    for i in range(n):
        c.tube(p + side * gap * (i - (n - 1) / 2), r * thin, colours[i % len(colours)], 5 if clay.LOD else 8, 0.4)
    return c


def _soup_leaf(way, wide, green, side=(1, 0, 0), stalk=0.4, thick=0.1, k=9):
    """A leaf of bok choy along `way` (x, y, z), `wide` at its widest: its foot, a share `stalk` of its length, is a thick white stalk that runs on as its vein."""
    vein = "#e6f6c8"
    u, m = 1 - (1 - np.linspace(0, 1, fewer(k) + 1)) ** 1.8, 8 if clay.LOD else 12
    fine = curve(way, 60)
    p = np.stack([np.interp(u * 59, range(60), q) for q in fine.T], 1)
    d = _unit(np.gradient(p, axis=0))
    s = _unit(np.asarray(side, float) - d * (d @ np.asarray(side, float))[:, None])
    v, b = np.clip((u - stalk) / (1 - stalk), 0, 1), -np.linspace(0, TAU, m, endpoint=False) - math.pi / m
    white, blade = 0.36 * (1 - 0.35 * np.minimum(1, u / max(stalk, 0.01))) * (v < 0.3), np.sqrt(np.maximum(0, 1 - np.abs((v - 0.5) / 0.5) ** 2.4)) * (u >= stalk)
    half = wide / 2 * np.maximum(np.maximum(white, blade), 0.02)
    deep = np.maximum(wide * thick / 2 * (1 + 1.6 * (u < stalk)), 0.002) * np.minimum(1, 4 * (1.02 - u))
    q = [p + s * (half * math.cos(a))[:, None] + np.cross(d, s) * (deep * math.sin(a))[:, None] for a in b]
    dark, mid = mix(green, "#0f4a2a", 0.3), (u[1:] + u[:-1]) / 2
    tone = lambda a, t: vein if t < stalk or abs(math.cos(a)) < 0.3 * (1.15 - t) else dark if abs(math.cos(a)) > 0.9 else green
    return Clay().grid(q, [[rgb(tone(a - math.pi / m, t)) for t in mid] for a in b], 0.5, wrap_u=True)


def _soup_bok_choy(h=0.16):
    """A small bok choy, standing: leaves with thick white stalks, seen from the front."""
    c = Clay()
    for i, (lean, tall, z) in enumerate(((-40, 0.84, 0.03), (40, 0.84, 0.03), (0, 1.0, 0.05), (-17, 0.86, -0.03), (18, 0.8, -0.04))):
        s, k = math.sin(math.radians(lean)), math.cos(math.radians(lean))
        c.put(_soup_leaf([(s * h * 0.12, 0, z * h), (s * h * 0.36 * tall, h * 0.45 * tall, z * h * 1.6), (s * h * tall * 0.92, h * tall * (0.3 + 0.7 * k), z * h * 1.2)], h * 0.46, ("#3f9a3b", "#54ad42")[i > 2], side=(k, -s, 0), stalk=0.5, thick=0.14))
    return c.ball((0, h * 0.09, -h * 0.01), (h * 0.21, h * 0.15, h * 0.15), "#f2fbe2", 2, gloss=0.5)


def _soup_egg(r, long=1.18, n=36):
    """Half a boiled egg, its cut side up, without its yolk. That goes on it at y = r * 0.5."""
    white = "#fffaf0"
    return Clay().lathe([(0, 0), (r * 0.55, r * 0.05), (r * 0.9, r * 0.2), (r, r * 0.38), (r * 0.985, r * 0.47), (r * 0.93, r * 0.5), (0, r * 0.5)], [mix(white, "#e2b98a", 0.35), mix(white, "#e2b98a", 0.2), white, white, white, white], fewer(n), gloss=0.5, squash=long)


def _soup_full_moon(r, h=0.018, craters=True, tones=("#ffb42a", "#ffdc58", "#fff5b4", "#ffcb48")):
    """The full moon, lying: a bright heart, a darker edge, round spots. tones: its edge, itself, its heart, its spots; as they are here, it is a yolk."""
    edge, body, heart, spot = tones
    n = fewer(36)
    c = Clay().lathe([(r, -h * 0.4), (r * 0.985, h * 0.3), (r * 0.9, h * 0.62), (r * 0.6, h * 0.9), (0, h)], [edge, edge, body, body], n, gloss=GLOW)
    c.lathe([(r * 0.56, h * 0.9), (r * 0.4, h * 1.12), (0, h * 1.2)], heart, n, (-r * 0.16, 0, -r * 0.16), GLOW)
    for x, z, s in ((0.42, 0.42, 0.21), (-0.36, 0.58, 0.14), (0.62, -0.16, 0.12), (0.06, 0.72, 0.09), (0.34, -0.66, 0.13)) if craters else ():
        c.lathe([(r * s, h * 1.16), (r * s * 0.7, h * 1.3), (0, h * 1.3)], [mix(edge, spot, 0.45), spot], 12, (r * x, 0, r * z), GLOW)
    return c


def _soup_bean(size=0.03, colour="#5a2436"):
    """A kidney bean lying along x, its hollow side away from the chef."""
    k, n = (13, 16) if not clay.LOD else (7, 8) if size > 0.04 else (5, 5)
    t, b = np.sin(np.linspace(-math.pi / 2, math.pi / 2, k)), np.linspace(0, -TAU, n, endpoint=False)[:, None]
    r = 0.54 * np.sqrt(np.maximum(1e-4, 1 - t * t))
    far = 1 + r * np.cos(b)
    return Clay().grid(size * np.stack([far * np.sin(1.24 * t), r * np.sin(b), 0.8 - far * np.cos(1.24 * t)], -1), colour, 0.85, wrap_u=True)


def _soup_carrot(length=0.14, r=0.03):
    """A small whole carrot, its thick end at 0, its tip far along z."""
    n = fewer(12)
    c = Clay().lathe([(0, 0), (r * 0.8, length * 0.015), (r, length * 0.1), (r * 0.9, length * 0.36), (r * 0.66, length * 0.66), (r * 0.34, length * 0.9), (0, length)], ["#e56c10", "#ff9430", "#ff8a24", "#ff9430", "#ff8a24", "#f07a18"], n, gloss=0.6)
    return Clay().put(c, pitch=90)


# ---- the dishes
def _soup_cloud_noodles(bumps, left=-0.14, right=0.14):
    """A cloud of noodles, lying: for each bump (x, n) n arches one in the other, over them two long flat ones from left to right."""
    c, r, tube = Clay(), 0.0115, (5 if clay.LOD else 8, 0.4)
    for k, (x, n) in enumerate(bumps):
        for i in range(n):
            q, y = r + 0.0212 * i, 0.012 * (k % 2) + 0.003 * (n - i)
            c.tube([(x - q, y, -0.02)] + [(x + q * math.cos(b), y, 0.004 + q * math.sin(b)) for b in np.linspace(math.pi, 0, fewer(14))] + [(x + q, y, -0.02)], r, _SOUP_NOODLES[(n - 1 - i) % 3], *tube)
    for x0, x1, z, tone in ((left, right - 0.035, -0.013, 0), (left + 0.045, right, -0.0345, 1)):
        t = np.linspace(0, 1, fewer(12))
        c.tube([(x0 + (x1 - x0) * q, 0.022, z) for q in t], [r * min(1, 0.3 + 5 * min(q, 1 - q)) for q in t], _SOUP_NOODLES[tone], *tube)
    return c


def full_moon_ramen():
    """The yolk of a big egg rises as the full moon behind clouds of noodles; trees of bok choy stand on the shore."""
    blue, gold, night, h = "#2b3f9c", "#f2b836", "#151d50", 0.13
    c = _soup_bowl(_circle(0.312), h, blue, gold, "#1c2a70", fewer(48)).put(_broth(_circle(0.312), h - 0.008, night, n=fewer(48)))
    lamp, meal = (0, 0.14, 0.08), Clay()
    meal.put(_soup_egg(0.148, long=1.06).put(_soup_full_moon(0.126), (0, 0.074, 0), yaw=100), (0, 0.062, 0.125), pitch=-42)
    for x, z, r in ((-0.145, -0.205, 0.021), (-0.085, -0.165, 0.014), (0.155, -0.2, 0.018), (0.095, -0.225, 0.013), (-0.172, 0.196, 0.018), (0.253, 0.072, 0.016)):
        meal.put(lights.star(r, 0.004), (x, 0.002, z))
    clouds = Clay().put(_soup_cloud_noodles(((-0.05, 2), (0.0, 3), (0.052, 2)), -0.125, 0.135), (-0.158, 0.108, 0.024), pitch=-40)
    clouds.put(_soup_cloud_noodles(((-0.03, 2), (0.018, 3)), -0.09, 0.11), (0.175, 0.125, 0.085), pitch=-40)
    clouds.put(_soup_cloud_noodles(((-0.028, 1), (0.0, 2)), -0.085, 0.08), (0.07, 0.052, -0.03), pitch=-40)
    meal.put(lights.lit(clouds, lamp, 0.24, "#ffd45a"))
    for x, z, s in ((0, -0.115, 0.09), (0.012, -0.157, 0.066), (-0.006, -0.198, 0.042), (0.004, -0.235, 0.024)):
        meal.ball((x, 0.004, z), (s, 0.006, 0.0135), lights.GOLD[1], 2, gloss=GLOW)
    for x, z, size, roll in ((-0.188, -0.145, 0.195, 4), (0.192, -0.145, 0.182, -4)):
        meal.put(lights.lit(Clay().put(_soup_bok_choy(size), pitch=22, roll=roll), (-x * 0.9, 0.12, 0.17), 0.3, "#ffd45a", 0.5), (x, -0.006, z))
    return _bowlful(c, night, meal, (0, h - 0.008, 0))


def _soup_carrot_sun(r=0.15):
    """Half a slice of a giant carrot, lying, its round side away from the chef: the setting sun."""
    a, c = np.linspace(-0.06, math.pi + 0.06, fewer(34) + 1), Clay()
    rows, tones = ((1.0, -0.02), (1.0, 0.012), (0.965, 0.022), (0.86, 0.024), (0.5, 0.026), (0.44, 0.03), (0.22, 0.032), (0.0, 0.033)), ("#ff5a14", "#ff6a18", "#ff7d1c", "#ff9a28", "#ffb636", "#ffd04a", "#ffeb94")
    c.grid([[(q * r * math.cos(b), y, q * r * math.sin(b)) for q, y in rows] for b in a], [[rgb(t) for t in tones]] * (len(a) - 1), GLOW)
    for i in range(7):  # the pale rays in a slice of carrot
        b = math.pi * (i + 0.5) / 7
        c.tube([(q * r * math.cos(b), 0.027, q * r * math.sin(b)) for q in (0.48, 0.66, 0.82)], [0.007, 0.006, 0.001], "#ffcf56", 5, GLOW)
    return c


def _soup_palm(h=0.2, bend=0.05, crown=0.11):
    """Bok choy as a palm: its white stalk is the trunk, its leaves hang all round."""
    t = np.linspace(0, 1, fewer(8))
    c = Clay().tube(np.stack([bend * t ** 1.7, h * t, 0 * t], 1), 0.021 - 0.007 * t, ["#f1f9df", "#cfe6a8"] * 8, fewer(12), 0.5)
    for i in range(6):
        a = (i + 0.5) * TAU / 6
        d, e = np.array((math.cos(a), 0, math.sin(a))), np.array((-math.sin(a), 0, math.cos(a)))
        c.put(_soup_leaf([np.array((bend, h, 0)) + d * crown * q + (0, y * crown, 0) for q, y in ((0.0, 0.0), (0.45, 0.24), (0.85, 0.02), (1.0, -0.26))], crown * 0.62, ("#3f9a3b", "#54ad42")[i % 2], side=e, stalk=0.0, thick=0.14, k=8))
    return c.ball((bend, h + 0.008, 0), (crown * 0.2, crown * 0.14, crown * 0.2), "#dff0bd", 1, gloss=0.5)


def sunset_noodles():
    """Half a slice of carrot goes down as the sun in a sea of noodles, whole carrots are its rays."""
    plum, coral, broth, h = "#5b2a78", "#ff9a62", "#d8401c", 0.115
    c = _soup_bowl(_circle(0.312), h, plum, coral, "#8c2a4a", fewer(48)).put(_broth(_circle(0.312), h - 0.008, broth, n=fewer(48)))
    sun, lamp = Clay(), np.array((0, 0.05, 0.04))
    sun.put(_soup_carrot_sun(0.142))
    for b in (90, 61, 119, 32, 148):
        sun.put(lights.lit(_soup_carrot(0.112 if b == 90 else 0.1, 0.031), (0, 0.03, -0.05), 0.16, "#ffd24a"), (0.156 * math.cos(math.radians(b)), 0.0, 0.156 * math.sin(math.radians(b))), yaw=90 - b)
    meal = Clay().put(sun, (0, 0.0, 0.07), pitch=-46)
    for j, (z, phase, high) in enumerate(((0.035, 0.0, 0.036), (-0.06, 1.0, 0.036), (-0.155, 0.0, 0.032))):
        x = np.linspace(-1, 1, fewer(34))
        row = Clay()
        for i in range(5):
            at = z - 0.016 * i
            wide = math.sqrt(0.262 ** 2 - at * at)
            y = high * np.abs(np.sin((x * wide / 0.118 + phase) * math.pi / 2 + 0.25)) ** 0.8 - 0.013 * i + 0.006
            row.tube(np.stack([x * wide, y * (1 - x ** 10) - 0.012 * x ** 10, at + 0 * x], 1), 0.0125, _SOUP_NOODLES[(i + j) % 3], 5 if clay.LOD else 7, 0.4)
        meal.put(lights.lit(row, lamp, 0.3, "#ff9a2e"))
    for x, z, w in ((0.0, -0.245, 0.075), (0.012, -0.262, 0.045)):  # its light on the water
        meal.ball((x, 0.004, z), (w, 0.005, 0.0065), "#ffb52e", 2, gloss=GLOW)
    lay(meal, (_soup_palm(0.175, -0.03, 0.092), -0.202, 0.035), (_soup_palm(0.165, 0.03, 0.092), 0.194, -0.075))
    return _bowlful(c, broth, meal, (0, h - 0.008, 0), 0.98)


# ---- what is molten or burns: lava_pot, ring_of_fire_soup
_LAVA = "#f43c10", "#ff8a1c", "#ffd84a"  # its edge, its body, its heart


def _lava_relief(ways, tones, bands, deep=0.012, soft=0.012):
    """Something molten or burning, upright in the x-y plane, its face to the chef. ways: lines of points (x, y, half its width) that run together softly.
    tones: its edge, its body, its heart; bands: how far inside the edge each of them begins, a little nearer to the chef."""
    ways, c = [curve(w, 14) for w in ways], Clay()
    lo, hi = (f([f(w, 0)[:2] for w in ways], 0) for f in (np.min, np.max))
    x, y = np.arange(lo[0] - 0.09, hi[0] + 0.09, 0.004), np.arange(lo[1] - 0.09, hi[1] + 0.09, 0.0105 if clay.LOD else 0.005)
    at, near = np.stack(np.meshgrid(x, y), -1)[:, :, None], 0
    for w in ways:
        a, d = w[:-1], np.diff(w, axis=0)
        t = np.clip(((at - a[:, :2]) * d[:, :2]).sum(-1) / np.maximum((d[:, :2] ** 2).sum(1), 1e-12), 0, 1)
        near = near + np.exp(-np.minimum((np.linalg.norm(at - a[:, :2] - d[:, :2] * t[..., None], axis=-1) - a[:, 2] - d[:, 2] * t).min(-1), 0.3) / soft)
    out = -soft * np.log(near)  # how far outside of it each spot is
    # the share of stretch k that belongs to its neighbour p, where it meets several stretches of the next row
    own = lambda p, row, k: (p[0] if k == 0 or row[k - 1][1] < p[0] else (row[k - 1][1] + row[k][0]) / 2, p[1] if k == len(row) - 1 or row[k + 1][0] > p[1] else (row[k][1] + row[k + 1][0]) / 2)
    for k, (tone, band) in enumerate(zip(tones, bands)):
        f, rows, pieces, z = out + band, [], [], deep + 0.004 * k
        for v in f:  # the stretches of each row that lie inside
            i = np.nonzero((v[1:] <= 0) != (v[:-1] <= 0))[0]
            rows.append((x[i] + (x[i + 1] - x[i]) * v[i] / (v[i] - v[i + 1])).reshape(-1, 2))
        for j, (low, high) in enumerate(zip(rows, rows[1:])):
            met = [(p, q) for p in range(len(low)) for q in range(len(high)) if low[p][0] < high[q][1] and high[q][0] < low[p][1]]
            for p, q in met:
                (a, b), (d, e) = own(low[p], high, q), own(high[q], low, p)
                pieces.append([(a, y[j]), (b, y[j]), (e, y[j + 1]), (d, y[j + 1])])
            for side, row in enumerate((low, high)):  # what ends between two rows
                for i in set(range(len(row))) - {m[side] for m in met}:
                    m = row[i].mean()
                    v, w = (np.interp(m, x, f[j + e]) for e in (side, 1 - side))
                    pieces.append([(row[i][0], y[j + side]), (row[i][1], y[j + side]), (m, y[j + side] + (y[j + 1 - side] - y[j + side]) * v / (v - w))])
        for s in (-1, 1) if k == 0 else (-1,):
            c.add([[(*p, s * z) for p in (q[0], q[i], q[i + 1])] for q in pieces for i in range(1, len(q) - 1)], [[(0, 0, s)] * 3] * sum(len(q) - 2 for q in pieces), tone, GLOW)
        for (px, py), (qx, qy) in [e for q in pieces for e in zip(q, q[1:] + q[:1]) if e[0][1] != e[1][1]] if k == 0 else ():
            c.add([[(px, py, -z), (qx, qy, -z), (qx, qy, z)], [(px, py, -z), (qx, qy, z), (px, py, z)]], [[_unit(np.array((qy - py, px - qx, 0)))] * 3] * 2, tone, GLOW)
    return c


def _lava_flung(x, y, r, turn):
    """A drop for _lava_relief() that flies in the direction `turn`: 0 is up, 90 to the right."""
    a = math.radians(turn)
    return [(x + r * q * math.sin(a), y + r * q * math.cos(a), r * w) for q, w in ((0.3, 1.0), (0.0, 0.98), (-0.7, 0.66), (-1.4, 0.3), (-1.9, 0.08))]


def _lava_laid(c, way):
    """The upright model c laid along a way (y, z): how high something was is how far along the way it is, what looked at the chef looks up from it."""
    q = curve(way, 80)
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
    p, n, col, gloss = c.arrays()
    y, z, u, v = (np.interp(p[..., 1], s, row) for row in (*q.T, *_unit(np.gradient(q, axis=0)).T))
    out = Clay()
    out.p, out.c, out.g = [np.stack([p[..., 0], y - v * p[..., 2], z + u * p[..., 2]], -1)], [col], [gloss]
    out.n = [np.stack([n[..., 0], n[..., 1] * u - n[..., 2] * v, n[..., 1] * v + n[..., 2] * u], -1)]
    return out


def _lava_crater(h, mouth):
    """A crater of black rock in flat facets, lit from inside. mouth: the direction in which its rim is low."""
    rnd, n, c = random.Random(3), 18, Clay()
    rows = [(0.334, 0.0, 0.003), (0.326, h * 0.34, 0.012), (0.305, h * 0.74, 0.012), (0.284, h + 0.014, 0.014), (0.258, h + 0.01, 0.008), (0.238, h - 0.03, 0.0)]
    p = np.zeros((n, len(rows), 3))
    for i in range(n):
        a, jag = (i + rnd.uniform(-0.25, 0.25)) * TAU / n, rnd.uniform(-0.014, 0.024)
        for j, (r, y, k) in enumerate(rows):
            b, q = a + 0.5 * (j % 2) * TAU / n, min(0.336, r + rnd.uniform(-k, k))
            rim = jag - 0.03 * max(0, 1 - (((b - mouth + math.pi) % TAU - math.pi) / 0.5) ** 2) if j in (3, 4) else rnd.uniform(-k, k) if j else 0
            p[i, j] = q * math.cos(b), y + rim, q * math.sin(b)
    tones = ("#35303d", "#423b4a", "#2b2732", "#4c4455"), ("#6e4048", "#7c4244", "#5c3842", "#874a46"), ("#c2441c", "#d8541c", "#ac3a1c", "#e0601e")
    for i in range(n):
        for j in range(len(rows) - 1):
            a, b, d, f = p[i, j], p[(i + 1) % n, j], p[(i + 1) % n, j + 1], p[i, j + 1]
            for tri in ((a, b, f), (b, d, f)) if j % 2 == 0 else ((a, b, d), (a, d, f)):
                m, (x, _, z) = _unit(np.cross(tri[1] - tri[0], tri[2] - tri[0])), np.mean(tri, 0)
                out = (x, 0.25, z) if j < 3 else (0, 1, 0) if j == 3 else (-x, 0.2, -z)
                c.add([tri], [[m if m @ out > 0 else -m] * 3], tones[max(0, j - 2)][rnd.randrange(4)], 0.35)
    return c


# ---- ring_of_fire_soup
def _hoop_fire(r):
    """A burning hoop, upright, its middle at 0: tongues of fire lick outwards and up."""
    b, fat = np.linspace(0, TAU, 40), 0.024
    ways = [np.stack([r * np.cos(b), r * np.sin(b), 0 * b + fat], 1)]
    for deg, tall in ((94, 0.092), (63, 0.066), (39, 0.09), (15, 0.058), (-6, 0.04), (121, 0.068), (145, 0.092), (168, 0.056), (188, 0.04), (-66, 0.032), (-90, 0.036), (-114, 0.032)):
        out = np.array((math.cos(math.radians(deg)), math.sin(math.radians(deg))))
        side = np.array((-out[1], out[0])) * (1 if out[0] > 0 else -1)  # the way along the hoop that leads up
        ways.append([(*(out * (r + tall * q) + side * tall * 0.6 * q ** 1.7 + (0, tall * 0.35 * q ** 1.5)), fat * 1.45 * (1 - q) ** 0.85 + 0.002) for q in np.linspace(0, 1, 7)])
    return _lava_relief(ways, ("#f0441a", "#ff9a1c", "#ffe25a"), (0, 0.0105, 0.021), 0.01, 0.007)


def _hoop_fish():
    """A big fish that leaps from right to left through a hoop, upright, seen from its side; its head is nearer to the chef than its tail."""
    at = _form((-0.262, -0.058, -0.088, 0.03, 0.03), (-0.25, -0.048, -0.088, 0.05, 0.053), (-0.218, -0.022, -0.085, 0.066, 0.07), (-0.155, 0.016, -0.07, 0.07, 0.075), (-0.055, 0.046, -0.026, 0.06, 0.068),
               (0.06, 0.038, 0.03, 0.044, 0.051), (0.145, 0.0, 0.065, 0.027, 0.032), (0.21, -0.024, 0.075, 0.017, 0.02), up=(0, 0, -1))
    back, side, belly, fin_, ray = "#2f7fe0", "#74c2f8", "#ffdc86", "#1f62c0", "#74bdf4"
    c = _skin(at, lambda t, a: back if math.sin(a) < -0.2 else belly if math.sin(a) > 0.5 else side, n=24, gloss=0.75)
    for foot, long, wide, turn in (((0.2, -0.02, 0.075), 0.11, 0.034, -66), ((0.2, -0.02, 0.075), 0.12, 0.036, 30),  # its tail, the fin on its back
                                   ((-0.13, 0.076, -0.05), 0.085, 0.024, 48), ((-0.085, 0.094, -0.035), 0.09, 0.024, 34), ((-0.035, 0.094, -0.02), 0.08, 0.024, 16)):
        b = math.radians(turn)
        c.put(_blade(foot, (long * math.cos(b), long * math.sin(b), 0), (-wide * math.sin(b), wide * math.cos(b), 0), fin_, ray))
    c.put(_blade((-0.1, -0.012, -0.12), (0.085, -0.055, 0.0), (0.022, 0.03, 0), fin_, ray))
    return c.put(_soup_eyes(0.031, 0.068, (-0.1, -0.1)), (-0.19, 0.024, -0.133), pitch=-66).put(smile(0.054, "#1d4a86", 0.0055), (-0.22, -0.044, -0.146), pitch=-66)


def _hoop_stage(way, h):
    """The round stage of a circus as a bowl; its broad rim has red and cream fields."""
    n, gold = 48 if clay.LOD else 80, "#ffc23a"
    field = lambda i: ("#e0342c", "#fff1d8")[i * 16 // n % 2]
    return _basin(way, [(0.97, 0, None), (1.0, 0.004, gold), (1.0, 0.018, gold), (0.97, 0.022, gold), (0.97, h * 0.62, field), (1.0, h * 0.8, field), (1.0, h, field), (0.985, h + 0.01, field), (0.885, h + 0.01, field),
                        (0.86, h + 0.004, gold), (0.845, h - 0.03, gold)], n, gloss=0.5)


# ---- comet_chowder
def _comet_fish(lower=False):
    """A fish that flies round the bowl as a comet: its nose at the upper left, its tail of carrot down the right side. lower: the other one, opposite, whose back is up, too."""
    way, up, r = -1 if lower else 1, 0.05, 0.176

    def on(q, out=0.0, y=0.0):
        b = math.radians(132 - max(q, 24))  # its head doesn't bend
        x, z = np.array((math.cos(b), math.sin(b))) * (r + out) - np.array((-math.sin(b), math.cos(b))) * r * math.radians(min(0, q - 24))
        return np.array((way * x, y, way * z))
    c, line = Clay(), curve([(0, -0.03), (0.07, -0.066), (0.15, -0.08), (0.26, -0.085), (0.2, -0.035), (0.185, 0), (0.2, 0.035), (0.26, 0.085), (0.15, 0.08), (0.07, 0.066), (0, 0.03)], fewer(80), True)
    for k, (tone, wide, long) in enumerate((("#fb7a12", 1, 1), ("#ffab2e", 0.68, 0.76), ("#ffe67c", 0.36, 0.5))):
        place = lambda u, v: on(62 + math.degrees(u * long / r), v * wide)[[0, 2]]
        c.put(_dough_rows([place(u, v) for u, v in line], [place(u, 0) for u in np.linspace(0.02, 0.15, 9)], [(0, 0), (0.05, 0.012), (1, 0.018)], tone, GLOW if k else 0.5), (0, 0.011 * k + 0.012, 0))
    at = _form(*[(*on(q, 0, up), w, 0.78 * w) for q, w in ((-19, 0.018), (-16, 0.037), (-11, 0.055), (-3, 0.072), (8, 0.085), (22, 0.09), (42, 0.077), (60, 0.05), (76, 0.034))])
    back, side, belly, fin_, ray = "#4d95e4", "#cfe9fb", "#ffffff", "#2f74c8", "#a5d4f7"
    c.put(_skin(at, lambda t, a: back if way * math.sin(a) < (0.3 if math.cos(a) > -0.5 else -0.3) else belly if way * math.sin(a) > 0.62 else side, n=30, gloss=0.75))
    head = on(20, 0, up)
    c.put(_soup_eyes(0.037, 0.082, (-0.1 * way, -0.1)), head + (-0.012 * way, 0.04, -0.012), pitch=-22).put(_line(at, [((0.31 if lower else 0.22) + 0.07 * u, way * ((1.2 if lower else 0.97) - 0.19 * u * u)) for u in np.linspace(-1, 1, 5)], 0.0055, "#23507c"))
    return c.put(_blade(on(42, 0, up) + (0, 0.03, -0.05), (0.075 * way, 0.01, -0.03), (0.012 * way, 0.012, 0.032), fin_, ray))


# ---- starry_night_soup
def _starry_moon(r=0.19):
    """A crescent cut from a boiled egg, lying: it looks to the right and sleeps. Its white is its rim, its yolk shines."""
    s = np.sin(np.linspace(-math.pi / 2, math.pi / 2, fewer(48)))  # from its lower horn to the upper one
    b = math.pi - s * math.radians(122)
    back = np.stack([np.cos(b), np.sin(b)], 1)
    face = back[-1, 0] - 0.72 * np.sqrt(np.maximum(0, 1 - np.abs(s) ** 2.1)) + 0.19 * np.exp(-((s - 0.03) / 0.14) ** 2) + 0.06 * np.exp(-((s + 0.33) / 0.1) ** 2)
    face = np.stack([face, s * back[-1, 1]], 1)
    u = np.array((0, 0.02, 0.07, 0.13, 0.16, 0.2, 0.28, 0.42, 0.62, 0.74, 0.81, 0.85, 0.88, 0.94, 0.985, 1))
    high = 0.36 * np.sqrt(np.maximum(0, 1 - np.abs(2 * u - 1) ** 2.6)) + np.interp(u, (0.13, 0.17, 0.84, 0.88), (0, 0.035, 0.035, 0))
    fat = np.minimum(1, np.linalg.norm(face - back, axis=1) / 0.62) ** 0.8
    x, z = np.moveaxis(back[:, None] + (face - back)[:, None] * u[:, None], -1, 0)
    pts, c = np.stack([x, 0.02 + np.outer(fat, high), z], -1) * r, Clay()
    yolk = ["#ffa51a", "#ffc52c", "#ffd84a"]
    for i, tones, gloss in ((0, ["#fffaf0"] * 3 + ["#ffdf9a"], 0.5), (4, yolk + ["#ffe97e"] + yolk[::-1], GLOW), (11, ["#ffdf9a"] + ["#fff0c4"] * 3, 0.5)):
        c.grid(pts[::-1, i:i + len(tones) + 1], [[rgb(q) for q in tones]] * (len(s) - 1), gloss)
    pen = lambda wide, *way: c.tube(curve([(q * r, 0.41 * r, w * r) for q, w in way], fewer(11)), wide * r, "#7a3a12", 6, 0.5)
    pen(0.04, (-0.73, 0.17), (-0.61, 0.065), (-0.44, 0.05), (-0.3, 0.14))
    for q, w, d in ((-0.68, 0.1, -0.075), (-0.55, 0.045, -0.035), (-0.41, 0.055, 0.02)):
        pen(0.028, (q, w), (q + d * 0.6, w - 0.065), (q + d, w - 0.12))
    pen(0.04, (-0.2, -0.28), (-0.28, -0.37), (-0.4, -0.39), (-0.5, -0.33))
    return c.ball((-0.66 * r, 0.385 * r, -0.19 * r), (0.12 * r, 0.03 * r, 0.09 * r), "#ff9448", 2, gloss=GLOW)


def _starry_nightcap(r=0.19):
    """A striped cap of paper over the upper horn of _starry_moon(r), a star for its tassel."""
    c, n, q = Clay(), 16, np.linspace(0, 1, 16)
    way = curve([(-0.2, 0.18, 0.79), (0.13, 0.21, 1.02), (0.5, 0.24, 1.05), (0.82, 0.27, 0.84), (0.95, 0.3, 0.5)], n) * r
    c.tube(way, np.interp(q, (0, 0.15, 0.5, 0.8, 1), (0.37, 0.38, 0.3, 0.165, 0.07)) * r, ["#3a8be8" if i // 2 % 2 == 0 else "#eef6ff" for i in range(n)], fewer(14), 0.6)
    d = (way[1] - way[0]) / np.linalg.norm(way[1] - way[0])
    side = np.cross((0, 1, 0), d)
    c.tube([way[0] + (side * math.cos(b) + np.cross(d, side) * math.sin(b)) * 0.365 * r for b in np.linspace(0, TAU, fewer(18) + 1)], 0.095 * r, "#ffffff", fewer(8), 0.4, cap=False)
    return c.put(lights.star(0.29 * r, 0.02), way[-1] + (0.006, 0, -0.2 * r), yaw=10)


def _starry_cloud(puffs, foot):
    """A cloud, lying: one long noodle coiled up inwards. puffs: the rounds that give it its outline (x, z, radius), all seen from 0; foot: z of its flat side."""
    r, gap, turns = 0.0135, 0.0255, 3

    def within(ring, by):  # the same outline, smaller by that much all round
        t = np.roll(ring, -1, 0) - np.roll(ring, 1, 0)
        p = ring + np.stack([-t[:, 1], t[:, 0]], 1) * by / np.linalg.norm(t, axis=1)[:, None]
        p = p[np.linalg.norm(p[:, None] - ring, axis=2).min(1) > 0.98 * by]
        return _evenly(np.concatenate([p, p[:1]]), 301)[:-1]
    b = np.linspace(0, TAU, 300, endpoint=False)
    d, far = np.stack([np.cos(b), np.sin(b)], 1), [0 * b]
    for x, z, q in puffs:
        on = d @ (x, z)
        far.append(on + np.sqrt(np.maximum(0, q * q - x * x - z * z + on * on)))
    ring = within(d * np.minimum(np.max(far, 0), foot / np.minimum(d[:, 1], -0.01))[:, None], r)
    c, line = _dough_rows(within(ring, 0.8 * r)[::4], (0, 0), [(0, 0), (0, 0.01), (1, 0.03)], "#eec778", 0.3), []  # nothing dark shows between its turns
    for i in range(turns):
        line += [np.roll(ring, -np.argmin(np.hypot(*(ring - (-0.05 + 0.05 * i, foot)).T)), 0)]  # it steps inwards on the flat side
        ring = within(ring, gap) if i < turns - 1 else ring
    line = _evenly(np.concatenate(line)[:-30], 700)
    for _ in range(30):  # rounds its corners
        line[1:-1] = (line[:-2] + 2 * line[1:-1] + line[2:]) / 4
    q = np.linspace(0, 1, 80 if clay.LOD else 225)
    x, z = _evenly(line, len(q)).T
    return c.tube(np.stack([x, 0.012 + 0.022 * q, z], 1), r * np.minimum(1, 0.4 + 40 * np.minimum(q, 1 - q)), _SOUP_NOODLES[0], 5 if clay.LOD else 8, 0.45)


def _starry_bean(size, colour):
    """_soup_bean() with its pale eye."""
    return _soup_bean(size, colour).ball((0, 0.33 * size, 0.27 * size), (0.2 * size, 0.06 * size, 0.09 * size), "#f6cdb4", 1, pitch=36, gloss=0.4)


def comet_chowder():
    """Two fish with blazing tails of carrot chase each other round a star that shines in the milk."""
    navy, ice, broth, h = "#1d3f9a", "#a6dcff", "#2554b0", 0.12
    c = _soup_bowl(_circle(0.314), h, navy, ice, "#2450a8", fewer(48)).put(_broth(_circle(0.314), h - 0.008, broth, n=fewer(48)))
    meal = Clay()
    for i, (r, tone) in enumerate(((0.24, "#2f66c4"), (0.2, "#4f8bdc"), (0.16, "#a4ccf5"), (0.125, "#f6fbff"))):
        meal.lathe([(r, 0.002 + 0.001 * i), (r * 0.99, 0.003 + 0.001 * i), (0, 0.003 + 0.001 * i)], tone, fewer(40), (0, 0, 0.01), 0.8)
    meal.put(_comet_fish(), (0, 0, 0.012)).put(_comet_fish(True), (0, 0, -0.022)).put(lights.star(0.07, 0.03), (0, 0.03, 0.022), pitch=-20)
    return _bowlful(c, broth, meal, (0, h - 0.008, 0), 0.97)


def lava_pot():
    """A crater of black rock: beans drift as crust on the glowing lake; from its middle the lava leaps up, throws slices of carrot and runs over the rim."""
    deep, h = _LAVA[0], 0.086
    c = lights.lit(_lava_crater(h, -1.72), (-0.045, 0.05, -0.37), 0.17, "#ff6a1f", 0.8).put(_broth(_circle(0.25), h - 0.014, deep, 0.98, fewer(40)))
    meal = Clay().lathe([(0.252, 0), (0.246, 0.004), (0.236, 0.0042), (0, 0.0045)], [deep, deep, "#ffab26"], fewer(40), gloss=GLOW)
    for i, (deg, r, size, turn) in enumerate(((-66, 0.194, 0.068, 0), (-21, 0.194, 0.07, 5), (25, 0.194, 0.07, -5), (70, 0.194, 0.064, 6), (113, 0.194, 0.068, -4), (156, 0.194, 0.068, 0), (199, 0.194, 0.068, 4), (-121, 0.194, 0.06, -4),
                                              (-41, 0.112, 0.056, 0), (26, 0.114, 0.055, 10), (154, 0.114, 0.055, 0), (213, 0.112, 0.057, -8))):
        b = math.radians(deg)
        crust = Clay().lathe([(1, 0), (0, 0)], "#d23a10", fewer(20), gloss=0.3)
        crust = Clay().put(crust, (0, 0.007, 0), scale=(size * 1.24, 1, size * 0.78)).put(_soup_bean(size, ("#4a1518", "#5a1a1c", "#3e1216")[i % 3]), (0, 0.018, 0))
        meal.put(crust, (r * math.cos(b), 0, r * math.sin(b)), yaw=turn - 90 - deg)
    over = [(-0.058, 0.046, 0.05), (-0.056, 0.1, 0.042)] if food.DISHES else []  # in the pot the stream ends on the lake
    up = _lava_relief([over + [(-0.04, 0.16, 0.04), (-0.016, 0.22, 0.044), (-0.002, 0.275, 0.064), (0, 0.33, 0.088), (0, 0.377, 0.08), (0, 0.457, 0.064), (0.002, 0.53, 0.052), (0.01, 0.58, 0.047), (0.016, 0.602, 0.046)],
                       [(-0.03, 0.377, 0.055), (-0.085, 0.462, 0.043), (-0.135, 0.488, 0.034), (-0.18, 0.466, 0.032), (-0.205, 0.422, 0.043)],
                       [(0.03, 0.387, 0.055), (0.085, 0.49, 0.043), (0.138, 0.522, 0.034), (0.186, 0.497, 0.032), (0.211, 0.448, 0.043)],
                       _lava_flung(-0.09, 0.616, 0.03, -22), _lava_flung(0.122, 0.638, 0.031, 24)], _LAVA, (0, 0.017, 0.036))
    for x, y, r in ((-0.208, 0.616, 0.051), (0.232, 0.605, 0.046)):
        up.put(_cored_carrot_slice(r, r * 0.56), (x, y, -0.008), yaw=-18, pitch=-78)
    # down the outside, over the rim, across the lake, then up, leaning back
    meal.put(_lava_laid(up, [(-0.058, -0.312), (-0.03, -0.304), (-0.002, -0.28), (0.006, -0.24), (0.006, -0.12), (0.01, -0.03), (0.043, 0.03), (0.082, 0.061), (0.319, 0.246), (0.36, 0.278)]))
    return _bowlful(c, deep, meal, (0, h - 0.014, 0), 0.98)


def _soup_star_egg(r=0.07):
    """Half an egg cut as a star, its yolk shines."""
    a = np.arange(10) * math.pi / 5 + math.pi / 2
    o = [((r if i % 2 == 0 else r * 0.62) * math.cos(b), (r if i % 2 == 0 else r * 0.62) * math.sin(b)) for i, b in enumerate(a)]
    c = _dough_rows(o, [(0, 0)], [(0.12, 0.0), (0.0, r * 0.2), (0.03, r * 0.34), (0.12, r * 0.38), (1, r * 0.38)], ["#f3dfc2", "#fffaf0", "#fffaf0", "#fffaf0"], 0.5)
    return c.put(lights.star(r * 0.78, r * 0.2, slim=0.6), (0, r * 0.36, 0))


def starry_night_soup():
    """The moon is cut from an egg and sleeps in its nightcap over a hill of beans, egg stars and a cloud of noodles round it."""
    night, h = "#17154a", 0.115
    c = _soup_bowl(_circle(0.312), h, "#3a2f9a", "#a79cf5", "#2a2478", fewer(48)).put(_broth(_circle(0.312), h - 0.008, night, n=fewer(48)))
    meal, near = Clay(), Clay()
    for i, (q, tone) in enumerate(((0.21, "#1f1d60"), (0.175, "#2a2878"), (0.135, "#383590"))):  # its light in the sky
        meal.lathe([(q, 0.001 + 0.0008 * i), (0, 0.001 + 0.0008 * i)], tone, fewer(36), (-0.03, 0, 0.05), 0.5)
    moon = _starry_moon()
    if food.DISHES:
        moon.put(_starry_nightcap())
    meal.put(moon, (-0.053, 0.045, 0.05), pitch=-28)
    for x, z, q in ((0.262, 0.03, 0.058), (-0.268, 0.045, 0.044)):
        meal.put(_soup_star_egg(q), (x, 0.03, z), pitch=-26)
    near.put(_starry_cloud(((-0.094, -0.006, 0.054), (-0.01, 0.044, 0.064), (0.08, -0.002, 0.058), (-0.01, 0, 0.06)), -0.06), (0.1, 0.05, -0.072), pitch=-34)
    for i, (x, y, z, turn) in enumerate(((-0.215, 0, -0.125, 30), (-0.13, 0, -0.16, 195), (-0.04, 0, -0.178, -8), (0.05, 0, -0.178, 172), (0.14, 0, -0.158, -14), (0.22, 0, -0.12, 150),
                                         (-0.155, 0.03, -0.2, 14), (-0.06, 0.034, -0.228, 188), (0.04, 0.034, -0.23, 4), (0.135, 0.03, -0.206, 164))):
        near.put(Clay().put(_starry_bean(0.052, ("#a32a3e", "#83192e", "#b8354b")[i * 2 % 3]), yaw=turn), (x, y + 0.018, z), pitch=-28)
    return _bowlful(c, night, meal.put(lights.lit(near, (-0.05, 0.17, -0.06), 0.24, "#ffd45a", 0.4)), (0, h - 0.008, 0))


def _soup_eyes(size=0.02, gap=0.055, look=(0.0, 0.0), fine=2):
    """eyes() with fewer corners. look: where they look, right and away from the chef, in shares of an eye. fine: 1 for tiny ones."""
    c = Clay()
    for x in (-gap / 2, gap / 2):
        c.ball((x, size, 0), size, "#ffffff", fine if clay.LOD else 2, gloss=0.8).ball((x + size * look[0], size * 1.36, size * (look[1] - 0.42)), size * 0.64, "#20202a", 2 - clay.LOD, gloss=0.4)
        c.ball((x + size * (0.2 + look[0]), size * 1.86, size * (look[1] - 0.55)), size * 0.2, "#ffffff", 1, gloss=1.0)
    return c


def ring_of_fire_soup():
    """In the circus: a fish leaps through a ring of fire over a pool of milk, two mushrooms are its feet."""
    milk, way, h, r = "#fff8ea", _circle(0.318), 0.075, 0.158
    c = _hoop_stage(way, h).put(_broth(way, h - 0.014, milk, 0.86, fewer(48)))
    meal, feet = Clay(), Clay()
    for s in (-1, 1):
        feet.put(_toadstool(0.068, 0.062, seed=s + 1), (s * 0.152, -0.006, -0.172), pitch=20, roll=-s * 6)
    act = _hoop_fire(r + 0.022).put(_hoop_fish())
    act.tube([(r * math.cos(b), r * math.sin(b), 0) for b in np.linspace(0, TAU, fewer(40) + 1)], 0.012, "#6a2418", fewer(10), 0.7, cap=False)
    meal.put(lights.lit(feet, (0, 0.15, -0.02), 0.25, "#ff9a1c", 0.6)).put(act, (0, 0.104, -0.025), pitch=62)
    return _bowlful(c, milk, meal, (0, h - 0.014, 0))


def _soup_petal(base, tip, side, up, colours, gloss=GLOW):
    """A petal cut with a knife: four facets above, two below. side, up: half its width, its thickness."""
    base, tip, side, up = (np.asarray(v, float) for v in (base, tip, side, up))
    m = base + (tip - base) * 0.55
    p = [(base, m + up, m - side), (m - side, m + up, tip), (tip, m + up, m + side), (m + side, m + up, base), (base, m - side, tip), (base, tip, m + side)]
    out = [up * 2 - side, up * 2 - side, up * 2 + side, up * 2 + side, -up, -up]
    return Clay().add(p, [[o] * 3 for o in out], [colours[k] for k in (0, 0, 1, 1, 0, 0)], gloss)


def _soup_deep_bowl(way, h, body, rim, inner, water, n):
    """A bowl of any outline whose inner wall shows its colour all round the broth, which lies 0.03 below its rim."""
    return _basin(way, [(0.6, 0, None), (0.66, 0.006, body), (0.86, h * 0.3, body), (0.96, h * 0.64, body), (1.0, h * 0.96, body), (1.012, h + 0.004, rim), (0.985, h + 0.013, rim), (0.955, h + 0.004, inner), (0.87, h - 0.036, inner)], n).put(_broth(way, h - 0.03, water, 0.89, n))


# ---- night_fishing
def _soup_stem_boat(length=0.47, wide=0.19, deep=0.11, rise=0.055):
    """A thick white stem of bok choy as a boat along x, its keel on y = 0; it ends in green leaves as bow and stern."""
    u, v = np.linspace(-1, 1, fewer(24) + 1), np.linspace(-1, 1, 11)
    half = wide / 2 * np.maximum(0.05, 1 - np.abs(u) ** 2.4) ** 0.6
    keel, rim = (rise + deep * 0.45) * np.abs(u) ** 2.6, deep + rise * np.abs(u) ** 2.0
    white, vein, c = "#fbfdf0", "#d3e6a8", Clay()
    for inside_, grow in ((0, 0.0), (1, 0.014)):
        pts = np.array([[(x * length / 2, k + grow + (m - k) * abs(w) ** 1.7, (b - grow * 0.8) * math.sin(w * math.pi / 2)) for w in v] for x, b, k, m in zip(u, half, keel, rim)])
        tone = [[rgb("#e6f2c8" if inside_ else vein if j % 3 == 1 else white) for j in range(10)] for _ in u[1:]]
        c.grid(pts if inside_ else pts[::-1], tone, 0.6)
    for s in (-1, 1):  # its thick edge
        c.tube(np.stack([u * length / 2, rim + 0.002, s * half * 0.98], 1), 0.0115, "#ffffff", 7, 0.6)
    for s in (-1, 1):
        for turn, size, z in ((2, 0.14, 0.03), (62, 0.12, 0.015), (30, 0.155, -0.012)):  # degrees outwards
            leaf = Clay().put(_bok_choy_leaf(size, size * 0.72, 0.12, 0.03, -0.02), pitch=-90)
            c.put(leaf, (s * length * 0.44, rise + deep * 0.66, z), roll=-s * turn)
    return c


def _soup_salmon_sail(h, w):
    """A slice of salmon as a sail, upright in the x-y plane: its luff on x = 0, blown out to the chef, white lines between its flakes, silver skin along its outer edge."""
    pink, dark, fat, skin = "#ff9a80", "#f47f68", "#fff0e6", "#7fa8d0"
    t = np.array((0, 0.13, 0.17, 0.31, 0.35, 0.49, 0.53, 0.67, 0.71, 0.86, 1.0))
    s = np.linspace(0, 1, fewer(10) + 1)
    far = w * (1 - t) ** 0.62
    at = lambda z: np.array([[(f * q, h * k - 0.03 * math.sin(math.pi * q) * (1 - k) + 0.02 * q * (1 - k), z - 0.045 * math.sin(math.pi * min(1, q * 0.9 + 0.05)) * (1 - k) ** 0.5) for q in s] for k, f in zip(t, far)])
    c = Clay()
    for z, turn in ((-0.008, -1), (0.008, 1)):
        p = at(z)
        c.grid(p[::turn], [[rgb(fat if i % 2 and i < 9 else pink)] * (len(s) - 1) for i in range(len(t) - 1)][::turn], 0.6)
    p = at(0.0)
    return c.tube(p[:, -1], 0.0105, skin, 6, 0.8).tube(p[0], 0.0095, dark, 6, 0.5).tube(p[:, 0], 0.0095, dark, 6, 0.5)


def _soup_yellow_lamp(r):
    """A round lamp with gold caps on a ring, upright; its bright heart looks to the chef."""
    c = _shining_ball(r, ("#ffb01c", "#ffd42a", "#fff7b0"), (0.42, 0.8), 0, 12, 26)
    for s in (-1, 1):
        c.lathe([(r * 0.5, s * r * 0.84), (r * 0.52, s * r * 0.98), (r * 0.36, s * r * 1.12), (0, s * r * 1.12)][::s], "#d98a2c", fewer(16), gloss=0.8)
    return c


# ---- big prawns: fire_dance_ramen, lantern_river
def _soup_big_prawn(body, head, look=(0.25, 0.1), eye=0.025):
    """A big prawn seen from its side, upright in the x-y plane. body: keys (x, y, half its width) from its neck to its tail; head: from its neck to its nose; look: where its eyes look, as for _soup_eyes()."""
    red, pale = "#ee4a24", "#ffe0cc"
    ring = lambda keys: [(x, y, 0, w, w * 0.93) for x, y, w in keys]
    c = _prawn(*ring(body), rings=7, fan=0.075, up=(0, 0, -1), wide=0.46, colour=red, pale=pale, n=16)
    c.put(_skin(_form(*ring(head), up=(0, 0, -1)), red, np.linspace(0, 1, fewer(15)), n=16, gloss=0.6))
    (x, y, w), x1 = head[1], head[2][0]
    return c.put(_soup_eyes(eye, eye * 2.1, look), (x + 0.1 * (x1 - x), y + eye * 0.4, -w * 0.62), pitch=-58)


# ---- fire_dance_ramen
def _soup_fire_dancer():
    """It dances upright, its belly, its nose and its arms to the right."""
    c = _soup_big_prawn([(0.003, 0.193, 0.046), (-0.032, 0.165, 0.052), (-0.058, 0.108, 0.049), (-0.046, 0.055, 0.041), (-0.008, 0.026, 0.031), (0.026, 0.03, 0.022)], [(-0.004, 0.194, 0.056), (0.036, 0.226, 0.05), (0.08, 0.236, 0.03), (0.122, 0.232, 0.007)])
    for x, y, far, high in ((0.03, 0.168, 0.075, 0.05), (0.012, 0.142, 0.085, 0.02)):  # arms
        c.tube(curve([(x, y, -0.02), (x + far * 0.55, y - 0.014, -0.03), (x + far, y + high, -0.03)], fewer(8)), np.linspace(0.0125, 0.0085, fewer(8)), "#ee4a24", 6, 0.5)
    for bow in (0, 1):  # feelers
        c.tube(curve([(0.1, 0.24, -0.01), (0.085 - 0.02 * bow, 0.285 - 0.01 * bow, -0.01), (0.03 - 0.025 * bow, 0.312 - 0.02 * bow, -0.01), (-0.03 - 0.02 * bow, 0.3 - 0.02 * bow, -0.01)], fewer(10)), np.linspace(0.0065, 0.004, fewer(10)), "#c62f14", 5, 0.5)
    return c


# ---- lantern_river
def _river_leaf_boat(length=0.55, wide=0.17, deep=0.085, rise=0.11):
    """A leaf of bok choy as a gondola along x, its keel on y = 0; both ends rise and roll in."""
    high, ends = lambda u: np.abs(u) ** 2.4, length / 2
    keel, rim, half = lambda u: (rise + deep * 0.75) * high(u), lambda u: deep + rise * high(u), lambda u: wide / 2 * np.maximum(0.0, 1 - high(u)) ** 0.6 + 0.008
    c, u, v = Clay(), np.linspace(-1, 1, fewer(30) + 1), np.linspace(-1, 1, 9)
    for within, up in ((0, 0.0), (1, 0.012)):
        pts = np.array([[(ends * a, keel(a) + up + (rim(a) - keel(a) - up * 0.3) * w * w, (half(a) - up * 0.8) * math.sin(w * math.pi / 2)) for w in v] for a in u])
        c.grid(pts if within else pts[::-1], "#c4e88c" if within else [[rgb(("#6cc24c", "#46a83c", "#46a83c", "#2f8f36")[min(j, 7 - j)]) for j in range(8)] for _ in u[1:]], 0.55)
    q = np.linspace(0, 1, fewer(12))
    a, r = 2.35 - 5.2 * q, 0.038 * (1 - 0.55 * q)
    for s in (-1, 1):
        c.tube(np.stack([ends * u, rim(u) + 0.001, s * half(u) * 0.99], 1), 0.0105, "#eef9d4", 7, 0.6)
        c.tube(np.stack([s * (ends - 0.023 - np.cos(a) * r), rise + deep - 0.031 + np.sin(a) * r, 0 * q], 1), 0.0135 - 0.006 * q, "#8fd45c", 8, 0.6)  # its rolled end
    w = np.array((0.3, 0.6, 0.96))
    for i in (-3, -2, -1, 1, 2, 3):  # its veins
        t = i * 0.19 + math.copysign(0.13, i) * w
        c.tube(np.stack([ends * t, keel(t) + (rim(t) - keel(t)) * w * w - 0.001, -half(t) * np.sin(w * math.pi / 2) + 0.001], 1), (0.002, 0.0055, 0.0035), "#b9e88a", 5, 0.5)
    return c


def _river_ferryman():
    """A prawn that stands upright and looks to the right, with a flat hat of two slices of carrot."""
    c = _soup_big_prawn([(0.0, 0.2, 0.044), (-0.034, 0.168, 0.052), (-0.052, 0.112, 0.048), (-0.036, 0.062, 0.04), (-0.002, 0.034, 0.03), (0.03, 0.03, 0.021)], [(-0.008, 0.2, 0.052), (0.03, 0.232, 0.05), (0.075, 0.236, 0.03), (0.115, 0.226, 0.007)])
    for x, y, far, high in ((0.02, 0.17, 0.06, -0.01), (0.0, 0.135, 0.07, 0.0)):  # arms
        c.tube(curve([(x, y, -0.02), (x + far * 0.55, y - 0.02, -0.04), (x + far, y + high, -0.05)], fewer(8)), np.linspace(0.0125, 0.0085, fewer(8)), "#ee4a24", 6, 0.5)
    hat = Clay().lathe([(0.059, 0), (0.062, 0.006), (0.059, 0.0135), (0.037, 0.015)], ["#ee6a10", "#ff9430", "#ffb04a"], fewer(24), gloss=0.5).lathe([(0.0385, 0.0125), (0.0385, 0.026)], "#c81e2c", fewer(20), gloss=0.5)
    hat.lathe([(0.037, 0.026), (0.037, 0.041), (0.032, 0.046), (0, 0.047)], ["#ff9430", "#ffb04a", "#ffc566"], fewer(20), gloss=0.5)
    return c.put(hat, (0.03, 0.275, 0.0), pitch=-14, roll=-10)


def _river_carrot_lamp(r=0.108, long=0.168):
    """A short fat carrot hollowed out as a lantern: a star cut into it shines, it has a gold foot, a tassel and its green on top; it hangs from y = 0."""
    side = curve([(0.0, -0.99), (0.22, -0.97), (0.54, -0.74), (0.85, -0.46), (0.99, -0.2), (0.92, -0.05), (0.55, 0.0), (0, 0.0)], fewer(26)) * (r, long)
    c, n, red, gold = Clay(), 24 if clay.LOD else 48, "#c21f26", "#f6bd3a"
    a, t = np.linspace(0, TAU, n, endpoint=False), np.linspace(0, 1, len(side))
    tone = lambda f, q: "#ff9a1c" if f > 0.55 and q > 0.06 else "#f2700f"  # f: how far it looks to the chef
    c.grid([[(w * math.cos(b), y, w * math.sin(b)) for w, y in side] for b in a], [[rgb(tone(f, q)) for q in t[1:]] for f in -np.sin(a + TAU / n / 2)], GLOW, wrap_u=True)
    wide = lambda q: float(np.interp(-long * q, side[:, 1], side[:, 0]))
    for q, s in ((0.2, 1), (0.34, -1), (0.62, 1), (0.74, -1)):  # its wrinkles
        c.tube([(1.01 * wide(q) * math.cos(b), 0.004 * math.cos(3 * b) - long * q, 1.01 * wide(q) * math.sin(b)) for b in math.pi * (1.5 + s * np.linspace(0.42, 0.2, 5))], r * np.array((0.02, 0.055, 0.05, 0.04, 0.01)), "#dd5a08", 5, 0.4)
    c.put(lights.star(0.072, 0.012, ("#ffe45c", "#fff6c0", "#ffffff")), (0, -0.4 * long, -0.95 * wide(0.4)), pitch=-80)
    c.lathe([(r * 0.8, -r * 0.13), (r * 0.84, 0.0), (r * 0.62, r * 0.12), (r * 0.6, r * 0.2), (0, r * 0.22)], [gold, red, red, gold], fewer(28), gloss=0.7)
    c.lathe([(0, -long * 1.06), (r * 0.3, -long * 1.05), (r * 0.37, -long * 0.97), (r * 0.31, -long * 0.9)], [red, gold, red], fewer(24), gloss=0.7)
    c.put(lights.tassel_of(0.085), (0, -long * 1.03, 0), pitch=-90)
    for k in (-1, 0, 1):
        c.put(_blade((0, 0.16 * r, 0.012), (k * r * 0.62, r * (0.68 - 0.2 * abs(k)), 0), (r * 0.19, -r * 0.13 * k, 0.0), "#3f9a3b", "#7cc653", thick=0.4))
    return c


def lantern_river():
    """A prawn is the ferryman of a boat of bok choy; at its bow hangs a big lantern cut from a carrot."""
    h, water, wood = 0.092, "#1b1f5e", "#d99a50"
    c = _soup_deep_bowl(_circle(0.325), h, "#a8161f", "#f6bd3a", "#c21f26", water, fewer(48))
    meal, ship, lamp = Clay(), Clay(), np.array((0.138, 0.318, -0.03))
    ship.put(_river_leaf_boat(), pitch=-16).put(_river_ferryman(), (-0.128, 0.035, 0.0), scale=1.1)
    ship.tube([(0.014, 0.248, -0.08), (-0.215, 0.046, -0.08)], 0.0105, wood, 7, 0.4).ball((-0.235, 0.028, -0.08), (0.05, 0.022, 0.007), wood, 2, gloss=0.4, roll=42)  # his oar
    ship.tube(curve([(0.232, 0.13, 0.0), (0.268, 0.23, 0.0), (0.264, 0.34, 0.0), (0.212, 0.41, -0.01), (0.152, 0.402, -0.03), (0.138, 0.355, -0.04)], 16), 0.0115, wood, 7, 0.4)
    ship = lights.lit(ship, lamp + (0, -0.08, -0.07), 0.34, "#ffc23a", 0.8).put(_river_carrot_lamp(), lamp)
    for x, z, w in ((-0.15, -0.19, 0.08), (-0.07, -0.225, 0.11), (0.02, 0.17, 0.12), (-0.13, 0.12, 0.06)):  # ripples, then its light on the water
        meal.ball((x, 0.002, z), (w, 0.004, 0.007), "#5a62c8", 2, gloss=0.8)
    for x, z, w in ((0.13, -0.175, 0.085), (0.115, -0.206, 0.066), (0.128, -0.236, 0.042)):
        meal.ball((x, 0.003, z), (w, 0.005, 0.0115), lights.GOLD[1], 2, gloss=GLOW)
    return _bowlful(c, water, meal.put(ship, (0.01, -0.004, -0.11), pitch=56), (0, h - 0.03, 0), 0.95)


def _soup_cloud(spots):
    """A cloud of milk foam from balls (x, y, z, r); darker below."""
    c, tones = Clay(), ("#ffffff", "#e6ecfa", "#a9b6dc")
    for i, (x, y, z, r) in enumerate(spots):
        c.ball((x, y, z), (r, r * 0.9, r * 0.86), tones[0], 3 if r > 0.075 - 0.02 * (not clay.LOD) else 2, gloss=0.25)
    low, high = c.bounds()[0][1], c.bounds()[1][1]
    for i, p in enumerate(c.p):
        t = (p[..., 1].mean(1) - low) / (high - low)
        c.c[i] = np.array([rgb(tones[0] if q > 0.46 else tones[1] if q > 0.25 else tones[2]) for q in t])
    return c


def _soup_noodle_bolt(length=0.28, wide=0.1):
    """Lightning of noodles, lying: from far away to its point at the chef; its middle strands are white-hot."""
    way = [(0.30, 0.5), (-0.02, 0.12), (-0.14, 0.0), (0.05, -0.012), (0.26, -0.03), (0.1, -0.22), (-0.14, -0.5)]
    c, k = Clay(), 2 if clay.LOD else 6
    pts = np.array([np.array(a) * (1 - t) + np.array(b) * t for a, b in zip(way, way[1:]) for t in np.linspace(0, 1, k, endpoint=False)] + [way[-1]])
    t = np.linspace(0, 1, len(pts))
    for i in range(5):
        f = (i - 2) / 2
        squeeze = np.minimum(1, 0.8 + t) * np.minimum(1, 3.2 * (1 - t) + 0.02)
        x, z = pts[:, 0] * wide * 2 + f * wide * 0.46 * squeeze, pts[:, 1] * length - f * 0.13 * wide + 0.05 * length * (1 - abs(f)) * (t == 0)
        tone = ("#ffac1c", "#ffd23c", "#fff3a0", "#ffd23c", "#ffac1c")[i]
        c.tube(np.stack([x, 0.013 + 0.014 * (1 - abs(f)) + 0 * x, z], 1), wide * 0.108 * np.maximum(0.12, np.minimum(1, 5 * (1 - t))), tone, fewer(8), GLOW)
    return c


def thunder_noodles():
    """A grumpy cloud of milk foam throws a bolt of noodles into the soup; the prawns jump."""
    slate, rain, broth, h = "#50658f", "#a9d2f2", "#4a68a8", 0.115
    c = _soup_bowl(_circle(0.31), h, slate, rain, "#3f5179", fewer(48)).put(_broth(_circle(0.31), h - 0.008, broth, n=fewer(48)))
    meal = Clay().put(noodles(0.225, 0.035, "#ffe9b4", 8, 3, 0.0125), (0, -0.004, -0.02))
    cloud = _soup_cloud([(0, 0.0, 0, 0.1), (-0.105, -0.012, 0.005, 0.074), (0.105, -0.012, 0.005, 0.074), (-0.055, 0.055, 0.02, 0.08), (0.055, 0.048, 0.02, 0.076), (-0.175, -0.026, 0.01, 0.054), (0.178, -0.026, 0.01, 0.056)])
    cloud.put(_soup_eyes(0.026, 0.078), (0, 0.03, -0.08), pitch=-40)
    for k in (-1, 1):
        cloud.tube([(k * 0.014, 0.058, -0.108), (k * 0.044, 0.074, -0.1), (k * 0.076, 0.09, -0.08)], [0.006, 0.0095, 0.006], "#4c5a8c", 7, 0.5)
    cloud.tube([(0.032 * q, -0.004 - 0.016 * q * q, -0.1 + 0.004 * q * q) for q in np.linspace(-1, 1, 7)], 0.006, "#4c5a8c", 6, 0.5)
    meal.put(lights.lit(cloud, (0.0, -0.13, -0.09), 0.16, "#ffd23c"), (0, 0.115, 0.135), pitch=14)
    meal.put(_soup_noodle_bolt(0.27, 0.115), (0.0, 0.088, -0.118), pitch=-22)
    one = lights.lit(Clay().put(_soup_dancer(1.05), pitch=30, roll=16), (0.17, 0.03, 0.02), 0.24, "#ffd23c")
    meal.put(one, (-0.212, 0.03, -0.075)).put(_other_way_round(one), (0.212, 0.02, -0.085))
    return _bowlful(c, broth, meal, (0, h - 0.008, 0), 0.99)


def _soup_sun_face(r=0.08, rays=0.125):
    """The sun, lying: a disc with a smile and long and short rays."""
    c = lights.rays(r * 0.82, rays, 14, ("#ff7d14", "#ffb52e", "#fff38a"), 0.016, 0.74)
    c.lathe([(r, 0.0), (r * 0.98, 0.018), (r * 0.86, 0.026), (r * 0.5, 0.031), (0, 0.033)], ["#ff8a1c", "#ffb52e", "#ffd84f", "#ffe778"], fewer(30), gloss=GLOW)
    for k in (-1, 1):
        c.ball((k * r * 0.34, 0.031, r * 0.14), (r * 0.1, 0.006, r * 0.15), "#6b2f10", 1, gloss=1.0).ball((k * r * 0.6, 0.028, -r * 0.2), (r * 0.15, 0.004, r * 0.1), "#ff9a3c", 1, gloss=GLOW)
    return c.put(_little_smile(r * 0.6, "#6b2f10", r * 0.055), (0, 0.03, -r * 0.16))


# ---- day_and_night_soup
def day_and_night_soup():
    """Half of the bowl is a sun: day over white milk. The other half is night over dark beans."""
    navy, gold, night, h, r = "#26307c", "#ffb92e", "#1d1846", 0.12, 0.267
    n = fewer(60)
    two = lambda x, y: lambda i: x if math.cos((i + 0.5) * TAU / n) > 0 else y
    ring = _circle(0.284)
    c = _basin(ring, [(0.68, 0, None), (0.74, 0.006, two("#d9731a", navy)), (0.88, h * 0.3, two("#f08a1c", navy)), (0.99, h * 0.94, two(gold, navy)), (1.015, h + 0.004, two("#ffd964", "#6f7fe0")), (0.995, h + 0.014, two("#ffe592", "#8f9cf2")), (0.945, h + 0.004, two("#ffe592", "#8f9cf2")), (0.93, h - 0.03, two(gold, "#1a2260"))], n).put(_broth(ring, h - 0.008, night, 0.94, n))
    for i in range(9):  # the bowl's own rays
        a = math.radians(-80 + 20 * i)
        at = lambda b, q, y: np.array((q * math.cos(a + b), y, q * math.sin(a + b)))
        top, tip, low = at(0, 0.283, h + 0.013), at(0, 0.34 if i % 2 == 0 else 0.325, h * 0.86), at(0, 0.258, h * 0.42)
        for s, up, down in ((-1, "#ffb020", "#d9731a"), (1, "#ffe06a", "#f08a1c")):
            side = at(s * 0.15, 0.284, h + 0.004)
            c.add([[side, tip, top]], [[(0, 1, 0)] * 3], up, GLOW).add([[side, tip, low]], [[at(s * 0.6, 1, -0.3)] * 3], down, 0.5)
    meal, m = Clay(), r / 2
    border = lambda z: math.sqrt(max(0, m * m - (z - m) ** 2)) if z > 0 else -math.sqrt(max(0, m * m - (z + m) ** 2))
    zs = np.sin(np.linspace(-math.pi / 2, math.pi / 2, fewer(32))) * r
    rows = [[(x, y, z) for x, y in ((lo, 0.0), (lo + min(0.012, w), 0.016), (lo + w * 0.5, 0.017), (hi, 0.014))] for z in zs for lo, hi in [(border(z), math.sqrt(max(0, r * r - z * z)))] for w in [max(0.0004, hi - lo)]]
    meal.grid(rows, "#fffdf8", 0.8, normals=np.tile((0.0, 1.0, 0.0), (len(rows), 4, 1)))
    meal.tube([(border(z), 0.01, z) for z in zs], 0.013, "#ffffff", fewer(8), 0.6)
    sun, moon = np.array((0.062, 0.02, -0.118)), np.array((-0.062, 0.03, 0.118))
    for q, y, tone in ((0.142, 0.0, "#fff6d8"), (0.122, 0.0012, "#ffedb0"), (0.1, 0.0024, "#ffe08a")):  # its light on the milk
        meal.lathe([(q, y - 0.002), (q * 0.99, y), (0, y)], tone, fewer(36), sun * (1, 0, 1) + (0, 0.0175, 0), 0.6)
    for i, (x, _, z, yaw) in enumerate(scatter(110, 0.255, 8)):
        if x < border(z) - 0.024:
            meal.put(_soup_bean(0.0265, ("#6b2f4e", "#7d3a58", "#582543")[i % 3]), (x, 0.004 + 0.006 * (i % 3), z), yaw=yaw)
    meal.put(_soup_sun_face(0.076, 0.124), sun, pitch=-14)
    face = lights.moon(0.098, 0.036, bite=0.66, turn=26)
    for x, z, w, bow in ((-0.08, 0.0, 0.0095, -0.006), (-0.047, 0.005, 0.0095, -0.006), (-0.056, -0.036, 0.013, -0.007)):  # it sleeps and smiles
        face.tube([(x + w * q, 0.0385, z + bow * (1 - q * q)) for q in np.linspace(-1, 1, 5)], 0.003, "#8a4a14", 5, 0.5)
    for x, z in ((-0.086, -0.022), (-0.031, -0.024)):
        face.ball((x, 0.033, z), (0.009, 0.004, 0.006), "#ffab4a", 1, gloss=GLOW)
    meal.put(face, moon, pitch=-16)
    for x, z, q in ((-0.205, 0.045, 0.036), (-0.17, -0.07, 0.03), (-0.135, -0.18, 0.034)):
        meal.put(lights.star(q, 0.014), (x, 0.026, z), pitch=-14)
    return _bowlful(c, night, meal, (0, h - 0.008, 0))


def _soup_shrimp(keys, feelers=(), size=1.0, arms=(2, 3)):
    """A prawn seen from its side, upright, along the keys (x, y, thick) from its head to its tail; its belly is on the left hand of who walks along them. feelers: how they run on from its head (x, y)."""
    s, dark = size, "#e8451f"
    q = curve([(x, y, 0, r) for x, y, r in keys], 11) * s
    p, d = q[:, :3], _unit(np.gradient(q[:, :3], axis=0))
    side = np.stack([-d[:, 1], d[:, 0], 0 * d[:, 0]], 1)
    c = Clay().tube(p, q[:, 3], ["#ff8a55", "#f4682f", "#ffdcc2", "#f4682f", "#ffdcc2", "#f4682f", "#ffdcc2", "#f4682f", "#ffdcc2", "#f4682f"], fewer(12), 0.55)
    for turn in (-38, 0, 38):  # its tail
        b = math.radians(turn)
        far, wide = (d[-1] * math.cos(b) + side[-1] * math.sin(b)) * 0.05 * s, (side[-1] * math.cos(b) - d[-1] * math.sin(b)) * 0.019 * s
        c.put(_soup_petal(p[-1], p[-1] + far, wide, (0, 0, -0.006 * s), (dark, "#ff7a4c"), 0.45) if clay.LOD else _blade(p[-1], far, wide, dark, "#ff8a5c"))
    for i in arms[:1] if clay.LOD else arms:
        foot = p[i] + side[i] * q[i, 3] * 0.7 - (0, 0, 0.012 * s)
        c.tube([foot, foot + side[i] * 0.024 * s - d[i] * 0.006 * s, foot + side[i] * 0.045 * s - d[i] * 0.03 * s], [0.0075 * s, 0.006 * s, 0.004 * s], dark, 5, 0.5)
    for way in feelers:
        c.tube(curve([p[0] - d[0] * 0.004 * s] + [p[0] + np.array((x, y, -0.004)) * s for x, y in way], fewer(7)), 0.0042 * s, dark, 4)
    e = _soup_eyes(0.0155 * s, 0.034 * s, (-0.15 * np.sign(d[0, 0]), 0), 1)
    return c.put(e, (p[0] + p[1]) / 2 - side[0] * 0.1 * q[1, 3] - (0, 0, q[1, 3] * 0.62), pitch=-62)


def _soup_dancer(size=1.0):
    """A prawn that dances upright, its belly and its raised legs to the right."""
    return _soup_shrimp([(0.034, 0.148, 0.02), (0.004, 0.15, 0.029), (-0.03, 0.12, 0.034), (-0.042, 0.078, 0.031), (-0.026, 0.04, 0.025), (0.006, 0.02, 0.018), (0.034, 0.026, 0.011)],
                        [[(-0.016, 0.046), (-0.046, 0.058), (-0.07, 0.045)], [(-0.034, 0.03), (-0.068, 0.032), (-0.092, 0.01)]], size)


def fire_dance_ramen():
    """Two prawns dance round one tall fire on a ground of noodles; halves of eggs lie before it."""
    soup, h = "#3a1c1a", 0.115
    c = _soup_deep_bowl(_circle(0.322), h, "#26222c", "#4a4352", "#322c3a", soup, fewer(48))
    meal, lamp = Clay(), np.array((0, 0.13, 0.03))
    rest = Clay()
    for start, far in ((168, 204), (10, 160)):  # noodles, whose ends lie under the prawns
        a = np.radians(np.linspace(start, start + far, 15))
        q = 0.2 + 0.007 * np.sin(6 * a)
        rest.put(_soup_strands(np.stack([q * np.cos(a), 0.012 + 0.005 * np.sin(5 * a), q * np.sin(a)], 1), 5, 0.0245, 0.0138, k=25))
    for x, turn in ((-0.012, 24), (0.012, -24)):  # the logs
        log = Clay().tube([(-0.1, 0, 0), (0.1, 0, 0)], 0.021, "#8a5a2c", fewer(12), 0.3)
        for k in (-0.1, 0.1):
            log.ball((k, 0, 0), (0.004, 0.018, 0.018), "#f0cf9a", 1, gloss=0.3)
        rest.put(log, (x, 0.055, 0.0), yaw=turn)
    for x in (-0.055, 0.06):
        egg = _soup_egg(0.063).put(Clay().ball((0, 0, 0), (0.037, 0.014, 0.042), "#ffb01c", 2, gloss=1.0), (0, 0.0315, 0))
        rest.put(egg, (x, 0.064, -0.16), yaw=x * 700, pitch=-32)
    meal.put(lights.lit(rest, lamp, 0.3, "#ffb92e"))
    meal.put(_flame_of(0.325, 0.148, ((-0.26, -0.2, 0.55, 0.62), (0.02, 0.1, 1.0, 0.94)), (), ("#ff7a14", "#ffb020", "#ffe640"), (1.0, 0.76, 0.48), 0, 0.5), (0, 0.042, 0.02), pitch=45)
    one = lights.lit(_soup_fire_dancer(), (0.19, 0.13, -0.05), 0.24, "#ffc23a", 0.7)
    meal.put(one, (-0.185, 0.022, -0.02), pitch=43, roll=6).put(_other_way_round(one), (0.185, 0.022, -0.02), pitch=43, roll=-6)
    return _bowlful(c, soup, meal, (0, h - 0.03, 0))


def solar_system_soup():
    """Half an egg is the sun; on orbits of gold wire a carrot, a mushroom and beans go round it."""
    violet, edge, night, h = "#33205e", "#b46cf0", "#170f36", 0.1
    n = fewer(56)
    c = _basin(_circle(0.328), [(0.36, 0, None), (0.42, 0.008, violet), (0.62, 0.062, violet), (0.8, 0.094, violet), (1.0, 0.114, violet), (1.01, 0.121, edge), (0.985, 0.127, edge), (0.8, 0.112, "#4a2d86"), (0.72, 0.104, "#4a2d86"), (0.69, 0.08, night)], n).put(_broth(_circle(0.328), h - 0.006, night, 0.71, n))
    rnd = random.Random(6)
    for i in range(16):
        a, q = (i + rnd.uniform(-0.3, 0.3)) * TAU / 16, rnd.uniform(0.262, 0.302)
        c.put(lights.star(0.0125, 0.004) if i % 3 == 0 else Clay().ball((0, 0, 0), 0.0045, "#ffe9a8", 1, gloss=GLOW), (q * math.cos(a), 0.104 + (q - 0.236) * 0.27, q * math.sin(a)))
    meal = Clay()
    meal.put(lights.rays(0.09, 0.156, 16, ("#ff9a1c", "#ffc83c", "#fff38a"), 0.02, 0.78), (0, 0.026, 0), pitch=-20)
    meal.put(_soup_egg(0.098, long=1.06).put(_soup_full_moon(0.074, 0.024, False), (0, 0.049, 0)), (0, 0.036, 0.0), pitch=-26)
    orbits, tilt = Clay(), 0.95
    on = lambda r, deg, y=0.0: (r * math.cos(math.radians(deg)), y, r * tilt * math.sin(math.radians(deg)))
    for r in (0.172, 0.226, 0.28):
        b = np.linspace(0, TAU, fewer(48) + 1)
        orbits.tube(np.stack([r * np.cos(b), 0 * b, r * tilt * np.sin(b)], 1), 0.0045, "#ffd24a", 5, 0.9, cap=False)
    saturn = Clay().ball((0, 0, 0), 0.058, "#ff8a24", 3, gloss=0.7)
    saturn.put(Clay().lathe([(0.072, -0.004), (0.106, -0.004), (0.108, 0.0), (0.106, 0.004), (0.092, 0.004), (0.088, 0.002), (0.072, 0.004)], ["#e8730f", "#ffb04a", "#ffd08a", "#ffab45", "#c65a10", "#ffd27a"], fewer(32), gloss=0.6), pitch=16, roll=-20)
    orbits.put(saturn, on(0.226, -42, 0.045))
    orbits.put(_toadstool(0.06, 0.055), on(0.255, 146, -0.01), pitch=28, roll=14)
    for r, deg, q in ((0.172, 203, 0.05), (0.172, 42, 0.042), (0.28, 62, 0.052), (0.28, 224, 0.054), (0.226, 268, 0.044)):
        orbits.put(_soup_bean(q, "#b8343c"), on(r, deg, 0.008), yaw=-90 - deg)
    meal.put(lights.lit(orbits, (0, 0.05, 0), 0.26, "#ffc93a", 0.6), (0, 0.056, 0), pitch=-7)
    return _bowlful(c, night, meal, (0, h - 0.006, 0), 0.97)


def _soup_big_fish():
    """A big fish that jumps from right to left in an arch, upright, seen from its side."""
    at = _form((-0.235, 0.012, 0, 0.022, 0.02), (-0.215, 0.05, 0, 0.046, 0.048), (-0.15, 0.12, 0, 0.066, 0.076), (-0.04, 0.16, 0, 0.066, 0.078), (0.075, 0.135, 0, 0.05, 0.058), (0.15, 0.085, 0, 0.03, 0.033), (0.195, 0.045, 0, 0.018, 0.02), up=(0, 0, -1))
    back, side, belly, fin, ray = "#4a90dc", "#bfe0f8", "#fff6da", "#3a7ccc", "#8fc2ee"
    c = _skin(at, lambda t, a: back if math.sin(a) < -0.3 else belly if math.sin(a) > 0.34 else side, n=24, gloss=0.75)
    lobe = lambda foot, turn, long, wide: (lambda b: _blade(foot, (long * math.cos(b), long * math.sin(b), 0), (-wide * math.sin(b), wide * math.cos(b), 0), fin, ray))(math.radians(turn))
    c.put(lobe((0.185, 0.055, 0), -78, 0.1, 0.034)).put(lobe((0.185, 0.055, 0), 18, 0.125, 0.036))  # its tail
    t = np.linspace(0.3, 0.76, 11)
    foot, high = at(t, -math.pi / 2, -0.008), 0.062 * np.sin(math.pi * np.linspace(0.1, 1, 11) ** 0.75) ** 0.6 * (0.72 + 0.28 * (np.arange(11) % 2))
    top = foot + (_normal(at, t, np.full(11, -math.pi / 2)) + (0.45, 0, 0)) * high[:, None]
    for z in (-0.005, 0.005):  # the fin on its back
        c.grid(np.stack([foot + (0, 0, z), top], 1)[::int(math.copysign(1, z))], [rgb((fin, ray)[i % 2]) for i in range(10)], 0.5)
    c.put(_scales(at, [(i, q, a) for i, a in enumerate((-0.95, -0.5, -0.05)) for q in np.arange(0.36, 0.8, 0.075) + 0.037 * (i % 2)][::-1], 0.026, ("#6fadec", "#8cc4f2")))
    c.put(_blade((-0.08, 0.115, -0.066), (0.055, -0.08, -0.02), (0.032, 0.02, 0), fin, ray))
    c.put(_soup_eyes(0.03, 0.066, (-0.1, -0.15)), (-0.185, 0.092, -0.034), pitch=-66)
    return c.put(smile(0.052, "#2a4a70", 0.0055), (-0.212, 0.04, -0.046), pitch=-66)


# ---- moonlit_fish
def moonlit_fish():
    """A big fish jumps over the moon that shines on the water; noodles are the ripples round it, milk is the path of its light."""
    ink, silver, water, h, n = "#14323f", "#d5e6ee", "#1f5490", 0.11, 40 if clay.LOD else 72
    way = lambda a: tuple(0.279 * (abs(math.cos(a)) ** 4 + abs(math.sin(a)) ** 4) ** -0.25 * q for q in (math.cos(a), math.sin(a)))
    c = _soup_bowl(way, h, lambda i: ink if (i * 72 // n + 4) % 18 > 8 else "#1b4454", silver, "#1d4a5c", n).put(_broth(way, h - 0.008, water, n=n))
    meal, mid = Clay(), np.array((0, 0, -0.02))
    b, r = np.linspace(-0.3, 1.62 * TAU, 40), np.linspace(0.128, 0.186, 40)
    ripples = Clay().put(_soup_strands(np.stack([r * np.sin(b), 0 * b, 0.84 * r * np.cos(b)], 1), 1, r=0.0115, colours=_SOUP_NOODLES[1:], k=56), mid)
    meal.put(lights.lit(ripples, mid + (0, 0.04, 0), 0.2, "#fff6c8", 0.4)).put(_soup_full_moon(0.098, 0.014, tones=("#ffdf7a", "#fff8d2", "#ffffff", "#f7e3a0")), mid + (0, 0.002, 0))
    for x, z, w in ((0.012, -0.19, 0.155), (-0.014, -0.219, 0.112), (0.01, -0.245, 0.068)):
        meal.ball((x, 0.004, z), (w, 0.011, 0.014), "#fbfeff", 3, gloss=0.8)
    meal.put(lights.lit(Clay().put(_soup_big_fish(), roll=10), (0, -0.03, -0.05), 0.2, "#fff6d0"), (0, 0.037, 0.05), pitch=39)
    return _bowlful(c, water, meal, (0, h - 0.008, 0))


def night_fishing():
    """A boat of a bok choy stem with a slice of fish for a sail goes out with a big lamp over waves of noodles; a fish jumps to look at it."""
    sea, h, n = "#4fcfca", 0.115, fewer(48)
    c = _soup_deep_bowl(_circle(0.322), h, lambda i: ("#f0cd94", "#e6bd80", "#f6d9a6")[i // 3 % 3], "#f6deb0", "#dcb074", sea, n)
    meal, lamp = Clay(), np.array((-0.2, 0.2, 0.06))
    waves = Clay()
    for k, z in enumerate((0.165, -0.095, -0.162, -0.228)):
        far = math.sqrt(0.274 ** 2 - z * z)
        x = np.linspace(-far, far, 50)
        w = np.cos(x / 0.15 * TAU + 2.6 * k)
        waves.put(_soup_strands(np.stack([x, 0.014 + 0.01 * w, z + 0.012 * w], 1), 2, 0.0235, 0.0138, k=30))
    meal.put(lights.lit(waves, lamp, 0.26, "#ffd23c", 0.7))
    ship = _soup_stem_boat()
    ship.tube([(0.0, 0.01, 0), (0.0, 0.42, 0)], 0.0125, "#b87a3c", 8, 0.4)
    ship.put(_soup_salmon_sail(0.262, 0.222), (0.012, 0.155, 0))
    ship.tube(curve([(-0.095, 0.1, 0), (-0.098, 0.34, 0), (-0.125, 0.41, 0), (-0.175, 0.4, 0)], 10), 0.0105, "#b87a3c", 7, 0.4)
    ship.put(_soup_yellow_lamp(0.084), (-0.18, 0.302, -0.01))
    meal.put(lights.lit(ship, (-0.18, 0.302, -0.03), 0.26, "#ffd23c", 0.7), (0.0, -0.02, -0.06), pitch=49)
    fish = Clay().put(_silver_fish(0.2, "#2f78cc", "#cfe6f6", "#ffffff", 0.17), yaw=24)
    meal.put(Clay().put(fish, pitch=-40), (0.06, 0.055, -0.19))
    return _bowlful(c, sea, meal, (0, h - 0.03, 0), 0.95)


# ==== 8 from the steamer: buns as paper lanterns
# -- skins that light shines through
def _turned_skin(keys, around=lambda a: 1.0):
    """The skin of something round that stands on its foot. keys: (radius, height) from the foot to the top; around(a): the share of that radius in each direction.
    at(t, a, off) is a spot on it: t from the foot (0) to the top (1), a its direction, 0 to the chef, a quarter turn to the right; off above the skin."""
    q = curve(keys, 10 * len(keys))
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
    d = _unit(np.gradient(q, axis=0))
    rows = np.maximum(q[:, 0], 0), q[:, 1], d[:, 1], -d[:, 0]

    def at(t, a, off=0.0):
        t, a = np.broadcast_arrays(t, a)
        r, y, out, up = (np.interp(t * s[-1], s, row) for row in rows)
        r = r * around(a) + off * out
        return np.stack([r * np.sin(a), y + off * up, -r * np.cos(a)], -1)
    return at


# for around: pulled in by ribs, the middle of a field looks to the chef; or with flat sides
_gores = lambda ribs, deep=0.08, sharp=0.7: lambda a: 1 - deep * (1 - np.abs(np.sin(ribs * a / 2 - 0.5 * math.pi)) ** sharp)
_flat_sides = lambda n, soft=0.03: lambda a: np.minimum(1 - soft, math.cos(math.pi / n) / np.cos((a + math.pi / n) % (TAU / n) - math.pi / n))


def _lit_fields(at, ribs, dough, tones, wide=(0.72, 0.5, 0.28), long=(0.86, 0.66, 0.42), leave=(), *, thread):
    """The skin of a lantern with so many ribs: dough along the ribs, in the middle of each field the light, brighter from tone to tone. leave: fields that are missing; number 0 looks to
    the chef. thread: the colour of the ribs."""
    b = -np.cos(np.linspace(0, math.pi, fewer(10) + 1)) * long[0]
    w, c = np.concatenate([[-1, -(1 + long[0]) / 2], b, [(1 + long[0]) / 2, 1]]), Clay()
    half = [0 * w + 1, 0 * w + 0.94] + [share * np.maximum(0, 1 - np.abs(w / far) ** 2.4) ** 0.5 for share, far in zip(wide, long)][:len(tones)]
    lines, first = np.array([-q for q in half] + half[::-1]), len(half) - len(tones)
    for k in range(ribs):
        if k not in leave:
            t, a = np.broadcast_arrays((w + 1) / 2, k * TAU / ribs + lines * math.pi / ribs)
            p, n, last = at(t, a), _normal(at, t, a), len(lines) - 1
            for i in range(last):
                j = min(i, last - 1 - i)  # how many lines from the rib
                c.grid(p[i:i + 2], tones[j - first] if j >= first else dough if j else thread, GLOW if j >= first else 0.4, normals=n[i:i + 2])
    return c


def _rounded(corners, share=0.3, n=3):
    """An outline with its corners rounded off."""
    p, out = np.asarray(corners, float), []
    for a, b, d in zip(np.roll(p, 1, 0), p, np.roll(p, -1, 0)):
        u, v = b + (a - b) * share, b + (d - b) * share
        out += [u * (1 - t) ** 2 + 2 * b * t * (1 - t) + v * t * t for t in np.linspace(0, 1, n)]
    return np.array(out)


def _cut_light(at, edge, core=None, tones=lights.GOLD, rim="#a8440f", thick=0.006, shares=(1, 0.72, 0.4), off=0.003):
    """A hole in the skin at(), lit from behind and brightest round its core, a line of (a, t), or its middle. edge: its corners (a, t); rim: the colour of the cut dough round it."""
    edge = np.asarray(edge, float)
    core = edge.mean(0, keepdims=True) if core is None else curve(core, 13)
    near = core[np.argmin(((edge[:, None] - core[None]) ** 2).sum(2), 1)]
    spot = lambda s: (near + (edge - near) * s).T[::-1]
    flat = lambda shares, up, colour, gloss: Clay().grid(np.stack([at(*spot(s), up + 0.001 * i) for i, s in enumerate(shares)], 1), colour, gloss, wrap_u=True, normals=np.stack([_normal(at, *spot(s)) for s in shares], 1))
    c, p = flat((*shares, 0), off, [[rgb(q) for q in tones]] * len(edge), GLOW), at(*spot(1), off)
    if rim and clay.LOD:  # flat: a fourth of the corners
        wide = 1.3 * thick / np.linalg.norm(p - p.mean(0), axis=1).mean()
        c.put(flat((1 + wide, 1 - wide), off + 0.0015, rim, 0.4))
    elif rim:
        c.tube(np.concatenate([p, p[:1]]), thick, rim, 6, 0.4, cap=False)
    return c


def _from_steamer(c, r=0.335, high=0.355):
    """The finished dish, as large as the plate has room for. In the steamer it lies on a leaf whose edges stand up: a little higher there."""
    return Clay().put(_fit(c, r, high), (0, 0 if food.DISHES else 0.06, 0))


_GOLD_CAP = "#ffbe33"


def _leaning(c, back):
    """The model leaned back by so many degrees, its lowest point on the plate."""
    c = Clay().put(c, pitch=back)
    return Clay().put(c, (0, -c.arrays()[0][..., 1].min(), 0))


def _gold_ring(r, y, thick=0.012, colour=_GOLD_CAP):
    """A ring of gold wire round the y axis."""
    return Clay().lathe([(r - thick, y - thick * 0.6), (r, y - thick), (r + thick, y), (r, y + thick), (r - thick, y + thick * 0.6)], colour, fewer(24), gloss=0.8)


def _bok_choy_leaf(length=0.3, wide=0.17, stem=0.36, cup=0.05, bend=0.03, waves=5):
    """A leaf of bok choy along +z: a thick pale stem like a spoon, then the dark round blade with its veins."""
    u, v = np.linspace(0, 1, fewer(14) + 1), np.array((-1, -0.6, -0.16, 0.16, 0.6, 1))
    blade = np.clip((u - stem) / (1 - stem), 0, 1)
    half = wide / 2 * np.maximum(0.3 * (1 - blade) ** 1.5, np.sin(math.pi * np.minimum(blade ** 0.72, 1)) ** 0.62)
    edge = np.sin(waves * math.pi * u)[:, None] * blade[:, None] * v ** 2 * np.sign(v) * wide * 0.035
    y = 0.012 + cup * v ** 2 * (half / wide * 2)[:, None] + (bend * u ** 2)[:, None] + edge
    top = np.stack([half[:, None] * v, y, np.repeat(u[:, None] * length, 6, 1)], -1)
    pale, green = "#eef7d4", ("#2c8238", "#3c9a44")
    tint = [[rgb(pale if b < stem * 0.92 else mix(pale, "#a8d878", 0.5) if j == 2 else green[(i + (j > 2)) % 2]) for j in range(5)] for i, b in enumerate((u[1:] + u[:-1]) / 2)]
    low = top - np.stack([0 * y, 0.014 * (1 - v ** 2) * np.minimum(1, (1 - u) * 4)[:, None], 0 * y], -1)
    return Clay().grid(top[:, ::-1], [row[::-1] for row in tint], 0.5).grid(low, [[rgb(pale if b < stem * 0.92 else "#4f9c4a")] * 5 for b in u[1:]], 0.3).grid(np.stack([top[0], low[0]]), "#dff0bf", 0.3, normals=np.tile((0.0, 0.0, -1.0), (2, 6, 1)))


def _bok_choy_head(h=0.14, leaves=5, back=30):
    """A small head of bok choy, leaning back: a pale bulb of thick stems; round dark leaves, each with a white rib, open above it."""
    c = Clay().lathe([(h * 0.18, 0), (h * 0.32, h * 0.1), (h * 0.34, h * 0.22), (h * 0.28, h * 0.38), (h * 0.22, h * 0.5), (0, h * 0.52)], ["#d9ebb4", "#fbfdf0", "#f6fae6", "#dcefb8", "#9fd06a"], 24 if clay.LOD else 40, gloss=0.5, wobble=lambda a, q, y: (q * (1 - 0.24 * abs(math.cos(2 * a + math.pi / 4)) ** 4), y))
    u, v = np.linspace(0, 1, fewer(8) + 1), np.array((-1, -0.2, 0.2, 1) if clay.LOD else (-1, -0.6, -0.2, 0.2, 0.6, 1))
    half = h * 0.32 * np.sqrt(np.maximum(0.12, 1 - ((u - 0.66) / 0.66 * (1 + 0.8 * (u > 0.66))) ** 2))
    for i in range(leaves + 3):
        b, out, up = (i * TAU / leaves, 0.36, 0.6) if i < leaves else ((i + 0.5) * TAU / 3, 0.1, 0.7)
        way, side = np.array((math.sin(b), 0, -math.cos(b))), np.array((math.cos(b), 0, math.sin(b)))
        r, y = h * (0.24 + out * u ** 1.6), h * (0.28 + up * u)
        wide = half[:, None] * np.where(np.abs(v) < 0.3, v * (1.15 - 0.75 * u[:, None]), v)
        pts = (r[:, None] - 0.3 * half[:, None] * v * v)[..., None] * way + y[:, None, None] * np.array((0, 1, 0)) + wide[..., None] * side
        nor = np.cross(np.gradient(pts, axis=1), np.gradient(pts, axis=0))
        nor = _unit(nor * np.sign(nor @ (way - (0, 0.2, 0)))[..., None] + 1e-9 * way)
        tint = [[rgb("#f3fadf" if abs(k) < 0.1 and q < 0.92 or q < 0.3 else "#5cb84e" if k > 0 else "#3f9f46") for k in (v[1:] + v[:-1]) / 2] for q in (u[1:] + u[:-1]) / 2]
        for s in (1, -1):
            c.grid(pts + s * 0.004 * (1 - v * v)[:, None] * way, tint, 0.45, normals=s * nor)
    return _leaning(c, back)


def _slice_of_roast(size=0.1, seed=0):
    """A thick slice of braised meat: a brown crust, a rim of pale fat, a branching vein of it in the middle."""
    b = np.arange(fewer(22)) * TAU / fewer(22)
    q, h = size * (1 + 0.07 * np.sin(2 * b + seed) + 0.05 * np.sin(3 * b + 2 * seed)), size * 0.36
    c = _thick_slice(np.stack([q * np.cos(b), 0.8 * q * np.sin(b)], 1), h, ("#5f2a18", "#7d3a22", "#8f4a2b", "#f2d3a6", "#a84e35", "#b85f45"), 0.5, 0.05)
    s = 1 if seed % 2 else -1
    for vein in ([(-0.52, 0.12), (-0.2, 0.02), (0.12, 0.06), (0.5, -0.12)], [(-0.14, 0.02), (0.0, -0.18), (0.06, -0.38)], [(0.2, 0.03), (0.28, 0.2), (0.24, 0.36)]):
        k = curve([(x * s * size, h * 1.05, z * size) for x, z in vein], fewer(8))
        c.tube(k, size * np.linspace(0.055, 0.028, len(k)), "#f0c09a", 5, 0.4)
    return c


def _half_red_bun():
    """Half a red lantern bun, its cut side to the chef: white dough round juicy minced meat with large dice of carrot."""
    at = _turned_skin([(0, 0), (0.2, 0.01), (0.262, 0.085), (0.278, 0.15), (0.262, 0.215), (0.2, 0.278), (0, 0.302)], _gores(10, 0.075))
    c, t, x, rnd = _lit_fields(at, 10, "#d9281c", (), thread="#ffb62e", leave=(0, 1, 2, 8, 9)), np.linspace(0, 1, 14), np.linspace(-0.1, 0.1, 7), random.Random(5)
    edge = np.concatenate([at(t, TAU / 4), at(t[-2:0:-1], -TAU / 4)])[:, :2]
    cut = _dough_rows(edge, np.stack([x, 0 * x + 0.15], 1), [(0, -0.02), (0, 0), (0.05, 0.012), (0.12, 0.014), (0.34, 0.006), (0.4, 0.0), (0.5, 0.018), (1, 0.026)],
                      ["#d9281c", "#e8412c", "#ffe9c4", "#fff3da", "#ffdca6", "#a34d24", "#c9703a"], 0.5)
    ways = [(rnd.random() ** 0.5, rnd.uniform(0, TAU)) for _ in range(100)]
    cut.put(_crumbs([((0.185 * q * math.cos(a), 0.036 - 0.012 * q * q, 0.15 + 0.095 * q * math.sin(a)), (q * math.cos(a), 1.5, q * math.sin(a))) for q, a in ways], (0.024, 0.018, 0.013), ["#c9703a", "#dd9259", "#a34d24"], 5, 0.7))
    for x, z, turn in ((-0.12, 0.15, 20), (-0.035, 0.205, 50), (-0.01, 0.105, 10), (0.065, 0.175, 70), (0.13, 0.135, 35)):
        cut.ball((x, 0.042, z), 0.036, "#ff7a10", 2, box=0.4, yaw=turn, gloss=0.4)
    return c.put(cut, pitch=-90)


def _dough_boat():
    """A paper boat folded of soft white dough, 0.54 long along x, its keel on y = 0: bow and stern drawn up to points behind two folds, a peak in its middle. The flame that belongs before it lights it from inside."""
    n, white, w = 16 if clay.LOD else 28, "#fffcf4", 0.135
    u, v, b = np.linspace(-1, 1, n + 1), np.linspace(0, 1, 4 if clay.LOD else 6)[:, None], np.linspace(0, 1, 6)
    rim = np.stack([0.27 * u, 0.082 + 0.083 * np.abs(u) ** 1.7, 0.088 * (1 - np.abs(u) ** 2.2)], 1)
    keel = np.stack([0.162 * u, 0 * u, 0.06 * (1 - np.abs(u) ** 5)], 1)
    belly = np.stack([0 * u, 0 * u, 0.012 * (1 - np.abs(u) ** 6)], 1)[:, None]
    tone = [[rgb("#fffaf0" if n // 4 <= i < n - n // 4 else "#f4e4c4")] * (len(v) - 1) for i in range(n)]
    c, within = Clay(), Clay()
    for s in (-1, 1):
        q = keel[:, None] + (rim - keel)[:, None] * v + belly * np.sin(math.pi * v)
        c.grid((q * (1, 1, s))[::-s], tone, 0.35).tube(rim * (1, 1, s), 0.0115, white, fewer(8), 0.4)
        within.grid(((q - belly) * (1, 1, s))[::s], tone, 0.35)
        for k in (-1, 1):
            c.tube(q[n // 2 + k * n // 4] * (1, 1, s), 0.0042, "#d9b87c", 4, 0.3)
            foot = np.stack([k * w * b, 0 * b + 0.05, s * 0.04 * (1 - b)], 1)[:, None]  # of its peak
            within.grid((foot + ((0, 0.3, 0) - foot) * np.linspace(0, 1, fewer(9))[:, None])[::-k * s], "#fffaf0" if k * s > 0 else "#f7e9cb", 0.35)
    for k in (-1, 1):
        c.tube([(k * w, 0.05, 0), (0, 0.3, 0)], 0.0095, white, 7, 0.4)
    return c.ball((0, 0.3, 0), 0.0097, white, 2, gloss=0.4).put(lights.lit(within, (0, 0.14, -0.1), 0.4, "#ffc02e", 2.2, 6))


def _lying_bok_choy(length, wide):
    """A leaf of bok choy that lies on y = 0 along x, its thick white stalk to the right."""
    a, x = np.arange(fewer(60)) * TAU / fewer(60), np.linspace(-0.42, 0.42, 30) * length
    out = lambda a: np.stack([length / 2 * np.cos(a), wide / 2 * np.sign(np.sin(a)) * np.abs(np.sin(a)) ** 0.86], -1) * (1 + 0.018 * np.sin(11 * a))[..., None]
    c = _dough_rows(out(a), np.stack([x, 0 * x], 1), [(0.03, 0), (0, 0.007), (0.05, 0.014), (0.5, 0.012), (1, 0.016)], ["#175c2a", "#46a84c", "#23803a", "#23803a"], 0.5)
    for k in (0.2, 0.33, 0.46, 0.59, 0.72):
        for s in (-1, 1):
            x, z = out(np.array(s * math.pi * k)) * 0.93
            c.tube([(x + length * 0.12, 0.015, 0), (x + length * 0.06 + 0.01, 0.0155, z * 0.55), (x, 0.0145, z)], [0.0055, 0.0045, 0.002], "#b9e08a", 4, 0.4)
    x, r = np.array([(-0.44, 0.003), (-0.1, 0.01), (0.2, 0.018), (0.38, 0.034), (0.5, 0.044), (0.6, 0.05), (0.67, 0.046), (0.7, 0.03)]).T
    return c.put(_long_body([(q, 0.017, 0) for q in x * length], r, lambda i, a: "#e4f2bd" if i > 2 else "#cfe8a0", flat=0.42, n=10))


def _upswept_roof(top, eaves, rise, up):
    """A slim square roof of bok choy round the y axis, its golden eaves at y = 0: its corners, where the pale ribs end, curve far upwards. top, eaves: half its width there; rise: how much higher its top is."""
    m = 6 if clay.LOD else 10
    s = np.sin(np.linspace(-1, 1, m + 1)[:-1] * math.pi / 2)  # along one side, closer together at the corners
    corner = np.abs(s) ** 3.5

    def row(u, off=0.0):
        half = (top + (eaves - top) * u) * (1 + 0.1 * corner * u)
        side = np.stack([s * half, rise * (1 - u) ** 1.5 + up * corner * u ** 2 + off, -half], 1)
        return np.concatenate([side @ rot(-90 * k).T for k in range(4)])
    over = np.linspace(0, 1, 4 if clay.LOD else 6)
    rows = [row(u) for u in over] + [row(u, -0.012) for u in (1.0, 0.6, 0.2)]
    ribs = ["#eef7d4", "#58a850"] + ["#1f6e36", "#2a7f41"] * 2
    tint = [[rgb("#15502a" if j >= len(over) - 1 else ribs[min(i, m - 1 - i)]) for j in range(len(rows) - 1)] for i in range(m)] * 4
    c, edge = Clay().grid(np.stack(rows, 1)[::-1], tint[-2::-1] + tint[-1:], 0.5, wrap_u=True), row(1.0, -0.004)
    c.tube(np.concatenate([edge, edge[:1]]), 0.0085, _GOLD_CAP, fewer(6), 0.8, cap=False)
    for tip in edge[::m]:
        c.ball(tip + (0, 0.004, 0), 0.014, _GOLD_CAP, 1, gloss=0.9)
    return c


def red_lantern_bun():
    at = _turned_skin([(0.098, 0), (0.2, 0.022), (0.262, 0.085), (0.278, 0.15), (0.262, 0.215), (0.2, 0.278), (0.098, 0.3)], _gores(10, 0.075))
    c = _lit_fields(at, 10, "#d9281c", ("#f4501f", "#ff8c2a", "#ffd55a"), (0.66, 0.44, 0.24), (0.8, 0.62, 0.42), thread="#ffb62e")
    c.put(_gold_ring(0.1, 0.304, 0.016)).put(_gold_ring(0.1, -0.004, 0.016)).put(_carrot_flower(0.098), (0, 0.304, 0))
    c.tube([(0.032 * math.cos(q), 0.342 + 0.036 * math.sin(q), 0) for q in np.linspace(-0.6, math.pi + 0.6, 11)], 0.0075, _GOLD_CAP, 6, 0.8)
    c = Clay().put(c, pitch=36)
    c.put(_carrot_coin(0.056, 0.03), (0, -0.05, -0.045), pitch=-20)
    for i in range(7):
        x = (i - 3) * 0.018
        c.tube([(x * 0.7, -0.03, -0.06), (x * 1.4, -0.085, -0.13), (x * 2.2, -0.11, -0.22), (x * 2.7, -0.115, -0.3 + 0.012 * abs(i - 3))], [0.011, 0.013, 0.0125, 0.006], ("#ff8a1c", "#ffa23a")[i % 2], 6, 0.5)
    return _from_steamer(c.put(_half_red_bun(), (0.25, -0.11, -0.13), yaw=14, pitch=22, roll=5, scale=0.62))


def star_lantern_bun():
    r, slim, c = 0.262, 0.44, Clay()
    ways = [math.pi / 2 + i * TAU / 10 for i in range(10)]
    edge = _rounded([(r * (slim if i % 2 else 1) * math.cos(b), r * (slim if i % 2 else 1) * math.sin(b)) for i, b in enumerate(ways)], 0.12)
    c.put(_dough_rows(edge, (0, 0), [(0.05, 0), (0, 0.024), (0.02, 0.054), (0.09, 0.07), (0.3, 0.082), (1, 0.108)], ["#a83c08", "#c94c0a", "#dc5c0e", "#e86a14", "#e86a14"], 0.45))
    for i in range(5):
        b = ways[2 * i]
        u, v = np.array((math.cos(b), 0, math.sin(b))), np.array((-math.sin(b), 0, math.cos(b)))
        tip, root = u * r * 0.82 + (0, 0.083, 0), u * r * 0.2 + (0, 0.106, 0)
        ridge = lambda q: tip + (root - tip) * q
        for k, (q0, q1, wide, tones) in enumerate(((0, 1, 1, ("#ff9a1a", "#ffb02a")), (0.15, 0.92, 0.7, ("#ffcf3a", "#ffe052")), (0.32, 0.84, 0.36, ("#fff3ad", "#fffde0")))):
            for s in (-1, 1):
                side = ridge(0.66) + (u * r * 0.4 + v * r * 0.165 * s + (0, 0.0865, 0) - ridge(0.66)) * wide
                c.add([np.array((ridge(q0), side, ridge(q1))) + (0, 0.0015 * k, 0)], [[(0, 1, 0)] * 3], tones[s > 0], GLOW)
        c.put(_prawn(*[(*(u * q + (0, 0.045, 0)), w, w * 0.9) for q, w in ((0.215, 0.03), (0.243, 0.035), (0.272, 0.031), (0.292, 0.024))], rings=4, fan=0.066, wide=0.46))
    c.put(_carrot_flower(0.062), (0, 0.104, 0), yaw=18)
    a = np.linspace(0, TAU, fewer(60) + 1)
    c.tube(np.stack([0.196 * np.cos(a), 0 * a + 0.03, 0.196 * np.sin(a)], 1), 0.013, "#d8324a", 7, 0.6, cap=False)
    n = 100
    a = np.arange(n) * TAU / n
    frill = np.stack([np.stack([q * np.cos(a), 0.026 + 0.007 * np.cos(math.pi * np.arange(n)), q * np.sin(a)], 1) for q in (0.2, 0.238)], 1)
    for up in (1, -1):
        c.grid(frill, [[rgb(("#ff5f8f", "#ffd23c")[i // 2 % 2])] for i in range(n)], 0.3, normals=np.tile((0.0, up, 0.0), (n, 2, 1)), wrap_u=True)
    c.tube([(0, 0.022, -0.06), (0, 0.016, -0.35)], 0.014, "#c98d45", 8, 0.3)
    return _from_steamer(Clay().put(c, pitch=-24))


def _shining_scales(at, rows, size, rim, tones, heart):
    """Fish scales over each other like roof tiles, their round ends to the tail; a light behind them, brightest at heart (t, a). rows: (t, how many on the side that is seen, their size); tones: from the heart outwards."""
    c, b = Clay(), np.linspace(-1.9, 1.9, 8 if clay.LOD else 12)
    for t, n, grow in rows:
        for a in (np.arange(n) - (n - 1) / 2) * 0.6:
            long, wide, up, s = np.linalg.norm(at(t + 0.01, a) - at(t - 0.01, a)) / 0.02, np.linalg.norm(at(t, a + 0.05) - at(t, a - 0.05)) / 0.1, _normal(at, t, a), size * grow
            tone = tones[min(len(tones) - 1, int(math.hypot((t - heart[0]) / 0.09, (a - heart[1]) / 0.6)))]
            for share, high, colour, gloss in ((1, 0.004, rim, 0.2), (0.79, 0.009, tone, GLOW)):
                edge = at(t + s * share * 1.1 * np.cos(b) / long, a + s * share * np.sin(b) / wide, high + 0.008 * share * np.cos(b))
                c.add([(at(t, a, high + 0.003), x, y) for x, y in zip(edge, edge[1:])], [(up, up, up)] * (len(b) - 1), colour, gloss)
    return c


def carp_lantern():
    red, gold, pale, fin, c = "#d92a18", "#ffb52e", "#fff0dc", ("#e53b1c", "#ff8a5c"), Clay()
    at = _form((-0.272, 0, 0.128, 0.052, 0.046), (-0.226, 0, 0.1, 0.088, 0.072), (-0.145, 0, 0.045, 0.122, 0.097), (-0.03, 0, 0.0, 0.138, 0.108), (0.065, 0, -0.002, 0.118, 0.094), (0.13, 0, 0.022, 0.078, 0.062))
    c.put(_skin(at, lambda t, a: red if t > 0.36 or 0.07 < t < 0.31 and a < -0.12 - 0.3 * math.sin(11 * t) else pale, a=(-math.pi, math.pi), n=26))
    c.put(_shining_scales(at, [(0.42, 6, 1.0), (0.515, 5, 1.05), (0.61, 6, 1.05), (0.705, 5, 1.0), (0.795, 6, 0.9)], 0.05, "#b01c0c", ("#fff6b0", "#ffe25a", "#ffbc2e", "#ff8f26"), (0.6, 0.25)))
    c.put(_line(at, [(0.33, -1.9), (0.375, -1.0), (0.385, 0), (0.375, 1.0), (0.33, 1.9)], 0.013, gold))
    c.put(_prawn((0.1, 0, 0.008, 0.106, 0.086), (0.16, 0, 0.044, 0.08, 0.066), (0.2, 0, 0.1, 0.056, 0.047), (0.218, 0, 0.158, 0.038, 0.032), rings=7, fan=0, n=16))
    for turn, long, wide in ((-54, 0.21, 0.044), (-18, 0.175, 0.04), (18, 0.175, 0.04), (54, 0.21, 0.044)):
        b = math.radians(turn + 8)
        c.put(_blade((0.219, 0, 0.16), (long * math.sin(b), 0.0, long * math.cos(b)), (wide * math.cos(b), 0, -wide * math.sin(b)), *fin))
    for i, long in enumerate((0.085, 0.1, 0.1, 0.085)):  # the fin on its back
        c.put(_blade((-0.075 + 0.045 * i, 0.045, 0.1 - 0.008 * i), (0.55 * long, 0, long), (0.028, 0, -0.016), *fin))
    c.put(_blade((-0.115, 0.085, -0.055), (0.07, 0.0, -0.13), (0.05, 0, 0.027), *fin))
    c.put(boiled_egg(0.054), (-0.178, 0.052, 0.09), pitch=-8, roll=10).ball((-0.182, 0.106, 0.084), (0.021, 0.012, 0.021), "#20202a", 2, gloss=1.0).ball((-0.19, 0.118, 0.093), 0.0065, "#ffffff", 1, gloss=1.0)
    c.put(_line(at, [(0.045, 0.55), (0.085, 0.86), (0.135, 0.94), (0.175, 0.7)], 0.0075, "#b5301a", 0.001))  # it smiles
    _stick(c, Clay().ball((0, 0, 0), (0.026, 0.005, 0.018), "#ffb09a", 2), at, 0.25, 0.8)
    for k in (0, 1):
        c.tube(curve([(-0.25 + 0.03 * k, 0.045, 0.052 - 0.028 * k), (-0.272 + 0.03 * k, 0.055, 0.01 - 0.026 * k), (-0.31 + 0.035 * k, 0.045, -0.012 - 0.03 * k)], 7), [0.01, 0.0095, 0.009, 0.008, 0.007, 0.006, 0.004], gold, 6, 0.6)
    ring = np.array((-0.02, 0.1, 0.33))  # what it hangs on
    for x, z in ((-0.115, 0.135), (0.105, 0.085)):
        c.tube([(x, 0.05, z), ring * 0.6 + np.array((x, 0.06, z)) * 0.4, ring], 0.0055, gold, 5, 0.7)
    c.tube([(-0.2, 0.1, 0.375), (0.035, 0.1, 0.325)], 0.0135, "#b9783a", 8, 0.3)
    return _from_steamer(Clay().put(c, pitch=-26))


def _lotus_petal(length, wide, tint, light=0, cup=0.03, thick=0.016):
    """A petal of dough along +z, hollow like a spoon. tint: its 8 colours from the root to the tip; light: through how many of them the candle shines."""
    u, v = np.linspace(0, 1, 9), np.array((-1, -0.55, 0, 0.55, 1))
    half = wide / 2 * np.sin(math.pi * (0.1 + 0.9 * u) ** 1.35) ** 0.8
    half[-1] = 0
    y = lambda s: cup * (half / wide * 2)[:, None] * v ** 2 - s * thick * (np.sin(math.pi * np.minimum(1, 0.2 + 0.8 * u)) ** 0.5)[:, None] * (1 - v * v) + 0.03 * u[:, None] ** 3
    top, low = (np.stack([half[:, None] * v, y(s), np.repeat(u[:, None] * length, 5, 1)], -1) for s in (0, 1))
    rows = lambda i, j: [[rgb(q)] * 4 for q in tint[i:j]]
    c = Clay().grid(top[light:, ::-1], rows(light, 8), 0.35)
    if light:
        c.grid(top[:light + 1, ::-1], rows(0, light), GLOW)
    return c.grid(low, [[rgb(q)] * 4 for q in ["#ffd3e2"] * 4 + tint[4:]], 0.3)


def lotus_lamp():
    c, pink = Clay(), ["#ff9cc0", "#f8709f", "#e8427f"]
    if food.DISHES:
        a = np.arange(60) * TAU / 60
        rim = 0.33 * (1 + 0.02 * np.sin(6 * a)) * np.where(np.abs(a - TAU * 0.86) < 0.09, 0.7, 1)
        c.grid(np.stack([np.stack([rim * q * np.cos(a), y + 0.008 * q ** 4 * np.sin(6 * a + 1), rim * q * np.sin(a)], 1) for q, y in ((0.97, 0.004), (1, 0.014), (0.8, 0.008), (0.45, 0.008), (0, 0.01))], 1), [[rgb("#238a40")] + [rgb("#6cc653" if i % 6 == 0 else "#2f9a4a")] * 3 for i in range(60)], 0.5, wrap_u=True)
    rings = ((9, 0.08, 0.225, 0.155, 12, 0.5, ["#ffe0b0", "#ffeadd", "#ffe6ee", "#ffd3e2", "#ffb9d3"] + pink, 0),
             (8, 0.065, 0.19, 0.145, 34, 0.0, ["#ffd878", "#ffc07a", "#ffb396", "#ffd3dc", "#ffc0d4"] + pink, 3),
             (7, 0.052, 0.145, 0.115, 58, 0.5, ["#fff2b0", "#ffe486", "#ffd06e", "#ffb878", "#ff9f8f"] + pink, 5))
    for n, r, length, wide, lift, turn, tint, light in rings:
        for i in range(n):
            b = (i + turn) * TAU / n
            c.put(_lotus_petal(length, wide, tint, light), (r * math.sin(b), 0.03, r * math.cos(b)), yaw=math.degrees(b), pitch=-lift * (0.75 + 0.25 * math.cos(b)))  # open to the chef
    c.lathe([(0.055, 0.02), (0.088, 0.06), (0.08, 0.082), (0, 0.09)], "#5a2418", fewer(20), gloss=0.6)
    for i in range(8):
        b = i * TAU / 8
        c.ball((0.06 * math.cos(b), 0.092, 0.06 * math.sin(b)), (0.022, 0.014, 0.015), "#8a2c1c", 2, yaw=-math.degrees(b) + 90, gloss=0.8)
    c = lights.lit(c, (0, 0.17, 0), 0.2, "#ffb92e", 0.7)
    c.put(lights.candle(0.05, 0.03, "#fff3d6", 2, 1, size=1.6), (0, 0.085, 0))
    return _from_steamer(c)


_SKY_LANTERN_LIT = "#fff08a", "#ffe768", "#ffd94e", "#ffc73c", "#ffb230", "#ff9a27", "#fd8321", "#f56c1d", "#ea551a", "#db4117", "#c83114", "#b02410"  # by a flame, from its foot to its top


def _sky_lantern_bag(size, back, roll=0, n=60):
    """A lantern of thin dough that flies, its mouth at 0: in a hoop of bamboo half an egg burns, one sees the flame through the dough. back, roll: how it leans; n: its sides."""
    ribs, c, a, wood = 6, Clay(), np.linspace(0, TAU, fewer(n) + 1), "#a65a22"
    at = _turned_skin([(0.102, 0), (0.118, 0.06), (0.14, 0.15), (0.159, 0.24), (0.167, 0.31), (0.157, 0.372), (0.122, 0.415), (0.066, 0.436), (0.0, 0.441)], _gores(ribs, 0.07, 0.6))
    dark = 0.22 * (1 - np.cos(a)) + 0.13 * (1 - np.abs(np.sin(ribs * a / 2 - math.pi / 2)) ** 1.4) - 0.07  # the light climbs less high at its sides and along the ribs
    rows = [np.clip((q - dark) / 1.1, 0, 1) for q in np.linspace(0, 1, len(_SKY_LANTERN_LIT) + 1)[:-1]] + [0 * a + 1]
    for i, (tone, lo, hi) in enumerate(zip(_SKY_LANTERN_LIT, rows, rows[1:])):
        t = np.stack([lo, hi] if clay.LOD else [lo, (lo + hi) / 2, hi], 1)
        c.grid(at(t, a[:, None]), tone, GLOW if i < 7 else 0.35, normals=_normal(at, t, a[:, None]))
    for k in range(ribs):
        c.tube(at(np.linspace(0, 0.97, 6 if clay.LOD else 16), (k + 0.5) * TAU / ribs, 0.001), 0.006, "#c8480f", 4 if clay.LOD else 6, cap=False)
    drop = [(0.12, 0.277), (0.3, 0.126), (0.255, 0.05), (0.09, 0.002)]
    c.put(_cut_light(at, curve([(0, 0.42), *drop, *[(-x, t) for x, t in drop[::-1]]], fewer(n // 2), True), [(0, 0.03), (0, 0.21)], ("#fff7b4", "#fffde0", "#ffffff"), None, shares=(1, 0.74, 0.45)))
    c.lathe([(0, 0.14), (0.07, 0.1), (0.094, 0)], ["#fffbe0", "#ffe97a"], fewer(n // 2), gloss=GLOW)  # what one sees of its inside
    c.tube([(0.104 * math.cos(b), 0, 0.104 * math.sin(b)) for b in np.linspace(0, TAU, fewer(n // 2) + 1)], 0.0125, wood, fewer(8), 0.6, cap=False)
    c.tube([(-0.1, 0, 0), (-0.03, -0.036, 0), (0.03, -0.036, 0), (0.1, 0, 0)], 0.0055, wood, 5, cap=False)
    egg = _soup_egg(0.044, 1.1, n // 2).put(Clay().lathe([(0.028, 0), (0.025, 0.006), (0, 0.009)], ["#ffb01c", "#ffcf3a"], fewer(18), gloss=GLOW), (0, 0.02, 0))
    low = rot(0, back, roll) @ np.array((0, -0.03, 0))
    out = Clay().put(c, pitch=back, roll=roll).put(egg, low - (0, 0.028, 0.004), pitch=-38)  # that looks at the chef
    return Clay().put(out.put(lights.flame(0.13, 0.036, 3, ("#ff6a14", "#ffb020", "#fff6b0"), back=48), low + (0, 0.008, -0.014)), scale=size)


def sky_lantern():
    """One large lantern and two far away rise over a sheet of paper that is the night sky."""
    c = lay(Clay(), (_sky_lantern_bag(1.0, 74), 0.0, -0.16, 0, 0.13), (_sky_lantern_bag(0.4, 74, 7, 36), -0.27, 0.1, 0, 0.13), (_sky_lantern_bag(0.32, 74, -7, 36), 0.27, -0.03, 0, 0.1))
    if food.DISHES:
        r, wave = 0.33, lambda a, q, y: (q * (1 + 0.05 * (abs(math.sin(4.5 * a)) ** 0.6 - 0.5) * (q > 0.2)), y)
        c.lathe([(r * 0.98, 0.0), (r, 0.008), (r * 0.985, 0.013), (r * 0.965, 0.011), (r * 0.7, 0.008), (r * 0.45, 0.007), (0, 0.006)], ["#141c54", "#4a63c8", "#4a63c8", "#141c54", "#1b276a", "#26367f"], fewer(90), gloss=0.35, wobble=wave)
        for x, z, q in ((-0.2, -0.17, 0.036), (0.17, -0.205, 0.032), (-0.05, -0.27, 0.024), (-0.255, -0.03, 0.022)):
            c.put(lights.star(q, 0.008), (x, 0.012, z))
    return _from_steamer(c, 0.338)


def _pumpkin_bun(face, top=1.0):
    """A pumpkin of carrot dough full of egg custard that shines out of its cut face, and its lid. face: cuts, each (corners (a, t), core or None). top: where the lid is cut off; then one sees into it, and the custard runs over."""
    ribs, keys = 10, [(0.03, 0.03), (0.15, 0.0), (0.238, 0.06), (0.262, 0.135), (0.238, 0.212), (0.15, 0.262), (0.05, 0.236)]
    at, hull = _turned_skin(keys, _gores(ribs, 0.11, 0.8)), _turned_skin(keys)
    skin = lambda t0, t1, n: _skin(at, lambda t, a: "#d4560f" if t < 0.2 else "#e66512" if t < 0.4 else "#f3761b" if t < 0.75 else "#f98a2c", np.linspace(t0, t1, n), n=5 * ribs, gloss=0.5)
    c, lid = skin(0, top, fewer(20) + 1), skin(top, 1, 4) if top < 1 else Clay()
    for edge, core in face:
        c.put(_cut_light(hull, edge, core, ("#ffa51f", "#ffd23c", "#fff3a4"), "#a93f08", 0.008, off=0.004))
    lid.tube(curve([(0, 0.22, 0), (0.0, 0.27, 0.0), (0.02, 0.31, 0.01), (0.055, 0.335, 0.01)], 7), [0.057, 0.03, 0.024, 0.024, 0.024, 0.026, 0.026], "#5f9e3c", 7, 0.4)
    if top < 1:
        cut, (_, y, r) = Clay().tube(at(top, np.linspace(0, TAU, 3 * ribs + 1)), 0.015, "#ffb866", 6, 0.4, cap=False), np.abs(hull(top, 0.0))
        c.put(cut).lathe([(r, y - 0.01), (r * 0.8, y), (r * 0.5, y + 0.006), (0, y + 0.01)], ["#ffb52a", "#ffd23c", "#fff3a4"], fewer(30), gloss=GLOW)
        for a, low in ((0.66, 0.42), (-0.95, 0.56)):
            c.tube([hull(q, a, 0.014) for q in np.linspace(top + 0.03, low, 7)], [0.026, 0.026, 0.022, 0.018, 0.017, 0.019, 0.021], "#ffc62e", 7, 1.0).ball(hull(low, a, 0.014), 0.022, "#ffc62e", 2, gloss=1.0)
        lid = Clay().put(lid.put(cut), (0, -y, 0))
    return c, lid


def jack_o_lantern():
    grin = [(-0.82, 0.62), (-0.45, 0.53), (-0.27, 0.505), (-0.26, 0.43), (-0.08, 0.42), (-0.07, 0.49), (0.2, 0.495), (0.21, 0.435), (0.34, 0.45), (0.36, 0.51), (0.45, 0.53), (0.82, 0.62), (0.7, 0.45), (0.45, 0.34), (0.2, 0.295), (-0.1, 0.29), (-0.45, 0.34), (-0.7, 0.45)]
    eye = lambda s: (_rounded([(s * 0.4, 0.84), (s * 0.62, 0.655), (s * 0.15, 0.655)], 0.22), None)
    nose = (_rounded([(0, 0.635), (0.085, 0.56), (-0.085, 0.56)], 0.25), None)
    large, lid = _pumpkin_bun([eye(-1), eye(1), nose, (grin, [(-0.64, 0.515), (-0.32, 0.41), (0, 0.36), (0.32, 0.4), (0.64, 0.515)])])
    c, b = Clay().put(_leaning(large.put(lid), 32), (-0.055, 0, 0.05)), np.linspace(0, TAU, 12, endpoint=False)
    small = [(np.stack([s * 0.34 - 0.12 + 0.15 * np.cos(b), 0.625 + 0.075 * np.sin(b)], 1), None) for s in (-1, 1)]
    small.append((_rounded([(-0.72, 0.53), (-0.22, 0.46), (-0.21, 0.4), (0.0, 0.4), (0.01, 0.46), (0.48, 0.53), (0.28, 0.36), (-0.12, 0.3), (-0.52, 0.36)], 0.12, 2), [(-0.5, 0.45), (-0.12, 0.355), (0.26, 0.45)]))
    cup, lid = _pumpkin_bun(small, 0.8)
    c.put(_leaning(cup, 24), (0.215, 0.0, -0.2), yaw=-6, scale=0.56).put(lid, (0.285, 0.05, 0.03), pitch=-14, roll=-16, scale=0.56)
    return _from_steamer(c)


def _white_rabbit(size=1.0, back=0):
    """The head of a rabbit of white dough that looks to the chef, its chin at 0. back: how far its ears lie back, in degrees."""
    c, ears = Clay().ball((0, 0.075, 0), (0.085, 0.078, 0.078), "#fffaf0", 3, gloss=0.35), Clay()
    for s in (-1, 1):
        ear = _form((s * 0.034, 0.0, 0.0, 0.018, 0.012), (s * 0.05, 0.07, 0.01, 0.03, 0.016), (s * 0.062, 0.14, 0.02, 0.022, 0.013), (s * 0.068, 0.175, 0.025, 0.008, 0.007), up=(0, 0, -1))
        ears.put(_skin(ear, "#fffaf0", n=10, gloss=0.35)).put(_skin(ear, "#ff9dbb", np.linspace(0.2, 0.86, 7), (-0.9, 0.9), 4, 0.002, 0.3))
        c.ball((s * 0.052, 0.05, -0.058), (0.02, 0.013, 0.012), "#ffb3c4", 2)
        c.ball((s * 0.034, 0.088, -0.066), 0.0145, "#241a22", 2, gloss=1.0).ball((s * 0.034 - 0.004, 0.095, -0.0795), 0.0048, "#ffffff", 1, gloss=1.0)
        c.ball((s * 0.014, 0.05, -0.074), (0.018, 0.014, 0.012), "#ffffff", 2)
    c.ball((0, 0.064, -0.082), (0.009, 0.007, 0.007), "#ff6f8f", 1, gloss=0.8)
    return Clay().put(c.put(ears, (0, 0.12, 0.01), pitch=back), scale=size)


def _little_hen(size=1.0):
    """A plump hen that looks to the left, of golden chicken."""
    gold, brown, c = "#eda644", "#c9742a", Clay()
    c.put(_skin(_form((-0.034, 0.052, 0, 0.036, 0.036), (0.0, 0.05, 0, 0.05, 0.048), (0.045, 0.064, 0, 0.03, 0.028), (0.07, 0.09, 0, 0.012, 0.012)), gold, np.linspace(0, 1, 11), n=14, gloss=0.6))
    c.ball((-0.036, 0.112, 0), (0.034, 0.034, 0.032), gold, 2, gloss=0.6)
    for s in (-1, 1):
        c.put(_blade((-0.028, 0.06, s * 0.046), (0.068, 0.014, s * 0.008), (0.0, 0.026, 0.0), brown, thick=0.35))
    for i in range(3):
        c.ball((-0.056 + 0.02 * i, 0.15 - 0.004 * abs(i - 1), 0), (0.0125, 0.015, 0.009), "#e2382c", 1, gloss=0.6)
        c.put(_blade((0.05, 0.075, 0), (0.05 + 0.006 * i, 0.055 - 0.022 * i, 0), (-0.012, 0.014, 0), brown, thick=0.5))
    c.lathe([(0.012, 0), (0.0, 0.026)], "#ff8a1c", 6, gloss=0.5)
    c = Clay().put(c)
    return Clay().put(c.put(eyes(0.0135, 0.036), (-0.05, 0.116, -0.018), yaw=30, pitch=-40), scale=size)


def moon_rabbit_mooncake():
    r, h, turn, size, dark = 0.3, 0.115, 18, 96, "#b8651c"
    lobe = lambda b: 1 + 0.055 * (abs(math.sin(7.5 * b)) ** 0.7 - 0.5)
    keys = [(r * 0.95, 0), (r, 0.012), (r, h * 0.88), (r * 0.95, h), (r * 0.8, h * 1.01), (0, h * 1.01)]
    c = Clay().lathe(keys, ["#a85c1a", "#cf8430", "#e39f42", "#f2b858", "#f2b858"], 60, gloss=0.5, wobble=lambda a, q, y: (q * (lobe(a) if q > r * 0.7 else 1), y))
    a = np.linspace(0, TAU, 61)
    c.tube(np.stack([0.25 * np.cos(a), 0 * a + h, 0.25 * np.sin(a)], 1), 0.011, dark, 6, 0.5, cap=False)
    for i in range(6):  # a flower
        b = math.radians(turn + size / 2 + 22 + 44 * i)
        d, e = np.array((math.sin(b), 0, -math.cos(b))), np.array((math.cos(b), 0, math.sin(b)))
        c.ball(d * 0.14 + (0, h, 0), (0.044, 0.014, 0.058), "#e79a3a", 2, yaw=180 - math.degrees(b), gloss=0.6)
        c.tube([d * (0.14 + 0.062 * math.cos(q)) + e * 0.047 * math.sin(q) + (0, h + 0.002, 0) for q in np.linspace(0, TAU, 15)], 0.0095, dark, 5, 0.5, cap=False)
    c = wedge(c, turn, size)
    for s in (-1, 1):
        a = math.radians(turn + s * size / 2)
        d, face, k = np.array((math.sin(a), 0, -math.cos(a))), np.array((-s * math.cos(a), 0, -s * math.sin(a))), lobe(a - math.pi / 2)
        for line, colour, off in (([(0, 0)] + [(q * (k if q > r * 0.7 else 1), y) for q, y in keys], "#eeb455", 0.0), ([(0, h * 0.1), (r * 0.91, h * 0.1), (r * 0.945, h * 0.2), (r * 0.945, h * 0.8), (r * 0.91, h * 0.89), (0, h * 0.89)], "#4e1c16", 0.002)):
            q = [d * x + (0, y, 0) + face * off for x, y in line]
            c.add([(q[0], q[i], q[i + 1]) for i in range(1, len(q) - 1)], [[face] * 3] * (len(q) - 2), colour, 0.4)
        for x, y in ((0.125, 0.3), (0.165, 0.68), (0.205, 0.32), (0.245, 0.66)):
            c.ball(d * x + (0, h * y, 0) + face * 0.003, (0.021, 0.013, 0.012), "#9a3420", 1, yaw=turn + s * size / 2 + 90, gloss=0.8)
    mid = np.array((0.02 * math.sin(math.radians(turn)), h * 0.62, -0.02 * math.cos(math.radians(turn))))
    c = lights.lit(c, mid + (0, 0.03, 0), 0.24, "#ffb92e", 0.9)
    c.put(_shining_ball(0.092, ("#ffa91f", "#ffd94c", "#fff4b0"), (0.46, 0.82), n=26), mid)
    for x, y, q in ((-0.03, 0.022, 0.017), (0.022, 0.034, 0.011), (0.018, -0.022, 0.02), (-0.024, -0.03, 0.01)):  # the craters of the full moon
        p = np.array((x, y, -(0.0925 ** 2 - x * x - y * y) ** 0.5))
        c.put(Clay().lathe([(q, 0), (0, 0.001)], "#ffdc66", 12, gloss=GLOW), mid + clay.rot(0, 48) @ p, pitch=-42)
    rabbit = Clay().ball((0, 0.055, 0.01), (0.075, 0.062, 0.07), "#fffaf0", 3, gloss=0.35).ball((0, 0.05, 0.085), 0.026, "#fffaf0", 2)
    for s in (-1, 1):
        rabbit.ball((s * 0.045, 0.014, -0.055), (0.024, 0.016, 0.032), "#fffaf0", 2)
    c.put(rabbit.put(_white_rabbit(0.95, 40), (0, 0.075, -0.02), pitch=10), (-0.125, h * 1.02, 0.06), yaw=-24)
    return _from_steamer(c)


def _leaf_roof(r0, r1, rise, up=0.03, leaves=6, turn=0.0):
    """A roof of bok choy leaves round the y axis, its eaves at y = 0: white ribs from the top to the tips, which are turned up. r0: how wide it is at its top, `rise` higher."""
    n = leaves * (6 if clay.LOD else 10)
    a = (np.arange(n) + 0.5) * TAU / n
    k = 0.5 + 0.5 * np.cos(leaves * a - turn * TAU)  # 1 at the tips
    far = r1 * (1 - 0.17 * (1 - k ** 1.6))
    row = lambda u, off: np.stack([(r0 + (far - r0) * u) * np.sin(a), rise * (1 - u) ** 1.8 + up * k ** 3 * u ** 3 + off, -(r0 + (far - r0) * u) * np.cos(a)], 1)
    top = (0, 0.4, 0.95) if clay.LOD else (0, 0.2, 0.4, 0.6, 0.8, 0.95)
    rows = [row(u, 0) for u in top] + [row(1.0, -0.004)] + [row(u, -0.012) for u in ((0.96, 0.4) if clay.LOD else (0.97, 0.75, 0.5, 0.25))]
    beside = np.abs(((np.arange(n) + 1) * leaves / n - turn + 0.5) % 1 - 0.5) * 2  # 0 in the middle of a leaf, 1 between two

    def tint(x, j):
        if j + 1 >= len(top):
            return "#4aa84a" if j + 1 == len(top) else "#1f6a30"
        u = (top[j] + top[j + 1]) / 2
        return ("#f3fadf" if x < 0.1 else "#cfe9a2") if x < 0.5 * (1 - u) ** 1.3 + 0.12 else "#1f7434" if x > 0.95 else ("#3f9f46", "#4fae48")[j % 2] if x < 0.7 else ("#2c8a3c", "#36953f")[j % 2]
    tint = [[rgb(tint(x, j)) for j in range(len(rows) - 1)] for x in beside]
    return Clay().grid(np.stack(rows, 1)[::-1], tint[-2::-1] + tint[-1:], 0.5, wrap_u=True)


def jade_lantern():
    jade, c = ("#5fd06a", "#a8f58c", "#f0ffd0"), Clay()
    at = _turned_skin([(0.145, 0.05), (0.18, 0.08), (0.196, 0.15), (0.18, 0.22), (0.145, 0.25)], _flat_sides(6, 0.0))
    c.put(_skin(at, "#2f9f55", np.linspace(0, 1, 8), n=30, gloss=0.5))
    for i in range(6):
        b, w = i * TAU / 6, 0.4
        c.put(_cut_light(at, _rounded([(b - w, 0.14), (b + w, 0.14), (b + w, 0.5), (b + w, 0.86), (b - w, 0.86), (b - w, 0.5)], 0.3), [(b, 0.35), (b, 0.65)], jade, _GOLD_CAP, 0.006))
        c.tube([at(t, b + TAU / 12, 0.003) for t in np.linspace(0, 1, 7)], 0.01, _GOLD_CAP, 6, 0.8)
    c.lathe([(0.1, 0.0), (0.165, 0.0), (0.17, 0.02), (0.165, 0.045), (0.12, 0.055)], ["#e09a1c", _GOLD_CAP, _GOLD_CAP, "#ffd977"], 6, gloss=0.7)
    c.put(_leaf_roof(0.04, 0.275, 0.075, 0.05, 6, 0.5), (0, 0.245, 0))
    c.lathe([(0.05, 0.31), (0.056, 0.322), (0.04, 0.334), (0.02, 0.338)], _GOLD_CAP, fewer(16), gloss=0.9).ball((0, 0.358, 0), 0.028, _GOLD_CAP, 2, gloss=0.9)
    legs = Clay()
    for s in (-1, 1):
        legs.put(_drumstick(0.27, 0.066, "#eaaa58"), (s * 0.19, 0, -0.09), yaw=90 - s * 68)
    c = _leaning(c, 28).put(lights.lit(legs, (0, 0.2, -0.17), 0.22, "#8cff7a", 0.7))
    return _from_steamer(c.put(lights.tassel_of(0.16, "#e2382c"), (0, 0.03, -0.08)))


def rabbit_lantern():
    white, red, c = "#fffaf0", "#e2382c", Clay()
    at = _form((-0.12, 0.175, 0, 0.07, 0.07), (-0.06, 0.18, 0, 0.103, 0.1), (0.03, 0.18, 0, 0.116, 0.112), (0.12, 0.175, 0, 0.097, 0.092), (0.155, 0.175, 0, 0.06, 0.058))
    c.put(_skin(at, white, n=20, gloss=0.35))
    for t0, t1 in ((0.23, 0.42), (0.45, 0.65), (0.68, 0.84)):
        for s in (-1, 1):
            c.put(_cut_light(at, _rounded([(s * 0.38, t0), (s * 1.2, t0), (s * 2.05, t0), (s * 2.05, t1), (s * 1.2, t1), (s * 0.38, t1)], 0.35), [(s * 0.8, (t0 + t1) / 2), (s * 1.6, (t0 + t1) / 2)], ("#ffae2e", "#ffdb52", "#fff8cc"), red, 0.0075, (1, 0.78, 0.5)))
    c.ball((0.21, 0.205, 0), 0.036, white, 2).put(_little_hen(1.1), (0.055, 0.268, 0))
    c.put(_white_rabbit(1.12, 34).put(_baby_carrot(0.17, 0.03), (0, 0.0, -0.105), yaw=8), (-0.185, 0.155, -0.035), yaw=16, pitch=12)
    c = Clay().put(c, (0, 0.012, 0), pitch=16)
    for x in (-0.09, 0.105):  # its wheels stand on the ground
        c.tube([(x, 0.07, -0.08), (x, 0.07, 0.16)], 0.01, "#c98d45", 6, 0.3)
        for z in (-0.075, 0.165):
            c.put(Clay().put(_carrot_coin(0.074, 0.034, 20)).lathe([(0, 0), (0.071, 0)], "#f58c22", 20, gloss=0.5).ball((0, 0.036, 0), (0.014, 0.008, 0.014), "#ffd977", 1), (x, 0.073, z), pitch=-74)
    c = Clay().put(c, (0, 0.012 if food.DISHES else 0, 0), yaw=-14)
    if food.DISHES:  # a banana leaf
        a, x = np.arange(72) * TAU / 72, np.linspace(-0.3, 0.3, 41)
        c.put(_dough_rows(np.stack([0.345 * np.cos(a), 0.225 * np.sin(a)], 1), np.stack([x, 0 * x], 1), [(0, 0.004), (0.02, 0.014), (0.5, 0.006), (0.97, 0.004), (1, 0.008)], "#3c9a44", 0.5))
        c.tube([(x, 0.008, 0) for x in np.linspace(-0.33, 0.33, 9)], 0.007, "#a9dc7a", 5, 0.4)
        for x in np.linspace(-0.24, 0.27, 7):
            for s in (-1, 1):
                far = 0.215 * math.sqrt(1 - (min(0.34, abs(x) + 0.03) / 0.345) ** 2)
                c.tube([(x - 0.03, 0.007, s * 0.004), (x, 0.0085, s * far * 0.5), (x + 0.03, 0.0125, s * far * 0.94)], [0.0045, 0.0035, 0.002], "#7cc65a", 4, 0.4)
    return _from_steamer(c)


def stone_lantern():
    pale, grey, dark, six = "#cfcdc6", "#b6b3aa", "#85817a", _flat_sides(6, 0.02)
    hewn = lambda keys, *to: _skin(_turned_skin(keys, six), lambda t, a: next(q for far, q in to if t < far), (0, *(far for far, _ in to)), n=30, gloss=0.25)  # to: how far up which colour goes
    foot = hewn([(0.138, 0), (0.146, 0.01), (0.142, 0.03), (0.11, 0.038), (0.102, 0.052), (0.07, 0.06), (0, 0.062)], (0.1, dark), (0.24, pale), (0.36, pale), (0.52, grey), (0.7, pale), (1, grey))
    c = hewn([(0.07, -0.06), (0.058, 0), (0.056, 0.05), (0.075, 0.09)], (0.5, grey), (1, grey))
    c.put(hewn([(0.07, 0.078), (0.148, 0.098), (0.17, 0.114), (0.164, 0.136), (0.12, 0.144), (0, 0.146)], (0.32, dark), (0.46, pale), (0.58, pale), (0.72, pale), (1, grey)))
    at = _turned_skin([(0.148, 0.14), (0.154, 0.155), (0.154, 0.305), (0.148, 0.32)], six)
    c.put(_skin(at, "#fffdf6", (0, 0.3, 0.7, 1), n=30, gloss=0.25))
    for i in range(6):
        b = i * TAU / 6
        edge = [(b - 0.45, 0.07), (b + 0.45, 0.07), (b + 0.45, 0.95), (b - 0.45, 0.95)]
        c.put(_cut_light(at, _rounded(edge, 0.2, 2 if clay.LOD else 3), None, ("#ffa51f", "#ffd24a", "#fff8cc"), "#8f897e", 0.0075, (1, 0.8, 0.5)))
    cap = _turned_skin([(0.08, 0.318), (0.19, 0.298), (0.222, 0.322), (0.207, 0.373), (0.135, 0.421), (0, 0.44)])
    c.put(_skin(cap, lambda t, a: "#f6e6c2" if t < 0.4 else "#94582f" if t < 0.7 else "#a3673a", (0, 0.2, 0.4, 0.46, 0.55, 0.7, 0.85, 1), n=36, gloss=0.6))
    for i in range(3):  # the star that is cut into a shiitake
        c.tube([cap(1 - 0.36 * abs(q), i * TAU / 6 + (math.pi if q < 0 else 0), 0.001) for q in np.linspace(-1, 1, 9)], [0.002, 0.01, 0.015, 0.017, 0.018, 0.017, 0.015, 0.01, 0.002], "#fbeed0", 6, 0.3)
    c = Clay().put(foot, (0, 0.04, 0), pitch=10).put(c, (0, 0.085, 0.015), pitch=34)
    for i in range(7):  # it stands on a ring of meat
        a = (i - 3) * TAU / 7
        c.put(_slice_of_roast(0.107, i), (0.17 * math.sin(a), 0.014 * (i % 2), -0.156 * math.cos(a)), yaw=-math.degrees(a))
    return _from_steamer(c, high=TALL)


def _glowing_mushroom(r, h, spots, skin="#7d4529"):
    """A fat mushroom; its spots (t, a, size) and the frill of gills round its rim shine like things in the deep sea."""
    c = Clay().lathe([(r * 0.5, 0), (r * 0.52, h * 0.15), (r * 0.36, h * 0.6), (r * 0.4, h * 1.05)], "#f5e2c0", fewer(18), gloss=0.35)
    at = _turned_skin([(r * 0.38, h), (r * 0.9, h * 0.98), (r, h + r * 0.1), (r * 0.96, h + r * 0.42), (r * 0.72, h + r * 0.78), (r * 0.36, h + r * 0.96), (0, h + r)])
    c.put(_skin(at, skin, np.linspace(0.36, 1, fewer(9) + 1), n=24, gloss=0.6))
    n = 20 if clay.LOD else 40
    a = np.arange(n + 1) * TAU / n
    t = np.stack([0 * a + 0.12, 0 * a + 0.27, 0.385 + 0.02 * np.cos(10 * a)])
    c.grid(at(t, a[None], np.array((0.0, 0.004, 0.004))[:, None]), [[rgb(lights.LEAF[(1, 2)[j // (n // 20) % 2] if i else 0]) for j in range(n)] for i in range(2)], GLOW, normals=_normal(at, t, a[None]))
    for t, a, q in spots:
        spot = Clay()
        for share, up, colour in ((1, 0.0, lights.SEA[0]), (0.74, 0.3, lights.SEA[1]), (0.42, 0.42, lights.SEA[2])):
            spot.lathe([(q * r * share, up * q * r * 0.5), (q * r * share * 0.8, (up + 0.2) * q * r * 0.5), (0, (up + 0.3) * q * r * 0.5)], colour, fewer(14), gloss=GLOW)
        _stick(c, spot, at, t, a)
    return c


def glow_mushrooms():
    c = Clay().lathe([(0.25, 0), (0.272, 0.014), (0.262, 0.038), (0.225, 0.048), (0, 0.05)], ["#f0a81c", "#ffc22e", "#ffdc62", "#ffd043"], 40, gloss=0.7, wobble=lambda a, q, y: (q * (1 + 0.04 * math.sin(5 * a) + 0.02 * math.sin(9 * a + 1)), y))
    parts = (0.155, 0.17, 0.02, 0.08, 3), (0.118, 0.1, -0.165, -0.035, 4), (0.1, 0.075, 0.165, -0.07, -3), (0.066, 0.05, 0.0, -0.19, 0)
    for r, h, x, z, _ in parts:
        c = lights.lit(c, (x, 0.12, z - 0.03), 0.17, "#5ff0ff", 0.6)
    spots = ((0.93, 0.3, 0.24), (0.72, -0.72, 0.23), (0.7, 0.32, 0.27), (0.54, -0.2, 0.17), (0.69, 1.35, 0.22), (0.53, 0.95, 0.16), (0.53, -1.3, 0.17), (0.72, 2.6, 0.22), (0.72, -2.1, 0.22))
    for i, (r, h, x, z, roll) in enumerate(parts):
        c.put(_glowing_mushroom(r, h, spots if i < 3 else spots[:5]), (x, 0.045, z), pitch=16, roll=roll)
    return _from_steamer(lay(c, (_bok_choy_head(0.2), -0.24, 0.15), (_bok_choy_head(0.2), 0.25, 0.13, 30)))


def paper_boat_lamps():
    boat = _dough_boat().put(lights.flame(0.22, 0.056, 1), (0, 0.07, -0.045))
    boat.put(_soup_shrimp([(0.075, 0.17, 0.022), (0.105, 0.182, 0.031), (0.148, 0.165, 0.036), (0.168, 0.118, 0.034), (0.155, 0.072, 0.028), (0.122, 0.044, 0.021), (0.092, 0.038, 0.013)],
                          [[(0.0, 0.03), (-0.02, 0.055)], [(0.012, 0.032), (0.012, 0.062)]], arms=(3, 4)), (0.02, 0, -0.1), scale=0.92)
    boat = Clay().put(boat, pitch=42)
    c = _lying_bok_choy(0.5, 0.32)
    c = Clay().put(c, (-0.06, 0, -0.09), yaw=-4).put(_other_way_round(_lying_bok_choy(0.36, 0.224)), (0.16, 0, 0.2), yaw=4)
    return _from_steamer(c.put(_other_way_round(boat), (-0.05, 0.02, -0.12), yaw=6, scale=1.1).put(boat, (0.17, 0.02, 0.17), yaw=-8, scale=0.7))


def pagoda_lantern():
    c, y = Clay(), 0.0
    for w, h, eaves, above in ((0.15, 0.135, 0.232, 0.125), (0.125, 0.12, 0.2, 0.1), (0.1, 0.106, 0.166, 0.016)):
        wall = _turned_skin([(w * 1.36, 0), (w * 1.43, h * 0.25), (w * 1.43, h * 0.75), (w * 1.36, h)], _flat_sides(4))
        c.put(_skin(wall, "#fff2da", (0, 0.25, 0.75, 1), n=40, gloss=0.3), (0, y, 0))
        arch = [(0.49, 0)] + [(0.49 * math.cos(b), 0.84 - 0.49 * w / h * (1 - math.sin(b))) for b in np.linspace(0, math.pi, fewer(13))] + [(-0.49, 0)]
        for k in range(4):
            c.put(_cut_light(wall, [(math.atan(x) + k * TAU / 4, t) for x, t in arch], None, lights.GOLD, "#a82a18", 0.0065, (1, 0.76, 0.46)), (0, y, 0))
        for x, z in ((-w, -w), (w, -w), (-w, w), (w, w)):
            c.tube([(x, y, z), (x, y + h, z)], 0.022, "#bb351d", fewer(14), 0.7)
        c.put(_upswept_roof(above, eaves, 0.036, 0.062), (0, y + h + 0.006, 0))
        y += h + 0.04
    c.lathe([(0.03, -0.004), (0.034, 0.008), (0.012, 0.02), (0.02, 0.028), (0.009, 0.036), (0.016, 0.044), (0.0065, 0.052), (0.005, 0.085)], _GOLD_CAP, fewer(16), (0, y, 0), 0.9).ball((0, y + 0.096, 0), 0.023, "#ffd23c", 2, gloss=1.0)
    steps = Clay()
    for i, (size, z) in enumerate(((0.1, -0.03), (0.135, -0.05), (0.168, -0.07))):
        steps.put(_slice_of_roast(size), (0, -0.024 * (i + 1), z), scale=(1.0, 0.024 / size / 0.36, 0.72))
    return _from_steamer(_seen_lower(c.put(steps, (0, 0, -0.17)), 16, 0.6), high=TALL)
