"""Highland Market: the yard of a village among rice terraces, in the mountains of northern Vietnam, cooking round two carp ponds. What
build_market.py asks of a level, as in floating.py. The kitchen is drawn in levels/highland/layout.txt.
A food is an ingredient's name or (step, food, food...)."""
import math
import os

import build_level as bl
from lvgen.dishes import looks, looks_highland as LOOKS
from lvgen.scenery import hills, market
from lvgen.own import C01, C02, C03

KEY, SCENE, TEMPLATE = "FloatingMarket_2", "s_floatingmarket_2", "LevelInfo_Test_2"
NAME, NAME_ZH = "Highland Market", "高原集市"
LAYOUT, PICTURE = "levels/highland/layout.txt", "levels/highland/picture.png"

INGREDIENTS = dict(  # the item a crate gives: (cab, pathID)
    Rice=(C01, -8670911447932211925),  # sticky rice too: the game's sushi rice has the same picture, and nobody could tell the crates apart
    Meat=(C01, 3020684563311488186), Chicken=(C01, 4818150036256072635), Salmon=(C01, 7880650372108764840), Egg=(C01, 1519280990190962054),
    Flour=(C01, -2295011524282671699), Cheese=(C01, 1418910359676892173), Lettuce=(C01, -2175138627486217559), Cucumber=(C01, -9040612660942721842),
    Tomato=(C01, 631046597550016836), Onion=(C01, 7009692019339760123), Mushroom=(C01, 8652536356244626701), Potato=(C01, -1420141834058446389),
    Chocolate=(C01, 63961291923453116), Honey=(C01, 301736182680909778),
    Strawberry=(C02, -3674008091945701824), Sausage=(C02, -8238036507614935541), Bacon=(C02, 5827206011369998646), Beans=(C02, 3975771271775083066),
    Noodles=(C03, -7392357383815109296), Corn=(C03, -564474155434211055), BokChoy=(C03, -8202317428099750613), Orange=(C03, -4071965557457474683),
    Peach=(C03, -520013044619083235), Grapes=(C03, 4238245168631208796), Apple=(C03, -5744406756638019460), Cherry=(C03, 7087274506389971190),
    Blackberry=(C03, 4017398060666774403), Milk=(C03, 7821462315398322541), Ice=(C03, -7676813877525763498),
)

