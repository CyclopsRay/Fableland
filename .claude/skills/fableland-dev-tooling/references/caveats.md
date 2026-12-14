# Dev tooling: Fableland caveats

Part of the `fableland-dev-tooling` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### A picture of a beat needs the engine's own pace and a held moment — a caveat (v0.22.12, the `lives` agent of the `game-start` session: the fall's beat)

- **`fableland-dev-tooling` (captures) — a fall's beat is 1.2 s of game time, 0.15 s at a check's 8×.** A picture of
  it needs the engine's own pace (GameStartCheck's hearts walk runs at 1× with `--shots`) and a held moment: the
  beat's timers no longer run while the tree is paused (`CreateTimer(DeathBeatSeconds, processAlways: false)`; in a
  run nothing else pauses during a beat, the pause menu does not open there), so the capture pauses the tree around
  its shot. `GameStartCheck.Shot` now bounds its wait for a drawn frame (TestingCheck's rule: a hidden window draws
  none).

### A capture of the viewport has no cursor — a caveat (v0.22.11, the `hub` agent's revision, the `game-start` session: the hub's pictures)

- **A capture of the viewport has no cursor in it** (`fableland-dev-tooling`, captures). A picture that must show
  where the cursor is draws its own: `HoverAt` puts an arrow on a top `CanvasLayer` when `--shots` is given, and
  `NoCursor()` takes it away. Hold the pointer beside a small control's glyph, not on it (the arrow hid the "?").

### A cutter nobody runs rots — a caveat (v0.22.6, the `yard` agent of the `game-start` session: `Tools/realm_art/kh_objects.py castle`)

