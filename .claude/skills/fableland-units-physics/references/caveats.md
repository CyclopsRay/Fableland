# Units and body physics: Fableland caveats

Part of the `fableland-units-physics` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### A body is in a soft volume while its ground point is inside it — four caveats (v0.22.9, the `groundpoint` agent of the `game-start` session; `Docs/MapObjects.gdd` §7, §7a, `Docs/Gameplay.gdd`)

*The owner (2026-12-14), on deciding the windmill's balcony by the spot under the fighter's feet: "Thats a good idea and I
think all softvolumn should be like that, only check the ground point rather than any parts of the protagonist".*

- **Membership by any overlap takes a body the picture does not.** *Symptom:* after v0.22.7 a fighter on the windmill's
  balcony was given to a sail as soon as any part of its box touched any sail: on the balcony's middle all the time,
  also while the balcony under its feet was plainly visible; a crown or a net over a walker's head alone floated or
  slowed it. *Rule:* a body is in a soft volume while its ground point (the middle of the bottom edge of its box,
  lifted `Shared/SoftVolume.json`'s inset) is inside the volume's shape, and stays in until that point is the file's
  margin outside. The engine's area overlap only lists the candidates; `SoftVolumeSet.Refresh` decides each tick from
  the body's own position. Every older caveat here that says a body is in a volume "while any part overlaps" is read
  with this rule. *Why:* what is seen under a body's feet is what a player reads as where it is.
- **A body's head is not its ground point (2026-12-14).** *Symptom:* with membership by the
  ground point, holding Up in the sea rose 0.2 m/s instead of 2.5, and a bubble column swum up at 4.0 m/s instead of
  9.5 (MapContentCheck). *Rule:* "is the head under?" (`SoftVolumeSet.Covers`) asks every medium the body's box touches
  (`Near`), not only the ones it is in. *Why:* a sea is laid as tiles; the feet are in one, the head in the next, and
  the body is in only the tile its point is in.
- **The engine's area overlap left a body in the water a tick after its soles had left it.**
  *Symptom:* deciding membership from the body's own position, a jump out of the sea at its surface cleared 2.6 m
  instead of 2.1 (swamp 1.5 instead of 1.1, bamboo 5.3 instead of 5.1): the old build still braked the body on the
  tick after its soles crossed the surface (traced tick by tick in both builds, same speeds until then). *Rule:* a
  number that turns on one tick at the edge of a strong medium is fragile — measure it in both builds before calling a
  change a regression, and write the new one down. *Why:* at the sea's drag one tick of brake is 2.6 m/s of launch.
- **Taken is not carried: measure the ride.** *Symptom:* on the windmill a fighter taken by a
  sail at the middle was let go after 0.15 s and fell; at the west end it rode 5.5 s. *Rule:* a body taken at a moving
  volume's leading edge leaves at once if its own drop points out of the volume there; a check measures how long a
  body stays, not only that it went in. *Why:* in the cloth's frame the body moves only by its own swimming and drop.

### The overlap rule: where a moving block and another meet at a body, the one drawn in front decides — three caveats (v0.22.7, the `overlap` agent of the `game-start` session; `Docs/MapObjects.gdd` §7a)

*The owner (2026-12-13): "The moving soft volumn sometimes may make the player trembling, like when the player is on the
platform of the windmill and the windmill pass by. We should define the overlap rule that if several block collide with
each other the one that is shown outside define the rule, and the blocked rule will be omitted during the time."*

- **Two rules on one body take turns, one tick each: the floor and a moving volume's carry
  made a fighter tremble (2026-12-14, the overlap rule).** *Symptom:* on Windmill Hill's balcony under the turning
  sails `IsOnFloor` flipped every tick, 95 times in 5 s, and the pose with it. *Rule:* where a moving block and another
  meet at a body, one decides — the one drawn in front (`OverlapRule`, `MapObjects.gdd` §7a); never let a floor and a
  carry both act. *Why:* on the floor the vertical intent is zeroed and the carry lifts the body a fraction of a pixel;
  off it, swimming's drop puts it back; each state undoes the other on the next tick.
- **A swimmer standing still on a floor has no slide collision: ask the space what it
  stands on.** *Symptom:* the rule never saw a fighter on a bobbing boat's deck as standing on it (the sea stayed). *Rule:*
  `IsOnFloor()` and a shape query in a band under the feet (`OverlapRule.FloorOneWay`), not `GetSlideCollision`. *Why:*
  with no vertical intent the body is held by the floor snap, and a snap adds no slide collision.
- **The volumes of one moving frame carry once.** *Symptom:* a body near the windmill's hub,
  in two sails, moved at 2.6 m/s (2 × ω·r). *Rule:* a moving volume's carry counts once per frame
  (`SoftVolume.MotionCarrier`, `SoftVolumeSet.FlowAt`). *Why:* the v0.11.1 identical-carry rule again: four polygons of
  one rigid part are one thing.

### The short jump is one steeper arc, not a brake — three caveats (v0.22.4, the `feel` agent of the `game-start` session; `Docs/Gameplay.gdd` §A.2.4)

- **A cut jump shaped by a brake sized to reach a height feels like hitting a ceiling.** *Symptom (the owner,
  2026-12-13):* "the short jump feels odd: it seems to reach its top very quickly, with an extremely fast deceleration,
  and then starts to fall". v0.22.1 braked a let-go rise so that every press up to 0.13 s still topped out at 0.6 of the
  whole jump: 1.7 gravities for a one-tick tap, 2.5 for a 0.1 s click, 4 (its cap) for a longer hold, then plain gravity
  at the top. A real click of Space is 0.05–0.13 s, so the hand met 2–4 g and then 1 g. *Rule:* from the release to the
  top, gravity is multiplied by one constant, the release gravity, derived from `jumpTapHeightShare` (1.705 for 0.6 at 60
  ticks a second), so a cut jump is one smooth, steeper arc; a later release tops out higher (a 0.1 s click at 0.72 of
  the jump, a 0.25 s hold at 0.89) instead of being braked down to the same height; the held jump is untouched.
  *Why:* a height promised to every short press needs a deceleration that grows with the press, and the hand reads the
  deceleration, not the height. `jumpReleaseBrakeMult` is gone: three numbers are left in `Shared/Fighter.json`'s `body`
  (`jumpTapHeightShare`, `lipToleranceM`, `ceilingCornerToleranceM`).
- **`fableland-units-physics`, v0.22.4 — a gravity multiplier for a height share is the share of the rise as the body
  moves it.** *Symptom (by arithmetic, before it ran):* the brief's 1/0.6 = 1.667 would land a tap at 0.613 of the
  jump, 0.11 m high; the check allows 0.05 m (the break J1 shows it). *Rule:* k = (v²/2g) / (share·(v²/2g + v·dt/2) −
  v·dt/2) — 1.705 at 60 ticks a second. *Why:* the launch tick moves the body at the whole launch speed, half a tick
  (17 px) the continuous formula does not have (v0.22.1's caveat, for a multiplier).
- **A per-tick deceleration read from positions is off on the launch tick** (`fableland-headless-checks`, timing, v0.22.4):
  take the launch tick's speed from the body's `Velocity`.

### Jump height by hold, and movement tolerance — caveats (v0.22.1, the `move` agent of the `game-start` session; `Docs/Gameplay.gdd` §A.2.4)

- **A probe that taps the player's own Jump key now measures the low jump** (`fableland-headless-checks`, timing).
  *Symptom (expected, fixed before it ran red):* `MapContentCheck` "a jump from the ground must still reach the design
  height" and `BossFightCheck` "a jump from the slope rose …; the standard jump is 8 m" both press `Input.ActionPress("jump")`
  for one tick. *Rule:* a probe on `PlayerControls` holds the key until the top when it wants the whole jump; a probe on a
  `VirtualPad` taps as before, and sets `ReleaseCutsJump` only when the hold is what it tests. *Why:* the keyboard's
  release is a player's; a pad's tap always lets go on the next tick.
- **A share of a jump's height is a share of what the body rises, tick by tick** (`fableland-units-physics`).
  *Symptom (found by arithmetic, never ran):* braking a tap toward 0.6 × v₀²/2g, with distances from the continuous
  formula, lands it 6.8 px (0.1 m) high. *Rule:* the body's speed is cut first each tick and it is moved after, and the
  launch tick moves it at the whole launch speed: a jump rises v₀²/2g + v₀·dt/2 (8.27 m), and a body braking at `a` from
  `v` still rises v²/2a − v·dt/2. *Why:* half a tick of launch speed is 17 px.
- **Godot's `IsOnWall()` and `IsOnCeiling()` are the plain slide's answer** (`fableland-units-physics`). *Rule:* after
  the tolerance has moved a body past a lip or a corner they still say "wall" or "ceiling" until the next move; ask
  `BlockedByWall` / `HitCeiling`. *Why:* a `CharacterBody2D`'s flags cannot be set, only made again by a slide.
- **An edge and a level differ only when a press and its release share a tick** (`fableland-headless-checks`, proof).
  *Symptom:* the mutant "the release is read with `JustReleased`" left the check green: a `VirtualPad`'s tap always spans
  one whole tick, so its release edge arrives on the tick after the launch, exactly where the level is read. *Rule:* to
  hold "read as a level", press and release the REAL key before one tick runs (`Input.ActionPress` then
  `Input.ActionRelease`): the press still launches (`IsActionJustPressed` does not ask that the key is still down), and
  the edge has come and gone before there is a jump to cut.
- **A rule held by several sweeps has no one-line mutant** (same file). The corner's sideways sweep made a plain
  assignment survived: the sweeps after it start inside the wall and report "stuck". Noted as equivalent, with the reason.
- **`BalanceCheck` spells out a whole `body` in memory** (`fableland-numbers-dictionary`). *Symptom:* `balance check
  threw: … Typed.json: body: … missing required properties including: 'jumpTapHeightShare' …`. *Rule:* a new required
  key of `BodyNumbers` goes into `BalanceCheck.Body` as well as `Shared/Fighter.json`.

### A box on a slope rests on one corner: draw the body lower, and read the gap, do not work it out (v0.21.2, the `dynamic-water` session: Windmill Hill's slopes)

- **Symptom:** the first film of a LIVE fighter on the new hill (`MapScreenshot -- --walk=east`): on the slope the
  knight floated beside it, and walking down it had the sea under its feet. A body's collision box does not
  turn: on a slope it rests on its uphill bottom corner, so the middle of its base hangs over the ground by half
  its width times the slope — 24 px (0.375 m) for the fighters' 96 px box on 1 in 2, 22 px for a crab's 88 px.
  True of every slope since v0.10.11; nobody had looked, because the still hero of the screenshots is a picture
  set on the line by hand.
- **Rule:** both kinds of body hold a `SlopeStance`. Each physics tick it reads, with ONE ray down from the middle
  of the body's base, how far the ground lies; each frame it eases the body's sprites that much lower by their own
  draw offset (`Sprite2D.Offset`, through the sprite's scale and turn). Only the pictures move: positions, hit
  boxes, the camera and every measure are the physics'. A body that never stands on a slope is never written to.
- **Read the gap; do not compute it from the floor's angle.** Worked out as half width × slope it is right in the
  middle of a slope and wrong at both ends: at a slope's foot the box already rests on the slope while its middle
  is over level ground (at the hill's spawn: 19.2 px true, 24 px computed — the picture would sink 5 px into the
  floor, and up to 24 px a step earlier), and at the top the same the other way. The check's mutant that computes
  it is killed at the spawn.
- **It counts only on tilted ground:** the floor under the box or the ground under its middle must be tilted. A
  body half over a bench's edge keeps its picture on the bench (a step is not a slope), and the drop is capped by
  half width × the tilt.
- **Why the offset and not the node:** a sprite's draw offset is nobody else's (no clip animates it; Pixolotl's
  hover moves her sprite's `Position`), it needs no change to any scene, and a body's children that are not
  sprites (hit boxes, the camera, markers) must NOT move. What it does not reach: things a kit draws by code at
  the body's point, and bodies that are not `CharacterController` or `BaseFoe`.
- **A probe's reference is the box, not a rest pose.** The walk's first numbers took "the body's point over its
  feet" from where the fighter came to rest — at the spawn, on the slope's first metre, 19.2 px up — and every
  later figure was 19.2 px off (the plateau read as 19.2 px under the ground). Take the base from the collision
  shape (`CollisionShape2D`'s box: half its height under the body's point).

### PumpKing's round 2 — six caveats (v0.15.10, the `pumpking` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-animation`, `fableland-foes-bosses`, `fableland-headless-checks`, `fableland-kits-combat`.

- **A stiff spring stepped once per rendered frame rings headless (PumpKing's head).** The head's lag
  never settled in the anim check. Integrate a stiff spring in fixed sub-steps (1/240 s) of the body's
  act-delta: headless, one rendered frame can stand for several physics ticks (v0.12.30's caveat),
  and ω·dt > 1 rings an explicit step.

### The v0.15 review — six caveats (v0.15.8, the integrator, from two read-only reviews of v0.15.2–v0.15.5)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-headless-checks`, `fableland-kits-combat`.

- **A body that moves itself outside the base tick must empty the base's velocity channels.**
  - *Symptom (found by reading):* PumpKing's Soul Form writes `Velocity` itself and never runs the
    base tick, so `_intentVel` / `_externalVel` stood still under it and kept collecting
    `AddImpulse` (which has no invincibility gate). A jump cast into Shift launched him 3.7 m when
    the soul ended; ten tsunami pushes taken as a soul threw him 26 m; a Tab mid-soul handed the
    same to the incoming body (`InheritVelocityFrom`).
  - *Rule:* such a state empties both channels when it starts, on each of its ticks and when it
    ends (`PumpKing.ForgetBaseMotion`), and drops the soft-volume current the base tick last set
    (`SoftVolumeFlowSource`, now protected). `ProbeSoulKeepsNoMomentum` fails by name without it.
  - *Why:* v0.15.3 made Shift instant and invincible, so its intended uses are the triggers.

### Cleopastar's v0.15 pass — seven caveats (v0.15.5, the `cleo` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-headless-checks`, `fableland-kits-combat`, `fableland-sub-realms`.

- **"No gravity" is no acceleration, not no motion.** A passive body (a foe) in a zero-gravity
  medium keeps the velocity it brought in (the passive rule only caps it). Test the change in
  velocity, and give a void enough drag that a stroke or a blow settles.

### Map objects (format 4) — six caveats from building phase 1 (v0.14.2, the `map-objects` session's branch, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-maps`.

- **A flat-bottomed body stands on a dome's shoulder.** Symptom: Pomegraknight dropped centred on a
  2.5 m dome's 60° flank stayed up. Rule: his collider is a 1.5 m box whose inner corner touches
  first, where the dome is flatter than 45°, so a dome slides a body off only beyond its 45° line
  by half a body width; probe a flank with the body's leading corner over the steep point. Why: the
  floor test is the contact normal's angle, and a box touches with its corner.
- **A cone's tip is a perch.** A drop on the steepest point beside a 17 px flat apex rests on it;
  probe a third of the way down a flank.

### A typed pixel number is a unit bug waiting for the next change of scale (v0.12.23, scale-64)
- **Symptom:** after `PixelsPerMeter` went from 32 to 64, a fighter ran at half speed, foes
  reached half as far, the tornado's box was a quarter of its area, a boss check's fighters
  stood half a metre into the floor — everywhere a number had been typed (`MoveSpeed = 320f`,
  `new Vector2(0f, -28f)`, `FloorY - 32f`) instead of derived.
- **Rule:** in world code write metres (`Units.Px(10f)`) or, for something sized for the eye,
  design pixels (`Units.ViewPx(3f)`). In a check's stage write `3000f * Dp`
  (`Dp = Units.WorldPerViewPixel`) or metres. `Tools/scale64/px_literals.py` rewrites a list
  of file:line numbers exactly (the value in metres is what it was).
- **Why:** about 290 numbers in world code and 490 in six checks' stages had to be found by
  sweep, by failing checks and by comparing captures. The checks found the ones that play; only the captures found the ones
  that are merely drawn.

### A camera's zoom makes "the viewport's size" the wrong number in the world (v0.12.23, scale-64)
- **Symptom:** with the camera at zoom 0.5 a room's camera limits left half the room out, the
  effects' off-screen cull and ambient box covered a quarter of the screen.
- **Rule:** world code that needs "one screen" asks `Units.ViewSize(viewportSize)` (or
  inverts the canvas transform, as `VfxDirector.ViewRect` does); `Camera2D.Offset` and
  limits are world pixels; a HUD on a canvas layer never sees any of it.
- **Why:** `GetViewportRect()` is in design pixels; the world is seen through the zoom.

### A converter must leave a mark, and must never be run over the whole tree twice (v0.12.23, scale-64)
- **Rule:** a map has its `Version`, a sidecar `"cellMeters": 1`, a scene
  `metadata/pixels_per_meter = 64` on its root; `scale64.py incoming <base> <branch>`
  converts exactly what a branch brought. A scene made after the change has no mark and
  needs none.
- **Why:** a scene has no version, and doubling one twice is silent.

### Draw placeholder detail in metres, not as shares of a gameplay radius (v0.12.13, the Black Prison; caught before it ran)
- **Symptom it would have had:** the prison's radius went from 3 m to 19.1 m. Its thorns
  (r × 0.2), houses (r × 0.34), vines and the recast's mouth (r × 0.75 — a 14 m grin) were
  all shares of the radius and would have grown six-fold; the thorns' base was an angle, so it
  widened too.
- **Rule:** size a drawing's details in metres (`Units.Px(...)`); let only *counts* follow the
  radius (thorns every 0.5 m of rim, dashes every metre, segments by circumference). Anything
  that belongs to a smaller gameplay shape (the mouth, the vines over the pumpkins' heart) is
  drawn from that shape (`BlackPrison.Heart`), not from the outer one.
- **Why:** gameplay radii are retuned by design; a placeholder keyed to them changes its look
  without anyone touching it.

### One stream laid as several tiles pushed twice as hard at every joint (v0.11.1 fix; shipped in v0.10.9)
- **Symptom (found while writing a probe stage, then measured):** a bubble column is a
  stack of `softvolume.ln_bubbles` tiles and a waterfall a stack of `bm_waterfall`; each
  placed tile is its own `SoftVolume`. `SoftVolumeSet` summed the `Flow` of every volume a
  body overlaps — and a body across the joint of two tiles overlaps both. Riding up a
  column whose lift is 4 m/s, the body did **11 m/s** for the ticks it straddled a joint
  (2 × 7 up, less the 3 m/s sink); by the same sum a waterfall carried 28 m/s there instead
  of 14. v0.10.9's probe measured each carrier inside a single tile, so it never saw a joint.
- **Rule:** an identical carry counts once (`SoftVolumeSet.AlreadyCarrying`): tiles of one
  kind and flip have bit-identical `Flow`, so equality identifies "the same stream"; two
  different streams that cross still add. The probe now rides a body across a joint and
  compares the fastest single tick with the speed inside one tile. **When a thing is
  authored as repeated tiles, test it across a seam, not inside one tile.**
- **Why:** the per-tile volume is an authoring unit, not a physical one. Summing is right
  for different things and wrong for pieces of one thing; media never had the problem
  because they combine strictest-first, where two equal volumes are idempotent.

### A repeatable impulse is a speed — report the rate, not the single press (v0.11.1, swimming)
- **Symptom (found by arithmetic when the owner asked about swimming up; it had shipped):**
  in water a jump was documented as "a 3.4 m stroke, repeatable" — jumps refresh inside any
  medium and the cooldown is 0.3 s. Nobody divided: 3 m every 0.32 s is **about 10 m/s**
  upward by tapping Space, in a sea whose swimming speed is 5.5 and where running on land
  is 10. The probe asserted the height of one stroke and was green, and the number the
  owner was shown ("3.4 m") hid what the mechanic does.
- **Rule:** for anything a player can repeat, measure and report the **rate** (effect per
  press ÷ the shortest gap between presses), next to every sustained way of doing the same
  thing. The probe taps Jump every other tick, counts the launches against what the
  cooldown allows, and prints `sea climb  holding Up 2.5 m/s · tapping Jump 10.0 m/s · both
  10.7 m/s`. Whether that ratio is right is the owner's decision — a first cut of the
  swimming work removed jumping inside volumes for this reason and the owner put it back, wanting both
  ways; the cooldown is the knob (TBD #35) — but it must be decided on the rate.
- **Why:** a per-press number reads as small; a player's thumb turns it into a velocity.

### Swimming: three ways the obvious rule goes wrong (v0.11.1, caught before it shipped)
- **Thrust must never brake, and a launch must coast under gravity.** Vertical steering is
  "accelerate toward ±speed + drop". Written as a plain `MoveToward`, holding Up *slows* a
  jump launch (the launch is faster than the target). Written as "no gravity while a
  direction is held", holding Up lets a launch **out-rise the open air** wherever the
  resistance is weaker than gravity (all foliage) — the v0.10.9 water bug again. So:
  thrust only ever adds speed toward its target; a body already faster than its own
  swimming is left to the settle (gravity toward the drop) and the resistance.
  `SoftVolumeSet.SelfTest` holds a launch with Up held against the same launch in the open.
- **Overlap arithmetic can make a trap.** Media combine strictest-first, so kelp (0.3) in
  the sea swam at 3 m/s against the sea's 3 m/s sink: up was exactly **0**. A medium whose
  swimming speed is not above its drop cannot be left upward. Every registered medium is
  asked the model (`CheckEveryMediumCanBeSwumUp`), and the probe swims the shipped overlap.
- **Membership is binary, so "push until out" hovers the whole body on top.** A body is
  "in" a volume while any part overlaps. If Up pushes as long as the body is in, it rises
  until only its feet touch, falls back, is pushed again — standing on the sea, buzzing. So
  Up pushes only while the **head** is under (`SoftVolumeSet.Covers(Crown)`), which rests
  the head at the surface (within 0.2 m in water). Anything else keyed to that line has to
  allow for the head bobbing across it. `Covers` is geometry on the volume's own shapes:
  its `Area2D` is on collision layer 0, so a physics point query cannot find it.

### A "resting" branch that multiplies the velocity every tick is not friction — PumpKing's head never rolled (v0.10.11, boss fight)
- **Symptom:** the head's code and GDD both describe a roll — "settles into a capped roll",
  6 m/s cap, 3 m/s² roll friction — but a head on a floor stopped within 0.7 m. Every tick it
  rested, gravity pushed it 0.5 px into the floor, `MoveAndCollide` reported the contact, and
  the contact branch applied the 85% *bounce* retention to the whole velocity — 15% of the
  speed gone sixty times a second, about 1600 px/s² against a designed 96. It also threw away
  the rest of that tick's move (`MoveAndCollide` stops at the contact; nobody slid the
  remainder). Nobody noticed on level ground because a thrown head has spent its speed on
  fourteen bounces before it rests. On a slope it would have crawled at 1–2 m/s.
- **Rule:** decide *bounce or roll* by how hard the contact is (the speed it would leave the
  surface with), and in the roll keep the velocity along the surface, apply friction to that,
  and spend the unspent part of the tick moving along it. A restitution factor belongs to a
  bounce, never to a resting contact. The boss check measures both: a 6 m/s roll must run 6 m.
- **Why:** with a kinematic body, "is touching the floor" happens every tick, so anything
  written in the collision branch is applied at 60 Hz. A per-contact factor is silently a
  per-second rate of `factor⁶⁰`.

### A cap applied before the tick's acceleration is not a cap, and the leftover of a move carries the old speed (v0.10.11, boss fight)
- **Symptom (found by the probe, never shipped):** with the roll fixed, a head ran a 1:2 slope
  at 6.5 m/s across against a 6.0 cap — then, with the cap moved, still at 6.4. Two causes.
  The cap clamped `_velocity.X` at the top of the tick, *then* gravity's pull down the slope
  was added and kept. And the rest of the tick was spent along `GetRemainder().Slide(normal)`
  — the leftover of the pre-contact motion, which still carried that uncapped speed.
- **Rule:** cap what the tick *ends* with, and move the remainder at the new velocity
  (`_velocity × dt × unspent fraction`), not along the old motion's leftover.
- **Why:** a slope turns "gravity" into "acceleration along the direction you are capping";
  on level ground the same code was exact, which is why the cap looked right for months.

### A change of slope is not a fall — a rolling head bounced four times at the foot of the slope (v0.10.11, boss fight)
- **Symptom (found by the probe, never shipped):** the boss's head reached the bottom of his
  slope and died 3 cells later, far short of a player standing there. Rolling off a 1:2 slope
  onto level ground it met the floor at 3 m/s — above the 1.5 m/s roll threshold — so it
  bounced, and each bounce kept 85% of everything: four bounces, half its speed.
- **Rule:** a body that was rolling on the previous tick and meets floor at another angle
  keeps rolling (`_ticksSinceRoll`). Only a contact after real air time is judged as a landing.
- **Why:** the threshold answers "did it fall onto this?", and a corner in the floor looks
  like a fall to a test that only sees the speed into the surface.

### A resistance weaker than a body's own acceleration is not a speed cap — the first water let a swimmer run at 95% and out-jump the air (v0.10.9, water)
- **Symptom (caught by doing the arithmetic, then measured; never shipped):** water was first
  tuned as "a SoftVolume with stagnation 0.5 and 35% gravity" and described as *half speed,
  floaty*. On a real character it was neither. A SoftVolume's resistance is a deceleration,
  `g × (1 − stagnation)` ≈ 1000 px/s², applied toward the cap; a character accelerates at
  1900 px/s² in the air and 3200 on the ground. So a held direction simply outran it — the
  swimmer settled at **9.5 of 10 m/s** — and with gravity cut to 35% and that weak a
  resistance a jump rose **9.4 m, against 8.3 m in the open**. Left alone the body sank at
  6 m/s. The same has always been true of foliage: its cap shortens a *coast*, not a run.
- **Rule:** an index is not a behaviour. A medium that must really hold a body needs `Drag`
  (the resistance multiplier: the cap holds once `g × (1 − s) × drag` exceeds the body's
  acceleration — about 4 and up for a fighter) and, if it is buoyant, `SinkSpeed` (an
  **absolute** sink cap: every other index is relative to a body's own top speed, so without
  it a 2.8 m/s crab hangs in the water for a minute). `TileRegistry.Validate` refuses a
  `SinkSpeed` the medium cannot hold. And **tune by what the content check's probe prints**
  (`physics  sea  sinks 3.0 m/s · swims 5.5 m/s · …`) — it puts the real Pomegraknight in
  each shipped kind — never by reading the tuning table.
- **Why:** the resistance and the input are two accelerations racing toward different
  targets; whichever is larger wins, and the loser only shows when the input stops. Nothing
  in a table of 0..1 indices says which one that is.

### A body must not remember "the" soft volume it is in — leaving an inner one forgot the outer (v0.10.9, water)
- **Symptom (caught before it shipped):** players and foes each kept a single `_softVolume`
  reference: entering one set it, leaving that same one cleared it. Fine while volumes never
  overlapped. A sea with a current in it broke it at once: enter the sea, enter the current
  (now "the" volume is the current), drift out of the current → the reference is cleared and
  the body is in *nothing* — full gravity and no swimming, in the middle of the sea, until it
  happens to cross into the next water tile.
- **Rule:** membership is a set. `SoftVolumeSet` (`Scripts/Gameplay/World/SoftVolume.cs`), one
  per `CharacterController` and per `BaseFoe`, holds every volume the body overlaps and adds
  them up: carries are summed; among the media the **strictest** of each wins — lowest cap,
  highest drag and damping, most buoyancy, slowest sink — so kelp in the sea is never easier
  to cross than the sea. Both body types call `Resist`, `GravityScale`, `Flow`, `InMedium` on
  the set and nothing on an individual volume. It prunes volumes freed without an exit event
  (a map torn down under a body).
- **Why:** enter/exit events are per volume, but what a body feels is a property of where it
  is. Any "current X" field fed by enter/exit events is wrong the first time two X overlap —
  the same bug class as a status flag toggled by two sources.

### Collision-layer constants use the project’s plural `LayerFoes` name (v0.8.1, Cleopastar build fix)
- **Symptom:** the new Cleopastar terrain/effect split failed to compile after referring to a
  nonexistent `Units.LayerFoe` constant.
- **Rule:** use the exact shared `Units` constants—`LayerPlayer`, `LayerFoes`, `LayerGround`,
  `LayerPlatform`, `LayerProjectile`, and `LayerHazard`—rather than inferring a singular name.
- **Why:** collision layers are a project-wide API. A one-character spelling variation prevents
  the whole game assembly from building and is easier to avoid than diagnose later.

### SoftVolume resistance must modify a live jump instead of replacing it (v0.6.17, movement bug fix)
- **Symptom:** SoftVolumes supplied a one-way top (requiring Down to enter) and replaced intent
  velocity with a small fixed field on overlap. A normal `-Units.JumpSpeed` launch was therefore
  cancelled immediately. A follow-up briefly removed jump refresh with the top, but cloud/tree
  traversal still needs a refreshed jump while the body is inside.
- **Rule:** SoftVolumes are `Area2D` fields with no top collider. Run normal movement/gravity/jump
  first, then move the existing intent velocity gradually toward the indexed cap and drift; derive
  the default resistance from `Units.Gravity × (1 - StagnationIndex)`. Ground/platform **and an
  active SoftVolume** refresh jumps, with the latter refresh occurring before jump input. Continue
  applying the separate in-volume external-velocity damping.
- **Why:** a viscous cloud should shorten a jump through accumulated delta-v, not erase the input
  frame that began it. Retaining the two velocity channels also keeps wind and knockback behavior
  composable.

### Air jumps need coyote time, not just an on-floor refresh (v0.2.0)
- **Symptom:** a 1-jump character (`MaxJumps = 1`, e.g. Pomegraknight) could jump at any
  point during a fall, not just right at the edge — because `_jumpsRemaining` only reset
  on `IsOnFloor()` and only decremented when a jump was actually pressed. Walking off a
  ledge without jumping left the single jump charge sitting unused indefinitely, so it
  could be spent airborne like a free double-jump/tornado-kick.
- **Rule:** track `_airborneTimer` since leaving a surface. Within `CoyoteTime` (0.2s) a
  jump still works normally (edge jump preserved). If that window elapses **without** a
  manual jump (`_jumpedSinceGrounded` stays false), forfeit one jump charge once
  (`_coyoteConsumed` guards against repeating it). Touching ground/platform or entering an active
  SoftVolume
  calls `RefreshJumps()` which resets all three fields. This makes `MaxJumps` mean "jumps
  before your foot has been off a surface for a beat," not "jumps since the last button
  press," so multi-jump characters keep their real air jumps while 1-jump characters can't
  jump mid-air past the grace window.
