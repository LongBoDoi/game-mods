"""Generate the Floating Market level set (OC2DIYLevel): one big kitchen on a deck in the river, a market round it, and
100 dishes, 76 of them our own (recipe, model and ticket picture). Each dish is cooked in one of its six zones (menu.ZONES).

Uses build_level.py for the layout file and its reach check, and lvgen: menu.py (what each dish is made of), looks.py,
food.py and inside.py (how it looks, on a plate and while it cooks), market.py (boats, houses, plants, the deck), own.py (puts all of that into the info bundle).
Output: floatingmarket/{info_floatingmarket, s_floatingmarket_1} next to this file, beside FoodInside.dll: the little plugin that
shows the dishes inside the utensils.
  python build_market.py            build, then re-open the bundles and check them
  python build_market.py --check    only check the layout, the menu and the models inside the utensils, and print the numbers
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
from lvgen import clay, food, inside, looks, market, menu, motion
from lvgen.deps import bundles_for, scene_roots
from lvgen.engine import Bundle, _ptrs
from lvgen.info import build_info, sound_roots
from lvgen.own import C01, C02, PLATES, STEPS, label, local, pid_of
from lvgen.scene import Stage, rebuild_preload, relink

SET, VERSION = "floatingmarket", "1.1.0"
CAB = "CAB-" + hashlib.md5(b"floatingmarket-info-v1").hexdigest()
OWN = "cab-5532a29ff4f336d166080004ecfe83a7"  # the template scene's info bundle: relink() turns this name into our CAB
OUT, LAYOUT = os.path.join(bl.HERE, SET), os.path.join(bl.HERE, "market.txt")
T = bl.T
PLATES_AT_START, GLASSES_AT_START = 9, 6  # on each of the piles; glasses stack high
DISH, DRINK = 1.3, 2.25  # our models are drawn smaller than the game's plate and glass

# ---- what lies on a plate until the dish is whole: where its parts lie
SPOTS = {1: [(0, 0)], 2: [(-0.13, 0), (0.13, 0)], 3: [(-0.13, 0.09), (0.13, 0.09), (0, -0.13)]}
# How food looks in a pan before and after: food -> (raw, done), each a function that makes it
PAN = {**{f: (looks.PIECES[f"raw({f})"], looks.PIECES[f"pan({f})"]) for f in ("Meat", "Fish", "Prawn", "Mushroom")},
       "Egg": (looks.PIECES["pan(Egg)"],) * 2, "Chicken": (looks.PIECES["pot(Chicken)"], looks.PIECES["pan(Chicken)"]),
       menu.FOODS["Cake_Plain"][1]: (None, looks.pancake), menu.FOODS["Cake_Chocolate"][1]: (None, lambda: looks.pancake("#4a2513", "#6b3a1e", "#5a2f18")),
       **{f[1]: (None, getattr(looks, name)) for name, f in menu.OURS.items() if f[0] == "pan"}}  # None: the mixture

# ---- the river round the deck. North is up; the camera sees about 24 m to each side, 20 m north and 13 m south of the middle
WATERLINE = -0.65
SCENERY = {  # mesh name -> its shape
    "deck": lambda: market.deck(25 * T + 0.7, 15 * T + 0.7),
    "melons": lambda: market.sampan(["melon", "melon"], pole="melon", stripe="#2f8a5b"),
    "fruit": lambda: market.sampan(["orange", "banana", "dragonfruit"], "#2f7f8a", "#7a4a2a", "#c23b2a", 3, standing=True),
    "flowers": lambda: market.sampan(["marigold", "lotus", "daisy"], "#c2553f", "#6b7f8a", "#f0c23c", 5),
    "pineapples": lambda: market.sampan(["pineapple", "cabbage"], "#3f8a4a", "#8a5a33", None, 7, pole="pineapple"),
    "barge": lambda: market.barge(["pumpkin", "coconut", "melon"]),
    "house": lambda: market.house(), "shop": lambda: market.house(5.4, 3.4, "#e0a94a", "#3f7f8a", seed=3, shop=["mango", "dragonfruit", "lime", "tomato"]),
    "hut": lambda: market.house(4.4, 3.4, "#b98a5a", thatch=True, seed=5),
    "garland": lambda: market.garland((-3.5, 0, 0), (3.5, 0, 0), 8), "post": lambda: market.mooring(3.3), "mooring": lambda: market.mooring(), "egret": lambda: market.mooring(bird=True),
    "lotus": lambda: market.lotus(2), "hyacinth": lambda: market.hyacinth(1), "nipa": lambda: market.nipa(1), "banana": lambda: market.banana_tree(1), "islet": lambda: market.islet(),
}
ON_WATER = [  # mesh, x, z, yaw, scale
    ("house", -20.5, 14.8, 6, 1), ("shop", -8.5, 14.6, -3, 1), ("hut", 3.5, 14.7, 4, 1), ("house", 13.0, 14.8, -5, 1), ("hut", 23.0, 14.4, -12, 1),
    ("islet", -14.5, 15.4, 0, 1), ("islet", -2.5, 15.6, 30, 0.9), ("islet", 8.2, 15.4, -20, 0.9), ("islet", 18.3, 15.4, 10, 1),
    ("islet", -23.7, 6.9, 80, 0.9), ("islet", 23.6, 5.0, 95, 0.9), ("islet", -23.9, -7.5, 100, 0.8), ("islet", 23.9, -8.0, 70, 0.8),
    ("banana", -14.0, 15.0, 40, 1.2), ("banana", 8.8, 15.0, 200, 1.1), ("banana", 23.4, 4.0, 10, 1.1), ("banana", -24.2, -8.3, 120, 1),
    ("nipa", -16.8, 14.2, 0, 1), ("nipa", -4.6, 14.0, 80, 0.9), ("nipa", 16.8, 14.1, 150, 1), ("nipa", -23.2, 3.4, 30, 1.1), ("nipa", 23.0, 8.8, 200, 1.1), ("nipa", 22.6, -4.6, 60, 0.9), ("nipa", -22.6, -4.4, 270, 0.9),
    ("mooring", -15.75, 7.4, 0, 1), ("egret", -15.75, -2.1, 0, 1), ("mooring", 15.75, 3.4, 0, 1), ("egret", 15.75, 8.6, 160, 1), ("mooring", 15.75, -6.8, 0, 1), ("egret", -9.0, -9.75, 90, 0.8),
]
AFLOAT = [  # the same, rocking on the water
    ("barge", -16.85, 2.8, 2, 1), ("flowers", -16.8, -4.6, 183, 1), ("fruit", 16.8, 0.8, -4, 1), ("pineapples", 16.8, -4.1, 176, 1), ("flowers", 16.8, 5.6, 3, 1),
    ("lotus", -16.5, -7.8, 0, 0.7), ("lotus", 16.5, -7.6, 80, 0.7), ("lotus", -4.2, 12.9, 40, 0.8), ("lotus", 21.9, 1.0, 200, 1.0), ("lotus", -21.9, 0.0, 130, 1.0), ("lotus", 3.6, -10.35, 20, 0.6), ("lotus", -4.4, -10.3, 160, 0.55),
    ("hyacinth", -1.6, 12.9, 0, 0.9), ("hyacinth", 8.2, 12.9, 90, 0.9), ("hyacinth", 11.0, -10.3, 40, 0.7), ("hyacinth", -12.4, -10.3, 200, 0.7), ("hyacinth", -21.8, 10.2, 70, 1.2), ("hyacinth", 21.8, 10.6, 10, 1.2),
    ("hyacinth", -21.7, -2.0, 300, 1), ("hyacinth", 21.7, -1.4, 120, 1),
]
ON_DECK = [  # mesh, x, y, z, yaw: on the rim, behind the stations
    *[("post", x, -0.1, 9.2, 0) for x in (-14, -7, 0, 7, 14)], *[("garland", x, 3.2, 9.2, 0) for x in (-10.5, -3.5, 3.5, 10.5)],
]
TRAFFIC = ["melons", "flowers", "pineapples", "fruit", "melons"]  # they go round and round the deck
ROUND = [(0, 0, 10.4), (14.4, 0, 10.5), (17.9, 0, 9.4), (19.0, 0, 6.0), (18.9, 0, 0), (18.9, 0, -7.6), (13.5, 0, -11.7), (0, 0, -11.7), (-13.5, 0, -11.7), (-18.9, 0, -7.6), (-18.9, 0, 0), (-19.0, 0, 6.0), (-17.9, 0, 9.4), (-14.4, 0, 10.5), (0, 0, 10.4)]
ROUND_SECONDS = 150.0
LIFE = [  # the game's own: what, x, y (from the waterline), z, yaw, scale. Palms sway, birds peck and fly
    ((C02, 7041575035848540652), "palmtree_01", -15.2, 0.2, 15.6, 0, 1), ((C02, -1411695584642980968), "palmtree_02", -2.2, 0.2, 16.0, 90, 0.9), ((C02, -4658313781757284928), "palmtree_03", 18.6, 0.2, 15.6, 200, 0.9),
    ((C02, 7041575035848540652), "palmtree_01", -23.8, 0.2, 8.4, 120, 0.9), ((C02, -1411695584642980968), "palmtree_02", 24.0, 0.2, 6.2, 30, 0.8),
    ((C01, 4251303078187462152), "seagull_01", -21.6, 0.93, 12.3, 30, 1), ((C02, 4193426574869515120), "TropicalBirds", 10.0, 0.0, 14.0, 0, 0.45),
]
WATER = "PatrickLevelSet_v10.3(Patrick派大星)/s_patrick_13", "p_dlc4_water_01", 15.6  # a scene that has it, its name there, the size of a tile (four must fill the far end of the view)


def ticket(name):
    return clay.picture(getattr(looks, name)())


@functools.lru_cache(None)
def so_names():
    """{(cab, path ID): name} of the pack's objects that stand for the ingredients."""
    files = [next(iter(next(iter(UnityPy.load(bl.L + "../" + n).files.values())).files.items())) for n in ("common01", "common02", "common03")]
    by_cab = {cab.lower(): f.objects for cab, f in files}
    return {(cab, pid): by_cab[cab][pid].read_typetree()["m_Name"] for cab, pid in menu.INGREDIENTS.values()}


