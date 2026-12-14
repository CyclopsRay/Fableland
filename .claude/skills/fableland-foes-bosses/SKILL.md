---
name: fableland-foes-bosses
description: "Fableland caveats on foes and bosses: BaseFoe (crab, seagull, soul), FoeSpawner and its kinds, waves and missions, aggro and sight, husks; bosses as BossX : X with BossBrain, BossSenses, VirtualPad, boss arenas and perches. Use before changing a foe, the spawner, a mission, a boss brain or a boss fight, or when a foe or boss acts, aims or spawns wrong."
---

# Foes and bosses: Fableland caveats

Bugs this project has already hit here, and the rules they taught (symptom, rule, why), moved word
for word from `KNOWLEDGE.md` in v0.18.2, newest first. Read them before you change this area.

- Fableland's own rules (`CLAUDE.md`, the always-read core in `KNOWLEDGE.md`, `Docs/Tech/`) win over
  the general gamedev skills where they differ.
- A citation such as "KNOWLEDGE v0.12.25" elsewhere in the repo names a caveat by its version tag:
  `grep -rn 'v0.12.25' .claude/skills/`.
- After a bug fix in this area, add its caveat here: a `###` section tagged with the version, at the
  top of the matching file (newest first).
- A section whose caveats span topics was split; the line under its title names the skills that
  hold the rest.

## Caveats

### A vault that ends in the air turns a boss back toward the wall — a caveat (v0.22.14, the `game-start` session: BOSS Cleopastar and BOSS Pixolotl)

- **A leg rule begun inside another rule must name the legs it leaves the floor with.** *Symptom:* BossFightCheck's
  "cleopastar's rules: cornered against a wall by a player 4 m off, she never got past them" failed on every run with
  four ticks in a process frame (`--fixed-fps 120`: her feet 2.4 m from the wall at the end) and with eight (1.1 m),
  and passed at the usual pace; on other runs she needed a second vault ("over them in 5.4 s (2 vault)"). `FOES.gdd` §8
  says her vault walks over the player "for 0.8 s and on until she lands". *Cause:* "flee" begins the vault (it sets
  `_vaultLeft` and calls `Vault()`), so "flee" is the rule holding her legs on the decision she jumps; `Sense` latched
  her legs in the air from that (`_airLegs ??= Rules.Holding(BossBrain.Move)`), and when the 0.8 s ran out in mid-air
  "flee" took them back and walked her toward the wall. Whether she was past the player by then followed the frame
  pace: the 0.8 s runs down in `Sense`, once a decision, and a decision comes every 0.15 s rounded up to whole frames.
  *Rule:* a vault under way names her legs in the air (`_airLegs ??= _vaultLeft > 0f ? "vault" : …`, in both bosses
  that vault), and BossFightCheck's corner probes hold the vault on her legs until she lands (`VaultWatch`, which also
  catches the old code at the usual pace). *Why:* "what held at the last decision" names the rule that started a move,
  not the move; a latch must be set from what the legs are doing.

### A boss's wish to attack: the measure, the dial, the rest — five caveats (v0.22.5, the `boss` agent of the `game-start` session; `Docs/FOES.gdd` §8.4b)

1. **A rule set with cooldowns alone has no rest in it.** *Symptom (the owner, 2026-12-13):* "BOSS的攻击欲望太强了。比如现在的
   pumpking，一直在攻击，都没有给人接近的机会" — bosses attack too eagerly; PumpKing attacks all the time and leaves no chance
   to come near. His openings were 1.4 s, the pace of his reload, with three heads a throw. *Rule:* resting is a decision
   of every boss: each brain has a dial (`BossDial`, from the story, the node and the day times the boss file's
   `boss.aggressionScale`) and one gate on its rule set (`BossRestGate`) that holds back rules of kind `Attack` and
   nothing else: follow-ups, defence, upkeep and movement never wait. Tag a new rule's kind (`BossRuleKind`), give a rule
   whose attack outlives it a `Busy`, and read the result on the measure (`BossAggressionMeter`: attack share, attacks a
   minute, openings), which `BossAggressionCheck` holds to the dial. *Why:* a rule fires whenever its condition holds and
   its cooldown is over, so the pace was whatever the kit's reloads allowed; nothing in the brain said "wait".
