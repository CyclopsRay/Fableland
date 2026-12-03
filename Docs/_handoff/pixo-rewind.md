# pixo-rewind — hand-off (v0.15: Pixolotl's Shift, her ultimate and her arrival)

Branch `claude/v015-pixo-rewind-f62841`. Five turns, newest first below:
**v0.16** (her numbers into her numeric file, on the integrator's `404a180`, v0.16.0) ·
**round 3** (the owner's second answers, on the lead's landed tip `9c67f2b`, v0.15.12) ·
**round 2** (the owner's answers, on the lead's tip `ebe1ff7`, v0.15.9) · the second turn
(merged with the integrator at `f06be48`, v0.15.5, and fitted to the kits' final code) · the
first turn (cut from `c772692`: the tape, and Shift as a rewind of the whole field).
Unversioned commits; nothing pushed; I did not edit the version trio, `KNOWLEDGE.md`,
`Migration.md` or `HANDOFF.md`. Sifu Pangda's kit is untouched (his bottle has a
`PangdaBottle.Rewind.cs` beside it, which the first brief asked for).

## v0.16 — numeric file

A pure refactor: **no number changed.** Built on the integrator `404a180` (v0.16.0; my branch
was its ancestor, so a fast-forward). Unversioned commits, one piece each: `1fb6ab9` (her
lines in the numbers probe, from the old table) · `638ab19` (`PixolotlNumbers` and the file's
sections) · `05cf14b` (her kit on the file; `PixolotlDef` and `CharacterTable.Pixolotl`
deleted) · `0ec46c4` (the bubble scene's copy of a radius) · and the last, this section's
(with her GDD pointing at the file).

### The file — `Data/Balance/Protagonists/Pixolotl.json` (74 keys after `basedOn`)

Its shape is `PixolotlNumbers : FighterNumbers`
(`Scripts/Data/Numbers/Protagonists/PixolotlNumbers.cs`; `RewindScope` moved there with it).
One key per old field, the same value, metres and seconds.

| Section | Keys | Was (`PixolotlDef`) |
|---|---|---|
| `body`, `magazine` | as data-core left them | `BaseHp`, `MoveSpeedMps`, `MaxJumps` (her `InitCharacter` lines are gone: the base plays them) |
| `passive.tape` | `lengthSec` 3 · `frameIntervalSec` 0.3 | `TapeSeconds`, `FrameInterval` |
| `passive.float` | `fallGravityMult` 0.45 · `hoverHeightM` 0.2 · `hoverBobM` 0.06 · `hoverBobsPerSec` 0.7 | `FloatFallGravityScale`, `HoverHeightM`, `HoverBobM`, `HoverBobHz` |
| `ba` | `anglesDeg` [0, 25, 65, 115, 155, 180] · `liveVolleys` 3 | `BubbleAnglesDeg`; the literal `* 3` of her pool |
| `skill1` (Shift) | `cooldownSec` 15 · `shiftScope` "side" · `catchSec` 0.12 · `minTapeSec` 0.25 · `rateStartMult` 0.4 · `rateMaxMult` 1.5 · `rampSec` 0.4 · `healShare` 0.5 · `damageReductionShare` 0.4 · `recoverySec` 0.25 · `arrive.halfSideM` 1.5 · `arrive.damage` 25 | `ShiftCooldown`, `ShiftScope`, `ShiftCatchSeconds`, `ShiftMinTapeSeconds`, `ShiftRateStart`, `ShiftRateMax`, `ShiftRampSeconds`, `ShiftHealShare`, `ShiftDamageReduction`, `ShiftRecovery`, `ShiftArrivalHalfM`, `ShiftDamage` |
| `skill2` (E) | `cooldownSec` 10 · `localTimeMult` 1.5 · `frameLimit` 10 · `maxRealSec` 3 | `ESkillCooldown`, `ELocalTimeRate`, `EFrameLimit`, `EMaxRealSeconds` |
| `ult` | `radiusM` 8 · `castSec` 1.5 · `waveSec` 0.15 · `catchDamage` 20 · `catchStunSec` 0.5 · `rewindSec` 3 · `healShare` 0.5 · `takesHerSide` false | the eight `Ult*` |
| `arrival` | `bubbleSec` 3 · `bubbleDiameterM` 2.6 · `soakStartShare` 0.75 · `ccStunSec` 0.3 · `popDamage` 20 | the five `Arrival*` |
| `shots.bubble` | `damage` 20 · `speedMps` 6 · `directionalSec` 1.5 · `brakeSec` 0.15 · `riseSpeedMps` 2 · `visualDiameterM` 0.9 · `foeDiameterM` 2 · `terrainDiameterM` 0.4 · `lifetimeSec` 10 | the nine `Bubble*` |
| `statuses.trap` | `durationSec` 1 | `ShiftTrapSeconds` |

**How it is read.** `Pixolotl` overrides `NumbersPath`, has `ReadNumbers()` (virtual, for a
boss) and a lazy `N`; `Numbers` is the same object for what she makes. A bubble is handed
`shots.bubble` before it enters the tree (its `_Ready` sizes its circles) and again when it is
fired; her ultimate's bubble keeps the numbers of the Pixolotl who cast it (it can outlive
her on the field). `Pixolotl.ReelRate` takes the reel's numbers. The two per-instance
switches still work: `her.ShiftScope` and `bubble.TakesHerSide` are overrides over the file.
**With no Pixolotl at hand** — the arena starting the tape (`GameManager`), the two checks,
the numbers probe, a bubble nobody handed anything — code reads `PixolotlNumbers.File`.
`CharacterTable.WindsTheTape` is unchanged (an identity rule, not a number).
`CharacterTable.Protagonists`' row is `typeof(PixolotlNumbers)`.

### For your ruling

V1. **The 14 consts in her folder stay in code — the brief said to move them.** They are what
    `BalanceCheck`'s lint counts there, and every one is a drawing or an array size (the
    list is below). By T60 §1 that is presentation or engineering, the same rule the brief
    applies to `RewindEchoView`; three are texture pixels or ticks, which T60 §3 bars from a
    numeric file. If you want any of them in the file all the same, name them and say which
    section: it is a few lines each.
