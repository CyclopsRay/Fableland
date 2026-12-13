# exp-practice — Practice opens on a list of battles (hand-off notes)

Branch `worktree-agent-a61f92c45d87ccb97`, on top of `fe95c89` (v0.22.1). No version bump (the lead's).
Session of 2026-12-13.

> The owner (2026-12-13, item 5): "5. In the practice, generate some presets, like the boss fight, and
> assign the players some reasonable build up, so they can open and edit. So instead of directly go to the
> editor page, now first is a list of preset battles."

## State

- [x] Design and code — builds 0 errors, 0 warnings.
- [x] Eleven shipped battles in `Data/Practice/`.
- [x] `TestingCheck` extended — green headless (467 checks, ~25 s on a quiet machine) and in a window (pictures looked at).
- [x] `MainPageCheck` (again at the end), `HudCheck`, `GameStartCheck` (at `5078a57`; later commits touch only
      Testing files) — green.
- [x] `Docs/TestingMode.gdd` (header, brief 7, §4, §5, §6, §8, §9, §10, Q5, decisions), `Docs/MainPage.gdd`
      §5, §6 and decisions, `Docs/DEBUG_MODE.md` §12.
- [x] Ten deliberate breaks, each caught by a line that names its rule (below).

## What is built

**The flow** (`TestingMode.gdd` §5): title page —Practice icon / TEST under DBG→ **practice list** —Edit→
**editor page** (the old Testing screen). The list's Fight plays a battle at once; every way out of a fight
comes back to the editor page on that battle (today's rule, kept — my choice, below). The editor page's
Back returns to the list; the list's Back to the title page. Both Backs clear the sandbox (`LeaveTesting`).

**`Data/Practice/*.json` (new)** — eleven shipped battles, one file each, in `TestSetup`'s own JSON shape
(the shape `TestSetupStore` writes a player's preset in: PascalCase, enums as names, plus `Name`), listed
in file-name order. Properties left out take their defaults (cooldowns 0, no mushroom, the world's law).

**`Scripts/Testing/PracticePresets.cs` (new)** — `Battles()` (the list in order: shipped, the player's
own by name, the last fight if any, a new battle), `Shipped(problems)` (strict), `ReadStrict(text, problems)`
(unknown key, wrong type, enum as a number, comment, trailing comma, null, or a value `Clamp` would change
→ refused), `Problems(setup, maps)` (ids no table knows, a map not shipped / not made for the fight / not
the variant's fixed core arena, legacy arena, forced law, node id, a seed not of a run's shape, more than 3
fighters, an outer battle drawn VOID-touched), `LineOf` (who vs whom, where, day and foe level, made from
the setup), `MapServes` / `MapMismatch` (the deal's rule for a picked map, shared with the editor page's
note), `BossOf`, `FoeLevelOf`, `WorldName`. Writes nothing.

**`Scripts/Testing/PracticeListController.cs` + `Scenes/Testing/PracticeList.tscn` (new)** — the list,
built in code in the editor page's style: a top bar (PRACTICE, a hint, Back), the last practice result,
then a scrolling list in four sections (SHIPPED BATTLES, YOUR BATTLES, THE LAST FIGHT, A NEW BATTLE; an
empty one says so). A row: the team's faces (room for five), for a realm boss "vs" and the boss's face
(the hero's, flipped left, `BossLook` shade), the name, the line, Fight, Edit. Esc = Back. Read-only API
for the check: `Rows` (battle, title, line, faces, boss face, buttons), `Scroll`, `BackButton`, `Problems`.

**`TestingSetupController` (the editor page)** — no Preset dropdown; a line beside PRACTICE says what is
edited (shipped / yours / the last fight / a new battle). Save follows `TestingSession.Source`: over the
player's own; otherwise a name is asked (a shipped battle's name prefilled) and the copy becomes the
player's own, edited from then on. Delete only for the player's own. Back → the list. Node names for
tools: `Day`, `Save`, `SaveAs`, `Delete`, `Back`, `Fight`, `Origin`, the dialog `PresetNameDialog` with
its `PresetName` line edit.

**`TestSetupStore.cs`** — `PracticeSource` { New, Shipped, Mine, LastFight }; `TestingSession.Source`,
`TestingSession.Open(setup, source, name)`; `Clear()` resets the source.
**`TestSetup.cs`** — `TestSetup.Mushrooms` (the dropdown's list, now shared with the strict reader).
**`RunState.Sandbox.cs`** — `PracticeScenePath` (the list). `TestingScenePath` stays the editor page:
every way out of a fight still goes there.
**`MenuController.cs`** — the Practice icon opens `PracticeScenePath`.
**`DebugManager.cs`** — TEST opens the list; does nothing on either practice page; tooltip reworded.
**`MapEventRunner.cs`** — frees its tsunami probe whatever its type (a bug found by this check's log: one
Area2D leaked a fight on Sunset Beach; see the caveat below).
**The editor page's map note** — judged by `PracticePresets.MapServes`, the deal's own rule shared with the
strict reader: a zone-6 gate on an ordinary map (the Ferryman on Sunset Beach) was told "not made for Boss,
missing goal markers fall back to open ground", though a run deals every gate an ordinary map; the
Unwritten's fixed floor would have been told the same. Found in the picture of the Ferryman's editor page.
The check now asserts that no shipped battle raises a note on the editor page.
**`TestingCheck.Shot`** — waits for four drawn frames for at most 3 s and says when it took no picture: a
windowed run stalled for minutes when its window was hidden behind another (a hidden macOS window draws no
frame, so `FramePostDraw` never comes).

## Files touched

| File | Change |
|---|---|
| `Data/Practice/01_…11_*.json` | new — the shipped battles |
| `Scripts/Testing/PracticePresets.cs` (+`.uid`) | new |
| `Scripts/Testing/PracticeListController.cs` (+`.uid`), `Scenes/Testing/PracticeList.tscn` | new |
| `Scripts/Testing/TestingSetupController.cs` | the editor page: origin line, Save rules, Back to the list |
| `Scripts/Testing/TestSetupStore.cs`, `Scripts/Testing/TestSetup.cs` | `PracticeSource`, `TestingSession.Source/Open`; `TestSetup.Mushrooms` |
| `Scripts/Run/RunState.Sandbox.cs` | `PracticeScenePath` |
| `Scripts/Menu/MenuController.cs`, `Scripts/Debug/DebugManager.cs` | the icon and TEST open the list |
| `Scripts/MapCreation/Runtime/Objects/MapEventRunner.cs` | the probe leak |
| `Scripts/Testing/Dev/TestingCheck.cs` | the entry, §2b the list, the last fight through the list |
| `Scripts/Menu/Dev/MainPageCheck.cs` | the list's and the editor page's scene paths |
| `Docs/TestingMode.gdd`, `Docs/MainPage.gdd`, `Docs/DEBUG_MODE.md` | the design |
| `Docs/_handoff/exp-practice.md` | this file |

## Checks (result lines)

| Check | Result |
|---|---|
| `res://Scenes/Testing/TestingCheck.tscn` (headless) | `TestingCheck: OK (467 checks)`, exit 0; ~25 s on a quiet machine (135 s under the other agents' load); the list opens in 130–180 ms |
| the same in a window, `-- --shots=…` | `TestingCheck: OK (455 checks)` |
| `res://Scenes/Dev/MainPageCheck.tscn` | `MainPageCheck: clean`, exit 0 |
| `res://Scenes/Dev/HudCheck.tscn` | `HudCheck: OK (360 checks)`, exit 0 |
| `res://Scenes/Run/GameStartCheck.tscn` | `GameStartCheck: OK (858 checks)`, exit 0 |
| BalanceCheck, DictionaryCheck | not run: no data they cover was added (`Data/Practice` is neither) |

Pictures (window, 1152 × 648), in the scratch folder
`/private/tmp/claude-501/s/183330868486/scratchpad/agents/practice/shots3/` (the final run; `shots/` and
`shots2/` hold earlier ones): `practice_list_first_visit.png` (no battles of the player's own yet),
`practice_list.png` (top), `practice_list_end.png` (scrolled to the end: the player's two, the last fight, a
new battle), `practice_editor_from_preset.png` (Edit on BOSS Pomegraknight),
`practice_editor_longest_name.png` (the Ferryman: the longest name, no note), `practice_save_own_copy.png`
(Save on an edited shipped battle), `practice_editor_after_a_fight.png`. (The last change after them: the
origin line's wording "— shipped: Save keeps your own copy", shorter so the longest name fits.)

## My choices, for the owner

All marked *(mine; the owner's to change)* in `TestingMode.gdd`.

1. **Where and what shape:** `Data/Practice/`, one file per battle in `TestSetup`'s own JSON shape, listed in
   file-name order, read strictly.
2. **Which battles** (eleven; table in `TestingMode.gdd` §6.2):
   1. BOSS Pomegraknight · the home capital — Pomegraknight alone (ATK +10, Pome's Bravery, ult 30 %) vs BOSS
      Pomegraknight, The Royal Garden, day 7 (foe LV1): a run's home capital, a mirror.
   2. BOSS PumpKing · his castle — Cleopastar (Yukai's Rope, ult 40 %) and Pomegraknight (Pome's Bravery, 20 %),
      ATK +10, DEF +10, vs BOSS PumpKing, PumpKing's Castle, day 15 (LV2).
   3. BOSS Cleopastar · the Starfield — PumpKing (FanChen's Heart) and Pixolotl (Yukai's Rope), ATK +10,
      DEF +20, ult 30 %, vs BOSS Cleopastar, Starfield · Boss Arena, day 18 (LV2).
   4. BOSS Pixolotl · the Forgotten City — Sifu Pangda (Kashaya, 50 %), Cleopastar (Yukai's Rope, 20 %),
      Pomegraknight (Pome's Bravery), ATK +20, DEF +20, max HP +10, vs BOSS Pixolotl, day 27 (LV3).
   5. The Ferryman · the Void Frontier's first gate — Pomegraknight, Cleopastar, PumpKing, ATK +30, DEF +30,
      max HP +20, TwistedReality in the pack, gravity ×1.00, on Sunset Beach VOID-touched, day 41 (LV7).
   6. The Unwritten · the core — Pomegraknight, Cleopastar, Pixolotl, ATK +40, DEF +30, max HP +30,
      TwistedReality, gravity ×0.704 (two gates won, one lost), Starfield · Sea Level, day 44 (LV8).
   7. Māra · Avīci's core — Pixolotl, PumpKing, Sifu Pangda, ATK +40, DEF +30, max HP +30, TwistedReality;
      Greed, Anger, Pride sealed in Māra, Doubt 1 in you; Loong's Nest · Boss Arena, day 44 (LV8).
   8. Collection · the first landing — Pomegraknight alone with Pome's Bravery, Harbour Quay, VK LV1, day 2.
   9. Protect · the Starfield's low ground — Cleopastar (FanChen's Heart) and Pomegraknight, ATK +10,
      Starfield · Low Ground, SL LV2, day 12.
   10. Destroy · the Lava Wheel — PumpKing, Pixolotl, Cleopastar, ATK +20, DEF +10, The Lava Wheel, KH LV3, day 22.
   11. Slaughter · the Bamboo Sea — Sifu Pangda (Kashaya) and Pomegraknight, ATK +10, DEF +10,
       Wulin · Bamboo Sea Pagoda, BM LV2, day 19.
   Not shipped: the stand-in capitals (TD, PL, BM: BOSS PumpKing on another arena) and the other gates.
3. **The rules a shipped battle keeps:** at most 3 fighters (a run's cap), the day's foe level, its own
   picked map, a realm boss's team without the boss's own hero except at a home capital (documented, not
   checked: a setup has no home world).
4. **The line** is made from the setup, not written by hand; a realm boss's row shows its face turned left in
   the boss's shade; zone 6's bosses have no face yet.
5. **After a fight started on the list: the editor page on that battle** (today's rule kept): the pause menu's
   "Back to the setup" and SETUP stay true, the editor page holds the result and Fight again, one Back
   reaches the list.
6. **The editor page lost its Preset dropdown**: a line says what is edited; Save follows it; a shipped
   battle's Save asks for a name (its own prefilled) and keeps the player's copy.
7. **A new battle** has Fight too (it plays the default setup), like every row.

## QA-manual entry (text for `Docs/Instructions/40-QA.md` §2, the lead's to place)

> **Practice / Testing** — `res://Scenes/Testing/TestingCheck.tscn`, headless, exit 0 = clean (~467 checks,
> ~24 s). Run it for Testing, the sandbox run, the run's save and exit doors, **the practice list, its shipped
> battles (`Data/Practice`) and the editor page**. Besides the fights of v1 it checks: the Practice icon and TEST
> open the practice list; every shipped battle reads strictly and is one a run could meet; the rows, their
> order, lines and faces; the list fits 1152 × 648 and scrolls; Edit opens every battle unchanged and the
> editor page's Back returns to the list; an edited shipped battle is saved as the player's own and the shipped
> folder is untouched; Fight plays every shipped battle for real (boss, map, team, build, zone 6's rules) and
> comes back to the editor page on it; the list's Back returns to the title page. With `-- --shots=/abs/dir` in
> a window it saves the list (top, end, first visit) and the editor page opened from a battle and after a fight.
> A new shipped battle needs no code: add `Data/Practice/NN_name.json` and run this check.

## Caveats worth recording (symptom, rule, why) — the lead's to file

1. **(fableland-maps or fableland-godot-csharp) A probe freed only when it is the type you hoped for leaks
   when it is not.** Symptom: `TestingCheck` ended with "1 ObjectDB instance was leaked … Leaked instance:
   Area2D" (and an orphan `TsunamiHazard` name) once its practice list fought on Sunset Beach.
   `MapEventRunner.Attach` did `if (wave.Instantiate() is Hazard probe) { …; probe.Free(); }`, and the tsunami
   is an `Area2D`, not a `Hazard`: the instance was never freed, one per fight on every map with a tsunami
   event. Rule: keep what `Instantiate()` returns in a variable and free it whatever it turns out to be; test
   its type separately. Why: a pattern match that fails also skips the cleanup inside its block, and nothing
   warns — only `--verbose` at exit names the class.
2. **(fableland-headless-checks) A check that fights more maps finds what other checks' maps never showed.**
   The leak above was there since the map event runner existed; no check fought Sunset Beach to the scene's
   end. Read a check's exit lines too (leaks, orphans), not only its result line, when it starts touching new
   content.
3. **(fableland-hud-ui) A list built from data names what it is from the data.** The row's line is made from
   the setup (`PracticePresets.LineOf`), so an edited or a player's battle never shows a stale hand-written
   line; the check holds that each line names the team, the boss and the map.
4. **(fableland-dev-tooling or fableland-headless-checks) A hidden window draws nothing: bound every wait for
   a drawn frame.** Symptom: a windowed `TestingCheck -- --shots=…` sat at 2 % CPU for six minutes after
   "practice list opened"; the run before it, with the window in view, took 29 s. Rule: in a windowed
   capture wait for `FramePostDraw` through an awaiter polled on process frames with a real-time limit
   (`TestingCheck.Shot`: four frames or 3 s, then a line saying no picture was taken), never a bare
   `await ToSignal(RenderingServer.Singleton, FramePostDraw)`. Why: macOS reports a window behind others as
   occluded and Godot skips drawing while no window can draw; process and physics frames go on, so only
   the draw signal is missing — the same family as "never await a frame signal headless".
5. **(fableland-hud-ui) A rule that two screens judge by must live in one place.** Symptom (from a picture):
   the editor page told the Ferryman's gate on Sunset Beach "not made for Boss: missing goal markers fall
   back to open ground" — it judged a zone-6 fight's map by its effective goal (Boss), while the deal gives a
   gate an ordinary map. Rule: the editor's note and the shipped battles' strict reading both ask
   `PracticePresets.MapServes`; the check asserts no shipped battle raises a note. Why: the editor had its own
   copy of half the deal's rule, written before zone 6's gates became boss fights on ordinary maps.
6. **(fableland-hud-ui) A dialog's title is one line in its title bar: keep it short.** The Save dialog's
   "Save your own copy (the shipped battle stays as it is)" was cut to "…st…" at 380 px; the title is now
   "Save your own copy" and the explanation a label above the name.

## Deliberate breaks (each made, rebuilt, seen failing by name, restored)

Run by a script in the scratch folder (`…/agents/practice/mutate.py`): one replacement written into the file,
a rebuild for code, `TestingCheck` headless, the text written back (a new date), `git checkout Data/Practice`
after each; the data break ran first, on the clean build; a clean build after the run, then the clean check
twice (`TestingCheck: OK (455 checks)` both times; 467 since M8 and M9's assertions). All ten killed, each by
a line that names its rule:

| # | Break | Killed by |
|---|---|---|
| D1 | `05_gate_ferryman.json`: a fighter's `HpPercent` 140 | "a shipped battle does not load strictly — …05_gate_ferryman.json: a value is out of its range or empty (Clamp would change it): …HpPercent:140… reads in range as …HpPercent:100…"; "10 of 11 shipped battle file(s) loaded"; "no shipped zone-6 gate" |
| M1 | TEST opens the editor page (`DebugManager`) | "TEST under DBG on the title screen did not open the practice list" |
| M2 | the Practice icon opens the editor page (`MenuController`) | "the Practice icon did not open the practice list" |
| M3 | the list leaves out the player's own battles (`PracticePresets.Battles`) | "the rows are [Shipped:… ]" (no `Mine:` rows); "the player's battle is not the one saved"; "the player's copy is not on the list" |
| M4 | the editor page's ATK box stops at 30 | "the editor page's controls cannot hold 'The Unwritten · the Void Frontier's core' — read back, it is …" (and Māra's) |
| M5 | Save on a shipped battle writes over its file | "Save on an edited shipped battle did not ask for a name of the player's own"; "an edit wrote a shipped battle's file"; "the shipped battle no longer reads as it shipped" |
| M6 | the editor page's Back goes to the title page | "Back from the editor page did not return to the practice list" |
| M7 | the shipped battles listed by name, not by file | "row 1 is res://Data/Practice/03_boss_cleopastar.json, not the file 01_boss_pomegraknight.json" (…) |
| M8 | the editor page judges a picked map by the fight's effective goal again (the old note) | "the editor page warns about the shipped battle 'The Ferryman · the Void Frontier's first gate': Note: Sunset Beach is not made for Boss: …" (and the Unwritten's) |
| M9 | the map rule lets a boss arena hold a zone-6 gate | "the map rule does not deal as a run deals (a gate an ordinary map, the Void Frontier's core its floor, a capital a boss arena)" |

M7 also tripped two premises of the strictness probes (they read the list's first battle then); they now read
the first file directly, so a list-order bug no longer disturbs them. M8 and M9 were run after the map rule
was shared (467 checks), each followed by a clean build.

## Not done, not verified

- Gamepad/keyboard: the list gives its first Fight focus, but moving through the rows with a gamepad was not
  tried.
- The list was looked at only at 1152 × 648 (no other window sizes).
- A real player's flow in a release (non-debug) build was not run; the shipped files are read through
  `res://` (`FileAccess`/`DirAccess`), so an export must include `Data/Practice/*.json` like `Data/Balance`.
