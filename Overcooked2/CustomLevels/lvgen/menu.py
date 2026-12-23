"""The Floating Market's menu: what each dish is made of. A food is an ingredient's name or (step, food, food...)."""
from lvgen.own import C01, C02, label

C03 = "cab-8def1e947f120a70ff0092bb160ac4c0"  # common03
INGREDIENTS = dict(  # the item a crate gives: (cab, pathID)
    Rice=(C01, -8670911447932211925), Meat=(C01, 3020684563311488186), Chicken=(C01, 4818150036256072635), Prawn=(C01, 936874230012993748),
    Fish=(C01, 8664366297938668871), Egg=(C01, 1519280990190962054), Flour=(C01, -2295011524282671699), Lettuce=(C01, -2175138627486217559),
    Cucumber=(C01, -9040612660942721842), Carrot=(C01, -3416204759814629973), Tomato=(C01, 631046597550016836), Onion=(C01, 7009692019339760123),
    Mushroom=(C01, 8652536356244626701), Potato=(C01, -1420141834058446389), Chocolate=(C01, 63961291923453116), Honey=(C01, 301736182680909778),
    Banana=(C02, 2558458878379398736), Pineapple=(C02, -5968134740824987020), Melon=(C02, 4931311237592101262), Strawberry=(C02, -3674008091945701824),
    Noodles=(C03, -7392357383815109296), Corn=(C03, -564474155434211055), BokChoy=(C03, -8202317428099750613), Orange=(C03, -4071965557457474683),
    Peach=(C03, -520013044619083235), Milk=(C03, 7821462315398322541), Ice=(C03, -7676813877525763498),
)

