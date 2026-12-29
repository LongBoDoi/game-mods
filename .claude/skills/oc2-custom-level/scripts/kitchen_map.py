"""One HTML file that shows a kitchen from above, for the user to look at without the game: areas, the way a chef walks for each
dish, how busy each station is, left against right. Everything is inside the file; it opens with a double click.
  kitchen_map.py highland                                    a module of lvgen/levels -> CustomLevels/levels/highland/map.html (in git),
                                                             and the layout's data as shots/<level>-<version>.json
  kitchen_map.py highland --before OLD.json                  the same, with a switch to the older layout that such a file holds
  kitchen_map.py highland --photo FILE.png "What it shows"   adds a photo of the probe (can be given more than once; the first is shown large)
Start it with scripts/py, as a background command: drawing 100 dishes takes some minutes. For levels with zones (ZONES).
The page is kitchen_map.html next to this file. The names of dishes and areas are in names.json next to the layout,
and what is in the space that the stations close in ("space")."""
import argparse
import base64
import importlib
import io
import json
import os
import sys
from concurrent.futures import ProcessPoolExecutor

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
LEVELS = os.environ.get("LEVELS") or os.path.join(HERE, "../../../../Overcooked2/CustomLevels")
sys.path.insert(0, os.path.join(LEVELS, "generator"))
import build_market as bm  # noqa: E402
from lvgen import clay
from lvgen.dishes import food as F, inside  # noqa: E402

CELL = 96


def level(name):
    lv = importlib.import_module("lvgen.levels." + name)
    importlib.import_module(getattr(lv, "BUILD", "build_market"))  # the script of its set gives the version and the letters
    return lv


def jar(glass, lid):
    return clay.Clay().lathe([(0, 0), (.13, 0), (.15, .04), (.15, .2), (.11, .25), (.11, .29), (0, .29)], [glass] * 4 + [lid] * 3, 22, gloss=.8)


def sack(cloth="#f3e6c8"):
    return clay.Clay().lathe([(0, 0), (.14, 0), (.17, .06), (.17, .1), (.165, .17), (.13, .24), (.05, .27), (.10, .34), (0, .33)], [cloth] * 3 + ["#b5462f"] + [cloth] * 2 + ["#d9c49a", cloth], 22)


def ball(size, colour, herb=False):
    c = clay.Clay().ball((0, size[1], 0), size, colour, 3, gloss=.6)
    return c.put(F.herbs(3, .07, 1), (0, 2 * size[1] - .02, 0)) if herb else c


CRATE = dict(  # what lies in a crate; an ingredient that isn't here is shown as its raw piece on a plate
    Rice=lambda: F.rice(.17, .12), Noodles=lambda: F.noodles(.2, .08), Chicken=lambda: F.drumstick("#f0c9a0"), Prawn=F.prawn, Fish=lambda: F.fish("#7fa3bd", .4, "#eef2f0", False),
    Egg=lambda: ball((.1, .13, .1), "#f3d3ac"), Flour=sack, Lettuce=lambda: F.lettuce(6, .15, 3, spread=360), Tomato=lambda: ball((.13, .11, .13), "#e23b26", True), Mushroom=lambda: F.mushroom(.12),
    Potato=lambda: ball((.16, .1, .11), "#c9985a"), Chocolate=lambda: F.chocolate(4, .05), Honey=lambda: jar("#eda11e", "#7a4a1c"), Milk=lambda: jar("#fdfbf4", "#4a90d9"), Pineapple=lambda: F.pineapple(.12, .03),
    Melon=lambda: F.melon(.16), Strawberry=lambda: F.strawberry(.1), Corn=lambda: F.corn_cob(.3, .07), BokChoy=lambda: F.bok_choy(.2), Orange=lambda: F.orange(.12, .03), Peach=lambda: F.peach(.12, .05), Ice=lambda: F.ice(5, .09, 5, .05),
    Cheese=lambda: F.cheese(.17), Beans=lambda: F.beans(40, .15, 3, size=.026), Cherry=lambda: F.cherry(.07), Raspberry=lambda: F.blackberry(.1, "#e0245a"),
    Pasta=lambda: F.noodles(.2, .08, "#f3c65a"), Blueberry=lambda: ball((.13, .12, .13), "#4a5fb8").ball((0, .235, -.035), (.055, .02, .055), "#283468", 1))


def crate(lv, name):
    return (CRATE.get(name) or lv.LOOKS.PIECES.get(f"raw({name})") or lv.LOOKS.PIECES[name])()


