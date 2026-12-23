"""What a dish looks like while it stands in the pot, basket, steamer, mixing bowl or blender it is made in. The pan needs
only in_pan: the game itself shows any model in it. Sizes are the utensils' own: y = 0 is their underside."""
from lvgen import food, looks, menu
from lvgen.clay import Clay, TAU, mix, rgb
from lvgen.food import (SOUP_Y, baguette, baguette_lid, banana, boiled_egg, bun, carrot, chocolate, corn_bits, drizzle, fish, fish_fillet, herbs,
                        leaf_mat, melon, mushroom, noodles, onion_rings, pineapple_bits, potato_bits, prawns, rice, roll, scatter, shredded, strawberry, tomato)
from lvgen.looks import drink, lay, stew_bits

import math

# step -> (how far the food may reach from the middle, how high it lies)
ROOM = dict(pot=(0.40, 0.40), fry=(0.31, 0.05), steam=(0.30, 0.14), mix=(0.38, 0.30), bake=(0.38, 0.20), blend=(0.275, 0.05), pan=(0.35, 0.105))
POT = 0.36 / 0.293  # the pot's soup is this much wider than a bowl's
BASE = dict(Flour=("#f6e9c8", 2), Egg=("#f7c948", 1), Milk=("#fffaf0", 1), Honey=("#e9a02c", 0.7), Chocolate=("#4a2513", 3))  # what colours a batter: colour, share
BITS = dict(  # what stays in pieces in it
    Prawn=lambda: prawns(4, 0.15, size=1.2), Meat=lambda: stew_bits(9, 0.24, "#b5614a", 11, 0.04), Onion=lambda: onion_rings(7, 0.042, 3, spread=0.2),
    Carrot=lambda: shredded(16, 0.22, "#ff9430", 5, 0.012, 0.11), Mushroom=lambda: lay(Clay(), *[(mushroom(0.06), 0.17 * math.sin(a), 0.17 * math.cos(a), a * 57) for a in (0.4, 2.5, 4.6)]),
    Fish=lambda: stew_bits(7, 0.22, "#f4e3c4", 6, 0.05), Potato=lambda: potato_bits(9, 0.23, 4, size=0.045), Corn=lambda: corn_bits(44, 0.26, 7),
    Banana=lambda: lay(Clay(), *[(banana(0.055, 0.02), 0.18 * math.sin(a), 0.18 * math.cos(a), 0, 0.004) for a in (0.2, 1.5, 2.7, 4.0, 5.2)]),
    Chocolate=lambda: lay(Clay(), (chocolate(4, 0.045), 0, 0.1), (chocolate(3, 0.04), 0.08, -0.12, 50)), Honey=lambda: drizzle(0.22, "#ffb52e", 3, 0.012, seed=2),
    Egg=lambda: Clay().ball((-0.14, 0.0, 0.10), (0.055, 0.028, 0.055), "#ffb21c", 2, gloss=0.8), Milk=lambda: drizzle(0.26, "#ffffff", 3, 0.010, seed=5), Flour=lambda: Clay(),
)
SOUPS = {  # the game's soups and what is boiled for a plate: contents -> (broth, what lies in it)
    "Mushroom+Mushroom+Mushroom": lambda: ("#b98a5a", [(mushroom(0.065), 0.13 * math.sin(a), 0.13 * math.cos(a), a * 57) for a in (0.2, 1.4, 2.7, 3.9, 5.2)] + [(herbs(3, 0.09, 1), 0, 0, 0, 0.03)]),
    "Onion+Onion+Onion": lambda: ("#e6bd58", [(onion_rings(9, 0.045, 4, spread=0.18), 0, 0), (herbs(3, 0.09, 2), 0, 0.02, 0, 0.03)]),
    "Tomato+Tomato+Tomato": lambda: ("#dd3f26", [(tomato(0.062), 0.14 * math.sin(a), 0.14 * math.cos(a), a * 57, 0.004) for a in (0.5, 2.0, 3.6, 5.1)] + [(herbs(3, 0.09, 3), 0, 0, 0, 0.02)]),
    "Egg+Tomato": lambda: ("#ee8038", [(tomato(0.062), 0.13, 0.06, 0, 0.004), (tomato(0.058), -0.03, -0.16, 30, 0.004), (boiled_egg(0.075), -0.10, 0.05, 20)]),
    "Rice": lambda: ("#fff8e6", [(rice(0.27, 0.05, "#fffdf6", 2, 120), 0, 0)]), "Noodles": lambda: ("#f3e2b4", [(noodles(0.24, 0.06, "#fffaf0", 12, 12), 0, 0)]),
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
    "Potato": chips, "Fish": lambda: lay(Clay(), (fish_fillet("#e8a13f", 0.15, 0.075), 0, 0.09, 6), (fish_fillet("#e8a13f", 0.15, 0.075, 3), 0, -0.08, -8)),
    **{f: lambda f=f: Clay().put(looks.PIECES[f"fry({f})"](), scale=1.8) for f in ("Meat", "Egg", "Chicken", "Prawn", "Mushroom")},
    "mix(Carrot+Meat+Mushroom)": spring_rolls, "mix(Egg+Flour+Honey)": lambda: donuts("#f5bd5c"), "mix(Chocolate+Egg+Flour)": lambda: donuts("#4a2513"),
}
buns = lambda mark: lay(Clay(), *[(bun(0.115, mark=mark), 0.14 * math.sin(a), 0.14 * math.cos(a), a * 57) for a in (0.5, 2.6, 4.7)])
STEAMED = {
    "mix(Flour+Meat)": lambda: buns("#9a4524"), "mix(Carrot+Flour)": lambda: buns("#ff8a1c"), "mix(Flour+Prawn)": lambda: buns("#f2664a"),
    "Fish": lambda: lay(Clay(), (fish("#b9c6cf", 0.5, "#eef2f0", False), 0, 0, 6)),
}


