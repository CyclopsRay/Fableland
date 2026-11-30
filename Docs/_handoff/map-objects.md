# Map objects engine — hand-off for the integrator

Branch `claude/map-objects-engine-5cb372` builds `Docs/MapObjects.gdd` (map format 4). Commits are
unversioned; the integrator bumps the version trio and copies the caveats below into `KNOWLEDGE.md`.
The spec's own §16 lists every file; its Decisions log holds every call made where it was silent.

## Phase 1 — data + runtime, static objects (landed)

**What landed**
- Format 4: `Objects` on each layer, `Bounds` and `Events` on the map. A map with none of them is
  written exactly as format 3 (checked on all 47 shipped/dev maps). Old builds read a format-4 file
  with a version warning and keep the new fields in `Extra`.
- Object kinds as files, `res://Assets/Objects/<Realm>/<name>.object.json`, every geometry of §4
  (polygon incl. concave, polyline, circle, capsule, rect, ellipse, arc, bezier, function) sampled
  once by one rule; parts, sockets, motion and behaviour data are in the model (built in phases 4–5).
- `ObjectPlacement` — the one placement answer (frames, parents/sockets, parts, marker points).
- One physics pass for the Playtest and the arena (`MapObjectPhysics`): solid, one-way (turns with
  the object, stays up after a flip), soft (tuned), hazard; markers; sealed bounds. Object art is
  drawn by `MapVisualBuilder`, so cards and screenshots show objects too. Screens already draw above
  the fighters; their hiding is phase 5.
- The tile-kind adapter: any tile id can be placed as an object (art and effect area as the tile).
- Kinds: 9 greybox kinds (`core.grey_solid/oneway/soft/water/current/screen/hazard/trigger/deco`), 5
  marker kinds (`core.spawn/respawn/nest/goal/perch`), 4 VK castle pieces rigged on their art
  (`vk.castle_gatehouse/tower/annex/tub_tree`, each `replaces` its `deco.vkc_*` tile).
- **For the greybox builders — `Tools/realm_maps/mapkit.py`, class `ObjectMap`** (metres, blueprint
  coordinates: x from the west edge, h above the main floor, `bottom` = h of the map's bottom edge):
  `field()`, `fill_under(ground_id, pts)` (terrain cells under a line), `grey(what, rect= | pts= |
  line= | ellipse= | circle= | dome=, tags=, tuning=, soft=)`, `place(kind, x, h, rot=, flip=,
  props=, parent=, socket=)`, `marker(spawn|respawn|nest|goal|perch, x, h, foe=, for=)`,
  `event("tsunami", Trigger={...}, From=..., SafeAboveM=..., CooldownSec=...)`, `write(path)`. Sealed
  by default. Worked example: `Tools/map_objects/build_objects_demo.py` → `Maps/Dev/objects_demo.json`.
  Blueprint item → call: ground→`fill_under` (+ `grey("solid", pts=…)` for an exact slope),
  solid/oneway/soft/water/screen/hazard→`grey(...)` (soft `lift` → `grey("current", ...,
  soft={"medium": False, "flowY": -6})`), deco→`grey("deco", ...)` until the kind has art, markers→
  `marker`, goals' `for` → `**{"for": "claim"}`, perch→`marker("perch", ...)` in order.
  Rotors, moving paths and behaviours wait for phases 4–5 (place them as static greyboxes now).
- `Tools/map_objects/objectkit.py` (Top edge, Trace, `new`, `add`) rigs a kind from its art; the art
  session's `.art.json` sidecars are read, never written.
- Goals: a goal object's `for` now limits which missions use it (`GameManager` asks
  `CombatMapBuild.LevelGoalsFor`). Tile goals serve every mission, as before.

**Checks** — `dotnet build` 0 warnings; content check `OK (2091 checks, 299 tile kinds)` (was 1306),
new lines `objects …` (18 kind files, 298 tiles adapted, parity over 15 objects, landing probe: 5
standable colliders hold a body, 2 steep flanks slide it off); run check `OK (2134 checks, 8 worlds)`.
All headless runs under a scratch `HOME`.

