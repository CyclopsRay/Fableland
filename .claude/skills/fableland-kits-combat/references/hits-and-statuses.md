# Kits and combat: Hits and statuses

Part of the `fableland-kits-combat` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### BOSS Cleopastar — one caveat (v0.21.4, the `realm-bosses` session)

- **A shot whose thrower is known only after `AddChild` takes its side when the thrower is set, and so does all that
  it touches.** Symptom (designed out before the first run): a star was the player's whoever threw it (`NOTE(boss)`
  in `CleoStar`): its trigger, blast, graze, jump volume and place on the tape were the Player side's, a sun caught
  every star, a Tab-in Cleopastar adopted every star, sun and blackhole in the field, and a white hole burst stars for
  any Cleopastar. A boss's stars would have hit the bosses and fed the player's sun. Rule: when the side cannot be
  read in `_Ready` (a star is added, then given its thrower), take it in the setter (`CleoStar.Thrower` sets `_side`
  and re-aims: `AimBySide`), and make every consumer ask for its own side: the sun's catch and absorb, a Tab-in's
  adoption, the white hole's burst (`IsHers`). A body adopts a projectile only of its own side. Why: v0.19.3's rule
  (a pooled shot carries its side) covers a shot that knows its owner when it is activated; a shot told later keeps
  the default until someone writes over it.

### BOSS Pixolotl — two caveats (v0.19.3, the `realm-bosses` session)

- **Every hit a kit deals multiplies by its damage scale, the odd one too.** Symptom: BossFightCheck read her arrival at
  25 on the player, where the rule gives a boss ×0.6 (15); her bubbles and her ultimate's catch read 12 (20 × 0.6).
  `ApplyArrivalEffect` built its `HitInfo` from the raw `skill1.arrive.damage`, so the hero's own bonuses (OnFire, a
  blessing) never reached it either. Rule: a kit hands `damage * DamageDealtMultiplier` to every `HitInfo` it builds
  itself; a shot gets the multiplier when it is fired. Grep a kit for `new HitInfo(` when it gains a boss: each line
  must show the multiplier or a shot's stored one. Why: the multiplier is applied where the hit is built, not in
  `TakeHit`, so a line that forgets it is silent until a scale other than 1 meets it.
- **A shot shared through a pool must carry its thrower's side.** Symptom (designed out before the first run): her
  bubbles masked and hit the Foe side whoever threw them, wound back on the Player side's Shift, and every Pixolotl
  adopted every bubble in the `pixolotl_bubble` group. A boss Pixolotl's bubbles would have hit the bosses' side and
  been taken over by the player's Pixolotl. Rule: a shot takes its side from its owner when it is activated or bound
  (`PixolotlBubble.Side`, `CombatTargets.AimMask(this, side)`, `TryGetHostile(body, side, …)`, `RewindSide`), and a kit
  adopts from a shared group only its own side's shots. Why: a kit written for the player is player-side in a dozen
  small ways (the v0.10.11 caveat in `fableland-foes-bosses`), and a group shared by every copy of a kit is one more.

### The v0.15 review — six caveats (v0.15.8, the integrator, from two read-only reviews of v0.15.2–v0.15.5)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-headless-checks`, `fableland-units-physics`.

- **A shove that is not a hit must apply what `TakeHit` would.** PumpKing's Tab-in shove called
  `AddImpulse` raw: a BOSS (poise 0.4) slid 4 m off his perch, an invincible body was shoved. It now
  skips `Invincible` targets and scales by `CharacterController.KnockbackTakenScale` (new, read-only).
- **A status must be refused to an invincible body, and a running one must stop.** Fire patches
  re-apply Burning every 0.25 s, and `BaseFoe.SetBurning` had no `Invincible` check: when a mission
  resolved (the arena makes every foe invincible) crabs in a patch burned to death on the reward
  screen and a level-4 crab's babies were hittable for ult charge. `BaseFoe` now refuses Burning when
  invincible, puts a burn out when invincibility starts, and skips the fire hazard's damage then, as
  a fighter's `ApplyDotDamage` already did.
- **An area effect that marks what it touches must skip props.** Bells, shake-trees and breakables
  (`MapHitTarget`, an `Area2D`) and Māra's images (`StaticBody2D`) are `ICombatTarget`s too: Tiempo
  Muerto drew a time seal on a bell for 3.4 s. It now seals `CharacterBody2D`s only.

### Cleopastar's v0.15 pass — seven caveats (v0.15.5, the `cleo` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-headless-checks`, `fableland-sub-realms`, `fableland-units-physics`.

- **A star's trigger can fire before its blast reaches the foe that set it off.** A crab 1.6 m from
  a star's line set it off and took nothing: the trigger is the foe's body *shape* touching the 2 m
  circle, while the blast tested the foe's centre minus its hit radius (a crab's 88 px box reaches
  2.69 m out where its hit circle is 0.81 m). The foe that triggers an area blast is always in it
  (`CleoStar.ExplodeNormal(trigger)`).

