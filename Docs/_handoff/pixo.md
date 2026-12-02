# Hand-off — pixo (Pixolotl, v0.15: everything but Shift)

Branch `claude/v015-pixo-0a1deb`, cut from the lead's `c772692`. Every commit is unversioned;
the lead bumps the version on merge. Shift (the global rewind, its trail, ghosts and cues) is
pixo-rewind's and is untouched here.

## What landed

| Commit | What |
|---|---|
| `770cc3a` | Base move speed 10 → **7 m/s**; GDD Movement table and a v0.15 note |
| `c4976f6` | Bubbles: a 2 m **foe trigger**, a 0.4 m **Ground-only core** (passes one-way platforms), a 0.9 m **sprite** (Unity's art, cut by `Tools/pixolotl/cut_bubbles.py`); named hit `ba.bubble`; pop cue; `PixolotlKitCheck` (new) |
| `7be9c1e` | Her cues and every VFX/SFX row but Shift's; VfxCheck / AudioCheck vocabularies |
| `a5acec1` `8091a8d` | **Burbuja de Llegada** (Tab arrival via `OnSwitchedIn`): a bubble that swallows the first hit, then pops; **floating identity** (a 0.45-gravity fall, a drawn hover); `PixolotlShell` (new) |
| `c5bb9c8` | `Docs/Pixolotl.gdd` v1.4 (not its Shift section) |
| `4fa62b9` | **Tiempo Muerto**, her ultimate — a **proposal**: `PixolotlTimeout` (new), Unity's `Pixo_super` as the `super` clip, Feel rows |
| `954d8f1` | GDD: the ultimate, with open questions |
| `d6a53fc` | A see-through shell; the captures below |

## Decisions for the owner

1. **Move speed 7 m/s** (was 10). Below the 8 m/s fighters, above Sifu's 6.5: a fragile zoner
   walks, and E (1.5× local time → 10.5 m/s) is how she outruns. Measured in play: 7.00 m/s.
2. **Bubble sizes: drawn 0.9 m, foe reach 2 m, terrain core 0.4 m.** The foe reach keeps the
   old 2 m so her damage coverage — the balance — is unchanged; only the picture and the
   terrain contact shrank. Platforms are passed entirely (the core does not even see the
   Platform layer); solid Ground still pops a bubble; SoftVolumes are passed as before.
3. **The bubble art is Unity's own**, already in the checkout (`Bubble/PixelBubble.png`,
   which the GDD said was missing): cut and resized, not repainted, so no OpenAI spend
   ($0 used). Pink is her bubble; **cyan is time** (the ult's seals, E's feedback).
4. **Landing effect — Burbuja de Llegada:** on a Tab switch-in she is sealed in a 2.6 m bubble
   for 2 s; the first hit that reaches her is swallowed whole (no HP, no shove, no stun — a
   named hit filter), and the bubble pops for 20 to foes within 2.5 m; untouched it pops by
   itself at 2 s. Why: a Tab is how a 150 HP zoner walks into a fight already going; the bubble
   buys her the first blow. The pop is small so Tab is not a damage button. Hazard ticks are
   not hits and still land. It never touches Papel Picado frames or her local time.
5. **Floating identity:** falling in the open she feels 0.45 of gravity (Down cancels it, so
   she can still drop fast); the rise is untouched (8 m, 0.5 s). A full jump comes down in
   0.73 s instead of 0.5 (measured). Her sprite rides a *drawn* 0.2 m hover, bobbing 0.06 m at
   0.7 Hz over a soft shadow; her collider and feet stay where every fighter's are, so landing,
   platforms and hits are unchanged. Why drawn and not physical: a body that really floated
   would change every floor, coyote and slope rule for one character.
6. **Ultimate — Tiempo Muerto (a PROPOSAL):** the full ring; a wave to 8 m in 0.4 s seals every
   foe it reaches "out of time" (10 damage, a stun to the end of the time-out, Trapped,
   silenced, a cyan bubble on it); her time runs on and her bubbles keep hitting; 3.4 s after
   the cast every seal pops for 60. Why: it stops time where Shift turns it back, so the two
   cannot be confused; *tiempo muerto* is both a sports time-out and "dead time" (Día de
   Muertos, her papel picado). The pose is Unity's unused `Pixo_super` sheet. Open questions
   are in the GDD (bosses' share of the stun, a damage "bank" instead of the flat pop, the
   name, a sub-realm or not).
7. **Presentation:** every cue of hers but Shift's has a VFX row (pixel art) and a sound row
   (her TF medium). One clip per sound row (no variants, no bursts) to stay inside the shared
   audio budget — see "For the lead".

## Caveats for KNOWLEDGE.md (v0.15)

### A non-monitorable Area2D never sees a StaticBody2D (v0.15, Pixolotl's bubbles)
- **Symptom:** the bubble's new terrain probe (`Monitorable = false`) flew straight through a
  solid wall: `GetOverlappingBodies()` was 0 inside it, while a point query found the wall.
