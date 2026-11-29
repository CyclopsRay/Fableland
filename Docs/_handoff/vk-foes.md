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

## Where it stands (2026-11-29, evening)

| Step | State |
|---|---|
| Design sheets for the owner (crab, cast) | **done**: picked crab A1, seagull S2, the white poop |
| The crab | **done, in the game**: seven clips from five Rika takes, its feet sunk 0.15 m into the sand (the owner saw it float) |
| The boss crab | **done**: the same crab at twice the size (`BossCrab.SizeScale`), its hit and hurt shapes scaled with it |
| The seagull and its poop | **done, in the game**: five clips from three Rika takes; the white drop and its puddle |
| Old art | **removed**: the pilot's `crab_sheet.png/.json`, `crab_placeholder.svg`, `seagull_placeholder.svg`, `poop_placeholder.svg` |
| Captures for the owner | sent: `Docs/Art/StyleExploration/vkfoes/rika/crab_ingame.gif`, `seagull_ingame.gif`, `crab_jump_ingame.gif` (`stage_foes.gd --do=jumpfilm`: three crabs held on the spot and launched), and the stills of every state |
| The owner's review (2026-11-29) | "Apart from [the jump, not seen in the first clip], all others are good" — the walk, chase, death, newborn, boss, seagull and poop approved; the jump clip sent the same evening, waiting for a word |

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

**The Vanilla Kingdom's foes, redrawn and animated (2026-11-29).** The owner picked crab A1
(facing right, turned, the near claw giant), seagull S2 (the bandana bully) and the white
poop from two GPT Image 2.5 concept sheets, and moved animation to Rika. The crab's seven
clips come from five Rika takes (`walk`, `aggro`, `jump` cut into jump/fall/land, `death`,
`curl` played backwards as `spawn_burst`), the seagull's five from three (`fly`, also its
`aggro`; `dive`, cut into telegraph and dash; `death`); the poop's falling drop and puddle are
the concept sheet's own drawings. `build_foes.py` writes `CrabFoe.tscn`, `BossCrab.tscn` (the
crab at twice the size), `SeagullFoe.tscn`, `Poop.tscn` and the new `PoopSplat.tscn` straight
from the Rika clip sheets: a clip's keys name a Rika sheet and span (`rika:jump:0-6`), a jump's
frames are re-seated on the body with an atlas margin (`align="core"`), and the crab's
picture sits 0.15 m into the sand (`sink_m`; the owner saw it float). Sizes: crab 1.9 m wide,
seagull 2.0 m; bodies and every rule unchanged. The pilot's crab sheet and the three
placeholder SVGs are gone. `FOES.gdd` §3 and §4 have the look and the clip table.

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

### A three-quarter creature stood on the walking line floats — sink its picture into the ground (vk-foes, the crab; the owner's catch, 2026-11-29)
- **Symptom:** the new crab's leg tips were exactly on the floor line, like Pomegraknight's
  feet, and the owner saw it float: in a three-quarter view the far legs end 5-15 px higher
  than the near ones, and the beach's light cap reads as the ground's top surface, not its edge.
- **Rule:** a foe seen from above draws its picture `sink_m` below its feet (`build_foes.py`;
  the crab 0.15 m, into the top of the 0.4 m cap). The collision box does not move.
- **Why:** a side-view fighter has one ground line; a creature drawn turned toward the viewer
  stands on a surface, and the surface is the band under the line.

### A Rika jump rises inside its frame — re-seat each frame on the body, with a margin (vk-foes, the crab's jump)
- **Symptom:** "jumps on the spot … stays in the middle of the picture" still came back with
  the crab rising 35-42 px in its frame; the game lifts the body as well, so the jump would
  have been drawn twice as high and landed above its box.
- **Rule:** clips with `align="core"` (`build_foes.py`) give each frame a margin
  `Rect2(0, |dy|+dy, 0, 2|dy|)` that puts its body's core where the rest frame's is
  (KNOWLEDGE v0.12.25: a margin, not an offset, so a flip keeps it).
- **Why:** Rika draws an action as it would look on a stage; a game moves the body itself.

### An open-ended Rika take drifts back to its start picture — cut it before the drift (vk-foes, the crab's death and curl)
- **Symptom:** with no end picture, the death tipped the crab onto its back (frames 0-5) and
  then sat it up again facing the camera; the curl tucked it in and then let it peek out.
