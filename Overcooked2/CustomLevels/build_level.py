"""Generate the Orbit Galley level set from layout.txt.

Template scene: Dmm/s_dmm_1 (standard scaffold). Every placed object is a copy of a prototype GameObject
(template or another installed level) with its PseudoPrefabSO and transform rewritten. All SOs used are
in common01. Output: orbitgalley/{info_orbitgalley, s_orbitgalley_1} next to this file.
Needs Python 3 with UnityPy and Pillow (pip install UnityPy) and the installed OC2DIYLevel pack (template levels).
SHOT=<png> sets the level-select picture. probe/run.sh installs the set and tests it in the Mac game.
"""
import hashlib, math, os, sys, uuid
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from lvgen.engine import Bundle
from lvgen.info import build_info
from lvgen.scene import relink, rebuild_preload
from lvgen.deps import bundles_for, scene_roots

HERE = os.path.dirname(os.path.abspath(__file__))
L = "/Users/dev/Library/Application Support/Steam/steamapps/common/Overcooked! 2/BepInEx/plugins/OC2DIYLevel/levels/"
SET, SCENE = "orbitgalley", "s_orbitgalley_1"
CAB = "CAB-" + hashlib.md5(b"orbitgalley-info-v1").hexdigest()
C01 = "archive:/cab-4558fbec2b8aed34ce01f9819ecf7c45/cab-4558fbec2b8aed34ce01f9819ecf7c45"
T = 1.2  # tile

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
ING = dict(  # crate letter -> ingredient SO (common01)
    a=-2295011524282671699, b=1519280990190962054, c=63961291923453116, d=301736182680909778,
    e=-4196813212993272535, f=2123784941232325588, g=1418910359676892173, h=631046597550016836,
    i=-2175138627486217559, j=-9040612660942721842, k=7880650372108764840, l=-1420141834058446389,
    m=-1105385499525096317, n=3020684563311488186, o=-3287366840379451525, p=-6615601608552832917,
    q=-5514611916934329741,  # chicken nuggets
    r=4818150036256072635, t=-3416204759814629973, u=936874230012993748,  # chicken (pizza), carrot, prawn
)
assert not set(ING) & set("sx"), "s/x are the second tiles of the sink and hatch"
RECIPES = [  # common01 PseudoPrefabSORecipe SOs only (a CustomRecipeSO breaks FastInit). Ingredients decoded from the game's order assets.
    9222447937072224400,   # Sushi_Fish (seaweed, rice in pot, chopped fish)            -- Pass
    -835842831187487153,   # Sushi_Cucumber (seaweed, rice, chopped cucumber)           -- Pass
    -3985142011725832207,  # Sushi_All (seaweed, rice, fish, cucumber)                  -- Pass
    -942237625200613911,   # Pizza_Peperoni (dough, tomato, cheese, pepperoni; oven)    -- Pass, tomato+cheese belted from the Grill
    -5424366726451763577,  # Pizza_Chicken (dough, tomato, cheese, chicken; oven)       -- Pass
    7468613945104544087,   # Pizza_Plain (dough, tomato, cheese; oven)                  -- Pass
    -6168418988507196179,  # Burger_Cheese (bun, meat in pan, cheese)                   -- Grill
    -507225720033011599,   # Burger_LettuceTomato (bun, meat, lettuce, tomato)          -- Grill
    -4060572479292712910,  # Burger_CheeseLettuce (bun, meat, cheese, lettuce)          -- Grill
    -5642504293201538697,  # Fry_All (nuggets + chips, fryer)                           -- Grill
    -7260569617959640623,  # Cake_HoneyChocolate (flour, egg, honey, chocolate; mixer -> bowl in oven)  -- Bakery
    -5528586695144686132,  # Cake_HoneyCarrot (flour, egg, honey, carrot; mixer -> oven)                -- Bakery
    -5231090352509724388,  # "Cake_Chocolate" = chocolate pancake (flour, egg, chocolate; mixer -> pan) -- Bakery
    8589302843529647191,   # Steamed_Meat (flour, meat; mixer -> steamer)               -- Bakery
    44520240709082599,     # Steamed_Carrot (flour, carrot; mixer -> steamer)           -- Bakery
    2269723711679987294,   # Steamed_Prawns (flour, prawn; mixer -> steamer)            -- Bakery
]


