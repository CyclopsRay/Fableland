# exp-birds — the seagulls: different heights, no bird against bird, turning round

Branch `worktree-agent-a13e82dfd8f1983e8`, cut from `e20c9a5` (v0.22.0). No version bump: the lead lands it.

The owner (2026-12-13):

> 3. The current birds should be spawned at different height, and they shouldn't collide with each other. They
> should be able to turn around when they touch the edge of the map or any obstacles

## State

**Done**: built, written up (`Docs/FOES.gdd` §4 and §12), checked, broken on purpose fourteen ways. Four commits on the
branch; take its tip (see the note under "Not done").

Pictures (a window, `-- --shots=`): `Docs/_handoff/exp-birds/seagull_heights.png` and `seagull_heights_later.png` —
five gulls put by one nest of Sunset Beach in one frame, half a second and two seconds on. They are taken by a camera
on the nest's sky: from the beach those gulls are above the screen (see "For the owner to judge").

## What was found first (it explains the owner's words)

1. **The gulls flew on three lines, and on the owner's F5 map one of the three was off the map.** The spawner put a
   gull a whole 3, 4 or 5 m over its nest. On the ten Vanilla Kingdom maps the gull nests are **in the sky**
   (`Tools/realm_maps/build_vk_maps.py`: "gull nests high at both ends, gulls patrolling at cloud height"). Sunset
   Beach — `Arena.tscn`'s own map — has its two 21 m over the sand, 4 m under the map's top: its gulls flew 1 m under
   the top, on the top edge, or 1 m **above the map**.
2. **Birds never blocked each other.** A gull's mask was Ground alone (in its scene). What reads as "colliding" is
   gulls drawn one over another: gulls of one level fly at one speed, so two put down in one spot on one line flying
   the same way stayed one over the other for good, and a wave arrives in one frame.
3. **Chasing, a gull had no turn at all**: it pressed on whatever stood between it and the player's X for as long as
   it chased. Patrolling it turned at a wall (`IsOnWall`), but walked up ground that rises (on a 1 in 2 slope the
   deliberate break M11 flew 61 m past the foot).

## What was built

### 1. Heights (`Scripts/Foes/SeagullSky.cs`, new; `Data/Balance/Foes/Seagull.json` → `spawn`)

| Number | Value | |
|---|---|---|
| `minHeightM` – `maxHeightM` | 3 – 8 m over the nest | the band, with open sky |
| `apartM` | 2 m | the gap: a gull's drawn size, wings up |
| `clearanceM` | 1 m | the air its centre keeps under a ceiling and the map's top: half its drawn size |

- A gull's height is drawn anywhere in the band, each height as likely as another.
- It is kept `apartM` from the height of every gull already flying (their patrol heights, in the world), where the band
  has such a height; where it has none it takes the height of the band farthest from them all. Two gulls are always
  2 m apart; a third is never nearer than 1.25 m to the other two; no two share a height.
- Under a ceiling or the map's top the band **slides down** (its top `clearanceM` under it), as far as its foot stays
  `minHeightM` over the ground under the nest; then it is cut. Sunset Beach's gulls now fly 1 to 6 m under the map's
  top; a ground nest's gulls are never lower than 3 m over the ground.
- **No gull is put down over another** (`SeagullSky.Beside`): where another gull is nearer than `apartM` across and in
  height, the new one starts `apartM` beside it (one side, the other, two gaps … four), at the first place that is
  clear, on the map and in free air.
- Every gull keeps its own patrol height (`SeagullFoe.PatrolHeightY`, readable from the frame it is placed).
- **Determinism: no new stream, no new draw.** The height is still ONE draw of the spawner's own stream, in the same
  place: `rng.NextDouble()` where `rng.Range(3, 5)` was (`DetRandom` advances once for either). Starting beside
  another gull draws nothing. The check holds three seeds on three maps to a recording made at `e20c9a5` (kinds and
  nests, 24 foes each). What a seed no longer deals the same: a gull's height (the point), and its X when it starts
  beside another gull.

### 2. No bird against bird (`SeagullFoe.InitFoe`)

`CollisionMask` = Ground alone, set in code whatever the scene says. No bird, crab or fighter stops or pushes a gull;
one-way platforms do not either (as before). Crabs are untouched (mask Ground and Platform, layer Foes). A gull is hit
and shoved as before and flies back to its own height.

