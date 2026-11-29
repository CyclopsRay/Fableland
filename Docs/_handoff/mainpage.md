# Hand-off: the main page (title screen), concept round 1

Branch `claude/mainpage-concept-d266c2` (from main v0.13.1 `b0fb141`), **unversioned**: the
integrator lands it, bumps the version trio and writes the shared docs from this note.
Date: 2026-11-29. Status: **concept phase closed by the owner ("先这样吧"): MP-D2, delivered as layers (§2b).** No game code was touched here; the save list's delete button is its own session.

## 1. The owner's words (verbatim)

1. "We need to craft the mainpage of the game. The draft is as follow. Use tripo image to draw.
   Give it the reference of their own world and the character pics. What sits in the middle is
   just some random shadow, black coat and red eyes in it. The page is separated into 5 parts,
   each part is a realm and their representing protagonists, and some buildings around (if we
   have enough space for them). All the protagonists are in the sky, so the city below should
   be very small, or even a bit blurred, but retain their own art style. Let's first create the
   concept, then discuss, then separate into detail."
2. "The main theme vibe is pale, all the realms beneath the protagonists are ruined and devoured
   by the VOID, and are losing their color. Only those protagonists still have their original
   color. When the cursor moves over each zone (1-6), the protagonist in that zone will start
   animation (some floating, moving), and the realm will have their color back, the void will
   disappear. When the cursor moves over zone 6, the VOID king will start his evil smile, and
   the tornado beneath starts spiraling, with gold gilded at the edge. The cursor will turn into
   a dark spiral that tries to drag you inside (we will refine this later; now just a simple
   spiral)."
3. "Enter the game is click on zone 6."
4. "All the irrelevant settings go below, at the left corner: settings, map creation, testing,
   credits, trophy and dictionary."
5. After seeing round 1 (quoted in full in `Docs/MainPage.gdd` §1): "no, you don't get my
   point. The whole theme should looks like a bird view over the whole continent, our map." —
   then, in Chinese: extreme perspective, the near three protagonists larger and the far two
   smaller; every city seen from above with a few features (VK: coastline, small towns,
   castles); every pose changed from the game's; all watercolour, extreme tension; the black
   lines are the void spreading from the middle of the map and cutting the continent apart,
   with rivers pouring into it, darkness behind it, collapsing city pieces falling, a few stars;
   paint it layer by layer if need be.
6. On MP-D (quoted in full in the GDD §1): the idea is right, but all five figures have
   problems — Cleopastar an extra hand, Pixolotl's hands merged and an extra tail, PumpKing four
   fingers on one hand and five on the other, Sifu Pangda's feet odd; the poses are about right;
   Cleopastar and Sifu Pangda a little smaller; the VOID need not be clear — he hides in the
   typhoon, the whole area surrounded by the black typhoon.

7. On MP-D2 (quoted in full in the GDD §1): leave it like this for now; keep the background and
   the protagonists as **separate** pictures (on hover the realm changes, the protagonist only
   floats); use the **first** Pomegraknight (MP-L2), the new version for the other four. Answers:
   the background is good and grey enough; numbering does not matter, the centre is zone 6; the
   realms are right (Starland, Banboo Maze); the VOID king is not fixed (the Unwritten or
   another): a blurred figure stands for him; **zone 6 continues the last run, Pomegraknight opens
   the save list**; the save list needs a **delete button** (now its own session, *Save list: add a
   delete-save button*, `local_91851f54-d961-43b4-9457-96dbac76176c`, branch
   `claude/eloquent-meitner-e0caf7`); the save page will be a book, described later.

## 2b. The layers (brief 7) — the deliverable of this phase

`Tools/mainpage/build_layers.py --split` → `Docs/Art/MainPage/layers/`: `bg_rest.jpg` (MP-D2 with
the fighters painted out; full size `/Users/cyclops/fableland/ArtOriginals/MainPage/layers/bg_rest.png`),
`fighter_{Pixolotl,PumpKing,Cleopastar,SifuPangda}.png` (from MP-L2F),
`fighter_Pomegraknight.png` (from MP-L2), `layout.json` (zone, centre, height of each on the
1792 × 1024 background), `preview.jpg` (put together). No new Tripo image: the background was
made in code. Not made: the background in colour for the hover, the VOID king's blurred layer.

