# Hand-off: `toxic-status` — the Toxic status (unversioned)

One commit on `worktree-agent-a177d66e4d4761c47`, on top of `0812222` (v0.19.2). Nothing here bumps the version or
touches `VERSION`, `GameVersion.cs`, the HUD label, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md`, `CLAUDE.md`, the
skills, the liquids or the maps. The wrap-up came early (the usage window): **the mutation run was written and not
run** (§5).

## 1. What Toxic is

The third hazard status, beside OnFire and Frozen: a `DecayingDebuff` on `CharacterController` and on `BaseFoe`.

- **Cap 16** (`Data/Balance/Shared/Statuses.json`, `toxic.maxStack`). OnFire and Frozen keep 99: `DecayingDebuff` now
  takes its cap in its constructor (`MaxStack` is a property, `DefaultMaxStack` 99 the default).
- **Decay unchanged:** every 0.2 s a tenth of the stack, rounded up, leaves and is dealt as damage, times the body's
  defence multiplier (a fighter through `ApplyDotDamage`, a foe as OnFire's).
- **While it has any stack a body deals 0.2 less:** source `"Toxic"` in the damage-dealt bonuses, value minus
  `toxic.dealtPenaltyShare`. Bonuses add: 1.0 with OnFire, and a boss at ×0.6 deals ×0.4. No speed or defence change.
- Cleared by death and by respawn; refused to an invincible body; the soul takes none.
- Feedback: `FeedbackState.Toxic` (bit 11, appended), loop `status.toxic`, `HurtSource.Toxic` with tag `toxic`, a green
  tint (`ToxicStatus.Tint`, 0.62 / 0.95 / 0.45) shown after Frozen's and after Burning's or OnFire's.

**API for the acid**

| Body | Members |
|---|---|
| `CharacterController` | `void AddToxicStack(float amount)` · `bool HasToxicStatus` · `float ToxicStack` (also new, read-only: `OnFireStack`, `FrozenStack`) |
| `BaseFoe` | `void AddToxicStack(float amount)` · `float ToxicStack` · `float OnFireStack` · `float FrozenStack` · `float DamageDealtScale` (all read-only but the first) |
| `Hazard` | `Deliver(body, damage, knockback, fireStack, frozenStack, toxicStack = 0f)`; the tick cue's magnitude counts the toxic stack |
| `ToxicStatus` (static) | `Source` ("Toxic") · `MaxStack` · `DealtBonus` · `NewStack()` · `Tint` |

## 2. Files

New: `Data/Balance/Shared/Statuses.json` · `Scripts/Data/Numbers/Shared/StatusesNumbers.cs` (`StatusesNumbers`,
`ToxicNumbers`) · `Scripts/Gameplay/Combat/ToxicStatus.cs` · `Scripts/Gameplay/Combat/Dev/StatusCheck.cs` (also holds
`StatusCheckAcid : Hazard`, the check's own acid; no scene) · `Scenes/Combat/StatusCheck.tscn` · three `.cs.uid` ·
this file.

Changed: `Scripts/Gameplay/Combat/DecayingDebuff.cs` (per-instance cap) · `Scripts/Gameplay/Characters/CharacterController.cs`
· `Scripts/Foes/BaseFoe.cs` · `Scripts/Hazard/Hazard.cs` · `Scripts/Gameplay/Combat/Cue.cs` · `Scripts/Gameplay/Combat/BodyFeedback.cs`
· `Scripts/Data/BalanceRegistry.cs` (the row) · `Scripts/Data/Dev/BalanceCheck.cs` (its summary line) ·
`Scripts/Presentation/Vfx/VfxTable.cs` (`status.toxic`, index 5, the `toxic` sting, both in `VfxElement.Poison`) ·
`Scripts/Presentation/Vfx/VfxStyle.cs` (`DrawAura` case 5: four bubbles rising) · `Scripts/Presentation/Audio/SfxTable.cs`
(`status.toxic` loop) · `Scripts/Presentation/Dev/FeedbackCheck.cs`, `VfxCheck.cs`, `Scripts/Presentation/Audio/Dev/AudioCheck.cs`
(their status lists).

## 3. What I decided

1. **The file's key is `dealtPenaltyShare: 0.2`, not `dealtBonus: -0.2`.** `BalanceRules` fails a negative number that
   is not a metre, a speed or an angle, and no numeric file holds one (PumpKing's `moveSpeedPenaltyShare` is the
   precedent). `ToxicStatus.DealtBonus` is minus the share. Read from `BalanceRules.cs`; the `-0.2` file was not run.
2. **One home for both bodies:** `ToxicStatus`, read from the shared file like `FoeStats` reads `FoeLevels`. A body
   takes its cap when it is built; the bonus is read each tick.
3. **A foe refuses the stack while invincible, and a running stack costs an invincible foe nothing** (the caveat
   v0.15.8). OnFire on a foe only skips the damage. A fighter mirrors `AddFireStack`: refused when invincible; a dead
   body still takes doses and `Respawn` clears them.
4. **`CharacterController.DamageDealtMultiplier` never goes below 0** (`Mathf.Max`): Toxic is the first negative
   source, and a larger share on a boss would have made a blow that heals. No value in the game changes today.
5. **The debug log's DoT label is read from the tick's source** (it named the first active status for every tick).
6. **Audio, for the budget:** the SL realm bank was 1884 KB of 1945. A 1 s loop plus an own hurt-tick case made it
   1959 KB and failed AudioCheck. Now `status.toxic` is 0.5 s and a toxic hurt tick plays `hurt.tick`'s plain case:
   SL is 1900 KB. **45 KB are left for the acid's own sounds.**
7. No duration-extension hook (no item names Toxic). The VFX gallery has no toxic row.

## 4. What surprised me

- **At 2 stacks every 0.25 s the stack settles at 10 to 11 and never reaches 16.** That rate adds 8 a second; a stack
  of 10 or less loses 5 a second, one above 10 loses 10. The cap binds only above 2.5 stacks per 0.25 s (a pool and a
  stream at once). Measured: a fighter and a crab both peaked at 11 in 3 s.
- A crab's 18 body blow reads 14.4 while it is toxic (measured in the check).
- The toxic aura was never seen in a window: headless only proves it draws something in every medium (VfxCheck).
- The scratchpad is shared: my first baseline logs landed in the coordinator's `base/` folder beside its map pictures.
  I moved my eight files out to `toxic-a177/`; nothing of the coordinator's was written over as far as the listing shows.

## 5. Checks

`dotnet build Fableland.csproj`: 0 warnings, 0 errors. Headless, one at a time.

| Check | At `0812222` | Now | Exit |
|---|---|---|---|
| `Combat/StatusCheck` (new) | — | **98 checks** | 0 |
| `Data/BalanceCheck` | 233, 34 files | 238, 35 files | 0 |
| `Feedback/FeedbackCheck` | 248 | 248 | 0 |
| `Feedback/AudioCheck` | 1236 | 1272 | 0 |
| `Feedback/VfxCheck` | 1851 | 1879 * | 0 |
| `Bosses/BossFightCheck` | 618, 14 bosses | 618, 14 bosses * | 0 |
| `Dev/HudCheck` | 124 | 124 * | 0 |
| `Foes/SoulCheck` | 72 | 72 * | 0 |
| `Data/DictionaryCheck` | not run | exit 0 * | 0 |

\* run once on the code before three last edits (the audio rows trimmed, the foe's multiplier put back as it was,
three StatusCheck lines); not run again. The first four are on the committed code. The numbers probe was not run (no
existing number moved).

StatusCheck covers, on Pomegraknight, a level-1 crab and a soul: the file and `ToxicStatus`; the stack's arithmetic;
a row in both tables for every status loop; the cap from 40 doses of 1 and one of 999, and 99 for the other two; the
walk down to exactly 0 in 2.6 s with the damage equal to the stacks times the defence multiplier (a fighter at 0 and
100 defence, a crab alone and under Frozen); 2 stacks per 0.25 s for 3 s through `Hazard.Deliver`, a dose of 40
sitting on the cap, the soul untouched; the multiplier 0.8, 1.0 with OnFire, 1.2 when Toxic ends first, 1 after, 0
at the floor, and a crab's real blow; the bit, one loop started and stopped, hurt ticks tagged `toxic`; death,
respawn; invincible bodies; the tint's order on both bodies.

**Mutants: none was run.** The script is written (48 mutants for StatusCheck, 5 for FeedbackCheck, VfxCheck,
AudioCheck and BalanceCheck): `/private/tmp/claude-501/s/979436372030/scratchpad/toxic-a177/mutate.py`, run with
`/opt/homebrew/bin/python3`. Its `M44` (an audio hurt case) no longer applies. Until it is run, StatusCheck is
proven only to pass.

## 6. Sentences for the lead to place

**`KNOWLEDGE.md`, "Hazards / statuses"** — replace "capped at `MaxStack` (99)" with "capped at its own `MaxStack`
(99 by default; Toxic's is its file's)", and add at the end:

> **Toxic** (v0.19.x, the acid's) is the third stack: `Data/Balance/Shared/Statuses.json`'s `toxic` gives its cap
> (`maxStack` 16) and what it costs its body (`dealtPenaltyShare` 0.2, taken off `DamageDealtMultiplier` under the
> source `"Toxic"`, so it cancels OnFire's +0.2 and a ×0.6 boss deals ×0.4). No speed or defence change. Both bodies
> read it through `ToxicStatus`; `AddToxicStack` / `HasToxicStatus` / `ToxicStack` are the API and `Hazard.Deliver`
> has a `toxicStack`. It is refused to an invincible body and to the soul, cleared by death and respawn, shown as
> `FeedbackState.Toxic`, the loop `status.toxic`, hurt ticks tagged `toxic` and a green tint after Frozen's and
> Burning's. At 2 stacks per 0.25 s a body settles at 10 to 11 stacks: the cap needs more than 2.5.

**`Docs/Instructions/40-QA.md` §(2)** and the list in `CLAUDE.md`:

> For a status (`DecayingDebuff`, `ToxicStatus`, `Data/Balance/Shared/Statuses.json`, a body's status ticking, tint
> or `Hazard.Deliver`) also the status check: `Godot --headless --path . res://Scenes/Combat/StatusCheck.tscn`
> (exit 0 = clean, 98 checks). It proves Toxic on a real fighter, a crab and the soul; a fighter is read after two
> process frames, a foe tick by tick.

Also stale now: `Feedback.gdd` lines 278 and 284, `VFX.gdd` 241 and 243, `Audio.gdd` 208 and `40-QA.md` 800 ("five
status loops"), `20-ENGINEERING.md` 74 ("cap 99"), T60 §2's folder list (`Shared/Statuses.json`). The `_about` and
the two dated notes in `Statuses.json` carry today's date (2026-12-12) for the owner's words: correct it if they were
said earlier.
