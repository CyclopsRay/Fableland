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
- **None of it is played yet.** `Scenes/Pixolotl.tscn` shows one still, and
  `Pixolotl.UpdateAnimator` only tints her during E.
- Still without a clip: the arrival when Shift is released, the switch-in landing
  (`Pixolotl.gdd`, "Protagonist Landing Effect"), a fall. Her ultimate is not designed.

## 8. Hooking the clips up (not done)

Left for the owner's verdict, and for after the move to 64 px per metre, which rewrites
the scene's scale. What a hook-up needs is in each clip's `.json`: the frame size, the
columns, the frame count, the rate, whether and from where it loops, and the height she is
drawn at (192; the older 256 px sheets about 235; the 384 px ones about 250), so one body
size on screen is `scale × 235 / height`. `build_foes.py` shows the scene side: one
`AtlasTexture` per frame, one `Animation` per clip, each key naming its frame.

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

## 10. Not tested

- V1 through the API (5 credits a call; the job `hurt_v1` is written and not run).
- Whether a seed reproduces a sheet.
- A middle picture (`use_mid_image`) — the obvious next thing to try for an action it will
  not act out from words.
- Frames below 256 px (6 credits), and Rika's own character, item and map generators.
- A refund on a failed job (none failed).
