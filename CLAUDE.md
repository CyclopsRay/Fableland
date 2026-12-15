# CLAUDE.md — Fableland (Godot 4.7 / .NET C#)

The Godot port of **GloryOfFableland** (Unity). A 2.5D arena fighter; the current
playable vertical slice stars **Pomegraknight**. Full plan, controls, and file map
live in `Migration.md` (see §0 for the delivered prototype).

## Read first — every session
- **`KNOWLEDGE.md`** — the engineering conventions, the always-read core. **Read it before
  writing or changing code.** The caveats learned from past bugs live, since v0.18.2, in
  seventeen topic skills under `.claude/skills/fableland-*/`, listed at its end: load the ones
  your task touches (Claude Code also loads a skill when a task matches it) so you don't repeat a mistake we've already hit and fixed.
  A cited "KNOWLEDGE v0.x.y" is found by its tag: `grep -rn 'v0.x.y' .claude/skills/`.
- `Migration.md` §0 — what's built, how to run (Godot 4.7 .NET, F5 → `Scenes/Arena.tscn`),
  controls, and how each simplification maps to the full port.
- **`Docs/Instructions/00-OVERVIEW.md`** — the studio operating manual: roadmap, golden
  rules, and the change workflow, with per-department docs alongside it (design,
  engineering, data/balance, QA, art/audio, production, merchandising). Follow its
  change workflow when adding any feature.
- **`Docs/Tech/T00-INDEX.md`** — the technical law: module dependency layers, contracts,
  extensibility rules, feature blueprints (RunState, foes, missions, items, save),
  and performance budgets. Read the relevant T-doc before building a new system.
- `Docs/IDEAS.md` — the design idea ledger (non-canon). New content ideas land there
  first and graduate into GDDs via the change workflow.
- **`Docs/Art/BeachTileSet.md`** — beach combat-map tile catalog, sprite provenance,
  footprints/effect areas, style lock, and the remaining terrain-atlas slicing work.
- **`Docs/Art/RealmStyleBible.md`** — every other realm's combat-map art direction (one
  medium per world), tile kits, arena grammar, and the rules a tile and a map must obey.
  Read it before adding a tile, repainting art (`Tools/realm_art/`) or composing a map
  (`Tools/realm_maps/`).
- **`Docs/Art/RealmRepaintPipeline.md`** — how a realm's art is made: the model paints, code
  cuts. §10 is the method for every realm (v0.13.2): an approved concept separated into
  standard layers, one Tripo run per layer, variants for substitution, live water as shaders
  (`WaterFx`). Read it before turning a concept into tiles or a map.

## Mandatory workflow
- **After fixing ANY bug, add a caveat to its topic skill** (symptom → rule → why): a `###`
  section tagged with the version, at the top of the matching file in
  `.claude/skills/fableland-<topic>/` (its `SKILL.md` says which file holds what; the topics are
  listed at the end of `KNOWLEDGE.md`, and a caveat that fits none starts a new topic skill).
  This is how future chats avoid re-making the same mistake — do not skip it.
- **Versioning:** bump the patch (+0.0.1) on **every commit**. Keep these three in sync:
  `Scripts/Foundation/GameVersion.cs`, the repo-root `VERSION` file, and the HUD `VersionLabel` in
  `Scenes/Hud.tscn`. The version renders top-left in-game.
