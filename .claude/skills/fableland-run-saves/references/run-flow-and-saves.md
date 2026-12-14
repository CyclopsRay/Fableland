# Runs, saves and items: The run flow and saves

Part of the `fableland-run-saves` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### A run's hearts: a fall returns through the checkpoint, and what that needs of every restore — five caveats (v0.22.12, the `lives` agent of the `game-start` session; `Docs/NODES.gdd` §2.2)

*The owner (2026-12-14): "When the game just begin the player should have 3 lifes" and "if the player is killed during the fight and
there still remain hearts, it will be returned to the last position of the map and the stamina to reach this point is returned (as if
everything related to this fight didn't happen, but the player lose a heart. The player can also esc and restart the level, which will
not cost a heart."*

- **`fableland-run-saves` (run flow) — the item count was set back after the held items were counted** (a bug,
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
- **`fableland-run-saves` — no restore of a snapshot carries an older heart count** (designed in; mutant M3).
  - *Rule:* every path that hydrates a snapshot — a heart's return, a restart, TwistedReality's rewind — keeps
    `Hearts` across `HydrateSave` (`int hearts = Hearts; HydrateSave(…); Hearts = hearts;`). Only a load from the slot
    reads the count from the save. A new snapshot path does the same.
  - *Why:* the morning's checkpoint holds the morning's count: TwistedReality rewinding to it gave back a heart lost
    that day (M3 read 3 for 1).
- **`fableland-run-saves` — the arena hands the run back before it hydrates it** (designed in).
  - *Rule:* `GameManager` sets `_handedBack` before any call that hydrates the run (a restart, a heart's return,
    TwistedReality) and its `_Process` then does nothing.
  - *Why:* `HydrateSave` replaces the run's objects at once and the scene swap waits for the frame's end; in between
    the arena's `_Process` would tick a benched fighter's cooldowns, through `RunState.FindProtagonist`, into the run
    just restored.
- **`fableland-run-saves` — the fight's start is noted by the arena, not by `BeginAdventure`** (designed in).
  - *Rule:* `NoteFightBegins` runs in the arena's `_Ready`. An Eidolon Shelter applies what its Blessing gives
    (the sharpening, the fire's spirits) after `TryCrossEidolonShelter` → `BeginAdventure` has returned, the swap
    being deferred; noted in `BeginAdventure`, a restart would take those away.
  - *Why:* v0.22.10's "what a step gives comes after the save the step writes" — and before the fight's first frame.
- **`fableland-run-saves` — a debug door over a resolved mission must wait out a fall's beat** (caught in review).
  - *Symptom it would have had:* a BOSS's timer resolves the mission as failed before its heart's beat; SKIP over a
    failed, resolved mission reports a win and writes the run — a won fight over a heart already written lost, and
    the checkpoint forgotten, so the return after the beat would have found nothing to return to.
  - *Rule:* `OnSkipRequested` and `OnFinishDayPressed` return while `_dying` or `_handedBack`; a new door into a
    resolved arena does the same.
  - *Why:* "resolved" and "decided" were one state until a timer could be paid for with a heart.

### A window that gives click by click hands the run the lot when it closes — a caveat (v0.22.11, the `hub` agent's revision, the `game-start` session: the fire spirits; `Docs/NODES.gdd` §5.5)

- **A window that gives click by click keeps what it gave until it closes** (`fableland-run-saves`; the second
  half of "what a step gives comes after the save the step writes", §8). Giving at once in the run would have put
  an Eidolon Shelter's healing into the crossing's save beside a Blessing unspent. Rule: such a window shows each
  gift at once and hands the run the lot when it closes; the opener orders it against its save. Breaks r9 and r10
  fail it.

### What a step gives comes after the save the step writes — a caveat (v0.22.10, the `hub` agent of the `game-start` session: the fire spirits at an Eidolon Shelter; `Docs/NODES.gdd` §5)

- **What a step gives comes after the save the step writes** (`fableland-run-saves`, run flow; designed around).
  An Eidolon Shelter's crossing writes the run before a fight on the far shore, with the Blessing unspent. Had
  the fire's spirits been given before the crossing, that save would have held the healing AND a fire still to
  use: quit the fight, wake healed, light it again, for ever. Rule: anything a day-ending or crossing action
  grants is applied after `CheckpointBeforeFight` has written (the old Rest was applied after, and so are the
  spirits); `TheFireAtTheBridge` holds it and mutant #19 fails it. Why: v0.22.0's "the write before a fight comes
  before the step changes anything" has a second half: nothing the step gives may come before it either.

### The game's start: the ship, the story, and a save that never holds a fight — seven caveats (v0.22.0, the `game-start` session; `Docs/NODES.gdd` §7.5, §11)

- **A function node's fall was never warned, and a room never warned at all** (a bug, fixed).
  - **Symptom:** standing on a Transportation Hub or an event node on the day most of its cities fell, the pin did
    not flicker and Finish the Day asked plainly; the day ended and the run with it (`VoidDevoured`). From inside a
    shelter's room (the lantern, a Blessing) no warning was ever given, on a hub or anywhere.
  - **Rule:** what falls tonight is one rule, `VoidSchedule.IsFlickering` (a city on the schedule, or a function node
    most of whose cities go tonight: `IsFunction`, `FunctionFalls(graph, node, day)`). The day-end step, the pins'
    flicker and `RunState.GroundFallsTonight` all read it, and **every door that ends a day** builds its question with
    `RunState.VoidTonightWarning`: the map's button, `ShelterController.Confirm` (the lantern and the Blessings). A new
    door that ends a day does the same; a new kind of function node (the ship) is one line in `IsFunction`.
  - **Why:** three places held the rule. The day-end step had its own copy of the majority count, the flicker asked
    `ShouldDevour` (cities only), and the shelter's confirmation asked nothing: one of the three was right.
- **"Leave the fight" must not take back a death** (caught in review, before any release).
  - **Symptom it would have had:** a fight quit undecided writes nothing. Between the fall and the run-over screen
    (`GameManager.DeathBeatSeconds`, 1.2 s) the pause menu still opened, so Esc and "Leave the fight & Quit" left the
    slot holding the run from before the fight: a death undone.
  - **Rule:** a fall is decided. The arena's pause handler returns while `_dying`. Whenever quitting is made to write
    less, walk every state a fight can be in — the countdown, the fight, the reward choice, the fall's beat, the
    resolved arena — and say what a quit does in each.
  - **Why:** the rule was written as "the goal has not resolved", and a fallen fighter's goal has not resolved either.
- **The write before a fight comes before the step changes anything** (designed in; its check had a hole).
  - **Rule:** `RunState.CheckpointBeforeFight(nodeId)` is called before stamina, position, a Blessing or a crossing is
    touched: by the map before it commits a step into an unconquered combat node, by `TryCrossEidolonShelter` before it
    spends the Blessing; `BeginAdventure` does it for a fight entered any other way (and skips it when the caller
    already did, for that node). A new way into a fight calls it first, or relies on `BeginAdventure` and changes
    nothing before it.
  - **The hole:** with the write removed the check still passed, because the slot already held the same state (the
    ship's own saves had just written it). The check now spends a stamina point unsaved first. A premise that is
    already true proves nothing (`fableland-headless-checks`).
- **A run's own addition to its map: after the generator, in the save, out of the signature** (the ship; a Bridge of
  Eidolon already worked so).
  - **Symptom met on the way:** `Zone6Check` ("a run's map is not the map its seed generates") and `RunWalkCheck`'s
    pool signatures failed as soon as a run's graph had one node and one edge more than the generator's.
  - **Rule:** `MapGraph.AddShip` runs after `MapGenerator.Generate` and draws nothing from a generator stream (the
    chest has a stream of its own, `ship:chest`); the ship is saved in `MapSaveData.Ship` and put back by
    `RestoreShip` after `Generate` and **before** `RebuildNodeIndex`; anything that compares a run's graph with a
    regenerated one, or pins a seed's map, leaves `IsShip` nodes and `SeaLane` edges out. `AddShip` returns null on a
    graph with no worlds: every reader takes `Ship == null` (a save from before v0.22, a Testing fight).
  - **Why:** "anything a seed is fed is part of the save" (v0.11.0, v0.13.6) has a twin: anything a run adds to the
    map is part of the save and not of the seed.
- **`Graph.StartNode` is no longer where a run stands.** A new run stands on its ship; the seed's start is just one
  of the landings. `FlowCheck` and `SaveBookCheck` held the old start. Ask `RunState.CurrentNodeId`; fall back to
  `Graph.Ship ?? Graph.StartNode` only for a save that names no place.
- **What is chosen before day 1 is part of "this morning".** `NewRun` captures the day's checkpoint with the ship at
  sea; `TryLandAt` captures it again, so Pixolotl's Feather and TwistedReality rewind to the ship moored, never to a
  ship at sea with the landing lost. Anything else settled before the first day begins belongs in that checkpoint.
- **A saved state that stops existing still has to load.** Until v0.21 Save & Quit in a fight wrote
  `ResumeBattleNodeId` and stood the player on the unconquered node with the day's stamina drained. No build writes it
  now, but `HydrateSave` still reads it (`WakeBeforeASavedFight`): back to the node the player set out from, with at
  least 1 stamina, because what it had before that step is not in the file. Removing a field's writer is not removing
  its reader.

### The merge of two worlds — three caveats (v0.17.12, the `kh-merge` session, landed; the owner: "we have 2 horrible realms, make them as one")

- **A world leaves the pool by retiring, never by deletion** (designed in). Symptom it would have had: `WorldDef.Resolve`
  leaves out an abbreviation it does not know, so deleting HollowCastle would have made every save that recorded it
  regrow from seven worlds: different realms, every node id gone, the player back at the start. `RunWalkCheck`'s
  pool-of-eight pins, generated from the default pool, would have failed for the wrong reason. Rule: a world that leaves
  goes to `WorldDef.Retired` (with `MergedInto` when another world takes its maps); `ByAbbr`/`Resolve` find it, `InPool`
  does not; pins of an old pool generate from that pool explicitly (`MapGenerator.Generate(seed, home,
  WorldDef.Resolve(oldPool))`), never from the default. Why: a save stores its seed and its pool, not its map; the map is
  regrown from every world the pool names.
- **"A world a save names" and "a world a new run may start in" are two lookups** (designed in). Symptom it would have
  had: `StartNewRunInSlot` and `NewRun` gated the home on `ByAbbr(home) != null`; once a retired world resolves, a run
  could have started in HC, with the pool's first world at home while the run recorded HC. Rule: a new run asks
  `WorldDef.InPool`; anything reading a saved node, a save or a map tag asks `ByAbbr`; map dealing asks
  `WorldDef.DealtAs`. Why: one lookup served all three while the two sets of worlds were the same set.
- **A builder branch keyed by a world code follows the world, not the kit** (caught before the first build). Symptom it
  would have had: the band builder's mesa laid a Dark Wood slope when `realm["world"] == "KH"`; retagging the Dungeon set
  to `KH` would have put a `ground.kh_slope` into the castle's high-ground map (two realm sets in one map), and the
  per-world `PITS` table and the boss-arena skip were keyed the same way. Rule: key a builder's per-kit choices by the
  kit (its slug, or data on its realm row: `shapes`, `key`), never by the world it is tagged for. Why: the world code
  stood for the kit only while each world had one kit.

### What a world page starts is part of the save (v0.13.6, the save book; designed in)
- **Symptom (avoided):** the run's home is fed to `MapGenerator.Generate` with the seed; a run
  begun in the Kingdom of Horror would wake up in the Vanilla Kingdom's map — every node id
  gone — if the home were not saved.
- **Rule:** v0.11.0's caveat again ("anything a seed is fed is part of the save"):
  `RunSaveData.HomeWorld`, absent = the Vanilla Kingdom. An older build ignores the field and
  would rebuild such a save around the Vanilla Kingdom: do not play a non-VK save in a build from
  before v0.13.6.
- **Why:** a save stores the seed and the choices, not the map; the map is regrown from what
  was fed to the generator.

### Whatever the Map scene builds is paid again on every return to it — keep the run's island between scenes (v0.13.1, the run map's torn pages; designed in)
- **Symptom (avoided):** with the torn pages as the map's default, every return to the map
  would have cut the island again. That is 150 – 250 ms on the first frame of each Map
  scene, against a 200 ms scene swap (T40 §1). The Map scene is made anew after every fight,
  shelter and event: `ChangeSceneToFile` frees the scene and everything it built.
- **Rule:** build what depends only on the run's graph once per run, and keep it in a
  static. Key it by the graph object and its shape (its nodes and edges, by identity:
  `MapControllerPages.IslandModel`). The view only reads that model and owns whatever it
  changes (roads, char, mist). Measured in the real renderer: the first map of a run drew its
  first frame in 190 ms, a return to the map in 7 ms. `RunWalkCheck` fails if a return cuts
  the island again.
- **Why:** only autoloads (`RunState`) and statics outlive a scene swap, and the graph object
  is what names the run's island. A new run or a loaded save makes a new graph, and a Bridge of
  Eidolon adds or removes nodes and edges. The shape key catches both, so the cache can never
  show another island.

### A body writes run state back only into the record it was loaded from (v0.12.13, the ult rings; designed in)
- **Rule:** per-protagonist state a body carries through a fight — HP, the magazine, and since
  v0.12.13 the ult ring — is loaded from that protagonist's `ProtagonistState` when the body
  enters, and written back on **every** way out: a Tab switch, the goal resolving, Finish the
  Day, Save & Quit, a fall (`GameManager.WriteBackHp` → `WriteBackToState`). The body remembers
  which record it was loaded from (`_boundUltState`, like `_boundAmmoState`) and writes only
  into that one; `ResetDebugCombatState` unbinds it.
- **Why:** the debug page's swap hydrates the new body from the run's active fighter's record
  (it shares HP on purpose). Unbound, a debug-worn PumpKing whose ring the debug page filled
  would hand that full ring to Pomegraknight at the fight's end. The run check's
  `WalkTheUltRings` walks the real paths; three mutants (no load, no write-back, not saved)
  each fail it.

### Reading the day's summary in a check: right after `EndDay()` (v0.12.9, check-writing)
- `LastDayEndSummary` is read and cleared by the map when it loads. Read it after `EndDay()`
  and before waiting for the map scene, or it is "".

### A resumed battle re-enters through `BeginAdventure` — a once-per-challenge effect must not run again (v0.12.8, THE VOID; caught before it landed)
- **Symptom (in review):** THE VOID's phantoms step toward a combat node when you challenge it,
  in `BeginAdventure`. A battle left with Save & Quit restarts through `ResumeLoadedRun` →
  `BeginAdventure` on Continue, so the same challenge would have stepped every phantom a second
  time — and a phantom one road away would have touched the party twice for one fight.
- **Rule:** anything `BeginAdventure` does *once per challenge* (as opposed to setting up the
  scene) is skipped on a resume: `RunState` raises `_resumingBattle` around that call. The
  stamina drain is harmless to repeat (it is already 0); a phantom step, a touch, a toll or a
  count is not.

### A `MapNode` held across a load is a stranger to the new graph (v0.12.8, the run check's phantom walk)
- **Symptom:** the run check kept the `MapNode` it fought on, saved and loaded the run, then
  measured roads from that node: −1 — "unreachable". A load regenerates the map from the seed
  into new objects, and `MapGraph`'s adjacency is keyed by node object, so the old node has no
  edges in the new graph.
- **Rule:** across a load (`TryLoadRunFromSlot`, TwistedReality's rewind, anything that runs
  `HydrateSave`) hold node **ids**, and look nodes up again with `RunState.FindNode`. The ledger,
  the save and the adventure handshake already store ids only.

### Taking nodes out of the graph leaves `FindNode`'s index stale (v0.12.8, the QiongFeng Claw; caught before it landed)
- **Symptom (in review):** the Claw cracks a realm down, and `Graph.BreakRealityBridgesAtDevouredEndpoints()`
  then *removes* each Eidolon Shelter whose bridge touched it. `RunState.FindNode` reads a
  dictionary built from the graph, so it would still have returned the removed shelters — a
  phantom or a saved position could have pointed at a node no longer on the map.
- **Rule:** after anything that adds or removes graph nodes, call `RunState.RebuildNodeIndex()`
  (`EnterVoid`, the bridge verbs and the Claw do). Devouring a node does not remove it; only a
  collapsing bridge shelter does.

### A summary that clears its notes before it runs throws away what the day said (v0.12.5, audit #2)
- **Symptom:** winning the home capital put "The capital yields TwistedReality." in
  `DayEndNotes`. `EndDay` cleared that list before its pipeline ran, so the day-end summary
  never showed it, nor "X joins your roster".
- **Rule:** notes are cleared after the summary has read them, not before.

### A fight the run survives must stop the fallen body writing its HP back (v0.12.0, zone 6)
- **Symptom (caught in design):** a zone-6 mini-boss defeat floors the battle team at 25 % HP in
  `RunState.ReportGoal`, but the arena writes the active body's HP back again on Finish the Day
  and on Save & Quit — a dead body writes 0 over the floor.
- **Rule:** after a survivable defeat `GameManager` sets `_hpSettled`, and `WriteBackHp` does
  nothing from then on. Any rule that changes the run's HP after resolution needs the same.
- **Why:** the arena's write-back assumed the body is the truth until the scene ends.

### Changing what a node is fought as must not change which map it is dealt (v0.12.0, zone 6)
- **Symptom (caught before landing):** making every zone-6 gate a boss fight and dealing it a
  boss arena would have orphaned `vk_seashore_5` — an LV4 non-boss map reachable *only* through
  zone 6's ordinary missions — and failed the content check's no-orphan walk.
- **Rule:** the handshake overrides the mission; the map is still dealt for the mission the
  generator rolled (`RunState.DealCombatMap(..., node.Mission, ...)`), shared with the run check.
- **Why:** map reachability is a property of the dealing rule, not of the fight.

### A check that teleports into zone 6 must also cross the singularity (v0.12.0, run check)
- **Symptom:** the Avīci walk ended in `VoidDevoured` after its eighth day end: a lost gate sent
  the player back to `PreviousNodeId` — the start node, never left — and the VOID ate it.
- **Rule:** a check that enters zone-6 nodes with `BeginAdventure` first calls `EnterVoid` and
  stands the player on the river hub (`XX-R`), as a real run does.
- **Why:** `BeginAdventure` never sets `PreviousNodeId`; the map screen does.

### Anything a seed is fed is part of the save — growing the world pool would have moved every saved run (v0.11.0, world pool)
- **Symptom (caught before it shipped):** a save stores the seed, not the map, and
  `MapGenerator` shuffled `WorldDef.Pool` to pick a run's five realms. Adding the Kingdom of
  Horror and The Forgotten to that list would have made every existing save regenerate into
  *different realms*: the `HC-2-3` it was standing on gone, its visited and completed ids
  dropped with a warning each, the player back at the start node. Three real slots on this
  machine were in that position.
- **Rule:** an input to a seeded generator that can change between versions is saved with
  the seed, or frozen. A run records its pool (`RunSaveData.WorldPool`, save version 4),
  `MapGenerator.Generate` takes the pool it is given, the migration hands an older save the
  six worlds of its day (`SaveGameService.WorldPoolBeforeV4`), and `WorldDef.Pool` is
  **append-only**. Before changing such an input, record what the old one generated — six
  seeds' realms, node ids, kinds, levels, missions and road counts are pinned in
  `RunWalkCheck.BeforeV4` — because afterwards there is nothing left to compare against.
- **Why:** "the map is derived state, so do not save it" (T30 §6) is only true while the
  derivation is frozen. The pool looked like content; it was part of the function.

### A scripted run writes and deletes real save slots — `user://` is one folder for every checkout (v0.11.0, run check)
- **Hazard (designed around, never hit):** `NewRun` claims slot 1 when no slot is active,
  every mission resolution and day end checkpoints it, and `EndRun` deletes it. A headless
  check or a capture script that plays a run — from any worktree — would overwrite the
  player's slot 1 and then delete it.
- **Rule:** redirect first, then start anything: `SaveGameService.DirectoryOverride` from C#,
  the environment variable `FABLELAND_SAVE_DIR` for a GDScript tool that cannot reach it. Turn
  `CombatMapCatalog.UserMapsEnabled` off as well, so what a run is dealt does not depend on
  the developer's own maps. Afterwards, look at the real folder's timestamps. To test real
  saves, copy them (`RunWalkCheck -- --saves=<folder>`).
- **Why:** the v0.10.7 caveat below ("use a scratch `HOME`") covers a process you launch; a
  check that runs inside the game needs the same isolation as a seam in the code.

### Playing a run from a check: what bit, in order (v0.11.0, reference)
> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`.

- **A scene change frees the current scene** — which is the check itself when it is launched
  as a scene. `GetTree().CurrentScene = null` (deferred, from `_Ready`) lets it live under
  the root through every `ChangeSceneToFile` that follows.
- **The swap is deferred.** After `BeginAdventure` the *previous* arena is still the current
  scene for a frame: wait for an arena that is not the last one and whose adventure is the
  node just entered.
- **Enter debug arenas before any run exists.** `ReturnToMap` leaves `CurrentAdventure` set
  (v0.10.11), so an arena instantiated by hand afterwards believes it is in that run.
- **`BeginAdventure` is not a legal move** — it enters any node. Good for coverage; it proves
  nothing about roads. **`EndDay` on a devour day** (10, 20, 30, 40, 43, 45) can end the run
  under a check standing on a city: set the day for a boss and do not end it.
- **A node's band and mission are data on the node.** A seed may not hold every pair, so the
  walk writes `node.Terrain` and `node.Mission` before entering, instead of hunting seeds.

### An unreadable save slot is not an empty save slot (v0.9.0, save-slot review)
- **Symptom:** the title slot picker represented a corrupt or newer-version file as
  unoccupied; selecting it then followed the "new game" path and could overwrite the only
  recoverable copy of that save.
- **Rule:** preserve the distinction among empty, valid, and unreadable slots all the way to
  the UI action. Only a genuinely missing slot may start a new run; a loader diagnostic must be
  shown without writing to that slot.
- **Why:** persistence failures are data-loss risks, not ordinary menu states. Treating an
  unreadable file as absence turns a recoverable compatibility or disk issue into irreversible
  loss at the first click.

### Functional map nodes inherit visual ring labels, not combat devour membership (v0.9.0, VOID fix)
- **Symptom:** a Transportation Hub or Event could be eaten merely because its display
  `LevelTag` matched the day schedule, even when an adjacent city still survived.
- **Rule:** apply `VoidSchedule` directly to combat nodes only. Functional nodes use the separate
  all-neighbours-devoured orphan rule, regardless of their borrowed display level.
- **Why:** an edge-splitting node is spatial infrastructure, not a city in a combat ring; its tag
  is useful for presentation but cannot safely be treated as lifecycle ownership.

### `ChangeSceneToFile` is deferred — guard against a second swap in the same frame (v0.5.0)
- **Symptom (designed-around, no toolchain to hit it live):** `RunState.EndDay()` runs the
  day-end pipeline, and the VOID-devour step can call `EndRun()` (scene → `RunOver.tscn`) when the
  player's node is eaten. The Adventure scene / map button that invoked `EndDay()` then also wants
  to `ReturnToMap()` (scene → `Map.tscn`). `ChangeSceneToFile` is **deferred to end-of-frame**, so
  the *last* call wins — `ReturnToMap` would silently clobber the RunOver swap and the death would
  vanish.
- **Rule:** a single `bool RunFinished` latch, set in `EndRun`. `ReturnToMap`, `BeginAdventure`,
  `EndRun`, and the pipeline all early-out when it's set; `EndDay` only calls `ReturnToMap` if the
  run didn't just end. One owner decides the terminal scene per frame. Any future code that ends
  the run mid-transition must respect this latch, not issue its own `ChangeSceneToFile`.

### RunState owns run truth; the map is a view (v0.5.0)
- Day / stamina / visited / completed / VOID-latch / the graph live on the `RunState` autoload
  (one-owner rule, T00). `MapController` keeps only *view caches* (`_graph/_current/_visited/
  _revealed`), rebuilt from RunState in `SyncFromRunState()` on every scene load, and exposes
  `_day/_stamina/_inVoid` as **read-only computed aliases** so the existing view + atlas code
  reads them unchanged. Never write these back locally — write through RunState. The map remains
  directly launchable (F5): `_Ready` calls `RunState.NewRun(...)` itself when no run exists.
