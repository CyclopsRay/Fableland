# Kits and combat: Kit bodies and skills

Part of the `fableland-kits-combat` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### Pixolotl's round 3 — five caveats (v0.15.16, the `pixo-rewind` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-foes-bosses`, `fableland-headless-checks`.

- **What a rewind has un-happened must be dropped by whoever keyed data to it.** A second ultimate would
  have shown, and at once used up, paper figures of moments the first one had wound back past: their marks
  lay *ahead* of where the body now stood on its tape. Whatever stamps a mark with
  `RewindTimeline.SerialOf(node)` drops, when a rewind ends, every mark whose serial is greater than the
  node's serial now. A thing's serial falls when it is wound back, so the stretch in between has not happened.
- **What a kit does about crowd control must not act inside the call that brought it.**
  `CharacterController.ShrugsOff` is asked from inside `TakeHit`, `ApplyTrapped` and `SetSilenced`, the last
  from a realm's loop over its members. A burst dealt there would hit, and maybe kill, bodies in the middle of
  someone else's enumeration. The hook only marks the bubble spent; her next `_Process` deals the burst.
- **A reduction or an immunity granted at the press of a wind-up that can be let go for free is free.**
  Shift's 0.12 s plant costs nothing if released; round 2's invincibility from the press could be had by
  tapping. Grant it when the cooldown starts.

### PumpKing's round 3 — one caveat (v0.15.14, the `pumpking` session, landed; the owner's review answers)
- **A time window between hits counts physics ticks, not wall-clock.** The head's volley rule (a second
  head's hit within 0.5 s of a full hit deals 25 %) is measured in `Engine.GetPhysicsFrames()`, with seconds
  converted by `PhysicsTicksPerSecond / TimeScale`. The checks run at several times speed (both raised
  together), and a wall-clock window would shrink there by that factor. Any gameplay window between
  events is game time.

### Pixolotl's round 2 — eight caveats (v0.15.12, the `pixo-rewind` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-headless-checks`.

- **A timer set on a body whose ticks are held is still whole when it is let go.** The ultimate's 0.5 s
  stun, laid as a hit's stun at the catch, would have run *after* the 2.15 s rewind: the tape switches a
  caught body's `_Process` and `_PhysicsProcess` off, so its stun clock never moves. When a system holds
  a body's ticks, anything meant to last "for the hold" is the hold itself (the run's `Rate` stays 0
  for 0.5 s), not a timer on the held body.
- **A rewind that takes a thing must write where it stands, or it holds it a tick back.** "Through the
  0.5 s stun the foe must stand where it was caught" failed by 3 px. Samples are taken at the start of a
  tick, before anything moves; a driver starts a rewind later. `RewindTimeline.Begin` writes one more
  sample for each thing it takes.
- **After a partial rewind, things no longer share a clock: stamp a mark with the thing's own place.**
  Her garland's flags and the paper-cut figures use `RewindTimeline.SerialOf(node)`, not a global tick;
  a global tick counted back was right only while every rewind took everything.
- **Every `*.Rewind.cs` says whose it is (`IRewindable.RewindSide`).** Shift takes her side's shots, the
  ultimate everything that is not hers: a hook that does not say is read wrong by both (the lead, at
  the merge: `CleoSun.Rewind.cs`, written in parallel, had to be fitted).

### Cleopastar's round 2 — four caveats (v0.15.11, the `cleo` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`.

- **A Decree that moves a sun must not shoot it at itself.** Aimed at its own disc the direction is
  undefined; that aim means "feed" (the stars glide in, the sun stays).

### PumpKing's round 2 — six caveats (v0.15.10, the `pumpking` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-animation`, `fableland-foes-bosses`, `fableland-headless-checks`, `fableland-units-physics`.

- **A soul that ends under a one-way perch falls through it.** A flight onto a one-way platform
  finishes from just above it.

### Cleopastar's review fixes — seven caveats (v0.15.9, the `cleo` session, landed; from the v0.15 review)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-sub-realms`.

