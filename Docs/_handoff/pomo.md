# Pomegraknight — v0.15 hand-off (session `pomo`)

Branch `claude/v015-pomo-733a20`, cut from the lead's `c772692`. Five commits of work and this
file, all unversioned (the lead bumps the version trio on merge):

| Commit | What |
|---|---|
| `b91c3af` | the owner's Fire Tornado take cut into `tornado_in` / `_loop` / `_out`; `sheet.py` `raw_stem`; `addclip.py` rebuilds a clip in place |
| `158b53a` | the free-moving spin, higher seeds, fire patches, the Tab-in burst, the proposed ult, the seed sprites, `PomeCheck` |
| `e402e5e` | VFX and SFX rows for the new cues |
| `cc75f6a` | GDD v1.2, her new cues in `Feedback.gdd`, FlowCheck #15 for the moving spin |
| `9c52869` | her sprite over the effects while she spins, a flare for a patch catching, the pictures |
| (this file) | the hand-off |

## What landed — the six asks

1. **The Fire Tornado clip.** The owner's sheet (`rika_b6cdf7d3.png`, untracked in the main
   checkout) is copied to `Assets/Sprites/Protagonists/Pomegraknight/Pome_tornado/_rika/tornado_owner.png`
   (a `.gdignore`'d folder; a new path, so a fast-forward of the main checkout cannot collide with
   the owner's copy). `Tools/rika/jobs/pomegraknight.json` keys the dark teal ground off (#003D3E)
   and cuts three clips; `addclip.py` writes them into her hand-written library. Each keys
   `SpriteFit` 227/112 = 2.0268 (her idle draws her 227 px tall, the take 112 px); every other clip
   keys 1. The feet land within 1.5 px of the idle's, so no margin. The animator plays
   `tornado_in` → `tornado_loop` → `tornado_out` (the last 0.33 s, after the last tick).
2. **Move and jump in the spin.** `ControlsLocked` is gone from the tornado. She walks, jumps,
   turns and drops through platforms as anywhere else; the 8 × 2.5 m box goes with her. Kept: 2.5 s,
   five ticks of 15, 40 % damage reduction, the 2 m/s push.
3. **Seeds higher.** 18.2 m/s under 30 m/s² on a 70°–110° fan (was 10 m/s, 37.5, 50°–130°).
   Measured: the most upright seed rises **5.36 m** above the fire point (7.3 m above her feet;
   was 1.3 m), flies up to 1.3 s, and the fan comes down **0.8–6.9 m** from her.
4. **Burning seeds burn the ground.** `PomeFirePatch` (+ `Scenes/PomeFirePatch.tscn`): a burning
   seed that comes down on Ground or a Platform lights a 1.5 m × 0.6 m fire for 3 s that sets each
   body hostile to the seed's side standing in it Burning 1.5 s (refreshed every 0.25 s).
5. **Presentation.** Audit: every cue she raised before v0.15 already had a VFX and an SFX row
   (she is the reference kit). New rows for every new cue, a real seed sprite (a ruby aril) and its
   burning look, and the patch's four-frame fire.
6. **Design.** (a) Tab-in landing effect **Pomegranate Drop** (`OnSwitchedIn`). (b) Ultimate
   **Pome Grenade**, built last and self-contained, marked in the GDD as a proposal.

## Decisions for the owner

1. **Where the clip is cut.** In: frames 1–6 at 15 fps (0.4 s). Loop: 7–16 at 15 fps (the burning
   fruit, its face coming round once a turn; the seam 16 → 7 scores 0.84 of an ordinary step).
   Out: 17–20 at 12 fps, played over the spin's last third of a second so the flames fall away as
   it ends, not after. Frame 0 (her idle pose) and 21–23 (idle again) are dropped: she comes from
   and returns to her own idle. *Why:* the spin is a fixed 2.5 s, so the loop must stretch; the
   outro is placed after the last tick (2.0 s) so nothing looks finished while it still hurts.
2. **The old `tornado` clip** (`Pome_tornado.png`) stays in the library, unused, as asked
   ("leave the old one as it is"). It can be removed later.
3. **Her other buttons mid-spin.** BA does nothing and costs no ammo (her sword *is* the spin; a
   slash would also replace the spin's picture). E still throws its waves and the spin keeps the
   body (no erupt pose) — a burning fruit spraying seeds. Shift (Blush) still casts if ready. Tab
   still switches her out (it was blocked by the lock before), ending the spin with the body. The
   ult still bursts. *Why:* "just like normal" — only the one button that would break the spin is
   held.
4. **Her sprite draws over the effects while she spins** (z 31). The tornado's field mark is a
   Critical loop drawn at z 30 over every body (VfxCheck pins it), and its watercolour strokes hid
   the new clip almost entirely. *Why:* the owner's clip is now the tornado's picture; the field
   still shows the box around her.
5. **Seed numbers.** Speed 18.2 m/s and gravity 30 m/s² (lighter, floatier seeds, 1.3 s of hang)
   for a 5.5 m rise; the fan narrowed to 70°–110° because the higher arc on the old fan would have
   landed up to 12 m away (a third of the screen each side). *Why:* the owner asked for height; I
   kept the zone around her rather than spreading 24 seeds thinly.
6. **Fire patch numbers.** 1.5 m wide, 0.6 m tall, 3 s; Burning 1.5 s refreshed every 0.25 s; no
   damage of its own (the Burning is the damage: 14 dps on a foe). **No stacking:** Burning keeps
   the longer timer, so two patches burn no faster than one, and a seed landing within 1 m of a live
   patch of hers renews it instead of lighting another (one burning E lights about 8). At most 12
   at once (the oldest goes out). A seed that clips a platform while rising, or hits a wall or a
   ceiling, lights nothing. Never her side: `CombatTargets.HostileTo` the seed's side, so a BOSS
   Pomegraknight's fire would burn the player and not foes. *Why:* "burn the ground" as zone
   denial, without turning 24 seeds into 24 damage sources.
7. **The patch's look** is its own sprite (four frames of low fire on glowing arils, grown in and
   faded out). Its loop cue `s2.patch` has a sound (a quiet crackle, two voices at most) but no VFX
   row: the engine's field mark drew dark strokes over the flames (they read as brambles). A
   one-shot `s2.patch.lit` flares as it catches.
8. **Sprites drawn in code** (`Tools/pome_art/draw.py`), not with the OpenAI route: $0 spent. A
   seed is half a metre long in the world (16 screen pixels at rest zoom), where a clean
   procedural aril reads well and an AI picture would add nothing.
9. **Pomegranate Drop** (Tab-in): she lands Burning 3 s (her passive on) in a 3 m burst: 20, a
   4 m/s shove out and up, Burning 2 s on each hostile. It runs at the end of the switch's frame,
   after the arena restores her HP, cooldowns and ring, so the charge it earns is kept. *Why:*
   NODES says landing effects "give each switch tactical weight"; hers makes a switch to her an
   engage, in her character ("charges into fights without hesitation").
10. **Pome Grenade (proposal).** "Grenade" is the pomegranate's own word. Full ring (1500): 80 in
    5 m (weight Massive), 8 m/s shove, Burning 4 s; 16 burning seeds over 20°–160° that light
    patches (hits named `ult.seed`); herself Burning 6 s; the whole ring spent. The cast pose is
    the `ignite` stand-in. **Open for the owner:** the numbers; brief invulnerability through the
    burst or not; a dedicated burst clip.

## Caveats (for KNOWLEDGE, tagged v0.15)

- **A field mark on a body's own box hides the body's clip — lift the sprite, not the mark (v0.15, pomo).**
  Symptom: the owner's new spin clip was all but invisible under the tornado's watercolour field.
  Rule: every VFX mark draws above bodies (VfxDirector `WorldZ` 10, `MustReadZ` 30); when a kit's
  clip *is* its skill's picture, the kit raises its sprite's `ZIndex` over the effects for the
  skill's length and restores it after (Pomegraknight `SpinOverEffectsZ` = 31). Why: the director
  draws all marks on the world canvas at fixed z; a field the size of the fighter's box has no hole
  for the body.
- **A probe that taps and reads within two physics ticks at ×8 misses the kit's read (v0.15, pomo).**
  Symptom: PomeCheck's ult and spin probes failed one run in two. Rule: after a `VirtualPad.Tap`,
  await two `ProcessFrame`s before reading (PomeCheck `Press`). Why: kits read buttons in
  `_Process`; at the checks' ×8, up to eight physics ticks pass per process frame.
- **`addclip.py` with several clips on one fighter (v0.15, pomo; fixed in the tool).** Symptom:
  `check` failed for every clip but the last built — each rebuild moved its blocks to the end.
  Rule: a clip already in the scene is rewritten where it stands (its ext line, its sub-resources,
  its library line). Why: `check` compares the whole text.
- **A Rika take made in the web app has no call record (v0.15, pomo).** Rule: give the job a
  `raw_stem` and write the record by hand (`_rika/tornado_owner.json`); several clips can then be
  cut from one take. On the web app's dark teal (#003D3E) turn `key_excess` off — its family test
  needs a key with a channel ≥ 128 — and key by tolerance 90, global 40, fringe 2. Global 40 eats
  her darkest hair in the idle frames 21–23 (unused); check a face before using a frame.
- **A moving field misses a still target in a check (v0.15, pomo).** FlowCheck #15 wanted four
  tornado ticks on a dummy; with the box going with her (and a jump), it now wants all five tick
  cues raised and two on the dummy.
- **A new one-shot cue in a kit's flow trips FeedbackCheck's "only these cues" count (v0.15, pomo).**
  The eruption probe lists the cues a burning E may raise; `s2.patch.lit` (one per patch, never
  per seed) was added to it.

## Checks run (final code)

See the table at the end of this file (filled from the last run). Also during the work:
`dotnet build Fableland.csproj` 0 warnings, 0 errors; `addclip.py check` for her three clips and
PumpKing's and Sifu Pangda's stun (all "as the data says"); PomeCheck windowed with `--shots`.

**PomeCheck** (new, `Scenes/Dev/PomeCheck.tscn`, 27 checks) — proposed text for 40-QA.md:

```bash
Godot --headless --path . res://Scenes/Dev/PomeCheck.tscn      # exit 0 = clean
```
Pomegraknight's v0.15 pass on a bare stage with a virtual pad: E's seeds rise 5–6 m and land
within 9.5 m, all 24 end, none lights a fire unless she burns; burning seeds light patches that
stand on the floor, burn the other side only, merge within 1 m and leave their burn 1.5 s; the
spin plays its three clips at the take's size while she walks and jumps, ignores BA, and draws
her over the effects; the Tab-in burst and the ult. With `-- --shots=/abs/dir` in a window it
saves the screens that `Tools/pome_art/film.py <dir>` turns into the hand-off's pictures (the
seeds' white arcs are the check's trails; the game draws none).

