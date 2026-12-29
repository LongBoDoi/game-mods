"""Generate the set "Markets of Vietnam" (OC2DIYLevel): big kitchens with a market round them and about 100 dishes each, most of them
our own (recipe, model and ticket picture). Each dish has all it needs in one of its kitchen's six zones (ZONES of the level), and can be cooked in the others too.

A level is a module in lvgen/levels with its menu, its scenery and its sound, and a folder of the same name in ../levels: layout.txt (the kitchen), picture.png
(for the menu), names.json and map.html (kitchen_map.py). Uses build_level.py for the layout file and its reach check, and from lvgen: dishes/menu.py (compares foods, counts
stars), looks.py, food.py and inside.py beside it (how the dishes look, on a plate and while they cook), own.py (puts all of that into the info bundle).
Output: ../sets/floatingmarket/{info_floatingmarket, a scene per level}, beside FoodInside.dll: the little plugin that
shows the dishes inside the utensils. (The folder keeps the name of the first level: that is how players' games know the set.)
  python build_market.py            build, then re-open the bundles and check them
  python build_market.py --check    only check the layouts, the menus and the models inside the utensils, and print the numbers
  python build_market.py --dll      compile FoodInside.cs, after a change to it
Python with UnityPy 1.25, Pillow and numpy; on Windows run it with -X utf8 (setup: .claude/skills/oc2-custom-level/SKILL.md).
"""
import collections
import functools
import hashlib
import os
import subprocess
import sys
import uuid
from concurrent.futures import ProcessPoolExecutor

import UnityPy

import build_level as bl
import lvgen.own
from lvgen import clay, motion
from lvgen.dishes import food, inside, looks, menu
from lvgen.levels import floating, highland, trainstreet
from lvgen.deps import bundles_for, scene_roots
from lvgen.engine import Bundle, _ptrs
from lvgen.info import build_info, sound_roots
from lvgen.own import C01, C02, PLATES, STEPS, label, local, pid_of
from lvgen.scene import Stage, rebuild_preload, relink

LEVELS = (floating, highland, trainstreet)
SET, VERSION, NAME, NAME_ZH = "floatingmarket", "1.4.2", "Markets of Vietnam", "越南市集"
CAB = "CAB-" + hashlib.md5(b"floatingmarket-info-v1").hexdigest()
OWN = "cab-5532a29ff4f336d166080004ecfe83a7"  # the template scene's info bundle: relink() turns this name into our CAB
OUT, TEMPLATES = os.path.join(bl.ROOT, "sets", SET), bl.L + "test_level/info_test_level"
T = bl.T
PLATES_AT_START, GLASSES_AT_START = 9, 5  # on each of the piles. The middle of 6 glasses is above the counter's box: the game then takes the counter for empty
DISH, DRINK = 1.3, 2.25  # our models are drawn smaller than the game's plate and glass
LAID = False  # lay the dishes into the plate (clay.on_plate): build_deepsea.py does, the Markets' are released without it

# ---- what lies on a plate until the dish is whole: where its parts lie
SPOTS = {1: [(0, 0)], 2: [(-0.13, 0), (0.13, 0)], 3: [(-0.13, 0.09), (0.13, 0.09), (0, -0.13)]}


def ticket(make):
    c = make()
    assert max(clay.hollow(c), clay.hollow(c, 180)) < 0.1, f"{make.__name__} is inside out: the game draws only the front of a surface"
    return clay.picture(c)


def layout(lv):
    return bl.load_layout(os.path.join(bl.ROOT, lv.LAYOUT))


@functools.lru_cache(None)
def so_names():
    """{(cab, path ID): name} of the pack's objects that stand for the ingredients."""
    files = [next(iter(next(iter(UnityPy.load(bl.L + "../" + n).files.values())).files.items())) for n in ("common01", "common02", "common03")]
    by_cab = {cab.lower(): f.objects for cab, f in files}
    return {(cab, pid): by_cab[cab][pid].read_typetree()["m_Name"] for lv in LEVELS for cab, pid in lv.INGREDIENTS.values()}


def inside_name(lv, f, turn=""):
    """The model that FoodInside.cs shows in a utensil: the step, then the names of the objects that stand for what is in it."""
    parts = (f[1] if f[0] == "bake" else f)[1:]  # a bowl in the oven still holds what was mixed in it
    k = f[0], inside.contents(f)
    first = next(inside.states(other)[k][1] for other in LEVELS if k in inside.states(other))
    where = "" if first is inside.states(lv)[k][1] else lv.KEY + "/"  # an earlier level makes another dish of the same food; the plugin reads what follows the last /
    return f"inside/{where}{f[0]}/" + "+".join(sorted(so_names()[lv.INGREDIENTS[p]] if isinstance(p, str) else label(p) for p in parts)) + turn


@functools.lru_cache(None)
def scenery(lv):
    """The level's scenery as it stands in the game: {mesh name: shape}."""
    before, clay.LOD, food.SHELL = (clay.LOD, food.SHELL), 1, False
    shapes = {name: make() for name, make in lv.SCENERY.items()}
    clay.LOD, food.SHELL = before
    return shapes


def ways(lv):
    """What travels: (name of the way, its points, seconds for one round, the meshes on it, evenly spread; None leaves a gap). The level's main way first, then any others it has."""
    return [(lv.ROUTE, lv.ROUND, lv.ROUND_SECONDS, lv.TRAFFIC), *getattr(lv, "SWIM", ())]


