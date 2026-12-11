# Runs, saves and items: Items, shelters and Testing

Part of the `fableland-run-saves` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### What outlives a run must refuse a Testing fight — the sandbox puts its fight's node in the index (v0.13.6, integrating the save book with Testing; found at the merge)
- **Symptom:** the save book's record (`GameProgress`, `progress.json`) opens a world's page when
  its realm's capital falls (`ReportGoal` → `NoteBossDefeated`). `BeginTestFight` adds the test
  fight's node to the run's node index so that its report "finds it as in a run", so a won test
  fight against a capital (the testing check's BOSS PumpKing at KH 4) would have opened the Kingdom
  of Horror's page for good. The run-end and new-game hooks were safe (`EndRun` returns for a
  sandbox at its top; a sandbox never calls `StartNewRunInSlot`).
- **Rule:** anything written outside the run — the record, settings, unlocks — checks
  `!IsSandbox` where it writes, not where it reads. `TestingCheck` asserts the KH page stays
  shut after its boss win; with the guard taken out it fails (mutant run at the merge).
- **Why:** the sandbox is built to look like a run to the run's own code; a new writer added
  after it inherits that disguise unless it asks.

### A fight played through `RunState` outside a run must stop at the run's doors (v0.13.4, testing-mode; designed around)
- **Symptom (avoided):** `SaveActiveRun` claims slot 1 whenever no slot is active, every goal
  resolution and day end checkpoints, and `EndRun` deletes the active slot. A feature that reuses
  the run's fight (Testing) would write into, or delete, the player's save.
