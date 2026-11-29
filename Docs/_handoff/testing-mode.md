# Hand-off — `testing-mode` (the DIY fight mode, under DEBUG)

Branch `claude/upbeat-mccarthy-4d93f9`, cut from `main` at v0.13.2 (`2bbf5c6`). Commits are
unversioned; the integrator applies the version trio, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md`, `CLAUDE.md` and `AGENTS.md` from this file. `Docs/TestingMode.gdd` is the design and
the record of what was built.

## Where it stands (2026-11-30)

| Step | State |
|---|---|
| 1. Design | **done** — `Docs/TestingMode.gdd`; review page https://claude.ai/artifact/GK9T5SixPoAEsazRWatvfh. The owner's answers: Q1 by ruling (under DEBUG, no icon), Q2–Q6 "as recommended", plus "add a default setting is the last fight" and "the team build can be increased at most 5". |
| 2. Build v1 | **done** — the screen, the TEST button, the sandbox run, presets and the last fight; `TestingCheck` (89 checks, five mutants caught); the run, boss, flow and recruit checks pass; screenshots sent (`Docs/Art/Testing/captures/`). |

## What v1 is

- **Entry:** DBG on → **TEST** under SKIP (`DebugManager`). Opens `Scenes/Testing/TestingSetup.tscn`
  outside a run; refuses on a run's map / shelter / event / fight ("Save & Quit first"); reads
  **SETUP** in a test fight and goes back to the setup. `MenuController` is not touched.
- **The screen** (`Scripts/Testing/TestingSetupController.cs`): the fight (place, world, node level,
  band, goal, boss, map: dealt / picked / legacy, VOID drawing), the team (up to five, each with HP,
  ATK/DEF/max-HP bonuses, ult %, held item, mushroom, cooldowns), around it (day, foe level, seed,
  node id, backpack with enchant, realm law, zone 6: variant, gate/core, gravity, seals, Māra's
  powers). A summary line, notes (never blockers), the last test fight's result, FIGHT, Fight again.
  Presets (Save / Save as… / Delete) and **Last fight**, the default, in `user://testing/`.
- **The fight** is the run's: `RunState.BeginTestFight` builds a sandbox run and calls the handshake
  builder extracted from `BeginAdventure` (`BuildAdventure`, no change in behaviour), then writes the
  tester's choices over it (picked map, named boss, forced law, foe level). Every exit
  (`EndDay`, `EndRun`, `SaveAndQuit`, `ReturnToMap`, TEST/SETUP) lands on the unchanged setup.
- **Saves:** the run's one writer (`SaveActiveRun`) and one deleter (`EndRun`) refuse a sandbox at
  their top; the check holds the player's run in slot 2 and finds its file untouched.
- **The last fight:** each test fight, and in a debug build each fight a run enters
  (`RunState.RememberLastFight`), is saved as `user://testing/last_fight.json`; Testing opens on it.
- **The arena's only change:** `AdventureContext.FoeLevel` (0 = the rule) — the owner's Q2 answer.

## For the integrator

