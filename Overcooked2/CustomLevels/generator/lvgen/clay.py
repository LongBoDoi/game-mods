"""Low-poly modelling in code: shapes -> a Unity mesh typetree, and a picture of the shape for its order ticket.
Unity axes (y up, left-handed); 1 unit = 1 m; a dish stands on y = 0 and fits in a circle of radius 0.34 (a plate)."""
import math
import random
import struct

import numpy as np

TAU = 2 * math.pi


def rgb(c):
    """'#rrggbb' or a 0..1 triple -> array"""
    if isinstance(c, str):
        return np.array([int(c[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return np.asarray(c, float)


def mix(a, b, t):
    return rgb(a) * (1 - t) + rgb(b) * t


def several(c):
    """Is it a list of colours, not one colour?"""
    return not isinstance(c, str) and (isinstance(c[0], str) or not np.isscalar(c[0]))


def curve(points, n, closed=False):
    """n points on a smooth line (Catmull-Rom) through these, which may have any number of columns, such as a radius. closed: back to the first, not said twice."""
    p = np.asarray(points, float).reshape(len(points), -1)
    p = np.concatenate([p[-1:], p, p[:2]] if closed else [2 * p[:1] - p[1:2], p, 2 * p[-1:] - p[-2:-1]])
    t = np.linspace(0, len(p) - 3, n, endpoint=not closed)
    i = np.minimum(t.astype(int), len(p) - 4)
    f, (a, b, c, d) = (t - i)[:, None], (p[i + k] for k in range(4))
    return b + f / 2 * (c - a + f * (2 * a - 5 * b + 4 * c - d + f * (3 * (b - c) + d - a)))


def rot(yaw=0, pitch=0, roll=0):
    """degrees; roll about z, then pitch about x, then yaw about y"""
    y, p, r = (math.radians(a) for a in (yaw, pitch, roll))
    cy, sy, cp, sp, cr, sr = math.cos(y), math.sin(y), math.cos(p), math.sin(p), math.cos(r), math.sin(r)
    return (np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]) @ np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]])
            @ np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]]))


LOD = 0  # 1 halves the balls' detail: tickets are drawn finely, the models in the kitchen are small on screen
fewer = lambda n: max(5, round(n * 0.6)) if LOD else n  # sides of something round, for the same reason
GLOW = 2.0  # this gloss, or more: the triangles shine by themselves, whatever the light, in the game (own.materials) and on the ticket


