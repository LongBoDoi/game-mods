"""Lantern Trench: the deck of a research station at the bottom of the sea, where only lamps and animals give light. What build_market.py asks
of a level, as in floating.py; build_deepsea.py builds it, as it does Turtleback Reef. The kitchen is drawn in levels/lanterntrench/layout.txt.
Every dish looks like something from the deep. A food is an ingredient's name or (step, food, food...)."""
import os

import build_level as bl
from lvgen.dishes import looks_lanterntrench as LOOKS
from lvgen.scenery import abyss
from lvgen.own import C01, C02, C03

BUILD = "build_deepsea"  # the script of its set, for kitchen_map.py
KEY, SCENE, TEMPLATE = "DeepSea_2", "s_deepsea_2", "LevelInfo_Test_5"
NAME, NAME_ZH = "Lantern Trench", "灯笼海沟"
LAYOUT, PICTURE = "levels/lanterntrench/layout.txt", "levels/lanterntrench/picture.png"

INGREDIENTS = dict(  # the item a crate gives: (cab, pathID). An ingredient that Turtleback Reef has too must be the same one
    Rice=(C01, -8670911447932211925), Seaweed=(C01, -6615601608552832917), Prawn=(C01, 936874230012993748), Fish=(C01, 8664366297938668871),
    Cucumber=(C01, -9040612660942721842), Carrot=(C01, -3416204759814629973), Egg=(C01, 1519280990190962054), Tomato=(C01, 631046597550016836),
    Potato=(C01, -1420141834058446389), Mushroom=(C01, 8652536356244626701), Cheese=(C01, 1418910359676892173), Meat=(C01, 3020684563311488186),
    Onion=(C01, 7009692019339760123), Chicken=(C01, 4818150036256072635), Flour=(C01, -2295011524282671699), Chocolate=(C01, 63961291923453116),
    Honey=(C01, 301736182680909778), Lettuce=(C01, -2175138627486217559), Pepperoni=(C01, 2123784941232325588),
    Sausage=(C02, -8238036507614935541), Blueberry=(C02, -1085912966318881713), Pineapple=(C02, -5968134740824987020), Melon=(C02, 4931311237592101262),
    Beans=(C02, 3975771271775083066),
    Broccoli=(C03, -5223917616736515096), Corn=(C03, -564474155434211055), Grapes=(C03, 4238245168631208796), Orange=(C03, -4071965557457474683),
    Milk=(C03, 7821462315398322541), Ice=(C03, -7676813877525763498), Noodles=(C03, -7392357383815109296), BokChoy=(C03, -8202317428099750613),
    Peach=(C03, -520013044619083235), Apple=(C03, -5744406756638019460), Cherry=(C03, 7087274506389971190), Blackberry=(C03, 4017398060666774403),
    Leek=(C03, 1442850641421094251),
)

