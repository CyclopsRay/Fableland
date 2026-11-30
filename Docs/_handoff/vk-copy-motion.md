# Hand-off — each placed copy has a say over its kind's motion (2026-12-01, unversioned)

Session `vk-copy-motion`, on top of `claude/unruffled-robinson-908355` (`ae41029`, the `vk-object-motion`
branch, fast-forwarded from v0.14.4 `11103e7`; it brings the object library with it). Read
`MapObjects.gdd` §5, §7 and Decisions 2026-12-01 first; the KNOWLEDGE caveat "A part's motion is its
copy's" has the two traps.

## What changed

**Two fields on a placed object** (`PlacedObject`, PascalCase in the map file, omitted at default, so
every older map is written byte for byte — every builder was rerun and reproduced its map):

| Field | Meaning |
|---|---|
| `PhaseSec` | seconds this copy's motions run **ahead** of the fight clock: its own `Motion`, its kind's whole-object motion and its parts' — every motion of it but a **struck** one (the bell keeps the time since its strike). Children ride it; their own motions take their own `PhaseSec`. |
| `PartMotions` | `{ "net": { "Type": "path", … } }` — a part's own motion in this copy, by the part's path from the kind's root (`arm/net`, as a socket names it); replaces that part's kind motion. A `null` value stops the part at its rest place. |

**Followers** (`MotionDef.Follows`, `follows` in a kind file). The crane's trolley is now
`{ "type": "path", "follows": "net", "axis": "x" }`: it takes the net's motion **as each copy runs it**
(the map's own loop, the copy's clock) on x. So a map gives the crane's loop **once** (`net`) and the
trolley stays over it by construction. A follower gives only its type, `follows` and an axis; its leader
is a sibling that moves on the clock (not struck, not a follower). A copy may still give the trolley a
motion of its own, which replaces the following. `objectkit.py from-art` writes the follower (the
crane regenerates with only the trolley's motion changed; the other six moving kinds are identical).

**One answer: `CopyMotion`** (`Data/Objects/ObjectPlacement.cs`) — `(Kind, Placed)`: `Shift`, `At(m, t)`
(the copy's clock; a struck motion's own), `Whole`, `Part(def, path)` (override → kind → follower
resolved), `Stretch(m, t)`. `ObjectPlacement.PartFrame(…, t, copy, path)` / `PartFrameAt(…, m, at)`,
`TryFindPart(copy, …)`, `SocketFrame(copy, …)`, `SocketOnMovingPart(copy, …)`, `FindPart(kind, path)`;
`WorldColliders`, `FrameOf`, `MarkerPoint`, `Moves` pose through it (a child on a socket rides its parent
on the parent's clock). Wired through `MapObjectArt` (the part closures resolve once; a struck part is
still posed by `SinceStrike`), `MapObjectPhysics.BuildParts`, the editor's canvas (`GridViewObjects`:
art, stretch, sockets), `ObjectCatalogue` and `ObjectKindPicture` (the kind as drawn). `MapObjectMotion`
itself is unchanged: the closures carry each copy's clock.

**Validation.** `ObjectMotion.Problems` knows followers; `ObjectKindRegistry.FollowerProblems` (kinds:
a sibling leader, on the clock, of the follower's type); the load repair (`MapObjectValidation.RepairMotions`)
zeroes a `PhaseSec` that is not a number, drops a struck motion on a whole object or on a part that
carries more than art, warns (and keeps) a part path the kind lacks; `MapObjectValidation.MotionProblems`
is what the content check asks of every copy in every map. `MapJson.PrepareForWrite` drops an emptied
`PartMotions`.

**mapkit** (`Tools/realm_maps/mapkit.py`): `place(…, phase=, phase_sec=, part_motions=)` — `phase` is a
share of the copy's period (refused when its motions run on different periods, or when nothing runs on
the clock), `phase_sec` seconds; `part_motions` takes motions in a kind file's names or the map's and
writes the map's (`map_motion`); also `motion_period`, `copy_motions`, `kind_part`. For S2:

```python
loop = dict(object_kinds()["vk.crane"]["parts"][1]["motion"], periodSec=20, holdSec=1.5)   # the net's, slower
m.place("vk.crane", 31, 0, part_motions={"net": loop}, phase_sec=3)      # the trolley follows
m.place("vk.boat_rowing", 50.5, -3, phase=0.5)                            # half a swell out of step
```

## Proof

- `Maps/Dev/vk_motion_demo.json` (rebuilt, 74 m wide): a second campfire (`phase=0.5`, 0.3 s) and a
  second rowing boat (`phase=0.5`, 1.8 s) beside the first; the fishing boat a quarter swell ahead (its
  riding claim point with it); the crane on the map's own 20 s loop (the kind's four stops, 1.5 s holds)
  3 s ahead; the bell tower 0.4 s ahead, which its struck bell ignores.
- Content check (`CheckVkMotion`): the arena / Playtest / `ObjectPlacement` parity now covers the offset
  copies (64 art poses); BY HAND against the map's numbers: both pairs of copies sit where their
  `PhaseSec` puts them and out of step; the net runs the map's loop on its clock and not the kind's; the
  rung bell still swings > 10° after 0.2 s (an offset bell would fail). `ProbeVkRide` rides the offset
  crane from its quay stop round its 20 s loop (80/80, 7.3 m up and down, 3.9 m out) and the offset
  fishing boat's deck (18/18). Every map's copies pass `MotionProblems`. Self-tests: `ObjectPlacement`
  (clock, follower over a copy's own loop, struck exception, null stop, follower override, problems),
  the map round trip (the two fields, a null stop, an emptied `PartMotions` not written).
- Editor check: two windmills, one 4.5 s ahead — the canvas shows its sail sockets where the other's
  are 4.5 s later (74 checks).
- Checks (scratch HOME): `dotnet build` 0 warnings · content 3192 · editor 74 · studio 19 · run 2134
  (8 worlds). Time-lapse sent to the owner (`MapObjectShots --times=… --strike --plain`, 1080p for the
  overview, a clamped 4K window for the detail): `vk_copy_motion_detail.gif`, `vk_copy_motion_timelapse.gif`,
  `vk_copy_motion_contact.png` in the group's notes folder.

## Open / follow-ups

- **S2's dressing** can now set the crane's loop and the boats' phases per copy; the loop's numbers
  (14 s with 1.5 s holds at four stops is brisk) are the dresser's call.
- The editor has no inspector field for `PhaseSec` / `PartMotions` yet (maps get them from mapkit); the
  canvas, the Playtest and the arena honour them.
- `render_map_preview.py` still draws parts at their art rest (no motion, so no copy offsets).
- The crane still has no rope between the trolley's hook and the net's ring.
- The content check exits with one leaked `Area2D` — a `TsunamiHazard` the behaviours probe's tsunami
  leaves behind (`--verbose`: orphan `TsunamiHazard`); older than this work, harmless, not fixed here.
- **The bell tower's sprite has its bell painted in** (`bell_tower.png`, under the yoke), so a rung bell
  swings in front of a second, still bell (visible in the detail GIF at 0.45 s). Older than this work;
  the art kit should cut the bell out of the tower (the `bell` part carries it).