### 3. Turning round (`SeagullFoe`: `BlockedAcross`, `TurnRoundIfBlocked`, `EndDive`; `BaseFoe.FieldBounds`)

- **What stops a gull's flight across:** its last move ran into solid ground that faces it — a wall, a block, ground
  that rises (a normal leaning 0.1 or more against its way: steeper than about 1 in 10) — or its body is at the map's
  edge on that side, sealed or not. A level floor or ceiling does not stop it.
- **Patrol:** it turns round and loses the speed it had into what stopped it: it flies away from the next tick.
- **Chase:** the same, then it flies the other way for `flight.turnAwaySec` 1.5 before it steers at the player again.
- **A dive ends at the first solid thing it touches.** Off anything that stops its way across it turns round (and
  flies away as after any turn); off level ground it flies on the way it was going; its height hold lifts it back.
  It still dives through one-way platforms; its blow still lands before it reaches the ground under a player
  (measured: 100 of 100 at level 6).
- **The poop** is unchanged.
- **Its reach** (100 m from its spawn) turns it as it PASSES the reach, not for as long as it is beyond it.

Measured by the check (level 1 unless said): turned in 0.050 s at a wall, a block, rising ground and an open edge;
never still longer than 0.017 s; chasing (level 3) turned in 0.050 s, away 1.517 s, never still longer than 0.050 s;
a dive into a wall (level 6) dived 0.217 s of its 0.5 s, turned in 0.083 s, back at its height 0.47 s after the
touch; a dive at the ground dived 0.367 s, climbing 0.033 s after the touch, at its height 0.85 s after it.

## Files

