# Writing headless checks: Time in a check

Part of the `fableland-headless-checks` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### A hover can be held and checked headless — a caveat (v0.22.11, the `hub` agent's revision, the `game-start` session: RecruitShelterCheck)

- **A hover can be held and checked headless** (`fableland-headless-checks`). Push an `InputEventMouseMotion` into
  the viewport at the control's centre: `mouse_entered` fires and `IsHovered()` answers on the next frame; push it
  on every frame waited (v0.13.5: in a window the real cursor takes a single push back). Move the cursor off when
  done, or the next section starts with a control still hovered. `HoverAt` / `HoverOn` in
  `RecruitShelterCheck.Hub.cs`.

### The room being left still answers, and nothing is on screen headless — two caveats (v0.22.10, the `hub` agent of the `game-start` session: RecruitShelterCheck)

- **`SceneIs<ShelterController>` answers with the room being left** (`fableland-headless-checks`, timing). A
  scene swap is deferred: a second `BeginAdventure` into a shelter from inside a shelter is answered by the old
  room for a frame. Go by the map between two visits (`BackToTheMap`), as the arena helper waits for an arena
  that is not the last one.
- **Nothing is on screen in a headless run, so a `VisibleOnScreenEnabler2D` never enables** (`fableland-headless-checks`,
  timing; `fableland-feedback-vfx-audio`). The cost sign's clock stays at 0 headless: a headless check asserts
  the sign's state (worn, pale, its dust for a setting), never its motion. And today's rooms are less than two
  screens wide, so no walk takes a station off the screen: the windowed check lifts the campfire 200 m up to see
  the sign stop, and puts it back.

### A rule decided at the top of a tick, and a moving volume over a floor — two caveats (v0.22.9, the `groundpoint` agent of the `game-start` session: OverlapRuleCheck)

- **A rule decided at the top of a body's tick can be predicted tick by tick.** Record,
  right after the `physics_frame` signal (before any node processes), the body's ground point, the volume where it is
  put, and whether the engine already names it near (`SoftVolumesNear`); compare with what the body decided after the
  tick. The engine's own overlap arrives a tick after a move or a teleport.
- **A moving volume leaves the air over a floor later than the floor.** *Symptom:* a body
  let go 0.5 m over the balcony "between sails" fell through a sail's trailing edge still in the air above, was in the
  sail and floated down through the balcony. *Rule:* pick the moment from the whole path's geometry, not the spot on
  the floor.

### An Area's enter event lands after the move — a caveat (v0.22.7, the `overlap` agent of the `game-start` session: the boat's deck in the sea)

