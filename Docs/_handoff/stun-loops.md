# Hand-off — `stun-loops` (PumpKing and Sifu Pangda get a looping stun clip)

Branch `claude/distracted-rosalind-b6548b`, cut from `claude/stun-clip-b4dec6` at `cda2042`
(the stun rule). **Not landed:** its commits are unversioned; the integrator applies the
version trio and moves the text below into `KNOWLEDGE.md`, `Migration.md` and `HANDOFF.md`.
Land `stun-clip` first: this branch contains it. Nothing was pushed; `main`, `LocalTimeScale`,
the main checkout and the other worktrees were not written to.

The task: the stun rule plays a fighter's `stun` clip, and PumpKing and Sifu Pangda had none,
so they still froze when stunned. Each now has a dazed loop made with Rika, drawn from its
idle pose (neither has a hurt flinch to start from). Cleopastar is out of scope: she has no
AnimationPlayer.

**The owner's word on credits** (2026-11-29, relayed by the `stun-clip` session): "Yes, 16
only": one take a clip, no retakes; a take that comes back wrong is reported, not re-rolled.
Two calls, 8 credits each, both kept. The balance went 78 → 62: the `vk-foes` session had
spent its planned 56 between my question (134) and my first call.

## What came out (`Docs/Art/RikaAnimation.md` §11 has the table)

- **PumpKing** (take a, `032e9ac8`): a groggy stagger. Knees buckle, shoulders slump, arms
  spread for balance, then he recovers. Headless on every frame. More a wobble than a
  side-to-side sway. Rika grew the website's dark teal his idle frame 0 carries in a gap
  (36 px) into a bright cyan patch (up to 345 px a frame); `sheet.py`'s new `post.cut_family`
  cuts it as ground (nothing of his leans cyan).
- **Sifu Pangda** (take a, `f643ded2`): a groggy slump. Head and shoulders sink about 8 px,
  hold, recover. On-model and on his patch of sand; his eyes stay open and there is little
  side-to-side sway, so it is milder than the prompt asked.