2. **A rule that presses what the kit refuses spends the dial on nothing** (`fableland-foes-bosses`). *Symptom:* the
   Ferryman unbound read "attacking 99 %, 177 attacks a minute": his oar rule pressed every 0.3 s, his magazine let one
   press through in 1.4 s, and every refused press counted. Under the gate each would have spent one of the burst and
   rested him without a swing. *Rule:* an attack rule's condition holds only when the kit would act (ask the magazine,
   `Ammo.CanUse`, or the skill's cooldown), as the realm bosses' rules do. *Why:* a kit that refuses a press says
   nothing; the scheduler counts the rule as started (the v0.21.4 refusal-window caveat, one layer up).
3. **A rule the brain adds before its boss's rules must not change the order the channels decide in**
   (`fableland-foes-bosses`, designed in). Channels decide in the order their first rules were added — legs first, and
   leg rules lean on it (v0.19.3) — and the brain adds `rest` in `Attach`, before `BuildRules`. A `Rest` rule therefore
   registers no channel, and is picked only after every other rule of its channel.
4. **A follow-up must be covered by its first half's `Busy`** (designed in). A rest that began between Blush and the
   tornado would outlast Blush's 3 s window and lose the spin; between the prison and its recast, the prison's hold.
   Every follow-up's parent counts as attacking until the follow-up has had its moment.
5. **Every `Busy` must end on its own, or the rest never begins** (`fableland-foes-bosses`, designed in). A boss rests
   once the field has been quiet for its rest; an attack window stays open while its rule's `Busy` holds. A `Busy`
   that could stay true (a reference never cleared) would keep the field "under attack" for good: the burst never ends
   and the boss never attacks again. Each shipped `Busy` reads a state that times out (the prison's `Over`, the
   tornado's window and spin, the sun's `Phase.Over`, the Duat's ride, the flurry's queue, Māra's tell, swipes and
   hand nodes); a shot counts for at most `shotAimSec`. The aggression check would show a stuck one as attacking ~100 %.

### Foes of slightly different speed and size — three caveats (v0.22.4, the `feel` agent of the `game-start` session; `Docs/FOES.gdd` §2a)

