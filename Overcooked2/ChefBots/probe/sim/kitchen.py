"""Writes what the offline kitchen (Kitchen.cs) has to know about a level: the map and its zones, what each crate gives, what the
cookers of each zone take, and the dishes. Usage: kitchen.py <file to write> [module of CustomLevels/generator/lvgen/levels, default floating]"""
import importlib, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), *[".."] * 3, "CustomLevels", "generator"))
import build_level as bl
from lvgen.dishes import menu


def text(food):
    return food if isinstance(food, str) else f"({food[0]} {' '.join(map(text, food[1:]))})"


lv = importlib.import_module("lvgen.levels." + (sys.argv[2] if len(sys.argv) > 2 else "floating"))
layout = os.path.join(bl.ROOT, lv.LAYOUT)
grid, crates = bl.load_layout(layout)
zones = [line.split()[1] for line in open(layout, encoding="utf-8") if line.startswith("#!zones")]
assert list(map(len, zones)) == list(map(len, grid)), "the zones' map must be as large as the kitchen's"
lines = ["row " + row for row in grid] + ["zone " + row for row in zones] + [f"crate {letter} {food}" for letter, food in crates.items()]
for zone, dishes in enumerate(lv.ZONES, 1):
    for step in menu.COOKING:
        foods, most = menu.takes(lv, step, dishes)
        if foods and step != "bake":  # an oven takes any bowl
            lines.append(f"takes {zone} {step} {most} " + " ; ".join(map(text, foods.values())))
zone_of = {dish: zone for zone, dishes in enumerate(lv.ZONES, 1) for dish in dishes}
for dish, food in lv.FOODS.items():
    lines.append(f"dish {dish} {zone_of[dish]} {menu.score(food)} {int(food[0] == 'blend')} {text(food)}")  # 1: in a glass
with open(sys.argv[1], "w", encoding="utf-8") as f:
    f.write("\n".join(lines) + "\n")
