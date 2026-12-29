"""What a dish looks like while it stands in the pot, basket, steamer, mixing bowl or blender it is made in. The pan needs
only in_pan: the game itself shows any model in it. Sizes are the utensils' own: y = 0 is their underside."""
import numpy as np

from lvgen.dishes import food, looks, menu
from lvgen.clay import GLOW, Clay, TAU, mix, rgb
from lvgen.dishes.food import (SOUP_Y, apple_slices, baguette, baguette_lid, banana, beans, blackberry, boiled_egg, bun, carrot, cheese, chocolate, corn_bits, drizzle, fish, fish_fillet,
                        herbs, leaf_mat, melon, mushroom, noodles, onion_rings, pie, pineapple_bits, potato_bits, prawns, rice, roll, sausage, scatter, shredded, strawberry, tomato)
from lvgen.dishes.looks import drink, lay, stew_bits

import math

# step -> (how far the food may reach from the middle, how high it lies)
ROOM = dict(pot=(0.40, 0.40), fry=(0.31, 0.05), steam=(0.30, 0.14), mix=(0.38, 0.30), bake=(0.38, 0.20), blend=(0.275, 0.05), pan=(0.35, 0.105),
            griddle=(0.42, 0.185), roast=(0.35, 0.085))  # the griddle's food lies on the cross that divides it, 0.19 high
POT = 0.36 / 0.293  # the pot's soup is this much wider than a bowl's
BASE = dict(Flour=("#f6e9c8", 2), Egg=("#f7c948", 1), Milk=("#fffaf0", 1), Honey=("#e9a02c", 0.7), Chocolate=("#4a2513", 3),  # what colours a batter: colour, share
            Cheese=("#ffd257", 1), Strawberry=("#ff7d92", 1), Blackberry=("#7a4a9a", 1))
strewn = lambda n, r, seed, make: lay(Clay(), *[(make(), x, z, yaw) for x, _, z, yaw in scatter(n, r, seed)])
def fish_bits():
    """Raw fish, diced: pink, the skin on one side."""
    one = lambda i: Clay().ball((0, 0.034, 0), (0.05, 0.032, 0.036), ("#f7a99a", "#fbc4b4")[i % 2], 2, 0.05, i, 0.5, gloss=0.5).ball((0, 0.034, 0.03), (0.051, 0.033, 0.010), "#5f8db0", 1, box=0.5, gloss=0.8)
    return lay(Clay(), *[(one(i), x, z, yaw % 100 - 50) for i, (x, _, z, yaw) in enumerate(scatter(7, 0.21, 6))])


