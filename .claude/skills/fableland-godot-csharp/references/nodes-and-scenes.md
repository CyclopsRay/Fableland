# Godot and C# facts: The engine

Part of the `fableland-godot-csharp` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### The Hollow Yard to the owner's sketch — six caveats (v0.17.27, the `kh-art` session: plants as platforms, the mechanism dragon)

> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`, `fableland-map-editor-objects`, `fableland-maps`, `fableland-realm-art`.

- **A draw call does not repeat a texture past its edge.** Symptom: the dragon's lava fall showed one tile, 4 m of it,
  and nothing under it. `DrawTextureRectRegion` was given a source region taller than the texture on an item with
  `TextureRepeat` enabled; the part past the texture's edge came back empty. Rule: a picture repeated along a length
  is laid tile by tile, one draw each, the first and the last cut to the ends (`DragonPour._Draw`); or it is a
  `Sprite2D` with a region. Why: nothing in a headless check shows it; only a picture of the running game did.

### Pixolotl's Shift as a tape of the field — eight caveats (v0.15.6, the `pixo-rewind` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-headless-checks`, `fableland-kits-combat`, `fableland-sub-realms`.

- **A projectile switched off and on again re-reports what it overlaps.** Turning an Area's
  `Monitoring` back on raises `body_entered` again for every body inside it: a shot with a hit
  registry ignores the repeat; a first-contact shot (a seed, a coin) placed inside a body resolves
  at once. Things wound back together are put back where none overlapped.
- **`node_added` comes before `_Ready` and before the spawner places the node.** Take a node's
  first sample on the next physics tick, never inside `NodeAdded`: a fighter is still at its
  scene's origin and a seed has no velocity (`ReplacePlayerNode` and every check's `Spawn` add
  first and place after).
- **A kit's extra file is a partial named `Kit.Something.cs`.** Godot maps a script to the file
  named after the class; a second partial file (`PomeSeed.Rewind.cs`) is ignored for that and can
  add an interface and members, private fields included. Implement interface properties as public
  members (they show as read-only script properties, harmlessly).

### Pixolotl's v0.15 pass — eight caveats (v0.15.4, the `pixo` session and the integrator, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-headless-checks`, `fableland-kits-combat`.

- **A non-monitorable Area2D never sees a StaticBody2D.**
  - *Symptom:* the bubble's new terrain probe (`Monitorable = false`) flew straight through a solid
    wall: `GetOverlappingBodies()` was 0 inside it, while a point query found the wall.
  - *Rule:* an Area2D that must detect static terrain stays **monitorable**; to keep others from
    finding it, put it on **no layer** (`CollisionLayer = 0`) instead.
  - *Why:* Godot files a non-monitorable area in its static broadphase tree, which pairs only with
    moving objects — it still sees fighters and foes, never walls or tiles. Proven in
    `PixolotlKitCheck`'s wall stage.
- **An Area2D's monitoring cannot be switched inside the signals it is flushing.** A pooled bubble
  that hit terrain called `Deactivate()` from its own `body_entered`, which sets `Monitoring =
  false`; Godot refuses that ("Function blocked during in/out signal") and the area stays monitoring
  (latent since v1.1). From a physics callback, stop counting at once (`_active = false`, hide) and
  leave the physics world deferred (`CallDeferred`), re-checking that the object was not rented again
  in between.

### The map editor's Objects mode, the collider studio and moving parts — ten caveats (v0.14.3, the `map-objects` session's phases 2–5, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-headless-checks`, `fableland-hud-ui`, `fableland-map-editor-objects`, `fableland-realm-art`.

- **Godot renames siblings that share a name to `@Type@<id>`,** an id that differs between builds:
  the arena-vs-Playtest pose parity failed on three sail volumes. Give siblings unique names
  (`o1_sails_soft0…3`) and never key a comparison on an auto-renamed name.

### Map objects (format 4) — six caveats from building phase 1 (v0.14.2, the `map-objects` session's branch, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-maps`, `fableland-units-physics`.

- **Node names cannot carry data.** Symptom: bodies named `o1:solid` / `o1/sails` were not found by
  name. Rule: Godot replaces `. : @ / " %` in node names; keep an object's id in meta
  (`MapObjectPhysics.ObjectMeta`) and only a sanitised label in the name. Why: the rename is silent.
