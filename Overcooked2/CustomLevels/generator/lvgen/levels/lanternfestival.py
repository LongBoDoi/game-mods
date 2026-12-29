"""Lantern Festival: the festival of lights at the bottom of the deep sea, where no daylight comes. Fire glows on the west side of the
kitchen, sea creatures shine on its east side. What build_market.py asks of a level, as in floating.py; build_deepsea.py builds it. The
kitchen is drawn in levels/lanternfestival/layout.txt. Every dish looks like a light. A food is an ingredient's name or (step, food, food...)."""
import os

import build_level as bl
from lvgen.dishes import looks, looks_lanternfestival as LOOKS
from lvgen.scenery import glowwood, lamptown, parade, show, trench, vents
from lvgen.own import C01, C02, C03

BUILD = "build_deepsea"  # the script of its set, for kitchen_map.py
KEY, SCENE, TEMPLATE = "DeepSea_3", "s_deepsea_3", "LevelInfo_Test_3"
NAME, NAME_ZH = "Lantern Festival", "花灯节"
LAYOUT, PICTURE = "levels/lanternfestival/layout.txt", "levels/lanternfestival/picture.png"

INGREDIENTS = dict(  # the item a crate gives: (cab, pathID)
    Flour=(C01, -2295011524282671699), Egg=(C01, 1519280990190962054), Chocolate=(C01, 63961291923453116), Honey=(C01, 301736182680909778),
    Meat=(C01, 3020684563311488186), Chicken=(C01, 4818150036256072635), Prawn=(C01, 936874230012993748), Fish=(C01, 8664366297938668871),
    Tomato=(C01, 631046597550016836), Onion=(C01, 7009692019339760123), Mushroom=(C01, 8652536356244626701), Carrot=(C01, -3416204759814629973),
    Potato=(C01, -1420141834058446389), Cheese=(C01, 1418910359676892173), Lettuce=(C01, -2175138627486217559), Cucumber=(C01, -9040612660942721842),
    Banana=(C02, 2558458878379398736), Melon=(C02, 4931311237592101262), Sausage=(C02, -8238036507614935541), Beans=(C02, 3975771271775083066), Bacon=(C02, 5827206011369998646),
    Milk=(C03, 7821462315398322541), Cherry=(C03, 7087274506389971190), Orange=(C03, -4071965557457474683), Apple=(C03, -5744406756638019460),
    Ice=(C03, -7676813877525763498), Peach=(C03, -520013044619083235), Raspberry=(C03, -1912447020115238316), Grapes=(C03, 4238245168631208796),
    Corn=(C03, -564474155434211055), Noodles=(C03, -7392357383815109296), BokChoy=(C03, -8202317428099750613),
)

