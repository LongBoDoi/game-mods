"""Do travelling things (boats, carts...) run into the scenery anywhere on their route? No game needed.
  scripts/py check_route.py floating      the name of a level module in Overcooked2/CustomLevels/generator/lvgen/levels, such as floating or highland
Surfaces are compared on a 0.1 m grid in two layers above the route: hulls and wheels (up to 0.7 m) and people, roofs (up to 2.6 m).
It looks at ROUND with its TRAFFIC and at every way in SWIM.
shortcut: a way is compared at the height where it starts, so one that climbs or sinks isn't checked; rocking (about 6 cm), SWAY and LIFE (the game's own
palms, birds) are left out. Look at those in the photo."""
import importlib
import math
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../../Overcooked2/CustomLevels/generator"))
from lvgen import motion  # noqa: E402

G, HALF = 0.1, 40.0
N = int(2 * HALF / G)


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


def cells(p, x, y, z, yaw, scale, layer):
    a, p = math.radians(yaw), p * scale
    q = np.stack([p[:, 0] * math.cos(a) + p[:, 2] * math.sin(a) + x, p[:, 1] + y, -p[:, 0] * math.sin(a) + p[:, 2] * math.cos(a) + z], 1)
    q = q[(q[:, 1] > layer[0]) & (q[:, 1] < layer[1])]
    i = np.floor((q[:, [0, 2]] + HALF) / G).astype(int)
    i = i[((i >= 0) & (i < N)).all(1)]
    return np.unique(i[:, 0] * N + i[:, 1])


def collisions(b):
    """{(traveller, thing, x, z): (cells shared, where the traveller is)}, the worst place of each pair."""
    ways = [(b.ROUND, b.TRAFFIC), *((points, who) for _, points, _, who in getattr(b, "SWIM", ()))]
    things = [(m, x, sum(y), z, yaw, s) for m, x, z, yaw, s, *y in b.ON_WATER + b.AFLOAT]
    things += [(m, x, y - b.WATERLINE, z, yaw, *(s or [1])) for m, x, y, z, yaw, *s in b.ON_DECK]
    shape, hits = {m: surface(b.SCENERY[m]()) for m in {t[0] for t in things} | {m for _, who in ways for m in who}}, {}
    for points, who in ways:
        way, route = points[0][1], motion.smooth(points)  # way: above the waterline, 0 for boats. A road's own surface is not in the way
        for layer in (0.08 if way else -0.15, 0.7), (0.7, 2.6):
            taken = [(t, cells(shape[t[0]], t[1], t[2] - way, *t[3:], layer)) for t in things]
            busy = np.zeros(N * N, bool)
            for _, c in taken:
                busy[c] = True
            for m in sorted(set(who)):
                for p, q in zip(route, route[1:]):
                    own = cells(shape[m], p[0], 0.0, p[2], math.degrees(math.atan2(q[0] - p[0], q[2] - p[2])) + 180, 1.0, layer)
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
