"""Do travelling things (boats, carts...) run into the scenery anywhere on their route? No game needed.
  scripts/py check_route.py floating      the name of a level module in Overcooked2/CustomLevels/generator/lvgen/levels, such as floating or highland
Surfaces are compared in cubes of 0.1 m, each traveller at the height it has there.
It looks at ROUND with its TRAFFIC and at every way in SWIM.
shortcut: rocking (about 6 cm), the slope that LEANING travellers follow, SWAY and LIFE (the game's own palms, birds) are left out: look at those in the
photo. The first and last 4 m of an open way are left out too: there things may come out of a rock or sink into the ground."""
import importlib
import math
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../../Overcooked2/CustomLevels/generator"))
from lvgen import motion  # noqa: E402
from lvgen.clay import Painted  # noqa: E402

G, HALF, LOW, HIGH = 0.1, 60.0, -3.0, 13.0  # LOW and HIGH: from the waterline
N, H = int(2 * HALF / G), int((HIGH - LOW) / G)


def surface(clay):
    """Points all over a model."""
    P = clay.arrays()[0]
    area = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) / 2
    rng, out = np.random.default_rng(0), [P.reshape(-1, 3)]
    for t, n in zip(P, np.minimum((area / (G * G) * 3).astype(int) + 2, 4000)):
        a, b = rng.random(n), rng.random(n)
        f = a + b > 1
        a[f], b[f] = 1 - a[f], 1 - b[f]
        out.append(t[0] + a[:, None] * (t[1] - t[0]) + b[:, None] * (t[2] - t[0]))
    return np.concatenate(out)


def cells(p, x, y, z, yaw, scale, above=LOW):
    a, p = math.radians(yaw), p * scale
    q = np.stack([p[:, 0] * math.cos(a) + p[:, 2] * math.sin(a) + x, p[:, 1] + y, -p[:, 0] * math.sin(a) + p[:, 2] * math.cos(a) + z], 1)
    i = np.floor((q[q[:, 1] > above] + (HALF, -LOW, HALF)) / G).astype(int)
    i = i[((i >= 0) & (i < (N, H, N))).all(1)]
    return np.unique((i[:, 0] * H + i[:, 1]) * N + i[:, 2])


def collisions(b):
    """{(traveller, thing, x, z): (cells shared, where the traveller is)}, the worst place of each pair."""
    ways = [(b.ROUND, b.TRAFFIC), *((points, who) for _, points, _, who in getattr(b, "SWIM", ()))]
    ways = [(points, [m for q in who if q for m in (q if isinstance(q, tuple) else (q,))]) for points, who in ways]  # without gaps
    things = [(m, x, sum(y), z, yaw, s) for m, x, z, yaw, s, *y in b.ON_WATER + b.AFLOAT]
    things += [(m, x, y - b.WATERLINE, z, yaw, *(s or [1])) for m, x, y, z, yaw, *s in b.ON_DECK]
    models = {m: b.SCENERY[m]() for m in {t[0] for t in things} | {m for _, who in ways for m in who}}
    shape, hits = {m: surface(c) for m, c in models.items() if not isinstance(c, Painted)}, {}  # painted are only flat ground and light in the water
    things, ways = [t for t in things if t[0] in shape], [(points, [m for m in who if m in shape]) for points, who in ways]
    taken = [(t, cells(shape[t[0]], *t[1:])) for t in things]
    busy = np.zeros(N * H * N, bool)
    for _, c in taken:
        busy[c] = True
    for points, who in ways:
        route, foot = motion.smooth(points), 0.2 if points[0][1] else -0.15  # boats start at 0, in the water. A road and its steps are not in the way
        if points[0] != points[-1]:
            route = [p for p in route if min(math.dist(p, route[0]), math.dist(p, route[-1])) > 4]
        for m in sorted(set(who)):
            for p, q in zip(route, route[1:]):
                own = cells(shape[m], *p[:3], math.degrees(math.atan2(q[0] - p[0], q[2] - p[2])) + 180, 1.0, p[1] + foot)
                if busy[own].any():
                    for t, c in taken:
                        n = len(np.intersect1d(own, c, assume_unique=True))
                        key = (m, t[0], t[1], t[3])
                        if n > hits.get(key, (0,))[0]:
                            hits[key] = (n, (round(p[0], 1), round(p[2], 1)))
    return hits


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    found = collisions(importlib.import_module("lvgen.levels." + sys.argv[1]))
    for (m, t, x, z), (n, at) in sorted(found.items(), key=lambda k: -k[1][0]):
        print(f"{m} runs into {t} at ({x}, {z}): {n} cells of 0.1 m when it is at {at}")
    print("COLLISIONS" if found else "OK: nothing in the way on the whole route")
    sys.exit(bool(found))
