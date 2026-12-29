"""Train Street Market: a square in the old quarter of Hanoi. The kitchen runs round the tables where the guests sit, a train passes
behind its east side. What build_market.py asks of a level, as in floating.py. The kitchen is drawn in levels/trainstreet/layout.txt.
A food is an ingredient's name or (step, food, food...)."""
import os

import build_level as bl
from lvgen.dishes import looks, looks_trainstreet as LOOKS
from lvgen.scenery import hills, oldquarter as town, railway
from lvgen.own import C01, C02, C03

KEY, SCENE, TEMPLATE = "FloatingMarket_3", "s_floatingmarket_3", "LevelInfo_Test_1"
NAME, NAME_ZH = "Train Street Market", "火车街市集"
LAYOUT, PICTURE = "levels/trainstreet/layout.txt", "levels/trainstreet/picture.png"

INGREDIENTS = dict(  # the item a crate gives: (cab, pathID)
    Rice=(C01, -8670911447932211925), Meat=(C01, 3020684563311488186), Chicken=(C01, 4818150036256072635), Prawn=(C01, 936874230012993748),
    Fish=(C01, 8664366297938668871), Egg=(C01, 1519280990190962054), Flour=(C01, -2295011524282671699), Cheese=(C01, 1418910359676892173),
    Lettuce=(C01, -2175138627486217559), Carrot=(C01, -3416204759814629973), Tomato=(C01, 631046597550016836), Onion=(C01, 7009692019339760123),
    Mushroom=(C01, 8652536356244626701), Potato=(C01, -1420141834058446389), Chocolate=(C01, 63961291923453116), Honey=(C01, 301736182680909778),
    Pepperoni=(C01, 2123784941232325588),  # lạp xưởng
    Banana=(C02, 2558458878379398736), Strawberry=(C02, -3674008091945701824), Beans=(C02, 3975771271775083066),
    Noodles=(C03, -7392357383815109296), Orange=(C03, -4071965557457474683), Peach=(C03, -520013044619083235), Milk=(C03, 7821462315398322541),
    Ice=(C03, -7676813877525763498), Leek=(C03, 1442850641421094251), DriedFruit=(C03, -4267197833735218020),  # ô mai
)

