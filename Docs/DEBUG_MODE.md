# Fableland — Debug Mode Manual

Everything the debug/QA tooling does, in one place. Cross-referenced from
`Docs/Instructions/40-QA.md` §1(4) (in-game debug harnesses). Code lives in
`Scripts/Debug/` (`DebugManager.cs`, `ProtagonistRoster.cs`, `DebugLogEntry.cs`)
plus per-system knobs noted below. Current as of **v0.11.0** (§10: boss fights; §11: tooling
that starts a run; §12: Testing, 2026-11-30; §13: the collision overlay, 2026-12-13).

`DebugManager` is a **`CanvasLayer` autoload** — it persists across every scene
(Menu, Map, Arena, Shelter, Event, RunOver), so all of its controls are reachable
everywhere. It never touches `RunState` progression: turning debug on/off, or
anything you do on its pages, cannot alter a real run's `Owned`/`ActiveBuild`
protagonist economy, seed, or day/stamina state.

---

## 1. The `DBG` toggle button

Top-right corner, **always visible** in every scene. Click to toggle debug mode
(`DebugManager.Enabled`); the label reads `DBG*` while ON.

Debug mode ON gates:
- The **SKIP** button (appears under `DBG`).
- The **TEST** button (appears under SKIP) — Testing, the DIY fight mode (§12).
- **Key 4** — the protagonist page (§4).
- **The collision overlay** — every collider of the scene on show, drawn in the map creator's
  colours (§13).
- **The shelter Team Build menu's item & roster visibility** (§9) — with debug ON it
  additionally lists PumpKing and all 13 catalog items for assignment.
- **Debug logging** — `DebugManager.Log(...)` records entries (and streams them to
  disk) only while ON; when OFF, log calls return immediately.

Debug mode does **not** gate: key 5's log viewer (§3), F9 (§5), R-restart (§6), or
the `DebugFoeLevel`/`DebugDay` exports (§7) — those have their own gates.

## 2. The `SKIP` button

Visible only while debug is ON. Fires `DebugManager.SkipRequested`, handled by the
arena's `GameManager.OnSkipRequested`:
- Mission still running → `Mission.DebugForceComplete()` (goal → Succeeded; a
  pending Slaughter reward choice resolves to its default).
- Mission already failed → force-completes it and reports a *victory* to
  `RunState.ReportGoal` (in-run) or shows the debug "SKIPPED!" banner (no-run),
  so a tester can walk past a lost fight.

Only the Arena subscribes to this event; pressing SKIP in other scenes does nothing.

## 3. Key **5** — debug log viewer

Toggles the in-game log overlay (input action `debug_log_viewer`). Works
**regardless of whether debug mode is on** — but entries are only *recorded* while
debug is ON, so an empty viewer usually means debug was never enabled. Esc or the
X button closes it. The buffer keeps the last 2000 lines.

Log categories (color-coded): `DMG_DEALT`, `DMG_RCVD`, `HAZARD`, `DOT`, `HEAL`,
`BUFF`, `CORES`, `ITEM`, `STATUS`, `MISSION`, `SYSTEM`.

Every entry is also streamed to disk at **`user://debug_log.txt`** (globalized OS
path; on Linux typically `~/.local/share/godot/app_userdata/Fableland/debug_log.txt`).
The file is recreated on every launch.

## 4. Key **4** — protagonist building page (v0.5.4)

Input action `debug_protagonist_page`. **Only responds while debug mode is ON**
(deliberately unlike key 5). Toggles a centered overlay listing every implemented
protagonist from `Scripts/Debug/ProtagonistRoster.cs` — currently **Pixolotl**,
**Pomegraknight**, **PumpKing**, **Cleopastar**, and **Sifu Pangda**. Esc or X closes it; turning debug
OFF force-closes it.

Selecting a protagonist makes it the currently-controlled player character,
**independent of** `RunState.Owned`/`ActiveBuild` (the debug body choice never leaks
into the run economy):

- **In the Arena** (the only scene with a live `CharacterController`): the current
  body is swapped in place, immediately — same position, signals (`HpChanged`/
  `Died`), HUD (`Hud.SetPlayer`), camera, and HP hydration re-wired exactly like the
  normal boot path. In a run, the current HP *ratio* carries into the new body
  (written through `Owned[0]`'s `ProtagonistState`, which also remains the HP
  write-back target no matter which body is worn). Status label: "Swapped to …".
