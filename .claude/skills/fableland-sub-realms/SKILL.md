---
name: fableland-sub-realms
description: "Fableland caveats on sub-realms: the Black Prison and the Duat Gate, RealmInstance, RealmSpace, RealmView, realm membership, projection and ratio, realm cameras and windows. Use before changing a sub-realm or anything that crosses into one, or when a body, camera or effect shows up in the wrong realm."
---

# Sub-realms: Fableland caveats

Bugs this project has already hit here, and the rules they taught (symptom, rule, why), moved word
for word from `KNOWLEDGE.md` in v0.18.2, newest first. Read them before you change this area.

- Fableland's own rules (`CLAUDE.md`, the always-read core in `KNOWLEDGE.md`, `Docs/Tech/`) win over
  the general gamedev skills where they differ.
- A citation such as "KNOWLEDGE v0.12.25" elsewhere in the repo names a caveat by its version tag:
  `grep -rn 'v0.12.25' .claude/skills/`.
- After a bug fix in this area, add its caveat here: a `###` section tagged with the version, at the
  top of the matching file (newest first).
- A section whose caveats span topics was split; the line under its title names the skills that
  hold the rest.

## Caveats

### Cleopastar's review fixes — seven caveats (v0.15.9, the `cleo` session, landed; from the v0.15 review)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-kits-combat`.

- **A sub-realm's way out must land in open air, not in "the nearest free spot" (realms).** Duat
  riders came out under the map (a 2-cell floor: the nearest free spot was just below the map's
  bottom edge) or embedded in it (a 24-cell floor: nothing free within 4 m); a seagull, steering
  for its battlefield height 1250 m below the void, did it every ride, and a stranded gull kept a
  Slaughter wave alive forever. `BodyPlacement.OpenAirNear`: the spot if the body fits; else never
  below; else up its column to the first free spot; else up the nearest column with room; every
  candidate inside the battlefield. The battlefield's rectangle holds its floor, so clamping into it
  lands deep projections in solid ground, and "nearest" counts the void under the map.
- **Only bodies that move themselves ride a realm.** An orchard's shake-tree and a bell (map hit
  targets in the `enemy` group) were carried off by the Duat and, one ride each, stayed displaced all
  fight. `RealmInstance.CanRide`: a `CharacterBody2D` combat target that is not `IRealmImmune`.
- **A realm opener's "no nesting" must be asked of the caster, not of what it places.** From inside a
  same-side Black Prison her Q opened a blackhole at the battlefield's top edge and spent the ring:
  the hole is clamped onto the battlefield first, so `Realm.Open`'s test of the opener's position
  always passed, and the old probe's prison was the enemy's (silence hid it). Test `Realm.Of(caster)`
  before placing anything.
- **Whoever closes a realm may run before the realm's own tick.** A rider freed the frame before the
  Duat's 10 s made the close throw (`ObjectDisposedException`) and left an invisible realm swallowing
  bodies. `Close` skips members freed, out of the tree or queued for deletion; an opener lets go of
  its realm in a `finally`: the hole is the realm's earlier sibling, so it ticks first.

### Pixolotl's Shift as a tape of the field — eight caveats (v0.15.6, the `pixo-rewind` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-kits-combat`.