| File | What |
|---|---|
| `Scripts/Foes/SeagullSky.cs` (+`.uid`) | new: the band over a nest, the pick, the place beside |
| `Scripts/Foes/SeagullFoe.cs` | mask in code, `PatrolHeightY`, turning round in patrol, chase and dive; `Heading`, `TurnedAway`, `Telegraphing` (read-only, for checks) |
| `Scripts/Foes/BaseFoe.cs` | `FieldBounds()`: the space a foe may not leave (was the soul's private `Bounds`) |
| `Scripts/Foes/SoulFoe.cs` | its `Bounds()` calls `FieldBounds()` — nothing else |
| `Scripts/Missions/FoeSpawner.cs` | passes the gull being placed (one line, one comment) |
| `Scripts/Orchestration/Arena/GameManager.cs` | `RandomFoeSpawn(…, placing)`: the aerial height through `SeagullSky` (two call sites); `EnemySpawnPoints` (read-only, for checks) |
| `Data/Balance/Foes/Seagull.json`, `Scripts/Data/Numbers/Foes/SeagullNumbers.cs` | `spawn` (4 numbers), `flight.turnAwaySec` |
| `Data/Dictionary/Foes/Seagull.json` | habitat, behaviour and the dash's words (formatted by the tool) |
| `Docs/FOES.gdd` §4, §12 | Patrol (its height), Turning round, the dash, the decisions log |
| `Docs/VanillaKingdomMaps.gdd` §2.1 | one line: gulls fly each at a height of its own |
| `Scenes/Foes/SeagullCheck.tscn`, `Scripts/Foes/Dev/SeagullCheck.cs` (+`.uid`) | the check |

Not touched: `project.godot`, `VERSION`, `GameVersion.cs`, `Hud.tscn`, `Migration.md`, `HANDOFF.md`, `CLAUDE.md`,
`AGENTS.md`, `KNOWLEDGE.md`, `Docs/Instructions/*`, `.claude/skills/*`, any map, any art.

## Checks

All on the final code, one after another, with a scratch `HOME`. `dotnet build`: 0 errors, 0 warnings.

| Check | Result line |
|---|---|
| `Scenes/Foes/SeagullCheck.tscn` (new) | `SeagullCheck: OK (209 checks)` — 27 s; green twice more after each mutation pass |
| `Scenes/Foes/SoulCheck.tscn` | `SoulCheck: OK (72 checks)` |
| `Scenes/Data/BalanceCheck.tscn` | `BalanceCheck: OK (293 checks, 46 files)` |
| `Scenes/Data/DictionaryCheck.tscn` | `DictionaryCheck: 57 entries (5 protagonists, 16 bosses, 11 foes, 14 items, 11 realms); 2853 checks, 0 errors, 0 warnings — PASS` |
| `Scenes/MapCreation/MapContentCheck.tscn` | `MapContentCheck: OK (5117 checks, 565 tile kinds)` |
| `Scenes/Feedback/FeedbackCheck.tscn` | `FeedbackCheck: OK (248 checks)` |
| `Scenes/Bosses/BossFightCheck.tscn` | `BossFightCheck: OK (761 checks, 16 boss(es))` |
| `Scenes/Run/RunWalkCheck.tscn` | `RunWalkCheck: OK (2077 checks, 7 worlds)` — once, at the end, 74 s |
| `SeagullCheck` in a window, `-- --shots=<dir>` | `SeagullCheck (shots): OK (0 checks)`, two pictures saved |

SoulCheck, BalanceCheck and DictionaryCheck were also run before any change: the same counts.

What `SeagullCheck` holds (209 checks): the pick (pure, five seeds); real gulls over a nest (put down in one frame; a
flock of eight; beside a wall; a ceiling; a nest in the sky under the map's top); two gulls through each other and a
gull through a crab; a gull hit and shoved; patrol at a wall, a block in the air, rising ground and the map's open
edge; past its reach; under an overhang of 1 m blocks; the chase at a wall; a dive at a wall and at the ground (through
a one-way ledge, its blow landing); on three shipped maps the stream's pin, six gulls from the arena's own spawner,
14 s of flight on a sealed map, the wall of a map that walls itself; the legacy arena; and every shipped map with a
gull nest (37 of 41: the four Kingdom of Horror maps have none).

## Deliberate breaks

Fourteen, each one line, each built, run, read and written back (a new date, so the next build takes it). The run
ended with a clean build and two green runs. A break counts only when a FAIL line names the rule it broke.

| # | The break | The line that named it (among those it failed) |
|---|---|---|
| M1 | `SeagullSky.Above` forgets the gulls flying | `above (gulls-2): gulls put down in one frame keep apart — the first 2 are 2 m apart or more, the first three 1.25 m (… nearest 0.39 and 0.39)`; `arena (vk_sunset_beach): the first 2 are 2 m apart in height or more …` |
| M2 | the band ignores the map's top | `above: a nest in the sky, the map's top 4 m over it — its gulls keep 1 m under the top … (3.02–7.89)`; also `arena (vk_sunset_beach): every gull is fielded on the map` |
| M3 | a gull's mask also takes the Foes layer | `no bird against bird: two gulls flown through each other neither stop nor deflect (slowest -5.00 of 5.00 m/s, level: True, passed: False)` |
| M4 | the chase does not turn | `chase at a wall: it never presses on it — never under a tenth of its speed for more than 0.1 s (longest 10.650 s)` |
| M5 | a turn keeps the speed it had into the wall | `patrol at a wall: it turns round within 0.15 s of touching it (0.200, 0.200; …)` and seventeen more |
| M6 | the map's edge is not asked | `patrol at the map's open edge: it turns round within 0.15 s of touching it (never; …)`; `… it never passes it (70.29 m past it at most)` |
| M7 | a dive never ends early | `dive at a wall: the dive ends where the wall stops it (0.500 s of its 0.5 s)`; `dive at the ground: the dive ends on the ground it touches (0.500 s of its 0.5 s)` |
| M8 | one more draw of the spawner's stream for a gull | `stream (vk_sunset_beach): the seed 'gulls-pin' still deals the same kinds at the same nests as before the heights changed` — all three seeds |
| M9 | told "home" for as long as it is past its reach | `past its reach: at the wall on its way home it turns round and flies on, never stuck (turns: never; …)` |
| M10 | the ray to a ceiling is ignored | `above: under a ceiling 6 m over a nest on the ground a gull flies from 3 m over the ground to 1 m under the ceiling — 2.50–5.00 m over the nest (3.10–8.00)` |
| M11 | only a wall stops it (a lean of 0.9) | `patrol at rising ground: it turns round within 0.15 s of touching it (never; …)`; `… it never passes it (61.24 m past it at most)` |
| M12 | a gull is put down over another | `flock (gulls-1): no gull is put down over another — no two pictures overlap (14 pairs do), each in free air`; `arena (vk_sunset_beach): no gull is fielded over another (2 pairs are)` |
| M13 | a place beside the column is not asked whether it is open | `flock: beside a wall, a gull that starts beside the column starts on the open side, in free air (1 on the open side, 2 towards the wall)` |
| M14 | the band cut under the map's top, not slid | `above: a nest in the sky — its gulls spread over a band as tall as ever, slid down under the top (3.00–3.00 m over the nest)`; `arena (vk_sunset_beach): six gulls fly at three or more heights (1 that differ by 0.25 m or more)` |

Two were judged twice. M1's line had moved when `Beside` was added, so the first pass did not apply it; applied, it is
killed as above. M14 was killed on the first pass by lines that did not name the rule ("…and they spread over it"):
the two lines were reworded to name the nest in the sky, and the break was run again.

The script is not in the repo (`mutants.py`, in the session's scratch folder): each row above is enough to make the
break by hand.

## My choices, the owner's to change

1. **The band: 3 – 8 m over the nest.** It was 3, 4 or 5 m. 8 m over a ground nest is where a one-jump fighter's
   centre is at the top of her jump (8 m + 1 m): the highest a gull that never comes down (level 1) can still be
   struck from flat ground. Higher would make such a gull unreachable for Pomegraknight.
2. **The gap: 2 m; the clearance: 1 m.** A gull's drawn size and half of it. (1.25 m was tried first: five gulls of
   one nest flew wing over head.)
3. **The band slides down under a ceiling or the map's top** rather than being cut. Cut, Sunset Beach's band was
   0.25 m tall: every gull on one line again.
4. **A gull whose place is taken starts beside it.** Not asked for; it is what stops a wave's gulls flying as one
   column. To drop it: `SeagullSky.Beside` returns `place`.
5. **Chasing, a turned gull flies the other way 1.5 s.** Any shorter and it bounces on the wall; much longer and it
   leaves the fight.
6. **A dive ends at the first solid thing it touches**, the ground under the player included. Before, it slid along
   the ground (or ground on a wall) for the rest of its 0.5 s. The alternative is to end it only at what stops its
   way across and keep the slide along level ground.
7. **Rising ground turns a gull** (anything steeper than about 1 in 10). The alternative is to let it climb over.

## For the owner to judge (not changed)

- **On the Vanilla Kingdom's maps the gulls live at cloud height.** The nests are 10–30 m up by the map builder; on
  Sunset Beach the gulls fly 19–24 m over the sand, above the camera's view from the beach, and they see nobody down
  there (their sight is 10–12 m). They are now on the map and at different heights, but still far from the fight.
  Bringing them down is a nest height per map in `Tools/realm_maps/build_vk_maps.py`, not a foe rule.
- **A soft volume still slows a gull** (a palm's crown to a tenth of its speed), as it slows every foe. The check's
  "never stuck" skips the ticks a gull spends in one.
- **A gull holds to its own height.** One that dived under an overhang flies along its underside until it can rise
  (probed: the joints between 1 m blocks do not turn it). In a closed pocket it would pace there.
- **In a sub-realm a gull keeps its battlefield height** (as before): moved into the Black Prison, 1250 m up, it
  sinks to the prison's floor and flies along it. The realm's business (`fableland-sub-realms`); noted, not measured.
- **Gulls of one level still fly at one speed**, so two that fly the same way keep their places beside each other.

## Text for the QA manual (`Docs/Instructions/40-QA.md`)

> **The seagull check** — `res://Scenes/Foes/SeagullCheck.tscn` (about 30 s; exit 0 and
> `SeagullCheck: OK (N checks)`). Run it for the seagull (`SeagullFoe`, `SeagullSky`, `Foes/Seagull.json`), the
> spawner's aerial spawn (`FoeSpawner.SpawnSeagull`, `GameManager.RandomFoeSpawn`), `BaseFoe.FieldBounds`, a map's
> gull nests or its bounds, or the spawner's stream. It holds: one draw gives a height in the band, apart from the
> gulls flying where the band allows; under a ceiling or the map's top the band slides down; no gull is put down
> over another; two gulls fly through each other, and a gull through a crab; a gull is still hit and shoved; at a
> wall, a block, rising ground and an open edge a patrolling gull turns within 0.15 s and is never still longer than
> 0.1 s, and so does a chasing one, which then flies away 1.5 s; a dive ends at the first solid thing it touches;
> three seeds deal the same kinds at the same nests as before the heights changed; every shipped map with a gull
> nest fields eight gulls in free air, on the map, in a nest's band. In a window, `-- --shots=<dir>` saves two
> pictures of five gulls at their heights on Sunset Beach. When a number of `spawn` changes, the check reads it; when
> the band or the gap changes so that two gulls no longer always fit, its premise line says so.

## Caveats worth recording (symptom, rule, why)

1. **A gull's nest is not on the ground** (`fableland-foes-bosses` or `fableland-maps`).
   *Symptom:* the first real-arena run of the new check had all six of Sunset Beach's gulls within 0.25 m of each
   other: a band "3 to 8 m over the nest", cut at the map's top, was 0.25 m tall there; and before the change a third
   of that map's gulls were spawned above the map. *Rule:* a rule written "over the nest" is measured on the shipped
   maps before it is believed (the check prints each map's heights over its nests); where the band does not fit it
   slides, it is not cut. *Why:* the Vanilla Kingdom's builder places gull nests by the height it wants the gulls at,
   having taken the old 3–5 m off; the older maps' nests are on the ground and shared with crabs.
2. **A rule that turns a body for as long as a condition holds fights the rule that turns it at an obstacle**
   (`fableland-foes-bosses`). *Symptom* (designed out, then shown by the break M9): past its 100 m reach with a wall
   on its way home, a gull told "home" every tick flies into the wall, is turned by the wall, and is told "home"
   again: it never leaves the wall. *Rule:* turn on the crossing, not on the state (`_lastOff`). *Why:* two rules
   that each set the same direction every tick alternate when they disagree.
3. **Bodies of one speed put down in one spot stay in one spot** (`fableland-foes-bosses`). *Symptom:* the first
   picture: five gulls of one nest as a column, 1 m apart, wing over head — different heights, and still "colliding".
   *Rule:* judge "apart" by the picture's size (a gull's is 2 m, its body 0.875 m), and when the band cannot keep
   them apart, start them beside each other. *Why:* a wave arrives in one frame at few nests, and nothing ever
   separates foes that fly at the same speed the same way.
4. **A map with `Bounds` unset is not a map without walls** (`fableland-maps`). *Symptom:* the probe "an open map's
   edge, where nothing solid stands" found no such edge on `forgotten_sea_level`: the 27 older maps wall themselves
   with three columns of ground at each side. *Rule:* a probe that needs an edge with nothing at it builds its own
   stage (`ArenaRealmSpaces.Prepare` with a rectangle); on a shipped map, find the wall by a ray and probe that.
5. **One draw replaced by one draw keeps the stream; pin it before the change** (`fableland-overworld` /
   `fableland-headless-checks`). `DetRandom.Range` and `NextDouble` each advance the state once, so a draw of
   another range in the same place shifts nothing after it. The pin (kind and nest X of 24 foes, three seeds, three
   maps) was recorded with the old spawner still in place, from a probe whose table was empty (v0.11.3's rule), and
   the break "one more draw" fails all three.
6. **A foe's first heading is its own random stream's** (`fableland-headless-checks`). A probe that needs a gull to
   fly one way tries seeds until `Heading` says so (64 at most), rather than pushing it or waiting for a turn.
7. **`Arena.tscn` names a map** (`DebugCombatMapPath` = Sunset Beach). A check that wants the legacy arena sets the
   path to `""`; leaving it alone is not "no map".
8. **A scripted cut "from this heading to the next" must look for the next one after the first**
   (`fableland-dev-tooling`). *Symptom:* `Docs/FOES.gdd` grew by 128 lines: the crab's sections twice, then the
   seagull's opening again. The edit cut from the gull's table to `s.index('### Aggro (level 2+)')` — and the crab's
   section, earlier in the file, has a heading of the same name, so the cut ran backwards. Nothing fails: a design
   doc has no check; it was found by reading the section back. *Rule:* `s.index(marker, start)`; assert that the
   text replaced occurs once; read the diff's stat before committing (a doubled stretch shows as far more lines
   than were written). *Why:* every foe's section has the same headings.
9. **A check's detector written at one number breaks at the next.** "The same draw gives the same height, another
   draw another" placed two gulls a metre inside the band's ends; at a 2 m gap that shuts the whole band and every
   draw gives the middle. The premise now leaves room by construction (one gull near the band's foot).

## Not done, not verified

- **Take the branch's tip.** The third commit (`b325f46`) holds `Docs/FOES.gdd` with the doubled stretch of caveat 8;
  the fourth removes it. Nothing else differs between them but the check's two reworded lines and these notes.

- No play by hand: everything above is from the headless check and two pictures.
- The gulls were not watched on a slope of a shipped map (Windmill Hill's slopes are below its gulls' band); rising
  ground is probed on a stage.
- A gull in a sub-realm was not run.
- FlowCheck, TestingCheck, HudCheck and the other checks not named in the brief were not run.
