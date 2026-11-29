# Hand-off — `vk-foes` (the Vanilla Kingdom's foes: crab redesign, seagull, poop, boss crab)

Branch `claude/vk-foes-crab-redesign-06f308`, cut from v0.12.22 (`127f3b0`). Unversioned
commits; the integrator applies the version trio, `KNOWLEDGE.md`, `Migration.md` and
`HANDOFF.md` from the text below.

**This branch contains v0.12.24** (`49a9882`: the 64 px/m, 1 m grid change and the Rika
tool), merged in on 2026-11-29 by `Tools/scale64/README.md` §2: the foe scenes are this
branch's, rewritten by `build_foes.py --scenes` at 64 px/m (collision 88 × 88, sprite scale
0.5639) and carrying the converter's mark (`metadata/pixels_per_meter = 64`, which the tool
now writes on every scene it makes); `BossCrab.cs` keeps this branch's logic with
`ContactKnockback = Units.Px(11.875f)`; `PoopProjectile.cs` has the converted `LingerBox` and
this branch's `SplatScene`. After the merge: `scale64.py status` clean, build clean, and all
nine suites clean — content 1173, boss 298, run 2039, feedback 251, flow 88, realm 36,
recruit-and-shelter 418, VFX 1301, zone 6 115. Landing it is now a fast-forward-style merge
with no unit work left.

## Where it stands

| Step | State |
|---|---|
| Engine side of the redesign (walking tilt, sizes in metres, boss = crab × 2, seagull and poop hooks) | **done**, on the pilot's sheet; checks clean |
| Crab design sheet + cast concept sheet for the owner | **sent 2026-11-29**, waiting for the pick (`Docs/Art/StyleExploration/vkfoes/review/`) |
| The picked crab, animated | waits for the pick |
| Seagull and poop art | waits for the concept review; the code and the tool are in and proven on stand-in art |
| Boss crab | **done** as far as it can be: it already is the crab's sheet at twice the size, so it takes the new crab the moment the sheet is replaced |

## Blocked (lifted 2026-11-29, about 04:35 local, when the owner signed in again)

- **Tripo Studio was signed out** in the desktop app's browser pane (2026-11-28, about 22:35
  local): `https://studio.tripo3d.ai/workspace/generate-image` shows "Sign in" and "Create
  your first image!"; its own requests answer 401. The owner has to sign in there; a session
  may not enter credentials. Told to the lead session at once. No image was generated and no
  credit was spent by this session up to that point.

## Image ledger (this session)

| # | Id | What | Model, aspect | Credits | Kept? |
|---|---|---|---|---:|---|
| 1 | `VKF-CRAB-CONCEPT` | six crab candidates: near claw giant (A1–A3), leading claw giant (B1–B3), three colourways | GPT Image 2.5, 16:9 | 20 | **yes** — the design sheet sent to the owner 2026-11-29; first roll |
| 2 | `VKF-GULL-CONCEPT` | three seagull candidates, one diving, white and brown poop (falling, puddle) | GPT Image 2.5, 16:9 | 20 | **yes** — the cast sheet sent to the owner 2026-11-29; first roll |

Two images, 40 credits (the counter read 2240 before and 2200 after; other sessions spend from
the same account). Cap before asking: 12 images, 240 credits.

Prompts are in `Tools/foe_art/foe_prompts.json` (`VKF-CRAB-CONCEPT`, `VKF-GULL-CONCEPT` are
written and waiting); `build_foes.py --prompts` prints them filled in. On the Tripo page this
session's prompts start with "Foe design sheet" (concepts) or "Foe sprite sheet" (pose
sheets), so its results can be told from the other sessions'.

