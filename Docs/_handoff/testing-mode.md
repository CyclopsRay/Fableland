# Hand-off — `testing-mode` (the DIY fight mode, under DEBUG)

Branch `claude/upbeat-mccarthy-4d93f9`, cut from `main` at v0.13.2 (`2bbf5c6`). Commits are
unversioned; the integrator applies the version trio, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md`, `CLAUDE.md` and `AGENTS.md` from this file.

## Where it stands (2026-11-30)

| Step | State |
|---|---|
| 1. Design | **done, sent** — `Docs/TestingMode.gdd` (DRAFT): every parameter a real fight reads, found in the code (§3); the screen (§4, sketch `Docs/Art/Testing/testing_setup_sketch.svg` / `.png`); the flow through the run's own handshake and back (§5); presets (§6); save safety (§7); the build and the check (§8, §9). Review page: https://claude.ai/artifact/GK9T5SixPoAEsazRWatvfh (version 2). Q1 settled by the owner's ruling, relayed 2026-11-30: the entry is under DEBUG (a TESTING button under DBG, §5.1). **Waiting for the owner's answers to Q2–Q6.** |
| 2. Build v1 | not started — on the owner's OK |

## The questions (the GDD's §11, each with a recommendation)

1. ~~Where Testing opens~~ — **settled**: under DEBUG mode, no icon of its own (the owner's ruling). The design's entry: a TESTING button under DBG, beside SKIP, while debug is on; it refuses during a run.
2. "Tier": node level LV1–6 or foe level 1–8? A direct foe-level setting apart from the day?
3. Things no run can change (foe mix, boss HP, timers, stats): in v1, or left to the tuning overlay?
4. After a fight: setup unchanged (recommended) or carry the aftermath?
5. Built-in presets, or the owner's own only?
6. Keep the key-4 page's staged boss / zone-6 fights?

## For the integrator

- Nothing to land yet beyond the doc and the sketch. When v1 is built, `Docs/DEBUG_MODE.md` gets a
  Testing section and `40-QA.md` §2 a line for `Scenes/Testing/TestingCheck.tscn` (both written on
  this branch then).
- The entry follows the owner's ruling (`Docs/MainPage.gdd` §5b, §9): a TESTING button on the DBG
  overlay (`DebugManager`), so it is the same on today's menu and on the new main page.
- `MenuController` is not touched, so v1 does not overlap the save-list session or the main page
  build.

## Found in the code while inventorying (no change made)

- `RunState.SaveActiveRun` claims slot 1 whenever no slot is active, and `EndRun` deletes the
  active slot — any feature that plays a fight through `RunState` must guard both (the GDD's §7).
- `DEBUG_MODE.md` §9 says "all 13 wonder items"; `ItemCatalog` has 14 entries now.
- An ordinary goal at LV4 or LV6 takes LV1's mission numbers (`MissionTable`'s default arm);
  harmless in a run (those levels are boss-only), visible in Testing.
