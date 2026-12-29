# Chef Skills: new actives

A design for 11 new active specials, so that every group has a fair share of them. Nothing here is implemented yet. The design started from the ChefSkills 5.0.3 working tree (with the uncommitted changes of 2026-12-03). It follows [BALANCE_PROPOSAL.md](BALANCE_PROPOSAL.md) and [PASSIVE_LEVELS_PROPOSAL.md](PASSIVE_LEVELS_PROPOSAL.md) section 6.

How it was made: one designer per group proposed several candidates. An adversarial critic then tried to break each one: tier, caps, Battery, pairs, solo, versus, and whether it can be built at all. The critic kept the best. A final judge checked the whole set across groups. Every game type, method and field named below was checked with `monodis` against the Mac game's `Assembly-CSharp.dll`, and every mod line number against the current files. None of it has been built or played. As in the balance proposal, every number is a starting point for playtesting, not a final value.

## 0. Short answer

| # | Active | Group | Cooldown | What it does | Tier |
|---|---|---|---|---|---|
| 113 | **SWEEP** | Carrying | 15 s | Holding a plate, pot or bowl: up to 3 ingredients on counters within 2.5 m that it can take jump into it | B |
| 114 | **SIMMER** | Cooking | 30 s | Pots and pans cooking within 3.5 m of you can't go past done for the next 10 s | B |
| 115 | **SWEET TALK** | Orders | 30 s | The order closest to running out (under 40% of its time) gets back 20% of its time, once per order | B |
| 116 | **SKIP THE LINE** | Orders | 30 s | For 12 s, your next dish handed in out of order keeps the tip streak (one per kitchen) | B |
| 117 | **HELPING HAND** | Team | 18 s | The teammate you choose: their next chop or wash finishes at once (once per 18 s each) | B |
| 118 | **AIR MAIL** | Team | 15 s | Send what you hold into a chosen teammate's empty hands, up to 8 m, even through walls | B |
| 119 | **ESCORT** | Team | 25 s | For 12 s the teammate you choose can't be knocked back or slip, and a fall puts them back | C (B on hazard levels) |
| 120 | **FOCUS** | Buffs | 25 s | For 6 s, you chop and wash twice as fast (needs a board or sink near you) | B |
| 121 | **BULLSEYE** | Buffs | 25 s | For 10 s, food you throw toward a pot, pan or bowl that can take it (8 m) flies into it | B |
| 122 | **SAFETY ROPE** | Hazards | 35 s | For 12 s, you and teammates who fall into a pit or water are put back (one per kitchen) | C (B on pit/water levels) |
| 123 | **BELT RUSH** | Hazards | 30 s | Conveyor belts within 8 m of you run three times as fast for 8 s (one per kitchen) | C (B- on belt levels) |

Actives per group, before and after:

| Group | Before | Added | After |
|---|---|---|---|
| Movement | 6 | 0 | 6 |
| Carrying and throwing | 3 | 1 | 4 |
| Prep stations | 4 | 0 | 4 |
| Cooking and fire | 3 | 1 | 4 |
| Orders and score | 2 | 2 | 4 |
| Team support | 1 | 3 | 4 |
| Temporary buffs | 2 | 2 | 4 |
| Level hazards and vehicles | 0 | 2 | 2 |
| Versus | 4 | 0 | 4 |
| **Total** | **25** | **11** | **36** |

Hazards stays at 2. That group only has 2 passives, and its actives can only be level-specific (C tier, as the balance proposal allows for hazard picks).

## 1. Rules every new active follows