- **Version trio:** one bump for this landing.
- **`Migration.md` §0 line (suggested):** "Testing mode (DEBUG → TEST): any fight set up freely —
  place, boss, map, rules, zone 6, a team of up to five with their state, backpack, day, foe level,
  seed — and played as the run's own fight through its handshake, never saved, back to the setup
  after every way out; opens on the last fight (a run's too, in debug builds). `TestingCheck`."
- **`CLAUDE.md` / `AGENTS.md`, "Verify before committing":** add "for Testing, the sandbox run or
  the run's save/exit doors also the testing check, `res://Scenes/Testing/TestingCheck.tscn`".
- **`HANDOFF.md`:** Testing v1 is built; next candidates are the owner's to pick (below).
- **Docs written on this branch:** `Docs/TestingMode.gdd` (v1), `Docs/DEBUG_MODE.md` §12 (and TEST
  among DBG's gates), `Docs/Instructions/40-QA.md` (the testing check's paragraph).
- **Merges:** `RunState.cs` changed in `BeginAdventure` (the builder extracted), the six doors, the
  party cap; `DebugManager.cs` gained the TEST button; `GameManager.cs` one line (foe level);
  `CombatMapCatalog.cs` two methods; `CharacterController.cs` a named constant. No scene or data
  file of the game changed.

## Caveats for `KNOWLEDGE.md` (paste under "Caveats / gotchas", tag with the landing's version)

### A fight played through `RunState` outside a run must stop at the run's doors (designed around; Testing)
- **Hazard:** `SaveActiveRun` claims slot 1 whenever no slot is active, every goal resolution and
  day end checkpoints, and `EndRun` deletes the active slot. A feature that reuses the run's fight
  (Testing) would write into, or delete, the player's save.
- **Rule:** guard the doors themselves, at their top — the one writer (`SaveActiveRun`), the one
  deleter (`EndRun`), and every exit (`EndDay`, `ReturnToMap`, `SaveAndQuit`,
  `TryRecoverFromBossFailure`) — and have `NewRun` and a slot load clear the flag. Prove it with a
  real save in the scratch folder, held in memory, compared byte and time before and after.
- **Why:** the arena must not know it is in a test (it is the run's own fight); the run is the one
  owner of saving, so the guard belongs where saving is decided.

### Code that walks the overworld on a fight's result must ask for the overworld first (designed around; Testing)
- **Hazard:** `OnCapitalWon` → `UnleashClaw` walks `Graph.Nodes`. A sandbox run (and any run state
  without a map) has `Graph == null`; a held Claw at a test's 4-1 would have thrown.
- **Rule:** an effect that changes the overworld asks `Graph != null` before it starts; with no
  overworld it does nothing (the Claw: nothing to crack).

### An `OptionButton` widens to its longest entry (designed around; the Testing screen)
- **Hazard:** `fit_to_longest_item` is on by default, so a dropdown of 47 map names ("… · Wulin ·
  claim, protect, destroy, slaughter") sets its column's minimum width to the longest — wider than
  the window.
- **Rule:** in a column, `FitToLongestItem = false`, `ClipText = true`, `TextOverrunBehavior =
  TrimEllipsis`, `SizeFlagsHorizontal = ExpandFill` (`TestingSetupController.NewOptions`).

### A `SpinBox` rounds its value to its step — a 0.05 step turned gravity ×0.64 into ×0.65 (found in a capture; the Testing screen)
- **Symptom:** the Void Frontier's gravity, set to 0.64 (two gates won: 0.8 × 0.8), showed as 0.65 in
  the Testing screen; the next edit of any field would have saved 0.65.
- **Rule:** a box's step is its precision. Give a value the precision it really takes (the gravity
  ladder: three decimals, step 0.001) and move the arrows by `CustomArrowStep`. Read a shown setup
  back from the controls in the check (`TestingSetupController.ReadBack`): showing must not edit.
- **Why:** the same lesson as the map dialog that could not show "*" (v0.10.7): a control that
  cannot hold a value changes it silently on the next Apply.

### The debug overlay's DBG / SKIP / TEST column covers a page's right edge (found in the first capture; the Testing screen)
- **Symptom:** the first capture of the Testing screen had DBG*, SKIP and TEST over its third
  column's dropdown arrows and the backpack's Enchanted box.
- **Rule:** a full-screen page built while DEBUG may be on leaves the right ~76 px free (the
  buttons sit `BtnW + BtnMargin` = 66 px from the edge, centred vertically).

## Noticed, not changed (follow-ups)

- `Docs/DEBUG_MODE.md` §1 and §9 still say "all 13 catalog items"; `ItemCatalog` has 14.
- An ordinary goal at LV4 or LV6 takes LV1's mission numbers (`MissionTable`'s default arm):
  harmless in a run, visible in Testing (the screen notes it).
- The owner's Q3 answer left "a no-extra-foes switch" as the first thing worth adding beyond what a
  run can produce.