- Both: 15 frames, a 10 fps loop (1.5 s), start and end on idle frame 0, so a stun of 0.3 to
  1 s shows the slump and the idle follows. A hit during PumpKing's idle juggle jumps to the
  empty-handed frame 0 as the loop starts (under the hit's flash and effects).

## What was added

- `Scripts/Gameplay/Characters/CharacterController.cs`: `SpriteFit` moved up from
  `Pixolotl.cs` (RikaAnimation.md §8 asked for it with the next fighter of two sheet sizes),
  with `SpriteRestScale`; `Stunned`; a virtual `CanPlayStunClip` that `StunPose` asks first.
- `Scripts/Protagonists/Pixolotl/Pixolotl.cs`: its `SpriteFit` is the base class's now
  (her scene keys `.:SpriteFit` as before; `animator.py check pixolotl` agrees).
- `Scripts/Protagonists/PumpKing/PumpKing.cs`: `NeckSway`, his collar's place in pixels of
  his idle sheet, which the head rides on (mirrored with the body); `SyncNeckHead` on every
  live frame (it ran only in `UpdateAnimator`, which a stun and a hit-stop skip); the soul
  has no stun pose (`CanPlayStunClip`), and a soul begun in a stun puts its own first frame
  on show.
- `Scenes/PumpKing.tscn`, `Scenes/SifuPangda.tscn`: the `stun` clip, written by the new
  `Tools/rika/addclip.py build` (ids `stun_*`), and the rest keys in every other clip
  (`SpriteFit` 1 for both; PumpKing's `NeckSway` (0, 0)). BOSS PumpKing inherits the scene.
- `Tools/rika/addclip.py` (new): `build|check|sway <character> <job>` — one Rika clip into
  a library written by hand. `Tools/rika/sheet.py`: `post.cut_family`.
  `Tools/rika/jobs/pumpking.json`, `sifupangda.json` (new); `ledger.jsonl` (four lines).
- Art: `Assets/Sprites/Protagonists/PumpKing/Pump_stun/`, `.../Sifu Pangda/Sifu_stun/` (the
  game sheet, its record, `_rika/` with the raw take, the pictures sent, every frame).
- `PixolotlAnimCheck`, 146 → 240 checks (below).
- Docs: `RikaAnimation.md` §8 (lines on `SpriteFit`, the rule, the next fighter), §9 (the
  cost), §11 (new); `40-QA.md` §2 (the check's paragraph); `PumpKing.gdd` (the port notes)
  and `Sifu Pangda.gdd` (the animation pass).
- Pictures: `Docs/Art/RikaAnimation/stun_before_after_pumpking.gif` and
  `stun_before_after_sifupangda.gif` (the check's squares: the frozen frame of the
  `stun-clip` branch, and the loop, side by side from the hit); `RikaAnimation/PumpKing/`
  and `RikaAnimation/SifuPangda/` (each clip's frames, and its GIF beside the idle).

**When landing after `stun-clip`:** its rule 3 and its changelog paragraph
(`Docs/_handoff/stun-clip.md`) name PumpKing and Sifu Pangda among the fighters without a
stun clip. Once this lands, only Cleopastar (and the foes) hold their frame for every stun;
say so in the text that goes into `KNOWLEDGE.md` and `Migration.md`.

## Changelog paragraph (for `Migration.md`)

**PumpKing and Sifu Pangda play a stun loop.** The stun rule plays a fighter's `stun` clip,
and these two had none, so every stun still froze them. Each now has a dazed loop made with
Rika from its idle pose: one call each, 16 credits, on the owner's "Yes, 16 only". PumpKing
staggers, knees buckling and shoulders slumping; his head, a sprite of its own, rides on his
collar through it (`NeckSway`, measured on the sheet by the new `Tools/rika/addclip.py`), and
blinks and tints with his body through a stun, which it did not before. His soul has no stun
pose, so a stunned soul holds its frame. Sifu Pangda slumps and recovers. BOSS PumpKing gets
the loop with the scene. `SpriteFit`, the size ratio of a sheet drawn at another body size,
moved from Pixolotl to the base class. `PixolotlAnimCheck` reads all three (146 → 240 checks).
Cleopastar, who has no AnimationPlayer, and the foes still hold their frame.

## For `KNOWLEDGE.md`

**Amend the v0.12.25 caveat "A clip drawn at another body size keys a ratio, never the
sprite's scale":** in its Rule, "Every clip keys `.:SpriteFit` (1 or a ratio) on the
fighter" — add "(a property of `CharacterController` since vX)".

**New caveats** (tag them with the landing version):

### A sprite of its own on a body needs keys of its own — PumpKing's head floated over a slumped collar (animation)
- **Symptom (avoided):** his stun loop moves his collar up to 9 px left and 5 px down in the
  world. His head is a sprite of its own, placed by code at one point: left there, it hung
  above his shoulders through the slump.
- **Rule:** key where the attached sprite sits on each frame, measured on the sheet
  (`addclip.py sway`: the frame-0 collar box found again on every frame), in pixels of the
  reference sheet (`PumpKing.NeckSway`, times the sprite's scene scale, mirrored with the
  body). Every other clip keys it at rest. Check by putting the real head on each frame.
- **Why:** the body's frames move; a child sprite does not, unless something keys it.

### Code that dresses a body from the animator stops with the animator (animation)
- **Symptom:** PumpKing's `SyncNeckHead` (the head's flip, visibility and tint) ran inside
  `UpdateAnimator`, which the base does not call while a stun or a hit-stop holds the body.
  Through a stun his body blinked with its i-frames and his head did not.
- **Rule:** what must follow the body on every frame runs from the kit's `_Process` after the
  base's, for a live body; only the choice of clip belongs to `UpdateAnimator`.
- **Why:** since the stun rule the pose moves while the animator is not asked.

### A model grows what an old sheet carried by mistake — PumpKing's 36 px of teal came back as a cyan patch (art tools)
- **Symptom:** his idle frame 0 carries the website's `#004040` ground in a gap between coat
  and arm (36 px). Rika took it for part of him and grew it into a bright cyan patch, up to
  345 px a frame.
- **Rule:** before sending a still, look for the website's teal in it. If a take grows it,
  measure that nothing of the character leans that way, then cut the family as ground
  (`post.cut_family` in the job: `{"colour": "#00FFFF", "excess": 40}`).
- **Why:** the model keeps the character's colours, mistakes included, and brightens them.

### Read a probe's premise from the state, not from what the probe tests (checks)
- **Symptom:** the probe "a soul begun in the loop holds a frame of its own" found the soul's
  start by the first frame showing the `soul` clip. A deliberate break that kept the loop's
  frame on show moved that first frame past the stun, so the break failed the probe's
  premise ("the soul did not begin inside the loop"), not the assertion it was written for.
- **Rule:** find the moment from the kit's state (`CurrentState == Soul`, sampled in the same
  frames as the looks), and assert the clip on its own line.
- **Why:** a premise read from the presentation moves with the bug it is there to catch
  (compare v0.12.24's "A probe must hold its premise").

### A C# break put back in its file still runs until the next build (tooling)
- **Symptom:** a scratch break script restored each `.cs` file after its break and built
  once at the end. Every scene break after a C# break ran on the broken assembly, and all
  six failed one probe they had nothing to do with.
- **Rule:** after restoring a `.cs` file, build before the next run.
- **Why:** Godot runs the last built assembly, not the source on disk.

## For `HANDOFF.md`

`stun-loops` (Opus): PumpKing and Sifu Pangda have a stun loop, on branch
`claude/distracted-rosalind-b6548b` (five unversioned commits on top of `stun-clip`:
`9051dac` the code, `e9cdd45` the jobs, tools and takes, `72759df` the scenes, check and
docs, `2ec6b39` a probe's premise, then the pictures with this note). The owner has the
two before-and-after GIFs. Waits for: the owner's look, then landing after
`stun-clip`.

## Verification

On this branch, under a scratch `HOME`:

- `Godot --headless --path . --import`: exit 0 (its only ERROR lines are the editor's
  Command/Control remapping, 16, as on every run). `dotnet build Fableland.csproj`: 0
  warnings, 0 errors.
- The eleven check scenes of `40-QA.md` §2, exit 0 and no `FAIL` line: `MapContentCheck`
  1173, `BossFightCheck` 298, `FlowCheck` 88, `RealmCheck` 36, `RecruitShelterCheck` 418,
  `RunWalkCheck` 2039, `FeedbackCheck` 251, `VfxCheck` 1301, `AudioCheck` 1108, `Zone6Check`
  115, `PixolotlAnimCheck` 240 (146 before). The ten others count what they counted before.
  They passed on the code commit alone too, before the scenes changed. All eleven ran on
  `72759df`; `2ec6b39` changes the check file only.
- `PixolotlAnimCheck` nine times headless (240 every time, all clean: six before the soul
  probe's fix `2ec6b39`, three after) and once in a window while it filmed.
- **Each new check was seen to fail.** On the scenes without the clips (the code already
  in): 20 problems in 193 checks, among them "the stun clip did not play through the rest of
  the stun" for PumpKing, BOSS PumpKing and Sifu Pangda. Then one break at a time (a scratch
  script; each file restored from the copy read before it, and built again after a `.cs`
  break). Each of the thirteen failed exactly the checks it should, and nothing else:
  - `SyncNeckHead` called from `UpdateAnimator` only: "his head did not blink with his body
    through the stun";
  - the head's sway not mirrored, or ignored: "his head stood at (-0.6, -94.8) … not at
    (0.6, -94.8)", "… at (0, -96) …";
  - no `CanPlayStunClip` on PumpKing, or the base not asking it: "a stunned soul did not hold
    its frame" (the soul played the body's loop);
  - `SpriteFit`'s setter not reaching the sprite: "the loop was not drawn at its size ratio"
    for PumpKing, BOSS PumpKing and Sifu Pangda, and seven of Pixolotl's size checks;
  - `EnterSoul` not putting the soul's frame on show: "a soul begun in the loop did not hold a
    frame of its own" (first it failed the probe's premise instead: the caveat above, `2ec6b39`);
  - Sifu's loop a one-shot: "the stun clip is missing or does not loop";
  - Sifu's loop keying 1 for its ratio: "'stun' keys the size ratio 1", "the loop's body is
    drawn 192 px tall to the idle's 241";
  - Sifu's idle not keying its ratio: "'idle' does not key its size ratio", "after the loop
    the animator did not pick idle at 1x";
  - Sifu's loop on one frame: "the stun showed 1 frame(s) in 15: it did not move";
  - PumpKing's idle not keying the sway: "'idle' does not key his collar's sway", "after the
    loop his head stands at (8.25, -90.7)";
  - PumpKing's loop keying no sway: "his loop keys the sway 15 time(s), 1 value(s)", "his
    collar took 1 place(s) in the loop".
- `addclip.py check pumpking stun` and `check sifupangda stun`: the scenes are what the data
  says. `animator.py check pixolotl`: unchanged.
- The pictures: the 180 frames of the six films (three fighters, before and after) were
  scanned for one without the body's colours: none. PumpKing's head was put on each of his
  frames at the measured collar before the clip was hooked up (seated on the shoulders; left
  where it was, it floats over the slump).
- `VERSION`, `GameVersion.cs`, `Hud.tscn`, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md`,
  `CLAUDE.md` and `AGENTS.md` are as `stun-clip` has them.
- **Not checked:** a stun in a real run or a boss fight, by hand.

## Open, and follow-ups (none of them done)

- **The owner's look** at the two GIFs. Sifu Pangda's slump is mild (eyes open, little
  sway); a stronger take is one more Rika call, 8 credits, and needs the owner's OK.
- **A stunned soul can still fly** (found by reading the code, not run): `PumpKing.SoulFlight`
  reads the pad when not dead and not `ControlsLocked`, and does not ask for a stun. A
  stunned fighter should not act. Gameplay, not the pose: left alone.
- **His older sheets carry the website's teal**: 36 px in idle frame 0, a large patch in idle
  frame 15, specks in walk and jump (`Pump_idle_1`, `Pump_walking`, `Pump_jump`). They show in
  the game today; re-keying them is an art task.
- **The pop at the start of PumpKing's loop**: a hit mid-way through his 3.75 s idle (pumpkins
  in his hands) cuts to frame 0 (empty hands). A loop drawn from another idle frame, or a
  short hurt clip, would cure it.
- **Stunned in the air**, Sifu Pangda's one-shot `jump` restarts from its first frame when the
  loop ends, as `stun-clip` noted for Pomegraknight.
- **Foes** still hold their frame (`BaseFoe`); **Cleopastar** has no AnimationPlayer.
