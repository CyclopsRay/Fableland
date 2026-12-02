# PumpKing's head on his body — what failed, the plan, and what was built (v0.15)

> The owner (v0.15): "the most important part is his head is not attached to the body … current
> simple attachment is not looking very good … too much work to generate a whole set of animation
> for different sizes of his head. Maybe we need to anchor the head to the body." This document
> is the study and the plan. **The owner kept the plan (round 2, 2026-12-02: "You can also redraw
> his head. That's totally fine."), and A–D are built — see §6.** The head's art was not redrawn
> (§6, decisions).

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

## 6. Built (v0.15 round 2)

`Scripts/Protagonists/PumpKing/PumpKing.Neck.cs`; the data from `Tools/pumpking_head/neck_rig.py`.
Pictures: `Docs/_handoff/pumpking/r2/head_before_after.png` (the same eight cells before and after),
`head_{idle,walk,jump,stun}.png` (every frame at stages 0, 3 and 5), `head_in_game.png` (the real
renderer: one and five pumps, standing, walking, in the air, landing).

| Step | What it is now | Numbers |
|---|---|---|
| **A** — grow about the jaw | The head is placed by its jaw (`NeckJaws`, the middle of each still's lowest opaque row, measured: `neck_rig.py jaws`) on a **seat**, and grows up and out from it. The seat is v0.15's stage-0 jaw moved **10 px of the reference sheet (5 world px) deeper**, into the collar's neck hole, on the body's middle (it mirrors with him). | five pumps raise the head's top 42 px and move the jaw 0 px |
| **B** — the collar keyed in every clip | `neck_rig.py keys` writes `NeckSway` on every frame of idle, walk and jump: idle frame 0's collar box found again (the stun loop's rule); where the box is not found whole and the silhouette's top disagrees by more than 6 px, the silhouette's top (the jump's tuck lifts and turns the coat). The stun loop keeps addclip.py's keys; the soul is headless and keys rest. | idle −6…+2 px across, 0…+2 down · walk ±2 · jump 0…+6 across, −21…+14 down (reference px) |
| **C** — the collar in front | `CollarFrontMask` (a band-shaped `Sprite2D` with `ClipChildren = Only`, drawn after the head) holds `CollarFront`, a copy of the body's current frame laid over the body; so the shirt points and lapels cover the head's base and the collar's back stays behind it. It follows the body's `TextureChanged` (the clip changes the frame after the body's `_Process`), copies flip, scale, tint and blink, shows only while the head is on, and takes the hit flash like every sprite of the body. | band from 9 to 44 px under the collar's top, ±46 px, its top edge fading over 5 px (reference px) |
| **D** — a little life | The head is left behind by a change of the body's speed (a spring, 5 Hz, damping 0.6, at most 3 px), leans that way about its jaw (at most 5°), squashes 7 % for 0.14 s on a landing faster than 4 m/s. Only world movement moves it: the keyed collar it follows exactly. On the body's clock, held by a hit-stop, integrated in 1/240 s steps (headless, a frame can stand for several ticks, and a long explicit step of a stiff spring rang). | a jump leaves it 2–3 px behind, then it settles in ~0.2 s |

**Checks.** The Pixolotl anim check samples the seat (B: it follows the collar's keys exactly, through
the stun loop too) and has a new probe, `ProbeHeadOnTheBody`: the jaw on its seat at every stage
(0.00 px), five pumps raising the top ~42 px, the collar's front being the body's own frame, the seat
taking ≥ 4 heights through a jump, the lag capped and settling. Its key rule changed: idle, walk,
jump and the stun loop key the sway on every frame; the soul and RESET once.

**Decisions.**
- **No redraw of the head's art.** The owner allowed one; it is not needed for the attachment (A–D
  are code and the body's own pixels), and a redraw would need paid generation or the owner's
  hand. Still worth considering: the stills' jaws are round, so a flatter, darker stem end would
  seat even more deeply in the collar.
- **The seat is 5 world px deeper than v0.15's**: the jaw now sits in the neck hole, behind the
  shirt points, which C draws over it. Deeper hid too much of the head at stage 0.
- **The soul clip keys rest**: the soul is headless since v0.15.
- **The BOSS** instances `PumpKing.tscn`, so all of it reaches him; his red mark now rides over the
  top of his head, which grows up 42 px at five pumps.
