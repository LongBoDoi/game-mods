# Menu and dishes

Full notes, only on some computers (see SKILL.md): `.tools/level-work/feast/match-list.md` (what the loader and the game accept) and `custom-recipes.md` (formats, all path IDs, 2000 recipes of other sets for ideas in `cr/recipes_lines.txt`).

## A food

An ingredient's name, or `(step, food, food...)`. Steps: `pot pan fry steam bake grill mix blend plate griddle roast`; `griddle` is a flat pan on a hob and `roast` a tray in an oven (12 s each, letters `J` and `D`, which `build_deepsea.py` sets up); `grill` is a skewer on the game's own barbecue, never on a hob (the user turned that down). A cold barbecue cooks at a third of the speed (36 s instead of 12), so bellows belong beside it: each puff adds a third of the heat, and full heat is gone after 20 s.

```python
pho_bo=("pot", "Noodles", "Meat", "Onion")
banh_xeo=("pan", ("mix", "Flour", "Egg", "Prawn"))
com_tam=("plate", ("pot", "Rice"), ("pan", "Meat"), "Cucumber")
```

All of it is in the level's module (`lvgen/levels/floating.py`, `lvgen/levels/highland.py`, `lvgen/levels/trainstreet.py`, `lvgen/levels/turtleback.py`, `lvgen/levels/lanterntrench.py`, `lvgen/levels/lanternfestival.py`): `OURS` has our dishes (each name is a function in the module it calls `LOOKS`), `READY` those of the game and the pack, `INGREDIENTS` what a crate gives. Everything else follows from them: scores, what each utensil takes and how much, the half-filled plates.

## Rules the game sets (`menu.check()` tests the first three)

1. **No two dishes of the same content.** Only content and steps count, not order or name; the second one would be ordered and never shown. Compare with `READY` too.
2. A mixer and a blender give the same result, so a batter can't also be a drink, and a drink can be made in any mixing bowl that takes its parts (the game's smoothie of three bananas in the bowl for banana cakes). That is fine, a dish may have more than one place.
3. Only a mix goes on into another utensil. Boiling something and then frying it is not possible.
4. One part alone on a plate *is* that part.
   No two ingredients of a level with the same picture either: `RiceSO` and `SushiRiceSO`, or `FishSO` and `SushiFishSO` (salmon), look the same as crate, food and ticket symbol, so nobody understands why a steamer takes one and not the other.
5. Every half-filled plate needs its own look, or it shows as sludge. For a platter of the game with three parts, each pair of them must be a dish of the level too (the probe's MENU says `bad plate` if not). `unfinished()` lists ours; `looks.PIECES` needs a model for every part that can lie on a plate.
6. What a pan or a skewer holds needs a look before and after cooking: `RAW_DONE` in the level's module. The pan's floor is 0.10 above its underside and 0.35 wide each way: `inside.in_pan` puts the model there, otherwise it lies hidden under the metal. A skewer's rod runs through the food at x = 0, y = 0.05: `inside.on_skewer` makes the food thick enough to hide it. On a griddle and in a roasting tray the game lays out the raw foods side by side: `PIECES` needs a `raw(Meat)`, or a `Meat` that looks raw, for each. Every other utensil gets its models from `lvgen/dishes/inside.py`, see below.
7. A cooked part inside our dish must be our own recipe, never the game's (`BoiledRice` and others give an empty ticket tile). `Adder.recipe` does that.
8. A dish scores at most 1023. Rule used: 20 per ingredient, +20 for the first cooking or mixing, +10 for each more.
9. The same ingredient exists several times in the pack (egg, lettuce, strawberry...). Crate and recipe must name the same one; with `INGREDIENTS` they do.

**Ticket width** decides how many orders fit: 48 px x icons across + 16 x (parts + 1), at least 128, with 5 px between tickets, in 1920 px. A pot, pan or blender dish is one narrow tile; a plate has one tile per part. For 8 open orders keep the average at 235 px: many one-pot dishes, at most 4 parts on a plate.

## Recipe IDs

`own.UIDS` is the first ID of a set's recipes. Give the next set the next thousand (set `own.UIDS` in its build script, before building). Write the block down here:

| Block | Set |
|---|---|
| 770000000 | floatingmarket (all its levels, 508 used) |
| 770001000 | deepsea (473 used) |

## Path IDs

- Things of the pack are named `(bundle, path ID)`. Look them up in `Overcooked2/CustomLevels/generator/so_index.json` (every object by name; the tables in `custom-recipes.md` section 3 are a shortcut); copy them, never type them. One wrong digit gave a level with four missing corners and hidden errors.
- `bundles_for` reports IDs that don't exist, and the build stops on them. Don't silence that.
- New from another common bundle (`common04`, `commonW*`)? `COMMON` in `lvgen/info.py` must know it. `commonW*` also makes the set depend on the pack's web loader: avoid it.
- A missing game bundle in `dependencies` or a null entry in a list keeps the level from starting; the log then says `unresolved level references`.

## Models and ticket pictures

Shapes come from `lvgen/clay.py` (lathe, ball, tube, slice, leaf, `put`), parts of food from `lvgen/dishes/food.py`, dishes from `lvgen/dishes/looks.py`, `looks_highland.py`, `looks_trainstreet.py`, `looks_turtleback.py` (eyes, fins, claws, shells: dishes that look like animals), `looks_lanterntrench.py` (deep-sea animals, submarines, helmets, chimneys, which its scenery uses too) and `looks_lanternfestival.py` (dishes that look like lights, with the flames and lamps of `lvgen/scenery/lights.py`). 1 unit = 1 m, y = 0 is the plate, the dish fits in a circle of radius 0.34. The game's plate really stands 4 mm higher in the middle and its rim rises by 5 cm from a radius of 0.22 on, so what lies flat out there is hidden (a turtle's flippers, the white of an egg): a new set's build script says `bm.LAID = True`, as `build_deepsea.py` does, and every dish is laid into the plate. x is right, z is away from the chef.

