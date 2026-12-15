# Realm art homes

**One folder per realm.** Everything drawn for a realm's maps is filed in its own home: the concept the owner
picked, a concept for each of its areas, the components separated from those concepts, and the layer set of
its backdrop. Written by `Tools/style_exploration/realm_homes.py`; the facts are in `realms.json`.

| Realm | Home | Picked direction | Concept | Explored | Since the pick |
|---|---|---|---|---:|---:|
| **Vanilla Kingdom** — Beach — Pomegraknight's home (`VK`) | [`VanillaKingdom/`](VanillaKingdom/README.md) | **VK-B** — mid-century gouache picture book | [`VK-B.jpg`](VanillaKingdom/concept/VK-B.jpg) | 7 | 98 |
| **Starland** — Starfield (`SL`) | [`Starland/`](Starland/README.md) | **SL-A** — flat minimalist poster | [`SL-A.jpg`](Starland/concept/SL-A.jpg) | 3 | 0 |
| **Banboo Maze** — Wulin 武林 (`BM`) | [`BambooMaze/`](BambooMaze/README.md) | **BM-A** — freehand ink 写意 | [`BM-A.jpg`](BambooMaze/concept/BM-A.jpg) | 2 | 51 |
| **HollowCastle** — Dungeon (`HC`) | [`HollowCastle/`](HollowCastle/README.md) | **HC-C** — dark fairy-tale gouache | [`HC-C.jpg`](HollowCastle/concept/HC-C.jpg) | 7 | 0 |
| **TheDeserted** — Ghost Town (`TD`) | [`TheDeserted/`](TheDeserted/README.md) | **TD-C** — toy theatre | [`TD-C.jpg`](TheDeserted/concept/TD-C.jpg) | 7 | 0 |
| **Palace of LOOING** — Loong's Nest 龙宫 (`PL`) | [`PalaceOfLoong/`](PalaceOfLoong/README.md) | **PL-A** — gongbi, fine line and heavy colour 工笔重彩 | [`PL-A.jpg`](PalaceOfLoong/concept/PL-A.jpg) | 2 | 0 |
| **Kingdom of Horror** — Dark Wood (`KH`) | [`KingdomOfHorror/`](KingdomOfHorror/README.md) | **KH-C** — silhouette shadow theatre | [`KH-C.jpg`](KingdomOfHorror/concept/KH-C.jpg) | 6 | 90 |
| **The Forgotten** — Forgotten City (`TF`) | [`TheForgotten/`](TheForgotten/README.md) | **TF-B** — lush modern pixel art | [`TF-B.jpg`](TheForgotten/concept/TF-B.jpg) | 6 | 0 |
| **Cloud Court** — the Palace of LOOING's sky district (`CC`) | [`CloudCourt/`](CloudCourt/README.md) | **CC-B** — embroidered silk | [`CC-B.jpg`](CloudCourt/concept/CC-B.jpg) | 6 | 0 |
| **The overworld** — the run map (`OW`) | [`Overworld/`](Overworld/README.md) | **OW-B** — torn storybook pages | [`OW-B.jpg`](Overworld/concept/OW-B.jpg) | 6 | 0 |

## What a home holds

| Folder | Holds |
|---|---|
| `concept/` | the picked direction's picture, and one concept per area of the realm as they are made — what the owner reviews first |
| `explored/` | the directions that were tried and not picked (kept as a record) |
| `components/` | sheets of pieces separated from a concept by image-to-image, and their variants |
| `layers/` | the backdrop's layer set: one preview per parallax layer, far to near |
| `shots/` | captures from the real renderer |
| `manifest.json` | the ledger: every image generated for the realm since the pick — id, kind, model, day, the prompt as typed, the input image, credits, kept or not |

The method — concept → the owner's review → components → variants → layers — is
`Docs/Art/RealmRepaintPipeline.md`. Game assets themselves live under `Assets/Sprites/`; nothing in this
folder is loaded by the game (it sits under a `.gdignore`).

## Where the full-size files are

Previews (JPEG, at most 1600 px) are in git. The full-size PNGs — 1 to 8 MB each, half a gigabyte in all — are
not, and every kit is rebuilt from them. `Tools/art_originals.py` finds one by id, searching in this order:

1. `$FABLELAND_ART_ORIGINALS`, if the owner sets it;
2. `ArtOriginals/` in the main checkout (beside `.secrets/`; git-ignored, shared by every worktree);
3. `Docs/Art/StyleExploration/_originals/` of the checkout in use;
4. the same folder in any other worktree (read only).

```bash
/opt/homebrew/bin/python3 Tools/art_originals.py          # the folders, and how many files each holds
/opt/homebrew/bin/python3 Tools/art_originals.py VK-B     # where one image is
```

Not filed per realm: `Docs/Art/StyleExploration/zone6/` (zone 6's concept art, `Docs/Zone6.gdd`) and
`Docs/Art/StyleExploration/README.md`, `REVIEW.md`, `PICKS.md` (the exploration's brief, review and picks).
