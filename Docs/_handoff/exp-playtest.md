# exp-playtest — the editor Playtest as a tool: no death, statistics, a training puppet (hand-off notes)

Branch `worktree-agent-ae23a8cad51d836db`, on top of `fe95c89` (v0.22.1). No version bump (the lead's).
Session of 2026-12-13.

> The owner (2026-12-13): "8. In the playtest, the player will not die. There will be a statistic window at the left
> bottom corner (and you can drag it or minimize it), 2 columns, left is player dealing damage, receiving damage (in 5s,
> in 10s (and will be clear if not receiving damage in 10s), dps), the right is you can place a puppet at the current
> position, and it will take damage (have very high HP and will recover itself if not receiving dmg in 10s). In the
> state window we can see how much damage we deal to it (in 5s, in 10s, dps)"
>
> Confirmed the same day: "the playtest" is the map editor's Playtest only (`MapPlaytestController`). Practice fights
> stay real fights where the player can die.

## State

- [x] Design and code — builds 0 errors, 0 warnings.
- [x] The check `res://Scenes/MapCreation/PlaytestCheck.tscn` — green headless (60 checks) and in a window (63, with
      the two pictures).
- [x] Pictures taken and looked at: `Docs/_handoff/exp-playtest/playtest_stats.png` (the window open, Pomegraknight's
      third slash landing on the puppet) and `playtest_stats_minimised.png` (the window folded to its bar).
- [x] `Docs/MapCreation.gdd` §7.1a ("The Playtest is a tool, not a fight"), the §10 file map, a decisions-log entry.
- [x] Nine deliberate breaks, each caught by a line that names its rule (one of them, M4, first exposed a vacuous
      assertion in the check, now fixed).
- [x] The seven other checks named in the brief — green (BossFightCheck on a rerun alone; see "Checks").

## What is built

**No death in the Playtest** (`Scripts/MapCreation/Playtest/MapPlaytestController.cs`)
- The fighter gets an HP floor of 1 right after it spawns: `SetHpFloor(NoDeathFloorSource = "playtest", 1)`. That is
  the floor Māra's lock already used (`CharacterController.HpFloor` / `HpAfterLoss`): every hit, hazard tick and
  status tick still lands, shoves, stuns, shows its number and raises its cue — the HP just stops at 1, and since the
  body never reaches 0, `Die()` is never called. **No line of `CharacterController` changed.**
- A fall out of the map: in the controller's `_PhysicsProcess`, a fighter whose middle is more than
  `FallOutDepthPx` (2 m) under the battlefield's bottom edge is put back with `Respawn()` (to the spawn the playtest
  gave it; full HP; the respawn's 2 s grace), and the floor is set again. `FallsCaught` counts it (for the check).
- A safety net: `Died` → the same return, deferred, with a warning in the log (nothing should ever reach it).

**The statistics window** (`Scripts/UI/DamageStats/DamageStatsWindow.cs`, a `Control` built in code; the playtest
puts it in its existing `PlaytestHud` canvas layer)
- Two columns: You deal / You take (in 5 s, in 10 s, DPS); Place puppet here, Remove puppet, Puppet takes (in 5 s,
  in 10 s, DPS, HP).
- Fed by the **cue bus only**: `CueBus.HitLanded` and the new `CueBus.TickLanded`. Hits on the player's side → You
  take; hits on the other side → You deal; every tick on the player's side → You take; **burn** ticks on the other
  side → You deal (the map's ticks on a foe are not the player's); hits and ticks on the puppet → its column.
- Three `DamageMeter`s (`Scripts/UI/DamageStats/DamageMeter.cs`, pure C#, with a `SelfTest`): rolling 5 s / 10 s
  sums and the burst DPS (definitions below). Its clock is game time: `_PhysicsProcess` adds the tick's delta.
- Dragged by its title bar (local coordinates of the bar, Godot's mouse focus keeps the drag); `MoveTo` clamps it to
  the viewport rect; folding/opening (`SetMinimized`) keeps the bar's place and clamps; the viewport's
  `SizeChanged` clamps. Buttons: `FocusMode.None` (Space is Jump and a focused button's press), styled plates.
- `OwnsPointer`: set in `_Input` by a left press inside the window's rect, cleared on release.
- Text written only when the shown number changes (no string a frame). `ValueText(key)` for checks.

**The new tick event** (`Scripts/Gameplay/Combat/Cue.cs`, `BodyFeedback.cs`)
- `TickCue { Victim, Side, Source (HurtSource), Damage }`, `CueBus.TickLanded`, `CueBus.EmitTick`,
  `CueBus.TickCount`. Raised by one new line at the top of `HurtTickMeter.Add`, which every hazard and status tick of
  a fighter (`ApplyHazard`, `ApplyDotDamage`) and of a foe (`ApplyHazard`, the burn, OnFire, Frozen, Toxic) already
  passes through. Exact and unmerged; the `hurt.tick` cue still merges ticks for the eye and the ear. The doc says:
  for tallies, never for an effect.

**The training puppet** (`Scripts/Gameplay/Combat/TrainingPuppet.cs`, a `CharacterBody2D` built and drawn in code)
- Foe side; layer Foes, mask 0; group `enemy` (not `foe`); `ICombatTarget` + `IFeedbackBody` (class `foe`, id
  `training_puppet`); a fighter's box (1.5 × 2 m) and hit radius (0.45 of the height).
- `TakeHit`: the damage whole (no defence), HP never under 1, the player's ring filled as for a foe, hit-stop
  requested (it moves nothing), one `HitCue`, a number. Knockback, trap, every crowd control, execute: nothing.
- 10,000 HP; back to full once 10 s pass without damage (`QuietSeconds`), with a green number and a `heal` cue.
- `SetBurning`: a burn at the crab's rate (`Foes/Crab` `body.burnDamagePerSec`, read the first time it burns),
  through its own `HurtTickMeter` (so the tick cue and the statistics see it), numbers every 0.5 s, the burning tint
  and the `status.burning` loop. Hazards never reach it (`Hazard` knows fighters and foes only).
- The placeholder (`NOTE(art)`): a straw puppet on a post, a target on its chest, its HP bar over its head; it
  flashes in `FlashTint`'s colour and tints orange while burning.
- The playtest's `PlacePuppet()` / `RemovePuppet()` answer the window's two events: one puppet, under `Entities`,
  feet at the fighter's feet; pressed again it moves (`MoveTo`); removed with `QueueFree`.

**`Scripts/Gameplay/Characters/PointerGuardedControls.cs`** — wraps the fighter's controls (as `MirroredControls`
does) and hides Attack while `pointerTaken()` says the press is the window's. The playtest installs it around
`PlayerControls.Instance`. Every other button, the aim and `ReleaseCutsJump` pass through.

## Files touched

| File | Change |
|---|---|
| `Scripts/Gameplay/Combat/Cue.cs` | `TickCue`, `CueBus.TickLanded` / `EmitTick` / `TickCount` (additive) |
| `Scripts/Gameplay/Combat/BodyFeedback.cs` | one line in `HurtTickMeter.Add`: `CueBus.EmitTick(…)` |
| `Scripts/MapCreation/Playtest/MapPlaytestController.cs` | the floor, the fall, the window, the puppet, the guard; accessors for checks |
| `Scripts/Gameplay/Combat/TrainingPuppet.cs` (+`.uid`) | new |
| `Scripts/UI/DamageStats/DamageMeter.cs`, `DamageStatsWindow.cs` (+`.uid`) | new |
| `Scripts/Gameplay/Characters/PointerGuardedControls.cs` (+`.uid`) | new |
| `Scripts/MapCreation/Dev/PlaytestCheck.cs` (+`.uid`), `Scenes/MapCreation/PlaytestCheck.tscn` | new |
| `Docs/MapCreation.gdd` | §7.1a's new part, §10 file map, a decisions-log entry |
| `Docs/_handoff/exp-playtest.md`, `Docs/_handoff/exp-playtest/*.png` | this file, the two pictures |

`CharacterController`, `BaseFoe`, the HUD, `project.godot`, the version files: untouched.

## The definitions (as the tooltip and §7.1a say them)

- **in 5 s / in 10 s** — the damage whose moment is within the last 5 / 10 s of game time: (now − 5, now].
- **A burst** starts with the first damage after the column was clear and ends once 10 s pass without damage; then
  every number of the column reads 0 ("You take" clears so, as the owner asked; the same for You deal and the puppet).
- **DPS** = the burst's damage ÷ its length, from its first damage to its latest, at least 1 s. Held still after the
  last blow (it is measured to the latest damage, not to now); one blow of 30 reads 30.0.

## Checks and their result lines (final code, 2026-12-13; scratch HOME, one at a time)

| Check | Result line |
|---|---|
| `Scenes/MapCreation/PlaytestCheck.tscn` (new), headless | `PlaytestCheck: OK (60 checks)` |
| the same in a window with `-- --shots=…` | `PlaytestCheck: OK (63 checks)` and the two pictures |
| `Scenes/MapCreation/ObjectEditorCheck.tscn` | `ObjectEditorCheck: OK (111 checks)` |
| `Scenes/MapCreation/ColliderStudioCheck.tscn` | `ColliderStudioCheck: OK (27 checks)` |
| `Scenes/MapCreation/MapContentCheck.tscn` | `MapContentCheck: OK (5117 checks, 565 tile kinds)` |
| `Scenes/Dev/CollisionOverlayCheck.tscn` (opens the editor's Playtest) | `CollisionOverlayCheck: OK (96 checks)` |
| `Scenes/Dev/HudCheck.tscn` | `HudCheck: OK (360 checks)` |
| `Scenes/Feedback/FeedbackCheck.tscn` | `FeedbackCheck: OK (248 checks)` |
| `Scenes/Bosses/BossFightCheck.tscn` | `BossFightCheck: OK (761 checks, 16 boss(es))` — on a rerun alone; the first run, beside another agent's windowed capture, failed once on its known load-sensitive line "black prison walk-out: … walked out in 1.02 s; at 10.0 m/s it is 0.89 s" (no code of mine moves a body) |

The seven ran after the last change to production code (the commit `b758bd5`); only the check and the docs changed
after them. `dotnet build`: 0 errors, 0 warnings. Every headless run prints, before the engine's banner, eight
"Command or Control autoremapping is enabled, cannot set Control/Meta directly!" errors: they come from loading the
project's input map on macOS, in every check, not from this work.

What PlaytestCheck prints when green (headless):

```
  normal   outside the playtest a lethal hit kills (HP 0, defeated True)
  survive  a lethal hit of 600 leaves 1 HP; 3 spike ticks at 1 HP, HP 1; You take 636
  fall     a fall 6 m under the map's bottom is caught: the fighter is back at the spawn, HP 200
  clears   "You take" still reads 9.5 s after the last damage and is 0 at 10.2 s
  windows  30 at 0 s and 20 at 3 s: 30/30/30.0 → 50/50/16.7 → 20/50 → 0/20 → 0/0/0.0
  pointer  a press on the window: no swing; off it: a swing
  puppet   Pomegraknight's combo on it: 15 + 15 + 30 = 60; DPS 60.0
  burn     a 1 s burn: 14.24 HP at the crab's 14/s, counted for the puppet and for You deal
  recover  9.5 s quiet: HP below full; 10.3 s: 10000
  one      pressed again the one puppet moved to the fighter; Remove took it away
  window   rests at (16, 928); dragged, stopped at the corners; folded to 26 px and opened on the screen
PlaytestCheck: OK (60 checks)
```

(Headless the viewport reads 1152 × 1152, so the window rests at y 928; in a 1152 × 648 window it rests at (16, 424).)

## Deliberate breaks (one line each; build; the FAIL line that caught it; the file restored from git; rebuilt)

Run with a small harness (replace one line, `dotnet build`, run the check headless, `git checkout` the file). The
lines are from the final check.

| # | Break | Caught by |
|---|---|---|
| M1 | no HP floor in the playtest (the `SetHpFloor` line removed) | `survive: a lethal hit (600) leaves the player at 1 HP, alive (HP 0, defeated True)` (4 lines in all) |
| M2 | no fall rule (`if (false) ReturnToSpawn(…)`) | `fall: a fall out of the map puts the fighter back at the spawn (21.12 m from it, caught False)` (and the puppet stages after it, the fighter still falling) |
| M3 | a burst never ends (`if (false && …)` in `DamageMeter.Roll`) | `clears: once 10 s pass without damage "You take" reads 0 (0, 0, 625.57…)`, the `windows:` lines, and the meter's self-test (16 lines) |
| M4 | the tick event not raised (the new line in `HurtTickMeter.Add` commented out) | `survive: every spike tick is told on the bus (TickLanded) as a hazard's 12 (0 told for 3 shown)`, `survive: "You take" grew by the spikes' ticks (0 for 3 × 12)`, `puppet: the burn is the puppet's and "You deal" (0.00, 0.00 for 14.24)` |
| M5 | the puppet's quiet clock never restarted (`_quiet = 0f` removed) | `puppet: 9.5 s without damage it is not yet back to full (10000)` |
| M6 | a new puppet at every press (`TrainingPuppet puppet = null;`) | `puppet: pressed again, the one puppet moves to the fighter (2 puppet(s), 283.5 px off)` and `"Remove puppet" takes it away (1 left; …)` |
| M7 | no pointer guard (`Taken(…) => false`) | `pointer: a left press on the statistics window is the window's: no swing (1)` |
| M8 | no clamp in `MoveTo` (`Position = position`) | `window: dragged far past the bottom-left it stops at the screen's corner ((-4864, 5848), …)` and three more `window:` lines |
| M9 | the puppet's floor removed (`_hp = _hp - damage`) | `puppet: a blow of five times its HP leaves it at 1 HP: it never dies (HP -40074.24, a death cue False)` |

M4 is worth a word: on the first version of the check it was caught, but one of its assertions had passed vacuously
("You take grew by the spikes' ticks (0 for 0 × 12)": the spike ticks were counted from the very bus under test). The
spike ticks are now counted by the numbers they show, and the burn by the HP it costs; the bus must agree with both.

## The QA-manual entry (text for `Docs/Instructions/40-QA.md` §(2); not written there: the lead's file)

> **The playtest check (exp-playtest)** — run it after touching the editor's Playtest
> (`Scripts/MapCreation/Playtest/MapPlaytestController.cs`), the statistics window or its meter
> (`Scripts/UI/DamageStats/`), the training puppet (`Scripts/Gameplay/Combat/TrainingPuppet.cs`),
> `PointerGuardedControls`, `CueBus.TickLanded` / `HurtTickMeter`, or a fighter's HP floor (`Docs/MapCreation.gdd`
> §7.1a). Outside the playtest a lethal hit still kills; inside it a lethal hit leaves 1 HP and spikes go on hurting at
> 1 HP, every tick shown, told on the bus and counted; a fall out of the map comes back to the spawn; "You take" clears
> 10 s after the last damage, and scripted hits roll off the 5 s and 10 s windows with the burst DPS, in the numbers
> and in the window's text; a left press on the window is no swing, the same press off it is one; the puppet stands
> at the fighter's feet, takes Pomegraknight's real combo and a burn at the crab's rate, never dies, is back to full
> after 10 s (and not at 9.5 s), is one puppet, moves when pressed again and goes when removed; with DBG on its box is
> drawn as a foe's; the window rests in the bottom-left corner, drags by its title bar, stops at the screen's edges,
> folds to its bar and opens on the screen. In a window, `--shots` saves the Playtest of `vk_market_day` with the
> window open and the puppet being hit, and with the window folded (nine mutants, each caught):
>
> ```bash
> Godot --headless --path . res://Scenes/MapCreation/PlaytestCheck.tscn      # exit 0 = clean
> Godot --path . --resolution 1152x648 res://Scenes/MapCreation/PlaytestCheck.tscn -- --shots=/abs/dir   # playtest_stats.png, playtest_stats_minimised.png
> ```

## Caveats worth recording (symptom, rule, why) — for the lead to file in the topic skills

1. **`fableland-headless-checks` — a check that counts through the channel under test can pass by counting nothing.**
   Symptom (mutant M4): with `CueBus.TickLanded` silenced, "You take grew by the spikes' ticks (0 for 0 × 12)" held,
   because the ticks were counted from that same bus. Rule: count a premise through a channel of its own (the numbers
   the ticks show, the HP a burn costs), then assert the channel under test agrees with it. Why: 0 = 0 × 12.
2. **`fableland-headless-checks` (or `fableland-hud-ui`) — in a window, push a whole drag in one frame.** Symptom:
   the windowed run failed "a drag of its title bar moves it as far ((-16, -424))" — the window jumped to (0, 0); the
   headless run was green. Rule: push the press, the moves and the release with no frame between them; a pushed click
   is safe, its press carries its own position. Why: the system cursor's own motion events arrive between frames, and
   Godot routes every motion to the control that holds the mouse focus, so one real event mid-drag moves the window
   to wherever that cursor is (the same family as v0.13.5's "a pushed mouse loses to the real one").
3. **`fableland-dev-tooling` — a picture of a moment: pause the tree while the frames are drawn.** Symptom: the folded
   picture showed the puppet's green "+60": between the moment and the capture, ~9 s of game time passed and it
   recovered. Rule: pause the tree, wait the `FramePostDraw`s, capture, unpause (`PlaytestCheck.Shot`). Why: a window
   started in the background (`open -g`) is drawn seldom, while the main loop keeps stepping physics and process.
4. **`fableland-feedback-vfx-audio` — a tally never reads `hurt.tick`** (designed in). `hurt.tick` carries the damage
   since the last cue of its kind (at most one per 0.35 s), and its last share waits for the next tick of that kind;
   a "last 5 s" sum would miss it. Count ticks on `CueBus.TickLanded` (every tick, unmerged, raised by
   `HurtTickMeter.Add`) and hang effects on `hurt.tick`, never the other way round.
5. **`fableland-hud-ui` — a click on a window over a fight is also an Attack press** (designed in; mutant M7 proves
   the guard). Godot's `Input` singleton updates action states before the GUI sees the event, so
   `IsActionJustPressed("attack")` is true even when a Button took the left click, and a fighter on `PlayerControls`
   swings (beside the puppet, into the very numbers the window shows). Rule: a window over a fight says when the press
   is its own (`OwnsPointer`, set in `_Input`) and the host wraps the fighter's controls (`PointerGuardedControls`);
   its buttons take no keyboard focus (`FocusMode.None`: Space is Jump and a focused button's accept).
6. **`fableland-headless-checks` — headless, `GetViewportRect()` reads 1152 × 1152.** A check that asserts a place on
   the screen reads the viewport's size; it never assumes 648 (in a 1152 × 648 window the same rect is 648 tall).

## Noticed, not changed

- The Playtest shows **no HUD** at all — no HP gauge — so with the HP floor the player never sees their HP; "You take"
  shows the damage. Adding the HUD (or an HP row) is the owner's call.
- On a map whose spawn is in the bottom-left (`vk_market_day`), the window in its corner covers the fighter at the
  start; it can be dragged or folded (that is why the pictures walk into the market first).
- A normal fight has no fall-out-of-the-map rule either (a body falls on, below a map left open at the bottom); not
  touched, "a normal fight is unchanged".
- The boot-time "autoremapping" errors above, in every run.

## My choices (the owner's to change) — also marked "(mine; …)" in §7.1a

1. **Where the window rests:** the bottom-left corner, 16 px from both edges — the Playtest shows **no HUD** (it never
   instanced `Hud.tscn`), so the status cluster is not in that corner here. The window takes its clearance from its
   host (`BottomClearance`); its default, for a scene that shows the HUD, is just above the status cluster
   (`ClearOfHudStatusCluster`, 216 px). One line in the playtest moves it there.
2. **DPS** as defined above (burst, first-to-latest, at least 1 s, a burst ends after 10 s quiet).
3. **The 10 s clearing for every column**, not only You take.
4. **What "You deal" counts:** hits on the other side (whoever's — the game's own single-player rule) and burn ticks
   there; not the map's hazard or OnFire/Frozen/Toxic ticks on a foe.
5. **A fall** is a respawn: back at the spawn with full HP and the respawn's 2 s grace (it could keep its HP).
6. **The puppet:** 10,000 HP; stands where the fighter's feet are (also in the air); the same puppet moves when
   pressed again, keeping its HP and burn; burns at the crab's rate; the map does not touch it (no hazard, no OnFire,
   Frozen or Toxic) so its column is only the player's damage; it fills the player's ring as a foe does.
7. **A click on the window is not a swing** (the left mouse button is Attack): `PointerGuardedControls`.
8. The window's look: dark translucent panel, orange "You deal", red "You take", straw "Puppet takes"; numbers with
   thousands separators; DPS to one decimal.

## Not done, not verified

- **Not seen by a hand:** the tooltips (set on every row and header, never shown in a picture), the hover look of the
  buttons, the mouse cursor's move shape over the title bar, and a real mouse dragging the window in a live Playtest
  opened from the editor's ▶ Play. The check drives the real GUI path with pushed events, and the editor's own Playtest
  is opened by `CollisionOverlayCheck` (green), but nobody clicked through it by hand.
- **The pointer guard with a real mouse:** proven with a pushed press and `Input.ActionPress("attack")`, as the OS
  would set both; the step from a real button press to the InputMap's Attack is Godot's own and was not exercised.
- **Only Pomegraknight** fights in the Playtest, so only her kit was seen hitting the puppet (melee combo; her seeds
  and fire patches find it the same way, as a body on the Foes layer, but were not run against it). The other kits'
  projectiles were not tried on it.
- **A shield's share** (a hit counts after a shield, a tick before it) is untested: no Playtest fighter has a shield.
- **Resizing the game window** while the window is open: `SizeChanged` clamps it, by code; not exercised by the check.
- Nothing of this was merged, pushed, or written into `KNOWLEDGE.md`, the skills, `40-QA.md` or the version files
  (the lead's).