**KNOWLEDGE caveats learnt** (symptom → rule → why)
- *Node names cannot carry data.* Symptom: bodies named `o1:solid` / `o1/sails` were not found by
  name. Rule: Godot replaces `. : @ / " %` in node names; put an object's id in meta
  (`MapObjectPhysics.ObjectMeta`) and only a sanitised label in the name. Why: the rename is silent.
- *A flat-bottomed body stands on a dome's shoulder.* Symptom: Pomegraknight dropped centred on a
  2.5 m dome's 60° flank stayed up. Rule: his collider is a 1.5 m box; its inner corner touches first,
  where the dome is flatter than 45°, so a dome slides you off only beyond its 45° line by half a body
  width. Probe a flank with the body's leading corner over the steep point. Why: the floor test is
  the contact normal's angle, and a box's contact is its corner.
- *A cone's tip is a perch.* A drop on the steepest point next to a 17 px flat apex rests on it.
  Probe a third of the way down a flank.
- *`[ModuleInitializer]` warns CA2255.* Rule: in this (application) assembly it is right for setting
  a lazy provider; suppress with a pragma and a reason. Why: the build must stay at 0 warnings.
- *Format-3 byte-safety.* Rule: a new map-level list is `[JsonIgnore(WhenWritingNull)]` AND
  `MapJson.Save` turns an emptied list back into null; the version moves 3↔4 with what the map uses.
  Why: STJ writes `[]` for an empty list, which would rewrite every map an editor opened.
- *`MapDocument.CreateNew` is used by the checks' probe maps* — making it sealed would add walls to
  every physics probe. Defaults for new maps belong to the editor / kit, not the constructor.

**Open questions**
- `render_map_preview.py` does not draw objects yet (planned with objectkit in phase 3). Until then
  look at a greybox with `MapObjectShots` (40-QA.md) or the Playtest.
- Nest `foe` is carried to the spawn point but the foe spawner does not filter on it yet (phase 5,
  with the other map rules) — say if the greyboxes need it sooner.
- File names: the art session names its sprites `<kind>.png`; kind files here are `<name>.object.json`
  (id without the realm prefix). If the art files use the full id, kinds still find them by the
  `art.sprite` path; only the pairing by eye differs.

## Phase 2 — the editor's Objects mode (landed)

**What landed** — `Objects (O)` on the rail. The dock swaps to an object palette: realm, search
(name, id, tag), "Tile kinds" to place any tile's art freely, and the snap step (off · 1 px · ¼ m ·
½ m · 1 m). On the canvas: objects drawn after each layer's tiles (dimmed off the current layer),
markers as lettered rings, the "Effect areas" toggle draws every collider in its role colour with
sockets and pivots. Click places the armed kind (Shift: onto the surface below); otherwise click
picks (art alpha, or collider with the overlay on), drag moves (snapped; Shift drops a lone object;
let go on a socket to attach), the round handle turns, an empty drag box-selects, Tab walks the
stack under the cursor. Keys: F flip, arrows 1 px / Shift ¼ m, Ctrl+D, Del, [ ] draw order, Ctrl+A,
Esc. Inspector under the layers: id · kind, X/Y in metres, turn, flip, parent and Detach,
Duplicate/Delete/Forward/Back/Drop. Every gesture is one undo step. New maps from the browser
start sealed.

**Checks** — build 0 warnings; content `OK (2092 checks)`; the new editor check
`ObjectEditorCheck: OK (25 checks)` (40-QA.md).

**KNOWLEDGE caveats learnt**
- *Synthetic mouse events do not reach the GUI in a headless run* (keys do). Symptom: a scripted
  click through `Viewport.PushInput` or `Input.ParseInputEvent` never reached the canvas. Rule: a
  headless check drives a Control by calling its `_GuiInput` with local positions, and the Control
  must read the cursor from the events it gets (`GridView.MouseWorld`), not from
  `GetLocalMousePosition()`. Why: there is no OS cursor in a headless display server.