- **Rule:** guard the doors themselves, at their top — the one writer (`SaveActiveRun`), the one
  deleter (`EndRun`), and every exit (`EndDay`, `ReturnToMap`, `SaveAndQuit`,
  `TryRecoverFromBossFailure`) — and have `NewRun` and a slot load clear the flag. Prove it with
  a real save in the scratch folder, held in memory, compared byte and time before and after
  (`TestingCheck` holds the player's run in slot 2).
- **Why:** the arena must not know it is in a test (it is the run's own fight); the run is the
  one owner of saving, so the guard belongs where saving is decided.

### Code that walks the overworld on a fight's result must ask for the overworld first (v0.13.4, testing-mode; designed around)
- **Symptom (avoided):** `OnCapitalWon` → `UnleashClaw` walks `Graph.Nodes`. A sandbox run (and
  any run state without a map) has `Graph == null`, so a held Claw at a test's 4-1 would have
  thrown.
- **Rule:** an effect that changes the overworld asks `Graph != null` before it starts; with no
  overworld it does nothing (the Claw: nothing to crack).
- **Why:** a fight is no longer always entered from the run's map: Testing builds a run with no
  overworld at all.

### An item effect that must outlast a Tab switch lives in the arena, not in its `ItemRuntime` (v0.12.12, THE VOID; designed in)
- **Rule:** an `ItemRuntime` is disposed whenever the body in play changes (a Tab switch, a
  debug swap, the scene's end), and `OnUnequip` runs then. An effect meant to last its own time
  regardless — THE VOID's 10 s darkness, a loose DD — is a node the behaviour adds beside the
  holder (`VoidBlindness`, `DdCreature`). It keeps its own clock, and it undoes what it did in
  its own `_ExitTree`. A *passive* belongs in the runtime and goes with the body.
- **Why:** with the darkness's clock in the behaviour's `Tick`, a switch would dispose it with
  the caps still laid (foes blind for good), or lift them early in `OnUnequip`. The flow check
  switches the holder out mid-darkness to hold this.

### An exit's action must ask the same rule that opened it (v0.12.9, the Eidolon Shelter's dead end)
- **Symptom:** a spent Eidolon Shelter, entered on the last stamina point (or reopened as the
  current node with none left), showed Back enabled — `Exits()` opens Back at any stamina once
  the crossing is spent — and pressing it did nothing: `OnBack` still refused when stamina was 0.
  No Finish the Day there either: a screen with no way out, audit #16 again.
- **Rule:** the rule lives in one place (`ShelterController.Exits`); the action asks it
  (`RequestLeave` leaves when `Exits().Back`, nothing else).
- **Why:** v0.12.4 fixed the rule and its check tested the rule — not the button, which kept a
  second copy of an older rule.

### An Eidolon Shelter is a `NodeKind.Shelter` too — ask the bridge first (v0.12.9)
- **Symptom:** in every Eidolon Shelter the old screen's Back read "Continue into the VOID".
- **Rule:** `ShelterController.KindOf(node)`: a node with a `RealityBridgeId` is an Eidolon
  Shelter; any other Shelter node is the Last Shelter; everything else a hub.
- **Why:** the bridge's midpoint reused the zone-6 shelter's kind; title and status asked the
  bridge first, the button's label did not.

### A fighter who joins later must get the global Blessings (v0.12.9, designed around)
- **Symptom (avoided):** `AddAtk`, `AddDef` and `RestBlessing` write to every fighter *on the
  roster at the time*. With five owned from day one nobody could miss one; with recruiting, a
  fighter met on day 20 would have joined without the ATK bought on day 5.
- **Rule:** a joining fighter starts with each pool's minimum over the roster
  (`RunState.JoiningState`) — the part every fighter shares.
- **Why:** NODES §3.3 says these stats are global, but they are stored per fighter; a stored
  copy of a global value must be seeded when a new holder appears.

### A Possession runtime for the item the body already holds would double its passive (v0.12.8; caught before it landed)
- **Symptom (in review):** the arena puts every Possession item's passive on the body in play
  (ITEMS §4.4). Built naively, the held item — if it is Possession or enchanted — got both its
  held runtime and a passive-only one. Scales are keyed by source and would have deduplicated,
  but event-subscribed passives (FanChen's heal, the Kashaya's reflect, DD's core heal) fire
  once per subscription: twice.
- **Rule:** `RunState.PossessionItems(exceptInstanceId)` leaves out the instance the active
  body holds; the arena passes it (`GameManager.BindPossessions`). "Applied once party-wide,
  never twice to the holder" is the GDD's own line.

### `HoldItem` takes the first backpack instance of that kind, not the one you just added (v0.12.8, the item check)
- **Symptom:** the item check added two Weird Mushrooms, held "one", and assumed the held one
  was the second. `RunState.HoldItem(p, defId, …)` takes the **first** backpack instance with
  that definition id, so its perish clock and identity were the other one's.
- **Rule:** after `HoldItem`, read the held instance from `p.HeldItemInstanceId`; never infer
  it from the order things were added. (Instances of one kind are interchangeable to the UI
  today; a per-instance verb — plant, enchant, set free — takes an instance id.)

### Clamping to a floor with Max lifts a value already under it (v0.12.6, the events' HurtParty; caught before it landed)
- **Symptom (in review):** `HpRatio = Max(0.05, HpRatio − cost)` "never below 5 %" would
  have raised a fighter at 2 % to 5 %. An event that costs HP would have healed.
- **Rule:** a floor that only stops loss is `Min(current, Max(floor, current − loss))`. The HP
  floor (`CharacterController.HpAfterLoss`, v0.12.3) is built the same way.

### Prototype roster upgrades must reset the corresponding active-team order (v0.10.4, five-protagonist debug fix)
- **Symptom:** adding a newly implemented protagonist to fresh-run defaults left existing save slots on their previous three-body build, so Team Build did not show the requested starting party.
- **Rule:** when a save gains missing prototype roster entries, apply the declared prototype default team in the same load transaction and reset its active index; later loads preserve the player's saved Team Build choices.
- **Why:** roster membership and team order are separate durable facts. Updating only ownership makes a migration look successful while the battle snapshot still begins with the old party.

### A live arena must own a frozen team snapshot, not reread the shelter build (v0.8.1, party-switch fix)
- **Symptom:** changing `ActiveBuild` then switching could hydrate the wrong protagonist or make
  a roster member unreachable, because the arena's active index and the mutable shelter list
  could disagree. The hardcoded Pome scene also ignored a legitimate first team member.
- **Rule:** validate the editable team at combat entry, put an immutable ordered copy on the
  adventure handoff, and let the arena own a local switch cursor for the rest of that battle.
  Shelter changes apply only to the next snapshot; runtime body creation resolves from the
  snapshot's first member.
- **Why:** a team editor and an in-progress encounter have different ownership and lifetimes.
  Sharing their mutable cursor turns routine UI edits into combat-state corruption.

### A "display-bypass" debug source must not round-trip into real owned state (v0.6.0, caught in review)
- **Symptom:** the v0.6.0 shelter Team Build menu, in debug mode, lists every `ItemCatalog`
  entry as assignable even when it isn't really in `RunState.Items` ("all wonder items available
  for testing"). `RunState.HoldItem` correctly skipped removing such a not-really-owned item from
  the backpack, but `UnholdItem` (and the bump-out branch) unconditionally did `Items.Add(...)` —
  so holding a debug-conjured item then returning it **materialized a brand-new real `ItemInstance`
  into `RunState.Items`**, which then survived toggling debug mode back off. One click-pair = a
  permanent item granted outside the real economy, on a real `Owned` protagonist.
- **Rule:** when a display/debug overlay shows content the real economy hasn't granted, any
  mutation path it shares with real content must **track provenance** so the debug item can't
  leak back as real state. Here: `ProtagonistState.HeldItemFromBackpack` records whether the held
  item came from `Items`; only a `true` item returns to `Items` on unhold/bump-out — a conjured
  (`false`) item vanishes. The "add back" and the "remove on take" must be symmetric and gated by
  the same flag. Same family as the v0.5.0 "debug knob's convenient default leaks into live
  gameplay" caveat: a debug affordance's *outputs* must be as carefully gated as its *inputs*.
- **Why:** the take-side skip (don't remove what isn't there) and the return-side add (always put
  it back) look individually correct but are asymmetric — the asymmetry is a net source of new
  real items. Provenance makes the pair symmetric so the round-trip is conservative (no creation),
  which is the invariant "the full catalog is never written into `RunState.Items` for real"
  actually requires.

### A debug-override export must be gated behind "no run exists", not behind its own value (v0.5.0)
- **Symptom:** `GameManager.FoeLevel` used `DebugFoeLevel > 0 ? DebugFoeLevel : LevelForDay(day)`
  unconditionally. The export's *default* is 1 (so direct-F5 arenas work out of the box), which
  means every REAL run's fight would silently spawn level-1 foes forever — the debug knob's
  convenient default clamped live gameplay.
- **Rule:** any debug override that ships with a non-zero/enabled default must be consulted
  **only when no run exists** (`CurrentAdventure == null`), not merely when it's "set" — a
  default value is indistinguishable from an intentional one. Pattern:
  `value = hasRun ? realFormula : (DebugKnob > 0 ? DebugKnob : realFormula)`.
- **Why:** debug knobs default to values that make F5-on-a-scene pleasant; real runs must never
  read them. The same fix also added the zone-6 per-node override (LV5 → foe level 7, LV6 → 8,
  FOES §2) that a plain day-formula misses.