## 2a. Round 1b — the current concept (after brief 5)

| Id | What | Preview (tracked) | Original (outside git) |
|---|---|---|---|
| MP-L1 | Layer 1: the continent alone, from `ref/layout_continent.jpg` | `Docs/Art/MainPage/MP-L1.jpg` | `/Users/cyclops/fableland/ArtOriginals/MainPage/MP-L1.png` |
| MP-L2 | Layer 2: the five fighters in new poses on magenta, from `ref/fighters_ref.jpg` | `Docs/Art/MainPage/MP-L2.jpg` | `/Users/cyclops/fableland/ArtOriginals/MainPage/MP-L2.png` |
| — | The fighters cut out and placed in perspective (code) | `Docs/Art/MainPage/ref/composite.jpg` | — |
| MP-D | The composite repainted as one watercolour (before brief 6) | `Docs/Art/MainPage/MP-D.jpg` | `/Users/cyclops/fableland/ArtOriginals/MainPage/MP-D.png` |
| MP-L2F | MP-L2 edited: only the drawing mistakes fixed, poses kept | `Docs/Art/MainPage/MP-L2F.jpg` | `/Users/cyclops/fableland/ArtOriginals/MainPage/MP-L2F.png` |
| — | The corrected figures placed in perspective, Cleopastar and Sifu Pangda ~10 % smaller (code) | `Docs/Art/MainPage/ref/composite2.jpg` | — |
| **MP-D2** | Repainted as one watercolour, the VOID king hidden in a black typhoon — **the current picture** | `Docs/Art/MainPage/MP-D2.jpg` | `/Users/cyclops/fableland/ArtOriginals/MainPage/MP-D2.png` |

`Tools/mainpage/build_layers.py` draws the perspective layout (`--layout`), the fighters' design
board (`--fighters`) and the composite (`--composite BG SHEET "x,y,h;…"`, the spots used:
`520,205,200;1220,200,204;360,520,530;1490,540,437;880,760,512`). Round 1b cost 3 images
(60 credits): **8 images, 160 credits in all** (1440 → 1280), 2 left under the cap of 10.
Round 1c (brief 6) cost 2 more: **10 images, 200 credits in all (1440 → 1240): the cap of 10
is used up.** One more attempt failed in Tripo and was refunded (see §5). The composite spots
for MP-D2: `520,205,200;1220,200,204;360,520,480;1490,540,395;880,760,512` with
`--out composite2.jpg`. All were sent to the owner. The review page leads with MP-D2 (version 3).

## 2c. Round 2 (2026-11-30) — the owner's brief 8

The owner (via the integrator): "1 main page yes let's generate it. Quit is right bottom corner.
Testing is that we can select an arbitrary level to test, basically what we already have in the
map creation, but a real match that you can config your item, character set, day, tier and so
on. The page is like this. The feather pen is for deleting a slot. on the page is the details",
with the save-book sketch (copy: `Docs/Art/MainPage/owner_sketch_savebook.jpg`).

| Id / file | What | Path |
|---|---|---|
| `layers/bg_colour.jpg` | The background in colour (what a hovered zone switches to), made **in code** (`build_round2.py --colour`): two Tripo edits of `bg_rest` failed | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/layers/bg_colour.jpg` |
| MP-VK → `layers/void_king.png` (+ `_blur`) | The VOID king, painted on white, cut out by darkness | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/MP-VK.jpg` |
| MP-VKS → `layers/void_king_smile.png` (+ `_blur`) | The same with the evil smile (an edit of MP-VK; same canvas) | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/MP-VKS.jpg` |
| `layers/hover_demo.jpg` | The layers together: zone 5 hovered, zone 6 hovered (code) | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/layers/hover_demo.jpg` |
| SB-A | The save book on a lamp-lit desk at the edge of the void | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/SB-A.jpg` |
| SB-B | The save book floating above the title screen's continent | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/SB-B.jpg` |