- **Anywhere else** (Map, Shelter, Menu, …): nothing to swap — the selection is
  **queued** on the autoload and applied automatically the next time an Arena loads
  while debug is still ON. Status label: "Selected … — applies on next Arena entry".
  (The same "queued" message appears if you select the character you're already
  wearing, or if the swap is refused — dead body awaiting respawn, or the debug
  match already ended.)
- **Clear override (scene default)** returns to whatever the scene/run would spawn
  normally, from the next Arena load onward (it does not revert an already-applied
  swap mid-fight).

Turning debug OFF stops future applications (key 4 dead, queued selection not
applied) but does not revert a body that was already swapped.

## 5. **F9** — force-complete the running mission

In the Arena, in a **debug build** (`OS.IsDebugBuild()` — no `DBG` toggle needed),
holding F9 while a mission is running calls `Mission.DebugForceComplete()`
(`GameManager._Process`). The 40-QA §1 cheat for walking the whole run loop without
playing out every mission.

## 6. **R** — restart (no-run debug fallback only)

Input action `restart`. After a win/lose banner in a **debug-launched** arena
(direct F5 on `Arena.tscn`, no run in progress), R reloads the scene
(`GameManager._Process`). Inactive during a real run — runs end through
`RunState.EndRun` (the last heart's fall), never a scene reload — a fall with a heart to spare restores the run
written before the step and opens the map, and the pause menu's restart reopens the fight from its start
(`NODES.gdd` §2.2, 2026-12-14).

## 7. `GameManager` debug exports — `DebugFoeLevel` / `DebugDay`

Exported on the Arena root node. Consulted **only when no run exists**
(`RunState.CurrentAdventure == null`, i.e. direct F5 on `Arena.tscn`):
`DebugFoeLevel > 0` forces the foe level directly (default 1); set it to 0 to use
day-based scaling from `DebugDay`. Real runs never read either knob — see the
KNOWLEDGE.md caveat "A debug-override export must be gated behind 'no run exists'"
(v0.5.0) for why the gate is run-existence, not the knob's value.

## 8. Other per-system harnesses (pre-dating this manual)

- **`CharacterController.ShowDebugRanges`** (export) — draws combat range/hit-test
  gizmos around the character. It has its own switch and is not part of DBG: the collision
  overlay (§13) draws what a body COLLIDES with, this draws how far its attacks reach.
- **Map scene**: seed field + dice (reroll/reproduce a map), Rest/Mist debug
  buttons, View (schematic/atlas) and Cam (Flat/BossUp/HeadingUp) toggles — see
  `Docs/MapGDD.md` and KNOWLEDGE.md's map reference notes.
- **Debug arena determinism**: a no-run arena always uses the fixed seed
  `"debug-arena"`, so F5 reproduces the same procedural layout every time.

## 9. Shelter **Team Build** menu — debug item & roster visibility (v0.6.0)

The shelter (`Scenes/Shelter.tscn`) has a **Team Build** button (a free, always-available
management action — no stamina/Blessing cost, no day end) that opens an overlay for
assigning a single held wonder item to a protagonist. This is a **real, permanent** shelter
feature and works with debug mode OFF — it then shows only what a real run actually has:
`RunState.Owned` protagonists (Pixolotl, Pomegraknight, PumpKing, and Cleopastar in a
fresh prototype run, plus Sifu Pangda) and the real `RunState.Items` backpack (empty until
something grants an item). A fresh prototype team starts as **Sifu Pangda, Pixolotl, and
Cleopastar**; Pomegraknight and PumpKing begin on the bench and remain selectable.
Older prototype saves are upgraded on their next load: missing implemented protagonists are
added and this same default team is selected once.

With **debug mode ON**, the menu additionally shows content the real economy hasn't granted,
purely for testing — the same non-invasive spirit as the key-4 protagonist page:
- **All implemented protagonists** — every `Scripts/Debug/ProtagonistRoster.cs` entry not
  already in `Owned` is added to the roster as a selectable, item-assignable entry. A fresh
  run already owns the current full roster, but this display bypass remains ready for future
  unlocked characters. Ephemeral `ProtagonistState`s are owned by the shelter for the scene
  visit; `RunState.Owned`/`ActiveBuild` are **never** mutated.
- **All 13 wonder items** — every `Scripts/Items/ItemCatalog.cs` entry not already in the
  backpack (and not currently held) is listed as an assignable row, tagged **`[DBG]`** to
  distinguish it from a really-owned item. This is a **display bypass**: assigning a `[DBG]`
  item sets the protagonist's held slot for testing but does **not** add anything to the real
  `RunState.Items`, and returning it makes it vanish rather than materialize as a real item —
  so the debug catalog can never permanently grant items outside a real run's economy (see
  the v0.6.0 KNOWLEDGE.md caveat on display-bypass round-trips).

