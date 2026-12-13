# Rika animation — a still becomes a clip

How rika-ai.com was tried for fighter animation, on Pixolotl (2026-11-28, the owner's
request), what it costs, the settings that worked, and where it sits next to the GPT Image
2.5 sheet method the crab used (`RealmRepaintPipeline.md`, `Tools/foe_art/build_foes.py`).
Tools: `Tools/rika/`. Previews of every clip: `Docs/Art/RikaAnimation/`.

## 0. The verdict

**Use Rika to animate a character that already has a still. Budget one re-roll for every
two clips, pin the end of every clip with a picture, and call an action by its everyday
name.**

Eight calls made five clips. What that showed:

| | |
|---|---|
| **Keeps the character** | Its real strength. On every frame of every take, the failed ones included, she is the same Pixolotl in her own style: the face, the gills, the poncho pattern, the tail. A full turn showing her back and her front stayed on-model. |
| **Real motion** | 16 to 24 in-between frames, not four key poses. The tail beat in `swim` and the flinch in `hurt` are smooth. |
| **Comes back to the pose** | With an end picture, the last frame is the first again (same outline to the pixel), so a clip joins the idle or loops. |
| **Cheap and quick** | 8 credits ($0.24 to $0.58) and three to five minutes a clip. |
| **Wording decides the move** | "One full slow backward somersault, rolling counter-clockwise" came back as a pirouette. "Does one slow backflip on the spot" came back as the backflip. It knows an action by its everyday name and ignores a description of the geometry. |
| **Drifts without an end picture** | The first `stun` turned her to face the camera and made her cheerful. `swim`, also open-ended, held. It is a gamble. |
| **Paints things nobody asked for** | A gust of wind (from the word "blow") and sparkles (twice), in spite of "no effects". |
| **Small details slip** | Her eyes came out amber instead of purple in `stun`; a clip started from a generated frame is a little paler. |
| **Leaves work to us** | The API returns the sheet on a flat colour; removing it is ours. 256 px is the largest frame. There is no say over timing (which frame a hit lands on). |

Score: `overcharge` and `swim` were right on the first take; `hurt` and `rewind` each needed
one rewording; `stun` needed a different technique (§5). See §6 for each.

### Against the GPT Image 2.5 sheet (the crab's method)

They do different jobs, and the best pipeline uses both.

| | GPT Image 2.5 pose sheet (Tripo) | Rika |
|---|---|---|
| Needs | a text prompt | a finished still of the character |
| Gives | 16 poses in one 1024 px picture, four per action | 16 to 32 frames of one action |
| Motion | key poses only; a walk is four drawings | in-betweens |
| Same character on every frame | roughly; each cell is drawn afresh | yes |
| Holds a grid | no (code re-centres every pose) | yes, exact cells |
| Invents a design | yes | not tried; its own character generator is 64 to 256 px pixel art |
| Cost | 20 Tripo credits a sheet (all actions) | 8 Rika credits an action |
| Control of the pose | high: every cell is described | low: start and end pictures, and hope |

**Recommendation for the crab (`vk-foes`):** design it and draw its key poses with GPT
Image 2.5 as now; then give Rika the rest pose as the start and end picture and one or two
of the sheet's own poses as the middle picture (the tilt-left pose for the walk, the raised
claw for the attack), so the motion passes through drawings the owner has approved. That
uses each tool for what it is good at. The crab's cells are 256 × 224, which Rika accepts
(both sides are multiples of 32). One clip first, shown to the owner, before the rest.

## 1. What the service is

- **Two modes.** *V1* (`/generate`, 5 credits): preset motions — idle, walk, run, jump,
  attack, hit, defeated — 8 to 16 frames. *V2* (`/generate-v2`, 8 credits when the long side
  is 256 px, 6 below): any action described in words, 16 to 32 frames. Everything here is
  V2. V1 was not called through the API; Pixolotl's older sheets (idle, walk, jump, attack,
  and the padded 384 px run, super, level-up and dead) were made with it on the website and
  show its quality.
- **It takes** one to three opaque PNGs at exactly the frame size (start, optional middle,
  optional end), a line of text, a frame count, a colour count, a seed.
- **It returns** one PNG: six columns of frames at the size sent, **still on the ground
  colour** (no alpha), unused cells filled with a second tone of it. Results are not kept;
  the tool downloads at once.