def yaw_quat(yaw):
    r = math.radians(yaw) / 2
    return {"x": 0.0, "y": math.sin(r), "z": 0.0, "w": math.cos(r)}


def load_layout():
    rows = [l.rstrip("\n") for l in open(os.path.join(HERE, "layout.txt")) if not l.startswith("#")]
    rows = [r for r in rows if r.strip("\n") != ""]
    w = max(len(r) for r in rows)
    return [r.ljust(w) for r in rows]


def build():
    grid = load_layout()
    H, W = len(grid), len(grid[0])
    bad = check_reach(grid)
    assert not bad, "layout problems:\n" + "\n".join(f"col {c} row {r} {ch!r}: {why}" for (c, r), ch, why in bad)
    at = lambda c, r: grid[r][c] if 0 <= r < H and 0 <= c < W else " "
    walk = lambda ch: ch in STAND  # a station never faces a teleporter tile
    pos = lambda c, r: (c * T, -r * T)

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

    def facing(c, r):
        """yaw so the station's front faces walkable floor: 0 south, 90 west, 180 north, 270 east."""
        for dc, dr, yaw in ((0, 1, 0), (0, -1, 180), (-1, 0, 90), (1, 0, 270)):
            if walk(at(c + dc, r + dr)):
                return yaw
        return 0

    n = {}
    def nm(base):
        n[base] = n.get(base, 0) + 1
        return f"{base} ({n[base]})"

    def solid_at(c, r):
        return at(c, r) != " "

    def pair(c, r):
        """Centre and yaw of a 2-tile station whose second tile (lowercase) is east or south of (c, r)."""
        mate = at(c, r).lower()
        if at(c + 1, r) == mate:
            return (c + 0.5) * T, -r * T, facing(c, r) if facing(c, r) in (0, 180) else facing(c + 1, r)
        assert at(c, r + 1) == mate, ("pair partner missing", c, r)
        return c * T, -(r + 0.5) * T, facing(c, r) if facing(c, r) in (90, 270) else facing(c, r + 1)

    portals, returns, servings = {}, [], []
    for r in range(H):
        for c in range(W):
            ch = at(c, r)
            x, z = pos(c, r)
            yaw = facing(c, r)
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
                s.tt(st).update(capacity=1, allowedIngredientSOs=[ptr(ING["q"]), ptr(ING["l"])])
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
                s.tt(st)["plateCount"] = PLATES
            elif ch == "S":  # 2-tile sink: pivot between the tiles, long axis local x, front local +z
                px, pz, pyaw = pair(c, r)
                place("stub", SO["sink"], nm("Sink"), px, 0.0, pz, pyaw + 180)
            elif ch == "X":  # 2-tile serving hatch: same pivot rule, chef side local -z
                px, pz, pyaw = pair(c, r)
                g, st = place("serving", SO["serving"], nm("ServingStation"), px, 0.0, pz, pyaw)
                servings.append(st)
            elif ch == "R":
                g, st = place("return", SO["plate_return"], nm("PlateReturn"), x, 0.0, z, yaw)
                s.tt(st)["returnClean"] = 0
                returns.append(st)
            elif ch in BELT:
                g, st = place("conveyor", SO["conveyor"], nm("ConveyorStation"), x, 0.0, z, BELT[ch][2])  # belt moves along the prefab's local -x
                s.tt(st)["conveySpeed"] = CONVEYOR_SPEED
            elif ch in PORTALS:
                g, st = place("portal", SO["portal"], nm("Teleportal"), x, 0.0, z, 0)
                portals.setdefault(ch, []).append(st)
            elif ch in ING:
                g, st = place("crate", SO["crate"], nm("Dispenser"), x, 0.0, z, yaw)
                s.tt(st)["spawnerItemPrefabSO"] = ptr(ING[ch])

    # pairing / links
    assert len(servings) == 1 and len(returns) == 1, (len(servings), len(returns))
    for ch, sts in portals.items():
        assert len(sts) == 2, (ch, len(sts))
        for a, b in ((0, 1), (1, 0)):
            s.tt(sts[a]).update(exitPortal={"m_FileID": 0, "m_PathID": sts[b]}, doubleSided=1, portalColor=PORTALS[ch])
    for st in servings:
        s.tt(st)["plateReturn"] = {"m_FileID": 0, "m_PathID": returns[0]}
        s.tt(st)["plateReturns"] = [{"m_FileID": 0, "m_PathID": returns[0]}]

    # ---- floors: maximal rectangles of floor-bearing tiles, row-run merge
    solid = [[at(c, r) != " " and (at(c, r) not in BELT or belt_on_floor(grid, c, r)) for c in range(W)] for r in range(H)]
    rects = rectangles(solid)
    for i, (c0, r0, c1, r1) in enumerate(rects):
        cx, cz = (c0 + c1) / 2 * T, -(r0 + r1) / 2 * T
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
    place("stub", SO["goo"], "alien_gue", (W - 1) / 2 * T, -0.7, -(H - 1) / 2 * T, parent=ground)

    # ---- chefs
    spawns = {ch: (c, r) for r in range(H) for c in range(W) for ch in "1234" if at(c, r) == ch}
    for p in s.children(s.find_go("Chefs")[0]):
        k = s.tt(p)["m_Name"].split()[-1]
        c, r = spawns[k]
        t = s.tt(s.transform_of(p))
        t["m_LocalPosition"] = {"x": c * T, "y": 0.0, "z": -r * T}
        t["m_LocalRotation"] = yaw_quat(180)

    # ---- camera: frame the whole kitchen
    cam = s.find_go("MultiplayerGameCamera")[0]
    cx, cz = (W - 1) / 2 * T, -(H - 1) / 2 * T
    s.tt(s.transform_of(cam))["m_LocalPosition"] = {"x": cx + 0.4, "y": 24.0, "z": cz - 12.5}
    for comp in s.components(cam):
        if s.objs[comp].type.name == "MonoBehaviour" and "m_minDistance" in s.tt(comp):
            s.tt(comp).update(m_minDistance=CAM_DIST, m_maxDistance=CAM_DIST + 1.0)

    s.delete_subtree(hold)
    return s, (W, H)