1. **`fableland-foes-bosses`, v0.22.4 — a new per-foe random property draws from a stream nobody else reads, keyed by the
   foe's own seed; pin the deal before the change.** *Symptom (designed out; the breaks V1 and V2 show it):* drawing a
   crab's size from the spawner's stream moves every later kind, nest and gull height of the seed; drawing it from the
   foe's own `Rng` moves its heading and a soul's wander points. *Rule:* `new DetRandom(foe.Rng.Seed + ":<tag>")` (a
   `RandomNumberGenerator`'s seed is not advanced by draws); record a pin of what two seeds deal (kind, nest, height, each
   foe's seed) with the old code, and assert a dealt foe's `Rng.State` is a fresh one's after its known draws. *Why:*
   `DetRandom.Sub` is the map's way; a body's seed is the same idea, and a pin taken after the change proves nothing.
2. **`fableland-foes-bosses`, v0.22.4 — grow a walker about its feet, a flyer about its centre.** *Symptom (designed
   out; break V4):* a crab 12 % larger, scaled about its node, puts its feet 0.08 m lower — into the ground where the
   legacy arena already sets a crab's feet 0.06 m into it. *Rule:* after `Scale *= s`, move a `UseGravity` foe by
   `FootOffset·(s − 1)` up (`Feet` reads `FootOffset * Scale.Y`); a flyer's height and a soul's haunt are its centre.
   *Why:* the node's origin is the box's centre.
3. **`fableland-foes-bosses` / `fableland-headless-checks`, v0.22.4 — a random trait dealt to foes is the dealer's call,
   never a class default.** *Rule:* the spawner (and a varied crab, for its babies) calls `Vary()`; a foe a check places
   is its kind's. *Why:* had every `BaseFoe` varied in `_Ready`, every check that measures a placed foe (SoulCheck's 9 m/s
   at levels 2 and 8, FeedbackCheck's crabs, the NumbersProbe) would read a foe off its numbers from an unseeded stream:
   flaky by design. A check's foe is a specimen; the fight's are a population.

### The seagulls' heights, turns and dives — caveats (v0.22.1, the `birds` agent of the `game-start` session; `Docs/FOES.gdd` §4)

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

### BOSS Cleopastar — five caveats (v0.21.4, the `realm-bosses` session: the owner's "Do Pixolotl next, then Cleopastar")

- **A boss inside its own sub-realm is blind through `BossSenses`; there it sees the field the way its kit does.**
  Symptom (designed out before the first run): riding her Duat she is in another realm than the player, and
  `BossSenses.Sample` reports no target across realms (`Realm.SameAs`), so a brain built on it alone would ride
  the whole 3 s pressing nothing. Rule: a rule that runs inside a sub-realm reads the battlefield through that
  realm's own projection, as the hero's windows show it (the player from `PlayerGroup`, on the battlefield; her way
  out from `duat.ToMain(GlobalPosition)`; her `SeeFromDuat`), and aims along that line: angles survive the
  projection, so the line she aims inside is the line that burns outside. Why: the senses' realm check is right
  everywhere else (no boss sees a player in the Black Prison through the wall between realms); the ride is the one
  moment the kit itself looks across.
- **A brain rule must wait out the kit's own refusal window.** Symptom: the sun probe read her flare's first tick at
  8.3 where it expected 6.0. Her flare rule pressed E again on the sun's first decision, inside the 0.25 s in which
  the kit refuses a recast (`recastAfterSec`); the press was lost without a word, and a later press flared a sun that
  had grown a level meanwhile. Rule: a rule that presses a recast reads the kit's own gate first (her `SunHolds`:
  `sun.Age >= sun.Numbers.RecastAfterSec`), and a probe reads the number to expect from the object when it lands
  (`Sun.DamagePerTick` at the first tick), not from the level it assumed. Why: a kit that refuses a press says
  nothing, while the brain's rule counts as fired and its cooldown runs.