BITS = dict(  # what stays in pieces in it
    Prawn=lambda: prawns(4, 0.15, size=1.2), Meat=lambda: stew_bits(9, 0.24, "#b5614a", 11, 0.04), Onion=lambda: onion_rings(7, 0.042, 3, spread=0.2),
    Carrot=lambda: shredded(16, 0.22, "#ff9430", 5, 0.012, 0.11), Mushroom=lambda: lay(Clay(), *[(mushroom(0.06), 0.17 * math.sin(a), 0.17 * math.cos(a), a * 57) for a in (0.4, 2.5, 4.6)]),
    Chicken=lambda: stew_bits(8, 0.22, "#f0c9a0", 9, 0.045),
    Fish=fish_bits, Potato=lambda: potato_bits(9, 0.23, 4, size=0.045), Corn=lambda: corn_bits(44, 0.26, 7),
    Banana=lambda: lay(Clay(), *[(banana(0.055, 0.02), 0.18 * math.sin(a), 0.18 * math.cos(a), 0, 0.004) for a in (0.2, 1.5, 2.7, 4.0, 5.2)]),
    Chocolate=lambda: lay(Clay(), (chocolate(4, 0.045), 0, 0.1), (chocolate(3, 0.04), 0.08, -0.12, 50)), Honey=lambda: drizzle(0.22, "#ffb52e", 3, 0.012, seed=2),
    Egg=lambda: Clay().ball((-0.14, 0.0, 0.10), (0.055, 0.028, 0.055), "#ffb21c", 2, gloss=0.8), Milk=lambda: drizzle(0.26, "#ffffff", 3, 0.010, seed=5), Flour=lambda: Clay(),
    Cheese=lambda: strewn(4, 0.17, 2, lambda: cheese(0.11)), Sausage=lambda: strewn(4, 0.16, 9, lambda: sausage(0.17, 0.034, "#c9604a", 0)), Salmon=lambda: stew_bits(7, 0.22, "#f58a5c", 6, 0.05),
    Beans=lambda: beans(34, 0.24, 5, "#ffc72e", 0.022), Strawberry=lambda: strewn(5, 0.2, 8, lambda: strawberry(0.05)), Blackberry=lambda: strewn(5, 0.2, 6, lambda: blackberry(0.042)),
    Cherry=lambda: strewn(7, 0.22, 4, lambda: Clay().ball((0, 0.03, 0), 0.036, "#c3142d", 2, gloss=1.0)), Apple=lambda: strewn(3, 0.16, 7, lambda: apple_slices(3, 0.06, 0.045)),
)
SOUPS = {  # the game's soups and what is boiled for a plate: contents -> (broth, what lies in it)
    "Mushroom+Mushroom+Mushroom": lambda: ("#b98a5a", [(mushroom(0.065), 0.13 * math.sin(a), 0.13 * math.cos(a), a * 57) for a in (0.2, 1.4, 2.7, 3.9, 5.2)] + [(herbs(3, 0.09, 1), 0, 0, 0, 0.03)]),
    "Onion+Onion+Onion": lambda: ("#e6bd58", [(onion_rings(9, 0.045, 4, spread=0.18), 0, 0), (herbs(3, 0.09, 2), 0, 0.02, 0, 0.03)]),
    "Tomato+Tomato+Tomato": lambda: ("#dd3f26", [(tomato(0.062), 0.14 * math.sin(a), 0.14 * math.cos(a), a * 57, 0.004) for a in (0.5, 2.0, 3.6, 5.1)] + [(herbs(3, 0.09, 3), 0, 0, 0, 0.02)]),
    "Egg+Tomato": lambda: ("#ee8038", [(tomato(0.062), 0.13, 0.06, 0, 0.004), (tomato(0.058), -0.03, -0.16, 30, 0.004), (boiled_egg(0.075), -0.10, 0.05, 20)]),
    "Noodles": lambda: ("#f3e2b4", [(noodles(0.24, 0.06, "#fffaf0", 12, 12), 0, 0)]),
    "Prawn": lambda: ("#f3c9a4", [(prawns(5, 0.14, size=1.25), 0, 0)]), "Meat": lambda: ("#c99a72", [(food.meat_slices(5, "#b8654a", "#e2a78f", 0.1, 0.07), 0, 0, 15)]),
    "Chicken": lambda: ("#ecd193", [(shredded(26, 0.18, "#fbe3bb", 16, 0.016, 0.14), 0, 0)]), "Corn": lambda: ("#e9dc9a", [(looks.bap_luoc(), 0, 0.02, 0, 0, 0.85)]),
}
SMOOTHIES = {
    "Melon+Melon+Melon": lambda: drink("#f4574c", (melon(0.09), 0, 0), foam="#ff9a90"),
    "Strawberry+Strawberry+Strawberry": lambda: drink("#e8364f", (strawberry(0.05), 0, 0, 0, 0.0), foam="#ff8fa3"),
    "Banana+Banana+Pineapple+Pineapple": lambda: drink("#ffd23c", (pineapple_bits(4, 0.05, 1), 0, 0), foam="#fff0a0", layers=[(0.45, "#f8e27c")]),
    "Banana+Melon+Pineapple+Strawberry": lambda: drink("#f4574c", (strawberry(0.045), 0.03, 0.02), (banana(0.045), -0.05, -0.02), foam="#ffc0a8", layers=[(0.3, "#ffd23c"), (0.6, "#ff8f3c")]),
}


def donuts(top):
    ring = lambda: Clay().lathe([(0.035, 0.03), (0.055, 0.006), (0.09, 0.0), (0.12, 0.02), (0.125, 0.04), (0.11, 0.062), (0.085, 0.07), (0.055, 0.06), (0.035, 0.03)],
                                ["#d98a35"] * 4 + [top] * 4, 20, gloss=0.4)
    return lay(Clay(), *[(ring(), 0.145 * math.sin(a), 0.145 * math.cos(a)) for a in (0.0, TAU / 3, TAU * 2 / 3)])


def chips():
    c = Clay()
    for i, (x, _, z, yaw) in enumerate(scatter(34, 0.22, 3)):
        c.ball((x, 0.02 + 0.03 * (i % 3), z), (0.016, 0.016, 0.075), mix("#f4c23f", "#d98a35", 0.12 * (i % 4)), 1, box=0.8, yaw=yaw, pitch=9 * (i % 3 - 1))
    return c


def spring_rolls():
    fried = lambda i: roll(0.22, 0.038, "#d98a2f", ("#7a3b14", "#ff9430", "#fff0c8"), bump=0.05, seed=i)
    return lay(Clay(), *[(fried(i), 0, -0.13 + 0.088 * i, 4 * (-1) ** i, 0.0) for i in range(4)], (fried(5), 0, 0.0, 82, 0.07))


