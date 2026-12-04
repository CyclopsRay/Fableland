# Hand-off: `kh-souls` — the soul and the spawner's third kind (v0.17, unversioned)

Built from `Docs/KingdomOfHorror.gdd` §3, §4, §7.1, §9, §12 (v0.17.5) on branch `claude/kh-souls-50f6c6`,
six commits `kh-souls (unversioned): …` on top of `d161070`. Nothing here bumps the version or touches
`VERSION`, `GameVersion.cs`, the HUD label, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md` or `CLAUDE.md`.

## 1. What was built, and where

| Piece | Where |
|---|---|
| The soul | `Scripts/Foes/SoulFoe.cs`, `Scenes/Foes/SoulFoe.tscn` (layer Foes, mask 0; its collision circle built from `hitRadiusM`) |
| Its picture (a shape drawn by code) | `Scripts/Foes/SoulShape.cs`: pale cyan round ghost, two dark eyes with glints, a wavering tail, a bold dark outline (`Units.ViewPx(3)`), a soft cyan glow; swells to 1.6× and reddens toward the blast. It hangs under the foe's `Sprite2D`, so the telegraph/frost/burn/evolution tints and the hit flash (`UseParentMaterial`) reach it |
| Last Breath, and the one blast | `Scripts/Foes/SoulBlast.cs`: the node left where a level-4+ soul died (swells, raises the `telegraph` loop and a `swell`, bursts, frees itself); `SoulBlast.Detonate` is Burst's blast too |
| Its numbers | `Data/Balance/Foes/Soul.json` · `Scripts/Data/Numbers/Foes/SoulNumbers.cs` (`body`, `haunt`, `wander`, `chase`, `sight` with `fromLevel`, `blast`, `skill1`, `skill2`) · `BalanceRegistry.Foes` row |
| The world defaults | `Data/Balance/Shared/FoeMix.json` · `Scripts/Data/Numbers/Shared/FoeMixNumbers.cs` · `BalanceRegistry.All` (shared). One row today: `KH` crab 50, seagull 0, soul 50 |
| `BaseFoe` hooks (small, all default to today's behaviour) | `FeelsTheMap` (false: no soft volume, no hazard tick or stack), `AggroUnlocked` (virtual; the soul's is `sight.fromLevel`), `SpeedShare` (statuses × a skill's share, for a speed the level does not scale), `UseUp(action)` + `IsUsedUp` + `event UsedUp` (leave unbeaten: no `death`, no `OnDeath`, no husk, freed this frame) |
| Hazards skip it | `Scripts/Hazard/Hazard.cs` `OnBodyEntered`: a `BaseFoe { FeelsTheMap: false }` is never timed, so no tick and no tick cue |
| The spawner's third kind | `Scripts/Missions/FoeSpawner.cs`: `SetComposition(crab, seagull, soul = 0)`, read-only `CrabWeight/SeagullWeight/SoulWeight`, `SpawnSoul`, `event FoeUsedUp` |
| The arena | `GameManager`: `[Export] SoulScene` (wired in `Scenes/Arena.tscn`), `HasSoulSpawn`, `RandomSoulSpawn`, and the mix chosen in `ApplySelectedMapFoeComposition` (§2.13) |
| The map's foe table | `MapDocument.FoeComposition.SoulWeight` (`int?`, never written when absent) · `MapJson` keeps an all-soul table and round-trips the field (its self-test has one) · `MapEditor`'s attributes dialog: "Soul (−1 world's)" |
| Slaughter | `SlaughterMission`: a foe used up (not killed) is owed: one more foe for its wave, from the same table |
| Dictionary | `Data/Dictionary/Foes/Soul.json` (foe, `prototype`, made with `dictionary.py new`, `format`ted) · `DictionaryRegistry.Foes` row · `soul` added to `Realms/KingdomOfHorror.json`'s `foes` |
| Feedback | `VfxTable`: look `soul` (scratchboard, `c4f5ff`/`4fb6cc`/`f4ffff`), rows `haunt` (a closing ring of smoke), `swell` (a closing ring of danger at the blast's real radius) and `s1.breath`/`s2.burst` (one burst to the blast's radius, in smoke). `SfxTable`: motif {12, 6}, rows `haunt`, `s1.breath`, `s2.burst` (`Souls()`). `Medium`: home `KH`, foe class. Its touch raises the foes' `contact`; both swells the foes' `telegraph` loop (its red tint and its sound) |
| Checks listing it | `FeedbackCheck` (its body id), `VfxCheck` (its look, owner, named cues, attacks), `AudioCheck` (its words and attacks, as `HorrorFoes`), `NumbersProbe` (its scene, its kit lines, the foe mix: added lines only) |
| Its check | `Scenes/Foes/SoulCheck.tscn` · `Scripts/Foes/Dev/SoulCheck.cs`: 72 checks, §4 |

## 2. Decisions where the GDD left room

1. **Touching** is the two hit circles meeting (the soul's 0.5 m, a fighter's 0.9 m: centres 1.4 m apart).
   **Burst's 1.5 m is the gap between the two bodies** (`skill2.triggerGapM`), so the swell always starts before a
   touch (at 9 m/s it closes 0.15 m a tick). Measured centre to centre, 1.5 m would leave 0.1 m and a level-6 soul
   would haunt instead of bursting about one time in three.
2. **The chase is 9 m/s at every level**, and still takes what statuses (frozen 0.8×, on fire 1.2×) and a skill's
   move-speed share do to any foe's flying (FOES §6's rule for walking or flying speed). Only the wander takes the
   level's SPD.
3. **"No terrain" includes the map's hazards and soft volumes**: lava, fire and frost tiles never tick on a soul (no
   damage, no stacks, no tick cue), and no soft volume slows or carries it. Every attack still lands, a kit's burn
   included. A soul inside a closeview layer is hidden like any actor (z 0, the hide-behind rule).
4. **The map's edge**: its whole body stays inside the battlefield's rectangle (`IRealmSpaces.MainBounds`), or inside
   the sub-realm's space when one has pulled it in (the Black Prison). There, if its haunt is outside the space, it
   wanders about the realm's centre (`Space.Anchor`). A shove into the edge ends at the edge.
5. **The haunt** is raised as the foes' `contact` hit (`From(soul, "contact")`) with `haunt.stunSec` and
   `haunt.knockbackMps` (0: the GDD names no shove). It needs the hit to land (`TakeHit` > 0): an invincible
   fighter, one in post-hit i-frames, a dead one or a swallowed hit does not use it up, and it tries again next tick.
   A stunned or rooted soul touches no one, as a stunned foe lands no body blow.
6. **The blast** (`blast`: 3 m, 30, 1 s, `knockbackMps` 0) strikes every body on the player's side (the `player`
   group) whose circle it reaches (radius + body radius, KNOWLEDGE v0.1.5) in the realm of the blast's centre. Burst's
   blast is a `s2.burst` hit, Last Breath's a `s1.breath` hit, both `Ranged` (no hold on the source).
7. **Burst**, once started, completes: a stun or the player leaving does not stop it (as the gull's dash telegraph);
   silence only keeps it from starting; a touch during the swell is a plain haunt; a soul killed during the swell
   leaves its Last Breath instead. No cooldown number: it is used up.
8. **Last Breath** treats every death as "by an attack" (a hit, a kit's burn, an execute): the map's hazards can no
   longer kill a soul. Silence does not stop it (a passive). Its damage is the ATK at the moment of death.
9. **Sight** is the player's centre within the circle; nothing blocks it, but a screen (a hiding spot,
   `MapHiding`) still hides a body from it as from every foe; sky cover does not.
10. **`sight.fromLevel` is the soul's own number** (KingdomOfHorror.gdd §3: "it is one number"). T60 §3 and
    `Dictionary.gdd` §2 say unlock levels are `Shared/FoeLevels.json`'s; this is one exception. The dictionary's Chase
    names `Foes/Soul#sight.fromLevel` as its unlock (DictionaryCheck resolves any reference). **Lead: rule, and word
    the exception into T60 §3 / Dictionary.gdd §2 if it stands.** Improved sight, Last Breath and Burst unlock by
    `FoeLevels` like every foe.
