# pixo-rewind — hand-off (v0.15, Pixolotl's Shift as a rewind of the whole field)

Branch `claude/v015-pixo-rewind-f62841`, cut from the integrator at `c772692`. Unversioned
commits; nothing pushed; the version trio, `KNOWLEDGE.md`, `Migration.md` and `HANDOFF.md`
are untouched. Sifu Pangda's kit is untouched (his bottle gained a `PangdaBottle.Rewind.cs`
beside it, which the brief asked for).

## What landed

- **The field's tape** — `Scripts/Gameplay/Combat/Rewind/RewindTimeline.cs` + `IRewindable.cs`.
  One node per fight records, every physics tick, where each thing that moves is and a few
  numbers it adds about its own motion; a driver winds it back and everything travels back
  along its own path, in step.
- **Pixolotl's Shift** drives it (`Pixolotl.Rewind.cs`): held, continuous, never past her
  show-up; let go where the fight should go on from. Her eight frames and their ghosts are
  gone; her passive is now a papel picado **garland** drawn from the tape
  (`PapelPicadoTrail.cs`, replaces `PapelPicadoGhost.cs`).
- **Everything that moves is on it**, each through a partial file beside its kit: fighters and
  bosses (`CharacterController.Rewind.cs`), foes (`BaseFoe.Rewind.cs`), `PomeSeed`,
  `PixolotlBubble`, `CleoStar`, `PumpKingHead`, `PrisonPumpkin`, `PangdaBottle`,
  `PoopProjectile`, the zone-6 shots (`ObolCoin`, `Vajra`, `WrathFireWave`, `MaraNoose`,
  `ChainHook` — `Zone6Shots.Rewind.cs`), the two waves (`TsunamiHazard`, `StyxTideHazard` —
  `MovingHazards.Rewind.cs`) and a loose DD (`DdCreature.Rewind.cs`).
- **Look and sound**: cues `shift.catch`, loop `shift.rewind`, `shift.arrive` (owner
  `pixolotl`) and loop `rewind`, `rewind.unspawn` (owner `world`); three VFX rows, two SFX
  rows, and `RewindTapeView` — a tape treatment of the world's picture, under the HUD.
- **Proof**: `ProbeTheTape` in the boss check (`BossFightCheck.Rewind.cs`), and a dev tool
  that films a rewind in a real fight (`Scenes/Dev/RewindCapture.tscn`).
- **`Docs/Pixolotl.gdd` v1.4**: Passive, Shift, the bubble rules that mention Shift, the
  summary tables, design notes, implementation notes and a decisions-log entry rewritten.

## Design note

A tape, not frames. The timeline keeps one sample per tick per thing (position, rotation and
a 28-byte state the thing fills itself) in a 3 s ring. While Shift is held the timeline stops
recording, switches every recorded thing's `_Process` / `_PhysicsProcess` off (and an Area's
monitoring), and each tick places everything at the interpolated sample its cursor has
reached; the cursor moves at the driver's rate (0.4× rising to 1.5×). When Shift is let go —
or Pixolotl's own stretch of tape runs out — every thing takes the state of the sample it
stands on (`RestoreRewind`), the wound part of the tape is dropped, and the fight plays on.

Kits do not know the tape exists: support is a `*.Rewind.cs` partial that adds `IRewindable`
(what kind of thing, whether it is live, capture / restore of its own few numbers, how it is
unspawned). The timeline finds things by watching nodes enter the tree. Pixolotl's show-up
needs no explicit mark: a Tab switch makes a new body, and a body's first sample is its
beginning — so I did not override `OnSwitchedIn()` (pixo's landing effect can have it to
itself; no merge collision).

## Decisions for the owner (each is mine; say which to change)

1. **A whole trail, not chosen timepoints.** One sample every physics tick. It is exact at
   every bounce, landing and blink, and it is cheap: 44 bytes a sample, under 8 KB a thing,
   about 0.6 MB with a full field; rings are pooled. Measured with 64 shots, 12 foes and a
   fighter: 35 µs a tick recording, 125 µs rewinding, 0 bytes allocated (T40's budget for
   gameplay is 4000 µs a frame). Sparse keys would save two thirds of the memory and cut the
   corner wherever something kinks between two keys. Between ticks the tape interpolates, so
   any speed is smooth.