baked = lambda *foods: ("bake", ("mix", *foods))
fritter = lambda *foods: ("fry", ("mix", *foods))
fried = lambda food: ("fry", food)
OURS = dict(  # the names are functions in lvgen/dishes/looks_lanternfestival.py
    # from the oven
    candle_cake=baked("Flour", "Egg", "Milk", "Cherry"), sun_tart=baked("Flour", "Egg", "Orange"), moon_croissant=baked("Flour", "Milk", "Honey"), volcano_cake=baked("Flour", "Chocolate", "Cherry"),
    lighthouse_cake=baked("Flour", "Milk", "Cherry"), chocolate_lantern=baked("Flour", "Chocolate", "Orange"), carousel_cake=baked("Flour", "Egg", "Milk", "Orange"),
    galaxy_roll=baked("Flour", "Egg", "Milk", "Chocolate"), rainbow_cake=baked("Flour", "Cherry", "Orange", "Apple"), stained_glass_tart=baked("Flour", "Apple", "Honey"),
    comet_brioche=baked("Flour", "Egg", "Honey"), firefly_muffins=baked("Flour", "Egg", "Apple", "Chocolate"), lampshade_flan=baked("Egg", "Milk", "Orange"),
    # skewers from the barbecue
    torch_skewer=("grill", "Meat", "Tomato"), marquee_arrow=("grill", "Sausage", "Tomato"), fairy_lights=("grill", "Tomato", "Corn", "Onion"), lantern_kebab=("grill", "Meat", "Onion", "Corn"),
    campfire_skewers=("grill", "Sausage", "Corn", "Tomato"), sparkler_prawns=("grill", "Prawn", "Corn"), candelabra=("grill", "Mushroom", "Tomato"), street_lamp=("grill", "Chicken", "Mushroom", "Onion"),
    ferris_wheel=("grill", "Chicken", "Tomato", "Corn"), torchlight=("grill", "Chicken", "Corn"), hot_air_balloon=("grill", "Prawn", "Onion", "Tomato"), glow_worm=("grill", "Meat", "Mushroom", "Corn"),
    # from the pan
    sunny_morning=("plate", ("pan", "Egg"), ("pan", "Bacon")), solar_eclipse=("plate", ("pan", "Meat"), ("pan", "Egg")), ufo_burger=("plate", ("pan", "Meat"), "Cheese", "Lettuce"),
    desk_lamp=("plate", ("pan", "Sausage"), "Tomato", "Cheese"), headlight_car=("plate", ("pan", "Egg"), ("pan", "Sausage"), "Cucumber"), traffic_light=("plate", ("pan", "Egg"), "Tomato", "Cucumber"),
    magma_steak=("plate", ("pan", "Meat"), "Tomato", "Cheese"), festive_tree=("plate", ("pan", "Sausage"), "Lettuce", "Tomato"), fire_bowl=("plate", ("pan", "Bacon"), "Lettuce", "Tomato"),
    moon_landing=("plate", ("pan", "Egg"), "Cheese", "Cucumber"), tiki_mask=("plate", ("pan", "Bacon"), "Cheese", "Cucumber"), fire_engine=("plate", ("pan", "Sausage"), "Tomato", "Cucumber"),
    # from the roasting tray
    genie_lamp_chicken=("roast", "Chicken", "Apple", "Onion"), crown_of_candles=("roast", "Meat", "Carrot", "Potato"), fireplace_loaf=("roast", "Meat", "Tomato", "Mushroom"),
    chandelier_roast=("roast", "Potato", "Tomato", "Carrot"), lanternfish_roast=("roast", "Fish", "Onion", "Tomato"), film_projector=("roast", "Chicken", "Mushroom", "Carrot"),
    baked_apple_lamps=("roast", "Apple", "Carrot"), miners_helmet=("roast", "Meat", "Potato", "Tomato"), dragon_breath=("roast", "Chicken", "Tomato", "Potato"),
    potato_submarine=("roast", "Potato", "Onion", "Mushroom"), rocket_fish=("roast", "Fish", "Potato", "Carrot"), phoenix_roast=("roast", "Chicken", "Carrot"),
    # from the fryer
    firework_fritter=fritter("Flour", "Corn"), lightning_bolts=fritter("Potato", "Cheese"), light_bulb_croquettes=fritter("Potato", "Chicken", "Egg"), meteor_nuggets=fritter("Flour", "Egg", "Chicken"),
    sunburst_onion=fritter("Flour", "Onion"), firework_rockets=fritter("Flour", "Egg", "Prawn"), matchsticks=fritter("Flour", "Cheese", "Carrot"), spark_wheel=fritter("Flour", "Carrot"),
    shooting_stars=fritter("Potato", "Corn", "Cheese"), candle_corn_dogs=fritter("Flour", "Egg", "Corn"), lantern_puffs=fritter("Flour", "Egg", "Cheese"),
    bonfire_basket=("plate", fried("Potato"), fried("Carrot")), planet_rings=("plate", fried("Chicken"), fried("Onion")),
    # from the blender
    lava_lamp=("blend", "Raspberry", "Orange", "Ice"), moonlight_shake=("blend", "Banana", "Milk", "Ice"), aurora_smoothie=("blend", "Apple", "Grapes", "Ice"), sunrise_smoothie=("blend", "Peach", "Orange", "Ice"),
    nebula_shake=("blend", "Raspberry", "Grapes", "Milk", "Ice"), firefly_jar=("blend", "Apple", "Banana", "Ice"), crystal_ball=("blend", "Grapes", "Orange", "Ice"), candle_shake=("blend", "Peach", "Milk", "Ice"),
    dragon_fire=("blend", "Raspberry", "Peach", "Ice"), disco_ball=("blend", "Grapes", "Milk", "Ice"), neon_heart=("blend", "Melon", "Raspberry", "Ice"), fireworks_fizz=("blend", "Melon", "Peach", "Orange", "Ice"),
    # from the pot
    full_moon_ramen=("pot", "Noodles", "Egg", "BokChoy"), sunset_noodles=("pot", "Noodles", "BokChoy", "Carrot"), comet_chowder=("pot", "Fish", "Carrot", "Milk"), lava_pot=("pot", "Beans", "Carrot"),
    starry_night_soup=("pot", "Beans", "Egg", "Noodles"), ring_of_fire_soup=("pot", "Mushroom", "Milk", "Fish"), lantern_river=("pot", "Prawn", "Carrot", "BokChoy"), thunder_noodles=("pot", "Noodles", "Prawn", "Milk"),
    day_and_night_soup=("pot", "Beans", "Milk"), fire_dance_ramen=("pot", "Noodles", "Egg", "Prawn"), solar_system_soup=("pot", "Egg", "Carrot", "Mushroom", "Beans"), moonlit_fish=("pot", "Fish", "Noodles", "Milk"),
    night_fishing=("pot", "Fish", "Noodles", "BokChoy"),
    # from the steamer: buns and dumplings
    red_lantern_bun=("steam", "Flour", "Meat", "Carrot"), star_lantern_bun=("steam", "Flour", "Prawn", "Carrot"), carp_lantern=("steam", "Flour", "Egg", "Prawn"), lotus_lamp=("steam", "Flour", "Beans"),
    sky_lantern=("steam", "Flour", "Egg"), jack_o_lantern=("steam", "Flour", "Carrot", "Egg"), moon_rabbit_mooncake=("steam", "Flour", "Beans", "Egg"), jade_lantern=("steam", "Flour", "Chicken", "BokChoy"),
    rabbit_lantern=("steam", "Flour", "Chicken", "Carrot"), stone_lantern=("steam", "Flour", "Meat", "Mushroom"), glow_mushrooms=("steam", "Mushroom", "Egg", "BokChoy"),
    paper_boat_lamps=("steam", "Flour", "Prawn", "BokChoy"), pagoda_lantern=("steam", "Flour", "Meat", "BokChoy"),
)
READY = {}  # none of the game's own dishes
FOODS = dict(OURS)
BOTS = {1: 3482, 2: 7619, 3: 11311, 4: 13297}  # what 1 to 4 bots score offline, the mean of 24 rounds: LEVEL=lanternfestival RUNS=24 ChefBots/probe/sim/run.sh. Again after a change of layout or menu
ZONES = (  # where each dish is cooked: the zones of levels/lanternfestival/layout.txt, 1 to 8. Each has cookers that no other zone has, only mixers stand in two
    # 1 oven, mixer: cakes
    ("candle_cake sun_tart moon_croissant volcano_cake lighthouse_cake chocolate_lantern carousel_cake galaxy_roll rainbow_cake stained_glass_tart comet_brioche firefly_muffins lampshade_flan").split(),
    # 2 barbecue: skewers
    ("torch_skewer marquee_arrow fairy_lights lantern_kebab campfire_skewers sparkler_prawns candelabra street_lamp ferris_wheel torchlight hot_air_balloon glow_worm").split(),
    # 3 pan: plates with raw vegetables
    ("sunny_morning solar_eclipse ufo_burger desk_lamp headlight_car traffic_light magma_steak festive_tree fire_bowl moon_landing tiki_mask fire_engine").split(),
    # 4 roasting tray in the oven
    ("genie_lamp_chicken crown_of_candles fireplace_loaf chandelier_roast lanternfish_roast film_projector baked_apple_lamps miners_helmet dragon_breath potato_submarine rocket_fish phoenix_roast").split(),
    # 5 fryer, mixer: fritters
    ("firework_fritter lightning_bolts light_bulb_croquettes meteor_nuggets sunburst_onion firework_rockets matchsticks spark_wheel shooting_stars candle_corn_dogs lantern_puffs bonfire_basket planet_rings").split(),
    # 6 blender: drinks
    ("lava_lamp moonlight_shake aurora_smoothie sunrise_smoothie nebula_shake firefly_jar crystal_ball candle_shake dragon_fire disco_ball neon_heart fireworks_fizz").split(),
    # 7 pot: soups and noodles
    ("full_moon_ramen sunset_noodles comet_chowder lava_pot starry_night_soup ring_of_fire_soup lantern_river thunder_noodles day_and_night_soup fire_dance_ramen solar_system_soup moonlit_fish night_fishing").split(),
    # 8 steamer: buns and dumplings
    ("red_lantern_bun star_lantern_bun carp_lantern lotus_lamp sky_lantern jack_o_lantern moon_rabbit_mooncake jade_lantern rabbit_lantern stone_lantern glow_mushrooms paper_boat_lamps pagoda_lantern").split(),
)
# How food looks in a pan and on a skewer before and after: step -> {food: (raw, done)}, each a function that makes it
RAW_DONE = dict(pan={**{f: (looks.PIECES[f"raw({f})"], looks.PIECES[f"pan({f})"]) for f in ("Meat", "Bacon", "Sausage")}, "Egg": (looks.PIECES["pan(Egg)"],) * 2},
                grill={f: (LOOKS.FRESH[f], LOOKS.DONE[f]) for f in ("Meat", "Chicken", "Sausage", "Prawn", "Mushroom", "Tomato", "Onion", "Corn")})