## Shared files touched

- `Scripts/Presentation/Vfx/VfxTable.cs` — her hit rows (+3) and her cue block (+3 rows); nothing else.
- `Scripts/Presentation/Audio/SfxTable.cs` — inside `Pomegraknight()` only (+6 rows).
- `Scripts/Presentation/Audio/Dev/AudioCheck.cs` — three words in her block.
- `Scripts/Presentation/Dev/FeedbackCheck.cs` — the eruption probe allows `s2.patch.lit`.
- `Scripts/Run/Dev/FlowCheck.cs` — probe #15 rewritten for the moving spin.
- `Docs/Feedback.gdd` — §6.1 one row, §6.3 four rows.
- `Tools/rika/sheet.py` (`raw_stem`), `Tools/rika/addclip.py` (in-place rebuild).
- No engine code (`CharacterController` untouched), no `CharacterTable` / `FeelTable` change.

## For `pixo-rewind` (PomeSeed)

`PomeSeed` keeps its state in fields: mutable `_velocity`, `_life`, `_resolved`; set once in
`Init`: `_waveHits`, `_burning`, `_dmgMult`, `_gravityScale`, `_damageOwner`, `_side`, `_cueOwner`,
and the new `_cueAction` ("s2.seed", or "ult.seed" for the ult's). `_sprite` is a cached node; its
rotation is derived from `_velocity` every tick (`Turn()`). `Init` gained an optional trailing
`string cueAction = null`. New exports `FirePatchScene`, `BurningTexture`. A burning seed that
lands lights a `PomeFirePatch` (fields `_life`, `_tick`, `_age`, `_ended`): a rewind that un-lands
the seed leaves the patch it lit.

## Pictures (all in `Docs/_handoff/pomo/`)

| File | Shows |
|---|---|
| `spin_run_jump.gif` | the Fire Tornado while she runs right, jumps, turns, jumps again; the dummy takes ticks |
| `tornado_clip.gif` | the three clips on their own: in, the loop twice, out |
| `tornado_in_frames.png`, `tornado_loop_frames.png`, `tornado_out_frames.png` | each clip's frames beside her idle at one body size (`sheet.py show`) |
| `seed_arc.png` | one E: the 24 arcs (traced) and where the seeds came down |
| `fire_patch.png` | a burning E: the fire patches on the ground |
| `fire_patch_sides.png` | patches lit by hand under a foe and an ally, of each side |
| `seed_and_fire_patch_sprites.png` | the aril, the burning aril, the patch's four frames (3× zoom) |
| `landing.gif` | Pomegranate Drop: the foe at 2.5 m hit and burning, her ally untouched |
| `ult.gif` | Pome Grenade: the burst, the 16-seed fan, the fires |

## Open / follow-ups

- The owner's call on Pome Grenade (numbers, invulnerability, a burst clip).
- The tornado's field mark is dense in watercolour; with the clip in front it reads, but the
  medium's field drawing could be lighter for a body's own field (presentation work, not hers).
- Still from before v0.15: her death clip is never started from `Died` (KNOWLEDGE v0.12.25); `erupt`
  is a 1 s idle hold (Unity's empty clip) — there is no seed-throw pose.
- Higher seeds clip more platforms above her on the way up (they end there, by the GDD's rule);
  worth a look on a platform-heavy map.

## Final check run (on `9c52869`, scratch HOME, headless)

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |
| `Scenes/Dev/PomeCheck.tscn` (new) | OK (27 checks); also windowed with `--shots` (the pictures) |
| `Scenes/Bosses/BossFightCheck.tscn` | OK (298 checks, 13 bosses) |
| `Scenes/Testing/TestingCheck.tscn` | OK (90 checks) |
| `Scenes/Run/FlowCheck.tscn` | OK (100 checks) — #15: 5 tick cues, she walked 2.9 m and rose 7.9 m in the spin |
| `Scenes/Dev/PixolotlAnimCheck.tscn` | OK (240 checks) — her stun rule, PumpKing's and Sifu's loops |
| `Scenes/Run/Zone6Check.tscn` | OK (115 checks) — a thrown seed still falls ×0.5 under ×0.5 gravity |
| `Scenes/Feedback/AudioCheck.tscn` | OK (1117 checks) |
| `Scenes/Feedback/VfxCheck.tscn` | OK (1301 checks) |
| `Scenes/Feedback/FeedbackCheck.tscn` | OK (246 checks) |
| `Scenes/Run/RunWalkCheck.tscn` | OK (2163 checks, 8 worlds) |
| `Tools/rika/addclip.py check` | her `tornado_in` / `_loop` / `_out`, PumpKing's and Sifu Pangda's `stun`: as the data says |

---

# v0.16 — numeric file (session `pomo`, 2026-12-03)

A pure refactor: Pomegraknight's numbers moved out of her code into
`Data/Balance/Protagonists/Pomegraknight.json`; no number changed. Branch fast-forwarded to the
integrator's v0.16.0 (`404a180`) first. Commits, all unversioned:

| Commit | What |
|---|---|
| `c3022f7` | NumbersProbe prints her numbers under their old names, read off live bodies — the "before" (`Docs/_handoff/pomo/numbers_before.txt`) |
| `1d54261` | the file's sections and `PomegraknightNumbers`; her `CharacterTable.Protagonists` row names the type |
| `514cae8` | her kit, seed and fire patch read the file; the old homes deleted; the probe's after-half |
| (this) | this section |

## The file's sections

`basedOn: "Shared/Fighter"`; `body` and `magazine` as data-core left them. Type
`PomegraknightNumbers : FighterNumbers` (not sealed), `Scripts/Data/Numbers/Protagonists/PomegraknightNumbers.cs`,
with `Validate()` (stages ≥ 1, one gap fewer than waves, cones in order, ticks above 0, maxLive ≥ 1).

| Section | Keys (old home) |
|---|---|
| `ba` | `stageDamage` [15, 15, 30] (`ComboDamage`), `rangeM` 4.0625 (`SlashRange`), `halfAngleDeg` 40, `knockbackMps` 3, `swingSlowMult` 0.7, `swingSlowSec` 0.4 (`SwingPenalty*`) |
| `skill1` | `cooldownSec` 10, `burnSec` 5 (`BlushDuration`); `tornado`: `windowSec` 3, `durationSec` 2.5, `tickSec` 0.5, `damage` 15, `halfWidthM` 4, `halfHeightM` 1.25, `pushMps` 2, `defense` 66.7 |
| `skill2` | `cooldownSec` 9, `seedsPerWave` [6, 8, 10] (`_seedsPerWave`), `waveGapsSec` [1, 1.5] (two literals), `speedMps` 18.2, `coneMinDeg` 70, `coneMaxDeg` 110 |
| `ult` (Pome Grenade, a placeholder) | `radiusM` 5, `damage` 80, `pushMps` 8, `liftShare` 0.35 (a literal), `burnSec` 4, `selfBurnSec` 6, `seeds` 16, `coneMinDeg` 20, `coneMaxDeg` 160 |
| `arrival` (Pomegranate Drop) | `radiusM` 3, `damage` 20, `pushMps` 4, `liftShare` 0.35 (the same literal), `burnSec` 2, `selfBurnSec` 3 |
| `shots.seed` | `gravityMps2` 30 (`FallGravity`), `lifetimeSec` 6, `firstHitDamage` 30, `laterHitDamage` 6, `knockbackMps` 2.5 and `stunSec` 0.1 (two literals), `burnSec` 2 |
| `statuses.burning` | `comboMult` 1.5 (`BurnComboMult`) |
| `statuses.firePatch` | `halfWidthM` 0.75, `heightM` 0.6, `lifetimeSec` 3, `tickSec` 0.25, `burnSec` 1.5, `mergeM` 1, `maxLive` 12 |

How it is read: `NumbersPath => PomegraknightNumbers.Path`, a `protected virtual ReadNumbers()`,
and a lazy `N` (the HUD may ask a cooldown before `_Ready`). `InitCharacter` keeps only
`BurnImmune = true`: `MaxJumps = 1` and `ConfigureAmmo` went (the base plays `body` and `magazine`).
A seed is handed its thrower's whole numbers in `Init` (it needs `shots.seed` and, for the fire it
lights, `statuses.firePatch`), so a boss of her kit would throw its own; a seed placed alone
(Zone6Check) reads her file. A fire patch is handed `statuses.firePatch` by `Ignite`. Four public
read-outs stay as views of `N`, for FeedbackCheck: `SlashRange`, `TornadoHalfW`, `TornadoHalfH`
(pixels) and `TornadoDuration` (seconds).

## Left in code, and why (T60 §1)

| Where | What | Why |
|---|---|---|
| `Pomegraknight.cs` | `EDrawRangeM` 6.25 | how far the debug ranges draw E's cone: a picture (was the export `EDrawRange`) |
| | `WalkSpeedThresholdMps` 0.25 | the animator's walk/idle switch |
| | `SpinOverEffectsZ` 31 | draw order over the VFX layer (v0.15) |
| | `_baTelegraph` 0.15, `_eTelegraph` 2.6, the burst ring's 0.35 s | how long the debug ranges show a swing, the eruption, a burst |
| | `% 3` in the combo | the slash clip's variant (three slash clips), not the damage table |
| | 0.625 m seed origin | a fallback for a scene with no `FirePoint` (the marker is wiring) |
| | `BurnImmune = true` | her passive's definition, not a tuning; a switch could join `statuses.burning` if the lead wants every boolean in the file |
| | `HitWeight` names | feedback (hit-stop weight), presentation |
| `PomeSeed.cs` | the floor ray ±0.75 m, the floor normal −0.5 | engineering: what counts as a floor under a landing seed |
| | the burning tint (1, 0.55, 0.3) | presentation, only when no burning texture is wired |
| `PomeFirePatch.cs` | `FadeIn` 0.15, `FadeOut` 0.4, `FrameSeconds` 0.09, the squash 0.35 + 0.65·k | its look |
| | `SameFloorPx` 0.5 m | engineering: a patch this far above or below a landing is another floor's |

The patch's drawn scale (0.75) is no longer a scene line: it is derived from `halfWidthM` when the
patch is lit (T60 §1, a picture that must match a hitbox), and comes out 0.75 as before.

## KNOWLEDGE caveats (text for the lead, tagged v0.16)

- **A field initializer is a home too (v0.16, pomo).** `PomeSeed` had `_life = 6f` beside its
  `Lifetime = 6f` export — two homes for one number that would have split at the first tuning.
  Rule: when a number moves to the file, grep for its value as well as its name; set state from
  the numbers where it is born (`_Ready` for a node placed alone, `Init` for a thrown one).
- **A check that reads a kit's export keeps reading it through a view (v0.16, pomo).**
  FeedbackCheck reads `SlashRange`, `TornadoHalfW/H`, `TornadoDuration` off her body. Rule: keep a
  read-only property of the same name and unit that converts from `N` — the check is untouched and
  the file stays the one home. Grep `Scripts/**/Dev` and `Scripts/Presentation/Dev` for a kit's
  public names before deleting them.
- **A projectile that needs two parts of its thrower's file gets the whole file (v0.16, pomo).**
  The seed needs `shots.seed` and, for the fire it lights, `statuses.firePatch`; handing it the
  kit's numbers object (not one part) keeps a boss of the kit throwing its own, and a seed placed
  alone reads the protagonist's file.
- **A drawing sized to a hitbox is derived, not copied (v0.16, pomo).** The fire patch's sprite
  scale was a scene line equal to its width by coincidence; it is now computed from `halfWidthM`
  when the patch is lit, so a tuned width draws true.

## Probe diff and checks (on `514cae8`, scratch HOME, headless)

`NumbersProbe` after vs before (`numbers_before.txt`): identical, line for line, plus three added
lines — the literals the move replaced, read against the code they came from:

```
> kit Pomegraknight + skill2.waveGapsSec=[1, 1.5] (were WaitAlive(1.0f), WaitAlive(1.5f))
> kit Pomegraknight + arrival.liftShare=0.35 ult.liftShare=0.35 (were -0.35f in FireBurst)
> kit PomeSeed + knockback=160 stun=0.1 (were Units.Px(2.5f), 0.1f)
```

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |
| `Scenes/Data/BalanceCheck.tscn` | OK (91 checks, 9 files); her file 79 keys; lint: `Pomegraknight.cs` 3 const 0 export (was 3 + 33), `PomeFirePatch.cs` 2 const 0 export (was 1 + 7), `PomeSeed.cs` gone from the list (was 5 exports) |
| `Scenes/Dev/PomeCheck.tscn` | OK (27 checks) |
| `Scenes/Testing/TestingCheck.tscn` | OK (90 checks) |
| `Scenes/Run/FlowCheck.tscn` | OK (100 checks) — #15, the moving tornado |
| `Scenes/Run/Zone6Check.tscn` | OK (115 checks) — a seed placed alone reads her file and still falls ×0.5 |
| `Scenes/Feedback/FeedbackCheck.tscn` | OK (246 checks) — through the four read-outs |
| `Scenes/Run/RunWalkCheck.tscn` | OK (2163 checks, 8 worlds) |
| `Scenes/Bosses/BossFightCheck.tscn` | OK (492 checks, 13 bosses), run alone, after the others |

Files touched outside her folder: `Data/Balance/Protagonists/Pomegraknight.json` (her file),
`Scripts/Data/Numbers/Protagonists/PomegraknightNumbers.cs` (new), `Scripts/Data/CharacterTable.cs`
(her row's type only), `Scripts/Data/Dev/NumbersProbe.cs` (her block in `KitLines`, and `int[]` in
`Show`), `Scenes/PomeFirePatch.tscn` (its scale line removed). No other kit, no `BossTable`, no
shared doc.
