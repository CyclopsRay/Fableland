# Map editor and map objects: Fableland caveats

Part of the `fableland-map-editor-objects` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### Cut a bank by house (v0.22.15, 望月楼)

A single painting carrying several houses and their tree forced every roof to move
together. Leave a gap between complete buildings on a sheet, export each as a kind
with its own pivot and landing, and place the tree separately. The editor transforms
all collision on a kind together, even if the ledges have different tags.

### Plant tuning in a greybox (v0.22.15, Wulin studies)

- **Symptom** — A `core.grey_soft` with only a plant's `Tuning` inherits the template's 0.3 stagnation
  even when bamboo asks for 0.6 or pine for 0.5. **Rule** — For a climbable plant, pass
  `soft={"Medium": True}` with the borrowed tuning in `ObjectMap.grey`. Leave the speed to the tile.
  **Why** — `ObjectPlacement.InstanceGeometry` takes the template's inline `Soft` when the instance
  omits it. `ObjectKindRegistry.TuningOf` applies those inline fields last.

### A sail that takes a body must carry it: a soft tuning's drop is data — a caveat (v0.22.9, the `groundpoint` agent of the `game-start` session; `Docs/MapCreation.gdd` §2.2a)

- **Symptom:** by the ground point a sail took a fighter off the windmill's balcony and let it go 0.15 s later: it sank
  out of the sail's leading edge at its own 1 m/s drop and fell under the balcony. **Rule:** a moving volume meant to
  carry sets `gravityIndex` 0 (no drop for a swimmer) and `gravityScale` 0 (no gravity inside, so a foe stays too) in
  its soft tuning; the art builder sets them and `objectkit from-art` keeps a sidecar's own soft settings. **Why:** in
  the volume's frame a body moves only by its own swimming and drop; a drop that points out of the volume ends the ride.
  And after editing an art builder, regenerate and diff: this one had drifted from the shipped sidecar on the sails'
  turning sign and would have turned them the other way.

### The overlap rule on a map: only where a block moves, and every builder stamps a draw rank — two caveats (v0.22.7, the `overlap` agent of the `game-start` session; `Docs/MapObjects.gdd` §7a)

- **A rule over every overlap is too wide: survey every map before switching one on.**
  *Symptom (the survey, never shipped):* "the front block decides" everywhere would have dropped a body through the
  market's awnings under the tub-tree crowns and the garden's rose arches under topiaries, and made Loong's Nest's
  shells dry ground in its sea. *Rule:* the overlap rule acts only where one of the two blocks moves; read
  `OverlapRuleCheck -- --survey` after adding a moving object. *Why:* what stands still was laid together on purpose.
- **A new builder of map colliders stamps their draw rank.** *Rule:*
  `MapDrawRank.Stamp` on every one-way body and soft volume (the arena's and the Playtest's tile passes and
  `MapObjectPhysics` do); an unstamped block takes no part in the overlap rule. *Why:* gameplay reads only the number;
  the map's drawing order is known only where the map is built.

### The haunted vine's family: four plants, and the length decides which — five caveats (v0.22.4, the `vines` agent of the `game-start` session; `Docs/KingdomOfHorror.gdd` §5.2a)

- **A body chosen by a number has one door.** Symptom (caught in the check, before any map): `ObstacleCheck` laid its
  vines with `new HauntedVine()` at 4 m and went on passing with the vine's numbers, while the game lays a briar at
  4 m. Rule: whoever makes a vine from a map's settings asks `HauntedVines.For(spec)` and never names a class; a check
  that holds a vine to the vine's own file lays it 5 or 6 m long. Why: the class is the plant and the length picks
  the class before the body exists; `new HauntedVine()` only clamps a length into the vine's own span.
- **When a file's limit becomes one plant's span, move every reader.** Symptom (avoided): `HauntedVine.json`'s
  `minLengthM`/`maxLengthM` were "what a map may ask of a vine" and had four readers (the editor's ⚙, its clamp, the
  Vine Zone's dealer, the art tool's comment). Rule: what a map may ask is the family's span
  (`HauntedVineFamily.MinLengthM`/`MaxLengthM`, `Clamp`); a file's own pair is the lengths that ARE that plant. The
  tree inherits the vine's pair through `basedOn` and does not read it. Why: a number whose meaning narrows keeps its
  name, so nothing fails to compile.
