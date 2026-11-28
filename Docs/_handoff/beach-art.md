# Hand-off — `beach-art` (the Vanilla Kingdom in look C, and the art pipeline for every realm)

Branch `claude/beach-look-c-art-pipeline-4aab17`, cut from v0.12.22 (`127f3b0`). Commits are
unversioned; the integrator applies the version trio, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md` and `CLAUDE.md` from this file.

## Where this session is (update at every commit)

| Step | State |
|---|---|
| 1. A home per realm | **done** — `Docs/Art/Realms/` |
| 2. Town and castle concepts for the owner's review | waiting: Tripo Studio is signed out in the browser pane (2026-11-28 22:40) |
| 3. The beach backdrop as parallax layers, from the picked concept | waiting on the same sign-in |
| 4. Ledges, remaining pieces, older maps' sky, run-map page, cleanup, band maps | **cleanup done** (the owner had already said yes to it); the rest needs the owner's yes to the look |
| 5. The method, written for all nine realms | not started |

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
