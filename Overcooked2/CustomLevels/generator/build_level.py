"""Generate the Orbit Galley level set (OC2DIYLevel) from its layout files.

Template scene: Dmm/s_dmm_1 (standard scaffold). Every placed object is a copy of a prototype GameObject
(template or another installed level) with its PseudoPrefabSO and transform rewritten. All SOs used are
in common01. Output: ../sets/orbitgalley/{info_orbitgalley, s_orbitgalley_1, s_orbitgalley_2}.
Needs Python 3 with UnityPy and Pillow (pip install UnityPy) and the installed OC2DIYLevel pack (template levels).
`python3 build_level.py --check <layout> [Recipe ...]` checks a layout without UnityPy and prints its numbers.
../probe/run.sh tests the set in the Mac game, ../../ChefBots/probe/run.ps1 -Set orbitgalley in the Windows game.
"""
import collections, hashlib, math, os, re, sys, uuid

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)  # CustomLevels: levels/ (what a kitchen is made from), sets/ (what is built)


def pack_levels():
    """The installed pack's levels folder, with a / at the end. The game is in $GAME_DIR or a Steam library, on Windows or a Mac."""
    games, steam = [os.environ.get("GAME_DIR", "")], os.path.expanduser("~/Library/Application Support/Steam")
    if sys.platform == "win32":
        import winreg
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Software\Valve\Steam") as key:
                steam = winreg.QueryValueEx(key, "SteamPath")[0]
        except OSError:
            steam = ""
    vdf = os.path.join(steam, "steamapps", "libraryfolders.vdf")
    libs = [steam]
    if os.path.isfile(vdf):
        libs += [m.replace("\\\\", "\\") for m in re.findall(r'"path"\s+"([^"]+)"', open(vdf, encoding="utf-8").read())]
    games += [os.path.join(lib, "steamapps", "common", "Overcooked! 2") for lib in libs if lib]
    for game in filter(None, games):
        levels = os.path.join(game, "BepInEx", "plugins", "OC2DIYLevel", "levels", "")
        if os.path.isdir(levels):
            return levels
    print("OC2DIYLevel pack not found: only --check works. Install it, or set GAME_DIR to the game folder.", file=sys.stderr)
    return ""


L = pack_levels()
SET, VERSION = "orbitgalley", "1.1.0"
CAB = "CAB-" + hashlib.md5(b"orbitgalley-info-v1").hexdigest()
C01 = "archive:/cab-4558fbec2b8aed34ce01f9819ecf7c45/cab-4558fbec2b8aed34ce01f9819ecf7c45"
T = 1.2  # tile
GRID = 20  # QuadGridManager.m_gridHalfSize: a station more than 20 tiles from the origin is filed under the edge cell, and no chef can use it

