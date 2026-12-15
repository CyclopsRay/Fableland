# The art pipeline: Cutting and keying

Part of the `fableland-realm-art` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### Cut a house at one scale, mirror it in the cutter, trace its roofs from the paint (v0.22.15, 望月楼)

- **Symptom** — Three east-bank houses of 望月楼 stood the wrong way round, their white gables to the east, waiting
  to be flipped in the map. Every house was fitted to a typed width and height at two scales: the high gable stood at
  0.59 of its painted width. Their landings were typed by eye as flat runs at round heights, off the curved paint.
  **Rule** — Give `piece()` one measure (`h=` or `w=`) so a painting keeps its proportions. Turn a house with
  `mirror=True` in the cutter, so its picture, its lines and its provenance turn together; never `FlipX` it in a map.
  Trace a roof with `roof(obj, tag, x0, x1)`: it follows the edge where air meets paint, a sixteenth of a metre in. Tag
  a landing by what it is: `rooftop`, `ledge` for a white wall's flat cap, `balcony` for a gallery floor. Measure a
  gallery's floor beam, not its rail. `eave` is not a standing tag. **Why** — A stretched painting is forbidden
  (v0.22.6). A flip in the map leaves the editor's library showing the house the other way round. A roof's painted edge
  curves to its upturned tips; a flat line typed over it floats in one place and sinks in another.

### Draw the crag before laying out the climb (v0.22.15, 吟竹阁)

Evenly spaced horizontal turf bands made the mountain read as stairs. Extract the
crag and the open pavilion independently from the concept. Check the overlapping
posts and summit in the renderer, then follow the existing rock shoulders with
short sloped lines. Keeping platform measurements out of the art prompt preserves
the irregular washes and lets the editor move the two parts independently.

### A tall landmark needs one pivot and several textures (v0.22.15, Wulin)

A whole pine rendered in Godot but failed the registry's 2048 px limit. Split both axes
after measuring the whole sprite. Keep its original pivot in the base slice, express each
part's `at` relative to that point and supply `pivotPx` in its art sidecar. The importer
reads `pivotPx` before emitting the runtime `pivot`. Changing the origin after measuring
would move the landings away from the boughs.

### Fit a painted block by its top's length, at one scale — a caveat (v0.22.6, the `yard` agent of the `game-start` session: the Hollow Yard's 16 m dais)

- **`fableland-realm-art` (cutting): fit a painted block to its cells by its top's length, at one scale.** Symptom:
  asked for "a little more than four times as wide as tall", the long dais came 15.03 m long at 4 m tall where 16 was
  wanted; fitting both measures would have stretched it 6 %. Rule: the top's length is the collision's (the cells
  under it), so fit that, to the pixel; let the block be as tall as the painter made it and its foot lie under the
  floor's line (0.23 to 0.28 m here). Why: a model does not hit a ratio; a stretched painting is forbidden, a sunk
  plinth is a plinth.

### A leaning plant's body is read by its reach — a caveat (v0.22.4, the `vines` agent of the `game-start` session: the haunted briar, `khd_stages.py`)

- **A leaning stem has no column over its root.** Symptom (caught on the first measure): the briar's bare stem is
  0.13 of its height; at 3 m in a 1 m body the game would have widened it past its limit and drawn two briars for
  every one. Rule: for a plant whose stem leans, the cutter reads the body as what covers the stem with its thorns
  either side of the root (`khd_stages.py`, `column: "reach"`). Why: the game's body is centred on the root.


### A crest and a root cut out of the strip itself — three caveats (v0.21.2, the `dynamic-water` session: `vk_front.crest`, `root`)

- **A ribbon that lies on a strip is cut from that strip, column for column.** The crest (the top metre) and the
  root (2.5 m from a metre down) keep the strip's width and its phase, so they repeat with it and, on level
  ground, the crest lies on the strip's own top unseen. No new painting: a painted "grass edge" would be another
  hand and another period.
