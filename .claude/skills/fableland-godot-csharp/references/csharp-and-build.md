# Godot and C# facts: C# and the build

Part of the `fableland-godot-csharp` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### Liquids — six caveats (v0.17.30, the `liquids` session: the Hollow Yard's lava as particles and pools)

> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-liquids-shaders`, `fableland-maps`.

- **A constant on a `Node2D` subclass does not take a property's name.** Symptom: CS0108, `LiquidView.Scale` hid
  `Node2D.Scale`. Rule: name a class's own constant for what it is (`PictureScale`). Why: a hidden member compiles with
  a warning, and inside the class `Scale` then reads as the constant, not the node's scale (CLAUDE.md: don't shadow
  inherited members).

### The dictionary's law — four caveats (v0.17.2, the `dictionary` session, landed; the owner's v0.16 answers)
> Part of a mixed section: the rest of its caveats are in `fableland-numbers-dictionary`.

- **An implicitly typed array of tuples with a null in every element does not compile** (CS0826, "No best type
  found"). Symptom: the check's picture list failed to build once its last non-null `scrollTo` became null. Rule: give
  such an array its type, `new (string, string, string, string)[] { … }`. Why: C# infers a tuple element's type from
  the elements, and a column of nulls has none.

### The dictionary — four caveats and three rules (v0.16.5, the `dictionary` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-hud-ui`.

- **A namespace named after a common type shadows it for its parent namespace.** `Fableland.Data.Dictionary` would
  have made a bare `Dictionary` in any `Fableland.Data` file resolve to the namespace; generic uses still compile, so
  the build stays green. Name a namespace so it cannot be a type's name: the dictionary's is
  `Fableland.Data.DictionaryData`.
- **Rule: read a JSON number through its text.** `JsonValue.TryGetValue<double>` fails on a value made from an `int`
  or a `float` in C#. `double.Parse(node.ToJsonString(), Invariant)` works for any number node. Put a `float` into a
  `JsonObject` as a `float`: widened to `double` first, `0.8f` prints `0.800000011920929`.
- **Rule: don't overload an inherited name on a Control,** even when it compiles: `Show(page, i)` beside
  `CanvasItem.Show()`. The viewer names its own `ShowEntry` and `SelectEntry`.

### Pixolotl's round 2 — eight caveats (v0.15.12, the `pixo-rewind` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`, `fableland-kits-combat`.

- **A private field can become a private property with a gate in one line — but then never by `ref`.**
  `private float _hp { get => _hpNow; set => _hpNow = HeldHp(value); }` keeps every `_hp -= x` compiling
  and routes each write through one place: the whole HP hold in `BaseFoe` and `CharacterController`.

### A validation of constants is "unreachable code" to the compiler (v0.12.0, build)
- **Symptom:** `if (!(GravityWinFactor > 0f && …)) problems.Add(…)` on `const` values raised
  CS0162 four times — the build must be 0 warnings.
- **Rule:** ask through a local function (`Require(bool ok, string what)`); the rule is still
  checked if a constant changes.

### C# in a hot path: two small ones (v0.11.6, VFX, reference)
- `side.Equals(CombatSide.Player)` boxes; `side != CombatSide.Player` does not.
- `a && kind is X or Y or Z` parses as `a && (kind is (X or Y or Z))` — which is what you
  want, and worth a comment.

### Gameplay node properties must not shadow Godot's inherited ownership API (v0.10.1, Pixolotl build fix)
- **Symptom:** `PixolotlBubble.Owner` compiled with a warning because `Node` already exposes
  an `Owner` property used by Godot scene ownership; the temporal projectile's character owner
  was a different concept.
- **Rule:** never name gameplay references after inherited Godot properties. Use a domain name
  such as `TemporalOwner` and check new node subclasses for compiler hiding warnings before
  shipping.
- **Why:** an apparently harmless convenience property obscures a scene-tree API and invites
  incorrect ownership reads or future warning-as-error build failures.