A dish can look good on its ticket and poor on its plate, because the game's sun stands above and a little behind the kitchen. Faces that look to the chef are dark there (a rainbow's yellow turned olive): let them lean back 50 to 60 degrees. What leans back as a whole lifts its feet off the plate and seems to float: `_seen_lower()` in `looks_lanternfestival.py` leans it and leaves its foot flat. What is slender is tiny at the usual height of 0.355: give it up to 0.46 (`TALL`). So look at dishes on the plate too, with the probe's PLATES.

- Reuse the parts in `food.py`; most new dishes are one line of `lay(...)`, `soup(...)` or `rice_plate(...)`.
- A dish shows what is in it, so that a player can tell it from its neighbours: change broth, bowl trim and topping, not just the name. Herbs, scallions and chilli are free decoration.
- White food on a white bowl can't be seen: give it a coloured or earthen bowl.
- All models share one palette texture (only painted scenery, `clay.Painted`, wears a picture of its own, see scenery.md) and use Unity's own shaders, which every Mac and Windows player has (`own.SHADERS`): `Legacy Shaders/Diffuse` for nearly everything, `VertexLit` with emission for what shines (gloss `clay.GLOW` or more, in a dish too: Lantern Festival). They ignore vertex colours. Never use a material with a shader from the pack's bundles: it has no Mac code.
- The root's position and rotation are ignored, its scale is kept. Drinks stand in the game's own glass (`food.SHELL` draws a glass for the ticket only).
- White leaves or tips in the game mean normals of length zero where a shape narrows to a point. `Clay.add` repairs that; keep it.

**Inside the utensils** the user wants every dish to have its own model too. The loader can only do that for the pan and the skewer: in a pot, fryer basket, mixing bowl or blender the game shows a coloured liquid, in a steamer nothing. So `lvgen/dishes/inside.py` makes the models (soups without their bowl, batters, raw and fried, baked in the bowl, done on the griddle or in the tray), `build()` puts them behind the utensil's own models in the scene, and a small plugin, `FoodInside.cs`, shows the one named after what is in the utensil. `build_market.py --dll` compiles it into the set's folder, where BepInEx finds it and the installer copies it along; compile it again only after a change to the source. Each set has its own copy, and the game loads the highest version among them (of equal ones the first folder's): so raise the version in `FoodInside.cs` with every change and run `--dll` with the script of the set that needs it. The other sets can keep their older copies. A half-filled utensil still shows the liquid. The game shuts a steamer's lid and an oven's door while something cooks in them: that food is seen before and after. The plugin works for any level whose utensils carry `inside/...` models. A new dish needs nothing if it is a soup, a drink or a mix from known foods; otherwise `inside.check()` stops and says which model is missing or too wide.

To see them all at once, write `clay.picture(getattr(lv.LOOKS, name)())` for every dish into one sheet in the scratch folder and look at it. `picture()` gives 256 px with a transparent background. It draws both sides of a surface, the game only the front: `ticket()` in `build_market.py` stops at a dish that is inside out (nine of Turtleback Reef's were, and looked right on every sheet). Models in a cooker and scenery aren't checked.