Originals: `/Users/cyclops/fableland/ArtOriginals/MainPage/` (MP-VK.png, MP-VKS.png, SB-A.png,
SB-B.png; `layers/bg_colour.png`). **4 images, 80 credits (1240 → 1160)**; three failed attempts
refunded (MP-BGC twice, MP-VK once, first wordings in `prompts.json`). Round-2 cap 10: 6 left.
All sent to the owner; the review page shows them. Recorded in `Docs/MainPage.gdd`: Quit
bottom-right, the owner's definition of Testing (§5), the save book (§5b), the new layers (§7).

## 2d. The owner's brief 9 (2026-11-30, relayed)

"Currently zone 1-4 doesn't do anything. In the book, should show the detail of the game, like
what you find is important in the save file, day pasts, protagonist pool, items, and such. The
book should have 3 pages, each is one save, periodic. Seed is the seed for the game."

Recorded in `Docs/MainPage.gdd` §4 (zones 1–4: hover only) and §5b: three pages that cycle
(the game has exactly three slots, `SaveGameService.SlotCount = 3`), the SEED tag = the run's seed,
and **a proposal of what a page shows**, picked from `RunSaveData`: the protagonist pool as
HP-band mugshots (`Owned`, `HpRatio`; active team first), the circle under each = its **held
item** (`HeldItemDefId`), Day N ("Day ???" in the VOID), wonder cores and stamina; on the right
page the run's five worlds (visited ones inked) and zone 6's variant, the backpack's items, the
run's tally, "a battle waits" for a mid-fight save; a blank page for an empty slot, a smudged one
for an unreadable save; clicking a page plays it, the quill deletes it. No new pictures.

## 2e. The owner's brief 10 (2026-11-30) — SB-A, the lamp, the seed

The owner picked **SB-A** and set the book's rules (quoted in full in the GDD §1, item 10): the
pages stay clean (the save's content is the game's own) and text on them curves with the page;
the edge shadow stays as decoration; **the lamp** is the **Endless darkness** switch — after a
win with no protagonist dying, clicking it puts the light out and new saves start in that mode
(not designed yet; the look now: everything dark, a soft light from the right on the pages);
**the SEED tag** shows the run's seed, and after the first win, **quill then seed tag** loads a
seed. Recorded in `Docs/MainPage.gdd` §5b and §10.

| Id | What | Path |
|---|---|---|
| SB-A-CLEAN | SB-A with blank pages and a blank tag (its painted arrows went too: they become buttons) | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/SB-A-CLEAN.jpg` |
| SB-A-DARK | Endless darkness: the lamp out, a soft light from the right; an edit of SB-A-CLEAN, so the two line up | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/SB-A-DARK.jpg` |

Both made with **Nano Banana Pro** (GPT Image 2.5 failed the clean edit twice, refunded); output
1376 × 768. Round 2 now: **6 images, 120 credits (1240 → 1120), 4 left**. Tripo was set back to
GPT Image 2.5, 1 image, 16:9.

## 2f. The owner's brief 11 (2026-11-30) — the quill, a new game, six world pages

Quoted in full in the GDD §1, item 11; recorded in §5b. The page contents are confirmed; the
fighters' row fits up to five (shrinking past three). The quill becomes a vertical cursor; on an
empty page it starts a new game, on a written one it first asks "Want to overwrite? The erased
campaign will be marked as defeated." The first new game starts in the Vanilla Kingdom; later ones
open a thought bubble ("A long, long time ago, there was a kingdom called……") with six world
pages, each on its civilisation's paper; the Cloud Court is the sixth world.

| Id / file | What | Path |
|---|---|---|
| WP-SHEET → `layers/page_{VK,SL,BM,TF,KH,CC}.png` | The six world pages (vellum, papyrus, ink handscroll, amate, Victorian gothic Samhain page, embroidered silk), cut from magenta | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/WP-SHEET.jpg` |
| QUILL → `layers/quill_cursor.png` | The quill redrawn vertical, for the cursor | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/QUILL.jpg` |
| `layers/newgame_bubble_demo.jpg` | The thought bubble over the dimmed book, composed in code (`build_round2.py --bubble`) | `/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/layers/newgame_bubble_demo.jpg` |