- **Rule:** an Area2D that must detect static terrain stays **monitorable**; to keep others from
  finding it, put it on **no layer** (`CollisionLayer = 0`) instead.
- **Why:** Godot files a non-monitorable area in its static broadphase tree, which pairs only
  with moving objects — so it still sees fighters and foes, never walls or tiles. Proven in
  `PixolotlKitCheck`'s wall stage (three probe areas: only the monitorable ones saw the wall).

### An Area2D's monitoring cannot be switched inside the signals it is flushing (v0.15)
- **Symptom (latent since v1.1):** a pooled bubble that hit terrain called `Deactivate()` from
  its own `body_entered`, which sets `Monitoring = false` — Godot refuses that ("Function
  blocked during in/out signal") and the area stays monitoring.
- **Rule:** from a physics callback, stop counting at once (`_active = false`, hide) and leave
  the physics world deferred (`CallDeferred`), re-checking that the object was not rented again
  in between.
- **Why:** monitoring/monitorable switches are locked while the area emits its in/out signals
  (and `monitorable` while any query flushes).

### A body that enters adopts every bubble still in the group (v0.15, a check's trap)
- **Symptom:** `PixolotlKitCheck` freed the last stage's bubbles and spawned her the same frame;
  her volley fired nothing.
- **Rule:** after freeing `pixolotl_bubble` nodes, wait a frame before making her again.
- **Why:** `RegisterExistingBubbles` (Tab-switch survival, GDD) adopts every bubble in the
  group — 18 queued for deletion fill her pool, and `WarmBubblePool` then adds none.

### Every VFX row needs its own id; an authored strip is per id (v0.15)
- **Symptom:** VfxCheck: "two rows share the id 'pixo_bubble_pop'".
- **Rule:** one `Id` per row; two rows that want the same authored strip get two files
  (`Assets/Vfx/pixel/pixo_bubble_pop.png`, `pixo_arrival_pop.png`).
- **Why:** `VfxTable.SelfTest` checks id uniqueness; the sheet lookup is by (style, id).

### Under the headless speed-up a tapped button is read a frame later — wait for frames, not ticks (v0.15)
- **Symptom:** `PixolotlKitCheck`'s ult stage passed twice, then failed ("the ring was not
  spent") on an unchanged path: it tapped Ult and judged 3 physics ticks later.
- **Rule:** after `VirtualPad.Tap`, wait on the outcome (`Until(...)`) or on process frames
  (`SceneTree.ProcessFrame`), never on a fixed handful of physics ticks.
- **Why:** a kit reads its buttons in `_Process`; a check that speeds Godot up 6× runs several
  physics ticks per process frame, how many depending on the machine's load — so a 3-tick wait
  sometimes ends before the frame that reads the tap.

### A protagonist's sound bank is priced by its clips, not its seconds (v0.15)
- **Symptom:** her first rows (24 clips, ~5 s of bodies) cost +366 KB and failed AudioCheck's
  five-protagonist budget on their own.
- **Rule:** one clip per row (`Vary(1, …)`, pitch jitter instead of variants), no bursts, few
  tag cases. Trimmed to 14 clips: +201 KB.
- **Why:** every clip carries the medium's tail; short bodies do not make it cheap.

## Checks run

Final round on `d6a53fc`, all under a scratch HOME: `dotnet build` **0 warnings, 0 errors**;
BossFightCheck **OK (298 checks, 13 bosses)**; TestingCheck **OK (90)**; FeedbackCheck **OK
(251)**; VfxCheck **OK (1475)**; AudioCheck **OK (1136**; memory: pixolotl 765 KB, the five
protagonists 3.22 of 3.30 MB, total 7.85 of 8.00 MB); PixolotlAnimCheck **OK (249)**;
**PixolotlKitCheck OK (49)** — `Godot --headless --path . res://Scenes/Dev/PixolotlKitCheck.tscn`:
speed, platform pass-through, wall pop, reach, arrival, float, ult. After it, the last commit
(the arrival pop's realm check; condition-based waits in the two Pixolotl checks): build 0/0,
PixolotlKitCheck OK three runs in a row, PixolotlAnimCheck OK (249), TestingCheck OK (90).
Measured: walk 7.00 m/s; jump peak 8.27 m (the 60 Hz step adds 0.27), up 0.50 s, down 0.73 s
floating, 0.53 s with Down held. Captures: the same check in a window, `-- --shots=dir`.

## Shared files touched

- `Scripts/Data/CharacterTable.cs` — `PixolotlDef` (+ bubble sizes after `BubbleRiseSpeedMps`,
  + arrival/float/ult numbers after `EMaxRealSeconds`) and the `Pixolotl` instance (the same
  two spots; `MoveSpeedMps` 7). No other block.
- `Scripts/Presentation/Vfx/VfxTable.cs` — `Hits`: four rows after PumpKing's; `Cues`: a
  Pixolotl block after PumpKing's head block, before `// ── world`.
- `Scripts/Presentation/Audio/SfxTable.cs` — `Pixolotl();` after `PumpKing();`; the method
  before `// ── The beach's foes`.
- `Scripts/Presentation/Feel/FeelTable.cs` — two rows (`ult.cast`, `ult.resume`) before the
  `// PumpKing's head goes off` comment.
- `Scripts/Presentation/Dev/VfxCheck.cs`, `Scripts/Presentation/Audio/Dev/AudioCheck.cs` —
  her cues in the vocabulary lists (after the hazard-tick lines; attacks after the foe lines).
- Engine: **none** (the `OnSwitchedIn` hook was already there).
- `Scenes/Pixolotl.tscn` — rebuilt by `Tools/rika/animator.py build pixolotl` from
  `Tools/rika/animators/pixolotl.json` (+ the `super` clip). **If pixo-rewind also changed the
  clips, merge the JSON and run the build again** rather than merging the generated text.

## Notes for the merge with pixo-rewind

- `PixolotlBubble.cs`: only `_Ready` (shapes, probe), `Activate`/`Deactivate` (probe toggles; an
  `expire` pop when a bubble dies of age), `OnBodyEntered` (foes only, named hit),
  `OnTerrainBodyEntered`/`FinishPop`, `RaisePop`, `_Draw`. `_age`, `ApplyAge`, `Rewind` and the
  age driving in `_PhysicsProcess` are untouched; no field renamed.
- `Pixolotl.cs`: `InitCharacter` (+`MakeHoverShadow`), `_Process` (+`TickArrival`,
  `UpdateFloat` near the top), `HandleBA` (count + `ba.volley`), `HandleSkill2`/`EndE` (E cues),
  `HandleSkillUlt`, `OneShots` (+`super`), `OnDied`/`ResetDebugCombatState`/`_ExitTree` (stop
  loops, end arrival); new members are in blocks before `DrawDebug`. No Shift line, frame,
  ghost or `RewindOwnedBubbles` touched. No `_PhysicsProcess` override was added.
- Her sprite now sits `HoverHeightM` above the body origin (`Sprite2D.Position.y`): a ghost or
  afterimage drawn from her silhouette should copy that offset.
- The GDD's trail-spacing lines (Passive "every 3 m", Design Notes "at 10 m/s") follow from the
  old speed and are Shift's: at 7 m/s a 0.3 s frame is 2.1 m.

## For the lead (shared docs I did not edit)

- **Audio budget:** the four kit sessions share ~280 KB of headroom under AudioCheck's
  `ProtagonistsBudget` (3.30 MB) and the 8.00 MB total; I used 201 KB. The merged branch will
  likely need the budget raised (it was set when only Pomegraknight was wired).
- `Docs/Feedback.gdd` §6: add a Pixolotl subsection (the table is in `Docs/Pixolotl.gdd`,
  "Presentation (v0.15)"), and take Pixolotl off §6.1's "`any` / `""` … not wired yet" row and
  §9's "Pixolotl … still shake the camera directly" (Shift's `ShakeCamera` is pixo-rewind's).
- `Docs/Audio.gdd` §6: Pixolotl's row says "kit not wired" — now wired (sounds as in the GDD).
- `Docs/VFX.gdd` §5: "Pixolotl · pixel — generic today" — bubbles, pops, E, arrival and ult
  now have rows; the pops are Unity's authored strips (§8: `Assets/Vfx/` now exists).
- `Docs/Instructions/40-QA.md` §2: add `res://Scenes/Dev/PixolotlKitCheck.tscn` (headless; in a
  window `-- --shots=/abs/dir` saves each stage).

## Pictures (all in the repo)

- `Docs/_handoff/pixo/bubbles_through_platform.png` — a volley under a one-way platform
- `Docs/_handoff/pixo/bubbles_wall_pop_and_reach.png` — a pop on solid ground; a hit at range
- `Docs/_handoff/pixo/bubble_art.png` — the cut art: bubble, pink and cyan shells, pop strips
- `Docs/_handoff/pixo/arrival.png` — Burbuja de Llegada, and its pop on a swallowed hit
- `Docs/_handoff/pixo/float_hover.png` — the hover and its shadow
- `Docs/_handoff/pixo/ult_tiempo_muerto.png` — the cast, the seals, the pops
- Art: `Assets/Sprites/Protagonists/Pixolotl/Bubble/pixo_bubble.png`, `pixo_shell.png`,
  `pixo_shell_time.png`; `Assets/Vfx/pixel/pixo_bubble_pop.png`, `pixo_arrival_pop.png`,
  `pixo_seal_pop.png` (all from `Tools/pixolotl/cut_bubbles.py`).

## Open

- The ult is a proposal: its numbers and name wait for the owner.
- Nobody has *heard* the new sounds (rendered and judged by AudioCheck only).
- The ult's cast ring is the VFX director's Ring to the 8 m radius; the seals are drawn by
  gameplay. A time-stop screen treatment (desaturation) was left out on purpose.