RICE = ("steam", "Rice")
baked = lambda *foods: ("bake", ("mix", *foods))
fritter = lambda *foods: ("fry", ("mix", *foods))
OURS = dict(  # the names are functions in lvgen/looks_highland.py
    # cakes and breads
    banh_dau_tay=baked("Flour", "Strawberry", "Milk"), banh_pho_mai=baked("Cheese", "Egg", "Milk"), banh_pho_mai_dau=baked("Cheese", "Strawberry", "Milk"),
    banh_sua=baked("Flour", "Milk", "Honey"), banh_tam_giac_mach=baked("Flour", "Blackberry", "Honey"), banh_mi_pho_mai=baked("Flour", "Milk", "Cheese"),
    banh_sua_man=baked("Flour", "Milk", "Cherry"), banh_tao_mat_ong=baked("Flour", "Apple", "Honey"), banh_rung_den=baked("Flour", "Egg", "Chocolate", "Cherry"),
    banh_socola=baked("Flour", "Milk", "Chocolate"), banh_trung_sua=baked("Flour", "Egg", "Milk", "Honey"), banh_man_mat_ong=baked("Flour", "Cherry", "Honey"),
    # drinks and fruit
    nuoc_tao=("blend", "Apple", "Ice"), nuoc_nho=("blend", "Grapes", "Ice"), tra_dao_mat_ong=("blend", "Peach", "Honey", "Ice"), dau_lac=("blend", "Strawberry", "Honey", "Ice"),
    cam_mat_ong=("blend", "Orange", "Honey", "Ice"), sinh_to_dau_tam=("blend", "Blackberry", "Milk", "Ice"), sinh_to_man=("blend", "Cherry", "Milk", "Ice"),
    sinh_to_dao=("blend", "Peach", "Milk", "Ice"), sua_chua_nho=("blend", "Grapes", "Milk", "Ice"), nuoc_tao_nho=("blend", "Apple", "Grapes", "Ice"),
    sinh_to_rung=("blend", "Strawberry", "Blackberry", "Ice"),
    dia_trai_cay_rung=("plate", "Strawberry", "Blackberry", "Grapes"), dia_tao_dao=("plate", "Apple", "Peach"), da_bao_dau=("plate", "Strawberry", "Peach", "Ice"),
    # from the pan and the steamer: rice, breakfasts
    com_ca_hoi=("plate", RICE, ("pan", "Salmon"), "Cucumber"), com_ba_chi=("plate", RICE, ("pan", "Bacon"), "Tomato"), com_trung_ba_chi=("plate", RICE, ("pan", "Egg"), ("pan", "Bacon")),
    com_xuc_xich=("plate", RICE, ("pan", "Sausage"), "Cucumber"), com_trau=("plate", RICE, ("pan", "Meat"), "Tomato"), com_trau_trung=("plate", RICE, ("pan", "Meat"), ("pan", "Egg"), "Lettuce"),
    op_la_xuc_xich=("plate", ("pan", "Egg"), ("pan", "Sausage"), "Tomato"), op_la_ba_chi=("plate", ("pan", "Egg"), ("pan", "Bacon"), "Lettuce"),
    bua_sang=("plate", ("pan", "Egg"), ("pan", "Bacon"), ("pan", "Sausage"), "Tomato"), ca_hoi_ap_chao=("plate", ("pan", "Salmon"), "Lettuce", "Tomato"),
    trau_xao=("plate", ("pan", "Meat"), "Lettuce", "Cucumber"), ca_hoi_hap=("steam", "Salmon", "Tomato"), cha_trung_hap=("steam", "Egg", "Meat"),
    # from the fryer
    cha_khoai=fritter("Flour", "Egg", "Potato"), khoai_vien_pho_mai=fritter("Potato", "Cheese", "Egg"), cha_ngo=fritter("Flour", "Egg", "Corn"), ga_ran=fritter("Flour", "Egg", "Chicken"),
    ca_hoi_chien_xu=fritter("Flour", "Egg", "Salmon"), nam_chien_gion=fritter("Flour", "Egg", "Mushroom"), banh_goi=fritter("Flour", "Meat", "Mushroom"), nem_ran=fritter("Meat", "Mushroom", "Egg"),
    cha_ca_hoi=fritter("Salmon", "Potato", "Egg"), ga_mat_ong=fritter("Flour", "Chicken", "Honey"), khoai_lang_ken=fritter("Flour", "Potato", "Honey"),
    ga_khoai_chien=("plate", ("fry", "Chicken"), ("fry", "Potato")), ca_hoi_khoai=("plate", ("fry", "Salmon"), ("fry", "Potato")), ngo_chien_bo=("fry", "Corn"),
    banh_khoai_pho_mai=fritter("Flour", "Potato", "Cheese"), banh_ngo_pho_mai=fritter("Flour", "Corn", "Cheese"),
    # from the pot
    thang_co=("pot", "Meat", "Potato", "BokChoy"), lau_ca_hoi=("pot", "Salmon", "BokChoy", "Mushroom"), lau_ga=("pot", "Chicken", "BokChoy", "Mushroom"), lau_nam=("pot", "Mushroom", "BokChoy", "Corn"),
    pho_tay_bac=("pot", "Noodles", "Meat", "BokChoy"), mi_ca_hoi=("pot", "Noodles", "Salmon", "BokChoy"), mi_ga_ngo=("pot", "Noodles", "Chicken", "Corn"),
    chao_thit_nam=("pot", "Rice", "Meat", "Mushroom"), chao_ca_hoi=("pot", "Rice", "Salmon", "Corn"), chao_ga_dau=("pot", "Rice", "Chicken", "Beans"),
    ham_ngo_khoai=("pot", "Meat", "Potato", "Corn"), dau_ham=("pot", "Beans", "Meat", "Potato"), sup_khoai_sua=("pot", "Potato", "Milk", "Mushroom"), sup_ngo_sua=("pot", "Corn", "Milk", "Chicken"),
    che_dau=("pot", "Beans", "Milk"), che_ngo_dau=("pot", "Beans", "Milk", "Corn"),
    # skewers and sticky rice
    thit_xien=("grill", "Meat", "Meat", "Onion"), ga_xien=("grill", "Chicken", "Chicken", "Onion"), xuc_xich_xien=("grill", "Sausage", "Corn"), nam_xien=("grill", "Mushroom", "Onion", "Corn"),
    xien_thap_cam=("grill", "Meat", "Sausage", "Mushroom"), ga_ngo_xien=("grill", "Chicken", "Corn", "Mushroom"), ngo_nuong=("grill", "Corn"), khoai_nuong=("grill", "Potato"), xuc_xich_nuong=("grill", "Sausage"),
    xoi_ngu_sac=("steam", "Rice", "Beans", "Corn"), banh_chung=("steam", "Rice", "Meat", "Beans"), com_lam=("steam", "Rice", "Beans"), xoi_ga_ban=("steam", "Rice", "Chicken", "Mushroom"), men_men=("steam", "Corn", "Beans"),
    xoi_thit_nuong=("plate", RICE, ("grill", "Meat"), "Onion"), xoi_ga_nuong=("plate", RICE, ("grill", "Chicken"), "Onion"),
)
READY = dict(  # dishes of the game and of the pack: the SO, and what it is made of
    FruitPie_Apple=((C03, -2396550076510484730), baked("Flour", "Egg", "Apple")), FruitPie_Cherry=((C03, 1464323277694466827), baked("Flour", "Egg", "Cherry")),
    FruitPie_Blackberry=((C03, -7932936600806450723), baked("Flour", "Egg", "Blackberry")), FruitPie_AppleCherry=((C03, 144394731732423416), baked("Flour", "Egg", "Apple", "Cherry")),
    FruitPie_AppleBlackberry=((C03, -7046011466210478512), baked("Flour", "Egg", "Apple", "Blackberry")),
    Fruit_GrapesPeach=((C03, -6726897910291428715), ("plate", "Grapes", "Peach")), Fruit_OrangeGrapes=((C03, -1910000415070449129), ("plate", "Orange", "Grapes")),
    Fruit_OrangePeach=((C03, 1688160972360329989), ("plate", "Orange", "Peach")),
    Salad_Plain=((C01, 3628688913488709961), ("plate", "Lettuce")), Salad_Tomato=((C01, -8208909846400881277), ("plate", "Lettuce", "Tomato")),
    Salad_Cucumber=((C01, -5114983062033429754), ("plate", "Lettuce", "Tomato", "Cucumber")),
    Fry_Chips=((C01, -2351951517835746060), ("plate", ("fry", "Potato"))), Soup_Mushroom=((C01, -8286950848758818611), ("pot", "Mushroom", "Mushroom", "Mushroom")),
)
FOODS = {**OURS, **{k: food for k, (_, food) in READY.items()}}
BOTS = {1: 3294, 2: 7335, 3: 10945, 4: 13407}  # what 1 to 4 bots score offline, the mean of 24 rounds: LEVEL=highland RUNS=24 ChefBots/probe/sim/run.sh. Again after a change of layout or menu
ZONES = (  # where each dish is cooked: the zones of levels/highland/layout.txt, 1 to 6. Every dish has all it needs in one of them, and each side of the kitchen has 50
    # north-east, mixer and oven: cakes, breads and pies
    ("banh_dau_tay banh_pho_mai banh_pho_mai_dau banh_sua banh_tam_giac_mach banh_mi_pho_mai banh_sua_man banh_tao_mat_ong banh_rung_den banh_socola "
     "banh_trung_sua banh_man_mat_ong FruitPie_Apple FruitPie_Cherry FruitPie_Blackberry FruitPie_AppleCherry FruitPie_AppleBlackberry").split(),
    # east, blender: fruit and drinks
    ("nuoc_tao nuoc_nho tra_dao_mat_ong dau_lac cam_mat_ong sinh_to_dau_tam sinh_to_man sinh_to_dao sua_chua_nho nuoc_tao_nho sinh_to_rung dia_trai_cay_rung "
     "dia_tao_dao da_bao_dau Fruit_GrapesPeach Fruit_OrangeGrapes Fruit_OrangePeach").split(),
    # south-east, pan and steamer: rice, breakfasts and salads
    ("com_ca_hoi com_ba_chi com_trung_ba_chi com_xuc_xich com_trau com_trau_trung op_la_xuc_xich op_la_ba_chi bua_sang ca_hoi_ap_chao trau_xao ca_hoi_hap "
     "cha_trung_hap Salad_Plain Salad_Tomato Salad_Cucumber").split(),
    # north-west, mixer and fryer: everything fried
    ("cha_khoai khoai_vien_pho_mai cha_ngo ga_ran ca_hoi_chien_xu nam_chien_gion banh_goi nem_ran cha_ca_hoi ga_mat_ong khoai_lang_ken ga_khoai_chien ca_hoi_khoai "
     "banh_khoai_pho_mai banh_ngo_pho_mai ngo_chien_bo Fry_Chips").split(),
    # west, pot: hotpots, noodle soups, congee, sweet soups
    ("thang_co lau_ca_hoi lau_ga lau_nam pho_tay_bac mi_ca_hoi mi_ga_ngo chao_thit_nam chao_ca_hoi chao_ga_dau ham_ngo_khoai dau_ham sup_khoai_sua sup_ngo_sua "
     "che_dau che_ngo_dau Soup_Mushroom").split(),
    # south-west, skewers and steamer: from the coals, sticky rice
    ("thit_xien ga_xien xuc_xich_xien nam_xien xien_thap_cam ga_ngo_xien ngo_nuong khoai_nuong xuc_xich_nuong xoi_ngu_sac banh_chung com_lam xoi_ga_ban men_men "
     "xoi_thit_nuong xoi_ga_nuong").split(),
)

