# Feedback, VFX and audio: Fableland caveats

Part of the `fableland-feedback-vfx-audio` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### A colour to be restored is read when it is taken over — a caveat (v0.22.7, the `tsunami` agent of the `game-start` session: the storm's sky)

- **Read a colour you will restore when you take it over, not
  in `_Ready`.** Symptom: the storm faded from the Arena scene's navy and restored navy over the map's pink canvas.
  Children are ready before their parent, and `GameManager` paints the map's canvas in its own `_Ready`. Rule: capture
  the authored colours at the storm's rise. Why: a restore is only as right as the moment it was read.

### The haunted plants' painted look — six caveats (v0.17.20, the `kh-art` session: three growth stages, Rika's growth between them, both in the game)

> Part of a mixed section: the rest of its caveats are in `fableland-map-editor-objects`, `fableland-realm-art`.

- **A flash drawn as a rectangle shows the body's box.** Symptom it would have had: a white or pink rectangle over a
  painted vine on every hit. Rule: a painted look takes its flash as a modulate brighter than white
  (`HauntedObstacle.FlashModulate`). Why: `_Draw` cannot change a blend mode between two calls.

### The v0.15 review — six caveats (v0.15.8, the integrator, from two read-only reviews of v0.15.2–v0.15.5)
> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`, `fableland-kits-combat`, `fableland-units-physics`.

- **A cue raised from `AbsorbDamage` fires every frame under damage over time.** PumpKing's
  `shield.hit` went out once a frame while he burned; it is now one cue per 0.1 s carrying what was
  absorbed, and the blow that empties the shell always speaks.

### Cleopastar's v0.15 pass — seven caveats (v0.15.5, the `cleo` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`, `fableland-kits-combat`, `fableland-sub-realms`, `fableland-units-physics`.

- **A loop bounded by time over shrinking steps may never end.** The audio check hung rendering
  `cleopastar/ult.laser.warn`: gaps 0.12 × 0.78ⁿ sum to 0.545 s and never reach a 0.58 s bound.
  Count such a loop (`for (int i = 0; i < 9; …)`); in a game the first render would hang its thread.
- **A protagonist's sound bank has a 1 MB budget (see v0.15.3 for the five together).** Her first
  set cost 2.44 MB, then 1.25. One render a row (`Vary(1, …)`, `Keyed(0, 1)` rather than `Staged`
  to step the pitch at play time), short bodies, one unnamed `Attack(owner, "")` for every blow, and
  let pictures carry the minor beats: every variant, stage and tag case is a separate PCM clip, and
  a fighter's class rows in its own medium already take about 0.48 MB.

### Pixolotl's v0.15 pass — eight caveats (v0.15.4, the `pixo` session and the integrator, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-kits-combat`.

- **Every VFX row needs its own id; an authored strip is per id.** VfxCheck: "two rows share the id
  'pixo_bubble_pop'". One `Id` per row; two rows that want the same strip get two files
  (`Assets/Vfx/pixel/pixo_bubble_pop.png`, `pixo_arrival_pop.png`): `VfxTable.SelfTest` checks ids
  are unique and the sheet lookup is by (style, id).
- **A protagonist's sound bank is priced by its clips, not its seconds.** Her first rows (24 clips,
  ~5 s of bodies) cost +366 KB. One clip per row (`Vary(1, …)`, pitch jitter instead of variants),
  no bursts, few tag cases: 14 clips, +201 KB. Every clip carries the medium's tail.

### PumpKing's v0.15 pass — eight caveats (v0.15.3, the `pumpking` session and the integrator, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-foes-bosses`, `fableland-headless-checks`.

- **A sound row's memory is body × variants × stages × (tags + 1).** Pitch a ladder (a stack, a
  size) with `Keyed(degree, perVariant)` — one render — instead of `Staged(n)`, and keep loops short:
  the five protagonists share one memory budget (`Docs/Audio.gdd` §11).

### Pomegraknight's v0.15 pass — six caveats (v0.15.2, the `pomo` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-animation`, `fableland-headless-checks`, `fableland-realm-art`.

- **A field mark on a body's own box hides the body's clip — lift the sprite, not the mark.**
  - *Symptom:* the owner's new Fire Tornado clip was all but invisible under the tornado's
    watercolour field.
  - *Rule:* every VFX mark draws above bodies (VfxDirector `WorldZ` 10, `MustReadZ` 30). When a
    kit's clip *is* its skill's picture, the kit raises its sprite's `ZIndex` over the effects for
    the skill's length and restores it after (Pomegraknight `SpinOverEffectsZ` = 31).
  - *Why:* the director draws all marks on the world canvas at fixed z; a field the size of the
    fighter's box has no hole for the body.