def cake(*top):
    c = Clay().lathe([(0.36, 0.0), (0.355, 0.05), (0.31, 0.09), (0.2, 0.115), (0, 0.12)], ["#c98a45", "#e0a14a", "#efbb62", "#f4c877"], 26, gloss=0.3)
    return lay(c, *top, y=0.11)


BAKED = {
    "mix(Flour+Milk)": lambda: lay(Clay(), (lay(Clay(), (looks.banh_mi(), 0, 0)), 0, 0, 0, 0, 1.3)), "mix(Egg+Flour+Onion)": lambda: lay(Clay(), (looks.banh_trang_nuong(), 0, 0, 0, 0.05, 1.28)),
    "mix(Banana+Flour+Milk)": lambda: lay(Clay(), (looks.banh_chuoi(), 0, 0, 0, 0, 1.75)), "mix(Egg+Flour+Honey)": lambda: cake((drizzle(0.24, "#ffb52e", 4, 0.012), 0, 0, 0, -0.005)),
    "mix(Carrot+Egg+Flour+Honey)": lambda: cake((drizzle(0.24, "#ffb52e", 3, 0.010), 0, 0, 0, -0.005), *[(carrot(0.05), 0.17 * math.sin(a), 0.17 * math.cos(a), 0, 0.006) for a in (0.3, 1.6, 2.8, 4.1, 5.3)]),
    "mix(Chocolate+Egg+Flour+Honey)": lambda: cake((drizzle(0.27, "#4a2513", 5, 0.016), 0, 0, 0, -0.005), (chocolate(4, 0.05), 0, 0, 0, 0.0)),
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
    """The same, before it is fried, steamed or baked: pale."""
    out = Clay().put(c)
    out.c = [k * 0.45 + rgb("#f6e9c8") * 0.55 for k in out.c]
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


def turns(f):
    """The models a food has in its utensil: '' and, when it looks different once it is ready, ' done'."""
    if f[0] == "bake":
        return [" done"]  # until then it is the mixture in the same bowl
    return ["", " done"] if f[0] == "fry" or f[0] == "steam" and "mix" in contents(f) else [""]


def look(f, name=None):
    """{turn: the model} for each of turns(f). name: our dish, if it is one."""
    step, what = f[0], contents(f)
    dish = getattr(looks, name) if name in menu.OURS else None
    mat = leaf_mat(0.29)
    keep = food.DISHES, food.SHELL
    food.DISHES = food.SHELL = False  # no bowls, glasses, straws or dips in here
    try:
        if step == "pot":
            if what in SOUPS:
                broth, parts = SOUPS[what]()
                dish = lambda: looks.soup(broth, *parts)
            return {"": fit(dish(), step, POT, -SOUP_Y * POT)}
        if step in ("mix", "blend"):
            if step == "blend":
                return {"": fit((SMOOTHIES.get(what) or dish)(), step, (1.9, 1.8, 1.9))}
            return {"": fit(mixture(f), step)}
        done = ({"fry": FRIED, "steam": STEAMED, "bake": BAKED}[step].get(what) or dish)()
        if step == "bake":
            return {" done": fit(done, step)}
        c = fit(done, step, 0.86, 0.0)
        if step == "steam" and "mix" not in what:
            return {"": c.put(mat, (0, ROOM[step][1] - 0.004, 0))}
        return {"": raw(c), " done": c}
    finally:
        food.DISHES, food.SHELL = keep


def states(dishes=menu.FOODS):
    """Everything these dishes have in a utensil at some time: {(step, contents): (food, the name of our dish or None)}."""
    out = {}
    for d in dishes:
        whole = menu.FOODS[d]
        for n in menu.nodes(whole):
            if n[0] not in ("plate", "pan"):
                out[n[0], contents(n)] = n, d if n is whole else out.get((n[0], contents(n)), (n, None))[1]
    return out


def check():
    """Every food has a model for its utensil, and it fits in."""
    for (step, what), (f, name) in states().items():
        models = look(f, name)
        assert list(models) == turns(f), f
        for state, c in models.items():
            p, room = c.arrays()[0].reshape(-1, 3), ROOM[step][0]
            far = float(((p[:, 0] ** 2 + p[:, 2] ** 2) ** 0.5).max())
            assert 0.1 < far <= room, f"{what} in the {step}{state}: reaches {far:.2f} m, there is room for {room}"