- **`[ModuleInitializer]` warns CA2255.** In this application assembly it is right (it sets a lazy
  provider): suppress with a pragma and a reason, because the build must stay at 0 warnings.

### Small Godot 4.7 C# facts from the crab (v0.12.17, reference)
> Part of a mixed section: the rest of its caveats are in `fableland-animation`.

- `Animation.Length` is a `double` here: `(float)anim.GetAnimation(clip).Length`. The build
  caught it (CS0266).
- A scene written by a tool: `load_steps` is the number of `ext_resource` plus `sub_resource`
  entries, plus one. Sub-resource ids may be words (`pose_walk0`, `clip_patrol`), which is what
  lets every key name its pose instead of counting (v0.6.0-anim).

### A polygon with a repeated point is not drawn (v0.12.11, caught before it ran)
- **Symptom (avoided):** the mouth's two lips met at both corners, written as four points on two
  spots. Godot's triangulation refuses a polygon with a repeated vertex and draws nothing,
  with an error. Headless runs would not have shown it.
- **Rule:** when two polylines are joined into one polygon, give each shared point once.

### Reading a freed node: C# members still answer, native ones throw (v0.12.11, found by the mutation run)
- **Symptom:** under one mutant the check threw `ObjectDisposedException` and stopped 16 checks
  early. The waits ran long, the prison faded and freed itself, then `prison.VeilShown` read its
  freed veil's `Visible`.
- **Rule:** a getter a check (or a brain) may call after the node is gone guards each native
  read with `IsInstanceValid`. `Over`, `EndedAt` and other plain C# members answer from the
  wrapper even after the node is freed.
- **Why:** the C# wrapper outlives the native object. Only calls into the engine fail.

### Godot drops ":" from a node's name — `FindChild` by the name you gave then finds nothing (v0.12.10, the shelter panels' check)
- **Symptom:** the plantation's buttons were named `Plant0:rotten_mushroom`, the altar's
  `Enchant:item-3`; the check's `FindChild` found none of them and pressed nothing (seven
  failures, no error). Godot sanitises node names — `:`, `.`, `@`, `/`, `"`, `%` are not
  allowed — and stores `Plant0_rotten_mushroom`.
- **Rule:** name nodes you will look up with letters, digits, `_` and `-` only
  (`Plant0_rotten_mushroom`, `Enchant_item-3`). An instance id like `item-3` is safe.

### `.import` is git-ignored, so import settings are not part of the project — set them in code (v0.11.4, reference)
- **Rule:** a texture that will be drawn much smaller than it was painted needs mipmaps,
  and "Mipmaps → Generate" in the import dock does not survive a clone (`*.import` is in
  `.gitignore`). Build them at load: `texture.GetImage()` → `GenerateMipmaps()` →
  `ImageTexture.CreateFromImage` (`PageTextures.Mipmapped`), and set
  `TextureFilter = LinearWithMipmaps` on the node. The same goes for any other import
  option a feature depends on.
- **Why:** a kit's ground is 1024 px drawn at about a third of that; without mipmaps the
  scratchboard lines, pixel art and hatching shimmer when the map moves — and the setting
  that fixes it would silently exist on one machine only.

