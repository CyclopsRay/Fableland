# Kits and combat: Porting a protagonist from the Unity GloryOfFableland project

Part of the `fableland-kits-combat` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### Protagonist migration playbook — porting a character from the Unity `GloryOfFableland` project (reference; Pomegraknight v0.5.2, PumpKing v0.5.3)
Read this before porting the next character (Cleopastar / Pixolotl / Pangda). Each point
is a mistake already paid for once.
- **Sprites are already migrated.** The v0.5.2 bulk copy put every character's images in
  `Assets/Sprites/Protagonists/{Name}/` (images only, sanitized filenames; `.anim`/`.controller`/
  `.DS_Store` excluded). Do NOT re-copy from the old project. They are Unity **multi-sprite
  sheets**, not one-frame files — slice them into `AtlasTexture` regions. Get the grid from the
  old `.meta` (`TextureImporter` sprite rects) / `.anim` files, and **flip Y** (Unity's rect
  origin is bottom-left; Godot's is top-left).
- **The Godot base `CharacterController` is deliberately leaner than Unity's.** It does NOT
  provide: a shield pool, ammo/magazine/replenish, firing segments, or soul/free-flight. Any
  character that needs those implements them in its own subclass. When the base genuinely must
  participate (e.g. a shield that intercepts incoming damage), add a **`protected virtual`
  pass-through hook** (see `AbsorbDamage(float) => damage`, used at the 3 damage sites) rather
  than baking one character's state into the base — the default keeps every other character
  byte-for-byte unaffected.
- **Ability mapping is fixed:** Unity `HandleBA`→`HandleBA`, Shift→`HandleSkill1`, E→
  `HandleSkill2`, Ult→`HandleSkillUlt`. Override `ShiftCooldown`/`ESkillCooldown` for the HUD
  icons. BA that should fire on press (not hold) just gates inside `HandleBA`.
- **Derive every distance/speed from `Units` (64 px/m since v0.12.23); never hardcode Unity metres.** Unity
  `x` m/s → `Units.Px(x)`; gravity/jump come from `Units`.
- **Scene: mirror `Scenes/Pomegraknight.tscn`.** CharacterBody2D (layer 1, mask 12) + Collision
  Shape2D + body Sprite2D + FirePoint(Marker2D) + AnimationPlayer(AnimationLibrary) + Camera2D
  (+ ShakeCamera2D script). **Multi-part characters** (e.g. PumpKing's `NeckHead`) add child
  Sprite2D(s) driven entirely in code — sync FlipH / Scale / Visible / SelfModulate to the body
  in `UpdateAnimator` (or a helper it calls), because the base only flips the body sprite.
- **`UpdateAnimator(dt)` runs from base `_Process`, not `_PhysicsProcess`,** and only while not
  stunned; `_Process` early-returns when dead. So overriding `_PhysicsProcess` for a special
  movement mode (PumpKing's Soul free-flight) does NOT suppress animation, and a `Dead` branch in
  `UpdateAnimator` is effectively unreachable.
- **If code mutates an `AtlasTexture.Region` at runtime** (per-stage head sprite, etc.),
  `.Duplicate()` the texture in `InitCharacter` first — the scene's sub_resource is shared across
  every instance and in-place mutation corrupts them all.
- **Animation authoring:** obey the two value-track caveats below (update mode inside the keys
  dict; first key at t=0; include a `RESET`). You don't need a clip for every Unity state — omit
  `dead`/`stun` when there's no art (the base freezes the frame via `Anim.SpeedScale` for stun and
  a gray tint reads as death).
- **Projectiles:** call `Init(...)` **after** `AddChild`; find targets with
  `CombatTargets.HostileTo(GetTree(), side)` → `ICombatTarget.TakeHit(new HitInfo(dmg, knockback), origin)`
  (v0.10.11 — never cast to `BaseFoe`: a boss is not one); hit tests subtract the target's
  `HitRadius`; projectile scene uses `collision_layer = 16` (layer 5), `collision_mask = 14`
  (Foe+Ground+Platform), and `CombatTargets.AimMask` swaps Foe for Player when a boss threw it.
- **Input:** read `Controls`, not `Input` or the mouse (v0.10.11) — see Conventions.
- **Ship discipline:** keep the character self-contained — do NOT change the default protagonist
  (`Arena.tscn` / `RunState.Owned[0]`) unless asked. Version-bump the trio, add caveats here,
  doc-sync the character GDD, and **commit with explicit paths — never `git add -A`/`.`** (an
  agent run swept unrelated in-progress files, `Docs/ITEMS.gdd` + `IMPLEMENTATION_REPORT.md`, into
  the PumpKing commit; it had to be reset and re-committed).
