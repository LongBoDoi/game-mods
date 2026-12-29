"""Turtleback Reef: a kitchen on the shell of a giant sea turtle that glides over a coral reef. What build_market.py asks of a level, as
in floating.py; build_deepsea.py builds it. The kitchen is drawn in levels/turtleback/layout.txt. Every dish looks like something from the sea.
A food is an ingredient's name or (step, food, food...)."""
import os

import build_level as bl
from lvgen import motion
from lvgen.dishes import looks_turtleback as LOOKS
from lvgen.scenery import palace, reef, seaturtle, swimmers, wreck
from lvgen.own import C01, C02, C03

BUILD = "build_deepsea"  # the script of its set, for kitchen_map.py
KEY, SCENE, TEMPLATE = "DeepSea_1", "s_deepsea_1", "LevelInfo_Test_4"
NAME, NAME_ZH = "Turtleback Reef", "龟背珊瑚礁"
LAYOUT, PICTURE = "levels/turtleback/layout.txt", "levels/turtleback/picture.png"

INGREDIENTS = dict(  # the item a crate gives: (cab, pathID). No Salmon: on crates and tickets it looks just like Fish
    Rice=(C01, -8670911447932211925), Seaweed=(C01, -6615601608552832917), Prawn=(C01, 936874230012993748),
    Fish=(C01, 8664366297938668871), Cucumber=(C01, -9040612660942721842), Carrot=(C01, -3416204759814629973), Egg=(C01, 1519280990190962054),
    Pasta=(C01, -497552763390992800), Tomato=(C01, 631046597550016836), Potato=(C01, -1420141834058446389), Mushroom=(C01, 8652536356244626701),
    Cheese=(C01, 1418910359676892173), Meat=(C01, 3020684563311488186), Onion=(C01, 7009692019339760123), Chicken=(C01, 4818150036256072635),
    Flour=(C01, -2295011524282671699), Chocolate=(C01, 63961291923453116), Honey=(C01, 301736182680909778),
    Bacon=(C02, 5827206011369998646), Sausage=(C02, -8238036507614935541), Strawberry=(C02, -3674008091945701824), Blueberry=(C02, -1085912966318881713),
    Banana=(C02, 2558458878379398736), Pineapple=(C02, -5968134740824987020), Melon=(C02, 4931311237592101262),
    Broccoli=(C03, -5223917616736515096), Corn=(C03, -564474155434211055), Grapes=(C03, 4238245168631208796), Orange=(C03, -4071965557457474683),
    Milk=(C03, 7821462315398322541), Ice=(C03, -7676813877525763498),
)

