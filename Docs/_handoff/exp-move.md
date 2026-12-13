# exp-move — jump height by hold, and movement tolerance (v0.22.x, experiment branch)

Branch `worktree-agent-a196f5cccea1dfefc`, cut from `e20c9a5` (v0.22.0). No version bump: the lead merges.
Design: `Docs/Gameplay.gdd` §A.2.4 (the rules, the table of numbers, my choices). This file is the working record.

The owner (2026-12-13):
> 2. small jump and long jump should be different. If only simply click on the space, the player should jump lower. Let's take it to 0.6 the greatest height.
> 6. Moving and jumping tolerance. When the slope has just a few pixels bump and the player is charging in the way, or when the player jump to the corner of the ceiling, the system should check some tolerant range around the current position, and let the player pass.

## State

- [x] Code, builds clean (0 errors, 0 warnings)
- [x] `MoveFeelCheck` written and green (146 checks)
- [x] The named checks rerun on the final tree, all green (below)
- [x] Deliberate breaks: 13, of which 12 killed by a line that names the rule, 1 equivalent (below)
- [x] `Docs/Gameplay.gdd` §A.2.4
- [ ] **Not played in a window.** Every result here is headless. How the low jump and the two nudges FEEL is the owner's to judge.

## What is built

**Jump height by hold.** A held Jump is the whole jump, unchanged (8.27 m as a body moves it; the model's 8 m). Let go
while it rises, and the rise ends at the larger of the tap's height (0.6 of the whole jump) and the height at the
release, softened: braked by at most 4 gravities, never stopped. Measured:

| Jump held for | 1–8 ticks (≤ 0.13 s) | 9 | 10 | 12 | 15 (0.25 s) | 18 | 22 | 26 | 30 (the top) |
|---|---|---|---|---|---|---|---|---|---|
| Share of the whole jump | 0.60 | 0.61 | 0.65 | 0.71 | 0.79 | 0.86 | 0.94 | 0.98 | 1.00 |

Ground and air jumps alike. Not cut: a jump launched inside a soft volume, a springboard's throw, a shove.

**Who gets it** is decided in one place, by the controls: `ICharacterControls.ReleaseCutsJump`
(`Scripts/Gameplay/Characters/CharacterControls.cs`, the comment in capitals). `PlayerControls` true; `VirtualPad` false
unless its driver sets `ReleaseCutsJump = true` (only `MoveFeelCheck` does); `MirroredControls` and `ShelterWalkControls`
answer as their source. So a boss brain's `Tap(Jump)` and every pad-driven check still get the whole jump.

**Tolerance** (`SlideWithTolerance`, called by the body's tick in place of `MoveAndSlide`):
- a lip: stopped sideways by something whose top is ≤ 0.125 m above the feet → up, on by what the tick still owed, down
  (three sweeps). Grounded or in the air, by any channel (run, dash, shove).
- a ceiling corner: a rise stopped by a level ceiling that covers the body by ≤ 0.2 m on one side → moved aside by that
  overlap, the rise goes on (sweeps: sideways, up, back; then the move itself is asked once more).
- `BlockedByWall` / `HitCeiling` replace `IsOnWall()` / `IsOnCeiling()` for whoever asks "did it stop me".

## Files

| File | What |
|---|---|
| `Data/Balance/Shared/Fighter.json` | `body`: `jumpTapHeightShare` 0.6, `jumpReleaseBrakeMult` 4, `lipToleranceM` 0.125, `ceilingCornerToleranceM` 0.2 |
| `Scripts/Data/Numbers/Shared/FighterNumbers.cs` | the four keys in `BodyNumbers`, with their validation |
| `Scripts/Gameplay/Characters/CharacterControls.cs` | `ReleaseCutsJump` on the interface, the keyboard, the mirror and the pad |
| `Scripts/Nodes/Shelter/ShelterWalkControls.cs` | passes its source's `ReleaseCutsJump` |
| `Scripts/Gameplay/Characters/CharacterController.MoveFeel.cs` (new) | the mechanics: `BeginJumpRise`, `AfterGravity`, `ReleaseBrake`; `SlideWithTolerance`, `TryStepOverLip`, `TryPassCeilingCorner`, `CornerNudge`; `BlockedByWall`, `HitCeiling`, `JumpCutShort`, `LipsSteppedOver`, `CeilingCornersPassed` |
| `Scripts/Gameplay/Characters/CharacterController.cs` | calls them: the gravity step, the launch, the move, `ReconcileCollisions`, `Launch`, `InheritVelocityFrom`, `RestoreMovementVelocityState` |
| `Scripts/Bosses/BossBrain.cs`, `Zone6/Mara.cs`, `Zone6/Ferryman.cs` | `BossSenses.OnWall`, Māra's charge and the Ferryman's ram read `BlockedByWall` (one word each) |
| `Scripts/Gameplay/Characters/Dev/MoveFeelCheck.cs` (new), `Scenes/Dev/MoveFeelCheck.tscn` (new) | the check |
| `Scripts/MapCreation/Dev/MapContentCheckPhysics.cs` | `MeasureJump` holds the player's key for its window (it tapped it for a tick and asked for the design height) |
| `Scripts/Bosses/Dev/BossFightCheck.cs` | "a jump from the slope" holds the player's key to the top (same reason) |
| `Scripts/Data/Dev/BalanceCheck.cs` | its in-memory fixture of a whole `body` gets the four keys |
| `Docs/Gameplay.gdd` | §A.2.4, and the Jump row of the controls table |

## Checks, on the final tree

```
MoveFeelCheck: OK (146 checks)
BossFightCheck: OK (761 checks, 16 boss(es))
KhMapsCheck: OK (3391 checks)
ForegroundCheck: OK (532 checks)
MapContentCheck: OK (5117 checks, 565 tile kinds)
PomeCheck: OK (27 checks)
PixolotlKitCheck: OK (75 checks)
CleopastarCheck: OK (68 checks)
FeedbackCheck: OK (248 checks)
BalanceCheck: OK (293 checks, 46 files)
RunWalkCheck: OK (2077 checks, 7 worlds)
```

Also run, not in the brief, because my change reaches them: `DictionaryCheck` (a numeric file changed: `57 entries …
2853 checks, 0 errors, 0 warnings — PASS`) and `Zone6Check` (Māra's and the Ferryman's one word: `OK (115 checks)`).

What `MoveFeelCheck` prints:

```
  move     jump      held 8.27 m in 61 ticks · tap 4.96 m (0.600) in 42 ticks · 0.1 s click 4.96 m · 0.25 s hold 6.56 m (let go at 6.13) · brake ≤ 4.0 g
  move     jump      ticks held : share — 1:0.60 3:0.60 6:0.60 8:0.60 9:0.61 10:0.65 12:0.71 15:0.79 18:0.86 22:0.94 26:0.98 30:1.00
  move     who       brain's tap 8.27 m · opted-in pad's tap 4.96 m · the key tapped 4.96 m, held 8.27 m
  move     air jump  tapped 4.96 m (0.600) · held 8.27 m, above where it was pressed
  move     stroke    a tap lifts in water 3.01 m (a brain's: 3.01 m) · in a volume that is not swum in 3.50 m (a brain's: 3.50 m)
  move     lip       0.10 m run over · 0.13 m run over · 0.16 m run stopped · 0.10 m dash over · 0.16 m dash stopped · 3.00 m run stopped · 3.00 m dash stopped   (tolerance 0.125 m)
  move     slope     at the top of a 1:2 slope: 0.06 m bump run over · 0.19 m bump stops
  move     ledge     a jump that tops out 0.06 m short reached · 0.19 m short not reached
  move     corner    0.15 m left passed (9.9 px aside) · 0.15 m right passed (9.9 px aside) · 0.20 m left passed (13.0 px aside) · 0.23 m left stops · 0.75 m left stops · 0.15 m left walled stops   (tolerance 0.2 m)
  move     one-way   rises through from below (8.27 m, not moved aside) and lands on it · a lip on it is stepped over and it still holds
```

## Deliberate breaks

One line each, rebuilt, the check run, the source written back as text, and a clean build and a green run at the end
(the script and its output are in the scratch folder, not the repo). The FAIL line quoted is the one that names the rule.

| # | The break | Caught by |
|---|---|---|
| M1 | the cut is off | `jump: a tap must top out at 0.6 of the whole jump (4.96 m) — it rose 8.27 m (1.000)` |
| M2 | every source's release counts | `who: a VirtualPad's tap that has not opted in must still be the whole jump (8.27 m) — it rose 4.96 m, cut short` |
| M3 | the brake has no cap | `jump: nothing may stop dead in the air — the hardest brake was 6.4 gravities, the file allows 4` |
| M4 | a jump inside a volume is cut too | `stroke: a jump tapped in a volume that is not swum in must stay as it was — … rose 2.90 m, a brain's 3.50 m (cut short)` |
| M5 | an air jump is never cut | `air jump: a tapped air jump must top out at 0.6 of a whole jump above where it was pressed (4.96 m) — it rose 8.27 m` |
| M6 | the lip tolerance doubled | `lip: a lip a thirty-second of a metre over the tolerance at a run must stop the body — it passed` |
| M7 | no lip is stepped over | `lip: a 0.1 m lip at a run must not stop the body — it stopped with its leading edge 0.00 m short of it` (and the slope, the ledge, the lip on a platform: so each of those stages does stop a body without the rule) |
| M8 | the step's move forward is not swept | `lip: a 3 m wall at a run must not be stepped over (1 steps)` and `lip: a lip … over the tolerance at a run must stop the body — it passed` |
| M9 | no ceiling corner is passed | `corner: a ceiling corner 0.15 m over the body's left must not end the jump — it rose 1.50 m of 8.27 m` |
| M10 | the corner tolerance doubled | `corner: a ceiling corner a thirty-second of a metre past the tolerance must end the rise at the ceiling (1.50 m) — it rose 8.27 m` |
| M12 | the release read as an edge, not a level | survived the first run; the check now clicks the real key shorter than a tick: `who: a click of the real Jump key shorter than a tick must be the low jump (4.96 m) — it rose 8.27 m` |
| M13 | the brake carries on past the top | written with its probe: `jump: a cut jump's top must hand over to gravity — the fastest first tick of a fall was 137 px/s, one tick of gravity is 68` |
| M11 | the corner's move aside is not swept | **survived: equivalent here.** A side position inside a wall fails the up sweep that follows (a sweep that starts inside a solid is stuck), and the move is asked once more before it is made. The wall rule for the corner is held by three sweeps; no single line breaks it. |

A data change the check does not catch, by design: `jumpTapHeightShare` 0.6 → 0.8 in the file. The check reads the
share from the file and holds the rule, not the owner's number. If the lead wants 0.6 pinned, it is one `Expect`.

## My choices, for the owner

1. **The softening is a cap on the brake: 4 gravities** (`jumpReleaseBrakeMult`). It makes "a tap" any press up to
   0.13 s (a click is about 0.1 s), and a release above the tap's height climbs a quarter of what was left. At 3 the
   tap window is 0.11 s; with no cap it is 0.18 s and a later release stops the body dead (those two worked out, not
   measured; the 0.13 s is the check's).
2. **A jump launched inside a soft volume is never cut**: a stroke in water (tapping is how a swimmer climbs), and a
   jump inside a volume that is not swum in (Cleopastar's star).
3. **The lip tolerance also works in the air and for a shove**, not only a run or a dash: a jump that tops out up to
   0.125 m short of a ledge gets on it. The owner's words name running and charging only.
4. **The tolerances are metres of world**, the same for a boss drawn larger than a hero.
5. **Only a level ceiling has a corner** (within ten degrees): along a sloped one a body would be handed sideways tick
   after tick.
6. **A shelter walk gets the same jump** as a fight: the walker reads the player's keys.
7. **Bosses step over lips too** (the brief), and three readers now ask `BlockedByWall`: a boss that steps over a lip
   no longer hops as if a wall had stopped it, and Māra's charge and the Ferryman's ram no longer end on a lip.
8. **The 0.6 is a share of the jump as a body moves it** (8.27 m → 4.96 m), not of the model's 8 m (4.8 m).

## Not done, and not verified

- **Not played in a window**; no capture. The feel is unjudged.
- **Kit states that move the body themselves get no tolerance**: Sifu Pangda's dash and PumpKing's Soul Form call
  `MoveAndSlide()` in their own states. `SlideWithTolerance` is protected for them; I did not rewire them (Sifu waits
  for his rework; a soul flies).
- **Foes** (`BaseFoe`) have their own body: no tolerance, no change.
- **A release inside a hit-stop** is read as a level by construction; no probe stages a hit-stop over a release.
- **The shelter walk's jump** and **the mirrored keys** are covered only by the pass-through lines of `MoveFeelCheck`
  (no shelter or mushroom was played). `RecruitShelterCheck` was not run. A dialog opening mid-jump reads as a release
  (`ShelterWalkControls.Frozen`), so that jump is cut: harmless, unverified.
- **Checks not named in the brief were not run** (FlowCheck, ObstacleCheck, SoulCheck, StatusCheck, the liquid checks,
  TestingCheck, GameStartCheck, HudCheck, PixolotlAnimCheck, the audio and VFX checks…). Those that drive a body use a
  pad, which this leaves alone; the tolerance reaches any body near a lip or a corner.
- `Pixolotl/Dev/RewindCapture.cs` (a capture tool, not a check) taps the real Jump key: its jumps are now the low ones.
- The controls card still says "Jump"; it does not say "hold for higher".
- `NumbersProbe` does not list the four new keys.

## For `Docs/Instructions/40-QA.md` (the lead's to paste)

**The move-feel check (v0.22.x)** — run it after touching `CharacterController`'s tick, `CharacterController.MoveFeel.cs`,
a controls source (`CharacterControls.cs`, `ShelterWalkControls`), or the four numbers in `Shared/Fighter.json`'s `body`
(`jumpTapHeightShare`, `jumpReleaseBrakeMult`, `lipToleranceM`, `ceilingCornerToleranceM`; `Docs/Gameplay.gdd` §A.2.4).
On geometry it builds itself, with the real Pomegraknight, it holds: a held jump is the whole jump and takes a second; a
tap, and a click a tenth of a second long, top out at the file's share of it; a longer hold lands between and never lower
than a shorter one; no release brakes harder than the file allows, and a cut jump's top hands over to gravity; the real
key's tap is the low jump, even shorter than a tick; a `VirtualPad` that has not opted in still gets the whole jump; an
air jump obeys the same rule; a jump inside a soft volume is not cut; a lip within the tolerance is stepped over at a
run, in a dash, at the top of a slope and at the top of a jump, and one a little taller, or a wall, stops the body; a
ceiling corner within the tolerance is passed from either side by a move of just the overlap, and one past it, or with a
wall beside the body, ends the rise; a one-way platform is still passed from below and still holds from above.

```bash
Godot --headless --path . res://Scenes/Dev/MoveFeelCheck.tscn      # exit 0 = clean
```

A check that taps **the player's own key** for a tick now gets the low jump: hold it to the top for the design height
(`MapContentCheck`'s `MeasureJump` and `BossFightCheck`'s slope jump do). A pad's tap is unchanged.

## Caveats worth recording (the lead writes the skills)

- **A probe that taps the player's own Jump key now measures the low jump** (`fableland-headless-checks`, timing).
  *Symptom (expected, fixed before it ran red):* `MapContentCheck` "a jump from the ground must still reach the design
  height" and `BossFightCheck` "a jump from the slope rose …; the standard jump is 8 m" both press `Input.ActionPress("jump")`
  for one tick. *Rule:* a probe on `PlayerControls` holds the key until the top when it wants the whole jump; a probe on a
  `VirtualPad` taps as before, and sets `ReleaseCutsJump` only when the hold is what it tests. *Why:* the keyboard's
  release is a player's; a pad's tap always lets go on the next tick.
- **A share of a jump's height is a share of what the body rises, tick by tick** (`fableland-units-physics`).
  *Symptom (found by arithmetic, never ran):* braking a tap toward 0.6 × v₀²/2g, with distances from the continuous
  formula, lands it 6.8 px (0.1 m) high. *Rule:* the body's speed is cut first each tick and it is moved after, and the
  launch tick moves it at the whole launch speed: a jump rises v₀²/2g + v₀·dt/2 (8.27 m), and a body braking at `a` from
  `v` still rises v²/2a − v·dt/2. *Why:* half a tick of launch speed is 17 px.
- **Godot's `IsOnWall()` and `IsOnCeiling()` are the plain slide's answer** (`fableland-units-physics`). *Rule:* after
  the tolerance has moved a body past a lip or a corner they still say "wall" or "ceiling" until the next move; ask
  `BlockedByWall` / `HitCeiling`. *Why:* a `CharacterBody2D`'s flags cannot be set, only made again by a slide.
- **An edge and a level differ only when a press and its release share a tick** (`fableland-headless-checks`, proof).
  *Symptom:* the mutant "the release is read with `JustReleased`" left the check green: a `VirtualPad`'s tap always spans
  one whole tick, so its release edge arrives on the tick after the launch, exactly where the level is read. *Rule:* to
  hold "read as a level", press and release the REAL key before one tick runs (`Input.ActionPress` then
  `Input.ActionRelease`): the press still launches (`IsActionJustPressed` does not ask that the key is still down), and
  the edge has come and gone before there is a jump to cut.
- **A rule held by several sweeps has no one-line mutant** (same file). The corner's sideways sweep made a plain
  assignment survived: the sweeps after it start inside the wall and report "stuck". Noted as equivalent, with the reason.
- **`BalanceCheck` spells out a whole `body` in memory** (`fableland-numbers-dictionary`). *Symptom:* `balance check
  threw: … Typed.json: body: … missing required properties including: 'jumpTapHeightShare' …`. *Rule:* a new required
  key of `BodyNumbers` goes into `BalanceCheck.Body` as well as `Shared/Fighter.json`.