- **A dealer puts only what fits in its draw** (the v0.6.17 rule, for the obstacle dealer). Symptom (avoided): with
  the kind drawn before the room was known, a great vine drawn on a 6 m root wasted the attempt, and a zone dealt
  fewer pieces than its count (MapContentCheck wants two a fight). Rule: per root, measure each kind's room first;
  only the kinds whose least length fits are in the weighted pick; a root where nothing fits takes no draw. Why:
  fitting is a rule, not an outcome. Changing the table or the order of draws re-deals every seed: run KhMapsCheck and
  MapContentCheck after.
- **A kind that is only a starting length says so.** A copy of `kh.haunted_bush` lengthened to 9 m plays as a great
  vine. KhMapsCheck knew a placed obstacle by two kind ids and would have left a placed bush out of its reach model
  (its trigger shape reads as "a mechanism's own"); it now asks the kind's behaviour.
- **One plant or two is decided at the full length, not at the reach.** Symptom (avoided): a great vine under a 3 m
  ceiling is sized for 3 m; measured there its stem is 0.44 m in a 1 m body, over the "two plants" threshold, and it
  would have been drawn as two. Rule: size a picture by the reach, decide the pair by the body's full length.

### The Lava Dragon's tail: a stopped thing still answers to blows, and a hit shape is fitted to the picture — two caveats (v0.22.1; `Docs/KingdomOfHorror.gdd` §5.7)

- **Symptom (a bug, the owner's):** struck to its leftmost the dragon's tail stops for 10 s. While it was stopped, a blow
  from its left still turned it a step (it then sat one step up, "resting"), and the next blow from its right knocked it
  back and started the 10 s again; a blow from the right alone did nothing. So what a blow did to the stopped tail
  depended on the side, and the stop could be restarted only by that back-and-forth. The owner's rule (2026-12-13):
  "Hits restart the 10 s".
- **Rule:** when a mechanism has a stopped or resting state, say what a blow does **in that state**, in the design table
  and in the code, as its own case before the ordinary one (`LavaDragonBehaviour.Receive`: stopped at its leftmost it
  does not turn, and a blow from either side starts its rest again; `blow.restartsRest`). The check strikes the resting
  thing from both sides.
- **Why:** the rest was written as "the clock does not move it" only; a blow kept its ordinary meaning, which no line of
  the design had asked for.
- **Symptom (the owner's):** "The dragon's tail's hitbox is too small". Its hit circles were a row down the tail's
  centre line; measured against the tail's picture they covered 82 % of it (the tail curls, and its tip stands to one side).
- **Rule:** a thing that must be struck has hit shapes fitted to its picture, given by the kind as the art's own measures
  (`tailCellsAt`: along its line, to its side, radius) — in the generator (`Tools/realm_art/kh_objects.py`) and both files
  it writes — and its check reads the picture's own file (`Image.LoadFromFile` on the globalized path: a headless run has
  no renderer to ask) and holds the share covered (`ObstacleCheck`: 97 % or more; it reads 99.6 %).
- **Why:** a length and a radius describe a straight bar; nothing compared them with what is drawn.

### The lava machines and the trap maps — six caveats (v0.18.3, the `kh-traps` session: five maps, each around a lava machine)

> Part of a mixed section: the rest of its caveats are in `fableland-maps`.

- **A Vine Zone whose floor is covered by markers deals nothing.** Symptom: "seed N deals its Vine Zones (0 dealt)" in
  all eight seeds: a crab nest and a destroy point stood on the floor of both of S1's zones. Rule: keep nests and goal
  points beside a zone, not on its floor. Why: a zone deals a vine only where its body fits on the zone's floor
  (`RuleResolver.Room`), and `mark` keeps a box around every marker's body clear of zone cells.
- **A Kingdom of Horror map needs three Vine Zones with free floors to deal two pieces in every fight.** Symptom:
  MapContentCheck "a fight dealt only 1 pieces from its rule zones" on L1 (one zone) and on S1 even with four zones, and
  "eight seeds dealt the same sky" on X1. Rule: give each map three zones (separate regions: a region is one zone) whose
  floors no placed object covers: not under a machine, a trip root or a deco in the battlefield layer (put decos in a back
  layer). Why: `RuleResolver.BuildRealOccupancy` counts the art box of every placed object that is not a marker or a
  background as taken, and a zone deals 1–3 pieces, each rooted on a free floor cell with room to grow (a haunted tree
  needs 9 m), with `ReserveW` cells kept around each; MapContentCheck wants two pieces in each of its eight seeds.
- **A collider's tag must be one of `ColliderTags.Known`.** Symptom: MapContentCheck "collider 0: unknown tag 'machine'"
  on every machine and "'trap'" on every trip root. Rule: a mechanism's own trigger is tagged `hub` (as the dragon's);
  a plate's trigger needs no tag. Why: tags are a closed vocabulary that the editor and the checks read.