def kitchen():
    return bl.load_layout(os.path.join(bl.ROOT, LAYOUT))[0]


PARTS = (show, vents, lamptown, glowwood, parade)  # the festival round the kitchen; trench is the ground it stands on


def everything(what):
    return [x for part in (trench, *PARTS) for x in getattr(part, what, [])]


WATERLINE = trench.SEA  # the sea floor: ON_WATER, SWIM and ROUTE are measured from it
LAMPS = everything("LAMPS")  # every light that stands still. The ground and the water show them all, the models those near them
PROFILE = (C01, 4182718915228268514)  # the camera's look in the game's space levels: dark towards the edges of the picture
SCENERY = trench.scenery(kitchen, LAMPS)  # mesh name -> its shape
for part in PARTS:
    SCENERY.update(part.SCENERY)
ON_DECK = trench.ON_DECK  # mesh, x, y, z, yaw, and a scale if it isn't 1
ON_WATER = everything("ON_WATER")  # mesh, x, z, yaw, scale, and a height over the sea floor if it isn't 0
AFLOAT, LIFE = [], []
(ROUTE, ROUND, ROUND_SECONDS, TRAFFIC), *SWIM = parade.SWIM
LEANING = parade.LEANING  # ways whose travellers look up and down along them
SWAY = everything("SWAY")  # mesh, or several that move as one, seconds, where in its round it starts (0 to 1), its places and turns
WATER = None  # the kitchen is under water: no surface to be seen, and nothing rocks on it
SOUND = dict(  # these fields of the LevelInfo
    inLevelMusicSO=(C02, -8266520140174388516), inLevelMusic=None,  # Moon Harvest's tune
    inLevelAmbiences=[59, 63],  # the sea, water that flows
    audioDirectorySOs=[*((C01, p) for p in (-747193475163104145, -8158697709655165683, 1318073991826287110, 7250502473146543171)),  # shared, steps, voices, menu
                       (C02, 2962611713216748509), (C02, 5747305857358742814)],  # beach: the blender's and the barbecue's; castle: the roasting tray's
    onDeathEffectSO=None)  # no splash: there is no surface
