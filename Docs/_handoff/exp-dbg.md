# exp-dbg — DBG shows every collider (hand-off notes)

Branch `worktree-agent-adb5f9ab4d376a7c4`, cut from `e20c9a5` (v0.22.0). No version bump (the lead's).
Session of 2026-12-13.

> The owner (2026-12-13): "When DBG is on, all item in game shows their collision box (different area have
> different color, we can use the setting in the map creator)"

## State

- [x] Design and code — builds 0 errors, 0 warnings.
- [x] The check `res://Scenes/Dev/CollisionOverlayCheck.tscn` — green, headless and in a window.
- [x] Pictures taken and looked at (a fight, the editor's Playtest, a staged map).
- [x] `Docs/DEBUG_MODE.md` §13 with the colours table.
- [x] Thirteen deliberate breaks, each caught by a line that names its rule.
- [x] The five other checks named in the brief — green.
- Not done: see "Not done, not verified" at the end.

## What is built

**`Scripts/Debug/CollisionOverlay.cs` (new)** — one `Node2D`, named `DbgCollisionOverlay` in the tree.

- Lists the tree's `CollisionShape2D` and `CollisionPolygon2D` nodes and the map's screens (`MapHidingZone`,
  not sky cover) every 250 ms of real time, and at once when a collider enters the tree (`SceneTree.NodeAdded`;
  never sooner than 50 ms after the last list).
- Follows every frame: one transform read for each owner that can move (anything but a plain `StaticBody2D`),
  and whatever was freed or left the tree goes at once.
- Draws the still shapes in its own `_Draw` (again only when one of them changed, or the camera's zoom by a
  fifth) and the movers in a child node (`Moving`); a legend bottom right on a `CanvasLayer` 0 (over the world,
  under the HUD). `TopLevel`, z index 4096: above every art layer whatever the scene's root is.
- Only reads: no physics query, no write to a collider.
- Read-only list: `Entries` → `Node`, `Owner`, `Kind`, `Color`, `Active`, `Moves`, `Transform`, `Form`, `Tags`,
  `OneWay`; `EntryOf(node)`, `CountOf(kind)`, `Summary()`. The table: `CollisionOverlay.Kinds`.

**`Scripts/Debug/DebugManager.cs`** — `Collisions` (the overlay, or null) and `UpdateCollisionOverlay()`, called
every frame and when DBG is turned off. The overlay exists only while DBG is on AND the debug layer is visible
(the capture tools hide that layer for "frames of the game": they get no boxes). With DBG off: two tests a
frame, no engine call, no node.

**One table of collider colours** — `MapObjectArt.RoleColor(role, hasTag)`, `MapObjectArt.OverlayColor(…)`
(the role's colour, and a solid tagged as a top to stand on is standable green) and
`MapObjectArt.MarkerColor(marker)`. The editor's three copies of the overlay rule now call it:
`GridViewObjects.OverlayColor`, `ObjectKindPicture.OverlayColor`, `ColliderStudio.DrawCanvas`; and
`GridViewObjects.DrawMarker` takes its marker colours from it. Same colours as before, by construction
(ObjectEditorCheck and ColliderStudioCheck are green).

The link from a built collider to its editor tags already existed: `MapObjectPhysics.Tag` writes meta
`map_tags` on a solid's or one-way's shape and on a soft volume. Nothing was added to the builders.

## Files touched

| File | Change |
|---|---|
| `Scripts/Debug/CollisionOverlay.cs` (+`.uid`) | new |
| `Scripts/Debug/Dev/CollisionOverlayCheck.cs` (+`.uid`), `Scenes/Dev/CollisionOverlayCheck.tscn` | new |
| `Scripts/Debug/DebugManager.cs` | `Collisions`, `UpdateCollisionOverlay()`, two call sites |
| `Scripts/MapCreation/Runtime/Objects/MapObjectArt.cs` | `RoleColor(role, hasTag)`, `OverlayColor`, `MarkerColor` |
| `Scripts/MapCreation/Editor/GridViewObjects.cs`, `ObjectKindPicture.cs`, `ColliderStudio.cs` | call the one table |
| `Docs/DEBUG_MODE.md` | §13 (and a line in §1 and §8) |
| `Docs/_handoff/exp-dbg.md` | this file |

Not touched: `project.godot`, the version files, `CharacterController`, `SeagullFoe`, the playtest controller,
the Testing screens, `KNOWLEDGE.md`, `Docs/Instructions/*`, `.claude/skills/`.

## The colours (the whole table is `Docs/DEBUG_MODE.md` §13.1)

| Kind | Colour | From |
|---|---|---|
| standable | `#5DBB63` | editor: one-way, or a solid tagged rooftop / balcony / deck / ledge / terrace |
| solid | `#8C8577` | editor: solid |
| soft | `#9CCB5A` | editor: soft |
| water | `#4FA3E0` | editor: soft tagged water or lift (or a tile volume whose tuning is water) |
| hazard | `#F08A24` | editor: hazard |
| screen | `#9B6BD6` | editor: screen |
| trigger | `#E8C33A` | editor: trigger (an area on no layer: it only senses) |
| player | `#FFFFFF` | layer 1 — the editor's spawn marker (mine) |
| foe | `#FF7A6B` | layer 2 — the editor's nest marker (mine) |
| projectile | `#FF4FD8` | layer 5 — the overlay's own (mine) |
| other | `#D8D2C4` | no layer — the editor's colour for a collider with no role |

## Checks and their result lines (final code, 2026-12-13)

```
CollisionOverlayCheck: OK (96 checks)                    headless; also 96 in a window with --shots; six runs of six green
HudCheck: OK (360 checks)
TestingCheck: OK (127 checks)
ObjectEditorCheck: OK (111 checks)
ColliderStudioCheck: OK (27 checks)
MapContentCheck: OK (5117 checks, 565 tile kinds)
```

The new check's own lines:

```
  table    11 kinds, the editor's seven colours as its palette names them; the closest two (hazard / trigger) 0.24 apart
  off      DBG off: no overlay node, so nothing listed and nothing drawn
  staged   89 colliders, one entry each, kind and colour by the table; 11 tagged shapes in the editor's colours; a body's box 0.000 px behind at worst; freed, parted and new nodes kept up with; nothing changed, a drop lands the same; DBG off clears it
  fight    vk_harbour_quay, Slaughter: 452 colliders: 152 standable, 293 solid, 1 water, 1 trigger, 1 player, 4 foe; a list takes 0.92 ms (four a second), a frame asks 11 owners where they are
  playtest objects_demo in the editor's Playtest: 282 colliders: 16 standable, 259 solid, 4 soft, 1 water, 1 screen, 1 player
  shelter  a room: 4 colliders: 4 solid
```

Pictures (in the scratch folder, not in the repo):

- `/private/tmp/claude-501/s/183330868486/scratchpad/agents/dbg/shots/collision_fight.png`
- `/private/tmp/claude-501/s/183330868486/scratchpad/agents/dbg/shots/collision_playtest.png`
- `/private/tmp/claude-501/s/183330868486/scratchpad/agents/dbg/shots/collision_staged.png`

## Deliberate breaks (one line each; build; the FAIL line that caught it; text written back; rebuilt)

Script: `/private/tmp/claude-501/s/183330868486/scratchpad/agents/dbg/tools/mutants.py` (scratch).

| # | The break | Caught by |
|---|---|---|
| M1 | DBG off still makes an overlay (`Enabled &&` dropped) | `off: with DBG off, eight frames into a scene with a collider, there is no overlay`; `staged: DBG off empties the list at once` |
| M2 | the debug layer hidden keeps the overlay (`&& Visible` dropped) | `staged: with the debug layer hidden there is no overlay` |
| M3 | a collider's editor tags are ignored | `staged: the solid tagged 'rooftop' is drawn in the editor's colour for it (5dbb63; the overlay has 8c8577, kind solid)`, the same for `water` |
| M4 | the owners that move are not followed | `staged: a body's shape follows it every frame (… at most 240.000 px behind)`; `fight: the fighter's box follows the fighter` |
| M5 | a freed node waits for the next list | `staged: a freed node leaves the list within three frames (88 entries before, 88 after)` |
| M6 | polygon nodes are not listed | `staged: one entry per collider (88 colliders in the tree, 87 entries, 0 listed twice, 1 missing)` |
| M7 | a pooled thing at rest is listed | `staged: a pooled projectile at rest … is put away: not listed`; `fight: one entry per collider of the fight (452 colliders, 488 entries)` |
| M8 | the overlay moves what it reads | `staged: no collider's layers, mask, switches, shape or place changed while the overlay watched`; `staged: a body dropped with DBG on comes to rest where it did with DBG off` |
| M9 | sky cover is listed beside its crown | `staged: the screen is listed once; sky cover is its soft crown, not a second shape` |
| M10 | the movers are not drawn | `staged: every listed shape is drawn (72 of 72 still, 0 of 16 moving)` |
| M11 | the editor's table forgets that a tagged solid is standable | `staged: a solid tagged rooftop is standable, as the editor shows it; a solid tagged wall is solid (solid, solid)` |
| M12 | a static body's default layer 1 is read as the Player's | `staged: a static body left on the engine's default layer 1 (no fighter) is other … (listed as player …)` |
| M13 | a collider that arrives waits for the quarter second | `staged: a collider made later is listed within three frames, by a list its arrival asked for` |

Each mutant was killed by a line of its own rule (none by a throw). After the run: clean build, the check
green twice.

## My choices (the owner's to change)

1. **A fighter's box is white, a foe's red** — the editor's spawn and nest marker colours, so the editor and
   the game agree there too. A projectile's is magenta, the one colour that is the overlay's own.
2. **Things to be hit are drawn as foes** (a destroy objective, a bell's or a lava trap's target): they are on
   layer 2, and the rule for what the editor has no colour for is its collision layer.
3. **A sensing area is drawn light** (10 % fill, none when more than 12 m each way): a liquid's map-wide watch
   would otherwise tint the whole view.
4. **Off is faint, put away is absent**: a disabled shape or an owner taking no part in physics is drawn as a
   faint outline; one that is also hidden (a pooled bubble at rest) is not listed at all.
5. **Sky cover is not drawn as a screen**: it is the soft crown already drawn, in leaf.
6. **The overlay follows the debug layer's visibility**, so capture tools that hide that layer get no boxes.
7. **The legend sits bottom right**, clear of the HUD's cluster (bottom left), the mission's lines (top) and
   the DBG / SKIP / TEST column (right, middle). It lists only the kinds on show, with their counts.
8. **Outline 2 px, fill 28 %**: the numbers of the editor's own overlay.
9. **`ShowDebugRanges` is left as it is**: a per-character export, default on, drawing attack ranges; not part
   of DBG. (Joining the two is the owner's call.)

## The QA-manual entry (text for `Docs/Instructions/40-QA.md` §(2); not written there: the lead's file)

**The collision overlay check (v0.22.x)** — run it after touching `Scripts/Debug/CollisionOverlay.cs`,
`DebugManager`'s DBG switch, the colours of the editor's collider overlay (`MapObjectArt.RoleColor`,
`OverlayColor`, `MarkerColor`), how a map's colliders are built or tagged (`MapObjectPhysics`,
`CombatMapRuntime`, `MapCollision`), `MapHidingZone`, or a pool that parks colliders (`Docs/DEBUG_MODE.md` §13).
It holds the table against the editor's palette; shows that DBG off leaves no overlay; stages a map with one
of each kind of area, every form of shape, a fighter, a foe's body, a projectile, a trigger, a pooled thing
and an object whose colliders carry the editor's tags, and asks for one entry per collider with its kind and
colour, the editor's colour for each tagged collider, a body's box on it every frame, freed and new nodes
kept up with, nothing of any collider changed and a dropped body landing as with DBG off; then a real fight on
`vk_harbour_quay`, the editor's Playtest and a shelter's room. Run it under a scratch `HOME` (it opens the
editor on a map it writes to `user://maps_1m` and deletes):

```bash
Godot --headless --path . res://Scenes/Dev/CollisionOverlayCheck.tscn      # exit 0 = clean
Godot --path . --resolution 1152x648 res://Scenes/Dev/CollisionOverlayCheck.tscn -- --shots=/abs/dir   # collision_fight.png, collision_playtest.png, collision_staged.png
Godot --headless --path . res://Scenes/Dev/CollisionOverlayCheck.tscn -- --list   # every entry that is not plain ground or a platform
```

## Caveats worth recording (symptom, rule, why) — for the lead to file in the topic skills

1. **A pooled object at rest is still in the tree with its shapes on** (found in the first fight picture;
   `fableland-kits-combat` or `fableland-godot-csharp`). Symptom: the legend read "projectile 18, trigger 19"
   with nothing in flight — Pixolotl's eighteen pooled bubbles and their terrain probes, parked at the map's
   origin. Rule: a tool that lists colliders asks whether the owner takes part in physics — on a layer or
   looking at one, `ProcessMode` not Disabled, an area `Monitoring` or `Monitorable` — and leaves out what is
   off AND hidden. A shape's own `Disabled` says nothing here. Why: a pool parks a node by switching it off
   (`Monitoring`/`Monitorable` false, hidden, process disabled), not by taking it out of the tree; its layer
   and its shapes stay as they were. Every check of the list was green: the list was right, the legend wrong
   for a reader.
2. **`_Draw` runs in a headless check** (`fableland-headless-checks`). Fact: a `CanvasItem`'s draw call is made
   headless too, so a check can count what a node drew (a counter set in `_Draw` or in a `Draw` signal's
   handler) — mutant M10 "the movers are not drawn" is caught headless. It still has no pixels: where a shape
   lands is seen only in the picture.
3. **A list paced in real time needs a real-time wait in a sped-up check, and a premise held by the clock**
   (`fableland-headless-checks`; the same family as v0.11.2's flash limiter). The overlay lists every 250 ms of
   real time; headless, hundreds of frames pass in that time. The check waits with a clock (`UntilReal`), and
   its "an arrival is listed at once" probe first makes a list itself, waits out the 50 ms gap and asserts that
   the next periodic list is not yet due — otherwise the periodic list can do the arrival's work and the
   probe passes or fails by luck.
4. **`ObjectKindRegistry.Register` before the registry has loaded marks it loaded** (designed around;
   `fableland-map-editor-objects`). A check that registers a kind of its own calls `EnsureLoaded()` first, or
   the shipped kinds are never read in that process.
5. **`RenderingServer.CanvasItemZMax` is a `long`** in the C# bindings: `ZIndex = (int)RenderingServer.CanvasItemZMax`
   (CS0266 says so; `fableland-godot-csharp`).

## Noticed, not changed (it would change physics; the lead's or the owner's call)

- **The map's static bodies are on layer 1 (Player) as well as Ground or Platform.**
  `CombatMapRuntime.CreateStaticCollider`, `MapPlaytestController.CreateStaticCollider`, `MapObjectPhysics.Body`
  and `MapObjectPhysics.BuildBounds` make a `StaticBody2D` and set the Ground or Platform bit without clearing
  the engine's default layer 1: a ground tile's `CollisionLayer` is 5, a platform's 9 (the check's
  fingerprint showed it; `ShelterRoom` and `ArenaBuilder` clear it). So everything that masks the Player layer
  (hazards, a liquid's sense, pickups, a foe's projectile through `CombatTargets.AimMask`) also meets the map's
  terrain. I did not look into which of those rely on it. The overlay does not read a static body's layer 1.
- **`PumpKingShots` leaves DBG on with the debug layer visible**: its pictures will now carry the boxes and the
  legend (the other shot tools turn DBG off again or hide the layer). One line there (hide the layer, or toggle
  DBG off after the swap) puts them back; not changed, not run.

## Not done, not verified

- **The real Shelter scene** was not opened: the check builds a room with `ShelterRoom.Build` and reads its four
  solids. No picture of a shelter with DBG on.
- **Sub-realms** (the Black Prison's and the Duat Gate's own views) were not looked at with DBG on. Their
  colliders are in the same world, far away, so they are listed; how the boxes look through a realm's window
  was not checked.
- **Performance** was measured on one map (452 colliders: about 1 ms a list, 11 owners a frame), not profiled
  on the largest maps or in a window with a frame counter.
- **Stone on stone**: the editor's solid colour (`#8C8577`) is faint over grey masonry; it is the editor's
  colour, kept. If the owner wants the ground bolder in play, that is one colour in `MapObjectArt.RoleColor`
  (the editor follows) or a thicker line in the overlay alone.
- A pooled projectile's box can be up to 0.25 s late (it is switched on, not added to the tree).
- No caveat was written into `.claude/skills/` and no entry into `40-QA.md`: both are the lead's files; the
  texts are above.