SO = dict(  # common01 pathIDs
    counter=-5633641102897534454, board=-7999523943952279580, cooker=6276929200619841985,
    mixer=-8285004658366262798, oven=-2258353838723449868, fryer=-7072971928414170626,
    sink=-1548288386713824842, bin=8197090847029838294, serving=370409881297467736,
    plate_return=-7799742191269854364, extinguisher=7205856299409836335, plates=2826450426259593663,
    crate=-295195595344786327, conveyor=785212793427173680, portal=4049063795034404980,
    pot=-5881047449945060250, pan=4062869523252404670, bowl=404621283281898917, basket=2799054638544945020,
    floor=644792106482203371, goo=3533823460111243639,
    steamer=3298135151877743720, corner=-4224074441724538258,
)
INGREDIENTS = dict(  # crate item SOs (common01), by the names a layout's "#!crates" line uses
    Flour=-2295011524282671699, Egg=1519280990190962054, Chocolate=63961291923453116, Honey=301736182680909778,
    Dough=-4196813212993272535, Pepperoni=2123784941232325588, Cheese=1418910359676892173, Tomato=631046597550016836,
    Lettuce=-2175138627486217559, Cucumber=-9040612660942721842, SushiFish=7880650372108764840,
    Potato=-1420141834058446389, Bun=-1105385499525096317, Meat=3020684563311488186, SushiRice=-3287366840379451525,
    Seaweed=-6615601608552832917, Nuggets=-5514611916934329741, Chicken=4818150036256072635,
    Carrot=-3416204759814629973, Prawn=936874230012993748, Tortilla=-7043663450760736620, Rice=-8670911447932211925,
    BurritoMeat=-548511595742236955, BurritoChicken=-3995039096248581708, Mushroom=8652536356244626701,
    Pasta=-497552763390992800, PastaTomato=948350769426713103, Fish=8664366297938668871,
    SushiPrawn=6143884776090497792,
)
# name: (common01 PseudoPrefabSORecipe SO, crates it needs, stations it needs).
# Stations: B board, H pot, P pan, F fryer, M mixer, O oven, G steamer. Chains decoded from the game's order assets.
RECIPES = {
    "Sushi_Fish": (9222447937072224400, "Seaweed SushiRice SushiFish", "HB"),          # rice in a pot, chopped fish
    "Sushi_Cucumber": (-835842831187487153, "Seaweed SushiRice Cucumber", "HB"),
    "Sushi_All": (-3985142011725832207, "Seaweed SushiRice SushiFish Cucumber", "HB"),
    "Sushi_PlainFish": (7349114972681198194, "SushiFish", "B"),
    "Sushi_PlainPrawn": (1101066457561862465, "SushiPrawn", "B"),
    "Pizza_Peperoni": (-942237625200613911, "Dough Tomato Cheese Pepperoni", "BO"),  # chopped dough is the base; oven
    "Pizza_Chicken": (-5424366726451763577, "Dough Tomato Cheese Chicken", "BO"),
    "Pizza_Plain": (7468613945104544087, "Dough Tomato Cheese", "BO"),
    "Burger_Plain": (-1968594672392727260, "Bun Meat", "BP"),                         # chopped meat in a pan
    "Burger_Cheese": (-6168418988507196179, "Bun Meat Cheese", "BP"),
    "Burger_LettuceTomato": (-507225720033011599, "Bun Meat Lettuce Tomato", "BP"),
    "Burger_CheeseLettuce": (-4060572479292712910, "Bun Meat Cheese Lettuce", "BP"),
    "Fry_Chips": (-2351951517835746060, "Potato", "BF"),                              # chopped, then the fryer
    "Fry_Chicken": (-8882962803728833842, "Nuggets", "BF"),
    "Fry_All": (-5642504293201538697, "Nuggets Potato", "BF"),
    "Cake_Honey": (5860914881812224388, "Flour Egg Honey", "BMO"),                    # mixer, then the bowl in the oven
    "Cake_HoneyChocolate": (-7260569617959640623, "Flour Egg Honey Chocolate", "BMO"),
    "Cake_HoneyCarrot": (-5528586695144686132, "Flour Egg Honey Carrot", "BMO"),
    "Cake_Chocolate": (-5231090352509724388, "Flour Egg Chocolate", "BMP"),          # a chocolate pancake: mixer, then a pan
    "Cake_Plain": (-6231175275979912599, "Flour Egg", "MP"),                           # a plain pancake
    "Steamed_Meat": (8589302843529647191, "Flour Meat", "BMG"),                        # mixer, then the steamer
    "Steamed_Carrot": (44520240709082599, "Flour Carrot", "BMG"),
    "Steamed_Prawns": (2269723711679987294, "Flour Prawn", "BMG"),
    "Steamed_Fish": (3468093859367167677, "Fish", "BG"),
    "Salad_Plain": (3628688913488709961, "Lettuce", "B"),
    "Salad_Tomato": (-8208909846400881277, "Lettuce Tomato", "B"),
    "Salad_Cucumber": (-5114983062033429754, "Lettuce Tomato Cucumber", "B"),
    "Burrito_Meat": (3546800536971668525, "Tortilla Rice BurritoMeat", "HBP"),        # tortilla + rice (pot) + filling (pan)
    "Burrito_Chicken": (1916475616487607672, "Tortilla Rice BurritoChicken", "HBP"),
    "Burrito_Mushroom": (-3227053103676975805, "Tortilla Rice Mushroom", "HBP"),
    "Pasta_MeatOnly": (-5013226354824635201, "Pasta BurritoMeat", "HBP"),              # pasta (pot) + topping (pan)
    "Pasta_MushroomOnly": (4006426315716773846, "Pasta Mushroom", "HBP"),
    "Pasta_TomatoOnly": (3462092867446838087, "Pasta PastaTomato", "HBP"),
    "Pasta_Marinara": (-1633385928436568349, "Pasta Prawn Fish", "HBP"),             # two toppings, two pans
}
COOKS = dict(B="board", H="pot", P="pan", F="fryer", M="mixer", O="oven", G="steamer")

LEVELS = [
    dict(scene="s_orbitgalley_1", key="OrbitGalley_1", template="LevelInfo_Test_5", name="Twin Orbit", name_zh="双轨厨房",
         layout="levels/twinorbit/layout.txt", picture="levels/twinorbit/picture.png",
         recipes=["Sushi_Fish", "Sushi_Cucumber", "Sushi_All", "Pizza_Peperoni", "Pizza_Chicken", "Pizza_Plain",
                  "Burger_Cheese", "Burger_LettuceTomato", "Burger_CheeseLettuce", "Fry_All", "Cake_HoneyChocolate",
                  "Cake_HoneyCarrot", "Cake_Chocolate", "Steamed_Meat", "Steamed_Carrot", "Steamed_Prawns"],
         plates=5, belt_speed=1.0, cam=33.0, max_orders=5,  # cam 33 frames 25 x 14 (25 was right for 19 x 11)
         config={n: dict(orderLifeTime=110, timeBetweenOrders=12, plateReturnTime=8, roundTime=300) for n in (1, 2, 3, 4)},
         # Stars for 2 players (config_2p); others scaled. Not yet re-tuned by a playtest of the 3-pod layout.
         stars={1: (250, 600, 1000, 1400), 2: (400, 900, 1500, 2100), 3: (450, 1000, 1800, 2500), 4: (500, 1100, 2000, 2800)}),
    dict(scene="s_orbitgalley_2", key="OrbitGalley_2", template="LevelInfo_Test_4", name="Rift Decks", name_zh="裂谷双甲板",
         layout="levels/riftdecks/layout.txt", picture="levels/riftdecks/picture.png",
         recipes=["Burrito_Meat", "Burrito_Chicken", "Burrito_Mushroom", "Pasta_MeatOnly", "Pasta_MushroomOnly",
                  "Pasta_TomatoOnly", "Pasta_Marinara", "Burger_Cheese", "Burger_LettuceTomato", "Burger_CheeseLettuce",
                  "Steamed_Fish", "Steamed_Prawns", "Steamed_Carrot", "Steamed_Meat", "Cake_Plain", "Cake_Chocolate",
                  "Cake_Honey", "Cake_HoneyChocolate", "Cake_HoneyCarrot", "Fry_Chips", "Fry_Chicken", "Fry_All",
                  "Salad_Tomato", "Salad_Cucumber"],
         plates=4, belt_speed=1.0, cam=36.0, max_orders=5,
         # Plates don't scale with players, so neither does their return time; more chefs get orders sooner.
         config={1: dict(orderLifeTime=160, timeBetweenOrders=20, plateReturnTime=10, roundTime=300),
                 2: dict(orderLifeTime=120, timeBetweenOrders=13, plateReturnTime=10, roundTime=300),
                 3: dict(orderLifeTime=110, timeBetweenOrders=11, plateReturnTime=10, roundTime=300),
                 4: dict(orderLifeTime=100, timeBetweenOrders=10, plateReturnTime=10, roundTime=300)},
         # Estimates, not playtested: average dish 73 points before tips; 2 players 3 stars ~15 dishes, 4 stars ~21.
         stars={1: (250, 550, 900, 1300), 2: (400, 850, 1400, 2000), 3: (450, 1000, 1650, 2350), 4: (500, 1150, 1900, 2700)}),
]


