# The art pipeline: Art rules for realms and maps

Part of the `fableland-realm-art` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### A plant's floor is as wide as its roots — a caveat (v0.22.6, the `yard` agent of the `game-start` session; the haunted tree on the Hollow Yard)

- **`fableland-realm-art` (art rules): a plant's picture is wider than its body, so its floor must be as wide as its
  roots.** Symptom: the haunted tree "is not on the ground": its trunk is 2 m and stood on a mound 2 m wide, its
  painted roots are 5.9 m wide at the root line. Rule: read the spread from the still as the game draws it
  (`tree_stages.json`: root, `body_share`, `column_share`; slimmed across to the trunk) and lay something as wide
  under it: a painted bed, a painted step. KhMapsCheck measures it on a map marked `Rooted`. Why: a body's box says
  nothing of where its picture ends.

### The Hollow Yard to the owner's sketch — six caveats (v0.17.27, the `kh-art` session: plants as platforms, the mechanism dragon)

> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-map-editor-objects`, `fableland-maps`.

- **Pieces that pin together are painted on one sheet and cut at one scale.** The dragon's body and its tail came
  from one picture, each with the same toothed hub, so the two hubs are one size at the body's scale and the same
  paint; the tail is fitted with the body's scale factor, not to a size of its own (`kh_objects.mechanism_dragon`).
  Two sheets would have given two paints and two sizes.

### A landmark is painted whole, not assembled — one caveat (v0.17.26, the `kh-art` session: the dragon's viaduct)

- **Modules make a wall; they do not make a building.** Symptom: the owner on the Hollow Yard: "你自己看庭院的这些柱子和
  顶上，完全没有构成一个有机整体，就像是直接把积木铺起来而已": the dragon's wall was two copies of one bridge section on six
  copies of one column piece, each with its own mossy cap, so every joint showed. Rule: a structure that is a subject,
  or is bigger than one piece of the kit, is painted as ONE sheet (the piers, the arches and the walk of a viaduct
  together) and cut as one object, picture but for its tops; repeating modules are only for runs of plain wall. Why: a
  model paints courses that carry through a whole building; no placement of modules does. It is the Vanilla Kingdom's
  own way (its windmill, its lighthouse), skipped here to save a sheet ($0.06).

### The Kingdom of Horror's object kit — four caveats (v0.17.22, the `kh-art` session: 105 kinds, the first map edited again)

> Part of a mixed section: the rest of its caveats are in `fableland-map-editor-objects`, `fableland-maps`.

- **The Vanilla Kingdom's magenta key leaves holes in this realm's stone.** Symptom: the wall block and the low gate cut
  from `KHC-KH-CASTLE-PIECES` (painted on magenta) came out with ragged holes and a pink cast; on the cutter's pink
  contact sheet they only looked pale, and showed on a dark ground. Rule: a Kingdom of Horror sheet on magenta takes the
  first kit's strict key (`kh_kit.keyed`: distance to pure #FF00FF alone, the rim un-mixed), never
  `vk_castle.magenta_strict`; paint new sheets with `--background transparent` and no key is needed; check a cut on a
  dark ground as well as a light one. Why: violet stone and crimson cloth sit near magenta in hue, and a hue or hole
  test eats them.

### The haunted plants' painted look — six caveats (v0.17.20, the `kh-art` session: three growth stages, Rika's growth between them, both in the game)

> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-map-editor-objects`.

- **Rika overshoots a growth.** Symptom: asked for a sprout that "only ever gets taller… never shrinks back" between a
  start and an end picture, the clip grew to twice the end picture's height and sank back into it over its last six
  frames. Rule: read a growth clip by height: keep the frames no taller than the end picture, in order, and leave out
  the overshoot (`Tools/realm_art/khd_growth.py`, `growing`); the game then finds a frame by the height of the body
  (`ObstacleArt.FrameFor`), never by time. Why: Rika pins the first and the last frame and is free between them.
- **A clip's last frame can be a ghost.** Symptom: the end picture laid half-clear over the frame before it. Rule: look
  at the last frame of every pinned clip; cut the clip one short (`clip.frames`) and rest on the painted still.
- **Rika repaints what it is sent.** Symptom: frames hotter, lighter and flatter than the stage pictures they start
  from, and a pale outermost pixel where paint met the key. Rule: grade every frame to the stills (mean and spread per
  channel, at its place between the two stage pictures), hold green to the weaker of red and blue for a magenta and
  plum subject, and give a rim pixel the colour of the paint just inside it. Key such a subject on green, its opposite.

### Dressing a greybox with a painted kit — four caveats (v0.17.16, the `kh-kit` session's Part 2, landed: the Kingdom of Horror's five maps)

- **A layer inserted before the battlefield re-deals its Vine Zones.** Symptom: after dressing, a seed deals other vines
  than it did on the greybox (KhMapsCheck 3179 → 3178 checks: one seed deals one vine fewer). Rule: prove reach after
  dressing, never before only. Why: `RuleResolver` seeds each zone's stream with its layer's index
  (`zone:{LayerIndex}:…`), and dressing puts the sky, far and middle before the battlefield; the index is the layer's
  place in the list, not its identity.