Turning debug OFF drops any display-only protagonists and the `[DBG]` catalog rows from the menu
on its next refresh; any real held/backpack items stay. Note: wonder items are **id + display name only**
in v0.6.0 — no passive/skill/cooldown behaviour attaches yet (full system is future work,
`Docs/Tech/T30-FEATURE-BLUEPRINTS.md` §4 / `Docs/ITEMS.gdd`).

## 10. Boss fights (v0.10.11)

A realm's 4-1 fields that realm's protagonist as a BOSS (`FOES.gdd` §8). Since v0.11.0 a run
reaches one in every realm — PumpKing stands in wherever a realm's own boss is not built, on
that realm's boss arena — and his own castle whenever a seed draws the Kingdom of Horror
(seed `POOL5` does: VK, KH, TF, SL, TD). To go straight to his castle fight without a run,
three ways in:

- **The boss page.** Key **4** (debug ON) now ends with a **Boss fights** section: one
  button per `BossTable` row — "Fight BOSS PumpKing". It stages that boss
  (`GameManager.StagedDebugBossId`) and loads the Arena, which turns into a level-4 Boss
  mission on the map the run's own selection deals to that boss's world. Use it **from the
  title screen**: while a run's adventure is set the Arena would stage that node instead, so
  the button refuses and says so. The staged boss persists (R-restart replays the same fight)
  until **Clear staged boss**.
- **The scene.** Open `Scenes/Bosses/PumpKingBossFight.tscn` and press F6: the Arena with its
  debug knobs preset.
- **The knobs.** On any Arena root, consulted only when no run exists: `DebugMission`
  (Collection / Protect / Destroy / Slaughter / Boss), `DebugNodeLevel`, `DebugBossId`
  (a `BossTable` id), next to `DebugFoeLevel` / `DebugDay` / `DebugCombatMapPath` (§7). Leave
  the map path empty for a boss and the selection chooses its arena; set `DebugFoeLevel` to
  see the boss at a later day's bulk and damage.

It is a debug arena like any other: three lives, R to restart, the win/lose banner, and key
4's protagonist list to fight as anyone. With debug ON the mission line also shows **what the
boss's brain is doing** — `Defeat BOSS PumpKing   [move:hold perch · act:bowl]` — one rule
per channel, the readout to tune his rules by.

The headless check for all of this is `Scenes/Bosses/BossFightCheck.tscn` (`40-QA.md`).

## 11. Tooling that starts a run (v0.11.0)

`user://` — your save slots and your own maps — is one folder shared by every checkout, and
a run checkpoints its slot and deletes it when it ends. Anything scripted that starts a run
must be kept off the real slots:

- **`Scenes/Run/RunWalkCheck.tscn`** (headless, `40-QA.md`) plays real runs across all eight
  worlds. It redirects the slot folder to a scratch directory and deals shipped maps only.
  With `-- --saves="<folder>"` it also loads **copies** of real slot files and reports
  whether each wakes up on its own map.
- **`FABLELAND_SAVE_DIR=<folder>`** (environment variable, read once at start-up) redirects
  the slot folder for a whole launch — for a windowed capture script, which cannot reach
  `SaveGameService.DirectoryOverride`. Example: `open -g -n -W --env
  FABLELAND_SAVE_DIR=/tmp/scratch -a Godot --args --path . -s capture.gd`.
- A capture script that opens arenas itself must let one leave the tree before adding the
  next: an arena adopts the first node in group `player` it finds (KNOWLEDGE.md, v0.11.0).

## 12. Testing — the TEST button (unversioned, 2026-11-30)

Testing lives under DEBUG mode (the owner, 2026-11-30: no icon of its own) — and, since v0.22.0, the
title page's **Practice** icon opens the same screen for every player (the owner, 2026-12-13: "Yes,
add it"; `Docs/MainPage.gdd` §5). While DBG is on, a **TEST**
button sits under SKIP. It opens practice from anywhere no run is being played — the title screen,
the map editor's browser, the run-over screen, a debug arena: since 2026-12-13 the **practice list**
(`Scenes/Testing/PracticeList.tscn`, `Docs/TestingMode.gdd` §5.1: shipped battles, the player's own,
the last fight, a new battle; Fight or Edit), whose Edit opens the Testing screen, now the editor page
(`Scenes/Testing/TestingSetup.tscn`). On the practice pages it does nothing. On a run's map, in a
shelter, an event or a run's fight it does not open, and says why ("Save & Quit first"). In a test
fight it reads **SETUP** and goes back to the setup.