- **A behaviour that links to another placed object finds it by id when first needed, not when it is built.** Symptom
  (caught by LavaTrapCheck before it shipped): a trip root placed before its furnace found no machine. Rule: look the
  linked object up the first time it is used, under the same map's physics (`TrapPlateBehaviour`). Why: behaviours are
  built in the map's object order, and a plate can come before its machine.

### The Hollow Yard to the owner's sketch — six caveats (v0.17.27, the `kh-art` session: plants as platforms, the mechanism dragon)

> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-maps`, `fableland-realm-art`.

- **A rule zone deals nothing where an object's picture lies.** Symptom: `KhMapsCheck` "seed 0 deals its Vine Zones (0
  dealt, 0 built)" once the zones were painted under the yard's new walls. `RuleResolver.BuildRealOccupancy` counts
  every object's art box as taken room, so that a cloud is never dealt over a building. Rule: a thing painted behind
  the fight whose body blocks nobody is tagged `background` (`ObjectKind.BackgroundTag`) and takes no room; for
  anything else a zone is painted clear of its whole picture, not only of its colliders.

### The Kingdom of Horror's object kit — four caveats (v0.17.22, the `kh-art` session: 105 kinds, the first map edited again)

> Part of a mixed section: the rest of its caveats are in `fableland-maps`, `fableland-realm-art`.

- **A collider's tag must be one the game knows.** Symptom: `MapContentCheck: 25 problem(s)`: "kh.mossy_limb: collider 0:
  unknown tag 'limb' (ColliderTags.Known)"; ObjectEditorCheck had passed the same kinds. Rule: a cutter names a top with
  the game's words (`ColliderTags.Known`, `ObjectKindRegistry.cs`): `deck` or `ledge` for what a body must land and stand
  on (the landing probes drop one on each), `rock`, `trunk`, `arch`, `step`, `pillar`, `cap` for natural tops, `fire` for
  what burns; a word the game lacks is added to that list with its kit's name (`spikes`, `thorn`). Run MapContentCheck,
  not only ObjectEditorCheck, after cutting a kit. Why: tags colour the editor and steer the checks' probes, so an
  unknown one is refused, not ignored.
- **A kind's pivot is the middle of its lowest paint, not of its box.** Symptom: none in play; found in the data before
  a map used it: the balcony's pivot sits under its one corbel, the mossy limb's under its lowest drip of moss, so a
  platform placed "centred at x" lands up to 3 m off. Rule: a map places a platform by its collider's ends and height
  (`build_kh_redo.put_top`, which reads the kind's one-way), never by its pivot and half its width; a thing that hangs
  gets its pivot at the top middle in the cutter (`HANGS`), so a pendulum swings it about the hook. Why: `foot()` is
  right for a thing that stands, and wrong as a centre for a thing whose lowest paint is off to one side.

### The haunted plants' painted look — six caveats (v0.17.20, the `kh-art` session: three growth stages, Rika's growth between them, both in the game)

> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-realm-art`.

- **A kind that draws itself still showed its greybox in play.** Symptom: behind every vine in a fight stood a flat
  yellow box as long as the vine's full length (it is in every picture of the dressed maps). Rule: a kind whose
  behaviour lays a body that draws itself is not drawn from its colliders in play (`MapObjectArt.DrawsItself`); the
  editor still draws that shape. Why: `MapObjectArt.Create` draws any kind without a picture from its colliders, so a
  greybox can be played, and the vine's and the tree's "collider" is the editor's picture of their body at full length.