def yaw_quat(yaw):
    r = math.radians(yaw) / 2
    return {"x": 0.0, "y": math.sin(r), "z": 0.0, "w": math.cos(r)}


def load_layout(path):
    """The map (one char per 1.2 m tile; '#' lines are comments) and its crate legend: '#!crates a=Flour b=Egg ...'."""
    rows, crates = [], {}
    for line in open(path, encoding="utf-8"):
        line = line.rstrip("\n")
        if line.startswith("#!crates"):
            for item in line.split()[1:]:
                assert "=" in item, f"{path}: crate legend item {item!r} needs the form letter=Ingredient"
                crates.update([item.split("=", 1)])
        elif not line.startswith("#") and line != "":
            rows.append(line)
    w = max(len(r) for r in rows)
    return [r.ljust(w) for r in rows], crates


def facing(grid, c, r):
    """yaw so the station's front faces walkable floor (never a teleporter): 0 south, 90 west, 180 north, 270 east."""
    for dc, dr, yaw in ((0, 1, 0), (0, -1, 180), (-1, 0, 90), (1, 0, 270)):
        if 0 <= r + dr < len(grid) and 0 <= c + dc < len(grid[0]) and grid[r + dr][c + dc] in STAND:
            return yaw
    return None


def pair(grid, c, r):
    """Centre (col, row) and yaw of a 2-tile station whose second tile (lowercase) is east or south of (c, r)."""
    mate = grid[r][c].lower()
    if grid[r][c + 1:c + 2] == mate:
        ok = [f for f in (facing(grid, c, r), facing(grid, c + 1, r)) if f in (0, 180)]
        return c + 0.5, r, (ok or [0])[0]
    assert r + 1 < len(grid) and grid[r + 1][c] == mate, ("pair partner missing", c, r)
    ok = [f for f in (facing(grid, c, r), facing(grid, c, r + 1)) if f in (90, 270)]
    return c, r + 0.5, (ok or [0])[0]