- **Rule:** an open-ended take is a source of frames, not a clip: pick the span that does the
  action (`"frames"` in the job, or `rika:<job>:a-b` in the foe's clip table). For a pose to
  end on, pin it with an end picture cut from the good frame of the first take (a re-roll).
- **Why:** the start picture is the strongest pull Rika has (RikaAnimation.md §5).

### Rika's API keeps nothing in the account's library (vk-foes, reference)
- A job made through the API has `persist_images: false` and never shows on rika-ai.com; its
  sheet sits on `cdn.rika-ai.com` for as long as Rika keeps it. The repo is the only full
  copy: the raw sheet, the pictures sent and the job record in `<clip>/_rika/`, every call in
  `Tools/rika/ledger.jsonl`. The owner asked where they were, 2026-11-29.
- The tool's per-job "spent" counts a neighbour's charge when several are submitted in the
  same second; read the balance across the batch (8 a 256 px clip).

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

| Foe | Clip | Tool |
|---|---|---|
| crab | design (the still A1) | GPT Image 2.5 (`VKF-CRAB-CONCEPT`, cell A1) |
| crab | `patrol` | Rika `walk`, as it came, 15 fps |
| crab | `aggro` | Rika `aggro` |
| crab | `jump`, `fall`, `land` | Rika `jump` (frames 0-6, 7-10, 11-15), each frame re-seated on its shell in the scene |
| crab | `death` (the husk) | Rika `death`, frames 0-3 and 5, held 0.5 s |
| crab | `spawn_burst` | Rika `curl`, frames 0-9 backwards |
| boss crab | all of the above | the crab's own clips; the node is scaled ×2 (`BossCrab.SizeScale`) |
| seagull | design (the still S2) | GPT Image 2.5 (`VKF-GULL-CONCEPT`, cell S2) |
| seagull | `fly`, `aggro` | Rika `fly` (14 and 20 fps) |
| seagull | `telegraph`, `dash` | Rika `dive` (frames 0-7, 8-15) |
| seagull | `death` (the husk) | Rika `death` |
| seagull | `poop` | none: the drop leaves without a clip of its own |
| poop | the falling drop, the puddle | GPT Image 2.5 (`VKF-GULL-CONCEPT`, the white pair), not animated |

### Rika ledger (this session; 8 credits a 256 px clip)

| # | Job | Take | Credits | Kept? |
|---|---|---|---:|---|
| 1 | `crab` / `walk` (24 frames, start and end on the A1 still, seed 5101; job `76ae3123`) | first | 8 | **yes** — the owner, 2026-11-29: "the rika version is good enough" (no extra tilt) |
| 2 | `crab` / `aggro` (16 frames, loop, seed 5102) | first | 8 | **yes**, as it came: the giant claw up, snapping, frowning |
| 3 | `crab` / `jump` (16 frames, start = end, seed 5103) | first | 8 | **yes**, cut into `jump` 0-6, `fall` 7-10, `land` 11-15, every frame re-seated on the shell (it rose ~35 px in its frame); no crouch or squash was drawn |
| 4 | `crab` / `death` (16 frames, open end, seed 5104) | first | 8 | **partly**: frames 0-3 and 5 (it tips over onto its back); 6-15 sat it up facing the camera, frame 4 has a purple speck |
| 5 | `crab` / `curl` (16 frames, open end, seed 5105) | first | 8 | **yes**: frames 0-9 played backwards are `spawn_burst` (tucked, eyes shut, unfolding to the still); not a full ball |
| 6 | `seagull` / `fly` (16 frames, loop, seed 6101) | first | 8 | **yes**: two wing beats; `aggro` is the same clip at 20 fps |
| 7 | `seagull` / `dive` (16 frames, open end, seed 6102) | first | 8 | **yes**: 0-7 rear back (`telegraph`), 8-15 the level, beak-first dart (`dash`, turned by the script) |
| 8 | `seagull` / `death` (16 frames, open end, seed 6103) | first | 8 | **partly**: frames 0-9, the tumble; 10-15 hang upright |

Eight calls, 64 credits (142 → 78), every one a first take.

Balance 142 → 134 after the walk; 134 → 110 → 94 as calls 2-4 and the next three were
submitted (8 each: the tool's per-job "spent" also counts a neighbour submitted in the same
second). The lead's allowance for the foes: 80 credits, ten calls, without asking.

What the takes showed: Rika keeps A1 on every frame of every take; it moves the body inside
the frame when asked for a jump (fixed in the tool, `align="core"`); without an end picture
it drifts back toward the still (the death sat up again) — a reliable death needs an end
picture of the crab on its back, which a re-roll could take from death frame 5.

## Not done / left

- **Re-roll candidates** (8 Rika credits each; 16 of the lead's 80 are left, the account has 78):
  the crab's `death` with an end picture cut from death frame 5 (on its back), so it ends lying
  there; the crab's `jump` asking for a crouch and a squash (it has neither). Both read well
  enough now.
- The seagull has no `poop` clip (the drop simply leaves it); `SeagullFoe.DropPoop` still asks
  for one, which is a no-op until a clip exists.
- `Docs/Art/RealmRepaintPipeline.md` §5 and §9 still describe the pilot's crab and say "the
  seagull and its poop" are phase 2: beach-art owns that file on its branch; whoever lands both
  should point its crab row at `Docs/FOES.gdd` §3 and drop the seagull from §9.
- The two poop bugs under "Found on the way" are older than this branch and still open.