def own(adder):
    """The dishes of all levels with their models and ticket pictures, and the meshes of the scenery, for the info bundle. What two
    levels share is made once. Returns the names of what the scenes use."""
    used, dishes = [], {name: getattr(lv.LOOKS, name) for lv in LEVELS for name in lv.OURS}
    with ProcessPoolExecutor() as ex:
        for name, img in zip(dishes, ex.map(ticket, dishes.values())):
            adder.icon("icon/" + name, img)
    clay.LOD, food.SHELL = 1, False  # from here on models: small on screen, and drinks stand in the game's own glass
    palette = clay.Palette()
    plated = {name for lv in LEVELS for name, f in lv.OURS.items() if LAID and f[0] != "blend"}
    for name, make in dishes.items():
        adder.mesh("dish/" + name, clay.on_plate(make()) if name in plated else make(), palette)
    for part, make in looks.PIECES.items():
        if not part.startswith("raw("):  # these are only for the pan, below
            adder.mesh("piece/" + part, make(), palette)

    def shown(model, shape):
        """A model of one mesh that a utensil shows."""
        adder.mesh(model, shape, palette)
        adder.model(model, (model, 0, 0, 0, 0))
        used.append(model)

    common = list(list(UnityPy.load(bl.L + "../common01").files.values())[0].files.values())[0].objects
    clip, ctrl = common[motion.CLIP], common[motion.CONTROLLER]
    for lv in LEVELS:
        for name, shape in scenery(lv).items():
            adder.mesh("scenery/" + name, shape, palette)
            used.append(f"scenery/{name}/mesh")
            if isinstance(shape, clay.Painted):
                painting = shape.paint()
                adder.texture(f"scenery/{name}/paint/tex", painting)
                adder.material(f"scenery/{name}/paint", f"scenery/{name}/paint/tex", "light" if painting.mode == "RGBA" else "clay")
                used.append(f"scenery/{name}/paint")
        for state in sorted(menu.unfinished(lv), key=len):  # single parts first: the dishes made of them find them here by name
            parts = state[1:]
            what = parts[0] if len(parts) == 1 and not isinstance(parts[0], str) else state
            if label(what) not in adder.made:
                adder.model("plate/" + label(what), *[("piece/" + label(p), x, 0, z, 0) for p, (x, z) in zip(parts, SPOTS[len(parts)])], scale=DISH)
                adder.recipe(what, lv.INGREDIENTS, dish="plate", model="plate/" + label(what))
        for name, f in lv.OURS.items():
            drink = f[0] == "blend"
            adder.model("meal/" + name, ("dish/" + name, 0, 0, 0, 0), scale=DRINK if drink else DISH)
            adder.recipe(f, lv.INGREDIENTS, name, menu.score(f), "glass" if drink else "plate", "meal/" + name, "icon/" + name)
        for step in STEPS:
            for f in menu.takes(lv, step)[0].values() if step != "plate" else ():
                if not isinstance(f, str):
                    used.append(adder.recipe(f, lv.INGREDIENTS))
        for step, foods in lv.RAW_DONE.items():
            for f, (raw, done) in foods.items():
                for state, make in ((f, raw or (lambda: inside.mixture(f))), ((step, f), done)):
                    if f"in a {step}/{label(state)}" not in used:
                        shown(f"in a {step}/{label(state)}", inside.in_pan(make) if step == "pan" else inside.on_skewer(make))
                used.append(adder.recipe((step, f), lv.INGREDIENTS))
        for k in {k: 0 for step in RAW_PARTS for k in menu.takes(lv, step)[0]}:
            if f"raw/{k}" not in used:
                shown(f"raw/{k}", (lv.LOOKS.PIECES.get(f"raw({k})") or lv.LOOKS.PIECES[k])())
        for f, dish in inside.states(lv).values():  # FoodInside.cs finds them by these names
            if inside_name(lv, f, inside.turns(f)[0]) not in used:
                for turn, shape in inside.look(f, dish).items():
                    shown(inside_name(lv, f, turn), shape)
        for way, points, seconds, travellers in ways(lv):
            adder.copied(way, clip, motion.path_clip(clip.read_typetree(), way, points, seconds, 180, lean=way in getattr(lv, "LEANING", ())))
            for i in (i for i, mesh in enumerate(travellers) if mesh):
                adder.copied(f"{way}/{i}", ctrl, motion.controller(ctrl.read_typetree(), f"{way}/{i}", local(way), offset=i / len(travellers)))
                used.append(f"{way}/{i}")
        for i, (_, seconds, late, keys) in enumerate(getattr(lv, "SWAY", ())):  # what stays in its place and moves there
            name = f"sway {lv.KEY} {i}"
            adder.copied(name, clip, motion.clip(clip.read_typetree(), name, [(seconds * k / len(keys), key) for k, key in enumerate([*keys, motion.closing(keys)])], seconds))
            adder.copied(f"{name}/0", ctrl, motion.controller(ctrl.read_typetree(), f"{name}/0", local(name), offset=late))
            used.append(f"{name}/0")
    adder.texture("palette", palette.image(), point=True)
    adder.material("clay", "palette")
    if any("glow" in worn for worn in adder.wears.values()):
        adder.material("glow", "palette", "glow")
        used.append("glow")
    return sorted({*used, "clay"})


