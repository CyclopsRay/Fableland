# Writing headless checks: What a check proves

Part of the `fableland-headless-checks` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### A save nests the morning, and "where the player stood" is read before the step — two caveats (v0.22.12, the `lives` agent of the `game-start` session: GameStartCheck, RunWalkCheck)

- **`fableland-headless-checks` (premises) — a save nests the morning: staging an old save strips both.**
  - *Symptom:* GameStartCheck's premise "the old save still names its hearts" failed: the key was gone from the run
    and still in `lastDayCheckpoint`.
  - *Rule:* to stage a save from before a field, remove it from the nested checkpoint too.
- **`fableland-headless-checks` (premises) — "where the player stood" is read before the step.** RunWalkCheck's core
  section read `CurrentNodeId` after `Enter` and expected the return there (the node itself): `BeginAdventure`
  moves the player onto the node. Read the place before entering.

### Commit before a mutation run — a caveat (v0.22.11, the `hub` agent's revision, the `game-start` session)

- **The mutation driver restores with `git checkout -- <file>`: commit before a mutation run**
  (`fableland-headless-checks`, mutation runs). Uncommitted lines of the broken file go with the mutant. (Noticed
  before it bit: the polish of the last hour was in three of the files to be broken.)

### A mutant that changes nothing, and a window freed under the check — two caveats (v0.22.10, the `hub` agent of the `game-start` session: RecruitShelterCheck)

