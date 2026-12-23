# Scenery, movement, camera, sound

## Lively means

At least one of each: ground or water that fills the picture, things that travel, things that sway or rock, people, plants, animals, and buildings that tell the place. Put them behind the north wall and at both sides; south of the kitchen little is seen. Floating Market's lists (`SCENERY`, `ON_WATER`, `AFLOAT`, `ON_DECK`, `TRAFFIC`, `LIFE`) are the pattern.

Sources, cheapest first:
1. **The game's own props** by path ID (`LIFE`): they come with their animation. 130 measured pieces, one a line with size, cost, tags and notes, are in [props.json](props.json) (search it, don't read it whole; where the notes exist, `.tools/level-work/feast/decor_sheet_*.png` shows them): water, docks, trees, stalls, lanterns, people, birds, butterflies...
2. **Own models** in clay, as in `lvgen/market.py`: boats, sellers, houses, plants.
3. **Parts of other levels' scenes** with `Stage.s.copy_subtree(bundle, object, parent)`: the river tile and the rocking object came that way.

## Traps

- **Nothing may hide a station.** Birds that fly high pass close to the camera: the parrots had to become smaller and circle over the far corner. Check the route of anything that flies.
- **Sprite floors turn magenta** on the Mac. Use a mesh with our material.
- Water tiles must reach past the picture's edges at the far end: `frame.py` prints how far the camera sees. Water lies at y -0.65.
- Rocking moves things about 6 cm to the side.
- Cost: compare with a big level of the pack in the same probe run (RENDER). 628 renderers took 16 ms on the user's Mac, `mianhua_17` 21.7 ms.
- `KillPlane` under the kitchen makes what falls off disappear and chefs come back; its size must cover the visible area.

## Travel

`motion.path_clip` turns a list of points into a looping clip, `motion.controller` one controller per traveller with an offset, so that several share one route. First point = last point makes a closed round. In the scene each needs an object with an Animator, `m_CullingMode` 0.

Then, with the build script's name:

    <py> .claude/skills/oc2-custom-level/scripts/check_route.py build_market

It moves every traveller along the whole route and names each thing it runs into. It takes seconds and found what photos had missed: five boats sailing through verandas. A wide thing that doesn't fit the channel can lie still at the side instead.

## Camera

Height 24, pitch 60, field of view 40. It follows the chefs by half a metre. Tickets cover the top 17 % of the picture, the coin panel (left) and the clock (right) the bottom 13 % in the corners.

    <py> .claude/skills/oc2-custom-level/scripts/frame.py 15 9            # best camera for each distance
    <py> .claude/skills/oc2-custom-level/scripts/frame.py 15 9 36 -14.15  # Floating Market's

Take the smallest distance that says OK: farther away makes chefs small. `m_maxDistance` is one more than `m_minDistance`. Then lay the ground out for the x and z range it prints, with some metres to spare, since the camera moves.

## Sound

Music, ambience, footsteps and the splash come from the template LevelInfo. When a set has several levels, all get the first one's (`SHARED` in `lvgen/info.py`).

| `TEMPLATE` | Music | Suits |
|---|---|---|
| LevelInfo_Test_1 | The Neon City | town |
| LevelInfo_Test_2 | Up & Away | sky, balloons |
| LevelInfo_Test_3 | Down The River, with a water splash | rivers |
| LevelInfo_Test_4 | Spellbound | magic school |
| LevelInfo_Test_5 | Outer Space, with a slime splash | space |

Test_1, 2 and 4 come with `disableDynamicParenting=1`: set it to 0 through `fields` if chefs must ride on something that moves. Each level of a set needs a different template.

Stations from a DLC need its sounds: a blender without the beach list in `audioDirectorySOs` (`SOUNDS` in `build_market.py`) is silent, and the game reports `ArgumentOutOfRangeException` in `ClientMixingStation` each time it starts.

The user's Music Sync mod stops music from looping in every level, so silence after the track's end is not the level's fault.
