# SlotPicker: Design

A new mod for Overcooked! 2 (Steam Mono build, BepInEx 5 x86). It lets each player choose which starting spot (slot) they play from in a level.

> **Since 1.1.0** the bottom panel of cards is gone (players pick on the spot markers in the kitchen, with any direction), and online messages ride the game's own connection, with guests resyncing moved chefs the way the game's portals do. The host tells which PC a player is on by the game's machine number, since the game gives only a PC's first player its Steam ID. README.md describes the current behaviour; this document is the original 1.0 design.

Today the game decides who starts where once, from each player's place in the lobby. The only way to change it is to make a new lobby. With SlotPicker, a **CHOOSE YOUR SPOT** screen opens when a kitchen loads. Each player starts on their lobby spot and can move to any other spot, so a couple who always want the left side of the kitchen get it without remaking the lobby.

---

## 0. Short answer

| Question | Answer |
|---|---|
| When does the screen open? | In the level intro, after the loading screen and any intro cutscene. It comes **before ChefSkills' CHOOSE YOUR SKILLS screen** and before *Ready… Go!*. The kitchen is frozen meanwhile. |
| What does "picking a spot" change? | Your chef **moves to that spot's start point**, and **its respawn point moves too**. Your chef keeps its colour, controls and name. |
| Which spots can I pick? | Every chef spot the level has (normally 4), including the spots of chefs nobody plays. In Versus, only your own team's spots. |
| Someone is already on that spot? | **You trade**: they move to the spot you left (the user's choice, option A). They can move again before confirming. |
| When does the level start? | When every player has confirmed, or when someone holds the game's **Skip** button (everyone then stays on their lobby spot). Online, the host's skip counts for everyone. |
| Online? | Everyone in the lobby needs SlotPicker, as with ChefSkills. If anyone lacks it, nobody sees the screen and everyone plays from their lobby spot. |
| Without ChefSkills? | It works on its own. ChefSkills is never referenced. |
| With ChefSkills? | ChefSkills lists its skill cards **in spot order**. It reads the chosen spots from a shared slot of the game's process, the same way every mod reads the language from TiengViet. |
| Languages | The same languages as the rest of the collection: **English, Vietnamese, Simplified Chinese and Traditional Chinese**. Every other game language shows English, as in ChefSkills. It follows TiengViet's **LANGUAGE / NGÔN NGỮ** choice and uses the collection's shared `Lang.cs` and `lang.tsv`. (The user's choice, made after the collection narrowed its languages from all 12 the game has.) |

---

## 1. How the game decides spots today

Checked against the game's code (`Assembly-CSharp.dll`, disassembled):

1. Every kitchen scene has its chefs already placed in it, one per player number (`PlayerIDProvider` IDs One…Four). Each has a team in Versus (`PlayerIDProvider.m_teamID`).
2. While the kitchen loads, the host calls `KitchenLoaderManager.AssignChefEntities(users)` (`CampaignKitchenLoaderManager` for normal levels, `CompetitiveKitchenLoaderManager` for Versus). It sorts the placed chefs by ID and gives user *i* (lobby order) chef *i*. A player alone gets chefs One and Two and switches between them.
3. Every PC then runs `ClientKitchenLoader.AssignChefOwnershipFromNetwork`. It gives each user's chef their colour and controls. **It destroys every chef nobody plays**, and renumbers each local chef's `PlayerIDProvider` to the local player number (`OverridePlayerId`). After this step, a chef's ID no longer tells which spot it started on.
4. At game state `StartEntities`, each chef's `PlayerRespawnBehaviour` records where it stands (`m_startLocation`, local to `m_startParent`). A chef that falls off or drowns comes back there. On some levels `TriggerMoveSpawnPoints` moves these points mid-level.
5. The intro (`LevelIntroFlowroutine.Run`) runs after all that. ChefSkills already wraps it to show its screen first.

So by the time any intro screen can run, chefs already belong to players. Handing chefs to other players at that point would mean redoing step 3's network ownership, colours and input setup on every PC. **Moving the chefs instead** gives the player the same result with none of that risk.

---

## 2. Approaches considered

| | Approach | Trade-off |
|---|---|---|
| **Chosen** | **Move the chefs.** Record every spot before unused chefs are destroyed. During the intro, move each chef and its respawn point to the chosen spot. | Works at the moment the user asked for (when the level opens). Touches no ownership or input code. The chef keeps its colour; only where it stands changes. |
| Rejected | **Reorder the users** passed to `AssignChefEntities` on the host. | It gives the "true" slot (colour, chef object, team), but it runs during loading, before any screen can open. The choice would have to be made a level ahead. |
| Rejected | **Re-hand chefs during the intro.** | It has the same effect as moving chefs, but it rewrites network ownership, colours and input mid-load on every PC. It is high risk and has no visible benefit. |

**Conflict rule** (when someone already holds the spot you want), as decided by the user: **A. trade instantly**. The others considered were B (the other player must accept) and C (free spots only).

---

## 3. What the player sees

The kitchen stays visible: this screen is about places in the kitchen, so players need to see them. It uses the game's own dialog art and fonts, as ChefSkills does (code copied from ChefSkills' `GameArt.cs`, never referenced). Text sketch:

```
        ①              ②                       ← a numbered marker floats over each spot
     [Alex]          (free)                       in the kitchen, in its occupant's colour
                                ③         ④
                              [Mai]     (free)

 ┌──────────── CHOOSE YOUR SPOT ─────────────────────────────────────────┐
 │  ALEX  ◀ SPOT 1 ▶   ✔ READY      MAI  ◀ SPOT 3 ▶   choosing…          │
 │  ←/→ choose spot   ✔ confirm   ✖ change   hold SKIP: keep lobby spots  │
 └────────────────────────────────────────────────────────────────────────┘
```

- **One card per player**, this PC's players first and then the others, the way ChefSkills orders them. A card shows the name, chef colour, current spot and state (choosing, ready, or "no mod").
- **LEFT / RIGHT** moves your chef to the previous or next spot. **The chef moves in the kitchen at once**, so you see exactly where you will start. Landing on a taken spot trades it with that player, whose chef moves too.
- **Confirm** (the game's select button) locks your choice; **Back** unlocks it. A trade can't move a player who has confirmed: their spot is skipped while choosing.
- **A player alone with two chefs** gets one card with two markers. The game's chef-switch button picks which chef LEFT/RIGHT moves. Their two chefs can trade with each other.
- **Hold Skip** for a second (as when skipping a cutscene) puts everyone back on their lobby spot and closes the screen. Online, the host's skip ends it for everyone. A guest's skip is *my call*: it doesn't close anything early. It sends their seats back to their lobby spots (trading with whoever is there if that player hasn't confirmed; if they have, the guest keeps their current spot) and confirms them. Their panel then shows "waiting for the others" until the host writes *go*. No PC ever leaves the frozen intro, or writes the spots for ChefSkills, before the assignment is final.
- **Hide** (the change-mode button, as in ChefSkills) hides the panel to look at the kitchen.
- The pause menu and emote wheel are blocked while it is open, as in ChefSkills.
- If the level has only one usable spot per player (for example each Versus team has as many spots as players), **the screen doesn't open**. There is nothing to choose.

**Restarting or retrying the same level** (the user's choice): the screen opens with everyone already on the spots they picked last time, and players confirm or hold Skip to start. The last picks are kept per scene name and per chef's lobby spot, so they survive the chef entity IDs changing on reload. Online, the host keeps them and writes them as the starting assignment. **A different level** starts from the lobby spots, as requested. If the players changed in between (someone joined or left), the last picks are dropped.

---

## 4. How it works

### 4.1 Recording the spots (every PC)

A Harmony prefix on `ClientKitchenLoader.AssignChefOwnershipFromNetwork` runs before unused chefs are destroyed and chefs are renumbered. For each `PlayerIDProvider` in `s_AllProviders` it records a **spot**:

- its original ID, which gives the spot number (1…4, in ID order)
- its team, in Versus only. It comes from `CompetitiveKitchenLoaderManager.m_redPlayersInScene`, a field of the scene that every PC has. `PlayerIDProvider.AssignToTeam` runs only inside the host's `AssignChefEntities`, so the provider's team can't be trusted on guests.
- its entity ID
- its world position and rotation
- its parent transform, plus the position local to that parent (for kitchens that move)

The spot list is the same on every PC, because the scene is the same.

### 4.2 Who starts where

A **seat** is one chef a player plays; a solo player has two seats. At the start, each seat is on the spot of the chef it was given, which is the lobby spot. The **assignment** maps each seat (chef entity ID) to a spot number. It is a permutation: no two seats share a spot.

- **Offline** (one PC, any number of local players), the screen edits the assignment directly.
- **Online**, the host owns the assignment. It uses Steam lobby data, as ChefSkills' `SkillSync` does: it needs no network message of its own and nothing the game reads.
  - Each PC writes into **its own lobby member data** `slotpicker` = `1|round|ready…|requests`. A request is "seat E wants spot S, request #n", one per local seat, with a counter so a repeat press counts again.
  - The host applies requests in the order it reads them (trade rule A, skipping confirmed seats). It writes the result into **lobby data** `slotpicker.state` = `1|round|phase|E:S,E:S,…` (phase: picking / go / skip). Only the lobby owner can write lobby data, and the host is the owner.
  - Each PC moves the chefs whenever `slotpicker.state` changes. So everyone sees the same kitchen, with up to about half a second of Steam lag.
  - A round number is written each time the host's screen opens, as in ChefSkills, so data left over from the last level is never read as this level's.
  - The screen closes on every PC when the host writes phase *go* (everyone ready) or *skip*. The final assignment is the one in that write.
  - **Missing mod:** a lobby member who has written no `slotpicker` value for this round counts as not having the mod. The host then writes *skip* and everyone stays on their lobby spot. As in ChefSkills, the check runs before the screen opens and again while it is open.

### 4.3 Moving a chef (every PC, same data, same result)

For each seat whose spot changed:

- Set the chef's transform and `Rigidbody` position and rotation to the spot's recorded pose. If the spot had a parent, compute the pose from the parent's current transform.
- Set its `PlayerRespawnBehaviour.m_startParent` / `m_startLocation` to the spot's parent and local position, so the chef respawns at its new spot.
- Clear any movement the chef still has (velocity).

Every PC moves every chef, local and remote. The owner's position sync then agrees with what the others already show, and nothing slides across the kitchen. The host owns chef positions (guests steer their chefs toward the last position the host sent, and a chef standing still sends none), so after each move the host calls the chef's `ServerWorldObjectSynchroniser.ResumeAllClients(true)`, the same resync the game's respawn uses. Without it, guests' chefs slid back to their lobby spots when the level started (fixed in 1.0.1).

`TriggerMoveSpawnPoints` (spawn points that move mid-level) keeps working, because it moves whatever respawn point each chef has.

### 4.4 Order of the two screens

Both mods wrap the enumerator returned by `LevelIntroFlowroutine.Run` in a Harmony postfix. SlotPicker's postfix is marked `[HarmonyAfter("com.manhl.overcooked2.chefskills")]`, so it wraps ChefSkills' wrapper and its screen runs **first**. Without ChefSkills nothing changes: it wraps the game's own enumerator. The kitchen pause uses its own key, so the two pauses don't interfere.

### 4.5 Telling ChefSkills (no reference either way)

When its screen closes, SlotPicker writes the final assignment into the process-wide slot `com.manhl.overcooked2.slots`, as a `Dictionary<uint, int>` from chef entity ID to spot number (1…4). TiengViet passes the language between mods the same way. It clears the slot when the intro starts, and writes it again when its screen closes. A restart therefore never leaves the previous load's chef IDs behind.

ChefSkills reads it when it builds its cards. When the slot is there, it sorts its cards by spot number: local and remote together, each card at the lowest spot among its chefs. When the slot is empty (no SlotPicker), it keeps today's order. That is the only ChefSkills change, a few lines in `SkillSelectScreen.Cards`. It also needs a version bump, but no protocol change: every PC sorts the same way locally.

### 4.6 Languages

- **Languages:** English, Vietnamese, Simplified Chinese (`zh-CN`) and Traditional Chinese (`zh-TW`), the collection's set. Any other game language shows English.
- **`SlotPicker/src/Lang.cs`:** a fresh copy of `ChefSkills/src/Lang.cs` (codes `en, zh-CN, zh-TW, vi`) with only the namespace changed. Copy it when building starts, not before, since it has changed several times.
- **How texts are written:**
  - every visible text: `Lang.T("English", "Tiếng Việt")`
  - sentences with changing parts: `Lang.F` (never pieces glued together)
  - setting names and descriptions with `{0}`: `Lang.Setting`
  - English kept in a data table: `Lang.En("...")`
- **`SlotPicker/lang.tsv`:** holds the two Chinese columns. Never edit it by hand; the shared table tool does all of it:
  - create or update it: `python3 -I Overcooked2/tools/langtable.py sync SlotPicker`
  - translate: `langtable.py export SlotPicker zh-CN f.tsv`, then `import SlotPicker zh-CN f.tsv`, and the same pair for `zh-TW`
  - done when: `langtable.py check SlotPicker` reports everything translated
- **Build:** `build.cmd` embeds the table with `/resource:"%~dp0lang.tsv",SlotPicker.lang.tsv`.
- **New ChefSkills text:** if the ChefSkills change adds any (it shouldn't, since it only reorders cards), run `sync ChefSkills` too and translate the new rows the same way.
- Text that one PC shows about another PC's player (for example "Mai is choosing…") is built on the PC that shows it, so it is always in that viewer's language.
- Its MOD Settings entries (section names and setting names) get rows in `TiengViet/mods.tsv`, as the other mods' do. The descriptions follow TiengViet's reword hook through `Lang.cs`.

### 4.7 Settings (BepInEx config, `com.manhl.overcooked2.slotpicker.cfg`)

| Setting | Default | Meaning |
|---|---|---|
| General / Enabled | true | Shows the spot screen before each level. |

Kept to one setting on purpose. Online, the screen only opens when every PC has it enabled: a PC with it off writes nothing, which counts as "no mod".

---

## 5. Files

| File | What |
|---|---|
| `SlotPicker/src/Plugin.cs` | BepInEx plugin `com.manhl.overcooked2.slotpicker`, "Slot Picker" 1.0.0. It applies the patches and turns itself off if a core patch doesn't fit. |
| `SlotPicker/src/Spots.cs` | Records spots (4.1) and moves chefs (4.3). |
| `SlotPicker/src/SlotSync.cs` | Lobby data for online play (4.2). |
| `SlotPicker/src/SlotScreen.cs` | The intro wrapper, input and flow (section 3). It also holds the pause and emote blocks. |
| `SlotPicker/src/SlotView.cs` | The panel and the floating spot markers, built from the game's art. |
| `SlotPicker/src/GameArt.cs`, `PlayerNames.cs`, `Lang.cs` | Copied from ChefSkills, namespace changed. |
| `SlotPicker/lang.tsv` | The other languages. |
| `SlotPicker/build.cmd`, `SlotPicker.csproj`, `README.md` | Build and docs, as for the other mods. |
| `ChefSkills/src/SkillSelectScreen.cs` | Card order by spot (4.5). The other session's ChefSkills language refactor is finished (2026-12-02), so this can go ahead. Build on what's on disk. |
| `installer/Install.ps1`, `Release.ps1`, `ModUpdater/src/Catalog.cs`, `TiengViet/mods.tsv`, `README.md` (collection and repo) | List the new mod, as for the other mods. These files hold another session's uncommitted work, so SlotPicker only adds its own lines there. Nothing is committed unless the user asks, and a commit stages only SlotPicker's hunks (*my call*). |

---

## 6. Testing

What can be tested on this Mac (one PC; the game is installed with BepInEx):

- [ ] It builds with `mcs` against the game's DLLs, as the other mods do.
- [ ] Offline, one player: the screen opens before ChefSkills' screen; both chefs can change spots; respawn after a fall lands on the new spot.
- [ ] Offline, a probe plugin adds local players (2–4): trades, confirm and unlock, skip, and the ChefSkills card order.
- [ ] Without ChefSkills installed: the screen still opens and the level starts normally.
- [ ] With SlotPicker turned off: the level is exactly as before.
- [ ] Each language: switch TiengViet's row to English, Tiếng Việt, and the game to Simplified and Traditional Chinese; screenshot the screen in each. A fifth game language (for example French) shows English.
- [ ] A moving kitchen (for example a truck level) and a Versus level.

**Online play can't be tested here** (it needs two PCs on two Steam accounts). The lobby-data code mirrors ChefSkills' `SkillSync`, which is known to work. The user tests it with two PCs, using a checklist in the README.

---

## 7. Left to the builder

- Exact sizes, positions and colours of the panel and markers, matched to ChefSkills' look.
- How a marker is drawn over a spot: a screen-space label projected from the spot's world position each frame is enough.
- What happens to the screen if the level is torn down while it is open (quit to menu, disconnect): stop counting it as open within a second, as ChefSkills does.