NOODLES = ("pot", "Noodles")
baked = lambda *foods: ("bake", ("mix", *foods))
fritter = lambda *foods: ("fry", ("mix", *foods))
rolled = lambda *foods: ("steam", ("mix", *foods))
wok = lambda *foods: ("pan", ("mix", *foods))
OURS = dict(  # the names are functions in lvgen/looks_trainstreet.py
    # from the pot: phở, noodle soups, congee, stews
    pho_bo_tai=("pot", "Noodles", "Meat", "Leek"), pho_ga_ta=("pot", "Noodles", "Chicken", "Leek"), pho_trung_chan=("pot", "Noodles", "Meat", "Egg"), bun_thang=("pot", "Noodles", "Chicken", "Egg"),
    bun_ca_ha_noi=("pot", "Noodles", "Fish", "Leek"), bun_sot_vang=("pot", "Noodles", "Meat", "Tomato"), mi_van_than=("pot", "Noodles", "Prawn", "Egg"), bun_tom_hai_phong=("pot", "Noodles", "Prawn", "Leek"),
    chao_suon=("pot", "Rice", "Meat", "Leek"), chao_ca_hanh=("pot", "Rice", "Fish", "Leek"), chao_tom=("pot", "Rice", "Prawn", "Leek"), chao_trung=("pot", "Rice", "Egg", "Leek"), chao_dau=("pot", "Rice", "Beans"),
    bo_sot_vang=("pot", "Meat", "Tomato", "Leek"), ca_sot_ca_chua=("pot", "Fish", "Tomato", "Leek"), canh_tom_ca_chua=("pot", "Prawn", "Tomato"), ga_ham_dau=("pot", "Chicken", "Beans", "Leek"),
    # from the steamer: sticky rice, rice rolls, buns, old-quarter sweets
    xoi_xeo=("steam", "Rice", "Beans", "Onion"), xoi_lap_xuong=("steam", "Rice", "Pepperoni"), xoi_thit_trung=("steam", "Rice", "Meat", "Egg"), xoi_thap_cam=("steam", "Rice", "Egg", "Pepperoni"),
    xoi_nam=("steam", "Rice", "Mushroom", "Onion"), banh_cuon_thit=rolled("Flour", "Meat", "Mushroom"), banh_cuon_trung=rolled("Flour", "Egg", "Mushroom"), banh_cuon_tom=rolled("Flour", "Prawn", "Mushroom"),
    banh_gio=rolled("Flour", "Meat", "Onion"), banh_bao_lap_xuong=rolled("Flour", "Egg", "Pepperoni"), banh_com=rolled("Flour", "Rice", "Beans"), banh_dau_xanh=rolled("Flour", "Beans", "Honey"),
    gio_trung=rolled("Meat", "Egg", "Onion"), trung_hap_tom=("steam", "Egg", "Prawn"), tom_hap_hanh=("steam", "Prawn", "Onion"),
    # from the oven: moon cakes, breads, cakes. Each has milk, chocolate, dried fruit or cheese with sausage, or no other mixing bowl could be kept from making it
    banh_mi_lap_xuong=baked("Flour", "Milk", "Pepperoni"), banh_mi_que=baked("Flour", "Cheese", "Pepperoni"), banh_mi_o_mai=baked("Flour", "Milk", "DriedFruit"), banh_trung_muoi=baked("Flour", "Egg", "Milk", "Cheese"),
    banh_nuong_thap_cam=baked("Flour", "Honey", "DriedFruit"), banh_nuong_trung=baked("Flour", "Egg", "DriedFruit"), banh_pia_dau=baked("Flour", "Milk", "Beans"), banh_chuoi_nuong=baked("Flour", "Banana", "DriedFruit"),
    banh_chuoi_sua=baked("Flour", "Milk", "Honey", "Banana"), banh_socola_chuoi=baked("Flour", "Chocolate", "Banana"), banh_socola_o_mai=baked("Flour", "Chocolate", "DriedFruit"), banh_quy_socola=baked("Flour", "Honey", "Chocolate"),
    banh_su_kem=baked("Flour", "Egg", "Milk", "Chocolate"), banh_pho_mai_o_mai=baked("Flour", "Cheese", "DriedFruit"),
    # from the blender, and fruit
    cacao_trung=("blend", "Chocolate", "Egg", "Ice"), soda_trung_sua=("blend", "Egg", "Milk", "Ice"), kem_com=("blend", "Rice", "Milk", "Ice"), kem_dau_xanh=("blend", "Beans", "Milk", "Ice"),
    kem_socola_chuoi=("blend", "Chocolate", "Banana", "Ice"), cacao_mat_ong=("blend", "Chocolate", "Honey", "Ice"), nuoc_o_mai=("blend", "DriedFruit", "Ice"), o_mai_mat_ong=("blend", "DriedFruit", "Honey", "Ice"),
    o_mai_cam=("blend", "DriedFruit", "Orange", "Ice"), nuoc_dao=("blend", "Peach", "Ice"), nuoc_cam_dau=("blend", "Orange", "Strawberry", "Ice"), sinh_to_dao_dau=("blend", "Peach", "Strawberry", "Ice"),
    chuoi_mat_ong_da=("blend", "Banana", "Honey", "Ice"), che_dau_da=("blend", "Beans", "Honey", "Ice"),
    hoa_qua_dam=("plate", "Strawberry", "Banana", "Ice"), dia_o_mai=("plate", "DriedFruit", "Orange"),
    # from the pan: fried rice, patties, dry noodles with something fried on them
    com_rang_trung=wok("Rice", "Egg", "Leek"), com_rang_bo=wok("Rice", "Meat", "Leek"), com_rang_ga=wok("Rice", "Egg", "Chicken"), com_rang_tom=wok("Rice", "Egg", "Prawn"), com_rang_lap_xuong=wok("Rice", "Egg", "Pepperoni"),
    com_rang_thap_cam=wok("Rice", "Prawn", "Carrot", "Pepperoni"), cha_com=wok("Rice", "Meat"), trung_duc_thit=wok("Meat", "Egg", "Leek"), trung_ran_hanh=wok("Egg", "Leek"),
    bun_bo_nam_bo=("plate", NOODLES, ("pan", "Meat"), "Lettuce"), bun_cha_ha_noi=("plate", NOODLES, ("pan", "Meat"), "Carrot"), cha_ca_la_vong=("plate", NOODLES, ("pan", "Fish"), "Leek"),
    pho_tron_ga=("plate", NOODLES, ("pan", "Chicken"), "Lettuce"), mi_xao_tom=("plate", NOODLES, ("pan", "Prawn"), "Leek"), nom_bo_kho=("plate", ("pan", "Meat"), "Carrot", "Lettuce"), bo_ne=("plate", ("pan", "Meat"), ("pan", "Egg"), "Lettuce"),
    # from the fryer
    pho_mai_que=fritter("Flour", "Egg", "Cheese"), nem_ha_noi=fritter("Meat", "Egg", "Carrot"), nem_vuong=fritter("Meat", "Egg", "Prawn"), nem_chua_ran=fritter("Flour", "Meat"), banh_tom_ho_tay=fritter("Flour", "Egg", "Prawn"),
    banh_ran_ngot=fritter("Flour", "Beans", "Honey"), banh_ran_man=fritter("Flour", "Meat", "Carrot"), quay=fritter("Flour", "Egg"), chuoi_chien_mat_ong=fritter("Flour", "Banana", "Honey"), ca_vien_chien=fritter("Flour", "Fish"),
    ca_tam_bot=fritter("Flour", "Egg", "Fish"), ga_vien_pho_mai=fritter("Flour", "Chicken", "Cheese"),
    khoai_lac_pho_mai=("plate", ("fry", "Potato"), "Cheese"), ga_ran_dua_gop=("plate", ("fry", "Chicken"), "Carrot"), tom_khoai_chien=("plate", ("fry", "Prawn"), ("fry", "Potato")),
)
READY = dict(  # dishes of the game and of the pack: the SO, and what it is made of
    Soup_TomatoEgg=((C01, 4297104204293928506), ("pot", "Tomato", "Egg")),
    Steamed_Meat=((C01, 8589302843529647191), ("steam", ("mix", "Flour", "Meat"))), Steamed_Prawns=((C01, 2269723711679987294), ("steam", ("mix", "Flour", "Prawn"))),
    Cake_HoneyChocolate=((C01, -7260569617959640623), ("bake", ("mix", "Flour", "Egg", "Honey", "Chocolate"))),
    Fruit_OrangePeach=((C03, 1688160972360329989), ("plate", "Orange", "Peach")),
    Salad_Plain=((C01, 3628688913488709961), ("plate", "Lettuce")), Fry_Chips=((C01, -2351951517835746060), ("plate", ("fry", "Potato"))),
)
FOODS = {**OURS, **{k: food for k, (_, food) in READY.items()}}
BOTS = {1: 3738, 2: 8170, 3: 11664, 4: 14242}  # what 1 to 4 bots score offline, the mean of 24 rounds: LEVEL=trainstreet RUNS=24 ChefBots/probe/sim/run.sh. Again after a change of layout or menu
ZONES = (  # where each dish is cooked: the zones of levels/trainstreet/layout.txt, 1 to 6
    # 1 pot: phở, noodle soups, congee, stews
    ("pho_bo_tai pho_ga_ta pho_trung_chan bun_thang bun_ca_ha_noi bun_sot_vang mi_van_than bun_tom_hai_phong chao_suon chao_ca_hanh chao_tom chao_trung chao_dau bo_sot_vang ca_sot_ca_chua "
     "canh_tom_ca_chua ga_ham_dau Soup_TomatoEgg").split(),
    # 2 steamer, mixer: sticky rice, rice rolls, buns
    ("xoi_xeo xoi_lap_xuong xoi_thit_trung xoi_thap_cam xoi_nam banh_cuon_thit banh_cuon_trung banh_cuon_tom banh_gio banh_bao_lap_xuong banh_com banh_dau_xanh gio_trung trung_hap_tom tom_hap_hanh "
     "Steamed_Meat Steamed_Prawns").split(),
    # 3 oven, mixer: moon cakes, breads, cakes
    ("banh_mi_lap_xuong banh_mi_que banh_mi_o_mai banh_trung_muoi banh_nuong_thap_cam banh_nuong_trung banh_pia_dau banh_chuoi_nuong banh_chuoi_sua banh_socola_chuoi banh_socola_o_mai "
     "banh_quy_socola banh_su_kem banh_pho_mai_o_mai Cake_HoneyChocolate").split(),
    # 4 blender: drinks and fruit
    ("cacao_trung soda_trung_sua kem_com kem_dau_xanh kem_socola_chuoi cacao_mat_ong nuoc_o_mai o_mai_mat_ong o_mai_cam nuoc_dao nuoc_cam_dau sinh_to_dao_dau chuoi_mat_ong_da che_dau_da "
     "hoa_qua_dam dia_o_mai Fruit_OrangePeach").split(),
    # 5 pan, mixer, pot: fried rice, patties, dry noodles
    ("com_rang_trung com_rang_bo com_rang_ga com_rang_tom com_rang_lap_xuong com_rang_thap_cam cha_com trung_duc_thit trung_ran_hanh bun_bo_nam_bo bun_cha_ha_noi cha_ca_la_vong pho_tron_ga mi_xao_tom "
     "nom_bo_kho bo_ne Salad_Plain").split(),
    # 6 fryer, mixer: spring rolls, fritters, snacks
    ("pho_mai_que nem_ha_noi nem_vuong nem_chua_ran banh_tom_ho_tay banh_ran_ngot banh_ran_man quay chuoi_chien_mat_ong ca_vien_chien ca_tam_bot ga_vien_pho_mai khoai_lac_pho_mai ga_ran_dua_gop "
     "tom_khoai_chien Fry_Chips").split(),
)