class Clay:
    """A bag of coloured triangles: P (n,3,3) corners, N (n,3,3) corner normals, C (n,3) colours, G (n) gloss 0..1, or GLOW."""

    def __init__(self):
        self.p, self.n, self.c, self.g = [], [], [], []

    def add(self, p, n, c, gloss=0.15):
        p, n = np.asarray(p, float).reshape(-1, 3, 3), np.asarray(n, float).reshape(-1, 3, 3)
        c = np.array([rgb(q) for q in c]) if several(c) else np.broadcast_to(rgb(c), (len(p), 3))
        flip = np.einsum("ij,ij->i", np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), n.sum(1)) < 0
        p, n = p.copy(), n.copy()  # Unity draws a triangle only from the side its corners run clockwise
        p[flip] = p[flip][:, ::-1]
        n[flip] = n[flip][:, ::-1]
        face = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        size = np.linalg.norm(face, axis=1)
        ok = size > 1e-9
        none = np.linalg.norm(n, axis=2) < 0.5  # where a leaf runs to a point; the game would draw it white
        n = np.where(none[..., None], (face / np.maximum(size, 1e-12)[:, None])[:, None], n)
        self.p.append(p[ok]); self.n.append(n[ok]); self.c.append(c[ok]); self.g.append(np.full(ok.sum(), float(gloss)))
        return self

    def arrays(self):
        return (np.concatenate(self.p), np.concatenate(self.n), np.concatenate(self.c), np.concatenate(self.g)) if self.p \
            else (np.zeros((0, 3, 3)), np.zeros((0, 3, 3)), np.zeros((0, 3)), np.zeros(0))

    def shining(self):
        """Which triangles glow."""
        return self.arrays()[3] >= GLOW

    def put(self, other, at=(0, 0, 0), yaw=0, pitch=0, roll=0, scale=1.0):
        """Add a copy of another model."""
        p, n, c, g = other.arrays()
        m = rot(yaw, pitch, roll)
        s = np.broadcast_to(np.asarray(scale, float), 3)
        nn = (n / s) @ m.T
        nn /= np.maximum(np.linalg.norm(nn, axis=2, keepdims=True), 1e-9)
        self.p.append((p * s) @ m.T + np.asarray(at, float)); self.n.append(nn); self.c.append(c); self.g.append(g)
        return self

    # ---- shapes
    def grid(self, pts, colour, gloss=0.15, wrap_u=False, normals=None):
        """pts (u,v,3): a smooth surface. colour: one colour, or (u-1|u, v-1, 3) per cell."""
        pts = np.asarray(pts, float)
        if wrap_u:
            pts = np.concatenate([pts, pts[:1]])
        if normals is None:
            du = np.gradient(pts, axis=0)
            if wrap_u:
                du[0] = du[-1] = (pts[1] - pts[-2]) / 2
            dv = np.gradient(pts, axis=1)
            normals = np.cross(dv, du)
            ln = np.linalg.norm(normals, axis=2, keepdims=True)
            normals = np.where(ln > 1e-12, normals / np.maximum(ln, 1e-12), 0)
            for v, w in ((0, 1), (-1, -2)):  # poles
                bad = np.linalg.norm(normals[:, v], axis=1) < 0.5
                normals[bad, v] = normals[bad, w]
        elif wrap_u:
            normals = np.concatenate([normals, normals[:1]])
        a, b, c, d = pts[:-1, :-1], pts[1:, :-1], pts[1:, 1:], pts[:-1, 1:]
        na, nb, nc, nd = normals[:-1, :-1], normals[1:, :-1], normals[1:, 1:], normals[:-1, 1:]
        p = np.concatenate([np.stack([a, b, c], 2).reshape(-1, 3, 3), np.stack([a, c, d], 2).reshape(-1, 3, 3)])
        n = np.concatenate([np.stack([na, nb, nc], 2).reshape(-1, 3, 3), np.stack([na, nc, nd], 2).reshape(-1, 3, 3)])
        if several(colour):
            cc = np.asarray(colour, float).reshape(-1, 3)
            colour = np.concatenate([cc, cc])
        return self.add(p, n, colour, gloss)

    def lathe(self, profile, colour, n=24, at=(0, 0, 0), gloss=0.15, wobble=None, squash=1.0):
        """Spin (radius, y) points round the y axis, outside facing out when the points run bottom to top. Corners
        sharper than 40 degrees stay sharp. colour: one, or one per segment. wobble(angle, r, y) -> (r, y)."""
        prof = np.asarray(profile, float)
        seg = np.diff(prof, axis=0)
        sn = np.stack([seg[:, 1], -seg[:, 0]], 1)
        sn /= np.maximum(np.linalg.norm(sn, axis=1, keepdims=True), 1e-9)
        ang = np.linspace(0, TAU, n + 1)
        many = several(colour)
        for i in range(len(seg)):
            na = sn[i] if i == 0 or sn[i] @ sn[i - 1] < 0.766 else sn[i] + sn[i - 1]
            nb = sn[i] if i == len(seg) - 1 or sn[i] @ sn[i + 1] < 0.766 else sn[i] + sn[i + 1]
            na, nb = na / np.linalg.norm(na), nb / np.linalg.norm(nb)
            pts, nor = np.zeros((n + 1, 2, 3)), np.zeros((n + 1, 2, 3))
            for k, (q, nn) in enumerate(((prof[i], na), (prof[i + 1], nb))):
                for j, a in enumerate(ang):
                    r, y = wobble(a % TAU, *q) if wobble else q
                    pts[j, k] = (r * math.cos(a) + at[0], y + at[1], r * math.sin(a) * squash + at[2])
                    nor[j, k] = (nn[0] * math.cos(a), nn[1], nn[0] * math.sin(a))
            self.grid(pts, colour[i] if many else colour, gloss, normals=nor)
        return self

    def ball(self, at, r, colour, detail=2, bump=0.0, seed=0, box=1.0, gloss=0.15, yaw=0, pitch=0, roll=0, spots=None):
        """An ellipsoid (r: number or 3), knobbly with bump, towards a rounded box as box goes 1 -> 0.3.
        spots: (colour, share) freckles."""
        v, f = _ico(max(0, detail - LOD))
        rnd = random.Random(seed)
        ks = [(np.array([rnd.uniform(-1, 1) for _ in range(3)]) * 4, rnd.uniform(0, TAU)) for _ in range(5)]
        d = np.sign(v) * np.abs(v) ** box
        if box < 1:
            d /= np.maximum(np.max(np.abs(d), axis=1, keepdims=True), 1e-9) ** 0.5
        d = d * (1 + bump * sum(np.sin(v @ k + o) for k, o in ks)[:, None] / 2.2)
        q = d * np.broadcast_to(np.asarray(r, float), 3)
        tri = q[f]
        fn = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        fn *= np.sign(np.einsum("ij,ij->i", fn, tri.mean(1)))[:, None]
        vn = np.zeros_like(q)
        for k in range(3):
            np.add.at(vn, f[:, k], fn)
        vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-9)
        m = rot(yaw, pitch, roll)
        c = np.tile(rgb(colour), (len(f), 1))
        if spots:
            pick = np.array([rnd.random() < spots[1] for _ in f])
            c[pick] = rgb(spots[0])
        return self.add((tri @ m.T) + np.asarray(at, float), vn[f] @ m.T, c, gloss)

    def tube(self, path, r, colour, n=8, gloss=0.15, cap=True):
        """A round string along path (k,3). r and colour: one value, or one per point / per segment."""
        path = np.asarray(path, float)
        k = len(path)
        r = np.broadcast_to(np.asarray(r, float), k)
        t = np.gradient(path, axis=0)
        t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
        up = np.array([0, 1, 0]) if abs(t[0][1]) < 0.9 else np.array([1, 0, 0])
        a = np.cross(up, t[0]); a /= np.linalg.norm(a)
        rings, nors = [], []
        for i in range(k):
            a = a - t[i] * (a @ t[i]); a /= np.linalg.norm(a)
            b = np.cross(t[i], a)
            ring = [a * math.cos(q) + b * math.sin(q) for q in np.linspace(0, TAU, n + 1)]
            nors.append(ring)
            rings.append(path[i] + np.array(ring) * r[i])
        many = several(colour)
        col = np.repeat(np.array([rgb(c) for c in colour])[:k - 1, None], n, axis=1) if many else colour
        self.grid(np.array(rings), col, gloss, normals=np.array(nors))
        if cap:
            for i, s in ((0, -1), (-1, 1)):
                if r[i] > 1e-4:
                    ring, c0 = rings[i], path[i]
                    p = np.stack([np.tile(c0, (n, 1)), ring[:-1], ring[1:]], 1)
                    self.add(p, np.tile(t[i] * s, (n, 3, 1)), rgb(colour[i]) if many else colour, gloss)
        return self

    def slice(self, at, r, h, rings, n=16, yaw=0, pitch=0, roll=0, rim=None, gloss=0.2, wedge=None, squash=1.0):
        """A round slice, thickness h. rings: [(outer radius share, colour), ...] from the middle out. wedge: (from,
        to, colour, count): spokes between two radius shares, as in citrus and tomato."""
        s = Clay()
        prev = 0.0
        for share, colour in rings:
            s.lathe([(r * share, h), (r * prev, h)], colour, n, gloss=gloss, squash=squash)
            prev = share
        s.lathe([(r * 0.96, 0), (r, h * 0.35), (r, h * 0.7), (r * prev, h)], rim if rim is not None else rings[-1][1], n,
                gloss=gloss, squash=squash)
        if wedge:
            a0, a1, colour, count = wedge
            for i in range(count):
                t0, t1 = (i + 0.12) * TAU / count, (i + 0.88) * TAU / count
                y = h + r * 0.012
                q = [(r * a0 * math.cos((t0 + t1) / 2), y, r * a0 * math.sin((t0 + t1) / 2))]
                q += [(r * a1 * math.cos(t), y, r * a1 * math.sin(t) * squash) for t in np.linspace(t0, t1, 4)]
                for j in range(1, 4):
                    s.add([q[0], q[j], q[j + 1]], [[0, 1, 0]] * 3, colour, gloss + 0.15)
        return self.put(s, at, yaw, pitch, roll)

    def leaf(self, at, length, width, colour, vein=None, yaw=0, pitch=0, roll=0, curl=0.25, wave=0.0, n=8, gloss=0.2, tip=1.0):
        """A leaf growing along +z, two-sided. curl bends the tip down; wave ruffles the edge (lettuce)."""
        u = np.linspace(0, 1, n + 1)
        half = width / 2 * np.sin(np.pi * np.clip(u, 0, 1) ** (0.75 * tip)) ** 0.8
        xs = np.array([-1, -0.5, -0.08, 0.08, 0.5, 1])
        pts = np.zeros((n + 1, len(xs), 3))
        for i in range(n + 1):
            for j, x in enumerate(xs):
                y = length * (curl * math.sin(math.pi * u[i]) - curl * 0.8 * u[i] ** 2) + abs(x) * half[i] * 0.35
                y += wave * length * abs(x) * math.sin(u[i] * 17 + x * 2.2)
                pts[i, j] = (x * half[i] * (1 + wave * 0.6 * math.sin(u[i] * 23)), y, u[i] * length)
        col = np.tile(rgb(colour), (n, len(xs) - 1, 1))
        col[:, 2] = rgb(vein if vein is not None else mix(colour, "#ffffff", 0.35))
        s = Clay()
        s.grid(pts, col, gloss)
        p, nn, c, _ = s.arrays()
        up = np.where(nn[..., 1:2] < 0, -nn, nn)
        t = Clay().add(p, up, c, gloss).add(p - up * 0.0015, -up, c * 0.82, gloss)
        return self.put(t, at, yaw, pitch, roll)

    # ---- facts
    def bounds(self):
        p = self.arrays()[0].reshape(-1, 3)
        return p.min(0), p.max(0)