The screen sets every input a real fight reads — place (an outer realm, or zone 6's gates and
core), world, node level, band, goal, any of the 13 bosses, any map (dealt as a run would, picked,
or the legacy arena), the VOID drawing, realm law, zone 6's variant, gravity and seals, Māra's
sealed powers, day, foe level, seed, node id, a team of up to five with each fighter's HP, bonuses,
ult ring, held item, mushroom and cooldowns, and the backpack — and **FIGHT** plays it as a real
run's fight: permadeath, Tab switching, items, rewards. Every way out comes back to the setup as it
was, with a line saying what happened and what the run would have paid. It opens on **the last
fight** — a test's, or (debug builds) the last fight a run entered. Presets: Save / Save as… /
Delete, in `user://testing/` (never the save slots; a test never saves or deletes a slot).

Unlike §10's staged boss fights (the no-run debug arena: three lives, R to restart), a test fight is
the run's path. Both stay. The check is `Scenes/Testing/TestingCheck.tscn` (`40-QA.md`).

## 13. The collision overlay — every collider, in the map creator's colours (unversioned, 2026-12-13)

> The owner (2026-12-13): "When DBG is on, all item in game shows their collision box (different area have
> different color, we can use the setting in the map creator)"

While DBG is on, every collider of the scene on show is drawn over the world: an outline and a
translucent fill in the colour of its kind of area, above the art and under the HUD, with a small
legend bottom right (the kinds on show and how many of each). It is there wherever colliders are — a
fight, the map editor's Playtest, a shelter's room, a debug arena. A page with no collider shows
nothing, not even the legend. With DBG off the overlay's node does not exist: nothing is listed,
drawn or paid for.

### 13.1 The colours

One table for the editor and the game: `MapObjectArt.OverlayColor` (`MapObjects.gdd` §10 — the map
editor's canvas, its palette pictures and the collider studio draw with it). The overlay asks that
table; it holds no copy. What the editor has no colour for takes one from its collision layer.

| Kind | Colour | From | What is drawn in it |
|---|---|---|---|
| `standable` | `#5DBB63` green | editor: a one-way, or a solid tagged as a top to stand on (`rooftop`, `balcony`, `deck`, `ledge`, `terrace`) | one-way platforms (layer 4), an object's one-ways and tagged tops |
| `solid` | `#8C8577` stone | editor: solid | the map's ground and walls (layer 3), its sealed bounds, an object's solids, a shelter's room |
| `soft` | `#9CCB5A` leaf | editor: soft | soft volumes: bushes, bamboo, crowns, clouds, currents |
| `water` | `#4FA3E0` blue | editor: soft tagged `water` or `lift` | water — an object's collider tagged so, or a tile volume whose tuning is water (`SoftVolume.MediumKind`) |
| `hazard` | `#F08A24` orange | editor: hazard | every `Hazard`, and anything on layer 6 |
| `screen` | `#9B6BD6` violet | editor: screen | the map's screens: a body inside is hidden from foes |
| `trigger` | `#E8C33A` gold | editor: trigger | an area on no layer, which only senses: pickups, goals, triggers, a pool's watch |
| `player` | `#FFFFFF` white | layer 1, the editor's spawn marker *(mine; the owner's to change)* | fighters on the player's side |
| `foe` | `#FF7A6B` red | layer 2, the editor's nest marker *(mine; the owner's to change)* | foes, a BOSS, and what is there to be hit (a destroy objective, a bell's target) |
| `projectile` | `#FF4FD8` magenta | layer 5, the overlay's own *(mine; the owner's to change)* | seeds, bubbles, bottles, a rolling head |
| `other` | `#D8D2C4` pale | no layer: the editor's colour for a collider with no role | a body on none of the six layers, a shape with no owner |

The table in code is `CollisionOverlay.Kinds`. To change an editor colour, change it in
`MapObjectArt.RoleColor`: the editor and the game follow together (the palette's filter badges hold the
same seven as words of their own, `ObjectFacts.Filters`; the check compares the two).

### 13.2 What a collider is

Read from what it was built as, in this order; no object has code for it:

1. its owner is a `Hazard`, or on layer 6 → **hazard**;
2. its owner is a `SoftVolume` → **soft**, or **water** by its tags or its tuning;
3. its owner is a `StaticBody2D` (an `AnimatableBody2D` too): on layer 3 → **solid** — unless the
   editor's tags on the shape make it **standable**; on layer 4, or the shape is one-way → **standable**.
   A static body's layer 1 is not read as the Player's: it is the engine's default layer, and the map's
   builders leave it on beside Ground or Platform (a ground tile is on layers 1 and 3);