# How food looks in a pan before and after: step -> {food: (raw, done)}, each a function that makes it
RAW_DONE = dict(pan={**{f: (looks.PIECES[f"raw({f})"], looks.PIECES[f"pan({f})"]) for f in ("Meat", "Fish", "Prawn")},
                     "Egg": (looks.PIECES["pan(Egg)"],) * 2, "Chicken": (looks.PIECES["pot(Chicken)"], looks.PIECES["pan(Chicken)"]),
                     **{f[1]: (None, getattr(LOOKS, name)) for name, f in OURS.items() if f[0] == "pan"}})  # None: the mixture

# ---- the old quarter round the kitchen. North is up; the camera sees about 23 m to each side of the middle (20 at the bottom, 29 at the top), 19 m north, 13 m south
WATERLINE = -0.6  # no water is seen here, the ground covers it
kitchen = lambda: bl.load_layout(os.path.join(bl.ROOT, LAYOUT))[0]
PAVE, ROAD = town.PAVE, town.ROAD
SHOPS = dict(  # what tube_house() is told: narrow houses, each with its shop on the ground floor
    pho=dict(w=3.0, shop=town.pho_shop, shade=("#2f6fd0",), extras=("laundry", "bloom")),
    lantern=dict(w=2.8, wall=town.CREAM, rail="urns", roof="tiles", shade=None, shop=town.lantern_shop, extras=("plants",), seed=2),
    fruit=dict(w=3.2, floors=3, wall=town.SUN, rail="wall", shade=("#3f8f5a", town.WHITE), board="#2f6f5a", shop=town.fruit_shop, extras=("laundry", "pediment"), seed=5),
    silk=dict(w=2.6, wall=town.ROSE, rail="wall", shade=(town.CREAM, "#e2a0a8"), board="#7a3a6a", shop=town.silk_shop, extras=("birds",), seed=3),
    basket=dict(w=2.6, wall=town.MINT, shade="tin", board="#8a5a2a", shop=town.basket_shop, extras=("bloom",), seed=4),
    paper=dict(w=2.5, floors=3, wall=town.SKY, roof="tin", shade=("#d9342b", "#f2b632"), shop=town.paper_shop, extras=("aircon",), seed=7),
    trees=dict(w=2.8, rail="urns", roof="tiles", shade=("#e8a33a",), board="#2f6f5a", shop=town.tree_shop, extras=("birds",), seed=6),
    cafe=dict(w=3.0, wall=town.CREAM, shade=("#6a4a34",), board="#5a3a24", shop=town.cafe, extras=("bloom", "plants"), seed=8),
    old=dict(w=3.4, floors=1, ground=2.25, wall="#d9b98a", leaf="#7a4a2e", roof="tiles", shade=None, board="#7a2f22", shop=town.lantern_shop, seed=11),
)
row = lambda *names: lambda: town.row(*({**SHOPS[n], **more} for n, more in ((n, {}) if isinstance(n, str) else n for n in names)))
RAILS, FRONTS = 18.0, 20.8  # x of the middle of the track and of the house fronts behind it
beside = lambda x, *things: lambda: railway.together(*((make, x, -0.04, z, 90) for make, z in things))  # one mesh of what stands along the rails
SCENERY = {  # mesh name -> its shape
    "paving": lambda: hills.yard(kitchen(), slab="#b5bca6", joint="#aab19b", kerb="#99a08a"), "ground": town.ground, "gate": town.city_gate,
    # the houses: west from the south up, north from the west on; no mesh may have more than 65535 vertices (20000 triangles always fit)
    "west 1": row(("trees", dict(shop=None)), ("paper", dict(shop=None, wall=town.MINT))), "west 2": row(("basket", dict(shop=None)), ("silk", dict(shop=None)), ("cafe", dict(shop=None))), "west 3": row("fruit", "lantern", "pho"),
    "north 0": lambda: row("basket", ("lantern", dict(wall=town.OCHRE, seed=12)))().put(town.cascade(town.window(town.Clay(), 0, 2.35, 0.8, 1.2), -0.7, 2.45, 0.02, 1.4, 0.5), (5.41, 0, 1.5), -90), "north 1": row("silk", ("cafe", dict(wall=town.SUN)), "paper"), "north 2": row("trees", "fruit"),
    "north 3": row(("pho", dict(wall=town.MINT, seed=9, extras=("plants", "laundry"))), ("basket", dict(wall=town.CREAM, rail="wall", seed=13, extras=("birds",))), "old"),
    "north 4": row(("cafe", dict(wall=town.ROSE, shade=("#3f8f7a", town.WHITE), board="#2f6f5a", seed=10, extras=("bloom", "aircon"))), ("silk", dict(wall=town.SKY, rail="iron", shade=("#8a5ab0",), seed=14, extras=("plants",))), ("trees", dict(wall=town.SUN, seed=15))),
    "banyan": town.banyan, "almond tree": town.almond_tree, "wires": lambda: town.wires(((-20.74, -10.2), (-20.74, -0.8), (-20.74, 5.05)), (-21.0, 3.75, 7.9), ((1, -22.45, 3.2, -3.4), (1, -15.2, 2.75, 0.0), (2, -22.45, 3.4, 1.6), (2, -22.45, 3.5, 7.4))),
    "lamps": town.lamps, "lamps north": lambda: town.lamps(24.0, 4, "x"),
    "chess": town.chess_players, "tea stall": town.tea_stall, "barber": town.barber, "flower stand": town.flower_stand, "sweeper": town.sweeper, "parked north": lambda: town.parked(6, 3, 48), "pho tables": lambda: railway.together((town.pho_table, -0.95, 0, 0, 0), (lambda: town.pho_table(1), 0.95, 0, 0.05, 40)),
    "kerbside": lambda: railway.together((lambda: town.pot("blades", 0.17), 0, 0, -7.6, 0), (lambda: town.pot("tall", 0.17, "#3f6f9a", 1, "#e8402c"), 0.02, 0, -7.0, 0), (town.bin_, 0, 0, -5.4, -90), (town.hydrant, 0, 0, -2.8, -90), (lambda: town.pot("bush", 0.19, "#e8dcc0", 2, "#e23a8a"), 0, 0, -1.3, 0),
                                      (lambda: town.pot("blades", 0.15, "#b5593a", 3), 0.05, 0, -0.75, 0), (town.cat, 0.05, 0, 0.3, -70), (lambda: town.pot("tall", 0.18, "#b5593a", 4), 0, 0, 3.4, 0), (lambda: town.pot("bush", 0.17, "#3f8f7a", 5, "#f7c83a"), 0.03, 0, 4.0, 0)),
    "cyclos": lambda: railway.together((lambda: town.cyclo("#2f8f6a", driver=False, guests=(dict(shirt="#6f8f5a", trousers="#3a4a3a", hat="#f0dfae", arms="hold"),)), -1.3, 0, 0, 90), (lambda: town.cyclo("#c8402a", "#2f6fb0", (), False), 1.3, 0, 0, 90)),
    "cyclo": town.cyclo, "kumquat ride": town.moped_tree, "family": town.moped_family, "blossom ride": town.moped_blossom, "basket ride": town.moped_baskets, "flower bike": town.flower_bike, "balloons": town.balloon_bike,
    "porter": town.porter, "flower porter": lambda: town.porter(("pink", "yellow"), shirt="#4f9a7a"), "school class": town.school_class, "bird man": town.bird_man, "dog walker": town.dog_walker, "tourists": town.tourists, "ladies": town.ladies,
    # the railway in the east, few meshes since each is a draw call
    "railway": lambda: railway.together((railway.track, RAILS, 0, 0, 0), (railway.platforms, RAILS, 0, 0, 0), (railway.posts, 16.05, -0.05, -1.9, 0), (railway.barrier, 15.9, -0.05, 9.85, 180), (railway.barrier, 20.0, -0.04, 13.35, 0),
                                        (railway.hut, 20.65, -0.04, 9.25, 90)),
    "east 1": beside(FRONTS, (railway.brick_house, -1.4), (railway.yellow_house, -4.3), (railway.laundry_house, -6.9)), "east 2": beside(FRONTS, (railway.laundry_house, 7.3), (railway.cafe_house, 4.5), (railway.hat_house, 1.5)),
    "east 3": beside(FRONTS, (railway.brick_house, 19.95), (railway.laundry_house, 17.25), (lambda: railway.yellow_house(True), 14.65)),
    "walkway": beside(20.1, (railway.racks, 7.35), (railway.rail_cafe, 5.2), (railway.stove, 3.2), (railway.hens, 1.3), (railway.bicycles, -2.7), (railway.homework, -4.9), (railway.washing_up, -7.0), (railway.pots, 15.2), (railway.bicycles, 17.6)),
    "train": railway.train, "keeper": railway.keeper, "fanner": railway.fanner, "flower bicycle": railway.flower_bicycle, "school run": railway.school_run,
    "red lanterns": railway.lanterns, "silk lanterns": lambda: railway.lanterns(("#e2559a", "#f7a51e", "#3f9ed0", "#d9342b"), 0.6), "washing": lambda: railway.laundry(railway.Clay(), (-1.1, 0, 0), (1.1, 0, 0), 3, 6),
    # the guests in the middle: three rows of low tables, a fountain, and lanes for the waiters
    "guests north": lambda: railway.together((railway.family, -4.05, -0.02, 2.75, 0), (railway.chess, -1.65, -0.02, 2.85, 0), (railway.kumquat, 0.15, -0.02, 3.35, 0), (railway.tea_stall, 1.95, -0.02, 2.75, 0), (railway.grandmother, 4.2, -0.02, 2.75, 0)),
    "guests middle": lambda: railway.together((railway.parasol, -3.75, -0.02, 0, 0), (railway.fountain, 0, -0.02, 0, 0), (lambda: town.pho_table(1), 3.75, -0.02, 0, 20)),
    "guests south": lambda: railway.together((railway.porters, -3.95, -0.02, -2.55, 0), (railway.couple, -1.45, -0.02, -2.65, 0), (railway.bougainvillea, 0.55, -0.02, -3.0, 0), (railway.students, 2.35, -0.02, -2.6, 0), (railway.kumquat, 4.55, -0.02, -2.9, 0)),
    "square": lambda: hills.yard(["." * 9] * 7, slab="#d3c19f", joint="#c8b693", kerb="#a39c8a"),  # their floor
    "waiter": railway.waiter,
}
ON_DECK = [  # mesh, x, y, z, yaw, and a scale if it isn't 1: the floor first
    ("paving", 0, 0, 0, 0), ("ground", 0, 0, 0, 0), ("gate", -18.45, ROAD, 8.0, 0),
    *[(f"west {i + 1}", -22.5, PAVE, z, -90) for i, z in enumerate((-14.4, -9.1, -0.9))], *[(f"north {i}", x, PAVE, 13.95, 0) for i, x in enumerate((-26.2, -15.9, -7.8, -1.8, 7.2))],
    ("banyan", -21.3, PAVE, -4.6, -90), *[("almond tree", x, PAVE, 10.98, yaw) for x, yaw in ((-9.6, 0), (1.4, 90), (10.9, 180))],
    ("wires", 0, PAVE, 0, 0), ("kerbside", -15.85, PAVE, 0, 0), ("kerbside", 15.85, -0.05, 0.6, 180), ("lamps", -15.2, 0, 0, 0), ("lamps", 15.2, 0, 0, 0), ("lamps north", 0, 0, 9.2, 0), ("almond tree", 26.5, PAVE, 15.0, 90),
    ("barber", -20.95, PAVE, 7.98, 0),
    ("flower stand", -8.9, ROAD, -12.05, 10), ("pho tables", -4.0, ROAD, -12.05, 0), ("tea stall", -0.75, ROAD, -12.15, 0), ("chess", 1.9, ROAD, -12.1, 0), ("sweeper", 7.6, ROAD, -12.05, 60),
    ("cyclos", -4.1, ROAD, 10.96, 0), ("parked north", 6.2, ROAD, 10.94, 0),
    *[(name, 0, 0, 0, 0) for name in ("railway", "east 1", "east 2", "east 3", "walkway", "guests north", "guests middle", "guests south")], ("square", 0, -0.02, 0, 0),
]
ON_WATER = []
AFLOAT = [("keeper", 19.8, 8.75, 80, 1, 0.56), ("flower bicycle", 21.4, 12.3, 90, 1, 0.5), ("school run", 15.25, 11.9, -90, 1, 0.43),
          ("fanner", 20.22, 3.72, 90, 1, 0.56), ("red lanterns", 20.3, 4.75, 90, 1, 2.06), ("silk lanterns", 20.3, 1.5, 90, 1, 2.06), ("washing", 20.4, 7.3, 90, 1, 3.5)]  # mesh, x, z, yaw, scale and how high above WATERLINE: what rocks a little