- **One painted shape, a body of any length and thickness.** A map sets a vine's length (2 to 12 m) and thickness (1 to
  3 m) apart; the painted vine is one shape, its stem 0.14 of its height. Rule: size the picture by the length this
  growth can reach (`ReachPx`, felt once as it begins, so a vine under a ceiling is a whole small vine and never a
  cropped tall one), slim or widen it toward the thickness within 0.75 to 1.6 (0.6 to 1.6 since v0.17.23's stouter vine), and past 2.1 times the painted stem draw
  two stems. Why: stretched further, thorns turn to blades; and a still scaled UP from 64 px per metre goes soft, so the
  stills are drawn for the longest vine (12 m) and only ever scaled down.

### The Kingdom of Horror's obstacles — five caveats (v0.17.8, the `kh-vines` session, landed; the owner's "obstacles" brief)

> Part of a mixed section: the rest of its caveats are in `fableland-foes-bosses`, `fableland-headless-checks`.

- **A rule zone that deals things without art failed the content check.** Symptom: MapContentCheck: "rule.kh_vineZone:
  spawnTable references unknown def 'kh.haunted_vine' (neither a tile kind nor an object kind with art)". Rule: a zone with
  a named dealer is validated by its dealer (`RuleResolver.Deals`); the footprint test belongs to the default, footprint
  dealer. Why: the Cloud Zone lays a box of art; an obstacle has no art and is laid by its root and its room to grow.
- **A long body hit by every attack's circle test is hit once per circle.** Symptom (designed against; ObstacleCheck
  holds it): a vine laid with twelve hit circles took one blow twelve times. Rule: the parts of one body share its
  `TargetId`, and its owner drops a second hit of the same attacker, attack and stage in one physics frame. Why: a swing
  loops over every target it overlaps in one call, and a wave's "already hit" set is keyed by `TargetId`.

### Map objects, rule zones and the editor — seven caveats (v0.16.11, the owner's v0.17 brief)
> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`.

- **One body holds every one-way of an object, so a behaviour bound to ONE collider must test the shape.** Symptom:
  the awning stall's counter threw a body 12 m like its roof (`collider: 0` named the roof; the springboard took every
  one-way and solid body of the object, and the roof and the counter share one `StaticBody2D`). Rule: a behaviour that
  names its collider keeps that collider's shapes (`MapBehaviourContext.Shapes`, recorded by `MapObjectPhysics`) and
  asks `KinematicCollision2D.GetColliderShape()`. Why: `MapObjectPhysics` builds one solid and one one-way body per
  object and adds a shape per collider to it; the body alone cannot say which collider was landed on.
- **A slope measured over a window needs points inside the window.** Symptom: the landing probe dropped a body on the
  sea tower's cone TIP and called it a steep side that held it — the cone, now a one-way of five corners, had no point
  between tip and eaves, so every "48 px window" spanned the apex. Rule: resample a line every 8 px before measuring
  slopes over a window (`MapContentCheckObjects.Dense`). Why: a window built from neighbouring vertices is as wide as
  the sparsest segment.
- **Rule zones were dealt only by the editor — a fight never dealt them.** Symptom (the owner: "the previous rule zone
  seems not widely used"): `CombatMapRuntime` skipped rule tiles, so a painted Cloud Zone did nothing in a run, and no
  shipped map had one. Rule: the arena and the Playtest build the map `RuleResolver.ForPlay` returns (the arena from the
  node's own stream, `_rng.Sub("rules:" + id)`), a COPY with the dealt pieces — never deal into the loaded document,
  which may be shared. Why: generation lived in the editor's Preview and Generate buttons only (MapCreation.gdd §6
  promised `hash(mapId, nodeSeed)` and nothing built it).
- **A tile placed as an object caches its effect area.** Symptom: a tile kind's collision repainted with its ⚙ changed
  its grid tiles but not its copies placed as objects, until the editor restarted (the "reflected to all the same
  blocks" the owner asked for). Rule: after saving or clearing an effect area, `ObjectKindRegistry.InvalidateAdapters()`
  (it now moves `Generation`, so facts and the catalogue are derived again) and `GridView.ForgetObjectLooks()`. Why: the
  registry builds an adapter once per tile id and samples its geometry once; nothing called the invalidation that existed.

### Building the ten VK maps with art, and a tidy editor — five caveats (v0.14.6, the `vk-maps` and `object-library` sessions, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`, `fableland-hud-ui`, `fableland-maps`.