LOAF = ("bake", ("mix", "Flour", "Milk"))
RICE, NOODLES = ("pot", "Rice"), ("pot", "Noodles")
OURS = dict(  # the names are functions in lvgen.looks
    # noodle soups, congee, soups and stews
    pho_bo=("pot", "Noodles", "Meat", "Onion"), pho_ga=("pot", "Noodles", "Chicken", "Onion"), hu_tieu=("pot", "Noodles", "Prawn", "Meat"),
    bun_ca=("pot", "Noodles", "Fish", "Tomato"), bun_rieu=("pot", "Noodles", "Prawn", "Tomato"), mi_trung=("pot", "Noodles", "Egg", "BokChoy"),
    bun_nam=("pot", "Noodles", "Mushroom", "BokChoy"), mien_ga=("pot", "Noodles", "Chicken", "Mushroom"), mi_hai_san=("pot", "Noodles", "Prawn", "Fish"),
    bun_bo_hue=("pot", "Noodles", "Meat", "Pineapple"), chao_ga=("pot", "Rice", "Chicken", "Carrot"), chao_ca=("pot", "Rice", "Fish", "Carrot"),
    canh_chua=("pot", "Fish", "Tomato", "Pineapple"), canh_cai=("pot", "BokChoy", "Meat"), canh_khoai=("pot", "Potato", "Carrot", "Meat"),
    canh_nam=("pot", "Mushroom", "Chicken", "Carrot"), bo_kho=("pot", "Meat", "Carrot", "Onion"), ca_ri_ga=("pot", "Chicken", "Potato", "Carrot"),
    thit_kho=("pot", "Meat", "Egg", "Honey"), ca_kho=("pot", "Fish", "Onion", "Honey"), sup_bap=("pot", "Corn", "Egg", "Chicken"),
    che_chuoi=("pot", "Banana", "Milk"), che_bap=("pot", "Corn", "Milk"), bap_luoc=("pot", "Corn"),
    # on rice, on cold noodles, in bread, rolled
    com_tam=("plate", RICE, ("pan", "Meat"), "Cucumber"), com_trung=("plate", RICE, ("pan", "Egg"), "Tomato"), com_ga=("plate", RICE, ("pan", "Chicken"), "Cucumber"),
    com_ca=("plate", RICE, ("pan", "Fish"), "Tomato"), com_tom=("plate", RICE, ("pan", "Prawn"), "Carrot"), com_dac_biet=("plate", RICE, ("pan", "Meat"), ("pan", "Egg"), "Cucumber"),
    bun_cha=("plate", NOODLES, ("pan", "Meat"), "Lettuce"), bun_tom=("plate", NOODLES, ("pan", "Prawn"), "Lettuce"), bun_ga=("plate", NOODLES, ("pan", "Chicken"), "Cucumber"),
    mi_xao=("plate", NOODLES, ("pan", "Meat"), "BokChoy"), goi_cuon_tom=("plate", NOODLES, ("pan", "Prawn"), "Cucumber"), goi_cuon_thit=("plate", NOODLES, ("pan", "Meat"), "Carrot"),
    goi_cuon_trung=("plate", NOODLES, ("pan", "Egg"), "Lettuce", "Carrot"),
    banh_mi=LOAF, banh_mi_thit=("plate", LOAF, ("fry", "Meat"), "Cucumber"), banh_mi_trung=("plate", LOAF, ("fry", "Egg"), "Tomato"),
    banh_mi_ga=("plate", LOAF, ("fry", "Chicken"), "Carrot"), banh_mi_ca=("plate", LOAF, ("fry", "Fish"), "Cucumber"), banh_mi_tom=("plate", LOAF, ("fry", "Prawn"), "Tomato"),
    banh_mi_nam=("plate", LOAF, ("fry", "Mushroom"), "Carrot"),
    # pan, fryer, steamer, oven
    banh_xeo=("pan", ("mix", "Flour", "Egg", "Prawn")), trung_chien=("pan", ("mix", "Egg", "Meat", "Onion")), bot_chien=("pan", ("mix", "Flour", "Egg", "Onion")),
    bap_xao=("pan", ("mix", "Corn", "Prawn", "Onion")), cha_gio=("fry", ("mix", "Meat", "Carrot", "Mushroom")), cha_ca=("fry", ("mix", "Fish", "Egg", "Onion")),
    banh_tom=("fry", ("mix", "Flour", "Prawn", "Potato")), chuoi_chien=("fry", ("mix", "Flour", "Banana", "Milk")), banh_bao=("steam", ("mix", "Flour", "Meat", "Egg")),
    banh_flan=("steam", ("mix", "Egg", "Honey")), xoi_ga=("steam", "Rice", "Chicken"), xoi_bap=("steam", "Rice", "Corn"), ca_hap=("steam", "Fish", "Onion"),
    banh_trang_nuong=("bake", ("mix", "Flour", "Egg", "Onion")), banh_chuoi=("bake", ("mix", "Flour", "Banana", "Milk")),
    # salads and fruit
    bo_luc_lac=("plate", ("pan", "Meat"), "Tomato", "Lettuce"), goi_ga=("plate", ("pan", "Chicken"), "Lettuce", "Carrot"), goi_tom=("plate", ("pan", "Prawn"), "Cucumber", "Carrot"),
    goi_bo=("plate", ("pan", "Meat"), "Onion", "Cucumber"), trai_cay=("plate", "Melon", "Pineapple", "Banana"), che_thai=("plate", "Melon", "Strawberry", "Ice"),
    # drinks
    nuoc_cam=("blend", "Orange", "Ice"), nuoc_dua_hau=("blend", "Melon", "Ice"), tra_dao=("blend", "Peach", "Orange", "Ice"), ep_ca_rot=("blend", "Carrot", "Orange"),
    cacao_sua=("blend", "Chocolate", "Milk", "Ice"), sinh_to_dua=("blend", "Pineapple", "Milk", "Ice"), sinh_to_dau=("blend", "Strawberry", "Milk", "Ice"),
    sinh_to_chuoi=("blend", "Banana", "Milk", "Honey"), sua_bap=("blend", "Corn", "Milk", "Ice"), sua_mat_ong=("blend", "Milk", "Honey", "Ice"),
    sinh_to_chuoi_dau=("blend", "Banana", "Strawberry", "Ice"),  # not the game's smoothie of three bananas: the bowl for banana cakes makes that too
)
READY = dict(  # dishes of the game and of the pack: the SO, and what it is made of
    Soup_Mushroom=((C01, -8286950848758818611), ("pot", "Mushroom", "Mushroom", "Mushroom")), Soup_Onion=((C01, 3303820936667467688), ("pot", "Onion", "Onion", "Onion")),
    Soup_Tomato=((C01, -2093171072507998248), ("pot", "Tomato", "Tomato", "Tomato")), Soup_TomatoEgg=((C01, 4297104204293928506), ("pot", "Tomato", "Egg")),
    Salad_Plain=((C01, 3628688913488709961), ("plate", "Lettuce")), Salad_Tomato=((C01, -8208909846400881277), ("plate", "Lettuce", "Tomato")),
    Salad_Cucumber=((C01, -5114983062033429754), ("plate", "Lettuce", "Tomato", "Cucumber")), Fry_Chips=((C01, -2351951517835746060), ("plate", ("fry", "Potato"))),
    Cake_Plain=((C01, -6231175275979912599), ("pan", ("mix", "Flour", "Egg"))), Cake_Chocolate=((C01, -5231090352509724388), ("pan", ("mix", "Flour", "Egg", "Chocolate"))),
    Cake_Honey=((C01, 5860914881812224388), ("bake", ("mix", "Flour", "Egg", "Honey"))), Cake_HoneyCarrot=((C01, -5528586695144686132), ("bake", ("mix", "Flour", "Egg", "Honey", "Carrot"))),
    Cake_HoneyChocolate=((C01, -7260569617959640623), ("bake", ("mix", "Flour", "Egg", "Honey", "Chocolate"))),
    Steamed_Meat=((C01, 8589302843529647191), ("steam", ("mix", "Flour", "Meat"))), Steamed_Carrot=((C01, 44520240709082599), ("steam", ("mix", "Flour", "Carrot"))),
    Steamed_Prawns=((C01, 2269723711679987294), ("steam", ("mix", "Flour", "Prawn"))), Steamed_Fish=((C01, 3468093859367167677), ("steam", "Fish")),
    Donut_Plain=((C03, -7222427255913440828), ("fry", ("mix", "Flour", "Egg", "Honey"))), Donut_Chocolate=((C03, -8973491968562202757), ("fry", ("mix", "Flour", "Egg", "Chocolate"))),
    Fruit_OrangePeach=((C03, 1688160972360329989), ("plate", "Orange", "Peach")),
    Smoothie_Melon=((C02, -1057998225106096662), ("blend", "Melon", "Melon", "Melon")),
    Smoothie_Strawberry=((C02, -6146103725169005753), ("blend", "Strawberry", "Strawberry", "Strawberry")),
    Smoothie_BananaPineapple=((C02, -7163097886532287931), ("blend", "Banana", "Banana", "Pineapple", "Pineapple")),
    Smoothie_Mega=((C02, -2253700215006988202), ("blend", "Banana", "Melon", "Pineapple", "Strawberry")),
)
FOODS = {**OURS, **{k: food for k, (_, food) in READY.items()}}
ZONES = (  # where each dish is cooked: the zones of market.txt, 1 to 6. Every dish has one place
    # everything made of a batter: cakes, pancakes, dumplings
    ("banh_xeo trung_chien bot_chien bap_xao cha_gio cha_ca banh_tom banh_bao banh_flan banh_trang_nuong Fry_Chips Cake_Plain Cake_Chocolate Cake_Honey "
     "Cake_HoneyCarrot Cake_HoneyChocolate Donut_Plain Donut_Chocolate Steamed_Meat Steamed_Carrot Steamed_Prawns").split(),
    # bread and what goes into it
    "banh_mi banh_mi_thit banh_mi_trung banh_mi_ga banh_mi_ca banh_mi_tom banh_mi_nam banh_chuoi chuoi_chien".split(),
    # soups of fish, prawns, tomato and corn, and the steamer for fish and rice
    ("hu_tieu bun_ca bun_rieu mi_hai_san bun_bo_hue canh_chua sup_bap che_chuoi che_bap bap_luoc xoi_ga xoi_bap ca_hap Soup_Tomato Soup_TomatoEgg "
     "Steamed_Fish").split(),
    # fruit and drinks
    ("trai_cay che_thai nuoc_cam nuoc_dua_hau tra_dao ep_ca_rot cacao_sua sinh_to_dua sinh_to_dau sinh_to_chuoi sua_bap sua_mat_ong Fruit_OrangePeach "
     "sinh_to_chuoi_dau Smoothie_Melon Smoothie_Strawberry Smoothie_BananaPineapple Smoothie_Mega").split(),
    # everything with something from the pan on a plate: rice, cold noodles, salads
    ("chao_ga chao_ca com_tam com_trung com_ga com_ca com_tom com_dac_biet bun_cha bun_tom bun_ga mi_xao goi_cuon_tom goi_cuon_thit goi_cuon_trung bo_luc_lac "
     "goi_ga goi_tom goi_bo Salad_Plain Salad_Tomato Salad_Cucumber").split(),
    # noodle soups and stews of meat, chicken, mushrooms and greens
    "pho_bo pho_ga mi_trung bun_nam mien_ga canh_cai canh_khoai canh_nam bo_kho ca_ri_ga thit_kho ca_kho Soup_Mushroom Soup_Onion".split(),
)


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
COOKING = dict(pot=12, pan=12, steam=12, fry=10, bake=10, mix=12, blend=12)  # seconds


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


