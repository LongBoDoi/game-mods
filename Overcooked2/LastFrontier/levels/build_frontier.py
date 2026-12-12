"""Generate The Last Frontier level set (OC2DIYLevel) from homestead.txt, greenvale.txt, meadow.txt, festival.txt and coast.txt.

Reuses the CustomLevels generator (build_level.py + lvgen, imported, never edited): same template scene
(Dmm/s_dmm_1), same prototype copying, same info/relink/preload steps. Adds what outdoor scenes need:
per-scene grid half size, invisible walls (wall1 prototype), a rescaled KillPlane, a following camera,
SOs from common02/03 (external-aware pointers), and the plugin's markers:
  station stubs named LF|<kind>|<id> under Design/Counters (crate, intake, unload, plot, forage, fish, sell, sign, travel,
  store, work, menu, contract, landmark, goals, catering, stage)
  Transform-only LF|prop|<kind>|<n>, LF|ground|<type>|<w>x<h>, LF|water|<w>x<h>, LF|zone|<name>|<w>x<h> under
  Design/LF_Markers (w x h in tiles of 1.2 m, at the rectangle centre; prop yaw in the marker rotation).
  Every place is built into one scene at its PLACES centre, with LF|place|<key>|<w>x<h> at its centre and
  LF|spawn|<key>.<1-4> where chefs arriving there stand.
Output: Overcooked2/CustomLevels/lastfrontier/{info_lastfrontier, s_lf_world}.
Pictures: picture_<scene key>.png next to this file (top-down schematic of each layout).

  python build_frontier.py            build, then re-open the bundles and check them
  python build_frontier.py --check    check the layouts and print text maps and numbers (no UnityPy)
  python build_frontier.py --no-cr    hub soup = DLC07_Soup_onioncarrotpotatosoup (PseudoPrefabSORecipe) instead of
                                      Soup_Mushroom_SO (CustomRecipeSO); pantry.potato becomes DLC07_Potato for it
Python: .tools/level-work/venv/bin/python (UnityPy 1.25, Pillow).
"""
import collections, copy, hashlib, math, os, sys, uuid

HERE = os.path.dirname(os.path.abspath(__file__))
CL = os.path.normpath(os.path.join(HERE, "..", "..", "CustomLevels"))
sys.path.insert(0, CL)
import build_level as bl  # noqa: E402  (no side effects: its main() runs only as a script)

SET, VERSION = "lastfrontier", "1.0.0"
CAB = "CAB-" + hashlib.md5(b"lastfrontier-info-v1").hexdigest()
OUT = os.path.join(CL, SET)
T = bl.T
C01 = "cab-4558fbec2b8aed34ce01f9819ecf7c45"
C02 = "cab-fda47fdffa73dbc8c09f84c1b164339b"
C03 = "cab-8def1e947f120a70ff0092bb160ac4c0"

GOODS = {  # good id -> crate item SO (cab, pathID); map-food.md
    "tomato": (C01, 631046597550016836), "lettuce": (C01, -2175138627486217559), "carrot": (C01, -3416204759814629973),
    "potato": (C01, -1420141834058446389), "onion": (C01, 7009692019339760123), "wheat": (C01, -8670911447932211925),
    "egg": (C01, 1519280990190962054), "milk": (C03, 7821462315398322541), "mushroom": (C01, 8652536356244626701),
    "berries": (C02, -1085912966318881713), "fish": (C01, 8664366297938668871), "flour": (C01, -2295011524282671699),
    "cheese": (C01, 1418910359676892173), "wood": (C02, -1307306818651180428), "honey": (C01, 301736182680909778),
    "dough": (C01, -4196813212993272535), "cucumber": (C01, -9040612660942721842),
    # M8: pigs, the coast, preserves. Goods with no game item use unused RAW items (no chopping, no recipe of ours takes
    # them) that the plugin redraws as jars and sacks: jam=DLC05_Beans, pickles=DLC04_Noodles, dried_mushroom=Pasta,
    # salt=DLC08_Frankfurter, compost=DLC07_BeefRoast, feed=DLC07_ChickenRoast.
    "meat": (C01, 3020684563311488186), "bun": (C01, -1105385499525096317), "prawn": (C01, 936874230012993748),
    "seaweed": (C01, -6615601608552832917), "rice": (C01, -3287366840379451525),
    "jam": (C02, 3975771271775083066), "pickles": (C03, -7392357383815109296), "dried_mushroom": (C01, -497552763390992800),
    "salt": (C03, 903976763271060462), "compost": (C03, -7579705975998844527), "feed": (C03, -879528844405791857),
}
DLC07_POTATO = (C03, -4948610392588249876)
CROPS = {"tomato", "lettuce", "carrot", "potato", "onion", "wheat", "cucumber"}
# name: (cab, pathID, goods it needs, kitchen stations it needs: B board, H pot, P pan, M mixer, G steamer)
RECIPES = {
    "Salad_Tomato": (C01, -8208909846400881277, "lettuce tomato", "B"),
    "Soup_Mushroom": (C01, -8286950848758818611, "mushroom", "BH"),  # CustomRecipeSO: the M1 load test
    "Cake_Plain": (C01, -6231175275979912599, "flour egg", "MP"),
    "Steamed_Carrot": (C01, 44520240709082599, "flour carrot", "BMG"),
    "Steamed_Fish": (C01, 3468093859367167677, "fish", "BG"),
    "Pizza_Plain": (C01, 7468613945104544087, "dough tomato cheese", "BO"),
    "Cake_Honey": (C01, 5860914881812224388, "flour egg honey", "BMO"),  # M5: honey from Sunridge Meadow  # M4: the pizza oven upgrade puts it on the menu
    "DLC07_Soup_onioncarrotpotatosoup": (C03, -6814702459863017554, "onion potato carrot", "BH"),
    "Salad_Cucumber": (C01, -5114983062033429754, "lettuce tomato cucumber", "B"),  # M6: chapter 2
    "Soup_Onion": (C01, 3303820936667467688, "onion", "BH"),  # M6: chapter 2 (CustomRecipeSO, as Soup_Mushroom)
    "Cake_HoneyCarrot": (C01, -5528586695144686132, "flour egg honey carrot", "BMO"),  # M6: chapter 3
    "Steamed_Prawns": (C01, 2269723711679987294, "flour prawn", "BMG"),  # M8: the coast (chapter 3)
    "Sushi_Cucumber": (C01, -835842831187487153, "seaweed rice cucumber", "BH"),  # M8: the shipwreck
    "Steamed_Meat": (C01, 8589302843529647191, "flour meat", "BMG"),  # M8: the pigpen
    "Burger_Plain": (C01, -1968594672392727260, "bun meat", "BP"),
    "Burger_Cheese": (C01, -6168418988507196179, "bun meat cheese", "BP"),
# Only common01 recipes: a recipe in common02/03 comes back null from the info bundle (FastInit: "unresolved level
# references ... recipes=N"); common02/03 work inside scene bundles only.
}
# Fallback floor look under the plugin's ground (same 1.2 m quad family as alien_floor_tile_01).
FLOOR = {"grass": (C03, 500083350490316379), "dirt": (C03, 5369691507079102136), "sand": (C03, 5369691507079102136),
         "wood": (C03, -3160662754967962061), "stone": (C03, -3160662754967962061)}
GROUND = {".": "grass", ",": "dirt", "_": "wood", ":": "stone", "°": "sand"}
WATER, SPAWNS, KITCHEN = "~", "1234", "CKBHPGMOTEQSsXxR"
LINEAR = {"fence", "hedge", "wall", "wall_window", "dock", "log", "door_frame", "roof_edge", "rug"}
WALLED = {"fireplace", "firewood", "hutch", "wall_art"}  # their back (+Z) against the wall next to them
CONFIG = dict(orderLifeTime=140, timeBetweenOrders=26, plateReturnTime=10, roundTime=3600, survivalTimeMultiplier=1.0,
              m_OneStarScore=100, m_TwoStarScore=200, m_ThreeStarScore=300, m_FourStarScore=400)

