"""An AnimationClip and an AnimatorController for scenery that travels: the Animator's own object follows a route, turned the way
it goes. Both are edited typetrees of common01's simplest looping pair, "Raft_Scrolling_BG" (CLIP, CONTROLLER).
A closed route (first point = last point) runs round for ever; an open one jumps back to its start."""
import copy
import math
import struct

CLIP, CONTROLLER = 7527761099763913227, -2491320503936994986  # path IDs in common01
FLT_MAX = -3.4028234663852886e38


def smooth(points, step=0.5):
    """Points every `step` metres on a Catmull-Rom curve through the route (closed when first == last)."""
    closed = points[0] == points[-1]
    p = [tuple(map(float, q)) for q in points]
    ext = [p[-2]] + p + [p[1]] if closed else [tuple(2*a - b for a, b in zip(p[0], p[1]))] + p + [tuple(2*a - b for a, b in zip(p[-1], p[-2]))]
    fine = []
    for i in range(1, len(ext) - 2):
        a, b, c, d = ext[i-1:i+3]
        n = max(2, int(math.dist(b, c) / 0.1))
        fine += [tuple(0.5*(2*b[k] + (c[k]-a[k])*t + (2*a[k]-5*b[k]+4*c[k]-d[k])*t*t + (3*b[k]-a[k]-3*c[k]+d[k])*t**3) for k in range(3)) for t in (j/n for j in range(n))]
    fine.append(p[-1])
    out, run = [fine[0]], 0.0
    for a, b in zip(fine, fine[1:]):
        run += math.dist(a, b)
        if run >= step:
            out.append(b); run = 0.0
    if math.dist(out[-1], fine[-1]) > 1e-6:
        out.append(fine[-1])
    return out


def stream(keys):
    """keys: [(time, [value per curve])] -> StreamedClip words, linear between keys."""
    n, b = len(keys[0][1]), b""

    def frame(t, rows):
        return struct.pack("<fi", t, len(rows)) + b"".join(struct.pack("<iffff", *r) for r in rows)
    b += frame(FLT_MAX, [(i, 0, 0, 0, keys[0][1][i]) for i in range(n)])
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        b += frame(t0, [(i, 0, 0, (v1[i] - v0[i]) / (t1 - t0), v0[i]) for i in range(n)])
    b += frame(keys[-1][0], [(i, 0, 0, 0, keys[-1][1][i]) for i in range(n)]) + struct.pack("<fi", math.inf, 0)
    return list(struct.unpack("<%dI" % (len(b) // 4), b))


def path_clip(template, name, points, seconds, yaw0=0.0, step=0.5, lean=False):
    """yaw0: turn of the model so that its bow points along +z (180 for lvgen.market's boats, whose bow is at -z).
    lean: a model whose front is at -z also looks up and down along its way, so that the parts of a long animal don't part like steps."""
    pts = smooth(points, step)
    run = [0.0]
    for a, b in zip(pts, pts[1:]):
        run.append(run[-1] + math.dist(a, b))
    head = [math.degrees(math.atan2(b[0] - a[0], b[2] - a[2])) for a, b in zip(pts, pts[1:])]
    head.append(math.degrees(math.atan2(pts[1][0] - pts[0][0], pts[1][2] - pts[0][2])) if points[0] == points[-1] else head[-1])
    yaw = [head[0]]
    for h in head[1:]:                                           # unwrapped, or the boat would spin round at +-180
        yaw.append(yaw[-1] + (h - yaw[-1] + 180) % 360 - 180)
    rise = [math.degrees(math.atan2(b[1] - a[1], math.hypot(b[0] - a[0], b[2] - a[2]))) if lean else 0.0 for a, b in zip(pts, pts[1:])]
    rise.append(rise[0] if points[0] == points[-1] else rise[-1])
    return clip(template, name, [(seconds * r / run[-1], [*p, up, y + yaw0, 0.0]) for r, p, y, up in zip(run, pts, yaw, rise)], seconds)


def swing(at, move=(0, 0, 0), turn=(0, 0, 0), rest=(0, 0, 0), late=0.0, n=24):
    """What clip() is told for something that goes to and fro, like kelp or a tail: at, how far it moves and turns (degrees: pitch, yaw, roll) to each
    side of where it rests. late: by which part of the round the turning follows the moving."""
    s = [math.sin(math.tau * i / n) for i in range(n)], [math.sin(math.tau * (i / n - late)) for i in range(n)]
    return [[*(a + m * u for a, m in zip(at, move)), *(r + q * v for r, q in zip(rest, turn))] for u, v in zip(*s)]


def spin(at):
    """The same for something that turns round and round."""
    return [[*at, 0.0, 15.0 * i, 0.0] for i in range(24)]


def closing(keys):
    """The key that follows the last one: the first again, after a whole turn if they went round."""
    a, b = keys[0], keys[-1]
    return [*a[:3], *(p + 360 * round((q - p) / 360) for p, q in zip(a[3:], b[3:]))]


def clip(template, name, keys, seconds):
    """keys: [(time, [x, y, z, pitch, yaw, roll])], the first and the last alike if nothing shall jump."""
    t = copy.deepcopy(template)
    m = t["m_MuscleClip"]
    c = m["m_Clip"]["data"]
    c["m_StreamedClip"] = {"data": stream(keys), "curveCount": 6}
    c["m_DenseClip"]["m_FrameCount"] = round(60 * seconds) + 2
    m["m_StopTime"], m["m_LoopTime"] = float(seconds), True
    m["m_ValueArrayDelta"] = [{"m_Start": a, "m_Stop": b} for a, b in zip(keys[0][1], keys[-1][1])]
    one = t["m_ClipBindingConstant"]["genericBindings"][0]
    t["m_ClipBindingConstant"]["genericBindings"] = [dict(one, path=0, attribute=1, customType=0), dict(one, path=0, attribute=4, customType=4)]
    t["m_Name"], t["m_MuscleClipSize"] = name, 2544 + 4 * len(c["m_StreamedClip"]["data"]) + 8 * 6
    return t


def controller(template, name, clip, speed=1.0, offset=0.0):
    """offset 0..1: where on the route it starts (several boats, one clip)."""
    t = copy.deepcopy(template)
    t["m_Name"], t["m_AnimationClips"] = name, [clip]
    s = t["m_Controller"]["m_StateMachineArray"][0]["data"]["m_StateConstantArray"][0]["data"]
    s["m_Speed"], s["m_CycleOffset"] = float(speed), float(offset)
    return t
