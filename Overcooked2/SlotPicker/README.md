# SlotPicker

Choose which starting spot you play from in each kitchen. The game decides who starts where once, from each player's place in the lobby; the only way to change it is to make a new lobby. With SlotPicker, you pick your spot **on the kitchen itself** when it loads (**CHOOSE YOUR SPOT**). Everyone starts on their lobby spot and can move to any other spot, so a couple who always want the left side of the kitchen get it without remaking the lobby.

## How it plays

- The screen opens in the level intro, after the loading screen and any intro cutscene, **before ChefSkills' CHOOSE YOUR SKILLS screen** and before *Ready… Go!*. The kitchen stays frozen and in view.
- A numbered marker floats over every spot, in the colour of the chef standing there, with their name (or **FREE**) and what they are doing (**CHOOSING...**, **READY!**, **LOADING...**). There is no panel: the whole kitchen stays in view, with only a CHOOSE YOUR SPOT plate and ready count at the top and the controls along the bottom.
- The spot you are moving carries **your coloured arrows**. Press a direction (**LEFT / RIGHT / UP / DOWN**, stick, d-pad or keys) to move your chef to the nearest spot that way on screen; with none that way, it wraps round to the far side. The chef moves in the kitchen at once. Landing on a taken spot **trades**: the other chef moves to the spot you left. A player who has confirmed can't be traded away; their spot is skipped.
- **Confirm** (the game's select button) locks your spot; **Back** unlocks it.
- **Two players on one keyboard** (Split Pad) each use their own half: their movement keys, **pick up** to confirm, **chop** to go back (held: skip) and their emote key for bots. The bar along the bottom shows the buttons of every kind of device in use.
- Several players on one PC can place bots at the same time: the bot button never offers two of them the same spot.
- **A player alone with two chefs**: the game's **chef-switch** button picks which chef the directions move (the arrows go to that chef's spot). It switches the game's chef too, so the level starts with the chef you moved last, and a camera that follows your chef follows the one you are moving. Your two chefs can trade with each other.
- **Hold Skip** (or **Esc** on the keyboard) for a second (as when skipping a cutscene) puts everyone back on their lobby spot and starts the level. Online, the host's skip does this for everyone. A guest's skip only puts *their* chefs back on their lobby spots (a spot held by a player who has confirmed stays theirs) and confirms them; their markers then say **WAITING FOR THE OTHERS...**.
- The pause menu and emote wheel are blocked while the screen is open.
- The level starts when everyone has confirmed.
- **Versus:** only your own team's spots.
- **Restarting the same level** opens the screen with everyone on the spots they picked last time. Bots added on the screen stay too. A different level, or a change in who is playing, starts from the lobby spots again.
- A level with nowhere else to go (one spot per team, say) doesn't open the screen.

Your chef keeps its colour, controls and name: only where it stands changes. Its **respawn point moves with it**, so a fall brings it back to the spot you picked. Spawn points that a level moves mid-game keep working.

## Online

- **Everyone in the lobby needs SlotPicker 1.1.0 or newer** (with it turned on). If anyone lacks it (or has an older one), nobody sees the screen and everyone plays from their lobby spot.
- The host decides where everyone stands; the others' presses are requests to the host. They ride the game's own connection, so a move shows on every screen within one ping.

## With ChefSkills

SlotPicker works on its own, and neither mod references the other. When both are installed, the spot screen comes first, and ChefSkills (5.0.4 or newer) lists its skill cards **in spot order** (each card at the lowest spot among its chefs). SlotPicker leaves the chosen spots in the game's process under `com.manhl.overcooked2.slots` (chef entity ID → spot 1–4), the same way every mod here reads the language from TiengViet.

## With ChefBots

