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

## Review fixes (the lead's read-only review of `f06be48`, fixed on `1d33f76`)

Merged the integrator (`1d33f76`, v0.15.8) first — a fast-forward; in my area it brought only
pixo-rewind's `CleoStar.Rewind.cs`, whose fields are untouched. Then, finding by finding:

| # | Finding | Fix | Probe |
|---|---|---|---|
| 1 HIGH | Duat riders could come out inside or under the map's ground (the exit clamped into the battlefield's rectangle, which holds its floor, then took the nearest free spot within 4 m — down included — or the embedded spot) | `BodyPlacement.OpenAirNear` (used by `RealmInstance.Exit` whenever the battlefield's bounds are known): the spot if the body fits; else not below within 4 m; else straight up its column to the first free spot (the surface over any floor); else up the nearest column, a metre at a time either way, that has room (an edge wall solid to the top); else the old any-direction search; every candidate inside the battlefield | `CleopastarCheck.ProbeRealMapExits` on two real maps built by the arena's own builder — `vk_pomegranate_orchard` (2-cell floor) and `loongs_nest_high_ground` (24-cell floor, a 4-cell edge wall solid to the top): a crab pushed 20 m below the anchor, a seagull left to dive, a crab headed past the left edge and under the floor, her holding Down — each must come out clear of ground, with ground below, on the map |
| 2 MEDIUM | Map props (`MapHitTarget`: bells, shake-trees) and Māra's mirror image rode the Duat | `RealmInstance.CanRide`: only a body that moves itself rides — a `CharacterBody2D` that is a combat target and not `IRealmImmune`; used by the pull and by adoption | a Duat opened on an orchard shake-tree leaves it where it stood; `CanRide(new MaraImage())` is false |
| 3 MEDIUM | No nesting never fired in a real arena: the hole is placed on the battlefield before `Realm.Open` tests where the *opener* is | `HandleSkillUlt` (and `CleoBlackhole.Begin`) refuse when **she** is in any sub-realm: `ult.refused`, the ring kept | `ProbeDuatRefused` now opens the prison for **her** side, so she is not silenced and Q really runs: it must raise `ult.refused`, open nothing and keep the ring |
| 4 LOW / bad | `RealmInstance.Close` asked a freed member its id (`ObjectDisposedException`); the hole ticks before its realm, so a member freed the frame before the collapse threw there and left an invisible realm swallowing bodies | `Close` skips a member that is freed, out of the tree or queued for deletion; `CleoBlackhole.Collapse` lets go of its realm and inside in a `finally`; its `_ExitTree` closes a realm left open whatever its stage | `RealmCheck.ProbeCloseWithAFreedMember` (a member freed, then a close in the same frame: no throw, the realm closed); `ProbeDuat` frees a rider on the tick before the hole's 10 s and then walks a crab where it stood: not swallowed |
| 5 LOW | Royal Audience struck before the arena hydrated her (no run ATK) and its ult charge was then overwritten by the ring's load | deferred to the end of the switch's frame, as Pomegraknight's landing | `ProbeLanding` runs the arena's order (the hook, `HydrateRun` with ATK +50, the ring loaded at 100): the near crab takes 30, and her ring ends above 100 |
| 6 LOW | A laser past the map's projection, aimed away, spent a Glow and did nothing | `CleoBlackhole.LaserReaches` is asked before the Glow is spent: such a shot is refused, free | `ProbeDuat` puts her way out 10 m past the left edge and aims left: no Glow spent, no laser |
| 7 LOW, pre-existing | After a Tab round trip her stars credited a freed body, and her Shift/E cooldowns came back at 0 (the only protagonist without the save/load overrides) | the body switched in sets itself as the stars' thrower and adopts her sun (`CleoSun.Adopt`) and hole (`CleoBlackhole.Adopt`); `SaveCooldownsToState` / `LoadCooldownsFromState` carry Nut's Decree's and the Eye of Ra's cooldowns | `ProbeTabRoundTrip`: old body queued for its free, a new one in its place — the star's thrower and the sun's are the new body, and the Eye of Ra's cooldown comes back at 11.9 s |

**Each fix broken once** (the seven reverted together, the probes kept): the Cleopastar check failed
19 times, each by name — the laser's Glow spent (4 → 3); the realm still open after the close and a
crab swallowed where the hole had stood; Q heard as `ult.cast`, a hole opened, the ring 0; the
landing 20 not 30 and the ring left at 100; three Tab failures; every deep rider on both maps
"NOTHING BELOW, OFF THE MAP" (the old exit put them just under the map's bottom edge); the prop
rode; the mirror image could ride. The realm check failed `ObjectDisposedException, still active`.
Restored, both pass.

### Caveats for KNOWLEDGE.md (from the review, v0.15)

- **A sub-realm's way out must land in open air, not in "the nearest free spot"** (v0.15 review,
  realms). Symptom: riders of the Duat came out under the map (a 2-cell floor: the nearest free
  spot was just below the map's bottom edge) or embedded in it (a 24-cell floor: nothing free within
  4 m); a seagull, steering for its battlefield height 1250 m below the void, did it every ride.
  Rule: `BodyPlacement.OpenAirNear` — never below, then up the column, then up the nearest column;
  candidates inside the battlefield. Why: the battlefield's rectangle holds its floor, so clamping
  into it lands deep projections in solid ground, and "nearest" counts the void under the map.
- **Only bodies that move themselves ride a realm** (v0.15 review, realms). Symptom: an orchard's
  shake-tree and a bell (map hit targets in the `enemy` group) were carried off by the Duat and,
  one ride each, stayed displaced all fight. Rule: `RealmInstance.CanRide` — a `CharacterBody2D`
  combat target, not `IRealmImmune`. Why: the pull walked the target groups, and every `ICombatTarget`
  is in one; of the four kinds of target, only fighters and foes move.
- **A realm opener's "no nesting" must be asked of the caster, not of what it places** (v0.15
  review, Cleopastar). Symptom: from inside a same-side Black Prison her Q opened a blackhole at the
  battlefield's top edge and spent the ring. Rule: test `Realm.Of(caster)` before placing anything.
  Why: the hole is clamped onto the battlefield first, so `Realm.Open`'s own test of the opener's
  position always passed; and the old probe's prison was the enemy's, so silence hid it.