# How food looks in a pan and on a skewer before and after: step -> {food: (raw, done)}, each a function that makes it
RAW_DONE = dict(pan={**{f: (looks.PIECES[f"raw({f})"], looks.PIECES[f"pan({f})"]) for f in ("Meat", "Salmon", "Bacon", "Sausage")}, "Egg": (looks.PIECES["pan(Egg)"],) * 2},
                grill={f: (LOOKS.FRESH[f], done) for f, done in LOOKS.DONE.items()})

# ---- the village round the yard. North is up; the camera sees about 23 m to each side of the middle (20 at the bottom, 29 at the top), 19 m north, 13 m south
WATERLINE = -0.42  # of the stream and the ponds: the grass lies at hills.VALLEY, the yard at 0
POND = 5.5 * bl.T  # from the middle of the yard to the middle of each pond, which is 4.8 m wide and 8.4 m long
ROAD = hills.VALLEY + 0.035 - WATERLINE
ROUND = [(x, ROAD, z) for x, z in (  # the road, and the way of those who travel on it
    (0, 10.85), (7, 10.75), (13.0, 10.85), (15.45, 10.45), (16.7, 9.15), (17.0, 6.6), (16.9, 3.5), (16.75, 0.5), (16.75, -3.5), (16.9, -6.8), (16.6, -9.2), (15.2, -10.5), (12.4, -10.8), (5, -10.6),
    (-3, -10.7), (-12.4, -10.8), (-15.2, -10.5), (-16.6, -9.2), (-16.9, -6.8), (-16.95, -3.5), (-16.75, 0.5), (-16.9, 3.5), (-17.0, 6.6), (-16.7, 9.15), (-15.45, 10.45), (-13.0, 10.85), (-7, 10.75), (0, 10.85))]
