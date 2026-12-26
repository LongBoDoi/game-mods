"""What every level of the OC2DIYLevel pack looks like, read from the pack as it is installed now: the levels to learn from.
  study_levels.py OUT.tsv          all levels, one line each, into a file; prints what is usual for each size of menu, and
                                   which levels are not in known-levels.txt, so that nobody has drawn lessons from them yet
  study_levels.py SCENE [SCENE..]  single levels: map, crates, menu, numbers of the round (a part of the scene's name is enough)
  study_levels.py --check          test the geometry without the pack
Start it with scripts/py, which runs it at low priority. Our own sets are left out. Tiles are 1.2 m, x to the right, z up.
Distances are steps between the floor tiles in front of the stations, as the level stands at the start (moving floors don't move)."""
import collections
import glob
import json
import math
import os
import statistics
import sys

sys.dont_write_bytecode = True
LEVELS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../../Overcooked2/CustomLevels")
sys.path.insert(0, LEVELS)
KNOWN = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../references/known-levels.txt")
OURS, T, N4 = {"orbitgalley", "floatingmarket", "deepsea", "lastfrontier"}, 1.2, ((1, 0), (-1, 0), (0, 1), (0, -1))

# a station's kind and letter by the start of its asset's name; the first that fits counts
KINDS = [("bin", "bin", "T"), ("mixerbowl", None, ""), ("mixer", "mixer", "M"), ("oven", "oven", "O"), ("fryingstation", "fryer", "F"),
         ("workstation_blender", "blender", "L"), ("workstation_barbeque", "barbecue", "W"), ("workstation_campfire", "campfire", "A"),
         ("cookingstation", "hob", "J"), ("cooker", "hob", "J"), ("servingstation", "pass", "X"), ("sink", "sink", "S"),
         ("platereturn", "plate return", "R"), ("workstation_glass_return", "glass return", "Z"), ("workstation_mug_return", "mug return", "Z"),
         ("dlc08_workstation_tray_return", "tray return", "Z"), ("choppingcounter", "board", "B"), ("countercorner", "corner", "K"),
         ("counter", "counter", "C"), ("conveyorstation", "belt", "="), ("dlc08_drink", "drinks", "D"), ("dlc11_drink", "drinks", "D"),
         ("dlc08_condiment", "drinks", "D"), ("dlc11_condiment", "drinks", "D")]
HOB = {"potso": ("pot", "H"), "frypan": ("pan", "P"), "steamer": ("steamer", "G"), "utensil_griddlepan": ("griddle", "Y")}
PILES = ("cleanplatestack", "cleanglassstack", "cleanmugstack", "dlc08_cleantraystack")
COOKERS = ("hob", "oven", "mixer", "fryer", "blender", "barbecue", "campfire")
COLUMNS = ("set scene name dishes own foods crates floor rooms size passes cookers boards sinks belts teleporters switches people moving props "
           "objects one_wide crate_board cooker_pass orders order_life every round stars1 stars4").split()


def qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz)


def turn(q, v):
    return qmul(qmul(q, (*v, 0.0)), (-q[0], -q[1], -q[2], q[3]))[:3]


def tile(p):
    return round(p[0] / T), round(p[2] / T)


def objects(path):
    """The serialized files of a bundle, without the resource streams."""
    import UnityPy
    return [f for b in UnityPy.load(path).files.values() for f in getattr(b, "files", {}).values() if hasattr(f, "objects")]


class Names:
    """Asset names by (bundle's inner name, path ID): the common bundles from so_index.json, a set's own from its info bundle."""
    def __init__(self):
        with open(os.path.join(LEVELS, "so_index.json"), encoding="utf-8") as fh:
            self.of = {cab: {int(k): v["name"] for k, v in c["mb"].items()} for cab, c in json.load(fh).items()}

    def get(self, sf, p):
        if not p or not p["m_PathID"]:
            return ""
        cab = (sf.externals[p["m_FileID"] - 1].path.rsplit("/", 1)[-1] if p["m_FileID"] else sf.name).lower()
        return self.of.get(cab, {}).get(p["m_PathID"]) or f"?{p['m_PathID']}"


