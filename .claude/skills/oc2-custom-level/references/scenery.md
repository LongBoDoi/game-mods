# Scenery, movement, camera, sound

## Lively means

At least one of each: ground or water that fills the picture, things that travel, things that sway or rock, people, plants, animals, and buildings that tell the place. Put them behind the north wall and at both sides; south of the kitchen little is seen. The lists in `lvgen/levels/floating.py` (a river), `lvgen/levels/highland.py` (land, with a road and a stream) and `lvgen/levels/trainstreet.py` (a town without water) are the pattern: `SCENERY`, `ON_WATER`, `AFLOAT`, `ON_DECK`, `TRAFFIC`, `LIFE`. In all but `ON_DECK` heights count from `WATERLINE`. `lvgen/levels/turtleback.py` is a level under water: `WATERLINE` is the sea floor, 6 m down, and `WATER = None` leaves out the surface and the rocking on it. An entry of `ON_WATER` or `AFLOAT` may end with a height of its own.

Sources, cheapest first:
1. **The game's own props** by path ID (`LIFE`): they come with their animation. 130 measured pieces, one a line with size, cost, tags and notes, are in [props.json](props.json) (search it, don't read it whole; where the notes exist, `.tools/level-work/feast/decor_sheet_*.png` shows them): water, docks, trees, stalls, lanterns, people, birds, butterflies...
2. **Own models** in clay, as in `lvgen/scenery/market.py` (boats, sellers, houses, plants), `lvgen/scenery/hills.py` (terraced fields, a road, carts, animals, villagers), `lvgen/scenery/oldquarter.py` (narrow houses with shops, a city gate, trees, cyclos and motorbikes), `lvgen/scenery/railway.py` (a train and its track, houses, guests at tables), `lvgen/scenery/citizens.py` (townspeople, sitting too), `lvgen/scenery/seaturtle.py` (a sea turtle that carries the kitchen), `lvgen/scenery/reef.py` (sand, corals, kelp, anemones), `lvgen/scenery/palace.py` (a palace of shells and its axolotls), `lvgen/scenery/wreck.py` (a galleon, an octopus, a diver, a treasure), `lvgen/scenery/swimmers.py` (whale shark, mantas, shoals, axolotls, lionfish, anglerfish, jellyfish, crabs) and `lvgen/scenery/abyss.py` (a station of domes, submarines, divers, black smokers, glowing plants, a whale's bones).
3. **Parts of other levels' scenes** with `Stage.s.copy_subtree(bundle, object, parent)`: the river tile and the rocking object came that way.

What lies deep under water gets its blue in the paint: `seaturtle.sunk(model, height)` mixes the water's colour in, more the deeper it is. No light or fog is needed for it.

## Traps

- **Nothing may hide a station.** Birds that fly high pass close to the camera: the parrots had to become smaller and circle over the far corner. Check the route of anything that flies.
- **Sprite floors turn magenta** on the Mac. Use a mesh with our material: `hills.yard(rows)` lays equal slabs on the layout's tiles and leaves ponds and cut-off corners open; `market.deck(w, d)` is one rectangle and would cover them.
- Water tiles must reach past the picture's edges at the far end: `frame.py` prints how far the camera sees. Water lies at the module's `WATERLINE` (-0.65 in Floating Market, -0.42 in Highland Market). A level without water keeps it at -0.6, under the ground.
- Rocking moves things about 6 cm to the side and tilts them by 2 degrees, which is 0.7 m at the ends of a train. Name the ways of long things in the module's `STEADY`: they don't rock.
- Cost: compare with a big level of the pack in the same probe run (RENDER). 628 renderers took 16 ms on the user's Mac, `mianhua_17` 21.7 ms.
- `KillPlane` makes what falls off disappear and chefs come back, with the splash of the set's first level (`onDeathEffectSO=None` in a level's `SOUND` turns it off). `build()` puts it 0.95 m under `WATERLINE`, as deep as in the pack's levels; its size must cover the visible area.

## Travel

`motion.path_clip` turns a list of points into a looping clip, `motion.controller` one controller per traveller with an offset, so that several share one route. First point = last point makes a closed round. In the scene each needs an object with an Animator, `m_CullingMode` 0. A level has one main way (`ROUTE`, `ROUND`, `ROUND_SECONDS`, `TRAFFIC`) and may have more in `SWIM`, a list of (name, points, seconds, who), such as the carp in Highland Market's ponds.

What moves on the spot (an arm that waves, kelp, a fin) or turns while it travels is a line in `SWAY`: (mesh, seconds for one round, where in the round it starts, its places and turns). `motion.swing(place, move, turn, rest, late)` makes those places for a swing to both sides. Heights in `SWAY` are the level's own, not from `WATERLINE`. The yaw may not jump by a whole turn where it can be seen. The model's origin is where it turns, so an arm starts at its shoulder.

Then, with the level's module:

    <py> .claude/skills/oc2-custom-level/scripts/check_route.py highland

It moves every traveller along its whole way and names each thing it runs into, except everything in `SWAY`, also what travels there such as the mantas, a way that climbs or sinks (it is compared at the height where it starts), and the game's own props in `LIFE`: look at those in the photo. It compares two layers above the way, so it also reports fish that pass under something; look at those in the photo too. It takes seconds and found what photos had missed: five boats sailing through verandas. A wide thing that doesn't fit the channel can lie still at the side instead.

A group of people is one model: where its way turns, it swings round like a rod, and who walks last slides sideways. Keep a turn that is in the picture under 70 degrees a second.

## Camera

Height 24, pitch 60, field of view 40. It follows the chefs by half a metre. Tickets cover the top 17 % of the picture, the coin panel (left) and the clock (right) the bottom 13 % in the corners.

    <py> .claude/skills/oc2-custom-level/scripts/frame.py 15 9            # best camera for each distance
    <py> .claude/skills/oc2-custom-level/scripts/frame.py 15 9 36 -14.15  # Floating Market's

Take the smallest distance that says OK: farther away makes chefs small. `m_maxDistance` is one more than `m_minDistance`. Then lay the ground out for the x and z range it prints, with some metres to spare, since the camera moves. `build_market.py` holds one camera for every level of its set, right for 25 x 15 and 27 x 15 tiles: for a kitchen of another size, move those numbers into the level modules.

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
