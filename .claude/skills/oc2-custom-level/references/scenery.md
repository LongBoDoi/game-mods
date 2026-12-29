# Scenery, movement, camera, sound

## Lively means

At least one of each: ground or water that fills the picture, things that travel, things that sway or rock, people, plants, animals, and buildings that tell the place. Put them behind the north wall and at both sides; south of the kitchen little is seen. The lists in `lvgen/levels/floating.py` (a river), `lvgen/levels/highland.py` (land, with a road and a stream) and `lvgen/levels/trainstreet.py` (a town without water) are the pattern: `SCENERY`, `ON_WATER`, `AFLOAT`, `ON_DECK`, `TRAFFIC`, `LIFE`. In all but `ON_DECK` heights count from `WATERLINE`. `lvgen/levels/turtleback.py` is a level under water: `WATERLINE` is the sea floor, 6 m down, and `WATER = None` leaves out the surface and the rocking on it. An entry of `ON_WATER` or `AFLOAT` may end with a height of its own.

Sources, cheapest first:
1. **The game's own props** by path ID (`LIFE`): they come with their animation. 130 measured pieces, one a line with size, cost, tags and notes, are in [props.json](props.json) (search it, don't read it whole; where the notes exist, `.tools/level-work/feast/decor_sheet_*.png` shows them): water, docks, trees, stalls, lanterns, people, birds, butterflies...
2. **Own models** in clay, as in `lvgen/scenery/market.py` (boats, sellers, houses, plants), `lvgen/scenery/hills.py` (terraced fields, a road, carts, animals, villagers), `lvgen/scenery/oldquarter.py` (narrow houses with shops, a city gate, trees, cyclos and motorbikes), `lvgen/scenery/railway.py` (a train and its track, houses, guests at tables), `lvgen/scenery/citizens.py` (townspeople, sitting too), `lvgen/scenery/seaturtle.py` (a sea turtle that carries the kitchen), `lvgen/scenery/reef.py` (sand, corals, kelp, anemones), `lvgen/scenery/palace.py` (a palace of shells and its axolotls), `lvgen/scenery/wreck.py` (a galleon, an octopus, a diver, a treasure), `lvgen/scenery/swimmers.py` (whale shark, mantas, shoals, axolotls, lionfish, anglerfish, jellyfish, crabs) and `lvgen/scenery/abyss.py` (a station of domes, submarines, divers, black smokers, glowing plants, a whale's bones). For the dark: `lvgen/scenery/lights.py` (flames, candles, lanterns, stars, windows, halos), `lvgen/scenery/lampfolk.py` (the lantern folk) and the parts of Lantern Festival: `lvgen/scenery/trench.py` (basalt, rivers of light, garlands), `show.py` (a lotus that opens, dancers, musicians), `vents.py` (a forge, smoking chimneys, tube worms, crabs), `lamptown.py` (houses like jellyfish and glass sponges, market stalls, a moon bridge), `glowwood.py` (an anglerfish, glowing plants, a small submarine), `parade.py` (a lantern dragon in many parts, boats, swimmers).
3. **Parts of other levels' scenes** with `Stage.s.copy_subtree(bundle, object, parent)`: the river tile and the rocking object came that way.

What lies deep under water gets its blue in the paint: `seaturtle.sunk(model, height)` mixes the water's colour in, more the deeper it is. No light or fog is needed for it.

## A dark level full of lamps

The game has one light from above for everything; a lamp in the scenery lights nothing by itself. In Lantern Festival all light is therefore painted, in five ways that belong together (`lvgen/scenery/trench.py`):

- **What shines** is drawn with the gloss `clay.GLOW` or more. It gets a second material (`own.material`: Unity's own `VertexLit`, with emission), which shows the palette's colour about as it is, almost without shade. So give a lamp two or three tones, the brightest in the middle, and dark things beside it. It also works in dishes; tickets show it with a soft light round it.
- **`night(model, lamps, at, yaw, dark)`** makes a model's colours dark and blue and paints the light of the lamps on the triangles that look towards them. `at` and `yaw` are its place in the world, height too, so a model that stands in several places is lit right in one of them only. `dark` is how light it stays without lamps, so more is lighter: 0.45, and 0.6 to 0.95 for people and whatever must be seen well. It colours whole triangles: near a lamp they must be small (0.3 to 0.5 m). The many shades fill the set's palette: `trench.few(MODELS, 256)` brings the models of a module down to 256 colours.
- **`LAMPS`**: every lamp that stands still, as (x, y, z, reach, colour, strength). `sea_floor(LAMPS)` paints their pools of light on the ground, `haze(LAMPS)` their glow into the water: a see-through disc just in front of each lamp, all of them one mesh with one picture. Without an entry a lamp looks like a sticker. `night()` and `sea_floor()` also add the light of this level's own rivers. In another level call `night()` with `rivers=0`; `sea_floor()` has more of this level in it (`STREAMS`, `VIEW`, `SEA`, where small creatures shine in the sand): make those parameters first.
- **Lamps that move** carry `lights.halo()`, a flat see-through disc. A traveller or an entry of `SWAY` may be a tuple of meshes that move as one: `("lamp fish", "halo of the lamp fish")`. A halo can lie over what stands in front of it, so only outside the kitchen.
- **`PROFILE`** in the level's module names one of the game's camera profiles (vignette and colours), such as `(C01, 4182718915228268514)`, the dark one of the space levels: the picture's edges get 63 % of their light, its corners 45 %.

A shape that wears a picture of its own (ground, haze, halo) is a `clay.Painted`: opaque pictures are lit by the game, those with an alpha channel are drawn as bright as painted (`UI/Default`).

## Traps

- **Nothing may hide a station.** Birds that fly high pass close to the camera: the parrots had to become smaller and circle over the far corner. Check the route of anything that flies.
- **Sprite floors turn magenta** on the Mac. Use a mesh with our material: `hills.yard(rows)` lays equal slabs on the layout's tiles and leaves ponds and cut-off corners open; `market.deck(w, d)` is one rectangle and would cover them.
- Water tiles must reach past the picture's edges at the far end: `frame.py` prints how far the camera sees. Water lies at the module's `WATERLINE` (-0.65 in Floating Market, -0.42 in Highland Market). A level without water keeps it at -0.6, under the ground.
- Rocking moves things about 6 cm to the side and tilts them by 2 degrees, which is 0.7 m at the ends of a train. Name the ways of long things in the module's `STEADY`: they don't rock.
- Cost: compare with a big level of the pack in the same probe run (RENDER). 628 renderers took 16 ms on the user's Mac, `mianhua_17` 21.7 ms.
- `KillPlane` makes what falls off disappear and chefs come back, with the splash of the set's first level (`onDeathEffectSO=None` in a level's `SOUND` turns it off). `build()` puts it 0.95 m under `WATERLINE`, as deep as in the pack's levels; its size must cover the visible area.

## Travel

`motion.path_clip` turns a list of points into a looping clip, `motion.controller` one controller per traveller with an offset, so that several share one route. First point = last point makes a closed round. In the scene each needs an object with an Animator, `m_CullingMode` 0. A level has one main way (`ROUTE`, `ROUND`, `ROUND_SECONDS`, `TRAFFIC`) and may have more in `SWIM`, a list of (name, points, seconds, who), such as the carp in Highland Market's ponds.

What moves on the spot (an arm that waves, kelp, a fin) or turns while it travels is a line in `SWAY`: (mesh, seconds for one round, where in the round it starts, its places and turns). `motion.swing(place, move, turn, rest, late)` makes those places for a swing to both sides. Heights in `SWAY` are the level's own, not from `WATERLINE`. The yaw may not jump by a whole turn where it can be seen. The model's origin is where it turns, so an arm starts at its shoulder. `motion.spin(place)` turns it round and round.

`None` in the list of a way's travellers leaves a gap. The places of the list, gaps too, are spread evenly over the way: its length divided by their number is the distance from one to the next (117 m and 84 places for the dragon). That makes a long animal out of single parts that follow each other, about 1.4 m from one to the next, round enough to overlap in the bends. Who comes later in the list is further ahead, so the head comes last: `[tail, ..., body, body, neck, head, None, None, ...]` (`parade._train` takes the parts head first and turns the list round). Where such a way climbs or dives, name it in the module's `LEANING`: the parts then look up and down along it, else they part like steps.

Then, with the level's module:

    <py> .claude/skills/oc2-custom-level/scripts/check_route.py highland

It moves every traveller along its whole way, at the height that the way has there, and names each thing it runs into, except painted things (flat ground, light), everything in `SWAY`, also what travels there such as the mantas, the first and last 4 m of an open way (there things may come out of a rock or sink), and the game's own props in `LIFE`: look at those in the photo. The slope of what is in `LEANING` is left out too. It takes less than a minute and found what photos had missed: five boats sailing through verandas. A wide thing that doesn't fit the channel can lie still at the side instead.

A group of people is one model: where its way turns, it swings round like a rod, and who walks last slides sideways. Keep a turn that is in the picture under 70 degrees a second.

## Camera

In the scene: height 24, z -14.15, pitch 60, field of view 40, `m_minDistance` 36. In the game it then stands at (0, 30.5, -17.9): `frame.camera(-14.15, 36)` calculates that, and `trench.EYE` holds it for `haze()`. It follows the chefs by half a metre. Tickets cover the top 17 % of the picture, the coin panel (left) and the clock (right) the bottom 13 % in the corners.

    <py> .claude/skills/oc2-custom-level/scripts/frame.py 15 9            # best camera for each distance
    <py> .claude/skills/oc2-custom-level/scripts/frame.py 15 9 36 -14.15  # Floating Market's

Take the smallest distance that says OK: farther away makes chefs small. `m_maxDistance` is one more than `m_minDistance`. The x and z range it prints is what the camera sees at the height of the kitchen's floor. Lay the ground out for that, with some metres to spare, since the camera moves. `build_market.py` holds one camera for every level of its set, right for 25 x 15 and 27 x 15 tiles: for a kitchen of another size, move those numbers into the level modules.

An open way begins and ends where nobody looks, or what travels on it comes out of something and sinks into something: in Lantern Festival the rivers spring from under rocks, the crust goes down in a whirl and the lanterns float on to the south. What goes back unseen, like smoke to its chimney, has to leave the picture first.

Where the notes exist (see SKILL.md), `.tools/level-work/scene/preview.py` draws the game camera's view without the game, and `check.py` beside it finds things that stand in each other. They were written before the folders moved: `lanterns` is now `lvgen/levels/lanternfestival.py`.

## Sound

Music, ambience, footsteps and the splash come from the template LevelInfo. When a set has several levels, all get the first one's (`SHARED` in `lvgen/info.py`), except what a level's `SOUND` names: Highland Market has its own music, ambience and sound lists.

| `TEMPLATE` | Music | Suits |
|---|---|---|
| LevelInfo_Test_1 | The Neon City | town |
| LevelInfo_Test_2 | Up & Away | sky, balloons |
| LevelInfo_Test_3 | Down The River, with a water splash | rivers |
| LevelInfo_Test_4 | Spellbound | magic school |
| LevelInfo_Test_5 | Outer Space, with a slime splash | space |

Test_1, 2 and 4 come with `disableDynamicParenting=1`: set it to 0 through `fields` if chefs must ride on something that moves. Each level of a set needs a different template.

Stations from a DLC need its sounds: a blender without the beach list in `audioDirectorySOs` (`SOUND` in the level's module) is silent, and the game reports `ArgumentOutOfRangeException` in `ClientMixingStation` each time it starts.

The user's Music Sync mod stops music from looping in every level, so silence after the track's end is not the level's fault.
