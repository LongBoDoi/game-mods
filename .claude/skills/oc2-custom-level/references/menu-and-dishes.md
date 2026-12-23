# Menu and dishes

Full notes, only on some computers (see SKILL.md): `.tools/level-work/feast/match-list.md` (what the loader and the game accept) and `custom-recipes.md` (formats, all path IDs, 2000 recipes of other sets for ideas in `cr/recipes_lines.txt`).

## A food

An ingredient's name, or `(step, food, food...)`. Steps: `pot pan fry steam bake mix blend plate`.

```python
pho_bo=("pot", "Noodles", "Meat", "Onion")
banh_xeo=("pan", ("mix", "Flour", "Egg", "Prawn"))
com_tam=("plate", ("pot", "Rice"), ("pan", "Meat"), "Cucumber")
```

`OURS` has our dishes (each name is a function in `lvgen/looks.py`), `READY` those of the game and the pack, `INGREDIENTS` what a crate gives. Everything else follows from them: scores, what each utensil takes and how much, the half-filled plates.

## Rules the game sets (`menu.check()` tests the first three)

1. **No two dishes of the same content.** Only content and steps count, not order or name; the second one would be ordered and never shown. Compare with `READY` too.
2. A mixer and a blender give the same result, so a batter can't also be a drink.
3. Only a mix goes on into another utensil. Boiling something and then frying it is not possible.
4. One part alone on a plate *is* that part.
5. Every half-filled plate needs its own look, or it shows as sludge. `unfinished()` lists them; `looks.PIECES` needs a model for every part that can lie on a plate.
6. Pan contents need a look before and after cooking: `PAN` in the build script. The game itself knows meat, prawns, fish and mushrooms.
7. A cooked part inside our dish must be our own recipe, never the game's (`BoiledRice` and others give an empty ticket tile). `Adder.recipe` does that.
8. A dish scores at most 1023. Rule used: 20 per ingredient, +20 for the first cooking or mixing, +10 for each more.
9. The same ingredient exists several times in the pack (egg, lettuce, strawberry...). Crate and recipe must name the same one; with `INGREDIENTS` they do.

**Ticket width** decides how many orders fit: 48 px x icons across + 16 x (parts + 1), at least 128, with 5 px between tickets, in 1920 px. A pot, pan or blender dish is one narrow tile; a plate has one tile per part. For 8 open orders keep the average at 235 px: many one-pot dishes, at most 4 parts on a plate.

## Recipe IDs

`own.UIDS` is the first ID of a set's recipes. Floating Market uses 770000000-770000999. Give the next set the next thousand (set `own.UIDS` in its build script, before building) and change the range in its `verify()`. Write the block down here:

| Block | Set |
|---|---|
| 770000000 | floatingmarket |

## Path IDs

- Things of the pack are named `(bundle, path ID)`. Look them up in `Overcooked2/CustomLevels/so_index.json` (every object by name; the tables in `custom-recipes.md` section 3 are a shortcut); copy them, never type them. One wrong digit gave a level with four missing corners and hidden errors.
- `bundles_for` reports IDs that don't exist, and the build stops on them. Don't silence that.
- New from another common bundle (`common04`, `commonW*`)? `COMMON` in `lvgen/info.py` must know it. `commonW*` also makes the set depend on the pack's web loader: avoid it.
- A missing game bundle in `dependencies` or a null entry in a list keeps the level from starting; the log then says `unresolved level references`.

## Models and ticket pictures

Shapes come from `lvgen/clay.py` (lathe, ball, tube, slice, leaf, `put`), parts of food from `lvgen/food.py`, dishes from `lvgen/looks.py`. 1 unit = 1 m, y = 0 is the plate, the dish fits in a circle of radius 0.34. x is right, z is away from the chef.

- Reuse the parts in `food.py`; most new dishes are one line of `lay(...)`, `soup(...)` or `rice_plate(...)`.
- A dish shows what is in it, so that a player can tell it from its neighbours: change broth, bowl trim and topping, not just the name. Herbs, scallions and chilli are free decoration.
- White food on a white bowl can't be seen: give it a coloured or earthen bowl.
- All models share one palette texture and one material with the shader `Legacy Shaders/Diffuse`, the only one that works on both Mac and Windows. It ignores vertex colours. Never use a material with a shader from the pack's bundles: it has no Mac code.
- The root's position and rotation are ignored, its scale is kept. Drinks stand in the game's own glass (`food.SHELL` draws a glass for the ticket only).
- White leaves or tips in the game mean normals of length zero where a shape narrows to a point. `Clay.add` repairs that; keep it.

To see them all at once, write `clay.picture(getattr(looks, name)())` for every dish into one sheet in the scratch folder and look at it. `picture()` gives 256 px with a transparent background.