11. **The world's default is read by the map's world** (`_mapWorld`, the map's first `Worlds` entry, else `World`):
    no code names a world. The rule: a map entry that names a soul weight is the whole mix; one that names none takes
    its world's `FoeMix` row if there is one; else the map's own crab and seagull, no souls, as today. Consequences:
    a zone-6 or Testing fight dealt a Kingdom of Horror map spawns souls too; **HollowCastle's `dungeon_*` maps (World
    `HC`) spawn none** until `kh-merge` makes them the Kingdom's (or `HC` gets a row).
12. **Seeds**: a mix with no souls draws exactly as before (the same calls on the spawn stream), so no existing
    world's fights change. With souls, one draw over the kinds that are allowed and weigh more than 0.
13. **Where a soul spawns**: any enemy marker except a nest kept for another foe (`foe: crab` / `gull`); a nest may
    name `soul`. The row limits (`CrabMaxCellY`, `SeagullMinCellY`) never apply. It appears at the marker itself (no
    lift), which is its haunt. With no authored map, at the crab's spot.
14. **Slaughter**: a wave is cleared by kills, so a used-up soul is owed: the mission spawns one more foe for that
    wave (same table, same level) before it counts the living. The progress text does not move for it.
15. **The editor**: −1 in "Soul (−1 world's)" means absent. Absent is never written, so a map saved again stays
    byte-compatible until someone sets a soul weight. No map on disk was changed.
