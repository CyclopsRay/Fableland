# Hand-off — cleo (Cleopastar, v0.15)

Session `cleo`, branch `claude/v015-cleo-121153`, cut from the lead's `c772692`. Everything is
committed unversioned; the lead bumps the version on merge. Her GDD is `Docs/Cleopastar.gdd`
**v3.0** (the full design, the cue vocabulary, the decisions log).

## What landed

| Ask | As built | Proven by |
|---|---|---|
| 1. Move speed | **7 m/s** (was 10; `Cleopastar.MoveSpeedMps`, set in `InitCharacter` as PumpKing does) — the same call as `pixo` | check: 7.00 m/s |
| 2. Stars | drawn **0.8 m** (a star-fruit slice sprite, was a 1 m disc); foe trigger **2 m** kept; terrain probe **0.2 m on Ground only** — stars cross one-way platforms, solid ground stops them; the foe that sets a star off always takes its blast | check: through a one-way platform, stopped by a wall at 3.75 m, set off 1.6 m from a crab (30 dmg) |
| 3. E → the sun | **Eye of Ra** (`CleoSun`): the star nearest her aim becomes a sun; it catches stars at rest within **10 m** (they drift in at **1.5 m/s** and don't explode on the way), pulls foes within **3 m** (4 m/s), absorbs up to **4** (level 5), grows (disc, ranges, pull, damage); flares on E again or after 8 s: 4 ticks of 10 → 25 (40 → 100 total), stun, execute < 10 %, last tick throws out | check: catch, 1.5 m/s drift, pass a foe unexploded, pull in range only, flare 4 ticks, Shift-fed to 5, cap of five counts it |
| 4. Q → blackholes | **Duat Gate** (`CleoBlackhole` + realm `realm.pl.duat`, ratio **0.5**): drifts 1.5 m/s for 10 s through everything; anyone touching it rides **3 s** (once) in a zero-gravity void, comes out at its projected spot through a **white hole** (3 m, 40, 8 m/s out); she comes out with **5 gliding stars**; her BA inside is a **laser** on the battlefield (0.6 s warning, 1.2 m wide, **70**, to the map's edge, through anything); faint **starlight** marks each rider's way out; the view inside is the battlefield **in windows** on black (`CleoDuatMirror`) | check: born clear, drift, ride 3.03 s, no gravity, white hole 40, one ride each, 2× speed outside, laser through a wall for 70, 5 stars, close at 10 s, refused in another realm, stroke settles; realm check: passage probe |
| 5. Presentation | VFX rows for every cue (21 cues, 6 named hits), 14 sounds (lean: see the audio budget below), 5 feel rows; sprites for the star and the sun (`Tools/cleo_fx/cleo_fx.py`); the sun, blackhole (lens shader), white hole, laser and starlight drawn live | feedback, VFX and audio checks; captures |
| 6. Design | **Royal Audience** landing (`OnSwitchedIn`): foes within 3.5 m kneel 0.5 s, 20 dmg; GDD v3.0 | check: near crab 20, far crab 0; capture |

## Decisions for the owner

1. **Speed 7 m/s** — the same as Pixolotl's call; below the 8 m/s fighters.
2. **Star sizes** — drawn 0.8 m tip to tip; trigger 2 m (your "big to foes"); terrain probe 0.2 m on
   Ground only (your "small to ground", "through the platforms"). Her jump-support volume stays 1 m.
3. **Which star becomes the sun:** the one nearest her aim line (the old Apep's Maw targeting), so
   the sun is "star 1 of 5". With no star out, E does nothing and costs nothing.
4. **The sun doesn't move.** Shift sends stars, not the sun: Shift is how you feed it fast.
5. **Only stars at rest are caught, and caught stars don't explode on foes.** Otherwise foes pulled
   to the sun's heart would set off every star drifting in and it could never grow. Stars in motion
   (a BA in flight, a glider) keep their line and still explode on foes; they're absorbed only by
   touching the sun. So "Shift into a lone sun" grows it at once, "Shift into a sun full of foes"
   spends the stars on the foes. Your call if you'd rather gliders always feed it.
6. **Foe pull 4 m/s, +0.5 per level (to 6)** — your "reasonable force": a walking foe is drawn in,
   a dashing boss can break away. Eased over the last half metre so a foe at the heart is held still.
7. **Growth per absorbed star:** star range +1 m (10 → 14), foe range and flare +0.5 m (3 → 5), disc
   1.2 → 2.8 m, tick 10 → 25. Level 1 deals exactly the old Blackhole's 4 × 10 (your "damage
   remains the same").
8. **How the sun ends:** E again (free) or after 8 s it flares: the old 4-tick sequence (stun 0.2 s,
   execute < 10 %), the last tick throws outward at 6 m/s. The E cooldown (12 s) starts at the cast.
9. **The sun counts as one of her five.**
10. **Blackhole size and motion:** 2 m radius (4 m across), born just clear of her (radius + her hit
    circle + 0.5 m) so falling in is her choice, 1.5 m/s along her aim, 10 s, **stops at the map's
    edge** (it never leaves the map).
11. **Everyone falls in — bosses too — but once.** One ride each per blackhole, so a foe spat out
    beside it isn't swallowed again and again.
12. **No exit border.** The Duat is a passage, not a prison: you leave only when your 3 s end.
13. **Inside:** a void, no ground, no gravity, one soft volume; swimming at about your own speed; a
    jump is a ~5 m stroke that settles in a quarter second (stagnation 0.95, drag 30). A foe drifts on
    the momentum it carried in.
14. **When the blackhole closes**, everyone still inside comes out at once, each with a white hole.
15. **White hole:** 3 m, 40 × her damage multiplier, 8 m/s outward; it hits the rider too when the
    rider is a foe; never her side. (So the blackhole is also a trap: a foe that walks in comes out
    hurt, 3 s later, somewhere else.)
16. **Her five stars** leave the white hole Gliding at the five points of a star (straight up first),
    one volley (the 35 % / 70 % repeated-hit reduction).
17. **Laser:** from her way-out point along her aim (angles survive the projection) **to the map's
    edge** (a ray, not both ways); 0.6 s warning; 1.2 m wide; **70** × her damage multiplier; costs a
    Glow; no five-star cap; the attack interval starts at once.
18. **Shift and E work from inside** through the projection: she aims at the battlefield through the
    windows. (The laser already crosses realms by your design; I let her commands do the same.)
19. **Ult ring 1500** (every protagonist's default, as PumpKing). One blackhole at a time. Refused —
    and free — inside another sub-realm (no nesting).
20. **Starlight:** a faint four-point glint with a teal ring at each rider's way-out point, getting
    brighter as their 3 s run out.
21. **The inside view:** the battlefield at half scale through a lattice of 3.2 m windows with threads
    of gold-and-teal light; no sky, no far layers — its ground, bodies and effects on black. A rider
    sees the battlefield where they'll come out.
22. **From outside the blackhole draws itself** (a lensed horizon, photon ring, accretion swirl) — no
    window onto the inside (it would show riders magnified ×2 near the hole, which reads wrong).
23. **Royal Audience (landing):** foes within 3.5 m kneel (0.5 s stun) and take 20; no shove.
24. **Names:** E is the **Eye of Ra** (the sun swallows the stars at dawn), Q the **Duat Gate** (the
    underworld the sun crosses at night). They replace Apep's Maw and the deferred Constellation Reign.
25. **Her body art is untouched** (your rework TODO stands); effects only.
26. **Sound is lean** (the audio check's 1 MB protagonist budget; half of it is the shared fighter
    rows in her medium): 14 sounds, one render each; the sun's levels are a step up the key at play
    time; one hit sound for all her blows; no sound of their own for the sun's hum, its flare ticks,
    the recast, the flick inside the Duat, the five stars' burst, the refusal, the hole's hum and its
    closing (their pictures carry them).

## Caveats for KNOWLEDGE.md (v0.15)

- **A star's trigger can fire before its blast reaches the foe that set it off** (v0.15, cleo).
  Symptom: a crab 1.6 m from a star's line set it off and took nothing. Rule: the foe that triggers
  an area blast is always in it (`CleoStar.ExplodeNormal(trigger)`). Why: the trigger is the foe's
  body *shape* touching the 2 m circle; the blast tested the foe's centre minus its hit radius — a
  crab's 88 px box reaches 2.69 m out where its hit circle is 0.81 m.
- **A body queued for deletion is gone for a realm's membership** (v0.15, cleo, realms). Symptom: a
  protagonist switched in by Tab inside a riding realm got a whole new ride instead of what was left.
  Rule: `RealmInstance` forgets a member that `IsQueuedForDeletion()` (passing its ride on) and never
  adopts one. Why: the arena queues the old body's free and stands the new one in its place in one
  call; the freed body lingers through physics ticks to the frame's end, so the new one was adopted
  first.
- **A loop bounded by time over shrinking steps may never end** (v0.15, cleo, audio). Symptom: the
  audio check hung forever rendering `cleopastar/ult.laser.warn`. Rule: count a loop whose step
  shrinks (`for (int i = 0; i < 9; …)`). Why: gaps 0.12 × 0.78ⁿ sum to 0.545 s, never reaching the
  0.58 s bound; in a game the first render of the sound would hang its thread.
- **Two taps a process frame apart are one hold on a `VirtualPad`** (v0.15, cleo, checks). Symptom:
  the second Q of a probe never fired. Rule: let the pad see a release (a few ticks) between taps of
  the same button. Why: `JustPressed` is now-and-not-was; with no process frame between them, both
  taps land in consecutive frames and the second frame's "was" is already true.
- **"No gravity" is no acceleration, not no motion** (v0.15, cleo). A passive body (a foe) in a
  zero-gravity medium keeps the velocity it brought in (the passive rule only caps it). Test the
  change in velocity, and give a void enough drag that a stroke or a blow settles.
- **A protagonist's sound bank has a 1 MB budget, and the five together 3.3 MB** (v0.15, cleo,
  audio). Symptom: her first set of sounds cost 2.44 MB and failed the audio check's memory part
  (then 1.25 MB). Rule: one render a row (`Vary(1, …)`, no `Staged` where `Keyed(0, 1)` can step
  the pitch at play time), short bodies, one unnamed `Attack(owner, "")` for every blow, and let
  pictures carry the minor beats. Why: every variant, stage and tag case is a separate PCM clip in
  memory; a fighter's class rows in its own medium already take about 0.48 MB.
- **A sub-realm window or mirror renders the battlefield's world-space backdrop** (v0.15, cleo).
  A `SubViewport` sharing the `World2D` draws the arena's `Background` `ColorRect`; `RealmView` now
  hides it with the far layers while the local player is inside a realm. A capture with its own
  camera on the battlefield while the player is inside shows grey unless it re-shows it.

## Checks run (all green at the end)

All on the final code (commit `6e06034`), headless, under a scratch `HOME`:

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |
| `res://Scenes/Dev/CleopastarCheck.tscn` (new) | **OK (43 checks)** |
| `res://Scenes/Run/RealmCheck.tscn` | **OK (42 checks)** — 6 new in the passage probe |
| `res://Scenes/Bosses/BossFightCheck.tscn` | OK (298 checks, 13 bosses) — one run of three failed `boss ult: in a second of nothing his ring rose 9.4` (BOSS PumpKing's +10/s ring, tolerance 0.6, line 2143); it passed before and on the rerun: a timing flake in a probe I did not touch |
| `res://Scenes/Testing/TestingCheck.tscn` | OK (90 checks) |
| `res://Scenes/Run/FlowCheck.tscn` | OK (100 checks) — her star jump and credit probes |
| `res://Scenes/Feedback/FeedbackCheck.tscn` | OK (251 checks) |
| `res://Scenes/Feedback/VfxCheck.tscn` | OK (1301 checks) |
| `res://Scenes/Feedback/AudioCheck.tscn` | **OK (1122 checks)** — Cleopastar's bank **1009 KB** of 1024; the five protagonists back under 3.30 MB; total 7.92 of 8.00 MB |
| `res://Scenes/MapCreation/MapContentCheck.tscn` | OK (3419 checks) — with `Maps/Realms/pl_duat.json` (run on the kit before the last tuning) |
| Windowed capture (`CleopastarCheck` with `-- --shots=`) | 14 pictures, `Docs/_handoff/cleo/` |

Not run: the run check (`RunWalkCheck`) — no run-flow or save code changed; the realm preload for
a party with her is exercised by the capture's real Arena.

## Shared files touched (outside her own folder)

- `Scripts/Data/RealmTable.cs` — `RealmDef.BorderExit` / `OneRideEach` / `Window` (defaults keep the
  Black Prison as it was), `DuatId` and its row, `"Cleopastar"` as a source.
- `Scripts/Gameplay/Realms/RealmInstance.cs` — the flags; events `Entered` / `Exited(body, reason,
  spot)`; `Members`; `RideLeft`; an adopted body inherits the ride of a member that left; a member
  queued for deletion is gone.
- `Scripts/Presentation/Realms/RealmView.cs` — no window for `Window` off; an optional
  `mainBackdrop` hidden while the player is inside a realm.
- `Scripts/Orchestration/Arena/GameManager.cs` — one line: passes `Background` to `RealmView.Attach`.
- `Scripts/Run/Dev/RealmCheck.cs` — `ProbePassage`.
- `Scripts/Presentation/Vfx/VfxTable.cs` — her block in `Hits` (after Pomegraknight's) and in `Cues`
  (after the projectile row, before PumpKing's head).
- `Scripts/Presentation/Audio/SfxTable.cs` — `Cleopastar();` after `Pomegraknight();`, the method after
  `Pomegraknight()`'s.
- `Scripts/Presentation/Feel/FeelTable.cs` — five rows at the top of `ByCue`.
- New: `Maps/Realms/pl_duat.json` (the void, 96 × 64 m, black canvas, a spawn marker as the anchor).
- Not touched: `CharacterController`, `CombatTargets`, `LocalTime`, `Arena.tscn`, the version trio,
  KNOWLEDGE/Migration/HANDOFF, Sifu Pangda.

## For the lead to fold in

- **The shared audio budget:** the five protagonists' sound banks must total ≤ 3.30 MB (AudioCheck
  §6). Before v0.15: Pomegraknight 736 KB, Pixolotl 564, PumpKing 487, Sifu Pangda 575; Cleopastar's
  is in the last line of this file. With pomo, pixo and pumpking adding sounds too, the merged
  total may go over even if each branch passes alone — run the audio check after the merges.

- `Docs/Feedback.gdd` §6: a §6.x for Cleopastar — the table is in `Cleopastar.gdd` v3.0 "Feedback";
  §6.1's `any / ""` line no longer covers Cleopastar.
- `Docs/Realms.gdd` / `Docs/Tech/T50-REALMS.md`: the Duat as the second sub-realm (a protagonist
  source, a passage: no border, one ride each, no window, a moving anchor, a void whose laws the
  opener lays), the three `RealmDef` flags and the two events; §8's "nothing crosses" now has its
  first designed portal (her laser, and her Shift/E through the projection — TBD #92).
- `Docs/Instructions/40-QA.md`: the Cleopastar check (`res://Scenes/Dev/CleopastarCheck.tscn`, ~70 s
  headless; `-- --shots=/abs/dir` in a window photographs the real Arena).
- `Docs/Instructions/70-MERCHANDISING.md` line 16 cites "Apep's Maw" as an example name.
- The caveats above.

## For pixo-rewind — where the state is

- **`CleoStar`** (`CleoStar.cs`): `_motion` (Flight/Hover/Falling/Gliding), `_direction`,
  `_lastDirection`, `_speed`, `_minimumDistance`, `_maximumDistance`, `_travelled`,
  `_releaseBuffered`, `_flightEnded`, `_hoverRemaining`, `_lifeRemaining`, `_glideElapsed`, `_volley`,
  `_damageMultiplier`, `_launchAmmo`, `_terrainCollisionWaiverRemaining`, `_starVolumeActive`,
  `_absorbed`, `_caught`, `_previousPosition`, and `GlobalPosition`. Presentation only: `_age`,
  `_trail*`, the sprite's rotation. Gone since v0.15: `_blackhole`, `_blackholeSequence`, `_ticksDone`,
  `_tickRemaining`, `_pullSource`, `_pulledFoes`, `_seenFoes`. `RefreshVolume()` re-derives the
  shapes and the star volume from `_motion` / `_absorbed`.
- **`CleoSun`** (`CleoSun.cs`): `Stage` (Shining/Flaring/Over), `_absorbed` (level − 1), `_age`, `_life`,
  `_flareClock`, `_ticksDone`, `_fade`, `_damageMultiplier`, `_side`, `_caught` (the stars it holds),
  `_pulled` (foes under its continuous pull, source `CleoSun:<id>`), and `GlobalPosition`.
  Presentation: `_absorbPulse`, `_shownRadius`.
- **`CleoBlackhole`** (`CleoBlackhole.cs`): `Stage`, `_age`, `_collapse`, `_direction`, `_radius`,
  `GlobalPosition` (it also drives `RealmInstance.MainAnchor`), the counters; the riders and their
  rides live in the `RealmInstance` (`_members`, `_ride`, `_grace`) — rewinding a rider's position
  across the space's bounds would move it in or out of the realm.
- **`CleoLaser`**: `_age`, `Fired`, `_direction`, `_length`, `_damage`, `GlobalPosition`.
- **`CleoWhiteHole`**: presentation after its one blast (`_age`).

## Pictures (all in `Docs/_handoff/cleo/`, captured in the real Arena on `loongs_nest_low_ground`)

- `00_contact_sheet.jpg` — all fourteen at a glance.
- `star_and_sun_sprites.png` — the two new sprites on light, mid and dark grounds.
- `01_landing_royal_audience.jpg` — Royal Audience: two crabs kneel, 20 each.
- `02a_sun_catching_stars.jpg`, `02b_sun_absorbing.jpg`, `02c_sun_fed.jpg`, `02d_sun_flare.jpg` — the
  Eye of Ra catching stars, growing (to level 4 here; a fifth star went to the crab at its heart, as
  designed), and flaring over the crab.
- `03_blackhole_drifting.jpg` — the Duat Gate: the floor bending around it.
- `04_rider_exit_starlight.jpg` — a crab inside; its faint starlight where it will come out.
- `05_white_hole.jpg` — the crab coming out through its white hole (40).
- `06a_inside_the_duat.jpg`, `06b_inside_swimming.jpg` — the view inside: the battlefield in windows.
- `07a_laser_warning_seen_inside.jpg` — the laser's warning, seen from inside through the windows.
- `07b_laser_warning_outside.jpg`, `08_laser_fires_outside.jpg` — the warning and the hit (70).
- `09_her_white_hole_five_stars.jpg` — her own way out: the white hole and her five stars.

## Open / not done

- Her BOSS variant does not exist; stars, the sun and the Duat are written side-aware where it was
  cheap (the sun, the blackhole, the white hole and the laser take her side), the star still fights
  on the Player side (`NOTE(boss)` kept).
- Mutation runs for the new probes were not done (each new rule was seen failing once while I built
  it — the trigger, the ride inheritance, the tap spacing — but not broken on purpose afterwards).