### Procedural map generation still needs its run-data contracts imported (v0.9.0, build fix)
- **Symptom:** the rewritten `MapGenerator` did not compile because its mission rolls referenced
  `MissionType` without importing the `Fableland.Run` namespace.
- **Rule:** when moving a generator into the map layer, explicitly import every data contract it
  writes (`MissionType`, terrain labels, and so on); do not assume nearby map namespaces expose
  run data transitively.
- **Why:** C# namespaces are not inherited by directory location, so a pure generator can compile
  only when all cross-layer contracts are named deliberately.

### C# local declarations cannot reuse a later method-scope name inside a nested block (v0.7.0, combat-map build fix)
- **Symptom:** `GameManager.RandomPlacementPoint` failed to compile after the authored-map branch introduced a local `x`, while the legacy fallback below still declared its own `x`.
- **Rule:** in C#, give branch-specific locals distinct names when any enclosing method block declares the same identifier, even if their source ranges do not overlap in execution. Use descriptive names such as `authoredX` at integration boundaries.
- **Why:** local-variable scope is determined by the containing block, not just runtime reachability; a minor fallback branch can therefore invalidate an otherwise isolated feature path.

### `System.Text.Json` ignores public fields — every serialized model class must use properties (v0.6.7, MapCreation rework)
- **Symptom (root cause of the v0.5.x map builder):** every save in the old `Scripts/MapCreation/`
  module wrote `{}` to disk. The serialized classes (`CustomMapData` and friends) used plain
  public **fields**, and `System.Text.Json`'s default reflection contract only sees public
  **properties** — fields are silently skipped, both on serialize (nothing written) and
  deserialize (nothing populated). No exception, no warning; the file just quietly had no data.
- **Rule:** any class that round-trips through `JsonSerializer` must expose every persisted
  member as a property with `{ get; set; }`, never a bare field. Also add
  `[JsonExtensionData] public Dictionary<string, JsonElement> Extra { get; set; }` to every
  serialized class so a future version's unknown fields survive a load→save round trip instead
  of being dropped (T20 §5 forward-compat). See `Scripts/MapCreation/Data/{MapDocument,
  MapLayerData, PlacedTile}.cs` for the pattern, and `MapJson.RoundTripSelfTest()` for the
  structural guard (build a representative doc, save, load, deep-compare every property) —
  run this any time a new serialized field is added to catch a field/property slip immediately
  instead of discovering it as an empty save file later.
- **Why:** this is exactly the kind of bug that looks like a totally different failure (map
  browser shows blank names, maps "don't save") because the write path never errors — the
  round-trip test is cheap insurance precisely because there's no other signal.

### Don't name fields after inherited members (v0.1.3)
- **Symptom:** `'PomeSeed.Gravity' hides inherited member 'Area2D.Gravity'`.
- **Rule:** `Area2D` already exposes `Gravity` (and other area-physics props). Don't shadow
  inherited members — pick a distinct name (e.g. `FallGravity`). Watch this on any
  `Area2D`/`RigidBody2D` subclass.

### LINQ `Average` returns `double` for integral selectors (v0.8.0, outer-map generator build fix)
- **Symptom:** assigning `plans.Average(p => p.CombatCount)` directly to a `float` failed with
  `CS0266`.
- **Rule:** explicitly cast an integral `Average` to `float` (or use a float selector) at Godot
  math boundaries.
- **Why:** the LINQ overload produces `double`; C# does not implicitly narrow it to `float`.

### Short-circuited `out` arguments are not definitely assigned (v0.10.0)
- **Symptom:** `if (runtime == null || !runtime.TryUse(out string reason))` would not compile
  when the failure branch displayed `reason`: the first operand can short-circuit, so C# cannot
  prove that the `out` call ran.
- **Rule:** declare the `out` variable before the boolean expression, then assign the result in a
  separate expression (`string reason = null; bool used = runtime != null && runtime.TryUse(out reason);`).
- **Why:** `&&`/`||` preserve runtime short-circuiting, while C# definite-assignment analysis
  correctly refuses to treat a skipped call as an assignment.
