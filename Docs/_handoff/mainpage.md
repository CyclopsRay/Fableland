# Hand-off: the main page (title screen), concept round 1

Branch `claude/mainpage-concept-d266c2` (from main v0.13.1 `b0fb141`), **unversioned**: the
integrator lands it, bumps the version trio and writes the shared docs from this note.
Date: 2026-11-29. Status: **waiting for the owner's review.** No game code was touched.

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

## 2. What was made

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
owner's taps are saved in its database:** collection `answers`, document `owner` (fields
`concept`, `numbering`, `cleo_realm`, `sifu_realm`, `pale`, `pome_view`, `void_king`,
`zone6_click`, `quit`, `testing_release`, `zones_click` and `*_note` texts). Read it with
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

## 4. The owner's open questions (also on the page)

1. Which concept — A, B, C — or a mix?
2. The zone numbering: 1 Pixolotl (top-left), 2 PumpKing (top-right), 3 Cleopastar (left),
   4 Sifu Pangda (right), 5 Pomegraknight (bottom), 6 the VOID king (centre)?
3. Cleopastar's realm: Starland or the Palace of LOOING (her GDD)? Sifu Pangda's: Banboo Maze
   (Wulin) or Gui Lin (his GDD; no world yet)?
4. How pale at rest?
5. Anything to move? (Pomegraknight drawn from behind.)
6. The VOID king: the Unwritten, Māra, or his own figure?
7. Clicking zone 6: open the save slots or continue the last save?
8. Where does Quit go (not among the six icons)?
9. What is "testing", and is it hidden from players like map creation?
10. Clicking zones 1–5: anything?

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
- Nothing to copy: the originals were written straight into `ArtOriginals/MainPage/`.

## 6. Next, after the owner's answers

- Round 2 (≤ 5 images left): the picked direction refined (paleness, the VOID king, realms in
  their media), and hover states for zones 1–4 by editing the picked picture.
- Then the detail sessions of `Docs/MainPage.gdd` §8: realm vignettes in their media (coloured
  + devoured), the VOID king and vortex, the protagonists' hover clips (Rika), the page scene
  replacing `Menu.tscn`'s look, the icon set.
