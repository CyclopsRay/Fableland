# Hand-off — `fix-lives`: a run's hearts (what a fall in a fight costs)

Branch `worktree-agent-a3cb8b0737270e04d`, on top of `b9d83415` (v0.22.10). No version bump (the lead lands it);
where a doc needs a version it has the date, 2026-12-14. The owner, 2026-12-14, in the order it was said:

> 2. When the game just begin the player should have 3 lifes

Asked what losing one does:

> 1. if the player is killed during the fight and there still remain hearts, it will be returned to the last
> position of the map and the stamina to reach this point is returned (as if everything related to this fight
> didn't happen, but the player lose a heart. The player can also esc and restart the level, which will not cost a
> heart.

Status: **see §9** (kept current; the last section says what is not done).

## 1. The rules as built

- **A run begins with three hearts** (`RunState.Hearts`), a stock for the whole run, saved with it
  (`RunSaveData.Hearts`, appended, nullable: no save-version bump). The starting number is a story's number,
  `lives.hearts` in `Data/Balance/Shared/Story.json` (3), read through `StoryNumbers.Lives` (`LivesNumbers`, validated
  1 to 9). **No story's own file was changed**: all five inherit the three; a story's file may give fewer (or more)
  with one key. A save from before hearts names none and loads with its story's starting number.
- **A heart is a life (mine; the owner's to change).** Three hearts = three lives: a fall with more than one heart
  left costs one and wakes the player on the map; the fall that takes the last heart ends the run as every fall did
  before. (The other reading — three spare hearts, the fourth fall fatal — would leave a living player with an
  empty row of hearts.)
- **A fall with a heart to spare costs that heart and nothing else.** The run goes back to the checkpoint
  `CheckpointBeforeFight` wrote before the step into that fight — position, the stamina of before the step (so the
  step's own cost is back), HP, items, cooldowns, ammo, ult rings, cores, the day: the node unbeaten and unvisited,
  nothing won or spent in the fight kept. The heart is written to the slot **the moment the fall is final**, before
  the fall's beat, so no quit, crash or reload gives it back. After the beat (1.2 s) the map opens.
- **Esc can restart the level, costing no heart.** The fight's pause menu offers "Restart the level" ("This fight
  begins again from its start, as you came into it. It costs no heart.") while the fight is undecided and the
  fighter stands. It is not offered in a fall's beat (the pause menu does not open at all there), nor once the goal
  has resolved (won, or a failure the run survives).
- **The hearts are shown**: the fight HUD's row (`LivesHearts`, top left: full for a heart left, empty for one lost)
  shows the run's count of the story's number; the map has the same row top right, under the version. The fall's
  beat says "You fell. / A heart is lost: 2 of 3 left." (a BOSS's timer: "Time ran out. / …"); the last heart's beat
  "You fell. / The last heart is lost."; after the return the map's toast says "A heart is lost: 2 of 3 left. You
  wake where you stood before the fight, as if it had not happened."
- **A heart is never won back** (not asked: no). No source of hearts exists; every restore of a snapshot (the
  return, a restart, TwistedReality's rewind) keeps the live count.

## 2. How the return and the restart use the checkpoint

- `CheckpointBeforeFight(nodeId)` (called before a step into a fight, by the map, by `TryCrossEidolonShelter` and by
  `BeginAdventure` for any other way in) now builds the save once, writes it, and **holds a deep clone of what it
  wrote** (`_beforeTheFight`, with its nested morning checkpoint). Nothing the fight does touches that clone.
- **The return** (`RunState.LoseAHeart`, then `ReturnAfterAFall`): at the fall, `Hearts--`, the clone's `Hearts` is
  set and the clone is written to the slot; the run in memory stays the fight's for the beat. After the beat the
  clone is hydrated (`HydrateSave`, the same path a load takes), the live heart count kept, and the map opens. This
  is the checkpoint, not an undo list: whatever a fight can change in the run (cores credited at pickup, a mushroom
  eaten, a DD let go, a phantom's step, a Blessing spent by a crossing, HP written back by a Tab switch) is undone
  because the whole run is the checkpoint's again.
- **The restart** (`RunState.TryRestartFight`): the arena notes the run as it stands on its first frame
  (`NoteFightBegins`, from `GameManager._Ready` before anything of the fight touches the run) — the checkpoint plus
  the step itself (the stamina it drained, the node visited, a phantom's touch, and, across an Eidolon bridge, the
  Blessing spent and what it gave, which the shelter applies after the crossing). A restart hydrates that, puts the
  same `AdventureContext` back and opens the arena again. It writes nothing: the slot still holds the run from
  before the step, so a quit from a restarted fight wakes there, as from any undecided fight.
  - **The same seed** (mine): the arena's streams are the run's seed's for the node (`Rng.Sub("arena:" + nodeId)`),
    and the handshake is the same object, so the restart deals the same map, mission and foes in the same order. A
    restart is "the level again", not a reroll to shop for an easier fight. Combat is not frame-deterministic, so it
    differs as soon as the player plays differently.
  - **The mission's timer** (mine): starts over, full, after the opening countdown — the fight from its start.
  - **What the fight had already written** (mine): nothing of the attempt is kept — cores picked up, wounds, items
    used or eaten, cooldowns, ammo, ult charge, a DD let go — and nothing is written to the slot.
- The arena hands the run back (`_handedBack`) before a restart, a heart's return and TwistedReality's rewind, and
  then stops touching the run: until then its `_Process` would tick a benched fighter's cooldowns, for one frame,
  in the run just restored. During any fall's beat (`_dying`) the arena now holds still (no spawn, switch, item or
  clock).

## 3. The edges (each mine; the owner's to change)

| Edge | Decided |
|------|---------|
| A BOSS's timer running out (was "immediate death") | **A fall like any other**: with a heart to spare it costs that heart and wakes the player on the map before the step; on the last heart TwistedReality may rewind, else the run ends (`RunEndKind.BossTimer`). |
| A fall in a zone-6 fight | An ordinary zone-6 fight (and the LV6 core, which "kept permadeath") spends a heart like any fight. |
| A zone-6 mini-boss (LV5) | **Its own rule stands and costs no heart**: falling to it, or its timer, is the defeat the run survives (25 % HP floor, the variant's penalty, sent back). It already has a price; charging a heart too would pay twice. |
| The VOID taking the node the player stands on | **The run ends, whatever the hearts**: the ground is gone and a heart cannot give it back. Unchanged. |
| A fall in a fight entered from an Eidolon Shelter's crossing | Back on the shelter, its Blessing unspent, nothing it gave (the crossing writes the run before it spends the Blessing). One heart fewer. A restart keeps the crossing and what it gave. |
| A fall in a fight entered from the ship's landing | Back aboard the moored ship with the step's stamina; the landing stays (it was saved at the click, before the step). |
| A fall in the fight entered by the step across the singularity | Before the crossing, the outer ring as it was: the crossing is part of the step (a quit there already woke so). |
| The Testing sandbox, Practice, the editor's Playtest | **Unchanged** (no run): a Testing fight's run has one heart and ends at the first fall; no restart is offered there; the debug arena keeps its own three lives and respawns. |
| What a boss's fight keeps of a first attempt | **Nothing**: the boss whole again, its clock full, the node unbeaten, the same seed. |
| TwistedReality | It takes a boss's kill only when that fall would end the run (its own words: "a terminal failure"): with a heart to spare the heart pays. When it fires, the run rewinds to its morning and keeps the hearts it has (the morning's count is never given back). |
| A heart won back | **Never** (not asked). |

## 4. Files

- `Data/Balance/Shared/Story.json` (`lives.hearts` 3), `Scripts/Data/Numbers/Stories/StoryNumbers.cs` (`LivesNumbers`).
- `Scripts/Run/RunState.Hearts.cs` (new): the count, the held checkpoints, `LoseAHeart`, `ReturnAfterAFall`,
  `NoteFightBegins`, `TryRestartFight`.
- `Scripts/Run/RunState.cs`: `CheckpointBeforeFight` holds what it writes; `NewRun`, `HydrateSave`, `BuildSaveData`
  carry the count; the checkpoints are forgotten at a load, a quit, a resolution, a day's end, the run's end;
  TwistedReality keeps the hearts. `RunState.Sandbox.cs`: a Testing run has one heart.
- `Scripts/Run/SaveGameService.cs`: `RunSaveData.Hearts` (nullable, appended), in the round-trip self-test.
- `Scripts/Orchestration/Arena/GameManager.cs`: the hearts on the HUD, the fall, the boss timer, the beat, the
  restart, the hand-back.
- `Scripts/UI/PauseMenu.cs` (the optional restart button and its note), `Scripts/UI/Hud.cs` (`BannerText`, read-only),
  `Scripts/Map/MapController.cs` (the hearts row, the toast after a return).
- `RunState.HydrateSave` (a fix found on the way): the item-instance count is set back once, before the held and
  the backpack's items are counted (§8a, caveat 1).
- Checks: `Scripts/Run/Dev/GameStartCheck.cs` (its last fall moved into the hearts walk; `Shot` bounded),
  `GameStartCheck.Hearts.cs` (new), `RunWalkCheck.cs` (the gates' and the core's hearts), `FlowCheck.cs` (the Feather
  keeps the hearts; one item count after a load), `Scripts/Menu/Dev/SaveBookCheck.cs` (an old page plays with three),
  `Scripts/UI/Dev/HudCheck.cs` (the run's rows; a no-run fight's own lives).
- Docs: `NODES.gdd` §2.2 (rewritten: the owner's words, the rules, the edges), §2.3, §3.3, §4.5, §7.2, §7.5, §10,
  §11.1, §11.5; `HUD.gdd` §4, §6; `Gameplay.gdd` (the death row, the failure states); `Zone6.gdd`, `MapGDD.md`,
  `FOES.gdd`, `ITEMS.gdd` §7.12, `TestingMode.gdd` §5.3, `DEBUG_MODE.md` §6 kept true.

## 5. Checks and result lines

On the last commit's build, one after another, headless, `HOME` a scratch folder, the slots redirected by each check
(never the owner's `user://`):

- `GameStartCheck: OK (1010 checks)` (935 before; also green in a window with `--shots`, the pictures of §5a)
- `FlowCheck: OK (119 checks)` (four new: the Feather keeps the hearts, two premises, one item count after a load)
- `RunWalkCheck: OK (2089 checks, 7 worlds)`
- `SaveBookCheck: OK (119 checks)`
- `HudCheck: OK (362 checks)` (360 before)
- `RecruitShelterCheck: OK (4996 checks)`, `Zone6Check: OK (115 checks)`, `RealmCheck: OK (44 checks)`
- `TestingCheck: OK (468 checks)` (one new: a practice fight keeps one heart and offers no restart), `PlaytestCheck: OK (60 checks)`
- `BossFightCheck: OK (763 checks, 16 boss(es))` — alone; in the batch, under other sessions' load, it failed once on
  the line the brief names as load-sensitive ("her fight on The Royal Garden: … slash 0, blush 1, tornado 1")
- `BossAggressionCheck: OK (98 checks, 16 boss(es))`, `MainPageCheck: clean`, `BalanceCheck: OK (332 checks, 53 files)`,
  `DictionaryCheck: 60 entries …; 3073 checks, 0 errors, 0 warnings — PASS`, `FeedbackCheck: OK (248 checks)`,
  `AudioCheck: OK (1283 checks)`, `VfxCheck: OK (1879 checks)`
- `dotnet build`: 0 warnings, 0 errors. Logs: `/private/tmp/claude-501/s/183330868486/scratchpad/agents3/lives/logs/`.

## 5a. Pictures (windowed, 1152 × 648, GameStartCheck `-- --shots=…`)

In `/private/tmp/claude-501/s/183330868486/scratchpad/agents3/lives/shots/`:
`lives_hud_three.png` (a fight's HUD, three hearts full), `lives_fall_beat.png` (the fall with hearts left: "You
fell. / A heart is lost: 2 of 3 left.", two full, one empty), `lives_map_return.png` (the map after the return: the
player aboard the ship, stamina 4/5, the cores of before, two hearts of three top right, the toast saying what
happened), `lives_pause_restart.png` (the pause menu in an undecided fight: Restart the level, its note, then Leave
the fight & Quit).

## 6. Deliberate breaks

Each applied alone, built, its check run, the source put back with `git checkout` and built again (runner in the
scratch folder, `mut/run.sh`). Every one failed its check on the line that names its rule:

| # | Rule broken (one line) | Check | The line that caught it |
|---|------------------------|-------|-------------------------|
| M1 | the heart is not written at the fall (`LoseAHeart` skips its `TryWrite`) | GameStartCheck | "in the fall's beat the slot must hold two hearts … (hearts 3 …)"; "loaded again the heart must still be lost (3 …)" |
| M2 | the return does not restore the checkpoint (`ReturnAfterAFall` skips `HydrateSave`) | GameStartCheck | "after the beat the map must open on VK-SHIP with stamina 4, the fight undone (on VK-2-2, stamina 0 …)", and the boss and bridge returns |
| M3 | TwistedReality's rewind takes the morning's hearts (`Hearts = hearts` removed) | GameStartCheck | "TwistedReality must take the boss's kill of the last heart: … one heart kept … (hearts 3 …)" |
| M4 | the restart does not restore the fight's start | GameStartCheck | "restarted, the run must be as the fight began, no heart spent (… cores 11 for 7, HP 0.30 for 0.80)" |
| M5 | the pause menu opens in a fall's beat (`_dying` dropped from the guard) | GameStartCheck | "in a heart's beat the pause menu must not open (paused True)"; "once the fighter has fallen the pause menu must not open" |
| M6 | the last heart can be spent (`Hearts > 0`) | GameStartCheck | "on the last heart the HUD must show one of three"; "the last heart's fall must start the run's last beat …"; "… must end the run and erase its slot" |
| M7 | a BOSS's timer is still immediate death (its `TrySpendAHeart` removed) | GameStartCheck | "a boss's timer running out with hearts left must cost one, and say so ('', hearts 3)" |
| M8 | an old save loads with one heart (`save.Hearts ?? 1`) | GameStartCheck | "a save from before hearts must load with its story's three (1)"; the patched adventure's "must load with its five (1)" |
| M9 | a zone-6 mini-boss's defeat spends a heart | RunWalkCheck | "falling to a mini-boss must cost no heart (3 → 2; the slot holds 2)" (and a throw after it, since fixed: the core section now fails by its lines when the run is over) |
| M10 | the item count set back between the held and the backpack's (the old bug) | FlowCheck | "after a load the next item made took the held Feather's id 'item-1'" |

## 7. My choices, for the owner

All marked "(mine; the owner's to change)" in §1–§3 and in the docs:

1. **Three hearts are three lives**: the third fall ends the run (two returns). The other reading, three spare hearts
   and a fourth fall fatal, is one number: `lives.hearts` 4 with the same rule.
2. **A BOSS's timer is a fall** (a heart), not immediate death of the run.
3. **A zone-6 mini-boss keeps its own rule and costs no heart**; **the core spends a heart** like any fight.
4. **TwistedReality takes only the last heart's boss kill**, and the rewind keeps the hearts the run has.
5. **The restart**: the same seed (the level again, not a reroll), its clock full, nothing of the attempt kept,
   nothing written; offered from the opening countdown until the goal resolves.
6. **Where the hearts are shown**: the fight's row (as it was), the same row on the map top right under the version,
   the beat's banner and the map's toast. Not in the save book's pages (a line there would be cheap; not asked).
7. **Two things the rules as given leave open, noted and not built:** a fight going badly can still be left by
   *Leave the fight & Quit* for nothing (v0.22.0's mercy) or restarted for nothing, so a heart is lost only by a fall
   the player did not escape first; and a fall with a heart gives the step's stamina back while a lost timer
   (Collection, Protect, Destroy, Slaughter, §2.3) sends the player back with none — the fall is dearer only by the
   heart. If either should change, it is a rule of its own.
8. **A story that gave fewer hearts** would want a word in the picker: `StoryTable.ShipLine` names the ship's gifts
   only (every story has three today, so nothing differs).

Seen in passing, not touched: during the opening countdown the controls line under "Get ready…" runs under the
mission clock (`TimerLabel`) — visible in a picture of a fight's first seconds.

## 8. QA-manual entry (for `Docs/Instructions/40-QA.md`, which this agent may not edit)

> **Hearts (2026-12-14, `NODES.gdd` §2.2).** `GameStartCheck` holds: every story begins a run on its file's
> `lives.hearts` (three); the save keeps the count; a save from before hearts loads with its story's number; a save's
> own count is kept, and none loads as one; a story's file alone changes the count (one, five), and an old save of
> that story loads with its number. In the real scenes, on the run it has played: a fall after a step from the ship
> costs one heart; during the fall's beat the slot already holds it, with the run as it stood before the step; the
> pause menu does not open in the beat; the map then opens aboard the ship with the step's stamina and nothing of the
> fight (cores, HP), shows two hearts of three and says what happened; loaded, still two. The pause menu's **Restart
> the level** reopens the same node, goal and map, its countdown and its clock full, the cores and HP of the fight's
> start, no heart spent and nothing written; a won fight offers no restart. A fight entered without the map's step is
> written before it and a fall there returns to it. On the last heart the HUD shows one of three, the fall empties
> the row, no pause menu opens, the run ends and the slot goes. A BOSS's timer with hearts left costs one;
> TwistedReality takes the last heart's boss kill and the run keeps its one heart; the timer on the last heart ends
> the run (`BossTimer`). Across an Eidolon bridge a restart keeps the crossing and its sharpening; a fall returns to
> the shelter with its Blessing unspent. `RunWalkCheck` holds: a zone-6 mini-boss's defeat costs no heart; a fall at
> the core with hearts left wakes on the river hub, the core unbeaten; the last heart's fall at the core ends the run.
> `HudCheck`: three, two of three, none of three, and a fight with no run shows the body's own lives. `SaveBookCheck`:
> a page saved before hearts plays with three. `FlowCheck`: the Feather's rewind keeps a heart lost since the morning;
> after a load the next item made never takes a held item's id. With `-- --shots=<dir>` in a window GameStartCheck
> also saves `lives_hud_three`, `lives_fall_beat`, `lives_map_return` and `lives_pause_restart` (its hearts walk then
> runs at the engine's own pace).

## 8a. Caveats (for the lead to add to the topic skills; this agent may not edit `.claude/skills/`)

1. **`fableland-run-saves` (run flow) — the item count was set back after the held items were counted** (a bug,
   fixed, 2026-12-14).
   - *Symptom:* FlowCheck, once its Feather walk loaded a save: eating a Weird Mushroom left it in the lead's hand
     and took Pixolotl's Wish out of the backpack instead. The new mushroom had been made as `item-1`, the id the
     held Feather (now the Wish) already had.
   - *Rule:* `HydrateSave` sets `_nextItemInstanceOrdinal` back once, **before** both the held items and the
     backpack's are read (`NoteLoadedInstanceId` on each); anything that restores item instances counts all of them
     before the next is made.
   - *Why:* the count was set back between the two loops (the roster, then the backpack), so a held id was
     forgotten whenever it was the highest. It hid behind loads being rare; a heart's return is a load after every
     fall it pays for.
2. **`fableland-run-saves` — no restore of a snapshot carries an older heart count** (designed in; mutant M3).
   - *Rule:* every path that hydrates a snapshot — a heart's return, a restart, TwistedReality's rewind — keeps
     `Hearts` across `HydrateSave` (`int hearts = Hearts; HydrateSave(…); Hearts = hearts;`). Only a load from the slot
     reads the count from the save. A new snapshot path does the same.
   - *Why:* the morning's checkpoint holds the morning's count: TwistedReality rewinding to it gave back a heart lost
     that day (M3 read 3 for 1).
3. **`fableland-run-saves` — the arena hands the run back before it hydrates it** (designed in).
   - *Rule:* `GameManager` sets `_handedBack` before any call that hydrates the run (a restart, a heart's return,
     TwistedReality) and its `_Process` then does nothing.
   - *Why:* `HydrateSave` replaces the run's objects at once and the scene swap waits for the frame's end; in between
     the arena's `_Process` would tick a benched fighter's cooldowns, through `RunState.FindProtagonist`, into the run
     just restored.
4. **`fableland-run-saves` — the fight's start is noted by the arena, not by `BeginAdventure`** (designed in).
   - *Rule:* `NoteFightBegins` runs in the arena's `_Ready`. An Eidolon Shelter applies what its Blessing gives
     (the sharpening, the fire's spirits) after `TryCrossEidolonShelter` → `BeginAdventure` has returned, the swap
     being deferred; noted in `BeginAdventure`, a restart would take those away.
   - *Why:* v0.22.10's "what a step gives comes after the save the step writes" — and before the fight's first frame.
5. **`fableland-headless-checks` (premises) — a save nests the morning: staging an old save strips both.**
   - *Symptom:* GameStartCheck's premise "the old save still names its hearts" failed: the key was gone from the run
     and still in `lastDayCheckpoint`.
   - *Rule:* to stage a save from before a field, remove it from the nested checkpoint too.
6. **`fableland-headless-checks` (premises) — "where the player stood" is read before the step.** RunWalkCheck's core
   section read `CurrentNodeId` after `Enter` and expected the return there (the node itself): `BeginAdventure`
   moves the player onto the node. Read the place before entering.
7. **`fableland-dev-tooling` (captures) — a fall's beat is 1.2 s of game time, 0.15 s at a check's 8×.** A picture of
   it needs the engine's own pace (GameStartCheck's hearts walk runs at 1× with `--shots`) and a held moment: the
   beat's timers no longer run while the tree is paused (`CreateTimer(DeathBeatSeconds, processAlways: false)`; in a
   run nothing else pauses during a beat, the pause menu does not open there), so the capture pauses the tree around
   its shot. `GameStartCheck.Shot` now bounds its wait for a drawn frame (TestingCheck's rule: a hidden window draws
   none).
8. **`fableland-run-saves` — a debug door over a resolved mission must wait out a fall's beat** (caught in review).
   - *Symptom it would have had:* a BOSS's timer resolves the mission as failed before its heart's beat; SKIP over a
     failed, resolved mission reports a win and writes the run — a won fight over a heart already written lost, and
     the checkpoint forgotten, so the return after the beat would have found nothing to return to.
   - *Rule:* `OnSkipRequested` and `OnFinishDayPressed` return while `_dying` or `_handedBack`; a new door into a
     resolved arena does the same.
   - *Why:* "resolved" and "decided" were one state until a timer could be paid for with a heart.

## 9. Status — what is done, what is not

- **Done**: the rules, the save field, the HUD's row, the map's row and toast, the restart, every edge of §3 in code
  and in a check (GameStartCheck: the run's walk — a fall after the ship's step, a restart, a won fight, a fight
  entered without the map's step, the last heart, a BOSS's timer, TwistedReality, the timer on the last heart, an
  Eidolon crossing, the VOID under three hearts; RunWalkCheck: a mini-boss's defeat, the core with hearts and on the
  last; TestingCheck: a practice fight keeps one heart and offers no restart); the docs; ten deliberate breaks, each
  caught by its rule's line; the four pictures; the item-count bug found on the way, fixed and held.
- **For the lead** (files this agent may not edit): the QA entry of §8 into `Docs/Instructions/40-QA.md`; the eight
  caveats of §8a into their skills; and these still say permadeath — `Docs/Instructions/00-OVERVIEW.md:35` ("Death is
  permadeath"), `Docs/Instructions/40-QA.md:1508` (RunWalkCheck "… victory and permadeath": now "the core's fall on a
  heart and on the last heart"), `Docs/Instructions/60-PRODUCTION.md:51`, `Docs/Instructions/70-MERCHANDISING.md:73`
  ("seeded permadeath runs"), `Docs/Instructions/10-DESIGN.md:147` (TBD #31's "a fight whose timer is permadeath"),
  `HANDOFF.md:23` and `:42` (point 2 not started — it is now), `Migration.md:2724`, `:3101` (history).
- **Not done** (not asked, or the owner's): hearts on the save book's pages; a flow cue of its own for a heart lost
  (the fall's `player.down` plays, and no `run.over` unless the run ends); a word on the story picker for a story with
  fewer hearts (none has).