### Godot 4.7 facts this work checked by building and running (v0.11.4, reference)
- An `ArrayMesh` whose vertex array is `Vector2[]` draws in a `MeshInstance2D`, with
  per-vertex colour and a texture; its UVs are **0..1** (a `Polygon2D`'s are pixels). One
  `ArrayMesh` can be shared by two `MeshInstance2D`s with different materials, and
  `ClearSurfaces()` + `AddSurfaceFromArrays` updates both.
- `CanvasItemMaterial` `BlendMode` `Mul` and `Add` work on the Mobile renderer.
  `Viewport.Msaa2D` can be set at runtime (and should be put back).
- `Control.ClipContents` clips `Node2D` children too.
- `Geometry2D.OffsetPolygon`, `TriangulatePolygon` and `IntersectPolygons` did what their
  documentation says for every outline here (realm polygons, river strips, the pentagon,
  city fields). `PaperCut.Tear` relies on the documented empty result of
  `TriangulatePolygon` for an outline that crosses itself (it halves the roughness and
  tears again); no seed captured needed the fallback, so that path is untested in practice.
  Opposite windings were not tried.
- A map view built as children carrying one `Transform2D` (the same affine `Project` every
  other view uses: `origin = Project(0)`, axes `Project(1,0) − origin`, `Project(0,1) −
  origin`) pans, zooms, rotates and tilts without re-running any `_Draw`.
- `ThemeDB.FallbackFont` compiles in 4.7. It is only a fallback here and was never
  exercised: both hosts pass in a `Control`'s `GetThemeDefaultFont()` (v0.2.3).

### AddChild to your parent from `_Ready` fails when you are authored in its scene — Pixolotl's bubble pool was 18 orphans (v0.10.11, found by the boss check)
- **Symptom:** the first headless run of `Arena.tscn` printed `Parent node is busy setting up
  children, add_child() failed` eighteen times. `Pixolotl.WarmBubblePool` (from `_Ready`) did
  `GetParent().AddChild(bubble)`; when she is the body authored in `Arena.tscn`, that parent
  is still setting up its children and Godot refuses. The eighteen bubbles stayed in her pool
  list, never entered the tree, and her BA rented them and fired nothing. A Pixolotl created
  later by a swap (Tab, the debug page) worked, which is why it went unseen: a real run's
  team leader replaces the authored body unless the leader *is* Pixolotl.
- **Rule:** from `_Ready`, add siblings with `GetParent().CallDeferred(Node.MethodName.AddChild, node)`.
  A node may add children to *itself* in `_Ready`; its parent is busy until the whole scene
  is ready.
- **Why:** `_Ready` runs while the parent is still propagating ready to its children, and
  Godot blocks changes to a child list it is iterating. The same code works when the node is
  added at runtime, so only the scene-authored instance breaks.

### A node's own `_Draw` renders BEHIND its children — world drawing needs a dedicated child (v0.6.7, MapCreation rework)
- **Symptom (root cause of the v0.5.x map editor):** the editor canvas was completely invisible
  — grid, tiles, everything. The root Control drew the world in its own `_Draw`, and Godot
  renders a CanvasItem's self-drawn content **before (= behind) all of its children**, so the
  full-rect opaque background ColorRect child occluded every draw call. No error; the code ran
  every frame and painted pixels nobody could see.
- **Rule:** never draw world/content in a node that owns opaque children. Give the drawing its
  own dedicated child (`GridView` in `Scripts/MapCreation/Editor/`), layered explicitly:
  background child first, drawing child above it, UI panels after. The root's `_Draw` stays
  empty forever — the map editor's `MapEditor.cs` class header documents this as a structural
  rule (GDD MapCreation §7.6).
- **Why:** self-draw-behind-children is by design (a container paints its own background
  behind its content); it only becomes a trap when the "background" is a sibling-less child
  and the "content" is the parent's own draw — exactly the shape a quick prototype reaches for.

### A scene-lifetime node must unsubscribe from an autoload's C# event in `_ExitTree` (v0.5.4)
- **Symptom:** `GameManager.SetupHud` did `DebugManager.Instance.SkipRequested += OnSkipRequested`
  and never unsubscribed. `DebugManager` is an autoload that outlives every arena scene, so each
  arena visit leaked a handler pointing at a disposed `GameManager`; a later SKIP press would
  invoke the dead handler(s) first (touching freed HUD/mission nodes → `ObjectDisposedException`
  risk), and an exception there blocks the *live* arena's handler too — SKIP breaks after the
  first arena visit.
- **Rule:** any node whose lifetime is shorter than the publisher's (scene node → autoload event)
  must pair `+=` with a `-=` in `_ExitTree`. Plain C# `event Action` has no Godot object-liveness
  awareness (unlike Godot signals, which disconnect freed objects). Prefer a direct, pull-style
  call (`GetTree().CurrentScene is GameManager gm && gm.Method(...)`) over adding a new autoload
  event when the flow is debug-tooling → scene — that's how the v0.5.4 protagonist page applies
  its swap, precisely to avoid creating another instance of this leak.
- **Why:** the autoload's event field holds a strong delegate reference; `QueueFree` frees the
  Godot object but not the C# subscription, so the handler list only ever grows.

### Never hand-write `uid="uid://…"` in a `.tscn` (v0.5.0, from the Phase 2 review)
- **Symptom:** new scene files were authored with invented `uid://` strings on `ext_resource`
  lines. Godot generates real UIDs on import; fabricated ones risk collisions and editor
  warnings/re-writes.
- **Rule:** when writing `.tscn` files by hand on a host with no Godot editor, omit `uid`
  entirely and use the numeric-id `ext_resource` style the repo's existing scenes use; let the
  editor add UIDs when the project is next opened.
- **Why:** UIDs are an editor-managed identity namespace, not documentation — inventing them
  is the one way to make two scenes claim the same identity.

### A self-spawning scene can't hold its own PackedScene ext_resource (v0.4.0)
- **Symptom:** wiring `CrabFoe.tscn`'s Spawn-on-death `BabyCrabScene` export to
  `CrabFoe.tscn` itself would make the scene reference itself as an `ext_resource` —
  Godot rejects that as a **cyclic resource** at load, and the whole scene fails to open.
- **Rule:** a foe (or any node) that instantiates copies of its *own* scene must NOT get
  that `PackedScene` from its own `.tscn`. Inject it from outside instead: `GameManager`
  owns `CrabScene` and assigns `crab.BabyCrabScene = CrabScene` after `AddChild`, and the
  crab **propagates the ref to its babies** (`baby.BabyCrabScene = BabyCrabScene`) so the
  chain survives without any self-reference. Same pattern applies to any future
  self-replicating entity. If the injected ref is null (e.g. a foe dropped straight into a
  scene for debugging), the spawn is skipped gracefully rather than crashing.

### Godot 4 has no `Label2D` (v0.1.3)
- **Symptom:** `The type or namespace name 'Label2D' could not be found`.
- **Rule:** Godot 4 has `Label` (Control) and `Label3D` — no `Label2D`. For world-space 2D
  text, use a **`Node2D` with a `Label` child** (Node2D world-space is camera-tracked; the
  Label rides along), or draw text via `_Draw`/`DrawString`. A bare Control in a `CanvasLayer`
  is screen-space and won't track the camera.

### A `CollisionShape2D`'s size doesn't make the sprite match it (v0.2.1)
- **Symptom:** Pomegraknight's `CollisionShape2D` was 44×64 (not square) but she rendered as
  a visible square in-game.
- **Rule:** `Sprite2D` draws its texture at native pixel size regardless of any sibling
  `CollisionShape2D` — resizing the collision shape alone does **not** reshape what's on
  screen. The `.svg` placeholder itself (`player_placeholder.svg`) was a 64×64 square; the
  collision box's 44-wide value was never reflected visually. When a character's proportions
  matter, resize the actual texture (or apply `Sprite2D.Scale`) *and* the collision shape
  together — check both, not just the shape.

### Call `Init(...)` after `AddChild`, not before (reference)
- Godot runs `_Ready()` synchronously during `AddChild`. Spawners set a projectile's
  velocity/config via an `Init(...)` method called **after** `AddChild` — so guard against a
  0-lifetime free on the first `_PhysicsProcess` and don't rely on Init'd fields in `_Ready`.

### Getting a `Font` for `_Draw` without a Control (reference, v0.2.3)
- **Symptom risk:** `ThemeDB.Singleton.FallbackFont` is easy to get wrong across binding
  versions and there's no toolchain here to catch it.
- **Rule:** from any `Control` you already have a node for, call `GetThemeDefaultFont()` and
  cache the `Font` — reliable for `DrawString` from a `Node2D._Draw`. `MapController` pulls it
  off its `InfoLabel`.

### Autoload C# singletons (reference)
- A C# autoload is registered with its actual module path in `project.godot`; set the
  static `Instance` in `_EnterTree`. Autoloads persist across `ReloadCurrentScene`, so a
  manager (e.g. `DamageNumberManager`) that parents nodes into `GetTree().CurrentScene`
  stays valid across restarts.

### A generic Node does not expose Control visibility (v0.10.0, Team Build compile fix)
- **Symptom:** clearing a dynamically rebuilt Team Build view failed to compile after setting
  `Visible` on children returned as `Node`.
- **Rule:** when iterating `GetChildren()`, either keep the collection typed as the visual base
  class or pattern-match the `Node` to `CanvasItem`/`Control` before using visual properties.
- **Why:** Godot's scene tree collection intentionally returns the broad `Node` type; C# does not
  infer that a specific runtime parent only contains controls.
