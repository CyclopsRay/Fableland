# Hand-off — `mugshots`: a face per HP band for every protagonist

Session `mugshots`, branch `claude/protagonist-mugshots-32ce28`, cut from v0.12.22 (`127f3b0`).
Commits are unversioned: the integrator applies the version trio and moves the caveats below
into `KNOWLEDGE.md` and the changelog paragraph into `Migration.md`.

## 1. Where it stands

| Part | State |
|---|---|
| HUD swaps a fighter's face by HP band; fallbacks; the other places that show a mugshot | **done**, checked |
| The sheet cutter (`Tools/protagonist_art/build_mugshots.py`) and the capture tooling | **done** |
| Pomegraknight's set | **stand-in**: her original six Unity faces, cut onto the six bands — not the redraw |
| PumpKing, Pixolotl, Cleopastar, Sifu Pangda | **no set**: their one old face, tinted, as before |
| The redraw (GPT Image 2.5 in Tripo Studio) | **not started — blocked**: Tripo Studio is signed out in the app's browser pane (§5) |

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

## 5. Blocked on the owner: Tripo Studio is signed out

On 2026-11-28 (22:36 local) `https://studio.tripo3d.ai/workspace/generate-image` opened in the
desktop app's browser pane as a guest: "Sign in" in the header, a 401 on load, the guest
model list. The pane's profile still holds the owner's per-user settings, so this is a lapsed
session, not a new profile. No session can generate until the owner signs in there again
(their earlier sign-in was with Apple). Reported to the coordinating session at once. An
agent must not sign in for the owner.

## 6. Image ledger (GPT Image 2.5, 20 credits each; cap for this session: 12 images)

| # | Sheet id | What | Credits | Kept? |
|---|---|---|---:|---|
| — | — | nothing generated yet | 0 | — |

## 7. Not done, in order

1. **The redraw itself**, once Tripo is signed in: Pomegraknight first (sheet id `MUG-POME-A`),
   shown to the owner; on their yes the other four. The recipe is ready
   (`Tools/protagonist_art/mugshot_prompts.json`: the shared blocks; each fighter adds one
   `{who}` sentence and an input image).
2. **An open choice for the owner on the first sheet:** the `dead` face — bawling, as in the
   Unity set, or knocked out (spiral eyes). The recipe draws both on the first sheet (seven
   heads: the layout's seventh is the alternative) so the owner can pick from pictures.
3. **How an input image reaches the Tripo page** — found, not yet used end to end. The
   browser pane has no file-upload tool, and on 2026-11-28 it behaved like this:
   - a page-side `fetch` from the Tripo page to `http://127.0.0.1:<port>` fails
     (`net::ERR_BLOCKED_BY_CLIENT`: the pane blocks an outside page from reaching this Mac),
     so does an iframe; `window.open` returns null and navigates the *same* tab;
   - the pane opens `http://127.0.0.1:<port>` itself, but not `http://localhost:<port>` when
     the server listens on IPv4 only (it resolves to `::1`) — use `127.0.0.1`;
   - **`window.name` survives a same-tab navigation from `127.0.0.1` to
     `studio.tripo3d.ai`** (tested with a 61-character marker). So: open a local page in the
     tab, let it read the card and put it in `window.name` as a data URL, navigate the same
     tab to Tripo, then in the page turn `window.name` back into a `File` and give it to the
     page's `input[type=file]` (accepts png/webp/jpg, `multiple`) through a `DataTransfer`
     plus a bubbling `change` event. Untested: a whole image (about 300 KB as text), and
     whether Tripo's page then shows the thumbnail.
   - The local server: `.claude/launch.json` entry `mugshot-refs` (git-ignored) runs a
     30-line CORS file server from the session's scratchpad on port 8791; any static server
     on `127.0.0.1` does. The cards: `Tools/protagonist_art/reference_card.py` →
     `Docs/Art/StyleExploration/mugshots/ref/<Fighter>.jpg` (the fighter whole, and its head
     enlarged, from tracked in-game art).
4. `UI/Mugshot.png` of each fighter becomes unused the day its set lands; delete the four
   placeholders then, and decide with the owner whether Pomegraknight's old sheet stays in
   the repository (it is their art, and the stand-in is cut from it).
5. The portrait is 84 px inside a 112 px disc; a face would read better a little larger, but
   the magazine pips hang off the portrait's bottom edge, so that is a HUD layout change —
   not made here.

## 8. Checks at the last commit

`dotnet build` 0 warnings 0 errors · `FlowCheck` OK (100) · `RecruitShelterCheck` OK (418) ·
`FeedbackCheck` OK (251). Not run: content, boss, run, realm, VFX, zone 6 (nothing they cover
was touched).