- **A ragged edge follows the picture, and never cuts a stone.** Symptom: a first crest kept "what is bright", and a
  boulder's lit top stayed in it, cut off straight below: laid over another stretch of the pile it was a floating
  cap. Rule: under its whole rows a crest keeps only sunlit GROWTH — more green than blue, and not much redder
  than green (a lit stone is orange-pink, a shaded one lilac) — with a slow wander along the strip, then a light
  blur of the alpha so the edge is tufts, not specks. A root's edges keep to the picture's lighter shapes.
- **What must be whole is set after the edge is made.** The crest's first third and the root's middle are written
  to full alpha last, and the first and last rows to none: the blur and the wander must not open a hairline on the
  ground's line or leave paint on a row that the game's ribbon maps to its own edge. ForegroundCheck counts both.

### End pieces and foot strips — three caveats (v0.21.1, the `dynamic-water` session: `vk_front.ends`)

- **A piece that joins a repeating strip is asked with its joining side straight, vertical and NAMED.** "Its RIGHT
  side is one straight vertical edge from top to bottom, as if the heap were cut there" on both pieces of the sheet:
  the game mirrors a piece for an east end, so two pieces with their straight sides on different sides would give
  one end facing the wrong way.
- **It is laid lapping into the strip, never butted against it** (0.7 m of an end lies inside the face): a butt
  joint shows as a ruled vertical line between two paintings of boulders; an overlap reads as one heap before
  another.
- **Scale a joining piece to the strip's tier, not to the space it fills.** An end stretched to a 6 m open height
  had boulders twice the size of the tier's beside it. A foot strip is 0.75 m: taller, it hides the tier's lowest
  stones; its top must be broken (plants), which `ForegroundCheck` holds.

### Cutting faces and figures — six caveats (v0.21.0, the `dynamic-water` session: `Tools/realm_art/vk_front.py`)

- **An in-place run keeps the concept's two little fighters.** Their shoes and shadows lie on the first rows under
  the walking line and came back as dark dashes along the top of the wall and of the meadow. Rule: after finding the
  line, paint the top half metre again from the nearest clean stretch wherever a pixel is far darker than its band
  (`clean_top`).
- **The walking line of an in-place run is the first row the kept thing FILLS**, not its first painted row: the
  fighters stand over it.
- **Split a free sheet; do not label it.** Symptom: the mooring posts came out as one post 13 m tall: the four
  largest pieces of the sheet were taken, and three posts are three pieces. Rule: a 2 x 2 sheet is cut at its
  emptiest band of rows and each row at its widest gap (`pieces_of`).
- **A strip with openings repeats between two like points.** The bridge's 36 m frame begins and ends inside an arch;
  repeated whole it joined two half arches of different heights. Rule: cut from the middle of the first whole pier
  to the middle of the last (`between_piers`): the seam lies in stone.
- **"Plain wall" cannot be found by its alpha**: the quay's steps and rings are as solid as its wall. The stretch
  used for the quay's stone is named in metres and only checked for posts hanging under it.
- **An older piece can carry a stray line of paint** (the harbour's dark rocks: a dash a metre over them, on the
  water). Keep a piece's tallest band of painted rows.

### Cutting a painted kit — ten caveats (v0.17.14, the `kh-kit` session, landed: the Kingdom of Horror's kit, `Tools/realm_art/kh_kit.py`)

- **A strict magenta key with a hole rule erases dark crimson.** Symptom: `vk_castle.magenta_strict` drops a pixel whose
  green is under 0.55 × min(red, blue) as "magenta between strokes"; the castle's banners (about 0.6, 0.1, 0.2) are
  exactly that. Rule: for a palette that owns crimson and violet, key by distance to #FF00FF alone, un-mix the edge, and
  print what the key kept (`kh_kit.key_strict`, `key_check`). Why: a hole test cannot tell dark crimson from magenta
  seen through a stroke.
