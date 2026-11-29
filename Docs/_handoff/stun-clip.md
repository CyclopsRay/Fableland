# Hand-off — `stun-clip` (a stunned fighter plays its stun clip)

Branch `claude/stun-clip-b4dec6`, cut from the art line at v0.12.27 (`1875bfc`). **Not
landed:** its commits are unversioned; the integrator applies the version trio and moves
the text below into `KNOWLEDGE.md`, `Migration.md` and `HANDOFF.md`. Nothing was pushed;
`main`, `LocalTimeScale`, the main checkout and the other worktrees were not written to.

The owner's pick of 2026-11-29: "A stunned fighter: keep the frozen frame, or play the stun
clip?" — **"Play the stun clip"**.

## The rule (written before the code)

A stunned fighter still cannot act and can still be shoved. Only its pose changes.

1. **A hit-stop holds the frame on show**, as before, alone or inside a stun.
2. **A stunned fighter whose library has a clip named `stun` plays it** for the rest of
   the stun, from the first frame no hit-stop holds the body, **if at least 0.3 s of the
   stun is left then** (`CharacterController.StunClipMinSeconds`, in the body's own
   seconds). Once started it plays to the end of the stun; a hit-stop inside it holds it
   like any frame. The test is made when the pose may first move, and again after the
   next hit.
3. **A shorter stun holds the frame on show for the whole stun**, as before. A fighter
   without a `stun` clip does that for every stun: PumpKing, Sifu Pangda and Cleopastar
   today, and BOSS PumpKing.
4. **The kit's animator is not asked for a clip while the stun lasts**, as before. When the
   stun ends it picks the clip, as after any stun. That is the recovery:
   - Pixolotl: `hurt` from its flinch. Her loop was drawn from that frame and starts and
     ends on it (`RikaAnimation.md` §5), so flinch, sway and recovery read as one motion.
     After a short stun the held flinch simply runs on, as before.
   - Pomegraknight: idle, walk, jump or tornado. He has no hurt clip.
5. **A stun clip is a loop**: it stands in for a window whose length it cannot know.
   Pomegraknight's was ported as a one-shot. It now loops (one line in his scene).
   Unity's `Pome_stun.anim` had the loop flag, but Unity flagged every clip of his, `dead`
   included, so that says little.

What a hit on Pixolotl shows: the flinch at once (as before), held by the hit-stop (50 to
150 ms for a player); then, if the stun lasts, the dazed sway; then the recovery.

**Why 0.3 s.**
- Her loop runs at 10 frames a second, and three frames are the fewest that read as a sway.
  One or two frames read as a twitch, and they flicker: the loop's frames are a little
  paler than the flinch they were drawn from (`RikaAnimation.md` §5).
- A player is held 50 to 150 ms by the hit-stop. So at most 0.05 s of a 0.1 s stun (the
  default for a 20-damage hit) is left when the hit-stop lets go, and no stun under about
  0.35 s starts the loop. Those keep today's look, the flinch held, which reads as a jolt. The held part is at most
  0.3 s after the hit-stop: long enough to read as an impact, too short to look like a
  frozen game.
- Pomegraknight's clip steps every 0.1 to 0.12 s, so the same number gives him three
  frames too.

**Not changed:** foes (`BaseFoe`) still hold their frame through a stun (`FOES.gdd` §3).
Their bodies have no stun clip yet; if one is drawn, the same rule fits `BaseFoe`. That is
not done here.

**Added while building it:** a fighter killed while its stun loop plays is held on the
frame on show, as one killed in a held stun always was. `_Process` stops at a dead body,
so the loop would otherwise run on under the 40 % dim (Pomegraknight starts no death
clip). A kit with a death clip starts it from `Died`, after the hold (Pixolotl).

## What was added

- `Scripts/Gameplay/Characters/CharacterController.cs`: `StunClip` (`"stun"`),
  `StunClipMinSeconds` (0.3) and `StunPose()`. `_Process` now decides the pose: a hit-stop
  holds the frame; a stun holds it unless `StunPose` plays the clip; `UpdateAnimator` is
  called only when neither holds the body. `Die()` holds a stun clip that is playing. Three
  comments said a stun freezes the animation, and they now give the new rule.
- `Scripts/Protagonists/Pixolotl/Pixolotl.cs`: after the loop, the recovery (`hurt` from
  its flinch), one line in `UpdateAnimator`. Comments.
- `Scenes/Pomegraknight.tscn`: `loop_mode = 1` on his `stun` clip, by hand. No tool writes
  his library. `Pomegraknight.cs`: comments only.
- `Scripts/Protagonists/PumpKing/PumpKing.cs`: one comment.
- `Tools/rika/animators/pixolotl.json`: new notes for `hurt` and `stun`, and a film group
  `ingame_stun`. Her stun clip was already a loop, so the scene did not change:
  `animator.py check pixolotl` reports it as the data says.
