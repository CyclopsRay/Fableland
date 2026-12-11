# Animation: Fableland caveats

Part of the `fableland-animation` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### PumpKing's round 2 — six caveats (v0.15.10, the `pumpking` session, landed; the owner's review answers)
> Part of a mixed section: the rest of its caveats are in `fableland-foes-bosses`, `fableland-headless-checks`, `fableland-kits-combat`, `fableland-units-physics`.

- **Copy a sprite's frame on its `TextureChanged`, not in the owner's `_Process`.** The collar overlay
  showed the previous frame: the `AnimationPlayer` is a child and changes the frame after the
  parent's `_Process`. A node that mirrors another sprite's texture follows its `TextureChanged`.

### Pomegraknight's v0.15 pass — six caveats (v0.15.2, the `pomo` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-headless-checks`, `fableland-realm-art`.

- **`addclip.py` on a fighter with several clips rewrote them out of order** (fixed in the tool).
  `check` failed for every clip but the last built, because each rebuild moved its blocks to the
  end. A clip already in the scene is now rewritten where it stands (its ext line, its
  sub-resources, its library line); `check` compares the whole text.

### A sprite that must rock about its feet: stand the node on the ground line, offset the picture (v0.13.0, vk-foes, foe animation; designed in)
- **Rule:** `Sprite2D.rotation` turns a sprite about its node's origin, and a foe's sprite was
  centred on the body — a rock there swings the feet through the floor. `build_foes.py` puts
  the `Sprite2D` at `(0, FootOffset)` and sets `offset = (0, -FootOffset / scale)` (in sheet
  pixels), which draws the cell exactly where the centred sprite drew it and makes the feet
  the pivot. `offset.x` stays 0, so `FlipH` needs no care.