- **The walking line from the fighters: a plain picture difference is fooled.** Symptom: comparing the concept with the
  Walk run (fighters painted out) found the feet 10–60 px too low: the run repaints the stone under the moss and the
  concept lights it with lava. Rule: find the boots — near-black rows inside the light moss band, from the moss's top
  down, ending at the first two empty rows (`walking_line`). Why: the moss is the one band where a fighter's dark boots
  stand out from both pictures.
- **The fighters' sink is not a ledge's.** Symptom: the ground shows a deep three-quarter top (feet 8–11 px into the
  moss), a ledge a thin one; cut at the fighters' depth, the ledges' platform bands fell under their moss (caps
  0.17–0.22, darker than the stone). Rule: a ledge's line sits at most 3 px into its moss.
- **Measure a floating ledge on its own moss, the ground on the lowest run.** Symptom: using one measure for both put the
  castle's ledge bands on the bridge. Rule: `moss_top` for ledges (the first moss from the top under a floating ledge),
  `ground_moss_top` for the ground (the moss of the lowest solid run), the district's ledge ranges bridged.
- **The moon finder took a ghost.** Symptom: the brightest green-ish pixels of a concept include the cyan ghosts. Rule:
  pale green (green over blue and red) and the largest blob.
- **A smoothly filled hole shows where the hole was.** Symptom: a blur fill of the lifted moon read as a blank patch in
  every district that hangs its moon elsewhere. Rule: refill with the plate's own clouds from beside it, shifted and
  matched to the ring round the hole.
- **A piece cut by a band leaves fragments and a seam.** Symptom: taking a ledge's walkable band out of the Walk run left
  thin strips above and below it as separate pieces, and in the engine a dark line where band and body met (both cut
  rows resampled half transparent). Rule: one piece per owner (ledge, bank) and the band 3 px deeper than the hole it
  leaves.
- **A broad colour test meant for sprigs recolours violet stone.** Symptom: hue 290–360 caught the castle masonry's
  purple courses (44 000 px of the wall block). Rule: the sprig test is for scenery, platforms and terrain bodies only,
  from hue 305; masonry takes the vines' own hot pink only.