- **A Tab landing that deals damage is deferred to the end of the frame** (as Pomegraknight's): the
  arena hydrates the incoming body (run ATK, the ring) right after `OnSwitchedIn`.
- **A protagonist with cooldowns overrides `SaveCooldownsToState` / `LoadCooldownsFromState`, and a
  body that adopts projectiles on switch-in makes itself their thrower.** Cleopastar had neither: her
  Eye of Ra came back at 0 after a Tab round trip and her stars credited a freed body.

### Pixolotl's Shift as a tape of the field — eight caveats (v0.15.6, the `pixo-rewind` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-sub-realms`.

- **A system that switches other nodes' processing off must hand it back on every way out.** The
  timeline restores `_Process` / `_PhysicsProcess` / monitoring at `End()`, when a held node leaves
  the tree, when it unspawns a node, when the timeline itself leaves the tree, and by itself as soon
  as the driver's body is gone; the driver also ends it from `_ExitTree` and
  `ResetDebugCombatState`. It saves each node's flags as they were (the arena already switches a
  retired body's processing off). Nothing else would: a fight whose driver was freed mid-rewind
  would stay frozen.

### Pixolotl's v0.15 pass — eight caveats (v0.15.4, the `pixo` session and the integrator, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-godot-csharp`, `fableland-headless-checks`.

- **A body that enters adopts every bubble still in the group.** `PixolotlKitCheck` freed the last
  stage's bubbles and spawned her the same frame; her volley fired nothing: `RegisterExistingBubbles`
  (Tab-switch survival) adopted 18 bubbles queued for deletion and `WarmBubblePool` added none. After
  freeing `pixolotl_bubble` nodes, wait a frame before making her again.

### A pull toward a point on a wall never arrives (v0.12.4, Yukai's Rope, audit #12)
- **Symptom:** the rope's drag ended only within 0.35 m of its anchor. The anchor is on a wall
  face and the body is 0.75 m half-wide, so the pull never ended. With the old rule, the flow
  check found it still pulling after 4 s.
- **Rule:** a pull toward a surface ends when the body stops closing in (0.2 s with no
  progress), or after a time limit (1.5 s), as well as on arrival.

### A support that is asked only when the charges run out never runs if something refills them (v0.12.4, Cleopastar's star, audit #17)
- **Symptom:** inside her own star Cleopastar's jumps were refilled every tick, because every
  medium refreshed jumps. She could never be out of jumps there, so the star's exhausted-jump
  support was never asked: it never exploded or launched her.
- **Rule:** only a volume the body swims in refills jumps. A kit volume (`Swimmable` off) does
  not.
- **To test it** (the flow check): her star is a volume only in its fall phase, after a 1 s
  hover. Her magazine starts empty, one Glow every 1.5 s.

### A clean merge is not an agreeing one — swimming, written before fighters had sides, would have let the player's W and S swim the boss (v0.11.1, merge of the swimming work; caught before it shipped)
- **Symptom (never shipped):** the swimming work (written as v0.10.10 beside v0.10.11's boss
  fights, both cut from v0.10.9) read `Input.IsActionPressed("move_down")` and
  `InputDefaults.MoveUp` inside `CharacterController._PhysicsProcess`. A BOSS is that same
  class on a brain's `VirtualPad`. Merged as written the build is green, the content check
  and the boss check both pass — and in a sea the boss rises 1.4 m/s whenever the player
  holds W, dives at 7.4 m/s on S, and ignores his own pad's Up and Down. Git reported no
  conflict at those lines: v0.11.0 had never touched them, because they did not exist.
- **Rule:** (1) every button a fighter reads goes through `Controls`, in the base class as
  in the kits — swimming is `ControlAction.MoveUp` / `MoveDown`. (2) A mechanic a
  controller drives gets a stage with **both sides in it at once, each on its own
  controller, asserting the other is unmoved**: `BossFightCheck.ProbeSwimmingTakesSides`
  holds the player's keys, then the boss's pad, and expects each to swim only its own body
  at the speeds the sea's tuning promises. It was broken five ways and failed by name each
  time: both reads back on `Input`, each alone, swimming made Player-side only (the other
  wrong merge — "a boss is a foe, foes do not swim"), and `move_up` no longer registered.
  (3) **A check that registers what it presses hides a game that does not.** The content
  check's probe calls `InputDefaults.Ensure()` so that it can press `move_up`; with the
  game's own registration removed it still passed while the game logged an error every
  tick. The boss check never registers the action — it asserts that the game did.
- **Why:** a three-way merge says two edits did not touch the same lines, not that they
  agree. One side changed a rule ("fighters read Controls"); the other added a new reader
  written under the old one, and new lines conflict with nothing. The feature's own probe
  was green for the reason the bug existed: it drives the player, and for the player
  `Input` and `Controls` are the same thing.

### A control lock does not freeze physics by itself (v0.10.3, Pixolotl Shift fix)
- **Symptom:** Shift rejected player input, yet gravity and stored momentum still advanced in
  `CharacterController._PhysicsProcess`, so Pixolotl drifted while a rewind was meant to hold
  her exactly at a frame.
- **Rule:** a skill that requires a fixed world position must explicitly opt into the shared
  `LocksPhysicalMotion` hook. Freeze the physics output while preserving any kit-owned velocity
  snapshot needed when the lock resolves.
- **Why:** input permission and physics integration are separate systems; stopping one cannot
  guarantee the other has stopped moving the body.

### A debug body swap must not inherit a different character's magazine (v0.10.3, BA readiness fix)
- **Symptom:** manual debug selection could leave the newly spawned protagonist unable to attack
  until the outgoing body’s BA interval or reload expired.
- **Rule:** carry only the intentional debug state (currently HP ratio) through a debug swap;
  reset the replacement body's transient combat state without saving that test convenience into
  the run record.
- **Why:** ammo definitions and timers are character-local. Copying them across body identities
  turns a debug convenience into a misleading combat lockout.

### External arena actions must ask the active character's skill-state policy (v0.10.2, Pixolotl input-lock fix)
- **Symptom:** Pixolotl's local Shift state blocked controller abilities, but Arena-level Tab
  switching and held-item activation still bypassed that state; E likewise needed its explicit
  movement-and-BA-only exception.
- **Rule:** route arena-owned actions through character capability hooks such as
  `CanSwitchProtagonist` and `CanUseHeldItem`. A character with an active skill must own the
  policy, while the arena remains the only caller that performs the action.
- **Why:** input locks are not only controller movement. Any global input path can otherwise
  escape a committed skill state and violate its combat contract.

### An enterable character-specific field needs a membership filter, not a Platform body (v0.8.1, Cleopastar star fix)
- **Symptom:** using a Platform-layer child to make Cleopastar's stars usable also let that body
  collide with other stars and forced the jump interaction to depend on floor contacts.
- **Rule:** when a feature is meant to be entered rather than stood on, model it as a `SoftVolume`
  with the appropriate `StagnationIndex` and no physics layer. If it belongs to one character,
  narrow `SoftVolume.AffectsBody` in a subtype and use that volume's overlap membership for the
  character-specific input check.
- **Why:** a physical platform creates collision relationships with every other platform-aware
  object. An Area membership expresses the actual rule—“inside this star”—without inventing
  unwanted terrain or projectile contacts.

### Effect range must not double as projectile terrain geometry (v0.8.1, Cleopastar spawn-terrain fix)
- **Symptom:** Cleopastar's 2–3 m effect circle was also her terrain collider, so a star fired
  from the hand could begin overlapped with a nearby floor or wall and explode at launch.
- **Rule:** use the compact rendered core for terrain blocking and retain the larger effect shape
  only for foes. A launch-only terrain waiver must resolve still-overlapping terrain when it ends,
  because ignored `BodyEntered` events are not replayed by Godot.
- **Why:** damage range and physical footprint answer different gameplay questions. Separating
  them removes spawn false positives without turning a large AoE into a tiny contact effect.

### A special one-way support must not silently refresh ordinary jump charges (v0.8.1, Cleopastar star-platform fix)
- **Symptom:** Cleopastar's star used the normal Platform layer, so the shared floor logic
  restored her jump charges every frame; its Area trigger then consumed it merely when she touched
  it. The intended exhausted-jump interaction could never occur.
- **Rule:** retain the physical one-way platform for collision, but give the character controller
  a narrow virtual hook to decline ordinary jump refresh on that support and a second hook used
  only when normal charges are exhausted. The star is consumed only after that second hook accepts
  the jump request; Area overlap alone must be inert for the owner.
- **Why:** platform collision answers “can this body stand here?”, not “should this surface grant
  a normal resource refill?” Treating those as the same rule erases deliberate movement costs.

### Body swaps must transfer the current camera before retiring the old body (v0.8.1, party-switch fix)
- **Symptom:** after a protagonist switch the outgoing `Camera2D` could remain current or leave
  no enabled current camera, so the view stopped following the newly-controlled character.
- **Rule:** during every runtime body replacement, explicitly disable the old character camera,
  enable the new character camera, and call `MakeCurrent()` before queuing the old body for
  deletion. A scene's camera node is not automatically inherited by its replacement.
- **Why:** camera ownership is node-local while player control is logical state. Replacing one
  does not implicitly transfer the other.

### Projectile terrain rules come from the GDD, not a convenient lingering effect (v0.8.1, PomeSeed fix)
- **Symptom:** Pome seeds were left as damaging linger fields after touching terrain, even though
  Pomegraknight.gdd says Ground and Platform destroy them without applying a hit.
- **Rule:** every projectile must explicitly implement its GDD's terrain resolution; otherwise use
  the shared default of Ground/Platform blocking and SoftVolume pass-through. Do not retain a
  prior "land and linger" behaviour merely because the projectile already has an Area2D shape.
- **Why:** terrain interaction is combat balance, not rendering polish. A one-line collision
  branch can silently turn an arc projectile into persistent zone denial.

### PumpKing head: a per-tick clamp on a fresh Init() eats the whole launch impulse; releasing a reference destroys state-machine memory, not just control (v0.6.1)
- **Symptom (bug report, 4 linked issues):** the detached head visually sat at PumpKing's
  waist, barely traveled when fired, and read as "exploding on him" after Shift; knockback
  felt negligible.
- **Rule 1 — a ported offset doesn't survive a different sprite sheet.** `NeckOffset`/
  `FirePoint` were copied verbatim from Unity's `headNeckOffset` (0.6 m). Unity's number
  encoded a pivot/proportion relationship specific to *that* art; the Godot sprites have
  different padding, so the same number landed at the torso instead of the collar. When
  porting an attach-point offset, **re-measure it from the delivered art's own alpha
  bounds** (crop a frame, check the opaque bbox) rather than trusting the source engine's
  value to transfer — see `PumpKing.cs`'s `NeckOffset` comment for the measurement.
- **Rule 2 — a per-tick velocity clamp fires on the very first tick after `Init()`, before
  anything has moved.** `PumpKingHead._PhysicsProcess` clamped `_velocity.X` to
  `MaxRollSpeed` unconditionally, every tick, with no distinction between "just launched,
  still flying" and "landed, now rolling." Since `Init()` runs synchronously (same frame,
  right after `AddChild`), the *very next* physics tick already clamped away the launch
  impulse before the head had traveled at all — a roll-friction cap silently ate a
  ballistic-arc design number. **A "resting-state" cap (named for the settled behavior,
  e.g. `MaxRollSpeed`) must only engage once the entity has actually reached that state**
  (here: `_grounded`, set on first floor-like collision) — not from frame 0.
