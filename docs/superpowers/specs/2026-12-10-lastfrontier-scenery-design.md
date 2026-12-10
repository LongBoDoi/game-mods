# Last Frontier: scenery beyond the map edge

Step 1 of "make Last Frontier feel like a wider world". Step 2, bigger walkable maps, is a separate design after this ships.

## Intent

Every Last Frontier scene (`s_lf_homestead`, `s_lf_greenvale`, `s_lf_meadow`, `s_lf_coast`, `s_lf_festival`) is a tile rectangle floating in black. The user wants the land to carry on past the playable edge, so each place reads as a corner of a larger frontier rather than a board on a table. It should also look right later, when maps grow and when ChefCam follows a chef to the edge.

## What the player sees today

Facts below were checked in code. Where a value comes from a bundle dump or from geometry, that is said.

- The camera clears to solid black (bundle dump). Floor art exists only inside the layout rectangle: `Ground.Build` draws from `LF|ground` and `LF|water` markers.
- Past the rectangle are an invisible wall ring one tile out and a kill plane at y −1.
- The camera is pitched 60° down with a 40° field of view (`build_frontier.py:593-603`). Its distance range is `cam=(24, 56)` in Homestead and `(24, 52)` in the other four scenes. **The sky and the horizon are never on screen.** At full zoom-out with the focus clamped, the view reaches about 32 m past the side edges, 21 m past the north edge and 10 m past the south edge. ChefCam has no clamp. It copies the main camera's distance when it starts (`ChefCam/Views.cs:123`), anywhere from 24 to 56 m. From a chef at a corner it shows about 20 m sideways and 13 m north at 24 m, and about 46 m sideways and 30 m north at 56 m. Wider screens show more to the sides.
- These margins do not depend on map size, because the camera clamp grows with the map.
- Every map is already ringed by a tree border inside the playable rectangle:
  - Greenvale, Meadow, Festival and Homestead have trees on all four sides.
  - Coast has open water on its north half and trees on its south half.
- Road signs stand one tile inside the edge, and the edge tile itself is a border tree in every scene:
  - `<` by the west edge in Greenvale, Meadow and Coast;
  - four signs by the east edge in Homestead (`>`, `»`, `ƒ`, `ġ`; rows 22–25), where only rows 22–23 are road;
  - `<` by the east edge in Festival.