- **A set laid on a map whose floor is not its concept's floor rides high or low.** Symptom: on The Hollow Yard (a 4 m
  drop under the floor, the concept's 6 m) the castle's foreground battlement hid the bridge. Rule: `kh_dress.sets`
  moves a set so its walking line meets the map's floor — all but the sky, which is the screen's. Why: a set's walking
  line is `walkMeters` under its start screen's top.
- **A plate's stretched margin shows when a tall map's camera climbs.** Symptom: the sky plate's top 3 m were its top
  row stretched; moved or climbed, they read as streaks. Rule: reflect the plate's own clouds into its margins.
- **Dressing a one-way needs a picture without a collider.** Symptom it would have had: a Platform tile laid over a
  greybox one-way adds a second collider. Rule: the kit exports a Decoration twin of every platform
  (`deco.<code>_<name>` for `platform.<code>_<name>`), and a dressing lays the twin.

### Pomegraknight's v0.15 pass — six caveats (v0.15.2, the `pomo` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-animation`, `fableland-feedback-vfx-audio`, `fableland-headless-checks`.

- **A Rika take made in the web app has no call record.** Give the job a `raw_stem` and write the
  record by hand (`_rika/tornado_owner.json`); several clips can then be cut from one take. On the
  web app's dark teal (#003D3E) turn `key_excess` off (its family test needs a key with a channel
  ≥ 128) and key by tolerance 90, global 40, fringe 2; global 40 eats her darkest hair in frames
  21–23 (unused) — check a face before using a frame.

### The map editor's Objects mode, the collider studio and moving parts — ten caveats (v0.14.3, the `map-objects` session's phases 2–5, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-hud-ui`, `fableland-map-editor-objects`.

- **Pillow's `ImageDraw` on an RGBA image writes the colour, it does not blend:** draw translucent
  overlays on a layer of their own and `alpha_composite` it.

### What repeats down a wall must be nearly blank — the beach's first rock read as wallpaper (v0.12.16, VK-B ground; caught in the first in-engine shot)
- **Symptom:** the gouache ground's deep body was painted as a field of flat facets, tiling in
  x and y. On the contact sheet it was handsome. In the game the band maps' walls are two
  cells wide and nineteen rows high, and a strip atlas draws the *same* cell for every deep
  row of a column (`HillAutotile`: layers 2–3 have one row each) — the wall was a strip of
  wallpaper, and the floor under the fight was thirty per cent of the screen in a busy dark
  pattern.
- **Rule:** in a strip atlas the interest lives in layer 1 (the cap, the rim, the course of
  stone). The body under it is one flat colour with a few long streaks (`aikit.streaked`),
  and the slab is laid over it and ends inside its own cell (`aikit.slab_atlas`). Judge a
  ground on a tall wall in `MapScreenshot`, never on its sheet.
- **Why:** "the body pattern repeats every cell vertically" (bible §2.3) is what makes any
  stacking seamless — and it means whatever the body carries is seen once per row.

### A realm's "mass" ground stands on its floor ground — an underside that is ragged shows the sky under every wall (v0.12.16, VK-B ground; designed around)
- **Rule:** the autotile classifier asks only "is the cell below the same group?"
  (`AutotileProbe.SameGroup`), so grass standing on sand is a layer-4 cell exactly like grass
  hanging in the air. Every band map builds its walls, terraces and towers that way. A layer
  4 with a transparent, ragged bottom would put pinholes of sky along the foot of each one;
  the beach's layer 4 is therefore the body shaded to a **closed** bottom edge. A floating
  island that wants a ragged underside is a platform prop, not ground.

### A sun with a ring round it is a target on whatever stands in front — far pieces are judged behind a platform (v0.12.16, VK-B sky; caught in the engine)
- **Symptom:** the generated sun was a cream disc inside a thin ring, as asked. The band maps
  pin it low over the horizon, and on the opening screen the sun lounger hung in front of it:
  the ring read as a reticle on the platform. The sea's glints, fine on the sheet, were busy
  right behind the fighter.
- **Rule:** a piece on a near-zero-parallax layer is part of the picture frame for the whole
  fight (bible §8): keep it one plain shape (`aikit.main_only` cut the ring away), keep it
  clear of where ledges are at the spawn, and keep the band a fighter stands against flat.
  Look at the opening screen with the fighter in it before accepting a far piece.

### A sprite with a baked shadow cannot be mirrored or freely rotated (v0.11.4, overworld furniture)
- **Rule:** everything in the pages view is lit from the upper left because the kits'
  symbols are; a shadow baked into a sprite turns with it. Do not flip such a sprite at draw
  time — cut the mirror image into the sheet (the wave sheet holds each wave twice) — and
  keep rotation small. Kit symbols are never mirrored for the same reason.
- **Why:** one shadow falling the wrong way is what makes a collage look pasted.

### A slope's crest sits under its ramp, so a one-row slope tile loses it at every joint (v0.10.11, realm art)
- **Symptom (caught on paper):** the Dark Wood's earth draws its walking line 13 px under the
  top of the cell. Painted the same way on a ramp, the line is *below* the ramp's foot at the
  low end — outside a one-row sprite — and reappears at the top of the next block: a gap in
  the grass at every joint, with the bare cell below showing through.
