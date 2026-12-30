# Chef Skills: special skills

Besides the nine skill levels, every chef picks **up to two active specials, up to three passive specials whose levels add up to at most 3, and, if they like, one quirk** on the skill screen. Specials cost no skill points. There are 118 (Cannoneer, Driver and Weatherproof were merged into Transit Pro and Sure-Footed in 4.3.0, Magnet and Rebound into Catcher's Mitt in 5.0.0, and all five have since been removed). 4.1.0 reworked and re-checked every one of them against the game's code, 4.3.0 rebalanced them (see [BALANCE_PROPOSAL.md](BALANCE_PROPOSAL.md) for the reasons), and 5.0.0 gave every passive a level and every chef a second active (see [PASSIVE_LEVELS_PROPOSAL.md](PASSIVE_LEVELS_PROPOSAL.md)); they still need trying in the game.

## Picking

The six rows under the skills on each card are **ACTIVE 1**, **ACTIVE 2**, **PASSIVE**, **PASSIVE**, **PASSIVE** and **QUIRK**. Highlight one with Up/Down and step through the choices with Left/Right. Every row starts at "-" (none), so a chef who picks nothing plays the normal game.

- **Active**: press your **skill key** in the kitchen to use it. On a controller it is **RB** (**LB** on the left half of a shared controller); on the keyboard it is the game's **EMOTE** key. Change it on the **SKILL KEY** row of the card's **SETTINGS** (Select, then press any key or button: shoulders, triggers and the d-pad work too; Y on a controller goes back to EMOTE). The **skill bar** (at the bottom of the screen or wherever you put it, at the size you choose; small over your chef; or hidden: the **DISPLAY**, **BAR SIZE** and **BAR POSITION** rows of the card's **SETTINGS**) shows it as a round button: glowing when ready, otherwise a cooldown sweep with the seconds left, a ring while its effect lasts, and the key. When there's nothing to use it on, the button shakes, the reason floats up over your chef (for example **NO COUNTER IN FRONT**), and no cooldown starts.
- **Two actives.** With an active in both active slots, the **skill key** uses the *selected* one and the **switch key** changes which one is selected: **RT** on a controller (**LT** on a left half), and on the keyboard the first of Q, R, F, Z, X, C, G the game doesn't use (for the right-hand player of a shared keyboard: R CONTROL, PERIOD, COMMA...). Change it on the **SWITCH KEY** row of the card's **SETTINGS**. Switching is free and instant, even while one is recharging; pressing it while holding the skill key to choose a target cancels the choice, and nothing is used. The skill bar shows the selected active as the big button and the other one smaller and dimmed beside it, each with its own cooldown, and the switch key under it. Each round starts on active 1. The card won't lock in two actives without a switch key.
  - Each active has its **own cooldown**, but with two actives every cooldown is **25% longer** (not Pocket, Pack Mule or a once-per-level active). The host can turn that off: `[General] TwoActivesPenalty`, **Longer cooldowns with two actives** in MOD Settings. After using either, neither can be used for 0.5 s, so the pair can't go off in the same instant.
  - A chef can have only one of each: **carry** (Pocket, Pack Mule), **jump** (Vault, Blink, Grapple; Recall goes with any of them), **teammate move** (Swap, Summon), **stun** (Sneeze Bomb, Grease Trail), **reach** (Telekinesis, Air Mail), and **one-per-kitchen active** (Time Out, Rally Cry, Reroll, Skip the Line, Safety Rope, Belt Rush).
  - On a controller, if the game already uses RB or RT for that player (for example to switch chefs when playing alone), the default moves to the next free button (the log line at the skill screen lists them).
- **Choosing a target.** Actives that work on something in front of you (**Swap**, **Summon**, **Telekinesis**, **Hex**, **Power Chop**, **Wash Burst**, **Spare Pan**, **Rescue**, **Overclock**) and the ones that work on a teammate (**Helping Hand**, **Air Mail**, **Escort**) and the jumps (**Vault**, **Blink**, **Grapple**) let you choose. **Hold** the skill key: rings show everything in reach (for a jump, where it would land each way round you), with the one it would pick anyway (the one you face, or the nearest) highlighted. Your chef stands still while you hold it. Move (keys or stick) to move the highlight to the next target that way; **let go** to use it on the highlighted one, even one behind you. A quick tap still uses it on the one in front, as before. **Plate Conjurer** shows pictures over your chef instead (a plate, a tray, a mug, a glass: what the level has): left and right choose, letting go conjures it, and a quick tap takes what the oldest order needs.
- **Passive**: always on. Every passive has a **level** of 1, 2 or 3, shown as a gem tag on its icon on the card, in the picker and on its picker tile (one gem per level: green 1, blue 2, purple and glowing 3): level 1 is a light or conditional pick, level 3 a build-defining one. A chef's passives add up to at most **3 levels**: one level 3, a level 2 and a level 1, or three level 1s. The line under the card's **CHOOSE SKILLS** says how many are used (**PASSIVES 2/3**), the picker's **PASSIVES** group shows the budget as three gem sockets, and it dims a passive that doesn't fit (**NEEDS 3**). Its small icon in the skill bar shows a recharge sweep or a count when it has one (Safety Net's 30 s, Double Dash charges, Hot Streak's streak...). Press **Tab** in the kitchen (change it, or set a controller button, on the **INFO KEY** row of the card's **SETTINGS**) for a card with all your picks and what they do; each player opens their own.
- **Quirk**: a drawback that **frees skill points** (shown on its icon as **+1** or **+2**), on top of what lowering skills frees. A quirk that costs every chef on every level always frees the same (Heavy Boots and Sleepy +2; Clumsy, Weak Arm, Butterfingers, Show-Off and Lone Wolf +1). A quirk whose drawback depends on the level is judged **for this level**: where it would cost nothing it **can't be picked** (its tile says **NOT HERE**, and the picker says why, e.g. **CAN'T BE PICKED ON THIS LEVEL: NO SINKS ON THIS LEVEL**), and where the level leans on it it frees +2 (see the table). Online, the host's level decides for everyone. Your build from the last level is kept: a quirk that can't be picked here is taken out, and if your quirk now frees fewer points, your highest raised skill comes down until it adds up. A quirk that takes a skill away keeps that skill at 0 or above (Heavy Boots: DASHING; Weak Arm: THROWING; Germaphobe: WASHING), so it can't be a free point. Playing alone with two chefs, the quirk applies to both (the picker says **SOLO: BOTH CHEFS**).
- **Picks that clash can't go together.** The card skips them:
  - one dash style: Sprinter, Double Dash or Charge Dash;
  - one size: Big Chef or Tiny Chef;
  - one throw path: Homing Throw or Lob;
  - Second Chance or Combo Keeper (and not both in the same kitchen, whoever picks them);
  - the active groups above (one carry, one jump, one teammate move, one stun, one reach, one one-per-kitchen active);
  - a quirk and the specials it takes away or buys back: Heavy Boots with anything built on dashing (and Adrenaline), Weak Arm with throwing specials (Bullseye too), Butterfingers with catching, Pyrophobe with Hose Hands, Fire Blast and Fireproof, Germaphobe with Wash Burst, Clumsy with Sticky Fingers and Pack Mule, Fragile with Safety Net and Safety Rope.
- **One per kitchen.** Specials that change things for the whole team can be locked in by only one player (in versus, one per team). If someone else has already locked one in, the card says so and won't lock in until you pick something else. When a one-per-kitchen active is used, it goes on cooldown for the whole team.
- **Playing alone.** Your two chefs share each active's cooldown: using an active on one chef puts the same active on cooldown on the other too (the other active isn't touched).
- **Versus.** Specials marked *(versus)* are only offered on versus levels.

Specials are always on; there are no `[Specials]` settings. Config (`com.manhl.overcooked2.chefskills.cfg`), `[Controls]`: `SkillKey` (keyboard; None = EMOTE) and `SkillButton` (controller; default RB, `Emote` for the game's EMOTE), `SwitchKey` / `SwitchKeyRight` (keyboard; None = automatic) and `SwitchButton` (controller; default RT), also in MOD Settings. `Skill2Button` (controller; default LB, RB on a left half) and `Skill2Key` (keyboard; None = no key) use the second active directly, whatever is selected. On the first start of 5.0.0 a `SkillButton` still at the old default (EMOTE) moves to RB; pick EMOTE again on the SKILL KEY row if you want it.

Before locking in, **Hide** (Y on a controller, Ctrl or Tab on the keyboard) hides the screen so you can look at the kitchen and plan; press it again, or Select, Lock in or Back, to bring it back. **Lock in** is Enter on the keyboard and X on a controller (a free button on half of a shared controller; the card shows it); Select only picks.

## Limits on stacking

Specials keep their full strength on their own; only piles of them are cut:

- **Skill bonuses:** all "+N to every skill" effects together (Frenzy, Glass Cannon, Slow Starter, Second Wind, Hot Streak, Inspiring...) add at most **+2** to a skill (**+3** to RUNNING and DASHING) and take away at most 3.
- **Speed:** specials and buffs that change run or dash speed multiply together up to **×1.6**, before the RUNNING or DASHING skill. Charge Dash's charged dash is outside that cap. A stop (Sleepy, Sneeze Bomb, aiming) still stops.
- **Score:** one dish's tip is multiplied by at most **×2.5** and its score by at most **×2** by all specials together. A Close Enough hand-in gets no Clutch or Bounty Hunter bonus.
- **Cooking:** Overclock and Sizzle Master together make one pot cook at most **×4** as fast; the COOKING skill applies on top.

## Seeing them work

Every special shows when it does something, to every player, in its group's colour (blue movement, orange carrying and throwing, green prep, red cooking and fire, gold orders, pink team, purple buffs, teal hazards, crimson versus, grey quirks):

- a burst and the special's name over the chef when an active goes off;
- a ring under whatever it is working on while it works: a pot cooking faster (**x1.6**), a protected cooker, a board chopping by itself, a buffed chef, an item being pulled or flying to a teammate;
- a beam for teleports, pulls, swaps and passes;
- a short word when a passive kicks in (**SAVED!**, **BLOCKED!**, **CAUGHT!**, **LUCKY!**, **COMBO KEPT!**).

**Water guns.** Everything that works on washing at a sink works on a dirty stack you spray with a water gun too: WASHING, Focus, Inspiring, Zen, Helping Hand, Lucky Charm, Multitask, Wash Burst, Hex, Sleepy, Germaphobe and Tunnel Vision. Each chef spraying a stack washes at their own rate, and the host sends the stack's speed to every PC.

"Your" pots and pans (Sizzle Master, Steady Mixer, Cold Hands, Fire Marshal) are the ones you carry or put food in: picking one up makes it yours alone, and adding food (by hand or by throwing it in) adds you to its owners (a Strong Arm toss that lands in a station counts as putting it there), until another chef picks it up. The chef who last put food in a pot (or set it down) also decides its COOKING and SLOW BURN speed.

## Online

Everyone needs Chef Skills 5.0.0. A machine on an older version counts as not having the mod, and then the level is played without skills or specials, as before.

The host decides what happens: items, orders, fire, scores and where every chef is. Each player's machine also predicts its own chef's movement, so specials that change speed or position are applied on both. To do that quickly, specials use their own Steam P2P channel (7) through the host, alongside the game's own connections. A press of the skill key carries where your chef stands and faces on your own PC, and the target you chose, so the host aims from there rather than from its slightly late view of you. While you choose a target, every PC knows: your chef stands still on all of them, and your teammates see what you have chosen. Things only your own PC sees (holding DASH for Sprinter or Charge Dash, a dash hitting someone for Shove or Pickpocket) are sent to the host from your PC.

## Actives (SKILL KEY)

| Special | What it does | Cooldown |
|---|---|---|
| **VAULT** | Hop over whatever is right in front of you (walls too), landing just past it. The obstacle must be within 1.6 m, and the move is instant (the hop is only how it looks) | 9 s |
| **BLINK** | Teleport to the farthest free spot up to 6 m ahead, straight through counters and walls | 10 s |
| **RECALL** | Plant a flag; use again within 20 s to teleport back to it (cooldown starts on return) | 15 s |
| **SWAP** | Trade places with the teammate you face (or the nearest, or the one you choose). They see it coming: a ring and **SWAP?** while you choose, a short wind-up, then both of you fly across (about half a second in all). Not a Lone Wolf | 14 s |
| **SUMMON** | Pull the teammate you face (or the nearest, or the one you choose) to your side; they see it coming and fly over. Not a Lone Wolf | 14 s |
| **GRAPPLE** | Pull yourself to the counter you face, up to 7 m away, flying over gaps too | 9 s |
| **PACK MULE** | Carry a second item on your back; SKILL KEY swaps hand and back | 0.5 s |
| **POCKET** | Pocket up to 2 ingredients, hidden; SKILL KEY stores or takes the last out | 0.5 s |
| **TELEKINESIS** | Pull the item you face, up to 6 m away, into your hands. It pulls through walls and out of crates. Not with Air Mail | 8 s |
| **SWEEP** | Hold a plate, pot, pan or mixing bowl: up to 3 pieces of food lying on counters, boards or the floor within 2.5 m that it would take if you put them in by hand jump into it, nearest first (chopped food for a salad, the parts of a burger...). Never from a crate, another chef's hands, inside another pot or plate, or through a wall. In versus, not food a rival chef is nearer to | 15 s |
| **POWER CHOP** | Finish the item on the board you face at once | 10 s |
| **WASH BURST** | Wash every plate, glass or cup in the sink you face at once (refused when its drying rack is full). With no sink in reach, the dirty stack you face (water-gun kitchens) is washed at once instead | 40 s |
| **PLATE CONJURER** | Conjure a clean plate, glass, cup or tray in your empty hands: the kind the oldest order is served on (the nearest free clean rack when no order needs one), or, on a level with several kinds, the one you choose by holding the skill key. It is used once: once its dish is handed in, it doesn't come back | 15 s |
| **SPARE PAN** | Conjure a copy of the empty pan, pot or mixing bowl you face. One copy out at a time (**SPARE STILL OUT**); a copy disappears once it has been emptied (onto a plate, or a bowl into a pan) | 25 s |
| **RESCUE** | Un-burn the pot or pan you hold or face, put out its cooker's fire, and hold it at done for 10 s | 30 s |
| **OVERCLOCK** | The cooker or mixer you face works three times as fast for 10 s (it burns three times as fast too) | 30 s |
| **SIMMER** | Every pot and pan within 3.5 m of you with food in it that has started cooking and isn't flashing yet is held for the next 10 s: one still cooking cooks on up to done and then waits there; one already done waits where it is. The 10 s count from when you use it, so use it on pots close to done. Pots already flashing or burnt (Rescue's job) and pots waiting under Cold Hands are left alone | 30 s |
| **FIRE BLAST** | Put out every fire within 6 m at once | 20 s |
| **SAFETY ROPE** | For 12 s, you and every teammate who falls into a pit or water fly back to the last firm spot they stood on, still holding what they held. A caught fall isn't a respawn (no Glass Cannon, Adrenaline, Medic or Quick Respawn), and it doesn't use up anyone's Safety Net. Lone Wolves are caught only by their own rope; in versus, only your own team. Not with Fragile (one per kitchen) | 35 s |
| **BELT RUSH** | Every conveyor belt within 8 m of you runs three times as fast for 8 s (a hop already under way finishes at the old speed; a second Belt Rush only makes it last longer). Any belt near you, a rival's too in versus (one per kitchen) | 30 s |
| **REROLL** | Replace the oldest order with a different dish, at no cost (whole team) (one per kitchen) | 40 s |
| **TIME OUT** | Order timers (and new orders) stop for 10 s (whole team) (one per kitchen) | 50 s |
| **SWEET TALK** | The order on your team's bar with the least time left, if under 40% of its time, gets back 20% of its full time (never above 60%). Each order can be sweet-talked only once (by anyone on the team); decoys are skipped | 30 s |
| **SKIP THE LINE** | For 12 s, the next dish you hand in that isn't the first order on the bar still counts as in order: the tip streak keeps going (and grows) instead of dropping back to x1. One dish per use (the ring ends when it is used). Only with a streak going. Only your own hand-in counts: online, a dish a teammate hands in out of order still breaks the streak (playing alone, either of your chefs counts). A dish thrown onto the pass or carried there by a conveyor is handed in by the chef who last let go of it. Decoys don't count (one per kitchen) | 30 s |
| **RALLY CRY** | You and every teammate run 30% faster for 8 s (one per kitchen) | 30 s |
| **HELPING HAND** | The teammate you choose (any distance): their next chop finishes the item on the board, or their next moment of washing finishes the plate, as a Zen charge does; the charge waits until they use it. A chef can be helped at most once every 18 s, by anyone. Not yourself, not a Lone Wolf, nor one already holding a charge (a Zen charge counts) | 18 s |
| **AIR MAIL** | What you hold (an ingredient, plate, dish, pot or pan) flies into the empty hands of the teammate you choose, up to 8 m away, even through walls. Only what is in your hands (not Pocket, Pack Mule or Waiter's arm). Not a Lone Wolf, nor raw meat to a Vegetarian. Not with Telekinesis | 15 s |
| **ESCORT** | The teammate you choose (any distance), for 12 s: they can't be knocked back or slip (as Bodyguard's guard), and a fall into a pit or water puts them back on their last firm spot (as Lifeguard, without using their own Safety Net). Not yourself, not a Lone Wolf | 25 s |
| **FRENZY** | All your skills +2 for 10 s, then -1 for 4 s | 30 s |
| **OVERDRIVE** | No dash recharge and +20% speed for 6 s | 30 s |
| **FOCUS** | For 6 s you chop and wash twice as fast, on top of CHOPPING and WASHING (a sink shared with a teammate goes at the average). Needs a board, sink or water gun (in your hands counts) within 2.5 m | 25 s |
| **BULLSEYE** | For 10 s, food you throw toward a pot, pan or mixing bowl that can take it (within 30 degrees, 8 m times THROWING) flies into it, and you count as having filled it. A throw at a teammate with Homing Throw still goes to them. In versus, not into a pot a rival is nearer to. Not with Weak Arm | 25 s |
| **GREASE TRAIL** | For 4 s you leave a slippery trail (each patch lasts 6 s); chefs who step on it slip. In versus your own team is safe; in co-op party play it trips everyone but you (versus) | 20 s |
| **SNEEZE BOMB** | Every chef within 4 m of you (teammates too) sneezes, drops what they hold and freezes for 2 s (versus) | 20 s |
| **HEX** | The chef you face, within 5 m: their next 10 chops (within 30 s) don't count, and their first 3 s of washing don't either (versus) | 20 s |
| **DECOY ORDER** | Add a fake order to the rival team's list for 25 s (it scores nothing). Only offered on versus levels (versus) | 45 s |

## Passives

The level is how much of the 3-level budget a passive takes (see Picking).

| Special | Level | What it does |
|---|---|---|
| **SPRINTER** | 3 | Hold DASH to sprint +35% (+26.6% at DASHING -3, +43.4% at +3; 4 s of stamina). You can't dash at all |
| **DOUBLE DASH** | 1 | Two dash charges that refill 25% faster: chain two dashes back to back |
| **CHARGE DASH** | 2 | Hold DASH to charge, release for up to twice the distance |
| **MOMENTUM** | 2 | Keep running to build up to +30% speed. Stopping keeps it for 0.4 s, then it fades; chopping or washing loses it at once |
| **SLIPSTREAM** | 1 | Co-op: teammates running close behind you (within 5 m, a 3 m wide lane) get +20% speed, for 2 s after they leave it, and you get +10% while someone is in your stream. Only a teammate heading the opposite way is left out |
| **SURE-FOOTED** | 2 | No slipping on ice, slopes or puddles. Moving walkways still carry you but never slow you down |
| **IMMOVABLE** | 1 | Dashes, thrown items, fire and wind can't knock or push you |
| **GHOST** | 1 | Walk straight through other chefs (in versus, only your own team: rivals still bump into you) |
| **QUICK RESPAWN** | 1 | Respawn after 1 s, back at the last safe spot you stood on (unlimited, unlike Safety Net) |
| **SAFETY NET** | 2 | Once every 30 s, falling off puts you back where you fell |
| **CONVEYOR RIDER** | 1 | Moving floors and wind carry you twice as fast and never slow you down |
| **BIG CHEF** | 1 | Bigger: can't be knocked, knock others further, dash 25% further, -5% speed |
| **TINY CHEF** | 2 | Smaller: +15% speed, but knocks send you further |
| **HOVER** | 2 | Dash across a gap: up to 0.6 s in the air (10 s recharge) |
| **WAITER** | 2 | Put a dish onto another dish to carry both; hand one in and the other goes in too, if it matches an order (otherwise it stays in your hands) |
| **LONG ARMS** | 2 | Pick up, put down, chop and wash one tile further away |
| **BULK BUYER** | 1 | Taking from a crate also gives a spare (8 s recharge): onto the nearest empty board within 6 m if it can be chopped, else onto a counter |
| **CATCHER'S MITT** | 1 | Catch from any direction and further away; Strong Arm tosses from 2.5 m. Also does what Magnet and Rebound did: uncaught throws (yours too) landing within 4.5 m of you hop onto a free counter (within 6 m; a throw falling into a pit counts as landed), and loose items on the floor within 6 m slide to you (into empty hands; items lying next to another chef, and ones you have just put down or thrown (3 s), stay put) |
| **STICKY FINGERS** | 1 | Keep what you hold when shoved, and even when you fall off the map; a fall with something in your hands respawns you after 3 s |
| **STRONG ARM** | 2 | Throw anything (pots, pans, dishes). Hold USE to aim with the throw arrow, as with food. A teammate you aim at within 8 m gets it (the toss flies to them); teammates catch tosses from 1.8 m. Homing Throw, Lob and Catcher's Mitt work on it like on any throw; Juggler only makes an aimed toss arrive sooner. It lands in the station it comes down on (a pot on a cooker; a dish on the pass is handed in) as if you put it there |
| **HOMING THROW** | 3 | Throws fly to the teammate you aim at (10 m, scaled by THROWING: 14.5 m at +3); they catch from any side. Aim within 30° |
| **LOB** | 1 | Throws arc high over counters and chefs, and go 30% further |
| **ASSEMBLY LINE** | 1 | Take from a crate, then face a teammate with free hands within 2.5 s: it flies to them (range scaled by THROWING) |
| **JUGGLER** | 1 | Re-throw within 2 s of a catch, or of taking from a crate, for a 50% longer throw. A throw aimed at a teammate (Homing Throw, Assembly Line, Strong Arm) goes no further, it only gets there sooner |
| **HAND-OFF** | 1 | PICK UP facing a teammate within 3 m gives them what you hold (it never takes) |
| **MULTITASK** | 3 | Up to 2 boards, sinks or water-gunned dirty stacks you leave keep working at 40% speed (a third replaces the oldest). Playing alone, it is 2 for both chefs together, not 2 each |
| **ECHO KNIFE** | 3 | 60% of your chops also chop the last other board you used, if it is within 6 m |
| **LUCKY KNIFE** | 2 | Each chop has a 10% chance to finish the item at once (about 30-40% faster chopping) |
| **PREP COOK** | 2 | Every 15 s, an ingredient you take from a crate comes chopped |
| **DASH-CHOP** | 2 | Dashing past a loaded board chops it 3 times (each board at most once every 2 s) |
| **DISHWASHER** | 3 | Every second dish you hand in comes back clean, on a sink's drying rack. In a water-gun kitchen (no sink) it lands dirty and gets its washing done on arrival: the whole stack when it's alone, else its share of the stack's time |
| **BUTLER** | 1 | Your dirty plates, glasses and cups come back twice as fast, straight into a sink (in a water-gun kitchen, to the dirty plate return) |
| **HOT HANDS** | 1 | A pot or pan you carry cooks 25% faster than on a cooker, and stops when done |
| **COLD HANDS** | 2 | Pots and pans you carry or fill wait 8 s at done before they burn |
| **SIZZLE MASTER** | 3 | Pots and pans you carry or fill cook (and burn) twice as fast |
| **STEADY MIXER** | 2 | Bowls you carry or fill mix 75% faster and never over-mix |
| **FIREPROOF** | 2 | Walk through flames, and fire right next to you dies out in 2 s |
| **FIRE MARSHAL** | 1 | A cooker under a pot or pan you carried or filled never catches fire, and the food in it burns half as fast |
| **HOSE HANDS** | 2 | Hold USE with empty hands facing a fire to spray it like an extinguisher |
| **SLOW SPREAD** | 1 | Fire can't spread within 7 m of you |
| **CHARMER** | 2 | Dishes you hand in give +50% tip |
| **MAITRE D'** | 3 | Every order lasts 25% longer (whole team) (one per kitchen). Only on levels whose orders have a time limit |
| **CLUTCH** | 2 | A dish handed in during its order's last 20% scores x1.5 |
| **COMBO KEEPER** | 1 | A missed order or wrong dish keeps the tip streak, and Hot Streak's streak (every 25 s; only spent when the streak is above x1) (one per kitchen; not with Second Chance) |
| **SECOND CHANCE** | 2 | An order's first expiry costs nothing: no points and the streak is kept (every 30 s, whole team) (one per kitchen; not with Combo Keeper) |
| **GAMBLER** | 2 | Your tips are multiplied by 0, 1, 2 or 3 at random (the ×2.5 tip cap still applies) |
| **FRESH DELIVERY** | 1 | A dish handed in within 25 s of its first part finishing cooking gets +50% tip. A dish with nothing cooked never counts |
| **CLOSE ENOUGH** | 2 | Every 45 s, a dish nobody ordered counts as the oldest order (one per kitchen) |
| **FORTUNE TELLER** | 1 | The next order shows early as a see-through card on the order bar, and arrives with 10% more time (not on phased levels) (one per kitchen) |
| **BOUNTY HUNTER** | 3 | One order at a time is framed in gold on the order bar: hand it in for x1.5 points. The next bounty is marked 15 s after one is claimed (one per kitchen) |
| **GOLDEN HOUR** | 1 | In the last 60 s of the level, your tips are doubled (nothing on levels without a clock) |
| **INSPIRING** | 2 | Teammates within 3.5 m of you chop about 24% and wash about 30% faster (not you, nor your own other chef when playing alone) (one per kitchen) |
| **MEDIC** | 1 | Teammates who fall with empty hands (nothing held, pocketed or on a Pack Mule back) respawn next to you after 1 s; anyone carrying something respawns normally. You respawn within 2.5 s. Not for Lone Wolves |
| **BODYGUARD** | 2 | Teammates within 6 m of you can't be knocked back or slip |
| **BATTERY** | 3 | Your active (with a cooldown of 5 s or more) cuts a teammate's cooldown: the slot they wait longest for, by at most half its cooldown and at most 65% of your active's cooldown (as used, counted up to 10 s: so at most 6.5 s). Once every 10 s (its icon shows the recharge); kept if nobody is recharging. Never your own other chef (one per kitchen) |
| **BUDDY SYSTEM** | 2 | Near your closest teammate (5 m) both run 15% faster and share speed buffs (only while near) |
| **QUARTERMASTER** | 1 | Teammates taking from a crate within 5 m of you get a spare (5 s), put on a free counter within 2 m of you (next to the crate when there is none) |
| **SECOND WIND** | 1 | In the last 60 s, all skills +1 (RUNNING and DASHING +3). Nothing on levels without a clock |
| **ADRENALINE** | 1 | After a knock, slip, respawn, or your team missing an order or handing in a wrong dish: +50% run speed and free dashes for 8 s |
| **ZEN** | 2 | Stand still (not working) 1.5 s while you control the chef: your next chop or wash finishes at once. A parked chef doesn't charge |
| **COFFEE RUN** | 1 | Every correct dish you hand in gives you +25% run speed for 10 s |
| **GLASS CANNON** | 3 | All skills +1, but a knock (even one Immovable, Big Chef or Bodyguard blocks), slip, fall, or your team missing an order or handing in a wrong dish makes them -1 for 20 s |
| **SLOW STARTER** | 2 | All skills -1 for the first 45 s of play, then +1 |
| **UNDER PRESSURE** | 2 | +7% run speed for each order waiting beyond the second, up to +21% |
| **LUCKY CHARM** | 2 | Each chop stroke (or half-second washing) 25% chance to count double |
| **HOT STREAK** | 3 | Your team's orders in a row without a miss: +3% speed each (up to 15%); at 8, +1 to every skill but RUNNING and DASHING |
| **TRANSIT PRO** | 1 | After a teleporter, a cannon landing or leaving a platform you steered (and moved): run 40% faster and dash with no recharge for 4 s. Sitting in a cannon, press **USE** (chop) to fire yourself once it is ready, without anyone pressing its button (**DASH** still climbs out). Platforms and carts you steer move 50% faster |
| **LIFEGUARD** | 2 | Teammates who fall within 7 m of you are put back instead (not Lone Wolves) |
| **SHOVE** | 2 | Your dashes knock harder and make chefs drop what they hold (the same chef at most every 3 s). In versus only rivals (versus) |
| **PICKPOCKET** | 2 | Dashing into a chef takes what they hold (not from Sticky Fingers). In versus only rivals (versus) |

## Quirks

| Quirk | Drawback | Frees |
|---|---|---|
| **HEAVY BOOTS** | You can't dash at all. DASHING can't go below 0 | +2 points |
| **CLUMSY** | Dashing drops a plate, glass, cup or tray you hold (clean, dirty or with food); anything else stays in your hands | +1 point |
| **WEAK ARM** | You can't throw. THROWING can't go below 0 | +1 point |
| **BUTTERFINGERS** | You can't catch thrown items | +1 point |
| **PYROPHOBE** | Fire extinguishers won't spray for you | Can't be picked where nothing can catch fire; +2 on levels that start fires themselves (fire hazards, flamethrowers); +1 otherwise |
| **GERMAPHOBE** | You can't wash plates, glasses or cups (a water gun still sprays, but washes nothing). WASHING can't go below 0 | Can't be picked on a level with no sinks or water guns; +2 on a level with either |
| **VEGETARIAN** | You won't pick up or catch raw meat or fish (seafood and processed meat count); Homing Throw and Assembly Line passes skip you | Can't be picked with no raw meat or fish on the level; +2 when at least half the level's dishes need it; +1 otherwise |
| **SLEEPY** | Every 30 s you doze off for 2 s: you can't move, chop or wash (a *yawn* warns you 2 s before) | +2 points |
| **FRAGILE** | Respawning takes 5 s longer than the level's own respawn time | Can't be picked in a closed kitchen where nobody can fall out or die; +2 where a chef can walk into water, traffic or another respawn zone; +1 otherwise (edges or holes to fall from) |
| **SHOW-OFF** | After every dish you hand in, you pose for 1 s | +1 point |
| **TUNNEL VISION** | You can only work at the first board or sink you use (sinks side by side count as one; a water gun counts as a sink, so washing with it locks you to that gun). Playing alone, both chefs are held to it | Can't be picked with only one board or sink; +2 when the level has boards and sinks; +1 otherwise |
| **LONE WOLF** | Teammates' specials and auras don't affect you (no Medic, Lifeguard, Swap or Summon either) | +1 point |

## Combinations to try

- **The passer:** Homing Throw (level 3), with Throwing +3. Stands at the crates and fires ingredients across the kitchen. A lighter take: Long Arms and Assembly Line.
- **The runner:** Heavy Boots frees 2 points for Running +3. Add Pack Mule and Momentum, and make half as many trips.
- **The fire chef:** Hot Hands, Fireproof and Slow burn +3. Cooks on the move and walks through flames.
- **The closer:** Second Wind and Golden Hour. A quiet start, then a huge last minute.
- **The anchor:** Zen and Immovable, with Chopping and Washing up. Works a board and a sink in turn, and nobody can knock them off. Or all in on Multitask (level 3).

## For developers

- **Catalog:** `src/Specials/Catalog.cs` lists every special. The numbers go over the network and are saved as each player's last pick, so never renumber them. Every passive that can be picked has a `level:` from 1 to 3 (the catalog refuses to load without one); `Fits` keeps a loadout's passive levels within `PassiveBudget` (3), and `Enforce` drops the later passive when they don't fit. A loadout is 5 numbers sent in slot order: active, passive, passive, quirk, third passive (`SpecialSlot`); the card shows them in `RowOrder`. 25, 35 and 91-93 belonged to specials that were merged into others and removed; `Parse` drops a saved pick of a number the catalog doesn't have.
- **Framework:**
  - `src/Specials/SpecialRuntime.cs`: activation, cooldowns (shared between a player's own chefs, and team-wide for one-per-kitchen actives), buffs and the modifier lists that movement and skills read (with the stacking caps above).
  - `src/Specials/SpecialNet.cs`: the P2P channel.
  - `src/Specials/SpecialHud.cs`: the skill bar.
  - `src/Specials/SpecialDetails.cs`: each player's skill details card docked to the screen edge (`DetailsKey` / `DetailsButton`, Tab by default).
  - `src/Specials/SpecialFx.cs`: rings, bursts, beams and floating words, drawn locally or sent to every PC (`...All`, for code that runs only on the host).
  - `Art/`: the special icons. `iconkit.py` is the drawing kit; `icons_*.py` draw one icon per Special value; run `.tools/oc2-python/python.exe -I Overcooked2/ChefSkills/Art/make_icons.py` to rebuild `SpecialIcons.png` (cell n = Special n, 16 columns of 128 px) and `preview.png`. `build.cmd` embeds the sheet; `SpecialFx.IconOf` / `ShowIcon` read it (two letters when a cell is empty). A new special needs an icon there.
- `SkillPicker.cs`: the special picker the card's **CHOOSE SKILLS** opens: the three groups along the top (actives, passives, quirk), the focused group's choices as a grid under them; **Select** in the grid adds a pick to the group's first free slot or takes one out.
- `SlotIcon.cs`: a special pick drawn in its slot's style (actives, passives with their level, the quirk), on the card and in the picker.
- `LevelBadge.cs`: a passive's level as a gem tag, and the passive budget as gem sockets (`LevelMeter`).
- `src/Specials/SpecialInput.cs`: the skill, switch and info keys (keyboard key and controller button, defaults moved off buttons the game uses), setting them from the skill screen, and each player's lock-in button.
  - `src/Specials/SkillBarSettings.cs`: where each local player's skill bar shows (on screen, over the head, hidden).
  - A chef has up to two actives: `state.ActiveAt(0/1)`, `SlotOf(special)`, `HasActive(special)`, and each slot's `Timing` (cooldown, effect end; `RunningUntil(special)`). In a handler, the active being used is `state.Using` (never assume the chef has one active). `SpecialRuntime.CooldownFor` gives the cooldown with the second-active tax.
  - In an active's `Execute`, aim from `state.RequestPosition` / `RequestForward` and refuse with `return state.Refuse("REASON");`. Passives can show timers and counts with `state.SetTimer` / `state.SetCount`, and a status chip over the skill bar with `state.SetStatus("Key", "TEXT", Special.X)` (one chip per key; null clears it).
- **Effects:** each group of specials lives in its own module in `src/Specials/Modules/` (an `ISpecialModule`, plus its Harmony patches in namespace `ChefSkills.Specials`). A patch that doesn't fit the game version only turns off its own special; the plugin logs it and carries on.
- **Checks:** `tests/BuildPart.ps1 -Modules <file>.cs` builds the framework with one module and runs `tests/CheckChefSkills.ps1` on it. `-Modules *` builds all of them.