- **`fableland-dev-tooling`: a cutter nobody runs rots.** Symptom: `kh_objects.py castle` died with `NameError:
  BACKGROUND`: v0.17.28 moved the dragon's numbers out of the script and took the constant with them; the kit was not
  cut again for two weeks. Rule: after editing a cutter, run it, and a re-cut of an unchanged sheet must leave `git
  status` clean (it does: the castle kit's 36 objects came out byte for byte).

### Art exported again is not seen until it is imported (v0.21.0, the `dynamic-water` session)

- **Symptom:** the dry-stone tier was made solid, exported, captured, and the capture showed the old one, sea-blue
  gaps and all; a wrong fix was nearly looked for.
- **Rule:** after any recipe writes a PNG, run `Godot --headless --path . --import` before a capture or a check that
  reads textures. A check that reads the SOURCE picture (`Image.LoadFromFile`, as `ForegroundCheck` does) sees the
  new file at once; the game does not.
- **Why:** a run draws `.godot/imported/*.ctex`; only the editor or `--import` remakes them.

### A session's worktree can be cut behind `main` (v0.20.1, the `dynamic-water` session)

- **Symptom:** this session's worktree started at v0.18.4 while `main`, the main checkout and origin were already at
  v0.19.2 (three commits of the realm bosses had landed minutes before); `VERSION` in the worktree said 0.18.4.
- **Rule:** before the first edit, `git rev-parse main HEAD`. When the branch has no commit of its own,
  `git merge --ff-only main`, then `--import` and build again (new art, new scripts). Then read `VERSION` in every
  worktree as v0.10.11's caveat says: the next free number here was a line of its own, v0.20.
- **Why:** a branch cut behind main builds on old code and lands as a merge; fast-forwarding an empty branch costs
  a minute.

### An owner's choice committed on a side branch never landed: two commits took one version number (v0.18.4, the `kh-traps` session's project review)

- **Symptom:** the owner chose the compact copies of four Vanilla Kingdom maps on 2026-12-01. The choice was committed
  as v0.15.1 `4081caa` on `claude/vanilla-kingdom-map-variants-8593bf`, but main took a different v0.15.1 the next
  morning (`344ba97`, GPT Image), and for ten days the run dealt both versions of each map (fourteen VK maps for the
  owner's ten) while `HANDOFF.md` listed the choice as still open.
- **Rule:** before landing a version, and in every project review, list what main lacks (`git branch --no-merged main`)
  and read each branch's last commit: a versioned commit there is a change that never landed, not history. A version
  number is taken once: when two branches claim it, land one and renumber the other.
- **Why:** a version already in `Migration.md` and on the HUD looks landed, so nobody looks for the branch that also
  claims it; only `--no-merged` shows what main does not have.

### Liquids — six caveats (v0.17.30, the `liquids` session: the Hollow Yard's lava as particles and pools)

> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-liquids-shaders`, `fableland-maps`.

- **A capture is the window's pixels; `GetViewportRect()` is the project's size.** Symptom: LiquidCheck's whole-yard
  pictures showed only the top-left corner of the map, zoomed: the camera's fit and the cut were reckoned in the
  viewport's rect (1152 × 648, the project's size under its stretch), but `GetViewport().GetTexture().GetImage()` at
  `--resolution 1920x1080` is 1920 × 1080. Rule: cut a capture in the image's own pixels, scaling by
  `image.GetWidth() / GetViewportRect().Size.X`. Why: under a stretch mode the camera lives in the project's size and
  the render in the window's.

### Cleopastar's review fixes — seven caveats (v0.15.9, the `cleo` session, landed; from the v0.15 review)
> Part of a mixed section: the rest of its caveats are in `fableland-kits-combat`, `fableland-sub-realms`.

- **A merged branch's new art needs `--import` in the worktree before checks** ("No loader found" for
  Pomegraknight's new seed sprites until imported).

### Pixolotl's Shift as a tape of the field — eight caveats (v0.15.6, the `pixo-rewind` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-kits-combat`, `fableland-sub-realms`.

- **Saving a frame takes longer than a frame: film with `--fixed-fps 60`, and press buttons at the
  start of a tick (capture tooling).**
  - *Symptom:* a tool that saved a PNG every second tick filmed a 1.5× rewind as a 5× one (2.88 s
    of tape in 32 counted ticks), seeds "landed" in a third of their flight, and one Tab in three
    was never seen.
  - *Rule:* run a filming tool with `--fixed-fps 60` (before the scene path), so each frame is one
    physics tick whatever the save costs; press a button only right after
    `await ToSignal(tree, PhysicsFrame)`, never right after awaiting `FramePostDraw`.
  - *Why:* a 50 ms save makes the engine run up to eight physics ticks in the next frame, and a
    press made in the draw phase is stamped with a process frame that is already over.

### The object library and the paint-program editor — ten caveats (v0.14.5, the `object-library` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-hud-ui`, `fableland-map-editor-objects`.

- **`timeout` does not exist on macOS** (no GNU coreutils): `timeout 280 Godot --import` printed
  nothing useful and the new scripts got no `.cs.uid`. Background the command and read its exit code.
- **A new script's `.cs.uid` is written by `--import`, not by running a scene:** run
  `Godot --headless --path . --import` before committing a new script.

### The map editor's Objects mode, the collider studio and moving parts — ten caveats (v0.14.3, the `map-objects` session's phases 2–5, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-hud-ui`, `fableland-map-editor-objects`, `fableland-realm-art`.

- **A new script's `.cs.uid` is written on its first import, and the repo tracks them:** two
  branches that each import a new script get different ids (an add/add conflict at the merge).
  Commit the uid with the script; on a conflict take the side that landed first (scenes here name
  scripts by path, so the id is not referenced).

### A copied `.godot` is not an import (v0.14.2, checking a branch in a scratch checkout)
- **Symptom:** a scratch worktree given another worktree's `.godot` folder failed the content check
  with 311 problems: "No loader found for resource" on every ground texture, the fighter scene not
  loading, the Playtest spawning nobody. Its `dotnet build` "succeeded" in 3 s, because
  `.godot/mono/temp` held the other checkout's compiled code.
- **Rule:** in a new checkout run `Godot --headless --path . --import` once (40-QA.md); never seed it
  with another checkout's `.godot`. If you ever do, delete `.godot/mono/temp` and Rebuild.
- **Why:** the `*.import` sidecars are git-ignored, so a new worktree has none: without them Godot
  knows no importer for its pictures, whatever the cache holds.

### A viewport capture has no alpha — convert it before blending into it (v0.13.5, the title page's check; found in a capture)
- **Symptom:** the spiral cursor painted into the zone-6 screenshot came out as a gold square.
- **Rule:** `Convert(Image.Format.Rgba8)` both the capture and the overlay before `BlendRect`.
- **Why:** `GetViewport().GetTexture().GetImage()` is RGB8; converting the overlay to the
  capture's format threw its alpha away.

### `open -W … > file` records nothing — use `open --stdout` (v0.13.0, vk-foes, capture tooling)
- **Symptom:** a staged capture's `print` lines never reached the log the command was
  redirected to; the app's output goes to the launch service, not the shell.
- **Rule:** `open -g -n -W --stdout <file> --stderr <file> --env … -a /Applications/Godot_mono.app
  --args …`. For a clip, add Godot's `--write-movie <dir>/f.png --fixed-fps 30`: every frame
  is written at a fixed step, whatever the machine is doing.

### Crop a capture around where the body was drawn, not the middle of the screen (v0.12.25, checks)
- **Symptom:** one picture in twenty-six of the Shift rewind was empty. She jumps several
  metres inside her own `_Process`; the picture's camera was still where she had been.
- **Rule:** after `FramePostDraw`, crop around `body.GetGlobalTransformWithCanvas().Origin`.
  Then scan the saved frames for one without the body's colours before showing them.
- **Why:** moving the camera at `FramePreDraw` did not cure it (not understood); the crop
  does not depend on when the camera moves.

### "Same picture" has a cheap proof: capture before, capture after, compare the pixels (v0.12.23, scale-64)
- **Symptom:** a change that must not move anything (units, the grid, a refactor of the map
  builder) cannot be reviewed by reading 300 files.
- **Rule:** run `MapScreenshot` (every map, four views), `SceneShots` on a fight, the
  shelter's `--shots` and the effects gallery before the change and after it, at the same
  resolution, and diff. All 180 map pictures were identical to the pixel; the effects'
  strokes at half width showed at once.
- **Why:** the check suites assert what plays, not what is seen.

### Tooling for a staged capture: three small things (v0.12.16, reference)
- **A `_Draw` that is no longer asked for keeps its last picture.** Setting
  `ShowDebugRanges = false` on a fighter left her aim arc in every screenshot until
  `queue_redraw()` was called once.
- **GDScript reaches a C# node's `[Export]` members and public methods**, so an
  out-of-project stage script can run the real Arena on any map: set `DebugCombatMapPath`,
  `DebugMission`, `PreCombatCountdownSeconds` (a long grace period: nothing spawns while you
  compose) before `add_child`, press the `DBG` button to swap the fighter, hide
  `/root/DebugManager`. `Docs/Art/StyleExploration/vkb/stage_slice.gd` is the worked example.
- **`open -g -n -W -a Godot_mono.app` can fail once with error -600** (LaunchServices); the
  same line works on the second try. And a worktree-isolated agent shell may refuse a
  heredoc as "too complex": put the script in a file and run that.

### Tooling: a copy of `HEAD` for a baseline needs the git-ignored `.import` files (v0.12.11)
- **Symptom:** `git archive HEAD | tar -x` plus a copied `.godot`, then the boss check: "No
  loader found for resource: …png", and every PumpKing scene failed to load.
- **Rule:** copy every `*.import` from the checkout too; then `dotnet build` and run.
  - That gives the baseline count without a second worktree.
  - The baseline here is **192** at v0.12.7.

### zsh does not split an unquoted variable (v0.12.4, tooling)
- **Symptom:** a mutation run did `FILES="a b c"; for f in $FILES; do cp …`. zsh made it one
  word, so the backups failed, the `&&` chain stopped before the mutants were applied, and the
  run passed on the real code.
- **Rule:** in zsh use an array: `files=(a b c); for f in $files`, with `${f:t}` for the base
  name. Count the backups before you mutate.

### Tooling: a script named `inspect.py`, a `SceneTree` script's first frame, `timeout` on macOS (v0.11.7, tooling, reference)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`.

- In a `-s` SceneTree script, `_initialize` runs before the root is in the tree
  ("Playback can only happen when a node is inside the scene tree") — `await process_frame`
  first. macOS has no `timeout`; cap a spike with `--quit-after <frames>`.

### Capturing a staged fight: three things that wasted a run each (v0.11.6, tooling)
- **The debug arena's authored body is Pixolotl**, not Pomegraknight: the first fight sheet
  was bubbles. `GameManager.DebugSwapProtagonist("Pomegraknight")` works only in debug
  mode; a tool turns it on the way a user does (find the overlay's `DBG` button, emit
  `pressed`), swaps, and turns it off.
- **Foes placed beside the player walk onto her within 0.4 s** and raise their own spawn
  pops: stage fresh ones before each shot, wait out the pop (0.36 s), then swing.
- **To catch a two-frame flash,** await `RenderingServer.FramePostDraw` in the frame the cue
  is seen, and read the viewport then. `open --stdout file --stderr file` gets a windowed
  run's log.

### Capture tooling: the debug overlay is in the picture, and a tool that opens the Map starts a run (v0.11.4, reference)
- `DebugManager` is an autoload `CanvasLayer`; its `DBG` button is in every screenshot
  unless the tool hides it (`DebugManager.Instance.Visible = false`).
- Instantiating `Scenes/Map.tscn` starts a run if none exists. A tool that does it must set
  `SaveGameService.DirectoryOverride` to a scratch folder first and put it back
  (`OverworldArtDemo.ShootRealMap`), exactly as the run check does.
- A windowed capture can be given a scratch home so that not even `debug_log.txt` lands in
  the real `user://`: `open -g -n -W --env HOME=/scratch/dir -a /Applications/Godot_mono.app
  --args --path "$PWD" --log-file /abs/log …`. `--log-file` is how to read a run started
  with `open`, which has no stdout.
- Docs images sit inside the project, so Godot imports them. A `.gdignore` in the folder
  (`Docs/Art/Overworld/captures/`) keeps them out.

### Never launch Godot from the Anaconda python: an x86_64 parent starts it under Rosetta, and the checks hang (v0.11.2, tooling)
- **Symptom:** a script running the feedback check forty times (one deliberate breakage per
  run) stalled on the first: Godot printed its banner and then sat at 0 % CPU until the
  timeout. The same command typed in the shell took 17 s. The unmutated check hung the same
  way, with output piped or sent to a file, with a clean environment, even through `zsh -c`.
- **Cause:** `python3` on the PATH is Anaconda's, an **x86_64** binary on an arm64 Mac. A
  universal binary launched by a translated process is started in the parent's architecture,
  so Godot ran under Rosetta and never got its (arm64) .NET runtime going.
- **Rule:** drive headless Godot from the shell or from `/opt/homebrew/bin/python3` (arm64;
  `python3 -c "import platform; print(platform.machine())"` tells you which you have), or
  prefix the command with `arch -arm64`. `dotnet build` is unaffected.
- **Also:** a script that edits sources and restores them in a `finally` must be stopped
  with SIGINT *sent to the python process* — `pgrep -f script.py` also matches the shell
  wrapping it — or the file under test is left broken. After any interrupted run, check
  that every pattern the script replaces is back before building.

### An arena adopts the first node in group `player` — open one in the frame you free another and it gets a dying player (v0.11.0, capture tooling)
- **Symptom:** a windowed capture of twelve arenas: the first looked right, the other eleven
  showed sky and far hills and nothing else — no ground, no fighter. The headless run check,
  entering all 45 maps, passed.
- **Cause:** the tool freed an arena and instantiated the next in the same frame.
  `queue_free()` is deferred, so the new arena's `_Ready` found the OLD arena's player first
  (`GetFirstNodeInGroup("player")`), put *it* on the spawn and set *its* camera's limits; the
  new arena's own body stayed at the scene origin with an unlimited camera, looking at empty
  sky. The check waits three ticks between arenas.
- **Rule:** one arena in the tree at a time; let a frame pass after freeing one. In the game
  this cannot happen — a scene change frees the old scene before the new one enters.
- **Why it is here:** the picture said "the maps are broken"; the assertion beside it ("the
  player stands inside the map, on the floor") said they were not. A screenshot is evidence
  of what the tool did; it takes a check to say what the game does.

### The version number was already taken by uncommitted work next door (v0.10.11, hand-off)
- **Symptom (caught before the bump):** this branch was cut from v0.10.9 and would have become
  v0.10.10. A sibling session worktree (`game-map-editor-ui-b1ced6`) already held an
  **uncommitted** v0.10.10 — "a fighter swims in every soft volume" — touching the same
  `CharacterController.cs`. Two different builds with one version string merge without a
  conflict on the version files (identical edits), which is exactly the v0.6.8 trap.
- **Rule:** before bumping, look at `VERSION` in every worktree (`git worktree list`), dirty
  ones included — uncommitted work has a number too. Take the next free one; a skipped
  number is harmless. This branch is **v0.10.11**.
- **When the two meet** (written in v0.10.11): the swimming work reads
  `Input.IsActionPressed("move_down")` and `InputDefaults.MoveUp` directly inside
  `CharacterController._PhysicsProcess`. Route both through `Controls`
  (`ControlAction.MoveDown`, and `ControlAction.MoveUp`, which exists for this) — otherwise
  the player's W and S keys swim the boss.
- **They met in v0.11.1.** The swimming work never became a v0.10.10 of its own: it was
  merged onto v0.11.0 and is **v0.11.1**, which is the tag its rules and caveats carry in
  this file and in the GDDs. Both reads go through `Controls`; the guard on `MoveUp` is gone
  because `PlayerControls` now registers the action itself; and the boss check has a stage
  for exactly this sentence (see the first caveat above).

### A fresh worktree has no import cache — and `$?` after a pipe is the pipe's (v0.10.8, reference)
- **Symptom:** in a brand-new session worktree the headless content check printed 124
  `SpriteSlot does not load as a texture` lines for art that is in the repository, and the
  wrapper line still said `exit=0`.
- **Rule:** `.godot/` (the import cache) is per checkout and git-ignored, so the first thing
  to run in a new worktree is `Godot --headless --path . --import` (about half a minute),
  then `dotnet build`, then the content check — not "only after repainting art". And read
  the check's own exit status: `Godot … > log 2>&1; echo $?`. `Godot … | tail; echo $?`
  reports `tail`'s, which is always 0.
- **Why:** a missing cache looks exactly like 124 broken assets, and a green exit code from
  the wrong process is worse than no exit code.
- **And (v0.13.5, the title page):** art added **after** `--import` is not imported either: a
  headless run then printed "No loader found for resource: …icon_settings.svg". Run `--import`
  again after adding art.

### Driving the map editor from a script: what reaches it and what does not (v0.10.8, reference)
- Extends the v0.10.7 note below on out-of-project `SceneTree` scripts and scratch `HOME`.
- GDScript cannot set a C# static (`EditorLaunch.MapId`) or call `MapPlaytestController`'s
  C# API. Enter the editor the way a user does: load `MapBrowser.tscn` under the scratch
  `HOME`, find the card's **Open** button in the tree and emit `pressed`.
- Mouse: `root.push_input(event, true)` takes viewport coordinates directly (no hi-dpi or
  stretch arithmetic). With the canvas at its opening pan and zoom, world pixels are screen
  pixels, so cell (x, y) is clicked at `((x + 0.5) * 64, (y + 0.5) * 64)` — keep test tiles
  clear of the panels (roughly cells 3–12 across, 1–6 down at 1152×648).
- Keys: `Input.parse_input_event`, not `push_input` — the Playtest polls
  `Input.IsPhysicalKeyPressed(Escape)`, which only the Input singleton feeds. `Cmd` is
  `meta_pressed` on macOS for the `command_or_control_autoremap` actions.
- Read results from what the user sees and what is saved: status-bar labels and the map file.
  Match labels by an exact prefix (`"Nudge:"`) — a map *named* "Nudge E2E" answers to
  `"Nudge"` first. Launch with `--debug-collisions` to see colliders in the Playtest and in
  `MapScreenshot.tscn`; the latter only reads `res://Maps`, so lend it a copy and remove it.

### A commit in a session worktree is not in the checkout the game is run from (v0.10.7, "the new maps weren't loaded")
- **Symptom:** v0.10.6 — five realm tile sets and maps — was committed on a session branch in
  its own worktree under `.claude/worktrees/`. The game is launched from the main checkout,
  on another branch, which never received that commit: the developer saw only their old maps
  and no realm selector, and the next session spent its first half-hour finding the work.
- **Rule:** a hand-off for work done in a worktree states (a) the branch and the worktree
  folder it is on, (b) that the main checkout does **not** have it, and (c) how to see it:
  open that worktree's folder as the Godot project, or merge the branch into the branch that
  is actually run. Before debugging "my change is not in the game", run `git worktree list`
  and compare `VERSION` in the folder being launched — the version label top-left in game
  says which build is on screen.
- **Why:** a worktree is a different folder with its own `res://`; "committed" answers "is it
  saved", not "is it where the game starts from". `user://` (saved maps, save slots) is the
  opposite: one folder shared by every checkout, so a test run from any worktree reads and
  writes the developer's real maps.

### Testing anything that writes to `user://`: use a scratch `HOME`, and mind hand-made JSON (v0.10.7, reference)
- `user://maps` holds the developer's real maps and is shared by every checkout. On macOS
  Godot derives `user://` from `$HOME` (`XDG_DATA_HOME` and `CFFIXED_USER_HOME` are ignored),
  so `HOME=/scratch Godot --path . …` or `open … --env HOME=/scratch --args …` runs against an
  empty save folder; copy the real `maps/` folder in to rehearse on real data
  (`Docs/Instructions/40-QA.md`). Confirm with `OS.get_user_data_dir()` before pressing
  Create, Edit Copy, Clean up or Delete in a test.
- A UI can be driven and screenshotted without adding files to the project: run a GDScript
  `SceneTree` script that lives outside it (`Godot --path . -s /abs/script.gd -- args`);
  autoloads and the C# assembly load as usual.
- GDScript's `JSON.stringify` writes whole numbers as `60.0`, and `System.Text.Json` refuses
  that for an `int` property — a map file rewritten from GDScript loads as "not a map". Edit
  test map files with Python (or as text), not by parse-and-stringify in GDScript.

### Never commit a file that still contains conflict markers — and two machines both minting "v0.6.7" means the reconciling merge takes the next patch number (v0.6.8, merge cleanup)
- **Symptom:** the remote commit `17a896d "rebase merge"` (pushed from another machine) shipped
  KNOWLEDGE.md with literal `<<<<<<< HEAD` / `=======` / `>>>>>>> 3fc1517` lines committed into
  it — a rebase conflict was committed instead of resolved. The next merge then produced
  *nested* markers that no longer matched git's normal conflict shape. Separately, both
  machines had stamped their own commit "v0.6.7", so the version files collided silently
  (identical bumps auto-merge with no conflict, hiding that two different builds share a
  version string).
- **Rule:** before `git rebase --continue` / committing a conflict resolution, grep the tree
  for `^<<<<<<<`/`^=======$`/`^>>>>>>>`. When reconciling parallel work from two machines,
  the merge commit is a commit like any other: bump to the **next** patch version in all three
  spots (`VERSION`, `GameVersion.cs`, Hud `VersionLabel`) so each build string stays unique.
- **Why:** committed markers corrupt Markdown/docs quietly and make later merges ambiguous;
  duplicate version strings break the "which build is this?" contract the top-left HUD label
  exists to answer.