def inside_name(f, turn=""):
    """The model that FoodInside.cs shows in a utensil: the step, then the names of the objects that stand for what is in it."""
    return f"inside/{f[0]}/" + "+".join(sorted(so_names()[menu.INGREDIENTS[p]] if isinstance(p, str) else label(p) for p in f[1:])) + turn


def own(adder):
    """The dishes with their models and ticket pictures, and the meshes of the scenery, for the info bundle. Returns the
    names of what the scene uses."""
    used = []
    with ProcessPoolExecutor() as ex:
        for name, img in zip(menu.OURS, ex.map(ticket, menu.OURS)):
            adder.icon("icon/" + name, img)
    clay.LOD, food.SHELL = 1, False  # from here on models: small on screen, and drinks stand in the game's own glass
    palette = clay.Palette()
    for name in menu.OURS:
        adder.mesh("dish/" + name, getattr(looks, name)(), palette)
    for part, make in looks.PIECES.items():
        if not part.startswith("raw("):  # these are only for the pan, below
            adder.mesh("piece/" + part, make(), palette)
    for name, make in SCENERY.items():
        adder.mesh("scenery/" + name, make(), palette)
        used.append(f"scenery/{name}/mesh")

    for state in sorted(menu.unfinished(), key=len):  # single parts first: the dishes made of them find them here by name
        parts = state[1:]
        what = parts[0] if len(parts) == 1 and not isinstance(parts[0], str) else state
        adder.model("plate/" + label(what), "clay", *[("piece/" + label(p), x, 0, z, 0) for p, (x, z) in zip(parts, SPOTS[len(parts)])], scale=DISH)
        adder.recipe(what, menu.INGREDIENTS, dish="plate", model="plate/" + label(what))
    for name, f in menu.OURS.items():
        drink = f[0] == "blend"
        adder.model("meal/" + name, "clay", ("dish/" + name, 0, 0, 0, 0), scale=DRINK if drink else DISH)
        adder.recipe(f, menu.INGREDIENTS, name, menu.score(f), "glass" if drink else "plate", "meal/" + name, "icon/" + name)
    for step in STEPS:
        for f in menu.takes(step)[0].values() if step != "plate" else ():
            if not isinstance(f, str):
                used.append(adder.recipe(f, menu.INGREDIENTS))
    for f, (raw, done) in PAN.items():
        for state, make in ((f, raw or (lambda: inside.mixture(f))), (("pan", f), done)):
            model = "in a pan/" + label(state)
            adder.mesh(model, inside.in_pan(make), palette)
            adder.model(model, "clay", (model, 0, 0, 0, 0))
            used.append(model)
        used.append(adder.recipe(("pan", f), menu.INGREDIENTS))
    for (step, _), (f, name) in inside.states().items():  # FoodInside.cs finds them by these names
        for turn, shape in inside.look(f, name).items():
            model = inside_name(f, turn)
            adder.mesh(model, shape, palette)
            adder.model(model, "clay", (model, 0, 0, 0, 0))
            used.append(model)
    common = list(list(UnityPy.load(bl.L + "../common01").files.values())[0].files.values())[0].objects
    adder.texture("palette", palette.image(), point=True)
    adder.material("clay", "palette")
    clip, ctrl = common[motion.CLIP], common[motion.CONTROLLER]
    adder.copied("round", clip, motion.path_clip(clip.read_typetree(), "round", ROUND, ROUND_SECONDS, 180))
    for i in range(len(TRAFFIC)):
        adder.copied(f"round/{i}", ctrl, motion.controller(ctrl.read_typetree(), f"round/{i}", local("round"), offset=i / len(TRAFFIC)))
        used.append(f"round/{i}")
    return sorted({*used, "clay"})