With ChefBots (1.1.0 or newer), the host (or a player offline) has one more control on the screen in a co-op kitchen with a free spot: the emote button, **ADD BOT (n LEFT)**. Pressing it starts placing a bot: every free spot it could go on shows a pulsing **+ BOT**, the picked one (nearest your chef first, then the directions) shows **BOT HERE?** with your arrows and the bot chef itself standing there, a line under the plate says what to do, and the legend changes to **ADD THE BOT HERE** / **CANCEL**. Confirm to put the computer chef there for this level only, Back (or the emote button again) to put none. Bots show **BOT CHEF** in their marker and are left out of the ready count. A bot added on this screen can be taken out again on it: once there is one, the control reads **ADD / REMOVE BOT (n LEFT)** (or **REMOVE BOT** when no more fit), the directions also stop on those bots, and on one the marker turns red, **REMOVE BOT?** / **CONFIRM TO REMOVE**, the legend says **REMOVE THIS BOT**, and confirming takes it out: its chef is hidden again, for the next bot. (Bots added in the lobby are removed in the lobby.) There is no reload: the bot plays one of the kitchen's placed chefs that nobody plays. (One exception, in ChefBots: a community level made for a set number of players, loaded for another number, is loaded again once everyone is ready, for the whole team with its bots; the screen then opens again with the same picks.) The game destroys those as the level loads; SlotPicker keeps them hidden until its screen is over, on every PC, then destroys the ones nobody was given. Bots are ready from the start, and players can trade spots with them. They stay when the level is restarted (ChefBots 1.2.0 or newer), on the spots they had, and can still be taken out on the screen then; they leave when you go to another level. Guests don't need ChefBots but need this SlotPicker (an older one destroys the chefs at load, so they wouldn't see the bot). SlotPicker finds ChefBots by name (`ChefBots.Team.LevelSeats`, `AddLevelBot`, `RemoveLevelBot` and `IsLevelBot`); neither mod references the other.

With ChefBots 1.2.0 or newer, the same button also has a bot play **for you** when you are busy: move onto your own spot (**BOT PLAYS FOR ME?**) and confirm. You then count as ready, your marker shows **BOT - ANY KEY TO PLAY**, and a bot plays your chef until you press any key, here or in the level. It lasts for that level: after a restart, or in the next level, this screen waits for you again. Guests get the button too (as **BOT PLAYS FOR ME**) when they and the host both have that ChefBots. The calls are `ChefBots.Takeover.CanLeave`, `IsAway` and `Leave`, also found by name.

## Languages

English, Vietnamese, Simplified Chinese and Traditional Chinese; any other game language shows English. It follows TiengViet's **LANGUAGE / NGÔN NGỮ** choice. The Chinese is in `lang.tsv`, kept with `Overcooked2\tools\langtable.py` (`sync SlotPicker`, `export` / `import`, `check SlotPicker`).

## Settings

`BepInEx\config\com.manhl.overcooked2.slotpicker.cfg`, also in MOD Settings:

| Setting | Default | |
|---|---|---|
| General / Enabled | true | Shows the spot screen before each level. Off: the level is exactly as without the mod. Online, a PC with it off counts as not having it. |

## How it works

- **Spots** (`Spots.cs`): just before the game hands chefs to players, destroys the unused ones and renumbers the rest (`ClientKitchenLoader.AssignChefOwnershipFromNetwork`), SlotPicker records every placed chef: its spot number (1–4 in player-ID order), its team on a Versus level (from `CompetitiveKitchenLoaderManager.m_redPlayersInScene`), entity ID, pose and parent. The list is the same on every PC.
- **Moving a chef** sets its transform, `Rigidbody` and `PlayerRespawnBehaviour.m_startParent` / `m_startLocation` to the spot, and clears its velocity. A spot's respawn point is taken from the chef placed there when that chef is still in the kitchen; otherwise from the moving part of the kitchen under the spot, as the game picks it when a chef first lands. Every PC moves every chef, the same way. Online the host owns chef positions, so a guest then does what the game's portals do (`Resync` in `Spots.cs`): it pauses the chef's `ClientWorldObjectSynchroniser`, asks the host, the host answers that guest alone with `ServerWorldObjectSynchroniser.ResumeClient`, and the sync resumes from the host's exact position once every answer is in. The kitchen stays frozen (up to 4 s) until that is done. Up to 1.0.3 the host pushed `ResumeAllClients` to guests that hadn't paused; that turned on the guest's position correction from an old position, which could shove a chef off its spot or out of the kitchen.
- **The screen** (`SlotScreen.cs`, `SlotView.cs`) wraps the enumerator `LevelIntroFlowroutine.Run` returns. A direction picks the nearest spot within 60° of it, by the spots' positions on screen. Its postfix is `[HarmonyAfter]` ChefSkills', so it wraps ChefSkills' wrapper and runs first. It pauses the kitchen under its own pause key.
- **Online** (`SlotSync.cs`): messages go over the game's own connection (marked `00 FF 'S' 'L' 'P'` and taken out in `OnDataEvent` before the game reads them, as EmoteSync does), repeated every second while unchanged. Each guest sends the host its seats, `2|round|chef.ready.want.counter;…`. The host applies the requests in order (trade, skipping confirmed players) and sends everyone `2|round|rev|phase|scene|chef:spot:state,…` (phase 0 picking, 1 go, 2 skip); it also keeps that in the lobby data `slotpicker.state` for a guest still loading, and the higher (round, rev) wins. Every PC follows it; the screen closes everywhere on go or skip. A new round number each time the host's screen opens keeps the last level's data from being read as this one's. Each PC's lobby member data `slotpicker` = `2|0|` says it has this version.

## Build

```
build.cmd           build and install into the game (close the game first)
```

`OC2_BUILD_OUT` set: build into that folder instead (Release.ps1 uses it).

## Testing online (two PCs, two Steam accounts)

Both PCs on the same SlotPicker (and ChefSkills, if used) version.

- [ ] Host and guest each see the screen on the same level; each sees the other's marker in their colour, with their name.
- [ ] The guest moves: the guest's chef moves on **both** screens at once (one ping), and stays there when the level starts: no sliding back, no jump off the spot. Move back and forth quickly a few times, then confirm: still on the chosen spot on both screens when the level starts.
- [ ] The guest moves onto the host's spot while the host is choosing: they trade on both screens.
- [ ] The host confirms; the guest can't trade onto the host's spot (it is skipped).
- [ ] Both confirm: the screen closes on both, together, and the level starts with both chefs on the chosen spots.
- [ ] A chef that falls off or drowns respawns on its **chosen** spot, on both screens.
- [ ] The host holds Skip: both screens close, everyone on their lobby spots.
- [ ] The guest holds Skip: the guest's chefs go back to their lobby spots, their markers show WAITING FOR THE OTHERS..., nothing closes until the host confirms.
- [ ] Restart the level: the screen opens with the last picks on both screens.
- [ ] Turn SlotPicker off on the guest: neither PC shows the screen, everyone on their lobby spot.
- [ ] With ChefSkills: its cards are in spot order on both PCs.
- [ ] A Versus level: each player only reaches their own team's spots.
