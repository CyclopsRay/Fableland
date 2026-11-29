# Hand-off — `rika-anim` (rika-ai.com tried on Pixolotl, then hooked into her scene)

Branch `claude/rika-pixolotl-animation-ff90e0`. **Part 1** (the tool and the five clips)
landed as v0.12.24. **Part 2**, first below, is the hook-up the owner asked for on
2026-11-29 ("Yes, hook them up"). It is built on v0.12.24 (the art line `49a9882` was
merged into this branch) and is **not landed**: its commits are unversioned, and the
integrator applies the version trio and moves Part 2's text into `KNOWLEDGE.md`,
`Migration.md`, `40-QA.md` and `HANDOFF.md`. Nothing was pushed; `main`, `LocalTimeScale`,
the main checkout and the other worktrees were not written to.

# Part 2 — the hook-up (to land)

**Status: done and checked. The owner has the pictures (`Docs/Art/RikaAnimation/ingame_*`)
and has not answered yet.** Pixolotl plays twelve clips in the game; one question is open
(the stun clip, below).

## What was added

- `Tools/rika/animators/pixolotl.json` — her AnimationPlayer as data: the six clips Unity
  played, with the key times and frame order of its `.anim` files (outside the repo), and
  the five Rika clips by their records (`hurt` from its flinch frame; `swim` as `swim_in`
  and `swim`). Also how the check's pictures are joined.
- `Tools/rika/animator.py` — `build` writes that into the scene (ids prefixed `anim_`,
  replaced whole on the next build; the rest of the scene is left alone; never the sprite's
  scale), `check` says whether the scene is stale, `measure` prints frame 0's body box per
  sheet, `film` joins the check's pictures.
- `Scenes/Pixolotl.tscn` — eleven sheets, 186 frames, thirteen animations (twelve and
  `RESET`), the `AnimationPlayer`; the sprite shows idle frame 0 at scale 0.502 (it showed
  the 612 px still at 0.21: the same size on screen). The still is no longer in the scene.
- `Scripts/Protagonists/Pixolotl/Pixolotl.cs` — the animator (`UpdateAnimator`), the
  `SpriteFit` property, `hurt` from `DirectDamageTaken`, `dead` from `Died`, `attack` on a
  volley, `overcharge` when E starts.
- `Scripts/Gameplay/Characters/CharacterController.cs` — one accessor,
  `protected bool Swimming`, and the swim note beside it. Nothing else in the base class.
- `Scenes/Dev/PixolotlAnimCheck.tscn` + `Scripts/Protagonists/Pixolotl/Dev/PixolotlAnimCheck.cs`
  — the real body through every state; 111 checks; pictures in a window.
- `Docs/Art/RikaAnimation/ingame_ground.gif`, `ingame_skills.gif`,
  `ingame_water_death.gif`, `ingame_states.png` — her in the game, from that check.
- `Docs/Art/RikaAnimation.md` §7 and §8 rewritten: what plays when, the rules, the check,
  what the next fighter needs. Its "the 384 px sheets draw her about 250 px tall" was wrong
  and is gone: all nine older sheets draw her 236 px tall.

## Changelog paragraph (for `Migration.md`)