- **Whatever places bodies every tick must yield to whoever else carries them.** A foe the Black
  Prison or the Duat Gate took in while the tape held it would have been put back on the
  battlefield the next tick. The tape remembers where it last put each thing (`Track.Placed`); one
  found more than a realm's gap (300 m) from there was carried off: it is left where it is, its
  tape is cut, and it waits for the rewind to end; if it is the driver, the rewind ends. (Found by
  reading cleo's hand-off before it ran.)

### Cleopastar's v0.15 pass — seven caveats (v0.15.5, the `cleo` session, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-feedback-vfx-audio`, `fableland-headless-checks`, `fableland-kits-combat`, `fableland-units-physics`.

- **A body queued for deletion is gone for a realm's membership (realms).** A protagonist switched
  in by Tab inside a riding realm got a whole new ride instead of what was left: the arena queues
  the old body's free and stands the new one in its place in one call, and the freed body lingers
  to the frame's end, so the new one was adopted first. `RealmInstance` forgets a member that
  `IsQueuedForDeletion()` (passing its ride on) and never adopts one.
- **A sub-realm window or mirror renders the battlefield's world-space backdrop.** A `SubViewport`
  sharing the `World2D` draws the arena's `Background` `ColorRect`; `RealmView` now hides it with
  the far layers while the local player is inside a realm. A capture with its own camera on the
  battlefield while the player is inside shows grey unless it re-shows it.

### A foe's aggro memory must not outlive a realm switch (v0.12.21, the boss check)
- **Symptom:** a crab that had turned on PumpKing kept `Aggroed` for up to three seconds after he
  was pulled into his own prison. A blow on a foe outside also turned it on a player who was in
  another world.
- **Rule:** a player in another realm is *absent* to a foe, not just unseen. `BaseFoe` drops
  aggro at once when the player is elsewhere (`UpdateSight(…, elsewhere)`), and its hit-aggro
  asks `Realm.SameAs` as well as the sight cap. Anything that remembers a target (a brain, a
  lock-on, a homing shot) must drop it the same way.
- **Why:** FOES §6's three misses model losing sight of someone who is still there; the crab's
  look comes once a second, so the memory lasted three seconds. A player in another world has
  left nothing to chase. `ProbeBlackPrisonOnFoes` checks both, within three ticks and when struck.

### Something placed at a sub-realm's anchor is above whoever stands under it (v0.12.21, the boss check)
- **Symptom:** the recast's blast hit the crab at the prison's mouth for 200, not 100.
- **Rule:** a patch's anchor is its spawn marker, a fighter's centre: a body's height above the
  floor. The mouth and the blast sit there, so a crab standing under it is hit from within its
  shell's 30° upward cone, which doubles the hit. Checks allow ×1 or ×2 on crabs. Put an effect
  at floor height if a level blow is meant.
- **Why:** `CrabFoe.IncomingDamageMult` judges by the source's direction alone. On the
  battlefield the prison's centre happened to be at a crab's height.

### A realm member that leaves its space by other means is let go where it is (v0.12.21, found in the audit)
- **Symptom it would have had:** a debug-lives respawn teleports the player from the patch to
  the map's spawn point. The realm would then find them "past the border" and exit them through
  the projection *from the spawn point*, about 20 000 px off, clamped onto the map's edge.
- **Rule:** a member found outside its space's bounds has already left (a respawn, a teleport, a
  switch-out): forget it and clear the realm's statuses on it, but never project or move it.
  Only a member still in the space crosses the border.
- **Why:** membership is by position (T50 §4). The member list is a cache of that fact and must
  follow it, not fight it.

### Every map layer's art is a MapParallaxLayer — the ground's too (v0.12.21, the realm screenshot)
- **Symptom:** from the battlefield, the Black Prison's window showed the prisoners on a flat dark
  disc, with no ground, branches or trees. The headless checks were green.
- **Rule:** `CombatMapBuild.ParallaxLayers` holds *every* layer's art, the battlefield layer
  included (parallax 1, fixed in the world). Only a layer that follows the camera
  (`MapParallaxLayer.FollowsCamera`: parallax ≠ 1, auto-scroll or a loop) needs hiding when its
  space is not the one in view, because it positions itself for one camera and would draw itself
  into the wrong view. A fixed layer stays on: it is far away and looks right from any camera,
  a realm's window included. The same holds for any "show only this space" switch.
- **Why:** one node has one position, so it cannot serve two cameras. The window's camera
  therefore cannot show a patch's far scenery (moon, far wood) without a second set of those
  layers bound to it (T50 §6, still to build). Only a picture showed the bug: look at a new
  view in the real renderer before calling it done.

### A sub-realm's camera is held to its art, not to its membership bounds (v0.12.21, the realm screenshot)
- **Rule:** `RealmSpace.Bounds` is the map rectangle grown by 6 m, so a body a little off the art is
  still in the realm. The camera of someone inside takes `RealmSpace.View`, the art's own
  rectangle. Held to `Bounds`, a prisoner near the 16 m border could see 4 m past the world's end.
  Author a patch so its art covers the whole exit circle round the anchor (the window from
  outside shows exactly that circle) and runs on past it across.

### The ratio doubles every offset from the anchor — up and down too (v0.12.20, the realm check)
- **Symptom:** a fighter standing level with a realm's main anchor landed 0.25 m higher than its
  projected spot. Its centre sat a few px below the anchor's height; ratio 2 doubled that, into
  the patch's floor, and the open-spot search lifted it out.
- **Rule:** a realm patch's floor sits half a fighter below its anchor, and the projection
  doubles (at ratio 2) whatever height a body has relative to the main anchor: expect small
  lifts, and author patches with room above and below the anchor. Checks compare the landing
  across exactly and up or down within half a metre.
- **Why:** the projection is the same affine map in both axes (`Realms.gdd` §4); the two maps'
  ground has nothing in common, so the nearest open spot is the rule that reconciles them.
