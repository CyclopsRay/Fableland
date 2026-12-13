# Hand-off — `fix-tsunami`: the tsunami's picture and the function behind it

Branch `worktree-agent-af88a50ea158480a7`, on top of `ec333ea` (v0.22.3). No version bump (the lead lands it).
The owner, 2026-12-13: "the tsunami is not looking good. Try to regenerate the spirit matching our current art style
and complet its function."

Status: **done** (see §8 for what is not).

## 1. The audit (code, docs and a windowed capture of the wave crossing Sunset Beach) — and what became of it

Captures of v0.22.3: `before_*.png`; of this branch: `after_*.png`, `perch_*.png` (§3). Each line: what was wrong →
what became of it.

1. **It floated in the sky.** `MapEventRunner` set the spawn at `safeY + waveH/2`, treating the wave as centred (it
   probed for a `Hazard`, and the tsunami is not one); the wave's origin is its base, so on Sunset Beach its base was
   5 m above the sand and its top 13 m (4 m over the safe line): a body on the sand was never hit, a fighter on the
   tower's roof was (`before_3_mid.png`). → The wave places itself from a `TsunamiCourse`: its foot on the main floor,
   its top on the safe line (checked: `the wave's top must be the safe line`).
2. **It faced the wrong way** (the old curl broke to the right while the wave ran left). → The new picture's face and
   curl lead; mirrored for a wave from the west (checked).
3. **The look** (phase-1 watercolour, blue with a white sticker rim, four jittering frames sliding like a sticker). →
   Repainted in look C from the realm's settled pictures; alive in code (flow inside a fixed outline, foam twinkle,
   spray and mist particles, the foot hidden by the ground). The old sheet is deleted.
4. **Its size against the map** (a 16 × 8 m triangle whose top was a point: "everything under 9 m is hit" was false).
   → 16 m long, as tall as the safe line, its hitbox the painted silhouette down to the map's bottom (swimmers hit).
5. **Where it started and was freed** (8 m past the east edge; freed at a fixed x of −9.375 m). → Its face starts
   2 m beyond the edge it comes from; freed once its wash is 2 m beyond the far edge, on any map (checked both ways).
6. **The side** (`From` read by nothing; the wind fixed west). → `From: east|west` drives the wave, its picture, its
   shove and the wind (checked with a `From: west` map).
7. **The safe line's and cooldown's defaults were literals** (9 m, 20 s in the runner). → The numeric file's `event`.
8. **The warning** (the 3 s rumble ramp was cut at 2 s when the wave came; nothing told the side). → The ramp counts
   from the warning's start and goes on after the wave comes; the scenery leans the way the wave will run. No warning
   *sound* was added (§5).