class Painted(Clay):
    """A shape that wears a picture of its own instead of the palette's colours, such as a sea floor with pools of light: seen from
    above the picture covers x0 to x1 and z0 to z1, north up. paint: a function that makes the picture. An RGBA picture makes it
    see-through and as bright as painted: the light round a lamp."""

    def __init__(self, paint, x0, z0, x1, z1):
        super().__init__()
        self.paint, self.span = paint, (x0, z0, x1, z1)

    def uvs(self):
        """The place in the picture of every corner: (n, 3, 2), from 0 to 1, up and to the right."""
        (x0, z0, x1, z1), p = self.span, self.arrays()[0]
        return np.stack([(p[..., 0] - x0) / (x1 - x0), (p[..., 2] - z0) / (z1 - z0)], -1)


_ICO = {}


def _ico(detail):
    if detail not in _ICO:
        g = (1 + 5 ** 0.5) / 2
        v = [(-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g), (0, -1, -g), (0, 1, -g), (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1)]
        f = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
             (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
        v = [np.array(p) / math.hypot(1, g) for p in v]
        for _ in range(detail):
            mid, nf = {}, []

            def m(a, b):
                k = (min(a, b), max(a, b))
                if k not in mid:
                    q = v[a] + v[b]
                    v.append(q / np.linalg.norm(q))
                    mid[k] = len(v) - 1
                return mid[k]
            for a, b, c in f:
                x, y, z = m(a, b), m(b, c), m(c, a)
                nf += [(a, x, z), (b, y, x), (c, z, y), (x, y, z)]
            f = nf
        _ICO[detail] = (np.array(v), np.array(f))
    return _ICO[detail]


# ---------------------------------------------------------------- the picture
def _raster(P, size, attrs):
    """Z-buffer P (n,3,3), already in pixels with z = depth (smaller is nearer). -> depth, triangle index, barycentrics."""
    zb = np.full((size, size), np.inf)
    ti = np.full((size, size), -1, int)
    bary = np.zeros((size, size, 3))
    lo = np.clip(np.floor(P[..., :2].min(1)).astype(int), 0, size)
    hi = np.clip(np.ceil(P[..., :2].max(1)).astype(int) + 1, 0, size)
    for i in range(len(P)):
        (x0, y0), (x1, y1) = lo[i], hi[i]
        if x1 <= x0 or y1 <= y0:
            continue
        a, b, c = P[i]
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-9:
            continue
        xs, ys = np.arange(x0, x1)[None, :] + 0.5, np.arange(y0, y1)[:, None] + 0.5
        w0 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / den
        w1 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / den
        w2 = 1 - w0 - w1
        z = w0 * a[2] + w1 * b[2] + w2 * c[2]
        win = zb[y0:y1, x0:x1]
        hit = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6) & (z < win)
        if hit.any():
            win[hit] = z[hit]
            ti[y0:y1, x0:x1][hit] = i
            bary[y0:y1, x0:x1][hit] = np.stack([w0, w1, w2], -1)[hit]
    return zb, ti, bary


