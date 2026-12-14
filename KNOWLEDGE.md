# KNOWLEDGE.md — Fableland engineering knowledge

Durable, cross-session knowledge for working on this Godot 4.7 (.NET/C#) project.
**Read this before writing code**: the Conventions below, every session. The caveats (bugs we have
hit and the rules they taught) live in topic skills under `.claude/skills/fableland-*/`, listed at
the end; load the ones your task touches. When you fix a bug, add a caveat to the matching topic
skill so the next session doesn't repeat the mistake (see the workflow rule in `CLAUDE.md`).

For architecture, controls, and the file map, see `Migration.md` §0.

---

## Conventions

**Units / physics** (`Scripts/Foundation/Units.cs`) — derive everything from these, don't hardcode:
- Scale is **64 px/m** (32 until v0.12.22). A player is **2 m** (128 px) tall; jump height
  **8 m**; a ground jump takes **1 s** (0.5 s up / down). ⇒ gravity **64 m/s² = 4096 px/s²**,
  launch speed **32 m/s = 2048 px/s**. The VIEW shows a metre as 32 design pixels: the world
  camera rests at zoom 0.5 (`Units.ViewZoom`), so a screen is still 36 m × 20.25 m; the HUD
  and menus are in design pixels.
- Three kinds of pixel number: a physical size, speed or range is metres (`Units.Px(10f)`);
  a size meant for the eye in the world — a stroke, a shake, a label's offset — is design
  pixels (`Units.ViewPx(3f)`); a HUD or menu size is a plain number. Never a typed pixel
  number in world code (caveat v0.12.23).
- A map cell is **1 m = 64 px** on every layer (map format 3; `MapGridUpgrade` brings an
  older document over as it loads). The first nine tile kits were drawn on the old 2 m cell —
  the 2 m module (`MapGrid.ModulePx`): their footprints are even, their ground atlases carry
  `autotileSpan` 2. `Tools/scale64/README.md` has the rules, and the recipe for a branch cut
  before the change.
- **Under a map's walking line the ground shows its FACE** (v0.21; `Docs/MapCreation.gdd` §1.3,
  `Docs/Art/RealmStyleBible.md` §2.9): `GroundFace` draws it by itself, on solid ground only, from
  `GroundFaces` (which face a ground kind shows) — the strand with its wave, the quay over the
  harbour's water, a terrace's wall. Nothing of it is placed, so nothing a body can reach is ever
  behind it. What a map builder places before it are FIGURES on front layers; their paint stays
  under the walking line and off water a body can swim in (`ForegroundCheck`). Never dress the band
  under a floor by hand with tiles or front-layer art. Where parts meet (v0.21.1) the face does it too:
  a terrace's open end gets its end piece and every tier's foot its plants (scenery behind the
  fighters; the collision stays the block), a face follows its ground down a slope (the slope's line
  is a hidden solid tagged `ground`, its turns on whole metres), and a pool on a strand's slope is an
  open sea drawn by the strand, never a tank. Ground that CLIMBS without a wall (v0.21.2: Windmill
  Hill's slopes) is one raised face cut along its line, with its crest on that line and, on its own
  pile, its root over the seam: lay it as a sloped line in the builder's `ground()`, stand things
  where the ground is level, never turn a thing that has a top to stand on (tilted, a one-way is a
  wall for whoever walks up into its low end), and never fake a hill with steps. A body on a slope
  is drawn on it (`SlopeStance`: its box rests on one corner, its picture is lowered to the ground
  under its middle); only the picture moves.

**Collision layers** (1-based numbers; names fixed):
`1 Player, 2 Foes, 3 Ground, 4 Platform, 5 Projectile, 6 Hazard`.
Bitmask: Player=1, Foes=2, Ground=4, Platform=8, Projectile=16, Hazard=32.
- Player mask = Ground|Platform (12); Foe mask = 12; Seed mask = Foes|Ground|Platform (14).
- A **Foe-side fighter** (a BOSS: a protagonist's class on the other side, v0.10.11) sits on
  layer Foes with the Foe mask — set in code from its side, whatever its scene says. A
  projectile's mask is aimed at the other side by `CombatTargets.AimMask`.
- Ground and Platform are **distinct**. Platforms are one-way; drop through by pressing
  down (Platform bit toggled off the mask ~0.25 s, hold = fall further). Ground is solid.

**Two platform archetypes:**
1. thin one-way **platform** — land/cross/drop-through (a `StaticBody2D` with
   `one_way_collision = true` on its shape).
2. **SoftVolume** (`Scripts/Gameplay/World/SoftVolume.cs`) — enterable "go-inside" volume (tree/bush/…);
   Area2D field with **no** standable top. **A body is in one while its ground point is inside it** (v0.22.9,
   the owner's rule: the middle of the bottom edge of its box, a little lifted; `Shared/SoftVolume.json`,
   `SoftVolumeSet.Refresh`): a volume over the head or the shoulders alone does nothing. Two rules, by body (v0.11.1):
   - **A fighter swims** in every map volume: Up (`move_up`, W/↑) and Down steer exactly as
     Left/Right do — read, like them, through `Controls` (`ControlAction.MoveUp` /
     `MoveDown`), so a BOSS swims from its brain's pad and never from the player's keys —
     and gravity is replaced by the volume's **drop** — `GravityIndex`·maxSpeed
     (0.1 → 1 m/s) in foliage/cloud, the absolute `SinkSpeed` in water. Velocity = own
     swimming + drop: in the sea (5.5 and 3 m/s) up is 2.5, down 8.5. Up pushes only while
     the head is under (`.Covers`), so a swimmer rests at a surface. A jump inside is a
     stroke on top of the swimming, as often as `JumpCooldown` allows — the owner's call:
     a player chooses between holding Up and jumping. `SoftVolumeSet.SwimVertical`, `.Swim`.
   - **A foe (`BaseFoe`) is passive**, and so is a fighter in a kit volume with `Swimmable`
     off (Cleopastar's star): gravity/input/jumps continue and velocity is gradually pulled
     toward StagnationIndex·maxSpeed (scene fallback 0.5; map clouds 0.3, palms 0.1) plus
     the GravityIndex drift — the v0.6.18 contract, `SoftVolumeSet.Resist`.
   Membership in a volume it swims in keeps a fighter's jump charges full; a kit volume
   (`Swimmable` off — Cleopastar's star) does not, so she can run out inside her star and its
   exhausted-jump support fires as Cleopastar.gdd says (v0.12.4; before, the star refilled her
   jumps every tick and was never spent). The same volume is also
   **water** (`GravityScale` = share of gravity left, `SinkSpeed` = absolute drop, `Drag` =
   resistance multiplier) and a **current** (`IsMedium` off + `Flow`: carries only — a
   current, bubbles, a waterfall; an identical carry counts once). A body can be in several
   at once: both body types keep a `SoftVolumeSet` and resolve everything through it, never
   through a single remembered volume. Tuning table, rules and measured numbers:
   `Docs/MapCreation.gdd` §2.2a.

**Movement / combat model** (`CharacterController`, `Enemy`, `HitInfo`):
- Velocity = **`intentVel`** (self-directed: input, gravity, jump, then any SoftVolume resistance) +
  **`externalVel`** (impulses — knockback/wind — that decay via `ExternalDamping`). This is what
  gives external forces "room" to coexist with player control.
- Horizontal intent has **momentum** (accelerate toward `MoveSpeed` via Ground/Air Accel; stop via
  Ground/Air Friction). Vertical intent integrates gravity (has momentum) and jump sets it —
  except inside a soft volume, where a fighter's vertical intent is steered like the
  horizontal one and settles on the volume's drop instead of accumulating gravity.
- Knockback = **`AddImpulse(deltaV)`** (a delta-v; force-over-time = per-tick impulses, e.g. tornado).
- Hits are authored per skill via **`HitInfo { Damage, Knockback (delta-v), Stun }`**. `Stun < 0`
  means the default **gain-no** window `Units.StunPerDamage · Damage` (0.005·dmg); during it the receiver can't act (knockback and gravity still move it), and its pose holds the frame on show, or, for a fighter with a `stun` clip and 0.3 s or more of the stun left once the hit-stop lets go, plays that clip (the stun rule, v0.12.30, `Docs/Art/RikaAnimation.md` §8).
- Inside a **SoftVolume**, external impulses are extra-damped by `ExternalDampingMult` (viscous), so
  knockback still shoves you in but fades fast.

**Sides, targets, controls** (v0.10.11; `Docs/Tech/T10` §4a) — the three rules that let one
kit be worn by the player or fought as a BOSS:
- A fighter is on a `CombatSide` (`CharacterController.Side`, virtual: Player; a `BossX : X`
  class overrides it to Foe). From that one fact the base picks the group (`player` /
  `enemy`), the collision layer, whether it owns the camera and `LocalPlayer`, whether it has
  post-hit i-frames, and what happens at 0 HP.
- Attacks hit `CombatTargets.HostileTo(GetTree(), Side)` and talk to **`ICombatTarget`**
  (`BaseFoe` and every `CharacterController` are one). Never cast to `BaseFoe`, never name a
  group in attack code; a projectile takes the side of whoever launched it.
- Kits read **`Controls`** (`Held` / `JustPressed` / `JustReleased(ControlAction.…)`,
  `AimPoint(this)`) — never `Input`, never `GetGlobalMousePosition()`. The player's is
  `PlayerControls`; a boss brain fills a `VirtualPad`. The base class obeys it too:
  swimming's Up and Down are `ControlAction.MoveUp` / `MoveDown` (v0.11.1).
- A boss rests between attacks (v0.22.5, `Docs/FOES.gdd` §8.4b): every brain has a dial (story, node and day;
  `Shared/BossAggression.json`) and one gate that holds back only rules of kind `Attack`. A new boss rule states
  its kind, an attack that outlives its rule has a `Busy`, and an attack rule's condition is true only when the
  kit would act (a refused press spends the dial's burst on nothing).

**The overlap rule** (v0.22.7; `Docs/MapObjects.gdd` §7a, `OverlapRule.cs`) — where a body is inside a soft volume (by its
ground point, v0.22.9) and on or
near a one-way platform and at least one of the two moves, the block drawn in front decides and the covered one is left
out for that body while they meet (plus `Shared/Overlap.json`'s grace): a volume in front, and the platform does not
hold the body; a platform in front, and the volume counts for nothing while the body stands on it. Solids never take
part, two volumes still add up, and what stands still is unchanged. "In front" is the map's real drawing order: every
builder of map colliders stamps it (`MapDrawRank.Stamp`). The volumes of one moving frame carry a body once.

**Slopes** (v0.10.11) — ground can be a ramp (`RealmTiles.Slope`, `MapCreation.gdd` §2.2b).
Bodies stay on one because `FloorSnapLength` is `Units.FloorSnapPx` (12 px) for fighters and
walking foes. A 1:2 slope costs a fighter a fifth of its speed uphill, nothing downhill.

**Jumps** — per-character `MaxJumps` (jumps before touching down again; Pomegraknight = 1),
refreshed on touching ground / platform / active SoftVolume. Inside a soft volume the charges
stay full, so a jump there is a stroke whose only limit is the cooldown (measured: tapping
climbs 10 m/s in the sea, 19 m/s in a bamboo). A universal `JumpCooldown` (0.3 s) is the
minimum gap between jumps; override per character only when explicitly specified. **Coyote
time** (`CoyoteTime`, 0.2 s): leaving a surface doesn't cost a jump for that long (edge jumps
still work), but if it elapses with no manual jump, one jump charge is forfeited once — see the
v0.2.0 coyote caveat (`fableland-units-physics`) for why this needed its own bookkeeping beyond "refresh on floor".

**Jump height by hold, and tolerance** (v0.22.1, the release gravity v0.22.4; `Docs/Gameplay.gdd` §A.2.4,
`CharacterController.MoveFeel.cs`) — a held jump is the whole jump; a tap tops out at `jumpTapHeightShare` (0.6) of it,
a longer hold in between: from the release to the top gravity is multiplied by one constant derived from that share
(1.705), one smooth steeper arc and never a brake. Only a
controls source whose `ReleaseCutsJump` is true gets the cut: the keyboard does, a `VirtualPad` only when its driver
sets it, so a brain's tap is still the whole jump. **A check that taps the player's own key for a tick gets the low
jump: hold it to the top for the design height.** A lip up to `lipToleranceM` is stepped over and a ceiling corner up
to `ceilingCornerToleranceM` is passed; for "a wall stopped me" ask `BlockedByWall`, not `IsOnWall()` (Godot's flag
still says wall on the tick a lip was stepped over). The three numbers are in `Shared/Fighter.json`'s `body`.

**Hazards / statuses** (`Hazard.cs`, `DecayingDebuff.cs`) — a `Hazard` is a stationary Area2D
whose collision box is built from `BoxSize` in code (never authored separately in the `.tscn`),
so the hittable shape can't drift from the drawn telegraph. While a body overlaps, it ticks
every `TickInterval` (0.25 s default) via `Hazard.Deliver(...)`, which routes to
`CharacterController.ApplyHazard`/`AddFireStack`/`AddFrozenStack` or the equivalent `Enemy`
methods. **`ApplyHazard` deliberately bypasses the combat i-frame gate** (`TakeHit`'s 0.8 s
invuln) — a hazard reapplies every 0.25 s, faster than that window, and "standing in the fire"
should keep hurting you the way a discrete punch's i-frames shouldn't. One-shot hazards (e.g.
`TsunamiHazard`) go through the normal `TakeHit` instead, explicitly opting into invuln/knockback
gating since they're meant to land once.
`DecayingDebuff` is the stack behind **OnFire** and **Frozen** (not necessarily debuffs — OnFire
is a buff): integer "points", capped at its own `MaxStack` (99 by default; Toxic's is its file's), added flat on each hit (stackable),
decaying 10%/0.2s (`Mathf.Ceil`, so it always reaches exactly 0, never asymptotes) with the
decayed amount dealt as damage. While active: OnFire multiplies **`MoveSpeed` only** (not
accel/friction — deliberately left alone so this doesn't complicate momentum tuning) by 1.2 and
adds +0.2 to `DamageDealtMultiplier` (an aggregatable `Dictionary<string,float>` keyed by source
— multiple buffs sum, e.g. 0.2 + 0.3 → 0.5); Frozen multiplies `MoveSpeed` by 0.8 and adds +30 to
an aggregatable **defense** pool (`_defenseBonuses`, same dictionary-by-source pattern).
**Defense → damage-taken multiplier is `100/(100+defense)`** (`DefenseMultiplier`; base defense
is 0, so no status = no mitigation), applied to everything taken: hits, hazard ticks, and
Burn/Fire/Frozen's own self-damage.
**Toxic** (v0.20.2, the acid's: `Docs/Liquids.gdd` §3) is the third stack: `Data/Balance/Shared/Statuses.json`'s
`toxic` gives its cap (`maxStack` 16) and what it costs its body (`dealtPenaltyShare` 0.2, taken off
`DamageDealtMultiplier` under the source `"Toxic"`, so it cancels OnFire's +0.2 and a ×0.6 boss deals ×0.4). No
speed or defence change. Both bodies read it through `ToxicStatus`; `AddToxicStack` / `HasToxicStatus` /
`ToxicStack` are the API and `Hazard.Deliver` has a `toxicStack`. It is refused to an invincible body and to the
soul, cleared by death and respawn, shown as `FeedbackState.Toxic`, the loop `status.toxic`, hurt ticks tagged
`toxic` and a green tint after Frozen's and Burning's. At acid's 2 stacks per 0.25 s a body settles near 10 stacks:
the cap needs more than 2.5 (a full stream and the pool at once).

**Feedback** (v0.11.2; `Docs/Feedback.gdd`, `Docs/Tech/T10` §4b) — how a moment is told:
- **Gameplay raises a cue and forgets it** — `CueBus.Emit(this, "ba.swing", variant: stage,
  size: reach, …)`, `CueBus.Start` … `Stop` for anything that lasts — keyed by two constant
  strings, *owner* (a snake_case content id: `FeedbackId`, or a system: `world`, `hazard`,
  `flow`) and *action*. It never names an effect, a sound or a shake and never calls a
  director; `FeelDirector` (and the VFX and audio directors after it) listen and look the
  cue up in their own `CueTable` — owner → class → `any`.
- **An attack names its hits**: `new HitInfo(dmg, knock).From(this, "ba", stage)`, or
  `.FromRanged(owner, "s2.seed")` for a projectile, a field or a tick. Damage math never
  reads that metadata. Each hit intake raises exactly one `HitCue` per hit that landed.
- **Hit-stop is gameplay** (`HitStopClock`, numbers in `Scripts/Data/FeedbackTable.cs`): a
  held body does not move and its animation keeps its frame; **every clock keeps running
  and abilities are still read**. The victim is held by its intake; a melee attacker once
  per swing (`MeleeCone` / `SwingStop`, `BaseFoe.Strike`); a ranged hit never holds its
  owner; ticks hold nobody. Stops take the max, re-arm after 0.10 s, and are budgeted.
  Never `Engine.TimeScale`, never `GetActDelta` / `LocalTimeRate`. A kit that moves the body
  itself guards with `HitStopHeld` (after the base tick) or `HoldForHitStop` (instead of it).
- **One owner per visual property of a body**: `Sprite.Modulate` / `SelfModulate` = status,
  telegraph and evolution tints; `Sprite.Visible` = the i-frame blink; root `Modulate.a` =
  the defeat fade; the hit flash = a material lent to the sprites while it runs
  (`IFeedbackBody.FlashTint`). Recipe for wiring a kit: `20-ENGINEERING.md` §4;
  Pomegraknight is the reference.

**ATK → damage-dealt multiplier is `(100+ATK)/100`** (base ATK is 0, so 0 ATK = 1× damage).
ATK is a flat additive stat, same as DEF. Both are permanently increased via shelter Blessing
actions (Sharpen Weapon: +10 ATK; Sharpen Armor: +10 DEF). Unlike the temporary Frozen DEF
bonus (which uses the `_defenseBonuses` dictionary), permanent ATK/DEF from shelter Blessings
are stored separately and persist across the entire run.

**The world pool** (`WorldDef.Pool`, `Scripts/Map/MapData.cs`, v0.11.0) is the eight worlds
whose combat realm is built: SL, HC, VK, TD, PL, BM, KH, TF — in that order, which is data. A
seed shuffles the list, so **append only**; a run records the pool it was generated from and a
save keeps it (`RunState.WorldPool`, save version 4). A pool world must have a realm tile set,
a city colour and land tint no other world is close to, a map authored for each altitude band,
a boss arena, and a boss (its own row in `BossTable`, else the stand-in — PumpKing).

**A run's start, its story and its saves** (v0.22; `Docs/NODES.gdd` §7.5, §11):
- **A run tells a story** — its difficulty (`RunState.Story`, a row of `StoryTable`). What a story
  gives or takes away is a number in its file (`Data/Balance/Stories/`, read as `RunState.ShipRules`).
  Never branch on a story's id in code: a harder story's new rule is a new key in
  `Shared/Story.json` and its reader (the owner: "don't hard code those options").
- **A run starts aboard its ship** (`RunState.Ship`, `MapGraph.Ship`), at sea (`AtSea`) until the
  player lands it (`TryLandAt`). `Graph.StartNode` is no longer where a run stands: ask
  `CurrentNodeId`. A run saved before v0.22 has **no ship** (`Ship == null`) and no story (friendship):
  every reader takes both.
- **What a run adds to its map is not the seed's**: the ship and its lane, a Bridge of Eidolon. Add
  it after `MapGenerator.Generate`, save it in `MapSaveData`, put it back in `HydrateSave` before
  `RebuildNodeIndex`, and keep it out of what the generator's signature and the cut pages read
  (`RunWalkCheck.Signature`, `MapControllerPages.ShapeOf`).
- **A save never holds a fight, and a load opens on the map.** The run is written before the step
  into a fight (`CheckpointBeforeFight`, called before anything of the step changes; `BeginAdventure`
  does it for a fight entered any other way), quitting an undecided fight writes nothing
  (`SaveAndQuit(fightUnfinished: true)`), and `ResumeLoadedRun` is the map. Never write a run
  from inside an undecided fight, and never enter a node on load. A fall is decided: the pause menu
  does not open during its beat.
- **Every door that ends a day asks with the VOID's warning** when the ground falls tonight
  (`RunState.GroundFallsTonight`, `VoidTonightWarning`): the map's button, a shelter's lantern and
  Blessings. One rule says what falls (`VoidSchedule.IsFlickering`), for a city and a function node.
- **A mission says where its goal is** (`Mission.CollectGoalMarks`); the arena hands the HUD the
  marks in the player's realm as places on the screen, and the HUD points at the ones off it
  (`Docs/HUD.gdd` §7). A new kind of mission overrides it; it never touches the HUD.
- **How a BOSS differs in look from the hero it wears is `BossLook`** (its face turned left, one
  shade over face and body): a placeholder for a shader, and the one place to change it.

**Input** — actions live in `project.godot`, except `move_up` (W/↑, swim up), which
`Scripts/Foundation/InputDefaults.cs` registers when the project does not define it. The call
is in `PlayerControls`' constructor: that is the one class that asks the InputMap for a
fighter's buttons (a kit reads `Controls`, never `Input` — the rule above), and every
`CharacterController` touches it when it is constructed. `project.godot` is re-saved by every
editor that opens a checkout and is usually left uncommitted, so an action added there can
reach a checkout without the code that reads it, or the code without it (reading a missing
action logs an error every frame). An entry named `move_up` in `project.godot` wins, so it
can still be rebound there. A test that presses it before any fighter exists must call
`InputDefaults.Ensure()` first (the content check's probe does); the boss check deliberately
does not, so it fails by name if the game stops registering the action.

**Versioning** — bump patch (+0.0.1) every commit; keep `Scripts/Foundation/GameVersion.cs`, the
repo-root `VERSION` file, and the HUD `VersionLabel` (`Scenes/Hud.tscn`) in sync. Shown
top-left in-game.

**Verification** — check which host you are on before assuming. The main dev Mac **has** a
toolchain (`dotnet` 9 on the PATH; Godot 4.7 .NET at
`/Applications/Godot_mono.app/Contents/MacOS/Godot`), so build for real:
`dotnet build Fableland.csproj`, and for map/tile work the headless content check
(`Docs/Instructions/40-QA.md` §(2)); for bosses, kits with a BOSS variant, input, hit intake,
sides, slopes or swimming, also the boss check (`res://Scenes/Bosses/BossFightCheck.tscn`, same §); for
the world pool, map generation, saves, the run flow or a shipped map, also the run check
(`res://Scenes/Run/RunWalkCheck.tscn`, same § — it plays real runs, in a scratch save folder); for
a story, the ship a run starts on, the map's landing, the new-game bubble, what a save holds of a
fight or the VOID's rule for a function node, also the start check
(`res://Scenes/Run/GameStartCheck.tscn`, same §); for
the cue bus, hit-stop, a hit intake, a kit's cues, a body's tints or the feel director, also the
feedback check (`res://Scenes/Feedback/FeedbackCheck.tscn`, same §). A host with no toolchain falls back to static checks
(brace/paren balance, `.tscn` resource paths, `GetNode` paths), which do NOT catch
API-existence or type errors — say so, and log anything a later compile surfaces as a caveat in its topic skill.
Python tools (`Tools/`) need Pillow + numpy: use `/opt/homebrew/bin/python3` on the dev Mac —
the Anaconda `python3` first on the PATH has a broken numpy (missing MKL) and dies on import.
It is also an x86_64 binary: **never launch Godot from it** (caveat v0.11.2, `fableland-dev-tooling`).

---

## Caveat topics (v0.18.2)

Until v0.18.1 the caveats followed the Conventions in this file. They now live, word for word, in
seventeen project skills: Claude Code loads one when a task matches its description, and any other
agent reads `.claude/skills/fableland-*/` as plain Markdown. Each skill's `SKILL.md` names its files.

| Skill | Its caveats cover |
|---|---|
| `fableland-units-physics` | Units.cs and scale, collision layers, the movement model, soft volumes and swimming, jumps and coyote time, slopes and floor snap, rolling and bouncing bodies |
| `fableland-kits-combat` | kits and Controls, skills, cooldowns and magazines, ult charge, hit intake, invincibility, statuses, projectiles and terrain, body swaps, rewind, the protagonist migration playbook |
| `fableland-foes-bosses` | BaseFoe and the spawner, waves and missions, aggro and sight, husks; bosses, BossBrain, BossSenses, VirtualPad, boss arenas |
| `fableland-sub-realms` | the Black Prison and the Duat Gate: realm instances, spaces and views, membership, projection, realm cameras |
| `fableland-feedback-vfx-audio` | the cue bus, the feel director, hit-stop, body tints, VFX and particle pools, screen shake, audio voices and budgets |
| `fableland-animation` | AnimationPlayer clips, the Rika clip tools, sprite fitting, stun, hurt and death clips, hand-written tracks |
| `fableland-maps` | combat-map data and selection, the map at runtime (hazards, sealing, far layers, parallax), building and dressing maps |
| `fableland-map-editor-objects` | the map editor, map objects (format 4), rule zones, the Kingdom of Horror's obstacles |
| `fableland-liquids-shaders` | particle liquids, pools, basins and sources, water effects, shaders |
| `fableland-overworld` | map generation, the map graph, DetRandom, the overworld's views and torn pages, roads and bridges |
| `fableland-realm-art` | Tripo, GPT Image and Rika; cutting and keying sheets; art rules for realms and maps |
| `fableland-run-saves` | RunState and the run flow, saves and seeds, shelters and recruits, items and Blessings, the Testing sandbox, debug overrides |
| `fableland-numbers-dictionary` | numeric files (Data/Balance), moving numbers, BalanceCheck and the probe, the dictionary and its law |
| `fableland-hud-ui` | the HUD, menus and pages, Control layout, UI shortcuts, the debug overlay |
| `fableland-headless-checks` | writing checks and probes: ticks, frames and the speed-up, pads, premises, mutation runs |
| `fableland-dev-tooling` | launching Godot, imports, worktrees and versions, merges, hand-offs, captures, shell quirks |
| `fableland-godot-csharp` | Godot 4.7 engine facts, .tscn files, C# and compiler errors, System.Text.Json |

**Adding a caveat** (after any bug fix): symptom, rule, why, as a `###` section tagged with the
version, at the top (newest first) of the matching file of the matching skill; its `SKILL.md` says
which file holds what. If no topic fits, start `.claude/skills/fableland-<topic>/SKILL.md` (front
matter: a `name` equal to the folder and a `description` that opens with the topic's classes, files
and symptoms) and add a row to this table.

**Finding a cited caveat:** a citation such as "KNOWLEDGE v0.12.25" or "(caveat v0.12.23)" names a
caveat by its version tag: `grep -rn 'v0.12.25' .claude/skills/`.

`Tools/knowledge/check_split.py` proves the split: every caveat of the old file is in exactly one
topic file, word for word, under its section's title.