V2. **`skill1` is Shift and `skill2` is E** (T60 §3: the sections follow `ControlAction`;
    Shift is `Skill1` in her kit, as in Sifu's). The brief's "`skill2` (the tape)" does not
    match that, so **the tape is under `passive`**: it is her passive (the garland shows
    it), it is recorded whether or not Shift is ever pressed, and both `skill1` and `ult`
    wind it.
V3. **Four drawn-only numbers did move**, because they were fields of `PixolotlDef` and "one
    key per old field": `passive.float.hoverHeightM` / `hoverBobM` / `hoverBobsPerSec` and
    `shots.bubble.visualDiameterM`. Say if they should go back to code as presentation.
V4. **`statuses.trap.durationSec`** holds her Shift's trap (you listed `statuses`); the
    alternative is `skill1.arrive.trapSec`, beside the damage it comes with.
V5. **`ba.liveVolleys`** is new as a key: the pool's `× 3` was a literal, and the GDD calls
    it a rule ("the live cap is 18 — three volleys of six").
V6. **Names:** the rates are `rateStartMult` / `rateMaxMult` (tape seconds per second), the
    gravity share is `fallGravityMult`, E's rate `localTimeMult`, the bob `hoverBobsPerSec`
    (T60 has no Hz). `shiftScope` keeps its word, as T60's own example writes it.
V7. **`PixolotlBubble.tscn` lost `radius = 64.0`**: a second home of `foeDiameterM / 2` that
    `_Ready` always replaced.
V8. **`RewindTimeline`'s field default was `3 × 60 + 1`**, a copy of the tape's length that
    `Ensure` always overwrote; it is `2` now with a note. The capacity in play is unchanged
    (`Ensure(from, lengthSec)`).

### Left in code, and why (T60 §6.7)

**The 14 the lint counts in `Scripts/Protagonists/Pixolotl/`:**

| File | Const | What it is |
|---|---|---|
| `PapelPicadoTrail.cs` | `Stride` 3 · `MaxPoints` 64 · `MaxFlags` 16 | how finely the garland samples the tape, and its arrays' sizes (engineering; ticks, not seconds) |
| | `FlagW` 40 · `FlagH` 48 | the flag texture's pixels |
| | `FlagScale` 1.4 · `HangSeconds` 0.12 · `TailSeconds` 0.35 | how a flag is drawn: its size, its unfolding, the tail's fade |
| `PixolotlShell.cs` | `CloseSeconds` 0.12 · `BreatheHz` 1.6 · `Breathe` 0.03 | the drawn shell closing and breathing |
| `PixolotlTimeBubble.cs` | `FadeSeconds` 0.45 · `Teeth` 36 | the bubble's picture fading after it is over; teeth on its drawn rim |
| `Pixolotl.cs` | `WalkSpeedThresholdMps` 0.25 · `points` 16 | when the walk clip plays (Sifu's stayed too); corners of her hover shadow |

**Literals, also presentation or engineering:** the camera shake at Shift's arrival (0.38);
the cue box of E (0.85 × 1.1 m); the hover shadow's size, fade and squeeze; the sprite's lift
speed; the arrival shell's thinning (alpha 0.25–1); the time bubble's drawing (its colours,
strokes, the 1 m it starts from, the 0.25 s its wave settles in) and the shells it puts on
the caught (1.4 m at least, 2.4 × a body's radius); the bubble's drawn arc. **Engineering:**
`ResolveSafeFramePosition`'s search (0.25 m steps, 8 rings) that keeps her arrival out of
terrain; every `0.0001` guard.

**Presentation, as you said:** `RewindEchoView` — `ReachSeconds` 0.6 · `SnapShare` 0.14 ·
`Scraps` 14 · `UnfoldSeconds` 0.14 · `UnfoldStagger` 0.03 · `FadeSeconds` 0.7 · `MaxMarks` 48 ·
`MaxTrails` 24 · `TrailPoints` 64 · `Stride` 3, and its seven paper colours.
`RewindTapeView` (Shift's wash) likewise.

**The tape's own engineering** (`RewindTimeline`): `TicksPerSecond` 60 (the physics rate),
`CutDistance` 300 m (a step longer than that in one tick is a realm's transfer, not motion).

**Not numbers:** `CharacterTable.WindsTheTape` (which protagonist's party records the
field); what counts as crowd control (a rule in `Pixolotl.ShrugsOff`; its one number,
`arrival.ccStunSec`, is in the file).

### Caveats for KNOWLEDGE.md (v0.16)

```
### A default taken from a kit's numbers cannot be a property initializer (v0.16, pixo-rewind)
- Symptom: `public RewindScope ShiftScope { get; set; } = CharacterTable.Pixolotl.ShiftScope;`
  has nothing to read once the numbers are an instance's: an initializer runs before the
  object exists, so it cannot see N, and reading the file statically there would give a boss
  its protagonist's value.
- Rule: a per-instance switch over a number of the file is a nullable override —
  `get => _scope ?? N.Skill1.ShiftScope; set => _scope = value;` — never an initializer.

### What a kit makes takes its numbers at birth, not from its maker later (v0.16, pixo-rewind)
- Rule: an object that can outlive the body that made it (Pixolotl's ultimate bubble after a
  Tab; a pooled bubble a later body adopts) keeps the numbers object it was given — the time
  bubble stores the caster's at Begin, a bubble gets shots.bubble before AddChild and again
  when fired. It never asks `_owner.Numbers` in a tick: the owner may be freed.
- Why: the old static table was always there; an instance's numbers are only as alive as the
  instance.

### A scripted rename of `def.X` to the file's path needs a root per file (v0.16, pixo-rewind)
- Symptom: after rewriting `CharacterTable.Pixolotl.X` and `def.X` in one pass, a check method
  that had read the table directly (no local `def`) did not compile — the good outcome. In a
  file where another `def` is in scope (a BossDef, an ammo def) the same pass would compile
  and read the wrong thing.
- Rule: rename only the old type's own member names, per file, and read the build's errors;
  then diff the numbers probe before and after. The probe is what proves the move.
```

### The probe and the checks

`NumbersProbe` (`res://Scenes/Dev/NumbersProbe.tscn`), before on `1fb6ab9` (her 51 lines read
from `CharacterTable.Pixolotl`) and after the move: **identical, line for line** (395 lines). Her lines print every former field under its old name, the pool's `3`, and
`WindsTheTape`.

All headless under a scratch `HOME`, one after another (never in parallel). `dotnet build
Fableland.csproj`: **0 warnings, 0 errors**.

| Check | Result |
|---|---|
| `BalanceCheck` | OK (91 checks, 9 files) |
| `PixolotlKitCheck` | OK (75 checks) |
| `PixolotlAnimCheck` | OK (264 checks) |
| `RunWalkCheck` | OK (2163 checks, 8 worlds) |
| `TestingCheck` | OK (90 checks) |
| `BossFightCheck`, run alone | OK (492 checks, 13 bosses) |

All six ran on the final tree (after the bubble scene's line was removed); the probe was run
a third time there and is still identical.

`BalanceCheck` prints her as `Protagonists/Pixolotl protagonist 74 keys ← Shared/Fighter … ba ·
skill1 · skill2 · ult · arrival · passive`, and its lint still lists the 14 consts above
(7 + 2 + 3 + 2), which is V1.

## Round 3 — the owner's second answers (2026-12-03)

Built on the lead's landed tip (`9c67f2b`, v0.15.12 — my branch was its ancestor, so that was
a fast-forward, not a merge). Four changes, all Pixolotl's; unversioned commits, in order:
`8a1ef34` (Shift) · `eed70b8` (its probe) · `32f7b13` (the arrival bubble, both changes) ·
`b488099` (the figures) · `b715164` (the capture take, the pictures) · `118d5ec`
(Pixolotl.gdd v1.7, the cue docs) · `cd80e3d` (a probe step made frame-proof) · and the
last, which holds this section and the tape probe's part 1d. **It supersedes, where they differ, Round 2's "3. The arrival soaks…",
its R2, R11 and R15, and "she is invincible meanwhile".** The nine decisions the owner kept
(boss, cast, caught, heal, helpless, hp, name, side, wash) are untouched; the ultimate's name
is no longer a proposal.

### 1. Shift no longer makes her invincible: 40 % off, and the hits count

The owner: *"She shouldn't be invincible while rewinding. Let's grain her a 40% dmg reduction
for now."*

| | In the 0.12 s plant | While the tape rolls | In the 0.25 s recovery |
|---|---|---|---|
| A blow's damage | whole, at once | **60 %**, banked: her HP stands still, the net lands at her arrival | whole, at once |
| A shove | lands | void | lands |
| A stun, a trap | takes hold | **does not take hold** | takes hold |
| A silence | lands (it never stops a skill under way) | the same | the same |

- **The hits count, and the tape cannot wind them away.** Shift never wound her HP; what
  would have given a rewind's blow back is her *arrival heal* (half of "HP at the point she
  arrives at − HP now"). So her HP is held from the tape's first roll to her arrival
  (the ultimate's `IHpHold`): the heal is worked out from the HP she had when the tape
  started, then the bank lands. Half of what she had lost *before* the roll comes back;
  none of the rewind's own blows does. If the net takes her to nothing she dies at her
  arrival — never in the middle of the tape.
- **Knockback and crowd control while the tape drives her (you asked): damage counts,
  control does not.** A shove is void — the tape places her every tick, and her arrival
  gives her the motion she had at that point of her path. A stun or a trap does not take
  hold. Why: a rewind is her body played backwards along a path it has already taken, so
  there is nothing for either to hold; one that waited for her arrival would punish her
  afterwards for a blow whose damage she has already paid; and "crowd control breaks the
  rewind" would make Shift a coin-toss against every boss that stuns. It is one line to
  change (`Pixolotl.ShrugsOff`, its first line).
- **The 0.12 s plant gets none of it.** The plant can be let go at no cost; had the
  reduction and the shrug begun at the press, tapping Shift would have been a free answer to
  every stun. (Round 2's Shift had that hole as invincibility; it is closed with this.)
- **With her arrival bubble** the two reductions multiply (as it forms: 25 % × 60 % = 15 %
  of a blow). Crowd control the tape shrugs off is not what the bubble is spent on.

### 2 and 3. The arrival bubble takes one crowd control and bursts; it bursts at its end too

The owner: *"She should immune a CC, so the bubble burst. If you think 3s immunity is too long,
we can change to 2s."* and *"After it enter its lifespan it also explode"*.

- Crowd control is as defined in round 2: a stun of **0.3 s or more**, **Trapped**,
  **silenced**. The first one aimed at her **does not land**; the bubble is spent on it at
  once (no more soak; the next crowd control lands) and bursts on her next frame: 20 to
  every foe within its 1.3 m, `arrival.pop` tag `cc`, with the block shine it already had.
- What carried the crowd control still does the rest of what it does: a stunning blow deals
  its damage, soaked, and its shove.
- Left alone it bursts at the end of its 3 s with the same 20 and the same reach
  (`arrival.pop` tag `end`: the strip without the shine, the same sound). `arrival.end` is
  gone. Duration 3 s, as you ruled.

### 4. The ultimate's trails and figures stand as the bubble forms; a figure reached is used up

The owner: *"At the time the ult is formed, and all foes are knocked over, the trail and their
attack paper figure shows up. When the foes rewind to the figure, it has a visual effect"*.

- On `ult.catch` every caught thing's trail is laid and every figure of a caught body that
  lies on the stretch the rewind will carry it back over stands up — all at once, opening
  upward from their feet one after another (0.14 s each, 0.03 s apart).
- When the tape carries a body back to one of its figures the figure is **used up**: it
  snaps bright and a little larger (0.08 s), folds shut on its own middle like a flag turned
  edge-on while it lifts, and its paper goes off in **fourteen scraps of its own colour**
  (three tones of it) that tumble, fall and thin out. 0.6 s in all; then it is gone.
- Visual only, as asked: no sound of its own.

### Numbers (round 3)

| What | Value | Where |
|---|---:|---|
| Shift's reduction while the tape rolls | 40 % | `PixolotlDef.ShiftDamageReduction` |
| The plant (no reduction, no hold) | 0.12 s | `ShiftCatchSeconds` (unchanged) |
| Arrival bubble: life · soak · burst · reach | 3 s · 75 % → 0 · 20 · 1.3 m | `ArrivalBubbleSeconds`, `ArrivalSoakStart`, `ArrivalPopDamage`, `ArrivalBubbleDiameterM` (unchanged) |
| A stun that is crowd control | 0.3 s or more | `ArrivalCcStunSeconds` (unchanged) |
| A figure's end · its snap · scraps | 0.6 s · 14 % of it · 14 | `RewindEchoView.ReachSeconds`, `SnapShare`, `Scraps` |
| A figure standing up · the gap between two | 0.14 s · 0.03 s | `RewindEchoView.UnfoldSeconds`, `UnfoldStagger` |

### Decisions for the owner (round 3; each is mine)

S1. **Banked, not taken at once.** Her HP bar stands still while the tape has her and drops
    at her arrival; each hit still shows its number and raises its cues. Taken at once
    instead, she could die in the middle of the tape — it is the same hold the owner
    designed for what her ultimate winds back.
S2. **Damage counts, control does not** (above). A silence is not shrugged off.
S3. **The plant is outside it** (above).
S4. **Healing she receives while the tape has her is banked whole**, with the damage.
S5. **The bubble's burst is dealt on her next frame**, not inside whatever laid the crowd
    control (that may be a realm's loop over its members). The bubble is already spent in
    between.
S6. **A realm's silence, taken by the bubble, is off for that whole stay**: a realm lays its
    silence once, as a body enters. Tab to Pixolotl inside a BOSS PumpKing's Black Prison
    and she is not silenced there (and has lost her soak). To make the bubble burst without
    taking a silence is one condition in `ShrugsOff`.
S7. **A flinch is not crowd control** (round 2's line): it lands, and the bubble stays.
S8. **Which figures stand:** those on the stretch the tape can carry the body back over —
    3 s, or to its beginning if that is nearer. A moment in the very tick of the catch is
    not shown.
S9. **The effect** (snap, fold, scraps) and that the figures open one after another.
S10. **A used figure is gone for good**, and so is any noted moment that a rewind has
     un-happened (see the caveat: round 2 kept them, and a later ultimate would have met
     them at once).

### Engine and shared files touched in round 3

- `Scripts/Gameplay/Characters/CharacterController.cs` — **one hook**: `enum CrowdControl`
  and `protected virtual bool ShrugsOff(CrowdControl kind, float seconds)`, asked in
  `TakeHit` (before a stun is laid), `ApplyTrapped` and `SetSilenced(on)`. The base returns
  false: no other fighter or boss changes.
- `Scripts/Gameplay/Combat/Rewind/RewindTimeline.cs` — `ReachOf(owner, node)`: how far a
  rewind can carry a thing in all (for whoever shows it).
- `Scripts/Data/CharacterTable.cs` — `ShiftDamageReduction` in Pixolotl's row.
- `VfxTable.cs`, `SfxTable.cs` — two comments; `VfxCheck.cs` — `arrival.pop` is tried with
  the tag `end` too. No row added or removed (`arrival.end` never had one).
- Mine: `Pixolotl.cs` (the arrival block, `AbsorbDamage`, `ShrugsOff`; the hit filter
  `pixolotl_arrival` is gone), `Pixolotl.Rewind.cs`, `RewindEchoView.cs` (rewritten),
  `RewindCapture.cs` (the ult take), `PixolotlKitCheck.cs` (arrival stage, 75 checks),
  `BossFightCheck.Rewind.cs` (part 1c, new; part 6's figures).
- Docs: `Pixolotl.gdd` v1.7, `Feedback.gdd` §6.7–6.8 (three cells), one sentence in `VFX.gdd`.
- Not touched: the version trio, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md`, anyone else's kit.

### Caveats for KNOWLEDGE.md (v0.15, round 3)

#### What a rewind has un-happened must be dropped by whoever keyed data to it (v0.15, pixo-rewind r3; found reading round 2's code)
- **Symptom it would have had:** after her ultimate, a second one cast later would show —
  and at once use up — figures of moments that the first had wound back past: their marks
  lay *ahead* of where the body now stood on its tape, so "the body has come back to this
  moment" was true the instant it was caught again.
- **Rule:** whatever stamps a mark with `RewindTimeline.SerialOf(node)` drops, when a rewind
  ends, every mark whose serial is greater than the node's serial now.
- **Why:** a thing's serial falls when it is wound back and rises again from there; the
  stretch in between has not happened on its tape any more.

#### A probe that counts ticks to something `_Process` does is counting frames (v0.15, pixo-rewind r3; found by the mutation run)
- **Symptom:** "in the plant before the tape rolls a 10 blow must land whole (planted
  False …)" in a run where it had always passed: the probe pressed Shift, waited two physics
  ticks and assumed she had planted. A slow turn of the main loop runs two physics ticks
  before her next `_Process`, where her press is read.
- **Rule:** wait for the state (`for (…; !planted; …) await Ticks(1)`), never for a count of
  ticks; and when the state is shorter than a long frame (the plant is 0.12 s), throw the
  blow only if it was seen, and say in the log when it was not.

#### Something a kit does about crowd control must not act inside the call that brought it (v0.15, pixo-rewind r3; designed in)
- `ShrugsOff` is asked from inside `TakeHit`, `ApplyTrapped` and `SetSilenced` — the last
  from a realm's loop over its members. A burst dealt there hits and may kill other bodies
  in the middle of someone else's enumeration. The hook only marks the bubble spent; her
  next `_Process` deals the burst.

#### A reduction or an immunity that starts at the press of a wind-up that can be let go for free is free (v0.15, pixo-rewind r3; designed around)
- Shift's plant costs nothing if released within 0.12 s. Anything granted from the press
  (round 2: invincibility) can be had by tapping. It starts when the cooldown does.

#### A crab takes double from above — and "above" is where the hit's source is (v0.15, pixo-rewind r3; seen filming; reference)
- The ultimate's catch reads **40**, not 20, on a crab at her feet: `CrabFoe.IncomingDamageMult`
  doubles a hit whose source lies in a 60° cone over it, and the catch's source is the
  bubble's centre — her chest. Not changed (it is the crab's rule); a probe that expects 20
  uses a foe beside her, or a dummy.

### Open after round 3

- **S6** (a realm's silence taken for the whole stay) is the one I would look at first.
- **The catch's 40 on a crab under her** (the last caveat): say if the catch should ignore
  where it comes from.
- **Her HP bar says nothing while the tape has her** (S1). A ghost segment for the bank
  would be presentation work; not built.
- **A figure's end has no sound.**
- From round 2, still open: the ultimate with a realm open is not probed; a Tab mid-cast
  forfeits her heal; a boss's brain keeps pressing while its body is held; a bubble that
  catches nothing forms silently; Cleopastar's sun, if it travels, needs a `RewindSide`.

### Pictures (round 3) — `Docs/_handoff/pixo-rewind/r3/`, small PNGs

| File | Shows |
|---|---|
| `ult_figures_stand.png` | The bubble has just formed (the real arena, VK, Slaughter): a crab that struck her in three places stands caught in its shell beside her, and its three figures — yellow, pink, green — stand along its ribbon; a second crab caught on the right with its own ribbon. `+27` is her heal; the `40` is the catch on a crab under her (see the caveat) |
| `ult_figure_reached.png` | One figure used up, six moments, enlarged ×2: standing as the shell arrives · the snap, brighter and larger, the first scraps · scraps flying · back to its colour, folding · edge-on and lifting · gone |
| `ult_r3_strip.png` | The whole ultimate, six frames: the cast · the catch, figures standing · the first figure reached · the second · the last, the crab back at the far end of its ribbon · after the release |
| `arrival_r3.png` | Her arrival bubble on the kit check's stage: formed · half-way, thinner · bursting on a 0.5 s stun it took (`9` = the blow's own soaked damage, `20` = the burst; she is not stunned) · bursting at the end of its 3 s (`20` again) |

### Checks (round 3)

All headless under a scratch `HOME` (`user://` is never touched). `dotnet build
Fableland.csproj`: **0 warnings, 0 errors**. (Exactly: the twelve other checks ran on the
build of `cd80e3d`; after it only `BossFightCheck.Rewind.cs` changed — part 1d was added —
and the tree was built again, 0/0, and the boss check run twice on it. Its row is from that
final build.) You asked for
PixolotlAnimCheck, BossFightCheck and VfxCheck; the kit check is where the arrival is probed,
and the base class's hit intake changed (one hook), so the rest of round 2's set ran too.

| Check | Result | Covers |
|---|---|---|
| `PixolotlKitCheck` | OK (75 checks) | her kit: bubbles, the float, Sobrecarga, the arrival's soak and burst, the ultimate on standing dummies |
| `PixolotlAnimCheck` | OK (264 checks) | her twelve clips |
| `BossFightCheck` | OK (490 checks, 13 boss(es)) | thirteen bosses, and `ProbeTheTape` (below) |
| `FeedbackCheck` | OK (246 checks) | every cue row has its feel |
| `VfxCheck` | OK (1750 checks) | every cue row has its picture |
| `AudioCheck` | OK (1206 checks) | every cue row has its sound; the PCM budget |
| `TestingCheck` | OK (90 checks) | Testing and the sandbox run |
| `RunWalkCheck` | OK (2163 checks, 8 worlds) | real runs through eight worlds |
| `FlowCheck` | OK (100 checks) | the run flow |
| `RealmCheck` | OK (44 checks) | realms and their doors |
| `CleopastarCheck` | OK (68 checks) | Cleopastar's kit (her star is on the tape) |
| `PomeCheck` | OK (27 checks) | Pomegraknight's kit (his seed is on the tape) |
| `Zone6Check` | OK (115 checks) | zone 6's foes and shots (five of them on the tape) |

What that run measured:

- the tape: 1.15 s of it wound back in 0.93 s; off the flown paths by at most 0.000 px; her longest step 0.3 m
- the tape: 1.17 s of it wound back in 0.93 s; off the flown paths by at most 0.000 px; her longest step 0.3 m
- the tape: let go after 0.6 s, 0.76 s wound back; she stands 0.00 px off her own path, 2.22 s of tape left behind her
- the tape: 9 more kinds wound back 0.65 s, each on its path and on again as it flew
- the tape: a foe carried off mid-rewind stayed put; carried off herself, her rewind ended 2 tick(s) later
- the ult: 3 s wound back in 2.15 s after a 1.5 s cast and a 0.5 s hold; the foe within 0.000 px of the tape's place on its path
- the tape: 95 things on it; its worst tick 78 µs recording (0 bytes allocated in 100 ticks), 211 µs rewinding (budget: gameplay under 4000 µs a frame)
- audio budget 8.57 MB of PCM with a realm, its music, five protagonists and three foes loaded (budget 9.00 MB) · voices capped at 24 SFX + 4 UI + 4 ambience + 8 stingers

**New and changed probes.** `ProbeTheTape` part 1 now expects her locked, *not* invincible
and her HP held while she rewinds. Part **1c** (`TapeHitsCount`): a blow before the roll, one
in the plant (whole, at once), a 100 blow with a shove and a 2 s stun and then a trap while
the tape has her (banked at 60; her HP stands; she stays on her path; nothing takes hold),
and her arrival at exactly "HP + half of what she had lost before − 60". Part **1d**
(`TapeBankCanEndHer`): 180 banked against 150 HP — alive and rewinding until she lets go,
dead at her arrival, the tape handed back. Part 6: as the bubble forms the trails are laid
and the one figure inside the 3 s stands (an older moment of the same foe never shows); it
is reached as the tape gets to its moment and is gone by the end. `PixolotlKitCheck`'s
arrival stage: a 0.5 s stun, a trap and a silence are each taken (none lands), each bursts
the bubble once with tag `cc` for 20 on the foe it touches, and the next one of each lands;
the blow that carried the stun still costs its soaked damage; left alone the bubble bursts
once at 3 s with tag `end` and the same 20.

**A mutation run** — eight faults put in together, both probes run, the files put back and
rebuilt. Each was caught by name:

| Fault put in | Caught by |
|---|---|
| The tape takes nothing off a blow | "a 100 blow while the tape has her must be banked at 60 … (banked -100 …)" |
| The bank lands before the heal is worked out | "she must arrive at 65 (half of the first back, the second whole), not …" |
| A stun or a trap takes hold while the tape has her | "a trap took hold of her while the tape had her"; "a 2 s stun … must not hold her after it" |
| Her HP is held from the press, plant included | "in the plant before the tape rolls a 10 blow must land whole and at once" |
| The bubble is spent on a crowd control but lets it land | kit check: "the stun landed on her", "the bubble must take a trap", "… a silence" |
| At the end of its time the bubble is simply gone | kit check: "an untouched bubble must burst once at the end of its time, tagged end" |
| Every noted moment stands, however old | "the foe's one figure inside the 3 s must stand (2 on show …)" |
| A figure is never used up | "must be reached as the tape gets there, not at -1.00 s"; "0 were reached and 2 still stand" |

Part 1d was added after that run; it expects her alive before her arrival and dead after it,
which neither "taken at once" nor "never landed" gives.


## Round 2 — the owner's answers (2026-12-02)

Fast-forwarded to the lead's tip (`ebe1ff7`, v0.15.9) and built on it. Three changes, all
Pixolotl's; six unversioned commits: `fa56524` (the tape's partial rewinds, Shift's scope,
the ultimate, the arrival) · `1cc3c60` (the tape probes) · `734fd0b` (cue rows, trails and
paper-cut figures) · `dbc8789` (Pixolotl.gdd v1.6 and the cue docs) · `0286816` (the ult's
take for the capture tool, the pictures) · and the last, this hand-off's (the probes of the
switches' other values, of Shift beside the ultimate, of a Tab mid-cast and of a boss's
phase line; the check table). **This section
supersedes, where they differ, decisions 2, 7, 11 and 22 and every mention of Tiempo Muerto
below.**

### 1. Shift takes her and her side's shots only

The owner: *"It's too overpower if she can also rewind enemies using only shift. Let's refrain
"everything" to "everything related to her"."*

- **THE SWITCH is `PixolotlDef.ShiftScope`** (`Scripts/Data/CharacterTable.cs`, in her row):
  `RewindScope.Own` — her and her own bubbles; **`RewindScope.Side`** (set) — her and every
  *shot* of her side (her bubbles, and what another protagonist fired before the Tab);
  `RewindScope.Field` — everything on the tape, as v0.15.6 did. It is read in one place,
  `Pixolotl.ShiftOrder()` (`Pixolotl.Rewind.cs`). A body's `ShiftScope` property lets a check
  or a debug page try another value on one fighter.
- Foes, bosses, their shots, the world's waves and a loose DD stay in the present and go on
  acting while she winds back; she is invincible meanwhile. Her arrival square (25 and 1 s
  Trapped) therefore catches whoever stands on her route *now*, as it did before v0.15.6.
- Everything else of Shift is as the owner kept it (trail, hold, 3 s, unspawn, outcomes,
  arrival, look).
- **How:** the tape now runs *partial* rewinds. `RewindTimeline.Begin(RewindOrder)` returns a
  `Run`: the things it takes wind back in step on one cursor; everything it did not take
  plays on and keeps being recorded. A thing is in one run at a time. Each hook says whose it
  is (`IRewindable.RewindSide`).

### 2. The ultimate — the owner's design (it replaces Tiempo Muerto, which is removed)

The owner's text is quoted whole in `Docs/Pixolotl.gdd`, "Ultimate". As built
(`PixolotlTimeBubble.cs`, numbers in `PixolotlDef.Ult*`):

| Step | What happens |
|---|---|
| Press (full ring) | A wave to 8 m in 0.15 s — where it will land; a bubble grows from her body to that edge over **1.5 s**. Both follow her: she moves and fights through the cast |
| The bubble forms | Everything inside that is on the tape and **not hers** is caught: a body takes **20** (`ult.catch`) and wears a cyan shell; everything caught is held still **0.5 s**. She gets back **50 %** of the HP she lost over the last 3 s |
| The rewind | Each caught thing is wound back **3 s** along its own path at Shift's pace (2.15 s measured). It cannot move or act. Its HP follows the tape **down only**, and is **held**: damage and healing that land meanwhile are banked |
| The release | Everything goes on from where it stands; each body's bank lands at once (and may end it); the shells burst |

Tiempo Muerto's node (`PixolotlTimeout`) and its probes are gone. Kept from it: the cyan
shell art (`pixo_shell_time.png`, `PixolotlShell`), the shell-pop strip (`pixo_seal_pop.png`,
now on `ult.shell.pop`), the `ult.cast` ring, sound and camera push, her `super` clip, the
`ult.seal` hit's sound and spark (now `ult.catch`), and `ult.resume`'s sound (now
`ult.release`).

**Name proposed: CAMINO DE CEMPASÚCHIL** — the marigold path laid on Día de Muertos so the
dead can find the way back: each caught thing walks its own trail back, marked in cut paper.
Shorter alternatives: EL REGRESO, MARCHA ATRÁS. The class is named `PixolotlTimeBubble`, so
the name is one line in the GDD.

**Her own bubbles count as "herself"** — so do a team-mate's shots and a loose DD. The
switch is `PixolotlDef.UltTakesHerSide` (false). Reason: the banked damage needs her side's
fire to keep flying at what is helpless; winding her own volleys back would unspawn them.
(One bubble's `TakesHerSide` property lets a check or a debug page throw it on a single
cast, as a body's `ShiftScope` does for Shift.)

### 3. The arrival soaks, and bursts on crowd control

The owner: *"on landing, she gain a bubble that reduce 75% to 0% dmg over 3s. If she receive a
CC (crowd control) the bubble explode immediately and deal 20 dmg (just like a normal bubble
do)"*.

- The soak falls in a straight line from 75 % to 0 over 3 s and applies to everything that
  would reach her HP — hits, a hazard's ticks, a burn (`Pixolotl.AbsorbDamage`). The shell
  thins as it weakens.
- **Crowd control = what takes her controls away:** a stun of **0.3 s or more** (the line the
  stun rule already draws between a flinch and a stun), being **Trapped**, being
  **silenced**. Not a hit's ordinary flinch, not a shove or launch, not a slow. The crowd
  control still lands; the bubble bursts on her next frame.
- The burst deals a bubble's 20 to every foe the bubble touches (its own 1.3 m — pixo's pop
  reached 2.5 m). Left alone it is simply gone after 3 s, with no burst (`arrival.end`).

### Decisions for the owner (round 2)

R1. **"Her side" is her and her side's *shots*.** A loose DD is a body of her side and stays
    in the present (the lead's reading). `Own` and `Field` are one word away.
R2. **What Shift does not take is not held.** In v0.15.6 nothing acted during a rewind; now
    foes strike at her through it. She is invincible, so it costs her nothing but it is
    visibly different.
R3. **She moves and fights through the 1.5 s cast** ("always center by her" only matters if
    she can move). The alternative is a rooted channel.
R4. **The 0.5 s stun is the tape holding them still, not a stun timer.** A held body's clocks
    stand, so a stun set at the catch would still be whole — a second 0.5 s — when the rewind
    lets it go. A boss's poise therefore does not shorten it.
R5. **The rewind runs at Shift's pace**: 3 s of tape in about 2.15 s, so a caught thing is
    helpless for about 2.65 s in all.
R6. **"HP only reduces" is a running minimum** over the 3 s walked back: a dip inside the
    window is applied again. The other reading (compare only with the HP of 3 s ago) is one
    line in `WindHpDown`.
R7. **The HP hold starts when the rewind starts**, after the 0.5 s — the catch's own 20 and
    anything in that half second land at once. Hits on held HP still show their numbers and
    raise their cues; only the bar waits. The bank is the net of damage and healing.
R8. **Her heal lands as the bubble forms**, from the tape: half of (her HP 3 s ago − now), or
    since her show-up if that is nearer.
R9. **What is caught is what is on the tape**: bodies, the other side's shots (a shot
    younger than 3 s is unspawned at its launch — the bubble erases a hostile volley), the
    world's waves. Not props that take hits but are not bodies, not another realm, not what
    is invincible, not the dead.
R10. **A boss is caught exactly like a foe.** Three seconds back and 2.65 s helpless is a
     lot against a boss; a share for bosses would be one number.
R11. **A figure appears for every moment a body *used* something**: a cue it raised itself
     named `ba.*`, `s1.*`–`s3.*`, `e.*`, `ult.*`, `shift.*`, `realm.*`, a foe's attack tell,
     or a blow of its own. It appears when the rewind carries the body back past that
     moment and stays to the end. Trails are laid for everything caught, shots included.
     Colours are drawn at random from seven paper colours.
R12. **The whole-view tape wash is Shift's alone.** Under the ultimate only what is in the
     bubble runs back, so washing the whole picture would say something untrue.
R13. **The ultimate cannot be cast while Shift holds her; Shift can be used while the
     ultimate runs** (they take different things; each rewind ends by itself — probed). A
     Tab during the cast leaves the bubble to form where it was and finish without her
     (probed); her own 50 % heal is then **not paid**, the body it was owed to being off the
     field. Paying it to her benched HP instead would be a few lines in `Form()`.
R14. **A shove is not crowd control** (R-arrival): in this game a knockback leaves her
     steering. If shoves counted, the first crab to touch her would burst the bubble and the
     75 % curve would never be seen.
R15. **The arrival's burst reaches what the bubble touches** (1.3 m), "just like a normal
     bubble", and nothing at the end of its 3 s.

### Engine and shared files touched in round 2

- `Scripts/Gameplay/Characters/CharacterController.cs` — `CurrentHP` is now a property over
  `_hpNow` whose setter passes `HeldHp` (4 lines). `Scripts/Foes/BaseFoe.cs` — `_hp` likewise
  (4 lines). Both gates live in the `.Rewind.cs` partials. Nothing else in either file.
- `Scripts/Presentation/Feel/FeelDirector.cs` — one more `AddChild` (`RewindEchoView`).
  `FeelTable.cs` — `IsSkillMoment`, and Pixolotl's ult rows (`ult.catch`, `ult.release`).
- `VfxTable.cs`, `SfxTable.cs` — Pixolotl's own rows only: `ult.seal` → `ult.catch`,
  `ult.resume` → `ult.release`, `ult.pop` (a hit) → `ult.shell.pop` (a cue), a new loop
  `ult.rewind`, `arrival.pop`'s tag `blocked` → `cc`. `VfxCheck.cs`, `AudioCheck.cs` — the
  same names in their lists.
- `Docs/Feedback.gdd` §6.7–6.8, one line each in `Docs/VFX.gdd` and `Docs/Audio.gdd`.
- `Scripts/Protagonists/Pixolotl/Dev/PixolotlKitCheck.cs` — its arrival and ult stages
  rewritten for the new designs (68 checks).
- `Scripts/Bosses/Dev/BossFightCheck.Rewind.cs` — `ProbeTheTape` (the parts are listed
  under "Checks" below). `PixolotlAnimCheck.cs` — a comment's words.
  `Tools/rika/animators/pixolotl.json` — the `super` clip's note no longer names Tiempo
  Muerto (words only; the clip and its keys are untouched).
- New: `PixolotlTimeBubble.cs`, `RewindEchoView.cs`. Removed: `PixolotlTimeout.cs`.
- Not touched: Cleopastar's and PumpKing's kit files; the version trio, `KNOWLEDGE.md`,
  `Migration.md`, `HANDOFF.md`.

### Caveats for KNOWLEDGE.md (v0.15, round 2)

#### A timer set on a body whose ticks are held is still whole when it is let go (v0.15, pixo-rewind r2; designed around)
- **Symptom it would have had:** the ultimate's 0.5 s stun, laid as a hit's stun at the
  catch, would have run *after* the 2.15 s rewind — the tape switches a caught body's
  `_Process` and `_PhysicsProcess` off, so its stun clock never moved.
- **Rule:** when a system holds a body's ticks, anything meant to last "for the hold" is the
  hold itself (here: the run's `Rate` stays 0 for 0.5 s), not a timer on the held body.

#### A rewind that takes a thing must write where it stands, or it holds it a tick back (v0.15, pixo-rewind r2; found by the probe)
- **Symptom:** "through the 0.5 s stun the foe must stand held where it was caught" failed
  by 3 px: the foe snapped back one tick's walk as it was caught.
- **Rule:** `RewindTimeline.Begin` writes one more sample for each thing it takes.
- **Why:** samples are taken at the start of a tick, before anything moves; by the time a
  driver starts a rewind — later in that tick, or in a frame after it — the thing has moved.

#### After a partial rewind, things no longer share a clock: stamp a mark with the thing's own place (v0.15, pixo-rewind r2; designed in)
- **Rule:** her garland's flags and the paper-cut figures are stamped with
  `RewindTimeline.SerialOf(node)` — the thing's place on its own tape — not with a global
  tick. A global tick counted back by a rewind was right only while every rewind took
  everything.

#### A path that lies over itself cannot be checked by "the nearest point along it" (v0.15, pixo-rewind r2; the boss check)
- **Symptom:** the ult probe's foe walks a 4 m pen; "it moved forward along its path" fired
  though it was going back — the nearest segment was a later pass over the same ground.
- **Rule:** check a rewound thing against the place the run's own cursor says
  (`Run.Rewound` → an index into the logged path), not against the nearest point.

#### A probe that walks N ticks and expects a distance holds headless and fails in a window (v0.15, pixo-rewind r2; the kit check, found filming it)
- **Symptom:** `PixolotlKitCheck` passed headless and failed 5 checks with `--shots`: "the
  foe at the edge" was 8.5 m from where the probe *assumed* she would stop.
- **Rule:** set a scene out from where the body actually is (read its position after the
  walk), never from where the walk should have taken it.

#### A private field can become a private property with a gate in one line — but then never by `ref` (v0.15, pixo-rewind r2; reference)
- `private float _hp;` → `private float _hp { get => _hpNow; set => _hpNow = HeldHp(value); }`
  keeps every `_hp -= x` in the file compiling and routes each write through one place. That
  is the whole of the HP hold in `BaseFoe` and `CharacterController`.

Re-met, already in KNOWLEDGE: a constant named `Owner` hides `Node.Owner` (CS0108, v0.10.1 —
the 0-warnings rule caught it); a press made while flinching is lost (v0.12.11 — the probe's
60-damage blow stunned her 0.3 s and ate the ult press; its blows now lay no stun).

### Open after round 2

- **The name** is the owner's to confirm.
- **Not probed:** the ultimate with a realm open. A caught body that a realm carries off
  is handled by the same lines of `RewindTimeline.Step` that the Shift probe exercises with
  the whole field ("a foe carried off mid-rewind stayed put"), but no probe opens a realm
  under her bubble. Everything else on the earlier list is now probed: both other values of
  Shift's switch, the ultimate's switch thrown, Shift beside the ultimate, a Tab mid-cast, a
  boss's phase line under the wind-down.
- **A Tab mid-cast forfeits her heal** (R13) — say if it should be banked for her instead.
- **A boss's brain keeps pressing its pad** while its body is held; one tap may fire as it is
  let go.
- **If the bubble catches nothing its forming is silent** (the catch's sound is each hit's).
- **Filmed with one foe caught**: the arena's second crab stayed outside 8 m in both takes.
- **Cleopastar's sun** may start to travel (her Shift will fire it): it then needs a
  `CleoSun.Rewind.cs` or a word that it stays off the tape — cleo's call.

### Pictures (round 2) — `Docs/_handoff/pixo-rewind/r2/`, small PNGs

| File | Shows |
|---|---|
| `ult_strip.png` | The ultimate in the real arena (VK, Slaughter), six frames: the wave and the small bubble · the bubble grown · it forms: a crab caught in its cyan shell, the 20 and her +9 heal · the crab wound back along its ribbon · its paper-cut figure where it struck her, her bubbles flying in · further back |
| `ult_1_cast.png` | The press: the wave's ring at 8 m, the bubble starting round her |
| `ult_2_caught.png` | The bubble formed: the caught crab in its shell, the catch's 20, her heal |
| `ult_3_rewind_figures.png` | Mid-rewind: the ribbon of its trail, the crab's shape in flat lime paper with its shadow, the reel-toothed rim |
| `ult_4_released.png` | After the release |
| `ult_dummies.png` | The same four moments on the kit check's stage: two foes inside (one at the very edge), one 11 m off left alone; +30 is her heal |
| `arrival.png` | Her Tab arrival: the bubble as it forms · half-way, thinner · bursting on a 0.5 s stun (9 = what the soaked blow cost her, 20 = the burst) |
| `shift_her_side.png` | Shift as the owner asked: Pomegraknight's seeds and her own volley wound back with her (the washed frames) while the crabs below go on; the seeds stop at her show-up and fly again |

Round 1's pictures (`rewind_run.gif`, `rewind_run_strip.jpg`) show foes walking back with
her: that is `ShiftScope.Field` now, not the game.

### Checks (round 2)

All headless under a scratch `HOME` (`user://` is never touched), on this branch's final
tree — the one this hand-off's commit holds. `dotnet build Fableland.csproj`: **0 warnings,
0 errors**. (Exactly: all thirteen ran on one build; after it only comments changed, in
`BossFightCheck.Rewind.cs`, `PixolotlKitCheck.cs` and `PixolotlAnimCheck.cs`; the tree was
built again, 0/0, and those three checks run again. Their rows are from that last run.)

| Check | Result | Covers |
|---|---|---|
| `PixolotlKitCheck` | OK (68 checks) | her kit: bubbles, the float, Sobrecarga, the arrival's soak and burst, the ultimate on standing dummies |
| `PixolotlAnimCheck` | OK (247 checks) | her twelve clips |
| `BossFightCheck` | OK (472 checks, 13 boss(es)) | thirteen bosses, and `ProbeTheTape` (below) |
| `FeedbackCheck` | OK (246 checks) | every cue row has its feel |
| `VfxCheck` | OK (1739 checks) | every cue row has its picture |
| `AudioCheck` | OK (1206 checks) | every cue row has its sound; the PCM budget |
| `TestingCheck` | OK (90 checks) | Testing and the sandbox run |
| `RunWalkCheck` | OK (2163 checks, 8 worlds) | real runs through eight worlds |
| `FlowCheck` | OK (100 checks) | the run flow |
| `RealmCheck` | OK (44 checks) | realms and their doors |
| `CleopastarCheck` | OK (64 checks) | Cleopastar's kit (her star is on the tape) |
| `PomeCheck` | OK (27 checks) | Pomegraknight's kit (his seed is on the tape) |
| `Zone6Check` | OK (115 checks) | zone 6's foes and shots (five of them on the tape) |

What that run measured (the tape's lines move a little from run to run: Shift reads real
frame time, and a headless run's frames are not even):

- the tape: 1.12 s of it wound back in 0.87 s; off the flown paths by at most 0.000 px; her longest step 0.3 m
- the tape: 1.11 s of it wound back in 0.87 s; off the flown paths by at most 0.000 px; her longest step 0.3 m
- the tape: let go after 0.6 s, 0.70 s wound back; she stands 0.00 px off her own path, 2.27 s of tape left behind her
- the tape: 9 more kinds wound back 0.65 s, each on its path and on again as it flew
- the tape: a foe carried off mid-rewind stayed put; carried off herself, her rewind ended 2 tick(s) later
- the ult: 3 s wound back in 2.15 s after a 1.5 s cast and a 0.5 s hold; the foe within 0.000 px of the tape's place on its path
- the tape: 95 things on it; its worst tick 48 µs recording (0 bytes allocated in 100 ticks), 85 µs rewinding (budget: gameplay under 4000 µs a frame)
- audio budget 8.57 MB of PCM with a realm, its music, five protagonists and three foes loaded (budget 9.00 MB) · voices capped at 24 SFX + 4 UI + 4 ambience + 8 stingers

**`ProbeTheTape`** (`Scripts/Bosses/Dev/BossFightCheck.Rewind.cs`), part by part:

| Part | Proves |
|---|---|
| 1 `TapeAroundHerShowUp`, twice | Shift as the game plays it (her side): she, her volley and a team-mate's seed wound back on the paths they flew, never past her show-up; a seed, a head and a star thrown after it unspawned without a blast; **the other side's coin not held, falling on**. Then with the switch at `Field`: the coin held and wound back too |
| 1b `TapeOwnThingsOnly` | The switch at `Own`: her bubbles wound back, a team-mate's seed flying on |
| 2–3 `TapeLetGoAndTapeEnd` | Let go early (as the game plays it: a foe is not held); held to the tape's end |
| 4 `TapeOfEveryKind` | Every other hook — nine more kinds — with the whole field wound |
| 5 `TapeYieldsToARealm` | A realm's transfer wins over a rewind |
| 6 `TapeUlt` | The ultimate on things that move: a penned crab walked back 3 s along its own path; a sleeping boss's heal taken back, its wound not given back, a heal during the rewind banked; the other side's coin wound to its launch and unspawned; her bubbles, a team-mate's seed, a foe 25 m off and she left alone; trails laid, and a paper-cut figure where the crab "used a skill"; **her Shift held beside it, and outliving it** |
| 6b `TapeUltSwitchAndTab` | The ultimate's switch thrown on one bubble (a team-mate's seed caught and unspawned; she never); a boss's phase line stops the wind-down at the line; a Tab 0.5 s into the cast — the bubble forms where it was, takes its 20, winds back and ends without her |
| 7 `TapeCost` | T40's full field (64 shots, 12 foes): the worst tick against the gameplay budget, and no allocation while recording |

**A mutation run** — eight faults put in together, both probes run, the files put back and
rebuilt. Each was caught by name:

| Fault put in | Caught by |
|---|---|
| Shift takes everything though the switch says her side | "her Shift held the other side's coin", "her Shift held a foe — foes stay in the present" |
| `Own` takes every shot on the field | "(her own things): a team-mate's seed must fly on … (held True; it went forward in 0 of 27 ticks)" |
| Shift refuses to start beside another rewind | "her Shift, held while her ultimate winds its catch back, must run beside it" |
| A fighter's HP is not wound down | "the boss stood at 360, was healed 80 … it must end at 390 …, not 450" |
| The HP hold banks nothing on a foe | kit check: "a 50 blow on held HP dealt 50, moved the HP by 50 and banked 0" |
| The bubble's switch read backwards | "a team-mate's seed inside the bubble was caught — what is hers plays on"; "with the switch thrown … (seed False)" |
| The growing bubble follows her without asking whether she is still there | "she left mid-cast: the bubble must form where it was (Casting …)" |
| Any hit's flinch counts as crowd control | kit check: "an ordinary hit burst the bubble", "a shove burst the bubble — a shove is not crowd control" |

The phase-line probe was added after that run. It expects one exact value — the line — which
neither "no wind-down" (10 higher) nor "no floor" (50 lower) gives.


## Second turn — the merge, and the tape fitted to the kits' final code

**The merge** (a normal merge, no rebase). Four files conflicted:
- `Pixolotl.cs` — `ResetDebugCombatState`: both kept (`StopTape();` then pixo's
  `StopOverchargeLoop(); EndArrival();`). Everything else of pixo's and mine merged by itself;
  pixo has `OnSwitchedIn`, I have `_EnterTree` (in `Pixolotl.Rewind.cs`).
- `PixolotlBubble.cs` — the class comment only (both kept).
- `VfxCheck.cs` — `NamedCues`: pixo's block, then mine.
- `Docs/Pixolotl.gdd` — now **v1.5**: pixo's v1.4 entry and sections kept whole; mine is the
  v1.5 entry. Visual Design, the summary table, the bubble system note and the landing
  effect are one text again (no ghosts, no frames left outside the decisions log).
`CharacterTable`, `GameManager`, `SfxTable`, `VfxTable`, `AudioCheck`, `Feedback.gdd`,
`BossFightCheck.cs` (with the integrator's two probe fixes) and `PixolotlAnimCheck.cs` merged
without conflict; everyone's rows are there. `Scenes/Pixolotl.tscn` and the animator JSON are
pixo's — I never touched her clips.

**What each new or remade thing is to the tape** (decisions 15–22 below are the same list,
with reasons):

| Thing | On the tape? | What I did |
|---|---|---|
| `PumpKingHead` (bursts on contact, no roll) | Yes, a shot | Refit: velocity and age only. Wound past its throw it is resolved quietly — `ExplodedBy == "rewind"`, his callback runs once (the reload starts), no blast |
| `CleoStar` (remade) | Yes, a shot | Rewritten: its leg (flight / hover / fall / glide), heading, distance, clocks, the terrain waiver. Wound past its launch it leaves through `Absorb()` — no burst, her attack interval let go. A sun's hold on it is not on the tape |
| `CleoSun` (the Eye of Ra), `CleoLaser` | No | They stay where they were put and run on |
| `CleoBlackhole`, `CleoDuatMirror`, `CleoWhiteHole` | No | A realm's door and its picture. Riders' tapes are cut at the gap |
| `PomeSeed` | Yes, a shot | Its sprite now turns with the tape (`Turn()`); `_cueAction` is set once and needs nothing |
| `PomeFirePatch` | No | Burning ground lies where it fell |
| `PixolotlBubble` | Yes, a shot | No change: an unspawn is quiet (pixo's `Deactivate()` pops only a bubble that lived out its life); the tape's own `rewind.unspawn` mark shows it |
| `PixolotlShell` | — | Drawn only, a child of the body it wraps: it goes where the body goes |
| `PixolotlTimeout` (the proposed ult) | No | It stays where she called it and its clock runs on; a sealed foe is a body on the tape like any other |

**One new rule, found reading cleo's caution** (a Duat rider must not be wound across the
realm's gap): the cut at a realm transfer held while recording, but *during* a rewind the
tape re-placed every body each tick — a body a realm took in or let out mid-rewind would have
been dragged straight back, a member of the realm standing outside it. The tape now remembers
where it last put each thing; one found more than 300 m from there was carried off, is left
where it is and waits for the rewind to end. If it is Pixolotl, her rewind ends on the spot.
Also: what ends while the tape holds it (a star a sun absorbs, a bubble that meets ground)
is not moved or revived.

**Probed now** (`ProbeTheTape`, the boss check): a head and a star thrown after her show-up
are unspawned without a blast (the head's callback once, the star's `Removed` once, no
`ba.explode` / `ba.star.burst` cue); a star wound back out of its hover into its flight and a
head in flight are on their paths through a rewind and on again exactly as they flew; a crab
teleported 400 m while the tape held it stays there and thinks again afterwards; Pixolotl
teleported 400 m mid-rewind — her rewind ends two ticks later and she stays.

## What landed

- **The field's tape** — `Scripts/Gameplay/Combat/Rewind/RewindTimeline.cs` + `IRewindable.cs`.
  One node per fight records, every physics tick, where each thing that moves is and a few
  numbers it adds about its own motion; a driver winds it back and everything travels back
  along its own path, in step.
- **Pixolotl's Shift** drives it (`Pixolotl.Rewind.cs`): held, continuous, never past her
  show-up; let go where the fight should go on from. Her eight frames and their ghosts are
  gone; her passive is now a papel picado **garland** drawn from the tape
  (`PapelPicadoTrail.cs`, replaces `PapelPicadoGhost.cs`).
- **Everything that moves is on it**, each through a partial file beside its kit: fighters and
  bosses (`CharacterController.Rewind.cs`), foes (`BaseFoe.Rewind.cs`), `PomeSeed`,
  `PixolotlBubble`, `CleoStar`, `PumpKingHead`, `PrisonPumpkin`, `PangdaBottle`,
  `PoopProjectile`, the zone-6 shots (`ObolCoin`, `Vajra`, `WrathFireWave`, `MaraNoose`,
  `ChainHook` — `Zone6Shots.Rewind.cs`), the two waves (`TsunamiHazard`, `StyxTideHazard` —
  `MovingHazards.Rewind.cs`) and a loose DD (`DdCreature.Rewind.cs`).
- **Look and sound**: cues `shift.catch`, loop `shift.rewind`, `shift.arrive` (owner
  `pixolotl`) and loop `rewind`, `rewind.unspawn` (owner `world`); three VFX rows, two SFX
  rows, and `RewindTapeView` — a tape treatment of the world's picture, under the HUD.
- **Proof**: `ProbeTheTape` in the boss check (`BossFightCheck.Rewind.cs`), and a dev tool
  that films a rewind in a real fight (`Scenes/Dev/RewindCapture.tscn`).
- **`Docs/Pixolotl.gdd` v1.4**: Passive, Shift, the bubble rules that mention Shift, the
  summary tables, design notes, implementation notes and a decisions-log entry rewritten.

## Design note

A tape, not frames. The timeline keeps one sample per tick per thing (position, rotation and
a 28-byte state the thing fills itself) in a 3 s ring. While Shift is held the timeline stops
recording, switches every recorded thing's `_Process` / `_PhysicsProcess` off (and an Area's
monitoring), and each tick places everything at the interpolated sample its cursor has
reached; the cursor moves at the driver's rate (0.4× rising to 1.5×). When Shift is let go —
or Pixolotl's own stretch of tape runs out — every thing takes the state of the sample it
stands on (`RestoreRewind`), the wound part of the tape is dropped, and the fight plays on.

Kits do not know the tape exists: support is a `*.Rewind.cs` partial that adds `IRewindable`
(what kind of thing, whether it is live, capture / restore of its own few numbers, how it is
unspawned). The timeline finds things by watching nodes enter the tree. Pixolotl's show-up
needs no explicit mark: a Tab switch makes a new body, and a body's first sample is its
beginning — so I did not override `OnSwitchedIn()` (pixo's landing effect can have it to
itself; no merge collision).

## Decisions for the owner (each is mine; say which to change)

1. **A whole trail, not chosen timepoints.** One sample every physics tick. It is exact at
   every bounce, landing and blink, and it is cheap: 44 bytes a sample, under 8 KB a thing,
   about 0.6 MB with a full field; rings are pooled. Measured with 64 shots, 12 foes and a
   fighter: 35 µs a tick recording, 125 µs rewinding, 0 bytes allocated (T40's budget for
   gameplay is 4000 µs a frame). Sparse keys would save two thirds of the memory and cut the
   corner wherever something kinks between two keys. Between ticks the tape interpolates, so
   any speed is smooth.
2. **"Everything" is everything that moves** — her, foes, bosses, every projectile of both
   sides, the two waves, a loose DD. Foes are included because a rewind in which foes kept
   acting forward does not look or play like a tape (a gull would drop a fresh poop downward
   while older ones rise), and going back to how the field stood is what un-corners her.
3. **Outcomes are not undone**: damage dealt and taken, hit registries, deaths, statuses,
   cooldowns, ammo, ult charge, mission progress, realms, the map. A rewind that gave foes
   their HP back would be a skill that deletes its own side's work, and undoing kills would
   reach into missions, drops and the run. Her own heal stays as it was (below).
4. **A projectile wound back past its launch is unspawned, and nothing is refunded** (no
   ammo, no cooldown; PumpKing's head returns to him). Erasing a hostile volley fired inside
   the window is the skill's defence; losing her own volleys fired inside it is its price.
   *The other reading of your words* — "go back … until the timepoint when they are created"
   — is that a shot stops at its muzzle and flies again when the tape stops. That is one line
   per kit (`RewindKind.Body` instead of `Shot`); it would make the rewind a pure replay of
   her own bubbles and remove the erase.
5. **The tape is 3 seconds.** At her 7 m/s that is the 21 m route her eight frames spanned.
   One number: `CharacterTable.Pixolotl.TapeSeconds`.
6. **The hold**: a 0.12 s catch that cancels for free (was 0.375 s before the first jump),
   then the tape rolls at 0.4× and reaches 1.5× in 0.4 s. A full 3 s takes about 2.2 s of
   holding — close to the old 2.4 s of invincibility. The cooldown (15 s) starts when the
   tape starts to roll. All in `PixolotlDef` (`ShiftCatchSeconds`, `ShiftRateStart`,
   `ShiftRateMax`, `ShiftRampSeconds`, `ShiftMinTapeSeconds`).
7. **Her arrival is kept**: half the HP she lost since the point she arrives at, 25 damage
   and 1 s Trapped in the 3 m × 3 m square, 0.25 s of recovery. Since foes are wound back
   with her, the square now catches what was beside her *then*; it is a safety net, no longer
   the main event. If you want the rewind to stay an attack, the square could grow or the
   trap could apply to everything the tape touched.
8. **The tape records in world time**, one clock for everyone. Her E does not lengthen it; it
   lets her cover more ground inside the same 3 s. Flags are still hung every 0.3 s of her
   own time, so E's "10 frames" end condition is unchanged (10 flags).
9. **The waves are pushed back, not removed.** A tsunami or the Styx tide wound back to where
   it rose waits there and comes again. I did not want one Shift to delete a mission's or
   the final boss's wave.
10. **A realm's edge cuts a tape.** A body carried into or out of the Black Prison (or cleo's
    blackhole) is not dragged back across the gap: its tape restarts where it arrived. The
    rule is a jump of more than 300 m in one tick (realms are 1250 m apart).
11. **Nothing acts during a rewind**, and what comes to the field during one waits until it
    is over. Hazards on the ground and the map's moving pieces do keep running.
12. **The ghosts became a garland**: a marigold string along her real path (jumps included)
    with a cut-paper flag every 0.3 s in marigold, her pink, deep marigold and her cyan. It
    is reeled in as she rewinds. The flag is drawn in code — `NOTE(art)` in
    `PapelPicadoTrail.BuildFlag`. The garland is her body's: it leaves with her on a Tab.
13. **The rewind's look** is a treatment of the world's picture, not of bodies: lines slip a
    little, colours fringe, the picture pales toward old paper, a soft band rolls down. The
    HUD is untouched. Nothing flashes (Feedback.gdd §5.4) and the moving parts follow the
    Flash comfort setting. **Sound**: a chatter of rising chirps over the reel's air (loop),
    and a thump with the octave on arrival. No sound of its own for the catch (audio memory).
14. **The arena starts the tape only for a party that has her** (`CharacterTable.WindsTheTape`),
    from the fight's first tick; a party without her records nothing.

15. **Only what travels is on the tape** (the second turn's rule for the new nodes). A thing
    that stays where it was put has no path to go back along: Cleopastar's sun and laser,
    burning ground, the Black Prison, Pixolotl's own time-out. They are passed by and run on
    — a sun still takes a star the tape carries into it, and still flares. The alternative
    (hold them still during a rewind, so that nothing at all happens) is one small hook each;
    I kept the rule that needs no list of exceptions.
16. **A realm's door is the stage, even though it drifts.** Cleopastar's blackhole moves, but
    it is the Duat's door and its realm's anchor; winding it back would move a realm under
    its riders. Realms were already off the tape (decision 10).
17. **A realm's transfer wins over the tape, during a rewind too** — and it ends her rewind
    if she is the one carried. The other way round would leave a realm's member standing
    outside its realm.
18. **PumpKing's head, wound past its throw, is resolved, not refunded**: his reload starts
    as after any head, nothing is hit, and `ExplodedBy` reads `"rewind"`.
19. **Cleopastar's star, wound past its launch, goes as an absorbed star goes**: no burst,
    and her attack interval is let go so she can throw again. A sun's hold on a star is the
    sun's to decide again each tick, so it is not on the tape.
20. **An unspawned bubble does not pop**: it was never fired, so pixo's `ba.bubble.pop` would
    be the wrong word; it gets the tape's own small `rewind.unspawn` mark.
21. **Fire patches stay.** A burning seed that landed is gone from the tape, and the ground
    it lit burns on through a rewind.
22. **A foe sealed by the proposed ult is still on the tape** (see below, open).

## Not done, or weaker than it sounds

- **Probed**: Pome seeds, the Ferryman's coin (the other side), her bubbles, a crab, herself;
  and, each on its path through a rewind and on again as it flew: Cleopastar's star,
  PumpKing's head, Sifu Pangda's bottle, a prison pumpkin, the Asura's fire wave, Māra's noose
  and chain hook, a seagull's poop, the tsunami; and the realm rule, with a 400 m teleport
  standing in for a realm. **Compiled, not probed**: the vajra (it needs its thrower), the
  Styx tide, DD. **Not probed with the real thing**: a rewind across an open Black Prison or
  Duat Gate — the rule is proven on the tape's side, not in a fight with a realm open.
- **A sealed foe and Shift** (the proposed ult): Shift carries a foe in a time-out seal back
  along its path like any other body. Whether "out of time" should mean "not on the tape" is
  a question for the ult's own discussion; one line in `BaseFoe.Rewind.cs` if so.
- **A boss's kit state is not on the tape** — only its place, velocity and facing. A boss in
  the middle of a skill goes on with that skill from the older place.
- **Bodies do not play their clips backwards** while they travel back; Pixolotl plays her
  `rewind` clip, everyone else keeps the clip they had.
- **No "not yet" feedback** when Shift is pressed with under 0.25 s of tape.

## Checks (all headless, scratch `HOME`, on the merged branch's final code)

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |
| `BossFightCheck` (with `ProbeTheTape`) | OK — 386 checks (334 before the tape's probes; 365 at the end of the first turn) |
| `TestingCheck` | OK — 90 checks |
| `RunWalkCheck` | OK — 2163 checks, 8 worlds |
| `FlowCheck` | OK — 100 checks |
| `FeedbackCheck` | OK — 246 checks |
| `VfxCheck` | OK — 1726 checks |
| `AudioCheck` | OK — 1206 checks; **8.57 MB of 9.00 MB** (it was 8.53 before my two rows); the five protagonists 4.04 of 4.5 MB (pomegraknight 892, cleopastar 1009, pixolotl 802, pumpking 761, sifu_pangda 575 KB) |
| `PixolotlAnimCheck` | OK — 247 checks |
| `PixolotlKitCheck` | OK — 49 checks (run again after I renamed the class its picture helper hides) |
| `PomeCheck` | OK — 27 checks |
| `CleopastarCheck` | OK — 43 checks |
| `RealmCheck` | OK — 42 checks |
| `Zone6Check` | OK — 115 checks (not asked for; it fights the zone-6 bosses whose shots are on the tape) |

`ProbeTheTape` measures (the `boss  the tape:` lines, merged branch): 1.12 s of tape wound
back in 0.87 s; every rewinding thing within 0.000 px of the path it flew; a shot older than
her show-up is within 0.01 px of where it stood at that moment and then flies on within
0.01 px of its first flight for 20 ticks; a seed, a head and a star fired after are
unspawned — the seed within 1 m of its birth, the head and the star without a blast; she
stops within 1 px of her show-up; let go after 0.6 s she stands on her own path 0.77 s back
with 2.20 s of tape left; on the field 4 s she goes back exactly 3 s; a crab is walked back
along its path and keeps its 100 HP wound; nine more kinds (the star, the head, the bottle, a
prison pumpkin, the fire wave, the noose, the chain hook, the poop, the tsunami) wound back
0.63 s, each within 0.75 px of its path, on its own sample when Shift is let go, and within
0.01 px of its first flight for the 15 ticks after — the star out of its hover and back into
its flight; a foe carried 400 m off mid-rewind stayed put, and carried off herself her rewind
ended 2 ticks later; 95 things on the tape cost 26–41 µs a tick recording and 125–154 µs
rewinding, 0 bytes.

**Mutation runs** (rules broken on purpose, then restored; the boss check failed by name
each time):
- First turn — a seed's velocity left out of `RestoreRewind`, and the unspawn switched off:
  "a seed fired after her show-up must be unspawned", "6 of her bubbles outlived a rewind
  past their volley", "a shot strayed 920 px from the path it flew the first time".
- Second turn — a head that blasts when unspawned, a star whose leg is not restored, and the
  realm rule switched off: "a head wound back past its throw must be resolved once, quietly",
  "1 blast(s) were raised by shots the rewind unspawned", "the star must be in its flight
  again", "Cleopastar's star strayed 89.9 px from its first flight", "a foe carried 400 m off
  … was dragged 400.0 m back", "carried off while she rewinds, her rewind must end" (8 lines).

In the real arena, merged build (the capture tool's log): run take — `the tape runs back;
2.33 s of it behind her` → `the tape stopped after 2.31 s` in 102 ticks, Shift still held:
her show-up ended it. Seeds take — `0.80 s of it behind her` → `stopped after 0.79 s`.

## Shared files I touched (my rows only)

- `Scripts/Presentation/Vfx/VfxTable.cs` — a block of three rows of its own, `// ── the field's
  tape`, placed just before `// ── flow (§6.4)` (not at pixo's insert point after PumpKing).
- `Scripts/Presentation/Audio/SfxTable.cs` — `TheTape();` after `WorldAndHazards();` in the
  static ctor, and the method `TheTape()` just before `FlowAndUi()`.
- `Scripts/Data/CharacterTable.cs` — inside `PixolotlDef` and the `Pixolotl` row: removed
  `FrameCapacity`, `GhostFadeSeconds`, `GhostForceFadeSeconds`, `ShiftFirstIntervals`,
  `ShiftSlowJumps`, `ShiftLaterIntervals`; added `TapeSeconds`, `ShiftCatchSeconds`,
  `ShiftMinTapeSeconds`, `ShiftRateStart`, `ShiftRateMax`, `ShiftRampSeconds`,
  `ShiftHealShare`, `ShiftArrivalHalfM`; and `WindsTheTape(id)` just above the row.
- `Scripts/Presentation/Dev/VfxCheck.cs` — three `NamedCues` tuples after the hazard `tick` one.
- `Scripts/Presentation/Audio/Dev/AudioCheck.cs` — two words after the hazard `tick` words.
- `Scripts/Bosses/Dev/BossFightCheck.cs` — one line, `await ProbeTheTape();` after
  `ProbeSwimmingTakesSides()`; the probes are in the new `BossFightCheck.Rewind.cs`.
- `Scripts/Protagonists/Pixolotl/Dev/PixolotlAnimCheck.cs` — one type name
  (`PapelPicadoGhost` → `PapelPicadoTrail`).
- `Scripts/Protagonists/Pixolotl/Dev/PixolotlKitCheck.cs` (pixo's, second turn) — the same
  name, in the helper that keeps her route art out of its pictures (it matched the old class
  by name, so it would have stopped hiding it without failing).
- `Docs/Pixolotl.gdd` — v1.5; one item added to pixo's ultimate proposal (how it meets Shift).
- `FeelTable.cs` — not touched.

**Engine code** (minimal):
- `Scripts/Orchestration/Arena/GameManager.cs` — `ConfigureBattleParty`: eight lines that
  ensure the tape when the party has a fighter who winds it.
- `Scripts/Presentation/Feel/FeelDirector.cs` — `_Ready`: one line adds `RewindTapeView`.
- `CharacterController.cs`, `BaseFoe.cs` — not edited; each gained a `.Rewind.cs` partial.

**Pixolotl's own files**: `Pixolotl.cs` — only Shift and the trail (the frame class and
lists, the Shift case of `_Process`, `HandleSkill1`, `StopTape()` in
`ResetDebugCombatState` and `_ExitTree`, the frame dots in `DrawDebug`; `StoreFrame`,
`RewindOneFrame`, `ResolveShift`, `CancelShift`, `ApplyArrivalEffect`,
`RewindOwnedBubbles`, `ResolveSafeFramePosition`, the ghost pool moved out or removed).
`PixolotlBubble.cs` — `Rewind(float)` removed and the class comment; nothing else.

## Caveats for KNOWLEDGE.md (v0.15)

### Saving a frame takes longer than a frame: film with `--fixed-fps 60`, and press buttons at the start of a tick (v0.15, pixo-rewind, capture tooling)
- **Symptom:** a tool that saved a PNG every second tick filmed a 1.5× rewind as a 5× one
  (2.88 s of tape in 32 counted ticks), seeds "landed" in a third of their flight, and one
  Tab in three was never seen.
- **Rule:** run a filming tool with `--fixed-fps 60` (before the scene path), so each frame is
  exactly one physics tick whatever the save costs. And press a button only right after
  `await ToSignal(tree, PhysicsFrame)`, never right after awaiting `FramePostDraw`.
- **Why:** a 50 ms save makes the engine run up to eight physics ticks in the next frame, so
  a tool that counts awaited ticks undercounts the game's. And a press made in the draw
  phase is stamped with a process frame that is already over: `IsActionJustPressed` is false
  in every `_Process` that follows.

### A system that switches other nodes' processing off must hand them back on every way out (v0.15, pixo-rewind, designed in)
- **Rule:** the timeline restores `_Process` / `_PhysicsProcess` / monitoring at `End()`,
  when a held node leaves the tree, when it unspawns a node, when the timeline itself leaves
  the tree, and by itself as soon as the driver's body is gone. The driver also ends it from
  `_ExitTree` and `ResetDebugCombatState`. It saves each node's flags as they were — the
  arena already switches a retired body's processing off.
- **Why:** nothing else would. A fight whose driver was freed mid-rewind would stay frozen.

### A projectile that is switched off and on again re-reports what it overlaps (v0.15, pixo-rewind, designed in)
- **Rule:** turning an Area's `Monitoring` back on raises `body_entered` again for every body
  inside it. A shot with a hit registry (a bubble, the vajra, a fire wave) ignores the
  repeat; a first-contact shot (a seed, a coin) placed inside a body resolves at once.
  Things wound back together are put back where none overlapped; only something that was
  not on the tape (a moving deck) can be in the way.

### `node_added` comes before `_Ready` and before the spawner places the node (v0.15, pixo-rewind, designed in)
- **Rule:** take a node's first sample on the next physics tick, never inside `NodeAdded`: at
  that moment a fighter is still at its scene's origin and a seed has no velocity.
  `ReplacePlayerNode` and every `Spawn` in the checks add first and place after.

### A probe that puts a body back "exactly" must not have spawned it inside the floor (v0.15, pixo-rewind, the boss check)
- **Symptom:** "she stopped 0.3 m from where she showed up" — the stage's usual spawn height
  suits Pomegraknight's shape and left Pixolotl a few pixels in the floor; her arrival moves
  her to the nearest free spot (0.25 m steps), as designed.
- **Rule:** the probe spawns her in open air (`PadPixolotl`), as after a Tab in a jump.

### A kit's extra file is a partial named `Kit.Something.cs` (v0.15, pixo-rewind, reference)
- Godot maps a script to the file whose name is the class's; a second partial file named
  `PomeSeed.Rewind.cs` is ignored for that and can add an interface and members, private
  fields included. Implement interface properties as public members (they show up as
  read-only script properties, harmlessly).

### Whatever places bodies every tick must yield to whoever else carries them (v0.15, pixo-rewind, the second turn; found reading cleo's hand-off, before it ran)
- **Symptom it would have had:** a foe the Black Prison or the Duat Gate took in while the
  tape held it would have been put back on the battlefield on the next tick — a member of a
  realm standing outside it, silenced by a prison it is not in.
- **Rule:** the tape remembers where it last put each thing (`Track.Placed`). One it finds
  more than a realm's gap (300 m) from there was carried off by someone else: it is left
  where it is, its tape is cut, and it waits for the rewind to end. If it is the driver, the
  rewind ends. The same cut already applied while recording.
- **Why:** a rewind writes positions for seconds on end; a realm writes one, once. Whoever
  writes every tick silently wins unless it looks first.

### A probe that states its premise fails by name when another kit changes the world under it (v0.15, pixo-rewind, the merge)
- **Symptom:** after merging pixo, the boss check said "the probe's blow took 0 HP (its
  premise)". The probe marks her show-up with `NotifySwitchedIn()`, and since v0.15.4 a Tab
  arrival wraps her in a bubble that swallows the first hit.
- **Rule:** every probe says what it needs as an `Expect` of its own (KNOWLEDGE v0.12.24);
  the fix was to land two blows — the first is the bubble's.
- **Why:** without that line the heal check would have passed on 0 HP lost and proved nothing.

## For HANDOFF / Migration (one paragraph; as of v0.16)

**v0.16:** every balance number of her kit is in `Data/Balance/Protagonists/Pixolotl.json`
(`PixolotlNumbers`; sections `body`, `magazine`, `passive`, `ba`, `skill1`, `skill2`, `ult`,
`arrival`, `shots`, `statuses`), read through her instance; `PixolotlDef` and
`CharacterTable.Pixolotl` are gone, and where the paragraph below names a field of
`PixolotlDef` the key is the same word in its section (`PixolotlDef.ShiftScope` is
`skill1.shiftScope`).

`RewindTimeline` (Scripts/Gameplay/Combat/Rewind) tapes everything that travels in a fight
whose party has Pixolotl — fighters, foes, bosses, every projectile of both sides, with
bodies' HP — and winds *part* of it back as a `Run` while the rest plays on. **Shift** winds
her and her side's shots (`PixolotlDef.ShiftScope`: Own / Side / Field), in continuous
motion, never past her show-up; a shot wound past its launch is unspawned. She is not
invincible meanwhile: while the tape rolls a blow takes 40 % less and is banked to her
arrival, and no shove, stun or trap takes hold (`CharacterController.ShrugsOff`, the one
hook a kit answers crowd control with). **Her ultimate**
(`PixolotlTimeBubble`; name proposed: Camino de Cempasúchil) grows a bubble to 8 m in 1.5 s
and winds what it catches — everything not hers — back 3 s, with its HP held (`IHpHold`:
damage and healing banked until the end) and wound down only. Outcomes are never undone;
what stays where it was put (a sun, a laser, burning ground, a realm and its door) is not on
the tape; a realm's transfer always wins over it. What it winds back is shown by
`RewindEchoView`: trails and paper-cut figures that all stand as the bubble forms, each
figure used up with an effect when its body is wound back to it. **Her Tab arrival** is a
bubble that soaks 75 % of a blow falling to 0 over 3 s, takes the first crowd control (a
stun of 0.3 s or more, a trap, a silence — it does not land) and bursts for 20, and bursts
the same way at the end of its 3 s. A new projectile joins the tape with a `*.Rewind.cs` beside its
kit, which now also says whose it is (`RewindSide`). `RewindCapture.tscn` films it
(`--fixed-fps 60`; takes `run`, `seeds`, `ult`). `40-QA.md` §2 could name `ProbeTheTape`
under the boss check and the kit check's arrival and ult stages.

**Round 3, for the same files:** `HANDOFF.md` and `Migration.md` (wherever round 2 was
written up) still say her Shift is invincible and her arrival bubble "bursts on crowd
control" in the round-2 sense; `40-QA.md` could name `PixolotlKitCheck` beside the boss
check for anything that touches the fighter base class's hit intake.

**Lines of the lead's files that still describe Tiempo Muerto** (I did not edit them, as of round 2):
`HANDOFF.md` lines 45 and 68, `Migration.md` lines 27, 29 and 106. The open question in two
of them — "a foe already dashing finishes its dash through a Tiempo Muerto seal" — is gone
with the seal: a body the new bubble catches is held by the tape, its ticks off, and is
wound back from the middle of whatever it was doing; let go, it carries on with that from
where it now stands (the owner: the rewind tracks position and HP, nothing else).

## Pictures (all in the repo, `Docs/_handoff/pixo-rewind/`, with a `.gdignore`)

Re-filmed in the second turn on the merged build (v0.15.5 kits: higher seeds, her bubble art,
her arrival bubble and floaty fall), in the real arena (VK, Slaughter), at a fixed step.

- `rewind_seeds.gif` — the owner's case: Pomegraknight throws her seeds at the top of a jump,
  Tab brings Pixolotl in (her arrival bubble round her), she fires a volley and floats down;
  Shift: she rises back, her bubbles are wound into her and unspawned, the seeds — older than
  she is — come back down to where they were at her show-up and stop; let go, they rise
  again. 2.2 MB.
- `rewind_seeds_strip.jpg` — ten frames of the same, at full resolution.
- `rewind_run.gif` — a 2.3 s rewind: she ran, jumped and fired twice; the garland is reeled
  in as she goes back over her jump, and the tape stops by itself at her show-up. 1.6 MB.
- `rewind_run_strip.jpg` — eight frames of it.
- `garland.jpg` — the garland along her run and her jump, before Shift.
- `tape_look.jpg` — the view's treatment while the tape runs back, enlarged ×2.

How to film again: `open -g -n -W --env HOME=<scratch> -a /Applications/Godot_mono.app --args
--path "$PWD" --resolution 1152x648 --fixed-fps 60 res://Scenes/Dev/RewindCapture.tscn --
--out=<dir> --take=seeds|run --every=2` (the seeds take above: `--walk=70 --wait=34`).