def part(lv, p):
    if isinstance(p, str):
        return (lv.LOOKS.PIECES.get(p) or CRATE[p])()
    return (lv.LOOKS.PIECES.get(bm.label(p)) or inside.FRIED[p[1]])()


def dish(lv, name):
    """Our dish as on its ticket; one of the game's as it looks in its utensil, or its parts side by side."""
    if name in lv.OURS:
        return getattr(lv.LOOKS, name)()
    f = lv.FOODS[name]
    if f[0] in lv.RAW_DONE:
        return lv.RAW_DONE[f[0]][f[1]][1]()
    if f[0] != "plate":
        return list(inside.look(f).values())[-1]
    parts = [part(lv, p) for p in f[1:]]
    return lv.LOOKS.lay(clay.Clay(), *[(m, x, z) for m, (x, z) in zip(parts, bm.SPOTS[len(parts)])])


def picture(job):
    make, module, name = job
    im = clay.picture(make(level(module), name))
    im = im.crop(im.getbbox())
    im.thumbnail((CELL - 4, CELL - 4), Image.LANCZOS)
    out = Image.new("RGBA", (CELL, CELL))
    out.paste(im, ((CELL - im.width) // 2, (CELL - im.height) // 2))
    return out


def uri(im, kind, **how):
    f = io.BytesIO()
    im.save(f, kind, **how)
    return f"data:image/{kind.lower()};base64," + base64.b64encode(f.getvalue()).decode()


def sheet(jobs, ex):
    s = Image.new("RGBA", (CELL * 10, CELL * -(-len(jobs) // 10)))
    for i, im in enumerate(ex.map(picture, jobs)):
        s.paste(im, (i % 10 * CELL, i // 10 * CELL))
    return uri(s, "WEBP", quality=88, method=6)


def layout(lv, said):
    lines = open(os.path.join(LEVELS, lv.LAYOUT), encoding="utf-8").read().splitlines()
    zones = [x.split()[1] for x in lines if x.startswith("#!zones")]
    rows = [x for x in lines if x and not x.startswith("#")]
    assert zones, "no #!zones map in " + lv.LAYOUT
    return dict(label=bm.VERSION, map=[x.ljust(max(map(len, rows))) for x in rows], zones=zones, crates=dict(x.split("=") for l in lines if l.startswith("#!crates") for x in l.split()[1:]),
                areas=[list(z) for z in lv.ZONES], names=said.get("areas") or [f"Area {i + 1}" for i in range(len(lv.ZONES))], food=lv.FOODS)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("level")
    ap.add_argument("--before")
    ap.add_argument("--photo", nargs=2, action="append", default=[])
    a = ap.parse_args()
    lv = level(a.level)
    words, file = os.path.join(LEVELS, os.path.dirname(lv.LAYOUT), "names.json"), lv.NAME.replace(" ", "").lower()
    said = json.load(open(words, encoding="utf-8")) if os.path.exists(words) else {}
    now = layout(lv, said)
    shots = os.path.join(LEVELS, "shots")
    os.makedirs(shots, exist_ok=True)
    data = dict(title=lv.NAME, names=said.get("names", {}), space=said.get("space", ""), dishes=list(lv.FOODS), foods=list(lv.INGREDIENTS), now=now,
                photos=[[uri(Image.open(f).convert("RGB"), "JPEG", quality=88), text] for f, text in a.photo])
    if a.before:
        data["before"] = json.load(open(a.before, encoding="utf-8"))
        data["foods"] += sorted(set(data["before"]["crates"].values()) - set(data["foods"]))
    with ProcessPoolExecutor(max(1, (os.cpu_count() or 2) // 2)) as ex:
        dishes, foods = sheet([(dish, a.level, n) for n in data["dishes"]], ex), sheet([(crate, a.level, n) for n in data["foods"]], ex)
    page = open(os.path.join(HERE, "kitchen_map.html"), encoding="utf-8").read()
    for key, value in (("__DATA__", json.dumps(data, ensure_ascii=False).replace("</", "<\\/")), ("__DISHES__", dishes), ("__FOOD__", foods)):
        assert page.count(key) == 1, key
        page = page.replace(key, value)
    out = os.path.join(LEVELS, os.path.dirname(lv.LAYOUT), "map.html")
    open(out, "w", encoding="utf-8").write(page)
    json.dump(now, open(os.path.join(shots, f"{file}-{bm.VERSION}.json"), "w", encoding="utf-8"), ensure_ascii=False)
    print(os.path.abspath(out), f"{len(page) / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
