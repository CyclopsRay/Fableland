# Realm bosses: each world's own hero at its 4-1 (session `realm-bosses`, for v0.19.0)

Started 2026-12-11 by the `Horror Kingdom map design` session, after the project review named realm
bosses as the next version. Today BOSS PumpKing stands in at every capital (`BossTable.StandIn`, the
owner's rule of v0.11.0). Four heroes with a home have full kits and no boss: Pomegraknight (VK),
Cleopastar (SL), Sifu Pangda (BM) and Pixolotl (TF). The Deserted and the Palace of LOOING have no hero
and keep the stand-in.

**State: built as v0.19.0 on the owner's "Yes, as proposed" (2026-12-11), v0.19.1 on their next message (bigger,
slower bosses and the new HUD, §5) and v0.19.2 on "Let's do 0.8x slower, then merge and push" (every boss at 0.8 of
its pace, §7), all on `claude/sad-goldstine-d02ccc`, merged into `main` and pushed with v0.19.2. BOSS Pixolotl is
v0.19.3 on the owner's "Do Pixolotl next, then Cleopastar" (2026-12-12, §8), committed on the same branch and merged
into `main` at v0.21.3 (with the dynamic-water line's v0.20.0–v0.21.2) on the owner's "Merge" (2026-12-13); not pushed.
BOSS Cleopastar is v0.21.4 (§9), committed on the same
branch and merged into `main` on the owner's "Merge" (2026-12-13); not pushed. The line pauses there (§10): BOSS Sifu
Pangda waits for his rework, and the Banboo Maze keeps the stand-in.** What was built and measured is §4, §5, §7, §8
and §9, the owner's open choices §6, §8, §9 and §10; the proposal (§1–§3) is kept as it was answered. Read before writing it: `FOES.gdd` §8,
`Scripts/Bosses/` (`BossFighter`, `BossBrain`, `BossPumpKing`), `Data/Balance/Bosses/PumpKing.json`,
`BossTable.cs`, the four heroes' GDDs and files, `VanillaKingdomMaps.gdd` B1 and B2.

## 1. One rule for every boss (FOES.gdd §8.2, TBD #2): recommended

A boss is its hero with three times the HP, steady on its feet, and its signature move turned up one
notch. This is BOSS PumpKing's row, which the owner has already tuned, applied to every boss:

| | The rule | BOSS PumpKing (built) | BOSS Pomegraknight |
|---|---|---|---|
| HP | 3 × the hero's own, × the day's foe level | 600 (his 200) | 600 (her 200) |
| Damage | 0.6 of the kit's, × the day's ATK | 0.6 | 0.6 |
| Poise | takes 0.4 of a shove and 0.25 of a stun | same | same |
| Ring | fills by itself (+10 a second) and +5 a point dealt or taken | same | same |
| Signature | one notch on the move that defines the hero | 3 heads a throw; Soul Form every 10 s (his 14) | Blush every 7 s (her 10) |
| The rest | the hero's own: speed, other cooldowns, magazine. No held item. No evolution and no speed from the day (TBD #31 unchanged) | | |

By this rule Cleopastar's boss has 540 HP, Sifu Pangda's 900 and Pixolotl's 450. Each one's notch is
proposed when that boss is built.

**Why this rule.**
- The fight shows the player the kit they are about to recruit, move for move.
- HP and poise make it a boss and not a duel.
- The notch follows the owner's own PumpKing calls: a stronger signature and a quicker key skill.
  A blanket "every cooldown ×0.75" would blur every tell.
- The held item stays reserved: nothing on the Foe side can hold a wonder item yet, and making that
  possible is a system of its own.

## 2. The first hero: Pomegraknight, the Vanilla Kingdom (recommended)

- **VK is the default home.** Its capital is the boss most runs meet, so her boss replaces PumpKing
  where he is seen most.
- **Her kit is the reference kit and is ready to be a boss.** Its file says so ("a boss of her kit would
  override NumbersPath … and play this same code"), and the GDD already sends her fire patches at the
  player for a BOSS Pomegraknight.
- **She is fully animated:** slashes and burning slashes, ignite, erupt, the tornado's three parts,
  stun and dead.
- **Her brain is the simplest of the four:** chase and cut. Sifu Pangda's air moves still show his idle
  pose; Cleopastar's art is being redone and her ultimate is a sub-realm; Pixolotl's tape and rewinds
  are the hardest to drive.
- **After her, by how hard the brain is:** Sifu Pangda (BM), Cleopastar (SL), Pixolotl (TF).

A run begun in VK as Pomegraknight meets her own mirror at its capital and recruits nobody new. A run
begun in the Kingdom of Horror already does the same with PumpKing.

### Her brain: what she presses, and when

PumpKing holds perches and lobs from the height. She rushes in: she leaves her perch and fights where
you stand. The arena's perches only place her at the start, on the one farthest from you, as for every
boss. Both VK boss maps take her unchanged: B2 the Royal Garden (52 × 30 m; terraces, hedges, the
gazebo) and B1 the Castle Sea Wall.

Legs, most urgent first:

| Rule | When | Does |
|---|---|---|
| stick | her Fire Tornado is spinning | walks onto you and stays on you (the 8 × 2.5 m box is centred on her); jumps when you are above |
| chase | you are out of her reach (4 m) | runs at you at 10 m/s (*not 12 burning: see §4, follow-ups*); jumps for a ledge you are on or a step that blocks her; drops through a platform when you are below |
| face | you are in reach | stands and faces you |

Hands, most urgent first:

| Rule | When | Presses |
|---|---|---|
| grenade | her ring is full and you are within 5 m | Q, the Pome Grenade: 48 in 5 m at foe level 1, and Burning |
| tornado | Blush's 3 s window is open and you are inside the box (4 m either side, 1.25 m up or down), or the window is about to close | Attack: the Fire Tornado in place of slash 1 (9 a tick, 5 ticks) |
| blush | Blush is ready and you are within 6 m | Shift |
| seeds | E is ready and you are within 7 m but out of her reach, or on a ledge above her | E: three waves, burning seeds and fire patches whenever she is alight |
| slash | you are in her 80° cone and have been for 0.3 s | Attack, one tap a swing as her magazine allows: 9 / 9 / 18 (13.5 / 13.5 / 27 burning) |

**Her tell is the 0.3 s in reach before she cuts:** she stops and faces you. Her swings land on the frame
she presses (the kit's hits are not on the clips' frames yet). Without the tell, a boss that decides
every 0.15 s would cut a player the moment they stepped into reach. Her other opening is the kit's own:
after her third swing the magazine is empty for 0.75 s.

**How the fight should play (to be measured):**
- She closes the gap fast.
- Every 7 s she bursts into flame, spins through you for 2.5 s (the spin pushes you out at 2 m/s and she
  follows) and throws burning seeds that set the lawn alight.
- She casts the Grenade each time her ring fills, about once in two and a half minutes of a quiet fight
  and sooner the harder it is (PumpKing's rates).

### What gets built once the owner says yes

- `BossPomegraknight : Pomegraknight` on the Foe side, `Scenes/Bosses/BossPomegraknight.tscn`, and the
  brain above.
- `Data/Balance/Bosses/Pomegraknight.json`, based on `Protagonists/Pomegraknight`:
  - `skill1.cooldownSec` 7;
  - the boss block: 600, 0.6, 0.4 / 0.25, ×1, 10 / 5, 0.15;
  - the brain's thresholds above.
- `Data/Dictionary/Bosses/Pomegraknight.json`, started with `dictionary.py new`; VK's realm entry names
  `boss_pomegraknight`.
- The VK row in `BossTable`, so that `HomeBossOf("VK")` returns her.
- BossFightCheck probes: she chases, cuts after her tell, blushes and spins, throws seeds and bursts.
  The run check finds her at VK's 4-1.
- Main is merged: this branch fast-forwarded to v0.18.4 on 2026-12-11, and the first commit here is
  v0.19.0. No merge into `main` and no push without the owner's word.

**Landed on `main`: v0.18.4** (`c40e362`, merged and pushed on the owner's "Merge and push" of 2026-12-11;
`main`, `LocalTimeScale` and `origin` are at it). This branch fast-forwarded to it the same day, before
anything was built. What that means here:
- **Caveats go in the topic skills, not in KNOWLEDGE.md.** KNOWLEDGE.md is now the conventions core
  and its caveats live in seventeen `.claude/skills/fableland-*/` files. A new caveat goes at the top of
  the matching file: boss caveats in `fableland-foes-bosses`, kit caveats in `fableland-kits-combat`.
- **The VK boss map is the compact one.** `Maps/vk_royal_garden.json` is the owner's compact layout
  (52 × 30 m), and `vk_royal_garden_compact.json` is gone. Its two `core.perch` markers sit 2.5 m and
  17 m from the west edge and the player spawns at 49.5 m, so she opens on the far west perch.
  The half-HP add wave comes from a crab nest on the gazebo's plinth (26 m) and a gull nest 10 m
  up over the west hedge (12.4 m). Her probes and the run check use this map.
- **The version and three doc fixes.** The first commit here takes the trio from 0.18.4 to 0.19.0.
  It also carries three doc fixes the lead asked for, made in the working tree on 2026-12-11:
  - `HANDOFF.md` §0, first bullet: v0.18.4 is merged and pushed. It said the merge and the push
    waited for the owner.
  - `HANDOFF.md` §0: the owner's editor-saves item is closed. Seven old saves were archived to
    `user://maps_archive_2026-12-11/` on the owner's word; checked on disk, no saved map now shares
    a shipped id.
  - `VanillaKingdomMaps.gdd` B2: the "Boss." paragraph is rewritten from the shipped map, and the
    "What happens" paragraph's sides are swapped to match (east: the player's; west: the boss's).

## 3. Questions for the owner

Each question has a default. "Yes, as proposed" takes all four defaults.

1. **First hero:** Pomegraknight? Or Sifu Pangda, Cleopastar, or Pixolotl.
2. **The rule:** 3× HP, 0.6 damage, PumpKing's poise and ring, one notch? Or one change for every boss
   in your words, "larger magazine, quicker CD": every cooldown ×0.75 and one more round in the magazine.
3. **Her notch:** Blush every 7 s? Or a four-swing combo, or none.
4. **Her ultimate is still a placeholder** ("I'll design their Ult later"). The boss casts it, and your
   design will replace it for both of them? Or she casts nothing until you design it. Her GDD asks that
   nothing come to depend on the placeholder; the brain would read only its radius from her file.

**The owner's answer (2026-12-11): "Yes, as proposed"** — all four defaults: Pomegraknight first; the rule;
Blush every 7 s; she casts the placeholder Grenade, and the owner's design will replace it for both.

## 4. Built: v0.19.0 (2026-12-12)

**Files.**
- `Scripts/Bosses/Pomegraknight/BossPomegraknight.cs` (her class and brain), `Scenes/Bosses/BossPomegraknight.tscn`
  (inherits `Scenes/Pomegraknight.tscn`).
- `Data/Balance/Bosses/Pomegraknight.json` and its type `Scripts/Data/Numbers/Bosses/BossPomegraknightNumbers.cs`
  (`basedOn` the hero's; `skill1.cooldownSec` 7; the `boss` block; a `brain` block with every threshold of her rules,
  validated: a tell above 0, a stop inside her reach, a last call inside Blush's window).
- `Data/Dictionary/Bosses/Pomegraknight.json` (started with `dictionary.py new`); her protagonist entry, VK's realm
  entry and the two capital rewards (Yukai's Rope, TwistedReality) link it.
- `BossTable.Pomegraknight`, in `Rows` after PumpKing: `HomeBossOf("VK")` and `ForWorld("VK")` return her.
- The kit gained one read-only view, `Pomegraknight.TornadoWindowLeft` (Blush's window), for her brain and the checks.
- `Scripts/Bosses/Dev/BossFightCheck.Pomegraknight.cs` (her probes) and `Scenes/Dev/BossPomegraknightShots.tscn`
  (`Scripts/Bosses/Dev/BossPomegraknightShots.cs`), which films her fight in a window:

      open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" --log-file /abs/log \
           --resolution 1152x648 --fixed-fps 60 res://Scenes/Dev/BossPomegraknightShots.tscn \
           -- --out=/abs/dir [--map=res://Maps/vk_castle_sea_wall.json]

**Her brain as built** is the proposal's, with three refinements found while building and filming:
- **Her tell counts from the decision that first sees the player in her cone,** so the whole 0.3 s passes after she
  has seen them. The cone is `MeleeCone`'s own test (4.06 m, 40° either side, widened by the player's radius) about
  the way she faces.
- **Her legs stop within a decision's travel** (the v0.15.3 caveat): never less than `brain.acrossWithinM` (0.75 m)
  or her speed × 0.15 s × 0.75, whichever is more.
- **Her seeds at a player above her wait until she is within 7 m across.** The pictures showed her throwing them from
  40 m at a player on the Royal Garden's 6 m terrace (they fall around her); a caveat in `fableland-foes-bosses`.

**Checks (all green on the final build).**
- **BossFightCheck: OK (547 checks, 14 bosses).** Her lines, at foe level 1:
  - 600 HP, ×0.60, Blush every 7 s (the hero's 10), the hero's magazine and 10 m/s.
  - She reaches a player 12 m off in 0.8 s and cuts 0.33 s after she sees them in her cone, standing. Her combo is
    three swings 0.33 s apart, then the 0.75 s reload.
  - Against a still player, five swings cost 18 HP. Each landed slash starts the player's 0.8 s of i-frames, which take
    the swings after it.
  - Blush to the spin: 0.17 s. A player set down 5 m away mid-spin has her back on them, 0.4 m across; each tick
    deals 9.
  - Seeds: at once at a player 6 m off on the flat; at a player on a ledge 6 m up and 20 m across she holds them, then
    throws 1.5 s in, 5.6 m across.
  - Onto a 5 m ledge in 1.4 s; down through it to a player below in 0.4 s. The Grenade: 48 on a player 3 m off.
  - The real Arena, both VK boss maps: she opens on the farthest perch (39.6 m off on the Castle Sea Wall, 47.0 m on
    the Royal Garden), first hurts a player at the spawn after 3.8 s and 6.6 s, then in ten seconds slashes 9 times,
    blushes and spins twice, throws her seeds once; beating her resolves the mission, recruits Pomegraknight, and
    her body frees itself.
  - **Mutation runs:** a brain that cuts with no tell fails two checks (a cut 0.00 s after sighting; moving 10 m/s at
    the swing); without the stick rule she closes only to 2.0 m and fails one; the old unbounded seeds rule fails the
    20 m ledge probe.
- **RunWalkCheck: OK (2076 checks, 7 worlds):** VK's boss reads 720 HP ×0.72 on day 11.
- **BalanceCheck: OK (233 checks, 34 files). DictionaryCheck: PASS (55 entries, 2705 checks).** The numbers probe runs
  (917 lines; no number moved, so there is nothing to compare).

**Pictures** (sent to the owner): `realm-bosses/boss_pomegraknight_mirror.png` (the mirror match on the Castle Sea
Wall: the player's Pomegraknight left, BOSS Pomegraknight right under the red mark) and
`realm-bosses/boss_pomegraknight_moments.png` (the Royal Garden, Blush, the tornado, the seeds, the Grenade).

**Follow-ups, not done here.**
- **Blush's +20 % move speed is in her GDD but not in her kit.** `Pomegraknight.gdd` (Shift — Blush) lists it; Blush
  sets Burning, and only the separate OnFire status (`_fire`, ×1.2) speeds a body. The hero and the boss both run 10
  m/s while burning. The owner's call: build the bonus, or strike the line.
- **PumpKing's "black prison walk-out" probe is flaky:** it failed once in five BossFightCheck runs (0.98 s against
  0.89 s), in a run whose only change was to her seeds rule, which runs after it. Unrelated to her; worth a look.
- **Her first contact is always Blush when it is ready** (the blush rule outranks the slash), so the fight opens on the
  tornado. As designed ("Blush is her power window"); the owner may want it otherwise once they play it.
- **Next heroes, one at a time, by the same rule:** Sifu Pangda (BM), Cleopastar (SL), Pixolotl (TF). Each needs its
  notch named first.

## 5. Built: v0.19.1 (2026-12-12) — bigger, slower bosses and the new HUD

The owner's message after v0.19.0, with a hand-drawn sketch of the HUD (quoted whole in `Docs/HUD.gdd`):

> 1 The BOSS usually looks bigger than the normal player, and move slower, so we can give player a chance to fight
> back. 2. The BOSS needs a HP bar on the top middle of the game, and it doesn't show the HP unless in DBG mode. […]

**Bigger and slower** (`FOES.gdd` §8.2). Every boss in a hero's body (BOSS PumpKing, BOSS Pomegraknight, and zone 6's
nine on the stand-in) is fielded at **1.5 ×** its body, 3 m, as tall as zone 6's bosses drawn as bosses, and runs at
**0.6** of its kit's pace: BOSS PumpKing 4.8 m/s, BOSS Pomegraknight 6 m/s, slower than every protagonist (the slowest,
Sifu Pangda, runs 6.5 m/s).
- Two new keys in every boss file's `boss` block, `sizeScale` and `gaitScale` (validated: [0.5, 3] and (0, 2]); the
  hero-bodied bosses' files carry the owner's rule in a `_noteSize`.
- `CharacterController.SetBodyScale` grows the whole node where it stands: its feet stay put, every child (sprite,
  shapes, fire point, hit boxes) scales, and `HitRadius`, `Feet` and the crown scale with it. Numbers stay in metres:
  her slash still reaches 4.06 m.
- The pace is a new body trait, `GaitScale` (running, in the air, a soul's flight), not `MoveSpeedScale`: a fighter's
  swim speed is its move speed, and at 0.6 of it a boss holding Up in the sea still sank (0.36 m/s down). Swimming is the sea's pace for every body.
- `BossSenses` gained `Feet`, `TargetFeet` and `Rise` (feet to feet): her jump and drop rules read heights feet to
  feet, since a larger body's centre stands higher over the same floor.
- **Her stall rule** (`brain.stallSec` 0.4, `brain.stallMoveM` 0.25): running at the player, if her feet have moved
  less than 0.25 m across in 0.4 s she jumps. At 1.5 × she landed on the gazebo's finial in the Royal Garden (the
  spike on top of its dome's one-way roof) and pushed against it for the rest of the fight; it is no wall, so the old
  rule ("a step that stops her": `IsOnWall`) never fired.
- The bosses drawn as bosses (the Ferryman, Asura, Māra: their own kits) keep their own size and pace.

**The HUD** (`Docs/HUD.gdd`, the owner's sketch):
- The boss bar, top middle: the boss's face in the middle, changing at the protagonists' HP thresholds; its HP grows
  out to both ends and shrinks back to the middle; the item it holds in a circle over its face; numbers only in debug
  mode. A blow leaves a pale chip over the HP lost, which then drains; the bar shakes, the face flinches, sparks fly
  from both ends of what is left. A defeat fades it.
- The player's HP is a ring round the portrait (outside the ult ring); the old top-left bar (`HpBlockBar`) is gone.
  The HP in numbers only in debug mode.
- The item circle (F) is always there, the pale `item_empty` when nothing is held.
- The lives as hearts, top left.
- Every HUD picture comes from the fight's realm's folder first, then its world's main realm's, then the default set
  (`UiSkin`); 18 new default SVGs in `Assets/Sprites/UI/`.
- The boss mission feeds the bar through `Mission.BossBar` (`BossBarState`) and no longer through the secondary bar.

**Checks (all green on the final build):**
- **HudCheck: OK (124 checks, was 35)**: the skin rule, the ring and its chip, the numbers in debug mode only, the item
  circle, the hearts, the boss bar (faces, blow, shell, lock, fade), the layout. A mutant raising the blow before the
  fills move (sparks at the bar's ends: the first build's bug) fails it.
- **BossFightCheck: OK (615 checks, was 547)**: a new probe fields all 14 bosses and measures each one's size, feet,
  pace (4.8 / 6.0 m/s for the hero-bodied, 10 / 10 / 3 for the Ferryman, Asura and Māra) and her hit radius against
  the hero's. The probes that moved a fielded boss now place and measure its feet (`StandAt`): placed by its centre at a
  2 m body's height, a 3 m body's feet start inside a one-way ledge and fall through it. Her lines now: reaches a
  player 12 m off in 1.3 s; onto a 5 m ledge in 1.7 s, down in 0.4 s; set 5 m off mid-spin she closes to 0.2 m; on her
  arenas she first hurts a player at the spawn after 6.2 s (the Castle Sea Wall) and 10.6 s (the Royal Garden).
  Without the stall rule the Royal Garden fight fails.
- **RunWalkCheck: OK (2076)**, reading the boss bar where it read the secondary bar. **FlowCheck: OK (100).**
  **BalanceCheck: OK (233). DictionaryCheck: PASS (2705). KhMapsCheck: OK (3391).** `dotnet build`: 0 warnings.

**Pictures** (sent to the owner): `realm-bosses/v0191_boss_size_and_hud.png` (the Castle Sea Wall: the player left,
BOSS Pomegraknight half again as tall on the right, the whole new HUD), `v0191_boss_bar_blow.png` (a blow on her bar),
`v0191_debug_numbers.png` (debug mode), `v0191_status_clusters.png` (the five protagonists' clusters) and
`v0191_boss_bar_closeup.png`. The shot tool's new `--hurt-boss` strikes her a fifth of her HP every 1.5 s and saves
each blow.

## 6. The owner's open choices after v0.19.1

- ~~**The Ferryman and Asura run 10 m/s.**~~ Answered 2026-12-12: every boss runs at 0.8 of its kit's pace (§7).
- **Hearts in a run.** A run has no lives (a fall ends it), so the hearts show one heart, which empties when the player
  falls. Hide them in a run instead?
- **The bosses without a hero's faces** (zone 6's, the placeholder crab) wear the generic mood faces on the bar until
  theirs are drawn.
- **The Switch slot** is not in the sketch; it is kept, past F.

## 7. Built: v0.19.2 (2026-12-12) — every boss at 0.8 of its pace, then merged and pushed

The owner, after v0.19.1: "Let's do 0.8x slower, then merge and push". Asked which bosses, they picked "Every boss at
0.8×" (one rule for all: BOSS Pomegraknight 8 m/s, BOSS PumpKing and the zone-6 stand-ins 6.4 m/s, the Ferryman and
Asura 8 m/s, Māra 2.4 m/s).

- **Files:** `boss.gaitScale` is 0.8 in all fourteen boss files; the two `_noteSize` notes say so. Sizes are unchanged
  (1.5 × for a hero's body, 1 for the bosses drawn as bosses). The placeholder boss crab is a foe with its own file
  (`Bosses/BossCrab.json`, no gait) and keeps the crab's walk.
- **Her legs:** at 8 m/s the boss check failed on the Royal Garden ("she must slash, blush and spin": slash 0). A trace
  showed her, after her spin, standing on a one-way rail 0.9 m above the player and at their x, in reach, so her legs
  ran "face", while the player was straight below her centre and outside her slash's 40° cone. Nothing moved either
  of them for the rest of the fight. Now "chase" also runs when the player is in reach but too steep for the cone
  (`CouldStrike`, the cone `MeleeCone` strikes, as she would face): she jumps up to them, or holds Down to drop through
  (and steps toward them, off a solid edge). A caveat in `fableland-foes-bosses`.
- **The check's rule:** BossFightCheck's size-and-pace probe now asks for one pace for every boss, below 1, and each
  boss slower than its kit. It no longer asks a hero's boss to be slower than every protagonist: at 8 m/s, BOSS
  Pomegraknight outruns Sifu Pangda's 6.5.
- **Measured** (BossFightCheck, foe level 1): she reaches a player 12 m off in 1.0 s; onto a 5 m ledge in 1.5 s, down in
  0.4 s; set 5 m off mid-spin she closes to 0.0 m; at a player 6 m up and 20 m across she throws her seeds 1.7 s in,
  6.9 m across. On her arenas she first hurts a player at the spawn after 4.7 s (the Castle Sea Wall) and 7.7 s (the
  Royal Garden), then in ten seconds slashes 10 and 7 times. BOSS PumpKing walks 5 m back to his perch in 0.7 s and
  jumps back onto a 5 m ledge in 1.6 s; his soul home is unchanged at 4.1 s.
- **Checks (all green on the final build):** BossFightCheck OK (618 checks, 14 bosses), RunWalkCheck OK (2076),
  FlowCheck OK (100), HudCheck OK (124), BalanceCheck OK (233), DictionaryCheck PASS (2705).
- **Landed:** v0.19.0, v0.19.1 and v0.19.2 fast-forwarded onto `main` and `LocalTimeScale` and pushed, on the owner's
  word above.

## 8. Built: v0.19.3 (2026-12-12) — BOSS Pixolotl, the Forgotten's own

The owner, asked whether BOSS Sifu Pangda should be next: "Do Pixolotl next, then Cleopastar". Built by §1's rule;
`FOES.gdd` §8.3c is her design, `Pixolotl.gdd` her boss section.

- **Her notch, my choice, the owner's to change:** RANIBOBER every **10 s** (the hero's 15), a cut as deep as the two
  before it (Blush 7 of 10, Soul Form 10 of 14). It is `skill1.cooldownSec` in `Data/Balance/Bosses/Pixolotl.json`.
  The rest is the rule: 450 HP (3 × 150), ×0.6, poise 0.4 / 0.25, PumpKing's ring, 1.5 ×, 0.8 of her pace (5.6 m/s).
- **She keeps her distance** (BOSS PumpKing holds a tower, BOSS Pomegraknight rushes in). Legs: call (she stands
  through her ultimate's cast), vault, flee, approach, hold. Hands: ult, rewind, overcharge, volley. Her rewind is
  the brain's core: a **trap** when the player stands where some point of her path would put her arrival's square
  round them (she holds Shift until the square round her holds them; beside her, at once: a pop), an **escape** when
  they are within 3 m on none of it and some point of it is 3 m farther from them (she lets go at the farthest).
- **Her bubbles take sides.** They were the player's whoever threw them, and every Pixolotl adopted every bubble in
  the shared pool. Now each fights on its thrower's side and only her own side's Pixolotl adopts it.
- **A kit bug fixed:** her arrival dealt the raw 25, ignoring her damage scale, where her other hits use it. Now 15 for
  the boss; the hero's arrival now takes her bonuses (OnFire, blessings).
- **Shared code:** `Scripts/Bosses/BossMark.cs` draws the red placeholder mark for every hero's boss
  (BOSS Pomegraknight's own drawing moved there). BossFightCheck's size probe tells a boss on its own kit by its role,
  so a new hero's boss needs no edit there; BOSS Pomegraknight's "a realm with no hero boss keeps the stand-in" check
  finds such a realm in the pool instead of naming Starland.
- **Her probes** (`BossFightCheck.Pixolotl.cs`, eleven): her numbers; reach and tell, and her bubbles Foe-side;
  keeping away; cornered → vault; the trap, the pop and the escape (with the arrival ×0.6); Sobrecarga; ledges; her
  ultimate; the fight on the Forgotten City's arena to the recruit. Their first run failed four (the vault, the
  escape twice, the ultimate's stance) and taught two brain rules and a probe rule (three caveats, below).
- **Measured** (BossFightCheck, foe level 1): a player 16 m off is in her reach in 1.3 s and her first fan flies 0.33 s
  later; a player 2.5 m off is past 4 m again in 0.5 s; cornered, she is past the player in 2.5 s; a trap lets go
  0.83 s after the press (0.86 s of tape), a pop 0.17 s after; an escape winds about 2.5 s back in about 2 s and ends
  14–15 m away; onto a 7 m ledge in 1.6 s, down through a 5 m one in 0.6 s; her ultimate is called at once and she
  stands through the cast (0.0 m). On her arena she first hurts a player at the spawn after 10.9 s (she opens 61 m
  off, on the terrace); a player running at her meets a flee, a trap and Sobrecarga.
- **A balance note for the owner:** her fans come from the hero's pool of 18 bubbles (three volleys) and a bubble lives
  10 s, so without rewinding she fires about three fans in ten seconds.
- **Caveats:** two in `fableland-foes-bosses` (in the air the legs keep their takeoff rule; legs read what the hands
  will press), two in `fableland-kits-combat` (every hit takes the damage scale; a pooled shot carries its side), one
  in `fableland-headless-checks` (a gap set on a moving boss is not the gap it decides on).
- **Checks (all green on the final build):** BossFightCheck OK (686 checks, 15 bosses), RunWalkCheck OK (2075: one
  check fewer, as the Forgotten no longer fields another hero's kit, so "the stand-in's own hero did not join" no
  longer applies there), BalanceCheck OK (238, 35 files), DictionaryCheck PASS (2778, 15 bosses), HudCheck OK (124),
  FlowCheck OK (100), PixolotlKitCheck OK (75), PixolotlAnimCheck OK (264), FeedbackCheck OK (248).
- **Pictures** (sent to the owner): `realm-bosses/boss_pixolotl_moments.png` (her tell, her fan, a trap, her
  ultimate's cast and catch) and `realm-bosses/boss_pixolotl_mirror.png` (the mirror match at 1.5 ×), from
  `Scenes/Dev/BossPixolotlShots.tscn`.
- **Not merged:** v0.19.3 is on `claude/sad-goldstine-d02ccc`; merging and pushing wait for the owner's word.
- **Next, on the owner's word above:** BOSS Cleopastar (Starland), the same way.

## 9. Built: v0.21.4 (2026-12-13) — BOSS Cleopastar, Starland's own

The owner's "Do Pixolotl next, then Cleopastar" (2026-12-12). Built by §1's rule on top of v0.21.3, the merge of this
line with the dynamic-water line (on the owner's "Merge", 2026-12-13); `FOES.gdd` §8.3d is her design,
`Cleopastar.gdd` her boss section (v3.3).

- **Her notch, my choice, the owner's to change:** the Eye of Ra every **8 s** (the hero's 12). Her main cycle is a sun
  made and then flared or shot, and a cut of a third is as deep as RANIBOBER's (10 of 15). It is `skill2.cooldownSec`
  in `Data/Balance/Bosses/Cleopastar.json`. The rest is the rule: 540 HP (3 × 180), ×0.6, poise 0.4 / 0.25, PumpKing's
  ring, 1.5 ×, 0.8 of her pace (5.6 m/s).
- **She snipes** (BOSS PumpKing holds a tower, BOSS Pomegraknight rushes in, BOSS Pixolotl holds you in her bubbles'
  reach). Legs: ride, dive, vault, flee (inside 7 m), approach (past 18 m across, or 10 m above or below), hold.
  Hands: ult, laser, flare, sun, decree, star. A star is thrown at where the player will be (at most 0.75 s ahead)
  and held until it has flown their distance, so it stops on them; a star that missed rests by them and feeds her
  Decree or her sun.
- **Riding her Duat she is blind through `BossSenses`** (another realm): her brain reads the battlefield through the
  Duat's projection, as the hero's windows do, and lays lasers through her way out at the player.
- **Her stars take sides.** A star was the player's whoever threw it; now it takes its thrower's side when the
  thrower is set (trigger, blast, graze, jump volume, tape), a sun catches and absorbs only its side's stars, a Tab-in
  body adopts only its side's stars, sun and blackhole, and a white hole bursts stars only for its side's
  Cleopastar. Her sun cannot execute the player (`Execute` spares the Player side).
- **A bug of mine found by the pictures:** her row did not open the Duat (`RealmTable.Sources` listed only the hero's
  roster id), so the arena built the Duat's space at her first gate, a hitch; the boss check had logged the same
  warning at her staged gate and passed. Her row now opens it, the Duat's dictionary entry names her, BossFightCheck
  holds every realm boss to its hero's realms (its mutant, her row removed, fails by name), and her gate probe
  prepares her realms from her row, as her arena does, and fails when the gate has to build one.
- **A check this version outdated:** RecruitShelterCheck pinned Starland's 4-1 to the stand-in PumpKing; it now expects
  BOSS Cleopastar there, and its stand-in leg is TheDeserted's, who brings nobody. `NODES.gdd` §4.5 names the realm
  bosses now (it still had the stand-in in every realm but the Kingdom of Horror) and takes its example of a recruit
  that belongs to the realm from the Banboo Maze: the stand-in beaten there brings Sifu Pangda.
- **A number of hers I set by measuring:** `decreeMinStars` 1 (the Decree fires with one star of hers at rest). With 2
  it never fired: on flat ground a star at rest lives about 2.6 s (it hovers 1 s, sinks at 0.5 m/s and bursts on the
  floor), and two seldom rest at once.
- **Her probes** (`BossFightCheck.Cleopastar.cs`, eight): her numbers; reach and tell, her stars Foe-side and the
  mirror (a player's Cleopastar adopts none of hers); keeping away; cornered → vault; the Decree (staged over a one-way
  ledge); the sun and its flare; the gate, a laser from inside and the white hole; the fight on the Starfield's arena
  to the recruit.
- **Measured** (BossFightCheck, foe level 1): a player 26 m off is in her reach in 1.5 s and her first star flies 0.32
  s later, from 17.6 m (it hits at 3.2 s, for 18); a player 3 m off is past 7 m again in 1.0 s; cornered, she is over
  the player in 2.5 s; with one star of hers at rest her Decree comes 0.10 s after Shift is ready and its glide hits
  0.38 s later, for 26; her star by the player is a sun at 3.0 s, 0.4 m from them, flared at 3.3 s (four ticks of 6);
  with her ring full she opens the gate at once, is inside at 0.4 s, presses 9 lasers (the first hits at 2.1 s, for
  42) and is out at 3.4 s with her stars. On the Starfield's arena she opens 61.3 m from the player on the farthest
  perch and first hurts them after 9.3 s (a star), then 4 stars and a gate in the next 5 s, no Decree, sun or flare; a
  player running at her for 8 s makes her flee once.
- **Caveats:** five in `fableland-foes-bosses` (blind in a sub-realm; wait out the kit's refusal window; a star at
  rest lives 2.6 s; a boss that opens a sub-realm needs its own row; a world's own boss outdates a check that staged
  the stand-in there), one in `fableland-kits-combat` (a shot told its thrower late takes its side in the setter), one
  in `fableland-headless-checks` (a moved body is at its old place for an Area2D until a physics tick).
- **Checks (all green on the final build, the tree unchanged across the run; after it only a comment in RunWalkCheck
  and these lines changed):** BossFightCheck OK (761 checks, 16 bosses), RecruitShelterCheck OK (422), RunWalkCheck OK
  (2074, 7 worlds: one check fewer, as Starland no longer fields another hero's kit, so "the stand-in's own
  protagonist did not join" no longer applies there), BalanceCheck OK (263, 40 files), DictionaryCheck PASS (2853, 57
  entries, 16 bosses), CleopastarCheck OK (68), HudCheck OK (124), FlowCheck OK (100), and the other 22 as at v0.21.3:
  StatusCheck 98, MainPageCheck clean, PixolotlAnimCheck 264, PixolotlKitCheck 75, PomeCheck 27, SaveBookCheck 116,
  AudioCheck 1272, FeedbackCheck 248, VfxCheck 1879, SoulCheck 72, LavaTrapCheck 71, LiquidCheck 42, LiquidLabCheck
  52, ColliderStudioCheck 27, ForegroundCheck 532, KhMapsCheck 3391, MapContentCheck 5117 (565 tile kinds),
  ObjectEditorCheck 111, ObstacleCheck 332, RealmCheck 44, Zone6Check 115, TestingCheck 90. Both of her realm row's
  mutants fail by name. Build: 0 warnings, 0 errors.
- **Pictures** (sent to the owner): `realm-bosses/boss_cleopastar_moments.png` (her tell, a star, a sun made and
  flared, the Decree), `realm-bosses/boss_cleopastar_duat.png` (the gate, a laser drawn from inside, the white hole)
  and `realm-bosses/boss_cleopastar_mirror.png` (the mirror match at 1.5 ×), from `Scenes/Dev/BossCleopastarShots.tscn`.
- **Merged:** v0.21.4 fast-forwarded onto `main` and `LocalTimeScale` on the owner's "Merge" (2026-12-13); not
  pushed (origin at v0.21.2).
- **Next:** none; the line pauses (§10).

## 10. Paused (2026-12-13): BOSS Sifu Pangda waits for his rework

The owner, asked whether BOSS Sifu Pangda (the Banboo Maze) should be next: "Not now. BOSS Sifu use a default BOSS for now, that character needs rework. Let's wrap up here." So the
Banboo Maze keeps the default boss, the stand-in BOSS PumpKing (`BossTable.StandIn`), at its 4-1, as it already does: it
has no realm boss row, and `BossTable.ForWorld` falls back to the stand-in. Beaten there he still brings Sifu Pangda
(the recruit belongs to the realm, `NODES.gdd` §4.5). Nothing in the game was changed for it (v0.21.5 is notes only).
When Sifu Pangda is reworked, his boss follows §1's rule like the others (900 HP by today's numbers, which the rework
may change).

- **Where things stand:** v0.21.4 is on `main` and `LocalTimeScale` on the owner's "Merge"; origin is at v0.21.2, so
  v0.21.3 and later wait for the owner's word to push. v0.21.5 (this section and the hand-off) is on
  `claude/sad-goldstine-d02ccc`; merging it waits for the owner's word too.
- **Open, the owner's:** the notches chosen by the rule (BOSS Pomegraknight's Blush every 7 s, BOSS Pixolotl's
  RANIBOBER every 10 s, BOSS Cleopastar's Eye of Ra every 8 s); BOSS Cleopastar's `decreeMinStars` 1; Blush's +20 %
  speed, in her GDD and not her kit (§4); BOSS Pomegraknight always opens with Blush (§4).
- **Open, engineering:** PumpKing's "black prison walk-out" probe failed once in five runs (§4); RunWalkCheck and
  FeedbackCheck print leak warnings at exit and pass.