- **A new one-shot cue in a kit's flow trips FeedbackCheck's "only these cues" count.** The
  eruption probe lists the cues a burning E may raise; `s2.patch.lit` (one per patch, never per
  seed) was added to it.

### A node's scale does not reach particles that live in the world (v0.12.23, scale-64)
- **Symptom:** scaling a `CpuParticles2D` with `LocalCoords = false` moves where its particles
  are born and scales their launch velocity, but not their size, their gravity or their
  damping.
- **Rule:** scale a world-space burst's numbers (`ScaleAmount*`, `Gravity`, `Damping*`,
  `InitialVelocity*`, the emission radius) explicitly — `VfxDirector.Bits` does; scale a
  drawn node (`_Draw`) by its `Scale`.
- **Why:** the engine rebuilds each particle's basis from its own rotation and scale every
  frame and draws it through the inverse of the emitter's transform.

### A voice the engine was told to stop is free only after its next mix — and a one-shot ends in the engine's time, not yours (v0.11.7, audio check)
- **Symptom:** the first allocation probe raised 13 500 cues on a made-up clock and started
  **0** voices; the engine had refused 22 765. `AudioStreamPlaybackPolyphonic.PlayStream`
  returns −1 when its polyphony is full, `StopStream` only *marks* a voice, and the slot is
  released by the mix thread — every 10–46 ms of real time. The voice manager retired voices
  on its own clock and never told the engine, so the engine still held them all.
- **Rule:** the voice manager calls `StopStream` for every voice it retires, natural end
  included; the engine's polyphony is **twice** the manager's cap, so a frame that steals
  many voices has somewhere to put the newcomers; and a check that starts real voices lets
  real time pass between bursts (`Breathe()` in `AudioCheck`).
- **Why:** two clocks. Ours decides what should be sounding; the engine's decides when a
  slot is free. A refused voice is a dropped sound, silently.

### The engine's resampler leaves an image at (stored rate − f): pick a storage rate by where the sound's energy sits (v0.11.7, audio, measured)
- **Symptom (measured, never heard):** a pure tone in a runtime `AudioStreamWAV` stored at
  16 kHz, captured from the mixed bus at 44.1 kHz: a 3 kHz tone has an image at 13 kHz
  32 dB down — and a **6 kHz tone an image at 10 kHz only 10 dB down**. At 22.05 kHz: 44 dB
  and 21 dB. At 11.025 kHz a 2 kHz tone images at 9 kHz, 33 dB down.
- **Rule:** store a medium at a lower rate only if its sound sits in the lower third of that
  band (`Audio.gdd` §5): watercolour, lit realism and the poster at 16 kHz; gongbi, linocut
  and the VOID — each low-passed by rule — at 11 kHz; the bright media at 22.05 kHz.
  `Tools/audio/inspect.py` reports each medium's share of energy above 5 kHz; re-read it
  before lowering a rate.
- **Why:** memory was 13.5 MB against a budget of 8, and the cheapest saving — a lower rate
  — adds exactly the fizz above 8 kHz the sheets are read to avoid.

### Normalising a sound that is nearly silent turns its noise floor into the sound (v0.11.7, audio check)
- **Symptom:** "HC `any.jump.swim`: 26 % of its energy above 8 kHz". The recipe was a short
  burst of a *sparse* texture (three drips a second, 0.14 s long): most variants contained
  no drip at all, and peak-normalising the result amplified dither into white noise that
  passed "not silent".
- **Rule:** `AudioCheck` measures a recipe **before** it is normalised (`SfxClip.RawPeakDb`
  must reach −45 dBFS); `Medium.Scatter` always places an event in the first fifth of the
  span it is given. A generator that may rest must not be allowed to rest everywhere — the
  music's lead plays its last phrase if it has played none (the shelter's lead, seed 1,
  bounced a silent stem).
- **Why:** "not silent" after normalisation is true of anything, including nothing.

### "Seed-mutated variants" are only different if the recipe draws from the seed (v0.11.7, audio sheets)
- **Symptom:** the inspection report found 143 of 610 variant pairs with the same waveform:
  tonal rows (a marimba note, a bell) used no randomness, so every variant rendered the same
  bytes; the dither made them *look* different to a byte comparison.
- **Rule:** a medium's primitives draw `Mut(c, share)` (decay, strike, layer level) and
  `Cents(c)` (a few cents: inaudible as pitch, enough to drift apart) from the variant's
  seed; the chip medium varies duty and length instead, because a chip's pitch is exact.
  Compare variants by correlation (`inspect.py`), not by bytes.

### A made-up clock must also zero every lead taken from the real audio server (v0.11.7, audio check)
- **Symptom:** "the boss's layer did not enter on the bar (it entered −79 ms from it)". The
  director was stepped on a made-up clock, but `MusicEngine` still subtracted
  `AudioServer.GetTimeToNextMix()` + output latency — real numbers — to decide when to start.