FRIED = {
    "Potato": chips,
    **{f: lambda f=f: Clay().put(looks.PIECES[f"fry({f})"](), scale=1.8) for f in ("Meat", "Egg", "Chicken", "Prawn", "Salmon")},
    "mix(Carrot+Meat+Mushroom)": spring_rolls, "mix(Egg+Flour+Honey)": lambda: donuts("#f5bd5c"), "mix(Chocolate+Egg+Flour)": lambda: donuts("#4a2513"),
}
buns = lambda mark: lay(Clay(), *[(bun(0.115, mark=mark), 0.14 * math.sin(a), 0.14 * math.cos(a), a * 57) for a in (0.5, 2.6, 4.7)])
STEAMED = {
    "mix(Flour+Meat)": lambda: buns("#9a4524"), "mix(Carrot+Flour)": lambda: buns("#ff8a1c"), "mix(Flour+Prawn)": lambda: buns("#f2664a"),
    "Fish": lambda: lay(Clay(), (fish("#b9c6cf", 0.5, "#eef2f0", False), 0, 0, 6)), "Rice": lambda: Clay().put(rice(0.25, 0.12, "#fffdf6", 2, 120), (0, 0.02, 0)),
}


PIE = dict(Apple=lambda: apple_slices(2, 0.045, 0.03), Cherry=lambda: Clay().ball((0, 0.012, 0), 0.03, "#c3142d", 2, gloss=1.0), Blackberry=lambda: blackberry(0.03))  # what looks out of a fruit pie


def cake(*top):
    c = Clay().lathe([(0.36, 0.0), (0.355, 0.05), (0.31, 0.09), (0.2, 0.115), (0, 0.12)], ["#c98a45", "#e0a14a", "#efbb62", "#f4c877"], 26, gloss=0.3)
    return lay(c, *top, y=0.11)


BAKED = {
    "mix(Flour+Milk)": lambda: lay(Clay(), (lay(Clay(), (looks.banh_mi(), 0, 0)), 0, 0, 0, 0, 1.3)), "mix(Egg+Flour+Mushroom)": lambda: lay(Clay(), (looks.banh_trang_nuong(), 0, 0, 0, 0.05, 1.28)),
    "mix(Banana+Flour+Milk)": lambda: lay(Clay(), (looks.banh_chuoi(), 0, 0, 0, 0, 1.75)), "mix(Egg+Flour+Honey)": lambda: cake((drizzle(0.24, "#ffb52e", 4, 0.012), 0, 0, 0, -0.005)),
    "mix(Carrot+Egg+Flour+Honey)": lambda: cake((drizzle(0.24, "#ffb52e", 3, 0.010), 0, 0, 0, -0.005), *[(carrot(0.05), 0.17 * math.sin(a), 0.17 * math.cos(a), 0, 0.006) for a in (0.3, 1.6, 2.8, 4.1, 5.3)]),
    "mix(Chocolate+Egg+Flour+Honey)": lambda: cake((drizzle(0.27, "#4a2513", 5, 0.016), 0, 0, 0, -0.005), (chocolate(4, 0.05), 0, 0, 0, 0.0)),
    **{f"mix({'+'.join(sorted(('Flour', 'Milk', f)))})": lambda f=f: Clay().put(looks.PIECES[f"bake(mix(Flour+Milk+{f}))"](), scale=1.75) for f in ("Meat", "Egg", "Chicken", "Fish", "Prawn", "Mushroom")},
    **{f"mix({'+'.join(sorted(('Egg', 'Flour', *fruit)))})": lambda filling=filling, fruit=fruit: Clay().put(pie(filling, *[(PIE[f](), 0.1 * math.sin(a), 0.1 * math.cos(a), 0, 0) for f, a in zip(fruit * 6, (0.4, 1.4, 2.5, 3.5, 4.6, 5.6))]), scale=1.72)
       for filling, *fruit in (("#e9b64a", "Apple"), ("#b3122a", "Cherry"), ("#4a2160", "Blackberry"), ("#c8402a", "Apple", "Cherry"), ("#6a3a70", "Apple", "Blackberry"))},
}


def contents(f):
    """The parts of a food in the order the game doesn't care about: 'Meat+Noodles+Onion'."""
    return "+".join(sorted(map(menu.key, f[1:])))


def mixture(f):
    """What is mixed, before anything is done with it; it reaches 0.36 from the middle."""
    parts = [p for p in dict.fromkeys(f[1:])]
    base = [BASE[p] for p in parts if p in BASE] or [("#c08a68", 1)]
    colour = sum((rgb(c) * share for c, share in base), 0 * rgb("#000000")) / sum(share for _, share in base)
    c = Clay().lathe([(0.36, -0.02), (0.355, 0.0), (0.2, 0.008), (0, 0.004)], [mix(colour, "#8a6a3a", 0.12), colour, mix(colour, "#ffffff", 0.18)], 28, gloss=0.5)
    c.put(drizzle(0.3, mix(colour, "#ffffff", 0.45), 3, 0.009, seed=len(parts)), (0, 0.004, 0))
    return lay(c, *[(BITS[p](), 0, 0, 40 * i) for i, p in enumerate(parts)], y=0.01)