**Where this line's originals live:** `Docs/Art/StyleExploration/vkfoes/originals/<id>.png`,
**tracked** (the owner asked for the generated images to be saved in the repo); the foe tools
look there first and in the git-ignored `_originals/` second (the pilot's `FOE-VK-CRAB`).

**The review step** (`Tools/foe_art/concept_sheet.py <id> --clean
Docs/Art/StyleExploration/vkfoes/stage --out <dir>`): a concept sheet is cut into its
candidates and becomes two pictures — the candidates enlarged and lettered, and the same
candidates at game size beside the real Pomegraknight on a capture of the beach.

## What changed (changelog paragraph for the integrator)

**Foes, engine side of the Vanilla Kingdom redesign.** `Tools/foe_art/build_foes.py` now
keeps every size in metres (`body_m`, `foot_m`, optional `width_m`) and reads
`Units.PixelsPerMeter` out of `Units.cs`, so a change of the game's scale is `build_foes.py
--scenes` and nothing else. A clip can rock the sprite (`rock=[(time, degrees)…]`,
`smooth`): the tool writes a second track, `Sprite2D:rotation`, and stands the sprite's node
on the ground line with the picture offset back up, so the foe turns about its own feet;
every clip of a foe that rocks keys the turn, so a still clip (and the husk's `death`) stands
it upright again. The crab's `patrol` rocks 7° and its `aggro` 9° to each side, once per
pass of the walk — the owner's "when it walks it tilts left and right". One foe entry may
write several scenes: **`BossCrab.tscn` is now written from the crab's entry** — the same
sheet, clips and body — and `BossCrab.cs` scales the whole node by `SizeScale` (2) and its
`ContactRange` and `HitRadius` by the same factor (the reach of its bite went 80 → 88 px, the
circle a blow must touch stays 52 px); the placeholder SVG and its red tint are gone from the
boss. `SeagullFoe` chooses among `fly`, `aggro`, `telegraph`, `dash` (turned down the line it
dives, in code) and `poop`; `PoopProjectile` hands a `SplatScene` to the `PoopHazard` it
leaves, which lays that picture on the surface under its box and fades it out
(`Hazard.HasOwnArt` keeps the tinted box from painting over it). None of the seagull or
poop code shows anything until their scenes hold clips and art: with none, every call is a
no-op and the placeholders look as before. `Docs/Art/StyleExploration/vkfoes/stage_foes.gd`
stages the foes in the real Arena for captures (clip strips, states, the boss beside the
crab, live, and a film mode for Godot's movie writer).

## Caveats for `KNOWLEDGE.md` (symptom → rule → why)

### A sprite that must rock about its feet: stand the node on the ground line, offset the picture (vk-foes, foe animation; designed in)
- **Rule:** `Sprite2D.rotation` turns a sprite about its node's origin, and a foe's sprite was
  centred on the body — a rock there swings the feet through the floor. `build_foes.py` puts
  the `Sprite2D` at `(0, FootOffset)` and sets `offset = (0, -FootOffset / scale)` (in sheet
  pixels), which draws the cell exactly where the centred sprite drew it and makes the feet
  the pivot. `offset.x` stays 0, so `FlipH` needs no care.
- **And:** when any clip of a scene keys a property, every clip must key it (one key at 0 is
  enough), or the last value sticks — a crab killed mid-rock would die tilted, since the husk
  plays `death` on the same sprite. A clip whose turn belongs to the script (`turn="script"`,
  the seagull's dive) is the one exception, and the script must not write the property while
  any other clip plays.

### `BossFightCheck` can fail once on a busy machine (vk-foes; seen, not caused)
- **Symptom:** with four other sessions building and running checks (load average near 9), one
  run of `BossFightCheck` reported `prison takes sides: inside, the player runs 7.0 m/s — the
  full 10.0`; the two runs after it, on the same build, were clean (297 checks).
- **Rule:** re-run a failing check once on a quiet machine before reading it as a regression,
  and say in the hand-off that it happened.

### A flyer's poses are centred on its body, not on its box (vk-foes, seagull sheet; designed in)
- **Rule:** `aikit.frames` stands a pose on its lowest paint, which is right for a walker and
  wrong for a bird: a raised wing and a lowered one move the box, so the body would bob with
  every beat. `build_foes.py` (`anchor="core"`) wears the thin parts away (a blur and a
  threshold) and centres each pose on what is left; cells named in `free` (the droppings on
  the seagull's sheet) are centred on their own box. `nudge` still corrects one pose by hand.

### `open -W … > file` records nothing — use `open --stdout` (vk-foes, capture tooling)
- **Symptom:** a staged capture's `print` lines never reached the log the command was
  redirected to; the app's output goes to the launch service, not the shell.
- **Rule:** `open -g -n -W --stdout <file> --stderr <file> --env … -a /Applications/Godot_mono.app
  --args …`. For a clip, add Godot's `--write-movie <dir>/f.png --fixed-fps 30`: every frame
  is written at a fixed step, whatever the machine is doing.

## Proven on stand-in art (2026-11-29), then removed

A throwaway seagull sheet drawn by code (white ovals; never committed) was built into
`SeagullFoe.tscn`, `Poop.tscn` and `PoopSplat.tscn` and filmed live in the Arena: the clips
change as designed (`fly` → `aggro` → `telegraph`, shivering under the red tint → `dash`,
turned 23° down its line on either side → `poop` → back), the falling blob shows, and the
puddle's picture is laid exactly on the floor (hazard box centred 4–7 px above it) and fades
over its last 0.4 s. The real sheet only has to be dropped in.

## Found on the way — not this session's to fix (follow-ups)

1. **Every landed poop logs a Godot error** — `Can't change this state while flushing
   queries` (`area_set_shape_disabled`), from `Hazard._Ready` adding its `CollisionShape2D`
   while `PoopProjectile.OnBodyEntered` (a physics callback) adds the `PoopHazard`. It was so
   before this branch and the hazard still works (FlowCheck is clean); the fix is a deferred
   `AddChild`, which moves the hazard's first tick by a frame, so it wants its own check run.
2. **A poop dropped at floor level falls through the floor.** A seagull that has just dived
   is beside the ground; its next drop starts inside the ground's body, never "enters" it,
   and lands on the next surface down (seen: 64 px under the beach floor). The puddle is then
   inside the ground. Before this branch the tinted box was drawn there; with art it will be
   the puddle's picture. A drop that starts inside ground should land at once, or wait.
3. **`BossFightCheck` flaked once under load** (caveat above).

## For the `scale-64` landing (done — kept as the record of how the foe scenes follow the scale)

- The foe scenes hold pixels (collision size, sprite scale and position) that the tool
  derives from metres. After `Units.PixelsPerMeter` changes, run
  `/opt/homebrew/bin/python3 Tools/foe_art/build_foes.py --scenes` and commit what it rewrites
  (`CrabFoe.tscn`, `BossCrab.tscn`, later `SeagullFoe.tscn`); do not hand-edit them.
- `BossCrab.cs` no longer holds pixel numbers for its reach and circle (they are the crab's,
  times `SizeScale`); its knockback (380) is still pixels per second.
- `PoopHazard.LayArt` looks for the surface through the box's own height, so it follows
  `LingerBox`.

## The owner's pick (2026-11-29) and what follows from it

**Crab A1** (the near claw is the giant one, orange-red), **seagull S2** (the bully with the
red bandana), **the white poop**; "now can ask [Rika] to generate anime for the foes". The
boss crab stays the new crab at twice the size. The picked stills are cut out of the concept
sheets, keyed, as `Assets/Sprites/Foes/Crab/crab_still.png`,
`Assets/Sprites/Foes/Seagull/seagull_still.png`, `poop_fall_still.png`, `poop_puddle_still.png`.

**Animation is Rika's** (the owner's standing rule; the lead's brief of 2026-11-29: up to 80
Rika credits, ten calls, on the foes without asking). Jobs: `Tools/rika/jobs/crab.json`
(frames 256 × 224, the crab 181 px wide with its feet on row 190, blue ground).
`build_foes.py` now builds a clip from a Rika clip sheet: a clip's keys may be
`"rika:<clip>"` or `"rika:<clip>:<first>-<last>"` (extras `fps`, `reverse`, `hold`), next to
clips keyed on a pose sheet; only the frames a clip shows become `AtlasTexture`s.
`Tools/foe_art/walk_preview.py` makes the GIF a walk is judged by (the clip crossing the
beach beside Pomegraknight at its real speed, at twice the game's size and at game size).

### Which clip comes from which tool

| Foe | Clip | Tool | State |
|---|---|---|---|
| crab | `patrol` (the walk, with its tilt) | Rika, job `walk`, plus a rotation track in the scene | clip made; shown; not in the scene yet |
| crab | `aggro` | Rika (an angry walk), or `walk` played faster | planned |
| crab | `jump`, `fall`, `land` | Rika, one job `jump` cut into three | planned |
| crab | `death` | Rika (flips on its back) | planned |
| crab | `spawn_burst` | Rika: "curls into a ball", played backwards | planned |
| seagull | `fly`, `aggro` | Rika | planned |
| seagull | `telegraph`, `dash` | Rika (rears back, dives) | planned |
| seagull | `poop`, `death` | Rika | planned |
| poop | falling blob, puddle | the concept sheet's own two drawings (GPT Image 2.5) — nothing moves | cut out |

### Rika ledger (this session; 8 credits a 256 px clip)

| # | Job | Take | Credits | Kept? |
|---|---|---|---:|---|
| 1 | `crab` / `walk` (24 frames, start and end on the A1 still, seed 5101; job `76ae3123`) | first | 8 | shown to the owner 2026-11-29 (two GIFs in `Docs/Art/StyleExploration/vkfoes/rika/`); waiting for the yes |

Balance 142 → 134. What the first take showed: the crab is A1 on every frame; the legs
scuttle about four steps in the 23 frames kept (a step is six frames); the body rocks, but
only a little (its upper half shifts about 12 px against its feet, twice per pass). So the
scene's rotation track is kept and timed to Rika's own rock — `6° × cos(2π × 2 × (frame − 4) /
23)` — which is the second GIF. Played at 15 frames a second: at the crab's 2.8 m/s a step
then covers about 1.1 m.

## Not done / left

- Everything that needs an image (see "Where it stands").
