# Hand-off — `rika-anim` (rika-ai.com tried on Pixolotl)

Branch `claude/rika-pixolotl-animation-ff90e0`, cut from v0.12.22 (`127f3b0`). Five
unversioned commits; the integrator applies the version trio and moves the text below into
`KNOWLEDGE.md` / `Migration.md` / `HANDOFF.md`. Nothing was pushed; `main`,
`LocalTimeScale`, the main checkout and the other worktrees were not written to.

**Status: the five clips are done; hooking them into her scene is started and NOT
finished.** Five Pixolotl animations at 256 × 256 are in the repo and were shown to the
owner; the script reproduces them; the doc is `Docs/Art/RikaAnimation.md`. On 2026-11-29
the owner answered "Yes, hook them up". The usage limit stopped that work after the
reading and the data file (next section).

## Hooking the clips up — started 2026-11-29, stopped at the usage limit

**Nothing under `Scenes/` or `Scripts/` is changed yet.** Her scene still shows one still.

**Done:** `Tools/rika/animators/pixolotl.json` — her AnimationPlayer as data, twelve clips:
the six Unity played (`idle`, `walk`, `run`, `jump`, `attack`, `dead`; key times and frame
order copied from Unity's `.anim` files, which are outside the repo) and the new ones
(`hurt` from its flinch frame, `overcharge`, `stun`, `swim_in` + `swim`, `rewind`). **No
tool reads it yet**: `Tools/rika/animator.py`, which it names, is not written.

**Decided, with the reason** (all measured or read in the code; none of it built):

- **Track layout** as `Scenes/Pomegraknight.tscn`: one `Sprite2D:texture` track per clip,
  one `AtlasTexture` per frame; a `RESET` clip on idle frame 0; no autoplay.
- **Two body sizes, not three.** Every older sheet is the 408 × 612 still scaled by
  256/612, in a 256 px or a padded 384 px cell: frame 0 is 236 px tall in all nine (exact
  235.5), its middle (2, 5) px off the cell's middle. The new clips are 192 px, centred.
  The doc's "the 384 px ones about 250" is wrong and must be corrected. Ratio 1.2266.
- **Size: no clip keys `Sprite2D:scale`** (KNOWLEDGE forbids it, and `scale64.py` doubles a
  node's scale, not a key, so she would land half size). Each clip keys `.:SpriteFit`, a
  ratio (1 for the older sheets, 1.2266 for the new). `Pixolotl.cs` gets
  `[Export] public float SpriteFit` whose setter writes `Sprite.Scale = rest × fit`, the
  rest scale read from the scene in `InitCharacter`. The scene's `Sprite2D` scale goes from
  0.105 to **0.251** (0.105 × 612/256: same size on screen as today). Move `SpriteFit` to
  `CharacterController` when a second fighter gets Rika clips.
- **Place:** a new clip's body must sit (1.36, 4.26) px off its cell's middle to stand
  where the older ones do: `margin = Rect2(2.72, 8.53, 2.72, 8.53)` on its AtlasTextures.
  A margin mirrors with `FlipH`; `Sprite2D.offset` does not, so it would be wrong facing left.
- **States** (Unity's controller, plus the new clips), in this order: Shift held →
  `rewind`; a one-shot still playing (`attack`, `hurt`, `overcharge`) is left alone;
  swimming → `swim_in` once, then `swim`; E on → `run` (that is what Unity played for
  Sobrecarga); in the air → `jump` once, held; else `walk` / `idle`. A bubble volley
  restarts `attack`; E starting plays `overcharge`.
- **`hurt`** starts from `DirectDamageTaken` (then `Anim.Seek(0, true)` so the flinch is on
  screen before the base class freezes the frame for the stun window). **`dead`** starts
  from `Died`, with `Anim.SpeedScale = 1`.
- **Base class:** one accessor, `protected bool Swimming => _softVolumes.Swims && !_dead;`
  beside `Dead` (no other branch touched those lines).
- **`stun` is in the library and played by nothing.** A stunned body holds its frame (the
  gain-no rule; Pomegraknight's stun clip is unused for the same reason). Stuns that reach
  a player last 0.1 to 1 s. Playing the loop means changing that rule: the owner's call.

**Found on the way, not fixed:** `CharacterController._Process` returns before
`UpdateAnimator` when the body is dead, so `Pomegraknight`'s `if (Dead) PlayAnim("dead")`
never runs and no fighter's death clip plays today.

**Left, in order:** `Tools/rika/animator.py` (`build`: splice the generated blocks, ids
prefixed `anim_`, into the scene and leave the rest; `measure`: frame 0's body box per
sheet); the scene; the kit and the accessor; import, build and every check scene of
40-QA; run `scale64.py` from its branch on a scratch copy of the new scene and see her at
the right size; capture her in a window in each state and send the owner the pictures;
`RikaAnimation.md` §7 and §8; the caveats below for `SpriteFit`, the margin and the death
clip.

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

- **Hooking the clips up**: asked for by the owner on 2026-11-29, started, not finished.
  See "Hooking the clips up" above for what is decided and what is left.
- **The bubble art** is copied, not used.
- **Not tested** (credits): V1 through the API (`hurt_v1` is written in the job file, 5
  credits, saves under `Docs/Art/RikaAnimation/tests/`); whether a seed reproduces a sheet;
  a middle picture; frames below 256 px.
- Still without a clip: the arrival when Shift is released, the switch-in landing, a fall.
- `HANDOFF.md` §0 can say that Rika is the animation tool for characters that have a still,
  and that the crab's session should read `RikaAnimation.md` §0.