def build(lv):
    from lvgen.engine import Bundle  # needs UnityPy
    grid, crates = load_layout(os.path.join(ROOT, lv["layout"]))
    H, W = len(grid), len(grid[0])
    bad = check_layout(grid, crates, lv["recipes"])
    assert not bad, lv["layout"] + " problems:\n" + "\n".join(f"col {c} row {r} {ch!r}: {why}" for (c, r), ch, why in bad)
    ing = {ch: INGREDIENTS[name] for ch, name in crates.items()}
    at = lambda c, r: grid[r][c] if 0 <= r < H and 0 <= c < W else " "
    oc, orow = W // 2, H // 2  # the kitchen is centred on the origin, inside the game's grid (see GRID)
    pos = lambda c, r: ((c - oc) * T, -(r - orow) * T)

    s = Bundle(L + "Dmm/s_dmm_1")
    conv_src = Bundle(L + "test_level/s_test_level_2")
    port_src = Bundle(L + "Dmm/s_dmm_4")

    def go_with(b, cls, so=None):
        for g in b.gameobjects():
            for c in b.components(g):
                if b.objs[c].type.name == "MonoBehaviour" and b.class_name(c) == cls:
                    if so is None or b.tt(c).get("pseudoPrefabSO", {}).get("m_PathID") == so:
                        return g
        raise KeyError((cls, so))

    # ---- prototypes (copied under a holding group, deleted at the end)
    design = s.find_go("Design")[0]
    hold = s.new_group("_protos", design, s.find_go("Utensils")[0])
    proto = {
        "stub": s.copy_subtree(s, s.find_go("Counter")[0], hold),
        "board": s.copy_subtree(s, [g for g in s.gameobjects() if s.tt(g)["m_Name"] == "ChoppingCounter"][0], hold),
        "crate": s.copy_subtree(s, go_with(s, "PseudoPrefabDispenserStub"), hold),
        "utensil": s.copy_subtree(s, go_with(s, "PseudoPrefabCookingUtensilStub"), hold),
        "serving": s.copy_subtree(s, go_with(s, "PseudoPrefabServingStationStub"), hold),
        "return": s.copy_subtree(s, go_with(s, "PseudoPrefabPlateReturnStub"), hold),
        "plates": s.copy_subtree(s, go_with(s, "PseudoPrefabCleanPlateStackStub"), hold),
        "conveyor": s.copy_subtree(conv_src, go_with(conv_src, "PseudoPrefabConveyorStub"), hold),
        "portal": s.copy_subtree(port_src, go_with(port_src, "PseudoPrefabTeleportalStub"), hold),
        "colfloor": s.copy_subtree(s, s.find_go("Col_Floor")[0], hold),
    }

    # ---- clear the template kitchen
    for grp in ("Counters", "Utensils"):
        for ch in s.children(s.find_go(grp)[0]):
            s.delete_subtree(ch)
    for ch in s.children(s.find_go("Collision")[0]):
        s.delete_subtree(ch)
    for ch in s.children(s.find_go("Ground")[0]):
        s.delete_subtree(ch)
    for name in ("Art", "Design", "Collision", "Counters", "Utensils", "Ground", "Chefs"):
        t = s.tt(s.transform_of(s.find_go(name)[0]))
        t["m_LocalPosition"] = {"x": 0.0, "y": 0.0, "z": 0.0}
    counters, utensils = s.find_go("Counters")[0], s.find_go("Utensils")[0]
    collision, ground = s.find_go("Collision")[0], s.find_go("Ground")[0]
    c01 = [i for i, e in enumerate(s.scene.externals, 1) if e.path == C01][0]
    ptr = lambda pid: {"m_FileID": c01, "m_PathID": pid}

    def stub_of(g):
        for c in s.components(g):
            if s.objs[c].type.name == "MonoBehaviour" and s.class_name(c).endswith("Stub"):
                return c
        raise KeyError(g)

    def place(kind, so, name, x, y, z, yaw=0, parent=None, scale=None, rot=None):
        g = s.copy_subtree(s, proto[kind], parent or counters)
        s.tt(g)["m_Name"] = name
        t = s.tt(s.transform_of(g))
        t["m_LocalPosition"] = {"x": round(x, 4), "y": y, "z": round(z, 4)}
        t["m_LocalRotation"] = rot or yaw_quat(yaw)
        t["m_LocalScale"] = scale or {"x": 1.0, "y": 1.0, "z": 1.0}
        st = stub_of(g)
        if so is not None:
            s.tt(st)["pseudoPrefabSO"] = ptr(so)
        return g, st

    n = {}
    def nm(base):
        n[base] = n.get(base, 0) + 1
        return f"{base} ({n[base]})"

    def solid_at(c, r):
        return at(c, r) != " "

    portals, returns, servings = {}, [], []
    for r in range(H):
        for c in range(W):
            ch = at(c, r)
            x, z = pos(c, r)
            yaw = facing(grid, c, r) or 0
            if ch in "C":
                place("stub", SO["counter"], nm("Counter"), x, 0.0, z, yaw)
            elif ch == "B":
                place("board", SO["board"], nm("ChoppingCounter"), x, 0.0, z, yaw)
            elif ch in "HP":
                place("stub", SO["cooker"], nm("Cooker"), x, 0.0, z, yaw)
                g, st = place("utensil", SO["pot" if ch == "H" else "pan"], nm("Pot" if ch == "H" else "FryPan"), x, 0.6, z, 0, utensils)
                s.tt(st).update(capacity=1, allowedIngredientSOs=[])
            elif ch == "F":
                place("stub", SO["fryer"], nm("FryingStation"), x, 0.0, z, yaw)
                g, st = place("utensil", SO["basket"], nm("FrierBasket"), x, 0.6, z, 0, utensils)
                s.tt(st).update(capacity=1, allowedIngredientSOs=[ptr(INGREDIENTS["Nuggets"]), ptr(INGREDIENTS["Potato"])])
            elif ch == "M":
                place("stub", SO["mixer"], nm("Mixer"), x, 0.0, z, yaw)
                g, st = place("utensil", SO["bowl"], nm("MixerBowl"), x, 0.6, z, 0, utensils)
                s.tt(st).update(capacity=4, allowedIngredientSOs=[])
            elif ch == "O":  # oven front is local +z
                place("stub", SO["oven"], nm("Oven"), x, 0.0, z, yaw + 180)
            elif ch == "K":  # decorative corner, no chef access needed
                place("stub", SO["corner"], nm("CounterCorner"), x, 0.0, z, 0 if solid_at(c, r + 1) else 180)
            elif ch == "G":
                place("stub", SO["cooker"], nm("Cooker"), x, 0.0, z, yaw)
                g, st = place("utensil", SO["steamer"], nm("Steamer"), x, 0.6, z, 0, utensils)
                s.tt(st).update(capacity=1, allowedIngredientSOs=[])
            elif ch == "T":
                place("stub", SO["bin"], nm("Bin"), x, 0.0, z, yaw)
            elif ch == "E":
                place("stub", SO["counter"], nm("Counter"), x, 0.0, z, yaw)
                place("stub", SO["extinguisher"], nm("FireExtinguisher"), x, 1.0, z, 0, utensils)
            elif ch == "Q":
                place("stub", SO["counter"], nm("Counter"), x, 0.0, z, yaw)
                g, st = place("plates", SO["plates"], nm("CleanPlateStack"), x, 0.593, z, 0, utensils)
                s.tt(st)["plateCount"] = lv["plates"]
            elif ch == "S":  # 2-tile sink: pivot between the tiles, long axis local x, front local +z
                pc, pr, pyaw = pair(grid, c, r)
                px, pz = pos(pc, pr)
                place("stub", SO["sink"], nm("Sink"), px, 0.0, pz, pyaw + 180)
            elif ch == "X":  # 2-tile serving hatch: same pivot rule, chef side local -z
                pc, pr, pyaw = pair(grid, c, r)
                px, pz = pos(pc, pr)
                g, st = place("serving", SO["serving"], nm("ServingStation"), px, 0.0, pz, pyaw)
                servings.append((c, r, st))
            elif ch == "R":
                g, st = place("return", SO["plate_return"], nm("PlateReturn"), x, 0.0, z, yaw)
                s.tt(st)["returnClean"] = 0
                returns.append((c, r, st))
            elif ch in BELT:
                g, st = place("conveyor", SO["conveyor"], nm("ConveyorStation"), x, 0.0, z, BELT[ch][2])  # belt moves along the prefab's local -x
                s.tt(st)["conveySpeed"] = lv["belt_speed"]
            elif ch in PORTALS:
                # the portal model faces east and sits half a tile west; against an east wall, mirror it
                g, st = place("portal", SO["portal"], nm("Teleportal"), x, 0.0, z, 180 if at(c + 1, r) not in WALK else 0)
                portals.setdefault(ch, []).append(st)
            elif ch in ing:
                g, st = place("crate", SO["crate"], nm("Dispenser"), x, 0.0, z, yaw)
                s.tt(st)["spawnerItemPrefabSO"] = ptr(ing[ch])

    # pairing / links: each pass sends its plates to the nearest plate return
    for ch, sts in portals.items():
        for a, b in ((0, 1), (1, 0)):
            s.tt(sts[a]).update(exitPortal={"m_FileID": 0, "m_PathID": sts[b]}, doubleSided=1, portalColor=PORTALS[ch])
    for c, r, st in servings:
        back = min(returns, key=lambda q: (q[0] - c) ** 2 + (q[1] - r) ** 2)[2]
        s.tt(st)["plateReturn"] = {"m_FileID": 0, "m_PathID": back}
        s.tt(st)["plateReturns"] = [{"m_FileID": 0, "m_PathID": back}]

    # ---- floors: maximal rectangles of floor-bearing tiles, row-run merge
    solid = [[at(c, r) != " " and (at(c, r) not in BELT or belt_on_floor(grid, c, r)) for c in range(W)] for r in range(H)]
    rects = rectangles(solid)
    for i, (c0, r0, c1, r1) in enumerate(rects):
        (x0, z0), (x1, z1) = pos(c0, r0), pos(c1, r1)
        cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
        w, h = (c1 - c0 + 1), (r1 - r0 + 1)
        g = s.copy_subtree(s, proto["colfloor"], collision)
        s.tt(g)["m_Name"] = f"Col_Floor ({i + 1})"
        s.tt(s.transform_of(g))["m_LocalPosition"] = {"x": cx, "y": 0.0, "z": cz}
        for comp in s.components(g):
            if s.objs[comp].type.name == "BoxCollider":
                s.tt(comp)["m_Size"] = {"x": w * T, "y": 0.4, "z": h * T}
                s.tt(comp)["m_Center"] = {"x": 0.0, "y": -0.2, "z": 0.0}
        place("stub", SO["floor"], nm("alien_floor_tile_01"), cx, -0.05, cz, parent=ground,
              rot={"x": 0.70710677, "y": 0.0, "z": 0.0, "w": 0.70710677}, scale={"x": w + 0.1, "y": h + 0.1, "z": 1.0})
    (x0, z0), (x1, z1) = pos(0, 0), pos(W - 1, H - 1)
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2  # middle of the kitchen
    place("stub", SO["goo"], "alien_gue", cx, -0.7, cz, parent=ground)

    # ---- chefs
    spawns = {ch: (c, r) for r in range(H) for c in range(W) for ch in "1234" if at(c, r) == ch}
    for p in s.children(s.find_go("Chefs")[0]):
        k = s.tt(p)["m_Name"].split()[-1]
        x, z = pos(*spawns[k])
        t = s.tt(s.transform_of(p))
        t["m_LocalPosition"] = {"x": x, "y": 0.0, "z": z}
        t["m_LocalRotation"] = yaw_quat(180)

    # ---- camera: frame the whole kitchen
    cam = s.find_go("MultiplayerGameCamera")[0]
    s.tt(s.transform_of(cam))["m_LocalPosition"] = {"x": cx + 0.4, "y": 24.0, "z": cz - 12.5}
    for comp in s.components(cam):
        if s.objs[comp].type.name == "MonoBehaviour" and "m_minDistance" in s.tt(comp):
            s.tt(comp).update(m_minDistance=lv["cam"], m_maxDistance=lv["cam"] + 1.0)

    s.delete_subtree(hold)
    return s, (W, H)


