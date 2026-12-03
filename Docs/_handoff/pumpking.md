# Hand-off — PumpKing, v0.15 (session `pumpking`)

Branch `claude/v015-pumpking-9cad91`, cut from the lead's `c772692` (v0.15.1 + the `OnSwitchedIn`
hook). Every commit is unversioned; the version trio, `KNOWLEDGE.md`, `Migration.md` and
`HANDOFF.md` are untouched — the text meant for them is below.

## What landed

| # | The owner's ask | What is there now |
|---|---|---|
| 1 | "His head is not attached to the body … give me a plan (only plan)" | **Plan only:** `Docs/Art/PumpKingHead.md`. Every head stage (0–5 pumps) on every frame of every body clip, measured and drawn: `Docs/_handoff/pumpking/head_{idle,walk,jump,soul,stun}.png`, `head_summary.png`, `head_measures.csv`, by `Tools/pumpking_head/contact_sheets.py` (re-runnable). |
| 2 | "For his BA, remove the bouncing effect. It explodes on hit." | `PumpKingHead` is a lobbed bomb: it goes off on its **first contact** (a body it fights: contact hit + blast; ground, walls, ceilings; a one-way platform only from above). BA again = **air burst**. No bounce, roll or still-timer; 4 s lifetime. Blast unchanged (3 m / 50 / 15 m/s). |
| 3 | "His shift … he gains invincibility, and his head explodes immediately" | Shift: **no windup**; the head in flight bursts where it is, else the one on his neck bursts there (a real blast, spends the magazine), else none (reloading); then **4 s invincible headless soul at 8 m/s**, cooldown 14 s. |
| 4 | Visual effects and sound | A VFX row and a sound row for **every** PumpKing cue — new kit cues `ba.throw`, `s1.cast`, loop `s1.soul`, `s1.end`, `s2.pump`, `shield.hit` (+`break`), `switch.land`; `ba.explode` tag `soul`; all nine Black Prison cues; hit rows for `ult.pumpkin` / `ult.blast`; feel rows for `ult.blast` and `switch.land`. |
| 5 | Complete his design | Tab landing **"Make Way for the King"** (`OnSwitchedIn`): foes within 3 m shoved out at 15 m/s, no damage; he arrives pumped once (+20 shell). GDD v1.8: BA, Shift, state machine, landing, presentation, movement, design notes, implementation notes and decisions rewritten; the Black Prison's TODO(feedback) closed. |

**Bullet sprites:** his head already had its own (`roll_pump_head_final.png`, the explode sheet).
The Black Prison's flying pumpkins, a red disc drawn in code until now, are drawn with his own
head's first still, small and spinning (`PrisonPumpkin._Draw`; no generation spent) —
`Docs/_handoff/pumpking/v015_prison_pumpkins.png` (one flying, one growing on its vine).

Captures (real Arena, a window): `Docs/_handoff/pumpking/v015_head_burst.png` (thrown → in flight →
touches a crab → its blast), `v015_shift_soul.png` (the neck blast in smoke → the soul flying off →
the headless soul), `v015_landing.png` (the 3 m ring → crabs shoved out → pumped once). Made by
`Scenes/Dev/PumpKingShots.tscn` (`Scripts/Protagonists/PumpKing/Dev/PumpKingShots.cs`; recipe in
its header).

## Decisions for the owner

1. **Head plan — recommendation:** grow the head about its **jaw**, not its centre (today it sinks
   ~4 px a pump, −21 px at five — the biggest error, in every clip); key a **collar socket into
   every clip** by generalising the stun loop's sway tool (the jump's collar moves −10 … +7 px with
   no keys); draw **the collar in front of the head** from the body's own frames (no new art: what
   makes him read as one character); then a **capped spring/tilt/bob**. No new animation, no
   Skeleton2D rig. Cost ~1–2 days of code. *Why:* measured on the sheets, three of the four
   failures are code-side; the owner ruled out per-size animation sets.
2. **One-way platforms:** the head bursts on one only when it comes **down** onto it; it flies up
   through one. *Why:* that is the platform's own rule for every body (a jump goes through), and a
   head bursting on the underside of a ledge he stands near would read as a bug.
3. **The air burst stays** (BA while the head flies). *Why:* it is all that is left of the old
   Rolling state's detonate and costs nothing; it lets a player burst over a foe or beside a
   jumper.
4. **Launch speed kept at 16 m/s.** On the flat a level throw lands 3.7 m out (the blast covers to
   6.7 m); aimed up or thrown from high ground it goes farther. *Why:* the owner asked for the
   bounce to go, not for a new range; a longer lob is one number if it feels short.