- **A greybox shape is drawn in play:** water under painted art showed as a flat blue polygon. A
  helper under art carries `draw: none` — a kind without a picture is drawn from its colliders so
  greyboxes can be played; art maps need the opposite.

### The object library and the paint-program editor — ten caveats (v0.14.5, the `object-library` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-hud-ui`.

- **A one-letter search word matches everything** ("lean r" listed all six palms: "r" is in "shore",
  their area). Match a query word at the start of a word, and anywhere only from three letters
  ("oof" still finds "rooftop"): a substring search over one long text makes short words meaningless.
- **Derived caches key on `ObjectKindRegistry.Generation`** (facts, catalogue, search text): a studio
  Save reloads the kinds and everything is derived again; a cache keyed on a kind's id keeps the old
  answer.

### A part's motion is its copy's — read it through `CopyMotion`, and prove a copy's say by hand (after v0.14.4, the `vk-copy-motion` session; designed in)
- **Symptom (avoided):** with per-copy motion (`PlacedObject.PhaseSec`, `PartMotions`) and followers
  (`MotionDef.Follows`), code that reads `PartDef.Motion` itself poses the crane's trolley at its rest
  place (a follower has no points of its own), ignores the loop a map gave the net and runs every
  copy in step. And the vk-motion parity (arena = Playtest = `ObjectPlacement`) passed with a demo
  copy whose `PartMotions` was ignored on all three sides — they share `CopyMotion`.
- **Rule:** pose a part with `ObjectPlacement.PartFrame(…, copy, path)` or resolve once with
  `CopyMotion.Part(def, path)` and pose with `PartFrameAt(…, m, copy.At(m, t))` (struck: the time since
  the strike). Pass the part's PATH from the kind's root (`arm/net`): overrides and followers are keyed
  by it. A check of a copy's say compares against the MAP's numbers posed by hand
  (`ObjectMotion.Pose(map loop, t + PhaseSec)`), and against what the kind alone would give.
- **Why:** a kind's part motion is now a default; the copy decides. A comparison between views that ask
  the same resolver can only prove they agree, not that the resolver obeys the map.

### A body synced to physics takes ONE transform write per tick, or it never moves (after v0.14.4, the `vk-object-motion` session)
- **Symptom:** every moving solid and one-way built by `MapObjectPhysics` (an `AnimatableBody2D`
  with `SyncToPhysics`) stood still in physics while its art moved — the crane's net, the boats'
  decks and the windmill demo's cloud alike; a body on the net stayed in the air where the net had
  been. Since phase 4; the cloud probe passed anyway because its 2.2 m tolerance covered the cloud's
  whole 2 m drift, and the arena-vs-Playtest parity compared two equally stale bodies.
- **Rule:** pose a synced body with ONE write — `Node.Transform = new Transform2D(rot, scale, 0,
  pos)` (`MapObjectMotion.Apply`) — never `Position` then `Rotation`. Read where it is only after a
  physics step. A probe that a thing moves must use a tolerance smaller than the movement, and the
  proof that riders ride is a ride (`ProbeVkRide`), not a pose comparison.
- **Why:** with `sync_to_physics` each transform write is sent to the physics server and the node
  snaps back to its last synced transform at once; the second write (the rotation) therefore sent
  the OLD position again, and that is what the server kept. A scratch test reproduces it in ten
  lines of GDScript (position then rotation: still; one transform: moves and carries a rider).

### A converter that drops what it does not know leaves kinds standing still (after v0.14.4, the `vk-object-motion` session)
- **Symptom:** of the eight VK sidecars that describe motion only the windmill's sails moved:
  `objectkit from-art` carried `rotate` and silently returned nothing for `bob` (a whole-kind motion
  the engine had no field for), `swing`, `flicker`, `loop` and the crane's `path` (whose stops the
  sidecar left to "the map"). The kinds validated and every check passed.