def read_info(folder, names):
    """{scene in small letters: its LevelInfo with names instead of pointers}"""
    out = {}
    for path in glob.glob(os.path.join(glob.escape(folder), "info*")):
        for sf in objects(path):
            data = {i: o.read_typetree() for i, o in sf.objects.items() if o.type.name == "MonoBehaviour"}
            names.of[sf.name.lower()] = {i: t.get("m_Name", "") for i, t in data.items()}
            for t in data.values():
                if "sceneName" in t and "recipes" in t:
                    out[t["sceneName"].lower()] = dict(
                        name=t.get("levelNameZH") or t.get("levelName") or "", orders=(t["minOrderCount"], t["maxOrderCount"]),
                        dishes=[(names.get(sf, p), p["m_FileID"] == 0) for p in t["recipes"] if p["m_PathID"]],
                        rounds=[data.get(t.get(f"config_{n}p", {}).get("m_PathID"), {}) for n in (1, 2, 3, 4)])
    return out


def read_scene(path, names):
    """(things, floor boxes, counts): every active stub as (asset name, position, rotation, fields), every solid box as (centre, rotation, half size)."""
    things, boxes, count = [], [], collections.Counter()
    for sf in objects(path):
        kind = {i: o.type.name for i, o in sf.objects.items()}
        if "GameObject" not in kind.values():
            continue
        tree = {i: o.read_typetree() for i, o in sf.objects.items() if kind[i] in ("GameObject", "Transform", "RectTransform", "MonoBehaviour", "BoxCollider")}
        world, on = {}, {}

        def place(t):
            if t not in world:
                d = tree[t]
                p, q, s = (tuple(d[k][c] for c in w) for k, w in (("m_LocalPosition", "xyz"), ("m_LocalRotation", "xyzw"), ("m_LocalScale", "xyz")))
                up = d["m_Father"]["m_PathID"]
                on[t] = bool(tree[d["m_GameObject"]["m_PathID"]]["m_IsActive"])
                if up in tree:
                    pp, pq, ps = place(up)
                    p = tuple(a + b for a, b in zip(pp, turn(pq, [a * b for a, b in zip(p, ps)])))
                    q, s, on[t] = qmul(pq, q), tuple(a * b for a, b in zip(s, ps)), on[t] and on[up]
                world[t] = p, q, s
            return world[t]

        for i, g in tree.items():
            if kind[i] != "GameObject":
                continue
            parts = [c["component"]["m_PathID"] for c in g["m_Component"]]
            t = next((c for c in parts if kind.get(c) == "Transform"), None)
            if t is None:
                continue
            p, q, s = place(t)
            if not on[t]:
                continue
            for c in parts:
                k = kind.get(c, "")
                if k == "MonoBehaviour" and "pseudoPrefabSO" in tree[c]:
                    f = tree[c]
                    things.append((names.get(sf, f["pseudoPrefabSO"]), p, q, dict(f, food=names.get(sf, f.get("spawnerItemPrefabSO")))))
                elif k == "BoxCollider" and not tree[c]["m_IsTrigger"] and g["m_Layer"] in (0, 9, 30) and "KillPlane" not in g["m_Name"]:
                    b = tree[c]
                    mid = turn(q, [b["m_Center"][a] * s[n] for n, a in enumerate("xyz")])
                    boxes.append((tuple(a + b for a, b in zip(p, mid)), q, [abs(b["m_Size"][a] * s[n]) / 2 for n, a in enumerate("xyz")]))
                elif k in ("Animator", "ParticleSystem"):
                    count["moving"] += 1
                elif "Renderer" in k:
                    count["objects"] += 1
    return things, boxes, count