- **Rule 3 — releasing an object's *control* is not the same as releasing the state
  machine's *memory* of it.** `HandleSkill1` (Shift) called `_activeHead.SetAutonomous(true)`
  then immediately set `_activeHead = null`. Nulling the reference was meant to say "I no
  longer control this," but it also erased the only way `ExitSoul()` could tell "the
  released head is still alive out there" from "there's no head" — so Soul always exited to
  `Normal` and started a reload, regrowing a visible head on PumpKing's neck while the old
  autonomous one was still live and unresolved. Fix: keep the reference through the state
  that depends on it, and null it only where the object's fate is actually resolved
  (`HandleHeadExplosion`, or `ExitSoul` once confirmed `.Exploded`) — not at the moment
  control is handed off. Same family as the v0.5.4 "re-anchor after placing the node"
  caveat: a `null`/reset that's locally correct for one concern (control) can quietly break
  a different concern (bookkeeping) that was piggybacking on the same field.
- **Corollary:** fixing Rule 3 made a previously-dead code path reachable again (manual BA
  detonate on a head that had been marked autonomous), which exposed that `Explode()`
  suppressed AoE for *any* autonomous head unconditionally — including a deliberate player
  detonate, not just an unattended self-trigger. Needed a `manual` flag to keep "no AoE
  when it goes off by itself" from also silently eating "no AoE when the player explicitly
  detonates it." **When un-nulling/re-enabling a reference to fix a state bug, check what
  else was implicitly guarded by that reference being unreachable** — the guard may have
  been hiding a second, independent gap.