# ---- the kitchen: tile letters as in build_level.py, plus L blender, Y skewer on a barbecue, Z bellows, N pass from both sides, q and r glasses, space for a pond or outside
S1 = lambda pid: (C01, pid)
S2 = lambda pid: (C02, pid)
STATIONS = {  # letter -> (what it is, name, extra turn: the oven's front is its local +z)
    "C": (S1(5650400536228170670), "Counter", 0), "H": (S1(bl.SO["cooker"]), "Cooker", 0), "F": (S1(bl.SO["fryer"]), "FryingStation", 0),
    "M": (S1(-6907833465268447331), "Mixer", 0), "O": (S1(bl.SO["oven"]), "Oven", 180), "L": (S2(-5188812722762389711), "Blender", 0),
    "T": (S1(bl.SO["bin"]), "Bin", 0), "K": (S1(5656033059657639959), "CounterCorner", 0),
    "Y": (S2(-3822311565700617707), "Barbecue", 90),  # turned, so the skewers, longer than a tile, don't lie on the next barbecue
}
STATIONS.update(P=STATIONS["H"], G=STATIONS["H"], E=STATIONS["C"], Q=STATIONS["C"], Z=STATIONS["C"])
UTENSILS = {  # what stands on it: letter -> (what it is, name, the step it does)
    "H": (S1(bl.SO["pot"]), "Pot", "pot"), "P": (S1(bl.SO["pan"]), "FryPan", "pan"), "G": (S1(bl.SO["steamer"]), "Steamer", "steam"),
    "F": (S1(bl.SO["basket"]), "FrierBasket", "fry"), "M": (S1(bl.SO["bowl"]), "MixerBowl", "mix"), "L": (S2(3999100490517121638), "BlenderCup", "blend"), "Y": (S2(3976907270894582747), "Skewer", "grill"),
}
HATCH_2 = S1(-4048824551273502956)  # its back is open: served from both sides
BOARD, CRATE, HATCH, EXTINGUISHER = S1(-8887553840048870504), S1(bl.SO["crate"]), S1(bl.SO["serving"]), S1(bl.SO["extinguisher"])
BELLOWS = S2(4251585867078102828)  # a cold barbecue cooks at a third of the speed
DISHES = {  # letter of the return -> (the return, its name, what is served on, the clean stack, the dirty stack)
    "R": (S1(bl.SO["plate_return"]), "PlateReturn", S1(-4847062220397295263), S1(bl.SO["plates"]), S1(8857806989590387006)),
    "r": (S2(1893755846540525618), "GlassReturn", S2(8432134487026416231), S2(-5095229361548732815), S2(-3222590336419208229)),
}


def zones(lv, grid):
    """Which of lv.ZONES each tile belongs to, from the layout's "#!zones" map: {(c, r): index}. Not in it: what everybody uses."""
    rows = [line.split()[1] for line in open(os.path.join(bl.ROOT, lv.LAYOUT), encoding="utf-8") if line.startswith("#!zones")]
    assert list(map(len, rows)) == list(map(len, grid)), "the zones' map must be as large as the kitchen's"
    return {(c, r): int(ch) - 1 for r, row in enumerate(rows) for c, ch in enumerate(row) if ch != "."}


FAR = 6  # steps at most between two crates or cookers of the same dish
COOKERS = {**{ch: step for ch, (_, _, step) in UTENSILS.items()}, "O": "bake"}


def zone_stations(lv, grid, crates):
    """For each zone: its crates {ingredient: how many}, how many stations it has for each step, its boards and its cookers' tiles."""
    out = [(collections.Counter(), collections.Counter(), [], []) for _ in lv.ZONES]
    for (c, r), zone in zones(lv, grid).items():
        ch, (food, does, boards, cookers) = grid[r][c], out[zone]
        food.update([crates[ch]] if ch in crates else [])
        does.update([COOKERS[ch]] if ch in COOKERS else [])
        boards += [(c, r)] if ch == "B" else []
        cookers += [(c, r)] if ch in COOKERS else []
    return out


def apart(tiles):
    """Those that no chain of neighbours joins to the first."""
    run = set(tiles[:1])
    for _ in tiles:
        run |= {(c, r) for c, r in tiles if any((c + dc, r + dr) in run for dc, dr in bl.N4)}
    return [t for t in tiles if t not in run]


def one_place(lv, grid, crates):
    """Each dish has all it needs in its own zone (other zones may cook it too, with what lies there or is carried there); a zone's
    cookers stand side by side, equal ones too, no ingredient lies in it twice, and nothing a dish needs is far from the rest,
    and there are as many mixers as cookers that take what was mixed."""
    of, places = zones(lv, grid), zone_stations(lv, grid, crates)
    bad = [((c, r), ch, "belongs to no zone") for r, row in enumerate(grid) for c, ch in enumerate(row) if (ch in crates or ch in COOKERS) and (c, r) not in of]
    for i, (food, does, boards, cookers) in enumerate(places):
        has = lambda f: set(menu.leaves(f)) <= set(food) and {n[0] for n in menu.nodes(f)} <= set(does) | {"plate"}
        bad += [((0, 0), " ", f"{d} can't be cooked in zone {i + 1}") for d in lv.ZONES[i] if not has(lv.FOODS[d]) or not boards]
        bad += [((0, 0), " ", f"{n} crates of {f} in zone {i + 1}") for f, n in food.items() if n > 1]
        takes = {n[0] for d in lv.ZONES[i] for n in menu.nodes(lv.FOODS[d]) if any(x[0] == "mix" for x in n[1:] if not isinstance(x, str))}
        if does["mix"] != sum(does[step] for step in takes - {"plate"}):
            bad.append(((0, 0), " ", f"zone {i + 1} has {does['mix']} mixers for {sum(does[step] for step in takes - {'plate'})} cookers of mixed food"))
        kinds = {grid[r][c] for c, r in cookers}
        for row, what in ((cookers, "the other cookers"), *(([t for t in cookers if grid[t[1]][t[0]] == ch], "those of its kind") for ch in kinds)):
            bad += [((c, r), grid[r][c], f"stands apart from {what} of zone {i + 1}") for c, r in apart(row)]
    for i, (_, most, _) in enumerate(reach(lv, grid, crates) if not bad else ()):
        bad += [((0, 0), " ", f"a dish of zone {i + 1} has its things {most} steps apart")] if most > FAR else []
    return bad