# ---- the kitchen: tile letters as in build_level.py, plus L blender, r glass return
S1 = lambda pid: (C01, pid)
S2 = lambda pid: (C02, pid)
STATIONS = {  # letter -> (what it is, name, extra turn: the oven's front is its local +z)
    "C": (S1(5650400536228170670), "Counter", 0), "H": (S1(bl.SO["cooker"]), "Cooker", 0), "F": (S1(bl.SO["fryer"]), "FryingStation", 0),
    "M": (S1(-6907833465268447331), "Mixer", 0), "O": (S1(bl.SO["oven"]), "Oven", 180), "L": (S2(-5188812722762389711), "Blender", 0),
    "T": (S1(bl.SO["bin"]), "Bin", 0), "K": (S1(5656033059657639959), "CounterCorner", 0),
}
STATIONS.update(P=STATIONS["H"], G=STATIONS["H"], E=STATIONS["C"], Q=STATIONS["C"])
UTENSILS = {  # what stands on it: letter -> (what it is, name, the step it does)
    "H": (S1(bl.SO["pot"]), "Pot", "pot"), "P": (S1(bl.SO["pan"]), "FryPan", "pan"), "G": (S1(bl.SO["steamer"]), "Steamer", "steam"),
    "F": (S1(bl.SO["basket"]), "FrierBasket", "fry"), "M": (S1(bl.SO["bowl"]), "MixerBowl", "mix"), "L": (S2(3999100490517121638), "BlenderCup", "blend"),
}
HATCH_2 = S1(-4048824551273502956)  # its back is open: served from both sides
BOARD, CRATE, HATCH, EXTINGUISHER = S1(-8887553840048870504), S1(bl.SO["crate"]), S1(bl.SO["serving"]), S1(bl.SO["extinguisher"])
DISHES = {  # letter of the return -> (the return, its name, what is served on, the clean stack, the dirty stack)
    "R": (S1(bl.SO["plate_return"]), "PlateReturn", S1(-4847062220397295263), S1(bl.SO["plates"]), S1(8857806989590387006)),
    "r": (S2(1893755846540525618), "GlassReturn", S2(8432134487026416231), S2(-5095229361548732815), S2(-3222590336419208229)),
}