- **On flat ground a star at rest lives about 2.6 s, so a rule that waits for two at rest never fires.** Symptom:
  with `decreeMinStars` 2 her Decree fired neither in its probe nor in the fight. A star hovers 1 s where it stopped,
  then sinks at 0.5 m/s and bursts on the first solid ground its probe touches; thrown one at a time after a tell,
  two seldom rest at once. Rule: set a brain's thresholds by what the stage holds, measured (one star is enough:
  `decreeMinStars` 1), and stage a probe where the thing lasts (her Decree's probe rests its star over a one-way
  ledge, which a star's probe does not see). Why: a number read from the kit's own words ("every star at rest")
  ignores how long each one lasts on a real floor.
- **A boss that opens a sub-realm needs its own row in `RealmTable.Sources`; its hero's row does not cover it.**
  Symptom: her picture run, a real run's boss fight, logged "'realm.pl.duat' was not preloaded; building it now (a
  hitch)" at her first gate; the boss check had logged the same at her staged gate and passed. The arena builds before the fight every realm its
  owners list (`GameManager.SetupRealms`: the party's roster ids and the boss row's id); "Cleopastar" listed the
  Duat and "boss_cleopastar" listed nothing, so every fight against her built the Duat's map the moment she opened
  it. Rule: a hero's boss row lists every realm its hero lists (`boss_pumpking` lists the Black Prison, as `PumpKing`
  does), and the dictionary's realm entry names it in `openedBy`; BossFightCheck's numbers probe now holds every
  realm boss to it (its mutant, the row removed, fails by name), and her gate probe prepares her realms from her row
  as her arena does and fails when the gate builds one. Why: sources are keyed by owner id and a boss row is an owner
  of its own (a player's Cleopastar and the boss each get a space of their own); a warning in a log is not a
  failure, so a check that must not see one asserts it.
- **A world's own boss takes its 4-1 from the stand-in, and a check that staged the stand-in there goes stale.**
  Symptom: RecruitShelterCheck failed "capital SL (SL-4-1): the arena fields 'boss_cleopastar' … the stand-in holds
  Starland": it beats Starland's capital in a real run to recruit Cleopastar, and it pinned the boss to
  `BossTable.PumpKingId`. The checks run while she was built (boss, balance, HUD, dictionary, run, flow) passed; only
  the whole suite showed it. Rule: before committing a realm boss, grep the checks, the code's comments and the docs
  for its world (its abbreviation, "stand-in", `PumpKingId`; `NODES.gdd` §4.5 still had the stand-in everywhere) and
  run every check, not only the boss's. Why: a run's 4-1 is whoever `BossTable.ForWorld` names, so each boss moves
  that world's capital in every check that walks a run there; the next to move is the Banboo Maze (Sifu Pangda).

### BOSS Pixolotl — two caveats (v0.19.3, the `realm-bosses` session: the owner's "Do Pixolotl next")

- **In the air a boss's legs keep the rule that held them when it left the floor.** Symptom: BossFightCheck's cornered
  probe never saw her vault. Backed against a wall she jumped to get away, and from the top of the jump the player was
  6 m below her feet, out of her reach (it reaches 1 m below), so "approach" took her legs and walked her back over the
  player in mid-air. Rule: a leg rule reads what it sees only on the floor. In the air, whichever rule held the legs at
  takeoff keeps them until the boss lands (her `Legs(rule, sees)`, `_airLegs`), and a vault runs on until it lands.
  Why: a jump is a commitment. Heights are read feet to feet, so every jump puts the player "below" for a while, and a
  rule that turns on that steers the jump back. Pomegraknight never met it: she has no rule that jumps away.
- **The legs decide before the hands, so a leg rule must read what the hands will press on the same decision.**
  Symptom: her ultimate's probe saw her drift 0.9 m after the cast began, though her "call" rule stands her while the
  bubble grows. On the decision she pressed Q the bubble did not exist yet, so the legs ran "flee", and the walk they
  held carried her for the 0.15 s until the next decision. Rule: give the leg rule the hand rule's own test (her
  `UltReady()` serves both). And one rule must not hold both ways: her flee, choosing to vault, held its own way first
  and the vault's after, and the two cancelled for a decision. Why: `BossRuleSet` decides channels in the order their
  first rules were added, legs first, and a pad's held buttons last until the next decision.

### Every boss at 0.8 of its pace — one caveat (v0.19.2, the `realm-bosses` session: the owner's "every boss at 0.8×")

- **A brain's "stand and wait" rule must be able to end in the attack it waits for.** Symptom: at 8 m/s on the Royal
  Garden she never slashed in the whole fight (BossFightCheck: "she must slash, blush and spin"). After her spin she
  stood on a one-way rail 0.9 m above the player, at their x. They were in her reach, so her legs ran "face" (stand and
  turn). But they were straight below her 3 m body's centre, outside her slash's 40° cone, so her tell never started,
  and neither of them moved again. Rule: gate the standing rule on the attack's own test as she would face
  (`CouldStrike`, the cone `MeleeCone` strikes), and give "in reach but out of the cone" to the moving rule: she jumps
  up to the player or drops through to them. Why: reach is a circle and the cone a wedge. A larger body's centre stands
  higher, so the gap between them grew with her size, and her pace only decided whether a fight happened to land her
  in it (at 6 m/s, in v0.19.1, it did not).

