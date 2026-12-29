"""Generate the set "Kingdom of the Deep" (OC2DIYLevel): two kitchens under the sea, with 196 dishes of our own. build_market.py does the
work, see there; this file names the set, its levels (Turtleback Reef: lvgen/levels/turtleback.py, ../levels/turtleback/; Lantern Trench:
lanterntrench) and two cookers that the Markets of Vietnam don't have: J griddle pan on a hob, D roasting tray in an oven.
Output: ../sets/deepsea/{info_deepsea, s_deepsea_1, s_deepsea_2}, beside FoodInside.dll.
  python build_deepsea.py [--check | --dll]      as build_market.py
"""
import hashlib
import os

import build_level as bl
import build_market as bm
from lvgen import own
from lvgen.levels import lanterntrench, turtleback

bm.LEVELS, bm.SET, bm.VERSION, bm.NAME, bm.NAME_ZH = (turtleback, lanterntrench), "deepsea", "1.1.0", "Kingdom of the Deep", "深海王国"
bm.CAB, bm.OUT, own.UIDS = "CAB-" + hashlib.md5(b"deepsea-info-v1").hexdigest(), os.path.join(bl.ROOT, "sets", bm.SET), 770_001_000
bm.STATIONS.update(J=bm.STATIONS["H"], D=bm.STATIONS["O"])
bm.UTENSILS.update(J=(bm.S2(-3132471699130758701), "GriddlePan", "griddle"), D=((own.C03, 2012450957933735909), "RoastingTray", "roast"))
bm.COOKERS.update(J="griddle", D="roast")
bm.clay.Palette.levels = 255  # or the sea floor shows rings
bm.LAID = True

if __name__ == "__main__":
    bm.main()