**Pixolotl is animated.** Her scene held one still; it now holds an AnimationPlayer with
twelve clips, written from data (`Tools/rika/animators/pixolotl.json`) by
`Tools/rika/animator.py`. Idle, walk, jump, attack and dead are the clips Unity played, on
its timings; `run` plays for as long as E lasts, as Unity's Sobrecarga did; the Rika clips
add the flinch of a hit, the burst that opens E, the backflip held under Shift and a swim
with a lead-in. Her sheets draw her at two sizes, so each clip keys a ratio (`SpriteFit`)
to the one scale in the scene, and the smaller frames carry a margin that puts her where
the older ones do. A hit shows the flinch at once and the game's stun rule holds it there;
the stun loop is in the library and unused for that same rule. Her death clip plays (no
fighter's did) and is shown undimmed. `PixolotlAnimCheck` proves each state on the real
body and takes the pictures.

## Caveats (for `KNOWLEDGE.md`, tagged with the landing version)

### A clip drawn at another body size keys a ratio, never the sprite's scale (animation)
- **Symptom (avoided, not hit):** Pixolotl's older sheets draw her 236 px tall, the Rika
  clips 192. A `Sprite2D:scale` key per clip would have been right until the world's scale
  changed: `scale64.py` doubles a node's scale and no key, so she would have landed at
  half size in six clips.
- **Rule:** the scene's `Sprite2D` scale is the one number in world units and belongs to
  the reference clip. Every clip keys `.:SpriteFit` (1 or a ratio) on the fighter, whose
  setter writes `Sprite.Scale = sceneScale × fit`. Every clip keys it, the ones at 1 too:
  a player does not put back a track the next clip lacks.
- **Why:** a ratio between two sheets is the same at any pixels per metre; a scale is not.

### Move a frame with a margin on its AtlasTexture, not with the sprite's offset (animation)
- **Symptom (avoided):** the Rika frames hold her body (1.4, 4.3) px from where the older
  frames hold it. `Sprite2D.offset` would have been right facing right and wrong, the
  other way, facing left.
- **Rule:** `margin = Rect2(|dx| + dx, |dy| + dy, 2|dx|, 2|dy|)` on the frame moves its
  picture by (dx, dy), and by (−dx, dy) when the sprite is flipped. `animator.py` writes it.
- **Why:** `FlipH` mirrors the texture inside its rectangle and a margin is part of the
  texture; the offset moves the rectangle and is not mirrored.

### A dead body's animator is never asked for a clip (animation)
- **Symptom:** `Pomegraknight.UpdateAnimator` begins `if (Dead) { PlayAnim("dead"); … }`
  and his death clip has never played: `CharacterController._Process` returns for a dead
  body before it calls `UpdateAnimator`. A body killed while stunned also keeps
  `Anim.SpeedScale = 0`.
- **Rule:** start a death clip from the `Died` event and set `Anim.SpeedScale = 1` there
  (Pixolotl's `OnDied`). If the clip has its own look, set `Sprite.Modulate` back to white
  there too: `Die()` dims the sprite to 40 % before it raises `Died`.
- **Why:** the dim was the stand-in for a death clip; with both, a fade to white is grey.
  **Not fixed for Pomegraknight** (a follow-up, below).

### A hit freezes the frame on show: start the hurt clip on the flinch, and show it at once (animation)
- **Symptom (avoided):** a hurt clip played from its first frame would have been frozen on
  an idle pose for the whole stun, which is all of the reaction a short hit gets.
- **Rule:** cut the clip to start on the flinch (data: `"frames": [3, 15]`), start it from
  `DirectDamageTaken`, and call `Anim.Seek(0, true)` so the frame is on screen before the
  base class sets the player's speed to 0. The recovery plays when the stun ends. A stun
  LOOP cannot play under this rule.
- **Why:** `holdFrame` stops both `UpdateAnimator` and the player from the next frame on.

### A clip asked of a stopped player is on show one frame later (animation, checks)
- **Symptom:** the new check read "idle at 1.227× the scene's scale". Nothing was drawn
  wrong: `AssignedAnimation` names the new clip at once, but a player whose one-shot had
  run out starts again on its next frame, and until then the sprite still shows the clip
  before, frame and size together.
- **Rule:** in a check, read a clip's frame or size from its second frame on show. In a
  kit, `Seek(0, true)` after `Play` when the very first frame matters.
- **Why:** a node that turns its processing on inside a frame is processed from the next.

### Crop a capture around where the body was drawn, not the middle of the screen (checks)
- **Symptom:** one picture in twenty-six of the Shift rewind was empty. She jumps several
  metres inside her own `_Process`; the picture's camera was still where she had been.
- **Rule:** after `FramePostDraw`, crop around `body.GetGlobalTransformWithCanvas().Origin`.
  Then scan the saved frames for one without the body's colours before showing them.
- **Why:** moving the camera at `FramePreDraw` did not cure it (not understood); the crop
  does not depend on when the camera moves.

## For `40-QA.md` §2 (a new check scene)

```
Godot --headless --path . res://Scenes/Dev/PixolotlAnimCheck.tscn      # exit 0 = clean
```

Pixolotl's animator on the real body: her scene's library (every clip present, every key a
frame on its sheet, every clip keying `SpriteFit`), then idle, walk and facing, jump, a
volley that walking does not cut short, E (overcharge, then run, at her faster clock), a
hit (the flinch on show at once, held through the stun, the recovery after), Shift held,
water (lead-in, then stroke), death while stunned and a respawn; and every clip that was
on show at the size its sheet needs. 111 checks, about 5 s headless. Run it after a change
to her kit, her scene, `animator.py` or its data, or to how the base class holds a frame.
In a window with `-- --shots=/abs/dir` it saves the pictures `animator.py film` joins
(`RikaAnimation.md` §8). Also run `Tools/rika/animator.py check pixolotl`: exit 1 means the
scene is not what the data says.

## Verification

On this branch after the merge of the art line (v0.12.24), under a scratch `HOME`:

- `Godot --headless --path . --import`: exit 0. `dotnet build Fableland.csproj`: 0 warnings,
  0 errors.
- Every check scene, exit 0 and no `FAIL` line: `MapContentCheck` 1173, `BossFightCheck`
  298, `FlowCheck` 88, `RealmCheck` 36, `RecruitShelterCheck` 418, `RunWalkCheck` 2039,
  `FeedbackCheck` 251, `VfxCheck` 1301, `AudioCheck` 1108, `Zone6Check` 115, and the new
  `PixolotlAnimCheck` 111 (headless, and again in a window while it took the pictures).
- `animator.py check pixolotl`: the scene is what the data says; `build` run twice changes
  nothing.
- The 227 saved frames were scanned for one without her body: none (the frames under the
  cyan tint of E were looked at by eye). The first pictures had one empty frame; the
  caveat on captures above is its cause and cure.
- `rika.py keycheck`: 0 files contain the key, git's object store clean. No Rika credit
  was spent on the hook-up (142 left).
- `VERSION`, `GameVersion.cs`, `Hud.tscn`, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md` and
  `CLAUDE.md` are as the art line has them.
- **Not checked:** her animator inside a real run (the arena, a switch of fighters, a boss
  fight); the checks that play runs pass, but none of them looks at her clips. Nobody has
  played it by hand.

## Open, and follow-ups (none of them done)

- **The owner's answer** on the pictures.
- **The stun clip.** In the library, played by nothing. The owner chooses: keep the rule
  that a stunned body holds its frame, or let stuns play her loop (a change to
  `CharacterController._Process` for every fighter, and to this check's premise).
- **Pomegraknight's death clip never plays** (the caveat above). His kit needs the same
  three lines as `Pixolotl.OnDied`.
- **Her route markers are drawn over her body**, and `ShowDebugRanges` is on by default,
  so in play an orange disc and a thin square sit on her. The pictures hide both.
- **The cyan tint of E** covers `overcharge` and `run` whole. A lighter tint, or an effect
  around her, would let the clips read.
- **Her bubble art** (`Bubble/`) is still not used; the bubbles are circles.
- **Texture memory:** her scene now loads eleven sheets, about 61 MB as RGBA (the two
  384 px sheets, `run` and `dead`, are 19 MB of it). Pomegraknight loads more; T40 has no
  budget for it.
- `SpriteFit` lives on `Pixolotl.cs`. Move it to `CharacterController` when a second
  fighter has sheets of two sizes.
- Still without a clip: the arrival when Shift is released, the switch-in landing, a fall.

# Part 1 — the tool and the five clips (landed as v0.12.24; kept for the record)

## What was added

- `Tools/rika/rika.py` — the API client: key lookup, submit, poll, download, a ledger line
  per paid call, and `keycheck` (exit 0: the key is in no file git would carry and in no
  object git holds).
- `Tools/rika/sheet.py` — the reference picture going in; the keyed frames, the game sheet
  and its record coming out; the contact sheet and the side-by-side GIF.
- `Tools/rika/jobs/pixolotl.json` — the jobs as data (reference, prompt, seed, frames,
  clean-up, rate, which take is used, and a note on every take). `Tools/rika/ledger.jsonl`.
- `Assets/Sprites/Protagonists/Pixolotl/Pixo_{hurt,overcharge,stun,swim,rewind}/` — each:
  `Pixo_<clip>.png` (four columns of 256 px frames, transparent), `Pixo_<clip>.json`
  (frames, rate, loop, scale, request, `gen_id`, cost), and `_rika/` (`.gdignore`: the sheet
  as returned, every take, the pictures sent, each frame as a PNG).
- `Assets/Sprites/Protagonists/Pixolotl/Bubble/` — her bubble art copied from the Unity
  project's `Sprites/Projectiles` (`PixelBubble.png`, six poses; `Bubble_pop.png`, was
  `Bubble0:1.png`, 4 × 4 cells of 128 px, Unity played 8 of them in 0.6 s). **Not hooked
  up:** `PixolotlBubble.cs` still draws a circle.
- `Docs/Art/RikaAnimation.md` and `Docs/Art/RikaAnimation/` (a GIF and a contact sheet per
  clip; `.gdignore`).

No script, scene, table or check was changed.

## Changelog paragraph (for `Migration.md`)

**Rika animation, tried on Pixolotl.** rika-ai.com (the owner's choice over GPT Image 2.5
for animation) turns one still and a line of text into a sprite sheet. `Tools/rika/` calls
its API and does what the API leaves out: it sets the character on a measured key colour
at the 256 px the service animates, keys the returned sheet, cuts it and writes a
four-column sheet with a record beside it. Five clips Pixolotl's kit had no art for were
made: `hurt`, `overcharge` (E), `stun`, `swim` and `rewind` (Shift). Eight calls, 64
credits of 206. The service holds the character on every frame and returns to the pose
when the end is pinned with a picture; it drifts without one, paints effects nobody asked
for, and knows an action only by its everyday name. `Docs/Art/RikaAnimation.md` has the
settings, the price and the verdict against the GPT Image 2.5 sheet method. None of her
clips is played by the game yet.

## Caveats (for `KNOWLEDGE.md`, tagged with the landing version)

### Rika's API returns the sheet on its ground colour — key it yourself, and choose the colour (art tools)
- **Symptom:** Pixolotl's older Rika sheets carry dark-teal specks, and the white frames of
  `Pixo_dead` have a teal rim. The website paints `#004040` under a transparent sprite and
  removes it in the browser; the API does neither, and `#004040` is a colour she wears.
- **Rule:** send an opaque PNG at exactly `pixel_size`, the character on a colour measured
  to be far from every colour of hers (`#0000FF` for Pixolotl: 141 away), with a hard alpha
  edge. Key the result three ways: what the border reaches within a distance, the key
  colour's family where it touches removed ground, and enclosed holes. `sheet.py` does it;
  the numbers are in the job file.
- **Why:** the model shades its own ground (two blues came back, and darker smudges), and
  whatever it paints in the ground's colour must go with it.

### Pin a Rika clip's end with a picture; words do not hold a pose (art tools)
- **Symptom:** `stun` take a, made from the idle still and a prompt, turned her to face the
  camera by frame 12 and made her cheerful.
- **Rule:** `use_end_image` with the start picture again, for a one-shot that returns to
  idle and for a loop (drop the last frame of a loop). For a clip in a pose or a mood she
  has no still of, start and end on a frame of an earlier Rika sheet, sent back exactly as
  it came (`"source": {"raw": …, "cell": [256, 256], "index": n}`).
- **Why:** the first frame matches the reference in 98 % of its pixels and, with an end
  picture, so does the last; without one the last frame is 13 % away and anything may have
  happened in between. A clip made from a generated frame is a little paler and small
  details slip (her eyes came out amber in `stun`).

### A Rika prompt names what the body does, in everyday words (art tools)
- **Symptom:** "struck by an unseen blow coming from the right" was painted as a gust of
  wind. "One full slow backward somersault, rolling counter-clockwise" came back as a
  pirouette; "does one slow backflip on the spot" came back as the backflip.
- **Rule:** no noun that can be drawn (blow, wave, power, wheel); the action by its common
  name; the ending stated. "No effects" in the prompt is a request: sparkles were painted in
  two takes of eight, and `main_only` or `erase` in the job's `post` removes them.
- **Why:** the model illustrates nouns, and it knows actions by name, not by geometry.

### Draw a Rika character smaller than its frame (art tools)
- **Symptom:** her older 256 px sheets draw her about 235 px tall, edge to edge, and the old
  run sheet is clipped at the frame even in a 384 px cell.
- **Rule:** the reference is the character at 192 px in the 256 px frame, centred; each
  clip's `.json` records the height, and a scene scales the clip by 235/192 to match her
  older sheets. Frame size and scale are data in the job file and the record.
- **Why:** her body never left the frame in eight takes, a full backflip included; on screen she is
  64 to 128 px tall, so the lost source pixels do not show.

### Small facts about the Rika service (reference)
- V2 `/generate-v2` costs 8 credits when the long side is 256 px (6 below), V1 `/generate`
  5; the charge is taken at submit; packs are 40 / 250 / 1000 credits for $2.90 / $9.90 /
  $29.90. The site's docs page says 4 and 6, which is out of date.
- Three jobs at a time; a fourth is refused with HTTP 429 and costs nothing. A job takes
  160 to 300 s. Results are not kept: download at once.
- The sheet is RGB, six columns, frames at `pixel_size`, unused cells in a second ground
  tone. `output_params` is null and the expanded prompt is not returned.
- A `.gdignore` in `_rika/` keeps Godot from importing raw sheets, references and frames.

## Cost ledger

206 credits at the start, **142 at the end**: 64 credits, eight calls, five clips.

| Call | `gen_id` (first 8) | Credits | Result |
|---|---|---|---|
| `hurt` a | `81a2a096` | 8 | motion good; a painted gust of wind |
| `hurt` b | `239b21eb` | 8 | **used** |
| `stun` a | `2a867471` | 8 | turned to face the camera, cheerful, sparkles |
| `overcharge` a | `0b3da5b0` | 8 | **used** |
| `stun` b | `6a7f79f9` | 8 | **used** (amber eyes, a little pale) |
| `rewind` a | `dedd8c54` | 8 | a pirouette; kept as the fallback |
| `swim` a | `61689d35` | 8 | **used** |
| `rewind` b | `e97c1b83` | 8 | **used** |

One refused submit (three jobs already running) cost nothing. Full lines:
`Tools/rika/ledger.jsonl`.

## Verification

- `Godot --headless --path . --import`: exit 0; the seven new PNGs import, nothing under
  `_rika/` does. `dotnet build Fableland.csproj`: 0 warnings, 0 errors.
- `MapContentCheck` 1172 and `BossFightCheck` 297, both exit 0, the same counts as
  v0.12.22. The other seven checks were not run: no script, scene, table, map or save
  changed, and no scene refers to the new art.
- Every new sheet was measured: no frame touches its edge, the alpha is hard, and 12 to 68
  pixels of the ground's colour family remain per whole sheet.
- `rika.py keycheck`: 0 files contain the key, git's object store clean (the scanner was
  shown to find a known string in both).

## Not done

- **Hooking the clips up**: done since; see Part 2.
- **The bubble art** is copied, not used.
- **Not tested** (credits): V1 through the API (`hurt_v1` is written in the job file, 5
  credits, saves under `Docs/Art/RikaAnimation/tests/`); whether a seed reproduces a sheet;
  a middle picture; frames below 256 px.
- Still without a clip: the arrival when Shift is released, the switch-in landing, a fall.
- `HANDOFF.md` §0 can say that Rika is the animation tool for characters that have a still,
  and that the crab's session should read `RikaAnimation.md` §0.