### Bigger, slower bosses — three caveats (v0.19.1, the `realm-bosses` session: the owner's "bigger and slower")

- **A probe that places or measures a scaled boss works by its feet.** Symptom: three ledge probes failed when bosses
  became 1.5 × (PumpKing's one-way ledge, and both of hers). They placed and compared centres, and a 3 m body's centre
  stands 0.5 m higher over the same floor. Placed by its centre at a 2 m body's height, its feet started inside a
  one-way ledge and it fell through. Rule: place with `StandAt(body, feet)` and measure `body.Feet`. A brain reads heights
  feet to feet (`BossSenses.Feet`, `TargetFeet`, `Rise`). Why: `GlobalPosition` is the body's centre, and only `Feet`
  and `Crown` follow `BodyScale`.
- **Slowing a body's move speed also slows its swimming.** Symptom: BossFightCheck's swim probe failed: a boss at 0.6 of
  its move speed held Up in the sea and still sank, 0.36 m/s. Rule: a boss's slower pace is `GaitScale` (running, the
  air, a soul's flight). Swimming does not read it. Keep `MoveSpeedScale` for what should slow every way of moving.
  Why: `swimSpeed` is `MoveSpeed × MoveMultiplier × MoveSpeedScale`, and the sea's drop does not scale with it.
- **A bigger body finds snags in the art that a smaller one passed.** Symptom: her Royal Garden fight failed. At 1.5 ×
  she landed on the gazebo's finial (the spike on top of its dome's one-way roof) and pushed right for 18 s. It is
  not a wall, so her "a step stops her" jump (`IsOnWall`) never fired. Rule: a chasing brain also jumps when its feet
  have hardly moved across while it runs (her `brain.stallSec` 0.4 s, `stallMoveM` 0.25 m), whatever stops it. Why:
  object colliders follow their pictures, with spikes and lips that no greybox has, and a new size meets new ones.

### BOSS Pomegraknight — two caveats (v0.19.0, the `realm-bosses` session)

- **A rule about the target's height needs a bound across.** Symptom: in the pictures of her fight on the Royal Garden,
  BOSS Pomegraknight threw her seeds from 40 m away. The player spawns on a 6 m terrace, so "the player is more than
  2.5 m above her" held from anywhere on the lawn, and her seeds fall around her. Rule: bound a height condition across
  by the reach of what it fires (`brain.seedsWithinM`); BossFightCheck stands a player on a ledge 6 m up and 20 m across
  and fails a throw from out of range. Why: the boss arenas put the spawn on a terrace or a wall, so height alone is not
  nearness; the stage probes, which set the player near her, could not see it.
- **A probe copied from BOSS PumpKing's reads a boss that holds its perch.** Symptom: her fight probe failed "she must
  open on the perch farthest from the player" (41.2 m off, the farthest 47.0 m) on both her arenas. It read her place
  60 ticks into the fight, as PumpKing's does, but she leaves her perch at once and had run 6 m. Rule: read where a
  boss opens on the first tick it stands in the arena (poll the enemy group each tick). Why: "where the boss is after a
  second" equals "where it opened" only for a boss whose legs hold a perch.

### The soul and the spawner's third kind — three caveats (v0.17.9, the `kh-souls` session, landed)

> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`.

- **A foe that leaves unbeaten must be dead before it is freed** (designed in). Symptom it would have had: a soul used
  up by its haunt could still be struck later in the same physics frame (it is only freed at the frame's end), die, raise
  `death`, count as a kill and leave a Last Breath. Rule: leave through `BaseFoe.UseUp(action)`, which marks the foe dead
  first (no hit lands, no second exit), raises its own cue and not `death`, skips `OnDeath` and the husk, and raises
  `UsedUp` for whoever counts kills. Never `QueueFree` a living foe and call it gone. Why: `QueueFree` defers to the end of
  the frame; everything that reads `_dead` (hits, hazards, executes) still sees a living foe until then.
- **A map's foe table may be all souls: its validity is the sum of three weights** (designed in). Rule: `MapJson` drops an
  entry only when crab + seagull + (soul or 0) ≤ 0 or a weight is negative. Why: the old rule (crab + seagull ≤ 0) would
  have dropped a "soul 100" table without a word and fallen back to the world's mix.

### The Kingdom of Horror's obstacles — five caveats (v0.17.8, the `kh-vines` session, landed; the owner's "obstacles" brief)

> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`, `fableland-map-editor-objects`.

- **A taller building in front hides what a perch saw.** Symptom: BossFightCheck failed "a player standing still within
  his reach was never hurt by a head": with the castle's front tower raised to a 15 m gatehouse, every head from the tall
  tower burst on the gatehouse, and the probe's player, 38 m out on the climb, was never touched. Rule: a probe that
  stands a body "within his reach" finds that spot from his own aim (`PredictBurst`, `NearestReached`, the check's "his
  reach" line), never from a fixed distance. Why: a head bursts on the first ground it touches and falls in a cone
  43–60° below him, so any change to the skyline between a perch and its target moves his reach (the 2026-12-03 rebuild
  met the same thing with two towers of one height).

### Pixolotl's round 3 — five caveats (v0.15.16, the `pixo-rewind` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`, `fableland-kits-combat`.

- **A crab takes double from above, and "above" is where the hit's source is.** The ultimate's catch reads
  40, not 20, on a crab at her feet: `CrabFoe.IncomingDamageMult` doubles a hit whose source lies in a 60°
  cone over it, and the catch's source is the bubble's centre, her chest. A probe that expects 20 uses a foe
  beside her, or a dummy.

### PumpKing's round 2 — six caveats (v0.15.10, the `pumpking` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-animation`, `fableland-headless-checks`, `fableland-kits-combat`, `fableland-units-physics`.

- **A projectile's reach is a cone when its fall is capped (BOSS PumpKing).** The boss's heads never
  reached a player: his own tower's roof stopped them, then the front tower, then its balcony. At
  16 m/s across against a 15 m/s fall cap a head lands only ~43°–60° below its thrower. Aim by flying
  the real projectile (its cap, its circle cast against the ground, a burst on contact), and lay a
  boss map so each perch's cone is clear — which is why his castle's towers are 6 m and 28 m, not equal.

### PumpKing's v0.15 pass — eight caveats (v0.15.3, the `pumpking` session and the integrator, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-headless-checks`.

- **A brain's stop window must be wider than a decision's travel (BOSS PumpKing).** A brain that
  decides every `DecisionSeconds` stops within `max(reach, speed × period × 0.75)`; at 8 m/s a 0.6 m
  window saw the soul pass the perch and turn back — between two decisions the held buttons keep
  moving him.

### A crab doubles a blow from above — a pumpkin's 25 read 48 (v0.12.11, caught in the check)
- **Symptom:** pumpkin hits of 38–48 against a 10–25 rule.
- **Rule:** a probe that measures damage on a crab must allow its Soft Shell (FOES §3, ×2 from a
  source in the 60° cone above), or strike it from the side. The prison probe puts the blast
  centre at a crab's height for the same reason.
- **Why:** the hit is right. The source position is part of a hit, and crabs read it.

### A sight cap must reach a boss's senses, or the boss is blind in name only (v0.12.11, designed around)
- **Rule:** a boss brain sees through `BossSenses.Sample` alone, so the cap is enforced there.
  `CharacterController.SightLimitPx` past the target means "no target".
- **Why:** a kit never reads the player. Only the brain does.

### "Damage on contact" from a hazard that ticks is a stream of hits (v0.12.4, the seagull's puddle, audit #11)
- **Symptom:** FOES §4's puddle "deals 30 base damage on contact". As a `Hazard`, it hit four
  times a second for 3 s, up to 360 damage: a still player lost 200 HP (all of it) in the flow
  check's mutant run.
- **Rule:** "on contact" means once for each body. Keep a set of bodies already struck.

### A kit whose state the arena pushes must start with no power (v0.12.3, Māra)
- **Symptom:** in the boss check, Māra's rake showed a doubled tell, and his noose missed a
  player 9 m in front of him.
- **Cause:** his realm defaulted to Hell, the realm the wheel opens on. A body fielded without
  the wheel (as the boss check fields it) therefore fought under Doubt for good: half his
  strikes went to the mirrored side.
- **Rule:** a kit told its state by the fight (`IWheelFighter`) starts in the neutral state
  (the human realm). The wheel sets the opening realm itself when it begins.

### A press is read before the physics tick that turns the body (v0.12.3, Māra; designed around)
- **The order.** A brain rule does `FaceTarget(pad); pad.Tap(...)` in `_Process`, and the body
  reads the press in that same process step. `FaceByHint`, which turns the body to the pad's
  facing, runs in the next physics tick. A kit that fixes a direction at the press (a tell's
  side) would use the old facing.
- **Rule:** take `Controls.FacingHint` at the press.
- **The checks cannot see this.** A mutant without the rule survives the boss check: at the
  checks' 8× physics rate, the ticks that turn the body run before the frame's process step
  reads the press.

### A foe acts on its first tick and faces a random way — a probe that cleared its log after spawning one had already lost what it was waiting for (v0.11.2, feedback check)
- **Symptom:** "a level-6 crab beside the player raises `jump`" failed every run, and "a
  seagull's dash starts its telegraph loop" failed two runs in three. Both probes spawned the
  foe, waited a few ticks for it to settle, cleared the cue log, poked the foe, and waited.
  The crab had seen the player on its first sight check and jumped on its second tick; the
  gull, when it happened to face the player, had started its telegraph before the log was
  cleared. Each then sat on a 5–10 s cooldown while the probe waited for a cue already gone.
- **Rule:** clear, *then* spawn. And stage what a foe must do rather than hope it notices:
  a hit turns it on the player whichever way it faces (the gull probe hits it only if the
  telegraph has not already begun). This is the v0.10.11 "a crab walks left or right at
  random" caveat again, one layer up — the unseeded `BaseFoe.Rng` decides the first second.
- **Why:** sight timers start at zero, so a foe's first decision is made on the tick it is
  placed. "Wait for it to settle" is exactly when that happens.

### Noted, not changed: a dashing seagull usually lands its contact hit, and its i-frames eat the dash (v0.11.2, found by the feedback check)
- The probe expected a dashing gull's hit on the player to be `seagull/s2.dash` (50 base
  damage) and got `seagull/contact` (20). Each tick `BaseFoe` tests contact damage (range
  44 px) *before* skills, and the dash tests 48 px: a gull closing at 16 px a tick is inside
  both on the same tick most of the time (by arithmetic about three times in four — not
  measured), contact lands first, and its knockback starts the player's 0.8 s of i-frames,
  which refuse the dash. Whether a dash should suppress
  contact is a FOES balance decision — it is in the Feedback GDD's decisions log, unfixed.