- **Background removal is not in the API.** The website's Player does it in the browser. On
  the website a transparent sprite is painted onto dark teal `#004040` before it is sent;
  Pixolotl's older sheets still carry that teal as specks and as a rim on the white frames
  of `Pixo_dead`.
- **Price in money:** packs are 40 credits for $2.90, 250 for $9.90, 1000 for $29.90, and
  credits do not expire. A failed job is refunded. (The site's docs page says 4 and 6
  credits; the API page says 5 and 8, and 8 is what each call took.)
- **Limits:** three jobs at a time (a fourth is refused with HTTP 429 and costs nothing);
  frame sides 32 to 256 px in steps of 32; a job takes 160 to 290 seconds.
- **Licence:** results may be used in games and commercial work; reselling them as
  stand-alone assets needs a credit to Rika AI (the site's docs, §07).

## 2. Running it

```
/opt/homebrew/bin/python3 Tools/rika/rika.py credits                    # the balance, free
/opt/homebrew/bin/python3 Tools/rika/rika.py run pixolotl hurt --take c # paid: one take of a job
/opt/homebrew/bin/python3 Tools/rika/sheet.py build pixolotl hurt       # raw sheet -> game sheet
/opt/homebrew/bin/python3 Tools/rika/sheet.py show pixolotl hurt        # contact sheet + GIF
/opt/homebrew/bin/python3 Tools/rika/rika.py job <gen_id>               # look a job up again
/opt/homebrew/bin/python3 Tools/rika/rika.py keycheck                   # exit 0: the key is in nothing git carries
```

- **The key** is `RIKA_API_KEY`, else `.secrets/rika_api_key` in this checkout, else in the
  main checkout (KNOWLEDGE v0.12.22). It goes to `api.rika-ai.com` in the `X-API-Key`
  header and nowhere else; the tool refuses any other host and never prints it.
- **A job is data:** `Tools/rika/jobs/<character>.json`. Per job: the reference (which
  still, how tall, on what colour), the prompt, the seed, the frame count, the clean-up
  tolerances, the frame rate, and `use` — which take the game sheet is built from. Nothing in
  the Python knows a character or a pixel size.
- **A take** is one paid call. `--take b` saves beside take a; nothing is overwritten.
  Every call appends a line to `Tools/rika/ledger.jsonl`.
- **What a clip leaves behind** (`Assets/Sprites/Protagonists/Pixolotl/Pixo_<clip>/`):
  `Pixo_<clip>.png` (the game sheet, four columns of 256 px frames, transparent),
  `Pixo_<clip>.json` (frames, rate, loop, scale, the request and its `gen_id`), and `_rika/`
  — the sheet exactly as returned, the pictures that were sent, and each frame as its own
  PNG. `_rika/` has a `.gdignore`, so Godot does not import it.

## 3. The settings that mattered

| Setting | Used | Why |
|---|---|---|
| Frame (`pixel_size`) | 256 × 256 | The owner's size, and the largest there is. |
| Her size in the frame | **192 px tall**, centred | Her older 256 px sheets draw her about 235 px tall, edge to edge; anything that moves leaves the frame (the old run sheet is clipped). At 192 her body never left the frame in eight takes, a backflip included. A scene scales these clips by 235/192; the number is in each clip's `.json`. |
| Reference still | `Pixolotl_InGame.png`, cut to the character, scaled once | Sharper than re-using a frame of an older sheet. |
| Ground colour | **`#0000FF`**, opaque, hard edge | Measured: 141 away from her nearest colour (magenta and green are as far; blue contrasts best with a pink character). Not the website's `#004040`, which she wears. |
| End picture (`use_end_image`) | the start picture again | The single most useful setting. See §5. |
| Frames (`output_frames`) | 16 for a one-shot, 24 for a cycle | The price is the same. More frames gave more motion, not just finer steps. |
| Colours (`color_count`) | 128 | What her older sheets have. The default at 256 px is 64. |
| Seed | set per job, recorded | So a job can be named. Whether the same seed gives the same sheet was not tested (8 credits). |
| Prompt expansion (`ai_expand`) | on (the default) | The service rewrites the prompt from the picture. It does not return what it wrote. |

**Keeping the character the same** is done by the pictures, not by the seed: the first
frame of every take matches the reference in 98 % of its pixels.

## 4. Prompts

One shape, in `prompt_parts` of the job file:

> *who* — "Fixed 2D side view. A chibi pink axolotl girl floats in mid-air facing right:
> feathery pink gills on her head, a green embroidered poncho, a long patterned tail."
> *the action* — what her body does, in order.
> *close* — "Her whole body stays in frame at the same size. Flat solid blue background, no
> effects, no particles, no shadow."

- **Name only what her body does.** "Struck by an unseen blow coming from the right" was
  painted as a gust of wind across five frames. "She suddenly flinches in pain: her head and
  upper body jerk back…" gave the same motion with nothing added.
- **"No effects" is a request, not a rule.** Sparkles were painted in two of eight takes.
  The clean-up can drop them (`main_only`, §4.1) when they do not touch her.
- **Say the ending.** "…then recovers and floats back to her starting pose", together with
  the end picture.
- **Call the action by its everyday name.** "One full slow backward somersault on the spot,
  rolling counter-clockwise" came back as a pirouette about her own axis. "Does one slow
  backflip on the spot: her whole body rotates backward… staying side-on to the camera"
  came back as the backflip (§6.1).

### 4.1 Cleaning what comes back (`sheet.py`)

Per frame: the ground is whatever the frame's border can reach within a colour distance
(90); then everything that leans into the key colour's family (for blue: blue minus the
larger of red and green, above 60) and touches removed ground — this is what takes the
model's own shading of the ground and anything it painted in blue; then holes the border
cannot reach (above 90 anywhere). The edge is hard, like her older sheets. Two tools for a
stubborn take: `main_only` keeps nothing but the body, and `erase` rubs out listed boxes by
hand. All of it is numbers in the job file.