up = lambda y: y - WATERLINE
ROUND = [(x, up(ROAD), z) for x, z in ((-17.55, -20), (-17.55, -10), (-17.55, 0), (-17.55, 10), (-17.55, 20), (-17.55, 26), (-18.0, 27.2), (-18.9, 27.2), (-19.35, 26), (-19.35, 20), (-19.35, 10), (-19.35, 0), (-19.35, -10), (-19.35, -20), (-18.9, -21.2), (-18.0, -21.2), (-17.55, -20))]
TRAFFIC = ["cyclo", "kumquat ride", "flower bike", "family", "balloons", "basket ride", "blossom ride"]  # they go round and round on it
ROUTE, ROUND_SECONDS = "street", 34.0


def stroll(*half):
    """A round on foot: (x, z) from the middle to the east end and back to the middle; the west end is the same mirrored. The kerb is at |z| = 10.3."""
    return [(x, up(PAVE if abs(z) < 10.3 else ROAD), z) for x, z in (*half, *((-x, z) for x, z in half[-2::-1]))]


SWIM = [  # way, points, seconds, who: along the kitchen on the pavement and back in the street. Groups turn as one piece, so they swing out first
    ("train", [(RAILS, up(railway.RAIL), 45), (RAILS, up(railway.RAIL), -255)], 37.5, ["train"]),
    ("tables", [(x, up(-0.02), z) for x, z in ((-1.75, -1.25), (-1.95, 0), (-1.75, 1.2), (0, 1.35), (1.75, 1.2), (1.95, 0), (1.75, -1.25), (0, -1.4), (-1.75, -1.25))], 22.0, ["waiter"]),
    ("pavement", stroll((0, 9.87), (6, 9.87), (10.4, 9.87), (12.15, 10.05), (13.35, 10.7), (13.45, 11.5), (13.2, 11.75), (12.85, 11.95), (10.6, 12.02), (6, 12.02), (0, 12.02)), 62.0, ["porter", "bird man", "school class", "tourists"]),
    ("lane", stroll((0, -9.87), (6, -9.87), (9.6, -9.92), (11.6, -10.14), (13, -10.65), (13.8, -11.4), (13.3, -12.2), (12.3, -12.3), (11.4, -11.7), (10.4, -11), (9, -10.7), (6, -10.7), (0, -10.7)), 62.0, ["ladies", "flower porter", "dog walker"]),
]
STEADY = {"train"}  # ways without rocking: that also tilts by 2 degrees, 0.7 m at the ends of a train
PIGEON, BUTTERFLY = (C01, -565100322562595545), (C03, -53038433057310016)
LIFE = [  # the game's own: what, x, y (from WATERLINE), z, yaw, scale
    *[(PIGEON, "m_city_pigeon_01", x, up(ROAD), z, yaw, 0.4) for x, z, yaw in ((4.1, -12.3, 30), (4.7, -11.9, 200), (5.0, -12.6, 110))],
    (BUTTERFLY, "hover_butterfly", -8.9, -0.6, -12.05, 0, 0.6),
    (PIGEON, "m_city_pigeon_01", 15.75, up(-0.05), -6.6, 200, 0.4),
]
WATER = "PatrickLevelSet_v10.3(Patrick派大星)/s_patrick_13", "p_dlc4_water_01", 15.6

SOUND = dict(  # these fields of the LevelInfo; what isn't here is the first level's
    inLevelMusicSO=(C01, 8863680018120130488), inLevelMusic=None,  # City Living
    inLevelAmbiences=[18, 19],  # a city, its traffic
    audioDirectorySOs=[*((C01, p) for p in (-747193475163104145, -8158697709655165683, 1318073991826287110, 7250502473146543171, -8186198440044425511)),  # shared, steps, voices, menu, city
                       (C02, 2962611713216748509)],  # beach: the blender's
    onDeathEffectSO=None)  # no splash: there is no water