def takes(step, dishes=FOODS):
    """What goes into the utensil that does this step, for these dishes: {label: food}, and the most of it at once."""
    used = [n for d in dishes for n in nodes(FOODS[d]) if n[0] == step]
    return {label(p): p for n in used for p in n[1:]}, max((len(n) - 1 for n in used), default=0)


def elsewhere(zones):
    """What could be cooked outside its zone, also with ingredients carried there: {dish: [its parts that could]}, and the dishes
    that could be made without their zone at all. zones: the ingredients that lie in each zone of ZONES."""
    into = [{step: {key(p) for p in takes(step, z)[0].values()} for step in COOKING} for z in ZONES]
    for i in into:
        i["mix"] = i["blend"] = i["mix"] | i["blend"]  # the game takes a mixing bowl and a blender for the same
    parts, whole = {}, []
    for own, dishes in enumerate(ZONES):
        for d in dishes:
            cooked = [n for n in nodes(FOODS[d]) if n[0] not in ("plate", "bake")]  # an oven takes any bowl: what counts is who can mix it
            can = [n for n in cooked if any({key(p) for p in n[1:]} <= i[n[0]] for z, i in enumerate(into) if z != own)]
            if can:
                parts[d] = can
            if len(can) == len(cooked) and (cooked or any(set(leaves(FOODS[d])) <= set(z) for i, z in enumerate(zones) if i != own)):
                whole.append(d)
    return parts, whole