- **Verify before committing.** The dev host may have no Godot/.NET toolchain, so at minimum
  check statically (brace/paren balance, `.tscn` resource paths resolve, `GetNode` paths
  match scenes). Remember static checks miss type/API-existence errors — do a real build
  when a toolchain is available (`dotnet build Fableland.csproj`; for map/tile work also the
  headless content check in `Docs/Instructions/40-QA.md` §(2); for bosses, kits, input, hit
  intake or slopes also the boss check, `res://Scenes/Bosses/BossFightCheck.tscn`; for a boss's brain or
  rules, the aggression dial (`Shared/BossAggression.json`, a story's `bosses.aggression`, a boss file's
  `boss.aggressionScale`) or BOSS PumpKing's throw also the boss aggression check,
  `res://Scenes/Bosses/BossAggressionCheck.tscn`; for the
  world pool, map generation, saves, the run flow or a shipped map also the run check,
  `res://Scenes/Run/RunWalkCheck.tscn` — it plays real runs and never touches `user://`; for
  Testing, the sandbox run, the run's save and exit doors or a mission's goal marks also the testing check,
  `res://Scenes/Testing/TestingCheck.tscn`; for a story (`StoryTable`, `Data/Balance/Stories`), the ship a run
  starts on, the map's landing, the new-game bubble, what a save holds of a fight (`CheckpointBeforeFight`, the
  arena's pause menu), the ship's whetstone and anvil, a story's shelter numbers (`blessing`, `hub`, `ship` in
  `Shared/Story.json`), a run's hearts (`RunState.Hearts.cs`, `lives.hearts`, a fall's return, the pause menu's
  restart) or the VOID's rule for a function node also the start check,
  `res://Scenes/Run/GameStartCheck.tscn`; for a shelter's stations or room, the sign of a stamina cost, the campfire's
  fire spirits, a hub's chest, the plantation's slots or a window's title and its question mark (`HelpMark`) also the
  recruit and shelter check,
  `res://Scenes/Run/RecruitShelterCheck.tscn`; for a fighter's movement or jump (`CharacterController`'s tick,
  `CharacterController.MoveFeel.cs`, a controls source, the jump and tolerance numbers of `Shared/Fighter.json`) also
  the move-feel check, `res://Scenes/Dev/MoveFeelCheck.tscn`; for the seagull, its spawn heights or
  `BaseFoe.FieldBounds` also the seagull check, `res://Scenes/Foes/SeagullCheck.tscn`; for a foe's variety (`variety` in
  `Data/Balance/Foes`, `BaseFoe.Vary`, the spawner) also the foe variety check, `res://Scenes/Foes/FoeVarietyCheck.tscn`;
  for the tsunami (`Scripts/Hazard/Tsunami*`, `MapEventRunner`, `ArenaEnvironmentController`'s storm,
  `Data/Balance/Hazards/Tsunami.json`, the wave's picture, `WaterFx`'s `surge`) also the tsunami check,
  `res://Scenes/Hazard/TsunamiCheck.tscn`; for soft-volume membership (the ground point: `SoftVolumeSet`,
  `GroundPointRule`, `Shared/SoftVolume.json`) or the overlap rule (`OverlapRule`, `MapDrawRank`, a soft volume's carry, a
  moving object's colliders, the windmill, the harbour's boats) also the overlap check,
  `res://Scenes/Dev/OverlapRuleCheck.tscn`; for the DBG collision overlay,
  the collider colours' table or how a map's colliders are built or tagged also the overlay check,
  `res://Scenes/Dev/CollisionOverlayCheck.tscn`; for the practice list or a shipped practice battle (`Data/Practice`)
  the testing check again; for the map editor's Playtest, its statistics window (`Scripts/UI/DamageStats`) or the
  training puppet also the playtest check, `res://Scenes/MapCreation/PlaytestCheck.tscn`; for a map's goal points,
  spawns or nests, a map builder, or how a mission draws its goal points (`CombatMapBuild.FreeGoalPoint`) also the
  goal-places check, `res://Scenes/MapCreation/GoalPlacesCheck.tscn`; for numeric files (`Data/Balance`), a kit's numbers or a
  body's `NumbersPath` also the balance check, `res://Scenes/Data/BalanceCheck.tscn`, and the numbers
  probe before and after a move, `res://Scenes/Dev/NumbersProbe.tscn`, whose two outputs must match; for
  the dictionary's entries (`Data/Dictionary`), a registry it covers, a numeric file or the viewer also the
  dictionary check, `res://Scenes/Data/DictionaryCheck.tscn`; for the HUD, a skill label, how a kit
  reports its cooldowns, the pointers at the screen's edge (`GoalPointers`) or the BOSS's look (`BossLook`) also
  the HUD check, `res://Scenes/Dev/HudCheck.tscn`; for the Kingdom of Horror's obstacles
  (`Scripts/Obstacles`, a Vine Zone, the shared pumpkin, a haunted plant's numeric file, span or pictures, a map that
  places a vine) also the obstacle check,
  `res://Scenes/Obstacles/ObstacleCheck.tscn`; for the soul, the spawner's kinds or a map's foe table also the soul check,
  `res://Scenes/Foes/SoulCheck.tscn`; for the Kingdom of Horror's designed maps (`Maps/kh_*.json`,
  `Tools/realm_maps/build_kh_maps.py`, their dressing) also the reach check, `res://Scenes/MapCreation/KhMapsCheck.tscn`; for 望月楼
  (`Maps/bm_wangyue_lou.json`, its builder, its pieces' landings in `Tools/realm_art/bm_objects.py`, the BM law) also the
  crossing check, `res://Scenes/MapCreation/WangyueCrossingCheck.tscn`; for
the liquids (`Scripts/Gameplay/World/Liquids`, a liquid's numeric file in `Data/Balance/Liquids`, a basin, a source such as
the Lava Dragon's pour, the Hollow Yard) also the liquid check, `res://Scenes/Liquids/LiquidCheck.tscn`; for the lava
machines (`lavaTrap`, `trapPlate`, their numeric files in `Data/Balance/Obstacles`, a kind or a map that places one) also
the lava trap check, `res://Scenes/Liquids/LavaTrapCheck.tscn`; for the shared liquid surface
(`Scripts/Presentation/Liquids`), a water effect (`WaterFx`, the generated sea), `spout`, a basin's `fill`, a soft
volume's `liquid`, the Toxic status or the Liquid Lab also the lab check, `res://Scenes/Liquids/LiquidLabCheck.tscn`;
for a status (`DecayingDebuff`, `ToxicStatus`, `Data/Balance/Shared/Statuses.json`, a body's status ticking or tint,
`Hazard.Deliver`) also the status check, `res://Scenes/Combat/StatusCheck.tscn`; for a ground face (`GroundFaces`,
`GroundFace`, a strip, an end piece, a foot strip, a crest or a root in `Assets/Sprites/Tiles/<Realm>/Face`, its
`WaterFx` shore or sway), a still liquid's shape or open sea, a foreground figure, how a body is drawn on a slope (`SlopeStance`), a
Vanilla Kingdom map or its builder's figures, slopes and water fronts also the foreground check,
`res://Scenes/MapCreation/ForegroundCheck.tscn`).

## Conventions (details in KNOWLEDGE.md / Units.cs)
- **Numbers live in data files (v0.16, `Docs/Tech/T60-DATA-FILES.md`):** every identity's balance
  numbers are in its numeric file, `Data/Balance/<Kind>/<Id>.json`, read strictly by `Balance.Load`.
  A kit reads them through its instance (`N`, chosen by `NumbersPath`), so a boss subclass can differ.
  Never put a balance number back in a `const`, a numeric `[Export]` or a `.tscn` line. The dictionary's
  words are in `Data/Dictionary/`, each entry shaped by its kind's template in `Data/Dictionary/_Templates/`
  (v0.17.2, `Dictionary.gdd` §2): start one with `Tools/dictionary/dictionary.py new`, run `format` before
  committing; DictionaryCheck refuses a file off its template.
- **Units (v0.12.23):** 64 px/m, shown at 32 — the world camera rests at zoom 0.5
  (`Units.ViewZoom`), so a screen is 36 m × 20.25 m. Player 2 m, jump 8 m, 1 s ground jump ⇒
  g = 4096 px/s², jump 2048 px/s. A map cell is 1 m (64 px). Derive from
  `Scripts/Foundation/Units.cs`, don't hardcode: `Units.Px(metres)` for a size, a speed or a
  range; `Units.ViewPx(designPixels)` for a stroke, a shake or a label drawn in the world.
- **Collision layers:** 1 Player, 2 Foes, 3 Ground, 4 Platform, 5 Projectile, 6 Hazard.
- **Two platform types:** thin one-way `platform` vs enterable `SoftVolume`.
- **Architecture:** characters subclass `CharacterController`; abilities are `HandleBA` /
  `HandleSkill1/2` / `HandleSkillUlt`; animation is stubbed via `UpdateAnimator` (empty
  `AnimationPlayer` + `// NOTE(animation)` markers).
- **Sides, targets, controls (v0.10.11):** a fighter is on a `CombatSide`; a BOSS is its
  protagonist's class on the Foe side (`BossPumpKing : PumpKing`, `Docs/FOES.gdd` §8). Kits
  read `Controls` and hit `CombatTargets.HostileTo(GetTree(), Side)` / `ICombatTarget`.

## Gamedev skills (v0.18.1)
`.claude/skills/` holds 24 general Godot 4.7 skills adapted from gamedev-skills/awesome-gamedev-agent-skills
(`godot-csharp`, `game-feel`, `procedural-gen`, …); each loads when a task matches, or by `/<name>`. Fifteen
open with an "In Fableland" section that binds their advice to our code (numbers, `Controls`, `Units`,
`DetRandom`, hit-stop, autoloads, saves, maps, art). Where a skill still differs from this file,
`KNOWLEDGE.md`, `Docs/Tech/` or `Docs/Instructions/`, ours wins — and add the fix to that skill's section.
The owner's user-level plugins of the same skills are off here (`.claude/settings.json`). Provenance, licence,
what was left out and how to update: `Tools/gamedev_skills/README.md`. Installing more is the owner's call.

## Don'ts
- Don't rename/move scripts or scene nodes without updating `.tscn` `ext_resource` paths and
  `GetNode`/`NodePath` references, or exported-property assignments in scenes.
- Don't shadow inherited members (e.g. a field named `Gravity` on an `Area2D` subclass).
- Don't read `Input` or the mouse, or cast a target to `BaseFoe`, inside a character kit — a
  boss brain presses the same buttons, and a boss is not a `BaseFoe`.
- Don't commit the GitHub PAT into the repo or bake it into a saved git remote.