- **An Area's enter event lands after the move: a reader sees the volume before the next
  tick's rule does.** *Symptom:* with the rule on, the probe still read "in the sea" for one sample per bob on the
  boat's deck. *Rule:* decide in `EnterSoftVolume` too (`OverlapRule.Admit`), before the crossing cue. *Why:*
  `body_entered` fires in the physics flush, after `_PhysicsProcess`; the next tick's rule comes too late for anything
  read in between (a frame's feedback state, a cue).

### A press and its blow share a frame; the clock ticks later — a caveat (v0.22.5, the `boss` agent of the `game-start` session: `BossAggressionMeter`)

- **A blow the kit lands on the press comes before the next physics tick** (`fableland-headless-checks`). *Symptom:*
  the first run counted every one of the Ferryman's sweeps and some of Pomegraknight's cuts "inside an opening". The
  brain presses in `_Process`, the body swings in the same frame, and the meter only marked the attack at its next
  `_PhysicsProcess`. *Rule:* a measure that a press starts marks it at the press (`BossAggressionMeter.Pressed` sets
  `AttackOpen`). *Why:* decisions and kits run in process frames, clocks in physics ticks; at the checks' 8× several
  ticks can pass between frames, and none between a press and its blow.

### The launch tick's rise, and a build under a running check — two caveats (v0.22.4, the `feel` and `vines` agents of the `game-start` session)

- **`fableland-headless-checks` (timing), v0.22.4 — the launch tick's rise includes the floor's contact margin.**
  *Symptom:* the new "every tick of a held rise is plain gravity" read 1.06 g on the second tick of a jump: the launch
  tick moved the feet 34.20 px for a launch of 34.13 px (2048 px/s for a sixtieth of a second). *Rule:* a probe that reads
  a per-tick deceleration from positions takes the launch tick's speed from the body (`Velocity`), or starts on the tick
  after; heights are not hurt (0.07 px). *Why:* a body at rest on a floor sits inside the slide's safe margin; the slide
  that lifts it off gives that gap back on the same tick, and a 0.07 px step is 4 px/s of speed, 246 px/s² of change.
- **Do not rebuild while a check runs.** The assembly on disk changes under a run that is still starting scenes. (A
  dev-only rebuild overlapped one RunWalkCheck here; every check was run again afterwards, with nothing built meanwhile.)

### A headless run never sends a render signal — and a check must fail on a broken build, not hang on it (v0.22.0, the `game-start` session)

- **Symptom:** HudCheck's new fight section printed nothing: no result line, no FAIL, the log ending after the
  section before it. It was first written up as "the process was gone". It was not: the process was still alive
  hours later, waiting on `await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePreDraw)`.
- **Rule:** in a check that must run headless, wait on `SceneTree.ProcessFrame` or `PhysicsFrame` only. The
  `RenderingServer`'s `FramePreDraw` and `FramePostDraw` belong to a windowed capture (`fableland-dev-tooling`).
  When a check gives no result line, look for its process (`pgrep -fl Godot`) before guessing at a crash, and stop
  only the process you started, by its id: `--path .` reads the same in every worktree, so a pattern would also stop
  another session's run.
- **Why:** `--headless` runs a dummy renderer that draws no frame, so the signals are never emitted; nothing times
  the wait out.
- **Symptom (the same day, from a mutant):** with the ship's free enchantment made never to run out, GameStartCheck
  span for ever in `while (run.EnchantIsFree) run.TryEnchantPossession(…)`: the mutant was neither caught nor
  missed, the run just never ended.
- **Rule:** every loop in a check has a bound, and what it counted is asserted. A runner gives each check a time
  limit and reports a run that hit it as its own verdict.
- **Why:** a check is run against broken builds on purpose (mutants) and by accident (a regression): the broken
  rule is exactly the one a `while` was trusting.

### A body a probe moves is still at its old place for an Area2D until a physics tick — one caveat (v0.21.4, the `realm-bosses` session)

- **Symptom:** BOSS Cleopastar's Decree probe saw her resting star burst before she cast anything. The probe had made
  the player untouchable (their Player layer bit cleared), set them down 8 m from the star (`StandAt`) and given the
  bit back in the same frame: the star's trigger, an `Area2D`, saw the player at the place the physics server still
  had for them, inside its 2 m, and went off.
- **Rule:** after moving a body that a probe has hidden from triggers, wait two physics ticks before showing it again
  (`StandAt`, `await Ticks(2)`, then `Untouchable(player, false)`).
- **Why:** a `GlobalPosition` write reaches the physics server's copy of the body at the next physics step; overlaps
  are computed from that copy, so a layer restored first is tested at the old place.

### The soul and the spawner's third kind — three caveats (v0.17.9, the `kh-souls` session, landed)

> Part of a mixed section: the rest of its caveats are in `fableland-foes-bosses`.

- **An arena mission ticks in `_Process`: a check that waits physics ticks under a speed-up may wait no frame at all**
  (found in SoulCheck; a cousin of v0.15.16's). Symptom: "a used-up soul is owed to its wave" failed one run in two: the
  check waited three physics ticks for the owed foe, saw none, killed the wave, and the owed foe arrived after. A
  fighter's 1 s stun, timed in physics ticks, read 0.95 s. Rule: wait for the state (`Until(…)`), never a count of ticks,
  for anything `_Process` does (the mission's Tick, a fighter's timers); time a `_Process` timer in process deltas and
  allow two frames. Why: at 8× the engine runs up to eight physics steps a frame, so a few physics ticks can pass with no
  `_Process` between them.

### The Kingdom of Horror's obstacles — five caveats (v0.17.8, the `kh-vines` session, landed; the owner's "obstacles" brief)

> Part of a mixed section: the rest of its caveats are in `fableland-foes-bosses`, `fableland-map-editor-objects`.

- **A status read the tick after the hit is already bitten, under a check's speed-up.** Symptom: ObstacleCheck read a
  fighter's stun as 0.24 s after a 0.3 s touch. Rule: read a timer a hit sets inside `CueBus.HitLanded`, as the hit
  lands. Why: with `TimeScale` 8 a process frame's delta is eight ticks' worth, and the stun runs down before the probe's
  next look.
- **A shot that burst is freed a quarter of a second later.** Symptom: ObstacleCheck threw `ObjectDisposedException`
  reading a `PrisonPumpkin` one second after it burst. Rule: poll a shot every tick and keep what you need while
  `IsInstanceValid`. Why: it fades for 0.25 s after it bursts, then `QueueFree`s.

### Pixolotl's round 3 — five caveats (v0.15.16, the `pixo-rewind` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-foes-bosses`, `fableland-kits-combat`.

- **A probe that counts ticks to something `_Process` does is counting frames.** "In the plant a blow must
  land whole" failed once: the probe pressed Shift, waited two physics ticks and assumed she had planted,
  but a slow main-loop turn runs two physics ticks before her next `_Process` reads the press. Wait for the
  state, never a tick count; when the state is shorter than a long frame (the plant is 0.12 s), act only if it
  was seen, and log when it was not. (A cousin of v0.15.12's cooldown-length caveat.)

### Pixolotl's round 2 — eight caveats (v0.15.12, the `pixo-rewind` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-kits-combat`.

- **A path that lies over itself cannot be checked by "the nearest point along it".** A foe walking a
  4 m pen "moved forward along its path" while going back: the nearest segment was a later pass over
  the same ground. Check a rewound thing against the place the run's own cursor says (`Run.Rewound`).
- **A probe that walks N ticks and expects a distance holds headless and fails in a window.** Set a
  scene out from where the body actually is (read its position after the walk), never from where the
  walk should have taken it.
- **A probe that taps on a cooldown's exact length is a coin flip (the integrator, at the merge).** The
  PumpKing head probe tapped Pump 30 ticks after the last pump — the pump's whole 0.5 s cooldown — and
  failed once in four runs ("he did not pump to 3"): the cooldown ticks in one loop, the pad is read in
  another. Wait for the kit's own ready flag (`PumpReady`) before the tap.

### Cleopastar's round 2 — four caveats (v0.15.11, the `cleo` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-kits-combat`.

- **A probe of a short-lived state must fit inside it.** "She comes out with 5 gliding stars (0)"
  passed and failed by turns: the probe's swim, stroke, laser and refusal took longer than her 3 s
  ride, so she left mid-step and the stars were counted late, 3 m away. Order the presses so each
  lands in the window, assert the state at each press, and count what a moment makes as it is born
  (`NodeAdded`), not by where it is afterwards.
- **A trapped foe takes no shove (checks).** The arrival's throw moved a probe's crab 0 m: the probes
  hold crabs still with a 1 s trap each tick, and `ApplyTrapped` lasts its whole duration. Don't hold
  a body you mean to push.
- **A timed object in a capture or probe can expire before the scripted press.** The sun's 8 s ran
  out while a capture waited, and it flared in place instead of flying. Script the press inside the life.

### The v0.15 review — six caveats (v0.15.8, the integrator, from two read-only reviews of v0.15.2–v0.15.5)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-kits-combat`, `fableland-units-physics`.

- **A single worst tick is at the mercy of the machine.** The tape's cost probe failed once with a
  1623 µs worst rewinding tick against a 1500 µs margin, where 125–167 µs is usual. It now holds the
  worst tick to T40's 4000 µs gameplay frame budget and still prints the measured figures.

### Cleopastar's v0.15 pass — seven caveats (v0.15.5, the `cleo` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-kits-combat`, `fableland-sub-realms`, `fableland-units-physics`.

- **Two taps a process frame apart are one hold on a `VirtualPad`.** The second Q of a probe never
  fired: `JustPressed` is now-and-not-was, and with no process frame between the taps the second
  frame's "was" is already true. Let the pad see a release (a few ticks) between taps of one button.

### Pixolotl's v0.15 pass — eight caveats (v0.15.4, the `pixo` session and the integrator, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-godot-csharp`, `fableland-kits-combat`.

- **A probe that sets a body down from a height must count from its landing (v0.15.4, the
  integrator).**
  - *Symptom:* with Pixolotl's pass merged, the boss check failed every run with "climbing the tile
    slope the player left the floor on 2–13 of 353 ticks (a joint between blocks?)". No joint was to
    blame: the fight's player is the arena's Pixolotl, set down beside the slope's foot at the
    height she stood (up to ~16 m above it); she landed on a ledge, drifted off it and fell onto the
    slope inside the counted stretch. At 10 m/s with full gravity she had happened to land just
    before it; at 7 m/s with her floating fall she had not.
  - *Rule:* count from the first tick the feet are on the surface under test, and time the walk
    over the distance actually walked; assert the count began early enough to mean something.
  - *Why:* a probe's premise (here, "she is walking on the slope") must be read from the state,
    not assumed from a fixed wait — and a kit's speed or gravity change moves every such wait.
- **`IsOnFloor()` right after a teleport still says where the body stood.** A wait "until on the
  floor" that starts the same tick as `GlobalPosition = …` exits at once. Tick first (the flag is
  set by `MoveAndSlide`), then wait.
- **Under the headless speed-up a tapped button is read a frame later — wait for frames, not
  ticks.** The ult stage passed twice, then failed ("the ring was not spent") on an unchanged path:
  it tapped Ult and judged 3 physics ticks later. Wait on the outcome (`Until(...)`) or on
  `SceneTree.ProcessFrame` (the v0.15.2 rule).

### PumpKing's v0.15 pass — eight caveats (v0.15.3, the `pumpking` session and the integrator, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-foes-bosses`.

- **Merging two kits made a 20-tick wait flaky (v0.15.3, the integrator).** *Symptom:* on the tree
  with Pomegraknight's and PumpKing's passes, the boss check failed once in three with "prison takes
  sides: a silenced player's basic attack must still swing"; each branch alone had passed. *Rule:*
  the probe now waits two process frames after the tap, then up to 30 ticks for the swing (the
  v0.15.2 rule about taps). *Why:* the probe tapped Attack and allowed only 20 physics ticks; a kit
  reads its buttons in `_Process`, so how many ticks pass first depends on the load.
- **A probe that sets a projectile down touching the floor tests the floor.**
  - *Symptom:* once his head burst on its first contact, the probes that "set it down rolling at
    rest height" toward a target measured only the blast: FeedbackCheck saw 1 hit of 2, the boss
    check's crab took 50 not 80, and the camera shake was read after it had decayed.
  - *Rule:* throw a contact projectile in the air at its target (2 m off, 0.3 m up, at its real
    speed). *Why:* a probe's launch is part of its premise; a rule that changes what the first
    touch does changes which touch comes first.
- **A count reset by the event you wait for must be sampled going into each tick.** "Pumps before
  the throw" read 0: the probe sampled `PumpStacks` after waiting, and the throw resets the stacks.
  Sample at the top of each tick and keep the last value before the event; the event and the reset
  are the same tick.
- **A VirtualPad nobody steps presses nothing.** A capture tool tapped Attack and Shift and nothing
  happened. Whoever owns a pad calls `StepProcess()` / `StepPhysics()` every frame before the body
  reads it (a parent processes before its children), as the checks and `BossBrain` do: `Tap` only
  queues; the step turns it into a press.
- **A capture that presses once can lose its premise to a stun.** A crab stunned him as Shift was
  tapped and the "soul" frames showed him walking with his head on. Press until the kit's state says
  it took (`SoulCommitted`, `HasLiveHead`), then time the frames from that tick; keep stray foes
  away (a press in a stun is lost, v0.12.11).
- **A kit rule that makes a state unreachable retires its probes, not their asserts.** An invincible
  soul with no windup can never be stunned; the anim check's "stunned soul holds its frame" sections
  became a probe of the new rule (a stun on a soul lands nothing, the soul clip plays on, headless).

### Pomegraknight's v0.15 pass — six caveats (v0.15.2, the `pomo` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-animation`, `fableland-feedback-vfx-audio`, `fableland-realm-art`.

- **A probe that taps and reads within two physics ticks at ×8 misses the kit's read.**
  - *Symptom:* PomeCheck's ult and spin probes failed one run in two.
  - *Rule:* after a `VirtualPad.Tap`, await two `ProcessFrame`s (or wait on the outcome) before
    reading. *Why:* kits read buttons in `_Process`; at the checks' ×8, up to eight physics ticks
    pass per process frame.
- **A moving field misses a still target in a check.** FlowCheck #15 wanted four tornado ticks on
  a dummy; with the box going with her (and a jump) it now wants all five tick cues raised and two
  on the dummy.

### Building the ten VK maps with art, and a tidy editor — five caveats (v0.14.6, the `vk-maps` and `object-library` sessions, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-hud-ui`, `fableland-map-editor-objects`, `fableland-maps`.

- **Checks that time physics fail under load:** the boss check's Black-Prison speed line failed once
  while `MapObjectShots` ran in a window. Run the headless checks alone.

### A pushed mouse loses to the real one in a windowed check — push it every frame you wait (v0.13.5, the title page's check)
- **Symptom:** one windowed run of the page check failed "pointing at the typhoon hovers zone 0",
  the smile at 0.89 and fading: the system's cursor took the hover back during a one-second wait.
- **Rule:** hold a pushed pointer by pushing the same motion each frame (`MainPageCheck.Hover`).
- **Why:** headless has no real mouse, so only a windowed run shows it; in a window the real
  cursor's own motion events keep arriving and win.

### Headless, a check sees a frame every two or three physics ticks (v0.12.30, checks)
- **Symptom:** the first headless run of the new stun probes failed for the wrong reasons
  on the old code: "the frame on show at the hit was not held for the hit-stop (0
  frames)", where a 50 ms hit-stop had ended before one frame was drawn, and "the recovery
  did not run on", read two ticks after the stun ended, before any frame had run.
- **Rule:** in a check that reads what a body shows, sample once per process frame (the
  check node's `_Process`, which runs before its children). Make a hold you want to see
  long enough to span frames (a Heavy hit: about 0.12 s). Read a state on the tick its
  condition flips, never "some ticks later".
- **Why:** at the checks' 6x headless speed a process frame came every two or three
  physics ticks (19 frames in 0.75 s of game time, at 60 ticks a game second). The stun
  timer counts in process frames and the hit-stop in physics ticks.

### A check reading presentation must wait for process frames (v0.12.21, the boss check)
- **Rule:** the checks speed time up eightfold (`PhysicsTicksPerSecond` and `TimeScale` × 8), so
  one process frame can run several physics ticks, and a node that updates in `_Process`
  (`RealmView`: camera limits, windows) may not have run after one physics tick. Await
  `SceneTree.ProcessFrame` (the boss check's `ProcessFrames`) before reading it.

### A release and the body's reaction share a physics frame — a probe counted a jump "during" the prison (v0.12.11, caught in the check)
- **Symptom:** "a silenced crab beside him jumped". It jumped on the tick the prison let go: the
  prison (earlier in the tree) released it, and the crab, later in the same physics frame,
  jumped. The probe read the crab after that frame and the prison's state of the frame before.
- **Rule:** a probe that watches a held body stops on the tick the holder lets go: check the
  holder's state *after* each wait, before reading the body.
- **Why:** the holder and the held body each run their own `_PhysicsProcess` in tree order;
  one frame can contain both "freed" and "acted".

### A virtual pad nobody steps never presses anything (v0.12.11, designed around)
- **Symptom (avoided):** `StillPlayer`'s pad in the boss check is never stepped. It is a pad
  "never pressed" by design, and a tap on it would never land.
- **Rule:** a probe that presses a pad no brain owns registers it with the check, which steps
  it before the stage, as `FlowCheck` and `FeedbackCheck` do. `BossFightCheck` now has
  `_pads`.

### A button tapped on a pad is read on the body's process frame — wait for its effect, not for ticks (v0.12.1, boss check)
- **Symptom:** "Skill2 did not start the Undertow" on one run in three: the check tapped the
  Ferryman's pad and looked two physics ticks later. Skills are read in `_Process`; at the
  checks' 8× physics rate two ticks can pass with no process frame between them.
- **Rule:** after a tap, wait until the effect is visible (bounded), then measure from there.

### A limit that counts real time needs real-time waits in a sped-up check (v0.11.2, feedback check — designed around)
- The flash limiter counts wall-clock seconds, because that is what an eye sees: six full
  flashes per 0.1 s moment, three large ones per second. At 8× a probe's "wait 30 ticks" is
  62 ms of real time — still inside the last flashing moment — so the next probe's flash
  would be tinted by the limiter and read as a bug in the flash. The check waits with
  `RealSeconds(…)` between flashing moments. Anything else that is paced for the player
  rather than for the simulation gets the same treatment.

### Testing a fight headless: what bit, in order (v0.10.11, reference)
- **A crab walks left or right at random** (`BaseFoe.Rng` is unseeded unless a spawner seeds
  it). A probe that rolled a head at a crab passed two runs in three: when the crab walked
  away, the head caught it a few ticks after the probe had stopped looking. Wait for the
  event with a budget (`for … && hp >= before`), never for a fixed count.
- **Set a rolling thing down at rest height.** Dropped from even 4 px it bounces first, and
  a bounce keeps 85%: "a 6 m/s roll ran 4.7 m" was the probe's start, not the physics.
- **A debug arena pauses the tree under its win banner.** Tweens and fades stop with it; a
  check that waits for a beaten boss to fade must unpause first (a real run does not pause).
- **`RunState.ReturnToMap` leaves `CurrentAdventure` set**, so an Arena loaded from the map
  screen is not a debug arena — it replays the last node. Debug staging (the boss page)
  therefore refuses while a run's adventure exists; stage from the title screen.
- **The fight is not frame-deterministic** — abilities, kit timers and the brain run in
  `_Process`. Assert behaviour (did he throw, did it arrive), not timings.
- **A mutation that survives is information.** Removing the side filter from `HostileTo`
  changed nothing, because groups already separate the sides: the check now puts a body in
  the wrong group to prove the filter. Gating a boss's hits on an i-frame timer changed
  nothing either, because nothing arms that timer for a boss — an equivalent mutant, noted.
- **Break every rule of a brain, not a sample — and read WHICH assertion caught it.** The
  first mutation run removed two of BOSS PumpKing's seven rules. Removing the other five
  later showed: "hold perch" and "call back" could be deleted and the check still passed
  (neither had ever been watched working — the fight probe never knocks him off his perch
  or gets behind him), and removing "detonate" was "caught" by `sides: the player's own head
  must not hurt the player`, an assertion about something else entirely. That probe's boss
  had a live brain and was bowling at the player while the probe counted the player's HP, so
  when his head went off moved the damage into the wrong window. Rules: (1) a probe that
  counts HP hit by hit must own every hit — once the decisions under test are over, put the
  brain to sleep (`BossBrain.Sleep()`; not `StandDown()`, which also makes him invincible)
  and let any head already out finish; (2) a rule whose effect another mechanism can also
  produce (a head that bumps into the player hurts them without any rule) needs a stage
  where ONLY the rule can produce it — `ProbeHisRules` puts a wall at the player's shoulder
  for "detonate" and sends the player behind him for "call back" — and must be attributed
  (`BossRule.Starts`), not inferred from the damage; (3) a new rule gets its scenario there
  and is broken once before it ships.
- **A headless check that "hangs" for twelve minutes and then passes: the Mac slept.** On
  battery with nobody at the keyboard macOS drops into maintenance sleep and wakes for
  ~45 s at a time; a run that takes 11 s took 742 s, with a perfect log. Every loop in the
  checks has a tick budget, so they cannot wait forever by construction — when the wall
  clock stalls, look at `pmset -g log | grep -E "Sleep|Wake"` before suspecting the check.

### Measuring physics in a test: enter the physics loop first, and speed time up by ticks, not by delta (v0.10.9, reference)
- **Symptom:** the probe compared a body falling in open air with one falling in a waterfall,
  tick for tick, and reported the waterfall as 15.07 m/s — one tick of gravity (34 px/s)
  more than its 14. The first stage was started from `_Ready`, between frames; every later
  one from inside a `physics_frame` callback, where a body added to the tree already moves in
  *that* tick. The first stage ran one tick behind all the others.
- **Rule:** in an async test that steps physics, `await ToSignal(GetTree(),
  SceneTree.SignalName.PhysicsFrame)` once before the first stage, so every stage starts at
  the same point of a tick. Press input with `Input.ActionPress` right after such an await —
  the body's `_PhysicsProcess` in the same tick then sees `IsActionJustPressed`. Measure
  velocity from positions, not from `Velocity`. To run fast, set
  `Engine.PhysicsTicksPerSecond = 60 × N` **and** `Engine.TimeScale = N`: each tick still
  receives `delta = 1/60` (Godot passes `TimeScale / ticksPerSecond`), so the simulation is
  bit-for-bit the normal one, N times sooner. Restore both afterwards. It all runs headless.
- **Why:** nodes added during the `physics_frame` signal are in the tree before that tick's
  `_PhysicsProcess` pass; nodes added from `_Ready` wait for the next one. An off-by-one tick
  is 34 px/s of gravity — larger than most tolerances worth having.