def belt_on_floor(grid, c, r):
    """A belt tile gets floor only where it is part of a pod's wall line: a non-belt tile beside it across the belt."""
    at = lambda c, r: grid[r][c] if 0 <= r < len(grid) and 0 <= c < len(grid[0]) else " "
    dc, dr, _ = BELT[at(c, r)]
    return any(at(c + sc, r + sr) not in " " + "".join(BELT) for sc, sr in ((dr, dc), (-dr, -dc)))


def check_reach(grid):
    """Every station must have an orthogonal floor tile reachable from a spawn (teleporters link their pair).
    Returns the list of problems; build() refuses a layout that has any."""
    H, W = len(grid), len(grid[0])
    at = lambda c, r: grid[r][c] if 0 <= r < H and 0 <= c < W else " "
    N4 = ((1, 0), (-1, 0), (0, 1), (0, -1))
    seen, stack = set(), [(c, r) for r in range(H) for c in range(W) if at(c, r) in "12"]  # 2-player spawns
    while stack:
        c, r = p = stack.pop()
        if p in seen:
            continue
        seen.add(p)
        nxt = [(c + dc, r + dr) for dc, dr in N4]
        if at(c, r) in PORTALS:
            nxt += [(cc, rr) for rr in range(H) for cc in range(W) if at(cc, rr) == at(c, r)]
        stack += [q for q in nxt if at(*q) in WALK and q not in seen]
    stand = lambda p: p in seen and at(*p) in STAND  # a chef on a portal tile is teleported away
    touches = lambda c, r, n4=N4: any(stand((c + dc, r + dr)) for dc, dr in n4)
    bad = [((c, r), at(c, r), "floor not reachable") for r in range(H) for c in range(W) if at(c, r) in WALK and (c, r) not in seen]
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
                continue
            if ch in "SX":  # 2-tile pair: needs a chef spot along its long side
                horiz = at(c + 1, r) == ch.lower()
                tiles, sides = ([(c, r), (c + 1, r)], ((0, 1), (0, -1))) if horiz else ([(c, r), (c, r + 1)], ((1, 0), (-1, 0)))
                if not any(touches(*t, n4=sides) for t in tiles):
                    bad.append(((c, r), ch, "pair has no reachable long side"))
            elif not touches(c, r):
                bad.append(((c, r), ch, "no reachable side"))
    return bad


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