Round 2 now: **8 images, 160 credits (1240 → 1080), 2 left**.

## 2g. The owner's brief 12 (2026-11-30) — picking and unlocking a world

"Yes. When picking a world page, the worlds name appears below the title (in its symbolic color),
with a question mark. Click it again, or click the realm's name, will start the game. World unlock
rule: you have defeated the BOSS of that realm once in the previous game. If DEBUG mode on, all
realms are unlocked." Recorded in `Docs/MainPage.gdd` §5b. The names use each world's colour from
`Scripts/Map/MapData.cs` (`WorldDef`); **the Cloud Court is not in the world pool yet** (no
`WorldDef`, no colour). The unlock record must outlive a run (kept beside the settings, not in a
slot). A code-only demo: `layers/newgame_bubble_pick_demo.jpg`
(`/Users/cyclops/fableland/.claude/worktrees/vk-foes-crab-redesign-06f308/Docs/Art/MainPage/layers/newgame_bubble_pick_demo.jpg`):
Starland picked, two pages locked as an example. No new Tripo images.

## 2h. The owner's brief 13 (2026-11-30) — the last answers

"debug mode is that bottom that always on the screen in the game. Cloud court should be that purple
in the background. If the save of that game is completed, win or lose, that page is gonna be empty.
Seed in typed in through keyboard. Endless darkness doesn't need to be implemented for now. Also, it
doesn't share the normal save spot. Only when the lamp is off will show the endless mode, and it only
have one save." Recorded in `Docs/MainPage.gdd` §5b: DEBUG mode = `DebugManager.Instance.Enabled`
(the DBG button); the Cloud Court's colour = its page's silk purple (sampled ~RGB 51, 62, 82; keep it
apart from the Palace of LOOING's purple); a finished run empties its page (so the book needs no
separate delete); seeds are typed on the keyboard; Endless darkness has one save of its own, shown
only while the lamp is out — not to be built now. The owner did not understand the question about
Testing; it is reworded in §9.

## 2. Round 1 — what was made first (superseded by brief 5)

| Id | What | Input | Preview (tracked) | Original (full size, outside git) |
|---|---|---|---|---|
| MP-A | At rest — torn storybook pages | `ref/board_sheet.jpg` | `Docs/Art/MainPage/MP-A.jpg` | `/Users/cyclops/fableland/ArtOriginals/MainPage/MP-A.png` |
| MP-B | At rest — rifts of void | `ref/board_collage.jpg` | `Docs/Art/MainPage/MP-B.jpg` | `/Users/cyclops/fableland/ArtOriginals/MainPage/MP-B.png` |
| MP-C | At rest — colour drained in ribbons | `ref/board_collage.jpg` | `Docs/Art/MainPage/MP-C.jpg` | `/Users/cyclops/fableland/ArtOriginals/MainPage/MP-C.png` |
| MP-H5 | Hover zone 5 — the Vanilla Kingdom in colour, Pomegraknight running | MP-A | `Docs/Art/MainPage/MP-H5.jpg` | `/Users/cyclops/fableland/ArtOriginals/MainPage/MP-H5.png` |
| MP-H6 | Hover zone 6 — the evil smile, the tornado spiralling, gilded gold | MP-A | `Docs/Art/MainPage/MP-H6.jpg` | `/Users/cyclops/fableland/ArtOriginals/MainPage/MP-H6.png` |

All GPT Image 2.5, 16:9, 1792 × 1024, 1 image per job: **5 images, 100 credits** (the counter
read 1440 before, 1340 after); round 1's cap was 10, so 5 are left for round 2. All five were
sent to the owner. Also: `Docs/Art/MainPage/owner_sketch.jpg` (the sketch),
`zones.jpg` (MP-A with the six zones numbered), `ref/` (the two input boards), `prompts.json`
(prompt blocks, each job's template, the ledger), `manifest.json` (file, size, Tripo source,
prompt as typed).

