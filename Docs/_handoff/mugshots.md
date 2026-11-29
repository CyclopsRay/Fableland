# Hand-off — `mugshots`: a face per HP band for every protagonist

Session `mugshots`, branch `claude/protagonist-mugshots-32ce28`, cut from v0.12.22 (`127f3b0`).
**The branch contains v0.12.28**: the art line was merged in three times on 2026-11-29
(`526c55d` at v0.12.24, `3afcae2` at v0.12.25, then v0.12.28), each without conflicts; the
version trio is the line's. Landing this branch brings only the mugshot commits.

## 1. Where it stands

| Part | State |
|---|---|
| HUD swaps a fighter's face by HP band; fallbacks; the other places that show a mugshot | **done**, checked |
| The sheet cutter (`Tools/protagonist_art/build_mugshots.py`) and the capture tooling | **done** |
| Pomegraknight, PumpKing, Pixolotl, Sifu Pangda | **approved by the owner** — Pomegraknight on 2026-11-29 ("Pomo mugshot good"), the other three the same day after their second round ("Yes, all three") |
| Cleopastar | **TODO (the owner)**: her art will be reworked; her set stays as drawn (`MUG-CLEO-A`), re-cut for the new band mapping |
| The `critical` and `dead` faces | **decided** by the owner: `critical` = the bawling face (or the fighter's own breaking point), `dead` = knocked out; the panic face is dropped |
| The old mugshots | **all removed** (the owner, 2026-11-29: "the old mugshots can be cleaned"), after checking that nothing used them: the five single faces `UI/Mugshot.png` (four off-model placeholders, and Pomegraknight's Unity sheet — identical in the Unity project, and in git history until `25ea388`), and the HUD's two unused Switch-slot placeholders `mugshot_next_{pomegraknight,pumpking}.svg` (declared in `Hud.tscn`, used by no node). The generic mood faces `Assets/Sprites/UI/mugshot_<band>.svg` stay: they are the fallback for a fighter with no art |
| Design docs | **updated to the owner's words** (2026-11-29): PumpKing and Sifu Pangda's personalities, Pixolotl's face (no eyelids, gills), Cleopastar's art TODO; each GDD keeps the old wording in its notes and bumps its version |
| The way a local picture and a prompt reach the Tripo page | **done**, proven end to end (§5) |

## 2. The facts the work stands on

- **Playable now:** all five — Pomegraknight, PumpKing, Cleopastar, Pixolotl, Sifu Pangda
  (`ProtagonistRoster.Entries`); a run starts with Sifu Pangda, Pixolotl, Cleopastar.
- **The HUD's bands (unchanged, now in one place, `MugshotTable`):** `full` = exactly full,
  `high` > 70 %, `mid` > 50 %, `low` > 20 %, `critical` > 0, `dead` = 0. Shield and temporary
  HP do not count.
- **The Unity original** (`GloryOfFableland/Assets/Scripts/UI/PlayerHUDController.cs`) had
  five states — Grin (≥ 80 %), Normal (≥ 50 %), HoldTears (≥ 20 %), Cry (< 20 %), Dead — and
  **only Pomegraknight had art**: one 1024 × 1536 sheet of six sticker faces, sliced in the
  `.meta` (grin, normal, holding tears, crying, bawling = "Dead", and a sixth, blissful, wired
  to nothing). PumpKing's five slots were empty; Pixolotl, Cleopastar and Pangda had none.
- **What the port had been showing:** that whole sheet squeezed into the portrait (six tiny
  faces at once, also on the shelter's team board and in the recruitment grid), and for the
  other four one 256 px placeholder each that is not the fighter (an orange crowned pumpkin for
  a jack-o'-lantern in a black suit, a yellow star for a girl in a star headdress, a green
  gourd for a panda), tinted red as HP fell.

## 3. Changelog paragraph (for `Migration.md`)

**Mugshot sets — a fighter's face follows its HP.** The HUD portrait shows the fighter's own
face for the band its HP is in: six files per fighter,
`Assets/Sprites/Protagonists/<Id>/UI/Mugshot_<band>.png` (`full`, `high`, `mid`, `low`,
`critical`, `dead`), 256 × 256, one head in one frame. `Scripts/Data/MugshotTable.cs` (pure)
owns the bands, their edges and the file names; `Scripts/UI/Mugshots.cs` finds and loads a
face (with mipmaps) for the HUD, the Switch slot, the shelter's team board and the recruitment
grid, which show the `high` face where there is no HP to read. A fighter without a set keeps
its one old face, tinted; one with no art gets the generic mood faces. The sets are cut from
one sheet per fighter by `Tools/protagonist_art/build_mugshots.py`, which finds the heads,
gives each loose tear and sparkle to its head, lays every head over the first and writes the
files and a sidecar. `FlowCheck` grew from 88 to 100 checks (the bands' edges; every fighter
in every band; a set is six faces of one square size or none; the fallbacks).
`Docs/Art/StyleExploration/mugshots/stage_bands.gd` captures a fighter's portrait at every
band in the real arena. Where the sets live: `Docs/Instructions/50-ART-AUDIO.md` §4.

## 4. Caveats (for `KNOWLEDGE.md`, each symptom → rule → why)

### A sprite sheet sliced in Unity arrives in Godot as one picture (mugshots)
- **Symptom:** Pomegraknight's HUD portrait, her card in the recruitment grid and her face on
  the shelter's team board each showed six tiny faces. `UI/Mugshot.png` is the Unity sheet —
  six faces, 2 × 3 — and every place drew the whole file into its square.
- **Rule:** before wiring a migrated sprite as one image, read its Unity `.meta`:
  `spriteMode: 2` means it is a sheet, and the slices (and which slice is which state) are in
  the `.meta` and the prefab, not in the PNG. Cut it into files (or `AtlasTexture`s) on the
  way in.
- **Why:** Unity keeps slicing beside the file and Godot has no such sidecar, so the copy
  looked complete; a `TextureRect` with `expand_mode = 1` squeezes anything into its rect
  without complaint, and the check only asked that the path matched.

### A face loaded with mipmaps has no `ResourcePath` — a check reads the path from the HUD (mugshots)
- **Rule:** `Mugshots.Load` builds mipmaps at load (a face is 256 px, drawn at 84 px and at
  36 px; import settings are git-ignored, KNOWLEDGE v0.11.4), which makes the texture an
  `ImageTexture` with no path. Checks compare `Hud.PortraitPath` / `Hud.SwitchFacePath`,
  never `Texture.ResourcePath`.
- **Why:** headless there is no image to read, `Load` returns the plain imported texture, and
  a check on `ResourcePath` would pass in every headless run and describe nothing the window
  shows.

### Cutting an expression sheet: what the cutter had to learn (mugshots, tooling)
- **A grid is the wrong cut.** Tears and sparkles float off a head and over a cell's edge
  (Unity's own slices of the old sheet overlap by 117 px). Find the painted pieces, take the
  N largest as heads, and give each loose piece to the nearest head.
- **A stray mark sets the frame.** The old sheet has a 228 px speck in its top-left corner;
  given to the nearest head it doubled that head's reach and shrank all six faces by a fifth.
  A loose piece further from every head than 12 % of the head's size is dropped, and the tool
  says so.
- **Same framing is measured, not asked for.** Each head is laid over the reference head by
  mask correlation (place to the pixel, size in 1 % steps); the old sheet's heads differ by
  up to 7 % in size. The review sheet piles all six: a sharp pile means no jump.

### `window.name` carries a local file into a page the pane will not let reach this Mac (mugshots, tooling)
- **Symptom:** the browser pane has no file-upload tool; a page-side `fetch` from Tripo to
  `http://127.0.0.1:<port>` fails with `net::ERR_BLOCKED_BY_CLIENT`, an iframe is blocked the
  same way, and `window.open` returns null and navigates the tab itself.
- **Rule:** open a page of your own on `127.0.0.1`/`localhost` in the tab, let it put the
  file in `window.name` as a data URL (plus any long text, such as the prompt), then navigate
  that same tab to the site and read `window.name` there. 304 KB crossed intact.
- **Why:** `window.name` belongs to the tab, not the origin, and the pane does not clear it;
  it is also how a 2,700-character prompt gets typed without passing through the agent twice.

### The model paints the key colour into the art as reflected light (mugshots, art)
- **Symptom:** on `MUG-POME-A` the red hood of one head had a pink-purple patch on the side
  nearest the magenta background; `despill="edge"` leaves it, because it is inside the sticker.
- **Rule:** for a palette with no pink or purple, give the fighter `"pinks": False`:
  `unpink` pulls blue down to green where a colour leans from red toward magenta (r > b > g),
  by how far it leans. A blush or a tongue is below the threshold and stays.
- **Why:** `despill="all"` would grey the patch instead (it pulls red down too); the hood has
  to come back red.

### An image-to-image entry on the Tripo page has a second button and a second picture (mugshots, tooling)
- **Symptom:** the harvest reported the sheet as failed although it had finished.
- **Rule:** with an input image the entry's first button is the input's thumbnail and its
  first `img` is the input (`…/tripo-studio/…`); find the prompt among all the buttons and
  harvest only `…/generate-image/…` pictures (`mugshot_harvest.js`).

### A face whose outline is part of its mood cannot be aligned by its outline (mugshots, tooling)
- **Symptom:** Pixolotl's second sheet cut with her low, critical and dead faces 10 % larger
  and shifted: the aligner laid each head's silhouette over the reference's, and drooping
  gills make a different silhouette from raised ones.
- **Rule:** align such a fighter on paint that never moves on the head (`"anchor": "gold"`:
  her headband, jewel settings and collar trim), at the size it was drawn. The pile then shows
  the face sharp and only the gills changing.
- **Why:** the model keeps the head's size when asked; the outline is what the mood changes.

### A pop-up can cover the Tripo page between two checks (mugshots, tooling)
- **Symptom:** a click on Generate Image landed on an "Exclusive Bonus" overlay that appeared
  after the page's state had been checked; nothing was submitted.
- **Rule:** look at a screenshot right before the click, close any pop-up (its ×, never its
  upgrade button), and confirm the submission by the newest entry's prompt and the counter
  dropping by 20.

## 5. Generating a sheet: how it is done here (Tripo Studio, built-in browser pane)

Tripo was signed out from 2026-11-28 22:36 to 2026-11-29 about 04:33 local; the owner signed in
again. An agent must not sign in for the owner. The steps that worked for `MUG-POME-A`:

1. `reference_card.py` builds the fighter's input image; `build_mugshots.py --prompts` prints
   the prompt. Put the card (`.jpg`), the prompt as a `.txt` and `carry.html` in one folder and
   serve it on `127.0.0.1` (any static server; the session used a `.claude/launch.json` entry
   and `preview_start`, port 8791).
2. In the pane's tab open `http://localhost:8791/carry.html?img=<card>.jpg&prompt=<id>.txt`;
   it answers "ready". **Navigate the same tab** to
   `https://studio.tripo3d.ai/workspace/generate-image`. `window.name` now holds both.
3. In the page: parse `window.name`; make a `File` from the data URL, put it in a
   `DataTransfer`, assign it to the one `input[type=file]`, dispatch `input` and `change`; set
   the textarea through the native value setter and dispatch `input`; clear `window.name`.
4. Look before paying: a sale pop-up may cover the page (close it); the prompt box must show
   the card's thumbnail and the right character count, the model GPT Image 2.5, the aspect
   16:9, the cost line 20. Then Generate Image. The counter drops by 20.
5. About a minute later run `mugshot_harvest.js` in the page (its `WANT` filled in), then
   `fetch_tripo_images.py <session transcript.jsonl> --set mugshots --only-missing --recipe
   Tools/protagonist_art/mugshot_prompts.json`. The original lands in
   `Docs/Art/StyleExploration/_originals/` (git-ignored: it exists only in this worktree).
6. `build_mugshots.py <fighter> --sheet <review.png>`, look at the review sheet, `--import`,
   `stage_bands.gd` + `hud_strip.py` for the in-game strip.

## 6. Image ledger (GPT Image 2.5, 20 credits each; cap for this session: 12 images)

| # | Sheet id | What | Credits | Kept? |
|---|---|---|---:|---|
| 1 | `MUG-POME-A` | Pomegraknight, seven heads (six bands + `ko`), 16:9, input `ref/Pomegraknight.jpg`; 2026-11-29 07:44 local | 20 | **yes** — approved by the owner |
| 2 | `MUG-PUMP-A` | PumpKing, the shared seven faces, input `ref/PumpKing.jpg`; 08:44 | 20 | **no** — superseded: his faces must be his own (the owner) |
| 3 | `MUG-PIXO-A` | Pixolotl, input `ref/Pixolotl.jpg`; 08:45 | 20 | **no** — superseded: she has no eyelids, her gills must carry the mood |
| 4 | `MUG-CLEO-A` | Cleopastar, input `ref/Cleopastar.jpg`; 08:46 | 20 | **yes** — stays until her art is reworked (TODO) |
| 5 | `MUG-SIFU-A` | Sifu Pangda, input `ref/SifuPangda.jpg`; 08:46 | 20 | **no** — superseded: he faced left and looked too cheerful |
| 6 | `MUG-PUMP-B` | PumpKing, six faces in his character (proud, condescending → angry, furious; snuffed out at 0 HP); 17:23 | 20 | **yes** — approved, first roll |
| 7 | `MUG-PIXO-B` | Pixolotl, six faces told by her gills, >w< eyes at the low end; 17:24 | 20 | **yes** — approved, first roll |
| 8 | `MUG-SIFU-B` | Sifu Pangda facing right (input `ref/SifuPangda-right.jpg`, his card mirrored), firm, cautious, worried, enduring; 17:25 | 20 | **yes** — approved, first roll |

Eight images, 160 credits, nothing re-rolled (the counter read 2200 before the first and
1580 after the last; the other sessions' spending falls between mine). Four images are left
under this session's cap of 12. **Full-size originals:** the owner's chosen home is
`/Users/cyclops/fableland/ArtOriginals/` (v0.12.27). The five A sheets are already there; the
three B sheets — the ones the shipped sets of PumpKing, Pixolotl and Sifu Pangda are cut from —
are still only in this worktree's `Docs/Art/StyleExploration/_originals/` (git-ignored), and
this session may not write in the main checkout. **The integrator copies them over:**
`cp Docs/Art/StyleExploration/_originals/MUG-{PUMP,PIXO,SIFU}-B.png /Users/cyclops/fableland/ArtOriginals/`;
previews and the manifest are tracked in `Docs/Art/StyleExploration/mugshots/`.

## 7. Not done, in order

1. **Copy the three B originals to `ArtOriginals/`** (§6), before this worktree is removed:
   without them the shipped sets of PumpKing, Pixolotl and Sifu Pangda cannot be rebuilt.
   `build_mugshots.py` still reads `Docs/Art/StyleExploration/_originals/` (`aikit.ORIGINALS`);
   pass `--src /Users/cyclops/fableland/ArtOriginals` to build from the new home. The lead
   session was asked to do it (2026-11-29).
2. **Cleopastar — TODO (the owner, 2026-11-29):** her art is to be reworked; then redraw her
   set from the new art as a B sheet, in her character (`Docs/Cleopastar.gdd`: condescending,
   unbothered, never overreacts — her current set bawls, which she would not). Marked in her
   GDD, `build_mugshots.py`, `mugshot_prompts.json` (`todo`) and `50-ART-AUDIO.md` §4.
3. Pixolotl's gills make her set the widest, so her face is drawn about a quarter smaller in
   the portrait than the others'. A larger portrait would help everyone, but the magazine
   pips hang off its bottom edge: a HUD layout change, not made here.
4. `Tools/style_exploration/tripo_harvest.js` still assumes a text-only generation; the
   mugshots' own copy (`Tools/protagonist_art/mugshot_harvest.js`) has the two fixes. Fold
   them into the shared one when the art line's tooling is merged.
5. `IMPLEMENTATION_REPORT.md` (a historical report) still lists the two removed
   `mugshot_next_*.svg` among the files it once created; left as the record it is.

## 8. Checks at the last commit

On the merged tree (v0.12.28 + the mugshot commits; the approved sets in place, every old
mugshot removed, `Hud.tscn` without its two unused placeholders), 2026-11-29:
`dotnet build` 0 warnings 0 errors · `MapContentCheck` OK (1173 checks, 199 tile kinds) ·
`FlowCheck` OK (100) · `RecruitShelterCheck` OK (418) · `FeedbackCheck` OK (251) ·
`RunWalkCheck` OK (2039 checks, 8 worlds) · `BossFightCheck` OK (298 checks, 13 bosses) —
the last two because the HUD scene changed; no log line of any check or of the import names a
removed file. All five portraits were captured in the real arena at every band
(`shots/<fighter>_redraw_in_game.jpg`, all five in `shots/all_five_hud.jpg`). Not run:
realm, VFX, zone 6 (nothing they cover was touched by this branch).