2. **"Everything" is everything that moves** — her, foes, bosses, every projectile of both
   sides, the two waves, a loose DD. Foes are included because a rewind in which foes kept
   acting forward does not look or play like a tape (a gull would drop a fresh poop downward
   while older ones rise), and going back to how the field stood is what un-corners her.
3. **Outcomes are not undone**: damage dealt and taken, hit registries, deaths, statuses,
   cooldowns, ammo, ult charge, mission progress, realms, the map. A rewind that gave foes
   their HP back would be a skill that deletes its own side's work, and undoing kills would
   reach into missions, drops and the run. Her own heal stays as it was (below).
4. **A projectile wound back past its launch is unspawned, and nothing is refunded** (no
   ammo, no cooldown; PumpKing's head returns to him). Erasing a hostile volley fired inside
   the window is the skill's defence; losing her own volleys fired inside it is its price.
   *The other reading of your words* — "go back … until the timepoint when they are created"
   — is that a shot stops at its muzzle and flies again when the tape stops. That is one line
   per kit (`RewindKind.Body` instead of `Shot`); it would make the rewind a pure replay of
   her own bubbles and remove the erase.
5. **The tape is 3 seconds.** At her 7 m/s that is the 21 m route her eight frames spanned.
   One number: `CharacterTable.Pixolotl.TapeSeconds`.
6. **The hold**: a 0.12 s catch that cancels for free (was 0.375 s before the first jump),
   then the tape rolls at 0.4× and reaches 1.5× in 0.4 s. A full 3 s takes about 2.2 s of
   holding — close to the old 2.4 s of invincibility. The cooldown (15 s) starts when the
   tape starts to roll. All in `PixolotlDef` (`ShiftCatchSeconds`, `ShiftRateStart`,
   `ShiftRateMax`, `ShiftRampSeconds`, `ShiftMinTapeSeconds`).
7. **Her arrival is kept**: half the HP she lost since the point she arrives at, 25 damage
   and 1 s Trapped in the 3 m × 3 m square, 0.25 s of recovery. Since foes are wound back
   with her, the square now catches what was beside her *then*; it is a safety net, no longer
   the main event. If you want the rewind to stay an attack, the square could grow or the
   trap could apply to everything the tape touched.
8. **The tape records in world time**, one clock for everyone. Her E does not lengthen it; it
   lets her cover more ground inside the same 3 s. Flags are still hung every 0.3 s of her
   own time, so E's "10 frames" end condition is unchanged (10 flags).
9. **The waves are pushed back, not removed.** A tsunami or the Styx tide wound back to where
   it rose waits there and comes again. I did not want one Shift to delete a mission's or
   the final boss's wave.
10. **A realm's edge cuts a tape.** A body carried into or out of the Black Prison (or cleo's
    blackhole) is not dragged back across the gap: its tape restarts where it arrived. The
    rule is a jump of more than 300 m in one tick (realms are 1250 m apart).
11. **Nothing acts during a rewind**, and what comes to the field during one waits until it
    is over. Hazards on the ground and the map's moving pieces do keep running.
12. **The ghosts became a garland**: a marigold string along her real path (jumps included)
    with a cut-paper flag every 0.3 s in marigold, her pink, deep marigold and her cyan. It
    is reeled in as she rewinds. The flag is drawn in code — `NOTE(art)` in
    `PapelPicadoTrail.BuildFlag`. The garland is her body's: it leaves with her on a Tab.
13. **The rewind's look** is a treatment of the world's picture, not of bodies: lines slip a
    little, colours fringe, the picture pales toward old paper, a soft band rolls down. The
    HUD is untouched. Nothing flashes (Feedback.gdd §5.4) and the moving parts follow the
    Flash comfort setting. **Sound**: a chatter of rising chirps over the reel's air (loop),
    and a thump with the octave on arrival. No sound of its own for the catch (audio memory).