- **Rule:** a converter maps every value it is given or stops, naming what it could not map
  (`objectkit` now exits on an unknown art motion and on a path with no stops). Numbers a sidecar
  gives only in words are made numbers once, in one table (`ART_MOTIONS`, `ART_PATHS`).
- **Why:** a dropped motion looks exactly like a thing that does not move, so nothing downstream can
  tell; the gap surfaced only when someone listed every kind by what it does.

### An art sidecar's `kind` is a catalogue entry, not an object id (v0.14.4, rigging the VK art)
- **Symptom:** `objectkit from-art` over the art kit's 79 sidecars gave a content check of 53
  problems: 15 "id 'vk.cloud' is already used by cloud_l.object.json" (six clouds, five palms,
  three cottages … each sidecar named its catalogue entry as its `kind`), 37 unknown collider tags
  (`gallery`, `post`, `rope`, `hull`, `crowsnest` …) and an unknown behaviour `toll`.
- **Rule:** a kind's id is its file's name (`vk.<file>`); the sidecar's `kind` becomes the kind's
  `family` (the palette groups variants by it). The converter maps the art's words to the
  engine's (`toll` → `bell`, `holdSeconds` → `holdSec`, `cooldownSeconds` → `cooldownSec`,
  `knockbackRadiusM` → `radiusM`, `gullScatterSeconds` → `gullFleeSec`, `crowsnest` → `crowsNest`);
  a new descriptive collider tag is added to `ColliderTags.Known` (that list guards typos, so
  extend it, do not loosen it).
- **Why:** the art session wrote catalogue ids from the design (`VanillaKingdomMaps.gdd` §4), one
  per entry, while the engine keys kinds by id; and the behaviours' parameter names were the art
  session's guesses — with the wrong names a behaviour silently runs on its defaults.

### The map editor's Objects mode, the collider studio and moving parts — ten caveats (v0.14.3, the `map-objects` session's phases 2–5, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-hud-ui`, `fableland-realm-art`.

- **An undo step swaps in copies:** `ObjectsCommand` restores the layer's object list from a
  snapshot, so a `PlacedObject` reference held across a gesture goes stale — keep selection by id.
