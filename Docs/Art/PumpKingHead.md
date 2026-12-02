# PumpKing's head on his body — what fails, and the plan (v0.15, plan only)

> The owner (v0.15): "the most important part is his head is not attached to the body … current
> simple attachment is not looking very good … too much work to generate a whole set of animation
> for different sizes of his head. Maybe we need to anchor the head to the body." This document
> is the study and the plan. **Nothing here is built yet.**

## 1. How the head is attached today

- His body is frame-by-frame painted art (`Scenes/PumpKing.tscn`, clips `idle` 42 frames, `walk`
  16, `jump` 12, `soul` 47, `stun` 15), drawn **without a head**: the coat's high collar is the
  top of every frame.
- The head is a separate `Sprite2D` (`NeckHead`), one still per pump stage (6 regions of
  `Pump_head/pump_head_static_final.png`, `PumpKing.NeckRegions`), centred at one point
  `(0, -96)` over his origin, drawn **in front of** the body, and grown by
  `HeadScales = 1.0 … 1.5` **about its own centre**.
- Only the stun loop says where its collar goes (`NeckSway`, keyed per frame by
  `Tools/rika/addclip.py sway`, v0.12.30). Every other clip keys it at rest.
- The BOSS (`Scenes/Bosses/BossPumpKing.tscn`) instances `PumpKing.tscn`: whatever is fixed in
  the scene and in `PumpKing.cs` fixes him too.

## 2. What the sheets show

`Tools/pumpking_head/contact_sheets.py` puts every head stage on every body frame exactly where the
game puts it, finds the collar on each frame (the idle frame-0 collar box found again by template
match — the stun tool's method — or the top of the silhouette where the match fails, marked `?`),
and measures the head's **jaw** (its lowest opaque row) against the collar compared with the pose
the head was placed for (idle frame 0, stage 0). `+` = the head floats above its seat, `−` = it
sinks into the coat, in world pixels (64 px = 1 m; the head is ~86 px tall at stage 0).

Sheets: `Docs/_handoff/pumpking/head_{idle,walk,jump,soul,stun}.png` (rows = stages 0–5, columns =
frames), `head_summary.png` (the cases below, larger), every number in `head_measures.csv`.

| Clip | Collar moves (stage 0) | At stage 5 | Read |
|---|---|---|---|
| idle | −2 … 0 px, ±2 sideways | **−21 px** | seated at stage 0; sinks with every pump |
| walk | 0 … +1 px | **−21 px** | the body walks under a head that never moves: no bob at all |
| jump | **−10 … +7 px** (unkeyed) | −31 … −15 px | floats over the crouch (f3), sinks in the tuck (f5–f7) |
| soul | **−2 … +20 px, −14 … +7 sideways** | −23 … 0 px | the soul's body is drawn ~20 % smaller and lower: the head hangs in the air (f41–f46: +20) |
| stun | −3 … 0 px (keyed) | −24 px | the keys work: it rides the slump |

Four failures, in order of how much they cost the look:

1. **Growing about the centre sinks the head ~4 px per pump** (−21 px at five, a quarter of the
   head's height): the pumpkin's bottom swallows the collar, then the cravat. It also grows
   upward only half as much as it should. This is the biggest error and it is in every clip.
2. **The head is pasted in front of the collar.** The coat's collar should hold the head (its
   wings in front of the pumpkin's base); today the whole head is drawn over the coat, so even a
   perfect placement reads as a sticker on top of a body.
3. **Nothing moves it.** idle/walk do not move the collar (±2 px), so the head stays nailed in the
   air while the body breathes and walks under it — two objects, not one character. The jump
   moves the collar 17 px with no keys, so there it visibly floats and sinks.
4. **The soul's body is a different size**, so the head floats 20 px over it. *(Moot from v0.15:
   Shift now bursts the head, so the soul is headless — see `PumpKing.gdd`, Shift. The soul clip's
   smaller body is a separate art note.)*

The idle stage-0 pose is right: whatever is built should keep that seat and make every other
cell match it.

## 3. Options

| | Option | What it is | Cost | Risk | Fixes |
|---|---|---|---|---|---|
| A | **Grow about the jaw** | Place the head by its jaw point (bottom-centre of the opaque head, measured once per stage region) on the socket; scale about that point. The head grows up and out, never down. | ~1–2 h, code only (`PlaceNeckHead`, a 6-entry jaw table measured by the sheet tool) | low: a five-pump head's top stands ~20 px higher than today (~41 px over stage 0); the hit box is the body's and does not change | 1 (−21 → 0 px) |
| B | **A socket keyed into every clip, extracted automatically** | Generalise `addclip.py sway` into a `socket` command: idle frame 0's collar box found again on every frame of every clip (frames scaled by their `SpriteFit`), written as `NeckSway` keys; frames where the match is poor (cost > 60: the jump's tuck, f4–f7) are keyed by hand from the sheets or held from the nearest good frame. Re-run on any new clip. | ~3–4 h (tool + keys + review on these sheets) | low–moderate: the match is proven on the stun loop; four jump frames need an eye | 3 for the jump (±10 → ±2 px); any future clip |
| C | **The collar in front ("the collar holds the head")** | A `CollarFront` sprite above the head drawing **the body's own current frame**, masked to a band around the socket (its wings and front). No new art: it is the same frame, so it is right on every frame and flip. Draw order becomes body → head → collar front. | ~3–5 h (node, mask by `clip_children` or a band shader, dress it like the head: flip, tint, blink, flash) | moderate: it must take every body dressing (status tints, the i-frame blink, the hit-flash shader, death grey) or it shows as a stripe; the band height wants tuning per clip family | 2, and hides the last 2–4 px of 1 and 3 |
| D | **A little life: spring and tilt** | The head follows the socket through a stiff spring (≤ 3 px of lag, slight overshoot), tilts ≤ 5° with sideways acceleration, squashes ~6 % on landing, and bobs 1–2 px with the walk's steps. Hit-stop and local time hold it like the body. | ~1–2 h, code | low–moderate: too much lag pulls the jaw out of the collar (C covers it; cap it) | 3 for idle/walk (the "nailed in the air" read) |
| E | Skeleton2D cut-out rig | Cut the body into parts and animate bones; the head on a neck bone. | days; every clip re-animated by hand | high: changes the frame-by-frame painted style; throws away the existing clips | all, by replacement |
| F | A body animation set per head size | What the owner ruled out. | 6× every clip | — | — |
| G | A neck stub | A short dark vine/neck drawn from the socket to the jaw so small floats read as a neck. | ~1 h, procedural | changes his look (he has no visible neck today) — the owner's call | hides 3's floats |