- **A free sheet is not one scale.** Symptom: one scale per sheet made a gravestone as tall as a tree. Rule: fit each
  free piece to its in-place twin (the lantern pole to the Mire's own pole, 5.97 m; masonry by its stone courses) or to a
  stated size. Why: a free sheet paints each piece at whatever fills its cell.
- **A band's foot is a ruled line.** Symptom: far and middle bands end in a straight edge where the run stopped, and a
  near piece whose foot the concept hid ends flat in mid-air. Rule: fade a band's foot over 1 m and a flat-cut foot over
  0.6 m.

### Cutting a Tripo sheet into layer pieces: what the cutter had to learn (v0.13.2, vk-kit, art tools)
- **A sheet that is mostly picture cannot be keyed by its border colour.** The sea fills its
  sheet; cut it at its edge (its top line) instead.
- **A pink subject fools the chroma matte.** It read the evening clouds' own rose shading as
  background and left holes. Key pink subjects by distance to pure magenta and clamp their blue
  to their green (`vk_castle.magenta_strict`).
- **The row where the model blends its subject into the key prints as a magenta line** (the
  sea's top). Start the cut one or two rows under it.
- **Pieces that touch on an in-place sheet are split by where they are, not by
  connectivity.** A far range running into an islet is one blob.
- **Measure a thing on its own rows and columns.** A waterline taken as the median over
  columns that included the pier measured the pier's feet (596 instead of about 505). Leave out
  what another run painted there.

### A sprite sheet sliced in Unity arrives in Godot as one picture (v0.12.29, mugshots)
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

### Cutting an expression sheet: what the cutter had to learn (v0.12.29, mugshots, tooling)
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

### The model paints the key colour into the art as reflected light (v0.12.29, mugshots, art)
- **Symptom:** on `MUG-POME-A` the red hood of one head had a pink-purple patch on the side
  nearest the magenta background; `despill="edge"` leaves it, because it is inside the sticker.
- **Rule:** for a palette with no pink or purple, give the fighter `"pinks": False`:
  `unpink` pulls blue down to green where a colour leans from red toward magenta (r > b > g),
  by how far it leans. A blush or a tongue is below the threshold and stays.
- **Why:** `despill="all"` would grey the patch instead (it pulls red down too); the hood has
  to come back red.

### A face whose outline is part of its mood cannot be aligned by its outline (v0.12.29, mugshots, tooling)
- **Symptom:** Pixolotl's second sheet cut with her low, critical and dead faces 10 % larger
  and shifted: the aligner laid each head's silhouette over the reference's, and drooping
  gills make a different silhouette from raised ones.
- **Rule:** align such a fighter on paint that never moves on the head (`"anchor": "gold"`:
  her headband, jewel settings and collar trim), at the size it was drawn. The pile then shows
  the face sharp and only the gills changing.
- **Why:** the model keeps the head's size when asked; the outline is what the mood changes.

### The image model's "perfectly straight" top wanders by a pixel — code makes a walking line (v0.12.16, reference)
- A generated slab's top edge is level to within a pixel or two, column by column. Slide each
  column up to row 0 (`aikit.flatten_top`) before cutting it into an atlas; at half scale the
  shear is invisible, and the cap then sits exactly on the collider's top.
- Likewise a deck: `aikit.place(..., "deck")` puts the paint's first row on the canvas's top
  row, and `save_sprite(walk_top=…)` refuses one that starts lower (bible §2.2).

### Keying an AI sprite sheet off flat magenta: three traps (v0.11.4, overworld kits)
- **Symptom:** (1) a threshold key ate holes in purple and pink paint, or left the
  background opaque where it showed *through* a symbol (between a pavilion's columns, a
  gate's bars) because the model painted it a shade off the key; (2) grey stone and green
  leaves carried a pink cast — the model bounces light off its own background; (3) the
  ink-wash sheet's white mist came out with a pink halo once the matte was forced opaque.
- **Rule:** matte by *chroma difference* (`1 − (min(r, b) − g) / (min(Kr, Kb) − Kg)`: exact
  for achromatic paint); force opaque only what is more than ~3 px from pure key **and**
  not itself near the key colour; un-mix the key from every part-transparent pixel; despill
  everywhere for a palette with no pink or purple, in the edge band only for one that owns
  them; never force or erode a sheet whose paint dissolves into paper. All of it is per
  world, as data (`WORLDS` in `Tools/overworld_art/build_kits.py`).
- **Why:** one threshold cannot tell purple paint, magenta spill and magenta background
  apart; position (near the edge or not) and hue balance (r ≈ b) can. And always review on
  three grounds — dark, white, the world's own (`--sheet`): each hides a different fringe.

### AI terrain geometry must start from a coded guide, and imperfect sheets must fail closed (v0.6.16)
- **Symptom:** a text-only request for a 3x4 sand-hill sheet produced an image whose file
  dimensions divided into twelve squares, but whose painted layer changes ignored the row
  boundaries and whose broad surface dome made repeated Mid tiles form visible waves.
  `slice_hill_grid.py` would also merely warn and crop a genuinely wrong-ratio source, allowing
  malformed cells to enter the production atlas.
- **Rule:** generate `Tools/generate_hill_guide.py` first and use its output as the binding
  geometry reference; style images are finish-only references and never own proportions. Layer
  1 Mid is mechanically flat across both endpoints; only Left/Right slope toward their open
  outer edges and Peak domes. The slicer rejects any source that is not an exact 3:4 grid of
  square cells unless `--allow-imperfect` is explicitly used for disposable legacy inspection.
- **Why:** image models can paint a supplied structure convincingly but prose is not a reliable
  pixel grid. Keeping geometry deterministic in code prevents waves, shifted material bands,
  remainder-pixel cropping, and atlas seams while still allowing generated watercolor texture.