- `Scripts/Protagonists/Pixolotl/Dev/PixolotlAnimCheck.cs`, now 146 checks (111 before):
  - the library: her stun clip loops;
  - a short stun (0.25 s): the flinch held to its end, then the recovery;
  - a long stun (0.8 s, a Heavy hit), filmed: the flinch held for the hit-stop, then the
    loop playing and moving through its sheet, then the recovery from the flinch, then idle;
  - the line: 0.1 s and 0.3 s hold, 0.5 s loops;
  - a body in the loop: holding left does not move it, a shove does, Attack and E do
    nothing then or after;
  - her body with the stun clip taken out of a library of its own: a long stun holds the
    flinch to its end, and the recovery runs on (the rule for a fighter without the clip);
  - death in a held flinch and in the loop (a hazard tick, so no flinch first): both show
    the death clip at speed 1;
  - Pomegraknight, filmed: his clip loops; a short stun holds his frame; a long one holds
    it for the hit-stop, loops for longer than the clip, and his idle follows; killed in
    the loop, he is held on its frame.
  Headless it reads the presentation once per frame (see the first caveat below).
- Docs: `Docs/Art/RikaAnimation.md` §7 and §8 (the stun rule rewritten, the table row, the
  check, death); `Docs/Feedback.gdd` §4 rule 1 ("a stun is not a hold") and a decisions-log
  row; `Docs/Instructions/40-QA.md` §2, the paragraph of this check (what it reads, 146).
  `FOES.gdd` §3 ("a stun or a hit-stop holds whatever frame is showing") is still true for
  foes and was left alone. So was `PumpKing.gdd` (he has no stun clip).
- Pictures, in `Docs/Art/RikaAnimation/`: `stun_before_after_pixolotl.gif`,
  `stun_before_after_pomegraknight.gif` (the check's squares, filmed on v0.12.27 and on
  this branch, side by side from the hit), `ingame_stun.gif` and a new `ingame_states.png`
  (`animator.py film`). The three older `ingame_*.gif` were not refilmed.

## Changelog paragraph (for `Migration.md`)

**A stunned fighter plays its stun clip.** This was the owner's pick on 2026-11-29.
Until now every stun froze a fighter's animation on the frame it showed, for up to a
second. Now a fighter with a `stun` clip plays it from the end of the hit-stop to the end
of the stun, if 0.3 s or more of the stun is left then (`StunClipMinSeconds`: three frames
of a 10 fps loop; fewer read as a twitch). Some things still hold the frame as before: a
hit-stop, a shorter stun (so a 0.1 s stun is the same jolt it was), and every stun of a
fighter without the clip (PumpKing, Sifu Pangda, Cleopastar). Only the pose changed: a
stunned fighter is still shoved and still cannot act. Pixolotl shows the flinch at once,
then her dazed sway, then the recovery from the flinch (the sway was drawn from that
frame). Pomegraknight's four-frame stun clip from Unity was ported as a one-shot; it now
loops, and his idle follows it. A fighter killed in its loop is held on the frame, as one
killed in a held stun was. Foes keep the frozen frame. `PixolotlAnimCheck` reads all of it
on both fighters (111 → 146 checks).

## For `KNOWLEDGE.md`

**Conventions, "Movement / combat model":** the sentence "during it the receiver can't
act and its **animation is frozen** (knockback/gravity still move it)" becomes:

> during it the receiver can't act (knockback and gravity still move it), and its pose
> holds the frame on show, or, for a fighter with a `stun` clip and 0.3 s or more of the
> stun left once the hit-stop lets go, plays that clip (the stun rule,
> `Docs/Art/RikaAnimation.md` §8).

**Amend the v0.12.25 caveat "A hit freezes the frame on show: start the hurt clip on the
flinch, and show it at once".** In its Rule, replace "The recovery plays when the stun
ends. A stun LOOP cannot play under this rule." with:

> The hit-stop holds that frame, and so does a stun too short for the loop. A stun that
> lasts plays the stun loop instead; draw the loop to start and end on the flinch, and
> start the recovery from the flinch when it ends (vX, the stun rule).

In its Why, replace "`holdFrame` stops both `UpdateAnimator` and the player from the next
frame on." with "a hit-stop stops both the animator and the player from the next frame on."

**Amend the v0.12.25 caveat "A dead body's animator is never asked for a clip":** after "A
body killed while stunned also keeps `Anim.SpeedScale = 0`.", add: "So does a body killed
while its stun loop plays: `Die()` holds it (vX)."

**New caveats** (tag them with the landing version):

### Headless, a check sees a frame every two or three physics ticks (checks)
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

### A clip that stands in for a window it cannot know must loop (animation)
- **Symptom (avoided):** Pomegraknight's stun clip was ported as a one-shot of 0.43 s.
  Played through a 1 s stun, it would have frozen on its last frame for the other half
  second, which is the frozen frame the change set out to remove. Unity's flag was no
  guide: Unity marked every clip of his as a loop, `dead` included.