def zones(grid):
    """Which of menu.ZONES each tile belongs to, from the layout's "#!zones" map: {(c, r): index}. Not in it: what everybody uses."""
    rows = [line.split()[1] for line in open(LAYOUT, encoding="utf-8") if line.startswith("#!zones")]
    assert list(map(len, rows)) == list(map(len, grid)), "the zones' map must be as large as the kitchen's"
    return {(c, r): int(ch) - 1 for r, row in enumerate(rows) for c, ch in enumerate(row) if ch != "."}


FAR = 6  # steps at most between two crates or cookers of the same dish
COOKERS = {**{ch: step for ch, (_, _, step) in UTENSILS.items()}, "O": "bake"}


def zone_stations(grid, crates):
    """For each zone: its crates {ingredient: how many}, how many stations it has for each step, its boards and its cookers' tiles."""
    out = [(collections.Counter(), collections.Counter(), [], []) for _ in menu.ZONES]
    for (c, r), zone in zones(grid).items():
        ch, (food, does, boards, cookers) = grid[r][c], out[zone]
        food.update([crates[ch]] if ch in crates else [])
        does.update([COOKERS[ch]] if ch in COOKERS else [])
        boards += [(c, r)] if ch == "B" else []
        cookers += [(c, r)] if ch in COOKERS else []
    return out


def one_place(grid, crates):
    """Each dish has all it needs in its own zone and can't be cooked in another, not even with ingredients carried there; a zone's
    cookers stand side by side, no ingredient lies in it twice, and nothing a dish needs is far from the rest."""
    of, places = zones(grid), zone_stations(grid, crates)
    _, whole = menu.elsewhere([food for food, *_ in places])
    bad = [((c, r), ch, "belongs to no zone") for r, row in enumerate(grid) for c, ch in enumerate(row) if (ch in crates or ch in COOKERS) and (c, r) not in of]
    bad += [((0, 0), " ", f"{d} can be cooked outside its zone too") for d in whole]
    for i, (food, does, boards, cookers) in enumerate(places):
        has = lambda f: set(menu.leaves(f)) <= set(food) and {n[0] for n in menu.nodes(f)} <= set(does) | {"plate"}
        bad += [((0, 0), " ", f"{d} can't be cooked in zone {i + 1}") for d in menu.ZONES[i] if not has(menu.FOODS[d]) or not boards]
        bad += [((0, 0), " ", f"{n} crates of {f} in zone {i + 1}") for f, n in food.items() if n > 1]
        run = {cookers[0]}
        for _ in cookers:
            run |= {(c, r) for c, r in cookers if any((c + dc, r + dr) in run for dc, dr in bl.N4)}
        bad += [((c, r), grid[r][c], f"stands apart from the other cookers of zone {i + 1}") for c, r in cookers if (c, r) not in run]
    for i, (_, most) in enumerate(reach(grid, crates) if not bad else ()):
        bad += [((0, 0), " ", f"a dish of zone {i + 1} has its things {most} steps apart")] if most > FAR else []
    return bad