9. **The restore** (the storm read the canvas in `_Ready`, before `GameManager` paints the map's: it faded from the
   Arena scene's navy and restored the navy). → It reads the authored colours when a storm rises (checked: the sky
   halfway through the warning, and the map's own canvas after it).
10. **The cooldown** (a map event's 20 s counted from the re-arming, 6 s after the wave left). → From the moment the
    wave is freed (`ArenaEnvironmentController.SinceLastWave`; checked: quiet 20 s, the next wave 45 s after).
11. **The trigger tile** (it worked in the editor's Playtest only; a run skipped it: "not a stationary Hazard"). →
    One builder for both (`TsunamiTriggers.ForTile`); the trigger joins the arena's storm by itself (checked in a
    map built as a run builds it).
12. **Its numbers** (`[Export]`s and `const`s in `TsunamiHazard`, literals in the runner and the Playtest, the storm's
    in a C# table). → `Data/Balance/Hazards/Tsunami.json` through `TsunamiNumbers` (`BalanceRegistry.Hazards`);
    `EnvironmentEventDefs` reads it; no number left in an export, a const or a `.tscn` line (the trigger plate's
    `BoxSize` export remains: a tile's footprint, set from the tile registry; the legacy button keeps 1 m).
13. **The cues** (only its hit). → `hazard`/`tsunami.wave`: the water's roar, a half-second loop in the realm's
    medium, from the moment the wave rises beyond the edge until it is freed.
14. **The storm's push on a wide map** (6 s of wind on Sunset Beach's 72 m against 3 s in the old arena;
    `before_4_leaving.png`: the fighter blown into the campfire). → Kept as designed; the owner's (§5).
15. **Docs out of step** (`Realms.gdd` §14's 32 × 16 m and "a third of max HP"; the VK maps GDD's 3 s). → Fixed.

Found on the way: **the lifeguard tower's roof is only partly above Sunset Beach's 9 m line** — its eaves are at
8.9 m, its ridge at 10.6 m (`lifeguard_tower.object.json`); a fighter who slides to the eaves is hit
(`perch_*` pictures; written into `VanillaKingdomMaps.gdd`).

## 2. What was built

- **The course** — `Scripts/Hazard/TsunamiCourse.cs`: side, edges, floor, safe line, bottom (world px); `From(...)`
  takes the event's words and the file's default safe line. A trigger carries one (`TsunamiTrigger.Course`).
- **The wave** — `Scripts/Hazard/TsunamiHazard.cs`: `Configure(course)`; starts/frees by the course; hitbox from
  the art's silhouette (`TsunamiArt`), closed down to the course's bottom; the picture a `Polygon2D` quad over the
  same box (UVs mirrored for a wave from the west) with `WaterFx.SurgeMaterial()`; samples the ground in front once
  (ray casts every 0.25 m on the Ground layer) for the shader's foot; spray and mist `CpuParticles2D` (painterly
  splats); the roar cue; hits each body once with the file's share, no-control time and shove. Placed alone (a
  check's) it runs west from where it stands and is freed past x 0, as before. Its age is on the rewind tape.
- **The art's measures** — `Scripts/Hazard/TsunamiArt.cs` reads `hazard_tsunami.wave.json`.
- **The water** — `Scripts/MapCreation/Runtime/WaterFx.Surge.cs` (`surge`, in `WaterFx.Kinds`, so the content check
  compiles it): a flow map inside a fixed outline (the colour flows, the alpha — the hitbox's outline — never moves),
  foam twinkle, the body under the floor, the ground mask (a float texture read with `texelFetch`, mixed by hand).
- **The storm** — `ArenaEnvironmentController`: the file's storm; the authored colours read when a storm rises; the
  rumble ramp from the warning's start; the wind from the course's side; all triggers disarmed for one storm;
  `SinceLastWave`, `Wave`, `StormUnderWay`, `Calm`, `WavesRaised` for checks and the runner.
- **The event** — `MapEventRunner`: its course (side, safe line, the map's bottom: `MapObjectPhysics` passes the
  height), the file's defaults, `Quiet` = a storm under way or `SinceLastWave < CooldownSec`.
- **The tile** — `Scripts/MapCreation/Runtime/TsunamiTriggers.cs` (`ForTile`, `CourseFor`), used by
  `CombatMapRuntime` (new) and `MapPlaytestController`; `TsunamiTrigger` joins the arena's storm by itself.
- **The legacy arena** — `GameManager.GiveLegacyTsunamiItsCourse` (the canvas, the legacy ground); `Arena.tscn`'s
  `SpawnPosition` line removed.
- **Numbers** — `Data/Balance/Hazards/Tsunami.json`, `Scripts/Data/Numbers/Hazards/TsunamiNumbers.cs`,
  `BalanceRegistry.Hazards`, `EnvironmentEventDefs` (no table of its own now).
- **Audio** — `SfxTable` row `hazard`/`tsunami.wave`; `AudioCheck` knows the word. `ShakeCamera2D.SustainedTrauma`
  (a read-only getter for the check).
- **The art** — `Assets/Sprites/Tiles/VanillaKingdom/Hazard/hazard_tsunami.png` + `.wave.json`, cut by
  `Tools/realm_art/vk_tsunami.py`; `hazard_tsunami_sheet_2x2.png` deleted.
- **Dev** — `res://Scenes/Hazard/TsunamiCheck.tscn` (`Scripts/Hazard/Dev/TsunamiCheck.cs`) and
  `res://Scenes/Hazard/TsunamiShots.tscn` (`TsunamiShots.cs`: the crossing at the game's zoom; `--perch`, `--frames`).
- **Docs** — `Gameplay.gdd` §A.6.1, `MapObjects.gdd` §9 + decision 2026-12-13, `Art/BeachTileSet.md` (the tsunami's
  section), `VanillaKingdomMaps.gdd`, `Realms.gdd` §14, `Feedback.gdd` §6.4, `Audio.gdd`, `Tech/T60` §2, `Tech/T50`.

## 3. Pictures and their provenance

| Picture | Made by | From | Cost | Kept |
|---|---|---|---|---|
| `VKC-VK-BEACH-TSUNAMI` (full size in `ArtOriginals/`, preview `Docs/Art/Realms/VanillaKingdom/components/`, row in its `manifest.json`) | GPT Image 2.5 sunburst, quality high, OpenAI API (`Tools/openai_image`), `--background transparent`, request `req_e32fcfb5272e48b0ad336b2ea4c2cbca`, 2026-12-13 | attached: `VKC-VK-BEACH-A` (the approved beach concept) and `Docs/Art/Realms/VanillaKingdom/ingame/sunset_beach_east_v0223.jpg` (a capture of v0.22.3's generated sea at Sunset Beach's east end); prompt: sheet `VKC-VK-BEACH-TSUNAMI` in `Tools/realm_art/vk_objects_prompts.json` | $0.0577 | yes, first roll |

Why a still and code, not frames or Rika (mine; the owner's to change): an image model's frames drift in shape and
mass (the old sheet's four frames jittered), every frame costs a roll, and the hitbox is the outline — a still keeps
the box and the hitbox one contract, the realm's water is already code (`WaterFx`), and a flow map keeps the gouache
strokes whole while they move. Rika animates characters at 256 px; the wave is 512 px wide on screen. 0 credits.

Pictures for the owner (scratch `/private/tmp/claude-501/s/183330868486/scratchpad/agents2/tsunami/shots/`):
`tsunami_before_after.png` (the same moment of the same crossing, v0.22.3 over this branch),
`tsunami_frames_sheet.png` (six moments of the new wave, 0.1 s apart), `tsunami_crossing_sheet.png` (the warning, the
wave rising out of the sea at the east end, mid-map, leaving, a fighter on the tower's ridge above the line, the whole
map), the full-size captures `after3/after_*.png` and `perch/perch_*.png` (1152 × 648, the game's zoom),
`before/before_*.png`, and `tsunami_cut.png` (the cut: the box and the silhouette drawn on the sheet).

## 4. Spent

- OpenAI API: **$0.0577** of $0.40 (one picture).
- Rika: **0** of 40 credits.

## 5. Choices for the owner (each marked "(mine; the owner's to change)" in the GDDs)

1. The wave's height is the safe line (the event's `SafeAboveM`, 9 m by default) and its length stays 16 m: the
   picture is stretched ×1.16 tall on Sunset Beach.
2. Its body reaches the map's bottom: a swimmer in the sea is hit.
3. It starts 2 m beyond its edge and is freed 2 m beyond the far one (`startBeyondM`, `freeBeyondM`).
4. A trigger tile on a map with a tsunami event takes the event's side and safe line; with none, the east and 9 m.
5. The rumble's 3 s ramp goes on for a second after the wave comes (the warning stays 2 s).
6. One storm at a time: every trigger is disarmed from the warning until the cooldown ends.
7. No warning sound: the roar starts when the wave rises beyond the edge (heard about a second before it is seen on
   Sunset Beach). The realm banks are near their budget (SL 1916 of 1945 KB with the roar); a storm-rising sound
   needs a budget call (Audio.gdd §11).
8. Open, the owner's: the storm's wind pushes for the whole crossing (6 s on a 72 m map): a fighter who does not lean
   against it drifts off a perch, and on Sunset Beach toward the campfire. And the tower roof's eaves (8.9 m) are under
   the 9 m line: raise the roof, lower the line, or keep it as a trap.

## 6. Checks (result lines)

- `res://Scenes/Hazard/TsunamiCheck.tscn` — `TsunamiCheck: OK (73 checks)` (deliberate breaks: §6a)
- `MapContentCheck: OK (5117 checks, 565 tile kinds)` · `PlaytestCheck: OK (60 checks)` · `ForegroundCheck: OK (532
  checks)` · `LiquidLabCheck: OK (52 checks)` · `VfxCheck: OK (1879 checks)` · `AudioCheck: OK (1283 checks)` ·
  `FeedbackCheck: OK (248 checks)` · `BalanceCheck: OK (298 checks, 47 files)` · `DictionaryCheck: … 0 errors, 0
  warnings — PASS` · `RunWalkCheck: OK (2077 checks, 7 worlds)` — then the process aborts at exit (`libc++abi: …
  mutex lock failed`, exit 134): not this branch's, another session's run of the same check on its own branch ended the
  same way the same evening (`agents2/boss/logs/final_RunWalkCheck.log`, 23:38) · `BossFightCheck: OK (761 checks, 16
  boss(es))`.
- `dotnet build`: 0 errors, 0 warnings.

### 6a. Deliberate breaks (each one line, rebuilt, the check failed naming the rule, restored)

| Break | The check's line |
|---|---|
| the hitbox reaches 10 % over the safe line | `arena: the wave's top must be the safe line (966 vs 1024)` · `a body 0.3 m above the safe line was hit` · `the picture's box … must be the hitbox's` |
| freed at the old fixed x of −9.375 m | `arena: the wave must cross the whole map and be freed with its wash 2 m beyond the west edge (… its wash last at 432, expected -128)` · `tile: a wave from the west must be freed … beyond the east edge (freed False …)` |
| a body hit every time it enters, not once | `tile: the fighter must be hit once (2)` |
| the storm keeps the colours read at `_Ready` | `arena: halfway through the warning the sky must be halfway from the map's canvas f4a89f …` · `after the storm the sky must be the map's canvas f4a89f again (is 212638)` |
| the event's quiet time not counted | `arena: the event must be quiet for 20 s after its wave (6.0 s)` |
| a run skips the trigger tile again | `tile: a trigger tile built as a run builds it must join the arena's storm by itself (found False …)` |
| the event's side ignored (always east) | `tile: the tile's wave must come from the map's event's side (west) …` · `a wave from the west must turn the wind east (-1)` · … |
| the picture drawn taller than its hitbox | `arena: the picture's box (4736, 937.6), (1024, 1046.4) must be the hitbox's (4736, 1024), (1024, 960)` |
| the legacy arena's button gets no course | `legacy: the button's wave must run from the canvas's east edge on the legacy ground up to the file's safe line ()` |
| the Playtest skips the trigger tile | `playtest: the Playtest's trigger tile must join its storm with the map's course (found False, …)` |

## 7. For the lead

**A QA-manual entry** (`Docs/Instructions/40-QA.md` §2, and `CLAUDE.md`'s list) — not written there (not mine to edit):

> **The tsunami check** — for the tsunami (`TsunamiHazard`, `TsunamiTrigger`, `TsunamiCourse`, `TsunamiTriggers`,
> `MapEventRunner`, `ArenaEnvironmentController`'s storm, `Data/Balance/Hazards/Tsunami.json`, the wave's picture
> and its measures, `WaterFx`'s `surge`), also `res://Scenes/Hazard/TsunamiCheck.tscn` (headless, about 15 s, under
> a scratch HOME). On Sunset Beach in the real Arena: the wave comes after the event's calm; the warning fades the
> sky from the map's canvas, tints the map, ramps the rumble and turns the wind; the wave starts beyond the east
> edge, runs at its speed and is freed beyond the west edge; its picture's box is its hitbox's, its top the safe
> line, its bottom the map's bottom; its foot finds the sand and goes down with the shore; bodies under the line
> are hit once (on the sand, just under it, in the sea; a crab with the file's shove), a body above it never; the
> map's colours come back; the event is quiet for its cooldown, then comes again after its calm. A map built as a run
> builds it, with a trigger tile and a `From: west` event: the tile joins the storm by itself, a fighter starts it,
> the wave comes mirrored from the west and is freed past the east edge, and the fighter loses the file's share, has
> no control for the file's time and is shoved east. In the Playtest a trigger tile joins with the map's course and
> the storm greys and restores its own sky; the legacy arena's button gets its course. It prints `TsunamiCheck: OK (N checks)` and exits 0.

**Caveats** (symptom → rule → why), for the topic skills (`.claude/skills/` is not mine to edit):

- *fableland-maps* — **A node placed by guessing its origin floats.** Symptom: on Sunset Beach the tsunami's base was
  5 m over the sand; nobody on the beach was ever hit. The runner placed it at `safeY + waveH/2`, as if it were a
  centred `Hazard`, after a probe for a `Hazard` (it is not one) fell back to a literal 8 m. Rule: a moving region
  takes a course and places itself; a check asserts its box against the rule (top on the safe line, foot on the
  floor). Why: a probe that falls back silently hides the mismatch it was written to avoid.
- *fableland-maps* — **A tile kind built in two places is built by one helper.** Symptom: the 1 × 1 tsunami trigger
  worked under the editor's ▶ Play and did nothing in a run (`CombatMapRuntime` logged "not a stationary Hazard;
  skipped"). Rule: the run and the Playtest share the builder (`TsunamiTriggers.ForTile`), and a check builds the map
  the run's way. Why: v0.10.9's lesson again (far soft volumes built only by the Playtest).
- *fableland-feedback-vfx-audio* (or *godot-csharp*) — **Read a colour you will restore when you take it over, not
  in `_Ready`.** Symptom: the storm faded from the Arena scene's navy and restored navy over the map's pink canvas.
  Children are ready before their parent, and `GameManager` paints the map's canvas in its own `_Ready`. Rule: capture
  the authored colours at the storm's rise. Why: a restore is only as right as the moment it was read.
- *fableland-liquids-shaders* — **A drawn outline that is a hitbox must not move.** The wave's water flows by sampling
  displaced copies for colour only; the alpha is the undisplaced sample's, so what is drawn is what is hit. And a
  float texture is not filterable on every GPU: sample it with `texelFetch` and mix by hand.
- *fableland-headless-checks* — **A probe foe left alone wanders into the map's hazards.** Symptom: the check's crab
  walked west into Sunset Beach's campfire and burned before the wave came. Rule: freeze a target foe
  (`SetPhysicsProcess(false)`): its hit intake still runs and its `HitCue` still reports the shove. And **read a
  premise only while the event has not happened**: "the event was quiet before it fired" read `Quiet` on the tick it
  fired (the trigger disarmed by the fire) and failed on a healthy build.

## 8. Not done, not verified

- `BossFightCheck` (its rewind probe instantiates the tsunami alone) was run, not changed: `BossFightCheck: OK (761
  checks, 16 boss(es))`, "the tape: 9 more kinds wound back 0.57 s, each on its path and on again as it flew". A wave
  placed alone keeps its old behaviour (runs west from where it stands, freed past x 0) and rewinds its age with its
  place.
- No warning sound (§5.7); the trigger plate's `BoxSize` stays an export (a tile's footprint).
- The ground mask reads the first Ground-layer surface from above in each column: a floating block of ground would
  hide the wave under it too (no shipped map with a tsunami has one). Rocks tagged solid (the breakwater) stand in
  front of the wave, which reads right.
- The Loong's Palace ride (Realms.gdd §14) is not built; what it would need is written there.
- The dictionary has no tsunami entry (none was asked; the realm entry mentions it).