kitchen = lambda: bl.load_layout(os.path.join(bl.ROOT, LAYOUT))[0]
SCENERY = {  # mesh name -> its shape
    "yard": lambda: hills.yard(kitchen()), "valley": lambda: hills.valley(ROUND, kitchen()), **{f"terraces {i}": lambda i=i: hills.terraces(i) for i in range(3)},
    "stilt house": lambda: market.house(4.4, 3.0, "#b98a5a", thatch=True, seed=5), "mud house": hills.mud_house, "stall": hills.stall, "footbridge": hills.footbridge,
    "cedar": hills.cedar, "peach tree": hills.blossom_tree, "rocks": hills.rocks,
    "corn rack": hills.rack, "haystack": hills.haystack, "firewood": hills.firewood, "jars": hills.jars, "motorbike": hills.motorbike,
    "flag pole": hills.pole, "flags": lambda: hills.flags((0, 0, -3.0), (0, 0, 3.0), 11), "flags north": lambda: hills.flags((-3.6, 0, 0), (3.6, 0, 0), 13, seed=2),
    "hen": lambda: hills.hen(chicks=4), "pig": hills.pig, "duck": hills.duck, "drake": lambda: hills.duck("#a8835a"), "ploughing": hills.ploughing, "carp": hills.carp,
    **{f"lotus {i}": lambda i=i: market.lotus(i, 0.5, 5, 2) for i in range(2)},
    "piper": hills.piper, "greeter": lambda: hills.villager(coat="#26313f", skirt=hills.TEAL, scarf=hills.RED, trim=hills.PINK, arms="wave"),
    "cart": hills.cart, "walkers": hills.walkers, "led horse": hills.led_horse, "rider": lambda: hills.buffalo(rider=True),
    "porters": lambda: hills.walkers(("daisy", hills.INDIGO, hills.TEAL), ("pumpkin", hills.OCHRE, hills.PINK)),
}
up = lambda name, x, z, yaw=0, scale=1: (name, x, hills.ground(x, z), z, yaw, scale)  # standing on the terraces