def work(lv, grid):
    """What there is to do in the west half and in the east half: dishes, their ingredients, bowls to mix, and steps on any machine."""
    west = {zone for (c, r), zone in zones(lv, grid).items() if c < len(grid[0]) // 2}
    out = []
    for side in (True, False):
        foods = [lv.FOODS[d] for i, dishes in enumerate(lv.ZONES) if (i in west) == side for d in dishes]
        done = [n[0] == "mix" for f in foods for n in menu.nodes(f) if n[0] != "plate"]
        out.append(dict(dishes=len(foods), ingredients=sum(len(menu.leaves(f)) for f in foods), mixed=sum(done), steps=len(done)))
    return out


def fair(lv, grid):
    """The west half mirrors the east half, there are about as many cookers of each kind, and no half has more to do."""
    W, used = len(grid[0]), {ch for ch, step in COOKERS.items() if step in menu.steps(lv)}
    what = lambda ch: "cooker" if ch in COOKERS else ch.upper() if ch in "BTQEXxR" else ""  # not glasses (q, r): they have one pile and one return
    same = lambda a, b: what(a) == what(b)
    bad = [((c, r), ch, "nothing like it on the mirrored tile") for r, row in enumerate(grid) if 0 < r < len(grid) - 1 for c, ch in enumerate(row) if not same(ch, row[W - 1 - c])]
    bad += [((c, r), grid[r][c], "nothing like it on the mirrored tile") for r in (0, len(grid) - 1) for c in range(W)
            if (what(grid[r][c]) in ("cooker", *"BTQE") or what(grid[r][c]) == "X" and abs(c - W // 2) > 1) and not same(grid[r][c], grid[r][W - 1 - c])]  # a pass in the middle has no mirror tile
    few, many = (f(sum(row.count(ch) for row in grid) for ch in used - {"M"}) for f in (min, max))  # mixers: as many as the cookers they fill
    bad += [((0, 0), " ", f"cookers of a kind: {few} to {many}")] if few < 2 or many - few > 3 else []
    west, east = work(lv, grid)
    return bad + [((0, 0), " ", f"{k} west and east: {west[k]} and {east[k]}") for k in west if abs(west[k] - east[k]) > max(4, 0.05 * (west[k] + east[k]))]


def reach(lv, grid, crates):
    """For each zone, the steps between the two crates or cookers of a dish that are farthest apart: the mean over its dishes, and the most.
    And from each crate to the nearest board of its zone, the farthest first: [(steps, ingredient)]."""
    steps, of = {step: ch for ch, step in COOKERS.items()}, zones(lv, grid)
    letter = {name: ch for ch, name in crates.items()}
    beside = lambda p: [(p[0] + dc, p[1] + dr) for dc, dr in bl.N4 if 0 <= p[0] + dc < len(grid[0]) and 0 <= p[1] + dr < len(grid) and grid[p[1] + dr][p[0] + dc] in bl.STAND]

    def walk(a, b):
        seen, edge, n = set(), set(beside(a)), 0
        while edge and not edge & set(beside(b)):
            seen, edge, n = seen | edge, {q for p in edge for q in beside(p)} - seen, n + 1
        return n if edge else 99  # no way there
    out = []
    for i, dishes in enumerate(lv.ZONES):
        at = collections.defaultdict(list)
        for (c, r), zone in of.items():
            if zone == i:
                at[grid[r][c]].append((c, r))
        far = []
        for d in dishes:
            f = lv.FOODS[d]
            need = [at[letter[x]] for x in set(menu.leaves(f))] + [at[steps[n[0]]] for n in menu.nodes(f) if n[0] != "plate"]
            far.append(max((min((walk(a, b) for a in x for b in y), default=99) for x in need for y in need), default=0))
        boards = sorted(((min((walk(t, b) for b in at["B"]), default=99), crates[ch]) for ch in at if ch in crates for t in at[ch]), reverse=True)
        out.append((sum(far) / len(far), max(far), boards))
    return out


def problems(lv, grid, crates):
    """build_level's reach check plus what build() relies on: known tiles, one start for each chef, a crate for every
    ingredient, a utensil for every step, one place with all of it for every dish, and a place to serve from and to get plates and glasses back."""
    count = collections.Counter(ch for row in grid for ch in row)
    known = set(STATIONS) | set(UTENSILS) | set(DISHES) | set(crates) | set(bl.STAND) | set("BXxNnq ")
    bad = [((c, r), ch, "unknown tile") for r, row in enumerate(grid) for c, ch in enumerate(row) if ch not in known]
    at = lambda c, r: grid[r][c] if 0 <= r < len(grid) and 0 <= c < len(grid[0]) else " "
    bad += [((c, r), ch, "one can walk out here") for r, row in enumerate(grid) for c, ch in enumerate(row) if ch in bl.STAND and any(at(c + dc, r + dr) == " " for dc, dr in bl.N4)]
    bad += [((0, 0), k, f"chef {k} starts {count[k]} times") for k in "1234" if count[k] != 1]
    bad += [((0, 0), k, "missing") for k in [*DISHES, *"BXQqTE", *("Z" if count["Y"] else "")] if not count[k]]
    bad += [((0, 0), ch, "a crate has the letter of a station") for ch in crates if ch in {*STATIONS, *UTENSILS, *DISHES, *bl.STAND, *bl.BELT, *"BXxNnqSs "}]
    bad += [((0, 0), ch, f"unknown ingredient {name}") for ch, name in crates.items() if name not in lv.INGREDIENTS]
    bad += [((0, 0), " ", f"no crate gives {name}") for name in lv.INGREDIENTS if not any(crates.get(ch) == name for ch in count)]
    floor = lambda *tiles: all(at(*t) in bl.STAND for t in tiles)
    exits = lambda c, r: sum(floor((c + dc, r + dr)) for dc, dr in bl.N4)  # a niche has one: it may be narrow
    bad += [((c, r), at(c, r), "the aisle is only one tile wide") for r in range(len(grid)) for c in range(len(grid[0])) for dc, dr in ((1, 0), (0, 1))
            if floor((c, r), (c + dc, r + dr)) and exits(c, r) > 1 and exits(c + dc, r + dr) > 1
            and not any(floor((c + k * dr, r + k * dc), (c + dc + k * dr, r + dr + k * dc)) for k in (-1, 1))]  # no room for a second chef beside this step
    return bad + one_place(lv, grid, crates) + fair(lv, grid) + bl.check_reach([row.replace("N", "X").replace("n", "x") for row in grid])


def build(lv):
    """The level's scene. What it takes from our info bundle is named by own.pid_of."""
    grid, crates = layout(lv)
    bad = problems(lv, grid, crates)
    assert not bad, lv.LAYOUT + " problems:\n" + "\n".join(f"col {c} row {r} {ch!r}: {why}" for (c, r), ch, why in bad)
    H, W = len(grid), len(grid[0])
    pos = lambda c, r: ((c - W // 2) * T, (H // 2 - r) * T)
    stage = Stage(bl.L)
    s, place, nm = stage.s, stage.place, stage.name
    mine = lambda name: stage.ptr(OWN, pid_of(name))
    asset = lambda f: stage.ptr(*lv.INGREDIENTS[f]) if isinstance(f, str) else mine(label(f))
    size = lambda k: {"x": float(k), "y": float(k), "z": float(k)}

    returns, passes = [], []
    for r in range(H):
        for c in range(W):
            ch, (x, z), yaw = grid[r][c], pos(c, r), 0 if grid[r][c] in "MOLD" else bl.facing(grid, c, r) or 0  # these show their contents to the camera; a chef can use them from behind
            if ch in "OD" and any(row[c] in "OD" for row in grid[r - 1:r] + grid[r + 1:r + 2]):  # in a column the next oven hides the door: it looks to the middle
                yaw = 90 if c > W // 2 else 270
            if ch in STATIONS:
                so, name, turn = STATIONS[ch]
                place("stub", so, nm(name), x, 0.0, z, yaw + turn)
            if ch in UTENSILS:
                so, name, step = UTENSILS[ch]
                _, st = place("utensil", so, nm(name), x, 0.1 if step == "roast" else 0.6, z, yaw + STATIONS[ch][2] if ch == "Y" else 0, stage.utensils)  # a tray stands inside its oven
                foods, most = menu.takes(lv, step)  # the same in every zone: players can't tell which of two equal pots would refuse their food
                t = s.tt(st)
                t.update(capacity=most, allowedIngredientSOs=[asset(f) for f in foods.values()], models=[], modelSOs=[])
                if step in lv.RAW_DONE:  # a second entry for each of our foods: how it looks when it is done
                    done = [(step, f) for f in lv.RAW_DONE[step] if f in foods.values()]
                    t["models"] = [mine(f"in a {step}/{k}") for k in foods] + [mine(f"in a {step}/{label(f)}") for f in done]
                    t["allowedIngredientSOs"] += [mine(label(f)) for f in done]
                else:  # behind the entries the loader knows: what FoodInside.cs shows. A mixing bowl goes into the oven too
                    t["models"] = [mine(f"raw/{k}") if step in RAW_PARTS else {"m_FileID": 0, "m_PathID": 0} for k in foods]
                    fits = lambda f: f[0] == step and set(map(menu.key, f[1:])) <= set(map(menu.key, foods.values())) or step == "mix" and f[0] == "bake" and fits(f[1])
                    t["models"] += [mine(inside_name(lv, f, turn)) for f, _ in inside.states(lv).values() if fits(f) for turn in inside.turns(f)]
                    if step == "griddle":
                        t["allowedCookingStationTypes"] = [1]  # a hob: of itself the game only puts it on a campfire
            if ch == "B":
                place("board", BOARD, nm("ChoppingCounter"), x, 0.0, z, yaw)
            elif ch in crates:
                _, st = place("crate", CRATE, nm("Dispenser"), x, 0.0, z)  # never turned: its picture stands upright, and it gives from every side
                s.tt(st)["spawnerItemPrefabSO"] = stage.ptr(*lv.INGREDIENTS[crates[ch]])
            elif ch == "E":
                place("stub", EXTINGUISHER, nm("FireExtinguisher"), x, 1.0, z, 0, stage.utensils)
            elif ch == "Z":
                place("stub", BELLOWS, nm("Bellows"), x, 0.6, z, 0, stage.utensils)
            elif ch in "Qq":
                _, _, dish, clean, _ = DISHES["R" if ch == "Q" else "r"]
                if ch == "q":
                    place("stub", STATIONS["C"][0], nm("Counter"), x, 0.0, z, yaw)
                _, st = place("plates", clean, nm("CleanStack"), x, 0.593, z, 0, stage.utensils)
                s.tt(st).update(platePseudoPrefabSO=stage.ptr(*dish), plateCount=PLATES_AT_START if ch == "Q" else GLASSES_AT_START)
            elif ch in DISHES:
                so, name, _, clean, dirty = DISHES[ch]
                _, st = place("return", so, nm(name), x, 0.0, z, yaw)
                s.tt(st).update(returnClean=1, cleanPlateStackSO=stage.ptr(*clean), dirtyPlateStackSO=stage.ptr(*dirty))
                returns.append((c, r, ch, st))
            elif ch in "XN":
                pc, pr, pyaw = bl.pair(grid, c, r)
                px, pz = pos(pc, pr)
                _, st = place("serving", HATCH if ch == "X" else HATCH_2, nm("ServingStation"), px, 0.0, pz, pyaw)
                passes.append((c, r, st))
    for c, r, st in passes:  # plates come back beside the pass, glasses at the one return they have
        back = [min((q for q in returns if q[2] == kind), key=lambda q: (q[0] - c) ** 2 + (q[1] - r) ** 2)[3] for kind in "Rr"]
        s.tt(st).update(plateReturn={"m_FileID": 0, "m_PathID": back[0]}, plateReturns=[{"m_FileID": 0, "m_PathID": b} for b in back])

    # ---- the floor and what lies round it
    (x0, z0), (x1, z1) = pos(0, 0), pos(W - 1, H - 1)
    assert abs(x0 + x1) < 1e-6 and abs(z0 + z1) < 1e-6, "the scenery is laid out round a kitchen centred on the origin"
    for c0, r0, c1, r1 in bl.rectangles([[ch != " " for ch in row] for row in grid]):  # what is thrown into a pond must sink
        (xa, za), (xb, zb) = pos(c0, r0), pos(c1, r1)
        stage.box("colfloor", "Col_Floor", (xa + xb) / 2, (za + zb) / 2, ((c1 - c0 + 1) * T, 0.4, (r1 - r0 + 1) * T), (0.0, -0.2, 0.0))
    art, plain = s.find_go("Art")[0], Bundle(bl.L + "Dmm/s_dmm_1")
    floor = plain.find_go("Floor")[0]
    waves = Bundle(bl.L + "rw_v0.73(Rick-Wang)/s_rw_4")
    wave = waves.find_go("Patch1_7")[0]
    for kid in waves.children(wave):
        waves.delete_subtree(kid)
    lens = plain.children(plain.find_go("MultiplayerGameCamera")[0])[0]  # it has an Animator; the rest is left behind
    plain.tt(lens)["m_Component"] = [k for k in plain.tt(lens)["m_Component"] if plain.class_name(k["component"]["m_PathID"]) in ("Transform", "Animator")]
    plain.tt(plain.transform_of(lens))["m_Children"] = []
    river = s.new_group("River", art, s.find_go("Utensils")[0])
    stage.move(river, 0.0, lv.WATERLINE, 0.0)

    def show(mesh, parent, x=0.0, y=0.0, z=0.0, yaw=0, scale=1.0):
        g, shape = s.copy_subtree(plain, floor, parent), scenery(lv)[mesh]
        s.tt(g).update(m_Name=mesh, m_Layer=0)
        stage.move(g, x, y, z, yaw, size(scale))
        for c in s.components(g):
            if s.class_name(c) == "MeshFilter":
                s.tt(c)["m_Mesh"] = mine(f"scenery/{mesh}/mesh")
            elif s.class_name(c) == "MeshRenderer":
                s.tt(c).update(m_Materials=[mine(m) for m in lvgen.own.materials("scenery/" + mesh, shape)], m_CastShadows=int(shape.shining().mean() < 0.5), m_ReceiveShadows=1)  # a lamp throws no shadow

    def rocking(parent, x=0.0, z=0.0):
        g = s.copy_subtree(waves, wave, parent)
        s.tt(g).update(m_Name="afloat", m_Layer=0)
        stage.move(g, x, 0.0, z)
        return g

    for mesh, *at in lv.ON_DECK:
        show(mesh, art, *at)
    for mesh, x, z, yaw, scale, *y in lv.ON_WATER:
        show(mesh, river, x, *(y or [0.0]), z, yaw, scale)
    for mesh, x, z, yaw, scale, *y in lv.AFLOAT:
        show(mesh, rocking(river, x, z), 0.0, *(y or [0.0]), 0.0, yaw, scale)

    def moving(name, parent, at, by):
        g = s.copy_subtree(plain, lens, parent)
        s.tt(g).update(m_Name=name, m_Tag=0, m_Layer=0)
        stage.move(g, *at)
        for c in s.components(g):
            if s.class_name(c) == "Animator":
                s.tt(c).update(m_Controller=mine(by), m_CullingMode=0)
        return g

    both = lambda mesh: mesh if isinstance(mesh, tuple) else (mesh,)  # several meshes that move as one: a lamp and the light round it
    for n, (way, points, i, mesh) in enumerate((way, points, i, mesh) for way, points, _, travellers in ways(lv) for i, mesh in enumerate(travellers) if mesh):
        g = moving(f"traffic {n}", river, points[0], f"{way}/{i}")
        for m in both(mesh):
            show(m, rocking(g) if lv.WATER and way not in getattr(lv, "STEADY", ()) else g)
    for i, (mesh, _, _, keys) in enumerate(getattr(lv, "SWAY", ())):
        g = moving(f"sway {i}", art, keys[0][:3], f"sway {lv.KEY} {i}/0")
        for m in both(mesh):
            show(m, g)
    for so, name, x, y, z, yaw, scale in lv.LIFE:
        place("stub", so, nm(name), x, y, z, yaw, river, size(scale))
    if lv.WATER:
        level, tile, wide = lv.WATER
        pond = Bundle(bl.L + level)
        tile = pond.find_go(tile)[0]
        for x in (-1.5, -0.5, 0.5, 1.5):
            for z in (-1, 0, 1):
                stage.move(s.copy_subtree(pond, tile, river), x * wide, 0.0, z * wide, rot=pond.tt(pond.transform_of(tile))["m_LocalRotation"], scale={"x": wide / 1.2, "y": wide / 1.2, "z": 1.0})

    # ---- chefs, kill plane (what falls into the water is gone), item cap, camera
    for p in s.children(s.find_go("Chefs")[0]):
        k = s.tt(p)["m_Name"].split()[-1]
        x, z = next(pos(c, r) for r in range(H) for c in range(W) if grid[r][c] == k)
        stage.move(p, x, 0.0, z, 180)
    stage.move(s.find_go("KillPlane")[0], 0.0, lv.WATERLINE - 0.95, 0.0, scale={"x": 9.0, "y": 1.0, "z": 9.0})  # 10 m per unit of scale
    for c in s.components(s.find_go("LimitedQuantityItemManager")[0]):
        if "m_MaxObjects" in s.tt(c):
            s.tt(c)["m_MaxObjects"] = 120
    cam = s.find_go("MultiplayerGameCamera")[0]
    s.tt(s.transform_of(cam))["m_LocalPosition"] = {"x": 0.0, "y": 24.0, "z": -14.15}  # the kitchen fits between the order tickets and the coin and clock panels
    for c in s.components(cam):
        if s.objs[c].type.name == "MonoBehaviour" and "m_minDistance" in s.tt(c):
            s.tt(c).update(m_minDistance=36.0, m_maxDistance=37.0)
    if hasattr(lv, "PROFILE"):  # one of the game's own: it tints the picture and darkens its corners. It is on the lens, a child of the camera
        s.tt(next(c for g in s.subtree(cam) for c in s.components(g) if s.class_name(c) == "PostProcessingBehaviour"))["profile"] = stage.ptr(*lv.PROFILE)
    s.delete_subtree(stage.hold)
    return s


ROUND_TIME, OPEN = 600, 8  # seconds; orders that are always on the board: a new one comes the moment one goes out
BACK = {1: 7, 2: 7, 3: 6, 4: 6}  # seconds until a plate comes back


def stars(lv):
    bots = {n: score * getattr(lv, "EASE", 1) for n, score in lv.BOTS.items()}  # EASE: a level the user wants easier than the others
    return menu.stars(bots, ROUND_TIME, [(does, [lv.FOODS[d] for d in dishes]) for dishes, (_, does, *_) in zip(lv.ZONES, zone_stations(lv, *layout(lv)))])


def configs(lv):
    return {f"{n}p": dict(orderLifeTime=300, timeBetweenOrders=6, plateReturnTime=BACK[n], roundTime=ROUND_TIME, survivalTimeMultiplier=1.0,
                          **dict(zip(("m_OneStarScore", "m_TwoStarScore", "m_ThreeStarScore", "m_FourStarScore"), s))) for n, s in stars(lv).items()}


RAW_PARTS = ("griddle", "roast")  # in these the game shows each food by itself, in up to four corners, until the dish is done
MIX_STEPS = [(C02, -385554659717171633), (C02, 7346109304571033487)]  # mixing bowl, blender: known to the game only if the level lists them


def half_plates(lv):
    """The names of the recipes for a level's unfinished plates."""
    return [label(f[1] if len(f) == 2 and not isinstance(f[1], str) else f) for f in menu.unfinished(lv)]


def build_all():
    scenes, levels, shared = {lv.SCENE: build(lv) for lv in LEVELS}, [], sound_roots(TEMPLATES, LEVELS[0].TEMPLATE)
    for lv in LEVELS:
        steps = [step for name, (_, step, _) in STEPS.items() if step and name in menu.steps(lv)] + MIX_STEPS
        ready = [so for so, _ in lv.READY.values()]
        heard = {so for v in lv.SOUND.values() for so in (v if isinstance(v, list) else [v]) if isinstance(so, tuple)}
        roots = scene_roots(scenes[lv.SCENE]) | shared | heard | set(ready) | set(lv.INGREDIENTS.values()) | set(steps)
        deps, missing = bundles_for(roots | {r for name, (_, a, b) in STEPS.items() if name in menu.steps(lv) for r in (a, b) if r} | set(PLATES.values()))
        missing = [m for m in missing if m[0] != OWN]
        assert not missing, ("unresolved SOs", missing)
        levels.append(dict(
            template=lv.TEMPLATE, key=lv.KEY, name=lv.NAME, name_zh=lv.NAME_ZH, scene=lv.SCENE, recipes=[*lv.OURS, *ready], configs=configs(lv), dependencies=sorted(deps | {"bundle47", "bundle18", "bundle158"}),
            min_orders=OPEN, max_orders=OPEN, picture=os.path.join(bl.ROOT, lv.PICTURE),
            fields=dict(lv.SOUND, allIngredients=list(lv.INGREDIENTS.values()), optionalRecipeMatchListItems=half_plates(lv), allCookingSteps=steps)))
    os.makedirs(OUT, exist_ok=True)
    pids = build_info(TEMPLATES, os.path.join(OUT, "info_" + SET), cab=CAB, set_key=SET, set_name=NAME, set_name_zh=NAME_ZH, author="ManhLong",
                      uid=str(uuid.uuid5(uuid.NAMESPACE_URL, SET)), version=VERSION, levels=levels, own=(bl.L + "test_mao_v0.22/info_test_mao", own))
    for lv, level in zip(LEVELS, levels):
        s = scenes[lv.SCENE]
        relink(s, template_scene="s_dmm_1", scene_name=lv.SCENE, set_key=SET, template_info_cab=OWN, info_cab=CAB, levelinfo_pid=pids[lv.KEY])
        print(lv.NAME, "preload", rebuild_preload(s, drop_paths={f"archive:/{CAB.lower()}/{CAB.lower()}"}, info=f"{SET}/info_{SET}"), "deps", level["dependencies"])
        s.save(os.path.join(OUT, lv.SCENE))
    verify()
    print("built", {n: f"{os.path.getsize(os.path.join(OUT, n)) / 1e6:.1f} MB" for n in sorted(os.listdir(OUT))})


def verify():
    """Re-open the bundles: everything the scenes and the levels take from the info bundle is there, with its container entry."""
    info = Bundle(os.path.join(OUT, "info_" + SET))
    ab = next(o.read_typetree() for o in info.objs.values() if o.type.name == "AssetBundle")
    shown = {e["asset"]["m_PathID"] for _, e in ab["m_Container"]}
    uids = [info.tt(p)["uID"] for p in info.objs if info.class_name(p) == "CustomRecipeSO"]
    assert len(set(uids)) == len(uids) and {u // 1000 for u in uids} == {lvgen.own.UIDS // 1000}, "uIDs"
    lost = []
    for p in info.objs:
        if info.objs[p].type.name not in ("AssetBundle", "Texture2D"):
            _ptrs(info.tt(p), lambda q: lost.append((p, q)) if q["m_FileID"] == 0 and q["m_PathID"] and q["m_PathID"] not in info.objs else None)
    assert not lost, ("dangling in the info bundle", lost[:5])
    levels = {info.tt(p)["m_Name"]: info.tt(p) for p in info.objs if info.class_name(p) == "LevelInfoSO"}
    assert sorted(levels) == sorted("LevelInfo_" + lv.KEY for lv in LEVELS)
    for lv in LEVELS:
        level, half = levels["LevelInfo_" + lv.KEY], half_plates(lv)
        assert (len(level["recipes"]), len(level["optionalRecipeMatchListItems"])) == (len(lv.FOODS), len(half))
        blank = [name for name in [*lv.OURS, *half] if not info.tt(pid_of(name))["model"]["m_PathID"]]
        assert not blank, ("nothing to see on the plate", blank)
        s, used = Bundle(os.path.join(OUT, lv.SCENE)), set()
        ours = next(i for i, e in enumerate(s.scene.externals, 1) if e.path.endswith(CAB.lower()))
        for p in s.objs:
            _ptrs(s.tt(p), lambda q: used.add(q["m_PathID"]) if q["m_FileID"] == ours else None)
        assert used <= shown, ("the scene uses what the info bundle doesn't list", len(used - shown))
        print(f"{lv.NAME} OK: {len(level['recipes'])} dishes, {len(half)} unfinished plates, {len(used)} own assets in the scene")
    print(len(uids), "own recipes")


def compile_dll():
    game = os.path.normpath(bl.L + "../../../..")
    data = "Overcooked2_Data" if sys.platform == "win32" else "Overcooked2.app/Contents/Resources/Data"
    managed, plugins = os.path.join(game, data, "Managed"), os.path.join(game, "BepInEx")
    refs = [os.path.join(managed, f) for f in os.listdir(managed) if f.endswith(".dll") and f not in ("Mono.Security.dll", "GalaxyCSharp.dll")]
    refs += [os.path.join(plugins, *p) for p in (("core", "BepInEx.dll"), ("core", "0Harmony.dll"), ("plugins", "OC2DIYLevel", "OC2DIYLevel.dll"), ("plugins", "OC2DIYLevel", "LevelEditorStub.dll"))]
    csc = [os.path.join(os.environ["WINDIR"], "Microsoft.NET/Framework/v4.0.30319/csc.exe"), "/noconfig"] if sys.platform == "win32" else ["mcs"]
    subprocess.run([*csc, "/nologo", "/nostdlib+", "/target:library", "/optimize+", "/langversion:5", "/out:" + os.path.join(OUT, "FoodInside.dll"), *["/r:" + f for f in refs], os.path.join(bl.HERE, "FoodInside.cs")], check=True)
    print("compiled", os.path.join(OUT, "FoodInside.dll"))


def report(lv):
    """Prints what a designer looks at; returns the problems."""
    grid, crates = layout(lv)
    bad = problems(lv, grid, crates)
    print("----", lv.NAME)
    bl.report(grid, crates)
    for i, (mean, most, boards) in enumerate(reach(lv, grid, crates)):
        print(f"zone {i + 1}: {len(lv.ZONES[i])} dishes, farthest crate or cooker of a dish {mean:.1f} steps on average, {most} at most; from a board:", *(f"{food} {n}," for n, food in boards[:4]))
    print("to do west and east:", *work(lv, grid))
    for n, s in stars(lv).items():
        print(f"stars, {n} players:", *s)
    print(len(lv.FOODS), "dishes;", bad or "OK")
    return bad


def main():
    if sys.argv[1:] == ["--dll"]:
        return compile_dll()
    names = [name for lv in LEVELS for name in lv.OURS]
    assert len(set(names)) == len(names), "two levels have a dish of the same name"
    twice = [n for n, k in collections.Counter(n for lv in LEVELS for n in [*("scenery/" + mesh for mesh in lv.SCENERY), *(way for way, *_ in ways(lv))]).items() if k > 1]
    assert not twice, f"two levels have scenery or a way of the same name: {twice}"
    words = os.path.join(bl.ROOT, "..", "TiengViet", "mods.tsv")  # players read the names in Vietnamese and Traditional Chinese from there
    if os.path.exists(words):  # a copy of this folder alone, to compare two builds, has none
        with open(words, encoding="utf-8") as table:
            rows = [line.rstrip("\n").split("\t") for line in table if line.startswith("Text\t")]
        for name, zh in [(NAME, NAME_ZH), *((lv.NAME, lv.NAME_ZH) for lv in LEVELS)]:
            assert any(row[2] == name and row[4] == zh and row[3] and row[5] for row in rows), f"TiengViet/mods.tsv needs a Text row with {name}, {zh} and the Vietnamese and Traditional Chinese"
    for what, pairs in (("mean different things by the ingredient", {i for lv in LEVELS for i in lv.INGREDIENTS.items()}),
                        ("show the same food in a pan or on a skewer in different ways:", {((step, f), how) for lv in LEVELS for step, foods in lv.RAW_DONE.items() for f, how in foods.items()})):
        twice = [k for k, n in collections.Counter(k for k, _ in pairs).items() if n > 1]
        assert not twice, f"two levels {what} {twice}"
    for lv in LEVELS:
        menu.check(lv)
        inside.check(lv)
    if sys.argv[1:] == ["--check"]:
        sys.exit(any([report(lv) for lv in LEVELS]))
    build_all()


if __name__ == "__main__":
    main()