- **Tier B on its own levels, no S and no F.** The benchmarks are Telekinesis (~7.7 s saved per minute), Power Chop (~10 s/min), Overclock, Frenzy and Rally Cry (~+3% score) after the 4.3.0 pass. Level-specific picks (Escort, Safety Rope, Belt Rush) may be C: strong on their level type, refused or idle elsewhere.
- **No new default second pick.** Each one refuses, or does nothing, outside its job: no board or sink, no pots, no belts, nothing cooking, no order in a hurry, empty hands. The only one that works for any role, Helping Hand, gets a longer cooldown and a limit per target (section 2.5).
- **Every cooldown is 10 s or more**, so Battery charges normally and refunds at most 6.5 s (0.65 × min(taxed cooldown, 10 s)). With two actives each cooldown is ×1.25, as today.
- **Staggered copies are closed.** Anything that would become permanent if 3-4 chefs each took it is one per kitchen (Skip the Line, Safety Rope, Belt Rush), or limited per target (Helping Hand) or per order (Sweet Talk). This is the same fix Rally Cry got.
- **The caps stay untouched.** No new score or tip factor (S5), no skill-level bonus (S3), no run speed (S4). Simmer only *lowers* cooking speed, after the ×4 cook cap (S6).
- **The host decides.** Every `Execute` runs on the host. The one change that touches chopping and washing (Focus) goes through `Skills.Multiplier`, which every machine already runs.
- **Reuse before new code.** No new Harmony target anywhere. Three new network topics (Sweet Talk, Skip the Line, and Zen's existing topic reused by Helping Hand). Escort, Safety Rope and Helping Hand reuse Bodyguard's buff, the fall catch and Zen's charge.

## 2. The actives

Each one is listed with its player text (for the `SPECIAL_SKILLS.md` table), how it works, why the numbers are what they are, and what to watch.

### 2.1 SWEEP (113, carrying)

SWEEP replaces DROP-OFF, the first carrying pick, which wasn't practical in real play: you had to stop and aim, and it saved about 2 s per use. SWEEP is one press with no aiming, and it saves several pick-ups at once in something every round has: putting the parts of a dish together.

**Player text:** Hold a plate, pot, pan or mixing bowl and press: up to 3 ingredients lying on counters, boards or the floor within 2.5 m of you that it can take jump into it, nearest first, as if you had put each one in by hand. It takes only what the plate or pot would take anyway (chopped food for a salad, the parts of a burger, rice and fish for sushi...). Never from a crate, from another chef's hands, from inside another pot or plate, or through a wall. In versus, not food a rival chef is nearer to than you.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 15 s | - | no | - | no |

**Catalog line:** "Food on counters within 2.5 m that the plate, pot or bowl you hold can take jumps into it (up to 3)"

**Refusals:** RESPAWNING, HANDS BUSY, HOLD A PLATE, POT OR BOWL (hands empty, or what you hold takes no ingredients), NOTHING TO SWEEP (nothing within 2.5 m that it can take).

**How it works** (`Carrying.cs`, about 70 lines, no new patch, no new topic). It reuses Strong Arm's fake hands (`TossCarrier`, `Carrying.cs:1167`), which already pass an item into a station's placement handler as if a chef put it there:
- Host `Execute`, with Telekinesis's guards first (no `ServerCarrier`, `m_bRespawning`, `Busy`).
- `held = carrier.InspectCarriedItem()`. It must have a `ServerIngredientContainer`, and `into = PlayerControlsHelper.GetControllingPlacementHandler_Server(held)` must not be null. Otherwise: HOLD A PLATE, POT OR BOWL.
- Candidates come from `Physics.OverlapSphere(origin, 2.9 m)` through `PickupObjectOf` / `PickupItemOf` (as `FindPull` does). Keep an item only if:
  - it is an ingredient (`IngredientPropertiesComponent`, no `ServerIngredientContainer`, no `ServerPlate`);
  - it is within 2.5 m flat, and `Warp.SolidRay` to it is clear;
  - its pickup handler (`GetControllingPickupHandler_Server`) is a counter, board or loose item, never a crate (`ServerPickupItemSpawner`, `ServerBackpackDispenser`) or a plate stack;
  - it isn't raw meat for a Vegetarian, or (in versus) nearer a rival chef.
- Nearest first, at most 3. For each item:
  1. **Check without moving it:** `into.CanHandlePlacement(new TossCarrier(item, chef), FlatForward(chef.forward), new PlacementContext(PlacementContext.Source.Player))`. Skip it if false. This asks the held container itself, so it only takes what the game would take: the plate's `ServerPreparationContainer.CanAddOrderContents`, or the pot's or bowl's `ServerPlacementContainer.CanCombine`.
  2. **Lift it:** `pickup.HandlePickup(hands, dir)` with an empty `TossCarrier`. `ServerAttachStation.HandlePickup` hands over to the item's own `ServerCarryableItem.HandlePickup`, which only does `Detach()` and `carrier.CarryItem(item)`, so the fake hands are accepted.
  3. **Put it in**, with `LevelState.CurrentPlacer = chef`: `into.HandlePlacement(hands, dir, ctx)`. A plate adds the contents and calls `DestroyCarriedItem()`; a pot or bowl transfers through the ingredient's `IContainerTransferBehaviour`.
  4. Then `PlacementPatch.Credit(chef, item, held)` (it also credits the cooking specials), so pot ownership (Sizzle Master, Cold Hands, the COOKING skill) is the sweeper's. FX: `BeamAll` from the item to the chef.
  5. **If it wasn't taken** (`hands.InspectCarriedItem() == item`): put it back on the station it came from through that station's placement handler. If even that refuses, leave it as a loose item where it was. Never leave it in the fake hands.
- Count 0: NOTHING TO SWEEP. Otherwise `TextAll` "SWEEP ×N" over the chef.
- Re-check `CanHandlePlacement` before each item, because a pot fills up as it goes.
- The game replicates the container's contents and the destroyed items, so clients need nothing.

**Balance:** without it, each part of a dish costs a pick-up, a turn or step, and a put-down, often with the plate put down and picked up again around them. That is ~1-1.5 s per item. One sweep of 2-3 items saves ~3 s, and the 3-item cap holds the best case to ~4 s.
- On assembly levels (burgers, burritos, salads, sushi, pots filled from boards) a plater uses it ~2.5 times a minute: ~7.5 s/min alone and ~6.5 s/min paired (18.75 s taxed). That is level with Telekinesis (~7.7) and under Power Chop (~10).
- It refuses unless you hold a container with fitting food around you, so washers and pure choppers gain nothing. On one-ingredient soups, filled straight from the board, it saves ~1 s.

The cap of 3 is the main guard. With 4-5 items per sweep, a 4-part burrito would be ~5 s per use and ~15 s/min (A tier).

Expected tier: B (B+ for the plater on assembly-heavy levels, C+ on soup levels).

**Interactions:**
- **Caps:** none touched. Food goes in as a hand placement, so the ×4 cook cap and pot ownership work as usual.
- **Pairs:**
  - + Plate Conjurer: conjure a plate, then sweep a dish onto it. Two presses on two cooldowns (30 + 15 s): good, not broken.
  - + Power Chop or Helping Hand: finish the chopping, then sweep it: fine.
  - + Bullseye: both fill pots, from different places (throws vs counters around you): fine.
  - + Pocket or Pack Mule: no interaction (stashes are not swept).
- **Passives:** Prep Cook and Bulk Buyer spares, and Catcher's Mitt misses that hop onto counters, can all be swept: small, fine synergy.
- **Battery:** charges it as normal; refund at most 6.5 s.
- **Solo:** shared cooldown; your other chef's food on the counters counts.
- **Versus:** the rival-nearer guard.
- **Lone Wolf:** not relevant.
- **Quirks:** no clashes; it is not a throw (Weak Arm), a catch (Butterfingers) or a dash (Clumsy).
- **Makes nothing obsolete:** Waiter carries two finished dishes, Long Arms reaches always, Telekinesis pulls into empty hands from 6 m.

**Watch:**
- **The main code risk:** pots and bowls take an item through fake hands. `ServerPlacementContainer.CanHandlePlacement` has one branch only for a player carrier (`isinst ServerPlayerAttachmentCarrier`). Plates don't care what kind of carrier it is. Strong Arm proves the fake hands only for containers landing on stations, not ingredients going into a pot. If pots or bowls refuse in testing: ship SWEEP for plates only, then fix the pots.
- A teammate's food on a shared counter can be swept onto your plate. That is the same as picking it up by hand, but faster. If it annoys players, skip items a teammate put down in the last 2 s.
- If more than 40% of chefs take it (it can become the 2-player plater's default second pick): 20 s.

### 2.2 SIMMER (114, cooking)

**Player text:** Every pot and pan within 3.5 m of you that has food in it, has started cooking and isn't flashing yet is held for the next 10 s. One still cooking cooks on normally up to done, then waits there instead of over-doing; one already done waits where it is. The 10 s count from when you use it, not from when the pot is done, so use it on pots close to done. Pots already flashing or burnt are left alone (that is RESCUE's job), as are pots already waiting under COLD HANDS. Pots picked up keep their hold until it runs out; pots put on the heat afterwards are not covered.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 30 s | 10 s | no | - | no |

**Catalog line:** "Pots and pans cooking within 3.5 m of you can't go past done for the next 10 s (not ones already flashing)"

**Refusal:** NOTHING COOKING TO HOLD NEAR YOU (no active `ServerCookingHandler` within 3.5 m with contents and 0 < progress ≤ 1.3 × `AccessCookingTime`, that isn't under a Cold Hands hold or a longer hold).

**How it works** (`Cooking.cs`, about 55 lines). It reuses Rescue's hold (`Hold` / `s_holds`, `Cooking.cs:91-99`):
- For each `ServerCookingHandler.GetCookingHandlers()` handler in range that qualifies, set `s_holds[id] = new Hold { Until = Now + 10, By = Special.Simmer }` and call `SpecialFx.MarkAll(pot, Simmer, 10f, null)`.
- Leave `Chef = 0`, so `NoteHandled` (`:329`, which only drops Cold Hands holds) keeps the hold when the pot is picked up.
- `AdjustCook`, `Cap`, `CookActive`, `ExpireHolds` and `Clear` already handle any `Hold`.
- One-line change at `Cooking.cs:422`: show the COOL label only for Cold Hands holds.
- Host only; clients follow the game's cooking sync. No patch, no topic.

**Balance:** it gives each pot in reach max(0, 10 − time to done) seconds of grace. A typical cast covers ~1.5 nearly-done pots, ~10 pot-seconds. That prevents ~0.25 burns per use (a burn costs 25-40 s), plus 2-3 s of slack: ~20 labour-seconds per minute alone, ~16 paired, on the same scale where Power Chop is ~18. It is worth nothing to a non-cook. Holds never stack: one hold per pot, and the later end wins. So two Simmer chefs, or Simmer + Rescue, only extend it. The strongest pair is Overclock + Simmer: the 3× pot is done in ~3.3 s and held until 10 s, which is the same kind of pair as the already-accepted Overclock + Rescue. Expected tier: B (B+ for a dedicated cook beside Overclock or Sizzle Master).

**Watch:** Rescue's pick rate as Overclock's partner. If it drops, buff Rescue (25 s) rather than nerfing Simmer. The "0.25 burns per use" figure is a guess. A pot emptied and refilled within 10 s keeps its hold, the same as Rescue today.

### 2.3 SWEET TALK (115, orders)

**Player text:** The order on your team's bar with the least time left, if it has under 40% of its time left, gets back 20% of its full time (never above 60%). Each order can be sweet-talked only once (by anyone on the team), and decoys are skipped.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 30 s | - | no | - | no |

**Catalog line:** "The order closest to running out (under 40% of its time left) gets back 20% of its time (once per order)"

**Refusals:** NOT READY YET (no server order controller yet), NO ORDERS, NO ORDER IN A HURRY.

**How it works** (`Orders.cs`, about 75 lines):
- Register: `RegisterActive(Special.SweetTalk, new ActiveHandler { Execute = ExecuteSweetTalk })` and `SpecialNet.Register(TopicSweetTalk = (ushort)((int)Special.SweetTalk * 10 + 1), OnSweetTalk)`.
- Host `Execute`: `FindFlowsSoon` if needed. Then team = `TeamOf(chef)`, orders = `ServerOrders(ServerController(team))`.
- It picks the order with the lowest `Remaining` that passes all of: 0 < `Remaining` < 0.4 × `Lifetime`, `!IsDecoy`, and not in the new per-team `HashSet<uint>[2] s_sweetTalked`.
  - That set is cleared in `Reset`, like `s_secondChanceOrders`.
- Then `o.Remaining = Mathf.Min(0.6f * o.Lifetime, o.Remaining + 0.2f * o.Lifetime)` and the id goes into the set.
- `SendToAll { Topic, A = team, I = id & 0xFF, B = Remaining / Lifetime }` and `TextAllAt(PassPoint(team), "SWEET TALK: +N s")`.
- `OnSweetTalk` runs on every machine. On the host it runs through `SendToAll`'s local dispatch. It finds the widget with `BountyWidget(team, I)` and calls `RecipeWidgetUIController.SetTimePropRemaining(B)`.
- No patch, no buff.

**Balance:** with orders lasting ~80 s, that is +16 s per use every 30 s (37.5 s taxed). The critic's first version (under 50%, no ceiling) let one holder bump nearly every order once it passed half its life (~1.5-2 a minute). That made it an active-slot copy of Maitre D' (+25% on every order, a whole level-3 passive budget) plus a steady tip pump. With under 40% and a 60% ceiling, only orders that are really late qualify (~1-1.5 a minute). The tip moves up at most one bracket, on an order that was already slipping.
- For a struggling team: ~0.3 expiries prevented per use, ~+25-40 points a minute.
- For a clean team: ~+1-2%, and it is mostly idle.
- Extra holders add little, because each order can only be helped once.

Expected tier: B (B+ for struggling or 1-2 player teams, B- for expert teams).

**Interactions:** with Maitre D' and Fortune Teller it adds, never multiplies. Against Clutch it works the other way (it lifts the order out of its last 20%). With Time Out it is allowed (62.5 + 37.5 s taxed, bounded).

**Watch:** order lifetimes come from the level assets and were not measured; +20% is relative, so it scales. A lost packet only mis-draws a client's bar, because the host decides expiry. If more than 40% of chefs take it: +15%.

### 2.4 SKIP THE LINE (116, orders)

**Player text:** For 12 s, the next dish you hand in that isn't the first order on the bar still counts as in order: the team's tip streak keeps going (and grows) instead of dropping back to x1. One dish per use; the ring ends when it is used. Playing alone, either of your chefs' hand-ins count. Decoys and conveyor hand-ins don't count. One per kitchen; using it puts the whole team on cooldown.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 30 s | 12 s | **yes** | KitchenActive | no |

**Catalog line:** "For 12 s, your next dish handed in out of order still keeps the tip streak (whole team: one per kitchen)"

**Refusals:** NOT READY YET (no server flow or monitor), NO STREAK TO KEEP (the team monitor's `Score.TotalCombo` is 0).

**How it works** (`Orders.cs`, about 60 lines):
- Catalog: `A(..., 30f, group: KitchenActive, teamWide: true)`.
- Register `RegisterActive(Special.SkipTheLine, new ActiveHandler { Execute = ExecuteSkip, Duration = 12f })` and topic `SkipTheLine * 10 + 1` → `OnSkipUsed`.
- Add `SkipTheLine` to `AnyDeliverySpecial()`, so `OrdersDeliveredPatch` sets `CtxActive` / `CtxPlacer`.
- Widen the existing `OrdersSuccessPatch` prefix on `ServerKitchenFlowControllerBase.OnSuccessfulDelivery` to take `ref bool _wasCombo, OrderID _orderID, ServerPlateStation _plateStation`. It sets `_wasCombo = true` when all of these hold:
  - `CtxActive` is set, `!_wasCombo`, the placer is known and the plate station is not null;
  - the placer (or a chef of the same player) has `RunningUntil(SkipTheLine) > Now`;
  - the team's `TotalCombo > 0`;
  - the order isn't a decoy.
- It then sends `{TopicSkip, Chef = holder.Id}` and shows the pass text.
- `OnSkipUsed` (every machine) sets `holder.TimingOf(SkipTheLine).ActiveUntil = Now`.
- The game's own method then grows the streak and sends `wasCombo` to the clients. No new Harmony target.

**Balance:** a streak broken at x4 costs about 9 tip brackets over the next dishes; at x2 about 2. One save per use is a realistic +15-35 points a minute, +2-5% of a 4-player score (Rally Cry ~+3%). The critic proposed it without the one-per-kitchen rule. Then 2-3 runners with staggered copies save 4-6 out-of-order hand-ins a minute. Together with Combo Keeper (which covers misses), that brings back "the streak never breaks", the degenerate combo BALANCE_PROPOSAL section 6 closed. One per kitchen caps it at one save per 30 s per team, at zero extra code. Expected tier: B (B+ in a coordinated 4-player kitchen with a runner, C+ in solo).

**Watch:** how often teams hand in out of order is the unknown for playtests. Conveyor-fed passes have no placer, and the player text says so.

### 2.5 HELPING HAND (117, team)

**Player text:** Hold to choose a teammate (a tap takes the one you face, else the nearest), at any distance. Their next chop stroke finishes the item on the board, or their next moment of washing finishes the plate, as a Zen charge does. The charge waits until they use it. A chef can be helped at most once every 18 s, by anyone. Never on yourself. Refused if they already hold a charge (a Zen charge counts) or are a Lone Wolf.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 18 s | - | no | - | yes |

**Catalog line:** "The teammate you choose: their next chop or wash finishes the item or plate at once (once per 18 s each)"

**Refusals:** NO TEAMMATE, LONE WOLF IGNORES IT, ALREADY CHARGED, HELPED TOO RECENTLY.

**How it works** (`Stations.cs`, about 35 lines). It reuses Zen's charge (`Mine.ZenCharged`, `SetZen`, `TopicZen`):
- `Execute` (host):
  - `mate = PickTeammate(..., m => m.Chef != null && !m.Has(LoneWolf))`, using the predicate overload of section 4.
  - If `Of(mate).ZenCharged`: ALREADY CHARGED.
  - If `Now < mate.Get(HelpedKey, -100f) + 18f`: HELPED TOO RECENTLY.
  - Else `mate.Set(HelpedKey, Now)` and `SetZen(mate, true)` (`:1079`, which sends `TopicZen`), then `BeamAll` and `TextAll`.
- `Targets = MateTargets`.
- Changes to the Zen paths in `Stations.cs`:
  1. At `:354-368`, add `bool helped = AnyHas(HelpingHand)`. Use `zen || helped` for the board/sink scan gate and the `SinkTick` gate; leave `ZenTick` on `zen` only.
  2. At `:749` and `:1134`, drop `&& chef.Has(Special.Zen)`, so any charge is used up.
  3. The chip (`:384`), the ring (`:403`) and the finish FX (`:753-756`, `:1140-1144`) show Zen or Helping Hand, depending on `chef.Has(Zen)`.
- The charge is used up on the host, which clients already follow for Zen.

**Balance:** one use finishes one item (~2.5-3.5 s of chopping) or one plate (~3 s), at no cost to the caster's time: ~3 s per 22.5 s taxed, ~8 s/min, low-to-mid B. The critic's version was 15 s with no limit per target. Then 3 holders in 4-player feeding one chopper (~12 charges a minute against ~8-10 items a minute) would take chopping out of the level, the same staggered-copies problem Rally Cry had. The **18 s limit per target** caps any one chef at 3.3 instant finishes a minute, however many holders there are. The cooldown also goes from 15 to 18 s: it never goes to waste and works for any role, so at 15 s it risked becoming everyone's second pick next to Pocket. Expected tier: B.

**Interactions:** in solo it may charge your own other chef (the charge waits until you switch to it). A Zen chef can't be charged twice. A Tunnel Vision target can only use it at their locked station. Hex and Sleepy swallow strokes before the charge is used.

**Watch:** if more than 40% of chefs pick it: 20 s.

### 2.6 AIR MAIL (118, team)

**Player text:** Hold to choose a teammate within 8 m (a tap takes the one you face, else the nearest who can take it): what you hold (an ingredient, plate, dish, pot or pan) flies into their empty hands, even through walls. Only what is in your hands, not a Pocket, Pack Mule or Waiter stash. Refused if your hands are empty or busy, if no teammate within 8 m has free hands, if they are a Lone Wolf, and raw meat to a Vegetarian. Not with Telekinesis.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 15 s | - | no | **Reach** (new, 9) | yes |

**Catalog line:** "Send what you hold into the empty hands of the teammate you choose, up to 8 m away, even through walls"

**Refusals:** HANDS EMPTY, HANDS BUSY, NO TEAMMATE, TOO FAR, TEAMMATE'S HANDS FULL, TEAMMATE BUSY, TEAMMATE CAN'T TAKE IT NOW, LONE WOLF IGNORES IT, CAN'T SEND THAT.

**How it works** (`Carrying.cs` next to Hand-Off, about 40 lines):
- Host `Execute`: `mine = ServerCarrier(state)` (`:137`), then HANDS EMPTY / HANDS BUSY (`Busy`, `:179`).
- `mate = PickTeammate(state, RequestPosition, RequestForward, CanTake, out refusal)`, with `CanTake` =
  - not a Lone Wolf;
  - `!Busy(m)`;
  - `ServerCarrier(m) != null` and its `InspectCarriedItem() == null`;
  - Rigidbody not kinematic;
  - flat distance ≤ 8 m + 1.2 m of slack.
- Don't reuse `CanBeMoved`: its `controls.enabled` check would refuse a parked solo chef. With an aimed choice, report the first check that fails.
- `Transfer(mine, ServerCarrier(mate), mate)` (`:1234`, which already includes the Vegetarian check). If it returns false: CAN'T SEND THAT.
- FX as in `OnHandOffRequest` (`:1313-1315`) with `Special.AirMail`. `Targets = MateTargets` filtered to 8 m.
- The game replicates the carry. No patch, no topic.

**Balance:** it replaces one handover: put down, the teammate walks 2-4 m and picks up. That is ~2-3 s, or 3-5 s for a pot or dish that can't be thrown without Strong Arm. ~2.5-3 s per 15 s is ~8-9 s/min, the same rate as Telekinesis. The 8 m cap keeps split-kitchen levels from S. Telekinesis + Air Mail would be a 14 m relay through walls that you can run without moving (pull from across the kitchen, send on): ~18 s/min, A tier. So both go in the new **Reach** group. Expected tier: B (A- on split kitchens within 8 m, C+ on open ones).

**Interactions:** Weak Arm doesn't stop the sender (as with Hand-Off). Butterfingers doesn't stop the receiver (it isn't a catch). In solo, sending to your own parked chef is allowed. It makes nothing obsolete: Hand-Off (unlimited at 3 m), Strong Arm (unlimited 8 m tosses, line of sight), Homing Throw and Assembly Line keep their jobs.

### 2.7 ESCORT (119, team)

**Player text:** Hold to choose a teammate (a tap takes the one you face, else the nearest), at any distance. For 12 s they can't be knocked back or slip (puddles and ice too, as with Bodyguard), and if they fall into a pit or water they are put back on their last safe spot (as with Lifeguard, at any distance from you, and without using their own Safety Net). Never on yourself, not a Lone Wolf.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 25 s | 12 s | no | - | yes |

**Catalog line:** "For 12 s the teammate you choose can't be knocked back or slip, and a fall puts them back"

**Refusals:** NO TEAMMATE, LONE WOLF IGNORES IT.

The team critic called it GUARDIAN. It was renamed because Bodyguard, Lifeguard and Guardian would be three "-guard" names in one group.

**How it works** (`TeamBuffs.cs` `Execute`, plus the shared fall-catch change in section 4, about 35 lines):
- Host: `mate = PickTeammate(..., m => m.Chef != null && !m.Has(LoneWolf))`.
- `BroadcastBuff(mate, GuardedBuff (7501), 12, 1, state)`. This is Bodyguard's own buff, so knocks and slips are blocked on every machine by `TeamBuffsImpactPatch`, the friction patch and `TeamBuffsSlipPatch`.
- `BroadcastBuff(mate, EscortBuff = 11901, 12, 1, state)` for falls only. Then `BeamAll` and `TextAll`.
- `Targets = MateTargets`. Falls are caught in `TryCatchFall` (section 4).

**Balance:** uptime on one chef is 12/25 = 48% (38% taxed). A fall costs ~5 s of respawn plus the held item (3-10 s). On pit, raft, ice and moving-platform levels a chef crossing over falls or is knocked off ~once a minute. Timed to the crossings, Escort stops about 1 in 2: ~4-7 s/min, about Rally Cry's value in 2-player. On plain kitchens it is close to idle. Expected tier: C (B on pit, water, ice and moving-platform levels).

**Overlap with SAFETY ROPE:** both catch falls for 12 s. They are kept as a single-target / whole-team pair, the way Safety Net (self) and Lifeguard (teammates) already live side by side:
- Escort adds knock and slip immunity, works at any distance, and is not one per kitchen.
- Rope covers everyone including the caster, catches falls only, and is one per kitchen.

Overlapping windows never catch twice: one catch per fall, Rope checked first. Staggered Escorts on one runner can give permanent cover. Bodyguard + Lifeguard already give that within 6-7 m, so it is accepted.

**Interactions:** a Glass Cannon target still cracks on a blocked knock. Adrenaline doesn't fire on a blocked knock. A Fragile target skips the +5 s on a caught fall, as Lifeguard already allows. Medic never triggers on a caught fall. In versus it counters a rival's Shove and Grease Trail for 12 s, but not Sneeze Bomb or Pickpocket.

**Watch:** Bodyguard's "guarding N" chip will count escorted teammates (cosmetic). If it is never picked even on raft and ice levels, try a 15 s duration before anything else.

### 2.8 FOCUS (120, buffs)

**Player text:** For 6 s, your chopping and washing go twice as fast, on top of CHOPPING and WASHING (a sink you share with a teammate goes at your average). Needs a board or sink within 2.5 m.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 25 s | 6 s | no | - | no |

**Catalog line:** "For 6 s, you chop and wash twice as fast (needs a board or sink near you)"

**Refusals:** RESPAWNING, NO BOARD OR SINK NEAR (no `ServerWorkstation` or `ServerWashingStation` within 2.5 m).

**How it works** (`TeamBuffs.cs` next to Frenzy, about 35 lines):
- `Execute` (host) checks the two refusals.
- `OnActivated` (every machine) calls `SpecialRuntime.AddBuffLocal(state, BuffId.WorkSpeed, 6f, 1f, state)`, the same pattern as `FrenzyActivated`.
- Framework: `BuffId.WorkSpeed = 7` (free today), and `SpecialRuntime.WorkFactor(GameObject chef) = InLevel ? 1 + BuffStrength(StateOf(chef), WorkSpeed) : 1`.
- `Skills.Multiplier` (`Skills.cs:397-401`) multiplies by `WorkFactor` for `Skill.Chopping` and `Skill.Washing` only.
- That one hook reaches `ChopPatch`, `ClientChopPatch`, `SkipChop`, `WashPatch`, `ClientWashPatch` and Lucky Charm's wash bonus on every machine. Raw strokes (Echo Knife, Dash-Chop, Multitask, Power Chop) skip it through `LevelState.RawStrokes`.
- Chip and ring in `DrawAuras` / `UpdateHud`, before Frenzy's early return. No patch, no topic.

**Balance:** the saving is (2 − 1) × 6 s × how busy the station is: ~5.7 s on a loaded sink, ~4.2 s on a timed board. That is 0.17-0.23 s per second of cooldown alone (~10-14 s/min) and 0.13-0.18 paired. Power Chop is 0.15-0.25, Wash Burst 0.19-0.30 and Telekinesis 0.15-0.2, so it is at par. The worst stack (Chopping +3 and Frenzy, clamped to ×1.6, × Focus 2 × Lucky Charm 1.25) is 4× for 6 s every 37.5 s. Per use, that is less than one Power Chop on a long item. It is a station multiplier like Lucky Charm and Echo Knife, not a level bonus, so the +2/+3 clamp is untouched. Expected tier: B (B+ as a chop or wash chef's second active).

**Interactions:** Germaphobe keeps the chopping half (like Frenzy). A Multitask sink left alone gets ×2 for the rest of the window (accepted).

**Watch:** the buff starts on each machine when the Activated message arrives, so a remote bar can be a stroke off at the edges. The host decides and the bar snaps, the same as with Frenzy.

### 2.9 BULLSEYE (121, buffs)

**Player text:** For 10 s, an ingredient you throw toward a pot, pan or mixing bowl that can take it (within 30° of your aim, 8 m, scaled by THROWING: 6.8 m at -1, 11.6 m at +3) flies into it, and you count as having filled it. A throw at a teammate with Homing Throw still goes to them. In versus, not into a pot a rival chef is nearer to than you. Not with Weak Arm.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 25 s | 10 s | no | - (clashes with Weak Arm) | no |

**Catalog line:** "For 10 s, food you throw toward a pot, pan or bowl that can take it (8 m) flies into it"

**Refusals:** RESPAWNING, NO POTS HERE (the host's cached `ServerIngredientCatcher` list is empty).

**How it works** (`Throwing.cs`, about 65 lines):
- `OnActivated` (every machine): `AddBuffLocal(state, BullseyeBuff = 12101, 10f, 1f, state)`.
- Host cache of `ServerIngredientCatcher` (`FindObjectsOfType`, refreshed at most every 2 s, cleared at level start and end).
- In `Launched` (`Throwing.cs:586-674`), after the Homing / Strong Arm teammate block: when `target == null && throwable != null && HasBuff(state, BullseyeBuff)`, choose a catcher.
  - It must be within the 30° `HomingArc` and 8 m × `ThrowReach(state)`, smallest angle first.
  - `catcher.CanHandleCatch(item.RequestInterface<ICatchable>(), dirXZ)` must be true.
  - In versus, no rival chef may be flat-nearer to it than the thrower.
- Then `velocity = AimAt(origin, velocity, pot + up × 0.3, lob)`.
- `Flight` gets a `public Component Pot`, and `Steer` tracks it (`UpdateFlights` steers when `Target != null || Pot != null`; drop `Pot` when it is destroyed). Leave Pot flights out of the Catcher's Mitt pit rule (`:743`).
- The catch itself is the game's trigger catch, and `CatchFillPatch` credits the thrower. No patch, no topic.

**Balance:** 3-4 throws per window. Each one replaces a 2-3 s walk to the pot or a 3-5 s recovery from a missed throw: ~4-5 s per use, ~10-12 s/min alone, 0.13-0.16 s per second of cooldown paired. That is B on pot, pan and bowl levels, and it refuses elsewhere. With Pocket: a 3-ingredient pot filled from range in ~2 s, once per 31.25 s (bounded). The thrower counts as the filler, so COOKING, Sizzle Master and the ×4 pot cap apply as for a fill by hand. Expected tier: B.

**Interactions:** Homing Throw wins when a teammate is in the cone. Lob's steep arc is used. Strong Arm tosses (`throwable == null`) are left out. Assembly Line's aim path comes first. Catcher's Mitt applies only to misses. The versus guard stops reliable wrong-ingredient sabotage of a rival's pot (throwing by hand can still try).

**Watch:** playtest that `AimAt` and Lob arcs from 8 m land inside the catch trigger of a pot on a cooker and of a pot on a counter. A teammate in the way may catch it the vanilla way (acceptable).

### 2.10 SAFETY ROPE (122, hazards)

**Player text:** For 12 s, you and every teammate who falls into a pit or water is flown back to the last firm spot they stood on, still holding what they held. A caught fall is not a respawn, so it doesn't trigger Glass Cannon, Adrenaline, Medic, Sticky Fingers or Quick Respawn. It is checked before Escort and your own Safety Net, so a fall during the rope doesn't use up the net. It doesn't catch a second fall within 2 s of a catch, the same as Safety Net. Car hits and other non-fall respawns aren't caught. Lone Wolves are caught only by their own rope. Only your own team in versus. Not with Fragile. One per kitchen; using it puts the whole team on cooldown.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 35 s | 12 s | **yes** | KitchenActive | no |

**Catalog line:** "For 12 s, you and teammates who fall into a pit or water are put back where you stepped off (whole team)"

**Refusals:** none. Every level has a fall-death plane, so it can't tell flat levels apart. Its text names pits and water.

**How it works** (`Teleport.cs`, about 50 lines):
- `RegisterActive(Special.SafetyRope, new ActiveHandler { Execute = s => true, OnActivated = RopeActivated, Duration = 12f })`.
- `RopeActivated` (every machine) copies `RallyActivated` (`TeamBuffs.cs:297`): `AddBuffLocal(state, RopeBuff = 12201, 12f, 1f, state)`, and the same for each teammate with `mate.Chef != null && TeamBuffs.Affects(state, mate)`. Local FX only.
- The catch is the shared `TryCatchFall` change in section 4. Catalog: `A(..., 35f, group: KitchenActive, teamWide: true)`.
- The Fragile clash row becomes `{ Fragile, SafetyNet, SafetyRope }`.

**Balance:** a fall costs ~10 s (respawn 3-5 s, walking back 2-4 s, fetching again). Pit, raft and platform levels see ~1.5-2 falls a minute in 4-player and ~0.8-1 in 2-player. Uptime is 12/35 = 34% (27% taxed). Pressed before risky crossings it catches ~40% of falls: ~7 s/min in 4-player, ~3.5 s/min in 2-player. That is ~70-75% of Rally Cry (~9.6 s/min in 4-player) on its own levels, plus the unpriced value of taking risky shortcuts. One per kitchen rules out staggered copies. Expected tier: C (B- to B on pit, water and raft levels, idle elsewhere).

**Watch:** only the host's copy of the buff decides catches.

### 2.11 BELT RUSH (123, hazards)

**Player text:** Every conveyor belt within 8 m of you runs three times as fast for 8 s. Items put on it in that time, or reaching its next tile, arrive sooner. A hop already under way finishes at the old speed. A second Belt Rush on a rushed belt only makes it last longer, never faster. It works on any belt near you, a rival's too in versus. One per kitchen; using it puts the whole team on cooldown.

| Cooldown | Duration | One per kitchen | Group | Aim |
|---|---|---|---|---|
| 30 s | 8 s | **yes** | KitchenActive | no |

**Catalog line:** "Conveyor belts within 8 m of you run three times as fast for 8 s (whole team: one per kitchen)"

**Refusal:** NO BELTS NEAR.

**How it works** (a small new section in `Teleport.cs`, host only, about 45 lines):
- Cache `FindObjectsOfType<ConveyorStation>()` per level and collect the ones within 8 m (flat) of `RequestPosition`. If there are none, refuse.
- For each belt not yet in `s_rushed` (`Dictionary<ConveyorStation, Rush { Original, Until }>`): store `Original = m_conveySpeed` and set `m_conveySpeed = Original * 3`.
- Always set `Until = Now + 8`, so overlaps extend the rush and never make it ×9. Then `SpecialFx.MarkAll(station.gameObject, BeltRush, 8f, null)`.
- Tick (host) restores expired or destroyed entries. Clear it on `LevelStarted` and `LevelEnded`.
- No Harmony patch. `ServerConveyorStation.GetConveySpeed` is a 12-byte getter that reads the public field `ConveyorStation.m_conveySpeed`, and Mono may inline it. Writing the field reaches every reader on the server. Clients follow the host's `ConveyorStationMessage.m_arriveTime`.

**Balance:** ×3 removes 2/3 of the ride time. With ~1 item every 3 s on a ~4 s belt, the 8 s window speeds up ~3 items by ~2.7 s each: ~8 s of latency, about half of it a chef waiting. That is ~4 s of chef time per use, ~8 s/min (6.4 taxed), B- on belt levels. One per kitchen caps team uptime at 27%. Without it, four staggered holders keep belts at ×3 all the time (A on belt-centred levels). Expected tier: C (B- on conveyor levels, refused elsewhere). No existing special touches belts (Conveyor Rider is about walkways), so nothing is duplicated.

**Watch:**
- How many kitchens use `ServerConveyorStation` was not counted.
- Belts ending in a pit or bin also dump items 3× as fast (the player's choice).
- If the host leaves mid-rush, the field isn't restored, but the scene is torn down anyway.
- Check on a client that items arrive in step: they should, since clients follow the host's arrive time.

## 3. Pair rules and clashes

| Rule | Members | Why |
|---|---|---|
| **New group Reach = 9** (max 1 per chef) | Telekinesis, Air Mail | Together they make a 14 m relay you can run without moving, through walls (~18 s/min, A). Telekinesis's `A()` gets `group: Reach`. `Fits` (`Catalog.cs:700`) already refuses two specials in the same non-zero group. Sweep stays out: it only reaches 2.5 m and only into the container you hold |
| **KitchenActive** (existing) grows | Reroll, Time Out, Rally Cry, **Skip the Line, Safety Rope, Belt Rush** | One per kitchen, team cooldown through `ShareCooldown`. A chef can still hold only one of the six. 2-player teams get at most two kitchen actives, which is the intended choice |
| **Weak Arm** clash row (`Catalog.cs:132`) | append **Bullseye** | It is a throwing active; same reason as Strong Arm |
| **Fragile** clash row (`Catalog.cs:137`) | becomes `{ Fragile, SafetyNet, SafetyRope }` | Buying back the drawback with your own pick, as with Safety Net |
| Host-side limit (not a picker rule) | Helping Hand | A chef can receive a charge at most once per 18 s (`ChefState.Get/Set(HelpedKey)`) |

Left out on purpose:
- An Escort / Safety Rope clash: redundant on one chef, not broken.
- Bullseye in Reach: it is a bounded 10 s window on a 25 s cooldown.
- Sweet Talk in KitchenActive: once per order already limits staggered copies.

Pairs checked and fine:
- **Overclock + Simmer**: the same kind as the accepted Overclock + Rescue.
- **Focus + Frenzy**: 2.48× chopping for 6 s, then the crash; the same kind as the accepted Overclock + Frenzy.
- **Time Out + Sweet Talk**: bounded.
- **Focus + Power Chop**: ~+35% board output, under Echo Knife's +60%.
- **Pocket or Pack Mule + Bullseye**: 3 or 2 items per window, bounded.
- **Plate Conjurer + Sweep**: a plated dish from nothing in two presses, on two cooldowns (30 + 15 s), bounded by the 3-item cap.
- **Sweep + Bullseye**: both fill pots, Sweep from the counters around you and Bullseye from throws; separate cooldowns.

None of the new actives stacks a shared number with another.

`SPECIAL_SKILLS.md`'s "only one of each" list gets: **reach** (Telekinesis, Air Mail). The one-per-kitchen list gets Skip the Line, Safety Rope and Belt Rush.

## 4. Shared code changes

1. **Enum** (`Catalog.cs`): append `Sweep = 113, Simmer = 114, SweetTalk = 115, SkipTheLine = 116, HelpingHand = 117, AirMail = 118, Escort = 119, Focus = 120, Bullseye = 121, SafetyRope = 122, BeltRush = 123`. Never reuse 25, 35 or 91-93: an old saved last pick of a retired number would silently turn into a new active. Buff ids follow `special × 100 + n`: Escort 11901, Bullseye 12101, Safety Rope 12201. Escort also uses Bodyguard's 7501.
2. **Category for ids above 112.** Today `CategoryOf` (`Catalog.cs:749-758`, `CategoryLast`), `SpecialFx.ColourOf` (`SpecialFx.cs:88-101`), the icon script's `GROUPS` (`Art/make_icons.py:26-28`) and `SkillPicker.FirstOf`'s `n <= 112` loop (`SkillPicker.cs:1279`) all work from number ranges. So ids from 113 up would show as grey quirks.
   - Add a small override checked first: Sweep → 1 (carrying), Simmer → 3 (cooking), SweetTalk and SkipTheLine → 4 (orders), HelpingHand, AirMail and Escort → 5 (team), Focus and Bullseye → 6 (buffs), SafetyRope and BeltRush → 7 (hazards).
   - Make `ColourOf` index a colour array by `CategoryOf`, so there is only one map.
   - Loop `FirstOf` to the highest enum value.
   - Give `make_icons.py` the same override for its preview colours.
3. **Picker order:** the picker lists specials in registration order (`Ordered.Add`) and starts a section whenever the category changes. So write each new `A()` inside its group's block in the static constructor, not at the end.
4. **Versions:** `SkillSync.Version` "12" → "13" (`SkillSync.cs:89`) and `SpecialNet.Protocol` 5 → 6 (`SpecialNet.cs:74`), as S10 requires for any new special. An older build would otherwise drop the new picks from a loadout and desync.
5. **`TeleportSpecials.PickTeammate`** (`Teleport.cs:1517`): add an overload that takes a `Predicate<ChefState>`. Swap and Summon keep `CanBeMoved`; Helping Hand, Escort and Air Mail pass their own. Make `MateTargets` (`:1488`) internal. Three new actives share it.
6. **`TryCatchFall`** (`Teleport.cs:1774-1832`), one change for both new fall catchers:
   - Check in order:
     - `rope = HasBuff(chef, RopeBuff)`;
     - `escort = !rope && HasBuff(chef, EscortBuff)`;
     - `net = !rope && !escort && Safety Net ready`.
   - The Lone Wolf / Lifeguard branch runs only when none of these is set.
   - Beam from the buff's source while it is still in the level, else from the fall point; a missing source never fails the catch.
   - Set `NetReadyKey` only in the net branch. The flight and FX use whichever special caught the fall.
   - Keep the 2 s no-repeat rule.
7. **Fall gates** (`Teleport.cs`): `SafetyNetPatch` (`:2285`) **and the safe-point sampling gate (`:1050-1052`)** must also pass `AnyHas(Special.SafetyRope) || AnyHas(Special.Escort)`. Without the sampling gate, a kitchen with no Safety Net, Lifeguard or Quick Respawn never samples safe points. `SafeSpot` (`:1729`) then returns false, and every catch silently fails. The team critic missed this; the judge caught it.
8. **`BuffId.WorkSpeed = 7`** and `SpecialRuntime.WorkFactor(GameObject)`. `Skills.Multiplier` (`Skills.cs:397-401`) multiplies Chopping and Washing by it (Focus).
9. **Zen paths** in `Stations.cs` for Helping Hand (section 2.5).
10. **`Orders.cs`:**
    - Widen `OrdersSuccessPatch`'s prefix parameters (`ref bool _wasCombo, OrderID, ServerPlateStation`).
    - Add `SkipTheLine` to `AnyDeliverySpecial()`.
    - Add a per-team `HashSet<uint>[2] s_sweetTalked`, cleared in `Reset`.
    - Add two topics.
11. **`Cooking.cs:422`:** the hold label shows COOL only for Cold Hands holds (Simmer reuses `s_holds`).
12. **Icons:** draw functions for cells 113-123 in the `Art/icons_*.py` files, then rebuild `SpecialIcons.png`. The 16 × 8 sheet already has those cells; `IconOf` returns null for an empty cell, so a missing icon shows letters, not a crash.

## 5. What the critics and the judge changed, and why

| Change | From | To | Why |
|---|---|---|---|
| Enum numbers | the hazards critic reused 91 and 92 | all 11 appended at 113-123 | A saved pick of a retired number is dropped on read today; reusing it would turn an old pick into a new active |
| Carrying pick | DROP-OFF (put what you hold on a station up to 6 m away, 10 s) | **SWEEP** | Not practical in real play: you had to stop and aim, and it saved ~2 s per use. Sweep is one press with no aiming, and it saves several pick-ups at once while putting a dish together |
| Reach group | the carrying critic grouped Telekinesis + Drop-Off only | Telekinesis, Air Mail | Telekinesis + Air Mail is a 14 m relay through walls you can run without moving |
| GUARDIAN | name | **ESCORT** | Bodyguard / Lifeguard / Guardian: three "-guard" names in one group |
| Escort and Safety Rope fall catch | not covered | sampling gate added, one catch path with a fixed order | Without it the catch silently fails in most kitchens, and two windows could double-catch or spend Safety Net |
| Helping Hand | 15 s, no limit per target | **18 s**, and a chef can receive a charge once per 18 s | 3 holders feeding one chopper would take chopping out of the level; never wasted, so at 15 s it risked being everyone's second pick |
| Skip the Line | any chef | **one per kitchen** | Staggered copies + Combo Keeper bring back the never-breaking streak |
| Sweet Talk | under 50%, no ceiling | **under 40%, never above 60%** | Otherwise an active-slot copy of Maitre D' plus a tip pump |
| Bullseye | no versus rule | not into a pot a rival is nearer to | Reliable wrong-ingredient sabotage of a rival's pot |

Things checked and found not to be problems:
- **Does anything become obsolete?** Simmer vs Rescue is prevention vs cure. Focus vs Power Chop and Wash Burst: each stays better at its own job. Helping Hand vs Zen: Zen is free and repeatable. Escort vs Bodyguard and Lifeguard: those are always on. Air Mail vs Hand-Off and Strong Arm: those are unlimited.
- **A new default second pick?** None: every one refuses or idles outside its job, and Helping Hand is limited per target.

## 6. Order of work

1. Framework: enum, category override + one colour map, `FirstOf`, the Reach group and clash rows, version bumps, the `PickTeammate` overload, `BuffId.WorkSpeed` / `WorkFactor`. Build; nothing changes in play yet.
2. Actives that reuse the most (smallest first): Skip the Line, Simmer, Focus, Helping Hand, Air Mail, Escort + Safety Rope (together, because they share the `TryCatchFall` change), Sweet Talk, Sweep, Bullseye, Belt Rush. About 565 lines in all.
3. Text, for each active:
   - the English `A()` line and Vietnamese `Vi()` line;
   - its refusal strings in `Lang.T`;
   - `lang.tsv` rows (`python3 -I Overcooked2/tools/langtable.py sync ChefSkills`, then fill the Chinese);
   - the `SPECIAL_SKILLS.md` table row (the player texts above), the one-of-each and one-per-kitchen lists, and the Weak Arm and Fragile lines in the clash list;
   - the README skills table, and the active count in the intro line of `SPECIAL_SKILLS.md`.
4. Icons for 113-123, then rebuild the sheet.
5. Build (`tests/BuildPart.ps1 -Modules *` on Windows, or mcs on the Mac) and run `tests/CheckChefSkills.ps1`. It checks the Harmony targets; there are no new ones, but `OrdersSuccessPatch`'s signature changes.

## 7. Playtest checks

| Check | Fallback if it fails |
|---|---|
| More than 40% of chefs take Sweep / Sweet Talk / Helping Hand | 20 s / +15% / 20 s |
| Rescue's pick rate drops once Simmer exists | Rescue 25 s, don't nerf Simmer |
| Escort never picked even on raft and ice levels | 15 s duration |
| Bullseye throws from 8 m (flat and Lob) land in a pot on a cooker and on a counter | Tighten to 6 m, or aim higher above the pot |
| Belt Rush: items arrive in step on a client; belts on DLC levels are `ServerConveyorStation` | Patch `GetConveySpeed` instead of writing the field |
| Sweep into a held pot or mixing bowl (fake hands through `ServerPlacementContainer`), not only a plate | Ship Sweep for plates only, then fix the pot path |
| Sweep takes a teammate's food off a shared counter, and players find it annoying | Skip items a teammate put down in the last 2 s |
| Skip the Line: how often a real team hands in out of order | If it is rarely used, 25 s |
| Safety Rope and Escort catch falls on a kitchen with no Safety Net / Lifeguard / Quick Respawn picked | The sampling gate (section 4, item 7) is missing |
| Two actives: none of the new ones shows up as most chefs' second pick | The fallback for that active above |