- Greenvale's stream ends one tile short of the map edge at both ends (rows 2 and 23). The edge rows are trees.
- `Ground.Banks` and `Ground.Shore` draw a dirt lip and a foam line on every water side whose outside is not water, including the map boundary (the coast's sea edge).
- Art is built at runtime. `Dress.Scene` (`Art/Dress.cs:34`) destroys `LF_Art` and rebuilds the ground and props. It runs at scene start (`Game/Frontier.cs:118`) and on every rearrange (`Game/Rearrange.cs:195`).
- Meshes use vertex colours on the game's `OC2_gloss_d*` shaders. Lighting is the scene's sun, whose colour and intensity `Game/Clock.cs` drives, so anything lit darkens at night by itself.
- The shaders have no fog keywords. The main camera's far clip distance is set in the scene bundles and has not been checked. The probe's `TOP` shot raises it, which hints it may be tight; the far ring corners are about 90 m from the camera at full zoom-out.

## Goals

- Land continues on every side of every scene, out past anything the camera can show at full zoom-out, and past ChefCam's view at an edge.
- Each scene's surround matches its place:
  - **Homestead:** patchwork fields (wheat gold, green, ploughed brown) cut by hedgerows, a few lone trees, and forest closing in to the north.
  - **Greenvale:** dense pine and broadleaf forest, darker the farther out it goes. The stream continues north and south past the map, emerging from behind the border trees.
  - **Meadow:** rolling grass with flower patches and scattered single trees, thinning into forest at the far edge.
  - **Coast:** open sea wherever the map's edge is water (north, and the north half of the sides). Beach and dune grass on the south half of the sides, then land with pines behind the south border.
  - **Festival:** an open trampled field with a ring of tents, flags and parked wagons, then fields.
- The ground rises into soft low-poly hills a little way out, so the edge does not read as a flat plane.
- Roads continue. Where the map's road reaches the border, a dirt road carries on behind the border trees out to the edge of the surround. The trees stay; the road is seen beyond them.
- The coast's sea meets the map's water with no gap, no dirt lip and no foam line at the boundary. Greenvale's stream continues behind the border trees.
- No visible seam between the map's ground and the surround.
- It holds when maps grow (step 2): everything is derived from the map's bounds, nothing from fixed sizes.

## Non-goals

- Sky, skybox, sun disc or clouds: the camera never shows them.
- Walkable scenery. The invisible wall stays where it is.
- Seasonal or weather variation of the surround. A seasons feature can drive this later.
- Moving life such as birds, boats or distant animals (a later polish item).
- Changing camera zoom or framing.
- Any change to the generator, scene bundles, entity IDs or the map's own tiles.

## Anti-goals (a failure even if it technically works)

- Scenery that hides play: nothing tall on the south side (the camera's near side) that covers chefs or stations.
- A visible hitch at scene start or on every rearrange.
- A frame-rate drop in the busiest scene (Homestead with a full restaurant).
- A visible seam, colour step or gap at the map edge.
- Scenery that stays bright at night.

## Constraints

- Unity 2017.4.8f1. Meshes are capped at 60k vertices per builder (`MeshKit.MaxVertices`). 32-bit indices are available but unused.
- Only the game's own shaders, via `Art/Mats.cs`. No new assets and no asset bundles.
- Each machine builds its own art. Online, every PC must build identical scenery, so it must be seeded from the scene name and must not use `UnityEngine.Random`.
- `Core/` stays free of Unity. Scenery code lives in `Art/`.
- There is a large uncommitted rearrange change in the working tree, including `Art/Dress.cs`. Build on top of it, and keep edits to its files to the hooks named below.

## Approaches considered

1. **A ring of scenery built in code (chosen).** It is built at runtime from the map's bounds with the existing mesh kit and per-scene themes. It adapts to any map size and needs no change to the generator. Cost: about 300–400 lines of C#.
2. **Paint the surround into the layout text files.** The generator places it tile by tile. Rejected because the file size drives the camera clamp, the kill plane and Rearrange's fixed 40×28 grid, so each would need a separate "playable rectangle". Full-detail trees per tile are also too heavy, and it would mean regenerating every scene.
3. **A background colour plus a flat plane.** Rejected as the whole answer because it looks like an empty table. The clear-colour half is kept as a fallback (below).

The user picked approach 1.

## Design

### Shape

- **New file `Art/Scenery.cs`** with `Scenery.Build(List<Marker> all)`. `Dress.Scene` calls it right after `Ground.Build`.
- It builds under its own root `LF_Scenery`, not under `LF_Art`. The scenery does not depend on where stations stand, so rearranging rebuilds `LF_Art` and leaves it alone.
  - Build once per scene: if `LF_Scenery` already exists in the active scene, return.
  - The root lives in the scene, so it dies with the scene.
  - It carries `OwnedAssets` so its meshes are freed.
- **Bounds:** the union of the ground and water rectangles that `Ground.Build` already parses. Expose that parsing, or the resulting areas, from `Ground`. Do not re-parse markers in a second way.
- **Edge sampling:** what lies along the inside of the border decides what continues outside it.
  - Water within 2 tiles of the edge continues as water.
  - Dirt road within 2 tiles of the edge continues as road.
  - Anything else continues as the theme's land.
  - Sample from the parsed ground and water areas. In Homestead the road rows 22–23 give one road about 2 tiles wide; the signs on grass (rows 24–25) add nothing.
- **Coast seam:** `Ground.Banks` and `Ground.Shore` skip a water side that lies on the map boundary when the scenery continues that water, so there is no lip or foam line. This is a small change in `Ground`.
- **Theme:** chosen by scene name through a small table: `homestead`, `greenvale`, `meadow`, `coast`, `festival`. Any unknown `s_lf_*` scene gets a plain grass-and-forest default.
- **Seed:** from the scene name through `Dress`'s stable per-name hash.

### The terrain ring

- **Extent:** 40 m to the south. 55 m to the sides and north, past ChefCam at 56 m from a corner (46 m sideways, 30 m north).
- **Detail:** the outer band (past about 35 m) uses fewer, larger cells and sparser trees, to stay inside the budget.
- **Mesh:** a heightfield of about 2.5 m cells over the ring, with the map rectangle cut out.
- **Seam:** the first 2 m are flat at the map's ground height, coloured to match the map's edge tiles. Sample the ground type of the nearest edge tile. Water edges become sea or river.
- **Height:** noise-driven, rising to at most about 6 m on the south side and about 10–12 m elsewhere, from roughly 10–15 m out. Use `Ground`'s noise; make it internal.
- **Colour:** vertex colours per theme, varied with noise, and darkening toward the outer edge as a fake haze. Ground lighting with AO off, as `Ground` does.
- **Water:**
  - The coast's sea is a flat water surface on the water slot at `Ground`'s water height.
  - Greenvale's stream continues as a narrow water channel cut into the terrain, starting just outside the border.
  - Scenery water bobs through an `ArtTicker` of its own on `LF_Scenery`, because `LF_Art`'s ticker dies on every rearrange.
- **Roads:** from the edge sampling, a dirt strip as wide as the map's road runs from the border out to the ring's outer edge, straight out from the side it leaves. It is part of the terrain's colour, gently flattened.

### Things on the ring

- **Two far-tree kinds in `Props.cs`:**
  - `far_pine` and `far_tree`, about 20–60 vertices each, flat-shaded.
  - Drawn with the same slots as the existing trees.
  - Scattered by seeded jittered sampling, denser by theme and keeping off roads and water.
- **Theme props:**
  - Homestead: hedgerow strips along field edges.
  - Meadow: flower patches.
  - Coast: dune grass.
  - Festival: tents, flags and wagons.
  - Each reuses an existing prop kind where one fits. Otherwise it gets a new low-detail kind of the same size class.
- **Height limit on the south side:** within 10 m south of the map, nothing taller than about 2 m. Trees start past that.
- **Merging:** everything merges into as few renderers as the vertex cap allows: one builder per material slot, flushed at the cap. This differs from `Dress`'s 12 m chunks, which would give about 90 chunks for this area.
- **Shadows:** casting is off for the whole ring. Receiving follows `Ground`.

### Budget

- At most about 150k vertices and about 8 renderers per scene.
- Build time under 100 ms on the Mac.
- One log line per build gives the scene, vertex count, renderer count and milliseconds.

### Camera background and far clip

These are planned work: the ring cannot cover every screen shape, such as ultrawide or ChefCam's monitor mode.
- Set every world camera's clear colour to the theme's far-ground colour scaled by daylight. The existing Clock refresh writes it. ChefCam's UI cameras (the ones drawn by depth only) are skipped. ChefCam copies the colour only when it creates a view, so the colour must be written each refresh to every camera found.
- Log the main camera's far clip distance at scene start. If it is under about 110 m, raise it to 110 m in Frontier scenes.

## Verification

- **New debug commands:** `DebugApi` and the probe have no way to move the camera or read scenery numbers, so add two commands:
  - one that sets the camera to its far distance and aims it at a given map corner or edge;
  - one that reports the scenery's build count, vertex count, renderer count and build time.
- **Probe steps file:** a new `probe/steps-scenery.txt` uses those commands. It loads each scene and takes a `SHOT` at each corner and edge at far distance. It also covers night (the existing `AdvanceTo` to 23:00) and a rearrange in Homestead, after which the build count must still be 1.
- **Look at the screenshots:** no black, no seam, nothing covering play, dark at night.
- **Log checks:** the budget numbers hold in every scene.
- **Existing tests:** `tests/run.sh` still passes. No change to `Core` is expected.
- **Probes:** `probe/steps-m1.txt` still passes.

## Left to the builder

- Exact noise parameters, colours and densities within the per-scene descriptions above.
- The shape of the far-tree and theme-prop meshes.
- Whether hedges and tents are new kinds or existing ones.
- How the ring mesh is split into chunks.
- The exact probe step syntax (follow the existing steps files).

## Calls made without the user (check these)

1. The surround is the same on every visit: seeded by scene and not varied.
2. No new visible fence or hedge at the map edge. The existing tree border inside every map already marks it, and the surround carries the forest on past it.
3. Coast: the sea continues wherever the map edge is water, and land wherever it is not.
4. Festival shows tents, flags and wagons, but no crowds.
5. No camera zoom change.
6. Roads continue behind the border trees; the trees on the edge are not removed. Removing them would show a road the chefs cannot walk down, because the invisible wall stays.
7. Greenvale's stream starts just outside the border, behind the trees, leaving the one grass tile inside the map as it is.
8. The ring is 55 m on the sides and north, so it covers ChefCam at full distance on a 16:9 screen. The clear colour handles anything wider.
9. The camera background colour and far clip are planned work, not a fallback.