def grass(name, x, z, yaw=0, scale=1):  # on the flat land
    assert hills.ground(x, z) == hills.VALLEY, f"{name} at ({x}, {z}) stands inside the terraces"
    return name, x, hills.VALLEY, z, yaw, scale


ON_DECK = [  # mesh, x, y, z, yaw, and a scale if it isn't 1: the floor first
    ("yard", 0, 0, 0, 0), ("valley", 0, 0, 0, 0), *[(f"terraces {i}", 0, 0, 0, 0) for i in range(3)],
    grass("stall", -19.5, 0.9, -90), grass("stilt house", -20.9, 5.7, -90, 0.95), grass("mud house", 22.2, 6.2, 90), grass("footbridge", 19.4, -2.4),
    grass("peach tree", -20.0, 10.3, 0, 1.1), grass("peach tree", 18.0, 11.6, 120, 0.9), up("peach tree", -21.4, -10.6, 60, 0.9), up("peach tree", 21.9, -3.9, 200, 0.95),
    *[("flag pole", x, 0, z, 40 * z) for x in (-15.45, 15.45) for z in (-6.0, 0.0, 6.0)], *[("flags", x, 2.95, z, 0) for x in (-15.45, 15.45) for z in (-3.0, 3.0)],
    *[("flag pole", x, 0, 9.45, 30 * x) for x in (-10.8, -3.6, 3.6, 10.8)], *[("flags north", x, 2.95, 9.45, 0) for x in (-7.2, 0.0, 7.2)],
    grass("corn rack", -15.6, 7.45, 90, 0.85), grass("firewood", 15.6, 7.6, 90), grass("jars", -19.6, 3.4, 20), grass("hen", -19.2, -1.2, 200), grass("motorbike", 21.4, 2.6, 150), grass("pig", 20.7, 1.0, 100),
    up("stilt house", -8.2, 15.0, 4), up("mud house", 7.6, 15.2, -5), up("haystack", -2.4, 14.6), up("haystack", 13.2, 14.4, 60, 0.85), up("haystack", -22.6, -2.2, 30, 0.8),
    *[up("cedar", x, z, 50 * i, s) for i, (x, z, s) in enumerate(((-25.2, 11.8, 1), (-27.0, 15.5, 1.15), (-22.6, 16.6, 1.1), (-16.4, 17.6, 1), (-13.0, 18.6, 1.1), (1.0, 18.2, 1.05), (3.2, 17.2, 0.85), (14.5, 18.2, 1.1), (18.0, 17.0, 0.9), (22.2, 16.4, 1.15), (26.2, 14.4, 1.05), (27.0, 10.8, 1)))],
]
ON_WATER = [("rocks", 20.6, -8.6, 30, 0.6), ("rocks", 18.9, 8.6, 200, 0.6),
            *[(f"lotus {i}", side * (POND + 1.4 * (1 - 2 * i)), 3.2 * (1 - 2 * i), 100 * i + 40 * side, 1) for side in (-1, 1) for i in range(2)]]
