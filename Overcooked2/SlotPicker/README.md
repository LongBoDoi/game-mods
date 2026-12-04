# SlotPicker

Choose which starting spot you play from in each kitchen. The game decides who starts where once, from each player's place in the lobby; the only way to change it is to make a new lobby. With SlotPicker, a **CHOOSE YOUR SPOT** screen opens when a kitchen loads. Everyone starts on their lobby spot and can move to any other spot, so a couple who always want the left side of the kitchen get it without remaking the lobby.

## How it plays

- The screen opens in the level intro, after the loading screen and any intro cutscene, **before ChefSkills' CHOOSE YOUR SKILLS screen** and before *Ready… Go!*. The kitchen stays frozen and in view.
- A numbered marker floats over every spot, in the colour of the chef standing there with their name, or **FREE**.
- A panel along the bottom has one card per player, with a picture of their chef character: this PC's players first, then the others. A player with two chefs sees the one LEFT / RIGHT moves.
- **LEFT / RIGHT** moves your chef to the previous or next spot of the level. The chef moves in the kitchen at once. Landing on a taken spot **trades**: the other chef moves to the spot you left. A player who has confirmed can't be traded away; their spot is skipped.
- **Confirm** (the game's select button) locks your spot; **Back** unlocks it.
- **A player alone with two chefs** has one card. The game's **chef-switch** button picks which chef LEFT / RIGHT moves (it pulses over that chef). Your two chefs can trade with each other.
- **Hold Skip** (or **Esc** on the keyboard) for a second (as when skipping a cutscene) puts everyone back on their lobby spot and starts the level. Online, the host's skip does this for everyone. A guest's skip only puts *their* chefs back on their lobby spots (a spot held by a player who has confirmed stays theirs) and confirms them; their card then says **WAITING FOR THE OTHERS...**.
- **Hide** (the change-mode button, or Tab) hides the panel to look at the kitchen. The pause menu and emote wheel are blocked while the screen is open.
- The level starts when everyone has confirmed.
- **Versus:** only your own team's spots.
- **Restarting the same level** opens the screen with everyone on the spots they picked last time. A different level, or a change in who is playing, starts from the lobby spots again.
- A level with nowhere else to go (one spot per team, say) doesn't open the screen.

Your chef keeps its colour, controls and name: only where it stands changes. Its **respawn point moves with it**, so a fall brings it back to the spot you picked. Spawn points that a level moves mid-game keep working.

## Online

- **Everyone in the lobby needs SlotPicker** (with it turned on). If anyone lacks it, nobody sees the screen and everyone plays from their lobby spot.
- The host decides where everyone stands; the others' presses are requests to the host, carried in Steam lobby data (no network message of the game's own). A move shows on every screen within about half a second.

## With ChefSkills

SlotPicker works on its own, and neither mod references the other. When both are installed, the spot screen comes first, and ChefSkills (5.0.4 or newer) lists its skill cards **in spot order** (each card at the lowest spot among its chefs). SlotPicker leaves the chosen spots in the game's process under `com.manhl.overcooked2.slots` (chef entity ID → spot 1–4), the same way every mod here reads the language from TiengViet.

## Languages

English, Vietnamese, Simplified Chinese and Traditional Chinese; any other game language shows English. It follows TiengViet's **LANGUAGE / NGÔN NGỮ** choice. The Chinese is in `lang.tsv`, kept with `Overcooked2\tools\langtable.py` (`sync SlotPicker`, `export` / `import`, `check SlotPicker`).

## Settings

`BepInEx\config\com.manhl.overcooked2.slotpicker.cfg`, also in MOD Settings:

| Setting | Default | |
|---|---|---|
| General / Enabled | true | Shows the spot screen before each level. Off: the level is exactly as without the mod. Online, a PC with it off counts as not having it. |

## How it works

- **Spots** (`Spots.cs`): just before the game hands chefs to players, destroys the unused ones and renumbers the rest (`ClientKitchenLoader.AssignChefOwnershipFromNetwork`), SlotPicker records every placed chef: its spot number (1–4 in player-ID order), its team on a Versus level (from `CompetitiveKitchenLoaderManager.m_redPlayersInScene`), entity ID, pose and parent. The list is the same on every PC.
- **Moving a chef** sets its transform, `Rigidbody` and `PlayerRespawnBehaviour.m_startParent` / `m_startLocation` to the spot, and clears its velocity. A spot's respawn point is taken from the chef placed there when that chef is still in the kitchen; otherwise from the moving part of the kitchen under the spot, as the game picks it when a chef first lands. Every PC moves every chef, the same way. Online the host owns chef positions, so after each move it also pushes the new position to every PC through the game's own resync (`ServerWorldObjectSynchroniser.ResumeAllClients`, as the game's respawn does); without that, a guest kept steering its chef back to the lobby spot when the level started.
- **The screen** (`SlotScreen.cs`, `SlotView.cs`) wraps the enumerator `LevelIntroFlowroutine.Run` returns. Its postfix is `[HarmonyAfter]` ChefSkills', so it wraps ChefSkills' wrapper and runs first. It pauses the kitchen under its own pause key.
- **Online** (`SlotSync.cs`): each PC writes its seats into its lobby member data `slotpicker` = `1|round|chef.ready.want.counter;…`. The host applies the requests in order (trade, skipping confirmed players) and writes `slotpicker.state` = `1|round|phase|scene|chef:spot:state,…` (phase 0 picking, 1 go, 2 skip). Every PC follows it; the screen closes everywhere on go or skip. A new round number each time the host's screen opens keeps the last level's data from being read as this one's.

## Build

```
build.cmd           build and install into the game (close the game first)
```

`OC2_BUILD_OUT` set: build into that folder instead (Release.ps1 uses it).

## Testing online (two PCs, two Steam accounts)

Both PCs on the same SlotPicker (and ChefSkills, if used) version.

- [ ] Host and guest each see the screen on the same level; each sees the other's card and marker colour.
- [ ] The guest moves: the guest's chef moves on **both** screens within about half a second, and stays there when the level starts (no sliding back).
- [ ] The guest moves onto the host's spot while the host is choosing: they trade on both screens.
- [ ] The host confirms; the guest can't trade onto the host's spot (it is skipped).
- [ ] Both confirm: the screen closes on both, together, and the level starts with both chefs on the chosen spots.
- [ ] A chef that falls off or drowns respawns on its **chosen** spot, on both screens.
- [ ] The host holds Skip: both screens close, everyone on their lobby spots.
- [ ] The guest holds Skip: the guest's chefs go back to their lobby spots, their card shows WAITING FOR THE OTHERS..., nothing closes until the host confirms.
- [ ] Restart the level: the screen opens with the last picks on both screens.
- [ ] Turn SlotPicker off on the guest: neither PC shows the screen, everyone on their lobby spot.
- [ ] With ChefSkills: its cards are in spot order on both PCs.
- [ ] A Versus level: each player only reaches their own team's spots.