- **Rule:** `AudioDirector.TimeSource` sets `MusicEngine.NoLead`; anything paced against the
  sound card reads its lead through one property.

### Tooling: a script named `inspect.py`, a `SceneTree` script's first frame, `timeout` on macOS (v0.11.7, tooling, reference)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`.

- `Tools/audio/inspect.py` shadows the standard library's `inspect`, which numpy imports:
  "partially initialized module 'numpy'". The tool removes its own folder from `sys.path`
  before importing numpy. Do not "simplify" that away.
- Verified by running, for the next audio work: a headless run reports display `headless`
  and audio driver `Dummy`, **and still mixes in real time** (voices advance, loops loop,
  `IsStreamPlaying` works); 6 posts into a polyphony of 4 return 4 handles and two −1;
  stems of an `AudioStreamSynchronized` loop independently and the player's position is the
  largest of theirs; `PitchScale` works on it; a paused tree holds a `Pausable` polyphonic
  player's voices; an unknown bus name reads back as `Master`.

### A stepped effect drew nothing on its first frame — 83 to 100 ms of a slash went missing (v0.11.6, VFX)
- **Symptom:** in the first gallery captures the scratchboard, linocut and VOID columns
  were empty for slashes and trails, and ink and pixel art showed a sliver. Each of those
  media redraws at 10–15 fps and computed its phase as `step / fps`: on step 0 that is 0,
  and a stroke at phase 0 has not been written yet.
- **Rule:** a held frame shows the *middle* of its interval: `(step + 0.5) / fps`. Anything
  with fewer than ~6 frames in its life has to be checked at its first one.
- **Why:** a smooth effect at t = 0 is one invisible frame in sixty; a stepped one is a
  third of the effect's life.

### The player vanished on the frame she was hit — the i-frame blink opened on its "off" half (v0.11.6, hit feedback, found by the VFX captures)
- **Symptom:** the hit flash had never been drawn by anyone. Captured on the frame of the
  hit, foes flashed white (ink on a pale arena) as designed — and the player was not on
  screen at all. `Sprite.Visible = PosMod(_invulnTimer, 0.12) < 0.06` with the timer set to
  0.8: 0.8 mod 0.12 is 0.08, so the blink's first 20 ms are invisible, and the flash under it.
- **Rule:** `Sprite.Visible = _flash.Active || …` — the blink waits for the flash. One
  owner still writes `Visible`. A timer-phase effect has to be asked what its *first* frame
  is.
- **Why it hid:** `FeedbackCheck` asserts the flash does not touch `Visible` — and it does
  not. The picture was wrong, the mechanism was right; only a capture on the exact frame
  shows it.

### A crescent drawn round a constant-radius arc does not reach the cone (v0.11.6, VFX)
- **Symptom:** every slash was a bulging half-moon: a band of half-width `w·sin(πu)` round
  an arc of radius `reach − w` has its outer edge at `reach − w` at the tips and at `reach`
  only in the middle, so it is more curved than the hitbox and looks like a "D".
- **Rule:** bend the centre line: `r(u) = reach − halfWidth(u)`. The outer edge is then the
  arc of the reach all the way round (`VfxStyle.CrescentPath`). The kit's own debug cone,
  still drawn, sits exactly under it in the captures.

### A hit mark sized from a table of round numbers buried the fighter (v0.11.6, VFX)
- **Symptom:** marks of 12–38 px radius looked right alone on the grid and hid the whole
  64 px fighter in a fight, three at a time, the moment foes stood on the player.
- **Rule:** judge an effect in the fight, at the camera's zoom, with the bodies in it. Hit
  marks are now 4–23 px. A grid proves the medium, not the scale.

### Drawing with the rendering server from `_Draw`: one command, no garbage — and four things to get right (v0.11.6, VFX, reference)
- `RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), indices, points, colours, uvs,
  default, default, texture, -1)` has `ReadOnlySpan` overloads in 4.7: slices of static
  buffers go straight in, nothing is allocated, and a whole mark is one canvas command.
- Colours must be one per vertex. Pass an **empty** UV span for untextured geometry and a
  full one for textured — so a mark that mixes them flushes when the texture changes
  (`VfxPen.Use`).
- It appends to the item's command list: call it only inside `_Draw` (the list was just
  cleared for you). `QueueRedraw()` on a hidden node clears its cached commands.
- An autoload's children are drawn **behind** the current scene at equal z (tree order):
  pooled effect nodes need `ZAsRelative = false` and an absolute `ZIndex` (10 world, 30
  must-read, 5 ambience) or they are invisible.