## 5. Loops, and clips that do not start from the idle pose

| The clip | How | Example |
|---|---|---|
| Plays once and returns to idle | end picture = start picture; keep every frame | `hurt`, `overcharge` |
| Loops through the idle pose | end = start; **drop the last frame**, or the pose shows twice at the seam | `rewind` |
| Loops in a pose she has no still of | start **and** end on a frame of an earlier Rika sheet that already has the pose, sent back exactly as it came (`"source": {"raw": …, "index": n}`) | `stun`, from frame 3 of `hurt` |
| A cycle found inside an open-ended take | no end picture; pick the stretch whose last frame leads into its first (`sheet.best_loop` lists candidates; check by eye); the frames before it are a lead-in (`loop_from`) | `swim`, loop 12 to 23 |

The third row is how a mood or a facing is held: pictures steer far more than words. Its
cost is a slightly paler clip and small slips (the amber eyes).

## 6. The five clips

All 256 × 256, transparent, four columns, in `Assets/Sprites/Protagonists/Pixolotl/`.

| Clip | For | Frames | Takes | What came out |
|---|---|---|---|---|
| `Pixo_hurt` | being hit | 16, once | 2 | Flinch, yelp, the tail whips up, back to idle. Take a had the painted gust. |
| `Pixo_overcharge` | E (SOBRECARGA) | 16, once | 1 | Eyes shut, arms thrown wide with a shout, the poncho flares, back to idle. |
| `Pixo_stun` | stunned | 15, loop | 2 | Groggy sway, eyes shut then half open. Take a turned to face the camera. Flaws: amber eyes, a little pale. |
| `Pixo_swim` | water volumes | 24: lead-in 0–11, loop 12–23 | 1 | Tips forward, one clean tail beat. She leans rather than lies flat. |
| `Pixo_rewind` | Shift (RANIBOBER), held | 23, loop | 2 | Eyes shut, one slow backflip, back to idle. Take a was a pirouette (§6.1). |

Suggested rates are in each `.json` (12 frames a second; `stun` 10). `hurt` is 1.3 s at
that rate, long for a hit: play it at 24, or frames 1 to 10.

### 6.1 `rewind`

The held pose for Shift: time runs backward, so she turns over backward.

- **Take a** asked for "one full slow backward somersault on the spot, rolling
  counter-clockwise". It came back as a pirouette: she shuts her eyes and turns once about
  her own vertical axis, back view and front view included, inside a painted swirl of
  sparkles. On-model all the way round, and a usable spin, but not the move.
- **Take b** asked for "one slow backflip on the spot". It came back as the backflip, eyes
  shut, with nothing painted around her. This is the clip. One oddity: on one upside-down
  frame (12) an eye is open.