### A fighter built from a protagonist's scene brings the player's camera, group and keyboard with it (v0.10.11, boss fight — designed around)
- **Symptom (avoided):** `BossPumpKing.tscn` inherits `PumpKing.tscn`, which has a `Camera2D`
  with the shake script, and `CharacterController` used to claim `LocalPlayer`, join `player`
  and read `Input` unconditionally. A boss made that way steals `ShakeCamera2D.Instance` (and
  possibly the view), is attacked by crabs as "the player", is skipped by every player attack
  (they looked for `BaseFoe`), and walks when the player presses right.
- **Rule:** the base decides all of it from `Side`. A Foe-side body removes its camera in
  `_EnterTree` — before the child enters the tree and claims the singleton — and swaps
  `PlayerControls` for a `VirtualPad` there too, so it never reads the keyboard, not even for
  the frame before a brain is attached. The boss check pins each (and was mutation-tested).
- **Why:** a protagonist scene is "the player" in a dozen small ways that are not in one
  place. Inheriting the scene is still right — it is 560 lines of animation — but the
  identity has to be taken out explicitly, at the one moment it is still inert.

### One button, two loops: a tap must be owed to the physics loop and the process loop separately (v0.10.11, boss brain)
- **Symptom (avoided):** abilities read input in `_Process`, jumps in `_PhysicsProcess`. A
  virtual pad that held a tapped button "for one frame" would be seen by whichever loop ran
  next and missed by the other whenever no physics tick fell inside that frame — a boss that
  sometimes does not jump, depending on the frame rate.