HUB_RECIPES = ["Salad_Tomato", "Soup_Mushroom", "Cake_Plain", "Steamed_Carrot", "Steamed_Fish", "Pizza_Plain", "Cake_Honey",
               "Salad_Cucumber", "Soup_Onion", "Cake_HoneyCarrot",
               "Steamed_Prawns", "Sushi_Cucumber", "Steamed_Meat", "Burger_Plain", "Burger_Cheese"]
# M6: the Grand Culinary Festival cooks what the wagon brings
FESTIVAL_RECIPES = ["Salad_Tomato", "Salad_Cucumber", "Soup_Mushroom", "Soup_Onion",
                    "Cake_Plain", "Steamed_Carrot", "Steamed_Fish", "Pizza_Plain"]  # M8: the bakery wing
LEVELS = [
    dict(key="homestead", scene="s_lf_homestead", info_key="LF_Homestead", template="LevelInfo_Test_3",
         name="Homestead", name_zh="家园", layout="homestead.txt", recipes=HUB_RECIPES, kitchen=True,
         cargo_from=("greenvale", "meadow", "coast"), plates=4, cam=(24.0, 56.0),
         need={"plot": 8, "forage|mushroom": 3, "forage|berries": 1, "fish": 2, "intake|pantry": 1, "intake|cold": 1,
               "unload|cargo": 1, "sell|market": 1, "sign|restaurant": 1, "travel|greenvale": 1,
               "crate|pantry": 18, "crate|cold": 6, "crate|seed": 7, "menu|board": 1, "contract|merchant": 1,
               "travel|meadow": 1, "intake|yard": 1, "travel|festival": 1, "goals|board": 1, "catering|board": 1,
               "intake|cargo": 1, "travel|coast": 1, "map|board": 1, "crate|feed": 1, "crate|supply": 2, "store|goods": 1, "store|upgrades": 1}),
    dict(key="greenvale", scene="s_lf_greenvale", info_key="LF_Greenvale", template="LevelInfo_Test_1",
         name="Greenvale Forest", name_zh="青谷森林", layout="greenvale.txt", recipes=["Salad_Tomato"], kitchen=False,
         cargo_from=(), plates=0, cam=(24.0, 52.0),
         need={"forage|mushroom": 7, "forage|berries": 3, "forage|wood": 2, "fish": 2, "intake|cargo": 1,
               "travel|homestead": 1, "crate|supply": 4, "landmark|old_trail": 1}),
    dict(key="meadow", scene="s_lf_meadow", info_key="LF_Meadow", template="LevelInfo_Test_2",
         name="Sunridge Meadow", name_zh="向阳草甸", layout="meadow.txt", recipes=["Salad_Tomato"], kitchen=False,
         cargo_from=(), plates=0, cam=(24.0, 52.0),
         need={"forage|honey": 6, "forage|berries": 3, "forage|wood": 3, "intake|cargo": 1,
               "travel|homestead": 1, "crate|supply": 3}),
    dict(key="festival", scene="s_lf_festival", info_key="LF_Festival", template="LevelInfo_Test_4",
         name="Festival Grounds", name_zh="节庆广场", layout="festival.txt", recipes=FESTIVAL_RECIPES, kitchen=True,
         cargo_from=(), plates=4, cam=(24.0, 52.0),
         need={"stage|festival": 1, "travel|homestead": 1, "crate|cargo": 11}),
    dict(key="coast", scene="s_lf_coast", info_key="LF_Coast", template="LevelInfo_Test_5",
         name="Forgotten Coast", name_zh="遗忘海岸", layout="coast.txt", recipes=["Salad_Tomato"], kitchen=False,
         cargo_from=(), plates=0, cam=(24.0, 52.0),
         need={"forage|prawn": 4, "forage|seaweed": 3, "forage|salt": 3, "fish": 2, "intake|cargo": 1,
               "travel|homestead": 1, "crate|supply": 4, "landmark|shipwreck": 1}),
]


# The one-world level: every place in one scene, side by side along x. The Homestead stays at the origin
# (homestead.grid and Rearrange unchanged); 160 m apart keeps scenery rings (55 m) and views from reaching a neighbour.
WORLD = dict(key="world", scene="s_lf_world", info_key="LF_World", template="LevelInfo_Test_3",
             name="The Last Frontier", name_zh="最后的边疆", recipes=HUB_RECIPES)
PLACES = {"homestead": (0.0, 0.0), "greenvale": (-160.0, 0.0), "meadow": (160.0, 0.0), "coast": (-320.0, 0.0), "festival": (320.0, 0.0)}


# ---------------------------------------------------------------- layout

def load(path):
    """Map rows (one char per 1.2 m tile; '#' lines are comments) and the '#!' legends:
    crates/marks/auto/props/walkprops ('<char>=<value>' items) and zone lines ('#!zone name c0 r0 c1 r1')."""
    rows, leg = [], dict(crates={}, marks={}, auto={}, props={}, walkprops={}, zones=[])
    for line in open(path, encoding="utf-8"):
        line = line.rstrip("\n")
        if line.startswith("#!"):
            key, *items = line[2:].split()
            if key == "zone":
                leg["zones"].append((items[0], *map(int, items[1:5])))
                continue
            assert key in leg, f"{path}: unknown legend {key}"
            for it in items:
                assert len(it) >= 3 and it[1] == "=", f"{path}: legend item {it!r} needs the form <char>=<value>"
                assert it[0] not in leg[key], f"{path}: {it[0]!r} defined twice"
                leg[key][it[0]] = it[2:]
        elif not line.startswith("#") and line:
            rows.append(line)
    return rows, leg