AFLOAT = [  # mesh, x, z, yaw, scale and how high above the stream: what rocks a little, on the water or on its feet
    ("duck", 19.2, -4.6, 20, 1), ("drake", 19.6, -5.4, 50, 1), ("duck", 19.1, -6.0, -10, 0.9), ("duck", 19.3, 0.2, 170, 1),
    ("ploughing", -19.75, -5.6, 14, 1, hills.VALLEY + hills.RISE - WATERLINE - 0.08), ("piper", -18.6, 3.2, -60, 1, ROAD), ("greeter", -18.4, -1.6, -120, 1, ROAD), ("greeter", 20.5, 2.3, 70, 1, ROAD),
]
TRAFFIC = ["cart", "walkers", "rider", "porters", "led horse"]  # they go round and round the yard
ROUTE, ROUND_SECONDS = "road", 145.0
swim = lambda x, turn: [(x + 1.1 * math.sin(a), 0.0, 1.95 * math.cos(a) * turn) for a in (math.tau * i / 12 % math.tau for i in range(13))]
SWIM = [("carp west", swim(-POND, 1), 40.0, ["carp", "carp"]), ("carp east", swim(POND, -1), 44.0, ["carp", "carp"])]  # way, points, seconds, who
LIFE = [  # the game's own: what, x, y (from the stream), z, yaw, scale. The wheel turns, bamboo sways, butterflies hover, pigeons peck
    ((C03, 5004467632440189659), "waterwheel", 19.3, 1.0, 3.9, 90, 0.5),
    ((C03, -1350015127787277715), "p_dlc4_bamboo_01", -22.6, 0.3, 9.3, 0, 1.1), ((C03, -1350015127787277715), "p_dlc4_bamboo_01", 21.2, 0.3, 9.9, 80, 1.1), ((C03, -1350015127787277715), "p_dlc4_bamboo_01", -18.4, 0.3, -11.2, 40, 0.8),
    ((C03, -53038433057310016), "hover_butterfly", -20.2, -0.8, -9.4, 0, 0.6), ((C03, -53038433057310016), "hover_butterfly", 20.8, -0.8, -4.4, 60, 0.6),
    ((C01, -565100322562595545), "m_city_pigeon_01", 15.6, 0.30, -7.4, 200, 0.3), ((C01, -565100322562595545), "m_city_pigeon_01", -19.0, 0.30, -2.2, 60, 0.3),
]
WATER = "PatrickLevelSet_v10.3(Patrick派大星)/s_patrick_13", "p_dlc4_water_01", 15.6  # a scene that has it, its name there, the size of a tile (four must fill the far end of the view)

SOUND = dict(  # these fields of the LevelInfo; what isn't here is the first level's
    inLevelMusicSO=(C02, -2360752340521331293), inLevelMusic=None,  # the New Year levels' tune
    inLevelAmbiences=[80, 81, 83],  # from the camp levels: people and fire, trees, a stream
    audioDirectorySOs=[*((C01, p) for p in (-747193475163104145, -8158697709655165683, 1318073991826287110, 7250502473146543171)),  # shared, steps, voices, menu
                       (C02, -3819212481386961740), (C02, 2962611713216748509)])  # camp; beach: the blender's
