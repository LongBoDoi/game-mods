# UI Fixes

Repairs to how Overcooked! 2 draws its own UI in a kitchen, one source file per repair. They work in every
kitchen, the game's own and DIY ones, as soon as the mod is installed, and each has a switch. The mod changes only
what you see, so nobody else in the room needs it.

## What is in a pot stays on that pot

The game draws the ingredients of a pot, pan, steamer, mixer or plate at a fixed distance above it and its
cooking bar at a fixed distance below, always in the same size. That fits the game's own small kitchens. In a
big one, a tile is hardly larger than one of those icons, so they cover the crate behind the pot, the bar
lies on the next pot, and in a column of full pots nobody can tell which icon belongs to which.

With UI Fixes, everything about a utensil stays **on its own tile**, in a size that fits that tile:

| Sign | Where it is now |
|---|---|
| Ingredients in a pot, pan, steamer, blender, mixer... | on the utensil, standing on its cooking bar. The icons of two pots side by side never touch |
| Ingredients of a plate, a glass or chopped food | on its tile, from the front edge up |
| Cooking and mixing bar | at the utensil's foot |
| Tick and burn warning | on the utensil, over its icons |

The ingredients fill the tile, so they are as big as they can be there: one icon alone, two side by side, three as a
pyramid, more in rows of two and three. In the biggest kitchens a single icon still has the game's own size, and up to
four are about as big as the pictures on the crates. The signs are never bigger than the game's own, so small kitchens
keep nearly the same sizes, and never smaller than 40% of them.

The **+** signs are fewer, too: an empty utensil shows none, and one that takes more food shows a single **+**
after what is in it. The game shows one on every empty utensil and one for each free place.

Bars for chopping, washing and fire are still the game's.

## The orders, the coins and the clock hide nothing

The HUD lies over the kitchen. In 55 of the game's own 144 kitchens, and in about two of three DIY ones, it hides at
least a fifth of some crate, counter or cooker, at least at times.

With UI Fixes the HUD stays where it is, and the kitchen moves out from under it. While a level opens, the mod works
out where the camera has to be so that every station is in the part of the picture that the HUD leaves free, and the
camera glides there before **Go!**

- Where nothing is hidden, nothing changes.
- Mostly the camera moves by less than a tile and stays as close as it was. It goes further away only where the
  kitchen doesn't fit otherwise: by 1% on average and 11% at most in the game's own kitchens, by 2% and 30% in DIY
  ones.
- It still follows the chefs a little, as far as that hides nothing, and no chef leaves the picture because of it.
- Stations that move count where they come to rest. The first time one stops under the HUD, the camera makes room
  for it and keeps that room from then on, so the picture doesn't sway with every cart. Outside the bounds the game
  sets for a level, such as in a mine's tunnels or under water, they don't count. Nor do stations that the picture
  leaves out even without the mod.

What counts: the orders, the coins, the clock, and in Horde mode the health, the money and the wave. For the orders
there is room for a row of five, as large as the level's recipes make them, and for more once a row gets wider.
Messages that come and go, such as **+20**, **Ready** and tutorials, don't.

At the highest tip, the game burns a fire two tiles high over the coins. It is half as big now and stays at its coin.

Left alone are DIY levels with a camera for each chef: those cameras go along with the
chefs, so what is under the HUD comes out as they walk.

## Settings

`BepInEx\config\com.manhl.overcooked2.uifixes.cfg`, also in MOD Settings. Both work straight away, in the middle of a
level too:

| Setting | Default | What it does |
|---|---|---|
| General / UtensilIcons (Ingredients stay on their pot) | on | The first repair. Off: the game's own icons, **+** signs and cooking bars |
| General / ClearHud (HUD hides no stations) | on | The second repair. Off: the game's own camera, and its fire at full size |

## Languages

English, Vietnamese, Simplified Chinese and Traditional Chinese; any other game language shows English. It follows
TiengViet's **LANGUAGE / NGÔN NGỮ** choice. The Chinese is in `lang.tsv`, kept with `Overcooked2\tools\langtable.py`
(`sync UIFixes`, `check UIFixes`).

## Other mods

- **ChefSkills**: a skill bar that is **ON SCREEN** counts as HUD, so no station stands under it either. Kitchens that
  reach down to it are shown a little smaller for it (by 2% on average in the game's own kitchens, 4% in DIY ones).
  Set the bar to **OVER HEAD** or **HIDDEN** to get that room back.
- **OC2HudCustomization** (third party): with its default settings the two don't meet. Its size and position
  settings for the ingredients are added to the places above; its icons-per-row setting has no effect. Orders, coins
  and clock count where that mod puts them, unless that is the middle of the picture, where no kitchen can make room.

## Build

`build.cmd` builds it and copies it into the game (game closed). Release.ps1 collects it through
`OC2_BUILD_OUT`. On the Mac, `build.sh [out.dll]` only builds.

## Test

`probe/check.sh` (Mac) needs no running game and takes a second. For kitchens from huge to small it checks that
one to six icons stay on their tile, off the cooking bar and off the next utensil's icons, and are never bigger
than the game's own or too small to read (up to four: about as big as a crate's picture). For 400 made-up kitchens it checks that the HUD hides no station from any
place where the camera may be, and that the camera stays where it was if nothing was hidden. It also checks the size
of an order against sizes measured in the game.

By hand: in a kitchen with pots in a column (Highland Market has three on the left), fill them all. Every crate
stays visible, and each pot shows its own three icons with its bar under them. Then play 4-5 of the story: without
this mod the front corners of its belts lie under the coins and the clock from the start, with it they are in sight.
