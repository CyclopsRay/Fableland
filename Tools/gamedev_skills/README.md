# gamedev_skills — the adapted agent skills (v0.18.1)

Fableland keeps an adapted copy of 24 skills from
[gamedev-skills/awesome-gamedev-agent-skills](https://github.com/gamedev-skills/awesome-gamedev-agent-skills)
at commit `38c4a02` (2026-12-07), under the Apache License 2.0 (`LICENSE` and `NOTICE` in this folder).
They live in `.claude/skills/<name>/`, where Claude Code loads them in every session of this project:
each one's description sits in context, and its body is read when a task matches (or on `/<name>`).

**Why a copy and not the plugins.** The generic skills' examples contradict Fableland's rules — tunables
as `[Export]`/`@export` literals, `Input` read in a body script, `GetGravity()` and typed pixels,
`System.Random`, a global `Engine.time_scale` hit-stop, new autoloads and event buses, tests writing
`user://`, `.tres` data, TileMapLayer — and an installed plugin cannot be edited for one project. The
owner's Mac also has the `router`, `godot` and `disciplines` plugins at user scope (2026-12-11);
`.claude/settings.json` switches them off here, so each skill is listed once.

## What is here

- **Changed (15):** `godot-csharp`, `godot-2d-movement`, `godot-physics`, `godot-nodes-scenes`,
  `godot-signals-groups`, `game-feel`, `input-systems`, `physics-tuning`, `camera-systems`, `game-ai`,
  `ai-behavior-trees-utility-ai`, `procedural-gen`, `save-systems`, `level-design`, `create-game-assets`.
  Each opens with a "Fableland copy" notice and an "In Fableland" section that wins over the rest of the
  skill. `game-feel`'s Patterns 1 and 2 (its own shake camera, an `Engine.time_scale` hit-stop) are
  replaced by pointers to `ShakeCamera2D` and `CharacterController.ApplyHitStop`. Nothing else in the
  upstream text was changed.
- **Unchanged (9):** `godot-ui-control`, `godot-animation`, `godot-shaders`, `godot-audio`, `godot-export`,
  `performance-optimization`, `shader-programming`, `game-ui-ux`, `audio-design`.
- **Left out:** `godot-gdscript`, `godot-gdscript-headless-testing`, `godot-multiplayer`,
  `godot-3d-essentials`, `godot-tilemap`, `godot-resources`, `dialogue-systems` (we write C#, test with C#
  check scenes, have no netcode, no 3D, no TileMapLayer, keep data in JSON numeric files and have no
  dialogue); the `router` (its table routes to skills that are not here); every other engine, `genres`
  and `workflows` (its `game-docs` brings its own GDD rules). The `agents/` folders (OpenAI Codex
  metadata) were not copied.

## Keeping them true

- **A Fableland rule changes** (a class renamed, a check scene added, a law in `Docs/Tech/` revised):
  update the "In Fableland" section of every skill that cites it — `grep -rl "In Fableland" .claude/skills`.
- **A skill says something wrong for us** that its section does not cover: add a line to its section
  rather than editing the upstream text, so the next update can carry it over.
- **Taking a newer upstream:** read what changed first (every session may load this text); copy the
  unchanged skills over; carry each "In Fableland" section, and `game-feel`'s two replaced patterns,
  onto the new text of the changed ones; update the commit at the top of this file and in each notice.