- *An undo step swaps in copies.* `ObjectsCommand` restores the layer's object list from a snapshot,
  so any reference to a `PlacedObject` held across a gesture goes stale — selection is kept by id.

## Phase 3 — the collider studio and objectkit (landed)

**What landed** — the studio (⚙ in the object palette): pens, shapes, vertex edit, Mirror, Top edge,
Trace, sockets, snapping, a drop-test body, Save to `res://` in dev runs. `ArtOutline` (C#) and
`objectkit.py` share the Top edge / Trace rule exactly; Trace stays within 64 points by raising its
tolerance. `objectkit.py from-art NAME.art.json` makes a kind from the art session's sidecar (parts,
sockets, rotate motion, behaviours, hazard scene). `render_map_preview.py` draws objects, their
colliders (`--colliders`) and marker objects (`--markers`). New kind: `vk.miller_hut` (roof one-way
`rooftop`). Art copied, blob-identical, from `claude/vk-art-kit-aaf05d` 9e195f7: `miller_hut`,
`windmill`, `windmill_sails` (PNG + `.art.json`) — if that session re-cuts them, take its version.

**Checks** — build 0 warnings; content `OK (2093)`; editor `OK (25)`; studio `OK (19)`.

**KNOWLEDGE caveats learnt**
- *A word-wrapped Label in a container with no width runs away in height.* Symptom: the studio's
  canvas came out 7,529 px tall and its art was off-screen. Rule: give every autowrap Label a
  minimum width (or a parent that fixes one). Why: wrapping at width 0 puts each word on a line.
- *`SetAnchorsPreset(FullRect)` keeps the offsets*: a Control made in code is still 0 × 0 after it.
  Use `SetAnchorsAndOffsetsPreset`.
- *Frame a view on its first draw with a real size*, not in `_Ready` (or deferred): the size is 0
  until layout runs.
- *Pillow's `ImageDraw` on an RGBA image writes the colour, it does not blend*: draw translucent
  overlays on a layer of their own and `alpha_composite` it.

## Phase 4 — motion and attachment (landed)

**What landed** — one motion clock per built map (`MapObjectMotion`), started by `GameManager` at the
countdown's end (the Playtest starts at once); every moving part, everything attached to it, and
any object with an instance `Motion` is posed from it (rotate, pendulum, bob, path — pure functions
of time). Moving solids/one-ways are AnimatableBody2D (riders ride); moving soft volumes carry what
is inside by their velocity at the body's point (`SoftVolumeSet.FlowAt`, used by
`CharacterController` and `BaseFoe`). Goals on moving parts ride: `CombatMapBuild.LevelGoalAnchors`
+ `GameManager.PlaceAtLevelGoal` (the Collection mission uses it). Editor: ▶ and a time scrubber in
the object dock play every motion on the canvas. `vk.windmill` (from the art sidecar: tower, balcony,
cap, sails part turning −20°/s with four soft sails and four tip sockets) and
`Maps/Dev/windmill_demo.json` (goals on the tips, a drifting one-way cloud).
Blueprint `rotor` → `place("vk.windmill", x, h)` + `marker("goal", 0, -1, parent=…, socket="sails/attach:sail_tip_45")`.
Blueprint `motion`/`path` → `motion={"Type": "path" | "bob" | "pendulum" | "rotate", …}` on `place`/`grey`.

**Checks** — build 0 warnings; content `OK (2135)` (motion parity: 12 moving pieces agree at 3.2 s,
4 goals ride; the cloud holds a body 21/21 over its 10 s period; a body in a sail is carried −20.4°
in 1 s); run `OK (2134)`; boss `OK (298)`; editor `OK (25)`; studio `OK (19)`.

**KNOWLEDGE caveats learnt**
- *Godot renames sibling nodes that share a name to `@Type@<id>`*, an id that differs between two
  builds. Symptom: arena-vs-Playtest pose parity failed on three sail volumes. Rule: give siblings
  unique names (`o1_sails_soft0…3`) and never key a comparison on an auto-renamed name.