rice = ("pot", "Rice")
baked = lambda *foods: ("bake", ("mix", *foods))
fritter = lambda *foods: ("fry", ("mix", *foods))
fried = lambda food: ("fry", food)
OURS = dict(  # the names are functions in lvgen/looks_turtleback.py
    # from the oven
    starfish_biscuits=baked("Flour", "Honey"), clam_brownie=baked("Flour", "Egg", "Chocolate"), whale_cake=baked("Flour", "Egg", "Blueberry"), coral_cake=baked("Flour", "Egg", "Strawberry"),
    urchin_buns=baked("Flour", "Strawberry", "Chocolate"), seahorse_bread=baked("Flour", "Honey", "Cheese"), crab_scones=baked("Flour", "Honey", "Strawberry"), manta_tart=baked("Flour", "Milk", "Blueberry"),
    jellyfish_flan=baked("Egg", "Milk", "Honey"), pearl_macarons=baked("Egg", "Milk", "Strawberry"), nautilus_roll=baked("Flour", "Milk", "Honey", "Chocolate"),
    clownfish_cheesecake=baked("Egg", "Milk", "Honey", "Cheese"), treasure_pie=baked("Flour", "Honey", "Strawberry", "Blueberry"),
    # sushi: rice from the pot, the rest raw
    salmon_maki=("plate", rice, "Seaweed", "Fish"), sea_cucumber_maki=("plate", rice, "Seaweed", "Cucumber"), dragon_maki=("plate", rice, "Seaweed", "Fish", "Cucumber"),
    clownfish_nigiri=("plate", rice, "Fish"), lobster_nigiri=("plate", rice, "Prawn"), orca_onigiri=("plate", rice, "Seaweed"), anemone_gunkan=("plate", rice, "Seaweed", "Carrot"),
    sea_serpent_roll=("plate", rice, "Seaweed", "Prawn", "Cucumber"), parrotfish_roll=("plate", rice, "Seaweed", "Fish", "Prawn"), turtle_rice=("plate", rice, "Cucumber", "Carrot"),
    poke_lagoon=("plate", rice, "Fish", "Cucumber", "Carrot"), sashimi_shell=("plate", rice, "Fish", "Prawn", "Cucumber"), kelp_salad=("plate", rice, "Seaweed", "Cucumber", "Carrot"),
    # from the griddle
    octopus_breakfast=("griddle", "Egg", "Sausage"), bacon_waves=("griddle", "Egg", "Bacon"), captains_breakfast=("griddle", "Egg", "Bacon", "Sausage", "Tomato"),
    sea_monster_hash=("griddle", "Egg", "Potato", "Onion"), anglerfish_patty=("griddle", "Meat", "Cheese", "Onion"), squid_sausages=("griddle", "Sausage", "Potato", "Onion"),
    jellyfish_mushrooms=("griddle", "Mushroom", "Bacon", "Cheese"), crab_steak=("griddle", "Meat", "Egg", "Tomato"), moray_potatoes=("griddle", "Potato", "Bacon", "Cheese"),
    pirate_grill=("griddle", "Meat", "Bacon", "Sausage", "Onion"), reef_vegetables=("griddle", "Mushroom", "Tomato", "Onion"), turtle_omelette=("griddle", "Egg", "Cheese", "Mushroom", "Tomato"),
    # from the blender
    blue_lagoon=("blend", "Blueberry", "Milk", "Ice"), coral_cooler=("blend", "Strawberry", "Pineapple", "Ice"), island_sunset=("blend", "Orange", "Pineapple", "Ice"), shark_bite=("blend", "Melon", "Strawberry", "Ice"),
    octopus_ink=("blend", "Grapes", "Blueberry", "Ice"), pearl_milkshake=("blend", "Banana", "Blueberry", "Milk", "Ice"), whirlpool_shake=("blend", "Strawberry", "Banana", "Milk", "Ice"), sea_dragon_fizz=("blend", "Grapes", "Melon", "Ice"),
    treasure_colada=("blend", "Pineapple", "Banana", "Milk", "Ice"), deep_sea_storm=("blend", "Grapes", "Orange", "Blueberry", "Ice"),
    banana_dolphins=("blend", "Banana", "Grapes", "Ice"), watermelon_shark=("blend", "Melon", "Orange", "Pineapple", "Ice"),
    # from the fryer
    prawn_tempura=fritter("Flour", "Prawn"), octopus_balls=fritter("Potato", "Egg", "Prawn"), golden_fish=fritter("Flour", "Corn", "Fish"), crab_croquettes=fritter("Potato", "Cheese", "Prawn"),
    lifebuoy_rings=fritter("Flour", "Egg", "Onion"), corn_starfish=fritter("Potato", "Egg", "Corn"), scallop_puffs=fritter("Flour", "Egg", "Corn", "Cheese"), kelp_crisps=fritter("Flour", "Seaweed"),
    pufferfish_balls=fritter("Potato", "Egg", "Onion"), eel_rolls=fritter("Potato", "Fish", "Seaweed"),
    fish_and_chips=("plate", fried("Fish"), fried("Potato")), prawn_and_chips=("plate", fried("Prawn"), fried("Potato"), "Cheese"), sea_basket=("plate", fried("Fish"), fried("Prawn"), fried("Onion")),
    # from the pot: soups and pasta
    bouillabaisse=("pot", "Fish", "Prawn", "Tomato"), pearl_chowder=("pot", "Fish", "Potato", "Milk"), lobster_bisque=("pot", "Prawn", "Tomato", "Milk"), spaghetti_marina=("pot", "Pasta", "Prawn", "Tomato"),
    shipwreck_pasta=("pot", "Pasta", "Fish", "Cheese"), jellyfish_pasta=("pot", "Pasta", "Mushroom", "Milk"), seashell_pasta=("pot", "Pasta", "Cheese", "Milk"), kelp_forest_soup=("pot", "Broccoli", "Potato", "Milk"),
    anemone_pasta=("pot", "Pasta", "Tomato", "Mushroom"), coral_garden_pasta=("pot", "Pasta", "Broccoli", "Prawn", "Cheese"), lagoon_stew=("pot", "Fish", "Prawn", "Mushroom", "Potato"), volcano_soup=("pot", "Tomato", "Potato", "Cheese"),
    # from the roasting tray
    captains_chicken=("roast", "Chicken", "Potato", "Carrot"), pirate_chicken=("roast", "Chicken", "Corn", "Tomato"), treasure_island=("roast", "Chicken", "Potato", "Broccoli", "Corn"),
    fish_boat=("roast", "Fish", "Potato", "Tomato"), reef_fish=("roast", "Fish", "Carrot", "Broccoli"), swordfish_bake=("roast", "Fish", "Corn", "Onion", "Potato"),
    whale_roast=("roast", "Meat", "Potato", "Onion"), kraken_roast=("roast", "Meat", "Carrot", "Onion", "Tomato"), submarine_meatloaf=("roast", "Meat", "Corn", "Carrot"),
    coral_vegetables=("roast", "Broccoli", "Carrot", "Corn"), anemone_tomatoes=("roast", "Tomato", "Onion", "Broccoli"), sea_turtle_roast=("roast", "Meat", "Broccoli", "Potato"),
    # from the steamer
    fish_in_kelp=("steam", "Fish", "Seaweed", "Carrot"), coral_fish=("steam", "Fish", "Broccoli", "Corn"), crab_rice=("steam", "Rice", "Prawn", "Carrot"), seal_rice=("steam", "Rice", "Seaweed", "Egg"),
    treasure_rice=("steam", "Rice", "Corn", "Carrot"), hermit_crab_rice=("steam", "Rice", "Prawn", "Mushroom"), narwhal_rice=("steam", "Rice", "Fish", "Carrot"), sea_custard=("steam", "Egg", "Prawn", "Mushroom"),
    lobster_and_corn=("steam", "Prawn", "Corn"), sea_snail_omelette=("steam", "Egg", "Seaweed"), sea_garden=("steam", "Broccoli", "Corn", "Mushroom"), prawn_forest=("steam", "Prawn", "Broccoli", "Seaweed"),
    stingray_fillet=("steam", "Fish", "Mushroom", "Egg"),
)
READY = {}  # none of the game's own dishes
FOODS = dict(OURS)
BOTS = {1: 4161, 2: 8767, 3: 13142, 4: 16476}  # what 1 to 4 bots score offline, the mean of 24 rounds: LEVEL=turtleback RUNS=24 ChefBots/probe/sim/run.sh. Again after a change of layout or menu
ZONES = (  # where each dish is cooked: the zones of levels/turtleback/layout.txt, 1 to 8. Each has cookers that no other zone has, only pots and mixers stand in two
    # 1 oven, mixer: cakes and breads
    ("starfish_biscuits clam_brownie whale_cake coral_cake urchin_buns seahorse_bread crab_scones manta_tart jellyfish_flan pearl_macarons nautilus_roll clownfish_cheesecake treasure_pie").split(),
    # 2 pot: sushi
    ("salmon_maki sea_cucumber_maki dragon_maki clownfish_nigiri lobster_nigiri orca_onigiri anemone_gunkan sea_serpent_roll parrotfish_roll turtle_rice poke_lagoon sashimi_shell kelp_salad").split(),
    # 3 griddle: breakfasts and grills
    ("octopus_breakfast bacon_waves captains_breakfast sea_monster_hash anglerfish_patty squid_sausages jellyfish_mushrooms crab_steak moray_potatoes pirate_grill reef_vegetables turtle_omelette").split(),
    # 4 blender: drinks
    ("blue_lagoon coral_cooler island_sunset shark_bite octopus_ink pearl_milkshake whirlpool_shake sea_dragon_fizz treasure_colada deep_sea_storm banana_dolphins watermelon_shark").split(),
    # 5 fryer, mixer: fritters and chips
    ("prawn_tempura octopus_balls golden_fish crab_croquettes lifebuoy_rings corn_starfish scallop_puffs kelp_crisps pufferfish_balls eel_rolls fish_and_chips prawn_and_chips sea_basket").split(),
    # 6 pot: soups and pasta
    ("bouillabaisse pearl_chowder lobster_bisque spaghetti_marina shipwreck_pasta jellyfish_pasta seashell_pasta kelp_forest_soup anemone_pasta coral_garden_pasta lagoon_stew volcano_soup").split(),
    # 7 roasting tray in the oven
    ("captains_chicken pirate_chicken treasure_island fish_boat reef_fish swordfish_bake whale_roast kraken_roast submarine_meatloaf coral_vegetables anemone_tomatoes sea_turtle_roast").split(),
    # 8 steamer
    ("fish_in_kelp coral_fish crab_rice seal_rice treasure_rice hermit_crab_rice narwhal_rice sea_custard lobster_and_corn sea_snail_omelette sea_garden prawn_forest stingray_fillet").split(),
)
RAW_DONE = {}  # no frying pan, no skewers