def raw(c):
    """The same, before it is fried, steamed or baked: pale, and no part of it shines yet."""
    out = Clay().put(c)
    out.c, out.g = [k * 0.45 + rgb("#f6e9c8") * 0.55 for k in out.c], [np.where(g < GLOW, g, 0.3) for g in out.g]
    return out


def fit(c, step, scale=1.0, up=0.0):
    return Clay().put(c, (0, ROOM[step][1] + up, 0), scale=scale)


def in_pan(make):
    """What make() makes, as large as the pan has room for, on its floor."""
    keep, food.DISHES = food.DISHES, False
    try:
        c = make()
    finally:
        food.DISHES = keep
    p = c.arrays()[0].reshape(-1, 3)
    return fit(c, "pan", min(1.7, ROOM["pan"][0] / float(((p[:, 0] ** 2 + p[:, 2] ** 2) ** 0.5).max())))


def on_skewer(make):
    """What make() makes, thick enough to hide the game's metal skewer, which runs 0.05 above the middle of the food."""
    c = make()
    p = c.arrays()[0].reshape(-1, 3)[:, :2]
    thin = min(float((p @ (math.cos(k * TAU / 32), math.sin(k * TAU / 32))).max()) for k in range(32))
    return Clay().put(c, scale=(0.13 / thin, 0.13 / thin, 1))


def turns(f):
    """The models a food has in its utensil: '' and, when it looks different once it is ready, ' done'."""
    if f[0] in ("bake", "griddle", "roast"):
        return [" done"]  # until then it is the mixture in the same bowl, or the game shows each food by itself
    return ["", " done"] if f[0] == "fry" or f[0] == "steam" and "mix" in contents(f) else [""]


OTHERWISE = {"bap_luoc", "banh_mi", "cha_gio", "banh_trang_nuong", "banh_chuoi"}  # Floating Market's dishes that look otherwise in their utensil than on the plate


def look(f, dish=None):
    """{turn: the model} for each of turns(f). dish: the function that makes it, if it is one of our dishes."""
    step, what = f[0], contents(f)
    ours = {} if dish and dish.__name__ not in OTHERWISE else {"pot": SOUPS, "blend": SMOOTHIES, "fry": FRIED, "steam": STEAMED, "bake": BAKED}.get(step, {})
    assert step == "mix" or what in ours or dish, f"no model for {what} in the {step}: lvgen/inside.py needs one"
    mat = leaf_mat(0.29)
    keep = food.DISHES, food.SHELL
    food.DISHES = food.SHELL = False  # no bowls, glasses, straws or dips in here
    try:
        if step == "pot":
            if what in ours:
                broth, parts = ours[what]()
                dish = lambda: looks.soup(broth, *parts)
            return {"": fit(dish(), step, POT, -SOUP_Y * POT)}
        if step in ("mix", "blend"):
            if step == "blend":
                return {"": fit((ours.get(what) or dish)(), step, (1.9, 1.8, 1.9))}
            return {"": fit(mixture(f), step)}
        done = (ours.get(what) or dish)()
        if step in ("bake", "griddle", "roast"):
            return {" done": fit(done, step, 1.2 if step == "griddle" else 1.0)}
        c = fit(done, step, 0.86, 0.0)
        if step == "steam" and "mix" not in what:
            return {"": c.put(mat, (0, ROOM[step][1] - 0.004, 0))}
        return {"": raw(c), " done": c}
    finally:
        food.DISHES, food.SHELL = keep


def states(lv):
    """Everything the level's dishes have in a utensil at some time, except where the game itself shows our models (lv.RAW_DONE):
    {(step, contents): (food, the function of our dish or None)}."""
    out = {}
    for d, whole in lv.FOODS.items():
        for n in menu.nodes(whole):
            if n[0] != "plate" and n[0] not in lv.RAW_DONE:
                out[n[0], contents(n)] = n, getattr(lv.LOOKS, d) if n is whole and d in lv.OURS else out.get((n[0], contents(n)), (n, None))[1]
    return out


def check(lv):
    """Every food has a model for its utensil, and it fits in."""
    for step, foods in lv.RAW_DONE.items():
        for what, f in menu.takes(lv, step)[0].items():
            assert f in foods, f"RAW_DONE doesn't say how {what} looks in the {step}"
    for (step, what), (f, dish) in states(lv).items():
        models = look(f, dish)
        assert list(models) == turns(f), f
        for state, c in models.items():
            p, room = c.arrays()[0].reshape(-1, 3), ROOM[step][0]
            far = float(((p[:, 0] ** 2 + p[:, 2] ** 2) ** 0.5).max())
            assert 0.1 < far <= room, f"{what} in the {step}{state}: reaches {far:.2f} m, there is room for {room}"