baked = lambda *foods: ("bake", ("mix", *foods))
panned = lambda *foods: ("pan", ("mix", *foods))
fried = lambda food: ("fry", food)
OURS = dict(  # the names are functions in lvgen/dishes/looks_lanterntrench.py
    # from the oven
    sun_star_pizza=baked("Flour", "Cheese", "Tomato"), isopod_bread=baked("Flour", "Cheese", "Pepperoni"), volcano_calzone=baked("Flour", "Cheese", "Tomato", "Pepperoni"),
    submarine_loaf=baked("Flour", "Milk", "Cheese"), torpedo_rolls=baked("Flour", "Milk", "Pepperoni"), black_smoker_cake=baked("Flour", "Chocolate"),
    sperm_whale_cake=baked("Flour", "Milk", "Chocolate"), vampire_squid_cake=baked("Flour", "Chocolate", "Cherry"), diving_helmet_pie=baked("Flour", "Apple"),
    lantern_pie=baked("Flour", "Apple", "Cherry"), tubeworm_tarts=baked("Flour", "Cherry"), dumbo_muffins=baked("Flour", "Milk", "Cherry"), porthole_tart=baked("Flour", "Milk", "Apple"),
    gulper_strudel=baked("Flour", "Cheese", "Apple"), sea_mine_cake=baked("Flour", "Milk", "Chocolate", "Cherry"), anchor_biscuits=baked("Flour", "Chocolate", "Apple"),
    # from the pot: noodle soups, hotpots, stews
    anglerfish_ramen=("pot", "Noodles", "Fish", "BokChoy"), kraken_ramen=("pot", "Noodles", "Meat", "Egg"), jellyfish_ramen=("pot", "Noodles", "Chicken", "Mushroom"), glow_forest_noodles=("pot", "Noodles", "Mushroom", "BokChoy"),
    barreleye_noodles=("pot", "Noodles", "Egg"), submarine_ramen=("pot", "Noodles", "Meat", "BokChoy"), black_smoker_chili=("pot", "Meat", "Beans"), sea_mine_stew=("pot", "Meat", "Beans", "Mushroom"),
    brittle_star_stew=("pot", "Chicken", "Beans", "BokChoy"), gulper_hotpot=("pot", "Fish", "Mushroom", "BokChoy"), periscope_soup=("pot", "Chicken", "Mushroom"), fangtooth_stew=("pot", "Fish", "Beans"),
    isopod_hotpot=("pot", "Meat", "Mushroom", "BokChoy"), white_squid_soup=("pot", "Chicken", "Egg", "BokChoy"), hatchetfish_soup=("pot", "Fish", "Egg"), captain_nemos_hotpot=("pot", "Noodles", "Chicken", "Fish", "Meat"),
    # from the fryer, with something fresh
    fangtooth_in_weeds=("plate", fried("Fish"), "Lettuce"), anglerfish_platter=("plate", fried("Fish"), "Tomato", "Lettuce"), krill_swarm=("plate", fried("Prawn"), "Lettuce"), vent_shrimp_salad=("plate", fried("Prawn"), "Tomato", "Cucumber"),
    diver_nuggets=("plate", fried("Chicken"), "Pineapple"), treasure_chest_chicken=("plate", fried("Chicken"), "Tomato", "Lettuce"), shipwreck_basket=("plate", fried("Chicken"), fried("Potato")), tubeworm_fries=("plate", fried("Potato"), "Tomato"),
    glass_sponge_fries=("plate", fried("Potato"), "Cheese"), porthole_rings=("plate", fried("Onion"), "Lettuce"), feather_star_prawns=("plate", fried("Prawn"), "Pineapple"), submarine_fish=("plate", fried("Fish"), "Cucumber"),
    octopus_chicken=("plate", fried("Chicken"), "Cheese", "Tomato"), pirate_fish=("plate", fried("Fish"), "Pineapple", "Lettuce"), anchor_chain_basket=("plate", fried("Onion"), fried("Potato")), sea_floor_crawlers=("plate", fried("Prawn"), fried("Chicken"), "Cucumber"),
    # from the frying pan: pancakes, omelettes, potato cakes
    yeti_crab_pancake=panned("Flour", "Egg", "Prawn"), lanternfish_pancakes=panned("Flour", "Egg", "Corn"), jellyfish_pancakes=panned("Flour", "Egg", "Blueberry"), sea_pen_omelette=panned("Egg", "Seaweed"),
    comb_jelly_omelette=panned("Egg", "Corn"), flapjack_octopus=panned("Egg", "Potato"), sea_pig_hash=panned("Potato", "Leek"), giant_squid_omelette=panned("Egg", "Prawn", "Leek"),
    ghost_shark_rosti=panned("Flour", "Potato", "Leek"), sea_spider_pancake=panned("Flour", "Corn", "Leek"), glass_sponge_waffle=panned("Flour", "Corn", "Honey"), giant_eye_pancakes=panned("Flour", "Blueberry", "Honey"),
    treasure_map_tortilla=panned("Egg", "Potato", "Corn"), frilled_shark_pancake=panned("Flour", "Prawn", "Seaweed"), oarfish_omelette=panned("Egg", "Seaweed", "Leek"), dumbo_pancakes=panned("Flour", "Egg", "Honey"),
    # from the blender
    lantern_light=("blend", "Peach", "Ice"), twilight_zone=("blend", "Peach", "Blackberry", "Ice"), midnight_ink=("blend", "Blackberry", "Ice"), vampire_squid_shake=("blend", "Blackberry", "Milk", "Ice"),
    abyss_fizz=("blend", "Grapes", "Ice"), trench_sunset=("blend", "Grapes", "Peach", "Ice"), ghost_jelly_shake=("blend", "Grapes", "Milk", "Ice"), bottomless_slush=("blend", "Grapes", "Blackberry", "Ice"),
    tubeworm_cooler=("blend", "Melon", "Ice"), vent_fire=("blend", "Melon", "Peach", "Ice"), flapjack_float=("blend", "Melon", "Milk", "Ice"), gulper_gulp=("blend", "Melon", "Blackberry", "Ice"),
    sunken_sun=("blend", "Orange", "Peach", "Ice"), submarine_shake=("blend", "Orange", "Milk", "Ice"), alarm_jelly=("blend", "Orange", "Blackberry", "Ice"), pearl_diver=("blend", "Peach", "Milk", "Ice"),
    # from the steamer
    ghost_octopus_rice=("steam", "Rice", "Chicken"), diver_rice=("steam", "Rice", "Chicken", "Carrot"), sausage_octopus_rice=("steam", "Rice", "Sausage"), submarine_rice=("steam", "Rice", "Sausage", "Egg"),
    isopod_rice=("steam", "Rice", "Beans"), sea_mine_rice=("steam", "Rice", "Beans", "Egg"), whale_rice=("steam", "Rice", "Broccoli"), anglerfish_rice=("steam", "Rice", "Egg", "Carrot"),
    coral_chicken=("steam", "Chicken", "Broccoli"), squid_chicken=("steam", "Chicken", "Carrot", "Broccoli"), whale_bone_custard=("steam", "Chicken", "Egg"), flapjack_custard=("steam", "Egg", "Carrot"),
    deep_garden_custard=("steam", "Egg", "Broccoli"), gulper_sausages=("steam", "Sausage", "Beans"), tubeworm_sausages=("steam", "Sausage", "Carrot", "Broccoli"), lantern_carrots=("steam", "Carrot", "Broccoli"),
)
READY = {}  # none of the game's own dishes
FOODS = dict(OURS)
BOTS = {1: 3498, 2: 7934, 3: 12326, 4: 15670}  # what 1 to 4 bots score offline, the mean of 24 rounds: LEVEL=lanterntrench RUNS=24 ChefBots/probe/sim/run.sh. Again after a change of layout or menu
EASE = 0.9  # its star scores are 10 % lower than the other levels' would be (the user, 29 December 2026)
ZONES = tuple([d for d, f in OURS.items() if f[0] == step or step == "fry" and f[0] == "plate"] for step in ("bake", "pot", "fry", "pan", "blend", "steam"))  # where each dish is cooked: the zones of the layout, 1 to 6
RAW_DONE = dict(pan={f[1]: (None, getattr(LOOKS, name)) for name, f in OURS.items() if f[0] == "pan"})  # None: the mixture