- Take a is kept as a fallback (`_rika/rewind_a.png`). To build it instead, set the job's
  `use` to `a` and its `post` to `{"main_only": true}` (which drops the sparkles), then
  `sheet.py build pixolotl rewind`.
- A loop is 23 frames, 1.9 s at 12 frames a second, and passes through the idle pose once a
  turn. Shift is held for at most 2.6 s, so the game shows one turn and a bit.

## 7. Pixolotl's animation inventory

| Clip | Sheet | Frames | Cell | Unity's clip length | Made with |
|---|---|---|---|---|---|
| idle | `Pixo_idle` | 16 | 256 | 2.02 s | Rika (website) |
| idle, smiling | `Pixo_walking/Pixo_idle_smiling` | 16 | 256 | none | Rika (website) |
| walk | `Pixo_walking/Pixo_walk` | 16 | 256 | 1.45 s | Rika (website) |
| run | `Pixo_running` | 16 | 384 | 1.27 s | Rika (website), padded |
| jump | `Pixo_jump` | 15 | 256 | 1.93 s | Rika (website) |
| attack (bubbles) | `Pixo_attaking` | 16 | 256 | 1.77 s | Rika (website) |
| super | `Pixo_super` | 15 | 384 | never cut into a clip | Rika (website), padded |
| level-up | `Pixo_levelup` | 16 | 384 | never cut into a clip | Rika (website), padded |
| dead | `Pixo_dead/rika_dc186c82` | 16 | 384 | 3.03 s | Rika (website), padded |
| **hurt, overcharge, stun, swim, rewind** | `Pixo_<clip>` | §6 | 256 | new | Rika (API), this work |
| bubble | `Bubble/PixelBubble` (six poses), `Bubble/Bubble_pop` (16 cells of 128) | | | 0.6 s, 8 frames | copied from Unity's `Sprites/Projectiles`, not hooked up |

- Every older sheet is byte-identical to the Unity project's; nothing else of hers was left
  behind there.
- **Twelve clips are in her library since the hook-up (§8):** the six Unity played and the
  five new ones (`swim` as a lead-in and a loop). All twelve are played since 2026-11-29;
  until then `stun` was played by nothing (the stun rule, §8). `super`, `levelup` and
  `idle, smiling` are in no library: nothing in the game would play them.
- Still without a clip: the arrival when Shift is released, the switch-in landing
  (`Pixolotl.gdd`, "Protagonist Landing Effect"), a fall. Her ultimate is not designed.

## 8. Hooking the clips up (done 2026-11-29, at 64 px per metre)

The owner answered "Yes, hook them up". Her scene now holds an `AnimationPlayer`, and
`Pixolotl.UpdateAnimator` picks the clip.

| When | Clip | Notes |
|---|---|---|
| standing | `idle` | Unity's keys: sixteen frames out, nine back |
| moving on the ground | `walk` | |
| in the air | `jump` | once for each time she leaves the ground, then its last frame |
| a bubble volley | `attack` | restarts on every volley; plays to its end unless she does something else |
| E starts | `overcharge` | once; then **`run` for as long as E lasts**, which is what Unity played for Sobrecarga |
| a hit that reaches her HP | `hurt` | starts ON the flinch (frame 3); see "the stun rule" below |
| Shift held | `rewind` | loops |
| in water | `swim_in`, then `swim` | the lead-in once, then the stroke (the record's `loop_from`) |
| dead | `dead` | the fade to white, last frame held; a respawn returns her to `idle` |
| stunned, for a stun that lasts | `stun` | loops from the end of the hit-stop to the end of the stun, if 0.3 s or more is left then; a shorter stun holds the flinch. See "the stun rule" below |

**It is data.** `Tools/rika/animators/pixolotl.json` names every clip: the six older ones
with the key times and frame order of Unity's `.anim` files, the new ones by the record
beside their sheet. `Tools/rika/animator.py` writes it into the scene.

```bash
/opt/homebrew/bin/python3 Tools/rika/animator.py build pixolotl     # write the scene's library
/opt/homebrew/bin/python3 Tools/rika/animator.py check pixolotl     # exit 1 if the scene is stale
/opt/homebrew/bin/python3 Tools/rika/animator.py measure pixolotl   # frame 0's body box per sheet
```

`build` writes one `AtlasTexture` per frame, one `Animation` per clip (as
`Pomegraknight.tscn` has them), the `AnimationPlayer` node and the sprite's rest frame.
Every id it writes starts with `anim_`; it replaces those blocks whole and leaves the rest
of the scene alone, so it can be run again after any change to the data.

**Two body sizes, one scale.** All nine older sheets are the 408 × 612 still scaled by
256/612, in a 256 px cell or a padded 384 px one: frame 0 is 236 px tall in every one of
them (exact 235.5), its middle (2, 5) px right of and below the middle of the cell. The
Rika clips are 192 px, centred. Three rules follow:

- The scene's `Sprite2D` scale (0.502 = the still's 0.21 × 612/256) is the only number in
  world units. It was written for `idle` and no tool rewrites it.
