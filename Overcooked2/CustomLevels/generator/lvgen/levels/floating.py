"""Floating Market: a deck in a river with a market round it. What build_market.py asks of a level: its names, its menu, how its
food looks, its scenery and its sound. The kitchen is drawn in levels/floating/layout.txt.
A food is an ingredient's name or (step, food, food...)."""
from lvgen.dishes import looks
from lvgen.scenery import market
from lvgen.own import C01, C02, C03

KEY, SCENE, TEMPLATE = "FloatingMarket_1", "s_floatingmarket_1", "LevelInfo_Test_3"  # Test_3: river music and sound, a splash
NAME, NAME_ZH = "Floating Market", "水上市场"
LAYOUT, PICTURE = "levels/floating/layout.txt", "levels/floating/picture.png"
LOOKS = looks  # the module that has a function for each of our dishes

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
filled = lambda food: ("bake", ("mix", "Flour", "Milk", food))  # the filling is baked in the bread
RICE, NOODLES = ("steam", "Rice"), ("pot", "Noodles")
OURS = dict(  # the names are functions in lvgen/dishes/looks.py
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
    bun_cha=("plate", NOODLES, ("fry", "Meat"), "Cucumber"), bun_tom=("plate", NOODLES, ("fry", "Prawn"), "Carrot"), bun_ga=("plate", NOODLES, ("fry", "Chicken"), "Cucumber"),
    mi_xao=("plate", NOODLES, ("fry", "Meat"), "BokChoy"), goi_cuon_tom=("plate", NOODLES, ("fry", "Prawn"), "Cucumber"), goi_cuon_thit=("plate", NOODLES, ("fry", "Meat"), "Carrot"),
    goi_cuon_trung=("plate", NOODLES, ("fry", "Egg"), "Cucumber", "Carrot"),
    banh_mi=LOAF, banh_mi_thit=("plate", filled("Meat"), "Carrot"), banh_mi_trung=("plate", filled("Egg"), "Carrot"),
    banh_mi_ga=("plate", filled("Chicken"), "Carrot"), banh_mi_ca=("plate", filled("Fish"), "Carrot"), banh_mi_tom=("plate", filled("Prawn"), "Carrot"),
    banh_mi_nam=("plate", filled("Mushroom"), "Carrot"),
    # pan, fryer, steamer, oven
    banh_xeo=("pan", ("mix", "Flour", "Egg", "Prawn")), trung_chien=("pan", ("mix", "Egg", "Meat", "Onion")), bot_chien=("pan", ("mix", "Flour", "Egg", "Onion")),
    bap_xao=("pan", ("mix", "Corn", "Prawn", "Onion")), cha_gio=("fry", ("mix", "Meat", "Carrot", "Mushroom")), cha_ca=("pan", ("mix", "Fish", "Egg", "Onion")),
    banh_tom=("pan", ("mix", "Flour", "Prawn", "Potato")), chuoi_chien=("fry", ("mix", "Flour", "Banana", "Milk")), banh_bao=("steam", ("mix", "Flour", "Meat", "Egg")),
    banh_flan=("steam", "Egg", "Honey"), xoi_ga=("steam", "Rice", "Chicken"), xoi_bap=("steam", "Rice", "Corn"), ca_hap=("steam", "Fish", "Onion"),
    banh_trang_nuong=("bake", ("mix", "Flour", "Egg", "Mushroom")), banh_chuoi=("bake", ("mix", "Flour", "Banana", "Milk")),
    # salads and fruit
    bo_luc_lac=("plate", ("pan", "Meat"), "Tomato", "Lettuce"), goi_ga=("plate", ("pan", "Chicken"), "Lettuce", "Carrot"), goi_tom=("plate", ("pan", "Prawn"), "Cucumber", "Carrot"),
    goi_bo=("plate", ("pan", "Meat"), "Onion", "Cucumber"), trai_cay=("plate", "Melon", "Pineapple", "Banana"), che_thai=("plate", "Melon", "Strawberry", "Ice"),
    # drinks
    nuoc_cam=("blend", "Orange", "Ice"), nuoc_dua_hau=("blend", "Melon", "Ice"), tra_dao=("blend", "Peach", "Orange", "Ice"), ep_ca_rot=("blend", "Carrot", "Orange"),
    cacao_sua=("blend", "Chocolate", "Milk", "Ice"), sinh_to_dua=("blend", "Pineapple", "Milk", "Ice"), sinh_to_dau=("blend", "Strawberry", "Milk", "Ice"),
    sinh_to_chuoi=("blend", "Banana", "Milk", "Ice"), sua_bap=("blend", "Corn", "Milk", "Ice"), sua_mat_ong=("blend", "Milk", "Honey", "Ice"),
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
BOTS = {1: 3727, 2: 8172, 3: 12407, 4: 15913}  # what 1 to 4 bots score offline, the mean of 24 rounds: LEVEL=floating RUNS=24 ChefBots/probe/sim/run.sh. Again after a change of layout or menu
ZONES = (  # where each dish is cooked: the zones of levels/floating/layout.txt, 1 to 6. Every dish has all it needs in one of them, and each side of the kitchen has 50
    # north-west, oven and fryer: bread and what goes into it, cakes, donuts
    ("banh_mi banh_mi_thit banh_mi_trung banh_mi_ga banh_mi_ca banh_mi_tom banh_mi_nam banh_chuoi chuoi_chien banh_trang_nuong cha_gio Cake_Honey "
     "Cake_HoneyCarrot Cake_HoneyChocolate Donut_Plain Donut_Chocolate").split(),
    # west, blender: fruit and drinks
    ("trai_cay che_thai nuoc_cam nuoc_dua_hau tra_dao ep_ca_rot cacao_sua sinh_to_dua sinh_to_dau sinh_to_chuoi sua_bap sua_mat_ong Fruit_OrangePeach "
     "sinh_to_chuoi_dau Smoothie_Melon Smoothie_Strawberry Smoothie_BananaPineapple Smoothie_Mega").split(),
    # south-west, steamer and pan: rice and salads
    ("com_tam com_trung com_ga com_ca com_tom com_dac_biet bo_luc_lac goi_ga goi_tom goi_bo Salad_Plain Salad_Tomato Salad_Cucumber xoi_ga xoi_bap "
     "banh_flan").split(),
    # north-east, pan and steamer: pancakes, dumplings, steamed fish
    ("banh_xeo trung_chien bot_chien bap_xao cha_ca banh_tom Cake_Plain Cake_Chocolate banh_bao Steamed_Meat Steamed_Carrot Steamed_Prawns ca_hap "
     "Steamed_Fish").split(),
    # east, pot: noodle soups, congee and stews of meat, chicken, mushrooms and greens
    ("pho_bo pho_ga mi_trung bun_nam mien_ga chao_ga chao_ca canh_cai canh_khoai canh_nam bo_kho ca_ri_ga thit_kho ca_kho sup_bap bap_luoc che_bap Soup_Mushroom "
     "Soup_Onion").split(),
    # south-east, pot and fryer: soups of prawns, fish and tomato, cold noodles
    ("hu_tieu bun_ca bun_rieu mi_hai_san bun_bo_hue canh_chua che_chuoi Soup_Tomato Soup_TomatoEgg bun_cha bun_tom bun_ga mi_xao goi_cuon_tom "
     "goi_cuon_thit goi_cuon_trung Fry_Chips").split(),
)

# How food looks in a pan before and after: step -> {food: (raw, done)}, each a function that makes it
RAW_DONE = dict(pan={**{f: (looks.PIECES[f"raw({f})"], looks.PIECES[f"pan({f})"]) for f in ("Meat", "Fish", "Prawn", "Mushroom")},
                     "Egg": (looks.PIECES["pan(Egg)"],) * 2, "Chicken": (looks.PIECES["pot(Chicken)"], looks.PIECES["pan(Chicken)"]),
                     FOODS["Cake_Plain"][1]: (None, looks.pancake), FOODS["Cake_Chocolate"][1]: (None, lambda: looks.pancake("#4a2513", "#6b3a1e", "#5a2f18")),
                     **{f[1]: (None, getattr(looks, name)) for name, f in OURS.items() if f[0] == "pan"}})  # None: the mixture

# ---- the river round the deck. North is up; the camera sees about 24 m to each side, 20 m north and 13 m south of the middle
WATERLINE = -0.65
SCENERY = {  # mesh name -> its shape
    "deck": lambda: market.deck(30.7, 18.7),
    "melons": lambda: market.sampan(["melon", "melon"], pole="melon", stripe="#2f8a5b"),
    "fruit": lambda: market.sampan(["orange", "banana", "dragonfruit"], "#2f7f8a", "#7a4a2a", "#c23b2a", 3, standing=True),
    "flowers": lambda: market.sampan(["marigold", "lotus", "daisy"], "#c2553f", "#6b7f8a", "#f0c23c", 5),
    "pineapples": lambda: market.sampan(["pineapple", "cabbage"], "#3f8a4a", "#8a5a33", None, 7, pole="pineapple"),
    "barge": lambda: market.barge(["pumpkin", "coconut", "melon"]),
    "house": lambda: market.house(), "shop": lambda: market.house(5.4, 3.4, "#e0a94a", "#3f7f8a", seed=3, shop=["mango", "dragonfruit", "lime", "tomato"]),
    "hut": lambda: market.house(4.4, 3.4, "#b98a5a", thatch=True, seed=5),
    "garland": lambda: market.garland((-3.5, 0, 0), (3.5, 0, 0), 8), "post": lambda: market.mooring(3.3), "mooring": lambda: market.mooring(), "egret": lambda: market.mooring(bird=True),
    "lotus": lambda: market.lotus(2), "hyacinth": lambda: market.hyacinth(1), "nipa": lambda: market.nipa(1), "banana": lambda: market.banana_tree(1), "islet": lambda: market.islet(),
}
ON_WATER = [  # mesh, x, z, yaw, scale
    ("house", -20.5, 14.8, 6, 1), ("shop", -8.5, 14.6, -3, 1), ("hut", 3.5, 14.7, 4, 1), ("house", 13.0, 14.8, -5, 1), ("hut", 23.0, 14.4, -12, 1),
    ("islet", -14.5, 15.4, 0, 1), ("islet", -2.5, 15.6, 30, 0.9), ("islet", 8.2, 15.4, -20, 0.9), ("islet", 18.3, 15.4, 10, 1),
    ("islet", -23.7, 6.9, 80, 0.9), ("islet", 23.6, 5.0, 95, 0.9), ("islet", -23.9, -7.5, 100, 0.8), ("islet", 23.9, -8.0, 70, 0.8),
    ("banana", -14.0, 15.0, 40, 1.2), ("banana", 8.8, 15.0, 200, 1.1), ("banana", 23.4, 4.0, 10, 1.1), ("banana", -24.2, -8.3, 120, 1),
    ("nipa", -16.8, 14.2, 0, 1), ("nipa", -4.6, 14.0, 80, 0.9), ("nipa", 16.8, 14.1, 150, 1), ("nipa", -23.2, 3.4, 30, 1.1), ("nipa", 23.0, 8.8, 200, 1.1), ("nipa", 22.6, -4.6, 60, 0.9), ("nipa", -22.6, -4.4, 270, 0.9),
    ("mooring", -15.75, 7.4, 0, 1), ("egret", -15.75, -2.1, 0, 1), ("mooring", 15.75, 3.4, 0, 1), ("egret", 15.75, 8.6, 160, 1), ("mooring", 15.75, -6.8, 0, 1), ("egret", -9.0, -9.75, 90, 0.8),
]
AFLOAT = [  # the same, rocking on the water
    ("barge", -16.85, 2.8, 2, 1), ("flowers", -16.8, -4.6, 183, 1), ("fruit", 16.8, 0.8, -4, 1), ("pineapples", 16.8, -4.1, 176, 1), ("flowers", 16.8, 5.6, 3, 1),
    ("lotus", -16.5, -7.8, 0, 0.7), ("lotus", 16.5, -7.6, 80, 0.7), ("lotus", -4.2, 12.9, 40, 0.8), ("lotus", 21.9, 1.0, 200, 1.0), ("lotus", -21.9, 0.0, 130, 1.0), ("lotus", 3.6, -10.35, 20, 0.6), ("lotus", -4.4, -10.3, 160, 0.55),
    ("hyacinth", -1.6, 12.9, 0, 0.9), ("hyacinth", 8.2, 12.9, 90, 0.9), ("hyacinth", 11.0, -10.3, 40, 0.7), ("hyacinth", -12.4, -10.3, 200, 0.7), ("hyacinth", -21.8, 10.2, 70, 1.2), ("hyacinth", 21.8, 10.6, 10, 1.2),
    ("hyacinth", -21.7, -2.0, 300, 1), ("hyacinth", 21.7, -1.4, 120, 1),
]
ON_DECK = [  # mesh, x, y, z, yaw, and a scale if it isn't 1: the floor, and what stands on its rim behind the stations
    ("deck", 0, 0, 0, 0),
    *[("post", x, -0.1, 9.2, 0) for x in (-14, -7, 0, 7, 14)], *[("garland", x, 3.2, 9.2, 0) for x in (-10.5, -3.5, 3.5, 10.5)],
]
TRAFFIC = ["melons", "flowers", "pineapples", "fruit", "melons"]  # they go round and round the deck
ROUTE = "round"  # the name of their way in the info bundle, unique over all levels
ROUND = [(0, 0, 10.4), (14.4, 0, 10.5), (17.9, 0, 9.4), (19.0, 0, 6.0), (18.9, 0, 0), (18.9, 0, -7.6), (13.5, 0, -11.7), (0, 0, -11.7), (-13.5, 0, -11.7), (-18.9, 0, -7.6), (-18.9, 0, 0), (-19.0, 0, 6.0), (-17.9, 0, 9.4), (-14.4, 0, 10.5), (0, 0, 10.4)]
ROUND_SECONDS = 150.0
LIFE = [  # the game's own: what, x, y (from the waterline), z, yaw, scale. Palms sway, birds peck and fly
    ((C02, 7041575035848540652), "palmtree_01", -15.2, 0.2, 15.6, 0, 1), ((C02, -1411695584642980968), "palmtree_02", -2.2, 0.2, 16.0, 90, 0.9), ((C02, -4658313781757284928), "palmtree_03", 18.6, 0.2, 15.6, 200, 0.9),
    ((C02, 7041575035848540652), "palmtree_01", -23.8, 0.2, 8.4, 120, 0.9), ((C02, -1411695584642980968), "palmtree_02", 24.0, 0.2, 6.2, 30, 0.8),
    ((C01, 4251303078187462152), "seagull_01", -21.6, 0.93, 12.3, 30, 1), ((C02, 4193426574869515120), "TropicalBirds", 10.0, 0.0, 14.0, 0, 0.45),
]
WATER = "PatrickLevelSet_v10.3(Patrick派大星)/s_patrick_13", "p_dlc4_water_01", 15.6  # a scene that has it, its name there, the size of a tile (four must fill the far end of the view)

SOUND = dict(  # these fields of the LevelInfo; what isn't here is the first level's template's
    inLevelAmbiences=[20],  # rapids
    audioDirectorySOs=[*((C01, p) for p in (-747193475163104145, -8158697709655165683, 1318073991826287110, 7250502473146543171, -6455938983516773760)),  # the template's: shared, steps, voices, menu, rapids
                       (C02, 2962611713216748509)])  # beach: the blender's. Without it the game reports an error each time one starts