- **Why (radius/VFX audit, no code bug):** also checked whether the 3 m explosion "looks
  too large" was a sprite-vs-hitbox mismatch — it isn't. The peak VFX frame's opaque bbox is
  only ~9% wider than `ExplosionRadius`; the 96 px/3 m radius is a real, intentional balance
  number, not an art illusion. Measure the actual alpha bounds (crop the peak frame, check
  bbox) before assuming a "feels too big" report is a rendering bug — it may just be big.

### Runtime-instanced player bodies: re-anchor `_spawnPoint` after placing the node (v0.5.4, caught in review)
- **Symptom:** the debug protagonist swap instanced a character scene, `AddChild`-ed it, then set
  `GlobalPosition` — but `CharacterController._Ready` (which runs *inside* `AddChild`) had already
  latched `_spawnPoint = GlobalPosition` at the character scene-file's own origin (`(0,0)`; the
  real arena spot exists only as `Arena.tscn`'s instance override). Next debug-lives `Respawn()`
  would teleport the swapped-in body to `(0,0)`. Silent — no crash, just a wrong respawn.
- **Rule:** anything that instantiates a `CharacterController` at runtime must call
  `SetSpawnPoint(pos)` right after positioning it. Same bug class as the v0.4.0 "capture
  spawn-relative anchors on the first physics frame, not in `_Ready`" caveat (seagull patrol
  anchor) — `_Ready`-latched position state always predates the spawner's placement.
- **Why:** authored scenes get the right value for free (the node sits at its final position
  before `_Ready`), which is exactly what makes the runtime-instancing path easy to miss.