def reach(grid, crates):
    """For each zone, the steps between the two crates or cookers of a dish that are farthest apart: the mean over its dishes, and the most."""
    steps, of = {step: ch for ch, step in COOKERS.items()}, zones(grid)
    letter = {name: ch for ch, name in crates.items()}
    beside = lambda p: [(p[0] + dc, p[1] + dr) for dc, dr in bl.N4 if 0 <= p[0] + dc < len(grid[0]) and 0 <= p[1] + dr < len(grid) and grid[p[1] + dr][p[0] + dc] in bl.STAND]

    def walk(a, b):
        seen, edge, n = set(), set(beside(a)), 0
        while not edge & set(beside(b)):
            seen, edge, n = seen | edge, {q for p in edge for q in beside(p)} - seen, n + 1
        return n
    out = []
    for i, dishes in enumerate(menu.ZONES):
        at = collections.defaultdict(list)
        for (c, r), zone in of.items():
            if zone == i:
                at[grid[r][c]].append((c, r))
        far = []
        for d in dishes:
            f = menu.FOODS[d]
            need = [at[letter[x]] for x in set(menu.leaves(f))] + [at[steps[n[0]]] for n in menu.nodes(f) if n[0] != "plate"]
            far.append(max((min(walk(a, b) for a in x for b in y) for x in need for y in need), default=0))
        out.append((sum(far) / len(far), max(far)))
    return out


def problems(grid, crates):
    """build_level's reach check plus what build() relies on: known tiles, one start for each chef, a crate for every
    ingredient, a utensil for every step, one place for every dish, and a place to serve from and to get plates and glasses back."""
    count = collections.Counter(ch for row in grid for ch in row)
    known = set(STATIONS) | set(UTENSILS) | set(DISHES) | set(crates) | set(bl.STAND) | set("BXxNnq")
    bad = [((c, r), ch, "unknown tile") for r, row in enumerate(grid) for c, ch in enumerate(row) if ch not in known]
    bad += [((0, 0), k, f"chef {k} starts {count[k]} times") for k in "1234" if count[k] != 1]
    bad += [((0, 0), k, "missing") for k in [*UTENSILS, *DISHES, *"BXOQqTE"] if not count[k]]
    bad += [((0, 0), ch, f"unknown ingredient {name}") for ch, name in crates.items() if name not in menu.INGREDIENTS]
    bad += [((0, 0), " ", f"no crate gives {name}") for name in menu.INGREDIENTS if not any(crates.get(ch) == name for ch in count)]
    return bad + one_place(grid, crates) + bl.check_reach([row.replace("N", "X").replace("n", "x") for row in grid])