class Kitchen:
    def __init__(self, things, boxes):
        self.kind, self.letter, self.food, self.front, self.spawn = {}, {}, {}, {}, {}
        self.count, self.boxes, self.props = collections.Counter(), boxes, 0
        tools = []
        for name, p, q, f in things:
            low, at = name.lower(), tile(p)
            if "playerID" in f:
                self.spawn[f["playerID"] + 1] = at
            elif not -0.7 < p[1] < 3:
                self.props += 1
            elif f["food"] and not low.startswith("dlc"):
                self.put([at], "crate", "#")
                self.food[at] = f["food"]
            elif "teleportal" in low:
                self.count["teleporter"] += 1
                self.letter[at] = "@"
            elif "switch" in low or low.startswith("controlterminal"):
                self.count["switch"] += 1
            elif low.startswith(PILES) or low.startswith(tuple(HOB)):
                tools.append((low, at))
            elif "npc" in low:
                self.count["people"] += 1
            else:
                k = next((k for k in KINDS if low.startswith(k[0])), None)
                if k and k[1]:
                    wide = [tile([a + b for a, b in zip(p, turn(q, (x, 0, 0)))]) for x in ((-0.6, 0.6) if k[1] in ("pass", "sink") else (0,))]
                    self.put(wide, k[1], k[2])
                    if k[1] == "pass" and "noblock" not in low:
                        d = turn(q, (0, 0, -1))
                        self.front.update({c: (round(d[0]), round(d[2])) for c in wide})
                    if k[1] == "belt":
                        d = turn(q, (-1, 0, 0))
                        self.letter[at] = {(1, 0): ">", (-1, 0): "<", (0, 1): "^", (0, -1): "v"}.get((round(d[0]), round(d[2])), "=")
                elif not k:
                    self.props += 1
        for low, at in tools:
            if low.startswith(PILES):
                self.letter[at] = "Q"
            else:
                what, ch = next(v for k, v in HOB.items() if low.startswith(k))
                self.count[what] += 1
                if self.kind.get(at) == "hob":
                    self.letter[at] = ch
        near = [c for c in (*self.kind, *self.spawn.values()) if max(map(abs, c)) < 60]  # floor farther out than one tile past them is scenery
        self.box = [(min(c[a] for c in near) - 1, max(c[a] for c in near) + 1) for a in (0, 1)] if near else [(0, 0)] * 2
        self.rooms, seen = [], set()
        for s in self.spawn.values():
            if s not in seen:
                room = self.flood(s)
                seen |= room
                if room:
                    self.rooms.append(room)
        self.floor = seen

    def put(self, cells, kind, letter):
        self.count[kind] += 1
        for c in cells:
            self.kind[c], self.letter[c] = kind, letter

    def solid(self, c):
        """'floor', 'wall' or None: what the boxes put on this tile."""
        found = None
        for mid, q, half in self.boxes:
            d = turn((-q[0], -q[1], -q[2], q[3]), (c[0] * T - mid[0], 0, c[1] * T - mid[2]))
            if abs(d[0]) <= half[0] + 0.01 and abs(d[2]) <= half[2] + 0.01:
                top = mid[1] + half[1]
                if -0.5 < top < 0.5:
                    found = "floor"
                elif top >= 0.5 and half[1] > 0.3 and mid[1] - half[1] < 1:
                    return "wall"
        return found

    def flood(self, start):
        seen, todo = set(), [start]
        while todo:
            c = todo.pop()
            if c not in seen and c not in self.kind and all(a <= v <= b for v, (a, b) in zip(c, self.box)) and self.solid(c) == "floor":
                seen.add(c)
                todo += [(c[0] + a, c[1] + b) for a, b in N4]
        return seen

    def reach(self, c):
        return [q for q in ((c[0] + a, c[1] + b) for a, b in ([self.front[c]] if c in self.front else N4)) if q in self.floor]

    def steps(self, sources, targets):
        """Median steps from a source to the nearest target."""
        dist = {q: 0 for c in targets for q in self.reach(c)}
        todo = collections.deque(dist)
        while todo:
            c = todo.popleft()
            for a, b in N4:
                q = (c[0] + a, c[1] + b)
                if q in self.floor and q not in dist:
                    dist[q] = dist[c] + 1
                    todo.append(q)
        far = [min(d) for d in ([dist[q] for q in self.reach(c) if q in dist] for c in sources) if d]
        return statistics.median_low(far) if far else ""

    def cells(self, *kinds):
        return [c for c, k in self.kind.items() if k in kinds]

    def one_wide(self):
        """Percent of the floor where only one chef fits."""
        def run(c, a, b):
            n = 0
            while (c[0] + a * (n + 1), c[1] + b * (n + 1)) in self.floor:
                n += 1
            return n
        return round(100 * sum(min(run(c, 1, 0) + run(c, -1, 0), run(c, 0, 1) + run(c, 0, -1)) == 0 for c in self.floor) / len(self.floor)) if self.floor else ""

    def map(self):
        cells = set(self.kind) | self.floor | set(self.spawn.values()) | set(self.letter)
        cells = {c for c in cells if max(map(abs, c)) < 60}
        spawn = {c: str(n) for n, c in self.spawn.items()}
        foods = {f: chr(97 + i) if i < 26 else chr(0x3b1 + i - 26) if i < 50 else "#" for i, f in enumerate(sorted(set(self.food.values())))}
        xs, zs = [c[0] for c in cells], [c[1] for c in cells]
        rows = ["".join(spawn.get((x, z)) or foods.get(self.food.get((x, z))) or self.letter.get((x, z)) or ("." if (x, z) in self.floor else " ")
                        for x in range(min(xs), max(xs) + 1)).rstrip() for z in range(max(zs), min(zs) - 1, -1)] if cells else []
        return "\n".join(rows), foods


