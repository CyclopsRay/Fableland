# Hand-off — `rika-anim` (rika-ai.com tried on Pixolotl)

Branch `claude/rika-pixolotl-animation-ff90e0`, cut from v0.12.22 (`127f3b0`). Unversioned
commits; the integrator applies the version trio and moves the text below into
`KNOWLEDGE.md` / `Migration.md` / `HANDOFF.md`.

**Status: STOPPED MID-TASK at commit 2 — the session's usage limit ran out (2026-11-28,
about 19:00 UTC). Two of five animations are done; three renders were still running.**

## Done

- `Tools/rika/rika.py` (API client: key lookup, submit, poll, download, ledger, `keycheck`)
  and `Tools/rika/sheet.py` (reference in; keyed frames, sheet, contact sheet and GIF out).
  Jobs are data: `Tools/rika/jobs/pixolotl.json`.
- **`hurt`** (take b) and **`overcharge`** (take a): 16 frames each, 256 × 256, transparent,
  in `Assets/Sprites/Protagonists/Pixolotl/Pixo_hurt/` and `Pixo_overcharge/`, each with a
  `.json` record (settings, gen_id, seed, cost) and `_rika/` (raw sheet, references, frames;
  `.gdignore`). Previews: `Docs/Art/RikaAnimation/{hurt,overcharge}.gif` and `_frames.png`.
  Both were shown to the owner.
- Unity's bubble art copied in, not hooked up: `Pixolotl/Bubble/PixelBubble.png` (six poses)
  and `Bubble_pop.png` (was `Bubble0:1.png`; 4 × 4 cells of 128 px; Unity played 8 of them
  in 0.6 s). The port still draws the bubble as a circle (`PixolotlBubble.cs`).
- Nothing else in Unity's `Characters/Pixolotl` is missing from the port (all ten PNGs are
  byte-identical).

## Running when the session stopped (paid, 8 credits each, already charged)

The three background processes download their sheet when the job ends and append to
`Tools/rika/ledger.jsonl`; look for the files first, and fetch by gen_id if one is missing
(`rika.py job <gen_id>` prints the `output_images` URL; the service keeps API results only
for a while).

| Job | gen_id | Expected file |
|---|---|---|
| `stun` take b (start = end = frame 3 of `hurt_b`, 16 frames) | `6a7f79f9-7eba-420f-839d-c792c48b9429` | `Pixo_stun/_rika/stun_b.png` |
| `rewind` take a (start = end = idle still, 24 frames) | `dedd8c54-bc37-4bf4-8b05-d0b12c3f3b75` | `Pixo_rewind/_rika/rewind_a.png` |
| `swim` take a (idle still, no end image, 24 frames) | `61689d35-3c89-43b6-8b09-787d5d4f7098` | `Pixo_swim/_rika/swim_a.png` |

For each: look at the raw sheet, set `"use": "<take>"` on the job in the job file, then
`sheet.py build pixolotl <job>` and `sheet.py show pixolotl <job>`, and send the GIF and the
contact sheet to the owner. For a loop made with start = end, drop the last frame
(`"clip": {"frames": [0, 14]}`), or the pose shows twice at the seam. `swim` will probably
drift like `stun` take a did; the fix is the one used for `stun` b: take a good swimming
frame of the first sheet and start **and** end a second job on it
(`"reference": {"source": {"raw": …, "cell": [256, 256], "index": n}, "end": "start"}`).

## Not done

- `Docs/Art/RikaAnimation.md` (how to call it, settings, cost, good and bad, the verdict
  against the GPT Image 2.5 sheet method). Not written. The facts for it are below.
- The V1 comparison test (`hurt_v1` in the job file, 5 credits, saves under
  `Docs/Art/RikaAnimation/tests/`). Not run.
- Verification of commit 2: `rika.py keycheck` is clean and the Python parses; the Godot
  import and `dotnet build` were clean at commit 1 and **not re-run** after
  `Pixo_overcharge.png` and the two bubble PNGs were added. No code or scene changed.
- Hooking any clip into `Scenes/Pixolotl.tscn` (her scene shows one still; none of her
  fourteen sheets is played). Left for the owner's verdict and for after `scale-64`.

## Cost ledger

206 credits at the start. V2 at 256 px costs 8, taken at submit.

| Call | Credits | Result |
|---|---|---|
| `hurt` a | 8 | motion good; "an unseen blow from the right" painted as a gust of wind |
| `hurt` b | 8 | **used** |
| `stun` a | 8 | failed: turned to face the camera, cheerful face, sparkles painted |
| `overcharge` a | 8 | **used** |
| `stun` b, `rewind` a, `swim` a | 24 | running |

Balance **150** with all seven charged. A fourth simultaneous submit was refused (HTTP 429,
"You already have 3 job(s) running") and cost nothing.

## Facts for the doc and for KNOWLEDGE (measured, 2026-11-28)

- **Price:** V1 `/generate` 5 credits; V2 `/generate-v2` 8 at a 256 px long side, 6 below.
  Packs: 40 for $2.90, 250 for $9.90, 1000 for $29.90, so a 256 px V2 clip is $0.24–0.58.
  (The site's docs page says 4 and 6; the API page and the measured charge say 5 and 8.)
- **A V2 call:** 1–3 opaque PNGs at exactly `pixel_size` (start, optional middle, optional
  end), a prompt, `output_frames` (16 / 20 / 24 / 32 on the web; the API takes 1–256),
  `color_count`, `seed`, `ai_expand`. Returns one RGB PNG, 6 columns of 256 px cells, still
  on the ground colour, unused cells filled with a second ground tone. 160–290 s per job.
  `output_params` comes back null; the expanded prompt is not returned.
- **Background removal is not an API feature**; the web Player does it in the browser. The
  web app paints `#004040` under a transparent sprite, which is a colour Pixolotl's older
  sheets still carry as specks and rims. `sheet.py` sends her on `#0000FF` (141 away from
  her nearest colour) and keys by distance, by colour family and by enclosed holes.
- **Symptom → rule → why.** A word that can be drawn is drawn ("blow" became wind) → a
  prompt names only what her body does → the model illustrates nouns.
- **Symptom → rule → why.** With no end image she drifted to a front view and a wrong mood
  → pin the end (`use_end_image`, end = start for a one-shot that returns to idle or for a
  loop) → the first frame matches the reference to 98 % of pixels and, with an end image,
  so does the last; without one the last frame is 13 % away.
- **Symptom → rule → why.** Text did not change her expression for a state clip → start
  from a frame of an earlier Rika sheet that already has the face → references steer more
  than words.
- **Character consistency is the tool's strength:** on every frame of every take she is the
  same character in her own style, including the takes that failed for other reasons.
- New clips draw her 192 px tall in the 256 px frame (her older 256 px sheets: about 235),
  to leave room to move: a scene scales them by 235/192. Recorded per clip, not in code.