# ---- the trench round the kitchen
WATERLINE = -6.0  # here: the sea floor
kitchen = lambda: bl.load_layout(os.path.join(bl.ROOT, LAYOUT))[0]
SCENERY = {"abyss deck": lambda: abyss.floor(kitchen()), "abyss platform": lambda: abyss.platform(kitchen()), **abyss.SCENERY}  # mesh name -> its shape
ON_DECK = [("abyss deck", 0, 0, 0, 0), ("abyss platform", 0, 0, 0, 0)]  # mesh, x, y, z, yaw, and a scale if it isn't 1
ON_WATER = abyss.ON_WATER  # mesh, x, z, yaw, scale, and a height over the sea floor if it isn't 0
AFLOAT, LIFE = [], []
(ROUTE, ROUND, ROUND_SECONDS, TRAFFIC), *SWIM = abyss.SWIM
SWAY = abyss.SWAY  # mesh, seconds, where in its round it starts (0 to 1), its places and turns
WATER = None  # the kitchen is under water: no surface to be seen, and nothing rocks on it
SOUND = dict(  # these fields of the LevelInfo; what isn't here is the first level's
    inLevelMusicSO=(C01, 5795944711289936776), inLevelMusic=None,  # Outer Space
    inLevelAmbiences=[59, 63],  # the sea, water that flows
    audioDirectorySOs=[*((C01, p) for p in (-747193475163104145, -8158697709655165683, 1318073991826287110, 7250502473146543171)),  # shared, steps, voices, menu
                       (C02, 2962611713216748509)],  # beach: the blender's
    onDeathEffectSO=None)  # no splash: there is no surface