- **Rule:** `VirtualPad.Tap` arms the press once for each loop; `StepProcess` / `StepPhysics`
  each consume their own, before the body runs (`BossBrain` has process priorities of −100).
  Its `SelfTest` steps one loop many times and checks the other is still owed.
- **Why:** Godot's own `is_action_just_pressed` keeps a frame number per loop for the same
  reason. Anything that imitates input has to imitate that.

### A universal combat countdown needs a gate, not an ambient-spawner flag (v0.10.4, opening countdown fix)
- **Symptom:** the Arena's three-second grace disabled only ambient spawns and its countdown
  text was overwritten by the normal mission HUD push; Slaughter waves and direct boss setup
  could therefore appear immediately or obscure the countdown.
- **Rule:** put the opening policy in `GameManager` and expose one explicit spawn gate in
  `FoeSpawner`. Queue mission waves behind it, defer direct boss construction to the first
  mission tick, and keep mission HUD from writing over the countdown.
- **Why:** a shared lifecycle rule must govern every spawn path. Reusing a mission-specific
  ambient flag creates bypasses and silently changes Slaughter/Boss ownership semantics.

### Group membership is load-bearing — a BaseFoe subclass inherits cap/sweep semantics (v0.5.0)
- **Symptom:** `DestroyObjective` subclasses `BaseFoe` (so player attacks hit it), which
  auto-joins groups `"enemy"` AND `"foe"` in `BaseFoe._Ready`. `FoeSpawner.LiveFoeCount()`
  counts group `"foe"` against the ambient cap (6) — so a LV5 Destroy mission's 5 objectives
  left room for exactly 1 hostile foe, starving the mission of its harassment pressure.
- **Rule:** groups are semantic contracts, not tags: `"enemy"` = "player attacks iterate me",
  `"foe"` = "I count against the spawn cap / mission foe sweeps". A subclass that wants one
  semantic but not the other must `RemoveFromGroup` in `_Ready` **after** `base._Ready()`.
  When adding any new BaseFoe subclass or any new `GetNodesInGroup` consumer, check both
  groups' meanings first.
- **Why:** inheritance buys the hit-test integration for free but silently buys every
  group-based behavior too; the cap dilution had no error, just wrong difficulty.

### Capture spawn-relative anchors on the first physics frame, not in _Ready (v0.4.0)
- **Symptom:** a seagull read its patrol home/height from `GlobalPosition` in `_Ready`, but
  spawners set `GlobalPosition` **after** `AddChild` (i.e. after `_Ready`), so it anchored
  to (0,0)/the scene-file position and patrolled around the wrong point.
- **Rule:** anything that depends on the *final* spawn position (patrol origin, fixed flight
  height, home range) must be captured **after** the spawner has placed the node. `BaseFoe`
  latches `SpawnOrigin` on its first `_PhysicsProcess` tick and calls `OnSpawnPlaced()` then —
  don't read spawn position in `_Ready`. (Same family as the "call `Init(...)` after
  `AddChild`" reference note below.)