14. **The arena starts the tape only for a party that has her** (`CharacterTable.WindsTheTape`),
    from the fight's first tick; a party without her records nothing.

## Not done, or weaker than it sounds

- **Seeds in the real arena**: proven by the probe (a seed thrown from 60 m) and filmed in
  the arena (`rewind_seeds.gif`), but on this base a seed flies only about half a second from
  level ground, so the window to Tab and rewind it is small. pomo's higher seeds widen it.
- **Probed**: Pome seeds, the Ferryman's coin (the other side), her bubbles, a crab, herself;
  and, each on its path through a rewind and on again as it flew: Sifu Pangda's bottle, a
  prison pumpkin, the Asura's fire wave, Māra's noose and chain hook, a seagull's poop, the
  tsunami. **Compiled, not probed**: Cleopastar's star and PumpKing's head (both are being
  remade — to probe after the refit), the vajra (it needs its thrower), the Styx tide, DD.
  The realm cut (decision 10) is by construction, not by a probe.
- **A boss's kit state is not on the tape** — only its place, velocity and facing. A boss in
  the middle of a skill goes on with that skill from the older place.
- **Bodies do not play their clips backwards** while they travel back; Pixolotl plays her
  `rewind` clip, everyone else keeps the clip they had.
- **No "not yet" feedback** when Shift is pressed with under 0.25 s of tape.
- **Second turn (after the other kits land)** — expected refits, all in my own files:
  `PumpKingHead.Rewind.cs` (pumpking removes `_grounded`, `_stillTimer`; `Explode` changed),
  `CleoStar.Rewind.cs` (cleo remakes the star; `CleoSun` / `CleoBlackhole` / `CleoLaser` may
  want hooks or none — see `Docs/_handoff/cleo.md` "For pixo-rewind"), `PomeSeed.Rewind.cs`
  (fields unchanged per pomo; fire patches are not on the tape), `PixolotlBubble.Rewind.cs`
  (pixo's `Deactivate()` gains a pop cue — decide whether an unspawn should pop), the GDD's
  version line and speed numbers, `PixolotlDef` (pixo edits the same row), and the audio
  budget (below). Then re-film `--take=seeds`.

## Checks (all headless, scratch `HOME`, on the final code)

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |
| `BossFightCheck` (with `ProbeTheTape`) | OK — 365 checks (334 before the "every other kind" probe) |
| `TestingCheck` | OK — 90 checks |
| `RunWalkCheck` | OK — 2163 checks, 8 worlds |
| `FeedbackCheck` | OK — 251 checks |
| `VfxCheck` | OK — 1337 checks |
| `AudioCheck` | OK — 1112 checks; pixolotl's bank 564 → 600 KB (+36 KB), total 7.69 of 8.00 MB |
| `PixolotlAnimCheck` | OK — 240 checks |

`ProbeTheTape` measures (the `boss  the tape:` lines): 1.12 s of tape wound back in 0.88 s;
every rewinding thing within 0.000 px of the path it flew; a shot older than her show-up is
within 0.01 px of where it stood at that moment and then flies on within 0.01 px of its first
flight for 20 ticks; a shot fired after is unspawned within 1 m of its birth; she stops
within 1 px of her show-up; let go after 0.6 s she stands on her own path 0.79 s back with
2.18 s of tape left; on the field 4 s she goes back exactly 3 s; a crab is walked back along
its path and keeps its 100 HP wound; seven more kinds wound back 0.58 s, each within
0.75 px of its path, on its own sample when Shift is let go, and within 0.01 px of its first
flight for the 15 ticks after; 95 things on the tape cost 35–41 µs a tick recording and
125–133 µs rewinding, 0 bytes.

**Mutation run** (two rules broken at once, then restored): with a seed's velocity left out
of `RestoreRewind` and the unspawn switched off, the boss check failed by name — "a seed
fired after her show-up must be unspawned", "6 of her bubbles outlived a rewind past their
volley", "a shot strayed 920 px from the path it flew the first time".

In the real arena (the capture tool's log): `the tape runs back; 2.33 s of it behind her` →
`the tape stopped after 2.31 s` in 102 ticks, Shift still held — her show-up ended it.

## Shared files I touched (my rows only)

- `Scripts/Presentation/Vfx/VfxTable.cs` — a block of three rows of its own, `// ── the field's
  tape`, placed just before `// ── flow (§6.4)` (not at pixo's insert point after PumpKing).
- `Scripts/Presentation/Audio/SfxTable.cs` — `TheTape();` after `WorldAndHazards();` in the
  static ctor, and the method `TheTape()` just before `FlowAndUi()`.
- `Scripts/Data/CharacterTable.cs` — inside `PixolotlDef` and the `Pixolotl` row: removed
  `FrameCapacity`, `GhostFadeSeconds`, `GhostForceFadeSeconds`, `ShiftFirstIntervals`,
  `ShiftSlowJumps`, `ShiftLaterIntervals`; added `TapeSeconds`, `ShiftCatchSeconds`,
  `ShiftMinTapeSeconds`, `ShiftRateStart`, `ShiftRateMax`, `ShiftRampSeconds`,
  `ShiftHealShare`, `ShiftArrivalHalfM`; and `WindsTheTape(id)` just above the row.
- `Scripts/Presentation/Dev/VfxCheck.cs` — three `NamedCues` tuples after the hazard `tick` one.
- `Scripts/Presentation/Audio/Dev/AudioCheck.cs` — two words after the hazard `tick` words.
- `Scripts/Bosses/Dev/BossFightCheck.cs` — one line, `await ProbeTheTape();` after
  `ProbeSwimmingTakesSides()`; the probes are in the new `BossFightCheck.Rewind.cs`.
- `Scripts/Protagonists/Pixolotl/Dev/PixolotlAnimCheck.cs` — one type name
  (`PapelPicadoGhost` → `PapelPicadoTrail`).
- `FeelTable.cs` — not touched.

**Engine code** (minimal):
- `Scripts/Orchestration/Arena/GameManager.cs` — `ConfigureBattleParty`: eight lines that
  ensure the tape when the party has a fighter who winds it.
- `Scripts/Presentation/Feel/FeelDirector.cs` — `_Ready`: one line adds `RewindTapeView`.
- `CharacterController.cs`, `BaseFoe.cs` — not edited; each gained a `.Rewind.cs` partial.

**Pixolotl's own files**: `Pixolotl.cs` — only Shift and the trail (the frame class and
lists, the Shift case of `_Process`, `HandleSkill1`, `StopTape()` in
`ResetDebugCombatState` and `_ExitTree`, the frame dots in `DrawDebug`; `StoreFrame`,
`RewindOneFrame`, `ResolveShift`, `CancelShift`, `ApplyArrivalEffect`,
`RewindOwnedBubbles`, `ResolveSafeFramePosition`, the ghost pool moved out or removed).
`PixolotlBubble.cs` — `Rewind(float)` removed and the class comment; nothing else.

## Caveats for KNOWLEDGE.md (v0.15)

### Saving a frame takes longer than a frame: film with `--fixed-fps 60`, and press buttons at the start of a tick (v0.15, pixo-rewind, capture tooling)
- **Symptom:** a tool that saved a PNG every second tick filmed a 1.5× rewind as a 5× one
  (2.88 s of tape in 32 counted ticks), seeds "landed" in a third of their flight, and one
  Tab in three was never seen.
- **Rule:** run a filming tool with `--fixed-fps 60` (before the scene path), so each frame is
  exactly one physics tick whatever the save costs. And press a button only right after
  `await ToSignal(tree, PhysicsFrame)`, never right after awaiting `FramePostDraw`.
- **Why:** a 50 ms save makes the engine run up to eight physics ticks in the next frame, so
  a tool that counts awaited ticks undercounts the game's. And a press made in the draw
  phase is stamped with a process frame that is already over: `IsActionJustPressed` is false
  in every `_Process` that follows.

### A system that switches other nodes' processing off must hand them back on every way out (v0.15, pixo-rewind, designed in)
- **Rule:** the timeline restores `_Process` / `_PhysicsProcess` / monitoring at `End()`,
  when a held node leaves the tree, when it unspawns a node, when the timeline itself leaves
  the tree, and by itself as soon as the driver's body is gone. The driver also ends it from
  `_ExitTree` and `ResetDebugCombatState`. It saves each node's flags as they were — the
  arena already switches a retired body's processing off.
- **Why:** nothing else would. A fight whose driver was freed mid-rewind would stay frozen.

### A projectile that is switched off and on again re-reports what it overlaps (v0.15, pixo-rewind, designed in)
- **Rule:** turning an Area's `Monitoring` back on raises `body_entered` again for every body
  inside it. A shot with a hit registry (a bubble, the vajra, a fire wave) ignores the
  repeat; a first-contact shot (a seed, a coin) placed inside a body resolves at once.
  Things wound back together are put back where none overlapped; only something that was
  not on the tape (a moving deck) can be in the way.

### `node_added` comes before `_Ready` and before the spawner places the node (v0.15, pixo-rewind, designed in)
- **Rule:** take a node's first sample on the next physics tick, never inside `NodeAdded`: at
  that moment a fighter is still at its scene's origin and a seed has no velocity.
  `ReplacePlayerNode` and every `Spawn` in the checks add first and place after.

### A probe that puts a body back "exactly" must not have spawned it inside the floor (v0.15, pixo-rewind, the boss check)
- **Symptom:** "she stopped 0.3 m from where she showed up" — the stage's usual spawn height
  suits Pomegraknight's shape and left Pixolotl a few pixels in the floor; her arrival moves
  her to the nearest free spot (0.25 m steps), as designed.
- **Rule:** the probe spawns her in open air (`PadPixolotl`), as after a Tab in a jump.

### A kit's extra file is a partial named `Kit.Something.cs` (v0.15, pixo-rewind, reference)
- Godot maps a script to the file whose name is the class's; a second partial file named
  `PomeSeed.Rewind.cs` is ignored for that and can add an interface and members, private
  fields included. Implement interface properties as public members (they show up as
  read-only script properties, harmlessly).

## For HANDOFF / Migration (one paragraph)

Pixolotl's Shift rewinds the field: `RewindTimeline` (Scripts/Gameplay/Combat/Rewind) tapes
everything that moves in a fight whose party has her, and Shift winds it back in continuous
motion, never past her show-up; a projectile wound past its launch is unspawned; outcomes
(damage, HP, deaths, cooldowns) are never undone. A new projectile joins with a
`*.Rewind.cs` beside its kit. `RewindCapture.tscn` films it (`--fixed-fps 60`).

## Pictures (all in the repo, `Docs/_handoff/pixo-rewind/`, with a `.gdignore`)

- `rewind_seeds.gif` — the owner's case in the real arena (VK, Slaughter): Pomegraknight
  throws her seeds at the top of a jump, Tab brings Pixolotl in, she fires a volley, Shift:
  she rises back, her bubbles are wound into her and unspawned, the seeds — older than she
  is — travel back to where they were at her show-up, stop, and fly again. 2.1 MB.
- `rewind_seeds_strip.jpg` — ten frames of the same, at full resolution.
- `rewind_run.gif` — a 2.3 s rewind: she ran, jumped and fired twice; the garland is reeled
  in as she goes back over her jump, and the tape stops by itself at her show-up. 1.6 MB.
- `rewind_run_strip.jpg` — eight frames of it.
- `garland.jpg` — the garland along her run and her jump, before Shift.
- `tape_look.jpg` — the view's treatment while the tape runs back, enlarged ×2.

How to film again: `open -g -n -W --env HOME=<scratch> -a /Applications/Godot_mono.app --args
--path "$PWD" --resolution 1152x648 --fixed-fps 60 res://Scenes/Dev/RewindCapture.tscn --
--out=<dir> --take=seeds|run --every=2`.