class Layout:
    """A parsed layout: what each tile is, the markers it makes, and the views the checks need."""

    def __init__(self, lv):
        self.lv = lv
        self.grid, self.leg = load(os.path.join(HERE, lv["layout"]))
        self.H, self.W = len(self.grid), max(len(r) for r in self.grid)
        self.problems = []
        leg = self.leg
        owners = collections.Counter()
        for k in ("crates", "marks", "auto", "props", "walkprops"):
            owners.update(leg[k].keys())
        builtin = set(GROUND) | set(WATER) | set(SPAWNS) | set(KITCHEN) | {" "}
        for ch, n in owners.items():
            if n > 1 or ch in builtin:
                self.problems.append(((0, 0), ch, "legend char used twice or clashes with a built-in tile"))
        for r, row in enumerate(self.grid):
            if len(row) != self.W:
                self.problems.append(((len(row), r), " ", f"row is {len(row)} wide, not {self.W}"))
        self.grid = [r.ljust(self.W) for r in self.grid]
        # stations: (c, r) -> marker name (LF|...) for special ones, kitchen letter otherwise
        self.names, self.goods = {}, {}
        auto_n = collections.Counter()
        for r in range(self.H):
            for c in range(self.W):
                ch = self.grid[r][c]
                if ch in leg["crates"]:
                    loc_good = leg["crates"][ch]
                    loc, good = loc_good.split(".")
                    if good not in GOODS:
                        self.problems.append(((c, r), ch, f"unknown good {good}"))
                    self.names[(c, r)] = "LF|crate|" + loc_good
                    self.goods[(c, r)] = good
                elif ch in leg["marks"]:
                    self.names[(c, r)] = "LF|" + leg["marks"][ch]
                elif ch in leg["auto"]:
                    auto_n[ch] += 1
                    self.names[(c, r)] = "LF|" + leg["auto"][ch].format(auto_n[ch])
        for ch, v in leg["marks"].items():
            n = sum(row.count(ch) for row in self.grid)
            if n != 1:
                self.problems.append(((0, 0), ch, f"mark {v} appears {n} times (needs exactly 1)"))
        for (c, r), name in self.names.items():
            parts = name.split("|")
            if parts[1] in ("forage", "fish"):
                good = parts[2].split(".")[0] if parts[1] == "forage" else "fish"
                if good not in GOODS:
                    self.problems.append(((c, r), self.grid[r][c], f"unknown good {good}"))
                self.goods[(c, r)] = good
        # Groups (homestead layout mode): a zone holding a work|<zone name> mark moves as one piece with the props
        # inside it. Their blocked tiles get their own wall under the prop marker instead of a merged Col_Wall.
        self.grouped = set()
        for zname, c0, r0, c1, r1 in leg["zones"]:
            inside = [(c, r) for r in range(r0, r1 + 1) for c in range(c0, c1 + 1)]
            if "LF|work|" + zname in (self.names.get(p) for p in inside):
                self.grouped |= {p for p in inside if self.at(*p) in leg["props"] or self.at(*p) in leg["walkprops"]}

    def at(self, c, r):
        return self.grid[r][c] if 0 <= r < self.H and 0 <= c < self.W else " "

    def cls(self, c, r):
        """walk | water | blocked | station | supply (an unreachable spawner crate) | bad"""
        ch, leg = self.at(c, r), self.leg
        if ch in GROUND or ch in SPAWNS or ch in leg["walkprops"]:
            return "walk"
        if ch == WATER:
            return "water"
        if ch in leg["props"]:
            return "blocked"
        if ch in leg["crates"] and leg["crates"][ch].startswith("supply."):
            return "supply"
        if ch in KITCHEN or (c, r) in self.names:
            return "station"
        return "bad"

    def walk(self, c, r):
        return self.cls(c, r) == "walk"

    def ground(self, c, r):
        """Ground type drawn under a tile: its own for walkable tiles; a station takes the commonest type of its
        walkable neighbours; a prop, or a walkprop with no ':<ground>' (flowers, reeds), takes grass unless all its
        walkable neighbours agree (tables in the dining room)."""
        ch = self.at(c, r)
        own = lambda q: self.leg["walkprops"].get(q, "").partition(":")[2]
        if ch in GROUND:
            return GROUND[ch]
        if own(ch):
            return own(ch)
        votes = collections.Counter()
        for dc, dr in bl.N4:
            q = self.at(c + dc, r + dr)
            if q in GROUND:
                votes[GROUND[q]] += 1
            elif own(q):
                votes[own(q)] += 1
        if not votes and self.leg["props"].get(ch) == "pot_plant":  # an indoor plant walled in (beside the menu board): the diagonal floor
            for dc, dr in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
                q = self.at(c + dc, r + dr)
                if q in GROUND:
                    votes[GROUND[q]] += 1
                elif own(q):
                    votes[own(q)] += 1
        if not votes or (self.cls(c, r) != "station" and len(votes) > 1):
            return "grass"
        return min(votes.items(), key=lambda kv: (-kv[1], kv[0]))[0]

    def classic(self):
        """The layout in build_level's alphabet, so its check_reach and report apply: floor '.', kitchen letters
        unchanged, every other station a counter 'C', blocked, water and supply tiles void."""
        out = []
        for r in range(self.H):
            row = ""
            for c in range(self.W):
                k, ch = self.cls(c, r), self.at(c, r)
                row += (ch if ch in SPAWNS else ".") if k == "walk" else \
                       (ch if ch in KITCHEN else "C") if k == "station" else " "
            out.append(row)
        return out

    def check(self, others=()):
        bad = list(self.problems)
        lv, grid = self.lv, self.grid
        bad += [((c, r), self.at(c, r), "unknown tile") for r in range(self.H) for c in range(self.W) if self.cls(c, r) == "bad"]
        count = collections.Counter(ch for row in grid for ch in row)
        bad += [((0, 0), k, f"chef spawn {k} appears {count[k]} times") for k in SPAWNS if count[k] != 1]
        edge = [(c, r) for r in range(self.H) for c in range(self.W) if r in (0, self.H - 1) or c in (0, self.W - 1)]
        bad += [(p, self.at(*p), "walkable tile on the map edge (chefs could leave the map)") for p in edge if self.walk(*p)]
        kinds = collections.Counter()
        for name in self.names.values():
            p = name.split("|")
            kinds[p[1]] += 1
            kinds[p[1] + "|" + p[2].split(".")[0]] += 1
        for k, n in lv["need"].items():
            if kinds[k] != n:
                bad.append(((0, 0), " ", f"{lv['key']} needs {n} x {k}, has {kinds[k]}"))
        crate_goods = {g for p, g in self.goods.items() if self.names[p].startswith("LF|crate|")}
        spawnable = {g for p, g in self.goods.items() if not self.names[p].startswith("LF|crate|")}
        for o in others:
            if o.lv["key"] in lv["cargo_from"]:
                spawnable |= {g for p, g in o.goods.items() if not o.names[p].startswith("LF|crate|")}
        if lv["need"].get("plot"):
            spawnable |= CROPS
        bad += [((0, 0), " ", f"{g} can spawn here but has no crate") for g in sorted(spawnable - crate_goods)]
        if lv["kitchen"]:
            bad += [((0, 0), ch, f"no {why}") for ch, why in (("X", "pass"), ("R", "plate return"), ("Q", "clean plates"),
                                                              ("S", "sink")) if not count[ch]]
            for name in lv["recipes"]:
                _, _, needs, kit = RECIPES[name]
                bad += [((0, 0), " ", f"{name} needs a {g} crate") for g in needs.split() if g not in crate_goods]
                bad += [((0, 0), k, f"{name} needs a {bl.COOKS[k]}") for k in kit if not count[k]]
        if lv["need"].get("store|goods"):
            # The general store (Game/Store.cs) puts what it sells into the pantry, cold room or seed shed: each needs a crate there.
            defs = open(os.path.join(HERE, "..", "Core", "Defs.cs"), encoding="utf-8").read()
            sold = defs.split("ShopGoods = {", 1)[1].split("}", 1)[0].replace('"', "").replace(" ", "").split(",")
            kept = {self.names[p].split("|")[2] for p in self.goods if self.names[p].startswith("LF|crate|")}
            bad += [((0, 0), " ", f"the store sells {g} but no pantry, cold or seed crate gives it back")
                    for g in sold if not {"pantry." + g, "cold." + g, "seed." + g} & kept]
        bad += [b for b in bl.check_reach(self.classic())]
        return bad

    def text_map(self):
        lines = ["    " + "".join(str(c // 10) if c % 10 == 0 else " " for c in range(self.W)),
                 "    " + "".join(str(c % 10) for c in range(self.W))]
        lines += [f"{r:3d} {row}" for r, row in enumerate(self.grid)]
        return "\n".join(lines)

    def layout_grid(self):
        """The tile classes the plugin's layout mode reads (levels/<key>.grid, embedded in the DLL): '.' a unit may
        stand there (ground, default station tiles, group tiles), ',' walkable but not placeable (ungrouped
        walkprops: doors, dock, flowers), '1'-'4' chef spawns, ' ' water, ungrouped props, supply crates, fishing spots."""
        out = []
        for r in range(self.H):
            row = ""
            for c in range(self.W):
                k, ch = self.cls(c, r), self.at(c, r)
                fish = self.names.get((c, r), "").startswith("LF|fish|")
                row += ch if ch in SPAWNS else "." if ((c, r) in self.grouped or ch in GROUND or k == "station" and not fish) \
                    else "," if k == "walk" else " "
            out.append(row)
        return out

    def report(self):
        """build_level's kitchen numbers (crates named by good) plus the marker counts."""
        g = self.classic()
        crates = {}
        letters = iter("abcdefghijklmnopqrtuwyzADIJLNUWYZÆØÅÞÇÐÑÕÖŒŠŽƎƐƑƓƔƖƘƜƝƟƤƦ")  # distinct crate letters, none of build_level's own (v is a belt)
        for (c, r), good in sorted(self.goods.items()):
            if self.names[(c, r)].startswith("LF|crate|") and self.cls(c, r) == "station":
                ch = next(letters)
                g[r] = g[r][:c] + ch + g[r][c + 1:]
                crates[ch] = self.names[(c, r)][9:]
        bl.report(g, crates)
        kinds = collections.Counter(n.split("|")[1] for n in self.names.values())
        print("markers: " + ", ".join(f"{k} {v}" for k, v in sorted(kinds.items())))
        print("props: " + ", ".join(f"{k} {v}" for k, v in sorted(collections.Counter(
            self.leg["props"][ch] for row in self.grid for ch in row if ch in self.leg["props"]).items())))


def yaw_of(lay, c, r, kind):
    """Prop yaw (degrees; 0 = the prop's +Z points north, 90 = east). Lines (fences, walls, docks, logs) run along
    their neighbours; chairs face their table; everything else gets a fixed pseudo-random turn."""
    same = lambda q: (lay.leg["props"].get(q) or lay.leg["walkprops"].get(q, ":").split(":")[0]) in LINEAR
    if kind in LINEAR:
        if kind == "door_frame":
            return 0 if same(lay.at(c - 1, r)) or same(lay.at(c + 1, r)) else 90
        if kind in ("dock", "log") and lay.at(c, r) in lay.leg["walkprops"]:  # bridge/dock planks run along the walk
            ch = lay.at(c, r)
            return 90 if lay.at(c, r - 1) == ch or lay.at(c, r + 1) == ch else 0
        return 90 if (not same(lay.at(c - 1, r)) and not same(lay.at(c + 1, r))
                      and (same(lay.at(c, r - 1)) or same(lay.at(c, r + 1)))) else 0
    if kind == "wreck":  # Props squeezes its keel to one tile along +Z; a turn would push the ends onto the sand
        return 0
    full = lambda q: lay.leg["props"].get(q) or lay.leg["walkprops"].get(q, ":").split(":")[0]
    base = lambda q: full(q).split("@")[0]
    sides = ((0, -1, 0), (1, 0, 90), (0, 1, 180), (-1, 0, 270))
    if kind.split("@")[0] == "chair":  # faces its table: one of the same upgrade first (a gated chair seats the gated table)
        tables = ("table", "dining_table")
        for want in (lambda q: full(q) in tuple(x + kind[5:] for x in tables), lambda q: base(q) in tables):
            for dc, dr, yaw in sides:
                if want(lay.at(c + dc, r + dr)):
                    return yaw
    if kind.split("@")[0] in ("table", "dining_table"):  # long sides towards most of its chairs
        ns = sum(base(lay.at(c, r + d)) == "chair" for d in (-1, 1))
        we = sum(base(lay.at(c + d, r)) == "chair" for d in (-1, 1))
        return 90 if we > ns else 0
    if kind in WALLED:
        for dc, dr, yaw in sides:
            if base(lay.at(c + dc, r + dr)) in ("wall", "wall_window"):
                return yaw
    return (int(hashlib.md5(f"{lay.lv['key']}:{c}:{r}".encode()).hexdigest(), 16) % 24) * 15


# ---------------------------------------------------------------- scene

def prepare():
    """The template scene with its stations, walls and floors cleared, and the prototypes build() copies."""
    from lvgen.engine import Bundle  # needs UnityPy
    s = Bundle(bl.L + "Dmm/s_dmm_1")

    def go_with(cls):
        for g in s.gameobjects():
            for c in s.components(g):
                if s.objs[c].type.name == "MonoBehaviour" and s.class_name(c) == cls:
                    return g
        raise KeyError(cls)

    design = s.find_go("Design")[0]
    hold = s.new_group("_protos", design, s.find_go("Utensils")[0])
    proto = {
        "stub": s.copy_subtree(s, s.find_go("Counter")[0], hold),
        "board": s.copy_subtree(s, [g for g in s.gameobjects() if s.tt(g)["m_Name"] == "ChoppingCounter"][0], hold),
        "crate": s.copy_subtree(s, go_with("PseudoPrefabDispenserStub"), hold),
        "utensil": s.copy_subtree(s, go_with("PseudoPrefabCookingUtensilStub"), hold),
        "serving": s.copy_subtree(s, go_with("PseudoPrefabServingStationStub"), hold),
        "return": s.copy_subtree(s, go_with("PseudoPrefabPlateReturnStub"), hold),
        "plates": s.copy_subtree(s, go_with("PseudoPrefabCleanPlateStackStub"), hold),
        "colfloor": s.copy_subtree(s, s.find_go("Col_Floor")[0], hold),
        "wall": s.copy_subtree(s, s.find_go("wall1")[0], hold),  # before Collision is cleared
    }
    for grp in ("Counters", "Utensils", "Collision", "Ground"):
        for ch in s.children(s.find_go(grp)[0]):
            s.delete_subtree(ch)
    for name in ("Art", "Design", "Collision", "Counters", "Utensils", "Ground", "Chefs"):
        s.tt(s.transform_of(s.find_go(name)[0]))["m_LocalPosition"] = {"x": 0.0, "y": 0.0, "z": 0.0}
    markers = s.new_group("LF_Markers", design, s.find_go("Utensils")[0])
    return dict(s=s, proto=proto, hold=hold, markers=markers, n={}, kill=s.find_go("KillPlane")[0])


def build(lay, no_cr, ctx=None, origin=(0.0, 0.0)):
    """Build one layout into a scene. Alone (ctx None) it makes its own scene; the one-world level passes the shared
    ctx from prepare() and each place's centre as origin, and only the Homestead (at the origin) sets the chefs and camera."""
    alone = ctx is None
    ctx = ctx or prepare()
    s, proto, markers = ctx["s"], ctx["proto"], ctx["markers"]
    main = alone or lay.lv["key"] == "homestead"
    lv, H, W = lay.lv, lay.H, lay.W
    at = lay.at
    oc, orow = W // 2, H // 2
    pos = lambda c, r: ((c - oc) * T + origin[0], -(r - orow) * T + origin[1])
    counters, utensils = s.find_go("Counters")[0], s.find_go("Utensils")[0]
    collision, ground = s.find_go("Collision")[0], s.find_go("Ground")[0]

    def ptr(cab, pid):
        """PPtr to an SO in any common bundle, adding the external the first time (map-levels.md 3.6)."""
        path = f"archive:/{cab}/{cab}"
        for i, e in enumerate(s.scene.externals, 1):
            if e.path == path:
                return {"m_FileID": i, "m_PathID": pid}
        e = copy.copy([e for e in s.scene.externals if e.path.endswith(C01)][0])
        e.path = path
        s.scene.externals.append(e)
        return {"m_FileID": len(s.scene.externals), "m_PathID": pid}

    so = lambda key: ptr(C01, bl.SO[key])

    def stub_of(g):
        for c in s.components(g):
            if s.objs[c].type.name == "MonoBehaviour" and s.class_name(c).endswith("Stub"):
                return c
        raise KeyError(g)

    def place(kind, sop, name, x, y, z, yaw=0, parent=None, scale=None, rot=None):
        g = s.copy_subtree(s, proto[kind], parent or counters)
        s.tt(g)["m_Name"] = name
        t = s.tt(s.transform_of(g))
        t["m_LocalPosition"] = {"x": round(x, 4), "y": y, "z": round(z, 4)}
        t["m_LocalRotation"] = rot or bl.yaw_quat(yaw)
        t["m_LocalScale"] = scale or {"x": 1.0, "y": 1.0, "z": 1.0}
        st = stub_of(g)
        if sop is not None:
            s.tt(st)["pseudoPrefabSO"] = sop
        return g, st

    def marker(name, x, z, yaw=0):
        g = s.new_group(name, markers, s.find_go("Utensils")[0])
        t = s.tt(s.transform_of(g))
        t["m_LocalPosition"] = {"x": round(x, 4), "y": 0.0, "z": round(z, 4)}
        t["m_LocalRotation"] = bl.yaw_quat(yaw)
        return g

    def facing(c, r):
        for dc, dr, yaw in ((0, 1, 0), (0, -1, 180), (-1, 0, 90), (1, 0, 270)):
            if lay.walk(c + dc, r + dr):
                return yaw
        return None

    def pair(c, r):
        mate = at(c, r).lower()
        x, z = pos(c, r)
        if at(c + 1, r) == mate:
            ok = [f for f in (facing(c, r), facing(c + 1, r)) if f in (0, 180)]
            return x + 0.5 * T, z, (ok or [0])[0]
        ok = [f for f in (facing(c, r), facing(c, r + 1)) if f in (90, 270)]
        return x, z - 0.5 * T, (ok or [0])[0]

    n = ctx["n"]

    def nm(base):
        n[base] = n.get(base, 0) + 1
        return f"{base} ({n[base]})"

    returns, servings = [], []
    for r in range(H):
        for c in range(W):
            ch, (x, z) = at(c, r), pos(c, r)
            yaw = facing(c, r) or 0
            if (c, r) in lay.names:
                name = lay.names[(c, r)]
                if name.startswith("LF|crate|"):
                    good = lay.goods[(c, r)]
                    item = DLC07_POTATO if no_cr and name == "LF|crate|pantry.potato" else GOODS[good]
                    g, st = place("crate", so("crate"), name, x, 0.0, z, yaw)
                    s.tt(st)["spawnerItemPrefabSO"] = ptr(*item)
                else:
                    place("stub", so("counter"), name, x, 0.0, z, yaw)
            elif ch == "C":
                place("stub", so("counter"), nm("Counter"), x, 0.0, z, yaw)
            elif ch == "B":
                place("board", so("board"), nm("ChoppingCounter"), x, 0.0, z, yaw)
            elif ch in "HPG":
                place("stub", so("cooker"), nm("Cooker"), x, 0.0, z, yaw)
                ut = {"H": ("pot", "Pot", 3), "P": ("pan", "FryPan", 1), "G": ("steamer", "Steamer", 1)}[ch]
                g, st = place("utensil", so(ut[0]), nm(ut[1]), x, 0.6, z, 0, utensils)
                s.tt(st).update(capacity=ut[2], allowedIngredientSOs=[])
            elif ch == "M":
                place("stub", so("mixer"), nm("Mixer"), x, 0.0, z, yaw)
                g, st = place("utensil", so("bowl"), nm("MixerBowl"), x, 0.6, z, 0, utensils)
                s.tt(st).update(capacity=4, allowedIngredientSOs=[])
            elif ch == "O":
                place("stub", so("oven"), nm("Oven"), x, 0.0, z, yaw + 180)
            elif ch == "K":
                place("stub", so("corner"), nm("CounterCorner"), x, 0.0, z, 0 if at(c, r + 1) != " " else 180)
            elif ch == "T":
                place("stub", so("bin"), nm("Bin"), x, 0.0, z, yaw)
            elif ch == "E":
                place("stub", so("counter"), nm("Counter"), x, 0.0, z, yaw)
                place("stub", so("extinguisher"), nm("FireExtinguisher"), x, 1.0, z, 0, utensils)
            elif ch == "Q":
                place("stub", so("counter"), nm("Counter"), x, 0.0, z, yaw)
                g, st = place("plates", so("plates"), nm("CleanPlateStack"), x, 0.593, z, 0, utensils)
                s.tt(st)["plateCount"] = lv["plates"]
            elif ch == "S":
                px, pz, pyaw = pair(c, r)
                place("stub", so("sink"), nm("Sink"), px, 0.0, pz, pyaw + 180)
            elif ch == "X":
                px, pz, pyaw = pair(c, r)
                g, st = place("serving", so("serving"), nm("ServingStation"), px, 0.0, pz, pyaw)
                servings.append((c, r, st))
            elif ch == "R":
                g, st = place("return", so("plate_return"), nm("PlateReturn"), x, 0.0, z, yaw)
                s.tt(st)["returnClean"] = 0
                returns.append((c, r, st))
    for c, r, st in servings:
        back = min(returns, key=lambda q: (q[0] - c) ** 2 + (q[1] - r) ** 2)[2]
        s.tt(st)["plateReturn"] = {"m_FileID": 0, "m_PathID": back}
        s.tt(st)["plateReturns"] = [{"m_FileID": 0, "m_PathID": back}]

    # ---- props (Transform-only markers, numbered per kind in reading order)
    pn, prop_go = collections.Counter(), {}
    for r in range(H):
        for c in range(W):
            ch = at(c, r)
            kind = lay.leg["props"].get(ch) or (lay.leg["walkprops"][ch].split(":")[0] if ch in lay.leg["walkprops"] else None)
            if kind and kind != "none":
                pn[kind] += 1
                yaw = yaw_of(lay, c, r, kind)
                prop_go[(c, r)] = marker(f"LF|prop|{kind}|{pn[kind]}", *pos(c, r), yaw), yaw

    def rect_centre(c0, r0, c1, r1):
        (x0, z0), (x1, z1) = pos(c0, r0), pos(c1, r1)
        return (x0 + x1) / 2, (z0 + z1) / 2, c1 - c0 + 1, r1 - r0 + 1

    # ---- floors: every non-water tile gets a floor box; ground markers + fallback floor per ground type
    land = [[lay.cls(c, r) != "water" for c in range(W)] for r in range(H)]
    for i, rc in enumerate(bl.rectangles(land)):
        cx, cz, w, h = rect_centre(*rc)
        g = s.copy_subtree(s, proto["colfloor"], collision)
        s.tt(g)["m_Name"] = f"Col_Floor ({i + 1})"
        s.tt(s.transform_of(g))["m_LocalPosition"] = {"x": cx, "y": 0.0, "z": cz}
        for comp in s.components(g):
            if s.objs[comp].type.name == "BoxCollider":
                s.tt(comp)["m_Size"] = {"x": w * T, "y": 0.4, "z": h * T}
                s.tt(comp)["m_Center"] = {"x": 0.0, "y": -0.2, "z": 0.0}
    gtype = [[lay.ground(c, r) if land[r][c] else None for c in range(W)] for r in range(H)]
    for kind in sorted(FLOOR):
        for rc in bl.rectangles([[gtype[r][c] == kind for c in range(W)] for r in range(H)]):
            cx, cz, w, h = rect_centre(*rc)
            marker(f"LF|ground|{kind}|{w}x{h}", cx, cz)
            place("stub", ptr(*FLOOR[kind]), nm("floor_" + kind), cx, -0.06, cz, parent=ground,
                  rot={"x": 0.70710677, "y": 0.0, "z": 0.0, "w": 0.70710677}, scale={"x": w + 0.02, "y": h + 0.02, "z": 1.0})
    for rc in bl.rectangles([[lay.cls(c, r) == "water" for c in range(W)] for r in range(H)]):
        cx, cz, w, h = rect_centre(*rc)
        marker(f"LF|water|{w}x{h}", cx, cz)
    for name, c0, r0, c1, r1 in lay.leg["zones"]:
        cx, cz, w, h = rect_centre(c0, r0, c1, r1)
        marker(f"LF|zone|{name}|{w}x{h}", cx, cz)

    # ---- invisible walls: blocked tiles (merged) and a ring just outside the map
    def wall(x, z, sx, sz, parent=collision, yaw=0):
        g = s.copy_subtree(s, proto["wall"], parent)
        s.tt(g)["m_Name"] = nm("Col_Wall")
        t = s.tt(s.transform_of(g))
        t["m_LocalPosition"] = {"x": round(x, 4), "y": 0.0, "z": round(z, 4)}
        t["m_LocalRotation"] = bl.yaw_quat(yaw)
        t["m_LocalScale"] = {"x": 1.0, "y": 1.0, "z": 1.0}
        for comp in s.components(g):
            if s.objs[comp].type.name == "BoxCollider":
                s.tt(comp)["m_Size"] = {"x": round(sx, 4), "y": 3.0, "z": round(sz, 4)}
                s.tt(comp)["m_Center"] = {"x": 0.0, "y": 1.1, "z": 0.0}  # -0.4 .. 2.6 m
    for rc in bl.rectangles([[lay.cls(c, r) == "blocked" and (c, r) not in lay.grouped for c in range(W)] for r in range(H)]):  # not on supply crates: they spawn items
        cx, cz, w, h = rect_centre(*rc)
        wall(cx, cz, w * T, h * T)
    for c, r in sorted(lay.grouped):  # a group's walls ride on its prop markers (turned back to the map axes)
        if lay.cls(c, r) == "blocked":
            wall(0.0, 0.0, T, T, prop_go[(c, r)][0], -prop_go[(c, r)][1])
    (x0, z0), (x1, z1) = pos(0, 0), pos(W - 1, H - 1)
    mx, mz = (x0 + x1) / 2, (z0 + z1) / 2
    wm, hm = W * T, H * T
    for dx, dz, sx, sz in ((-1, 0, T, hm + 2 * T), (1, 0, T, hm + 2 * T), (0, -1, wm, T), (0, 1, wm, T)):
        wall(mx + dx * (wm + T) / 2, mz + dz * (hm + T) / 2, sx, sz)

    # ---- chefs (the one-world level: real chefs at the Homestead)
    spawns = {at(c, r): (c, r) for r in range(H) for c in range(W) if at(c, r) in SPAWNS}
    if main:
        for p in s.children(s.find_go("Chefs")[0]):
            x, z = pos(*spawns[s.tt(p)["m_Name"].split()[-1]])
            t = s.tt(s.transform_of(p))
            t["m_LocalPosition"] = {"x": x, "y": 0.0, "z": z}
            t["m_LocalRotation"] = bl.yaw_quat(180)
    if not alone:  # the one-world level: where each place is, and where a chef arriving there stands
        marker(f"LF|place|{lv['key']}|{W}x{H}", mx, mz)
        for k in SPAWNS:
            marker(f"LF|spawn|{lv['key']}.{k}", *pos(*spawns[k]), 180)

    # ---- grid, kill plane, item cap, camera
    half = dict(X=max(20, math.ceil(max(abs(x0), abs(x1)) / T) + 1), Z=max(20, math.ceil(max(abs(z0), abs(z1)) / T) + 1))
    for comp in s.components(s.find_go("GridManager")[0]):
        if "m_gridHalfSize" in s.tt(comp):
            s.tt(comp)["m_gridHalfSize"] = {"X": half["X"], "Y": 1, "Z": half["Z"]}
    k = float(max(7, math.ceil(max(wm, hm) / 2 / 5.0) + 2))  # built-in plane: 10 m per unit of scale
    kill = ctx["kill"]
    if not main:  # one kill plane per place
        father = s.tt(s.transform_of(kill))["m_Father"]["m_PathID"]
        kill = s.copy_subtree(s, kill, s.go_of_transform(father) if father else None)
        s.tt(kill)["m_Name"] = "KillPlane_" + lv["key"]
    kp = s.tt(s.transform_of(kill))
    kp["m_LocalPosition"] = {"x": mx, "y": -1.0, "z": mz}
    kp["m_LocalScale"] = {"x": k, "y": 1.0, "z": k}
    for comp in s.components(s.find_go("LimitedQuantityItemManager")[0]):
        if "m_MaxObjects" in s.tt(comp):
            s.tt(comp)["m_MaxObjects"] = 120
    near, far = lv["cam"]
    max_u = max_r = None
    if main:
        cam = s.find_go("MultiplayerGameCamera")[0]
        pitch = math.radians(60)  # template rotation (0.5, 0, 0, 0.866)
        # forward = (0, -sin, cos): aim the ray at the map centre from the near distance
        s.tt(s.transform_of(cam))["m_LocalPosition"] = {"x": mx, "y": round(near * math.sin(pitch), 3), "z": round(mz - near * math.cos(pitch), 3)}
        # The framing point may wander this far from the map centre (right = world x; up projects z by sin(pitch)):
        # at the near distance the view (fov 40, 16:9) then reaches the border ring but not the void beyond it.
        half_w, half_h = near * math.tan(math.radians(20)) * 16 / 9, near * math.tan(math.radians(20)) / math.sin(pitch)
        max_r = round(max(0.5, wm / 2 - half_w + T), 2)
        max_u = round(max(0.5, (hm / 2 - half_h + T) * math.sin(pitch)), 2)
        for comp in s.components(cam):
            if s.objs[comp].type.name == "MonoBehaviour" and "m_minDistance" in s.tt(comp):
                s.tt(comp).update(m_minDistance=near, m_maxDistance=far, m_maxUDistance=max_u, m_maxRDistance=max_r)

    if alone:
        s.delete_subtree(ctx["hold"])
    return s, dict(half=half, kill=k, cam=(near, far, max_u, max_r), size=(W, H))


# ---------------------------------------------------------------- picture

def picture(lay, path):
    """Top-down schematic of the layout, padded to 16:9 (info.py centre-crops to the screenshot's aspect)."""
    from PIL import Image, ImageDraw
    px = 24
    col = dict(grass=(122, 178, 84), dirt=(196, 160, 104), wood=(170, 120, 74), stone=(160, 162, 166), sand=(226, 206, 150))
    prop_col = dict(tree=(46, 112, 52), pine=(32, 88, 62), bush=(70, 140, 60), hedge=(60, 120, 50), cattails=(90, 130, 70),
                    reeds=(110, 150, 80), fence=(120, 84, 50), wall=(140, 86, 60), wall_window=(170, 200, 220),
                    flowers=(236, 120, 160), lamp=(250, 210, 90), well=(120, 120, 130), rock=(130, 130, 136),
                    barrel=(140, 90, 50), crate_stack=(160, 120, 70), table=(150, 100, 60), chair=(180, 130, 80),
                    mushrooms=(220, 200, 180), log=(110, 76, 46), dock=(160, 112, 66), door_frame=(110, 70, 40))
    kind_col = dict(store=(240, 160, 40), crate=(222, 196, 130), intake=(90, 170, 220), unload=(200, 120, 60), plot=(110, 70, 40),
                    forage=(200, 90, 150), fish=(60, 120, 220), sell=(240, 200, 60), sign=(240, 90, 60),
                    travel=(250, 240, 120), upgrade=(150, 90, 200), work=(120, 160, 90), menu=(250, 150, 110),
                    contract=(90, 200, 170), landmark=(230, 220, 120), goals=(250, 210, 80), catering=(240, 240, 240),
                    stage=(200, 110, 230), map=(200, 170, 110))
    W, H = lay.W, lay.H
    mw, mh = W * px, H * px
    cw = max(mw, round(mh * 16 / 9))
    ch_ = max(mh, round(cw * 9 / 16))
    img = Image.new("RGB", (cw + 2 * px, ch_ + 2 * px), (40, 70, 40))
    d = ImageDraw.Draw(img)
    ox, oy = (img.width - mw) // 2, (img.height - mh) // 2
    for r in range(H):
        for c in range(W):
            x, y = ox + c * px, oy + r * px
            box = (x, y, x + px - 1, y + px - 1)
            k, ch = lay.cls(c, r), lay.at(c, r)
            if k == "water":
                d.rectangle(box, fill=(70, 140, 200))
                continue
            d.rectangle(box, fill=col[lay.ground(c, r)])
            kind = lay.leg["props"].get(ch) or (lay.leg["walkprops"][ch].split(":")[0] if ch in lay.leg["walkprops"] else None)
            inset = (x + 3, y + 3, x + px - 4, y + px - 4)
            if kind in ("tree", "pine", "bush", "hedge", "flowers", "mushrooms", "cattails", "reeds", "rock", "well", "lamp", "barrel"):
                d.ellipse(inset, fill=prop_col[kind])
            elif kind and kind != "none":
                d.rectangle(inset if kind not in ("wall", "wall_window", "fence", "dock", "log", "door_frame") else box,
                            fill=prop_col.get(kind, (200, 0, 200)))
            elif k == "station":
                name = lay.names.get((c, r))
                fill = kind_col[name.split("|")[1]] if name else (205, 205, 210)
                d.rectangle((x + 1, y + 1, x + px - 2, y + px - 2), fill=fill, outline=(60, 50, 40))
                if ch in "HPG":
                    d.ellipse(inset, fill=(70, 70, 80))
                elif ch in "Xx":
                    d.rectangle(inset, fill=(250, 250, 250))
                elif ch == "B":
                    d.rectangle(inset, fill=(214, 170, 110))
            elif ch in SPAWNS:
                d.ellipse(inset, fill=(250, 250, 250))
    img.save(path, optimize=False)


# ---------------------------------------------------------------- build + verify

def recipe_list(lv, no_cr):
    return ["DLC07_Soup_onioncarrotpotatosoup" if no_cr and r == "Soup_Mushroom" else r for r in lv["recipes"]]


def audio_roots(template):
    """The sound SOs info.build_info copies from the first level's template LevelInfo to every level. The loader reads
    them from their bundles at scene start (PseudoPrefabManager.SetAssetRef), so their bundles must be dependencies:
    a missing one throws there and the level intro never finishes."""
    import UnityPy
    import lvgen.info as info
    sf = list(UnityPy.load(bl.L + "test_level/info_test_level").files.values())[0].files[info.TEMPLATE_CAB]
    assert sf.externals[0].path.lower().endswith(C01), sf.externals[0].path  # FileID 1 = common01
    for o in sf.objects.values():
        if o.type.name != "MonoBehaviour":
            continue
        t = o.read_typetree()
        if t.get("m_Name") == template:
            ptrs = [t["inLevelMusicSO"], t["onDeathEffectSO"]] + list(t["audioDirectorySOs"])
            assert all(q["m_FileID"] in (0, 1) for q in ptrs), ptrs
            return {(C01, q["m_PathID"]) for q in ptrs if q["m_FileID"] == 1 and q["m_PathID"]}
    raise AssertionError("no template LevelInfo " + template)


def build_world(lays, no_cr):
    """All places in one scene at their PLACES centres; facts gain the grid half covering them all."""
    assert set(FESTIVAL_RECIPES) <= set(HUB_RECIPES), "the festival cooks from the one level's recipe list"
    ctx = prepare()
    facts = {lay.lv["key"]: build(lay, no_cr, ctx, PLACES[lay.lv["key"]])[1] for lay in lays}
    s = ctx["s"]
    s.delete_subtree(ctx["hold"])
    half = {a: max(f["half"][a] for f in facts.values()) for a in "XZ"}
    for comp in s.components(s.find_go("GridManager")[0]):
        if "m_gridHalfSize" in s.tt(comp):
            s.tt(comp)["m_gridHalfSize"] = {"X": half["X"], "Y": 1, "Z": half["Z"]}
    return s, dict(half=half, places=facts)


def build_all(no_cr):
    import UnityPy
    import lvgen.info as info
    from lvgen.scene import relink, rebuild_preload
    from lvgen.deps import bundles_for, scene_roots
    lays = [Layout(lv) for lv in LEVELS]
    for lay in lays:
        bad = lay.check(lays)
        assert not bad, lay.lv["layout"] + " problems:\n" + "\n".join(f"col {c} row {r} {ch!r}: {why}" for (c, r), ch, why in bad)
    out = OUT
    os.makedirs(out, exist_ok=True)
    for name in os.listdir(out):  # the five scenes of the old set: the one-world level replaces them
        if name.startswith("s_lf_") and name != WORLD["scene"]:
            os.remove(os.path.join(out, name))
    info_ext = {C01: 1}
    if no_cr:  # the DLC07 soup lives in common03: give the info template that external before build_info reads it
        path3 = f"archive:/{C03}/{C03}"

        class _UnityPy:
            @staticmethod
            def load(p):
                env = UnityPy.load(p)
                sf = list(env.files.values())[0].files[info.TEMPLATE_CAB]
                if not any(e.path == path3 for e in sf.externals):
                    e = copy.copy(sf.externals[0])
                    e.path = path3
                    sf.externals.append(e)
                info_ext[C03] = [i for i, e in enumerate(sf.externals, 1) if e.path == path3][0]
                return env
        info.UnityPy = _UnityPy
        info_ext[C03] = 4  # the template has 3 externals; checked again after build_info
    built, infos, facts = [], [], {}
    sound = audio_roots(LEVELS[0]["template"])  # SHARED sound fields come from the first level
    for lay in lays:
        picture(lay, os.path.join(HERE, f"picture_{lay.lv['key']}.png"))
        if lay.lv["key"] == "homestead":  # only the hub has a layout mode (Game/Rearrange.cs); build.sh embeds the file
            with open(os.path.join(HERE, "homestead.grid"), "w", encoding="ascii", newline="\n") as fh:
                fh.write("\n".join(lay.layout_grid()) + "\n")
    scenes = [(WORLD, *build_world(lays, no_cr))]
    for lv, s, f in scenes:
        recipes = recipe_list(lv, no_cr)
        deps, missing = bundles_for(scene_roots(s) | sound | {(RECIPES[r][0], RECIPES[r][1]) for r in recipes})
        deps.add("bundle47")
        missing = [m for m in missing if "5532a29" not in m[0]]
        assert not missing, (lv["scene"], "unresolved SOs", missing)
        f["deps"] = sorted(deps)
        facts[lv["key"]] = f
        pic = os.path.join(HERE, "picture_homestead.png")
        built.append(s)
        infos.append(dict(template=lv["template"], key=lv["info_key"], name=lv["name"], name_zh=lv["name_zh"],
                          scene=lv["scene"], recipes=[(info_ext[RECIPES[r][0]], RECIPES[r][1]) for r in recipes],
                          configs={f"{n}p": dict(CONFIG) for n in (1, 2, 3, 4)}, dependencies=sorted(deps),
                          max_orders=4, picture=pic))
        print(lv["scene"], "deps", f["deps"])
    pids = info.build_info(bl.L + "test_level/info_test_level", os.path.join(out, "info_" + SET), cab=CAB, set_key=SET,
                           set_name="The Last Frontier", set_name_zh="最后的边疆", author="ManhLong",
                           uid=str(uuid.uuid5(uuid.NAMESPACE_URL, SET)), version=VERSION, levels=infos)
    if no_cr:
        assert info_ext[C03] == 4, info_ext
    for (lv, _, _), s in zip(scenes, built):
        relink(s, template_scene="s_dmm_1", scene_name=lv["scene"], set_key=SET,
               template_info_cab="cab-5532a29ff4f336d166080004ecfe83a7", info_cab=CAB, levelinfo_pid=pids[lv["info_key"]])
        print(lv["scene"], "preload", rebuild_preload(s, drop_paths={"archive:/%s/%s" % (CAB.lower(), CAB.lower())}))
        s.save(os.path.join(out, lv["scene"]))
    print("built", out, sorted(os.listdir(out)))
    verify(lays, facts["world"], no_cr)


def verify(lays, f, no_cr):
    """Re-open the written bundles and assert what the plugin and the loader rely on, place by place (an object belongs
    to the place whose rectangle holds it: the places are 160 m apart)."""
    import UnityPy
    from lvgen.engine import Bundle
    assert sorted(os.listdir(OUT)) == sorted(["info_" + SET, WORLD["scene"]]), os.listdir(OUT)
    s = Bundle(os.path.join(OUT, WORLD["scene"]))
    lp = lambda g: s.tt(s.transform_of(g))["m_LocalPosition"]  # Counters, Utensils, LF_Markers... sit at the origin

    def at(lay, g):
        (cx, cz), p = PLACES[lay.lv["key"]], lp(g)
        return abs(p["x"] - cx) <= lay.W * T / 2 + T and abs(p["z"] - cz) <= lay.H * T / 2 + T

    counters = s.children(s.find_go("Counters")[0])
    mk = [g for g in s.find_go("LF_Markers") if s.path_name(g) == "Design/LF_Markers"]
    assert len(mk) == 1, "Design/LF_Markers missing"
    mk = mk[0]
    markers = s.children(mk)
    assert all(s.tt(g)["m_Name"].startswith("LF|") for g in markers)
    assert all(len(s.components(g)) == 1 for g in markers), "a marker carries more than a Transform"
    gm = [s.tt(c) for c in s.components(s.find_go("GridManager")[0]) if "m_gridHalfSize" in s.tt(c)][0]
    assert gm["m_gridHalfSize"] == {"X": f["half"]["X"], "Y": 1, "Z": f["half"]["Z"]}, gm
    lq = [s.tt(c) for c in s.components(s.find_go("LimitedQuantityItemManager")[0]) if "m_MaxObjects" in s.tt(c)][0]
    assert lq["m_MaxObjects"] == 120
    pots = [s.tt(c)["capacity"] for g in s.children(s.find_go("Utensils")[0]) if s.tt(g)["m_Name"].startswith("Pot")
            for c in s.components(g) if s.objs[c].type.name == "MonoBehaviour" and "capacity" in s.tt(c)]
    assert pots and all(p == 3 for p in pots)
    assert len(s.children(s.find_go("Chefs")[0])) == 4
    kills = {s.tt(g)["m_Name"]: g for g in s.gameobjects() if s.tt(g)["m_Name"].startswith("KillPlane")}
    assert len(kills) == len(lays), ("kill planes", sorted(kills))
    claimed = 0
    for lay in lays:
        key, pf = lay.lv["key"], f["places"][lay.lv["key"]]
        mine = [g for g in counters if s.tt(g)["m_Name"].startswith("LF|") and at(lay, g)]
        claimed += len(mine)
        stations = sorted(s.tt(g)["m_Name"] for g in mine)
        assert stations == sorted(lay.names.values()), (key, "station markers differ")
        assert len(set(stations)) == len(stations), (key, "duplicate station marker")
        for g in mine:
            nmv = s.tt(g)["m_Name"]
            if nmv.startswith("LF|crate|"):
                st = [c for c in s.components(g) if s.objs[c].type.name == "MonoBehaviour" and s.class_name(c) == "PseudoPrefabDispenserStub"]
                p = s.tt(st[0])["spawnerItemPrefabSO"]
                cab = s.scene.externals[p["m_FileID"] - 1].path.split("/")[-1]
                want = DLC07_POTATO if no_cr and nmv == "LF|crate|pantry.potato" else GOODS[nmv.split(".")[-1]]
                assert (cab, p["m_PathID"]) == want, (nmv, cab, p)
            p = lp(g)
            assert abs(p["x"]) / T <= f["half"]["X"] and abs(p["z"]) / T <= f["half"]["Z"], ("off grid", key, nmv)
        marks = [s.tt(g)["m_Name"] for g in markers if at(lay, g)]
        by = collections.Counter(m.split("|")[1] for m in marks)
        props = sum(1 for row in lay.grid for ch in row if (lay.leg["props"].get(ch) or lay.leg["walkprops"].get(ch, "none")) != "none")
        assert by["prop"] == props, (key, by, props)
        tiles = sum(int(m.split("|")[-1].split("x")[0]) * int(m.split("|")[-1].split("x")[1]) for m in marks if m.split("|")[1] in ("ground", "water"))
        assert tiles == lay.W * lay.H, (key, "ground + water markers do not tile the map", tiles)
        assert f"LF|place|{key}|{lay.W}x{lay.H}" in marks and by["spawn"] == 4, (key, "place or spawn markers")
        for g in counters:  # a pass sends its dirty plates to a return of its own place (the festival's to the festival's)
            st = [c for c in s.components(g) if s.objs[c].type.name == "MonoBehaviour" and s.class_name(c) == "PseudoPrefabServingStationStub"]
            if st and at(lay, g):
                back = [r for r in counters if any(c == s.tt(st[0])["plateReturn"]["m_PathID"] for c in s.components(r))]
                assert len(back) == 1 and at(lay, back[0]), (key, "pass returns plates to another place")
        group_walls = [w for g in markers if at(lay, g) for w in s.children(g) if s.tt(w)["m_Name"].startswith("Col_Wall")]
        assert len(group_walls) == sum(1 for q in lay.grouped if lay.cls(*q) == "blocked"), (key, "group walls", len(group_walls))
        kp = s.tt(s.transform_of(kills["KillPlane" if key == "homestead" else "KillPlane_" + key]))
        assert kp["m_LocalScale"]["x"] == pf["kill"] and abs(kp["m_LocalPosition"]["x"] - PLACES[key][0]) < T, (key, kp)
        if key == "homestead":
            cam = [s.tt(c) for c in s.components(s.find_go("MultiplayerGameCamera")[0]) if "m_minDistance" in s.tt(c)][0]
            got = (cam["m_minDistance"], cam["m_maxDistance"], cam["m_maxUDistance"], cam["m_maxRDistance"])
            assert all(abs(a - b) < 1e-3 for a, b in zip(got, pf["cam"])), (got, pf["cam"])
            # The layout grid must match this bundle: every movable stub's tiles '.', 4 spawns.
            grid = open(os.path.join(HERE, "homestead.grid"), encoding="ascii").read().split("\n")[:-1]
            assert len(grid) == lay.H and all(len(row) == lay.W for row in grid), "grid size"
            assert sorted(ch for row in grid for ch in row if ch not in ". ,") == list(SPAWNS), "grid spawns"
            oc, orow = lay.W // 2, lay.H // 2
            for g in counters:
                if not at(lay, g) or s.tt(g)["m_Name"].startswith(("LF|crate|supply.", "LF|fish|")):
                    continue
                p = lp(g)
                fc, fr = p["x"] / T + oc, orow - p["z"] / T  # a 2-tile sink or pass stands between its tiles
                for c in {math.floor(fc + 1e-3), math.ceil(fc - 1e-3)}:
                    for r in {math.floor(fr + 1e-3), math.ceil(fr - 1e-3)}:
                        assert grid[r][c] == ".", ("grid", s.tt(g)["m_Name"], c, r, grid[r][c])
        print(f"OK {key}: {lay.W}x{lay.H} tiles at x {PLACES[key][0]:g}, stations {len(stations)}, markers {dict(sorted(by.items()))}, "
              f"kill plane x{pf['kill']:g}")
    assert claimed == sum(1 for g in counters if s.tt(g)["m_Name"].startswith("LF|")), "a station outside every place"
    ext = [e.path.split("/")[-1] for e in s.scene.externals]
    assert any(e.endswith(CAB.lower()) for e in ext), "scene not linked to our info CAB"
    ab = [o.read_typetree() for o in s.shared.objects.values() if o.type.name == "AssetBundle"][0]
    assert ab["m_Name"] == f"{SET}/{WORLD['scene']}", ab["m_Name"]
    print(f"OK {WORLD['scene']}: grid half {f['half']['X']}/{f['half']['Z']}, pots {len(pots)}, kill planes {len(kills)}, "
          f"externals {[e for e in ext if e.startswith('cab-')]}")

    env = UnityPy.load(os.path.join(OUT, "info_" + SET))
    sf = list(list(env.files.values())[0].files.values())[0]
    lis = [o.read_typetree() for o in sf.objects.values() if o.type.name == "MonoBehaviour" and "sceneName" in o.read_typetree()]
    sets = [o.read_typetree() for o in sf.objects.values() if o.type.name == "MonoBehaviour" and "levelSetName" in o.read_typetree()]
    assert len(sets) == 1 and sets[0]["levelSetName"] == "The Last Frontier" and sets[0]["version"] == VERSION
    assert sets[0]["uid"] == str(uuid.uuid5(uuid.NAMESPACE_URL, SET))
    assert sf.name == CAB, sf.name
    assert [li["sceneName"] for li in lis] == [WORLD["scene"]], [li["sceneName"] for li in lis]
    li = lis[0]
    want = [(RECIPES[r][0], RECIPES[r][1]) for r in recipe_list(WORLD, no_cr)]
    got = [(sf.externals[p["m_FileID"] - 1].path.split("/")[-1], p["m_PathID"]) for p in li["recipes"]]
    assert got == want, got
    assert "bundle47" in li["dependencies"] and li["maxOrderCount"] == 4
    cfg = [o.read_typetree() for o in sf.objects.values() if o.type.name == "MonoBehaviour" and o.read_typetree().get("m_Name", "").startswith("config_")]
    assert all(c["roundTime"] == 3600 for c in cfg)
    print(f"OK info {li['m_Name']}: '{li['levelName']}' / {li['levelNameZH']}, recipes {len(got)}, deps {li['dependencies']}")
    print("OK info set", sets[0]["levelSetName"], sets[0]["levelSetNameZH"], sets[0]["version"], sets[0]["uid"], CAB)


def main():
    bl.self_check()
    args = sys.argv[1:]
    assert set(args) <= {"--check", "--no-cr"}, "usage: build_frontier.py [--check] [--no-cr]"
    if "--check" in args:
        lays = [Layout(lv) for lv in LEVELS]
        ok = True
        for lay in lays:
            print(f"== {lay.lv['scene']} ({lay.lv['layout']})")
            print(lay.text_map())
            bad = lay.check(lays)
            for (c, r), ch, why in bad:
                print(f"PROBLEM col {c} row {r} {ch!r}: {why}")
            lay.report()
            print("OK" if not bad else f"{len(bad)} problems")
            ok = ok and not bad
        sys.exit(0 if ok else 1)
    build_all("--no-cr" in args)


if __name__ == "__main__":
    main()