16. **The victim's ring** still fills for the hit taken (the fighter's own received rate); "no ult charge" is read as
    no kill credit (nothing was dealt to the soul).
17. `body.externalDampingMps2` is the gull's 18.75 (the GDD leaves it open); `burnDamagePerSec` every foe's 14.
18. **Feedback**: its effects work in its home's medium, scratchboard (the Kingdom's VFX medium today), in pale cyan.
19. **The swell's telegraph has no lane.** The `telegraph` effect draws a lane along a direction (the gull's dash);
    given the blast's 3 m it drew a 3 m bar to one side of a round blast. Both swells raise the `telegraph` loop with
    no reach (the red tint and the foes' telegraph sound stay) plus one `swell` cue, drawn as a ring closing from the
    blast's real radius. A circular telegraph in the effects is the better fix, later (`VfxStyle`, `Telegraph`).

## 3. Caveats, for the lead to file (symptom → rule → why)

```
### A foe that leaves unbeaten must be dead before it is freed (v0.17, kh-souls; designed in)
- Symptom it would have had: a soul used up by its haunt could still be struck later in the same physics
  frame (it is only freed at the frame's end), die, raise `death`, count as a kill and leave a Last Breath.
- Rule: leave through `BaseFoe.UseUp(action)`, which marks the foe dead first (no hit lands, no second exit),
  raises its own cue instead of `death`, skips `OnDeath` and the husk, and raises `UsedUp` for whoever counts
  kills. Never `QueueFree` a living foe and call it gone.
- Why: `QueueFree` defers to the end of the frame; everything that reads `_dead` (hits, hazards, executes)
  still sees a living foe until then.

### An arena mission ticks in _Process: a check that waits physics ticks under a speed-up may wait no frame at all
  (v0.17, kh-souls, found in SoulCheck; a cousin of v0.15.16's)
- Symptom: "a used-up soul is owed to its wave" and "a wave of destroyed souls clears" failed one run in two:
  the check waited three physics ticks for the owed foe, saw none, killed the wave, and the owed foe arrived
  after — so the wave rightly did not clear. A fighter's 1 s stun, timed in physics ticks, read 0.95 s.
- Rule: wait for the state (`Until(…)`), never a count of ticks, for anything `_Process` does — the mission's
  Tick, a fighter's timers (stun, cooldowns). Time a `_Process` timer in process deltas and allow two frames.
- Why: at 8× the engine runs up to eight physics steps a frame, so a few physics ticks can pass with no
  `_Process` in between, and a process delta can straddle the moment a timer was set.

### A map's foe table may now be all souls: its validity is the sum of three weights (v0.17, kh-souls; designed in)
- Rule: `MapJson` drops an entry only when crab + seagull + (soul ?? 0) ≤ 0 or any weight is negative; the old rule
  (crab + seagull ≤ 0) would have silently dropped a "soul 100" table and fallen back to the world's mix.
```

Tooling note (not a caveat): macOS has no `timeout`; a check run as `timeout 600 Godot …` exits 127 and runs nothing.

## 4. Checks

Godot 4.7 .NET, headless, a scratch HOME, one at a time; `dotnet build Fableland.csproj` clean.

| Check | Result |
|---|---|
| `Foes/SoulCheck` (new) | **OK, 72 checks** (four runs of four, the last on the final code) |
| `Bosses/BossFightCheck` (alone) | OK, 492 checks, 13 bosses |
| `Run/RunWalkCheck` | OK, 2163 checks, 8 worlds |
| `Run/FlowCheck` | OK, 100 checks |
| `Run/Zone6Check` | OK, 115 checks |
| `Testing/TestingCheck` | OK, 90 checks |
| `Feedback/FeedbackCheck` | OK, 248 checks (again after the `swell` change) |
| `Feedback/VfxCheck` | OK, 1851 checks (after the `swell` change; 1839 before it) |
| `Feedback/AudioCheck` | OK, 1236 checks (again after the `swell` change) |
| `MapCreation/MapContentCheck` | OK, 4102 checks, 345 tile kinds |
| `Data/BalanceCheck` | OK, 181 checks, 25 files (`Foes/Soul` 30 keys, `Shared/FoeMix` 6); the lint lists nothing of the soul's |
| `Data/DictionaryCheck` | PASS: 48 entries (4 foes), 2259 checks, 0 errors, 0 warnings; `dictionary.py check`: the law holds |
| `Dev/NumbersProbe` before/after | only added lines: `foe SoulFoe …` (17), `kit Soul …` (3), `foeMix KH …` (1). Every crab and seagull line unmoved |

Seen at exit, not the soul's: `SoulCheck` ends with one leaked `Area2D`, and `RunWalkCheck` with five, one per arena
built; a `--verbose` run names it an `Area2D` whose orphan name is `TsunamiHazard` (the arena's), nothing the soul
makes (it has no `Area2D`).

What SoulCheck covers: through a wall and a floor (chasing a player on the far side, rising from inside the floor);
a fire hazard sets a crab beside it on fire and not the soul; a shove into the map's corner ends at the edge, body
and all; the wander (every point within 8 m of its haunt, a new one every 2–4 s, 5.4 m/s at level 2, no chase with
nobody in sight); the haunt at levels 1 and 4 (15 × ATK, the 1 s stun, used up, one `haunt` and no `death`, her ring
only for the hit she took, no Last Breath); no haunt on an invincible fighter, and one at once when she is hurtable;
the scope (level 2: 7.5 m seen, 8.5 m not; level 3: 11.5 / 12.5; level 1 never, even struck); 9 m/s chasing at
levels 2 and 8; Last Breath (level 4 inside and just past its reach, level 5 silenced, level 3 none: one `death`
each, the swell where it died, the blast 0.5 s later, 30 × ATK and the stun); Burst (stops at a 1.5 m gap, holds
still, bursts 0.5 s later for 30 × 2 and the stun, one `s2.burst`, the telegraph started and stopped once, no
`death`; touched in the swell it haunts instead; silenced it never swells and haunts); the real arena on
`horror_sea_level` (mix 50/0/50, sixty spawns by weight with no gull, each soul's haunt its marker, a soul used up
on the player owed to its Slaughter wave, a wave with a destroyed soul cleared) and on `vk_sunset_beach` (its own
60/40, forty spawns, no soul). Not covered by a probe: a boss fight's two arrivals (they come through the same
`SpawnWave` → `SpawnOne`, and the mix is chosen the same way for every mission); a soul pulled into a sub-realm.

## 5. Pictures

`Docs/_handoff/kh-souls/`: `soul_through_wall.png` (a level-1 soul half inside the wall at the foot of the castle
climb), `soul_chasing.png` (a level-2 soul flying out of that wall at the player, the aggro mark over it),
`soul_swelling.png` (a level-6 soul stopped beside her, swollen and red, its danger ring closing from 3 m). The real
arena on `horror_pumpkings_castle` (its wood), taken by `SoulCheck -- --shots=<dir>` in a window, with the HUD and
the debug overlay hidden and the camera at twice the game's zoom so a 1 m soul reads.

## 6. Open

- **The lead's documents**: `KingdomOfHorror.gdd` §4/§7.1 and `FOES.gdd` §4a "built" lines; T60 §2's folder list
  (`Shared/FoeMix.json`); T60 §3 / `Dictionary.gdd` §2 on `sight.fromLevel` (§2.10); `CLAUDE.md` and `40-QA.md` §2: add
  `res://Scenes/Foes/SoulCheck.tscn` for the soul, the spawner and the map's foe table.
- **The merge (`kh-merge`)**: give the castle district its souls — relabel the `dungeon_*` maps' world to `KH`, or add
  an `HC` row to `Shared/FoeMix.json` (a retired world's fights are dealt the Kingdom's maps anyway).
- **The dictionary**: no lore (the GDD has none) and no picture (`art` null) until the soul's art exists.
- **The editor's nest**: a nest's `foe` prop can name `soul` and the arena honours it, but the editor's ⚙ does not
  offer it yet, and `MapContentCheck` does not check a soul weight or a soul nest.
- **Not built, by design**: a soul's sound beyond its three rows (its aggro/death/hit fall back to the foes');
  its picture beyond a code-drawn shape (§10 of the GDD).