def line(folder, scene, info, things, boxes, count):
    k, i = Kitchen(things, boxes), info or dict(name="(not in the menu)", orders=("", ""), dishes=[], rounds=[{}] * 4)
    c, box = k.count, [q for q in k.kind if max(map(abs, q)) < 60]
    size = "x".join(str(max(q[a] for q in box) - min(q[a] for q in box) + 1) for a in (0, 1)) if box else ""
    r = i["rounds"]
    each = lambda key: "/".join(str(round(x[key])) if key in x else "?" for x in r)
    v = [os.path.basename(folder), scene, i["name"], len(i["dishes"]), sum(own for _, own in i["dishes"]), len(set(k.food.values())), c["crate"], len(k.floor) or "?", len(k.rooms) or "?", size,
         c["pass"], " ".join(f"{n}{c[w]}" for w, n in (("pot", "H"), ("pan", "P"), ("steamer", "G"), ("griddle", "Y"), ("fryer", "F"), ("mixer", "M"), ("oven", "O"), ("blender", "L"), ("barbecue", "W"), ("campfire", "A")) if c[w]),
         c["board"], c["sink"], c["belt"], c["teleporter"], c["switch"], c["people"], count["moving"], k.props, count["objects"], k.one_wide(),
         k.steps(list(k.food), k.cells("board")), k.steps(k.cells(*COOKERS), k.cells("pass")), "-".join(map(str, i["orders"])),
         each("orderLifeTime"), each("timeBetweenOrders"), each("roundTime"), r[0].get("m_FourStarScore", "?"), r[3].get("m_FourStarScore", "?")]
    return k, dict(zip(COLUMNS, v))


def summary(rows):
    """The usual numbers for each size of menu, over all levels."""
    num = lambda v: float(v) if str(v).replace(".", "", 1).isdigit() else None
    mid = lambda v: f"{statistics.median(v):g}" if v else "-"
    print("medians     levels  " + "  ".join(("own", "foods", "crates", "floor", "passes", "floor/pass", "boards", "one_wide%", "crate_board", "cooker_pass", "one room", "no sink", "every 1/2/3/4p", "round", "life", "open", "1p/4p stars")))
    for low, high in ((0, 9), (10, 19), (20, 39), (40, 59), (60, 9999)):
        g = [r for r in rows if low <= r["dishes"] <= high]
        if not g:
            continue
        col = lambda key: mid([num(r[key]) for r in g if num(r[key]) is not None])
        part = lambda key, n: mid([num(r[key].split("/")[n]) for r in g if (num(r[key].split("/")[n]) or 0) > 1])
        stars = [r["stars1"] / r["stars4"] for r in g if num(r["stars1"]) and num(r["stars4"]) and r["stars1"] < r["stars4"]]
        print(f"{low}-{high if high < 9999 else ''} dishes".ljust(12), str(len(g)).rjust(6), "", "  ".join((
            col("own"), col("foods"), col("crates"), col("floor"), col("passes"), mid([r["floor"] / r["passes"] for r in g if num(r["floor"]) and r["passes"]]), col("boards"), col("one_wide"),
            col("crate_board"), col("cooker_pass"), f"{sum(r['rooms'] == 1 for r in g)}", f"{sum(not r['sinks'] for r in g)}", "/".join(part("every", n) for n in range(4)), part("round", 1),
            part("order_life", 1), mid([num(r["orders"].split("-")[-1]) for r in g if num(r["orders"].split("-")[-1])]), mid([round(x, 2) for x in stars]))))