- **Rule:** a `stun` clip loops; `PixolotlAnimCheck` checks it for both fighters.
- **Why:** a stun lasts 0.1 to 1 s and the clip is chosen before its length is known.

### A hit that kills shows the flinch first (animation, checks)
- **Symptom:** a deliberate break, "a death in the stun loop keeps the loop", passed the
  check that should have caught it. Her killing hit raised `DirectDamageTaken`, which put
  the flinch on before `Died`, so she never died out of the loop.
- **Rule:** to test a death out of a pose a hit replaces, kill with something that is not
  a hit: `ApplyHazard` (and damage over time) raises no `DirectDamageTaken`.
- **Why:** `TakeHit` raises `DirectDamageTaken` before it calls `Die()`.

## Verification

On this branch, under a fresh scratch `HOME`:

- `Godot --headless --path . --import`: exit 0 (its only ERROR lines are the editor's
  Command/Control key remapping, 16 of them, as on every run).
  `dotnet build Fableland.csproj`: 0 warnings, 0 errors.
- Every check scene of `40-QA.md` §2, exit 0 and no `FAIL` line: `MapContentCheck` 1173,
  `BossFightCheck` 298, `FlowCheck` 88, `RealmCheck` 36, `RecruitShelterCheck` 418,
  `RunWalkCheck` 2039, `FeedbackCheck` 251, `VfxCheck` 1301, `AudioCheck` 1108,
  `Zone6Check` 115, `PixolotlAnimCheck` 146 (111 before). The ten others count what
  they counted before the change.
- `PixolotlAnimCheck` run five more times headless (all 145 or 146, all clean) and once
  in a window while it filmed.
- **Each new check was seen to fail once.** On v0.12.27 (the frozen frame), the new
  checks of the loop fail: 14 problems, among them "the stun clip did not play through
  the rest of the stun" for both fighters. Then the code was broken one way at a time
  (`breaks.py`, a scratch script). Each break failed exactly the checks it should, and
  the files were restored from git after each:
  - the line at 0 s: the short stun, the line's holds, the death premise, his short stun;
  - a hit-stop that does not hold the loop: "not held for the hit-stop", for both;
  - no recovery line: "the recovery after the loop is not hurt from its flinch";
  - an animator that never takes over from the loop: the recovery, idle after it, his idle;
  - a stunned body that acts: "holding left in the loop moved her -1.44 m", E after the stun;
  - a stunned body that cannot be shoved: "a shove moved her 0 m";
  - a pose that moves without a clip: "no stun clip: a 0.8 s stun did not hold the flinch";
  - a body without the clip left held after the stun: "the recovery running on";
  - a death out of the loop that keeps the loop: both death-in-the-loop checks (after
    the kill was changed to a hazard tick; with a hit it passed, see the third caveat);
  - his clip not looping, hers not looping (`"loop": false` in the data, rebuilt);
  - his animator picking walk at rest; the clip not taken out; hit-stop off; the flinch
    not shown at once;
  - no hold in `Die()`: "killed in the loop he shows 'stun' at speed 1".
- `animator.py check pixolotl`: the scene is what the data says.
- The pictures: the 140 frames of the four stun films (hers and his, before and after)
  were scanned for one without the body's colours: none. `film` rewrote all five of
  her pictures; the three older GIFs were put back, as their states did not change.
- `VERSION`, `GameVersion.cs`, `Hud.tscn`, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md`,
  `CLAUDE.md` and `AGENTS.md` are as v0.12.27 has them.
- **Not checked:** a stun in a real run or a boss fight played by hand. The checks that
  play runs pass, but none of them looks at a clip.

## Open, and follow-ups (none of them done)

- **The owner's look** at the two before-and-after GIFs. The number 0.3 s is the one
  setting to tune by eye (`CharacterController.StunClipMinSeconds`).
- **Pomegraknight's death clip still never plays** (the v0.12.25 caveat). A body of his
  killed in the loop is now held on its frame, as before for a held stun, so nothing got
  worse; his kit still needs the three lines of `Pixolotl.OnDied`.
- **Stunned in the air long enough for the loop,** Pomegraknight's `jump` clip restarts
  from its crouch when the stun ends: his animator asks for `jump`, and the loop has
  replaced it. Before, the frozen jump frame ran on. Pixolotl's jump already replayed
  after her recovery. A fall clip would cure both.
- **Foes:** `BaseFoe` still holds its frame through a stun. None of them has a stun clip. If
  the crab or the seagull gets one (`vk-foes`), the same rule fits `BaseFoe`: the same
  test, the same 0.3 s, and the recovery chosen by its animator. That belongs to whoever
  owns `Scripts/Foes`.
- **E's cyan tint** is dropped for the length of any stun, as before: `UpdateAnimator` sets
  it and is not called while stunned. That was true before this change too, and it shows
  more now that the pose moves.
- **`Migration.md` line ~1385** (v0.1.x history, "frozen control + animation") is history
  and stays as written.