def belt_on_floor(grid, c, r):
    """A belt tile gets floor only where it is part of a pod's wall line: a non-belt tile beside it across the belt."""
    at = lambda c, r: grid[r][c] if 0 <= r < len(grid) and 0 <= c < len(grid[0]) else " "
    dc, dr, _ = BELT[at(c, r)]
    return any(at(c + sc, r + sr) not in " " + "".join(BELT) for sc, sr in ((dr, dc), (-dr, -dc)))


N4 = ((1, 0), (-1, 0), (0, 1), (0, -1))


def flood(grid, starts, portals=True):
    """Walkable tiles a chef can reach from `starts` (teleporters link their pair unless portals=False)."""
    H, W = len(grid), len(grid[0])
    at = lambda c, r: grid[r][c] if 0 <= r < H and 0 <= c < W else " "
    seen, stack = set(), list(starts)
    while stack:
        c, r = p = stack.pop()
        if p in seen:
            continue
        seen.add(p)
        nxt = [(c + dc, r + dr) for dc, dr in N4]
        if portals and at(c, r) in PORTALS:
            nxt += [(cc, rr) for rr in range(H) for cc in range(W) if at(cc, rr) == at(c, r)]
        stack += [q for q in nxt if at(*q) in WALK and q not in seen]
    return seen