def check():
    e = math.sqrt(0.5)
    assert [round(a, 3) for a in turn((0, e, 0, e), (1, 0, 0))] == [0, 0, -1]
    box = [((0, -0.5, 0), (0, e, 0, e), (3.0, 0.5, 1.8))]  # turned by 90 degrees: 3 tiles wide, 5 deep, of which the row with the crate and the row with the board count
    k = Kitchen([("PlayerSO", (0, 0, 0), (0, 0, 0, 1), {"playerID": 0, "food": ""}), ("Dispenser01SO", (0, 0, 2.4), (0, 0, 0, 1), {"food": "EggSO"}),
                 ("ChoppingCounterSO", (0, 0, -2.4), (0, 0, 0, 1), {"food": ""})], box)
    assert (len(k.floor), k.steps(list(k.food), k.cells("board"))) == (13, 2), (len(k.floor), k.steps(list(k.food), k.cells("board")))
    assert k.map()[0] == ".a.\n...\n.1.\n...\n.B.", k.map()[0]
    print("OK")


def main(args):
    from build_level import L
    if not L:
        sys.exit(1)
    out = args[0] if args and args[0].endswith(".tsv") else None
    names, rows = Names(), []
    for folder in sorted(glob.glob(os.path.join(glob.escape(L), "*", ""))):
        folder = os.path.normpath(folder)
        if os.path.basename(folder) in OURS:
            continue
        scenes = [f for f in sorted(os.listdir(folder)) if not f.startswith("info") and is_bundle(os.path.join(folder, f))]
        scenes = [f for f in scenes if out or any(w.lower() in f.lower() for w in args)]
        infos = read_info(folder, names) if scenes else {}
        for scene in scenes:
            info = infos.get(scene.lower())
            try:
                k, row = line(folder, scene, info, *read_scene(os.path.join(folder, scene), names))
            except Exception as e:  # one odd level must not hide the others
                print(f"CANNOT READ {os.path.basename(folder)}/{scene}: {e!r}")
                continue
            rows.append(row)
            if not out:
                show(k, row, info)
    if not rows:
        sys.exit("no level found" if out else "no level with that name")
    if not out:
        return
    with open(out, "w", encoding="utf-8", newline="\n") as fh:
        for r in [dict(zip(COLUMNS, COLUMNS))] + rows:
            fh.write("\t".join(" ".join(str(r[c]).split()) for c in COLUMNS) + "\n")
    print(f"{len(rows)} levels in {len({r['set'] for r in rows})} sets -> {out}\n")
    summary(rows)
    with open(KNOWN, encoding="utf-8") as fh:
        known = set(fh.read().split("\n"))
    new = [n for n in (f"{r['set']}/{r['scene']}" for r in rows) if n not in known]  # a set's folder carries its version: an updated set is new again
    print(f"\nnew since the lessons in pack-levels.md ({len(new)}): " + (", ".join(new) or "none"))


def is_bundle(path):
    if not os.path.isfile(path):
        return False
    with open(path, "rb") as fh:
        return fh.read(7) == b"UnityFS"


def show(k, row, info):
    text, foods = k.map()
    print(f"\n== {row['set']} / {row['scene']}\n" + "  ".join(f"{c}={row[c]}" for c in COLUMNS[2:]) + "\n\n" + text)
    print("\ncrates: " + ", ".join(f"{ch} {f} x{list(k.food.values()).count(f)}" for f, ch in foods.items()))
    print("letters: . floor, 1-4 chefs, C counter, K corner, B board, H pot, P pan, G steamer, Y griddle, J empty hob, F fryer, M mixer, O oven, L blender, W barbecue, A campfire, "
          "X pass, R plate return, Z glass, mug or tray return, Q clean dishes, S sink, T bin, D drinks, @ teleporter, > < ^ v belts")
    if info:
        print("dishes (* = the set's own): " + ", ".join(n + "*" * own for n, own in info["dishes"]))


if __name__ == "__main__":
    if sys.argv[1:] == ["--check"]:
        check()
    elif len(sys.argv) < 2 or sys.argv[1].startswith("-"):
        print(__doc__)
    else:
        main(sys.argv[1:])