4. any other body, and any other area: the first layer it is on, in the order Player, Foes,
   Projectile, Ground, Platform, Hazard → that layer's kind; an area on no layer → **trigger**;
   a body on no layer → **other**;
5. a map's screen (`MapHidingZone`; a polygon with no physics shape) → **screen**. Sky cover is left
   out: it is the soft crown already drawn.

The editor's tags reach the game on the built node: `MapObjectPhysics` writes a collider's tags to the
meta `map_tags` of its shape (solids, one-ways) or its volume (soft). That link existed; nothing was added.

Shapes drawn: `CollisionShape2D` with a rectangle, circle, capsule, segment, convex or concave polygon
(a world boundary and a separation ray as a line), and `CollisionPolygon2D` (filled in Solids mode,
outlined in Segments mode).

### 13.3 Three states *(mine; the owner's to change)*

- **Live**: outline 2 px, fill 28 % — as the editor's own overlay draws a collider. A sensing area
  (`trigger`) is filled 10 %, and not at all when it is more than 12 m each way (a liquid's map-wide
  watch would tint the whole view).
- **Off**: a shape that is disabled, or whose owner takes no part in physics now (on no layer and
  looking at none, its node switched off, an area that neither watches nor can be watched) — a cloud
  that let go, a pool not yet formed. Drawn faint (40 %), not filled. Still on the list.
- **Put away**: off AND hidden — a pooled bubble waiting at the map's origin. Not listed, not drawn.
- **Left out for you** (2026-12-14, the overlap rule, `MapObjects.gdd` §7a): a collider the rule leaves out for the
  player's own fighter now — the windmill's balcony while a sail holds them, the sea while they stand on a boat's
  deck — is drawn as a dashed white outline (`CollisionOverlay.LeftOutColor`), unfilled, and the legend adds a row
  "left out for you  N". Read off the fighter (`CharacterController.Overlap`) every frame; the shapes are drawn again
  only when the set changes. *(The overlap agent's; the owner's to change.)*
- **Ground point** (2026-12-14, the ground point rule, `Gameplay.gdd`): every fighter and foe carries a small diamond
  at its ground point — the middle of the bottom of its box, 0.05 m up, the one point that decides whether it is in a
  soft volume — outlined in the soft colour, filled while the body is in a volume; the legend adds the row "ground
  point (filled: in a soft volume)" while a body is listed. Drawn with the moving shapes, and again when a body goes
  in or out though nothing moved (`CollisionOverlay.GroundPointsDrawn` / `GroundPointsIn` for the checks).
  *(The groundpoint agent's; the owner's to change.)*

### 13.4 How it works, and what it costs

- One node, `CollisionOverlay` (`Scripts/Debug/CollisionOverlay.cs`), named `DbgCollisionOverlay`.
  `DebugManager` adds it to the current scene while DBG is on **and its own layer is visible**, and
  frees it otherwise; after a scene change it makes one for the new scene. A capture tool that hides
  the debug layer ("the frames are of the game") therefore hides the boxes too.
- It draws in the world's canvas at the top z index, so above every art layer and under the HUD (a
  `CanvasLayer`); the legend is on a layer of its own just over the world.
- It only reads. Four times a second (real time) it lists the tree's shape nodes — and at once when a
  collider enters the tree (a shot's box is on it from its first frames; never sooner than 50 ms after
  the last list). Every frame it asks each owner that can move where it is (one question an owner,
  however many shapes it carries) and drops whatever was freed. Shapes of a plain `StaticBody2D` are
  drawn again only when one changes. It asks the physics server nothing and writes to no collider.
- A pooled thing that is sent out again (Pixolotl's bubbles are switched on, not added) is listed by
  the next quarter-second list: its box can be up to 0.25 s late.
- Measured on `vk_harbour_quay` in a Slaughter fight (452 colliders): a list takes about 1 ms, and a
  frame asks 11 owners.
- Read-only list for tools and checks: `DebugManager.Instance.Collisions?.Entries` — each entry has
  its `Node`, `Owner`, `Kind`, `Color`, `Active`, `Moves`, `Transform`, `Form`, `Tags`.

The check is `Scenes/Dev/CollisionOverlayCheck.tscn` (headless; with `-- --shots=<dir>` in a window
it saves a fight, the editor's Playtest and a staged map with DBG on; with `-- --list` it prints
every entry that is not plain ground or a platform).

---

*Update this file whenever debug tooling changes — it is the QA hat's user manual
(golden rule 1 applies to tooling docs too).*