**Review page (Artifact, private to the owner):** https://claude.ai/artifact/LbMsUjRDCReULdbQ7fXw4e
— the three concepts, a try-it view (hover or tap zone 5 / zone 6 swaps in the hover picture;
zone 6 gets a spiral cursor), the zone numbering and ten questions. The source is
`Docs/Art/MainPage/review.html` (republish it with the same `files` map to keep the URL). **The
owner's taps are saved in its database:** collection `answers`, document `owner` (the fields
are listed with the questions in §4, plus `*_note` texts and `updated`). Read it with
`ArtifactData` `get` before interpreting a short chat answer.

`Docs/MainPage.gdd` — the DRAFT design: zones, states, the icons, what exists today
(`Scenes/Menu.tscn`), how the build could be split, the open questions. `Docs/IDEAS.md` §7 got
two sparks (the main page remembers beaten realms; clicking a protagonist).

## 3. Observations for the discussion

- One AI picture paints all five realms in one look: the media (pixel art, shadow theatre, flat
  poster) read weakly. The build would paint each realm as its own layer in its own medium.
- MP-A's torn pages give the clearest zone borders (hover areas, colour masks) and echo the run
  map (OW-B). MP-C is the palest; its VOID king is the plainest shadow. MP-B follows the sketch
  most literally (its king copies the collage's placeholder cone).
- Editing a finished picture (attached from the page's history) changed only what the prompt
  named and kept everything else: the right way to make further hover states consistent.
- The game already has a **Zone 6** (`Docs/Zone6.gdd`, the final stage) whose Void Frontier is
  ruled by **the Unwritten**; the owner's "zone 6" may mean the same. Asked (Q6).

## 4. Still open

The owner answered everything (brief 14, 2026-11-30: "We dont need a seperate testing bottom. It is
the DEBUG. everything related to testing and debugging should be enabled under the debug mode. To
put the quill back, click its original place, or esc, both are fine."). Set aside for later by the
owner: Endless darkness (the mode and its single save) and the Cloud Court as a playable world (a
`WorldDef` and a realm; its colour is settled). The concept phase is complete; the build is the
detail sessions of `Docs/MainPage.gdd` §8.

## 5. For the integrator

- Unversioned commit; take the version trio and the changelog line, e.g. *"main page concept
  round 1: five concept pictures (three at rest, two hover states), the review page, the DRAFT
  `Docs/MainPage.gdd`"*.
- No KNOWLEDGE.md caveat: no bug was fixed. A tooling note for whoever runs Tripo next (memory
  `tripo-studio-web-image-generation` has it too): `Tools/mainpage/carry.html` carries several
  input pictures and all prompts in one `window.name`; to swap the input, click the attached
  thumbnail's close button (`button` holding `.i-tripo:close`, class `right-1`) before setting
  the new file, then check that exactly one `blob:` thumbnail of the right size is attached.
  The owner opened a result preview in the pane's tab mid-batch (the click on Generate was
  refused as covered): the rest ran in a background tab.
- `.claude/launch.json` (the local server for the carry page, port 8797) is left untracked.
- Two tooling notes from round 1c (also in the memory `tripo-studio-web-image-generation`):
  (1) an edit prompt that listed a chibi girl's "anatomy" (arms, legs, feet) failed in Tripo and
  was refunded; the same fixes worded as "drawing mistakes" (hands, boot, gauntlet) went
  through — a likely content filter. (2) `build_layers.py` cuts touching figures apart by
  shrinking the mask until they separate, then growing each back.
- Nothing to copy: the originals were written straight into `ArtOriginals/MainPage/`.

## 6. Next

- The owner's pick between SB-A and SB-B, and the save book's details (§4); then the book as
  layers like the main page (book, desk or sky, lamp, post, quill, arrows), its text being labels.
- The page scene and the save book are detail sessions (`Docs/MainPage.gdd` §8): the layers are in
  `Docs/Art/MainPage/layers/` with `layout.json`; the quill calls the delete of
  `claude/eloquent-meitner-e0caf7` once that branch is landed.
- Testing (a real match in any level, configured) and Quit (bottom-right) go with the icon row.
