# `vkb/` — the Vanilla Kingdom's repaint, generation record and captures

What the pilot of the realm repaint (`Docs/Art/RealmRepaintPipeline.md`) generated and what
the owner was shown. Nothing here is a game asset: the folder sits under a `.gdignore`.

| File | What it is |
|---|---|
| `manifest.json` | every sheet generated for the pilot: id, model, day and time, size, the prompt as typed, the path it came from in Tripo Studio |
| `img/<id>.jpg` | a preview of each sheet (the full-size originals are not in git: `Tools/art_originals.py <id>` finds one) |
| `shots/` | captures from the real renderer — the list is below |
| `stage_slice.gd` | the script that took the staged ones: the real Arena on a beach map, Pomegraknight for scale, the crab in every state and then alive. It is not part of the project and refuses a real `user://`. |

**The five sheets** (`RealmRepaintPipeline.md` §8 has the ledger):

| Id | Is | Used |
|---|---|---|
| `VKB-VK-GROUND` | two slabs of ground: the beach, the grassy bank | both ground atlases |
| `VKB-VK-WIDE` | sun lounger, bench, campfire | three tiles |
| `VKB-VK-SKY` | sun, three clouds | four tiles |
| `FOE-VK-CRAB` | the crab, sixteen poses, in the fighters' house style | the crab's sheet and scene — **the test sheet for the owner** |
| `VKB-VK-CRAB` | the crab in gouache | **nothing** — foes keep the house style (the owner, 2026-11-28) |

**The captures** (1152 × 648, the game's base view):

| File | Shows |
|---|---|
| `before_beach_sea_level.jpg` | the shipped beach, v0.12.15, opening screen |
| `after_beach_sea_level.jpg` | the same screen in VK-B (the sand castle and the sign are still watercolour) |
| `after_beach_sea_level_hud.jpg` | the same in the real Arena, HUD and all |
| `after_beach_high_ground.jpg` | the mesa: turf caps, stone course, slate body, exposed flanks |
| `after_beach_low_ground.jpg` | the basin's rim: a fighter against the sky, a step down, the sea beyond |
| `after_beach_boss_arena.jpg` | the boss arena's tower |
| `crab_states.jpg` | the crab's clips, one pose each, beside Pomegraknight: patrol, aggro, jump, fall, land, death, the husk, spawn_burst twice |
| `crab_live.jpg` | two live crabs: the near one has seen her and chases (aggro), the far one patrols |
| `crab_death_husk.jpg` | a crab killed: its husk plays `death` under the game's own burst |
| `crab_spawn_burst.jpg` | a level-5 crab dies and two are born of it |
| `crab_sheet_review.jpg` | the processed sheet: every pose on its ground line and centre line |
| `kit_contact_sheet.jpg` | every VK-B tile made so far, on the canvas colour |
