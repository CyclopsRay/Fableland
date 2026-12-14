# The HUD and menus: Fableland caveats

Part of the `fableland-hud-ui` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### The question mark's bubble, and a button that reads as words — two caveats (v0.22.11, the `hub` agent's revision, the `game-start` session; `Scripts/UI/HelpMark.cs`, `Docs/NODES.gdd` §5.0d)

- **A floating panel sized by `ResetSize()` + `GetCombinedMinimumSize()` comes out thousands of pixels tall when it
  holds a wrapping `Label`** (`fableland-hud-ui`; it bounds v0.14.5's "a `TopLevel` control floats a panel" and is
  v0.12.10's letter-a-line again). Symptom: the "?"'s bubble was 458 × 5,292 px for five lines; the check said so
  ("the explanation must be out, under it and on the screen … at (368, 8), (458, 5292)"). A wrapping label asks for
  the height of its words at the width it has, and before it is laid out that is one letter a line; reading the
  label's own size back after setting it returns the same. Sizing from `Font.GetMultilineStringSize` then cut the
  last line (it wraps a little differently from the label; seen in a capture, not by the check). Rule: a plain
  `Panel`; give the label its width, ask `GetLineCount()` and `GetLineHeight()` (they shape the text at once),
  and size the label and the panel from that; never from a container's minimum, never from the label's size read
  back.
- **The engine's own button on a dark panel is the panel's colour** (`fableland-hud-ui`; seen in a capture). A
  small one standing by itself read as a line of words (the fire's way out, a seed's Plant). `ShelterPanels.Outlined`
  gives it a thin edge; a full-width Done and a Take beside an item read without.

### The shelter's panels: a line that wraps, a panel that grows — two caveats (v0.22.10, the `hub` agent of the `game-start` session; `Docs/NODES.gdd` §5.0)

- **A status line that wraps runs under the prompt box** (`fableland-hud-ui`; found in the first capture of the
  ship). The ship's status says three things and is two lines at 1152 px; the prompt box started at a fixed
  96 px. Rule: place what stands under a wrapping `Label` by its `GetLineCount()` (it shapes the text at once).
- **A panel that gains a line can leave the screen** (`fableland-hud-ui`; found in captures). The plantation's
  panel with a three-line hint, and the fire's window with its warning, ran past the foot of a 648 px screen. A
  station's panel starts at 172 px (under the prompt) and has 476 px; the prompt is put away while a panel is
  up, so a tall one may start where the prompt stood (the fire's at 92, the plantation's at 104), and a line
  that appears takes another's place (the warning stands where the news line stood). `TheFireSpirits` asserts
  the window is inside the screen.

### The Playtest's statistics window and training puppet — caveats (v0.22.2, the `playtest` agent of the `game-start` session; `Docs/MapCreation.gdd` §7.1a; they also speak to headless checks and the cue bus)

1. **`fableland-headless-checks` — a check that counts through the channel under test can pass by counting nothing.**
   Symptom (mutant M4): with `CueBus.TickLanded` silenced, "You take grew by the spikes' ticks (0 for 0 × 12)" held,
   because the ticks were counted from that same bus. Rule: count a premise through a channel of its own (the numbers
   the ticks show, the HP a burn costs), then assert the channel under test agrees with it. Why: 0 = 0 × 12.
2. **`fableland-headless-checks` (or `fableland-hud-ui`) — in a window, push a whole drag in one frame.** Symptom:
   the windowed run failed "a drag of its title bar moves it as far ((-16, -424))" — the window jumped to (0, 0); the
   headless run was green. Rule: push the press, the moves and the release with no frame between them; a pushed click
   is safe, its press carries its own position. Why: the system cursor's own motion events arrive between frames, and
   Godot routes every motion to the control that holds the mouse focus, so one real event mid-drag moves the window
   to wherever that cursor is (the same family as v0.13.5's "a pushed mouse loses to the real one").
3. **`fableland-dev-tooling` — a picture of a moment: pause the tree while the frames are drawn.** Symptom: the folded
   picture showed the puppet's green "+60": between the moment and the capture, ~9 s of game time passed and it
   recovered. Rule: pause the tree, wait the `FramePostDraw`s, capture, unpause (`PlaytestCheck.Shot`). Why: a window
   started in the background (`open -g`) is drawn seldom, while the main loop keeps stepping physics and process.
4. **`fableland-feedback-vfx-audio` — a tally never reads `hurt.tick`** (designed in). `hurt.tick` carries the damage
   since the last cue of its kind (at most one per 0.35 s), and its last share waits for the next tick of that kind;
   a "last 5 s" sum would miss it. Count ticks on `CueBus.TickLanded` (every tick, unmerged, raised by
   `HurtTickMeter.Add`) and hang effects on `hurt.tick`, never the other way round.
5. **`fableland-hud-ui` — a click on a window over a fight is also an Attack press** (designed in; mutant M7 proves
   the guard). Godot's `Input` singleton updates action states before the GUI sees the event, so
   `IsActionJustPressed("attack")` is true even when a Button took the left click, and a fighter on `PlayerControls`
   swings (beside the puppet, into the very numbers the window shows). Rule: a window over a fight says when the press
   is its own (`OwnsPointer`, set in `_Input`) and the host wraps the fighter's controls (`PointerGuardedControls`);
   its buttons take no keyboard focus (`FocusMode.None`: Space is Jump and a focused button's accept).
6. **`fableland-headless-checks` — headless, `GetViewportRect()` reads 1152 × 1152.** A check that asserts a place on
   the screen reads the viewport's size; it never assumes 648 (in a 1152 × 648 window the same rect is 648 tall).

### The practice list — caveats from building it (v0.22.2, the `practice` agent of the `game-start` session; `Docs/TestingMode.gdd` §5–§6)

1. **(fableland-maps or fableland-godot-csharp) A probe freed only when it is the type you hoped for leaks
   when it is not.** Symptom: `TestingCheck` ended with "1 ObjectDB instance was leaked … Leaked instance:
   Area2D" (and an orphan `TsunamiHazard` name) once its practice list fought on Sunset Beach.
   `MapEventRunner.Attach` did `if (wave.Instantiate() is Hazard probe) { …; probe.Free(); }`, and the tsunami
   is an `Area2D`, not a `Hazard`: the instance was never freed, one per fight on every map with a tsunami
   event. Rule: keep what `Instantiate()` returns in a variable and free it whatever it turns out to be; test
   its type separately. Why: a pattern match that fails also skips the cleanup inside its block, and nothing
   warns — only `--verbose` at exit names the class.
2. **(fableland-headless-checks) A check that fights more maps finds what other checks' maps never showed.**
   The leak above was there since the map event runner existed; no check fought Sunset Beach to the scene's
   end. Read a check's exit lines too (leaks, orphans), not only its result line, when it starts touching new
   content.
3. **(fableland-hud-ui) A list built from data names what it is from the data.** The row's line is made from
   the setup (`PracticePresets.LineOf`), so an edited or a player's battle never shows a stale hand-written
   line; the check holds that each line names the team, the boss and the map.
4. **(fableland-dev-tooling or fableland-headless-checks) A hidden window draws nothing: bound every wait for
   a drawn frame.** Symptom: a windowed `TestingCheck -- --shots=…` sat at 2 % CPU for six minutes after
   "practice list opened"; the run before it, with the window in view, took 29 s. Rule: in a windowed
   capture wait for `FramePostDraw` through an awaiter polled on process frames with a real-time limit
   (`TestingCheck.Shot`: four frames or 3 s, then a line saying no picture was taken), never a bare
   `await ToSignal(RenderingServer.Singleton, FramePostDraw)`. Why: macOS reports a window behind others as
   occluded and Godot skips drawing while no window can draw; process and physics frames go on, so only
   the draw signal is missing — the same family as "never await a frame signal headless".
5. **(fableland-hud-ui) A rule that two screens judge by must live in one place.** Symptom (from a picture):
   the editor page told the Ferryman's gate on Sunset Beach "not made for Boss: missing goal markers fall
   back to open ground" — it judged a zone-6 fight's map by its effective goal (Boss), while the deal gives a
   gate an ordinary map. Rule: the editor's note and the shipped battles' strict reading both ask
   `PracticePresets.MapServes`; the check asserts no shipped battle raises a note. Why: the editor had its own
   copy of half the deal's rule, written before zone 6's gates became boss fights on ordinary maps.
6. **(fableland-hud-ui) A dialog's title is one line in its title bar: keep it short.** The Save dialog's
   "Save your own copy (the shipped battle stays as it is)" was cut to "…st…" at 380 px; the title is now
   "Save your own copy" and the explanation a label above the name.

### The DBG collision overlay — caveats from building it (v0.22.1, the `dbg` agent of the `game-start` session; `Docs/DEBUG_MODE.md` §13)

1. **A pooled object at rest is still in the tree with its shapes on** (found in the first fight picture;
   `fableland-kits-combat` or `fableland-godot-csharp`). Symptom: the legend read "projectile 18, trigger 19"
   with nothing in flight — Pixolotl's eighteen pooled bubbles and their terrain probes, parked at the map's
   origin. Rule: a tool that lists colliders asks whether the owner takes part in physics — on a layer or
   looking at one, `ProcessMode` not Disabled, an area `Monitoring` or `Monitorable` — and leaves out what is
   off AND hidden. A shape's own `Disabled` says nothing here. Why: a pool parks a node by switching it off
   (`Monitoring`/`Monitorable` false, hidden, process disabled), not by taking it out of the tree; its layer
   and its shapes stay as they were. Every check of the list was green: the list was right, the legend wrong
   for a reader.
2. **`_Draw` runs in a headless check** (`fableland-headless-checks`). Fact: a `CanvasItem`'s draw call is made
   headless too, so a check can count what a node drew (a counter set in `_Draw` or in a `Draw` signal's
   handler) — mutant M10 "the movers are not drawn" is caught headless. It still has no pixels: where a shape
   lands is seen only in the picture.
3. **A list paced in real time needs a real-time wait in a sped-up check, and a premise held by the clock**
   (`fableland-headless-checks`; the same family as v0.11.2's flash limiter). The overlay lists every 250 ms of
   real time; headless, hundreds of frames pass in that time. The check waits with a clock (`UntilReal`), and
   its "an arrival is listed at once" probe first makes a list itself, waits out the 50 ms gap and asserts that
   the next periodic list is not yet due — otherwise the periodic list can do the arrival's work and the
   probe passes or fails by luck.
4. **`ObjectKindRegistry.Register` before the registry has loaded marks it loaded** (designed around;
   `fableland-map-editor-objects`). A check that registers a kind of its own calls `EnsureLoaded()` first, or
   the shipped kinds are never read in that process.
5. **`RenderingServer.CanvasItemZMax` is a `long`** in the C# bindings: `ZIndex = (int)RenderingServer.CanvasItemZMax`
   (CS0266 says so; `fableland-godot-csharp`).

### The pointers at the screen's edge and the BOSS's look — five caveats (v0.22.0, the `game-start` session; `Docs/HUD.gdd` §3, §7)

- **A rect of negative width is flipped where it stands** (a bug; only the picture showed it). Symptom: the boss's
  face was drawn beside its pointer chip, not in it, and cut by the screen's edge at the right. `DrawTextureRect` was
  given `new Rect2(rect.End.X, rect.Position.Y, -rect.Size.X, rect.Size.Y)`, as a mirrored quad would be built. Rule:
  to mirror a texture in `_Draw`, keep the rect's top-left corner and negate the width only
  (`GoalPointers.FaceRect`); Godot flips the picture and leaves the rect in place. HudCheck holds the square Godot
  draws (`rect.Position`, `rect.Size.Abs()`) about the chip's middle. Why: the canvas makes a negative size positive
  and sets a flip flag; it does not move the corner. Every check of the pointers was green: they read the list of
  pointers, and a list has no pixels.
- **A place in the world becomes a place on the screen in the arena, not in the HUD** (designed in; checked to the
  pixel). Rule: `GameManager`, a node of the world's canvas, hands the HUD `GetCanvasTransform() * position`; the
  HUD is a `CanvasLayer` with a canvas of its own and never turns a world position into a screen one itself. HudCheck
  compares it with the camera's own reckoning, `(world − camera.GetScreenCenterPosition()) * camera.Zoom + view / 2`:
  0.0 px apart. Why: with `Units.ViewZoom` 0.5, a camera's limits and its smoothing, `position − camera.Position` is
  right only in the middle of an empty map.
- **Another realm is another place in the world, not somewhere off the screen.** A boss in his Black Prison stands in
  the realm's own space, thousands of pixels away; a pointer "to him" would aim at nothing the screen can scroll to.
  Rule: the arena keeps a mark only when `Realm.Of(mark.Position) == Realm.Of(player)`; the realm's own window shows
  where he went. HudCheck sends BOSS PumpKing into his prison and reads no mark, then one again when he is out.
- **A boss's shade is the body's base tint, under the one owner of its colour** (designed in). Rule:
  `CharacterController.SetBaseTint` sets what `UpdateStatusTint` falls back to when no status shows; the status
  still owns `Sprite.SelfModulate` while it lasts. A second writer of `Modulate` or `SelfModulate` from the boss's
  set-up would have fought the status tint and the flash (`fableland-feedback-vfx-audio`: one owner per visual
  property of a body). The face on the boss bar is shaded over its HP tint (`BossLook.Over`), and mirrored by
  `FlipH`; a chip's face, drawn in `_Draw`, is mirrored by a rect of negative width.
- **A label that passes its check can still run off the picture** (met three times in one day). Symptom: the
  friendship story's one-line gloss ran off the bubble; the back arrow's caption was cut by the cloud's edge; the sea
  chest's panel ran off the screen's foot, its Done button with it. Each check was green: it asked what the label
  said, not where it lay. Rule: a new panel, row or caption is looked at in a windowed capture at 1152 × 648 before
  it is called done, with its longest content (three items of two lines each); and where it is cheap, the check asks
  for the rect too (`MainPageCheck` holds the Practice icon wholly on the screen and over no other icon).

### The boss bar and the HP ring — five caveats (v0.19.1, the `realm-bosses` session: the owner's HUD sketch)

- **An event raised before the display moves hands its listeners the old display.** Symptom: the boss bar's sparks flew
  from the bar's two ends, not from where the HP now ended: `HpGauge.Struck` was raised before `Refresh()`, and
  `BossBar.OnStruck` read the fill's edges, still full. Rule: raise a "this changed" event after the state and its
  drawing have both moved. HudCheck checks where the sparks are born, and a mutant with the old order fails it. Why:
  a listener reads the gauge's public state, not the event's arguments, and nothing warns that the state is stale.
- **A layer that ends exactly where the layer over it ends still shows at the edge.** Symptom: a faint pale sliver at
  the HP ring's edge when the chip, shield and temporary-HP layers were all at the HP's share. Rule: hide a layer that
  adds nothing: the chip only while it chips, the shield and temporary HP only above 0.01 HP. Why: two
  TextureProgressBars that end at the same angle blend their anti-aliased edges, and the lower colour bleeds through.
- **A TextureProgressBar holding a share needs `Step = 0`** (designed in). Rule: a Range rounds its value to whole steps,
  and its default step is 1. So a 0–1 share shows only 0 or 1 unless the step is 0. Why: nothing warns, and the bar
  simply looks full or empty.
- **A fill picture from a skin is stretched to its control** (designed in). Rule: set `NinePatchStretch` on every
  TextureProgressBar and size its control in the scene. A realm's picture of another size then fills the same place
  (`Docs/HUD.gdd` §5). Why: without it, the bar draws each texture at its own size from the control's corner.
- **A Label is as tall as its font, not its offsets.** Symptom: HudCheck's layout test failed: the boss bar's item
  circle overlapped the mission's `TimerLabel` by 1 px. The scene ends the label at y 78, but its rect reaches y 84.
  Rule: lay out against the live node's `GetGlobalRect()` and let a layout check measure it. Here the boss bar moved
  down to y 76 (`Hud.BossBarTop`). Why: a Control's minimum size beats its offsets, and a font sets a label's.
- *Historical:* the `HpBlockBar` caveats below (v0.6.7) describe the old top-left HP bar, which v0.19.1 removed. The
  player's HP is now the ring round the portrait (`HpGauge`).

### The HUD's skill slots — two caveats (v0.16.11, the owner's v0.17 brief: "we cannot see the skill label, and the CD number is also gone")
- **Godot's SVG import draws no text elements.** Symptom: the HUD's E slot was a plain brown disc — its icon spelled
  "E" with an SVG text element, which ThorVG leaves out; the Shift slot was a generic ▶| glyph. Rule: an icon or a label
  draws its letters in shapes (paths, rects), or a `Label` beside it carries the word (the slots now name their keys
  from the InputMap). `SkillLabels.RuleProblems` refuses a text element in a label, and the HUD check reads the generic
  E icon for one. Why: the importer rasterises shapes only; nothing warns.
- **A label drawn only in black and greys needs a light ground on a dark HUD.** The labels' black outlines vanished on
  the navy ring backing; each skill slot now has a light badge (`Hud.DressSkillSlot`), and the cooldown's seconds are
  white with a black outline so they read over both the badge and the dark sweep. Why: a greyscale picture has no
  colour to separate it from a dark ground — its contrast is all it has.

### The dictionary — four caveats and three rules (v0.16.5, the `dictionary` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`.

- **A full-screen overlay on the title stays under the debug toggle** unless it has its own `CanvasLayer`. The
  dictionary covered the title but the DBG button showed on top: `DebugManager` is an autoload `CanvasLayer` (layer 1),
  and a `Control` child of the scene draws on layer 0 whatever its sibling order. The dictionary's layer is 90: above
  `DebugManager`, under the pause menu's 100.
- **The default theme's `Panel` is translucent.** The title's painting showed through the dictionary's text. Put an
  opaque `ColorRect` under a full-screen panel in the default theme.
- **A `SplitContainer` splits in the middle even when only one side expands.** The words got half the pane and an empty
  numbers tree the other half. For a fixed share, use a `VBoxContainer` with `SizeFlagsStretchRatio` (words 2.2, numbers
  1), or set `SplitOffset` explicitly.
- **Rule: a `RichTextLabel` with BBCode reads `[` in content as a tag.** Escape shown text with `[lb]`
  (`DictionaryScreen.Esc`).

### Building the ten VK maps with art, and a tidy editor — five caveats (v0.14.6, the `vk-maps` and `object-library` sessions, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`, `fableland-map-editor-objects`, `fableland-maps`.

- **A `Label` with `ClipText` and no width flag shrinks to nothing in an `HBoxContainer`:** the top
  bar's map name vanished. A label that must show gets its text's width or an expand flag / minimum
  width: with clipping on, its minimum width is 0, and a box gives it only its minimum.

### The object library and the paint-program editor — ten caveats (v0.14.5, the `object-library` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-map-editor-objects`.

- **This project's panel style is see-through,** by design for the docked strips: a panel floating
  over the canvas (hover preview, variant strip) gets its own opaque `StyleBoxFlat`
  (`ObjectPalettePanel.Opaque()`), or it is unreadable over the map.
- **A `TopLevel` control floats a panel from inside a container:** containers skip it in layout,
  it still hides with its parent; size it with `ResetSize()` + `GetCombinedMinimumSize()`, then set
  `GlobalPosition`.
- **Godot's tooltip delay is one project-wide setting** (`gui/timers/tooltip_delay_sec`) for the
  whole game's UI: the editor's "name after 2 s" is its own label (`HoverName`), and a control that
  uses it sets no `TooltipText` (or Godot's tooltip shows first, at 0.5 s).
- **A plain Button can be a drag source:** `SetDragForwarding(Callable.From<Vector2, Variant>(…), new
  Callable(), new Callable())`; the drop target overrides `_CanDropData` / `_DropData`, and
  `NotificationDragEnd` clears the drag ghost.
- **Icons without imported files:** `Image.LoadSvgFromString(svg, 2f)` → `ImageTexture` renders an
  SVG at runtime; rasterise at 2× and cap the drawn size with `icon_max_width` so it stays sharp.
- **Place a `PopupMenu` beside a control with `GetScreenTransform()`,** which includes the window's
  stretch; `GlobalPosition` does not, and the menu lands off by the stretch factor.

### The map editor's Objects mode, the collider studio and moving parts — ten caveats (v0.14.3, the `map-objects` session's phases 2–5, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-map-editor-objects`, `fableland-realm-art`.

- **A word-wrapped Label in a container with no width runs away in height** (the studio's canvas
  came out 7,529 px tall): give every autowrap Label a minimum width or a parent that fixes one;
  wrapping at width 0 puts each word on its own line.
- **`SetAnchorsPreset(FullRect)` keeps the offsets:** a Control made in code is still 0 × 0 after
  it. Use `SetAnchorsAndOffsetsPreset`.
- **Frame a view on its first draw with a real size,** not in `_Ready` (nor deferred): the size is
  0 until layout runs.

### A `PanelContainer` takes its size when it enters the tree — centre a dialog with a `CenterContainer` (v0.13.6, the save book's overwrite question; found in the first window capture)
- **Symptom:** the overwrite question showed in the top-left corner in the first window capture;
  the headless check passed.
- **Rule:** centre a dialog with a `CenterContainer` the size of its stage, and check its place
  in the check (`SaveBookCheck` asserts the panel's middle).
- **Why:** the container sizes its child as soon as it sorts it, before code after `AddChild`
  can listen: a `Resized` handler connected after `AddChild` never runs.

### An `OptionButton` widens to its longest entry (v0.13.4, testing-mode, the Testing screen; designed around)
- **Symptom (avoided):** `fit_to_longest_item` is on by default, so a dropdown of 47 map names
  ("… · Wulin · claim, protect, destroy, slaughter") sets its column's minimum width to the
  longest — wider than the window.
- **Rule:** in a column, `FitToLongestItem = false`, `ClipText = true`,
  `TextOverrunBehavior = TrimEllipsis`, `SizeFlagsHorizontal = ExpandFill`
  (`TestingSetupController.NewOptions`).
- **Why:** a container sizes a column by its children's minimum widths, and that default makes
  the longest entry the dropdown's minimum.

### A `SpinBox` rounds its value to its step — a 0.05 step turned gravity ×0.64 into ×0.65 (v0.13.4, testing-mode, the Testing screen; found in a capture)
- **Symptom:** the Void Frontier's gravity, set to 0.64 (two gates won: 0.8 × 0.8), showed as
  0.65 in the Testing screen; the next edit of any field would have saved 0.65.
- **Rule:** a box's step is its precision. Give a value the precision it really takes (the
  gravity ladder: three decimals, step 0.001) and move the arrows by `CustomArrowStep`. Read a
  shown setup back from the controls in the check (`TestingSetupController.ReadBack`): showing
  must not edit.
- **Why:** the same lesson as the map dialog that could not show "*" (v0.10.7): a control that
  cannot hold a value changes it silently on the next Apply.

### The debug overlay's DBG / SKIP / TEST column covers a page's right edge (v0.13.4, testing-mode, the Testing screen; found in the first capture)
- **Symptom:** the first capture of the Testing screen had DBG*, SKIP and TEST over its third
  column's dropdown arrows and the backpack's Enchanted box.
- **Rule:** a full-screen page built while DEBUG may be on leaves the right ~76 px free (the
  buttons sit `BtnW + BtnMargin` = 66 px from the edge, centred vertically).
- **Why:** the debug buttons are an overlay drawn over every scene, so a page cannot lay itself
  out around them.

### A face loaded with mipmaps has no `ResourcePath` — a check reads the path from the HUD (v0.12.29, mugshots)
- **Rule:** `Mugshots.Load` builds mipmaps at load (a face is 256 px, drawn at 84 px and at
  36 px; import settings are git-ignored, KNOWLEDGE v0.11.4), which makes the texture an
  `ImageTexture` with no path. Checks compare `Hud.PortraitPath` / `Hud.SwitchFacePath`,
  never `Texture.ResourcePath`.
- **Why:** headless there is no image to read, `Load` returns the plain imported texture, and
  a check on `ResourcePath` would pass in every headless run and describe nothing the window
  shows.

### An autowrapping `Label` in a flow or box container collapses to one letter per line (v0.12.10, the plantation panel)
- **Symptom:** "Nothing plantable in the backpack…" inside the plot row's `HFlowContainer` ran
  down the screen one character per line and pushed the panel off it (seen in a `--shots`
  capture; headless checks passed). A wrapping label has no minimum width of its own, and a
  flow or `HBoxContainer` gives each child only its minimum.
- **Rule:** put a wrapping `Label` where its parent hands it a width — a `VBoxContainer` row,
  or give it `CustomMinimumSize.X` / `SizeFlagsHorizontal = ExpandFill` in an HBox. Look at a
  new panel in a window (`-- --shots=dir` on the recruit check) before calling it done.

### Godot 4.3+ names a physical key "E - Physical", not "E (Physical)" (v0.12.9, controls card)
- **Symptom:** the shelter's prompt read "[E - Physical]". Looking further: since v0.12.5 every
  line of the pause menu's controls card and the countdown's key line read "Space - Physical",
  "J - Physical / Left Mouse Button" — `ControlsCard.KeysOf` stripped only " (Physical)", the old
  format, and the new one passed through.
- **Rule:** name a key for the player through `ControlsCard.KeysOf` / `FirstKeyOf` (they strip
  both forms) — never `InputEvent.AsText()` directly.
- **Why:** the engine's text for an event is for the editor, and its format changed between
  versions without any error; only a check that reads the words (the recruit check now does)
  notices.

### The shelter's UI is the `Ui` layer, not the root (v0.12.9, reference)
- `Shelter.tscn`'s root is a `Node2D` now (a room with a camera). A `Control` added to it would
  scroll with the room: add panels to `Ui` — `ShelterController.ShowPanel` does, and freezes the
  walker while the panel shows. Dialogs go there too.

### A negative `line_spacing` on a wrapping, line-limited Label hides its last line (v0.10.7, map browser)
- **Symptom:** card names use `AutowrapMode` with `MaxLinesVisible = 2`. With a
  `line_spacing = -1` theme override to tighten them, every two-line name drew its first line
  ending in an ellipsis and left the second line blank; the label was still two lines tall.
- **Rule:** no negative `line_spacing` on an autowrapped Label that limits or trims its lines.
  To tighten lines, change the font size or the font's own spacing instead.
- **Why:** the Label decides how many lines fit by adding `line height + line_spacing` per
  line and comparing against its height; with a negative spacing the last line misses by a
  pixel, so it believes one line fits — and trims that one.

### Literal log brackets must not pass through the BBCode parser (v0.10.4, debug-log viewer fix)
- **Symptom:** key 5 opened a viewer with the correct line count but no readable entries, because each entry contained bracketed timestamps and categories such as `[12:34:56] [SYSTEM]`.
- **Rule:** render diagnostic text with `RichTextLabel.AddText` plus API-applied colors, or escape every literal bracket; do not feed structured log lines directly into BBCode.
- **Why:** bracketed identifiers are ordinary log data, but BBCode interprets them as formatting tags and can consume the visible text.

### Debug roster selection must relinquish GUI focus even for the already-active body (v0.10.4, BA input fix)
- **Symptom:** choosing Pixolotl from the debug roster could leave its overlay/focused button
  active when Pixolotl was already the current body, so the next mouse press was consumed by UI
  instead of acting as a basic attack.
- **Rule:** selecting any roster entry while in an Arena closes the roster and releases button
  focus, regardless of whether a body replacement was required.
- **Why:** a selection can be meaningful without causing a swap. Input ownership must still
  return to the combat scene in both outcomes.

### Folding a UI panel means resizing its anchored offset, not just hiding its content (v0.6.9, MapEditor UX fixes)
- **Symptom:** the map editor's Layers/Palette side panel and Tools rail are fixed-size
  `PanelContainer`s anchored by `Offset*`; hiding a child `Control` inside one (`Visible = false`)
  collapses the *content*'s layout footprint, but the parent panel's own anchored rect is
  unchanged — the empty panel background still sits over the canvas and (being added after
  `GridView` as a sibling) still intercepts clicks meant for it (KNOWLEDGE v0.2.4's "background
  eats clicks" trap, one level up).
- **Rule:** a fold toggle must do both: `content.Visible = !folded` AND shrink the panel's own
  `Offset*` on the dimension that matters (`OffsetBottom`/`OffsetTop` for the horizontal top/status
  bars, `OffsetRight` for the left rail) down to a small header-only constant, restoring it when
  unfolded. For the right panel's two independent sections (Layers, Palette — see next point),
  the panel only narrows once **both** are folded, since either one alone still needs the full
  width for its own content.
- **Also fixed alongside:** the Layers and Palette panels used to share one unbounded
  `VBoxContainer` — the Layers properties sub-panel (~14 rows) could grow tall enough to push
  Palette off the bottom of the screen with no way to reach it. They're now two independent
  `ScrollContainer`-wrapped sections with `SizeFlagsVertical = ExpandFill`, each foldable on its
  own, so one section's height never depends on the other's content.

### Mac trackpad two-finger scroll arrives as `InputEventPanGesture`, never a wheel `InputEventMouseButton` (v0.6.9, MapEditor UX fixes)
- **Symptom:** the map editor's zoom only handled `InputEventMouseButton` `WheelUp`/`WheelDown` —
  a real scroll wheel worked, but a Mac trackpad two-finger swipe produced no zoom at all, because
  Godot reports trackpad pan gestures as a distinct `InputEventPanGesture` (with a `Vector2 Delta`),
  not a mouse-wheel button event.
- **Rule:** handle `InputEventPanGesture` alongside the wheel case in the same `_GuiInput`; use
  only the vertical `Delta.Y` component (horizontal swipe is left alone — no trackpad-pan feature
  exists) and convert it to the same `ZoomFactor`-per-step curve the wheel/keyboard shortcuts use
  (`GridView.HandlePanGesture`) so all three zoom inputs feel consistent.

### A bare-key InputMap action swallows every modifier-combo on the same base key — check combos first (v0.6.7, caught in review)
- **Symptom:** `Ctrl+V` (paste, `mapedit_paste`) did nothing in the map editor — it switched to
  the Move tool instead. `mapedit_tool_move` is bound to bare `V`, and `_UnhandledKeyInput`
  checked the tool actions before the clipboard actions. `InputEvent.IsActionPressed` defaults
  to **non-exact modifier matching**, so a `Ctrl+V` event also satisfies the bare-`V` action;
  first match returned and paste was unreachable. Silent — no error, the key just "did the
  wrong thing."
- **Rule:** in any first-match-wins action dispatch chain, check **modifier-combo actions
  before bare-key actions sharing the same base key** (and supersets before subsets — the same
  reason `mapedit_redo` Ctrl+Shift+Z is checked before `mapedit_undo` Ctrl+Z). Audit for base-
  key collisions whenever a new action is added to a dispatch chain: grep the [input] section
  for the same `physical_keycode` appearing with and without modifiers.
- **Why:** non-exact matching is Godot's default so that extra held modifiers don't break
  gameplay actions; in an editor-style shortcut chain that default inverts into a shadowing
  hazard. **Related transcription gotcha from the same review:** don't hand-derive Godot `Key`
  enum values for numpad keys — the block is KP_MULTIPLY 4194433, KP_DIVIDE 4194434,
  KP_SUBTRACT 4194435, KP_PERIOD 4194436, KP_ADD 4194437, then KP_0..KP_9 from 4194438;
  a miscounted `4194440` (KP_2) shipped as "KP_SUBTRACT" and only a reviewer's enum
  cross-check caught it (no toolchain = no runtime to notice a dead binding).

### The HP bar is block-based (25 HP/block) and renders via a custom Control._Draw(); HpChanged now carries 4 args (v0.6.7)
- **Why:** the old `ProgressBar` couldn't show shield (sky blue) or temp HP (green) as
  distinct segments alongside normal HP (red). The new `HpBlockBar` Control draws blocks
  via `_Draw()` with three stacked coloured segments within the same bar, matching the
  Overwatch/LoL convention of one bar that shows all HP types at a glance.
- **Rule 1 — `HpChanged` is now `Action<float, float, float, float>` (curHP, maxHP,
  shield, tempHP).** Any code that subscribes to `CharacterController.HpChanged` must
  accept 4 arguments, not 2. Use `NotifyHpChanged()` to fire it — don't invoke
  `HpChanged` directly.
- **Rule 2 — Shield is a virtual property on the base (`public virtual float Shield => 0f`).**
  Characters that have a shield (PumpKing) override it and call `NotifyHpChanged()` on
  every shield change. The HUD reads `.Shield` uniformly regardless of which character
  is active.
- **Rule 3 — TempHP lives on the base (`public float TempHP { get; protected set; }`)**
  and is absorbed by the base `AbsorbDamage` before shields. Subclasses that override
  `AbsorbDamage` must call `base.AbsorbDamage(damage)` first so TempHP absorbs before
  their own shield. TempHP is cleared in `Die()` and `Respawn()`.
- **Rule 4 — `HpBlockBar` uses `Size` from its Control rect (set by the scene's
  `offset_*` properties) and renders all blocks within that width.** The block count
  = `ceil(max(MaxHP, curHP+shield+tempHP) / 25)`. Each block is a fixed fraction of
  the total width with a 2px gap; block dividers are drawn as vertical lines on top.
- **Rule 5 — the `HpBlockBar` C# type replaces `ProgressBar` in `Hud.cs`.** The
  `Hud.tscn` node changed from `type="ProgressBar"` to `type="Control"` with
  `script = ExtResource("12")` (`res://Scripts/HpBlockBar.cs`). The `HpLabel` is
  still a child of `HpBar` and overlays the drawn blocks.
- **Related files:** `Scripts/HpBlockBar.cs` (new), `Scripts/CharacterController.cs`
  (Shield/TempHP/NotifyHpChanged), `Scripts/PumpKing.cs` (override Shield,
  NotifyHpChanged calls), `Scripts/GameManager.cs` (4-arg handler), `Scripts/Hud.cs`
  (SetValues delegate), `Scenes/Hud.tscn` (Control with script ref).

### A full-screen background `Control` eats clicks meant for `_UnhandledInput` (v0.2.4)
- **Symptom:** on the Map scene the player token would not move — clicks never reached
  `MapController._UnhandledInput`.
- **Rule:** a `Control` (here a full-rect `ColorRect` background in a `CanvasLayer`) has
  `mouse_filter = STOP` **by default**, so it consumes the click as GUI input and marks it
  handled — `_UnhandledInput` then never fires, even though the ColorRect is in a
  `layer = -1` CanvasLayer behind everything. Set **`mouse_filter = 2` (IGNORE)** on any
  decorative/background Control (and on non-interactive `Label`s overlapping the play area)
  so world clicks pass through to `_UnhandledInput`. Only genuinely interactive controls
  (buttons, line edits) should keep STOP.