- **And:** when any clip of a scene keys a property, every clip must key it (one key at 0 is
  enough), or the last value sticks — a crab killed mid-rock would die tilted, since the husk
  plays `death` on the same sprite. A clip whose turn belongs to the script (`turn="script"`,
  the seagull's dive) is the one exception, and the script must not write the property while
  any other clip plays.

### A three-quarter creature stood on the walking line floats — sink its picture into the ground (v0.13.0, vk-foes, the crab; the owner's catch, 2026-11-29)
- **Symptom:** the new crab's leg tips were exactly on the floor line, like Pomegraknight's
  feet, and the owner saw it float: in a three-quarter view the far legs end 5-15 px higher
  than the near ones, and the beach's light cap reads as the ground's top surface, not its edge.
- **Rule:** a foe seen from above draws its picture `sink_m` below its feet (`build_foes.py`;
  the crab 0.15 m, into the top of the 0.4 m cap). The collision box does not move.
- **Why:** a side-view fighter has one ground line; a creature drawn turned toward the viewer
  stands on a surface, and the surface is the band under the line.

### A Rika jump rises inside its frame — re-seat each frame on the body, with a margin (v0.13.0, vk-foes, the crab's jump)
- **Symptom:** "jumps on the spot … stays in the middle of the picture" still came back with
  the crab rising 35-42 px in its frame; the game lifts the body as well, so the jump would
  have been drawn twice as high and landed above its box.
- **Rule:** clips with `align="core"` (`build_foes.py`) give each frame a margin
  `Rect2(0, |dy|+dy, 0, 2|dy|)` that puts its body's core where the rest frame's is
  (KNOWLEDGE v0.12.25: a margin, not an offset, so a flip keeps it).
- **Why:** Rika draws an action as it would look on a stage; a game moves the body itself.

### A flyer's poses are centred on its body, not on its box (v0.13.0, vk-foes, seagull sheet; designed in)
- **Rule:** `aikit.frames` stands a pose on its lowest paint, which is right for a walker and
  wrong for a bird: a raised wing and a lowered one move the box, so the body would bob with
  every beat. `build_foes.py` (`anchor="core"`) wears the thin parts away (a blur and a
  threshold) and centres each pose on what is left; cells named in `free` (the droppings on
  the seagull's sheet) are centred on their own box. `nudge` still corrects one pose by hand.

### A clip that stands in for a window it cannot know must loop (v0.12.30, animation)
- **Symptom (avoided):** Pomegraknight's stun clip was ported as a one-shot of 0.43 s.
  Played through a 1 s stun, it would have frozen on its last frame for the other half
  second, which is the frozen frame the change set out to remove. Unity's flag was no
  guide: Unity marked every clip of his as a loop, `dead` included.
- **Rule:** a `stun` clip loops; `PixolotlAnimCheck` checks it for both fighters.
- **Why:** a stun lasts 0.1 to 1 s and the clip is chosen before its length is known.

### A hit that kills shows the flinch first (v0.12.30, animation, checks)
- **Symptom:** a deliberate break, "a death in the stun loop keeps the loop", passed the
  check that should have caught it. Her killing hit raised `DirectDamageTaken`, which put
  the flinch on before `Died`, so she never died out of the loop.
- **Rule:** to test a death out of a pose a hit replaces, kill with something that is not
  a hit: `ApplyHazard` (and damage over time) raises no `DirectDamageTaken`.
- **Why:** `TakeHit` raises `DirectDamageTaken` before it calls `Die()`.

### A sprite of its own on a body needs keys of its own — PumpKing's head floated over a slumped collar (v0.12.30, animation)
- **Symptom (avoided):** his stun loop moves his collar up to 9 px left and 5 px down in the
  world. His head is a sprite of its own, placed by code at one point: left there, it hung
  above his shoulders through the slump.
- **Rule:** key where the attached sprite sits on each frame, measured on the sheet
  (`addclip.py sway`: the frame-0 collar box found again on every frame), in pixels of the
  reference sheet (`PumpKing.NeckSway`, times the sprite's scene scale, mirrored with the
  body). Every other clip keys it at rest. Check by putting the real head on each frame.
- **Why:** the body's frames move; a child sprite does not, unless something keys it.

### Code that dresses a body from the animator stops with the animator (v0.12.30, animation)
- **Symptom:** PumpKing's `SyncNeckHead` (the head's flip, visibility and tint) ran inside
  `UpdateAnimator`, which the base does not call while a stun or a hit-stop holds the body.
  Through a stun his body blinked with its i-frames and his head did not.
- **Rule:** what must follow the body on every frame runs from the kit's `_Process` after the
  base's, for a live body; only the choice of clip belongs to `UpdateAnimator`.
- **Why:** since the stun rule the pose moves while the animator is not asked.

### A clip drawn at another body size keys a ratio, never the sprite's scale (v0.12.25, animation)
- **Symptom (avoided, not hit):** Pixolotl's older sheets draw her 236 px tall, the Rika
  clips 192. A `Sprite2D:scale` key per clip would have been right until the world's scale
  changed: `scale64.py` doubles a node's scale and no key, so she would have landed at
  half size in six clips.
- **Rule:** the scene's `Sprite2D` scale is the one number in world units and belongs to
  the reference clip. Every clip keys `.:SpriteFit` (1 or a ratio) on the fighter, whose
  setter writes `Sprite.Scale = sceneScale × fit`. Every clip keys it, the ones at 1 too:
  a player does not put back a track the next clip lacks.
- **Why:** a ratio between two sheets is the same at any pixels per metre; a scale is not.

### Move a frame with a margin on its AtlasTexture, not with the sprite's offset (v0.12.25, animation)
- **Symptom (avoided):** the Rika frames hold her body (1.4, 4.3) px from where the older
  frames hold it. `Sprite2D.offset` would have been right facing right and wrong, the
  other way, facing left.
- **Rule:** `margin = Rect2(|dx| + dx, |dy| + dy, 2|dx|, 2|dy|)` on the frame moves its
  picture by (dx, dy), and by (−dx, dy) when the sprite is flipped. `animator.py` writes it.
- **Why:** `FlipH` mirrors the texture inside its rectangle and a margin is part of the
  texture; the offset moves the rectangle and is not mirrored.

### A dead body's animator is never asked for a clip (v0.12.25, animation)
- **Symptom:** `Pomegraknight.UpdateAnimator` begins `if (Dead) { PlayAnim("dead"); … }`
  and his death clip has never played: `CharacterController._Process` returns for a dead
  body before it calls `UpdateAnimator`. A body killed while stunned also keeps `Anim.SpeedScale = 0`. So does a body killed while its stun loop plays: `Die()` holds it (v0.12.30).
- **Rule:** start a death clip from the `Died` event and set `Anim.SpeedScale = 1` there
  (Pixolotl's `OnDied`). If the clip has its own look, set `Sprite.Modulate` back to white
  there too: `Die()` dims the sprite to 40 % before it raises `Died`.
- **Why:** the dim was the stand-in for a death clip; with both, a fade to white is grey.
  **Not fixed for Pomegraknight** (a follow-up, below).

### A hit freezes the frame on show: start the hurt clip on the flinch, and show it at once (v0.12.25, animation)
- **Symptom (avoided):** a hurt clip played from its first frame would have been frozen on
  an idle pose for the whole stun, which is all of the reaction a short hit gets.
- **Rule:** cut the clip to start on the flinch (data: `"frames": [3, 15]`), start it from
  `DirectDamageTaken`, and call `Anim.Seek(0, true)` so the frame is on screen before the
  base class sets the player's speed to 0. The hit-stop holds that frame, and so does a stun too short for the loop. A stun that lasts plays the stun loop instead; draw the loop to start and end on the flinch, and start the recovery from the flinch when it ends (v0.12.30, the stun rule).
- **Why:** a hit-stop stops both the animator and the player from the next frame on.

### A clip asked of a stopped player is on show one frame later (v0.12.25, animation, checks)
- **Symptom:** the new check read "idle at 1.227× the scene's scale". Nothing was drawn
  wrong: `AssignedAnimation` names the new clip at once, but a player whose one-shot had
  run out starts again on its next frame, and until then the sprite still shows the clip
  before, frame and size together.
- **Rule:** in a check, read a clip's frame or size from its second frame on show. In a
  kit, `Seek(0, true)` after `Play` when the very first frame matters.
- **Why:** a node that turns its processing on inside a frame is processed from the next.

### A dead foe is freed on the tick it dies — its death clip needs a body that outlives it (v0.12.17, crab animation; designed around)
- **Rule:** `BaseFoe.Die` ends in `QueueFree`, and the arena's cap, the `enemy` group and a
  dozen probes count on a dead foe being gone at once. So a `death` clip is played by a husk
  (`FoeHusk`): `LeaveHusk` hands the foe's own `Sprite2D` and `AnimationPlayer` to a bare
  `Node2D` at the foe's transform, which plays the clip once, fades and frees itself. It has
  no collision, no group and no cue. The two nodes keep their names, so the clip's
  `Sprite2D:texture` track resolves under the husk as it did under the foe. A foe whose scene
  has no `death` clip leaves nothing, exactly as before.
- **Also:** clear the body's tint first (`Sprite.Modulate = White`) — the telegraph, burn and
  evolution tints belong to the living body — and set the player's `SpeedScale` back to 1: a
  foe killed during a stun or a hit-stop had its frame held.

### A clip that does not loop must not restart because it has ended (v0.12.17, crab animation; designed in)
- **Rule:** Godot empties `AnimationPlayer.CurrentAnimation` when a non-looping clip ends, so
  "play it if it is not the current one" replays a finished `land` or `jump` on every tick
  that asks for it. `BaseFoe.PlayAnim` plays only when the name differs from the current clip
  **and** from the last one asked for (`LastAnim`); `restart: true` replays on purpose;
  `AnimRunning(name)` tells a state machine that a one-shot is still in flight.
- **And:** freeze the pose the way a fighter's is frozen — `Anim.SpeedScale = 0` through a
  stun and a hit-stop, and do not call `UpdateAnimator` at all while it is held.

### Small Godot 4.7 C# facts from the crab (v0.12.17, reference)
> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`.

- A `Sprite2D` that shows a 256 × 224 cell at scale 0.2819 stands its feet on the body's
  `FootOffset` when the sheet's ground line is `cell height / 2 + FootOffset / scale` rows down
  (190 for the crab) — `build_foes.py` derives it, so the sprite needs no offset in the scene.

### Art drawn facing left: mirror it in the scene, not in code (v0.12.1, zone-6 kits)
- **Rule:** the base body sets `Sprite.FlipH = false` when it faces right; a sprite drawn facing
  left gets a negative x scale in its scene, and the base class's flip then works unchanged.

### Generating Animation sub_resources from an extracted frame table: derive per-frame texture from the row's own clip name, not a hand-counted segment length (v0.6.0-anim, PumpKing)
- **Symptom (caught pre-commit):** a python generator for `PumpKing.tscn`'s `idle` clip
  assigned each row's source texture by hand-counted segment lengths (`[IDLE1]*17 +
  [SQUEEZE]*11 + [IDLE2]*15`) instead of reading the clip name already present in each
  extracted row. The real boundary was 16/11/16, not 17/11/15 — an off-by-one at the
  first boundary (miscounting the Unity clip's dup-hold frame at `t=1.25` as still
  `Pump_idle_1`) that happened to still sum to the same total row count (43), so a
  naive "does the total match" check would NOT have caught it; only cross-checking the
  per-clip breakdown against the source rows did.
- **Rule:** when generating `AtlasTexture`/`Animation` blocks from an extracted
  frame table that already carries a clip/segment name per row, key the
  texture-selection off **that row's own name field**, never off a manually counted
  span — spans are exactly the kind of number that's easy to miscount by one and whose
  bug is invisible if you only check the grand total. Print a per-clip breakdown
  (`clip name → row count`) and eyeball it against the source `===` sections before
  trusting the output.
- **Why:** a texture mismatch at one boundary silently renders the wrong sprite sheet
  for a stretch of frames — no load error, no crash, just wrong pixels — and the only
  static check available on a no-toolchain host (region-within-texture-bounds) still
  passes because the wrong texture can easily be big enough to contain the (wrong)
  region.

### Hand-authored `Animation` value tracks: update mode lives INSIDE the keys dict (v0.6.0-anim)
- **Symptom (caught pre-commit):** the generated `Pomegraknight.tscn` animations carried a
  standalone `tracks/0/update = 1` property line. That is not a property Godot's `Animation`
  text loader recognizes — editor-saved files express a value track's discrete/continuous
  mode ONLY as the `"update": 1` entry inside the `tracks/0/keys = { ... }` dictionary.
- **Rule:** when generating/hand-writing `Animation` sub_resources, emit exactly
  `tracks/N/type`, `tracks/N/path`, and `tracks/N/keys` (with `"times"`, `"transitions"`,
  `"update"`, `"values"`); optional editor niceties (`interp`, `loop_wrap`, `imported`,
  `enabled`) can be omitted (defaults apply), and a discrete track needs its **first key
  clamped to t=0** so the value is defined from the start. Loop via `loop_mode = 1` on the
  Animation itself.
- **Why:** unknown `tracks/…` properties risk load errors/warnings and are silently dropped
  by the editor on re-save, so the file would churn the first time anyone opens it.
- **Related (same phase):** Pomegraknight's sprite art is uniform across all 11 sheets
  (~227 px character height per cell, center pivot), so ONE `Sprite2D.scale` (64/227 ≈ 0.2819)
  serves every animation — don't add per-animation scale keys. Facing flips via
  `Sprite2D.FlipH`, so animation tracks must never key `scale`/`flip_h`. The gain-no
  "animation frozen" canon is implemented as `Anim.SpeedScale = 0` while `_stunTimer > 0`
  (idempotent, self-restoring) — the authored `stun` clip is deliberately NOT driven, and
  Godot clears `CurrentAnimation` to "" when a non-loop clip ends, which is why the automata
  tracks `LastAnim` itself (see `CharacterController.PlayAnim`).

### Godot 4.7 AnimatedSprite2D playback uses `Play`, and SpriteFrames uses loop modes (v0.6.7)
- **Symptom:** constructing animation code with `AnimatedSprite2D.Playing = true` fails to
  compile, while `SpriteFrames.SetAnimationLoop(..., true)` compiles only as obsolete.
- **Rule:** add the sprite, call `sprite.Play(animationName)`, and configure looping with
  `SetAnimationLoopMode(name, SpriteFrames.LoopMode.Linear)`.
- **Why:** the Godot 4.7 C# binding exposes playback as a method and replaced the old bool
  loop setter with an explicit loop-mode enum.
