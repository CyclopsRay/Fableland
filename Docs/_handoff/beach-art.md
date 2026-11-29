# Hand-off — `beach-art` (the Vanilla Kingdom in look C, and the art pipeline for every realm)

Branch `claude/beach-look-c-art-pipeline-4aab17`, cut from v0.12.22 (`127f3b0`). **It contains
v0.12.24** (`49a9882`: the 64 px/m, 1 m grid of v0.12.23 and the Rika clips of v0.12.24), merged
from the art line on 2026-11-29. Commits are
unversioned; the integrator applies the version trio, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md` and `CLAUDE.md` from this file.

## Where this session is (update at every commit)

| Step | State |
|---|---|
| 1. A home per realm | **done** — `Docs/Art/Realms/` |
| 2. Town and castle concepts for the owner's review | **generated and sent 2026-11-29** — four pictures (`Docs/Art/Realms/VanillaKingdom/concept/VKC-VK-TOWN-A`, `-TOWN-B`, `-CITY-A`, `-CASTLE-A`), each painted from `VK-B` as the input picture; **waiting for the owner's review** — nothing is separated from them before it |
| 3. The beach backdrop as parallax layers, from the picked concept | prompts written (eight sheets) and the layer-set tooling committed, **not yet run on real pieces**; nothing generated. The art line is merged (v0.12.24), so maps, sidecars and registry lines may be written from here on |
| 4. Ledges, remaining pieces, older maps' sky, run-map page, cleanup, band maps | **cleanup done** (the owner had already said yes to it); the rest needs the owner's yes to the look |
| 5. The method, written for all nine realms | not started |

## What the owner decided inside this session (for `HANDOFF.md`)

The owner wrote to this session twice, both times about the Tripo sign-in; **no art decision has
been made here yet**.

- 2026-11-29: "Please open the app browser and I'll sign in again. Is there any ways to avoid the
  sign in?" and, after signing in, "signed in. Why it is keep logging out, and can we avoid signin
  everytime?" - answered from the pane's cookie record (see the sign-in caveat below).

Asked and **not yet answered**:

- Where the full-size originals are to live for good (563 MB, today only in the
  `sheik-shark-medical-city-1ade9e` worktree). Recommended: `/Users/cyclops/fableland/ArtOriginals/`
  (git-ignored, found by `Tools/art_originals.py` from every worktree). Nothing has been copied.
- The review of the four town and castle concepts.
- Told, no reply needed: `Assets/Arts/ArtStyleSelection.pdf` (25 Nov) shows "VK C" and "TD A";
  this session works from the picks confirmed on 28 Nov (VK-B, TD-C).

## The merge of the art line (2026-11-29)

`git merge claude/art-pilot-phase-1-8db562` at `49a9882` (v0.12.24): no conflict.
`TileRegistry.cs`, `RealmTiles.cs` and `TileManifestLoader.cs` merged by themselves with both
sides kept (`RealmTiles.Backdrop` takes metres and divides by `MapGrid.MetersPerCell`, the
registry line for `VanillaKingdomBackdropTileSet`, the self-test's art path).
`scale64.py incoming 127f3b0 c88840b` converted nothing (this branch had no map, sidecar or
scene); `scale64.py status` finds nothing on the old grid. Proof after the merge: import exit 0,
build 0 warnings 0 errors, content 1173, realm 36, flow 88, boss 298, run 2039, all exit 0.

What the new grid changed in this branch's own tools: only names and words.
`Tools/realm_art/backdrop.py` counts 2 m modules (`M_PER_MODULE`, was `M_PER_CELL`) and hands
them to `common.write_manifest`, which writes 1 m cells; the registry line it generates takes
metres. `Tools/realm_maps/backdrops.py` composes on `mapkit`'s 2 m plan (a place is rounded to a
quarter plan cell, half a metre; drift is in the plan's pixels) and `mapkit.finish` writes the
1 m grid. A piece's size stays a whole EVEN number of metres. Neither tool has run on real
pieces yet. `Docs/Art/Realms/stage_backdrop.gd` still types `CELL := 64.0` (a cell is 64 px on
both grids) and has not been run since the merge: retake the "before" captures with it before
comparing.

### `HANDOFF.md` §0 - corrected lines (the art line still points at the old folder)

Replace the bullet that begins "**Concept art is not yet filed per realm on this branch**" with:

> - **Concept art is filed per realm:** `Docs/Art/Realms/<Realm>/`, index
>   `Docs/Art/Realms/README.md` (pages written by `Tools/style_exploration/realm_homes.py` from
>   `realms.json`; do not edit them by hand). `concept/` holds the picked direction and a concept
>   per area (the Vanilla Kingdom: `VK-B`, and `VKC-VK-TOWN-A`, `-TOWN-B`, `-CITY-A`, `-CASTLE-A`
>   awaiting the owner's review), `explored/` the directions not picked; `components/`, `layers/`,
>   `shots/` and a `manifest.json` ledger come as a realm is built. `Docs/Art/StyleExploration/img/`
>   is gone; `PICKS.md`, `REVIEW.md`, `vkb/`, `kit/`, `zone6/` and `ref/` stay where they were.
>   The full-size originals are git-ignored and exist only on disk: `Tools/art_originals.py <ID>`
>   finds one from any worktree (`$FABLELAND_ART_ORIGINALS`, then `ArtOriginals/` of the main
>   checkout, then this checkout's `Docs/Art/StyleExploration/_originals/`, then any sibling
>   worktree's). Most are still in
>   `.claude/worktrees/sheik-shark-medical-city-1ade9e/Docs/Art/StyleExploration/_originals/`;
>   the four concepts of 2026-11-29 are in
>   `.claude/worktrees/beach-look-c-art-pipeline-4aab17/Docs/Art/StyleExploration/_originals/`.
>   **Neither folder survives its worktree being removed** - the owner has been asked where they
>   are to live for good and has not answered.

In the bullet "**Not in git, only on disk:**" further down, add after the path: "(found from any
worktree by `Tools/art_originals.py`)". In "Read first for art", add `Docs/Art/Realms/README.md`.

## Changelog paragraphs (for `Migration.md` §0)

**A home per realm.** Every realm's map art now has one folder, `Docs/Art/Realms/<Realm>/`
(ten homes: the nine realms and the overworld): `concept/` (the picked direction's picture,
then a concept per area), `explored/` (the directions not picked), `components/`, `layers/`,
`shots/`, a `manifest.json` ledger of everything generated since the pick, and a `README.md`
written by `Tools/style_exploration/realm_homes.py` from `Docs/Art/Realms/realms.json`. The 78
previews of the style exploration moved there from `Docs/Art/StyleExploration/img/` (that
folder is gone; the exploration's `manifest.json` gained a `path` per image and the gallery
builder links to it). `fetch_tripo_images.py --realm VK` files a new image in its realm's home
by the recipe's `kind`. Full-size files stay out of git; `Tools/art_originals.py` finds one by
id in `$FABLELAND_ART_ORIGINALS`, `ArtOriginals/` of the main checkout, this checkout's
`_originals/`, or another worktree's, and `aikit.ORIGINALS` / `build_kits.DEFAULT_SRC` are that
search, so every kit tool rebuilds from any worktree.

**The watercolour ground is gone.** `Assets/Sprites/Tiles/VanillaKingdom/Ground/` lost
`terrain_beach_atlas.png`, `terrain_beach_source.png`, `terrain_sand_hill_atlas.png`, the three
`terrain_sand_hill_combined*` sheets, the seam preview, `Guides/` and `SandHillSource/` (23
files, 26 MB; the folder is 392 KB now). Nothing loaded them: the registry and both sidecars
name only the `ground_*_seamless` files, no map, scene or tool reads them. The one string that
named `terrain_beach_atlas.png` — `TileManifestLoader.SelfTest`'s round-trip fixture, never
loaded as a file — now names the sand strip atlas. `BeachTileSet.md` and `MapCreation.gdd` mark
the 13-tile sand hill as historical.

**A capture script for backdrops.** `Docs/Art/Realms/stage_backdrop.gd` runs the real Arena on
a map with Pomegraknight for scale and saves the opening screen and the fighter set down at
several stops across the map, so parallax can be compared before and after.

**The backdrop as a layer set — tooling, no art yet.** `Tools/realm_art/backdrop.py` takes a
realm's cut-out features with sizes and places in metres and writes one Decoration tile per
piece under `Assets/Sprites/Tiles/<Realm>/Backdrop/` (PNG + sidecar with `sizeMeters`), the
layer set `backdrop.json`, the generated registry file
`Scripts/MapCreation/Data/TileSets/<Realm>BackdropTileSet.cs` (`RealmTiles.Backdrop`, sizes in
metres, divided by `MapGrid.MetersPerCell`) and previews under `Docs/Art/Realms/<Realm>/layers/`.
`Tools/realm_maps/backdrops.py` lays that set behind a map (`lay(m, realm)`; `front=True` for
the near layers). `aikit.key_glow` keys a piece of light off black by its brightness. The
engine did not change: a layer of the set is a map layer, a piece is a placed tile
(`MapParallaxLayer` already had parallax, loop, auto-scroll, opacity). `VanillaKingdomBackdropTileSet.cs`
is committed empty so the project builds; the first real export fills it.

## Caveats (for `KNOWLEDGE.md`, symptom → rule → why)

### Full-size generated images lived in one worktree — a kit could be rebuilt from nowhere else (v0.12.23?, art tooling; designed around)
- **Symptom:** `beach.py`, `build_foes.py` and `build_kits.py` read
  `Docs/Art/StyleExploration/_originals/` of *their own* checkout. The folder is git-ignored,
  so every new worktree had none and each tool "skipped: no originals" — the only full copy
  was in the worktree of the session that generated them, to be lost with it.
- **Rule:** an original is found by id, not by folder: `Tools/art_originals.py` (`find`,
  `home`, `search_folder`). Tools take `art_originals.search_folder()` as their default
  `--src`; `src / "<id>.png"` then resolves wherever the file is. New files are written to the
  durable folder when one exists (`$FABLELAND_ART_ORIGINALS`, or `ArtOriginals/` in the main
  checkout — found through git's common directory like `.secrets/`).
- **Why:** half a gigabyte cannot go in git, and a worktree is temporary by design.

### The built-in browser pane cannot reach a local server from a remote page (v0.12.23?, tooling; reference)
- A page on `https://studio.tripo3d.ai` cannot `fetch` or load an `<img>` from
  `http://127.0.0.1:<port>` — the pane answers `net::ERR_BLOCKED_BY_CLIENT`. A local picture
  cannot be handed to a web page that way.