# ---- the sea round the kitchen
WATERLINE = -6.0  # here: the sea floor
kitchen = lambda: bl.load_layout(os.path.join(bl.ROOT, LAYOUT))[0]
SCENERY = {  # mesh name -> its shape
    "floor": lambda: seaturtle.floor(kitchen()), "shell": lambda: seaturtle.shell(kitchen()), "growth": lambda: seaturtle.growth(kitchen()), "head": seaturtle.head, "tail": seaturtle.tail,
    "front flipper n": lambda: seaturtle.front_flipper(-1), "front flipper s": seaturtle.front_flipper, "back flipper n": lambda: seaturtle.back_flipper(-1), "back flipper s": seaturtle.back_flipper,
    **reef.SCENERY, **palace.SCENERY, **wreck.SCENERY, **swimmers.SCENERY,
}
ON_DECK = [("floor", 0, 0, 0, 0), ("shell", 0, 0, 0, 0), ("growth", 0, 0, 0, 0)]  # mesh, x, y, z, yaw, and a scale if it isn't 1
ON_WATER = [*reef.ON_WATER, *palace.ON_WATER, *wreck.ON_WATER]  # mesh, x, z, yaw, scale, and a height over the sea floor if it isn't 0
AFLOAT, LIFE = [], []
(ROUTE, ROUND, ROUND_SECONDS, TRAFFIC), *SWIM = [*swimmers.SWIM, *palace.SWIM]
SWAY = [  # mesh, seconds, where in its round it starts (0 to 1), its places and turns: the turtle swims
    ("head", 9.0, 0.0, motion.swing((16.4, -0.75, 0), move=(0.12, 0.10, 0), turn=(2.0, 2.5, 0), rest=(0, 90, 0), late=0.2)),
    ("tail", 7.0, 0.0, motion.swing((-16.9, -0.8, 0), turn=(0, 7, 0), rest=(0, 90, 0))),
    ("front flipper n", 8.0, 0.0, motion.swing((11.2, -0.95, 7.6), turn=(0, 7, 6), rest=(0, 90, -5), late=0.25)), ("front flipper s", 8.0, 0.0, motion.swing((11.2, -0.95, -7.6), turn=(0, -7, -6), rest=(0, 90, 5), late=0.25)),
    ("back flipper n", 8.0, 0.4, motion.swing((-11.8, -1.0, 7.4), turn=(0, 8, 4), rest=(0, 90, -4), late=0.25)), ("back flipper s", 8.0, 0.4, motion.swing((-11.8, -1.0, -7.4), turn=(0, -8, -4), rest=(0, 90, 4), late=0.25)),
    *reef.SWAY, *palace.SWAY, *wreck.SWAY, *swimmers.SWAY,
]
WATER = None  # the kitchen is under water: no surface to be seen, and nothing rocks on it
SOUND = dict(  # these fields of the LevelInfo
    inLevelMusicSO=(C02, -2282260019896520450), inLevelMusic=None,  # the beach levels' tune
    inLevelAmbiences=[59, 63],  # the sea, water that flows
    audioDirectorySOs=[*((C01, p) for p in (-747193475163104145, -8158697709655165683, 1318073991826287110, 7250502473146543171)),  # shared, steps, voices, menu
                       (C02, 2962611713216748509), (C02, -3819212481386961740), (C02, 5747305857358742814)],  # beach: the blender's; camp: the griddle's; castle: the roasting tray's
    onDeathEffectSO=None)  # no splash: there is no surface