- **Rotation sign: positive degrees turn clockwise on screen** (Godot's y-down sense). The art note
  said "−20°/s (clockwise)" in a y-up habit and the sails turned the wrong way; `windmill` turns at
  +20°/s. The design blueprints (`Docs/VanillaKingdomMaps/blueprints.json`) are h-up: there −20 is
  clockwise, so a builder flips the sign.

### A rule that says "nothing fits here, stop" must not stop the whole zone (v0.12.23, scale-64)
- **Symptom:** on the 1 m grid the cloud zones dealt no clouds for 10 seeds in 16: the first
  shuffled cell where the smallest cloud (2 × 2) did not fit ended the zone.
- **Rule:** a rule zone places on the lattice of its spawn table (the largest step dividing
  every footprint in it) and names its random stream by that lattice; a candidate where
  nothing fits is skipped, not fatal.
- **Why:** on the 2 m grid every cell fitted the 1 × 1 cloud, so the early exit had never
  fired; with the lattice a converted zone deals exactly the tiles it dealt before.

### A browser action must not write over a file that is already there (v0.10.7, Edit Copy)
- **Symptom (caught before it shipped):** once an unfinished copy of a built-in map leaves
  the built-in card on the wall, that card's Edit Copy meets an existing `user://maps/<id>.json`
  — and its first version saved the built-in map straight over it.
- **Rule:** Edit Copy opens a readable copy that already exists, finished or not. An
  unreadable file is moved to `maps/_archive/` first, and only after asking. Clean up also
  only ever moves. Same family as "an unreadable save slot is not an empty save slot" (v0.9.0).
- **Why:** when one id can have two files (shipped and local), "create the local one" and
  "the local one exists" are different states that the same button reaches.

### A map card: words over the sky, a picture framed on what is built, and a height that cannot chase the scrollbar (v0.10.7, map browser)
- **Symptom:** the first card design pictured the whole grid with the name block over the
  bottom. A sparse beach map came out as a card of empty sky with its floor, towers and palms
  hidden under the text. Then, on a wide window, `KeepAspectCovered` cropped the floor off.
- **Rule:** `MapThumbnailFraming` chooses the frame from the battlefield's structure (the band
  of rows holding most of it, standing on the picture's bottom edge); the name block sits
  over the top, where a side-view map keeps its sky; and `MapBrowser.FitCards` gives a card
  the height that keeps its picture's shape. That height is derived from the scroll area's
  width with the scrollbar's width always set aside — never from the grid's own width.
- **Why:** a side-view arena's content is at the bottom, so "fit the grid" and "caption at the
  bottom" each hide it. And any height computed from a width inside a `ScrollContainer` feeds
  back: taller cards summon the scrollbar, which narrows them, which dismisses it.

### Platform defaults are full footprints; the effect painter is the only source of bespoke platform geometry (v0.6.18, Map Creation collision clarification)
- **Symptom:** the bench, sun lounger, and lifeguard tower had legacy narrow registry rectangles as fallbacks while the effect painter also stored the authored shape. This made it difficult to tell whether collision came from the active painted mask or an old built-in region.
- **Rule:** platform TileDefs leave `EffectArea` null, which means their complete footprint is the default collider. A narrower platform surface or a compound tower landing exists only as a saved `TileEffectStore` mask. The painter override remains per tile kind and wins completely; use Clear only to return to the full-footprint fallback.
- **Why:** one obvious fallback makes a new platform predictable and keeps every exceptional collision surface visibly authored in the same tool that controls it.

### Rule generators must filter impossible footprints before weighted selection (v0.6.17, Map Creation bug fix)
- **Symptom:** a one-cell Cloud Zone often generated nothing: its table weighted the 2×1 cloud
  most highly, so the resolver rolled an entry that could not fit and burned an attempt instead
  of considering the available 1×1 cloud.
- **Rule:** at each candidate anchor, build the weighted selection list from only definitions
  whose entire footprint lies in the zone; then apply the normal occupancy/reserve rejection.
  Keep the one-cell Cloud Zone regression self-test in the browser's debug boot validation.
- **Why:** fitting is a deterministic eligibility rule, not a stochastic outcome. Filtering it
  before the roll preserves the intended weights among possible content and makes small zones
  degrade to fewer valid spawns instead of zero content.

### Persisted JSON casing and Container stretching must match the effect painter's contracts (v0.6.17)
- **Symptom:** a saved `tile_effects.json` immediately reloaded with no overrides because STJ
  wrote `Masks` while the custom v1/v2 reader searched only for `masks`. Separately, a 1×1
  painter's host expanded to the dialog width, but hit-testing still divided coordinates by the
  calculated 42 px sub-cell size, so the visible cells, sprite, and painted cell could disagree.
- **Rule:** compatibility readers accept both the serializer's existing PascalCase keys and
  camelCase inputs, and their round-trip test must include the legacy schema. Any pixel-mapped
  grid inside a `Container` must opt into shrink sizing (and set its exact calculated size) so
  layout cannot stretch it independently of hit-testing; keep cell overlays translucent when a
  reference texture is drawn behind them.
- **Why:** JSON property matching is case-sensitive at the `JsonElement` level, and Godot
  containers resize children according to size flags rather than `CustomMinimumSize` alone.
  Persistence or pointer geometry that silently uses a different contract makes authoring look
  successful while saving or painting the wrong data.

### A "preview" and a "commit" are different verbs — rule-tile generation must have both (v0.6.17)
- **Symptom:** the map editor's "Preview gen" ran `RuleResolver` and stored the result in
  `EditorState.Preview` (a throwaway overlay), but nothing ever turned those spawns into real
  `PlacedTile`s — the user's rule zones "did nothing." Read to the user as "the rule tile is broken."
- **Rule:** a generator that a designer paints against needs a **commit** path distinct from its
  preview: a separate button that converts the resolved output into real, undoable tiles
  (`TileBatchCommand` per layer). Reuse the previewed seed on commit so what they saw is what they get.
- **Why:** preview is view-state (never dirties the save, cleared by Esc); committing is a model
  mutation that must be undoable and persisted. Conflating them leaves either no output or an
  un-undoable one.