- **A box container's orientation is fixed: a mutant that "turns" an `HBoxContainer` does nothing**
  (`fableland-headless-checks`, premises). Symptom: to break "the slots stand in a row" I set `Vertical = true` on
  the panel's `HBoxContainer`; the check stayed green, 4,996 of 4,996. Godot refuses to change the orientation of
  an `HBoxContainer` or a `VBoxContainer` (an error in the log, and the container stays as it was), so the mutant
  was the original. Rule: a mutant must be seen to change the thing it breaks before its survival means anything;
  to stack a row, build the other container (the field is typed `BoxContainer` for it). Why: a mutation that
  survives is information only if it was a mutation (v0.10.11's rule, from the other side).
- **A window that lets the player go is freed with its room, and a check that then reads it dies of a throw**
  (`fableland-headless-checks`, premises; v0.21.2's caveat again). Symptom: with Done's warning removed the fire
  ended the day at once; the check's next line read the freed panel and the run ended in
  `ObjectDisposedException`, which names no rule. Rule: after pressing something that may close a screen, ask
  `IsInstanceValid` and the current scene first, fail with the rule's own line, and leave the walk.

### A margin no stage visits is not held, and a probe's foe is held from its first tick — two caveats (v0.22.9, the `groundpoint` agent of the `game-start` session: OverlapRuleCheck)

- **A margin no stage visits is not held.** *Symptom:* the mutant "no edge margin" left
  the ground point probes green: every stage moved an edge by round numbers, so on every tick the point was exactly on
  the edge or a whole step past the margin. *Rule:* a tolerance gets a stage that parks the point inside it (a volume's
  edge moved 0.6 × the margin past the point and held), and the mutant that removes it is run.
- **A crab left alone while a probe sets it down walks off its spot.** *Symptom:* the
  crab "stood 0.77 s" of a 1.43 s gap; it had walked 1 m while landing. *Rule:* hold a probe's foe from its first tick
  (`ApplyTrapped` in the set-down too), and assert where it came to rest.

### A probe foe wanders, a premise is read before its event, and a gap is measured before it is waited for — three caveats (v0.22.7, the `tsunami` and `overlap` agents of the `game-start` session)

- **A probe foe left alone wanders into the map's hazards.** Symptom: the check's crab
  walked west into Sunset Beach's campfire and burned before the wave came. Rule: freeze a target foe
  (`SetPhysicsProcess(false)`): its hit intake still runs and its `HitCue` still reports the shove. And **read a
  premise only while the event has not happened**: "the event was quiet before it fired" read `Quiet` on the tick it
  fired (the trigger disarmed by the fire) and failed on a healthy build.
- **A probe that waits for "a moment the balcony is free" may wait for ever: measure the
  geometry first.** *Symptom:* the first probe found no moment when a fighter's box on the balcony was out of every
  sail. *Rule:* compute the share of time a spot is covered before staging around a gap (`FreeBeforeASail` was
  replaced by a stage set down with the rule off). *Why:* the sails cover the balcony's middle all the time.

### A sample taken inside a loop is a premise: assert that it was taken — a caveat (v0.22.6, the `yard` agent of the `game-start` session: LiquidCheck's state hashes)

- **`fableland-headless-checks`: a sample taken inside a loop is a premise; assert that it was taken.** Symptom:
  LiquidCheck hashed the yard's state at 5, 15 and 25 s inside the loop that ends when the floor is capped. The
  rebuilt yard caps at 22.9 s, so the third hash was never taken, and a 0 was compared with a real hash: the check said
  "the same seed does not run the same twice", which was false. Rule: count the samples and assert the count, and put
  the instants inside the phase they measure. Why: a check that compares what it did not measure reports the wrong
  fault.

### Hold a dial to what it governs, and give a probe's helper no default for what it varies — two caveats (v0.22.5, the `boss` agent of the `game-start` session: BossAggressionCheck)

- **"Openings longer at a lower setting" is not a rule for every kit** (`fableland-headless-checks`). *Symptom:* the
  check's first run failed Pixolotl: 2.6 s openings at 0.2, 6.8 s at 1 — at the top she empties her bubble pool in
  three quick volleys and waits for it. *Rule:* hold the dial to what it governs (attack share, attacks a minute, the
  shortest opening against the rest at a burst of 1), not to a mean the kit's own limits can turn over.
- **A helper's default parameter hid a missing argument** (`fableland-headless-checks`). The fielded probe's
  `SpawnBoss(…, foeLevel = 1)` was called without the case's foe level and failed four cases by exactly the day's
  part: the check was wrong, not the game. Give a probe helper no default for what the probe varies.

### A few seeds are not a distribution, and a check's foe is a specimen — two caveats (v0.22.4, the `vines` and `feel` agents of the `game-start` session)

- **Twenty-four seeds are not a distribution.** Symptom: the family's zone probe dealt 17 great vines of 66 pieces
  against a weight of 2 in 16, and looked like a biased dealer. 4000 seeds gave 2059 : 2041 : 2668 : 1367 : 2559, the
  weights. Rule: before chasing a bias seen in a check's line, tally a few thousand seeds in a scratch run; a check
  asserts what must hold in every seed (it fits, it is in its span, the same seed deals the same) and that each kind
  appears, never a mix.
- **A foe a check places is its kind's; only a dealer varies a foe** (`fableland-foes-bosses`, v0.22.4, "a random trait
  dealt to foes is the dealer's call"). A check that measures a placed foe reads the file's numbers; a check of the
  variety asks the spawner, or calls `Vary()` itself on a seeded foe.

### A premise that is already true proves nothing — and "far from the goal" holds only for a goal that stays (v0.22.0, GameStartCheck and the goal marks)

- **Symptom:** the mutant "marks are handed over during the countdown" left TestingCheck green. The line "the HUD
  holds no mark before the countdown ends" was asserted the moment the arena existed, before a single frame had
  pushed anything to the HUD: true on any build.
- **Rule:** "nothing happens while X" is asserted after time has passed inside X, with the premise that X still holds
  and that the thing could have happened (six frames into the countdown, the countdown still running, the mission
  already knowing its goal). The arena says so through a read-only `CountdownOver`.
- **Symptom:** the mutant "the ship counts as part of the island's shape" left GameStartCheck green: the check
  compared the island's model during the landing, and the map only asks for the model when its scene is made.
- **Rule:** assert a cache where it is read. The island is asked for by the next map scene, so the check holds the
  model the next map shows (`MapController.IslandShown`), not a static that nothing has touched yet.
- **Symptom:** the mutant "the run is not written before a fight" left GameStartCheck green. Its promise read "quit
  unfinished, the slot holds the run from before the step": but the ship's own saves (the landing, the chest, the
  altar) had written that very state a moment earlier, so the slot held it with or without the write.
- **Rule:** before asserting "X was written", make the state differ from what is already there: the check spends a
  point of stamina unsaved, then steps into the fight and looks for that number in the slot. The same for the fight
  entered through `BeginAdventure` alone.
- **Why:** a check proves a write only if the thing written could not have been there otherwise.
- **Symptom:** "60 m from the goal no pointer points back at it" failed for a Slaughter wave only: the wave's last
  foes had come after the fighter and were back on the screen within the frames the probe held him away.
- **Rule:** choose the premise by what the thing is. For a goal that stays (cores, the core to defend, objectives)
  move the fighter away and hold him; for one that moves by itself, assert at the instant (as many pointers as marks
  off the screen) and do not wait.
- **A thing the mission knows is found in the check by walking the arena**, not by asking the mission: the marks of
  a Collection are compared with the `WonderCorePickup` nodes in the tree, a Destroy's with its `DestroyObjective`s.
  Asking the mission for both sides would compare a list with itself.

### A mutant killed by a throw is not a kill you can read, and four more from walking a map for real (v0.21.2, `ForegroundCheck`'s thirty-nine)

- **Symptom:** the mutant "the root carries no shade" died with `the check threw: IndexOutOfRangeException`: the
  probe indexed `VertexColors[i]` before asking how many there were. The run counted a kill, but its line said
  nothing about the promise, and every probe after it in that run was skipped.
- **Rule:** read each mutant's FAIL line, not the count: it must name the promise the mutant broke. A probe that
  indexes, casts or dereferences something a mutant can remove asks first, and counts the absence as the failure.
- **Why:** a throw ends the whole check, so one broken premise hides every other result of that run — the same
  shape as v0.21.1's null `Objects` on made-up ground.
- **Also:** a slope's line is read 0.01 px inside its solid, so a slope's foot or top is 0.005 px off its row.
  Compare built boxes with a tolerance (`(size − want).Length() < 0.5`), never `IsEqualApprox`.
- **A picture with a frozen body proves nothing about bodies; walk the thing, and walk it BACK.** Three captures of
  the new hill looked finished. A live fighter then (a) floated over the slopes (its box rides on a corner) and
  (b) could not climb the east slope from its foot (a turned cart's one-way bed is a wall from below) — and (b)
  only showed on the way back: walking down, the cart let it through. Rule: what a map promises a body gets a
  probe with a real body on the map's own collision, in both directions (`ForegroundCheck.ProbeWalk`), and a look
  with a live one (`MapScreenshot -- --walk=east`).
- **A data mutant runs on whatever was BUILT last.** The harness put each mutated source file back but did not
  rebuild, so the map and art mutants that followed a code mutant ran on that code mutant's assembly: "a cypress
  turned on the plateau" also reported the symptom of the mutant before it (the picture lowered twice as far).
  Their own FAIL lines were there too, so the kills stood — but a data mutant that only the stale code killed
  would have counted. Rule: rebuild clean after the code mutants, before the first map or art mutant, and end the
  run with the clean tree checked more than once.
- **An AI's choice is not a premise.** "The crab climbs from its nest" passed, then failed on the clean tree: a crab
  that sees nobody patrols either way, and the fighter was out of its sight (8 m by 3 m: a slope takes a body out
  of the 3 m in six metres). The probe now asks what the map promises a crab — it stands on the slope, drawn on
  its line, and walks it — and leaves "which way" to the foe's own checks; that a box can CLIMB is the fighter's
  walk. Run a new timing probe several times before believing it (eight of eight here).
- **A probe's drop point is part of the map.** "The cart's bed holds a body" landed on the hut's roof one run in
  two: the body was let go 5 m up, over a one-way roof that crosses the cart's place. Set a body down just over
  the thing it is to stand on, give it a few ticks to forget the floor it left (`IsOnFloor` is the last tick's),
  then wait for the floor.
- **A pad is stepped by whoever owns it.** The walk's first run reported "0 ticks on the slope": a `VirtualPad`
  that nobody steps never presents a held button (`StepProcess` / `StepPhysics`, once per loop, in the owner's
  `_Process` / `_PhysicsProcess` — a parent, so it runs before the body that reads it).
- **Also:** a probe that asks "is the ground's own art gone from under the faces" through the plan's own `Hides`
  cannot see a plan that hides nothing (mutant R22 was killed by the rule's probe on made-up ground, not by the
  built map). When a built probe leans on the plan's answer, hold that answer on made-up ground as well.

### Made-up ground at a rule's edge finds what the shipped maps pass by luck; three small traps (v0.21.1, `ForegroundCheck`)

- **Probe a rule at its numbers, not only on shipped maps.** The walking line is "the lowest level four dry columns
  share". The shipped beach's slope has a first step three columns wide, so every check on it passed; the probe on
  made-up ground used four, and the line fell onto the hidden step (the maps skill has the fix, v0.21.1). Write the
  probe with the rule's own threshold in it.
- **An unset shader parameter reads back as Nil, and `Nil.AsSingle()` is 0.** "The veil is 0" must ask for the type
  as well (`VariantType == Variant.Type.Float`), and "nothing veils it" is `Variant.Type.Nil`; otherwise the mutant
  that never sets the parameter survives.
- **`Mathf.IsEqualApprox` is relative (about a millionth of the value).** A height read 0.01 px inside a polygon's
  corner is "not equal" to 640. Compare pixels with a tolerance the check names (0.05 px).
- **A mutation run rewrites source files and writes them back.** While it runs, edit nothing it touches (the docs are
  safe): its restore would undo the edit, or the edit would be tested as part of a mutant. Twenty-six mutants for
  this revision (twenty-one code changes, three edited map files, two repainted pictures), all killed.

### A check written for a rule finds the rule's breaches the day it is written; a headless check reads pictures as files (v0.21.0, `ForegroundCheck`)

- The foreground's check failed on its first run on three real things nobody had seen in the captures: a clear top
  row on four faces, a foam strip over the harbour's water, and its own wrong path for a liquid's file. Rule: write
  the check as soon as the rule is stated, before the looks are called done.
- **A headless run has no texture data.** A picture's painted box or its clear pixels are read from the source file
  (`Image.LoadFromFile(ProjectSettings.GlobalizePath(resPath))`), not from the loaded texture.
- Twelve mutants (five edited map files, seven code changes) were all killed; each code mutant was written back,
  not restored from a copy, as the caveat below asks.

### A mutant put back from a backup keeps its old date, so the build skips it; and a data mutant runs on the last build (v0.20.2, the lab check's mutation run)

- **Symptom:** twelve mutants against `LiquidLabCheck`, then the check on the restored code: red, "the liquid
  surface's body pass does not compile", four runs in a row. The sources were whole. A mutant in a JSON file had also
  failed an assertion about splashes that it could not touch, which looked like a flaky probe.
- **Cause:** the script restored each file with `shutil.move(backup, file)`, which brings back the backup's OLD
  modification time. `dotnet build` is incremental: nothing looked newer than the assembly, so the "restored" build
  compiled nothing and the last C# mutant stayed in it. And a JSON mutant needs no build, so the script ran it on
  whatever was built last: the C# mutant before it.
- **Rule:** restore a mutated source by writing its text back (a new date), or build with `--no-incremental` after
  restoring; rebuild before every data-only mutant; and finish a mutation run with a clean build and a green run of
  the unmutated check. This is v0.12.30's caveat ("a C# break put back in its file still runs until the next
  build") with the reason the next build may not happen.
- **Also:** a mutant that survives may be equal to the real code on that stage. "The drain ignores what a pool
  started with" survived because the lab's pour and its drain move the same amount a tick, so the last step never
  overshot; the probe now pours an amount that is not a whole number of steps.

### BOSS Pixolotl's escape — one caveat (v0.19.3, the `realm-bosses` session)

- **A gap a probe sets on a moving boss is not the gap its brain decides on.** Symptom: the escape probe set the player
  2.5 m ahead of her while she walked at them, so that RANIBOBER would carry her away. She trapped them in place
  instead: by her next decision (up to 0.15 s later, at 5.6 m/s) the walk she was holding had closed the gap to 1.7 m,
  inside her arrival's square. Rule: stage a distance only on a boss that is standing (wait for its standing rule and
  a still body), or allow a decision's travel in the distance you set. Why: a brain decides every `DecisionSeconds`, and
  the buttons it held keep moving the body until then; the probe's placing lands at a random point between two
  decisions.

### The Hollow Yard to the owner's sketch — six caveats (v0.17.27, the `kh-art` session: plants as platforms, the mechanism dragon)

> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-map-editor-objects`, `fableland-maps`, `fableland-realm-art`.

- **A body laid inside a solid in the frame that solid is switched off is pushed out of it first.** Symptom: the
  check's fighter, put on the tree's root right after `CutDown`, stood 1.75 m beside the trunk and was never carried
  ("the tree carries 0.00 m"). The trunk's shape is disabled deferred; the new body was resolved against it once. Rule:
  after a cut (or any deferred disable) a check waits before it lays a body where the solid stood.

### Map objects, rule zones and the editor — seven caveats (v0.16.11, the owner's v0.17 brief)
> Part of a mixed section: the rest of its caveats are in `fableland-map-editor-objects`.

- **A teleported fighter keeps its own vertical speed.** Symptom: a probe dropped a body 0.1 m above the stall's
  counter and measured a 14.7 m throw — the body was still rising from the previous probe's springboard (its intent
  velocity survives `GlobalPosition` and `Velocity = 0`) and flew up through the roof's one-way, landing on it. Rule:
  between drops, let the body land on open floor first (`ProbeWallsAndFountain.Rise`). Why: `CharacterController`
  keeps `_intentVel` and `_externalVel` apart and rebuilds `Velocity` from them every tick.
- **An open dialog takes the keys.** Symptom: twelve object-editor steps failed at once — the check had opened the
  effect-area painter (an `AcceptDialog`) and never closed it, so every key after it (O, M) went to the dialog and the
  brush stayed in hand. Rule: a check that opens a dialog closes it (`MapEditor.CloseEffectPainter`) before pressing keys.
  Why: an exclusive popup window receives the input `Input.ParseInputEvent` sends.
- **A string the rule forbids can hide in a comment.** The generic E icon's own comment named the SVG text element it
  avoids, and the label rule (a substring test) failed it. Write comments that describe the rule without spelling the
  forbidden token, or parse the file instead of searching it.

### PumpKing's round 2 — six caveats (v0.15.10, the `pumpking` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-animation`, `fableland-foes-bosses`, `fableland-kits-combat`, `fableland-units-physics`.

- **`IsOnFloor()` is the last move's answer.** A player teleported into the air read "on the floor"
  and the fight probe measured from mid-air (v0.15.4's slope-probe failure was the same). After
  moving a body, let it tick before asking.
- **A held jump is not a tap.** Tapping `jump` for one tick gives a hop too low for a 4 m riser; a
  probe that climbs holds it (14 ticks) for a full jump.

### Pixolotl's Shift as a tape of the field — eight caveats (v0.15.6, the `pixo-rewind` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-godot-csharp`, `fableland-kits-combat`, `fableland-sub-realms`.

- **A probe that puts a body back "exactly" must not have spawned it inside the floor.** "She
  stopped 0.3 m from where she showed up": the stage's spawn height suits Pomegraknight's shape and
  left Pixolotl a few pixels in the floor; her arrival moves her to the nearest free spot. The
  probe spawns her in open air.
- **A probe that states its premise fails by name when another kit changes the world under it.**
  After merging pixo the boss check said "the probe's blow took 0 HP (its premise)": the probe marks
  her show-up with `NotifySwitchedIn()`, and since v0.15.4 a Tab arrival wraps her in a bubble that
  swallows the first hit. The probe now lands two blows; without its premise line the heal check
  would have passed on 0 HP lost.

### The map editor's Objects mode, the collider studio and moving parts — ten caveats (v0.14.3, the `map-objects` session's phases 2–5, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-godot-csharp`, `fableland-hud-ui`, `fableland-map-editor-objects`, `fableland-realm-art`.

- **Synthetic mouse events do not reach the GUI in a headless run** (keys do): a scripted click
  through `Viewport.PushInput` or `Input.ParseInputEvent` never reached the canvas. Rule: a headless
  check drives a Control by calling its `_GuiInput` with local positions, and the Control reads the
  cursor from the events it gets (`GridView.MouseWorld`), never `GetLocalMousePosition()`. Why: a
  headless display server has no OS cursor.
- **A carry probe must start where the moving thing is now:** after a 10 s probe the sails had
  turned 200° and the "up-right" sail pointed into the tower; pick the piece by its current pose.

### Read a probe's premise from the state, not from what the probe tests (v0.12.30, checks)
- **Symptom:** the probe "a soul begun in the loop holds a frame of its own" found the soul's
  start by the first frame showing the `soul` clip. A deliberate break that kept the loop's
  frame on show moved that first frame past the stun, so the break failed the probe's
  premise ("the soul did not begin inside the loop"), not the assertion it was written for.
- **Rule:** find the moment from the kit's state (`CurrentState == Soul`, sampled in the same
  frames as the looks), and assert the clip on its own line.
- **Why:** a premise read from the presentation moves with the bug it is there to catch
  (compare v0.12.24's "A probe must hold its premise").

### A C# break put back in its file still runs until the next build (v0.12.30, tooling)
- **Symptom:** a scratch break script restored each `.cs` file after its break and built
  once at the end. Every scene break after a C# break ran on the broken assembly, and all
  six failed one probe they had nothing to do with.
- **Rule:** after restoring a `.cs` file, build before the next run.
- **Why:** Godot runs the last built assembly, not the source on disk.

### A probe must hold its premise, and ask it on the tick — a crab shoved PumpKing out of his own prison in 1 run of 120 (v0.12.24, the boss check; found at a landing that added no code)
- **Symptom:** `BossFightCheck` failed once in six whole runs with "black prison on foes: a crab
  outside turned on a player who was in another world". Run alone 120 times, the probe failed
  once. PumpKing stands still in it; the level-6 crab caught in the prison with him strikes him,
  and five blows usually carry him from 14.0 m to 16.1 m from the patch's anchor. In the failing
  run three blows carried him past 16.9 m — the exit border plus his own radius — at tick 140,
  and the watcher outside saw him at tick 180. He was back on the battlefield, so the watcher
  was right; the probe read "aggroed while the prison stands" as "aggroed while he is in another
  world".
- **Rule:** when a probe asserts something *while a condition holds*: hold the condition (its
  PumpKing takes no shove — `SetKnockbackTakenScale("probe.no_shove", 0f)`, beside its
  `probe.no_stun`); ask the condition on the tick the assertion reads (`In(prison, king)`); and
  assert the premise by name ("left his prison before it ended"), so a broken premise fails as
  itself. To find a rare failure, run the one probe in a loop from a temporary line in `_Ready`
  (120 runs of it take two minutes; the whole check takes two minutes once). After the fix:
  120 of 120, and the check counts 298.
- **Why:** the prison's pumpkins fall at random on purpose (`BlackPrison.Rng` is seeded only in
  the pumpkin probe), each one that stuns the crab re-times its blows, and the border is not a
  wall. Every number involved is the same in metres as before the 64 px/m change, so the change
  is not thought to be the cause; the older tree was not run 120 times to measure it.
- **In the game, left as it is:** a foe caught with PumpKing can shove him out of his own prison
  — the rule as written (whoever crosses the border leaves). The owner's to judge.

### A press made while stunned is lost — a mutant survived because the probe's PumpKing was stunned (v0.12.11, found by the mutation run)
- **Symptom:** "the recast twice" survived. The probe pressed Q once more after the blink and
  saw no second blink. With the mutant, the press should have opened a second mouth.
- **Cause:** the blink lands him beside the penned crab. Its body blow stuns him for 0.25 s,
  and a stunned body does not read buttons (`HandleAbilities` runs only when not `Frozen`). A
  `JustPressed` lasts one frame, so the press was simply gone and the assertion was vacuous.
- **Rule:** when a probe presses a button on a body that something can hit, take its stuns away
  (`SetStunTakenScale("probe.…", 0)`, a poise source). Press more than once, and count the cue
  the press raises (`ult.recast`), not only the effect.
- **Why:** "nothing happened" passes for two reasons: the rule held, or the press never arrived.
  Only the cue of the press tells them apart.

### A lookup's check must ask for "none" as well as for each hit (v0.12.9, recruit check)
- **Symptom:** a mutation that let the nearest station answer from anywhere (reach ignored)
  survived: walking past the stations in order still met each one in order.
- **Rule:** when a check tests a lookup, also stand somewhere it must answer nothing (the
  shelter's arrival point is out of every station's reach).

### Two mutations in one batch can hide each other (v0.12.9, recruit check)
- **Symptom:** "a party of one shows a Switch slot" looked caught — but in that batch "a run
  starts with five" also ran, so the party was three and the slot showed anyway.
- **Rule:** batch only mutations whose preconditions are independent; rerun any whose catching
  line could have been tripped by another one, alone. (It was caught alone.)

### A blow big enough to set a boss's HP in a check also stuns it (v0.12.1, boss check)
- **Symptom:** the Asura's flurry was "0 arms" — the check had just knocked off 49 % of its HP
  and tapped Attack two ticks later, inside the stun that blow earned.
- **Rule:** wait out the stun (≈ 45 ticks) before pressing a boss's buttons after a big hit.

### Compare cooldowns by their start, not by what is left (v0.12.0, zone-6 check)
- **Symptom:** PumpKing's 0.5 s Pump read 0.57 / 0.45 s left after four ticks — ×1.27, not the
  seal's ×1.25 — because both had run the same 0.07 s.
- **Rule:** assert the max's ratio and that both have run equally long (max − left equal); a
  ratio of remaining times is not scale-invariant.

### State a check removes by hand must go through its owner (v0.11.7, audio check)
- **Symptom:** "the realm's bank was not warmed on arena.enter", and every engine probe after
  it failed. The memory stage had nulled rendered sets directly to measure eviction; the
  cache's "already requested" set still listed them, so they were never rendered again.
- **Rule:** evict through `AudioCache.EvictRealm` / `Clear`. One owner per piece of state
  (T00 rule 2) applies to checks too.

### "The same answer twice" proves nothing for a pure function, and one pinned seed is not a pin (v0.11.3, reference)
- The zone-6 selection check asks for a node's map twice. Asked the same way twice it could
  not fail. The second call hands the run's worlds over **reversed**: removing the sort that
  makes the answer depend on *which* worlds, not their order, then fails 59 lines. Vary what
  is allowed to vary — order, call count, a fresh object — or the check is a tautology.
- A deliberate extra draw from the missions' stream moved the signature of seven of the
  eight seeds pinned on the pool of eight and five of the six older ones; seed `DEBUG` came
  out the same in both tables (the shifted rolls landed in the same bands). Pin several.
- Record a pin **before** the change (v0.11.0's rule): `RunWalkCheck.OnThePoolOfEight` was
  filled from a run at `d94b4c5` with nothing else edited — add the table empty, run, copy
  what the failure lines print.

### A detector tuned on the healthy signal missed the failure it was written for (v0.11.1, probe; caught by its own mutation run)
- **Symptom:** the probe proves the jump cooldown holds inside a volume by tapping Jump
  every other tick and counting launches. It counted a launch as "upward speed rose by
  40% of a jump's launch speed in one tick" — true of every launch in a working game,
  where a stroke has faded before the next. With the cooldown removed (the mutation the
  assertion exists for) the body re-launched every two ticks, its speed never fell far,
  and the counter reported **1 launch** where there were 25. The run still failed, on a
  different assertion, by luck.
- **Rule:** build a detector from what *cannot* happen otherwise, not from what the event
  looks like when all is well: with no direction held nothing but a launch adds upward
  speed in a volume, so any gain counts. And **run the mutation an assertion is for, and
  read which line failed** — a red run is not proof that the right check caught it. The
  mutation runner requires each failure to name its mechanism for this reason.
- **Why:** a threshold calibrated on normal behaviour encodes the very assumption the
  check is supposed to test.

### Playing a run from a check: what bit, in order (v0.11.0, reference)
> Part of a mixed section: the rest of its caveats are in `fableland-run-saves`.

- **A restored source file is not a restored assembly.** The mutation runner rebuilt only
  when it had mutated a `.cs` file, so the two *data* mutations that followed a code mutation
  ran against that mutation's DLL and "failed" with its failures. Build before every
  mutation, data ones included — and read which line caught it (v0.10.11's rule, again).
- **The number that went into the design doc was wrong until it was printed.** Reading
  `_invulnTimer` said a head that touches the player costs the contact only (18), because the
  blast would land inside the i-frames; the check printed 80 at ×1 — both land, since only a
  hit *with knockback* arms the timer. A design number is one a check prints.