### A thing that hits on touch every tick must remember whom it hit (v0.12.8, DD; designed in)
- **Rule:** DD tests every hostile target each physics tick. It records each one it devours
  (`TargetId`) and never hits it again in that release; an invincible target is skipped, not
  recorded, so it can still be devoured once its shield drops. Re-hitting every tick a target
  stays in reach would stun-lock it (each `TakeHit` re-applies knockback and hitstun) even
  where the damage is mitigated to nothing.

### A kit's own skill cleared the arena's end-of-mission gate — invincibility is held by sources (v0.12.4, audit #13)
- **Symptom:** after a mission resolved, Pixolotl's Shift set `Invincible = false` on its way
  out. The resolution's invincibility was gone, and a foe or hazard still on the field could
  kill her and end the run. Reproduced by the flow check.
- **Rule:** `Invincible` is held by named sources. Its setter is the body's own
  (`KitInvincibleSource`); the arena holds `ResolvedInvincibleSource` through
  `SetInvincible`; a respawn clears every source.
- **Why:** one boolean with two owners means the last writer wins (golden rule 7).

### A hit landed by a kit's own shape, or by something it threw, must be reported (v0.12.4, audit #14)
- **Symptom:** The Forgotten Kashaya's reflect never triggered for Sifu Pangda (his blows use
  their own rectangle, not `MeleeCone`). Pome's Bravery's omni-vamp ignored Cleopastar's stars
  and PumpKing's head (they never credited their thrower).
- **Rule:**
  - a melee blow with its own shape calls `ReportMeleeDamageDealt`;
  - a thrown thing credits its thrower with `ReportDamageDealt`, while the thrower is still
    valid.

### A blow of several hits against the player: only the last may shove (v0.12.3, Māra's Claw Rake)
- **Symptom:** a two-swipe rake dealt 9.6 damage, not 19.2. The second swipe landed 0.15 s
  after the first and did nothing. Found by a mutant that shoves on every swipe; the boss
  check catches it.
- **Rule:** in a multi-hit blow aimed at the player's side, give knock-back to the last hit
  only. A hit with no knock-back grants no grace, so every hit of the blow lands.
- **Why:** a Player-side `TakeHit` arms 0.8 s of i-frames whenever the hit's knock-back is
  non-zero.
- **Not changed:** the Asura's Six-Arm Flurry (v0.12.1) shoves on every arm, so only its first
  arm can hurt a player. Its check counts arms, not damage.

### A blow pays its victim ult charge — a toll must be net of it (v0.12.1, Ferryman)
- **Symptom:** an obol's "−150 ult charge" read −138: the coin's 6 damage paid the victim 12
  charge (`UltChargeReceivedRate` 2) after the drain had been worked out.
- **Rule:** read the charge before the hit and leave the victim at (before − toll).

### A projectile that frees itself on contact can be entered twice in one physics frame — 24 seeds had 25 endings (v0.11.2, found by the feedback check)
- **Symptom:** the check counted every Pome seed's end — a hit or an expiry on terrain — and
  got 7 + 18 = 25 for 24 seeds. `PomeSeed.OnBodyEntered` called `QueueFree()` and returned;
  a seed that reached a target standing on the floor got `body_entered` for the target *and*
  for the floor in the same physics frame, and resolved twice. Before cues existed the second
  resolution was invisible unless both bodies were foes — then one seed hit two of them.
- **Rule:** `QueueFree` is deferred to the end of the frame; signals are not. A projectile
  that ends on first contact latches a `_resolved` flag as the first line of its handler.
- **Why:** an Area2D reports every overlap that began in the step, one signal each. "It
  freed itself" is not true until the frame is over.

### Mission resolution must gate player damage at the shared controller (v0.8.1, resolution fix)
- **Symptom:** foes were marked invincible when a level ended, but hazards and damage-over-time
  could still reduce the player's HP while the reward/Finish Day flow was on screen.
- **Rule:** set player invincibility on mission resolution and enforce it in every shared intake
  path: direct hits, hazards, status application, and DoT. Clear that terminal gate on respawn.
- **Why:** resolving the mission is a combat-state boundary, not merely a foe-spawn change;
  guarding only one incoming-damage path leaves delayed effects able to violate the contract.

### Hit tests must use the target's radius, not just its center (v0.1.5)
- **Symptom:** a melee/AoE that visibly clips a foe dealt no damage — the check only tested
  the foe's center point against the range/cone.
- **Rule:** approximate the target as a circle of `HitRadius` and test overlap: reach passes if
  `dist - r <= range`, and widen the cone half-angle by `asin(r/dist)` (foe fully covers origin
  when `dist <= r`). "It touches the foe" should mean the shape overlaps, not the center.

### Expiring a status must also clear its queued duration extension (v0.10.0)
- **Symptom:** a decaying status that reached zero could retain a pending wonder-item duration
  extension, so a later fresh application waited on time that belonged to the old stack.
- **Rule:** when a `DecayingDebuff` is inactive, reset both its tick timer and its queued duration
  extension; only an active application may own an extension.
- **Why:** duration is state attached to one status application, not a rechargeable resource that
  survives a complete expiry.