## 4. Recommendation

**A, then B, then C; D as polish. No new animation, no new body art.**

1. **A — grow about the jaw** (the cheapest, the biggest error; ships alone and is measurable on
   the sheets: every stage-5 cell's number should read like its stage-0 cell).
2. **B — the socket in every clip**, from the extended sway tool, so the jump stops floating and
   every future clip (a cast clip for the Black Prison, a throw clip) gets its keys by running a
   command. The contact-sheet tool is the review step: red line on the cyan line, every cell.
3. **C — the collar in front**, from the body's own frames: the step that makes him read as one
   character, not a head over a coat.
4. **D — spring, tilt, bob**, small and capped, after C (C hides what the lag exposes).

Not recommended now: E (a rewrite of his animation for a problem three days of code solve), F
(ruled out), G (a change of his look; offer it to the owner only if A–D still read detached).

**Art needed:** none for A, B, D. C reuses the body frames. Optional, later: the jaw of each head
stage drawn with a slightly flatter, darker base (the stem end) so the collar overlap reads as a
seat — a small edit to the six existing head stills, not new animation.

**The boss:** BOSS PumpKing instances `PumpKing.tscn` and inherits `PumpKing`, so A–D reach him
with no boss work. His brain reads nothing of the head's look. His boss mark
(`BossPumpKing._Draw`, 2.3 m over his origin) sits under a five-pump head after A: move it to
ride the head's top (the jaw table gives its height per stage).

**Checks it adds:** the sheet tool run in the check suite's spirit — fail when any cell of any
clip at any stage is more than 3 px from the stage-0 seat (the numbers in `head_measures.csv`), so
a new clip without socket keys is caught before it ships. Then a capture of idle, walk and jump at
stages 0 and 5 in game.

## 5. Not covered

- The thrown head (`PumpKingHead`, `roll_pump_head_final.png`) is a separate sprite and is not
  attached to anything; it already scales by the same `HeadScales`.
- The soul clip's body size (~80 % of idle's) is an art note of its own; with the head gone in
  Soul Form it no longer shows as a floating head.
- Per-frame keys of the head's *expression* (blinks, the flames of his anger) are a different
  feature (the HP mugshots carry his mood today).