### A `CPUParticles2D` burst from a pool (v0.11.6, VFX, reference)
- Create with `Emitting = false` (the default is true). Per rent: set everything, then
  `Restart()` and `Emitting = true`; recycle on your own clock (`Lifetime` + a little), not
  on `finished` — no signal, no callback allocation.
- `ColorInitialRamp` gives each particle a colour between two stops: keep one `Gradient` per
  pooled node and `SetColor` it per rent rather than making one.
- With `AlignYToVelocity` a particle's **+Y** (the bottom of its texture) leads: draw a
  droplet head-down.
- A still for a capture: `Preprocess = seconds; Restart(); SpeedScale = 0` shows the burst
  at that age and holds it.
- Reset `Preprocess` and `SpeedScale` when it returns to the pool.

### Hit-stop holds a body, so "the tick after the hit" is no longer when a shove shows (v0.11.2, hit feedback)
- **Symptom:** with hit-stop in, the boss check failed one line of 109: `sides: two 300 px/s
  shoves moved the boss at 0 px/s`. The probe hit the boss twice and read `Velocity.X` one
  tick later. Nothing was wrong with poise: the boss was held by the stop those hits earned
  (52 ms, 4 ticks), and its knockback starts when the stop lets go.
- **Rule:** a hit's knockback is added to the external-velocity channel at once and *moves*
  the body only after its stop. A test (or a kit) that needs the shove waits for
  `!body.InHitStop` first; a held body reports `Velocity` zero on purpose. The probe now
  waits out the stop and asserts the same bound as before — the expectation moved in time,
  it was not loosened.
- **Why:** position hold is what hit-stop *is*. Everything that reads "what happened right
  after a hit" from positions or `Velocity` shifts by 2–11 ticks; clocks do not (every timer
  keeps running through a stop), which is why nothing else in three checks moved.

### `Modulate` can only darken, so a hit flash is a shader — and headless Godot cannot show it to you (v0.11.2, hit feedback — designed around)
- **Symptom (avoided):** the old hit feedback was `Modulate = (1, 0.6, 0.6)` — a pink tint,
  because `Modulate` multiplies and cannot whiten a sprite. A real flash needs a
  `canvas_item` shader (`COLOR.rgb = mix(COLOR.rgb, flash_color.rgb, flash_amount)`), and no
  headless run can tell whether a shader draws what it should: the dummy renderer draws
  nothing.
- **Rule:** a visual that cannot be verified here must not be able to break what can. The
  flash material is put on a body's sprites **only for the frames a flash lasts** and taken
  off again (`BodyFlash`); at rest every body is drawn exactly as its scene authored it, so a
  wrong shader can spoil two to five frames, never the game. The check proves the channel
  (applied, strength, colour, restored, `Modulate` / `Visible` untouched), not the picture.
- **Also:** one `ShaderMaterial` per body, not one shared — a shared one flashes everybody.
  Its first use compiles the shader mid-fight; pre-warming it belongs with the VFX work.

### A hit-stop counted in the base `_PhysicsProcess` never ends for a kit that skips it (v0.11.2, hit feedback — designed around)
- **Symptom (avoided):** PumpKing's `_PhysicsProcess` returns before the base call while he
  is in Soul Form. A stop counted down in the base tick would hold a soul's animation
  forever and never its flight; Sifu Pangda, who calls the base and *then* moves himself
  (dive, dash, palm lunge), would have kept moving through every stop.
- **Rule:** the stop is counted by `HoldForHitStop(worldDelta)`, which the base calls first
  thing. A kit that moves the body **instead of** the base tick calls it itself and returns
  when it says true; a kit that moves the body **after** the base tick reads `HitStopHeld`.
  Never both — the stop would run out twice as fast. `FeedbackCheck.ProbeKitPhysics` has a
  stage for each; a new kit with its own physics gets one.
- **Why world delta, in the physics loop:** counted in the body's own time a held body never
  wakes; counted in `_Process` its length depends on the frame rate, and the checks (which
  run at 8×) stop being exact to the tick.

### Trauma-based shake needs to be *tuned*, not just wired (v0.2.2)
- **Symptom:** `ShakeCamera2D.AddTrauma` was called on both landing a hit and taking one, but
  the screen never visibly shook — looked like shake wasn't implemented at all.
- **Rule:** offset scales with `trauma²`, so small trauma additions (0.12-0.35 against a
  `MaxOffset` of 14px) round-trip to a sub-2px, sub-0.1s flicker — mathematically present,
  perceptually nothing. If a juice effect "isn't working" despite the call sites being
  correct, check the actual output magnitude/duration before assuming the wiring is missing.
  Bumped to `MaxOffset=30`, `Decay=3` (from 4.5), and raised trauma per event (0.22-0.5) so a
  hit reads as a hit.