- **Rule:** a slope block is two rows (`RealmTiles.Slope`, style bible §2.3a): the ramp
  crosses the upper row and the lower row is solid, so the crest has room. Make the crest's
  wobble periodic over the block's width so blocks join, and give the block its material's
  `AutotileGroup` so the earth around it draws no crest or flank against it.
- **Why:** a tile can only paint inside its own footprint, and the offset between "where you
  stand" and "where the line is drawn" is a property of the material, not of the tile.

### What you can stand on must be the lightest thing in its wall — and nothing goes in front of a black boss (v0.10.11, realm maps)
- **Symptom:** the first in-engine frames of the castle showed the balcony vanishing into the
  castle front behind it (same stone, same tone) and the balustrade — a foreground layer —
  hiding the legs of a black-coated, momentarily headless PumpKing against black masonry.
- **Rule:** tint a backdrop built from a solid material darker than the solid (`#3D4978` on
  the castle front); give a platform in front of a wall a broad bright coping and a face
  crowded with scratches; put railings *behind* the fighters. The boss wears a red mark until
  his boss art exists (`BossPumpKing._Draw`, `NOTE(art)`).
- **Why:** style bible §2.6 — a fighter must read first — is easy to keep for the hero and
  easy to forget for an opponent whose own palette is the realm's.

### A sprite's canvas is not a window — and a contact sheet cannot show a sprite cut by its own edge (v0.10.9, realm art)
- **Symptom:** the first in-engine screenshots of the repainted Wulin showed bamboo leaves
  ending along a ruled vertical line, a peak with a flat-topped crown, pines sliced at the
  side, far bamboo whose feet hung in mid-air, and a pale rectangle under the far palace. The
  same in three other sets (two dead trees, the far castle's hill, a pixel tree's crown) —
  more than a dozen sprites. All had been reviewed on contact sheets, where each sprite sits
  alone in its own box and a cut at the box's edge looks like the edge of the box. A quarter
  of it was older than this change (v0.10.6's bamboo was already cut; nobody saw).
- **Rule:** nothing may be cut by the edge of its PNG unless it meets that edge on purpose
  (it tiles, it is a platform's walking line, it stands on the ground, it hangs, it stacks) —
  `RealmStyleBible.md` §2.7. In a painter: fold or shorten a mark that would leave the sheet
  (`leaf(keep=…)`, `pine(keep=…)`); let a growing limb **turn back**, never clamp its tip to
  the border (`np.clip(end, 6, W − 6)` lays the limb *along* the edge, which is the same cut);
  stand a pinned far silhouette on a **dome** that reaches zero at both ends, not a slab; fade
  what dissolves well inside the canvas. Then run `Tools/realm_art/audit_edges.py` and account
  for every line, and **look at the map in the engine** (`MapScreenshot.tscn`) before calling
  a set done.
- **Why:** a sprite is composited at an arbitrary place over arbitrary art; its canvas edge
  is visible exactly when paint reaches it. The review artefact has to be the map, not the
  sheet — the sheet hides the one defect that depends on what is next to the sprite.

### A soft volume's art is a promise about its physics — the sea's surface was drawn a row above the water (v0.10.9, realm maps)
- **Symptom:** in Loong's Nest the water volumes start on row 4, and the "sea surface" strip
  was a 3-row decoration placed at row 2 with its bright skin a third of the way down — so
  the visible surface sat about a cell above the level where a body starts to float. A
  fighter rising toward the surface popped into full gravity while still drawn under water.
- **Rule:** art that *shows where a volume is* is registered to that volume, in the tile
  itself: `deco.ln_surface` is now 16×5 with the skin on its fifth row, and its doc comment
  says to lay that row on the first row of water. Same for a waterfall's ribbon (as wide as
  the column that carries) and a bubble column. Check it in an in-engine shot taken where the
  boundary is on screen. The one licensed exception is a *hidden* current, drawn faint on
  purpose (`RealmStyleBible.md` §2.8).
- **Why:** decoration and collision are separate tiles on separate layers; nothing in the
  data ties them together, so only a convention carried by the tile's own shape can.

### Small realm-art traps (v0.10.9, reference)
- **A sprite whose alpha never passes 40/255 is "fully transparent"** to the used-rect trim
  and to `TileSetAudit` (the light shafts were first painted at alpha 0.12). Soft, faint
  sprites still need to cross that somewhere — 0.30 at their core is enough.
- **No calligraphic Chinese font ships with macOS** (Heiti, Songti, PingFang, Hiragino only),
  so an inscription set in a font looks typeset. `Tools/realm_art/wulin.py` defines the few
  glyphs it needs (山 水 竹) as brush strokes in `GLYPHS` and paints them with `write()`.
- **A black cut-out needs a sky lighter than black.** The scratchboard realm's board is
  `#070A14`; its canvas is `#111B3D`, or every silhouette vanishes into the background.
- **A "moon as unpainted paper" is transparent** — put it where bare paper is behind it. Over
  a far waterfall it showed the falling water through the disc.