5. **Shift numbers:** no windup (the owner's "immediately"); invincible the whole soul (source
   `pumpking.soul`); **4 s** (was 6) at **8 m/s** (was 5; his own unpumped walk); cooldown **14 s**
   (was 12). *Why:* 6 invincible seconds of 12 would be half the fight; 4 of 14 is 29 %, and 8 m/s
   × 4 s still makes the boss's 18 m perch-to-perch trip with the climb.
6. **Which head Shift bursts:** the one in flight, where it is; else the one on his neck, at his
   neck (a point-blank blast — "get off me"); none while reloading. The soul is **headless**; a
   head regrown in flight shows when he is back.
7. **Landing "Make Way for the King":** shove out 3 m (his blast's radius and knockback), no damage,
   and +1 pump. *Why:* Tank/Guard: he clears his ground and arrives braced; a shove, not damage,
   keeps Tab from being a free blast.
8. **The boss lost "detonate" and "call back".** *Why:* a head that bursts where it lands leaves
   them nothing to do. **Consequence:** his castle's slope no longer carries his head 51 m to a
   player at its foot — from his balcony it reaches ~12 m, so the climb is where it hurts. Whether
   a boss head should fly faster is boss design (TBD #2).
9. **Sounds lean on purpose:** one render per row, pitch by stack/size at playback (`Keyed`), loops
   ≤ 0.4 s — see the audio budget below.
10. **`ba.explode`'s `dud` tag became `soul`** (no head ever pops without a blast now); its VFX and
    sound wear smoke and a rising wail for Shift's blast.

## For the lead

- **Audio memory budget (cross-session):** `AudioCheck`'s five-protagonist budget is 3380 KB.
  Base: pomegraknight 736, cleopastar 736, pixolotl 564, sifu 575, pumpking 595 KB. PumpKing is
  **761 KB** after 17 new rows; the five total **3.29 MB — passing by ~10 KB**. Any other session
  adding sounds will fail this check after the merge even if it passes on its own branch. Needs a
  budget decision (Audio.gdd §11) or leaner rows everywhere. (Also in the shared notes.)
- **Fields that hold the head's state (for pixo-rewind's partial file):** in flight `_velocity`,
  `_age`; after it goes off `_exploded`, `_freeTimer`, `ExplodedBy`, and the sprite's
  scale/flip + the `AnimationPlayer` clip (`roll` → `explode`). Gone: `_grounded`,
  `_ticksSinceRoll`, `_stillTimer`, `_autonomous`, `SetAutonomous`, and the roll exports.
  `Explode(bool manual)` is now `Explode(string by = null)`. `PrisonPumpkin` untouched. In
  `PumpKing`: `_activeHead`, `CurrentState` (`PKState.Rolling` = head in flight), `_soulActive`,
  `_soulCd`, the invincible source `PumpKing.SoulInvincibleSource`.
- **Merge spots** (all inside PumpKing's own blocks, between his existing rows): `VfxTable.Hits`
  (between `ba.head` and `ba.explode`), `VfxTable.Cues` (after the `// ── PumpKing's head`
  comment), `SfxTable.PumpKing()` (between its `ba.explode` row and `ba.head` attack),
  `FeelTable` (after the PumpKing comment). Check word lists: `VfxCheck.NamedCues` (after the
  pumpking tuple) and `AudioCheck` (between the two pumpking words) — if a sibling inserted at the
  same place, keep both.
- No engine code changed (`CharacterController`, realms, `GameManager`, `Arena.tscn` untouched).

## Shared files touched

`Scripts/Presentation/Vfx/VfxTable.cs`, `Scripts/Presentation/Audio/SfxTable.cs`,
`Scripts/Presentation/Feel/FeelTable.cs` (PumpKing rows only) · checks:
`Scripts/Bosses/Dev/BossFightCheck.cs` (head probes, his rules, the fight, sides),
`Scripts/Presentation/Dev/FeedbackCheck.cs` (the head probe's launch),
`Scripts/Presentation/Dev/VfxCheck.cs`, `Scripts/Presentation/Audio/Dev/AudioCheck.cs` (words;
`dud`→`soul`), `Scripts/Protagonists/Pixolotl/Dev/PixolotlAnimCheck.cs` (PumpKing's soul section
only: a soul cannot be stunned) · docs: `Docs/FOES.gdd` §8.3/§8.5, `Docs/Feedback.gdd` §6.3/§6.6.
Mine: `Scripts/Protagonists/PumpKing/{PumpKing,PumpKingHead,PrisonPumpkin}.cs`, `Dev/PumpKingShots.cs`,
`Scripts/Bosses/PumpKing/BossPumpKing.cs`, `Scenes/Dev/PumpKingShots.tscn`, `Docs/PumpKing.gdd`,
`Docs/Art/PumpKingHead.md`, `Tools/pumpking_head/contact_sheets.py`.

## Checks run (final tree)

- `dotnet build Fableland.csproj` — 0 warnings, 0 errors.
- Boss check — green, 297 checks (new probe `ProbeHeadBurstsOnContact`: level throw lands 3.7 m out
  after 0.23 s with no bounce; bursts against a wall and a ceiling; flies up through a one-way
  platform and bursts on its top; bursts where it lands on a slope; 4 s in the void. His rules: one
  pump at 6 m, the head lands in 0.37 s for 48 HP, back 1.5 s later. Soul trips 17.7 m each way.
  The fight: the player 6 m out from his perch is hit; heads fly ~12.5 m out).
- Testing check — green (90). Feedback check — green (251). VFX check — green (1516).
  Audio check — green (1151; budget note above). Pixolotl anim check — green (238).
- Run check — green (2163 checks, 8 worlds; on all 10 boss arenas he gets a head away at a
  player who only stands).
- Boss check re-run after the prison-pumpkin sprite — green (297).

## Caveats for KNOWLEDGE.md (v0.15)

- **A probe that sets a projectile down touching the floor tests the floor (v0.15, PumpKing's
  head).** *Symptom:* once his head burst on its first contact, the probes that "set it down
  rolling at rest height" toward a target measured only the blast — FeedbackCheck saw 1 hit of 2,
  the boss check's crab took 50 not 80, and the camera shake was read after it had decayed.
  *Rule:* throw a contact projectile in the air at its target (2 m off, 0.3 m up, at its real
  speed). *Why:* a probe's launch is part of its premise; a rule that changes what the first touch
  does changes which touch comes first.
- **A count reset by the event you wait for must be sampled going into each tick (v0.15, the boss
  check).** *Symptom:* "pumps before the throw" read 0 — the probe sampled `PumpStacks` after
  waiting, and the throw resets the stacks. *Rule:* sample the state at the top of each tick and
  keep the last value before the event. *Why:* the event and the reset are the same tick.
- **A VirtualPad nobody steps presses nothing (v0.15, a capture tool).** *Symptom:* the first
  capture run tapped Attack and Shift and nothing happened. *Rule:* whoever owns a pad calls
  `StepProcess()` / `StepPhysics()` every frame before the body reads it (a parent node processes
  before its children), as the checks and `BossBrain` do. *Why:* `Tap` only queues; the step turns
  it into a press.
- **A capture that presses once can lose its premise to a stun (v0.15).** *Symptom:* a crab stunned
  him as Shift was tapped and the "soul" frames showed him walking with his head on. *Rule:* press
  until the kit's state says it took (`SoulCommitted`, `HasLiveHead`), then time the frames from
  that tick; keep stray foes away. *Why:* a press in a stun is lost (v0.12.11's caveat).
- **A brain's stop window must be wider than a decision's travel (v0.15, BOSS PumpKing).** *Rule:*
  a brain that decides every `DecisionSeconds` stops within `max(reach, speed × period × 0.75)`;
  at 8 m/s a 0.6 m window would see the soul pass the perch and turn back. *Why:* between two
  decisions the held buttons keep moving him.
- **A kit rule that makes a state unreachable retires its probes, not their asserts (v0.15).** An
  invincible soul with no windup can never be stunned; the anim check's "stunned soul holds its
  frame" sections were replaced by a probe of the new rule (a stun on a soul lands nothing, the
  soul clip plays on, headless).
- **A sound row's memory is body × variants × stages × (tags + 1) (v0.15, audio).** *Rule:* pitch a
  ladder (a stack, a size) with `Keyed(degree, perVariant)` — one render — instead of `Staged(n)`;
  keep loops short. *Why:* the five protagonists share one memory budget (Audio.gdd §11).

## Open / follow-ups

- Build the head plan (A → B → C → D in `Docs/Art/PumpKingHead.md`).
- The head's explode clip (`Pump_head_explode`) shows a teal-green halo in its late frames (seen in
  `v015_shift_soul.png`, frame 3) — the website teal the stun loop also carried; an art fix.
- The soul clip's body is drawn ~20 % smaller than idle's (moot for the head now; an art note).
- Boss design (TBD #2): with heads that burst where they land, does his fight want a faster lob?
- The Black Prison's own sound and art pass (its rows are placeholders).

---

## Round 2 — the owner's answers (2026-12-02)

Fast-forwarded to the lead tip (v0.15.9 `ebe1ff7`) and built on it; every commit unversioned.

| The owner | What is there now |
|---|---|
| pk-shift: "Make the speed to 10.5 (50% burst). Needs to give him room to escape" | The soul flies **10.5 m/s**; 4 s and the 14 s cooldown kept. |
| pk-which-head: "If its flying, it doesn't matter. Only if the head is on his neck then explode" | Shift bursts **only the head on his neck**; a flying head flies on and goes off on its contact; none while reloading. |
| pk-plan: build it ("You can also redraw his head") | **A–D built** (`PumpKing.Neck.cs`, `Docs/Art/PumpKingHead.md` §6): by its jaw on a seat in the collar; `NeckSway` keyed on every frame of idle/walk/jump (`Tools/pumpking_head/neck_rig.py keys`); the collar's front drawn over the head from the body's own frame; lag ≤ 3 px, tilt ≤ 5°, landing squash. No redraw (decisions). |
| pk-boss: steeper, higher slope; two towers; several heads at once; shorter Shift | **Three heads a throw, 9° apart**; **Shift cooldown 8 s**; an aim that flies the real head (fall cap, its circle against the ground, a burst on contact); a new **"soul home"** rule; **his castle rebuilt** with a 45° terraced climb 24 m up and two staggered towers (6 m and 28 m) he flies between. |

### Pictures (`Docs/_handoff/pumpking/r2/`)
- `head_before_after.png` — the same eight cells (idle at 0/3/5 pumps, walk, the jump's crouch and tuck at 0 and 5, the stun) before and after.
- `head_in_game.png` — the real renderer: one and five pumps, standing, walking, mid-jump, landing.
- `head_idle.png`, `head_walk.png`, `head_jump.png`, `head_stun.png` — every frame at stages 0, 3, 5 (`neck_rig.py preview`).
- `castle_map.png` — the whole new castle with its markers; `castle_view_climb.png`, `castle_view_towers.png` — two in-game screens of it (`render_map_preview.py --view`).

### Decisions for the owner (round 2)
1. **"Mind" read as his neck** (pk-which-head).
2. **No redraw of his head.** The attachment is code and the body's own pixels; a redraw would need paid generation, which I did not ask for. Option if wanted: flatter, darker stem ends on the six stills.
3. **The seat is 5 world px deeper** than v0.15's, in the collar's neck hole behind the shirt points (C draws them over it).
4. **The boss throws three heads, 9° apart.** From a tower they come down a few metres apart; the first blast's knockback starts the player's i-frames, so a full volley rarely stacks (a hit: 30 HP at foe level 1, measured).
5. **His Shift cooldown is 8 s** (the protagonist's 14): he leaves when crowded about twice as often; still 4 s of flight.
6. **Two towers: taken** (the owner's "maybe"). **Staggered on purpose:** a head falls at 15 m/s while it flies 16 m/s across, so from a perch it reaches only a cone ~43° below him, nothing steeper than ~60°. With equal towers the front one caught every head from the back one. So the front tower is short (6 m, a jump; its perch watches the climb) and the back one tall (28 m; its balcony perch sees over the front one onto the climb, 40 m out). The foot of each tower is outside his reach, which gives the player a moment of shelter before the climb.
7. **The ladder hangs under the balcony, not past it**, so his throws fall clear of it (a ladder under his perch caught everything).
8. **"Soul home"**: knocked more than 7 m below his perch, he flies back up in Soul Form when it is ready (on towers he could not jump back).
9. **Perches 20 m across and 22 m up**: the trip takes ~3.5 s of the 4 s. The run check's perch-distance bound moves from 21 m to 32 m (a 10.5 m/s soul).

### Caveats for KNOWLEDGE.md (v0.15 round 2)
- **A stiff spring stepped once per rendered frame rings headless (v0.15 round 2, PumpKing's head).** *Symptom:* the head's lag never settled in the anim check. *Rule:* integrate a stiff spring in fixed sub-steps (1/240 s) of the body's act-delta. *Why:* headless, a rendered frame can stand for several physics ticks (v0.12.30's caveat), and ω·dt > 1 rings an explicit step.
- **Copy a sprite's frame on its `TextureChanged`, not in the owner's `_Process` (v0.15 round 2).** *Symptom:* the collar overlay showed the previous frame. *Rule:* a node that mirrors another sprite's texture follows its `TextureChanged` signal. *Why:* the `AnimationPlayer` is a child and changes the frame after the parent's `_Process`.
- **`IsOnFloor()` is the last move's answer (v0.15 round 2, the fight probe).** *Symptom:* a player teleported into the air read "on the floor" and the probe measured from mid-air. *Rule:* after moving a body, let it tick before asking.
- **A held jump is not a tap (v0.15 round 2).** *Symptom:* tapping `jump` for one tick gave a hop too low for a 4 m riser. *Rule:* hold it (14 ticks) for a full jump.
- **A projectile's reach is a cone when its fall is capped (v0.15 round 2, BOSS PumpKing).** *Symptom:* the boss's heads never reached a player, first because his own tower's roof stopped them, then the front tower, then its balcony. *Rule:* aim by flying the real projectile (its cap, its circle cast against the ground, a burst on contact), and lay a boss map so each perch's cone (~43° to ~60° down) is clear. *Why:* 16 m/s across against a 15 m/s fall cap.
- **A soul that ends under a one-way perch falls through it (v0.15 round 2).** *Rule:* a flight onto a one-way platform finishes from just above it.

### Shared files touched (round 2)
`Scripts/Protagonists/Pixolotl/Dev/PixolotlAnimCheck.cs` (PumpKing's sections: the seat, the per-frame key rule, `ProbeHeadOnTheBody`), `Scripts/Bosses/Dev/BossFightCheck.cs` (the fight probe on the new castle, "soul home"), `Scripts/Run/Dev/RunWalkCheck.cs` (the perch-distance bound), `Tools/realm_maps/build_maps.py` (`horror_pumpkings_castle` only), `Maps/horror_pumpkings_castle.json`, docs `FOES.gdd` §8.3/§8.5, `Feedback.gdd` §6.3, `VFX.gdd`, `Audio.gdd` (PumpKing rows). `PumpKingHead.Rewind.cs` / `PrisonPumpkin.Rewind.cs` untouched; `PumpKingHead.MaxFallMps` is new (a const the export uses). In `PumpKing`: `_activeHead` became `_heads` (a list; a throw resolves with its last head), `HandleHeadResolved(PumpKingHead)`.

### Checks (round 2, final tree, scratch HOME)
| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |
| BossFightCheck | OK, 391 checks — new: `ProbeHeadBurstsOnContact` unchanged; "soul home" (back on a 12 m perch in 4.2 s); the climb (28 m up the terraces in 4.8 s, 4 hops); the fight (opens 52 m above the player; at a player 38 m out and 38 m down he aims at 28°, hits within two throws for 30 HP; up to 3 heads out at once); soul trips both ways |
| MapContentCheck | OK, 3419 checks (the castle: 120 × 84 m, 3 nests, 2 perches) |
| RunWalkCheck | OK, 2163 checks — on all 10 boss arenas he gets a head away at a player who only stands |
| Zone6Check | OK, 115 checks |
| FeedbackCheck | OK, 246 checks |
| VfxCheck | OK, 1726 checks |
| AudioCheck | OK, 1206 checks (pumpking 761 KB) |
| TestingCheck | OK, 90 checks |
| PixolotlAnimCheck | OK, 264 checks — `ProbeHeadOnTheBody`: jaw on its seat at every stage (0.00 px), five pumps raise the top 42 px, the seat takes 7 heights through a jump, the lag ≤ 3 px and settles |

### Open (round 2)
- The head's art is not redrawn (decision 2); the six stills' round jaws would seat deeper with flatter stem ends.
- The castle is first-pass geometry: whether the front tower should have a ladder (today a 6 m jump), and whether the 8 s Shift makes him flee too often, want a playtest.
- The head's explode clip still shows the teal-green halo in its late frames (round 1's note).

---

## Round 3 — the owner's answers (2026-12-03)

On the lead tip v0.15.12 `9c67f2b` (fast-forwarded). Commits: `37475a4` (the numbers and the rule),
`ff0ff8c` (the probe and the prints), plus this hand-off with the docs.

| The owner | Now |
|---|---|
| r2-pk-cd: "Make it 10s" | BOSS Soul Form cooldown **10 s** (`BossSoulCooldownSeconds`; the protagonist keeps 14) |
| r2-pk-volley: "9 is too small. Make it 20, and … the consequent only deals 25% dmg" | Volley **20° apart** (`BossHeadSpreadDegrees`); **`PumpKingHead.VolleyScale`**: per body, a hit from another head within **0.5 s** of a head's full hit deals **25 %** |
| r2-pk-towers, r2-pk-home, r2-pk-ladder, r2-pk-redraw | kept as they are |

**Decisions (round 3).** The window is 0.5 s of game time (physics ticks, so a sped-up check
keeps it), opened only by a full hit — the reduced hits don't stretch it; a head's own contact and
its own blast are one head (80 whole, as before); the shove stays whole; the rule is on the head,
so it holds for any heads (one throw's three, two throws — a reload is 1.5 s — or two PumpKings).

**What 20° does** (the boss check's `volley 20°` lines, at the fight probe's player on the climb):
from the tall back tower (38 m across, 38 m up) the three burst at −21 m, +1 m and +17 m from the
player after 3.7, 2.7 and 2.0 s — **38 m apart over 1.8 s**, so only the aimed head can reach them;
from the short front tower (18 m across, 16 m up) at +9.4, +7.9 and +7.0 m after 0.57–0.75 s —
**2.4 m apart over 0.18 s**, inside the window, so the rule bites there (and that tower's lip shades
the upper climb: its heads burst on the bailey's edge — map geometry, kept for the rework).

**Checks (round 3).** Build 0/0 · BossFightCheck OK, 475 checks — new `ProbeVolley`: blasts of
50.0, 12.5 (0.1 s later) and 50.0 (0.77 s later) on a still level-6 crab; the `volley 20°` lines;
everything else as round 2 (the fight lands its first hit in two throws, 30 HP) · PixolotlAnimCheck
OK, 264 checks (PumpKing's head probes).

**Caveat for KNOWLEDGE.md (v0.15 round 3).**
- **A time window between hits counts physics ticks, not wall-clock (v0.15 round 3, the head's
  volley rule).** *Rule:* measure a gameplay window in `Engine.GetPhysicsFrames()` and convert
  seconds with `PhysicsTicksPerSecond / TimeScale`. *Why:* the checks run at several times speed
  (both raised together), and a wall-clock window would shrink there by that factor.

---

## v0.16 — numeric file (step 1: the protagonist)

On v0.16.0 `404a180` (merged, a fast-forward). Commits: `cc9a484` (the type, the file's sections,
the probe's before-lines), `833ff6f` (the kit reads the file; the old homes deleted).

**`Data/Balance/Protagonists/PumpKing.json`** (`PumpKingNumbers : FighterNumbers`, not sealed):

| Section | Keys |
|---|---|
| `body`, `magazine` | as data-core part 1 wrote them (hp 200, 8 m/s, 1 jump; 1 head, 1.5 s reload) |
| `ba` | `launchSpeedMps` 16 |
| `skill1` (Soul Form) | `cooldownSec` 14, `durationSec` 4, `speedMps` 10.5 |
| `skill2` (Pump Up, the shell) | `cooldownSec` 0.5, `maxStacks` 5, `shieldPerStack` 20, `moveSpeedPenaltyShare` 0.4 |
| `ult` (the Black Prison) | `castRangeM` 8, `radiusM` 8, `warnSec` 1, `holdSec` 4, `recast` {`mouthSec` 0.4, `blastDamageMult` 2}, `pumpkins` {`everySec` 0.5, `growSec` 0.25, `minRadiusM` 0.25, `maxRadiusM` 0.6, `minDamage` 10, `maxDamage` 25, `minSpeedMps` 9, `maxSpeedMps` 13, `spawnShare` 0.85, `lifetimeSec` 2} — the pumpkin count is `holdSec / everySec` (8), computed |
| `arrival` | `pumps` 1 (the shove is the head's blast radius and knockback) |
| `shots.head` | `contactDamage` 30, `lifetimeSec` 4, `maxFallMps` 15, `blast` {`radiusM` 3, `damage` 50, `knockbackMps` 15}, `volley` {`windowSec` 0.5, `damageShare` 0.25} |

No `passive` (the shell's numbers are Pump Up's), no `statuses`. The head's bounce and roll are gone
since v0.15, so they have no keys.

**How it is read.** `PumpKing` overrides `NumbersPath` (`PumpKingNumbers.Path`), `ReadNumbers()` is
virtual, `N` is lazy. The head is handed `N.Shots.Head` at `Init`, the prison `N.Ult` at `Begin`
(`PumpKing.UltNumbers`), each pumpkin its prison's lifetime. The base plays `body` and `magazine`, so
`InitCharacter` no longer sets speed, jumps or the magazine.

**Until step 2 (BOSS PumpKing untouched, as asked):**
- He inherits `NumbersPath`, so his body comes from the protagonist's file: identical (hp 200,
  8 m/s, 1 jump; the rest `Shared/Fighter`'s, as before).
- His magazine stays `BossTable`'s through the `AmmoDefinition` virtual (the protagonist's is
  now `null`: his file's).
- `SoulCooldown` and `PumpInnerCD` are settable properties over the file, because his
  `BeginFight` still writes them (10 s, and × his cooldown scale).
- The read-only members his brain reads (`SoulMoveSpeed`, `HeadLaunchSpeed`, `ExplosionRadius`,
  `MaxPumpStacks`, …) are px/seconds properties over `N`.
- Static accessors over the protagonist's file keep the old names for code with no PumpKing at
  hand: `PumpKing.PrisonCastRangeM` and `UltBlastDamageScale`; `PumpKingHead.MaxFallMps`,
  `VolleyWindowSeconds` and `VolleyShare`; `BlackPrison.WarnSeconds`, `HoldSeconds`, `RadiusM`,
  `PumpkinEvery`, `PumpkinCount`, `PumpkinMin/MaxDamage` and `MouthSeconds`;
  `PrisonPumpkin.LifetimeSeconds`. The checks and `BossPumpKing.cs` read these. Step 2 points the
  boss's at its own `N`.

**Left in code** (T60 §1):
- **Presentation:**
  - the head rig's look in `PumpKing.Neck.cs`: the jaw table, the collar's rest point, the seat's depth, the collar band, the spring, the tilt, the squash;
  - `HeadScales`, the head's size per pump (visual only, per the GDD);
  - `NeckRegions` and the prison pumpkin's art region;
  - `ShieldCueInterval`, the shell cue's throttle;
  - the explode clip's hold and scale (`ExplosionAnimHold`, `ExplosionVisualScale`);
  - the prison's fade and bristles, and the pumpkin's fade.
- **Physical model:** the head's `FallGravity` (`Units.Gravity`).
- **Engineering and wiring:**
  - `NeckOffset`, the launch point's fallback when `FirePoint` is missing;
  - the prison's `Z`, `Epsilon` and draw segments;
  - `SoulInvincibleSource`, a string.
- **Not touched:** `BossPumpKing.cs`, `BossTable.cs` and `Bosses/*.json` (step 2).

**Probe.** `NumbersProbe` before and after: **identical** (374 lines; PumpKing's 35 kit lines under the
old names, and the `PumpKing` and `BossPumpKing` scenes' body and magazine).

**Caveats for KNOWLEDGE.md (v0.16).**
- **A kit that moves before its boss subclass keeps the members the subclass touches (v0.16,
  PumpKing).** *Symptom (avoided):* `BossPumpKing.BeginFight` writes `SoulCooldown` and
  `PumpInnerCD`, and its brain reads `SoulMoveSpeed` and `PrisonCastRangeM`; deleting them would
  have broken a file the move must not touch. *Rule:* keep them as properties over `N` (settable
  where the subclass writes, defaulting to the file) and static accessors over the same file for
  static uses; remove them in the boss's own step. *Why:* one home is the file, not the member's
  absence. The subclass changes in its own commit.
- **To print a kit's old exports before a move, build it bare (v0.16, NumbersProbe).** `new PumpKing()`
  and `new PumpKingHead()` outside the tree carry their field initialisers. Those are the
  effective values when the scene sets none, so the probe's before-half needs no scene and no
  table. *Check the scene first:* a `.tscn` line beats the initialiser (T60 §6).

**Checks (v0.16 step 1, scratch HOME).** `dotnet build` 0/0 · BalanceCheck OK, 91 checks; its lint for
PumpKing's folder: 43 consts and 18 exports before, **24 consts and 4 exports** after, every one in the
"left in code" list above (`PumpKing.Neck.cs` 13, `BlackPrison.cs` 8, `PrisonPumpkin.cs` 2,
`PumpKing.cs` 1 const and 1 export, `PumpKingHead.cs` 3 exports) · NumbersProbe identical ·
PixolotlAnimCheck OK, 264 (his head probes) · RunWalkCheck OK, 2163 · TestingCheck OK, 90 ·
BossFightCheck, run alone: OK, 492 (the volley lines unchanged).

## v0.16 step 2 — BOSS PumpKing's numbers

On v0.16.7 `896716f` (merged). Commits: `7f91b86` (the files, the type, the row), and the code commit
after it (the boss reads its file; step 1's shims gone).

**`Data/Balance/Bosses/PumpKing.json`** (`BossPumpKingNumbers : PumpKingNumbers`, sealed), `basedOn:
"Protagonists/PumpKing"`:
- **The kit patch:** `ba` {`heads` 3, `spreadDeg` 20} and `skill1` {`cooldownSec` 10}, each with
  the owner's words in its `_note`. Everything else is the protagonist's, merged.
- **Kept:** his `magazine` (data-core's; the same values as the protagonist's today) and his
  `boss` block (data-core's).
- **`brain`:** `pressureRangeM` 3.5, `pressureLevelM` 2.5, `pressureSec` 1.2,
  `pumpOneBeyondM` 5, `pumpTwoBeyondM` 8, `pumpThreeBeyondM` 14, `leadSec` 0.25,
  `homeBelowM` 7, `perchReachM` 0.6, `soulCruiseM` 1.5, `soulDescendWithinM` 2,
  `prisonLeadM` 5, `prisonStillMps` 1.
- **`brain.ruleCooldowns`:** `recastSec` 0.3, `blackPrisonSec` 0.5, `soulAwaySec` 2,
  `soulHomeSec` 2, `bowlSec` 0.4, `pumpSlackSec` 0.05. These were literals in `BuildRules`; a
  brain's timing is balance (T60 §1).

**The protagonist's file** gains `ba.heads` 1 and `ba.spreadDeg` 0: the kit's own literals, which the
boss patches.

**How it reads:**
- **Boss:** `BossPumpKing` overrides `NumbersPath` (`BossTable.PumpKing.NumbersPath`) and
  `ReadNumbers()` (`BossPumpKingNumbers`). The kit's own reads (`N`) then play his patch, and
  his brain reads `B.Brain`. `BossTable.PumpKing.NumbersType = typeof(BossPumpKingNumbers)`.
- **Cooldowns:** `SoulCooldown` and `PumpInnerCD` are the file's cooldown times a
  `KitCooldownScale` (1 for him; the boss sets his row's `boss.cooldownScale` in `BeginFight`).
  This replaces step 1's settable shims.
- **Heads:** `HeadsPerThrow` and `HeadSpreadDegrees` read `N.Ba`; the boss no longer overrides
  them.
- **Magazine:** his is his file's, played by the base. `AmmoDefinition` is gone from both
  classes.
- **Static accessors kept for code with no fighter at hand (the checks):**
  `BossPumpKing.BossHeadsPerThrow`, `BossHeadSpreadDegrees`, `BossSoulCooldownSeconds`,
  `HomeBelowM`, `PrisonLeadM` and `PrisonStillMps` over his file; step 1's over the protagonist's.
  His own code reads `N`/`B` throughout, including the aim's fall cap and the prison's cast range.

**Left in code:** `HeadRadiusPx` 44 (the aim's copy of the head's collision circle, a scene line in
`PumpKingHead.tscn`) and the aim simulation's `1/60` s tick (engineering). For the lead: the head's
hitbox is a balance number by T60 §1. Moving `PumpKingHead.tscn`'s circle to `shots.head.radiusM` (and
deriving both from it) is a candidate.

**Probe.** NumbersProbe before and after: identical except one added line,
`kit BossPumpKing rules recast=0.3 prison=0.5 soulAway=2 soulHome=2 bowl=0.4 pumpSlack=0.05`. It
reads against the literals it replaced. The `BossPumpKing` scene's body and magazine lines are
unchanged.

**Caveat for KNOWLEDGE.md (v0.16 step 2).**
- **A boss that patched its kit with overrides moves the patch into its file, not into its class
  (v0.16, BOSS PumpKing).** *Symptom (avoided):* `HeadsPerThrow` and `HeadSpreadDegrees` were
  virtuals the boss overrode with consts, and `SoulCooldown` was written in `BeginFight`. Moved
  as they were, they would have kept a second home beside the file. *Rule:* give the kit's
  literal its key in the protagonist's file, let the boss's file patch it, and have the kit read
  `N`. A row-wide multiplier (`boss.cooldownScale`) is applied as a scale on top of the file,
  never written back into a number. *Why:* `basedOn` is the boss's override mechanism; class
  overrides of numbers would be invisible to the file.

**Checks (v0.16 step 2, scratch HOME).** `dotnet build` 0/0 · BalanceCheck OK, 169 checks, 23 files (his
file through `BossTable.PumpKing.NumbersType`) · NumbersProbe as above · PixolotlAnimCheck OK, 264 ·
RunWalkCheck OK, 2163 · TestingCheck OK, 90 · BossFightCheck, run alone after the others: OK, 492 — his
fight unchanged (the volley's 50 / 12.5 / 50, the 20° spread lines, soul home in 4.2 s, both soul
trips, the first hit within two throws).
