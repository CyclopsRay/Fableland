# Hand-off: `feel` — the short jump, and foes of slightly different speed and size

Agent `feel` of the lead's session, 2026-12-13, on top of v0.22.3 (`ec333ea`), branch
`worktree-agent-aa6ebab38821f7f39`. No version bump (the lead merges). The owner's words:

> 7. 现在的短跳手感很奇怪，仿佛很快到顶了，有一个极快的减速，然后开始下坠。学习一下其他的游戏如何处理这个问题
> 3. foes needs to have slightly different moving speed and size

## 1. The short jump (point 7)

**What was wrong.** v0.22.1 braked a let-go rise so that every press up to 0.13 s still topped out at 0.6 of the whole
jump. The brake was 1.7 gravities for a one-tick tap, 2.5 for a 0.1 s click, 3.4 for 0.13 s and 4 (its cap,
`jumpReleaseBrakeMult`) for every longer hold, then plain gravity at the top. A real click of Space is 0.05–0.13 s, so the
hand met 2–4 g and then the change to 1 g at the top: the quick top and the hard stop.

**What I built.** From the release to the top, gravity is multiplied by one constant, the *release gravity*, derived from
`jumpTapHeightShare` (no second number): the one that brings a jump let go on the tick after its launch to exactly 0.6.
Counted as the body moves (launch tick at the whole launch speed v; afterwards each tick's speed cut first):
k = (v²/2g) / (share·(v²/2g + v·dt/2) − v·dt/2) = **1.705** for 0.6 at 60 Hz. (The brief's 1/0.6 = 1.667 is the same rule
without ticks; it lands a tap at 0.613, 0.11 m high, outside the check's 0.05 m.) On the tick the top falls in, the heavier
gravity takes what is left of the rise and plain gravity the rest of the tick, so the fall is an uncut jump's. The held
jump is untouched (every tick of its rise is plain gravity, 8.27 m, 61 ticks in the air). Who gets the cut
(`ReleaseCutsJump`: the keyboard), air jumps and jumps begun in a soft volume are as before.

**Before and after** (height in m; tops and hardest ticks measured by `MoveFeelCheck`, the rows worked out tick by tick by
the same integration — `jumpsim.py` in the scratch folder):

| Height (m) at | 0.1 s | 0.2 s | 0.3 s | 0.4 s | 0.5 s | 0.6 s | 0.7 s | 0.8 s | top | hardest tick |
|---|---|---|---|---|---|---|---|---|---|---|
| tap, v0.22.1 | 2.75 | 4.40 | 4.96 | 4.70 | 3.79 | 2.24 | 0.06 | — | 4.96 m at 0.30 s | 1.70 g |
| tap, now | 2.75 | 4.40 | 4.96 | 4.65 | 3.70 | 2.12 | — | — | 4.96 m at 0.30 s | 1.70 g |
| 0.1 s click, v0.22.1 | 2.93 | 4.68 | 4.92 | 4.36 | 3.17 | 1.33 | — | — | 4.96 m at 0.27 s | 2.47 g |
| 0.1 s click, now | 2.93 | 4.96 | 5.90 | 5.84 | 5.11 | 3.75 | 1.74 | — | 5.97 m at 0.33 s | 1.70 g |
| 0.25 s hold, v0.22.1 | 2.93 | 5.23 | 6.56 | 6.29 | 5.39 | 3.84 | 1.65 | — | 6.56 m at 0.30 s | 4.00 g |
| 0.25 s hold, now | 2.93 | 5.23 | 6.80 | 7.33 | 7.00 | 6.03 | 4.41 | 2.16 | 7.33 m at 0.40 s | 1.70 g |
| held, both | 2.93 | 5.23 | 6.88 | 7.89 | 8.27 | 8.00 | 7.09 | 5.55 | 8.27 m at 0.50 s | 1.00 g |

Ticks held : share of the whole jump, now — 1:0.60 3:0.65 6:0.72 8:0.77 9:0.78 10:0.80 12:0.84 15:0.89 18:0.93 22:0.96
26:0.99 30:1.00 (v0.22.1: 0.60 up to 8 ticks, then 0.61 0.65 0.71 0.79 0.86 0.94 0.98 1.00).

**Files.** `Scripts/Gameplay/Characters/CharacterController.MoveFeel.cs` (`AfterGravity`, `ReleaseGravityMult` in place of
`ReleaseBrake`; `_releaseGravityMult` in place of `_jumpBrake`), `CharacterController.cs` (`InheritVelocityFrom` carries the
new field), `Scripts/Data/Numbers/Shared/FighterNumbers.cs` and `Data/Balance/Shared/Fighter.json` (`jumpReleaseBrakeMult`
removed), `Scripts/Data/Dev/BalanceCheck.cs` (its in-memory body), `Docs/Gameplay.gdd` §A.2.4,
`Scripts/Gameplay/Characters/Dev/MoveFeelCheck.cs`.

**The check** (`MoveFeelCheck`, now 151 checks): a held rise is plain gravity on every tick and the whole jump; a tap tops
out at the share and every tick of its rise after the release is the release gravity the share gives (one arc); a 0.1 s
click, a 0.25 s hold and every hold of the ladder top out where the release gravity takes them from the height and speed
they had at the release (a later release: the click above the tap); no tick of any released rise decelerates harder than
the release gravity; held ticks are plain gravity; the top hands over to gravity; the rest as before (who, air jump,
stroke, lip, slope, ledge, corner, one-way). The launch tick's speed is read from the body, not from its rise: that tick
also lifts the body off the floor's contact margin (up to 0.07 px, which read as 1.06 g on the next tick).

## 2. Foes of slightly different speed and size (point 3)

**What I built.** Each foe file has a `variety` section, read as `FoeVarietyNumbers` (on `FoeNumbers`):

| Kind | `speedShare` | `sizeShare` | Why that much (mine; the owner's to change) |
|---|---|---|---|
| Crab | 0.1 (2.53–3.09 m/s at level 1) | 0.12 (a 1.21–1.54 m body) | the brief's suggestion |
| Seagull | 0.08 (4.6–5.4 m/s) | 0.06 (a 1.88–2.12 m picture) | `spawn.apartM` (2 m) is a gull's drawn size: two of the largest 2 m apart touch wingtips by 0.12 m at most |
| Soul | 0.05 (wander 4.28–4.73, chase 8.55–9.45 m/s) | 0.08 (a 0.46–0.54 m circle) | keeps the owner's reason for chase 9 m/s for every soul: Pomegraknight (10) outruns each, PumpKing (8) none |

`BaseFoe.Vary(key = null)` makes a foe one of its kind, once: a speed factor and a size factor drawn evenly in 1 ± share
from `new DetRandom(key ?? Rng.Seed + ":variety")` — keyed by the foe's own seed, which no draw advances, so neither the
spawner's stream (kind, nest, a gull's height) nor the foe's own `Rng` (its heading, a soul's wander points) moves. The
speed factor multiplies `CurrentMoveSpeed` and `SpeedShare` (the soul's chase), so it holds through levels, statuses,
skills' shares and an evolution; a skill's own speed (the gull's 30 m/s dive, the crab's jump) is not touched. The size
factor scales the node (pictures and collision shapes, as `BossCrab` is enlarged), `HitRadius` and `ContactRange`
together; a walker (`UseGravity`) is moved so its feet stay where it was put, a flyer keeps its centre. Senses do not grow.

**Who calls it.** `FoeSpawner.SpawnCrab/SpawnSeagull/SpawnSoul`, after placing the foe and before `Init` (so the ambient
trickle, Slaughter waves and boss-fight adds vary), and a varied crab for its babies (`Vary($"{Rng.Seed}:baby:{i}")`:
each its own, the same from the same parent). **Excluded** (mine; the owner's to change): the boss stand-in
(`BossMission.StagePlaceholder` does not call it: exactly `boss.sizeMult` 2), Destroy objectives (no foe file, not
spawner-dealt), and any foe a check or a tool places by hand — it is its kind's numbers exactly, so the checks that
measure a crab's 2.8125 m/s or a soul's 9 m/s on a placed foe are untouched. The boss crab's file inherits the crab's
`variety` through `basedOn` (I kept away from the boss files); the stand-in never reads it.

**Files.** `Scripts/Data/Numbers/Shared/FoeNumbers.cs`, `Data/Balance/Foes/{Crab,Seagull,Soul}.json`,
`Scripts/Foes/BaseFoe.cs` (`SpeedVariety`, `SizeVariety`, `Varied`, `Vary`), `Scripts/Foes/CrabFoe.cs` (babies),
`Scripts/Missions/FoeSpawner.cs`, `Docs/FOES.gdd` (new §2a, a row in the crab's and gull's base stats, the gull-spacing
note), `Docs/KingdomOfHorror.gdd` (the soul's table and chase note), `Data/Dictionary/Foes/{Crab,Seagull,Soul}.json`
(a "no two alike" sentence from `{variety.sizeShare}` / `{variety.speedShare}`; the soul's chase "give or take its own"),
new `Scripts/Foes/Dev/FoeVarietyCheck.cs` (+ `.cs.uid`) and `Scenes/Foes/FoeVarietyCheck.tscn`.

**The check** (`FoeVarietyCheck`, 66 checks): numbers on in every file, and the soul's chase keeps the owner's reason;
over 64 foes of each kind the factors lie inside the ranges, reach both ends, differ and average 1, and a placed foe is
its kind's; the largest and smallest of each kind beside a twin of its kind: picture, collision shape, hit circle and
contact reach are the twin's × one size, the soul's body is its hit circle, a crab's feet (its box's bottom) are where the
twin's are and both land on the floor, a flyer keeps its centre; a crab walks, a gull flies, a soul wanders and chases at
its kind's speed × its own (1 %, 0.5 % for the chase); a varied crab's litter is varied, the same twice, a placed crab's
is its kind's; on two shipped maps the spawner's deal matches a pin recorded **before** the change (kind, nest X, a
walker's feet or a flyer's centre, each foe's own seed), each dealt foe's own stream has made only its heading draw,
every dealt foe is varied, the same seed deals the same foes and varieties, another seed 24 of 24 other varieties; the
arena's own crabs on Sunset Beach have their feet at their nests' points and land on the ground; a boss fight that names
no boss fields the stand-in at scale 2, not varied.

## Checks run (the final tree, `20efb0c`, one after another, headless; exit code and result line)

| Check | Result |
|---|---|
| `Scenes/Dev/MoveFeelCheck.tscn` | exit 0 — `MoveFeelCheck: OK (151 checks)` |
| `Scenes/Foes/FoeVarietyCheck.tscn` (new) | exit 0 — `FoeVarietyCheck: OK (66 checks)` |
| `Scenes/Foes/SeagullCheck.tscn` | exit 0 — `SeagullCheck: OK (209 checks)` (its pin of three seeds' deals holds) |
| `Scenes/Foes/SoulCheck.tscn` | exit 0 — `SoulCheck: OK (72 checks)` |
| `Scenes/Bosses/BossFightCheck.tscn` | exit 0 — `BossFightCheck: OK (761 checks, 16 boss(es))` |
| `Scenes/MapCreation/KhMapsCheck.tscn` | exit 0 — `KhMapsCheck: OK (3391 checks)` |
| `Scenes/MapCreation/MapContentCheck.tscn` | exit 0 — `MapContentCheck: OK (5117 checks, 565 tile kinds)` |
| `Scenes/MapCreation/GoalPlacesCheck.tscn` | exit 0 — `GoalPlacesCheck: OK (4540 checks, 580 goal points, 28 notes)` |
| `Scenes/Data/BalanceCheck.tscn` | exit 0 — `BalanceCheck: OK (293 checks, 46 files)` |
| `Scenes/Data/DictionaryCheck.tscn` | exit 0 — `… 2860 checks, 0 errors, 0 warnings — PASS` |
| `Scenes/Feedback/FeedbackCheck.tscn` | exit 0 — `FeedbackCheck: OK (248 checks)` |
| `Scenes/Run/RunWalkCheck.tscn` | exit 0 — `RunWalkCheck: OK (2077 checks, 7 worlds)` (run last, once) |

`dotnet build Fableland.csproj`: 0 errors, 0 warnings. `Tools/dictionary/dictionary.py check`: the law holds.

## Deliberate breaks (each one line, built and run alone, the source written back and rebuilt after; all caught)

| # | Break | Caught by (the check's own FAIL line) |
|---|---|---|
| J1 | the release gravity is 1/share, the continuous rule | `jump: a tap must top out at 0.6 of the whole jump (4.96 m) — it rose 5.07 m (0.613)`; `… one arc … (1.705 g, from the share) — it lost 1.667 to 1.667 g a tick` |
| J2 | the release gravity eases off for the second half of the rise | `jump: a tap's rise must be one arc — every tick from the release to the top at the release gravity (1.705 g, from the share) — it lost 1.000 to 1.705 g a tick` (and the tap at 0.696) |
| J3 | the hold is not read: every rise takes the release gravity | `jump: a held Jump must be the whole jump, unchanged — it rose 4.96 m, the model's is 8.27 m` |
| J4 | the release gravity worked out from the speed at the release, not the launch's | `jump: no tick of a released rise may decelerate harder than the release gravity (1.70 g) — the hardest lost 1.92 g` (only this line: it differs only near the top, where the heights stay within 3 px) |
| J5 | every controls source cuts the jump (`ReleaseCutsJump` ignored) | `who: a VirtualPad's tap that has not opted in must still be the whole jump (8.27 m) — it rose 4.96 m, cut short` |
| V1 | the crab's variety drawn from the spawner's stream | `spawner (vk_sunset_beach): what the seed 'variety-pin' deals has not moved — kinds, nests, heights and each foe's own seed as before the variety` (both maps) |
| V2 | the variety drawn from the foe's own `Rng` | `spawner (…): a dealt foe's own stream has made only the draw it made before (its heading): the variety drew nothing from it` |
| V3 | the hit circle does not grow | `together (crab ×1.112): its picture, collision shape, hit circle and contact reach must be its kind's times its size — … hit circle ×1.000 …` |
| V4 | a walker scaled about its centre | `together (crab ×1.112): its feet — the bottom of its box — must be where its kind's are … (0.76 m under the point, its kind's 0.69 m …)` (and the pin: a crab's feet moved) |
| V5 | the speed factor not applied to walking and flying | `speed (crab ×1.097): it walks at its kind's 2.81 m/s times its own, 3.08 m/s — measured 2.81 m/s` |
| V6 | the size drawn from twice the file's range | `spread (crab): every speed and size must lie inside the file's ranges (±0.1, ±0.12) — … sizes 0.770–1.224` |
| V7 | the variety's stream seeded afresh each time | `spawner (…): the same seed deals the same foes, each of the same speed and size`; `babies: the same parent's litter is the same, varieties and all` |
| V8 | the boss stand-in varied (`BossMission`) | `stand-in: the boss stand-in is exactly its file's size ×2, not one of a kind (scale (1.99, 1.99), …)` |

## QA-manual entries (the lead's to paste into `Docs/Instructions/40-QA.md`)

**Replace** the move-feel entry's first sentences (lines 514–519 at v0.22.3) with:

**The move-feel check (v0.22.1; the release gravity v0.22.x)** — run it after touching `CharacterController`'s tick,
`CharacterController.MoveFeel.cs`, a controls source (`CharacterControls.cs`, `ShelterWalkControls`), or the three numbers
in `Shared/Fighter.json`'s `body` (`jumpTapHeightShare`, `lipToleranceM`, `ceilingCornerToleranceM`; `Docs/Gameplay.gdd`
§A.2.4). On geometry it builds itself, with the real Pomegraknight, it holds: a held jump is the whole jump, takes a second
and rises at plain gravity on every tick; a tap tops out at the file's share of it on one arc, every tick from the release
to the top at the release gravity the share gives (1.705 g for 0.6); every later release (a 0.1 s click, a 0.25 s hold,
holds of 1 to 30 ticks) tops out where that gravity takes it from the height and speed it had when let go, never lower than
a shorter one; no tick of any released rise decelerates harder than the release gravity, and the top hands over to
gravity; the real key's tap is the low jump, even shorter than a tick; …(the rest as it is)

**Add**, after the soul check's entry:

**The foe variety check (v0.22.x)** — run it after touching a foe's `variety` (`Data/Balance/Foes/*.json`), `BaseFoe.Vary`
or a foe's speed or size, `FoeSpawner`, a crab's babies, or `BossMission`'s stand-in (`FOES.gdd` §2a). Headless, it holds:
each foe file turns the variety on, and every soul's chase stays between the fastest protagonist's run and the next; over
64 foes of each kind the speed and size factors lie in the file's ranges, reach both ends, differ and average 1, and a foe
placed by hand is its kind's; a varied foe's picture, collision shape, hit circle and contact reach are its kind's times
one size, a crab's feet stay where it was put and it lands on the floor, a flyer keeps its centre; a varied crab walks, a
gull flies and a soul wanders and chases at its kind's speed times its own; a dealt crab's babies are each their own, the
same from the same parent, a placed crab's its kind's; on two shipped maps the spawner deals exactly what it dealt before
the variety (a pin of kinds, nests, heights and each foe's seed), each foe's own stream has made only its heading draw, the
same seed deals the same foes of the same sizes and speeds and another seed others; the arena's own crabs have their feet
at their nests and land on the ground; a boss fight with no boss fields the stand-in at its file's size, not varied.

```bash
Godot --headless --path . res://Scenes/Foes/FoeVarietyCheck.tscn      # exit 0 = clean
```

**For `CLAUDE.md`'s list** (the lead's): "for a foe's variety (`variety` in `Data/Balance/Foes`, `BaseFoe.Vary`, the
spawner) also the foe variety check, `res://Scenes/Foes/FoeVarietyCheck.tscn`".

**Other lines that still name the removed number** (files I may not edit): `KNOWLEDGE.md:134` "The four numbers are in
`Shared/Fighter.json`'s `body`" → three (and "a tap tops out at 0.6 of it" there is still true); `Migration.md:56` "four
numbers in `Shared/Fighter.json`'s `body`" → three; `Docs/Instructions/40-QA.md:515–518` (above).

## Caveats (symptom, rule, why) — the lead's to add to the topic skills

1. **`fableland-headless-checks` (timing), v0.22.x — the launch tick's rise includes the floor's contact margin.**
   *Symptom:* the new "every tick of a held rise is plain gravity" read 1.06 g on the second tick of a jump: the launch
   tick moved the feet 34.20 px for a launch of 34.13 px (2048 px/s for a sixtieth of a second). *Rule:* a probe that reads
   a per-tick deceleration from positions takes the launch tick's speed from the body (`Velocity`), or starts on the tick
   after; heights are not hurt (0.07 px). *Why:* a body at rest on a floor sits inside the slide's safe margin; the slide
   that lifts it off gives that gap back on the same tick, and a 0.07 px step is 4 px/s of speed, 246 px/s² of change.
2. **`fableland-units-physics`, v0.22.x — a gravity multiplier for a height share is the share of the rise as the body
   moves it.** *Symptom (by arithmetic, before it ran):* the brief's 1/0.6 = 1.667 would land a tap at 0.613 of the
   jump, 0.11 m high; the check allows 0.05 m (the break J1 shows it). *Rule:* k = (v²/2g) / (share·(v²/2g + v·dt/2) −
   v·dt/2) — 1.705 at 60 ticks a second. *Why:* the launch tick moves the body at the whole launch speed, half a tick
   (17 px) the continuous formula does not have (v0.22.1's caveat, for a multiplier).
3. **`fableland-foes-bosses`, v0.22.x — a new per-foe random property draws from a stream nobody else reads, keyed by the
   foe's own seed; pin the deal before the change.** *Symptom (designed out; the breaks V1 and V2 show it):* drawing a
   crab's size from the spawner's stream moves every later kind, nest and gull height of the seed; drawing it from the
   foe's own `Rng` moves its heading and a soul's wander points. *Rule:* `new DetRandom(foe.Rng.Seed + ":<tag>")` (a
   `RandomNumberGenerator`'s seed is not advanced by draws); record a pin of what two seeds deal (kind, nest, height, each
   foe's seed) with the old code, and assert a dealt foe's `Rng.State` is a fresh one's after its known draws. *Why:*
   `DetRandom.Sub` is the map's way; a body's seed is the same idea, and a pin taken after the change proves nothing.
4. **`fableland-foes-bosses`, v0.22.x — grow a walker about its feet, a flyer about its centre.** *Symptom (designed
   out; break V4):* a crab 12 % larger, scaled about its node, puts its feet 0.08 m lower — into the ground where the
   legacy arena already sets a crab's feet 0.06 m into it. *Rule:* after `Scale *= s`, move a `UseGravity` foe by
   `FootOffset·(s − 1)` up (`Feet` reads `FootOffset * Scale.Y`); a flyer's height and a soul's haunt are its centre.
   *Why:* the node's origin is the box's centre.
5. **`fableland-foes-bosses` / `fableland-headless-checks`, v0.22.x — a random trait dealt to foes is the dealer's call,
   never a class default.** *Rule:* the spawner (and a varied crab, for its babies) calls `Vary()`; a foe a check places
   is its kind's. *Why:* had every `BaseFoe` varied in `_Ready`, every check that measures a placed foe (SoulCheck's 9 m/s
   at levels 2 and 8, FeedbackCheck's crabs, the NumbersProbe) would read a foe off its numbers from an unseeded stream:
   flaky by design. A check's foe is a specimen; the fight's are a population.

## My choices, for the owner

1. **The release gravity is derived from the share as the body counts ticks: 1.705**, not the brief's 1/0.6 = 1.667,
   which would land a tap 0.11 m high (0.613).
2. **No softer top.** Under the release gravity the top changes from 1.7 g to 1 g (it was 4 g to 1 g). Easing it further
   for a cut jump only (the full jump must not change) would ask a harder release gravity lower down to keep a tap at 0.6.
3. **A click is now a later release.** Only a release seen on the tick after the launch is the 0.6 jump: a 0.05 s click
   tops out at 0.65, a 0.1 s click at 0.72 (v0.22.1 kept every press up to 0.13 s at 0.6, by braking up to 4 g). If the
   owner wants a 0.1 s click at 0.6 again, the honest knob is a second number (how long a press still counts as a tap, the
   release waiting until then), not a harder release gravity, which would put the one-tick tap at 0.42.
4. **The variety's ranges**: crab ±10 % speed and ±12 % size, gull ±8 % and ±6 %, soul ±5 % and ±8 % (reasons in §2).
5. **A soul's chase varies too** (8.55–9.45 m/s, mean 9): the owner's "Keep 9" stays true on average and its reason
   (Pomegraknight outruns every soul, nobody else does) holds for each soul. A soul at exactly 9 would need its own share.
6. **Size is the whole foe, senses are not**: picture, collision shapes, hit circle and contact reach grow together; the
   sight box or cone stays its kind's. A walker grows up from its feet, a flyer about its centre.
7. **Who varies**: what the spawner deals (ambient, Slaughter waves, boss adds) and a varied crab's babies (from the
   parent's seed). Not: the boss stand-in, Destroy objectives, any foe placed by hand (checks, tools, captures).
8. **Speed and size are drawn apart**: a big crab is not made slower; no tint or shade by size.

## Not done, and not verified

- **Not played in a window**; no capture. The jump's feel and the foes' look are unjudged by eye.
- **`NumbersProbe` not run** (not in the brief; no number moved): a placed foe is untouched by construction, and the probe
  places its foes by hand. `jumpReleaseBrakeMult` was never in its output.
- **The crab's sight box is anchored at its unscaled foot offset** (`CrabFoe.CanSeePlayer` uses `GlobalPosition.Y +
  FootOffset`, not `Feet.Y`): pre-existing, 0.69 m off for the boss crab (×2), at most 0.08 m for a varied crab. Left as it
  is (the stand-in is not mine to change). Likewise a foe's debug sight drawing is drawn in its node's space, so it grows
  with a varied foe as it already does with the boss crab; the sight test does not.
- **The boss crab's file inherits the crab's `variety`** through `basedOn` (I kept away from the boss files); the
  stand-in never calls `Vary`, and the check holds it at scale 2.
- **A baby crab's own `Rng` is still unseeded** (its heading is random, as before); only its variety is the parent's seed's.
- **Checks outside the brief were not run** (TestingCheck, FlowCheck, ObstacleCheck, StatusCheck, the liquid checks,
  VfxCheck, CollisionOverlayCheck, GameStartCheck, HudCheck, RecruitShelterCheck…). The ones that stage a real arena get
  varied foes from its spawner now; I read VfxCheck and CollisionOverlayCheck and neither reads a foe's size or speed.
- **The lead's edits** I may not make: the QA-manual entries above, `CLAUDE.md`'s check list, `KNOWLEDGE.md:134` and
  `Migration.md:56` ("four numbers" → three), and the caveats above into `.claude/skills/`.