WALK = ".1234@&"
STAND = ".1234"
PORTALS = {"@": 6, "&": 3}  # pair char -> portalColor (6 purple, 3 orange)
BELT = {">": (1, 0, 180), "<": (-1, 0, 0), "^": (0, -1, 90), "v": (0, 1, 270)}  # (dcol, drow, yaw): items move along local -x
PLATES = 5
CONVEYOR_SPEED = 1.0
CAM_DIST = 33.0  # frames the 25 x 14 kitchen (25 was right for 19 x 11)
ROUND = 300
# Stars for 2 players (config_2p); others scaled. Not yet re-tuned by a playtest of the 3-pod layout.
STARS = {1: (0, 250, 600, 1000, 1400), 2: (0, 400, 900, 1500, 2100), 3: (0, 450, 1000, 1800, 2500), 4: (0, 500, 1100, 2000, 2800)}

if __name__ == "__main__":
    assert check_reach(["ab.", "C1."]) == [((0, 0), "a", "no reachable side")]  # self-check: boxed-in crate
    assert check_reach([".1>  "]) == [((2, 0), ">", "belt runs into the void")]
    assert ((1, 1), "S", "pair has no reachable long side") in check_reach(["CCCC", "1SsC", "CCCC"])
    assert check_reach(["C@.1@"]) == [((0, 0), "C", "no reachable side")]
    s, (W, H) = build()
    out = os.path.join(HERE, SET)
    os.makedirs(out, exist_ok=True)
    C01cab = "cab-4558fbec2b8aed34ce01f9819ecf7c45"
    deps, missing = bundles_for(scene_roots(s) | {(C01cab, r) for r in RECIPES})
    deps.add("bundle47")
    print("deps", sorted(deps), "unresolved", [m for m in missing if "5532a29" not in m[0]])

    def cfg(n):
        _, a, b, c, d = STARS[n]
        return dict(orderLifeTime=110, timeBetweenOrders=12, plateReturnTime=8, survivalTimeMultiplier=1.0,
                    roundTime=ROUND, m_OneStarScore=a, m_TwoStarScore=b, m_ThreeStarScore=c, m_FourStarScore=d)
    r = build_info(L + "test_level/info_test_level", os.path.join(out, "info_" + SET), cab=CAB, set_key=SET,
                   set_name="Orbit Galley", set_name_zh="轨道厨房", author="ManhLong",
                   uid=str(uuid.uuid5(uuid.NAMESPACE_URL, "orbitgalley")), version="1.0.0",
                   level_key="OrbitGalley_1", level_name="Twin Orbit", level_name_zh="双轨厨房",
                   scene_name=SCENE, recipes=[(1, x) for x in RECIPES],
                   configs={f"{k}p": cfg(k) for k in (1, 2, 3, 4)}, dependencies=sorted(deps), max_orders=5,
                   screenshot_png=os.environ.get("SHOT"))
    relink(s, template_scene="s_dmm_1", scene_name=SCENE, set_key=SET,
           template_info_cab="cab-5532a29ff4f336d166080004ecfe83a7", info_cab=CAB, levelinfo_pid=r["levelinfo_pid"])
    print("preload", rebuild_preload(s, drop_paths={"archive:/%s/%s" % (CAB.lower(), CAB.lower())}))
    s.save(os.path.join(out, SCENE))
    print("built", W, "x", H, os.listdir(out))