def _blur(a, r):
    """Mean over a (2r+1) square."""
    for ax in (0, 1):
        s = np.cumsum(np.pad(a, [(r + 1, r) if i == ax else (0, 0) for i in (0, 1)], mode="edge"), axis=ax)
        n, k = a.shape[ax], 2 * r + 1
        a = (np.take(s, range(k, n + k), ax) - np.take(s, range(0, n), ax)) / k
    return a


def picture(clay, size=256, pitch=48, yaw=0, outline="#3a2416", over=4):
    """A lit, outlined picture on a transparent ground, seen from the front and above like the game's own tickets."""
    from PIL import Image, ImageFilter
    P, N, C, G = clay.arrays()
    S = size * over
    view = rot(0, -pitch, 0) @ rot(yaw)              # camera looks along +z after this
    V = P @ view.T
    lo, hi = V.reshape(-1, 3).min(0), V.reshape(-1, 3).max(0)
    k = S * 0.9 / max(hi[0] - lo[0], hi[1] - lo[1])
    mid = (lo + hi) / 2
    px = np.stack([(V[..., 0] - mid[0]) * k + S / 2, S / 2 - (V[..., 1] - mid[1]) * k, V[..., 2]], -1)
    zb, ti, ba = _raster(px, S, None)
    on = ti >= 0
    t = ti[on]
    n = np.einsum("ij,ijk->ik", ba[on], N[t]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    pos = np.einsum("ij,ijk->ik", ba[on], P[t])
    toeye = np.array([0, 0, -1]) @ view             # world direction towards the camera
    n = np.where((n @ toeye)[:, None] < -0.05, -n, n)
    # sun from the upper left, in front, with a shadow map
    sun = np.array([-0.45, 0.95, -0.4]); sun /= np.linalg.norm(sun)
    sx = np.cross([0, 1, 0], sun); sx /= np.linalg.norm(sx)
    sm = np.stack([sx, np.cross(sun, sx), -sun])
    Q = P @ sm.T
    ql, qh = Q.reshape(-1, 3).min(0), Q.reshape(-1, 3).max(0)
    M = 700
    qk = M * 0.96 / max(qh[0] - ql[0], qh[1] - ql[1])
    q2 = np.stack([(Q[..., 0] - ql[0]) * qk + M * 0.02, (Q[..., 1] - ql[1]) * qk + M * 0.02, Q[..., 2]], -1)
    sz, _, _ = _raster(q2, M, None)
    w = pos @ sm.T
    lit = np.zeros(len(w))
    span = max(hi[0] - lo[0], hi[1] - lo[1])
    for ox, oy in ((0, 0), (3, 1), (-3, -1), (1, -3), (-1, 3), (5, 4), (-5, -4), (4, -5), (-4, 5)):
        ix = np.clip(((w[:, 0] - ql[0]) * qk + M * 0.02 + ox).astype(int), 0, M - 1)
        iy = np.clip(((w[:, 1] - ql[1]) * qk + M * 0.02 + oy).astype(int), 0, M - 1)
        lit += w[:, 2] < sz[iy, ix] + span * 0.018
    lit /= 9
    # corners in the shade: how far the pixel lies behind its surroundings
    z = np.where(on, zb, zb[on].max())
    ao = np.zeros((S, S))
    for r in (S // 90, S // 34):
        ao += np.clip((z - _blur(z, r)) / (span * 0.05), 0, 1)
    ao = 1 - 0.42 * np.clip(ao[on] / 1.3, 0, 1)
    diff = np.clip(n @ sun, 0, 1)
    sky = 0.5 + 0.5 * n[:, 1]
    alb = C[t]
    light = (0.50 + 0.22 * sky[:, None] * np.array([0.98, 1.0, 1.06])) * ao[:, None] + 0.50 * (diff * lit)[:, None] * np.array([1.06, 1.0, 0.90])
    h = sun + toeye; h /= np.linalg.norm(h)
    spec = np.clip(n @ h, 0, 1) ** 42 * G[t] * (0.25 + 0.75 * lit)
    rim = (1 - np.clip(n @ toeye, 0, 1)) ** 3 * 0.10
    col = np.clip(alb * light + spec[:, None] * 0.85 + rim[:, None] * alb, 0, 1)
    glows = G[t] >= GLOW
    col[glows] = np.clip(alb[glows] * (1.0 + 0.12 * diff[glows, None]), 0, 1)
    img = np.zeros((S, S, 4))
    img[on, :3], img[on, 3] = col, 1
    # inner lines where the depth jumps, then the outline round the whole dish
    zz = np.where(on, zb, np.nan)
    e = np.zeros((S, S), bool)
    d = max(1, over // 2)
    for ax in (0, 1):
        for s in (d, -d):
            with np.errstate(invalid="ignore"):
                e |= (np.roll(zz, s, ax) - zz) < -span * 0.045
    e &= on
    img[e, :3] *= 0.55
    solid = Image.fromarray((on * 255).astype(np.uint8))
    grow = max(3, int(S * 0.011)) * 2 + 1
    fat = np.asarray(solid.filter(ImageFilter.GaussianBlur(grow / 3)).point(lambda v: 255 if v > 22 else 0)) > 0
    ring = fat & ~on
    img[ring, :3], img[ring, 3] = rgb(outline), 1
    if glows.any():  # light spills over what stands beside it, and a little way into the air
        shine = np.zeros((S, S, 4))
        shine[on] = np.concatenate([col, np.ones((len(col), 1))], 1) * glows[:, None]
        for r in (S // 60, S // 30, S // 24):
            shine = np.stack([_blur(shine[..., i], r) for i in range(4)], -1)
        hue, far = shine[..., :3] / np.maximum(shine[..., 3:], 1e-6), np.clip(shine[..., 3:] * 1.7, 0, 1)
        edge = np.clip(np.minimum(np.arange(S), np.arange(S)[::-1]) / (S * 0.045), 0, 1)
        far = far * np.minimum(edge[:, None], edge[None, :])[..., None]  # it fades before the picture ends
        lit = on.copy()
        lit[on] = ~glows
        img[lit, :3] = 1 - (1 - img[lit, :3]) * (1 - hue[lit] * far[lit] * 0.45)
        img[ring, :3] = img[ring, :3] * (1 - far[ring] * 0.7) + hue[ring] * far[ring] * 0.6
        air = ~(on | ring)
        img[air, :3], img[air, 3:] = hue[air], far[air] * 0.8
    pic = Image.fromarray((img * 255).astype(np.uint8), "RGBA")
    # premultiply before shrinking so the transparent pixels don't darken the rim
    a = np.asarray(pic).astype(np.float32) / 255
    a[..., :3] *= a[..., 3:]
    ch = [np.asarray(Image.fromarray(a[..., i], "F").resize((size, size), Image.BOX)) for i in range(4)]
    al = np.maximum(ch[3], 1e-6)
    return Image.fromarray((np.clip(np.stack([ch[0] / al, ch[1] / al, ch[2] / al, ch[3]], -1), 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")


def hollow(clay, yaw=0, pitch=48, size=160):
    """The share of the picture in which the game shows a hole: it draws the front of a surface only, picture() both sides."""
    P = clay.arrays()[0]
    view = rot(0, -pitch, 0) @ rot(yaw)
    px = P @ view.T
    lo, hi = px[..., :2].min((0, 1)), px[..., :2].max((0, 1))
    px[..., :2] = (px[..., :2] - lo) * size / (hi - lo).max()
    front = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) @ (np.array([0, 0, -1]) @ view) > 0
    both, fronts = _raster(px, size, None)[0], _raster(px[front], size, None)[0]
    seen = np.isfinite(both)
    return (fronts[seen] - both[seen] > 0.015).mean()  # what lies closely behind hides the hole


def on_plate(clay):
    """The dish laid into the game's plate: its middle stands 4 mm above y = 0 and its rim rises, so what lies flat would be hidden under it. A bowl, or
    what else stands in the hollow, rises as a whole; what reaches the rim bends with it. What a dish has below y = 0 is hidden in the plate on purpose."""
    rise = lambda p: np.interp(np.hypot(p[..., 0], p[..., 2]), (0.1, 0.25, 0.265, 0.36), (0.006, 0.031, 0.037, 0.05))
    (p, n, col, gloss), laid = clay.arrays(), Clay()
    whole = (rise(p) - p[..., 1])[p[..., 1] > -0.001].max()
    if whole < 0.03:
        laid.p, laid.n, laid.c, laid.g = [p + (0, whole, 0)], [n], [col], [gloss]
        return laid
    for _ in range(40):  # large faces are halved until they bend like the small ones under and above them, or thin layers would come through each other
        i, b = np.arange(len(p)), p[:, [1, 2, 0]]
        off = np.abs(rise((p + b) / 2) - (rise(p) + rise(b)) / 2)
        k, fine = np.linalg.norm(p - b, axis=2).round(6).argmax(1), off.max(1) < 0.0015  # across the longest side: so all of them end up small. Rounded: of two alike it is the first on every computer
        laid.p.append(p[fine]), laid.n.append(n[fine]), laid.c.append(col[fine]), laid.g.append(gloss[fine])
        halves = []
        for a in (p, n):
            one, two, three = (a[i, (k + j) % 3][~fine] for j in range(3))
            mid = (one + two) / 2
            if a is n:  # as long as the others; between two that look opposite ways it is the first
                long = np.linalg.norm(mid, axis=1, keepdims=True)
                mid = np.where(long > 0.1, mid / np.maximum(long, 0.1), one)
            halves.append(np.concatenate([np.stack([one, mid, three], 1), np.stack([mid, two, three], 1)]))
        (p, n), col, gloss = halves, np.tile(col[~fine], (2, 1)), np.tile(gloss[~fine], 2)
    assert not len(p), "a face that cannot be bent to the plate"
    for p in laid.p:
        p[..., 1] += rise(p)
    return laid


# ---------------------------------------------------------------- the Unity mesh
class Palette:
    """One little texture for every dish: each colour used is one texel."""
    levels = 31  # 5 bits a channel: shades nobody can tell apart share a texel. A set with wide soft gradients asks for 255
    width = 64  # texels: room for 4096 colours

    def __init__(self):
        self.w, self.idx = self.width, {}

    def uv(self, c):
        k = tuple(int(round(v * self.levels)) for v in np.clip(c, 0, 1))
        i = self.idx.setdefault(k, len(self.idx))
        assert i < self.w * self.w, "too many colours for the palette texture"
        return ((i % self.w) + 0.5) / self.w, ((i // self.w) + 0.5) / self.w

    def image(self):
        from PIL import Image
        out = bytearray(b"\x80\x80\x80\xff" * (self.w * self.w))
        for k, i in self.idx.items():
            out[i * 4:i * 4 + 3] = bytes(int(v * 255 / self.levels + 0.5) for v in k)
        return Image.frombytes("RGBA", (self.w, self.w), bytes(out)).transpose(Image.FLIP_TOP_BOTTOM)  # v runs upwards


def mesh_tree(clay, palette, template, name):
    """A Mesh typetree (position, normal, uv0) shaped like `template`, any static mesh of the same Unity version."""
    import copy
    P, N, C, _ = clay.arrays()
    assert (np.linalg.norm(N, axis=2) > 0.5).all(), f"{name}: corners without a normal are drawn white"
    seen, verts, idx, part = {}, [], [], []  # part: where the indices of a second material begin
    painted = isinstance(clay, Painted)
    glow = clay.shining() & (not painted)  # what is painted wears its one picture
    uvs = clay.uvs() if painted else [[palette.uv(c)] * 3 for c in C]
    for i in np.argsort(glow, kind="stable"):  # what glows comes last
        if glow[i] and not part:
            part = [len(idx)]
        for j in range(3):
            v = (*np.round(P[i, j] * 4096) / 4096, *np.round(N[i, j] * 128) / 128, *uvs[i][j])  # powers of two: the bundle packs 15 % smaller
            if v not in seen:
                seen[v] = len(verts)
                verts.append(v)
            idx.append(seen[v])
    assert len(verts) < 65535, f"{name}: {len(verts)} vertices need 32-bit indices"
    lo, hi = clay.bounds()
    aabb = {"m_Center": dict(zip("xyz", map(float, (lo + hi) / 2))), "m_Extent": dict(zip("xyz", map(float, (hi - lo) / 2)))}
    t = copy.deepcopy(template)
    chan = [{"stream": 0, "offset": 0, "format": 0, "dimension": 0} for _ in t["m_VertexData"]["m_Channels"]]
    for k, off, dim in ((0, 0, 3), (1, 12, 3), (3, 24, 2)):  # 2017.4: 0 position, 1 normal, 2 colour, 3 uv0
        chan[k].update(offset=off, dimension=dim)
    ends = [0, *(n for n in part if n), len(idx)]
    t.update(m_Name=name, m_IndexFormat=0, m_IndexBuffer=struct.pack(f"<{len(idx)}H", *idx), m_LocalAABB=aabb, m_MeshCompression=0,
             m_SubMeshes=[{**t["m_SubMeshes"][0], "firstByte": 2 * a, "indexCount": b - a, "topology": 0, "baseVertex": 0,
                           "firstVertex": min(idx[a:b]), "vertexCount": max(idx[a:b]) + 1 - min(idx[a:b]), "localAABB": aabb} for a, b in zip(ends, ends[1:])])
    t["m_VertexData"] = {**t["m_VertexData"], "m_CurrentChannels": 0b1011, "m_VertexCount": len(verts), "m_Channels": chan,
                         "m_DataSize": b"".join(struct.pack("<8f", *v) for v in verts)}
    return t