def build():
    """The scene. What it takes from our info bundle is named by own.pid_of."""
    grid, crates = bl.load_layout(LAYOUT)
    bad = problems(grid, crates)
    assert not bad, "market.txt problems:\n" + "\n".join(f"col {c} row {r} {ch!r}: {why}" for (c, r), ch, why in bad)
    H, W = len(grid), len(grid[0])
    zone = zones(grid)
    pos = lambda c, r: ((c - W // 2) * T, (H // 2 - r) * T)
    stage = Stage(bl.L)
    s, place, nm = stage.s, stage.place, stage.name
    mine = lambda name: stage.ptr(OWN, pid_of(name))
    asset = lambda f: stage.ptr(*menu.INGREDIENTS[f]) if isinstance(f, str) else mine(label(f))

    returns, passes = [], []
    for r in range(H):
        for c in range(W):
            ch, (x, z), yaw = grid[r][c], pos(c, r), bl.facing(grid, c, r) or 0
            if ch in STATIONS:
                so, name, turn = STATIONS[ch]
                place("stub", so, nm(name), x, 0.0, z, yaw + turn)
            if ch in UTENSILS:
                so, name, step = UTENSILS[ch]
                _, st = place("utensil", so, nm(name), x, 0.6, z, 0, stage.utensils)
                foods, most = menu.takes(step, menu.ZONES[zone[c, r]])  # only what its own zone cooks, so no dish can be made elsewhere
                t = s.tt(st)
                t.update(capacity=most, allowedIngredientSOs=[asset(f) for f in foods.values()], models=[], modelSOs=[])
                if step == "pan":  # a second entry for each of our foods: how it looks when it is done
                    t["models"] = [mine("in a pan/" + k) for k in foods]
                    t["models"] += [mine("in a pan/" + label(("pan", f))) for f in PAN if f in foods.values()]
                    t["allowedIngredientSOs"] += [mine(label(("pan", f))) for f in PAN if f in foods.values()]
                else:  # behind the entries the loader knows: what FoodInside.cs shows. A mixing bowl goes into the oven too
                    t["models"] = [{"m_FileID": 0, "m_PathID": 0}] * len(foods)
                    fits = lambda f: f[0] == step and set(map(menu.key, f[1:])) <= set(map(menu.key, foods.values())) or step == "mix" and f[0] == "bake" and fits(f[1])
                    t["models"] += [mine(inside_name(f, turn)) for f, _ in inside.states().values() if fits(f) for turn in inside.turns(f)]
            if ch == "B":
                place("board", BOARD, nm("ChoppingCounter"), x, 0.0, z, yaw)
            elif ch in crates:
                _, st = place("crate", CRATE, nm("Dispenser"), x, 0.0, z)  # never turned: its picture stands upright, and it gives from every side
                s.tt(st)["spawnerItemPrefabSO"] = stage.ptr(*menu.INGREDIENTS[crates[ch]])
            elif ch == "E":
                place("stub", EXTINGUISHER, nm("FireExtinguisher"), x, 1.0, z, 0, stage.utensils)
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

    # ---- the deck and the river
    (x0, z0), (x1, z1) = pos(0, 0), pos(W - 1, H - 1)
    assert abs(x0 + x1) < 1e-6 and abs(z0 + z1) < 1e-6, "the scenery is laid out round a kitchen centred on the origin"
    stage.box("colfloor", "Col_Floor", 0.0, 0.0, (W * T, 0.4, H * T), (0.0, -0.2, 0.0))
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
    stage.move(river, 0.0, WATERLINE, 0.0)
    size = lambda k: {"x": float(k), "y": float(k), "z": float(k)}

    def show(mesh, parent, x=0.0, y=0.0, z=0.0, yaw=0, scale=1.0):
        g = s.copy_subtree(plain, floor, parent)
        s.tt(g).update(m_Name=mesh, m_Layer=0)
        stage.move(g, x, y, z, yaw, size(scale))
        for c in s.components(g):
            if s.class_name(c) == "MeshFilter":
                s.tt(c)["m_Mesh"] = mine(f"scenery/{mesh}/mesh")
            elif s.class_name(c) == "MeshRenderer":
                s.tt(c).update(m_Materials=[mine("clay")], m_CastShadows=1, m_ReceiveShadows=1)

    def rocking(parent, x=0.0, z=0.0):
        g = s.copy_subtree(waves, wave, parent)
        s.tt(g).update(m_Name="afloat", m_Layer=0)
        stage.move(g, x, 0.0, z)
        return g

    show("deck", art)
    for mesh, x, y, z, yaw in ON_DECK:
        show(mesh, art, x, y, z, yaw)
    for mesh, x, z, yaw, scale in ON_WATER:
        show(mesh, river, x, 0.0, z, yaw, scale)
    for mesh, x, z, yaw, scale in AFLOAT:
        show(mesh, rocking(river, x, z), yaw=yaw, scale=scale)
    for i, mesh in enumerate(TRAFFIC):
        g = s.copy_subtree(plain, lens, river)
        s.tt(g).update(m_Name=f"traffic {i}", m_Tag=0, m_Layer=0)
        stage.move(g, *ROUND[0])
        for c in s.components(g):
            if s.class_name(c) == "Animator":
                s.tt(c).update(m_Controller=mine(f"round/{i}"), m_CullingMode=0)
        show(mesh, rocking(g))
    for so, name, x, y, z, yaw, scale in LIFE:
        place("stub", so, nm(name), x, y, z, yaw, river, size(scale))
    pond = Bundle(bl.L + WATER[0])
    tile = pond.find_go(WATER[1])[0]
    for x in (-1.5, -0.5, 0.5, 1.5):
        for z in (-1, 0, 1):
            stage.move(s.copy_subtree(pond, tile, river), x * WATER[2], 0.0, z * WATER[2], rot=pond.tt(pond.transform_of(tile))["m_LocalRotation"], scale={"x": WATER[2] / 1.2, "y": WATER[2] / 1.2, "z": 1.0})

    # ---- chefs, kill plane (what falls into the river is gone), item cap, camera
    for p in s.children(s.find_go("Chefs")[0]):
        k = s.tt(p)["m_Name"].split()[-1]
        x, z = next(pos(c, r) for r in range(H) for c in range(W) if grid[r][c] == k)
        stage.move(p, x, 0.0, z, 180)
    stage.move(s.find_go("KillPlane")[0], 0.0, -1.6, 0.0, scale={"x": 9.0, "y": 1.0, "z": 9.0})  # 10 m per unit of scale
    for c in s.components(s.find_go("LimitedQuantityItemManager")[0]):
        if "m_MaxObjects" in s.tt(c):
            s.tt(c)["m_MaxObjects"] = 120
    cam = s.find_go("MultiplayerGameCamera")[0]
    s.tt(s.transform_of(cam))["m_LocalPosition"] = {"x": 0.0, "y": 24.0, "z": -14.15}  # the kitchen fits between the order tickets and the coin and clock panels
    for c in s.components(cam):
        if s.objs[c].type.name == "MonoBehaviour" and "m_minDistance" in s.tt(c):
            s.tt(c).update(m_minDistance=36.0, m_maxDistance=37.0)
    s.delete_subtree(stage.hold)
    return s


ROUND_TIME, OPEN = 600, 8  # seconds; orders that are always on the board: a new one comes the moment one goes out
BACK = {1: 7, 2: 7, 3: 6, 4: 6}  # seconds until a plate comes back


def stars():
    grid, crates = bl.load_layout(LAYOUT)
    return menu.stars(ROUND_TIME, [(does, [menu.FOODS[d] for d in dishes]) for dishes, (_, does, *_) in zip(menu.ZONES, zone_stations(grid, crates))])


def configs():
    return {f"{n}p": dict(orderLifeTime=300, timeBetweenOrders=6, plateReturnTime=BACK[n], roundTime=ROUND_TIME, survivalTimeMultiplier=1.0,
                          **dict(zip(("m_OneStarScore", "m_TwoStarScore", "m_ThreeStarScore", "m_FourStarScore"), s))) for n, s in stars().items()}


KEY, SCENE, TEMPLATE = "FloatingMarket_1", "s_floatingmarket_1", "LevelInfo_Test_3"  # Test_3: river music and sound, a splash
MIX_STEPS = [(C02, -385554659717171633), (C02, 7346109304571033487)]  # mixing bowl, blender: known to the game only if the level lists them

SOUNDS = [*((C01, p) for p in (-747193475163104145, -8158697709655165683, 1318073991826287110, 7250502473146543171, -6455938983516773760)),  # the template's: shared, steps, voices, menu, rapids
          (C02, 2962611713216748509)]  # beach: the blender's. Without it the game reports an error each time one starts


def build_all():
    s = build()
    steps = [step for _, step, _ in STEPS.values() if step] + MIX_STEPS
    dishes = list(menu.OURS) + [so for so, _ in menu.READY.values()]
    half = [label(f[1] if len(f) == 2 and not isinstance(f[1], str) else f) for f in menu.unfinished()]
    roots = scene_roots(s) | sound_roots(bl.L + "test_level/info_test_level", TEMPLATE) | {so for so, _ in menu.READY.values()} | set(menu.INGREDIENTS.values()) | set(steps) | set(SOUNDS)
    deps, missing = bundles_for(roots | {r for _, a, b in STEPS.values() for r in (a, b) if r} | set(PLATES.values()))
    missing = [m for m in missing if m[0] != OWN]
    assert not missing, ("unresolved SOs", missing)
    os.makedirs(OUT, exist_ok=True)
    level = dict(template=TEMPLATE, key=KEY, name="Floating Market", name_zh="水上市场", scene=SCENE, recipes=dishes, configs=configs(), dependencies=sorted(deps | {"bundle47", "bundle18", "bundle158"}),
                 min_orders=OPEN, max_orders=OPEN, picture=os.path.join(bl.HERE, "picture_market.png"),
                 fields=dict(audioDirectorySOs=SOUNDS, allIngredients=list(menu.INGREDIENTS.values()), optionalRecipeMatchListItems=half, allCookingSteps=steps, inLevelAmbiences=[20]))  # 20: rapids
    pids = build_info(bl.L + "test_level/info_test_level", os.path.join(OUT, "info_" + SET), cab=CAB, set_key=SET, set_name="Floating Market", set_name_zh="水上市场", author="ManhLong",
                      uid=str(uuid.uuid5(uuid.NAMESPACE_URL, SET)), version=VERSION, levels=[level], own=(bl.L + "test_mao_v0.22/info_test_mao", own))
    relink(s, template_scene="s_dmm_1", scene_name=SCENE, set_key=SET, template_info_cab=OWN, info_cab=CAB, levelinfo_pid=pids[KEY])
    print("preload", rebuild_preload(s, drop_paths={f"archive:/{CAB.lower()}/{CAB.lower()}"}, info=f"{SET}/info_{SET}"), "deps", level["dependencies"])
    s.save(os.path.join(OUT, SCENE))
    verify(half)
    print("built", {n: f"{os.path.getsize(os.path.join(OUT, n)) / 1e6:.1f} MB" for n in sorted(os.listdir(OUT))})


def verify(half):
    """Re-open the bundles: everything the scene and the level take from the info bundle is there, with its container entry."""
    info = Bundle(os.path.join(OUT, "info_" + SET))
    s = Bundle(os.path.join(OUT, SCENE))
    ab = next(o.read_typetree() for o in info.objs.values() if o.type.name == "AssetBundle")
    shown = {e["asset"]["m_PathID"] for _, e in ab["m_Container"]}
    level = next(info.tt(p) for p in info.objs if info.class_name(p) == "LevelInfoSO")
    assert (len(level["recipes"]), len(level["optionalRecipeMatchListItems"])) == (len(menu.FOODS), len(half))
    uids = [info.tt(p)["uID"] for p in info.objs if info.class_name(p) == "CustomRecipeSO"]
    assert len(set(uids)) == len(uids) and all(770_000_000 <= u < 770_001_000 for u in uids), "uIDs"
    lost = []
    for p in info.objs:
        if info.objs[p].type.name not in ("AssetBundle", "Texture2D"):
            _ptrs(info.tt(p), lambda q: lost.append((p, q)) if q["m_FileID"] == 0 and q["m_PathID"] and q["m_PathID"] not in info.objs else None)
    assert not lost, ("dangling in the info bundle", lost[:5])
    ours, used = next(i for i, e in enumerate(s.scene.externals, 1) if e.path.endswith(CAB.lower())), set()
    for p in s.objs:
        _ptrs(s.tt(p), lambda q: used.add(q["m_PathID"]) if q["m_FileID"] == ours else None)
    assert used <= shown, ("the scene uses what the info bundle doesn't list", len(used - shown))
    print(f"OK: {len(level['recipes'])} dishes, {len(uids)} own recipes, {len(half)} unfinished plates, {len(used)} own assets in the scene")


def compile_dll():
    game = os.path.normpath(bl.L + "../../../..")
    data = "Overcooked2_Data" if sys.platform == "win32" else "Overcooked2.app/Contents/Resources/Data"
    managed, plugins = os.path.join(game, data, "Managed"), os.path.join(game, "BepInEx")
    refs = [os.path.join(managed, f) for f in os.listdir(managed) if f.endswith(".dll") and f not in ("Mono.Security.dll", "GalaxyCSharp.dll")]
    refs += [os.path.join(plugins, *p) for p in (("core", "BepInEx.dll"), ("core", "0Harmony.dll"), ("plugins", "OC2DIYLevel", "OC2DIYLevel.dll"), ("plugins", "OC2DIYLevel", "LevelEditorStub.dll"))]
    csc = [os.path.join(os.environ["WINDIR"], "Microsoft.NET/Framework/v4.0.30319/csc.exe"), "/noconfig"] if sys.platform == "win32" else ["mcs"]
    subprocess.run([*csc, "/nologo", "/nostdlib+", "/target:library", "/optimize+", "/langversion:5", "/out:" + os.path.join(OUT, "FoodInside.dll"), *["/r:" + f for f in refs], os.path.join(bl.HERE, "FoodInside.cs")], check=True)
    print("compiled", os.path.join(OUT, "FoodInside.dll"))


def main():
    menu.check()
    inside.check()
    if sys.argv[1:] == ["--check"]:
        grid, crates = bl.load_layout(LAYOUT)
        bad = problems(grid, crates)
        bl.report(grid, crates)
        for i, (mean, most) in enumerate(reach(grid, crates)):
            print(f"zone {i + 1}: {len(menu.ZONES[i])} dishes, farthest crate or cooker of a dish {mean:.1f} steps on average, {most} at most")
        parts, _ = menu.elsewhere([food for food, *_ in zone_stations(grid, crates)])
        print("a part could also be cooked in another zone, the dish could not:", *(f"{d} ({', '.join(map(menu.key, p))})" for d, p in parts.items()))
        for n, s in stars().items():
            print(f"stars, {n} players:", *s)
        print(len(menu.FOODS), "dishes;", bad or "OK")
        sys.exit(bool(bad))
    if sys.argv[1:] == ["--dll"]:
        return compile_dll()
    build_all()


if __name__ == "__main__":
    main()