- **Whoever closes a realm may run before the realm's own tick** (v0.15 review, realms). Symptom: a
  rider freed the frame before the Duat's 10 s made the close throw, and an invisible realm kept
  swallowing bodies. Rule: `Close` skips members freed, out of the tree or queued for deletion; an
  opener lets go of its realm in a `finally`. Why: the hole is the realm's earlier sibling, so it
  ticks first; the realm forgets a freed member only on its own tick.
- **A Tab landing that deals damage is deferred to the end of the frame** (v0.15 review,
  Cleopastar; as Pomegraknight's). The arena hydrates the incoming body (run ATK, the ring) right
  after `OnSwitchedIn`.
- **A protagonist with cooldowns overrides `SaveCooldownsToState` / `LoadCooldownsFromState`**, and a
  body that adopts projectiles on switch-in makes itself their thrower (v0.15 review, Cleopastar).
- **A merged branch's new art needs `--import` in the worktree** before checks: Pomegraknight's new
  seed sprites made his scene fail to load ("No loader found") until imported.

### Checks after the fixes

All on `63d9e9a` (the fixes and probes), after `--import` for the merged art, headless, under a
scratch `HOME`:

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |
| `res://Scenes/Dev/CleopastarCheck.tscn` | **OK (64 checks)** — 21 new: the seven fixes, two real maps |
| `res://Scenes/Run/RealmCheck.tscn` | **OK (44 checks)** — the freed-member close is new |
| `res://Scenes/Bosses/BossFightCheck.tscn` | OK (390 checks, 13 bosses) |
| `res://Scenes/Testing/TestingCheck.tscn` | OK (90 checks) |
| `res://Scenes/Run/RunWalkCheck.tscn` | OK (2163 checks, 8 worlds) |
| `res://Scenes/Run/FlowCheck.tscn` | OK (100 checks) |
| `res://Scenes/Feedback/FeedbackCheck.tscn` | OK (246 checks) |
| `res://Scenes/Feedback/VfxCheck.tscn` | OK (1726 checks) |
| `res://Scenes/Feedback/AudioCheck.tscn` | OK (1206 checks) — Cleopastar 1009 KB; Pomegraknight 892, Pixolotl 802, PumpKing 761, Sifu Pangda 575; total 8.57 of 9.00 MB |
| `res://Scenes/MapCreation/MapContentCheck.tscn` | OK (3419 checks, 344 tile kinds) |

## Round 2 — the owner's answers (2026-12-02)

Fast-forwarded to the lead tip `ebe1ff7` (v0.15.9), imported, built; then the five changes.

### What changed

| # | The owner | As built | Proven by |
|---|---|---|---|
| 1 | "Just shoot stars in 5 directions, and bounce back enemies within 2m"; "the same as she walks out from the black hole" | **Heliacal Rising** replaces Royal Audience: foes within **2 m** thrown back at **8 m/s** × poise (no hit, no stun, no damage); then the white hole's **five gliding stars**, straight up first; deferred to the end of the switch's frame so the stars carry her run's ATK | `ProbeLanding`: 5 stars born, each with the hydrated ×1.5; the crab at 1.5 m thrown; no `switch.land` hit |
| 2 | "the sun still can be casted by her Shift … a stronger bullet she can fire at anytime" | Nut's Decree **shoots a shining sun** like a gliding star (20 → 40 m/s, a 3 s line), still pulling foes, absorbing stars it touches; it **flares at its level** where it meets a foe (hit circle within 2 m of its heart, or its disc + 1 m), solid ground (0.3 m probe, Ground only) or its line's end. A Decree aimed at the sun's own disc (×1.5) **feeds it** instead — it stays | `ProbeSunShot`: into a crab 13 m off (flew, burnt on it, ≥ 40), into a wall (burnt at its face), into the sky (burnt at 3.02 s); `ProbeSunFed` still feeds to 5 |
| 3 | "Stars should also deal dmg on the way if touching the enemies" | a caught star still never explodes, but **grazes each foe its body touches, once: 10** × her multiplier (`s2.graze`) | `ProbeSunCatches`: a caught star passes over a crab, grazes it once (10, or 20 through its Soft Shell) and is absorbed |
| 4 | "Both way, not only where she points to, but also the back" | the laser runs along her aim line **both ways through her way-out point, edge to edge**; same warning, width, damage, one Glow; refused (free) only when its whole line misses the map | `ProbeDuat`: crabs ahead (through a wall) and behind both take 70; a level line 10 m over the map is refused, no Glow spent |
| 5 | "Please refer to the image I provided" (the tesseract) | `CleoDuatMirror`'s shader: live windows (4.5 m, graded amber/brown/steel, framed) in a slowly drifting lattice; between them each window's edge **smeared outward into time strands** (steel, amber, teal, cream highlights, light running along them, darker crossings); down each corridor a **second lattice recedes** toward a wandering vanishing point with converging rays; a **porthole** round the rider always shows the window they'll come out of. ≤ 3 texture reads a pixel, the same one `SubViewport` | captures `r2/03a–03c`, `04a` |

The no-gravity swimming inside is unchanged. Kept as the owner said: the stars, who rides, the
starlight, the white hole, the names, the sun's growth and the hole's motion.

### Decisions for the owner (round 2)

1. **The arrival's name: Heliacal Rising** — the dawn rising of Sopdet (Sirius) that opened the
   Egyptian year: a star appearing, five points of light. Royal Audience's kneel and damage are gone.
2. **Throw speed 8 m/s** (the white hole's), times the foe's poise, as PumpKing's landing shove;
   invincible foes are not thrown. Foes within 2 m usually also take a star (the stars leave from
   her centre and their trigger is 2 m) — that is the arrival's damage.
3. **The shot sun flies a gliding star's line** (same speed and 3 s), so a Decree's stars and sun
   arrive together; its trigger is the stars' 2 m ("big to foes") and grows with its disc; it stops
   where it flares. Its 8 s life keeps running: shoot it in time.
4. **Aim the Decree at the sun to feed it** (the stars glide in and it stays); anywhere else, the sun
   goes too. This keeps the round-1 feed combo the owner did not reject.
5. **The graze is 10**: a third of a star's 30 and one level-1 flare tick — enough that drifting in
   matters, small enough that growing the sun still beats exploding its stars (four caught stars
   add at most 40 to a foe at its heart, a whole level-1 flare). Once per foe per star; "touching" is
   the star's body (0.4 m) reaching the foe's hit circle.
6. **Both ways means the whole line** through her way-out point; it is refused only when that line
   misses the map entirely (before, a laser aimed away from the map could be refused even though its
   back half would cross it).
7. **The tesseract is a 2D reading** of the stills: the rooms are the battlefield's windows, the
   strands are their edges smeared, the depth is a second lattice and rays toward a vanishing point;
   no tilted room (a perspective view of the battlefield would break the rider's reading of where
   they come out). Windows grew 3.2 → 4.5 m and the gaps 0.32 → 1.1 m so the strands have room; the
   porthole guarantees the rider's own window.
8. **The sun is on the rewind tape** (`CleoSun.Rewind.cs`, cheap: ~40 lines): as a *body* — wound back
   past its making it waits where it was made (the star it came from is not given back); a shining
   sun only, its flare and its absorbed stars are outcomes.

### Caveats for KNOWLEDGE.md (round 2, v0.15)

- **A probe of a short-lived state must fit inside it** (round 2, cleo). Symptom: "she comes out
  with 5 gliding stars (0)" passed and failed by turns: the probe's swim, stroke, laser and refusal
  took longer than her 3 s ride, so she left mid-step and the stars were counted late, 3 m away.
  Rule: order the presses so each lands in the window, assert the state at each press, and count
  what a moment makes as it is born (`NodeAdded`), not by where it is afterwards.
- **A trapped foe takes no shove** (round 2, cleo, checks). Symptom: the arrival's throw moved a
  probe's crab 0 m. Rule: `ApplyTrapped` lasts its whole duration — don't hold a body you mean to
  push. Why: the probes hold crabs still with a 1 s trap each tick.
- **A timed object in a capture or probe can expire before the scripted press** (round 2, cleo):
  the sun's 8 s ran out while a capture waited, and it flared in place instead of flying. Script
  the press inside the life.
- **A Decree that moves a sun must not shoot it at itself**: aimed at its own disc the direction is
  undefined; treat that aim as "feed" (round 2, cleo).

### Shared files touched (round 2)

`VfxTable.cs` (her block: `s2.shot`, the `s2.graze` hit, the landing's hit row removed);
`Docs/Realms.gdd` §12b, `Docs/Tech/T50-REALMS.md` §13, `Docs/Feedback.gdd` §6.9, `Docs/VFX.gdd`
(her line), `Docs/Audio.gdd` (her row). Her own: `Cleopastar.cs`, `CleoStar.cs`, `CleoSun.cs`,
`CleoSun.Rewind.cs` (new), `CleoLaser.cs`, `CleoBlackhole.cs`, `CleoDuatMirror.cs`, her check and
captures, `Docs/Cleopastar.gdd` (v3.1). Not touched: Pixolotl's and PumpKing's kits, the engine.

### Checks (round 2)

On `0336b86` (code, shader, pictures), after `--import`, headless, under a scratch `HOME`:

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |
| `res://Scenes/Dev/CleopastarCheck.tscn` | **OK (68 checks)** — stable on three runs; new: the arrival, the graze, the sun shot ×3, the laser both ways and its refusal |
| `res://Scenes/Run/RealmCheck.tscn` | OK (44 checks) |
| `res://Scenes/Bosses/BossFightCheck.tscn` | OK (390 checks, 13 bosses) |
| `res://Scenes/Feedback/FeedbackCheck.tscn` | OK (246 checks) |
| `res://Scenes/Feedback/VfxCheck.tscn` | OK (1726 checks) |
| `res://Scenes/Feedback/AudioCheck.tscn` | OK (1206 checks) — Cleopastar still 1009 KB (no new sound); total 8.57 of 9.00 MB |
| `res://Scenes/Testing/TestingCheck.tscn` | OK (90 checks) |
| `res://Scenes/Run/RunWalkCheck.tscn` | OK (2163 checks, 8 worlds) |
| Windowed capture (`CleopastarCheck -- --shots=`) | 15 pictures; 12 kept in `r2/` |

Not run this round (not on the list): FlowCheck, MapContentCheck — no map or run-flow code changed.

### Pictures (round 2, `Docs/_handoff/cleo/r2/`, the real Arena on `loongs_nest_low_ground`)

- `01a_arrival_shove.png`, `01b_arrival_five_stars.png` — Heliacal Rising: the crab beside her
  thrown, the five stars leaving her.
- `02a_sun_catching_stars.png` — the sun catching stars (level 3), a crab 12 m off.
- `02b_sun_shot.png` — Nut's Decree shoots the sun: its comet's tail, on its way to the crab.
- `02c_sun_flare_on_crab.png` — the shot sun flaring where it met the crab (at the frame's edge: the
  camera follows her).
- `03a_duat_inside.png`, `03b_duat_inside_swimming.png`, `03c_duat_inside_still.png` — **the new
  inside**: the battlefield's windows in a lattice of time strands, the receding lattice down the
  corridors, the porthole round her.
- `04a_laser_warning_seen_inside.png` — the laser's warning seen through the windows.
- `04b_laser_both_ways_warning.png`, `04c_laser_both_ways_fires.png` — from outside: the warning and
  the beam running both ways through her way-out point.
- `05_her_way_out.png` — her white hole and five stars.

## Round 3 — the Duat's inside, as the owner described it (2026-12-03)

The owner rejected the tesseract (r2-cleo-tesseract: change) and described the inside again; every
other round-2 change was kept. Built on my round-2 tip (`0dbf61f`); no merge was asked for.

### What changed

`CleoDuatMirror` only (presentation; no gameplay, no engine). The round-2 windows, strands and
porthole are gone.

| | As built | The owner's words |
|---|---|---|
| The view | one camera on the battlefield at the rider's **way-out point** (`RealmInstance.ToMain` of the rider), at a fighter's own zoom — what a fighter's camera sees there (36 m × 20 m) — drawn at **30 %** of the screen, its aspect kept | "a camera tracing the main project position in the main realm … resized to 30 % of the full screen" |
| The stripes | **21 a side** (42 across a line through the view), growing the unit from 30 % to **40 %**: ~0.24 % of the screen per stripe per side (2.7 px across, 1.5 px down at 1152 × 648). Stripe **k** = the view's edge as it was **k × 0.1 s** ago, its edge pixels drawn outward (clamped) — the streaks; a corner takes the corner pixel | "its outliner is repeating the edge of the view with a delay of 0.1 s, that has 21 (42 in total in both sides) stripes, enlarging the view to 40 %" |
| Moving | the view follows at once; the stripes keep their delays, so the edge ripples outward behind it over 2.1 s | "when the player is moving, the background view is updating too, but the edge also change" |
| The paving | the 40 % unit tiles the whole screen with no gaps, every tile the same view, the middle tile on the screen's centre — so the rider stands over their own way-out point | "pave densely the whole screen" |
| The void | the battlefield's sky and far layers stay hidden inside (`RealmView`), so a view's empty space — and its smeared edge — is black | (round 1: "the background is replaced by the void black") |

### Cost (T40)

The view renders at its drawn size (346 × 194 at 1152 × 648; its camera at the fighter's zoom × 0.3),
not the screen's. Only its edges are kept: every 0.1 s its frame is read back (one GPU→CPU sync of
~270 KB) and its four edge lines go into a ring of 21 rows — one (2W + 2H) × 21 RGBA texture
(1080 × 21, ~90 KB), uploaded at 10 Hz. One full-screen quad paves it; the shader reads two
textures at most a pixel. Nothing of this runs unless the local player rides a Duat.

### Readings (for the owner)

1. **"21 (42 in total in both sides)"** — built as the lead read it: 21 stripes on each side, 42
   across a line through the view. *The other reading* (21 in all, ten and a half a side) would make
   each stripe twice as wide (~0.48 % of the screen) and the ripple half as long (1.05 s), with the
   same 40 % unit.
2. **"The main project position"** — read as the main protagonist's position on the battlefield;
   from inside the hole that is the rider's way-out point (it moves twice as fast as the rider swims,
   the ratio 0.5, which is why the view sweeps when she moves).
3. **The view's zoom** — a fighter's own (a full screen of battlefield shrunk to 30 %), not the
   ratio's 2× wider view of round 1: the owner names a camera tracing a position, sized to a share
   of the screen.
4. **The tiles are fixed to the screen** (the paving does not scroll; the views in it do), centred on
   the rider so the middle tile's centre is her way-out point.

### Caveats for KNOWLEDGE.md (round 3)

- **A delayed effect needs only what it shows of the past** (round 3, cleo, rendering). The stripes
  show a view's edge 0.1–2.1 s back: keep the four edge lines of each past frame (a 21-row ring
  texture, read back at 10 Hz), not 21 frames. Why: 21 frames of a 346 × 194 view would be ~5.6 MB
  of GPU memory and 21 viewports; the edges are 90 KB and one readback.
- **A `ViewportTexture` read back with `GetImage()` is the last rendered frame**, after a GPU sync;
  keep it small (render the view at its drawn size) and infrequent (10 Hz here).

### Checks (round 3)

On `d370038`, headless, under a scratch `HOME`:

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |
| `res://Scenes/Dev/CleopastarCheck.tscn` | OK (68 checks) |
| `res://Scenes/Feedback/VfxCheck.tscn` | OK (1726 checks) |
| `res://Scenes/Bosses/BossFightCheck.tscn` | OK (390 checks, 13 bosses) |
| Windowed capture (`CleopastarCheck -- --shots=`) | the inside entering, still, moving, turning, still again — `r3/` |

The headless checks never draw the inside (no local player rides with a window); the pictures are
its proof.

### Pictures (`Docs/_handoff/cleo/r3/`, the real Arena on `loongs_nest_low_ground`)

- `01_inside_entering.png` — just in: the paving starts with every stripe the same edge.
- `02_inside_still.png` — standing still: each tile the live view at 30 %, framed by its stripes to 40 %.
- `03_inside_moving.png` — swimming up and right: the views have followed her way out, the stripes
  still show the edge where it was — stepped streaks trailing the ground's edge.
- `04_inside_turning.png` — turning back left: the ripple runs the other way.
- `05_inside_still_again.png` — settled again.

## v0.16 — numeric file (2026-12-03)

Her numbers moved out of code into `Data/Balance/Protagonists/Cleopastar.json`, read through
`CleopastarNumbers` (`Scripts/Data/Numbers/Protagonists/CleopastarNumbers.cs`, `: FighterNumbers`,
not sealed). A pure refactor: no number changed (the probe, below).

### The file's sections

| Section | What | Keys (value) |
|---|---|---|
| `body`, `magazine` | data-core's | hp 180, 7 m/s, 2 jumps; 5 Glows, +1 per 1.5 s |
| `ba` | Star Shot | `maxStars` 5 (stars and sun together), `speedMps` 12, `minDistanceM` 8, `maxDistanceM` 60 |
| `skill1` | Nut's Decree | `cooldownSec` 3 |
| `skill2` | the Eye of Ra | `cooldownSec` 12 |
| `ult` | the Duat Gate | `lifeSec` 10, `radiusM` 2, `driftMps` 1.5, `spawnGapM` 0.5; `void` {`stagnationIndex` 0.95, `drag` 30}; `whiteHole` {`radiusM` 3, `damage` 40, `knockbackMps` 8, `burstStars` 5}; `laser` {`warnSec` 0.6, `halfWidthM` 0.6, `damage` 70, `knockbackMps` 3} |
| `arrival` | Heliacal Rising | `shoveRadiusM` 2, `shoveMps` 8, `stars` 5 |
| `shots.star` | one star | `lifeSec` 16, `hoverSec` 1, `fallMps` 0.5, `coreRadiusM` 0.4, `blastRadiusM` 2, `terrainProbeRadiusM` 0.2, `terrainWaiverSec` 0.2, `damage` 30, `grazeDamage` 10; `jumpVolume` {`radiusM` 0.5, `stagnationIndex` 0.1, `gravityIndex` 0.1}; `glide` {`startSpeedMps` 20, `maxSpeedMps` 40, `rampSec` 1.5, `lifeSec` 3, `maxDamage` 100, `maxKnockbackMps` 6, `repeatHitMult` [1, 0.65, 0.3]} |
| `shots.sun` | the sun | `lifeSec` 8, `recastAfterSec` 0.25, `maxLevel` 5, `coreRadiusM` 0.6, `coreGrowM` 0.2; `stars` {`rangeM` 10, `rangeGrowM` 1, `pullMps` 1.5}; `foes` {`rangeM` 3, `rangeGrowM` 0.5, `pullMps` 4, `pullGrowMps` 0.5, `pullEaseM` 0.5}; `flare` {`ticks` 4, `tickSec` 0.2, `damage` 10, `damageGrow` 3.75, `stunSec` 0.2, `executeBelowShare` 0.1, `lastTickKnockbackMps` 6, `lingerSec` 0.1}; `shot` {`startSpeedMps` 20, `maxSpeedMps` 40, `rampSec` 1.5, `lifeSec` 3, `triggerMinM` 2, `triggerOverCoreM` 1, `terrainProbeRadiusM` 0.3, `terrainWaiverSec` 0.1, `feedAimCoreMult` 1.5} |

No `statuses`: she applies none of her own (the flare's stun is a hit's). `_note`s carry the owner's
numbers (the sun's 10 m, 1.5 m/s and 3 m; the flare's "its damage remains the same") and why the
void's drag is 30.

**How they are read.**
- The kit: `NumbersPath => CleopastarNumbers.Path`, `protected virtual ReadNumbers()`, a lazy `N`
  (Sifu's recipe), so a boss of hers swaps the path and the type, never the code. `InitCharacter` no
  longer sets `MoveSpeed` or calls `ConfigureAmmo`: the base plays her `body` and `magazine`.
- What she makes takes its part from her: `star.Numbers = N.Shots.Star` **before** `AddChild` (its
  `_Ready` sizes its shapes), `sun.Begin(…, N.Shots.Sun)`, `hole.Begin(…, N.Ult)`; the hole hands
  `ult.laser` to each laser and `ult.whiteHole` to each white hole. One made without them reads her
  file (BossFightCheck's tape stage places a star alone).
- `CleoGlideVolley(repeatHitMult)`: the table replaces the `switch` of 1 / 0.65 / 0.30.
- `CharacterTable.Protagonists`: her row is `typeof(CleopastarNumbers)`.
- Kept as properties computed from the file, since others read them: `Cleopastar.MaxStars`,
  `CleoStar.VisualRadius` / `NormalRadius`, `CleoSun.MaxLevel`.
- `CleopastarCheck` reads her file (`Nums`) where it read the constants.

**Decisions in the move (the lead rules):**
1. **The laser is in `ult`, not `shots`.** The brief named it in both lists; it exists only inside the
   Duat and the GDD has it under Q. Moving it is a key rename.
2. **The arrival's stars are a key of their own** (`arrival.stars` 5). One constant
   (`BurstStarCount`) served the white hole's burst and the arrival, but they are two of the owner's
   numbers (round 1: five stars out of the white hole; round 2: "just shot stars in 5 directions"),
   so two keys, both 5.
3. **The sun's shot keeps its own speed keys** (`shots.sun.shot`: 20 → 40 m/s over 1.5 s, 3 s),
   equal to the star's glide (`shots.star.glide`). They were two sets of constants, so two sets of
   keys. Making the shot read the star's glide would be a design call; not done.
4. **`FeedAimShare` 1.5 is `feedAimCoreMult`:** `…Share` means [0, 1] to `BalanceRules`, and 1.5 is a
   multiple of the disc's radius.
5. **Six literals moved with the constants**, each printed by the probe beside the literal it
   replaced: the volley's 1 / 0.65 / 0.30, the star's jump volume (0.1, 0.1), the sun's pull ease
   (0.5 m) and flare linger (0.1 s), the void's stagnation (0.95) and drag (30).

### Left in code (T60 §1, for the lead's ruling)

- **Presentation.**
  - `CleoDuatMirror`: `ViewShare` 0.30, `UnitShare` 0.40, `Stripes` 21, `StripeDelay` 0.1 s, `Z`
    −150. This is the owner's picture of the inside; nothing plays by it.
  - `CleoSun.FadeSeconds` 0.35. It fades after its flare, having let go of everything. Also its
    drawing: rays, rings, breathing, the 0.4 s absorb pulse, the flare's 0.55 shown radius.
  - `CleoBlackhole`: `OpenSeconds` 0.3; `CollapseSeconds` 0.45, because the realm closes when the
    collapse starts and the rest is drawing; `LensReach` 2.4; `Z`; the swallow pulse; the way-out
    starlight.
  - `CleoWhiteHole.LifeSeconds` 0.7. It hits once, when it starts.
  - `CleoLaser.BeamSeconds` 0.35. It burns once, when the warning ends; the beam is only drawn for
    that long.
  - The star's drawing: spin 9 / 1.2 rad/s, the halo, the picture's 0.46 tip scale, `TrailLength` 10.
- **Engineering.** `CleoLaser.FallbackLengthM` 120 (a stage with no map); `LaserReaches`' 0.5 m (a
  line shorter than that misses the battlefield); the Duat's walls (2 m thick, just past its art);
  epsilons; the rewind tape's flags (`RewindMotionMask`, `RewindReleaseBuffered`, `RewindGliding`).
- **Rules, not numbers.** The void's `GravityIndex` / `GravityScale` / `SinkSpeed` 0 (the owner's
  zero-gravity void), `Swimmable`, `MediumKind "kit"`.
- **The realm's** (`RealmTable`; realm files are T60 §9): the Duat's ratio 0.5, `RideSeconds` 3,
  `ArtExtentM` 48, its map.

### Caveats for KNOWLEDGE.md (v0.16, cleo)

- **What a kit spawns needs its numbers before `AddChild`, and a fallback** (v0.16, cleo, data).
  Symptom: a star sizes its trigger, probe and volume in `_Ready`; numbers handed to it after
  `AddChild` (as `Init` arguments are) would come too late. Rule: the thrower sets
  `star.Numbers = N.Shots.Star` before `AddChild`, and the star's `Numbers` getter falls back to the
  identity's file, so a star a check places alone still has numbers. Why: `_Ready` runs inside
  `AddChild` (the gull's poop is the same case).
- **`…Share` is [0, 1]** (v0.16, cleo, data). A const named `FeedAimShare = 1.5` cannot keep its
  name in a file: `BalanceRules` fails a share above 1. Name the key by what the number is (`…Mult`,
  a multiple), not by what the const was called.

### Probe and checks (v0.16)

**NumbersProbe** (`res://Scenes/Dev/NumbersProbe.tscn`), with her 65 old names added first
(`5326617`, under their old names, exports in px as they were), before and after the move:
identical, all 408 lines, plus six added lines, one per literal that moved, each showing the
literal it replaced:

```
kit Cleopastar +literal arrival.stars=5 (was BurstStarCount, 5, shared with the white hole)
kit Cleopastar +literal star.glide.repeatHitMult=[1, 0.65, 0.3] (was 1, 0.65, 0.30)
kit Cleopastar +literal star.jumpVolume stagnationIndex=0.1 gravityIndex=0.1 (was 0.1, 0.1)
kit Cleopastar +literal sun.foes.pullEaseM=0.5 (was Units.Px(0.5f))
kit Cleopastar +literal sun.flare.lingerSec=0.1 (was + 0.1f)
kit Cleopastar +literal ult.void stagnationIndex=0.95 drag=30 (was 0.95, 30)
```

The fighter lines (`fighter Cleopastar body.*`, `magazine.*`) and `table Cleopastar ammo` are
unchanged without her `InitCharacter` setting them: the base plays them from her file.

**Checks** (headless, a scratch `HOME` each):

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |
| `res://Scenes/Data/BalanceCheck.tscn` | OK (91 checks, 9 files); her file: 96 keys, every section |
| `res://Scenes/Dev/CleopastarCheck.tscn` | OK (68 checks) |
| `res://Scenes/Feedback/VfxCheck.tscn` | OK (1750 checks) |
| `res://Scenes/Run/RunWalkCheck.tscn` | OK (2163 checks, 8 worlds) |
| `res://Scenes/Testing/TestingCheck.tscn` | OK (90 checks) |
| `res://Scenes/Bosses/BossFightCheck.tscn`, alone | OK (492 checks, 13 bosses; its tape stage places a star alone, which reads her file) |

BalanceCheck's lint for her folder, after: 17 numeric consts and no exports (before: 59 and 23).
`CleoSun.cs` 29 → 1 (`FadeSeconds`), `Cleopastar.cs` 2 + 7 exports → 0, `CleoStar.cs` 1 + 16
exports → 1 (`TrailLength`), `CleoBlackhole.cs` 13 → 5, `CleoLaser.cs` 6 → 2; `CleoDuatMirror.cs` 5 and
the rewind flags (3) unchanged. Every one left is listed above.

**Not this change:** CleopastarCheck's log has about 85 engine lines "Parameter "t" is null"
(`texture_2d_get`), from round 3's `CleoDuatMirror.KeepEdges` reading the view back under the
headless renderer (the dummy server has no textures; it returns null and the mirror skips it). They
were in round 3's run too (85). A one-line guard (no readback when the display server is headless)
would silence them; not done here (a pure refactor).


## Open / not done

- Her BOSS variant does not exist; stars, the sun and the Duat are written side-aware where it was
  cheap (the sun, the blackhole, the white hole and the laser take her side), the star still fights
  on the Player side (`NOTE(boss)` kept).
- Mutation runs: done for the seven review fixes (above). The first set of probes (the trigger, the
  ride inheritance, the tap spacing) was each seen failing once while I built it, not broken on
  purpose afterwards.
