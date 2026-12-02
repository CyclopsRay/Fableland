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