def check_reach(grid):
    """Every station must have an orthogonal floor tile that chef 1 can walk to (teleporters link their pair), and
    every other chef must be able to walk to chef 1. Returns the list of problems; build() refuses a layout that has any."""
    H, W = len(grid), len(grid[0])
    at = lambda c, r: grid[r][c] if 0 <= r < H and 0 <= c < W else " "
    spawns = sorted(((at(c, r), (c, r)) for r in range(H) for c in range(W) if at(c, r) in "1234"))
    seen = flood(grid, [p for _, p in spawns[:1]])
    bad = [(p, k, "this chef can't walk to chef 1") for k, p in spawns[1:] if p not in seen]
    stand = lambda p: p in seen and at(*p) in STAND  # a chef on a portal tile is teleported away
    touches = lambda c, r, n4=N4: any(stand((c + dc, r + dr)) for dc, dr in n4)
    bad += [((c, r), at(c, r), "floor not reachable") for r in range(H) for c in range(W) if at(c, r) in WALK and (c, r) not in seen]
    for r in range(H):
        for c in range(W):
            ch = at(c, r)
            if ch in WALK or ch in " Kxs":  # corners are decor; a pair is checked from its first tile
                continue
            if ch in BELT:
                dc, dr, _ = BELT[ch]
                fed = any(at(c - ec, r - er) in BELT and BELT[at(c - ec, r - er)][:2] == (ec, er) for ec, er in N4)
                if not fed and not touches(c, r):
                    bad.append(((c, r), ch, "belt entry has no reachable floor"))
                if at(c + dc, r + dr) == " ":
                    bad.append(((c, r), ch, "belt runs into the void"))
                elif at(c + dc, r + dr) == "K":
                    bad.append(((c, r), ch, "belt runs into a corner (decor holds nothing)"))
                continue
            if ch in "SX":  # 2-tile pair: needs a chef spot along its long side
                horiz = at(c + 1, r) == ch.lower()
                if not horiz and at(c, r + 1) != ch.lower():
                    bad.append(((c, r), ch, "pair partner missing (lowercase tile east or south)"))
                    continue
                tiles, sides = ([(c, r), (c + 1, r)], ((0, 1), (0, -1))) if horiz else ([(c, r), (c, r + 1)], ((1, 0), (-1, 0)))
                if not any(touches(*t, n4=sides) for t in tiles):
                    bad.append(((c, r), ch, "pair has no reachable long side"))
            elif not touches(c, r):
                bad.append(((c, r), ch, "no reachable side"))
    return bad