## What other files need (the integrator's edits)

- `HANDOFF.md` §0, "Concept art is not yet filed per realm…": replace with — concept art is
  filed per realm in `Docs/Art/Realms/<Realm>/` (index `Docs/Art/Realms/README.md`); full-size
  files are found by `Tools/art_originals.py`.
- `HANDOFF.md` §1 "Not in git, only on disk", `Migration.md` and `KNOWLEDGE.md` mention
  `Docs/Art/StyleExploration/img/` and `_originals/`: the previews' new place is above;
  `_originals/` is still where the first files are until the owner chooses a durable folder.
- `CLAUDE.md` "Read first": add `Docs/Art/Realms/README.md` — one art home per realm.
- `Docs/Art/StyleExploration/vkb/` (the pilot's record) was left in place because the
  `vk-foes` session may still write to it. Once every branch has landed it can move to
  `Docs/Art/Realms/VanillaKingdom/` (`git mv`, then fix `realms.json`'s `elsewhere`).
- `Tools/foe_art/build_foes.py` needs no change: it reads `A.ORIGINALS / "<id>.png"`, which
  now searches every originals folder.

## Where the layer set stands — read before continuing step 3

Decided, written into `backdrop.py`'s header, not yet proven in the renderer:

- **The chain:** the picked concept `VK-B` → `VKC-VK-PLATE` (the background on its own) → from
  the plate: `VKC-VK-SKY`, `-SEA`, `-SUN`, `-CLOUDS`, `-FAR`, `-COVE`; from the concept:
  `VKC-VK-NEAR` (the foliage is only in the concept). Each is one image-to-image job with the
  named `input` attached. Twelve sheets with the four concepts: 240 credits.
- **Keys:** cut-outs on flat magenta with `despill="edge"` (the realm owns pinks and mauve;
  `despill="all"` would grey them); the sun and its reflection on flat black, `aikit.key_glow`.
- **Layers, far to near (planned parallax X):** sky plate 0.02 (loops) · sun and glow 0.03 ·
  cloud banks 0.04–0.07 (loop, slow drift) · far headland / range / islet 0.08 · sea in three
  strips 0.05 / 0.12 / 0.25 (loop; the far strip's top edge *is* the horizon and covers the
  far land's foot) · the sun's reflection, on a layer with the sun's own parallax, over the
  sea · boats 0.14 · cove and sea stacks 0.30 · battlefield 1 · near leaves 1.25 (closeview).
- **One vertical parallax (0.04) for every backdrop layer**, so the horizon holds at any
  camera height; layers overlap instead of abutting; plates that fill the screen loop and are
  made seamless with `aikit.wrap`; the sky plate carries no local glow (the sun's is a piece).
- **Sizes are whole even metres**, so they fit the 2 m grid of this branch and the 1 m grid of
  `scale-64`. The view stays 36 × 20.25 m after `scale-64` (its `Units.ViewZoom`), which is
  what `backdrops.py` assumes (`VIEW_W` cells show 36 m).
- **Still to write:** `Tools/realm_art/vk_backdrop.py` (the beach's recipe: which box of which
  sheet is which piece) — it needs the sheets; the hook in `build_band_maps.py`
  (`sky_beach` → `backdrops.lay`, and `lay(..., front=True)` before each `m.finish()`).
- **Before/after:** the "before" captures were taken with `stage_backdrop.gd` and are in the
  session's scratch folder only; retake them from v0.12.22 art when the "after" exists.
- **Attaching an input picture in Tripo Studio** is untried: the page has an
  `input[type=file]` (png, webp, jpg). A picture that is already a Tripo generation (the
  concept, the plate) should be reachable from the page's own history; a local file cannot be
  served to the page from 127.0.0.1.

## Not done / open

- `Tools/generate_hill_guide.py`, `slice_hill_grid.py`, `compose_hill_atlas.py` are the deleted
  watercolour ground's tools. Nothing uses the 13-tile `layered_hill` sheet any more; they
  were left in place (they recreate their folders if run). Delete them, with `KindSheet`, if
  the 13-tile hill is never coming back — a code decision, not this session's.
- `KNOWLEDGE.md` (line ~2293, "terrain_beach_atlas.png backs ground.sand…") describes the
  deleted atlas; it is history and can stay, or gain "(deleted 2026-11-28)".

- **The full-size files have no durable home yet.** 121 PNGs, 563 MB, are still only in
  `.claude/worktrees/sheik-shark-medical-city-1ade9e/Docs/Art/StyleExploration/_originals/`
  (and five in `agent-a55a787814459bcfb/…`). The owner is asked where to copy them. Until
  then: do not remove those worktrees.

## Image ledger (Tripo Studio, GPT Image 2.5, 20 credits each)

None yet.

## 2026-11-29 04:45 local (UTC+4) - stopped by the usage limit, mid step 2

**Tripo is signed in again** (the owner, about 04:33 local, from this session's pane; the pane's
profile is shared by every desktop session). Counter 2350 before, 2270 after.

**Image ledger** (GPT Image 2.5, 16:9, 1 image, 20 credits each, input picture `VK-B` attached):

| id | submitted (local) | credits | state | kept |
|---|---|---|---|---|
| VKC-VK-TOWN-A | 2026-11-29 04:41 | 20 | fetched, sent to the owner | awaiting the review |
| VKC-VK-TOWN-B | 2026-11-29 04:42 | 20 | fetched, sent to the owner | awaiting the review |
| VKC-VK-CITY-A | 2026-11-29 04:42 | 20 | fetched, sent to the owner | awaiting the review |
| VKC-VK-CASTLE-A | 2026-11-29 04:42 | 20 | fetched, sent to the owner | awaiting the review |

Session total: 4 images, 80 credits (limit before asking: 30 images, 600 credits).

**Next, in order (written before the fetch; (1) and the sending in (2) are done):** (1) harvest and fetch the four (`fetch_tripo_images.py --want ... --recipe
Tools/realm_art/vk_lookc_prompts.json` prints the page script; then `... <transcript.jsonl>
--only-missing --realm VK --recipe ...`); (2) send each to the owner with SendUserFile and wait
for the review before separating anything from them; (3) step 3, which needs no review of these
(it works from `VK-B`): `VKC-VK-PLATE`, then the seven layer sheets, `Tools/realm_art/vk_backdrop.py`,
the band-map hooks, before/after captures (the "before" set exists only in scratch and was not sent).

**Caveat - attaching an input picture on the Tripo page** (symptom -> rule -> why).
Symptom: the history list showed 9 entries and scrolling to its bottom loaded nothing, so the old
concept could not be found; and there is no way to hand the page a local file. Rule: load history
by scrolling the list AWAY from the bottom and back (scrollTop = scrollHeight - clientHeight - 900,
wait, then scrollTop = scrollHeight, wait 2 s; 16 more entries per round, 9 rounds reached
25 Nov); find the picture by its path (`img[src*="<uuid>"]`, the uuid is in the manifest's
`source`); `fetch(img.src, {mode:'cors', credentials:'omit'})` returns the full-size picture
(1792x1024 webp, 2.4 MB); make a `File`, put it in a `DataTransfer`, assign it to the one
`input[type=file]` and dispatch `input` and `change`. The thumbnail (a `blob:` image under the
prompt box) then stays attached for every later submission until the page reloads. Why: the list
loads on a sentinel entering view, so it must leave view first; history pictures are served with
CORS, local files are not reachable (`127.0.0.1` is blocked).

**Caveat - typing a long prompt into the page.** Set the textarea through the native value setter
and dispatch `input`; build the prompt in the page from the shared blocks and compare length and a
checksum with the recipe (all four matched). Clicks by coordinate use the screenshot frame, which
is 800 px wide whatever the page's width (page 1363 px -> factor 0.587; Generate at page
(191,1078) is clicked at (112,633)). Before each click check: cost line 20, one attachment,
"1" and "16:9" on, model GPT Image 2.5.

**Caveat - the harvest missed every picture made from an input picture** (fixed in
`Tools/style_exploration/tripo_harvest.js`). Symptom: the four concepts were on the page, finished,
and the harvest reported all four as not found. Rule: find an entry by the button whose text starts
with the prompt's first words, not by the entry's first button, and take only pictures whose path
starts with `/generate-image/`. Why: an entry made with an input picture puts that picture's
thumbnail first (a button with no text, an image under `/tripo-studio/.../input.webp`), so the
prompt is the second button and the entry holds two pictures.

**Caveat - the Tripo sign-in** (symptom -> rule -> why). Symptom: the pane was found signed out on
2026-11-28 22:40 local although the owner had signed in on the 25th, and a later "Signed in" from
the owner did not show in the pane. Rule: the pane's sign-in is the cookie `ory_kratos_session` on
`.tripo3d.ai`; read its dates (never its value) from
`~/Library/Application Support/Claude/Partitions/launch-preview-cowork-shared/Cookies`
(`sqlite3`, `mode=ro&immutable=1`). The one set on 2026-11-29 00:34 UTC is persistent and runs to
2026-12-29, so the browser does not drop it and it does not lapse in days. Why the earlier one
ended is not proven: it ended between 16:26 (a "Generate Multi-Views" entry, not made by a session
of this group as far as this session knows) and 22:40 local on the 28th, which points at Tripo
ending it when the account was signed in or used somewhere else. Ask the owner to use Tripo in the
pane only while sessions work, and when it drops again, note what was done elsewhere just before.
The pane's profile is shared by every desktop session; the pane itself closes when a turn ends, so
anything kept in a page (an attached input picture) has to be set up again.
