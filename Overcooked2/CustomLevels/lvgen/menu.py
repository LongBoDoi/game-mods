"""What the levels' menus have in common: comparing foods as the game does, scores and stars, and the checks. A food is an ingredient's
name or (step, food, food...). lv is a level's module (floating.py, highland.py) with its INGREDIENTS, OURS, READY, FOODS and ZONES."""
from lvgen.own import label


def key(food):
    """What the game compares: the order of the parts doesn't count, nor which machine mixed them, and one part on a
    plate is just that part."""
    if isinstance(food, str):
        return food
    parts = sorted(map(key, food[1:]))
    if food[0] == "plate" and len(parts) == 1:
        return parts[0]
    return f"{'mix' if food[0] == 'blend' else food[0]}({'+'.join(parts)})"


def leaves(food):
    return [food] if isinstance(food, str) else [x for p in food[1:] for x in leaves(p)]


def nodes(food):
    """The food itself and every prepared food in it."""
    return [] if isinstance(food, str) else [food] + [x for p in food[1:] for x in nodes(p)]


def score(food):
    """As the pack's feast levels do: 20 an ingredient, 20 for the first time it is cooked or mixed, 10 for each more."""
    steps = sum(n[0] != "plate" for n in nodes(food))
    return 20 * len(leaves(food)) + (10 + 10 * steps if steps else 0)


# Seconds one chef has for each ingredient of a dish, from crate to pass, at the fourth star. In the pack's levels with 20 or more
# dishes, 2/3/4 players: 5.8/6.6/6.7 in the middle, 3.9/4.8/5.2 in the hardest twentieth, 4.2 with 4 players in the very hardest.
# Below about 4 nobody can walk, chop and carry. Alone (4.1 in the pack) it is much the same with the game's two chefs, who chop
# each slice five times, as with ChefBots' one chef, who chops it once.
PACE = {1: 4.1, 2: 3.9, 3: 4.4, 4: 4.6}
SHARE = (0.65, 0.78, 0.9, 1)  # of the fourth star. The first then asks for what most of the pack's fourth stars do
TIP = 24  # of 32: 8 for a quick dish, times 4 when they go out from left to right
COOKING = dict(pot=12, pan=12, steam=12, fry=10, bake=10, grill=12, mix=12, blend=12)  # seconds


def stars(seconds, zones):
    """{players: scores for 1-4 stars} for a round, almost out of reach on purpose. Bots of ChefBots are players too.
    zones: for each part of the kitchen, how many stations it has for each step and the foods made there. Needs a board that is
    always full (min_orders = max_orders)."""
    foods = [f for _, cooked in zones for f in cooked]
    size, worth = (sum(map(f, foods)) / len(foods) for f in (lambda x: len(leaves(x)), score))
    out = {}
    for n, pace in PACE.items():
        dishes = n * seconds / (pace * size)
        for i, (stations, cooked) in enumerate(zones):
            for step, time in COOKING.items():
                busy = dishes * sum(x[0] == step for f in cooked for x in nodes(f)) / len(foods) * (time + 4)  # 4 to fill and empty it
                assert busy <= 0.8 * seconds * stations.get(step, 0), f"{n} players: too few stations to {step} in zone {i + 1} for the fourth star"
        out[n] = tuple(round(dishes * (worth + TIP) * part / 50) * 50 for part in SHARE)
    return out


def steps(lv):
    """What is done to food in this level."""
    return {n[0] for f in lv.FOODS.values() for n in nodes(f)}


def takes(lv, step, dishes=None):
    """What goes into the utensil that does this step, for these dishes (or all): {label: food}, and the most of it at once."""
    used = [n for d in dishes or lv.FOODS for n in nodes(lv.FOODS[d]) if n[0] == step]
    return {label(p): p for n in used for p in n[1:]}, max((len(n) - 1 for n in used), default=0)


def elsewhere(lv, zones):
    """What could be cooked outside its zone, also with ingredients carried there: {dish: [its parts that could]}, and the dishes
    that could be made without their zone at all. zones: the ingredients that lie in each zone of lv.ZONES."""
    into = [{step: {key(p) for p in takes(lv, step, z)[0].values()} for step in COOKING} for z in lv.ZONES]
    for i in into:
        i["mix"] = i["blend"] = i["mix"] | i["blend"]  # the game takes a mixing bowl and a blender for the same
    parts, whole = {}, []
    for own, dishes in enumerate(lv.ZONES):
        for d in dishes:
            cooked = [n for n in nodes(lv.FOODS[d]) if n[0] not in ("plate", "bake")]  # an oven takes any bowl: what counts is who can mix it
            can = [n for n in cooked if any({key(p) for p in n[1:]} <= i[n[0]] for z, i in enumerate(into) if z != own)]
            if can:
                parts[d] = can
            if len(can) == len(cooked) and (cooked or any(set(leaves(lv.FOODS[d])) <= set(z) for i, z in enumerate(zones) if i != own)):
                whole.append(d)
    return parts, whole


def unfinished(lv):
    """Every state of a plate on its way to one of our dishes, except those that are a dish themselves."""
    done, out = {key(f) for f in lv.FOODS.values()}, {}
    for food in lv.OURS.values():
        if food[0] == "plate":
            parts = food[1:]
            for mask in range(1, 2 ** len(parts) - 1):
                some = ("plate", *(p for i, p in enumerate(parts) if mask >> i & 1))
                if key(some) not in done:
                    out.setdefault(key(some), some)
    return list(out.values())


def check(lv):
    assert sorted(d for zone in lv.ZONES for d in zone) == sorted(lv.FOODS), "each dish belongs in one zone"
    keys = {}
    for name, food in lv.FOODS.items():
        assert key(food) not in keys, f"{name} is made of the same as {keys[key(food)]}: the game would keep only one"
        keys[key(food)] = name
        assert set(leaves(food)) <= set(lv.INGREDIENTS), name
        assert all(n[0] == "plate" or all(isinstance(p, str) or p[0] == "mix" for p in n[1:]) for n in nodes(food)), f"{name}: only a mix goes from one utensil to the next"
    mixes = {key(n) for f in lv.OURS.values() for n in nodes(f) if n[0] == "mix"}
    assert not mixes & set(keys), "a batter that is also a drink"
    assert key(("plate", "Egg")) == "Egg" and key(("blend", "Milk", "Ice")) == key(("mix", "Ice", "Milk")) and key(("pot", "Egg")) != key(("pan", "Egg"))
    assert score(("pot", "Rice")) == 40 and score(("plate", "Egg")) == 20 and score(("plate", ("bake", ("mix", "Flour", "Milk", "Meat")), "Carrot")) == 110
    assert stars(460, [(dict(pot=9), [("pot", "Rice", "Rice")])])[4] == (10900, 13100, 15100, 16800)  # 200 dishes of 60 + 24