def check_layout(grid, crates, recipes=()):
    """check_reach plus what the rest of build() relies on: known tiles, the crate legend, one spawn per chef,
    paired teleporters, the game's grid size, and the crates and stations every recipe needs."""
    H, W = len(grid), len(grid[0])
    tiles = set(WALK) | set(STATIONS) | set(BELT) | {" "}
    count = collections.Counter(ch for row in grid for ch in row)
    bad = []
    for ch, name in crates.items():
        if len(ch) != 1 or ch in tiles:
            bad.append(((0, 0), ch, "crate letter is already a tile"))
        if name not in INGREDIENTS:
            bad.append(((0, 0), ch, f"unknown ingredient {name} (see INGREDIENTS)"))
    bad += [((c, r), ch, "unknown tile") for r, row in enumerate(grid) for c, ch in enumerate(row) if ch not in tiles and ch not in crates]
    at = lambda c, r: grid[r][c] if 0 <= r < H and 0 <= c < W else " "
    bad += [((c, r), ch, f"second tile without its {ch.upper()} west or north of it") for r in range(H) for c in range(W)
            if (ch := at(c, r)) in "sx" and at(c - 1, r) != ch.upper() and at(c, r - 1) != ch.upper()]
    bad += [((c, r), ch, "pair has two second tiles") for r in range(H) for c in range(W)
            if (ch := at(c, r)) in "SX" and at(c + 1, r) == ch.lower() and at(c, r + 1) == ch.lower()]
    bad += [((0, 0), k, f"chef spawn {k} appears {count[k]} times") for k in "1234" if count[k] != 1]
    bad += [((0, 0), p, f"teleporter {p} appears {count[p]} times (needs a pair)") for p in PORTALS if count[p] not in (0, 2)]
    bad += [((0, 0), ch, f"no {why}") for ch, why in (("X", "pass"), ("R", "plate return"), ("Q", "clean plates"), ("S", "sink")) if not count[ch]]
    if max(W // 2, W - 1 - W // 2, H // 2, H - 1 - H // 2) > GRID:
        bad.append(((0, 0), " ", f"{W} x {H} is bigger than the game's grid ({2 * GRID + 1} x {2 * GRID + 1} tiles)"))
    have = {crates.get(ch) for ch in count}
    for name in recipes:
        if name not in RECIPES:
            bad.append(((0, 0), " ", f"unknown recipe {name}"))
            continue
        _, needs, kit = RECIPES[name]
        bad += [((0, 0), " ", f"{name} needs a {i} crate") for i in needs.split() if i not in have]
        bad += [((0, 0), k, f"{name} needs a {COOKS[k]}") for k in kit if not count[k]]
    return bad + check_reach(grid)


def report(grid, crates):
    """The numbers a designer compares layouts by: stations, islands, gaps between them and walking distances."""
    H, W = len(grid), len(grid[0])
    at = lambda c, r: grid[r][c] if 0 <= r < H and 0 <= c < W else " "
    count = collections.Counter(ch for row in grid for ch in row)
    names = dict(B="board", H="pot", P="pan", G="steamer", F="fryer", M="mixer", O="oven", S="sink", X="pass",
                 R="plate return", Q="clean plates", T="bin", E="extinguisher", C="counter", K="corner")
    print(f"size {W} x {H} tiles ({W * T:.1f} x {H * T:.1f} m), floor tiles {sum(count[ch] for ch in STAND)}")
    print("stations: " + ", ".join(f"{names[k]} {count[k]}" for k in names if count[k]) +
          f", belt {sum(count[b] for b in BELT)}, teleporter pairs {sum(count[p] == 2 for p in PORTALS)}")
    print("crates: " + ", ".join(f"{crates[ch]} {count[ch]}" for ch in crates if count[ch]))
    # islands: floor joined by walking only (no teleporters)
    ids, isl = {}, {}
    for r in range(H):
        for c in range(W):
            if at(c, r) in WALK and (c, r) not in isl:
                ids[len(ids) + 1] = (c, r)
                isl.update(dict.fromkeys(flood(grid, [(c, r)], portals=False), len(ids)))
    for n in sorted(ids):
        tiles = [p for p, k in isl.items() if k == n]
        sides = {(c + dc, r + dr) for c, r in tiles for dc, dr in N4}  # stations a chef here can use (a pair by its first tile)
        sides = {(c - (at(c - 1, r) == at(c, r).upper()), r - (at(c - 1, r) != at(c, r).upper())) if at(c, r) in "sx" else (c, r)
                 for c, r in sides}
        near = collections.Counter(at(*p) for p in sides)
        has = ", ".join(f"{names[k]} {v}" for k, v in near.items() if k in names and k not in "CKTE")
        crate_n = sum(v for k, v in near.items() if k in crates)
        spawn = "".join(sorted(at(*p) for p in tiles if at(*p) in "1234"))
        port = "".join(sorted(at(*p) for p in tiles if at(*p) in PORTALS))
        print(f"island {n}: {len(tiles)} tiles, spawns {spawn or '-'}, teleporters {port or '-'}, crate sides {crate_n}; {has}")
    # straight-line hops between islands: tiles in between (void + stations); 5 tiles = 6 m centre to centre
    hops = {}
    for (c, r), a in isl.items():
        for dc, dr in N4:
            k, void = 1, 0
            while 0 <= c + dc * k < W and 0 <= r + dr * k < H and at(c + dc * k, r + dr * k) not in WALK:
                void += at(c + dc * k, r + dr * k) == " "
                k += 1
            q = (c + dc * k, r + dr * k)
            if q in isl and isl[q] != a and void:
                key = tuple(sorted((a, isl[q])))
                hops[key] = min(hops.get(key, (99, 99)), (k - 1, void))
    for (a, b), (between, void) in sorted(hops.items()):
        print(f"hop island {a} <-> {b}: {between} tiles between floors ({void} void), {(between + 1) * T:.1f} m")
    # walking distances in tiles (teleporters count 1 step)
    def dist_from(chars):
        starts = [(c + dc, r + dr) for r in range(H) for c in range(W) if at(c, r) in chars for dc, dr in N4
                  if at(c + dc, r + dr) in STAND]
        d, todo = {p: 0 for p in starts}, collections.deque(starts)
        while todo:
            c, r = p = todo.popleft()
            nxt = [(c + dc, r + dr) for dc, dr in N4]
            if at(c, r) in PORTALS:
                nxt += [(cc, rr) for rr in range(H) for cc in range(W) if at(cc, rr) == at(c, r) and (cc, rr) != p]
            for q in nxt:
                if at(*q) in WALK and q not in d:
                    d[q] = d[p] + 1
                    todo.append(q)
        return d

    def gap(chars, d):
        best = [min((d.get((c + dc, r + dr), 999) for dc, dr in N4), default=999)
                for r in range(H) for c in range(W) if at(c, r) in chars]
        return min(best, default=None), max(best, default=None)
    to_pass, to_board, to_sink = dist_from("X"), dist_from("B"), dist_from("S")
    print("to the nearest pass (min/max over stations): " + ", ".join(
        f"{names[k]} {gap(k, to_pass)[0]}/{gap(k, to_pass)[1]}" for k in "HPGFMOSQ" if count[k]))
    worst = sorted(((gap(ch, to_board)[1], crates[ch]) for ch in crates if count[ch]), reverse=True)[:4]
    print("farthest crates from a board: " + ", ".join(f"{n} {d}" for d, n in worst) +
          f"; plate return to sink {gap('R', to_sink)[0]}")


def rectangles(solid):
    H, W = len(solid), len(solid[0])
    used = [[False] * W for _ in range(H)]
    out = []
    for r in range(H):
        c = 0
        while c < W:
            if solid[r][c] and not used[r][c]:
                c1 = c
                while c1 + 1 < W and solid[r][c1 + 1] and not used[r][c1 + 1]:
                    c1 += 1
                r1 = r
                while r1 + 1 < H and all(solid[r1 + 1][k] and not used[r1 + 1][k] for k in range(c, c1 + 1)):
                    r1 += 1
                for rr in range(r, r1 + 1):
                    for k in range(c, c1 + 1):
                        used[rr][k] = True
                out.append((c, r, c1, r1))
                c = c1 + 1
            else:
                c += 1
    return out


WALK = ".1234@&%$"
STAND = ".1234"
PORTALS = {"@": 6, "&": 3, "%": 4, "$": 1}  # pair char -> portalColor (6 purple, 3 orange, 4 green, 1 blue)
BELT = {">": (1, 0, 180), "<": (-1, 0, 0), "^": (0, -1, 90), "v": (0, 1, 270)}  # (dcol, drow, yaw): items move along local -x
STATIONS = "CKBHPGFMOSsXxRTEQ"


def cfg(lv, n):
    a, b, c, d = lv["stars"][n]
    return dict(lv["config"][n], survivalTimeMultiplier=1.0, m_OneStarScore=a, m_TwoStarScore=b, m_ThreeStarScore=c,
                m_FourStarScore=d)


def self_check():
    assert check_reach(["ab.", "C1."]) == [((0, 0), "a", "no reachable side")]  # boxed-in crate
    assert check_reach([".1>  "]) == [((2, 0), ">", "belt runs into the void")]
    assert ((1, 1), "S", "pair has no reachable long side") in check_reach(["CCCC", "1SsC", "CCCC"])
    assert check_reach(["C@.1@"]) == [((0, 0), "C", "no reachable side")]
    assert check_reach(["1.C 2"]) == [((4, 0), "2", "this chef can't walk to chef 1"), ((4, 0), "2", "floor not reachable")]
    ok = ["XxRSsQ", "a1234.", "......"]
    assert check_layout(ok, {"a": "Lettuce"}, ["Salad_Plain"]) == [((0, 0), "B", "Salad_Plain needs a board")]
    assert ((0, 1), "a", "unknown tile") in check_layout(ok, {}, [])
    assert ((0, 0), "@", "teleporter @ appears 1 times (needs a pair)") in check_layout([ok[0], ok[1], "@....."], {"a": "Egg"})
    assert ((0, 0), " ", "Salad_Tomato needs a Tomato crate") in check_layout(ok, {"a": "Lettuce"}, ["Salad_Tomato"])
    assert all(set(RECIPES[r][1].split()) <= set(INGREDIENTS) for r in RECIPES)
    assert ((1, 1), "x", "second tile without its X west or north of it") in check_layout([ok[0], "1x234.", ok[2]], {})
    assert ((2, 0), "X", "pair has two second tiles") in check_layout(["SsXxRQ", "12x34.", "......"], {})
    assert check_reach([".1>K"]) == [((2, 0), ">", "belt runs into a corner (decor holds nothing)")]


def check_file(path, recipes):
    grid, crates = load_layout(path)
    lv = [lv for lv in LEVELS if os.path.realpath(os.path.join(ROOT, lv["layout"])) == os.path.realpath(path)]
    recipes = recipes or (lv[0]["recipes"] if lv else [])
    if not recipes:
        print("WARNING: no recipes checked (not a layout in LEVELS; name recipes after the path)")
    bad = check_layout(grid, crates, recipes)
    for (c, r), ch, why in bad:
        print(f"PROBLEM col {c} row {r} {ch!r}: {why}")
    report(grid, crates)
    print(f"recipes {len(recipes)}; " + ("OK" if not bad else f"{len(bad)} problems"))
    return not bad


def main():
    self_check()
    if sys.argv[1:2] == ["--check"]:
        sys.exit(0 if check_file(sys.argv[2], sys.argv[3:]) else 1)
    from lvgen.info import build_info  # these need UnityPy
    from lvgen.scene import relink, rebuild_preload
    from lvgen.deps import bundles_for, scene_roots
    out = os.path.join(ROOT, "sets", SET)
    os.makedirs(out, exist_ok=True)
    c01cab = "cab-4558fbec2b8aed34ce01f9819ecf7c45"
    built, infos = [], []
    for lv in LEVELS:
        s, (W, H) = build(lv)
        deps, missing = bundles_for(scene_roots(s) | {(c01cab, RECIPES[r][0]) for r in lv["recipes"]})
        deps.add("bundle47")
        missing = [m for m in missing if "5532a29" not in m[0]]
        assert not missing, (lv["scene"], "unresolved SOs", missing)
        print(lv["scene"], W, "x", H, "deps", sorted(deps))
        built.append(s)
        infos.append(dict(template=lv["template"], key=lv["key"], name=lv["name"], name_zh=lv["name_zh"], scene=lv["scene"],
                          recipes=[(c01cab, RECIPES[r][0]) for r in lv["recipes"]], configs={f"{n}p": cfg(lv, n) for n in (1, 2, 3, 4)},
                          dependencies=sorted(deps), max_orders=lv["max_orders"],
                          picture=lv["picture"] and os.path.join(ROOT, lv["picture"])))
    pids = build_info(L + "test_level/info_test_level", os.path.join(out, "info_" + SET), cab=CAB, set_key=SET,
                      set_name="Orbit Galley", set_name_zh="轨道厨房", author="ManhLong",
                      uid=str(uuid.uuid5(uuid.NAMESPACE_URL, "orbitgalley")), version=VERSION, levels=infos)
    for lv, s in zip(LEVELS, built):
        relink(s, template_scene="s_dmm_1", scene_name=lv["scene"], set_key=SET,
               template_info_cab="cab-5532a29ff4f336d166080004ecfe83a7", info_cab=CAB, levelinfo_pid=pids[lv["key"]])
        print(lv["scene"], "preload", rebuild_preload(s, drop_paths={"archive:/%s/%s" % (CAB.lower(), CAB.lower())}))
        s.save(os.path.join(out, lv["scene"]))
    print("built", sorted(os.listdir(out)))


if __name__ == "__main__":
    main()