- *A carry probe must start where the moving thing is now*: after a 10 s probe the sails had turned
  200°, and the "up-right" sail pointed into the tower; pick the piece by its current pose.

**Open question** — the art note says the sails turn "−20°/s (clockwise on screen)", but in this
engine positive degrees are clockwise on screen (Godot's sense), so −20°/s turns them
counter-clockwise (as the time-lapse shows). One sign in `windmill.object.json` flips it if the
owner wants clockwise.

## Phase 5 — behaviours, events, screens and sky cover (landed)

**What landed** — behaviours by name (`MapBehaviourRegistry`): `temporary` (holdSec 1.5, reformSec 4),
`springboard` (launchM), `shake` (count, cooldownSec, damage — fruit falls evenly over the crown and
hurts foes), `bell` (radiusM, knockback, gullFleeSec, crabAggroRadiusM, cooldownSec), `breakable` (hp);
kind defaults, placed-object `Props` override. Screens (`screen` role) and sky cover (soft + tag
`skyCover`) as `MapHidingZone`s that `BaseFoe`'s sight check consults (gulls honour sky cover).
`MapEventRunner`: `tsunami` on calm / linger, reusing the storm through `TsunamiTrigger.Fire`.
Nest objects' `foe` filters the arena's spawner. `GameManager.MainFloorY` now asks
`MapDocumentQueries.MainFloorY` (same rule, in data). New public hooks:
`CharacterController.Launch(upSpeed)`, `BaseFoe.Provoke()`, `BaseFoe.SkyCoverHides`,
`TsunamiTrigger.Fire()/Armed`. Greybox kinds: `core.grey_cloud`, `core.grey_springboard`,
`core.grey_bell`, `core.grey_fruit_tree`, `core.grey_breakable` (mapkit `grey("cloud" | "springboard"
| "bell" | "fruit_tree" | "breakable", …, props={…})`). Blueprint `behaviour` strings → these kinds
plus `props` (`"springboard 12 m"` → `grey("springboard", line=…, props={"launchM": 12})`).

**Checks** — build 0 warnings; content `OK (2169)`; run `OK (2134)`; boss `OK (298)`; testing
`OK (90)`; editor `OK (25)`; studio `OK (19)`.

**Open questions / not done**
- §13's "a `crabSafe` top is out of a crab's reach (the redrawn crab's contact box)" is not checked:
  the crab redesign lives on another branch; the tag is carried and ready.
- §13's "every VK map: every claim point is reached by the run check's walker" waits for the maps.
- A `MapHitTarget` is struck by melee (radius) attacks; a projectile that only collides with bodies
  passes through it. Protect's core and Destroy's objectives do not ride moving parts yet, and the
  Destroy mission does not use `breakable` objects yet (its objectives are still spawned).
- A behaviour's hit target stays where its object was at rest (a moving bell would leave it behind).
- The tsunami runs from the east only (`From: "west"` needs the wave to sweep east).

## After v0.14.2 (merged back)

- v0.14.2 (f8edbc0) is merged into this branch (701a4c3). The three `.cs.uid` files both sides
  generated take the landed ids; the uids of every script added since are committed.
- New content-check rule, from the integrator's seabed fix: every water object must have a bed —
  ground, a solid or a one-way between its top and the map's bottom under every half metre of its
  width (ground running under the sea counts). A self-test proves it fails a pool with no floor.
  The ten VK greyboxes pass. Content `OK (2592)`; run 2134, boss 298, testing 90, editor 25,
  studio 19 on the merged tree.
- KNOWLEDGE caveat: *Godot writes a `.cs.uid` beside a new script on its first import/run, and the
  repo tracks them* — two branches that each import a new script get different ids for it (an
  add/add conflict). Rule: commit the uid with the script; on a conflict take the side that
  landed first (scenes here name scripts by path, so the id is not referenced).