def unfinished():
    """Every state of a plate on its way to one of our dishes, except those that are a dish themselves."""
    done, out = {key(f) for f in FOODS.values()}, {}
    for food in OURS.values():
        if food[0] == "plate":
            parts = food[1:]
            for mask in range(1, 2 ** len(parts) - 1):
                some = ("plate", *(p for i, p in enumerate(parts) if mask >> i & 1))
                if key(some) not in done:
                    out.setdefault(key(some), some)
    return list(out.values())


def check():
    assert sorted(d for zone in ZONES for d in zone) == sorted(FOODS), "each dish belongs in one zone"
    keys = {}
    for name, food in FOODS.items():
        assert key(food) not in keys, f"{name} is made of the same as {keys[key(food)]}: the game would keep only one"
        keys[key(food)] = name
        assert set(leaves(food)) <= set(INGREDIENTS), name
        assert all(n[0] == "plate" or all(isinstance(p, str) or p[0] == "mix" for p in n[1:]) for n in nodes(food)), f"{name}: only a mix goes from one utensil to the next"
    mixes = {key(n) for f in OURS.values() for n in nodes(f) if n[0] == "mix"}
    assert not mixes & {key(f) for f in FOODS.values()}, "a batter that is also a drink"
    assert key(("plate", "Egg")) == "Egg" and key(("blend", "Milk", "Ice")) == key(("mix", "Ice", "Milk")) and key(("pot", "Egg")) != key(("pan", "Egg"))
    assert score(("pot", "Rice")) == 40 and score(("plate", "Egg")) == 20 and score(OURS["banh_mi_thit"]) == 120
    assert stars(460, [(dict(pot=9), [("pot", "Rice", "Rice")])])[4] == (10900, 13100, 15100, 16800)  # 200 dishes of 60 + 24