- No clip keys `Sprite2D:scale`. Each keys **`SpriteFit`**, a ratio (1 for the older
  sheets, 1.2266 for the Rika clips); the property is on `CharacterController` (on
  `Pixolotl.cs` until PumpKing and Sifu Pangda needed it, §11) and multiplies the scene's
  scale. A change of the world's scale changes one number in the scene.
- A Rika frame carries a `margin` on its `AtlasTexture` so her body stands where the older
  clips put it. A margin mirrors when the sprite is flipped; `Sprite2D.offset` does not.

**The stun rule** (for every fighter; changed on 2026-11-29, when the owner picked "Play
the stun clip"). A stunned fighter cannot act and can be shoved; the rule is about its
pose only (`CharacterController.StunPose`):

- A hit-stop holds the frame on show (`Feedback.gdd` §4).
- A stun (KNOWLEDGE, "gain-no"; 0.1 to 1 s for anything that hits a player) holds it too,
  unless the fighter has a clip named `stun` and **at least 0.3 s of the stun is left**
  when the hit-stop lets go (`StunClipMinSeconds`). Then the clip plays to the end of the
  stun, looping. 0.3 s is three frames of her 10 fps loop. With fewer frames it reads as a
  twitch, and it flickers, because the loop's frames are paler than the flinch. A player's
  hit-stop lasts 50 to 150 ms, so no stun under about 0.35 s plays the loop: a 0.1 s stun
  (a 20-damage hit) shows the held flinch, a jolt.
- The kit's animator is not asked for a clip during the stun, and picks one when it ends.
- A fighter without a `stun` clip holds its frame for every stun, as before (Cleopastar,
  who has no AnimationPlayer). So does a fighter whose form of the moment has no stun pose
  (`CanPlayStunClip`: PumpKing's soul).

For her this gives: `hurt`, cut to start on the flinch, is put on screen at the moment of
the hit and held by the hit-stop. A short stun holds it to the end. A stun that lasts plays
`stun`, which was drawn from that flinch frame and starts and ends on it (§5). Then the
recovery: `hurt` from the flinch. After a short stun it runs on by itself; after the loop
her animator starts it. Pomegraknight's stun clip (four frames, from Unity) plays the same
way. It was ported as a one-shot and now loops; he has no hurt clip, so his idle follows it.
PumpKing's and Sifu Pangda's loops, made for the rule, start and end on their idle pose
(§11).

**Death.** The base class dims a dead body to 40 %, its stand-in for a death clip, and
never asked a dead body's animator for a clip. Hers starts from the `Died` event and is
shown undimmed, because the dim turned the fade to white into grey. A fighter killed
while its stun loop plays is held on the frame on show, as one killed in a held stun is,
and a kit with a death clip starts it from `Died` after that (a hit that kills her shows
the flinch first; a hazard tick kills her straight out of the loop).

**The check, and the pictures.** `Scenes/Dev/PixolotlAnimCheck.tscn` puts the real body
through every state with a virtual pad and real hits and reads which clip is on show, at
what size. It reads the stun rule on her and on Pomegraknight (146 checks):

```bash
Godot --headless --path . res://Scenes/Dev/PixolotlAnimCheck.tscn      # exit 0 = clean
```

In a window it also saves a square around her every few ticks, and `animator.py film`
joins them into `ingame_ground.gif`, `ingame_skills.gif`, `ingame_water_death.gif`,
`ingame_stun.gif` and `ingame_states.png` in `Docs/Art/RikaAnimation/`:

```bash
open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" \
     --resolution 1152x648 res://Scenes/Dev/PixolotlAnimCheck.tscn -- --shots=/abs/dir
/opt/homebrew/bin/python3 Tools/rika/animator.py film pixolotl /abs/dir
```

The pictures hide her orange route markers and the range overlay: both are drawn over her
body in play, and that is how the game looks today.

**What the pictures show that is not right yet** (none of it from the hook-up):

- The cyan tint of E covers the whole of `overcharge` and `run`.
- The white frames of `dead` carry the teal rim of the old sheet (§1).
- Her tail dips below the floor line in `walk` and `jump`: the older sheets draw it to the
  edge of the frame.
- The bubbles are still circles (`Bubble/` is not used).

**The next fighter:** write `Tools/rika/animators/<name>.json` (run `measure` for the two
numbers of each family), `build`, and copy the check. Every fighter has `SpriteFit` (the
base class). A fighter whose library was written by hand can keep it and take one clip at
a time from `Tools/rika/addclip.py` (§11).

## 9. Cost

206 credits at the start, 142 at the end: **64 credits, eight calls, five clips** — 12.8
credits a clip with the retakes, which is $0.38 to $0.93 depending on the pack.

| Call | Credits | Kept |
|---|---|---|
| `hurt` a | 8 | no: the painted gust |
| `hurt` b | 8 | yes |
| `stun` a | 8 | no: turned to face the camera |
| `overcharge` a | 8 | yes |
| `stun` b | 8 | yes |
| `rewind` a | 8 | no: a pirouette (kept as the fallback) |
| `swim` a | 8 | yes |
| `rewind` b | 8 | yes |

Then, on 2026-11-29, for §11: PumpKing `stun` a and Sifu Pangda `stun` a, 8 each, both kept
(the owner's "Yes, 16 only": no retakes). The balance went 78 → 62; the `vk-foes` session
had spent its own 56 in between.

## 10. Not tested

- V1 through the API (5 credits a call; the job `hurt_v1` is written and not run).
- Whether a seed reproduces a sheet.
- A middle picture (`use_mid_image`) — the obvious next thing to try for an action it will
  not act out from words.
- Frames below 256 px (6 credits), and Rika's own character, item and map generators.
- A refund on a failed job (none failed).

## 11. PumpKing's and Sifu Pangda's stun loops (2026-11-29)

The stun rule (§8) plays a fighter's `stun` clip. These two had none, so every stun froze
them. One Rika call each, on the owner's "Yes, 16 only" (no retakes):

| | PumpKing | Sifu Pangda |
|---|---|---|
| Job | `jobs/pumpking.json`, `stun` | `jobs/sifupangda.json`, `stun` |
| Start and end picture | his idle frame 0 (`Pump_idle_1`, 256 px cells), the body 192 px tall | his idle frame 0 (`Sifu_Idle`, 384 px cells), 192 px tall |
| Size ratio (`SpriteFit`) | 226 / 192 = 1.1771 | 241 / 192 = 1.2552 |
| Take | a (`032e9ac8`), 178 s | a (`f643ded2`), 180 s |
| What came out | a groggy stagger: knees buckle, shoulders slump, arms spread for balance, then he recovers; headless on every frame | a groggy slump: head and shoulders sink about 8 px, held, then he recovers; on-model, eyes open, little side-to-side sway |
| The clip | 15 frames (the 16th is the first again), a 10 fps loop, 1.5 s | the same |
| In the scene | one `AtlasTexture` a frame, like his other clips | the sheet cut by `hframes` 4, `vframes` 4 and `frame`, like his other clips |

Neither has a hurt flinch, so each loop starts and ends on idle frame 0 and passes through
it (§5, second row). A stun of 0.3 to 1 s shows its first half, the slump, and the
animator's idle follows. A hit that lands while PumpKing's 3.75 s idle has pumpkins in his
hands jumps to the empty-handed frame 0 as the loop starts, under the hit's flash and
effects.

- **His head rides on his collar.** PumpKing's head is a sprite of its own (`NeckHead`).
  `addclip.py sway` finds the frame-0 collar box (95 to 160 × 32 to 95 px of the clip) on
  every frame and keys it on `PumpKing.NeckSway`, in pixels of his idle sheet: times the
  sprite's scene scale it is world pixels, and it mirrors with the body. Every other clip
  keys (0, 0). In the slump the collar goes up to 17.7 px left and 10.6 px down of his idle
  sheet (9 and 5 world pixels); a head left where it was floats above the shoulders.
  `SyncNeckHead` now runs on every live frame, so the head also blinks and tints with the
  body through a stun or a hit-stop (before, it kept its last state until the stun ended).
- **His soul has no stun pose.** The loop draws his body, so a stunned soul holds its
  frame (`CanPlayStunClip`), and a soul that begins inside the loop (Shift's 0.5 s windup
  runs on through a stun) puts its own frame on show at once and holds it.
- **The cyan the model grew.** His idle frame 0 carries the website's dark teal ground in a
  gap between coat and arm (36 px; KNOWLEDGE v0.12.24 on `#004040`). Rika grew it into a
  bright cyan patch of up to 345 px a frame. `post.cut_family` (`sheet.py`) cuts that colour
  family wherever it is, as ground: nothing of his leans cyan (measured: no body pixel
  between 20 and 50). His older sheets still carry the teal; they were not touched.
- **Sifu's patch of sand** under his feet stays in place through the loop.
- **`Tools/rika/addclip.py`** adds one clip to a library written by hand, as `animator.py`
  writes a whole one: `build` and `check <character> <job>` (exit 1 if the scene is stale),
  `sway`. The job's `scene` table says how the fighter keys its frames (`cut`: `atlas` or
  `grid`), which properties every other clip must key at rest (`rest_keys`), and the collar
  box (`neck`). Every id it writes starts with `<job>_`.
- **The check:** `PixolotlAnimCheck` reads PumpKing, BOSS PumpKing and Sifu Pangda after
  Pomegraknight (240 checks): each library at one body size, a short stun held, a long one
  looped at its ratio, idle after it; PumpKing's head on his collar through the loop facing
  left, blinking with him; a stunned soul held; a soul begun in the loop holding a soul frame.
- **Pictures**, in `Docs/Art/RikaAnimation/`: `stun_before_after_pumpking.gif` and
  `stun_before_after_sifupangda.gif` (the check's squares, the frozen frame of the
  `stun-clip` branch and the loop, side by side from the hit), and in `PumpKing/` and
  `SifuPangda/` each clip's frames and its GIF beside the idle at one body size.

## 12. Growth between two different pictures: the haunted vine and tree (kh-art, 2026-12-09)

*The owner: "每种东西都要有三个阶段，不同的生长阶段，之后使用rika来生成链接三个阶段的精灵图。（两两分别生成，最高帧率）".*
The first clips whose end picture is not their start picture: a plant painted at three ages
(`Tools/realm_art/khd_obstacles_prompts.json`, GPT Image 2.6), and Rika joining stage 1 to 2 and
stage 2 to 3. Jobs: `Tools/rika/jobs/hauntedvine.json`, `hauntedtree.json`. Four clips, one take
each, 8 credits a clip (1062 → 1030).

- **The pictures.** One sheet holds a plant's three stages at one scale. `Tools/realm_art/khd_stages.py`
  cuts them and sets each on the 256 px frame with its roots at one point (the frame's middle,
  row 250) and the full-grown stage 240 px tall, so the start and the end picture of a clip
  already agree about where the plant stands. A job names them as ready frames
  (`{"sheet": …, "cell": [256, 256], "index": 0, "as_is": true}`) for `source` and `end`.
- **The key colour is green** (`#00FF00`) for a magenta and plum plant, with
  `cut_family {"colour": "#00FF00", "excess": 24}` (nothing of the plant is green) and
  `main_only` (one plant is one piece: the pale smears Rika leaves above a growing tip go).
- **Frames: 32**, the most the web app offers ("the highest frame rate"). The API's own limit is
  1 to 256 (its page, read 2026-12-09); more than 32 is untested. `color_count` 256.
- **Rika overshoots.** Told "it only ever gets taller… never shrinks back", the vine's first clip
  still grew from 46 px to 237 (twice its end picture's 122) and sank back into the end picture
  over its last six frames. The other three rose and stopped. So a growth clip is read by height
  (`Tools/realm_art/khd_growth.py`, `growing`): the frames no taller than the end picture are kept
  in order (the rise, then the last frames as it settles into the end pose) and the overshoot
  between them is left out. The vine keeps 49 of 63 frames.
- **The last frame can be a ghost.** The vine's second clip ends on its end picture laid half-clear
  over the frame before it. The clip is cut one frame short (`clip.frames`) and the game shows the
  painted still after it.
- **Colour.** Rika repaints what it is sent hotter, lighter and flatter. Every frame is graded back
  to the painted stills: its colours' mean and spread per channel are set to those of the stage
  pictures at its place between them (`graded`). The outermost pixel of a keyed frame is paint
  mixed with the key and shows pale on a night sky; it takes the colour of the paint just inside
  it (`mend_rim`).
- **Size.** 256 px is still the largest frame. A 9 m vine is shown at twice its frame's pixels on a
  1080p screen and a 10.5 m tree at 2.3 times: softer than the painted stills (64 px per metre). So
  the stills are what the game rests on (sprout, young, grown) and Rika's frames only carry the
  growth between them.
- **What the game gets** (`Assets/Sprites/Obstacles/<Plant>/`): `<stem>_stage{1,2,3}.png` and
  `<stem>_stages.json` (the stills, one canvas, one root point), `<stem>_grow.png` and
  `<stem>_grow.json` (every kept frame in order, the frame each stage rests on, and how tall the
  plant stands in each frame as a share of its full growth, so a frame can be matched to a body's
  length).
- **Made a second time (2026-12-10, v0.17.23).** The stage stills were painted again in the realm's settled look
  (GPT Image 2.5 Sunburst; `Docs/_handoff/kh-art.md` §7) and the four clips run again with `--force`: the same jobs,
  prompts and seeds, 32 credits (1030 → 998), about six minutes a clip, three at a time. The vine: 58 of 63 frames kept (28 + 30), stage 2 on frame 27, 59 px to 134 to 236. The tree: 61 of 64 frames kept (32 + 29), stage 2 on frame 31, 58 px to 147 to 233.
  The lessons above held: one clip rose past its end picture and was read by height, the frames between the stills
  are softer than the stills, and the grade to the stills brought Rika's hotter colours back.
- **Three more plants (2026-12-13, `Docs/_handoff/fix-vines.md`; `KingdomOfHorror.gdd` §5.2a).** The haunted vine became a
  family of four plants by height (the owner: "生成几种高矮不同的haunted vine，以及对应的动画，不要用一个翻来覆去的做"), and the
  bush, the briar and the great vine were made the vine's way: one sheet of three ages each (GPT Image 2.5 Sunburst,
  `Tools/realm_art/khh_vines_prompts.json`), `khd_stages.py`, the jobs `hauntedbush.json`, `hauntedbriar.json` and
  `hauntedgreatvine.json` (the vine's defaults), `khd_growth.py`. Seven clips, 56 credits (998 → 942), four to seven
  minutes a clip, three at a time. Kept: the bush 57 of 64 frames (stage 2 on frame 31; 72 px to 130 to 199), the briar
  45 of 64 (frame 14; 60 to 133 to 232), the great vine 57 of 64 (frame 31; 58 to 128 to 233). No last frame was a ghost.
  - **A plant wider than it is tall is set smaller in the frame.** The bush is 1.13 times as wide as it is tall; at
    240 px tall it would cross the frame's sides. `khd_stages.py` keeps 8 px clear at each side (`RIKA_SIDE`), so the
    grown bush is 205 px tall, and the sidecar's `rika.full_px` says so.
  - **Words do not hold a height between two pinned pictures.** The briar's first clip rose to 229 px against an end
    picture of 138 and forked only as it sank back. A second take, asked to "grow slowly and only a little… and never
    grow taller than that", rose to 230. Both are read by height; the second keeps one frame of the splitting tip at
    the join and is the one used (`"use": "b"`), the first is in the job file as the fallback. A middle picture
    (`use_mid_image`, §10) is the next thing to try for a clip that must not overshoot.
  - **A leaning stem has no column over its root.** The briar's stem leans, so the bare column the cutter measured
    (0.13 of its height) would have had the game widen it to twice its painted width. Its body is read as what covers
    the stem with its thorns either side of the root (`khd_stages.py`, `column_reach`: 0.34).
  - Pictures: `Docs/_handoff/fix-vines/family_stills.jpg` (every still at one scale beside a 2 m fighter),
    `family_growth.jpg` (a strip of each clip) and `rika/` (every frame, a GIF and the steps at the game's size, per plant).
